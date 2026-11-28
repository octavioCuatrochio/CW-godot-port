#!/usr/bin/env python3
"""One-off: put the raw hex m_SubsetIndices strings (static batching) into the existing converted scene JSONs.
unity_to_json.py now keeps them as strings itself; this saves a full re-conversion."""
import json, re
from pathlib import Path
CW = Path.home() / "Desktop/CW"
OUT = CW / "CW_Godot/data/unity"
HDR = re.compile(r"^--- !u!(\d+) &(-?\d+)( stripped)?\s*$", re.M)
SUB = re.compile(r"\n\s*m_SubsetIndices: ([0-9a-fA-F]*)\s*\n")
n = 0
for js in OUT.rglob("*.unity.json"):
    rel = js.relative_to(OUT)
    parts = rel.parts
    if parts[0] == "maps": src = CW / "Unity/_maps" / parts[1] / "project/ExportedProject/Assets" / Path(*parts[2:])
    else: src = CW / "Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets" / rel
    src = src.with_name(src.name[: -len(".json")])
    if not src.exists(): print("no source for", rel); continue
    raw = {}
    sp = HDR.split(src.read_text(errors="ignore"))
    for i in range(1, len(sp), 4):
        m = SUB.search(sp[i + 3])
        if m: raw[sp[i + 1]] = m.group(1)
    d = json.loads(js.read_text()); changed = 0
    for fid, h in raw.items():
        o = d["objects"].get(fid)
        if o and o["data"].get("m_SubsetIndices") != h: o["data"]["m_SubsetIndices"] = h; changed += 1
    if changed: js.write_text(json.dumps(d)); n += changed
    print(rel, len(raw), "renderers with subset data,", changed, "patched")
print("total patched", n)
