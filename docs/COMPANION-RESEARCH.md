# 光标替身（Companion）调研报告（R9q · 2026-12-25）

目标：为 Cursor Butler「光标替身」设计可扩展原型/模块，覆盖不同替身（玩球/别的互动/键盘交互），优先**低占用**与**尽可能还原**。

## 先例与可借鉴点

| 先例 | 形态 | 可借鉴 | 要避开 |
|---|---|---|---|
| **BongoCat (ayangweb, Rust)** | 桌宠叠层，键盘/鼠标反应 | Raw Input 物理键（HID usage、左右修饰键分开）、每键位美术映射、click-through、25–400% 缩放、FPS 上限、`hold_modifier_to_interact`（按住修饰键才互动）、离线 | — |
| **Bongo Cat Mver** | 文件夹皮肤（img/model3.json） | 零构建可替换素材包 | 维护停更导致格式荒废 |
| **Shimeji-EE** | 桌面宠物 | `actions.xml`（姿势/锚点/速度/时长）+ `behaviors.xml`（对光标/工作区/窗口边框条件的加权状态转换）、窗沿栖息、实例上限 | XML 分散、无沙箱 |
| **Desktop Mate** | 3D 宠物（商业） | 追光标、拖窗后坐窗沿、点击/摸头反应 | 闭源 DLC、依赖 MelonLoader 注入（已失效） |
| **VPet (WPF)** | 桌宠 + 插件 API | manifest + `mod/0000_core/...` 包、A/B/C（起/循环/止）动画帧约定、**可替换渲染后端**（Live2D/Spine） | — |
| **eSheep / Oneko** | 经典精灵宠物 | 追光标数学、睡着/待机、多显示器、每宠物一份 animations.xml | — |
| **CursorFX (Stardock)** | 光标特效（不替换系统光标） | 光标空间热点锚定、按下/释放/双击事件槽、轨迹/影子/音效 | 口碑 Mixed；不做系统级替换 |
| **OpenPets** | 可编程桌宠平台 | manifest 声明插件 + 沙箱 JS/TS + 权限/配额 + 宿主渲染 UI | — |

## 推荐的可扩展原语（详见 COMPANION-SPEC.md）

1. **语义事件总线**（宿主独占输入捕获，只发语义事件，绝不下发键名字符/IME 文本）：
   - `pointer.move {x,y,dx,dy,displayId,dpi}`、`pointer.button.down/up {left|right|middle|back|forward}`、`pointer.wheel {dx,dy}`
   - `drag.start/move/end`、`shake {gentle|hard}`（指针折返速度判定）
   - `key.down/up {vk, scan, hidUsage?, modifiers, repeat}`（**物理键**；仅 manifest 声明 `permissions:["input.keyboard"]` 且用户显式启用才分发；不记录、不传输）
   - `cursor.vector {dx,dy,dist,angle,speed}`、`cursor.proximity.enter/exit`
   - `idle.start/end`、`foreground.change`、`fullscreen.enter/exit`、`display.change`、`session.lock/unlock`
   - `pet.tap/drag`、`prop.grab/drop`、`slot.mount/unmount`、`timer.tick`
2. **道具槽系统**：角色/替身声明槽位（如 `toy` 位于爪边；`cursor` 位于指针）；道具选项为独立精灵/动画（毛线球/小鱼干/无）；未来可独立 `kind:"prop"` 包挂载到槽位（offset/rotate/z 层级/自有动画）。
3. **Behavior 模型（双轨）**：
   - 默认**声明式状态机**（JSON）：`states`（clip 帧区间、帧时长、循环）+ `transitions`（`on` 事件、`when` 阈值/纯比较守卫、`priority`、`cooldown`、`weighted`）；无宿主访问，可校验、可静态分析。
   - 可选**沙箱 JS**：仅 `web` 引擎（WebView2 隔离页面）内跑；输入只有事件消息，输出只能是意图消息（切状态/显示道具/播放），不能碰 Win32/文件/网络；逐 manifest 权限。
4. **清单驱动包**：`companion.json`（id/name/version/engine/defaults/events/permissions/slots/behavior/preview）；zip 解压到 `%LOCALAPPDATA%\JadeCursor\Companions\<id>\`；解压防 zip-slip/大小/文件数限额。

## 常见坑（实测/公开 issue）

- **全屏/抢焦点**：topmost 宠物若可交互会抢全屏游戏焦点（某 Electron 宠物 issue）；解法=全屏前台检测自动隐藏+恢复真实光标、托盘快捷暂停、窗口 `WS_EX_NOACTIVATE`。
- **WebView2 透明+点击穿透**（Wails #6088 等）：`SetLayeredWindowAttributes(LWA_ALPHA)` 会把逐像素透明变整屏白板；正确组合（本机实测）：宿主 `WS_EX_LAYERED|WS_EX_TRANSPARENT|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE` 且**不调 LWA**、拦截 `WM_ERASEBKGND`、`DefaultBackgroundColor=Transparent`。
- **UIPI/提权**：普通权限进程收不到管理员窗口输入（钩子/RawInput 均然）；不自动提权，文档如实说明。
- **键盘隐私**：全局键盘监听形似 keylogger → 物理键+允许列表+显式启用+一键暂停+绝不落盘/联网；默认内置猫不申请键盘（音量键除外，沿用现状）。
- **多屏/DPI**：使用 per-monitor DPI v2（`SetProcessDpiAwarenessContext(-4)` / `GetDpiForMonitor`），处理负坐标显示器与 DPI 变化。
- **性能**：默认 60fps 上限、空闲降帧、只在帧/位置变化时提交合成；指针坐标合并采样。
- **资源包安全**：限制 zip 路径（禁 `..`/绝对路径）、单文件/总大小/文件数/JSON 深度。

## 来源

- BongoCat: https://github.com/ayangweb/BongoCat （windows.rs / overlay.rs / limits.rs / raw.rs）
- Bongo Cat Mver: https://github.com/MMmmmoko/Bongo-Cat-Mver
- Shimeji-EE: https://github.com/TigerHix/shimeji-ee （actions.xml / behaviors.xml）
- VPet: https://github.com/LorisYounger/VPet （插件与 mod 文档）
- eSheep: https://github.com/Adrianotiger/desktopPet ；Oneko: manpages.debian.org/unstable/oneko/oneko.6.en.html
- CursorFX: https://www.stardock.com/products/cursorfx/ ；Steam: https://store.steampowered.com/app/1299980/CursorFX/
- OpenPets: https://github.com/OpenPetsHQ/openpets
- Desktop Mate: https://store.steampowered.com/app/3301060/Desktop_Mate/ ；matechat: https://github.com/dvhsh/matechat
- Wails WebView2 透明+穿透 issue: https://github.com/wailsapp/wails/issues/6088
- Electron ignoreMouseEvents: https://www.electronjs.org/docs/latest/api/browser-window
- Spine JSON（slot/skin 概念）: https://esotericsoftware.com/spine-json-format
- 本会话实测：CatCursor overlay/隐藏光标/看门狗/WebView2 透明穿透（evidence-local/r9p-20261225）
