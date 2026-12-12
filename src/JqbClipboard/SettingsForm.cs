using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using JqbClipboard.Core;

namespace JqbClipboard
{
    /// <summary>
    /// 设置面板：容量、热键、粘贴后还原、开机自启，以及备份/还原入口。
    /// 只有在点「确定」后才会被主程序读取，取消不影响当前状态。
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private readonly NumericUpDown _maxItems;
        private readonly TextBox _hotkey;
        private readonly CheckBox _restore;
        private readonly CheckBox _autoStart;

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

        /// <summary>用户点了「备份数据」，具体动作由主程序执行。</summary>
        public event EventHandler BackupRequested;

        /// <summary>用户点了「还原数据」，具体动作由主程序执行。</summary>
        public event EventHandler RestoreRequested;

        public SettingsForm(int maxItems, string hotkey, bool restoreClipboard, bool autoStart)
        {
            Text = "Jqb 剪贴板历史 - 设置";
            Icon = AppIcon.Load();
            Font = new Font("Microsoft YaHei UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(470, 350);

            Label maxLabel = new Label();
            maxLabel.Text = "最多保存条数";
            maxLabel.Location = new Point(20, 24);
            maxLabel.Size = new Size(110, 22);
            Controls.Add(maxLabel);

            _maxItems = new NumericUpDown();
            _maxItems.Minimum = 10;
            _maxItems.Maximum = 2000;
            _maxItems.Increment = 10;
            _maxItems.Value = Math.Max(_maxItems.Minimum, Math.Min(_maxItems.Maximum, maxItems));
            _maxItems.Location = new Point(140, 21);
            _maxItems.Size = new Size(90, 25);
            Controls.Add(_maxItems);

            Label rangeHint = new Label();
            rangeHint.Text = "（10 - 2000）";
            rangeHint.ForeColor = Color.Gray;
            rangeHint.Location = new Point(240, 24);
            rangeHint.Size = new Size(110, 22);
            Controls.Add(rangeHint);

            Label hint = new Label();
            hint.Text = "超出后自动淘汰最旧的未置顶记录，置顶的不受限制";
            hint.ForeColor = Color.Gray;
            hint.Location = new Point(140, 50);
            hint.Size = new Size(310, 20);
            Controls.Add(hint);

            Label hotkeyLabel = new Label();
            hotkeyLabel.Text = "呼出热键";
            hotkeyLabel.Location = new Point(20, 84);
            hotkeyLabel.Size = new Size(110, 22);
            Controls.Add(hotkeyLabel);

            _hotkey = new TextBox();
            _hotkey.Text = hotkey;
            _hotkey.Location = new Point(140, 81);
            _hotkey.Size = new Size(150, 25);
            Controls.Add(_hotkey);

            Label hotkeyHint = new Label();
            hotkeyHint.Text = "如 Ctrl+` 、Ctrl+Shift+V";
            hotkeyHint.ForeColor = Color.Gray;
            hotkeyHint.Location = new Point(140, 110);
            hotkeyHint.Size = new Size(310, 20);
            Controls.Add(hotkeyHint);

            _restore = new CheckBox();
            _restore.Text = "粘贴后还原剪贴板内容";
            _restore.Checked = restoreClipboard;
            _restore.Location = new Point(140, 140);
            _restore.Size = new Size(240, 24);
            Controls.Add(_restore);

            _autoStart = new CheckBox();
            _autoStart.Text = "开机自启";
            _autoStart.Checked = autoStart;
            _autoStart.Location = new Point(140, 170);
            _autoStart.Size = new Size(240, 24);
            Controls.Add(_autoStart);

            GroupBox dataGroup = new GroupBox();
            dataGroup.Text = "数据";
            dataGroup.Location = new Point(20, 200);
            dataGroup.Size = new Size(430, 96);
            Controls.Add(dataGroup);

            Label pathLabel = new Label();
            pathLabel.Text = "位置：" + AppSettings.DataDirectory;
            pathLabel.ForeColor = Color.Gray;
            pathLabel.AutoEllipsis = true;
            pathLabel.Location = new Point(14, 24);
            pathLabel.Size = new Size(400, 20);
            dataGroup.Controls.Add(pathLabel);

            Button backup = new Button();
            backup.Text = "备份数据…";
            backup.Location = new Point(14, 52);
            backup.Size = new Size(120, 30);
            backup.Click += delegate { Raise(BackupRequested); };
            dataGroup.Controls.Add(backup);

            Button restore = new Button();
            restore.Text = "还原数据…";
            restore.Location = new Point(146, 52);
            restore.Size = new Size(120, 30);
            restore.Click += delegate { Raise(RestoreRequested); };
            dataGroup.Controls.Add(restore);

            Button openFolder = new Button();
            openFolder.Text = "打开目录";
            openFolder.Location = new Point(278, 52);
            openFolder.Size = new Size(120, 30);
            openFolder.Click += delegate { OpenDataFolder(); };
            dataGroup.Controls.Add(openFolder);

            Button ok = new Button();
            ok.Text = "确定";
            ok.Location = new Point(260, 306);
            ok.Size = new Size(90, 30);
            ok.DialogResult = DialogResult.None;
            ok.Click += delegate { Confirm(); };
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Location = new Point(360, 306);
            cancel.Size = new Size(90, 30);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void Confirm()
        {
            HotkeyConfig parsed;
            if (!HotkeyConfig.TryParse(HotkeyValue, out parsed))
            {
                MessageBox.Show(this, "热键格式不对，例如：Ctrl+` 或 Ctrl+Shift+V", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _hotkey.Focus();
                _hotkey.SelectAll();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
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
