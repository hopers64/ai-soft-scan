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
    public sealed partial class MainWindow
    {
        private RadioButton _setThemeLight, _setThemeDark, _setThemeSystem;
        private CheckBox _setAutoUpdate, _setOpenFolder, _setBackgroundUpdate;
        private TextBox _setFeedBox, _setFolderBox;
        private readonly List<RadioButton> _settingsFormatRadios = new List<RadioButton>();
        private string _settingsFormat = "PDF";
        private TextBlock _printerChoiceText;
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
            root.Children.Add(SettingsCard("ОФОРМЛЕНИЕ", "Тема интерфейса. Светлая, тёмная или системная — переключается сразу, без перезапуска.", themeRow));

            // Обновления
            _setAutoUpdate = new CheckBox { Content = "Проверять обновления автоматически при запуске и в фоне", FontSize = 13, Foreground = Ui.Res("TextPrimary"), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
            _setBackgroundUpdate = new CheckBox { Content = "Проверять и заранее скачивать обновления при входе в Windows, даже когда приложение закрыто", FontSize = 13, Foreground = Ui.Res("TextPrimary"), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
            _setFeedBox = SettingsTextBox("https://…/stable/"); _setFeedBox.Margin = new Thickness(0, 0, 0, 5);
            TextBlock feedHint = Ui.Text("Адрес канала HTTPS. Оставьте пустым — будет использован встроенный GitHub-канал" + (string.IsNullOrWhiteSpace(BuildInfo.DefaultUpdateFeedUrl) ? " (в локальной демо-сборке он не задан)." : ": " + BuildInfo.DefaultUpdateFeedUrl), "Text.Muted");
            feedHint.FontSize = 11.5; feedHint.TextWrapping = TextWrapping.Wrap; feedHint.Margin = new Thickness(1, 0, 0, 10);
            StackPanel updateActions = new StackPanel { Orientation = Orientation.Horizontal };
            Button checkNow = SettingsButton("Проверить обновления сейчас", false); checkNow.Margin = new Thickness(0, 0, 8, 0); checkNow.Click += delegate { SaveSettingsFromView(); OpenUpdateDialog(); };
            Button openLogs = SettingsButton("Папка обновлений", true); openLogs.Click += delegate { OpenFolderSafe(System.IO.Path.Combine(AppPaths.LocalDataDirectory, "updates")); };
            updateActions.Children.Add(checkNow); updateActions.Children.Add(openLogs);
            StackPanel upd = new StackPanel(); upd.Children.Add(_setAutoUpdate); upd.Children.Add(_setBackgroundUpdate); upd.Children.Add(new TextBlock { Text = "Адрес канала обновлений", FontSize = 12, Foreground = Ui.Res("TextSecondary"), Margin = new Thickness(0, 0, 0, 4) }); upd.Children.Add(_setFeedBox); upd.Children.Add(feedHint); upd.Children.Add(updateActions);
            root.Children.Add(SettingsCard("ОБНОВЛЕНИЯ", "Автопроверка включена по умолчанию. При отключении ручная проверка остаётся доступной в разделе «Обновления».", upd));

            // Поддерживаемые устройства
            StackPanel devices = new StackPanel();
            TextBlock devText = Ui.Text("HP · Canon · Pantum · Kayocera/Kyocera · Xerox — сканирование через системный драйвер Windows WIA 2.0. Перед подключением установите полный драйвер/пакет производителя. Приложение не поставляет драйверы вендоров.", "Text.Secondary");
            devText.FontSize = 12.5; devText.TextWrapping = TextWrapping.Wrap; devText.Margin = new Thickness(0, 0, 0, 10); devices.Children.Add(devText);
            StackPanel devButtons = new StackPanel { Orientation = Orientation.Horizontal };
            Button models = SettingsButton("Список поддерживаемых моделей…", true); models.Margin = new Thickness(0, 0, 8, 0);
            models.Click += delegate { MessageBox.Show(this, DeviceCatalog.DescribeAll(), "Поддерживаемые принтеры и сканеры", MessageBoxButton.OK, MessageBoxImage.Information); };
            Button checkDev = SettingsButton("Проверить оборудование", true); checkDev.Click += delegate { NavigateTo(ViewDiagnostics); };
            devButtons.Children.Add(models); devButtons.Children.Add(checkDev); devices.Children.Add(devButtons);
            _printerChoiceText = Ui.Text(string.Empty, "Text.Secondary"); _printerChoiceText.FontSize = 12.5; _printerChoiceText.Margin = new Thickness(0, 10, 0, 7); devices.Children.Add(_printerChoiceText);
            Button choosePrinter = SettingsButton("Выбрать принтер для печати…", true);
            choosePrinter.Click += delegate { ShowPrinterChoiceMenu(choosePrinter); };
            StackPanel printerRow = new StackPanel { Orientation = Orientation.Horizontal }; printerRow.Children.Add(choosePrinter); devices.Children.Add(printerRow);
            root.Children.Add(SettingsCard("УСТРОЙСТВА И ДРАЙВЕРЫ", "Если в системе несколько сканеров, выберите нужный на экране «Сканер» кнопкой «Выбрать сканер».", devices));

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
            UniformGrid fmtGrid = new UniformGrid { Columns = 4, Width = 330, HorizontalAlignment = HorizontalAlignment.Left };
            string[] fmtTitles = new string[] { "PDF", "JPG", "PNG", "TIFF" };
            for (int i = 0; i < fmtTitles.Length; i++)
            {
                string fmt = fmtTitles[i];
                RadioButton rb = MakeChip(fmt, "SettingsFormat"); rb.FontSize = 12; rb.Padding = new Thickness(0); rb.Height = 33; rb.Margin = new Thickness(0, 0, i == fmtTitles.Length - 1 ? 0 : 6, 0);
                rb.Checked += delegate { if (!_profileGuard) _settingsFormat = fmt; };
                _settingsFormatRadios.Add(rb); fmtGrid.Children.Add(rb);
            }
            savePanel.Children.Add(fmtGrid);
            _setOpenFolder = new CheckBox { Content = "Открывать папку с файлами сразу после сохранения", FontSize = 13, Foreground = Ui.Res("TextPrimary"), Margin = new Thickness(0, 13, 0, 0) };
            savePanel.Children.Add(_setOpenFolder);
            root.Children.Add(SettingsCard("СОХРАНЕНИЕ", "Эти параметры подставляются в диалог сохранения и запоминаются между запусками.", savePanel));

            StackPanel portable = new StackPanel();
            bool portableNow = AppPaths.IsPortable;
            TextBlock portableText = Ui.Text(portableNow ? "Включён портативный режим: настройки и журналы хранятся в папке AISoftScanData рядом с программой. Его можно переносить на флешке." : "Портативный режим хранит настройки и журналы рядом с программой в папке AISoftScanData. Включите его для запуска с флешки; после включения перезапустите приложение.", "Text.Secondary");
            portableText.FontSize = 12.5; portableText.TextWrapping = TextWrapping.Wrap; portableText.Margin = new Thickness(0, 0, 0, 10); portable.Children.Add(portableText);
            if (!portableNow)
            {
                Button makePortable = SettingsButton("Включить портативный режим", true);
                makePortable.ToolTip = "Создаёт файл portable.flag рядом с EXE. EXE должен находиться в папке с правом записи (не Program Files).";
                makePortable.Click += delegate
                {
                    try
                    {
                        System.IO.File.WriteAllText(System.IO.Path.Combine(AppPaths.ApplicationDirectory, "portable.flag"), "AI Soft Scan portable mode\r\n", new System.Text.UTF8Encoding(false));
                        _setStatus.Foreground = Ui.Res("Success"); _setStatus.Text = "Портативный режим включён. Перезапустите приложение.";
                        MessageBox.Show(this, "Портативный режим включён.\r\n\r\nЗакройте и снова запустите AI Soft Scan — настройки и данные будут храниться в папке AISoftScanData рядом с EXE.", "Портативный режим", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex) { _setStatus.Foreground = Ui.Res("Danger"); _setStatus.Text = "Не удалось включить портативный режим: " + ex.Message + " Скопируйте программу в папку с правом записи."; }
                };
                portable.Children.Add(makePortable);
            }
            root.Children.Add(SettingsCard("ПОРТАТИВНЫЙ РЕЖИМ", "", portable));

            // Служебное
            WrapPanel service = new WrapPanel { Orientation = Orientation.Horizontal };
            Button openSettings = SettingsButton("Открыть папку настроек", true); openSettings.Margin = new Thickness(0, 0, 8, 0); openSettings.Click += delegate { OpenFolderSafe(AppPaths.SettingsDirectory); };
            Button export = SettingsButton("Сохранить копию настроек…", true); export.Margin = new Thickness(0, 0, 8, 0); export.Click += delegate { ExportSettingsFile(); };
            Button import = SettingsButton("Загрузить из файла…", true); import.Margin = new Thickness(0, 0, 8, 0); import.Click += delegate { ImportSettingsFile(); };
            Button reset = SettingsButton("Сбросить настройки", true); reset.Click += delegate { ResetSettingsWithConfirm(); };
            service.Children.Add(openSettings); service.Children.Add(export); service.Children.Add(import); service.Children.Add(reset);
            root.Children.Add(SettingsCard("СЛУЖЕБНОЕ", "Копию настроек можно сохранить в XML и перенести на другой компьютер. Сброс вернёт светлую тему, автопроверку, стандартную папку и PDF; сканы и журналы не удаляются.", service));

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
            TextBlock h = Ui.Text(title, "Text.Caption"); h.Margin = new Thickness(0, 0, 0, 4); if (!string.IsNullOrWhiteSpace(subtitle)) h.ToolTip = subtitle; sp.Children.Add(h);
            TextBlock d = Ui.Text(subtitle, "Text.Muted"); d.FontSize = 12; d.TextWrapping = TextWrapping.Wrap; d.Margin = new Thickness(0, 0, 0, 12); sp.Children.Add(d);
            sp.Children.Add(content); card.Child = sp; if (!string.IsNullOrWhiteSpace(subtitle)) card.ToolTip = subtitle; return card;
        }

        private void RefreshSettingsView()
        {
            if (_settingsView == null || _setThemeLight == null) return;
            _setThemeLight.IsChecked = _settings.Theme == "Light";
            _setThemeDark.IsChecked = _settings.Theme == "Dark";
            _setThemeSystem.IsChecked = _settings.Theme == "System";
            _setAutoUpdate.IsChecked = _settings.AutoCheckUpdates;
            RefreshPrinterChoiceText();
            _setBackgroundUpdate.IsChecked = _settings.BackgroundUpdateCheck;
            _setOpenFolder.IsChecked = _settings.OpenFolderAfterSave;
            _setFeedBox.Text = _settings.UpdateFeedUrl ?? string.Empty;
            _setFolderBox.Text = _settings.LastFolder ?? _settings.DefaultFolder;
            string fmt = string.IsNullOrWhiteSpace(_settings.ExportFormat) ? "Pdf" : _settings.ExportFormat;
            if (fmt == "Tiff") fmt = "TIFF"; else fmt = fmt.ToUpperInvariant();
            _settingsFormat = fmt;
            bool previousGuard = _profileGuard;
            _profileGuard = true;
            try { foreach (RadioButton rb in _settingsFormatRadios) rb.IsChecked = string.Equals((string)rb.Content, fmt, StringComparison.OrdinalIgnoreCase); }
            finally { _profileGuard = previousGuard; }
            if (_setStatus != null) _setStatus.Text = string.Empty;
        }

        private void SaveSettingsFromView()
        {
            if (_settingsView == null) return;
            string oldTheme = _settings.Theme;
            string theme = _setThemeDark.IsChecked == true ? "Dark" : (_setThemeSystem.IsChecked == true ? "System" : "Light");
            _settings.Theme = theme;
            _settings.AutoCheckUpdates = _setAutoUpdate.IsChecked == true;
            bool oldBackground = _settings.BackgroundUpdateCheck;
            bool newBackground = _setBackgroundUpdate.IsChecked == true;
            if (newBackground != oldBackground)
            {
                string taskError;
                if (!BackgroundUpdateTask.Apply(newBackground, out taskError))
                {
                    _setBackgroundUpdate.IsChecked = oldBackground;
                    _setStatus.Text = "Не удалось настроить фоновую задачу: " + taskError;
                    _setStatus.Foreground = Ui.Res("Danger");
                    return;
                }
                _settings.BackgroundUpdateCheck = newBackground;
            }
            _settings.OpenFolderAfterSave = _setOpenFolder.IsChecked == true;
            _settings.UpdateFeedUrl = (_setFeedBox.Text ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(_settings.UpdateFeedUrl) && !_settings.UpdateFeedUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                _setStatus.Text = "Адрес канала должен начинаться с https://"; _setStatus.Foreground = Ui.Res("Danger"); return;
            }
            _settings.LastFolder = string.IsNullOrWhiteSpace(_setFolderBox.Text) ? _settings.DefaultFolder : _setFolderBox.Text.Trim();
            string f = _settingsFormat ?? "PDF";
            _settings.ExportFormat = f == "PDF" ? "Pdf" : (f == "JPG" ? "Jpg" : (f == "PNG" ? "Png" : "Tiff"));
            _settings.ApplyScanSettings(_scan);
            bool ok = SettingsStore.Save(_settings);
            if (ok && theme != oldTheme && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AISOFT_NO_LIVE_THEME")))
            {
                if (TrySwitchThemeLive()) return;
            }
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

        private void RefreshPrinterChoiceText()
        {
            if (_printerChoiceText == null) return;
            _printerChoiceText.Text = string.IsNullOrWhiteSpace(_settings.PreferredPrinter)
                ? "Принтер для печати: системный по умолчанию. При каждом Ctrl+P можно выбрать другой — последний выбор запомнится."
                : "Принтер для печати: " + _settings.PreferredPrinter + ". При Ctrl+P можно выбрать другой — последний выбор запомнится.";
        }

        private void ShowPrinterChoiceMenu(Button anchor)
        {
            ContextMenu menu = new ContextMenu();
            menu.Background = Ui.Res("Surface2"); menu.Foreground = Ui.Res("TextPrimary"); menu.BorderBrush = Ui.Res("Border");
            MenuItem auto = new MenuItem { Header = "Системный принтер по умолчанию", Foreground = Ui.Res("TextPrimary"), Background = Ui.Res("Surface2") };
            auto.Click += delegate { _settings.PreferredPrinter = string.Empty; SettingsStore.Save(_settings); RefreshPrinterChoiceText(); };
            menu.Items.Add(auto);
            try
            {
                foreach (PrinterRecord p in WinSpoolService.ListPrinters())
                {
                    if (p.IsVirtual) continue;
                    PrinterRecord chosen = p;
                    string brand = DeviceCatalog.DetectBrand(p.Name + " " + p.DriverName);
                    MenuItem mi = new MenuItem { Header = (brand == null ? "" : brand + " · ") + p.Name + (p.IsDefault ? "  (по умолчанию)" : ""), Foreground = Ui.Res("TextPrimary"), Background = Ui.Res("Surface2") };
                    mi.Click += delegate { _settings.PreferredPrinter = chosen.Name; SettingsStore.Save(_settings); RefreshPrinterChoiceText(); ShowToast("Принтер для печати: " + chosen.Name, ToastKind.Success); };
                    menu.Items.Add(mi);
                }
            }
            catch (Exception ex) { ShowToast("Не удалось получить список принтеров: " + ex.Message, ToastKind.Error); }
            menu.PlacementTarget = anchor; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.IsOpen = true;
        }

        private void OpenFolderSafe(string path)
        {
            try { if (!string.IsNullOrWhiteSpace(path) && System.IO.Directory.Exists(path)) System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }

        private void ResetSettingsWithConfirm()
        {
            MessageBoxResult r = MessageBox.Show(this, "Сбросить настройки AI Soft Scan к значениям по умолчанию?\n\nТема, автопроверка обновлений, адрес канала, папка и формат сохранения будут сброшены. Сканы и журналы не удаляются.", "Настройки · Сброс", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) return;
            string oldTheme = _settings.Theme;
            string ignoredTaskError;
            if (_settings.BackgroundUpdateCheck) BackgroundUpdateTask.Apply(false, out ignoredTaskError);
            _settings.Theme = "Light"; _settings.AutoCheckUpdates = true; _settings.BackgroundUpdateCheck = false; _settings.OpenFolderAfterSave = false; _settings.UpdateFeedUrl = string.Empty; _settings.LastFolder = _settings.DefaultFolder; _settings.ExportFormat = "Pdf";
            SettingsStore.Save(_settings); RefreshSettingsView();
            if (oldTheme != "Light" && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AISOFT_NO_LIVE_THEME")) && TrySwitchThemeLive()) return;
            ShowToast("Настройки сброшены.", ToastKind.Info);
        }

        private void ExportSettingsFile()
        {
            try
            {
                Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
                dlg.Title = "Сохранить копию настроек AI Soft Scan";
                dlg.Filter = "Настройки AI Soft Scan (*.xml)|*.xml";
                dlg.FileName = "AI-Soft-Scan-settings.xml";
                if (dlg.ShowDialog(this) != true) return;
                bool ok = SettingsStore.Export(_settings, dlg.FileName);
                _setStatus.Foreground = ok ? Ui.Res("Success") : Ui.Res("Danger");
                _setStatus.Text = ok ? "Копия настроек сохранена." : "Не удалось сохранить копию настроек.";
            }
            catch (Exception ex) { _setStatus.Text = ex.Message; _setStatus.Foreground = Ui.Res("Danger"); }
        }

        private void ImportSettingsFile()
        {
            try
            {
                Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
                dlg.Title = "Загрузить настройки AI Soft Scan из файла";
                dlg.Filter = "Настройки AI Soft Scan (*.xml)|*.xml|Все файлы (*.*)|*.*";
                if (dlg.ShowDialog(this) != true) return;
                AppSettings imported = SettingsStore.Import(dlg.FileName);
                if (imported == null) { _setStatus.Text = "Файл не является корректной копией настроек AI Soft Scan."; _setStatus.Foreground = Ui.Res("Danger"); return; }
                string oldTheme = _settings.Theme;
                _settings.Theme = imported.Theme; _settings.AutoCheckUpdates = imported.AutoCheckUpdates; _settings.OpenFolderAfterSave = imported.OpenFolderAfterSave;
                _settings.UpdateFeedUrl = imported.UpdateFeedUrl; _settings.LastFolder = imported.LastFolder; _settings.ExportFormat = imported.ExportFormat;
                if (!SettingsStore.Save(_settings)) { _setStatus.Text = "Не удалось сохранить импортированные настройки."; _setStatus.Foreground = Ui.Res("Danger"); return; }
                RefreshSettingsView();
                if (_settings.Theme != oldTheme && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AISOFT_NO_LIVE_THEME")) && TrySwitchThemeLive()) return;
                _setStatus.Text = "Настройки загружены из файла."; _setStatus.Foreground = Ui.Res("Success");
            }
            catch (Exception ex) { _setStatus.Text = "Не удалось загрузить настройки: " + ex.Message; _setStatus.Foreground = Ui.Res("Danger"); }
        }

        /// <summary>Мгновенно применяет тему: создаёт окно с новой палитрой и переносит документ, не завершая приложение.</summary>
        private bool TrySwitchThemeLive()
        {
            if (_isScanning || _isExporting)
            {
                ShowToast("Дождитесь окончания операции — затем тема применится автоматически.", ToastKind.Info, "Повторить", delegate { SaveSettingsFromView(); });
                return false;
            }
            try
            {
                ThemeLoader.Load(_settings.Theme);
                MainWindow next = new MainWindow();
                foreach (PageItem p in _pages) next._pages.Add(p);
                next._selectedIndex = _selectedIndex;
                next._documentDirty = _documentDirty;
                next._isDemoDocument = _isDemoDocument;
                next._scan = _scan;
                next.WindowStartupLocation = WindowStartupLocation.Manual;
                next.Left = Left; next.Top = Top; next.Width = Width; next.Height = Height; next.WindowState = WindowState;
                Application app = Application.Current;
                app.ShutdownMode = ShutdownMode.OnLastWindowClose;
                app.MainWindow = next;
                next.Show();
                next.NavigateTo(ViewSettings);
                next.RefreshSettingsView();
                next.ShowToast("Тема применена.", ToastKind.Success);
                _allowClose = true;
                Close();
                return true;
            }
            catch (Exception ex)
            {
                ShowToast("Не удалось применить тему на лету: " + ex.Message + ". Перезапустите приложение.", ToastKind.Error);
                return false;
            }
        }
    }
}
