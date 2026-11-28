#!/usr/bin/env python3
"""NATIVE_PLAN 1.3: copy the CDN textures the game downloads at runtime (data/webbundles/<sha1>/*.png, extracted from the
recorded bundles) into res://assets/cdn/<sha1>/**, so the port loads imported Godot textures instead of decoding PNGs with
Image.LoadFromFile at load time.

The import settings come from the Unity TextureImporter that AssetRipper wrote next to each texture when the bundle was
exported (Unity/_bundles_web/<sha1>/export/ExportedProject/Assets/<file>.meta):
  - mipmaps/generate = TextureImporter.mipmaps.enableMipMap
  - process/fix_alpha_border = false (the rest of the project's textures, godot_import_settings.py: Unity uploads texels
    unchanged, Godot otherwise rewrites the RGB of low-alpha pixels)
filterMode/wrapMode/linearTexture are Unity sampler state, not import settings: Godot 4 carries filter/repeat on the
shader uniform (arb2gd.py emits filter_linear_mipmap, repeat_enable), and the shim's Texture keeps the Unity values.
All 150 CDN textures are filterMode 1 (Bilinear), wrapMode 0 (Repeat), linearTexture 0 (sRGB), so nothing differs there.

Run:  python3 -I _tools/import_cdn_textures.py          copy + patch .import files that already exist
      python3 -I _tools/import_cdn_textures.py --copy-only
Then import the new files once:  cd CW_Godot && godot-mono --headless --import .
Run the tool again after that first import to apply the mip/fix_alpha_border settings, then import once more.
"""
import argparse
import json
import re
import shutil
import sys
from pathlib import Path

CW = Path(__file__).resolve().parent.parent
BUNDLES = CW / "CW_Godot/data/webbundles"
EXPORT = CW / "Unity/_bundles_web"
OUT = CW / "CW_Godot/assets/cdn"


def meta_settings(sha1, file):
    """Unity TextureImporter values for this texture, from the AssetRipper export's .meta"""
    m = EXPORT / sha1 / "export/ExportedProject/Assets" / (file + ".meta")
    if not m.exists():
        return None
    s = m.read_text(errors="ignore")
    def g(pat, default=None):
        r = re.search(pat, s)
        return r.group(1) if r else default
    return {
        "mipmaps": g(r"enableMipMap: (\d)", "0") == "1",
        "filter": int(g(r"filterMode: (\d)", "1")),
        "wrap": int(g(r"wrapMode: (\d)", "0")),
        "linear": int(g(r"linearTexture: (\d)", "0")) == 1,
        "aniso": int(g(r"aniso: (\d)", "1")),
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--copy-only", action="store_true", help="only copy the PNGs (before the first Godot import)")
    a = ap.parse_args()
    copied = same = patched = missing_meta = missing_import = 0
    for idx in sorted(BUNDLES.glob("*/index.json")):
        sha1 = idx.parent.name
        d = json.loads(idx.read_text())
        for asset in d.get("assets", []):
            if asset.get("kind") != "texture":
                continue
            name, file = asset["name"], asset["file"]
            src = idx.parent / file
            dst = OUT / sha1.lower() / file
            dst.parent.mkdir(parents=True, exist_ok=True)
            if not dst.exists() or dst.stat().st_size != src.stat().st_size or dst.read_bytes() != src.read_bytes():
                shutil.copy2(src, dst)
                copied += 1
            else:
                same += 1
            if a.copy_only:
                continue
            st = meta_settings(sha1, file)
            if st is None:
                missing_meta += 1
                continue
            imp = dst.with_name(dst.name + ".import")
            if not imp.exists():
                missing_import += 1
                continue
            s = imp.read_text()
            t = re.sub(r"mipmaps/generate=\w+", "mipmaps/generate=" + ("true" if st["mipmaps"] else "false"), s)
            t = t.replace("process/fix_alpha_border=true", "process/fix_alpha_border=false")
            if t != s:
                imp.write_text(t)
                patched += 1
    print(f"copied {copied}, unchanged {same}; .import patched {patched}"
          + (f"; no Unity meta {missing_meta}" if missing_meta else "")
          + (f"; not imported yet {missing_import} (run `godot-mono --headless --import .` then this tool again)" if missing_import else ""))
    return 0


if __name__ == "__main__":
    sys.exit(main())
