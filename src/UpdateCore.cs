using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace AISoftScan.Updates
{
    [DataContract]
    public sealed class UpdateInstallerInfo
    {
        [DataMember(Name = "url", Order = 1)] public string Url { get; set; }
        [DataMember(Name = "sha256", Order = 2)] public string Sha256 { get; set; }
        [DataMember(Name = "size", Order = 3)] public long Size { get; set; }
    }

    [DataContract]
    public sealed class UpdateManifest
    {
        [DataMember(Name = "schemaVersion", Order = 1)] public int SchemaVersion { get; set; }
        [DataMember(Name = "channel", Order = 2)] public string Channel { get; set; }
        [DataMember(Name = "version", Order = 3)] public string Version { get; set; }
        [DataMember(Name = "publishedAt", Order = 4)] public string PublishedAt { get; set; }
        [DataMember(Name = "mandatory", Order = 5)] public bool Mandatory { get; set; }
        [DataMember(Name = "minSupportedVersion", Order = 6)] public string MinSupportedVersion { get; set; }
        [DataMember(Name = "installer", Order = 7)] public UpdateInstallerInfo Installer { get; set; }
        [DataMember(Name = "releaseNotes", Order = 8)] public string[] ReleaseNotes { get; set; }
    }

    [DataContract]
    public sealed class UpdaterState
    {
        [DataMember(Name = "token", Order = 1)] public string Token { get; set; }
        [DataMember(Name = "parentPid", Order = 2)] public int ParentPid { get; set; }
        [DataMember(Name = "fromVersion", Order = 3)] public string FromVersion { get; set; }
        [DataMember(Name = "toVersion", Order = 4)] public string ToVersion { get; set; }
        [DataMember(Name = "installDir", Order = 5)] public string InstallDir { get; set; }
        [DataMember(Name = "appExeName", Order = 6)] public string AppExeName { get; set; }
        [DataMember(Name = "installerPath", Order = 7)] public string InstallerPath { get; set; }
        [DataMember(Name = "installerSha256", Order = 8)] public string InstallerSha256 { get; set; }
        [DataMember(Name = "previousVersion", Order = 9)] public string PreviousVersion { get; set; }
        [DataMember(Name = "previousInstallerPath", Order = 10)] public string PreviousInstallerPath { get; set; }
        [DataMember(Name = "previousInstallerSha256", Order = 11)] public string PreviousInstallerSha256 { get; set; }
        [DataMember(Name = "healthTimeoutSeconds", Order = 12)] public int HealthTimeoutSeconds { get; set; }
        [DataMember(Name = "createdUtc", Order = 13)] public string CreatedUtc { get; set; }
    }

    [DataContract]
    public sealed class UpdaterResult
    {
        [DataMember(Name = "token", Order = 1)] public string Token { get; set; }
        [DataMember(Name = "status", Order = 2)] public string Status { get; set; }
        [DataMember(Name = "fromVersion", Order = 3)] public string FromVersion { get; set; }
        [DataMember(Name = "toVersion", Order = 4)] public string ToVersion { get; set; }
        [DataMember(Name = "message", Order = 5)] public string Message { get; set; }
        [DataMember(Name = "finishedUtc", Order = 6)] public string FinishedUtc { get; set; }
    }

    [DataContract]
    public sealed class InstallRecord
    {
        [DataMember(Name = "version", Order = 1)] public string Version { get; set; }
        [DataMember(Name = "channel", Order = 2)] public string Channel { get; set; }
        [DataMember(Name = "appExe", Order = 3)] public string AppExe { get; set; }
        [DataMember(Name = "updaterExe", Order = 4)] public string UpdaterExe { get; set; }
        [DataMember(Name = "installDir", Order = 5)] public string InstallDir { get; set; }
        [DataMember(Name = "installedUtc", Order = 6)] public string InstalledUtc { get; set; }
        [DataMember(Name = "machineWide", Order = 7)] public bool MachineWide { get; set; }
    }

    public enum UpdateCheckStatus
    {
        UpdateAvailable,
        UpToDate,
        NotConfigured,
        InvalidFeed,
        SignatureInvalid,
        NetworkError
    }

    public sealed class UpdateCheckResult
    {
        public UpdateCheckStatus Status;
        public UpdateManifest Manifest;
        public string Message = string.Empty;
        public bool IsMandatory = false;
        public string CurrentVersion = string.Empty;
    }

    public sealed class UpdateVersion : IComparable<UpdateVersion>
    {
        public int Major;
        public int Minor;
        public int Patch;

        public static UpdateVersion Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new FormatException("Пустая версия.");
            string s = text.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int plus = s.IndexOf('+');
            if (plus >= 0) s = s.Substring(0, plus);
            int dash = s.IndexOf('-');
            if (dash >= 0) s = s.Substring(0, dash);
            string[] parts = s.Split('.');
            if (parts.Length != 3) throw new FormatException("Версия должна иметь вид MAJOR.MINOR.PATCH: " + text);
            UpdateVersion v = new UpdateVersion();
            v.Major = ParsePart(parts[0], text);
            v.Minor = ParsePart(parts[1], text);
            v.Patch = ParsePart(parts[2], text);
            return v;
        }

        private static int ParsePart(string part, string original)
        {
            int n;
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out n) || n < 0)
                throw new FormatException("Некорректная версия: " + original);
            return n;
        }

        public int CompareTo(UpdateVersion other)
        {
            if (other == null) return 1;
            int c = Major.CompareTo(other.Major);
            if (c != 0) return c;
            c = Minor.CompareTo(other.Minor);
            if (c != 0) return c;
            return Patch.CompareTo(other.Patch);
        }

        public override string ToString()
        {
            return Major.ToString(CultureInfo.InvariantCulture) + "." + Minor.ToString(CultureInfo.InvariantCulture) + "." + Patch.ToString(CultureInfo.InvariantCulture);
        }
    }

    public static class UpdateVersionUtil
    {
        public static int Compare(string a, string b)
        {
            return UpdateVersion.Parse(a).CompareTo(UpdateVersion.Parse(b));
        }

        public static bool IsNewer(string candidate, string current)
        {
            try { return Compare(candidate, current) > 0; }
            catch { return false; }
        }

        public static bool IsValid(string text)
        {
            try { UpdateVersion.Parse(text); return true; }
            catch { return false; }
        }
    }

    public static class UpdateJson
    {
        public static string Serialize<T>(T value)
        {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream())
            {
                ser.WriteObject(ms, value);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static T Deserialize<T>(byte[] utf8)
        {
            if (utf8 == null) throw new ArgumentNullException("utf8");
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream(utf8))
            {
                return (T)ser.ReadObject(ms);
            }
        }

        public static T Deserialize<T>(string json)
        {
            return Deserialize<T>(Encoding.UTF8.GetBytes(json ?? string.Empty));
        }
    }

    public static class UpdateSecurity
    {
        public const string PublicKeyResourceName = "AISoftScan.UpdatePublicKey.xml";
        public const string SignatureAlgorithm = "RSASSA-PKCS1-v1_5 / SHA-256";

        public static string LoadEmbeddedPublicKeyXml()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(PublicKeyResourceName))
            {
                if (stream == null) throw new InvalidOperationException("Встроенный открытый ключ обновлений не найден.");
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        public static bool Verify(byte[] data, byte[] signature, string publicKeyXml)
        {
            if (data == null || signature == null || signature.Length == 0 || string.IsNullOrWhiteSpace(publicKeyXml)) return false;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                try
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(publicKeyXml);
                    return rsa.VerifyData(data, "SHA256", signature);
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool VerifyWithEmbeddedKey(byte[] data, byte[] signature)
        {
            return Verify(data, signature, LoadEmbeddedPublicKeyXml());
        }

        public static bool VerifyWithEmbeddedKey(byte[] data, string base64Signature)
        {
            try
            {
                byte[] sig = Convert.FromBase64String((base64Signature ?? string.Empty).Trim());
                return VerifyWithEmbeddedKey(data, sig);
            }
            catch { return false; }
        }
    }

    public static class UpdateHash
    {
        public static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(data ?? new byte[0]));
            }
        }

        public static string Sha256File(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                return ToHex(sha.ComputeHash(fs));
            }
        }

        public static string ToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static bool EqualsHex(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class UpdateEvaluator
    {
        public static UpdateCheckResult Evaluate(UpdateManifest manifest, string currentVersion, string expectedChannel, byte[] rawManifestBytes, byte[] signatureBytes)
        {
            UpdateCheckResult result = new UpdateCheckResult();
            result.CurrentVersion = currentVersion;
            if (signatureBytes == null || signatureBytes.Length == 0)
            {
                result.Status = UpdateCheckStatus.SignatureInvalid;
                result.Message = "Манифест не имеет электронной подписи.";
                return result;
            }
            if (!UpdateSecurity.VerifyWithEmbeddedKey(rawManifestBytes, signatureBytes))
            {
                result.Status = UpdateCheckStatus.SignatureInvalid;
                result.Message = "Подпись манифеста недействительна. Обновление отклонено.";
                return result;
            }
            if (manifest == null || manifest.Installer == null)
            {
                result.Status = UpdateCheckStatus.InvalidFeed;
                result.Message = "Манифест обновления неполный.";
                return result;
            }
            if (manifest.SchemaVersion != 1)
            {
                result.Status = UpdateCheckStatus.InvalidFeed;
                result.Message = "Эта версия приложения не поддерживает формат манифеста " + manifest.SchemaVersion + ".";
                return result;
            }
            if (!string.Equals(manifest.Channel, expectedChannel, StringComparison.OrdinalIgnoreCase))
            {
                result.Status = UpdateCheckStatus.InvalidFeed;
                result.Message = "Манифест относится к другому каналу обновлений.";
                return result;
            }
            if (!UpdateVersionUtil.IsValid(manifest.Version) || !UpdateVersionUtil.IsValid(currentVersion))
            {
                result.Status = UpdateCheckStatus.InvalidFeed;
                result.Message = "В манифесте указана некорректная версия.";
                return result;
            }
            if (string.IsNullOrWhiteSpace(manifest.Installer.Url) || string.IsNullOrWhiteSpace(manifest.Installer.Sha256) || manifest.Installer.Sha256.Length != 64)
            {
                result.Status = UpdateCheckStatus.InvalidFeed;
                result.Message = "В манифесте отсутствуют данные установщика или SHA-256.";
                return result;
            }
            result.Manifest = manifest;
            if (UpdateVersionUtil.Compare(manifest.Version, currentVersion) <= 0)
            {
                result.Status = UpdateCheckStatus.UpToDate;
                result.Message = "У вас установлена актуальная версия " + currentVersion + ".";
                return result;
            }
            bool mandatory = manifest.Mandatory;
            if (!string.IsNullOrWhiteSpace(manifest.MinSupportedVersion))
            {
                if (!UpdateVersionUtil.IsValid(manifest.MinSupportedVersion))
                {
                    result.Status = UpdateCheckStatus.InvalidFeed;
                    result.Message = "Некорректное поле minSupportedVersion.";
                    return result;
                }
                if (UpdateVersionUtil.Compare(currentVersion, manifest.MinSupportedVersion) < 0) mandatory = true;
            }
            result.IsMandatory = mandatory;
            result.Status = UpdateCheckStatus.UpdateAvailable;
            result.Message = "Доступна версия " + manifest.Version + ".";
            return result;
        }
    }

    public static class UpdatePaths
    {
        public static string UpdatesDirectory(string localDataRoot) { return Path.Combine(localDataRoot, "updates"); }
        public static string StateFile(string localDataRoot) { return Path.Combine(UpdatesDirectory(localDataRoot), "update-state.json"); }
        public static string ResultFile(string localDataRoot) { return Path.Combine(UpdatesDirectory(localDataRoot), "update-result.json"); }
        public static string RunnerDirectory(string localDataRoot) { return Path.Combine(UpdatesDirectory(localDataRoot), "runner"); }
        public static string HealthDirectory(string localDataRoot) { return Path.Combine(UpdatesDirectory(localDataRoot), "health"); }
        public static string HealthFile(string localDataRoot, string token) { return Path.Combine(HealthDirectory(localDataRoot), token + ".ok"); }
        public static string DownloadDirectory(string localDataRoot, string version) { return Path.Combine(UpdatesDirectory(localDataRoot), "downloads", version); }
        public static string CacheDirectory(string localDataRoot) { return Path.Combine(UpdatesDirectory(localDataRoot), "cache"); }
        public static string LogFile(string localDataRoot) { return Path.Combine(UpdatesDirectory(localDataRoot), "update.log"); }
    }
}
