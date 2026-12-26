# 光标替身空闲 CPU 优化研究（2026-12-26 · 方案研究，未改产品行为）

> 用户 2026-12-26 提出「关于第 3 点（空闲 CPU 仍偏高）可以研究一下方案」。本文档给出测量数据、候选方案与推荐落地顺序；**按「只报告不执行」原则，产品行为未改，待拍板**。

## 1. 现状（v4.6.0 实测与帧成本结构）

v4.6.0 运行时（`JadeCursorCompanion.exe`）：60 Hz `ctrl.update(dt)` + 60 Hz `CatRig.draw`（V8）→ 命令流 → tiny-skia 光栅 → `UpdateLayeredWindow`；sleep 状态已做「update 仍 60 Hz、光栅/呈现隔帧（≈31 fps）」。

valentines 实测（Win11，2560×1440@125%，effScale 1.438，叠层窗口 431×431）：

| 场景 | 单核 CPU | 说明 |
|---|---:|---|
| 活跃（追逐/动作） | **40.8%** | 60 fps 全量重绘 |
| sleep（v4.6.0 隔帧降帧） | **23.6%** | update 60 Hz、draw/present ≈31 fps |
| 挂起（锁屏/全屏/安全桌面） | **≈0%** | 叠层隐藏、不渲染 |

帧成本拆解（Node v24.13.0 V8，与内嵌 V8 158 同级；脚本 `evidence-local/r9q-integration/tools/build-cpu-research.js`，原始输出 `cpu-research.txt`）：

| 状态 | 样本帧 | 唯一 pose 数 | `ctrl.update` ms/帧 | `JSON.stringify(pose)` ms/帧 | `CatRig.draw`(空 ctx) ms/帧 |
|---|---:|---:|---:|---:|---:|
| idle→sit | 54 | 54 | 0.089 | 0.019 | 3.91 |
| sit→lieDown | 72 | 72 | 0.086 | 0.017 | 3.29 |
| sleep | 180 | **180** | 0.046 | 0.019 | 2.81 |
| sleep（再 3 s） | 180 | **180** | 0.055 | 0.020 | 2.69 |

> 注：本机多次运行时绝对值有波动（负载不同时 draw 约 2.7–9.6 ms/帧），但定性结论一致。

**关键结论**
1. **sleep 态每帧 pose 都在变**（呼吸、尾巴、Zzz 相位）→ 180/180 唯一，逐帧去重/整帧缓存命中率为 0，此路不通。
2. `ctrl.update` 与字符串序列化可忽略（<0.2 ms/帧）；**JS 侧耗时几乎全在 `CatRig.draw` 生成绘制命令**（占 JS 侧 90%+）。
3. 由 valentines 实测反推：活跃 40.8% × 16.7 ms ≈ 6.8 ms/帧，其中 V8 绘制约 2.8–3.9 ms、**tiny-skia 光栅 + `UpdateLayeredWindow` 呈现约 3–4 ms/帧**（接近一半）。
4. 空闲 CPU 基本与「每秒实际绘制帧数」成正比（活跃 40.8%/60fps ≈ 0.68%/帧；sleep 23.6%/31fps ≈ 0.76%/帧，含少量固定轮询/hook 开销）。

## 2. 候选方案

### 方案 A（推荐）：状态分档降帧（state-tiered pacing）

保持 `ctrl.update(dt)` 60 Hz（状态机、弹簧物理、交互时序、toy 物理与现在完全一致，成本仅 ~0.05 ms/帧）；**只对「重绘 → 光栅 → present」按状态分档**：

| 状态 | 目标绘制帧率 | 依据 |
|---|---:|---|
| 活跃（walk / run / pawLeft / pawRight / roll / spinFall / grab / 拖动 / 滚动 / 拍击 …） | **60 fps** | 交互手感不能降 |
| idle | 30 fps（20–30 可调） | 小幅待机动作 |
| sit / lieDown | 15 fps | 静态/微动过渡态 |
| sleep | 8 fps（6–10 可调） | 呼吸/Zzz 缓慢 |

**强制立即重绘（无视分档）**：指针移动实际驱动控制器时（超过阈值）、press / scroll / grab / drop、状态切换那一帧、toy 被推/被拖/球运动速度 > 阈值（滚动期间按 60 fps）、提示环出现/消失、大小/设置变化、resize。

实现面很小：helper 已有 `draw_now` 开关（`companion/src/main.rs` 的 sleep 隔帧逻辑），泛化为按 `state` 的间隔 + `force_draw` 标志；`runtime.next(dt, false)` 已实现「只 update 不绘制」，无需改 JS 引擎/CatRig/协议。

**预估收益**（按实测每帧成本线性外推，需实机复测）：

| 场景 | 现状 | 方案 A 预估 |
|---|---:|---:|
| sleep | 23.6%（31 fps） | **≈7–9%**（8 fps + 固定开销） |
| sit / lieDown | ≈40%（60 fps） | ≈10–12%（15 fps） |
| idle | ≈40% | ≈18–20%（30 fps） |
| 活跃 | 40.8% | 不变 |
| 挂起 | ≈0% | 不变 |

**代价/风险**：sleep 8 fps 下呼吸/Zzz 步进略粗（需实机观感验收；可先取 8 fps，不满意回调到 10–12）；必须确保唤醒/输入那一帧立刻重绘，避免「醒来卡一下」。工作量约 30–60 行 Rust。

### 方案 B（可叠加，第二阶段）：光栅 / 呈现降本

- **B1 缩小每帧实际光栅/呈现面积**：当前每帧全窗 431×431 光栅并整窗 `UpdateLayeredWindow`（约 743 KB/帧）。可按当帧猫+toy 的包围盒决定光栅区域，但 `UpdateLayeredWindow` 按窗口尺寸拷贝；要真正省呈现成本需缩小窗口/分段，而窗口尺寸与拖动/热点命中区域耦合（命中用世界坐标，窗口缩小可保持逻辑不变但改动面更大）。光栅面积裁剪相对低风险，但 tiny-skia 仍需整 pixmap 分配。
- **B2 DirectComposition / D3D 呈现**：绕开 ULW 拷贝，但属框架级重写，不划算。
- **B3 命令流/子部件缓存**：整帧 pose 每帧变（见上），静态子部件缓存需侵入 CatRig，收益不确定。
- 建议先做 per-stage profiling（V8 绘制 / 光栅 / present 各占多少），再决定是否投入；预估 B1 最多再省总 CPU 的 10–20%（绝对值几个百分点），远不如方案 A 立竿见影。

### 方案 C（不推荐）

- pose / 命令流去重：`uniquePose = 100%`，命中率 0。
- 降低 `update` 频率：仅 0.04–0.09 ms/帧，省不出 1%。
- QuickJS 替换（64 ms/帧）已否决；Rust 原生重写绘制工作量大且抛弃原版引擎。

## 3. 推荐落地顺序

1. **先做方案 A**（sleep 8 fps / sit+lieDown 15 fps / idle 30 fps / active 60 fps + 输入与 toy 运动强制重绘），实机测 CPU、fps、观感（帧 dump 对拍只验证像素一致性，降帧改变的是采样率而非单帧画质）。
2. 若实机 sleep 仍 >10% 或不满足，再做 per-stage profiling 决定是否补 B1。
3. 状态：**研究完成，尚未改产品行为**；等待拍板后进入 v4.6.2（或 v4.7.0）。

## 4. 附：复现方式

```bash
cd companion
node build-cpu-research.js          # 脚本存档于 evidence-local/r9q-integration/tools/build-cpu-research.js
```
valentines CPU 实测工具：进程采样（单核百分比）见 `docs/TEST-REPORT-v4.6.0.md` 第 2/4 节。
