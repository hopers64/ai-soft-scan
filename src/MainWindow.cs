using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AISoftScan
{
    public sealed partial class MainWindow : Window
    {
        private enum StatusKind { Busy, Ready, Warning, Error, Neutral }
        private enum ToastKind { Success, Error, Info }

        private const string ViewScanner = "scanner";
        private const string ViewDiagnostics = "diagnostics";
        private const string ViewSettings = "settings";

        private readonly AppSettings _settings;
        private ScanSettings _scan;
        private readonly string _demoFolder;

        private Grid _root;
        private Grid _mainGrid;
        private RadioButton _navScanner;
        private RadioButton _navDiagnostics;
        private RadioButton _navSettings;
        private Grid _settingsView;
        private TextBlock _headerTitle;
        private TextBlock _headerSubtitle;
        private Button _statusPill;
        private Border _statusDot;
        private TextBlock _statusText;
        private string _activeView = ViewScanner;

        private readonly List<ScannerInfo> _devices = new List<ScannerInfo>();
        private ScannerInfo _activeDevice;
        private string _wiaProbeError;
        private bool _deviceProbeBusy;

        private readonly List<PageItem> _pages = new List<PageItem>();
        private int _selectedIndex = -1;
        private bool _documentDirty = false;
        private bool _isDemoDocument = false;

        private BitmapSource _previewBitmapStored;
        private int _resumeIndex = -1;

        private bool _isScanning;
        private bool _isExporting;
        private CancellationTokenSource _opCts;
        private bool _cancelRequested;
        private bool _closeAfterSave;
        private bool _allowClose;

        private Border _toast;
        private Border _toastIconHost;
        private TextBlock _toastText;
        private Button _toastAction;
        private Button _toastClose;
        private Action _toastActionHandler;
        private DispatcherTimer _toastTimer;
        private int _toastVersion;

        private Border _aboutOverlay;
        private bool _aboutOpen;

        public MainWindow()
        {
            _settings = SettingsStore.Load();
            _scan = _settings.GetScanSettings();
            _pages = new List<PageItem>();
            _demoFolder = ParseDemoArgument();
            ParseUpdateArguments();

            Title = AppInfo.ProductName + " — " + AppInfo.TargetDevice;
            Width = _settings.WindowWidth;
            Height = _settings.WindowHeight;
            MinWidth = 1110;
            MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Ui.Res("Bg");
            Foreground = Ui.Res("TextPrimary");
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            if (_settings.WindowMaximized) WindowState = WindowState.Maximized;
            Ui.ApplyLightTitleBar(this);
            Ui.ApplyTitleBarTheme(this, ThemeLoader.IsDarkActive);

            BuildShell();
            BuildUpdateBanner();
            BuildScannerView();
            BuildDiagnosticsView();
            BuildSettingsView();
            BuildAboutOverlay();
            BuildToast();

            Loaded += OnLoaded;
            Closing += OnClosing;
            PreviewKeyDown += OnWindowKeyDown;
        }

        private static string ParseDemoArgument()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 1; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--demo", StringComparison.OrdinalIgnoreCase))
                    {
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                            return args[i + 1];
                        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "demo");
                    }
                }
            }
            catch { }
            return null;
        }

        private void BuildShell()
        {
            _root = new Grid();
            _root.Background = Ui.Res("Bg");
            Content = _root;

            Grid shell = new Grid();
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(216) });
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _root.Children.Add(shell);

            // Боковая панель
            Border sidebar = new Border();
            sidebar.Background = Ui.Res("SidebarBg");
            sidebar.BorderBrush = Ui.Res("BorderSoft");
            sidebar.BorderThickness = new Thickness(0, 0, 1, 0);
            Grid.SetColumn(sidebar, 0);
            shell.Children.Add(sidebar);

            Grid sideGrid = new Grid();
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sidebar.Child = sideGrid;

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.Margin = new Thickness(20, 20, 14, 16);
            brand.Children.Add(Ui.Logo(34));
            StackPanel brandText = new StackPanel();
            brandText.Margin = new Thickness(12, 0, 0, 0);
            brandText.VerticalAlignment = VerticalAlignment.Center;
            TextBlock brandName = new TextBlock();
            brandName.Text = "AI Soft Scan";
            brandName.FontSize = 15.5;
            brandName.FontWeight = FontWeights.SemiBold;
            brandName.Foreground = Ui.Res("TextPrimary");
            brandText.Children.Add(brandName);
            TextBlock brandSub = new TextBlock();
            brandSub.Text = "Сканер документов";
            brandSub.FontSize = 11;
            brandSub.FontWeight = FontWeights.Normal;
            brandSub.Foreground = Ui.Res("TextMuted");
            brandSub.Margin = new Thickness(0, 2, 0, 0);
            brandText.Children.Add(brandSub);
            brand.Children.Add(brandText);
            Grid.SetRow(brand, 0);
            sideGrid.Children.Add(brand);

            StackPanel nav = new StackPanel();
            nav.Margin = new Thickness(12, 8, 12, 0);
            _navScanner = MakeNav("Сканер", Ico.Scan);
            _navScanner.ToolTip = "Сканер: выбор профиля, сканирование, улучшение и работа со страницами документа.";
            _navScanner.IsChecked = true;
            _navScanner.Checked += delegate { NavigateTo(ViewScanner); };
            nav.Children.Add(_navScanner);
            _navDiagnostics = MakeNav("Проверка", Ico.Shield);
            _navDiagnostics.ToolTip = "Проверка оборудования: WIA-сканеры, принтеры, службы Windows и сохранение отчёта.";
            _navDiagnostics.Checked += delegate { NavigateTo(ViewDiagnostics); };
            nav.Children.Add(_navDiagnostics);
            _navSettings = MakeNav("Настройки", Ico.Sliders);
            _navSettings.ToolTip = "Настройки: тема, обновления, сканеры и принтеры, папка сохранения, портативный режим.";
            _navSettings.Checked += delegate { NavigateTo(ViewSettings); };
            nav.Children.Add(_navSettings);
            Grid.SetRow(nav, 1);
            sideGrid.Children.Add(nav);

            StackPanel bottom = new StackPanel();
            bottom.Margin = new Thickness(12, 0, 12, 14);
            bottom.Children.Add(BuildSidebarCard());
            Button help = new Button();
            help.Style = (Style)Application.Current.Resources["NavButton"];
            help.Content = MakeNavContent("Как пользоваться", Ico.Document);
            help.Margin = new Thickness(0, 4, 0, 0);
            help.ToolTip = "Открыть wiki с пошаговыми инструкциями по сканированию, сохранению, печати, обновлениям и настройкам.";
            help.Click += delegate { OpenUserWiki(); };
            AutomationProperties.SetName(help, "Как пользоваться");
            bottom.Children.Add(help);
            Button updates = new Button();
            updates.Style = (Style)Application.Current.Resources["NavButton"];
            updates.Content = MakeNavContent("Обновления", Ico.Refresh);
            updates.Margin = new Thickness(0, 4, 0, 0);
            updates.Click += delegate { OpenUpdateDialog(); };
            updates.ToolTip = "Обновления: проверка подписанного канала, загрузка и установка новой версии.";
            AutomationProperties.SetName(updates, "Обновления");
            bottom.Children.Add(updates);
            Button about = new Button();
            about.Style = (Style)Application.Current.Resources["NavButton"];
            about.Content = MakeNavContent("О программе", Ico.Info);
            about.Margin = new Thickness(0, 0, 0, 0);
            about.Click += delegate { ShowAbout(); };
            about.ToolTip = "О программе: версия, издатель KASOFT-Ai и сведения о приложении.";
            AutomationProperties.SetName(about, "О программе");
            bottom.Children.Add(about);
            TextBlock copyright = Ui.Text("© 2026 " + BuildInfo.Publisher + " · v" + AppInfo.Version, "Text.Muted");
            copyright.FontSize = 11;
            copyright.Margin = new Thickness(12, 8, 0, 0);
            bottom.Children.Add(copyright);
            Grid.SetRow(bottom, 2);
            sideGrid.Children.Add(bottom);

            // Основная область
            _mainGrid = new Grid();
            _mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });
            _mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(_mainGrid, 1);
            shell.Children.Add(_mainGrid);

            Border header = new Border();
            header.BorderBrush = Ui.Res("BorderSoft");
            header.BorderThickness = new Thickness(0, 0, 0, 1);
            header.Background = Ui.Res("Bg");
            _mainGrid.Children.Add(header);

            Grid headerGrid = new Grid();
            headerGrid.Margin = new Thickness(24, 0, 22, 0);
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Child = headerGrid;

            StackPanel headerText = new StackPanel();
            headerText.VerticalAlignment = VerticalAlignment.Center;
            _headerTitle = Ui.Text("Сканер документов", "Text.H1");
            _headerTitle.FontSize = 21;
            headerText.Children.Add(_headerTitle);
            _headerSubtitle = Ui.Text("Kayocera MA2001w · WIA · до 600 dpi", "Text.Secondary");
            _headerSubtitle.FontSize = 12;
            _headerSubtitle.Margin = new Thickness(0, 2, 0, 0);
            headerText.Children.Add(_headerSubtitle);
            headerGrid.Children.Add(headerText);

            _statusPill = new Button();
            _statusPill.Style = (Style)Application.Current.Resources["SecondaryButton"];
            _statusPill.Height = 32;
            _statusPill.Padding = new Thickness(12, 0, 9, 0);
            _statusPill.FontWeight = FontWeights.Normal;
            _statusPill.VerticalAlignment = VerticalAlignment.Center;
            _statusPill.ToolTip = "Открыть проверку оборудования";
            StackPanel statusContent = new StackPanel();
            statusContent.Orientation = Orientation.Horizontal;
            statusContent.VerticalAlignment = VerticalAlignment.Center;
            _statusDot = Ui.Dot(Ui.Res("TextMuted"), 7);
            statusContent.Children.Add(_statusDot);
            _statusText = new TextBlock();
            _statusText.Text = "Поиск сканера…";
            _statusText.FontSize = 12.5;
            _statusText.Foreground = Ui.Res("TextSecondary");
            _statusText.Margin = new Thickness(8, 0, 8, 0);
            statusContent.Children.Add(_statusText);
            statusContent.Children.Add(new Icon(Ico.ChevronRight, 14));
            _statusPill.Content = statusContent;
            _statusPill.Click += delegate { NavigateTo(ViewDiagnostics); };
            AutomationProperties.SetName(_statusPill, "Состояние сканера — открыть проверку");
            Grid.SetColumn(_statusPill, 1);
            headerGrid.Children.Add(_statusPill);

            Grid contentHost = new Grid();
            Grid.SetRow(contentHost, 2);
            _mainGrid.Children.Add(contentHost);
            _scannerView = new Grid();
            contentHost.Children.Add(_scannerView);
        }

        private Border BuildSidebarCard()
        {
            Border card = new Border();
            card.Background = Ui.Res("Surface");
            card.BorderBrush = Ui.Res("BorderSoft");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Padding = new Thickness(12, 10, 12, 11);
            StackPanel sp = new StackPanel();
            TextBlock cap = Ui.Text("УСТРОЙСТВО", "Text.Caption");
            cap.Foreground = Ui.Res("TextMuted");
            sp.Children.Add(cap);
            TextBlock l1 = new TextBlock();
            l1.Text = "Kyocera MA2001w";
            l1.FontSize = 12.5;
            l1.FontWeight = FontWeights.SemiBold;
            l1.Foreground = Ui.Res("TextPrimary");
            l1.Margin = new Thickness(0, 6, 0, 0);
            sp.Children.Add(l1);
            TextBlock l2 = Ui.Text("WIA · 200–600 dpi · USB", "Text.Muted");
            l2.FontSize = 11;
            l2.Margin = new Thickness(0, 3, 0, 0);
            sp.Children.Add(l2);
            card.Child = sp;
            return card;
        }

        private static StackPanel MakeNavContent(string text, string iconData)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(new Icon(iconData, 20));
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Margin = new Thickness(13, 0, 0, 0);
            tb.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(tb);
            return sp;
        }

        private RadioButton MakeNav(string text, string iconData)
        {
            RadioButton rb = new RadioButton();
            rb.Style = (Style)Application.Current.Resources["NavItem"];
            rb.GroupName = "MainNav";
            rb.Content = MakeNavContent(text, iconData);
            AutomationProperties.SetName(rb, text);
            return rb;
        }

        private void BuildToast()
        {
            _toast = new Border();
            _toast.Background = Ui.Res("ToastBg");
            _toast.BorderBrush = Ui.Res("BorderStrong");
            _toast.BorderThickness = new Thickness(1);
            _toast.CornerRadius = new CornerRadius(8);
            _toast.Padding = new Thickness(12, 10, 8, 10);
            _toast.Margin = new Thickness(0, 0, 26, 22);
            _toast.HorizontalAlignment = HorizontalAlignment.Right;
            _toast.VerticalAlignment = VerticalAlignment.Bottom;
            _toast.MaxWidth = 560;
            _toast.Visibility = Visibility.Collapsed;
            _toast.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 6, Opacity = 0.18 };
            Grid.SetColumnSpan(_toast, 2);
            Panel.SetZIndex(_toast, 40);

            Grid tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _toast.Child = tg;

            _toastIconHost = new Border();
            _toastIconHost.Width = 30;
            _toastIconHost.Height = 30;
            _toastIconHost.CornerRadius = new CornerRadius(6);
            _toastIconHost.VerticalAlignment = VerticalAlignment.Center;
            _toastIconHost.Margin = new Thickness(2, 0, 7, 0);
            tg.Children.Add(_toastIconHost);

            _toastText = new TextBlock();
            _toastText.FontSize = 13;
            _toastText.Foreground = Ui.Res("TextPrimary");
            _toastText.TextWrapping = TextWrapping.Wrap;
            _toastText.VerticalAlignment = VerticalAlignment.Center;
            _toastText.LineHeight = 18;
            _toastText.Margin = new Thickness(2, 0, 8, 0);
            Grid.SetColumn(_toastText, 1);
            tg.Children.Add(_toastText);

            _toastAction = new Button();
            _toastAction.Style = (Style)Application.Current.Resources["GhostButton"];
            _toastAction.Height = 32;
            _toastAction.Padding = new Thickness(10, 0, 10, 0);
            _toastAction.Foreground = Ui.Res("Accent");
            _toastAction.FontWeight = FontWeights.SemiBold;
            _toastAction.VerticalAlignment = VerticalAlignment.Center;
            _toastAction.Visibility = Visibility.Collapsed;
            _toastAction.Click += delegate
            {
                Action handler = _toastActionHandler;
                HideToast();
                if (handler != null) handler();
            };
            Grid.SetColumn(_toastAction, 2);
            tg.Children.Add(_toastAction);

            _toastClose = Ui.IconButton(Ico.X, "Закрыть уведомление", false, 28);
            _toastClose.Margin = new Thickness(2, 0, 0, 0);
            _toastClose.VerticalAlignment = VerticalAlignment.Center;
            _toastClose.Click += delegate { HideToast(); };
            Grid.SetColumn(_toastClose, 3);
            tg.Children.Add(_toastClose);

            _toastTimer = new DispatcherTimer();
            _toastTimer.Interval = TimeSpan.FromSeconds(7);
            _toastTimer.Tick += delegate { HideToast(); };
            _root.Children.Add(_toast);
        }

        private void ShowToast(string message, ToastKind kind = ToastKind.Info, string actionLabel = null, Action action = null)
        {
            _toastVersion++;
            int version = _toastVersion;
            _toastTimer.Stop();
            _toastActionHandler = action;
            Brush strong, soft;
            string icon;
            if (kind == ToastKind.Success) { strong = Ui.Res("Success"); soft = Ui.Res("SuccessSoft"); icon = Ico.Check; }
            else if (kind == ToastKind.Error) { strong = Ui.Res("Danger"); soft = Ui.Res("DangerSoft"); icon = Ico.Alert; }
            else { strong = Ui.Res("Accent"); soft = Ui.Res("AccentSoft"); icon = Ico.Info; }
            _toastIconHost.Background = soft;
            _toastIconHost.Child = Ui.Icon(icon, 17, strong, 1.8);
            _toastText.Text = message;
            if (!string.IsNullOrEmpty(actionLabel) && action != null)
            {
                _toastAction.Content = actionLabel;
                _toastAction.Visibility = Visibility.Visible;
            }
            else
            {
                _toastAction.Visibility = Visibility.Collapsed;
            }
            _toast.Visibility = Visibility.Visible;
            _toast.Opacity = 1;
            if (SystemParameters.ClientAreaAnimation)
            {
                _toast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
                TranslateTransform tt = new TranslateTransform(0, 12);
                _toast.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            }
            _toastTimer.Interval = TimeSpan.FromSeconds(kind == ToastKind.Error ? 9 : 6.5);
            _toastTimer.Start();
        }

        private void HideToast()
        {
            _toastTimer.Stop();
            _toast.BeginAnimation(OpacityProperty, null);
            _toast.Visibility = Visibility.Collapsed;
            _toastActionHandler = null;
        }

        private void SetStatus(StatusKind kind, string text, string tooltip = null)
        {
            Brush color;
            switch (kind)
            {
                case StatusKind.Ready: color = Ui.Res("Success"); break;
                case StatusKind.Warning: color = Ui.Res("Warning"); break;
                case StatusKind.Error: color = Ui.Res("Danger"); break;
                case StatusKind.Busy: color = Ui.Res("Accent"); break;
                default: color = Ui.Res("TextMuted"); break;
            }
            _statusDot.Background = color;
            _statusText.Text = text;
            _statusPill.ToolTip = string.IsNullOrEmpty(tooltip) ? "Открыть проверку оборудования" : tooltip;
        }

        private void NavigateTo(string view)
        {
            _activeView = view;
            if (_scannerView != null) _scannerView.Visibility = view == ViewScanner ? Visibility.Visible : Visibility.Collapsed;
            if (_diagnosticsPanel != null) _diagnosticsPanel.Visibility = view == ViewDiagnostics ? Visibility.Visible : Visibility.Collapsed;
            if (_settingsView != null) _settingsView.Visibility = view == ViewSettings ? Visibility.Visible : Visibility.Collapsed;
            if (_navScanner != null) _navScanner.IsChecked = view == ViewScanner;
            if (_navDiagnostics != null) _navDiagnostics.IsChecked = view == ViewDiagnostics;
            if (_navSettings != null) _navSettings.IsChecked = view == ViewSettings;
            if (view == ViewScanner)
            {
                _headerTitle.Text = "Сканер документов";
                _headerSubtitle.Text = "Kayocera MA2001w · WIA · до 600 dpi";
            }
            else if (view == ViewSettings)
            {
                _headerTitle.Text = "Настройки";
                _headerSubtitle.Text = "Оформление, обновления и сохранение";
                RefreshSettingsView();
            }
            else
            {
                _headerTitle.Text = "Проверка оборудования";
                _headerSubtitle.Text = "Принтер, сканер и системные службы";
                EnsureDiagnosticsStarted();
            }
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                HandleUpdateStartupSignals();
                UpdateScanSummary();
                if (!string.IsNullOrEmpty(_demoFolder) && Directory.Exists(_demoFolder))
                {
                    await LoadDemoFolderAsync(_demoFolder);
                }
                await ProbeDevicesAsync();
                StartAutoUpdateCheck();
            }
            catch (Exception ex)
            {
                Log.Error("Ошибка инициализации окна", ex);
                SetStatus(StatusKind.Error, "Ошибка запуска");
            }
        }

        private async Task LoadDemoFolderAsync(string folder)
        {
            try
            {
                string[] files = Directory.GetFiles(folder);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                List<PageItem> loaded = await Task.Run<List<PageItem>>(delegate
                {
                    List<PageItem> list = new List<PageItem>();
                    foreach (string file in files)
                    {
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp" && ext != ".tif" && ext != ".tiff") continue;
                        try
                        {
                            BitmapSource img = Imaging.LoadImageFile(file);
                            PageItem p = new PageItem();
                            p.Image = img;
                            p.Dpi = 300;
                            p.ColorMode = ScanColorMode.Color;
                            p.PaperName = "A4";
                            p.SourceLabel = "Демо · " + Path.GetFileNameWithoutExtension(file);
                            p.CreatedAt = DateTime.Now;
                            list.Add(p);
                        }
                        catch (Exception ex) { Log.Error("Демо-файл " + file, ex); }
                    }
                    return list;
                });
                if (loaded.Count == 0) return;
                foreach (PageItem p in loaded) _pages.Add(p);
                _isDemoDocument = true;
                _documentDirty = false;
                _selectedIndex = 0;
                _previewBitmapStored = null;
                RefreshAfterPageChange(0);
            }
            catch (Exception ex) { Log.Error("Загрузка демо-документа", ex); }
        }

        private async Task ProbeDevicesAsync()
        {
            if (_deviceProbeBusy) return;
            _deviceProbeBusy = true;
            _wiaProbeError = null;
            SetStatus(StatusKind.Busy, "Поиск сканера…");
            UpdateDeviceUi();
            try
            {
                List<ScannerInfo> list = await Task.Run<List<ScannerInfo>>(delegate { return WiaService.ListDevices(); });
                _devices.Clear();
                _devices.AddRange(list);
                _wiaProbeError = null;
            }
            catch (Exception ex)
            {
                _devices.Clear();
                _wiaProbeError = ex.Message;
                Log.Error("Поиск WIA-сканера", ex);
            }
            finally
            {
                _deviceProbeBusy = false;
            }
            ApplyDeviceSelection();
            UpdateDeviceUi();
            if (_activeDevice != null)
            {
                SetStatus(StatusKind.Ready, "Сканер готов", _activeDevice.DisplayName + " · WIA");
            }
            else if (_wiaProbeError != null)
            {
                SetStatus(StatusKind.Error, "WIA недоступен", _wiaProbeError);
            }
            else
            {
                SetStatus(StatusKind.Warning, "Сканер не найден", "Подключите сканер или установите WIA-драйвер производителя");
            }
            if (_isDemoDocument) _documentDirty = false;
        }

        private void ApplyDeviceSelection()
        {
            ScannerInfo previous = _activeDevice;
            _activeDevice = null;
            if (_devices.Count > 0)
            {
                foreach (ScannerInfo s in _devices)
                    if (!string.IsNullOrEmpty(_settings.LastDeviceId) && string.Equals(s.Id, _settings.LastDeviceId, StringComparison.OrdinalIgnoreCase)) { _activeDevice = s; break; }
                if (_activeDevice == null)
                {
                    foreach (ScannerInfo s in _devices) if (s.LooksLikeTarget) { _activeDevice = s; break; }
                }
                if (_activeDevice == null) _activeDevice = _devices[0];
                _settings.LastDeviceId = _activeDevice.Id;
            }
            bool changed = previous == null ? _activeDevice != null : (previous != _activeDevice && !(previous != null && _activeDevice != null && previous.Id == _activeDevice.Id));
            if (changed && _previewBitmapStored != null)
            {
                ClearPreview();
            }
        }

        private void UpdateDeviceUi()
        {
            UpdateDeviceUiPartial();
            if (_deviceNameText == null) return;
            if (_deviceProbeBusy)
            {
                _deviceNameText.Text = "Поиск сканера…";
                _deviceSubText.Text = "WIA · USB";
                _deviceDot.Background = Ui.Res("Accent");
                return;
            }
            if (_activeDevice != null)
            {
                _deviceNameText.Text = _activeDevice.DisplayName;
                string port = string.IsNullOrWhiteSpace(_activeDevice.Port) ? "USB" : _activeDevice.Port;
                _deviceSubText.Text = DeviceCatalog.BadgeFor(_activeDevice.DisplayName + " " + _activeDevice.Manufacturer + " " + _activeDevice.Description) + " · " + port;
                _deviceDot.Background = Ui.Res("Success");
            }
            else if (_wiaProbeError != null)
            {
                _deviceNameText.Text = "Сканер недоступен";
                _deviceSubText.Text = "WIA не отвечает · откройте проверку";
                _deviceDot.Background = Ui.Res("Danger");
            }
            else
            {
                _deviceNameText.Text = "Сканер не найден";
                _deviceSubText.Text = "Подключите сканер или установите WIA-драйвер";
                _deviceDot.Background = Ui.Res("Warning");
            }
            if (_deviceSwitchButton != null)
            {
                _deviceSwitchButton.Visibility = _devices.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                _deviceSwitchButton.Content = "Выбрать сканер (" + _devices.Count + ")…";
            }
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (_aboutOpen)
            {
                if (e.Key == Key.Escape) { HideAbout(); e.Handled = true; }
                return;
            }
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
            if (_isExporting)
            {
                if (e.Key == Key.Escape) { CancelExport(); e.Handled = true; }
                return;
            }
            if (ctrl && e.Key == Key.S)
            {
                e.Handled = true;
                StartSaveFlow();
                return;
            }
            if (ctrl && e.Key == Key.P && _activeView == ViewScanner)
            {
                e.Handled = true;
                PrintCurrentDocument();
                return;
            }
            if (e.Key == Key.F5)
            {
                if (_activeView == ViewDiagnostics && !_diagnosticsRunning) { Dispatcher.BeginInvoke(new Action(async delegate { await RunDiagnosticsAsync(); })); e.Handled = true; }
                else if (_activeView == ViewScanner && !_isScanning && !_isExporting) { StartScanFlow(true); e.Handled = true; }
                return;
            }
            if (_activeView != ViewScanner) return;
            if (e.Key == Key.Escape)
            {
                if (_isScanning) { CancelScan(); e.Handled = true; }
                else if (_previewBitmapStored != null) { ClearPreview(); e.Handled = true; }
                return;
            }
            if (_isScanning || _isExporting) return;
            if (ctrl && e.Key == Key.Enter) { StartScanFlow(false); e.Handled = true; return; }
            if (ctrl && e.Key == Key.Z) { if (UndoLastAction()) e.Handled = true; return; }
            if (ctrl && e.Key == Key.Y) { if (RedoLastAction()) e.Handled = true; return; }
            if (ctrl && e.Key == Key.D) { DuplicateSelectedPage(); e.Handled = true; return; }
            if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add)) { _viewport.ZoomIn(); e.Handled = true; return; }
            if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract)) { _viewport.ZoomOut(); e.Handled = true; return; }
            if (ctrl && (e.Key == Key.D0 || e.Key == Key.NumPad0)) { _viewport.ZoomToFit(); e.Handled = true; return; }
            if (_previewBitmapStored != null) return;
            if (e.Key == Key.Delete) { DeleteSelectedPage(); e.Handled = true; return; }
            if (e.Key == Key.PageDown && _pages.Count > 0) { SelectPage(Math.Min(_pages.Count - 1, _selectedIndex + 1)); e.Handled = true; return; }
            if (e.Key == Key.PageUp && _pages.Count > 0) { SelectPage(Math.Max(0, _selectedIndex - 1)); e.Handled = true; return; }
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (_allowClose) { PersistWindowState(); return; }
            if (_isExporting)
            {
                e.Cancel = true;
                return;
            }
            if (_isScanning)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "Идёт сканирование. Закрыть приложение?\n\nТекущий захват будет прерван, несохранённые страницы могут быть потеряны.",
                    AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r != MessageBoxResult.Yes) { e.Cancel = true; return; }
                _cancelRequested = true;
                if (_opCts != null) { try { _opCts.Cancel(); } catch { } }
                _allowClose = true;
                PersistWindowState();
                return;
            }
            if (_pages.Count > 0 && _documentDirty && !_isDemoDocument)
            {
                if (_isExporting) { e.Cancel = true; return; }
                MessageBoxResult r = MessageBox.Show(this,
                    "В документе есть несохранённые страницы. Сохранить их перед закрытием?",
                    AppInfo.ProductName, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Cancel) { e.Cancel = true; return; }
                if (r == MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    _closeAfterSave = true;
                    Dispatcher.BeginInvoke(new Action(delegate { StartSaveFlow(); }), DispatcherPriority.Background);
                    return;
                }
            }
            PersistWindowState();
        }

        private void PersistWindowState()
        {
            try
            {
                if (WindowState == WindowState.Maximized)
                {
                    _settings.WindowMaximized = true;
                    _settings.WindowWidth = Math.Max(1110, RestoreBounds.Width);
                    _settings.WindowHeight = Math.Max(700, RestoreBounds.Height);
                }
                else
                {
                    _settings.WindowMaximized = false;
                    _settings.WindowWidth = Math.Max(1110, ActualWidth);
                    _settings.WindowHeight = Math.Max(700, ActualHeight);
                }
                _settings.ApplyScanSettings(_scan);
                SettingsStore.Save(_settings);
            }
            catch (Exception ex) { Log.Error("Сохранение состояния окна", ex); }
        }
    }
}
