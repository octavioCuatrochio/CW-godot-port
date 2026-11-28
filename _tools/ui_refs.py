#!/usr/bin/env python3
"""Serialized fields of a game MonoBehaviour (by script class name) with Unity refs resolved to Godot resources.
Source for the native UI scenes (CW_Godot/ui/*.tscn): every texture/font/sound a form uses comes from here.
  _tools/venv/bin/python -I _tools/ui_refs.py KillsGUI [--json]
Searches the build scene and every prefab in CW_Godot/data/unity."""
import json, sys, glob, os

ROOT = os.path.expanduser("~/Desktop/CW/CW_Godot/data/unity/")
G = json.load(open(ROOT + "guid_index.json"))


def res(v):
    if isinstance(v, dict) and "guid" in v:
        e = G.get(v["guid"])
        return (e.get("res") or e.get("path")) if e else f"<unresolved {v['guid']}>"
    if isinstance(v, dict) and v.get("fileID") == 0:
        return None
    if isinstance(v, list):
        return [res(x) for x in v]
    if isinstance(v, dict):
        return {k: res(x) for k, x in v.items()}
    return v


def find(cls):
    files = [ROOT + "Scenes/buildplayer-build.unity.json"] + glob.glob(ROOT + "**/*.prefab.json", recursive=True)
    for f in files:
        try:
            objs = json.load(open(f))["objects"]
        except Exception:
            continue
        for k, o in objs.items():
            if o.get("type") != "MonoBehaviour":
                continue
            sc = (o.get("data") or {}).get("m_Script") or {}
            p = (G.get(sc.get("guid"), {}) or {}).get("path", "")
            if os.path.basename(p) == cls + ".cs":
                yield os.path.relpath(f, ROOT), k, o["data"]


if __name__ == "__main__":
    cls = sys.argv[1]
    for f, k, d in find(cls):
        out = {n: res(v) for n, v in d.items() if not n.startswith("m_")}
        if "--json" in sys.argv:
            print(json.dumps({"file": f, "id": k, "fields": out}))
            continue
        print(f"== {f} #{k}")
        for n, v in out.items():
            s = json.dumps(v)
            print(f"  {n}: {s if len(s) < 300 else s[:300] + '...'}")
