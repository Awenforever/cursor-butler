# 原版 Cat Cursor vs 我们的复刻 vs PawCursor 对比与吸收报告

> 日期：2026-12-26 · 光标管家 v4.8.0+ / cursor-butler `c9bce24`+`6629eb7` · 审计与移植执行：agent-0025（invictus → valentines）

## 1. 三个对象是什么、怎么收费、什么许可

| 对象 | 作者 / 来源 | 形态 | 价格 / 许可 | 关键事实 |
|---|---|---|---|---|
| **原版 Cat Cursor** | Bitan（@bitan_builds）· https://www.catcursor.space/ | 浏览器/桌面网页猫（官网 + 嵌入脚本，`engine.js` 138,001 B + `runtime.js` 30,463 B） | **收费 $5 买断（pay once，无订阅）**；官网声明名称/应用/美术/动画/代码归 Bitan 所有，禁止未授权复制、转售；Windows / Mac / Linux(X11) | 会走、拍、滚、睡、叫；可改毛色与大小、可选音效、随时暂停。引擎内置 `CatRig.COATS` 黑/橘两种花色；2.5D 骨架（根/骨盆/胸/头/耳/四腿/尾/眼/嘴/阴影/FX）+ 物理弹簧 + 多段动作 clip；原版站点带毛线球玩具与热点提示 |
| **我们的复刻（光标管家内置「猫」）** | cursor-butler 团队（agent-0025 等），基于官网公开的 `engine.js` 原版引擎封装 | Rust 迷你原版运行时 `JadeCursorCompanion.exe`（V8 158 执行原版引擎 + tiny-skia 光栅，45.8 MB） | 内部/个人使用；`engine.js` 为原版代码，**公开再分发需授权或替换自研引擎（R15/G3 门禁）** | 像素级还原原版猫的骨架/物理/动作；额外做了 17 槽系统光标隐藏（替换模式）/跟随模式、DPI 桶、热点提示（开/关两态，颜色/反差色/仙女棒/星芒样式）、原版毛线球 + 小老鼠/纸团玩具、托盘/主窗/主题库/替身库/自动更新/安装向导/自检 17 槽、多替身框架（内置猫 + 小精灵 v3.0.0） |
| **PawCursor（已引入为「3D 猫」12 花色）** | miniongk · https://github.com/miniongk/PawCursor | 纯 C# WinForms（.NET Framework 4.8）+ GDI+ 分层窗口实时 3D 猫；源码 420 KB / 7,959 行、单文件 exe **817,152 B** + 11 个 wav（共 588 KB） | **MIT License**（Copyright 2026 miniongk，可商用/修改/再分发，需保留版权与许可声明） | v1.5.4；12 种花色（黑、橘、白·灰心、三花、美短·银虎斑、狸花、暹罗、奶牛、布偶、英短蓝猫、金渐层、银渐层）、16 项动作（idle/walk/run/pawLeft/pawRight/pawBoth/stretch/loading/roll/meow/purr360/spinFall/sit/lieDown/sleep/wake）、11 个音效事件、Studio 控制台、5 国语言、逗猫指针（激光/小鱼干/毛线球/羽毛/小老鼠/自定义）、毛线球、截图隐身、点击穿透；内置 800 帧自测（12 花色/16 动作/3 拍击/11 音效/5 语言/DPI/30-60-120Hz 模拟）。git 历史曾在 `5c14d85` 内嵌原版 `Animation.js`（7,832 行）+ `Bridge.js`，`5889129` 起改为纯 C# 3D 自研，`acdebcc` 移除 classic 模式 |
| 同名易混产品 | Travellin Cats · Steam「Cat Cursor」 | 猫爪造型鼠标指针替换 + DLC | 付费（促销约 ¥7.50 / 原价 ¥15 + DLC） | **与桌面宠物/网页猫无关**，只是光标皮肤，已排除 |

> 结论先说：**「收费版」= Bitan 官网 $5 买断的原版 Cat Cursor**（没有月费/订阅）；Steam 那个同名是另一类产品（猫爪指针）。PawCursor 是 MIT 开源、对原版「灵感致谢」但不含原版代码/美术的独立 3D 实现。

## 2. 逐项对比：原版 vs 我们复刻 vs PawCursor

| 维度 | 原版 Cat Cursor（Bitan，$5） | 我们复刻·内置「猫」 | PawCursor 1.5.4（MIT） |
|---|---|---|---|
| 渲染方式 | 网页 Canvas 2D 矢量猫（2.5D 骨架 + 渐变/描边） | **原版引擎**跑在 V8 + tiny-skia 中，绘制路径同原版 | 纯 C# GDI+ 软件光栅，3D 参数化猫（球/椭球/毛发笔触逐帧重绘） |
| 观感/画风 | 扁平描边卡通猫（与官网一致，IP 辨识度最高） | 与原版像素级一致（内置黑猫 + 引擎支持橘猫） | 更立体、毛绒感强、光照/阴影丰富；12 种花色远超原版 |
| 顺滑度/性能 | 原版浏览器帧率 | follow 模式 60–63 fps，WS 33–38 MB；sleep 隔帧 ~30 fps | 3D 单帧 CPU 光栅；实测 companion 模式 **57–61 fps**，WS 43–51 MB，sleep 状态机；自测声称单帧 <1 ms 渲染 |
| 动作/交互 | 走/拍/滚/睡/叫 + 玩具 + 热点 | 完整原版控制器 + 热点提示（开/关）+ 毛线球/小老鼠/纸团 | 16 动作 + 抚摸/拍击/翻滚/飞扑/摸头/拖拽毛线球/三连拍/连续点击/跌倒喵叫；动作编排更丰富，带镜头感（Studio 演示是模型编排） |
| 猫咪数量 | 2 花色（黑/橘，界面通常展示黑） | 1 只内置（黑猫；橘色未在 UI 开放） | **12 花色/猫种**，可随机换猫 |
| 音效 | 可选（原版有喵叫等，我们的封装**未接入**） | 无音效（毛线球/拍击静音） | **11 个 wav 音效事件**：meow/purr/pat/rub/roll/tap/chirp/fall/drop/both/sleep |
| 系统集成 | 浏览器标签/桌面封装，无系统替身概念 | 17 槽系统光标隐藏（替换模式）/跟随模式、DPI 桶、锁屏/全屏挂起、自检 17/17、托盘/主窗/主题库/更新 | 独立桌面宠物：透明置顶点击穿透、截图隐身、Alt+P Studio、5 国语言、逗猫指针；**不接管系统光标** |
| 体积/依赖 | 网页 | 单 exe 45.8 MB（内嵌 V8+tiny-skia）；+ 小精灵 JS 61 KB | exe 817 KB + 588 KB wav；零外部依赖（.NET 4.8 系统自带） |
| 许可/可再分发 | 专有，$5 买断，禁未授权复制转售 | 原版引擎版权存疑（仅个人使用；公开 Release 需授权/替换） | **MIT**，可自由集成/修改/再分发（保留声明） |
| 与光标管家集成 | 无 | 原生内置「猫」+ 替身框架 + 热点提示 | 本次已集成：`JadeCursorPaw.exe --companion` 伴生模式，12 花色进入替身列表，共享状态文件/设置/CLI/UI |

## 3. 哪个好？（分维度结论）

- **还原原版 / IP 感**：原版 > 我们复刻 >>> PawCursor。原版是 Bitan 的原始美术与动作，我们直接跑原版引擎所以像素级同源；PawCursor 明确不是原版形象（早期曾用原版动画，后全部自研 3D）。
- **单只猫的立体质感 / 毛绒表现 / 表情细节**：PawCursor ≥ 原版 > 我们的扁平 2D。3D 参数化猫有体积光照、毛流、瞳孔/微表情与更丰富的动作编排。
- **猫的种类 / 花色丰富度**：PawCursor（12）>> 原版（2）≈ 我们（1 内置 + 引擎可扩展橘色）。
- **与系统/光标结合的完整度**：我们（17 槽隐藏/恢复、热点提示、DPI、自检、托盘、主题库、多替身、更新、向导）>>> PawCursor（单只宠物，不碰系统光标）> 原版（网页）。
- **音效**：PawCursor（11 个）> 原版（有，我们未接）。
- **性能与体积**：PawCursor（0.8 MB exe、~60 fps）> 流畅的原版；我们的 45.8 MB 体积来自内嵌 V8+tiny-skia，换来的是「零浏览器、零 WebView2、直接跑原版引擎」。
- **许可清晰度**：PawCursor（MIT）> 原版（收费专有）> 我们的内置猫（引擎版权待授权）。

**一句话**：原版赢在「正统与还原」，PawCursor 赢在「3D 质感、12 花色、音效、动作编排、许可干净」，我们的复刻赢在「系统级替身能力与产品化」。所以最好的方案不是二选一，而是 **保留原版猫作为「猫」，把 PawCursor 的 12 花色 3D 猫整只移植为「3D 猫」替身，并吸收它的音效/编排/自测方法**。

## 4. PawCursor 有什么值得我们学习、以及本次已落地/可继续吸收

已落地（本次，valentines 真机验证）：

1. **整只猫移植为原生伴生替身**：`paw-companion/` 保留 PawCursor 1.5.4 MIT 源码 + sounds + LICENSE；`src/Desktop.cs` 增加 `--companion --coat N --scale P --sound 0|1 --yarn 0|1 --reg-id --owner-pid --status --log` 模式，关闭托盘/Studio/热键/逗猫指针/截图隐身，写兼容 `companion-status.txt`，并轮询注册表 `HKCU\Software\JadeCursor\Companion\Settings\<regId>` 热更新 Scale/PawSound/PawYarn（400 ms）。编译产物 `JadeCursorPaw.exe` 817 KB（MIT 声明保留在 `paw-companion/LICENSE`）。
2. **12 花色进入替身系统**：`paw-black / paw-orange / paw-white / paw-calico / paw-silver-tabby / paw-mackerel / paw-siamese / paw-tuxedo / paw-ragdoll / paw-blue / paw-golden / paw-silver`，中文名与花色一致；列表排在「猫 / 已装替身（小精灵）」之后，带蓝色「3D」徽标 + 内嵌 192×192 花色 Logo（`src/assets/paw_0..11.png`，取自 PawCursor 官方测试帧）。
3. **表现力/音效开关**：替身设置对 Paw 猫显示「声音 关/开」「毛线球 关/开」「大小 50–200%」；修改后 400 ms 内热生效，状态文件同步 `scale`，日志记录 `settings scale=/sound=/yarn=`。
4. **预览窗**：点击 Paw 行弹出 800×680 预览页（Logo + 「PawCursor 3D 实时渲染 · 应用后在桌面与它互动」说明，不启动第二个 3D 进程）。
5. **UI/CLI 一致性**：`--companion-list / --companion-use <id> / --companion-setting sound=on|off,yarn=on|off,scale=N / --companion-status / --self-check` 全部支持；CLI 切换通过托盘消息在托盘进程内启停（owner-pid 正确绑定托盘）。
6. **验证**：PawCursor 自带 `--test` PASS（12 花色 / 16 动作 / 3 拍击 / 11 音效 / 5 语言）；valentines 真机：12 项列表、预览、应用 paw-black、热更新（scale 140→100、sound off→on、yarn off→on）、切回小精灵（JadeCursorCompanion 63.5 fps / follow / hint=on）、切到 paw-orange / paw-siamese（日志 coat=1 / coat=6）、最终 paw-orange 常驻 55–61 fps / WS 41–46 MB、`--self-check 17/17 ok`（follow 模式不占光标，17 槽仍全部匹配）。截图见 `evidence-local/r9v-20261226/valentines-paw/`。

值得继续吸收（未做，列入后续）：

- **音效事件映射到内置猫**：PawCursor 11 个 wav 可作参考/替换素材（注意素材许可为 MIT，而内置猫引擎为原版版权，两者不可混用素材）；内置猫尚未接音效（R16）。
- **更立体的表现与表情**：3D 毛绒是 PawCursor 的核心优势，已通过 12 花色直接提供给用户，无需在 2D 引擎里硬追。
- **动作编排与 Studio 控制台思路**：全部动作预览、参数化调控（大小/毛色/音效/玩具）已部分进入光标管家 UI；多语言（5 国）尚未做。
- **自测 harness**：PawCursor 的 800 帧确定性自测 + 30/60/120 Hz 模拟值得借鉴到小精灵与猫的逐帧验收（我们已有 `--sim fairy --dump-frames`）。
- **截图隐身/点击穿透**：在「替身」场景中与光标管家热点/点击交互冲突，暂不引入；可作为后续「3D 猫独立模式」选项。
- **小精灵的肢体级/分件动画**：PawCursor 证明「分件/关节驱动的多动作编排」是观感关键；小精灵目前仍是 N2 整图 + opcode 17 形变（翼/发/裙摆/弯曲），R20 仍待做。

## 5. 我们的复刻相对 PawCursor 仍保留的优势

- 像素级复刻原版猫（Bitan 设计）与热点提示（开/关两态、颜色/反差/仙女棒/星芒）、17 槽系统光标隐藏/恢复与 DPI 适配、锁屏/全屏挂起、自检 17 槽、托盘/主窗/主题库/替身库/自动更新/安装向导、多替身无缝切换（猫 / 小精灵 / 12 只 3D 猫）。
- 小精灵有用户指定的 N2 原画 + 11 态交互；PawCursor 没有精灵类角色。

## 6. 后续建议（按优先级）

1. 内置猫补音效（优先复用 MIT 的 PawCursor 音效或自录/合成，避免原版素材版权）；热点样式与音效解耦（R16）。
2. 小精灵 v4 分件/肢体级动画（R20）：把 N2 原画拆成头/躯干/四翼/双臂/腿/魔杖+飘带层，用 opcode 17 形变 + 分件旋转/位移做施法抬手、拖拽踢腿、飞行拍翼；保留 N2 原画身份。
3. 内置猫开放橘色花色（原版引擎已有 `COATS` orange，是否对外取决于 R15 授权决策）。
4. 3D 猫支持「完整独立模式」开关（Studio/多语言/截图隐身）作为进阶选项；默认保持伴生模式零干扰。
5. 公开发布前解决 `engine.js` 版权门禁（G3/R15）：个人使用不公开发布含原版引擎的整包，或取得 Bitan 授权，或改为自研引擎 + PawCursor MIT。

## Sources

- PawCursor（miniongk，MIT）：https://github.com/miniongk/PawCursor
- 原版 Cat Cursor（Bitan，$5 买断）：https://www.catcursor.space/
- Steam「Cat Cursor by Travellin Cats」（同名不同产品）：https://store.steampowered.com/app/4380310/Cat_Cursor_by_Travellin_Cats/
