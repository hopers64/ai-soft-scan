using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AISoftScan.Updates;

namespace AISoftScan
{
    public sealed partial class MainWindow
    {
        private Border _updateBanner;
        private TextBlock _updateTitle;
        private TextBlock _updateSubtitle;
        private Border _updateProgressTrack;
        private Border _updateProgressFill;
        private Button _updatePrimaryButton;
        private Button _updateLaterButton;
        private Button _updateDetailsButton;
        private bool _updateCheckRunning;
        private bool _updateDownloading;
        private bool _updateReadyToInstall;
        private UpdateManifest _pendingUpdate;
        private CancellationTokenSource _updateDownloadCts;
        private string _downloadedInstallerPath;
        private DispatcherTimer _updateTimer;
        private bool _updateAfterSave;
        private string _lastUpdateError;
        private string _updateToken;
        private string _updatedVersion;
        private string _rollbackNotice;
        private string _lastUpdateCheckMessage;

        internal UpdateManifest PendingUpdateForDialog { get { return _pendingUpdate; } }
        internal bool UpdateReadyForDialog { get { return _updateReadyToInstall; } }
        internal string LastUpdateCheckMessageForDialog { get { return _lastUpdateCheckMessage; } }

        private void ParseUpdateArguments()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 1; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--update-token", StringComparison.OrdinalIgnoreCase)) _updateToken = args[i + 1];
                else if (string.Equals(args[i], "--updated", StringComparison.OrdinalIgnoreCase)) _updatedVersion = args[i + 1];
                else if (string.Equals(args[i], "--rollback-notice", StringComparison.OrdinalIgnoreCase)) _rollbackNotice = args[i + 1];
            }
        }

        private void HandleUpdateStartupSignals()
        {
            try
            {
                if (!string.IsNullOrEmpty(_updateToken))
                {
                    string dir = UpdatePaths.HealthDirectory(AppPaths.LocalDataDirectory);
                    Directory.CreateDirectory(dir);
                    string file = UpdatePaths.HealthFile(AppPaths.LocalDataDirectory, _updateToken);
                    File.WriteAllText(file, AppInfo.Version + "\n" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture), new UTF8Encoding(false));
                    Log.Write("UPDATE health confirmed for token " + _updateToken + " version " + AppInfo.Version);
                }
                if (!string.IsNullOrEmpty(_updatedVersion))
                {
                    ShowToast("Обновление до версии " + _updatedVersion + " успешно установлено.", ToastKind.Success);
                }
                else if (!string.IsNullOrEmpty(_rollbackNotice))
                {
                    ShowToast(_rollbackNotice, ToastKind.Error);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Подтверждение здоровья после обновления", ex);
            }
        }

        private void BuildUpdateBanner()
        {
            _updateBanner = new Border();
            _updateBanner.Background = Ui.Res("InfoSoft");
            _updateBanner.BorderBrush = Ui.Hex("#BCD1EB");
            _updateBanner.BorderThickness = new Thickness(0, 0, 0, 1);
            _updateBanner.Visibility = Visibility.Collapsed;
            Grid.SetRow(_updateBanner, 1);
            _mainGrid.Children.Add(_updateBanner);

            Grid row = new Grid();
            row.Margin = new Thickness(28, 9, 24, 10);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _updateBanner.Child = row;

            Border iconBadge = new Border();
            iconBadge.Width = 36;
            iconBadge.Height = 36;
            iconBadge.CornerRadius = new CornerRadius(6);
            iconBadge.Background = Ui.Res("AccentSoft");
            iconBadge.VerticalAlignment = VerticalAlignment.Center;
            iconBadge.Margin = new Thickness(0, 0, 11, 0);
            iconBadge.Child = Ui.Icon(Ico.Refresh, 19, Ui.Res("Accent"), 1.8);
            row.Children.Add(iconBadge);

            StackPanel textStack = new StackPanel();
            textStack.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(textStack, 1);
            row.Children.Add(textStack);

            _updateTitle = new TextBlock();
            _updateTitle.Text = "Доступно обновление";
            _updateTitle.FontSize = 13.5;
            _updateTitle.FontWeight = FontWeights.SemiBold;
            _updateTitle.Foreground = Ui.Res("TextPrimary");
            textStack.Children.Add(_updateTitle);

            _updateSubtitle = new TextBlock();
            _updateSubtitle.FontSize = 12;
            _updateSubtitle.Foreground = Ui.Res("TextSecondary");
            _updateSubtitle.Margin = new Thickness(0, 2, 16, 0);
            _updateSubtitle.TextTrimming = TextTrimming.CharacterEllipsis;
            textStack.Children.Add(_updateSubtitle);

            _updateProgressTrack = new Border();
            _updateProgressTrack.Height = 3;
            _updateProgressTrack.Background = Ui.Hex("#C5D8EF");
            _updateProgressTrack.CornerRadius = new CornerRadius(2);
            _updateProgressTrack.Margin = new Thickness(0, 6, 24, 1);
            _updateProgressTrack.Visibility = Visibility.Collapsed;
            _updateProgressTrack.ClipToBounds = true;
            _updateProgressFill = new Border();
            _updateProgressFill.Height = 3;
            _updateProgressFill.Width = 0;
            _updateProgressFill.Background = Ui.Res("Accent");
            _updateProgressFill.CornerRadius = new CornerRadius(2);
            _updateProgressFill.HorizontalAlignment = HorizontalAlignment.Left;
            _updateProgressTrack.Child = _updateProgressFill;
            textStack.Children.Add(_updateProgressTrack);

            _updateDetailsButton = new Button();
            _updateDetailsButton.Style = (Style)Application.Current.Resources["GhostButton"];
            _updateDetailsButton.Content = "Что нового";
            _updateDetailsButton.Height = 34;
            _updateDetailsButton.Padding = new Thickness(11, 0, 11, 0);
            _updateDetailsButton.VerticalAlignment = VerticalAlignment.Center;
            _updateDetailsButton.Foreground = Ui.Res("TextSecondary");
            _updateDetailsButton.Click += delegate { OpenUpdateDialog(); };
            Grid.SetColumn(_updateDetailsButton, 2);
            row.Children.Add(_updateDetailsButton);

            _updateLaterButton = new Button();
            _updateLaterButton.Style = (Style)Application.Current.Resources["GhostButton"];
            _updateLaterButton.Content = "Позже";
            _updateLaterButton.Height = 34;
            _updateLaterButton.Padding = new Thickness(11, 0, 11, 0);
            _updateLaterButton.VerticalAlignment = VerticalAlignment.Center;
            _updateLaterButton.Margin = new Thickness(2, 0, 0, 0);
            _updateLaterButton.Click += delegate { OnUpdateLaterClicked(); };
            Grid.SetColumn(_updateLaterButton, 3);
            row.Children.Add(_updateLaterButton);

            _updatePrimaryButton = Ui.PrimaryButton(Ico.Save, "Обновить", 34);
            _updatePrimaryButton.FontSize = 12.5;
            _updatePrimaryButton.Padding = new Thickness(13, 0, 14, 0);
            _updatePrimaryButton.Margin = new Thickness(8, 0, 0, 0);
            _updatePrimaryButton.VerticalAlignment = VerticalAlignment.Center;
            _updatePrimaryButton.Click += delegate { OnUpdatePrimaryClicked(); };
            Grid.SetColumn(_updatePrimaryButton, 4);
            row.Children.Add(_updatePrimaryButton);
        }

        private void StartAutoUpdateCheck()
        {
            if (!_settings.AutoCheckUpdates) return;
            if (string.IsNullOrWhiteSpace(UpdateService.ResolveFeedUrl(_settings))) return;
            DispatcherTimer first = new DispatcherTimer();
            first.Interval = TimeSpan.FromMilliseconds(1100);
            first.Tick += async delegate
            {
                first.Stop();
                if (_settings.AutoCheckUpdates) await CheckForUpdatesAsync(false);
            };
            first.Start();
            if (_updateTimer == null)
            {
                _updateTimer = new DispatcherTimer();
                _updateTimer.Interval = TimeSpan.FromHours(6);
                _updateTimer.Tick += async delegate
                {
                    if (_settings.AutoCheckUpdates && !_isScanning && !_isExporting) await CheckForUpdatesAsync(false);
                };
                _updateTimer.Start();
            }
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsyncPublic(bool manual)
        {
            return await CheckForUpdatesAsync(manual);
        }

        private async Task<UpdateCheckResult> CheckForUpdatesAsync(bool manual)
        {
            if (_updateCheckRunning) return null;
            string feed = UpdateService.ResolveFeedUrl(_settings);
            UpdateCheckResult result;
            if (string.IsNullOrWhiteSpace(feed))
            {
                result = new UpdateCheckResult();
                result.Status = UpdateCheckStatus.NotConfigured;
                result.Message = "Канал обновлений не настроен. Укажите адрес HTTPS-канала в разделе «Обновления».";
                result.CurrentVersion = AppInfo.Version;
                _lastUpdateCheckMessage = result.Message;
                if (manual) ShowToast(result.Message, ToastKind.Info);
                return result;
            }
            _updateCheckRunning = true;
            try
            {
                using (CancellationTokenSource cts = new CancellationTokenSource())
                {
                    result = await UpdateService.CheckAsync(feed, AppInfo.Version, AppInfo.Channel, cts.Token);
                }
                _settings.LastUpdateCheckUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                SettingsStore.Save(_settings);
                _lastUpdateCheckMessage = result.Message;
                if (result.Status == UpdateCheckStatus.UpdateAvailable && result.Manifest != null)
                {
                    _lastUpdateError = null;
                    bool skipped = !manual && !result.IsMandatory && string.Equals(_settings.SkippedUpdateVersion, result.Manifest.Version, StringComparison.OrdinalIgnoreCase);
                    if (!skipped) ShowUpdateAvailable(result.Manifest, result.IsMandatory);
                }
                else if (!_updateDownloading && !_updateReadyToInstall)
                {
                    HideUpdateBanner();
                    if (manual)
                    {
                        ToastKind kind = result.Status == UpdateCheckStatus.UpToDate ? ToastKind.Success : (result.Status == UpdateCheckStatus.NetworkError || result.Status == UpdateCheckStatus.NotConfigured ? ToastKind.Info : ToastKind.Error);
                        ShowToast(result.Message, kind);
                    }
                    else if (result.Status != UpdateCheckStatus.UpToDate)
                    {
                        Log.Write("UPDATE auto-check: " + result.Status + ": " + result.Message);
                    }
                }
                return result;
            }
            catch (Exception ex)
            {
                Log.Error("Проверка обновлений", ex);
                result = new UpdateCheckResult();
                result.Status = UpdateCheckStatus.NetworkError;
                result.Message = "Не удалось проверить обновления: " + ex.Message;
                result.CurrentVersion = AppInfo.Version;
                _lastUpdateCheckMessage = result.Message;
                if (manual) ShowToast(result.Message, ToastKind.Error);
                return result;
            }
            finally
            {
                _updateCheckRunning = false;
            }
        }

        private void ShowUpdateAvailable(UpdateManifest manifest, bool mandatory)
        {
            _pendingUpdate = manifest;
            _updateReadyToInstall = false;
            _downloadedInstallerPath = null;
            _updateDownloading = false;
            _updateBanner.Visibility = Visibility.Visible;
            _updateTitle.Text = (mandatory ? "Важное обновление · " : "Доступна версия ") + (mandatory ? manifest.Version : manifest.Version);
            if (!mandatory)
            {
                string note = (manifest.ReleaseNotes != null && manifest.ReleaseNotes.Length > 0) ? manifest.ReleaseNotes[0] : "Новые возможности и исправления.";
                _updateSubtitle.Text = note;
            }
            else
            {
                _updateSubtitle.Text = "Рекомендуется установить сейчас. " + ((manifest.ReleaseNotes != null && manifest.ReleaseNotes.Length > 0) ? manifest.ReleaseNotes[0] : string.Empty);
            }
            _updateProgressTrack.Visibility = Visibility.Collapsed;
            _updateProgressFill.Width = 0;
            _updatePrimaryButton.Content = Ui.ButtonContent(Ico.DownloadIcon, "Обновить", 16, 7);
            _updatePrimaryButton.IsEnabled = true;
            _updateLaterButton.Content = "Позже";
            _updateLaterButton.Visibility = mandatory ? Visibility.Collapsed : Visibility.Visible;
            _updateDetailsButton.Visibility = Visibility.Visible;
            // Если файл уже был скачан и его хэш совпадает, не загружаем повторно.
            try
            {
                string cached = UpdateService.TargetInstallerPath(AppPaths.LocalDataDirectory, manifest);
                if (File.Exists(cached) && UpdateHash.EqualsHex(UpdateHash.Sha256File(cached), manifest.Installer.Sha256) && new FileInfo(cached).Length == manifest.Installer.Size)
                {
                    _downloadedInstallerPath = cached;
                    _updateReadyToInstall = true;
                    SetUpdateReadyUi();
                }
            }
            catch { }
        }

        private void SetUpdateReadyUi()
        {
            if (_pendingUpdate == null) return;
            _updateDownloading = false;
            _updateReadyToInstall = true;
            _updateProgressTrack.Visibility = Visibility.Collapsed;
            _updateTitle.Text = "Обновление " + _pendingUpdate.Version + " готово к установке";
            _updateSubtitle.Text = "Загрузка завершена · SHA-256 подтверждён · " + FormatBytes(_pendingUpdate.Installer.Size);
            _updatePrimaryButton.Content = Ui.ButtonContent(Ico.Refresh, "Перезапустить и установить", 16, 7);
            _updatePrimaryButton.IsEnabled = true;
            _updateLaterButton.Content = "Позже";
            _updateLaterButton.Visibility = _pendingUpdate.Mandatory ? Visibility.Collapsed : Visibility.Visible;
            _updateDetailsButton.Visibility = Visibility.Visible;
        }

        private void HideUpdateBanner()
        {
            if (_updateBanner != null) _updateBanner.Visibility = Visibility.Collapsed;
        }

        private void OnUpdateLaterClicked()
        {
            if (_updateDownloading)
            {
                if (_updateDownloadCts != null) { try { _updateDownloadCts.Cancel(); } catch { } }
                return;
            }
            if (_pendingUpdate != null)
            {
                _settings.SkippedUpdateVersion = _pendingUpdate.Version;
                SettingsStore.Save(_settings);
                _lastUpdateCheckMessage = "Обновление " + _pendingUpdate.Version + " отложено.";
            }
            HideUpdateBanner();
        }

        private void OnUpdatePrimaryClicked()
        {
            if (_updateReadyToInstall) BeginApplyPendingUpdate();
            else if (!_updateDownloading) StartUpdateDownloadAsync();
        }

        private async void StartUpdateDownloadAsync()
        {
            if (_updateDownloading || _pendingUpdate == null) return;
            UpdateManifest manifest = _pendingUpdate;
            string feed = UpdateService.ResolveFeedUrl(_settings);
            string target = UpdateService.TargetInstallerPath(AppPaths.LocalDataDirectory, manifest);
            _updateDownloading = true;
            _updateReadyToInstall = false;
            _downloadedInstallerPath = null;
            _updateDownloadCts = new CancellationTokenSource();
            CancellationToken token = _updateDownloadCts.Token;
            _updateTitle.Text = "Загружаем обновление " + manifest.Version;
            _updateSubtitle.Text = "Подключение к серверу обновлений…";
            _updateProgressTrack.Visibility = Visibility.Visible;
            _updateProgressFill.Width = 0;
            _updatePrimaryButton.IsEnabled = false;
            _updatePrimaryButton.Content = Ui.ButtonContent(Ico.DownloadIcon, "Загрузка…", 16, 7);
            _updateLaterButton.Content = "Отменить загрузку";
            _updateLaterButton.Visibility = Visibility.Visible;
            _updateDetailsButton.Visibility = Visibility.Collapsed;
            try
            {
                string hash = await UpdateService.DownloadAsync(feed, manifest, target, delegate(long done, long total)
                {
                    Dispatcher.BeginInvoke(new Action(delegate { UpdateDownloadProgress(done, total); }));
                }, token);
                if (!UpdateHash.EqualsHex(hash, manifest.Installer.Sha256)) throw new UpdateException("Контрольная сумма загруженного файла не совпала с манифестом.");
                _downloadedInstallerPath = target;
                _updateTitle.Text = "Обновление " + manifest.Version + " готово к установке";
                SetUpdateReadyUi();
                ShowToast("Обновление " + manifest.Version + " загружено и проверено.", ToastKind.Success);
            }
            catch (OperationCanceledException)
            {
                _updateDownloading = false;
                ResetBannerToAvailable();
                ShowToast("Загрузка обновления отменена.", ToastKind.Info);
            }
            catch (Exception ex)
            {
                _updateDownloading = false;
                _lastUpdateError = ex.Message;
                Log.Error("Загрузка обновления", ex);
                ResetBannerToAvailable();
                _updateSubtitle.Text = "Ошибка загрузки: " + ex.Message;
                ShowToast("Не удалось загрузить обновление: " + ex.Message, ToastKind.Error);
            }
            finally
            {
                if (_updateDownloadCts != null) { try { _updateDownloadCts.Dispose(); } catch { } _updateDownloadCts = null; }
                _updateDownloading = false;
            }
        }

        private void ResetBannerToAvailable()
        {
            if (_pendingUpdate == null) return;
            _updateReadyToInstall = false;
            _updateDownloading = false;
            _downloadedInstallerPath = null;
            _updateProgressTrack.Visibility = Visibility.Collapsed;
            _updateProgressFill.Width = 0;
            _updateTitle.Text = "Доступна версия " + _pendingUpdate.Version;
            string note = (_pendingUpdate.ReleaseNotes != null && _pendingUpdate.ReleaseNotes.Length > 0) ? _pendingUpdate.ReleaseNotes[0] : "Новые возможности и исправления.";
            _updateSubtitle.Text = note;
            _updatePrimaryButton.Content = Ui.ButtonContent(Ico.DownloadIcon, "Обновить", 16, 7);
            _updatePrimaryButton.IsEnabled = true;
            _updateLaterButton.Content = "Позже";
            _updateLaterButton.Visibility = _pendingUpdate.Mandatory ? Visibility.Collapsed : Visibility.Visible;
            _updateDetailsButton.Visibility = Visibility.Visible;
        }

        private void UpdateDownloadProgress(long done, long total)
        {
            if (!_updateDownloading || _pendingUpdate == null) return;
            double fraction = total > 0 ? Math.Max(0, Math.Min(1.0, (double)done / total)) : 0;
            string percent = total > 0 ? ((int)Math.Round(fraction * 100)) + "%" : FormatBytes(done);
            _updateSubtitle.Text = "Загрузка… " + percent + (total > 0 ? " · " + FormatBytes(done) + " из " + FormatBytes(total) : string.Empty);
            double width = _updateProgressTrack.ActualWidth;
            if (width <= 0) width = 700;
            _updateProgressFill.Width = Math.Max(0, width * fraction);
        }

        /// <summary>Загрузка обновления по кнопке внутри окна «Обновления» с тем же контролем SHA-256 и тем же кэшем.</summary>
        internal async Task DownloadUpdateForDialogAsync(UpdateManifest manifest, string feed, Action<long, long> progress, CancellationToken token)
        {
            if (manifest == null) throw new UpdateException("Нет данных об обновлении.");
            string target = UpdateService.TargetInstallerPath(AppPaths.LocalDataDirectory, manifest);
            string hash = await UpdateService.DownloadAsync(feed, manifest, target, progress, token);
            if (!UpdateHash.EqualsHex(hash, manifest.Installer.Sha256)) throw new UpdateException("Контрольная сумма загруженного файла не совпала с манифестом.");
            _pendingUpdate = manifest;
            _downloadedInstallerPath = target;
            _updateDownloading = false;
            _updateReadyToInstall = true;
            if (_updateBanner != null) _updateBanner.Visibility = Visibility.Visible;
            SetUpdateReadyUi();
        }

        private void BeginApplyPendingUpdate()
        {
            if (!_updateReadyToInstall || _pendingUpdate == null || string.IsNullOrEmpty(_downloadedInstallerPath)) return;
            if (_isScanning || _isExporting)
            {
                ShowToast("Дождитесь окончания текущей операции, затем установите обновление.", ToastKind.Info);
                return;
            }
            if (_previewBitmapStored != null) ClearPreview();
            if (_pages.Count > 0 && _documentDirty && !_isDemoDocument)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "Перед установкой обновления " + _pendingUpdate.Version + " несохранённые страницы нужно закрыть.\n\nСохранить документ сейчас?",
                    AppInfo.ProductName + " · Обновление", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Cancel) return;
                if (r == MessageBoxResult.Yes)
                {
                    _updateAfterSave = true;
                    StartSaveFlow();
                    return;
                }
            }
            ProceedApplyPendingUpdate();
        }

        private void ProceedApplyPendingUpdate()
        {
            if (_pendingUpdate == null || string.IsNullOrEmpty(_downloadedInstallerPath) || !File.Exists(_downloadedInstallerPath))
            {
                ShowToast("Файл обновления не найден. Загрузите обновление повторно.", ToastKind.Error);
                return;
            }
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                string installDir = Path.GetDirectoryName(exePath);
                string appExeName = Path.GetFileName(exePath);
                string installedUpdater = Path.Combine(installDir, "AISoftScan.Updater.exe");
                if (!File.Exists(installedUpdater))
                {
                    ShowToast("Автоустановка доступна в установленной версии. Запустите скачанный установщик вручную.", ToastKind.Info, "Показать файл", delegate { Ui.ShowInExplorer(_downloadedInstallerPath); });
                    return;
                }
                string localRoot = AppPaths.LocalDataDirectory;
                string runnerDir = UpdatePaths.RunnerDirectory(localRoot);
                Directory.CreateDirectory(runnerDir);
                string runnerExe = Path.Combine(runnerDir, "AISoftScan.Updater.exe");
                File.Copy(installedUpdater, runnerExe, true);
                string cacheFile = Path.Combine(UpdatePaths.CacheDirectory(localRoot), "AI-Soft-Scan-Setup-" + AppInfo.Version + ".exe");
                UpdaterState state = new UpdaterState();
                state.Token = Guid.NewGuid().ToString("N");
                state.ParentPid = Process.GetCurrentProcess().Id;
                state.FromVersion = AppInfo.Version;
                state.ToVersion = _pendingUpdate.Version;
                state.InstallDir = installDir;
                state.AppExeName = appExeName;
                state.InstallerPath = _downloadedInstallerPath;
                state.InstallerSha256 = _pendingUpdate.Installer.Sha256;
                state.PreviousVersion = AppInfo.Version;
                if (File.Exists(cacheFile))
                {
                    state.PreviousInstallerPath = cacheFile;
                    state.PreviousInstallerSha256 = UpdateHash.Sha256File(cacheFile);
                }
                state.HealthTimeoutSeconds = 30;
                state.CreatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                string updatesDir = UpdatePaths.UpdatesDirectory(localRoot);
                Directory.CreateDirectory(updatesDir);
                string statePath = UpdatePaths.StateFile(localRoot);
                string tmp = statePath + ".tmp";
                File.WriteAllText(tmp, UpdateJson.Serialize(state), new UTF8Encoding(false));
                if (File.Exists(statePath))
                {
                    try { File.Replace(tmp, statePath, null); }
                    catch { File.Copy(tmp, statePath, true); try { File.Delete(tmp); } catch { } }
                }
                else File.Move(tmp, statePath);
                Log.Write("UPDATE apply requested token=" + state.Token + " " + state.FromVersion + " -> " + state.ToVersion + " installDir=" + installDir);
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = runnerExe;
                psi.Arguments = "--apply \"" + statePath + "\"";
                psi.WorkingDirectory = runnerDir;
                psi.UseShellExecute = false;
                Process.Start(psi);
                _allowClose = true;
                Close();
            }
            catch (Exception ex)
            {
                Log.Error("Запуск установки обновления", ex);
                ShowToast("Не удалось запустить установку обновления: " + ex.Message, ToastKind.Error);
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " Б";
            if (bytes < 1024 * 1024) return Math.Round(bytes / 1024.0, 1).ToString("0.#", CultureInfo.InvariantCulture) + " КБ";
            return Math.Round(bytes / (1024.0 * 1024.0), 2).ToString("0.##", CultureInfo.InvariantCulture) + " МБ";
        }

        private void OpenUpdateDialog()
        {
            UpdateDialog dlg = new UpdateDialog(this, _settings, this);
            dlg.ShowDialog();
            if (dlg.FeedUrlChanged)
            {
                _settings.UpdateFeedUrl = dlg.FeedUrl;
                _settings.AutoCheckUpdates = dlg.AutoCheck;
                SettingsStore.Save(_settings);
            }
            if (dlg.StartInstallRequested) BeginApplyPendingUpdate();
        }
    }
}
