using System;

namespace JqbClipboard.Core
{
    /// <summary>
    /// 选择数据目录：优先用户配置目录；不可写时（例如受限权限运行）
    /// 回退到程序所在目录下的 data 子目录，保证设置与历史仍能保存。
    /// </summary>
    public static class StoragePathResolver
    {
        public static string Resolve(string preferredDirectory, string fallbackDirectory, Func<string, bool> canWrite)
        {
            if (string.IsNullOrEmpty(preferredDirectory))
            {
                return fallbackDirectory;
            }

            bool writable = false;
            try
            {
                writable = canWrite != null && canWrite(preferredDirectory);
            }
            catch (Exception)
            {
                writable = false;
            }

            return writable ? preferredDirectory : fallbackDirectory;
        }
    }
}
