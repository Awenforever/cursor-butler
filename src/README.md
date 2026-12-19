# src · 光标管家源码（v4.0.0）

C# / .NET Framework 4.8，`csc.exe` 直编、零第三方依赖（仅系统程序集 + `System.IO.Compression.FileSystem`）。

| 文件 | 作用 |
|---|---|
| `UiKit.cs` | 液态玻璃自绘 UI 工具包：`Ui` 绘图助手、`GlassForm`、`GlassButton`、`GlassToggle`、`GlassSlider`、`GlassPanel`… |
| `JadeCursorUi.cs` | `FlyoutForm`（托盘快捷面板）、`MainForm`（主窗口）、`SchemeList`（方案/主题卡片） |
| `JadeCursorTray.cs` | 内核：注册表方案模型 / 切换 / 守护（WTS·电源·显示）/ 多主题 / 托盘 / CLI |
| `JadeCursorNet.cs` | v4.0.0：网络（TLS1.2）、`latest.json` 自升级、`themes.json` 主题库、`ThemeStoreForm` |
| `JadeCursorSetup.cs` | 通用安装向导（UI + CLI：`--install` / `--uninstall` / `--status` / `--selfupdate`） |
| `cursor.ico` | 应用图标（光标管家 · 国风玉兔头像；`make_icon.py` 由 `jade-bunny-icon-src.png` 生成） |

构建：`powershell -File build.ps1` → `dist/JadeCursorTray.exe`、`dist/JadeCursorSetup.exe`。

关键约定：
- `SoftwareVersion`：`JadeCursorNet.cs` 与 `JadeCursorSetup.cs` 两处要同步（当前 `4.0.0`）。
- 自升级地址（Release 资产主通道，raw 兜底）：`https://github.com/Awenforever/cursor-butler/releases/latest/download/latest.json`（fallback `raw.githubusercontent.com/.../main/latest.json`）；主题库：`https://github.com/Awenforever/cursor-themes/releases/download/library/themes.json`（fallback raw）。
- 自升级流程：tray 下载新 exe 到 `%LOCALAPPDATA%\JadeCursor\update\` → 启动 `JadeCursorSetup.exe --selfupdate --quiet` → 等 tray 退出 → 备份并替换 `%LOCALAPPDATA%\JadeCursor\` 下两个 exe → 启动新 tray。
