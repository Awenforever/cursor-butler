# 光标管家 v4.6.1 测试报告（光标替身 · 毛线球玩具）

测试机：valentines（Win11 x64，2560×1440@125%，交互会话 1，已装 v4.6.1 候选：JadeCursorTray.exe / JadeCursorSetup.exe / JadeCursorCompanion.exe v4.6.1）。
产物（发布同款）：JadeCursorTray.exe 209,408 B `555c06c5…`、JadeCursorSetup.exe 151,040 B `8f82ffc1…`、JadeCursorCompanion.exe 45,337,600 B `18674389…`。
证据：`evidence-local/r9q-integration/`（`toy-dump/` 帧渲染、`shots/main_page1_toy_yarn.png`、`shots/main_page1_toy_none.png`、`probe2.log`、`probe3.log`、`toyprobe-list.txt`、`cpu-research.txt`）。

## 1. 毛线球玩具实现范围（v4.6.1）
| 项 | 结果 |
|---|---|
| 原版 `oA` 物理球移植 | ✅ `runtime.js` 逐行移植（bounds / step / carry / center / draw / push / 尾部约束 / 摩擦反弹重力）；常量 `VA=sin(ELEVATION)`、`COZ=cos(ELEVATION)` |
| 渲染新增能力 | ✅ Canvas2D `ellipse` / `save` / `restore` / `clip`；命令流 opcode 9=clip(rule)、10=save、11=restore；tiny-skia `Mask::fill_path/intersect_path` + scratch 合成 |
| 双叠层窗口 | ✅ 猫 `JadeCursorCompanion` + 球 `JadeCursorCompanionBall`（同一窗口类，独立 DIB/光栅/`UpdateLayeredWindow`）；`inFront` 用 `SetWindowPos` 切球前/球后层级 |
| 帧协议 | ✅ `next(dt, draw)` 返回 12 段 header，第 12 段 `toyFields = yarn,bx,by,bw,bh,inFront,nBall` 或 `none,…` |
| 设置 | ✅ `HKCU\Software\JadeCursor\Companion\Settings\<id>\Prop_toy`（yarn|none，默认 yarn，500 ms 热生效）；CLI `--companion-setting ... toy=..`、`--companion-status` 含 `toy=..`；helper `--toy`、`--dump <dir>` |
| UI | ✅ 主窗「光标替身」页新增「玩具」行（毛线球 / 无 分段控件），位置 180,480,250,34（逻辑坐标） |

## 2. 帧渲染验证（`--dump` 离线帧 → PNG）
- 抓取 follow 模式 `--toy yarn` 3 秒运行帧（`cat.bgra` / `ball.bgra`），离线转 `ball_dark.png` / `ball_light.png` / `cat_dark.png` 人工检查：球体、白色描边、尾部、纱线 clip、阴影与猫本体叠放正常（`evidence-local/r9q-integration/toy-dump/`）。

## 3. 交互验证（valentines，ToyProbe 注入 + helper 状态）
| 项 | 结果 |
|---|---|
| 猫爪拍击推球 | ✅ 点击球附近（屏幕 1894,1100）→ 球被推走（球窗/球心移至约 2090,1389 一带）；为此把 `toyHit` 命中阈值由 z 空间距离改为屏幕空间距离 `dpx ≤ r+26×scale`（1440p 下原 z 阈值偏紧导致临界漏判） |
| 抓取/拖动/释放 | ✅ 命中球（球心 r+14 / 移动球 r+130 / 尾 ≤12）按住或移动 >4 px → `ctrl.grab` 抓取、拖动 `oA.carry` 跟随猫爪、松手 `ctrl.drop` + 速度限幅（<60 清零 / >1100 缩放） |
| 球窗定位与可见性 | ✅ 运行中球窗 `199×199`（100% 缩放）位于球心居中（实测 rect 1795,1001,199x199）；`inFront` 切换置顶/置底逻辑在帧循环中生效 |
| 设置热切换（运行中） | ✅ 注册表 `Prop_toy=none` → 2 s 内球窗 `vis=False`（隐藏）；改回 `yarn` → 球窗 `vis=True` 且球位重置（rect 1795,1001,199x199） |
| 全新启动 `toy=none`（修复项） | ✅ Enabled=0 关闭替身（helper 日志 `cursor restored (17/17 roles @ 64px)`）→ 置 `Prop_toy=none` → `--companion-on` 启动：状态 `state=run` 62.7 fps；ToyProbe：`ballFound=True visible=False rect=-32000,-32000,200x200`（球窗存在但保持隐藏，不再屏外可见）；随后热切 `yarn` → `visible=True rect=1795,1001,199x199` |
| 挂起隐藏球窗 | ⚠️ 代码路径在 suspend 时对猫窗与球窗同时 `ShowWindow(0)` 并复位 `ball_shown/ball_front`；本次未单独在锁屏瞬间采样球窗可见性（valentines 自动锁屏曾触发 helper `suspended`/`resumed`，恢复后正常显示） |

## 4. UI 验证（valentines，PrintWindow 截图）
| 项 | 结果 |
|---|---|
| 「光标替身」页含「玩具」行 | ✅ `shots/main_page1_toy_yarn.png`（毛线球选中；状态行「运行中 · 替换光标 · walk · 63 fps · 50 MB」） |
| 切「无」 | ✅ `shots/main_page1_toy_none.png`（无 选中；`probe3.log` 记录对 segToy 的子控件点击坐标 234,21 → 78,21） |
| 切回「毛线球」 | ✅ 注册表回读 `Prop_toy=yarn`（默认值复位）；Probe 流程：点标签「光标替身」→ 截 page1 → 点「无」→ 截 none → 点「毛线球」→ 截 yarn |
| 说明 | valentines 空闲自动锁屏导致物理鼠标事件在锁屏期间不达（早期 UiProbe/UiProbe2 截图四张相同）；改用同会话子控件消息（UiProbe3）在锁屏下完成点击与截图（`probe3.log` 显示子控件查找/点击/四张不同哈希截图） |

## 5. 回归与收尾（valentines）
| 项 | 结果 |
|---|---|
| replace 模式退出恢复 | ✅ helper 日志 `cursor restored (17/17 roles @ 64px)`（多次）；退出 `exit frames=… uptimeMs=… wsMB=…` |
| 交互会话 `--self-check` | ✅ 17/17 ok（`tray-cli.log` 2026-12-26 09:31:59；从 ssh 会话 0 直接跑 self-check 会因跨会话光标槽位报 0/17，属既有行为，需交互会话执行） |
| 最终态 | ✅ 替身 Enabled=0、Active=cat-cursor、Settings replace/100/auto/yarn；JadeCursorTray 运行中（pid 26732）；测试任务（cc-*）全部删除、`C:\Users\king\cc-test` 已清理；ustc-wmw 未触碰 |
| 版本 | ✅ Tray/Setup/Companion 均 v4.6.1（Tray `--check-update` 旧 4.6.0 清单对比应显示 newer；发布后以 NAS 镜像复核） |
| 未覆盖 | 缩放 50%/150%/200% 下球窗尺寸与命中（仅 100% 实测）；多显示器；音效未接入；锁屏瞬间球窗单独采样 |

## 6. 研究交付（未改产品行为）
- `docs/COMPANION-IDLE-CPU-RESEARCH.md`：Node 实测 sleep 态 180/180 帧 pose 唯一（去重无效）、`update` 0.05–0.09 ms/帧、`CatRig.draw` 2.7–3.9 ms/帧（负载高时 5.7–9.6）；推荐方案 A「状态分档降帧」（sleep 8 fps / sit+lieDown 15 fps / idle 30 fps / active 60 fps + 输入与 toy 运动强制重绘），预估 sleep 23.6% → ≈7–9%。原始输出 `evidence-local/r9q-integration/cpu-research.txt`。

## 7. 发布状态（2026-12-26 09:40 +0800）
- GitHub Release `v4.6.1` 已发布：https://github.com/Awenforever/cursor-butler/releases/tag/v4.6.1 （资产：JadeCursorTray.exe 209,408 B `555c06c5…`、JadeCursorSetup.exe 151,040 B `8f82ffc1…`、JadeCursorCompanion.exe 45,337,600 B `18674389…`、latest.json 970 B `981596f3…`，digest 与本地一致）；`main` @ `81ef850`（本报告回填另提）。
- NAS tailnet 镜像：`python3 sync.py` → `synced: cursor-butler v4.6.1 (files=JadeCursorSetup.exe,JadeCursorTray.exe,JadeCursorCompanion.exe json=True)`；mirror `latest.json` 928 B（URL 改写镜像地址，`companion_sha256 18674389…`）。
- valentines 最终态：v4.6.1 已安装（Tray 209,408 B `555c06c5…` / Setup 151,040 B `8f82ffc1…` / Companion 45,337,600 B `18674389…`）；替身 Enabled=0、Active=cat-cursor、设置 replace/100/auto/yarn；自检 17/17 ok；JadeCursorTray 运行中（pid 26732）；cc-* 测试任务与 `C:\Users\king\cc-test` 已清理；ustc-wmw 未触碰。
- CollabCenter：PROJECT `724b182`（新增 E33 / R16 / §4/§5/§6 更新）、LOG `1299fa7`（R9r）；INDEX last_log 2026-12-26 同日无需改。
- 空闲 CPU 研究交付：`docs/COMPANION-IDLE-CPU-RESEARCH.md`（推荐方案 A 状态分档降帧；仅研究，未改产品行为，待拍板）。
