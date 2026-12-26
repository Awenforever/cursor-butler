# 光标管家 v4.8 任务清单（residual + 2026-12-26 反馈 8 项）

> 状态图例：[x] 完成 / [~] 部分/受环境限制 / [ ] 待办
> 视觉规范：human-craft-ui v5.0（已安装至 `C:\Users\king_\.qoder-cn\skills\human-craft-ui\`）——工具类界面取 `T8 极净发丝线工具台`：4/8/12/16/24 间距节奏、常规字号 ≥ 12px、对比度 ≥ 4.5:1、零 Emoji 功能图标、点击热区尽量 ≥ 44px。

## A. UI / 视觉重构（反馈 1–5、8）

- [x] A1 `human-craft-ui` 安装 + 参考图吸收记录（3 条视觉/交互决策）
- [x] A2 主窗垂直栅格统一：顶栏 / Hero(64..164) / 设置卡(176..328) / 列表头(342..376) / 列表(384..600) / 底栏(612..652)，两页按钮与设置卡间距 14，底部留白 28 取代 62
- [x] A3 主题页：标题「光标方案与主题」→「主题」；SchemeList 动态列宽 `(W-14-(cols-1)*8)/cols` 填满容器，滚动条 14px 槽
- [x] A4 主题卡片信息重排：CardH=104、标题 11.5pt、标签 9pt、按钮 58×30 / 9.5pt 独立成行，Logo 56 + 文本列 x+80
- [x] A5 删除「自动守护」按钮（主窗 + 快捷面板 + 安装向导）；`UiGuard` 恒 true，`GuardTick` / `OnSessionEvent` 不再检查 Guard 键
- [x] A6 替身页：内置名称「猫光标」→「猫」；删除「运行中」下「替换光标」副标题；页签/列表标题/替身库页签「光标替身」→「替身」
- [x] A7 替身设置 3 行 2 列栅格（标签列 24/448，控件列 112/536）；列表行 96 高、Logo 64、标题 12.5pt、摘要 9.5pt、按钮 88×38；可滚动
- [x] A8 `GlassToggle` 开关紧随文本后 10px；「启用光标替身」与「登录时自动启动」不再远隔
- [x] A9 视觉验证：valentines 真机截图 `p15_theme.png` / `p15_companion.png` / `p15_preview.png` / `p15_store_theme.png` / `p16_flyout.png` / `p16_store_companion.png`；热点样式窗 harness `hint_dialog.png`；全 UI 字阶统一（GlassLog 9.2、Dialog 10.5/14、Store 9.2–11.5、Preview 9.5–14.5、Setup notes 9.2）

## B. 行为 / 设置（反馈 6）

- [x] B1 热点提示仅「关 / 开」两态：默认开；旧 `auto/always` 迁移为开、`off` 保持关；UI/CLI/注册表/helper 同步（`HotspotHint = on|off`，兼容旧值读取）
- [x] B2 热点提示开启后与运行模式解耦：`hint_on = settings.hint != "off"`，replace/follow 均显示并覆盖鼠标主题；本地 follow 帧 `hint-view/out/state_fly.png` 可见仙女棒提示
- [x] B3 回归：on/off 本地帧差异 18,285 像素；valentines 状态 `hint=on mode=follow holdsCursor=0`

## C. 小精灵质量重做（反馈 7）

- [x] C1 差距分析：猫=原版 138KB `engine.js`（CatRig 2.5D 骨架 + 15+ clips + 弹簧物理）；旧小精灵=7 帧静态图集 + 简单弹簧 → 改为同构的程序化 2.5D 骨架 + 动作控制器（`fairy.js` 1667 行 / 92 KB）
- [x] C2 小精灵动画体系：3D 投影 yaw（0 正前 / ±90 侧 / 180 背）、4 翼独立拍动、发丝/侧发/裙摆缎带/魔杖飘带 Verlet 物理、11 态（idle/fly/cast/twinkle/twirl/dizzy/grabbed/tossed/rest/sleep/wake）、渐变羽化翅膀/星夜高定裙/渐变虹膜/尖耳/星发饰/耳坠/魔杖新月星；helper 新增线性/径向渐变光栅 opcode 13–16
- [x] C3 逐帧全动画与交互视觉验证：helper `--sim fairy --dump-frames` 19.7s / 187 帧 / 阶段 10 态 + 复测 214 帧 / 11 态（含 dizzy/sleep）；contact sheet `fairy-run5/sheets/sheet_00..13.png` + `state_*.png`；状态机 headless 断言 11 态全覆盖、op 峰值 15,470 floats < 524,288
- [x] C4 小精灵 v2.0.0 包：`little-fairy-companion-v2.0.0.zip` 106,364 B sha256 `1c58d640…` 已上传 cursor-themes `library` Release、companions.json（889 B `aab41bb7…`）、NAS 镜像同步（dist + 改写镜像 URL）

## D. 已知 residual

- [~] R11 真实锁屏/解锁与全屏独占游戏挂起未实机覆盖（WTS 已实现，需人工验收）
- [~] R12 多显示器混合 DPI / UWP 全屏未测
- [~] R13 卸载向导破坏性回归未做
- [ ] R14 空闲 CPU 优化：状态分档降帧（sleep 8fps / sit 15 / idle 30 / active 60）；当前 helper 仅 sleep 隔帧（小精灵 sleep 30fps / 43MB），猫 sleep 仍约 23.6% 单核
- [~] R15 engine.js 版权：原版 cat-cursor 引擎仅限个人使用，已按用户拍板公开发布 v4.6.0；无书面授权，遇异议需撤包/替换
- [~] R16 玩具：毛线球仅 100% 缩放实测；挂起瞬间球窗可见性未单独采样；音效未接入；小老鼠/纸团未在 valentines 逐个鼠标实测
- [~] R17 发布与验证欠账：v4.8.0 已发 GitHub Release（id 498259802、latest.json 4.8.0、NAS 镜像同步、valentines 部署+自升级实测 17/17 ok）；小精灵 50%/200% 本地缩放仿真出帧通过（scale50/scale200）；其余：取色器/热点样式窗仅 harness 验证（样式图未嵌资源不显示）；小精灵 50%/200% 缩放与多屏未实测；3D 小鸟暂缓
- [~] R18 主窗以外 UI：ThemeStoreForm/ThemeDetailForm/PreviewForm/HintStyleForm/GlassDialog/Setup 已完成字阶与对齐统一，但 ThemeDetailForm 未在真机单独截图；预览窗 topmost 不可拖动
- [~] R20 小精灵 v4.0.0 已实现肢体级分件形变（opcode 18：权杖手臂绕肩抬臂/垂手/双腿踢蹬，见 TEST-REPORT §6）；头部/躯干/独立裙片仍为整图形变，未做完全切割分件；真鼠标逐动作体验待人工
- [~] R19 新残余：星芒/仙女棒热点 sprite 仍为原画配色（custom 仅圆环生效）；预览窗 stage 为 helper 独立分层窗口，PrintWindow 截不到 stage 内容（已用 helper=2→1 与日志佐证运行）；valentines 上小精灵 2.0.0 实机拖拽/点击/滚轮逐帧录屏仅用本地 `--sim` 验证，真鼠标逐动作待人工体验

## E. 交付收尾

- [x] E1 构建 Companion 45,784,576 B `87d993a6…` / Tray 452,096 B `7c18eb30…` / Setup 151,552 B `6430711f…`（v4.8.0）
- [x] E2 docs：CHANGELOG、README、COMPANION-SPEC、TEST-REPORT-v4.8.0
- [x] E3 valentines 部署最终 4.8.0 exe + 截图 + `--self-check` 17/17 ok（16:30:07，小精灵 2.0.0 运行中 follow/hint=on/63fps/WS 43MB）+ cc-* 任务（含旧 cc-probe10/11）与 `C:\Users\king\cc-test` 已清理；ustc-wmw 未触碰
- [x] E4 cursor-themes `main` @ `3f5df74`、library Release 资产校验通过、NAS 同步
- [x] E5 CollabCenter 记账（PROJECT → LOG append-only，R9u）

## 参考图吸收记录（human-craft-ui Step 1 门禁）

- 参考：现有真机截图 `evidence-local/r9s-20261226/p13_theme.png`、`p13_main_fairy.png`（1.25× 缩放）逐像素核对；工具类界面取 `T8 极净发丝线工具台`。
- 看图提炼：
  1. 旧版按钮行与设置卡仅余 ~2 逻辑像素、与卡片阴影粘连；底部 62px 死空白 —— 改为统一 24px 外边距 + 12/16px 模块间距，列表吃掉剩余高度。
  2. 旧版主题卡片 3 列固定 264px，右侧 52px 空带；字 8–9.4pt —— 改为动态列宽填满、CardH=104、标题 11.5pt、标签 9pt+、按钮 30px 高独立成行。
  3. 旧版替身设置随意摆位、页脚开关距文字 ~200px —— 改为 3 行 2 列栅格与开关紧随文本（10px 间距）。


## F. PawCursor 开源猫引入与对比（2026-12-26 第二轮需求）

- [x] F1 审计 PawCursor（github.com/miniongk/PawCursor，MIT，v1.5.4）：源码 420KB/7,959 行、12 花色、16 动作、11 wav、Studio/5 语言/逗猫指针/截图隐身；git 历史 5c14d85 曾含原版 Animation.js 7,832 行，5889129 起纯 C# 3D 自研；检索收费版：Bitan 原版 Cat Cursor 官网 $5 买断（禁未授权复制转售），Steam「Cat Cursor by Travellin Cats」为同名不同产品（猫爪指针，¥15/DLC）
- [x] F2 对比文档 `docs/PAWCURSOR-COMPARISON.md`：原版 vs 我们复刻 vs PawCursor 逐项（画风/顺滑/动作/猫数/音效/系统集成/体积/许可）+ 结论 + 可学习优点清单
- [x] F3 引入 `paw-companion/`（PawCursor 1.5.4 MIT 源码 + sounds + LICENSE + build.ps1）；`src/Desktop.cs` 增加 `--companion --coat N --scale P --sound 0|1 --yarn 0|1 --reg-id --owner-pid --status --log` 伴生模式（status.txt、400ms 注册表热更新、owner watchdog、关闭 tray/Studio/热键/逗猫指针/截图隐身）；编译 `JadeCursorPaw.exe` 817,152 B；`build.ps1 -Test` PASS
- [x] F4 cursor-butler 接入 12 花色：`paw-black/orange/white/calico/silver-tabby/mackerel/siamese/tuxedo/ragdoll/blue/golden/silver`（黑猫/橘猫/白猫·灰心/三花/美短·银虎斑/狸花/暹罗猫/奶牛猫/布偶猫/英短蓝猫/金渐层/银渐层），PawSound/PawYarn 设置，StartActive 启 JadeCursorPaw.exe，AvailableFor，Remove 保护；列表顺序 猫→已装替身→12 只 3D 猫；蓝色「3D」chip + 12 张内嵌 192px logo；Paw 设置两行（声音/毛线球/大小）；预览窗静态页（跳过 helper 预览）；CLI `--companion-use <id>`（经托盘消息，owner-pid 正确）与 `--companion-setting sound/yarn`
- [x] F5 valentines 真机验证：14 项列表、预览、应用 paw-black、热更新 scale 140→100 / sound off→on / yarn off→on、切回小精灵（JadeCursorCompanion 63.5fps follow hint=on）、paw-orange（coat=1）、paw-siamese（coat=6）、最终 paw-orange 55–61fps WS 41–46MB、`--self-check 17/17 ok`；证据 `evidence-local/r9v-20261226/valentines-paw/`（`p_paw_list_top/mid/end`、`p_paw_preview`、`p_paw_applied`、`p_paw_top2/mid2`、deploy*.log、probe*.log）
- [ ] F6 后续吸收：内置猫音效（R16）、小精灵分件/肢体动画（R20）、内置猫橘色花色开放（依赖 R15）、3D 猫独立 Studio 模式（可选）


## G. 小精灵 v4.0.0（肢体级分件形变，2026-12-26）

- [x] G1 helper opcode 18 `warped sprite + limb parts`：软边椭圆 puppet-warp（cu,cv,ru,rv,pu,pv,ang,du,dv ×≤4，falloff 0.55）叠加 opcode 17 基础形变；cargo release 45,797,376 B；opcode 17 兼容
- [x] G2 `fairy.js` v4.0.0：`sink.warpParts` + `buildLimbs(idx)`（权杖手臂绕肩抬臂/垂手摆动/双腿踢蹬，按 11 态给幅度），施法光点随抬臂偏移；N2 原画/7 视角/眨眼/11 态与特效全部保留
- [x] G3 逐帧验证：`evidence-local/r9v-20261226/fairy-v4/sim1/` 218 帧 / 11 态（cast 14, dizzy 15, fly 48, grabbed 10, idle 47, rest 13, sleep 15, tossed 11, twinkle 7, twirl 26, wake 12）；对比 v3 baseline `sim_base/`：每态 changedPx 4,256–21,640、avgDelta 0.70–7.16/255；`compare_cast/grabbed/fly/twirl.png` 并排目检无撕裂
- [x] G4 发布：`little-fairy-companion-v4.0.0.zip` 465,581 B sha256 `1b0b2803…`；Release asset 945593153 digest 校验通过；`companions.json` 888 B `260d724d…`（asset 945594242）；旧 v3 zip/v2 companions asset 已删除；NAS 镜像已同步：sync.py 因 GitHub TLS EOF 失败 → ssh 直传 v4 zip + 重写本地 URL 的 companions.json（sha256 校验一致、18090 HTTP 200、移除 v3 zip），R21 closed
- [x] G5 valentines：helper 45,797,376 B 部署；切 little-fairy v4 → pid 24048 engineJs=64968B 62fps fly WS34MB self-check 17/17 ok；切回 paw-orange → pid 25904 coat=1 sit 44fps WS43MB self-check 17/17 ok


## H. v4.8.0 正式发布与自升级（2026-12-26）

- [x] H1 自升级/安装/卸载/NAS 镜像链路支持 `JadeCursorPaw.exe`（`paw_url/paw_sha256`）；提交 `176d036`
- [x] H2 GitHub Release v4.8.0（id 498259802）：Setup `94b2e416…` / Tray `5ac22675…` / Companion `3fea40c5…` / Paw `68d3e96e…` / latest.json `472c3749…` digest 校验一致；`releases/latest` = v4.8.0
- [x] H3 NAS cursor-butler 镜像手动同步 v4.8.0（4 exe + 镜像 URL latest.json）；18090 HTTP 200 校验
- [x] H4 valentines 部署 Release 4 exe + `--check-update 4.8.0/4.8.0 newer=False` + 自升级实测（保留 Paw、重启托盘拉起 paw-orange）+ `--self-check 17/17 ok`；任务/暂存目录已清


## I. 小精灵 v4.1.0 + 替身库内置 3D 猫（2026-12-26）

- [x] I1 小精灵 v4.1.0 头部分件（绕颈点头/歪头/惊讶/垂头，闭眼遮罩同步）；本地 sim2 212 帧/11 态 sheets2 目检通过
- [x] I2 发布 v4.1.0 zip 465,917 B `2d7614e9…` + companions.json 4,793 B `44959ffa…` + NAS 镜像同步（移除 v4.0.0 zip）+ valentines 部署运行（engineJs=66342B, 59fps, 17/17 ok）
- [x] I3 替身库登记 12 只内置 PawCursor 3D 猫（`paw-*` builtin）；cursor-themes `2ee6a87`；NAS/GitHub 同步

## J. v4.9.0 小精灵 v5.0.0 真·分层切图（2026-12-26）

- [x] J1 N2 7 帧重建部件图集 `fairy_parts.png`（1820×1820，7 视角 × 7 图层：wingL/wingR/legL/legR/freeArm/staffArm/base；肤色凸包四肢、多边形+胶囊权杖、外翼多边形、底图补洞）；单帧 mask/layer 目检
- [x] J2 `fairy.js` v5.0.0 分层渲染（`drawN2RigFrame`/`drawPart`/`buildRigPose`，opcode 12，关节 pivot 旋转；11 态真实动作；保留 7 视角/眨眼/特效）
- [x] J3 helper `blit_atlas` 去整图拷贝，分层渲染 10→30–37 fps（仿真）/ 63.2 fps（valentines 真机）
- [x] J4 逐帧验证 `fairy-v5/sim5e` 240 帧采样 / 11 态（helper 1054 帧/28s），0 JS 异常；`sheets5e` 15 sheet + 11 state + 关键帧目检
- [x] J5 发布 cursor-butler v4.9.0（Release id 498478568，5 资产 digest 校验）+ cursor-themes `little-fairy-companion-v5.0.0.zip`（497,255 B `3791ac38…`）+ companions.json 4,825 B `70527b36…` + NAS 两仓镜像手动同步（18090 HTTP 200）+ valentines 升级/running/17/17 ok

## K. v5.0.0 小精灵 v6.0.0 真 3D 网格骨架（2026-12-26）

- [x] K1 helper opcode 20：Z-buffer 3D 三角形光栅（逐像素重心插值/Gouraud/straight-over；bit0 清 Z、bit1 写 Z；alpha 排序后不写 Z）；Companion 45,798,912 B `33826daa…`
- [x] K2 `fairy.js` v6.0.0（104,640 B）程序化 3D 模型约 3000 三角面：头/发/耳/3D 五官/胸衣/多层裙摆/四肢 IK/4 翼/月牙权杖/星饰/软影；360° 相机 yaw/pitch/roll；11 态 3D 姿态 + 眨眼闭眼 + 全部既有 2D 特效
- [x] K3 逐帧验证 `fairy-v6/sim6full`：28s/1566 帧（56 fps），161 采样帧 / 11 态，`sheets6` 11 sheet + state 图，0 JS 异常
- [x] K4 发布 cursor-butler v5.0.0（Release 498576837，5 资产 digest 校验）+ cursor-themes v6.0.0 zip 216,525 B `69dbfe84…` + companions.json 4,819 B `90cbcb15…` + NAS 两仓镜像手动同步 + valentines 升级运行（engineJs=104640B、32 fps sleep、WS 54.6 MB、17/17 ok）


## L. v5.1.0 小精灵 v6.1.0 N2 真 3D 贴图版（2026-12-27）

- [x] L1 helper opcode 21 纹理 3D 网格 Z-buffer（atlas 双线性采样/顶点色调/alpha 写 Z 规则）；opcode 20/21 重写增量重心扫描线光栅；Companion 45,806,592 B `2670eaa8…`
- [x] L2 图集 `BuildTexAtlas` 重建：face/lid（粗睫毛闭眼弧）/wing/dress（300×320 星夜渐变+星尘+褶皱+银边）/hair（128×256 丝滑发丝渐变）
- [x] L3 `fairy.js` v6.1.0（117,827 B）：贴图脸壳+rim 收拢入发帽、闭眼眼睑（sleep/rest/眨眼）、星夜渐变裙+淡紫内衬+银边、胸衣暗纹+银饰花边、薰衣草袖带、发丝贴图长卷发 S 形摆动、耳/耳坠外移、裙星锐化；修复 `TN` 跨帧累积导致脸部僵直/闭眼失效与 3× 冗余光栅
- [x] L4 逐帧验证 `fairy-v6/sim10full`（28s / 1533 帧 / 54.7 fps / 162 采样帧 / 11 态）+ `sheets10` + 闭眼睡眠/转身侧脸 zoom + `compare_n2_vs_v61.png` 并排目检，0 JS 异常
- [x] L5 发布 cursor-butler v5.1.0（Release 498638929，5 资产 digest 校验）+ cursor-themes `5ab5aba`（v6.1.0 zip 1,064,641 B `087ee273…` + companions.json 4,837 B `7deeb5a2…`）+ NAS 两仓镜像手动同步（补齐 Paw）+ valentines 升级运行/17/17 ok/清理


## M. 小精灵 v7.0.0 猫同款矢量轮廓/填充重画版（2026-12-27）

- [x] M1 新绘制层 `part3_vector.js`（约 830 行）：姿势骨架（呼吸/重心/头歪/IK 双臂双腿/4 翼/大眼表情/clamp）+ 贝塞尔轮廓/渐变/描边重画全部部件，复用 helper tiny-skia 矢量管线（helper 零改动、零图集）
- [x] M2 细节：银蓝卷发（后发体积+刘海分缕高光+呆毛+侧发锁）、精灵耳+弹簧耳坠、大眼渐变虹膜/双高光/睫毛/眉/腮红/嘴、心形领胸衣与银饰、星夜渐变 high-low 开衩裙（褶皱/双层银边/内衬/21 星）、双腿 IK+绷脚尖+脚链、袖带+手镯+手指、月牙权杖（弧月/四芒星/宝石/蝴蝶结/飘带）、4 片半透明翼（翼脉+星点）
- [x] M3 灵动：10 条 Verlet 弹簧链（发 4+侧 2+裙尾 2+权杖飘带 2）、挤压拉伸弹簧、随机眨眼+连眨、耳抖、呆毛、眼神追鼠标、8 种 idle 随机小动作、11 态表情、伪 3D 转体（横向压缩+背面后脑勺）、睡眠持杖收拢
- [x] M4 ustc-wmw 逐帧验证（新规则：测试只在 ustc-wmw，valentines/invictus 焦点零抢占；`C:\Users\Administrator\cc-sim` 暂存）：28s 1700 帧 60.7 fps、WS 43.6 MB、11 态 148 采样帧、0 JS 异常；twirl 抽帧正/背面切换确认；zip 独立解包 63.6 fps / 30.9 MB
- [x] M5 发布 cursor-themes `48cd9c7`：`little-fairy-companion-v7.0.0.zip` 181,517 B `83c8f581…`（asset 948734820）+ `companions.json` 4,887 B `f826d9a2…`（asset 948735789），删旧 v6.1.0 zip/companions asset，删 `fairy_tex.png`；NAS 镜像同步校验（18090 HTTP 200）
- [x] M6 ustc-wmw 真机桌面部署与 17/17 自检（2026-12-27：以交互会话计划任务升级 Tray/Setup/Companion/Paw 至 5.1.0 + 安装并应用 little-fairy v7.0.0；`engineJs=103560B`、follow / hint=on / sleep、32 fps / WS 36–41 MB、`--check-update latest=5.1.0 current=5.1.0 newer=False`、`--self-check 17/17 ok`、`InstalledVersion=5.1.0`、注册表 `Companions\little-fairy Version=7.0.0`；临时任务 `cc-v7deploy` 与 `cc-sim`/`cc-cat`/`cc-v7deploy` 已清）
