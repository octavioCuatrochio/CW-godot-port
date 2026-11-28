#!/usr/bin/env python3
"""Bake data/unity/**/*.json into the compact binary tree UnityLoader's JVal reads (NATIVE_PLAN 1.2).

Each output file is the same JSON tree in a pre-parsed form: a string table (keys and string values, deduplicated) and
nodes addressed by absolute byte offsets, so the C# loader never parses text. Format (little-endian), mirrored by
CW_Godot/src/Port/Loading/JVal.cs:

    "CWB2" u32 stringCount (u32 length + UTF-8 bytes)* u32 rootOffset   node*
    node = 0 null | 1 false | 2 true | 3 i64 | 4 f64 | 5 string (u32 index)
         | 6 array  (u32 count, count * u32 child offset)
         | 7 object (u32 count, count * (u32 key index, u32 child offset))
         | 8 f64 array (u32 count, count * f64)   | 9 i32 array (u32 count, count * i32)
    Arrays whose elements are all numbers use 8/9 (the loader reads them as numbers): compact, and clip files are mostly
    numbers. i32 arrays hold integers within int32 (the loader's int path); everything else stays f64, so values are the
    exact JSON doubles.

Children are written before their parent, so the reader never skips a node. Object key order is the JSON order.
Numbers stay integer (i64) where the JSON has an integer and double otherwise, exactly what the loader reads.

    _tools/bake_unity_data.py [--data DIR] [--out DIR] [--only GLOB] [--force]

Existing outputs newer than their JSON are skipped (re-run is cheap). The check that the baked tree equals the JSON
tree is the `--cw-selftest @<when>:unitydata` case in the C# game (see SelfTest.cs).
"""
import argparse
import fnmatch
import json
import os
import struct
import sys
import time

MAGIC = b"CWB2"

def collect_strings(v, ids):
    if isinstance(v, dict):
        for k, x in v.items():
            ids.setdefault(k, None)
            collect_strings(x, ids)
    elif isinstance(v, list):
        for x in v:
            collect_strings(x, ids)
    elif isinstance(v, str):
        ids.setdefault(v, None)

def put(v, out, base, ids):
    """append the node for v to out, return its absolute offset"""
    if v is None:
        out.append(0); return base + len(out) - 1
    if v is True:
        out.append(2); return base + len(out) - 1
    if v is False:
        out.append(1); return base + len(out) - 1
    if isinstance(v, int):
        if -(1 << 63) <= v < (1 << 63):
            o = base + len(out); out += b"\x03" + struct.pack("<q", v); return o
        v = float(v)   # JSON integers outside i64 keep their value as a double
    if isinstance(v, float):
        o = base + len(out); out += b"\x04" + struct.pack("<d", v); return o
    if isinstance(v, str):
        o = base + len(out); out += b"\x05" + struct.pack("<I", ids[v]); return o
    if isinstance(v, list):
        numeric = v and all(isinstance(x, (int, float)) and not isinstance(x, bool) for x in v)
        if numeric:
            if all(isinstance(x, int) and -(1 << 31) <= x < (1 << 31) for x in v):
                o = base + len(out)
                out += b"\x09" + struct.pack("<I", len(v)) + struct.pack("<%di" % len(v), *v)
                return o
            o = base + len(out)
            out += b"\x08" + struct.pack("<I", len(v)) + struct.pack("<%dd" % len(v), *[float(x) for x in v])
            return o
        offs = [put(x, out, base, ids) for x in v]
        o = base + len(out)
        out += b"\x06" + struct.pack("<I", len(offs)) + b"".join(struct.pack("<I", x) for x in offs)
        return o
    if isinstance(v, dict):
        kv = [(ids[k], put(x, out, base, ids)) for k, x in v.items()]
        o = base + len(out)
        out += b"\x07" + struct.pack("<I", len(kv)) + b"".join(struct.pack("<II", k, x) for k, x in kv)
        return o
    raise TypeError("unsupported JSON value type: " + type(v).__name__)

def bake(path, out_path):
    with open(path, "r", encoding="utf-8") as f:
        root = json.load(f)
    ids = {}
    collect_strings(root, ids)
    ids = {k: i for i, k in enumerate(ids)}          # first-seen order, deterministic
    strs = list(ids)
    enc = [s.encode("utf-8") for s in strs]
    base = 4 + 4 + sum(4 + len(e) for e in enc) + 4
    out = bytearray()
    root_off = put(root, out, base, ids)
    with open(out_path, "wb") as f:
        f.write(MAGIC)
        f.write(struct.pack("<I", len(strs)))
        for e in enc:
            f.write(struct.pack("<I", len(e)))
            f.write(e)
        f.write(struct.pack("<I", root_off))
        f.write(out)

def main():
    here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    ap = argparse.ArgumentParser()
    ap.add_argument("--data", default=os.path.join(here, "CW_Godot", "data", "unity"))
    ap.add_argument("--out", default=os.path.join(here, "CW_Godot", "data", "unity_bin"))
    ap.add_argument("--only", default=None, help="only files whose relative path matches this glob (e.g. 'Scenes/*')")
    ap.add_argument("--force", action="store_true", help="re-bake even when the output is newer")
    a = ap.parse_args()
    sys.setrecursionlimit(20000)
    files = []
    for dirpath, _, names in os.walk(a.data):
        for n in names:
            if not n.endswith(".json"):
                continue
            p = os.path.join(dirpath, n)
            rel = os.path.relpath(p, a.data)
            if a.only and not fnmatch.fnmatch(rel, a.only):
                continue
            files.append((p, rel))
    files.sort()
    t0 = time.time()
    done = skipped = src_bytes = out_bytes = 0
    for p, rel in files:
        o = os.path.join(a.out, rel + ".jb")
        if not a.force and os.path.exists(o) and os.path.getmtime(o) >= os.path.getmtime(p):
            skipped += 1
            continue
        os.makedirs(os.path.dirname(o), exist_ok=True)
        bake(p, o)
        done += 1
        src_bytes += os.path.getsize(p)
        out_bytes += os.path.getsize(o)
        if done % 500 == 0:
            print(f"  {done} baked ({src_bytes / 1e6:.0f} MB json -> {out_bytes / 1e6:.0f} MB) {time.time() - t0:.0f}s", flush=True)
    print(f"baked {done}, skipped {skipped}, {src_bytes / 1e6:.1f} MB json -> {out_bytes / 1e6:.1f} MB binary in {time.time() - t0:.0f}s")

if __name__ == "__main__":
    main()
