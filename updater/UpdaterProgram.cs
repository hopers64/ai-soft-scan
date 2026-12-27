using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using AISoftScan.Updates;

namespace AISoftScan.Updater
{
    /// <summary>
    /// Внешний агент обновления. Запускается из копии в %LOCALAPPDATA%\AISoft\Scan\updates\runner,
    /// поэтому установщик может безопасно заменить файлы в папке программы.
    /// </summary>
    public static class UpdaterProgram
    {
        private static string _updatesDir;
        private static string _localRoot;

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args.Length < 2 || !string.Equals(args[0], "--apply", StringComparison.OrdinalIgnoreCase))
                {
                    return 2;
                }
                string statePath = Path.GetFullPath(args[1]);
                if (!File.Exists(statePath)) return 3;
                _updatesDir = Path.GetDirectoryName(statePath);
                _localRoot = Directory.GetParent(_updatesDir).FullName;
                return Apply(statePath);
            }
            catch (Exception ex)
            {
                Log("FATAL " + ex);
                try { MessageBox.Show("Не удалось запустить агент обновления AI Soft Scan.\n\n" + ex.Message + "\n\nПодробности: " + Path.Combine(_updatesDir ?? string.Empty, "update.log"), "AI Soft Scan · Обновление", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                return 1;
            }
        }

        private static int Apply(string statePath)
        {
            UpdaterState state = UpdateJson.Deserialize<UpdaterState>(File.ReadAllBytes(statePath));
            if (state == null || string.IsNullOrWhiteSpace(state.Token) || string.IsNullOrWhiteSpace(state.ToVersion) || string.IsNullOrWhiteSpace(state.InstallDir))
                throw new InvalidOperationException("Файл состояния обновления повреждён.");
            if (state.HealthTimeoutSeconds <= 0) state.HealthTimeoutSeconds = 30;
            Log("BEGIN token=" + state.Token + " from=" + state.FromVersion + " to=" + state.ToVersion + " pid=" + state.ParentPid + " dir=" + state.InstallDir);

            WaitForParentExit(state.ParentPid, 60000);

            if (!File.Exists(state.InstallerPath))
            {
                return AbortBeforeInstall(state, "Файл обновления не найден. Установленная версия не изменена.");
            }
            string actualHash = UpdateHash.Sha256File(state.InstallerPath);
            if (!UpdateHash.EqualsHex(actualHash, state.InstallerSha256))
            {
                return AbortBeforeInstall(state, "Контрольная сумма установщика не совпадает с подписанным манифестом. Установка отменена.");
            }

            string installLog = Path.Combine(_updatesDir, "install-" + state.ToVersion + ".log");
            int installExit = RunInstaller(state.InstallerPath, state.InstallDir, installLog, 180000);
            string installedVersion = ReadInstalledVersion(state.InstallDir);
            Log("INSTALL exit=" + installExit + " installedVersion=" + installedVersion);
            if (installExit != 0 || !VersionsEqual(installedVersion, state.ToVersion))
            {
                return Rollback(state, "Установщик завершился с кодом " + installExit + ", установленная версия: " + (installedVersion ?? "не определена") + ".");
            }

            string appExe = Path.Combine(state.InstallDir, state.AppExeName);
            if (!File.Exists(appExe))
            {
                return Rollback(state, "После установки не найден исполняемый файл приложения.");
            }

            string healthFile = Path.Combine(_updatesDir, "health", state.Token + ".ok");
            try { if (File.Exists(healthFile)) File.Delete(healthFile); } catch { }
            Directory.CreateDirectory(Path.GetDirectoryName(healthFile));

            Process started = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = appExe;
                psi.Arguments = "--update-token \"" + state.Token + "\" --updated \"" + state.ToVersion + "\"";
                psi.WorkingDirectory = state.InstallDir;
                psi.UseShellExecute = false;
                started = Process.Start(psi);
                Log("NEW APP started pid=" + (started != null ? started.Id : -1));
                string healthyVersion = WaitForHealth(healthFile, state.ToVersion, state.HealthTimeoutSeconds);
                if (healthyVersion != null)
                {
                    Log("HEALTH OK version=" + healthyVersion);
                    WriteResult(state, "success", "Обновление до версии " + state.ToVersion + " установлено.");
                    return 0;
                }
            }
            catch (Exception ex)
            {
                Log("NEW APP start/wait error: " + ex.Message);
            }
            try
            {
                if (started != null && !started.HasExited) started.Kill();
            }
            catch { }
            return Rollback(state, "Новая версия " + state.ToVersion + " не подтвердила успешный запуск за " + state.HealthTimeoutSeconds + " с.");
        }

        private static int AbortBeforeInstall(UpdaterState state, string message)
        {
            Log("ABORT BEFORE INSTALL: " + message);
            WriteResult(state, "failed", message);
            LaunchExisting(state, "--rollback-notice \"" + EscapeArg(message) + "\"");
            return 1;
        }

        private static int Rollback(UpdaterState state, string reason)
        {
            Log("ROLLBACK START: " + reason);
            string prevPath = state.PreviousInstallerPath;
            if (string.IsNullOrWhiteSpace(prevPath) || !File.Exists(prevPath))
            {
                string msg = "Не удалось обновить AI Soft Scan до версии " + state.ToVersion + ". " + reason + " Резервный установщик не найден. Установите предыдущую версию вручную.";
                Log("ROLLBACK UNAVAILABLE: " + msg);
                WriteResult(state, "failed", msg);
                try { MessageBox.Show(msg, "AI Soft Scan · Обновление", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                LaunchExisting(state, "--rollback-notice \"" + EscapeArg("Обновление не удалось. Запущена установленная версия.") + "\"");
                return 1;
            }
            string actualPrevHash = UpdateHash.Sha256File(prevPath);
            if (!string.IsNullOrWhiteSpace(state.PreviousInstallerSha256) && !UpdateHash.EqualsHex(actualPrevHash, state.PreviousInstallerSha256))
            {
                string msg = "Не удалось обновить AI Soft Scan до версии " + state.ToVersion + ". " + reason + " Резервный установщик повреждён. Установите предыдущую версию вручную.";
                Log("ROLLBACK CACHE CORRUPT: " + msg);
                WriteResult(state, "failed", msg);
                try { MessageBox.Show(msg, "AI Soft Scan · Обновление", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                return 1;
            }
            string logFile = Path.Combine(_updatesDir, "rollback-" + state.PreviousVersion + ".log");
            int exit = RunInstaller(prevPath, state.InstallDir, logFile, 180000);
            string installed = ReadInstalledVersion(state.InstallDir);
            Log("ROLLBACK INSTALL exit=" + exit + " installed=" + installed);
            if (exit != 0 || !VersionsEqual(installed, state.PreviousVersion))
            {
                string msg = "Не удалось восстановить предыдущую версию AI Soft Scan автоматически. Причина обновления: " + reason + " Установите версию " + state.PreviousVersion + " вручную.";
                Log("ROLLBACK FAILED: " + msg);
                WriteResult(state, "failed", msg);
                try { MessageBox.Show(msg, "AI Soft Scan · Обновление", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                return 1;
            }
            string notice = "Обновление до версии " + state.ToVersion + " не удалось. Восстановлена версия " + state.PreviousVersion + ".";
            WriteResult(state, "rolled_back", notice + " Причина: " + reason);
            LaunchExisting(state, "--rollback-notice \"" + EscapeArg(notice) + "\"");
            Log("ROLLBACK OK version=" + installed);
            return 0;
        }

        private static void WaitForParentExit(int pid, int timeoutMs)
        {
            if (pid <= 0) return;
            try
            {
                Process p = Process.GetProcessById(pid);
                if (!p.WaitForExit(timeoutMs)) Log("WARN parent process did not exit within timeout; continuing");
            }
            catch (ArgumentException) { }
            catch (Exception ex) { Log("wait parent: " + ex.Message); }
            // Даём приложению несколько миллисекунд завершить освобождение файлов.
            Thread.Sleep(250);
        }

        private static int RunInstaller(string installerPath, string installDir, string logFile, int timeoutMs)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = installerPath;
            psi.Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1 /DIR=\"" + installDir + "\" /LOG=\"" + logFile + "\"";
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WorkingDirectory = Path.GetDirectoryName(installerPath);
            Log("RUN INSTALLER " + Path.GetFileName(installerPath) + " " + psi.Arguments);
            using (Process p = Process.Start(psi))
            {
                if (p == null) return -1;
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    return -2;
                }
                return p.ExitCode;
            }
        }

        private static string ReadInstalledVersion(string installDir)
        {
            try
            {
                string manifest = Path.Combine(installDir, "install.json");
                if (!File.Exists(manifest)) return null;
                InstallRecord record = UpdateJson.Deserialize<InstallRecord>(File.ReadAllBytes(manifest));
                return record == null ? null : record.Version;
            }
            catch { }
            return null;
        }

        private static bool VersionsEqual(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            try { return UpdateVersion.Parse(a).CompareTo(UpdateVersion.Parse(b)) == 0; }
            catch { return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase); }
        }

        private static string WaitForHealth(string healthFile, string expectedVersion, int timeoutSeconds)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < timeoutSeconds)
            {
                try
                {
                    if (File.Exists(healthFile))
                    {
                        string[] lines = File.ReadAllLines(healthFile);
                        if (lines.Length > 0 && VersionsEqual(lines[0].Trim(), expectedVersion)) return lines[0].Trim();
                    }
                }
                catch { }
                Thread.Sleep(200);
            }
            return null;
        }

        private static void LaunchExisting(UpdaterState state, string extraArgs)
        {
            try
            {
                string exe = Path.Combine(state.InstallDir, state.AppExeName);
                if (!File.Exists(exe)) return;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = extraArgs ?? string.Empty;
                psi.WorkingDirectory = state.InstallDir;
                psi.UseShellExecute = false;
                Process launched = Process.Start(psi);
                Log("LAUNCHED EXISTING pid=" + (launched != null ? launched.Id : -1) + " with notice");
            }
            catch (Exception ex) { Log("launch existing failed: " + ex.Message); }
        }

        private static void WriteResult(UpdaterState state, string status, string message)
        {
            try
            {
                UpdaterResult result = new UpdaterResult();
                result.Token = state.Token;
                result.Status = status;
                result.FromVersion = state.FromVersion;
                result.ToVersion = state.ToVersion;
                result.Message = message;
                result.FinishedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                string path = Path.Combine(_updatesDir, "update-result.json");
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, UpdateJson.Serialize(result), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); }
                    catch { File.Copy(tmp, path, true); try { File.Delete(tmp); } catch { } }
                }
                else File.Move(tmp, path);
                Log("RESULT status=" + status + " message=" + message);
            }
            catch (Exception ex) { Log("write result: " + ex.Message); }
        }

        private static string EscapeArg(string s)
        {
            return (s ?? string.Empty).Replace("\"", "'");
        }

        private static void Log(string message)
        {
            try
            {
                if (string.IsNullOrEmpty(_updatesDir)) return;
                Directory.CreateDirectory(_updatesDir);
                string path = Path.Combine(_updatesDir, "update.log");
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  [updater] " + message + Environment.NewLine, new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
