#!/usr/bin/env python3
"""Turn the recorded public CDN responses in CW_Godot/data/server/archive.jsonl into permanent files of the local CDN
mirror ~/Desktop/CW/Unity/_cdn/<path after /standalone/> (the tree LocalContent serves). Static content only: mod/camo icons,
camo texture bundles, images. No network. Never overwrites; reports paths recorded with differing bytes.
  python3 -I _tools/archive_to_cdn.py"""
import base64, collections, hashlib, json
from pathlib import Path

ROOT = Path.home() / "Desktop/CW/Unity/_cdn"
ARCHIVE = Path.home() / "Desktop/CW/CW_Godot/data/server/archive.jsonl"

seen = {}; written = skipped = 0; nbytes = 0; conflicts = []; kinds = collections.Counter()
for line in ARCHIVE.open():
    r = json.loads(line)
    url = r["url"]
    if r["method"] != "GET" or r["status"] != 200 or "/standalone/" not in url or "://cdn" not in url:
        continue
    data = base64.b64decode(r.get("data") or "")
    if not data:
        continue
    rel = url.split("/standalone/", 1)[1].split("?", 1)[0]
    h = hashlib.md5(data).hexdigest()
    if rel in seen:
        if seen[rel] != h: conflicts.append(rel)
        continue
    seen[rel] = h
    dst = ROOT / rel
    kinds[str(Path(rel).parent)] += 1
    if dst.exists() and dst.stat().st_size > 0:
        if hashlib.md5(dst.read_bytes()).hexdigest() != h: conflicts.append(rel + " (differs from existing mirror file)")
        skipped += 1
        continue
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_bytes(data); written += 1; nbytes += len(data)

print(f"written {written} files ({nbytes/1e6:.1f} MB), already present {skipped}, conflicts {len(conflicts)}")
for k, v in kinds.most_common(15): print(f"  {v:5d} {k}")
for c in conflicts[:10]: print("  conflict:", c)
