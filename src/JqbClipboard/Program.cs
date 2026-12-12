using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace JqbClipboard
{
    internal static class Program
    {
        private const string MutexName = @"Local\JqbClipboard.SingleInstance";

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                NativeMethods.SetProcessDPIAware();
            }
            catch (Exception)
            {
            }

            bool smoke = args != null && args.Length > 0 && string.Equals(args[0], "--smoke", StringComparison.OrdinalIgnoreCase);
            if (smoke)
            {
                return RunSmokeTest();
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (TrayApp app = new TrayApp())
                {
                    Application.Run(app);
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        /// <summary>
        /// 冒烟测试：真实创建托盘程序与面板，检查热键注册、剪贴板监听、窗口能否显示，
        /// 结果写入 exe 同目录的 smoke.log，成功返回 0。
        /// </summary>
        private static int RunSmokeTest()
        {
            StringBuilder log = new StringBuilder();
            bool ok = false;

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (TrayApp app = new TrayApp(false))
                {
                    log.AppendLine("hotkeyRegistered=" + app.HotkeyRegistered);
                    log.AppendLine("clipboardListening=" + app.ClipboardListening);
                    log.AppendLine("hotkeyError=" + app.HotkeyError);
                    log.AppendLine("integrity=" + SecurityHelper.IntegrityLevelName());
                    log.AppendLine("elevated=" + SecurityHelper.IsElevated());

                    app.ShowPanelForTest();
                    bool visible = app.Panel.Visible;
                    log.AppendLine("panelVisible=" + visible);
                    log.AppendLine("panelTitle=" + app.Panel.Text);
                    log.AppendLine("panelSize=" + app.Panel.Width + "x" + app.Panel.Height);

                    app.Panel.HidePanel();
                    log.AppendLine("panelHidden=" + !app.Panel.Visible);

                    ok = app.HotkeyRegistered && app.ClipboardListening && visible;
                }

                log.AppendLine("result=" + (ok ? "ok" : "fail"));
            }
            catch (Exception ex)
            {
                log.AppendLine("exception=" + ex);
                ok = false;
            }

            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "smoke.log");
                File.WriteAllText(path, log.ToString(), new UTF8Encoding(false));
            }
            catch (Exception)
            {
            }

            return ok ? 0 : 1;
        }
    }
}
