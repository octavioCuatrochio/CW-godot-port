#!/usr/bin/env python3
"""Copy everything the launcher shows into CW_Godot/launcherAssets/, so it works before the game is installed.

The launcher (CW_Godot/src/Port/Launcher) runs first, when the game's own content (assets/, data/, the CDN mirror) may
not be there yet; it only reads res://launcherAssets/:
  fonts/     the GUI font (GUIskin's DNC57)
  textures/  the main menu's GUI art (buttons, field strips, panels, checkbox) and the reel's flash / smoke sprites
  models/    the reel's weapon models (<weapon>_weapons.glb, textures embedded)
  data/      each reel weapon's prefab (<weapon>_weapons.prefab.json) and the animation clips it lists (data/clips/)
  cdn_manifest.json, welcome_logo.png   (made by make_launcher_manifest.py / by hand; not touched here)
Re-run after changing the reel's weapons (REEL below = WeaponReel.Weapons) or the launcher's textures; then let Godot
import the new files (godot-mono --headless --import --path CW_Godot).
  python3 -I _tools/make_launcher_assets.py
"""
import json
import shutil
from pathlib import Path

GODOT = Path.home() / "Desktop/CW/CW_Godot"
OUT = GODOT / "launcherAssets"
REEL = ["ak12_cs"]
TEXTURES = [
    # banner / buttons / fields / checkbox (Launcher.cs)
    "adv_fill.png", "box_back.png", "dropdown_back.png", "servername_field.png",
    "!new_mainmenubutt_idle.png", "!new_mainmenubutt_over.png", "!new_mainmenubutt_locked.png",
    "button_fastgame_idle.png", "button_fastgame_over.png",
    "button_check_idle.png", "button_check_on_idle.png",
    # the reel's effects (WeaponReel.cs)
    "pistol_muzzleflash.png", "smoke_0.png", "smoke.png",
]
FONTS = ["DNC57_0.otf"]


def copy(src: Path, dst: Path):
    if not src.exists():
        raise SystemExit(f"missing: {src}")
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return dst.stat().st_size


total = 0
for t in TEXTURES:
    total += copy(GODOT / "assets/textures" / t, OUT / "textures" / t)
for f in FONTS:
    total += copy(GODOT / "assets/fonts" / f, OUT / "fonts" / f)
clips = 0
for w in REEL:
    total += copy(GODOT / f"assets/entities/{w}/{w}_weapons.glb", OUT / f"models/{w}_weapons.glb")
    prefab = GODOT / f"data/unity/entities/{w}/{w}_weapons.prefab.json"
    total += copy(prefab, OUT / f"data/{w}_weapons.prefab.json")
    for o in json.loads(prefab.read_text())["objects"].values():
        if o.get("type") != "Animation":
            continue
        for a in o["data"].get("m_Animations", []):
            g = a.get("guid")
            src = GODOT / f"data/unity/clips/{g}.json"
            if g and src.exists():
                total += copy(src, OUT / f"data/clips/{g}.json")
                clips += 1
print(f"{len(TEXTURES)} textures, {len(FONTS)} font, {len(REEL)} weapon(s), {clips} clips -> {OUT} ({total / 1e6:.1f} MB)")
