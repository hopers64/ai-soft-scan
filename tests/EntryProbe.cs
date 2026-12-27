using System;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace AISoftScan.Tests
{
    /// <summary>Краткий smoke-тест настоящей точки входа Program.Main: окно создаётся, цикл сообщений работает, приложение штатно завершается.</summary>
    public static class EntryProbe
    {
        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            int ticks = 0;
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal);
            timer.Interval = TimeSpan.FromMilliseconds(250);
            timer.Tick += delegate
            {
                ticks++;
                Application app = Application.Current;
                if (app != null && app.MainWindow != null && ticks == 2)
                {
                    app.MainWindow.ShowInTaskbar = false;
                    app.MainWindow.WindowState = WindowState.Minimized;
                }
                if (ticks >= 10)
                {
                    timer.Stop();
                    if (app != null)
                    {
                        Console.WriteLine("EntryProbe: window='" + (app.MainWindow != null ? app.MainWindow.Title : "null") + "', shutdown");
                        app.Shutdown(0);
                    }
                    else Environment.Exit(4);
                }
            };
            timer.Start();
            int code = Program.Main(new string[0]);
            Console.WriteLine("EntryProbe: Program.Main returned " + code);
            return code == 0 ? 0 : 2;
        }
    }
}
