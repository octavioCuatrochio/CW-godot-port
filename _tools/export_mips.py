#!/usr/bin/env python3
"""Write Unity's stored mip levels (<name>.mip<N>.png) next to the canonical texture, for the Texture2D objects whose
raw serialized image (`_typelessdata`) is exported into CW_Godot/data/unity/*.json.

Unity 4 writes the complete mip chain in the image blob: level 0 first, each level (w>>m) x (h>>m) pixels of the texture
format (ARGB32 = BGRA bytes, rows bottom-up). `UnityLoader.UnityMipChain` rebuilds the texture from level 0 + these files
instead of Godot's regenerated chain. Run with a Python that has Pillow:

  python3 _tools/export_mips.py            # writes whatever can be matched to a res:// texture
  python3 _tools/export_mips.py --dry-run

The 23 Texture2D assets currently in data/unity are the terrain control maps embedded in TerrainData (no res:// file), so
a re-export of the real texture assets is needed before this produces files; the tool then applies automatically.
"""
import json
import struct
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
DATA = ROOT / "CW_Godot/data/unity"
PROJ = ROOT / "CW_Godot"

FORMATS = {5: ("BGRA", 4), 4: ("RGBA", 4), 3: ("RGB", 3), 1: ("L", 1)}   # Unity TextureFormat -> (Pillow mode, bpp)


def texture_objects():
    """yield (json file, object key, data dict) for every Texture2D with a serialized image blob"""
    for f in sorted(DATA.rglob("*.json")):
        try:
            d = json.loads(f.read_text())
        except Exception:
            continue
        objs = d.get("objects") if isinstance(d, dict) else None
        if not isinstance(objs, dict):
            continue
        for k, o in objs.items():
            if o.get("type") != "Texture2D":
                continue
            dat = o.get("data") or {}
            if isinstance(dat.get("_typelessdata"), str) and dat.get("_typelessdata"):
                yield f, k, dat


def mip_sizes(w, h, bpp):
    out = []
    while True:
        out.append(max(1, w) * max(1, h) * bpp)
        if w == 1 and h == 1:
            return out
        w, h = max(1, w // 2), max(1, h // 2)


def decode(blob, w, h, mode, bpp, bottom_up=True, swap_rb=False):
    stride = w * bpp
    rows = [blob[y * stride:(y + 1) * stride] for y in range(h)]
    if bottom_up:
        rows.reverse()
    data = b"".join(rows)
    im = Image.frombytes(mode, (w, h), data)
    if swap_rb and mode in ("RGB", "RGBA"):
        r, g, b = im.split()[:3]
        im = Image.merge(im.mode, (b, g, r) + ((im.split()[3],) if mode == "RGBA" else ()))
    return im


def main():
    dry = "--dry-run" in sys.argv
    gi = json.loads((DATA / "guid_index.json").read_text())
    by_name = {}
    for g, v in gi.items():
        if v.get("kind") == "texture" and v.get("res"):
            by_name.setdefault(v.get("name") or "", []).append(v)

    exported = embedded = missing = 0
    for f, key, dat in texture_objects():
        w, h = int(dat.get("m_Width") or 0), int(dat.get("m_Height") or 0)
        fmt = int(dat.get("m_TextureFormat") or 0)
        if w <= 0 or h <= 0 or fmt not in FORMATS:
            continue
        if not int(dat.get("m_MipMap") or 0):
            continue
        name = dat.get("m_Name") or ""
        cands = by_name.get(name) or []
        if len(cands) != 1:
            embedded += 1
            continue
        res = cands[0]["res"]
        rel = res[len("res://"):]
        base = PROJ / rel
        if not base.exists():
            missing += 1
            continue
        mode, bpp = FORMATS[fmt]
        blob = bytes.fromhex(dat["_typelessdata"])
        sizes = mip_sizes(w, h, bpp)
        if sum(sizes) > len(blob):
            print(f"skip {name}: image blob {len(blob)} < mip chain {sum(sizes)}")
            missing += 1
            continue
        # level 0 order: compare the candidates against the canonical PNG
        ref = Image.open(base).convert("RGBA")
        ref.load()
        best = None
        for bottom_up in (True, False):
            for swap in (False, True):
                im = decode(blob[:sizes[0]], w, h, mode, bpp, bottom_up, swap).convert("RGBA")
                if im.size != ref.size:
                    continue
                px = list(zip(im.getdata(), ref.getdata()))
                mae = sum(abs(a[0] - b[0]) + abs(a[1] - b[1]) + abs(a[2] - b[2]) for a, b in px[::max(1, len(px) // 4096)]) / max(1, len(px[::max(1, len(px) // 4096)]))
                if best is None or mae < best[0]:
                    best = (mae, bottom_up, swap)
        bottom_up, swap = (True, False) if best is None else (best[1], best[2])
        stem = base.with_suffix("")
        ext = base.suffix
        off = 0
        for m, size in enumerate(sizes):
            if m == 0:
                off += size
                continue
            mw, mh = max(1, w >> m), max(1, h >> m)
            im = decode(blob[off:off + size], mw, mh, mode, bpp, bottom_up, swap).convert("RGBA")
            off += size
            out = Path(f"{stem}.mip{m}{ext}")
            if not dry:
                im.save(out)
            exported += 1
        print(f"{name}: {len(sizes)} levels -> {stem}.mip1{ext}.. (order match MAE {best[0] if best else '?'})")
    print(f"exported {exported} mip files; {embedded} embedded textures without a res:// file; {missing} missing canonical PNG")
    if embedded:
        print("note: embedded TerrainData control textures have no res:// file (they are uploaded from memory); a texture"
              " re-export is needed for their stored mips (see PLAN B4).")


if __name__ == "__main__":
    main()
