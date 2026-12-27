using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AISoftScan.Updates;

namespace AISoftScan
{
    public sealed class UpdateDialog : Window
    {
        private readonly MainWindow _main;
        private readonly AppSettings _settings;
        private readonly bool _feedFromEnvironment;
        private readonly TextBox _feedBox;
        private readonly CheckBox _autoCheck;
        private readonly Border _statusBadge;
        private readonly TextBlock _statusTitle;
        private readonly TextBlock _statusDetail;
        private readonly Button _checkButton;
        private readonly Button _closeButton;
        private bool _busy;

        public bool FeedUrlChanged { get; private set; }
        public string FeedUrl { get; private set; }
        public bool AutoCheck { get; private set; }

        public UpdateDialog(MainWindow owner, AppSettings settings, MainWindow main)
        {
            _main = main;
            _settings = settings;
            Owner = owner;
            FeedUrl = settings.UpdateFeedUrl;
            AutoCheck = settings.AutoCheckUpdates;
            _feedFromEnvironment = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AISOFT_SCAN_UPDATE_FEED"));
            Title = "Обновления — " + AppInfo.ProductName;
            Width = 684;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Ui.Res("Bg");
            Foreground = Ui.Res("TextPrimary");
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
        Ui.ApplyLightTitleBar(this);

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(28, 22, 28, 24);

            TextBlock title = Ui.Text("Обновления", "Text.H1");
            title.FontSize = 25;
            root.Children.Add(title);
            TextBlock subtitle = Ui.Text("AI Soft Scan " + AppInfo.Version + " · канал " + AppInfo.Channel + " · Windows 10/11 x64", "Text.Secondary");
            subtitle.Margin = new Thickness(0, 5, 0, 17);
            root.Children.Add(subtitle);

            Border status = new Border();
            status.Background = Ui.Res("Surface");
            status.BorderBrush = Ui.Res("BorderSoft");
            status.BorderThickness = new Thickness(1);
            status.CornerRadius = new CornerRadius(8);
            status.Padding = new Thickness(17, 15, 17, 16);
            Grid statusGrid = new Grid();
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            status.Child = statusGrid;
            _statusBadge = new Border();
            _statusBadge.Width = 42;
            _statusBadge.Height = 42;
            _statusBadge.CornerRadius = new CornerRadius(8);
            _statusBadge.VerticalAlignment = VerticalAlignment.Top;
            _statusBadge.Margin = new Thickness(0, 0, 13, 0);
            statusGrid.Children.Add(_statusBadge);
            StackPanel statusText = new StackPanel();
            Grid.SetColumn(statusText, 1);
            statusGrid.Children.Add(statusText);
            _statusTitle = new TextBlock();
            _statusTitle.FontSize = 16.5;
            _statusTitle.FontWeight = FontWeights.SemiBold;
            _statusTitle.Foreground = Ui.Res("TextPrimary");
            _statusTitle.TextWrapping = TextWrapping.Wrap;
            statusText.Children.Add(_statusTitle);
            _statusDetail = new TextBlock();
            _statusDetail.FontSize = 13;
            _statusDetail.Foreground = Ui.Res("TextSecondary");
            _statusDetail.TextWrapping = TextWrapping.Wrap;
            _statusDetail.LineHeight = 19;
            _statusDetail.Margin = new Thickness(0, 6, 0, 0);
            statusText.Children.Add(_statusDetail);
            root.Children.Add(status);

            TextBlock feedLabel = Ui.Text("АДРЕС КАНАЛА ОБНОВЛЕНИЙ", "Text.Caption");
            feedLabel.Margin = new Thickness(1, 17, 0, 6);
            root.Children.Add(feedLabel);
            _feedBox = new TextBox();
            _feedBox.Text = _feedFromEnvironment ? UpdateService.ResolveFeedUrl(settings) : settings.UpdateFeedUrl;
            _feedBox.IsReadOnly = _feedFromEnvironment;
            _feedBox.IsEnabled = !_feedFromEnvironment;
            _feedBox.FontFamily = new FontFamily("Consolas");
            _feedBox.FontSize = 12.5;
            _feedBox.ToolTip = "Базовый HTTPS-адрес канала, например https://dl.aisoft.ru/scan/win-x64/stable/. Для локальной проверки допускается http://127.0.0.1:порт/.";
            AutomationProperties.SetName(_feedBox, "Адрес канала обновлений");
            _feedBox.TextChanged += delegate { FeedUrlChanged = true; };
            root.Children.Add(_feedBox);
            TextBlock feedHint = Ui.Text(_feedFromEnvironment ? "Адрес задан переменной окружения AISOFT_SCAN_UPDATE_FEED и доступен только для чтения." : "HTTPS обязателен. HTTP разрешён только для localhost при тестировании. Подпись манифеста проверяется встроенным ключом.", "Text.Muted");
            feedHint.TextWrapping = TextWrapping.Wrap;
            feedHint.LineHeight = 16;
            feedHint.Margin = new Thickness(2, 6, 2, 0);
            root.Children.Add(feedHint);

            _autoCheck = new CheckBox();
            _autoCheck.Content = "Проверять обновления автоматически при запуске и каждые 6 часов";
            _autoCheck.IsChecked = settings.AutoCheckUpdates;
            _autoCheck.Foreground = Ui.Res("TextSecondary");
            _autoCheck.FontSize = 12.5;
            _autoCheck.Margin = new Thickness(1, 13, 0, 0);
            _autoCheck.VerticalContentAlignment = VerticalAlignment.Center;
            _autoCheck.Checked += delegate { AutoCheck = true; FeedUrlChanged = true; };
            _autoCheck.Unchecked += delegate { AutoCheck = false; FeedUrlChanged = true; };
            root.Children.Add(_autoCheck);

            Border info = new Border();
            info.Background = Ui.Res("Surface2");
            info.CornerRadius = new CornerRadius(8);
            info.Padding = new Thickness(13, 10, 13, 11);
            info.Margin = new Thickness(0, 15, 0, 0);
            info.Child = Ui.Text("При установке сохраняются настройки, очередь сканов и ярлыки. Перед перезапуском приложение предложит сохранить несохранённые страницы. При неудачном запуске новой версии updater вернёт предыдущую.", "Text.Muted");
            TextBlock infoText = (TextBlock)info.Child;
            infoText.FontSize = 12;
            infoText.LineHeight = 17;
            infoText.TextWrapping = TextWrapping.Wrap;
            root.Children.Add(info);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 19, 0, 0);
            _closeButton = new Button();
            _closeButton.Style = (Style)Application.Current.Resources["SecondaryButton"];
            _closeButton.Content = "Закрыть";
            _closeButton.Width = 112;
            _closeButton.Height = 42;
            _closeButton.IsCancel = true;
            _closeButton.Click += delegate { Close(); };
            buttons.Children.Add(_closeButton);
            _checkButton = Ui.PrimaryButton(Ico.Refresh, "Проверить обновления", 42);
            _checkButton.Width = 232;
            _checkButton.Margin = new Thickness(9, 0, 0, 0);
            _checkButton.Click += async delegate { await CheckClickedAsync(); };
            buttons.Children.Add(_checkButton);
            root.Children.Add(buttons);

            Border surface = new Border();
            surface.Background = Ui.Res("Bg");
            surface.Child = root;
            Content = surface;
            if (_feedFromEnvironment) { FeedUrl = _feedBox.Text; FeedUrlChanged = false; }
            SetInitialStatus();
            Loaded += delegate { if (!_feedFromEnvironment) { _feedBox.Focus(); _feedBox.SelectAll(); } else _checkButton.Focus(); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape && !_busy) Close(); };
        }

        private void SetBadge(UpdateCheckStatus status)
        {
            Brush strong, soft;
            string icon;
            switch (status)
            {
                case UpdateCheckStatus.UpdateAvailable:
                    strong = Ui.Res("Accent"); soft = Ui.Res("AccentSoft"); icon = Ico.DownloadIcon; break;
                case UpdateCheckStatus.UpToDate:
                    strong = Ui.Res("Success"); soft = Ui.Res("SuccessSoft"); icon = Ico.CircleCheck; break;
                case UpdateCheckStatus.SignatureInvalid:
                case UpdateCheckStatus.InvalidFeed:
                    strong = Ui.Res("Danger"); soft = Ui.Res("DangerSoft"); icon = Ico.Alert; break;
                case UpdateCheckStatus.NetworkError:
                    strong = Ui.Res("Warning"); soft = Ui.Res("WarningSoft"); icon = Ico.Alert; break;
                default:
                    strong = Ui.Res("Info"); soft = Ui.Res("InfoSoft"); icon = Ico.Info; break;
            }
            _statusBadge.Background = soft;
            _statusBadge.Child = Ui.Icon(icon, 22, strong, 1.8);
        }

        private void SetInitialStatus()
        {
            UpdateManifest pending = _main.PendingUpdateForDialog;
            if (pending != null)
            {
                SetBadge(UpdateCheckStatus.UpdateAvailable);
                _statusTitle.Text = _main.UpdateReadyForDialog ? "Версия " + pending.Version + " загружена и готова к установке" : "Доступна версия " + pending.Version;
                _statusDetail.Text = _main.UpdateReadyForDialog
                    ? "Закройте это окно и нажмите «Перезапустить и установить» на плашке в главном окне."
                    : BuildNotesText(pending);
                return;
            }
            if (!string.IsNullOrWhiteSpace(_main.LastUpdateCheckMessageForDialog))
            {
                _statusTitle.Text = "Последняя проверка";
                _statusDetail.Text = _main.LastUpdateCheckMessageForDialog;
                SetBadge(UpdateCheckStatus.UpToDate);
                return;
            }
            if (string.IsNullOrWhiteSpace(UpdateService.ResolveFeedUrl(_settings)))
            {
                SetBadge(UpdateCheckStatus.NotConfigured);
                _statusTitle.Text = "Канал обновлений не настроен";
                _statusDetail.Text = "Укажите HTTPS-адрес канала ниже и нажмите «Проверить обновления». Для демонстрации запустите DemoUpdate.cmd из комплекта.";
            }
            else
            {
                SetBadge(UpdateCheckStatus.UpToDate);
                _statusTitle.Text = "Система обновлений готова";
                _statusDetail.Text = "Нажмите «Проверить обновления», чтобы узнать о новой версии. Автопроверка выполняется в фоне и не мешает сканированию.";
            }
        }

        private static string BuildNotesText(UpdateManifest manifest)
        {
            if (manifest.ReleaseNotes == null || manifest.ReleaseNotes.Length == 0) return "Новые возможности и исправления.";
            string s = string.Empty;
            for (int i = 0; i < manifest.ReleaseNotes.Length; i++)
            {
                if (i > 0) s += "\n";
                s += "• " + manifest.ReleaseNotes[i];
            }
            return s;
        }

        private async Task CheckClickedAsync()
        {
            if (_busy) return;
            _busy = true;
            string feed = (_feedBox.Text ?? string.Empty).Trim();
            FeedUrl = feed;
            FeedUrlChanged = true;
            _settings.UpdateFeedUrl = feed;
            _settings.AutoCheckUpdates = _autoCheck.IsChecked == true;
            AutoCheck = _settings.AutoCheckUpdates;
            SettingsStore.Save(_settings);
            _checkButton.IsEnabled = false;
            _closeButton.IsEnabled = false;
            _statusBadge.Background = Ui.Res("InfoSoft");
            _statusBadge.Child = Ui.Icon(Ico.Refresh, 22, Ui.Res("Info"), 1.8);
            _statusTitle.Text = "Проверяем обновления…";
            _statusDetail.Text = "Читаем подписанный манифест канала. Это обычно занимает несколько секунд.";
            try
            {
                UpdateCheckResult result = await _main.CheckForUpdatesAsyncPublic(true);
                if (result == null)
                {
                    _statusTitle.Text = "Проверка уже выполняется";
                    _statusDetail.Text = "Повторите попытку через несколько секунд.";
                    return;
                }
                SetBadge(result.Status);
                if (result.Status == UpdateCheckStatus.UpdateAvailable && result.Manifest != null)
                {
                    _statusTitle.Text = "Доступна версия " + result.Manifest.Version + " · " + (result.IsMandatory ? "обязательное обновление" : "рекомендуемое обновление");
                    _statusDetail.Text = BuildNotesText(result.Manifest) + "\n\nЗакройте окно и нажмите «Обновить» на плашке в главном окне.";
                }
                else if (result.Status == UpdateCheckStatus.UpToDate)
                {
                    _statusTitle.Text = "У вас установлена последняя версия";
                    _statusDetail.Text = "Версия " + AppInfo.Version + " актуальна. Проверено " + DateTime.Now.ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture) + ".";
                }
                else if (result.Status == UpdateCheckStatus.NotConfigured)
                {
                    _statusTitle.Text = "Канал обновлений не настроен";
                    _statusDetail.Text = result.Message;
                }
                else if (result.Status == UpdateCheckStatus.SignatureInvalid || result.Status == UpdateCheckStatus.InvalidFeed)
                {
                    _statusTitle.Text = "Обновление отклонено";
                    _statusDetail.Text = result.Message;
                }
                else
                {
                    _statusTitle.Text = "Не удалось проверить обновления";
                    _statusDetail.Text = result.Message + "\nПроверьте подключение к интернету и адрес канала. Сканирование и сохранение документов продолжают работать.";
                }
            }
            catch (Exception ex)
            {
                SetBadge(UpdateCheckStatus.InvalidFeed);
                _statusTitle.Text = "Ошибка проверки обновлений";
                _statusDetail.Text = ex.Message;
            }
            finally
            {
                _busy = false;
                _checkButton.IsEnabled = true;
                _closeButton.IsEnabled = true;
            }
        }
    }
}
