using System;
using System.Collections.Generic;
using System.Linq;
using JqbClipboard.Core;

namespace JqbClipboard.Tests
{
    /// <summary>核心逻辑测试：不依赖 UI，可直接在命令行运行，失败时退出码非 0。</summary>
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            Run("Add 拒绝空内容", delegate
            {
                HistoryStore store = new HistoryStore(10);
                Check("null 返回 null", store.Add(null) == null);
                Check("空串返回 null", store.Add("") == null);
                Check("纯空白返回 null", store.Add("   \r\n\t ") == null);
                Check("内容不进历史", store.Count == 0);
            });

            Run("Add 去重并提升到顶部", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("first");
                store.Add("second");
                store.Add("first");
                Check("只有两条", store.Count == 2);
                Check("重复项排到最前", store.Items[0].Text == "first");
                Check("顺序正确", store.Items[1].Text == "second");
            });

            Run("Add 会去除首尾空白", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("  hello  ");
                Check("已 trim", store.Items[0].Text == "hello");
            });

            Run("容量淘汰最旧的普通项", delegate
            {
                HistoryStore store = new HistoryStore(3);
                store.Add("a");
                store.Add("b");
                store.Add("c");
                store.Add("d");
                Check("数量不超过上限", store.Count == 3);
                Check("a 已被淘汰", store.FindByText("a") == -1);
                Check("d 在首位", store.Items[0].Text == "d");
            });

            Run("置顶项不会被容量淘汰", delegate
            {
                HistoryStore store = new HistoryStore(2);
                store.Add("keep");
                ClipItem pinned = store.Items[0];
                store.TogglePin(pinned.Id);
                store.Add("x");
                store.Add("y");
                Check("置顶项仍在", store.Items.Any(delegate(ClipItem it) { return it.Text == "keep"; }));
                Check("数量不超过上限", store.Count <= 2);
            });

            Run("TogglePin 把内容移到置顶区最前", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("a");
                store.Add("b");
                ClipItem b = store.Items[0];
                store.TogglePin(b.Id);
                Check("b 在最前", store.Items[0].Text == "b");
                Check("b 为置顶", store.Items[0].Pinned);
                store.TogglePin(b.Id);
                Check("取消置顶后仍在列表", store.Items.Any(delegate(ClipItem it) { return it.Text == "b"; }));
                Check("取消置顶后不再是置顶", !store.Items[0].Pinned || store.Items[0].Text != "b");
            });

            Run("Search 不区分大小写并支持空查询", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("Hello World");
                store.Add("foo bar");
                Check("空查询返回全部", store.Search("").Count == 2);
                Check("null 查询返回全部", store.Search(null).Count == 2);
                Check("不区分大小写命中", store.Search("hello").Count == 1);
                Check("未命中返回空", store.Search("zzz").Count == 0);
            });

            Run("Remove / ClearUnpinned", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("a");
                store.Add("b");
                store.Add("c");
                Check("删除存在的项", store.Remove(store.Items[0].Id));
                Check("删除不存在返回 false", !store.Remove("nope"));
                Check("剩余两条", store.Count == 2);
                Check("清空普通项", store.ClearUnpinned() == 2);
                Check("清空后为空", store.Count == 0);
            });

            Run("ReplaceAll 排序与去重", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.ReplaceAll(new List<ClipItem>
                {
                    new ClipItem { Text = "old", CreatedUtc = DateTime.UtcNow.AddMinutes(-10) },
                    new ClipItem { Text = "new", CreatedUtc = DateTime.UtcNow },
                    new ClipItem { Text = "pinned", CreatedUtc = DateTime.UtcNow.AddMinutes(-30), Pinned = true }
                });
                Check("置顶在最前", store.Items[0].Text == "pinned");
                Check("新的在旧的前面", store.Items[1].Text == "new");
                Check("旧的在最后", store.Items[2].Text == "old");
            });

            Run("JSON 往返保留字段", delegate
            {
                List<ClipItem> original = new List<ClipItem>
                {
                    new ClipItem("第一行\n第二行") { Pinned = true }
                };
                string json = JsonStorage.Serialize(original);
                List<ClipItem> back = JsonStorage.Deserialize<List<ClipItem>>(json);
                Check("反序列化成功", back != null && back.Count == 1);
                Check("文本保留换行", back[0].Text == "第一行\n第二行");
                Check("置顶状态保留", back[0].Pinned);
                Check("Id 保留", back[0].Id == original[0].Id);
            });

            Run("HotkeyConfig 解析", delegate
            {
                HotkeyConfig hk;
                Check("Ctrl+` 可解析", HotkeyConfig.TryParse("Ctrl+`", out hk) && hk.VirtualKey == 0xC0 && hk.Modifiers == HotkeyConfig.ModControl);
                Check("Ctrl+Shift+V 可解析", HotkeyConfig.TryParse("Ctrl+Shift+V", out hk) && hk.VirtualKey == 0x56);
                Check("Alt+F4 可解析", HotkeyConfig.TryParse("Alt+F4", out hk) && hk.VirtualKey == 0x73);
                Check("缺少修饰键不合法", !HotkeyConfig.TryParse("F5", out hk));
                Check("缺少主键不合法", !HotkeyConfig.TryParse("Ctrl+", out hk));
                Check("空串不合法", !HotkeyConfig.TryParse("", out hk));
                Check("未知键不合法", !HotkeyConfig.TryParse("Ctrl+NoSuchKey", out hk));
                Check("默认热键可用", HotkeyConfig.Default.Text == "Ctrl+`");
            });

            Run("ClipItem 预览折叠换行并截断", delegate
            {
                string preview = ClipItem.BuildPreview("a\r\nb\nc\td", 160);
                Check("换行被折叠", preview == "a b c d");
                string longText = new string('x', 400);
                string cut = ClipItem.BuildPreview(longText, 50);
                Check("截断生效", cut.Length <= 51 && cut.EndsWith("…"));
            });

            Run("PasteRestorePolicy 只在剪贴板未被改动时还原", delegate
            {
                Check("内容仍是粘贴出去的就还原", PasteRestorePolicy.ShouldRestore("hello", "hello"));
                Check("用户新复制了别的内容就不还原", !PasteRestorePolicy.ShouldRestore("other", "hello"));
                Check("剪贴板为空时不还原", !PasteRestorePolicy.ShouldRestore(null, "hello"));
                Check("粘贴内容为空时不还原", !PasteRestorePolicy.ShouldRestore("hello", null));
                Check("大小写不同视为被改动", !PasteRestorePolicy.ShouldRestore("HELLO", "hello"));
            });

            Run("PanelPlacement 跟随光标并在边缘翻转", delegate
            {
                const int panelW = 580;
                const int panelH = 460;
                const int offset = PanelPlacement.DefaultOffset;

                PlacementPoint p = PanelPlacement.Place(100, 100, panelW, panelH, 0, 0, 1920, 1080, offset);
                Check("默认落在光标右下方", p.X == 112 && p.Y == 112);

                p = PanelPlacement.Place(1900, 100, panelW, panelH, 0, 0, 1920, 1080, offset);
                Check("右侧放不下时翻到左边", p.X == 1900 - offset - panelW && p.Y == 112);

                p = PanelPlacement.Place(100, 1070, panelW, panelH, 0, 0, 1920, 1080, offset);
                Check("下方放不下时翻到上边", p.X == 112 && p.Y == 1070 - offset - panelH);

                p = PanelPlacement.Place(1900, 1070, panelW, panelH, 0, 0, 1920, 1080, offset);
                Check("右下都放不下时同时翻转", p.X == 1900 - offset - panelW && p.Y == 1070 - offset - panelH);

                p = PanelPlacement.Place(50, 50, panelW, panelH, 0, 0, 300, 200, offset);
                Check("工作区比面板还小时夹在左上角", p.X == 0 && p.Y == 0);

                p = PanelPlacement.Place(-100, 100, panelW, panelH, -1920, 0, 1920, 1080, offset);
                Check("副屏负坐标正常翻转", p.X == -100 - offset - panelW && p.Y == 112);
            });

            Run("LogTrimmer 只保留最后 N 行", delegate
            {
                Check("保留最后两行", LogTrimmer.TrimToLast("a\r\nb\r\nc\r\n", 2) == "b\r\nc\r\n");
                Check("行数不足时全部保留", LogTrimmer.TrimToLast("x\ny\n", 10) == "x\r\ny\r\n");
                Check("空文本返回空", LogTrimmer.TrimToLast("", 5) == string.Empty);
                Check("限制为 0 返回空", LogTrimmer.TrimToLast("a\n", 0) == string.Empty);
            });

            Run("StoragePathResolver 优先可写目录，否则回退", delegate
            {
                Check("可写时用首选目录", StoragePathResolver.Resolve(@"C:\a", @"C:\b", delegate { return true; }) == @"C:\a");
                Check("不可写时回退", StoragePathResolver.Resolve(@"C:\a", @"C:\b", delegate { return false; }) == @"C:\b");
                Check("首选为空时回退", StoragePathResolver.Resolve("", @"C:\b", delegate { return true; }) == @"C:\b");
                Check("探测抛异常时回退", StoragePathResolver.Resolve(@"C:\a", @"C:\b", delegate(string path) { throw new InvalidOperationException(); }) == @"C:\b");
            });

            Run("PrivilegePolicy 只向同级或更低级别的窗口注入按键", delegate
            {
                Check("普通权限不能向管理员窗口注入", !PrivilegePolicy.CanInject(0x2000, 0x3000));
                Check("同级可以注入", PrivilegePolicy.CanInject(0x3000, 0x3000));
                Check("高权限可以向普通窗口注入", PrivilegePolicy.CanInject(0x3000, 0x2000));
                Check("目标级别未知时交给系统裁决", PrivilegePolicy.CanInject(0x2000, -1));
                Check("自身级别未知时不误拦", PrivilegePolicy.CanInject(-1, 0x3000));
                Check("名称可读", PrivilegePolicy.DescribeRid(0x3000) == "High");
                Check("未知级别名称", PrivilegePolicy.DescribeRid(-1) == "Unknown");
            });

            Run("HistoryStore.Clear 清空全部记录", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("a");
                store.Add("b");
                store.TogglePin(store.Items[1].Id);
                int removed = store.Clear();
                Check("返回删除条数", removed == 2);
                Check("历史已空", store.Count == 0);
                Check("空历史再清空返回 0", store.Clear() == 0);
            });

            Run("HistoryBundle 备份可往返还原", delegate
            {
                List<ClipItem> source = new List<ClipItem>();
                ClipItem pinned = new ClipItem("重要的内容");
                pinned.Pinned = true;
                source.Add(pinned);
                source.Add(new ClipItem("普通内容"));

                HistoryBundle bundle = HistoryBundle.Create(source);
                Check("备份包含两条", bundle.Items.Count == 2);
                Check("备份带程序标识", bundle.App == HistoryBundle.AppName);

                List<ClipItem> restored;
                string error;
                Check("能解析自己的备份", HistoryBundle.TryParse(bundle.ToJson(), out restored, out error));
                Check("还原出两条", restored != null && restored.Count == 2);
                Check("置顶状态保留", restored[0].Pinned && restored[0].Text == "重要的内容");
                Check("没有错误信息", string.IsNullOrEmpty(error));
            });

            Run("HistoryBundle 兼容裸数组与非法输入", delegate
            {
                List<ClipItem> items;
                string error;

                Check("裸数组可以还原", HistoryBundle.TryParse("[{\"Text\":\"旧格式\",\"Id\":\"x1\"}]", out items, out error) && items.Count == 1 && items[0].Text == "旧格式");
                Check("裸数组补全字段", items[0].CreatedUtc != default(DateTime));

                Check("空文件报错", !HistoryBundle.TryParse("   ", out items, out error) && !string.IsNullOrEmpty(error));

                Check("乱码报错", !HistoryBundle.TryParse("{这不是 json", out items, out error) && !string.IsNullOrEmpty(error));

                Check("空数组得到 0 条", HistoryBundle.TryParse("[]", out items, out error) && items.Count == 0);

                Check("别的程序的文件被拒绝", !HistoryBundle.TryParse("{\"App\":\"OtherApp\",\"Items\":[]}", out items, out error));
            });

            Run("HistoryBundle 跳过无内容的条目", delegate
            {
                string json = "{\"App\":\"JqbClipboard\",\"Items\":[{\"Text\":\"\"},{\"Text\":\"留下\"}]}";
                List<ClipItem> items;
                string error;
                Check("解析成功", HistoryBundle.TryParse(json, out items, out error));
                Check("只保留有内容的条目", items.Count == 1 && items[0].Text == "留下");
            });

            Run("HistoryBundle 默认文件名带时间", delegate
            {
                string name = HistoryBundle.SuggestFileName(new DateTime(2026, 12, 12, 8, 30, 15));
                Check("含时间戳", name.Contains("20261212-083015"));
                Check("是 json", name.EndsWith(".json"));
            });

            Run("HistoryStore.ItemAt 按显示顺序取记录", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("第一");
                store.Add("第二");
                ClipItem second = store.Items[0];
                store.TogglePin(second.Id);
                Check("第 1 条是置顶项", store.ItemAt(0).Text == "第二");
                Check("第 2 条是普通项", store.ItemAt(1).Text == "第一");
                Check("越界返回 null", store.ItemAt(2) == null);
                Check("负数返回 null", store.ItemAt(-1) == null);
            });

            Run("HistoryStore.MoveToTop 提到本区顶部", delegate
            {
                HistoryStore store = new HistoryStore(10);
                store.Add("a");
                store.Add("b");
                store.Add("c");
                ClipItem pinned = store.Items[0];
                store.TogglePin(pinned.Id); // c 置顶

                store.Add("d");
                Check("普通区顺序 d,b,a", store.Items[1].Text == "d");

                bool moved = store.MoveToTop(store.ItemAt(3).Id); // a
                Check("移动成功", moved);
                Check("置顶项仍在最前", store.Items[0].Text == "c");
                Check("a 到普通区顶部", store.Items[1].Text == "a");
                Check("不存在的 id 返回 false", !store.MoveToTop("no-such-id"));
            });

            Run("HotkeyConfig 由按键拼出标准写法", delegate
            {
                uint combo = HotkeyConfig.ModShift | HotkeyConfig.ModAlt;
                Check("1 键拼成 Shift+Alt+1", HotkeyConfig.Compose(combo, 0x31) == "Shift+Alt+1");
                Check("字母键", HotkeyConfig.Compose(HotkeyConfig.ModControl, 0x56) == "Ctrl+V");
                Check("波浪键是反引号", HotkeyConfig.Compose(HotkeyConfig.ModControl, 0xC0) == "Ctrl+`");
                Check("F 键", HotkeyConfig.Compose(HotkeyConfig.ModWin, 0x75) == "Win+F6");
                Check("小键盘", HotkeyConfig.Compose(HotkeyConfig.ModAlt, 0x61) == "Alt+NumPad1");
                Check("没有修饰键不成立", HotkeyConfig.Compose(0, 0x41) == null);
                Check("不认识的键返回 null", HotkeyConfig.Compose(HotkeyConfig.ModAlt, 0x00) == null);

                HotkeyConfig parsed;
                Check("拼出来的能再解析回去", HotkeyConfig.TryCreate(combo, 0x39, out parsed) && parsed.Text == "Shift+Alt+9" && parsed.VirtualKey == 0x39);
                Check("缺修饰键解析失败", !HotkeyConfig.TryCreate(0, 0x39, out parsed));
            });

            Run("QuickPasteHotkeys 默认值与规范化", delegate
            {
                Check("一共 9 个子项", QuickPasteHotkeys.Count == 9);
                string[] defaults = QuickPasteHotkeys.CreateDefaults();
                Check("第 1 条默认 Shift+Alt+1", defaults[0] == "Shift+Alt+1");
                Check("第 9 条默认 Shift+Alt+9", defaults[8] == "Shift+Alt+9");

                string[] normalized = QuickPasteHotkeys.Normalize(new string[] { "Ctrl+Alt+K", "", "乱写" });
                Check("合法的保留", normalized[0] == "Ctrl+Alt+K");
                Check("空的补默认", normalized[1] == "Shift+Alt+2");
                Check("非法的补默认", normalized[2] == "Shift+Alt+3");
                Check("长度补齐 9", normalized.Length == 9);
                Check("末尾补默认", normalized[8] == "Shift+Alt+9");

                string[] fromNull = QuickPasteHotkeys.Normalize(null);
                Check("null 也得到 9 个默认值", fromNull.Length == 9 && fromNull[4] == "Shift+Alt+5");
            });

            Console.WriteLine();
            Console.WriteLine("通过: " + _passed + "，失败: " + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            Console.WriteLine("- " + name);
            try
            {
                test();
            }
            catch (Exception ex)
            {
                Fail(name + " 抛出异常: " + ex.Message);
            }
        }

        private static void Check(string name, bool condition)
        {
            if (condition)
            {
                _passed++;
            }
            else
            {
                Fail(name);
            }
        }

        private static void Fail(string name)
        {
            _failed++;
            Console.WriteLine("    [失败] " + name);
        }
    }

    internal static class HistoryStoreTestExtensions
    {
        /// <summary>测试辅助：按文本查找下标，找不到返回 -1。</summary>
        public static int FindByText(this HistoryStore store, string text)
        {
            IList<ClipItem> items = store.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Text == text)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
