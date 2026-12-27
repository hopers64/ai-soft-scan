using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Xml.Serialization;

namespace AISoftScan
{
    public static class AppInfo
    {
        public const string ProductName = "AI Soft Scan";
        public static string Version { get { return BuildInfo.Version; } }
        public static string Channel { get { return BuildInfo.Channel; } }
        public const string Author = "Колычев А.А.";
        public static string Company { get { return BuildInfo.Publisher; } }
        public const string TargetDevice = "Kayocera MA2001w";
    }

    public static class AppPaths
    {
        public static string ApplicationDirectory
        {
            get { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); }
        }

        public static bool IsPortable
        {
            get
            {
                try { return File.Exists(Path.Combine(ApplicationDirectory, "portable.flag")); }
                catch { return false; }
            }
        }

        public static string PortableDataDirectory
        {
            get { return Path.Combine(ApplicationDirectory, "AISoftScanData"); }
        }

        private static string TestRoot
        {
            get
            {
                string v = Environment.GetEnvironmentVariable("AISOFT_SCAN_TEST_ROOT");
                return string.IsNullOrWhiteSpace(v) ? null : v;
            }
        }

        public static string SettingsDirectory
        {
            get
            {
                if (TestRoot != null) return TestRoot;
                if (IsPortable) return Path.Combine(PortableDataDirectory, "Roaming");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AISoft", "Scan");
            }
        }

        public static string LocalDataDirectory
        {
            get
            {
                if (TestRoot != null) return TestRoot;
                if (IsPortable) return Path.Combine(PortableDataDirectory, "Local");
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AISoft", "Scan");
            }
        }

        public static string SettingsFile { get { return Path.Combine(SettingsDirectory, "settings.xml"); } }
        public static string LogDirectory { get { return Path.Combine(LocalDataDirectory, "logs"); } }
        public static string TempDirectory { get { return Path.Combine(LocalDataDirectory, "tmp"); } }
        public static string RepairDirectory { get { return Path.Combine(LocalDataDirectory, "repair"); } }

        public static void EnsureDirectory(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && !Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }

    public static class Log
    {
        private static readonly object Sync = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Sync)
                {
                    AppPaths.EnsureDirectory(AppPaths.LogDirectory);
                    string path = Path.Combine(AppPaths.LogDirectory, "app.log");
                    try
                    {
                        FileInfo fi = new FileInfo(path);
                        if (fi.Exists && fi.Length > 1024 * 1024)
                        {
                            string old = path + ".old";
                            if (File.Exists(old)) File.Delete(old);
                            File.Move(path, old);
                        }
                    }
                    catch { }
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + message + Environment.NewLine;
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
            }
            catch { }
        }

        public static void Error(string context, Exception ex)
        {
            if (ex == null)
            {
                Write("ERROR " + context);
                return;
            }
            Write("ERROR " + context + ": " + ex.GetType().Name + ": " + ex.Message + Environment.NewLine + ex.StackTrace);
        }
    }

    public sealed class AppSettings
    {
        public int Dpi = 300;
        public string ColorMode = "Color";
        public string PaperId = "A4";
        public bool Landscape = false;
        public string ExportFormat = "Pdf";
        public string LastFolder = string.Empty;
        public string LastDeviceId = string.Empty;
        public bool WindowMaximized = false;
        public double WindowWidth = 1400;
        public double WindowHeight = 900;
        public bool AutoCheckUpdates = true;
        public string UpdateFeedUrl = string.Empty;
        public string SkippedUpdateVersion = string.Empty;
        public string LastUpdateCheckUtc = string.Empty;
        public string Theme = "Light";
        public bool OpenFolderAfterSave = false;
        public bool BackgroundUpdateCheck = false;
        public string PreferredPrinter = string.Empty;

        [XmlIgnore]
        public string DefaultFolder
        {
            get
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrWhiteSpace(docs)) docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(docs, "AI Soft Scan");
            }
        }

        public void Normalize()
        {
            if (Dpi != 200 && Dpi != 300 && Dpi != 400 && Dpi != 600) Dpi = 300;
            ScanColorMode mode;
            if (!Enum.TryParse<ScanColorMode>(ColorMode, true, out mode)) mode = ScanColorMode.Color;
            if (!Enum.IsDefined(typeof(ScanColorMode), mode)) mode = ScanColorMode.Color;
            ColorMode = mode.ToString();
            PaperId = PaperFormat.Get(PaperId).Id;
            ExportFormat parsedFormat;
            if (!Enum.TryParse<global::AISoftScan.ExportFormat>(ExportFormat, true, out parsedFormat) || !Enum.IsDefined(typeof(global::AISoftScan.ExportFormat), parsedFormat)) parsedFormat = global::AISoftScan.ExportFormat.Pdf;
            ExportFormat = parsedFormat.ToString();
            if (string.IsNullOrWhiteSpace(LastFolder)) LastFolder = DefaultFolder;
            try { LastFolder = Environment.ExpandEnvironmentVariables(LastFolder.Trim()); } catch { LastFolder = DefaultFolder; }
            if (double.IsNaN(WindowWidth) || WindowWidth < 1100 || WindowWidth > 10000) WindowWidth = 1400;
            if (double.IsNaN(WindowHeight) || WindowHeight < 700 || WindowHeight > 10000) WindowHeight = 900;
            if (LastDeviceId == null) LastDeviceId = string.Empty;
            if (UpdateFeedUrl == null) UpdateFeedUrl = string.Empty;
            if (SkippedUpdateVersion == null) SkippedUpdateVersion = string.Empty;
            if (LastUpdateCheckUtc == null) LastUpdateCheckUtc = string.Empty;
            if (Theme != "Light" && Theme != "Dark" && Theme != "System") Theme = "Light";
            if (PreferredPrinter == null) PreferredPrinter = string.Empty;
        }

        public ScanSettings GetScanSettings()
        {
            ScanSettings s = new ScanSettings();
            s.Dpi = Dpi;
            ScanColorMode mode;
            if (!Enum.TryParse<ScanColorMode>(ColorMode, true, out mode)) mode = ScanColorMode.Color;
            s.ColorMode = mode;
            s.PaperId = PaperId;
            s.Landscape = Landscape;
            s.Normalize();
            return s;
        }

        public void ApplyScanSettings(ScanSettings s)
        {
            if (s == null) return;
            Dpi = s.Dpi;
            ColorMode = s.ColorMode.ToString();
            PaperId = s.PaperId;
            Landscape = s.Landscape;
            Normalize();
        }
    }

    public static class SettingsStore
    {
        public static AppSettings Load()
        {
            AppSettings settings = null;
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                    using (FileStream fs = new FileStream(AppPaths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        settings = (AppSettings)serializer.Deserialize(fs);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Не удалось прочитать настройки, используются значения по умолчанию", ex);
                settings = null;
            }
            if (settings == null) settings = new AppSettings();
            settings.Normalize();
            return settings;
        }

        public static bool Save(AppSettings settings)
        {
            if (settings == null) return false;
            try
            {
                settings.Normalize();
                AppPaths.EnsureDirectory(AppPaths.SettingsDirectory);
                string temp = AppPaths.SettingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    serializer.Serialize(fs, settings);
                    fs.Flush(true);
                }
                if (File.Exists(AppPaths.SettingsFile))
                {
                    try
                    {
                        File.Replace(temp, AppPaths.SettingsFile, null);
                    }
                    catch
                    {
                        File.Copy(temp, AppPaths.SettingsFile, true);
                        File.Delete(temp);
                    }
                }
                else
                {
                    File.Move(temp, AppPaths.SettingsFile);
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Не удалось сохранить настройки", ex);
                return false;
            }
        }

        public static bool Export(AppSettings settings, string path)
        {
            try
            {
                if (settings == null || string.IsNullOrWhiteSpace(path)) return false;
                settings.Normalize();
                XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    serializer.Serialize(fs, settings); fs.Flush(true);
                }
                return true;
            }
            catch (Exception ex) { Log.Error("Не удалось экспортировать настройки", ex); return false; }
        }

        public static AppSettings Import(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
                XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    AppSettings s = (AppSettings)serializer.Deserialize(fs);
                    if (s == null) return null;
                    s.Normalize(); return s;
                }
            }
            catch (Exception ex) { Log.Error("Не удалось импортировать настройки", ex); return null; }
        }
    }
}
