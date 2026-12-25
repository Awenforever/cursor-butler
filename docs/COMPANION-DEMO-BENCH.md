# 光标替身引擎 Demo 实测报告（Phase D · 2026-12-25）

> 目的：用真实运行数据回答「引擎选 C# 还是 Rust、是否保留 WebView2」——门禁 G1 的决策输入。
> 实测机：valentines（Win11 x64，16 逻辑核，真实交互桌面会话 1，JadeCursorTray v4.5.2 在运行）；测试产物已从 valentines 清理。
> 原始数据与截图：`evidence-local/r9q-demo-20261225/`（`results.json`、`bench.log`、`shot_d1.png`、`shot_d2.png`、`shot_d3.png`、`shot_d*_crop_rgb.png`）。

## 1. 三个 Demo

| 代号 | 实现 | 素材/依赖 | 说明 |
|---|---|---|---|
| **D1** | 现有 `CatCursor.exe`（WebView2 透明叠层，`dry` 模式不隐藏真实光标；仅为测量开启 CDP 端口，另附 `CatCursorBench.cs` 变体） | `dist/CatCursor` 1.0 MB（exe 36 KB + 2 个 WebView2 托管 DLL + Loader + web/index.html + app.js 706 KB）+ 系统 WebView2 运行时 | 还原度基准：原始 JS 引擎（CatRig 矢量实时绘制） |
| **D2** | `demo-native-cs/NativeSpriteCs.cs`（C# 5 / WinForms，`UpdateLayeredWindow` 逐像素合成 + `WH_MOUSE_LL` 按钮/滚轮 + 轮询光标速度） | 单 exe 13.5 KB；外部 atlas（`atlas.bgra` 13.3 MB raw / `atlas.png` 0.5 MB） | 进程内原生精灵引擎原型 |
| **D3** | `demo-native-rs/NativeSpriteRs.rs`（Rust 零依赖 Win32 FFI，同 D2 算法与状态机） | 单 exe 184 KB；同一份 atlas | 独立进程原生精灵引擎原型 |

共同素材：从 cat-cursor 站点 CatRig 用无头 Edge 导出的 **13 状态 84 帧**图集（`atlas.bgra` 预乘 BGRA 1920×1728，CELL=192，COLS=10，ROWS=9，锚点 hotspot [96,152] / toy [132,150]；13 状态：idle/walk/run/sit/pawLeft/pawRight/pawBoth/roll/sleep/stretch/spinFall/purr360/meow；`clip_risk=0`，union bbox 4,5–186,180）。导出脚本 `cat-cursor/tools/export_atlas.mjs` + `pack_atlas.py`。

测量口径（`tools/companion-bench/BenchHost.cs` 驱动，各引擎同一套流程）：
- 启动→首帧：外部从进程创建到首帧出现（D1 用 CDP 读 `window.__ccDraws>0`；D2/D3 轮询 stats 文件 frames>0）。
- 三段输入：`idle` 6 s 无输入（native 猫在 2.5 s 后进入 sleep 状态）→ `move` 8 s 合成光标沿椭圆移动（交替 ~430 px/s 走 / ~1800 px/s 跑）→ `click` 4 s 合成左/右键、滚轮、微移。
- CPU = 进程树 `TotalProcessorTime` 差值 / 阶段时长（**单核百分比**；系统占比 = 单核% ÷ 16）。进程树含全部后代（D1 含 6–7 个 msedgewebview2 子进程）。
- 内存 = 阶段末进程树 WS / Private 合计。
- FPS = 帧呈现计数增量 / 阶段时长：D1 读 `window.__ccDraws`（BridgeJs 包裹 CatRig.draw 计数）；D2/D3 读各自 `framesPresented`（仅 `UpdateLayeredWindow` 成功才计数）。

## 2. 实测结果（valentines，2026-12-25 20:02，16 逻辑核）

| 指标 | D1 WebView2（原版 JS） | D2 C# 原生 sprite | D3 Rust 原生 sprite |
|---|---:|---:|---:|
| 启动 → 首帧 | 3379 ms | 337 ms | 312 ms |
| 可执行文件 | 36 KB（dist 1.0 MB） | **13.5 KB** | 184 KB |
| 进程数 | 7–8 | **1** | **1** |
| 空闲 CPU（单核 %） | 116.08 % | **0.78 %** | **0.78 %** |
| 移动 CPU（单核 %） | 84.25 % | 3.32 % | 3.32 % |
| 点击 CPU（单核 %） | 157.60 % | 1.15 % | 0.75 % |
| 空闲 FPS | 58.3 | 4.7 | 4.5 |
| 移动 FPS | 60.0 | 61.5 | 56.6 |
| 点击 FPS | 57.7 | 17.0 | 17.0 |
| 工作集 WS | 490.9 – 550.5 MB | 41.4 – 41.9 MB | **20.1 MB** |
| 私有内存 Private | 280.9 – 344.2 MB | 34.8 – 35.3 MB | **13.9 MB** |
| atlas 加载 | — | 5 ms | 6 ms |

原始日志（`bench.log`）：

```
=== engine d1 ===
startupMs=3379 exeKB=36 dirKB=1003
  idle cpuMs=6968.8 pct1=116.08 fps=58.3 ws=550.5 priv=344.2 procs=7
  move cpuMs=6750 pct1=84.25 fps=60 ws=490.9 priv=280.9 procs=7
  click cpuMs=6500 pct1=157.6 fps=57.7 ws=545.7 priv=315.8 procs=8
=== engine d2 ===
startupMs=337 exeKB=13.5 dirKB=13.5
  idle cpuMs=46.9 pct1=0.78 fps=4.7 ws=41.4 priv=34.8 procs=1
  move cpuMs=265.6 pct1=3.32 fps=61.5 ws=41.7 priv=35.1 procs=1
  click cpuMs=46.9 pct1=1.15 fps=17 ws=41.9 priv=35.3 procs=1
=== engine d3 ===
startupMs=312 exeKB=184 dirKB=184
  idle cpuMs=46.9 pct1=0.78 fps=4.5 ws=20.1 priv=13.9 procs=1
  move cpuMs=265.6 pct1=3.32 fps=56.6 ws=20.1 priv=13.9 procs=1
  click cpuMs=31.2 pct1=0.75 fps=17 ws=20.1 priv=13.9 procs=1
```

（首轮 D2/D3 数据与复测基本一致：D2 idle 1.3%/move 4.29%/click 3.04%，D3 idle 1.04%/move 0.98–2.54%/click 0.77–1.56%，属 15.6 ms 计时粒度内波动。）

### 结论读法

- **量级差距**：原生引擎空闲 CPU 约为 WebView2 的 1/150，移动时约 1/25，内存私有约 1/8–1/25，启动快约 10 倍，进程数 1 vs 7–8。WebView2 默认方案会长期吃掉 ~1 个核 + 300–550 MB，对「常驻托盘、始终跟随光标」的产品形态不可接受；原生 sprite 方案开销约等于一个空窗口。
- **FPS 说明**：D1 每帧 rAF 都画（即使静止），所以空闲也 58 fps、CPU 高；D2/D3 只在换帧/换位时提交（空闲进入 sleep 300 ms/帧 ≈ 4.5 fps，点击时按原动画帧时长 55–90 ms 播 ≈ 17 fps），移动时与 D1 同为 ~60 fps（D3 56.6 为 15 ms 定时器 + 测量边界抽样误差，实际观感一致）。「低 FPS」是动画节奏与惰性提交，不是卡顿；如需恒定 60 fps 可调高刷新策略（代价是 CPU 升到 D1 数百倍级别仍远低于 WebView2）。
- **C# vs Rust**：CPU 几乎完全相同（同为 GDI `UpdateLayeredWindow` 提交 + 同一 atlas memcpy），差异只有内存（Rust 20.1 MB WS / 13.9 MB 私有 vs C# 41.4 / 34.8）与二进制体积（184 KB vs 13.5 KB）。C# 的 35 MB 私有里大部分是 WinForms/.NET 基础开销——而 Cursor Butler 托盘进程本身已是 .NET 4.8 WinForms 常驻，**集成进托盘的增量内存会明显小于独立进程的 35 MB**；exe 仅 13.5 KB 是因为运行时已存在。

## 3. 还原度核对

- 图集直接来自原始 `CatRig` 渲染：黑猫、琥珀眼、白色贴纸描边、地面斜线阴影全部保留（站点原画如此；在浅色背景上白边不可见，深色背景上呈现贴纸描边，D1 在深色背景同样如此）。D2/D3 与 D1 截图并排比对（`shot_d1_crop_rgb.png` / `shot_d2_crop_rgb.png` / `shot_d3_crop_rgb.png`）：轮廓、眼睛、姿态一致；D1 额外带实时投影（`shadow` 默认开）且为矢量按 dpr 1.25 实时绘制，D2/D3 用预渲染 192 px 图集 1:1 绘制（`shadow:false` 导出，白描边与斜线阴影保留）。
- 状态覆盖：D2/D3 均跑通 idle/walk/run/sleep/pawLeft/pawRight/roll 七态状态机（左键→pawLeft、右键→pawRight、滚轮→roll、速度阈值→walk/run、静止 2.5 s→sleep，非循环动作播完回落）。其余 6 个导出状态（sit/pawBoth/stretch/spinFall/purr360/meow）已在图集中，供 Phase 2 行为表直接引用。
- 已知差距（Demo 阶段有意未做，属 Phase 2 范围）：每显示器 DPIv2 与多屏；缩放（50–200%）时的重采样与清晰度（图集按 192 固定分辨率导出，高倍缩放需要 256/384 更高清图集或双分辨率图集）；`drag/shake`、交互道具槽绘制（toy 锚点已预留）；隐藏真实光标与守护互斥协议；全屏/安全桌面自动挂起；behavior.json 数据驱动；托盘/UI 设置。
- 素材体积提示：`atlas.bgra` 13.3 MB 为未压缩原始像素，仅因 demo 省解码；正式包可用 `atlas.png`（0.5 MB）在 WIC 解码（C# 原生支持）或嵌入资源压缩，磁盘占用约 0.5–1 MB 级。

## 4. 工程踩坑记录（供后续阶段复用）

- Windows 保留端口段 9009–10024 会导致 Edge/WebView2 `--remote-debugging-port` 启动失败，调试端口用 7100–8899。
- WebView2 的 `CoreWebView2EnvironmentOptions(additionalBrowserArguments)` 显式传参时 `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS` 环境变量不生效；基准用 env `CC_BENCH_CDP_PORT` 注入 `--remote-debugging-port`（仅 D1 测量变体，产品宿主不含）。
- Rust `CreateWindowExW` 不带 `WS_VISIBLE` 时 `UpdateLayeredWindow` 虽成功但窗口不可见，需 `ShowWindow(hwnd, SW_SHOWNA)`（不抢焦点）。
- 火绒 HIPS 会静默删除 valentines 上含 `mouse_event`/`SetWindowsHookEx` 合成输入的 `.ps1` 脚本；基准改用 C# 控制台程序 `BenchHost.exe` 驱动（可执行文件与 native demo 未被拦截）。后续在 valentines 跑自动化脚本优先用 exe/内联 EncodedCommand。
- `CopyFromScreen` 截图会带上当前桌面窗口（本次为基准 cmd 黑窗）；比对用裁剪放大图即可，不依赖背景。

## 5. 推荐与门禁 G1

**推荐：混合——默认原生 sprite 引擎用 C# 进程内实现（集成进 Cursor Butler 现有 WinForms/托盘体系），保留可选的 WebView2 `web` 引擎（仅当替身包是 JS/矢量/复杂交互时按需启用，绝不做默认）。**

理由：
1. 低占用目标已达成：原生 sprite 在移动时约 3.3% 单核、静止 <1%、私有内存数十 MB 级、启动 0.3 s；比 WebView2 低 1–2 个数量级。C# 与 Rust 的差距（~20 MB 内存）相对产品整体（托盘 + WinForms + 现有功能）不显著。
2. 工程优雅：Cursor Butler 本身就是 C#/.NET 4.8，C# 引擎进程内复用现有 `UiKit`/配置/守护/`CursorLive`/热重载，不需要新增第三只 exe、IPC 协议、Rust 工具链与发布链改造（保持现有 2-exe 发布与自更新契约）；渲染与事件协议按引擎无关设计，未来若需要进程隔离或极致内存，可把渲染循环下沉为 Rust `--companion-host` 辅助进程而不改包格式。
3. 「还原度」分层：内置猫等精灵类替身走 native-sprite（192 px 图集，表情/姿态/描边与原版一致）；真正需要矢量/物理/网页互动的第三方替身走可选 web 引擎，按包声明 `engine.type`，用户可感知其额外占用并单独开关。

**备选：Rust 独立 helper（`--companion-host` 进程）+ 可选 WebView2**——内存最省（WS 20 MB / 私有 14 MB）、崩溃隔离天然，但多一只 exe、跨语言 IPC、打包/升级/NAS 发布链都要扩展；收益约 20 MB 内存与 0.5% CPU 以内。

### 待用户拍板（G1）

- 选项 A（推荐）：**C# 进程内 native-sprite + 可选 WebView2 web 引擎**（混合）
- 选项 B：**Rust 独立 helper native-sprite + 可选 WebView2 web 引擎**（混合）
- 选项 C：**仅 C# 进程内 native-sprite**（不做 web 引擎，包只支持精灵图集类替身，范围最小最省）
- 选项 D：**仅 Rust helper native-sprite**

拍板后进入 Phase 1：`companion.schema.json` 定稿、内置猫 pack（companion.json + behavior.json + atlas + toy 槽）、以及 `CatCursor` web 包向新协议迁移；Phase 1/2 完成后再过 G2（资源投放方式）与 Phase 4 前过 G3（版权策略）。
