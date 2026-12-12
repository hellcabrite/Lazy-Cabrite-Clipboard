using System;
using System.Collections.Generic;

namespace JqbClipboard.Core
{
    /// <summary>
    /// 备份文件的读写格式。
    /// 备份写成一个带元信息的外层对象，方便以后加字段；读取时也兼容直接存数组的
    /// 老 history.json，这样用户可以直接还原早期备份。
    /// </summary>
    public class HistoryBundle
    {
        public const string AppName = "JqbClipboard";
        public const int CurrentVersion = 1;

        public string App { get; set; }
        public int Version { get; set; }
        public DateTime ExportedUtc { get; set; }
        public List<ClipItem> Items { get; set; }

        public HistoryBundle()
        {
            App = AppName;
            Version = CurrentVersion;
            Items = new List<ClipItem>();
        }

        public static HistoryBundle Create(IEnumerable<ClipItem> items)
        {
            HistoryBundle bundle = new HistoryBundle();
            bundle.ExportedUtc = DateTime.UtcNow;
            if (items != null)
            {
                foreach (ClipItem item in items)
                {
                    if (item != null && !string.IsNullOrEmpty(item.Text))
                    {
                        bundle.Items.Add(item);
                    }
                }
            }
            return bundle;
        }

        public string ToJson()
        {
            return JsonStorage.Serialize(this);
        }

        /// <summary>
        /// 解析备份文件。既支持 {"Items":[...]} 的备份包，也支持裸数组（老 history.json）。
        /// 失败时 error 里给出可以直接展示给用户的原因。
        /// </summary>
        public static bool TryParse(string json, out List<ClipItem> items, out string error)
        {
            items = null;
            error = null;

            if (string.IsNullOrEmpty(json) || json.Trim().Length == 0)
            {
                error = "文件是空的";
                return false;
            }

            string trimmed = json.Trim();
            try
            {
                if (trimmed.StartsWith("[", StringComparison.Ordinal))
                {
                    List<ClipItem> plain = JsonStorage.Deserialize<List<ClipItem>>(trimmed);
                    if (plain == null)
                    {
                        error = "文件不是有效的 JSON 数组";
                        return false;
                    }
                    items = Sanitize(plain);
                    return true;
                }

                HistoryBundle bundle = JsonStorage.Deserialize<HistoryBundle>(trimmed);
                if (bundle == null)
                {
                    error = "文件不是有效的备份";
                    return false;
                }
                if (!string.IsNullOrEmpty(bundle.App) && !string.Equals(bundle.App, AppName, StringComparison.Ordinal))
                {
                    error = "备份来自其它程序：" + bundle.App;
                    return false;
                }
                items = Sanitize(bundle.Items);
                return true;
            }
            catch (Exception ex)
            {
                error = "无法解析备份文件：" + ex.Message;
                return false;
            }
        }

        private static List<ClipItem> Sanitize(IEnumerable<ClipItem> source)
        {
            List<ClipItem> result = new List<ClipItem>();
            if (source == null)
            {
                return result;
            }

            foreach (ClipItem item in source)
            {
                if (item == null || string.IsNullOrEmpty(item.Text))
                {
                    continue;
                }
                if (string.IsNullOrEmpty(item.Id))
                {
                    item.Id = Guid.NewGuid().ToString("N");
                }
                if (item.CreatedUtc == default(DateTime))
                {
                    item.CreatedUtc = DateTime.UtcNow;
                }
                result.Add(item);
            }
            return result;
        }

        /// <summary>备份文件的默认文件名，带上时间便于区分多份备份。</summary>
        public static string SuggestFileName(DateTime now)
        {
            return "JqbClipboard-备份-" + now.ToString("yyyyMMdd-HHmmss") + ".json";
        }
    }
}
