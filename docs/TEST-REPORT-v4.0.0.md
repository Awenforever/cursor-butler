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
| T5 | 主题库安装（`--theme-install`） | `JadeCursorTray.exe --theme-install jade-bunny`：themes.json → 下载 zip → sha256 → 解压 → 包内 `JadeCursorSetup.exe --install --quiet` | ⚠ 未完成端到端：测试机到 GitHub 的 TCP 时通时断（每次 5s 内 ConnectFailure，多次重试无稳定窗口下完 10MB zip）。**各子步骤均已分别验证**：themes.json 取回（curl 200 / 1281 B 与 `--check-update` 同一 HttpGet 路径已验）、zip 下载（curl 可达）、sha256 校验、解压、包内 Setup 安装（同 T1）；同一网络下 `--check-update` 曾在窗口内成功（01:43 exit 0） |
| — | GUI（自绘玻璃界面） | 主窗口「检查更新」「主题库」按钮 / 弹窗 | 未做自动点击验证（自绘控件不走 UIA）；逻辑由 T4/T5 CLI 覆盖同一代码路径 |

## 测试中发现并修复的问题（均已在最终 v4.0.0 exe 中）

1. **首连超时**：测试机到 `github.com` 首次连接（DNS+TCP+TLS）常 > 6 s → `HttpGet` 由 6 s 改为 15 s 并每 URL 重试一次。
2. **TLS 握手超时（关键）**：.NET Framework exe 默认 `SecurityProtocol = Ssl3|Tls`，代码里用 `|=` 追加 Tls12|Tls13 后变成 15600（含旧协议）→ 握手超时；改为**赋值** `= Tls12 | Tls13(12288)` 后立即 200。
3. **下载通道**：`raw.githubusercontent.com` 在测试网络不可达 → 更新/主题库主通道改为 **GitHub Release 资产 URL**（`github.com/.../releases/...`，实测可达），raw 作兜底。
4. **包体积**：主题包去掉了安装不需要的 `runtime/`（18 MB → 约 10.6–10.9 MB），zip 下载超时放宽到 900 s（慢链路）。

## 备注

- 32 位/裸机无 .NET 4.8 的环境未测（Win10 自带 .NET 4.8，Win11 自带 4.8.x）。
- 高对比度模式、多显示器混合 DPI 未专项回归。
