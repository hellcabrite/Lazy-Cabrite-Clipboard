using System;
using System.Runtime.InteropServices;

namespace JqbClipboard
{
    /// <summary>判断当前进程是否运行在受限（低完整性）环境，例如被沙箱或低权限外壳启动。</summary>
    internal static class SecurityHelper
    {
        private const uint TokenQuery = 0x0008;
        private const int TokenIntegrityLevel = 25;
        private const int MediumIntegrityRid = 0x2000;
        private const int HighIntegrityRid = 0x3000;
        private const int SystemIntegrityRid = 0x4000;

        [StructLayout(LayoutKind.Sequential)]
        private struct SidAndAttributes
        {
            public IntPtr Sid;
            public uint Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TokenMandatoryLabel
        {
            public SidAndAttributes Label;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr tokenHandle, int informationClass, IntPtr information, int informationLength, out int returnLength);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        /// <summary>低于 Medium 完整性时返回 true；查询失败时按不受限处理，避免误报。</summary>
        public static bool IsRestricted()
        {
            int rid;
            if (!TryGetIntegrityRid(out rid))
            {
                return false;
            }
            return rid < MediumIntegrityRid;
        }

        /// <summary>进程是否以管理员（高完整性）身份运行。查询失败时按否处理。</summary>
        public static bool IsElevated()
        {
            int rid;
            if (!TryGetIntegrityRid(out rid))
            {
                return false;
            }
            return rid >= HighIntegrityRid;
        }

        /// <summary>当前进程的完整性 RID；查询失败时返回 -1。</summary>
        public static int CurrentRid()
        {
            int rid;
            return TryGetIntegrityRid(out rid) ? rid : -1;
        }

        /// <summary>返回完整性级别的可读名称，用于日志与冒烟测试：Low / Medium / High / System / Unknown。</summary>
        public static string IntegrityLevelName()
        {
            int rid;
            if (!TryGetIntegrityRid(out rid))
            {
                return "Unknown";
            }
            if (rid < MediumIntegrityRid)
            {
                return "Low";
            }
            if (rid < HighIntegrityRid)
            {
                return "Medium";
            }
            if (rid < SystemIntegrityRid)
            {
                return "High";
            }
            return "System";
        }

        /// <summary>读取当前进程令牌的完整性级别 RID（Medium = 0x2000，High = 0x3000）。</summary>
        private static bool TryGetIntegrityRid(out int rid)
        {
            rid = 0;
            IntPtr token = IntPtr.Zero;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TokenQuery, out token))
                {
                    return false;
                }

                int size;
                GetTokenInformation(token, TokenIntegrityLevel, IntPtr.Zero, 0, out size);
                if (size <= 0)
                {
                    return false;
                }

                buffer = Marshal.AllocHGlobal(size);
                int returned;
                if (!GetTokenInformation(token, TokenIntegrityLevel, buffer, size, out returned))
                {
                    return false;
                }

                TokenMandatoryLabel label = (TokenMandatoryLabel)Marshal.PtrToStructure(buffer, typeof(TokenMandatoryLabel));
                if (label.Label.Sid == IntPtr.Zero)
                {
                    return false;
                }

                byte subAuthorityCount = Marshal.ReadByte(label.Label.Sid, 1);
                if (subAuthorityCount == 0)
                {
                    return false;
                }

                int lastSubAuthorityOffset = 8 + (subAuthorityCount - 1) * 4;
                rid = Marshal.ReadInt32(label.Label.Sid, lastSubAuthorityOffset);
                return true;
            }
            catch (Exception)
            {
                return false;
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
            }
        }
    }
}
