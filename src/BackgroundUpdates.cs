using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using AISoftScan.Updates;

namespace AISoftScan
{
    /// <summary>Фоновая задача Windows: при входе в систему проверяет канал и заранее скачивает проверенное обновление.</summary>
    public static class BackgroundUpdateRunner
    {
        public static int Run()
        {
            try
            {
                AppSettings settings = SettingsStore.Load();
                if (!settings.BackgroundUpdateCheck) return 0;
                string feed = UpdateService.ResolveFeedUrl(settings);
                if (string.IsNullOrWhiteSpace(feed)) return 0;
                UpdateCheckResult check = UpdateService.CheckAsync(feed, BuildInfo.Version, BuildInfo.Channel, CancellationToken.None).GetAwaiter().GetResult();
                if (check.Status != UpdateCheckStatus.UpdateAvailable || check.Manifest == null) return 0;
                string target = UpdateService.TargetInstallerPath(AppPaths.LocalDataDirectory, check.Manifest);
                if (!File.Exists(target) || new FileInfo(target).Length != check.Manifest.Installer.Size || !UpdateHash.EqualsHex(UpdateHash.Sha256File(target), check.Manifest.Installer.Sha256))
                {
                    UpdateService.DownloadAsync(feed, check.Manifest, target, null, CancellationToken.None).GetAwaiter().GetResult();
                }
                Log.Write("BACKGROUND UPDATE: версия " + check.Manifest.Version + " заранее загружена и проверена; установится после подтверждения в приложении.");
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Фоновая проверка обновлений", ex);
                return 1;
            }
        }
    }

    public static class BackgroundUpdateTask
    {
        public const string TaskName = "AISoftScanBackgroundUpdate";

        public static bool Apply(bool enabled, out string error)
        {
            error = null;
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe");
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                if (enabled) psi.Arguments = "/Create /F /SC ONLOGON /TN \"" + TaskName + "\" /TR \"\\\"" + exe + "\\\" --background-update-check\"";
                else psi.Arguments = "/Delete /F /TN \"" + TaskName + "\"";
                using (Process p = Process.Start(psi))
                {
                    if (p == null) { error = "Не удалось запустить планировщик заданий."; return false; }
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } error = "Планировщик заданий не ответил."; return false; }
                    if (p.ExitCode != 0)
                    {
                        error = "Планировщик заданий вернул код " + p.ExitCode + ". Задача: " + TaskName + ".";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }
}
