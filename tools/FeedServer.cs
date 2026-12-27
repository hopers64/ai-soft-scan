using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace AISoftScan.Tools
{
    /// <summary>Мини-сервер демонстрационного канала обновлений только на loopback (127.0.0.1).</summary>
    public static class FeedServerProgram
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length < 1)
            {
                Console.WriteLine("Usage: AISoftScan.DemoFeed.exe <feed-root> [port=8787] [lifetimeSeconds=7200]");
                return 2;
            }
            string root = Path.GetFullPath(args[0]);
            int port = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 8787;
            int lifetime = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 7200;
            if (!Directory.Exists(root)) { Console.Error.WriteLine("Feed root not found: " + root); return 1; }
            TcpListener listener;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
            }
            catch (SocketException ex)
            {
                Console.Error.WriteLine("Cannot listen on 127.0.0.1:" + port + ": " + ex.Message);
                return 1;
            }
            Console.WriteLine("AISoftScan demo feed listening on http://127.0.0.1:" + port + "/ root=" + root + " lifetime=" + lifetime + "s");
            DateTime end = DateTime.UtcNow.AddSeconds(lifetime);
            try
            {
                while (DateTime.UtcNow < end)
                {
                    if (!listener.Pending()) { Thread.Sleep(25); continue; }
                    TcpClient client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(delegate(object state) { Handle((TcpClient)state, root); }, client);
                }
            }
            finally
            {
                try { listener.Stop(); } catch { }
            }
            return 0;
        }

        private static void Handle(TcpClient client, string root)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 5000;
                    client.SendTimeout = 5000;
                    NetworkStream ns = client.GetStream();
                    StreamReader reader = new StreamReader(ns, Encoding.ASCII, false, 4096, true);
                    string requestLine = reader.ReadLine();
                    if (string.IsNullOrEmpty(requestLine)) return;
                    string header;
                    while (!string.IsNullOrEmpty(header = reader.ReadLine())) { }
                    string[] parts = requestLine.Split(' ');
                    if (parts.Length < 2) { SendError(ns, 400, "Bad Request"); return; }
                    bool head = string.Equals(parts[0], "HEAD", StringComparison.OrdinalIgnoreCase);
                    if (!string.Equals(parts[0], "GET", StringComparison.OrdinalIgnoreCase) && !head) { SendError(ns, 405, "Method Not Allowed"); return; }
                    string urlPath;
                    try { urlPath = Uri.UnescapeDataString(parts[1].Split('?')[0]); }
                    catch { SendError(ns, 400, "Bad Request"); return; }
                    string rel = urlPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                    string full = Path.GetFullPath(Path.Combine(root, rel));
                    string rootPrefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) { SendError(ns, 404, "Not Found"); return; }
                    byte[] data = File.ReadAllBytes(full);
                    string mime = Mime(full);
                    string headers = "HTTP/1.1 200 OK\r\nContent-Type: " + mime + "\r\nContent-Length: " + data.Length.ToString(CultureInfo.InvariantCulture) +
                        "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
                    byte[] hb = Encoding.ASCII.GetBytes(headers);
                    ns.Write(hb, 0, hb.Length);
                    if (!head) ns.Write(data, 0, data.Length);
                    ns.Flush();
                }
                catch { }
            }
        }

        private static string Mime(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".json" || ext == ".sig") return "application/json; charset=utf-8";
            if (ext == ".exe") return "application/vnd.microsoft.portable-executable";
            if (ext == ".txt" || ext == ".md") return "text/plain; charset=utf-8";
            return "application/octet-stream";
        }

        private static void SendError(NetworkStream ns, int code, string text)
        {
            byte[] body = Encoding.ASCII.GetBytes(text);
            string headers = "HTTP/1.1 " + code.ToString(CultureInfo.InvariantCulture) + " " + text + "\r\nContent-Type: text/plain\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(headers);
            ns.Write(hb, 0, hb.Length);
            ns.Write(body, 0, body.Length);
        }
    }
}
