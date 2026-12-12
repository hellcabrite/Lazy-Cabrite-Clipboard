using System;
using System.Runtime.InteropServices;

namespace JqbClipboard
{
    /// <summary>读取窗口所属进程的完整性级别，用来判断能否向它注入按键。</summary>
    internal static class TargetIntegrity
    {
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint TokenQuery = 0x0008;
        private const int TokenIntegrityLevel = 25;

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr token, int infoClass, IntPtr buffer, int length, out int returned);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        /// <summary>返回窗口所属进程的完整性 RID；取不到时返回 -1。</summary>
        public static int WindowRid(IntPtr window)
        {
            if (window == IntPtr.Zero)
            {
                return -1;
            }
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            if (pid == 0)
            {
                return -1;
            }
            return ProcessRid(pid);
        }

        /// <summary>返回指定进程的完整性 RID；取不到时返回 -1。</summary>
        public static int ProcessRid(uint pid)
        {
            IntPtr process = IntPtr.Zero;
            IntPtr token = IntPtr.Zero;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                process = OpenProcess(ProcessQueryLimitedInformation, false, pid);
                if (process == IntPtr.Zero)
                {
                    return -1;
                }
                if (!OpenProcessToken(process, TokenQuery, out token))
                {
                    return -1;
                }

                int size;
                GetTokenInformation(token, TokenIntegrityLevel, IntPtr.Zero, 0, out size);
                if (size <= 0)
                {
                    return -1;
                }

                buffer = Marshal.AllocHGlobal(size);
                int returned;
                if (!GetTokenInformation(token, TokenIntegrityLevel, buffer, size, out returned))
                {
                    return -1;
                }

                IntPtr sid = Marshal.ReadIntPtr(buffer, 0);
                if (sid == IntPtr.Zero)
                {
                    return -1;
                }
                byte count = Marshal.ReadByte(sid, 1);
                if (count == 0)
                {
                    return -1;
                }
                return Marshal.ReadInt32(sid, 8 + (count - 1) * 4);
            }
            catch (Exception)
            {
                return -1;
            }
            finally
            {
                if (buffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(buffer);
                }
                if (token != IntPtr.Zero)
                {
                    CloseHandle(token);
                }
                if (process != IntPtr.Zero)
                {
                    CloseHandle(process);
                }
            }
        }
    }
}
