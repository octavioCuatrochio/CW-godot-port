#!/usr/bin/env python3
"""Build a playable Godot level from a Unity scene, from original data only.

  python3 -I _tools/build_level.py bay7

Writes CW_Godot/levels/<name>/:
  <name>_collision.glb   every MeshCollider (mesh baked into world space) + TerrainCollider, as `-colonly`
                         nodes (Godot import -> StaticBody3D + ConcavePolygonShape3D)
  <name>.tscn            visual scene + terrain + collision + BoxColliders (BoxShape3D, exact) +
                         spawn points + Restricted zones + WorldEnvironment from LevelSettings
  <name>_render.json     per-renderer Unity data the glTF can't carry: lightmap index + tiling/offset,
                         material shader/color/_MainTex tiling; used by levels/level_import.gd
  lightmaps copied to <name>/LightmapFar-<i>.png
Unity->Godot axes: x negated (AssetRipper's convention). World transforms include the scene root.
"""
import json, math, re, shutil, struct, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import cwlib as L

S = np.diag([-1.0, 1, 1, 1])


def trs_matrix(p, q, s):
    x, y, z, w = q
    R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                  [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    M = np.eye(4); M[:3, :3] = R * np.array(s); M[:3, 3] = p
    return M


class Scene:
    def __init__(self, rel):
        self.uf = L.UnityFile(rel)
        self._w = {}

    def world(self, tr):  # Unity world matrix
        if tr not in self._w:
            M = trs_matrix(*self.uf.local_trs(tr))
            fa = self.uf.father[tr]
            self._w[tr] = M if fa == "0" else self.world(fa) @ M
        return self._w[tr]

    def go_world(self, go):
        return self.world(self.uf.tr_of_go[go])

    def script_guid(self, name):
        return re.search(r"guid: (\w+)", next(L.UNITY.glob(f"Scripts/**/{name}.cs.meta")).read_text()).group(1)


def vec(b, key):
    m = re.search(key + r": \{([^}]*)\}", b)
    return [float(v) for v in re.findall(r"[xyzwrgba]: ([^,}\s]+)", m.group(1))]


def godot_xform(M):
    """4x4 Unity world matrix -> Godot Transform3D text (basis columns + origin), axes converted."""
    G = S @ M @ S
    B = G[:3, :3]; o = G[:3, 3]
    # Transform3D(xx, xy, xz, yx, yy, yz, zx, zy, zz, ox, oy, oz) = basis columns x,y,z then origin
    vals = [B[0, 0], B[1, 0], B[2, 0], B[0, 1], B[1, 1], B[2, 1], B[0, 2], B[1, 2], B[2, 2], o[0], o[1], o[2]]
    return "Transform3D(" + ", ".join(f"{v:.9g}" for v in vals) + ")"


def mesh_triangles(asset):
    """World-independent triangles of a Unity mesh asset via its content-matched AssetRipper glb (glTF axes)."""
    rel = L.match_mesh_glb(asset)
    j, b = L.read_glb(L.AR / rel)
    P, I = [], []
    for n in j["nodes"]:
        if "mesh" not in n:
            continue
        for p in j["meshes"][n["mesh"]]["primitives"]:
            base = len(P)
            P += L.accessor(j, b, p["attributes"]["POSITION"])
            I += [base + i[0] for i in L.accessor(j, b, p["indices"])]
    return np.array(P, dtype=np.float64), np.array(I, dtype=np.int64).reshape(-1, 3), rel


def build(name):
    unity_scene = f"Scenes/buildplayer-{name}.unity"
    sc = Scene(unity_scene); uf = sc.uf
    out = L.GODOT.parent / "levels" / name
    out.mkdir(parents=True, exist_ok=True)
    log = []

    # ---------------------------------------------------------------- collision glb
    j = {"asset": {"version": "2.0", "generator": "CW build_level.py"}, "buffers": [{"byteLength": 0}], "bufferViews": [],
         "accessors": [], "meshes": [], "nodes": [], "scenes": [{"nodes": []}], "scene": 0}
    buf = bytearray()
    def add_trimesh(node_name, P, I, suffix="-colonly"):
        P = np.asarray(P, dtype=np.float32); I = np.asarray(I, dtype=np.uint32)
        pv = L.append_view(j, buf, P.tobytes()); iv = L.append_view(j, buf, I.tobytes())
        j["accessors"].append({"bufferView": pv, "componentType": 5126, "count": len(P), "type": "VEC3",
                               "min": P.min(0).tolist(), "max": P.max(0).tolist()})
        j["accessors"].append({"bufferView": iv, "componentType": 5125, "count": I.size, "type": "SCALAR"})
        j["meshes"].append({"name": node_name, "primitives": [{"attributes": {"POSITION": len(j["accessors"]) - 2},
                                                               "indices": len(j["accessors"]) - 1}]})
        j["nodes"].append({"name": node_name + suffix, "mesh": len(j["meshes"]) - 1})
        j["scenes"][0]["nodes"].append(len(j["nodes"]) - 1)

    cache = {}
    n_mesh = n_tris = 0
    for f, b in uf.components("64"):
        if "m_Enabled: 1" not in b or "m_IsTrigger: 1" in b:
            continue
        g = re.search(r"m_Mesh: \{fileID: \d+, guid: (\w+)", b).group(1)
        asset = L.mesh_asset(g)
        if asset not in cache:
            cache[asset] = mesh_triangles(asset)
        P, I, rel = cache[asset]
        # mesh glb positions are glTF axes: back to Unity local, to Unity world, to Godot world
        M = S @ sc.go_world(uf.comp_go(f)) @ S
        W = (np.c_[P, np.ones(len(P))] @ M.T)[:, :3]
        if np.linalg.det(M[:3, :3]) < 0:  # mirrored transform flips winding
            I = I[:, ::-1]
        add_trimesh(f"{uf.go_name[uf.comp_go(f)]}_{f}", W, I)
        n_mesh += 1; n_tris += len(I)
    log.append(f"MeshColliders: {n_mesh} ({n_tris} triangles, {len(cache)} distinct meshes)")

    # TerrainCollider -> exact heightfield triangles (2 per cell; flat field -> 2 triangles, same surface)
    for f, b in uf.components("154"):
        if "m_Enabled: 1" not in b:
            continue
        tguid = re.search(r"m_TerrainData: \{fileID: \d+, guid: (\w+)", b).group(1)
        tpath = L.guid_index("*.asset.meta")[tguid]
        ts = tpath.read_text()
        W_ = int(re.search(r"\n    m_Width: (\d+)", ts).group(1)); H_ = int(re.search(r"\n    m_Height: (\d+)", ts).group(1))
        sx, sy, sz = vec(ts, r"\n    m_Scale")
        hx = re.search(r"m_Heights: ([0-9a-f]*)", ts).group(1)
        hts = np.frombuffer(bytes.fromhex(hx), dtype="<i2").astype(np.float64).reshape(H_, W_) / 32766.0
        M = S @ sc.go_world(uf.comp_go(f)) @ S
        if hts.max() == hts.min():
            gx = np.array([[0, 0], [W_ - 1, 0], [0, H_ - 1], [W_ - 1, H_ - 1]], dtype=np.float64); hh = [hts[0, 0]] * 4
            P = np.array([[x * sx, h * sy, z * sz] for (x, z), h in zip(gx, hh)]); I = np.array([[0, 1, 2], [1, 3, 2]])
        else:
            zz, xx = np.mgrid[0:H_, 0:W_]
            P = np.c_[xx.ravel() * sx, hts.ravel() * sy, zz.ravel() * sz]
            q = (np.arange(H_ - 1)[:, None] * W_ + np.arange(W_ - 1)[None, :]).ravel()
            I = np.r_[np.c_[q, q + 1, q + W_], np.c_[q + 1, q + W_ + 1, q + W_]]
        P = P * [-1, 1, 1]  # terrain-local Unity -> glTF axes, winding: CCW from +Y after mirror (see GlbTerrainBuilder fix)
        Wp = (np.c_[P, np.ones(len(P))] @ M.T)[:, :3]
        add_trimesh(f"Terrain_{f}", Wp, I)
        log.append(f"TerrainCollider: {W_}x{H_} heightmap, scale {sx},{sy},{sz}, {'flat' if hts.max()==hts.min() else 'height range %.2f..%.2f' % (hts.min()*sy, hts.max()*sy)}")

    # ---------------------------------------------------------------- box colliders (exact BoxShape3D)
    boxes = []; sheared = 0
    for f, b in uf.components("65"):
        if "m_Enabled: 1" not in b or "m_IsTrigger: 1" in b:
            continue
        go = uf.comp_go(f)
        size, center = vec(b, "m_Size"), vec(b, "m_Center")
        M = sc.go_world(go)
        B = M[:3, :3]; scl = np.linalg.norm(B, axis=0)
        R = B / scl
        shear = np.abs(R.T @ R - np.eye(3)).max()
        if shear > 1e-4:
            # sheared in world space (non-uniform parent scale + rotation): exact convex hull of the 8 corners
            c = np.array([[sx_, sy_, sz_] for sx_ in (-.5, .5) for sy_ in (-.5, .5) for sz_ in (-.5, .5)]) * size + center
            Wc = (np.c_[c, np.ones(8)] @ M.T)[:, :3] * [-1, 1, 1]  # Unity local -> Unity world -> Godot axes
            quads = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
            I = [t for a_, b_, c_, d_ in quads for t in ((a_, b_, c_), (a_, c_, d_))]
            add_trimesh(f"{uf.go_name[go]}_{f}", Wc, I, "-convcolonly")
            sheared += 1
            continue
        if np.linalg.det(R) < 0:  # negative scale: fold the mirror into the size, keep a proper rotation
            R[:, 0] *= -1; scl[0] *= -1
        C = M @ np.r_[center, 1]
        Mb = np.eye(4); Mb[:3, :3] = R; Mb[:3, 3] = C[:3]
        boxes.append((uf.go_name[go], godot_xform(Mb), np.abs(np.array(size) * scl)))
    log.append(f"BoxColliders: {len(boxes)} exact BoxShape3D + {sheared} sheared -> convex hulls")
    j["buffers"][0]["byteLength"] = len(buf)
    L.write_glb(out / f"{name}_collision.glb", j, buf)

    # ---------------------------------------------------------------- spawn points / restricted
    spawns = []
    sg = sc.script_guid("SpawnPoint")
    for f, b in uf.components("114"):
        if sg in b:
            go = uf.comp_go(f)
            flags = {k: int(re.search(k + r": (\d+)", b).group(1)) for k in ("isBear", "isTeam", "isDeathMatch", "isTeamEllimination")}
            spawns.append((uf.go_name[go], godot_xform(sc.go_world(go)), flags))
    log.append(f"SpawnPoints: {len(spawns)}")

    # ---------------------------------------------------------------- LevelSettings -> environment
    lg = sc.script_guid("LevelSettings")
    ls = [b for f, b in uf.components("114") if lg in b][0]
    amb = vec(ls, "ambientLight"); fogc = vec(ls, "fogColor")
    fog_on = int(re.search(r"\n  fog: (\d+)", ls).group(1)); fog_mode = int(re.search(r"fogMode: (\d+)", ls).group(1))
    fog_density = float(re.search(r"fogDensity: (\S+)", ls).group(1))
    fog_start = float(re.search(r"fogStartDistance: (\S+)", ls).group(1)); fog_end = float(re.search(r"fogEndDistance: (\S+)", ls).group(1))
    log.append(f"LevelSettings: ambient {amb[:3]}, fog {fog_on} mode {fog_mode} density {fog_density}")

    # ---------------------------------------------------------------- per-renderer render data (lightmaps/materials)
    glb_rel = f"SceneHierarchyObject/buildplayer-{name}.glb"
    gj, _ = L.read_glb(L.AR / glb_rel)
    uroot = [t for t, fa in uf.father.items() if fa == "0"][0]
    mapping = L.map_unity_to_glb(uf, gj, uroot, gj["scenes"][0]["nodes"][0])
    parent = {c: i for i, n in enumerate(gj["nodes"]) for c in n.get("children", [])}
    def index_path(n):
        p = []
        while n in parent:
            p.append(gj["nodes"][parent[n]]["children"].index(n)); n = parent[n]
        return p[::-1]
    lm_settings = [b for f, b in uf.components("157")][0]
    lightmaps = []
    for k, g in enumerate(re.findall(r"m_Lightmap: \{fileID: \d+, guid: (\w+)", lm_settings)):
        src = L.guid_index("*.png.meta")[g]
        dst = out / f"LightmapFar-{k}.png"; shutil.copyfile(src, dst); lightmaps.append(dst.name)
    mats_idx = L.guid_index("*.mat.meta"); shader_idx = L.guid_index("*.asset.meta")
    def mat_info(guid):
        if guid not in mats_idx:
            return None
        s = mats_idx[guid].read_text()
        sh = re.search(r"m_Shader: \{fileID: (\d+)(?:, guid: (\w+))?", s)
        shader = shader_idx[sh.group(2)].stem if sh.group(2) and sh.group(2) in shader_idx else f"builtin:{sh.group(1)}"
        tex = {}
        for pname, body in re.findall(r"name: (_\w+)\n\s+second:\n((?:\s+m_\w+: [^\n]*\n){3})", s):
            m = re.search(r"m_Scale: \{x: ([^,]+), y: ([^}]+)\}\n\s+m_Offset: \{x: ([^,]+), y: ([^}]+)\}", body)
            tg = re.search(r"guid: (\w+)", body)
            tex[pname] = {"st": [float(m.group(1)), float(m.group(2)), float(m.group(3)), float(m.group(4))],
                          "png": (L.guid_index("*.png.meta").get(tg.group(1)).name if tg and tg.group(1) in L.guid_index("*.png.meta") else None)}
        cols = {n: [float(v) for v in re.findall(r"[rgba]: ([^,}\s]+)", c)] for n, c in re.findall(r"name: (_\w+)\n\s+second: (\{r:[^}]*\})", s)}
        flts = {n: float(v) for n, v in re.findall(r"name: (_\w+)\n\s+second: ([-\d.eE]+)\n", s)}
        return {"name": mats_idx[guid].stem, "shader": shader, "tex": tex, "colors": cols, "floats": flts}
    render = []
    for f, b in uf.components("23"):
        go = uf.comp_go(f); node = mapping[uf.tr_of_go[go]]
        lmi = int(re.search(r"m_LightmapIndex: (\d+)", b).group(1))
        st = vec(b, "m_LightmapTilingOffset")
        mats = [mat_info(g) for g in re.findall(r"guid: (\w+)", b.split("m_Materials:")[1].split("\n  m_")[0])]
        render.append({"path": index_path(node), "name": gj["nodes"][node]["name"], "enabled": "m_Enabled: 1" in b,
                       "lightmap": lmi, "lightmap_st": st, "materials": mats})
    terrain = None
    for f, b in uf.components("114"):
        if "m_TerrainData:" in b and "m_LightmapIndex" in b:
            go = uf.comp_go(f)
            terrain = {"xform": godot_xform(sc.go_world(go)), "lightmap": int(re.search(r"m_LightmapIndex: (\d+)", b).group(1))}
    json.dump({"scene_glb": f"res://assets/scenes/buildplayer-{name}.glb", "lightmaps": lightmaps,
               "lightmap_decode": "unity35_rgbm_gamma: rgb * (8 * a)", "renderers": render}, open(out / f"{name}_render.json", "w"), indent=0)
    log.append(f"Renderers: {len(render)} ({sum(1 for r in render if r['lightmap'] != 255)} lightmapped), lightmaps {lightmaps}")

    # ---------------------------------------------------------------- tscn
    root_world = sc.world(uroot)
    t = ['[gd_scene format=3]', '',
         f'[ext_resource type="PackedScene" path="res://assets/scenes/buildplayer-{name}.glb" id="visual"]',
         f'[ext_resource type="PackedScene" path="res://levels/{name}/{name}_collision.glb" id="collision"]']
    if terrain:
        t.append(f'[ext_resource type="PackedScene" path="res://assets/scenes/{name}_terrain.glb" id="terrain"]')
    t += ['', '[sub_resource type="Environment" id="env"]', 'background_mode = 1',
          f'background_color = Color({fogc[0]}, {fogc[1]}, {fogc[2]}, 1)',
          'ambient_light_source = 2', f'ambient_light_color = Color({amb[0]}, {amb[1]}, {amb[2]}, 1)', 'ambient_light_energy = 1.0',
          'tonemap_mode = 0']
    if fog_on:
        # Unity fogMode 1 linear, 2 exponential, 3 exp2. Godot FOG_MODE_EXPONENTIAL is exp(-density*d).
        assert fog_mode == 2, f"fog mode {fog_mode} not mapped yet"
        t += ['fog_enabled = true', 'fog_mode = 0', f'fog_light_color = Color({fogc[0]}, {fogc[1]}, {fogc[2]}, 1)',
              'fog_light_energy = 1.0', f'fog_density = {fog_density}', 'fog_sky_affect = 0.0', 'fog_aerial_perspective = 0.0',
              'fog_sun_scatter = 0.0', 'fog_height = -1000.0', 'fog_height_density = 0.0']
    for k, (_, _, size) in enumerate(boxes):
        t += ['', f'[sub_resource type="BoxShape3D" id="box{k}"]', f'size = Vector3({size[0]:.9g}, {size[1]:.9g}, {size[2]:.9g})']
    t += ['', f'[node name="{name}" type="Node3D"]',
          f'metadata/fog_unity = {{"mode": {fog_mode}, "density": {fog_density}, "start": {fog_start}, "end": {fog_end}}}', '',
          '[node name="WorldEnvironment" type="WorldEnvironment" parent="."]', 'environment = SubResource("env")', '',
          # visual glb: AssetRipper (patched) keeps the root transform; unpatched exports lose it -> place explicitly
          f'[node name="Visual" parent="." instance=ExtResource("visual")]', '',
          '[node name="Collision" parent="." instance=ExtResource("collision")]', '',
          '[node name="Boxes" type="StaticBody3D" parent="."]']
    for k, (nm, xf, _) in enumerate(boxes):
        t += ['', f'[node name="box{k}" type="CollisionShape3D" parent="Boxes"]', f'transform = {xf}', f'shape = SubResource("box{k}")',
              f'metadata/unity_name = "{nm}"']
    if terrain:
        t += ['', '[node name="Terrain" parent="." instance=ExtResource("terrain")]', f'transform = {terrain["xform"]}']
    t += ['', '[node name="SpawnPoints" type="Node3D" parent="."]']
    for k, (nm, xf, fl) in enumerate(spawns):
        t += ['', f'[node name="spawn{k}" type="Marker3D" parent="SpawnPoints"]', f'transform = {xf}']
        t += [f'metadata/{kk} = {v}' for kk, v in fl.items()]
    (out / f"{name}.tscn").write_text("\n".join(t) + "\n")
    print("\n".join(log))
    print(f"root world transform (Unity): translation {root_world[:3, 3]}")


if __name__ == "__main__":
    build(sys.argv[1] if len(sys.argv) > 1 else "bay7")
