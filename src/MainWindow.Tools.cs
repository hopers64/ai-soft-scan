using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AISoftScan
{
    public sealed partial class MainWindow
    {
        private readonly List<PageItem[]> _undoStack = new List<PageItem[]>();
        private readonly List<PageItem[]> _redoStack = new List<PageItem[]>();
        private readonly List<RadioButton> _profileRadios = new List<RadioButton>();
        private bool _profileGuard;
        private Button _deviceSwitchButton;

        private void AddDeviceSelector(StackPanel parent)
        {
            _deviceSwitchButton = new Button();
            _deviceSwitchButton.Style = (Style)Application.Current.Resources["SecondaryButton"];
            _deviceSwitchButton.Content = "Выбрать сканер…";
            _deviceSwitchButton.Height = 32; _deviceSwitchButton.FontSize = 12; _deviceSwitchButton.Margin = new Thickness(0, 0, 0, 10);
            _deviceSwitchButton.Visibility = Visibility.Collapsed;
            _deviceSwitchButton.Click += delegate { ShowDeviceMenu(); };
            parent.Children.Add(_deviceSwitchButton);
        }

        private void ShowDeviceMenu()
        {
            if (_devices.Count == 0) return;
            ContextMenu cm = new ContextMenu();
            cm.Background = Ui.Res("Surface2"); cm.Foreground = Ui.Res("TextPrimary"); cm.BorderBrush = Ui.Res("Border");
            foreach (ScannerInfo dev in _devices)
            {
                ScannerInfo chosen = dev;
                string brand = DeviceCatalog.DetectBrand(chosen.DisplayName + " " + chosen.Manufacturer + " " + chosen.Description);
                MenuItem mi = new MenuItem();
                mi.Header = (brand == null ? "" : brand + " · ") + chosen.DisplayName;
                mi.Foreground = Ui.Res("TextPrimary"); mi.Background = Ui.Res("Surface2");
                mi.Click += delegate
                {
                    _activeDevice = chosen; _settings.LastDeviceId = chosen.Id; SettingsStore.Save(_settings);
                    if (_previewBitmapStored != null) ClearPreview();
                    UpdateDeviceUi();
                    SetStatus(StatusKind.Ready, "Сканер готов", chosen.DisplayName + " · WIA");
                    ShowToast("Выбран сканер: " + chosen.DisplayName, ToastKind.Info);
                };
                cm.Items.Add(mi);
            }
            cm.PlacementTarget = _deviceSwitchButton; cm.Placement = PlacementMode.Bottom; cm.IsOpen = true;
        }

        private void AddProfileSection(StackPanel parent)
        {
            AddSettingCaption(parent, "ПРОФИЛЬ", 0);
            UniformGrid grid = new UniformGrid();
            grid.Columns = 4;
            grid.Margin = new Thickness(0, 0, 0, 10);
            string[] titles = new string[] { "Документ", "Ч/б", "Фото", "Свой" };
            int[] dpis = new int[] { 300, 300, 600, 0 };
            ScanColorMode[] modes = new ScanColorMode[] { ScanColorMode.Color, ScanColorMode.BlackWhite, ScanColorMode.Color, ScanColorMode.Color };
            for (int i = 0; i < titles.Length; i++)
            {
                int index = i;
                RadioButton rb = MakeChip(titles[i], "Profile");
                rb.Margin = new Thickness(0, 0, i == titles.Length - 1 ? 0 : 5, 0);
                rb.Padding = new Thickness(0);
                rb.FontSize = 11.5;
                AutomationProperties.SetName(rb, "Профиль " + titles[i]);
                if (i == 0) rb.IsChecked = true;
                rb.Checked += delegate
                {
                    if (_profileGuard) return;
                    if (index == 3) return;
                    ApplyScanProfile(dpis[index], modes[index]);
                };
                _profileRadios.Add(rb);
                grid.Children.Add(rb);
            }
            parent.Children.Add(grid);
        }

        private void ApplyScanProfile(int dpi, ScanColorMode mode)
        {
            _profileGuard = true;
            try
            {
                _scan.Dpi = dpi; _scan.ColorMode = mode; _scan.PaperId = "A4"; _scan.Landscape = false;
                foreach (RadioButton rb in _dpiRadios) rb.IsChecked = (string)rb.Content == dpi.ToString(CultureInfo.InvariantCulture);
                for (int i = 0; i < _colorRadios.Count; i++)
                {
                    ScanColorMode m = i == 0 ? ScanColorMode.Color : (i == 1 ? ScanColorMode.Grayscale : ScanColorMode.BlackWhite);
                    _colorRadios[i].IsChecked = m == mode;
                }
                foreach (RadioButton rb in _paperRadios) rb.IsChecked = (string)rb.Content == "A4";
                for (int i = 0; i < _orientationRadios.Count; i++) _orientationRadios[i].IsChecked = i == 0;
                if (_previewBitmapStored != null) ClearPreview();
                UpdateScanSummary();
            }
            finally { _profileGuard = false; }
        }

        private void MarkCustomProfile()
        {
            if (_profileGuard || _profileRadios.Count < 4) return;
            _profileRadios[3].IsChecked = true;
        }

        private void AddDocumentToolsSection(StackPanel parent)
        {
            AddSettingCaption(parent, "ДОКУМЕНТ", 2);
            UniformGrid grid = new UniformGrid();
            grid.Columns = 2;
            grid.Margin = new Thickness(0, 0, 0, 4);
            Action<string, Action> add = delegate(string text, Action handler)
            {
                Button b = new Button();
                b.Style = (Style)Application.Current.Resources["SecondaryButton"];
                b.Content = text; b.Height = 31; b.FontSize = 11.5; b.Margin = new Thickness(0, 0, 4, 5); b.Padding = new Thickness(4, 0, 4, 0);
                b.Click += delegate { handler(); };
                grid.Children.Add(b);
            };
            add("Автоулучшение", delegate { EnhanceSelected(); });
            add("Выровнять и обрезать", delegate { DeskewSelected(); });
            add("Ярче", delegate { AdjustSelected(12, 0); });
            add("Темнее", delegate { AdjustSelected(-12, 0); });
            add("Контраст +", delegate { AdjustSelected(0, 12); });
            add("Контраст −", delegate { AdjustSelected(0, -12); });
            parent.Children.Add(grid);
            Button blanks = new Button();
            blanks.Style = (Style)Application.Current.Resources["SecondaryButton"];
            blanks.Content = "Удалить пустые страницы"; blanks.Height = 31; blanks.FontSize = 11.5; blanks.Margin = new Thickness(0, 0, 4, 11);
            blanks.Click += delegate { RemoveBlankPages(); };
            parent.Children.Add(blanks);
        }

        private void PushUndoSnapshot()
        {
            _undoStack.Add(_pages.ToArray());
            if (_undoStack.Count > 25) _undoStack.RemoveAt(0);
            _redoStack.Clear();
        }

        private void RestoreUndoSnapshot(PageItem[] snapshot)
        {
            if (snapshot == null) return;
            _pages.Clear();
            _pages.AddRange(snapshot);
            _selectedIndex = _pages.Count == 0 ? -1 : Math.Max(0, Math.Min(_selectedIndex, _pages.Count - 1));
            _documentDirty = _pages.Count > 0;
            _lastDeletedPage = null;
            RefreshViewerForSelection();
        }

        internal bool UndoLastAction()
        {
            if (_undoStack.Count == 0 || _isScanning || _isExporting || _previewBitmapStored != null) return false;
            _redoStack.Add(_pages.ToArray());
            PageItem[] snap = _undoStack[_undoStack.Count - 1]; _undoStack.RemoveAt(_undoStack.Count - 1);
            RestoreUndoSnapshot(snap);
            ShowToast("Действие отменено.", ToastKind.Info);
            return true;
        }

        internal bool RedoLastAction()
        {
            if (_redoStack.Count == 0 || _isScanning || _isExporting || _previewBitmapStored != null) return false;
            _undoStack.Add(_pages.ToArray());
            PageItem[] snap = _redoStack[_redoStack.Count - 1]; _redoStack.RemoveAt(_redoStack.Count - 1);
            RestoreUndoSnapshot(snap);
            ShowToast("Действие повторено.", ToastKind.Info);
            return true;
        }

        internal void DuplicateSelectedPage()
        {
            if (_previewBitmapStored != null || _selectedIndex < 0 || _selectedIndex >= _pages.Count || _isScanning || _isExporting) return;
            PushUndoSnapshot();
            PageItem src = _pages[_selectedIndex];
            PageItem copy = new PageItem { Image = src.Image, Dpi = src.Dpi, ColorMode = src.ColorMode, SourceLabel = src.SourceLabel, PaperName = src.PaperName, Rotation = src.Rotation, CreatedAt = DateTime.Now };
            _pages.Insert(_selectedIndex + 1, copy);
            _selectedIndex++;
            MarkDocumentChanged();
            RefreshViewerForSelection();
            ShowToast("Страница дублирована.", ToastKind.Info);
        }

        internal void InsertBlankPage()
        {
            if (_isScanning || _isExporting || _previewBitmapStored != null) return;
            PushUndoSnapshot();
            int w = 2480, h = 3508; double dx = 300, dy = 300; string paper = "A4";
            if (_pages.Count > 0)
            {
                PageItem s = _pages[Math.Max(0, Math.Min(_selectedIndex, _pages.Count - 1))];
                BitmapSource upright = Imaging.RenderPage(s);
                w = upright.PixelWidth; h = upright.PixelHeight; dx = upright.DpiX; dy = upright.DpiY; paper = s.PaperName;
            }
            PageItem blank = new PageItem { Image = DocumentTools.CreateBlank(w, h, dx, dy), Dpi = (int)Math.Round(dx), PaperName = paper, CreatedAt = DateTime.Now };
            int at = _pages.Count == 0 ? 0 : Math.Min(_pages.Count, _selectedIndex + 1);
            _pages.Insert(at, blank); _selectedIndex = at;
            MarkDocumentChanged();
            RefreshViewerForSelection();
            ShowToast("Вставлена пустая страница.", ToastKind.Info);
        }

        internal void MovePageTo(int from, int target)
        {
            if (_previewBitmapStored != null || _isScanning || _isExporting || from < 0 || from >= _pages.Count) return;
            if (target < 0) target = 0; if (target >= _pages.Count) target = _pages.Count - 1;
            if (from == target) return;
            PushUndoSnapshot();
            PageItem item = _pages[from];
            _pages.RemoveAt(from);
            int insert = Math.Max(0, Math.Min(target, _pages.Count));
            _pages.Insert(insert, item);
            _selectedIndex = insert;
            MarkDocumentChanged();
            RefreshViewerForSelection();
            ShowToast("Страница " + (from + 1) + " перемещена на позицию " + (insert + 1) + ".", ToastKind.Info);
        }

        private void ReplaceSelectedImage(BitmapSource image, string toast)
        {
            PageItem p = _pages[_selectedIndex];
            PushUndoSnapshot();
            p.Image = image; p.Rotation = 0;
            MarkDocumentChanged();
            RefreshViewerForSelection();
            if (!string.IsNullOrEmpty(toast)) ShowToast(toast, ToastKind.Info);
        }

        internal void EnhanceSelected()
        {
            if (_previewBitmapStored != null || _selectedIndex < 0 || _selectedIndex >= _pages.Count || _isScanning || _isExporting) return;
            ReplaceSelectedImage(DocumentTools.AutoEnhance(Imaging.RenderPage(_pages[_selectedIndex])), "Документ улучшен: контраст и фон выровнены.");
        }

        internal void AdjustSelected(int brightness, int contrast)
        {
            if (_previewBitmapStored != null || _selectedIndex < 0 || _selectedIndex >= _pages.Count || _isScanning || _isExporting) return;
            ReplaceSelectedImage(DocumentTools.Adjust(Imaging.RenderPage(_pages[_selectedIndex]), brightness, contrast), "Изображение скорректировано.");
        }

        internal void DeskewSelected()
        {
            if (_previewBitmapStored != null || _selectedIndex < 0 || _selectedIndex >= _pages.Count || _isScanning || _isExporting) return;
            double angle;
            BitmapSource result = DocumentTools.AutoCropDeskew(Imaging.RenderPage(_pages[_selectedIndex]), out angle);
            ReplaceSelectedImage(result, Math.Abs(angle) > 0.01 ? "Страница выровнена (" + angle.ToString("0.0", CultureInfo.InvariantCulture) + "°) и обрезана." : "Белые поля обрезаны.");
        }

        internal void RemoveBlankPages()
        {
            if (_previewBitmapStored != null || _pages.Count == 0 || _isScanning || _isExporting) return;
            List<PageItem> blanks = new List<PageItem>();
            foreach (PageItem p in _pages) { double ink; if (DocumentTools.IsBlank(Imaging.RenderPage(p), out ink)) blanks.Add(p); }
            if (blanks.Count == 0) { ShowToast("Пустых страниц не найдено.", ToastKind.Info); return; }
            if (blanks.Count == _pages.Count) { ShowToast("Все страницы выглядят пустыми — оставляю документ без изменений.", ToastKind.Info); return; }
            PushUndoSnapshot();
            foreach (PageItem p in blanks) _pages.Remove(p);
            _selectedIndex = Math.Max(0, Math.Min(_selectedIndex, _pages.Count - 1));
            MarkDocumentChanged();
            RefreshViewerForSelection();
            ShowToast("Удалено пустых страниц: " + blanks.Count + ".", ToastKind.Info, "Отменить", delegate { UndoLastAction(); });
        }

        internal void PrintCurrentDocument()
        {
            if (_pages.Count == 0 || _isScanning || _isExporting || _previewBitmapStored != null) return;
            try
            {
                string chosen = PrintService.Print(_pages.ToArray(), _settings.PreferredPrinter);
                if (chosen != null)
                {
                    if (!string.Equals(_settings.PreferredPrinter, chosen, StringComparison.OrdinalIgnoreCase)) { _settings.PreferredPrinter = chosen; SettingsStore.Save(_settings); }
                    ShowToast("Документ отправлен на печать: " + _pages.Count + " стр." + (string.IsNullOrWhiteSpace(chosen) ? string.Empty : " · " + chosen), ToastKind.Success);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Печать документа", ex);
                ShowToast("Не удалось напечатать документ: " + ex.Message, ToastKind.Error);
            }
        }

        internal void OpenUserWiki()
        {
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
                psi.FileName = "https://github.com/hopers64/ai-soft-scan/tree/main/docs/wiki";
                psi.UseShellExecute = true;
                System.Diagnostics.Process.Start(psi);
            }
            catch (Exception ex) { ShowToast("Не удалось открыть wiki: " + ex.Message, ToastKind.Error); }
        }
    }
}
