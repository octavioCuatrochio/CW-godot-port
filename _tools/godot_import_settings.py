#!/usr/bin/env python3
"""Make Godot import animations exactly (no lossy optimizer, keep constant tracks) for our generated glbs.
Run after Godot has created the .import files, then re-run `godot --headless --import .`."""
from pathlib import Path
import re
G = Path(__file__).resolve().parent.parent / "CW_Godot/assets"
n = 0
for d in ["models/add", "models/animated", "scenes"]:
    for f in (G / d).glob("*.glb.import"):
        s = f.read_text()
        s2 = s.replace("animation/remove_immutable_tracks=true", "animation/remove_immutable_tracks=false")
        s2 = re.sub(r"^_subresources=.*$", '_subresources={"nodes": {"PATH:AnimationPlayer": {"optimizer/enabled": false}}}', s2, flags=re.M)
        if s2 != s:
            f.write_text(s2); n += 1
print(f"updated {n} .import files")

# Lightmaps are RGBM (alpha = multiplier, mostly < 0.1): Godot's fix_alpha_border rewrites the RGB of low-alpha pixels,
# which Unity never does. Turn it off for every texture referenced by a scene's LightmapSettings (class 157).
import json
U = G.parent / "data/unity"
idx = json.loads((U / "guid_index.json").read_text())
lm_res = set()
for sc in list(U.glob("Scenes/*.unity.json")) + list(U.glob("maps/*/Scenes/*.unity.json")) + list(U.glob("web/*/Scenes/*.unity.json")):
    for o in json.loads(sc.read_text())["objects"].values():
        if o["class"] != 157: continue
        for lm in o["data"].get("m_Lightmaps") or []:
            for v in lm.values():
                e = idx.get(v.get("guid")) if isinstance(v, dict) else None
                if e and e.get("res"): lm_res.add(e["res"])
m = 0
for res in sorted(lm_res):
    f = G.parent / (res[len("res://"):] + ".import")
    if not f.exists(): continue
    s = f.read_text(); s2 = s.replace("process/fix_alpha_border=true", "process/fix_alpha_border=false")
    if s2 != s: f.write_text(s2); m += 1
print(f"lightmaps: {len(lm_res)} referenced, {m} .import files updated (fix_alpha_border off)")

# ---- texture mipmaps as in Unity: each texture's own .meta `enableMipMap` (Godot only switches mipmaps on for "3D" textures
# in the editor; the port binds textures at runtime, so without this every 3D texture was sampled without mipmaps)
import re as _re
CWR = G.parent.parent
idx = json.loads((G.parent / "data/unity/guid_index.json").read_text())
want = {}
for g, e in idx.items():
    if not isinstance(e, dict) or e.get("kind") != "texture" or not str(e.get("res", "")).startswith("res://"): continue
    p = e["path"]; parts = p.split("/")
    if parts[0] == "maps": meta = CWR / "Unity/_maps" / parts[1] / "project/ExportedProject/Assets" / "/".join(parts[2:])
    elif parts[0] == "entities": meta = CWR / "Unity/_entities" / parts[1] / "project/ExportedProject/Assets" / "/".join(parts[2:])
    else: meta = CWR / "Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets" / p
    meta = meta.with_name(meta.name + ".meta")
    if not meta.exists(): continue
    m = _re.search(r"\n\s+enableMipMap: (\d)", meta.read_text(errors="ignore"))
    if m: want[e["res"]] = want.get(e["res"], False) or m.group(1) == "1"
changed = 0
for res, mip in want.items():
    f = G.parent / (res[len("res://"):] + ".import")
    if not f.exists(): continue
    s = f.read_text(); t = _re.sub(r"mipmaps/generate=\w+", "mipmaps/generate=" + ("true" if mip else "false"), s)
    if t != s: f.write_text(t); changed += 1
print(f"textures: {len(want)} with a Unity meta, {sum(want.values())} with mipmaps in Unity, {changed} .import files updated")

# ---- fix_alpha_border off for EVERY texture: Godot rewrites the RGB of low-alpha pixels with their neighbours' colours;
# Unity uploads texels unchanged (apitrace: training ground asphalt_destroyed decodes to mean RGB 63 in the original, Godot's
# import was 73 = +16%, because its alpha is a gloss mask that is mostly low).
fa = 0
for f in G.parent.joinpath("assets").rglob("*.import"):
    s = f.read_text(errors="ignore")
    if 'importer="texture"' not in s: continue
    t = s.replace("process/fix_alpha_border=true", "process/fix_alpha_border=false")
    if t != s: f.write_text(t); fa += 1
print(f"textures: fix_alpha_border switched off in {fa} .import files")
