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
                int rid = Marshal.ReadInt32(label.Label.Sid, lastSubAuthorityOffset);
                return rid < MediumIntegrityRid;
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
