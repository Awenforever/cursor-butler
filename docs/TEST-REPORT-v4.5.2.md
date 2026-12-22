# v4.5.2 真机测试报告（2026-12-22）

- 被测：`JadeCursorSetup.exe` 143,872 B sha256 `8808b00740d0821a1a75c82649ed5d46d70c7c13454027904585b61b0619b5ff`、`JadeCursorTray.exe` 173,056 B sha256 `f2f9b316d9561f5c03be826d632969573bfe6ea22ee777636fd4de63ace4b7ca`（cursor-butler Release `v4.5.2`，commit `f5fa88b`）；`latest.json` 673 B。
- v4.5.1（commit `07f67d0`，Setup `32a74293…` / Tray `bcf3cfec…`）为同日中间版本（仅含按钮命中修复），已被 v4.5.2 取代。
- 变更：
  1. **卡片按钮命中修复**：`SchemeList.HitCardBtn` 直接用列表坐标与卡片内局部按钮矩形比较（漏减 `CardXY(i)` 的卡片原点），导致除首卡外的「应用」「移除」既无悬停高亮也不响应点击、全部落入「主题详情」预览。修复后 `dx = px/S - cx, dy = py/S - cy`。
  2. **系统方案空角色回退（v4.5.2）**：Windows 系统方案（Windows Aero / Aero L / Magnified 等）注册表串中部分角色为空（Aero 的 Crosshair/IBeam），表示使用系统默认光标。此前写入时跳过空角色 → 残留上一方案光标、`PathsEqual`/`IsCurrent` 恒 false（卡片不显示「使用中」，守护反复判异常）。现在：`ApplySchemeByName`/`WriteSchemeRegistry` 写入全部 17 角色（空即 `""`）；`CursorLive.ApplyStockForEmpty` 用 user32 原生资源 `LoadCursor(user32,id)` + `CopyImage` + `SetSystemCursor` 把空角色重置为系统默认（32px）；`CheckAll` 对空角色视为 OK（`expect=(系统默认)`）；`PathsEqual` 与 `SchemeList.IsCurrent` 把「空 == 空」视为相等。

## 场景与结果（仅 valentines；按要求未触碰 ustc-wmw）

| # | 场景 | 操作 | 结果 |
|---|---|---|---|
| V1 | 自升级到 4.5.2 | staging `JadeCursorSetup.exe --selfupdate --quiet --logfile`（task jade-520-su） | ✅ `自升级完成：4.5.2` EXITCODE:0；AppDir Setup/Tray 哈希与发布一致；新 tray pid 51468；`InstalledVersion=4.5.2` |
| V2 | 命中矩阵（进程内） | 从真实源码抽取 `SchemeEntry+SchemeList` 编译 harness（valentines 交互会话），`WM_MOUSEMOVE`/`WM_LBUTTONDOWN/UP` 驱动、反射读 `hover`/`hoverKind`，20 项断言 | ✅ 20/20 PASS：悬停覆盖 3 列×2 行（idx0–idx5 整卡/应用/移除）、按钮右下边界 (258,70)=移除、按钮右外侧 (259,57)=卡片、卡间空隙 (270,30)=-1；点击 应用/移除/详情 全部命中对应事件 |
| V3 | 真实鼠标可视验证 | 解锁桌面（2560×1440，S=1.25），真实 `SetCursorPos + mouse_event`：悬停 idx1「应用」、idx0「移除」、idx4「应用」；真实点击 idx4「应用」→ 切回 idx0「应用」；点击 idx2 非按钮区 | ✅ 悬停差异精确：idx1 应用整卡+按钮 bbox x344-675 y0-105；idx0 移除仅按钮 x265-322 y57-87；idx4 应用 x344-675 y134-240。点击 idx4 → 注册表 `Arrow=aero_arrow_l.cur`、`Scheme Source=2`、`SchemeName=Windows Aero L`，tray pid 不变（热切换）；点击 idx0 → `Arrow=…\theme-jade-bunny…\Arrow.cur`、源=1；点击 idx2 非按钮 → 弹出主题详情（850×708）；截图 `v_*.png` |
| V4 | 系统方案默认角色 | 真实点击 idx3「应用」（Windows Aero）→ `--self-check` → 点击 idx0「应用」→ `--self-check` → 真实点击 idx4「应用」（Aero L）→ `--self-check` → 点击 idx0「应用」→ `--self-check` | ✅ 应用 Aero 后注册表 `Crosshair=""`、`IBeam=""`、`Arrow=aero_arrow.cur`、`RegSrc=2`；自检 exit=0：`[ok] Crosshair live=mono 32x32 expect=(系统默认)`、`[ok] IBeam live=32x32:7898010645 expect=(系统默认)`、其余 15 角色 64px 指纹全匹配 → `result=17/17 ok`；截图 `sc_aero.png`：Windows Aero 卡片显示「使用中」（绿边、无应用按钮），国风玉兔卡片恢复「应用」。切回玉兔 17/17（Crosshair/IBeam 64px 玉兔指纹）。Aero L 同验（Arrow=`aero_arrow_l.cur`、空角色 32px 默认、17/17 ok）→ 切回玉兔 17/17 ok。截图 `sc_*.png` |
| V5 | 清理 | 删除测试计划任务与 staging 目录；关闭主窗口；托盘保持 v4.5.2 运行（pid 51468，国风玉兔 64px） | ✅ 见收尾 |

## 备注

- 中途发现：长时间运行的旧实例（v4.5.1，锁屏期间用 `PrintWindow(PW_RENDERFULLCONTENT)` 探测子窗口）在解锁后其列表子窗口被 DWM 呈现为「白底红叉」占位图（占位随列表 HWND 移动、隐藏即消失，重绘/隐藏再显示/最小化恢复均不消除）；干净重启后的新实例（v4.5.2，以及新进程 harness）渲染完全正常。判断为该测试探针在锁屏桌面下的副作用，与正常使用路径无关；V3/V4 的全部可视证据均在干净实例上重新采集。
- 截图：`evidence-local/r9o-20261222/`（含用户桌面内容，不入公开仓）。
