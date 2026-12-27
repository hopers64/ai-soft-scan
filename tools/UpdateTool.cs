using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using AISoftScan.Updates;

namespace AISoftScan.Tools
{
    /// <summary>
    /// Инструмент сопровождающего: ключи подписи манифеста, подпись channel.json, проверка подписи.
    /// Закрытый ключ хранится вне проекта: в CI через AISOFT_UPDATE_SIGNING_KEY_XML, локально — в DPAPI-файле текущего пользователя.
    /// </summary>
    public static class UpdateToolProgram
    {
        private const string ServiceName = "AISoft.Scan.Update.Manifest";
        private const int KeyBits = 3072;

        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                if (args.Length == 0) { Usage(); return 2; }
                string cmd = args[0].ToLowerInvariant();
                if (cmd == "keygen")
                {
                    string pub = args.Length > 1 ? args[1] : "UpdatePublicKey.xml";
                    RSACryptoServiceProvider key = LoadPrivateKey(true);
                    string xml = key.ToXmlString(false);
                    File.WriteAllText(pub, xml, new UTF8Encoding(false));
                    Console.WriteLine("key generated/loaded; public key: " + Path.GetFullPath(pub));
                    Console.WriteLine("key bits: " + key.KeySize + "; fingerprint SHA-256: " + UpdateHash.Sha256Hex(Encoding.UTF8.GetBytes(xml)));
                    return 0;
                }
                if (cmd == "public-key")
                {
                    if (args.Length < 2) { Usage(); return 2; }
                    string xml = LoadPrivateKey(false).ToXmlString(false);
                    File.WriteAllText(args[1], xml, new UTF8Encoding(false));
                    Console.WriteLine("public key written: " + Path.GetFullPath(args[1]));
                    return 0;
                }
                if (cmd == "export-private-xml")
                {
                    if (args.Length < 2) { Usage(); return 2; }
                    string xml = LoadPrivateKey(false).ToXmlString(true);
                    File.WriteAllText(args[1], xml, new UTF8Encoding(false));
                    Console.WriteLine("private signing key exported for CI secret: " + Path.GetFullPath(args[1]));
                    Console.WriteLine("IMPORTANT: store it only in GitHub Actions Secrets, then delete the local file. Never commit or send this file.");
                    return 0;
                }
                if (cmd == "sign")
                {
                    if (args.Length < 3) { Usage(); return 2; }
                    byte[] data = File.ReadAllBytes(args[1]);
                    RSACryptoServiceProvider key = LoadPrivateKey(false);
                    byte[] sig = key.SignData(data, "SHA256");
                    File.WriteAllText(args[2], Convert.ToBase64String(sig) + "\n", new UTF8Encoding(false));
                    Console.WriteLine("signed " + data.Length + " bytes -> " + args[2] + " (" + sig.Length + " bytes, " + UpdateSecurity.SignatureAlgorithm + ")");
                    return 0;
                }
                if (cmd == "verify")
                {
                    if (args.Length < 4) { Usage(); return 2; }
                    byte[] data = File.ReadAllBytes(args[1]);
                    string sigText = File.ReadAllText(args[2]).Trim();
                    string pub = File.ReadAllText(args[3]);
                    bool ok = UpdateSecurity.Verify(data, Convert.FromBase64String(sigText), pub);
                    Console.WriteLine(ok ? "SIGNATURE OK" : "SIGNATURE INVALID");
                    return ok ? 0 : 1;
                }
                if (cmd == "hash")
                {
                    if (args.Length < 2) { Usage(); return 2; }
                    Console.WriteLine(UpdateHash.Sha256File(args[1]));
                    return 0;
                }
                if (cmd == "fingerprint")
                {
                    if (args.Length < 2) { Usage(); return 2; }
                    string pub = File.ReadAllText(args[1]);
                    Console.WriteLine(UpdateHash.Sha256Hex(Encoding.UTF8.GetBytes(pub)));
                    return 0;
                }
                Usage();
                return 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                return 1;
            }
        }

        private static void Usage()
        {
            Console.WriteLine("AISoftScan.UpdateTool commands:");
            Console.WriteLine("  keygen <public.xml>          create or load signing key, export public key");
            Console.WriteLine("  public-key <public.xml>      export public key");
            Console.WriteLine("  export-private-xml <file>    export private key XML for CI secret (keep secret; delete local file)");
            Console.WriteLine("  sign <file> <file.sig>       RSA-SHA256 signature (Base64), signs exact file bytes");
            Console.WriteLine("  verify <file> <sig> <pub>    verify signature");
            Console.WriteLine("  hash <file>                  SHA-256");
        }

        private static string BlobPath()
        {
            string explicitPath = Environment.GetEnvironmentVariable("AISOFT_UPDATE_KEY_FILE");
            if (!string.IsNullOrWhiteSpace(explicitPath))
            {
                string parent = Path.GetDirectoryName(Path.GetFullPath(explicitPath));
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                return Path.GetFullPath(explicitPath);
            }
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AISoft", "Signing");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "update-signing-key.dpapi");
        }

        private static RSACryptoServiceProvider LoadPrivateKey(bool createIfMissing)
        {
            string xml = null;
            string env = Environment.GetEnvironmentVariable("AISOFT_UPDATE_SIGNING_KEY_XML");
            if (!string.IsNullOrWhiteSpace(env))
            {
                xml = env;
            }
            else if (File.Exists(BlobPath()))
            {
                byte[] blob = File.ReadAllBytes(BlobPath());
                byte[] plain = ProtectedData.Unprotect(blob, Encoding.UTF8.GetBytes(ServiceName), DataProtectionScope.CurrentUser);
                xml = Encoding.UTF8.GetString(plain);
            }
            else if (createIfMissing)
            {
                using (RSACryptoServiceProvider fresh = new RSACryptoServiceProvider(KeyBits))
                {
                    fresh.PersistKeyInCsp = false;
                    xml = fresh.ToXmlString(true);
                }
                byte[] plain = Encoding.UTF8.GetBytes(xml);
                byte[] blob = ProtectedData.Protect(plain, Encoding.UTF8.GetBytes(ServiceName), DataProtectionScope.CurrentUser);
                File.WriteAllBytes(BlobPath(), blob);
                Console.WriteLine("new RSA-" + KeyBits + " signing key created; DPAPI-protected file: " + BlobPath());
            }
            else
            {
                throw new InvalidOperationException("Ключ подписи обновлений не найден. Запустите keygen или задайте AISOFT_UPDATE_SIGNING_KEY_XML.");
            }
            RSACryptoServiceProvider rsa = new RSACryptoServiceProvider();
            rsa.PersistKeyInCsp = false;
            rsa.FromXmlString(xml);
            return rsa;
        }
    }
}
