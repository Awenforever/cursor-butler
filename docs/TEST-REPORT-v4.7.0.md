# 光标管家 v4.7.0（demo 候选）测试报告（替身库 + 设置解耦 + 提示配色 + 新玩具 + 小精灵）

测试机：valentines（Win11 x64，2560×1440@125%，交互会话 1）；本地渲染目检在 invictus（helper `--mode follow` 跟随模式，不隐藏光标、不改系统光标；125–150% DPI，窗口基准 518/587 px）。
候选产物（未发布 Release）：JadeCursorCompanion.exe 45,396,992 B `9b91e5b0…`、JadeCursorTray.exe 220,672 B（`src/dist` 需重新构建见 §7）、JadeCursorSetup.exe 151,040 B。
证据：`evidence-local/r9r-20261226/`（`run/png/` 本地帧渲染：`cat_mouse_ball.png`、`cat_paper_ball.png`、`cat_yarn_cat.png`、`fairy_fly_cat.png`、`fairy_idle_cat.png`、`fairy_cast_cat.png`、`fairy_cast2_cat.png`、`colorpicker.png`；`valentines/`：`p4_main_cat.png`、`p4_main_fairy_custom.png`、`p7_main_fairy.png`、`p7_store_installed.png`、`p7_store_applied.png`、`p7_remove_confirm.png`、`p7_store_removed.png`、`probe4.log`、`probe7.log`）。

## 1. 替身主题库（需求 1 / 2）
| 项 | 结果 |
|---|---|
| 主窗替身页入口 | ✅ 右上新增「替身库」按钮（`p4_main_cat.png`）；点击 → `ThemeStoreForm.ShowStore(1)` 直达「光标替身」分区 |
| 替身库拉取 | ✅ `companions.json` 三路并发（GitHub library Release / raw / NAS 镜像）；cursor-themes `main` @ `55fb0f8`，library Release 资产 `little-fairy-companion-v1.0.0.zip`（9,303 B `3dbf18a2…`）+ `companions.json`（898 B `c6db58a9…`）；NAS 镜像 `sync.py` 同步（`files=little-fairy-companion-v1.0.0.zip json=True`，URL 改写镜像） |
| [安装] | ✅ valentines 经 NAS 镜像：主题库弹窗 → 光标替身分区 → 点「安装」→ `%LOCALAPPDATA%\JadeCursor\Companions\little-fairy\fairy.js` 存在、注册表 `Companions\little-fairy` `Version=1.0.0 HintStyle=wand Main=fairy.js`（`probe7.log after-install`） |
| [应用] | ✅ 点「应用」→ `Active=little-fairy`、`Enabled=1`、新 helper pid 启动（小精灵 `fps 62.9 / 63.6`、WS 31.2 MB、`mode=replace holdsCursor=1`、日志 `cursor hidden (17/17 blank)`）；`Settings\little-fairy` 自动生成并继承通用键（`Mode,Scale,HotspotHint,HintColor,HintOutline,HintFill,Prop_toy,Prop_trail`）；`p7_store_applied.png` |
| 主窗列表 [应用] | ✅ 替身列表卡片去掉开关：非当前显示「应用」按钮、当前显示「使用中」（`p4_main_cat.png` / `p7_main_fairy.png`）；点击主窗列表「应用」切回猫光标（`Active=cat-cursor`、helper 重启 pid 34548、猫引擎事件 walk/run/sit/lieDown 正常） |
| [移除]（生效中） | ✅ 生效中替身仅显示「移除」→ `GlassDialog` 确认（`p7_remove_confirm.png` 525×209）→ 确认后 `Enabled=0 Active=""`、`fairy.js` 与目录/注册表/Settings 删除、helper 退出并 `cursor restored (17/17 roles @ 64px)`（`probe7.log after-enter`） |
| [更新] | ⚠️ 逻辑沿用「已装版本 < 商店版本显示更新按钮 → 复走安装流程（覆盖目录 + 注册表）+ RestartIfActive」，本次未构造更高版本做升级实测（安装/覆盖路径已由安装测试覆盖） |
| 交互验证限制 | valentines 自动锁屏导致物理鼠标注入失效；本次用交互任务 `--store` + 子控件 `SendMessage`（GlassTabs/GlassSegmented/CompanionList）与窗体 `PostMessage`（主题库自绘按钮）+ `PrintWindow` 完成（`UiProbe4/6/7`）；GlassButton 的 WM_LBUTTON* 在非激活窗体下不触发 Click 属 WinForms 行为，真实鼠标/解锁环境不受影响 |

## 2. 设置按当前方案解耦（需求 6）
| 项 | 结果 |
|---|---|
| 通用常驻 | ✅ 运行模式 / 大小 / 热点提示（关·自动·常开）/ 提示配色（默认·自定义·反差色）对两种替身均显示 |
| 专用绑定 | ✅ 猫光标生效时显示「玩具」（毛线球/小老鼠/纸团/无，`p4_main_cat.png`）；小精灵生效时显示「尾迹」（短/标准/长，`p7_main_fairy.png`）；其他外部替身无专用行 |
| 继承与存储 | ✅ 首次应用小精灵时 `Settings\little-fairy` 复制当前通用设置（Mode/Scale/Hint/HintColor/Outline/Fill）+ 自身默认 Prop_toy/Prop_trail；UI 只读写当前生效替身 |

## 3. 热点提示升级（需求 3 / 5）
| 项 | 结果 |
|---|---|
| 默认圆形光圈 | ✅ 改为红圈 `#FF3B30` + 白填充圆形光圈（r 5.8、描边 2.1、柔光），不做激光红点；本地帧 `cat_yarn_cat.png` |
| 自定义轮廓/填充 | ✅ 选「自定义」出现「轮廓」「填充」色块（`p4_main_fairy_custom.png`）；点击打开液态玻璃 HSV 取色器（SV 面板 + 色相条 + 12 预设色板 + 预览/hex，`colorpicker.png`，独立 harness 离屏截图验证）；本地帧 custom（青轮廓/奶油填充 `cat_mouse_cat.png`）与默认/对比色渲染正常 |
| 反差色方案 | ✅ 采样光标周围 12 点桌面背景（150 ms/位移 >3px 刷新）：暗底→白、亮底→黑边白芯、彩底→反色 + 黑/白描边；本地暗底帧 `cat_paper_cat.png` 显示白色光圈（`GetPixel` 在锁屏/熄屏时回退暗底） |
| 小精灵仙女棒 | ✅ 小精灵生效时热点改为仙女棒：星形端点落在光标热点 + 红白条纹棒身 + 蝴蝶结 + 小星点（`fairy_fly_cat.png` / `fairy_cast_cat.png`）；沿用同一套配色/反差色 |
| 3D 小鸟提示 | ⏸ 按用户指示暂缓 |

## 4. 猫的新玩具（需求 4）
| 项 | 结果 |
|---|---|
| 小老鼠 | ✅ 本地 follow 帧 dump `cat_mouse_ball.png`：灰鼠 + 粉耳 + 粉尾（沿 oA 尾链）+ 胡须/鼻/眼；每 1.6–4.0 s 猫在 280 px 内且静止时向远离猫方向窜逃；与毛线球共用拍击/带球/抓取/抛掷 |
| 纸团 | ✅ `cat_paper_ball.png`：不规则皱纸球 + 折痕线 + 软阴影（不画尾线） |
| 设置 | ✅ 玩具 4 档 毛线球/小老鼠/纸团/无（`Prop_toy=yarn|mouse|paper|none` 热生效；`toyFields` 前缀 `toy`，helper 兼容 `yarn`） |
| 限制 | 本次只在本地 follow 模式验证了渲染与引擎无异常；valentines 上未逐个鼠标拍击/拖拽小老鼠与纸团（交互代码路径与毛线球完全共用，毛线球交互已在 v4.6.1 验证） |

## 5. 小精灵 Little Fairy（需求 7）
| 项 | 结果 |
|---|---|
| 运行时 | ✅ 外部 JS 包（`companion.json` + `fairy.js` 31 KB，自包含 Canvas2D shim → `f32buf` 262144 floats）；Node 模拟 `next()` 返回 12 段 header（`state: fly/cast/idle`、`events: cast`、`draw=false → skip`）无异常 |
| 形象与动画 | ✅ 本地帧：`fairy_idle_cat.png`（尖耳、双对半透明翼、紫发小裙、星杖、眨眼/浮动）；`fairy_fly_cat.png`（飞行拖出流光/星屑粒子尾迹）；尾迹长度 短/标准/长（12/22/38 粒子） |
| 魔法释放 | ✅ 左键点击（`press('left')`，`--autocast` 触发）→ 仙女棒尖脉冲环 + 14–18 颗光点沿贝塞尔曲线（螺旋偏移）从热点飞向小精灵，路径留残影点列，到达爆裂星环 + 星屑（`fairy_cast_cat.png`、`fairy_cast2_cat.png`） |
| valentines 真机 | ✅ 经替身库安装并应用：helper `external:fairy.js`、窗口 587×587、`hintStyle=wand`、63 fps、WS 31.2 MB（比猫更轻）、replace 隐藏 17/17、移除后恢复 17/17 |

## 6. 未覆盖 / 已知限制
- 3D 小鸟提示未做（用户暂缓）；音效未接入。
- 提示配色「自定义」的取色器完整鼠标交互（拖动 SV/色相条）未在 valentines 实测（锁屏），仅独立 harness 截图与代码走查；本地帧验证了传入颜色渲染。
- 小精灵 50%/150%/200% 缩放与多显示器混合 DPI 未测；小精灵窗口按 340 基准（100%@125% = 587 px）。
- 替身库「更新」按钮流程未构造版本号升级实测；卸载向导/锁屏挂起等沿用 v4.6.1 结论。
- 未发布 cursor-butler GitHub Release / latest.json 仍为 v4.6.1（demo 候选：本批代码已推 main，待用户验收后决定是否发版）。

## 8. 迭代 2（2026-12-26 15:00 +0800）：UI 重构 + 小精灵 v1.1.0 立绘图集 + 热点样式

| 项 | 结果 |
|---|---|
| 主窗布局重构 | ✅ 两页统一：顶部当前卡片（真实 Logo：内置猫光标用引擎渲染嵌入 `cat_logo.png`，外部替身读包内 `preview.png`）→ 玻璃设置卡（`GlassCard`，子控件背景含卡片玻璃，消除深色块）→ 列表标题行（`自检/主题库(替身库)/检查更新` 两页对齐）→ 卡片列表（带 Logo）→ 底部总开关 + 向导；截图 `p13_theme.png`、`p13_main_fairy.png` |
| 替身列表交互 | ✅ 列表卡片 Logo + 「应用/使用中」；点击卡片弹出交互预览窗 `CompanionPreviewForm`（800×650）：helper `--preview` 在 740×440 舞台实时运行（猫：`p11_preview.png`；小精灵 v1.1.0：`p13_preview_fairy.png`，预览日志 `kind=external:...fairy.js win=740x440`，打开时 helper=2、关闭后=1） |
| 小精灵 N2 立绘 | ✅ Gemini 生成正常比例星夜长裙精灵少女（front/side/back + 4 对角补充）；Matte + 7 方向图集 `fairy_atlas.png`（1820×260，7 帧 260×260）；helper opcode 12 双线性精灵合成；`fairy.js` 按朝向切帧 + 尾迹/魔法；本地帧 `run2/fairy_star_cat.png`、`fairy_cast_cat.png` |
| 替身库「更新」实测 | ✅ valentines：已装 v1.0.0 → 替身库显示「更新」→ 点击更新经 NAS 镜像安装 v1.1.0（`Version=1.1.0`、`fairy.js`、`fairy_atlas.png`、`preview.png` 到位，`p12_store_update_avail.png`/`p12_store_updated.png`）→ 应用（Active=little-fairy，helper 63.1 fps / WS 33.3 MB，`p12_store_applied.png`）；cursor-themes `c5734e1` + library 资产 `d845b5f0…`（457,572 B）+ NAS 同步 |
| 热点样式 | ✅ `HintShape` 设置 + `GlassHintStyleForm`（9 样式：圆环 / 星芒彗尾 A-D / 仙女棒 A-D，`hint_dialog.png`）；helper 内嵌 8 张切片；本地帧验证 `star-a`（冰蓝彗尾）与 `wand-d`（冰蓝棱镜仙女棒）：`run2/fairy_star_cat.png`、`run2/fairy_cast_cat.png`；默认猫=圆环、小精灵=`wand-d` |
| 限制 | 精灵样式为原画配色（轮廓/填充自定义色目前仅作用于圆环）；valentines 锁屏无法真鼠标点开样式窗（用独立 harness 截图验证）；图集为 7 方向（缺正前 0° 帧，Gemini 补充图与首图左上重复）；`p12_theme.png` 因未先开主窗缺失，已用 `p13_theme.png` 替代 |

## 7. 交付与最终态（2026-12-26 10:25 +0800）
- cursor-butler `main` @ `89f8ded`（v4.7.0 demo 源码与文档；本报告回填另提）；候选产物：`JadeCursorCompanion.exe` 45,396,992 B `9b91e5b0…`、`JadeCursorTray.exe` 220,672 B `e5aafc9c…`、`JadeCursorSetup.exe` 151,040 B `8c49c299…`。**未创建 GitHub Release**，`latest.json` 保持 v4.6.1。
- cursor-themes `main` @ `55fb0f8`（`companions/little-fairy/{companion.json,fairy.js}`、`companions.json` 898 B `c6db58a9…`；library Release 资产 `little-fairy-companion-v1.0.0.zip` 9,303 B `3dbf18a2…` + `companions.json`，digest 一致；NAS 镜像 `sync.py` 同步完成，镜像 URL 改写）。
- valentines 最终态：Tray/Setup/Companion v4.7.0 候选已部署；小精灵已预装（`%LOCALAPPDATA%\JadeCursor\Companions\little-fairy\{companion.json,fairy.js}` + `Companions\little-fairy` 注册表，可在主窗/替身库直接看到并「应用」）；替身 Enabled=0、Active=cat-cursor、设置复位 replace/100/auto/default/`#FF3B30`/`#FFFFFF`/yarn/normal；`--self-check` 交互会话 **17/17 ok**（10:25:11）；JadeCursorTray pid 28608 运行中；cc-* 测试任务与 `C:\Users\king\cc-test` 已清理；ustc-wmw 未触碰。
