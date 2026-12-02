#!/usr/bin/env python3
"""Write the launcher's CDN file manifest (CW_Godot/launcherAssets/cdn_manifest.json) from the local CDN mirror (Unity/_cdn).

The launcher (CW_Godot/src/Port/Launcher) checks each listed file exists in the player's CDN folder with the listed size
and downloads the missing / wrong-sized ones from the original CDN (cdn-01.contractwarsgame.com/standalone/<path>).
Only files the CDN actually served are listed: anything in _cdn/missing.txt (404s, copied in from the install Cache
instead) is left out. Level .meta files get size -1 (any size): fetch_cdn_levels.py re-serialises them, so the mirror's
bytes differ from the CDN's.
  python3 -I _tools/make_launcher_manifest.py
"""
import json
from pathlib import Path

ROOT = Path.home() / "Desktop/CW/Unity/_cdn"
OUT = Path.home() / "Desktop/CW/CW_Godot/launcherAssets/cdn_manifest.json"
BASE = "http://cdn-01.contractwarsgame.com/standalone/"

missing = set()
mf = ROOT / "missing.txt"
if mf.exists():
    for line in mf.read_text().splitlines():
        url = line.split(" ", 1)[-1].strip()
        if "/standalone/" in url:
            missing.add(url.split("/standalone/", 1)[1].split("?")[0])

files = []
skipped = 0
for p in sorted(ROOT.rglob("*")):
    if not p.is_file() or p.name in ("missing.txt", "entities_urls.txt") or p.name.endswith(".part"):
        continue
    rel = p.relative_to(ROOT).as_posix()
    if rel in missing:
        skipped += 1
        continue
    size = -1 if rel.endswith(".meta") else p.stat().st_size
    files.append([rel, size])

OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_text(json.dumps({"base": BASE, "files": files}, separators=(",", ":")) + "\n")
total = sum(s for _, s in files if s > 0)
print(f"{len(files)} files, {total / 1e6:.1f} MB -> {OUT} ({skipped} local-only files left out)")
