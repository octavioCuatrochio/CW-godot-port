#!/usr/bin/env python3
"""Repair UVs in AssetRipper's glTF export of old-format Unity meshes.

  python3 -I _tools/fix_mesh_uvs.py [--write] [<map> ...]      (default: "base" = the client build (bay7, shared meshes) + every map under Unity/_maps)

Unity 3.x/4.0 meshes serialize m_VertexData with m_Streams only (no per-channel offsets). AssetRipper derives the offsets
as if every stream held a colour channel, so a mesh whose channel mask has UVs but no colour (e.g. 59 = pos, normal, uv0,
uv1, tangent) is read 8 bytes late: the glb's TEXCOORD_0 holds the lightmap UV and TEXCOORD_1 the tangent. Static-batch
combined meshes (parkside, bridge, training ...) are the visible case: leaves with no alpha cut-out, flat trunks.

This decodes the vertex data from the exported .asset (Unity 4 channel order: pos 12, normal 12, colour 4, uv0 8, uv1 8,
tangent 16 bytes, each present per channelMask), matches each glb submesh to its Unity submesh, and rewrites TEXCOORD_0/1
in place (v flipped, as AssetRipper writes them). Positions are checked (x mirrored) before anything is written.
"""
import json, re, struct, sys
from pathlib import Path
import numpy as np

CW = Path.home() / "Desktop/CW"
MAPS = CW / "Unity/_maps"
GODOT = CW / "CW_Godot/assets/maps"
SIZES = [(1, "pos", 12), (2, "nrm", 12), (4, "col", 4), (8, "uv0", 8), (16, "uv1", 8), (32, "tan", 16)]


def read_glb(p):
    b = p.read_bytes()
    n = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20:20 + n])
    bin_off = 20 + n + 8
    return b, j, bin_off


def acc_view(j, i):
    a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]
    k = {"VEC2": 2, "VEC3": 3, "VEC4": 4, "SCALAR": 1}[a["type"]]
    return a, v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride"), k


def read_acc(b, bin_off, j, i):
    a, off, st, k = acc_view(j, i)
    assert a["componentType"] == 5126
    es = 4 * k; st = st or es
    raw = np.frombuffer(b, np.uint8, (a["count"] - 1) * st + es, bin_off + off)
    idx = np.arange(a["count"])[:, None] * st + np.arange(es)[None, :]
    return raw[idx].copy().view(np.float32).reshape(-1, k)


def write_acc(buf, bin_off, j, i, vals):
    a, off, st, k = acc_view(j, i)
    es = 4 * k; st = st or es
    data = np.ascontiguousarray(vals, np.float32).view(np.uint8).reshape(-1, es)
    for r in range(a["count"]):
        o = bin_off + off + r * st
        buf[o:o + es] = data[r].tobytes()
    a["min"] = [float(x) for x in vals.min(0)]; a["max"] = [float(x) for x in vals.max(0)]


def source(asset):
    y = asset.read_text(errors="replace")
    if "m_Streams[0]:" not in y or "m_Channels:" in y:
        return None
    mask = int(re.search(r"m_Streams\[0\]:\n\s+channelMask: (\d+)", y).group(1))
    stride = int(re.search(r"m_Streams\[0\]:\n\s+channelMask: \d+\n\s+offset: \d+\n\s+stride: (\d+)", y).group(1))
    if re.search(r"m_Streams\[1\]:\n\s+channelMask: ([1-9]\d*)", y) or not (mask & 8) or (mask & 4):
        return None   # only the single-stream, UV-without-colour layout is mis-read
    offs, o = {}, 0
    for bit, name, sz in SIZES:
        if mask & bit: offs[name] = o; o += sz
    if o != stride:
        print(f"  skip {asset.name}: mask {mask} sums to {o}, stride {stride}"); return None
    data = bytes.fromhex(re.search(r"_typelessdata: ([0-9a-f]*)", y).group(1))
    V = np.frombuffer(data, np.uint8).reshape(-1, stride)
    f = lambda name, n: V[:, offs[name]:offs[name] + 4 * n].copy().view(np.float32).reshape(-1, n)
    ch = {"pos": f("pos", 3), "nrm": f("nrm", 3) if "nrm" in offs else None, "uv0": f("uv0", 2)}
    if "uv1" in offs: ch["uv1"] = f("uv1", 2)
    subs = [tuple(map(int, m)) for m in re.findall(r"- firstByte: \d+\n\s+indexCount: \d+\n\s+isTriStrip: \d+\n\s+triangleCount: \d+\n\s+firstVertex: (\d+)\n\s+vertexCount: (\d+)", y)]
    if not subs:
        subs = [(0, len(V))]
    return mask, ch, subs


def fix(asset, glb, write):
    src = source(asset)
    if src is None:
        return 0
    mask, ch, subs = src
    b, j, bin_off = read_glb(glb)
    buf = bytearray(b)
    # glb meshes: one per submesh ("SubMesh_i" nodes) or a single mesh holding all submeshes as primitives
    node_mesh = {nd["name"]: nd["mesh"] for nd in j.get("nodes", []) if "mesh" in nd}
    prims = []
    if len(subs) > 1 and all(f"SubMesh_{i}" in node_mesh for i in range(len(subs))):
        prims = [(i, j["meshes"][node_mesh[f"SubMesh_{i}"]]["primitives"][0]) for i in range(len(subs))]
    elif len(j["meshes"]) == 1 and len(j["meshes"][0]["primitives"]) == len(subs):
        prims = list(enumerate(j["meshes"][0]["primitives"]))
    else:
        print(f"  ? {glb.relative_to(CW)}: {len(subs)} submeshes, glb layout not recognised"); return 0
    changed = 0
    for si, pr in prims:
        fv, vc = subs[si]
        at = pr["attributes"]
        P = read_acc(b, bin_off, j, at["POSITION"])
        sp = ch["pos"][fv:fv + vc] * np.array([-1, 1, 1], np.float32)
        # AssetRipper reorders/dedups each submesh's vertices: map glb vertex -> Unity vertex by position, normal and the
        # glb's (mis-read) TEXCOORD_0, which is Unity's uv1 when the offsets were shifted
        def key(pos, nrm, uv):
            return tuple(np.round(pos, 3)) + (tuple(np.round(nrm, 2)) if nrm is not None else ()) + (tuple(np.round(uv, 4)) if uv is not None else ())
        sn = ch["nrm"][fv:fv + vc] * np.array([-1, 1, 1], np.float32) if ch["nrm"] is not None else None
        gn = read_acc(b, bin_off, j, at["NORMAL"]) if "NORMAL" in at and sn is not None else None
        g0 = read_acc(b, bin_off, j, at["TEXCOORD_0"]) if "TEXCOORD_0" in at else None
        if g0 is None: continue
        s1 = None
        if "uv1" in ch: s1 = ch["uv1"][fv:fv + vc].copy(); s1[:, 1] = 1 - s1[:, 1]
        s0 = ch["uv0"][fv:fv + vc].copy(); s0[:, 1] = 1 - s0[:, 1]
        lut0 = {key(sp[i], sn[i] if gn is not None else None, s0[i]): i for i in range(vc)}
        if all(key(P[r], gn[r] if gn is not None else None, g0[r]) in lut0 for r in range(len(P))):
            # TEXCOORD_0 already is Unity uv0; TEXCOORD_1 must be uv1 too (where uv0 == uv1 the shifted read looks right
            # for UV0 but TEXCOORD_1 then holds the tangent)
            g1 = read_acc(b, bin_off, j, at["TEXCOORD_1"]) if "TEXCOORD_1" in at else None
            if g1 is None or s1 is None: continue
            l1 = {key(sp[i], sn[i] if gn is not None else None, s0[i]): i for i in range(vc)}
            m1 = [l1.get(key(P[r], gn[r] if gn is not None else None, g0[r])) for r in range(len(P))]
            if any(x is None for x in m1) or np.allclose(g1, s1[np.array(m1)], atol=1e-5): continue
            changed += 1
            if write: write_acc(buf, bin_off, j, at["TEXCOORD_1"], s1[np.array(m1)])
            continue
        if s1 is None: print(f"  ! {glb.name} submesh {si}: uv0 mismatch, no uv1 to match by"); continue
        lut = {key(sp[i], sn[i] if gn is not None else None, s1[i]): i for i in range(vc)}
        m = [lut.get(key(P[r], gn[r] if gn is not None else None, g0[r])) for r in range(len(P))]
        miss = [r for r in range(len(P)) if m[r] is None]
        if miss:
            if len(miss) > max(2, len(P) // 50):
                print(f"  ! {glb.name} submesh {si}: {len(miss)}/{len(P)} vertices unmatched, left as is"); continue
            # a few duplicates rounded apart: nearest Unity vertex by position (then normal)
            for r in miss:
                dd = np.abs(sp - P[r]).max(1)
                if gn is not None: dd = dd + 0.01 * np.abs(sn - gn[r]).max(1)
                m[r] = int(np.argmin(dd))
        m = np.array(m)
        changed += 1
        if write:
            write_acc(buf, bin_off, j, at["TEXCOORD_0"], s0[m])
            if "TEXCOORD_1" in at: write_acc(buf, bin_off, j, at["TEXCOORD_1"], s1[m])
    if changed and write:
        js = json.dumps(j, separators=(",", ":")).encode()
        js += b" " * (-len(js) % 4)
        old_n = struct.unpack("<I", b[12:16])[0]
        body = buf[20 + old_n:]
        out = b[:8] + struct.pack("<I", 12 + 8 + len(js) + len(body)) + struct.pack("<I", len(js)) + b"JSON" + js + bytes(body)
        glb.write_bytes(out)
    if changed:
        print(f"  {'fixed' if write else 'would fix'} {glb.relative_to(CW)}: mask {mask}, {changed} submeshes")
    return changed


def main():
    write = "--write" in sys.argv
    maps = [a for a in sys.argv[1:] if not a.startswith("--")] or ["base"] + sorted(p.name for p in MAPS.iterdir() if p.is_dir())
    total = 0
    pairs = []
    for m in maps:
        if m == "base":   # the client build itself (bay7, weapons, shared meshes): AssetRipper_Export -> assets/models/meshes
            pairs.append((CW / "Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets/Mesh", CW / "CW_Godot/assets/models/meshes"))
        else:
            pairs.append((MAPS / m / "project/ExportedProject/Assets/Mesh", GODOT / m / "Mesh"))
    for adir, gdir in pairs:
        if not adir.is_dir() or not gdir.is_dir(): continue
        for asset in sorted(adir.glob("*.asset")):
            glb = gdir / (asset.stem + ".glb")
            if glb.exists(): total += fix(asset, glb, write)
    print(f"{'fixed' if write else 'would fix'}: {total} submeshes" + ("" if write else "  (dry run; --write to apply)"))


if __name__ == "__main__":
    main()
