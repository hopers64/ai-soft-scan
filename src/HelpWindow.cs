using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AISoftScan
{
    /// <summary>Встроенное руководство пользователя: читает wiki-страницы из ресурсов EXE, без интернета и браузера.</summary>
    public sealed class HelpWindow : Window
    {
        private sealed class Page { public string File; public string Title; public string Hint; public Page(string f, string t, string h) { File = f; Title = t; Hint = h; } }
        private static readonly Page[] Pages = new Page[]
        {
            new Page("Home", "Обзор и горячие клавиши", "С чего начать и шпаргалка по клавишам"),
            new Page("Installation", "Установка и обновление", "Установщик, портативный режим, обновления"),
            new Page("Scanning", "Сканирование и документ", "Сканер, профили, улучшение, страницы"),
            new Page("Saving-and-Printing", "Сохранение и печать", "PDF, JPG, PNG, TIFF, печать и принтер"),
            new Page("Settings", "Настройки", "Тема, обновления, устройства, сохранение"),
            new Page("Diagnostics-and-Devices", "Проверка и устройства", "WIA, драйверы, принтеры, отчёт"),
            new Page("FAQ", "Частые вопросы", "Ошибки, ограничения, советы")
        };
        private readonly WebBrowser _browser;
        private readonly ListBox _list;
        private readonly TextBlock _pageTitle;

        public HelpWindow(Window owner)
        {
            Owner = owner; Title = "Как пользоваться — AI Soft Scan"; Width = 1060; Height = 760; MinWidth = 840; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Ui.Res("Bg"); Foreground = Ui.Res("TextPrimary"); FontFamily = new FontFamily("Segoe UI");
            Grid root = new Grid(); root.Margin = new Thickness(22, 18, 22, 18);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel header = new StackPanel { Margin = new Thickness(2, 0, 0, 14) };
            header.Children.Add(new TextBlock { Text = "Как пользоваться AI Soft Scan", FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("TextPrimary") });
            header.Children.Add(new TextBlock { Text = "Руководство встроено в программу — читайте без интернета. Выберите раздел слева.", FontSize = 13, Foreground = Ui.Res("TextSecondary"), Margin = new Thickness(0, 5, 0, 0) });
            Grid.SetRow(header, 0); root.Children.Add(header);

            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(235) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _list = new ListBox { Background = Ui.Res("Surface"), Foreground = Ui.Res("TextPrimary"), BorderBrush = Ui.Res("BorderSoft"), BorderThickness = new Thickness(1), Padding = new Thickness(5), FontSize = 13.5, Margin = new Thickness(0, 0, 12, 0) };
            foreach (Page p in Pages)
            {
                StackPanel item = new StackPanel { Margin = new Thickness(4, 6, 4, 6) };
                item.Children.Add(new TextBlock { Text = p.Title, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("TextPrimary"), TextWrapping = TextWrapping.Wrap });
                item.Children.Add(new TextBlock { Text = p.Hint, FontSize = 11.5, Foreground = Ui.Res("TextSecondary"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
                _list.Items.Add(item);
            }
            _list.SelectionChanged += delegate { if (_list.SelectedIndex >= 0) ShowPage(Pages[_list.SelectedIndex]); };
            Grid.SetColumn(_list, 0); body.Children.Add(_list);

            Grid right = new Grid(); Grid.SetColumn(right, 1);
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _pageTitle = new TextBlock { FontSize = 16.5, FontWeight = FontWeights.SemiBold, Foreground = Ui.Res("TextPrimary"), Margin = new Thickness(4, 0, 0, 8) };
            Grid.SetRow(_pageTitle, 0); right.Children.Add(_pageTitle);
            _browser = new WebBrowser { IsEnabled = true, Focusable = false };
            Grid.SetRow(_browser, 1); right.Children.Add(_browser);
            body.Children.Add(right);
            Grid.SetRow(body, 1); root.Children.Add(body);

            Grid footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock note = new TextBlock { Text = "Подсказки также появляются при наведении на пункты меню и названия разделов.", FontSize = 12, Foreground = Ui.Res("TextSecondary"), VerticalAlignment = VerticalAlignment.Center };
            footer.Children.Add(note);
            Button close = Ui.SecondaryButton(Ico.ArrowLeft, "Закрыть руководство", 38); close.Width = 210; close.Margin = new Thickness(10, 0, 0, 0); close.Click += delegate { Close(); };
            Grid.SetColumn(close, 1); footer.Children.Add(close);
            Grid.SetRow(footer, 2); root.Children.Add(footer);
            Content = root;
            PreviewKeyDown += delegate(object s, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Escape) Close(); };
            _list.SelectedIndex = 0;
            Loaded += delegate { _list.Focus(); };
        }

        private void ShowPage(Page page)
        {
            _pageTitle.Text = page.Title;
            string md = LoadMarkdown(page.File);
            _browser.NavigateToString(BuildHtml(page.Title, MarkdownToHtml(md)));
        }

        private static string LoadMarkdown(string name)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("AISoftScan.Help." + name + ".md"))
                {
                    if (stream == null) return "Страница руководства недоступна в этой сборке.";
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
                }
            }
            catch (Exception ex) { return "Не удалось открыть руководство: " + ex.Message; }
        }

        private static string Inline(string s)
        {
            s = System.Net.WebUtility.HtmlEncode(s ?? string.Empty);
            s = Regex.Replace(s, @"\*\*(.+?)\*\*", "<strong>$1</strong>");
            s = Regex.Replace(s, @"`([^`]+)`", "<code>$1</code>");
            s = Regex.Replace(s, @"\[([^\]]+)\]\(([^)]+)\)", "<a href=\"$2\">$1</a>");
            return s;
        }

        private static string MarkdownToHtml(string md)
        {
            StringBuilder sb = new StringBuilder();
            string[] lines = (md ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            bool inList = false; bool inTable = false; bool firstTableRow = true;
            Action closeList = delegate { if (inList) { sb.AppendLine("</ul>"); inList = false; } };
            Action closeTable = delegate { if (inTable) { sb.AppendLine("</tbody></table>"); inTable = false; } };
            foreach (string raw in lines)
            {
                string line = raw.TrimEnd();
                string trimmed = line.Trim();
                if (trimmed.StartsWith("|") && trimmed.EndsWith("|"))
                {
                    closeList();
                    string[] cells = trimmed.Trim('|').Split('|');
                    bool sep = true; foreach (string c in cells) if (!Regex.IsMatch(c.Trim(), @"^:?-{2,}:?$")) { sep = false; break; }
                    if (sep) continue;
                    if (!inTable) { closeTable(); sb.AppendLine("<table>"); sb.AppendLine("<tbody>"); inTable = true; firstTableRow = true; }
                    sb.Append("<tr>");
                    foreach (string c in cells) { string tag = firstTableRow ? "th" : "td"; sb.Append("<" + tag + ">" + Inline(c.Trim()) + "</" + tag + ">"); }
                    sb.AppendLine("</tr>"); firstTableRow = false; continue;
                }
                closeTable();
                if (trimmed.Length == 0) { closeList(); continue; }
                if (Regex.IsMatch(trimmed, @"^[-*_]{3,}$")) { closeList(); sb.AppendLine("<hr>"); continue; }
                int level = 0; while (level < trimmed.Length && trimmed[level] == '#') level++;
                if (level > 0 && level < 6 && trimmed.Length > level && trimmed[level] == ' ')
                {
                    closeList(); int h = Math.Min(6, level + 1);
                    sb.AppendLine("<h" + h + ">" + Inline(trimmed.Substring(level + 1).Trim()) + "</h" + h + ">"); continue;
                }
                if (trimmed.StartsWith("- ") || trimmed.StartsWith("* "))
                {
                    if (!inList) { sb.AppendLine("<ul>"); inList = true; }
                    sb.AppendLine("<li>" + Inline(trimmed.Substring(2).Trim()) + "</li>"); continue;
                }
                closeList();
                sb.AppendLine("<p>" + Inline(trimmed) + "</p>");
            }
            closeList(); closeTable();
            return sb.ToString();
        }

        private static string BuildHtml(string title, string body)
        {
            return "<!doctype html><html><head><meta charset=\"utf-8\"><style>" +
                "body{margin:0;padding:4px 14px 22px 4px;background:#ffffff;color:#18212c;font:14px/1.55 'Segoe UI',Arial,sans-serif}" +
                "h1{font-size:23px;color:#18212c;margin:8px 0 10px}h2{font-size:19px;color:#18212c;margin:20px 0 8px;padding-bottom:4px;border-bottom:1px solid #e4e8ed}h3{font-size:16px;margin:16px 0 6px}" +
                "p{margin:7px 0}ul{margin:6px 0 10px 0;padding-left:22px}li{margin:4px 0}a{color:#1c5aa6}code{background:#f3f4f6;border:1px solid #e4e8ed;border-radius:3px;padding:0 4px;font-family:Consolas,monospace;font-size:12.5px}" +
                "table{border-collapse:collapse;margin:10px 0 14px;width:100%}th,td{border:1px solid #d3d9e1;padding:6px 9px;text-align:left;vertical-align:top;font-size:13px}th{background:#f4f6f8}hr{border:0;border-top:1px solid #e4e8ed;margin:16px 0}" +
                "</style></head><body>" + body + "</body></html>";
        }
    }
}
