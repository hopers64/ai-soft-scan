using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AISoftScan
{
    public sealed partial class MainWindow
    {
        private Button _aboutCloseButton;

        private void BuildAboutOverlay()
        {
            Border overlay = new Border();
            overlay.Background = Ui.Hex("#9918202C");
            overlay.Visibility = Visibility.Collapsed;
            Grid.SetColumnSpan(overlay, 2);
            Panel.SetZIndex(overlay, 80);
            AutomationProperties.SetName(overlay, "О программе AI Soft Scan");
            overlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource == overlay) HideAbout();
            };

            Border card = new Border();
            card.Width = 560;
            card.Background = Ui.Res("Surface");
            card.BorderBrush = Ui.Res("BorderStrong");
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(12);
            card.Padding = new Thickness(34, 28, 34, 24);
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.VerticalAlignment = VerticalAlignment.Center;
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.RenderTransform = new ScaleTransform(1, 1);
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 44, ShadowDepth = 14, Opacity = 0.5 };
            KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
            overlay.Child = card;

            StackPanel sp = new StackPanel();
            card.Child = sp;

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sp.Children.Add(header);

            Viewbox logo = Ui.Logo(62);
            logo.Margin = new Thickness(0, 0, 16, 0);
            logo.VerticalAlignment = VerticalAlignment.Top;
            header.Children.Add(logo);

            StackPanel titles = new StackPanel();
            titles.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(titles, 1);
            header.Children.Add(titles);
            TextBlock name = new TextBlock();
            name.Text = "AI Soft Scan";
            name.FontSize = 29;
            name.FontWeight = FontWeights.SemiBold;
            name.Foreground = Ui.Res("TextPrimary");
            titles.Children.Add(name);
            TextBlock tagline = new TextBlock();
            tagline.Text = "Сканирование документов · Kayocera MA2001w";
            tagline.FontSize = 13.5;
            tagline.Foreground = Ui.Res("TextSecondary");
            tagline.Margin = new Thickness(1, 5, 0, 0);
            tagline.TextWrapping = TextWrapping.Wrap;
            titles.Children.Add(tagline);

            _aboutCloseButton = Ui.IconButton(Ico.X, "Закрыть окно «О программе»", false, 34);
            _aboutCloseButton.VerticalAlignment = VerticalAlignment.Top;
            _aboutCloseButton.Click += delegate { HideAbout(); };
            Grid.SetColumn(_aboutCloseButton, 2);
            header.Children.Add(_aboutCloseButton);

            Border divider = new Border();
            divider.Height = 1;
            divider.Background = Ui.Res("BorderSoft");
            divider.Margin = new Thickness(0, 22, 0, 18);
            sp.Children.Add(divider);

            TextBlock intro = new TextBlock();
            intro.Text = "Простое, быстрое и надёжное приложение для сканирования. Полный цикл: предпросмотр и кадрирование, многостраничное сканирование, поворот страниц и сохранение в PDF, JPG или PNG.";
            intro.FontSize = 13.5;
            intro.Foreground = Ui.Res("TextSecondary");
            intro.TextWrapping = TextWrapping.Wrap;
            intro.LineHeight = 21;
            sp.Children.Add(intro);

            WrapPanel chips = new WrapPanel();
            chips.Margin = new Thickness(0, 15, 0, 0);
            chips.Children.Add(MakeFeatureChip(Ico.Document, "PDF · JPG · PNG"));
            chips.Children.Add(MakeFeatureChip(Ico.Scan, "До 600 dpi"));
            chips.Children.Add(MakeFeatureChip(Ico.ShieldCheck, "WIA · Windows"));
            sp.Children.Add(chips);

            Border about = new Border();
            about.Background = Ui.Res("AccentSoft");
            about.BorderBrush = Ui.Res("Border");
            about.BorderThickness = new Thickness(1);
            about.CornerRadius = new CornerRadius(8);
            about.Padding = new Thickness(19, 15, 19, 16);
            about.Margin = new Thickness(0, 21, 0, 0);
            StackPanel aboutStack = new StackPanel();
            TextBlock aboutCap = Ui.Text("О ПРОГРАММЕ", "Text.Caption");
            aboutCap.Foreground = Ui.Res("Accent");
            aboutStack.Children.Add(aboutCap);
            TextBlock made = new TextBlock();
            made.Text = "Разработано и проверено. Колычев А.А. · " + BuildInfo.Publisher;
            made.FontSize = 16;
            made.FontWeight = FontWeights.SemiBold;
            made.Foreground = Ui.Res("TextPrimary");
            made.TextWrapping = TextWrapping.Wrap;
            made.Margin = new Thickness(0, 6, 0, 0);
            aboutStack.Children.Add(made);
            about.Child = aboutStack;
            sp.Children.Add(about);

            Grid tech = new Grid();
            tech.Margin = new Thickness(1, 17, 1, 0);
            tech.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tech.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel leftTech = new StackPanel();
            leftTech.Children.Add(MakeInfoLine("Версия", AppInfo.Version));
            leftTech.Children.Add(MakeInfoLine("Интерфейс", "WIA 2.0 · Windows 10/11"));
            tech.Children.Add(leftTech);
            StackPanel rightTech = new StackPanel();
            rightTech.Children.Add(MakeInfoLine("Форматы", "PDF · JPG · PNG"));
            rightTech.Children.Add(MakeInfoLine("Страницы", "A4 · A5 · A6 · Letter"));
            Grid.SetColumn(rightTech, 1);
            tech.Children.Add(rightTech);
            sp.Children.Add(tech);

            Grid footer = new Grid();
            footer.Margin = new Thickness(0, 22, 0, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock copy = Ui.Text("© 2026 " + BuildInfo.Publisher + " · Все права защищены", "Text.Muted");
            copy.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(copy);
            Button close = new Button();
            close.Style = (Style)Application.Current.Resources["SecondaryButton"];
            close.Content = "Закрыть";
            close.Width = 116;
            close.Height = 40;
            close.Click += delegate { HideAbout(); };
            Grid.SetColumn(close, 1);
            footer.Children.Add(close);
            sp.Children.Add(footer);

            _aboutOverlay = overlay;
            _root.Children.Add(overlay);
        }

        private static Border MakeFeatureChip(string icon, string text)
        {
            Border chip = new Border();
            chip.Background = Ui.Res("Surface2");
            chip.BorderBrush = Ui.Res("BorderSoft");
            chip.BorderThickness = new Thickness(1);
            chip.CornerRadius = new CornerRadius(9);
            chip.Padding = new Thickness(10, 6, 11, 6);
            chip.Margin = new Thickness(0, 0, 8, 8);
            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.Children.Add(Ui.Icon(icon, 15, Ui.Res("Accent")));
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontSize = 12;
            tb.FontWeight = FontWeights.SemiBold;
            tb.Foreground = Ui.Res("TextSecondary");
            tb.Margin = new Thickness(7, 0, 0, 0);
            tb.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(tb);
            chip.Child = row;
            return chip;
        }

        private static StackPanel MakeInfoLine(string label, string value)
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.Margin = new Thickness(0, 2, 22, 4);
            TextBlock l = Ui.Text(label, "Text.Muted");
            l.Width = 78;
            sp.Children.Add(l);
            TextBlock v = new TextBlock();
            v.Text = value;
            v.FontSize = 12;
            v.Foreground = Ui.Res("TextSecondary");
            sp.Children.Add(v);
            return sp;
        }

        private void ShowAbout()
        {
            if (_aboutOverlay == null) return;
            _aboutOpen = true;
            _aboutOverlay.Visibility = Visibility.Visible;
            _aboutOverlay.Opacity = 1;
            Border card = _aboutOverlay.Child as Border;
            if (SystemParameters.ClientAreaAnimation)
            {
                _aboutOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
                if (card != null)
                {
                    ScaleTransform st = card.RenderTransform as ScaleTransform;
                    if (st != null)
                    {
                        DoubleAnimation scale = new DoubleAnimation(0.965, 1.0, TimeSpan.FromMilliseconds(180));
                        scale.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                        st.BeginAnimation(ScaleTransform.ScaleXProperty, scale);
                        st.BeginAnimation(ScaleTransform.ScaleYProperty, scale);
                    }
                }
            }
            if (_aboutCloseButton != null) _aboutCloseButton.Focus();
        }

        private void HideAbout()
        {
            if (_aboutOverlay == null) return;
            _aboutOpen = false;
            _aboutOverlay.Visibility = Visibility.Collapsed;
            if (_navScanner != null && _navScanner.IsChecked == true) _navScanner.Focus();
            else if (_navDiagnostics != null) _navDiagnostics.Focus();
        }
    }
}
