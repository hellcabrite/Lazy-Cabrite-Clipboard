using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace JqbClipboard
{
    /// <summary>
    /// 以管理员身份重新启动自己。
    /// 粘贴要靠向目标窗口注入 Ctrl+V，而 Windows 只允许向同级或更低级别的窗口注入；
    /// 本机常见程序（Chrome、微信等）都以管理员身份运行，所以本程序也必须是管理员权限。
    /// </summary>
    internal static class SelfElevator
    {
        /// <summary>提权重启成功返回 true（调用方应退出当前实例）。用户取消 UAC 时返回 false。</summary>
        public static bool TryRestartElevated()
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(Application.ExecutablePath);
                info.UseShellExecute = true;
                info.Verb = "runas";
                info.Arguments = Program.ElevatedArgument;
                Process.Start(info);
                return true;
            }
            catch (Exception)
            {
                // 用户拒绝了 UAC，或者系统策略不允许提权：继续以当前权限运行。
                return false;
            }
        }
    }
}
