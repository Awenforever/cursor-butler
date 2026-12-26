# 光标替身协议（Companion Spec v0.7 · 2026-12-26 增补）

> v1.3（2026-12-27 v7.0.0 小精灵）：新增**纯矢量替身**形态——`companion.json` 不写 `atlas`/`cols`/`rows`，`fairy.js` 只用 Canvas 2D 路径/渐变/描边原语（helper opcode 0–16，与内置猫引擎同一条 tiny-skia 管线），每帧由 JS 侧姿势骨架重画全部部件，不需要 opcode 20/21；单帧提交约 400–600 条路径/填充指令，480×480 仿真 60.7 fps / WS 43 MB；无需 helper 升级（helper ≥ v4.6.0 即可）。

> v1.2（2026-12-27 v5.1.0）：helper 新增 **opcode 21 纹理 3D 网格光栅**：`21, ntri, flags, ntri×3×[x,y,z,u,v,r,g,b,a,pad]`；纹理为 companion.json `atlas` 指定的整张 premultiplied RGBA 图集 PNG（1024×1024），UV 0..1 双线性采样（texel-center + clamp），顶点色乘入纹理色作亮度/色调，out_a=texA×va，straight-over 预乘混合；`va>=0.998 || write_z` 写 Z；不透明贴图三角须 alpha≥254（进入写 Z pass），半透明（翼/脸壳/眼睑）按 zsum 远→近排序后不写 Z。opcode 20/21 均改为增量重心扫描线（边缘函数与 z/rgb/a/u/v 逐像素步进）。小精灵 v6.1.0 需 atlas=`fairy_tex.png`、cols/rows=1；opcode 12/17/18/20 保留兼容。需 helper ≥ v5.1.0。

> v1.1（2026-12-26 v5.0.0）：helper 新增 **opcode 20 3D 网格光栅**：`20, ntri, flags, ntri×3×(x,y,z,r,g,b,a)`；Raster 维护与 pixmap 等大的 `zbuf`，flags bit0 清 Z / bit1 写 Z；逐像素重心插值 z/rgb/a，`z > zbuf` 通过，straight color over 预乘 pixmap 混合；`fairy.js` v6.0.0 改为真 3D 网格骨架（约 3000 三角面/帧，无纹理/无图集），JS 内完成几何生成、相机 yaw/pitch/roll、2-bone IK、Gouraud 顶点光照与 alpha 排序，再经 sink.mesh 提交；不透明一次提交（清+写 Z），半透明（翼/内衬/腮红/影）排序后不写 Z 叠加；opcode 12/17/18 保留兼容。需 helper ≥ v5.0.0。

> v1.0（2026-12-26 v4.9.0）：小精灵 v5.0.0 改为真·分层切图：部件图集 `fairy_parts.png`（1820×1820，cols=7 views × rows=7 layers：[wingL, wingR, legL, legR, freeArm, staffArm, base]），`fairy.js` 用既有 opcode 12（sink.sprite）按图层中心/旋转绘制每个切图层，按关节 pivot 计算 C' = C + R(rot)·(P - R(ang)·P + T) 实现绕肩/髋/背的旋转平移；底图被遮挡处离线补色；不再依赖 opcode 17/18（保留兼容）；helper `blit_atlas` 去除整图 atlas 拷贝（每帧每层 13MB memcpy），分层 7 层渲染 30–37 fps / 真机 63 fps；companions.json 需 atlas=fairy_parts.png rows=7。

> v0.9（2026-12-26 增补）：helper 新增 opcode 18 `warped sprite + limb parts`（在 opcode 17 基础形变上叠加最多 4 个软边椭圆 puppet-warp 部件：`[cu,cv,ru,rv,pu,pv,ang,du,dv]`，以 `w= smooth01((1-r)/0.55)` 在 ROI 内绕 pivot 逆向旋转/平移），供小精灵 v4.0.0 做权杖手臂绕肩抬臂施法、前视垂手反向摆动、双腿绕髋踢蹬；opcode 17 保持兼容；Companion 构建 45,797,376 B。

> v0.8（2026-12-26 增补）：PawCursor 3D 猫（MIT）以 `JadeCursorPaw.exe --companion --coat N --scale P --sound 0|1 --yarn 0|1 --reg-id <id> --owner-pid <pid> --status <file> --log <file>` 接入；替身 id `paw-black/paw-orange/paw-white/paw-calico/paw-silver-tabby/paw-mackerel/paw-siamese/paw-tuxedo/paw-ragdoll/paw-blue/paw-golden/paw-silver`（12 花色），`Mode` 强制 follow、`hint=off`、`holdsCursor=0`，status 字段同现有 CompanionStatus（含 state/frames/fps/wsMB）；PawSound/PawYarn 每 400ms 轮询注册表热生效，`--companion-setting` 支持 `sound=on|off,yarn=on|off`；CLI `--companion-use <id>` 经托盘 WM_APP_COMPANION_SWITCH 在托盘进程内启停；列表顺序 猫→已装替身→12 只 3D 猫；对比报告 `docs/PAWCURSOR-COMPARISON.md`

> v0.7（v4.8.0）：小精灵 v3.0.0 恢复 N2 原画图集（`atlas/cols/rows`，7×260×260）并使用 helper 新 opcode 17 `warped sprite`（idx,cx,cy,w,h,alpha,rot,flap,sweep,wingOpen,sway,swayPhase,skirt,skirtPhase,bend）做翼/发丝/裙摆/弯曲形变；opcode 13–16 渐变保留；v2.0.0 纯矢量形象废弃。

> v0.6（v4.8.0）：`HotspotHint = on|off`（默认 on，旧 auto/always→on，开启即覆盖鼠标主题，与 Mode 解耦）；Canvas2D 渐变 opcode 13/14（线性/径向填充）与 15/16（线性/径向描边）—— `createLinearGradient/createRadialGradient/addColorStop`；小精灵 v2.0.0 改为程序化 2.5D 骨架 + 11 态动作控制器；helper 调试 `--sim fairy --dump-frames <dir> --dump-interval <ms>`（确定性 19.7s 交互时间线）；UI 栅格/字阶与内置名称「猫」。


> v0.6（v4.8.0）：`HotspotHint = on|off`（默认 on，旧 auto/always→on，开启即覆盖鼠标主题，与 Mode 解耦）；Canvas2D 渐变 opcode 13/14（线性/径向填充）与 15/16（线性/径向描边）—— `createLinearGradient/createRadialGradient/addColorStop`；小精灵 v2.0.0 改为程序化 2.5D 骨架 + 11 态动作控制器（`companion.json` 不再含 atlas；`fairy.js` 自包含）；helper 调试 `--sim fairy --dump-frames <dir> --dump-interval <ms>`（确定性 19.7s 交互时间线）；UI 栅格/字阶与内置名称「猫」。

> v0.5（v4.7.0 demo 迭代 2）：精灵图集 opcode 12 + `companion.json` `atlas/cols/rows/preview`；`--preview x y w h --preview-hwnd` 舞台预览模式（runtime `preview:1` 固定 ox/oy=0，坐标相对舞台，不隐藏光标）；`HintShape=default|ring|wand-a..d|star-a..d`（内嵌 8 张 Gemini 切片 PNG，默认猫 ring / 小精灵 wand-d）；界面分区与交互预览窗。
> v0.4（v4.7.0 demo）：外部替身包（`companion.json` + 入口 JS，`main`/`hint` 字段）与「小精灵 little-fairy」；`Prop_toy = yarn|mouse|paper|none`；提示配色 `HintColor=default|custom|contrast` + `HintOutline/HintFill`；小精灵 `Prop_trail=short|normal|long`；`HintStyle = ring|wand`（tiny-skia 矢量渲染）；设置按当前生效替身绑定（通用继承）。
> v0.3（v4.6.1）：原版站点「毛线球」玩具（oA 物理球、第二叠层窗口、`Prop_toy`、Canvas2D `ellipse/clip` 与 opcode 9/10/11、12 段 header）。
> 架构决策（G1 拍板）：采用「迷你原版运行时」——Rust helper 内嵌 V8 + tiny-skia 运行原版 cat-cursor 引擎（100% 原版交互逻辑），放弃 WebView2 与精灵图集方案。本文档是 v4.6.0/v4.6.1 实现所遵循的协议。

## 1. 总体架构

```
┌───────────────────── Cursor Butler (JadeCursorTray.exe, C#) ─────────────────────┐
│ MainForm: [鼠标主题 | 光标替身]    Flyout: 光标替身开关                             │
│  ├ 替身列表（CompanionList：内置「猫光标」+ 已装替身；单一生效，开关即切换）          │
│  ├ 精细设置：运行模式(替换光标|跟随光标) / 大小(50–200%) / 热点提示(关|自动|常开) / 玩具(毛线球|无)│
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
│  ├ js/runtime.js Canvas2D shim（18 方法 + 6 属性 + clip mask）→ 预分配 Float32Array 命令流 │
│  ├ 毛线球玩具（v4.6.1）：原版站点 oA 物理球移植，第二叠层窗口 JadeCursorCompanionBall      │
│  └ tiny-skia 光栅器（fill/stroke/变换/全局 alpha/clip mask；与原版浏览器逐帧平均绝对差 0.26/255）│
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
- **Canvas2D 子集**：`save restore translate scale rotate transform beginPath closePath moveTo lineTo quadraticCurveTo bezierCurveTo arc ellipse fill stroke clip getTransform`；属性 `fillStyle strokeStyle lineWidth lineCap lineJoin globalAlpha`；颜色 `#hex`/`rgb()`/`rgba()`/基础命名色。`ellipse`/`clip`/`save`/`restore` 为 v4.6.1 毛线球绘制新增（猫本体不依赖）。
- **命令流（零分配）**：猫 `Float32Array(131072)`、毛线球 `Float32Array(32768)`；opcode：`1=M x y, 2=L x y, 3=Q cx cy x y, 4=C 6 值, 5=Z, 6=B, 9=clip(rule), 7=F r g b a rule, 8=K r g b a width cap join, 10=save, 11=restore`（clip 激活时填充/描边先画到 scratch 再按 mask 合成）。
- **帧 header（v4.6.1，12 段）**：`next(dt, draw)` 返回
  `state|x|y|scale|hsx|hsy|ox|oy|W|H|nCat|toyFields`；
  `toyFields` = `toy,bx,by,bw,bh,inFront,nBall`（任意玩具激活；v4.6.1 曾用 `yarn,…`，helper 两者兼容）或 `none,0,0,0,0,0,0`（`bx/by/bw/bh` 为球叠层窗口矩形，`inFront` 决定球窗口相对猫窗口的 z-order，`nBall` 为球命令流浮点数个数）。
  `draw===false` 时仅执行 `ctrl.update(dt)`（并推进未抓取球的物理），返回 `skip`，不产出任何绘制命令（sleep 隔帧降 CPU 用）。
- **提示环（v4.8.0）**：`HotspotHint`（on | off，默认 on；旧 auto/always 归一为 on；on 时无论 replace/follow 都显示并覆盖鼠标主题）。样式 `HintStyle`：`ring`（默认圆形光圈：红圈 `#FF3B30` + 白填充 `#FFFFFF`，半径 5.8px、描边 2.1px、带柔光；`tiny-skia` 抗锯齿绘制在猫/精灵位图之上）；`wand`（小精灵：星形端点即光标热点 + 红白条纹棒身 + 蝴蝶结 + 小星点）。配色 `HintColor`：`default`（红圈白底）/ `custom`（`HintOutline`/`HintFill` 十六进制颜色）/ `contrast`（每 150 ms 或光标移动 >3px 时用 `GetPixel` 采样光标周围 12 点背景：暗底白、亮底黑边白芯、彩底取反色 + 黑/白描边；采样失败按暗底回退）。

### 2.1 玩具（v4.6.1 / v4.7.0）

- **来源**：原版站点 Play 页的毛线球物理（`oA`）逐行移植到 `runtime.js`，非引擎块内容。常量 `VA = sin(CatRig.ELEVATION)=0.37460659`、`COZ = cos(ELEVATION)=0.92718385`；球态 `{x,z,y,vx,vz,vy,r,tail[15],m[9]}`。
- **世界与边界**：`oA.bounds(0, WW, 0, WH, worldScale, reset)`，初始 `x=0.74W, z=0.78H/VA`，`r=17×scale`（100% 时 ≈24.4 px）；`resize` 时按 `reset=false` 重算边界；球窗口边长 `ballWin = ceil(r×6.5+40)`（100% 时 199 px，窗口 `JadeCursorCompanionBall`，同一窗口类，独立 layered 窗口 + 独立 `UpdateLayeredWindow`）。
- **玩具类型**（`Prop_toy = yarn | mouse | paper | none`，默认 `yarn`）：
  - `yarn` 毛线球：`oA.draw`（黄球 + 白描边 + 黏线 clip + 尾线）。
  - `mouse` 小老鼠：灰鼠 + 粉耳 + 粉尾（沿 `tail` 链）+ 胡须；每 1.6–4.0 s 若猫在 280 px 内且球速 <30，向远离猫方向随机窜逃（冲量 360–580）。
  - `paper` 纸团：不规则皱纸球多边形 + 折痕线，不画尾线。
  - 三者共用 `oA` 物理与拍击/带球/抓取/拖拽/抛掷交互及 `inFront` 层级；`pointerUp`/`toyHit`/`toyDribble` 对任意激活玩具生效。
- **物理**：`oA.step(dt, held)`（摩擦、边界反弹、重力、尾部约束）、`oA.carry(x,z,dt)`（被拖动时跟随猫 grip）、`oA.center()`、`oA.push(dvx,dvz,dvy)`。
- **交互**（左键按下/抬起由 helper 路由到 `__rt.pointerDown/pointerUp`，命中返回 `'toy'`，则不进入抓猫拉伸检测）：
  - **拍击推球**：原版控制器 `hit` 事件 → `toyHit`（按屏幕空间距离 `dpx ≤ r+26×scale` 命中；球受推力 `(760+160×scale)`，both 方向 ×1.4；点击玩具附近未拖动 → `ctrl.press('left')`）。
  - **身体带球**：`toyDribble(dt)`（猫移动碰到球时推球）。
  - **抓取拖动**：指针命中（球心 `r+14` / 移动球 `r+130` / 尾部 ≤12）→ 按住 220 ms 或移动 >4 px 触发 `ctrl.grab({height:r×1.45/scale, dy:r×COZ})`；拖动中按 grip 用 `oA.carry` 硬跟 + 0.3 s 过渡；松手 `ctrl.drop()` 并按速度限幅（<60 清零、>1100 缩放）抛球。
  - **前后层级**：`inFront = !held && (ball.z×VA > cat.y)`；helper 用 `SetWindowPos` 在球窗口置顶/置底间切换。
- **开关**：`Prop_toy`（默认 `yarn`，500 ms 热生效）。`*→none`：立即 `ShowWindow(ball,0)` 隐藏球窗口；`none→*`：`oA.bounds(..., true)` 重置球位并重新显示；`yarn↔mouse↔paper` 保留当前位置。启动即 `none` 时球窗口创建后保持隐藏。挂起（锁屏/全屏/安全桌面）时球窗口与猫窗口一同隐藏，恢复后按需重新显示。
- **调试**：helper CLI `--toy`、`--dump <dir>`（退出前写 `cat.bgra/cat.txt` 与 `ball.bgra/ball.txt` 原始帧）。

### 2.2 外部替身包（v4.7.0）

- **包结构**：zip 根（或子目录）含 `companion.json` + 入口 JS；`companion.json`：`{id,name,version,summary,engine,main,hint}`。`main` 默认 `companion.js`；`hint` 为 `ring|wand`（默认 `ring`）。安装到 `%LOCALAPPDATA%\JadeCursor\Companions\<id>\`，注册表 `Companions\<id>` 写入 `Name/Version/Summary/Engine/Root/Main/HintStyle/Builtin=0`。
- **加载**：helper 启动参数 `--reg-id <id>`；`id == "cat-cursor"` 用内嵌 `engine.js+runtime.js`；否则从注册表 `Companions\<id>\Root` + `Main`（缺失时回退读 `<Root>\companion.json` 的 `main`/`hint`；`--comp-dir` 可覆盖 Root）读取 JS 并在 V8 执行。外部 JS 必须实现与 `runtime.js` 相同的 `globalThis.__rt` 合约：`f32buf/btoybuf/init/resize/next/setToy/setSetting/move/press/scroll/grabH/drop/pointerDown/pointerUp/events/state`。外部替身窗口基准 340（猫为 300）→ 100%@125% DPI 约 587 px。
- **小精灵 little-fairy（v1.1.0，演示包）**：`cursor-themes/companions/little-fairy/{companion.json,fairy.js,fairy_atlas.png,preview.png}`，发布资产 `little-fairy-companion-v1.1.0.zip`。`companion.json` 增 `atlas/cols/rows/preview`（7 方向图集 260×260×7，`atlas` PNG 由 tiny-skia 解码为 `Raster.atlas`；JS 通过 `setSetting('atlas','1')` 切换精灵绘制）。程序化矢量回退（无图集时）仍保留；流光粒子尾迹（`Prop_trail=short|normal|long`）、`press('left')` 魔法光点路径/爆裂、`hint:wand`（默认 `wand-d`）。
- **命令流 opcode 12（精灵合成）**：`12, idx, cx, cy, w, h, alpha, rot`；`Raster` 从 `atlas` 取 `idx` 格（`cols×rows`），双线性采样 + 旋转/缩放/alpha 预乘合成到 `pixmap`；未知 idx 取模回绕；无 atlas 时忽略。
- **预览模式**：helper `--preview <screenX> <screenY> <w> <h> --preview-hwnd <hwnd>`；`runtime.init({...,preview:1})`（`ox/oy` 固定 0，世界坐标=舞台像素），helper 强制 follow 不隐藏光标、窗口定位到舞台矩形并顶层显示；仅处理舞台内指针/按键，窗口销毁(每 300ms `IsWindow`)或托盘关闭时退出。

### 2.3 设置归属（v4.7.0）

- **通用设置**（常驻、所有替身可见）：`Mode` / `Scale` / `HotspotHint` / `HintColor` / `HintOutline` / `HintFill`。
- **专用设置**（与当前生效替身绑定，仅该替身显示）：`cat-cursor` → `Prop_toy`；`little-fairy` → `Prop_trail`；其他外部替身 → 无专用项。
- **热点样式 `HintShape`**（通用，v0.5）：`default`（按替身 metadata：ring→圆环、wand→`wand-d`）/ `ring` / `wand-a..d`（4 款仙女棒）/ `star-a..d`（4 款星芒彗尾）；8 张切片 PNG 内嵌于 helper（`companion/assets/hint_*.png`，160×160，星体在左上约 (0.30,0.30) 作为热点锚点，画布尺寸 `58 × max(1,dpiScale)` px）；`HintColor/HintOutline/HintFill` 仍用于圆环与反差色。主窗「热点样式」按钮打开 `GlassHintStyleForm`（9 样式可视化 + 配色 默认/自定义/反差色 + 轮廓/填充取色器）。
- 存储仍按 `Settings\<id>` 分键；托盘 `SetActive` 切换到尚无 `Settings\<id>` 的替身时，自动把当前生效替身的通用设置复制过去（专用键取该替身默认值）；UI 只读写当前生效替身。

## 3. 配置与状态

```
HKCU\Software\JadeCursor\Companion
  Enabled       REG_DWORD 0|1          总开关（默认 0，旧用户升级后保持关闭；主窗口左下「启用光标替身」）
  Active        REG_SZ    <id>          当前应用（生效）的替身 id（默认/内置 "cat-cursor"）
  Settings\<id>
    Mode        REG_SZ    replace|follow   （默认 replace）
    Scale       REG_DWORD 50..200          （默认 100）
    HotspotHint REG_SZ    off|auto|always  （默认 auto）
    HintColor   REG_SZ    default|custom|contrast （默认 default）
    HintOutline REG_SZ    #RRGGBB          （默认 #FF3B30）
    HintFill    REG_SZ    #RRGGBB          （默认 #FFFFFF）
    Prop_toy    REG_SZ    yarn|mouse|paper|none （cat-cursor；默认 yarn）
    Prop_trail  REG_SZ    short|normal|long     （little-fairy；默认 normal）
  Companions\<id>  Name, Version, Summary, Engine, Root, Main, HintStyle, Builtin(0|1)
```
- helper 每 500 ms 轮询 `Settings\<id>` 热生效（Mode 切换立即隐藏/恢复光标；Scale 重建画布与叠层尺寸；Toy/Trail/HintColor 立即生效）。
- 主窗口替身页：列表卡片 [应用] / 「使用中」；「替身库」按钮打开 `ThemeStoreForm(startMode=1)`，支持 [安装]/[更新]/[应用]/[移除]；左下总开关控制 `Enabled`。
- CLI：`JadeCursorTray.exe --companion-setting <id> mode=..,scale=..,hint=..,hintcolor=..,outline=#RRGGBB,fill=#RRGGBB,toy=..,trail=..`；`--companion-status` 输出含 `hintColor/outline/fill/toy/trail`。
- helper 调试 CLI：`--comp-dir <dir>`、`--autocast <ms>`、`--hintcolor/--outline/--fill/--trail`、`--toy yarn|mouse|paper|none`、`--dump <dir>`。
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

- v4.6.1 已移植原版站点的毛线球玩具（`oA`）并纳入 `Prop_toy` 设置与主窗「玩具」行；v4.7.0 增加小老鼠/纸团玩具、外部替身包与小精灵、提示配色/反差色/仙女棒；音效（喵叫 mp3）仍未接入；热点提示「3D 小鸟」形态暂缓；原版控制器仍不含「道具槽 / 方向 / 距离 / 键盘交互」设置（这些是早期精灵方案的概念，未采用）。
- `engine.js` 为 cat-cursor（@bitan_builds）原版代码；**仅个人使用**，公开发布需授权或替换自绘引擎（G3 门禁）。
- 多显示器混合 DPI、UWP 全屏为尽力项（valentines 单屏未覆盖）。
