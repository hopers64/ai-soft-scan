using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AISoftScan.Setup;

namespace AISoftScan.Tests
{
    /// <summary>Рендерит окно установщика для визуальной проверки: начальное состояние и успешное завершение.</summary>
    public static class SetupHarness
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string bin = AppDomain.CurrentDomain.BaseDirectory;
            string project = Path.GetFullPath(Path.Combine(bin, "..", ".."));
            string outDir = Path.Combine(project, "artifacts");
            Directory.CreateDirectory(outDir);
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                ThemeLoader.Load();
                SetupWindow w = new SetupWindow(new InstallerOptions());
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = -20000; w.Top = -10000; w.ShowInTaskbar = false;
                w.Show();
                Pump(350);
                Save((FrameworkElement)w.Content, Path.Combine(outDir, "17-installer.png"));
                Console.WriteLine("shot 17-installer.png");
                TextBox dirBox = Field<TextBox>(w, "_dirBox");
                RadioButton allUsers = Field<RadioButton>(w, "_allUsersRadio");
                RadioButton me = Field<RadioButton>(w, "_meRadio");
                bool initialAll = allUsers.IsChecked == true && string.Equals(dirBox.Text, InstallerCore.MachineDefaultInstallDir, StringComparison.OrdinalIgnoreCase);
                me.IsChecked = true;
                Pump(120);
                bool switchedToMe = me.IsChecked == true && string.Equals(dirBox.Text, InstallerCore.DefaultInstallDir, StringComparison.OrdinalIgnoreCase);
                allUsers.IsChecked = true;
                Pump(120);
                bool switchedBack = allUsers.IsChecked == true && string.Equals(dirBox.Text, InstallerCore.MachineDefaultInstallDir, StringComparison.OrdinalIgnoreCase);
                Console.WriteLine("  SCOPE DEFAULT: " + InstallerCore.MachineDefaultInstallDir);
                Console.WriteLine("  SCOPE ALL USERS: " + initialAll);
                Console.WriteLine("  SCOPE ONLY ME: " + switchedToMe + " -> " + InstallerCore.DefaultInstallDir);
                Console.WriteLine("  SCOPE SWITCH BACK: " + switchedBack);
                if (!initialAll || !switchedToMe || !switchedBack) return 2;

                // Визуализация экрана успешного завершения (сам процесс установки проверен в UpdateIntegration.exe).
                Field<CheckBox>(w, "_launchCheck").IsChecked = false;
                Border box = Field<Border>(w, "_statusBox");
                box.Visibility = Visibility.Visible;
                box.Background = (Brush)Application.Current.Resources["SuccessSoft"];
                box.BorderBrush = (Brush)Application.Current.Resources["Success"];
                TextBlock title = Field<TextBlock>(w, "_statusTitle");
                title.Text = "AI Soft Scan " + BuildInfo.Version + " установлен";
                title.Foreground = (Brush)Application.Current.Resources["Success"];
                TextBlock detail = Field<TextBlock>(w, "_statusDetail");
                detail.Text = "AI Soft Scan " + BuildInfo.Version + " установлен.";
                detail.Foreground = (Brush)Application.Current.Resources["TextSecondary"];
                Field<TextBlock>(w, "_stageText").Text = "Ярлыки созданы. Приложение готово к работе.";
                Button install = Field<Button>(w, "_installButton");
                install.Content = "Закрыть";
                install.IsEnabled = true;
                Field<Button>(w, "_cancelButton").Visibility = Visibility.Collapsed;
                SetField(w, "_finished", true);
                w.Height = double.NaN;
                Pump(300);
                Save((FrameworkElement)w.Content, Path.Combine(outDir, "18-installer-success.png"));
                Console.WriteLine("shot 18-installer-success.png");
                w.Close();
                app.Shutdown();
                Console.WriteLine("SETUP HARNESS OK");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SETUP HARNESS ERROR: " + ex);
                return 1;
            }
        }

        private static void Pump(int ms)
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMilliseconds(ms);
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static T Field<T>(object o, string name)
        {
            return (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);
        }

        private static void Field<T>(object o, string name, T value)
        {
            o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(o, value);
        }

        private static void SetField(object o, string name, object value)
        {
            o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(o, value);
        }

        private static void Save(FrameworkElement element, string path)
        {
            element.UpdateLayout();
            Pump(80);
            int w = Math.Max(1, (int)Math.Ceiling(element.ActualWidth));
            int h = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(element);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write)) enc.Save(fs);
            Console.WriteLine("  " + w + "x" + h);
        }
    }
}
