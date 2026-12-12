using System;
using System.Collections.Generic;
using System.Linq;

namespace JqbClipboard.Core
{
    /// <summary>
    /// 剪贴板历史的内存模型：负责去重、置顶、容量淘汰与搜索。
    /// 不涉及任何 UI 与磁盘 IO，便于单元测试。
    /// 列表顺序：置顶项按时间倒序在前，普通项按时间倒序在后。
    /// </summary>
    public class HistoryStore
    {
        private readonly List<ClipItem> _items = new List<ClipItem>();

        public int MaxItems { get; set; }

        public int Count
        {
            get { return _items.Count; }
        }

        public IList<ClipItem> Items
        {
            get { return _items.AsReadOnly(); }
        }

        public event EventHandler Changed;

        public HistoryStore()
            : this(200)
        {
        }

        public HistoryStore(int maxItems)
        {
            MaxItems = maxItems < 1 ? 1 : maxItems;
        }

        /// <summary>加入一条文本；空内容返回 null。已存在的内容会被提升到顶部并刷新时间。</summary>
        public ClipItem Add(string text)
        {
            if (text == null)
            {
                return null;
            }

            string normalized = text.Trim();
            if (normalized.Length == 0)
            {
                return null;
            }

            ClipItem existing = _items.FirstOrDefault(delegate(ClipItem it) { return string.Equals(it.Text, normalized, StringComparison.Ordinal); });
            if (existing != null)
            {
                _items.Remove(existing);
                existing.CreatedUtc = DateTime.UtcNow;
                InsertOrdered(existing);
                RaiseChanged();
                return existing;
            }

            ClipItem item = new ClipItem(normalized);
            InsertOrdered(item);
            TrimToLimit();
            RaiseChanged();
            return item;
        }

        public bool Remove(string id)
        {
            ClipItem item = Find(id);
            if (item == null)
            {
                return false;
            }
            _items.Remove(item);
            RaiseChanged();
            return true;
        }

        /// <summary>切换置顶状态；置顶的项会移动到置顶区顶部。</summary>
        public ClipItem TogglePin(string id)
        {
            ClipItem item = Find(id);
            if (item == null)
            {
                return null;
            }
            item.Pinned = !item.Pinned;
            _items.Remove(item);
            if (item.Pinned)
            {
                _items.Insert(0, item);
            }
            else
            {
                InsertOrdered(item);
                TrimToLimit();
            }
            RaiseChanged();
            return item;
        }

        public int ClearUnpinned()
        {
            int removed = _items.RemoveAll(delegate(ClipItem it) { return !it.Pinned; });
            if (removed > 0)
            {
                RaiseChanged();
            }
            return removed;
        }

        /// <summary>清空全部历史（含置顶项），返回删除条数。</summary>
        public int Clear()
        {
            int removed = _items.Count;
            if (removed > 0)
            {
                _items.Clear();
                RaiseChanged();
            }
            return removed;
        }

        /// <summary>按显示顺序取第 index 条（0 起），越界返回 null。</summary>
        public ClipItem ItemAt(int index)
        {
            if (index < 0 || index >= _items.Count)
            {
                return null;
            }
            return _items[index];
        }

        /// <summary>
        /// 把一条记录提到自己所在分区的最前面（置顶的仍在置顶区，普通的在普通区顶部），并刷新时间。
        /// 「粘贴后置顶」功能用得到。
        /// </summary>
        public bool MoveToTop(string id)
        {
            ClipItem item = Find(id);
            if (item == null)
            {
                return false;
            }
            _items.Remove(item);
            item.CreatedUtc = DateTime.UtcNow;
            InsertOrdered(item);
            RaiseChanged();
            return true;
        }

        /// <summary>按内容子串过滤（不区分大小写）；空查询返回全部。</summary>
        public List<ClipItem> Search(string query)
        {
            if (string.IsNullOrEmpty(query) || query.Trim().Length == 0)
            {
                return new List<ClipItem>(_items);
            }

            string q = query.Trim();
            return _items.Where(delegate(ClipItem it) { return it.Text != null && it.Text.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0; }).ToList();
        }

        /// <summary>超出容量时从最旧的普通项开始淘汰；置顶项永不淘汰。</summary>
        public int TrimToLimit()
        {
            int removed = 0;
            while (_items.Count > MaxItems)
            {
                int index = LastUnpinnedIndex();
                if (index < 0)
                {
                    break;
                }
                _items.RemoveAt(index);
                removed++;
            }
            return removed;
        }

        /// <summary>用外部数据整体替换历史（用于从磁盘加载）。</summary>
        public void ReplaceAll(IEnumerable<ClipItem> items)
        {
            _items.Clear();
            if (items != null)
            {
                foreach (ClipItem it in items)
                {
                    if (it == null || string.IsNullOrEmpty(it.Text))
                    {
                        continue;
                    }
                    if (string.IsNullOrEmpty(it.Id))
                    {
                        it.Id = Guid.NewGuid().ToString("N");
                    }
                    if (it.CreatedUtc == default(DateTime))
                    {
                        it.CreatedUtc = DateTime.UtcNow;
                    }
                    _items.Add(it);
                }
            }

            _items.Sort(delegate(ClipItem a, ClipItem b)
            {
                if (a.Pinned != b.Pinned)
                {
                    return a.Pinned ? -1 : 1;
                }
                return b.CreatedUtc.CompareTo(a.CreatedUtc);
            });

            TrimToLimit();
            RaiseChanged();
        }

        public ClipItem Find(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            return _items.FirstOrDefault(delegate(ClipItem it) { return it.Id == id; });
        }

        private void InsertOrdered(ClipItem item)
        {
            if (item.Pinned)
            {
                _items.Insert(0, item);
                return;
            }
            _items.Insert(FirstUnpinnedIndex(), item);
        }

        private int FirstUnpinnedIndex()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].Pinned)
                {
                    return i;
                }
            }
            return _items.Count;
        }

        private int LastUnpinnedIndex()
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (!_items[i].Pinned)
                {
                    return i;
                }
            }
            return -1;
        }

        private void RaiseChanged()
        {
            EventHandler handler = Changed;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
