#!/usr/bin/env python3
"""Export Unity ProjectSettings (tags/layers, time, physics, input axes, quality) to CW_Godot/data/project_settings.json."""
import json, re, struct, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import cwlib as L

PS = L.UNITY.parent / "ProjectSettings"
def scalar(s, key, cast=float):
    m = re.search(r"\n\s*" + re.escape(key) + r": ([^\n]*)", s)
    return cast(m.group(1).strip()) if m else None
def vec(s, key):
    m = re.search(re.escape(key) + r": \{([^}]*)\}", s)
    return [float(v) for v in re.findall(r"[xyzw]: ([^,}\s]+)", m.group(1))]

tm = (PS / "TagManager.asset").read_text()
tags = [L.yaml_str(t) for t in re.findall(r"\n  - (.*)", tm.split("tags:")[1].split("\n  Builtin Layer 0")[0])]
layers = [""] * 32
for kind, idx, name in re.findall(r"(Builtin|User) Layer (\d+):(.*)", tm):
    layers[int(idx)] = name.strip()

t = (PS / "TimeManager.asset").read_text()
d = (PS / "DynamicsManager.asset").read_text()
mx = re.search(r"m_LayerCollisionMatrix: ([0-9a-f]+)", d).group(1)
rows = list(struct.unpack("<32I", bytes.fromhex(mx)))

inp = (PS / "InputManager.asset").read_text()
axes = []
for blk in inp.split("  - serializedVersion: 3\n")[1:]:
    a = {}
    for k, v in re.findall(r"\n?\s{4}(\w+): ?([^\n]*)", blk):
        a[k] = v.strip()
    axes.append(a)

qs = (PS / "QualitySettings.asset").read_text()
quality = {"current": scalar(qs, "m_CurrentQuality", int), "levels": []}
for blk in qs.split("  m_PerPlatformDefaultQuality:")[0].split("  - serializedVersion: 2\n")[1:]:   # the per-platform map is AssetRipper-made (lists platforms newer than Unity 4)
    lv = {}
    for k, v in re.findall(r"\n?\s{4}(\w+): ?([^\n]*)", blk):
        v = v.strip()
        if k == "excludedTargetPlatforms": continue
        try: lv[k] = int(v)
        except ValueError:
            try: lv[k] = float(v)
            except ValueError: lv[k] = v
    quality["levels"].append(lv)

out = {
    "quality": quality,
    "tags": [x for x in tags if x],
    "layers": layers,
    "time": {"fixedDeltaTime": scalar(t, "Fixed Timestep"), "maximumDeltaTime": scalar(t, "Maximum Allowed Timestep")},
    "physics": {"gravity": vec(d, "m_Gravity"), "bounceThreshold": scalar(d, "m_BounceThreshold"), "sleepVelocity": scalar(d, "m_SleepVelocity"),
                "maxAngularVelocity": scalar(d, "m_MaxAngularVelocity"), "solverIterationCount": scalar(d, "m_SolverIterationCount", int),
                "raycastsHitTriggers": scalar(d, "m_RaycastsHitTriggers", int),
                "layerCollisionMatrix": rows, "layerCollisionMatrixNote": "m_LayerCollisionMatrix: bit j of row i set = layers i and j COLLIDE (CW uses a hand-made matrix: capsules collide only with terrain/triggers/physics/physics_move, ragdolls also with outdoor; the earlier 'ignore bits' reading made players stick in render meshes and never touch the ground)"},
    "input": axes,
}
dst = L.GODOT.parent / "data" / "project_settings.json"
dst.parent.mkdir(parents=True, exist_ok=True)
dst.write_text(json.dumps(out, indent=1))
print(f"{len(out['tags'])} tags, layers {[l for l in layers if l]}, {len(axes)} input axes, time {out['time']}")
for i in range(32):
    if rows[i]: print(f"  layer {i:2d} {layers[i]:16s} ignores: {[layers[j] or j for j in range(32) if rows[i] >> j & 1]}")
