# 光标替身协议（Companion Spec v0.2 · 2026-12-26 定稿）

> 架构决策（G1 拍板）：采用「迷你原版运行时」——Rust helper 内嵌 V8 + tiny-skia 运行原版 cat-cursor 引擎（100% 原版交互逻辑），放弃 WebView2 与精灵图集方案。本文档是 v4.6.0 实现所遵循的协议。

## 1. 总体架构

```
┌───────────────────── Cursor Butler (JadeCursorTray.exe, C#) ─────────────────────┐
│ MainForm: [鼠标主题 | 光标替身]    Flyout: 光标替身开关                             │
│  ├ 替身列表（CompanionList：内置「猫光标」+ 已装替身；单一生效，开关即切换）          │
│  ├ 精细设置：运行模式(替换光标|跟随光标) / 大小(50–200%) / 热点提示(关|自动|常开)     │
│  ├ ThemeStoreForm: [鼠标主题 | 光标替身]（companions.json 三路并发）                 │
│  └ CompanionService（JadeCursorCompanion.cs）                                      │
│      ├ 配置：HKCU\Software\JadeCursor\Companion                                    │
│      ├ 启停/监管：启动 JadeCursorCompanion.exe --reg-id <id> --watch-reg             │
│      │            --owner-pid <trayPid> --status <file> --log <file>               │
│      ├ 守护协作：Companion.HoldsCursor（跨进程读状态文件）→ GuardTick/OnSession/    │
│      │            ApplySize/--self-check 让位                                       │
│      └ 崩溃恢复：helper 意外退出 → ApplyDesired() 恢复主题光标 + 自动重启(≤3/分)     │
└────────────────────────────────────────────────────────────────────────────────────┘
                     │ registry 设置  ▲ status 文件
                     ▼                │
┌────────────── JadeCursorCompanion.exe (Rust 单文件, 45 MB, 零运行时依赖) ───────────┐
│ V8 158 (JS 2.5–3.9 ms/帧)                                                           │
│  ├ js/engine.js  原版 cat-cursor 138 KB 引擎块（CatPose/CatRig/CatClips/CatController）│
│  └ js/runtime.js Canvas2D shim（15 方法 + 6 属性）→ 预分配 Float32Array 命令流      │
│ tiny-skia 光栅器（fill/stroke/变换/全局 alpha；与原版浏览器逐帧平均绝对差 0.26/255）│
│ 透明叠层 WS_EX_LAYERED|TRANSPARENT|TOOLWINDOW|NOACTIVATE|TOPMOST + UpdateLayeredWindow│
│ 输入：WH_MOUSE_LL（左键/右键/滚轮/横滚）+ 60 Hz GetCursorPos 轮询 → 原版控制器方法  │
│ 系统：17 槽光标隐藏/恢复（HKCU 方案 + DPI 桶）、安全桌面/锁屏(LockApp/LogonUI+WTS)  │
│      /全屏前台 自动挂起、托盘死亡(owner-pid)自恢复退出、--restore 应急恢复          │
└────────────────────────────────────────────────────────────────────────────────────┘
```

## 2. 引擎运行时协议

- **世界坐标**：桌面物理像素；Controller bounds = 主屏 `SM_CXSCREEN × SM_CYSCREEN`；指针 `GetCursorPos` 物理像素（进程 `SetProcessDPIAware`）。
- **尺寸**：`effScale = 1.15 × (dpi/96) × (Scale% / 100)`；叠层窗口边长 `clamp(round(300 × effScale), 240, 900)`；窗口左上 = `(round(catX − W/2), round(catY − H·0.66))`，由 runtime.js 在 `next()` 内计算并随 header 返回。
- **驱动**：
  - `__rt.init({x,y,scale,bw,bh,w,h})` → `CatController.create({x,y,scale,reducedMotion:false})` + `setBounds` + `setScale`
  - `__rt.resize(w,h,scale)` → 设置画布尺寸 + `ctrl.setScale(scale)`
  - 指针移动（坐标变化时）→ `ctrl.pointerMove(x,y,tMs)`（`tMs = GetTickCount64`）
  - 左键：DOWN 记录起点；UP 时若未拖动 → `ctrl.press('left', x,y,t)`；拖动（位移 > 6px）→ `ctrl.grab({height:2, dy:0})`，释放 → `ctrl.drop()`
  - 右键 DOWN → `ctrl.press('right', x,y,t)`
  - 滚轮 → `ctrl.scroll(0, delta, t)`；横滚 → `ctrl.scroll(delta, 0, t)`
  - 每帧（~60 Hz，dt ∈ [1/240, 1/20] s）→ `ctrl.update(dt)` → `CatRig.draw(ctx, fr.pose, {x: fr.x−ox, y: fr.y−oy, scale: fr.scale, view:[0,0,W,H]})`
  - 摇晃（purr360/spinFall）、双击等由原版控制器内部检测（`pointerMove` 历史）；`meow` 可通过 `ctrl.meow()` 扩展。
- **Canvas2D 子集**（全 13 动作×8 方向实测仅此）：`save restore translate scale rotate transform beginPath closePath moveTo lineTo quadraticCurveTo bezierCurveTo arc fill stroke getTransform`；属性 `fillStyle strokeStyle lineWidth lineCap lineJoin globalAlpha`；颜色 `#hex`/`rgb()`/`rgba()`/基础命名色。
- **命令流（零分配）**：`Float32Array(131072)`；opcode：`1=M x y, 2=L x y, 3=Q cx cy x y, 4=C 6 值, 5=Z, 6=B, 7=F r g b a rule, 8=K r g b a width cap join`；`next(dt, draw)` 返回 `state|x|y|scale|hsx|hsy|ox|oy|W|H|n`（draw=false 时返回 `skip`，仅调用 update 不重绘——sleep 状态隔帧重绘降 CPU）。
- **提示环**：`HotspotHint`（off | auto=replace 模式显示 | always）在指针屏幕位置绘制琥珀色圆环（r=6, 2px, α=0.95）。

## 3. 配置与状态

```
HKCU\Software\JadeCursor\Companion
  Enabled       REG_DWORD 0|1          总开关（默认 0，旧用户升级后保持关闭）
  Active        REG_SZ    <id>          单一生效的替身 id（默认/内置 "cat-cursor"）
  Settings\<id>
    Mode        REG_SZ    replace|follow   （默认 replace）
    Scale       REG_DWORD 50..200          （默认 100）
    HotspotHint REG_SZ    off|auto|always  （默认 auto）
  Companions\<id>  Name, Version, Summary, Engine, Root, Builtin(0|1)
```
- helper 每 500 ms 轮询 `Settings\<id>` 热生效（Mode 切换立即隐藏/恢复光标；Scale 重建画布与叠层尺寸）。
- helper 轮询 `Enabled`/`Active`：`Enabled=0` 或 `Active` 变为其他 id → 优雅退出（恢复光标）。CLI 也可从会话外安全关闭。
- 状态文件 `%LOCALAPPDATA%\JadeCursor\companion-status.txt`（400 ms 刷新；挂起时也写入）：
  `pid, mode, scale, hint, holdsCursor, suspended, state, frames, fps, uptimeMs, ox, oy, wsMB`。
- 日志：`companion.log`（helper）、`companion-tray.log`（托盘侧启停/崩溃记录）。

## 4. 守护与光标协作（关键）

- `Companion.HoldsCursor`（托盘）：`Enabled && helper 存活 && 状态文件新鲜 && holdsCursor=1`（兼容状态文件缺失时本地 proc + replace 推断）。CLI/`--self-check` 进程同样通过状态文件判定。
- `HoldsCursor` 为真时：`GuardTick` 直接返回；`OnSessionEvent` 不重套光标；`ApplySize` 只写配置不触碰光标；`--self-check` 输出 companion 行并跳过 17 槽校验（`result=companion/ok`）。
- 退出/切换：
  1. 托盘写 `Enabled=0`（或新 Active）→ helper 500 ms 内自检退出 → 恢复 17 槽（`cursor restored (N/17 roles @ target px)`）→ 托盘等待退出（≤2.2 s，超时 Kill）→ `ApplyDesired()` 兜底重套主题光标。
  2. 托盘被强杀 → helper 的 owner-pid 线程检测到托盘退出 → 恢复光标 → 退出。
  3. helper 崩溃/被杀 → 托盘 `Process.Exited` → `ApplyDesired()` 恢复主题光标 → 1.2 s 后自动重启（60 s 内最多 3 次）。
- 挂起：`OpenInputDesktop != Default`、全屏前台窗口、锁屏（`LockApp.exe`/`LogonUI.exe` 进程 + WTS `WM_WTSSESSION_CHANGE` LOCK/UNLOCK）→ 恢复光标 + 隐藏叠层 + 写 `suspended=1`；解除后自动恢复隐藏与渲染。

## 5. 替身商店与分发

- `cursor-themes/companions.json`：`{schema, updated, companions:[{id,name,version,summary,size,sha256,zip,preview,engine,builtin}]}`；内置 `cat-cursor`（`builtin:true, zip:""`）。
- `Net.FetchCompanionStore`：三路并发（GitHub Release `library` 资产 / raw main / NAS 镜像）取 `companions.json`。
- 第三方替身（未来，`builtin:false`）：zip 含 `companion.json`（id/name/version/summary/engine）+ 引擎 JS 文件；`Net.InstallCompanion` 下载→sha256→安全解压（禁 `..`/绝对路径/盘符，≤2048 文件，≤256 MB）→ `%LOCALAPPDATA%\JadeCursor\Companions\<id>\` → 登记 `Companions\<id>`。`Companion.Remove` 仅允许非内置；移除中/当前替身会先停用再删目录与登记。
- 软件分发：`latest.json` 增加可选 `companion_url` / `companion_sha256`；`Net.DoUpgrade` 下载并校验 → `Setup --selfupdate` 复制（存在即拷，含 `.bak`）；`Setup --install` 部署；`Setup --uninstall` 杀 helper 并清理 `Companion`/`Companions` 注册表；`tools/nas-mirror/sync.py` 镜像 `JadeCursorCompanion.exe` 与 `companions.json`。

## 6. 已知边界与版权

- 原版控制器不含「道具槽 / 方向 / 距离 / 键盘交互」；原版站点的毛线球玩具属于站点代码（不在 138 KB 引擎块内），如需可后续移植并扩展 controller 契约。
- `engine.js` 为 cat-cursor（@bitan_builds）原版代码；**仅个人使用**，公开发布需授权或替换自绘引擎（G3 门禁）。
- 多显示器混合 DPI、UWP 全屏为尽力项（valentines 单屏未覆盖）。
