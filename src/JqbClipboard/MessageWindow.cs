using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using JqbClipboard.Core;

namespace JqbClipboard
{
    /// <summary>
    /// 一个不可见的消息窗口：同时承载剪贴板监听（WM_CLIPBOARDUPDATE）和全局热键（WM_HOTKEY）。
    /// </summary>
    internal sealed class MessageWindow : NativeWindow, IDisposable
    {
        public const int HotkeyId = 0x4A51;
        private const int HotkeyAlreadyRegistered = 1409;

        private bool _clipboardListening;
        private bool _hotkeyRegistered;

        public event EventHandler ClipboardChanged;
        public event EventHandler HotkeyPressed;

        public bool HotkeyRegistered
        {
            get { return _hotkeyRegistered; }
        }

        public bool ClipboardListening
        {
            get { return _clipboardListening; }
        }

        public MessageWindow()
        {
            CreateParams cp = new CreateParams();
            cp.Caption = "JqbClipboard.MessageWindow";
            CreateHandle(cp);
        }

        public bool StartClipboardListener()
        {
            if (_clipboardListening)
            {
                return true;
            }
            _clipboardListening = NativeMethods.AddClipboardFormatListener(Handle);
            return _clipboardListening;
        }

        public bool RegisterHotkey(HotkeyConfig config, out int win32Error)
        {
            win32Error = 0;
            if (config == null)
            {
                win32Error = -1;
                return false;
            }
            if (_hotkeyRegistered)
            {
                UnregisterHotkey();
            }
            if (NativeMethods.RegisterHotKey(Handle, HotkeyId, config.Modifiers | HotkeyConfig.ModNoRepeat, config.VirtualKey))
            {
                _hotkeyRegistered = true;
                return true;
            }
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }

        public void UnregisterHotkey()
        {
            if (!_hotkeyRegistered)
            {
                return;
            }
            NativeMethods.UnregisterHotKey(Handle, HotkeyId);
            _hotkeyRegistered = false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_CLIPBOARDUPDATE)
            {
                EventHandler handler = ClipboardChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
            else if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                EventHandler handler = HotkeyPressed;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_clipboardListening)
            {
                NativeMethods.RemoveClipboardFormatListener(Handle);
                _clipboardListening = false;
            }
            UnregisterHotkey();
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }

        public static string DescribeHotkeyError(int errorCode)
        {
            if (errorCode == HotkeyAlreadyRegistered)
            {
                return "热键已被其他程序占用";
            }
            return "错误码 " + errorCode;
        }
    }
}
