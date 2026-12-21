#!/usr/bin/env python3
# Cursor Butler / cursor-themes tailnet mirror (static files for the theme store + self-update).
# Exposed tailnet-only via `tailscale serve --bg --http=18082 http://127.0.0.1:18090`.
# GET/HEAD only; HTTP/1.1 + exact Content-Length; no directory listing.
import os
import posixpath
import urllib.parse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "static")
LISTEN = ("127.0.0.1", 18090)
TYPES = {
    ".json": "application/json; charset=utf-8",
    ".sha256": "text/plain; charset=utf-8",
    ".txt": "text/plain; charset=utf-8",
    ".zip": "application/zip",
    ".exe": "application/octet-stream",
    ".png": "image/png",
}


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    server_version = "CursorMirror/1.0"

    def _resolve(self):
        path = urllib.parse.unquote(urllib.parse.urlsplit(self.path).path)
        norm = posixpath.normpath(path)
        parts = [p for p in norm.split("/") if p not in ("", ".", "..")]
        return os.path.join(ROOT, *parts) if parts else ROOT

    def _send(self, code, ctype, body):
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-cache")
        self.end_headers()
        try:
            self.wfile.write(body)
        except Exception:
            pass

    def _serve(self, head_only):
        full = self._resolve()
        if not os.path.isfile(full):
            self._send(404, "text/plain; charset=utf-8", b"not found\n")
            return
        ext = os.path.splitext(full)[1].lower()
        ctype = TYPES.get(ext, "application/octet-stream")
        size = os.path.getsize(full)
        self.send_response(200)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(size))
        self.send_header("Cache-Control", "no-cache")
        self.end_headers()
        if head_only:
            return
        try:
            with open(full, "rb") as f:
                while True:
                    chunk = f.read(262144)
                    if not chunk:
                        break
                    self.wfile.write(chunk)
        except Exception:
            pass

    def do_GET(self):
        self._serve(False)

    def do_HEAD(self):
        self._serve(True)

    def log_message(self, *args):
        pass


if __name__ == "__main__":
    ThreadingHTTPServer(LISTEN, Handler).serve_forever()
