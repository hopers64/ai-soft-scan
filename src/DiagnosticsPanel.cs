using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace AISoftScan
{
    public sealed class DiagnosticsPanel : UserControl
    {
        public event EventHandler RefreshRequested;
        public event EventHandler FixRequested;
        public event EventHandler CopyRequested;
        public event EventHandler SaveReportRequested;

        private readonly ScrollViewer _scroll;
        private readonly StackPanel _content;
        private readonly Border _hero;
        private readonly Border _heroIconBadge;
        private readonly TextBlock _heroEyebrow;
        private readonly TextBlock _summaryTitle;
        private readonly TextBlock _summaryDetail;
        private readonly TextBlock _metaText;
        private readonly Border _busyBar;
        private readonly Button _refreshButton;
        private readonly Button _fixButton;
        private readonly UniformGrid _cardsGrid;
        private readonly StackPanel _details;
        private readonly Button _copyButton;
        private readonly Button _saveButton;
        private DiagnosticReport _report;

        public DiagnosticsPanel()
        {
            Background = Brushes.Transparent;
            _content = new StackPanel();
            _content.Margin = new Thickness(32, 8, 32, 30);

            _hero = new Border();
            _hero.Background = Ui.Res("Surface");
            _hero.BorderBrush = Ui.Res("BorderSoft");
            _hero.BorderThickness = new Thickness(1);
            _hero.CornerRadius = new CornerRadius(12);
            _hero.Padding = new Thickness(24, 22, 24, 22);
            _content.Children.Add(_hero);

            Grid heroGrid = new Grid();
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _hero.Child = heroGrid;

            _heroIconBadge = new Border();
            _heroIconBadge.Width = 58;
            _heroIconBadge.Height = 58;
            _heroIconBadge.CornerRadius = new CornerRadius(10);
            _heroIconBadge.Background = Ui.Res("InfoSoft");
            _heroIconBadge.VerticalAlignment = VerticalAlignment.Center;
            _heroIconBadge.Margin = new Thickness(0, 0, 18, 0);
            heroGrid.Children.Add(_heroIconBadge);

            StackPanel textStack = new StackPanel();
            textStack.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(textStack, 1);
            heroGrid.Children.Add(textStack);

            _heroEyebrow = Ui.Text("СОСТОЯНИЕ ОБОРУДОВАНИЯ", "Text.Caption");
            _heroEyebrow.Foreground = Ui.Res("Accent");
            _heroEyebrow.Margin = new Thickness(0, 0, 0, 5);
            textStack.Children.Add(_heroEyebrow);

            _summaryTitle = Ui.Text("Проверяем оборудование…", "Text.H1");
            _summaryTitle.FontSize = 24;
            _summaryTitle.TextWrapping = TextWrapping.Wrap;
            textStack.Children.Add(_summaryTitle);

            _summaryDetail = Ui.Text("Это займёт несколько секунд.", "Text.Secondary");
            _summaryDetail.FontSize = 13.5;
            _summaryDetail.TextWrapping = TextWrapping.Wrap;
            _summaryDetail.Margin = new Thickness(0, 5, 0, 0);
            _summaryDetail.MaxWidth = 640;
            _summaryDetail.HorizontalAlignment = HorizontalAlignment.Left;
            textStack.Children.Add(_summaryDetail);

            _metaText = Ui.Text(string.Empty, "Text.Muted");
            _metaText.Margin = new Thickness(0, 9, 0, 0);
            _metaText.Visibility = Visibility.Collapsed;
            textStack.Children.Add(_metaText);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            actions.VerticalAlignment = VerticalAlignment.Center;
            actions.Margin = new Thickness(16, 0, 0, 0);
            Grid.SetColumn(actions, 2);
            heroGrid.Children.Add(actions);

            _refreshButton = Ui.SecondaryButton(Ico.Refresh, "Проверить снова", 42);
            _refreshButton.Click += delegate { EventHandler h = RefreshRequested; if (h != null) h(this, EventArgs.Empty); };
            actions.Children.Add(_refreshButton);

            _fixButton = Ui.PrimaryButton(Ico.Wrench, "Исправить драйвер", 42);
            _fixButton.Margin = new Thickness(9, 0, 0, 0);
            _fixButton.Visibility = Visibility.Collapsed;
            _fixButton.Click += delegate { EventHandler h = FixRequested; if (h != null) h(this, EventArgs.Empty); };
            Grid.SetColumn(_fixButton, 3);
            _fixButton.VerticalAlignment = VerticalAlignment.Center;
            _fixButton.Margin = new Thickness(9, 0, 0, 0);
            heroGrid.Children.Add(_fixButton);

            _busyBar = new Border();
            _busyBar.Height = 3;
            _busyBar.CornerRadius = new CornerRadius(2);
            _busyBar.Background = Ui.Res("Surface2");
            _busyBar.Margin = new Thickness(0, 16, 0, 0);
            _busyBar.Visibility = Visibility.Collapsed;
            Border busyFill = new Border();
            busyFill.Width = 160;
            busyFill.Height = 3;
            busyFill.CornerRadius = new CornerRadius(2);
            busyFill.Background = Ui.Res("Accent");
            busyFill.HorizontalAlignment = HorizontalAlignment.Left;
            _busyBar.Child = busyFill;
            // Легкая анимация полосы прогресса.
            _busyBar.Loaded += delegate
            {
                if (!SystemParameters.ClientAreaAnimation) return;
                TranslateTransform tt = new TranslateTransform(-160, 0);
                busyFill.RenderTransform = tt;
                System.Windows.Media.Animation.DoubleAnimation anim = new System.Windows.Media.Animation.DoubleAnimation(-160, 520, TimeSpan.FromMilliseconds(1250));
                anim.RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever;
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            };
            _content.Children.Add(_busyBar);

            _cardsGrid = new UniformGrid();
            _cardsGrid.Columns = 3;
            _cardsGrid.Margin = new Thickness(0, 14, 0, 0);
            _content.Children.Add(_cardsGrid);

            _details = new StackPanel();
            _details.Margin = new Thickness(0, 14, 0, 0);
            _content.Children.Add(_details);

            Grid footer = new Grid();
            footer.Margin = new Thickness(2, 4, 2, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock privacy = Ui.Text("Проверка выполняется локально. Данные никуда не отправляются.", "Text.Muted");
            privacy.TextWrapping = TextWrapping.Wrap;
            privacy.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(privacy);
            _copyButton = Ui.GhostButton(Ico.Copy, "Копировать отчёт");
            _copyButton.IsEnabled = false;
            _copyButton.Click += delegate { EventHandler h = CopyRequested; if (h != null) h(this, EventArgs.Empty); };
            _saveButton = Ui.GhostButton(Ico.DownloadIcon, "Сохранить отчёт…");
            _saveButton.IsEnabled = false;
            _saveButton.Margin = new Thickness(0, 0, 6, 0);
            _saveButton.Click += delegate { EventHandler h = SaveReportRequested; if (h != null) h(this, EventArgs.Empty); };
            StackPanel footerButtons = new StackPanel(); footerButtons.Orientation = Orientation.Horizontal;
            footerButtons.Children.Add(_saveButton); footerButtons.Children.Add(_copyButton);
            Grid.SetColumn(footerButtons, 1);
            footer.Children.Add(footerButtons);
            _content.Children.Add(footer);

            _scroll = new ScrollViewer();
            _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _scroll.PanningMode = PanningMode.VerticalOnly;
            _scroll.Content = _content;
            _scroll.Focusable = false;
            Content = _scroll;

            RenderPlaceholder();
        }

        public DiagnosticReport Report { get { return _report; } }

        private static CheckState StateFromGroup(string group)
        {
            return CheckState.Info;
        }

        private void RenderPlaceholder()
        {
            _heroIconBadge.Background = Ui.Res("InfoSoft");
            _heroIconBadge.Child = Ui.Icon(Ico.Shield, 28, Ui.Res("Info"), 1.6);
            _summaryTitle.Text = "Проверяем оборудование…";
            _summaryDetail.Text = "Ищем сканер и принтер, проверяем службы Windows. Это займёт несколько секунд.";
            _metaText.Visibility = Visibility.Collapsed;
            _cardsGrid.Children.Clear();
            _details.Children.Clear();
            _fixButton.Visibility = Visibility.Collapsed;
            _copyButton.IsEnabled = false;
            if (_saveButton != null) _saveButton.IsEnabled = false;
        }

        public void SetBusy()
        {
            _busyBar.Visibility = Visibility.Visible;
            _refreshButton.IsEnabled = false;
            _fixButton.IsEnabled = false;
            _fixButton.Visibility = Visibility.Collapsed;
            if (_report == null)
            {
                RenderPlaceholder();
            }
            else
            {
                _cardsGrid.Opacity = 0.55;
                _details.Opacity = 0.55;
            }
        }

        public void Render(DiagnosticReport report)
        {
            _report = report;
            _busyBar.Visibility = Visibility.Collapsed;
            _refreshButton.IsEnabled = true;
            _cardsGrid.Opacity = 1;
            _details.Opacity = 1;

            Brush stateBrush, softBrush;
            string iconData;
            StateBrushes(report.SummaryState, out stateBrush, out softBrush, out iconData);
            _heroIconBadge.Background = softBrush;
            _heroIconBadge.Child = Ui.Icon(iconData, 29, stateBrush, 1.65);
            _summaryTitle.Text = report.SummaryTitle;
            _summaryDetail.Text = report.SummaryDetail;
            _metaText.Text = "Проверено " + report.CheckedAt.ToString("dd MMMM, HH:mm", new CultureInfo("ru-RU")) + " · " + report.OsName + " · " + AppInfo.ProductName + " " + AppInfo.Version;
            _metaText.Visibility = Visibility.Visible;
            _fixButton.Visibility = report.CanFixDriver ? Visibility.Visible : Visibility.Collapsed;
            _fixButton.IsEnabled = report.CanFixDriver;
            _copyButton.IsEnabled = true;
            if (_saveButton != null) _saveButton.IsEnabled = true;

            _cardsGrid.Children.Clear();
            _details.Children.Clear();
            foreach (DiagnosticCheck c in report.Checks)
            {
                _cardsGrid.Children.Add(BuildMiniCard(report, c));
                _details.Children.Add(BuildDetailCard(report, c));
            }
        }

        private static void StateBrushes(CheckState state, out Brush strong, out Brush soft, out string icon)
        {
            switch (state)
            {
                case CheckState.Ready:
                    strong = Ui.Res("Success"); soft = Ui.Res("SuccessSoft"); icon = Ico.CircleCheck; return;
                case CheckState.Warning:
                    strong = Ui.Res("Warning"); soft = Ui.Res("WarningSoft"); icon = Ico.Alert; return;
                case CheckState.Error:
                    strong = Ui.Res("Danger"); soft = Ui.Res("DangerSoft"); icon = Ico.Alert; return;
                default:
                    strong = Ui.Res("Info"); soft = Ui.Res("InfoSoft"); icon = Ico.Info; return;
            }
        }

        private Border BuildMiniCard(DiagnosticReport report, DiagnosticCheck check)
        {
            Brush strong, soft; string icon;
            StateBrushes(check.State, out strong, out soft, out icon);
            Border card = new Border();
            card.Background = Ui.Res("Surface");
            card.BorderBrush = Ui.Res("BorderSoft");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Padding = new Thickness(16, 14, 16, 14);
            card.Margin = new Thickness(0, 0, 10, 0);
            if (check.Group == "services") card.Margin = new Thickness(0);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            card.Child = g;

            Border badge = new Border();
            badge.Width = 38;
            badge.Height = 38;
            badge.CornerRadius = new CornerRadius(6);
            badge.Background = soft;
            badge.Margin = new Thickness(0, 0, 12, 0);
            badge.VerticalAlignment = VerticalAlignment.Center;
            badge.Child = Ui.Icon(icon, 20, strong, 1.7);
            g.Children.Add(badge);

            StackPanel texts = new StackPanel();
            texts.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);
            string groupTitle = check.Group == "scanner" ? "Сканер" : (check.Group == "printer" ? "Принтер" : "Службы");
            TextBlock label = Ui.Text(groupTitle.ToUpperInvariant(), "Text.Caption");
            label.Margin = new Thickness(0, 0, 0, 3);
            texts.Children.Add(label);
            TextBlock stateText = new TextBlock();
            stateText.Text = check.State == CheckState.Ready ? "Готово" : (check.State == CheckState.Warning ? "Есть замечание" : (check.State == CheckState.Error ? "Ошибка" : "Информация"));
            stateText.FontSize = 10.5;
            stateText.FontWeight = FontWeights.SemiBold;
            stateText.Foreground = strong;
            stateText.Margin = new Thickness(0, 0, 0, 6);
            // Компактный индикатор состояния в правой части карточки.
            Border chip = new Border();
            chip.Background = soft;
            chip.CornerRadius = new CornerRadius(8);
            chip.Padding = new Thickness(8, 4, 8, 4);
            chip.VerticalAlignment = VerticalAlignment.Center;
            chip.Child = stateText;
            stateText.Margin = new Thickness(0);
            Grid.SetColumn(chip, 2);
            g.Children.Add(chip);

            string line = check.Group == "scanner"
                ? (report.WiaDevices.Count > 0 ? report.WiaDevices[0].DisplayName : "WIA")
                : (check.Group == "printer" ? TargetPrinterName(report) : "Spooler · WIA");
            TextBlock sub = Ui.Text(line, "Text.Secondary");
            sub.FontSize = 12.5;
            sub.TextTrimming = TextTrimming.CharacterEllipsis;
            texts.Children.Add(sub);
            return card;
        }

        private static string TargetPrinterName(DiagnosticReport report)
        {
            foreach (PrinterRecord p in report.Printers) if (p.IsTarget) return p.Name;
            return "MA2001w";
        }

        private Border BuildDetailCard(DiagnosticReport report, DiagnosticCheck check)
        {
            Brush strong, soft; string icon;
            StateBrushes(check.State, out strong, out soft, out icon);
            Border card = Ui.Card(Ui.Res("Surface"), new Thickness(20, 17, 20, 18), 16);
            card.Margin = new Thickness(0, 0, 0, 12);
            StackPanel root = new StackPanel();
            card.Child = root;

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border badge = new Border();
            badge.Width = 34;
            badge.Height = 34;
            badge.CornerRadius = new CornerRadius(6);
            badge.Background = soft;
            badge.Margin = new Thickness(0, 0, 11, 0);
            badge.VerticalAlignment = VerticalAlignment.Center;
            badge.Child = Ui.Icon(icon, 18, strong, 1.7);
            head.Children.Add(badge);
            TextBlock title = new TextBlock();
            title.Text = check.Title;
            title.FontSize = 16;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Ui.Res("TextPrimary");
            title.VerticalAlignment = VerticalAlignment.Center;
            title.TextWrapping = TextWrapping.Wrap;
            Grid.SetColumn(title, 1);
            head.Children.Add(title);
            Border statusChip = new Border();
            statusChip.Background = soft;
            statusChip.CornerRadius = new CornerRadius(8);
            statusChip.Padding = new Thickness(9, 4, 9, 4);
            statusChip.VerticalAlignment = VerticalAlignment.Center;
            statusChip.Margin = new Thickness(12, 0, 0, 0);
            TextBlock chipText = new TextBlock();
            chipText.Text = DiagnosticsService.StateTitle(check.State).ToUpperInvariant();
            chipText.FontSize = 10.5;
            chipText.FontWeight = FontWeights.SemiBold;
            chipText.Foreground = strong;
            statusChip.Child = chipText;
            Grid.SetColumn(statusChip, 2);
            head.Children.Add(statusChip);
            root.Children.Add(head);

            if (!string.IsNullOrEmpty(check.Detail))
            {
                TextBlock detail = new TextBlock();
                detail.Text = check.Detail;
                detail.FontSize = 13.5;
                detail.Foreground = Ui.Res("TextSecondary");
                detail.TextWrapping = TextWrapping.Wrap;
                detail.LineHeight = 20;
                detail.Margin = new Thickness(45, 9, 0, 0);
                root.Children.Add(detail);
            }

            StackPanel facts = new StackPanel();
            facts.Margin = new Thickness(45, 10, 0, 0);
            if (check.Group == "scanner") AddScannerFacts(report, facts);
            else if (check.Group == "printer") AddPrinterFacts(report, facts);
            else AddServiceFacts(report, facts);
            if (facts.Children.Count > 0) root.Children.Add(facts);

            if (!string.IsNullOrEmpty(check.Recommendation))
            {
                Border rec = new Border();
                rec.Background = Ui.Res("Surface2");
            rec.CornerRadius = new CornerRadius(8);
                rec.Padding = new Thickness(13, 10, 13, 11);
                rec.Margin = new Thickness(45, 11, 0, 0);
                StackPanel rsp = new StackPanel();
                TextBlock label = new TextBlock();
                label.Text = "ЧТО СДЕЛАТЬ";
                label.FontSize = 10.5;
                label.FontWeight = FontWeights.SemiBold;
                label.Foreground = strong;
                label.Margin = new Thickness(0, 0, 0, 4);
                rsp.Children.Add(label);
                TextBlock body = new TextBlock();
                body.Text = check.Recommendation;
                body.FontSize = 13;
                body.Foreground = Ui.Res("TextPrimary");
                body.TextWrapping = TextWrapping.Wrap;
                body.LineHeight = 19;
                rsp.Children.Add(body);
                rec.Child = rsp;
                root.Children.Add(rec);
            }
            return card;
        }

        private static void AddFact(StackPanel parent, Brush dot, string text, Brush foreground = null, string icon = null)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 2, 0, 2);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (icon != null)
            {
                FrameworkElement ic = Ui.Icon(icon, 15, dot, 1.7);
                ic.HorizontalAlignment = HorizontalAlignment.Left;
                ic.VerticalAlignment = VerticalAlignment.Top;
                ic.Margin = new Thickness(0, 2, 0, 0);
                row.Children.Add(ic);
            }
            else
            {
                Border d = Ui.Dot(dot, 6);
                d.HorizontalAlignment = HorizontalAlignment.Left;
                d.Margin = new Thickness(2, 6, 0, 0);
                d.VerticalAlignment = VerticalAlignment.Top;
                row.Children.Add(d);
            }
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 12.5;
            tb.Foreground = foreground ?? Ui.Res("TextMuted");
            tb.TextWrapping = TextWrapping.Wrap;
            tb.LineHeight = 18;
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);
            parent.Children.Add(row);
        }

        private static void AddScannerFacts(DiagnosticReport report, StackPanel facts)
        {
            if (report.WiaDevices.Count > 0)
            {
                foreach (ScannerInfo s in report.WiaDevices)
                {
                    string extra = string.IsNullOrEmpty(s.Port) ? "WIA" : ("WIA · " + s.Port);
                    AddFact(facts, Ui.Res("Success"), s.DisplayName + "  ·  " + extra, Ui.Res("TextSecondary"), Ico.Scan);
                }
            }
            else if (report.WiaError != null)
            {
                AddFact(facts, Ui.Res("Danger"), "WIA: " + report.WiaError);
            }
            foreach (PnpDeviceRecord p in report.TargetPnpDevices)
            {
                string text = "PnP: " + p.Name + " · " + p.Status + " · код " + p.ProblemCode + " (" + DiagnosticsService.ProblemCodeTitle(p.ProblemCode) + ")";
                AddFact(facts, p.ProblemCode == 0 ? Ui.Res("Success") : Ui.Res("Danger"), text, p.ProblemCode == 0 ? Ui.Res("TextMuted") : Ui.Res("TextSecondary"));
            }
            if (report.PnpError != null && report.TargetPnpDevices.Count == 0)
            {
                AddFact(facts, Ui.Res("Warning"), "Проверка PnP ограничена: " + report.PnpError);
            }
        }

        private static void AddPrinterFacts(DiagnosticReport report, StackPanel facts)
        {
            bool anyTarget = false;
            int otherReal = 0, virtualCount = 0;
            foreach (PrinterRecord p in report.Printers)
            {
                if (p.IsTarget)
                {
                    anyTarget = true;
                    string[] problems = DiagnosticsService.PrinterProblems(p);
                    string state = problems.Length > 0 ? string.Join("; ", problems) : DiagnosticsService.PrinterStateTitle(p);
                    string text = p.Name + (p.IsDefault ? "  ·  по умолчанию" : string.Empty) + "  ·  " + state;
                    bool error = DiagnosticsService.HasPrinterError(p);
                    AddFact(facts, error ? Ui.Res("Danger") : Ui.Res("Success"), text, error ? Ui.Res("TextSecondary") : Ui.Res("TextSecondary"), Ico.Printer);
                }
                else if (p.IsVirtual) virtualCount++;
                else otherReal++;
            }
            if (!anyTarget && report.Printers.Count > 0)
            {
                int shown = 0;
                foreach (PrinterRecord p in report.Printers)
                {
                    if (p.IsVirtual) continue;
                    string[] problems = DiagnosticsService.PrinterProblems(p);
                    string state = problems.Length > 0 ? string.Join("; ", problems) : DiagnosticsService.PrinterStateTitle(p);
                    string text = p.Name + (p.IsDefault ? "  ·  по умолчанию" : string.Empty) + "  ·  " + state;
                    bool error = DiagnosticsService.HasPrinterError(p);
                    AddFact(facts, error ? Ui.Res("Danger") : Ui.Res("Success"), text, Ui.Res("TextSecondary"), Ico.Printer);
                    shown++;
                }
                if (shown == 0) AddFact(facts, Ui.Res("TextMuted"), "В системе только виртуальные принтеры.");
            }
            else if (anyTarget)
            {
                string extras = "";
                if (virtualCount > 0) extras += "Виртуальных принтеров: " + virtualCount + ". ";
                if (otherReal > 0) extras += "Других физических принтеров: " + otherReal + ".";
                if (extras.Length > 0) AddFact(facts, Ui.Res("TextMuted"), extras.Trim());
            }
            if (report.PrinterError != null && report.Printers.Count == 0)
            {
                AddFact(facts, Ui.Res("Warning"), report.PrinterError);
            }
        }

        private static void AddServiceFacts(DiagnosticReport report, StackPanel facts)
        {
            foreach (ServiceRecord s in report.Services)
            {
                bool ok = s.Running;
                string text = s.DisplayName + "  ·  " + DiagnosticsService.ServiceStatusTitle(s);
                AddFact(facts, ok ? Ui.Res("Success") : Ui.Res("Danger"), text, Ui.Res("TextSecondary"));
            }
            string driverText;
            Brush driverDot;
            if (!report.UsbScanFileExists) { driverText = "usbscan.sys  ·  файл не найден"; driverDot = Ui.Res("Danger"); }
            else if (report.UsbScanSignedByMicrosoft) { driverText = "usbscan.sys  ·  файл на месте, подписан Microsoft"; driverDot = Ui.Res("Success"); }
            else { driverText = "usbscan.sys  ·  файл на месте"; driverDot = Ui.Res("Success"); }
            AddFact(facts, driverDot, driverText, Ui.Res("TextSecondary"));
        }
    }
}
