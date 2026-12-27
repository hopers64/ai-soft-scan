using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AISoftScan;
using AISoftScan.Updates;

namespace AISoftScan.Tests
{
    public static class CoreTests
    {
        private static int _passed = 0;
        private static int _failed = 0;
        private static readonly List<string> Failures = new List<string>();

        private static void Check(bool condition, string name, string detail = null)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("  PASS  " + name);
            }
            else
            {
                _failed++;
                Failures.Add(name + (detail != null ? ": " + detail : string.Empty));
                Console.WriteLine("  FAIL  " + name + (detail != null ? " -> " + detail : string.Empty));
            }
        }

        private static void Equal<T>(T expected, T actual, string name)
        {
            Check(Equals(expected, actual), name, "ожидалось " + expected + ", получено " + actual);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string projectDir = Path.GetFullPath(Path.Combine(baseDir, "..", ".."));
            string outDir = Path.Combine(baseDir, "out");
            Directory.CreateDirectory(outDir);
            string envRoot = Path.Combine(outDir, "env");
            Directory.CreateDirectory(envRoot);
            Environment.SetEnvironmentVariable("AISOFT_SCAN_TEST_ROOT", envRoot);

            if (args.Length >= 1 && args[0] == "--make-demo")
            {
                string demoDir = args.Length > 1 ? args[1] : Path.Combine(projectDir, "demo");
                MakeDemo(demoDir);
                return 0;
            }

            Console.WriteLine("AI Soft Scan — core tests");
            try { RunAll(projectDir, outDir); }
            catch (Exception ex)
            {
                _failed++;
                Failures.Add("Необработанное исключение: " + ex);
                Console.WriteLine("  FAIL  Необработанное исключение: " + ex);
            }
            Console.WriteLine();
            Console.WriteLine("ИТОГО: " + _passed + " passed, " + _failed + " failed");
            if (_failed > 0)
            {
                foreach (string f in Failures) Console.WriteLine("  - " + f);
                return 1;
            }
            return 0;
        }

        private static void MakeDemo(string demoDir)
        {
            Directory.CreateDirectory(demoDir);
            int w = 2480, h = 3508;
            for (int i = 0; i < 3; i++)
            {
                BitmapSource page = TestSupport.RenderSamplePage(i, w, h, 300);
                string path = Path.Combine(demoDir, (i + 1).ToString("00") + "_" + (i == 0 ? "Акт" : (i == 1 ? "Приложение" : "Опись")) + ".jpg");
                TestSupport.WriteJpeg(path, page, 93);
                Console.WriteLine("demo: " + path + " (" + new FileInfo(path).Length + " bytes)");
            }
        }

        private static void RunAll(string projectDir, string outDir)
        {
            Console.WriteLine("\n[1] Геометрия страниц и области");
            ScanSettings s = new ScanSettings();
            ScanArea a4 = ScanArea.Full(s, 300);
            Equal(2480, a4.Width, "A4 300 dpi: ширина");
            Equal(3508, a4.Height, "A4 300 dpi: высота");
            s.Landscape = true;
            ScanArea land = ScanArea.Full(s, 300);
            Equal(3508, land.Width, "A4 landscape: ширина");
            Equal(2480, land.Height, "A4 landscape: высота");
            s.Landscape = false;
            s.Dpi = 600;
            Equal(4961, ScanArea.Full(s, 600).Width, "A4 600 dpi: ширина");
            Equal(7016, ScanArea.Full(s, 600).Height, "A4 600 dpi: высота");
            s.Dpi = 300;
            ScanArea crop = ScanArea.FromNormalizedCrop(new Rect(0.1, 0.2, 0.5, 0.6), s, 300);
            Equal(248, crop.X, "Кадрирование: X");
            Equal(702, crop.Y, "Кадрирование: Y");
            Equal(1240, crop.Width, "Кадрирование: ширина");
            Equal(2104, crop.Height, "Кадрирование: высота");
            ScanArea badCrop = ScanArea.FromNormalizedCrop(new Rect(0.5, 0.5, 0.0, 0.0), s, 300);
            Equal(2480, badCrop.Width, "Нулевое кадрирование → полная страница");
            ScanSettings landSettings = new ScanSettings { Dpi = 300, Landscape = true };
            ScanArea sensorLand = ScanArea.SensorFull(landSettings, 300);
            Equal(2480, sensorLand.Width, "Альбомная A4: сенсор сканирует короткую сторону по X");
            Equal(3508, sensorLand.Height, "Альбомная A4: длинная сторона по Y");
            ScanArea landCrop = ScanArea.FromDisplayCrop(new Rect(0.1, 0.2, 0.5, 0.6), landSettings, 300);
            Equal(496, landCrop.X, "Альбомное кадрирование: X в координатах сенсора");
            Equal(1403, landCrop.Y, "Альбомное кадрирование: Y в координатах сенсора");
            Equal(1488, landCrop.Width, "Альбомное кадрирование: ширина в координатах сенсора");
            Equal(1754, landCrop.Height, "Альбомное кадрирование: высота в координатах сенсора");
            BitmapSource sampleLand = TestSupport.RenderSamplePage(0, 600, 850, 300);
            PageItem landPage = new PageItem { Image = sampleLand, Dpi = 300, Rotation = 90 };
            Equal(850, landPage.RotatedWidth, "Альбомная страница: итоговая ширина");
            Equal(600, landPage.RotatedHeight, "Альбомная страница: итоговая высота");
            Equal(850, Imaging.RenderPage(landPage).PixelWidth, "Поворот страницы на 90° меняет ширину");

            Console.WriteLine("\n[2] Настройки: сохранение и устойчивость");
            AppSettings original = new AppSettings();
            original.Dpi = 400;
            original.ColorMode = "Grayscale";
            original.PaperId = "A6";
            original.Landscape = true;
            original.ExportFormat = "Jpg";
            original.LastFolder = Path.Combine(outDir, "Папка со сканами");
            original.WindowWidth = 1366;
            original.WindowHeight = 860;
            Check(SettingsStore.Save(original), "Сохранение настроек");
            AppSettings loaded = SettingsStore.Load();
            Equal(400, loaded.Dpi, "Dpi после перезагрузки");
            Equal("Grayscale", loaded.ColorMode, "Режим цвета после перезагрузки");
            Equal("A6", loaded.PaperId, "Формат после перезагрузки");
            Check(loaded.Landscape, "Ориентация после перезагрузки");
            Equal("Jpg", loaded.ExportFormat, "Формат экспорта после перезагрузки");
            Equal(original.LastFolder, loaded.LastFolder, "Папка после перезагрузки");
            Check(!File.Exists(AppPaths.SettingsFile + ".tmp"), "Временный файл настроек удалён");
            loaded.Dpi = 1; loaded.PaperId = "??"; loaded.ExportFormat = "nonsense"; loaded.WindowWidth = -5;
            loaded.Normalize();
            Equal(300, loaded.Dpi, "Normalize: некорректный Dpi");
            Equal("A4", loaded.PaperId, "Normalize: некорректный формат");
            Equal("Pdf", loaded.ExportFormat, "Normalize: некорректный формат экспорта");
            Equal(1400.0, loaded.WindowWidth, "Normalize: некорректная ширина окна");
            File.WriteAllText(AppPaths.SettingsFile, "<broken><xml", Encoding.UTF8);
            AppSettings fallback = SettingsStore.Load();
            Equal(300, fallback.Dpi, "Повреждённые настройки → значения по умолчанию");
            SettingsStore.Save(original);

            Console.WriteLine("\n[3] Подготовка синтетических страниц");
            int pw = 2480, ph = 3508;
            BitmapSource colorImg = TestSupport.RenderSamplePage(0, pw, ph, 300);
            BitmapSource colorImg2 = TestSupport.RenderSamplePage(1, pw, ph, 300);
            BitmapSource gray = Imaging.ApplyColorMode(colorImg2, ScanColorMode.Grayscale);
            BitmapSource bw = Imaging.ApplyColorMode(colorImg2, ScanColorMode.BlackWhite);
            Equal(PixelFormats.Gray8, gray.Format, "Оттенки серого → Gray8");
            Equal(PixelFormats.Gray8, bw.Format, "Чёрно-белое → Gray8");
            byte[] bwPixels = new byte[bw.PixelWidth * bw.PixelHeight];
            bw.CopyPixels(bwPixels, bw.PixelWidth, 0);
            bool binary = true;
            for (int i = 0; i < bwPixels.Length; i += 17) if (bwPixels[i] != 0 && bwPixels[i] != 255) { binary = false; break; }
            Check(binary, "Чёрно-белое содержит только 0 и 255");
            PageItem colorPage = new PageItem { Image = colorImg, Dpi = 300, ColorMode = ScanColorMode.Color, PaperName = "A4" };
            PageItem grayPage = new PageItem { Image = gray, Dpi = 300, ColorMode = ScanColorMode.Grayscale, PaperName = "A4" };
            PageItem bwPage = new PageItem { Image = bw, Dpi = 300, ColorMode = ScanColorMode.BlackWhite, PaperName = "A4" };
            Equal(2480, Imaging.RenderPage(colorPage).PixelWidth, "Поворот 0°: ширина");
            colorPage.RotateClockwise();
            Equal(90, colorPage.Rotation, "RotateClockwise: 0→90");
            Equal(3508, Imaging.RenderPage(colorPage).PixelWidth, "Поворот 90°: ширина стала высотой");
            Equal(2480, Imaging.RenderPage(colorPage).PixelHeight, "Поворот 90°: высота стала шириной");
            colorPage.RotateCounterClockwise();
            Equal(0, colorPage.Rotation, "RotateCounterClockwise: 90→0");
            Equal(2480, Imaging.RenderPage(colorPage).PixelWidth, "Поворот 0° после возврата");
            colorPage.Rotation = -90;
            Equal(3508, Imaging.RenderPage(colorPage).PixelWidth, "Отрицательный поворот нормализуется");
            colorPage.Rotation = 0;

            List<PageItem> pages = new List<PageItem> { colorPage, grayPage, bwPage };
            string exportDir = Path.Combine(outDir, "exports");
            if (Directory.Exists(exportDir)) Directory.Delete(exportDir, true);
            Directory.CreateDirectory(exportDir);

            Console.WriteLine("\n[4] Валидация плана и имён");
            Check(ExportService.ValidateBaseName("Отчёт_2026") == null, "Корректное имя файла");
            Check(ExportService.ValidateBaseName("") != null, "Пустое имя отклоняется");
            Check(ExportService.ValidateBaseName("a/b") != null, "Слеш в имени отклоняется");
            Check(ExportService.ValidateBaseName("скан.") != null, "Точка в конце отклоняется");
            ExportPlan plan = new ExportPlan { Format = ExportFormat.Png, Scope = ExportScope.AllPages, Folder = exportDir, BaseName = "Тест_Скан" };
            string[] pngPaths = ExportService.GetOutputPaths(plan, 3);
            Equal(3, pngPaths.Length, "PNG all: три файла");
            Check(pngPaths[0].EndsWith("Тест_Скан_01.png", StringComparison.Ordinal), "PNG all: суффикс 01");
            Check(pngPaths[2].EndsWith("Тест_Скан_03.png", StringComparison.Ordinal), "PNG all: суффикс 03");
            plan.Scope = ExportScope.CurrentPage; plan.SelectedIndex = 1;
            string[] currentPaths = ExportService.GetOutputPaths(plan, 3);
            Equal(1, currentPaths.Length, "PNG current: один файл");
            Check(currentPaths[0].EndsWith("Тест_Скан.png", StringComparison.Ordinal), "PNG current: без суффикса");

            Console.WriteLine("\n[5] Экспорт PNG / JPG");
            plan.Scope = ExportScope.AllPages; plan.Format = ExportFormat.Png;
            List<string> progressLog = new List<string>();
            ExportResult r = ExportService.Export(plan, pages, 0, delegate(int d, int t, string m) { progressLog.Add(d + "/" + t + " " + m); }, CancellationToken.None);
            Equal(3, r.Files.Count, "PNG all: создано 3 файла");
            Check(progressLog.Count >= 3, "PNG all: прогресс сообщает о страницах");
            foreach (string f in r.Files)
            {
                Check(File.Exists(f) && new FileInfo(f).Length > 1000, "PNG создан: " + Path.GetFileName(f));
                byte[] head = File.ReadAllBytes(f).Take(8).ToArray();
                Check(head.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), "PNG сигнатура: " + Path.GetFileName(f));
            }
            BitmapSource checkPng = Imaging.LoadImageFile(r.Files[1]);
            Equal(2480, checkPng.PixelWidth, "PNG grayscale читается");
            Equal(PixelFormats.Gray8, checkPng.Format, "PNG grayscale сохранил Gray8");
            BitmapSource checkPng0 = Imaging.LoadImageFile(r.Files[0]);
            Equal(2480, checkPng0.PixelWidth, "PNG color читается");
            Check(!Directory.GetFiles(exportDir, "*.part").Any() && !Directory.GetFiles(exportDir, ".*.part").Any(), "PNG all: нет временных файлов");

            plan.Format = ExportFormat.Jpg; plan.BaseName = "Фото_Скан";
            ExportResult rj = ExportService.Export(plan, pages, 0, null, CancellationToken.None);
            Equal(3, rj.Files.Count, "JPG all: создано 3 файла");
            foreach (string f in rj.Files)
            {
                Check(File.Exists(f) && new FileInfo(f).Length > 1000, "JPG создан: " + Path.GetFileName(f));
                byte[] head = File.ReadAllBytes(f).Take(3).ToArray();
                Check(head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF, "JPG сигнатура: " + Path.GetFileName(f));
            }
            BitmapSource checkJpg = Imaging.LoadImageFile(rj.Files[2]);
            Equal(2480, checkJpg.PixelWidth, "JPG grayscale/bw читается");
            plan.Scope = ExportScope.CurrentPage; plan.SelectedIndex = 0; plan.BaseName = "Один_кадр";
            ExportResult rjc = ExportService.Export(plan, pages, 0, null, CancellationToken.None);
            Equal(1, rjc.Files.Count, "JPG current: один файл");
            Check(rjc.Files[0].EndsWith("Один_кадр.jpg", StringComparison.Ordinal), "JPG current: имя без суффикса");
            PageItem rotated = new PageItem { Image = colorImg, Dpi = 300, ColorMode = ScanColorMode.Color, PaperName = "A4" };
            rotated.Rotation = 90;
            ExportPlan rotPlan = new ExportPlan { Format = ExportFormat.Png, Scope = ExportScope.CurrentPage, Folder = exportDir, BaseName = "Повёрнутая_страница", SelectedIndex = 0 };
            ExportResult rotPng = ExportService.Export(rotPlan, new List<PageItem> { rotated }, 0, null, CancellationToken.None);
            BitmapSource rotCheck = Imaging.LoadImageFile(rotPng.Files[0]);
            Equal(3508, rotCheck.PixelWidth, "PNG повёрнутой страницы: ширина");
            Equal(2480, rotCheck.PixelHeight, "PNG повёрнутой страницы: высота");

            Console.WriteLine("\n[6] Экспорт PDF (смешанные режимы)");
            string pdfDir = Path.Combine(outDir, "pdf");
            if (Directory.Exists(pdfDir)) Directory.Delete(pdfDir, true);
            Directory.CreateDirectory(pdfDir);
            ExportPlan pdfPlan = new ExportPlan { Format = ExportFormat.Pdf, Scope = ExportScope.AllPages, Folder = pdfDir, BaseName = "Документ_Тест" };
            ExportResult rp = ExportService.Export(pdfPlan, pages, 0, null, CancellationToken.None);
            Equal(1, rp.Files.Count, "PDF all: один файл");
            string pdfPath = rp.Files[0];
            Check(File.Exists(pdfPath) && new FileInfo(pdfPath).Length > 5000, "PDF создан и не пуст");
            byte[] pdfHead = File.ReadAllBytes(pdfPath).Take(8).ToArray();
            Check(Encoding.ASCII.GetString(pdfHead).StartsWith("%PDF-1.4", StringComparison.Ordinal), "PDF заголовок");
            string pdfTail = Encoding.ASCII.GetString(File.ReadAllBytes(pdfPath)).TrimEnd();
            Check(pdfTail.EndsWith("%%EOF", StringComparison.Ordinal), "PDF завершается %%EOF");
            string fullPdfCopy = Path.Combine(pdfDir, "multi.pdf");
            File.Copy(pdfPath, fullPdfCopy, true);
            pdfPlan.Scope = ExportScope.CurrentPage; pdfPlan.SelectedIndex = 0; pdfPlan.BaseName = "Одна_страница";
            ExportResult rpc = ExportService.Export(pdfPlan, pages, 0, null, CancellationToken.None);
            Equal(1, rpc.Files.Count, "PDF current: один файл");
            File.Copy(rpc.Files[0], Path.Combine(pdfDir, "single.pdf"), true);
            ExportPlan rotPdfPlan = new ExportPlan { Format = ExportFormat.Pdf, Scope = ExportScope.AllPages, Folder = pdfDir, BaseName = "Повёрнутые", SelectedIndex = 0 };
            ExportResult rotPdf = ExportService.Export(rotPdfPlan, new List<PageItem> { rotated, grayPage }, 0, null, CancellationToken.None);
            Equal(1, rotPdf.Files.Count, "PDF с повёрнутой страницей: один файл");
            File.Copy(rotPdf.Files[0], Path.Combine(pdfDir, "rotated.pdf"), true);

            Console.WriteLine("\n[7] Перезапись, ошибки и отмена");
            byte[] beforeOverwrite = File.ReadAllBytes(pdfPath);
            ExportResult overwrite = ExportService.Export(new ExportPlan { Format = ExportFormat.Pdf, Scope = ExportScope.AllPages, Folder = pdfDir, BaseName = "Документ_Тест" }, pages, 0, null, CancellationToken.None);
            Check(new FileInfo(overwrite.Files[0]).Length == beforeOverwrite.Length, "Перезапись существующего PDF");
            bool thrownEmpty = false;
            try { ExportService.Export(pdfPlan, new List<PageItem>(), 0, null, CancellationToken.None); } catch (InvalidOperationException) { thrownEmpty = true; }
            Check(thrownEmpty, "Пустой документ: понятная ошибка");
            bool thrownName = false;
            try { ExportService.Export(new ExportPlan { Format = ExportFormat.Png, Scope = ExportScope.CurrentPage, Folder = exportDir, BaseName = "плохое/имя", SelectedIndex = 0 }, pages, 0, null, CancellationToken.None); } catch (InvalidOperationException) { thrownName = true; }
            Check(thrownName, "Недопустимое имя: ошибка до записи");
            string cancelDir = Path.Combine(outDir, "cancel");
            if (Directory.Exists(cancelDir)) Directory.Delete(cancelDir, true);
            Directory.CreateDirectory(cancelDir);
            CancellationTokenSource cts = new CancellationTokenSource();
            cts.Cancel();
            ExportPlan cancelPlan = new ExportPlan { Format = ExportFormat.Jpg, Scope = ExportScope.AllPages, Folder = cancelDir, BaseName = "Отмена" };
            bool canceled = false;
            try { ExportService.Export(cancelPlan, pages, 0, null, cts.Token); }
            catch (OperationCanceledException) { canceled = true; }
            Check(canceled, "Отмена до начала: OperationCanceledException");
            Check(Directory.GetFiles(cancelDir).Length == 0, "Отмена: файлы и .part не оставлены");

            Console.WriteLine("\n[8] Диагностика: вспомогательные функции");
            Equal("Ошибка", DiagnosticsService.StateTitle(CheckState.Error), "StateTitle");
            Check(DiagnosticsService.ProblemCodeTitle(39).Contains("usbscan"), "Код 39 описывает usbscan.sys");
            PrinterRecord jam = new PrinterRecord { Name = "Kyocera MA2001w", StateFlags = DiagnosticsService.StatusPaperJam | DiagnosticsService.StatusPaperOut };
            Check(DiagnosticsService.HasPrinterError(jam), "Замятие и конец бумаги → ошибка");
            Check(string.Join("; ", DiagnosticsService.PrinterProblems(jam)).Contains("замятие"), "Текст ошибки содержит замятие");
            PrinterRecord ok = new PrinterRecord { Name = "Kyocera MA2001w", WmiPrinterStatus = 3 };
            Check(!DiagnosticsService.HasPrinterError(ok), "Принтер в состоянии Idle без ошибок");
            Equal("готов", DiagnosticsService.PrinterStateTitle(ok), "PrinterStateTitle idle");
            try
            {
                List<PrinterRecord> spool = WinSpoolService.ListPrinters();
                Check(spool.Count > 0, "Winspool: список принтеров получен (" + spool.Count + ")");
                foreach (PrinterRecord pr in spool) Console.WriteLine("        · " + pr.Name + " | " + pr.DriverName + " | 0x" + pr.StateFlags.ToString("X"));
            }
            catch (Exception ex) { Check(false, "Winspool: список принтеров", ex.Message); }

            Console.WriteLine("\n[9] Отчёт диагностики (текст)");
            DiagnosticReport synthetic = new DiagnosticReport();
            synthetic.SummaryTitle = "Тест";
            synthetic.WiaError = "Access denied";
            synthetic.OsName = "Windows 11";
            synthetic.Checks.Add(new DiagnosticCheck { Group = "scanner", Title = "Сканер не найден", State = CheckState.Warning, Detail = "Нет устройства", Recommendation = "Подключите USB" });
            string textReport = DiagnosticsService.BuildTextReport(synthetic);
            Check(textReport.Contains("AI Soft Scan") && textReport.Contains("Подключите USB"), "Текстовый отчёт содержит итог и рекомендации");

            Console.WriteLine("\n[10] Система обновлений: версии, манифест, подпись");
            string appVersion = AppInfo.Version;
            Check(System.Text.RegularExpressions.Regex.IsMatch(appVersion, @"^\d+\.\d+\.\d+$"), "Версия приложения читается из единого version.json: " + appVersion);
            Check(File.ReadAllText(Path.Combine(projectDir, "version.json"), Encoding.UTF8).Contains("\"version\": \"" + appVersion + "\""), "AppInfo.Version совпадает с version.json");
            Equal("stable", AppInfo.Channel, "Канал приложения из version.json");
            Check(UpdateVersionUtil.IsNewer("1.1.0", "1.0.9"), "1.1.0 новее 1.0.9");
            Check(UpdateVersionUtil.IsNewer("1.10.0", "1.9.0"), "1.10.0 новее 1.9.0 (числовое сравнение)");
            Check(!UpdateVersionUtil.IsNewer("1.1.0", "1.1.0"), "Равные версии не являются обновлением");
            Check(!UpdateVersionUtil.IsNewer("1.0.0", "1.1.0"), "Откат на старую версию не предлагается");
            Check(UpdateVersionUtil.IsNewer("2.0.0-beta", "1.9.9"), "Суффикс prerelease не ломает разбор версии");
            bool badVersion = false;
            try { UpdateVersion.Parse("1.2"); } catch (FormatException) { badVersion = true; }
            Check(badVersion, "Некорректная версия отклоняется");
            UpdateManifest man = new UpdateManifest();
            man.SchemaVersion = 1; man.Channel = "stable"; man.Version = "1.1.1"; man.PublishedAt = "2026-12-27T19:00:00Z";
            man.Mandatory = false; man.MinSupportedVersion = "1.1.0";
            man.Installer = new UpdateInstallerInfo { Url = "../releases/1.1.1/AI-Soft-Scan-Setup-1.1.1.exe", Sha256 = new string('a', 64), Size = 123456 };
            man.ReleaseNotes = new string[] { "Первое изменение", "Второе изменение" };
            string json = UpdateJson.Serialize(man);
            UpdateManifest round = UpdateJson.Deserialize<UpdateManifest>(json);
            Equal("1.1.1", round.Version, "Манифест: версия после JSON round-trip");
            Equal(2, round.ReleaseNotes.Length, "Манифест: список изменений сохраняется");
            Equal(man.Installer.Sha256, round.Installer.Sha256, "Манифест: SHA-256 установщика сохраняется");
            UpdateCheckResult unsigned = UpdateEvaluator.Evaluate(man, "1.1.0", "stable", Encoding.UTF8.GetBytes(json), new byte[] { 1, 2, 3 });
            Equal(UpdateCheckStatus.SignatureInvalid, unsigned.Status, "Поддельная подпись манифеста отклоняется");
            Check(unsigned.Manifest == null, "При неверной подписи манифест не принимается");
            string pubXml = UpdateSecurity.LoadEmbeddedPublicKeyXml();
            Check(pubXml.Contains("<RSAKeyValue>") && pubXml.Contains("<Modulus>") && !pubXml.Contains("<D>"), "Встроенный открытый RSA-ключ корректен и не содержит секрета");
            string pubFingerprint = UpdateHash.Sha256Hex(Encoding.UTF8.GetBytes(pubXml));
            Console.WriteLine("        public key SHA-256: " + pubFingerprint);
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(1024))
            {
                rsa.PersistKeyInCsp = false;
                byte[] payload = Encoding.UTF8.GetBytes("AISoftScan manifest test payload");
                byte[] sig = rsa.SignData(payload, "SHA256");
                Check(UpdateSecurity.Verify(payload, sig, rsa.ToXmlString(false)), "RSA-SHA256: корректная подпись проверяется");
                byte[] altered = (byte[])payload.Clone(); altered[0] ^= 1;
                Check(!UpdateSecurity.Verify(altered, sig, rsa.ToXmlString(false)), "RSA-SHA256: изменение данных ломает подпись");
                Check(!UpdateSecurity.Verify(payload, new byte[] { 1, 2 }, rsa.ToXmlString(false)), "RSA-SHA256: мусорная подпись отклоняется");
            }
            UpdaterState st = new UpdaterState { Token = "abc", FromVersion = "1.1.0", ToVersion = "1.1.1", InstallDir = @"C:\Program Files\AISoftScan", HealthTimeoutSeconds = 30, ParentPid = 1234 };
            UpdaterState st2 = UpdateJson.Deserialize<UpdaterState>(UpdateJson.Serialize(st));
            Equal("1.1.1", st2.ToVersion, "Состояние updater: JSON round-trip");
            Equal(30, st2.HealthTimeoutSeconds, "Состояние updater: таймаут здоровья сохраняется");
            Equal("abc", st2.Token, "Состояние updater: токен сохраняется");
            InstallRecord ir = new InstallRecord { Version = "1.1.0", Channel = "stable", AppExe = "AI Soft Scan.exe" };
            string irJson = UpdateJson.Serialize(ir);
            Check(irJson.Contains("\"version\":\"1.1.0\""), "install.json: версия в ожидаемом формате");

            Console.WriteLine("\n[11] Подписанный демонстрационный канал и загрузка");
            string demoFeed = Path.Combine(projectDir, "release", "demo-feed", "stable");
            Check(Directory.Exists(demoFeed), "Демо-канал собран: " + demoFeed);
            if (Directory.Exists(demoFeed))
            {
                UpdateCheckResult check = UpdateService.CheckAsync(demoFeed, "1.1.0", "stable", CancellationToken.None).GetAwaiter().GetResult();
                Equal(UpdateCheckStatus.UpdateAvailable, check.Status, "Подписанный канал: доступно обновление 1.1.0 → " + appVersion);
                Check(check.Manifest != null && check.Manifest.Version == appVersion && !check.IsMandatory, "Канал: версия " + appVersion + ", обновление рекомендуемое");
                UpdateCheckResult uptodate = UpdateService.CheckAsync(demoFeed, appVersion, "stable", CancellationToken.None).GetAwaiter().GetResult();
                Equal(UpdateCheckStatus.UpToDate, uptodate.Status, "Канал: для " + appVersion + " обновлений нет");
                UpdateCheckResult wrongChannel = UpdateService.CheckAsync(demoFeed, "1.1.0", "beta", CancellationToken.None).GetAwaiter().GetResult();
                Equal(UpdateCheckStatus.InvalidFeed, wrongChannel.Status, "Канал: манифест другого канала отклоняется");
                UpdateCheckResult notConfigured = UpdateService.CheckAsync(string.Empty, "1.1.0", "stable", CancellationToken.None).GetAwaiter().GetResult();
                Equal(UpdateCheckStatus.NotConfigured, notConfigured.Status, "Пустой адрес канала: состояние NotConfigured");
                bool httpBlocked = false;
                try { bool loc; UpdateService.NormalizeFeedUrl("http://example.com/scan/stable/", out loc); }
                catch (UpdateException) { httpBlocked = true; }
                Check(httpBlocked, "Небезопасный удалённый HTTP-канал отклоняется");
                string badFeed = Path.Combine(outDir, "bad-feed");
                if (Directory.Exists(badFeed)) Directory.Delete(badFeed, true);
                Directory.CreateDirectory(badFeed);
                string signedJson = File.ReadAllText(Path.Combine(demoFeed, "channel.json"), Encoding.UTF8);
                File.WriteAllText(Path.Combine(badFeed, "channel.json"), signedJson.Replace("\"" + appVersion + "\"", "\"1.9.9\""), new UTF8Encoding(false));
                File.Copy(Path.Combine(demoFeed, "channel.json.sig"), Path.Combine(badFeed, "channel.json.sig"), true);
                UpdateCheckResult tampered = UpdateService.CheckAsync(badFeed, "1.1.0", "stable", CancellationToken.None).GetAwaiter().GetResult();
                Equal(UpdateCheckStatus.SignatureInvalid, tampered.Status, "Подмена версии в channel.json отклоняется по подписи");
                if (check.Manifest != null)
                {
                    string dlDir = Path.Combine(outDir, "update-download");
                    if (Directory.Exists(dlDir)) Directory.Delete(dlDir, true);
                    string target = Path.Combine(dlDir, "AI-Soft-Scan-Setup-" + appVersion + ".exe");
                    string dlHash = UpdateService.DownloadAsync(demoFeed, check.Manifest, target, null, CancellationToken.None).GetAwaiter().GetResult();
                    Check(File.Exists(target) && new FileInfo(target).Length == check.Manifest.Installer.Size, "Загрузка обновления: размер совпадает с манифестом");
                    Check(UpdateHash.EqualsHex(dlHash, check.Manifest.Installer.Sha256), "Загрузка обновления: SHA-256 совпадает");
                    Check(!File.Exists(target + ".part"), "Загрузка обновления: .part удалён после успеха");
                }
            }
        }
    }
}
