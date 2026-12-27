using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace AISoftScan
{
    public sealed partial class MainWindow
    {
        private RadioButton _setThemeLight, _setThemeDark, _setThemeSystem;
        private CheckBox _setAutoUpdate;
        private TextBox _setFeedBox, _setFolderBox;
        private ComboBox _setFormatBox;
        private TextBlock _setStatus;

        private void BuildSettingsView()
        {
            _settingsView = new Grid();
            _settingsView.Background = Ui.Res("Bg");
            _settingsView.Visibility = Visibility.Collapsed;
            Grid host = _scannerView.Parent as Grid;
            if (host != null) { Grid.SetRow(_settingsView, 0); host.Children.Add(_settingsView); }
            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _settingsView.Children.Add(scroll);
            StackPanel root = new StackPanel { Margin = new Thickness(24, 20, 24, 26), MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
            scroll.Content = root;

            TextBlock intro = Ui.Text("Настройки применяются к текущему пользователю и сохраняются в %APPDATA%\\AISoft\\Scan\\settings.xml.", "Text.Secondary");
            intro.FontSize = 12.5; intro.Margin = new Thickness(1, 0, 0, 16); intro.TextWrapping = TextWrapping.Wrap; root.Children.Add(intro);

            // Оформление
            StackPanel themeRow = new StackPanel { Orientation = Orientation.Horizontal };
            _setThemeLight = SettingsRadio("Светлая", "Theme"); _setThemeDark = SettingsRadio("Тёмная", "Theme"); _setThemeSystem = SettingsRadio("Системная", "Theme");
            _setThemeSystem.Margin = new Thickness(0, 0, 8, 0);
            themeRow.Children.Add(_setThemeLight); themeRow.Children.Add(_setThemeDark); themeRow.Children.Add(_setThemeSystem);
            root.Children.Add(SettingsCard("ОФОРМЛЕНИЕ", "Тема интерфейса. Тёмная тема и «Системная» применяются после перезапуска приложения.", themeRow));

            // Обновления
            _setAutoUpdate = new CheckBox { Content = "Проверять обновления автоматически при запуске и в фоне", FontSize = 13, Foreground = Ui.Res("TextPrimary"), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
            _setFeedBox = SettingsTextBox("https://…/stable/"); _setFeedBox.Margin = new Thickness(0, 0, 0, 5);
            TextBlock feedHint = Ui.Text("Адрес канала HTTPS. Оставьте пустым — будет использован встроенный GitHub-канал" + (string.IsNullOrWhiteSpace(BuildInfo.DefaultUpdateFeedUrl) ? " (в локальной демо-сборке он не задан)." : ": " + BuildInfo.DefaultUpdateFeedUrl), "Text.Muted");
            feedHint.FontSize = 11.5; feedHint.TextWrapping = TextWrapping.Wrap; feedHint.Margin = new Thickness(1, 0, 0, 10);
            StackPanel updateActions = new StackPanel { Orientation = Orientation.Horizontal };
            Button checkNow = SettingsButton("Проверить обновления сейчас", false); checkNow.Margin = new Thickness(0, 0, 8, 0); checkNow.Click += delegate { SaveSettingsFromView(); OpenUpdateDialog(); };
            Button openLogs = SettingsButton("Папка обновлений", true); openLogs.Click += delegate { OpenFolderSafe(System.IO.Path.Combine(AppPaths.LocalDataDirectory, "updates")); };
            updateActions.Children.Add(checkNow); updateActions.Children.Add(openLogs);
            StackPanel upd = new StackPanel(); upd.Children.Add(_setAutoUpdate); upd.Children.Add(new TextBlock { Text = "Адрес канала обновлений", FontSize = 12, Foreground = Ui.Res("TextSecondary"), Margin = new Thickness(0, 0, 0, 4) }); upd.Children.Add(_setFeedBox); upd.Children.Add(feedHint); upd.Children.Add(updateActions);
            root.Children.Add(SettingsCard("ОБНОВЛЕНИЯ", "Автопроверка включена по умолчанию. При отключении ручная проверка остаётся доступной в разделе «Обновления».", upd));

            // Сохранение
            Grid folderRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _setFolderBox = SettingsTextBox("Папка для сохранения сканов"); _setFolderBox.Margin = new Thickness(0, 0, 8, 0);
            Button browse = SettingsButton("Обзор…", true); browse.Height = 36; browse.Padding = new Thickness(14, 0, 14, 0); browse.Click += delegate { BrowseSettingsFolder(); };
            Grid.SetColumn(_setFolderBox, 0); Grid.SetColumn(browse, 1); folderRow.Children.Add(_setFolderBox); folderRow.Children.Add(browse);
            StackPanel savePanel = new StackPanel();
            savePanel.Children.Add(new TextBlock { Text = "Папка по умолчанию", FontSize = 12, Foreground = Ui.Res("TextSecondary"), Margin = new Thickness(0, 0, 0, 4) }); savePanel.Children.Add(folderRow);
            savePanel.Children.Add(new TextBlock { Text = "Формат по умолчанию", FontSize = 12, Foreground = Ui.Res("TextSecondary"), Margin = new Thickness(0, 0, 0, 4) });
            _setFormatBox = new ComboBox { Height = 36, Width = 180, HorizontalAlignment = HorizontalAlignment.Left, FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Background = Ui.Res("Surface2"), Foreground = Ui.Res("TextPrimary"), BorderBrush = Ui.Res("Border") };
            _setFormatBox.Items.Add("PDF"); _setFormatBox.Items.Add("JPG"); _setFormatBox.Items.Add("PNG"); _setFormatBox.Items.Add("TIFF");
            savePanel.Children.Add(_setFormatBox);
            root.Children.Add(SettingsCard("СОХРАНЕНИЕ", "Эти параметры подставляются в диалог сохранения и запоминаются между запусками.", savePanel));

            // Служебное
            StackPanel service = new StackPanel { Orientation = Orientation.Horizontal };
            Button openSettings = SettingsButton("Открыть папку настроек", true); openSettings.Margin = new Thickness(0, 0, 8, 0); openSettings.Click += delegate { OpenFolderSafe(AppPaths.SettingsDirectory); };
            Button reset = SettingsButton("Сбросить настройки", true); reset.Click += delegate { ResetSettingsWithConfirm(); };
            service.Children.Add(openSettings); service.Children.Add(reset);
            root.Children.Add(SettingsCard("СЛУЖЕБНОЕ", "Сброс вернёт светлую тему, автопроверку обновлений, стандартную папку и формат PDF. Сканы и журналы не удаляются.", service));

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 4, 0, 0) };
            Button save = Ui.PrimaryButton(Ico.ShieldCheck, "Сохранить настройки", 42); save.Width = 210; save.Click += delegate { SaveSettingsFromView(); };
            save.HorizontalAlignment = HorizontalAlignment.Left;
            actions.Children.Add(save);
            _setStatus = Ui.Text("", "Text.Muted"); _setStatus.FontSize = 12; _setStatus.VerticalAlignment = VerticalAlignment.Center; _setStatus.Margin = new Thickness(14, 0, 0, 0); actions.Children.Add(_setStatus);
            root.Children.Add(actions);
            RefreshSettingsView();
        }

        private RadioButton SettingsRadio(string text, string group)
        {
            RadioButton rb = MakeChip(text, group);
            rb.FontSize = 12.5; rb.Padding = new Thickness(16, 0, 16, 0); rb.Height = 34; rb.MinWidth = 126; rb.Margin = new Thickness(0, 0, 8, 0);
            return rb;
        }

        private TextBox SettingsTextBox(string tooltip)
        {
            TextBox tb = new TextBox { Height = 36, FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Foreground = Ui.Res("TextPrimary"), Background = Ui.Res("Surface2"), BorderBrush = Ui.Res("Border"), BorderThickness = new Thickness(1), Padding = new Thickness(9, 0, 9, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = tooltip };
            return tb;
        }

        private Button SettingsButton(string text, bool secondary)
        {
            Button b = secondary ? new Button() : new Button();
            b.Style = (Style)Application.Current.Resources["SecondaryButton"];
            b.Content = text; b.FontSize = 12; b.Height = 34; b.Padding = new Thickness(12, 0, 12, 0);
            return b;
        }

        private Border SettingsCard(string title, string subtitle, UIElement content)
        {
            Border card = new Border { Background = Ui.Res("Surface"), BorderBrush = Ui.Res("BorderSoft"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(20, 16, 20, 18), Margin = new Thickness(0, 0, 0, 12) };
            StackPanel sp = new StackPanel();
            TextBlock h = Ui.Text(title, "Text.Caption"); h.Margin = new Thickness(0, 0, 0, 4); sp.Children.Add(h);
            TextBlock d = Ui.Text(subtitle, "Text.Muted"); d.FontSize = 12; d.TextWrapping = TextWrapping.Wrap; d.Margin = new Thickness(0, 0, 0, 12); sp.Children.Add(d);
            sp.Children.Add(content); card.Child = sp; return card;
        }

        private void RefreshSettingsView()
        {
            if (_settingsView == null || _setThemeLight == null) return;
            _setThemeLight.IsChecked = _settings.Theme == "Light";
            _setThemeDark.IsChecked = _settings.Theme == "Dark";
            _setThemeSystem.IsChecked = _settings.Theme == "System";
            _setAutoUpdate.IsChecked = _settings.AutoCheckUpdates;
            _setFeedBox.Text = _settings.UpdateFeedUrl ?? string.Empty;
            _setFolderBox.Text = _settings.LastFolder ?? _settings.DefaultFolder;
            string fmt = string.IsNullOrWhiteSpace(_settings.ExportFormat) ? "Pdf" : _settings.ExportFormat;
            if (fmt == "Tiff") fmt = "TIFF"; else fmt = fmt.ToUpperInvariant();
            for (int i = 0; i < _setFormatBox.Items.Count; i++) if (string.Equals((string)_setFormatBox.Items[i], fmt, StringComparison.OrdinalIgnoreCase)) { _setFormatBox.SelectedIndex = i; break; }
            if (_setFormatBox.SelectedIndex < 0) _setFormatBox.SelectedIndex = 0;
            if (_setStatus != null) _setStatus.Text = string.Empty;
        }

        private void SaveSettingsFromView()
        {
            if (_settingsView == null) return;
            string oldTheme = _settings.Theme;
            string theme = _setThemeDark.IsChecked == true ? "Dark" : (_setThemeSystem.IsChecked == true ? "System" : "Light");
            _settings.Theme = theme;
            _settings.AutoCheckUpdates = _setAutoUpdate.IsChecked == true;
            _settings.UpdateFeedUrl = (_setFeedBox.Text ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(_settings.UpdateFeedUrl) && !_settings.UpdateFeedUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                _setStatus.Text = "Адрес канала должен начинаться с https://"; _setStatus.Foreground = Ui.Res("Danger"); return;
            }
            _settings.LastFolder = string.IsNullOrWhiteSpace(_setFolderBox.Text) ? _settings.DefaultFolder : _setFolderBox.Text.Trim();
            string f = _setFormatBox.SelectedItem as string ?? "PDF";
            _settings.ExportFormat = f == "PDF" ? "Pdf" : (f == "JPG" ? "Jpg" : (f == "PNG" ? "Png" : "Tiff"));
            _settings.ApplyScanSettings(_scan);
            bool ok = SettingsStore.Save(_settings);
            _setStatus.Foreground = ok ? Ui.Res("Success") : Ui.Res("Danger");
            _setStatus.Text = ok ? (theme != oldTheme ? "Сохранено. Новая тема применится после перезапуска." : "Настройки сохранены.") : "Не удалось сохранить настройки.";
            if (ok) ShowToast(theme != oldTheme ? "Настройки сохранены. Перезапустите приложение, чтобы применить тему." : "Настройки сохранены.", ToastKind.Success);
        }

        private void BrowseSettingsFolder()
        {
            try
            {
                using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dlg.Description = "Папка для сохранения сканов по умолчанию";
                    dlg.SelectedPath = _setFolderBox.Text;
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath)) _setFolderBox.Text = dlg.SelectedPath;
                }
            }
            catch (Exception ex) { _setStatus.Text = "Не удалось выбрать папку: " + ex.Message; _setStatus.Foreground = Ui.Res("Danger"); }
        }

        private void OpenFolderSafe(string path)
        {
            try { if (!string.IsNullOrWhiteSpace(path) && System.IO.Directory.Exists(path)) System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }

        private void ResetSettingsWithConfirm()
        {
            MessageBoxResult r = MessageBox.Show(this, "Сбросить настройки AI Soft Scan к значениям по умолчанию?\n\nТема, автопроверка обновлений, адрес канала, папка и формат сохранения будут сброшены. Сканы и журналы не удаляются.", "Настройки · Сброс", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) return;
            _settings.Theme = "Light"; _settings.AutoCheckUpdates = true; _settings.UpdateFeedUrl = string.Empty; _settings.LastFolder = _settings.DefaultFolder; _settings.ExportFormat = "Pdf";
            SettingsStore.Save(_settings); RefreshSettingsView();
            ShowToast("Настройки сброшены. Для смены темы перезапустите приложение.", ToastKind.Info);
        }
    }
}
