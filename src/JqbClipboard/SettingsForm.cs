using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using JqbClipboard.Core;

namespace JqbClipboard
{
    /// <summary>
    /// 设置面板：常规 / 快捷键 / 关于 三个分页。
    /// 只有点「确定」后才会被主程序读取，取消不影响当前状态。
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private NumericUpDown _maxItems;
        private HotkeyTextBox _hotkey;
        private CheckBox _restore;
        private CheckBox _autoStart;
        private readonly HotkeyTextBox[] _quickHotkeys;
        private CheckBox _moveToTop;
        private readonly TabPage _generalPage;
        private readonly TabPage _hotkeyPage;

        public int MaxItemsValue
        {
            get { return (int)_maxItems.Value; }
        }

        public string HotkeyValue
        {
            get { return _hotkey.Text.Trim(); }
        }

        public bool RestoreClipboardValue
        {
            get { return _restore.Checked; }
        }

        public bool AutoStartValue
        {
            get { return _autoStart.Checked; }
        }

        public string[] QuickHotkeysValue
        {
            get
            {
                string[] values = new string[_quickHotkeys.Length];
                for (int i = 0; i < _quickHotkeys.Length; i++)
                {
                    values[i] = _quickHotkeys[i].Text.Trim();
                }
                return values;
            }
        }

        public bool MoveToTopValue
        {
            get { return _moveToTop.Checked; }
        }

        /// <summary>用户点了「备份数据」，具体动作由主程序执行。</summary>
        public event EventHandler BackupRequested;

        /// <summary>用户点了「还原数据」，具体动作由主程序执行。</summary>
        public event EventHandler RestoreRequested;

        public SettingsForm(int maxItems, string hotkey, bool restoreClipboard, bool autoStart)
            : this(maxItems, hotkey, restoreClipboard, autoStart, QuickPasteHotkeys.CreateDefaults(), false)
        {
        }

        public SettingsForm(int maxItems, string hotkey, bool restoreClipboard, bool autoStart, string[] quickHotkeys, bool moveToTopOnPaste)
        {
            Text = "懒蜥蜴剪切板 设置";
            Icon = AppIcon.Load();
            Font = new Font("Microsoft YaHei UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(660, 560);

            TabControl tabs = new TabControl();
            tabs.Location = new Point(12, 12);
            tabs.Size = new Size(636, 492);
            tabs.Font = new Font("Microsoft YaHei UI", 9F);
            Controls.Add(tabs);

            _generalPage = new TabPage("常规");
            _generalPage.BackColor = SystemColors.Control;
            tabs.TabPages.Add(_generalPage);

            BuildGeneralPage(_generalPage, maxItems, hotkey, restoreClipboard, autoStart);

            _hotkeyPage = new TabPage("快捷键");
            _hotkeyPage.BackColor = SystemColors.Control;
            tabs.TabPages.Add(_hotkeyPage);

            _quickHotkeys = new HotkeyTextBox[QuickPasteHotkeys.Count];
            BuildHotkeyPage(_hotkeyPage, quickHotkeys, moveToTopOnPaste, out _moveToTop);

            TabPage aboutPage = new TabPage("关于");
            aboutPage.BackColor = SystemColors.Control;
            tabs.TabPages.Add(aboutPage);
            BuildAboutPage(aboutPage);

            Button ok = new Button();
            ok.Text = "确定";
            ok.Location = new Point(452, 516);
            ok.Size = new Size(90, 30);
            ok.DialogResult = DialogResult.None;
            ok.Click += delegate { Confirm(); };
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Location = new Point(552, 516);
            cancel.Size = new Size(90, 30);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void BuildGeneralPage(TabPage page, int maxItems, string hotkey, bool restoreClipboard, bool autoStart)
        {
            Label maxLabel = new Label();
            maxLabel.Text = "最多保存条数";
            maxLabel.Location = new Point(20, 26);
            maxLabel.Size = new Size(110, 22);
            page.Controls.Add(maxLabel);

            _maxItems = new NumericUpDown();
            _maxItems.Minimum = 10;
            _maxItems.Maximum = 2000;
            _maxItems.Increment = 10;
            _maxItems.Value = Math.Max(_maxItems.Minimum, Math.Min(_maxItems.Maximum, maxItems));
            _maxItems.Location = new Point(140, 23);
            _maxItems.Size = new Size(90, 25);
            page.Controls.Add(_maxItems);

            Label rangeHint = new Label();
            rangeHint.Text = "（10 - 2000）";
            rangeHint.ForeColor = Color.Gray;
            rangeHint.Location = new Point(240, 26);
            rangeHint.Size = new Size(110, 22);
            page.Controls.Add(rangeHint);

            Label hint = new Label();
            hint.Text = "超出后自动淘汰最旧的未置顶记录，置顶的不受限制";
            hint.ForeColor = Color.Gray;
            hint.Location = new Point(140, 52);
            hint.Size = new Size(440, 20);
            page.Controls.Add(hint);

            Label hotkeyLabel = new Label();
            hotkeyLabel.Text = "呼出热键";
            hotkeyLabel.Location = new Point(20, 88);
            hotkeyLabel.Size = new Size(110, 22);
            page.Controls.Add(hotkeyLabel);

            _hotkey = new HotkeyTextBox();
            _hotkey.Location = new Point(140, 85);
            _hotkey.Size = new Size(180, 25);
            _hotkey.SetHotkey(hotkey);
            page.Controls.Add(_hotkey);

            Label hotkeyHint = new Label();
            hotkeyHint.Text = "点进输入框后直接按键，例如 Ctrl+` 、Ctrl+Shift+V";
            hotkeyHint.ForeColor = Color.Gray;
            hotkeyHint.Location = new Point(140, 114);
            hotkeyHint.Size = new Size(440, 20);
            page.Controls.Add(hotkeyHint);

            _restore = new CheckBox();
            _restore.Text = "粘贴后还原剪贴板内容";
            _restore.Checked = restoreClipboard;
            _restore.Location = new Point(140, 146);
            _restore.Size = new Size(300, 24);
            page.Controls.Add(_restore);

            _autoStart = new CheckBox();
            _autoStart.Text = "开机自启";
            _autoStart.Checked = autoStart;
            _autoStart.Location = new Point(140, 176);
            _autoStart.Size = new Size(300, 24);
            page.Controls.Add(_autoStart);

            GroupBox dataGroup = new GroupBox();
            dataGroup.Text = "数据";
            dataGroup.Location = new Point(20, 212);
            dataGroup.Size = new Size(588, 112);
            page.Controls.Add(dataGroup);

            Label pathLabel = new Label();
            pathLabel.Text = "位置：" + AppSettings.DataDirectory;
            pathLabel.ForeColor = Color.Gray;
            pathLabel.AutoEllipsis = true;
            pathLabel.Location = new Point(14, 26);
            pathLabel.Size = new Size(556, 20);
            dataGroup.Controls.Add(pathLabel);

            Button backup = new Button();
            backup.Text = "备份数据…";
            backup.Location = new Point(14, 58);
            backup.Size = new Size(130, 32);
            backup.Click += delegate { Raise(BackupRequested); };
            dataGroup.Controls.Add(backup);

            Button restore = new Button();
            restore.Text = "还原数据…";
            restore.Location = new Point(158, 58);
            restore.Size = new Size(130, 32);
            restore.Click += delegate { Raise(RestoreRequested); };
            dataGroup.Controls.Add(restore);

            Button openFolder = new Button();
            openFolder.Text = "打开目录";
            openFolder.Location = new Point(302, 58);
            openFolder.Size = new Size(130, 32);
            openFolder.Click += delegate { OpenDataFolder(); };
            dataGroup.Controls.Add(openFolder);
        }

        private void BuildHotkeyPage(TabPage page, string[] quickHotkeys, bool moveToTopOnPaste, out CheckBox moveToTop)
        {
            Label title = new Label();
            title.Text = "给最新的 9 条记录各配一个热键，按下后直接粘贴对应那条（不弹面板）";
            title.Location = new Point(20, 18);
            title.Size = new Size(580, 22);
            page.Controls.Add(title);

            Label hint = new Label();
            hint.Text = "点进输入框后直接按键；按下 Ctrl / Shift / Alt / Win 时会自动显示，再按主键完成";
            hint.ForeColor = Color.Gray;
            hint.Location = new Point(20, 42);
            hint.Size = new Size(580, 20);
            page.Controls.Add(hint);

            string[] normalized = QuickPasteHotkeys.Normalize(quickHotkeys);

            for (int i = 0; i < normalized.Length; i++)
            {
                Label label = new Label();
                label.Text = "第 " + (i + 1) + " 条";
                label.Location = new Point(30, 78 + i * 32 + 3);
                label.Size = new Size(56, 22);
                page.Controls.Add(label);

                HotkeyTextBox box = new HotkeyTextBox();
                box.Location = new Point(92, 78 + i * 32);
                box.Size = new Size(200, 25);
                box.SetHotkey(normalized[i]);
                page.Controls.Add(box);

                _quickHotkeys[i] = box;
            }

            moveToTop = new CheckBox();
            moveToTop.Text = "粘贴时将剪切内容移动到列表顶部";
            moveToTop.Checked = moveToTopOnPaste;
            moveToTop.Location = new Point(30, 78 + normalized.Length * 32 + 14);
            moveToTop.Size = new Size(420, 24);
            page.Controls.Add(moveToTop);

            Label moveHint = new Label();
            moveHint.Text = "默认不勾选：粘贴后记录留在原来的位置。";
            moveHint.ForeColor = Color.Gray;
            moveHint.Location = new Point(50, 78 + normalized.Length * 32 + 40);
            moveHint.Size = new Size(420, 20);
            page.Controls.Add(moveHint);
        }

        private void BuildAboutPage(TabPage page)
        {
            TextBox about = new TextBox();
            about.Multiline = true;
            about.ReadOnly = true;
            about.ScrollBars = ScrollBars.Vertical;
            about.BorderStyle = BorderStyle.FixedSingle;
            about.BackColor = SystemColors.Window;
            about.Font = new Font("Microsoft YaHei UI", 9.5F);
            about.Location = new Point(14, 14);
            about.Size = new Size(590, 286);
            string text = ReadDoc("about.md", "About.md");
            // TextBox 只认 \r\n；顺便把 markdown 的标记去掉，看着像正经的说明文字。
            about.Text = text == null
                ? "找不到 about.md，可能没跟程序放在同一个目录。"
                : ToPlainText(text);
            about.SelectionStart = 0;
            page.Controls.Add(about);

            LinkLabel contact = new LinkLabel();
            contact.Text = "联系作者：realfage@gmail.com";
            contact.Location = new Point(14, 312);
            contact.Size = new Size(320, 22);
            contact.LinkClicked += delegate { OpenContact(); };
            page.Controls.Add(contact);

            Button help = new Button();
            help.Text = "帮助";
            help.Location = new Point(14, 344);
            help.Size = new Size(110, 32);
            help.Click += delegate { OpenHelp(); };
            page.Controls.Add(help);
        }

        private void Confirm()
        {
            HotkeyConfig parsed;
            if (!HotkeyConfig.TryParse(HotkeyValue, out parsed))
            {
                MessageBox.Show(this, "呼出热键还没按完整，请点进输入框重新按一次组合键。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SelectPage(_generalPage);
                _hotkey.Focus();
                return;
            }

            Dictionary<string, int> seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _quickHotkeys.Length; i++)
            {
                string value = _quickHotkeys[i].Text.Trim();
                if (!HotkeyConfig.TryParse(value, out parsed))
                {
                    MessageBox.Show(this, "第 " + (i + 1) + " 条的热键还没按完整，请重新按一次组合键。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    SelectPage(_hotkeyPage);
                    _quickHotkeys[i].Focus();
                    return;
                }

                int first;
                if (seen.TryGetValue(value, out first))
                {
                    MessageBox.Show(this, "第 " + first + " 条和第 " + (i + 1) + " 条用了同一个热键（" + value + "），换一个吧。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    SelectPage(_hotkeyPage);
                    _quickHotkeys[i].Focus();
                    return;
                }
                seen[value] = i + 1;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void SelectPage(TabPage page)
        {
            Control parent = page.Parent;
            TabControl tabs = parent as TabControl;
            if (tabs != null)
            {
                tabs.SelectedTab = page;
            }
        }

        private void OpenContact()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("mailto:realfage@gmail.com") { UseShellExecute = true });
                return;
            }
            catch (Exception)
            {
            }

            try
            {
                Clipboard.SetText("realfage@gmail.com");
                MessageBox.Show(this, "没能调起邮件程序，邮箱已复制到剪贴板：realfage@gmail.com", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception)
            {
            }
        }

        private void OpenHelp()
        {
            string path = FindDoc("README.md", "readme.md", "Readme.md");
            if (path == null)
            {
                MessageBox.Show(this, "找不到 README.md，它应该和程序放在同一个目录。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开 README.md 失败：" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>about.md 是 markdown，直接塞进 TextBox 会满屏 # 和 -，这里做最轻量的清理。</summary>
        private static string ToPlainText(string markdown)
        {
            string[] lines = markdown.Replace("\r\n", "\n").Split('\n');
            StringBuilder builder = new StringBuilder();
            foreach (string raw in lines)
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("## ", StringComparison.Ordinal))
                {
                    if (builder.Length > 0)
                    {
                        builder.AppendLine();
                    }
                    line = line.Substring(3);
                }
                else if (line.StartsWith("# ", StringComparison.Ordinal))
                {
                    line = line.Substring(2);
                }
                else if (line.StartsWith("- ", StringComparison.Ordinal))
                {
                    line = "· " + line.Substring(2);
                }
                builder.AppendLine(line);
            }
            return builder.ToString();
        }

        private static string FindDoc(params string[] names)
        {
            foreach (string name in names)
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
                if (File.Exists(path))
                {
                    return path;
                }
            }
            return null;
        }

        private static string ReadDoc(params string[] names)
        {
            string path = FindDoc(names);
            if (path == null)
            {
                return null;
            }
            try
            {
                return File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void Raise(EventHandler handler)
        {
            if (handler != null)
            {
                handler(null, EventArgs.Empty);
            }
        }

        private void OpenDataFolder()
        {
            try
            {
                Directory.CreateDirectory(AppSettings.DataDirectory);
                System.Diagnostics.Process.Start("explorer.exe", AppSettings.DataDirectory);
            }
            catch (Exception)
            {
            }
        }
    }
}
