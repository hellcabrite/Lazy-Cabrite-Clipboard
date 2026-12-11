using System;

namespace JqbClipboard.Core
{
    /// <summary>一条剪贴板历史记录。</summary>
    public class ClipItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public DateTime CreatedUtc { get; set; }
        public bool Pinned { get; set; }

        public ClipItem()
        {
            Id = Guid.NewGuid().ToString("N");
            CreatedUtc = DateTime.UtcNow;
        }

        public ClipItem(string text)
            : this()
        {
            Text = text;
        }

        /// <summary>单行摘要，用于列表显示。</summary>
        public string Preview
        {
            get { return BuildPreview(Text, 160); }
        }

        public static string BuildPreview(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string flat = text.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            while (flat.IndexOf("  ", StringComparison.Ordinal) >= 0)
            {
                flat = flat.Replace("  ", " ");
            }
            flat = flat.Trim();

            if (maxLength > 0 && flat.Length > maxLength)
            {
                flat = flat.Substring(0, maxLength).TrimEnd() + "…";
            }
            return flat;
        }
    }
}
