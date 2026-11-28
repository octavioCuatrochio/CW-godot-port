"""Shared helpers for rebuilding CW assets for Godot from original data only.

Sources:
  UNITY  = CWClient_Full Unity-project export (YAML: scenes, prefabs, meshes' bind poses, materials, clips)
  AR     = PrimaryContent_Bundles glTF export (geometry, node trees)  -- AssetRipper dropped skins/animations
Axis conversion = AssetRipper's own (verified): position (-x,y,z), rotation (x,-y,-z,w), matrix S*M*S.
"""
import json, re, struct
from pathlib import Path

CW = Path(__file__).resolve().parent.parent
UNITY = CW / "Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets"
AR = CW / "Unity/AssetRipper_Export/PrimaryContent_Bundles_patched/Assets"   # patched AssetRipper (skins, root TRS, normal maps)
GODOT = CW / "CW_Godot/assets"


# ---------------------------------------------------------------- glb io
def read_glb(p):
    d = Path(p).read_bytes()
    assert d[:4] == b"glTF"
    jl = struct.unpack_from("<I", d, 12)[0]
    j = json.loads(d[20:20 + jl])
    o, b = 20 + jl, b""
    if o < len(d):
        bl, bt = struct.unpack_from("<II", d, o)
        assert bt == 0x004E4942
        b = d[o + 8:o + 8 + bl]
    return j, b


def write_glb(p, j, b):
    b = bytes(b)
    while len(b) % 4:
        b += b"\0"
    if j.get("buffers"):
        j["buffers"][0]["byteLength"] = len(b)
    js = json.dumps(j, separators=(",", ":")).encode()
    while len(js) % 4:
        js += b" "
    total = 12 + 8 + len(js) + (8 + len(b) if b else 0)
    out = struct.pack("<III", 0x46546C67, 2, total) + struct.pack("<II", len(js), 0x4E4F534A) + js
    if b:
        out += struct.pack("<II", len(b), 0x004E4942) + b
    Path(p).parent.mkdir(parents=True, exist_ok=True)
    Path(p).write_bytes(out)


def accessor(j, b, i):
    a = j["accessors"][i]; bv = j["bufferViews"][a["bufferView"]]
    fmt = {5120: "b", 5121: "B", 5122: "h", 5123: "H", 5125: "I", 5126: "f"}[a["componentType"]]
    nc = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
    st = bv.get("byteStride", struct.calcsize(fmt) * nc); o = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [struct.unpack_from("<" + fmt * nc, b, o + k * st) for k in range(a["count"])]


def append_view(j, buf, data, align=16):
    while len(buf) % align:
        buf.append(0)
    j.setdefault("bufferViews", []).append({"buffer": 0, "byteOffset": len(buf), "byteLength": len(data)})
    buf.extend(data)
    return len(j["bufferViews"]) - 1


def merge_resources(dst, dbuf, src, sbuf, meshes=(), materials=()):
    """Copy meshes/materials (+ their accessors, bufferViews, textures, images, samplers) from src into dst.
    Returns (mesh_map, material_map) old->new index."""
    view_map, acc_map, tex_map, img_map, smp_map, mat_map, mesh_map = {}, {}, {}, {}, {}, {}, {}
    def view(i):
        if i not in view_map:
            v = dict(src["bufferViews"][i]); o = v.get("byteOffset", 0)
            data = sbuf[o:o + v["byteLength"]]
            n = append_view(dst, dbuf, data)
            for k in ("byteStride", "target"):
                if k in v: dst["bufferViews"][n][k] = v[k]
            view_map[i] = n
        return view_map[i]
    def acc(i):
        if i not in acc_map:
            a = dict(src["accessors"][i]); a["bufferView"] = view(a["bufferView"])
            dst.setdefault("accessors", []).append(a); acc_map[i] = len(dst["accessors"]) - 1
        return acc_map[i]
    def img(i):
        if i not in img_map:
            im = dict(src["images"][i])
            if "bufferView" in im: im["bufferView"] = view(im["bufferView"])
            dst.setdefault("images", []).append(im); img_map[i] = len(dst["images"]) - 1
        return img_map[i]
    def smp(i):
        if i not in smp_map:
            dst.setdefault("samplers", []).append(dict(src["samplers"][i])); smp_map[i] = len(dst["samplers"]) - 1
        return smp_map[i]
    def tex(i):
        if i not in tex_map:
            t = dict(src["textures"][i])
            if "source" in t: t["source"] = img(t["source"])
            if "sampler" in t: t["sampler"] = smp(t["sampler"])
            dst.setdefault("textures", []).append(t); tex_map[i] = len(dst["textures"]) - 1
        return tex_map[i]
    def fix_tex(o):
        if isinstance(o, dict):
            return {k: (tex(v) if k == "index" and isinstance(v, int) else fix_tex(v)) for k, v in o.items()}
        if isinstance(o, list):
            return [fix_tex(x) for x in o]
        return o
    def mat(i):
        if i not in mat_map:
            dst.setdefault("materials", []).append(fix_tex(src["materials"][i])); mat_map[i] = len(dst["materials"]) - 1
        return mat_map[i]
    for i in materials:
        mat(i)
    for i in meshes:
        m = json.loads(json.dumps(src["meshes"][i]))
        for p in m["primitives"]:
            p["attributes"] = {k: acc(v) for k, v in p["attributes"].items()}
            if "indices" in p: p["indices"] = acc(p["indices"])
            if "material" in p: p["material"] = mat(p["material"])
            if "targets" in p: p["targets"] = [{k: acc(v) for k, v in t.items()} for t in p["targets"]]
        dst.setdefault("meshes", []).append(m); mesh_map[i] = len(dst["meshes"]) - 1
    return mesh_map, mat_map


def extract_subtree(src, sbuf, root):
    """New glb (json, bytearray) holding node `root` and its descendants with their meshes/materials."""
    order, stack = [], [root]
    while stack:
        i = stack.pop(); order.append(i); stack.extend(reversed(src["nodes"][i].get("children", [])))
    nmap = {o: k for k, o in enumerate(order)}
    dst = {"asset": {"version": "2.0"}, "buffers": [{"byteLength": 0}], "bufferViews": [], "accessors": [],
           "scene": 0, "scenes": [{"nodes": [0]}], "nodes": []}
    buf = bytearray()
    meshes = sorted({src["nodes"][i]["mesh"] for i in order if "mesh" in src["nodes"][i]})
    mesh_map, _ = merge_resources(dst, buf, src, sbuf, meshes=meshes)
    for i in order:
        n = json.loads(json.dumps(src["nodes"][i]))
        if "children" in n: n["children"] = [nmap[c] for c in n["children"]]
        if "mesh" in n: n["mesh"] = mesh_map[n["mesh"]]
        assert "skin" not in n and "camera" not in n
        dst["nodes"].append(n)
    return dst, buf, nmap


def node_path_index(j, root=None):
    """{'a/b/c': node} for unique paths; duplicate sibling names get '#k' suffix (k = order among same-name siblings)."""
    out = {}
    roots = [root] if root is not None else j["scenes"][j.get("scene", 0)]["nodes"]
    def walk(i, p):
        out[p] = i
        seen = {}
        for c in j["nodes"][i].get("children", []):
            nm = j["nodes"][c].get("name", ""); k = seen.get(nm, 0); seen[nm] = k + 1
            walk(c, f"{p}/{nm}" + (f"#{k}" if k else ""))
    seen = {}
    for r in roots:
        nm = j["nodes"][r].get("name", ""); k = seen.get(nm, 0); seen[nm] = k + 1
        walk(r, nm + (f"#{k}" if k else ""))
    return out


# ---------------------------------------------------------------- Unity yaml
def yaml_str(v):
    """Unity YAML scalar: 'single quoted' ('' = '), "double quoted", or plain."""
    v = v.rstrip("\r")
    if v.startswith("'") and v.endswith("'") and len(v) >= 2:
        return v[1:-1].replace("''", "'")
    if v.startswith('"') and v.endswith('"') and len(v) >= 2:
        return json.loads(v)
    return v.strip()


class UnityFile:
    """Parsed scene/prefab: GameObjects, Transforms (ordered children), components."""
    def __init__(self, rel):
        self.rel = rel
        s = (UNITY / rel).read_text()
        parts = re.split(r"\n--- !u!(\d+) &(\d+)[^\n]*\n", s)
        self.objs = {parts[i + 1]: (parts[i], parts[i + 2]) for i in range(1, len(parts), 3)}
        self.go_name = {f: yaml_str(re.search(r"m_Name: (.*)", b).group(1)) for f, (c, b) in self.objs.items() if c == "1"}
        self.tr_of_go, self.go_of_tr, self.father, self.children = {}, {}, {}, {}
        for f, (c, b) in self.objs.items():
            if c == "4":
                g = re.search(r"m_GameObject: \{fileID: (\d+)", b).group(1)
                self.tr_of_go[g] = f; self.go_of_tr[f] = g
                self.father[f] = re.search(r"m_Father: \{fileID: (\d+)", b).group(1)
                ch = b.split("m_Children:")[1].split("\n  m_")[0]
                self.children[f] = re.findall(r"\{fileID: (\d+)\}", ch)

    def comp_go(self, fid):
        return re.search(r"m_GameObject: \{fileID: (\d+)", self.objs[fid][1]).group(1)

    def path(self, tr):
        """Path with '#k' for same-name siblings (same convention as node_path_index)."""
        parts = []
        while tr != "0":
            fa = self.father[tr]; nm = self.go_name[self.go_of_tr[tr]]
            sibs = self.children[fa] if fa != "0" else [t for t, f in self.father.items() if f == "0"]
            same = [t for t in sibs if self.go_name[self.go_of_tr[t]] == nm]
            k = same.index(tr) if fa != "0" else 0
            parts.append(nm + (f"#{k}" if k else ""))
            tr = fa
        return "/".join(reversed(parts))

    def components(self, cls):
        return [(f, b) for f, (c, b) in self.objs.items() if c == cls]

    def local_trs(self, tr):
        b = self.objs[tr][1]
        v = lambda k: [float(x) for x in re.findall(r"[xyzw]: ([^,}\s]+)", re.search(k + r": (\{[^}]*\})", b).group(1))]
        return v("m_LocalPosition"), v("m_LocalRotation"), v("m_LocalScale")


def guid_index(pattern):
    out = {}
    for meta in UNITY.rglob(pattern):
        out[re.search(r"guid: ([0-9a-f]{32})", meta.read_text()).group(1)] = meta.with_suffix("")
    return out


_MESHES = _MATS = _PNGS = None


def mesh_asset(guid):
    global _MESHES
    _MESHES = _MESHES or guid_index("*.asset.meta")
    return _MESHES[guid]


def bind_poses(asset_path):
    s = Path(asset_path).read_text().split("m_BindPose:")[1].split("\n  m_")[0]
    vals = [float(v) for v in re.findall(r"e\d\d: (\S+)", s)]
    return [[[vals[k + r * 4 + c] for c in range(4)] for r in range(4)] for k in range(0, len(vals), 16)]


def unity_vertex_count(asset_path):
    s = Path(asset_path).read_text()
    m = re.search(r"m_CompressedMesh:\n\s+m_Vertices:\n\s+m_NumItems: (\d+)", s)
    return int(m.group(1)) // 3


def _unity_aabb(asset):
    s = Path(asset).read_text().split("\n  m_LocalAABB:")[1]
    v = lambda k: [float(x) for x in re.findall(r"[xyz]: ([^,}\s]+)", re.search(k + r": (\{[^}]*\})", s).group(1))]
    c, e = v("m_Center"), v("m_Extent")
    c = [-c[0], c[1], c[2]]  # to glTF axes
    return [c[k] - e[k] for k in range(3)], [c[k] + e[k] for k in range(3)]


def _glb_mesh_info(g):
    j, b = read_glb(g)
    lo, hi, mx = [1e30] * 3, [-1e30] * 3, -1
    for m in j.get("meshes", []):   # bundles with no geometry (sound/texture-only mods)
        for p in m["primitives"]:
            a = j["accessors"][p["attributes"]["POSITION"]]
            lo = [min(x, y) for x, y in zip(lo, a["min"])]; hi = [max(x, y) for x, y in zip(hi, a["max"])]
            if "JOINTS_0" in p["attributes"]:
                J = accessor(j, b, p["attributes"]["JOINTS_0"]); W = accessor(j, b, p["attributes"]["WEIGHTS_0"])
                mx = max([mx] + [x for jj, ww in zip(J, W) for x, w in zip(jj, ww) if w > 0])
    return lo, hi, mx


_GLBINFO = {}


def match_mesh_glb(asset, tol=1e-3):
    """AssetRipper numbers same-named meshes (_0, _1...) differently in the two exports, so match by content:
    Unity m_LocalAABB == glb POSITION bounds (X negated) and weighted joints < bind pose count. Must be unique."""
    asset = Path(asset)
    base = re.sub(r"_\d+$", "", asset.stem)
    lo, hi = _unity_aabb(asset); nb = len(bind_poses(asset))
    cands = []
    for g in (AR / asset.relative_to(UNITY).parent).glob(f"{base}*.glb"):
        if re.sub(r"_\d+$", "", g.stem) != base:
            continue
        if g not in _GLBINFO:
            _GLBINFO[g] = _glb_mesh_info(g)
        glo, ghi, mx = _GLBINFO[g]
        d = max(max(abs(a - b) for a, b in zip(lo, glo)), max(abs(a - b) for a, b in zip(hi, ghi)))
        if d < tol and mx < max(nb, 1) and (nb == 0 or mx >= 0):
            cands.append((d, g))
    if len(cands) > 1 and RELAXED:
        # identical bounds (LOD copies, duplicated props): prefer the same file name, else the closest/first
        same = [c for c in cands if c[1].stem == asset.stem]
        cands = same[:1] or sorted(cands, key=lambda c: (c[0], str(c[1])))[:1]
    assert len(cands) == 1, f"{asset.name}: {len(cands)} glb candidates {cands}"
    return cands[0][1].relative_to(AR)


RELAXED = False   # set by unity_to_json.py for the CDN map/entity roots (the main project stays strict)


def unity_to_gltf(m):
    S = [-1, 1, 1, 1]
    return [[S[r] * m[r][c] * S[c] for c in range(4)] for r in range(4)]


def material_textures(guid):
    """(material name, _MainTex png name, _BumpMap png name) - files verified identical in Godot textures/."""
    global _MATS, _PNGS
    _MATS = _MATS or guid_index("*.mat.meta"); _PNGS = _PNGS or guid_index("*.png.meta")
    mat = _MATS[guid]; s = mat.read_text()
    def tex(prop):
        m = re.search(r"name: " + prop + r"\n\s+second:\n\s+m_Texture: \{fileID: \d+, guid: ([0-9a-f]{32})", s)
        if not m or m.group(1) not in _PNGS:
            return None
        src = _PNGS[m.group(1)]; dst = GODOT / "textures" / src.name
        assert dst.exists() and dst.read_bytes() == src.read_bytes(), f"{src.name} missing/different in Godot textures/"
        return src.name
    return mat.stem, tex("_MainTex"), tex("_BumpMap")


def add_skinned_renderer(j, buf, uf, smr_fid, node_of_tr, tex_uri_prefix):
    """Attach mesh+skin+materials of Unity SkinnedMeshRenderer `smr_fid` to the glb node of its GameObject.
    node_of_tr: Unity transform fileID -> glb node index (None if outside the glb)."""
    b = uf.objs[smr_fid][1]
    tr = uf.tr_of_go[uf.comp_go(smr_fid)]
    target = node_of_tr(tr)
    assert target is not None and "mesh" not in j["nodes"][target]
    mguid = re.search(r"m_Mesh: \{fileID: \d+, guid: ([0-9a-f]{32})", b).group(1)
    asset = mesh_asset(mguid)
    rel = match_mesh_glb(asset)
    mj, mb = read_glb(AR / rel)
    bones = re.findall(r"- \{fileID: (\d+)\}", b.split("m_Bones:")[1].split("m_RootBone")[0])
    poses = bind_poses(asset)
    assert len(bones) == len(poses), (rel, len(bones), len(poses))
    joints = [node_of_tr(t) for t in bones]
    assert None not in joints, f"{rel}: bone outside glb"
    # AssetRipper mesh glb: one node per submesh 'SubMesh_k' -> primitives in submesh order
    sub = sorted((n["name"], n["mesh"]) for n in mj["nodes"] if "mesh" in n)
    assert [s[0] for s in sub] == [f"SubMesh_{k}" for k in range(len(sub))], sub
    nverts = sum(mj["accessors"][p["attributes"]["POSITION"]]["count"] for _, m in sub for p in mj["meshes"][m]["primitives"])
    uverts = unity_vertex_count(asset)
    mats = re.findall(r"guid: ([0-9a-f]{32})", b.split("m_Materials:")[1].split("\n  m_")[0])
    mesh_map, _ = merge_resources(j, buf, mj, mb, meshes=[m for _, m in sub])
    prims = []
    for k, (_, m) in enumerate(sub):
        for p in j["meshes"][mesh_map[m]]["primitives"]:
            # every weighted joint index must exist
            J = accessor(j, buf, p["attributes"]["JOINTS_0"]); W = accessor(j, buf, p["attributes"]["WEIGHTS_0"])
            mx = max((x for jj, ww in zip(J, W) for x, w in zip(jj, ww) if w > 0), default=-1)
            assert mx < len(bones), (rel, mx, len(bones))
            if k < len(mats):
                name, main, bump = material_textures(mats[k])
                mat = {"name": name, "pbrMetallicRoughness": {}}
                if main:
                    mat["pbrMetallicRoughness"]["baseColorTexture"] = {"index": _tex(j, tex_uri_prefix + main)}
                if bump:
                    mat["normalTexture"] = {"index": _tex(j, tex_uri_prefix + bump)}
                j.setdefault("materials", []).append(mat); p["material"] = len(j["materials"]) - 1
            prims.append(p)
    j["meshes"].append({"name": j["nodes"][target].get("name", ""), "primitives": prims})
    ibm = b"".join(struct.pack("<16f", *[m[r][c] for c in range(4) for r in range(4)]) for m in map(unity_to_gltf, poses))
    v = append_view(j, buf, ibm)
    j["accessors"].append({"bufferView": v, "componentType": 5126, "count": len(poses), "type": "MAT4"})
    j.setdefault("skins", []).append({"name": j["nodes"][target].get("name", ""), "joints": joints,
                                      "inverseBindMatrices": len(j["accessors"]) - 1})
    j["nodes"][target]["mesh"] = len(j["meshes"]) - 1
    j["nodes"][target]["skin"] = len(j["skins"]) - 1
    return f"{rel} ({nverts}/{uverts} verts, {len(bones)} bones, {len(mats)} mat)"


def _tex(j, uri):
    imgs = j.setdefault("images", []); texs = j.setdefault("textures", [])
    for k, t in enumerate(texs):
        if "source" in t and imgs[t["source"]].get("uri") == uri:
            return k
    imgs.append({"uri": uri}); texs.append({"source": len(imgs) - 1})
    return len(texs) - 1


def check_trs(uf, j, mapping, tol=1e-4):
    """Every mapped glb node must carry its Unity local transform (converted). Returns max deviation."""
    worst = 0.0
    for tr, n in mapping.items():
        p, q, s = uf.local_trs(tr); nd = j["nodes"][n]
        ep, eq = [-p[0], p[1], p[2]], [q[0], -q[1], -q[2], q[3]]
        gp, gq, gs = nd.get("translation", [0, 0, 0]), nd.get("rotation", [0, 0, 0, 1]), nd.get("scale", [1, 1, 1])
        dq = min(sum((a - b) ** 2 for a, b in zip(gq, eq)), sum((a + b) ** 2 for a, b in zip(gq, eq))) ** .5
        d = max(max(abs(a - b) for a, b in zip(gp, ep)), dq, max(abs(a - b) for a, b in zip(gs, s)))
        assert d < tol, f"transform mismatch at {uf.path(tr)}: {d}"
        worst = max(worst, d)
    return worst


def map_unity_to_glb(uf, j, unity_root_tr, glb_root):
    """Transform fileID -> glb node, by walking both trees in parallel (names + child order must agree)."""
    m = {}
    def walk(tr, n):
        un = uf.go_name[uf.go_of_tr[tr]]; gn = j["nodes"][n].get("name")
        assert un == gn, f"name mismatch {un!r} vs {gn!r} at {uf.path(tr)}"
        m[tr] = n
        uc, gc = uf.children[tr], j["nodes"][n].get("children", [])
        assert len(uc) == len(gc), f"child count mismatch at {uf.path(tr)}: {len(uc)} vs {len(gc)}"
        for a, b in zip(uc, gc):
            walk(a, b)
    walk(unity_root_tr, glb_root)
    return m
