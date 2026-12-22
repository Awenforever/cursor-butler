# 光标管家 · Cursor Butler

Windows 11 鼠标光标主题管理器（v4.5.2）· C# / .NET Framework 4.8 · `csc.exe` 直编、零第三方依赖 · 液态玻璃自绘 UI

- **JadeCursorTray.exe**（光标管家 · 托盘 + 主窗口）：多主题管理 / 一键切换 / 15 档大小 / 自动守护 / **自升级** / **主题库**
- **JadeCursorSetup.exe**（通用安装向导）：读取主题包里的 `theme.json`，安装 / 更新 / 卸载任意主题包，可与已装主题共存；装完自动建桌面 + 开始菜单快捷方式「光标管家」

> 名称：产品名「光标管家」，英文名 **Cursor Butler**（仓库 `cursor-butler`）。exe 文件名与注册表键仍沿用 `JadeCursor*` / `HKCU\Software\JadeCursor`，以兼容历史安装。

## 功能

**光标管家（托盘）**
- 左键 / 右键单击托盘图标 → 液态玻璃快捷面板：当前方案、px、已装主题 chips 一键切换、15 档滑块、自动守护开关、**主题库… / 检查更新**、打开主窗口 / 退出；托盘图标滚轮 ±1 档。**双击托盘图标**直接打开主窗口。
- 主窗口：当前方案卡片（真实 `.cur` 预览）、15 档滑块、光标方案与主题卡片网格（已装主题 + 系统方案；卡片带 [应用] / [移除] 按钮，点卡片其余区域打开 17 形态详情）、自动守护 / 登录自启开关、还原安装前方案、安装 / 卸载向导入口。
- **守护**：锁屏解锁 / 睡眠唤醒 / 显示变更 / 系统重置 → 立即重套所选方案与大小 + 1.2s/3s 复核 + 每秒守护。
- **系统方案默认角色修复（v4.5.2）**：应用 Windows Aero 等系统方案时，方案里留空的角色（Crosshair/IBeam 等）重置为系统默认光标，卡片正确显示「使用中」，守护不再误判。
- **按钮命中修复（v4.5.1）**：修复方案/主题卡片「应用」「移除」按钮的命中坐标错误——此前仅第一张卡片的按钮有效，其余卡片点按钮或悬停都只能打开详情预览；现在所有卡片的按钮点击与悬停高亮均正常。
- **统一玻璃弹窗 + 文案精简（v4.5.0）**：全部系统弹窗换为 `GlassDialog`；UI 去掉冗长解释文案。
- **热载与显式操作（v4.4.0）**：主题库 / 方案卡片上每个主题有明确按钮（安装 / 更新 / 应用 / 移除），全部热操作不重启管家；「更新」不再切换当前方案；点卡片其余区域打开「主题详情 · 全形态预览」（17 形态实拍）。
- **Win11 光标回归兜底 + 主题手形（v4.3.0）**：`SystemParametersInfo(SPI_SETCURSORSIZE)` 被 Windows 11 回归吞掉时（KB5120998 起），实时校验系统光标槽位并自动用 `SetSystemCursor` 按目标尺寸重载全部 17 角色（守护每秒巡检、自动恢复）；界面手形光标改为 `LoadCursor(IDC_HAND)` 跟随当前光标方案。
- **自升级（v4.0.0）**：启动 ~6s 后自动检查（之后每 24h）+ 主窗口「检查更新」按钮。读 [`latest.json`](https://github.com/Awenforever/cursor-butler/releases/latest/download/latest.json)（Release 资产，主通道；raw 兜底；**v4.2.0 起并发 NAS tailnet 镜像**）（`version / notes / setup_url / setup_sha256 / tray_url / tray_sha256`）→ 有新版本弹窗询问 → 一键升级：下载新 exe（sha256 校验）→ `JadeCursorSetup.exe --selfupdate --quiet`（等托盘退出 → 备份旧 exe 为 `.bak` → 替换 → 重启托盘；顺带补齐桌面/开始菜单快捷方式）。
- **主题库（v4.0.0）**：主窗口「主题库」按钮（或快捷面板「主题库…」）→ 读取 [cursor-themes](https://github.com/Awenforever/cursor-themes) 的 [`themes.json`](https://github.com/Awenforever/cursor-themes/releases/download/library/themes.json)（**v4.2.0 起三路并发：GitHub Release / raw / NAS tailnet 镜像 `http://ugreen-nas.taila121a7.ts.net:18082/cursor-themes/themes.json`，先成功者胜**）→ 列表（名称 / 版本 / 大小 / 已装状态）→ 一键「安装 / 更新」：下载 zip → sha256 校验 → 解压 → 运行包内 `JadeCursorSetup.exe --install --size <当前档> --quiet`。
- 命令行：`--tray [--apply]`、`--window`、`--flyout`、`--set <32…256>`、`--theme <slug|方案名>`、`--remove <slug|方案名>`、`--check-update`、`--theme-list`、`--theme-install <id|name>`。

**通用安装向导（Setup）**
- 读取所运行主题包里的 `theme.json`（`name / slug / schemeName / version / installRootName / roles`）安装任意主题；全局「原始备份」`%LOCALAPPDATA%\JadeCursor\backup-original.json`；单一卸载登记；`SHA256SUMS.txt` 完整性校验（先校验再安装）。
- **装完即用**：创建桌面与开始菜单快捷方式「光标管家」（`Tray --window`）、启动托盘并打开主窗口；完成页提供「打开光标管家」按钮；`--selfupdate` 自升级时同样补齐快捷方式；卸载时移除快捷方式。
- 向导「安装选项」页：15 档大小、登录自启、自动守护、装完立即启动、创建快捷方式（默认全开）。
- 命令行：`--install --size N [--autostart 0|1] [--guard 0|1] [--start 0|1] [--shortcuts 0|1] --quiet [--logfile <path>]`、`--selfupdate --quiet`、`--uninstall --yes --quiet`、`--status [file]`。

## 目录

```
cursor-butler/
├─ src/
│  ├─ UiKit.cs            液态玻璃自绘 UI 工具包（GlassForm / GlassButton / GlassSlider / GlassToggle …）
│  ├─ JadeCursorUi.cs     快捷面板 FlyoutForm + 主窗口 MainForm + 方案卡片列表
│  ├─ JadeCursorTray.cs   守护 / 方案 / 多主题内核 + 托盘 + CLI
│  ├─ JadeCursorNet.cs    网络 + 自升级 + 主题库窗口 ThemeStoreForm（v4.0.0 新增）
│  ├─ JadeCursorSetup.cs  通用安装向导（含 --selfupdate）
│  ├─ cursor.ico / jade-bunny-icon-src.png / make_icon.py
│  └─ build.ps1
├─ latest.json            自升级清单（version / notes / 两个 exe 的 url + sha256）
├─ CHANGELOG.md
└─ LICENSE (MIT)
```

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src\build.ps1
# 产物：src\dist\JadeCursorTray.exe、src\dist\JadeCursorSetup.exe
```

发布：把两个 exe 作为 GitHub Release `vX.Y.Z` 的资产上传 → 提交更新后的 `latest.json`（version/notes/两个 sha256）→ 主题包用新 exe 重打包（见 cursor-themes 各主题）→ NAS tailnet 镜像自动跟进（`cursor-themes-mirror-sync.timer` 每 15 分钟从 GitHub Release 同步到 `static/` 并改写下载 URL，也可在 NAS 上手动 `systemctl --user start cursor-themes-mirror-sync.service`；脚本与部署单元见 [`tools/nas-mirror/`](tools/nas-mirror/README.md)）。

## 相关仓库

- 主题库（公开）：[Awenforever/cursor-themes](https://github.com/Awenforever/cursor-themes) —— `themes.json` + 各主题构建资产与发布包
- 旧仓库（已归档）：[Awenforever/jade-bunny-cursor-theme](https://github.com/Awenforever/jade-bunny-cursor-theme)

## License

MIT
