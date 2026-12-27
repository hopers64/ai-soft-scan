using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace AISoftScan
{
    public sealed partial class MainWindow
    {
        private Border _exportOverlay;
        private Border _exportProgressFill;
        private TextBlock _exportStage;
        private TextBlock _exportPercent;
        private TextBlock _exportFileInfo;
        private Button _exportCancelButton;
        private CancellationTokenSource _exportCts;

        private void EnsureExportOverlay()
        {
            if (_exportOverlay != null) return;
            Border overlay = new Border();
            overlay.Background = Ui.Hex("#9918202C");
            overlay.Visibility = Visibility.Collapsed;
            Grid.SetColumnSpan(overlay, 2);
            Panel.SetZIndex(overlay, 60);

            Border card = new Border();
            card.Width = 454;
            card.Background = Ui.Res("Surface");
            card.BorderBrush = Ui.Res("BorderStrong");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(10);
            card.Padding = new Thickness(28, 26, 28, 22);
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 36, ShadowDepth = 12, Opacity = 0.45 };
            overlay.Child = card;

            StackPanel sp = new StackPanel();
            card.Child = sp;

            Border badge = new Border();
            badge.Width = 48;
            badge.Height = 48;
            badge.CornerRadius = new CornerRadius(14);
            badge.Background = Ui.Res("AccentSoft");
            badge.HorizontalAlignment = HorizontalAlignment.Left;
            badge.Child = Ui.Icon(Ico.Save, 24, Ui.Res("Accent"));
            sp.Children.Add(badge);

            TextBlock title = new TextBlock();
            title.Text = "Сохраняем документ";
            title.FontSize = 22;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Ui.Res("TextPrimary");
            title.Margin = new Thickness(0, 15, 0, 0);
            sp.Children.Add(title);

            _exportStage = new TextBlock();
            _exportStage.Text = "Подготовка…";
            _exportStage.FontSize = 13.5;
            _exportStage.Foreground = Ui.Res("TextSecondary");
            _exportStage.Margin = new Thickness(0, 6, 0, 0);
            _exportStage.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(_exportStage);

            _exportFileInfo = new TextBlock();
            _exportFileInfo.Text = string.Empty;
            _exportFileInfo.FontSize = 11.5;
            _exportFileInfo.Foreground = Ui.Res("TextMuted");
            _exportFileInfo.Margin = new Thickness(0, 4, 0, 0);
            _exportFileInfo.TextTrimming = TextTrimming.CharacterEllipsis;
            sp.Children.Add(_exportFileInfo);

            Border track = new Border();
            track.Width = 398;
            track.Height = 6;
            track.Background = Ui.Res("Surface2");
            track.CornerRadius = new CornerRadius(3);
            track.HorizontalAlignment = HorizontalAlignment.Left;
            track.Margin = new Thickness(0, 18, 0, 0);
            track.ClipToBounds = true;
            _exportProgressFill = new Border();
            _exportProgressFill.Width = 0;
            _exportProgressFill.Height = 6;
            _exportProgressFill.Background = Ui.Res("Accent");
            _exportProgressFill.HorizontalAlignment = HorizontalAlignment.Left;
            _exportProgressFill.CornerRadius = new CornerRadius(3);
            track.Child = _exportProgressFill;
            sp.Children.Add(track);

            Grid bottom = new Grid();
            bottom.Margin = new Thickness(0, 16, 0, 0);
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _exportPercent = new TextBlock();
            _exportPercent.Text = "0%";
            _exportPercent.FontSize = 13;
            _exportPercent.FontWeight = FontWeights.SemiBold;
            _exportPercent.Foreground = Ui.Res("Accent");
            _exportPercent.VerticalAlignment = VerticalAlignment.Center;
            bottom.Children.Add(_exportPercent);
            _exportCancelButton = new Button();
            _exportCancelButton.Style = (Style)Application.Current.Resources["GhostButton"];
            _exportCancelButton.Content = "Отменить сохранение";
            _exportCancelButton.Height = 34;
            _exportCancelButton.Padding = new Thickness(12, 0, 12, 0);
            _exportCancelButton.Click += delegate { CancelExport(); };
            Grid.SetColumn(_exportCancelButton, 1);
            bottom.Children.Add(_exportCancelButton);
            sp.Children.Add(bottom);

            _exportOverlay = overlay;
            _root.Children.Add(overlay);
        }

        private async void StartSaveFlow()
        {
            if (_isExporting) return;
            if (_isScanning)
            {
                ShowToast("Дождитесь окончания сканирования, затем сохраните документ.", ToastKind.Info);
                _closeAfterSave = false;
                _updateAfterSave = false;
                return;
            }
            if (_previewBitmapStored != null) ClearPreview();
            if (_pages.Count == 0)
            {
                ShowToast("Документ пуст. Сначала отсканируйте хотя бы одну страницу.", ToastKind.Info);
                _closeAfterSave = false;
                _updateAfterSave = false;
                return;
            }
            if (_selectedIndex < 0 || _selectedIndex >= _pages.Count) _selectedIndex = 0;
            SaveDialog dlg = new SaveDialog(this, _pages, _selectedIndex, _settings);
            bool? ok = dlg.ShowDialog();
            if (ok != true || dlg.Plan == null)
            {
                _closeAfterSave = false;
                _updateAfterSave = false;
                return;
            }
            ExportPlan plan = dlg.Plan;
            _settings.ExportFormat = plan.Format.ToString();
            _settings.LastFolder = plan.Folder;
            SettingsStore.Save(_settings);
            await ExecuteExportAsync(plan);
        }

        private void EnsureExportOverlayBuilt()
        {
            EnsureExportOverlay();
        }

        private void CancelExport()
        {
            if (!_isExporting || _exportCts == null) return;
            try { _exportCts.Cancel(); } catch { }
            _exportCancelButton.IsEnabled = false;
            _exportStage.Text = "Останавливаем сохранение…";
        }

        private async Task ExecuteExportAsync(ExportPlan plan)
        {
            if (_isExporting) return;
            EnsureExportOverlay();
            _isExporting = true;
            _exportCts = new CancellationTokenSource();
            CancellationToken token = _exportCts.Token;
            UpdateToolbarState();
            _exportOverlay.Visibility = Visibility.Visible;
            _exportStage.Text = "Подготовка файлов…";
            _exportFileInfo.Text = Path.Combine(plan.Folder, plan.BaseName + plan.Extension);
            _exportPercent.Text = "0%";
            _exportProgressFill.Width = 0;
            _exportCancelButton.IsEnabled = true;
            _exportCancelButton.Content = "Отменить сохранение";
            string[] initialPaths = ExportService.GetOutputPaths(plan, _pages.Count);
            if (initialPaths.Length > 1) _exportFileInfo.Text = plan.Folder + "  ·  " + initialPaths.Length + " файла(ов)";

            List<PageItem> snapshot = new List<PageItem>(_pages);
            int selected = plan.SelectedIndex;
            bool succeeded = false;
            bool whole = false;
            ExportResult result = null;
            try
            {
                result = await Task.Run<ExportResult>(delegate
                {
                    return ExportService.Export(plan, snapshot, selected, delegate(int done, int total, string message)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate { UpdateExportProgress(done, total, message); }));
                    }, token);
                });
                if (token.IsCancellationRequested) throw new OperationCanceledException(token);
                succeeded = true;
                whole = plan.Scope == ExportScope.AllPages || snapshot.Count == 1;
            }
            catch (OperationCanceledException)
            {
                ShowToast("Сохранение отменено. Временные файлы удалены.", ToastKind.Info);
            }
            catch (UnauthorizedAccessException ex)
            {
                Log.Error("Сохранение: нет доступа", ex);
                ShowToast("Не удалось сохранить: нет доступа к папке. Выберите другую папку или проверьте права.", ToastKind.Error);
            }
            catch (IOException ex)
            {
                Log.Error("Сохранение: ошибка ввода-вывода", ex);
                ShowToast("Не удалось сохранить: " + ex.Message, ToastKind.Error);
            }
            catch (Exception ex)
            {
                Log.Error("Сохранение документа", ex);
                ShowToast("Не удалось сохранить документ: " + ex.Message, ToastKind.Error);
            }
            finally
            {
                if (_exportCts != null) { try { _exportCts.Dispose(); } catch { } _exportCts = null; }
                _isExporting = false;
                if (_exportOverlay != null) _exportOverlay.Visibility = Visibility.Collapsed;
                UpdateToolbarState();
                UpdateZoomText();
            }

            if (succeeded && result != null)
            {
                if (whole)
                {
                    _documentDirty = false;
                    _isDemoDocument = false;
                }
                string text;
                if (result.Files.Count == 1) text = "Сохранено: " + Path.GetFileName(result.Files[0]);
                else text = "Сохранено файлов: " + result.Files.Count + " · " + plan.FormatTitle;
                ShowToast(text, ToastKind.Success, "Показать в проводнике", delegate { Ui.ShowInExplorer(result.FirstFile); });
                if (_settings.OpenFolderAfterSave) Ui.ShowInExplorer(result.FirstFile);
                if (_closeAfterSave)
                {
                    _closeAfterSave = false;
                    if (whole)
                    {
                        _allowClose = true;
                        Close();
                    }
                }
                if (_updateAfterSave)
                {
                    _updateAfterSave = false;
                    if (whole)
                    {
                        ProceedApplyPendingUpdate();
                    }
                    else
                    {
                        ShowToast("Чтобы установить обновление, сохраните весь документ целиком.", ToastKind.Info);
                    }
                }
            }
            else
            {
                _closeAfterSave = false;
                _updateAfterSave = false;
            }
        }

        private void UpdateExportProgress(int done, int total, string message)
        {
            if (!_isExporting) return;
            double fraction = total > 0 ? Math.Max(0.0, Math.Min(1.0, (double)done / total)) : 0.0;
            int pct = (int)Math.Round(fraction * 100);
            _exportPercent.Text = pct + "%";
            _exportProgressFill.Width = 398.0 * fraction;
            if (!string.IsNullOrEmpty(message)) _exportStage.Text = message;
        }
    }
}
