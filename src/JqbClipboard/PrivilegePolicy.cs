using System;

namespace JqbClipboard.Core
{
    /// <summary>
    /// 基于完整性级别的按键注入策略。
    /// Windows 的 UIPI 只允许向「同级或更低级别」的窗口注入输入，
    /// 向更高级别的窗口发送按键会被静默丢弃。
    /// </summary>
    public static class PrivilegePolicy
    {
        /// <summary>目标 RID 取不到（-1）时按可注入处理，交给系统裁决，避免误报。</summary>
        public static bool CanInject(int ownRid, int targetRid)
        {
            if (targetRid <= 0 || ownRid <= 0)
            {
                return true;
            }
            return targetRid <= ownRid;
        }

        /// <summary>把完整性 RID 转成可读名称，用于日志与提示。</summary>
        public static string DescribeRid(int rid)
        {
            if (rid <= 0)
            {
                return "Unknown";
            }
            if (rid < 0x2000)
            {
                return "Low";
            }
            if (rid < 0x3000)
            {
                return "Medium";
            }
            if (rid < 0x4000)
            {
                return "High";
            }
            return "System";
        }
    }
}
