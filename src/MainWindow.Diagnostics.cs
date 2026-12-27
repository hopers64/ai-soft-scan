using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace AISoftScan
{
    public sealed partial class MainWindow
    {
        private DiagnosticsPanel _diagnosticsPanel;
        private bool _diagnosticsRunning;
        private bool _repairRunning;

        private void BuildDiagnosticsView()
        {
            _diagnosticsPanel = new DiagnosticsPanel();
            _diagnosticsPanel.Visibility = Visibility.Collapsed;
            Grid host = _scannerView.Parent as Grid;
            if (host != null)
            {
                Grid.SetRow(_diagnosticsPanel, 0);
                host.Children.Add(_diagnosticsPanel);
            }
            _diagnosticsPanel.RefreshRequested += async delegate { await RunDiagnosticsAsync(); };
            _diagnosticsPanel.FixRequested += delegate { FixScannerDriver(); };
            _diagnosticsPanel.CopyRequested += delegate { CopyDiagnosticReport(); };
            _diagnosticsPanel.SaveReportRequested += delegate { SaveDiagnosticReport(); };
        }

        private void EnsureDiagnosticsStarted()
        {
            if (_diagnosticsRunning) return;
            if (_diagnosticsPanel.Report != null) return;
            Dispatcher.BeginInvoke(new Action(async delegate { await RunDiagnosticsAsync(); }));
        }

        private async Task RunDiagnosticsAsync()
        {
            if (_diagnosticsRunning) return;
            _diagnosticsRunning = true;
            _diagnosticsPanel.SetBusy();
            SetStatus(StatusKind.Busy, "Проверка оборудования…");
            try
            {
                DiagnosticReport report = await Task.Run<DiagnosticReport>(delegate { return DiagnosticsService.Collect(); });
                _diagnosticsPanel.Render(report);
                _devices.Clear();
                _devices.AddRange(report.WiaDevices);
                _wiaProbeError = report.WiaError;
                ApplyDeviceSelection();
                UpdateDeviceUi();
                DiagnosticCheck sc = report.GetCheck("scanner");
                if (sc != null)
                {
                    if (sc.State == CheckState.Ready) SetStatus(StatusKind.Ready, "Сканер готов", sc.Detail);
                    else if (sc.State == CheckState.Error) SetStatus(StatusKind.Error, report.CanFixDriver ? "Драйвер сканера не загружен" : "Ошибка сканера", sc.Detail);
                    else SetStatus(StatusKind.Warning, "Сканер не найден", sc.Detail);
                }
                UpdateToolbarState();
            }
            catch (Exception ex)
            {
                Log.Error("Проверка оборудования", ex);
                ShowToast("Не удалось завершить проверку оборудования: " + ex.Message, ToastKind.Error);
                SetStatus(StatusKind.Error, "Ошибка проверки", ex.Message);
            }
            finally
            {
                _diagnosticsRunning = false;
            }
        }

        private void CopyDiagnosticReport()
        {
            DiagnosticReport report = _diagnosticsPanel.Report;
            if (report == null) return;
            try
            {
                Clipboard.SetText(DiagnosticsService.BuildTextReport(report));
                ShowToast("Отчёт о проверке скопирован в буфер обмена.", ToastKind.Success);
            }
            catch (Exception ex)
            {
                Log.Error("Копирование отчёта", ex);
                ShowToast("Не удалось скопировать отчёт в буфер обмена.", ToastKind.Error);
            }
        }

        private void SaveDiagnosticReport()
        {
            DiagnosticReport report = _diagnosticsPanel.Report;
            if (report == null) return;
            try
            {
                Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
                dlg.Title = "Сохранить отчёт о проверке оборудования";
                dlg.Filter = "Текстовый отчёт (*.txt)|*.txt";
                dlg.FileName = "AI-Soft-Scan-диагностика-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm") + ".txt";
                if (dlg.ShowDialog(this) != true) return;
                File.WriteAllText(dlg.FileName, DiagnosticsService.BuildTextReport(report), new UTF8Encoding(false));
                ShowToast("Отчёт сохранён: " + System.IO.Path.GetFileName(dlg.FileName), ToastKind.Success, "Показать в проводнике", delegate { Ui.ShowInExplorer(dlg.FileName); });
            }
            catch (Exception ex) { Log.Error("Сохранение отчёта", ex); ShowToast("Не удалось сохранить отчёт: " + ex.Message, ToastKind.Error); }
        }

        private async void FixScannerDriver()
        {
            if (_repairRunning || _diagnosticsRunning) return;
            DiagnosticReport report = _diagnosticsPanel.Report;
            if (report == null || !report.CanFixDriver) return;
            _repairRunning = true;
            try
            {
                string scriptPath = Path.Combine(AppPaths.RepairDirectory, "fix-kyocera-ma2001w-scanner.ps1");
                AppPaths.EnsureDirectory(AppPaths.RepairDirectory);
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("AISoftScan.Resources.FixScanner.ps1"))
                {
                    if (stream == null) throw new InvalidOperationException("Встроенный модуль исправления не найден.");
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        File.WriteAllText(scriptPath, reader.ReadToEnd(), new UTF8Encoding(false));
                    }
                }
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\" -NoPause";
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Normal;
                Process proc;
                try
                {
                    proc = Process.Start(psi);
                }
                catch (System.ComponentModel.Win32Exception wex)
                {
                    if (wex.NativeErrorCode == 1223)
                    {
                        ShowToast("Исправление отменено: нужны права администратора.", ToastKind.Info);
                    }
                    else
                    {
                        Log.Error("Запуск исправления драйвера", wex);
                        ShowToast("Не удалось запустить исправление: " + wex.Message, ToastKind.Error);
                    }
                    return;
                }
                if (proc == null) throw new InvalidOperationException("Не удалось запустить процесс исправления.");
                _diagnosticsPanel.SetBusy();
                SetStatus(StatusKind.Busy, "Исправление драйвера…");
                int exitCode = await Task.Run<int>(delegate
                {
                    proc.WaitForExit();
                    int code = -1;
                    try { code = proc.ExitCode; } catch { }
                    return code;
                });
                try { proc.Dispose(); } catch { }
                if (exitCode == 0) ShowToast("Драйвер восстановлен. Повторно проверяем оборудование…", ToastKind.Success);
                else ShowToast("Исправление не завершено (код " + exitCode + "). Проверьте сообщение в окне PowerShell.", ToastKind.Error);
            }
            catch (Exception ex)
            {
                Log.Error("Исправление драйвера сканера", ex);
                ShowToast("Не удалось выполнить исправление: " + ex.Message, ToastKind.Error);
            }
            finally
            {
                _repairRunning = false;
            }
            await RunDiagnosticsAsync();
        }
    }
}
