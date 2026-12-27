using System;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AISoftScan.Updates;

namespace AISoftScan
{
    public sealed class UpdateException : Exception
    {
        public UpdateException(string message) : base(message) { }
        public UpdateException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Проверка подписанного канала и загрузка установщика. Работает с HTTPS, loopback HTTP для тестов
    /// и локальным каталогом (file:// или путь). Удалённый незашифрованный HTTP запрещён.
    /// </summary>
    public static class UpdateService
    {
        public const string DefaultChannel = "stable";
        private static readonly object TlsSync = new object();
        private static bool _tlsConfigured;

        private static void ConfigureTls()
        {
            if (_tlsConfigured) return;
            lock (TlsSync)
            {
                if (_tlsConfigured) return;
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    ServicePointManager.Expect100Continue = false;
                }
                catch { }
                _tlsConfigured = true;
            }
        }

        public static string ResolveFeedUrl(AppSettings settings)
        {
            string env = Environment.GetEnvironmentVariable("AISOFT_SCAN_UPDATE_FEED");
            if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
            if (settings != null && !string.IsNullOrWhiteSpace(settings.UpdateFeedUrl)) return settings.UpdateFeedUrl.Trim();
            if (!string.IsNullOrWhiteSpace(BuildInfo.DefaultUpdateFeedUrl)) return BuildInfo.DefaultUpdateFeedUrl.Trim();
            return string.Empty;
        }

        /// <summary>Возвращает нормализованный базовый адрес канала с завершающим разделителем.</summary>
        public static string NormalizeFeedUrl(string raw, out bool isLocal)
        {
            isLocal = false;
            if (string.IsNullOrWhiteSpace(raw)) throw new UpdateException("Адрес канала обновлений не указан.");
            string s = raw.Trim();
            Uri uri;
            if (Uri.TryCreate(s, UriKind.Absolute, out uri) && !string.IsNullOrEmpty(uri.Scheme) && uri.Scheme.Length > 1)
            {
                if (string.Equals(uri.Scheme, Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase))
                {
                    isLocal = true;
                    string dir = uri.LocalPath;
                    if (!Directory.Exists(dir)) throw new UpdateException("Локальный канал обновлений не найден: " + dir);
                    return EnsureDirectorySeparator(Path.GetFullPath(dir));
                }
                if (uri.Scheme == Uri.UriSchemeHttps)
                {
                    return EnsureHttpBase(uri);
                }
                if (uri.Scheme == Uri.UriSchemeHttp && (uri.IsLoopback || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)))
                {
                    return EnsureHttpBase(uri);
                }
                throw new UpdateException("Небезопасный адрес канала. Используйте HTTPS; HTTP допускается только для localhost при тестировании.");
            }
            if (s.IndexOf("://", StringComparison.Ordinal) >= 0) throw new UpdateException("Некорректный адрес канала обновлений.");
            isLocal = true;
            string full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(s));
            if (File.Exists(full)) full = Path.GetDirectoryName(full);
            if (!Directory.Exists(full)) throw new UpdateException("Локальный канал обновлений не найден: " + full);
            return EnsureDirectorySeparator(full);
        }

        private static string EnsureDirectorySeparator(string path)
        {
            if (!path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) path += Path.DirectorySeparatorChar;
            return path;
        }

        private static string EnsureHttpBase(Uri uri)
        {
            string s = uri.AbsoluteUri;
            int q = s.IndexOf('?');
            if (q >= 0) s = s.Substring(0, q);
            if (!s.EndsWith("/", StringComparison.Ordinal)) s += "/";
            return s;
        }

        public static string ResolveUrl(string normalizedBase, bool isLocal, string relativeOrAbsolute)
        {
            if (string.IsNullOrWhiteSpace(relativeOrAbsolute)) throw new UpdateException("В манифесте не указан адрес установщика.");
            if (isLocal)
            {
                if (Path.IsPathRooted(relativeOrAbsolute)) return Path.GetFullPath(relativeOrAbsolute);
                Uri abs = null;
                if (Uri.TryCreate(relativeOrAbsolute, UriKind.Absolute, out abs) && abs.Scheme == Uri.UriSchemeFile) return abs.LocalPath;
                return Path.GetFullPath(Path.Combine(normalizedBase, relativeOrAbsolute.Replace('/', Path.DirectorySeparatorChar)));
            }
            Uri baseUri = new Uri(normalizedBase, UriKind.Absolute);
            Uri combined;
            if (!Uri.TryCreate(baseUri, relativeOrAbsolute, out combined)) throw new UpdateException("Некорректный адрес установщика в манифесте.");
            if (combined.Scheme != Uri.UriSchemeHttps && !(combined.Scheme == Uri.UriSchemeHttp && (combined.IsLoopback || string.Equals(combined.Host, "localhost", StringComparison.OrdinalIgnoreCase))))
                throw new UpdateException("Манифест указывает на небезопасный адрес установщика.");
            return combined.AbsoluteUri;
        }

        public static async Task<UpdateCheckResult> CheckAsync(string feedUrl, string currentVersion, string expectedChannel, CancellationToken token)
        {
            UpdateCheckResult early = new UpdateCheckResult();
            early.CurrentVersion = currentVersion;
            if (string.IsNullOrWhiteSpace(feedUrl))
            {
                early.Status = UpdateCheckStatus.NotConfigured;
                early.Message = "Канал обновлений не настроен.";
                return early;
            }
            return await Task.Run<UpdateCheckResult>(delegate { return CheckCore(feedUrl, currentVersion, expectedChannel, token); }, token);
        }

        private static UpdateCheckResult CheckCore(string feedUrl, string currentVersion, string expectedChannel, CancellationToken token)
        {
            string baseUrl;
            bool isLocal;
            try { baseUrl = NormalizeFeedUrl(feedUrl, out isLocal); }
            catch (UpdateException ex) { return Error(UpdateCheckStatus.InvalidFeed, ex.Message, currentVersion); }
            try
            {
                token.ThrowIfCancellationRequested();
                byte[] raw = ReadAllBytes(baseUrl, isLocal, "channel.json", 15, 100 * 1024);
                token.ThrowIfCancellationRequested();
                byte[] sig;
                try
                {
                    string sigText = Encoding.ASCII.GetString(ReadAllBytes(baseUrl, isLocal, "channel.json.sig", 15, 8192)).Trim();
                    sig = Convert.FromBase64String(sigText);
                }
                catch (Exception ex)
                {
                    if (ex is OperationCanceledException) throw;
                    return Error(UpdateCheckStatus.SignatureInvalid, "Файл подписи channel.json.sig отсутствует или повреждён. Обновление отклонено.", currentVersion);
                }
                UpdateManifest manifest;
                try { manifest = UpdateJson.Deserialize<UpdateManifest>(raw); }
                catch { return Error(UpdateCheckStatus.InvalidFeed, "Не удалось прочитать манифест обновления.", currentVersion); }
                UpdateCheckResult result = UpdateEvaluator.Evaluate(manifest, currentVersion, expectedChannel, raw, sig);
                if (result.Status == UpdateCheckStatus.UpdateAvailable)
                {
                    try
                    {
                        // Проверяем, что URL установщика разрешён политикой безопасности.
                        ResolveUrl(baseUrl, isLocal, manifest.Installer.Url);
                    }
                    catch (UpdateException ex)
                    {
                        result.Status = UpdateCheckStatus.InvalidFeed;
                        result.Message = ex.Message;
                    }
                }
                return result;
            }
            catch (OperationCanceledException) { throw; }
            catch (UpdateException ex) { return Error(UpdateCheckStatus.NetworkError, ex.Message, currentVersion); }
            catch (Exception ex)
            {
                Log.Error("Проверка обновлений", ex);
                return Error(UpdateCheckStatus.NetworkError, "Не удалось проверить обновления: " + ex.Message, currentVersion);
            }
        }

        private static UpdateCheckResult Error(UpdateCheckStatus status, string message, string currentVersion)
        {
            UpdateCheckResult r = new UpdateCheckResult();
            r.Status = status;
            r.Message = message ?? string.Empty;
            r.CurrentVersion = currentVersion;
            return r;
        }

        private static byte[] ReadAllBytes(string baseUrl, bool isLocal, string relative, int timeoutSeconds, int maxBytes)
        {
            if (isLocal)
            {
                string path = Path.Combine(baseUrl, relative.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path)) throw new UpdateException("В канале обновлений отсутствует файл " + relative + ".");
                FileInfo fi = new FileInfo(path);
                if (fi.Length > maxBytes) throw new UpdateException("Файл " + relative + " слишком велик.");
                return File.ReadAllBytes(path);
            }
            ConfigureTls();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(new Uri(new Uri(baseUrl), relative));
            req.Method = "GET";
            req.Timeout = timeoutSeconds * 1000;
            req.ReadWriteTimeout = timeoutSeconds * 1000;
            req.UserAgent = "AISoftScan/" + BuildInfo.Version + " (Windows)";
            req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                if (resp.ContentLength > maxBytes) throw new UpdateException("Ответ сервера обновлений слишком велик.");
                byte[] buf = new byte[8192];
                int read;
                while ((read = stream.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, read);
                    if (ms.Length > maxBytes) throw new UpdateException("Ответ сервера обновлений слишком велик.");
                }
                return ms.ToArray();
            }
        }

        public static string TargetInstallerPath(string localDataRoot, UpdateManifest manifest)
        {
            string dir = UpdatePaths.DownloadDirectory(localDataRoot, manifest.Version);
            return Path.Combine(dir, "AI-Soft-Scan-Setup-" + manifest.Version + ".exe");
        }

        public static async Task<string> DownloadAsync(string feedUrl, UpdateManifest manifest, string targetPath,
            Action<long, long> progress, CancellationToken token)
        {
            if (manifest == null || manifest.Installer == null) throw new UpdateException("Нет данных об обновлении.");
            if (string.IsNullOrWhiteSpace(targetPath)) throw new UpdateException("Не указан путь загрузки.");
            string baseUrl;
            bool isLocal;
            try
            {
                baseUrl = NormalizeFeedUrl(feedUrl, out isLocal);
                string source = ResolveUrl(baseUrl, isLocal, manifest.Installer.Url);
                return await Task.Run<string>(delegate { return DownloadCore(source, isLocal, manifest, targetPath, progress, token); }, token);
            }
            catch (UpdateException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                throw new UpdateException("Не удалось загрузить обновление: " + ex.Message, ex);
            }
        }

        private static string DownloadCore(string source, bool isLocal, UpdateManifest manifest, string targetPath, Action<long, long> progress, CancellationToken token)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(targetPath));
            Directory.CreateDirectory(dir);
            string part = targetPath + ".part";
            try { if (File.Exists(part)) File.Delete(part); } catch { }
            long expected = manifest.Installer.Size;
            long total = 0;
            string hashHex;
            try
            {
                using (SHA256 sha = SHA256.Create())
                using (FileStream output = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Stream input;
                    HttpWebResponse response = null;
                    if (isLocal)
                    {
                        if (!File.Exists(source)) throw new UpdateException("Файл обновления не найден в локальном канале.");
                        input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
                    }
                    else
                    {
                        ConfigureTls();
                        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(source);
                        req.Method = "GET";
                        req.Timeout = 30000;
                        req.ReadWriteTimeout = 30000;
                        req.UserAgent = "AISoftScan/" + BuildInfo.Version + " (Windows)";
                        req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                        response = (HttpWebResponse)req.GetResponse();
                        input = response.GetResponseStream();
                    }
                    using (input)
                    {
                        if (expected <= 0 && response != null && response.ContentLength > 0) expected = response.ContentLength;
                        byte[] buffer = new byte[65536];
                        int read;
                        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            token.ThrowIfCancellationRequested();
                            output.Write(buffer, 0, read);
                            sha.TransformBlock(buffer, 0, read, null, 0);
                            total += read;
                            if (expected > 0 && total > expected + 4096) throw new UpdateException("Размер загруженного файла превышает указанный в манифесте.");
                            if (progress != null) progress(total, expected);
                        }
                    }
                    if (response != null) response.Dispose();
                    output.Flush(true);
                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    hashHex = UpdateHash.ToHex(sha.Hash);
                }
                token.ThrowIfCancellationRequested();
                if (expected > 0 && total != expected)
                    throw new UpdateException("Размер загруженного файла (" + total + " байт) не совпадает с манифестом (" + expected + " байт).");
                if (!UpdateHash.EqualsHex(hashHex, manifest.Installer.Sha256))
                    throw new UpdateException("Контрольная сумма SHA-256 загруженного установщика не совпадает с подписанным манифестом. Файл отклонён.");
                if (File.Exists(targetPath)) File.Delete(targetPath);
                File.Move(part, targetPath);
                if (progress != null) progress(total, total);
                return hashHex;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(part)) File.Delete(part); } catch { }
                if (ex is UpdateException || ex is OperationCanceledException) throw;
                if (ex is WebException) throw new UpdateException("Ошибка сети при загрузке обновления: " + ex.Message, ex);
                throw new UpdateException("Ошибка загрузки обновления: " + ex.Message, ex);
            }
        }
    }
}
