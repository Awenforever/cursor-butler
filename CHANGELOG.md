# Changelog

## v5.2.0 (2026-12-27 · 界面/替身返修 + 热点提示/预览/更新链路)
- **主窗口双栏重排**：左栏固定 当前方案卡 + 设置卡，右栏统一 主题/替身 列表（标题+计数+自检/主题库(替身库)/检查更新）；标题栏右上角新增对齐的齿轮“设置”按钮，原「登录时自动启动」开关移除，移入设置窗口：开机启动 / 以服务方式启动（登录计划任务）/ 管理员权限启动（最高权限计划任务）/ 以管理员身份重启 / 检查更新。
- **主题卡片重排**：64px 预览框、标题白字加粗+版本右对齐、标签白字加粗深色底且间距 10px、显式 应用/移除；字体统一 Microsoft YaHei 粗体白字。顶部主题卡去掉「当前光标方案/用户方案/自动守护中」，改为 方案名 + 大号尺寸 + 档位并留出右侧呼吸边距；修复切页后设置卡文案残留（替身设置/声音）的刷新问题。
- **替身页**：顶部去掉「当前生效替身」，摘要/状态两行铺满卡片；列表行新增 更新（可更新时）/ 移除（非内置）按钮并支持主窗内直接更新（拉取 companions.json 比对 + 安装后重启生效）；替身库窗口支持滚轮滚动+滚动条+裁剪，底部条目与 移除/更新 按钮可见。
- **热点提示（所有替身）**：热点提示开启即抑制鼠标主题（隐藏 17 槽系统光标）只显示提示点+替身：helper 增加独立提示浮层窗口（屏幕任意位置可见，圆环/仙女棒/星芒与自定义/反差色），PawCursor 3D 猫新增 HintLayer 浮层 + 隐藏/恢复系统光标，Paw 设置新增 热点提示/热点样式，提示浮层在猫窗口置顶后重新置顶。
- **交互预览**：打开预览时自动暂停当前生效替身并强制恢复光标（Companion.BeginPreview/EndPreview），预览 helper/paw 强制显示热点提示并隐藏系统光标，预览窗内只显示预览替身+提示点；PawCursor 预览改为实时 3D 交互（--preview 区域映射/输入裁剪/区域裁切，支持拖拽毛线球）；预览关闭后恢复原生效替身。
- **滑块**：光标大小/替身大小滑块忽略鼠标滚轮，仅响应拖动与方向键。
- **版本 5.2.0**（Net/Setup）；已在 valentines 真机验证：主题/替身页、设置窗、替身库滚动与主窗内更新到小精灵 v7.0.0、猫/小精灵/Paw 实时预览抑制与提示点、滑块滚轮忽略。
- **热点提示持续抑制光标（返修「抑制一会儿后鼠标又出现」）**：根因是外部调用 `SystemParametersInfo(SPI_SETCURSORS)`（换主题、系统/第三方软件恢复）会把 17 槽系统光标还原。helper 与 PawCursor 改为持有期间每 450 ms 重新执行 `SetSystemCursor` 空白替换（`hide_all_quiet` / `PawCursors.HideAll`），仅关闭/退出时恢复一次；valentines 用 `restorecursors` 主动还原后验证提示仍持续、鼠标不再出现（helper 日志 `cursor hidden (17/17 blank)` + holdsCursor=1；paw 同逻辑）。
- **热点样式精简为「圆环 + 四芒星」**：删除全部旧样式（仙女棒/四芒星-a..d 的 hint_*.png 图集资源与绘制代码，`JadeCursorHintStyleForm` 仅保留 圆环 / 四芒星 两格，`IsHintShape` 仅 `default|ring|star`，默认圆环）；新增简洁干净的**四芒星**：helper（tiny-skia）与 Paw（GDI+）分别用「叠层圆形柔光晕 → 凹边四芒星 → 中心亮点」绘制，**按住左键蓄力变亮**（0.75s 蓄满，星体/光晕向白色过渡、光晕放大），**松开 0.34s 脉冲环**（蓄力衰减 0.18s）；`--hint-demo` 8s 周期（1.0–4.0s 按住）做确定性仿真：helper `out9`（c_charge/cp_6）、paw `out16`/`out17` 截图对比蓄力前后亮度与脉冲环；实测无输入注入会话 `GetAsyncKeyState` 不响应 `mouse_event/SendInput`，故保留 `--hint-demo` 作验证入口。
- **PawCursor 3D 猫（12 只）常驻玩具**：新增 `PawToyOverlay` 独立分层窗口（GDI+ 绘制 毛线球 / 小老鼠 / 纸团 三种玩具，纱线球粉线团+高光、小鼠灰蓝身体+粉耳粉尾、纸团褶皱），猫桌面上常驻一个玩具、可被鼠标左键抓起拖动甩出（摩擦/回弹/边界），猫扑击（pose.hit）会把玩具击飞；替身设置卡「玩具」改为 `毛线球 / 小老鼠 / 纸团 / 无` 四选（`Prop_toy` + `--toy`，`PawYarn` 兼容），companion 预览舞台内玩具自动裁切；status/日志 `toy play start/end`。valentines 隔离仿真与真机截图验证（粉色毛线球 + 猫追扑推动，toy x 540→2477）。
- **闲置互动：猫自己去玩玩具，玩一会儿才去睡觉**：
  - 内置猫 `cat-cursor`（`companion/js/runtime.js`）：真实指针静止 2.0s 且有玩具时进入 8.5s 玩耍会话——虚拟指针在玩具周边晃动 + 周期性 `press` 挥爪，命中触发 `toyHit` 推玩具，期间 `events: play:start`，结束恢复真实指针并进入 45s 冷却；实测时间线 sit 1.0s → play 2.02s → 挥爪推球 → 12.18s sit → 13.1s lieDown → 14.63s sleep（真机 helper 日志 `play:start` + 截图）。
  - PawCursor 3D 猫（`Desktop.cs`）：真实输入静止 4.2s 且非睡/趴/滚状态 → 8.5s 玩耍会话（虚拟 pointer 绕玩具 + 近距离 `input.press` 挥爪，`pose.hit` 给玩具冲量），结束 45s 冷却后自然趴下入睡；`--companion` 下同样生效，预览模式不干扰真实输入。
- **路径 B（N2 真 3D 重做 v2 · 修长成年比例）**：Gemini 原会话按「8.5 头身高挑成年女性、长腿细腰、非 Q 版、保持 N2 设定（银蓝长发+星夜高-low 长裙+蝶翼）」重做 2×2 三视图（`n2_tpose_turnaround_v2_slender.jpg`，2048×2048，无杖 A-pose），`prep_input.py` 抠图（正面 678×942 RGBA 干净无洞），Hunyuan3D-2mini turbo（8 steps / octree 320）出 `n2_shape_v2.glb`（374,878 verts / 750,152 faces，13.5 MB，infer 48.6s），`render_preview.py` 五视角预览：轮廓明显较 v1 修长（长腿/细腰/高-low 裙），翼/发/裙可辨；下一步才做贴图/骨架与接入。

## v5.2.0 追加 21（2026-12-29 · 8 花色+界面毛色选择 + 坐姿爱心不再转圈 + 热点隐藏不再绕空点 + 玩→不玩渐进收尾 + 小鸟追逐盘旋 + 鼠标时钟基准修复）
- **原版 CatCursor-Lite 6 种新毛色接入（8 花色全套）**：引入原版 `coats.js`（三花/布偶/狸花/暹罗/阿比西尼亚/小蓝咪，MIT，猫体轮廓着色与贴花随骨骼投影），helper 构建时嵌入 `engine.js + coats.js + runtime.js`；`--coat`、注册表 `Prop_coat`、watch-reg 热更新均支持 `black|orange|calico|ragdoll|tabby|siamese|abyssinian|blue`；`runtime.setSetting('coat')` 按 `CatRig.COATS` 校验。主界面替身设置卡新增「毛色」8 色圆点选择器（GlassCoatPicker）与当前花色名，读写 `Prop_coat`，点击即保存并触发热更新；`--companion-setting cat-cursor coat=...` 同步支持。本地 `sheet_coats8.png` 8 色预览正常；valentines v57 6 新色 59.3–60.9fps，v58b UI 点击三花→`Prop_coat=calico`、helper 日志 `settings applied ... coat=calico`，点击蓝猫→`blue`，截图 `out_ui_v58b/comp_before|calico|blue.png`。
- **坐姿冒爱心不再触发 360° 旋转**：此前自发触发的是原生 `purr360`（自带整圈旋转），在跑动/停驻切换时很突兀。现 off/life 坐姿自发的“呼噜/冒爱心”改为运行时 pose 叠加特效（原生 `pose.fx.hearts` 3 颗爱心 + `eyes.happy` 眯眼，2.1s 渐入渐出，不改变状态、不转圈、站起/离开坐姿即收），仅当 `sitT>0.5s` 才可能触发；`--cat-clip hearts` 可做演示/验证。原生 `purr360` 仅保留给真实用户软抚摸/显式 cat-clip，`spinFall` 仅保留给真实硬晃动；VM 300s/600s 审计自发 `state:purr360=0`，`cat:purr` 正常；本地 `sheet_hearts_overlay.png` 坐姿爱心+眯眼无旋转，valentines v58 hearts 62.7fps、`cat:hearts` 且 spin=0。
- **热点隐藏后不再对着旧位置顺时针绕圈（life 模式）**：根因是 life 驱动的是隐藏虚拟热点，恢复原版 `faceAfter` 后它会绕着不可见指针做原版 idle 转向/移位。现在 life 模式全程抑制 `faceAfter`；停驻/观望用 `orientLifeFace` 在面向射线上平滑转到偏好 3/4 正面（`pickLifeFaceYaw`，不绕圈），并暂缓 `sleepAfter` 让猫先坐稳观察；`pause/gaze/strollpause/find/cool` 保持坐姿，`tosleep` 先转到正面再按原版 sit→lieDown→sleep。off 模式仍保留原版 `faceAfter`（热点可见）。VM 300s：pause 全程根位移 4–12px（不再绕圈），坐姿 1.2–4.2s；strollpause 3.0–4.8s；坐/趴/睡主要为 3/4 正面（cool 观察时朝向玩具）。`pauseT` 3.2–5.8s、`strollpause` 3.0–4.8s、`gaze` 2.4–4.0s，解决“屁股刚坐下就起来”；off 原版节奏不变（1.35 sit→2.57 lieDown→4.10 sleep）。
- **“玩→不玩”渐进收尾（life:cool）**：不再一打完球就 `wander-far`/直接 `tired` 或无视滚回来的球：
  - `playLeft` 到期改为 `sessionDone` 标记，允许当前挥爪/追逐自然结束（approach/chase 最多再 1.6/1.8s），随后进入 `cool`：先以慢跑（`slowV*1.45`，1.3–2.4s）轻追一段滚动中的球，再停下坐下观望 4.0–5.8s（朝向玩具；球停稳后头部左右轻转 `coolLookCur` ±0.42rad）；期间若球滚回猫爪附近（`bd<reach+26` 且仍运动）会触发一次 `life:reengage` 重新追玩并续时长；观望结束后按原因漫步走开（`wander`）或去困觉（`tired→sleep`，多玩具仍保留 55% 换玩具机会）；`nearSwats>=2` 不再瞬间 `startWanderFar`，改为 `startCool('wander')`；`watch` 对运动中的球 86% 继续追、否则轻追观望而非直接走开；静球 22% 进入 cool；pause 结束若 `sessionDone` 才去困觉。
  - VM 120s 纸羽毛球：swat/push→cool→球弹回 `life:reengage` 5 次→最终 cool 4.4–4.6s（walk 1.6–1.8 / idle 0.8–1.8 / sit 0.9–1.9）→wander→pause→tired→sleep；300s 四玩具：cool 20 次、reengage 9 次、wander 6、tired 6、sleep 6、spin 0、sleep-fb 0；valentines v58 cool 63.2fps、日志含 `life:cool:wander`。
- **小鸟被追逐时持续飞行/盘旋**：新增 `bird.mode='orbit'` 与 `bird:soar`：在飞行段结束时若仍被追逐（`birdChased`：life 追鸟且 620K 内，或猫速>170 且 440K 内）或压力>0.55，会在 8 段链内继续空中飞行（不再每段必落地）：其中 58% 进入 1.7–3.4s 椭圆盘旋（半径 120–220K/64–118K，高度 60–112K，含坡度/尾羽），其余接一段非逃逸速度（300–470K）的较长飞行；追逐链改用 `birdStartFly(false,true)` 保持单次更久；压力>0.8 仍触发离屏 `bird:leave`/返回。VM 180s 单鸟：连续飞行时长出现 11.5s（2 次盘旋+2 段）、6.5s、4.3s，`bird:soar` 6 次、chain 多次；stress 2–3 段离屏后返回；catch/prey_alert/chase_angle（均角 2.5°）通过；valentines v58 bird 63.5fps 日志 `bird:soar`+`bird:chain`，all4 61.8fps。
- **鼠标时钟基准修复（快速乱晃“时晕时不晕”）**：原版硬晃动/软抚摸检测 `rV` 触发的 `spinFall` 是 CatController 原生特性，但 helper 把 `GetTickCount64()` 绝对毫秒直接传给 `pointerMove/press/scroll`，而引擎内部时钟 `lV` 从 0 按 dt 累计，导致首次触发后 `d`（绝对时间）远大于 `lV`，`hA` 静默复位与 `DA` 冷却判断永远失败——表现为第一次晃会转晕、之后不再响应（时晕时不晕/轻抚无反应）。现在 runtime `relT(t)` 把外部时间戳映射到引擎相对时钟（`synT=simT*1000`），所有 pointer/press/scroll 统一用该时钟；修复后 VM 绝对时间戳测试：第 1 次快晃触发 `spinFall` 3.6s 后恢复，冷却后第 2 次快晃再次触发；慢速往复抚摸正常触发 `purr360`；本地预览 `out_shake3` spinFall→walk→sit 正常恢复（`out_shake2` 记录完整转晕/跌倒/星星/爬起）。猛晃仍会按原版让猫转晕 3.6s 并短暂不跟热点，属于原版行为。
- **其余验证与产物**：VM 审计/回归 0 报错（prey_alert 鸟/蝶、pose_diag、chase_angle、catch、stress、audit_restore 300s、attn600、bird flight、cool trace）；最终 helper 45,818,880 B sha256 `87c9506d…`、Tray 418,816 B、Setup 155,648 B；valentines 已部署最终 helper 并恢复 canonical（Active=cat-cursor / Prop_toy=yarn / HintShape=star / HotspotHint=on / coat=black，helper+tray 运行，63.2fps）；本地已 `--restore`、无残留进程；截图 `sheet_coats8`、`sheet_hearts_overlay`、`sheet_cool`、`out_ui_v58b`、`out_v57_*`、`out_v58_*`。

## v5.2.0 追加 20（2026-12-29 · 恢复原版 CatController 行为：撤销运行时 TUNE 覆盖与强制朝前/rest + 补回原版交互入口 + 原版功能盘点）
- **根因**：猫背对/久站不是原版问题，是我们在 377d7cc/12911aa/de20910/2163ed7 中逐步覆盖了 `TUNE`：`faceAfter=1e9` 禁用了原版 0.5s idle 转向/移位（`engine.js` 原生 `c()` 偏好 −1.35..−0.5 rad 的 3/4 正面朝向并带屏幕边缘惩罚，`Z={to:c(),w:95/oA}` 原生移位）；同时用 `lifeSit`/`life:rest`/`holdFacing`/`idleFaceYaw≈0` 强行把猫掰向镜头/坐姿，并改写了 `sitAfter`/`sleepAfter`（以及 2163ed7 的 11s `sleep-fb` 兜底），导致站姿/坐姿/入睡节奏偏离原版。
- **恢复原版行为（runtime.js）**：
  - `applyTune()`/`lifeTick` 恢复 `TUNE0` 原值：`sitAfter=1`、`sleepAfter=2.2`、`faceAfter=.5`、`back=200`、`lead=[.045,.115]`；仅在被动瞟视（`lifeNotice`/`catGlance`/`glanceReturn`）期间临时阻止 `faceAfter` 抢方向；`catGlance`/`glanceReturn` 期间暂缓 `sleepAfter`，看鸟/蝶并回正到坐姿朝向后才按原版节律趴下入睡（避免转头途中背对睡着）。
  - 删除运行时自造的 `lifeSit()`、`startRest()`/`life:rest`、强制正面 `idleFaceYaw/frontYaw/pauseYaw/restYaw`，以及 `find/pause/probe/strollpause/tosleep/waking` 的强制 `holdFacing`/`lifeSit`；`startGaze`/`startPause` 不再改朝向；`enterLife` 遇到原版睡/趴先 `wakeForPlay` 自然醒来；进入 sit 时记录原版正面坐姿 yaw 作为 `sitHomeYaw`，仅用于瞟完回正。
  - `rawMove` 在 life 模式每次 `pointerMove` 后调用 `ctrl.pointerLeave()`，防止自动化虚拟指针被原版硬抚摸检测误判为 `spinFall`。
- **原版交互入口核对与补回（main.rs / runtime.js）**：对照原版 `CatCursor/Windows/Program.cs` 与 `engine.js` attach：
  - 中键 `WM_MBUTTONDOWN(0x0207)` → `press("both")` 双爪拍（`pawBoth`，此前丢失）；
  - 左键恢复原版 **mousedown 立即抬爪**（此前延迟到 mouseup），拖拽玩具/猫拉伸仍在按住移动后生效；runtime `pointerUp` 不再重复触发左爪；
  - 垂直滚轮恢复原版桌面端方向 `scroll(0,-delta)`（此前方向相反），水平滚轮保持 `+delta`；
  - 其余原版输入仍在：移动跟随、右键 `pawRight`、左键拖毛线球/纸球（grab/drop/阻尼）、软/硬抚摸（purr360/spinFall 真实用户甩动仍触发）。原版桌面封装没有全局音量键喵叫（仅浏览器 attach 有），未加全局键盘钩子；`loading` 绘图态不适用于内置资源 helper。
- **原版内容/形态盘点（其余）**：16 个 CatClips 全部可用；purr360 爱心/呼噜、stretch、meow、roll、spinFall、zzz、爪击冲击线、橙虎斑 `coat=orange` 均保留；原版 `CatCursor-Lite` 通过 `coats.js` 另有 6 种毛色（三花/布偶/狸花/暹罗/阿比西尼亚/小蓝咪），内嵌 `engine.js` 只带黑/橙两色，暂未引入（见盲区）；`sleep_skip` 睡眠期隔帧栅格化（约 30fps 呈现、60Hz 逻辑）是既有省 CPU 优化，非原版满帧（见盲区）。
- **验证**：
  - VM fast12 300s 四玩具：0 报错、`state:spinFall=0`、`life:sleep-fb=0`；时长 walk 82.9/run 120.4/idle 21.9/sit 12.1/lieDown 4.7/sleep 20.3/stretch 4.8/purr360 2.2/meow 1.1s；sit/lieDown/sleep 朝向 100% 原版正面 3/4，最长连续 idle 1.55s；600s `toyTime` yarn 135.2 / paper 79.9 / bird 192.0 / butterfly 192.9，cat:purr 5/meow 2/stretch 4。16s 实时 off→life：0.87 walk→1.33 idle→1.35 sit→2.57 lieDown→4.10 sleep→9.82 life:start/wake→11.27 chase→15.33 caught。
  - VM 回归：chase_angle 平均夹角 2.2°/1.7°（bad35 2/1215、0/505）；prey_alert 鸟警觉 8/拍中 9、蝶 4/3；catch、swat_aim、bird_hop（96 跳/32 bout）、chase_event、idle（最长静止仅睡眠 70.6s）、comfort（鸟 20 次行为、非腾空转 0）、stress（鸟/蝶各 3 段离屏返回）通过；pose_diag 中 gaze/pause 的 bad35 对照 `engine.js` 确认为原版 faceAfter 原地转向/移位（即需保留的灵动行为，非脚本漂移）。
  - 本地预览（重建 45,800,448 B）：`sheet_restore_idle` 0.9s 走动→1.4s 正面坐→2.4s 坐→3.6s zzz 趴→5.6s 睡（正面 3/4）；`sheet_restore_purr` 爱心+眯眼+转体；`sheet_restore_orange` 橙虎斑+伸懒腰。真实 hook 鼠标测试：左/右/中键日志 `state:pawLeft,hit:left`、`state:pawRight,hit:right`、`state:pawBoth,hit:both`；滚轮 `state:roll`。VM 瞟视：yaw −0.79→−1.17 追蝶→4.5s 回 −0.79→趴下/睡正面（nap 2.58s→4.38s）。
  - valentines v56（helper sha256 `e67264ec…`）：native 60.7–63.7fps（walk 1.07s→sit 2.08s→lieDown 3.09s→sleep 5.10s 正面+zzz；睡眠期既有隔帧栅格化 31.6fps）；bird 63.3–63.7；all4 57.4 首帧→63.9；calm 橙虎斑+purr360 3.09s 爱心 63.7；恢复 canonical（Active=cat-cursor / Prop_toy=yarn / HintShape=star / HotspotHint=on，helper+tray 运行，63.5fps）；真机截图 `out_v56_*`。

## v5.2.0 追加 19（2026-12-29 · 修小鸟眼睛错位 + 猫原版状态/特效/形态接通 + 静止朝前/不长期站立 + 被动环境感知 + 玩具注意力平衡 + 鸟蝶远飞与骚扰逃离）
- **小鸟眼睛错位修复（runtime.js）**：上一轮眼睛改 3D 圆盘投影贴花时 `headLocal(9.8 + enL[0]*6.6, …)` 把头部中心 X 多加了一次 9.8，眼睛整体偏向一侧；改为 `headLocal(enL[0]*6.6, 9.8 + enL[1]*6.6, 9.8 + enL[2]*6.6)`。逐项排查蝴蝶复眼、喙/下颚、冠羽、尾羽、腿趾与着色贴花坐标无同类偏移；本地放大截图 `bird_eye_views.png` 正/侧/飞各角度眼睛归位。
- **猫原版状态/特效/形态盘点与接通**：原版 CatClips 共 16 个片段：idle/walk/run/sit/lieDown/sleep/wake/pawLeft/pawRight/pawBoth 由控制器原生驱动（含 zzz、挥爪冲击线、眯眼/眩晕眼）；此前我们**未触发**的是 purr360（Purr and turn：冒爱心+呼噜+开心眯眼+转体）、stretch（伸懒腰）、meow（喵叫+口型）、roll（滚动/随滚轮翻滚）、spinFall（转晕跌倒+冒星星/蚊香眼）、loading spinner（绘图加载态，不适用原生 helper）以及引擎内置的**第二种毛色橙虎斑**。现接通：
  - 运行时 `setSetting('coat'|'calm'|'catClip')`；`CatRig.draw` 传入 `coat`；helper 新增 CLI `--coat black|orange`、`--calm`（演示/测试：不自动进入生活，保留坐姿朝前/社交/被动感知）、`--cat-clip <purr360|stretch|roll|spinFall|meow|…>` 与 `--cat-clip-delay <ms>`；注册表读取 `Prop_coat`。
  - 自主内容时刻：off 模式静坐时每 16–32s 触发 purr360（爱心+呼噜），36–72s 50% meow，45–90s 40% stretch；life 的 `rest` 期间 42% purr360 / 30% meow；睡醒后 60% 先触发 `cat:stretch`（原版 Stretch 片段）再开始玩；鼠标滚轮滚动（原版 `ctrl.scroll`）在 off 模式触发 roll（VM 实测 state:roll），快速/柔和划动鼠标仍走原版软/硬抚摸检测触发 spinFall/purr360。
  - 橙虎斑经 `--coat orange` / `Prop_coat=orange` 可用（本地截图 `out_cat_orange` 橙色条纹+爱心+眯眼）；主界面暂未增加毛色开关（见盲区）。
- **小猫朝向与站姿/休息重排（runtime.js）**：
  - 禁用控制器原生 0.5s idle 乱转乱走（`TUNE.faceAfter=1e9`），由运行时接管静止朝向：off 模式指针静止 >0.85s 且坐/趴/睡时平滑转向镜头（yaw≈0±0.35，约 0.3s 转正）；life 的 `find/pause/rest/strollpause/tosleep` 用 `holdFacing` 转向镜头；行走/追逐/扑击/绕圈仍朝向目标。VM 150s fast12 静止采样 yaw 前/侧/后 = 327/12/6（≈95% 面向镜头）。
  - 不再长时间站立：`pause` 0.9–1.8s 且允许坐下（每帧 `lifeSit(0.30)`）；新增 `life:rest`（坐姿朝前 3.8–7.5s，可长时间）；`playLeft` 到期先 `gaze`(≤2.0s) 再 `rest`，结束后 62% 换玩具继续（`life:resume`）否则 `tired`→sleep；`tosleep` 每帧维持 `sleepAfter=1.5` 修复此前靠 11s 兜底的问题（600s/12 次睡眠均为自然 sit→lieDown→sleep，0 次 sleep-fb）；`strollpause` 同样坐姿朝前。
- **被动环境感知**：新增 `envNoticeTick`：小鸟起飞/飞行在 340×catScale、蝴蝶在 270×catScale 内时按距离加权速率 0.10–0.45/s、冷却 6–12s 触发 `notice:<toy>`，提升该玩具一点好奇度（base +0.05、decay +0.06）：
  - off 静坐（idleT>0.8）时转头注视飞过的鸟/蝶 1.2–2.2s 再回正（`out_cat_glance` 截图可见猫由正面坐姿转头看蝶再回正）；life 的 `find/pause/rest/gaze/strollpause` 进入 `lifeNotice` 转头追踪 1.1–1.9s（`life:glance=<toy>`），结束按概率切到该玩具追玩（`life:notice-chase`）；忙碌追别的玩具时仅提升兴趣/偶尔记下；睡眠中飞近 190×catScale 有概率被吸引醒（0.35/s，按兴趣加权选玩具，不再强制小鸟）。
- **玩具注意力/衰减平衡（中庸）**：
  - 邻近权重由 3 倍差（1/(0.35+d/260)）改为 0.75–1.25 缓变；
  - 每次挥爪/推球/闪避/抓捕消耗当前玩具兴趣 0.06–0.16（`depleteToy`），选中上限 0.88，聚焦时 0.011/s 衰减、非聚焦 0.020/s 恢复；权重钳制 0.08–0.46；
  - `attnPick` 对连续重复选同一玩具按 0.72→0.30 惩罚并优先换玩具；`maybeSwitchToy` 按权重比自适应放大 1–5 倍（watch/pause/chase/stalk 概率提高）；会话时长 300–480s→150–300s；`rest` 结束优先换玩具；休眠/闲置 dist 不再强制小鸟。
  - VM 480s/600s fast12 四玩具：`toyTime` paper 204.6s / bird 103.0 / butterfly 113.7 / yarn 58.2（480s）与 paper 235.7 / bird 129.6 / butterfly 180.3 / yarn 53.9（600s）；`life:toy=` 21–32 次、picks 序列轮换全部玩具，不再长期锁定小鸟。
- **小鸟/蝴蝶飞得更远更久 + 被持续骚扰就飞走**：
  - 小鸟 `birdStartFly`：目标距离 190–800×K（原 155–660）、逃逸 280–980×K（原 230–840）；速度 300–470 / 340–500 / 560–760；单次时长 0.9–3.6s（原 0.62–2.5）；高度 72–135/110–170×K。蝴蝶：flutter 目标 230–580px、dur 1.7–3.3s（原 150–420、1.1–2.4）；flee 340–820px、dur 1.5–2.8s（原 260–620、1.0–1.9）。
  - 新增压力值：鸟（逼近警觉+0.10、挥爪闪避+0.16、擦过+0.08、被抓+0.35、预闪+0.14、栖息惊飞+0.06；飞行衰减 0.012/s、栖息 0.020/s）：>0.55 落地立即接续下一段飞行（`bird:chain`，起始保持 ≥22×K 高度不落地，最多 6 段）；>0.80 越界飞离（`bird:leave`→`bird:gone` 隐藏 8–16s）再从屏外飞回（`bird:return`，压力回到 0.3 左右）。蝴蝶（被抓+0.32、挣脱+0.25、闪避+0.14、惊飞+0.08、预闪+0.10）：>0.5 降落概率 28%→8%、停留缩短；≥0.80 飞离（`butterfly:leave`→`gone` 8–16s→`return`）。life 侧新增 `life:prey-gone`：目标飞出屏幕后自动换玩具或坐下休息，不追空气。VM 连续骚扰 70s：鸟 3 段 gone 共约 32s、蝶 3 段 away 约 36s，均会自行返回。
- **验证**：VM pose/prey_alert/catch/bird_hop/chase_event/idle/swat_aim/comfort/stress 回归 0 报错（鸟警觉 8、拍中 9；蝶 5/3；240s 抓捕挣脱鸟 1/1、蝶 1/1；鸟非腾空转身 0 次）。本地预览截图 `bird_eye_views`、`out_cat_purr/stretch/meow/spin/orange/roll/glance`、`out_bird_eye`。valentines v55 真机：小鸟 59.9–63.5fps、蝴蝶 59.8–63.7、羽毛球 60.3–63.7、四玩具 57.0 首帧→63.5、calm 演示（purr360 爱心）57.5→63.6；恢复 canonical 62.6fps（Active=cat-cursor / Prop_toy=yarn / HintShape=star / HotspotHint=on，helper+tray 运行）；真机截图 `out_v55_*`。

## v5.2.0 追加 18（2026-12-29 · 小鸟/蝴蝶复刻真实习性：梳理/展翼/挠头/抖羽/鸣叫/单脚休息 + 蝴蝶晒翅/吸蜜探须/合翅停歇 + 取消原地平转）
- **参考依据**：先检索现成行为谱与实拍素材——鸟类（犀鸟行为谱：梳理前胸羽/后背羽/飞羽/尾羽、抖羽、甩头、磨喙；鸣禽从翼后抬爪挠头；玄凤等「一侧展翼+同侧伸腿+尾扇」伸懒腰；花鸟实拍中的单脚休息、展翼梳理）；蝴蝶（《蝴蝶的行为》：体温调节晒翅、访花吸蜜（双翅合拢竖起、触角前探、卷须口器左右刺探）、趋泥、停歇；AMNH/园图实拍：晒翅开合、栖息合翅、缓慢扇翅）。按这些模式在现有 3D 投影骨架上复刻，不新增贴图/网格。
- **小鸟新增栖息行为系统（runtime.js · birdStep/drawBirdToy）**：新增 `act` 活动状态与平滑姿态目标（`sPreYaw/Pitch/Roll/OX/OY/OZ` 头部后转/俯身/位移、`sWingL/R`+`sWingAL/R` 左右翼独立半张/抬起角、`sScratch/scratchPh` 抬腿挠头、`sRest/restSide` 单脚收腿、`sStretch/sStretchLeg/stretchSide` 伸懒腰、`sPuff/sFluff/sShake` 鼓胸/蓬羽/抖动），每项 0.17s 渐入 / 0.22s 渐出，移动/受惊/起飞时平滑收束；空闲随机权重播放：
  - `preenFlank` 侧翼梳理（27%）：一侧翅半张抬起、头颈后转 137° 把喙伸到抬起翼的羽面啄理（可见翼羽线）；`preenBreast` 胸前梳理（15%）：低头把喙插进胸羽小幅滑动/啄咬；`preenTail` 尾羽梳理（10%）：尾扇展开翘起、头后弯到 172° 沿尾基啄理；`preenBack` 背羽梳理（8%）：回头过肩啄背羽、背羽微蓬。
  - `stretch` 伸懒腰（13%）：两种变体——双翼高举+挺胸+哈欠+尾扇轻展；或单侧展翼+同侧腿向后伸展+尾扇（翼腿同伸）。
  - `scratch` 挠头（8%）：鸣禽式从翼后抬脚——同侧翅微抬、膝/踝弯折、脚抬到眼侧脸颊按 27rad/s 快速抓挠、头向脚侧倾转；抬起的腿按近/远侧深度决定画在身体前或后（不再出现背后一根竖杆）。
  - `shake` 抖羽（5%）：全身快速微抖+羽毛蓬起+双翼微张；`sing` 鸣叫（6%）：张喙节拍+鼓胸+冠羽+尾颤+抬头；`rest` 单脚休息（8%）：一腿收进腹羽（身体遮挡）、另一脚独立、身体轻倾，持续 4.5–8s。
  - 嘴部啄理/鸣叫共用 `jaw` 目标（15–16rad/s 细啄），其余 idle 张望/啄地/啾鸣在活动期间自动暂停避免打架。事件：`bird:preenFlank/preenBreast/preenTail/preenBack/stretch/scratch/shake/sing/rest/turn`。
- **修复原地平转（小鸟）**：删除 `lookT` 里直接改 `yawT` 让身体原地旋转的逻辑（张望改为只转头部，范围放宽到约 ±38°）；身体朝向只在**腾空跳跃**时按 `hopP` 平滑插值（`hopYaw0→hopYaw1`，起跳前蹲/落地停顿脚与朝向均不动），多跳连跳逐跳连续转向；新增 22% 概率的原地小跳转身（腾空旋转 37–143°，位移 0–4px）。VM 240s：非腾空帧朝向变化 **0 次 / maxΔ0.000**，跳跃 156 次；bird_hop_diag hops 29( bouts 18, min dist 0.0 即原地跳转, max 19.6)。
- **蝴蝶地面习性（runtime.js · flitStep/flitSecondary/drawFlitToy）**：`bask` 状态细分为三种地面活动（进入时及切换时随机、事件 `butterfly:sun/feed/roost`）：
  - `sun` 晒翅（42%）：双翅展开约 0.46rad 做 0.55× 慢频呼吸开合 + 尾翅微错相；`feed` 吸蜜/趋泥（34%）：双翅上举成 V（0.88rad）缓慢扇动、身体前倾低头、触角前探点地（tap）、**卷须口器**按 0.45–2.85s / 3.4s 周期伸出（白描边+深色曲线，从头部下方垂到地面左右小幅探吸）再收回；`roost` 停歇（24%）：双翅合拢竖立（1.40rad）近乎静止、腿淡出、持续 5–10s；起飞前 0.8s 翅膀高频轻颤（预热）。腿改为 `legVis` 平滑；**删除 bask 状态内的原地 yaw 旋转**（落地保持飞行朝向，重新定向只在飞行/起飞时发生）。VM 200s：地面朝向变化 **0 次**，bask 15 次（sun 8 / feed 5 / roost 5，单次持续 1.65–10.5s），卷须高伸帧 1268。`toyInfo` 增加 `bact/fgact/byaw/fyaw/fprob` 便于自动化验证（向后兼容）。
- **验证**：VM `comfort_diag` 200s 两种玩具 0 报错；小鸟 28 次梳理类活动（preenBreast6/stretch6/preenTail6/preenFlank5/scratch2/preenBack1/rest1/sing1，单次均长 1.62s）；pose/prey_alert/catch/bird_hop/chase_event/idle/swat_aim + 全玩具绘制 smoke 全部通过（鸟警觉 10 次、拍中 10、抓 1 放 1；蝶警觉 3、拍中 8、抓 1 放 1）。本地真机截图：`out_bird_comfort5/6/7`、`out_bird_force`（强制刷出挠头/单脚休息）、`out_flit_comfort3`（晒翅/吸蜜探须/合翅停歇）。valentines v54 真机：小鸟 60.8–64.0fps、蝴蝶 60.9–63.4、羽毛球 59.4–63.9、四玩具 62.1–63.8（首帧 57.5 启动）；恢复 canonical 63.6fps（Active=cat-cursor / Prop_toy=yarn / HintShape=star / HotspotHint=on，helper+tray 运行）；截图 `out_v54_*`（evidence-local/r10-20261227/comp-test/）。绘制规模：鸟均 4539 ops、蝶 3280、羽毛球 2474、毛线球 1254。

## v5.2.0 追加 17（2026-12-29 · 鸟/蝶动作细化补间与透视修正 + 纸团替换为带羽毛弹力球）
- **小鸟动画粒度与补间（runtime.js · drawBirdToy/birdStep）**：
  - 新增平滑骨骼字段 `sPitch/sRoll/sLook/sNeck/sTilt/sPeck/sJaw/sFold/sFlapA/sTailFan/sTail/sTailWag/sCrouch/sCrest/sTuck/sSweep/sWingLag/sBlink/sGlide`（`birdSecondary` 用 8–24/s 一阶平滑）；呼吸起伏；颈中段新增过渡椭球 `neckMid` 使转头/啄地时头-颈轮廓连续；翅膀由 3 段增为 **4 段** 3D 链（肩/腕/中/尖，逐段相位滞后 `A0..A3`）且翼尖副羽椭球改为随 `of` 连续混合（取消 `of>0.25` 硬切）；尾羽每片独立 flutter 微抖；脚趾随展翼比例淡出；喙取消可见性硬切、始终加入深度排序；眼睛改为 3D 切平面圆盘投影（`rigEll`）按朝向产生正确透视压扁、带眼白圈/双眼皮眨眼。
  - **修复起飞/挣脱瞬间折翼**：`birdStartFly` 此前把 `fold` 重置为 1（收翅）并与起飞阶段 `fold=1-0.84*sm` 冲突，导致起飞一小段翅膀先合再开；改为 `fold=0` 且不再重置 `flapPhase`。**尾羽前后遮挡**：按尾羽中心与身体深度比较，面向镜头时尾在身后先画，背对/侧身时尾在身前画（背后视角能看到尾扇盖在腰背而不是消失）。`sGlide/sTuck` 消除落地一瞬的翼尖滞后与收腿跳变。
- **蝴蝶动画粒度与补间（runtime.js · drawFlitToy/flitStep）**：
  - 新增状态混合权重 `wBask/wCatch` + 前/后翅独立二面角角弹簧 `wingA/hindA`（刚度 135/122、阻尼 11），飞行/栖息/被抓三态连续过渡无跳变；每侧 6 个 3D 翅面椭球（前翅根/中/尖 + 后翅根/中/尖）带独立翼尖滞后；身体 5 椭球链（胸/头弹簧滞后/腹 2 级滞后）；触角 4 关节 3D 曲线 + 一级/二级弹簧拖尾；新增 `sPitchF/sRollB` 平滑（修被抓/挣脱瞬间身体俯仰翻转硬切）；腿改为 `legVis` 淡入淡出（栖息/被抓不再弹出）；复眼改 3D 圆盘投影贴花（按朝向透视压扁、取消 `facing>0.12` 硬阈值导致 45% 透明度闪现）；眨眼上下眼睑压缩。
- **纸团 → 带羽毛弹力球（替代原皱纸球）**：
  - **物理（makeBall kind:'feather' + paperUpdate）**：真实重力 1850px/s²，地面恢复系数 0.72（阈值 -55px/s 停止微弹）、墙面反弹 0.78、空中阻尼小（e^-0.07t）/贴地滚动阻尼大（e^-0.82t），每次触地额外施加切向摩擦 ×0.90 使回弹与水平滑行同时衰减；猫自动拍/手动拍/带球给羽毛球的竖直冲量分别提高至 170–430 / 320 px/s（原 70–240 / 210），实测 120s fast12 共 29 次回弹、最大弹高 41px（≈1.7R）、回弹间隔递减（0.28→0.20→0.13s）；触地弹簧挤压 `sq` 峰值 0.44（渲染横向 1+0.42·sq、纵向 1-0.42·sq，约 18% 压扁），空中按竖直速度轻微拉伸（≤12%）。
  - **外观（drawPaperToy）**：珊瑚色橡胶球 + 随球体 3D 旋转矩阵 `A.m` 滚动的奶油条纹（两条大圆环带）、高光/暗部/描边；顶部绒球领口 8 个蓬松小团；3 片奶油色羽毛（弯脊 + 不对称羽片 + 羽轴/羽枝 + 羽尖色）根部锚在随球滚动的球顶法线，用角度弹簧（刚度 145、阻尼 12.5）跟随「球顶法线 + 逆速度拖曳 + 向上」目标并叠加 flutter 与触地/碰墙甩动，触地时羽尖贴合地面；白色贴纸描边覆盖球+羽+绒球；阴影随弹跳高度缩小变淡。
  - **UI/接口**：内置猫设置卡玩具标签「纸团」→「羽毛球」（`src/JadeCursorUi.cs`，PawCursor 的 `pPaper` 仍为纸团未改）；helper 内部玩具 ID 仍为 `paper`/`--toy paper`，`toyInfo.paper` 保留 `roll/bob` 兼容字段并输出 `squash`。
- **验证**：valentines 真机 `out_v53_*`：小鸟 60.9–63.4fps、蝴蝶 60.4–63.8fps、羽毛球 60.6–63.5fps、四玩具 62.6–63.7fps（首帧 57.3 为启动），恢复 canonical 62.7fps（Active=cat-cursor / Prop_toy=yarn / HintShape=star / HotspotHint=on，helper+tray 运行）。绘制规模：鸟 avg 4233 ops（max 4451）、蝶 3378、羽毛球 2609、毛线球 1254；本地 CPU/帧 鸟 14.3ms、蝶 10.6ms、羽毛球 10.3ms、四玩具 21.1ms。VM 回归（pose/prey_alert/catch/bird_hop/chase_event/idle + 全玩具绘制 smoke）0 报错；鸟警觉 12 次/拍中 12、蝶警觉 8 次/拍中 6；本地截图 `out_bird_anim2`、`out_flit_anim2`、`out_feather3`，valentines 截图 `out_v53_*`（evidence-local/r10-20261227/comp-test/）。

## v5.2.0 追加 16（2026-12-29 · 鸟/蝶改用猫同路 2.5D 投影融合骨架，360° 转身不再左右翻纸片）
- **问题定位**：上一版鸟/蝶是固定一张 2D 外形按 `dir` 左右镜像翻转，翅膀/头/尾只是屏幕平面位移，没有真实朝向与遮挡，所以看起来像贴纸只能翻面；猫的源码（CatRig）核心是 **3D 骨架 → 投影到 2.2×仰角正交相机 → 投影椭球隐式平滑并集 → 连续矢量轮廓 + 表面贴花**，任意 yaw/pitch/roll 下每条轮廓线都随之变形。
- **新增同架构 2.5D 投影融合工具（runtime.js）**：`rigMat/rigCam`（roll→pitch→yaw 旋转 + 22° 仰角正交投影）、`rigEll`（3D 椭球投影为 2D 椭圆二次型）、`rigContour`（沿角度射线求各椭球精确交点 + log-sum-exp 平滑并集 + 轮廓平滑，输出连续闭合曲线）、`rigBlobAxes/rigLine3/rigWhiteContour` 等；无 3D 三角网格、无平面贴纸翻转。
- **小鸟（3D 骨架 + 投影融合轮廓）**：身体/胸/颈/头/冠羽为带蒙皮变换的椭球链平滑融合成单条轮廓；5 片尾羽为 3D 扇面椭球链；双翼为 3D 链（肩-腕-尖 + 开放翼尖副羽），在收拢贴背与展开扑翼之间按 `fold` 混合，带扑翼相位滞后、后掠与左右远/近深度排序；上下喙为随下颚骨旋转的 3D 椭球轮廓，按与头部深度关系做遮挡；眼睛是头部表面法线朝相机的 3D 贴花（转身/背对自动隐藏，带眨眼、高光）；腹羽/背羽/头羽高光为裁剪在连续轮廓内的 3D 椭球色块（背对时腹羽按法线淡出）；腿/趾为 3D 关节折线（蹲/跳/飞收腿），保留预备下蹲、起跳拉伸、落地回弹、头/尾/翼弹簧。
- **蝴蝶（3D 骨架 + 投影融合轮廓）**：胸/头/腹节椭球链平滑融合，腹部随速度/转弯弹簧弯曲；每侧前/后翅由 4-5 个 3D 翅面椭球 + 翼根连接融合成一体轮廓，绕身体纵轴做真实二面角扑翼（含翼尖滞后、左右远近深度排序、贴身收拢/竖翅栖息）；翅斑/内翼/后翅阴影/翅脉为投影在 3D 翅面上的贴花并裁剪于翼轮廓（随扑翼透视压缩）；触角为 3D 曲线+弹簧拖尾；复眼为头部表面法线可见性贴花；白描边为全部 3D 轮廓的白底并集。
- **性能与回归**：valentines 真机小鸟 63.1–63.5fps、蝴蝶 62.9–64.0fps、四玩具 62.0–63.4fps，恢复 canonical 63.3fps；绘制命令小鸟约 3.7k、蝴蝶约 3.3k；VM 姿态 maxAng 5.0–5.6°、bad35=0、swat→hit 0.13–0.17s、奔跑直拍/纸团贴边/早飞/纸团滚动修复保持；真机截图 `evidence-local/r10-20261227/val_vec3/`。

## v5.2.0 追加 15（2026-12-29 · 纸团滚动与轮廓对齐 + 全速直拍/取消停前减速与猎物冻结 + 鸟蝶改连贯 2D 角色造型）
- **纸团滚动错位修复（runtime.js）**：此前外层白描边轮廓用独立的 `paperSim.roll` 旋转一个带缺口的非对称 2D 外形，而内部折面/折痕/纤维用球体真实 3D 旋转矩阵 `A.m`，两者方向/相位必然不一致。现移除会相对滚动的缺口轮廓，改为近似对称的圆形纸团贴纸边（静止 1% 微起伏）；折面/纤维/折痕全部只跟随 `A.m`（与毛线球纹理完全同一套滚转物理），不再出现白边与纹理相对滚动/反向漂移。
- **猫全速冲近直接拍（runtime.js）**：`approach/chase` 统一按奔跑速度（约 0.90–0.94×runV）逼近，删除近身 ease 减速、`stalk` 潜行降速、`closeCalm` 静止等待与 0.22–0.36s windup 停顿；到达拍击半径 `max(rest+12, 60px)` 时同帧 `enterWindup()+doSwat()`，实测 `life:swat ... st=run`（奔跑中直接挥爪），swat→hit 0.13–0.17s，100s 追逐骤降 0 次；拍击半径大于身体带球接触半径（≈43px），消除贴边推球循环（纸团/毛线贴边追踪最长 0.47s，不再推到端点卡住）。`watch`/`pause` 选择里也移除 stalk 路线。
- **鸟/蝶不再“装看不见”**：删除 `keepForSwat` 对鸟/蝶的冻结（抓捕计划不再定住猎物）；警觉半径按猫速提高为 鸟 **130/100/72px**、蝶 **122/94/66px**（>180 / >85 / 慢速），蝴蝶近距离警觉累积更快；`toyHit` 移除“catchIt 直接强抓”捷径，捕获取决于爪子实际距离+挣扎概率（鸟栖息 0.34 / 早期飞离 0.32 / 近距 0.20；蝶 0.20）。VM 统计猫活动期间：鸟/蝶保持在猫 70px 内静止的最长仅 0.03s / 0.00s；抓捕与挣脱仍可出现（鸟 2/7 挥爪、蝶 1/11 挥爪）。
- **鸟/蝶改为连贯 2D 角色造型（不再像圆锥球体拼接）**：
  - 小鸟：单条连续身体+头轮廓（圆润山雀形，含小冠羽），同一裁剪内绘制深蓝背羽/奶油白腹/脸颊暖色/头羽高光，一体化尾扇（羽线+深色羽尖）、收翅/展翅均为完整翼形（羽缘波浪+翼尖深色+覆羽高光+羽线），一体化橙色喙（上下喙随张嘴）、无白圈的大颗亮面棕黑眼+眨眼、短细橙腿三趾。头部/喙/眼/脸颊按颈部轴旋转做啄食/张望，保留预备下蹲/拉伸/落地回弹/头尾弹簧/翼展相位滞后。
  - 蝴蝶：左右各一片完整前+后翅合并的贝塞尔翼轮廓（柔和色块层次/边缘色带/翅脉/低对比奶油斑点），深色流线身体（胸腹绒毛高光+腹节纹），弯触角+小端点，大颗亮面复眼；双翼绕翅根 2D 扇动（含透视收展）、滚转倾斜、着陆压缩回弹、触角/腹部弹簧延迟。
  - 命令流：小鸟 5,728→约 **1,816**、蝴蝶 7,110→约 **3,046**；引擎块 318,730→**296,637B**。
- **验证**：valentines 真机小鸟 63.1–63.4fps、蝴蝶 62.8–63.5fps、四玩具 62.9–63.6fps，恢复 canonical 62.8–63.4fps；截图 `evidence-local/r10-20261227/val_vec2/`；VM 姿态/追逐/捕获/提前飞/纸团边缘回归通过。本地/测试脚本继续自动 `--restore` 恢复鼠标。

## v5.2.0 追加 14（2026-12-29 · 鸟/蝶改 2.5D 矢量骨架 + 猫式动作弹簧/预备/回弹 + 默认 1× AA）
- **方向调整（评估结论驱动）**：实测猫每帧 14,139 条绘制命令，鸟 5,728 / 蝶 7,110；但鸟 310 三角面、蝶 360 三角面仅 3 根骨骼，面数堆在 flat-shaded 碎面上而非动作；2× 超采样关闭 AA 后单开鸟/蝶额外 3–6ms CPU，原生尺寸清晰度收益很小。决定把鸟/蝶从低多边 3D 网格改为猫同路的 **2.5D 矢量骨架 + 干净白描边**，默认回到 **1× + tiny-skia AA**（`JADE_TOY_SS=1..3` 仍可调试覆盖）。
- **小鸟矢量重绘（runtime.js）**：投影椭球解析轮廓绘制身体/头（裁剪分层：背羽深蓝、腹羽奶油白、腹部亮斑、高光），5 片扇形尾羽，收翅/展翅平滑轮廓（15 点贝塞尔、翼展相位滞后弯曲、翼尖深色与覆羽高光），橙色喙/上下喙分层、三根冠羽、大眼+高光+眨眼，二段腿+三趾；白色贴纸描边改为统一底层组合轮廓，不再逐三角膨胀。绘制命令 5,728→**约 2,100**，JS 引擎 318,730→**298,821B**。
- **蝴蝶矢量重绘（runtime.js）**：4 片 12 点平滑翼轮廓（边缘深色带描边 + 内层浅色翼 + 中心柔光 + 6 个白/黄斑点 + 合批翅脉），胶囊体节身体（高光+腹节纹），触角（白底描边+深色线+小端点），眼睛与高光，栖息/被抓时三对足；保留蓝/粉/黄三套配色与深度排序/白描边。绘制命令 7,110→**约 3,160**。
- **动作自然度（对标猫的预备/迟滞/重叠/回弹）**：
  - 小鸟：每次跳前 0.055–0.085s 下蹲预备（身体压低、膝弯、腹腔压缩），起跳拉伸脉冲、落地压缩弹簧回弹；头/尾阻尼弹簧相对身体滞后（垂直速度+俯仰驱动），颈部/俯仰/尾扇跟随；起飞先下蹲再展翅，翅膀内→中→外相位滞后与翼展弹性；二段腿在蹲/跳/落地时真实屈伸，飞行收腿。
  - 蝴蝶：着陆/起飞压缩-伸展弹簧、身体 bob 弹簧、触角阻尼弹簧随速度与加速度拖尾、腹部随转弯/垂直速度弯曲滞后、翅展随振翅幅值摆动（wingSway）、左右翼随滚转微差与翼尖相位滞后。
- **清理**：删除旧 3D 网格（renderSkinnedMesh/getBirdMesh/getFlitMesh/birdBoneFn 网格骨/蝶网格）与旧版矢量草稿函数约 640 行；保留 birdBoneFn 的头部/尾部/冠羽旋转供矢量绘制复用；`main.rs` 玩具默认 SS 回归 1×；`JADE_TOY_SS` 调试仍可用。
- **验证**：VM 回归 3900 帧姿态 maxAng 4.6–4.7°/bad35=0、四玩具追逐 avg 0.2°、捕获/挣脱/法躲/提前飞/纯连跳（180s 125 跳/41 bout、步行 0）正常；valentines 真机 bird 63.2–63.7fps、butterfly 63.0–63.6fps、all4 62.7–63.8fps，恢复 canonical 63.4fps；真机截图见 `evidence-local/r10-20261227/val_vec/`。

## v5.2.0 追加 13（2026-12-29 · 小鸟纯连跳 + 猫恢复奔跑追逐/修 setYaw 失效 + 鸟蝶提前警觉 + 鸟蝶 2× 清晰化）
- **小鸟改为纯跳跃地面移动（runtime.js）**：移除 `walkT/walkSX..` 步行段与双腿反相步态，改为 2–5 连跳 bout（每跳 11–23px、0.18–0.26s、4px 小弧，双脚同步收蹬，跳间 0.07–0.14s，bout 后停 0.8–2.0s 再张望/啄食/继续跳）；孤立 180s 统计：跳跃 114 次/43 bout、平均 12px、步行帧 0，地面停留约 165s、仅 12 次自动飞行（均隔 ~15s），不再“全靠飞/双脚交替走”。
- **猫恢复真正奔跑追逐（engine.js + runtime.js）**：定位到 `setYaw` 此前只挂在 `ctrl._` 调试子对象，runtime 调用的 `ctrl.setYaw` 一直是 undefined——高速追逐时朝向只能靠原生转向慢追导致绕圈不咬合。现把 `setYaw` 正确暴露到 controller 顶层；追逐速度改为 `runV*0.90*aggr`（0.90–1.10），移动猎物保持奔跑仅在近身收速（下限 0.72），静止猎物每轮 62% `stalk`（缓步潜近，下限 0.22）/38% `rush`（全速冲近，下限 0.45），不再固定减速再拍；拍击仍在冻结热点上进行（swat_aim 帧间跳变 5.4–6.7px）。VM 回归：3900 帧 maxAng 4.7°/bad35=0，四玩具 3141 帧追逐 maxAng 5°/bad35=0，swat→hit 0.17s，捕获/挣脱正常。
- **鸟/蝶在猫靠近时提前飞走（runtime.js）**：警觉半径按猫当前速度动态：鸟 125/88/46px、蝶 118/85/44px（猫速 >200 / >140 / 慢速潜近），非抓捕计划的 `dodgeAt` 由拍前 0.07–0.12s 提前到蓄力开始后 0.04–0.09s；抓捕计划仅在 windup/watch 期间冻结以保留挣扎动画。实测非抓捕时鸟/蝶在爪落前 0.32–0.45s 已飞离，命中点距离原位置移动 83–207px；valentines 日志见 `bird:alert`→`bird:fly`→`life:swat-miss` 与 `butterfly:flee`→`life:pre-dodge:butterfly`；鸟 180s 内 3 次捕获/3 次挣脱正常。
- **小鸟/蝴蝶清晰度重做（runtime.js + main.rs）**：
  - helper 玩具层按种类默认超采样：bird/butterfly **2×**、yarn/paper 1×（`JADE_TOY_SS=1..3` 仍可全局覆盖）；2× 下关闭 tiny-skia 逐路径 AA（由 2×2 box 下采样提供抗锯齿），大幅降低 CPU。
  - 玩具窗口由固定 300/280px 改为按精灵+影子的动态包围盒（鸟约 120×96、蝶约 110×96–128，高度按 32px 量化避免频繁重建），2× 超采样几乎不增加开销。
  - 蒙皮网格改为不透明更细色阶（步长 26）、更细白描边（2.4/1.7）；去掉二次“底色剪影整层填充”，改为三角面微膨胀封缝，运行流从 ~10.6k/13.2k 降到 ~5.6k/7.1k；`renderSkinnedMesh` 热循环标量化预计算旋转并缓存面层归属，精简不可见微三角，蝶翼/触角/腿批量描边。
- **性能（本地 invictus 预览 + valentines 交互桌面实测）**：bird 62.9–63.4fps、butterfly 62.8–63.7fps、四玩具 `yarn,paper,bird,butterfly` 62.9–63.4fps（启动首秒 57.8）；恢复 canonical yarn+tray 后 63.6fps。本地高负载主机下单鸟/单蝶 61–64fps、四玩具 52–60fps。验收截图见 `evidence-local/r10-20261227/val_v52/`。
- **清晰度是否用本机显卡/超算**：本轮清晰度提升是 helper 内部 CPU 渲染（V8 + tiny-skia）优化，无需超算；也**不需要** RTX 4060 Ti 参与（helper 未走 GPU 管线）；本机即可稳定 60fps。超算 A100 仍只用于 V8 高模/绑骨/动作等离线重任务（四作业仍排队中）。

## v5.2.0 追加 6（2026-12-28 · 鸟蝶细节/配色/体量/姿态修正 + 追逐减速/瞄准/专注 + 动作表 v4 + 2D→3D 方案调研）
- **小鸟**：修正收翅蒙皮骨骼扫掠方向（翅膀向后贴身收拢，不再朝前伸）；栖停取消纯垂直浮动 hop，改为偶发小幅跳跃+同步短步/转身/啄食/张望，频率降低、幅度减小更自然。
- **蝴蝶**：配色改为浅蓝/浅粉/浅黄（去掉紫色，Paw 同步）；体量增大（size 1.18–1.42）；栖息时面向镜头 3/4、身体微前倾，翅膀上举微扇（A≈1.02±0.22），不再低平怪角。
- **猫玩球/蝶**：追逐热点速度从 1.12×runV 降至 0.82×runV（≈353px/s）；拍击瞄准改用鸟/蝶可视屏幕坐标（不再瞄地面影子）；注意力衰减与抖动减半、watch/chase/stalk/pause 切换概率降至 0.05–0.10、远距切换阈值提高并延长间隔，更专注。
- **V8 动作表**：新增第三张六动作表 `gemini/n2_action_pose_sheet_v4.jpg`（双手交叠胸前/侧卧小憩/俯身拨水/振翅回旋/托腮好奇/静谧漂浮入睡），累计 18 个参考动作。
- **2D→3D 方案调研**：汇总 Tripo/Meshy/Rodin/AssetFurnace(TRELLIS.2+Pixal3D+SkinTokens+UniRig)/Mixamo/Cascadeur/Motion2MixamoRig 等成熟路线与取舍，推荐「多图/T-pose 图生3D + 自动绑骨 + 动作重定向」两段式；云端工具因需账号/积分仅调研比较、未逐一执行。
## v5.2.0 追加 11（2026-12-29 · 猫追逐侧滑根因修复 + 小鸟地面走跳 + 无玩具自主散步 + V8 动作表 72/表情表 + A100 底座）
- **猫追逐“错向直接漂移”根因与修复（engine.js + runtime.js）**：根因是 CatController 的位移由虚拟热点牵引，热点方向与身体朝向不一致时会触发 stand-off `back` 回正与 pointer-velocity lead，产生横移/倒滑；原 `steerTo` 只在航向误差 >49° 才切原地环转，24°–49° 仍直接拉热点，且 `ringPointer` 把热点放在猫身后/侧后方，短暂滑步在 VM 中表现为 `chase|walk` 70–102 帧 >35°、最大 178° 侧移。修复：engine 暴露 `setYaw(yaw)`；runtime 用 `scriptedDrive()` 直接按限速转向（6.5 rad/s，急转自动降速）并把隐藏热点始终放在当前朝向正前方（reach + 速度对应 excess），脚本化自主生活期间临时 `TUNE.back=0`、`TUNE.lead=[0,0]`（off 时恢复原值）；`ringPointer` 改为原地转向，不再把热点放到身后；`steerTo` 停止距离由 stand-off+16 改为 +8（消除 approach 距 windup 阈值 +14 之间 2px 刹停死区）。VM 验证：鸟/蝶/四玩具全开 65s `maxAng` 178°→**13.1°**、`bad35` 232→**0**；100s 追逐骤降 0 次、挥爪与捕获正常（鸟 6 次挥爪 2 次捕获，蝶落爪/惊飞/挣扎正常）；`swat_aim` 帧间指针最大 6.4–7.6px（热点隐藏，爪子 press 仍在冻结 windX/windY）。
- **小鸟经常走跳、不再全靠飞（runtime.js）**：栖停新增地面步行段 `walkT/walkDur/walkSX..`（0.75–1.5s 走 34–92px，双腿交替步态 stepPh/stepAmt、轻微身体起伏与摆尾）与更频繁的小跳（16–34px、0.24–0.38s）；每段后有 0.7–2.2s 停顿/张望/啄地；步行概率 70%、跳 20%、停 10%；自动起飞间隔由 1.6–3.6s/落地 2.8–6.6s 放宽到 10–22s/10–24s，连飞概率 36%→16%，被猫靠近/拍前判定仍立即惊飞。40s 无猫干扰统计：步行 18.0s（13 段）、跳 1.9s（6 段）、飞 5.0s（4 次），地面移动 924px。
- **猫不再长时间站着/坐着不动**：`observeMin/Max` 42/75s→**6/12s**；`next()` 始终运行 `lifeTick`，无玩具时也进入新的 `stroll/strollwake/strollpause` 自主散步状态（每次 1–2 段 130–320px 慢走，短停 0.8–2.2s），睡眠/坐姿先 28px 轻推唤醒再出发；脚本化生活期间 `TUNE.sitAfter/sleepAfter=1e9` 避免中途坐下/睡着卡死，off 时恢复。VM 240s：无玩具 `maxStationary` 240s→**9.1s（仅初始观察）**，之后持续散步；有玩具初始等待 42–54s→10–12s，之后正常追玩。
- **V8 设定扩充（Gemini，2 张新表起共 6 张新增）**：新增 `gemini/n2_action_pose_sheet_v8.jpg`（小跑/踮脚小跳/侧坐晃脚/合十许愿/俯身轻抚/回眸招手）、`v9.jpg`（展翅滑翔/振翅急停/俯冲/空中转体/坐云晃腿/仰面漂浮）、`v10.jpg`（指尖星芒/画圆施法/吹星尘/捧光蝶/光盾/召唤星光）、`v11.jpg`（交握轻晃/抚发/侧靠/背后探头/掩嘴轻笑/躬身致谢）、`v12.jpg`（蜷缩打盹/抱臂侧立/垂眸沉思/惊讶捂嘴/歪头困惑/闭眼深呼吸）、`v13.jpg`（展臂转圈/比心/单脚平衡/伸手邀请/托腮眨眼/后仰大笑），连同 v2–v7 共 **12 张 × 6 = 72 个动作**；新增 `gemini/n2_expression_sheet_v1.jpg`（温柔微笑/开怀大笑/惊讶/害羞/微怒/委屈 6 格表情胸像）；全部 2048×2048 纯白底。
- **A100 / AssetFurnace 底座进展**：经 Qoder 内置终端 Windows 控制台注入（`comp-test/conio.exe`）直接接管原 ssh 会话，已创建 `~/v8_3d`，解压 `image-to-3dlab`（AssetFurnace）到 `~/v8_3d/image-to-3dlab`，装 `uv 0.14.0` + Python 3.11，V8 front/back/left RGBA 经 envs.sh 中转至 `~/v8_3d/in/`（MD5 全部一致）；GPU 分区 `GPU-8A100` 需 `--qos=gpu_8a100`，探测作业 1488725 提交时全分区 96 GPU 占满、排队 117、预计 2026-12-30 04:12 启动；uv sync 依赖（3.5GB 级）在后台下载时 SSH 会话跨夜断开，需重新登录续跑并完成 Pixal3D 权重/预编译包与 SkinTokens 权重准备（TRELLIS.2 需申请 gated DINOv3；用户已同意申请，Hunyuan3D 在 CN 使用无顾虑）。

## v5.2.0 追加 12（2026-12-29 · A100 三后端环境就绪与作业提交）
- **超算接入**：密码/OTP 不由助手接收或保存；用户在内置终端登录后，用 Windows 控制台注入（`conio.exe`）接管既有 ssh 会话；hpc 登录节点 DNS 对部分域名不稳定，用远程 `sitecustomize.py`（UDP 223.5.5.5 回退）解决 Python 下载，GitHub 用 `--resolve` 走 CDN。建立 `~/v8_3d` 管理目录，未改动 `~/__CODES__/VisionPrime`。
- **Pixal3D（单视图+front/back 多视图）就绪**：HF 镜像下载 Q8_0 权重（5.6GB）+ 多视图 flows（5.9GB）+ BiRefNet-lite（180,666,557B）；GitHub release 预编译 `trellis-cli` 909,314,557B（SHA256 `c181b8e2…` 校验通过）解压到 `vendor/pixal3d-cpp/build`；`pixal3d_generate.readiness()/multiview_readiness()` 均 `ready: True`。
- **SkinTokens 自动绑骨就绪**：权重 1.6GB（检查点符号链接）+ Qwen3-0.6B config/tokenizer；codeload 源码 + portable patch；venv 安装 torch 2.16.0+cu132 / bpy 5.0.1，`bootstrap_autorig.py --check` 通过。
- **Hunyuan3D-2.1 就绪**：源码 + 锁依赖（跳过 PyPI 已消失的 tb-nightly，basicsr 系列 `--no-deps` + tensorboard 顶替）；CUDA 12.4 rasterizer 与 mesh_inpaint_processor 编译成功；权重 19.5GB（shape/VAE 本地 + PBR paint/DINOv2-giant HF 缓存 + RealESRGAN）齐全，`--check` 仅登录节点无 GPU 报 CUDA 不可见。
- **TRELLIS.2 就绪**：官方源码@75fbf01 + o-voxel/eigen；nvdiffrast/nvdiffrec/CuMesh(含 cubvh+Eigen)/FlexGEMM/o-voxel 全部在 CUDA 12.8 + torch 2.8.0+cu128 下编译；flash-attn 2.8.3 预编译轮子；TRELLIS.2-4B + TRELLIS-image-large ss_dec + TinyCLIP 权重从 hf-mirror 下完；DINOv3 从 ModelScope 公开镜像下载（1.21GB）填入 HF 缓存布局（`AutoConfig.from_pretrained(..., local_files_only=True)` 通过），BRIA guardrail 已应用，`--check` 仅报登录节点无 CUDA。
- **四个 GPU 作业已排队**（QoS `gpu_8a100`，当时预计 2026-12-30 04:12 起）：`1488725` probe；`1489585` golden（Pixal3D 4 组 fb+2 组 sv → SkinTokens rig → rig_check → idle/walk_woman/wave_b/jump/cheer）；`1489541` Hunyuan（2 seeds）；`1489582` TRELLIS（2 seeds）。作业脚本内置 `READY_*` 标记等待与分步日志；结果落在 `~/v8_3d/out/`。

## v5.2.0 追加 10（2026-12-28 · 抓/躲先判后拍+蝴蝶挣扎修复 + 追逐平滑油门 + A100 接入方案）
- **A100 接入现状**：本机非交互探测 `icy20231214@211.86.151.113:22` 返回 `Permission denied (password,keyboard-interactive,hostbased)`——服务端未提供 publickey，只有密码+键盘交互 OTP；而我的 Bash 工具是非交互 PTY-less 管道，无法在提示符输入密码/动态验证码，也不应让你在聊天里贴密码/OTP。已准备并本地烟测通过 `evidence-local/r10-20261227/comp-test/a100_agent.py`（Python 标准库 loopback HTTP：`/ping`、`/exec`、`/upload`、`/download`，默认 token `CursorA100-7f3k9Qx2`）：用户在 Xshell 登录并分配 A100 后，在 GPU 节点运行该脚本（127.0.0.1:8765），在 Xshell 建本地端口转发 `127.0.0.1:18765 -> <GPU节点或127.0.0.1>:8765` 并保持会话；我即可经 localhost:18765 非交互驱动 GPU 节点（无需密码/OTP）。备选：转发 Jupyter/ComfyUI/ttyd 端口；或管理员启用 publickey 后加入本机 `~/.ssh/id_ed25519.pub`。
- **抓鸟/抓蝶改为“拍前判定 + 真躲/真抓”（runtime.js）**：
  - `enterWindup` 时按概率（鸟 0.42 / 蝶 0.30，连续躲 2 次后第 3 次必抓，避免总也看不到挣扎）锁定 `swatPlan`：**不抓** → 在 `windT` 前 0.07–0.12s（爪子按下前）触发真实闪避：鸟 `birdStartFly(true)` 即时惊飞（到 0.17s 后 `hit` 时已离开 82px），蝶 `flitStartFlee` + 立即速度爆发（到 hit 时已离开 76–152px）；`doSwat` 仍向冻结空位挥爪并标 `miss`，`toyHit` 用独立 `swatResolve` 强制判空（即使中途切换到 gaze/chase 也不误抓），`playLeft` 保护 0.9s 确保爪子动画完整；**抓** → 蓄力/挥爪期间冻结鸟/蝶自主跳走或起飞，0.17s 后 `hit` 强制触发 `birdCatch()/flitCatch()` 搏斗。
  - **修复蝴蝶被抓住却从来没挣扎动画**：`flitStep` 的近距离警觉判定排在 caught 分支之前，被抓住后贴在猫爪上 `cd<scareR` 使 `alert` 累积并调用 `flitStartFlee()`，约 0.2s 就把 `caught` 覆盖成 `flee` 且不发 `butterfly:free`；现 caught 状态跳过警觉，挣扎完整持续 0.9–1.45s 并掉粉/挣脱离场（实测 caught→free=1.25s）；鸟 caught→free=1.27–1.33s。手动拍击捕获率鸟 0.15→0.28、蝶 0.05→0.12。
  - 验证：`catch_test.js` 鸟 100s：3 次挥爪（1 次拍前闪避 82px、2 次抓住并挣扎 1.27/1.33s）；蝶 110s：pre-dodge 移动 129px、`butterfly:caught→free 1.25s`；全玩具 100s：蝶抓 2 次、miss-dodge 流程正常。
- **追逐不再突然减速**：根因有三：①靠近移动目标时旧逻辑把热点 `hold` 在目标上，指针速度瞬间从 258px/s 掉到蝴蝶/纸团速度；②`overshoot` 扑过头后冷却不足 1.5s 内每 0.3s 重复触发，导致“冲-刹-冲”抖动；③目标停下时从全速硬刹到 0。现改为**按距离连续油门**：`chaseSpd=0.60×runV` 乘以 `ease=clamp((bd-rest)/zone,floor,1)`（移动目标 zone=190×scale、floor=0.16；静止目标 zone=170×scale、floor=0.14），远处全速、接近平滑收油成潜行/踱步，静止目标以慢步进入 windup；删除近身 hold 与 overshoot 抖动逻辑。VM 100s 全玩具“追逐骤降”检测从 18 次→2 次（均为边界：chase 刚启动、蝴蝶抓放结束各 1 次；追逐中段 0 次）。
- **部署/状态**：valentines 部署新 helper 并恢复 canonical（tray+helper 63.1fps，`engineJs=309591B`，Active=cat-cursor/Prop_toy=yarn/star）。

## v5.2.0 追加 9（2026-12-28 · V8 本地多视图模型实测 + 8GB/A100 选型结论）
- **本地 8GB 实测（invictus = 本机 RTX 4060 Ti 8GB / 34GB RAM / CUDA 12.8 torch 2.11）**：下载并跑通 **Hunyuan3D-2mv-Turbo 多视图形状模型**（`D:/jade3d/models/Hunyuan3D-2mv` 4.93GB + `Hunyuan3D-2/hunyuan3d-vae-v2-0-turbo` 0.41GB；输入 V8 三视图 front/left/back RGBA：`input/n2_{front,left,back}_v8_rgba.png`）。`enable_model_cpu_offload` 因该自定义 pipeline 无 `.components` 不可用（CPU 装载 322.8s 后报错）；改为直接 GPU 装载 254.5s（磁盘冷读慢），**5 步 / octree 320 / 7.42GB 可用显存下推理 150.1s 成功**，输出 `mesh/n2_shape_v8_mv.glb`（218,066 顶点 / 436,462 面 / 7.86MB）与五视角预览 `mesh/n2_shape_v8_mv_preview.png`。对比原单图 2mini v8（`n2_shape_v8_preview.png`）：多视图版**蝶翼前后翅分离、翼面更薄更平整、裙摆/双腿/手臂轮廓明显更清晰**，但仍是白模（无贴图/无骨骼），面部仍糊、部分丝带与裙边融合；证明 8GB 可跑多视图形状，但贴图（Paint-2.0-Turbo 14GB / Paint-2.1 21GB 级显存）与自动绑骨在 8GB 不现实。
- **本地选型结论**（同日调研）：8GB 理论首选 **Pixal3D（ComfyUI int8_convrot 约 4.9GB + lowvram，4 视图、PBR、MIT；或 AssetFurnace 的 Windows 有限测试路径）**，但 ComfyUI 整套依赖/权重安装成本高、尚无 4060 Ti 实测；**TRELLIS.2（4B）官方 ≥24GB**，Hunyuan3D-2.1 合计 ~29GB，均需 A100 40/80GB；Hunyuan2mv 是 8GB 当前可实际跑通的最高形状质量。自动绑骨本地首选 SkinTokens（≥14GB，需 A100 或量化卸载），A100 上可用 TRELLIS.2/Pixal3D + SkinTokens/Kimodo 或 AssetFurnace 整合；需用户提供 A100 访问方式后做正式带贴图/绑骨对比。
- **已交付的真机视觉证据**：`comp-test/out_liveverify/`（125 帧整屏，life 开始→返回→再追玩）与 `out_livesleep/`（sleep 后移动光标 14 帧整屏）+ `live_cat_sheet.png`/`live_sleep_cat_sheet.png`；确认星形热点中心与物理光标完全重合、睡眠唤醒不再侧躺漂移、奔跑姿态与位移同向。

## v5.2.0 追加 8（2026-12-28 · 猫转向/追姿/唤醒原位修复 + 热点跟手确认 + 四玩具全开 60fps + 小鸟跳跃/啄地 + V8 本地2mv）
- **猫“侧躺漂移/追逐姿态乱”根因与修复（runtime.js）**：
  - 根因：CatController 的根位移会无视身体朝向直接被模拟指针“拖走”（真实鼠标下自然，但脚本虚拟热点会突变）；上一版 `windup` 每帧把指针贴到仍在滚动的球/飞行的鸟蝶上、`approach/chase` 在猫尚未停稳转向时就进入蓄力，停下 0.5s 后控制器还会自动 idle look-around 让身体转离目标并在热点周围绕动；`return` 时热点以 1.68×runV 滑走会把仍处于 wake/lieDown 姿态的猫直接拖过桌面（用户截图的黑猫侧躺漂移就是 sleep/tosleep→return 的 wake 阶段）。
  - 修复：新增 `steerTo()`——目标在正前方 ±49° 内才推进热点，否则把热点放到猫的 stand-off 圆环上（`ringPointer`，按目标方位每帧 hold，零速度样本）让猫原地转向后再走；`holdTowardToy` 同用圆环保持；`TUNE.faceAfter=1e9` 仅在自主玩法/凝视/蓄力期间禁用 idle look-around（off/return/find 恢复 0.5s）；`approach/chase` 到达 stand-off 后须 `preyStill + closeCalm`（帧速度<48px/s、朝向点积>0.80、非 run/wake）才进入 `windup`，否则原地 hold 等待；`windup` 进入时冻结 `windX/windY` 并**每帧喂同坐标 pointerMove**（避免控制器沿用旧指针速度继续滑行），目标漂移>22px 或球速>65 立即中止回 chase；达标后按冻结坐标 `press`，指针全程 0 跳变；`rawMove/doSwat` 不再调用 `pointerLeave`；修正 `lifeStuckT` 仅在 approach/chase 真正静止卡住时才累计（不再在玩具靠近出生点时 30s 后莫名放弃）。
  - **return 唤醒重写**：若 frameState 为 sleep/lieDown/wake，热点先不移动，沿猫→热点朝向向外轻推 28px 触发 fast-wake（对齐向前的小幅 lurch），等 wake 结束（回到 idle）后热点才以 1.0×runV 通过 steerTo 滑回真实光标；VM 验证 sleep→move：wake 阶段 `ang=0`、位移对齐，run 阶段 0–15° 收敛到 0°，不再侧躺横移。
  - 验证：全玩具 VM 65s：windup 期间位移错向帧 0、每帧指针跳变 0（鸟 11 次/蝶 0–4 次拍击全在 `st=idle` 或停稳态，bd 23–61px）；`chase|run` 平均夹角 2.7–3.5°、`tired` 1.2°、`wander` 3–5°、`gaze/find` 位移错向 0；仅转向起步瞬间有 ~0.1s 的快速拧身。
  - **真机整屏视觉验收（valentines，2048×1152，录 125 帧）**：抓取 helper 自己生命周期的整屏序列（out_liveverify/out_livesleep）确认：①星形热点隐藏/显示与真实光标一致，光标移到物理 (520,750) 后每一帧星心精确在 (520,750)；②sleep→移动鼠标后猫从右侧原地 wake 然后正常奔跑向左，无侧躺漂移；③life 中 chase/返程夹爪/走位姿势与朝向一致（不再只看 toy 小窗裁剪图）。
- **热点“不跟鼠标”定位**：热点代码本身按 `GetCursorPos` 每帧绘制在真实光标处（实测星心 0px 误差）；用户感知延迟主要来自 helper 单线程在“4 玩具全开+life”时掉到 ~31fps，加上远程 GameViewer 画面延迟；另外自主生活期间热点会**按设计隐藏**，鼠标一移动立即重新显示。性能修复见下。
- **四玩具全开回到 ~60fps**：纸团折痕/纤维/褶皱面改为按色阶+深度带批量 path（≈130→15 条绘制指令，单纸团 47.7→61.4fps）；玩具浮层默认 1× crisp-AA（保留 `JADE_TOY_SS=2` 可选 2× 超采样），valentines 预览：bird 60.6 / butterfly 60.4 / paper 61.3 / yarn 61.1 / **all4 267 帧/4.60s=58.0fps**；真机全开 status：61.9fps（早段）、53–58fps（运行中）；恢复 canonical（yarn）62.9fps。
- **小鸟跳跃/点头修正（runtime + Paw 同步）**：跳跃改为 0.22–0.32s 内沿位移插值滑行 8–22px + 2.3px 小弧 + 前倾，不再“先瞬移位置再原地上下浮动”；啄食由 0.44rad 点头改为真正啄地（颈部前倾 ~58°、头部同步下移 3.9 单位，使喙尖到达脚底 y≈-13；啄食时取消 look/tilt 偏移），偶发连啄两下；空闲抬颈点头频率减半、幅度减小（2.6–5.4s 一次，0.18–0.40）；Paw 端同步 hop 插值与更深的啄地头部下移。
- **V8 本地模型（进行中）**：调研结论 8GB 4060 Ti 首选 Pixal3D(ComfyUI int8+lowvram)/AssetFurnace，TRELLIS.2 需 A100 24G+；先行下载并在 4060 Ti 上实测 Hunyuan3D-2mv-Turbo（4 视图多视图形状，4.93GB）+ VAE-2.0-Turbo（0.41GB），配合 `enable_model_cpu_offload` 以适配 8GB 显存；结果见下方追加 9。

## v5.2.0 追加 7（2026-12-28 · 小鸟自主飞行+多关节蒙皮 + 鸟蝶/纸团清晰度重做 + 拍击全程可视瞄准 + 36 动作表 + 云端报价调研）
- **小鸟会自己飞了**：栖停新增 `nextFlyT`（1.6–3.6s 首次，落地后 2.6–6.6s，36% 概率连飞两段），到点自动 takeoff→fly→perch（`bird:takeoff/bird:fly/bird:perch`），不再只等猫/鼠标惊飞；被猫靠近仍会惊飞；飞行中加入高度起伏、二次曲线、转向 roll、俯仰 pitch、尾扇/尾摆与滑翔段；VM 90s 仿真：takeoff 15 / fly 22 / perch 22 / flush 7 / dodge 7，约 29% 时间在飞。
- **小鸟可动关节扩充**：蒙皮骨架由 7 骨升至 20+ 骨：颈部/头部（look/neck 抬低头/peck 啄食/tilt 歪头 + 飞行时头部反向稳定）、下颌 `jaw`（张嘴鸣叫）、`crest` 冠羽；每侧翅膀 3 段——肩 `wIn`、腕 `wMid`、指端 `wTip`（副羽/初级飞羽分别绑定，腕/指端有相位滞后的屈伸与后掠）；5 根尾羽各自 `tail0..tail4` 独立骨骼（随 tailFan 开合、转向摆尾、roll 扭转）；双腿 `legU/legD` 大腿+小腿+趾（飞行收腿、栖停屈膝迈步）；栖停新增蓬羽 ruffle、偶发抖翅/鸣叫/歪头；纯垂直浮动 hop 彻底移除（仅与短步/转身配对的小幅跳）。
- **小鸟/蝴蝶清晰度与抗锯齿**：helper 玩具浮层 raster 改为 **2× 超采样 + 盒式降采样**（`Raster::new_ss(.., 2)`，仅 4 个玩具浮层启用，主猫流不变）；蒙皮网格渲染改为按骨架层（body/head/wingL/wingR/tail/leg）分组 + 层内/深度带/受光色量化批量绘制，白描边改为三角外扩 union 单次 fill（去掉巨大的三角汤 stroke 与逐层同色描边），既提升边缘锐度又把真机帧率拉回 60fps；鸟网格加密（body 11×6、head 10×5、20+ 飞羽用 4 段渐尖羽片），白边收窄（鸟 3.0K、蝶 2.2Kf）。
- **蝴蝶**：翅轮廓由 8 点加密到 12 点、4 圈径向渐变环（色斑更细腻）、翅脉改为按翅骨投影的细线叠加；体节 5→6 面；体量 1.22–1.46；浅蓝/浅粉/浅黄配色保留；翅缘/斑点与真实 3D 拍翅、栖停、捕获挣扎共用蒙皮。
- **纸团重做（JS + Paw）**：不再像“带缺口的米色饼干”——改为白色皱纸球：Fibonacci 均匀分布的 26 个局部褶皱三角面（按真实球体旋转矩阵 + 左上正面光照实时算明暗，冷灰阴影/暖白高光，按深度排序叠画）、22 条带亮边的折痕折线、44 根细纤维、内侧柔边阴影与细灰折边（去掉原粗米色内圈）；轮廓改小起伏+约 13% 压扁区（保留约 15% 滚动半径差以维持“外圈快/平面慢”的不均匀滚动，滚动弧长仍严格等于位移）。
- **拍击不再瞬移（修正上轮“拍击瞬间爪子瞬移”）**：根因=蓄力时虚拟指针停在鸟/蝶地面投影点，拍击才把 `press` 改到可视点；现 `toyPoint()` 对鸟/蝶**从 approach 起**就返回可视屏幕点（`birdScreen/flitScreen`），approach/windup/chase/hold/doSwat 全部同一坐标，指针自始至终平滑追随（VM 鸟 7 次/蝶 4 次拍击，帧间指针位移最大 9.2px/8.1px，无跳变；拍击时 `bd=29–67px` 均在爪可及范围）。
- **追逐再减速**：`chaseSpd` 0.82→0.60×runV（≈353→258px/s）；Paw 端 approach/chase 改用 `SetPawAimPointer` 限速（150/255dpi px/s）平滑牵引，不再每帧把指针瞬移到玩具。
- **Paw 同步**：纸质/森系纸团外观重做；小鸟自主飞行（nextFlyT/连飞/事件）与纯垂直浮动移除；approach/chase 限速；保留既有 3D 投影鸟/蝶/纸团绘制。
- **V8 动作设定表扩充至 36**：新增 `gemini/n2_action_pose_sheet_v5.jpg`（背身回望/踮足旋舞/捧卷阅读/侧耳倾听/惊讶后仰/抱膝蜷浮）、`v6.jpg`（施法指引/仰头迎光/轻跃/盘腿冥想/趴云托腮/回身挥别）、`v7.jpg`（提裙行礼/手搭凉棚远眺/侧身伸懒腰/轻抚心口舒气/优雅翘腿坐/俏皮飞吻）；连同 v2/v3/v4 共 **6 张 × 6 动作 = 36 个全身动作**（均以 V8 基准，单脚松垮螺旋丝带，纯白底无裁切，2048×2048）。
- **云端 2D→3D 费用与限制调研（2026-12-28 官网价，结账页为准）**：Tripo Studio 免费 200 积分/月（公开非商用/1 并发/限导出），Pro $20/月（¥140）3000 积分/10 并发/私有商用/无限导出，绑骨 20 积分（≈$0.13），多视图 25+20 积分≈$0.30，API 多视图贴图 ¥2.80+绑骨 ¥1.75；Meshy 免费 100 积分/月（10 次无贴图下载/CC BY 4.0），Pro $20/月 1000 积分，生成 20–35 积分+绑骨 5+动画 3/条，私有商用；Hyper3D Rodin Creator $30/月（年付 $24）30 积分，Business $120/月 208 积分含 API（5 并发），Gen-2.5 0.5–1 积分，绑骨单价未公开；腾讯混元 Hy3D 3.6 按量 30–100 积分/次（1 积分=$0.02）+绑骨 10 积分（$0.20），支持 8 视图/200 万面。小规模试做 V8 推荐 Tripo Pro（或 API 按量约 ¥4.55/次），备选混元按量 $2.20/次。
- **测试/真机**：VM 仿真无运行时错误；valentines（effScale=1.438）预览 4.5s：bird 279 帧=60.4fps、butterfly 278 帧=60.3fps、yarn 281 帧=61.4fps、paper 220 帧=47.7fps；已部署新 helper/Paw 到 valentines 并恢复 canonical（`Active=cat-cursor / Prop_toy=yarn / 星形提示 / tray+helper 63.7fps / engineJs=297204B`）；本地 Paw 预览（paper,bird,butterfly 3.5s）无崩溃且新纸团/鸟可见。

## v5.2.0 追加 5（2026-12-28 · 注意力概率选玩具 + 灵动追逐/试探/急转/凝视 + 鸟蝶骨骼蒙皮网格 + 纸团滚动精确绑定 + V8 更多动作表）
- **纸团滚动与位移严格绑定**：JS/Paw 去掉 4.6 倍与陡缓区角速度人为倍率，改为无滑动滚动 `ω = v / (R·rNorm(roll))`，滚动弧长=实际位移。
- **小鸟/蝴蝶不再瞬移**：根因=飞行中被拍时中途缩放 `flyDur` 使参数曲线位置跳变（Paw 同）+ 蝴蝶逃跑速度误乘 2.6 导致 ~1200px/s；现飞行中只切换 escape 状态不改路径参数，蝴蝶 flee 速度改为 280–400px/s 平滑加速；捕获时 0.14s 平滑拉到猫爪再挣扎并平滑挣脱。
- **蝴蝶可极少概率被抓**：拍中判定 5% 触发 caught（持续 ~0.9–1.45s 抖动/闪粉/挣扎），随后从当前位置平滑惊飞，绝不瞬移；猫在其被握期间定格注视。
- **小鸟/蝴蝶升级为真正骨骼蒙皮网格**：内置猫重写为三角网格 + 线性混合蒙皮管线（顶点绑定骨骼与权重、骨骼层级：鸟 root/head/wingL/wingR/tail/legL/legR，蝶 root/wingL/wingR；3D 姿势→相机俯视/透视投影→每面法线光照/背面剔除/按深度排序→白描边两遍→着色填充防缝）；鸟为椭球体 80 面+头球+喙锥+冠羽+尾扇+双翼 20 羽+腿，蝶为 11 环体节+前后翅扇面 UV 着色（斑纹/翅缘/斑点在网格顶点颜色中）。保留眼睛/触角/足等骨骼附着细节。Paw 端同步纸团精确滚动、鸟不瞬移、蝴蝶稀有捕获与不瞬移。
- **自主生活灵动化与注意力概率模型**（runtime.js）：
  - 多玩具注意力 `attn` 权重（狼羊、纸团、小鸟、蝴蝶）每次更新按距离近者更高、随机漂移；归一化后钳制在 [0.1,0.5] 且和为 1（两玩具时 .5/.5）；当前焦点每帧缓慢衰减（0.055/s→0.28 下限），未选中者缓慢回升；选择新交互对象用轮盘抽样；远目标追不上时按权重/距离切近处对象。
  - 新增行为：`probe`（试探停顿后猛扑）、`overshoot`（高速追击时向猎物前侧扑过头再急转身，`life:overshoot`）、`gaze`（玩累后望着鸟/蝶缓缓远去再累）、`stalk` 低伏潜行靠近；拍空或猎物逃脱时 86% 直接续追不等停顿；watch 缩短至 0.22–0.55s；玩时长 300–480s、睡 45–140s、醒后玩 18–42s。
  - 打扰唤醒：休息/睡眠时小鸟或蝴蝶靠近猫 150–165px 有概率打扰（冷却 14–16s）使猫醒来去玩它（`life:disturb=`）。
  - 返回热点速度：虚拟热点回真实指针改 722px/s（1.68×runV），猫以较快速度追上且非瞬移。
  - 仿真验证：注意力 min .1 max .5；all-toys 160s：43 次 windup/42 swat、19 次鸟闪避、1 次稀有捕鸟、13 次 overshoot、probe、目标切换（yarn/paper/bird/butterfly 均有交互帧）无异常；纸团 roll 范围大幅下降（精确无滑动）；鸟/蝶 chase_bird_test 无大跳变；网格 ops 峰值 19,516 < 131k。
- **V8 动作表扩充**：新增第二张六动作表 `gemini/n2_action_pose_sheet_v3.jpg`（侧身摆腿/俯冲探身/害羞掩口/仰身伸懒腰/旋身侧望/双手捧星施法），共 12 个参考动作。
## v5.2.0 追加 4（2026-12-28 · 猫自主运动改为热点原生跟随 + 小鸟/蝴蝶真 3D 多视角透视 + V8 动作设定表）
- **修复自主生活“漂移/腿朝错方向/绕热点转圈”**（runtime.js）：根因=此前用 `moveToward` 在猫身前放“胡萝卜”虚拟指针（`bodyR/dirF + step`）直接推猫，而 CatController 的原生步态/转向/步频是按真实光标跟随设计的，胡萝卜导致身体位移方向与朝向/步态脱节且挥爪停距（116px）远大于控制器的 41.8 单位站距；watch/stalk 固定点又触发控制器在指针半径附近绕圈。现已彻底移除 `moveToward/setTarget`，改为**与热点完全一致的原生指针跟随**：
  - 虚拟指针 `rawMove/glideTo`：approach 以 122px/s 滑向玩具、chase 以 ~482px/s 追玩具（不瞬移，逐帧 ≤8px）、wander/tired 以 88px/s 滑向目标；指针停在玩具/目标上，猫用引擎自带 walk/run/turn/dash/gait 追上来，朝向与落脚完全由控制器驱动；`windup` 只把指针留在玩具上，`doSwat` 直接 `ctrl.press(side, 玩具屏幕坐标)`，命中点=玩具中心；`watch` 不再移动指针直到爪落；`stalk/pause/watch/tosleep` 将 `TUNE.sitAfter` 调至 0.36–0.38s 及时坐下（消除原地绕圈），find/approach/chase/windup 恢复 1.0s；`return` 也改为把热点以 430px/s 滑回真实指针位置，猫自然追上并交接（无闪现）。
  - 验证：精确坐标诊断（不再用取整 `toyInfo.cat`）显示 approach/windup/chase/wander/tired 稳定态朝向-速度夹角 0–3°、无漂移；中断返回 1.85s 跑回 500px 外热点（max 7.9px/帧≈474px/s、稳定态 0 次 >40° 错向），到点 sit 无绕圈；Node 仿真 yarn `17 swat→17 hit→push`、all-toys 同屏切换+稀有捕鸟正常；valentines 真机 `life:start→windup→swat bd=60→push:paper`、`life:wander`、蝴蝶 basking/takeoff 日志与 m28 截图（四玩具+猫同屏）。
- **小鸟 / 小蝴蝶真 3D 多角度透视（JS runtime + Paw HintLayer 同步重写）**：
  - 公共 3D 管线：对象处于局部 3D 坐标（x 前、y 上、z 侧），由 `yaw`（地面航向，由屏幕速度经地面压缩换算 `atan2(vy/VA, vx)` 平滑推导）、`pitch`（爬升/俯仰或前倾）、`roll`（转弯侧倾）做 3D 旋转，再叠加约 20° 俯视相机与透视投影 `f = camD/(camD - z)`；按投影深度对部件/双翼排序绘制，先白色轮廓 union 再彩色填充（两遍式羽片/翅形）。
  - **小鸟**：由多球体合并为单一 3D 椭球体轮廓（支撑函数采样 40 点）+ 裁剪内渐变胸腹/背部软阴影（从正面/3/4/侧面/背面随 3D 朝向连续变化，不再只是左右镜像侧脸）；头球+可转头/啄食偏移、3 簇冠羽、双眼按法线可见性（正面/3/4 见双眼、侧面见近眼、背面隐藏）、3D 锥形上下喙（含开口/高光/投影）、3D 尾扇 5 羽、双翼对称 3D 羽片（肩-腕-初级/次级飞羽+覆羽，收拢/展开随时间平滑）、站立/收腿、腹部渐层；飞行 yaw 随速度与曲线转弯，pitch 随爬升/俯冲，roll 随转向速率银行倾斜；perch 时随机面向 3/4 前侧并转头；被抓住时转向镜头挣扎。预览多帧见 b3h_sheet（正/背/顶/3/4 多视角）。
  - **小蝴蝶**：翅面 UV（前后翅 8 点轮廓）经 3D 拍翅角旋转（`sin/cos A` 投影）→ body pitch/yaw/roll（飞行时前倾、hover/bask 直立、转弯侧倾）→ 相机透视投影；翅脉/斑点/亮斑均用同一 UV 投影并随翅面透视变形；双翅按深度排序置于身体前/后（侧面近翅在前、远翅在后，正面双翅在身后）；身体 6 节球体 3D 链、触角/棒端、复眼按法线可见、bask 时可见三对足；不再永远是正面 2D 蝴蝶。Paw 端 GDI+ 同构实现（PawToyOverlay 3D 投影+双遍白描边+AddClosedCurve 翅形）。预览 f3e_sheet 覆盖正/背/顶/侧/3/4 视角；Paw 预览 bird/flit 放大核对。
- **V8 动作设定表 v1/v2（为 3D 骨骼绑定与动画制作准备）**：以 V8 单脚松垮螺旋丝带为唯一基准，Gemini 产出 2×3 六个全身动作：①悬浮待机（一腿伸直、另一腿微屈、双臂自然垂落微张、手腕手指放松）②悬浮漂浮变体（侧倾、一腿明显微屈、一手轻抬翻掌、发裙飘动）③轻招/挥手④好奇俯身（双手身前轻靠）⑤侧身回眸（一手轻抬靠近脸颊发丝）⑥空中蜷坐休憩（双手一撑膝一放）；均要求肩肘腕髋膝踝关节自然准确、手指放松微曲、脊柱 S 曲线与重心稳定、绝不木偶僵硬。v1 因两列贴边裁切作废，重发版式约束后 `gemini/n2_action_pose_sheet_v2.jpg`（2048×2048 六格完整，v1 留存对比）。后续动作制作以此表为准。
- **备注（valentines 环境）**：测试期间发现华硕 OLED 保护屏保 `OLED Care Screensaver.scr` 启动会切换输入桌面，导致 helper 判定 `desktopOk=false` 自动挂起；已结束该屏保进程后完成全部真机验证并恢复 valentines 运行态（`Active=cat-cursor / Prop_toy=yarn / 星形提示 / tray+helper 63fps`）。

## v5.2.0 追加 3（2026-12-28 · 玩具多选共存 + 修复“只坐球旁不玩” + 高复杂 3D 小鸟/小蝴蝶 + 不规则纸团 + 路径 B v8 单脚松垮螺旋丝带）
- **修复：猫不再“坐球旁什么也不动”**（runtime.js 自主生活）：根因=停距 `ballReach()=r+92≈116.7px` 与挥爪门槛 `bd<=112` 冲突，`approach→windup→approach` 每帧循环。现 windup 挥爪门槛改为 `bd<=ballReach()+22`（球）/ `+62`（蝴蝶）且 `ballSpeed()<170`；蝴蝶/小鸟在 windup 失去目标改 `chase` 而非原地重进 approach；`lifeStuckT` 不计 find 阶段；挥爪命中判定对自动挥爪增加 30px 伸爪容差。Node 仿真（lifeFast 4，260s）：`windups 16 → swats 15 → pushes 13`，chase/stalk/wander/pause/tired/sleep/wake 全链路正常，无 miss/无死循环。
- **多玩具共存/独立开关**（不再互斥）：
  - 内置猫 `setToy` 接受 CSV/数组（`yarn,paper,bird,butterfly`，兼容 `none/mouse`），`toyFlags` 维护各玩具；`ballYarn/ballPaper` 共用物理工厂 `makeBall()`；`lifeToy` 在启用玩具间随机选择，`watch/stalk/pause` 后 24–26% 概率切换对象（`life:toy=…`）；抓取/最近玩具路由 `NearestToy`，`toyHit` 自动挥爪按 `swatToy` 命中对应玩具。
  - helper Rust：`--toy`/`Prop_toy` 支持 CSV（`norm_toy`）；主循环创建 4 个分层玩具窗（`JadeCursorCompanionBall` + `Ball2..4`）；`toyFields` 改为按 `;` 分组的 `toy,bx,by,bw,bh,front,nOps,offset`（每组指向共享 `btoybuf` 的独立 ops 区间，缓冲扩至 128K floats）；置顶循环/暂停隐藏/退出清理全部覆盖 4 窗。顺带修复 Rust `composite_clip()`：clip 内填充此前按覆盖权重直接替换目标 alpha（导致半透明叠色挖洞/纸团发虚），改为正确预乘 src-over（`k = srcA*cov`）。
  - Paw 3D 猫：`PawToyOverlay` 按种类拆为 4 个独立分层窗（yarn/paper/bird/butterfly，各自 104/300/280·dpi 尺寸）；`BallToy` 双球物理（各自抓取/拖拽/摩擦/回弹）+ 小鸟/蝴蝶独立屏幕坐标；registry/CLI `Prop_toy` CSV；生活状态机 `lifeToy/PickLifeToy/MaybeSwitchToy` 同步；手持模式可拖拽任意球。
  - UI：替身设置卡「玩具（可多选）」改为 2×2 四个独立开关（毛线球/纸团/小鸟/蝴蝶，内置猫与 Paw 各一套）；`Companion.NormalizeToyCsv/ToyHas` 持久化 CSV，`--companion-setting toy=yarn,paper,bird` 兼容多值；默认仍仅 `yarn`（向后兼容）。
- **小鸟重做（与猫复杂度齐平的真 3D 向量 rig，不是纸片）**：独立屏幕坐标（地面锚点 x,y + 高度 h）、chase/fly 曲线路径；16 层结构：头部渐变+额顶高光+腮红+白喉斑+冠羽 3 簇（随动）、大眼（虹膜/瞳孔/双高光/眼睑眨眼/眉线）、上下喙+口内暗腔+下喙开合+高光+鼻孔、身体三层渐变+胸腹羽纹弧线+肩高光、尾羽 5 片扇（开合+弹簧滞后+深色羽尖带+羽轴）、收拢翅 4 层叠羽、展开翅（水滴翼臂+6 根圆头初级飞羽带深色翼尖/羽轴+4 根次级飞羽+两排覆羽+肩高光）、站立双腿（白描边橙腿+4 趾+步伐/跳跃抬起）与飞行收腿、羽毛（双色羽片+羽轴+阵风飘落）、地面软影随高度缩放。行为：啄食/跳跃/张望/小步走/眨眼，靠近惊飞，起飞时下蹲展翅，随机弧线/起伏/滑翔/落地收翅。**捕获改为稀有**：栖息挥爪 15%、起飞/早飞窗口 28%、极近擦碰 12% 才抓住；其余 `bird:dodge` 爆 1–3 片羽毛并立即惊飞/加速逃逸（长测：21 swats → 15 dodge、1 caught→free→escape、31 flush/fly/perch）。
- **新增小蝴蝶（纯 3D 翅面投影，复杂程度齐平）**：`flit` 对象 + 3 套配色（蓝紫/琥珀/丁香，随机）；3D 拍翅：翅面绕体轴旋转角 `A` 实时投影（`cos/sin` 矩阵透视收敛/展平），每侧前翅+后翅（贝塞尔轮廓、白描边、深色翅缘、内层亮斑、翅脉 4 条、主斑+副斑+高光点）；身体（4 节渐变腹节、绒毛胸节、头、大复眼+双高光、棒状触角带摆动+白描边、bask 时可见 3 对足）；行为状态机 `flutter/flee/bask`：施压式惊觉（警觉累积，不硬半径急转）、随机游走+正弦飘摆+滑翔停顿、落地合翅慢扇/晒翅（bask）、靠近/挥爪→惊飞逃逸并爆闪粉尘埃，**永不被捕**；Paw 端同构 GDI+ 3D 翻翅绘制（Matrix 投影）与状态机。
- **纸团重做（不规则凹凸+滚动变速+上下浮动）**：`paperShape(ang)` 周期轮廓：约 2/3 外圈为近平台大半径缓坡，1/3 外圈为小半径陡峭褶皱区（`sin 5/11` 高频凹凸）；滚动角速度 `ω = v / (R·rNorm(roll))`（陡区半径小→转得快，平台区→转得慢，`1.12/0.88` 修正）；中心高度随 `rNorm(roll)` 上下浮动（bob），高速/落地冲击产生 squash 挤压；轮廓多边形随 roll 旋转，内部碎面/折痕用双轴滚转投影，高光/暗部/凸起楔形随轮廓旋转；Paw 端同步物理与 GDI+ 不规则轮廓绘制（PathGradient+clip+凸楔+3D 碎面）。
- **valentines 真机验证**：`windows` 同时出现 4 个玩具窗（Ball 207px 毛线球、Ball2 223px 纸团、Ball3 298px 鸟、Ball4 264px 蝴蝶）+ 主窗+提示窗；内置猫（life-fast 10，52s，日志+39 张截图）：`life:start→windup/swat→push:paper(577)→toy=butterfly→windup/flee/dodge/bask→…`，m18 截图四玩具+猫同屏（纸团为不规则纸块、小鸟蓝白、蝴蝶丁香）；Paw（life-fast 10，log 全事件）`bird flush/fly/perch/dodge、butterfly bask/flee/takeoff、swat→push:yarn 562/1485/546、toy=yarn`，p10 截图四玩具同屏放大核对（鸟/纸团/蝴蝶/毛线球造型细节）；Paw 纸团专测 `swat→push:paper 1421/547/1469`；UI 截图 `val_uimulti2_crop.png` 显示 2×2 开关全开，点击纸团/毛线球开关后注册表 `Prop_toy` 依次变为 `paper,bird,butterfly` / 再还原；最终已恢复 `Prop_toy=yarn`、Active=cat-cursor、星形提示、tray+helper 运行（62.8fps，新 engineJs 238,982B）。
- **路径 B v8（单脚松垮螺旋丝带）**：以 v7 为基准只改脚部——仅一只脚（她的右脚）松松螺旋缠 2–3 圈极细半透明淡紫/淡银丝带，间距不等、末端轻垂似将滑落，另一只脚完全裸足无饰物；`gemini/n2_tpose_turnaround_v8_single_ribbon.jpg`（2048×2048 2×2 三视图）。抠图 `input/n2_front_v8_rgba.png` 612×950；Hunyuan3D-2mini turbo（8 steps/oct 320，infer 52.7s，载入 57.6s）→ `mesh/n2_shape_v8.glb`（326,856 顶点 / 654,136 面 / 11,772,692 B）；`mesh/n2_shape_v8_preview.png` 五视角，对比图 `mesh/n2_v7_vs_v8_preview.png`、`gemini/n2_v6_v7_v8_front.png`。

## v5.2.0 追加 2（2026-12-27 · 圆环空心细描边 + 全窗置顶 + 除“热点旁抽搐” + 清退纸片人替身 + 玩具 3D 纸团/活的小鸟 + 路径 B v7 玉足）
- **热点圆环改回空心细描边**：默认不填充、内部完全透明，只留一圈细轮廓（1.45·dpi）+ 极淡外晕；helper `draw_hint_ring_sk`、Paw `HintLayer` 圆环分支、样式对话框预览三处同步（四芒星维持白+淡青蓝描边；自定义/反差色不变）。valentines 截图确认细空心红环。
- **替身/玩具/热点全窗置顶**：helper 主窗、玩具窗（保持猫前/球前后序）、热点窗与 Paw 主窗/玩具/热点窗每 180ms 重新 `SetWindowPos(HWND_TOPMOST, SWP_NOMOVE|NOSIZE|NOACTIVATE)`；valentines 实测猫与星形提示绘制在任务栏之上（top1 截图）。注：Windows UAC 安全桌面是独立桌面，普通进程无法绘制其上（如把 UAC 设为“不调暗桌面”且以管理员运行管家，可尽量覆盖提示窗）；任务栏/托盘浮窗/置顶弹窗可由高频重提覆盖，窗口均保持 WS_EX_TRANSPARENT 点击穿透。
- **修复 Mouse without Borders 回原机后“热点旁抽搐/原地循环”**：根因=鼠标切走后原机热点停在屏幕边缘，猫开始玩耍但球被逼到角落、反复贴身挥爪；且指针微抖动会不断打断/重置观察。修复（runtime.js）：`move()` <4px 抖动不打断自主生活、<2.5px 不重置观察计时；挥爪后若球仍停在首次锚点 190px 内连续 2 次→强制 2 段远距离闲逛（≥240px 且远离起始点 220px+）；玩耍中持续停留在起始点 190px 内超过 28s→提前累→去远离起始点的随机点睡；goTired 选点评分偏向远离起始点；watch/stalk/pause 均检查近球计数。
- **清退纸片人替身**：按用户要求移除全部 2D 纸片/贴纸/精灵图风格替身——cursor-themes 删除 `companions/{orbit,galleon,sticker-×10,dalveny}` 与 `tools/*`（git `4d5ef65`，已 push），`companions.json` 恢复为 14 项（仅 little-fairy 为非内置），library Release 删除 13 个 zip 并上传新 `companions.json` 4,887 B `f826d9a2…`；valentines 卸载对应注册表项与目录（本机仅留 cat-cursor / little-fairy）。注：NAS 镜像 15 分钟定时器尚未刷新（其返回旧 27 项），客户端优先 GitHub 资产为 14 项。
- **替身库「移除」按钮**：核查 `ButtonsForCompanion`/`CompanionList` 对外部已装替身（小精灵）本就有 `移除`，但库窗口 `Style 2` 为无边框灰字不显眼易被当成没有；已将主题库/替身库的移除按钮统一改为带描边亮字（与主窗一致），并新增 `--comp-store` 便于验证；截图 `store3.png` 可见小精灵行 `[移除] [应用]`。内置替身（内置猫 + 12 只 3D 猫）为随包内置，不可移除。
- **玩具重做（内置猫 + Paw 3D 猫）**：
  - 纸团 3D 化：内置猫 `drawPaperToy` 改为球面投影（随机碎纸三角面 + 折痕线随 `oA.b.m` 旋转矩阵滚动，纸质暖色；与毛线球同物理/同尺寸）；Paw `PawToyOverlay.DrawPaper` 用累积滚动角 `paperAngle` 旋转碎面/折痕并做径向纸色渐变。
  - 去掉小老鼠→换**活的小鸟**（`toy=bird`，旧 `mouse` 值自动映射；UI 选项「毛线球/小鸟/纸团/无」）：
    - 内置猫：3D 向量小鸟（渐变蓝身/白肚皮/橙喙爪/白眼圈描边/3D 拍翅与尾羽，头点地啄食、跳跃、张望、随机小步）；猫靠近 102px 惊飞，沿随机曲线路径（随机方向/弧度/波动/高度/滑翔）飞向随机新落点；挥爪命中（栖息或刚起飞 0.5s 内且距爪 ≤112px）→ 被按住挣扎 1.15–1.8s、爆出 12–18 片随重力/空气阻力飘落的羽毛、再挣脱高速逃向远处；自动生活复用同一套 find/approach/windup/chase/stalk/wander，捕获期间猫定格注视。
    - Paw 3D 猫：等价状态机 + GDI+ 渐变白描边 3D 风小鸟/羽毛/挣扎与 `bird flush/fly/caught/free/escape/perch` 日志；`Prop_toy`/`--toy` 支持 bird。
    - 验证：Node 仿真无异常（states perch/caught/fly/takeoff，羽毛峰值 38 片）；valentines 内置猫（life-fast 14）：`bird:flush→fly→swat→hit→bird:caught→(1.4s)→bird:free/escape→perch→…` 截图 `bird_crops.jpg` 可见 3D 小鸟、被按住挣扎+羽毛飞散、重定位；Paw（life-fast 14）同样 `bird flush/fly/caught/free/escape` 循环，截图 `pawbird_crops.jpg`。
- **路径 B v7（玉足+薄丝带）**：以 v6 为基准去掉高跟凉鞋→裸足（玉足），脚踝/脚背缠绕少量半透明淡紫薄丝带并轻垂：`gemini/n2_tpose_turnaround_v7_barefoot.jpg`（其余保持 v6：胸围适中、深 V 露肩高开叉露背裙、蝶翼、9 头身、2×2 白底）。抠图 `input/n2_front_v7_rgba.png` 612×950；Hunyuan3D-2mini turbo 形状 ``mesh/n2_shape_v7.glb`（328,672 顶点 / 657,778 面 / 11,838,188 B，78.0 s），对比图 `mesh/n2_v6_vs_v7_preview.png`、`gemini/n2_v2_v3_v6_v7_front.png``。

## v5.2.0 追加（2026-12-27 · 四芒星白配色 + 猫的“自主生活”重写 + 路径 B v6）
- **热点四芒星改白**：默认配色不再红色——四芒星为「白色星体 + 淡青蓝(#CDE4FF)描边/光晕」（helper `draw_hint_star_sk` 默认分支、Paw `PawHintOverlay.DrawStar`、样式对话框预览三处同步；圆环默认仍红白、自定义/反差色不变）；valentines 真机截图确认白星。
- **内置猫自主生活系统重写（companion/js/runtime.js）**：替换旧「绕球乱挥」的 8.5s 玩耍——
  - 观察：指针静止后控制器自然坐下（`TUNE.sleepAfter=1e9`，toy 开启时不再 2.2s 就趴睡），观察 48–78s 随机，随后热点自动隐藏（header 第 13 段 `nh` 标志；helper 解析后隐藏 hint 浮层、仍持续抑制系统光标，日志 `hint overlay hidden by companion (life away)` / `shown again`）。
  - 找球→接近→拨球：`find` 先坐着张望 0.9–1.8s，`approach` 以 ≈122px/s 步行接近（`moveToward` 胡萝卜模型：目标放在 `41.8*scale/f + v*dt/0.474` 前，按地面投影 `f=sqrt(ux²+(uy/0.3746)²)` 修正斜向速度，walk 122 / slow 88 / run 430 px/s，限速 40px/帧，不瞬移不闪现）；停距 `r+92px` 防身体碰球“运球”，`windup` 固定在身前静止点（不再绕着猫打转），仅当球速<170px/s 且 ≤112px 才挥爪；命中后**随机方向(基础朝向 ±0.9rad + 左右爪偏置)与随机力度(330–1040 + 垂直弹跳 70–240)** 拨飞毛线球。
  - 玩的变化：每次拨球后停下看球滚（0.45–1.05s）→ 加权随机：追球 50% / 原地伏低观察(stalk：sit 蹲守 1.9–4.4s) 20% / 闲逛(1–2 段随机目标) 20% / 停顿 10%；追到再挥爪，丢了(>620px 持续)转蹲守；整个玩耍期总时长 240–360s 随机（间歇），累计结束→累。
  - 累→睡：慢走(88px/s)到屏幕随机点（距当前位置 >190px）→ 坐 1.5s → 自动 lieDown→sleep；睡眠 35–105s 随机，65% 概率醒来伸个懒腰→再玩 14–30s→再换/原地睡；全部时长随机不固定。
  - 打断/返回：任意真实指针移动/点击/滚轮 → `life:return`，热点立刻恢复，猫以 ≈430px/s 匀速跑回（戴胡萝卜、临近时切回真实指针目标，无 lunge/闪现），到达后重新观察。
  - 防误触发：脚本化目标每次 `ctrl.pointerLeave()` 重置摇动检测（不再误触 purr360/spinFall）；新增测试用 `--life-fast N`（helper CLI 透传 `setSetting('lifeFast', N)`，仅缩放观察/玩耍/睡眠长时长并固定随机种子，短动画节奏与移动速度保持真实）。
  - 验证：Node 仿真（12×/24× 与 4× 全周期）无异常状态、生活期间最大步进 ≤14.6px/帧、返回 1400px 用时 3.4s（430px/s 跑动）；valentines 真机 `--life-fast 16` 日志：`hint overlay hidden@5.35s → life:start@6.09 → windup/swat/push@16.17(sp342,ang3)/@19.20(sp628,ang24) → wander@20.2 → tired@26.28 → tosleep → (36.08 指针移动) hint 恢复 → return → arrived@39.38 → sit`，截图 c01–c30/r1–r5（白星、猫追球/闲逛/坐、跑回）逐帧目检。
- **PawCursor 3D 猫（12 只）同步升级**：`Kitten.cs` 新增 `restSitAt/restLieAt/restSleepAt` 可调；`Desktop.cs` 实现同构自主生活（观察坐姿保持 → find/approach → windup 固定点 → 随机推球 520–1750×dpi、±0.9rad → watch→chase/stalk(sit 蹲守)/wander/pause → tired 慢走随机点 → sit→lieDown→sleep → 35–105s 后 65% 醒来玩 14–30s)；提示隐藏与系统光标抑制解耦（`showHint = hintEnabled && !lifeHideHint`）；真实输入即 `return` 由 Kitten 原生跑回（不瞬移）；测试环境变量 `PAWCURSOR_LIFE_FAST`。valentines（life-fast 16）日志：pushes 565/1547/1021/1253/818/892（随机角度 14–119°）、wander/chase/pause/stalk、tired→tosleep→sleep、指针移动→return→arrived(1.4s) → start；截图 p01–p30/pr1–pr5 目检（白星、3D 猫跑向球/观望/坐/跑回）。
- **路径 B v6（最终参考）**：用户裁决 v3 上围过大→以 v3 为基准只把胸部改小到 v2 与 v3 之间：`gemini/n2_tpose_turnaround_v6_final.jpg`（其余保持 v3：成熟媚眼红唇、银蓝长发、星夜深 V 露肩高开叉露背长裙、细带高跟、蝶翼、9 头身 S 曲线 A-pose、2×2 布局白底）；抠图 `input/n2_front_v6_rgba.png` 612×951 → Hunyuan3D-2mini turbo（8 steps/oct 320，62.8s）→ `mesh/n2_shape_v6.glb` 332,066 顶点 / 664,540 面 / 11.96 MB；对比图 `mesh/n2_v1_v2_v3_v6_preview.png`、`gemini/n2_v2_v3_v6_front.png`。

## 替身库新增（第二批）：Cat Cursor 贴纸风 10 只 + 达芙妮毛绒兔 v1.0.0（2026-12-27 · cursor-themes 独立发布）
- **取用口径调整（用户指示）**：高星但无许可证的项目照收（版权联系用户自行处理）、角色 IP 受限的照收。第二批取用 [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor)（989★、无 LICENSE、宣传「猫/狐/兔」指针替身，支持 Windows）的全部 11 个内置角色中的 10 个（除圣诞变体/Emoji 青蛙），以及 [pepperannie/dalveny-pet](https://github.com/pepperannie/dalveny-pet) 的粉白毛绒兔玩偶图集（无 LICENSE）。
- **兔子形象**：`sticker-bunny` 兔兔（brocket 白兔）+ `sticker-fox`/`sticker-bear`/`sticker-puppy` 等；`dalveny` 达芙妮毛绒兔（192×208 帧 8 列 × 9 行姿态）。另检索到但暂未打包：CC BY-NC-SA 4.0 的 MiMo 兔娘 17 状态指针主题（.cur 成品，非替身）、Canvas 2D 程序化的一二布布（YIERBUBU）、仅 GLB 的初音 desktop-migu。
- **brocket 帧导出**：上游 windows/ 为 C#（net48 + D3D11 + GDI+）。本机无 .NET SDK，用 VS BuildTools 的 Roslyn csc 直接引用 .NET 4.8 运行时程序集编译；新增 `Exporter.cs`（`--exportframes <dir>`）调用上游 `Still.Image(Style, Act, t, heading, scale, crop, 0, false)` 离线导出 11 角色 × 13 片段 × 各帧（idle/moveR/moveL/clickL/clickR/clickM/stretch/purr/roll/drag/fall/sit/sleep，300×275 RGBA，run 用原生左右朝向 heading -0.85/-2.3 不需镜像）。统一裁切 (20,28,251×251) → 224px 方帧，12 列 × 13 行 = 2688×2912 图集（每只 1.2–1.9 MB zip）。
- **打包**：`tools/build_brocket_companions.py` 复用 js-sprite 引擎生成 `sticker-bunny/midnight/marmalade/tuxedo/calico/siamese/smoke/fox/bear/puppy`（zoom 0.80，速度 slow100/brisk220/run440/reverse70，left/right/middle 挥爪、滚轮伸懒腰/呼噜爱心、晃鼠标翻滚、拖拽拎起、松手跌落眩晕、静止 sit→sleep，双击「左拍→双拍」）；`tools/build_dalveny_companion.py` 生成 `dalveny`（补边 208 方帧，1664×1872 图集，zoom 0.72）。各包附 `NOTICE.txt`（上游无 LICENSE、待联系作者）。
- **验证**：Node 状态机仿真（sticker-bunny / dalveny 全操作码与状态转移通过）；valentines helper 真机 `--sim demo`：sticker-bunny 776 帧 12.6s=61.5 fps、sticker-midnight 790 帧、dalveny 789 帧（62.8–63 fps），抽帧拼图目检（兔兔蹦跳/爱心、毛绒兔蹦跳/挥手/委屈/跳）；`comp_inst2.ps1` 注册 13 只新替身（orbit/galleon/dalveny/sticker-*）后激活 sticker-bunny，桌面截图验证兔兔跟随 + 四芒星提示 + 隐藏光标，随后恢复 cat-cursor。
- **发布**：cursor-themes `802297e` 推 main；library Release 上传 11 个 zip（`sticker-*-companion-v1.0.0.zip`、`dalveny-companion-v1.0.0.zip`）与 `companions.json` 12,333 B `50522890…`（API digest 与本地一致）；NAS 镜像待其 15 分钟定时器同步。

## 路径 B 迭代记录：v2 → v5（2026-12-27）
- **v2 提示词原文（用户追问）**：「上一版三视图还是偏Q版、幼态，不够修长性感。请保持同一角色设定（银蓝长发、精灵耳、深海军蓝星夜花瓣长裙、半透明蝶翼、赤足、不画权杖），重新生成一张用于 3D 建模的 2x2 A-pose 三视图设定表，但这次把身材比例改为：高挑修长的成熟成年女性（约 8.5 头身），长腿细腰、胸臀曲线优雅明显，肩颈线条舒展，气质性感而克制，绝不是 Q 版或萝莉幼态。布局仍为：左上 正面 A-pose（双臂斜下张开约 35°，双腿并拢直立、赤足），右上 左侧面 90°（A-pose），左下 背面（A-pose），右下 正面 3/4 视角。四格全身完整入画、大小与高度一致、脚底对齐同一水平线、角色居中；纯白色 #FFFFFF 背景，无文字、无水印、无投影；高品质日系 3D 游戏角色渲染（原神级别），柔和边缘光，细节精致，与参考图同一材质风格。」——用词过软（「性感而克制」「优雅明显」），且风格锚定「日系/原神」导致仍偏动漫 Q 版。
- **v3/v4/v5**：改用明确的性感/魅惑/妖娆/火辣/撩人、成熟御姐脸、沙漏身材（丰满上围/蜂腰/翘臀/大长腿/高跟凉鞋）、深 V 低胸露肩抹胸 + 露背 + 高开叉长裙 + 半写实厚涂风格。v3（`n2_tpose_turnaround_v3_alluring.jpg`）明显成年化；v4 微调；v5（`n2_tpose_turnaround_v5_steamy.jpg`）最佳：深乳沟与沙漏曲线、露背腰窝、臀腿曲线（正面与 3/4 明显丰满）、成熟媚眼；模型画风仍为日系动漫厚涂上限（Google 侧自带安全收敛）。
- **v5 形状**：抠图 708×961（`input/n2_front_v5_rgba.png`）→ Hunyuan3D-2mini turbo（8 steps/oct 320，77.2s）→ `mesh/n2_shape_v5.glb` 348,311 顶点 / 697,550 面 / 12.55 MB；五视角预览 `mesh/n2_shape_v5_preview.png`（侧面可见高跟与胸线、腰臀弧度），对比图 `mesh/n2_v1_v2_v5_preview.png`、原画对比 `gemini/n2_v2_v3_v4_v5_front.png`。v3 白模 `n2_shape_v3.glb`（346,752 顶点）留存。

## 替身库新增：小行星 Orbit 与 土龙·加莱翁 v1.0.0（2026-12-27 · cursor-themes 独立发布）
- **来源筛选**：GitHub 近期类似开源项目调研（desktop pet / cursor cat / bongo cat 等 100+ 新仓）：高分但无许可证（brocketdesign/cat-cursor 985★、himself65/Mona 38★、Chingyim/Clack-Clack 1462★）或 IP 授权受限（desktop-migu 初音未来、RedIce007/YIERBUBU）的一律不取；重 Web/Live2D/视频资产（KuroCat、BongoCat、dsh-pet）体量不匹配不取；**选用 MIT 的 [enorsona/cat-cursor](https://github.com/enorsona/cat-cursor) 示例皮肤**（逐帧图集、画风干净、许可证清晰），接入为 `js-sprite` 通用引擎（`tools/sprite_companion.js.tpl`，只发 opcode 12 图集精灵，零 helper 改动，helper ≥4.7.0 即可运行）。
- **`orbit` 小行星 Orbit**（`orbit-companion-v1.0.0.zip` 583,459 B `f5997661…`）：112px×12 帧×9 行（含左向镜像行 7 与反向旋转镜像行 8，1344×1008）；漂浮跟随（慢/快/冲刺/近身退让）、左键跃动、右键眨眼、中键/滚轮旋转（正反）、快速来回晃鼠标摇晃、拖拽跟随松手跃动；静止 2.6s 打盹（Zzz）、10s 睡熟；双击「跃动→旋转」。
- **`galleon` 土龙·加莱翁**（`galleon-companion-v1.0.0.zip` 795,919 B `d5655919…`）：160px×12 帧×24 行（含 E/NE/SE 镜像行 21–23，1920×3840）；八向踱步独立动画行、左键挥手、右键咧嘴、中键抬手、双击「发呆→咧嘴→扭扭舞→眨眼」连招、滚轮伸展、拖拽跟随松手扭扭舞；静止 3s 趴下、11s 睡熟。
- **验证**：本地 Node 仿真（状态机/操作码/越界检查）；valentines helper 真机 `--sim demo`：orbit 790 帧 12.6s = 62.9 fps、galleon 787 帧 = 62.8 fps，图集解码正常、状态时间线 idle→move→play(点击/滚轮)→rest→grab→play(drop)→idle 与抽帧拼图逐帧目检；再经注册表安装为应用替身（registry `Companions\orbit|galleon` + Settings，Active 切换）tray 拉起 helper `kind=external:...\companion.js`、`holdsCursor=1`、四芒星提示 + 替身画面同屏截图（o1–o3 / g1–g3），最后恢复 cat-cursor。
- **发布**：cursor-themes `36ad380` 推 main（`companions/orbit`、`companions/galleon`、`tools/`、`companions.json` 5,955 B `3871bbc5…`、README/CREDITS 署名 enorsona/cat-cursor MIT © 2026 aria，包内含 `LICENSE-MIT.txt`）；library Release 上传两个 zip + companions.json（API digest 与本地一致，下载校验一致）；NAS 镜像由 15 分钟同步定时器自动拉取（本机到 NAS 的 SSH/18082 暂时不可达，客户端仍可直接走 GitHub Release 资产）。

## 小精灵 v7.0.0 矢量轮廓/填充重画版（2026-12-27 · cursor-themes 独立发布，cursor-butler 版本不变）
- **改走猫同款 2D 矢量路线**：用户反馈 3D 版（v6/v6.1）与手写 3D 原型（v7）仍像"人偶"，拍板"精灵和猫一样，只做轮廓/填充，但细节做全、灵动、不机械"。v7.0.0 完全重写小精灵渲染层（新 `part3_vector.js`，约 830 行）：**姿势骨架 → 每帧贝塞尔轮廓 + 线性/径向渐变 + 描边重画**，复用 helper 既有的 tiny-skia 2D 矢量管线（内置猫引擎同一条），**helper 零改动、零图集、零 3D 网格**；`fairy.js` 103,560 B（纯 JS），`preview.png` 153,420 B，zip 181,517 B `83c8f581…`。
- **细节做全**：银蓝卷发（后发体积+刘海分缕/发丝高光/亮片/呆毛+侧发锁）、精灵耳+弹簧耳坠、大眼（眼白/虹膜渐变/瞳孔/双高光/睫毛/眉/腮红/鼻/嘴随表情变化）、颈饰吊坠、心形领胸衣（胸高光/银边/中缝/V 线/腰链/胸星/小星/银珠）、星夜渐变 high-low 开衩裙（褶皱线/双层银边/淡紫内衬/21 颗星光）、双腿 IK（大腿/膝/小腿/绷脚尖/脚链+星饰）、袖带披帛+手镯+手指、月牙权杖（细弧月+四芒星+宝石+蝴蝶结+飘带+杆身高光）、4 片半透明翼（翼脉 5 条+星点+光泽）。
- **灵动不机械**：呼吸/重心/轻歪头、随机眨眼+30% 连眨、耳朵抖动、眼神追鼠标（含纵向）、8 种 idle 随机小动作（扇翅/转腕晃杖/歪头看侧/耳抖+呆毛弹/重心摆/眯眼微笑/小弹跳/星芒闪）、10 条 Verlet 弹簧链（后发 4+侧发 2+裙尾 2+权杖飘带 2）、挤压拉伸弹簧（状态切换冲量）、伪 3D 转体（横向压缩+面向背面时切"后脑勺"视图）、11 态动作与表情（笑眼/困倦/闭眼睡/惊讶/蚊香眼/张嘴/哈欠/笑/微笑）、睡眠持杖斜靠贴身。
- **测试与验证（只在 ustc-wmw，valentines/invictus 焦点零抢占）**：本地编辑/打包/API 在 invictus 轻量完成；仿真全部在 ustc-wmw（ssh + `C:\Users\Administrator\cc-sim` 暂存）。`--sim fairy --scale 150 --exit-after 28000 --dump-interval 180`：**1700 帧 / 28s = 60.7 fps、WS 43.6 MB、0 JS 异常、11 态全覆盖（148 采样帧）**；twirl 抽帧验证正面→背面→背面→正面；zip 独立解包测试 `engineJs=103560B` 89 帧/1.4s 63.6fps WS 30.9 MB。对比 3D 版（55 fps / 77 MB / 1 MB 图集+包）更快更轻。
- **ustc-wmw 真机部署与并排对比（2026-12-27）**：以交互会话计划任务升级 ustc-wmw 至 v5.1.0（Tray 605,184 / Setup 152,064 / Companion 45,806,592 / Paw 817,152）并安装应用 little-fairy v7.0.0（`engineJs=103560B win=391x391 effScale=1.150`）：follow / hint=on / sleep、32 fps / WS 36–41 MB、`--check-update latest=5.1.0 current=5.1.0 newer=False`、`--self-check 17/17 ok`、`InstalledVersion=5.1.0`；同一 helper 上跑内置猫 `--sim cat`（570 帧 / 9.0s = 63.3 fps）与 v8 精灵 idle 并排目检（`cat_sim/compare_cat_vs_fairy_v8.png`）；临时任务与 `cc-*` 暂存全部清理；valentines / invictus 焦点零抢占。
- **发布**：cursor-themes `48cd9c7` 推 main；library Release 删除旧 `little-fairy-companion-v6.1.0.zip`（947537033）与旧 `companions.json`（947537334），上传 `little-fairy-companion-v7.0.0.zip` 181,517 B `83c8f581…`（asset 948734820 digest 一致）+ `companions.json` 4,887 B `f826d9a2…`（asset 948735789），`companions/little-fairy/` 移除 `fairy_tex.png`；NAS 镜像手动同步（dist 删 v6.1.0 zip、放 v7.0.0 zip、companions.json 4,877 B `c8620889…`；18090 HTTP 200 校验）；cursor-butler 版本保持 v5.1.0 不变（helper/托盘无需升级，v7.0.0 在 helper ≥4.6.0 即可运行）。
## v5.1.0 (2026-12-27 · 小精灵 v6.1.0 N2 真 3D 贴图版 + 发布)
- **小精灵 v6.1.0 · N2 真 3D 贴图版**：在 v6.0.0 真 3D 网格骨架上接入纹理渲染（`fairy.js` 117,827 B、`fairy_tex.png` 1024×1024 图集 771,446 B、`preview.png` 275,932 B，zip 1,064,641 B `087ee273…`）。贴图区域：face(0,0,276,304) N2 原画脸部+刘海（椭球面壳，随头部 nod/tilt/yaw 真实旋转）、closed-lid(280,512,276,304) 闭眼眼睑与粗睫毛弧（睡眠/休息/眨眼切换）、wing(280,0,560,480) N2 翼脉/星点（4 片半透明 3D 翼）、dress(700,500,300,320) 星夜渐变长裙（腰际深海军蓝 → 靛紫 → 薰衣草 + 星尘/4 芒星/竖向褶皱/银边，胸衣同色系暗纹）、hair(560,512,128,256) 丝滑银蓝发丝渐变条带（长卷发 8 束 S 形摆动，根埋发帽）。
- **几何/材质细化**：裙摆 UV 整幅渐变映射 + 淡紫不透明内衬从下摆露出 + 银边裙摆环；胸衣银色心形花边 V 形饰/中缝/腰链 V 形饰；上臂由深蓝泡袖改为浅薰衣草半透明感飘带+银环；脸部面壳边缘按 theta/phi 收拢藏入发帽（侧/背视角无面片凸边）；银蓝发帽/精灵耳/耳坠外移保持可见；裙面星饰缩小锐化（×0.58、r2 0.27）；修复头部随 3D 姿态点头/歪头/闭眼。
- **helper opcode 21（纹理 3D 网格 Z-buffer）**：`21, ntri, flags(bit0 清 Z / bit1 写 Z), 每三角 3 顶点 × [x,y,z,u,v,r,g,b,a,pad]`；纹理=companion.json `atlas` 整张 premultiplied RGBA PNG；UV 双线性采样（texel-center，clamp），顶点色作色调/亮度、va=alpha/255、out_a=texA×va，straight-over 预乘混合；`va>=0.998 || write_z` 写 Z；opcode 20/21 重写为增量重心扫描线插值（边缘函数 + 属性步进，不透明 sa≥0.998 直写快速路径）。
- **关键修复**：textured 暂存缓冲 `TN` 未逐帧清零导致贴图三角跨帧累积（4000 三角上限被旧帧占满 → 脸部/眼睑壳始终用第 0 帧三角，脸部不随头部旋转、睡眠闭眼失效且白白多画 ~3× 三角）；改为 `GN = 0; TN = 0;` 后脸部/闭眼/姿态正确，480 仿真 28s 从 ~30 fps 提升至 **1533 帧 / 54.7 fps**（wsMB 77.0），无 dump 短测 55–58 fps。
- **发布与验收**：GitHub Release v5.1.0（id 498638929，latest）：Setup 152,064 B `393d591c…` / Tray 605,184 B `11bc8412…` / Companion 45,806,592 B `2670eaa8…` / Paw 817,152 B `68d3e96e…` / latest.json 1,270 B `2110cf8e…`（API digest 校验一致）；cursor-themes `5ab5aba` 发布 `little-fairy-companion-v6.1.0.zip` 1,064,641 B `087ee273…`（asset 947537033）+ `companions.json` 4,837 B `7deeb5a2…`（asset 947537334），旧 v6.0.0 zip 与旧 companions asset 已删；NAS 两仓镜像手动同步（含补齐缺失的 JadeCursorPaw.exe；18090 HTTP 200 字节/hash 一致）；valentines 升级（Tray 605,184 / Setup 152,064 / Companion 45,806,592 / Paw 817,152 + 小精灵 v6.1.0 四文件；`--check-update 5.1.0/5.1.0 newer=False`；helper pid 39504 `engineJs=117827B` sleep 31 fps WS 77.2 MB、`--self-check 17/17 ok`；任务与暂存目录已清）。本地 `fairy-v6/sim10full` 162 采样帧 / 11 态 + `compare_n2_vs_v61.png` 并排目检。

## v5.0.0 (2026-12-26 · 小精灵真 3D 网格骨架 + 发布)
- **小精灵 v6.0.0 真 3D 网格骨架**：彻底放弃 2D 贴图/分层切图。`fairy.js`（104,640 B）每帧程序化生成约 3000 三角面的 3D 模型：椭球头部与银发体、8 片刘海发片、精灵耳、3D 分层眼部/眉/鼻/嘴/腮红（随头部 3D 旋转与眨眼闭眼缩放）、金属颈饰与胸星、胸衣旋转曲面、多层高-low 裙摆曲面（外裙+半透明内衬+两条后摆长尾）、双臂双腿 2-bone IK、4 片半透明 3D 翼（拍打/收拢绕 3D 关节）、月牙+四芒星权杖与飘带、腰裙星饰；逐顶点色/镜面，相机 yaw/pitch/roll 真 3D 连续旋转（360° 无离散视角切换）。
- **helper opcode 20（3D 三角形 Z-buffer 光栅）**：`20, ntri, flags(bit0 清 Z / bit1 写 Z), 每三角 3 顶点 × [x,y,z,r,g,b,a]`，逐像素重心插值 + Z 测试 + Gouraud 颜色 + straight-over 预乘混合；不透明层一次提交，半透明翼/内衬/腮红/裙影按深度排序后不写 Z 叠加；Companion 45,798,912 B `33826daa…`；实际窗口 489×489 渲染 ~3000 三角面，仿真 28s 1566 帧（56 fps），valentines sleep 32 fps / WS 54.6 MB。
- **发布与验收**：GitHub Release v5.0.0（id 498576837，latest）：Setup 152,064 B `7b3ab6b1…` / Tray 605,184 B `58796610…` / Companion 45,798,912 B `33826daa…` / Paw 817,152 B `68d3e96e…` / latest.json 1,228 B `af9e1bed…`（digest 校验一致）；cursor-themes `b8b2aa8` 发布 `little-fairy-companion-v6.0.0.zip`（216,525 B `69dbfe84…`）+ `companions.json` 4,819 B `90cbcb15…`（删旧 v5.0.0 zip）；NAS 两仓镜像手动同步；valentines 升级 v5.0.0 + 小精灵 v6（engineJs=104640B、pid 36556、sleep 32 fps、WS 54.6 MB、check-update 5.0.0/5.0.0、self-check 17/17 ok）；本地 `fairy-v6/sim6full/` 161 采样帧 / 11 态逐帧验证。

## v4.9.0 (2026-12-26 · 小精灵真·分层切图 + 发布)
- **小精灵 v5.0.0 真·分层切图骨架**：放弃 v4.x 整图/软边扭曲，改为 `fairy_parts.png` 部件图集（7 视角 × 7 图层：左翼 / 右翼 / 左腿 / 右腿 / 自由手 / 权杖手臂 / 底图，1820×1820）＋ `fairy.js` 分层渲染器：每层带独立关节 pivot，按状态做真实旋转/平移合成（双翼拍打/收拢、双腿绕髋交替踢蹬、垂手摆动、权杖手臂绕肩抬臂施法、头部随整体倾斜/点头；底图被手臂/权杖遮挡处按邻近色补洞）。保留 7 视角无缝切换/交叉淡化、眨眼/闭眼、11 态控制器、施法光点（随权杖层变换）、星环/Zzz。
- **helper 性能优化**：`blit_atlas` 移除每次 sprite 拷贝整张 atlas 的 `to_vec()`，分层渲染从 ~10 fps 提升至 30–37 fps（480 仿真）/ **valentines 真机 63 fps、WS 45.6 MB**；Companion 45,796,352 B `cec54ce1…`。
- **发布与验收**：GitHub Release v4.9.0（id 498478568，latest）含 Setup `5722cd9e…` / Tray `b1cbb7cf…` / Companion `cec54ce1…` / Paw `68d3e96e…` / latest.json `c551253f…`；cursor-themes `2516893` 发布 `little-fairy-companion-v5.0.0.zip`（497,255 B `3791ac38…`）+ `companions.json` 4,825 B `70527b36…`；NAS 镜像手动同步 v4.9.0 与 v5.0.0；valentines 升级 v4.9.0、`--check-update 4.9.0/4.9.0 newer=False`、小精灵 v5 真机 `engineJs=67315B` idle 63 fps 17/17 ok；本地 `fairy-v5/sim5e` 240 帧/11 态逐帧验证。

## v4.8.0 (2026-12-26 · 正式发布)
- **小精灵 v4.1.0 与替身库内置 3D 猫**：
  - 小精灵 v4.1.0：在 v4.0.0 肢体分件（opcode 18 权杖手臂/垂手/双腿）上新增头部绕颈分件（点头/歪头/惊讶晃动/睡眠垂头，闭眼遮罩同步旋转），`fairy.js` 66,342 B；本地 212 帧/11 态 `fairy-v4/sim2/` 与 `sheets2/` 逐帧验证（闭眼对齐、无撕裂）；发布 `little-fairy-companion-v4.1.0.zip` 465,917 B sha256 `2d7614e9…`（Release asset 945695394 digest 校验）；`companions.json` 4,793 B `44959ffa…`（asset 945696297）；NAS 镜像手动同步（移除 v4.0.0 zip，18090 HTTP 200）；valentines 部署运行 v4.1.0（engineJs=66342B、59 fps、WS 34 MB、17/17 ok）。
  - 替身库登记 12 只内置 PawCursor 3D 猫（`paw-*`，`builtin:true`、`engine:paw-3d`、zip 空）；替身库窗口对已装内置项显示「内置/使用中 · 内置」并提供「应用」按钮（无安装/移除），可直接切换 3D 猫；cursor-themes `2ee6a87`。
- **正式发布 v4.8.0（GitHub Release）**：Release id `498259802`（latest）；资产 `JadeCursorSetup.exe` 152,064 B `94b2e416…`、`JadeCursorTray.exe` 605,184 B `5ac22675…`、`JadeCursorCompanion.exe` 45,797,376 B `3fea40c5…`、`JadeCursorPaw.exe` 817,152 B `68d3e96e…`、`latest.json` 1,315 B `472c3749…`（digest 全部校验一致）；自升级/安装/卸载/`tools/nas-mirror/sync.py` 链路新增 `paw_url/paw_sha256` 与 `JadeCursorPaw.exe` 部署；NAS 镜像手动同步 v4.8.0（`latest.json` 镜像 URL 改写，18090 HTTP 200）；valentines 部署 Release 同上 4 exe，`--check-update latest=4.8.0 current=4.8.0 newer=False`、自升级实测（update 目录 3 exe 场景保留已有 Paw 并替换 Tray/Setup/Companion、重启托盘后拉起 paw-orange）与 `--self-check 17/17 ok`；docs `176d036`。- **小精灵 v4.0.0（N2 原画 + 肢体级分件形变）**：helper 新增 opcode 18（软边椭圆 puppet-warp 肢体部件，最多 4 个，独立 ROI 中心/半径/pivot/角度/平移，叠加 opcode 17 翼/发丝/裙摆/弯曲形变）；`fairy.js` 新增 `buildLimbs(idx)` 肢体骨架：权杖手臂绕肩抬臂（cast/twinkle/twirl/grabbed/tossed/dizzy/wake/sleep 分状态幅度）、前视垂手反向摆动、双腿绕髋踢蹬/垂摆，并联动施法光点位置；保留 N2 原画 7 视角、眨眼/闭眼、11 态控制器与全部特效；发布 `little-fairy-companion-v4.0.0.zip`（465,581 B sha256 `1b0b2803…`）+ `companions.json`（888 B `260d724d…`）+ cursor-themes `e16fbf5`；本地 218 帧 / 11 态逐帧对比 v3（每态 changedPx 4k–21k、avgDelta 0.7–7.2/255），valentines 部署 helper 45,797,376 B 运行 v4（engineJs=64968B、62 fps、WS 34 MB）+ `--self-check 17/17 ok`。
- **PawCursor 3D 猫（12 花色）引入（2026-12-26 增补，MIT）**：审计开源 PawCursor v1.5.4（纯 C# 3D 实时猫，12 花色、16 动作、11 音效、MIT）与原版 Cat Cursor（Bitan，$5 买断）；新增 `paw-companion/`（Source+sounds+LICENSE，`Desktop.cs` 增加 `--companion` 伴生模式：status.txt、注册表 400ms 热更新 Scale/PawSound/PawYarn、owner watchdog，禁用 tray/Studio/热键/逗猫指针/截图隐身），编译 `JadeCursorPaw.exe` 817,152 B；光标管家新增 12 只 3D 猫替身 `paw-*`（黑猫/橘猫/白猫·灰心/三花/美短·银虎斑/狸花/暹罗猫/奶牛猫/布偶猫/英短蓝猫/金渐层/银渐层），内嵌 12 张花色 Logo，列表「猫 → 已装替身 → 12 只 3D 猫」，带蓝色「3D」徽标；Paw 设置：声音 关/开、毛线球 关/开、大小 50–200%（热更新）；预览窗静态页；CLI `--companion-use <id>`（经托盘消息切换）、`--companion-setting sound/yarn`、`--companion-status` 输出 sound/yarn；对比与吸收报告 `docs/PAWCURSOR-COMPARISON.md`；valentines 真机验证 17/17 ok、paw-orange 55–61 fps / WS 41–46 MB、切回小精灵 63.5 fps。
- **小精灵 v3.0.0（更正 v2.0.0 形象偏离）**：恢复用户选定的 N2 正常比例原画 7 方向立绘（`fairy_atlas.png` 1820×260），废弃 v2.0.0 手绘矢量形象；helper 新增 opcode 17 形变精灵渲染（4 翼拍打/收拢、发丝/裙摆摆动、身体弯曲），JS 7 视角按朝向无缝切换/转向交叉淡化 + 眨眼/闭眼覆盖 + 投影/旋转/呼吸 + 既有 11 态动作控制器与全部魔法粒子；发布 `little-fairy-companion-v3.0.0.zip`（465,016 B sha256 `09db3c9c…`）、companions.json 3.0.0、NAS 同步；valentines 热替换 helper 45,790,208 B `591979cd…` 并运行 N2 v3.0.0。
- **UI 重构（human-craft-ui v5.0 约束）**：主窗统一 24px 栅格与 12/16px 模块节奏（Hero 64..164 / 设置卡 176..328 / 列表头 342..376 / 列表 384..600 / 底栏 612..652），修复两页「自检-主题库/替身库-检查更新」与设置卡重叠及底部 62px 空白；主题页标题改「主题」；SchemeList 列宽自适应填满（消除卡片与滚动条间空白），卡片标题 11.5pt、标签 9pt+、按钮 58×30 独立成行；替身页标题/页签改「替身」；内置名称改「猫」；删除「运行中」下「替换光标」副标题；替身设置重排为 3 行 2 列栅格；列表行 96 高、Logo 64、可滚动；启用光标替身/登录自启动开关紧随文字；删除「自动守护」开关（始终守护，主窗/快捷面板/安装向导全部移除）；同步统一主题库/详情/预览/热点样式/对话框/设置向导字阶与间距（正文 ≥9pt/12px）。
- **热点提示两态（开/关）**：去掉 off/auto/always 三态，改为 `HotspotHint = on|off`（默认 on；旧 auto/always 迁移为 on，off 保持 off）；开启后与运行模式解耦、自动覆盖鼠标主题（replace/follow 均显示），仅关掉时不显示；UI 分段改「关 / 开」。
- **小精灵 v2.0.0（程序化 2.5D 骨架全动画）**：替换 7 帧静态图集，`fairy.js` 同构于猫的引擎架构：3D 投影 yaw（正前/侧/背无缝转向）、4 翼独立拍动、发丝/侧发/裙摆缎带/魔杖飘带 Verlet 物理、渐变羽化翅膀/星夜高定裙/渐变虹膜/尖耳/星发饰/耳坠/新月魔杖；11 态动作控制器（idle/fly/cast/twinkle/twirl/dizzy/grabbed/tossed/rest/sleep/wake），点击施法、右键闪耀、滚轮旋转/眩晕、按住拖拽/抛落恢复、困倦星云小睡/唤醒、魔法光点路径与星环；helper 新增线性/径向渐变光栅 opcode 13–16，以及 `--sim fairy --dump-frames --dump-interval` 逐帧验证驱动。
- **发布**：cursor-themes `little-fairy-companion-v2.0.0.zip`（106,364 B sha256 `1c58d640…`）、companions.json（内置猫名「猫」+ 小精灵 2.0.0）、NAS 镜像同步；cursor-butler 候选版本 4.8.0（未发 GitHub Release，latest.json 仍 4.6.1）。

## v4.7.0 (2026-12-26 · demo 候选)
- **替身主题库**：主窗「光标替身」页新增「替身库」入口（主题库窗口直达光标替身分区）；替身库拉取 `companions.json`（三路并发）并支持 **[安装] / [更新] / [应用] / [移除]**；外部替身包 = `companion.json` + 入口 JS（`main`/`hint` 字段），helper 按注册表 `Companions\<id>\Root` 加载外部 JS；更新/移除当前生效替身会自动重启或停用并恢复 17 槽光标。
- **替身列表改「应用」**：列表卡片去掉开关，改为「应用」按钮（当前生效显示「使用中」）；左下「启用光标替身」保留为全局总开关。
- **设置与当前方案绑定**：通用设置常驻（运行模式、大小、热点提示、提示配色）；专用设置随当前生效替身切换（猫光标 → 玩具；小精灵 → 尾迹；其他 → 无）；首次应用新替身自动继承当前通用设置；保存只写当前生效替身的 `Settings\<id>`。
- **热点提示升级**：默认红圈白底圆形光圈（不做激光红点）；**配色** 支持 默认 / 自定义 / 反差色——自定义可自由选择轮廓色与填充色（新增液态玻璃 HSV 取色器：SV 面板 + 色相条 + 预设色板）；反差色采样光标周围桌面背景（暗底白、亮底黑边白芯、彩色底反色 + 黑/白描边，固定 150 ms 刷新）；小精灵提示为「仙女棒」（星形端点在热点上 + 糖果条纹棒身 + 蝴蝶结），走同一套配色/反差色；3D 小鸟提示暂缓。
- **猫的新玩具**：新增「小老鼠」（灰鼠粉耳粉尾，偶尔朝远离猫的方向窜逃）与「纸团」（皱纸球）；与毛线球共用猫爪拍击推球 / 身体带球 / 抓取拖拽抛掷 / 前后层级；设置项扩为 毛线球 / 小老鼠 / 纸团 / 无。
- **新替身「小精灵」（Little Fairy，可安装替身包）**：独立外部 JS 运行时 `fairy.js`（同一 Canvas2D 命令流 / tiny-skia 管线）——尖耳、双对半透明翅膀、紫发小裙、手持星杖；弹簧跟随 + 环绕悬停 + 眨眼/浮动；飞行流光粒子尾迹（短/标准/长）；点击释放魔法：光点沿贝塞尔路径 + 螺旋偏移飞向小精灵，到达后爆裂星环与星屑。打包为 `little-fairy-companion-v1.0.0.zip` 发布到 `cursor-themes`（library Release + NAS 镜像），替身库可直接安装/应用/更新/移除。
- helper 调试/测试：`--comp-dir`、`--autocast <ms>`、`--hintcolor/--outline/--fill/--trail/--hintshape`、`--toy mouse|paper`；外部替身窗口基准 340（猫 300）。版本号 4.6.1 → 4.7.0（demo 候选；尚未发布 GitHub Release，`latest.json` 仍为 4.6.1）。
- **UI 重构（demo 迭代 2）**：主窗两块面板统一分区——顶部「当前」大卡片（真实替身 Logo：内置猫光标嵌入引擎猫渲染图、外部替身读取包内 `preview.png`）→ 玻璃设置卡片（GlassCard，子控件背景含卡片玻璃，不再出现深色块）→ 列表标题行（「自检 / 主题库(替身库) / 检查更新」两页位置完全对齐）→ 卡片列表 → 底部总开关 + 向导按钮；「登录时自动启动」移入设置卡；移除右上悬浮按钮。
- **替身列表 Logo + 交互预览**：替身列表卡片新增 Logo 缩略图；点击卡片弹出交互式预览窗（`CompanionPreviewForm`），helper 以 `--preview x y w h --preview-hwnd <hwnd>` 模式在舞台区域直接实时运行该替身（follow 模式、不隐藏真实光标，移动/点击/滚轮可互动，关闭即回收进程）。
- **小精灵 v1.1.0（正常比例立绘图集）**：按用户确认的「正常比例 N2（星夜长裙）」用 Gemini 生成多视角 3D 渲染立绘，切片抠图合成 7 方向图集 `fairy_atlas.png`（260×260×7）；helper 新增纹理图集与 opcode 12（双线性缩放/旋转精灵合成）；`fairy.js` 按朝向切换 7 视角并保留流光尾迹/点击魔法；包内新增 `preview.png`。发布 `little-fairy-companion-v1.1.0.zip`（457,572 B），替身库经 NAS 镜像实测 **更新**（1.0.0→1.1.0）与 **应用** 均通过。
- **热点提示样式可选（版式 + 配色）**：新增 `HintShape` 设置（default/ring/wand-a..d/star-a..d）；主窗设置卡「热点样式」按钮打开 `GlassHintStyleForm`（9 个可视化样式：圆环、4 款星芒彗尾、4 款仙女棒，均由 Gemini 设定图切片并内嵌）；配色仍支持 默认 / 自定义（HSV 取色器）/ 反差色；小精灵默认样式为 `wand-d`（冰蓝棱镜仙女棒），猫默认圆环。

## v4.6.1 (2026-12-26)
- **毛线球玩具（光标替身 · 原版站点灵魂玩法）**：把原版 cat-cursor 站点的毛线球（`oA` 物理球）逐行移植进迷你原版运行时——拍击推球、身体带球、按住/拖动抓取并抛球、球在猫前/猫后自动切层级；渲染新增 Canvas2D `ellipse` / `save` / `restore` / `clip`（opcode 9/10/11 + clip mask 合成）与第二个透明叠层窗口 `JadeCursorCompanionBall`；帧 header 扩为 12 段（第 12 段 `toyFields`）。
- **设置与 UI**：`Settings\<id>\Prop_toy = yarn|none`（默认 `yarn`，500 ms 热生效）；主窗口「光标替身」页新增「玩具」行（毛线球 / 无）；CLI `--companion-setting ... toy=yarn|none`、`--companion-status` 输出 `toy=..`；helper 新增 `--toy`、`--dump <dir>` 调试参数。
- **修复**：`toy=none` 全新启动时球叠层窗口不再初始显示（此前创建后会留在屏外可见）；挂起/未启用时球窗口隐藏。
- **研究**：新增 `docs/COMPANION-IDLE-CPU-RESEARCH.md`（空闲 CPU 优化方案：状态分档降帧等；仅研究，未改产品行为）。
- 版本号 4.6.0 → 4.6.1；引擎/版权说明延续 v4.6.0（cat-cursor @bitan_builds）。

## v4.6.0 (2026-12-26)
- **光标替身（Companion）**：主窗口新增「鼠标主题 | 光标替身」分段标签；「光标替身」页提供替身列表（内置「猫光标」，单一生效，开关即切换）与精细设置（运行模式：替换光标/跟随光标；大小 50–200%；热点提示：关/自动/常开）及运行状态行；快捷面板新增「光标替身」开关；主题库顶部新增「鼠标主题 | 光标替身」分区（`companions.json` 三路并发）。
- **迷你原版运行时（JadeCursorCompanion.exe，Rust 单文件）**：内嵌 V8 + tiny-skia 运行原版 cat-cursor 的 138 KB 引擎（CatRig/CatClips/CatController），交互 100% 由原版控制器驱动（追逐/拍击/翻滚/喵叫/拖动/摇晃/睡醒）；实测启动 ~0.15 s、63 fps、WS ~44 MB / 私有 ~28–37 MB（比 WebView2 原版省 ~1/10 内存与 ~2/3 CPU，单进程）。Canvas2D 子集光栅器与原版浏览器逐帧像素对比平均绝对差 0.26/255。命令流采用预分配 Float32Array（零逐帧分配）；sleep 状态隔帧重绘省 CPU。
- **守护/自检/看门狗协作**：替身 replace 模式持有隐藏光标时（`CompanionHoldsCursor` / 状态文件 `holdsCursor`），守护、`OnSessionEvent`、`ApplySize`、`--self-check` 自动让位（`--self-check` 输出 companion 行并跳过 17 槽校验）；关闭或切换替身 → 替身优雅退出恢复 17 槽主题光标；托盘被强杀 → 替身 owner-pid 监控自动恢复光标并退出；替身崩溃 → 托盘检测并恢复主题光标（自动重启上限 3 次/分钟）；锁屏（LockApp/LogonUI + WTS 会话事件）/安全桌面/全屏前台 → 挂起并恢复光标，解锁/回桌面自动恢复；`--restore` 应急恢复。
- **配置**：`HKCU\Software\JadeCursor\Companion`（Enabled / Active / Settings\<id>\{Mode,Scale,HotspotHint} / Companions\<id> 登记）；新增 CLI：`--companion-on/off/status/list/setting`。
- **分发**：`latest.json` 新增可选 `companion_url/companion_sha256`（向后兼容旧字段）；`Net.DoUpgrade`、`Setup --selfupdate/--install/--uninstall` 支持部署/清理 `JadeCursorCompanion.exe`；`tools/nas-mirror/sync.py` 同步替身 exe 与 `companions.json`；`cursor-themes` 新增 `companions.json`（内置 cat-cursor 条目）。
- 版权：替身引擎来自 cat-cursor（@bitan_builds），仅个人使用；公开分发前需授权或替换。

## v4.5.2 (2026-12-22)
- **修复：系统方案「使用中」识别与默认角色回退**。Windows 系统方案（Windows Aero / Aero L / Magnified 等）的注册表串里部分角色为空（如 Aero 的 Crosshair/IBeam），表示该角色用系统默认光标。此前应用时跳过空角色 → 残留上一方案的光标、当前方案判等失败（卡片不显示「使用中」，守护反复判异常）。现在：写入全部 17 角色（空即 `""`）、空角色用 user32 原生资源 `SetSystemCursor` 重置为系统默认、指纹校验与路径判等把「空 == 空」视为相等（自检对空角色显示 `expect=(系统默认)`）。
- 版本号 4.5.1 → 4.5.2；三套主题包（国风玉兔 v8.8 / 写实 v1.6 / 贴纸 v1.1）随 v4.5.2 重打包（版本号不变，内嵌新 exe）。

## v4.5.1 (2026-12-22)
- **修复：卡片按钮命中失效**。`SchemeList.HitCardBtn` 直接用列表坐标与卡片内局部按钮矩形比较（漏减 `CardXY(i)` 的卡片原点），导致第一张卡片之外的「应用」「移除」按钮既无悬停高亮也不响应点击，点击落入卡片主体 → 只能打开「主题详情」预览，无法切换方案。修复后所有列/行卡片按钮的点击与悬停均正确命中。

## v4.5.0 (2026-12-21)
- **统一液态玻璃弹窗**：新增 `GlassDialog`（GlassForm 派生；标题 + 自动换行正文 + 主/次玻璃按钮；Enter/Esc/拖标题栏），替换全部原生 `MessageBox`（`Msg()`、`--self-check` 报告、检查更新/升级确认/失败提示、主题库与主窗口「移除」确认、安装向导提示）。软件内不再有任何系统风格弹窗。
- **UI 文案精简（不言自明）**：主窗口去掉副标题、滑块操作说明、「15 档原生图层」说明、页脚提示；守护说明并入开关文字（「自动守护」），状态行改为「自动守护中 / 自动守护已关闭」；列表标题只留「共 N 个」；toast/状态消息去掉括注解释（「热切换，无需重启」等）；主题库去掉副标题与操作说明，状态行只留「共 N 套主题」/「正在安装 …」/「✔ 已应用：X」；移除确认精简为「移除「X」？」+ 使用中一行；详情窗页脚改为「17 形态预览」，未安装占位一行「安装后可查看 17 形态预览」；自检报告首行/尾行精简。
- 版本号 4.4.0 → 4.5.0；三套主题包（国风玉兔 v8.8 / 写实 v1.6 / 贴纸 v1.1）随 v4.5.0 重打包（版本号不变，内嵌新 exe）。

## v4.4.0 (2026-12-21)
- **热载：安装 / 更新 / 应用 / 移除 均不再退出重启管家**。`Net.InstallTheme` 改为同步调用包内 `JadeCursorSetup.exe --install --noapply --quiet`（只复制主题文件 + 注册主题记录与方案条目，不杀托盘、不换 exe、不写当前选择、不切方案）；如果被更新的主题正是当前使用中的主题，安装后进程内热重载（`ApplyDesired` → 新文件指纹 → `SetSystemCursor` 全量更新）。主题库窗口不再在安装后 `UiExit`。
- **「更新」不再切换当前方案**：更新仅升级文件（使用中的主题则热刷新），未使用中的主题保持未激活状态；切换请点明确的「应用」。
- **明确按钮**：主题库每行按状态显示 [安装] / [更新] / [应用] / [移除]（使用中：已在使用中标签 + 更新/移除）；主窗口方案与主题卡片常显 [应用]（非当前）与 [移除]（主题）。
- **全形态预览 / 主题详情**：点击主题库列表行或主窗口卡片的非按钮区域 → `ThemeDetailForm`：主题名/版本/状态/简介 + 17 形态实拍网格（从已安装的 17 个 .cur/.ani 实时渲染，含中文形态名与角色代码）；未安装主题显示详情与「安装后可预览」提示。
- 新增 CLI：`--store`（打开主题库窗口）；`--theme-install <id>` 改为热安装（不切换、不重启）；Setup 新增 `--noapply`。
- 版本号 4.3.1 → 4.4.0；三套主题包（国风玉兔 v8.8 / 写实 v1.6 / 贴纸 v1.1）随 v4.4.0 重打包（版本号不变，内嵌新 exe 以支持 `--noapply`；themes.json size/sha 同步）。

## v4.3.1 (2026-12-21)
- **守护升级：17 角色位图指纹校验**。`CursorLive.CheckAll` 对 17 个 OCR 槽位逐一比对「live 槽位位图指纹（WxH + 像素 MD5）」与「按 DPI 桶目标尺寸从主题文件 LoadImage 的期望指纹」；`StateOk` / `EnsureLive` 改为全角色校验，任一不符（含「同尺寸错内容」）→ `SetSystemCursor` 全量重套。修复 v4.3.0 只查 Arrow 尺寸的盲区（实测故障注入：Hand 槽换成箭头位图副本 → v4.3.1 守护 1–2 秒内检测并修复）。
- **`--self-check` 与主窗口「自检」按钮**：逐角色输出 `[ok]/[MISMATCH] Role (id) live=… expect=… file=…` 与 `result=17/17`；CLI 退出码 0/1/2；主窗口新增「自检」按钮弹出同一报告。
- 版本号 4.3.0 → 4.3.1；三套主题包（国风玉兔 v8.8 / 写实 v1.6 / 贴纸 v1.1）随 v4.3.1 重打包（版本号不变，仅替换内嵌 exe 与 SHA256SUMS，themes.json 的 size/sha 同步）。

## v4.3.0 (2026-12-21)
- **Win11 指针尺寸/方案回归兜底**：Windows 11 自 KB5120998 起的已知回归会让 `SystemParametersInfo(SPI_SETCURSORSIZE)` 返回成功但实际不生效、方案重载也可能停留 32px 名义图层（valentines 26H2 26300 实测）。v4.3.0 在安装（`--install`）、大小切换（滑块 / 托盘滚轮 / `--set`）、自动守护（`StateOk`）里新增**实时校验**（比对系统光标槽位位图尺寸；DPR 桶：<150% ×1、150–199% ×1.5、200–299% ×2、300–399% ×3、≥400% ×4）；未生效时改用 `LoadImage(目标尺寸) + SetSystemCursor` 逐角色兜底（`.cur`/`.ani` 均适用），守护每秒巡检、发现被系统重置会自动恢复；卸载还原时同样兜底恢复原方案。
- **界面手形光标跟随主题**：自绘控件的手形光标由 WinForms 自带的经典手形位图（`Cursors.Hand`，是嵌入资源、不随光标方案变化）改为 `LoadCursor(NULL, IDC_HAND)` —— 跟随当前光标方案（用国风玉兔/写实/贴纸时显示各自的手形）。
- 版本号 4.2.0 → 4.3.0（`JadeCursorSetup.cs` / `JadeCursorNet.cs` `SoftwareVersion`；`latest.json` 同步）；三套主题包（国风玉兔 v8.8 / 写实 v1.6 / 贴纸 v1.1）随 v4.3.0 重打包并同步小尺寸（32/48px）清晰度修复。

## v4.2.0 (2026-12-21)
- **右键托盘改回液态玻璃快捷面板**（去掉 v4.1.0 的原生 ContextMenuStrip）：左键 / 右键单击都是同一个玻璃面板，面板新增「**主题库…**」「**检查更新**」两个入口（连同 已装主题 chips / 大小滑块 / 自动守护 / 打开主窗口 / 退出）；**双击托盘**仍直接打开主窗口。
- **主题库 / 检查更新 多线路并发**：GitHub Release 资产、raw.githubusercontent、**NAS tailnet 镜像**（`http://ugreen-nas.taila121a7.ts.net:18082/cursor-themes/themes.json` 与 `/cursor-butler/latest.json`，与 Tailscale 订阅后端同思路，tailnet-only）三个源同时请求、先成功者胜（镜像的 themes.json / latest.json 中 zip 与 exe 的 URL 已改写到镜像自身，GitHub 慢或不通时整条链路都走 NAS）；失败信息注明「已尝试 GitHub 与 NAS 镜像」。
- 新增 CLI `--theme-list`：拉取主题库并写入 `tray-cli.log`（诊断用）。
- 版本号 4.1.0 → 4.2.0。

## v4.1.0 (2026-12-21)
- 新增 **桌面 / 开始菜单快捷方式（UI 入口）**：安装时自动创建「光标管家」→ `JadeCursorTray.exe --window`（打开主窗口）；`--selfupdate` 自升级时同样补齐（缺则建）；卸载时移除。命令行新增 `--shortcuts 0|1`（默认 1），向导「安装选项」页新增同名开关。
- **托盘交互更完整**：右键托盘图标 → 原生菜单（**打开光标管家** / 主题库… / 检查更新 / 退出光标管家）；双击托盘图标直接打开主窗口；左键单击仍弹出快捷面板。（v4.2.0 已把原生菜单换回玻璃面板）
- **装完就能看到界面**：安装完成自动启动 `JadeCursorTray.exe --tray --apply --window`（托盘 + 主窗口）；向导完成页新增主按钮「打开光标管家」（安装成功时显示），「完成」改为次级按钮。
- 安装向导文案更新（说明会创建快捷方式）。
- 版本号 4.0.0 → 4.1.0（`JadeCursorSetup.cs` / `JadeCursorNet.cs` `SoftwareVersion`；`latest.json` 同步）。

## v4.0.0 (2026-12-20)
- 修复：主题库安装（`--theme-install` / 「主题库」窗口）改为**脱离式**：托盘下载/校验/解压后启动 `JadeCursorSetup.exe --install --quiet`（带 --logfile）并立即自行退出，由 Setup 接手（清残留托盘 → 部署 exe → 应用主题 → 起新托盘）；避免 Setup 的 KillTray 把调用方托盘一起杀掉（CLI 退回 -1 / GUI 窗口突兀消失）。
- 新增 **自升级**：托盘启动约 6 秒后自动检查（之后每 24h 一次）GitHub 上的 `latest.json`；主窗口新增「检查更新」按钮。发现新版本 → 弹窗说明并询问「是否一键升级」→ 自动下载新 `JadeCursorSetup.exe` / `JadeCursorTray.exe`（sha256 校验）→ 调 `JadeCursorSetup.exe --selfupdate --quiet` 等托盘退出后替换并重启托盘（旧 exe 留 `.bak`，失败可回滚）。
- 新增 **主题库**：主窗口新增「主题库」按钮 → 在线读取公开主题库 `cursor-themes` 的 `themes.json` → 列表展示（名称/版本/大小/已装状态）→ 一键「安装 / 更新」（下载 zip → sha256 校验 → 解压 → 运行包内 `JadeCursorSetup.exe --install --size <当前档> --quiet`）。
- 安装向导新增 `--selfupdate` 模式；版本号提升到 4.0.0（`JadeCursorSetup.cs` `SoftwareVersion`、`JadeCursorNet.cs` `SoftwareVersion`）。
- 新增源文件 `JadeCursorNet.cs`（网络 + 更新 + 主题库 UI）；`build.ps1` 托盘编译加入它并引用 `System.IO.Compression.FileSystem`。
- 名称：产品中文名保留「光标管家」，英文名 **Cursor Butler**；exe 文件名与注册表键（`JadeCursor*`、`HKCU\Software\JadeCursor`）保持兼容不变。

## v3.0（v8.7 包，2026-12-19）
- 通用安装向导（读取主题包 `theme.json`，可装任意主题包）+ 多主题共存与一键切换（主题 chips / 主题卡片 / `--theme` / `--remove`）。

## v2.0 / 更早
- 见旧仓 jade-bunny-cursor-theme 的 README 版本史（v8.6 液态玻璃 UI、通用方案模型、安装向导等）。
