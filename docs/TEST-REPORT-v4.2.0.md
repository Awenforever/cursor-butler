# v4.2.0 真机测试报告（2026-12-21）

- 被测：`JadeCursorTray.exe` 156,160 B sha256 `4e36cdd1433f8ab28d06c554b3973c8d14023bdf809ace4a8c51807b258e20b7`、`JadeCursorSetup.exe` 135,168 B sha256 `d477b0278242d7f5f9742c9d2f6c469dd51e8d77f3c6d5a890ae53cfcb928677`（cursor-butler Release `v4.2.0`）
- 变更：右键托盘的 v4.1.0 原生 `ContextMenuStrip` 已移除——左/右键单击都是同一个液态玻璃快捷面板，面板新增「主题库…」「检查更新」两个入口（双击托盘仍直接开主窗口）；主题库 / 检查更新改为**多线路并发**（GitHub Release · raw.githubusercontent · NAS tailnet 镜像，先成功者胜）；新增 `--theme-list` 诊断命令；三套主题包随 v4.2.0 重打包（themes.json 更新）。
- NAS tailnet 镜像（与 Tailscale 订阅后端同思路，tailnet-only）：`/home/vive/WorkSpace/projects/cursor-themes-mirror/`（`serve_themes.py` 127.0.0.1:18090 + systemd user `cursor-themes-mirror.service` + `cursor-themes-mirror-ensure.timer` 60s 自愈 + `docker exec tailscale-nas tailscale serve --bg --http=18082 http://127.0.0.1:18090`）：
  - `http://ugreen-nas.taila121a7.ts.net:18082/cursor-themes/themes.json`（zip URL 已改写到镜像）
  - `http://ugreen-nas.taila121a7.ts.net:18082/cursor-themes/dist/*.zip`
  - `http://ugreen-nas.taila121a7.ts.net:18082/cursor-butler/latest.json`（exe URL 已改写到镜像）+ 两个 exe

## 场景与结果

| # | 场景 | 操作 | 结果 |
|---|---|---|---|
| W1 | 镜像部署与自愈 | NAS 上安装 service/timer + tailscale serve :18082；跑 `ensure.sh` | ✅ 127.0.0.1:18090 本地 200；`tailscale serve status` 出现 `:18082 / proxy 127.0.0.1:18090`；重复跑 ensure 无新日志（幂等） |
| W2 | 镜像可达性 | invictus / ustc-wmw / valentines 请求 themes.json、latest.json | ✅ invictus 55ms / 45ms；ustc-wmw 82ms / 56ms；valentines PowerShell 549ms / 57ms（3 处均 200） |
| W3 | 镜像 zip 下载与 sha | ustc-wmw / invictus 下载 realistic v1.5 zip | ✅ 14,203,074 B；ustc-wmw 5.4s、invictus 14.0s；sha16 `9C8F449F8B47716B` 与 themes.json 一致 |
| W4 | ustc-wmw 升级 v4.2.0 并验证主题库 | `--selfupdate` → `--theme-list` / `--check-update` | ✅ 自升级 EXITCODE:0（快捷方式提示 2 条）；`theme-list count=3`（rc=0）；`check-update` rc=0；活动方案保持 国风玉兔 @64 未变 |
| W5 | valentines 升级 v4.2.0 | `--selfupdate` | ✅ EXITCODE:0；exe 156160 `4E36CDD1…`；快捷方式提示 2 条 |
| W6 | valentines `--theme-list` | 交互任务 / ssh | ⚠️ rc=2「无法连接到远程服务器（已尝试 GitHub 与 NAS 镜像）」；**根因已定位（2026-12-21 18:2x 复查）**：该机火绒「联网控制」开着（`config.db` `power/appnetctrl=1`），规则库 `hrfw.db` → `AppNetCtrl_60` 130 条中唯一 `block=1` 即 `C:\Users\king_\AppData\Local\JadeCursor\JadeCursorTray.exe`（建于 2026-12-20 01:37:05 +0800，弹窗无人应答被记阻止）。分层探针：同一 ssh 会话里 PowerShell/curl 访问 tailnet 正常（39ms/13ms/200），csc 探针 exe 连接 100.105.76.45:18082 与 100.126.54.11:22 超时或 6–15ms 内 `SocketException 10013 (WSAEACCES)`；`netsh wfp show netevents` 把这些丢包归因 filterId 146835 = `hrwfpdrv`（火绒防火墙 callout，层 `FWPM_LAYER_ALE_AUTH_CONNECT_V4`）。非 tailscale / 非 v4.2.0 代码问题（ustc-wmw 已证通）；在火绒「联网控制」放行该路径即恢复 |

## 备注

- 右键面板 / 面板内「主题库…」「检查更新」按钮：自绘玻璃控件（headless 无法真点），代码路径复用 `ThemeStoreForm.ShowStore` / `Net.CheckForUpdates(true)`；`--theme-list` 在 ustc-wmw 的 rc=0 已覆盖同一 `Net.FetchThemeStore` 链路。
- valentines 的失败根因为火绒「联网控制」规则阻止了 `JadeCursorTray.exe`（`%LOCALAPPDATA%\JadeCursor\` 路径）出站（对 GitHub / raw / NAS 镜像一视同仁），与 tailscale、主题库代码无关；需在火绒 UI 中放行该路径（2026-12-21 复查，详见 CollabCenter R9j 记录）。
- NAS 镜像同步已自动化（2026-12-21）：`cursor-themes-mirror-sync.timer` 每 15 分钟从 GitHub Release 拉取最新 `latest.json` / `themes.json` / exe / zip → sha256 校验 → 改写 URL → 原子替换 + 本地自检（幂等）；脚本与部署单元存档于 [`tools/nas-mirror/`](../tools/nas-mirror/README.md)。
