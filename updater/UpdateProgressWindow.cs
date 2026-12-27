using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AISoftScan.Updates;

namespace AISoftScan.Updater
{
    /// <summary>Окно прогресса обновления: этапы, процент, итог и откат.</summary>
    public sealed class UpdateProgressWindow : Window
    {
        private readonly UpdaterState _state;
        private readonly string _updatesDir;
        private readonly Application _app;
        private readonly TextBlock _title;
        private readonly TextBlock _subtitle;
        private readonly TextBlock _status;
        private readonly TextBlock _percent;
        private readonly Rectangle _fill;
        private readonly Border _track;
        private readonly TextBlock _step1;
        private readonly TextBlock _step2;
        private readonly TextBlock _step3;
        private readonly Button _close;
        private readonly Button _log;
        private int _value;
        private bool _finished;

        private static SolidColorBrush B(string hex) { return (SolidColorBrush)new BrushConverter().ConvertFromString(hex); }

        public UpdateProgressWindow(UpdaterState state, string updatesDir, Application app)
        {
            _state = state; _updatesDir = updatesDir; _app = app;
            Title = "AI Soft Scan · Обновление " + state.ToVersion;
            Width = 540; Height = 380; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = B("#F3F4F6"); Foreground = B("#18212C"); FontFamily = new FontFamily("Segoe UI"); Topmost = true;
            BuildUi(out _title, out _subtitle, out _status, out _percent, out _fill, out _track, out _step1, out _step2, out _step3, out _close, out _log);
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { if (!_finished) e.Cancel = true; };
        }

        private void BuildUi(out TextBlock title, out TextBlock subtitle, out TextBlock status, out TextBlock percent, out Rectangle fill, out Border track, out TextBlock step1, out TextBlock step2, out TextBlock step3, out Button close, out Button log)
        {
            Grid root = new Grid(); root.Margin = new Thickness(28, 22, 28, 20); root.Background = Brushes.Transparent;
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal };
            Border mark = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(8), Background = B("#1C5AA6") };
            TextBlock markText = new TextBlock { Text = "AI", Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mark.Child = markText; brand.Children.Add(mark);
            brand.Children.Add(new TextBlock { Text = "KASOFT-Ai  ·  AI Soft Scan", Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = B("#1C5AA6") });
            Grid.SetRow(brand, 0); root.Children.Add(brand);

            title = new TextBlock { Text = "Обновляем программу", FontSize = 25, FontWeight = FontWeights.SemiBold, Foreground = B("#18212C"), Margin = new Thickness(0, 16, 0, 2) };
            Grid.SetRow(title, 1); root.Children.Add(title);
            subtitle = new TextBlock { Text = "Версия " + _state.FromVersion + "  →  " + _state.ToVersion, FontSize = 13.5, Foreground = B("#5F6C7D") };
            Grid.SetRow(subtitle, 2); root.Children.Add(subtitle);

            StackPanel content = new StackPanel { Margin = new Thickness(0, 18, 0, 0) };
            status = new TextBlock { Text = "Подготовка обновления…", FontSize = 14, Foreground = B("#18212C"), TextTrimming = TextTrimming.CharacterEllipsis };
            content.Children.Add(status);
            Grid progressRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            track = new Border { Height = 12, CornerRadius = new CornerRadius(6), Background = B("#E4E8ED"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            fill = new Rectangle { Height = 12, RadiusX = 6, RadiusY = 6, Fill = B("#1C5AA6"), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            track.Child = fill; Grid.SetColumn(track, 0); progressRow.Children.Add(track);
            percent = new TextBlock { Text = "0 %", FontSize = 21, FontWeight = FontWeights.SemiBold, MinWidth = 70, TextAlignment = TextAlignment.Right, Foreground = B("#1C5AA6") };
            Grid.SetColumn(percent, 1); progressRow.Children.Add(percent);
            track.SizeChanged += delegate { UpdateFill(); };
            content.Children.Add(progressRow);

            StackPanel steps = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            step1 = Step("1  Проверка пакета"); step2 = Step("2  Установка файлов"); step3 = Step("3  Проверка запуска");
            steps.Children.Add(step1); steps.Children.Add(Gap()); steps.Children.Add(step2); steps.Children.Add(Gap()); steps.Children.Add(step3);
            content.Children.Add(steps);
            Grid.SetRow(content, 3); root.Children.Add(content);

            StackPanel footer = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            TextBlock hint = new TextBlock { Text = "Не выключайте компьютер. Если новая версия не запустится, предыдущая восстановится автоматически.", FontSize = 11.5, Foreground = B("#5F6C7D"), TextWrapping = TextWrapping.Wrap };
            footer.Children.Add(hint);
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            log = SmallButton("Открыть журнал"); log.Visibility = Visibility.Collapsed; log.Click += delegate { OpenLog(); };
            buttons.Children.Add(log);
            Button min = SmallButton("Свернуть"); min.Margin = new Thickness(0, 0, 8, 0); min.Click += delegate { WindowState = WindowState.Minimized; };
            buttons.Children.Add(min);
            close = SmallButton("Закрыть"); close.Visibility = Visibility.Collapsed; close.Margin = new Thickness(8, 0, 0, 0); close.Click += delegate { _finished = true; Close(); };
            buttons.Children.Add(close);
            footer.Children.Add(buttons);
            Grid.SetRow(footer, 5); root.Children.Add(footer);
            Content = root;
        }

        private static TextBlock Step(string text) { return new TextBlock { Text = text, FontSize = 11.5, Foreground = B("#8A96A3"), FontWeight = FontWeights.SemiBold }; }
        private static TextBlock Gap() { return new TextBlock { Text = "·", FontSize = 12, Foreground = B("#C0C7D0"), Margin = new Thickness(7, 0, 7, 0) }; }
        private static Button SmallButton(string text)
        {
            Button b = new Button { Content = text, Padding = new Thickness(13, 6, 13, 7), FontFamily = new FontFamily("Segoe UI"), FontSize = 12.5, Background = Brushes.White, Foreground = B("#18212C"), BorderBrush = B("#D5DCE4"), BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
            return b;
        }

        private void UpdateFill()
        {
            double w = _track.ActualWidth - 0;
            _fill.Width = Math.Max(0, Math.Min(w, w * _value / 100.0));
        }

        public void SetState(int percent, string message)
        {
            _value = Math.Max(0, Math.Min(100, percent));
            _percent.Text = _value.ToString() + " %";
            _status.Text = message ?? string.Empty;
            UpdateFill();
            _step1.Foreground = B(_value >= 15 ? "#1C5AA6" : "#8A96A3");
            _step2.Foreground = B(_value >= 15 ? (_value >= 90 ? "#1C5AA6" : "#18212C") : "#8A96A3");
            _step3.Foreground = B(_value >= 90 ? "#18212C" : "#8A96A3");
        }

        public void Finish(int exitCode)
        {
            string status = "failed"; string message = "Обновление не завершено.";
            try
            {
                string path = System.IO.Path.Combine(_updatesDir, "update-result.json");
                if (File.Exists(path))
                {
                    UpdaterResult r = UpdateJson.Deserialize<UpdaterResult>(File.ReadAllBytes(path));
                    if (r != null && !string.IsNullOrWhiteSpace(r.Status)) { status = r.Status; message = r.Message ?? message; }
                }
            }
            catch { }
            _finished = true;
            if (status == "success")
            {
                _value = 100; _percent.Text = "100 %"; _percent.Foreground = B("#1D7A51"); _fill.Fill = B("#1D7A51"); UpdateFill();
                _title.Text = "Обновление завершено"; _status.Text = "AI Soft Scan " + _state.ToVersion + " установлен и готов к работе"; _status.Foreground = B("#1D7A51");
                _step1.Foreground = _step2.Foreground = _step3.Foreground = B("#1D7A51");
                DispatcherTimer timer = new DispatcherTimer(); timer.Interval = TimeSpan.FromMilliseconds(1300); timer.Tick += delegate { timer.Stop(); _app.Shutdown(0); }; timer.Start();
            }
            else if (status == "rolled_back")
            {
                _value = 100; _percent.Text = "100 %"; _percent.Foreground = B("#9A6500"); _fill.Fill = B("#D89B2B"); UpdateFill();
                _title.Text = "Восстановлена предыдущая версия"; _status.Text = message; _status.Foreground = B("#9A6500"); _status.TextWrapping = TextWrapping.Wrap;
                _close.Visibility = Visibility.Visible; _log.Visibility = Visibility.Visible;
                DispatcherTimer timer = new DispatcherTimer(); timer.Interval = TimeSpan.FromMilliseconds(5500); timer.Tick += delegate { timer.Stop(); if (!_finished) return; _app.Shutdown(0); }; timer.Start();
            }
            else
            {
                _percent.Text = "—"; _percent.Foreground = B("#B42318"); _fill.Fill = B("#B42318"); _value = 100; UpdateFill();
                _title.Text = "Не удалось обновить"; _status.Text = message; _status.Foreground = B("#B42318"); _status.TextWrapping = TextWrapping.Wrap;
                _close.Visibility = Visibility.Visible; _log.Visibility = Visibility.Visible;
            }
        }

        private void OpenLog()
        {
            try { string log = System.IO.Path.Combine(_updatesDir, "update.log"); if (File.Exists(log)) System.Diagnostics.Process.Start("notepad.exe", "\"" + log + "\""); } catch { }
        }
    }
}
