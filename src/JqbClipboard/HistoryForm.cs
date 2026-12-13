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
        private static readonly Color GripText = Color.FromArgb(96, 96, 96);

        private const int DefaultWidth = 360;
        private const int RowHeight = 32;
        private const int VisibleRows = 10;
        private const int SearchHeight = 44;
        private const int StatusHeight = 26;
        private const int MinWidth = 240;
        private const int MinHeight = 160;
        private const int MaxWidth = 1200;
        private const int MaxHeight = 1600;
        private const int GripSize = 18;

        private readonly HistoryStore _store;
        private readonly Action<ClipItem> _onActivate;

        private readonly Panel _searchHost;
        private readonly TextBox _search;
        private readonly ListBox _list;
        private readonly Panel _statusHost;
        private readonly Label _status;
        private readonly Label _statusRight;
        private readonly Panel _grip;

        private readonly Font _titleFont;
        private readonly Font _subFont;
        private readonly Font _searchFont;
        private readonly Font _slotFont;
        private readonly Font _statusFont;

        private readonly List<ClipItem> _view = new List<ClipItem>();
        private bool _suppressFilter;

        private bool _gripDragging;
        private Point _gripStart;
        private Size _gripStartSize;

        private const string SearchPlaceholder = "搜索剪切板历史";
        private static readonly Color PlaceholderText = Color.FromArgb(120, 120, 120);

        /// <summary>用户拖右下角改完大小后触发，供主程序保存尺寸。</summary>
        public event EventHandler PanelSizeCommitted;

        public HistoryForm(HistoryStore store, Action<ClipItem> onActivate)
        {
            if (store == null)
            {
                throw new ArgumentNullException("store");
            }
            _store = store;
            _onActivate = onActivate;

            _titleFont = new Font("Verdana", 9.75F, FontStyle.Regular, GraphicsUnit.Point);
            _subFont = new Font("Verdana", 7.5F, FontStyle.Regular, GraphicsUnit.Point);
            // 搜索框文字按像素给字号：11px。Verdana 11px 约等于 8.25pt。
            _searchFont = new Font("Verdana", 11F, FontStyle.Regular, GraphicsUnit.Pixel);
            _slotFont = new Font("Verdana", 7.5F, FontStyle.Regular, GraphicsUnit.Point);
            // 状态栏的英文和数字用 Tahoma（中文会自动回退到中文字体）。
            _statusFont = new Font("Tahoma", 7.5F, FontStyle.Regular, GraphicsUnit.Point);

            Text = "Jqb 剪贴板历史";
            Icon = AppIcon.Load();
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(DefaultWidth, DefaultHeight);
            MinimumSize = new Size(MinWidth, MinHeight);
            MaximumSize = new Size(MaxWidth, MaxHeight);
            BackColor = PanelBack;
            Padding = new Padding(1);
            KeyPreview = true;
            DoubleBuffered = true;

            _statusHost = new Panel();
            _statusHost.Dock = DockStyle.Bottom;
            _statusHost.Height = StatusHeight;
            _statusHost.BackColor = Color.FromArgb(30, 30, 30);

            _status = new Label();
            _status.Dock = DockStyle.Fill;
            _status.BackColor = Color.FromArgb(30, 30, 30);
            _status.ForeColor = SecondaryText;
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.Padding = new Padding(12, 0, 12, 0);
            _status.Font = _statusFont;
            _status.Text = BuildStatusText();
            _statusHost.Controls.Add(_status);

            _statusRight = new Label();
            _statusRight.AutoSize = true;
            _statusRight.BackColor = Color.FromArgb(30, 30, 30);
            _statusRight.ForeColor = SecondaryText;
            _statusRight.TextAlign = ContentAlignment.MiddleRight;
            _statusRight.Font = _statusFont;
            _statusHost.Controls.Add(_statusRight);
            _statusRight.BringToFront();

            _searchHost = new Panel();
            _searchHost.Dock = DockStyle.Top;
            _searchHost.Height = SearchHeight;
            _searchHost.BackColor = SearchBack;
            _searchHost.Padding = new Padding(12, 9, 12, 9);

            SearchBox search = new SearchBox();
            _search = search;
            search.PlaceholderText = SearchPlaceholder;
            search.PlaceholderColor = PlaceholderText;
            search.IconColor = PlaceholderText;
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
            _list.ItemHeight = RowHeight;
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
            Controls.Add(_statusHost);

            // 无边框窗口没有系统缩放边，右下角给一个抓手，用户自己拉宽拉高。
            _grip = new Panel();
            _grip.Size = new Size(GripSize, GripSize);
            _grip.BackColor = Color.FromArgb(30, 30, 30);
            _grip.Cursor = Cursors.SizeNWSE;
            _grip.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _grip.Location = new Point(Width - GripSize - 1, Height - GripSize - 1);
            _grip.Paint += DrawGripHandler;
            _grip.MouseDown += GripMouseDown;
            _grip.MouseMove += GripMouseMove;
            _grip.MouseUp += GripMouseUp;
            Controls.Add(_grip);
            _grip.BringToFront();

            _statusHost.Resize += delegate { LayoutStatusRight(); };
            Resize += delegate
            {
                LayoutStatusRight();
                UpdateStatus();
            };

            Deactivate += delegate { HidePanel(); };
        }

        private static int DefaultHeight
        {
            get { return SearchHeight + RowHeight * VisibleRows + StatusHeight + 2; }
        }

        /// <summary>恢复上次的窗口大小；宽高为 0 时用默认值（宽 360，高够显示 10 条）。</summary>
        public void ApplyPanelSize(int width, int height)
        {
            int w = width >= MinWidth && width <= MaxWidth ? width : DefaultWidth;
            int h = height >= MinHeight && height <= MaxHeight ? height : DefaultHeight;
            Size = new Size(w, h);
            _grip.Location = new Point(Width - GripSize - 1, Height - GripSize - 1);
            LayoutStatusRight();
            UpdateStatus();
        }

        private void LayoutStatusRight()
        {
            if (_statusHost == null || _statusRight == null)
            {
                return;
            }
            _statusRight.Location = new Point(
                _statusHost.ClientSize.Width - _statusRight.Width - GripSize - 3,
                (_statusHost.ClientSize.Height - _statusRight.Height) / 2);
        }

        private void GripMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            _gripDragging = true;
            _gripStart = Cursor.Position;
            _gripStartSize = Size;
            _grip.Capture = true;
        }

        private void GripMouseMove(object sender, MouseEventArgs e)
        {
            if (!_gripDragging)
            {
                return;
            }
            Point now = Cursor.Position;
            int w = _gripStartSize.Width + (now.X - _gripStart.X);
            int h = _gripStartSize.Height + (now.Y - _gripStart.Y);
            w = Math.Max(MinWidth, Math.Min(MaxWidth, w));
            h = Math.Max(MinHeight, Math.Min(MaxHeight, h));
            Size = new Size(w, h);
        }

        private void GripMouseUp(object sender, MouseEventArgs e)
        {
            if (!_gripDragging)
            {
                return;
            }
            _gripDragging = false;
            _grip.Capture = false;
            EventHandler handler = PanelSizeCommitted;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void DrawGripHandler(object sender, PaintEventArgs e)
        {
            using (Pen pen = new Pen(GripText) { Width = 1 })
            {
                int s = _grip.Width;
                for (int i = 4; i < s - 2; i += 5)
                {
                    e.Graphics.DrawLine(pen, s - i, s - 3, s - 3, s - i);
                }
            }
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
            _statusRight.Text = CountText();
            LayoutStatusRight();
            _status.Text = BuildStatusText();
        }

        private const string StatusFull = "Enter 粘贴 · Del 删除 · Ctrl+P 置顶 · Esc 关闭";
        private const string StatusBrief = "Enter 粘贴 · Del 删除 · Esc 关闭";

        private string BuildStatusText()
        {
            if (_statusHost == null || _statusRight == null)
            {
                return StatusFull;
            }
            // 状态栏左边 12px 内边距，右边要给条数和右下角抓手让位。
            int available = _statusHost.ClientSize.Width - _statusRight.Width - GripSize - 3 - 24;
            if (available <= 0)
            {
                return StatusFull;
            }
            int needed = TextRenderer.MeasureText(StatusFull, _statusFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            return needed <= available ? StatusFull : StatusBrief;
        }

        private string CountText()
        {
            if (_view.Count == _store.Count)
            {
                return "共 " + _store.Count + " 条";
            }
            return _view.Count + " / " + _store.Count + " 条";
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

            Rectangle titleRect = new Rectangle(e.Bounds.X + 26, e.Bounds.Y + 2, e.Bounds.Width - 38, 17);
            Rectangle subRect = new Rectangle(e.Bounds.X + 26, e.Bounds.Y + 18, e.Bounds.Width - 38, 13);
            const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

            // 前 9 条在左边空白处标上序号，对应 Shift+Alt+1~9 的快捷粘贴。
            int slot = QuickSlotOf(item);
            if (slot > 0)
            {
                Rectangle slotRect = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + 2, 16, 17);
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
                return "just now";
            }
            if (span.TotalSeconds < 60)
            {
                int seconds = (int)span.TotalSeconds;
                return seconds + (seconds == 1 ? " second ago" : " seconds ago");
            }
            if (span.TotalMinutes < 60)
            {
                int minutes = (int)span.TotalMinutes;
                return minutes + (minutes == 1 ? " minute ago" : " minutes ago");
            }
            if (span.TotalHours < 24)
            {
                int hours = (int)span.TotalHours;
                return hours + (hours == 1 ? " hour ago" : " hours ago");
            }
            if (span.TotalDays < 7)
            {
                int days = (int)span.TotalDays;
                return days + (days == 1 ? " day ago" : " days ago");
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
                _statusFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// 搜索框：为空时在光标左侧画一个灰色放大镜，后面跟浅灰提示文字。
        /// 提示画在编辑框自己的 WM_PAINT 里，放在外面的面板上会被编辑框盖住。
        /// </summary>
        private sealed class SearchBox : TextBox
        {
            private const int WmPaint = 0x000F;
            private const int EmSetMargins = 0xD3;
            private const int EcLeftMargin = 0x0001;
            private const int IconGutter = 20;

            public string PlaceholderText { get; set; }
            public Color PlaceholderColor { get; set; }
            public Color IconColor { get; set; }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                // 给放大镜留出 20px 左边距，键入的文字和光标都从图标右边开始。
                NativeMethods.SendMessage(Handle, EmSetMargins, (IntPtr)EcLeftMargin, (IntPtr)IconGutter);
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == WmPaint && Text.Length == 0 && !string.IsNullOrEmpty(PlaceholderText))
                {
                    using (Graphics g = Graphics.FromHwnd(Handle))
                    {
                        DrawMagnifier(g);
                        TextRenderer.DrawText(
                            g,
                            PlaceholderText,
                            Font,
                            new Point(IconGutter, (ClientSize.Height - Font.Height) / 2),
                            PlaceholderColor,
                            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    }
                }
            }

            private void DrawMagnifier(Graphics g)
            {
                SmoothingMode previous = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int cy = ClientSize.Height / 2;
                using (Pen pen = new Pen(IconColor, 1.4f))
                {
                    g.DrawEllipse(pen, 3.5f, cy - 5.5f, 7f, 7f);
                    g.DrawLine(pen, 9.5f, cy + 0.5f, 12.5f, cy + 3.5f);
                }
                g.SmoothingMode = previous;
            }
        }
    }
}
