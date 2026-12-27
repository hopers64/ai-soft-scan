using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;

namespace AISoftScan.Setup
{
    public static class SetupProgram
    {
        [STAThread]
        public static int Main(string[] args)
        {
            InstallerOptions options = InstallerCore.ParseArgs(args);
            if (options.Uninstall)
            {
                if (!options.Silent)
                {
                    MessageBoxResult r = MessageBox.Show("Удалить AI Soft Scan с этого компьютера?\n\nНастройки, журналы и сохранённые документы останутся на месте.", "AI Soft Scan · Удаление", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (r != MessageBoxResult.Yes) return 0;
                }
                InstallOutcome outcome = InstallerCore.UninstallSmart(options);
                InstallerCore.WriteOutcomeFile(options.ResultPath, outcome);
                if (!options.Silent) MessageBox.Show(outcome.Message + (outcome.Warnings.Count > 0 ? "\n\n" + string.Join("\n", outcome.Warnings.ToArray()) : string.Empty), "AI Soft Scan · Удаление", MessageBoxButton.OK, outcome.Success ? MessageBoxImage.Information : MessageBoxImage.Error);
                return outcome.Success ? 0 : 1;
            }
            if (options.Silent)
            {
                InstallOutcome outcome = InstallerCore.InstallSmart(options);
                InstallerCore.WriteOutcomeFile(options.ResultPath, outcome);
                return outcome.Success ? 0 : 1;
            }
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                LoadTheme();
                SetupWindow window = new SetupWindow(options);
                app.MainWindow = window;
                return app.Run(window);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось запустить установщик AI Soft Scan.\n\n" + ex.Message, "AI Soft Scan · Установка", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        private static void LoadTheme()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream("AISoftScan.Setup.Theme.xaml"))
            {
                if (stream == null) throw new InvalidOperationException("Ресурс темы установщика не найден.");
                using (StreamReader reader = new StreamReader(stream))
                {
                    ResourceDictionary dict = (ResourceDictionary)XamlReader.Parse(reader.ReadToEnd());
                    Application.Current.Resources.MergedDictionaries.Add(dict);
                }
            }
        }
    }
}
