using System;

namespace JqbClipboard.Core
{
    /// <summary>
    /// 「贴最新 N 条」的全局热键表：一共 9 个槽位，默认 Shift+Alt+1 … Shift+Alt+9。
    /// 只负责默认值与规范化，不涉及注册（注册在 MessageWindow 里做）。
    /// </summary>
    public static class QuickPasteHotkeys
    {
        public const int Count = 9;

        public static string Default(int slot)
        {
            if (slot < 1 || slot > Count)
            {
                throw new ArgumentOutOfRangeException("slot");
            }
            return "Shift+Alt+" + slot;
        }

        public static string[] CreateDefaults()
        {
            string[] result = new string[Count];
            for (int i = 0; i < Count; i++)
            {
                result[i] = Default(i + 1);
            }
            return result;
        }

        /// <summary>
        /// 把外部读到的数组补齐到 9 项：缺的、为空的、格式不对的都换回默认值。
        /// 返回的数组一定可以直接拿去注册。
        /// </summary>
        public static string[] Normalize(string[] input)
        {
            string[] result = new string[Count];
            for (int i = 0; i < Count; i++)
            {
                string text = input != null && i < input.Length ? (input[i] ?? string.Empty).Trim() : string.Empty;
                HotkeyConfig parsed;
                result[i] = text.Length > 0 && HotkeyConfig.TryParse(text, out parsed) ? parsed.Text : Default(i + 1);
            }
            return result;
        }
    }
}
