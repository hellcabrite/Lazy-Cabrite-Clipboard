using System;
using System.Drawing;
using System.Media;
using System.Windows.Forms;
using JqbClipboard.Core;

namespace JqbClipboard
{
    /// <summary>
    /// 只能按键录入的热键输入框：点进去直接按组合键，按下 Ctrl/Shift/Alt/Win 时会实时显示，
    /// 按到主键后定格成 "Ctrl+Shift+V" 这种标准写法。不接受手打，避免输错格式。
    /// </summary>
    internal class HotkeyTextBox : TextBox
    {
        private bool _complete;
        private string _completeText;

        public HotkeyTextBox()
        {
            ReadOnly = true;
            BackColor = SystemColors.Window;
            ShortcutsEnabled = false;
            Cursor = Cursors.Hand;
        }

        public bool IsComplete
        {
            get { return _complete; }
        }

        /// <summary>填入一个已有的热键文本（比如从设置里读出来的）。</summary>
        public void SetHotkey(string text)
        {
            HotkeyConfig parsed;
            if (!string.IsNullOrEmpty(text) && HotkeyConfig.TryParse(text, out parsed))
            {
                Text = parsed.Text;
                _complete = true;
                _completeText = parsed.Text;
            }
            else
            {
                Text = string.Empty;
                _complete = false;
                _completeText = null;
            }
            SelectionStart = Text.Length;
        }

        public bool TryGetHotkey(out HotkeyConfig config)
        {
            return HotkeyConfig.TryParse(Text == null ? string.Empty : Text.Trim(), out config);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            e.Handled = true;
            e.SuppressKeyPress = true;

            uint modifiers = CurrentModifiers(e.KeyData);
            Keys code = e.KeyCode;

            if (IsModifierKey(code))
            {
                // 只按了修饰键：先把已有部分显示出来，等主键。
                string partial = HotkeyConfig.FormatModifiers(modifiers);
                Text = partial.Length == 0 ? string.Empty : partial + "+";
                _complete = false;
                SelectionStart = Text.Length;
                return;
            }

            string composed = HotkeyConfig.Compose(modifiers, (uint)code);
            if (composed == null)
            {
                SystemSounds.Beep.Play();
                return;
            }

            Text = composed;
            _complete = true;
            _completeText = composed;
            SelectionStart = Text.Length;
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            // 打不出字符，只能按组合键。
            e.Handled = true;
        }

        protected override void OnLeave(EventArgs e)
        {
            // 只按了一半组合键就离开，退回上一次完整的值，避免留下 "Ctrl+" 这种半成品。
            if (!_complete)
            {
                Text = _completeText ?? string.Empty;
                _complete = _completeText != null;
            }
            base.OnLeave(e);
        }

        private static uint CurrentModifiers(Keys keyData)
        {
            uint modifiers = 0;
            if ((keyData & Keys.Control) == Keys.Control)
            {
                modifiers |= HotkeyConfig.ModControl;
            }
            if ((keyData & Keys.Shift) == Keys.Shift)
            {
                modifiers |= HotkeyConfig.ModShift;
            }
            if ((keyData & Keys.Alt) == Keys.Alt)
            {
                modifiers |= HotkeyConfig.ModAlt;
            }
            if ((NativeMethods.GetKeyState(0x5B) & 0x8000) != 0 || (NativeMethods.GetKeyState(0x5C) & 0x8000) != 0)
            {
                modifiers |= HotkeyConfig.ModWin;
            }
            return modifiers;
        }

        private static bool IsModifierKey(Keys code)
        {
            switch (code)
            {
                case Keys.ControlKey:
                case Keys.LControlKey:
                case Keys.RControlKey:
                case Keys.ShiftKey:
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                case Keys.Menu:
                case Keys.LMenu:
                case Keys.RMenu:
                case Keys.LWin:
                case Keys.RWin:
                    return true;
            }
            return false;
        }
    }
}
