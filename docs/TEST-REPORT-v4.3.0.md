# v4.3.0 真机测试报告（2026-12-21）

- 被测：`JadeCursorSetup.exe` 138,240 B sha256 `8eb6e3d13bf0dfacba70886e8140b944b61e64fc51a4f4958b5222a3a1832218`、`JadeCursorTray.exe` 159,232 B sha256 `5d4719f02add562f877357e93857283f46f0df9c478786c1bb5f22c5092539d8`（cursor-butler Release `v4.3.0`）；`latest.json` 843 B sha256 `092add501c8dec691d11b7eb20484fa7e6c981ddff8a14636e3e1b97708270e1`。
- 变更：
  1. **Win11 光标回归兜底**：`SystemParametersInfo(SPI_SETCURSORSIZE)` 被系统回归吞掉（返回 TRUE 但无效果、方案重载停留 32px 名义层）时，实时校验系统光标槽位（`LoadCursor(IDC_ARROW)` 位图尺寸 vs 目标 `base × DPR 桶`），不符则用 `LoadImage(目标尺寸) + SetSystemCursor` 逐角色兜底（17 角色，`.cur`/`.ani` 均适用）；守护每秒巡检；卸载还原同样兜底。
  2. **主题手形光标**：自绘控件的手形由 WinForms `Cursors.Hand`（内嵌经典手形位图、不随方案）改为 `LoadCursor(NULL, IDC_HAND)`。
  3. 三套主题同步修复小尺寸（32/48px）清晰度并重打包（国风玉兔 v8.8 / 写实 v1.6 / 贴纸 v1.1），内嵌本版 exe。
- 根因（为什么小尺寸模糊 / hand 是原始的）：
  - valentines / ustc-wmw 均为 Windows 11 **26H2 build 26300.x**（KB5120998 之后的光标回归影响范围）：`SPI(0x2029)` 返回 True 但 `SM_CXCURSOR` 恒 32、系统光标槽位重载后仍是 32×32 层 → 滑块选 64 实际一直显示 32px 层；而旧版 32px 层由 `enhance_small` 硬阈值描边强化生成（灰晕/锯齿），48px 仅普通 LANCZOS 偏软。
  - WinForms `Cursors.Hand` 句柄 ≠ `LoadCursor(NULL, IDC_HAND)`（实测 0x1990DAA 32×64 单色经典手形 vs 0x1001F 方案手形）；只有后者跟随光标方案。

## 场景与结果

| # | 场景 | 操作 | 结果 |
|---|---|---|---|
| W1 | 小尺寸重渲染算法 | 预乘 alpha LANCZOS 下采样 + 柔和明晰（alpha 收紧 + 平滑描边加深 + α 掩码 USM），对照 6 方案 | ✅ 32px 无灰晕、边缘干净；48px 更挺；64+ 不变 |
| W2 | 三套主题重建 | `make_ani` → `build_windows_cursor_17 --force` → 换 v4.3.0 exe → `pack_extras` → `validate_windows` → zip | ✅ 三套均 `RESULT: ALL PASS`（17 角色 × 20 尺寸）；52 files hashed；zip：jade v8.8 10,559,285 B `4ae43f36…`、realistic v1.6 14,196,911 B `6bf33cef…`、sticker v1.1 10,878,782 B `6d7733a7…`；zip 内 exe sha 与 v4.3.0 一致 |
| W3 | 发布 | cursor-butler commit `335766e` + Release `v4.3.0`；cursor-themes commit `fe5a2be` + library Release 上传 | ✅ Release digest 与本地一致；library 资产 digest 与本地一致（themes.json 1939 B `3ec6b9f3…`） |
| W4 | NAS 镜像 | `systemctl --user start cursor-themes-mirror-sync.service` | ✅ 18:57:33 完成：cursor-butler v4.3.0（2 exe + latest.json）；三套新 zip 下载 + sha 校验一致 + 旧 zip 清理 + themes.json 改写；18:43 定时触发（up-to-date）亦确认 |
| W5 | ustc-wmw（26300.10075） | 交互任务 `JadeCursorTray.exe --theme-install jade-bunny` | ✅ exe 升级 v4.3.0（138240/159232）；国风玉兔 v8.8 @64 安装；theme-install.log 含「系统未即时应用指针尺寸（Windows 11 光标回归），已用 SetSystemCursor 兜底应用 64 px」；探针：stock_arrow/hand/ibeam/sizeall 均 **64×64**（hotspot 已按比例缩放）；`--theme-list` rc=0 count=3（v1.1 / v8.8 / v1.6）；`--check-update` rc=0 latest=4.3.0 |
| W6 | valentines（26300.10248，火绒已放行） | 交互任务 `JadeCursorTray.exe --theme-install jade-bunny` | ✅ exe v4.3.0；v8.8 @64 安装；log 同样出现「SetSystemCursor 兜底应用 64 px」；探针 stock_arrow/hand/ibeam/sizeall 均 **64×64**；`--theme-list` rc=0 count=3；`--check-update` rc=0 latest=4.3.0 current=4.3.0 |

## 形态审计（17 角色 × 三套主题）

- 静态角色 12 个（`.cur`）：20 档原生层（32–256，含 1.5× 缩放桶 72/120/168/200/216）全部存在，`validate_windows` ALL PASS。
- 动画角色 5 个（`.ani`：Wait / AppStarting / Help / Pin / No）：
  - 帧档（受 ANI 帧内 16 位偏移 ≤ 65535 限制）最多到 128。国风玉兔 5 个 ANI 均覆盖 `32/48/64/72/80/96/120/128`；
  - 写实 v1.6：Wait / No 缺 72；Help 缺 72、120；贴纸 v1.1：No 缺 72、120（`make_ani` 的 65535 回退阶梯）。**已知限制**：≥144 档的动画角色由 Windows 用 128 帧层放大显示（可能略软）；144 及以上档位若需原生动画帧，需要进一步压缩帧层（未做）。
- 小尺寸明晰处理覆盖：`.cur` 的 32px（states 重新生成）与 48px（builder 内 clarify_small）；`.ani` 的 32/48 帧（make_ani 内 clarify_small）。

## 备注

- 主题手形（`CursorThemed.Hand`）为代码级 + 句柄级验证：同机实测 `LoadCursor(NULL, IDC_HAND)` 句柄渲染 == 方案 Hand.cur 位图（jade 手形），新 exe 的控件使用该句柄；自绘控件无法 headless 点击。
- 回归仅在 26H2 build 26300 两台机器实测；未受影响的系统上 `SPI(0x2029)` 生效 → `LiveMatches` 为真 → 不触发兜底（逻辑短路）。
- 清理：两台测试机的测试目录与计划任务已删除；托盘保持新版本运行（valentines pid 39280 / ustc-wmw pid 84744）。
