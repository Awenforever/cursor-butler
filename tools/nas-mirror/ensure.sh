#!/usr/bin/env bash
# cursor-themes-mirror keepalive: local static backend + tailscale serve :18082. Idempotent, safe to run every minute.
set -u
LOG=/home/vive/WorkSpace/runtime/cursor-themes-mirror/ensure.log
mkdir -p "$(dirname "$LOG")" 2>/dev/null || true
log() { printf '%s %s\n' "$(date '+%F %T')" "$*" >> "$LOG"; }
ok_backend() { curl -sf -o /dev/null --max-time 3 http://127.0.0.1:18090/cursor-themes/themes.json; }
if ! ok_backend; then
  systemctl --user start cursor-themes-mirror >/dev/null 2>&1 || true
  sleep 1
  if ok_backend; then log "started cursor-themes-mirror (was down)"; else log "cursor-themes-mirror still down after start"; fi
fi
if ! docker exec tailscale-nas tailscale serve status 2>/dev/null | grep -q '127.0.0.1:18090'; then
  if docker exec tailscale-nas tailscale serve --bg --http=18082 http://127.0.0.1:18090 >/dev/null 2>&1; then
    log "re-applied serve :18082"
  else
    log "re-apply serve failed"
  fi
fi
if [ -f "$LOG" ] && [ "$(wc -l < "$LOG")" -gt 200 ]; then
  tail -n 200 "$LOG" > "$LOG.tmp" && mv "$LOG.tmp" "$LOG"
fi
exit 0
