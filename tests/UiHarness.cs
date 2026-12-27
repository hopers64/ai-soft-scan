using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AISoftScan;
using AISoftScan.Updates;

namespace AISoftScan.Tests
{
    /// <summary>
    /// Внутренний стенд визуальной и функциональной проверки: создаёт настоящее окно MainWindow
    /// в этом процессе, отображает его в памяти и выполняет сценарии через те же методы, что и кнопки.
    /// Не заменяет проверку с реальным МФУ.
    /// </summary>
    public static class UiHarness
    {
        private static int _passed = 0, _failed = 0;
        private static readonly List<string> Failures = new List<string>();
        private static string _outDir;
        private static string _envDir;
        private static Application _app;

        private static void Check(bool condition, string name, string detail = null)
        {
            if (condition) { _passed++; Console.WriteLine("  PASS  " + name); }
            else { _failed++; Failures.Add(name + (detail != null ? ": " + detail : "")); Console.WriteLine("  FAIL  " + name + (detail != null ? " -> " + detail : "")); }
        }

        private static BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static T F<T>(object o, string name) { return (T)o.GetType().GetField(name, Flags).GetValue(o); }
        private static void SetF(object o, string name, object v) { o.GetType().GetField(name, Flags).SetValue(o, v); }
        private static object Call(object o, string name, params object[] a)
        {
            MethodInfo m = o.GetType().GetMethod(name, Flags);
            if (m == null) throw new MissingMethodException(o.GetType().Name, name);
            try { return m.Invoke(o, a); }
            catch (TargetInvocationException ex) { throw ex.InnerException; }
        }

        private static void Pump(int ms = 100)
        {
            DispatcherFrame frame = new DispatcherFrame();
            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
            timer.Interval = TimeSpan.FromMilliseconds(ms);
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void AwaitTask(Task t, int timeoutMs, string title)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (!t.IsCompleted && sw.ElapsedMilliseconds < timeoutMs) Pump(25);
            if (!t.IsCompleted) throw new TimeoutException(title + " не завершилась за " + timeoutMs + " мс");
            t.GetAwaiter().GetResult();
        }

        private static void AwaitOnUi(Func<Task> starter, int timeoutMs, string title)
        {
            Task started = null;
            Exception error = null;
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(delegate
            {
                try { started = starter(); }
                catch (Exception ex) { error = ex; }
            }));
            Pump(20);
            if (error != null) throw error;
            if (started == null) throw new TimeoutException(title + ": задача не запущена");
            AwaitTask(started, timeoutMs, title);
        }

        private static void WaitFor(Func<bool> condition, int timeoutMs, string title)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (!condition() && sw.ElapsedMilliseconds < timeoutMs) Pump(30);
            if (!condition()) throw new TimeoutException(title + " не дождались за " + timeoutMs + " мс");
        }

        private static void SaveVisual(FrameworkElement element, string fileName)
        {
            element.UpdateLayout();
            Pump(80);
            int w = Math.Max(1, (int)Math.Ceiling(element.ActualWidth));
            int h = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(element);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            string path = Path.Combine(_outDir, fileName);
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write)) enc.Save(fs);
            Console.WriteLine("  shot  " + fileName + " (" + w + "x" + h + ")");
        }

        private static void SaveWindow(MainWindow w, string fileName)
        {
            SaveVisual((FrameworkElement)w.Content, fileName);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            string bin = AppDomain.CurrentDomain.BaseDirectory;
            string project = Path.GetFullPath(Path.Combine(bin, "..", ".."));
            _outDir = Path.Combine(project, "artifacts");
            _envDir = Path.Combine(bin, "ui-env");
            Directory.CreateDirectory(_outDir);
            if (Directory.Exists(_envDir)) Directory.Delete(_envDir, true);
            Directory.CreateDirectory(_envDir);
            Environment.SetEnvironmentVariable("AISOFT_SCAN_TEST_ROOT", _envDir);
            Environment.SetEnvironmentVariable("AISOFT_NO_LIVE_THEME", "1");
            Environment.SetEnvironmentVariable("AISOFT_SCAN_UPDATE_FEED", null);
            string demo = Path.Combine(project, "demo");
            string exportDir = Path.Combine(bin, "out", "ui-exports");
            Directory.CreateDirectory(exportDir);

            try
            {
                _app = new Application();
                System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                _app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                ThemeLoader.Load();
                MainWindow w = new MainWindow();
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = -20000;
                w.Top = -10000;
                w.ShowInTaskbar = false;
                w.Show();
                Pump(150);
                WaitFor(delegate { return !F<bool>(w, "_deviceProbeBusy"); }, 20000, "Первичный поиск сканера");
                Pump(250);

                Console.WriteLine("Среда стенда: WIA=" + (F<string>(w, "_wiaProbeError") ?? "доступен") + "; сканеров=" + F<List<ScannerInfo>>(w, "_devices").Count);
                SaveWindow(w, "01-empty-scanner.png");
                Check(F<Grid>(w, "_emptyState").Visibility == Visibility.Visible, "Пустой экран сканера отображается при запуске");
                Check(F<RadioButton>(w, "_navScanner").IsChecked == true, "Активен раздел «Сканер»");
                Check(!F<Button>(w, "_scanButton").IsEnabled == false, "Кнопка «Сканировать» доступна для нажатия");

                // Загружаем демонстрационный документ через штатный метод.
                MainWindow wRef = w;
                AwaitOnUi(delegate { return (Task)Call(wRef, "LoadDemoFolderAsync", demo); }, 30000, "Загрузка демо-документа");
                Pump(400);
                StageDemoDevice(w);
                Pump(120);
                List<PageItem> pages = F<List<PageItem>>(w, "_pages");
                Check(pages.Count == 3, "Демо-документ: загружено 3 страницы", "получено " + pages.Count);
                Check(F<int>(w, "_selectedIndex") == 0, "Выбрана первая страница");
                Check(F<StackPanel>(w, "_filmStrip").Children.Count == 4, "Лента страниц: 3 миниатюры и плитка «Ещё»");
                SaveWindow(w, "02-document.png");

                // Проверка масштаба.
                DocumentViewport vp = F<DocumentViewport>(w, "_viewport");
                double initialZoom = vp.Zoom;
                vp.ZoomIn(); Pump(60);
                Check(vp.Zoom > initialZoom, "Масштаб увеличивается кнопкой/методом ZoomIn");
                vp.ZoomToFit(); Pump(60);
                Check(vp.Zoom <= initialZoom + 0.0001, "Масштаб «По размеру» возвращает вписывание");
                Check(F<Border>(w, "_zoomPanel").Visibility == Visibility.Visible, "Панель масштаба видима для страницы");

                // Поворот и порядок страниц.
                Call(w, "RotateSelected", true); Pump(120);
                Check(pages[0].Rotation == 90, "Поворот выделенной страницы по часовой стрелке");
                Check(pages[0].RotatedWidth == 3508 && pages[0].RotatedHeight == 2480, "Размеры после поворота 90°");
                Check(F<bool>(w, "_documentDirty") && !F<bool>(w, "_isDemoDocument"), "Правка помечает демо-документ как изменённый");
                Call(w, "RotateSelected", false); Pump(120);
                Check(pages[0].Rotation == 0, "Поворот против часовой стрелки возвращает ориентацию");
                Guid firstId = pages[0].Id;
                Call(w, "MoveSelected", 1); Pump(120);
                Check(pages[1].Id == firstId && F<int>(w, "_selectedIndex") == 1, "Перемещение страницы вправо");
                Call(w, "MoveSelected", -1); Pump(120);
                Check(pages[0].Id == firstId && F<int>(w, "_selectedIndex") == 0, "Перемещение страницы влево");

                // Удаление и возврат.
                Call(w, "DeleteSelectedPage"); Pump(120);
                Check(pages.Count == 2, "Удаление выбранной страницы");
                Call(w, "RestoreDeletedPage");
                Pump(150);
                Check(pages.Count == 3 && pages[0].Id == firstId, "Возврат удалённой страницы на прежнее место");
                Call(w, "HideToast");

                // Предпросмотр и кадрирование.
                Call(w, "SelectPage", 0); Pump(100);
                SetF(w, "_previewBitmapStored", pages[0].Image);
                SetF(w, "_previewDpi", 300);
                SetF(w, "_resumeIndex", 0);
                SetF(w, "_selectedIndex", -1);
                Call(w, "RefreshViewerForSelection");
                Pump(250);
                CropOverlay overlay = F<DocumentViewport>(w, "_viewport").Overlay;
                Rect cropRect = new Rect(0.085, 0.105, 0.80, 0.76);
                overlay.GetType().GetField("_crop", Flags).SetValue(overlay, cropRect);
                overlay.GetType().GetMethod("Redraw", Flags).Invoke(overlay, null);
                Call(w, "UpdatePreviewCropInfo"); Pump(150);
                Check(F<Border>(w, "_previewBadge").Visibility == Visibility.Visible, "Плашка предпросмотра видима");
                Check(F<Border>(w, "_previewTip").Visibility == Visibility.Visible, "Подсказка кадрирования видима");
                Check(F<TextBlock>(w, "_previewStateText").Text.Contains("мм"), "Подпись области показывает размеры в мм: " + F<TextBlock>(w, "_previewStateText").Text);
                ScanSettings snapshot = F<ScanSettings>(w, "_scan").Clone();
                ScanArea croppedArea = ScanArea.FromNormalizedCrop(overlay.Crop, snapshot, snapshot.Dpi);
                Check(croppedArea.X > 0 && croppedArea.Y > 0 && croppedArea.Width < 2480 && croppedArea.Height < 3508, "Кадрирование уменьшает область WIA");
                SaveWindow(w, "03-preview-crop.png");
                Call(w, "ClearPreview"); Pump(250);
                Check(pages.Count == 3 && F<int>(w, "_selectedIndex") == 0 && F<BitmapSource>(w, "_previewBitmapStored") == null, "Сброс предпросмотра возвращает выбранную страницу");
                Call(w, "HideToast");

                // Смена параметров через реальные RadioButton-переключатели.
                List<RadioButton> dpiRadios = F<List<RadioButton>>(w, "_dpiRadios");
                dpiRadios[3].IsChecked = true; Pump(60);
                Check(F<ScanSettings>(w, "_scan").Dpi == 600, "Переключатель 600 dpi применяется");
                Check(F<TextBlock>(w, "_estimateText").Text.Replace(" ", "").Replace("\u00A0", "").Contains("4961"), "Оценка размера для 600 dpi: " + F<TextBlock>(w, "_estimateText").Text);
                List<RadioButton> colorRadios = F<List<RadioButton>>(w, "_colorRadios");
                colorRadios[1].IsChecked = true; Pump(60);
                Check(F<ScanSettings>(w, "_scan").ColorMode == ScanColorMode.Grayscale, "Переключатель «Оттенки серого» применяется");
                List<RadioButton> paperRadios = F<List<RadioButton>>(w, "_paperRadios");
                paperRadios[2].IsChecked = true; Pump(60);
                Check(F<ScanSettings>(w, "_scan").PaperId == "A6", "Переключатель формата A6 применяется");
                List<RadioButton> orientRadios = F<List<RadioButton>>(w, "_orientationRadios");
                orientRadios[1].IsChecked = true; Pump(60);
                Check(F<ScanSettings>(w, "_scan").Landscape, "Переключатель альбомной ориентации применяется");
                Check(F<TextBlock>(w, "_estimateText").Text.Contains("3508") || F<TextBlock>(w, "_estimateText").Text.Contains("3"), "Оценка альбомного формата обновляется: " + F<TextBlock>(w, "_estimateText").Text);
                // Возвращаем настройки по умолчанию для снимков.
                dpiRadios[1].IsChecked = true; colorRadios[0].IsChecked = true; paperRadios[0].IsChecked = true; orientRadios[0].IsChecked = true; Pump(100);

                // Экспорт через штатный асинхронный метод с наложением прогресса.
                List<string> exported = new List<string>();
                ExportFormat[] formats = new ExportFormat[] { ExportFormat.Pdf, ExportFormat.Jpg, ExportFormat.Png };
                foreach (ExportFormat fmt in formats)
                {
                    ExportPlan plan = new ExportPlan { Format = fmt, Scope = ExportScope.AllPages, Folder = exportDir, BaseName = "Стенд_" + fmt, SelectedIndex = 0 };
                    ExportPlan planRef = plan;
                    AwaitOnUi(delegate { return (Task)Call(wRef, "ExecuteExportAsync", planRef); }, 90000, "Экспорт " + fmt);
                    Pump(250);
                    string[] files = ExportService.GetOutputPaths(plan, 3);
                    bool all = true;
                    foreach (string f in files) { if (!File.Exists(f) || new FileInfo(f).Length < 1000) all = false; exported.Add(f); }
                    Check(all, "Экспорт из UI-потока: " + fmt + " (" + files.Length + " файл.)");
                    Check(!F<bool>(w, "_isExporting") && F<Border>(w, "_exportOverlay").Visibility != Visibility.Visible, "Оверлей экспорта скрыт после " + fmt);
                    Check(!F<bool>(w, "_documentDirty") && !F<bool>(w, "_isDemoDocument"), "После сохранения всего документа флаг несохранённых правок снят (" + fmt + ")");
                }
                SaveWindow(w, "04-saved-toast.png");
                Call(w, "HideToast"); Pump(80);

                // Диалог сохранения: внешний вид и логика валидации.
                SaveDialog dlg = new SaveDialog(w, pages, 0, F<AppSettings>(w, "_settings"));
                dlg.WindowStartupLocation = WindowStartupLocation.Manual;
                dlg.Left = -20000; dlg.Top = -10000; dlg.ShowInTaskbar = false;
                dlg.Show(); Pump(300);
                SaveVisual((FrameworkElement)dlg.Content, "05-save-dialog.png");
                TextBlock sum = F<TextBlock>(dlg, "_summaryText");
                Check(sum.Text.Contains("PDF") && sum.Text.Contains("3"), "Диалог сохранения: итог по умолчанию для PDF: " + sum.Text);
                Dictionary<ExportFormat, RadioButton> fmtButtons = F<Dictionary<ExportFormat, RadioButton>>(dlg, "_formatButtons");
                fmtButtons[ExportFormat.Png].IsChecked = true; Pump(80);
                Check(F<TextBlock>(dlg, "_summaryText").Text.Contains("_01.png") && F<TextBlock>(dlg, "_extLabel").Text == ".png", "Диалог: PNG для всех страниц показывает серию файлов");
                F<RadioButton>(dlg, "_scopeCurrent").IsChecked = true; Pump(80);
                Check(!F<TextBlock>(dlg, "_summaryText").Text.Contains("_01.png") && F<TextBlock>(dlg, "_summaryText").Text.Contains("один файл"), "Диалог: текущая страница → один PNG");
                F<TextBox>(dlg, "_nameBox").Text = "плохое/имя"; Pump(60);
                Call(dlg, "TryAccept"); Pump(60);
                Check(F<TextBlock>(dlg, "_errorText").Visibility == Visibility.Visible && dlg.Plan == null, "Диалог: недопустимое имя блокирует сохранение с сообщением");
                F<TextBox>(dlg, "_nameBox").Text = "Проверка_Диалога"; F<TextBox>(dlg, "_folderBox").Text = exportDir;
                fmtButtons[ExportFormat.Jpg].IsChecked = true; Pump(60);
                object planObj = Call(dlg, "MakePlan", ExportFormat.Jpg, ExportScope.CurrentPage, exportDir, "Проверка_Диалога");
                ExportPlan dp = (ExportPlan)planObj;
                Check(dp.Format == ExportFormat.Jpg && dp.Scope == ExportScope.CurrentPage && dp.BaseName == "Проверка_Диалога", "Диалог: итоговый план сохраняет формат, область и имя");
                dlg.Close(); Pump(120);

                // Проверка оборудования.
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(delegate { Call(wRef, "NavigateTo", "diagnostics"); }));
                Pump(250);
                WaitFor(delegate { return !F<bool>(w, "_diagnosticsRunning") && F<DiagnosticsPanel>(w, "_diagnosticsPanel").Report != null; }, 45000, "Диагностика");
                Pump(300);
                DiagnosticReport report = F<DiagnosticsPanel>(w, "_diagnosticsPanel").Report;
                Check(report != null && report.Checks.Count == 3, "Диагностика: три группы проверок");
                Check(F<Grid>(w, "_scannerView").Visibility == Visibility.Collapsed, "При переходе в диагностику сканер скрыт");
                Console.WriteLine("  diag: " + report.SummaryTitle + " | WIA=" + (report.WiaError ?? "ok") + " | принтеров=" + report.Printers.Count + " | PnP=" + report.TargetPnpDevices.Count);
                foreach (DiagnosticCheck c in report.Checks) Console.WriteLine("        [" + c.State + "] " + c.Title + " — " + c.Detail);
                SaveWindow(w, "06-diagnostics-real.png");

                // Синтетический полностью исправный отчёт — проверка зелёного состояния и кнопок.
                DiagnosticReport good = BuildGoodReport();
                F<DiagnosticsPanel>(w, "_diagnosticsPanel").Render(good); Pump(150);
                SetStatusViaReflection(w, "Ready", "Сканер готов", "Kyocera MA2001w · WIA");
                SaveWindow(w, "07-diagnostics-ready.png");

                // О программе.
                Call(w, "ShowAbout"); Pump(300);
                Border about = F<Border>(w, "_aboutOverlay");
                Check(about.Visibility == Visibility.Visible && F<bool>(w, "_aboutOpen"), "Окно «О программе» открывается");
                string aboutText = CollectText(about);
                Check(aboutText.Contains("Разработано и проверено") && aboutText.Contains("Колычев А.А.") && aboutText.Contains("KASOFT-Ai"), "О программе содержит обязательную подпись");
                SaveWindow(w, "08-about.png");
                Call(w, "HideAbout"); Pump(100);
                Check(about.Visibility == Visibility.Collapsed && !F<bool>(w, "_aboutOpen"), "Окно «О программе» закрывается");

                // Минимальный размер окна.
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(delegate
                {
                    Call(wRef, "NavigateTo", "scanner");
                    Keyboard.ClearFocus();
                    StageDemoDevice(wRef);
                    Call(wRef, "HideToast");
                }));
                Pump(250);
                w.Width = 1110; w.Height = 700; Pump(500);
                SaveWindow(w, "09-min-window.png");
                w.Width = 1440; w.Height = 900; Pump(400);

                // Экран прогресса сканирования (визуальная проверка оверлея без аппаратного сканирования).
                Call(w, "SelectPage", 1); Pump(150);
                F<Grid>(w, "_progressOverlay").Visibility = Visibility.Visible;
                F<Grid>(w, "_emptyState").Visibility = Visibility.Collapsed;
                F<TextBlock>(w, "_progressTitle").Text = "Сканирование документа";
                F<TextBlock>(w, "_progressStage").Text = "Сканирование";
                F<TextBlock>(w, "_progressSub").Text = "Не отключайте кабель USB и не выключайте МФУ.";
                SetStatusViaReflection(w, "Busy", "Сканирование…", "");
                SetF(w, "_isScanning", true);
                Call(w, "UpdateToolbarState");
                SaveWindow(w, "10-scanning-progress.png");
                F<Grid>(w, "_progressOverlay").Visibility = Visibility.Collapsed;
                SetF(w, "_isScanning", false);
                Call(w, "RefreshViewerForSelection"); Pump(150);
                SetStatusViaReflection(w, "Ready", "Сканер готов", "Kyocera MA2001w · WIA");

                // Прогресс сохранения.
                Call(w, "EnsureExportOverlay"); Pump(50);
                F<Border>(w, "_exportOverlay").Visibility = Visibility.Visible;
                F<TextBlock>(w, "_exportStage").Text = "Страница 2 из 3 · кодирование PDF";
                F<TextBlock>(w, "_exportFileInfo").Text = Path.Combine(exportDir, "Документ.pdf");
                F<TextBlock>(w, "_exportPercent").Text = "67%";
                F<Border>(w, "_exportProgressFill").Width = 398 * 0.67;
                SetF(w, "_isExporting", true);
                Call(w, "UpdateToolbarState");
                Pump(120);
                Border exp = F<Border>(w, "_exportOverlay");
                SaveVisual((FrameworkElement)w.Content, "11-export-progress.png");
                exp.Visibility = Visibility.Collapsed;
                SetF(w, "_isExporting", false);
                Call(w, "UpdateToolbarState"); Pump(100);

                // Система обновлений: подписанный демо-канал, плашка, прогресс, диалог, загрузка.
                Console.WriteLine("\n[UI updates]");
                Call(w, "HideToast");
                AppSettings upSettings = F<AppSettings>(w, "_settings");
                upSettings.AutoCheckUpdates = false;
                upSettings.UpdateFeedUrl = Path.Combine(project, "obj", "ui-test-feed", "stable");
                upSettings.SkippedUpdateVersion = string.Empty;
                AwaitOnUi(delegate { return (Task)Call(wRef, "CheckForUpdatesAsync", false); }, 15000, "Проверка обновлений");
                Pump(250);
                Check(F<Border>(w, "_updateBanner").Visibility == Visibility.Visible, "Плашка обновления появляется после проверки канала");
                Check(F<TextBlock>(w, "_updateTitle").Text.Contains("2.5.1"), "Плашка сообщает о версии 2.5.1: " + F<TextBlock>(w, "_updateTitle").Text);
                Check(F<Button>(w, "_updatePrimaryButton").IsEnabled && F<Button>(w, "_updatePrimaryButton").Visibility == Visibility.Visible, "Кнопка «Обновить» доступна");
                SaveWindow(w, "12-update-banner.png");

                // Промежуточное состояние загрузки для визуальной проверки (реальная загрузка проверяется ниже).
                SetF(w, "_updateDownloading", true);
                F<TextBlock>(w, "_updateTitle").Text = "Загружаем обновление 2.5.1";
                F<TextBlock>(w, "_updateSubtitle").Text = "Загрузка… 42% · 230 КБ из 547 КБ";
                F<Border>(w, "_updateProgressTrack").Visibility = Visibility.Visible;
                F<Border>(w, "_updateProgressTrack").UpdateLayout();
                F<Border>(w, "_updateProgressFill").Width = Math.Max(100, F<Border>(w, "_updateProgressTrack").ActualWidth * 0.42);
                F<Button>(w, "_updatePrimaryButton").IsEnabled = false;
                F<Button>(w, "_updatePrimaryButton").Content = Ui.ButtonContent(Ico.DownloadIcon, "Загрузка…", 16, 7);
                F<Button>(w, "_updateLaterButton").Content = "Отменить загрузку";
                F<Button>(w, "_updateDetailsButton").Visibility = Visibility.Collapsed;
                Pump(100);
                SaveWindow(w, "13-update-downloading.png");
                SetF(w, "_updateDownloading", false);
                Call(w, "ResetBannerToAvailable");
                Pump(100);

                UpdateDialog ud = new UpdateDialog(w, upSettings, w);
                ud.WindowStartupLocation = WindowStartupLocation.Manual;
                ud.Left = -20000; ud.Top = -10000; ud.ShowInTaskbar = false;
                ud.Show(); Pump(300);
                SaveVisual((FrameworkElement)ud.Content, "14-update-dialog.png");
                Check(F<TextBlock>(ud, "_statusTitle").Text.Contains("2.5.1"), "Окно обновлений показывает доступную версию: " + F<TextBlock>(ud, "_statusTitle").Text);
                Check(F<TextBox>(ud, "_feedBox").Text.EndsWith("ui-test-feed\\stable", StringComparison.OrdinalIgnoreCase), "Окно обновлений отображает адрес канала");
                Button dialogUpdate = F<Button>(ud, "_updateButton");
                Check(dialogUpdate.Visibility == Visibility.Visible && CollectText(dialogUpdate).Contains("Обновить до 2.5.1"), "В окне обновлений есть кнопка «Обновить до версии»");
                Task dialogDownload = (Task)Call(ud, "UpdateClickedAsync");
                AwaitTask(dialogDownload, 30000, "Загрузка обновления прямо из окна обновлений");
                Pump(300);
                Check(F<bool>(w, "_updateReadyToInstall") && File.Exists(F<string>(w, "_downloadedInstallerPath")), "Обновление, загруженное из окна, готово к установке в основном окне");
                Check(CollectText(dialogUpdate).Contains("Перезапустить и установить"), "После загрузки кнопка в окне предлагает «Перезапустить и установить»");
                SaveVisual((FrameworkElement)ud.Content, "14a-update-dialog-downloaded.png");
                ud.Close(); Pump(120);

                // Реальная загрузка из локального подписанного канала.
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(delegate { Call(wRef, "StartUpdateDownloadAsync"); }));
                Pump(60);
                WaitFor(delegate { return !F<bool>(w, "_updateDownloading") && F<bool>(w, "_updateReadyToInstall"); }, 30000, "Загрузка обновления из UI");
                Pump(250);
                UpdateManifest pending = F<UpdateManifest>(w, "_pendingUpdate");
                string downloaded = F<string>(w, "_downloadedInstallerPath");
                Check(pending != null && pending.Version == "2.5.1" && !string.IsNullOrEmpty(downloaded) && File.Exists(downloaded), "Обновление 2.5.1 загружено в локальный кэш");
                Check(downloaded != null && File.Exists(downloaded) && UpdateHash.EqualsHex(UpdateHash.Sha256File(downloaded), pending.Installer.Sha256), "SHA-256 загруженного установщика совпадает с подписанным манифестом");
                Check(F<TextBlock>(w, "_updateTitle").Text.Contains("готово к установке"), "Плашка перешла в состояние «готово к установке»");
                Check(F<Button>(w, "_updatePrimaryButton").Content is StackPanel && F<TextBlock>(w, "_updateSubtitle").Text.Contains("SHA-256"), "Плашка показывает подтверждение SHA-256");
                SaveWindow(w, "15-update-ready.png");
                Check(File.Exists(downloaded) && !File.Exists(downloaded + ".part"), "После загрузки не осталось .part-файла");

                UpdateDialog udReady = new UpdateDialog(w, upSettings, w);
                udReady.WindowStartupLocation = WindowStartupLocation.Manual;
                udReady.Left = -20000; udReady.Top = -10000; udReady.ShowInTaskbar = false;
                udReady.Show(); Pump(250);
                Check(F<TextBlock>(udReady, "_statusTitle").Text.Contains("готова к установке"), "Окно обновлений показывает готовность к установке");
                Check(CollectText(F<Button>(udReady, "_updateButton")).Contains("Перезапустить и установить"), "Окно готового обновления предлагает установку без перехода к плашке");
                SaveVisual((FrameworkElement)udReady.Content, "16-update-dialog-ready.png");
                udReady.Close(); Pump(120);

                // «Позже» скрывает плашку и запоминает пропущенную версию; ручная проверка снова её показывает.
                Call(w, "OnUpdateLaterClicked"); Pump(100);
                Check(F<Border>(w, "_updateBanner").Visibility != Visibility.Visible && upSettings.SkippedUpdateVersion == "2.5.1", "«Позже» скрывает плашку и запоминает версию");
                AwaitOnUi(delegate { return (Task)Call(wRef, "CheckForUpdatesAsync", false); }, 15000, "Повторная автоматическая проверка");
                Pump(150);
                Check(F<Border>(w, "_updateBanner").Visibility != Visibility.Visible, "Пропущенная версия не показывается при автоматической проверке повторно");
                AwaitOnUi(delegate { return (Task)Call(wRef, "CheckForUpdatesAsync", true); }, 15000, "Ручная проверка обновлений");
                Pump(150);
                Check(F<Border>(w, "_updateBanner").Visibility == Visibility.Visible, "Ручная проверка снова показывает пропущенное обновление");
                Call(w, "HideToast");
                F<Border>(w, "_updateBanner").Visibility = Visibility.Collapsed;
                SetF(w, "_pendingUpdate", null);
                SetF(w, "_updateReadyToInstall", false);
                SetF(w, "_updateDownloading", false);
                upSettings.UpdateFeedUrl = string.Empty;
                upSettings.SkippedUpdateVersion = string.Empty;
                Pump(100);

                // Настройки приложения: новый раздел, сохранение параметров и загрузка тёмной темы.
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(delegate { Call(wRef, "NavigateTo", "settings"); }));
                Pump(300);
                Check(F<Grid>(w, "_settingsView").Visibility == Visibility.Visible && F<Grid>(w, "_scannerView").Visibility == Visibility.Collapsed, "Раздел «Настройки» открывается и скрывает сканер");
                Check(F<CheckBox>(w, "_setAutoUpdate").IsChecked == upSettings.AutoCheckUpdates && F<RadioButton>(w, "_setThemeLight").IsChecked == (upSettings.Theme == "Light"), "Настройки показывают текущие сохранённые значения");
                SaveWindow(w, "19-settings.png");
                F<RadioButton>(w, "_setThemeDark").IsChecked = true;
                F<CheckBox>(w, "_setAutoUpdate").IsChecked = false;
                Call(w, "SaveSettingsFromView"); Pump(100);
                Check(upSettings.Theme == "Dark" && !upSettings.AutoCheckUpdates, "Настройки сохраняют тему и автопроверку обновлений");
                try
                {
                    ThemeLoader.Load("Dark"); Check(ThemeLoader.IsDarkActive, "Тёмная тема загружается и активируется");
                    ThemeLoader.Load("Light"); Check(!ThemeLoader.IsDarkActive, "Светлая тема загружается и активируется");
                }
                catch (Exception ex) { _failed++; Failures.Add("Тема: " + ex.Message); }
                F<RadioButton>(w, "_setThemeLight").IsChecked = true;
                F<CheckBox>(w, "_setAutoUpdate").IsChecked = true;
                Call(w, "SaveSettingsFromView"); Pump(100);

                // Живое переключение темы без перезапуска приложения: окно заменяется, настройки и вкладка сохраняются.
                Environment.SetEnvironmentVariable("AISOFT_NO_LIVE_THEME", null);
                F<RadioButton>(w, "_setThemeDark").IsChecked = true;
                Call(w, "SaveSettingsFromView"); Pump(900);
                MainWindow darkWin = Application.Current.MainWindow as MainWindow;
                Check(darkWin != null && !object.ReferenceEquals(darkWin, w) && ThemeLoader.IsDarkActive, "Тёмная тема включается сразу, без перезапуска приложения");
                Check(darkWin != null && F<Grid>(darkWin, "_settingsView").Visibility == Visibility.Visible && F<RadioButton>(darkWin, "_setThemeDark").IsChecked == true, "После смены темы открыта страница настроек с выбранной тёмной темой");
                if (darkWin != null) SaveWindow(darkWin, "20-settings-dark.png");
                if (darkWin != null)
                {
                    F<RadioButton>(darkWin, "_setThemeLight").IsChecked = true;
                    Call(darkWin, "SaveSettingsFromView"); Pump(900);
                }
                MainWindow lightWin = Application.Current.MainWindow as MainWindow;
                Check(lightWin != null && !object.ReferenceEquals(lightWin, darkWin) && !ThemeLoader.IsDarkActive, "Светлая тема возвращается сразу, без перезапуска приложения");
                if (lightWin != null) { Call(lightWin, "NavigateTo", "scanner"); Pump(100); }

                Console.WriteLine("\nUI HARNESS: " + _passed + " passed, " + _failed + " failed");
                if (_failed > 0) { foreach (string f in Failures) Console.WriteLine("  - " + f); }
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("UI HARNESS EXCEPTION: " + ex);
            }
            finally
            {
                try { if (_app != null) _app.Shutdown(); } catch { }
            }
            return _failed == 0 ? 0 : 1;
        }

        private static string CollectText(DependencyObject root)
        {
            StringBuilder sb = new StringBuilder();
            CollectTextRec(root, sb);
            return sb.ToString();
        }

        private static void SetStatusViaReflection(MainWindow w, string kindName, string text, string tooltip)
        {
            Type nested = typeof(MainWindow).GetNestedType("StatusKind", BindingFlags.NonPublic);
            object kind = Enum.Parse(nested, kindName);
            MethodInfo m = typeof(MainWindow).GetMethod("SetStatus", Flags);
            m.Invoke(w, new object[] { kind, text, tooltip });
        }

        private static void StageDemoDevice(MainWindow w)
        {
            ScannerInfo dev = new ScannerInfo { Id = "{demo-scanner}", Name = "Kyocera MA2001w", Manufacturer = "Kyocera", Port = "USB" };
            List<ScannerInfo> list = F<List<ScannerInfo>>(w, "_devices");
            list.Clear();
            list.Add(dev);
            SetF(w, "_activeDevice", dev);
            SetF(w, "_wiaProbeError", null);
            Call(w, "UpdateDeviceUi");
            SetStatusViaReflection(w, "Ready", "Сканер готов", "Kyocera MA2001w · WIA · USB (демонстрация интерфейса)");
        }

        private static void CollectTextRec(DependencyObject d, StringBuilder sb)
        {
            if (d == null) return;
            TextBlock tb = d as TextBlock;
            if (tb != null && tb.IsVisible) sb.Append(tb.Text).Append("\n");
            int n = VisualTreeHelper.GetChildrenCount(d);
            for (int i = 0; i < n; i++) CollectTextRec(VisualTreeHelper.GetChild(d, i), sb);
        }

        private static DiagnosticReport BuildGoodReport()
        {
            DiagnosticReport r = new DiagnosticReport();
            r.CheckedAt = new DateTime(2026, 12, 27, 18, 30, 0);
            r.OsName = "Windows 11";
            ScannerInfo s = new ScannerInfo { Id = "{demo}", Name = "Kyocera MA2001w", Manufacturer = "Kyocera", Port = "USB" };
            r.WiaDevices.Add(s);
            r.Printers.Add(new PrinterRecord { Name = "Kyocera MA2001w", DriverName = "Kyocera KPSL", PortName = "USB001", IsDefault = true, IsTarget = true, WmiPrinterStatus = 3, StateFlags = 0 });
            r.Printers.Add(new PrinterRecord { Name = "Microsoft Print to PDF", DriverName = "Microsoft Print To PDF", IsVirtual = true, WmiPrinterStatus = 3 });
            r.PrinterSource = "WMI";
            r.Services.Add(new ServiceRecord { Name = "spooler", DisplayName = "Служба печати (Spooler)", Installed = true, Status = "Running", Running = true });
            r.Services.Add(new ServiceRecord { Name = "stisvc", DisplayName = "Загрузка изображений (WIA)", Installed = true, Status = "Running", Running = true });
            r.UsbScanFileExists = true;
            r.UsbScanSignedByMicrosoft = true;
            r.Checks.Add(new DiagnosticCheck { Group = "scanner", State = CheckState.Ready, Title = "Сканер готов к работе", Detail = "Kyocera MA2001w · интерфейс WIA" });
            r.Checks.Add(new DiagnosticCheck { Group = "printer", State = CheckState.Ready, Title = "Принтер готов к печати", Detail = "Kyocera MA2001w · готов" });
            r.Checks.Add(new DiagnosticCheck { Group = "services", State = CheckState.Ready, Title = "Системные службы работают", Detail = "Spooler: работает · WIA (stisvc): работает · usbscan.sys: подписан Microsoft" });
            r.SummaryState = CheckState.Ready;
            r.SummaryTitle = "Оборудование готово к работе";
            r.SummaryDetail = "Сканер, принтер и системные службы работают штатно.";
            return r;
        }
    }
}
