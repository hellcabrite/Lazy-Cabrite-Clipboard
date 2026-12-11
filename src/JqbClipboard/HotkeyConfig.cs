using System;
using System.Globalization;

namespace JqbClipboard.Core
{
    /// <summary>
    /// 全局热键的解析与描述。支持形如 "Ctrl+`"、"Ctrl+Shift+V"、"Alt+F4" 的写法。
    /// </summary>
    public class HotkeyConfig
    {
        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModShift = 0x0004;
        public const uint ModWin = 0x0008;
        public const uint ModNoRepeat = 0x4000;

        public uint Modifiers { get; private set; }
        public uint VirtualKey { get; private set; }
        public string Text { get; private set; }

        public static HotkeyConfig Default
        {
            get { return ParseOrThrow("Ctrl+`"); }
        }

        public static HotkeyConfig ParseOrThrow(string text)
        {
            HotkeyConfig config;
            if (!TryParse(text, out config))
            {
                throw new FormatException("无法识别的热键: " + text);
            }
            return config;
        }

        public static bool TryParse(string text, out HotkeyConfig config)
        {
            config = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            string[] parts = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return false;
            }

            uint modifiers = 0;
            string keyPart = null;

            foreach (string raw in parts)
            {
                string part = raw.Trim();
                if (part.Length == 0)
                {
                    continue;
                }

                string lower = part.ToLowerInvariant();
                switch (lower)
                {
                    case "ctrl":
                    case "control":
                        modifiers |= ModControl;
                        continue;
                    case "shift":
                        modifiers |= ModShift;
                        continue;
                    case "alt":
                        modifiers |= ModAlt;
                        continue;
                    case "win":
                    case "windows":
                        modifiers |= ModWin;
                        continue;
                }

                if (keyPart != null)
                {
                    return false;
                }
                keyPart = part;
            }

            if (modifiers == 0 || keyPart == null)
            {
                return false;
            }

            uint vk;
            if (!TryParseKey(keyPart, out vk))
            {
                return false;
            }

            HotkeyConfig result = new HotkeyConfig();
            result.Modifiers = modifiers;
            result.VirtualKey = vk;
            result.Text = text.Trim();
            config = result;
            return true;
        }

        public static bool TryParseKey(string key, out uint vk)
        {
            vk = 0;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            string trimmed = key.Trim();
            if (trimmed.Length == 1)
            {
                char c = char.ToUpperInvariant(trimmed[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    vk = c;
                    return true;
                }
                switch (c)
                {
                    case '`':
                    case '~':
                        vk = 0xC0; // VK_OEM_3
                        return true;
                    case ' ':
                        vk = 0x20; // VK_SPACE
                        return true;
                }
                return false;
            }

            string lower = trimmed.ToLowerInvariant();
            switch (lower)
            {
                case "space": vk = 0x20; return true;
                case "tab": vk = 0x09; return true;
                case "enter": vk = 0x0D; return true;
                case "esc":
                case "escape": vk = 0x1B; return true;
                case "backspace": vk = 0x08; return true;
                case "delete":
                case "del": vk = 0x2E; return true;
                case "insert":
                case "ins": vk = 0x2D; return true;
                case "home": vk = 0x24; return true;
                case "end": vk = 0x23; return true;
                case "pageup":
                case "pgup": vk = 0x21; return true;
                case "pagedown":
                case "pgdn": vk = 0x22; return true;
                case "up": vk = 0x26; return true;
                case "down": vk = 0x28; return true;
                case "left": vk = 0x25; return true;
                case "right": vk = 0x27; return true;
                case "backtick":
                case "tilde": vk = 0xC0; return true;
            }

            if (lower.Length >= 2 && lower[0] == 'f')
            {
                int number;
                if (int.TryParse(lower.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= 1 && number <= 24)
                {
                    vk = (uint)(0x70 + number - 1);
                    return true;
                }
            }

            return false;
        }

        /// <summary>给用户看的修饰键描述，例如 "Ctrl+Shift"。</summary>
        public string ModifierText
        {
            get
            {
                if (Modifiers == 0)
                {
                    return "无";
                }
                string text = string.Empty;
                if ((Modifiers & ModControl) != 0) text += "Ctrl+";
                if ((Modifiers & ModAlt) != 0) text += "Alt+";
                if ((Modifiers & ModShift) != 0) text += "Shift+";
                if ((Modifiers & ModWin) != 0) text += "Win+";
                return text.TrimEnd('+');
            }
        }
    }
}
