# NAS tailnet 镜像（cursor-themes-mirror）

cursor-butler / cursor-themes 的 NAS tailnet 镜像：静态服务跑在 NAS 的 `127.0.0.1:18090`，由 `tailscale serve --http=18082` 以 tailnet-only 方式暴露为 `http://ugreen-nas.taila121a7.ts.net:18082`。客户端（v4.2.0+）的主题库 / 检查更新与 GitHub 三路并发，NAS 镜像只是其中一路，GitHub 不可达时兜底。

## 部署布局（NAS）

```
/home/vive/WorkSpace/projects/cursor-themes-mirror/
├── serve_themes.py          静态服务（127.0.0.1:18090，GET/HEAD，无目录列表）
├── ensure.sh                60s 自愈：拉起服务 + 重新挂 tailscale serve :18082（幂等）
├── sync.py                  每 15 分钟从 GitHub Release 同步资产到 static/
└── static/
    ├── cursor-themes/themes.json       zip URL 已改写为镜像地址
    ├── cursor-themes/dist/*.zip
    ├── cursor-butler/latest.json       exe URL 已改写为镜像地址
    └── cursor-butler/JadeCursor*.exe
```

systemd 用户单元（`~/.config/systemd/user/`，本目录 `units/` 下的文件）：

- `cursor-themes-mirror.service` — 静态服务（Restart=always）
- `cursor-themes-mirror-ensure.service` + `.timer` — 每 60 s 自愈（含 `tailscale serve --http=18082 http://127.0.0.1:18090`）
- `cursor-themes-mirror-sync.service` + `.timer` — 每 15 分钟同步上游（发版后无需手工搬运）

日志：`/home/vive/WorkSpace/runtime/cursor-themes-mirror/{ensure,sync}.log`（各保留 200 行）。

## 发版流程中的镜像

发版（`cursor-butler` 新 Release + `cursor-themes` library Release 更新）之后**无需手工同步**：
`cursor-themes-mirror-sync.timer` 最多 15 分钟内自动拉取新资产（sha256 校验后原子替换并改写 URL）。
想立即生效可在 NAS 上手动触发：

```bash
systemctl --user start cursor-themes-mirror-sync.service
# 或
python3 /home/vive/WorkSpace/projects/cursor-themes-mirror/sync.py
```

校验：`curl -s http://127.0.0.1:18090/cursor-butler/latest.json`（版本号应为新版本）、`tail -5 /home/vive/WorkSpace/runtime/cursor-themes-mirror/sync.log`。
sync 幂等：无上游变化时不下载、不写文件、不记日志，仅打印 `up-to-date`。
