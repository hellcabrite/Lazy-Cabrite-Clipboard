using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using JqbClipboard.Core;

namespace JqbClipboard
{
    /// <summary>历史面板：搜索框 + 列表 + 状态栏，全部键盘可操作。</summary>
    internal sealed class HistoryForm : Form
    {
        private static readonly Color PanelBack = Color.FromArgb(24, 24, 24);
        private static readonly Color SearchBack = Color.FromArgb(36, 36, 36);
        private static readonly Color SelectedBack = Color.FromArgb(38, 74, 116);
        private static readonly Color Accent = Color.FromArgb(64, 140, 240);
        private static readonly Color PrimaryText = Color.FromArgb(236, 236, 236);
        private static readonly Color SecondaryText = Color.FromArgb(148, 148, 148);
        private static readonly Color SlotText = Color.FromArgb(112, 112, 112);

        private readonly HistoryStore _store;
        private readonly Action<ClipItem> _onActivate;

        private readonly Panel _searchHost;
        private readonly TextBox _search;
        private readonly ListBox _list;
        private readonly Label _status;

        private readonly Font _titleFont;
        private readonly Font _subFont;
        private readonly Font _searchFont;
        private readonly Font _slotFont;

        private readonly List<ClipItem> _view = new List<ClipItem>();
        private bool _suppressFilter;

        /// <summary>状态栏里那句「1-9 = 什么」，由主程序按实际注册成功的组合键设置。</summary>
        public string QuickPasteHint { get; set; }

        public HistoryForm(HistoryStore store, Action<ClipItem> onActivate)
        {
            QuickPasteHint = "1-9 = 快捷粘贴";
            if (store == null)
            {
                throw new ArgumentNullException("store");
            }
            _store = store;
            _onActivate = onActivate;

            _titleFont = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
            _subFont = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            _searchFont = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular, GraphicsUnit.Point);
            _slotFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point);

            Text = "Jqb 剪贴板历史";
            Icon = AppIcon.Load();
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(580, 460);
            BackColor = PanelBack;
            Padding = new Padding(1);
            KeyPreview = true;
            DoubleBuffered = true;

            _status = new Label();
            _status.Dock = DockStyle.Bottom;
            _status.Height = 28;
            _status.BackColor = Color.FromArgb(30, 30, 30);
            _status.ForeColor = SecondaryText;
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.Padding = new Padding(12, 0, 12, 0);
            _status.Font = _subFont;
            _status.Text = BuildStatusText();

            _searchHost = new Panel();
            _searchHost.Dock = DockStyle.Top;
            _searchHost.Height = 48;
            _searchHost.BackColor = SearchBack;
            _searchHost.Padding = new Padding(12, 10, 12, 10);

            _search = new TextBox();
            _search.Dock = DockStyle.Fill;
            _search.BorderStyle = BorderStyle.None;
            _search.BackColor = SearchBack;
            _search.ForeColor = PrimaryText;
            _search.Font = _searchFont;
            _search.TextChanged += delegate
            {
                if (!_suppressFilter)
                {
                    ApplyFilter();
                }
            };
            _searchHost.Controls.Add(_search);

            _list = new ListBox();
            _list.Dock = DockStyle.Fill;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = PanelBack;
            _list.ForeColor = PrimaryText;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 46;
            _list.IntegralHeight = false;
            _list.HorizontalScrollbar = false;
            _list.DrawItem += DrawItemHandler;
            _list.DoubleClick += delegate { ActivateSelected(); };
            _list.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right)
                {
                    PinSelected();
                }
            };

            Controls.Add(_list);
            Controls.Add(_searchHost);
            Controls.Add(_status);

            Deactivate += delegate { HidePanel(); };
        }

        public bool HasSelection
        {
            get { return _list.SelectedIndex >= 0 && _list.SelectedIndex < _view.Count; }
        }

        public ClipItem SelectedItem
        {
            get
            {
                if (!HasSelection)
                {
                    return null;
                }
                return _view[_list.SelectedIndex];
            }
        }

        /// <summary>呼出面板：清空搜索、重新加载、居中显示并把焦点放到搜索框。</summary>
        public void ShowPanel()
        {
            _suppressFilter = true;
            _search.Text = string.Empty;
            _suppressFilter = false;
            RefreshView();

            Screen screen = Screen.FromPoint(Cursor.Position);
            Rectangle area = screen.WorkingArea;
            Point cursor = Cursor.Position;
            PlacementPoint placement = PanelPlacement.Place(
                cursor.X, cursor.Y,
                Width, Height,
                area.Left, area.Top, area.Width, area.Height,
                PanelPlacement.DefaultOffset);
            Location = new Point(placement.X, placement.Y);

            Show();
            Activate();
            _search.Focus();
            SelectIndex(_view.Count > 0 ? 0 : -1);
            UpdateStatus();
        }

        public void HidePanel()
        {
            if (Visible)
            {
                Hide();
            }
        }

        public void RefreshView()
        {
            string keepId = SelectedItem != null ? SelectedItem.Id : null;
            int keepIndex = _list.SelectedIndex;

            _view.Clear();
            _view.AddRange(_store.Search(_search.Text));

            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (ClipItem item in _view)
            {
                _list.Items.Add(item);
            }
            _list.EndUpdate();

            int index = -1;
            if (keepId != null)
            {
                for (int i = 0; i < _view.Count; i++)
                {
                    if (_view[i].Id == keepId)
                    {
                        index = i;
                        break;
                    }
                }
            }
            if (index < 0 && keepIndex >= 0 && keepIndex < _view.Count)
            {
                index = keepIndex;
            }
            if (index < 0 && _view.Count > 0)
            {
                index = 0;
            }
            SelectIndex(index);
            UpdateStatus();
        }

        private void ApplyFilter()
        {
            RefreshView();
        }

        private void UpdateStatus()
        {
            _status.Text = BuildStatusText();
        }

        private string BuildStatusText()
        {
            string baseText = "Enter 粘贴 · Del 删除 · Ctrl+P 置顶 · Esc 关闭 · " + QuickPasteHint;
            string count = _view.Count == _store.Count
                ? "共 " + _store.Count + " 条"
                : "显示 " + _view.Count + " 条 / 共 " + _store.Count + " 条";
            return baseText + "        " + count;
        }

        private void SelectIndex(int index)
        {
            if (_view.Count == 0)
            {
                _list.SelectedIndex = -1;
                return;
            }
            if (index < 0)
            {
                index = 0;
            }
            if (index >= _view.Count)
            {
                index = _view.Count - 1;
            }
            _list.SelectedIndex = index;
        }

        private void MoveSelection(int delta)
        {
            if (_view.Count == 0)
            {
                return;
            }
            int next = _list.SelectedIndex + delta;
            if (next < 0)
            {
                next = _view.Count - 1;
            }
            if (next >= _view.Count)
            {
                next = 0;
            }
            _list.SelectedIndex = next;
        }

        private void ActivateSelected()
        {
            ClipItem item = SelectedItem;
            if (item == null)
            {
                return;
            }

            // 先让粘贴流程把焦点切回原窗口，再隐藏面板；
            // 顺序反了会让本进程失去前台权限，导致 Ctrl+V 落到别的窗口。
            try
            {
                if (_onActivate != null)
                {
                    _onActivate(item);
                }
            }
            finally
            {
                HidePanel();
            }
        }

        private void DeleteSelected()
        {
            ClipItem item = SelectedItem;
            if (item == null)
            {
                return;
            }
            _store.Remove(item.Id);
            RefreshView();
        }

        private void PinSelected()
        {
            ClipItem item = SelectedItem;
            if (item == null)
            {
                return;
            }
            _store.TogglePin(item.Id);
            RefreshView();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Up:
                    MoveSelection(-1);
                    return true;
                case Keys.Down:
                    MoveSelection(1);
                    return true;
                case Keys.Enter:
                    ActivateSelected();
                    return true;
                case Keys.Escape:
                    HidePanel();
                    return true;
                case Keys.Delete:
                    DeleteSelected();
                    return true;
                case Keys.Control | Keys.P:
                    PinSelected();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void DrawItemHandler(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _view.Count)
            {
                return;
            }

            ClipItem item = _view[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            using (SolidBrush background = new SolidBrush(selected ? SelectedBack : PanelBack))
            {
                e.Graphics.FillRectangle(background, e.Bounds);
            }

            Rectangle titleRect = new Rectangle(e.Bounds.X + 28, e.Bounds.Y + 6, e.Bounds.Width - 40, 22);
            Rectangle subRect = new Rectangle(e.Bounds.X + 28, e.Bounds.Y + 26, e.Bounds.Width - 40, 18);
            const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

            // 前 9 条在左边空白处标上序号，对应 Shift+Alt+1~9 的快捷粘贴。
            int slot = QuickSlotOf(item);
            if (slot > 0)
            {
                Rectangle slotRect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 5, 16, 20);
                TextRenderer.DrawText(
                    e.Graphics,
                    slot.ToString(),
                    _slotFont,
                    slotRect,
                    selected ? PrimaryText : SlotText,
                    TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }

            TextRenderer.DrawText(e.Graphics, item.Preview, _titleFont, titleRect, PrimaryText, flags);

            string sub = RelativeTime(item.CreatedUtc);
            if (item.Pinned)
            {
                sub = "★ 已置顶 · " + sub;
            }
            TextRenderer.DrawText(e.Graphics, sub, _subFont, subRect, SecondaryText, flags);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(Accent) { Width = 1 })
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        /// <summary>
        /// 这条记录排在整份历史的第几位；只有前 9 位返回 1~9（对应快捷粘贴槽位），其余返回 0。
        /// 用整份历史而不是过滤后的视图，搜索结果里标的号才和真正会粘出去的那条一致。
        /// </summary>
        private int QuickSlotOf(ClipItem item)
        {
            IList<ClipItem> all = _store.Items;
            for (int i = 0; i < all.Count && i < QuickPasteHotkeys.Count; i++)
            {
                if (ReferenceEquals(all[i], item))
                {
                    return i + 1;
                }
            }
            return 0;
        }

        private static string RelativeTime(DateTime createdUtc)
        {
            TimeSpan span = DateTime.UtcNow - createdUtc;
            if (span.TotalSeconds < 5)
            {
                return "刚刚";
            }
            if (span.TotalSeconds < 60)
            {
                return (int)span.TotalSeconds + " 秒前";
            }
            if (span.TotalMinutes < 60)
            {
                return (int)span.TotalMinutes + " 分钟前";
            }
            if (span.TotalHours < 24)
            {
                return (int)span.TotalHours + " 小时前";
            }
            if (span.TotalDays < 7)
            {
                return (int)span.TotalDays + " 天前";
            }
            return createdUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _subFont.Dispose();
                _searchFont.Dispose();
                _slotFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
