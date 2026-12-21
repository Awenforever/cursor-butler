# v4.1.0 真机测试报告（2026-12-21）

- 被测：`JadeCursorTray.exe` 154,624 B sha256 `8abd0abd672c90b5f13361166e0690d8c1901090c402abf0ce4c098de4601f33`、`JadeCursorSetup.exe` 135,168 B sha256 `b8638b4029eda08c411cbff32cf94d1abcf239acfce374b8472b7666e66d0ad3`（cursor-butler Release `v4.1.0`；`latest.json` 同步；主题库三套 zip 已随新 exe 重打包）
- 测试目的：验证 v4.1.0 新增的「普通用户上手」能力（桌面/开始菜单快捷方式、装完自动打开主窗口、卸载移除快捷方式、`--selfupdate` 只换管家不切主题且补齐快捷方式）
- 测试机：valentines（Windows 11 26300，普通用户 `king_`，交互会话）；ustc-wmw（Windows 10 Pro x64，账户 `wmw`，profile `C:\Users\Administrator`，交互会话）

## 场景与结果

| # | 场景 | 操作 | 结果 |
|---|---|---|---|
| V1 | valentines 自升级（v4.0.0 → v4.1.0） | 新 exe 放入 `C:\Users\king\jade-410\update\` → 交互任务跑 `JadeCursorSetup.exe --selfupdate --quiet --logfile …` | ✅ EXITCODE:0；日志：`== 自升级到 v4.1.0 ==` → `已创建桌面快捷方式：光标管家` → `已创建开始菜单快捷方式：光标管家` → `自升级完成：4.1.0`；exe 变为 135168 / 154624 B（sha 一致）；`Arrow` 未变（写实）；新托盘 pid；两个 .lnk 存在：桌面 `D:\VaLentines\Desktop\光标管家.lnk`、开始菜单 `…\Start Menu\Programs\光标管家.lnk`，target=`JadeCursorTray.exe`、args=`--window` |
| V2 | valentines 重新安装（重打包 zip + 新 Setup） | 解压 → 交互任务 `JadeCursorSetup.exe --install --size 64 --quiet --logfile …` | ✅ EXITCODE:0；52/52 校验；日志含 `已创建桌面快捷方式：光标管家` / `已创建开始菜单快捷方式：光标管家` / `已启动 光标管家` / `安装完成…已安装主题数：1`；交互会话内 `Get-Process JadeCursorTray` 有可见主窗口（hwnd 8916344，标题=「光标管家」）——**装完自动打开主窗口** ✓ |
| V3 | valentines 卸载 | 交互任务 `%LOCALAPPDATA%\JadeCursor\JadeCursorSetup.exe --uninstall --yes --quiet --logfile …` | ✅ EXITCODE:0；日志 `已移除快捷方式：光标管家.lnk` ×2（桌面 + 开始菜单）→ 两个 .lnk 的 `Test-Path` 均为 False；已还原安装前方案、移除全部主题、删除程序目录。随后重新安装「邪恶兔小兔（写实）v1.5」恢复测试机（@64px；快捷方式重建；托盘 pid 42588） |
| V4 | ustc-wmw 自升级（不切主题） | 新 exe → `C:\Users\wmw\jade-410\update\` → 交互任务 `--selfupdate --quiet --logfile …` | ✅ EXITCODE:0；`自升级到 v4.1.0`；`已创建桌面快捷方式/开始菜单快捷方式：光标管家`（`C:\Users\Administrator\Desktop\光标管家.lnk`、`…\Start Menu\Programs\光标管家.lnk` → Tray `--window`）；**`Arrow` 保持 `…theme-jade-bunny-cursor-2cfc8bdeae\Arrow.cur`（国风玉兔 @64 未被切换）**；`--check-update` rc=0 → `latest=4.1.0 current=4.1.0 newer=False` |
| V5 | 三套主题包重打包 | 新 exe 写入各主题 `dist/windows` → `pack_extras.py`（52 files hashed）→ 原位替换 zip 内 exe 与 `SHA256SUMS.txt` | ✅ `evil-bunny-sticker-windows-v1.0.zip` 10,898,710 B `3309914424a3…`；`jade-bunny-cursor-windows-v8.7.zip` 10,607,026 B `3e85c5a8a5ac…`；`evil-bunny-realistic-windows-v1.5.zip` 14,202,597 B `2be9edbd98dc…`；`themes.json` 1,975 B sha256 `20ffe7b0…`；library Release 资产 digest 与本地一致 |

## 未覆盖（代码审查级）

- 安装向导「安装选项」页新增的「在桌面和开始菜单创建…快捷方式」开关与完成页「打开光标管家」按钮：自绘玻璃控件，headless 环境未做 UIA 点击；CLI 路径（`--shortcuts 0|1` 默认 1）与两个分支逻辑已审阅。
- 托盘右键菜单（打开光标管家 / 主题库… / 检查更新 / 退出光标管家）与托盘双击开主窗口：NotifyIcon 事件，headless 无法真实点击；代码路径与既有 `TrayUi.ShowMain` / `ThemeStoreForm.ShowStore` / `Net.CheckForUpdates` 复用。
