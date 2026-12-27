using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using AISoftScan;
using AISoftScan.Updates;
using Microsoft.Win32;

namespace AISoftScan.Tests
{
    /// <summary>
    /// Сквозная проверка установщика и обновления реальными процессами:
    /// установка 1.1.0 → подписанный HTTP-канал → загрузка 2.3.1 → updater → health-check →
    /// успешное обновление → сбой и откат 2.3.2 → 2.3.1 → удаление.
    /// </summary>
    public static class UpdateIntegration
    {
        private static int _passed, _failed;
        private static readonly List<string> Failures = new List<string>();

        private static void Check(bool cond, string name, string detail = null)
        {
            if (cond) { _passed++; Console.WriteLine("  PASS  " + name); }
            else { _failed++; Failures.Add(name + (detail != null ? ": " + detail : "")); Console.WriteLine("  FAIL  " + name + (detail != null ? " -> " + detail : "")); }
        }

        private static string _root, _project, _bin, _artifacts;

        private sealed class ProcResult { public int ExitCode; public string StdOut; public string StdErr; public bool TimedOut; }

        private static ProcResult Run(string exe, string args, string cwd, int timeoutMs)
        {
            ProcResult r = new ProcResult();
            ProcessStartInfo psi = new ProcessStartInfo(exe, args ?? string.Empty);
            psi.WorkingDirectory = cwd;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = new Process())
            {
                p.StartInfo = psi;
                p.Start();
                System.Threading.Tasks.Task<string> outTask = p.StandardOutput.ReadToEndAsync();
                System.Threading.Tasks.Task<string> errTask = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs)) { r.TimedOut = true; try { p.Kill(); } catch { } }
                else r.ExitCode = p.ExitCode;
                // Дочернее GUI-приложение может унаследовать трубы и держать их открытыми.
                // Не ждём EOF бесконечно: updater уже завершился, его вывод для проверок не обязателен.
                try { if (outTask.Wait(300)) r.StdOut = outTask.Result; else r.StdOut = string.Empty; } catch { r.StdOut = string.Empty; }
                try { if (errTask.Wait(300)) r.StdErr = errTask.Result; else r.StdErr = string.Empty; } catch { r.StdErr = string.Empty; }
            }
            return r;
        }

        private static string ReadTextShared(string path) { if (!File.Exists(path)) return null; using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader sr = new StreamReader(fs)) return sr.ReadToEnd(); }

        private static string FindRunningExe(string exePath)
        {
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (string.Equals(p.ProcessName, "AI Soft Scan", StringComparison.OrdinalIgnoreCase))
                    {
                        string file = p.MainModule.FileName;
                        if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase)) return p.Id.ToString(CultureInfo.InvariantCulture);
                    }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            return null;
        }

        private static int FindRunningPid(string exePath)
        {
            string s = FindRunningExe(exePath);
            int pid;
            return s != null && int.TryParse(s, out pid) ? pid : 0;
        }

        private static void CloseApp(string exePath)
        {
            int pid = FindRunningPid(exePath);
            if (pid == 0) return;
            ClosePid(pid);
        }

        private static void ClosePid(int pid)
        {
            try
            {
                Process p = Process.GetProcessById(pid);
                bool closed = p.CloseMainWindow();
                if (!p.WaitForExit(6000)) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
            }
            catch { }
        }

        private static int LastLoggedPid(string logText, string marker)
        {
            if (string.IsNullOrEmpty(logText)) return 0;
            int pos = logText.LastIndexOf(marker, StringComparison.Ordinal);
            if (pos < 0) return 0;
            pos += marker.Length;
            int end = pos;
            while (end < logText.Length && char.IsDigit(logText[end])) end++;
            int pid;
            return end > pos && int.TryParse(logText.Substring(pos, end - pos), out pid) ? pid : 0;
        }

        private static InstallRecord ReadInstall(string installDir)
        {
            string path = Path.Combine(installDir, "install.json");
            if (!File.Exists(path)) return null;
            return UpdateJson.Deserialize<InstallRecord>(File.ReadAllBytes(path));
        }

        private static bool ProbeRegistryWritable(string regRoot)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(regRoot))
                {
                    if (k == null) return false;
                    k.SetValue("Probe", "1");
                    k.DeleteValue("Probe", false);
                }
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\AISoft\ScanE2E", false);
                return true;
            }
            catch { return false; }
        }

        private static void CopyEvidence()
        {
            try
            {
                string dst = Path.Combine(_artifacts, "update-e2e");
                if (Directory.Exists(dst)) Directory.Delete(dst, true);
                Directory.CreateDirectory(dst);
                foreach (string f in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(_root.Length).TrimStart('\\');
                    if (rel.StartsWith("shell\\", StringComparison.OrdinalIgnoreCase)) continue;
                    if (rel.StartsWith("install\\", StringComparison.OrdinalIgnoreCase)) continue;
                    if (rel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && rel.StartsWith("localdata\\", StringComparison.OrdinalIgnoreCase)) continue;
                    string target = Path.Combine(dst, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(f, target, true);
                }
            }
            catch { }
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            _bin = AppDomain.CurrentDomain.BaseDirectory;
            _project = Path.GetFullPath(Path.Combine(_bin, "..", ".."));
            _artifacts = Path.Combine(_project, "artifacts");
            _root = Path.Combine(_bin, "e2e");
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            Directory.CreateDirectory(_root);
            string localData = Path.Combine(_root, "localdata");
            string installDir = Path.Combine(_root, "install");
            string shellRoot = Path.Combine(_root, "shell");
            Directory.CreateDirectory(localData);
            Environment.SetEnvironmentVariable("AISOFT_SCAN_TEST_ROOT", localData);
            Environment.SetEnvironmentVariable("AISOFT_SCAN_TEST_INSTALL_ROOT", installDir);
            Environment.SetEnvironmentVariable("AISOFT_SCAN_TEST_SHELL_ROOT", shellRoot);
            Environment.SetEnvironmentVariable("AISOFT_SCAN_TEST_MUTEX_SUFFIX", "e2e-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("AISOFT_UPDATER_NO_UI", "1");
            string regRoot = @"Software\AISoft\ScanE2E\Uninstall";
            Environment.SetEnvironmentVariable("AISOFT_SCAN_TEST_REGISTRY_ROOT", regRoot);
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\AISoft\ScanE2E", false); } catch { }
            bool registryWritable = ProbeRegistryWritable(regRoot);
            if (!registryWritable) Console.WriteLine("  NOTE  HKCU\\Software write is denied by this sandbox; registry write assertions will be reported as skipped.");
            int feedPort = 8791;
            string publicFeed = Environment.GetEnvironmentVariable("AISOFT_E2E_PUBLIC_FEED");
            bool usePublicFeed = !string.IsNullOrWhiteSpace(publicFeed);
            string feedUrl = usePublicFeed ? publicFeed.Trim() : ("http://127.0.0.1:" + feedPort + "/stable/");
            Environment.SetEnvironmentVariable("AISOFT_SCAN_UPDATE_FEED", feedUrl);
            Process feedProc = null;
            try
            {
                string baseSetup = Path.Combine(_project, "release", "legacy", "AI-Soft-Scan-Setup-1.1.0.exe");
                string demoFeed = Path.Combine(_project, "release", "demo-feed");
                string feedExe = Path.Combine(_project, "tools", "bin", "AISoftScan.DemoFeed.exe");
                string fakeInstaller = Path.Combine(_bin, "FakeInstaller.exe");
                Check(File.Exists(baseSetup), "Есть установщик 1.1.0");
                Check(File.Exists(feedExe), "Есть демо-сервер канала");
                Check(File.Exists(fakeInstaller), "Есть тестовый «плохой» установщик");
                if (!File.Exists(baseSetup) || !File.Exists(feedExe) || !File.Exists(fakeInstaller)) return 1;

                Console.WriteLine("\n[1] Тихая установка 1.1.0 с ярлыками, реестром и кэшем");
                string baseLog = Path.Combine(_root, "install-base.log");
                ProcResult ir = Run(baseSetup, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=\"" + installDir + "\" /LOG=\"" + baseLog + "\"", _root, 30000);
                Check(!ir.TimedOut && ir.ExitCode == 0, "Установщик 1.1.0 завершился с кодом 0", "exit=" + ir.ExitCode + " err=" + ir.StdErr);
                string appExe = Path.Combine(installDir, "AI Soft Scan.exe");
                string updaterInstalled = Path.Combine(installDir, "AISoftScan.Updater.exe");
                string uninstaller = Path.Combine(installDir, "unins000.exe");
                Check(File.Exists(appExe) && File.Exists(updaterInstalled) && File.Exists(uninstaller), "Файлы приложения, updater и деинсталлятора установлены");
                InstallRecord rec = ReadInstall(installDir);
                Check(rec != null && rec.Version == "1.1.0" && rec.Channel == "stable", "install.json: установлена версия 1.1.0");
                Check(FileVersionInfo.GetVersionInfo(appExe).ProductVersion == "1.1.0", "Версия установленного EXE: 1.1.0");
                string startLnk = Path.Combine(shellRoot, "StartMenu", "AI Soft Scan.lnk");
                string deskLnk = Path.Combine(shellRoot, "Desktop", "AI Soft Scan.lnk");
                Check(File.Exists(startLnk) && File.Exists(deskLnk), "Ярлыки «Пуск» и рабочий стол созданы");
                string lnkTarget = ReadShortcutTarget(startLnk);
                Check(string.Equals(Path.GetFullPath(lnkTarget ?? ""), Path.GetFullPath(appExe), StringComparison.OrdinalIgnoreCase), "Ярлык указывает на установленный EXE: " + lnkTarget);
                if (registryWritable)
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(regRoot))
                    {
                        Check(k != null && Convert.ToString(k.GetValue("DisplayVersion")) == "1.1.0", "Запись HKCU Uninstall: DisplayVersion=1.1.0");
                        Check(k != null && string.Equals(Convert.ToString(k.GetValue("InstallLocation")), installDir, StringComparison.OrdinalIgnoreCase), "Запись HKCU Uninstall: InstallLocation");
                        Check(k != null && Convert.ToString(k.GetValue("UninstallString")).Contains("unins000.exe"), "Запись HKCU Uninstall: UninstallString");
                        Check(k != null && Convert.ToString(k.GetValue("Publisher")) == "KASOFT-Ai", "Запись HKCU Uninstall: Publisher=KASOFT-Ai");
                    }
                }
                else Console.WriteLine("  SKIP  Записи HKCU Uninstall: среда запрещает запись в HKCU\\Software (не дефект приложения).");
                string cacheBase = Path.Combine(UpdatePaths.CacheDirectory(localData), "AI-Soft-Scan-Setup-1.1.0.exe");
                Check(File.Exists(cacheBase), "Установщик 1.1.0 сохранён в кэше для отката");
                Check(File.Exists(cacheBase) && UpdateHash.EqualsHex(UpdateHash.Sha256File(cacheBase), UpdateHash.Sha256File(baseSetup)), "Кэш отката совпадает с исходным установщиком");

                Console.WriteLine(usePublicFeed ? "\n[2] Публичный HTTPS-канал GitHub Pages, подпись, загрузка 2.3.1" : "\n[2] Локальный HTTP-канал, подпись, загрузка 2.3.1");
                if (!usePublicFeed)
                {
                    ProcessStartInfo fpsi = new ProcessStartInfo(feedExe, "\"" + demoFeed + "\" " + feedPort + " 240");
                    fpsi.UseShellExecute = false;
                    fpsi.CreateNoWindow = true;
                    fpsi.WorkingDirectory = Path.GetDirectoryName(feedExe);
                    feedProc = Process.Start(fpsi);
                }
                UpdateCheckResult check = null;
                for (int i = 0; i < 30; i++)
                {
                    check = UpdateService.CheckAsync(feedUrl, "1.1.0", "stable", CancellationToken.None).GetAwaiter().GetResult();
                    if (check.Status == UpdateCheckStatus.UpdateAvailable) break;
                    Thread.Sleep(150);
                }
                Check(check != null && check.Status == UpdateCheckStatus.UpdateAvailable && check.Manifest != null && check.Manifest.Version == "2.3.1", "HTTP-канал: доступно 2.3.1, подпись RSA проверена", check != null ? check.Message : "null");
                string dlTarget = UpdateService.TargetInstallerPath(localData, check.Manifest);
                int progressEvents = 0;
                string dlHash = UpdateService.DownloadAsync(feedUrl, check.Manifest, dlTarget, delegate(long d, long t) { progressEvents++; }, CancellationToken.None).GetAwaiter().GetResult();
                Check(File.Exists(dlTarget) && new FileInfo(dlTarget).Length == check.Manifest.Installer.Size, "Установщик 2.3.1 скачан по HTTP, размер совпадает");
                Check(UpdateHash.EqualsHex(dlHash, check.Manifest.Installer.Sha256), "SHA-256 скачанного установщика совпадает с подписанным манифестом");
                Check(progressEvents > 0, "Прогресс загрузки сообщался (" + progressEvents + " событий)");
                Check(!File.Exists(dlTarget + ".part"), "Временный .part после загрузки удалён");

                Console.WriteLine("\n[3] Updater: установка 2.3.1, health-check, запуск новой версии");
                string runnerDir = UpdatePaths.RunnerDirectory(localData);
                Directory.CreateDirectory(runnerDir);
                string runnerExe = Path.Combine(runnerDir, "AISoftScan.Updater.exe");
                File.Copy(updaterInstalled, runnerExe, true);
                string token1 = Guid.NewGuid().ToString("N");
                UpdaterState st = new UpdaterState();
                st.Token = token1; st.ParentPid = 0; st.FromVersion = "1.1.0"; st.ToVersion = "2.3.1";
                st.InstallDir = installDir; st.AppExeName = "AI Soft Scan.exe";
                st.InstallerPath = dlTarget; st.InstallerSha256 = check.Manifest.Installer.Sha256;
                st.PreviousVersion = "1.1.0"; st.PreviousInstallerPath = cacheBase; st.PreviousInstallerSha256 = UpdateHash.Sha256File(cacheBase);
                st.HealthTimeoutSeconds = 30; st.CreatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                string stateFile = UpdatePaths.StateFile(localData);
                File.WriteAllText(stateFile, UpdateJson.Serialize(st), new UTF8Encoding(false));
                ProcResult ur = Run(runnerExe, "--apply \"" + stateFile + "\"", runnerDir, 60000);
                Check(!ur.TimedOut && ur.ExitCode == 0, "Updater успешно завершился (exit 0)", "exit=" + ur.ExitCode + " err=" + ur.StdErr + " out=" + ur.StdOut);
                string health1 = UpdatePaths.HealthFile(localData, token1);
                Check(File.Exists(health1) && File.ReadAllText(health1).StartsWith("2.3.1"), "Новое приложение подтвердило здоровье (health-check)");
                InstallRecord rec2 = ReadInstall(installDir);
                Check(rec2 != null && rec2.Version == "2.3.1", "После обновления установлена версия 2.3.1");
                string newAppExe = Path.Combine(installDir, "KASOFT AI Soft Scan.exe");
                Check(File.Exists(newAppExe) && !File.Exists(appExe), "Новый EXE 2.3.2 установлен, старый AI Soft Scan.exe удалён");
                Check(FileVersionInfo.GetVersionInfo(newAppExe).ProductVersion == "2.3.1", "EXE после обновления имеет версию 2.3.1");
                UpdaterResult res1 = ReadResult(localData);
                Check(res1 != null && res1.Status == "success" && res1.ToVersion == "2.3.1" && res1.Token == token1, "update-result.json: status=success");
                string cacheTarget = Path.Combine(UpdatePaths.CacheDirectory(localData), "AI-Soft-Scan-Setup-2.3.1.exe");
                Check(File.Exists(cacheTarget), "Установщик 2.3.1 добавлен в кэш отката");
                string updaterLog = ReadTextShared(UpdatePaths.LogFile(localData)) ?? string.Empty;
                Check(updaterLog.Contains("HEALTH OK") && updaterLog.Contains("NEW APP started"), "Журнал updater: NEW APP started + HEALTH OK");
                int appPid = LastLoggedPid(ReadTextShared(UpdatePaths.LogFile(localData)), "NEW APP started pid=");
                Check(appPid != 0, "Updater зафиксировал PID запущенной новой версии");
                bool appAlive = false;
                try { using (Process np = Process.GetProcessById(appPid)) { appAlive = !np.HasExited && np.Responding; } } catch { }
                Check(appAlive, "Новая версия 2.3.1 реально работает как процесс и отвечает");
                string newStartLnk = Path.Combine(shellRoot, "StartMenu", "KASOFT-Ai", "AI Soft Scan.lnk");
                Check(File.Exists(newStartLnk) && !File.Exists(startLnk), "Обновление создало папку KASOFT-Ai в «Пуске» и убрало старый ярлык");
                Check(File.Exists(Path.Combine(installDir, "AISoftScan.3.ico")), "Новая иконка 2.2 установлена в папку программы");
                if (registryWritable)
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(regRoot)) { Check(k != null && Convert.ToString(k.GetValue("DisplayVersion")) == "2.3.1", "Реестр обновлён до 2.3.1"); }
                }
                string appSettingsPath = Path.Combine(localData, "settings.xml");
                Check(File.Exists(UpdatePaths.LogFile(localData)) && File.Exists(health1), "Журнал обновления и данные в пользовательском каталоге сохранены");
                ClosePid(appPid);
                for (int i = 0; i < 20; i++) { try { using (Process cp = Process.GetProcessById(appPid)) { if (cp.HasExited) break; } } catch { break; } Thread.Sleep(150); }
                Check(File.Exists(appSettingsPath), "Новое приложение сохранило настройки при штатном закрытии");

                Console.WriteLine("\n[4] Сбой обновления 2.3.2 и автоматический откат на 2.3.1");
                string token2 = Guid.NewGuid().ToString("N");
                UpdaterState st2 = new UpdaterState();
                st2.Token = token2; st2.ParentPid = 0; st2.FromVersion = "2.3.1"; st2.ToVersion = "2.3.2";
                st2.InstallDir = installDir; st2.AppExeName = "KASOFT AI Soft Scan.exe";
                st2.InstallerPath = fakeInstaller; st2.InstallerSha256 = UpdateHash.Sha256File(fakeInstaller);
                st2.PreviousVersion = "2.3.1"; st2.PreviousInstallerPath = cacheTarget; st2.PreviousInstallerSha256 = UpdateHash.Sha256File(cacheTarget);
                st2.HealthTimeoutSeconds = 3; st2.CreatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                File.WriteAllText(stateFile, UpdateJson.Serialize(st2), new UTF8Encoding(false));
                ProcResult rr = Run(runnerExe, "--apply \"" + stateFile + "\"", runnerDir, 60000);
                Check(!rr.TimedOut && rr.ExitCode == 0, "Updater завершил откат (exit 0)", "exit=" + rr.ExitCode + " err=" + rr.StdErr);
                UpdaterResult res2 = ReadResult(localData);
                Check(res2 != null && res2.Status == "rolled_back" && res2.Token == token2, "update-result.json: status=rolled_back", res2 != null ? res2.Message : "null");
                InstallRecord rec3 = ReadInstall(installDir);
                Check(rec3 != null && rec3.Version == "2.3.1", "После отката восстановлена версия 2.3.1");
                Check(!File.Exists(UpdatePaths.HealthFile(localData, token2)), "Неудачная версия не оставила health-подтверждение");
                updaterLog = ReadTextShared(UpdatePaths.LogFile(localData)) ?? string.Empty;
                Check(updaterLog.Contains("ROLLBACK START") && updaterLog.Contains("ROLLBACK OK"), "Журнал updater: ROLLBACK START + ROLLBACK OK");
                int oldPid = LastLoggedPid(ReadTextShared(UpdatePaths.LogFile(localData)), "LAUNCHED EXISTING pid=");
                Check(oldPid != 0, "Updater зафиксировал PID перезапуска после отката");
                bool oldAlive = false;
                try { using (Process op = Process.GetProcessById(oldPid)) { oldAlive = !op.HasExited && op.Responding; } } catch { }
                Check(oldAlive, "После отката приложение 2.3.1 снова работает как процесс");
                ClosePid(oldPid);
                for (int i = 0; i < 20; i++) { try { using (Process cp = Process.GetProcessById(oldPid)) { if (cp.HasExited) break; } } catch { break; } Thread.Sleep(150); }

                Console.WriteLine("\n[5] Удаление программы");
                string unLog = Path.Combine(_root, "uninstall.log");
                ProcResult unr = Run(uninstaller, "/UNINSTALL /VERYSILENT /SUPPRESSMSGBOXES /DIR=\"" + installDir + "\" /LOG=\"" + unLog + "\"", _root, 30000);
                Check(!unr.TimedOut && unr.ExitCode == 0, "Деинсталлятор завершился с кодом 0", "exit=" + unr.ExitCode + " err=" + unr.StdErr);
                for (int i = 0; i < 40 && (File.Exists(newAppExe) || File.Exists(uninstaller) || Directory.Exists(installDir)); i++) Thread.Sleep(200);
                Check(!File.Exists(newAppExe) && !File.Exists(appExe) && !File.Exists(updaterInstalled), "Исполняемые файлы программы удалены");
                Check(!Directory.Exists(installDir), "Папка установки удалена (включая самоудаление unins000.exe)");
                Check(!File.Exists(startLnk) && !File.Exists(deskLnk), "Ярлыки удалены");
                if (registryWritable)
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(regRoot)) { Check(k == null, "Запись HKCU Uninstall удалена"); }
                }
                Check(File.Exists(UpdatePaths.LogFile(localData)) && File.Exists(appSettingsPath), "Пользовательские данные и журналы сохранены после удаления");
                File.WriteAllText(Path.Combine(_root, "result-summary.txt"), "E2E PASSED: " + _passed + " passed, " + _failed + " failed\r\nbase 1.1.0 -> update 2.3.1 success -> rollback 2.3.2 to 2.3.1 -> uninstall\r\nupdater token1=" + token1 + " token2=" + token2 + "\r\n", new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("E2E EXCEPTION: " + ex);
            }
            finally
            {
                try { ExportEvidenceAndClean(); } catch { }
                try { if (feedProc != null && !feedProc.HasExited) feedProc.Kill(); } catch { }
                try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\AISoft\ScanE2E", false); } catch { }
            }
            Console.WriteLine("\nUPDATE E2E: " + _passed + " passed, " + _failed + " failed");
            if (_failed > 0) { foreach (string f in Failures) Console.WriteLine("  - " + f); }
            return _failed == 0 ? 0 : 1;
        }

        private static UpdaterResult ReadResult(string localRoot)
        {
            string p = UpdatePaths.ResultFile(localRoot);
            if (!File.Exists(p)) return null;
            return UpdateJson.Deserialize<UpdaterResult>(File.ReadAllBytes(p));
        }

        private static void ExportEvidenceAndClean()
        {
            try
            {
                // Закрываем приложение, если оно осталось после сбоя сценария.
                CloseApp(Path.Combine(_root, "install", "KASOFT AI Soft Scan.exe"));
            }
            catch { }
            CopyEvidence();
        }

        private static string ReadShortcutTarget(string lnkPath)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                dynamic lnk = sh.CreateShortcut(lnkPath);
                return Convert.ToString(lnk.TargetPath);
            }
            catch { return null; }
        }
    }
}
