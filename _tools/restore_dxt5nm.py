#!/usr/bin/env python3
"""Restore Unity's DXT5nm channel layout in the exported normal maps.

    python3 -I _tools/restore_dxt5nm.py          (then re-import in Godot)

Unity 4 stores normal maps as DXT5nm: x in alpha, y in green; its compiled programs (which the port runs 1:1) read
`.wy`. AssetRipper's TextureConverter.UnpackNormal turns them into plain RGB normal maps: it SWAPS red and alpha and
recomputes blue. So in our PNGs red = x and alpha = the original red. This swaps red and alpha back (blue stays the
recomputed z; DXT5nm programs never read it). Applies to every texture whose Unity .meta has textureType 1 (normal map).
Idempotent: processed files are listed in CW_Godot/data/unity/dxt5nm_restored.txt and skipped next time.
"""
import json, re, sys
from pathlib import Path
from PIL import Image

CW = Path.home() / "Desktop/CW"
G = CW / "CW_Godot"
idx = json.loads((G / "data/unity/guid_index.json").read_text())
done_file = G / "data/unity/dxt5nm_restored.txt"
done = set(done_file.read_text().split("\n")) if done_file.exists() else set()
res = set()
for g, e in idx.items():
    if isinstance(e, dict) and e.get("kind") == "texture" and (e.get("import") or {}).get("textureType") == "1":
        r = e.get("res", "")
        if r.startswith("res://"): res.add(r)
n = 0
for r in sorted(res):
    if r in done: continue
    p = G / r[len("res://"):]
    if not p.exists(): continue
    im = Image.open(p)
    if im.mode != "RGBA": im = im.convert("RGBA")
    rr, gg, bb, aa = im.split()
    Image.merge("RGBA", (aa, gg, bb, rr)).save(p)
    done.add(r); n += 1
done_file.write_text("\n".join(sorted(x for x in done if x)) + "\n")
print(f"{len(res)} normal maps, {n} restored now")
