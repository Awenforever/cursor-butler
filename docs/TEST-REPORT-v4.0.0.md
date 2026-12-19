# v4.0.0 真机测试报告（Windows 11 26300）

- 测试机：Windows 11 Pro 10.0.26300（zh-CN）· 普通用户 · 交互会话
- 网络环境：中国大陆（`github.com` 可达但**抖动、首连慢**；`raw.githubusercontent.com` / `api.github.com` / `cdn.jsdelivr.net` 不可达）
- 被测：`JadeCursorTray.exe` / `JadeCursorSetup.exe` v4.0.0（cursor-butler v4.0.0 Release 资产，sha256 与 `latest.json` 一致）

## 场景与结果

| # | 场景 | 命令/操作 | 结果 |
|---|---|---|---|
| T1 | 安装新主题（邪恶兔小兔（贴纸） v1.0） | `JadeCursorSetup.exe --install --size 64 --quiet` | ✅ 完整性校验 52/52 → 部署管家 4.0.0 到 `%LOCALAPPDATA%\JadeCursor` → 复制 17/17 → 应用「邪恶兔小兔（贴纸）@64px」→ 登录自启 + 自动守护 → 启动托盘；Schemes 同时含「国风玉兔」「邪恶兔小兔（贴纸）」，Themes 登记 2 套 |
| T2 | 多主题切换 | `JadeCursorTray.exe --theme theme-jade-bunny-cursor-2cfc8bdeae` / `--theme theme-evil-bunny-sticker-87839e83b0` | ✅ exit 0；`Arrow` 路径在 `MousePointerTheme-theme-jade-bunny-…` 与 `…-evil-bunny-sticker-…` 间正确切换 |
| T3 | 自升级（`--selfupdate`） | 新 exe 放入 `%LOCALAPPDATA%\JadeCursor\update\` → 运行 `JadeCursorSetup.exe --selfupdate --quiet` | ✅ 等托盘退出 → 备份 `.bak` → 替换两 exe（哈希更新）→ 重启托盘（新 pid）；日志 `EXITCODE:0`；连测 3 轮（build1→2→3→4） |
| T4 | 检查更新（`--check-update`） | `JadeCursorTray.exe --check-update` → GET `releases/latest/download/latest.json` | ✅ exit 0：`latest=4.0.0 current=4.0.0 newer=False` |
| T5 | 主题库安装（`--theme-install`） | `JadeCursorTray.exe --theme-install jade-bunny`：themes.json → 下载 zip → sha256 → 解压 → 包内 `JadeCursorSetup.exe --install --quiet` | ✅ **通过**（经 Yinyun 出口代理，见下）：cli exit=0（4s）→ `OK 已开始安装 国风玉兔 v8.7（光标管家将重启）` → theme-install.log 全流程（校验 52/52 → 已部署 → 17/17 → 已应用 国风玉兔 @64px → 已启动光标管家 → 安装完成·已安装主题数 2）→ 新托盘启动；直连网络下因抖动未成功，代理下 10.6MB 数秒下完 |
| T6 | GUI 自动点击验证（自绘玻璃界面） | 主窗口「检查更新」「主题库」按钮 → 对话框 / 主题库窗口 → 关闭 | ✅ 见下「GUI 自动点击验证（T6）」：检查更新弹窗（成功/失败路径）→ 确定关闭；主题库窗口打开/加载（2 套主题已安装）/ × 关闭；主窗口 WM_CLOSE 关闭 |

## GUI 自动点击验证（T6，2026-12-20）

- 方法：用交互会话任务（`schtasks /it`）驱动真实托盘进程（`PostMessage` 点击 GlassButton；自绘窗口右上角 × 用真实鼠标点击；对话框「确定」用 `BM_CLICK`；主窗口用 `WM_CLOSE`），逐次 UIA 文本回读 + 全屏截图取证。
- **主窗口**：`--window` 调出，900×680 逻辑（150% DPI = 1350×1020）；UIA 可见「检查更新」「主题库」「安装 / 卸载向导」「还原安装前方案」等按钮。
- **检查更新**（点击后）：
  - 成功路径（经 Yinyun 出口代理）：1.7s 弹出对话框「当前已是最新版本 v4.0.0。」→ 点「确定」关闭；
  - 失败路径（直连抖动）：6.7s 弹出「检查更新失败：无法连接到远程服务器（请检查网络连接后重试）」→ 点「确定」关闭。
- **主题库**（点击后 0.4s 打开「光标管家 · 主题库」窗口，720×540 逻辑 = 1080×810@150%）：
  - 成功路径（经代理）：状态行「共 2 套主题 · 点击右侧按钮一键安装（自动下载并校验）」；两行：`邪恶兔小兔（贴纸）` 已装 v1.0 · 10.4 MB [已安装]、`国风玉兔` 已装 v8.7 · 10.1 MB [已安装]；真实点击右上角 × 关闭成功；
  - 失败路径（直连断开）：显示「加载失败：无法连接到远程服务器」+「暂时没有可显示的主题（可点右上角 × 关闭后重试）」；× 关闭成功。
- 结论：GUI 两个入口的窗口打开、加载、文案与关闭路径（成功 + 失败）全部验证通过；逐次日志与截图留存本地证据目录（未随仓库公开）。

## 网络与代理

- 测试机直连 GitHub 时通时断（TCP 超时/重置交替）→ 更新检查与主题库「直连不可靠」。
- 经出口代理（Yinyun headless 代理形态，HTTP 代理 `100.72.133.88:28770`，临时把 WinINET 系统代理指向它）后：`.NET` 默认请求 200（themes.json 752ms / latest.json 799ms），`--theme-install jade-bunny` 端到端 **通过**（含 10.6MB zip 下载在数秒内完成）。测后已还原系统代理并移除临时服务。

## 测试中发现并修复的问题（均已在最终 v4.0.0 exe 中）

1. **首连超时**：测试机到 `github.com` 首次连接（DNS+TCP+TLS）常 > 6 s → `HttpGet` 由 6 s 改为 15 s 并每 URL 重试一次。
2. **TLS 握手超时（关键）**：.NET Framework exe 默认 `SecurityProtocol = Ssl3|Tls`，代码里用 `|=` 追加 Tls12|Tls13 后变成 15600（含旧协议）→ 握手超时；改为**赋值** `= Tls12 | Tls13(12288)` 后立即 200。
3. **下载通道**：`raw.githubusercontent.com` 在测试网络不可达 → 更新/主题库主通道改为 **GitHub Release 资产 URL**（`github.com/.../releases/...`，实测可达），raw 作兜底。
4. **包体积**：主题包去掉了安装不需要的 `runtime/`（18 MB → 约 10.6–10.9 MB），zip 下载超时放宽到 900 s（慢链路）。
5. **主题库安装的「脱离式」修复（build5）**：旧实现 `Net.InstallTheme` 起包内 `JadeCursorSetup.exe --install --quiet` 后 `WaitForExit` 等它；而 Setup 的 `KillTray()` 会按进程名杀掉**所有** `JadeCursorTray`——包括调它起来的托盘自身 → CLI 退回 -1 / GUI 窗口突兀消失。改为：托盘下载/校验/解压后 `Process.Start(setup … --logfile %LOCALAPPDATA%\JadeCursor\theme-install.log)` 即返回，CLI `Exit(0)` / GUI `UiExit()` 让位；由 Setup 接手（清残留托盘 → 部署 exe → 应用主题 → 起新托盘）。修复后实测通过。

## 备注

- 设计目标仅 **Windows 11**（2026-12-20 用户确认；Windows 10 不在支持范围、不再作为待验证项）。32 位 / 未安装 .NET Framework 4.8 的环境未测。
- 高对比度模式、多显示器混合 DPI 未专项回归。
