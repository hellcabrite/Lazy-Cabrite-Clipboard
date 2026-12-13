using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JqbSetup
{
    /// <summary>
    /// 懒蜥蜴剪切板 Jqb 的安装程序。把自己内嵌的程序文件解包到
    /// %LOCALAPPDATA%\JqbClipboard\app，建快捷方式，然后启动主程序。
    /// 支持 /silent 静默安装、/uninstall 卸载。
    /// </summary>
    internal static class Program
    {
        internal const string AppTitle = "懒蜥蜴剪切板";
        internal const string AppExe = "JqbClipboard.exe";
        internal const string AppDirName = "JqbClipboard";
        internal const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string RunValueName = "JqbClipboard";

        internal static string InstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppDirName,
                    "app");
            }
        }

        internal static string DataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    AppDirName);
            }
        }

        internal static string LogPath
        {
            get { return Path.Combine(Path.GetTempPath(), "JqbSetup.log"); }
        }

        /// <summary>静默安装看不到弹窗，错误写进日志便于排查。</summary>
        internal static void Log(string message)
        {
            try
            {
                File.AppendAllText(LogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine,
                    Encoding.UTF8);
            }
            catch (Exception)
            {
            }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            bool silent = HasArg(args, "/silent") || HasArg(args, "-silent");
            bool uninstall = HasArg(args, "/uninstall") || HasArg(args, "-uninstall");

            Log("start silent=" + silent + " uninstall=" + uninstall + " elevated=" + IsElevated());

            if (silent)
            {
                Environment.Exit(uninstall ? Installer.Uninstall(true) : Installer.Install(true));
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(uninstall));
        }

        private static bool HasArg(string[] args, string value)
        {
            foreach (string arg in args)
            {
                if (string.Equals(arg, value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsElevated()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity identity =
                    System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    System.Security.Principal.WindowsPrincipal principal =
                        new System.Security.Principal.WindowsPrincipal(identity);
                    return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    internal static class Installer
    {
        internal static readonly string[] PayloadFiles =
        {
            "JqbClipboard.exe",
            "JqbClipboard.Core.dll",
            "about.md",
            "README.md",
            "app.ico"
        };

        /// <summary>把内嵌的程序文件写到安装目录，返回 0 成功。</summary>
        internal static int Install(bool silent)
        {
            try
            {
                KillRunning();
                Directory.CreateDirectory(Program.InstallDir);

                Assembly assembly = Assembly.GetExecutingAssembly();
                foreach (string name in PayloadFiles)
                {
                    string resource = "payload." + name;
                    using (Stream stream = assembly.GetManifestResourceStream(resource))
                    {
                        if (stream == null)
                        {
                            if (!silent)
                            {
                                MessageBox.Show("安装包不完整，缺少 " + name, Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                            return 2;
                        }
                        string target = Path.Combine(Program.InstallDir, name);
                        // 主程序可能正在跑，先删掉旧文件；删不掉说明进程没结束，直接报错。
                        if (File.Exists(target))
                        {
                            File.SetAttributes(target, FileAttributes.Normal);
                            File.Delete(target);
                        }
                        using (FileStream output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            stream.CopyTo(output);
                        }
                        Program.Log("written " + target);
                    }
                }

                CreateShortcuts();
                StartApplication();
                Program.Log("install ok");
                return 0;
            }
            catch (Exception ex)
            {
                Program.Log("install failed: " + ex);
                if (!silent)
                {
                    MessageBox.Show("安装失败：" + ex.Message + "\n日志：" + Program.LogPath, Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }
        }

        internal static int Uninstall(bool silent)
        {
            try
            {
                KillRunning();
                RemoveAutoStart();
                RemoveShortcuts();

                if (Directory.Exists(Program.InstallDir))
                {
                    Directory.Delete(Program.InstallDir, true);
                }

                if (!silent && Directory.Exists(Program.DataDir))
                {
                    DialogResult answer = MessageBox.Show(
                        "是否连历史记录和设置一起删除？\n" + Program.DataDir,
                        Program.AppTitle,
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);
                    if (answer == DialogResult.Yes)
                    {
                        Directory.Delete(Program.DataDir, true);
                    }
                }

                Program.Log("uninstall ok");
                return 0;
            }
            catch (Exception ex)
            {
                Program.Log("uninstall failed: " + ex);
                if (!silent)
                {
                    MessageBox.Show("卸载失败：" + ex.Message + "\n日志：" + Program.LogPath, Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }
        }

        private static void KillRunning()
        {
            foreach (Process process in Process.GetProcessesByName("JqbClipboard"))
            {
                try
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void StartApplication()
        {
            string exe = Path.Combine(Program.InstallDir, Program.AppExe);
            if (!File.Exists(exe))
            {
                return;
            }
            ProcessStartInfo info = new ProcessStartInfo(exe);
            info.UseShellExecute = true;
            info.WorkingDirectory = Program.InstallDir;
            Process.Start(info);
        }

        private static void CreateShortcuts()
        {
            string exe = Path.Combine(Program.InstallDir, Program.AppExe);
            string icon = Path.Combine(Program.InstallDir, "app.ico");
            if (!File.Exists(icon))
            {
                icon = exe;
            }

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            CreateShortcut(Path.Combine(desktop, Program.AppTitle + ".lnk"), exe, icon);

            string menu = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Program.AppTitle);
            CreateShortcut(Path.Combine(menu, Program.AppTitle + ".lnk"), exe, icon);
            CreateShortcut(Path.Combine(menu, "卸载 " + Program.AppTitle + ".lnk"),
                Application.ExecutablePath, icon, "/uninstall");
        }

        private static void RemoveShortcuts()
        {
            string desktop = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Program.AppTitle + ".lnk");
            TryDelete(desktop);

            string menu = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Program.AppTitle);
            if (Directory.Exists(menu))
            {
                try
                {
                    Directory.Delete(menu, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void RemoveAutoStart()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Program.RunKeyPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(Program.RunValueName, false);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>用 WScript.Shell 建 .lnk，避免依赖 COM 互操作程序集。</summary>
        private static void CreateShortcut(string linkPath, string target, string iconPath, string arguments = null)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
            {
                return;
            }

            string folder = Path.GetDirectoryName(linkPath);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember(
                "CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
            Type shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { target });
            shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut,
                new object[] { Path.GetDirectoryName(target) });
            shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut,
                new object[] { iconPath + ",0" });
            shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut,
                new object[] { Program.AppTitle });
            if (!string.IsNullOrEmpty(arguments))
            {
                shortcutType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut,
                    new object[] { arguments });
            }
            shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly bool _uninstallMode;
        private readonly Label _status;

        internal SetupForm(bool uninstallMode)
        {
            _uninstallMode = uninstallMode;

            Text = uninstallMode ? "卸载 " + Program.AppTitle : Program.AppTitle + " 安装程序";
            Icon = LoadIcon();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 216);
            BackColor = Color.FromArgb(248, 248, 248);
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;

            Label title = new Label();
            title.Text = Program.AppTitle;
            title.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point);
            title.ForeColor = Color.FromArgb(32, 32, 32);
            title.AutoSize = true;
            title.Location = new Point(96, 28);
            Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = uninstallMode ? "把程序从这台电脑上移除" : "Windows 剪贴板历史，常驻托盘，热键即贴";
            subtitle.ForeColor = Color.FromArgb(110, 110, 110);
            subtitle.AutoSize = true;
            subtitle.Location = new Point(99, 66);
            Controls.Add(subtitle);

            PictureBox logo = new PictureBox();
            logo.Size = new Size(56, 56);
            logo.Location = new Point(28, 26);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            Image image = LoadLogo();
            if (image != null)
            {
                logo.Image = image;
            }
            Controls.Add(logo);

            Label pathLabel = new Label();
            pathLabel.Text = "安装位置：" + Program.InstallDir;
            pathLabel.ForeColor = Color.FromArgb(120, 120, 120);
            pathLabel.AutoSize = false;
            pathLabel.Size = new Size(404, 36);
            pathLabel.Location = new Point(28, 100);
            Controls.Add(pathLabel);

            _status = new Label();
            _status.Text = string.Empty;
            _status.ForeColor = Color.FromArgb(64, 140, 240);
            _status.AutoSize = true;
            _status.Location = new Point(28, 134);
            Controls.Add(_status);

            Button primary = new Button();
            primary.Text = uninstallMode ? "卸载" : "安装";
            primary.Size = new Size(104, 32);
            primary.Location = new Point(232, 164);
            primary.Click += delegate { Run(); };
            Controls.Add(primary);

            Button close = new Button();
            close.Text = "退出";
            close.Size = new Size(88, 32);
            close.Location = new Point(344, 164);
            close.Click += delegate { Close(); };
            Controls.Add(close);
        }

        private void Run()
        {
            _status.Text = _uninstallMode ? "正在卸载…" : "正在安装…";
            Application.DoEvents();
            int code = _uninstallMode ? Installer.Uninstall(false) : Installer.Install(false);
            _status.Text = code == 0
                ? (_uninstallMode ? "已卸载。" : "安装完成，程序已启动。")
                : "操作失败，错误码 " + code;
            if (code == 0 && _uninstallMode)
            {
                MessageBox.Show("卸载完成。", Program.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
        }

        private static Icon LoadIcon()
        {
            try
            {
                using (Stream stream = typeof(SetupForm).Assembly.GetManifestResourceStream("payload.app.ico"))
                {
                    if (stream != null)
                    {
                        return new Icon(stream);
                    }
                }
            }
            catch (Exception)
            {
            }
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                {
                    return icon;
                }
            }
            catch (Exception)
            {
            }
            return SystemIcons.Application;
        }

        private static Image LoadLogo()
        {
            try
            {
                using (Stream stream = typeof(SetupForm).Assembly.GetManifestResourceStream("payload.app.ico"))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    using (MemoryStream buffer = new MemoryStream())
                    {
                        stream.CopyTo(buffer);
                        byte[] bytes = buffer.ToArray();

                        // .NET 的 Icon.ToBitmap 画 PNG 压缩的 ico 帧会花屏，直接取 PNG 帧用 GDI+ 解码。
                        int count = BitConverter.ToUInt16(bytes, 4);
                        int bestOffset = -1;
                        int bestLength = 0;
                        int bestSize = 0;
                        for (int i = 0; i < count; i++)
                        {
                            int entry = 6 + i * 16;
                            int width = bytes[entry] == 0 ? 256 : bytes[entry];
                            int length = (int)BitConverter.ToUInt32(bytes, entry + 8);
                            int offset = (int)BitConverter.ToUInt32(bytes, entry + 12);
                            if (offset + length > bytes.Length || length < 8)
                            {
                                continue;
                            }
                            bool isPng = bytes[offset] == 0x89 && bytes[offset + 1] == 0x50
                                && bytes[offset + 2] == 0x4E && bytes[offset + 3] == 0x47;
                            if (isPng && width > bestSize)
                            {
                                bestSize = width;
                                bestOffset = offset;
                                bestLength = length;
                            }
                        }
                        if (bestOffset < 0)
                        {
                            return null;
                        }

                        using (MemoryStream png = new MemoryStream(bytes, bestOffset, bestLength))
                        using (Image source = Image.FromStream(png))
                        {
                            Bitmap bitmap = new Bitmap(64, 64);
                            using (Graphics graphics = Graphics.FromImage(bitmap))
                            {
                                graphics.Clear(Color.Transparent);
                                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                                graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                                graphics.DrawImage(source, new Rectangle(0, 0, 64, 64));
                            }
                            return bitmap;
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }
    }
}
