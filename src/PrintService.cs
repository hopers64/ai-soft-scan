using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Printing;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AISoftScan
{
    /// <summary>Печать документа через штатный диалог Windows и любой установленный драйвер принтера.</summary>
    public static class PrintService
    {
        public static string Print(IList<PageItem> pages, string preferredPrinter)
        {
            if (pages == null || pages.Count == 0) return null;
            PrintDialog dialog = new PrintDialog();
            if (!string.IsNullOrWhiteSpace(preferredPrinter))
            {
                try { dialog.PrintQueue = new LocalPrintServer().GetPrintQueue(preferredPrinter); } catch { }
            }
            if (dialog.ShowDialog() != true) return null;
            FixedDocument document = new FixedDocument();
            document.DocumentPaginator.PageSize = new Size(793.7, 1122.5);
            for (int i = 0; i < pages.Count; i++)
            {
                BitmapSource rendered = Imaging.RenderPage(pages[i]);
                double w = Math.Max(1, rendered.PixelWidth * 96.0 / Math.Max(1, rendered.DpiX));
                double h = Math.Max(1, rendered.PixelHeight * 96.0 / Math.Max(1, rendered.DpiY));
                FixedPage page = new FixedPage();
                page.Width = w; page.Height = h;
                Image image = new Image();
                image.Source = rendered; image.Stretch = Stretch.Fill; image.Width = w; image.Height = h;
                page.Children.Add(image);
                page.Measure(new Size(w, h)); page.Arrange(new Rect(0, 0, w, h)); page.UpdateLayout();
                PageContent content = new PageContent();
                content.Width = w; content.Height = h;
                ((IAddChild)content).AddChild(page);
                document.Pages.Add(content);
            }
            dialog.PrintDocument(document.DocumentPaginator, "AI Soft Scan — " + AppInfo.ProductName + " " + AppInfo.Version);
            try { return dialog.PrintQueue != null && !string.IsNullOrWhiteSpace(dialog.PrintQueue.Name) ? dialog.PrintQueue.Name : preferredPrinter; } catch { return preferredPrinter; }
        }
    }
}
