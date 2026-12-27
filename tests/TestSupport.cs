using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AISoftScan;

namespace AISoftScan.Tests
{
    public static class TestSupport
    {
        public static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
        private static readonly Typeface Regular = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        private static readonly Typeface SemiBold = new Typeface(new FontFamily("Segoe UI Semibold"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        private static readonly Typeface Bold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        private static readonly Typeface Italic = new Typeface(new FontFamily("Segoe UI"), FontStyles.Italic, FontWeights.Normal, FontStretches.Normal);

        private static Brush B(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }

        private static void Txt(DrawingContext dc, string text, double x, double y, double size, Brush brush, Typeface tf = null,
            double maxWidth = 0, TextAlignment align = TextAlignment.Left, double lineHeight = 0)
        {
            FormattedText ft = new FormattedText(text, Ru, FlowDirection.LeftToRight, tf ?? Regular, size, brush, 1.0);
            if (maxWidth > 0) { ft.MaxTextWidth = maxWidth; ft.TextAlignment = align; }
            if (lineHeight > 0) ft.LineHeight = lineHeight;
            dc.DrawText(ft, new Point(x, y));
        }

        private static void Line(DrawingContext dc, double x1, double y1, double x2, double y2, Brush brush, double width = 1)
        {
            Pen p = new Pen(brush, width);
            dc.DrawLine(p, new Point(x1, y1), new Point(x2, y2));
        }

        /// <summary>Рисует синтетическую страницу-образец (не реальный документ).</summary>
        public static BitmapSource RenderSamplePage(int kind, int pixelW, int pixelH, double dpi)
        {
            double w = pixelW * 96.0 / dpi;
            double h = pixelH * 96.0 / dpi;
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                Brush paper = B("#FFFEFB");
                Brush ink = B("#172234");
                Brush muted = B("#6C7788");
                Brush line = B("#D8DDE5");
                Brush accent = B("#E99A33");
                Brush dark = B("#152337");
                dc.DrawRectangle(paper, null, new Rect(0, 0, w, h));

                // Водяной знак: образец.
                dc.PushTransform(new RotateTransform(-31, w / 2, h / 2));
                Txt(dc, "ДЕМОНСТРАЦИОННЫЙ ОБРАЗЕЦ", -130, h / 2 - 34, 54, B("#0CD0D6E0"), Bold);
                dc.Pop();

                double m = 62;
                double cw = w - 2 * m;
                dc.DrawRoundedRectangle(accent, null, new Rect(m, 58, 52, 7), 3.5, 3.5);
                if (kind == 0)
                {
                    Txt(dc, "АКТ", m, 80, 30, ink, Bold);
                    Txt(dc, "сдачи-приёмки выполненных работ", m, 119, 19, ink, SemiBold);
                    Txt(dc, "№ 27-12/01   ·   27 декабря 2026 г.", m, 151, 12.5, muted);
                    Line(dc, m, 181, w - m, 181, line, 1.2);

                    Txt(dc, "ИСПОЛНИТЕЛЬ", m, 199, 9.5, muted, SemiBold);
                    Txt(dc, "AI Soft Studio", m, 216, 15, ink, SemiBold);
                    Txt(dc, "Цифровые решения для офиса", m, 240, 11, muted);
                    Txt(dc, "ЗАКАЗЧИК", m + cw * 0.52, 199, 9.5, muted, SemiBold);
                    Txt(dc, "ООО «Пример»", m + cw * 0.52, 216, 15, ink, SemiBold);
                    Txt(dc, "Отдел документационного обеспечения", m + cw * 0.52, 240, 11, muted);

                    double ty = 292;
                    double th = 34;
                    dc.DrawRoundedRectangle(dark, null, new Rect(m, ty, cw, th + 6), 7, 7);
                    dc.DrawRectangle(dark, null, new Rect(m, ty + 20, cw, th - 14));
                    Txt(dc, "№", m + 13, ty + 10, 10.5, Brushes.White, SemiBold);
                    Txt(dc, "НАИМЕНОВАНИЕ РАБОТ, УСЛУГ", m + 45, ty + 10, 10.5, Brushes.White, SemiBold);
                    Txt(dc, "КОЛ-ВО", m + cw - 178, ty + 10, 10.5, Brushes.White, SemiBold);
                    Txt(dc, "СУММА", m + cw - 88, ty + 10, 10.5, Brushes.White, SemiBold, 84, TextAlignment.Right);

                    string[][] rows = new string[][]
                    {
                        new string[] { "01", "Настройка сканирования документов", "1 усл.", "6 500,00" },
                        new string[] { "02", "Проверка драйверов и оборудования", "1 усл.", "2 500,00" },
                        new string[] { "03", "Тестовое сохранение в PDF, JPG, PNG", "1 усл.", "3 000,00" },
                        new string[] { "04", "Консультация пользователя", "1 усл.", "2 000,00" }
                    };
                    double ry = ty + th + 6;
                    for (int i = 0; i < rows.Length; i++)
                    {
                        double rh = 47;
                        if (i % 2 == 1) dc.DrawRectangle(B("#F4F6F9"), null, new Rect(m, ry, cw, rh));
                        Txt(dc, rows[i][0], m + 13, ry + 15, 11.5, muted);
                        Txt(dc, rows[i][1], m + 45, ry + 14, 12, ink, SemiBold);
                        Txt(dc, rows[i][2], m + cw - 178, ry + 15, 11.5, muted);
                        Txt(dc, rows[i][3], m + cw - 88, ry + 14, 12, ink, SemiBold, 84, TextAlignment.Right);
                        Line(dc, m, ry + rh, w - m, ry + rh, line, 0.8);
                        ry += rh;
                    }
                    double totalY = ry + 24;
                    dc.DrawRoundedRectangle(B("#FBF1E2"), null, new Rect(m + cw * 0.46, totalY, cw * 0.54, 91), 9, 9);
                    Txt(dc, "ИТОГО К ОПЛАТЕ", m + cw * 0.48, totalY + 16, 10, muted, SemiBold);
                    Txt(dc, "14 000,00 ₽", m + cw * 0.48, totalY + 36, 25, ink, Bold, cw * 0.5 - 18, TextAlignment.Right);
                    Txt(dc, "НДС не облагается", m + cw * 0.48, totalY + 68, 9.5, muted);

                    double sy = Math.Min(h - 250, totalY + 142);
                    Txt(dc, "Работы выполнены в полном объёме и приняты заказчиком.", m, sy, 12, ink, Regular);
                    Line(dc, m, sy + 79, m + 215, sy + 79, ink, 1);
                    Txt(dc, "Исполнитель", m, sy + 86, 10.5, muted);
                    Txt(dc, "Колычев А.А.", m + 5, sy + 59, 17, ink, Italic);
                    Line(dc, m + cw * 0.52, sy + 79, w - m, sy + 79, ink, 1);
                    Txt(dc, "Заказчик", m + cw * 0.52, sy + 86, 10.5, muted);

                    // Круглая печать.
                    double cx = w - m - 90, cy = sy + 38;
                    dc.PushTransform(new RotateTransform(-12, cx, cy));
                    Brush stamp = B("#B62A5D9C");
                    Pen sp = new Pen(stamp, 4.5);
                    dc.DrawEllipse(null, sp, new Point(cx, cy), 62, 62);
                    dc.DrawEllipse(null, new Pen(stamp, 1.3), new Point(cx, cy), 51, 51);
                    Txt(dc, "AI SOFT", cx - 46, cy - 30, 15, stamp, Bold, 92, TextAlignment.Center);
                    Txt(dc, "ДЛЯ ДОКУМЕНТОВ", cx - 47, cy - 6, 8.1, stamp, SemiBold, 94, TextAlignment.Center);
                    Txt(dc, "№ 001", cx - 46, cy + 9, 10, stamp, SemiBold, 92, TextAlignment.Center);
                    dc.Pop();
                }
                else
                {
                    Txt(dc, kind == 1 ? "ПРИЛОЖЕНИЕ № 1" : "ОПИСЬ ВЛОЖЕНИЙ", m, 80, 29, ink, Bold);
                    Txt(dc, kind == 1 ? "к акту сдачи-приёмки выполненных работ" : "к отсканированному пакету документов", m, 119, 17, ink, SemiBold);
                    Txt(dc, "№ 27-12/01   ·   27 декабря 2026 г.", m, 151, 12.5, muted);
                    Line(dc, m, 181, w - m, 181, line, 1.2);

                    Txt(dc, "ПЕРЕЧЕНЬ ПЕРЕДАННЫХ МАТЕРИАЛОВ", m, 207, 10, muted, SemiBold);
                    string[] lines = kind == 1
                        ? new string[]
                        {
                            "1.  Сканированный акт — 1 страница, 300 dpi, PDF.",
                            "2.  Приложение с перечнем работ — 1 страница, PNG.",
                            "3.  Копия описи вложений — 1 страница, JPG.",
                            "4.  Контрольный лист предпросмотра с областью сканирования."
                        }
                        : new string[]
                        {
                            "Акт сдачи-приёмки выполненных работ — на 1 л.",
                            "Приложение № 1 с перечнем материалов — на 1 л.",
                            "Опись вложений — на 1 л.",
                            "Резервная копия архива — 1 файл."
                        };
                    double y = 242;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        dc.DrawRoundedRectangle(B("#F4F6F9"), null, new Rect(m, y, cw, 54), 8, 8);
                        dc.DrawRoundedRectangle(B("#FFB454"), null, new Rect(m + 12, y + 14, 4, 26), 2, 2);
                        Txt(dc, lines[i], m + 29, y + 18, 12.5, ink, Regular);
                        y += 64;
                    }

                    y += 16;
                    Txt(dc, "ПАРАМЕТРЫ ДОКУМЕНТА", m, y, 10, muted, SemiBold);
                    y += 24;
                    dc.DrawRoundedRectangle(B("#FBF7F0"), new Pen(line, 1), new Rect(m, y, cw, 142), 10, 10);
                    string[,] meta = new string[,]
                    {
                        { "Формат страницы", kind == 1 ? "A4, книжная" : "A4, книжная" },
                        { "Разрешение", "300 dpi" },
                        { "Цветовой режим", kind == 1 ? "Цветное" : "Оттенки серого" },
                        { "Проверка", "WIA · предпросмотр · кадрирование" }
                    };
                    for (int r = 0; r < 4; r++)
                    {
                        Txt(dc, meta[r, 0], m + 18, y + 15 + r * 30, 11.5, muted);
                        Txt(dc, meta[r, 1], m + cw * 0.44, y + 15 + r * 30, 11.5, ink, SemiBold);
                        if (r < 3) Line(dc, m + 18, y + 38 + r * 30, w - m - 18, y + 38 + r * 30, line, 0.7);
                    }

                    y += 174;
                    Txt(dc, "Примечание", m, y, 12, ink, SemiBold);
                    Txt(dc, "Страница сформирована как демонстрационный образец для проверки интерфейса и экспорта. Она не является юридическим документом. Попробуйте повернуть страницу, изменить порядок страниц и сохранить весь документ в PDF, JPG или PNG.", m, y + 23, 12, ink, Regular, cw, TextAlignment.Left, 19);
                }

                Line(dc, m, h - 71, w - m, h - 71, line, 0.9);
                Txt(dc, "AI SOFT SCAN  ·  ДЕМОНСТРАЦИОННЫЙ ОБРАЗЕЦ", m, h - 56, 8.5, muted, SemiBold);
                Txt(dc, "Стр. " + (kind + 1) + " из 3", m, h - 56, 8.5, muted, Regular, cw, TextAlignment.Right);
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(pixelW, pixelH, dpi, dpi, PixelFormats.Pbgra32);
            rtb.Render(v);
            rtb.Freeze();
            return rtb;
        }

        public static void WriteJpeg(string path, BitmapSource source, int quality = 94)
        {
            JpegBitmapEncoder enc = new JpegBitmapEncoder();
            enc.QualityLevel = quality;
            enc.Frames.Add(BitmapFrame.Create(source));
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write)) enc.Save(fs);
        }

        public static void WritePng(string path, BitmapSource source)
        {
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(source));
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write)) enc.Save(fs);
        }
    }
}
