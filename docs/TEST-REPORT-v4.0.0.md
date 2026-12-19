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
| — | GUI（自绘玻璃界面） | 主窗口「检查更新」「主题库」按钮 / 弹窗 | 未做自动点击验证（自绘控件不走 UIA）；逻辑由 T4/T5 CLI 覆盖同一代码路径 |

## 网络与代理

- 测试机直连 GitHub 时通时断（TCP 超时/重置交替）→ 更新检查与主题库「直连不可靠」。
- 经出口代理（Yinyun headless 代理形态，HTTP 代理 `100.72.133.88:28770`，临时把 WinINET 系统代理指向它）后：`.NET` 默认请求 200（themes.json 752ms / latest.json 799ms），`--theme-install jade-bunny` 端到端 **通过**（含 10.6MB zip 下载在数秒内完成）。测后已还原系统代理并移除临时服务。

## 测试中发现并修复的问题（均已在最终 v4.0.0 exe 中）

1. **首连超时**：测试机到 `github.com` 首次连接（DNS+TCP+TLS）常 > 6 s → `HttpGet` 由 6 s 改为 15 s 并每 URL 重试一次。
2. **TLS 握手超时（关键）**：.NET Framework exe 默认 `SecurityProtocol = Ssl3|Tls`，代码里用 `|=` 追加 Tls12|Tls13 后变成 15600（含旧协议）→ 握手超时；改为**赋值** `= Tls12 | Tls13(12288)` 后立即 200。
3. **下载通道**：`raw.githubusercontent.com` 在测试网络不可达 → 更新/主题库主通道改为 **GitHub Release 资产 URL**（`github.com/.../releases/...`，实测可达），raw 作兜底。
4. **包体积**：主题包去掉了安装不需要的 `runtime/`（18 MB → 约 10.6–10.9 MB），zip 下载超时放宽到 900 s（慢链路）。
5. **主题库安装的「脱离式」修复（build5）**：旧实现 `Net.InstallTheme` 起包内 `JadeCursorSetup.exe --install --quiet` 后 `WaitForExit` 等它；而 Setup 的 `KillTray()` 会按进程名杀掉**所有** `JadeCursorTray`——包括调它起来的托盘自身 → CLI 退回 -1 / GUI 窗口突兀消失。改为：托盘下载/校验/解压后 `Process.Start(setup … --logfile %LOCALAPPDATA%\JadeCursor	heme-install.log)` 即返回，CLI `Exit(0)` / GUI `UiExit()` 让位；由 Setup 接手（清残留托盘 → 部署 exe → 应用主题 → 起新托盘）。修复后实测通过。

## 备注

- 32 位/裸机无 .NET 4.8 的环境未测（Win10 自带 .NET 4.8，Win11 自带 4.8.x）。
- 高对比度模式、多显示器混合 DPI 未专项回归。
