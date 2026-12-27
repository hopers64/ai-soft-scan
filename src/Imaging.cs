using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AISoftScan
{
    public static class Imaging
    {
        private const byte WhiteThreshold = 168;

        public static BitmapSource ApplyColorMode(BitmapSource source, ScanColorMode mode)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (mode == ScanColorMode.Color) return source;

            BitmapSource gray;
            if (source.Format == PixelFormats.Gray8)
            {
                gray = source;
            }
            else
            {
                BitmapSource input = source;
                if (input.Format == PixelFormats.Indexed1 || input.Format == PixelFormats.Indexed2 ||
                    input.Format == PixelFormats.Indexed4 || input.Format == PixelFormats.Indexed8 ||
                    input.Format == PixelFormats.Gray2 || input.Format == PixelFormats.Gray4 ||
                    input.Format == PixelFormats.Gray16 || input.Format == PixelFormats.Gray32Float)
                {
                    FormatConvertedBitmap toBgr = new FormatConvertedBitmap(input, PixelFormats.Bgr32, null, 0);
                    input = toBgr;
                }
                FormatConvertedBitmap conv = new FormatConvertedBitmap(input, PixelFormats.Gray8, null, 0);
                conv.Freeze();
                gray = conv;
            }

            if (mode == ScanColorMode.Grayscale) return gray;

            int w = gray.PixelWidth;
            int h = gray.PixelHeight;
            int stride = (w * 8 + 7) / 8;
            byte[] pixels = new byte[stride * h];
            gray.CopyPixels(pixels, stride, 0);
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = pixels[i] < WhiteThreshold ? (byte)0 : (byte)255;
            }
            BitmapSource bw = BitmapSource.Create(w, h, gray.DpiX, gray.DpiY, PixelFormats.Gray8, null, pixels, stride);
            bw.Freeze();
            return bw;
        }

        public static BitmapSource ToGray8(BitmapSource source)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (source.Format == PixelFormats.Gray8) return source;
            BitmapSource input = source;
            if (input.Format != PixelFormats.Bgr24 && input.Format != PixelFormats.Bgr32 &&
                input.Format != PixelFormats.Bgra32 && input.Format != PixelFormats.Pbgra32 &&
                input.Format != PixelFormats.Rgb24)
            {
                FormatConvertedBitmap bgr = new FormatConvertedBitmap(input, PixelFormats.Bgr32, null, 0);
                input = bgr;
            }
            FormatConvertedBitmap conv = new FormatConvertedBitmap(input, PixelFormats.Gray8, null, 0);
            conv.Freeze();
            return conv;
        }

        public static BitmapSource Rotate(BitmapSource source, int rotation)
        {
            if (source == null) throw new ArgumentNullException("source");
            int r = ((rotation % 360) + 360) % 360;
            if (r == 0) return source;
            RotateTransform transform = new RotateTransform(r);
            transform.Freeze();
            TransformedBitmap rotated = new TransformedBitmap(source, transform);
            rotated.Freeze();
            return rotated;
        }

        public static BitmapSource RenderPage(PageItem page)
        {
            if (page == null || page.Image == null) throw new ArgumentNullException("page");
            return Rotate(page.Image, page.Rotation);
        }

        public static void EncodePng(BitmapSource source, Stream output)
        {
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(source));
            enc.Save(output);
        }

        public static void EncodeJpeg(BitmapSource source, Stream output, int quality)
        {
            JpegBitmapEncoder enc = new JpegBitmapEncoder();
            enc.QualityLevel = Math.Max(1, Math.Min(100, quality));
            enc.Frames.Add(BitmapFrame.Create(source));
            enc.Save(output);
        }

        public static byte[] EncodeJpegBytes(BitmapSource source, int quality)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                EncodeJpeg(source, ms, quality);
                return ms.ToArray();
            }
        }

        public static byte[] EncodePngBytes(BitmapSource source)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                EncodePng(source, ms);
                return ms.ToArray();
            }
        }

        public static byte[] GetGrayPixels(BitmapSource gray, out int stride)
        {
            if (gray.Format != PixelFormats.Gray8) gray = ToGray8(gray);
            int w = gray.PixelWidth;
            int h = gray.PixelHeight;
            stride = w;
            byte[] data = new byte[stride * h];
            gray.CopyPixels(data, stride, 0);
            return data;
        }

        public static BitmapSource LoadImageFile(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
                bi.StreamSource = fs;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
        }

        public static BitmapSource MakeThumbnail(BitmapSource source, int decodeWidth)
        {
            if (source == null) return null;
            if (source.PixelWidth <= decodeWidth) return source;
            double scale = (double)decodeWidth / source.PixelWidth;
            TransformedBitmap scaled = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            scaled.Freeze();
            return scaled;
        }
    }
}
