"""Convert Unity legacy AnimationClip YAML (.anim) into glTF animations, exactly.

Unity legacy curves are cubic Hermite (value, inSlope, outSlope per key, slopes per second);
glTF CUBICSPLINE stores the same thing (in-tangent, value, out-tangent, units per second),
so keys and tangents are copied 1:1, only converted to glTF axes the same way AssetRipper
converted the meshes/nodes: position (-x, y, z), rotation (x, -y, -z, w), scale unchanged.

Clips are resolved by GUID from the Animation component (m_Animations) of the owning
prefab/scene object, never by file name (several clips share names, e.g. fire.anim).
"""
import re, struct
from pathlib import Path

UNITY = Path(__file__).resolve().parent.parent / "Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets"
_GUIDS = None


def clip_by_guid(guid):
    global _GUIDS
    if _GUIDS is None:
        _GUIDS = {}
        for meta in UNITY.rglob("*.anim.meta"):
            g = re.search(r"guid: ([0-9a-f]{32})", meta.read_text()).group(1)
            _GUIDS[g] = meta.with_suffix("")
    return _GUIDS[guid]


def _docs(path):
    s = Path(path).read_text()
    parts = re.split(r"\n--- !u!(\d+) &(\d+)[^\n]*\n", s)
    return {parts[i + 1]: (parts[i], parts[i + 2]) for i in range(1, len(parts), 3)}


def owner_clips(unity_file, owner_path):
    """Clip files listed by the Animation component on the GameObject at owner_path
    (e.g. 'pm-hands' or 'add/client_usecHands/client_usecHands/proxy/hands').
    Returns (default_clip_or_None, [clip paths]); all matching components must agree."""
    objs = _docs(UNITY / unity_file)
    names = {f: re.search(r"m_Name: (.*)", b).group(1) for f, (c, b) in objs.items() if c == "1"}
    tr = {}
    for f, (c, b) in objs.items():
        if c == "4":
            tr[re.search(r"m_GameObject: \{fileID: (\d+)", b).group(1)] = f
    def chain(g):
        out, t = [], tr.get(g)
        while t and t != "0" and t in objs:
            b = objs[t][1]
            out.append(names[re.search(r"m_GameObject: \{fileID: (\d+)", b).group(1)])
            t = re.search(r"m_Father: \{fileID: (\d+)", b).group(1)
        return "/".join(reversed(out))
    found = []
    for f, (c, b) in objs.items():
        if c == "111" and chain(re.search(r"m_GameObject: \{fileID: (\d+)", b).group(1)) == owner_path:
            guids = re.findall(r"guid: ([0-9a-f]{32})", b.split("m_Animations:")[1].split("\n  m_")[0])
            d = re.search(r"m_Animation: \{fileID: \d+(?:, guid: ([0-9a-f]{32}))?", b).group(1)
            found.append((d, guids))
    assert found, f"no Animation component at {owner_path} in {unity_file}"
    assert all(x == found[0] for x in found), f"Animation components at {owner_path} disagree"
    d, guids = found[0]
    return (clip_by_guid(d) if d else None), [clip_by_guid(g) for g in guids]


def _vec(s):
    return [float(v) for v in re.findall(r"[xyzw]: ([^,}\s]+)", s)]


def parse_clip(path):
    s = Path(path).read_text()
    name = re.search(r"m_Name: (.*)", s).group(1).strip()
    assert "m_Compressed: 0" in s, f"{path}: compressed clips not supported"
    for empty in ("m_FloatCurves: []", "m_CompressedRotationCurves: []", "m_Events: []"):
        assert empty in s, f"{path}: has {empty.split(':')[0]} data that would be lost"
    curves = []
    for sec, kind in (("m_RotationCurves", "rotation"), ("m_PositionCurves", "translation"), ("m_ScaleCurves", "scale")):
        body = s.split(f"\n  {sec}:")[1].split("\n  m_")[0]
        for blk in re.split(r"\n  - curve:\n", body)[1:]:
            p = re.search(r"\n    path: (.*)", blk).group(1).strip()
            if p[:1] in "'\"":
                p = p[1:-1].replace("''", "'")
            keys = []
            for k in re.finditer(r"- time: (\S+)\n\s+value: (\{[^}]*\})\n\s+inSlope: (\{[^}]*\})\n\s+outSlope: (\{[^}]*\})", blk):
                keys.append((float(k.group(1)), _vec(k.group(2)), _vec(k.group(3)), _vec(k.group(4))))
            if keys:
                curves.append((kind, p, keys))
    return name, curves


def _conv(kind, v):
    if kind == "translation":
        return [-v[0], v[1], v[2]]
    if kind == "rotation":
        return [v[0], -v[1], -v[2], v[3]]
    return v


def add_clips(j, buf, root_node, clip_files, log=print):
    """Append glTF animations to glb json `j` / bytearray `buf` (buffer 0).
    Curve paths are resolved by child names starting at node index root_node."""
    kids = lambda i: j["nodes"][i].get("children", [])
    def resolve(path):
        i = root_node
        if path == "":
            return i
        for part in path.split("/"):
            m = [c for c in kids(i) if j["nodes"][c].get("name") == part]
            if len(m) != 1:
                return None
            i = m[0]
        return i
    j.setdefault("animations", [])
    def put(data, count, typ):
        while len(buf) % 4:
            buf.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(buf), "byteLength": len(data)})
        buf.extend(data)
        acc = {"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": count, "type": typ}
        j["accessors"].append(acc)
        return len(j["accessors"]) - 1, acc
    summary = []
    for f in clip_files:
        name, curves = parse_clip(f)
        anim = {"name": name, "samplers": [], "channels": []}
        missing, seen = [], set()
        for kind, path, keys in curves:
            node = resolve(path)
            if node is None:
                missing.append(path); continue
            assert (node, kind) not in seen, f"{name}: duplicate {kind} curve for {path}"
            seen.add((node, kind))
            times = [k[0] for k in keys]
            assert times == sorted(times)
            ti, ta = put(struct.pack(f"<{len(times)}f", *times), len(times), "SCALAR")
            ta["min"], ta["max"] = [times[0]], [times[-1]]
            out = []
            for _, v, i, o in keys:  # glTF order per key: in-tangent, value, out-tangent
                out += _conv(kind, i) + _conv(kind, v) + _conv(kind, o)
            n = 4 if kind == "rotation" else 3
            oi, _ = put(struct.pack(f"<{len(out)}f", *out), len(out) // n, "VEC4" if n == 4 else "VEC3")
            anim["samplers"].append({"input": ti, "output": oi, "interpolation": "CUBICSPLINE"})
            anim["channels"].append({"sampler": len(anim["samplers"]) - 1, "target": {"node": node, "path": kind}})
        if missing:
            raise SystemExit(f"{name} ({f.name}): {len(missing)} curve paths not in target: {sorted(set(missing))[:5]}")
        if anim["channels"]:
            j["animations"].append(anim)
        summary.append(f"{name}({len(anim['channels'])})" if anim["channels"] else f"{name}(EMPTY in original, skipped)")
    log("    clips: " + ", ".join(summary))
