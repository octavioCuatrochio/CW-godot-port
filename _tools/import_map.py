#!/usr/bin/env python3
"""Import a CDN level bundle (downloaded by fetch_cdn_levels.py) into the Godot port, the same way bay7 was:

  python3 -I _tools/import_map.py <map> [<map> ...]

1. patched AssetRipper (_tools/AssetRipper_patched): export the bundle (+ <map>_add if present) twice into _maps/<map>/:
     project/  Unity project (YAML scenes/materials/..., textures png, audio ogg, meshes .asset)  -> unity_to_json.py
     glb/      Primary Content (glTF): the scene glb (+ mesh glbs for content matching)
2. copy into the Godot project: assets/maps/<map>/{scene .glb, Mesh/*.glb, textures/, audio/}
Then run unity_to_json.py (indexes _maps/*/project as extra roots) and a Godot import (see HISTORY.md (PROGRESS)).
"""
import shutil, subprocess, sys, time, urllib.parse, urllib.request
from pathlib import Path

CW = Path.home() / "Desktop/CW"
CDN = CW / "Unity/_cdn/Levels"
WORK = CW / "Unity/_maps"
GODOT = CW / "CW_Godot/assets/maps"
AR = CW / "_tools/AssetRipper_patched"
PORT = 7781


def post(path, **form):
    data = urllib.parse.urlencode(form).encode()
    with urllib.request.urlopen(urllib.request.Request(f"http://localhost:{PORT}{path}", data=data), timeout=3600) as r:
        return r.status


def export(map_name):
    src = WORK / map_name / "in"
    if src.exists(): shutil.rmtree(src)
    src.mkdir(parents=True)
    for n in (map_name, map_name + "_add"):
        f = CDN / (n + ".unity3d")
        if f.exists() and f.stat().st_size > 8 and f.read_bytes()[:8] in (b"UnityWeb", b"UnityRaw"):
            shutil.copy(f, src / f.name)
    if not any(src.iterdir()):
        raise SystemExit(f"{map_name}: no bundle in {CDN}")
    for mode, out in (("UnityProject", "project"), ("PrimaryContent", "glb")):
        dst = WORK / map_name / out
        if dst.exists(): shutil.rmtree(dst)
        post("/Reset"); post("/LoadFolder", Path=str(src)); post(f"/Export/{mode}", Path=str(dst))
        print(f"  {map_name}: {mode} -> {dst}", flush=True)


def install(map_name):
    glb = WORK / map_name / "glb" / "Assets"
    proj = WORK / map_name / "project" / "ExportedProject" / "Assets"
    dst = GODOT / map_name
    if dst.exists(): shutil.rmtree(dst)
    (dst / "Mesh").mkdir(parents=True)
    scenes = list((glb / "SceneHierarchyObject").glob("*.glb"))
    for f in scenes: shutil.copy(f, dst / f.name)
    for f in (glb / "Mesh").glob("*.glb"): shutil.copy(f, dst / "Mesh" / f.name)
    for f in (glb / "TerrainData").glob("*.glb"): shutil.copy(f, dst / f.name)   # baked terrain mesh (SceneVisuals.SetupTerrain)
    n_tex = n_aud = 0
    for ext, sub in ((".png", "textures"), (".ogg", "audio")):
        (dst / sub).mkdir(exist_ok=True)
        for f in proj.rglob("*" + ext):
            rel = f.relative_to(proj)
            out = dst / sub / str(rel).replace("/", "__")     # flat, unique per export path
            shutil.copy(f, out)
            if ext == ".png": n_tex += 1
            else: n_aud += 1
    print(f"  {map_name}: installed {len(scenes)} scene glb, {len(list((dst / 'Mesh').iterdir()))} mesh glb, {n_tex} png, {n_aud} ogg -> {dst}")


def main():
    proc = subprocess.Popen([str(AR / "AssetRipper.GUI.Free"), "--headless", "--port", str(PORT)], cwd=AR,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        for _ in range(120):
            try:
                urllib.request.urlopen(f"http://localhost:{PORT}/", timeout=2); break
            except Exception:
                time.sleep(0.5)
        for m in sys.argv[1:]:
            export(m)
            install(m)
    finally:
        proc.terminate()


if __name__ == "__main__":
    main()
