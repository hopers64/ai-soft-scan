using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using WinForms = System.Windows.Forms;

namespace AISoftScan
{
    public sealed class SaveDialog : Window
    {
        private readonly IList<PageItem> _pages;
        private readonly int _selectedIndex;
        private readonly Dictionary<ExportFormat, RadioButton> _formatButtons = new Dictionary<ExportFormat, RadioButton>();
        private readonly RadioButton _scopeAll;
        private readonly RadioButton _scopeCurrent;
        private readonly TextBox _folderBox;
        private readonly TextBox _nameBox;
        private readonly TextBlock _extLabel;
        private readonly TextBlock _summaryText;
        private readonly TextBlock _errorText;
        private readonly Button _saveButton;

        public ExportPlan Plan { get; private set; }

        public SaveDialog(Window owner, IList<PageItem> pages, int selectedIndex, AppSettings settings)
        {
            if (pages == null || pages.Count == 0) throw new ArgumentException("Нет страниц для сохранения.");
            _pages = pages;
            _selectedIndex = Math.Max(0, Math.Min(pages.Count - 1, selectedIndex));
            Owner = owner;
            Title = "Сохранить документ — " + AppInfo.ProductName;
            Width = 720;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = Ui.Res("Bg");
            Foreground = Ui.Res("TextPrimary");
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
        Ui.ApplyLightTitleBar(this);

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(28, 22, 28, 24);

            TextBlock title = Ui.Text("Сохранить документ", "Text.H1");
            title.FontSize = 25;
            root.Children.Add(title);

            string pagesText = pages.Count == 1 ? "1 страница" : (pages.Count + " страницы");
            if (pages.Count % 10 == 1 && pages.Count % 100 != 11) pagesText = pages.Count + " страница";
            else if ((pages.Count % 10 < 2 || pages.Count % 10 > 4) || (pages.Count % 100 >= 12 && pages.Count % 100 <= 14)) pagesText = pages.Count + " страниц";
            else pagesText = pages.Count + " страницы";
            TextBlock subtitle = Ui.Text("В документе " + pagesText + ". Выберите формат и место сохранения.", "Text.Secondary");
            subtitle.Margin = new Thickness(0, 5, 0, 19);
            root.Children.Add(subtitle);

            root.Children.Add(SectionLabel("ФОРМАТ"));
            UniformGrid grid = new UniformGrid();
            grid.Columns = 4;
            grid.Margin = new Thickness(0, 0, 0, 14);
            ExportFormat[] formats = new ExportFormat[] { ExportFormat.Pdf, ExportFormat.Jpg, ExportFormat.Png, ExportFormat.Tiff };
            string[] descs = new string[] { "Печать и отправка", "Фото и цвет", "Без потерь", "Архив, multi-page" };
            string[] icons = new string[] { Ico.Document, Ico.Image, Ico.Image, Ico.Document };
            for (int i = 0; i < formats.Length; i++)
            {
                ExportFormat f = formats[i];
                RadioButton rb = new RadioButton();
                rb.Style = (Style)Application.Current.Resources["CardRadio"];
                rb.GroupName = "SaveFormat";
                rb.Margin = new Thickness(0, 0, i == formats.Length - 1 ? 0 : 10, 0);
                rb.Height = 102;
                StackPanel sp = new StackPanel();
                StackPanel head = new StackPanel();
                head.Orientation = Orientation.Horizontal;
                Icon ic = Ui.Icon(icons[i], 21, Ui.Res("Accent"));
                head.Children.Add(ic);
                TextBlock ft = new TextBlock();
                ft.Text = f == ExportFormat.Pdf ? "PDF" : (f == ExportFormat.Jpg ? "JPG" : (f == ExportFormat.Png ? "PNG" : "TIFF"));
                ft.FontSize = 18;
                ft.FontWeight = FontWeights.SemiBold;
                ft.Foreground = Ui.Res("TextPrimary");
                ft.Margin = new Thickness(9, 0, 0, 0);
                ft.VerticalAlignment = VerticalAlignment.Center;
                head.Children.Add(ft);
                sp.Children.Add(head);
                TextBlock dt = new TextBlock();
                dt.Text = descs[i];
                dt.FontSize = 12;
                dt.Foreground = Ui.Res("TextMuted");
                dt.TextWrapping = TextWrapping.Wrap;
                dt.Margin = new Thickness(0, 10, 0, 0);
                dt.LineHeight = 16;
                sp.Children.Add(dt);
                rb.Content = sp;
                AutomationProperties.SetName(rb, "Формат " + ft.Text);
                rb.Checked += delegate { UpdateSummary(); };
                _formatButtons[f] = rb;
                grid.Children.Add(rb);
            }
            root.Children.Add(grid);

            if (pages.Count > 1)
            {
                root.Children.Add(SectionLabel("ЧТО СОХРАНИТЬ"));
                Grid scopeGrid = new Grid();
                scopeGrid.Margin = new Thickness(0, 0, 0, 14);
                scopeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                scopeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                scopeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                _scopeAll = MakeScopeRadio("Весь документ · " + pages.Count + " стр.", "SaveScope", true);
                _scopeAll.Tag = ExportScope.AllPages;
                _scopeAll.Checked += delegate { UpdateSummary(); };
                AutomationProperties.SetName(_scopeAll, "Сохранить весь документ");
                scopeGrid.Children.Add(_scopeAll);
                _scopeCurrent = MakeScopeRadio("Текущая страница · " + (_selectedIndex + 1), "SaveScope", false);
                _scopeCurrent.Tag = ExportScope.CurrentPage;
                Grid.SetColumn(_scopeCurrent, 2);
                _scopeCurrent.Checked += delegate { UpdateSummary(); };
                AutomationProperties.SetName(_scopeCurrent, "Сохранить текущую страницу");
                scopeGrid.Children.Add(_scopeCurrent);
                root.Children.Add(scopeGrid);
            }

            root.Children.Add(SectionLabel("ПАПКА"));
            Grid folderGrid = new Grid();
            folderGrid.Margin = new Thickness(0, 0, 0, 13);
            folderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _folderBox = new TextBox();
            _folderBox.Text = string.IsNullOrWhiteSpace(settings.LastFolder) ? settings.DefaultFolder : settings.LastFolder;
            AutomationProperties.SetName(_folderBox, "Папка для сохранения");
            _folderBox.TextChanged += delegate { UpdateSummary(); };
            folderGrid.Children.Add(_folderBox);
            Button browse = Ui.SecondaryButton(Ico.Folder, "Обзор…", 42);
            browse.Width = 112;
            browse.Margin = new Thickness(9, 0, 0, 0);
            browse.FontWeight = FontWeights.SemiBold;
            browse.Click += delegate { BrowseFolder(); };
            Grid.SetColumn(browse, 1);
            folderGrid.Children.Add(browse);
            root.Children.Add(folderGrid);

            root.Children.Add(SectionLabel("ИМЯ ФАЙЛА"));
            Grid nameGrid = new Grid();
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nameGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _nameBox = new TextBox();
            _nameBox.Text = "Скан_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
            AutomationProperties.SetName(_nameBox, "Имя файла");
            _nameBox.TextChanged += delegate { _errorText.Visibility = Visibility.Collapsed; UpdateSummary(); };
            nameGrid.Children.Add(_nameBox);
            _extLabel = new TextBlock();
            _extLabel.FontSize = 14;
            _extLabel.FontWeight = FontWeights.SemiBold;
            _extLabel.Foreground = Ui.Res("Accent");
            _extLabel.VerticalAlignment = VerticalAlignment.Center;
            _extLabel.Margin = new Thickness(11, 0, 3, 0);
            _extLabel.MinWidth = 44;
            AutomationProperties.SetName(_extLabel, "Расширение файла");
            Grid.SetColumn(_extLabel, 1);
            nameGrid.Children.Add(_extLabel);
            root.Children.Add(nameGrid);

            Border info = new Border();
            info.Background = Ui.Res("Surface");
            info.BorderBrush = Ui.Res("BorderSoft");
            info.BorderThickness = new Thickness(1);
            info.CornerRadius = new CornerRadius(8);
            info.Padding = new Thickness(14, 11, 14, 11);
            info.Margin = new Thickness(0, 15, 0, 0);
            Grid infoGrid = new Grid();
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            StackPanel infoIcon = new StackPanel();
            infoIcon.Children.Add(Ui.Icon(Ico.Info, 18, Ui.Res("Accent")));
            infoIcon.VerticalAlignment = VerticalAlignment.Top;
            infoIcon.Margin = new Thickness(0, 1, 10, 0);
            infoGrid.Children.Add(infoIcon);
            _summaryText = new TextBlock();
            _summaryText.FontSize = 12.5;
            _summaryText.Foreground = Ui.Res("TextSecondary");
            _summaryText.TextWrapping = TextWrapping.Wrap;
            _summaryText.LineHeight = 18;
            Grid.SetColumn(_summaryText, 1);
            infoGrid.Children.Add(_summaryText);
            info.Child = infoGrid;
            root.Children.Add(info);

            _errorText = new TextBlock();
            _errorText.Foreground = Ui.Res("Danger");
            _errorText.FontSize = 12.5;
            _errorText.TextWrapping = TextWrapping.Wrap;
            _errorText.Margin = new Thickness(2, 10, 0, 0);
            _errorText.Visibility = Visibility.Collapsed;
            root.Children.Add(_errorText);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 18, 0, 0);
            Button cancel = new Button();
            cancel.Style = (Style)Application.Current.Resources["SecondaryButton"];
            cancel.Content = "Отмена";
            cancel.Width = 116;
            cancel.Height = 44;
            cancel.IsCancel = true;
            buttons.Children.Add(cancel);
            _saveButton = Ui.PrimaryButton(Ico.Save, "Сохранить", 44);
            _saveButton.Width = 164;
            _saveButton.Margin = new Thickness(10, 0, 0, 0);
            _saveButton.IsDefault = true;
            _saveButton.Click += delegate { TryAccept(); };
            buttons.Children.Add(_saveButton);
            root.Children.Add(buttons);
            Border surface = new Border();
            surface.Background = Ui.Res("Bg");
            surface.Child = root;
            Content = surface;

            ExportFormat initial;
            if (!Enum.TryParse<ExportFormat>(settings.ExportFormat, true, out initial)) initial = ExportFormat.Pdf;
            if (!_formatButtons.ContainsKey(initial)) initial = ExportFormat.Pdf;
            _formatButtons[initial].IsChecked = true;
            if (_scopeAll != null) _scopeAll.IsChecked = true;
            UpdateSummary();

            Loaded += delegate
            {
                Activate();
                _nameBox.Focus();
                _nameBox.SelectAll();
            };
            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
            };
        }

        private static TextBlock SectionLabel(string text)
        {
            TextBlock tb = Ui.Text(text, "Text.Section");
            tb.Margin = new Thickness(1, 0, 0, 7);
            tb.FontSize = 11.5;
            return tb;
        }

        private static RadioButton MakeScopeRadio(string text, string group, bool selected)
        {
            RadioButton rb = new RadioButton();
            rb.Style = (Style)Application.Current.Resources["ChipRadio"];
            rb.GroupName = group;
            rb.Content = text;
            rb.Margin = new Thickness(0);
            rb.Height = 40;
            rb.IsChecked = selected;
            return rb;
        }

        private ExportFormat CurrentFormat
        {
            get
            {
                foreach (KeyValuePair<ExportFormat, RadioButton> pair in _formatButtons)
                    if (pair.Value.IsChecked == true) return pair.Key;
                return ExportFormat.Pdf;
            }
        }

        private ExportScope CurrentScope
        {
            get { return (_scopeCurrent != null && _scopeCurrent.IsChecked == true) ? ExportScope.CurrentPage : ExportScope.AllPages; }
        }

        private void UpdateSummary()
        {
            if (_summaryText == null) return;
            ExportFormat f = CurrentFormat;
            ExportScope scope = CurrentScope;
            _extLabel.Text = f == ExportFormat.Pdf ? ".pdf" : (f == ExportFormat.Jpg ? ".jpg" : (f == ExportFormat.Png ? ".png" : ".tiff"));
            string name = (_nameBox.Text ?? string.Empty).Trim();
            if (name.Length == 0) name = "Имя_файла";
            int count = scope == ExportScope.CurrentPage || _pages.Count == 1 ? 1 : _pages.Count;
            if (f == ExportFormat.Pdf)
            {
                _summaryText.Text = count == 1
                    ? "Будет создан один PDF-файл: " + name + ".pdf"
                    : "Будет создан один многостраничный PDF: " + count + " стр., файл " + name + ".pdf";
            }
            else if (count == 1 && f != ExportFormat.Tiff)
            {
                _summaryText.Text = "Будет создан один файл " + (f == ExportFormat.Jpg ? "JPG" : "PNG") + ": " + name + _extLabel.Text;
            }
            else if (f == ExportFormat.Tiff)
            {
                _summaryText.Text = "Будет создан один многостраничный TIFF (LZW): " + count + " стр., файл " + name + ".tiff";
            }
            else
            {
                int digits = Math.Max(2, _pages.Count.ToString().Length);
                string first = name + "_" + 1.ToString().PadLeft(digits, '0') + _extLabel.Text;
                string last = name + "_" + _pages.Count.ToString().PadLeft(digits, '0') + _extLabel.Text;
                _summaryText.Text = "Будет создано файлов: " + count + " (" + first + " … " + last + ") в выбранной папке.";
            }
        }

        private void BrowseFolder()
        {
            try
            {
                using (WinForms.FolderBrowserDialog dlg = new WinForms.FolderBrowserDialog())
                {
                    dlg.Description = "Выберите папку для сохранения сканов";
                    dlg.ShowNewFolderButton = true;
                    string current = (_folderBox.Text ?? string.Empty).Trim();
                    try { if (Directory.Exists(current)) dlg.SelectedPath = current; } catch { }
                    Win32WindowOwner wrapper = new Win32WindowOwner(new WindowInteropHelper(this).Handle);
                    if (dlg.ShowDialog(wrapper) == WinForms.DialogResult.OK)
                    {
                        _folderBox.Text = dlg.SelectedPath;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Выбор папки", ex);
                ShowError("Не удалось открыть окно выбора папки: " + ex.Message);
            }
        }

        private sealed class Win32WindowOwner : WinForms.IWin32Window
        {
            private readonly IntPtr _handle;
            public Win32WindowOwner(IntPtr handle) { _handle = handle; }
            public IntPtr Handle { get { return _handle; } }
        }

        private void ShowError(string message)
        {
            _errorText.Text = message;
            _errorText.Visibility = Visibility.Visible;
        }

        private void TryAccept()
        {
            string folder = (_folderBox.Text ?? string.Empty).Trim();
            string name = (_nameBox.Text ?? string.Empty).Trim();
            if (folder.Length == 0) { ShowError("Укажите папку для сохранения."); _folderBox.Focus(); return; }
            string nameError = ExportService.ValidateBaseName(name);
            if (nameError != null) { ShowError(nameError); _nameBox.Focus(); return; }
            try
            {
                folder = Environment.ExpandEnvironmentVariables(folder);
                folder = Path.GetFullPath(folder);
                if (File.Exists(folder)) { ShowError("По этому пути находится файл, а не папка. Выберите другую папку."); _folderBox.Focus(); return; }
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                ShowError("Не удалось использовать эту папку: " + ex.Message);
                _folderBox.Focus();
                return;
            }

            ExportFormat f = CurrentFormat;
            ExportScope scope = CurrentScope;
            if (scope == ExportScope.CurrentPage && _selectedIndex < 0)
            {
                ShowError("Текущая страница не выбрана. Сохраните весь документ или выберите страницу.");
                return;
            }
            string[] paths = ExportService.GetOutputPaths(MakePlan(f, scope, folder, name), _pages.Count);
            List<string> existing = new List<string>();
            foreach (string p in paths) if (File.Exists(p)) existing.Add(Path.GetFileName(p));
            if (existing.Count > 0)
            {
                string msg = existing.Count == 1
                    ? "Файл «" + existing[0] + "» уже существует. Заменить его?"
                    : "Уже существуют файлы: " + string.Join(", ", existing.ToArray()) + ". Заменить их?";
                MessageBoxResult r = MessageBox.Show(this, msg, "Подтверждение замены", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r != MessageBoxResult.Yes) return;
            }
            Plan = MakePlan(f, scope, folder, name);
            DialogResult = true;
        }

        private ExportPlan MakePlan(ExportFormat f, ExportScope scope, string folder, string name)
        {
            ExportPlan p = new ExportPlan();
            p.Format = f;
            p.Scope = _pages.Count == 1 ? ExportScope.AllPages : scope;
            p.Folder = folder;
            p.BaseName = name;
            p.SelectedIndex = _selectedIndex;
            return p;
        }
    }
}
