# 懒蜥蜴剪贴板

Lazy Cabrite Clipboard

![懒蜥蜴剪贴板](docs/social-preview.png)

免费轻量的剪贴板工具，安装包仅 300K，可自定义 9 组快捷键直接粘贴。常驻托盘、自动记录复制过的文本，热键呼出面板，搜索后回车直接粘贴回原来的窗口。

![演示：复制、Ctrl+` 呼出、输入关键字、回车粘贴](docs/demo.gif)

![历史面板](docs/screenshot-panel.png)

## 系统要求

- Windows 10 / 11（64 位）
- .NET Framework 4.8：Win10 1903 以后和 Win11 自带，一般不用另装
- 主程序需要管理员权限（原因见下面的「权限」），首次启动 Windows 可能弹一次 UAC 确认

## 安装

下载 Releases 里的 `LazyCabriteClipboard-<版本>-win.zip`，解压后双击 `JqbClipboard-Setup-<版本>.exe`：

- 程序装到 `%LOCALAPPDATA%\JqbClipboard\app`，写文件不需要管理员权限
- 自动建桌面和开始菜单快捷方式，图标取自包内 `logo.ico`
- 装完自动启动；开始菜单里带「卸载 懒蜥蜴剪贴板」
- 静默安装 `JqbClipboard-Setup-<版本>.exe /silent`，静默卸载加 `/uninstall`

主程序自身要求管理员权限（原因见「权限」），首次运行 Windows 可能弹一次 UAC 确认。

**不想安装**：下载 `LazyCabriteClipboard-<版本>-portable.zip`，解压到任意可写目录（U 盘也行），双击 `JqbClipboard.exe` 直接运行。历史与设置存在文件夹内的 `data\`，拷走文件夹就是完整的配置。

基于 .NET Framework 4.8 + WinForms，用系统自带的 `csc.exe` 编译，**不需要安装 .NET SDK**，产物只有 `JqbClipboard.exe` 和 `JqbClipboard.Core.dll` 两个文件。

## 功能

- 托盘常驻，自动记录复制的文本（去重、最新的在最前）
- 全局热键 `Ctrl+`` 呼出历史面板
- 输入即过滤，`↑`/`↓` 选择，`Enter` 粘贴回原窗口，`Esc` 关闭
- `Ctrl+P` 或右键置顶/取消置顶，置顶项不会被容量淘汰
- `Del` 删除单条，托盘菜单可清空未置顶历史
- 最新 9 条各配一个全局热键（默认 `Shift+Alt+1` … `Shift+Alt+9`），按下直接粘贴，不用开面板
- 历史持久化到 `%APPDATA%\JqbClipboard\`，重启不丢
- 可选：开机自启、粘贴后还原剪贴板、粘贴后把该条移到列表顶部
- 以管理员权限运行，才能把内容粘贴进同样以管理员身份运行的程序（见下文「权限」）

## 编译

```powershell
cd E:\deepseek\jqb
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

产物默认不在仓库里，而是写到 `%LOCALAPPDATA%\JqbClipboard\app`（原因见「权限」第一条；用 `-OutDir` 可改）：


| 文件                    | 说明                             |
| ----------------------- | -------------------------------- |
| `JqbClipboard.exe`      | 主程序（双击运行，无控制台窗口） |
| `JqbClipboard.Core.dll` | 核心逻辑库，必须与 exe 放一起    |
| `CoreTests.exe`         | 核心逻辑测试，可直接运行         |

## 使用

用安装包装好（或从源码跑 `run.cmd`）后，托盘会出现蓝色剪贴板图标。


| 操作                           | 效果                                   |
| ------------------------------ | -------------------------------------- |
| `Ctrl+``                       | 呼出/收起历史面板                      |
| 直接输入                       | 过滤历史                               |
| `↑` / `↓`                    | 移动选择                               |
| `Enter` / 双击                 | 把选中内容粘贴到刚才的窗口             |
| `Ctrl+P` / 右键                | 置顶或取消置顶                         |
| `Del`                          | 删除选中项                             |
| `Esc`                          | 关闭面板                               |
| `Shift+Alt+1` … `Shift+Alt+9` | 直接粘贴最新第 1…9 条（可在设置里改） |

托盘右键菜单：


| 菜单项                      | 作用                                                                              |
| --------------------------- | --------------------------------------------------------------------------------- |
| 显示历史                    | 同热键，呼出/收起面板                                                             |
| 开机自启 / 粘贴后还原剪贴板 | 两个开关，直接勾选生效                                                            |
| 清空所有未置顶记录          | 保留置顶项，清掉其余历史                                                          |
| 清空全部记录                | 连置顶一起清空（有二次确认）                                                      |
| 备份数据…                  | 把当前历史导出成一个 `.json`，文件名默认 `JqbClipboard-备份-yyyyMMdd-HHmmss.json` |
| 还原数据…                  | 选一个备份文件还原；还原前会自动把现有数据另存到数据目录的 `还原前备份-*.json`    |
| 设置…                      | 打开设置面板，见下                                                                |
| 打开数据目录                | 在资源管理器里打开 `%APPDATA%\JqbClipboard`                                       |
| 退出                        | 退出程序（退出前会保存历史）                                                      |

设置面板分三页：


| 分页    | 内容                                                                                                                                        |
| ------- | ------------------------------------------------------------------------------------------------------------------------------------------- |
| 常规    | 最多保存条数、呼出热键、粘贴后还原剪贴板、开机自启，以及备份/还原/打开目录                                                                  |
| 快捷键  | 最新 9 条各自的全局热键（点进输入框直接按键录入，按下 Ctrl/Shift/Alt/Win 会实时显示），以及「粘贴时将剪切内容移动到列表顶部」开关（默认关） |
| 关于Jqb | 显示程序目录下 `about.md` 的内容；「联系作者：realfage@gmail.com」可点击发信；「帮助」按钮打开 `README.md`                                  |

热键输入框只能按键录入，不能手打：按下 `Ctrl`、`Shift`、`Alt`、`Win` 时会先显示成 `Ctrl+` 这样的半成品，再按主键才定格成 `Ctrl+Shift+V`；只按一半就离开输入框会退回上一次完整的值。

备份文件格式是 `{"App":"JqbClipboard","Version":1,"Items":[...]}`；还原时也接受裸数组格式，所以直接拿旧的 `history.json` 也能还原。

数据文件：

- `%APPDATA%\JqbClipboard\settings.json`：设置（容量、热键、9 个快捷热键、粘贴后还原、粘贴后置顶、自启）
- `%APPDATA%\JqbClipboard\history.json`：历史记录

## 权限

清单里声明的是 `requireAdministrator`：启动时申请管理员权限，进程和 Chrome、微信、资源管理器这些"以管理员身份运行"的目标程序处于同一完整性级别。

原因是 Windows 的 UIPI 规则：**只能向同级或更低级别的窗口注入按键**。这台机器上常用程序几乎都是管理员权限，如果本程序以普通权限运行，热键能呼出面板、回车也执行了，但 `Ctrl+V` 会被系统静默丢弃——表现就是「粘不进去」。程序启动时会自检，不是管理员就自动以管理员身份重启自己（可用环境变量 `JQB_NO_ELEVATE=1` 跳过），托盘里也有「以管理员身份重启」。

三点注意：

- **不要把 exe 放在被安全软件接管的目录里启动**。像 `E:\deepseek` 这种被 360「文件夹保护」之类功能接管的目录，从里面启动的程序会被强制降成普通权限——即使 exe 清单要管理员、即使由已提权的 cmd 启动也一样。此时日志里是 `integrity=Medium elevated=False`，粘贴依旧无效。所以 `build.ps1` 默认把产物写到 `%LOCALAPPDATA%\JqbClipboard\app`，`run.cmd` 也从那里启动。用 `build.ps1 -OutDir 别的目录` 可以改。
- **目录完整性标签不能是 Low**。某些下载目录、沙箱目录会给文件打 `Low Mandatory Level` 标签，从这种目录启动的进程会被降权。日志里会写 `integrity=Low`。恢复：

  ```powershell
  icacls "你的目录" /setintegritylevel (OI)(CI)Medium /T /C
  ```
- **目标程序权限更高时不会硬粘**。若目标窗口的进程级别比本程序高（极少见，比如 SYSTEM 权限窗口），程序不再无效地注入，而是把内容放进剪贴板并弹气泡提示「按 Ctrl+V 即可」，日志里记 `blocked target=... own=... target=...`。

## 测试

```powershell
"%LOCALAPPDATA%\JqbClipboard\app\CoreTests.exe"
```

覆盖去重、容量淘汰、置顶、搜索、删除、JSON 往返、热键解析、预览截断、权限策略，全部通过时退出码为 0。

另有冒烟测试，验证真实环境下热键注册、剪贴板监听与面板能否创建，并打印当前完整性级别：

```powershell
"%LOCALAPPDATA%\JqbClipboard\app\JqbClipboard.exe" --smoke
type "%LOCALAPPDATA%\JqbClipboard\app\smoke.log"
```

`build.ps1` 在编译后会校验 exe 内嵌清单必须是 `requireAdministrator`，否则构建直接失败。

## 已知限制（最小可用版范围）

- 只记录文本，暂不支持图片、文件、富文本
- 不通知识别密码框，不建议在密码输入场景下使用
- 不做多机同步
- 热键（呼出 + 9 个快捷粘贴）都在设置面板里改；某个组合键注册失败时会在托盘/设置里提示，换成别的即可
- 必须与目标程序同级或更高权限才能自动粘贴；目标级别更高时降级为「已复制，按 Ctrl+V」
- 快捷粘贴取的是当前列表顺序（置顶项排在最前），搜索过滤不影响它

## 关于作者

懒蜥蜴软件（Lazy Cabrite Soft）——致力于开发免费轻量好用的软件。

![懒蜥蜴软件](docs/social-preview-soft.png)

- GitHub：[@hellcabrite](https://github.com/hellcabrite)
- 项目问题与建议：欢迎在 [Issues](https://github.com/hellcabrite/Lazy-Cabrite-Clipboard/issues) 里提
