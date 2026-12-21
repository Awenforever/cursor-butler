# v4.4.0 真机测试报告（2026-12-21）

- 被测：`JadeCursorSetup.exe` 141,824 B sha256 `bde1d6bcc7031cd3f6bbdf19e5ba3ee1aa0a32b5ffc56f328c72566dc0952883`、`JadeCursorTray.exe` 172,544 B sha256 `62cc168f67a6da2f41993485671aebba80af35509459a7833cb84c366b252cde`（cursor-butler Release `v4.4.0`，commits `7d69777` + `cb1d439` + `6ceb4cf`）；`latest.json` sha256 `4655d147f58b1340d137cab260fbba3cc1c9035748e277bcfb297fde0cadca3e`。
- 变更（用户反馈：「点了下更新就直接应用主题并退出重启；切主题又退出重启；要明确 应用/移除/安装/更新 按钮；点主题其他区域应打开全形态预览/详情」）：
  1. **热载**：`Net.InstallTheme` 改为同步调用包内 `JadeCursorSetup.exe --install --noapply --quiet`（只复制主题文件 + 注册主题记录/Schemes 条目；不杀托盘、不换 exe、不写当前选择）；使用中的主题被更新后进程内 `ApplyDesired()` 热重载（新文件指纹变化 → `SetSystemCursor` 全量更新）。主题库不再 `UiExit`。
  2. **「更新」不再切换当前方案**；切换需点「应用」。
  3. **明确按钮**：主题库行按状态 [安装] / [更新] / [应用] / [移除]；主窗口卡片常显 [应用]（非当前）/ [移除]（主题），当前卡显示 使用中 标签。
  4. **主题详情 · 全形态预览**（`ThemeDetailForm`）：点击卡片/列表行非按钮区域打开——已安装主题实时渲染 17 形态网格（来自 17 个 .cur/.ani，含中文/英文名）；未安装主题显示详情与提示。
  5. 新增 CLI `--store`（打开主题库窗口）、Setup `--noapply`；`--theme-install <id>` 改为热安装；修复：Setup 重启托盘时 `WorkingDirectory = AppDir`（此前继承临时/更新目录为 cwd 会锁住该目录）。
- 版本 4.3.1 → 4.4.0；三套主题包（国风玉兔 v8.8 / 写实 v1.6 / 贴纸 v1.1）随 v4.4.0 重打包（同版本号；jade `1304a4d7…` 10,566,397 B / realistic `8e4618b2…` 14,204,020 B / sticker `02718b2d…` 10,885,887 B；themes.json `220ce3f3…`）。

## 场景与结果（valentines，v4.4.0）

| # | 场景 | 操作 | 结果 |
|---|---|---|---|
| W1 | 自升级到最终版 | staging `JadeCursorSetup.exe --selfupdate` | ✅ Setup 141824 `BDE1D6BC…` / Tray 172544 `62CC168F…`；tray pid 43136；`--self-check` rc=0（17/17 仍绿） |
| W2 | **热更新（不切换、不重启）** | 交互任务 `JadeCursorTray.exe --theme-install evil-bunny-realistic` | ✅ 托盘 pid 前后同为 14092（未重启）；Arrow 仍指国风玉兔、`Jade.SchemeName=国风玉兔`；theme-install.log：「开始安装（热安装 · 不切换当前方案、不重启管家）」「已注册主题方案：邪恶兔小兔（写实）（未应用，当前方案保持不变）」「安装完成（未应用）」；tray-cli.log：`OK 已安装 邪恶兔小兔（写实） v1.6（点击「应用」即可切换）` |
| W3 | **热切换（不重启）** | `--theme theme-evil-bunny-realistic-a9d14eb8de` → `--self-check` → 切回 `theme-jade-bunny-cursor-2cfc8bdeae` | ✅ SW1 rc=0：Arrow→写实根、SchemeName=邪恶兔小兔（写实）、`--self-check` rc=0；SW2 rc=0 切回；全程托盘 pid 14092 不变 |
| W4 | GUI：主窗口 | `--window` + 截图 | ✅ 工具行 [自检][主题库][检查更新]；卡片：国风玉兔=「使用中·主题·v8.8」+[移除]；写实=「已装 v1.6」+[移除][应用]；系统方案=[应用]；说明文案已更新为「点卡片看全形态预览；点应用热切换、移除卸载」 |
| W5 | GUI：主题库 | `--store` + 截图 | ✅ 每行按钮：未装=[安装]；已装/未激活=[应用]+[移除]（hover 时 移除 变红）；副标题说明「点击卡片查看全形态预览/详情；右侧按钮 安装·更新·应用·移除（热操作，不重启管家）」 |
| W6 | GUI：详情/全形态预览 | 向主窗口 SchemeList 控件 PostMessage WM_LBUTTONDOWN/UP（卡片非按钮区，如 70,55）→ 截图 | ✅ 弹出「光标管家 · 主题详情」：标题「国风玉兔」、标签「主题 · v8.8 · 使用中」、17 形态实拍网格（正常选择/帮助选择/后台运行/忙碌状态/精确选择/文本选择/手写/不可用/垂直调整/水平调整/对角调整一/对角调整二/移动/候选选择/链接选择/位置选择/人员选择，均来自已安装 .cur/.ani） |
| W7 | cwd 修复 | 最终版自升级后删除 staging 目录 | ✅ 旧版会把新托盘 cwd 留在 `jade-470\upd` 导致目录被锁；修复后 `jade-470`/`jade-480` 均可删除 |

## 备注

- 「热」的边界：应用/切换/移除/热更新均在托盘进程内完成（CLI 测试是独立进程但同一交互会话，调用的 `ApplySchemeByName`/`RemoveTheme` 与 GUI 按钮同一路径）。「自升级」（换管家 exe 本体）仍会重启托盘（预期行为）。
- 卸载/移除使用中的主题仍走既有 `RemoveTheme`（还原安装前方案 + 清理文件），进程内热生效。
- 已知限制：未安装主题的详情页不显示 17 形态（提示「安装后可预览」）；如需未装先预览，可后续把各主题 `theme-preview.png` 纳入 NAS 镜像并在详情页异步加载。
- 截图：`evidence-local/r9m-20261221/`（main1.png / store1.png / detail3.png；含用户桌面内容，不入公开仓）。
