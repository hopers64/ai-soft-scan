using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AISoftScan
{
    public static class Ico
    {
        public const string Scan = "M4 8 V5.5 A1.5 1.5 0 0 1 5.5 4 H8 M16 4 H18.5 A1.5 1.5 0 0 1 20 5.5 V8 M20 16 V18.5 A1.5 1.5 0 0 1 18.5 20 H16 M8 20 H5.5 A1.5 1.5 0 0 1 4 18.5 V16 M4 12 H20";
        public const string Shield = "M12 3 L20 6 V12 C20 16.5 16.5 19.5 12 21 C7.5 19.5 4 16.5 4 12 V6 Z M8.5 12.2 L11 14.7 L15.8 9.5";
        public const string Info = "M12 21 A9 9 0 1 0 12 3 A9 9 0 1 0 12 21 M12 11 V16 M12 7.4 V7.6";
        public const string Save = "M12 3 V15 M7.5 10.5 L12 15 L16.5 10.5 M4 20 H20";
        public const string DownloadIcon = "M12 3 V15 M7.5 10.5 L12 15 L16.5 10.5 M4 20 H20";
        public const string RotateLeft = "M5 4 V9 H10 M5.2 9 A8 8 0 1 1 6.7 17.3";
        public const string RotateRight = "M19 4 V9 H14 M18.8 9 A8 8 0 1 0 17.3 17.3";
        public const string Trash = "M4 7 H20 M9 7 V4 H15 V7 M6.5 7 L7.5 20 H16.5 L17.5 7 M10 11 V16 M14 11 V16";
        public const string Plus = "M12 5 V19 M5 12 H19";
        public const string X = "M6 6 L18 18 M18 6 L6 18";
        public const string ChevronLeft = "M15 5 L8 12 L15 19";
        public const string ChevronRight = "M9 5 L16 12 L9 19";
        public const string ZoomIn = "M11 18 A7 7 0 1 0 11 4 A7 7 0 1 0 11 18 M16 16 L21 21 M11 8 V14 M8 11 H14";
        public const string ZoomOut = "M11 18 A7 7 0 1 0 11 4 A7 7 0 1 0 11 18 M16 16 L21 21 M8 11 H14";
        public const string Fit = "M9 4 V9 H4 M15 4 V9 H20 M9 20 V15 H4 M15 20 V15 H20";
        public const string Check = "M5 12.5 L10 17.5 L19 7";
        public const string Alert = "M12 3.5 L22 20 H2 Z M12 9 V14 M12 17 V17.25";
        public const string CircleCheck = "M12 21 A9 9 0 1 0 12 3 A9 9 0 1 0 12 21 M8 12.3 L10.8 15 L16 9.5";
        public const string Printer = "M6 9 V4 H18 V9 M6 17 H4 V9 H20 V17 H18 M7 14 H17 V21 H7 Z M16.5 12.5 H16.6";
        public const string Refresh = "M20 5 V10 H15 M4 19 V14 H9 M19 10 A7.5 7.5 0 0 0 5.5 7 M5 14 A7.5 7.5 0 0 0 18.5 17";
        public const string Folder = "M3 6.5 A1.5 1.5 0 0 1 4.5 5 H9 L11.5 8 H19.5 A1.5 1.5 0 0 1 21 9.5 V18 A1.5 1.5 0 0 1 19.5 19.5 H4.5 A1.5 1.5 0 0 1 3 18 Z";
        public const string Sliders = "M4 7 H12 M16 7 H20 M4 17 H8 M12 17 H20 M14 4 V10 M10 14 V20";
        public const string ArrowLeft = "M20 12 H4 M9 7 L4 12 L9 17";
        public const string ArrowRight = "M4 12 H20 M15 7 L20 12 L15 17";
        public const string Copy = "M8 8 H20 V20 H8 Z M4 16 V4 H16";
        public const string External = "M14 4 H20 V10 M20 4 L11 13 M10 6 H5 V19 H18 V14";
        public const string Preview = "M2 12 C5 6 9 4 12 4 C15 4 19 6 22 12 C19 18 15 20 12 20 C9 20 5 18 2 12 Z M12 15 A3 3 0 1 0 12 9 A3 3 0 1 0 12 15";
        public const string Image = "M4 5 H20 V19 H4 Z M4 16 L9 11 L13 15 L16 12 L20 16 M8 9.5 A1 1 0 1 0 8 7.5 A1 1 0 1 0 8 9.5";
        public const string Document = "M6 3 H14 L18 7 V21 H6 Z M14 3 V7 H18 M9 12 H15 M9 16 H15";
        public const string ShieldCheck = "M12 3 L20 6 V12 C20 16.5 16.5 19.5 12 21 C7.5 19.5 4 16.5 4 12 V6 Z M8.5 12.2 L11 14.7 L15.8 9.5";
        public const string Wrench = "M14.5 6.5 A4.5 4.5 0 0 0 8.6 11.8 L3.5 16.9 L7.1 20.5 L12.2 15.4 A4.5 4.5 0 0 0 17.5 9.5 L14.8 12.2 L11.8 9.2 Z";
        public const string Minus = "M5 12 H19";
        public const string Clock = "M12 21 A9 9 0 1 0 12 3 A9 9 0 1 0 12 21 M12 7 V12 L15.5 14";
    }

    public sealed class Icon : FrameworkElement
    {
        public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
            typeof(Icon), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits));
        public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
            "StrokeThickness", typeof(double), typeof(Icon), new FrameworkPropertyMetadata(1.7, FrameworkPropertyMetadataOptions.AffectsRender));

        private readonly Geometry _geometry;

        public Icon(string data, double size)
        {
            _geometry = Geometry.Parse(data);
            _geometry.Freeze();
            Width = size;
            Height = size;
            IsHitTestVisible = false;
            Focusable = false;
            SnapsToDevicePixels = false;
            RenderOptions.SetEdgeMode(this, EdgeMode.Unspecified);
        }

        public Brush Foreground
        {
            get { return (Brush)GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
        }

        public double StrokeThickness
        {
            get { return (double)GetValue(StrokeThicknessProperty); }
            set { SetValue(StrokeThicknessProperty, value); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double scale = Math.Min(ActualWidth, ActualHeight) / 24.0;
            if (scale <= 0) return;
            double dx = (ActualWidth - 24.0 * scale) / 2.0;
            double dy = (ActualHeight - 24.0 * scale) / 2.0;
            Pen pen = new Pen(Foreground ?? Brushes.White, StrokeThickness);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
            pen.Freeze();
            dc.PushTransform(new TranslateTransform(dx, dy));
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.DrawGeometry(null, pen, _geometry);
            dc.Pop();
            dc.Pop();
        }
    }

    public static class Ui
    {
        public static Brush Res(string key)
        {
            object value = Application.Current.Resources[key];
            return value as Brush ?? Brushes.White;
        }

        public static SolidColorBrush Hex(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }

        public static Icon Icon(string data, double size, Brush foreground = null, double thickness = 1.7)
        {
            Icon icon = new Icon(data, size);
            icon.StrokeThickness = thickness;
            if (foreground != null) icon.Foreground = foreground;
            return icon;
        }

        public static TextBlock Text(string text, string styleKey)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            if (Application.Current.Resources.Contains(styleKey)) tb.Style = (Style)Application.Current.Resources[styleKey];
            if (styleKey == "Text.Caption")
            {
                // Разреженные технические подписи.
                tb.Typography.Capitals = FontCapitals.AllSmallCaps;
            }
            return tb;
        }

        public static StackPanel ButtonContent(string iconData, string text, double iconSize = 18, double gap = 9)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(new Icon(iconData, iconSize));
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Margin = new Thickness(gap, 0, 0, 0);
            tb.VerticalAlignment = VerticalAlignment.Center;
            tb.FontWeight = FontWeights.SemiBold;
            sp.Children.Add(tb);
            return sp;
        }

        public static Button PrimaryButton(string iconData, string text, double height = 46)
        {
            Button b = new Button();
            b.Style = (Style)Application.Current.Resources["PrimaryButton"];
            b.Height = height;
            b.Content = ButtonContent(iconData, text, 18);
            return b;
        }

        public static Button SecondaryButton(string iconData, string text, double height = 44)
        {
            Button b = new Button();
            b.Style = (Style)Application.Current.Resources["SecondaryButton"];
            b.Height = height;
            b.Content = ButtonContent(iconData, text, 17);
            return b;
        }

        public static Button GhostButton(string iconData, string text)
        {
            Button b = new Button();
            b.Style = (Style)Application.Current.Resources["GhostButton"];
            b.Content = ButtonContent(iconData, text, 16, 7);
            return b;
        }

        public static Button IconButton(string iconData, string tooltip, bool danger = false, double size = 36)
        {
            Button b = new Button();
            b.Style = (Style)Application.Current.Resources[danger ? "DangerIconButton" : "IconButton"];
            b.Content = new Icon(iconData, 19);
            b.ToolTip = tooltip;
            b.Width = size;
            b.Height = size;
            AutomationProperties.SetName(b, tooltip);
            return b;
        }

        public static Border Separator(double marginX = 4, double marginY = 0)
        {
            Border b = new Border();
            b.Width = 1;
            b.Background = Res("BorderSoft");
            b.Margin = new Thickness(marginX, marginY, marginX, marginY);
            return b;
        }

        public static Brush DottedBackground()
        {
            DrawingGroup dg = new DrawingGroup();
            GeometryDrawing bg = new GeometryDrawing(Res("CanvasBg"), null, new RectangleGeometry(new Rect(0, 0, 22, 22)));
            SolidColorBrush dot = ((SolidColorBrush)Res("BorderSoft")).Clone();
            dot.Opacity = 0.75;
            dot.Freeze();
            GeometryDrawing dotDraw = new GeometryDrawing(dot, null, new EllipseGeometry(new Point(4, 4), 1.05, 1.05));
            dg.Children.Add(bg);
            dg.Children.Add(dotDraw);
            DrawingBrush brush = new DrawingBrush(dg);
            brush.TileMode = TileMode.Tile;
            brush.Viewport = new Rect(0, 0, 22, 22);
            brush.ViewportUnits = BrushMappingMode.Absolute;
            brush.Stretch = Stretch.None;
            brush.Freeze();
            return brush;
        }

        public static Border Card(Brush background = null, Thickness? padding = null, double radius = 16)
        {
            Border b = new Border();
            b.Background = background ?? Res("Surface");
            b.BorderBrush = Res("BorderSoft");
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(radius);
            b.Padding = padding ?? new Thickness(18);
            return b;
        }

        public static Viewbox Logo(double size)
        {
            Canvas c = new Canvas();
            c.Width = 64;
            c.Height = 64;
            Rectangle bg = new Rectangle();
            bg.Width = 64;
            bg.Height = 64;
            bg.RadiusX = 13;
            bg.RadiusY = 13;
            bg.Fill = Res("AccentGradient");
            c.Children.Add(bg);

            System.Windows.Shapes.Path brackets = new System.Windows.Shapes.Path();
            brackets.Data = Geometry.Parse("M19 28 V22 A3 3 0 0 1 22 19 H28 M36 19 H42 A3 3 0 0 1 45 22 V28 M45 36 V42 A3 3 0 0 1 42 45 H36 M28 45 H22 A3 3 0 0 1 19 42 V36");
            brackets.Stroke = Hex("#FFFFFF");
            brackets.StrokeThickness = 4.0;
            brackets.StrokeStartLineCap = PenLineCap.Round;
            brackets.StrokeEndLineCap = PenLineCap.Round;
            brackets.StrokeLineJoin = PenLineJoin.Round;
            c.Children.Add(brackets);

            System.Windows.Shapes.Path beam = new System.Windows.Shapes.Path();
            beam.Data = Geometry.Parse("M15 32 H46");
            beam.Stroke = Hex("#FFFFFF");
            beam.StrokeThickness = 3.8;
            beam.StrokeStartLineCap = PenLineCap.Round;
            beam.StrokeEndLineCap = PenLineCap.Round;
            c.Children.Add(beam);

            Ellipse bulb = new Ellipse();
            bulb.Width = 7.5;
            bulb.Height = 7.5;
            bulb.Fill = Hex("#DCEBFF");
            Canvas.SetLeft(bulb, 44.2);
            Canvas.SetTop(bulb, 28.2);
            c.Children.Add(bulb);

            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            vb.Child = c;
            vb.Stretch = Stretch.Uniform;
            RenderOptions.SetBitmapScalingMode(vb, BitmapScalingMode.HighQuality);
            return vb;
        }

        public static Border Dot(Brush brush, double size = 8)
        {
            Border b = new Border();
            b.Width = size;
            b.Height = size;
            b.CornerRadius = new CornerRadius(size / 2);
            b.Background = brush;
            b.VerticalAlignment = VerticalAlignment.Center;
            return b;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int size);

        public static void ApplyLightTitleBar(Window window)
        {
            window.SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    int enabled = 0;
                    int r = DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int));
                    if (r != 0) DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
                }
                catch { }
            };
        }

        public static void ApplyTitleBarTheme(Window window, bool dark)
        {
            window.SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(window).Handle;
                    int enabled = dark ? 1 : 0;
                    int r = DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int));
                    if (r != 0) DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
                }
                catch { }
            };
        }

        public static void RevealWindow(Window window)
        {
            try
            {
                if (!SystemParameters.ClientAreaAnimation) return;
                window.Opacity = 0;
                window.ContentRendered += delegate
                {
                    DoubleAnimation anim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
                    anim.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                    window.BeginAnimation(Window.OpacityProperty, anim);
                };
            }
            catch { }
        }

        public static void ShowInExplorer(string filePath)
        {
            try
            {
                if (!string.IsNullOrEmpty(filePath) && System.IO.File.Exists(filePath))
                {
                    ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "/select,\"" + filePath + "\"");
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
            }
            catch (Exception ex) { Log.Error("Не удалось открыть проводник", ex); }
        }

        public static void OpenFolder(string folder)
        {
            try
            {
                if (!string.IsNullOrEmpty(folder) && System.IO.Directory.Exists(folder))
                {
                    ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "\"" + folder + "\"");
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
            }
            catch (Exception ex) { Log.Error("Не удалось открыть папку", ex); }
        }
    }

    public sealed class ScanIllustration : Grid
    {
        private TranslateTransform _beamTransform;

        public ScanIllustration(double width = 250, double height = 300, bool animate = true)
        {
            Width = width;
            Height = height;
            IsHitTestVisible = false;

            Ellipse glow = new Ellipse();
            glow.Width = width * 0.92;
            glow.Height = height * 0.8;
            glow.HorizontalAlignment = HorizontalAlignment.Center;
            glow.VerticalAlignment = VerticalAlignment.Center;
            RadialGradientBrush rgb = new RadialGradientBrush();
            rgb.GradientStops.Add(new GradientStop(Color.FromArgb(44, 255, 180, 84), 0));
            rgb.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 180, 84), 1));
            glow.Fill = rgb;
            Children.Add(glow);

            Grid stage = new Grid();
            stage.Width = width * 0.8;
            stage.Height = height * 0.86;
            stage.HorizontalAlignment = HorizontalAlignment.Center;
            stage.VerticalAlignment = VerticalAlignment.Center;
            Children.Add(stage);

            Border page = new Border();
            page.Width = width * 0.62;
            page.Height = height * 0.78;
            page.Background = Ui.Hex("#FFFFFF");
            page.CornerRadius = new CornerRadius(4);
            page.HorizontalAlignment = HorizontalAlignment.Center;
            page.VerticalAlignment = VerticalAlignment.Center;
            page.RenderTransformOrigin = new Point(0.5, 0.5);
            page.RenderTransform = new RotateTransform(-4.5);
            page.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Direction = 300, Opacity = 0.18 };
            page.ClipToBounds = true;

            StackPanel lines = new StackPanel();
            lines.Margin = new Thickness(18, 20, 18, 12);
            Border tab = new Border();
            tab.Width = 46;
            tab.Height = 5;
            tab.CornerRadius = new CornerRadius(2.5);
            tab.Background = Ui.Hex("#1C5AA6");
            tab.HorizontalAlignment = HorizontalAlignment.Left;
            tab.Margin = new Thickness(0, 0, 0, 14);
            lines.Children.Add(tab);

            Border title = new Border();
            title.Width = width * 0.37;
            title.Height = 10;
            title.CornerRadius = new CornerRadius(3);
            title.Background = Ui.Hex("#33465B");
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.Margin = new Thickness(0, 0, 0, 17);
            lines.Children.Add(title);

            double[] widths = new double[] { 0.9, 0.76, 0.95, 0.64 };
            int[] heights = new int[] { 4, 4, 4, 4 };
            for (int i = 0; i < widths.Length; i++)
            {
                Border line = new Border();
                line.Width = width * 0.5 * widths[i];
                line.Height = heights[i];
                line.CornerRadius = new CornerRadius(2);
                line.Background = Ui.Hex(i == 0 ? "#AEB8C5" : "#DCE2E9");
                line.HorizontalAlignment = HorizontalAlignment.Left;
                line.Margin = new Thickness(0, 0, 0, 10);
                lines.Children.Add(line);
            }

            Grid table = new Grid();
            table.Margin = new Thickness(0, 8, 0, 0);
            table.Width = width * 0.5;
            table.Height = 62;
            table.HorizontalAlignment = HorizontalAlignment.Left;
            for (int r = 0; r < 4; r++)
            {
                Border row = new Border();
                row.Height = 1;
                row.Background = Ui.Hex("#DDE3EA");
                row.VerticalAlignment = VerticalAlignment.Top;
                row.Margin = new Thickness(0, r * 19, 0, 0);
                table.Children.Add(row);
            }
            for (int c = 0; c < 3; c++)
            {
                Border col = new Border();
                col.Width = 1;
                col.Background = Ui.Hex("#DDE3EA");
                col.HorizontalAlignment = HorizontalAlignment.Left;
                col.Margin = new Thickness(c == 0 ? 0 : (c == 1 ? 78 : 142), 0, 0, 0);
                table.Children.Add(col);
            }
            lines.Children.Add(table);

            Border footer = new Border();
            footer.Width = width * 0.26;
            footer.Height = 4;
            footer.CornerRadius = new CornerRadius(2);
            footer.Background = Ui.Hex("#DCE2E9");
            footer.HorizontalAlignment = HorizontalAlignment.Right;
            footer.Margin = new Thickness(0, 16, 0, 0);
            lines.Children.Add(footer);
            page.Child = lines;
            stage.Children.Add(page);

            Border beam = new Border();
            beam.Width = width * 0.74;
            beam.Height = 3;
            beam.CornerRadius = new CornerRadius(1.5);
            beam.Background = Ui.Res("ScanBeamBrush");
            beam.VerticalAlignment = VerticalAlignment.Center;
            beam.HorizontalAlignment = HorizontalAlignment.Center;
            beam.IsHitTestVisible = false;
            beam.Effect = new DropShadowEffect { Color = Ui.Hex("#1C5AA6").Color, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.35 };
            _beamTransform = new TranslateTransform(0, 0);
            beam.RenderTransform = _beamTransform;
            stage.Children.Add(beam);

            Loaded += delegate
            {
                if (!animate || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast) return;
                DoubleAnimation anim = new DoubleAnimation(-(height * 0.31), height * 0.31, TimeSpan.FromMilliseconds(2100));
                anim.AutoReverse = true;
                anim.RepeatBehavior = RepeatBehavior.Forever;
                anim.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
                _beamTransform.BeginAnimation(TranslateTransform.YProperty, anim);
            };
        }
    }

    public sealed class CropOverlay : Canvas
    {
        private enum DragMode { None, New, Move, N, S, E, W, NE, NW, SE, SW }

        public event EventHandler CropChanged;

        private Rect _crop = new Rect(0, 0, 1, 1);
        private double _dispW = 1, _dispH = 1;
        private readonly System.Windows.Shapes.Path _dim;
        private readonly Rectangle _border;
        private readonly Line _guideV1, _guideV2, _guideH1, _guideH2;
        private readonly Rectangle[] _handles = new Rectangle[8];
        private DragMode _drag = DragMode.None;
        private Point _startPoint;
        private Rect _startCrop;
        private const double Tol = 12;
        private const double MinPx = 24;

        public CropOverlay()
        {
            Background = Brushes.Transparent;
            ClipToBounds = false;
            Focusable = false;
            ToolTip = "Перетаскивайте маркеры, чтобы выбрать область. Внутри рамки — перемещение.";
            ToolTipService.SetInitialShowDelay(this, 500);
            AutomationProperties.SetName(this, "Выделение области сканирования");

            _dim = new System.Windows.Shapes.Path();
            _dim.Fill = Ui.Hex("#7018202C");
            _dim.IsHitTestVisible = false;
            Children.Add(_dim);

            _border = new Rectangle();
            _border.Stroke = Ui.Res("Accent");
            _border.StrokeThickness = 2;
            _border.Fill = Brushes.Transparent;
            _border.IsHitTestVisible = false;
            Children.Add(_border);

            _guideV1 = MakeGuide();
            _guideV2 = MakeGuide();
            _guideH1 = MakeGuide();
            _guideH2 = MakeGuide();
            Children.Add(_guideV1);
            Children.Add(_guideV2);
            Children.Add(_guideH1);
            Children.Add(_guideH2);

            for (int i = 0; i < _handles.Length; i++)
            {
                Rectangle h = new Rectangle();
                h.Width = 11;
                h.Height = 11;
                h.RadiusX = 2.5;
                h.RadiusY = 2.5;
                h.Fill = Ui.Res("Accent");
                h.Stroke = Ui.Hex("#FFFFFF");
                h.StrokeThickness = 2;
                h.IsHitTestVisible = false;
                _handles[i] = h;
                Children.Add(h);
            }

            MouseLeftButtonDown += OnDown;
            MouseMove += OnMove;
            MouseLeftButtonUp += OnUp;
            LostMouseCapture += delegate { _drag = DragMode.None; UpdateCursor(null); };
            MouseLeave += delegate { if (_drag == DragMode.None) Cursor = Cursors.Arrow; };
        }

        private static Line MakeGuide()
        {
            Line l = new Line();
            l.Stroke = Ui.Hex("#B31C5AA6");
            l.StrokeThickness = 1;
            l.StrokeDashArray = new DoubleCollection(new double[] { 3, 4 });
            l.IsHitTestVisible = false;
            return l;
        }

        public Rect Crop
        {
            get { return _crop; }
        }

        public void ResetCrop()
        {
            _crop = new Rect(0, 0, 1, 1);
            Redraw();
        }

        public void SetDisplaySize(double width, double height)
        {
            _dispW = Math.Max(1, width);
            _dispH = Math.Max(1, height);
            Width = _dispW;
            Height = _dispH;
            Redraw();
        }

        private Rect PixelRect()
        {
            return new Rect(_crop.X * _dispW, _crop.Y * _dispH, _crop.Width * _dispW, _crop.Height * _dispH);
        }

        private void Redraw()
        {
            if (_dispW <= 1 || _dispH <= 1) return;
            Rect full = new Rect(0, 0, _dispW, _dispH);
            Rect sel = PixelRect();
            sel.Intersect(full);
            CombinedGeometry cg = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(sel));
            _dim.Data = cg;

            _border.Width = Math.Max(0, sel.Width);
            _border.Height = Math.Max(0, sel.Height);
            SetLeft(_border, sel.Left);
            SetTop(_border, sel.Top);

            double gx1 = sel.Left + sel.Width / 3.0, gx2 = sel.Left + sel.Width * 2.0 / 3.0;
            double gy1 = sel.Top + sel.Height / 3.0, gy2 = sel.Top + sel.Height * 2.0 / 3.0;
            SetLine(_guideV1, gx1, sel.Top + 1, gx1, sel.Bottom - 1);
            SetLine(_guideV2, gx2, sel.Top + 1, gx2, sel.Bottom - 1);
            SetLine(_guideH1, sel.Left + 1, gy1, sel.Right - 1, gy1);
            SetLine(_guideH2, sel.Left + 1, gy2, sel.Right - 1, gy2);
            bool guides = sel.Width > 90 && sel.Height > 90;
            Visibility gv = guides ? Visibility.Visible : Visibility.Collapsed;
            _guideV1.Visibility = gv;
            _guideV2.Visibility = gv;
            _guideH1.Visibility = gv;
            _guideH2.Visibility = gv;

            Point[] pts = new Point[]
            {
                new Point(sel.Left, sel.Top), new Point(sel.Left + sel.Width / 2, sel.Top), new Point(sel.Right, sel.Top),
                new Point(sel.Right, sel.Top + sel.Height / 2), new Point(sel.Right, sel.Bottom),
                new Point(sel.Left + sel.Width / 2, sel.Bottom), new Point(sel.Left, sel.Bottom), new Point(sel.Left, sel.Top + sel.Height / 2)
            };
            for (int i = 0; i < _handles.Length; i++)
            {
                SetLeft(_handles[i], pts[i].X - 5.5);
                SetTop(_handles[i], pts[i].Y - 5.5);
            }
        }

        private static void SetLine(Line line, double x1, double y1, double x2, double y2)
        {
            line.X1 = x1; line.Y1 = y1; line.X2 = x2; line.Y2 = y2;
        }

        private void RaiseChanged()
        {
            EventHandler h = CropChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private static double Clamp(double v, double min, double max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private DragMode HitTest(Point p)
        {
            Rect s = PixelRect();
            double l = s.Left, t = s.Top, r = s.Right, b = s.Bottom;
            if (Math.Abs(p.X - l) <= Tol && Math.Abs(p.Y - t) <= Tol) return DragMode.NW;
            if (Math.Abs(p.X - r) <= Tol && Math.Abs(p.Y - t) <= Tol) return DragMode.NE;
            if (Math.Abs(p.X - r) <= Tol && Math.Abs(p.Y - b) <= Tol) return DragMode.SE;
            if (Math.Abs(p.X - l) <= Tol && Math.Abs(p.Y - b) <= Tol) return DragMode.SW;
            if (Math.Abs(p.X - l) <= Tol && p.Y >= t - Tol && p.Y <= b + Tol) return DragMode.W;
            if (Math.Abs(p.X - r) <= Tol && p.Y >= t - Tol && p.Y <= b + Tol) return DragMode.E;
            if (Math.Abs(p.Y - t) <= Tol && p.X >= l - Tol && p.X <= r + Tol) return DragMode.N;
            if (Math.Abs(p.Y - b) <= Tol && p.X >= l - Tol && p.X <= r + Tol) return DragMode.S;
            if (p.X > l && p.X < r && p.Y > t && p.Y < b) return DragMode.Move;
            return DragMode.None;
        }

        private void UpdateCursor(DragMode? mode)
        {
            DragMode m = mode ?? HitTest(Mouse.GetPosition(this));
            switch (m)
            {
                case DragMode.NW: case DragMode.SE: Cursor = Cursors.SizeNWSE; break;
                case DragMode.NE: case DragMode.SW: Cursor = Cursors.SizeNESW; break;
                case DragMode.N: case DragMode.S: Cursor = Cursors.SizeNS; break;
                case DragMode.E: case DragMode.W: Cursor = Cursors.SizeWE; break;
                case DragMode.Move: Cursor = Cursors.SizeAll; break;
                case DragMode.New: Cursor = Cursors.Cross; break;
                default: Cursor = Cursors.Arrow; break;
            }
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (_dispW <= 1) return;
            Point p = e.GetPosition(this);
            DragMode hit = HitTest(p);
            _startPoint = p;
            _startCrop = _crop;
            if (hit == DragMode.None)
            {
                _drag = DragMode.New;
                Point n = new Point(Clamp(p.X / _dispW, 0, 1), Clamp(p.Y / _dispH, 0, 1));
                _crop = new Rect(n, new Size(0, 0));
            }
            else
            {
                _drag = hit;
            }
            CaptureMouse();
            UpdateCursor(_drag);
            e.Handled = true;
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (_dispW <= 1) return;
            Point p = e.GetPosition(this);
            if (_drag == DragMode.None)
            {
                UpdateCursor(null);
                return;
            }
            double dx = p.X - _startPoint.X;
            double dy = p.Y - _startPoint.Y;
            double minW = Math.Max(MinPx / _dispW, 0.025);
            double minH = Math.Max(MinPx / _dispH, 0.025);

            if (_drag == DragMode.New)
            {
                double nx = Clamp(p.X / _dispW, 0, 1);
                double ny = Clamp(p.Y / _dispH, 0, 1);
                double sx = Clamp(_startPoint.X / _dispW, 0, 1);
                double sy = Clamp(_startPoint.Y / _dispH, 0, 1);
                double x = Math.Min(sx, nx), y = Math.Min(sy, ny);
                double w = Math.Abs(nx - sx), h = Math.Abs(ny - sy);
                if (w >= minW && h >= minH) _crop = new Rect(x, y, w, h);
            }
            else if (_drag == DragMode.Move)
            {
                double x = Clamp(_startCrop.X + dx / _dispW, 0, 1 - _startCrop.Width);
                double y = Clamp(_startCrop.Y + dy / _dispH, 0, 1 - _startCrop.Height);
                _crop = new Rect(x, y, _startCrop.Width, _startCrop.Height);
            }
            else
            {
                double l = _startCrop.Left * _dispW, t = _startCrop.Top * _dispH, r = _startCrop.Right * _dispW, b = _startCrop.Bottom * _dispH;
                double minPxW = Math.Max(MinPx, minW * _dispW), minPxH = Math.Max(MinPx, minH * _dispH);
                if (_drag == DragMode.W || _drag == DragMode.NW || _drag == DragMode.SW) l = Clamp(l + dx, 0, r - minPxW);
                if (_drag == DragMode.E || _drag == DragMode.NE || _drag == DragMode.SE) r = Clamp(r + dx, l + minPxW, _dispW);
                if (_drag == DragMode.N || _drag == DragMode.NW || _drag == DragMode.NE) t = Clamp(t + dy, 0, b - minPxH);
                if (_drag == DragMode.S || _drag == DragMode.SW || _drag == DragMode.SE) b = Clamp(b + dy, t + minPxH, _dispH);
                _crop = new Rect(Clamp(l / _dispW, 0, 1), Clamp(t / _dispH, 0, 1), Math.Max(0, (r - l) / _dispW), Math.Max(0, (b - t) / _dispH));
            }
            Redraw();
            RaiseChanged();
            e.Handled = true;
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (_drag == DragMode.None) return;
            _drag = DragMode.None;
            if (IsMouseCaptured) ReleaseMouseCapture();
            // Слишком маленькая новая рамка отменяется.
            if (_crop.Width * _dispW < MinPx || _crop.Height * _dispH < MinPx)
            {
                _crop = _startCrop;
                Redraw();
            }
            UpdateCursor(null);
            RaiseChanged();
            e.Handled = true;
        }
    }

    public sealed class DocumentViewport : Grid
    {
        public event EventHandler ZoomChanged;
        public event EventHandler CropChanged;

        private readonly ScrollViewer _scroll;
        private readonly Grid _stage;
        private readonly Image _image;
        private readonly CropOverlay _overlay;
        private double _naturalW = 1, _naturalH = 1;
        private double _zoom = 1;
        private bool _fitMode = true;
        private bool _hasContent = false;

        public DocumentViewport()
        {
            ClipToBounds = true;
            Background = Ui.DottedBackground();
            Focusable = false;

            _scroll = new ScrollViewer();
            _scroll.Background = Brushes.Transparent;
            _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _scroll.PanningMode = PanningMode.None;
            _scroll.Focusable = false;
            _scroll.Padding = new Thickness(0);
            Children.Add(_scroll);

            _stage = new Grid();
            _stage.Margin = new Thickness(44);
            _stage.HorizontalAlignment = HorizontalAlignment.Center;
            _stage.VerticalAlignment = VerticalAlignment.Center;
            _scroll.Content = _stage;

            _image = new Image();
            _image.Stretch = Stretch.Fill;
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
            _image.IsHitTestVisible = false;
            _stage.Children.Add(_image);

            _overlay = new CropOverlay();
            _overlay.Visibility = Visibility.Collapsed;
            _overlay.CropChanged += delegate
            {
                EventHandler h = CropChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            _stage.Children.Add(_overlay);

            _scroll.SizeChanged += delegate
            {
                if (_hasContent && _fitMode) ApplyZoom(ComputeFit());
            };
            PreviewMouseWheel += OnWheel;
        }

        public CropOverlay Overlay { get { return _overlay; } }
        public double Zoom { get { return _zoom; } }
        public int ZoomPercent { get { return (int)Math.Round(_zoom * 100.0); } }
        public bool IsFitMode { get { return _fitMode; } }
        public bool HasContent { get { return _hasContent; } }

        public void SetDocument(System.Windows.Media.Imaging.BitmapSource image, int dpi, bool cropEnabled)
        {
            if (image == null) throw new ArgumentNullException("image");
            _image.Source = image;
            int d = dpi > 0 ? dpi : 96;
            _naturalW = image.PixelWidth * 96.0 / d;
            _naturalH = image.PixelHeight * 96.0 / d;
            _overlay.Visibility = cropEnabled ? Visibility.Visible : Visibility.Collapsed;
            if (cropEnabled) _overlay.ResetCrop();
            _fitMode = true;
            _hasContent = true;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                ApplyZoom(ComputeFit());
                _scroll.ScrollToVerticalOffset(0);
                _scroll.ScrollToHorizontalOffset(0);
            }), System.Windows.Threading.DispatcherPriority.Loaded);
            RaiseZoom();
        }

        public void Clear()
        {
            _image.Source = null;
            _overlay.Visibility = Visibility.Collapsed;
            _hasContent = false;
            RaiseZoom();
        }

        private double ComputeFit()
        {
            double aw = _scroll.ActualWidth;
            double ah = _scroll.ActualHeight;
            if (aw < 40 && ActualWidth > 0) aw = ActualWidth;
            if (ah < 40 && ActualHeight > 0) ah = ActualHeight;
            double availW = Math.Max(60, aw - 100);
            double availH = Math.Max(60, ah - 100);
            double z = Math.Min(availW / _naturalW, availH / _naturalH);
            if (double.IsNaN(z) || double.IsInfinity(z) || z <= 0) z = 0.5;
            return ClampZoom(z);
        }

        private static double ClampZoom(double z)
        {
            return Math.Max(0.05, Math.Min(4.0, z));
        }

        private void ApplyZoom(double zoom)
        {
            _zoom = ClampZoom(zoom);
            double w = Math.Max(1, _naturalW * _zoom);
            double h = Math.Max(1, _naturalH * _zoom);
            _image.Width = w;
            _image.Height = h;
            _overlay.Width = w;
            _overlay.Height = h;
            _overlay.SetDisplaySize(w, h);
            RaiseZoom();
        }

        private void RaiseZoom()
        {
            EventHandler h = ZoomChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        public void ZoomToFit()
        {
            _fitMode = true;
            ApplyZoom(ComputeFit());
        }

        public void SetZoom(double zoom)
        {
            _fitMode = false;
            ApplyZoom(zoom);
        }

        public void ZoomIn()
        {
            _fitMode = false;
            ApplyZoom(_zoom * 1.2);
        }

        public void ZoomOut()
        {
            _fitMode = false;
            ApplyZoom(_zoom / 1.2);
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_hasContent) return;
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (e.Delta > 0) ZoomIn(); else ZoomOut();
                e.Handled = true;
            }
        }
    }

}
