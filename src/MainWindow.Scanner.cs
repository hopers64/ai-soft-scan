using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AISoftScan
{
    public sealed partial class MainWindow
    {
        private Grid _scannerView;
        private DocumentViewport _viewport;
        private Grid _emptyState;
        private Border _filmHost;
        private StackPanel _filmStrip;
        private TextBlock _filmCountText;
        private Grid _progressOverlay;
        private TextBlock _progressTitle;
        private TextBlock _progressStage;
        private TextBlock _progressSub;
        private Button _cancelScanButton;
        private Button _scanButton;
        private Button _previewButton;
        private Border _deviceDot;
        private TextBlock _deviceNameText;
        private TextBlock _deviceSubText;
        private Button _deviceRefreshButton;
        private TextBlock _estimateText;
        private TextBlock _estimateDetail;
        private TextBlock _previewStateText;
        private TextBlock _pageInfoText;
        private TextBlock _zoomText;
        private Border _zoomPanel;
        private Border _previewBadge;
        private Border _previewTip;
        private Button _btnRotateLeft;
        private Button _btnRotateRight;
        private Button _btnMoveLeft;
        private Button _btnMoveRight;
        private Button _btnDelete;
        private Button _btnPrint;
        private StackPanel _settingsPanel;

        private readonly List<RadioButton> _dpiRadios = new List<RadioButton>();
        private readonly List<RadioButton> _colorRadios = new List<RadioButton>();
        private readonly List<RadioButton> _paperRadios = new List<RadioButton>();
        private readonly List<RadioButton> _orientationRadios = new List<RadioButton>();
        private int _previewDpi = 200;
        private PageItem _lastDeletedPage;
        private int _lastDeletedIndex = -1;

        private void BuildScannerView()
        {
            _scannerView.Background = Brushes.Transparent;
            _scannerView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _scannerView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(332) });

            BuildScannerWorkspace();
            BuildSettingsPanel();

            _viewport.ZoomChanged += delegate { UpdateZoomText(); };
            _viewport.CropChanged += delegate { UpdatePreviewCropInfo(); };
            UpdateToolbarState();
            UpdatePageInfo();
            UpdateZoomText();
        }

        private void BuildScannerWorkspace()
        {
            Grid workspace = new Grid();
            workspace.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });
            workspace.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _scannerView.Children.Add(workspace);

            // Верхняя панель рабочей области
            Grid toolbar = new Grid();
            toolbar.Margin = new Thickness(28, 10, 22, 6);
            toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            workspace.Children.Add(toolbar);

            _pageInfoText = new TextBlock();
            _pageInfoText.Text = "Новый документ";
            _pageInfoText.FontSize = 13.5;
            _pageInfoText.FontWeight = FontWeights.SemiBold;
            _pageInfoText.Foreground = Ui.Res("TextSecondary");
            _pageInfoText.VerticalAlignment = VerticalAlignment.Center;
            _pageInfoText.TextTrimming = TextTrimming.CharacterEllipsis;
            toolbar.Children.Add(_pageInfoText);

            StackPanel tools = new StackPanel();
            tools.Orientation = Orientation.Horizontal;
            tools.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(tools, 1);
            toolbar.Children.Add(tools);

            _btnRotateLeft = Ui.IconButton(Ico.RotateLeft, "Повернуть влево");
            _btnRotateLeft.Click += delegate { RotateSelected(false); };
            tools.Children.Add(_btnRotateLeft);
            _btnRotateRight = Ui.IconButton(Ico.RotateRight, "Повернуть вправо");
            _btnRotateRight.Click += delegate { RotateSelected(true); };
            tools.Children.Add(_btnRotateRight);
            Border sep1 = Ui.Separator(4, 9);
            tools.Children.Add(sep1);
            _btnMoveLeft = Ui.IconButton(Ico.ArrowLeft, "Переместить страницу влево");
            _btnMoveLeft.Click += delegate { MoveSelected(-1); };
            tools.Children.Add(_btnMoveLeft);
            _btnMoveRight = Ui.IconButton(Ico.ArrowRight, "Переместить страницу вправо");
            _btnMoveRight.Click += delegate { MoveSelected(1); };
            tools.Children.Add(_btnMoveRight);
            Border sep2 = Ui.Separator(4, 9);
            tools.Children.Add(sep2);
            _btnDelete = Ui.IconButton(Ico.Trash, "Удалить страницу (Delete)", true);
            _btnDelete.Click += delegate { DeleteSelectedPage(); };
            tools.Children.Add(_btnDelete);
            tools.Children.Add(Ui.Separator(4, 9));
            _btnPrint = Ui.IconButton(Ico.Printer, "Печать документа (Ctrl+P)");
            _btnPrint.Click += delegate { PrintCurrentDocument(); };
            tools.Children.Add(_btnPrint);

            // Область просмотра и наложенные состояния
            Grid viewerHost = new Grid();
            viewerHost.ClipToBounds = true;
            Grid.SetRow(viewerHost, 1);
            workspace.Children.Add(viewerHost);

            _viewport = new DocumentViewport();
            viewerHost.Children.Add(_viewport);

            _emptyState = BuildEmptyState();
            viewerHost.Children.Add(_emptyState);

            _previewBadge = new Border();
            _previewBadge.Background = Ui.Res("Surface");
            _previewBadge.BorderBrush = Ui.Res("Accent");
            _previewBadge.BorderThickness = new Thickness(1);
            _previewBadge.CornerRadius = new CornerRadius(6);
            _previewBadge.Padding = new Thickness(10, 5, 11, 5);
            _previewBadge.HorizontalAlignment = HorizontalAlignment.Left;
            _previewBadge.VerticalAlignment = VerticalAlignment.Top;
            _previewBadge.Margin = new Thickness(18, 14, 0, 0);
            _previewBadge.Visibility = Visibility.Collapsed;
            StackPanel badgeRow = new StackPanel();
            badgeRow.Orientation = Orientation.Horizontal;
            badgeRow.Children.Add(Ui.Icon(Ico.Preview, 15, Ui.Res("Accent"), 1.8));
            TextBlock badgeText = new TextBlock();
            badgeText.Text = "ПРЕДПРОСМОТР · 200 DPI";
            badgeText.FontSize = 10.5;
            badgeText.FontWeight = FontWeights.SemiBold;
            badgeText.Foreground = Ui.Res("Accent");
            badgeText.Margin = new Thickness(7, 0, 0, 0);
            badgeText.VerticalAlignment = VerticalAlignment.Center;
            badgeRow.Children.Add(badgeText);
            _previewBadge.Child = badgeRow;
            viewerHost.Children.Add(_previewBadge);

            Grid previewTipRow = new Grid();
            previewTipRow.HorizontalAlignment = HorizontalAlignment.Center;
            previewTipRow.VerticalAlignment = VerticalAlignment.Bottom;
            previewTipRow.Margin = new Thickness(0, 0, 0, 68);
            previewTipRow.IsHitTestVisible = false;
            _previewTip = new Border();
            _previewTip.Background = Ui.Res("Surface");
            _previewTip.BorderBrush = Ui.Res("BorderStrong");
            _previewTip.BorderThickness = new Thickness(1);
            _previewTip.CornerRadius = new CornerRadius(6);
            _previewTip.Padding = new Thickness(13, 7, 13, 8);
            _previewTip.Visibility = Visibility.Collapsed;
            StackPanel tipRow = new StackPanel();
            tipRow.Orientation = Orientation.Horizontal;
            tipRow.Children.Add(Ui.Icon(Ico.Sliders, 15, Ui.Res("Accent")));
            TextBlock tipText = new TextBlock();
            tipText.Text = "Потяните за маркеры, чтобы выбрать область. Затем нажмите «Сканировать».";
            tipText.FontSize = 12;
            tipText.Foreground = Ui.Res("TextSecondary");
            tipText.Margin = new Thickness(8, 0, 0, 0);
            tipRow.Children.Add(tipText);
            _previewTip.Child = tipRow;
            previewTipRow.Children.Add(_previewTip);
            viewerHost.Children.Add(previewTipRow);

            // Плавающая панель масштаба
            _zoomPanel = new Border();
            _zoomPanel.Background = Ui.Res("Surface");
            _zoomPanel.BorderBrush = Ui.Res("Border");
            _zoomPanel.BorderThickness = new Thickness(1);
            _zoomPanel.CornerRadius = new CornerRadius(8);
            _zoomPanel.Padding = new Thickness(4, 4, 6, 4);
            _zoomPanel.HorizontalAlignment = HorizontalAlignment.Right;
            _zoomPanel.VerticalAlignment = VerticalAlignment.Bottom;
            _zoomPanel.Margin = new Thickness(0, 0, 16, 16);
            _zoomPanel.Visibility = Visibility.Collapsed;
            StackPanel zoomRow = new StackPanel();
            zoomRow.Orientation = Orientation.Horizontal;
            Button zout = Ui.IconButton(Ico.ZoomOut, "Уменьшить (Ctrl −)", false, 32);
            zout.Click += delegate { _viewport.ZoomOut(); };
            zoomRow.Children.Add(zout);
            _zoomText = new TextBlock();
            _zoomText.Text = "100%";
            _zoomText.Width = 48;
            _zoomText.TextAlignment = TextAlignment.Center;
            _zoomText.FontSize = 12.5;
            _zoomText.FontWeight = FontWeights.SemiBold;
            _zoomText.Foreground = Ui.Res("TextPrimary");
            _zoomText.VerticalAlignment = VerticalAlignment.Center;
            zoomRow.Children.Add(_zoomText);
            Button zin = Ui.IconButton(Ico.ZoomIn, "Увеличить (Ctrl +)", false, 32);
            zin.Click += delegate { _viewport.ZoomIn(); };
            zoomRow.Children.Add(zin);
            Border zsep = Ui.Separator(4, 8);
            zoomRow.Children.Add(zsep);
            Button fit = new Button();
            fit.Style = (Style)Application.Current.Resources["GhostButton"];
            fit.Height = 32;
            fit.Padding = new Thickness(8, 0, 9, 0);
            StackPanel fitContent = new StackPanel();
            fitContent.Orientation = Orientation.Horizontal;
            fitContent.Children.Add(Ui.Icon(Ico.Fit, 15));
            TextBlock fitText = new TextBlock();
            fitText.Text = "По размеру";
            fitText.FontSize = 12;
            fitText.Margin = new Thickness(6, 0, 0, 0);
            fitText.VerticalAlignment = VerticalAlignment.Center;
            fitContent.Children.Add(fitText);
            fit.Content = fitContent;
            fit.ToolTip = "Вписать страницу в окно (Ctrl 0)";
            fit.Click += delegate { _viewport.ZoomToFit(); };
            zoomRow.Children.Add(fit);
            _zoomPanel.Child = zoomRow;
            viewerHost.Children.Add(_zoomPanel);

            _progressOverlay = BuildProgressOverlay();
            viewerHost.Children.Add(_progressOverlay);

            // Лента страниц
            _filmHost = new Border();
            _filmHost.Background = Ui.Res("Surface");
            _filmHost.BorderBrush = Ui.Res("BorderSoft");
            _filmHost.BorderThickness = new Thickness(0, 1, 0, 0);
            _filmHost.Padding = new Thickness(20, 9, 18, 11);
            _filmHost.Visibility = Visibility.Collapsed;
            Grid.SetRow(_filmHost, 2);
            workspace.Children.Add(_filmHost);
            StackPanel filmLayout = new StackPanel();
            _filmHost.Child = filmLayout;
            StackPanel filmHead = new StackPanel();
            filmHead.Orientation = Orientation.Horizontal;
            TextBlock filmTitle = Ui.Text("СТРАНИЦЫ ДОКУМЕНТА", "Text.Caption");
            filmHead.Children.Add(filmTitle);
            _filmCountText = Ui.Text("0 стр.", "Text.Muted");
            _filmCountText.Margin = new Thickness(10, 0, 0, 0);
            filmHead.Children.Add(_filmCountText);
            filmLayout.Children.Add(filmHead);
            ScrollViewer filmScroll = new ScrollViewer();
            filmScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            filmScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            filmScroll.Margin = new Thickness(0, 8, 0, 0);
            filmScroll.Focusable = false;
            _filmStrip = new StackPanel();
            _filmStrip.Orientation = Orientation.Horizontal;
            filmScroll.Content = _filmStrip;
            filmLayout.Children.Add(filmScroll);
        }

        private Grid BuildEmptyState()
        {
            Grid g = new Grid();
            g.Background = Ui.Res("CanvasBg");
            StackPanel sp = new StackPanel();
            sp.HorizontalAlignment = HorizontalAlignment.Center;
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.Margin = new Thickness(20, 4, 20, 28);
            ScanIllustration art = new ScanIllustration(250, 270, true);
            art.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(art);
            TextBlock title = new TextBlock();
            title.Text = "Начните сканирование";
            title.FontSize = 23;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Ui.Res("TextPrimary");
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 0, 0, 0);
            sp.Children.Add(title);
            TextBlock sub = new TextBlock();
            sub.Text = "Поместите документ на стекло сканера и нажмите «Сканировать».\nМожно сразу добавить несколько страниц в один документ.";
            sub.FontSize = 13.5;
            sub.Foreground = Ui.Res("TextSecondary");
            sub.TextAlignment = TextAlignment.Center;
            sub.TextWrapping = TextWrapping.Wrap;
            sub.LineHeight = 20;
            sub.MaxWidth = 430;
            sub.Margin = new Thickness(0, 9, 0, 0);
            sp.Children.Add(sub);
            g.Children.Add(sp);
            return g;
        }

        private Grid BuildProgressOverlay()
        {
            Grid overlay = new Grid();
            overlay.Background = Ui.Res("Surface");
            overlay.Visibility = Visibility.Collapsed;
            StackPanel sp = new StackPanel();
            sp.HorizontalAlignment = HorizontalAlignment.Center;
            sp.VerticalAlignment = VerticalAlignment.Center;
            sp.Margin = new Thickness(24, 0, 24, 16);
            ScanIllustration art = new ScanIllustration(190, 190, true);
            art.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(art);
            _progressTitle = new TextBlock();
            _progressTitle.Text = "Сканирование документа";
            _progressTitle.FontSize = 21;
            _progressTitle.FontWeight = FontWeights.SemiBold;
            _progressTitle.Foreground = Ui.Res("TextPrimary");
            _progressTitle.HorizontalAlignment = HorizontalAlignment.Center;
            _progressTitle.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(_progressTitle);
            _progressStage = new TextBlock();
            _progressStage.Text = "Подключение к сканеру";
            _progressStage.FontSize = 13.5;
            _progressStage.FontWeight = FontWeights.SemiBold;
            _progressStage.Foreground = Ui.Res("Accent");
            _progressStage.HorizontalAlignment = HorizontalAlignment.Center;
            _progressStage.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(_progressStage);
            Border bar = new Border();
            bar.Width = 250;
            bar.Height = 3;
            bar.Background = Ui.Res("Surface2");
            bar.CornerRadius = new CornerRadius(2);
            bar.HorizontalAlignment = HorizontalAlignment.Center;
            bar.Margin = new Thickness(0, 13, 0, 0);
            bar.ClipToBounds = true;
            Border fill = new Border();
            fill.Width = 96;
            fill.Height = 3;
            fill.Background = Ui.Res("Accent");
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            bar.Child = fill;
            overlay.Loaded += delegate
            {
                if (!SystemParameters.ClientAreaAnimation) return;
                TranslateTransform tt = new TranslateTransform(-96, 0);
                fill.RenderTransform = tt;
                DoubleAnimation anim = new DoubleAnimation(-96, 250, TimeSpan.FromMilliseconds(1150));
                anim.RepeatBehavior = RepeatBehavior.Forever;
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            };
            sp.Children.Add(bar);
            _progressSub = new TextBlock();
            _progressSub.Text = "Не отключайте кабель USB и не выключайте МФУ.";
            _progressSub.FontSize = 12;
            _progressSub.Foreground = Ui.Res("TextMuted");
            _progressSub.HorizontalAlignment = HorizontalAlignment.Center;
            _progressSub.Margin = new Thickness(0, 13, 0, 14);
            sp.Children.Add(_progressSub);
            _cancelScanButton = new Button();
            _cancelScanButton.Style = (Style)Application.Current.Resources["SecondaryButton"];
            _cancelScanButton.Height = 38;
            _cancelScanButton.MinWidth = 168;
            _cancelScanButton.Padding = new Thickness(18, 0, 18, 0);
            _cancelScanButton.Content = "Отменить сканирование";
            _cancelScanButton.HorizontalAlignment = HorizontalAlignment.Center;
            _cancelScanButton.Click += delegate { CancelScan(); };
            sp.Children.Add(_cancelScanButton);
            overlay.Children.Add(sp);
            return overlay;
        }

        private void BuildSettingsPanel()
        {
            Border panel = new Border();
            panel.Background = Ui.Res("Surface");
            panel.BorderBrush = Ui.Res("BorderSoft");
            panel.BorderThickness = new Thickness(1, 0, 0, 0);
            Grid.SetColumn(panel, 1);
            _scannerView.Children.Add(panel);

            ScrollViewer scroll = new ScrollViewer();
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Focusable = false;
            Grid panelGrid = new Grid();
            panelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            panelGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.Child = panelGrid;
            panelGrid.Children.Add(scroll);

            _settingsPanel = new StackPanel();
            _settingsPanel.Margin = new Thickness(22, 15, 20, 14);
            scroll.Content = _settingsPanel;

            StackPanel heading = new StackPanel();
            heading.Orientation = Orientation.Horizontal;
            heading.Margin = new Thickness(0, 0, 0, 11);
            heading.Children.Add(Ui.Icon(Ico.Sliders, 18, Ui.Res("Accent")));
            TextBlock ht = new TextBlock();
            ht.Text = "Параметры сканирования";
            ht.FontSize = 15.5;
            ht.FontWeight = FontWeights.SemiBold;
            ht.Foreground = Ui.Res("TextPrimary");
            ht.Margin = new Thickness(9, 0, 0, 0);
            ht.VerticalAlignment = VerticalAlignment.Center;
            heading.Children.Add(ht);
            _settingsPanel.Children.Add(heading);

            Border deviceCard = new Border();
            deviceCard.Background = Ui.Res("Surface2");
            deviceCard.BorderBrush = Ui.Res("BorderSoft");
            deviceCard.BorderThickness = new Thickness(1);
            deviceCard.CornerRadius = new CornerRadius(8);
            deviceCard.Padding = new Thickness(12, 9, 7, 9);
            deviceCard.Margin = new Thickness(0, 0, 0, 14);
            Grid dg = new Grid();
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            deviceCard.Child = dg;
            _deviceDot = Ui.Dot(Ui.Res("Accent"), 8);
            _deviceDot.Margin = new Thickness(2, 0, 10, 0);
            _deviceDot.VerticalAlignment = VerticalAlignment.Center;
            dg.Children.Add(_deviceDot);
            StackPanel dt = new StackPanel();
            Grid.SetColumn(dt, 1);
            dg.Children.Add(dt);
            _deviceNameText = new TextBlock();
            _deviceNameText.Text = "Поиск сканера…";
            _deviceNameText.FontSize = 13;
            _deviceNameText.FontWeight = FontWeights.SemiBold;
            _deviceNameText.Foreground = Ui.Res("TextPrimary");
            _deviceNameText.TextTrimming = TextTrimming.CharacterEllipsis;
            dt.Children.Add(_deviceNameText);
            _deviceSubText = new TextBlock();
            _deviceSubText.Text = "WIA · USB";
            _deviceSubText.FontSize = 11.5;
            _deviceSubText.Foreground = Ui.Res("TextMuted");
            _deviceSubText.Margin = new Thickness(0, 2, 0, 0);
            _deviceSubText.TextTrimming = TextTrimming.CharacterEllipsis;
            dt.Children.Add(_deviceSubText);
            _deviceRefreshButton = Ui.IconButton(Ico.Refresh, "Обновить список сканеров", false, 30);
            _deviceRefreshButton.VerticalAlignment = VerticalAlignment.Center;
            _deviceRefreshButton.Click += delegate { RefreshDevicesFromButton(); };
            Grid.SetColumn(_deviceRefreshButton, 2);
            dg.Children.Add(_deviceRefreshButton);
            _settingsPanel.Children.Add(deviceCard);
            AddDeviceSelector(_settingsPanel);
            AddProfileSection(_settingsPanel);

            AddSettingCaption(_settingsPanel, "РАЗРЕШЕНИЕ, DPI");
            UniformGrid dpiGrid = new UniformGrid();
            dpiGrid.Columns = 4;
            dpiGrid.Margin = new Thickness(0, 0, 0, 8);
            int[] dpis = new int[] { 200, 300, 400, 600 };
            for (int i = 0; i < dpis.Length; i++)
            {
                int dpi = dpis[i];
                RadioButton rb = MakeChip(dpi.ToString(CultureInfo.InvariantCulture), "Dpi");
                rb.Margin = new Thickness(0, 0, i == dpis.Length - 1 ? 0 : 6, 0);
                rb.Padding = new Thickness(0);
                AutomationProperties.SetName(rb, dpi + " dpi");
                if (dpi == _scan.Dpi) rb.IsChecked = true;
                rb.Checked += delegate
                {
                    if (_scan.Dpi == dpi) return;
                    _scan.Dpi = dpi;
                    MarkCustomProfile();
                    UpdateScanSummary();
                };
                _dpiRadios.Add(rb);
                dpiGrid.Children.Add(rb);
            }
            _settingsPanel.Children.Add(dpiGrid);

            AddSettingCaption(_settingsPanel, "ЦВЕТНОСТЬ");
            ScanColorMode[] modes = new ScanColorMode[] { ScanColorMode.Color, ScanColorMode.Grayscale, ScanColorMode.BlackWhite };
            foreach (ScanColorMode mode in modes)
            {
                ScanColorMode localMode = mode;
                RadioButton rb = new RadioButton();
                rb.Style = (Style)Application.Current.Resources["OptionRadio"];
                rb.GroupName = "ColorMode";
                rb.Content = ScanSettings.ColorModeTitle(mode);
                rb.Margin = new Thickness(0, 0, 0, 2);
                AutomationProperties.SetName(rb, "Режим: " + ScanSettings.ColorModeTitle(mode));
                if (mode == _scan.ColorMode) rb.IsChecked = true;
                rb.Checked += delegate
                {
                    if (_scan.ColorMode == localMode) return;
                    _scan.ColorMode = localMode;
                    MarkCustomProfile();
                    UpdateScanSummary();
                };
                _colorRadios.Add(rb);
                _settingsPanel.Children.Add(rb);
            }

            AddSettingCaption(_settingsPanel, "РАЗМЕР СТРАНИЦЫ", 10);
            UniformGrid paperGrid = new UniformGrid();
            paperGrid.Columns = 4;
            paperGrid.Margin = new Thickness(0, 0, 0, 8);
            for (int i = 0; i < PaperFormat.All.Length; i++)
            {
                PaperFormat paper = PaperFormat.All[i];
                RadioButton rb = MakeChip(paper.DisplayName, "Paper");
                rb.Margin = new Thickness(0, 0, i == PaperFormat.All.Length - 1 ? 0 : 6, 0);
                rb.Padding = new Thickness(0);
                rb.FontSize = 12.5;
                AutomationProperties.SetName(rb, "Формат " + paper.DisplayName);
                if (paper.Id == _scan.PaperId) rb.IsChecked = true;
                rb.Checked += delegate
                {
                    if (_scan.PaperId == paper.Id) return;
                    _scan.PaperId = paper.Id;
                    MarkCustomProfile();
                    if (_previewBitmapStored != null) ClearPreview();
                    UpdateScanSummary();
                };
                _paperRadios.Add(rb);
                paperGrid.Children.Add(rb);
            }
            _settingsPanel.Children.Add(paperGrid);

            AddSettingCaption(_settingsPanel, "ОРИЕНТАЦИЯ");
            UniformGrid orientGrid = new UniformGrid();
            orientGrid.Columns = 2;
            orientGrid.Margin = new Thickness(0, 0, 0, 7);
            string[] orientTitles = new string[] { "Книжная", "Альбомная" };
            bool[] orientValues = new bool[] { false, true };
            for (int i = 0; i < 2; i++)
            {
                bool landscape = orientValues[i];
                RadioButton rb = MakeChip(orientTitles[i], "Orientation");
                rb.Margin = new Thickness(0, 0, i == 0 ? 6 : 0, 0);
                rb.Height = 34;
                rb.FontWeight = FontWeights.Normal;
                rb.ToolTip = landscape
                    ? "Лист кладётся на стекло боком: поверните его против часовой стрелки на 90° (верхний край — слева). Приложение автоматически развернёт результат."
                    : "Обычное положение листа на стекле.";
                AutomationProperties.SetName(rb, "Ориентация: " + orientTitles[i]);
                if (landscape == _scan.Landscape) rb.IsChecked = true;
                rb.Checked += delegate
                {
                    if (_scan.Landscape == landscape) return;
                    _scan.Landscape = landscape;
                    MarkCustomProfile();
                    if (_previewBitmapStored != null) ClearPreview();
                    UpdateScanSummary();
                };
                _orientationRadios.Add(rb);
                orientGrid.Children.Add(rb);
            }
            _settingsPanel.Children.Add(orientGrid);
            AddDocumentToolsSection(_settingsPanel);

            Border summaryCard = new Border();
            summaryCard.Background = Ui.Res("Surface2");
            summaryCard.BorderBrush = Ui.Res("BorderSoft");
            summaryCard.BorderThickness = new Thickness(1);
            summaryCard.CornerRadius = new CornerRadius(8);
            summaryCard.Padding = new Thickness(13, 10, 13, 11);
            summaryCard.Margin = new Thickness(0, 5, 0, 12);
            StackPanel sc = new StackPanel();
            TextBlock cap = Ui.Text("БУДЕТ СОЗДАНО", "Text.Caption");
            sc.Children.Add(cap);
            _estimateText = new TextBlock();
            _estimateText.FontSize = 14.5;
            _estimateText.FontWeight = FontWeights.SemiBold;
            _estimateText.Foreground = Ui.Res("TextPrimary");
            _estimateText.Margin = new Thickness(0, 5, 0, 0);
            sc.Children.Add(_estimateText);
            _estimateDetail = new TextBlock();
            _estimateDetail.FontSize = 11.5;
            _estimateDetail.Foreground = Ui.Res("TextMuted");
            _estimateDetail.Margin = new Thickness(0, 3, 0, 0);
            _estimateDetail.TextWrapping = TextWrapping.Wrap;
            sc.Children.Add(_estimateDetail);
            summaryCard.Child = sc;
            _settingsPanel.Children.Add(summaryCard);

            // Кнопки действий закреплены внизу панели и остаются доступными при прокрутке параметров.
            Border actionsDock = new Border();
            actionsDock.Background = Ui.Res("Surface");
            actionsDock.BorderBrush = Ui.Res("BorderSoft");
            actionsDock.BorderThickness = new Thickness(0, 1, 0, 0);
            actionsDock.Padding = new Thickness(20, 11, 20, 13);
            Grid.SetRow(actionsDock, 1);
            panelGrid.Children.Add(actionsDock);
            StackPanel actions = new StackPanel();
            actionsDock.Child = actions;

            _scanButton = Ui.PrimaryButton(Ico.Scan, "Сканировать", 44);
            _scanButton.ToolTip = "Сканировать документ (Ctrl+Enter)";
            AutomationProperties.SetName(_scanButton, "Сканировать документ");
            _scanButton.Click += delegate { StartScanFlow(false); };
            actions.Children.Add(_scanButton);

            _previewButton = Ui.SecondaryButton(Ico.Preview, "Предпросмотр области", 38);
            _previewButton.Margin = new Thickness(0, 8, 0, 0);
            _previewButton.FontSize = 13.5;
            _previewButton.ToolTip = "Быстрый снимок в 200 dpi, чтобы выбрать область сканирования (F5)";
            AutomationProperties.SetName(_previewButton, "Предпросмотр области");
            _previewButton.Click += delegate { StartScanFlow(true); };
            actions.Children.Add(_previewButton);

            _previewStateText = new TextBlock();
            _previewStateText.Text = "Предпросмотр необязателен. Он помогает выбрать нужный фрагмент страницы.";
            _previewStateText.FontSize = 11.5;
            _previewStateText.Foreground = Ui.Res("TextMuted");
            _previewStateText.TextWrapping = TextWrapping.Wrap;
            _previewStateText.LineHeight = 16;
            _previewStateText.Margin = new Thickness(3, 9, 3, 0);
            actions.Children.Add(_previewStateText);

            UpdateScanSummary();
        }

        private static void AddSettingCaption(StackPanel parent, string text, double top = 5)
        {
            TextBlock tb = Ui.Text(text, "Text.Caption");
            tb.Margin = new Thickness(1, top, 0, 6);
            if (text == "ПРОФИЛЬ") tb.ToolTip = "Профиль: готовый набор DPI, цветности, A4 и книжной ориентации. «Свой» — ваши ручные настройки.";
            else if (text.StartsWith("РАЗРЕШЕНИЕ")) tb.ToolTip = "Разрешение сканирования в dpi: 300 — документы, 600 — фото и мелкий текст, 200 — быстрый черновик.";
            else if (text == "ЦВЕТНОСТЬ") tb.ToolTip = "Цветной режим, оттенки серого или чёрно-белый для документов.";
            else if (text.StartsWith("РАЗМЕР")) tb.ToolTip = "Формат листа на стекле сканера: A4, A5, A6, B5, Letter, Legal, фото 10×15/13×18 или визитка 90×50.";
            else if (text == "ОРИЕНТАЦИЯ") tb.ToolTip = "Книжная или альбомная ориентация листа на стекле.";
            else if (text == "ДОКУМЕНТ") tb.ToolTip = "Автоулучшение, выравнивание и обрезка полей ±8°, яркость, контраст и удаление пустых страниц.";
            parent.Children.Add(tb);
        }

        private RadioButton MakeChip(string text, string group)
        {
            RadioButton rb = new RadioButton();
            rb.Style = (Style)Application.Current.Resources["ChipRadio"];
            rb.GroupName = group;
            rb.Content = text;
            rb.Margin = new Thickness(0);
            return rb;
        }

        private void UpdateScanSummary()
        {
            if (_scan == null) return;
            _scan.Normalize();
            int w = (int)Math.Round(_scan.AreaWidthMm / 25.4 * _scan.Dpi);
            int h = (int)Math.Round(_scan.AreaHeightMm / 25.4 * _scan.Dpi);
            if (_estimateText != null) _estimateText.Text = _scan.Paper.DisplayName + " · " + w.ToString("N0", new CultureInfo("ru-RU")) + " × " + h.ToString("N0", new CultureInfo("ru-RU")) + " px";
            if (_estimateDetail != null) _estimateDetail.Text = _scan.Dpi + " dpi · " + ScanSettings.ColorModeTitle(_scan.ColorMode).ToLowerInvariant() + " · " + (_scan.Landscape ? "альбомная" : "книжная");
            if (_previewBitmapStored == null && _previewStateText != null)
                _previewStateText.Text = "Предпросмотр необязателен. Он помогает выбрать нужный фрагмент страницы.";
        }

        private void RefreshDevicesFromButton()
        {
            if (_deviceProbeBusy || _isScanning || _isExporting) return;
            Dispatcher.BeginInvoke(new Action(async delegate { await ProbeDevicesAsync(); }));
        }

        private void UpdateDeviceUiPartial()
        {
            if (_deviceRefreshButton != null)
                _deviceRefreshButton.IsEnabled = !_deviceProbeBusy && !_isScanning && !_isExporting;
        }

        private void UpdateZoomText()
        {
            if (_zoomText == null) return;
            _zoomText.Text = _viewport.ZoomPercent + "%";
            _zoomPanel.Visibility = _viewport.HasContent && !_isScanning ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdatePreviewCropInfo()
        {
            if (_previewBitmapStored == null || _previewStateText == null) return;
            Rect c = _viewport.Overlay.Crop;
            double w = c.Width * _scan.AreaWidthMm;
            double h = c.Height * _scan.AreaHeightMm;
            _previewStateText.Text = string.Format(CultureInfo.InvariantCulture, "Выбрана область {0:0} × {1:0} мм. Сканирование захватит только её.", w, h);
        }

        private void SetPreviewUi(bool visible)
        {
            if (_previewBadge != null) _previewBadge.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (_previewTip != null) _previewTip.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ClearPreview()
        {
            if (_previewBitmapStored == null) return;
            _previewBitmapStored = null;
            SetPreviewUi(false);
            if (_resumeIndex >= 0 && _resumeIndex < _pages.Count) _selectedIndex = _resumeIndex;
            else if (_pages.Count > 0) _selectedIndex = Math.Min(Math.Max(0, _selectedIndex), _pages.Count - 1);
            else _selectedIndex = -1;
            _resumeIndex = -1;
            if (_previewStateText != null) _previewStateText.Text = "Предпросмотр необязателен. Он помогает выбрать нужный фрагмент страницы.";
            RefreshViewerForSelection();
        }

        private void SelectPage(int index)
        {
            if (_isScanning || _isExporting) return;
            if (index < 0 || index >= _pages.Count) return;
            if (_previewBitmapStored != null)
            {
                _previewBitmapStored = null;
                _resumeIndex = -1;
                SetPreviewUi(false);
                if (_previewStateText != null) _previewStateText.Text = "Предпросмотр необязателен. Он помогает выбрать нужный фрагмент страницы.";
            }
            _selectedIndex = index;
            RefreshViewerForSelection();
        }

        private void RefreshViewerForSelection()
        {
            if (_isScanning || _isExporting) { UpdateToolbarState(); return; }
            if (_previewBitmapStored != null)
            {
                _viewport.SetDocument(_previewBitmapStored, _previewDpi, true);
                SetPreviewUi(true);
                UpdatePreviewCropInfo();
                _emptyState.Visibility = Visibility.Collapsed;
            }
            else if (_selectedIndex >= 0 && _selectedIndex < _pages.Count)
            {
                PageItem p = _pages[_selectedIndex];
                _viewport.SetDocument(Imaging.RenderPage(p), p.Dpi, false);
                SetPreviewUi(false);
                _emptyState.Visibility = Visibility.Collapsed;
            }
            else
            {
                _viewport.Clear();
                SetPreviewUi(false);
                _emptyState.Visibility = _pages.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            RebuildFilmstrip();
            UpdatePageInfo();
            UpdateToolbarState();
            UpdateZoomText();
        }

        private void UpdatePageInfo()
        {
            if (_pageInfoText == null) return;
            if (_previewBitmapStored != null) _pageInfoText.Text = "Предпросмотр · 200 dpi · выделите область";
            else if (_selectedIndex >= 0 && _selectedIndex < _pages.Count)
            {
                PageItem p = _pages[_selectedIndex];
                _pageInfoText.Text = "Страница " + (_selectedIndex + 1) + " из " + _pages.Count + " · " + (string.IsNullOrEmpty(p.PaperName) ? "A4" : p.PaperName) + " · " + p.Dpi + " dpi";
            }
            else _pageInfoText.Text = "Новый документ";
        }

        private void UpdateToolbarState()
        {
            bool idle = !_isScanning && !_isExporting;
            bool hasSelected = idle && _previewBitmapStored == null && _selectedIndex >= 0 && _selectedIndex < _pages.Count;
            if (_scanButton != null) _scanButton.IsEnabled = idle;
            if (_previewButton != null) _previewButton.IsEnabled = idle;
            if (_settingsPanel != null) _settingsPanel.IsEnabled = idle;
            if (_btnRotateLeft != null) _btnRotateLeft.IsEnabled = hasSelected;
            if (_btnRotateRight != null) _btnRotateRight.IsEnabled = hasSelected;
            if (_btnDelete != null) _btnDelete.IsEnabled = hasSelected;
            if (_btnPrint != null) _btnPrint.IsEnabled = idle && _previewBitmapStored == null && _pages.Count > 0;
            if (_btnMoveLeft != null) _btnMoveLeft.IsEnabled = hasSelected && _selectedIndex > 0;
            if (_btnMoveRight != null) _btnMoveRight.IsEnabled = hasSelected && _selectedIndex < _pages.Count - 1;
            if (_deviceRefreshButton != null) _deviceRefreshButton.IsEnabled = idle && !_deviceProbeBusy;
            if (_zoomPanel != null) _zoomPanel.Visibility = _viewport.HasContent && idle ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RebuildFilmstrip()
        {
            if (_filmStrip == null) return;
            _filmStrip.Children.Clear();
            _filmCountText.Text = _pages.Count + " стр.";
            _filmHost.Visibility = _pages.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < _pages.Count; i++)
            {
                int index = i;
                PageItem page = _pages[i];
                Button b = new Button();
                b.Style = (Style)Application.Current.Resources["ThumbButton"];
                b.Tag = index;
                bool selected = _previewBitmapStored == null && index == _selectedIndex;
                if (selected)
                {
                    b.BorderBrush = Ui.Res("Accent");
                    b.BorderThickness = new Thickness(2);
                    b.Background = Ui.Res("AccentSoft");
                }
                b.ToolTip = "Страница " + (index + 1) + " · " + page.Dpi + " dpi";
                AutomationProperties.SetName(b, "Страница " + (index + 1));
                Grid tile = new Grid();
                tile.Margin = new Thickness(4);
                Image img = new Image();
                img.Stretch = Stretch.Uniform;
                img.Source = Imaging.MakeThumbnail(Imaging.RenderPage(page), 150);
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                tile.Children.Add(img);
                Border num = new Border();
                num.Background = Ui.Res("Surface");
                num.CornerRadius = new CornerRadius(5);
                num.Padding = new Thickness(5, 1, 5, 2);
                num.HorizontalAlignment = HorizontalAlignment.Left;
                num.VerticalAlignment = VerticalAlignment.Bottom;
                num.Margin = new Thickness(2, 0, 0, 2);
                TextBlock nt = new TextBlock();
                nt.Text = (index + 1).ToString();
                nt.FontSize = 10.5;
                nt.FontWeight = FontWeights.SemiBold;
                nt.Foreground = selected ? Ui.Res("Accent") : Ui.Res("TextSecondary");
                num.Child = nt;
                tile.Children.Add(num);
                b.Content = tile;
                b.Click += delegate { SelectPage(index); };
                b.ContextMenu = BuildPageContextMenu(index);
                b.ContextMenuOpening += delegate(object s, ContextMenuEventArgs args) { args.Handled = false; };
                Point dragStart = new Point();
                b.PreviewMouseLeftButtonDown += delegate(object s, System.Windows.Input.MouseButtonEventArgs e) { dragStart = e.GetPosition(null); };
                b.PreviewMouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e)
                {
                    if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed || _isScanning || _isExporting) return;
                    Point pos = e.GetPosition(null);
                    if (Math.Abs(pos.X - dragStart.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(pos.Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                    DragDrop.DoDragDrop(b, new DataObject("AISoftScanPageIndex", index), DragDropEffects.Move);
                };
                b.AllowDrop = true;
                b.DragOver += delegate(object s, DragEventArgs e)
                {
                    e.Effects = e.Data.GetDataPresent("AISoftScanPageIndex") ? DragDropEffects.Move : DragDropEffects.None;
                    e.Handled = true;
                };
                b.Drop += delegate(object s, DragEventArgs e)
                {
                    object raw = e.Data.GetData("AISoftScanPageIndex");
                    if (raw is int && _previewBitmapStored == null) MovePageTo((int)raw, index);
                    e.Handled = true;
                };
                _filmStrip.Children.Add(b);
            }
            Button add = new Button();
            add.Style = (Style)Application.Current.Resources["ThumbButton"];
            add.Background = Ui.Res("Surface2");
            add.BorderBrush = Ui.Res("BorderStrong");
            add.ToolTip = "Сканировать ещё одну страницу (Ctrl+Enter)";
            AutomationProperties.SetName(add, "Добавить страницу сканированием");
            StackPanel addContent = new StackPanel();
            addContent.HorizontalAlignment = HorizontalAlignment.Center;
            addContent.VerticalAlignment = VerticalAlignment.Center;
            Icon plus = Ui.Icon(Ico.Plus, 21, Ui.Res("Accent"));
            plus.HorizontalAlignment = HorizontalAlignment.Center;
            addContent.Children.Add(plus);
            TextBlock at = new TextBlock();
            at.Text = "Ещё";
            at.FontSize = 11.5;
            at.Foreground = Ui.Res("TextSecondary");
            at.HorizontalAlignment = HorizontalAlignment.Center;
            at.Margin = new Thickness(0, 4, 0, 0);
            addContent.Children.Add(at);
            add.Content = addContent;
            add.Click += delegate { StartScanFlow(false); };
            add.IsEnabled = !_isScanning && !_isExporting;
            _filmStrip.Children.Add(add);
        }

        private ContextMenu BuildPageContextMenu(int index)
        {
            ContextMenu cm = new ContextMenu();
            cm.Background = Ui.Res("Surface2");
            cm.Foreground = Ui.Res("TextPrimary");
            cm.BorderBrush = Ui.Res("Border");
            cm.Padding = new Thickness(4);
            AddContextItem(cm, "Повернуть влево", delegate { if (_previewBitmapStored == null) { _selectedIndex = index; RotateSelected(false); } });
            AddContextItem(cm, "Повернуть вправо", delegate { if (_previewBitmapStored == null) { _selectedIndex = index; RotateSelected(true); } });
            AddContextItem(cm, "Дублировать страницу", delegate { if (_previewBitmapStored == null) { _selectedIndex = index; DuplicateSelectedPage(); } });
            AddContextItem(cm, "Вставить пустую страницу", delegate { if (_previewBitmapStored == null) { _selectedIndex = index; InsertBlankPage(); } });
            cm.Items.Add(new System.Windows.Controls.Separator());
            AddContextItem(cm, "Переместить влево", delegate { if (_previewBitmapStored == null) { _selectedIndex = index; MoveSelected(-1); } });
            AddContextItem(cm, "Переместить вправо", delegate { if (_previewBitmapStored == null) { _selectedIndex = index; MoveSelected(1); } });
            cm.Items.Add(new System.Windows.Controls.Separator());
            AddContextItem(cm, "Удалить страницу", delegate { if (_previewBitmapStored == null) { _selectedIndex = index; DeleteSelectedPage(); } });
            cm.Items.Add(new System.Windows.Controls.Separator());
            AddContextItem(cm, "Отменить действие", delegate { if (_previewBitmapStored == null) UndoLastAction(); });
            AddContextItem(cm, "Повторить действие", delegate { if (_previewBitmapStored == null) RedoLastAction(); });
            return cm;
        }

        private static void AddContextItem(ContextMenu cm, string header, Action handler)
        {
            MenuItem mi = new MenuItem();
            mi.Header = header;
            mi.Foreground = Ui.Res("TextPrimary");
            mi.Background = Ui.Res("Surface2");
            mi.Padding = new Thickness(10, 6, 16, 6);
            mi.Click += delegate { handler(); };
            cm.Items.Add(mi);
        }

        private bool EnsureCanScan()
        {
            if (_deviceProbeBusy)
            {
                ShowToast("Поиск сканера ещё выполняется. Подождите пару секунд.", ToastKind.Info);
                return false;
            }
            if (_activeDevice == null)
            {
                string message = _wiaProbeError != null
                    ? "Сканер недоступен. Откройте проверку оборудования, чтобы узнать причину."
                    : "Сканер не найден. Включите устройство, подключите его и установите WIA-драйвер производителя.";
                ShowToast(message, ToastKind.Error, "Проверить", delegate { NavigateTo(ViewDiagnostics); });
                return false;
            }
            return true;
        }

        private void StartScanFlow(bool preview)
        {
            if (_isScanning || _isExporting) return;
            if (!EnsureCanScan()) return;
            ScanRequest req = BuildScanRequest(preview);
            if (preview) BeginScanAsync(req, true);
            else BeginScanAsync(req, false);
        }

        private ScanRequest BuildScanRequest(bool preview)
        {
            ScanRequest req = new ScanRequest();
            req.DeviceId = _activeDevice.Id;
            req.DeviceName = _activeDevice.DisplayName;
            req.PreviewOnly = preview;
            req.Rotation = _scan.Landscape ? 90 : 0;
            if (preview)
            {
                req.Dpi = 200;
                req.Mode = ScanColorMode.Color;
                req.Area = ScanArea.SensorFull(_scan, 200);
            }
            else
            {
                req.Dpi = _scan.Dpi;
                req.Mode = _scan.ColorMode;
                if (_previewBitmapStored != null)
                {
                    double left = Math.Min(_viewport.Overlay.Crop.Left, _viewport.Overlay.Crop.Right);
                    double top = Math.Min(_viewport.Overlay.Crop.Top, _viewport.Overlay.Crop.Bottom);
                    double right = Math.Max(_viewport.Overlay.Crop.Left, _viewport.Overlay.Crop.Right);
                    double bottom = Math.Max(_viewport.Overlay.Crop.Top, _viewport.Overlay.Crop.Bottom);
                    req.Area = ScanArea.FromDisplayCrop(new Rect(left, top, Math.Max(0.001, right - left), Math.Max(0.001, bottom - top)), _scan, req.Dpi);
                }
                else req.Area = ScanArea.SensorFull(_scan, req.Dpi);
            }
            return req;
        }

        private async void BeginScanAsync(ScanRequest request, bool preview)
        {
            if (_isScanning || _isExporting) return;
            _isScanning = true;
            _cancelRequested = false;
            _opCts = new CancellationTokenSource();
            CancellationToken token = _opCts.Token;
            _progressTitle.Text = preview ? "Быстрый предпросмотр" : "Сканирование документа";
            _progressSub.Text = preview ? "Снимок в 200 dpi поможет точно выбрать область." : "Не отключайте кабель USB и не выключайте МФУ.";
            _progressStage.Text = "Подключение к сканеру";
            _cancelScanButton.Content = "Отменить сканирование";
            _cancelScanButton.IsEnabled = true;
            _cancelScanButton.Visibility = Visibility.Visible;
            _progressOverlay.Visibility = Visibility.Visible;
            _emptyState.Visibility = Visibility.Collapsed;
            if (_filmHost != null) _filmHost.Opacity = 0.55;
            SetStatus(StatusKind.Busy, preview ? "Предпросмотр…" : "Сканирование…");
            UpdateToolbarState();
            bool failed = false;
            bool stateCommitted = false;
            try
            {
                BitmapSource captured = await Task.Run<BitmapSource>(delegate
                {
                    return WiaService.Capture(request, delegate(string stage)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (_isScanning && !_cancelRequested) _progressStage.Text = stage;
                        }));
                    }, token);
                });
                if (_cancelRequested || token.IsCancellationRequested)
                {
                    ShowToast("Сканирование отменено.", ToastKind.Info);
                }
                else if (preview)
                {
                    if (_previewBitmapStored == null) _resumeIndex = _selectedIndex;
                    _previewBitmapStored = request.Rotation == 0 ? captured : Imaging.Rotate(captured, request.Rotation);
                    _previewDpi = 200;
                    _selectedIndex = -1;
                    SetPreviewUi(true);
                    _previewStateText.Text = "Выделите область на предпросмотре. Сканирование захватит только её.";
                    stateCommitted = true;
                    ShowToast("Предпросмотр готов. Выделите область и нажмите «Сканировать».", ToastKind.Success);
                }
                else
                {
                    bool cropped = _previewBitmapStored != null;
                    if (cropped)
                    {
                        _previewBitmapStored = null;
                        _resumeIndex = -1;
                        SetPreviewUi(false);
                        if (_previewStateText != null) _previewStateText.Text = "Предпросмотр необязателен. Он помогает выбрать нужный фрагмент страницы.";
                    }
                    PageItem page = new PageItem();
                    page.Image = captured;
                    page.Rotation = request.Rotation;
                    page.Dpi = request.Dpi;
                    page.ColorMode = request.Mode;
                    page.PaperName = _scan.Paper.DisplayName + (cropped ? " · фрагмент" : string.Empty);
                    page.SourceLabel = _activeDevice != null ? _activeDevice.DisplayName : "WIA";
                    page.CreatedAt = DateTime.Now;
                    _pages.Add(page);
                    _selectedIndex = _pages.Count - 1;
                    _documentDirty = true;
                    _isDemoDocument = false;
                    _lastDeletedPage = null;
                    stateCommitted = true;
                    ShowToast("Страница " + _pages.Count + " добавлена в документ.", ToastKind.Success);
                }
            }
            catch (OperationCanceledException)
            {
                ShowToast("Сканирование отменено.", ToastKind.Info);
            }
            catch (WiaException ex)
            {
                failed = true;
                Log.Error("Сканирование WIA", ex);
                ShowToast("Не удалось получить изображение. " + ex.Message, ToastKind.Error, "Проверить", delegate { NavigateTo(ViewDiagnostics); });
            }
            catch (Exception ex)
            {
                failed = true;
                Log.Error("Неожиданная ошибка сканирования", ex);
                ShowToast("Не удалось получить изображение: " + ex.Message, ToastKind.Error);
            }
            finally
            {
                if (_opCts != null) { try { _opCts.Dispose(); } catch { } _opCts = null; }
                _isScanning = false;
                _cancelRequested = false;
                _progressOverlay.Visibility = Visibility.Collapsed;
                if (_filmHost != null) _filmHost.Opacity = 1;
                if (stateCommitted)
                {
                    RefreshViewerForSelection();
                }
                else
                {
                    if (_previewBitmapStored != null) SetPreviewUi(true);
                    else if (_selectedIndex >= 0 && _selectedIndex < _pages.Count) { SetPreviewUi(false); _emptyState.Visibility = Visibility.Collapsed; }
                    else { SetPreviewUi(false); _emptyState.Visibility = _pages.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }
                    RebuildFilmstrip();
                    UpdatePageInfo();
                    UpdateToolbarState();
                    UpdateZoomText();
                }
                if (_activeDevice != null) SetStatus(StatusKind.Ready, "Сканер готов", _activeDevice.DisplayName + " · WIA");
                if (failed) StartBackgroundDeviceProbe();
            }
        }

        private void StartBackgroundDeviceProbe()
        {
            Dispatcher.BeginInvoke(new Action(async delegate
            {
                if (!_isScanning && !_isExporting) await ProbeDevicesAsync();
            }), DispatcherPriority.Background);
        }

        private void CancelScan()
        {
            if (!_isScanning || _opCts == null || _cancelRequested) return;
            _cancelRequested = true;
            try { _opCts.Cancel(); } catch { }
            _progressTitle.Text = "Останавливаем сканирование…";
            _progressStage.Text = "Ожидаем завершения передачи данных";
            _progressSub.Text = "Это может занять несколько секунд.";
            _cancelScanButton.Content = "Отмена…";
            _cancelScanButton.IsEnabled = false;
        }

        private void RotateSelected(bool clockwise)
        {
            if (_previewBitmapStored != null || _selectedIndex < 0 || _selectedIndex >= _pages.Count || _isScanning || _isExporting) return;
            PushUndoSnapshot();
            if (clockwise) _pages[_selectedIndex].RotateClockwise(); else _pages[_selectedIndex].RotateCounterClockwise();
            MarkDocumentChanged();
            RefreshViewerForSelection();
        }

        private void MoveSelected(int delta)
        {
            if (_previewBitmapStored != null || _selectedIndex < 0 || _selectedIndex >= _pages.Count || _isScanning || _isExporting) return;
            int target = _selectedIndex + delta;
            if (target < 0 || target >= _pages.Count) return;
            PushUndoSnapshot();
            PageItem tmp = _pages[_selectedIndex];
            _pages[_selectedIndex] = _pages[target];
            _pages[target] = tmp;
            _selectedIndex = target;
            MarkDocumentChanged();
            RefreshViewerForSelection();
        }

        private void MarkDocumentChanged()
        {
            _documentDirty = true;
            _isDemoDocument = false;
            _lastDeletedPage = null;
        }

        private void DeleteSelectedPage()
        {
            if (_previewBitmapStored != null || _selectedIndex < 0 || _selectedIndex >= _pages.Count || _isScanning || _isExporting) return;
            int idx = _selectedIndex;
            PageItem removed = _pages[idx];
            PushUndoSnapshot();
            _pages.RemoveAt(idx);
            _lastDeletedPage = removed;
            _lastDeletedIndex = idx;
            _selectedIndex = _pages.Count == 0 ? -1 : Math.Min(idx, _pages.Count - 1);
            _documentDirty = _pages.Count > 0 || _isDemoDocument;
            RefreshViewerForSelection();
            ShowToast("Страница удалена из документа.", ToastKind.Info, "Вернуть", RestoreDeletedPage);
        }

        private void RestoreDeletedPage()
        {
            if (_lastDeletedPage == null) return;
            int idx = Math.Max(0, Math.Min(_lastDeletedIndex, _pages.Count));
            _pages.Insert(idx, _lastDeletedPage);
            _selectedIndex = idx;
            _lastDeletedPage = null;
            _documentDirty = true;
            RefreshViewerForSelection();
        }

        private void RefreshAfterPageChange(int selectIndex)
        {
            _selectedIndex = selectIndex;
            RefreshViewerForSelection();
        }
    }
}
