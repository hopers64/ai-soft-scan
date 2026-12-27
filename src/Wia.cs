using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media.Imaging;

namespace AISoftScan
{
    public sealed class WiaException : Exception
    {
        public readonly string Stage;

        public WiaException(string stage, string message, Exception inner)
            : base(message, inner)
        {
            Stage = stage ?? string.Empty;
        }
    }

    public static class StaRunner
    {
        public static T Run<T>(Func<T> action)
        {
            T result = default(T);
            ExceptionDispatchInfo error = null;
            Thread thread = new Thread(delegate()
            {
                try
                {
                    result = action();
                }
                catch (Exception ex)
                {
                    error = ExceptionDispatchInfo.Capture(ex);
                }
            });
            thread.IsBackground = true;
            thread.Name = "AISoftScan STA worker";
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) error.Throw();
            return result;
        }

        public static void Run(Action action)
        {
            Run<bool>(delegate() { action(); return true; });
        }
    }

    /// <summary>
    /// Работа со сканером через системный WIA 2.0 (COM, только USB-подключение для MA2001w).
    /// Каждый вызов выполняется в отдельном STA-потоке, чтобы не блокировать интерфейс.
    /// </summary>
    public static class WiaService
    {
        private const string BmpFormatId = "{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}";

        public static List<ScannerInfo> ListDevices()
        {
            try
            {
                return StaRunner.Run<List<ScannerInfo>>(ListDevicesCore);
            }
            catch (WiaException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new WiaException("Поиск сканера", FriendlyComMessage(ex), ex);
            }
        }

        public static BitmapSource Capture(ScanRequest request, Action<string> stage, CancellationToken token)
        {
            if (request == null) throw new ArgumentNullException("request");
            try
            {
                return StaRunner.Run<BitmapSource>(delegate() { return CaptureCore(request, stage, token); });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (WiaException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new WiaException("Сканирование", FriendlyComMessage(ex), ex);
            }
        }

        private static object CreateManager()
        {
            Exception last = null;
            string[] progIds = new string[] { "WIA.DeviceManager", "WIA.DeviceManager.1" };
            foreach (string progId in progIds)
            {
                try
                {
                    Type type = Type.GetTypeFromProgID(progId);
                    if (type == null) continue;
                    return Activator.CreateInstance(type);
                }
                catch (Exception ex)
                {
                    last = ex;
                }
            }
            if (last != null) throw last;
            throw new WiaException("Поиск сканера", "Компонент WIA не зарегистрирован в системе.", null);
        }

        private static List<ScannerInfo> ListDevicesCore()
        {
            List<ScannerInfo> result = new List<ScannerInfo>();
            dynamic manager = CreateManager();
            dynamic infos = null;
            try
            {
                infos = manager.DeviceInfos;
                int count = Convert.ToInt32(infos.Count);
                for (int i = 1; i <= count; i++)
                {
                    dynamic info = null;
                    try
                    {
                        info = infos[i];
                        int type = 1;
                        try { type = Convert.ToInt32(info.Type); } catch { }
                        if (type != 1) continue;
                        dynamic props = info.Properties;
                        string name = GetPropString(props, "Name");
                        string id = string.Empty;
                        try { id = Convert.ToString(info.DeviceID); } catch { }
                        if (string.IsNullOrWhiteSpace(id)) id = GetPropString(props, "UniqueDeviceID");
                        if (string.IsNullOrWhiteSpace(id)) id = GetPropString(props, "DeviceID");
                        if (string.IsNullOrWhiteSpace(id)) id = name + "#" + i.ToString();
                        ScannerInfo rec = new ScannerInfo();
                        rec.Id = id;
                        rec.Name = name;
                        rec.Manufacturer = GetPropString(props, "Manufacturer");
                        rec.Description = GetPropString(props, "Description");
                        rec.Port = GetPropString(props, "Port");
                        rec.Server = GetPropString(props, "Server");
                        result.Add(rec);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("WIA: не удалось прочитать описание устройства " + i, ex);
                    }
                    finally
                    {
                        Release(info);
                    }
                }
            }
            finally
            {
                Release(infos);
                Release(manager);
            }
            return result;
        }

        private static BitmapSource CaptureCore(ScanRequest request, Action<string> stage, CancellationToken token)
        {
            Action<string> report = stage ?? delegate(string s) { };
            string tempPath = null;
            dynamic manager = null;
            dynamic infos = null;
            dynamic chosenInfo = null;
            dynamic device = null;
            dynamic items = null;
            dynamic item = null;
            dynamic image = null;
            try
            {
                token.ThrowIfCancellationRequested();
                report("Подключение к сканеру");
                manager = CreateManager();
                infos = manager.DeviceInfos;
                int count = Convert.ToInt32(infos.Count);
                string wantedId = request.DeviceId ?? string.Empty;
                for (int i = 1; i <= count; i++)
                {
                    dynamic info = null;
                    try
                    {
                        info = infos[i];
                        int type = 1;
                        try { type = Convert.ToInt32(info.Type); } catch { }
                        if (type != 1) { Release(info); continue; }
                        dynamic props = info.Properties;
                        string id = string.Empty;
                        try { id = Convert.ToString(info.DeviceID); } catch { }
                        if (string.IsNullOrWhiteSpace(id)) id = GetPropString(props, "UniqueDeviceID");
                        string name = GetPropString(props, "Name");
                        bool wanted = !string.IsNullOrEmpty(wantedId) && string.Equals(id, wantedId, StringComparison.OrdinalIgnoreCase);
                        if (!wanted && string.IsNullOrEmpty(wantedId) && !string.IsNullOrEmpty(request.DeviceName) &&
                            string.Equals(name, request.DeviceName, StringComparison.OrdinalIgnoreCase)) wanted = true;
                        if (wanted)
                        {
                            chosenInfo = info;
                            break;
                        }
                    }
                    catch { }
                    Release(info);
                }
                if (chosenInfo == null)
                {
                    throw new WiaException("Подключение к сканеру", "Сканер не найден. Убедитесь, что МФУ включено и подключено по USB, затем обновите проверку оборудования.", null);
                }
                token.ThrowIfCancellationRequested();
                device = chosenInfo.Connect();
                items = device.Items;
                int itemCount = Convert.ToInt32(items.Count);
                if (itemCount < 1) throw new WiaException("Настройка параметров", "У сканера нет доступного источника изображения (планшет не обнаружен).", null);
                item = items[1];

                report("Настройка параметров");
                // Разные WIA-драйверы (HP, Canon, Pantum, Kyocera, Xerox) поддерживают разные наборы параметров.
                // Режим цвета: при отказе пробуем цветной, затем оттенки серого; тонкая цветокоррекция выполняется после захвата.
                if (!TrySetProp(item, "6146", request.WiaIntent)) { if (!TrySetProp(item, "6146", 1)) TrySetProp(item, "6146", 2); }
                int chosenDpi = 0;
                int[] dpiCandidates = new int[] { request.Dpi, 300, 200, 150, 100 };
                foreach (int dpi in dpiCandidates)
                {
                    if (TrySetProp(item, "6147", dpi) && TrySetProp(item, "6148", dpi)) { chosenDpi = dpi; break; }
                }
                if (chosenDpi == 0) throw new WiaException("Настройка параметров", "Драйвер сканера не принял ни одно из разрешений: " + request.Dpi + ", 300, 200, 150 или 100 dpi. Обновите WIA-драйвер производителя.", null);
                if (chosenDpi != request.Dpi) Log.Write("WIA: драйвер не принял " + request.Dpi + " dpi, используется " + chosenDpi + " dpi");
                // Область кропа необязательна: если драйвер её не поддерживает, сканируем весь лист.
                TrySetProp(item, "6149", request.Area.X);
                TrySetProp(item, "6150", request.Area.Y);
                TrySetProp(item, "6151", request.Area.Width);
                TrySetProp(item, "6152", request.Area.Height);
                token.ThrowIfCancellationRequested();

                AppPaths.EnsureDirectory(AppPaths.TempDirectory);
                tempPath = Path.Combine(AppPaths.TempDirectory, "capture_" + Guid.NewGuid().ToString("N") + ".bmp");
                report(request.PreviewOnly ? "Быстрый предпросмотр" : "Сканирование");
                image = item.Transfer(BmpFormatId);
                token.ThrowIfCancellationRequested();
                image.SaveFile(tempPath);
                token.ThrowIfCancellationRequested();
                report("Обработка изображения");
                BitmapSource raw = Imaging.LoadImageFile(tempPath);
                return Imaging.ApplyColorMode(raw, request.Mode);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (WiaException)
            {
                throw;
            }
            catch (COMException ex)
            {
                throw new WiaException("Сканирование", FriendlyComMessage(ex), ex);
            }
            finally
            {
                Release(image);
                Release(item);
                Release(items);
                Release(device);
                Release(chosenInfo);
                Release(infos);
                Release(manager);
                if (tempPath != null)
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                }
            }
        }

        private static void SetProp(dynamic item, string id, int value, string title)
        {
            try
            {
                dynamic props = item.Properties;
                dynamic p = null;
                try { p = props[id]; }
                catch { p = props.Item(id); }
                p.Value = value;
            }
            catch (Exception ex)
            {
                throw new WiaException("Настройка параметров", "Драйвер сканера не принял параметр «" + title + "» (" + id + "). " + FriendlyComMessage(ex), ex);
            }
        }

        private static bool TrySetProp(dynamic item, string id, int value)
        {
            try
            {
                dynamic props = item.Properties;
                dynamic p = null;
                try { p = props[id]; }
                catch { p = props.Item(id); }
                p.Value = value;
                return true;
            }
            catch { return false; }
        }

        private static string GetPropString(dynamic props, string name)
        {
            try
            {
                dynamic p = null;
                try { p = props[name]; }
                catch { p = props.Item(name); }
                object v = p.Value;
                return v == null ? string.Empty : Convert.ToString(v);
            }
            catch { return string.Empty; }
        }

        private static void Release(object comObject)
        {
            if (comObject == null) return;
            try
            {
                if (Marshal.IsComObject(comObject)) Marshal.FinalReleaseComObject(comObject);
            }
            catch { }
        }

        public static string FriendlyComMessage(Exception ex)
        {
            if (ex == null) return "Неизвестная ошибка.";
            COMException com = ex as COMException;
            int code = com != null ? com.ErrorCode : ex.HResult;
            if (code == unchecked((int)0x80070005)) return "Windows не разрешила доступ к сканеру (WIA: доступ запрещён). Проверьте службу WIA и права пользователя.";
            if (code == unchecked((int)0x80210015) || code == unchecked((int)0x80210006)) return "Сканер не найден или занят другой программой. Закройте другие приложения сканирования и повторите попытку.";
            if (code == unchecked((int)0x80210005) || code == unchecked((int)0x80210009)) return "Сканер занят или устройство было отключено. Проверьте USB-кабель и повторите попытку.";
            if (code == unchecked((int)0x8021000A) || code == unchecked((int)0x8021000C)) return "Сканер вернул ошибку оборудования. Проверьте питание и индикаторы МФУ, затем повторите попытку.";
            string msg = ex.Message;
            if (string.IsNullOrWhiteSpace(msg)) msg = "Неизвестная ошибка WIA.";
            return "Ошибка WIA 0x" + code.ToString("X8") + ": " + msg;
        }
    }
}
