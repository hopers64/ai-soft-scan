using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace AISoftScan.Setup
{
    /// <summary>
    /// Временный совместимый запускатель для обновления со старых версий: старый updater запускает AI Soft Scan.exe.
    /// Он переименовывает себя (освобождая старый путь с кэшем иконок), запускает новый KASOFT AI Soft Scan.exe
    /// в job-объекте с kill-on-close, ждёт его завершения и удаляет свою временную копию.
    /// </summary>
    public static class LegacyLauncher
    {
        [StructLayout(LayoutKind.Sequential)] private struct BasicLimit { public long PerProcessUserTimeLimit; public long PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize; public UIntPtr MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass; public uint SchedulingClass; }
        [StructLayout(LayoutKind.Sequential)] private struct IoCounters { public ulong ReadOperationCount; public ulong WriteOperationCount; public ulong OtherOperationCount; public ulong ReadTransferCount; public ulong WriteTransferCount; public ulong OtherTransferCount; }
        [StructLayout(LayoutKind.Sequential)] private struct ExtendedLimit { public BasicLimit BasicLimitInformation; public IoCounters IoInfo; public UIntPtr ProcessMemoryLimit; public UIntPtr JobMemoryLimit; public UIntPtr PeakProcessMemoryUsed; public UIntPtr PeakJobMemoryUsed; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref ExtendedLimit info, uint length);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);

        [STAThread]
        public static int Main(string[] args)
        {
            string self = Assembly.GetExecutingAssembly().Location;
            string dir = Path.GetDirectoryName(self);
            IntPtr job = IntPtr.Zero;
            try
            {
                string target = Path.Combine(dir, "KASOFT AI Soft Scan.exe");
                if (!File.Exists(target)) return 2;
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < args.Length; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append('"').Append((args[i] ?? string.Empty).Replace("\"", "\\\"")).Append('"');
                }
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = target; psi.Arguments = sb.ToString(); psi.WorkingDirectory = dir; psi.UseShellExecute = false;
                job = CreateJobObject(IntPtr.Zero, null);
                if (job != IntPtr.Zero)
                {
                    ExtendedLimit info = new ExtendedLimit();
                    info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                    SetInformationJobObject(job, 9, ref info, (uint)Marshal.SizeOf(typeof(ExtendedLimit)));
                }
                Process child = Process.Start(psi);
                if (child == null) return 3;
                if (job != IntPtr.Zero) AssignProcessToJobObject(job, child.Handle);
                // Освобождаем старый путь AI Soft Scan.exe от кэша оболочки. Переименование работающего EXE разрешено Windows.
                string moved = self + ".running";
                try { File.Move(self, moved); } catch { moved = self; }
                child.WaitForExit();
                try { if (!string.Equals(moved, self, StringComparison.OrdinalIgnoreCase) && File.Exists(moved)) File.Delete(moved); } catch { }
                return child.ExitCode;
            }
            catch { return 1; }
            finally { if (job != IntPtr.Zero) CloseHandle(job); }
        }
    }
}
