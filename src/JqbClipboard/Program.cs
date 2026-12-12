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

        /// <summary>提权重启时带上的命令行标记，用于避免重复自提权。</summary>
        internal const string ElevatedArgument = "--elevated";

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

            // 权限低于目标程序时注入按键会被 UIPI 拒绝，启动阶段就补齐权限。
            // --elevated 是提权重启时带上的标记，避免子进程再拉子进程。
            // JQB_NO_ELEVATE=1 可跳过自提权（调试或已知只用普通程序时）。
            bool elevatedLaunch = HasArgument(args, ElevatedArgument);
            if (!elevatedLaunch
                && !SecurityHelper.IsElevated()
                && Environment.GetEnvironmentVariable("JQB_NO_ELEVATE") != "1")
            {
                if (SelfElevator.TryRestartElevated())
                {
                    return 0;
                }
            }

            using (Mutex mutex = new Mutex(false, MutexName))
            {
                // 提权重启时新实例可能比旧实例晚一点退出，给它几秒等旧实例放锁。
                bool owned;
                try
                {
                    owned = mutex.WaitOne(elevatedLaunch ? TimeSpan.FromSeconds(8) : TimeSpan.Zero);
                }
                catch (AbandonedMutexException)
                {
                    owned = true;
                }

                if (!owned)
                {
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (TrayApp app = new TrayApp())
                {
                    Application.Run(app);
                }
                mutex.ReleaseMutex();
            }
            return 0;
        }

        private static bool HasArgument(string[] args, string name)
        {
            if (args == null)
            {
                return false;
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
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
