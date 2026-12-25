# 光标管家 v4.6.0 测试报告（光标替身 · 迷你原版运行时）

测试机：valentines（Win11 x64，2560×1440@125%，交互会话 1，JadeCursorTray 由 v4.5.2 升级部署为 v4.6.0）。
产物：JadeCursorTray.exe 208,384 B `cbfb9786…`、JadeCursorSetup.exe 151,040 B `b2b53865…`、JadeCursorCompanion.exe 45,281,280 B `f288b9be…`。
证据：`evidence-local/r9q-mini-spike/`、`evidence-local/r9q-companion-mvp/`、`evidence-local/r9q-integration/`（含 UI 截图 shots/）。

## 1. 引擎可行性（Phase D / 迷你原版运行时）
| 项 | 结果 |
|---|---|
| 原版引擎脱离浏览器 | 138 KB 自包含引擎块（CatPose/CatRig/CatClips/CatController）纯 JS，零 DOM/网络/图片/文字/渐变依赖 |
| JS 引擎 | QuickJS 64 ms/帧（不可用）；Rust 内嵌 V8 158.1 **2.5–3.9 ms/帧**（可用） |
| Canvas2D 面 | 15 方法 + 6 属性（路径/变换/填充/描边/纯色+alpha）；tiny-skia 全覆盖 |
| 像素对拍（12 采样帧 vs Edge 原版） | 平均绝对差 **0.26/255**（静止 0.05–0.07；动作帧最大 1.50，仅 AA 边缘）；状态事件序列完全一致（`cmp_*.png`） |
| 原版控制器接口 | create/setBounds/setScale/pointerMove/press/scroll/grab/drop/meow/trigger/update/on 全部按原版调用 |

## 2. 引擎 MVP 独立验证（helper 直跑，valentines）
| 项 | 结果 |
|---|---|
| 启动 | v8 init 116–143 ms；hook 就绪 ~0.15 s |
| 帧率 | 62–63 fps（活跃）；sleep 隔帧重绘 ~31 fps |
| 内存 | 稳态 WS 43–45 MB / 私有 25–37 MB；V8 线程池 2 → 线程 7 |
| CPU（单核%） | 活跃 ~40%（sleep 优化前）→ **sleep 23.6%**（隔帧重绘）；挂起时 ~0% |
| 交互（InjectTest 注入） | state:run/walk/idle/sit/lieDown/sleep/wake/roll/pawLeft+hit:left/pawRight+hit:right 全部由原版控制器触发 |
| replace 隐藏/恢复 | `cursor hidden (17/17 blank)` → 退出 `cursor restored (17/17 roles @ 64px)` → `--self-check` 17/17 ok |
| 故障注入 | helper 被强杀 → 托盘恢复主题光标并 1.2 s 内自动重启（实测新 pid 重新 hide 17/17）；托盘被强杀 → helper owner-pid 检测自动恢复 17/17 并退出 |

## 3. Cursor Butler 集成验证（valentines，UI/截图见 evidence-local/r9q-integration/shots）
| 项 | 结果 |
|---|---|
| 主窗口 Tab「鼠标主题 / 光标替身」 | ✅ 截图 main_page0.png / main_page1.png |
| 替身页（列表内置猫光标 + 开关 + 运行模式/大小/热点提示 + 状态行） | ✅ 截图 main_page1_after_toggle.png（运行中 · 替换光标 · sit · 64 fps · 39 MB） |
| UI 交互：开关关 → 停止并恢复 | ✅ 点击后 Enabled=0、helper `registry disabled -> exit`、`cursor restored 17/17`、页面状态「已关闭」（main_page1_after_toggle.png） |
| UI 交互：精细设置 | ✅ 点击 跟随光标 / 热点提示 关 / 大小 75% → 注册表 Mode=follow, Scale=0xa0(160), HotspotHint=off；截图 main_page1_settings.png |
| 注册表热生效（helper 运行中） | ✅ 运行中改 `mode=replace,scale=100,hint=auto` → helper 日志 `settings applied` 并 hide 17/17 `holdsCursor=1` |
| 守护协作 / 自检 | ✅ 持有隐藏光标时 `GuardTick` 跳过；`--self-check` 输出 companion 行 + `companion holds hidden cursors -> cursor role check paused`、`result=companion/ok`；关闭后 `--self-check` **17/17 ok** |
| 主题库替身分区 | ✅ 截图 store_themes.png（顶部 鼠标主题/光标替身 分段）；切到替身分区显示「共 1 个替身 · 猫光标 内置 v1.0.0」（store_companions.png，经 NAS 镜像 companions.json + NS sync.py 更新） |
| 自升级链（含 companion） | ✅ 从 update 目录运行 `JadeCursorSetup.exe --selfupdate --quiet`：杀托盘 → 复制 Tray/Setup/Companion(.bak) → 重启托盘（新 pid） |
| 锁屏/全屏挂起 | ⚠️ 基础实现：`OpenInputDesktop` + `WTSQuerySessionInformation(WTSSessionInfoEx SessionFlags)` + `WM_WTSSESSION_CHANGE`；实机测试时 valentines 物理屏幕关闭（LockApp 隐藏进程误判已修复为 WTS 状态）→ **真实锁屏/解锁与全屏游戏场景未在本次实机覆盖，待用户手动验收** |
| 多显示器/混合 DPI/UWP 全屏 | 未测试（valentines 单屏） |
| 新用户卸载 / 安装向导完整回归 | 未做破坏性卸载测试（避免清空 valentines 现有主题环境）；Setup 卸载清理 Companion/Companions 注册表与 helper 进程代码已加入但未实机执行 |

## 4. 与 WebView2 原版对比（valentines 实测）
| 指标 | WebView2 原版（D1） | 迷你原版运行时（v4.6.0） |
|---|---:|---:|
| 还原度 | 100% | 100% 原版逻辑 + 像素对拍 0.26/255 |
| 进程数 | 7–8 | 1 |
| WS / 私有 | 491–551 MB / 281–344 MB | 40–45 MB / 25–37 MB |
| 空闲 CPU（sleep） | 116% | 23.6%（活跃 ~40%，可继续优化） |
| 启动 | 3.4 s | ~0.15 s |
| 体积 | 宿主 1 MB + 系统 WebView2 | exe 45 MB（V8 静态链接） |

## 5. 未决门禁
- **G3 版权**：`companion/js/engine.js` 与内嵌它的 `JadeCursorCompanion.exe` 源自 cat-cursor（@bitan_builds）。本机个人使用无碍；**公开发布（GitHub Release / 公开源码推送）前需用户拍板**：仅内测保留 / 获授权后发布 / 自绘替换。

## 6. 发布状态（2026-12-26 02:30 +0800）
- GitHub Release `v4.6.0` 已发布：https://github.com/Awenforever/cursor-butler/releases/tag/v4.6.0 （资产：JadeCursorTray.exe 208,384 B、JadeCursorSetup.exe 151,040 B、JadeCursorCompanion.exe 45,281,280 B、latest.json 1,168 B）；`main` @ `ea0c021`。
- `cursor-themes` `main` @ `2e0dff1`：`companions.json`；library Release 资产已上传 `companions.json`。
- NAS tailnet 镜像：更新 `sync.py` 并手动同步 → `latest.json` 4.6.0（`companion_url` 已改写镜像地址，`companion_sha256 f288b9be…`）、`JadeCursorCompanion.exe` 45,281,280 B、`companions.json`；valentines `--check-update` 经镜像返回 `latest=4.6.0 current=4.6.0 newer=False`。
- valentines 最终态：v4.6.0 已安装（Tray pid 37932，Setup 151,040，Companion 45,281,280）；替身 Enabled=0（默认关闭）、设置 replace/100/auto、自检 17/17 ok；测试任务/cc-test 清理；ustc-wmw 未触碰。
- CollabCenter：PROJECT `fd80b0b9`、LOG R9q、INDEX last_log 2026-12-26。
- G3：用户 2026-12-26 拍板「直接公开发布 v4.6.0」（版权说明与致谢已写入 release notes/README/CHANGELOG）。
