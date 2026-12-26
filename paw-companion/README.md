<div align="center">

# 🐾 PawCursor

**一只住在你 Windows 桌面上的纯 C# 3D 实时小猫**  
离线单文件 · 零外部依赖 · 透明置顶 · 点击穿透 · 截图录屏自动隐身

**简体中文** · [English](README.en.md)

[![Release](https://img.shields.io/badge/Release-v1.5.4-E87A2E?style=for-the-badge)](https://github.com/miniongk/PawCursor/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D6?style=for-the-badge&logo=windows)](https://github.com/miniongk/PawCursor/releases/latest)
[![Runtime](https://img.shields.io/badge/Pure%20C%23-Zero%20Deps-512BD4?style=for-the-badge)](src/)
[![Languages](https://img.shields.io/badge/i18n-5%20Languages-2EA043?style=for-the-badge)](src/Locale.cs)
[![License](https://img.shields.io/badge/License-MIT-6E7681?style=for-the-badge)](LICENSE)

<br/>

**[⬇️ 立即下载 Windows x64 正式版 (v1.5.4)](https://github.com/miniongk/PawCursor/releases/latest/download/PawCursor-win-x64.zip)** &nbsp;·&nbsp; [📦 历史版本](https://github.com/miniongk/PawCursor/releases) &nbsp;·&nbsp; [🐞 反馈建议](https://github.com/miniongk/PawCursor/issues)

<br/>

<img src="docs/actions.gif" alt="暹罗猫助跑飞扑，举起两只小爪拍向光标，随后歪头蹭手，再转身追过去" width="1200"/>

<sub>演示用 PawCursor 的动作模型编排。追跑时镜头跟随，坐下后机位固定。实际使用时，桌面画面保持不动。</sub>

</div>

> **cursor-butler 集成说明（JadeCursorPaw v1.5.4）**：本目录源自 [miniongk/PawCursor](https://github.com/miniongk/PawCursor) v1.5.4（MIT，Copyright 2026 miniongk），保留原 LICENSE。为接入光标管家替身系统，`src/Desktop.cs` 增加了 `--companion` 伴侣模式（`--coat N --scale P --sound 0|1 --yarn 0|1 --reg-id --owner-pid --status --log`）：关闭托盘/Studio/热键/逗猫指针/截图隐身，写入兼容 CompanionStatus 的 status.txt，每 400ms 轮询注册表 `HKCU\Software\JadeCursor\Companion\Settings\<regId>` 热更新 Scale/PawSound/PawYarn；编译输出为 `bin/JadeCursorPaw.exe`。原版独立运行方式（`build.ps1` 不带参数构建）保持不变。

## 灵感与致谢

PawCursor 的灵感来自 Bitan 创作的 **Cat Cursor**。第一次看到那只会追着光标跑、停下来又会打盹的小猫，我们也想把这份陪伴带到 Windows 桌面上。

一路做下来，PawCursor 有了自己的动作系统、12 种花色、逗猫玩具和 Studio 控制面板。两款产品在功能和交互体验上已经有了很大差异，我们依然非常感谢 Bitan 带来的最初灵感。

如果你也喜欢这个创意，欢迎[前往 Cat Cursor 官网购买原作，支持 Bitan](https://www.catcursor.space/)。

## 试试这样逗猫

把鼠标移远，看它从小跑加速到飞扑。等它坐下，再把指针移到头顶轻轻来回摸。点击左键、右键或中键，可以分别看到左爪、右爪和双爪拍击。偶尔停一会儿，还能看到洗脸、踩奶或抬爪扑蝴蝶。

**v1.5.4** 调整了飞扑蓄力、抬爪拍击和转圈时的脚步。小猫打盹后会先伸个懒腰再起身。打开控制台试试“三连拍”，左爪、右爪、双爪会依次拍下。

---

## 🐱 12 种 3D 无缝毛绒花色

纯 C# 实时 3D 关节投影 + **多项式平滑深度融合（Smooth-Max）**，彻底消除肩部与大腿根折痕，毛纹跨肩臀自然延续，转身、翻滚、抬爪绝不穿模、不脱色：

<div align="center">
  <img src="docs/coats.png" alt="12 种花色：黑猫、橘猫、白猫·灰心、三花、美短·银虎斑、狸花、暹罗猫、奶牛猫、布偶猫、英短蓝猫、金渐层、银渐层" width="900"/>
</div>

---

## 🎛️ PawCursor Studio 独立控制中心

告别粗糙的任务栏右键菜单！随时按全局快捷键 **`Alt + P`**（或 `Alt + 中键`、单击托盘猫头）即可呼出无边框圆角控制面板：

- 左侧内置 **60fps 真实 3D 互动舞台**，切花色、换指针、点预览、视线跟随实时可见
- 右侧四大分区管理 **12 种花色（含随机换猫） / 逗猫鼠标指针（激光红点·小鱼干·毛线球·逗猫羽毛·小老鼠·自定义导入） / 12 项动作预览 / 音量·毛线球·截图隐身·5 国语言**
- 原生自动适配 **Windows 浅色 / 深色主题** 与 **100% ~ 200% 多屏高 DPI**

<div align="center">
  <img src="docs/studio.png" alt="PawCursor Studio 浅色中文与深色英文界面对比" width="900"/>
</div>

---

## ✨ 核心亮点

| 维度 | 特性说明 |
| --- | --- |
| 🎨 **纯 C# 3D 引擎** | 单文件离线运行，无需 WebView2 或额外运行库；无缝毛绒融合 + 零拷贝亚毫秒渲染（0.88ms/帧）+ 3D 零透视毛线球 + 3D 小肉垫 |
| 🎯 **逗猫鼠标指针** | 一键将 Windows 主指针变为 **激光红点（可选动态红光尾迹）/ 小鱼干 / 毛线球 / 逗猫羽毛 / 小老鼠**，支持导入 `.cur/.ico/.png`；猫咪同步触发猎手/馋嘴联动反应，退出自动还原系统指针 |
| 👀 **真猫微表情** | **猎手瞳孔动态缩放**（放松竖椭圆 / 捕猎波霸大圆眼）、不规则自然眨眼与猫语“温柔慢眨眼”、双耳独立轻抖、二阶耳部弹簧 |
| 🏃 **液体猫动力学** | 连续 Walk → Trot → Gallop 步态混合、**“头先转 → 肩带转 → 腰跟上 → 尾甩舵”**波浪掉头、高速骤停前爪微刹、自然浮动停步距 |
| 🙈 **录屏截图自动隐身** | 基于 Windows 原生 `WDA_EXCLUDEFROMCAPTURE`，默认截图、录屏、会议投屏中自动隐身（本机桌面照常显示），Studio 内一键开关 |
| 🌐 **内置 5 国语言** | 原生支持 **简体中文、繁體中文、English、日本語、한국어**，自动匹配系统语言并在面板内即时切换 |

---

## 🎮 互动玩法速查

| 你的操作 | 小猫的真实反应 |
| --- | --- |
| **移到猫头/背上轻柔来回抚摸** | 原地停住、闭眼眯成月牙、歪头蹭手、翘起问号尾发出呼噜并飘暖色爱心 |
| **慢速 / 中速移动鼠标** | 悠闲慢走或轻快小跑，支撑脚贴地防滑，不会动不动乱跑乱跳 |
| **鼠标拉得很远** | 加速助跑进入扑击距离，按自然概率顿一下俯身蓄力 → 抛物线飞扑到光标旁 |
| **极高速直冲安静的小猫** | 触发稀有彩蛋：瞬间小弓背轻跳半步 + 飞机耳 + 炸毛竖尾 + 瞳孔放大 |
| **点击左键 / 右键 / 中键** | 左爪、右爪或双爪举到脸旁蓄力划弧拍下，落爪时播放音效与冲击线 |
| **按住左键拖动** | 压低身子抱住粉色毛线球并交替轻拍，松手放开（可在 Studio 关闭） |
| **滚动鼠标滚轮** | 团成一球优雅前滚翻 |
| **按键盘音量键** | 抬头张嘴喵叫并弹出 `MEOW!` 漫画气泡 |
| **左右轻晃 / 快速狂晃鼠标** | 开心转圈飘爱心 / 转晕跌倒仰肚绕晕星 |
| **停下鼠标片刻** | 保持自然朝向站立 → 端坐（近处晃鼠标会光转头盯着看，偶尔洗脸/踩奶/轻拍/挠耳朵/扑蝴蝶）→ 趴下入睡飘 `Zzz` |
| **睡着后轻碰几像素 / 大幅移动** | 轻碰仅耳尖微动、睁条眼缝偷瞄一眼继续睡；明显移动后大伸懒腰打哈欠醒来 |

---

## 🚀 快速开始

1. 下载最新压缩包 [**`PawCursor-win-x64.zip`**](https://github.com/miniongk/PawCursor/releases/latest/download/PawCursor-win-x64.zip)（支持 Windows 10 / 11 x64，依赖系统自带 .NET Framework 4.8）。
2. 解压后直接双击 **`PawCursor.exe`**，无需安装、无需管理员权限。
3. 随时按 **`Alt + P`**（或 **`Alt + 鼠标中键`**、单击托盘猫头）呼出 **PawCursor Studio** 控制面板：
   - 点击右上角 `×` 或按 `Esc` 仅隐藏面板，小猫继续在桌面陪伴；
   - 点击左下角 **退出 PawCursor**（或双击托盘图标）完全退出程序。

> 💡 动画在无焦点、鼠标穿透的透明置顶层绘制，不影响任何点击与办公操作。独占全屏游戏或隐藏系统光标的应用可能会遮挡小猫。

---

## 🔒 音效与隐私

默认音量为 `35%`，可随时静音。程序仅响应本机鼠标、滚轮、音量键与系统光标状态，所有 3D 渲染与音效均 100% 本地完成——**不记录轨迹、不发起任何网络请求、不写注册表、不添加开机启动项**；开启逗猫指针时仅临时替换内存中的主箭头光标，切回默认、暂停或退出时自动瞬间恢复系统原生指针。

偏好设置仅保存在 `%LOCALAPPDATA%\PawCursor\settings.txt`。

---

## ☕ 支持 PawCursor 的开发

喜欢 PawCursor 的话，欢迎给仓库点一颗 **Star ⭐**。下方的赞赏码用于支持 PawCursor 的开发，也可以给我养的仓鼠咪咪买点零食。谢谢大家！

<div align="center">
  <table>
    <tr>
      <td align="center" width="240">
        <img src="docs/sponsor_wechat.png" alt="微信赞赏码" height="270"/><br/>
        <b>💚 微信支付 · WeChat Pay</b>
      </td>
      <td align="center" width="240">
        <img src="docs/sponsor_alipay.jpg" alt="支付宝赞赏码" height="270"/><br/>
        <b>💙 支付宝 · Alipay</b>
      </td>
    </tr>
  </table>
</div>

---

<details>
<summary><b>🛠️ 本地构建、自动化回归测试与代码架构（点击展开）</b></summary>

### 本地构建与自测

在 64 位 Windows PowerShell 中进入仓库根目录，使用系统自带的 64 位 `.NET Framework` 编译器即可零依赖构建：

```powershell
.\build.ps1 -Test
.\bin\PawCursor.exe
```

自测会在隐藏窗口渲染 **800 帧**，检查 12 种花色、16 种核心动作、三种拍击的落爪时刻、拖动毛线球、跌倒后补播喵叫、11 个音效事件，以及 5 种语言和不同 DPI 下的 Studio 界面。还会按 30、60、120 Hz 模拟日常操作，检查 4K 屏幕内的长距离追赶、途中改向、睡醒起跑、忙碌光标、控制台全部 12 个动作、三连拍、动作切换、摸头、连续 17 次点击、翻滚后的恢复和拍击落点。将环境变量 `PAWCURSOR_TEST_FRAMES` 指向已有空目录即可导出 PNG 序列。

### 代码结构

- **窗口、控制中心与本地化**：[Desktop.cs](src/Desktop.cs)、[StudioWindow.cs](src/StudioWindow.cs)、[Locale.cs](src/Locale.cs)、[Effects.cs](src/Effects.cs)
- **纯 C# 3D 表面与毛色渲染**：[Posture.cs](src/Posture.cs)、[Cat.cs](src/Cat.cs)、[Surface.cs](src/Surface.cs)、[Fur.cs](src/Fur.cs)、[Accents.cs](src/Accents.cs)
- **物理追踪、步态与状态机**：[Movement.cs](src/Movement.cs)、[Gestures.cs](src/Gestures.cs)、[Pursuit.cs](src/Pursuit.cs)、[Footwork.cs](src/Footwork.cs)、[Kitten.cs](src/Kitten.cs)、[Renderer.cs](src/Renderer.cs)

本项目采用纯 C# 实现，遵循 [MIT 许可](LICENSE)。

</details>
