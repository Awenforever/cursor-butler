#!/usr/bin/env python3
# cursor-themes-mirror sync: pull the latest GitHub release assets (cursor-butler +
# cursor-themes library) into ./static, verify sha256, rewrite download URLs to the
# tailnet mirror base, replace files atomically. Idempotent: a run with no upstream
# change downloads nothing and writes nothing.
import hashlib
import json
import os
import shutil
import time
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
STATIC = os.path.join(HERE, "static")
TMP = os.path.join(HERE, ".sync-tmp")
LOG = "/home/vive/WorkSpace/runtime/cursor-themes-mirror/sync.log"

MIRROR_BASE = "http://ugreen-nas.taila121a7.ts.net:18082"
LATEST_URL = "https://github.com/Awenforever/cursor-butler/releases/latest/download/latest.json"
THEMES_URL = "https://github.com/Awenforever/cursor-themes/releases/download/library/themes.json"
COMPANIONS_URL = "https://github.com/Awenforever/cursor-themes/releases/download/library/companions.json"
VERIFY_BASE = "http://127.0.0.1:18090"

BUTLER_DIR = os.path.join(STATIC, "cursor-butler")
THEMES_DIR = os.path.join(STATIC, "cursor-themes")
DIST_DIR = os.path.join(THEMES_DIR, "dist")


def log(msg):
    try:
        os.makedirs(os.path.dirname(LOG), exist_ok=True)
        with open(LOG, "a", encoding="utf-8") as f:
            f.write("%s %s\n" % (time.strftime("%Y-%m-%d %H:%M:%S"), msg))
        lines = open(LOG, encoding="utf-8").read().splitlines()
        if len(lines) > 200:
            with open(LOG, "w", encoding="utf-8") as f:
                f.write("\n".join(lines[-200:]) + "\n")
    except Exception:
        pass


def fetch(url, timeout, tries=3):
    last = None
    for i in range(tries):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "cursor-themes-mirror-sync/1.0"})
            with urllib.request.urlopen(req, timeout=timeout) as r:
                return r.read()
        except Exception as e:
            last = e
            if i + 1 < tries:
                time.sleep(2)
    raise last


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def sha256_bytes(b):
    return hashlib.sha256(b).hexdigest()


def basename(url):
    return os.path.basename(urllib.parse.urlsplit(url).path)


def atomic_write(target, data):
    os.makedirs(os.path.dirname(target), exist_ok=True)
    tmp = os.path.join(TMP, "w_" + os.path.basename(target) + ".part")
    with open(tmp, "wb") as f:
        f.write(data)
    os.replace(tmp, target)


def file_ok(path, want_sha, want_size=None):
    if not os.path.isfile(path):
        return False
    if want_size is not None and os.path.getsize(path) != want_size:
        return False
    return sha256_file(path) == want_sha.lower()


def install_asset(url, target, want_sha, want_size, timeout):
    if file_ok(target, want_sha, want_size):
        return False
    data = fetch(url, timeout)
    if want_size is not None and len(data) != want_size:
        raise RuntimeError("size mismatch for %s: got %d want %d" % (os.path.basename(target), len(data), want_size))
    got = sha256_bytes(data)
    if got != want_sha.lower():
        raise RuntimeError("sha256 mismatch for %s: got %s want %s" % (os.path.basename(target), got, want_sha))
    atomic_write(target, data)
    return True


def sync_butler():
    raw = fetch(LATEST_URL, 30)
    doc = json.loads(raw.decode("utf-8"))
    for k in ("version", "setup_url", "setup_sha256", "tray_url", "tray_sha256"):
        if k not in doc:
            raise RuntimeError("latest.json missing field: " + k)
    changed = []
    mirrored = dict(doc)
    for key, sha_key in (("setup_url", "setup_sha256"), ("tray_url", "tray_sha256")):
        name = basename(doc[key])
        if install_asset(doc[key], os.path.join(BUTLER_DIR, name), doc[sha_key], None, 120):
            changed.append(name)
        mirrored[key] = MIRROR_BASE + "/cursor-butler/" + name
    if doc.get("companion_url"):
        cname = basename(doc["companion_url"])
        if install_asset(doc["companion_url"], os.path.join(BUTLER_DIR, cname), doc.get("companion_sha256", ""), None, 420):
            changed.append(cname)
        mirrored["companion_url"] = MIRROR_BASE + "/cursor-butler/" + cname
    if doc.get("paw_url"):
        pname = basename(doc["paw_url"])
        if install_asset(doc["paw_url"], os.path.join(BUTLER_DIR, pname), doc.get("paw_sha256", ""), None, 180):
            changed.append(pname)
        mirrored["paw_url"] = MIRROR_BASE + "/cursor-butler/" + pname
    want = (json.dumps(mirrored, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    lj = os.path.join(BUTLER_DIR, "latest.json")
    cur = open(lj, "rb").read() if os.path.isfile(lj) else b""
    json_changed = cur != want
    if json_changed:
        atomic_write(lj, want)
    keep_exe = {basename(mirrored["setup_url"]), basename(mirrored["tray_url"])}
    if mirrored.get("companion_url"):
        keep_exe.add(basename(mirrored["companion_url"]))
    if mirrored.get("paw_url"):
        keep_exe.add(basename(mirrored["paw_url"]))
    for fn in os.listdir(BUTLER_DIR):
        if fn.lower().endswith(".exe") and fn not in keep_exe:
            os.remove(os.path.join(BUTLER_DIR, fn))
            changed.append("rm " + fn)
    return doc.get("version", "?"), changed, json_changed


def sync_themes():
    raw = fetch(THEMES_URL, 30)
    doc = json.loads(raw.decode("utf-8"))
    themes = doc.get("themes")
    if not isinstance(themes, list):
        raise RuntimeError("themes.json missing themes list")
    changed = []
    mirrored = dict(doc)
    mirrored["themes"] = []
    keep = set()
    for t in themes:
        name = basename(t["zip"])
        keep.add(name)
        if install_asset(t["zip"], os.path.join(DIST_DIR, name), t["sha256"], t.get("size"), 300):
            changed.append(name)
        mt = dict(t)
        mt["zip"] = MIRROR_BASE + "/cursor-themes/dist/" + name
        mirrored["themes"].append(mt)
    want = (json.dumps(mirrored, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    tj = os.path.join(THEMES_DIR, "themes.json")
    cur = open(tj, "rb").read() if os.path.isfile(tj) else b""
    json_changed = cur != want
    if json_changed:
        atomic_write(tj, want)
    # v4.6.0: companions.json (optional; missing upstream release asset is not fatal)
    cn = 0
    try:
        rawc = fetch(COMPANIONS_URL, 30)
        docc = json.loads(rawc.decode("utf-8"))
        comps = docc.get("companions")
        if isinstance(comps, list):
            cn = len(comps)
            mc = dict(docc)
            mc["companions"] = []
            for c in comps:
                one = dict(c)
                if c.get("zip"):
                    zname = basename(c["zip"])
                    keep.add(zname)
                    if install_asset(c["zip"], os.path.join(DIST_DIR, zname), c.get("sha256", ""), c.get("size"), 300):
                        changed.append(zname)
                    one["zip"] = MIRROR_BASE + "/cursor-themes/dist/" + zname
                if c.get("preview"):
                    one["preview"] = MIRROR_BASE + "/cursor-themes/dist/" + basename(c["preview"])
                mc["companions"].append(one)
            wantc = (json.dumps(mc, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
            cj = os.path.join(THEMES_DIR, "companions.json")
            curc = open(cj, "rb").read() if os.path.isfile(cj) else b""
            if curc != wantc:
                atomic_write(cj, wantc)
                json_changed = True
    except Exception as e:
        log("companions.json sync skipped: %s: %s" % (type(e).__name__, e))
    os.makedirs(DIST_DIR, exist_ok=True)
    for fn in os.listdir(DIST_DIR):
        if fn.lower().endswith(".zip") and fn not in keep:
            os.remove(os.path.join(DIST_DIR, fn))
            changed.append("rm " + fn)
    return len(themes), changed, json_changed


def verify_local():
    rels = ["cursor-butler/latest.json", "cursor-themes/themes.json"]
    if os.path.isfile(os.path.join(STATIC, "cursor-themes/companions.json")):
        rels.append("cursor-themes/companions.json")
    for rel in rels:
        with urllib.request.urlopen(VERIFY_BASE + "/" + rel, timeout=5) as r:
            body = r.read()
            if r.status != 200:
                raise RuntimeError("verify %s: HTTP %s" % (rel, r.status))
        disk = open(os.path.join(STATIC, rel), "rb").read()
        if body != disk:
            raise RuntimeError("verify %s: served bytes differ from disk" % rel)


def main():
    os.makedirs(TMP, exist_ok=True)
    try:
        bver, bchanged, bjson = sync_butler()
        tn, tchanged, tjson = sync_themes()
        verify_local()
        if bchanged or bjson or tchanged or tjson:
            msg = "synced: cursor-butler v%s (files=%s json=%s); themes=%d (files=%s json=%s)" % (
                bver, ",".join(bchanged) or "-", bjson, tn, ",".join(tchanged) or "-", tjson)
            log(msg)
            print(msg)
        else:
            print("up-to-date: cursor-butler v%s, themes=%d" % (bver, tn))
    except Exception as e:
        msg = "sync FAILED: %s: %s" % (type(e).__name__, e)
        log(msg)
        print(msg)
        raise SystemExit(1)
    finally:
        shutil.rmtree(TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
