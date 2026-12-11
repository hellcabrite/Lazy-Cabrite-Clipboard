# Jqb 剪贴板历史

一个模仿 [Ditto](https://github.com/sabrogden/Ditto) 思路的 Windows 剪贴板历史工具（最小可用版）。常驻托盘、记录复制过的文本、热键呼出面板、搜索后回车即可粘贴到原来的窗口。

基于 .NET Framework 4.8 + WinForms，用系统自带的 `csc.exe` 编译，**不需要安装 .NET SDK**，产物只有 `JqbClipboard.exe` 和 `JqbClipboard.Core.dll` 两个文件。

## 功能

- 托盘常驻，自动记录复制的文本（去重、最新的在最前）
- 全局热键 `Ctrl+`` 呼出历史面板
- 输入即过滤，`↑`/`↓` 选择，`Enter` 粘贴回原窗口，`Esc` 关闭
- `Ctrl+P` 或右键置顶/取消置顶，置顶项不会被容量淘汰
- `Del` 删除单条，托盘菜单可清空未置顶历史
- 历史持久化到 `%APPDATA%\JqbClipboard\`，重启不丢
- 可选：开机自启、粘贴后还原剪贴板

## 编译

```powershell
cd E:\deepseek\jqb
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

产物在 `bin\` 下：

| 文件 | 说明 |
|---|---|
| `bin\JqbClipboard.exe` | 主程序（双击运行，无控制台窗口） |
| `bin\JqbClipboard.Core.dll` | 核心逻辑库，必须与 exe 放一起 |
| `bin\CoreTests.exe` | 核心逻辑测试，可直接运行 |

## 使用

双击 `bin\JqbClipboard.exe` 后，托盘会出现蓝色 `J` 图标。

| 操作 | 效果 |
|---|---|
| `Ctrl+`` | 呼出/收起历史面板 |
| 直接输入 | 过滤历史 |
| `↑` / `↓` | 移动选择 |
| `Enter` / 双击 | 把选中内容粘贴到刚才的窗口 |
| `Ctrl+P` / 右键 | 置顶或取消置顶 |
| `Del` | 删除选中项 |
| `Esc` | 关闭面板 |

托盘右键菜单：显示历史、开机自启、粘贴后还原剪贴板、清空未置顶历史、打开数据目录、退出。

数据文件：

- `%APPDATA%\JqbClipboard\settings.json`：设置（容量、热键、还原剪贴板、自启）
- `%APPDATA%\JqbClipboard\history.json`：历史记录

## 测试

```powershell
bin\CoreTests.exe
```

覆盖去重、容量淘汰、置顶、搜索、删除、JSON 往返、热键解析、预览截断，全部通过时退出码为 0。

另有冒烟测试，验证真实环境下热键注册、剪贴板监听与面板能否创建：

```powershell
bin\JqbClipboard.exe --smoke
type bin\smoke.log
```

## 已知限制（最小可用版范围）

- 只记录文本，暂不支持图片、文件、富文本
- 不通知识别密码框，不建议在密码输入场景下使用
- 不做多机同步
- 热键固定为 `Ctrl+``；被占用时托盘会提示，可改 `settings.json` 里的 `Hotkey` 后重启
