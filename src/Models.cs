using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media.Imaging;

namespace AISoftScan
{
    public enum ScanColorMode
    {
        Color = 1,
        Grayscale = 2,
        BlackWhite = 4
    }

    public enum ExportFormat
    {
        Pdf,
        Jpg,
        Png,
        Tiff
    }

    public enum ExportScope
    {
        AllPages,
        CurrentPage
    }

    public sealed class PaperFormat
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly double WidthMm;
        public readonly double HeightMm;

        private PaperFormat(string id, string displayName, double widthMm, double heightMm)
        {
            Id = id;
            DisplayName = displayName;
            WidthMm = widthMm;
            HeightMm = heightMm;
        }

        public static readonly PaperFormat A4 = new PaperFormat("A4", "A4", 210.0, 297.0);
        public static readonly PaperFormat A5 = new PaperFormat("A5", "A5", 148.0, 210.0);
        public static readonly PaperFormat A6 = new PaperFormat("A6", "A6", 105.0, 148.0);
        public static readonly PaperFormat Letter = new PaperFormat("Letter", "Letter", 215.9, 279.4);
        public static readonly PaperFormat B5 = new PaperFormat("B5", "B5", 176.0, 250.0);
        public static readonly PaperFormat Legal = new PaperFormat("Legal", "Legal", 215.9, 355.6);
        public static readonly PaperFormat Photo10x15 = new PaperFormat("Photo10x15", "10×15", 100.0, 150.0);
        public static readonly PaperFormat Photo13x18 = new PaperFormat("Photo13x18", "13×18", 130.0, 180.0);
        public static readonly PaperFormat Card90x50 = new PaperFormat("Card90x50", "90×50", 90.0, 50.0);

        public static readonly PaperFormat[] All = new PaperFormat[] { A4, A5, A6, B5, Letter, Legal, Photo10x15, Photo13x18, Card90x50 };

        public static PaperFormat Get(string id)
        {
            foreach (PaperFormat p in All)
            {
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return p;
            }
            return A4;
        }

        public string SizeLabel
        {
            get
            {
                return string.Format(CultureInfo.InvariantCulture, "{0}×{1} мм", FormatMm(WidthMm), FormatMm(HeightMm));
            }
        }

        private static string FormatMm(double value)
        {
            return Math.Abs(value - Math.Round(value)) < 0.05
                ? Math.Round(value).ToString("0", CultureInfo.InvariantCulture)
                : value.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }

    public sealed class ScanSettings
    {
        public int Dpi = 300;
        public ScanColorMode ColorMode = ScanColorMode.Color;
        public string PaperId = "A4";
        public bool Landscape = false;

        public PaperFormat Paper
        {
            get { return PaperFormat.Get(PaperId); }
        }

        public double AreaWidthMm
        {
            get { return Landscape ? Paper.HeightMm : Paper.WidthMm; }
        }

        public double AreaHeightMm
        {
            get { return Landscape ? Paper.WidthMm : Paper.HeightMm; }
        }

        public ScanSettings Clone()
        {
            ScanSettings copy = new ScanSettings();
            copy.Dpi = Dpi;
            copy.ColorMode = ColorMode;
            copy.PaperId = PaperId;
            copy.Landscape = Landscape;
            return copy;
        }

        public void Normalize()
        {
            if (Dpi != 200 && Dpi != 300 && Dpi != 400 && Dpi != 600) Dpi = 300;
            if (ColorMode != ScanColorMode.Color && ColorMode != ScanColorMode.Grayscale && ColorMode != ScanColorMode.BlackWhite)
                ColorMode = ScanColorMode.Color;
            PaperId = PaperFormat.Get(PaperId).Id;
        }

        public static string ColorModeTitle(ScanColorMode mode)
        {
            switch (mode)
            {
                case ScanColorMode.Grayscale: return "Оттенки серого";
                case ScanColorMode.BlackWhite: return "Чёрно-белое";
                default: return "Цветное";
            }
        }
    }

    public sealed class PageItem
    {
        public Guid Id = Guid.NewGuid();
        public BitmapSource Image;
        public int Dpi = 300;
        public ScanColorMode ColorMode = ScanColorMode.Color;
        public string SourceLabel = "A4";
        public string PaperName = "A4";
        public int Rotation = 0;
        public DateTime CreatedAt = DateTime.Now;

        public int RotatedWidth
        {
            get
            {
                if (Image == null) return 0;
                return IsQuarterTurn ? Image.PixelHeight : Image.PixelWidth;
            }
        }

        public int RotatedHeight
        {
            get
            {
                if (Image == null) return 0;
                return IsQuarterTurn ? Image.PixelWidth : Image.PixelHeight;
            }
        }

        private bool IsQuarterTurn
        {
            get
            {
                int r = ((Rotation % 360) + 360) % 360;
                return r == 90 || r == 270;
            }
        }

        public void RotateClockwise()
        {
            Rotation = ((Rotation + 90) % 360 + 360) % 360;
        }

        public void RotateCounterClockwise()
        {
            Rotation = ((Rotation - 90) % 360 + 360) % 360;
        }
    }

    public sealed class ScannerInfo
    {
        public string Id = string.Empty;
        public string Name = string.Empty;
        public string Manufacturer = string.Empty;
        public string Description = string.Empty;
        public string Port = string.Empty;
        public string Server = string.Empty;

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Name)) return Name.Trim();
                if (!string.IsNullOrWhiteSpace(Description)) return Description.Trim();
                return "WIA-сканер";
            }
        }

        public bool LooksLikeTarget
        {
            get
            {
                string s = ((Name ?? string.Empty) + " " + (Description ?? string.Empty) + " " + (Manufacturer ?? string.Empty)).ToLowerInvariant();
                return s.Contains("ma2001") || s.Contains("ma 2001") || s.Contains("kyocera") || s.Contains("kayocera");
            }
        }
    }

    public sealed class ScanArea
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        public static ScanArea Full(ScanSettings settings, int dpi)
        {
            int w = (int)Math.Round(settings.AreaWidthMm / 25.4 * dpi);
            int h = (int)Math.Round(settings.AreaHeightMm / 25.4 * dpi);
            ScanArea a = new ScanArea();
            a.X = 0;
            a.Y = 0;
            a.Width = Math.Max(16, w);
            a.Height = Math.Max(16, h);
            return a;
        }

        public static ScanArea Full(PaperFormat paper, bool landscape, int dpi)
        {
            ScanSettings s = new ScanSettings();
            s.PaperId = paper.Id;
            s.Landscape = landscape;
            return Full(s, dpi);
        }

        /// <summary>
        /// Область в координатах сенсора планшета. Сенсор всегда сканирует короткую сторону по X
        /// и длинную по Y; альбомная ориентация получается поворотом результата на 90° в приложении.
        /// Это исключает запрос ширины 297 мм у планшета с рабочим полем 210 × 297 мм.
        /// </summary>
        public static ScanArea SensorFull(ScanSettings settings, int dpi)
        {
            PaperFormat p = settings.Paper;
            ScanArea a = new ScanArea();
            a.X = 0;
            a.Y = 0;
            a.Width = Math.Max(16, (int)Math.Round(p.WidthMm / 25.4 * dpi));
            a.Height = Math.Max(16, (int)Math.Round(p.HeightMm / 25.4 * dpi));
            return a;
        }

        /// <summary>
        /// Переводит выделение на displayed-изображении (уже повёрнутом для альбомной ориентации)
        /// в координаты исходного сенсора WIA.
        /// </summary>
        public static ScanArea FromDisplayCrop(Rect crop, ScanSettings settings, int dpi)
        {
            ScanArea full = SensorFull(settings, dpi);
            double u0 = Math.Max(0.0, Math.Min(1.0, crop.Left));
            double v0 = Math.Max(0.0, Math.Min(1.0, crop.Top));
            double u1 = Math.Max(0.0, Math.Min(1.0, crop.Right));
            double v1 = Math.Max(0.0, Math.Min(1.0, crop.Bottom));
            if (u1 - u0 < 0.005 || v1 - v0 < 0.005) return full;
            if (!settings.Landscape)
            {
                int px = (int)Math.Round(u0 * full.Width);
                int py = (int)Math.Round(v0 * full.Height);
                int px2 = Math.Min(full.Width, (int)Math.Round(u1 * full.Width));
                int py2 = Math.Min(full.Height, (int)Math.Round(v1 * full.Height));
                ScanArea p = new ScanArea();
                p.X = px;
                p.Y = py;
                p.Width = Math.Max(16, px2 - px);
                p.Height = Math.Max(16, py2 - py);
                return p;
            }
            // Поворот сенсора на 90° по часовой стрелке:
            // display(u, v) = (1 - rawY/H, rawX/W)  =>  rawX = v*W, rawY = (1 - u)*H.
            int x1 = (int)Math.Round(v0 * full.Width);
            int x2 = Math.Min(full.Width, (int)Math.Round(v1 * full.Width));
            int y1 = (int)Math.Round((1.0 - u1) * full.Height);
            int y2 = Math.Min(full.Height, (int)Math.Round((1.0 - u0) * full.Height));
            ScanArea a = new ScanArea();
            a.X = Math.Max(0, Math.Min(full.Width - 16, x1));
            a.Y = Math.Max(0, Math.Min(full.Height - 16, y1));
            a.Width = Math.Max(16, x2 - x1);
            a.Height = Math.Max(16, y2 - y1);
            return a;
        }

        public static ScanArea FromNormalizedCrop(Rect crop, ScanSettings settings, int dpi)
        {
            ScanArea full = Full(settings, dpi);
            double left = Math.Max(0.0, Math.Min(1.0, crop.Left));
            double top = Math.Max(0.0, Math.Min(1.0, crop.Top));
            double right = Math.Max(0.0, Math.Min(1.0, crop.Right));
            double bottom = Math.Max(0.0, Math.Min(1.0, crop.Bottom));
            if (right - left < 0.005 || bottom - top < 0.005)
            {
                return full;
            }

            int x = (int)Math.Round(left * full.Width);
            int y = (int)Math.Round(top * full.Height);
            int x2 = (int)Math.Round(right * full.Width);
            int y2 = (int)Math.Round(bottom * full.Height);
            if (x2 > full.Width) x2 = full.Width;
            if (y2 > full.Height) y2 = full.Height;
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            ScanArea a = new ScanArea();
            a.X = x;
            a.Y = y;
            a.Width = Math.Max(16, x2 - x);
            a.Height = Math.Max(16, y2 - y);
            return a;
        }
    }

    public sealed class ScanRequest
    {
        public string DeviceId = string.Empty;
        public string DeviceName = string.Empty;
        public int Dpi = 300;
        public ScanColorMode Mode = ScanColorMode.Color;
        public ScanArea Area = new ScanArea();
        public bool PreviewOnly = false;
        public int Rotation = 0;

        public int WiaIntent
        {
            get { return (int)Mode; }
        }

        public ScanRequest Clone()
        {
            ScanRequest c = new ScanRequest();
            c.DeviceId = DeviceId;
            c.DeviceName = DeviceName;
            c.Dpi = Dpi;
            c.Mode = Mode;
            c.Area = new ScanArea();
            c.Area.X = Area.X;
            c.Area.Y = Area.Y;
            c.Area.Width = Area.Width;
            c.Area.Height = Area.Height;
            c.PreviewOnly = PreviewOnly;
            c.Rotation = Rotation;
            return c;
        }
    }

    public sealed class ExportPlan
    {
        public ExportFormat Format = ExportFormat.Pdf;
        public ExportScope Scope = ExportScope.AllPages;
        public string Folder = string.Empty;
        public string BaseName = string.Empty;
        public int SelectedIndex = 0;

        public string Extension
        {
            get
            {
                switch (Format)
                {
                    case ExportFormat.Jpg: return ".jpg";
                    case ExportFormat.Png: return ".png";
                    case ExportFormat.Tiff: return ".tiff";
                    default: return ".pdf";
                }
            }
        }

        public string FormatTitle
        {
            get
            {
                switch (Format)
                {
                    case ExportFormat.Jpg: return "JPG";
                    case ExportFormat.Png: return "PNG";
                    case ExportFormat.Tiff: return "TIFF";
                    default: return "PDF";
                }
            }
        }
    }

    public sealed class ExportResult
    {
        public List<string> Files = new List<string>();
        public int PageCount = 0;
        public ExportFormat Format = ExportFormat.Pdf;

        public string FirstFile
        {
            get { return Files.Count > 0 ? Files[0] : string.Empty; }
        }
    }
}
