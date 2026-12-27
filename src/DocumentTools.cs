using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AISoftScan
{
    /// <summary>Улучшение документов: автоуровни, яркость/контраст, кадрирование с выравниванием, поиск пустых страниц.</summary>
    public static class DocumentTools
    {
        public static BitmapSource Adjust(BitmapSource source, int brightness, int contrast)
        {
            if (source == null) return null;
            FormatConvertedBitmap conv = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h]; conv.CopyPixels(px, stride, 0);
            double c = Math.Max(-100, Math.Min(100, contrast));
            double factor = (259.0 * (c + 255.0)) / (255.0 * (259.0 - c));
            int bri = Math.Max(-100, Math.Min(100, brightness)) * 255 / 100;
            for (int i = 0; i < px.Length; i += 4)
            {
                for (int k = 0; k < 3; k++)
                {
                    double v = factor * ((px[i + k] - 128.0)) + 128.0 + bri;
                    px[i + k] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v)));
                }
                px[i + 3] = 255;
            }
            return BitmapSource.Create(w, h, conv.DpiX, conv.DpiY, PixelFormats.Bgra32, null, px, stride);
        }

        public static BitmapSource AutoEnhance(BitmapSource source)
        {
            if (source == null) return null;
            FormatConvertedBitmap conv = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h]; conv.CopyPixels(px, stride, 0);
            int[] hist = new int[256]; int total = w * h;
            for (int i = 0; i < px.Length; i += 4)
            {
                int g = (int)Math.Round(0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2]);
                hist[Math.Max(0, Math.Min(255, g))]++;
            }
            int low = 0, high = 255; long acc = 0;
            for (int i = 0; i < 256; i++) { acc += hist[i]; if (acc >= total * 0.01) { low = i; break; } }
            acc = 0;
            for (int i = 255; i >= 0; i--) { acc += hist[i]; if (acc >= total * 0.01) { high = i; break; } }
            if (high - low < 16) return conv;
            double span = high - low;
            for (int i = 0; i < px.Length; i += 4)
            {
                int g = (int)Math.Round(0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2]);
                if (g >= high) { px[i] = px[i + 1] = px[i + 2] = 255; continue; }
                if (g <= low) { px[i] = px[i + 1] = px[i + 2] = 0; continue; }
                double factor = ((g - low) / span) * 255.0 / Math.Max(1, g);
                for (int k = 0; k < 3; k++) px[i + k] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(px[i + k] * factor)));
                px[i + 3] = 255;
            }
            return BitmapSource.Create(w, h, conv.DpiX, conv.DpiY, PixelFormats.Bgra32, null, px, stride);
        }

        public static bool IsBlank(BitmapSource source, out double inkFraction)
        {
            inkFraction = 0;
            if (source == null) return true;
            BitmapSource small = Imaging.MakeThumbnail(source, 420);
            FormatConvertedBitmap conv = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
            int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h]; conv.CopyPixels(px, stride, 0);
            long ink = 0; int count = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                if (px[i + 3] < 128) continue;
                count++;
                double g = 0.114 * px[i] + 0.587 * px[i + 1] + 0.299 * px[i + 2];
                if (g < 218) ink++;
            }
            inkFraction = count == 0 ? 0 : (double)ink / count;
            return inkFraction < 0.0025;
        }

        private static BitmapSource PrepareSmall(BitmapSource source, int maxSide)
        {
            FormatConvertedBitmap conv = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            double scale = Math.Min(1.0, (double)maxSide / Math.Max(conv.PixelWidth, conv.PixelHeight));
            if (scale >= 0.999) return conv;
            TransformedBitmap tb = new TransformedBitmap(conv, new ScaleTransform(scale, scale));
            return new FormatConvertedBitmap(tb, PixelFormats.Bgra32, null, 0);
        }

        private static double SkewScore(BitmapSource small, double angle, out int minX, out int maxX, out int minY, out int maxY)
        {
            int w = small.PixelWidth, h = small.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h]; small.CopyPixels(px, stride, 0);
            double rad = angle * Math.PI / 180.0, cos = Math.Cos(rad), sin = Math.Sin(rad);
            double cx = w / 2.0, cy = h / 2.0;
            double[] rows = new double[h]; minX = w; maxX = -1; minY = h; maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    double dx = x - cx, dy = y - cy;
                    double sx = dx * cos + dy * sin + cx, sy = -dx * sin + dy * cos + cy;
                    int ix = (int)Math.Round(sx), iy = (int)Math.Round(sy);
                    if (ix < 0 || iy < 0 || ix >= w || iy >= h) continue;
                    int off = (iy * w + ix) * 4;
                    if (px[off + 3] < 128) continue;
                    double g = 0.114 * px[off] + 0.587 * px[off + 1] + 0.299 * px[off + 2];
                    if (g < 235) { rows[y] += (255 - g) / 255.0; if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
                }
            }
            double mean = 0; foreach (double r in rows) mean += r; mean /= h;
            double var = 0; foreach (double r in rows) { double d = r - mean; var += d * d; } var /= h;
            return var;
        }

        /// <summary>Выравнивает перекос ±8° и обрезает белые поля. Возвращает исходное изображение, если контент не найден.</summary>
        public static BitmapSource AutoCropDeskew(BitmapSource source, out double appliedAngle)
        {
            appliedAngle = 0;
            if (source == null) return null;
            BitmapSource small = PrepareSmall(source, 360);
            int minX = 0, maxX = -1, minY = 0, maxY = -1;
            double bestScore = -1; double bestAngle = 0;
            for (double a = -8.0; a <= 8.01; a += 1.0)
            {
                double score = SkewScore(small, a, out minX, out maxX, out minY, out maxY);
                if (score > bestScore) { bestScore = score; bestAngle = a; }
            }
            if (maxX < 0 || bestScore <= 0.00001) return source;
            // Уточняем угол шагом 0.5° вокруг лучшего.
            double coarse = bestAngle;
            for (double a = coarse - 1.0; a <= coarse + 1.01; a += 0.5)
            {
                double score = SkewScore(small, a, out minX, out maxX, out minY, out maxY);
                if (score > bestScore) { bestScore = score; bestAngle = a; }
            }
            if (Math.Abs(bestAngle) < 0.25) bestAngle = 0;
            FormatConvertedBitmap original = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            BitmapSource rotated = original;
            if (bestAngle != 0)
            {
                TransformedBitmap tb = new TransformedBitmap(original, new RotateTransform(bestAngle));
                rotated = new FormatConvertedBitmap(tb, PixelFormats.Bgra32, null, 0);
            }
            BitmapSource analysis = PrepareSmall(rotated, 420);
            int w = analysis.PixelWidth, h = analysis.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h]; analysis.CopyPixels(px, stride, 0);
            int x0 = w, x1 = -1, y0 = h, y1 = -1;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int off = (y * w + x) * 4; if (px[off + 3] < 128) continue;
                double g = 0.114 * px[off] + 0.587 * px[off + 1] + 0.299 * px[off + 2];
                if (g < 232) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            }
            if (x1 < x0 || y1 < y0) return source;
            double rx = (double)rotated.PixelWidth / w, ry = (double)rotated.PixelHeight / h;
            int pad = 6;
            int left = Math.Max(0, (int)Math.Floor(x0 * rx) - pad), top = Math.Max(0, (int)Math.Floor(y0 * ry) - pad);
            int right = Math.Min(rotated.PixelWidth - 1, (int)Math.Ceiling(x1 * rx) + pad), bottom = Math.Min(rotated.PixelHeight - 1, (int)Math.Ceiling(y1 * ry) + pad);
            int cw = right - left + 1, ch = bottom - top + 1;
            if (cw < 16 || ch < 16 || (cw > rotated.PixelWidth * 0.98 && ch > rotated.PixelHeight * 0.98 && bestAngle == 0)) return source;
            appliedAngle = bestAngle;
            return new CroppedBitmap(rotated, new Int32Rect(left, top, cw, ch));
        }

        public static BitmapSource CreateBlank(int width, int height, double dpiX, double dpiY)
        {
            width = Math.Max(16, width); height = Math.Max(16, height);
            int stride = width * 4; byte[] px = new byte[stride * height];
            for (int i = 0; i < px.Length; i += 4) { px[i] = px[i + 1] = px[i + 2] = 255; px[i + 3] = 255; }
            return BitmapSource.Create(width, height, dpiX, dpiY, PixelFormats.Bgra32, null, px, stride);
        }
    }
}
