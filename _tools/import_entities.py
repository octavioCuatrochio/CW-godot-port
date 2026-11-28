#!/usr/bin/env python3
"""Import CDN prefab bundles (weapons, weapon hands/lods, mastering mods; mirrored by fetch_cdn_urls.py into _cdn/Entities)
into the Godot port, one export root per bundle:

  python3 -I _tools/import_entities.py [<bundle stem> ...]      (default: every _cdn/Entities/**/*.unity3d not yet imported)

For each bundle: patched AssetRipper -> _entities/<stem>/{project (Unity project), glb (Primary Content)}; textures, audio
and mesh glbs are copied to CW_Godot/assets/entities/<stem>/. unity_to_json.py then converts _entities/*/project
(prefix entities/<stem>/) and LocalContent serves the bundle's main prefab from data/unity/entities/<stem>/.
Bundles that are installed locally (CWClient Cache: pm, kac_pdw_cs, ...) keep using the main export.
"""
import shutil, subprocess, sys, time, urllib.parse, urllib.request
from pathlib import Path

CW = Path.home() / "Desktop/CW"
SRC = CW / "Unity/_cdn/Entities"
WORK = CW / "Unity/_entities"
GODOT = CW / "CW_Godot/assets/entities"
AR = CW / "_tools/AssetRipper_patched"
PORT = 7782


def post(path, **form):
    data = urllib.parse.urlencode(form).encode()
    with urllib.request.urlopen(urllib.request.Request(f"http://localhost:{PORT}{path}", data=data), timeout=3600) as r:
        return r.status


def one(bundle: Path):
    stem = bundle.stem
    w = WORK / stem
    if (GODOT / stem / ".done").exists():
        return False
    if w.exists(): shutil.rmtree(w)
    (w / "in").mkdir(parents=True)
    shutil.copy(bundle, w / "in" / bundle.name)
    for mode, out in (("UnityProject", "project"), ("PrimaryContent", "glb")):
        post("/Reset"); post("/LoadFolder", Path=str(w / "in")); post(f"/Export/{mode}", Path=str(w / out))
    glb = w / "glb" / "Assets"; proj = w / "project" / "ExportedProject" / "Assets"
    dst = GODOT / stem
    if dst.exists(): shutil.rmtree(dst)
    (dst / "Mesh").mkdir(parents=True)
    for f in (glb / "Mesh").glob("*.glb"): shutil.copy(f, dst / "Mesh" / f.name)
    for f in glb.glob("*.glb"): shutil.copy(f, dst / f.name)                          # top-level skinned objects
    for f in (glb / "PrefabHierarchyObject").glob("*.glb"): shutil.copy(f, dst / f.name)
    for ext, sub in ((".png", "textures"), (".ogg", "audio")):
        (dst / sub).mkdir(exist_ok=True)
        for f in proj.rglob("*" + ext):
            shutil.copy(f, dst / sub / str(f.relative_to(proj)).replace("/", "__"))
    (dst / ".done").write_text("")
    return True


def main():
    want = set(sys.argv[1:])
    bundles = sorted(p for p in SRC.rglob("*.unity3d") if p.stat().st_size > 8 and (not want or p.stem in want))
    proc = subprocess.Popen([str(AR / "AssetRipper.GUI.Free"), "--headless", "--port", str(PORT)], cwd=AR,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    n = 0
    try:
        for _ in range(120):
            try:
                urllib.request.urlopen(f"http://localhost:{PORT}/", timeout=2); break
            except Exception:
                time.sleep(0.5)
        for b in bundles:
            try:
                if one(b): n += 1
            except Exception as e:
                print(f"{b.stem}: FAILED {type(e).__name__}: {e}", flush=True)
            if n and n % 50 == 0: print(f"{n} imported...", flush=True)
    finally:
        proc.terminate()
    print(f"imported {n} bundles")


if __name__ == "__main__":
    main()
