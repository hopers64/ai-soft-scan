using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Security.Principal;
using System.Text;
using System.Threading;
using AISoftScan.Updates;
using Microsoft.Win32;

namespace AISoftScan.Setup
{
    public sealed class InstallerOptions
    {
        public bool Silent;
        public bool Uninstall;
        public bool Update;
        public bool NoShortcuts;
        public bool NoRegistry;
        public bool NoLaunch;
        public bool DesktopShortcut = true;
        public bool LaunchAfterInstall = true;
        public string InstallDir;
        public string LogPath;
        public bool ExplicitDir;
        public bool IsElevated;
        public bool MachineWide;
        public string ResultPath;
        public string ProgressPath;
    }

    [DataContract]
    public sealed class InstallOutcome
    {
        [DataMember(Name = "success", Order = 1)] public bool Success;
        [DataMember(Name = "usedFallbackLocation", Order = 2)] public bool UsedFallbackLocation;
        [DataMember(Name = "message", Order = 3)] public string Message = string.Empty;
        [DataMember(Name = "installDir", Order = 4)] public string InstallDir = string.Empty;
        [DataMember(Name = "warnings", Order = 5)] public List<string> Warnings = new List<string>();
        [DataMember(Name = "machineWide", Order = 6)] public bool MachineWide;
    }

    public static class InstallerCore
    {
        public const string AppExeName = "KASOFT AI Soft Scan.exe";
        public const string LegacyAppExeName = "AI Soft Scan.exe";
        public const string UpdaterExeName = "AISoftScan.Updater.exe";
        public const string IconFileName = "AISoftScan.3.ico";
        public const string UninstallerExeName = "unins000.exe";
        public const string DefaultUninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AISoftScan";
        public const string UninstallKeyGuid = "{8D6A2C91-7A8F-4E31-9C6C-2A1D6A9B1F10}";

        public static string UninstallKeyPath
        {
            get
            {
                string test = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_REGISTRY_ROOT");
                return !string.IsNullOrWhiteSpace(test) ? test : DefaultUninstallKeyPath;
            }
        }

        public static InstallerOptions ParseArgs(string[] args)
        {
            InstallerOptions o = new InstallerOptions();
            foreach (string raw in args)
            {
                string a = raw ?? string.Empty;
                string low = a.ToLowerInvariant();
                if (low == "/verysilent" || low == "/silent" || low == "-verysilent" || low == "--silent") o.Silent = true;
                else if (low == "/uninstall" || low == "--uninstall") o.Uninstall = true;
                else if (low == "/update=1" || low == "--update") o.Update = true;
                else if (low == "/noshortcuts" || low == "--no-shortcuts") o.NoShortcuts = true;
                else if (low == "/noreg" || low == "--no-registry") o.NoRegistry = true;
                else if (low == "/nolaunch" || low == "--no-launch") { o.NoLaunch = true; o.LaunchAfterInstall = false; }
                else if (low == "/allusers=1" || low == "/machine=1" || low == "--all-users") o.MachineWide = true;
                else if (low == "/elevated=1" || low == "--elevated") o.IsElevated = true;
                if (low.StartsWith("/dir=")) { o.InstallDir = Unquote(a.Substring(5)); o.ExplicitDir = true; }
                else if (low.StartsWith("/log=")) { o.LogPath = Unquote(a.Substring(5)); }
                else if (low.StartsWith("/result=")) { o.ResultPath = Unquote(a.Substring(8)); }
                else if (low.StartsWith("/progress=")) { o.ProgressPath = Unquote(a.Substring(10)); }
            }
            return o;
        }

        private static string Unquote(string s)
        {
            string r = (s ?? string.Empty).Trim();
            if (r.Length >= 2 && r[0] == '"' && r[r.Length - 1] == '"') r = r.Substring(1, r.Length - 2);
            return r;
        }

        public static string LocalDataRoot()
        {
            string test = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_ROOT");
            if (!string.IsNullOrWhiteSpace(test)) return Path.GetFullPath(test);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AISoft", "Scan");
        }

        public static string DefaultInstallDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_INSTALL_ROOT");
                if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "AISoftScan");
            }
        }

        public static string MachineDefaultInstallDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_INSTALL_ROOT");
                if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "AISoftScan");
            }
        }

        public static string ResolveInstallDir(InstallerOptions options, bool preferRegistry)
        {
            if (options != null && !string.IsNullOrWhiteSpace(options.InstallDir)) return Path.GetFullPath(options.InstallDir);
            if (preferRegistry)
            {
                string existing = ReadRegistryString("InstallLocation");
                if (!string.IsNullOrWhiteSpace(existing) && Directory.Exists(existing)) return existing;
            }
            string installEnv = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_INSTALL_ROOT");
            if (!string.IsNullOrWhiteSpace(installEnv)) return Path.GetFullPath(installEnv);
            return (options != null && options.MachineWide) ? MachineDefaultInstallDir : DefaultInstallDir;
        }

        public static bool IsCurrentProcessElevated()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        public static bool CanPrepareDirectory(string dir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dir)) return false;
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".aisoft-write-probe-" + Guid.NewGuid().ToString("N"));
                using (FileStream fs = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                    fs.WriteByte(0);
                }
                return true;
            }
            catch { return false; }
        }

        public static string StartMenuShortcutPath(bool machineWide = false)
        {
            string test = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_SHELL_ROOT");
            string dir;
            if (!string.IsNullOrWhiteSpace(test)) dir = Path.Combine(test, "StartMenu");
            else if (machineWide) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs");
            else dir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            return Path.Combine(dir, "KASOFT-Ai", "AI Soft Scan.lnk");
        }

        private static string LegacyStartMenuShortcutPath(bool machineWide)
        {
            string test = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_SHELL_ROOT");
            string dir;
            if (!string.IsNullOrWhiteSpace(test)) dir = Path.Combine(test, "StartMenu");
            else if (machineWide) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs");
            else dir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            return Path.Combine(dir, "AI Soft Scan.lnk");
        }

        public static string DesktopShortcutPath(bool machineWide = false)
        {
            string test = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_SHELL_ROOT");
            string dir;
            if (!string.IsNullOrWhiteSpace(test)) dir = Path.Combine(test, "Desktop");
            else if (machineWide) dir = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            else dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Path.Combine(dir, "AI Soft Scan.lnk");
        }

        public static InstallOutcome Install(InstallerOptions options, Action<string> progress = null)
        {
            if (options == null) options = new InstallerOptions();
            InstallOutcome outcome = new InstallOutcome();
            List<string> log = new List<string>();
            Action<string> L = delegate(string m) { string line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + m; log.Add(line); try { if (!string.IsNullOrWhiteSpace(options.LogPath)) { string d = Path.GetDirectoryName(Path.GetFullPath(options.LogPath)); if (!string.IsNullOrEmpty(d)) Directory.CreateDirectory(d); File.AppendAllText(options.LogPath, line + Environment.NewLine, new UTF8Encoding(false)); } } catch { } };
            Action<int, string> R = delegate(int percent, string message)
            {
                if (progress != null) { try { progress(message); } catch { } }
                try
                {
                    if (!string.IsNullOrWhiteSpace(options.ProgressPath))
                    {
                        string path = Path.GetFullPath(options.ProgressPath);
                        string dir = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        File.WriteAllText(path, percent.ToString(CultureInfo.InvariantCulture) + "\n" + message, new UTF8Encoding(false));
                    }
                }
                catch { }
            };
            try
            {
                string version = BuildInfo.Version;
                string installDir = ResolveInstallDir(options, true);
                outcome.InstallDir = installDir;
                outcome.MachineWide = options.MachineWide;
                L("Install start version=" + version + " dir=" + installDir + " silent=" + options.Silent + " update=" + options.Update + " machineWide=" + options.MachineWide + " elevated=" + IsCurrentProcessElevated());
                R(5, "Подготовка папки установки…");
                Directory.CreateDirectory(installDir);
                Assembly asm = Assembly.GetExecutingAssembly();
                byte[] appBytes = ReadResource(asm, "AISoftScan.Setup.Payload.App.exe", true);
                byte[] updaterBytes = ReadResource(asm, "AISoftScan.Setup.Payload.Updater.exe", true);
                string readme = Encoding.UTF8.GetString(ReadResource(asm, "AISoftScan.Setup.Payload.Readme.txt", false));
                byte[] iconBytes = ReadResource(asm, "AISoftScan.Setup.Payload.Icon.ico", false);
                byte[] legacyBytes = ReadResource(asm, "AISoftScan.Setup.Payload.Legacy.exe", false);
                string appTarget = Path.Combine(installDir, AppExeName);
                string updaterTarget = Path.Combine(installDir, UpdaterExeName);
                string iconTarget = Path.Combine(installDir, IconFileName);
                string legacyTarget = Path.Combine(installDir, LegacyAppExeName);
                string appTemp = appTarget + ".new";
                string updaterTemp = updaterTarget + ".new";
                WriteFileDurable(appTemp, appBytes);
                R(18, "Распаковка приложения и агента обновлений…");
                WriteFileDurable(updaterTemp, updaterBytes);
                R(30, "Устанавливаем приложение и агент обновлений…");
                // Оба новых файла уже подготовлены; заменяем целиком.
                File.Copy(appTemp, appTarget, true);
                File.Copy(updaterTemp, updaterTarget, true);
                TryDelete(appTemp); TryDelete(updaterTemp);
                WriteFileDurable(iconTarget, iconBytes);
                // Совместимость со старым updater: он запускает AI Soft Scan.exe. Это лёгкий мостик к новому EXE;
                // новое приложение удаляет его при первом запуске, чтобы старый путь не оставался в кэше оболочки.
                WriteFileDurable(legacyTarget, legacyBytes);
                TryDelete(legacyTarget + ".running");
                TryDelete(Path.Combine(installDir, "AISoftScan.2.ico"));
                string readmeTarget = Path.Combine(installDir, "README.txt");
                File.WriteAllText(readmeTarget, readme, new UTF8Encoding(false));
                InstallRecord record = new InstallRecord();
                record.Version = version;
                record.Channel = BuildInfo.Channel;
                record.AppExe = AppExeName;
                record.UpdaterExe = UpdaterExeName;
                record.InstallDir = installDir;
                record.InstalledUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                record.MachineWide = options.MachineWide;
                WriteTextAtomic(Path.Combine(installDir, "install.json"), UpdateJson.Serialize(record));
                R(46, "Файлы приложения записаны");
                L("Payload copied: app=" + appBytes.Length + " updater=" + updaterBytes.Length);

                string self = Assembly.GetExecutingAssembly().Location;
                string uninstaller = Path.Combine(installDir, UninstallerExeName);
                try { File.Copy(self, uninstaller, true); L("Uninstaller copied"); }
                catch (Exception ex) { outcome.Warnings.Add("Не удалось создать деинсталлятор: " + ex.Message); L("WARN uninstaller: " + ex.Message); }
                R(56, "Деинсталлятор подготовлен");

                // Копия установщика для автоматического отката.
                try
                {
                    string cacheDir = Path.Combine(UpdatePaths.CacheDirectory(LocalDataRoot()));
                    Directory.CreateDirectory(cacheDir);
                    string cacheFile = Path.Combine(cacheDir, "AI-Soft-Scan-Setup-" + version + ".exe");
                    if (!PathsEqual(cacheFile, self)) File.Copy(self, cacheFile, true);
                    L("Installer cached for rollback: " + cacheFile);
                }
                catch (Exception ex) { outcome.Warnings.Add("Кэш установщика не создан: " + ex.Message); L("WARN cache: " + ex.Message); }
                R(66, "Резервная копия для отката сохранена");

                if (!options.NoShortcuts)
                {
                    R(75, "Создаём ярлыки и обновляем иконку…");
                    if (CreateShortcut(StartMenuShortcutPath(options.MachineWide), appTarget, installDir, "AI Soft Scan — сканирование документов", iconTarget)) L("Shortcut Start Menu created");
                    else outcome.Warnings.Add("Ярлык в меню «Пуск» не создан: среда запуска запрещает запись в меню. Запускайте «" + AppExeName + "» из папки установки.");
                    TryDelete(LegacyStartMenuShortcutPath(options.MachineWide));
                    RemoveStalePinnedShortcuts(appTarget, L);
                    if (options.DesktopShortcut)
                    {
                        if (CreateShortcut(DesktopShortcutPath(options.MachineWide), appTarget, installDir, "AI Soft Scan — сканирование документов", iconTarget)) L("Shortcut Desktop created");
                        else outcome.Warnings.Add("Ярлык на рабочем столе не создан: среда запуска запрещает запись. Запускайте «" + AppExeName + "» из папки установки.");
                    }
                }
                if (!options.NoRegistry)
                {
                    try
                    {
                        WriteUninstallRegistry(version, installDir, uninstaller, appBytes.Length + updaterBytes.Length + readme.Length, record.InstalledUtc, options.MachineWide);
                        L("Registry uninstall entry written");
                    }
                    catch (Exception ex) { outcome.Warnings.Add("Запись в реестр не выполнена: " + ex.Message); L("WARN registry: " + ex.Message); }
                }
                R(92, "Обновляем запись программы в системе…");
                NotifyShellIconChanged(installDir, StartMenuShortcutPath(options.MachineWide), iconTarget);
                outcome.Success = true;
                outcome.Message = "AI Soft Scan " + version + " установлен.";
                R(100, "Установка завершена");
                L("Install success, warnings=" + outcome.Warnings.Count);
                return outcome;
            }
            catch (Exception ex)
            {
                outcome.Success = false;
                outcome.Message = ex.Message;
                L("ERROR " + ex);
                return outcome;
            }
        }

        public static InstallOutcome Uninstall(InstallerOptions options, Action<string> progress = null)
        {
            if (options == null) options = new InstallerOptions();
            InstallOutcome outcome = new InstallOutcome();
            List<string> log = new List<string>();
            Action<string> L = delegate(string m) { string line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + m; log.Add(line); try { if (!string.IsNullOrWhiteSpace(options.LogPath)) { string d = Path.GetDirectoryName(Path.GetFullPath(options.LogPath)); if (!string.IsNullOrEmpty(d)) Directory.CreateDirectory(d); File.AppendAllText(options.LogPath, line + Environment.NewLine, new UTF8Encoding(false)); } } catch { } };
            try
            {
                string installDir = ResolveInstallDir(options, true);
                outcome.InstallDir = installDir;
                outcome.MachineWide = options.MachineWide;
                L("Uninstall start dir=" + installDir + " machineWide=" + options.MachineWide + " elevated=" + IsCurrentProcessElevated());
                if (progress != null) progress("Удаляем ярлыки и записи программы…");
                if (!options.NoShortcuts)
                {
            TryDelete(StartMenuShortcutPath(options.MachineWide));
            TryDelete(LegacyStartMenuShortcutPath(options.MachineWide));
            try { string folder = Path.GetDirectoryName(StartMenuShortcutPath(options.MachineWide)); if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder); } catch { }
            TryDelete(DesktopShortcutPath(options.MachineWide));
                }
                if (!options.NoRegistry)
                {
                    try { RegistryHive(options.MachineWide).DeleteSubKeyTree(UninstallKeyPath, false); L("Registry key removed"); }
                    catch (Exception ex) { outcome.Warnings.Add("Не удалось удалить запись реестра: " + ex.Message); L("WARN registry delete: " + ex.Message); }
                }
                string running = Assembly.GetExecutingAssembly().Location;
                string[] names = new string[] { AppExeName, LegacyAppExeName, LegacyAppExeName + ".running", UpdaterExeName, IconFileName, "AISoftScan.2.ico", "README.txt", "install.json", AppExeName + ".new", UpdaterExeName + ".new" };
                foreach (string name in names)
                {
                    string path = Path.Combine(installDir, name);
                    if (!PathsEqual(path, running)) TryDelete(path);
                }
                string uninstaller = Path.Combine(installDir, UninstallerExeName);
                if (PathsEqual(running, uninstaller))
                {
                    ScheduleSelfDelete(running, installDir);
                    L("Scheduled uninstaller self-delete");
                }
                else
                {
                    TryDelete(uninstaller);
                    try { if (Directory.Exists(installDir) && Directory.GetFileSystemEntries(installDir).Length == 0) Directory.Delete(installDir, false); } catch { }
                }
                outcome.Success = true;
                outcome.Message = "AI Soft Scan удалён. Настройки и сканы пользователя сохранены.";
                if (progress != null) progress(outcome.Message);
                L("Uninstall success, warnings=" + outcome.Warnings.Count);
                return outcome;
            }
            catch (Exception ex)
            {
                outcome.Success = false;
                outcome.Message = ex.Message;
                L("ERROR " + ex);
                return outcome;
            }
        }

        public static bool IsInstalledMachineWide(string installDir)
        {
            try
            {
                string path = Path.Combine(installDir, "install.json");
                if (!File.Exists(path)) return false;
                InstallRecord rec = UpdateJson.Deserialize<InstallRecord>(File.ReadAllBytes(path));
                return rec != null && rec.MachineWide;
            }
            catch { return false; }
        }

        private static void ApplyInstalledScope(InstallerOptions options)
        {
            if (options == null || options.MachineWide) return;
            try
            {
                string dir = ResolveInstallDir(options, false);
                if (IsInstalledMachineWide(dir)) options.MachineWide = true;
            }
            catch { }
        }

        public static bool RequiresElevation(InstallerOptions options)
        {
            if (options == null || options.IsElevated || IsCurrentProcessElevated()) return false;
            if (options.MachineWide) return true;
            string dir = ResolveInstallDir(options, false);
            return !CanPrepareDirectory(dir);
        }

        /// <summary>Установка с автоматическим запросом UAC, только если выбранная папка или общий режим этого требуют.</summary>
        public static InstallOutcome InstallSmart(InstallerOptions options, Action<string> progress = null)
        {
            if (options == null) options = new InstallerOptions();
            ApplyInstalledScope(options);
            if (RequiresElevation(options)) return RunElevated(options, false, progress);
            return Install(options, progress);
        }

        public static InstallOutcome UninstallSmart(InstallerOptions options, Action<string> progress = null)
        {
            if (options == null) options = new InstallerOptions();
            try
            {
                string dir = ResolveInstallDir(options, true);
                if (!options.MachineWide && IsInstalledMachineWide(dir)) options.MachineWide = true;
            }
            catch { }
            if (RequiresElevation(options)) return RunElevated(options, true, progress);
            return Uninstall(options, progress);
        }

        private static InstallOutcome RunElevated(InstallerOptions options, bool uninstall, Action<string> progress)
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            string dir = ResolveInstallDir(options, false);
            string baseName = "AISoftScan-setup-" + Guid.NewGuid().ToString("N");
            string resultPath = options.ResultPath;
            bool tempResult = string.IsNullOrWhiteSpace(resultPath);
            if (tempResult) resultPath = Path.Combine(Path.GetTempPath(), baseName + ".json");
            string logPath = options.LogPath;
            bool tempLog = string.IsNullOrWhiteSpace(logPath);
            if (tempLog) logPath = Path.Combine(Path.GetTempPath(), baseName + ".log");
            if (progress != null) progress(uninstall ? "Требуются права администратора для удаления. Подтвердите запрос UAC…" : "Требуются права администратора. Подтвердите запрос UAC…");
            StringBuilder args = new StringBuilder();
            if (uninstall) args.Append("/UNINSTALL ");
            args.Append("/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ELEVATED=1 ");
            args.Append("/DIR=" + QuoteArg(dir) + " ");
            if (options.MachineWide) args.Append("/ALLUSERS=1 ");
            if (options.Update) args.Append("/UPDATE=1 ");
            if (options.NoShortcuts) args.Append("/NOSHORTCUTS ");
            if (options.NoRegistry) args.Append("/NOREG ");
            args.Append("/LOG=" + QuoteArg(logPath) + " ");
            args.Append("/RESULT=" + QuoteArg(resultPath));
            InstallOutcome outcome = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args.ToString());
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi))
                {
                    if (p == null)
                    {
                        outcome = new InstallOutcome();
                        outcome.Message = "Не удалось запустить установщик с правами администратора.";
                    }
                    else
                    {
                        p.WaitForExit();
                        try
                        {
                            if (File.Exists(resultPath)) outcome = UpdateJson.Deserialize<InstallOutcome>(File.ReadAllBytes(resultPath));
                        }
                        catch { }
                        if (outcome == null)
                        {
                            outcome = new InstallOutcome();
                            outcome.Success = p.ExitCode == 0;
                            outcome.InstallDir = dir;
                            outcome.MachineWide = options.MachineWide;
                            outcome.Message = p.ExitCode == 0
                                ? (uninstall ? "AI Soft Scan удалён." : "AI Soft Scan " + BuildInfo.Version + " установлен.")
                                : (uninstall ? "Удаление не выполнено (код " + p.ExitCode + ")." : "Установка не выполнена (код " + p.ExitCode + ").");
                            if (!outcome.Success)
                            {
                                string errorLine = ReadLastError(logPath);
                                if (!string.IsNullOrEmpty(errorLine)) outcome.Message += " " + errorLine;
                            }
                        }
                    }
                }
            }
            catch (Win32Exception ex)
            {
                outcome = new InstallOutcome();
                outcome.InstallDir = dir;
                outcome.MachineWide = options.MachineWide;
                outcome.Message = ex.NativeErrorCode == 1223
                    ? "Операция отменена: не получены права администратора. Выберите папку, доступную для записи (например, в профиле или на диске D:), либо согласуйте запрос UAC."
                    : "Не удалось запросить права администратора: " + ex.Message + ". Выберите папку, доступную для записи.";
            }
            catch (Exception ex)
            {
                outcome = new InstallOutcome();
                outcome.InstallDir = dir;
                outcome.MachineWide = options.MachineWide;
                outcome.Message = "Ошибка запуска установщика с правами администратора: " + ex.Message;
            }
            if (outcome == null) { outcome = new InstallOutcome(); outcome.Message = "Установщик не вернул результат."; }
            if (string.IsNullOrEmpty(outcome.InstallDir)) outcome.InstallDir = dir;
            outcome.MachineWide = options.MachineWide;
            if (tempResult) TryDelete(resultPath);
            if (tempLog) TryDelete(logPath);
            return outcome;
        }

        private static string ReadLastError(string logPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(logPath) || !File.Exists(logPath)) return null;
                string[] lines = File.ReadAllLines(logPath);
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string line = lines[i].Trim();
                    int pos = line.IndexOf("ERROR ", StringComparison.Ordinal);
                    if (pos >= 0)
                    {
                        string tail = line.Substring(pos + 6).Trim();
                        int nl = tail.IndexOf('\n');
                        if (nl > 0) tail = tail.Substring(0, nl);
                        return tail.Length > 260 ? tail.Substring(0, 260) + "…" : tail;
                    }
                }
            }
            catch { }
            return null;
        }

        public static void WriteOutcomeFile(string path, InstallOutcome outcome)
        {
            if (string.IsNullOrWhiteSpace(path) || outcome == null) return;
            try
            {
                string full = Path.GetFullPath(path);
                string dir = Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(full, UpdateJson.Serialize(outcome), new UTF8Encoding(false));
            }
            catch { }
        }

        private static string QuoteArg(string value)
        {
            string v = (value ?? string.Empty);
            if (v.EndsWith("\\", StringComparison.Ordinal)) v += "\\";
            return "\"" + v + "\"";
        }

        private static RegistryKey RegistryHive(bool machineWide)
        {
            bool testRoot = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_REGISTRY_ROOT"));
            return (machineWide && !testRoot) ? Registry.LocalMachine : Registry.CurrentUser;
        }

        private static void WriteUninstallRegistry(string version, string installDir, string uninstaller, long estimatedBytes, string installedUtc, bool machineWide)
        {
            using (RegistryKey key = RegistryHive(machineWide).CreateSubKey(UninstallKeyPath))
            {
                if (key == null) throw new InvalidOperationException("Не удалось открыть раздел реестра " + (machineWide ? "HKLM" : "HKCU") + ".");
                key.SetValue("DisplayName", "AI Soft Scan", RegistryValueKind.String);
                key.SetValue("DisplayVersion", version, RegistryValueKind.String);
                key.SetValue("Publisher", BuildInfo.Publisher, RegistryValueKind.String);
                key.SetValue("DisplayIcon", Path.Combine(installDir, AppExeName) + ",0", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                string scopeArg = machineWide ? " /ALLUSERS=1" : string.Empty;
                key.SetValue("UninstallString", "\"" + uninstaller + "\" /UNINSTALL" + scopeArg, RegistryValueKind.String);
                key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /UNINSTALL /VERYSILENT /SUPPRESSMSGBOXES" + scopeArg, RegistryValueKind.String);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), RegistryValueKind.String);
                key.SetValue("EstimatedSize", (int)Math.Max(1, estimatedBytes / 1024), RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("Comments", "Сканирование документов для Kayocera MA2001w. " + BuildInfo.Publisher, RegistryValueKind.String);
            }
        }

        private static string ReadRegistryString(string name)
        {
            RegistryKey[] hives = new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine };
            foreach (RegistryKey hive in hives)
            {
                if (hive == Registry.LocalMachine && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_REGISTRY_ROOT"))) continue;
                try
                {
                    using (RegistryKey key = hive.OpenSubKey(UninstallKeyPath))
                    {
                        if (key == null) continue;
                        object v = key.GetValue(name);
                        if (v != null) return Convert.ToString(v);
                    }
                }
                catch { }
            }
            return null;
        }

        private static bool CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description, string iconPath)
        {
            try
            {
                string dir = Path.GetDirectoryName(shortcutPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic lnk = shell.CreateShortcut(shortcutPath);
                lnk.TargetPath = targetPath;
                lnk.WorkingDirectory = workingDir;
                lnk.IconLocation = ((!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath)) ? iconPath : targetPath) + ",0";
                lnk.Description = description;
                lnk.Save();
                return File.Exists(shortcutPath);
            }
            catch { return false; }
        }

        private static byte[] ReadResource(Assembly asm, string name, bool expectExecutable)
        {
            using (Stream stream = asm.GetManifestResourceStream(name))
            {
                if (stream == null) throw new InvalidOperationException("Встроенный ресурс установщика не найден: " + name);
                using (MemoryStream ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    byte[] data = ms.ToArray();
                    if (expectExecutable && (data.Length < 2 || data[0] != (byte)'M' || data[1] != (byte)'Z')) throw new InvalidOperationException("Повреждён встроенный исполняемый файл: " + name);
                    return data;
                }
            }
        }

        private static void WriteFileDurable(string path, byte[] bytes)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
        }

        private static void WriteTextAtomic(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, null); }
                catch
                {
                    // На некоторых файловых системах ReplaceFile недоступен — используем безопасный fallback.
                    File.Copy(tmp, path, true);
                    TryDelete(tmp);
                }
            }
            else File.Move(tmp, path);
        }

        private static bool PathsEqual(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHChangeNotify")]
        private static extern void SHChangeNotifyPath(int eventId, int flags, string item1, string item2);

        private static void NotifyShellIconChanged(string installDir, string shortcutPath, string iconPath)
        {
            try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
            try { SHChangeNotifyPath(0x00001000, 0x0005, Path.GetDirectoryName(shortcutPath), null); } catch { }
            try { SHChangeNotifyPath(0x00001000, 0x0005, installDir, null); } catch { }
            try { SHChangeNotifyPath(0x00002000, 0x0005, shortcutPath, null); } catch { }
            try { SHChangeNotifyPath(0x00002000, 0x0005, iconPath, null); } catch { }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "ie4uinit.exe");
                psi.Arguments = "-show";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);
            }
            catch { }
        }

        /// <summary>
        /// Убирает старые закреплённые ярлыки «Пуск»/панели задач, которые хранят прежний значок.
        /// Новый ярлык лежит в папке «KASOFT-Ai» меню «Пуск».
        /// </summary>
        private static void RemoveStalePinnedShortcuts(string appTarget, Action<string> log)
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_SHELL_ROOT"))) return;
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrWhiteSpace(appData)) return;
                string[] dirs = new string[]
                {
                    Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\StartMenu"),
                    Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar")
                };
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                dynamic shell = Activator.CreateInstance(shellType);
                foreach (string dir in dirs)
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (string lnk in Directory.GetFiles(dir, "*.lnk"))
                    {
                        try
                        {
                            dynamic sc = shell.CreateShortcut(lnk);
                            string target = Convert.ToString(sc.TargetPath) ?? string.Empty;
                            string targetName = Path.GetFileName(target);
                            if (string.Equals(targetName, AppExeName, StringComparison.OrdinalIgnoreCase) || string.Equals(targetName, LegacyAppExeName, StringComparison.OrdinalIgnoreCase))
                            {
                                File.Delete(lnk);
                                log("Stale pinned shortcut removed: " + Path.GetFileName(lnk));
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static void ScheduleSelfDelete(string runningExe, string installDir)
        {
            try
            {
                string args = "/c timeout /t 2 /nobreak >nul & del /f /q \"" + runningExe + "\" & rmdir \"" + installDir + "\" 2>nul";
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch { }
        }
    }
}
