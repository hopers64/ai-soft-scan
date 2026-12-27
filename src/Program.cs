using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace AISoftScan
{
    public static class Program
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        [STAThread]
        public static int Main(string[] args)
        {
            bool createdNew = false;
            Mutex mutex = null;
            try
            {
                if (args != null)
                {
                    foreach (string a in args)
                    {
                        if (string.Equals(a, "--background-update-check", StringComparison.OrdinalIgnoreCase)) return BackgroundUpdateRunner.Run();
                    }
                }
                string mutexName = "Local\\AISoft.Scan.SingleInstance";
                string testMutexSuffix = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_MUTEX_SUFFIX");
                if (!string.IsNullOrWhiteSpace(testMutexSuffix)) mutexName += "." + testMutexSuffix.Trim();
                mutex = new Mutex(true, mutexName, out createdNew);
                if (!createdNew)
                {
                    MessageBox.Show("AI Soft Scan уже запущен. Переключитесь на открытое окно приложения.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
                    return 0;
                }
                try { SetCurrentProcessExplicitAppUserModelID("KASOFT.Ai.AISoftScan.3"); } catch { }
                try
                {
                    string currentExe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                    string legacyExe = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(currentExe), "AI Soft Scan.exe");
                    if (!string.Equals(currentExe, legacyExe, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(legacyExe)) System.IO.File.Delete(legacyExe);
                }
                catch { }
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += OnDispatcherException;
                AppDomain.CurrentDomain.UnhandledException += OnDomainException;
                TaskScheduler.UnobservedTaskException += OnTaskException;
                ThemeLoader.Load(SettingsStore.Load().Theme);
                MainWindow window = new MainWindow();
                app.MainWindow = window;
                app.Run(window);
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Критическая ошибка запуска", ex);
                try
                {
                    MessageBox.Show("Не удалось запустить AI Soft Scan.\n\n" + ex.Message + "\n\nПодробности записаны в журнал приложения.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch { }
                return 1;
            }
            finally
            {
                if (mutex != null)
                {
                    try { if (createdNew) mutex.ReleaseMutex(); } catch { }
                    try { mutex.Dispose(); } catch { }
                }
            }
        }

        private static void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log.Error("Необработанная ошибка интерфейса", e.Exception);
            e.Handled = true;
            try
            {
                MessageBox.Show("Произошла непредвиденная ошибка: " + e.Exception.Message + "\n\nПриложение продолжит работу. Подробности сохранены в журнале.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch { }
        }

        private static void OnDomainException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception ex = e.ExceptionObject as Exception;
            Log.Error("Необработанная ошибка процесса", ex ?? new Exception("Неизвестная ошибка"));
        }

        private static void OnTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            Log.Error("Необработанная ошибка фоновой задачи", e.Exception);
            e.SetObserved();
        }
    }
}
