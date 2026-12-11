using System;

namespace JqbClipboard.Core
{
    /// <summary>
    /// 粘贴后还原剪贴板的判定规则：
    /// 只有当前剪贴板仍然是刚才粘贴出去的内容时才还原，
    /// 避免把用户在这期间新复制的内容覆盖掉。
    /// </summary>
    public static class PasteRestorePolicy
    {
        public static bool ShouldRestore(string currentClipboardText, string pastedText)
        {
            if (string.IsNullOrEmpty(pastedText))
            {
                return false;
            }
            if (currentClipboardText == null)
            {
                return false;
            }
            return string.Equals(currentClipboardText, pastedText, StringComparison.Ordinal);
        }
    }
}
