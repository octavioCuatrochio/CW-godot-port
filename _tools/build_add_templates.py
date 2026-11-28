#!/usr/bin/env python3
"""Rebuild every pool template of the `add` scene as its own Godot-ready glb, from original data only.

For each template (first instance; all instances are checked to be identical in meshes/bones/clips):
  * node tree + static meshes  <- AssetRipper scene glb (SceneHierarchyObject/buildplayer-add.glb)
  * skinned meshes             <- every SkinnedMeshRenderer in the template: m_Mesh, m_Bones, m_BindPose, m_Materials
  * animations                 <- every Animation component in the template (clips by GUID)
First-person hands additionally get the weapon-hands clips, added like
PrefabFactory.GenerateHandsAnimationWithoutCreating (AddClip, skip existing names),
secondary (pm) then primary (kac_pdw_cs) as in ClientNetPlayer.cs:376-380.
Out: CW_Godot/assets/models/add/<template>.glb
"""
import re, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import cwlib as L, unity_anim

TEMPLATES = {  # unity path of template root (first instance) -> output name
    "add/client_usecHands/client_usecHands": "hands_usec",
    "add/client_bearHands/client_bearHands": "hands_bear",
    "add/client_usec/client_usec": "client_usec",
    "add/client_bear/client_bear": "client_bear",
    "add/client_usec_fake/client_usec_fake": "client_usec_fake",
    "add/client_bear_fake/client_bear_fake": "client_bear_fake",
    "add/client_beacon/client_beacon": "client_beacon",
    "add/client_marker/client_marker": "client_marker",
    "add/ZAWH/AWH_prefab": "AWH_prefab",
}
EXTRA_CLIPS = {"proxy/hands": ["pm-hands", "kac_pdw_cs-hands"]}
OUT = L.GODOT / "models/add"
nohash = lambda p: re.sub(r"#\d+", "", p)

uf = L.UnityFile("Scenes/buildplayer-add.unity")
src, sbuf = L.read_glb(L.AR / "SceneHierarchyObject/buildplayer-add.glb")
gidx = L.node_path_index(src)
upath = {t: uf.path(t) for t in uf.father}
by_path = {p: t for t, p in upath.items()}

def smr_signature(fid):
    b = uf.objs[fid][1]
    bones = re.findall(r"- \{fileID: (\d+)\}", b.split("m_Bones:")[1].split("m_RootBone")[0])
    return (re.search(r"m_Mesh: (.*)", b).group(1), re.search(r"m_Materials:\n((?:  - .*\n)*)", b).group(1),
            tuple(nohash(upath[t]).split("/", 3)[-1] for t in bones))

for root_path, out in TEMPLATES.items():
    utr, gnode = by_path[root_path], gidx[root_path]
    mapping = L.map_unity_to_glb(uf, src, utr, gnode)
    dev = L.check_trs(uf, src, mapping)
    j, buf, nmap = L.extract_subtree(src, sbuf, gnode)
    j["asset"]["generator"] = "CW build_add_templates.py"
    node_of_tr = lambda t: nmap.get(mapping.get(t))
    print(f"{out}: {len(mapping)} nodes, max transform deviation {dev:.1e}")
    # skinned renderers; all pool instances must use the same mesh/materials/bones
    inst = {}
    for fid, b in uf.components("137"):
        p = upath[uf.tr_of_go[uf.comp_go(fid)]]
        if nohash(p).startswith(nohash(root_path) + "/"):
            inst.setdefault(nohash(p), []).append((p, fid))
    for p, lst in sorted(inst.items()):
        sigs = {smr_signature(f) for _, f in lst}
        assert len(sigs) == 1, f"pool instances differ at {p}"
        fid = [f for q, f in lst if q.startswith(root_path + "/")][0]
        print("   skin", p[len(nohash(root_path)) + 1:], "<-", L.add_skinned_renderer(j, buf, uf, fid, node_of_tr, "../../textures/"))
    # animations
    owners = sorted({upath[uf.tr_of_go[uf.comp_go(fid)]] for fid, _ in uf.components("111")
                     if upath[uf.tr_of_go[uf.comp_go(fid)]] == root_path or upath[uf.tr_of_go[uf.comp_go(fid)]].startswith(root_path + "/")})
    names = set()
    for op in owners:
        _, clips = unity_anim.owner_clips(uf.rel, nohash(op))
        rel = op[len(root_path) + 1:] if op != root_path else ""
        for w in EXTRA_CLIPS.get(rel, []):
            clips += unity_anim.owner_clips(f"{w}.prefab", w)[1]
        keep = []
        for f in clips:
            n = unity_anim.parse_clip(f)[0]
            assert n not in names or f in keep, f"clip name {n} used by two owners"
            if n not in names:
                names.add(n); keep.append(f)
        if keep:
            print(f"   Animation on '{rel or '<root>'}':", end="")
            unity_anim.add_clips(j, buf, node_of_tr(by_path[op]), keep)
    L.write_glb(OUT / f"{out}.glb", j, buf)
