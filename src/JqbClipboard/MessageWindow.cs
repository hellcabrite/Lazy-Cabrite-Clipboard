using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using JqbClipboard.Core;

namespace JqbClipboard
{
    /// <summary>
    /// 一个不可见的消息窗口：同时承载剪贴板监听（WM_CLIPBOARDUPDATE）和全局热键（WM_HOTKEY）。
    /// 热键分两类：HotkeyId 呼出面板，QuickHotkeyIdBase + n 对应「贴最新第 n 条」。
    /// </summary>
    internal sealed class MessageWindow : NativeWindow, IDisposable
    {
        public const int HotkeyId = 0x4A51;
        public const int QuickHotkeyIdBase = 0x4A60;
        private const int HotkeyAlreadyRegistered = 1409;

        private readonly Dictionary<int, bool> _registered = new Dictionary<int, bool>();
        private bool _clipboardListening;

        public event EventHandler ClipboardChanged;
        public event EventHandler HotkeyPressed;

        /// <summary>参数是槽位序号 1…9。</summary>
        public event Action<int> QuickPastePressed;

        public bool HotkeyRegistered
        {
            get { return _registered.ContainsKey(HotkeyId); }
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

        /// <summary>注册呼出面板的热键（旧的会被顶掉）。</summary>
        public bool RegisterHotkey(HotkeyConfig config, out int win32Error)
        {
            return RegisterHotkey(HotkeyId, config, out win32Error);
        }

        public bool RegisterHotkey(int id, HotkeyConfig config, out int win32Error)
        {
            win32Error = 0;
            if (config == null)
            {
                win32Error = -1;
                return false;
            }
            if (_registered.ContainsKey(id))
            {
                UnregisterHotkey(id);
            }
            if (NativeMethods.RegisterHotKey(Handle, id, config.Modifiers | HotkeyConfig.ModNoRepeat, config.VirtualKey))
            {
                _registered[id] = true;
                return true;
            }
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }

        public void UnregisterHotkey(int id)
        {
            if (!_registered.ContainsKey(id))
            {
                return;
            }
            NativeMethods.UnregisterHotKey(Handle, id);
            _registered.Remove(id);
        }

        public void UnregisterHotkey()
        {
            UnregisterHotkey(HotkeyId);
        }

        /// <summary>注销所有「贴第 N 条」的热键，重新注册前先清干净。</summary>
        public void UnregisterQuickHotkeys()
        {
            List<int> ids = new List<int>(_registered.Keys);
            foreach (int id in ids)
            {
                if (id >= QuickHotkeyIdBase && id < QuickHotkeyIdBase + 100)
                {
                    UnregisterHotkey(id);
                }
            }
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
            else if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HotkeyId)
                {
                    EventHandler handler = HotkeyPressed;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
                else if (id >= QuickHotkeyIdBase && id < QuickHotkeyIdBase + 100)
                {
                    Action<int> handler = QuickPastePressed;
                    if (handler != null)
                    {
                        handler(id - QuickHotkeyIdBase + 1);
                    }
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
            List<int> ids = new List<int>(_registered.Keys);
            foreach (int id in ids)
            {
                UnregisterHotkey(id);
            }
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
