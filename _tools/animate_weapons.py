#!/usr/bin/env python3
"""Embed the original weapon-part clips (slide, magazine, switches...) into the weapon glbs.
Clips = the Animation component on the weapon prefab root (resolved by GUID, see unity_anim.py).
In:  CW_Godot/assets/models/weapons/<name>.glb  (AssetRipper)   Out: CW_Godot/assets/models/animated/<name>.glb
"""
import re, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import unity_anim
from cwlib import read_glb, write_glb, GODOT, UNITY

WEAPONS = ["pm_weapons", "kac_pdw_cs_weapons", "kac_pdw_cs_weapons_0"]
OUT = GODOT / "models/animated"

for name in WEAPONS:
    j, b = read_glb(GODOT / "models/weapons" / f"{name}.glb")
    objs = unity_anim._docs(UNITY / f"{name}.prefab")
    # the prefab root = the Transform with no father
    gos = [re.search(r"m_GameObject: \{fileID: (\d+)", b).group(1) for c, b in objs.values()
           if c == "4" and "m_Father: {fileID: 0}" in b]
    assert len(gos) == 1, gos
    root_name = re.search(r"m_Name: (.*)", objs[gos[0]][1]).group(1).strip()
    scene_roots = set(range(len(j["nodes"]))) - {c for n in j["nodes"] for c in n.get("children", [])}
    root = [i for i in scene_roots if j["nodes"][i]["name"] == root_name]
    assert len(root) == 1, (name, root_name)
    print(f"{name}: root '{root_name}'")
    buf = bytearray(b)
    _, clips = unity_anim.owner_clips(f"{name}.prefab", root_name)
    unity_anim.add_clips(j, buf, root[0], clips)
    j["buffers"][0]["byteLength"] = len(buf)
    OUT.mkdir(parents=True, exist_ok=True)
    write_glb(OUT / f"{name}.glb", j, bytes(buf))
