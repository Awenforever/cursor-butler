# 光标管家 · Cursor Butler

Windows 11 鼠标光标主题管理器（v5.1.0 · 已发布 GitHub Release）· C# / .NET Framework 4.8 · `csc.exe` 直编、零第三方依赖 · 液态玻璃自绘 UI

- **JadeCursorTray.exe**（光标管家 · 托盘 + 主窗口）：多主题管理 / 一键切换 / 15 档大小 / 自动守护 / **自升级** / **主题库** / **光标替身**
- **JadeCursorPaw.exe**（PawCursor 1.5.4 MIT 伴生引擎，v4.8.0）：12 只 3D 猫（花色/声音/毛线球/大小热更新），随安装器/自升级/镜像一同部署
- **JadeCursorCompanion.exe**（光标替身引擎，v4.8.0）：Rust 单文件，内嵌 V8 + tiny-skia，直接运行「猫光标」原版 JS 引擎（100% 原版交互，玩具 毛线球/小老鼠/纸团）与外部替身 JS（如「小精灵」）；单进程、约 40–45 MB 内存（小精灵 ~31 MB）、启动 ~0.15 s、约 63 fps；负责透明叠层渲染、鼠标钩子、矢量热点提示（自定义配色/反差色/仙女棒）、17 槽光标隐藏与恢复、锁屏/全屏挂起、托盘退出自恢复
- **JadeCursorSetup.exe**（通用安装向导）：读取主题包里的 `theme.json`，安装 / 更新 / 卸载任意主题包，可与已装主题共存；装完自动建桌面 + 开始菜单快捷方式「光标管家」

> 名称：产品名「光标管家」，英文名 **Cursor Butler**（仓库 `cursor-butler`）。exe 文件名与注册表键仍沿用 `JadeCursor*` / `HKCU\Software\JadeCursor`，以兼容历史安装。

## 功能

**光标管家（托盘）**
- 左键 / 右键单击托盘图标 → 液态玻璃快捷面板：当前方案、px、已装主题 chips 一键切换、15 档滑块、自动守护开关、**主题库… / 检查更新**、打开主窗口 / 退出；托盘图标滚轮 ±1 档。**双击托盘图标**直接打开主窗口。
- 主窗口：当前方案卡片（真实 `.cur` 预览）、15 档滑块、光标方案与主题卡片网格（已装主题 + 系统方案；卡片带 [应用] / [移除] 按钮，点卡片其余区域打开 17 形态详情）、自动守护 / 登录自启开关、还原安装前方案、安装 / 卸载向导入口。
- **守护**：锁屏解锁 / 睡眠唤醒 / 显示变更 / 系统重置 → 立即重套所选方案与大小 + 1.2s/3s 复核 + 每秒守护。
- **系统方案默认角色修复（v4.5.2）**：应用 Windows Aero 等系统方案时，方案里留空的角色（Crosshair/IBeam 等）重置为系统默认光标，卡片正确显示「使用中」，守护不再误判。
- **按钮命中修复（v4.5.1）**：修复方案/主题卡片「应用」「移除」按钮的命中坐标错误——此前仅第一张卡片的按钮有效，其余卡片点按钮或悬停都只能打开详情预览；现在所有卡片的按钮点击与悬停高亮均正常。
- **统一玻璃弹窗 + 文案精简（v4.5.0）**：全部系统弹窗换为 `GlassDialog`；UI 去掉冗长解释文案。
- **热载与显式操作（v4.4.0）**：主题库 / 方案卡片上每个主题有明确按钮（安装 / 更新 / 应用 / 移除），全部热操作不重启管家；「更新」不再切换当前方案；点卡片其余区域打开「主题详情 · 全形态预览」（17 形态实拍）。
- **Win11 光标回归兜底 + 主题手形（v4.3.0）**：`SystemParametersInfo(SPI_SETCURSORSIZE)` 被 Windows 11 回归吞掉时（KB5120998 起），实时校验系统光标槽位并自动用 `SetSystemCursor` 按目标尺寸重载全部 17 角色（守护每秒巡检、自动恢复）；界面手形光标改为 `LoadCursor(IDC_HAND)` 跟随当前光标方案。
- **光标替身（v4.6.0）**：主窗口标题行新增「鼠标主题 | 光标替身」分段标签。替身页：替身列表（内置「猫光标」+ 已装替身，单一生效，开关即切换）+ 精细设置（运行模式 替换光标/跟随光标、大小 50–200%、热点提示 关/自动/常开、玩具 毛线球/无）+ 状态行（运行中/状态/帧率/内存）。替身生效时：守护与 `--self-check` 自动让位（`holdsCursor` 协作，不再把隐藏光标改回主题光标）；关闭/切换 → 替身自动恢复 17 槽主题光标；托盘被杀 → 替身自动恢复光标并退出；锁屏/安全桌面/全屏前台 → 自动挂起并恢复光标，回桌面自动恢复。快捷面板新增「光标替身」开关；主题库顶部新增「鼠标主题 | 光标替身」分区（读取 `cursor-themes/companions.json` 三路并发）。
- **毛线球玩具（v4.6.1）**：原版站点灵魂玩法完整移植——桌面上的毛线球可用左键拍击（猫爪）推走、猫走动会带球、按住/拖动可从猫爪里抓走并甩抛、球在猫前/猫后自动切换遮挡层级；主窗「玩具」行可切换 毛线球 / 无（热生效，默认毛线球）。
- **替身主题库与设置解耦（v4.8.0 初步交付候选）**：替身页新增「替身库」入口（主题库窗口直达替身分区），支持拉取 `companions.json` 并 [安装]/[更新]/[应用]/[移除]；替身列表改为「应用」按钮（当前生效显示「使用中」），左下「启用光标替身」保留总开关。设置按当前生效替身绑定：通用常驻（运行模式/大小/热点提示/提示配色），专用随方案切换（猫光标 → 玩具 毛线球/小老鼠/纸团/无；小精灵 → 尾迹 短/标准/长）；首次应用继承通用设置。
- **热点提示配色与小精灵（v4.8.0 初步交付候选）**：圆形光圈默认红圈白底，支持 默认 / 自定义（液态玻璃 HSV 取色器自由选轮廓/填充色）/ 反差色（采样光标周围背景自动选白/黑/反色）；小精灵替身的热点提示为「仙女棒」（星形端点即热点）。新增可安装替身「小精灵 Little Fairy」：尖耳、翅膀、紫发小裙、手持星杖，弹簧跟随 + 悬浮、飞行流光粒子尾迹，点击释放魔法（光点沿贝塞尔路径螺旋飞向精灵并爆裂）；以 `little-fairy-companion-v1.0.0.zip` 发布到 `cursor-themes` 替换库。
- **v4.8.0 UI 全面重构与行为精简**：主窗统一栅格与字阶（主题卡片标题 11.5pt/标签 9pt/按钮独立成行、列宽自适应填满；替身设置 3 行 2 列栅格、列表行 96 高；开关紧随文本）；主题页标题「主题」、替身页标题/页签「替身」、内置猫名称「猫」、删除「替换光标」副标题与「自动守护」开关（始终守护）；热点提示仅「关/开」两态且开启即覆盖鼠标主题；主题库/详情/预览/热点样式/对话框/向导字阶同步统一（human-craft-ui v5.0）。
- **PawCursor 3D 猫 12 花色（2026-12-26 增补，MIT）**：引入开源 PawCursor 1.5.4（纯 C# 3D 实时猫，`paw-companion/`，MIT）并以 `JadeCursorPaw.exe --companion` 伴生模式接入替身系统：12 种花色（黑猫/橘猫/白猫·灰心/三花/美短·银虎斑/狸花/暹罗猫/奶牛猫/布偶猫/英短蓝猫/金渐层/银渐层）+ 11 个音效（声音 关/开）+ 毛线球（关/开）+ 大小 50–200% 热更新；列表带蓝色「3D」徽标，预览窗静态页；
- **小精灵 v7.0.0（猫同款矢量轮廓/填充重画版）**：放弃 3D 网格与贴图，改用与内置猫同一套 2D 矢量管线——每帧姿势骨架 + 贝塞尔轮廓/渐变/描边重画（细节做全：银蓝卷发/刘海分缕/精灵耳耳坠/大眼渐变虹膜/心形领胸衣/星夜渐变开衩裙/4 片半透明翼/月牙权杖/手指脚链），10 条 Verlet 弹簧链 + 8 种 idle 随机小动作 + 随机眨眼/耳抖/眼神追鼠标 + 11 态表情与伪 3D 转体；helper 零改动、无图集，`fairy.js` 103,560 B，`little-fairy-companion-v7.0.0.zip` 181,517 B；60.7 fps / WS 43 MB。
- **小精灵 v6.1.0（N2 真 3D 贴图版）**：真 3D 网格骨架 + helper opcode 21 纹理 Z-buffer——N2 原画脸部/刘海与闭眼眼睑、N2 翼脉、星夜渐变长裙（深海蓝→靛紫→薰衣草）、银蓝发丝贴图上身；360° 真实转身、11 态 3D 动作与闭眼睡眠；`fairy.js` 117,827 B + `fairy_tex.png` 771,446 B，`little-fairy-companion-v6.1.0.zip` 1,064,641 B。
- **小精灵 v6.0.0（N2 真 3D 网格骨架）**：`fairy.js` 每帧程序化生成约 3000 三角面 3D 模型（头/发/耳/3D 眼/胸衣/裙摆/四肢 IK/4 片半透明翼/月牙权杖），helper opcode 20 逐像素 Z-buffer + 光照渲染，360° 连续真实 3D 转身与 11 态 3D 动作；无需图集，`little-fairy-companion-v6.0.0.zip` 216,525 B。
- **小精灵 v5.0.0（N2 原画 · 真·分层切图）**：`fairy_parts.png`（7 视角 × 7 图层：左翼/右翼/左腿/右腿/自由手/权杖手臂/底图）+ `fairy.js` 关节 pivot 分层旋转合成（真实切图，非整图扭曲）；helper `blit_atlas` 去整图拷贝优化，真机 63 fps；`little-fairy-companion-v5.0.0.zip` 497,255 B。
- **小精灵 v4.1.0（N2 原画 + 肢体/头部分件形变）**：v4.1.0 新增头部绕颈分件（点头/歪头/惊讶晃动/睡眠垂头，闭眼遮罩同步旋转）；v4.0.0 权杖手臂绕肩抬臂施法/摆动、前视垂手反向摆动、双腿绕髋踢蹬；叠加 v3 的 7 视角/4 翼拍打/发丝裙摆/弯曲/眨眼与 11 态控制器；`little-fairy-companion-v4.1.0.zip` 465,917 B。
- **替身库内置 3D 猫**：`companions.json` 登记 12 只 `paw-*` 内置项（`engine: paw-3d`），替身库窗口可直接对内置 3D 猫点「应用」。
- **小精灵 v4.0.0（N2 原画 + 肢体级分件形变）**：helper 新增 opcode 18 软边椭圆 puppet-warp 肢体部件（≤4）：权杖手臂绕肩抬臂施法/摆动、前视垂手反向摆动、双腿绕髋踢蹬；叠加 v3 的 7 视角/4 翼拍打/发丝裙摆/弯曲/眨眼与 11 态控制器；`little-fairy-companion-v4.0.0.zip` 465,581 B。
- **小精灵 v3.0.0（N2 原画 + 2.5D 形变骨架）**：恢复用户选定的 N2 正常比例星夜精灵 7 方向原画图集（`fairy_atlas.png`，废弃 v2.0.0 手绘矢量形象）；helper opcode 17 形变渲染实现 4 翼拍打/收拢、发丝裙摆摆动、身体弯曲，7 视角朝向无缝切换/交叉淡化 + 眨眼/闭眼；11 态动作控制器与施法/星环/拖拽/小睡特效保留；`little-fairy-companion-v3.0.0.zip` 465,016 B。
- **小精灵 v2.0.0（已由 v3.0.0 更正形象）**：`fairy.js` 重做为程序化 2.5D 骨架 + 动作控制器（11 态：悬浮/飞行/施法/闪耀/旋转/眩晕/拖拽/抛落/困倦/小睡/唤醒），4 翼拍动 + 发丝裙摆 Verlet 物理 + 渐变翅膀/星夜长裙/新月魔杖，支持点击魔法光点路径、右键星环、滚轮旋转、按住拖拽、闲置小睡与 Zzz；helper 新增渐变 opcode 13–16 与 `--sim fairy --dump-frames` 逐帧验证；发布 `little-fairy-companion-v2.0.0.zip`。
- **未做/暂缓**：热点提示「3D 小鸟」形态暂缓；激光红点样式不做。
- **UI 重构与交互预览（v4.7.0 迭代 2）**：两页统一「当前卡片（真实替身 Logo）/ 玻璃设置卡 / 列表标题行（自检·主题库(替身库)·检查更新 对齐）/ 卡片列表（带 Logo）/ 底部总开关」；点击替身卡片打开交互预览窗，可在窗口舞台中直接移动鼠标/点击/滚轮体验该替身（不隐藏系统光标）。
- **热点样式可选与小精灵立绘（迭代 2）**：设置卡「热点样式」打开玻璃样式选择窗：圆环 + 4 款星芒彗尾 + 4 款仙女棒（Gemini 设计、切片内嵌），并支持轮廓/填充自定义色与反差色；小精灵 v1.1.0 采用正常比例银蓝星夜精灵少女 7 方向 3D 立绘图集（`fairy_atlas.png`），随朝向切换视角，保留流光尾迹与点击魔法。
- **迷你原版运行时**：`JadeCursorCompanion.exe` 把原版 cat-cursor 的 138 KB 引擎（CatRig 2.5D 骨架绘制 / CatClips / CatController 弹簧物理与动画混合）从浏览器里拆出来，用 Rust 内嵌 V8 执行、tiny-skia 光栅化（与原版浏览器逐帧对比平均绝对差 0.26/255），交互完全由原版控制器驱动：移动追逐、左键/右键拍击、滚轮翻滚、双击喵叫、按住拖动（grab/drop）、快速摇晃（转圈/晕倒）、静止坐下→睡觉。
- **自升级（v4.0.0）**：启动 ~6s 后自动检查（之后每 24h）+ 主窗口「检查更新」按钮。读 [`latest.json`](https://github.com/Awenforever/cursor-butler/releases/latest/download/latest.json)（Release 资产，主通道；raw 兜底；**v4.2.0 起并发 NAS tailnet 镜像**）（`version / notes / setup_url / setup_sha256 / tray_url / tray_sha256`）→ 有新版本弹窗询问 → 一键升级：下载新 exe（sha256 校验）→ `JadeCursorSetup.exe --selfupdate --quiet`（等托盘退出 → 备份旧 exe 为 `.bak` → 替换 → 重启托盘；顺带补齐桌面/开始菜单快捷方式）。
- **主题库（v4.0.0）**：主窗口「主题库」按钮（或快捷面板「主题库…」）→ 读取 [cursor-themes](https://github.com/Awenforever/cursor-themes) 的 [`themes.json`](https://github.com/Awenforever/cursor-themes/releases/download/library/themes.json)（**v4.2.0 起三路并发：GitHub Release / raw / NAS tailnet 镜像 `http://ugreen-nas.taila121a7.ts.net:18082/cursor-themes/themes.json`，先成功者胜**）→ 列表（名称 / 版本 / 大小 / 已装状态）→ 一键「安装 / 更新」：下载 zip → sha256 校验 → 解压 → 运行包内 `JadeCursorSetup.exe --install --size <当前档> --quiet`。
- 命令行：`--tray [--apply]`、`--window`、`--store`、`--flyout`、`--set <32…256>`、`--theme <slug|方案名>`、`--remove <slug|方案名>`、`--check-update`、`--theme-list`、`--theme-install <id|name>`、`--companion-on`、`--companion-off`、`--companion-status`、`--companion-list`、`--companion-setting mode=replace|follow,scale=50..200,hint=off|auto|always,hintcolor=default|custom|contrast,outline=#RRGGBB,fill=#RRGGBB,toy=yarn|mouse|paper|none,trail=short|normal|long`。

**通用安装向导（Setup）**
- 读取所运行主题包里的 `theme.json`（`name / slug / schemeName / version / installRootName / roles`）安装任意主题；全局「原始备份」`%LOCALAPPDATA%\JadeCursor\backup-original.json`；单一卸载登记；`SHA256SUMS.txt` 完整性校验（先校验再安装）。
- **装完即用**：创建桌面与开始菜单快捷方式「光标管家」（`Tray --window`）、启动托盘并打开主窗口；完成页提供「打开光标管家」按钮；`--selfupdate` 自升级时同样补齐快捷方式；卸载时移除快捷方式。
- 向导「安装选项」页：15 档大小、登录自启、自动守护、装完立即启动、创建快捷方式（默认全开）。
- 命令行：`--install --size N [--autostart 0|1] [--guard 0|1] [--start 0|1] [--shortcuts 0|1] --quiet [--logfile <path>]`、`--selfupdate --quiet`、`--uninstall --yes --quiet`、`--status [file]`。

## 目录

```
cursor-butler/
├─ src/
│  ├─ UiKit.cs            液态玻璃自绘 UI 工具包（GlassForm / GlassButton / GlassSlider / GlassToggle …）
│  ├─ JadeCursorUi.cs     快捷面板 FlyoutForm + 主窗口 MainForm + 方案卡片列表
│  ├─ JadeCursorTray.cs   守护 / 方案 / 多主题内核 + 托盘 + CLI
│  ├─ JadeCursorNet.cs    网络 + 自升级 + 主题库/替身库窗口 ThemeStoreForm（v4.0.0 新增；v4.6.0 替身分区）
│  ├─ JadeCursorCompanion.cs 光标替身服务（配置/启停/守护协作/替身列表控件，v4.6.0 新增）
│  ├─ JadeCursorSetup.cs  通用安装向导（含 --selfupdate）
│  ├─ cursor.ico / jade-bunny-icon-src.png / make_icon.py
│  └─ build.ps1
├─ paw-companion/        PawCursor 1.5.4 (MIT) 源码 + sounds + LICENSE，Desktop.cs 增 --companion 伴生模式 → JadeCursorPaw.exe
├─ companion/            光标替身引擎（Rust：src/main.rs + js/engine.js 原版 138 KB 引擎 + js/runtime.js Canvas2D shim + 毛线球玩具 oA）
├─ latest.json            自升级清单（version / notes / 三个 exe 的 url + sha256；companion_url/companion_sha256 可选）
├─ CHANGELOG.md
└─ LICENSE (MIT)
```

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File companion\build.ps1   # 需要 Rust 工具链；产物 companion\dist\JadeCursorCompanion.exe
powershell -NoProfile -ExecutionPolicy Bypass -File src\build.ps1
# 产物：src\dist\JadeCursorTray.exe、src\dist\JadeCursorSetup.exe、src\dist\JadeCursorCompanion.exe
```

发布：把三个 exe 作为 GitHub Release `vX.Y.Z` 的资产上传 → 提交更新后的 `latest.json`（version/notes/两个 sha256）→ 主题包用新 exe 重打包（见 cursor-themes 各主题）→ NAS tailnet 镜像自动跟进（`cursor-themes-mirror-sync.timer` 每 15 分钟从 GitHub Release 同步到 `static/` 并改写下载 URL，也可在 NAS 上手动 `systemctl --user start cursor-themes-mirror-sync.service`；脚本与部署单元见 [`tools/nas-mirror/`](tools/nas-mirror/README.md)）。

## 相关仓库

- 主题库（公开）：[Awenforever/cursor-themes](https://github.com/Awenforever/cursor-themes) —— `themes.json` + 各主题构建资产与发布包
- 旧仓库（已归档）：[Awenforever/jade-bunny-cursor-theme](https://github.com/Awenforever/jade-bunny-cursor-theme)

## Credits / 版权说明

- 光标替身「猫光标」的动画/骨骼/行为引擎来自 [cat-cursor](https://cat-cursor-xi.vercel.app)（作者 @bitan_builds），`companion/js/engine.js` 为原版 138 KB 引擎块，内嵌于 `JadeCursorCompanion.exe`。**仅限个人使用**；再次公开分发前需取得原作者授权或替换为自绘引擎。

## License

MIT（仅覆盖本项目自有代码；第三方引擎见上）
