#!/usr/bin/env python3
"""Download the public level bundles the CDN still serves (cdn-01.contractwarsgame.com/standalone/Levels/<map>[ _add].unity3d
+ .meta) into ~/Desktop/CW/Unity/_cdn/Levels/ for offline use (LocalContent serves them like the installed Cache). Static files,
no account data. Idempotent: skips files whose size already matches the CDN .meta."""
import json, sys, urllib.request
from pathlib import Path
OUT = Path.home() / "Desktop/CW/Unity/_cdn/Levels"; OUT.mkdir(parents=True, exist_ok=True)
CDN = "http://cdn-01.contractwarsgame.com/standalone/Levels/"
UA = {"User-Agent": "UnityPlayer/4.1.5f1"}
def get(u):
    with urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=120) as r: return r.read()
maps = sys.argv[1:]
for m in maps:
    for name in (m, m + "_add"):
        try: meta = json.loads(get(CDN + name + ".meta"))
        except Exception as e: print(f"{name}: no meta ({type(e).__name__})"); continue
        dst = OUT / (name + ".unity3d")
        if dst.exists() and dst.stat().st_size == meta.get("size"): print(f"{name}: have"); continue
        data = get(CDN + name + ".unity3d")
        dst.write_bytes(data); (OUT / (name + ".meta")).write_text(json.dumps(meta))
        print(f"{name}: {len(data)} bytes (meta {meta.get('size')}) header {data[:8]!r}", flush=True)
