# 迷你原版运行时（V8 + Rust）可行性验证报告（2026-12-25）

> 问题：能否"运行原版 JS 引擎（100% 原版逻辑）"但比 WebView2 轻得多？G1 讨论中用户指定先验证此路线。
> 测试物：`cat-cursor/web/app.js`（706 KB，cat-cursor 站点打包）；拆分出 0–137,991 字节的自包含引擎块（CatPose / CatRig / CatClips / CatController，138 KB），后段为站点 UI/音频。
> 工具：`cat-cursor/companion-build/mini-runtime/`（QuickJS-ng 0.19 qjs.exe、Node 24 V8、`v8` crate 158.1.0 嵌入 Rust、harness 脚本）。

## 1. 验证结果：✅ 可行（关键技术点全部通过）

| 验证点 | 结果 | 证据 |
|---|---|---|
| 引擎可脱离浏览器运行 | ✅ 138 KB 引擎块为纯 JS，仅 2 处 `document`（在 `attach()` DOM 监听里，可不用）；核心 pose/draw/controller 零 DOM/网络依赖 | `engine_fixed.js`（补外层 IIFE 闭合即可解析） |
| 原版控制器可直接驱动（100% 原版交互） | ✅ `CatController.create({x,y,scale,reducedMotion})` → `setBounds / pointerMove(x,y,t) / press(side,x,y,t) / scroll(dx,dy,t) / meow(loud) / grab({height,dy}) / drop() / trigger(name) / update(dt) / pointerLeave / setScale / setLoading / setReducedMotion / on("state"|"hit"|"meow")` | Node 实测：`update(0.016)` 返回 `{pose,x,y,scale,state,hotspot,grip,away}`；move→walk、press("left")→pawLeft、scroll→roll 状态自动切换；弹簧追逐/步态/受击/抓取/摇晃检测都在原版 controller 内 |
| Canvas2D API 面 | ✅ 极小：**15 个方法** `arc beginPath bezierCurveTo closePath fill lineTo moveTo quadraticCurveTo restore rotate save scale stroke transform translate`；**6 个属性** `fillStyle strokeStyle lineWidth lineCap lineJoin globalAlpha`；外加 `getTransform()`（引擎用它取缩放）；颜色仅 `#hex` 与 `rgba()`；**无** `fillText/渐变/图片/阴影/滤镜/composite`（MEOW/Zzz 气泡都是路径绘制） | 208 帧全 13 动作录制统计；tiny-skia 全部可覆盖 |
| JS 引擎速度 | ⚠️ QuickJS **不可用**（64 ms/帧，仅 JS 无光栅）；✅ **V8 内嵌可用**（Rust `v8` crate 158.1.0）：混合 600 帧 1.52 s ≈ **2.5 ms/帧**（walk 2.0 / roll 1.9 / idle 1.9 ms） | `v8smoke` 输出（与 Node V8 2.98 ms 同级） |
| 资源占用（V8 内嵌实测） | 初始空 V8：WS 7.9 MB / 私有 3.1 MB；运行引擎 600 帧后：**WS 38.1 MB / 峰值 43.9 MB / 私有 24.1 MB**、单进程；exe 44.8 MB（静态链接 V8，release，可再 strip/LTO 压缩） | `v8smoke.exe` 进程内 `K32GetProcessMemoryInfo` |

## 2. 对比表（实测 + 标注估计）

| 指标 | WebView2 原版（D1 实测） | **迷你原版运行时（V8+tiny-skia，实测 JS 侧）** | Rust 精灵（D3 实测） |
|---|---:|---:|---:|
| 还原度 | 100%（原版页面） | **100% 原版逻辑**（同一份 CatRig/CatClips/CatController）+ 光栅器细微差异待对拍 | ~85–90%（8 方向烘焙） |
| 进程数 | 7–8 | **1** | 1 |
| 私有内存 / WS | 281–344 MB / 490–551 MB | **24 MB / 38 MB**（+ 光栅/窗口估计 +5–10 MB） | 14 MB / 20 MB |
| 空闲 CPU（单核%） | 116% | **估计 20–35% 活跃（JS 2.5 ms/帧 + 光栅估计 1–3 ms/帧，60 fps）；空闲可降帧** | 0.8% |
| 启动 | 3.4 s | **估计 ~0.3–0.5 s**（V8 init+编译） | 0.04 s |
| 发布体积 | 宿主 1 MB（依赖系统 WebView2） | **exe ~45 MB**（V8 静态链接；strip/LTO 后可降） | 190 KB + 图集 5.4 MB |

## 3. 仍需实现与风险

1. **Canvas2D→tiny-skia 光栅器**（约 300–500 行 Rust）：路径构建（move/line/quad/cubic/arc）、变换栈、nonzero 填充、描边（lineWidth/round cap/join）、globalAlpha、颜色解析、save/restore；与浏览器逐帧像素对比调校（抗锯齿/描边连接处可能有细微差异）。**建议第一步就做像素对拍原型确认观感**。
2. **驱动与输入映射**：LL 鼠标钩子 → `pointerMove/press/scroll/grab/drop/meow`；`grab/drop` 对应按住拖动；`update(dt)` 60 Hz；`frame` → `CatRig.draw(ctx, frame.pose, {x:frame.x,y:frame.y,scale:frame.scale,view:[0,0,W,H]})`。
3. **窗口/系统集成**：透明叠层（UpdateLayeredWindow + DIB BGRA）、17 槽光标隐藏/恢复（从 CatCursor C# 移植）、守护协作、全屏/安全桌面挂起、托盘死亡自恢复、设置（缩放/隐藏光标/开关）。
4. **音效**：原版喵叫 mp3 内嵌在站点段（`JV={meow1:"SUQz..."}`），可提取后由 Rust 播放（Media Foundation / minimp3 类方案）；v1 可先静音。
5. **扩展设置的边界**：原版 controller 没有"道具槽/方向/距离/热点提示"概念（那是精灵引擎的扩展）；原版模式支持：开关、大小（setScale）、隐藏光标（replace/follow）、音效；原版站点的"毛线球玩具"（Play 页 `oA` 物理球，可交互）是站点代码，可后续选择移植。
6. **版权（G3 不变）**：运行原版 JS 与 WebView2 相同——仅个人使用无碍，公开分发需原作者授权或替换。
7. **工期估计**：光栅对拍原型 ~1 天；完整迷你原版运行时（含叠层/输入/隐藏光标/设置/打包）约 **7–12 天**。

## 4. 光栅原型对拍结果（`rt/`，2026-12-26）

在 `rt/` 实现了最小原型：V8 载入 engine_fixed.js + runtime.js（Canvas2D shim），`CatController.create/update/pointerMove/press/scroll` 驱动，token 流交给 Rust tiny-skia（fill_path/stroke_path）光栅化。同一脚本化场景（150 帧：移动→左键→滚轮→反向移动→右键）分别跑：
- 参考：Edge 浏览器真实 Canvas2D 渲染（`out_ref/ref_*.png`）
- 原型：V8+tiny-skia（`out_rt/rt_*.png`）

| 指标 | 结果 |
|---|---|
| 控制器状态事件序列 | **完全一致**：`walk → pawLeft(hit:left) → idle → roll → idle → run → walk → idle → walk → pawRight(hit:right) → idle` |
| 像素差（12 采样帧，合成到同背景） | 平均绝对差 **0.26 / 255**；静止/行走帧 0.05–0.07（max 38–55），动作帧最大 1.50（滚动/拍击的 AA 边缘）；无任何结构性差异（并排图 `evidence-local/r9q-mini-spike/cmp_*.png`：左=tiny-skia、中=Edge、右=差值×4） |
| 性能（150 帧含每帧脚本编译+文本解析） | 总 **6.24 ms/帧**（JS 3.90 ms/帧 含逐帧 `Script::compile` 与字符串序列化；光栅+解析 1.87 ms/帧）；V8 init 2 ms、引擎编译 52 ms；优化调用方式后可再降 |
| 原型内存 | 运行 150 帧并保存 PNG 后 WS 94.7 MB / 私有 80.8 MB（含逐帧脚本编译与 PNG 编码的峰值；正式版复用/预编译后应显著低于此，需在 product runtime 复测） |

结论：**光栅还原度与性能均达标**（肉眼无差异、60fps 预算内）；剩余均为工程化工作。

## 5. 结论

「原版 + 比 WebView2 轻得多」**成立且已验证（含像素对拍）**：把浏览器换成 **Rust 内嵌 V8（JS ~2.5–3.9 ms/帧）+ tiny-skia 2D 光栅器（~1.9 ms/帧）**，原版 138 KB 引擎与控制器原样运行，内存约为 WebView2 的 1/10、单进程、启动快约 10 倍；代价是 ~45 MB exe、实现 ~1 周、光栅细节已对拍无肉眼差异。QuickJS 因性能不足出局。

**G1 已拍板（2026-12-26）**：采用「迷你原版运行时」实施（Rust 内嵌 V8 + tiny-skia，跑原版引擎/控制器）。

## 6. Companion 引擎 MVP（`cursor-butler/companion/`，2026-12-26）

已实现并可运行：`JadeCursorCompanion.exe`（Rust 单 exe，45 MB，内嵌 V8 + tiny-skia + 原版 engine.js + runtime.js）。
- 叠层：`WS_EX_LAYERED|TRANSPARENT|TOOLWINDOW|NOACTIVATE|TOPMOST` + `UpdateLayeredWindow`，窗口 431×431（随大小 50–200% 自适应），原版控制器以桌面物理坐标为世界，猫按弹簧物理追逐指针并自由移动。
- 输入：`WH_MOUSE_LL` 左键点击→`press('left')`、右键→`press('right')`、滚轮→`scroll`、按住拖动→`grab/drop`；指针 60 Hz 轮询 `pointerMove`（摇晃检测由原版控制器内部完成）。
- 设置：`HKCU\Software\JadeCursor\Companion\Settings\<id>`（Mode/Scale/HotspotHint，500 ms 轮询热生效）+ CLI 覆盖；状态文件 `status.txt`（pid/mode/holdsCursor/suspended/state/frames/fps/wsMB…）。
- 光标隐藏：移植 CatCursor 的 17 槽 `CreateCursor+SetSystemCursor` / HKCU 方案+DPI 桶 `LoadImage+SetSystemCursor` 恢复；安全桌面（OpenInputDesktop）与全屏前台自动挂起并恢复光标；owner-pid 监控（托盘退出自动恢复光标并退出）；`--restore` 应急恢复。
- 性能（Float32Array 命令流，零逐帧大字符串分配后，valentines 实测）：启动 ~0.13 s、62–63 fps、WS 44 MB、私有 28–37 MB、空闲 CPU 40.8% 单核（sleep 仍 60 fps 全量重绘）；replace 隐藏 17/17 → 退出恢复 17/17，`JadeCursorTray --self-check` 17/17 ok；注入器触发原版交互事件 run/walk/roll/pawLeft(hit:left)/sit/lieDown/sleep 全部正常。详见 `evidence-local/r9q-companion-mvp/README.md`。
