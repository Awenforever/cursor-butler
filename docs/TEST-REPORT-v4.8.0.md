# 光标管家 v4.8.0（已发布）测试报告

测试机：valentines（Win11 x64，2560×1440@125%，交互会话 1）；本地帧渲染与逐帧验证在 invictus（helper `--mode follow` / `--sim fairy`，不隐藏光标、不改系统光标）。
发布产物（GitHub Release v4.8.0，id `498259802`；latest.json v4.8.0）：`JadeCursorCompanion.exe` 45,784,576 B `87d993a6…`、`JadeCursorTray.exe` 452,096 B `7c18eb30…`、`JadeCursorSetup.exe` 151,552 B `6430711f…`。
证据：`evidence-local/r9u-20261226/`（`valentines15/`、`valentines16/`、`preview/hint_dialog.png`、`fairy-run5/`、`hint-on/`、`hint-view/`、`little-fairy-companion-v2.0.0.zip`）。

## 1. UI 重构与视觉验证（反馈 1–5、8）

| 项 | 结果 |
|---|---|
| human-craft-ui 技能 | ✅ 已安装到 `C:\Users\king_\.qoder-cn\skills\human-craft-ui\`（a1271981054/human-craft-ui v5.0.1，SKILL.md + 12 份 references + audit_ui_craft.py）；以 T8 极净发丝线工具台约束：4/8/12/16/24 间距、正文 ≥9pt/12px、无 Emoji 图标。 |
| 两页主窗真机截图 | ✅ `valentines15/p15_theme.png` / `p15_companion.png`（1125×850 @1.25）：Hero(64..164) → 设置卡(176..328) → 列表头按钮(342..376，间距 14) → 列表(384..600) → 底栏(612..652)，底部留白 28（原 62）不再压按钮/不再残留大空白；主题卡片 3 列动态列宽填满，右侧仅 14px 滚动条槽；卡片标题 11.5pt/标签 9pt/按钮 58×30 独立成行；替身设置 3 行 2 列栅格（标签 x=24/448，控件 x=112/536）；列表行 96 高、Logo 64；开关紧随文字（10px）。 |
| 文案/开关精简 | ✅ 主题页标题「主题」、替身页页签/标题「替身」、替身库页签「替身」；内置替身名称「猫」；删除 hero「替换光标」副标题（hero 尾部只保留 `idle · 63 fps · 42 MB`）；删除「自动守护」开关（主窗/快捷面板/安装向导），`UiGuard` 恒 true、GuardTick/OnSessionEvent 恒执行；`p16_flyout.png` 快捷面板 425×402 布局均衡无守护开关。 |
| 主题库/详情/预览/热点样式/向导字阶 | ✅ 主题库真机 `p15_store_theme.png` / `p16_store_companion.png`（标题 11.5/正文 9.2/按钮 9.5，内置猫显示「猫」+ 使用中 v2.0.0）；交互预览窗 `p15_preview.png` 800×680 头部 14.5/摘要 9.5/底栏按钮 38 高；热点样式窗 harness `preview/hint_dialog.png`（标题 14.5/标签 9.2/按钮 38 高；harness 未嵌资源故格子图为空，真机 exe 内嵌 8 张切片）；GlassLog 9.2、GlassDialog 标题 14/正文 10.5、Setup notes 9.2。 |
| 预览窗实测 | ✅ `p15_preview`：点击替身列表第二行 → 弹出 800×680 预览窗，helper 进程 2（原 1 + 预览 1），关闭后回落 1；PrintWindow 截不到 helper 独立分层窗口的舞台内容（旧限制），但 helper 日志确认 `kind=external:fairy.js win=...` 实时渲染。 |

## 2. 热点提示两态（反馈 6）

| 项 | 结果 |
|---|---|
| 设置模型/迁移 | ✅ `HotspotHint = on|off`（默认 on）；旧 `auto/always → on`、`off → off`；C# `Companion.ReadSettings/SaveSettings`、helper `read_reg_settings`、CLI `--companion-setting hint=on|off`（兼容旧值）、UI「关 / 开」两段同步。 |
| 开启即覆盖鼠标主题 | ✅ helper 判定改为 `hint_on = settings.hint != "off"`（与 Mode 解耦）。本地 follow 模式 1200ms 帧 `hint-view/out/state_fly.png`：鼠标主题仍显示 + 快捷热点（小精灵 `wand-d` 仙女棒）绘制在指针热点上；同参数 `--hint off` 帧不含提示（两帧差异 18,285 像素，bbox 46..294）。 |
| valentines | ✅ 状态文件 `mode=follow hint=on holdsCursor=0`；`self-check` 日志 `companion: little-fairy enabled=1 running=1 holdsCursor=0 (运行中 · follow · sleep · 32 fps · 43 MB)` + 17 槽光标 **17/17 ok**（16:18:41）。 |

## 3. 小精灵（反馈 7）

> **v3.0.0 更正（2026-12-26 16:57 +0800）**：用户指出 v2.0.0 手绘矢量形象不是其指定的 N2 原画；已恢复 N2 原画 7 方向立绘（`fairy_atlas.png`）+ helper opcode 17 形变渲染（翼拍打/收拢、发丝裙摆摆动、弯曲）+ 7 视角无缝切换/交叉淡化 + 眨眼/闭眼，保留 11 态控制器；本地 `n2-run4/` 199 帧 / 11 态逐帧验证（`state_sleep.png` 闭眼 + 星云，`state_twinkle.png`、`state_cast.png`、`state_twirl.png`）；发布 `little-fairy-companion-v3.0.0.zip`（465,016 B `09db3c9c…`）+ companions.json 3.0.0 + NAS 同步；valentines helper 45,790,208 B `591979cd…` 运行 N2 v3.0.0（pid 37356 / follow / hint=on / WS 36.1 MB / 130+ fps? 日志引擎 external:fairy.js engineJs=61079B）。以下 v2.0.0 记录保留为历史（形象已废弃）。


| 项 | 结果 |
|---|---|
| 架构升级（解释「为什么差这么多」） | 旧版为 7 帧静态 Gemini 图集（`fairy_atlas.png`）+ 简单弹簧跟随；猫是原版 138KB `engine.js` 的 2.5D 骨架 + 15+ 动作 clip + 弹簧物理状态机。v2.0.0 将 `fairy.js` 重写为同构架构：3D 投影 yaw（0 正前/±90 侧/180 背）、4 翼独立拍动、发丝/侧发/裙摆缎带/魔杖飘带 Verlet 链、11 态动作控制器；helper 新增渐变光栅 opcode 13–16（线性/径向填充与描边）。 |
| 形态与细节 | ✅ 渐变羽化四翼 + 萤脉/星点；虹膜渐变 + 高光/睫毛/眉；尖耳/星发饰/耳坠/项圈星坠；星夜高定裙（2 层 10 片摆片、高-low 前短后长露腿、星座连线/星点/银边）、银腰封、露肩纱袖、脚链星饰；新月星芒魔杖 + 蝴蝶结双飘带。 |
| 11 态逐帧验证（本地确定性 19.7s） | ✅ helper `--sim fairy --dump-frames --dump-interval 85`：`fairy-run5/` 214 帧 / 14 张 contact sheet / 11 态全部捕获：`cast 14, dizzy 14, fly 50, grabbed 10, idle 42, rest 14, sleep 15, tossed 10, twinkle 6, twirl 27, wake 12`；`sheets/state_*.png` 单态关键帧：施法光点路径 + 落点星环；滚轮旋转 360° 连续多圈 + 眩晕星环；拖拽正面惊讶 + 摆腿；抛落后恢复飞行；星云小睡（闭眼/云朵/星屑/Zzz）→ 唤醒伸展（清 Z）。 |
| 交互与无缝性 | ✅ 朝向 yaw 连续（最短角插值 + 旋转叠加），飞行头部保持前向不穿背；状态切换用姿态标量指数平滑；拖拽瞬间清除旋涡角速度并面向镜头；头部注视 + 眼睛追踪指针 + 眨眼；逐帧 `next()` 无异常、op 峰值 15,470 floats（buffer 524,288）；sleep 隔帧 30fps（helper 验证 30.1fps / WS 43 MB / 私有 36MB）。 |
| 发版 | ✅ `little-fairy-companion-v2.0.0.zip` 106,364 B sha256 `1c58d640970c9fbea19f2167c926b3ee4a2f13efa5209068b8a2cc0dc4289782` 上传 cursor-themes `library` Release（API 校验 digest 一致）；`companions.json` 889 B sha256 `aab41bb7…` 已替换；NAS 镜像同步 `static/cursor-themes/companions.json` + `dist/little-fairy-companion-v2.0.0.zip`（镜像 URL 改写）；cursor-themes `main` @ `3f5df74`。 |
| valentines 实机 | ✅ 安装 2.0.0：`fairy.js` 92,846 B、`preview.png`、`companion.json`；helper `kind=external:...fairy.js engineJs=92846B win=489x489`，`follow / hint=on / sleep 30fps / WS 43MB`；主窗 hero 小精灵 v2.0.0 运行中 `idle · 63 fps · 42 MB`（`p15_companion.png`）；替身库页显示 使用中 · v2.0.0（`p16_store_companion.png`）。 |
| 限制 | valentines 自动锁屏，无法用物理鼠标在桌面逐动作体验；逐帧交互通过本地 `--sim fairy` 确定性驱动 + 截图逐帧目检完成；真实预览窗舞台 PrintWindow 不可见（分层窗口）。 |

## 4. 已知 residual（未覆盖/待人工）

- 最终态（2026-12-26 16:30 +0800）：valentines 部署 4.8.0 候选（Tray pid 35888 / Companion pid 38492），小精灵 v2.0.0 Active（follow / hint=on / 63 fps / WS 43 MB），`--self-check` 17/17 ok；cc-ui2/cc-ui3/cc-p16/cc-final/cc-probe10/cc-probe11 与 `C:Userskingcc-test` 已清理；ustc-wmw 未触碰。
- R11 真实锁屏/解锁与全屏独占游戏挂起（WTS 已实现，需人工验收）；R12 多显示器混合 DPI / UWP 全屏；R13 卸载向导破坏性回归；R14 空闲 CPU 分档降帧（只做 sleep 隔帧）；R15 engine.js 版权无书面授权；R16 玩具缩放/挂起瞬间/音效；R17 v4.8.0 未发 cursor-butler Release；小精灵 50%/200% 缩放与多屏未测；R18 详情窗未真机截图、预览窗 topmost 不可拖动；R19 星芒/仙女棒 sprite 不可重着色（custom 仅圆环生效）、valentines 真鼠标逐动作验收待人工。


## 5. PawCursor 3D 猫 12 花色（2026-12-26 增补）

| 项 | 结果 |
|---|---|
| 编译与自测 | ✅ `paw-companion/bin/JadeCursorPaw.exe` 817,152 B sha256 `68d3e96e9217391f…`；`build.ps1 -Test`：800 帧 / 12 花色 / 16 动作 / 3 拍击 / 11 音效 / 5 语言 PASS |
| 产物 | `JadeCursorTray.exe` 604,672 B `5224a99d…`；`JadeCursorSetup.exe` 151,552 B `2c5728f7…`；`JadeCursorCompanion.exe` 45,790,208 B `591979cd…`（未变） |
| valentines 真机 UI | ✅ `p_paw_list_top/mid/end.png`：14 项列表（猫 + 小精灵 v3.0.0 + 12 只 3D 猫，Logo+3D 徽标）；`p_paw_preview.png`：预览页 800×680 静态 Logo + 说明；`p_paw_applied.png`：应用黑猫后「使用中」，主角卡显示 3D 徽标/状态 `sit · 57 fps · 43 MB`；`p_paw_top2/mid2.png`：橘猫运行中，Paw 设置「声音/毛线球」第一行、「大小」第二行 |
| 设置热更新 | ✅ `--companion-setting sound=off,yarn=off,scale=140` → 状态 `scale=140`、`ox/oy` 随缩放变化（1409,683→1364,589）；改回 100/on/on 生效；`paw-companion.log` 记录 `settings scale=140/sound=0/yarn=0` 与回升 100/1/1（400ms 轮询） |
| 切换/生命周期 | ✅ 应用黑猫（UI Apply，coat=0）→ 切小精灵（`--companion-use little-fairy`：JadeCursorCompanion.exe pid 37732，state=fly 63.5fps，hint=on，Paw 退出）→ 切橘猫（coat=1，Paw pid 38860）→ 切暹罗（coat=6，pid 16344）→ 回橘猫（coat=1，pid 28120）；最终 `--companion-status`：active=paw-orange running=1 state=sit 55fps WS 41.4MB |
| 自检与光标 | ✅ `--self-check result=17/17 ok`（follow 模式不持有光标）；`paw-companion.log` 启动记录 pid/coat/scale；ustc-wmw 未触碰；valentines 上无其他 agent 残留窗口/任务（`cc-paw*` 已清） |
| 证据 | `evidence-local/r9v-20261226/valentines-paw/`（p_paw_*.png、p_paw_top2/mid2.png、deploy.log、deploy2.log、probe-paw.log、probe-orange.log）、`evidence-local/r9v-20261226/deploy_paw/`（部署脚本/二进制/Probe 源）、`evidence-local/r9v-20261226/PawCursor-src`/`PawCursor-git` |


## 6. 小精灵 v4.0.0 肢体级分件形变（2026-12-26 增补）

| 项 | 结果 |
|---|---|
| helper opcode 18 | ✅ Rust 新增 `draw_limb_pm`（opcode 18：idx,cx,cy,w,h,alpha,rot + opcode17 全部形变参数 + np + np×9 部件 [cu,cv,ru,rv,pu,pv,ang,du,dv]；软边椭圆权重 `smooth01((1-r)/0.55)`），cargo release 45,797,376 B sha256 `3fea40c568e64e08c4c77e042114755c74b72993c35daad1e8aa8e2bb99cbd2d`；opcode 17 未变 |
| fairy.js v4.0.0 | ✅ 64,968 B；`sink.warpParts` + `buildLimbs(idx)`：权杖手臂 ROI(±0.44,-0.02, r0.50×0.80) 绕肩(±0.10,-0.40) 抬臂（cast 0.21·raiseWand+抖动、twinkle/twirl/grabbed/tossed/dizzy/wake/sleep/fly 分态）、前视(idx1/2) 垂手 ROI(∓0.40,-0.20) 反向摆动、双腿 ROI(∓0.12,0.62, r0.34×0.40) 绕髋(∓0.10,0.20) 踢蹬；施法光点随抬臂上移 |
| 逐帧验证（本地 `--reg-id little-fairy --sim fairy --exit-after 20700`） | ✅ `fairy-v4/sim1/` 218 帧 / 11 态（cast14/dizzy15/fly48/grabbed10/idle47/rest13/sleep15/tossed11/twinkle7/twirl26/wake12）；v3 baseline `sim_base/` 同时间线对照：changedPx/帧 cast 21,640、fly 19,745、twinkle 19,932、tossed 16,775、dizzy 15,890、wake 15,290、grabbed 14,572、twirl 14,058、idle 11,586、rest 6,068、sleep 4,256；avgDelta 0.70–7.16/255；`compare_cast/grabbed/fly/twirl.png` 并排目检：抬臂施法（权杖旋正上举）、拖拽踢腿、飞行腿摆清晰且无撕裂/破洞；sheets `fairy-v4/sheets1/`（14 sheet + 11 state PNG） |
| 发布 | ✅ `little-fairy-companion-v4.0.0.zip` 465,581 B sha256 `1b0b28032a569e48…`（GitHub release asset 945593153 digest 校验一致）；`companions.json` 888 B sha256 `260d724d…`（asset 945594242）；cursor-themes `e16fbf5`；旧 v3 zip asset 已删；NAS 镜像手动同步（sync.py 遇 GitHub TLS EOF → ssh 直传 zip + 重写 URL 的 companions.json `1000ab2c…`，移除 v3 zip，18090 HTTP 200，R21 closed） |
| valentines 真机 | ✅ helper 45,797,376 B 部署；切 `little-fairy` → pid 24048 `external:fairy.js engineJs=64968B`、fly 62 fps、WS 34 MB、`--self-check 17/17 ok`；切回 `paw-orange` → pid 25904 coat=1 sit 44 fps WS 43 MB、`--self-check 17/17 ok`；证据 `evidence-local/r9v-20261226/deploy_paw/deploy5.log` |


## 7. v4.8.0 正式发布与自升级链路（2026-12-26 增补）

| 项 | 结果 |
|---|---|
| GitHub Release | ✅ `v4.8.0`（id 498259802，latest）：`JadeCursorSetup.exe` 152,064 B `94b2e416…`、`JadeCursorTray.exe` 605,184 B `5ac22675…`、`JadeCursorCompanion.exe` 45,797,376 B `3fea40c5…`、`JadeCursorPaw.exe` 817,152 B `68d3e96e…`、`latest.json` 1,315 B `472c3749…`；上传响应 digest 与本地/清单 sha256 全部一致；API `releases/latest` 返回 `v4.8.0`（证据 `evidence-local/r9v-20261226/rel_v480.json`、`rel_latest.json`、`assets_v480.txt`） |
| 更新/安装/卸载链路 | ✅ `JadeCursorNet.UpdateInfo` 解析 `paw_url/paw_sha256` 并下载校验 `JadeCursorPaw.exe`；`JadeCursorSetup` 自升级/安装部署 `JadeCursorPaw.exe`（存在时）、卸载查杀 `JadeCursorPaw` 进程；`tools/nas-mirror/sync.py` 同步 `paw_url` 并保留该 exe；提交 `176d036` |
| NAS 镜像（cursor-butler） | ✅ `sync.py` 仍受 NAS 出境 TLS 限制 → 手动 ssh 直传 4 exe + 镜像 URL 改写 `latest.json`（1,259 B `9663e54…`）；SHA256 校验一致；18090 验证 `latest.json`/`JadeCursorPaw.exe` HTTP 200、version=4.8.0 |
| valentines 部署 | ✅ 安装 Release 4 exe（Tray 605,184 / Setup 152,064 / Companion 45,797,376 / Paw 817,152）；`--check-update latest=4.8.0 current=4.8.0 newer=False`；paw-orange 62 fps；`--self-check 17/17 ok`（证据 `evidence-local/r9v-20261226/deploy_rel/run.log`） |
| 自升级实测 | ✅ 用仅含 Tray/Setup/Companion 的 `update` 目录运行 `JadeCursorSetup.exe --selfupdate --quiet`：托盘退出→备份→替换 3 exe→保留既有 `JadeCursorPaw.exe`→重启托盘（pid 37568）并自动拉起 paw-orange（pid 33872）；`--check-update` 4.8.0/4.8.0 newer=False、`--self-check 17/17 ok`；`update` 目录已清；证据 `evidence-local/r9v-20261226/deploy_rel/selfupdate.log`、`final.log` |
| 清理 | ✅ `cc-reldeploy/cc-relselfupd/cc-relfinal` 任务与 `C:\Users\king_\cc-rel` 已删除；valentines 最终 Tray pid 37568 / Paw pid 33872（paw-orange），ustc-wmw 未触碰 |


## 8. 小精灵 v4.1.0（头部分件）与替身库内置 3D 猫（2026-12-26 增补）

| 项 | 结果 |
|---|---|
| 小精灵 v4.1.0 | ✅ `buildHead(idx)` 头部 ROI（cu≈∓0.06/侧视 ∓0.12, cv=-0.58, r0.30×0.28, pivot=-0.36）绕颈旋转：idle 呼吸、fly 随速度俯仰、cast 抬首施法、grabbed/tossed/dizzy 惊讶晃动、sleep/rest 垂头、wake 伸展；`drawN2Blink` 应用同一头部枢轴旋转使闭眼遮罩对齐；`fairy.js` 66,342 B；本地 `fairy-v4/sim2/` 212 帧 / 11 态（cast 15, dizzy 15, fly 46, grabbed 11, idle 45, rest 13, sleep 13, tossed 10, twinkle 6, twirl 26, wake 12），`sheets2/state_sleep.png` 闭眼对齐、`state_grabbed.png`/`state_cast.png` 无撕裂 |
| 发布 v4.1.0 | ✅ `little-fairy-companion-v4.1.0.zip` 465,917 B sha256 `2d7614e93fc81182…`（asset 945695394 digest 校验一致）；`companions.json` 4,793 B `44959ffa…`（asset 945696297）；旧 v4.0.0 zip asset 已删；NAS 镜像手动同步（v4.1.0 zip + companions，移除 v4.0.0 zip，18090 HTTP 200、12 paw 项）；cursor-themes `2ee6a87` |
| 替身库内置 3D 猫 | ✅ `companions.json` 注册 12 只 `paw-*`（builtin true / engine paw-3d / zip 空）；替身库对内置项显示「内置 / 使用中 · 内置」，按钮为「应用」（无安装/移除），应用走 `UiCompanionSetActive`；NAS/GitHub/mirror 三路均已包含 12 项 |
| valentines 实机 | ✅ 部署 v4.1.0：helper pid 36212 `engineJs=66342B`、fly 59 fps、WS 34 MB、`--self-check 17/17 ok`；切回 paw-orange pid 39080 sit 59 fps WS 43 MB、`--self-check 17/17 ok`；任务 `cc-f41` 与 `C:\Users\king_\cc-f41` 已清（`evidence-local/r9v-20261226/deploy_f41/test.log`） |

## 9. 替身库内置 3D 猫真机截图与小精灵缩放仿真（2026-12-26 补测）

| 项 | 结果 |
|---|---|
| 替身库真机截图 | ✅ valentines `--store` → 替身分区：`p_store_paw.png`（900×675，顶部「共 14 个替身」）显示「猫 内置」「黑猫/橘猫/白猫·灰心/三花… 内置 + PawCursor 3D 猫 · MIT 摘要 + v1.5.4」，当前橘猫为「使用中 · 内置」，其余内置 3D 猫右侧为「应用」按钮（无安装/移除）；证据 `evidence-local/r9v-20261226/valentines-paw/p_store_paw.png`、`probe-store.log` |
| 缩放覆盖（R17 部分） | ✅ 本地 `--sim fairy --scale 50/200 --exit-after 6500`：50% 53 帧（idle/fly/cast/twinkle/twirl）、200% 48 帧（cast/idle/twinkle/twirl）均正常出帧无崩溃（`evidence-local/r9v-20261226/fairy-v4/scale50/`、`scale200/`）；真机多屏混合 DPI 仍未测 |
| 最终清理 | ✅ `cc-storeprobe/cc-storeclean/cc-f41` 任务与 `C:\Users\king_\cc-store`、`C:\Users\king_\cc-f41` 已删；valentines 托盘 pid 29240 / paw-orange pid 39648（follow/sleep 41 fps），`--self-check 17/17 ok`（18:02:11）；ustc-wmw 未触碰 |


## 10. 小精灵 v5.0.0 真·分层切图 + v4.9.0 发布（2026-12-26 增补）

| 项 | 结果 |
|---|---|
| 真分层切图 | ✅ 从 N2 7 帧透明图集重建 `fairy_parts.png`（1820×1820，7 视角 × 7 图层：wingL/wingR/legL/legR/freeArm/staffArm/base）；遮罩：腿部=肤色凸包+1px 膨胀（左右按 SplitX 拆分），手臂/权杖手臂=肤色凸包 ∪ 权杖星/飘带多边形+精确杆身胶囊（逐帧扫描亮杆拟合中心线），双翼=外翼多边形+2px 膨胀，底图=其余像素且移除肢体/权杖处按邻近亮色环平均补洞（透明背景处不补）；单帧图层调试图 `rig/mask_f*.png`、`rig/layer_f*_*.png` |
| 分层渲染 | ✅ `fairy.js` 67,315 B：`drawN2RigFrame` 按 wingL→wingR→legL→legR→base→(blink)→freeArm→staffArm 顺序用 opcode 12 绘制；`drawPart` 用关节 pivot 公式；`buildRigPose` 按 11 态给左右翼拍打/收拢、左右腿交替踢蹬、垂手摆动、权杖手臂抬臂（cast/twinkle/twirl/grabbed/tossed/dizzy/wake/sleep 分态）；施法光点随权杖层变换；保留 7 视角无缝切换、眨眼、11 态与全部特效 |
| 性能 | ✅ `blit_atlas` 去除 `src.data().to_vec()` 整图 13MB/层拷贝；本地 480 仿真从 ~10 fps → 30–37 fps（28s 1054 帧）；valentines 真机 489×489 `engineJs=67315B` idle **63.2 fps**、WS 45.6 MB、`--self-check 17/17 ok` |
| 逐帧验证 | ✅ `evidence-local/r9v-20261226/fairy-v5/sim5e/` 240 帧采样 / 11 态全部捕获（cast 12, dizzy 12, fly 40, grabbed 9, idle 82, rest 22, sleep 15, tossed 8, twinkle 5, twirl 21, wake 9；helper 总帧 1054 / 28s）；`sheets5e/` 15 contact sheet + 11 state 图；`out_cast/grabbed/sleep/fly/state_*.png` 480px 关键帧目检：抬臂施法（权杖+臂真旋转）、拖拽踢腿/翼拍打、睡眠收翼垂头无漂浮碎片；0 JS 异常 |
| 发布 | ✅ cursor-butler v4.9.0（Release id 498478568，latest）：Setup 152,064 B `5722cd9e…` / Tray 605,184 B `b1cbb7cf…` / Companion 45,796,352 B `cec54ce1…` / Paw 817,152 B `68d3e96e…` / latest.json 1,144 B `c551253f…`（API digest 一致）；cursor-themes `2516893`：`little-fairy-companion-v5.0.0.zip` 497,255 B `3791ac38…`（asset 946781876 digest 一致）、`companions.json` 4,825 B `70527b36…`（asset 946782198）；旧 v4.1.0 zip asset 已删；NAS 两仓镜像手动同步（18090 HTTP 200，version=4.9.0 / v5.0.0） |
| valentines | ✅ 升级 Tray 605,184 / Setup 152,064 / Companion 45,796,352 / Paw 817,152 + 安装小精灵 v5（fairy.js 67,315 / fairy_parts.png 428,959 / companion.json v5.0.0，移除旧 fairy_atlas.png）；`--check-update latest=4.9.0 current=4.9.0 newer=False`；切 little-fairy v5：pid 33108 idle 63 fps WS 45.6 MB 17/17 ok；任务 `cc-v5deploy` 与 `C:\Users\king_\cc-v5` 已清（`evidence-local/r9v-20261226/deploy_v5/run.log`） |


## 11. 小精灵 v6.0.0 真 3D 网格骨架 + v5.0.0 发布（2026-12-26 增补）

| 项 | 结果 |
|---|---|
| 3D 光栅 | ✅ helper opcode 20：`20,ntri,flags` + 每三角 3 顶点 × `[x,y,z,r,g,b,a]`；Raster 增加 zbuf（bit0 清 Z / bit1 写 Z）；逐像素重心插值、`z > zbuf` Z 测试、Gouraud 颜色、straight-over 预乘混合；不透明一次绘制，alpha<254 的三角排序后不写 Z 叠加；Companion 45,798,912 B `33826daa…` |
| 3D 模型 | ✅ `fairy.js` 104,640 B（无图集/无纹理，约 3000 三角面）：椭球头+发体+8 片刘海+精灵耳+3D 分层眼（眼白/虹膜/高光/瞳孔/睫毛，随 `eyeOpen` 眨眼闭眼）/眉/鼻/嘴/腮红；金属颈饰+胸星；胸衣旋转曲面；外裙+半透明内衬+双后摆长尾（22×5 网格，高-low 裙摆与褶皱/飘动）；双腿/双臂 2-bone IK + 袖带/手镯/脚链；4 片半透明 3D 翼（外展/拍打/收拢绕 3D 关节）；月牙权杖（弧带月牙+四芒星+飘带+杆身胶囊）；裙面星饰；地面软影 |
| 3D 旋转/动作 | ✅ 相机 `Rz(roll)·Rx(pitch)·Ry(yaw)`：yaw 连续 360° 真实转身（前后遮挡由 Z-buffer 处理），不再有 7 视角切换/交叉淡化；11 态映射到 3D 姿态：idle/fly（翼拍+摆腿+飘带）/cast（右臂 IK 抬权杖过头+抬首+星环光束）/twinkle/twirl（转身+翼展）/grabbed（被抓惊愕+交替踢腿）/tossed/dizzy（摇晃歪头）/sleep·rest（收翼垂头闭眼）/wake（伸展）；全部既有 2D 粒子/星环/Zzz 保留，施法光晕跟随 3D 权杖尖 |
| 性能 | ✅ 本地 `--sim fairy --exit-after 28000 --dump-interval 160`：helper 28s 1566 帧（**56 fps**，含 dump 开销），JS 0 异常，WS 71 MB（仿真含 1.6 万帧缓存）；单帧 3s 短测 112–158 帧；valentines 真机 489×489 `engineJs=104640B` sleep 32 fps / WS 54.6 MB |
| 逐帧验证 | ✅ `evidence-local/r9v-20261226/fairy-v6/sim6full/` 161 采样帧 / 11 态全覆盖（cast 8, dizzy 7, fly 27, grabbed 5, idle 57, rest 14, sleep 13, tossed 6, twinkle 3, twirl 15, wake 6）；`sheets6/` 11 contact sheet + state 图；`zoom_idle.png`、`out/state_idle.png`、`preview3d.png` 目检：3D 体积/透视/转身/闭眼/抬杖/踢腿成立，无 2D 纸片切边 |
| 发布 | ✅ cursor-butler v5.0.0（Release id 498576837，latest）：Setup 152,064 B `7b3ab6b6…`、Tray 605,184 B `58796610…`、Companion 45,798,912 B `33826daa…`、Paw 817,152 B `68d3e96e…`、latest.json 1,228 B `af9e1bed…`（API digest 校验）；cursor-themes `b8b2aa8`：`little-fairy-companion-v6.0.0.zip` 216,525 B `69dbfe84…`（asset 947244658 digest 一致）、`companions.json` 4,819 B `90cbcb15…`（asset 947245054），旧 v5.0.0 zip asset 已删；NAS 两仓镜像手动同步（18090 HTTP 200、version=5.0.0 / v6.0.0） |
| valentines | ✅ 部署 Tray 605,184 / Setup 152,064 / Companion 45,798,912 / Paw 817,152 + 小精灵 v6（fairy.js 104,640 / companion.json v6.0.0 / preview.png，移除旧图集）；`--check-update latest=5.0.0 current=5.0.0 newer=False`；切 little-fairy v6：pid 36556 `engineJs=104640B` sleep 32 fps WS 54.6 MB、`--self-check 17/17 ok`；`cc-v6deploy` 与 `C:\Users\king_\cc-v6` 已清（`evidence-local/r9v-20261226/deploy_v6/run.log`） |


## 12. 小精灵 v6.1.0 N2 真 3D 贴图版 + v5.1.0 发布（2026-12-27 增补）

| 项 | 结果 |
|---|---|
| 纹理光栅 | ✅ helper opcode 21：`21,ntri,flags` + 每三角 3 顶点 × `[x,y,z,u,v,r,g,b,a,pad]`；图集 1024×1024 premultiplied RGBA（face/wing/star tile/lid/hair/dress 区域）；UV 双线性 + clamp、顶点色调、alpha 规则与 opcode 20 一致；opcode 20/21 增量重心扫描线重写（不透明直写快速路径）；Companion 45,806,592 B `2670eaa8…` |
| 贴图美术 | ✅ `fairy_tex.png` 771,446 B：N2 脸部+刘海（276×304 抠图羽化）、闭眼眼睑（厚 6.2px 睫毛弧+外挑睫毛+眼睑褶）、N2 翼脉（560×480）、星夜渐变长裙（300×320：深海军蓝→靛紫→薰衣草+星尘+4 芒星+褶皱高光+银边带，左右无缝环绕）、银蓝发丝（128×256 丝滑渐变+高光带）；ROI 目检 `tex/fairy_tex_prev.png` |
| 渲染效果 | ✅ 正面 zoom：N2 脸部/刘海贴合、银蓝卷发自然、深蓝胸衣+银心形花边/中缝、渐变星裙+银边+淡紫内衬、贴图翼脉；侧/背（twirl）无面片凸边；闭眼（sleep/rest）睫毛弧清晰、头部随 3D 倾斜点头；修复 `TN` 未清零导致脸部用第 0 帧三角/闭眼失效 |
| 性能/内存 | ✅ 无 dump 短测 55–58 fps（修复前 ~30）；28s 全流程 `--sim fairy --dump-interval 160`：**1533 帧 / 54.7 fps**、WS 77.0 MB、JS 0 异常、11 态全覆盖（162 采样帧）；valentines 真机 489×489 `engineJs=117827B` sleep 31 fps / WS 77.2 MB |
| 逐帧验证 | ✅ `evidence-local/r9v-20261226/fairy-v6/sim10full/` + `sheets10/`（11 sheet + state 图）；`zoom_idle_head.png`、`zoom_sleep_final.png`、`zoom_twirl_final.png`、`compare_n2_vs_v61.png`（N2 2D / 贴图 3D idle / 闭眼 sleep 三联）目检通过 |
| 发布 | ✅ cursor-butler v5.1.0（Release id 498638929，latest）：Setup 152,064 B `393d591c…`、Tray 605,184 B `11bc8412…`、Companion 45,806,592 B `2670eaa8…`、Paw 817,152 B `68d3e96e…`、latest.json 1,270 B `2110cf8e…`（API digest 一致）；cursor-themes `5ab5aba`：`little-fairy-companion-v6.1.0.zip` 1,064,641 B `087ee273…`（asset 947537033 digest 一致）、`companions.json` 4,837 B `7deeb5a2…`（asset 947537334），旧 v6.0.0 zip / companions asset 已删；NAS 两仓镜像手动同步（18090 HTTP 200、hash 一致、补 Paw 镜像缺口、移除旧 zip） |
| valentines | ✅ 部署 Tray 605,184 / Setup 152,064 / Companion 45,806,592 / Paw 817,152 + 小精灵 v6.1.0（companion.json 365 / fairy.js 117,827 / fairy_tex.png 771,446 / preview.png 275,932）；`--check-update latest=5.1.0 current=5.1.0 newer=False`；helper pid 39504 `engineJs=117827B` sleep 31 fps WS 77.2 MB、`--self-check 17/17 ok`；`cc-v61deploy` 与 `C:\Users\king_\cc-v61` 已清（`evidence-local/r9v-20261226/deploy_v61/run.log`） |


## 13. 小精灵 v7.0.0 猫同款矢量轮廓/填充重画版（2026-12-27 增补）

| 项 | 结果 |
|---|---|
| 渲染路线 | ✅ 新 `part3_vector.js`（约 830 行）：姿势骨架 → 每帧贝塞尔轮廓/线性·径向渐变/描边重画全部部件；仅用 Canvas 2D 原语（helper opcode 0–16，tiny-skia，与猫同管线），helper 零改动、无图集、无 3D 网格；`fairy.js` 103,560 B |
| 细节 | ✅ 银蓝长卷发（后发体积/刘海分缕高光/亮片/呆毛/侧发锁/10 条弹簧链发束）、精灵耳+弹簧耳坠、大眼（眼白/虹膜渐变/瞳孔/双高光/睫毛/眉/腮红/嘴）、心形领胸衣（胸高光/银边/中缝/V 线/腰链/胸星/银珠）、星夜渐变 high-low 开衩裙（褶皱/双层银边/内衬/21 星）、双腿 IK+绷脚尖+脚链、袖带+手镯+手指、月牙权杖（弧月/四芒星/宝石/蝴蝶结/飘带/飘带链）、4 片半透明翼（5 条翼脉+星点+光泽） |
| 灵动 | ✅ 呼吸/重心/歪头、随机眨眼+30% 连眨、耳抖、呆毛弹、眼神追鼠标（含纵向）、8 种 idle 随机小动作（扇翅/转腕/歪头/耳抖/重心摆/眯眼笑/小弹跳/星芒闪）、挤压拉伸弹簧、伪 3D 转体（横向压缩+背面后脑勺，抽帧 f33–f36 正→背→背→正）、11 态表情（笑眼/困倦/闭眼睡/惊讶/蚊香眼/张嘴/哈欠/微笑）、睡眠持杖斜靠贴身 |
| 性能（ustc-wmw） | ✅ `--sim fairy --scale 150 --exit-after 28000 --dump-interval 180`：**1700 帧 = 60.7 fps**、WS **43.6 MB**、0 JS 异常、11 态 148 采样帧；zip 独立解包 `engineJs=103560B` 89 帧/1.4s、WS 30.9 MB |
| 约束执行 | ✅ 测试/仿真只在 ustc-wmw；valentines 仅 ssh 删除旧 `cc-sim` 暂存（无弹窗）；invictus 仅轻量编辑/打包/API；valentines 上运行的 v6.1.0 未触碰 |
| 发布 | ✅ cursor-themes `48cd9c7`：`little-fairy-companion-v7.0.0.zip` 181,517 B `83c8f5814445431a8663b2d2f6d72445dcd576a9acbe19c55a0bb41c62ef00ec`（asset 948734820 digest 一致）、`companions.json` 4,887 B `f826d9a2…`（asset 948735789）；旧 v6.1.0 zip（947537033）/companions（947537334）asset 已删；NAS 镜像：v7.0.0 zip 181,517 B + companions.json 4,877 B `c8620889…`，旧 v6.1.0 zip 已删，18090 HTTP 200 |
| 与猫并排 | ✅ 同一 helper v5.1.0 在 ustc-wmw 跑内置猫 `--reg-id cat-cursor --sim cat --scale 150 --dump-interval 120 --exit-after 9000`（570 帧 / 9.0s = 63.3 fps、WS 45.0 MB，状态 walk/run/idle/paw/roll/sit/lieDown）与 v8 小精灵 idle 抽帧并排目检：`evidence-local/r9v-20261226/cat_sim/compare_cat_vs_fairy_v8.png`（同为每帧矢量重画 + 次级运动；猫的 idle 呼吸/尾摆/前爪动作 vs 精灵的重心/歪头/发丝裙尾弹簧/权杖飘带/星光漂移，层次与灵动同级） |
| ustc-wmw 真机部署 | ✅ 2026-12-27（ssh + 交互会话计划任务 `cc-v7deploy`，valentines/invictus 零抢占）：升级 5.1.0（Companion 45,806,592 `2670eaa8…` / Paw 817,152 `68d3e96e…` / Setup 152,064 `393d591c…` / Tray 605,184 `11bc8412…`）+ 安装并应用 little-fairy v7.0.0（companion.json 362 / fairy.js 103,560 `b456b484…` / preview.png 153,420；注册表 `Companions\little-fairy Version=7.0.0`）；托盘 pid 60620 / Companion pid 82964（follow / hint=on / sleep，32 fps / WS 36–41 MB），helper 日志 `engineJs=103560B win=391x391 effScale=1.150 hintStyle=wand`；`--check-update latest=5.1.0 current=5.1.0 newer=False`；`--self-check 17/17 ok`（companion: little-fairy enabled=1 running=1 holdsCursor=0）；`InstalledVersion=5.1.0`；临时任务与 `cc-sim`/`cc-cat`/`cc-v7deploy` 已清 |
