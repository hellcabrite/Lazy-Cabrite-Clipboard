using System;
using System.IO;
using System.Text;
using JqbClipboard.Core;

namespace JqbClipboard
{
    /// <summary>应用设置，持久化在 %APPDATA%\JqbClipboard\settings.json。</summary>
    internal class AppSettings
    {
        public int MaxItems { get; set; }
        public string Hotkey { get; set; }
        public bool RestoreClipboardAfterPaste { get; set; }
        public bool StartWithWindows { get; set; }

        /// <summary>「贴最新第 N 条」的 9 个全局热键，顺序对应第 1…9 条。</summary>
        public string[] QuickPasteHotkeys { get; set; }

        /// <summary>粘贴后把该条记录提到列表顶部；默认关，保持原位置。</summary>
        public bool MoveToTopOnPaste { get; set; }

        /// <summary>历史面板宽度（像素）；0 或非法值回落到 360。</summary>
        public int PanelWidth { get; set; }

        /// <summary>历史面板高度（像素）；0 表示按「显示 10 条」自动算。</summary>
        public int PanelHeight { get; set; }

        public AppSettings()
        {
            MaxItems = 200;
            Hotkey = "Ctrl+`";
            RestoreClipboardAfterPaste = true;
            StartWithWindows = false;
            QuickPasteHotkeys = Core.QuickPasteHotkeys.CreateDefaults();
            MoveToTopOnPaste = false;
            PanelWidth = 360;
            PanelHeight = 0;
        }

        public static string DataDirectory
        {
            get
            {
                if (_dataDirectory == null)
                {
                    string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                    string preferred = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JqbClipboard");

                    // 便携版：exe 旁边放一个 portable.dat，数据就存在 exe 旁的 data 目录里；
                    // 也可以用环境变量 JQB_DATA_DIR 指定任意目录（U 盘、同步盘）。
                    string envDir = Environment.GetEnvironmentVariable("JQB_DATA_DIR");
                    if (!string.IsNullOrEmpty(envDir))
                    {
                        preferred = envDir;
                    }
                    else if (File.Exists(Path.Combine(baseDir, "portable.dat")))
                    {
                        preferred = Path.Combine(baseDir, "data");
                    }

                    string fallback = Path.Combine(baseDir, "data");
                    _dataDirectory = StoragePathResolver.Resolve(preferred, fallback, IsDirectoryWritable);
                }
                return _dataDirectory;
            }
        }

        private static string _dataDirectory;

        private static bool IsDirectoryWritable(string directory)
        {
            Directory.CreateDirectory(directory);
            string probe = Path.Combine(directory, ".write-probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }

        public static string SettingsFile
        {
            get { return Path.Combine(DataDirectory, "settings.json"); }
        }

        public static string HistoryFile
        {
            get { return Path.Combine(DataDirectory, "history.json"); }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    string json = File.ReadAllText(SettingsFile, Encoding.UTF8);
                    AppSettings loaded = JsonStorage.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
            }
            catch (Exception)
            {
                // 设置损坏时回退到默认值，不影响主程序启动。
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(SettingsFile, JsonStorage.Serialize(this), new UTF8Encoding(false));
            }
            catch (Exception)
            {
                // 写入失败不阻塞使用，内存中的设置仍然有效。
            }
        }

        private void Normalize()
        {
            if (MaxItems < 1 || MaxItems > 2000)
            {
                MaxItems = 200;
            }

            HotkeyConfig parsed;
            if (string.IsNullOrEmpty(Hotkey) || !HotkeyConfig.TryParse(Hotkey, out parsed))
            {
                Hotkey = "Ctrl+`";
            }

            QuickPasteHotkeys = Core.QuickPasteHotkeys.Normalize(QuickPasteHotkeys);

            if (PanelWidth < 320 || PanelWidth > 1200)
            {
                PanelWidth = 360;
            }
            if (PanelHeight != 0 && (PanelHeight < 160 || PanelHeight > 1600))
            {
                PanelHeight = 0;
            }
        }
    }
}
