using System;
using System.Drawing;
using System.Windows.Forms;

namespace JqbClipboard
{
    /// <summary>
    /// 统一的程序图标。优先取 exe 里嵌的 app.ico，取不到时退回系统图标，
    /// 保证窗体标题栏左上角始终有图标，不会出现空白。
    /// </summary>
    internal static class AppIcon
    {
        private static Icon _cached;

        public static Icon Load()
        {
            if (_cached != null)
            {
                return _cached;
            }

            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null)
                {
                    _cached = extracted;
                    return _cached;
                }
            }
            catch (Exception)
            {
            }

            _cached = SystemIcons.Application;
            return _cached;
        }
    }
}
