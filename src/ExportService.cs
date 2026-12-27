using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace AISoftScan
{
    public static class ExportService
    {
        public static string[] GetOutputPaths(ExportPlan plan, int pageCount)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            if (pageCount <= 0) throw new InvalidOperationException("В документе нет страниц.");
            List<string> paths = new List<string>();
            string folder = plan.Folder;
            string baseName = (plan.BaseName ?? string.Empty).Trim();
            if (plan.Format == ExportFormat.Pdf || plan.Format == ExportFormat.Tiff)
            {
                paths.Add(Path.Combine(folder, baseName + ".pdf"));
                return paths.ToArray();
            }
            string ext = plan.Extension;
            int indicesCount;
            if (plan.Scope == ExportScope.CurrentPage || pageCount == 1)
            {
                paths.Add(Path.Combine(folder, baseName + ext));
                return paths.ToArray();
            }
            indicesCount = pageCount;
            int digits = Math.Max(2, indicesCount.ToString().Length);
            for (int i = 1; i <= indicesCount; i++)
            {
                string suffix = i.ToString().PadLeft(digits, '0');
                paths.Add(Path.Combine(folder, baseName + "_" + suffix + ext));
            }
            return paths.ToArray();
        }

        public static List<PageItem> SelectPages(ExportPlan plan, IList<PageItem> pages, int selectedIndex)
        {
            if (pages == null || pages.Count == 0) throw new InvalidOperationException("В документе нет страниц.");
            List<PageItem> selected = new List<PageItem>();
            if (plan.Scope == ExportScope.CurrentPage)
            {
                if (selectedIndex < 0 || selectedIndex >= pages.Count) throw new InvalidOperationException("Не выбрана страница для сохранения.");
                selected.Add(pages[selectedIndex]);
            }
            else
            {
                for (int i = 0; i < pages.Count; i++) selected.Add(pages[i]);
            }
            return selected;
        }

        public static bool PlanCoversWholeDocument(ExportPlan plan, IList<PageItem> pages)
        {
            if (plan == null || pages == null) return false;
            if (plan.Scope == ExportScope.AllPages) return true;
            return pages.Count == 1;
        }

        public static string ValidateBaseName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Введите имя файла.";
            string trimmed = name.Trim();
            char[] invalid = Path.GetInvalidFileNameChars();
            foreach (char c in trimmed)
            {
                if (Array.IndexOf(invalid, c) >= 0) return "Имя содержит недопустимый символ: " + c;
            }
            if (trimmed == "." || trimmed == "..") return "Недопустимое имя файла.";
            if (trimmed.EndsWith(".", StringComparison.Ordinal) || trimmed.EndsWith(" ", StringComparison.Ordinal))
                return "Имя файла не должно заканчиваться точкой или пробелом.";
            return null;
        }

        public static ExportResult Export(ExportPlan plan, IList<PageItem> pages, int selectedIndex,
            Action<int, int, string> progress, CancellationToken token)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            string nameError = ValidateBaseName(plan.BaseName);
            if (nameError != null) throw new InvalidOperationException(nameError);
            if (string.IsNullOrWhiteSpace(plan.Folder)) throw new InvalidOperationException("Не указана папка для сохранения.");
            List<PageItem> selectedPages = SelectPages(plan, pages, selectedIndex);
            string folder = plan.Folder.Trim();
            AppPaths.EnsureDirectory(folder);
            string baseName = plan.BaseName.Trim();
            string[] finalPaths = GetOutputPaths(plan, pages.Count);
            int expectedFiles = finalPaths.Length;
            if (plan.Format == ExportFormat.Pdf || plan.Format == ExportFormat.Tiff)
            {
                // Для PDF-фрагмента и полного документа создаётся один файл.
                expectedFiles = 1;
            }
            else if (plan.Scope == ExportScope.CurrentPage)
            {
                expectedFiles = 1;
            }
            if (plan.Format != ExportFormat.Pdf && plan.Format != ExportFormat.Tiff && expectedFiles != selectedPages.Count)
                throw new InvalidOperationException("Внутренняя ошибка: количество файлов не совпадает с количеством страниц.");

            List<string> tempFiles = new List<string>();
            string tokenPart = Guid.NewGuid().ToString("N").Substring(0, 8);
            ExportResult result = new ExportResult();
            result.Format = plan.Format;
            result.PageCount = selectedPages.Count;
            try
            {
                token.ThrowIfCancellationRequested();
                if (plan.Format == ExportFormat.Pdf)
                {
                    string temp = Path.Combine(folder, "." + baseName + "." + tokenPart + ".part");
                    tempFiles.Add(temp);
                    PdfWriter.Write(temp, selectedPages, progress, token);
                }
                else if (plan.Format == ExportFormat.Tiff)
                {
                    string temp = Path.Combine(folder, "." + baseName + "." + tokenPart + ".part");
                    tempFiles.Add(temp);
                    System.Windows.Media.Imaging.TiffBitmapEncoder encoder = new System.Windows.Media.Imaging.TiffBitmapEncoder();
                    encoder.Compression = System.Windows.Media.Imaging.TiffCompressOption.Lzw;
                    for (int i = 0; i < selectedPages.Count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        if (progress != null) progress(i, selectedPages.Count, string.Format("Страница {0} из {1} · кодирование TIFF", i + 1, selectedPages.Count));
                        System.Windows.Media.Imaging.BitmapSource rendered = Imaging.RenderPage(selectedPages[i]);
                        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rendered));
                    }
                    using (FileStream fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        encoder.Save(fs); fs.Flush(true);
                    }
                }
                else
                {
                    for (int i = 0; i < selectedPages.Count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        if (progress != null) progress(i, selectedPages.Count, string.Format("Страница {0} из {1} · кодирование {2}", i + 1, selectedPages.Count, plan.FormatTitle));
                        string temp = Path.Combine(folder, "." + baseName + "_" + i.ToString() + "_" + tokenPart + ".part");
                        tempFiles.Add(temp);
                        PageItem page = selectedPages[i];
                        System.Windows.Media.Imaging.BitmapSource rendered = Imaging.RenderPage(page);
                        using (FileStream fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            if (plan.Format == ExportFormat.Jpg)
                                Imaging.EncodeJpeg(rendered, fs, 92);
                            else
                                Imaging.EncodePng(rendered, fs);
                            fs.Flush(true);
                        }
                        if (progress != null) progress(i + 1, selectedPages.Count, string.Format("Страница {0} из {1} · готово", i + 1, selectedPages.Count));
                        token.ThrowIfCancellationRequested();
                    }
                }

                token.ThrowIfCancellationRequested();
                if (progress != null) progress(selectedPages.Count, selectedPages.Count, "Запись файлов");
                for (int i = 0; i < tempFiles.Count; i++)
                {
                    string dest = plan.Format == ExportFormat.Pdf || plan.Format == ExportFormat.Tiff
                        ? Path.Combine(folder, baseName + plan.Extension)
                        : finalPaths[i];
                    File.Copy(tempFiles[i], dest, true);
                    result.Files.Add(dest);
                }
                if (progress != null) progress(selectedPages.Count, selectedPages.Count, "Сохранено");
                return result;
            }
            finally
            {
                foreach (string temp in tempFiles)
                {
                    try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                }
            }
        }
    }
}
