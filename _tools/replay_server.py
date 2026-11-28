#!/usr/bin/env python3
"""Local stand-in for the dead Contract Wars servers, so the ORIGINAL client (Wine) can run offline for reference captures.

    _tools/replay_server.py [--port 80] [--moder]

Run it only inside the capture sandbox (_tools/original_sandbox.sh): there gw-01/cdn-01.contractwarsgame.com resolve to
127.0.0.1 and there is no other network, so nothing reaches the live servers.

Answers like the port's own offline layer (CW_Godot/src/Port/WebArchive.cs + LocalContent.cs), same data:
  * gw-01 API: the recorded responses in CW_Godot/data/server/archive.jsonl, matched like WebArchive.Find (same method,
    path and parameter names; most equal parameter values, then same body; later recordings win ties).
  * ?action=load / idload: the local profile store (data/server/profile_local.json, else the recorded load), like
    LocalDataServer. --moder serves it with data.permission = 2 (Moder): ONLY so the original's console `leakstart`
    (a "Developer Test Server" listen server) lets its own host in (ServerLoad drops Player/Tester there). Test harness only.
  * cdn-01: files mirrored in _cdn/ (path after /standalone/); bundles from the install's Cache (4-byte StandaloneCacher
    prefix stripped, as LocalContent does); `.meta` of Cache bundles = {"size": n} (as LocalContent does).
Misses are logged to stderr with the full request (to record them later with the port's record mode, reads only).
"""
import base64, json, os, sys, threading, urllib.parse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

CW = Path.home() / "Desktop/CW"
ARCHIVE = CW / "CW_Godot/data/server/archive.jsonl"
PROFILE = CW / "CW_Godot/data/server/profile_local.json"
CDN = CW / "Unity/_cdn"
CACHE = Path.home() / ".wine/drive_c/Games/CWClient/Cache"
VOLATILE = {"expire", "sig"}
MODER = "--moder" in sys.argv


def query(q):
    d = {}
    for p in q.lstrip("?").split("&"):
        if not p: continue
        k, _, v = p.partition("=")
        if k not in VOLATILE: d[k] = v
    return d


ENTRIES = []
for line in ARCHIVE.read_text().splitlines():
    if not line.strip(): continue
    try: r = json.loads(line)
    except json.JSONDecodeError: continue
    u = urllib.parse.urlsplit(r["url"])
    ENTRIES.append({"method": r["method"], "host": u.netloc, "path": u.path, "query": query(u.query), "body": r.get("body", ""),
                    "status": r["status"], "message": r.get("message", "OK"), "headers": r.get("headers", []),
                    "data": base64.b64decode(r.get("data", ""))})
LOCK = threading.Lock()


def find(method, path, q, bodies):
    best, best_score = None, -1
    for e in ENTRIES:
        if e["method"] != method or e["path"] != path or len(e["query"]) != len(q) or not all(k in e["query"] for k in q): continue
        score = 2 * sum(1 for k, v in q.items() if e["query"][k] == v) + (1 if e["body"] in bodies else 0)
        if score >= best_score: best, best_score = e, score
    return best


def profile():
    if PROFILE.exists(): p = json.loads(PROFILE.read_text())
    else:
        recs = [e for e in ENTRIES if e["query"].get("action") == "load" and e["status"] == 200]
        if not recs: return None
        rec = recs[-1]
        p = json.loads(rec["data"])
    if MODER: p.setdefault("data", {})["permission"] = 2
    return json.dumps(p).encode()


class H(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, fmt, *args): pass

    def reply(self, status, message, headers, data):
        self.send_response(status, message)
        for k, v in headers:
            if k.lower() in ("transfer-encoding", "content-length", "connection", "content-encoding"): continue
            self.send_header(k, v)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def handle_any(self, method):
        n = int(self.headers.get("Content-Length") or 0)
        raw = self.rfile.read(n) if n else b""
        u = urllib.parse.urlsplit(self.path)
        host = (self.headers.get("Host") or "").split(":")[0]
        q = query(u.query)
        if host.startswith("cdn"):
            return self.cdn(u.path)
        action = urllib.parse.unquote(q.get("action", ""))
        if action in ("load", "idload"):
            p = profile()
            if p is not None: return self.reply(200, "OK", [("content-type", "text/html")], p)
        bodies = {base64.b64encode(raw).decode() if raw else "", raw.decode("utf-8", "replace")}
        with LOCK: e = find(method, u.path, q, bodies)
        if e is None:
            print(f"[replay] MISS {method} http://{host}{self.path} body={raw[:200]!r}", file=sys.stderr, flush=True)
            return self.reply(404, "Not Found", [], b"")
        print(f"[replay] {method} {host}{u.path} {action or ''} -> {e['status']} ({len(e['data'])} bytes)", file=sys.stderr, flush=True)
        self.reply(e["status"], e["message"], e["headers"], e["data"])

    def cdn(self, path):
        rel = path.split("/standalone/", 1)[1] if "/standalone/" in path else path.lstrip("/")
        name = Path(rel).name
        stem, ext = os.path.splitext(name)
        cache = CACHE / (stem + ".unity3d")
        mirror = CDN / rel
        if ext in (".unity3d", ".meta") and cache.exists():
            if ext == ".meta": data = json.dumps({"size": cache.stat().st_size}).encode()
            else: data = cache.read_bytes()[4:]
        elif mirror.exists(): data = mirror.read_bytes()
        else:
            with LOCK: e = find("GET", path, {}, {""})
            if e is None:
                print(f"[replay] CDN MISS {path}", file=sys.stderr, flush=True)
                return self.reply(404, "Not Found", [], b"")
            data = e["data"]
        print(f"[replay] CDN {rel} ({len(data)} bytes)", file=sys.stderr, flush=True)
        self.reply(200, "OK", [("content-type", "application/octet-stream")], data)

    def do_GET(self): self.handle_any("GET")
    def do_POST(self): self.handle_any("POST")


if __name__ == "__main__":
    port = int(sys.argv[sys.argv.index("--port") + 1]) if "--port" in sys.argv else 80
    print(f"[replay] {len(ENTRIES)} recorded responses, moder={MODER}, port {port}", file=sys.stderr, flush=True)
    ThreadingHTTPServer(("127.0.0.1", port), H).serve_forever()
