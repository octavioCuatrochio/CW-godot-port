#!/usr/bin/env python3
"""Convert the Unity project export (CWClient_Full) into JSON the C# scene loader reads at runtime.

  _tools/venv/bin/python _tools/unity_to_json.py

Writes CW_Godot/data/unity/:
  <relpath>.json         one per scene/prefab/material/guiskin/physicMaterial/ScriptableObject/TerrainData/font asset:
                         {"objects": {"<fileID>": {"class": <unity class id>, "type": "<YAML type>", "data": {...}}}}
  clips/<guid>.json      AnimationClip curves (Unity Hermite keys) for the shim's legacy Animation
  guid_index.json        guid -> {"path", "kind", "res"?, "glb"?, "script"?}
Everything is the original serialized data; nothing is computed except the content match of meshes to glbs.
"""
import json, re, sys, hashlib
from pathlib import Path
import yaml

sys.path.insert(0, str(Path(__file__).resolve().parent))
import cwlib as L

OUT = L.GODOT.parent / "data" / "unity"
HDR = re.compile(r"^--- !u!(\d+) &(-?\d+)( stripped)?\s*$", re.M)

class Loader(yaml.CSafeLoader):
    pass
# Unity writes unquoted values like 0000ff that YAML would treat as numbers/booleans; keep everything YAML-standard
# but make sure "Yes/No/On/Off" stay strings (YAML 1.1 bools) - Unity only ever writes 0/1 for bools.
for ch in "yYnNoO":
    Loader.yaml_implicit_resolvers.pop(ch, None)


DUPES = [0]
# vector<UInt8> fields that Unity/AssetRipper write as unquoted hex strings (TerrainData DetailPatch).
HEX_BYTE_KEYS = {"layerIndices", "numberOfObjects"}


def _construct_mapping_keep_dupes(loader, node, deep=False):
    """Unity 3.x/4.x serializes maps (material m_TexEnvs/m_Floats/m_Colors, ...) as ONE mapping with a repeated `data:`
    key per entry. Plain YAML keeps only the last duplicate (materials lost _MainTex/_BumpMap); keep them all as a list."""
    loader.flatten_mapping(node)
    out = {}
    for knode, vnode in node.value:
        k = loader.construct_object(knode, deep=True)
        if k in HEX_BYTE_KEYS and isinstance(vnode, yaml.ScalarNode):
            v = vnode.value   # raw hex text ("" = empty array); YAML 1.1 would read "00"/"0001..." as (octal) ints
        else:
            v = loader.construct_object(vnode, deep=True)
        if k in out:
            DUPES[0] += 1
            if isinstance(out[k], _Dupes):
                out[k].append(v)
            else:
                out[k] = _Dupes([out[k], v])
        else:
            out[k] = v
    return out


class _Dupes(list):
    pass


Loader.add_constructor("tag:yaml.org,2002:map", _construct_mapping_keep_dupes)


def parse_unity_yaml(text):
    objs = {}
    parts = HDR.split(text)
    # parts: [preamble, cls, fid, stripped, body, cls, fid, stripped, body, ...]
    for i in range(1, len(parts), 4):
        cls, fid, stripped, body = parts[i], parts[i + 1], parts[i + 2], parts[i + 3]
        # m_SubsetIndices (static batching: packed little-endian uint32 hex) must stay a string; YAML would read
        # all-digit values as integers and drop their leading zeros
        body = re.sub(r"(\n\s*m_SubsetIndices: )([0-9a-fA-F]+)\s*$", r'\1"\2"', body, flags=re.M)
        try:
            d = yaml.load(body, Loader=Loader) or {}
        except yaml.YAMLError as e:
            raise SystemExit(f"YAML error in doc {fid}: {e}")
        (typ, data), = d.items() if isinstance(d, dict) and len(d) == 1 else (("?", d),)
        objs[fid] = {"class": int(cls), "type": typ, "data": data}
        if stripped:
            objs[fid]["stripped"] = True
    return objs


def jsonable(o):
    if isinstance(o, dict):
        return {str(k): jsonable(v) for k, v in o.items()}
    if isinstance(o, list):
        return [jsonable(v) for v in o]
    if isinstance(o, float) and (o != o or o in (float("inf"), float("-inf"))):
        return str(o)
    return o

SHADER_NAME = re.compile(r'^\s*Shader\s+"([^"]+)"', re.M)

def index_shader_sources(U, prefix, index):
    """Shaders AssetRipper wrote as ShaderLab text (.shader + .meta; the CDN map/entity/web exports do this) instead of a
    class-48 .asset. Only the name is used: the loader looks the shader up by name (Shader.Find). Never overrides."""
    n = 0
    for f in sorted(U.rglob("*.shader")):
        meta = Path(str(f) + ".meta")
        if not meta.exists():
            continue
        g = re.search(r"guid: (\w+)", meta.read_text()).group(1)
        if g in index:
            continue
        m = SHADER_NAME.search(f.read_text(errors="ignore"))
        index[g] = {"path": prefix + str(f.relative_to(U)), "kind": "shader", "name": m.group(1) if m else f.stem}
        n += 1
    return n

def convert_yaml_and_clips(U, prefix, index):
    n = 0
    index_shader_sources(U, prefix, index)
# ------------------------------------------------ YAML assets -> JSON
    yaml_exts = (".unity", ".prefab", ".mat", ".guiskin", ".physicMaterial", ".asset", ".renderTexture")
    for f in sorted(U.rglob("*")):
        if f.suffix not in yaml_exts or not f.is_file():
            continue
        text = f.read_text(errors="ignore")
        if not text.startswith("%YAML"):
            continue
        rel = Path(prefix) / f.relative_to(U)
        first = HDR.search(text)
        cls = int(first.group(1)) if first else -1
        meta = Path(str(f) + ".meta")
        g = re.search(r"guid: (\w+)", meta.read_text()).group(1) if meta.exists() else None
        if cls == 43:      # Mesh: geometry comes from glbs
            continue
        if cls == 48:      # Shader source/blob: not used by the loader (shader name only)
            name = re.search(r"m_Name: (.*)", text)
            sname = re.search(r'Shader \\"([^\\"]+)\\"', text)
            if g: index[g] = {"path": str(rel), "kind": "shader", "name": (sname.group(1) if sname else name.group(1) if name else f.stem)}
            continue
        objs = parse_unity_yaml(text)
        dst = OUT / (str(rel) + ".json")
        dst.parent.mkdir(parents=True, exist_ok=True)
        dst.write_text(json.dumps({"objects": jsonable(objs)}, separators=(",", ":")))
        n += 1
        if g and not (prefix and g in index):   # a runtime bundle never overrides the main project's asset
            kind = {".unity": "scene", ".prefab": "prefab", ".mat": "material", ".guiskin": "guiskin", ".physicMaterial": "physicMaterial", ".renderTexture": "renderTexture"}.get(f.suffix, "asset")
            main_cls = cls
            index[g] = {"path": str(rel), "kind": kind, "json": str(rel) + ".json", "class": main_cls,
                        "mainFileID": first.group(2) if first else None}

    # ------------------------------------------------ AnimationClips -> compact curve JSON
    (OUT / "clips").mkdir(exist_ok=True)
    for f in sorted(U.rglob("*.anim")):
        meta = Path(str(f) + ".meta"); g = re.search(r"guid: (\w+)", meta.read_text()).group(1)
        if prefix and g in index:
            continue
        objs = parse_unity_yaml(f.read_text())
        clip = next(iter(objs.values()))["data"]
        def curves(key, ncomp):
            out = []
            for c in clip.get(key) or []:
                keys = [[k["time"]] + [k["value"][x] for x in "xyzw"[:ncomp]] + [k["inSlope"][x] for x in "xyzw"[:ncomp]] + [k["outSlope"][x] for x in "xyzw"[:ncomp]]
                        for k in c["curve"]["m_Curve"]]
                out.append({"path": c["path"], "keys": keys, "pre": c["curve"].get("m_PreInfinity", 2), "post": c["curve"].get("m_PostInfinity", 2)})
            return out
        floats = []
        for c in clip.get("m_FloatCurves") or []:
            floats.append({"path": c["path"], "attribute": c["attribute"], "classID": c.get("classID"), "script": c.get("script"),
                           "keys": [[k["time"], k["value"], k["inSlope"], k["outSlope"]] for k in c["curve"]["m_Curve"]]})
        data = {"name": clip["m_Name"], "wrapMode": clip.get("m_WrapMode", 0), "sampleRate": clip.get("m_SampleRate", 30),
                "rotation": curves("m_RotationCurves", 4), "position": curves("m_PositionCurves", 3), "scale": curves("m_ScaleCurves", 3),
                "floats": floats, "events": clip.get("m_Events") or []}
        (OUT / "clips" / f"{g}.json").write_text(json.dumps(jsonable(data), separators=(",", ":")))
        index[g] = {"path": prefix + str(f.relative_to(U)), "kind": "clip", "json": f"clips/{g}.json"}
    return n


def root_worker(args):
    """one CDN map/entity root (parallel): mesh content matching + YAML/clip conversion. Returns its new index entries."""
    top, mroot, known = args
    mroot = Path(mroot); mname = mroot.parents[2].name; prefix = f"{top}/{mname}/"
    index = dict.fromkeys(known)          # membership only: a root never overrides an earlier asset
    d0 = DUPES[0]
    L.AR, L.UNITY = mroot.parents[2] / "glb" / "Assets", mroot; L.RELAXED = True
    for meta in mroot.rglob("*.asset.meta"):
        a = meta.with_suffix(""); g = re.search(r"guid: (\w+)", meta.read_text()).group(1)
        if g in index or "\nMesh:" not in a.read_text(errors="ignore")[:200]: continue
        try: index[g] = {"path": prefix + str(a.relative_to(mroot)), "kind": "mesh", "glb": prefix + str(L.match_mesh_glb(a))}
        except AssertionError as e: index[g] = {"path": prefix + str(a.relative_to(mroot)), "kind": "mesh", "glb": None, "error": str(e)[:200]}
    n = convert_yaml_and_clips(mroot, prefix, index)
    return top, mname, n, DUPES[0] - d0, {k: v for k, v in index.items() if k not in known}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    U = L.UNITY
    index = {}

    # ------------------------------------------------ scripts: MonoScript guid -> C# class (file stem; path for namespaces)
    # Scripts/ = Assembly-CSharp, DecalSystem, ...; Plugins/ = the firstpass assemblies (Standard Assets image effects, ...)
    for meta in list(U.glob("Scripts/**/*.cs.meta")) + list(U.glob("Plugins/**/*.cs.meta")):
        g = re.search(r"guid: (\w+)", meta.read_text()).group(1)
        cs = meta.with_suffix("")
        rel = cs.relative_to(U)
        ns_match = re.search(r"^namespace ([\w.]+)", cs.read_text(errors="ignore"), re.M) if cs.exists() else None
        index[g] = {"path": str(rel), "kind": "script", "script": cs.stem, "namespace": ns_match.group(1) if ns_match else ""}

    # ------------------------------------------------ binary assets present in the Godot project (byte-identical)
    def same(src, dst):
        return dst.exists() and dst.stat().st_size == src.stat().st_size and dst.read_bytes() == src.read_bytes()
    def godot_file(src, sub):
        dst = L.GODOT / sub / src.name
        if same(src, dst):
            return f"res://assets/{sub}/{src.name}"
        # bundle-only variants were added with a _bundle suffix (see AGENTS.md Step 2)
        for cand in (L.GODOT / sub).glob(src.stem + "_bundle*" + src.suffix):
            if same(src, cand):
                return f"res://assets/{sub}/{cand.name}"
        return None
    missing = []
    for ext, sub, kind in ((".png", "textures", "texture"), (".ogg", "audio", "audio"), (".ttf", "fonts", "font"), (".otf", "fonts", "font")):
        for meta in U.rglob("*" + ext + ".meta"):
            src = meta.with_suffix("")
            g = re.search(r"guid: (\w+)", meta.read_text()).group(1)
            res = godot_file(src, sub)
            if res is None:
                missing.append(str(src.relative_to(U)))
            index[g] = {"path": str(src.relative_to(U)), "kind": kind, "res": res}
            # texture import settings (wrap/filter/mipmaps) live in the .meta
            if kind == "texture":
                mt = meta.read_text()
                for k in ("wrapMode", "filterMode", "aniso", "mipmaps", "isReadable", "textureType", "maxTextureSize"):
                    m = re.search(r"\n\s+" + k + r": (\S+)", mt) or re.search(r"\n\s+m_" + k[0].upper() + k[1:] + r": (\S+)", mt)
                    if m:
                        index[g].setdefault("import", {})[k] = m.group(1)

    # ------------------------------------------------ meshes: content-matched AssetRipper glb
    for meta in U.rglob("*.asset.meta"):
        a = meta.with_suffix("")
        head = a.read_text(errors="ignore")[:200]
        g = re.search(r"guid: (\w+)", meta.read_text()).group(1)
        if "\nMesh:" in head:
            try:
                glb = L.match_mesh_glb(a)
                index[g] = {"path": str(a.relative_to(U)), "kind": "mesh", "glb": str(glb)}
            except AssertionError as e:
                index[g] = {"path": str(a.relative_to(U)), "kind": "mesh", "glb": None, "error": str(e)[:200]}

    n = convert_yaml_and_clips(U, "", index)

    # ------------------------------------------------ CDN maps imported by import_map.py: _maps/<map>/project = extra roots
    def tex_import(meta_text):
        imp = {}
        for k in ("wrapMode", "filterMode", "aniso", "mipmaps", "isReadable", "textureType", "maxTextureSize"):
            m = re.search(r"\n\s+" + k + r": (\S+)", meta_text) or re.search(r"\n\s+m_" + k[0].upper() + k[1:] + r": (\S+)", meta_text)
            if m: imp[k] = m.group(1)
        return imp
    extra = [("maps", r) for r in sorted((L.GODOT.parent.parent / "Unity/_maps").glob("*/project/ExportedProject/Assets"))] + \
            [("entities", r) for r in sorted((L.GODOT.parent.parent / "Unity/_entities").glob("*/project/ExportedProject/Assets"))]
    # identical texture/audio bytes are imported once: canonical = the main project's copy, else the first extra-root copy;
    # the duplicate installed files (and their Godot .import) are deleted, their GUIDs point at the canonical res path
    canon = {}
    for sub in ("textures", "audio"):
        for f in (L.GODOT / sub).rglob("*"):
            if f.suffix in (".png", ".ogg"): canon.setdefault(hashlib.md5(f.read_bytes()).hexdigest(), f"res://assets/{sub}/{f.relative_to(L.GODOT / sub)}")
    removed = [0]
    def dedupe(res, src):
        path = L.GODOT / res[len("res://assets/"):]
        h = hashlib.md5(src.read_bytes()).hexdigest()   # hash the export's source file: stable across reruns
        c = canon.setdefault(h, res)
        if c != res and path.exists():
            path.unlink(); imp = Path(str(path) + ".import")
            if imp.exists(): imp.unlink()
            removed[0] += 1
        return c
    for top, mroot in extra:
        mname = mroot.parents[2].name; prefix = f"{top}/{mname}/"
        for ext, sub, kind in ((".png", "textures", "texture"), (".ogg", "audio", "audio")):
            for meta in mroot.rglob("*" + ext + ".meta"):
                src = meta.with_suffix(""); g = re.search(r"guid: (\w+)", meta.read_text()).group(1)
                if g in index: continue
                flat = str(src.relative_to(mroot)).replace("/", "__")
                index[g] = {"path": prefix + str(src.relative_to(mroot)), "kind": kind, "res": dedupe(f"res://assets/{top}/{mname}/{sub}/{flat}", src)}
                if kind == "texture": index[g]["import"] = tex_import(meta.read_text())
    # meshes + YAML of the extra roots in parallel (independent; results merged in root order)
    import multiprocessing as mp
    known = frozenset(index)
    with mp.Pool(max(1, (mp.cpu_count() or 2) - 1)) as pool:
        results = pool.map(root_worker, [(top, str(mroot), known) for top, mroot in extra], chunksize=4)
    for top, mname, rn, rd, entries in results:
        n += rn; DUPES[0] += rd
        for k, v in entries.items(): index.setdefault(k, v)
        if top == "maps": print(f"map {mname}: indexed")
    # bundles the game downloads at runtime (recorded by the port's WebArchive, exported by extract_web_bundles.py)
    for exp in sorted((L.GODOT.parent.parent / "Unity/_bundles_web").glob("*/export/ExportedProject/Assets")):
        sha = exp.parents[2].name
        n += convert_yaml_and_clips(exp, f"web/{sha}/", index)

    print(f"deduplicated {removed[0]} identical texture/audio copies")
    (OUT / "guid_index.json").write_text(json.dumps(index, indent=0))
    kinds = {}
    for v in index.values():
        kinds[v["kind"]] = kinds.get(v["kind"], 0) + 1
    print(f"{n} YAML files -> JSON; index: {kinds}; repeated map keys kept as lists: {DUPES[0]}")
    print(f"binary assets not found byte-identical in CW_Godot/assets: {len(missing)}", missing[:10])
    bad = [v for v in index.values() if v["kind"] == "mesh" and not v.get("glb")]
    print(f"meshes without a matched glb: {len(bad)}", [b["path"] for b in bad][:10])


if __name__ == "__main__":
    main()
