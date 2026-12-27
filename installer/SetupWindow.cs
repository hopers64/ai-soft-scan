using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AISoftScan.Setup
{
    public sealed class SetupWindow : Window
    {
        private readonly InstallerOptions _options;
        private readonly CheckBox _desktopCheck;
        private readonly CheckBox _launchCheck;
        private readonly Button _installButton;
        private readonly Button _cancelButton;
        private readonly Border _statusBox;
        private readonly TextBlock _statusTitle;
        private readonly TextBlock _statusDetail;
        private readonly TextBlock _stageText;
        private readonly TextBox _dirBox;
        private readonly Button _browseButton;
        private readonly RadioButton _allUsersRadio;
        private readonly RadioButton _meRadio;
        private readonly TextBlock _scopeHint;
        private bool _busy;
        private bool _finished;
        private bool _uiReady;

        public SetupWindow(InstallerOptions options)
        {
            _options = options;
            Title = "Установка AI Soft Scan " + BuildInfo.Version;
            Width = 660;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Brush("Bg");
            Foreground = Brush("TextPrimary");
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            DwmDark(this);

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(30, 25, 30, 25);

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Image logo = new Image();
            logo.Width = 64;
            logo.Height = 64;
            logo.Source = LoadLogo();
            logo.Margin = new Thickness(0, 0, 16, 0);
            logo.VerticalAlignment = VerticalAlignment.Top;
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            header.Children.Add(logo);
            StackPanel titles = new StackPanel();
            titles.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(titles, 1);
            header.Children.Add(titles);
            titles.Children.Add(Text("Установка AI Soft Scan", 27, FontWeights.SemiBold, Brush("TextPrimary")));
            TextBlock ver = Text("Версия " + BuildInfo.Version + "  ·  Windows 10/11 x64  ·  " + BuildInfo.Publisher, 13, FontWeights.SemiBold, Brush("Accent"));
            ver.Margin = new Thickness(1, 5, 0, 0);
            titles.Children.Add(ver);
            root.Children.Add(header);

            TextBlock intro = Text("Приложение для сканирования документов Kayocera MA2001w. Выберите, для кого установить программу, и при необходимости измените папку установки.", 13.5, FontWeights.Normal, Brush("TextSecondary"));
            intro.TextWrapping = TextWrapping.Wrap;
            intro.LineHeight = 21;
            intro.Margin = new Thickness(0, 17, 0, 0);
            root.Children.Add(intro);

            Border card = new Border();
            card.Background = Brush("Surface");
            card.BorderBrush = Brush("BorderSoft");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(16);
            card.Padding = new Thickness(18, 15, 18, 16);
            card.Margin = new Thickness(0, 17, 0, 0);
            StackPanel info = new StackPanel();
            card.Child = info;
            root.Children.Add(card);

            TextBlock cap = Text("ЧТО БУДЕТ УСТАНОВЛЕНО", 10.5, FontWeights.SemiBold, Brush("Accent"));
            info.Children.Add(cap);
            info.Children.Add(Bullet("AI Soft Scan " + BuildInfo.Version + " — сканирование, PDF/JPG/PNG и проверка оборудования"));
            info.Children.Add(Bullet("Агент обновлений — безопасная установка новых версий и автоматический откат"));
            info.Children.Add(Bullet("Ярлыки в меню «Пуск» и на рабочем столе, деинсталлятор"));

            Border div = new Border();
            div.Height = 1;
            div.Background = Brush("BorderSoft");
            div.Margin = new Thickness(0, 12, 0, 11);
            info.Children.Add(div);

            TextBlock scopeCap = Text("ВАРИАНТ УСТАНОВКИ", 10.5, FontWeights.SemiBold, Brush("TextMuted"));
            info.Children.Add(scopeCap);
            _allUsersRadio = new RadioButton();
            _allUsersRadio.Content = "Для всех пользователей — Program Files (нужны права администратора)";
            _allUsersRadio.GroupName = "AISoftScanInstallScope";
            StyleRadio(_allUsersRadio);
            _meRadio = new RadioButton();
            _meRadio.Content = "Только для меня — папка в профиле (без прав администратора)";
            _meRadio.GroupName = "AISoftScanInstallScope";
            StyleRadio(_meRadio);
            _allUsersRadio.Checked += delegate { if (_uiReady) ScopeChanged(); };
            _meRadio.Checked += delegate { if (_uiReady) ScopeChanged(); };
            info.Children.Add(_allUsersRadio);
            info.Children.Add(_meRadio);

            TextBlock dirCap = Text("ПАПКА УСТАНОВКИ", 10.5, FontWeights.SemiBold, Brush("TextMuted"));
            dirCap.Margin = new Thickness(0, 10, 0, 0);
            info.Children.Add(dirCap);
            Grid dirRow = new Grid();
            dirRow.Margin = new Thickness(0, 6, 0, 0);
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _dirBox = new TextBox();
            _dirBox.Height = 36;
            _dirBox.FontFamily = new FontFamily("Segoe UI");
            _dirBox.FontSize = 12.5;
            _dirBox.VerticalContentAlignment = VerticalAlignment.Center;
            _dirBox.ToolTip = "Папка установки. Можно ввести путь вручную или нажать «Обзор…».";
            _dirBox.Text = _options.ExplicitDir && !string.IsNullOrWhiteSpace(_options.InstallDir) ? Path.GetFullPath(_options.InstallDir) : InstallerCore.MachineDefaultInstallDir;
            dirRow.Children.Add(_dirBox);
            _browseButton = new Button();
            _browseButton.Style = (Style)Application.Current.Resources["SecondaryButton"];
            _browseButton.Content = "Обзор…";
            _browseButton.Width = 104;
            _browseButton.Height = 36;
            _browseButton.Margin = new Thickness(8, 0, 0, 0);
            _browseButton.ToolTip = "Выбрать другую папку установки";
            _browseButton.Click += delegate { BrowseForFolder(); };
            Grid.SetColumn(_browseButton, 1);
            dirRow.Children.Add(_browseButton);
            info.Children.Add(dirRow);
            _scopeHint = Text(string.Empty, 11.5, FontWeights.Normal, Brush("TextMuted"));
            _scopeHint.TextWrapping = TextWrapping.Wrap;
            _scopeHint.LineHeight = 16;
            _scopeHint.Margin = new Thickness(1, 6, 0, 0);
            info.Children.Add(_scopeHint);
            _allUsersRadio.IsChecked = true;
            _uiReady = true;
            UpdateScopeHint();

            _desktopCheck = new CheckBox();
            _desktopCheck.Content = "Создать ярлык на рабочем столе";
            StyleCheck(_desktopCheck, true);
            _launchCheck = new CheckBox();
            _launchCheck.Content = "Запустить AI Soft Scan после установки";
            StyleCheck(_launchCheck, true);
            StackPanel checks = new StackPanel();
            checks.Margin = new Thickness(1, 13, 0, 0);
            checks.Children.Add(_desktopCheck);
            checks.Children.Add(_launchCheck);
            root.Children.Add(checks);

            _statusBox = new Border();
            _statusBox.Background = Brush("Surface2");
            _statusBox.BorderBrush = Brush("BorderSoft");
            _statusBox.BorderThickness = new Thickness(1);
            _statusBox.CornerRadius = new CornerRadius(12);
            _statusBox.Padding = new Thickness(14, 10, 14, 11);
            _statusBox.Margin = new Thickness(0, 14, 0, 0);
            _statusBox.Visibility = Visibility.Collapsed;
            StackPanel statusStack = new StackPanel();
            _statusTitle = Text(string.Empty, 13.5, FontWeights.SemiBold, Brush("TextPrimary"));
            _statusDetail = Text(string.Empty, 12.5, FontWeights.Normal, Brush("TextSecondary"));
            _statusDetail.TextWrapping = TextWrapping.Wrap;
            _statusDetail.LineHeight = 18;
            _statusDetail.Margin = new Thickness(0, 3, 0, 0);
            _stageText = Text(string.Empty, 11.5, FontWeights.Normal, Brush("TextMuted"));
            _stageText.Margin = new Thickness(0, 6, 0, 0);
            statusStack.Children.Add(_statusTitle);
            statusStack.Children.Add(_statusDetail);
            statusStack.Children.Add(_stageText);
            _statusBox.Child = statusStack;
            root.Children.Add(_statusBox);

            Grid buttons = new Grid();
            buttons.Margin = new Thickness(0, 19, 0, 0);
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock hint = Text(BuildInfo.Publisher + " · Колычев А.А.", 11.5, FontWeights.Normal, Brush("TextMuted"));
            hint.VerticalAlignment = VerticalAlignment.Center;
            buttons.Children.Add(hint);
            _cancelButton = new Button();
            _cancelButton.Style = (Style)Application.Current.Resources["SecondaryButton"];
            _cancelButton.Content = "Отмена";
            _cancelButton.Width = 112;
            _cancelButton.Height = 42;
            _cancelButton.IsCancel = true;
            _cancelButton.Click += delegate { if (!_busy) Close(); };
            Grid.SetColumn(_cancelButton, 1);
            buttons.Children.Add(_cancelButton);
            _installButton = new Button();
            _installButton.Style = (Style)Application.Current.Resources["PrimaryButton"];
            _installButton.Content = "Установить";
            _installButton.Width = 174;
            _installButton.Height = 42;
            _installButton.Margin = new Thickness(9, 0, 0, 0);
            _installButton.IsDefault = true;
            _installButton.Click += async delegate { await InstallClickedAsync(); };
            Grid.SetColumn(_installButton, 2);
            buttons.Children.Add(_installButton);
            root.Children.Add(buttons);

            Border surface = new Border();
            surface.Background = Brush("Bg");
            surface.Child = root;
            Content = surface;
        }

        private async Task InstallClickedAsync()
        {
            if (_finished) { Close(); return; }
            if (_busy) return;
            string chosenDir = (_dirBox.Text ?? string.Empty).Trim().Trim('"');
            string dirError = null;
            if (chosenDir.Length == 0) dirError = "Укажите папку установки.";
            else
            {
                try
                {
                    if (!Path.IsPathRooted(chosenDir)) dirError = "Укажите полный путь к папке установки, например C:\\Program Files\\AISoftScan.";
                    else if (chosenDir.IndexOfAny(Path.GetInvalidPathChars()) >= 0) dirError = "Путь содержит недопустимые символы.";
                    else chosenDir = Path.GetFullPath(chosenDir).TrimEnd('\\');
                }
                catch { dirError = "Некорректный путь к папке установки."; }
            }
            if (dirError != null)
            {
                _statusBox.Visibility = Visibility.Visible;
                _statusBox.Background = Brush("DangerSoft");
                _statusBox.BorderBrush = Brush("Danger");
                _statusTitle.Text = "Проверьте папку установки";
                _statusTitle.Foreground = Brush("Danger");
                _statusDetail.Text = dirError;
                _statusDetail.Foreground = Brush("TextSecondary");
                _stageText.Text = string.Empty;
                return;
            }
            _busy = true;
            _installButton.IsEnabled = false;
            _cancelButton.IsEnabled = false;
            _desktopCheck.IsEnabled = false;
            _launchCheck.IsEnabled = false;
            _dirBox.IsEnabled = false;
            _browseButton.IsEnabled = false;
            _allUsersRadio.IsEnabled = false;
            _meRadio.IsEnabled = false;
            _statusBox.Visibility = Visibility.Visible;
            _statusBox.Background = Brush("InfoSoft");
            _statusBox.BorderBrush = Brush("Border");
            _statusTitle.Text = "Устанавливаем AI Soft Scan…";
            _statusTitle.Foreground = Brush("TextPrimary");
            _statusDetail.Text = "Копируем приложение, агент обновлений и создаём ярлыки.";
            _stageText.Text = "Подготовка…";
            InstallerOptions opt = new InstallerOptions();
            opt.Silent = false;
            opt.DesktopShortcut = _desktopCheck.IsChecked == true;
            opt.LaunchAfterInstall = _launchCheck.IsChecked == true;
            opt.InstallDir = chosenDir;
            opt.ExplicitDir = true;
            opt.MachineWide = _allUsersRadio.IsChecked == true;
            opt.IsElevated = InstallerCore.IsCurrentProcessElevated();
            opt.Update = _options.Update;
            opt.LogPath = _options.LogPath;
            InstallOutcome outcome = await Task.Run<InstallOutcome>(delegate
            {
                return InstallerCore.InstallSmart(opt, delegate(string stage)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { if (!string.IsNullOrEmpty(stage)) _stageText.Text = stage; }));
                });
            });
            _busy = false;
            if (outcome.Success)
            {
                _finished = true;
                _statusBox.Background = Brush("SuccessSoft");
                _statusBox.BorderBrush = Brush("Success");
                _statusTitle.Text = "AI Soft Scan " + BuildInfo.Version + " установлен";
                _statusTitle.Foreground = Brush("Success");
                _statusDetail.Text = outcome.Message + (outcome.Warnings.Count > 0 ? "\n" + string.Join("\n", outcome.Warnings.ToArray()) : string.Empty);
                _statusDetail.Foreground = Brush("TextSecondary");
                _stageText.Text = outcome.Warnings.Count > 0
                    ? "Приложение установлено. Учтите предупреждения выше."
                    : (opt.DesktopShortcut ? "Ярлыки созданы. Приложение готово к работе." : "Приложение готово к работе.");
                _installButton.Content = "Закрыть";
                _installButton.IsEnabled = true;
                _cancelButton.Visibility = Visibility.Collapsed;
                _desktopCheck.IsEnabled = false;
                _launchCheck.IsEnabled = false;
                _dirBox.IsEnabled = false;
                _browseButton.IsEnabled = false;
                _allUsersRadio.IsEnabled = false;
                _meRadio.IsEnabled = false;
                if (opt.LaunchAfterInstall)
                {
                    try
                    {
                        string exe = Path.Combine(outcome.InstallDir, InstallerCore.AppExeName);
                        if (File.Exists(exe))
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(exe);
                            psi.WorkingDirectory = outcome.InstallDir;
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                            Close();
                        }
                    }
                    catch (Exception ex)
                    {
                        _stageText.Text = "Не удалось запустить приложение автоматически: " + ex.Message;
                    }
                }
            }
            else
            {
                _statusBox.Background = Brush("DangerSoft");
                _statusBox.BorderBrush = Brush("Danger");
                _statusTitle.Text = "Установка не завершена";
                _statusTitle.Foreground = Brush("Danger");
                _statusDetail.Text = outcome.Message;
                _statusDetail.Foreground = Brush("TextSecondary");
                _stageText.Text = "Проверьте права на папку установки и свободное место на диске.";
                _installButton.Content = "Повторить";
                _installButton.IsEnabled = true;
                _cancelButton.IsEnabled = true;
                _desktopCheck.IsEnabled = true;
                _launchCheck.IsEnabled = true;
                _dirBox.IsEnabled = true;
                _browseButton.IsEnabled = true;
                _allUsersRadio.IsEnabled = true;
                _meRadio.IsEnabled = true;
            }
        }

        private void ScopeChanged()
        {
            if (_dirBox == null) return;
            bool all = _allUsersRadio.IsChecked == true;
            _dirBox.Text = all ? InstallerCore.MachineDefaultInstallDir : InstallerCore.DefaultInstallDir;
            UpdateScopeHint();
        }

        private void UpdateScopeHint()
        {
            if (_scopeHint == null) return;
            bool all = _allUsersRadio.IsChecked == true;
            _scopeHint.Text = all
                ? "Стандартная папка: C:\\Program Files\\AISoftScan. При установке Windows запросит права администратора."
                : "Папка в профиле пользователя. Права администратора не требуются; ярлыки будут только для вас.";
        }

        private void BrowseForFolder()
        {
            if (_busy) return;
            using (System.Windows.Forms.FolderBrowserDialog dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Выберите папку для установки AI Soft Scan";
                dialog.ShowNewFolderButton = true;
                string current = (_dirBox.Text ?? string.Empty).Trim();
                try
                {
                    if (Directory.Exists(current)) dialog.SelectedPath = current;
                }
                catch { }
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
                {
                    _dirBox.Text = dialog.SelectedPath;
                }
            }
        }

        private static void StyleCheck(CheckBox cb, bool isChecked)
        {
            cb.IsChecked = isChecked;
            cb.Foreground = Brush("TextSecondary");
            cb.FontSize = 13;
            cb.Margin = new Thickness(0, 3, 0, 3);
            cb.VerticalContentAlignment = VerticalAlignment.Center;
        }

        private static void StyleRadio(RadioButton rb)
        {
            rb.Foreground = Brush("TextSecondary");
            rb.FontSize = 12.5;
            rb.Margin = new Thickness(0, 4, 0, 2);
            rb.VerticalContentAlignment = VerticalAlignment.Center;
        }

        private static StackPanel Bullet(string text)
        {
            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.Margin = new Thickness(0, 5, 0, 0);
            TextBlock dot = Text("•", 13, FontWeights.Bold, Brush("Accent"));
            dot.Width = 15;
            dot.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(dot);
            TextBlock tb = Text(text, 12.5, FontWeights.Normal, Brush("TextSecondary"));
            tb.TextWrapping = TextWrapping.Wrap;
            tb.LineHeight = 18;
            tb.MaxWidth = 500;
            row.Children.Add(tb);
            return row;
        }

        private static TextBlock Text(string text, double size, FontWeight weight, Brush foreground)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = size;
            tb.FontWeight = weight;
            tb.Foreground = foreground;
            return tb;
        }

        private static Brush Brush(string key)
        {
            return (Brush)Application.Current.Resources[key];
        }

        private static BitmapImage LoadLogo()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("AISoftScan.Setup.Logo.png"))
            {
                BitmapImage b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.StreamSource = s;
                b.EndInit();
                b.Freeze();
                return b;
            }
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private static void DwmDark(Window w)
        {
            w.SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle;
                    int one = 0;
                    if (DwmSetWindowAttribute(hwnd, 20, ref one, 4) != 0) DwmSetWindowAttribute(hwnd, 19, ref one, 4);
                }
                catch { }
            };
        }
    }
}
