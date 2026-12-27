using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.ServiceProcess;
using System.Text;

namespace AISoftScan
{
    public enum CheckState
    {
        Ready,
        Info,
        Warning,
        Error
    }

    public sealed class DiagnosticCheck
    {
        public string Group = string.Empty;
        public CheckState State = CheckState.Info;
        public string Title = string.Empty;
        public string Detail = string.Empty;
        public string Recommendation = string.Empty;
    }

    public sealed class PrinterRecord
    {
        public string Name = string.Empty;
        public string DriverName = string.Empty;
        public string PortName = string.Empty;
        public bool IsDefault = false;
        public bool WorkOffline = false;
        public uint StateFlags = 0;
        public int WmiPrinterStatus = -1;
        public int WmiErrorState = -1;
        public bool IsVirtual = false;
        public bool IsTarget = false;
        public string Source = string.Empty;
    }

    public sealed class PnpDeviceRecord
    {
        public string Name = string.Empty;
        public string InstanceId = string.Empty;
        public int ProblemCode = 0;
        public string Status = string.Empty;
        public string Service = string.Empty;
        public bool IsScannerInterface = false;
    }

    public sealed class ServiceRecord
    {
        public string Name = string.Empty;
        public string DisplayName = string.Empty;
        public bool Installed = false;
        public string Status = "NotInstalled";
        public bool Running = false;
    }

    public sealed class DiagnosticReport
    {
        public DateTime CheckedAt = DateTime.Now;
        public string OsName = string.Empty;
        public List<ScannerInfo> WiaDevices = new List<ScannerInfo>();
        public string WiaError = null;
        public List<PrinterRecord> Printers = new List<PrinterRecord>();
        public string PrinterError = null;
        public string PrinterSource = string.Empty;
        public List<PnpDeviceRecord> TargetPnpDevices = new List<PnpDeviceRecord>();
        public string PnpError = null;
        public List<ServiceRecord> Services = new List<ServiceRecord>();
        public bool UsbScanFileExists = false;
        public string UsbScanSigner = string.Empty;
        public bool UsbScanSignedByMicrosoft = false;
        public List<DiagnosticCheck> Checks = new List<DiagnosticCheck>();
        public bool CanFixDriver = false;
        public CheckState SummaryState = CheckState.Info;
        public string SummaryTitle = string.Empty;
        public string SummaryDetail = string.Empty;

        public DiagnosticCheck GetCheck(string group)
        {
            foreach (DiagnosticCheck c in Checks) if (c.Group == group) return c;
            return null;
        }

        public bool IsScannerUsable
        {
            get { return WiaError == null && WiaDevices.Count > 0; }
        }
    }

    public static class DiagnosticsService
    {
        public const uint StatusPaused = 0x00000001;
        public const uint StatusError = 0x00000002;
        public const uint StatusPendingDeletion = 0x00000004;
        public const uint StatusPaperJam = 0x00000008;
        public const uint StatusPaperOut = 0x00000010;
        public const uint StatusManualFeed = 0x00000020;
        public const uint StatusPaperProblem = 0x00000040;
        public const uint StatusOffline = 0x00000080;
        public const uint StatusIoActive = 0x00000100;
        public const uint StatusBusy = 0x00000200;
        public const uint StatusPrinting = 0x00000400;
        public const uint StatusOutputBinFull = 0x00000800;
        public const uint StatusNotAvailable = 0x00001000;
        public const uint StatusWaiting = 0x00002000;
        public const uint StatusProcessing = 0x00004000;
        public const uint StatusInitializing = 0x00008000;
        public const uint StatusWarmup = 0x00010000;
        public const uint StatusTonerLow = 0x00020000;
        public const uint StatusNoToner = 0x00040000;
        public const uint StatusPagePunt = 0x00080000;
        public const uint StatusUserIntervention = 0x00100000;
        public const uint StatusOutOfMemory = 0x00200000;
        public const uint StatusDoorOpen = 0x00400000;
        public const uint StatusServerUnknown = 0x00800000;

        public static DiagnosticReport Collect()
        {
            DiagnosticReport report = new DiagnosticReport();
            report.CheckedAt = DateTime.Now;
            report.OsName = OsName();

            try { report.WiaDevices = WiaService.ListDevices(); }
            catch (Exception ex) { report.WiaError = ex.Message; Log.Error("Диагностика WIA", ex); }

            CollectPrinters(report);
            CollectPnp(report);
            CollectServices(report);
            CollectDriverFile(report);

            BuildChecks(report);
            return report;
        }

        public static string OsName()
        {
            try
            {
                Version v = Environment.OSVersion.Version;
                if (v.Major == 10 && v.Build >= 22000) return "Windows 11";
                if (v.Major == 10) return "Windows 10";
                if (v.Major == 6 && v.Minor == 3) return "Windows 8.1";
                if (v.Major == 6 && v.Minor == 2) return "Windows 8";
                if (v.Major == 6 && v.Minor == 1) return "Windows 7";
                return "Windows " + v.Major + "." + v.Minor;
            }
            catch { return "Windows"; }
        }

        private static void CollectDriverFile(DiagnosticReport report)
        {
            try
            {
                string path = Path.Combine(Environment.SystemDirectory, "drivers", "usbscan.sys");
                report.UsbScanFileExists = File.Exists(path);
                if (report.UsbScanFileExists)
                {
                    try
                    {
                        X509Certificate cert = X509Certificate.CreateFromSignedFile(path);
                        report.UsbScanSigner = cert.Subject ?? string.Empty;
                        report.UsbScanSignedByMicrosoft = report.UsbScanSigner.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                    catch (Exception ex)
                    {
                        // Системный драйвер может быть подписан каталожной подписью Windows, а не встроенной.
                        Log.Write("Встроенная подпись usbscan.sys не прочитана (возможна каталожная подпись Windows): " + ex.Message);
                    }
                }
            }
            catch (Exception ex) { Log.Error("Проверка файла usbscan.sys", ex); }
        }

        private static void CollectServices(DiagnosticReport report)
        {
            AddService(report, "spooler", "Служба печати (Spooler)");
            AddService(report, "stisvc", "Загрузка изображений (WIA)");
        }

        private static void AddService(DiagnosticReport report, string name, string display)
        {
            ServiceRecord r = new ServiceRecord();
            r.Name = name;
            r.DisplayName = display;
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    sc.Refresh();
                    r.Installed = true;
                    r.Status = sc.Status.ToString();
                    r.Running = sc.Status == ServiceControllerStatus.Running;
                }
            }
            catch (InvalidOperationException)
            {
                r.Installed = false;
                r.Status = "NotInstalled";
            }
            catch (Exception ex)
            {
                r.Installed = true;
                r.Status = "Unknown: " + ex.Message;
                Log.Error("Проверка службы " + name, ex);
            }
            report.Services.Add(r);
        }

        public static ServiceRecord GetService(DiagnosticReport report, string name)
        {
            foreach (ServiceRecord r in report.Services)
                if (string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)) return r;
            return null;
        }

        private static void CollectPrinters(DiagnosticReport report)
        {
            try
            {
                List<PrinterRecord> wmi = new List<PrinterRecord>();
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, DriverName, PortName, Default, WorkOffline, PrinterStatus, DetectedErrorState, PrinterState, Shared, Published FROM Win32_Printer"))
                {
                    try
                    {
                        searcher.Options.Timeout = TimeSpan.FromSeconds(6);
                        searcher.Options.ReturnImmediately = true;
                    }
                    catch { }
                    using (ManagementObjectCollection results = searcher.Get())
                    {
                        foreach (ManagementBaseObject obj in results)
                        {
                            using (obj)
                            {
                                PrinterRecord r = new PrinterRecord();
                                r.Name = GetString(obj, "Name");
                                r.DriverName = GetString(obj, "DriverName");
                                r.PortName = GetString(obj, "PortName");
                                r.IsDefault = GetBool(obj, "Default");
                                r.WorkOffline = GetBool(obj, "WorkOffline");
                                r.WmiPrinterStatus = GetInt(obj, "PrinterStatus");
                                r.WmiErrorState = GetInt(obj, "DetectedErrorState");
                                r.StateFlags = GetUInt(obj, "PrinterState");
                                r.Source = "WMI";
                                FinalizePrinter(r);
                                wmi.Add(r);
                            }
                        }
                    }
                }
                report.Printers = wmi;
                report.PrinterSource = "WMI";
            }
            catch (Exception ex)
            {
                Log.Error("Диагностика принтеров через WMI", ex);
                report.PrinterError = "WMI: " + ex.Message;
            }

            if (report.Printers.Count == 0)
            {
                try
                {
                    report.Printers = WinSpoolService.ListPrinters();
                    report.PrinterSource = "Winspool";
                    if (report.PrinterError != null) report.PrinterError = null;
                }
                catch (Exception ex)
                {
                    Log.Error("Диагностика принтеров через Winspool", ex);
                    if (report.PrinterError != null) report.PrinterError += "; Winspool: " + ex.Message;
                    else report.PrinterError = "Winspool: " + ex.Message;
                }
            }
        }

        private static void FinalizePrinter(PrinterRecord r)
        {
            r.IsVirtual = IsVirtualPrinter(r.Name, r.DriverName);
            string t = ((r.Name ?? string.Empty) + " " + (r.DriverName ?? string.Empty)).ToLowerInvariant();
            r.IsTarget = t.Contains("ma2001") || t.Contains("pa2001") || t.Contains("kyocera") || t.Contains("kayocera");
        }

        private static void CollectPnp(DiagnosticReport report)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, PNPDeviceID, ConfigManagerErrorCode, Status, Service FROM Win32_PnPEntity"))
                {
                    try
                    {
                        searcher.Options.Timeout = TimeSpan.FromSeconds(6);
                        searcher.Options.ReturnImmediately = true;
                    }
                    catch { }
                    using (ManagementObjectCollection results = searcher.Get())
                    {
                        foreach (ManagementBaseObject obj in results)
                        {
                            using (obj)
                            {
                                string name = GetString(obj, "Name");
                                string id = GetString(obj, "PNPDeviceID");
                                string combined = (name + " " + id).ToLowerInvariant();
                                bool target = combined.Contains("ma2001") || combined.Contains("vid_0482&pid_0d82");
                                if (!target) continue;
                                PnpDeviceRecord r = new PnpDeviceRecord();
                                r.Name = name;
                                r.InstanceId = id;
                                r.ProblemCode = GetInt(obj, "ConfigManagerErrorCode");
                                r.Status = GetString(obj, "Status");
                                r.Service = GetString(obj, "Service");
                                string up = (id ?? string.Empty).ToUpperInvariant();
                                r.IsScannerInterface = up.Contains("&MI_01") || up.EndsWith("&MI_01") || (r.Service ?? string.Empty).IndexOf("usbscan", StringComparison.OrdinalIgnoreCase) >= 0;
                                report.TargetPnpDevices.Add(r);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Диагностика PnP", ex);
                report.PnpError = ex.Message;
            }
        }

        private static string GetString(ManagementBaseObject o, string key)
        {
            try { object v = o[key]; return v == null ? string.Empty : Convert.ToString(v); } catch { return string.Empty; }
        }

        private static int GetInt(ManagementBaseObject o, string key)
        {
            try { object v = o[key]; return v == null ? 0 : Convert.ToInt32(v); } catch { return 0; }
        }

        private static uint GetUInt(ManagementBaseObject o, string key)
        {
            try { object v = o[key]; return v == null ? 0u : Convert.ToUInt32(v); } catch { return 0u; }
        }

        private static bool GetBool(ManagementBaseObject o, string key)
        {
            try { object v = o[key]; return v != null && Convert.ToBoolean(v); } catch { return false; }
        }

        public static bool IsVirtualPrinter(string name, string driver)
        {
            string t = ((name ?? string.Empty) + " " + (driver ?? string.Empty)).ToLowerInvariant();
            string[] markers = new string[]
            {
                "microsoft print to pdf", "microsoft xps document writer", "xps document writer",
                "pdf24", "anydesk printer", "rudesktop printer", "send to onenote", "onenote",
                "microsoft shared fax", "microsoft print to image", "microsoft print to document"
            };
            foreach (string m in markers) if (t.Contains(m)) return true;
            return false;
        }

        public static string ProblemCodeTitle(int code)
        {
            switch (code)
            {
                case 0: return "работает нормально";
                case 1: return "устройство настроено неправильно";
                case 3: return "драйвер повреждён или требуется перезагрузка";
                case 10: return "устройство не может запуститься";
                case 12: return "недостаточно свободных ресурсов";
                case 18: return "требуется переустановка драйверов";
                case 19: return "не удалось загрузить драйвер";
                case 22: return "устройство отключено";
                case 24: return "устройство отсутствует или не установлено";
                case 28: return "драйвер не установлен";
                case 31: return "Windows не может загрузить драйвер";
                case 32: return "драйвер отключён";
                case 37: return "сбой инициализации драйвера";
                case 39: return "драйвер не загружается: не найден или повреждён usbscan.sys";
                case 43: return "устройство остановлено после ошибки";
                case 45: return "устройство не подключено";
                default: return "код ошибки " + code;
            }
        }

        private static void BuildChecks(DiagnosticReport report)
        {
            report.Checks.Clear();
            DiagnosticCheck scanner = new DiagnosticCheck();
            scanner.Group = "scanner";
            PnpDeviceRecord code39 = null;
            PnpDeviceRecord anyError = null;
            foreach (PnpDeviceRecord p in report.TargetPnpDevices)
            {
                if (p.ProblemCode != 0)
                {
                    if (anyError == null) anyError = p;
                    if (p.ProblemCode == 39 && p.IsScannerInterface && code39 == null) code39 = p;
                }
            }
            if (code39 == null)
            {
                foreach (PnpDeviceRecord p in report.TargetPnpDevices)
                    if (p.ProblemCode == 39) { code39 = p; break; }
            }
            if (code39 != null)
            {
                report.CanFixDriver = true;
                scanner.State = CheckState.Error;
                scanner.Title = "Драйвер сканера не загружается (код 39)";
                scanner.Detail = "Устройство MA2001w найдено, но его интерфейс сканера не работает." +
                    (report.UsbScanFileExists ? " Файл usbscan.sys присутствует, однако драйвер не запустился." : " Системный файл usbscan.sys отсутствует.");
                scanner.Recommendation = "Нажмите «Исправить драйвер». Приложение восстановит подписанный системный файл и перезапустит устройство (потребуются права администратора).";
            }
            else if (report.WiaError != null && report.WiaDevices.Count == 0)
            {
                scanner.State = CheckState.Error;
                scanner.Title = "Служба WIA недоступна";
                scanner.Detail = report.WiaError;
                scanner.Recommendation = "Убедитесь, что служба «Загрузка изображений Windows (WIA)» запущена, затем нажмите «Проверить снова». Если ошибка осталась, перезапустите компьютер.";
            }
            else if (report.WiaDevices.Count > 0)
            {
                scanner.State = CheckState.Ready;
                scanner.Title = "Сканер готов к работе";
                List<string> names = new List<string>();
                foreach (ScannerInfo s in report.WiaDevices) names.Add(s.DisplayName);
                scanner.Detail = string.Join(", ", names.ToArray()) + " · интерфейс WIA";
                scanner.Recommendation = string.Empty;
            }
            else if (anyError != null)
            {
                scanner.State = CheckState.Error;
                scanner.Title = "Сканер обнаружен с ошибкой";
                scanner.Detail = "Код " + anyError.ProblemCode + ": " + ProblemCodeTitle(anyError.ProblemCode) + ".";
                scanner.Recommendation = "Отключите МФУ от USB, перезагрузите компьютер, подключите устройство к другому USB-порту и повторите проверку.";
            }
            else if (report.TargetPnpDevices.Count > 0)
            {
                scanner.State = CheckState.Warning;
                scanner.Title = "WIA не видит сканер";
                scanner.Detail = "Устройство MA2001w присутствует в системе, но среди сканеров WIA не обнаружено.";
                scanner.Recommendation = "Переподключите USB-кабель, включите МФУ и нажмите «Проверить снова».";
            }
            else
            {
                scanner.State = CheckState.Warning;
                scanner.Title = "Сканер не найден";
                scanner.Detail = report.PnpError != null
                    ? "Устройство MA2001w не обнаружено. Дополнительная проверка PnP ограничена: " + report.PnpError
                    : "В системе нет доступного сканера MA2001w (WIA).";
                scanner.Recommendation = "Включите МФУ, подключите его кабелем USB к компьютеру и нажмите «Проверить снова».";
            }
            report.Checks.Add(scanner);

            DiagnosticCheck printer = new DiagnosticCheck();
            printer.Group = "printer";
            List<PrinterRecord> targets = new List<PrinterRecord>();
            foreach (PrinterRecord p in report.Printers) if (p.IsTarget) targets.Add(p);
            if (report.Printers.Count == 0 && report.PrinterError != null)
            {
                printer.State = CheckState.Warning;
                printer.Title = "Не удалось проверить принтер";
                printer.Detail = "Список очередей печати недоступен: " + report.PrinterError;
                printer.Recommendation = "Проверьте службу печати (Spooler) и повторите проверку. На сканирование это не влияет.";
            }
            else if (targets.Count == 0)
            {
                printer.State = CheckState.Warning;
                printer.Title = "Принтер MA2001w не найден";
                printer.Detail = "В системе нет очереди печати Kayocera/Kyocera MA2001w. Найдено принтеров: " + report.Printers.Count + ".";
                printer.Recommendation = "Если печать не требуется, это не мешает сканированию. Для печати установите драйвер Kyocera MA2001w.";
            }
            else
            {
                PrinterRecord bad = null;
                bool anyWarn = false;
                string warnText = string.Empty;
                foreach (PrinterRecord p in targets)
                {
                    string[] problems = PrinterProblems(p);
                    if (HasPrinterError(p)) { bad = p; break; }
                    if (problems.Length > 0) { anyWarn = true; warnText = string.Join("; ", problems); }
                }
                if (bad != null)
                {
                    printer.State = CheckState.Error;
                    printer.Title = "Принтер сообщает об ошибке";
                    string[] problems = PrinterProblems(bad);
                    printer.Detail = bad.Name + ": " + (problems.Length > 0 ? string.Join("; ", problems) : "требуется вмешательство");
                    printer.Recommendation = PrinterRecommendation(bad);
                }
                else if (anyWarn)
                {
                    printer.State = CheckState.Warning;
                    printer.Title = "Принтер требует внимания";
                    printer.Detail = warnText;
                    printer.Recommendation = "Проверьте бумагу, тонер и состояние экрана МФУ. Сканирование при этом доступно.";
                }
                else
                {
                    printer.State = CheckState.Ready;
                    printer.Title = "Принтер готов к печати";
                    printer.Detail = targets[0].Name + " · " + PrinterStateTitle(targets[0]);
                    printer.Recommendation = string.Empty;
                }
            }
            report.Checks.Add(printer);

            DiagnosticCheck services = new DiagnosticCheck();
            services.Group = "services";
            ServiceRecord spool = GetService(report, "spooler");
            ServiceRecord wia = GetService(report, "stisvc");
            bool spoolOk = spool != null && spool.Running;
            bool wiaOk = wia != null && wia.Running;
            if (spoolOk && wiaOk)
            {
                services.State = CheckState.Ready;
                services.Title = "Системные службы работают";
                services.Detail = "Spooler: работает · WIA (stisvc): работает" +
                    (report.UsbScanFileExists ? (report.UsbScanSignedByMicrosoft ? " · usbscan.sys: подписан Microsoft" : " · usbscan.sys: файл на месте") : " · usbscan.sys: файл не найден");
                services.Recommendation = string.Empty;
            }
            else
            {
                services.State = CheckState.Error;
                services.Title = "Есть остановленные службы";
                List<string> parts = new List<string>();
                if (!spoolOk) parts.Add("Spooler: " + (spool == null ? "нет данных" : ServiceStatusTitle(spool)));
                if (!wiaOk) parts.Add("WIA (stisvc): " + (wia == null ? "нет данных" : ServiceStatusTitle(wia)));
                services.Detail = string.Join(" · ", parts.ToArray());
                services.Recommendation = "Запустите службы в разделе «Службы Windows» (services.msc) или перезапустите компьютер. Для работы приложения права администратора не требуются.";
            }
            report.Checks.Add(services);

            int errors = 0, warnings = 0;
            foreach (DiagnosticCheck c in report.Checks)
            {
                if (c.State == CheckState.Error) errors++;
                else if (c.State == CheckState.Warning) warnings++;
            }
            if (errors > 0)
            {
                report.SummaryState = CheckState.Error;
                report.SummaryTitle = errors == 1 ? "Обнаружена одна неполадка" : "Обнаружено неполадок: " + errors;
                report.SummaryDetail = warnings > 0 ? ("Дополнительно замечаний: " + warnings + ". Используйте рекомендации ниже.") : "Используйте рекомендации ниже, чтобы восстановить работу.";
            }
            else if (warnings > 0)
            {
                report.SummaryState = CheckState.Warning;
                report.SummaryTitle = warnings == 1 ? "Есть одно замечание" : "Есть замечания: " + warnings;
                report.SummaryDetail = "Критических ошибок не найдено. Проверьте детали ниже.";
            }
            else
            {
                report.SummaryState = CheckState.Ready;
                report.SummaryTitle = "Оборудование готово к работе";
                report.SummaryDetail = "Сканер, принтер и системные службы работают штатно.";
            }
        }

        public static string ServiceStatusTitle(ServiceRecord r)
        {
            if (r == null) return "нет данных";
            if (!r.Installed) return "не установлена";
            if (r.Running) return "работает";
            if (r.Status == "Stopped") return "остановлена";
            if (r.Status.StartsWith("Unknown", StringComparison.Ordinal)) return "состояние неизвестно";
            return r.Status;
        }

        public static string[] PrinterProblems(PrinterRecord p)
        {
            List<string> list = new List<string>();
            if (p == null) return list.ToArray();
            if (p.WorkOffline) AddUnique(list, "принтер работает автономно (offline)");
            if ((p.StateFlags & StatusOffline) != 0) AddUnique(list, "нет связи с принтером");
            if ((p.StateFlags & StatusPaperJam) != 0) AddUnique(list, "замятие бумаги");
            if ((p.StateFlags & StatusPaperOut) != 0) AddUnique(list, "закончилась бумага");
            if ((p.StateFlags & StatusManualFeed) != 0) AddUnique(list, "требуется ручная подача бумаги");
            if ((p.StateFlags & StatusPaperProblem) != 0) AddUnique(list, "проблема с бумагой");
            if ((p.StateFlags & StatusDoorOpen) != 0) AddUnique(list, "открыта крышка");
            if ((p.StateFlags & StatusNoToner) != 0) AddUnique(list, "закончился тонер");
            else if ((p.StateFlags & StatusTonerLow) != 0) AddUnique(list, "низкий уровень тонера");
            if ((p.StateFlags & StatusOutputBinFull) != 0) AddUnique(list, "переполнен лоток вывода");
            if ((p.StateFlags & StatusPaused) != 0) AddUnique(list, "печать приостановлена");
            if ((p.StateFlags & StatusError) != 0) AddUnique(list, "ошибка принтера");
            if ((p.StateFlags & StatusNotAvailable) != 0) AddUnique(list, "принтер недоступен");
            if ((p.StateFlags & StatusPendingDeletion) != 0) AddUnique(list, "очередь удаляется");
            if ((p.StateFlags & StatusPagePunt) != 0) AddUnique(list, "страница не может быть напечатана");
            if ((p.StateFlags & StatusUserIntervention) != 0) AddUnique(list, "требуется вмешательство пользователя");
            if ((p.StateFlags & StatusOutOfMemory) != 0) AddUnique(list, "недостаточно памяти принтера");
            if ((p.StateFlags & StatusServerUnknown) != 0) AddUnique(list, "сервер печати недоступен");
            if (p.WmiPrinterStatus == 7) AddUnique(list, "принтер работает автономно (offline)");
            if (p.WmiPrinterStatus == 9) AddUnique(list, "ошибка принтера");
            if (p.WmiPrinterStatus == 11) AddUnique(list, "принтер недоступен");
            if (p.WmiPrinterStatus == 19) AddUnique(list, "требуется вмешательство пользователя");
            if (p.WmiErrorState == 3) AddUnique(list, "заканчивается бумага");
            if (p.WmiErrorState == 4) AddUnique(list, "закончилась бумага");
            if (p.WmiErrorState == 5) AddUnique(list, "низкий уровень тонера");
            if (p.WmiErrorState == 6) AddUnique(list, "закончился тонер");
            if (p.WmiErrorState == 7) AddUnique(list, "открыта крышка");
            if (p.WmiErrorState == 8) AddUnique(list, "замятие бумаги");
            if (p.WmiErrorState == 9) AddUnique(list, "принтер работает автономно (offline)");
            if (p.WmiErrorState == 10) AddUnique(list, "требуется обслуживание принтера");
            if (p.WmiErrorState == 13) AddUnique(list, "невозможно напечатать страницу");
            if (p.WmiErrorState == 14) AddUnique(list, "требуется вмешательство пользователя");
            if (p.WmiErrorState == 15) AddUnique(list, "недостаточно памяти принтера");
            if (p.WmiErrorState == 17) AddUnique(list, "сервер печати неизвестен");
            return list.ToArray();
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (!list.Contains(value)) list.Add(value);
        }

        public static bool HasPrinterError(PrinterRecord p)
        {
            if (p == null) return false;
            uint mask = StatusError | StatusPaperJam | StatusPaperOut | StatusPaperProblem | StatusOffline | StatusNotAvailable |
                StatusNoToner | StatusDoorOpen | StatusPendingDeletion | StatusOutOfMemory | StatusUserIntervention | StatusServerUnknown;
            if ((p.StateFlags & mask) != 0) return true;
            if (p.WorkOffline) return true;
            if (p.WmiPrinterStatus == 7 || p.WmiPrinterStatus == 9 || p.WmiPrinterStatus == 11 || p.WmiPrinterStatus == 19) return true;
            int e = p.WmiErrorState;
            return e == 4 || e == 6 || e == 7 || e == 8 || e == 9 || e == 10 || e == 13 || e == 14 || e == 15 || e == 17;
        }

        private static string PrinterRecommendation(PrinterRecord p)
        {
            if (p == null) return string.Empty;
            if ((p.StateFlags & StatusPaperJam) != 0 || p.WmiErrorState == 8) return "Откройте переднюю крышку МФУ, аккуратно удалите замятую бумагу и закройте крышку.";
            if ((p.StateFlags & StatusPaperOut) != 0 || p.WmiErrorState == 4) return "Загрузите бумагу в лоток и нажмите кнопку старта на МФУ.";
            if ((p.StateFlags & StatusDoorOpen) != 0 || p.WmiErrorState == 7) return "Плотно закройте переднюю или боковую крышку МФУ.";
            if ((p.StateFlags & StatusNoToner) != 0 || p.WmiErrorState == 6) return "Замените тонер-картридж.";
            if (p.WorkOffline || (p.StateFlags & StatusOffline) != 0 || p.WmiPrinterStatus == 7 || p.WmiErrorState == 9)
                return "Проверьте кабель питания и USB/сеть, включите МФУ и снимите режим «Автономно» в очереди печати.";
            return "Проверьте сообщение на экране МФУ, устраните причину и нажмите «Проверить снова».";
        }

        public static string PrinterStateTitle(PrinterRecord p)
        {
            if (p == null) return "нет данных";
            if (p.WmiPrinterStatus == 3) return "готов";
            if (p.WmiPrinterStatus == 4) return "печатает";
            if (p.WmiPrinterStatus == 5) return "прогрев";
            if (p.WmiPrinterStatus == 6) return "печать остановлена";
            if (p.WmiPrinterStatus == 8) return "пауза";
            if (p.WmiPrinterStatus == 10) return "занят";
            if (p.WmiPrinterStatus == 12) return "ожидает";
            if (p.WmiPrinterStatus == 13) return "обработка задания";
            if (p.WmiPrinterStatus == 14) return "инициализация";
            if (p.WmiPrinterStatus == 15) return "энергосбережение";
            if ((p.StateFlags & StatusPrinting) != 0) return "печатает";
            if ((p.StateFlags & StatusBusy) != 0) return "занят";
            if ((p.StateFlags & StatusWarmup) != 0) return "прогрев";
            if ((p.StateFlags & StatusIoActive) != 0) return "обмен данными";
            return "готов";
        }

        public static string BuildTextReport(DiagnosticReport r)
        {
            if (r == null) return string.Empty;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("AI Soft Scan " + AppInfo.Version + " — отчёт о проверке оборудования");
            sb.AppendLine("Дата: " + r.CheckedAt.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Система: " + r.OsName);
            sb.AppendLine("Итог: " + r.SummaryTitle + ". " + r.SummaryDetail);
            sb.AppendLine();
            foreach (DiagnosticCheck c in r.Checks)
            {
                sb.AppendLine("[" + StateTitle(c.State).ToUpperInvariant() + "] " + c.Title);
                if (!string.IsNullOrEmpty(c.Detail)) sb.AppendLine("  " + c.Detail);
                if (!string.IsNullOrEmpty(c.Recommendation)) sb.AppendLine("  Рекомендация: " + c.Recommendation);
            }
            sb.AppendLine();
            sb.AppendLine("Сканеры WIA:");
            if (r.WiaDevices.Count == 0) sb.AppendLine("  — не найдены" + (r.WiaError != null ? " (" + r.WiaError + ")" : string.Empty));
            foreach (ScannerInfo s in r.WiaDevices) sb.AppendLine("  • " + s.DisplayName + " | " + s.Id);
            sb.AppendLine();
            sb.AppendLine("Очереди печати (" + r.PrinterSource + "):");
            if (r.Printers.Count == 0) sb.AppendLine("  — нет данных" + (r.PrinterError != null ? " (" + r.PrinterError + ")" : string.Empty));
            foreach (PrinterRecord p in r.Printers)
                sb.AppendLine("  " + (p.IsTarget ? "★ " : "• ") + p.Name + (p.IsDefault ? " [по умолчанию]" : string.Empty) + " | " + p.DriverName + " | " + PrinterStateTitle(p));
            sb.AppendLine();
            sb.AppendLine("Устройства MA2001w в PnP:");
            if (r.TargetPnpDevices.Count == 0) sb.AppendLine("  — не найдены" + (r.PnpError != null ? " (" + r.PnpError + ")" : string.Empty));
            foreach (PnpDeviceRecord p in r.TargetPnpDevices)
                sb.AppendLine("  • " + p.Name + " | " + p.InstanceId + " | код " + p.ProblemCode + " | " + p.Status);
            sb.AppendLine();
            sb.AppendLine("Службы:");
            foreach (ServiceRecord s in r.Services) sb.AppendLine("  • " + s.DisplayName + " (" + s.Name + "): " + ServiceStatusTitle(s));
            sb.AppendLine("usbscan.sys: " + (r.UsbScanFileExists ? (r.UsbScanSignedByMicrosoft ? "найден, подписан Microsoft" : "найден") : "не найден"));
            return sb.ToString();
        }

        public static string StateTitle(CheckState state)
        {
            switch (state)
            {
                case CheckState.Ready: return "Готово";
                case CheckState.Warning: return "Замечание";
                case CheckState.Error: return "Ошибка";
                default: return "Информация";
            }
        }
    }

    public static class WinSpoolService
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private class PRINTER_INFO_2
        {
            public string pServerName;
            public string pPrinterName;
            public string pShareName;
            public string pPortName;
            public string pDriverName;
            public string pComment;
            public string pLocation;
            public IntPtr pDevMode;
            public string pSepFile;
            public string pPrintProcessor;
            public string pDatatype;
            public string pParameters;
            public IntPtr pSecurityDescriptor;
            public uint Attributes;
            public uint Priority;
            public uint DefaultPriority;
            public uint StartTime;
            public uint UntilTime;
            public uint Status;
            public uint cJobs;
            public uint AveragePPM;
        }

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumPrinters(uint flags, string name, uint level, IntPtr printerInfo, uint bufferSize, out uint needed, out uint returned);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetDefaultPrinter(StringBuilder buffer, ref int size);

        public static List<PrinterRecord> ListPrinters()
        {
            const uint PRINTER_ENUM_LOCAL = 2;
            const uint PRINTER_ENUM_CONNECTIONS = 4;
            List<PrinterRecord> list = new List<PrinterRecord>();
            uint needed = 0, returned = 0;
            EnumPrinters(PRINTER_ENUM_LOCAL | PRINTER_ENUM_CONNECTIONS, null, 2, IntPtr.Zero, 0, out needed, out returned);
            if (needed == 0) return list;
            IntPtr buffer = Marshal.AllocHGlobal((int)needed);
            try
            {
                if (!EnumPrinters(PRINTER_ENUM_LOCAL | PRINTER_ENUM_CONNECTIONS, null, 2, buffer, needed, out needed, out returned))
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new System.ComponentModel.Win32Exception(err, "EnumPrinters: " + new System.ComponentModel.Win32Exception(err).Message);
                }
                int size = Marshal.SizeOf(typeof(PRINTER_INFO_2));
                string defaultName = GetDefault();
                for (int i = 0; i < returned; i++)
                {
                    IntPtr ptr = IntPtr.Add(buffer, i * size);
                    PRINTER_INFO_2 info = (PRINTER_INFO_2)Marshal.PtrToStructure(ptr, typeof(PRINTER_INFO_2));
                    PrinterRecord r = new PrinterRecord();
                    r.Name = info.pPrinterName ?? string.Empty;
                    r.DriverName = info.pDriverName ?? string.Empty;
                    r.PortName = info.pPortName ?? string.Empty;
                    r.IsDefault = !string.IsNullOrEmpty(defaultName) && string.Equals(defaultName, r.Name, StringComparison.OrdinalIgnoreCase);
                    r.StateFlags = info.Status;
                    r.Source = "Winspool";
                    r.IsVirtual = DiagnosticsService.IsVirtualPrinter(r.Name, r.DriverName);
                    string t = (r.Name + " " + r.DriverName).ToLowerInvariant();
                    r.IsTarget = t.Contains("ma2001") || t.Contains("pa2001") || t.Contains("kyocera") || t.Contains("kayocera");
                    list.Add(r);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return list;
        }

        private static string GetDefault()
        {
            try
            {
                int size = 260;
                StringBuilder sb = new StringBuilder(size);
                if (GetDefaultPrinter(sb, ref size)) return sb.ToString();
            }
            catch { }
            return string.Empty;
        }
    }
}
