using System;
using System.Text;

namespace JqbClipboard.Core
{
    /// <summary>把日志文本裁剪成“只保留最后 N 行”，避免诊断日志无限增长。</summary>
    public static class LogTrimmer
    {
        public static string TrimToLast(string text, int maxLines)
        {
            if (string.IsNullOrEmpty(text) || maxLines <= 0)
            {
                return string.Empty;
            }

            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');

            int end = lines.Length;
            if (end > 0 && lines[end - 1].Length == 0)
            {
                end--;
            }
            if (end <= 0)
            {
                return string.Empty;
            }

            int start = end - maxLines;
            if (start < 0)
            {
                start = 0;
            }

            StringBuilder builder = new StringBuilder();
            for (int i = start; i < end; i++)
            {
                builder.Append(lines[i]);
                builder.Append("\r\n");
            }
            return builder.ToString();
        }
    }
}
