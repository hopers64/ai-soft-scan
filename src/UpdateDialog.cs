using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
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
        private Button _updateButton;
        private Border _progressTrack;
        private Rectangle _progressFill;
        private double _progressFraction;
        private bool _downloading;
        private CancellationTokenSource _downloadCts;
        private bool _busy;

        public bool FeedUrlChanged { get; private set; }
        public string FeedUrl { get; private set; }
        public bool AutoCheck { get; private set; }
        public bool StartInstallRequested { get; private set; }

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

            _progressTrack = new Border();
            _progressTrack.Height = 8;
            _progressTrack.CornerRadius = new CornerRadius(4);
            _progressTrack.Background = Ui.Res("BorderSoft");
            _progressTrack.Margin = new Thickness(0, 10, 0, 0);
            _progressTrack.Visibility = Visibility.Collapsed;
            _progressFill = new Rectangle();
            _progressFill.Height = 8; _progressFill.RadiusX = 4; _progressFill.RadiusY = 4; _progressFill.Fill = Ui.Res("Accent");
            _progressFill.HorizontalAlignment = HorizontalAlignment.Left; _progressFill.Width = 0;
            _progressTrack.Child = _progressFill;
            _progressTrack.SizeChanged += delegate { UpdateDialogProgressWidth(); };
            root.Children.Add(_progressTrack);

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
            _closeButton.Click += delegate { OnCloseClicked(); };
            buttons.Children.Add(_closeButton);
            _checkButton = Ui.PrimaryButton(Ico.Refresh, "Проверить обновления", 42);
            _checkButton.Width = 232;
            _checkButton.Margin = new Thickness(9, 0, 0, 0);
            _checkButton.Click += async delegate { await CheckClickedAsync(); };
            buttons.Children.Add(_checkButton);
            _updateButton = Ui.PrimaryButton(Ico.DownloadIcon, "Обновить", 42);
            _updateButton.Width = 238;
            _updateButton.Height = 42;
            _updateButton.Margin = new Thickness(9, 0, 0, 0);
            _updateButton.Visibility = Visibility.Collapsed;
            AutomationProperties.SetName(_updateButton, "Обновить из окна обновлений");
            _updateButton.Click += async delegate { await UpdateClickedAsync(); };
            buttons.Children.Add(_updateButton);
            root.Children.Add(buttons);

            Border surface = new Border();
            surface.Background = Ui.Res("Bg");
            surface.Child = root;
            Content = surface;
            if (_feedFromEnvironment) { FeedUrl = _feedBox.Text; FeedUrlChanged = false; }
            SetInitialStatus();
            UpdateActionButtons();
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (_downloading)
                {
                    if (_downloadCts != null) { try { _downloadCts.Cancel(); } catch { } }
                    e.Cancel = true;
                }
            };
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
                    ? "Нажмите «Перезапустить и установить» прямо в этом окне. Приложение закроется, установщик покажет прогресс и запустит новую версию."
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
                    _statusDetail.Text = BuildNotesText(result.Manifest) + "\n\nНажмите «Обновить до " + result.Manifest.Version + "» прямо в этом окне — закрывать его не нужно.";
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
                UpdateActionButtons();
            }
        }

        private void OnCloseClicked()
        {
            if (_downloading)
            {
                if (_downloadCts != null) { try { _downloadCts.Cancel(); } catch { } }
                return;
            }
            if (!_busy) Close();
        }

        private void UpdateActionButtons()
        {
            if (_updateButton == null || _checkButton == null) return;
            UpdateManifest pending = _main.PendingUpdateForDialog;
            if (pending == null)
            {
                _updateButton.Visibility = Visibility.Collapsed;
                _checkButton.Style = (Style)Application.Current.Resources["PrimaryButton"];
                _checkButton.Width = 232;
                _updateButton.Width = 238;
                return;
            }
            _checkButton.Style = (Style)Application.Current.Resources["SecondaryButton"];
            _checkButton.Width = 228;
            _updateButton.Visibility = Visibility.Visible;
            _updateButton.Width = 238;
            if (!_downloading)
            {
                _updateButton.Content = _main.UpdateReadyForDialog
                    ? Ui.ButtonContent(Ico.Refresh, "Перезапустить и установить", 16, 7)
                    : Ui.ButtonContent(Ico.DownloadIcon, "Обновить до " + pending.Version, 16, 7);
                _updateButton.IsEnabled = !_busy;
                _updateButton.Height = 42;
            }
        }

        private void UpdateDialogProgressWidth()
        {
            if (_progressTrack == null || _progressFill == null) return;
            double w = _progressTrack.ActualWidth;
            if (w > 0) _progressFill.Width = Math.Max(0, w * Math.Max(0, Math.Min(1.0, _progressFraction)));
        }

        private void ShowDialogProgress(long done, long total)
        {
            if (!_downloading) return;
            _progressFraction = total > 0 ? Math.Max(0, Math.Min(1.0, (double)done / total)) : 0;
            _progressTrack.Visibility = Visibility.Visible;
            UpdateDialogProgressWidth();
            string percent = total > 0 ? ((int)Math.Round(_progressFraction * 100)) + "%" : DialogFormatBytes(done);
            _statusDetail.Text = "Загрузка… " + percent + (total > 0 ? " · " + DialogFormatBytes(done) + " из " + DialogFormatBytes(total) : string.Empty);
        }

        private static string DialogFormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " Б";
            if (bytes < 1024 * 1024) return Math.Round(bytes / 1024.0, 1).ToString("0.#", CultureInfo.InvariantCulture) + " КБ";
            return Math.Round(bytes / (1024.0 * 1024.0), 2).ToString("0.##", CultureInfo.InvariantCulture) + " МБ";
        }

        private void ResetDialogDownloadUi(string detail)
        {
            _downloading = false;
            _busy = false;
            _progressTrack.Visibility = Visibility.Collapsed;
            _progressFill.Width = 0;
            _progressFraction = 0;
            _closeButton.Content = "Закрыть";
            _closeButton.Width = 112;
            _closeButton.IsEnabled = true;
            _checkButton.IsEnabled = true;
            _feedBox.IsEnabled = !_feedFromEnvironment;
            _autoCheck.IsEnabled = true;
            _statusDetail.Text = detail;
            UpdateManifest pending = _main.PendingUpdateForDialog;
            if (pending != null)
            {
                _statusTitle.Text = "Доступна версия " + pending.Version;
                SetBadge(UpdateCheckStatus.UpdateAvailable);
            }
            UpdateActionButtons();
        }

        private async Task UpdateClickedAsync()
        {
            if (_busy || _downloading) return;
            UpdateManifest pending = _main.PendingUpdateForDialog;
            if (pending == null) return;
            if (_main.UpdateReadyForDialog)
            {
                StartInstallRequested = true;
                Close();
                return;
            }
            _busy = true;
            _downloading = true;
            _downloadCts = new CancellationTokenSource();
            _settings.UpdateFeedUrl = (_feedBox.Text ?? string.Empty).Trim();
            _settings.AutoCheckUpdates = _autoCheck.IsChecked == true;
            FeedUrl = _settings.UpdateFeedUrl;
            AutoCheck = _settings.AutoCheckUpdates;
            FeedUrlChanged = true;
            SettingsStore.Save(_settings);
            UpdateActionButtons();
            _updateButton.IsEnabled = false;
            _updateButton.Content = Ui.ButtonContent(Ico.DownloadIcon, "Загрузка…", 16, 7);
            _checkButton.IsEnabled = false;
            _closeButton.Content = "Отменить загрузку";
            _closeButton.Width = 164;
            _closeButton.IsEnabled = true;
            _feedBox.IsEnabled = false;
            _autoCheck.IsEnabled = false;
            _progressFraction = 0;
            _progressFill.Width = 0;
            _progressTrack.Visibility = Visibility.Visible;
            _statusBadge.Background = Ui.Res("InfoSoft");
            _statusBadge.Child = Ui.Icon(Ico.DownloadIcon, 22, Ui.Res("Info"), 1.8);
            _statusTitle.Text = "Загружаем обновление " + pending.Version;
            _statusDetail.Text = "Подключение к серверу обновлений…";
            try
            {
                await _main.DownloadUpdateForDialogAsync(pending, _settings.UpdateFeedUrl, delegate(long done, long total)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { ShowDialogProgress(done, total); }));
                }, _downloadCts.Token);
                _downloading = false;
                _busy = false;
                _progressTrack.Visibility = Visibility.Collapsed;
                _closeButton.Content = "Закрыть";
                _closeButton.Width = 112;
                _checkButton.IsEnabled = true;
                _closeButton.IsEnabled = true;
                _feedBox.IsEnabled = !_feedFromEnvironment;
                _autoCheck.IsEnabled = true;
                _statusTitle.Text = "Версия " + pending.Version + " загружена и проверена";
                _statusDetail.Text = "SHA-256 подтверждён. Нажмите «Перезапустить и установить» — приложение закроется, откроется окно прогресса установки, затем запустится новая версия.";
                SetBadge(UpdateCheckStatus.UpdateAvailable);
            }
            catch (OperationCanceledException)
            {
                ResetDialogDownloadUi("Загрузка обновления отменена. Можно повторить.");
            }
            catch (Exception ex)
            {
                ResetDialogDownloadUi("Не удалось загрузить обновление: " + ex.Message + "\nПроверьте подключение и повторите попытку.");
                SetBadge(UpdateCheckStatus.NetworkError);
            }
            finally
            {
                if (_downloadCts != null) { try { _downloadCts.Dispose(); } catch { } _downloadCts = null; }
                _downloading = false;
                _busy = false;
                UpdateActionButtons();
            }
        }
    }
}
