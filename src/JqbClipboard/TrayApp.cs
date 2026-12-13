using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using JqbClipboard.Core;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace JqbClipboard
{
    /// <summary>托盘程序主体：串起剪贴板监听、热键、面板与持久化。</summary>
    internal sealed class TrayApp : ApplicationContext
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "JqbClipboard";
        private const string StartupApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private static readonly string PasteLogPath = Path.Combine(AppSettings.DataDirectory, "paste.log");

        private readonly AppSettings _settings;
        private readonly HistoryStore _store;
        private readonly MessageWindow _messages;
        private readonly HistoryForm _form;
        private readonly NotifyIcon _tray;
        private readonly Timer _saveTimer;
        private readonly Timer _restoreTimer;
        private readonly Timer _diagTimer;
        private readonly ToolStripMenuItem _autoStartItem;
        private readonly ToolStripMenuItem _restoreItem;
        private readonly Icon _icon;
        private readonly bool _persist;

        private IntPtr _pasteTarget;
        private readonly Dictionary<string, DateTime> _selfWrites = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private string _savedClipboardText;
        private string _pastedText;
        private string _quickHotkeyNote;
        private bool _disposed;

        public bool HotkeyRegistered
        {
            get { return _messages.HotkeyRegistered; }
        }

        public bool ClipboardListening
        {
            get { return _messages.ClipboardListening; }
        }

        public HistoryForm Panel
        {
            get { return _form; }
        }

        public string HotkeyError { get; private set; }

        public TrayApp()
            : this(true)
        {
        }

        /// <param name="persist">为 false 时只读历史、不写盘（冒烟测试用，避免覆盖用户数据）。</param>
        public TrayApp(bool persist)
        {
            _persist = persist;
            _settings = AppSettings.Load();

            _store = new HistoryStore(_settings.MaxItems);
            LoadHistory();

            _messages = new MessageWindow();
            _messages.ClipboardChanged += OnClipboardChanged;
            _messages.HotkeyPressed += delegate { TogglePanel(); };
            _messages.QuickPastePressed += OnQuickPaste;
            HotkeyError = string.Empty;

            if (!_messages.StartClipboardListener())
            {
                HotkeyError = "剪贴板监听启动失败";
            }
            LogPaste("startup: clipboardListening=" + _messages.ClipboardListening + " integrity=" + SecurityHelper.IntegrityLevelName() + " elevated=" + SecurityHelper.IsElevated());

            HotkeyConfig hotkey;
            if (!HotkeyConfig.TryParse(_settings.Hotkey, out hotkey))
            {
                hotkey = HotkeyConfig.Default;
            }
            int errorCode;
            if (!_messages.RegisterHotkey(hotkey, out errorCode))
            {
                HotkeyError = "热键 " + hotkey.Text + " 注册失败：" + MessageWindow.DescribeHotkeyError(errorCode);
            }

            List<string> quickFailures = RegisterQuickHotkeys();

            _form = new HistoryForm(_store, PasteItem);
            _form.ApplyPanelSize(_settings.PanelWidth, _settings.PanelHeight);
            _form.PanelSizeCommitted += delegate
            {
                _settings.PanelWidth = _form.Width;
                _settings.PanelHeight = _form.Height;
                if (_persist)
                {
                    _settings.Save();
                }
            };

            _saveTimer = new Timer();
            _saveTimer.Interval = 1200;
            _saveTimer.Tick += delegate
            {
                _saveTimer.Stop();
                SaveHistory();
            };

            _restoreTimer = new Timer();
            _restoreTimer.Interval = 900;
            _restoreTimer.Tick += delegate
            {
                _restoreTimer.Stop();
                if (_savedClipboardText != null)
                {
                    string current = ReadClipboardText();
                    if (PasteRestorePolicy.ShouldRestore(current, _pastedText))
                    {
                        WriteClipboardTracked(_savedClipboardText);
                    }
                }
                _savedClipboardText = null;
                _pastedText = null;
            };

            _icon = LoadAppIcon();
            _autoStartItem = new ToolStripMenuItem("开机自启");
            _restoreItem = new ToolStripMenuItem("粘贴后还原剪贴板");

            _tray = new NotifyIcon();
            _tray.Icon = _icon;
            _tray.Text = "Jqb 剪贴板历史";
            _tray.Visible = true;
            _tray.ContextMenuStrip = BuildMenu();
            _tray.DoubleClick += delegate { TogglePanel(); };

            if (!string.IsNullOrEmpty(HotkeyError))
            {
                _tray.BalloonTipTitle = "Jqb 剪贴板历史";
                _tray.BalloonTipText = HotkeyError;
                _tray.ShowBalloonTip(5000);
            }

            if (quickFailures.Count > 0)
            {
                ShowBalloon("部分快捷热键没注册上", string.Join("；", quickFailures.ToArray()) + "。可在设置里换一个组合键。", 8000);
            }
            else if (!string.IsNullOrEmpty(_quickHotkeyNote))
            {
                ShowBalloon("快捷热键已自动调整", _quickHotkeyNote, 8000);
            }

            if (SecurityHelper.IsRestricted())
            {
                LogPaste("startup: 进程运行在低权限环境，向其他程序发送按键可能被系统拒绝");
                ShowBalloon("权限受限", "当前以低权限运行，粘贴可能无效。请退出后由资源管理器双击 JqbClipboard.exe 启动。", 8000);
            }
            else if (!SecurityHelper.IsElevated())
            {
                // 本机常用程序多以管理员身份运行，普通权限注入不进去，先记日志便于排查。
                LogPaste("startup: 非管理员权限，无法自动粘贴到以管理员身份运行的程序");
            }

            // 设置里勾了开机自启，但注册表项丢了或还指着旧路径（程序挪过位置），这里补回来。
            if (_persist && _settings.StartWithWindows && !IsAutoStartEnabled())
            {
                bool repaired = SetAutoStart(true);
                LogPaste("startup: 修复开机自启 " + (repaired ? "ok" : "失败"));
            }
            if (_autoStartItem != null)
            {
                _autoStartItem.Checked = IsAutoStartEnabled();
            }

            _diagTimer = new Timer();
            _diagTimer.Interval = 5000;
            _diagTimer.Tick += delegate
            {
                LogPaste("heartbeat clipboardListening=" + _messages.ClipboardListening + " hotkey=" + _messages.HotkeyRegistered);
            };
            if (Environment.GetEnvironmentVariable("JQB_DIAG") == "1")
            {
                _diagTimer.Start();
            }
        }

        /// <summary>热键被占用时，给用户一个可用的替代热键。</summary>
        public bool TryRegisterHotkey(string text)
        {
            HotkeyConfig config;
            if (!HotkeyConfig.TryParse(text, out config))
            {
                return false;
            }
            int errorCode;
            if (!_messages.RegisterHotkey(config, out errorCode))
            {
                HotkeyError = "热键 " + text + " 注册失败：" + MessageWindow.DescribeHotkeyError(errorCode);
                return false;
            }
            _settings.Hotkey = text;
            _settings.Save();
            return true;
        }

        public void TogglePanel()
        {
            LogPaste("toggle panel visible=" + _form.Visible);
            if (_form.Visible)
            {
                _form.HidePanel();
                return;
            }

            _pasteTarget = NativeMethods.GetForegroundWindow();
            LogPaste("captured target=0x" + _pasteTarget.ToString("X"));
            _form.ShowPanel();
        }

        /// <summary>供冒烟测试使用：不依赖热键直接把面板显示出来。</summary>
        public void ShowPanelForTest()
        {
            _pasteTarget = IntPtr.Zero;
            _form.ShowPanel();
        }

        /// <summary>注册/重注册 9 个「贴最新第 N 条」热键，返回失败说明。</summary>
        private List<string> RegisterQuickHotkeys()
        {
            _messages.UnregisterQuickHotkeys();
            _quickHotkeyNote = null;

            string[] hotkeys = QuickPasteHotkeys.Normalize(_settings.QuickPasteHotkeys);
            List<string> failures = TryRegisterQuickSet(hotkeys);

            // 默认的 Shift+Alt+1~9 很容易和别的软件撞车（输入法、有道云笔记等）。
            // 全是默认值的情况下整体换一组修饰键重试，免得用户开箱就有一半按了没反应。
            if (failures.Count > 0 && IsAllQuickDefaults(hotkeys))
            {
                uint[][] candidates = new uint[][]
                {
                    new uint[] { HotkeyConfig.ModControl, HotkeyConfig.ModAlt },
                    new uint[] { HotkeyConfig.ModControl, HotkeyConfig.ModShift },
                    new uint[] { HotkeyConfig.ModAlt, HotkeyConfig.ModShift }
                };

                foreach (uint[] mods in candidates)
                {
                    uint combined = 0;
                    foreach (uint mod in mods)
                    {
                        combined |= mod;
                    }

                    string[] candidate = new string[hotkeys.Length];
                    bool composed = true;
                    for (int i = 0; i < candidate.Length; i++)
                    {
                        candidate[i] = HotkeyConfig.Compose(combined, (uint)(0x30 + i + 1));
                        if (candidate[i] == null)
                        {
                            composed = false;
                            break;
                        }
                    }
                    if (!composed)
                    {
                        continue;
                    }

                    _messages.UnregisterQuickHotkeys();
                    if (TryRegisterQuickSet(candidate).Count == 0)
                    {
                        hotkeys = candidate;
                        failures.Clear();
                        _quickHotkeyNote = "默认的 Shift+Alt+1~9 被其它程序占用，已整体改用 "
                            + HotkeyConfig.FormatModifiers(combined) + "+1~9，可在设置里修改。";
                        break;
                    }
                }

                if (failures.Count > 0)
                {
                    // 兜底方案也没成，退回用户原来的配置继续报告失败。
                    _messages.UnregisterQuickHotkeys();
                    failures = TryRegisterQuickSet(hotkeys);
                }
            }

            bool changed = false;
            for (int i = 0; i < hotkeys.Length; i++)
            {
                if (_settings.QuickPasteHotkeys == null || i >= _settings.QuickPasteHotkeys.Length
                    || !string.Equals(_settings.QuickPasteHotkeys[i], hotkeys[i], StringComparison.Ordinal))
                {
                    changed = true;
                    break;
                }
            }
            _settings.QuickPasteHotkeys = hotkeys;
            if (changed && _persist)
            {
                _settings.Save();
            }

            LogPaste("quick hotkeys ok=" + (hotkeys.Length - failures.Count) + "/" + hotkeys.Length
                + " using=" + string.Join(",", hotkeys)
                + (_quickHotkeyNote != null ? " note=" + _quickHotkeyNote : string.Empty)
                + (failures.Count > 0 ? " fail=" + string.Join(";", failures.ToArray()) : string.Empty));
            return failures;
        }

        private List<string> TryRegisterQuickSet(string[] hotkeys)
        {
            List<string> failures = new List<string>();
            for (int i = 0; i < hotkeys.Length; i++)
            {
                HotkeyConfig config;
                if (!HotkeyConfig.TryParse(hotkeys[i], out config))
                {
                    failures.Add("第 " + (i + 1) + " 条热键格式不对");
                    continue;
                }

                int errorCode;
                if (!_messages.RegisterHotkey(MessageWindow.QuickHotkeyIdBase + i, config, out errorCode))
                {
                    failures.Add("第 " + (i + 1) + " 条 " + hotkeys[i] + " " + MessageWindow.DescribeHotkeyError(errorCode));
                }
            }
            return failures;
        }

        private static bool IsAllQuickDefaults(string[] hotkeys)
        {
            for (int i = 0; i < hotkeys.Length; i++)
            {
                if (!string.Equals(hotkeys[i], QuickPasteHotkeys.Default(i + 1), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>按下「贴第 N 条」热键：直接粘到当前前台窗口，不弹面板。</summary>
        private void OnQuickPaste(int slot)
        {
            ClipItem item = _store.ItemAt(slot - 1);
            if (item == null)
            {
                LogPaste("quick paste slot=" + slot + " 没有记录");
                ShowBalloon("没有可粘贴的记录", "历史里还没有第 " + slot + " 条，先复制点内容吧。", 3000);
                return;
            }

            LogPaste("quick paste slot=" + slot + " len=" + item.Text.Length + "ch");
            if (_form.Visible)
            {
                _form.HidePanel();
            }

            _pasteTarget = NativeMethods.GetForegroundWindow();
            try
            {
                PasteItem(item);
            }
            finally
            {
                _pasteTarget = IntPtr.Zero;
            }
        }

        private void OnClipboardChanged(object sender, EventArgs e)
        {
            string text = ReadClipboardText();
            if (string.IsNullOrEmpty(text))
            {
                LogPaste("clipboard event 但读取不到文本（可能被完整性级别限制）");
                return;
            }

            // 自己写进去的内容（粘贴、还原剪贴板）会被系统当成一次复制，别当成用户操作记进历史。
            if (IsSelfWrite(text))
            {
                LogPaste("clipboard event 来自自己写入，忽略 " + text.Length + "ch");
                return;
            }

            LogPaste("clipboard captured " + text.Length + "ch");

            ClipItem item = _store.Add(text);
            if (item != null)
            {
                _saveTimer.Stop();
                _saveTimer.Start();
            }
        }

        private void PasteItem(ClipItem item)
        {
            if (item == null)
            {
                return;
            }

            IntPtr target = _pasteTarget != IntPtr.Zero ? _pasteTarget : NativeMethods.GetForegroundWindow();
            if (target == _form.Handle)
            {
                // 目标是自己面板时不发按键，免得把内容粘进搜索框。
                LogPaste("abort: 目标窗口是面板自身");
                return;
            }

            // 向更高级别的窗口注入按键会被 UIPI 静默丢弃，先判断再决定怎么做。
            int ownRid = SecurityHelper.CurrentRid();
            int targetRid = TargetIntegrity.WindowRid(target);
            if (!PrivilegePolicy.CanInject(ownRid, targetRid))
            {
                LogPaste("blocked target=0x" + target.ToString("X") + " own=" + PrivilegePolicy.DescribeRid(ownRid) + " target=" + PrivilegePolicy.DescribeRid(targetRid));
                if (!WriteClipboardTracked(item.Text))
                {
                    ShowBalloon("粘贴失败", "写剪贴板被系统拒绝，请稍后重试。", 5000);
                    return;
                }
                ShowBalloon(
                    "目标程序权限更高",
                    "该程序以更高权限运行，无法自动粘贴。内容已复制到剪贴板，按 Ctrl+V 即可。",
                    8000);
                return;
            }

            string previous = null;
            if (_settings.RestoreClipboardAfterPaste)
            {
                previous = ReadClipboardText();
            }
            LogPaste("start target=0x" + target.ToString("X") + " previous=" + (previous == null ? "none" : previous.Length + "ch"));

            if (!WriteClipboardTracked(item.Text))
            {
                LogPaste("abort: 写剪贴板失败");
                ShowBalloon("粘贴失败", "写剪贴板被系统拒绝，请稍后重试。", 5000);
                return;
            }
            LogPaste("clipboard written " + item.Text.Length + "ch");

            bool foregroundOk = target == IntPtr.Zero || BringToForeground(target, 500);
            LogPaste("foreground ok=" + foregroundOk + " current=0x" + NativeMethods.GetForegroundWindow().ToString("X"));
            if (!foregroundOk)
            {
                // 切不回原窗口就放弃发送按键，避免粘到错误的位置；
                // 此时剪贴板里是选中内容，用户可手动 Ctrl+V。
                ShowBalloon("粘贴失败", "无法切回原窗口，内容已放入剪贴板，可手动 Ctrl+V。", 5000);
                return;
            }

            Thread.Sleep(40);
            // 用户按的是 Shift+Alt+数字，触发时这两个键还按着。等它们松开再发 Ctrl+V，
            // 否则目标程序收到的是 Shift+Alt+Ctrl+V，等于没按。
            if (!NativeMethods.WaitForModifiersReleased(1200))
            {
                LogPaste("warn: 修饰键一直没松开，仍然尝试粘贴");
            }
            uint sent = NativeMethods.SendPasteKeystroke();
            int sendError = Marshal.GetLastWin32Error();
            LogPaste("sendinput sent=" + sent + "/4 err=" + sendError);

            if (sent < 4)
            {
                ShowBalloon("粘贴失败", "按键注入被系统拒绝（错误码 " + sendError + "）。请确认程序由资源管理器双击运行，而不是从受限环境启动。", 8000);
            }

            if (_settings.RestoreClipboardAfterPaste && previous != null)
            {
                _savedClipboardText = previous;
                _pastedText = item.Text;
                _restoreTimer.Stop();
                _restoreTimer.Start();
            }

            if (sent == 4 && _settings.MoveToTopOnPaste)
            {
                if (_store.MoveToTop(item.Id))
                {
                    SaveHistory();
                    _form.RefreshView();
                    LogPaste("moved to top " + item.Id);
                }
            }
        }

        private void ShowBalloon(string title, string text, int timeoutMs)
        {
            try
            {
                _tray.BalloonTipTitle = title;
                _tray.BalloonTipText = text;
                _tray.ShowBalloonTip(timeoutMs);
            }
            catch (Exception)
            {
            }
        }

        private static void LogPaste(string message)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.DataDirectory);
                string existing = File.Exists(PasteLogPath) ? File.ReadAllText(PasteLogPath, Encoding.UTF8) : string.Empty;
                string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + "\r\n";
                string updated = LogTrimmer.TrimToLast(existing + line, 200);
                File.WriteAllText(PasteLogPath, updated, new UTF8Encoding(false));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>把目标窗口切到前台；直接调用被前台锁拒绝时，用 AttachThreadInput 兜底。</summary>
        private static bool BringToForeground(IntPtr hwnd, int timeoutMs)
        {
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }
            if (NativeMethods.GetForegroundWindow() == hwnd)
            {
                return true;
            }

            NativeMethods.SetForegroundWindow(hwnd);
            if (WaitForForeground(hwnd, Math.Min(150, timeoutMs)))
            {
                return true;
            }

            uint targetThread = NativeMethods.GetWindowThreadProcessId(hwnd, IntPtr.Zero);
            uint currentThread = NativeMethods.GetCurrentThreadId();
            if (targetThread != 0 && targetThread != currentThread)
            {
                if (NativeMethods.AttachThreadInput(currentThread, targetThread, true))
                {
                    try
                    {
                        NativeMethods.SetForegroundWindow(hwnd);
                    }
                    finally
                    {
                        NativeMethods.AttachThreadInput(currentThread, targetThread, false);
                    }
                }
            }
            return WaitForForeground(hwnd, timeoutMs);
        }

        private static bool WaitForForeground(IntPtr hwnd, int timeoutMs)
        {
            int waited = 0;
            while (waited < timeoutMs)
            {
                if (NativeMethods.GetForegroundWindow() == hwnd)
                {
                    return true;
                }
                Thread.Sleep(20);
                waited += 20;
            }
            return NativeMethods.GetForegroundWindow() == hwnd;
        }

        private void BackupDatabase()
        {
            int count = _store.Count;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "备份剪贴板数据";
                dialog.Filter = "Jqb 备份文件 (*.json)|*.json|所有文件 (*.*)|*.*";
                dialog.FileName = HistoryBundle.SuggestFileName(DateTime.Now);
                dialog.InitialDirectory = GetDefaultFolder();
                dialog.OverwritePrompt = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    string error = ExportHistoryTo(dialog.FileName);
                    if (error != null)
                    {
                        LogPaste("backup failed: " + error);
                        MessageBox.Show("备份失败：" + error, "Jqb 剪贴板历史", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    LogPaste("backup " + count + " items -> " + dialog.FileName);
                    ShowBalloon("备份完成", "已导出 " + count + " 条记录：" + Path.GetFileName(dialog.FileName), 5000);
                }
                catch (Exception ex)
                {
                    LogPaste("backup failed: " + ex.Message);
                    MessageBox.Show("备份失败：" + ex.Message, "Jqb 剪贴板历史", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        /// <summary>把当前历史写到指定文件。成功返回 null，失败返回可直接展示的错误文本。</summary>
        private string ExportHistoryTo(string path)
        {
            try
            {
                HistoryBundle bundle = HistoryBundle.Create(_store.Items);
                File.WriteAllText(path, bundle.ToJson(), new UTF8Encoding(false));
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>用备份文件替换当前历史。成功返回 null，失败返回原因。</summary>
        private string ImportHistoryFrom(string path)
        {
            List<ClipItem> items;
            string error;
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (!HistoryBundle.TryParse(json, out items, out error))
                {
                    return error;
                }
            }
            catch (Exception ex)
            {
                return "读取备份失败：" + ex.Message;
            }

            if (items.Count == 0)
            {
                return "这个备份里没有任何记录";
            }

            _store.ReplaceAll(items);
            SaveHistory();
            _form.RefreshView();
            return null;
        }

        private void RestoreDatabase()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "还原剪贴板数据";
                dialog.Filter = "Jqb 备份文件 (*.json)|*.json|所有文件 (*.*)|*.*";
                dialog.InitialDirectory = GetDefaultFolder();
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                List<ClipItem> parsed;
                string error;
                try
                {
                    string json = File.ReadAllText(dialog.FileName, Encoding.UTF8);
                    if (!HistoryBundle.TryParse(json, out parsed, out error))
                    {
                        MessageBox.Show(error, "Jqb 剪贴板历史", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("读取备份失败：" + ex.Message, "Jqb 剪贴板历史", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (parsed.Count == 0)
                {
                    MessageBox.Show("这个备份里没有任何记录，已取消还原。", "Jqb 剪贴板历史", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string question = "将用备份中的 " + parsed.Count + " 条记录替换当前的 " + _store.Count + " 条记录。\n\n还原前会自动把当前数据另存一份到数据目录，确定继续吗？";
                if (MessageBox.Show(question, "Jqb 剪贴板历史", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                {
                    return;
                }

                string safetyCopy = SaveSafetyCopy();
                error = ImportHistoryFrom(dialog.FileName);
                LogPaste("restore " + parsed.Count + " items from " + dialog.FileName + " result=" + (error == null ? "ok" : error) + " previous saved to " + (safetyCopy ?? "failed"));
                if (error != null)
                {
                    MessageBox.Show("还原失败：" + error, "Jqb 剪贴板历史", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                ShowBalloon("还原完成", "已载入 " + _store.Count + " 条记录。", 5000);
            }
        }

        /// <summary>还原前把当前历史另存一份，避免手滑覆盖后再也找不回来。</summary>
        private string SaveSafetyCopy()
        {
            try
            {
                Directory.CreateDirectory(AppSettings.DataDirectory);
                string path = Path.Combine(AppSettings.DataDirectory, "还原前备份-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                HistoryBundle bundle = HistoryBundle.Create(_store.Items);
                File.WriteAllText(path, bundle.ToJson(), new UTF8Encoding(false));
                return path;
            }
            catch (Exception ex)
            {
                LogPaste("safety copy failed: " + ex.Message);
                return null;
            }
        }

        private void ShowSettings()
        {
            using (SettingsForm form = new SettingsForm(_settings.MaxItems, _settings.Hotkey, _settings.RestoreClipboardAfterPaste, IsAutoStartEnabled(), _settings.QuickPasteHotkeys, _settings.MoveToTopOnPaste))
            {
                form.BackupRequested += delegate { BackupDatabase(); };
                form.RestoreRequested += delegate { RestoreDatabase(); };
                if (form.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                ApplySettings(form);
            }
        }

        private void ApplySettings(SettingsForm form)
        {
            // 热键换新失败时要能把旧的热键装回去，否则面板就再也呼不出来了。
            string previousHotkey = _settings.Hotkey;
            string wantedHotkey = form.HotkeyValue;
            if (!string.IsNullOrEmpty(wantedHotkey) && !string.Equals(wantedHotkey, previousHotkey, StringComparison.OrdinalIgnoreCase))
            {
                if (!TryRegisterHotkey(wantedHotkey))
                {
                    TryRegisterHotkey(previousHotkey);
                    MessageBox.Show("热键 " + wantedHotkey + " 无法注册（可能被其它程序占用），已保留原来的 " + previousHotkey + "。", "Jqb 剪贴板历史", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            int previousMax = _store.MaxItems;
            _settings.MaxItems = form.MaxItemsValue;
            if (previousMax != _settings.MaxItems)
            {
                _store.MaxItems = _settings.MaxItems;
                _store.TrimToLimit();
                _form.RefreshView();
            }

            _settings.RestoreClipboardAfterPaste = form.RestoreClipboardValue;
            _restoreItem.Checked = _settings.RestoreClipboardAfterPaste;

            _settings.QuickPasteHotkeys = QuickPasteHotkeys.Normalize(form.QuickHotkeysValue);
            _settings.MoveToTopOnPaste = form.MoveToTopValue;
            List<string> quickFailures = RegisterQuickHotkeys();
            if (quickFailures.Count > 0)
            {
                MessageBox.Show(
                    "以下快捷热键没能注册（大概率被别的程序占用了）：\n\n" + string.Join("\n", quickFailures.ToArray()) + "\n\n可以在「快捷键」页换一个组合键。",
                    "Jqb 剪贴板历史",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            if (IsAutoStartEnabled() != form.AutoStartValue)
            {
                bool ok = SetAutoStart(form.AutoStartValue);
                if (!ok)
                {
                    MessageBox.Show(
                        "开机自启设置没能写进注册表，可能被杀毒软件拦了。\n可以改用「任务计划程序」手动添加。",
                        "设置失败",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }

            _settings.Save();
            SaveHistory();
            LogPaste("settings applied max=" + _settings.MaxItems + " hotkey=" + _settings.Hotkey + " restore=" + _settings.RestoreClipboardAfterPaste);
        }

        private static string GetDefaultFolder()
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop))
                {
                    return desktop;
                }
            }
            catch (Exception)
            {
            }
            return AppSettings.DataDirectory;
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem show = new ToolStripMenuItem("显示历史");
            show.Click += delegate { TogglePanel(); };
            menu.Items.Add(show);

            // 普通权限运行时给一个一键提权的入口（自提权被拒绝时用得上）。
            if (!SecurityHelper.IsElevated())
            {
                ToolStripMenuItem elevate = new ToolStripMenuItem("以管理员身份重启");
                elevate.Click += delegate
                {
                    if (SelfElevator.TryRestartElevated())
                    {
                        ExitThread();
                    }
                };
                menu.Items.Add(elevate);
            }

            menu.Items.Add(new ToolStripSeparator());

            _autoStartItem.CheckOnClick = true;
            _autoStartItem.Checked = IsAutoStartEnabled();
            _autoStartItem.Click += delegate
            {
                bool wanted = _autoStartItem.Checked;
                if (!SetAutoStart(wanted))
                {
                    ShowBalloon(
                        wanted ? "开机自启没设置成功" : "开机自启没取消成功",
                        "注册表项写入失败，可能被杀毒软件拦截。",
                        6000);
                }
            };
            menu.Items.Add(_autoStartItem);

            _restoreItem.CheckOnClick = true;
            _restoreItem.Checked = _settings.RestoreClipboardAfterPaste;
            _restoreItem.Click += delegate
            {
                _settings.RestoreClipboardAfterPaste = _restoreItem.Checked;
                _settings.Save();
            };
            menu.Items.Add(_restoreItem);

            ToolStripMenuItem clear = new ToolStripMenuItem("清空所有未置顶记录");
            clear.Click += delegate
            {
                if (MessageBox.Show("确定清空所有未置顶的历史记录吗？置顶的记录会保留。", "Jqb 剪贴板历史", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
                {
                    int removed = _store.ClearUnpinned();
                    SaveHistory();
                    _form.RefreshView();
                    ShowBalloon("已清空", "删除了 " + removed + " 条未置顶记录。", 3000);
                }
            };
            menu.Items.Add(clear);

            ToolStripMenuItem clearAll = new ToolStripMenuItem("清空全部记录");
            clearAll.Click += delegate
            {
                if (MessageBox.Show("确定清空全部历史记录吗？置顶的记录也会被删除，此操作不可撤销（建议先备份）。", "Jqb 剪贴板历史", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK)
                {
                    int removed = _store.Clear();
                    SaveHistory();
                    _form.RefreshView();
                    ShowBalloon("已清空", "删除了 " + removed + " 条记录。", 3000);
                }
            };
            menu.Items.Add(clearAll);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem backup = new ToolStripMenuItem("备份数据…");
            backup.Click += delegate { BackupDatabase(); };
            menu.Items.Add(backup);

            ToolStripMenuItem restore = new ToolStripMenuItem("还原数据…");
            restore.Click += delegate { RestoreDatabase(); };
            menu.Items.Add(restore);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem settings = new ToolStripMenuItem("设置…");
            settings.Click += delegate { ShowSettings(); };
            menu.Items.Add(settings);

            ToolStripMenuItem openData = new ToolStripMenuItem("打开数据目录");
            openData.Click += delegate
            {
                try
                {
                    Directory.CreateDirectory(AppSettings.DataDirectory);
                    System.Diagnostics.Process.Start("explorer.exe", AppSettings.DataDirectory);
                }
                catch (Exception)
                {
                }
            };
            menu.Items.Add(openData);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exit = new ToolStripMenuItem("退出");
            exit.Click += delegate { ExitThread(); };
            menu.Items.Add(exit);

            return menu;
        }

        private void LoadHistory()
        {
            try
            {
                if (File.Exists(AppSettings.HistoryFile))
                {
                    string json = File.ReadAllText(AppSettings.HistoryFile, Encoding.UTF8);
                    List<ClipItem> items = JsonStorage.Deserialize<List<ClipItem>>(json);
                    _store.ReplaceAll(items);
                }
            }
            catch (Exception)
            {
                // 历史文件损坏时忽略，保留空历史继续运行。
            }
        }

        private void SaveHistory()
        {
            if (!_persist)
            {
                return;
            }
            try
            {
                Directory.CreateDirectory(AppSettings.DataDirectory);
                File.WriteAllText(AppSettings.HistoryFile, JsonStorage.Serialize(new List<ClipItem>(_store.Items)), new UTF8Encoding(false));
            }
            catch (Exception)
            {
            }
        }

        private static string ReadClipboardText()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        return Clipboard.GetText();
                    }
                    return null;
                }
                catch (Exception)
                {
                    Thread.Sleep(40);
                }
            }
            return null;
        }

        private static bool WriteClipboardText(string text)
        {            if (text == null)
            {
                return false;
            }
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Clipboard.SetText(text);
                    return true;
                }
                catch (Exception)
                {
                    Thread.Sleep(40);
                }
            }
            return false;
        }

        /// <summary>
        /// 写剪贴板并把内容记成「自己写的」：系统会为此发一次 WM_CLIPBOARDUPDATE，
        /// 不认出来就会把刚粘出去的内容当成新复制重新塞进历史，把顺序搅乱。
        /// </summary>
        private bool WriteClipboardTracked(string text)
        {
            if (!WriteClipboardText(text))
            {
                return false;
            }
            _selfWrites[text] = DateTime.UtcNow.AddMilliseconds(1500);
            return true;
        }

        private bool IsSelfWrite(string text)
        {
            DateTime expiry;
            if (text == null || !_selfWrites.TryGetValue(text, out expiry))
            {
                return false;
            }
            if (DateTime.UtcNow > expiry)
            {
                _selfWrites.Remove(text);
                return false;
            }
            return true;
        }

        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    string value = key.GetValue(RunValueName) as string;
                    if (value == null)
                    {
                        return false;
                    }
                    // 程序换过位置的话旧路径已经指不到自己，等于没自启。
                    if (!string.Equals(value, Quote(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }

                // 任务管理器「启动」里被禁用时，Run 值还在但不会真的启动。
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(StartupApprovedPath, false))
                {
                    if (approved != null)
                    {
                        byte[] state = approved.GetValue(RunValueName) as byte[];
                        if (state != null && state.Length > 0 && state[0] == 3)
                        {
                            return false;
                        }
                    }
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>写入/删除 HKCU 的 Run 项，写完回读确认，返回是否已生效。</summary>
        private bool SetAutoStart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    if (enabled)
                    {
                        key.SetValue(RunValueName, Quote(Application.ExecutablePath));
                        // 清掉「已被任务管理器禁用」的标记，否则写进去也不会运行。
                        using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(StartupApprovedPath, true))
                        {
                            if (approved != null)
                            {
                                approved.DeleteValue(RunValueName, false);
                            }
                        }
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }

                _settings.StartWithWindows = enabled;
                if (_persist)
                {
                    _settings.Save();
                }

                bool actual = IsAutoStartEnabled();
                if (_autoStartItem != null)
                {
                    _autoStartItem.Checked = actual;
                }
                LogPaste("autostart set=" + enabled + " actual=" + actual
                    + (actual == enabled ? string.Empty : " 失败"));
                return actual == enabled;
            }
            catch (Exception ex)
            {
                LogPaste("autostart set=" + enabled + " 异常 " + ex.Message);
                if (_autoStartItem != null)
                {
                    _autoStartItem.Checked = IsAutoStartEnabled();
                }
                return false;
            }
        }

        private static string Quote(string value)
        {
            return "\"" + value + "\"";
        }

        /// <summary>优先使用编译进 exe 的图标（/win32icon），取不到时退回自绘图标。</summary>
        private static Icon LoadAppIcon()
        {
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null)
                {
                    return extracted;
                }
            }
            catch (Exception)
            {
            }
            return CreateFallbackIcon();
        }

        private static Icon CreateFallbackIcon()
        {
            Bitmap bitmap = new Bitmap(32, 32);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                using (SolidBrush background = new SolidBrush(Color.FromArgb(46, 110, 220)))
                {
                    graphics.FillRectangle(background, 0, 0, 32, 32);
                }
                using (Font font = new Font("Segoe UI", 19F, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush foreground = new SolidBrush(Color.White))
                using (StringFormat format = new StringFormat())
                {
                    format.Alignment = StringAlignment.Center;
                    format.LineAlignment = StringAlignment.Center;
                    graphics.DrawString("J", font, foreground, new RectangleF(0, 0, 32, 32), format);
                }
            }

            IntPtr handle = bitmap.GetHicon();
            Icon icon = Icon.FromHandle(handle);
            bitmap.Dispose();
            return icon;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                _saveTimer.Stop();
                _restoreTimer.Stop();
                _diagTimer.Stop();
                SaveHistory();
                _tray.Visible = false;
                _tray.Dispose();
                _form.Dispose();
                _messages.Dispose();
                _saveTimer.Dispose();
                _restoreTimer.Dispose();
                _diagTimer.Dispose();
                _icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
