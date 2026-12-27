using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AISoftScan
{
    /// <summary>
    /// Небольшой самодостаточный PDF-писатель: цветные страницы встраиваются как JPEG (DCTDecode),
    /// оттенки серого и ч/б — без потерь как DeviceGray (FlateDecode). Внешние библиотеки не нужны.
    /// </summary>
    public static class PdfWriter
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static void Write(string path, IList<PageItem> pages, Action<int, int, string> progress, CancellationToken token)
        {
            if (pages == null || pages.Count == 0) throw new ArgumentException("Нет страниц для PDF.");
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                WriteInternal(fs, pages, progress, token);
                fs.Flush(true);
            }
        }

        private static void WriteInternal(FileStream fs, IList<PageItem> pages, Action<int, int, string> progress, CancellationToken token)
        {
            int n = pages.Count;
            int objectCount = 3 + n * 3;
            long[] offsets = new long[objectCount + 1];

            byte[] header = Encoding.ASCII.GetBytes("%PDF-1.4\n%");
            fs.Write(header, 0, header.Length);
            fs.Write(new byte[] { 0xE2, 0xE3, 0xCF, 0xD3, 0x0A }, 0, 5);

            StringBuilder kids = new StringBuilder();
            for (int i = 0; i < n; i++)
            {
                int pageId = 6 + i * 3;
                if (i > 0) kids.Append(" ");
                kids.Append(pageId.ToString(Inv)).Append(" 0 R");
            }

            offsets[1] = BeginObject(fs, 1);
            WriteAscii(fs, "<< /Type /Catalog /Pages 2 0 R /PageLayout /SinglePage >>\nendobj\n");

            offsets[2] = BeginObject(fs, 2);
            WriteAscii(fs, "<< /Type /Pages /Count " + n.ToString(Inv) + " /Kids [ " + kids.ToString() + " ] >>\nendobj\n");

            DateTime now = DateTime.Now;
            TimeSpan offset = TimeZoneInfo.Local.GetUtcOffset(now);
            string date = "D:" + now.ToString("yyyyMMddHHmmss", Inv) + FormatPdfOffset(offset);
            offsets[3] = BeginObject(fs, 3);
            WriteAscii(fs, "<< /Producer " + PdfText("AI Soft Scan " + AppInfo.Version) +
                " /Creator " + PdfText("AI Soft Scan") +
                " /Author " + PdfText(AppInfo.Author + " / " + AppInfo.Company) +
                " /Title " + PdfText("Отсканированный документ") +
                " /CreationDate (" + date + ") >>\nendobj\n");

            for (int i = 0; i < n; i++)
            {
                token.ThrowIfCancellationRequested();
                if (progress != null) progress(i, n, string.Format("Страница {0} из {1} · подготовка изображения", i + 1, n));
                PageItem page = pages[i];
                BitmapSource rendered = Imaging.RenderPage(page);
                int w = rendered.PixelWidth;
                int h = rendered.PixelHeight;
                if (w <= 0 || h <= 0) throw new InvalidOperationException("Страница " + (i + 1) + " не содержит изображения.");
                double dpi = page.Dpi > 0 ? page.Dpi : 300.0;
                double wpt = w * 72.0 / dpi;
                double hpt = h * 72.0 / dpi;

                int imageId = 4 + i * 3;
                int contentId = 5 + i * 3;
                int pageId = 6 + i * 3;

                byte[] imageData;
                bool isColor = page.ColorMode == ScanColorMode.Color;
                if (isColor)
                {
                    BitmapSource rgb = EnsureRgbForJpeg(rendered);
                    imageData = Imaging.EncodeJpegBytes(rgb, 92);
                }
                else
                {
                    BitmapSource gray = Imaging.ToGray8(rendered);
                    int stride;
                    byte[] raw = Imaging.GetGrayPixels(gray, out stride);
                    imageData = ZlibCompress(raw);
                }
                token.ThrowIfCancellationRequested();

                offsets[imageId] = BeginObject(fs, imageId);
                string dict = "<< /Type /XObject /Subtype /Image /Width " + w.ToString(Inv) + " /Height " + h.ToString(Inv) +
                    (isColor ? " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode" : " /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /FlateDecode") +
                    " /Length " + imageData.Length.ToString(Inv) + " >>\nstream\n";
                WriteAscii(fs, dict);
                fs.Write(imageData, 0, imageData.Length);
                WriteAscii(fs, "\nendstream\nendobj\n");

                offsets[contentId] = BeginObject(fs, contentId);
                string content = "q\n" + FormatNumber(wpt) + " 0 0 " + FormatNumber(hpt) + " 0 0 cm\n/Im0 Do\nQ\n";
                byte[] contentBytes = Encoding.ASCII.GetBytes(content);
                WriteAscii(fs, "<< /Length " + contentBytes.Length.ToString(Inv) + " >>\nstream\n");
                fs.Write(contentBytes, 0, contentBytes.Length);
                WriteAscii(fs, "endstream\nendobj\n");

                offsets[pageId] = BeginObject(fs, pageId);
                WriteAscii(fs, "<< /Type /Page /Parent 2 0 R /MediaBox [ 0 0 " + FormatNumber(wpt) + " " + FormatNumber(hpt) +
                    " ] /Resources << /XObject << /Im0 " + imageId.ToString(Inv) + " 0 R >> >> /Contents " + contentId.ToString(Inv) + " 0 R >>\nendobj\n");

                if (progress != null) progress(i + 1, n, string.Format("Страница {0} из {1} · добавлена в PDF", i + 1, n));
            }

            long xrefPosition = fs.Position;
            StringBuilder xref = new StringBuilder();
            xref.Append("xref\n0 ").Append((objectCount + 1).ToString(Inv)).Append("\n");
            xref.Append("0000000000 65535 f \n");
            for (int id = 1; id <= objectCount; id++)
            {
                xref.Append(offsets[id].ToString("0000000000", Inv)).Append(" 00000 n \n");
            }
            xref.Append("trailer\n<< /Size ").Append((objectCount + 1).ToString(Inv)).Append(" /Root 1 0 R /Info 3 0 R >>\nstartxref\n");
            xref.Append(xrefPosition.ToString(Inv)).Append("\n%%EOF\n");
            WriteAscii(fs, xref.ToString());
        }

        private static BitmapSource EnsureRgbForJpeg(BitmapSource source)
        {
            PixelFormat f = source.Format;
            if (f == PixelFormats.Bgr24 || f == PixelFormats.Bgr32 || f == PixelFormats.Rgb24) return source;
            FormatConvertedBitmap conv = new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
            conv.Freeze();
            return conv;
        }

        private static string FormatPdfOffset(TimeSpan offset)
        {
            char sign = offset.Ticks < 0 ? '-' : '+';
            TimeSpan abs = offset.Duration();
            return sign + abs.Hours.ToString("00", Inv) + "'" + abs.Minutes.ToString("00", Inv) + "'";
        }

        private static string FormatNumber(double v)
        {
            return v.ToString("0.###", Inv);
        }

        private static string PdfText(string text)
        {
            byte[] bytes = Encoding.BigEndianUnicode.GetBytes(text ?? string.Empty);
            StringBuilder sb = new StringBuilder("<FEFF");
            foreach (byte b in bytes) sb.Append(b.ToString("X2", Inv));
            sb.Append(">");
            return sb.ToString();
        }

        private static long BeginObject(FileStream fs, int id)
        {
            long pos = fs.Position;
            WriteAscii(fs, id.ToString(Inv) + " 0 obj\n");
            return pos;
        }

        private static void WriteAscii(FileStream fs, string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            fs.Write(bytes, 0, bytes.Length);
        }

        private static byte[] ZlibCompress(byte[] data)
        {
            byte[] compressed;
            using (MemoryStream ms = new MemoryStream())
            {
                using (DeflateStream ds = new DeflateStream(ms, CompressionMode.Compress, true))
                {
                    ds.Write(data, 0, data.Length);
                }
                compressed = ms.ToArray();
            }
            byte[] result = new byte[compressed.Length + 6];
            result[0] = 0x78;
            result[1] = 0x9C;
            Buffer.BlockCopy(compressed, 0, result, 2, compressed.Length);
            uint adler = Adler32(data);
            int p = 2 + compressed.Length;
            result[p] = (byte)(adler >> 24);
            result[p + 1] = (byte)(adler >> 16);
            result[p + 2] = (byte)(adler >> 8);
            result[p + 3] = (byte)adler;
            return result;
        }

        private static uint Adler32(byte[] data)
        {
            const uint mod = 65521;
            uint a = 1, b = 0;
            int i = 0;
            while (i < data.Length)
            {
                int block = Math.Min(data.Length - i, 5552);
                for (int j = 0; j < block; j++)
                {
                    a += data[i + j];
                    b += a;
                }
                a %= mod;
                b %= mod;
                i += block;
            }
            return (b << 16) | a;
        }
    }
}
