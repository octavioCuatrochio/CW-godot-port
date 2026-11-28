#!/usr/bin/env python3
"""NATIVE_PLAN 1.5: bake the terrain alphamap textures (embedded Unity Texture2D, class 28, in each TerrainData asset) as
imported PNGs, so SceneVisuals no longer decodes `_typelessdata` hex and flips/upload the image on every load.

Decoding is exactly UnityLoader.BuildRawTexture: ARGB32 (fmt 5, bytes A R G B), RGBA32 (4), RGB24 (3), Alpha8 (1); the
serialized rows are bottom-up (Unity texture space) and the PNG is written top-down (what Godot imports and what the
generated shaders sample), i.e. rows reversed, which is the FlipY SceneVisuals does at load.

Output: CW_Godot/assets/terrain/<data/unity file path without .json>/<texture name, non-alphanumerics -> '_'>.png
        e.g. data/unity/maps/bay5/TerrainData/bay5_terrain.asset.json, 'SplatAlpha 0'
             -> res://assets/terrain/maps/bay5/TerrainData/bay5_terrain.asset/SplatAlpha_0.png
UnityLoader looks exactly there and falls back to the hex decoder when a PNG is missing.

Import settings (second run, after `godot-mono --headless --import .`): mipmaps/generate = the Texture2D's m_MipMap;
process/fix_alpha_border=false (the rest of the project, godot_import_settings.py). wrapMode/filterMode from the asset's
m_TextureSettings are runtime sampler state, applied by the shim's Texture (the control map is Clamp).

Run:  python3 -I _tools/bake_terrain_textures.py            write PNGs + patch .import files that exist
      python3 -I _tools/bake_terrain_textures.py --png-only
Then: cd CW_Godot && godot-mono --headless --import .   (once for the new PNGs)
      python3 -I _tools/bake_terrain_textures.py         (mips/fix_alpha_border)
      godot-mono --headless --import .                   (apply the settings)
"""
import argparse
import glob
import json
import os
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image

CW = Path(__file__).resolve().parent.parent
DATA = CW / "CW_Godot/data/unity"
OUT = CW / "CW_Godot/assets/terrain"


def safe(s):
    return re.sub(r"[^A-Za-z0-9._-]+", "_", s)


def out_png(rel, name):
    """assets/terrain/<rel without .json>/<safe name>.png, the path UnityLoader.BuildRawTexture checks"""
    return OUT / safe(rel[:-len(".json")]) / (safe(name) + ".png")


def decode(tex):
    d = tex["data"]
    w, h, fmt = d["m_Width"], d["m_Height"], d["m_TextureFormat"]
    hexs = d.get("_typelessdata") or ""
    bpp = {5: 4, 4: 4, 3: 3, 1: 1}.get(fmt, 0)
    if bpp == 0:
        raise ValueError(f"texture format {fmt} not decoded ({d.get('m_Name')})")
    n = w * h * bpp
    if len(hexs) < n * 2:
        raise ValueError(f"short data ({len(hexs)} < {n * 2}) for {d.get('m_Name')}")
    raw = np.frombuffer(bytes.fromhex(hexs[:n * 2]), dtype=np.uint8).reshape(h, w, bpp)   # rows bottom-up
    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    if fmt == 5:      # A R G B
        rgba[..., 3] = raw[..., 0]; rgba[..., 0] = raw[..., 1]; rgba[..., 1] = raw[..., 2]; rgba[..., 2] = raw[..., 3]
    elif fmt == 4:    # R G B A
        rgba[...] = raw
    elif fmt == 3:    # R G B
        rgba[..., :3] = raw; rgba[..., 3] = 255
    else:             # Alpha8
        rgba[..., :3] = 255; rgba[..., 3] = raw[..., 0]
    return rgba[::-1]   # PNG rows top-down (the load-time FlipY)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--png-only", action="store_true", help="only write the PNGs (before the first Godot import)")
    a = ap.parse_args()
    files = []
    for p in sorted(glob.glob(str(DATA / "**/*.json"), recursive=True)):
        try:
            d = json.loads(Path(p).read_text())
        except (ValueError, OSError):
            continue
        if isinstance(d, dict) and any(isinstance(v, dict) and v.get("class") == 28 for v in d.get("objects", {}).values()):
            files.append(p)
    wrote = same = patched = missing_import = 0
    for p in files:
        rel = os.path.relpath(p, DATA)
        d = json.loads(Path(p).read_text())
        for tex in d["objects"].values():
            if not isinstance(tex, dict) or tex.get("class") != 28:
                continue
            name = tex["data"].get("m_Name") or "texture"
            dst = out_png(rel, name)
            dst.parent.mkdir(parents=True, exist_ok=True)
            rgba = decode(tex)
            if not dst.exists() or Image.open(dst).tobytes() != rgba.tobytes():
                Image.fromarray(rgba, "RGBA").save(dst)
                wrote += 1
            else:
                same += 1
            if a.png_only:
                continue
            imp = dst.with_name(dst.name + ".import")
            if not imp.exists():
                missing_import += 1
                continue
            s = imp.read_text()
            mip = str(tex["data"].get("m_MipMap", 0)) == "1"
            t = re.sub(r"mipmaps/generate=\w+", "mipmaps/generate=" + ("true" if mip else "false"), s)
            t = t.replace("process/fix_alpha_border=true", "process/fix_alpha_border=false")
            if t != s:
                imp.write_text(t)
                patched += 1
    print(f"{len(files)} TerrainData files; PNG written {wrote}, unchanged {same}; .import patched {patched}"
          + (f"; not imported yet {missing_import} (run `godot-mono --headless --import .` then this tool again)" if missing_import else ""))
    return 0


if __name__ == "__main__":
    sys.exit(main())
