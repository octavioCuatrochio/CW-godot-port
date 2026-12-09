#!/usr/bin/env python3\n# run with _tools/venv/bin/python (PyYAML)
"""Unity 4 compiled shaders (ARB vp/fp 1.0, "opengl" subprograms) -> Godot 4 spatial shaders, instruction by instruction.

The original client renders with Deferred Lighting (ProjectSettings m_RenderingPath 2). For a shader with PrePassBase +
PrePassFinal passes this emits ONE Godot shader that runs, per pixel and in Unity space:
  1. the PrePassBase vertex+fragment programs  -> normals buffer value (rgb = n*0.5+0.5, a = gloss), stored as RGBA8
  2. the light buffer of Hidden/Internal-PrePassLighting (POINT / SPOT / DIRECTIONAL, SHADOWS_OFF), per realtime light,
     LDR: exp2(-light) blended DstColor*Zero into an RGBA8 target cleared to 1 (8-bit rounding per light)
  3. the PrePassFinal vertex+fragment programs, with the `_LightBuffer` fetch replaced by the value from step 2.
Engine constants are the ones the original passes (captured with apitrace, see data/unity/builtin_textures/README.md):
  _LightColor = color * intensity * 2 (w = intensity * 2), _LightPos.w = 1/range^2, unity_SHA{r,g,b} = (0,0,0,ambient),
  other SH terms 0, light passes stencil-test bit 0 of the base pass (Auto lights skip lightmapped surfaces).
Space: the bridge mirrors x (Godot = S * Unity). Vertex inputs, matrices and the camera are converted back with S, so
the programs see exactly Unity's values. glTF from AssetRipper: v = 1 - v_unity, tangent = (-x, y, z, -w) * unity.

  python3 -I _tools/arb2gd.py            -> CW_Godot/shaders/gen/*.gdshader + *.json (uniform map for SceneVisuals)
"""
import json, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "CW_Godot/shaders/gen"

# ------------------------------------------------------------------------------------------- shader sources by name

DEFERRED_INC = '#include "res://shaders/unity_deferred_common.gdshaderinc"'
def notan(src):
    """perf defines before the include: CW_NO_TANGENT when the program never reads the tangent (the include then does not
    touch TANGENT/BINORMAL, so Godot does not require mesh tangents: it warned on every draw of a tangent-less mesh, e.g.
    particles); CW_HAS_SHADOW_SKIP for passes without a ShadowCaster."""
    i = src.find(DEFERRED_INC)
    if i < 0: return src
    body = src[i + len(DEFERRED_INC):]
    pre = ""
    if not ("u_vtangent" in body or re.search(r"\b(TANGENT|BINORMAL)\b", body)): pre += "#define CW_NO_TANGENT\n"
    # perf: passes without a ShadowCaster discard at the start of the fragment in the shadow-map cameras (see the include)
    if "CW_SHADOW_SKIP" in body: pre += "#define CW_HAS_SHADOW_SKIP\n"
    return src[:i] + pre + src[i:]

def shader_asset_texts():
    """main project Shader/*.asset (class 48): the compiled ShaderLab text is the YAML string m_Script. The map-project
    .shader copies of these are AssetRipper placeholders ("DummyShaderTextExporter"), so these take priority."""
    import yaml
    out = {}
    for f in sorted((ROOT / "Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets").rglob("*.asset")):
        head = f.read_text(errors="ignore")[:200]
        if "!u!48 " not in head: continue
        d = yaml.load(f.read_text(errors="ignore").split("\n", 3)[3], Loader=yaml.CSafeLoader)
        t = (d or {}).get("Shader", {}).get("m_Script") or ""
        m = re.search(r'^\s*Shader\s+"([^"]+)"', t, re.M)
        if m and "SubProgram" in t: out[m.group(1)] = (f, t)
    return out


def shader_sources():
    srcs = dict(shader_asset_texts())
    roots = [ROOT / "Unity/AssetRipper_Export/OriginalShaders", ROOT / "Unity/AssetRipper_Export/BuiltinShaders",
             ROOT / "Unity/AssetRipper_Export/CWClient_Full/ExportedProject/Assets/Shader",
             ROOT / "Unity/AssetRipper_Export/PrimaryContent_Bundles/Assets"]
    roots += sorted((ROOT / "Unity/_maps").glob("*/project/ExportedProject/Assets"))
    roots += sorted((ROOT / "Unity/_entities").glob("*/project/ExportedProject/Assets"))
    # the per-map/per-entity project copies are DummyShaderTextExporter placeholders (or have no programs); the raw
    # AssetBundle dump of the same asset (glb/Assets/*.bytes, and PrimaryContent_Bundles) still holds the compiled
    # SubPrograms, so a source with programs replaces one without.
    roots += sorted((ROOT / "Unity/_maps").glob("*/glb/Assets"))
    roots += sorted((ROOT / "Unity/_entities").glob("*/glb/Assets"))
    # ShaderLab the game compiles from strings at run time (new Material(string)): copied from the game code, see each file
    roots += [ROOT / "_tools/runtime_shaders"]
    for r in roots:
        for f in sorted(list(r.rglob("*.shader")) + list(r.rglob("*.bytes"))):
            t = f.read_text(errors="ignore")
            m = re.search(r'^\s*Shader\s+"([^"]+)"', t, re.M)
            if not m or "DummyShaderTextExporter" in t: continue
            n = m.group(1)
            if n in srcs and ("SubProgram" in srcs[n][1] or "SubProgram" not in t): continue
            srcs[n] = (f, t)
    return srcs


def properties(text):
    """Properties block -> {name: (type, default)}; type in Color/Vector/Float/Range/2D/Cube/Rect/3D"""
    m = re.search(r'Properties\s*\{(.*?)\n\}', text, re.S)
    props = {}
    if not m: return props
    for line in m.group(1).splitlines():
        pm = re.match(r'\s*(\w+)\s*\("[^"]*",\s*([A-Za-z0-9]+)(?:\([^)]*\))?\)\s*=\s*(.*)$', line)
        if not pm: continue
        name, typ, val = pm.groups()
        if typ in ("Color", "Vector"):
            nums = [float(x) for x in re.findall(r'-?[\d.]+(?:e-?\d+)?', val)][:4]
            props[name] = (typ, (nums + [0, 0, 0, 0])[:4])
        elif typ in ("Float", "Range"):
            props[name] = ("Float", float(re.findall(r'-?[\d.]+(?:e-?\d+)?', val)[0]))
        else:
            dm = re.search(r'"(\w*)"', val)
            props[name] = (typ, dm.group(1) if dm else "")
    return props


def pass_block(text, lightmode):
    """text of the first SubShader pass tagged LIGHTMODE=<lightmode>"""
    i = text.find(f'"LIGHTMODE"="{lightmode}"')
    if i < 0: return None
    start = text.rfind(" Pass {", 0, i)
    ends = [e for e in (text.find("\n Pass {", i), text.find("\nSubShader", i), text.find("\nFallback", i)) if e > 0]
    return text[start: min(ends) if ends else len(text)]


def programs(block):
    """yield (kind, keywords:set, header, arb_text) for opengl subprograms of a pass"""
    for pm in re.finditer(r'Program "(vp|fp)" \{', block):
        kind = pm.group(1)
        end = block.find('\nProgram "', pm.end())
        sub = block[pm.end(): end if end > 0 else len(block)]
        for sm in re.finditer(r'SubProgram "opengl " \{\s*(?:Keywords \{([^}]*)\})?(.*?)"(?:[0-9.]+-)?(!!ARB(?:vp|fp)1\.0.*?)"\s*\}', sub, re.S):
            kws = set(re.findall(r'"([^"]+)"', sm.group(1) or ""))
            yield kind, kws, sm.group(2), sm.group(3)


def pick(block, kind, want):
    best = None
    for k, kws, header, arb in programs(block):
        if k != kind: continue
        if not kws or kws <= want:
            score = len(kws & want)
            if best is None or score > best[0]: best = (score, header, arb)
    return (best[1], best[2]) if best else (None, None)


# ------------------------------------------------------------------------------------------- ARB -> GLSL
SCALAR_OPS = {"RCP", "RSQ", "EX2", "LG2", "COS", "SIN", "EXP", "LOG"}


def swz(s):
    if not s: return ""
    s = s.lstrip(".")
    return "." + (s * 4 if len(s) == 1 else s)


class Prog:
    """one ARB program -> list of GLSL statements; collects the inputs/uniforms it needs"""

    def __init__(self, arb, header, kind, prefix, ctx):
        self.kind, self.prefix, self.ctx = kind, prefix, ctx
        self.header = header or ""
        self.named = {}       # local index -> (name, kind 'vec'|'float'|'mat', row)
        for hm in re.finditer(r'(Vector|Float|Matrix)\s+(\d+)\s+\[(\w+)\]', self.header):
            typ, idx, name = hm.group(1), int(hm.group(2)), hm.group(3)
            if typ == "Matrix":
                for r in range(4): self.named[idx + r] = (name, "mat", r)
            else:
                self.named[idx] = (name, "float" if typ == "Float" else "vec", 0)
        self.textures = {}    # unit -> (name, dim)
        for tm in re.finditer(r'SetTexture\s+(\d+)\s+\[(\w+)\]\s+(\w+)(?:\s+\d+)?', self.header):
            self.textures[int(tm.group(1))] = (tm.group(2), tm.group(3))
        self.params = {}      # c index -> glsl expr
        self.temps = set(); self.stmts = []; self.outputs = set(); self.inputs = set()
        self.address = False  # uses ARL A0.x (relative constant indexing, e.g. GlobalFog's _FrustumCornersWS)
        self.parse(arb)
        if self.address: self.stmts.insert(0, "int a_A0 = 0;")
        # A vertex program that writes result.position straight from vertex.position (Hidden/ScreenMask and other
        # screen-space masks) is clip space, not model space: Godot must take that position over its own MVP.
        joined = " ".join(self.stmts)
        self.clip_passthrough = (kind == "vp" and "u_vpos" in joined
            and not any(m in joined for m in ("U_MVP", "U_MV", "U_P", "U_O2W", "U_W2O")))

    # -- operands
    def local_expr(self, i):
        if i in self.named:
            name, k, row = self.named[i]
            self.ctx.uses.add(name)
            if k == "mat": return f"row({self.ctx.uname(name, 'mat')}, {row})"
            if k == "float": return f"vec4({self.ctx.uname(name, 'float')}, 0.0, 0.0, 0.0)"
            return self.ctx.uname(name, "vec")
        return "vec4(0.0)"

    def state_expr(self, s):
        m = re.match(r'state\.matrix\.(mvp|modelview\[0\]|projection|modelview|texture\[(\d+)\])(?:\.row\[(\d+)\])?', s)
        if m:
            which = m.group(1)
            mat = {"mvp": "U_MVP", "modelview[0]": "U_MV", "modelview": "U_MV", "projection": "U_P"}.get(which, "mat4(1.0)")
            self.ctx.uses.add(mat)
            return mat, 4
        if s.startswith("state.lightmodel.ambient"):
            self.ctx.uses.add("glstate_lightmodel_ambient"); return "cw_ambient_ff", 1
        raise SystemExit(f"unsupported state {s}")

    def parse(self, arb):
        body = arb
        # PARAM c[N] = { ... };
        for pm in re.finditer(r'PARAM\s+(\w+)\[(\d+)\]\s*=\s*\{(.*?)\};', body, re.S):
            items = []
            depth = 0; cur = ""
            for ch in pm.group(3):
                if ch == "{": depth += 1
                if ch == "}": depth -= 1
                if ch == "," and depth == 0: items.append(cur.strip()); cur = ""
                else: cur += ch
            if cur.strip(): items.append(cur.strip())
            k = 0
            for it in items:
                it = re.sub(r'\s+', ' ', it)
                lm = re.match(r'program\.local\[(\d+)(?:\.\.(\d+))?\]', it)
                if lm:
                    a = int(lm.group(1)); b = int(lm.group(2) or a)
                    for i in range(a, b + 1): self.params[k] = self.local_expr(i); k += 1
                elif it.startswith("{"):
                    nums = [x.strip() for x in it.strip("{} ").split(",")]
                    nums = [self.num(x) for x in nums]
                    while len(nums) < 4: nums.append(nums[-1] if len(nums) == 1 else "0.0")
                    self.params[k] = f"vec4({', '.join(nums[:4])})"; k += 1
                elif it.startswith("state."):
                    expr, n = self.state_expr(it)
                    if n == 4:
                        for r in range(4): self.params[k] = f"row({expr}, {r})"; k += 1
                    else:
                        self.params[k] = expr; k += 1
                else:
                    raise SystemExit("PARAM item " + it)
        for line in body.splitlines():
            line = line.split("#")[0].strip()
            if not line or line.startswith(("!!ARB", "OPTION", "PARAM", "END", "\t", "state.", "program.")) or line.startswith("{"): continue
            if line.startswith("TEMP"):
                for t in re.findall(r'\w+', line[4:]): self.temps.add(t)
                continue
            if line.startswith("ADDRESS"): self.address = True; continue
            self.instr(line.rstrip(";"))

    @staticmethod
    def num(x):
        x = x.strip()
        return x if any(ch in x for ch in ".e") else x + ".0"

    def operand(self, op):
        op = op.strip(); neg = op.startswith("-"); op = op.lstrip("-")
        m = re.match(r'^([\w.]+(?:\[[^\]]+\])?(?:\.\w+(?:\[\d+\])?)?)$', op)
        # split swizzle: last .xyzw-only component
        sm = re.match(r'^(.*?)(\.[xyzw]{1,4})?$', op)
        base, sw = sm.group(1), sm.group(2) or ""
        expr = self.base_expr(base)
        e = f"({expr}){swz(sw)}" if sw else f"({expr})"
        return f"(-{e})" if neg else e

    def base_expr(self, b):
        if b in self.temps: return f"{self.prefix}{b}"
        m = re.match(r'^c\[(\d+)\]$', b)
        if m: return self.params[int(m.group(1))]
        m = re.match(r'^c\[A0\.x\s*\+\s*(\d+)\]$', b)
        if m:
            i0 = int(m.group(1)); self.address = True
            name = self.named.get(i0)
            if name and name[1] == "mat":
                self.ctx.uses.add(name[0])
                return f"row({self.ctx.uname(name[0], 'mat')}, a_A0)"
            return f"cw_csel(a_A0, {self.params[i0]}, {self.params[i0 + 1]}, {self.params[i0 + 2]}, {self.params[i0 + 3]})"
        m = re.match(r'^program\.local\[(\d+)\]$', b)
        if m: return self.local_expr(int(m.group(1)))
        if self.kind == "vp":
            m = re.match(r'^vertex\.(position|normal|color|texcoord\[(\d+)\]|texcoord|attrib\[(\d+)\])$', b)
            if m:
                w = m.group(1)
                if w == "position": return "u_vpos"
                if w == "normal": return "vec4(u_vnormal, 0.0)"
                if w == "color": return "u_vcolor"
                if w.startswith("texcoord"):
                    n = int(m.group(2) or 0); return f"u_vtc{min(n, 1)}"
                if w.startswith("attrib"):
                    n = int(m.group(3))
                    if n == 14: return "u_vtangent"
                    raise SystemExit(f"attrib {n}")
        else:
            m = re.match(r'^fragment\.(texcoord\[(\d+)\]|texcoord|color(?:\.primary)?|position)$', b)
            if m:
                w = m.group(1)
                if w.startswith("texcoord"):
                    n = int(m.group(2) or 0); self.inputs.add(n); return f"{self.ctx.vary(self.prefix, n)}"
                if w.startswith("color"): return "u_fcolor"
                if w == "position": return "FRAGCOORD"
        if b.startswith("state."):
            expr, n = self.state_expr(b); return expr
        raise SystemExit(f"operand {b}")

    def dest(self, d):
        sm = re.match(r'^(.*?)(\.[xyzw]{1,4})?$', d.strip())
        base, mask = sm.group(1), (sm.group(2) or ".xyzw")[1:]
        if base in self.temps: return f"{self.prefix}{base}", mask
        m = re.match(r'^result\.(texcoord\[(\d+)\]|texcoord|color|position|fogcoord|color\.primary)$', base)
        if m:
            w = m.group(1)
            if w.startswith("texcoord"):
                n = int(m.group(2) or 0); self.outputs.add(n); return self.ctx.vary(self.prefix, n), mask
            if w.startswith("color"):
                # vertex program result.color = the interpolated fragment.color (Godot: vertex COLOR -> fragment COLOR)
                return ("COLOR" if self.kind == "vp" else f"{self.prefix}out"), mask
            if w == "position": return f"{self.prefix}pos", mask
            if w == "fogcoord": return f"{self.prefix}fog", mask
        raise SystemExit(f"dest {d}")

    def instr(self, line):
        m = re.match(r'^(\w+?)(_SAT)?\s+(.*)$', line)
        op, sat, rest = m.group(1), m.group(2), m.group(3)
        args = self.split_args(rest)
        if op == "ARL":
            src = self.operand(args[1]); self.address = True
            # operand() always yields a vec4 (single components are duplicated), ARL takes the source's x
            self.stmts.append(f"a_A0 = int(floor(({src}).x));")
            return
        if op == "KIL":
            self.stmts.append(f"if (any(lessThan({self.operand(args[0])}, vec4(0.0)))) discard;"); return
        d, mask = self.dest(args[0])
        a = [self.operand(x) for x in (args[1:2] if op in ("TEX", "TXP", "TXB") else args[1:])]
        if op in ("TEX", "TXP", "TXB"):
            unit = int(re.search(r'texture\[(\d+)\]', args[2]).group(1)); dim = args[3].strip()
            name, _ = self.textures.get(unit, (f"tex{unit}", dim))
            if name == "_LightBuffer":
                e = "cw_lightbuf"
            elif name == "_CameraDepthTexture":
                # Godot's depth texture (Compatibility renderer) is addressed bottom-up like Unity's screen coordinates:
                # no v flip (verified with CW_Godot/tests/depth_check.gd on a tilted wall)
                self.ctx.uses.add(name); u = self.ctx.uname(name, "tex"); coord = a[0]
                e = f"texture({u}, ({coord}).xy / ({coord}).w)" if op == "TXP" else f"texture({u}, ({coord}).xy)"
            else:
                self.ctx.uses.add(name); u = self.ctx.uname(name, "cube" if dim == "CUBE" else "tex")
                coord = a[0]
                if dim == "CUBE":
                    e = f"texture({u}, ({coord}).xyz)"
                elif op == "TXP":
                    e = f"{self.tex2d()}({u}, uuv(({coord}).xy / ({coord}).w, {self.ctx.uname(name, 'clamp')}))"
                else:
                    e = f"{self.tex2d()}({u}, uuv(({coord}).xy, {self.ctx.uname(name, 'clamp')}))"
        else:
            e = self.alu(op, a)
        if sat: e = f"clamp({e}, 0.0, 1.0)"
        if op in SCALAR_OPS or op in ("POW", "DP3", "DP4", "DPH"):
            e = f"vec4({e})"
        self.stmts.append(f"{d}.{mask} = ({e}).{mask};")

    def tex2d(self):
        # fragment programs: cw_tex2d = Unity's sampling (masterTextureLimit + GL_LINEAR_MIPMAP_NEAREST); vertex: plain
        return "cw_tex2d" if self.kind == "fp" else "texture"

    @staticmethod
    def split_args(rest):
        out = []; depth = 0; cur = ""
        for ch in rest:
            if ch in "[{": depth += 1
            if ch in "]}": depth -= 1
            if ch == "," and depth == 0: out.append(cur.strip()); cur = ""
            else: cur += ch
        if cur.strip(): out.append(cur.strip())
        return out

    @staticmethod
    def alu(op, a):
        s = lambda x: f"({x}).x"
        if op == "MOV": return a[0]
        if op == "ADD": return f"{a[0]} + {a[1]}"
        if op == "SUB": return f"{a[0]} - {a[1]}"
        if op == "MUL": return f"{a[0]} * {a[1]}"
        if op == "MAD": return f"{a[0]} * {a[1]} + {a[2]}"
        if op == "DP3": return f"dot(({a[0]}).xyz, ({a[1]}).xyz)"
        if op == "DP4": return f"dot({a[0]}, {a[1]})"
        if op == "DPH": return f"dot(({a[0]}).xyz, ({a[1]}).xyz) + ({a[1]}).w"
        if op == "MAX": return f"max({a[0]}, {a[1]})"
        if op == "MIN": return f"min({a[0]}, {a[1]})"
        if op == "ABS": return f"abs({a[0]})"
        if op == "FRC": return f"fract({a[0]})"
        if op == "FLR": return f"floor({a[0]})"
        if op == "SLT": return f"vec4(lessThan({a[0]}, {a[1]}))"
        if op == "SGE": return f"vec4(greaterThanEqual({a[0]}, {a[1]}))"
        if op == "CMP": return f"mix({a[2]}, {a[1]}, vec4(lessThan({a[0]}, vec4(0.0))))"
        if op == "LRP": return f"{a[0]} * {a[1]} + (vec4(1.0) - {a[0]}) * {a[2]}"
        if op == "XPD": return f"vec4(cross(({a[0]}).xyz, ({a[1]}).xyz), 0.0)"
        if op == "RCP": return f"1.0 / {s(a[0])}"
        if op == "RSQ": return f"inversesqrt(abs({s(a[0])}))"
        if op == "EX2": return f"exp2({s(a[0])})"
        if op == "LG2": return f"log2({s(a[0])})"
        if op == "POW": return f"pow({s(a[0])}, {s(a[1])})"
        if op == "COS": return f"cos({s(a[0])})"
        if op == "SIN": return f"sin({s(a[0])})"
        if op == "SCS": return f"vec4(cos({s(a[0])}), sin({s(a[0])}), 0.0, 0.0)"
        raise SystemExit("op " + op)


class Ctx:
    def __init__(self):
        self.uses = set(); self.unis = {}; self.varys = {}
        self.vertex_lights = False   # LightMode Vertex pass: unity_Light* = the object's vertex lights (cw_vertex_lights)

    def uname(self, name, kind):
        if name in ("_Object2World", "_World2Object", "U_MVP", "U_MV", "U_P"):
            return {"_Object2World": "U_O2W", "_World2Object": "U_W2O"}.get(name, name)
        engine = {"_WorldSpaceCameraPos": "U_CAMPOS", "unity_Scale": "U_SCALE", "_ProjectionParams": "cw_proj_params",
                  "unity_Ambient": "cw_ambient", "unity_SHAr": "U_SHAr", "unity_SHAg": "U_SHAg", "unity_SHAb": "U_SHAb", "unity_SHBr": "U_ZERO",
                  "unity_SHBg": "U_ZERO", "unity_SHBb": "U_ZERO", "unity_SHC": "U_ZERO", "unity_LightmapFade": "cw_lightmap_fade",
                  "_Time": "U_TIME", "_ZBufferParams": "U_ZBUF", "unity_LightmapST": "u_lightmap_st", "_WorldSpaceLightPos0": "U_LIGHTPOS0",
                  "_LightColor0": "U_LIGHTCOL0", "unity_4LightPosX0": "U_ZERO", "unity_4LightPosY0": "U_ZERO",
                  "unity_4LightPosZ0": "U_ZERO", "unity_4LightAtten0": "U_ZERO", "unity_LightColor0": "U_ZERO",
                  "unity_LightColor1": "U_ZERO", "unity_LightColor2": "U_ZERO", "unity_LightColor3": "U_ZERO"}
        vl = re.match(r'unity_Light(Color|Position|Atten)(\d)$', name)
        if self.vertex_lights and kind == "vec" and vl:
            self.uses.add("vertex_lights"); return f"cw_vl_{vl.group(1)[:3].lower()}[{vl.group(2)}]"
        if kind in ("vec", "float") and name in engine: return engine[name]
        if name in ("unity_Lightmap", "unity_LightmapInd"):
            if kind == "clamp": return "true"
            return "u_lightmap"
        key = {"tex": "t", "cube": "tc", "clamp": "clamp", "vec": "v", "float": "f", "mat": "m"}[kind]
        u = f"{key}{name}"
        self.unis[u] = (kind, name)
        return u

    def vary(self, prefix, n):
        v = f"{prefix}tc{n}"; self.varys[v] = True; return v


# Unity shaders whose vertex programs use the raw (non-normalized) tangent; see CW_TANGENT_FROM_CUSTOM0 in the include.
TANGENT_FROM_CUSTOM0 = {"Hidden/TerrainEngine/Details/BillboardWavingDoublePass"}

def gen_deferred(sname, text, lightmapped):
    want_final = {"LIGHTMAP_ON" if lightmapped else "LIGHTMAP_OFF", "DIRLIGHTMAP_OFF", "HDR_LIGHT_PREPASS_OFF"}
    base = pass_block(text, "PrePassBase"); final = pass_block(text, "PrePassFinal")
    if not base or not final: return None
    ctx = Ctx()
    bvh, bv = pick(base, "vp", set()); bfh, bf = pick(base, "fp", set())
    fvh, fv = pick(final, "vp", want_final); ffh, ff = pick(final, "fp", want_final)
    if not (bv and bf and fv and ff): return None
    P = {"bv": Prog(bv, bvh, "vp", "b_", ctx), "bf": Prog(bf, bfh, "fp", "b_", ctx),
         "fv": Prog(fv, fvh, "vp", "f_", ctx), "ff": Prog(ff, ffh, "fp", "f_", ctx)}
    props = properties(text)
    L = []
    L.append(f"// GENERATED by _tools/arb2gd.py from Unity shader \"{sname}\" ({'LIGHTMAP_ON' if lightmapped else 'LIGHTMAP_OFF'}), "
             "compiled ARB programs translated 1:1. Do not edit.")
    L.append("shader_type spatial;")
    # Cull state: the PrePassBase pass's own, else the SubShader-level one (before the first Pass); Unity default Back.
    # (was hardcoded cull_back: Cull Off shaders such as Hidden/TerrainEngine/Details/WavingDoublePass lost back faces)
    cm = re.search(r'\n\s*Cull\s+(\w+)', base) or re.search(r'\n\s*Cull\s+(\w+)', text[:max(0, text.find("Pass"))])
    cull = {"off": "cull_disabled", "front": "cull_front"}.get(cm.group(1).lower() if cm else "back", "cull_back")
    L.append(f"render_mode unshaded, fog_disabled, {cull}, depth_draw_opaque;")
    L.append("#define CW_DEFERRED")
    # the billboard grass program reads tangent.xy as corner offsets (not unit length): the mesh carries it in CUSTOM0
    if sname in TANGENT_FROM_CUSTOM0: L.append("#define CW_TANGENT_FROM_CUSTOM0")
    L.append('#include "res://shaders/unity_deferred_common.gdshaderinc"')
    L += uniform_decls(ctx, props)
    for v in sorted(ctx.varys): L.append(f"varying vec4 {v};")
    L.append("varying vec3 u_wpos;")
    return finish_deferred(L, P, ctx, props, sname, lightmapped)


def uniform_decls(ctx, props):
    L = []
    for u, (kind, name) in sorted(ctx.unis.items()):
        if kind == "tex" and name == "_CameraDepthTexture":
            # Unity's camera depth texture = Godot's depth buffer copy (GL depth in [0,1], same projection)
            L.append(f"uniform sampler2D {u} : hint_depth_texture, filter_nearest, repeat_disable;"); continue
        if kind == "tex" and name in ("_GrabTexture", "_RefractionTex"):
            # GrabPass: Godot's screen texture is the framebuffer as drawn so far for this viewport
            L.append(f"uniform sampler2D {u} : hint_screen_texture, filter_linear, repeat_disable;"); continue
        if kind == "tex":
            d = props.get(name, ("2D", "white"))[1] or "white"
            hint = {"white": "hint_default_white", "black": "hint_default_black", "bump": "hint_normal", "gray": "hint_default_white"}.get(d, "hint_default_white")
            L.append(f"uniform sampler2D {u} : {hint}, filter_linear_mipmap, repeat_enable;")
        elif kind == "cube": L.append(f"uniform samplerCube {u} : filter_linear_mipmap;")
        elif kind == "clamp": L.append(f"uniform bool {u} = false;")
        elif kind == "float": L.append(f"uniform float {u} = {float(props.get(name, ('Float', 0.0))[1])};")
        elif kind == "vec":
            dv = props.get(name)
            if name.endswith("_ST"): dv = ("Vector", [1, 1, 0, 0])
            vals = dv[1] if dv and isinstance(dv[1], list) else [0, 0, 0, 0]
            L.append(f"uniform vec4 {u} = vec4({', '.join(str(float(x)) for x in vals)});")
        elif kind == "mat": L.append(f"uniform mat4 {u};")
    return L


def finish_deferred(L, P, ctx, props, sname, lightmapped):
    # vertex
    L.append("void vertex() {")
    L.append("\tUNITY_VERTEX_INPUTS")
    for key, pre in (("bv", "b_"), ("fv", "f_")):
        p = P[key]
        L.append(f"\t{{ vec4 {pre}pos; vec4 {pre}fog; " + " ".join(f"vec4 {pre}{t} = vec4(0.0);" for t in sorted(p.temps)))
        for s in p.stmts: L.append("\t\t" + s)
        L.append("\t}")
    L.append("}")
    # fragment
    L.append("void fragment() {")
    L.append("\tUNITY_FRAGMENT_INPUTS")
    p = P["bf"]
    L.append("\tvec4 b_out = vec4(0.0); " + " ".join(f"vec4 b_{t} = vec4(0.0);" for t in sorted(p.temps)))
    for s in p.stmts: L.append("\t" + s)
    L.append("\tvec4 cw_lightbuf = cw_light_buffer(b_out, u_wpos, U_CAMPOS.xyz);")
    p = P["ff"]
    L.append("\tvec4 f_out = vec4(0.0); " + " ".join(f"vec4 f_{t} = vec4(0.0);" for t in sorted(p.temps)))
    for s in p.stmts: L.append("\t" + s)
    L.append("\tUNITY_OUTPUT(f_out)")
    L.append("\tCW_SHADOW_CASTER")
    L.append("}")
    src = "\n".join(L) + "\n"
    meta = {"shader": sname, "lightmapped": lightmapped, "uniforms": {u: {"kind": k, "unity": n} for u, (k, n) in ctx.unis.items()},
            "props": {k: [v[0], v[1]] for k, v in props.items()}}
    return src, meta


GLSL_ENGINE = {
    # Unity's GLSL declares _WorldSpaceCameraPos as vec3 (U_CAMPOS is the vec4 register the ARB programs read)
    "_Object2World": "U_O2W", "_World2Object": "U_W2O", "_WorldSpaceCameraPos": "U_CAMPOS.xyz",
    "_ProjectionParams": "cw_proj_params", "_Time": "U_TIME", "unity_Scale": "U_SCALE",
    "_ScreenParams": "cw_screen_params", "_ZBufferParams": "U_ZBUF",
    "gl_ModelViewProjectionMatrix": "U_MVP", "gl_ModelViewMatrix": "U_MV", "gl_ProjectionMatrix": "U_P",
    "gl_Vertex": "u_vpos", "gl_Normal": "u_vnormal", "gl_Color": "u_vcolor",
    "gl_MultiTexCoord0": "u_vtc0", "gl_MultiTexCoord1": "u_vtc1",
}


def _call_args(t, start):
    """text of the argument list of the call whose '(' is at start (balanced)"""
    depth = 0; i = start
    while i < len(t):
        if t[i] == "(": depth += 1
        elif t[i] == ")":
            depth -= 1
            if depth == 0: return t[start + 1:i], i + 1
        i += 1
    return "", i


def gen_glsl_spatial(sname, text, block, want, lod=0):
    """Unity's hlsl2glsl '!!GLSL' subprogram -> Godot spatial shader (used by FX/SimpleWater4, whose LOD 500/300
    SubShaders only carry GLSL programs). The Unity-space vertex is u_vpos; gl_Position (Unity clip space) becomes POSITION;
    texture2D/2DProj go through cw_tex2d + uuv like the ARB path; GrabPass/depth samplers use screen/depth hints."""
    glsl = None
    decl_re = re.compile(r'^\s*Profiler\b|^\s*Fog\b|^\s*ColorMask\b|^\s*ZTest\b', re.M)
    for m in re.finditer(r'SubProgram "opengl " \{\s*(?:Keywords \{([^}]*)\}\s*)?"!!GLSL\n(.*?)"\s*\}', block, re.S):
        kws = set(re.findall(r'"([^"]+)"', m.group(1) or ""))
        if kws == want: glsl = m.group(2); break
    if glsl is None: return None
    vm = re.search(r'#ifdef VERTEX\n(.*?)#endif', glsl, re.S)
    fm = re.search(r'#ifdef FRAGMENT\n(.*?)#endif', glsl, re.S)
    if not (vm and fm): return None
    props = properties(text); st = pass_state(block)
    unis = {}      # glsl uniform -> (godot name, kind, unity name, default)
    varys = []

    def translate(src, stage):
        # uniforms and varyings
        def uni(mm):
            typ, nm = mm.group(1), mm.group(2)
            if nm in unis: return ""
            if nm in GLSL_ENGINE: return ""   # provided by UNITY_VERTEX_INPUTS / the include
            if nm in ("_CameraDepthTexture",): unis[nm] = (f"t{nm}", "depth", nm, None); return ""
            if nm in ("_GrabTexture", "_RefractionTex"): unis[nm] = (f"t{nm}", "screen", nm, None); return ""
            kind = {"sampler2D": "tex", "samplerCube": "cube", "float": "float", "vec4": "vec", "mat4": "mat"}.get(typ)
            if not kind: raise SystemExit(f"glsl uniform {typ} {nm}")
            unis[nm] = (f"t{nm}" if kind in ("tex", "cube") else ("f" if kind == "float" else ("v" if kind == "vec" else "m")) + nm, kind, nm, None)
            return ""
        src = re.sub(r'uniform\s+(\w+)\s+(\w+)\s*;', uni, src)
        def vary(mm):
            line = mm.group(0)
            if line not in varys: varys.append(line)
            return ""
        src = re.sub(r'varying\s+\w+\s+\w+\s*;', vary, src)
        src = re.sub(r'^\s*#extension.*$', '', src, flags=re.M)
        # texture calls (before name substitution)
        def tex(mm):
            nm = mm.group(1)
            args, _ = _call_args(mm.group(0), mm.group(0).find("("))
            parts = [x.strip() for x in args.split(",", 1)]
            tname = unis.get(nm, (nm, "", nm, None))[0]
            coord = parts[1] if len(parts) > 1 else "vec2(0.0)"
            if mm.group(0).startswith("texture2DProj"):
                coord = f"({coord}).xy / ({coord}).w"
            return f"cw_tex2d({tname}, uuv({coord}, clamp_{nm}))"
        # simple balanced-call rewriter
        out = []; i = 0
        while True:
            k = src.find("texture2D", i)
            if k < 0: out.append(src[i:]); break
            out.append(src[i:k])
            proj = src.startswith("texture2DProj", k)
            par = src.find("(", k)
            args, end = _call_args(src, par)
            parts = [x.strip() for x in args.split(",", 1)]
            nm = parts[0]
            info = unis.get(nm, (nm, "tex", nm, None))
            tname, kind = info[0], info[1]
            coord = parts[1] if len(parts) > 1 else "vec2(0.0)"
            if proj: coord = f"({coord}).xy / ({coord}).w"
            if kind in ("depth", "screen"):
                # engine textures: addressed in screen space, top-down (no uuv flip, no mip sampling)
                out.append(f"texture({tname}, {coord})")
            else:
                out.append(f"cw_tex2d({tname}, uuv({coord}, clamp_{nm}))")
            i = end
        src = "".join(out)
        # engine names
        for k2, v2 in GLSL_ENGINE.items():
            src = re.sub(r'\b' + re.escape(k2) + r'\b', v2, src)
        for nm, (gn, kind, on, _d) in unis.items():
            src = re.sub(r'\b' + re.escape(nm) + r'\b', gn, src)
        if stage == "vp":
            src = re.sub(r'gl_Position\s*=\s*([^;]+);', r'POSITION = \1;', src)
            src = re.sub(r'void\s+main\s*\(\s*\)\s*\{', '{', src, count=1)
        else:
            src = src.replace("gl_FragData[0]", "a_out")
            src = re.sub(r'void\s+main\s*\(\s*\)\s*\{', '{', src, count=1)
        return src

    vs = translate(vm.group(1), "vp"); fs = translate(fm.group(1), "fp")
    L = [f"// GENERATED by _tools/arb2gd.py from Unity shader \"{sname}\" (GLSL subprogram, LOD {lod}), 1:1. Do not edit.",
         "shader_type spatial;", f"render_mode {render_mode(st)};", '#include "res://shaders/unity_deferred_common.gdshaderinc"']
    for nm, (gn, kind, on, _d) in sorted(unis.items()):
        if kind == "tex":
            d = props.get(on, ("2D", "white"))[1] or "white"
            L.append(f"uniform sampler2D {gn} : hint_default_white, filter_linear_mipmap, repeat_enable;")
            L.append(f"uniform bool clamp_{nm} = false;")
        elif kind == "depth": L.append(f"uniform sampler2D {gn} : hint_depth_texture, filter_nearest, repeat_disable;")
        elif kind == "screen": L.append(f"uniform sampler2D {gn} : hint_screen_texture, filter_linear, repeat_disable;")
        elif kind == "cube": L.append(f"uniform samplerCube {gn} : filter_linear_mipmap;")
        elif kind == "vec":
            dv = props.get(on); vals = dv[1] if dv and isinstance(dv[1], list) else [0, 0, 0, 0]
            L.append(f"uniform vec4 {gn} = vec4({', '.join(str(float(x)) for x in vals)});")
        elif kind == "float": L.append(f"uniform float {gn} = {float(props.get(on, ('Float', 0.0))[1])};")
        else: L.append(f"uniform mat4 {gn};")
    for v in varys: L.append(v)
    L.append("varying vec3 u_wpos;")   # written by UNITY_VERTEX_INPUTS (unity_deferred_common), like the ARB paths
    L += ["void vertex() {", "\tUNITY_VERTEX_INPUTS", vs, "}", "void fragment() {", "\tUNITY_FRAGMENT_INPUTS",
          "\tvec4 a_out = vec4(0.0);", fs, "\tUNITY_OUTPUT(a_out)", "\tALPHA = clamp(a_out.a, 0.0, 1.0);", "}"]
    meta = {"shader": sname, "lightmapped": False, "lod": lod, "queue": queue_of(text),
            # engine textures (depth/screen) are bound by their hints; do not let Fill overwrite them
            "uniforms": dict([(gn, {"kind": kind, "unity": on}) for nm, (gn, kind, on, _d) in unis.items() if kind not in ("depth", "screen")]
                             + [(f"clamp_{nm}", {"kind": "clamp", "unity": on}) for nm, (gn, kind, on, _d) in unis.items() if kind == "tex"]),
            "props": {k: [v_[0], v_[1]] for k, v_ in props.items()}}
    return "\n".join(L) + "\n", meta


def gen_water(sname, text):
    out = []
    for lod, sub in subshader_blocks(text):
        pm = re.search(r'\n Pass \{', sub)
        if not pm: continue
        end = sub.find("\n Pass {", pm.end())
        block = sub[pm.start(): end if end > 0 else len(sub)]
        for refl in ("WATER_REFLECTIVE", "WATER_SIMPLE"):
            for edge in ("WATER_EDGEBLEND_ON", "WATER_EDGEBLEND_OFF"):
                for disp in ("WATER_VERTEX_DISPLACEMENT_ON", "WATER_VERTEX_DISPLACEMENT_OFF"):
                    want = {refl, edge, disp}
                    try: r = gen_glsl_spatial(sname, text, block, want, lod)
                    except SystemExit as e: print(f"FAIL {sname} water {sorted(want)}: {e}"); r = None
                    if not r:
                        # the low-quality SubShader (LOD 200) has one unkeyworded ARB program pair for every keyword combination
                        try: r = gen_always(sname, text, block=block, want=want, lod=lod)
                        except SystemExit as e: print(f"FAIL {sname} water ARB {sorted(want)}: {e}"); r = None
                    if not r: continue
                    src, meta = r
                    key = "w%d_%s_%s_%s" % (lod, "r" if refl == "WATER_REFLECTIVE" else "s",
                                            "eon" if edge == "WATER_EDGEBLEND_ON" else "eoff",
                                            "don" if disp == "WATER_VERTEX_DISPLACEMENT_ON" else "doff")
                    out.append((key, src, meta))
    return out


def subshader_blocks(text):
    out = []
    for m in re.finditer(r'^\s*SubShader\s*\{', text, re.M):
        i = text.find("{", m.start()); depth = 0; j = i
        while j < len(text):
            if text[j] == "{": depth += 1
            elif text[j] == "}":
                depth -= 1
                if depth == 0: break
            j += 1
        body = text[i:j + 1]
        head = body[:body.find("Pass")] if "Pass" in body else body
        lm = re.search(r'LOD\s+(\d+)', head)
        out.append((int(lm.group(1)) if lm else 0, body))
    return out


def pass_state(block):
    st = {"blend": None, "zwrite": True, "cull": "back"}
    m = re.search(r'\n\s*Blend\s+(\w+)\s+(\w+)', block)
    if m: st["blend"] = (m.group(1), m.group(2))
    if re.search(r'\n\s*ZWrite\s+Off', block): st["zwrite"] = False
    m = re.search(r'\n\s*Cull\s+(\w+)', block)
    if m: st["cull"] = m.group(1).lower()
    return st


def alpha_stmt(st, expr):
    """the ALPHA write for a blended pass. Godot's spatial blend_add is GL (SRC_ALPHA, ONE) (tests/blend_add_alpha.gd), so
    Unity's Blend One One needs ALPHA = 1 to add the source unweighted; other blends keep the pass's alpha."""
    b = st["blend"]
    if b and (b[0].lower(), b[1].lower()) == ("one", "one"): return "\tALPHA = 1.0;   // Blend One One (blend_add is SRC_ALPHA, ONE)"
    return f"\tALPHA = {expr};"


def render_mode(st):
    modes = ["unshaded", "fog_disabled"]
    modes.append({"off": "cull_disabled", "front": "cull_front"}.get(st["cull"], "cull_back"))
    b = st["blend"]
    if b:
        b = (b[0].lower(), b[1].lower())
        if b in (("srcalpha", "oneminussrcalpha"),): modes.append("blend_mix")
        elif b in (("one", "one"), ("srcalpha", "one")): modes.append("blend_add")
        elif b in (("dstcolor", "zero"), ("zero", "srccolor")): modes.append("blend_mul")
        elif b == ("one", "oneminussrcalpha"): modes.append("blend_premul_alpha")
        elif b == ("one", "oneminussrccolor"): modes.append("blend_mul")   # pass 1 of 2 (see gen_always)
        elif b == ("zero", "zero"): pass   # dst = 0: opaque black (gen_always); Godot spatial shaders have no blend_disabled
        else: raise SystemExit(f"blend {b}")
    modes.append("depth_draw_opaque" if st["zwrite"] else "depth_draw_never")
    return ", ".join(modes)


def gen_always(sname, text, soft=False, block=None, want=None, lod=0):
    """single-pass shaders without lighting (no LightMode tag or LightMode Always): vertex + fragment program 1:1"""
    if block is None:
        if "PrePassFinal" in text or "ForwardBase" in text: return None
        m = re.search(r'\n Pass \{', text)
        if not m: return None
        end = text.find("\n Pass {", m.end())
        block = text[m.start(): end if end > 0 else len(text)]
        lm = re.search(r'"LIGHTMODE"="(\w+)"', block)
        if lm and lm.group(1).lower() not in ("always", "vertex"): return None
    ctx = Ctx()
    ctx.vertex_lights = bool(re.search(r'"LIGHTMODE"="Vertex"', block))
    # SOFTPARTICLES_OFF: the ON variant needs _CameraDepthTexture (not ported yet; the original runs with softParticles on)
    if want is None: want = {"SOFTPARTICLES_ON"} if soft else {"SOFTPARTICLES_OFF"}
    vh, v = pick(block, "vp", want); fh, f = pick(block, "fp", want)
    if not (v and f): return None
    st = pass_state(block)
    at = re.search(r'AlphaTest\s+(\w+)\s+(\[\w+\]|[-\d.]+)', block)
    fog_off = bool(re.search(r'Fog\s*\{\s*Mode\s+Off', block))
    fogc = re.search(r'Fog\s*\{\s*Color\s+\(([^)]*)\)', block)
    P = {"v": Prog(v, vh, "vp", "a_", ctx), "f": Prog(f, fh, "fp", "a_", ctx)}
    props = properties(text)
    L = [f"// GENERATED by _tools/arb2gd.py from Unity shader \"{sname}\" (single unlit pass), compiled ARB programs 1:1. Do not edit.",
         "shader_type spatial;", f"render_mode {render_mode(st)};", '#include "res://shaders/unity_deferred_common.gdshaderinc"']
    L += uniform_decls(ctx, props)
    for vv in sorted(ctx.varys): L.append(f"varying vec4 {vv};")
    L.append("varying vec3 u_wpos;")
    if ctx.vertex_lights: L.insert(4, '#include "res://shaders/unity_ff_common.gdshaderinc"')
    L.append("void vertex() {"); L.append("\tUNITY_VERTEX_INPUTS")
    p = P["v"]
    if "vertex_lights" in ctx.uses:
        # Unity view matrix = CW_S * VIEW_MATRIX * CW_S (U_MV = it * U_O2W), lights picked at the object's center
        L.append("\tvec4 cw_vl_col[8]; vec4 cw_vl_pos[8]; vec4 cw_vl_att[8];")
        L.append("\tcw_vertex_lights(U_O2W[3].xyz, CW_S * VIEW_MATRIX * CW_S, cw_vl_col, cw_vl_pos, cw_vl_att);")
    L.append("\t{ vec4 a_pos; vec4 a_fog; " + " ".join(f"vec4 a_{t} = vec4(0.0);" for t in sorted(p.temps)))
    for x in p.stmts: L.append("\t\t" + x)
    if p.clip_passthrough: L.append("\t\tPOSITION = a_pos;")
    L.append("\t}"); L.append("}")
    L.append("void fragment() {"); L.append("\tUNITY_FRAGMENT_INPUTS")
    p = P["f"]
    L.append("\tvec4 a_out = vec4(0.0); " + " ".join(f"vec4 a_{t} = vec4(0.0);" for t in sorted(p.temps)))
    for x in p.stmts: L.append("\t" + x)
    if at:
        ref = at.group(2)
        if ref.startswith("["):
            pn = ref.strip("[]"); ctx.unis["f" + pn] = ("float", pn); L.insert(4, f"uniform float f{pn} = {float(props.get(pn, ('Float', 0.5))[1])};"); ref = "f" + pn
        else: ref = Prog.num(ref)
        op = {"greater": ">", "gequal": ">=", "less": "<", "lequal": "<=", "equal": "==", "notequal": "!="}.get(at.group(1).lower())
        if op: L.append(f"\tif (!(a_out.a {op} {ref})) discard;")
        elif at.group(1).lower() == "never": L.append("\tdiscard;")
    if fog_off:
        L.append("\t{ vec3 oc = clamp(a_out.rgb, 0.0, 1.0); ALBEDO = OUTPUT_IS_SRGB ? oc : to_linear(oc); }")
    elif fogc:
        c = [Prog.num(x) for x in fogc.group(1).split(",")][:3]
        L.append(f"\tUNITY_OUTPUT_PASSFOG(a_out, vec3({', '.join(c)}))")
    else:
        L.append("\tUNITY_OUTPUT(a_out)")
    zero = st["blend"] and tuple(x.lower() for x in st["blend"]) == ("zero", "zero")
    if zero:
        # Blend Zero Zero: the pass writes black over the drawn area (mask passes, e.g. Hidden/ScreenMask in the optic
        # camera: black + depth so nothing behind it draws). Opaque black; the alpha it would also zero is not read.
        L.append("\tALBEDO = vec3(0.0);")
    soft = st["blend"] and tuple(x.lower() for x in st["blend"]) == ("one", "oneminussrccolor")
    if soft:
        # Blend One OneMinusSrcColor = src + dst*(1-src): pass 1 (this shader, blend_mul) writes 1-src, pass 2 (next_pass,
        # blend_add, alpha 1) adds src. Exact per draw; src is the fogged, [0,1]-clamped output like the GL blend input.
        L.append("\tALBEDO = OUTPUT_IS_SRGB ? vec3(1.0) - ALBEDO : to_linear(vec3(1.0) - (OUTPUT_IS_SRGB ? ALBEDO : pow(ALBEDO, vec3(1.0 / 2.2))));")
    elif st["blend"] and not zero: L.append(alpha_stmt(st, "clamp(a_out.a, 0.0, 1.0)"))
    L.append("\tCW_SHADOW_SKIP" if st["blend"] else "\tCW_SHADOW_CASTER")
    L.append("}")
    meta = {"shader": sname, "lightmapped": False, "uniforms": {u: {"kind": k, "unity": n} for u, (k, n) in ctx.unis.items()},
            "props": {k: [v_[0], v_[1]] for k, v_ in props.items()}}
    if soft:
        L2 = list(L)
        L2[2] = L2[2].replace("blend_mul", "blend_add")
        k = max(n for n, x in enumerate(L2) if x.startswith("\tALBEDO = OUTPUT_IS_SRGB ? vec3(1.0) - ALBEDO"))
        L2[k] = "\tALPHA = 1.0;"
        meta["next_pass_src"] = "\n".join(L2) + "\n"
    return "\n".join(L) + "\n", meta


# Stencil reference of the screen-alpha masks below (gen_alpha_mask_chain). Godot's renderer leaves the stencil to materials.
ALPHA_MASK_STENCIL = 37


def gen_alpha_mask_chain(sname, text):
    """multi-pass shaders that use the screen's alpha channel as a mask (CW FX/OpticSightW, the scope lens): a pass with
    ColorMask A writes alpha 1 over the visible lens, a GrabPass copies the screen, and every later pass samples the grabbed
    alpha at its pixel and KILs where it is < 0.5. Those later passes draw enlarged/shifted copies of the lens (the
    magnified camera image, the vignette, the reticle) with ZTest Always, so the mask is what limits them to the lens.
    Godot can't write only the alpha channel or sample it back mid-pass, so this keeps the passes 1:1 and moves the mask to
    the stencil: the ColorMask A pass writes the stencil (no color), the later passes test it instead of the grabbed
    alpha, take their own clip position (their vertex programs scale and shift the mesh), ignore depth (ZTest Always) and
    draw in order as next_pass materials. The Blend Zero Zero ColorMask A pass before the mask (clears alpha) is not
    needed with a stencil. Returns [(src, meta)] in draw order, or None when the shader is not of this kind."""
    if "GrabPass" not in text or not re.search(r'\n\s*ColorMask A', text): return None
    grab = text.find("\n GrabPass {")
    blocks = []
    for m in re.finditer(r'\n Pass \{', text):
        ends = [e for e in (text.find("\n Pass {", m.end()), text.find("\n GrabPass {", m.end())) if e > 0]
        blocks.append((m.start(), text[m.start(): min(ends) if ends else len(text)]))
    mask = [b for at, b in blocks if at < grab and re.search(r'\n\s*ColorMask A', b) and not re.search(r'\n\s*Blend\s+Zero\s+Zero', b)]
    after = [b for at, b in blocks if at > grab]
    if len(mask) != 1 or not after: return None
    out = []
    st_m = pass_state(mask[0])
    at = re.search(r'AlphaTest\s+Greater\s+([-\d.]+)', mask[0])
    additive = [b for b in after if (pass_state(b)["blend"] or ("", ""))[0].lower() == "one" and (pass_state(b)["blend"] or ("", ""))[1].lower() == "one"]
    # An alpha-tested mask read by additive passes (CW FX/Collimator: the reticle's alpha scales its glow) keeps the
    # alpha's gradient as stacked stencil levels: mask k writes ALPHA_MASK_STENCIL+k where alpha > T[k] (later masks
    # overwrite), and the additive pass is drawn once per level where the stencil >= its level, weighted so the levels
    # add up to the midpoint of the alpha's band. The original multiplies by the exact alpha; 4 levels are close to it,
    # one level (alpha > 0.01 = 1) turned the glow halo around the reticle into a solid blob.
    if at and additive and len(additive) == len(after):
        T = [float(at.group(1)), 0.25, 0.5, 0.75]
        mids = [(T[k] + (T[k + 1] if k + 1 < len(T) else 1.0)) / 2 for k in range(len(T))]
        levels = [(T[k], ALPHA_MASK_STENCIL + 1 + k, mids[k] - (mids[k - 1] if k else 0.0)) for k in range(len(T))]
        compare = "compare_less_or_equal"   # ref <= stencil
    else:
        levels = [(None, ALPHA_MASK_STENCIL, 1.0)]
        compare = "compare_equal"
    for thr, ref, _ in levels:
        r = gen_always(sname, text, block=mask[0])
        if not r: return None
        src, meta = r
        modes = ["unshaded", "fog_disabled", {"off": "cull_disabled", "front": "cull_front"}.get(st_m["cull"], "cull_back"), "blend_mix", "depth_draw_never"]
        if re.search(r'\n\s*ZTest\s+Always', mask[0]): modes.append("depth_test_disabled")
        src = re.sub(r'^render_mode .*;$', f"render_mode {', '.join(modes)};\nstencil_mode write, compare_always, {ref};", src, count=1, flags=re.M)
        if thr is not None:
            src, n = re.subn(r'if \(!\(a_out\.a > [-\d.e]+\)\) discard;', f"if (!(a_out.a > {thr})) discard;   // stencil level {ref}", src)
            if n != 1: raise SystemExit("alpha-mask: no AlphaTest in the mask pass")
        L = src.split("\n"); k = max(j for j, x in enumerate(L) if x in ("\tCW_SHADOW_CASTER", "\tCW_SHADOW_SKIP"))
        L[k] = "\tALBEDO = vec3(0.0); ALPHA = 0.0;   // ColorMask A: no color, the mask goes to the stencil\n\tCW_SHADOW_SKIP"
        src = "\n".join(L)
        # Offset 0, -N: GL glPolygonOffset units are the depth buffer's smallest step (24 bit), N of them toward the camera.
        # The lens sits behind the scope's glass (Custom/OpticGlass, which writes depth); without the offset the mask fails
        # the depth test there. Godot's clip z is reversed (1 = near), so toward the camera is +z.
        om = re.search(r'\n\s*Offset\s+(-?[\d.]+)\s*,\s*(-?[\d.]+)', mask[0])
        if om and float(om.group(2)) != 0:
            L = src.split("\n"); vs = L.index("void vertex() {"); close = max(j for j in range(vs, L.index("void fragment() {")) if L[j] == "\t}")
            L.insert(close + 1, f"\tPOSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);\n\tPOSITION.z += {-float(om.group(2)) / 16777216.0:.7f} * POSITION.w;   // Offset {om.group(1)}, {om.group(2)}")
            src = "\n".join(L)
        src = src.replace("(single unlit pass)", "(alpha-mask pass -> stencil write, see gen_alpha_mask_chain)")
        out.append((src, meta))
    grab_re = re.compile(r'cw_tex2d\(t_GrabTexture, uuv\(\(\(a_\w+\)\)\.xy, clamp_GrabTexture\)\)')
    for i, b in enumerate(after):
        for _, ref, w in levels:
            r = gen_always(sname, text, block=b)
            if not r: raise SystemExit(f"alpha-mask pass {i + 1} not translated")
            src, meta = r
            st = pass_state(b)
            # the grabbed alpha becomes the stencil: a KIL test on it never fires inside the mask; a factor is the level's weight
            src, n = grab_re.subn(f"vec4({w:.6f})", src)
            if n != 1: raise SystemExit(f"alpha-mask pass {i + 1}: {n} _GrabTexture samples")
            src = "\n".join(x for x in src.split("\n") if "t_GrabTexture" not in x and "clamp_GrabTexture" not in x)
            for u in [u for u, v in meta["uniforms"].items() if v["unity"] == "_GrabTexture"]: del meta["uniforms"][u]
            # the clip position from the program's own object-space vertex (the scaled/shifted mesh), through Godot's
            # MODELVIEW/PROJECTION like every other generated shader (u_vpos mirrors x: undo it)
            L = src.split("\n")
            vs = L.index("void vertex() {"); ve = L.index("void fragment() {")
            k = next((j for j in range(vs, ve) if "row(U_MV, " in L[j]), None)
            mv = re.search(r'dot\(\((a_\w+)\), \(row\(U_MV, \d\)\)\)', L[k]) if k is not None else None
            if mv and mv.group(1) != "u_vpos":
                # (a program that transforms the plain vertex keeps Godot's own position, like the other generated shaders)
                L.insert(k, f"\t\tvec4 cw_obj = {mv.group(1)};")
                close = max(j for j in range(vs, L.index("void fragment() {")) if L[j] == "\t}")
                L.insert(close, "\t\tPOSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(-cw_obj.x, cw_obj.y, cw_obj.z, 1.0);")
            src = "\n".join(L)
            modes = ["unshaded", "fog_disabled", {"off": "cull_disabled", "front": "cull_front"}.get(st["cull"], "cull_back")]
            if st["blend"]:
                modes.append(render_mode(st).split(", ")[3])
            else:
                # no Blend (opaque RGB write): the transparent pipeline keeps it after the mask; alpha 1 writes the color as is
                modes.append("blend_mix")
                src = src.replace("\tCW_SHADOW_CASTER", "\tALPHA = 1.0;\n\tCW_SHADOW_SKIP")
            modes += ["depth_draw_never"] + (["depth_test_disabled"] if re.search(r'\n\s*ZTest\s+Always', b) else [])
            src = re.sub(r'^render_mode .*;$', f"render_mode {', '.join(modes)};\nstencil_mode read, {compare}, {ref};", src, count=1, flags=re.M)
            src = src.replace("(single unlit pass)", f"(pass {i + 1} after the GrabPass, stencil-masked, see gen_alpha_mask_chain)")
            out.append((src, meta))
    return out


def queue_of(text):
    m = re.search(r'"QUEUE"="(\w+)(?:([+-])(\d+))?"', text)
    if not m: return 2000
    base = {"background": 1000, "geometry": 2000, "alphatest": 2450, "transparent": 3000, "overlay": 4000}.get(m.group(1).lower(), 2000)
    if m.group(2): base += int(m.group(3)) * (1 if m.group(2) == "+" else -1)
    return base


def lod_of(text):
    """LOD of the first SubShader (Shader.maximumLOD / QualitySettings.maximumLODLevel select SubShaders by it)"""
    m = re.search(r'SubShader\s*\{(?:(?!\n\s*Pass\s*\{).)*?LOD\s+(\d+)', text, re.S)
    return int(m.group(1)) if m else 0


def gen_forward(sname, text, lightmapped):
    """shaders without deferred passes: Unity draws them after the light pre-pass with their ForwardBase pass
    (DIRECTIONAL main light, SH ambient; LIGHTMAP_ON uses the lightmap). ForwardAdd (extra pixel lights) not emitted."""
    block = pass_block(text, "ForwardBase")
    if not block: return None
    want = {"DIRECTIONAL", "SHADOWS_OFF", "LIGHTMAP_ON" if lightmapped else "LIGHTMAP_OFF", "DIRLIGHTMAP_OFF"}
    ctx = Ctx()
    vh, v = pick(block, "vp", want); fh, f = pick(block, "fp", want)
    if not (v and f): return None
    # only accept a variant whose keywords really include the lightmap state asked for
    for k, kws, h, a in programs(block):
        if a == f and kws and ("LIGHTMAP_ON" in kws) != lightmapped: return None
    st = pass_state(block)
    P = {"v": Prog(v, vh, "vp", "a_", ctx), "f": Prog(f, fh, "fp", "a_", ctx)}
    props = properties(text)
    L = [f"// GENERATED by _tools/arb2gd.py from Unity shader \"{sname}\" (ForwardBase {'LIGHTMAP_ON' if lightmapped else 'LIGHTMAP_OFF'}), compiled ARB programs 1:1. Do not edit.",
         "shader_type spatial;", f"render_mode {render_mode(st)};", '#include "res://shaders/unity_deferred_common.gdshaderinc"']
    L += uniform_decls(ctx, props)
    for vv in sorted(ctx.varys): L.append(f"varying vec4 {vv};")
    L.append("varying vec3 u_wpos;")
    L.append("void vertex() {"); L.append("\tUNITY_VERTEX_INPUTS")
    p = P["v"]
    L.append("\t{ vec4 a_pos; vec4 a_fog; " + " ".join(f"vec4 a_{t} = vec4(0.0);" for t in sorted(p.temps)))
    for x in p.stmts: L.append("\t\t" + x)
    if p.clip_passthrough: L.append("\t\tPOSITION = a_pos;")
    L.append("\t}"); L.append("}")
    L.append("void fragment() {"); L.append("\tUNITY_FRAGMENT_INPUTS")
    p = P["f"]
    L.append("\tvec4 a_out = vec4(0.0); " + " ".join(f"vec4 a_{t} = vec4(0.0);" for t in sorted(p.temps)))
    for x in p.stmts: L.append("\t" + x)
    L.append("\tUNITY_OUTPUT(a_out)")
    if st["blend"]: L.append(alpha_stmt(st, "clamp(a_out.a, 0.0, 1.0)"))
    L.append("\tCW_SHADOW_SKIP" if st["blend"] else "\tCW_SHADOW_CASTER")
    L.append("}")
    meta = {"shader": sname, "lightmapped": lightmapped, "queue": queue_of(text), "uniforms": {u: {"kind": k, "unity": n} for u, (k, n) in ctx.unis.items()},
            "props": {k: [v_[0], v_[1]] for k, v_ in props.items()}}
    return "\n".join(L) + "\n", meta


# ------------------------------------------------------------------------------------------- fixed function (LightMode Vertex)
# Unity 4 desktop GL draws these passes with real GL fixed-function state (apitrace of the original's weapon viewer):
#   lights: GL_DIFFUSE = GL_SPECULAR = color*intensity, GL_AMBIENT 0, point: constant 1, quadratic 25/range^2;
#   GL_LIGHT_MODEL_AMBIENT = RenderSettings.ambientLight * 0.5, LOCAL_VIEWER on, SEPARATE_SPECULAR_COLOR when asked;
#   material shininess = _Shininess * 128. Combiners = the pass's SetTexture blocks (ShaderLab), "double" = RGB_SCALE 2.
#   Spot: Unity's own emulation formula (CWClient.exe strings): spotAtt = saturate((rho - cos(a/2)) / (cos(a/4) - cos(a/2))).
def ff_value(tok, props, kind="vec"):
    tok = tok.strip()
    m = re.match(r'\[(\w+)\]', tok)
    if m: return ("prop", m.group(1))
    nums = re.findall(r'-?[\d.]+', tok)
    if nums:
        v = [float(x) for x in nums] + [1.0] * 4
        return ("lit", v[:4] if kind == "vec" else v[0])
    return ("lit", [0, 0, 0, 0] if kind == "vec" else 0.0)


def ff_src(tok, stage_tex):
    tok = tok.strip()
    one_minus = tok.startswith("one -") or tok.startswith("one-")
    if one_minus: tok = tok.split("-", 1)[1].strip()
    alpha = tok.endswith(" alpha")
    if alpha: tok = tok[:-6].strip()
    base = {"texture": stage_tex, "previous": "prev", "primary": "primary", "constant": "cconst"}.get(tok)
    if base is None: raise SystemExit(f"combine source {tok}")
    e = f"{base}.aaaa" if alpha else base
    return f"(vec4(1.0) - {e})" if one_minus else e


def ff_expr(expr, stage_tex):
    expr = expr.strip()
    m = re.match(r'^(.+?)\s+lerp\s*\((.+?)\)\s+(.+)$', expr)
    if m:
        a, t, b = ff_src(m.group(1), stage_tex), ff_src(m.group(2), stage_tex), ff_src(m.group(3), stage_tex)
        return f"mix({b}, {a}, ({t}).a)"
    m = re.match(r'^(.+?)\s*\*\s*(.+?)\s*(\+-|\+|-)\s*(.+)$', expr)
    if m:
        a, b, c = ff_src(m.group(1), stage_tex), ff_src(m.group(2), stage_tex), ff_src(m.group(4), stage_tex)
        op = m.group(3)
        return f"({a} * {b} + {c} - 0.5)" if op == "+-" else f"({a} * {b} {op} {c})"
    m = re.match(r'^(.+?)\s*(\+-|\*|\+|-|dot3)\s*(.+)$', expr)
    if m:
        a, b = ff_src(m.group(1), stage_tex), ff_src(m.group(3), stage_tex); op = m.group(2)
        if op == "+-": return f"({a} + {b} - 0.5)"
        if op == "dot3": return f"vec4(4.0 * dot(({a}).rgb - 0.5, ({b}).rgb - 0.5))"
        return f"({a} {op} {b})"
    return ff_src(expr, stage_tex)


def gen_ff(sname, text):
    if "PrePassFinal" in text or "ForwardBase" in text: return None
    # the pass's own LightMode tag: a SubShader-level Tags line can carry the same tag before any "Pass {" (e.g.
    # Particles/VertexLit Blended), so only an occurrence inside a pass (after the enclosing SubShader's start) counts
    i = -1
    for m in re.finditer(r'"LIGHTMODE"="Vertex"', text):
        if text.rfind(" Pass {", 0, m.start()) > text.rfind("SubShader", 0, m.start()): i = m.start(); break
    if i < 0:
        # passes with no LightMode and no programs (e.g. Unlit/Texture, Particles/*): same machinery, lighting from the pass
        m = re.search(r'\n Pass \{', text)
        if not m or 'Program "' in text: return None
        i = m.end()
    start = text.rfind(" Pass {", 0, i)
    ends = [e for e in (text.find("\n Pass {", i), text.find("\nSubShader", i), text.find("\nFallback", i)) if e > 0]
    block = text[start: min(ends) if ends else len(text)]
    if 'Program "' in block: return None
    props = properties(text)
    st = pass_state(block)
    lighting = bool(re.search(r'\n\s*Lighting\s+On', block))
    sepspec = bool(re.search(r'SeparateSpecular\s+On', block))
    colmat = re.search(r'ColorMaterial\s+(\w+)', block)
    colmat = colmat.group(1) if colmat else None
    mat = {}
    mm = re.search(r'Material\s*\{(.*?)\}', block, re.S)
    if mm:
        for k in ("Ambient", "Diffuse", "Specular", "Emission", "Shininess"):
            km = re.search(rf'\b{k}\s+(\[\w+\]|\([^)]*\)|[-\d.]+)', mm.group(1))
            if km: mat[k] = ff_value(km.group(1), props, "float" if k == "Shininess" else "vec")
    cm = re.search(r'\n\s*Color\s+(\[\w+\]|\([^)]*\))', block)
    flat_color = ff_value(cm.group(1), props) if cm else None
    bind_color = bool(re.search(r'Bind\s+"[Cc]olor"', block))
    at = re.search(r'AlphaTest\s+(\w+)\s+(\[\w+\]|[-\d.]+)', block)
    fogm = re.search(r'Fog\s*\{\s*Mode\s+Off', block)
    fogc = re.search(r'Fog\s*\{\s*Color\s+\(([^)]*)\)', block)
    stages = []
    for sm in re.finditer(r'SetTexture\s+\[(\w+)\]\s*\{(.*?)\}', block, re.S):
        body = sm.group(2)
        cc = re.search(r'constantColor\s+(\[\w+\]|\([^)]*\))', body, re.I)
        cb = re.search(r'combine\s+(.*?)\s*$', body.strip(), re.I | re.M)
        stages.append((sm.group(1), ff_value(cc.group(1), props) if cc else None, cb.group(1).strip() if cb else "texture"))
    unis = {}
    def uval(v, name_hint, kind="vec"):
        if v[0] == "prop":
            n = v[1]; u = ("v" if kind == "vec" else "f") + n; unis[u] = (kind, n); return u
        if kind == "vec": return f"vec4({', '.join(str(float(x)) for x in v[1])})"
        return str(float(v[1]))
    L = [f"// GENERATED by _tools/arb2gd.py from Unity shader \"{sname}\" (fixed function), GL state as traced from the original. Do not edit.",
         "shader_type spatial;", f"render_mode {render_mode(st)};", '#include "res://shaders/unity_deferred_common.gdshaderinc"',
         "#include \"res://shaders/unity_ff_common.gdshaderinc\"", "varying vec4 ff_primary;", "varying vec4 ff_secondary;", "varying vec3 u_wpos;"]
    body_v = ["void vertex() {", "\tUNITY_VERTEX_INPUTS"]
    if lighting:
        amb = uval(mat.get("Ambient", ("lit", [0.2, 0.2, 0.2, 1])), "amb")
        dif = uval(mat.get("Diffuse", ("lit", [0.8, 0.8, 0.8, 1])), "dif")
        spe = uval(mat.get("Specular", ("lit", [0, 0, 0, 1])), "spe")
        emi = uval(mat.get("Emission", ("lit", [0, 0, 0, 1])), "emi")
        shi = uval(mat.get("Shininess", ("lit", 0.0)), "shi", "float")
        if colmat and colmat.lower() == "ambientanddiffuse": amb = dif = "u_vcolor"
        elif colmat and colmat.lower() == "emission": emi = "u_vcolor"
        body_v.append("\tvec4 ffp; vec4 ffs;")
        body_v.append(f"\tff_light(u_wpos, normalize((U_O2W * vec4(u_vnormal, 0.0)).xyz), U_CAMPOS.xyz, U_O2W[3].xyz, {amb}, {dif}, {spe}, {emi}, {shi} * 128.0, {'true' if sepspec else 'false'}, ffp, ffs); ff_primary = ffp; ff_secondary = ffs;")
    else:
        if flat_color: body_v.append(f"\tff_primary = {uval(flat_color, 'col')};")
        elif bind_color: body_v.append("\tff_primary = u_vcolor;")
        else: body_v.append("\tff_primary = vec4(1.0);")
        body_v.append("\tff_secondary = vec4(0.0);")
    body_v.append("}")
    body_f = ["void fragment() {", "\tUNITY_FRAGMENT_INPUTS", "\tvec4 primary = ff_primary;", "\tvec4 prev = primary;"]
    for k, (tname, cconst, comb) in enumerate(stages):
        u = f"t{tname}"; unis[u] = ("tex", tname); stv = f"v{tname}_ST"; unis[stv] = ("vec", tname + "_ST")
        unis[f"clamp{tname}"] = ("clamp", tname)
        body_f.append(f"\t{{ vec4 tex{k} = cw_tex2d({u}, uuv(vec2(UV.x, 1.0 - UV.y) * {stv}.xy + {stv}.zw, clamp{tname}));")
        body_f.append(f"\t  vec4 cconst = {uval(cconst, 'cc') if cconst else 'vec4(0.0)'};")
        parts = [x.strip() for x in comb.split(",")]
        rgb = parts[0]; scale = 1.0
        mm2 = re.match(r'^(.*?)\s+(double|quad)$', rgb, re.I)
        if mm2: rgb = mm2.group(1); scale = 2.0 if mm2.group(2).lower() == "double" else 4.0
        e_rgb = ff_expr(rgb, f"tex{k}")
        e_a = ff_expr(parts[1], f"tex{k}") if len(parts) > 1 else e_rgb
        body_f.append(f"\t  prev = clamp(vec4(({e_rgb}).rgb * {scale}, ({e_a}).a), 0.0, 1.0); }}")
    body_f.append("\tvec4 a_out = vec4(clamp(prev.rgb + ff_secondary.rgb, 0.0, 1.0), prev.a);")
    if at:
        ref = uval(ff_value(at.group(2), props, "float"), "cut", "float")
        cmpop = {"greater": ">", "gequal": ">=", "less": "<", "lequal": "<=", "equal": "==", "notequal": "!="}.get(at.group(1).lower(), ">")
        body_f.append(f"\tif (!(a_out.a {cmpop} {ref})) discard;")
    if fogm: body_f.append("\tALBEDO = OUTPUT_IS_SRGB ? a_out.rgb : to_linear(a_out.rgb);")
    elif fogc:
        fc = [float(x) for x in re.findall(r'-?[\d.]+', fogc.group(1))][:3]
        body_f.append(f"\tUNITY_OUTPUT_PASSFOG(a_out, vec3({fc[0]}, {fc[1]}, {fc[2]}))")
    else: body_f.append("\tUNITY_OUTPUT(a_out)")
    if st["blend"]: body_f.append(alpha_stmt(st, "a_out.a"))
    body_f.append("\tCW_SHADOW_SKIP" if st["blend"] else "\tCW_SHADOW_CASTER")
    body_f.append("}")
    for u, (kind, name) in sorted(unis.items()):
        if kind == "tex" and name == "_CameraDepthTexture":
            # Unity's camera depth texture = Godot's depth buffer copy (GL depth in [0,1], same projection)
            L.append(f"uniform sampler2D {u} : hint_depth_texture, filter_nearest, repeat_disable;"); continue
        if kind == "tex" and name in ("_GrabTexture", "_RefractionTex"):
            # GrabPass: Godot's screen texture is the framebuffer as drawn so far for this viewport
            L.append(f"uniform sampler2D {u} : hint_screen_texture, filter_linear, repeat_disable;"); continue
        if kind == "tex":
            d = props.get(name, ("2D", "white"))[1] or "white"
            L.append(f"uniform sampler2D {u} : hint_default_white, filter_linear_mipmap, repeat_enable;")
        elif kind == "clamp": L.append(f"uniform bool {u} = false;")
        elif kind == "float": L.append(f"uniform float {u} = {float(props.get(name, ('Float', 0.0))[1]) if not isinstance(props.get(name, ('', 0))[1], list) else 0.0};")
        else:
            dv = props.get(name); vals = [1, 1, 0, 0] if name.endswith("_ST") else (dv[1] if dv and isinstance(dv[1], list) else [0, 0, 0, 0])
            L.append(f"uniform vec4 {u} = vec4({', '.join(str(float(x)) for x in vals)});")
    src = "\n".join(L + body_v + body_f) + "\n"
    meta = {"shader": sname, "lightmapped": False, "queue": queue_of(text), "uniforms": {u: {"kind": k, "unity": n} for u, (k, n) in unis.items()},
            "props": {k: [v_[0], v_[1]] for k, v_ in props.items()}}
    return src, meta


# ------------------------------------------------------------------------------------------- Graphics.Blit passes (image effects)
# One canvas_item shader per pass. Unity's Blit draws a [0,1] quad (uv 0..1, GL.LoadOrtho); the pass's fixed-function
# Blend is applied explicitly in the shader against the destination's previous contents (u_dst), so every GL blend mode is
# exact (Godot canvas blend modes can't express e.g. OneMinusDstColor/One). ColorMask RGB keeps the destination alpha.
GL_FACTOR = {"one": "vec4(1.0)", "zero": "vec4(0.0)", "srccolor": "src", "oneminussrccolor": "(vec4(1.0) - src)",
             "srcalpha": "src.aaaa", "oneminussrcalpha": "(vec4(1.0) - src.aaaa)", "dstcolor": "dst",
             "oneminusdstcolor": "(vec4(1.0) - dst)", "dstalpha": "dst.aaaa", "oneminusdstalpha": "(vec4(1.0) - dst.aaaa)"}


def pass_blocks(text):
    sub = text[text.find("SubShader"):]
    out = []
    for m in re.finditer(r'\n Pass \{', sub):
        e = sub.find("\n Pass {", m.end())
        out.append(sub[m.start(): e if e > 0 else len(sub)])
    return out


def glsl_program(block):
    """the opengl vp SubProgram when it is "!!GLSL" (vertex + fragment in one text, fp SubProgram empty)"""
    m = re.search(r'Program "vp" \{\s*SubProgram "opengl " \{[^"]*"!!GLSL\n(.*?)"\s*\}', block, re.S)
    return m.group(1) if m else None


def glsl_stage(src, stage):
    m = re.search(r'#ifdef ' + stage + r'\n(.*?)#endif', src, re.S)
    return m.group(1) if m else ""


def gen_blit_glsl(sname, pi, block, text, glsl):
    """Unity's GLSL subprogram (hlsl2glsl output) -> canvas_item, same conventions as the ARB path"""
    props = properties(text)
    unis = {}       # glsl name -> (godot name, kind, unity name)
    varys = {}   # name -> GLSL type (FXAA/DoF34 declare vec2 varyings)
    def body(stage):
        t = glsl_stage(glsl, stage)
        out = []
        for line in t.splitlines():
            ls = line.strip()
            if ls.startswith("#extension"): continue
            um = re.match(r'uniform\s+(\w+)\s+(\w+);', ls)
            if um:
                typ, nm = um.groups()
                kind = {"sampler2D": "tex", "samplerCube": "cube", "float": "float", "vec4": "vec", "mat4": "mat"}.get(typ)
                if not kind: raise SystemExit(f"glsl uniform type {typ}")
                key = {"tex": "t", "cube": "tc", "float": "f", "vec": "v", "mat": "m"}[kind]
                unis[nm] = (f"{key}{nm}", kind, nm); continue
            vm = re.match(r'varying\s+(?:(?:lowp|mediump|highp)\s+)?(\w+)\s+(\w+);', ls)
            if vm: varys[vm.group(2)] = vm.group(1); continue
            out.append(line)
        t = "\n".join(out)
        t = re.sub(r'void main \(\)\s*\{', '{', t, count=1)
        t = t.replace("gl_MultiTexCoord0", "u_vtc0").replace("gl_MultiTexCoord1", "u_vtc1").replace("gl_Vertex", "u_vpos")
        t = re.sub(r'\n\s*gl_Position = [^;]*;', '', t)
        t = re.sub(r'gl_Frag(?:Data\[0\]|Color)', 'a_out', t)
        t = re.sub(r'\}\s*;', '}', t)
        for nm, (gn, kind, _) in unis.items():
            if kind == "tex":
                t = re.sub(r'texture2D(?:Lod)?\s*\(\s*' + nm + r'\s*,\s*([^,()]+(?:\([^()]*\))?[^,()]*)((?:,\s*[^()]+?)?)\)',
                           lambda mm: f"textureLod({gn}, uuv({mm.group(1).strip()}, clamp{nm}), 0.0)", t)
            t = re.sub(r'\b' + nm + r'\b', gn, t)
        if "texture2D" in t: raise SystemExit("unconverted texture2D call")
        return t
    vs = body("VERTEX"); fs = body("FRAGMENT")
    L = [f"// GENERATED by _tools/arb2gd.py: Unity shader \"{sname}\" pass {pi} for Graphics.Blit, compiled GLSL subprogram 1:1. Do not edit.",
         "shader_type canvas_item;", "render_mode blend_disabled;", '#include "res://shaders/unity_blit_common.gdshaderinc"']
    meta_unis = {}
    for nm, (gn, kind, un) in sorted(unis.items()):
        if kind == "tex":
            L.append(f"uniform sampler2D {gn} : hint_default_white, filter_linear, repeat_disable;")
            L.append(f"uniform bool clamp{nm} = false;")
            meta_unis[f"clamp{nm}"] = {"kind": "clamp", "unity": un}
        elif kind == "vec":
            dv = props.get(un); vals = dv[1] if dv and isinstance(dv[1], list) else [0, 0, 0, 0]
            L.append(f"uniform vec4 {gn} = vec4({', '.join(str(float(x)) for x in vals)});")
        elif kind == "float": L.append(f"uniform float {gn} = {float(props.get(un, ('Float', 0.0))[1])};")
        elif kind == "mat": L.append(f"uniform mat4 {gn};")
        else: L.append(f"uniform samplerCube {gn};")
        meta_unis[gn] = {"kind": kind, "unity": un}
    for vv in sorted(varys): L.append(f"varying {varys[vv]} {vv};")
    L += ["void vertex() {", "\tUNITY_BLIT_VERTEX_INPUTS", vs, "}", "void fragment() {", "\tUNITY_BLIT_FRAGMENT_INPUTS", "\tvec4 a_out = vec4(0.0);", fs]
    L += blit_tail(block)
    return "\n".join(L) + "\n", {"uniforms": meta_unis, "props": {k: [v_[0], v_[1]] for k, v_ in props.items()}}


def blit_tail(block):
    bm = re.search(r'\n\s*Blend\s+(\w+)\s+(\w+)', block)
    cmask = re.search(r'ColorMask\s+(\w+)', block)
    L = ["\tvec4 src = clamp(a_out, 0.0, 1.0);", "\tvec4 dst = texture(u_dst, vec2(UV.x, UV.y));"]
    if bm:
        sf, df = GL_FACTOR[bm.group(1).lower()], GL_FACTOR[bm.group(2).lower()]
        L.append(f"\tvec4 res = clamp({sf} * src + {df} * dst, 0.0, 1.0);")
    else:
        L.append("\tvec4 res = src;")
    if cmask and cmask.group(1).upper() == "RGB": L.append("\tres.a = dst.a;")
    L += ["\tCOLOR = res;", "}"]
    return L


def gen_blit(sname, text):
    res = []
    for pi, block in enumerate(pass_blocks(text)):
        ctx = Ctx()
        vh, v = pick(block, "vp", set()); fh, f = pick(block, "fp", set())
        if not (v and f):
            g = glsl_program(block)
            res.append(gen_blit_glsl(sname, pi, block, text, g) if g else None); continue
        P = {"v": Prog(v, vh, "vp", "a_", ctx), "f": Prog(f, fh, "fp", "a_", ctx)}
        props = properties(text)
        bm = re.search(r'\n\s*Blend\s+(\w+)\s+(\w+)', block)
        cmask = re.search(r'ColorMask\s+(\w+)', block)
        L = [f"// GENERATED by _tools/arb2gd.py: Unity shader \"{sname}\" pass {pi} for Graphics.Blit, compiled ARB programs 1:1. Do not edit.",
             "shader_type canvas_item;", "render_mode blend_disabled;", '#include "res://shaders/unity_blit_common.gdshaderinc"']
        # _CameraDepthTexture in a blit = the global cw_camera_depth that DepthBridge renders (cw_depth_fetch in the include)
        L += [x.replace("repeat_enable", "repeat_disable").replace("filter_linear_mipmap", "filter_linear") for x in uniform_decls(ctx, props)
              if "t_CameraDepthTexture" not in x]
        for vv in sorted(ctx.varys): L.append(f"varying vec4 {vv};")
        L.append("void vertex() {"); L.append("\tUNITY_BLIT_VERTEX_INPUTS")
        p = P["v"]
        # varyings are written through locals and copied once: Godot rejects a per-component write to a varying whose
        # value calls a builtin (a_tc0.y = (vec4(dot(..))).y -> "'a_tc0' cannot be used within the 'vertex' processor
        # function"; Hidden/Desaturate Effect etc.), while a whole-vector write compiles
        vl = sorted(ctx.varys); vre = re.compile(r'\b(' + '|'.join(map(re.escape, vl)) + r')\b') if vl else None
        L.append("\t{ vec4 a_pos; vec4 a_fog; " + " ".join(f"vec4 a_{t} = vec4(0.0);" for t in sorted(p.temps))
                 + "".join(f" vec4 l_{vv[2:]} = vec4(0.0);" for vv in vl))
        for x in p.stmts: L.append("\t\t" + (vre.sub(lambda m: "l_" + m.group(1)[2:], x) if vre else x))
        for vv in vl: L.append(f"\t\t{vv} = l_{vv[2:]};")
        L.append("\t}"); L.append("}")
        L.append("void fragment() {"); L.append("\tUNITY_BLIT_FRAGMENT_INPUTS")
        p = P["f"]
        L.append("\tvec4 a_out = vec4(0.0); " + " ".join(f"vec4 a_{t} = vec4(0.0);" for t in sorted(p.temps)))
        for x in p.stmts: L.append("\t" + x.replace("texture(t_CameraDepthTexture, ", "cw_depth_fetch("))
        L.append("\tvec4 src = clamp(a_out, 0.0, 1.0);")
        L.append("\tvec4 dst = texture(u_dst, vec2(UV.x, UV.y));")
        if bm:
            sf, df = GL_FACTOR[bm.group(1).lower()], GL_FACTOR[bm.group(2).lower()]
            L.append(f"\tvec4 res = clamp({sf} * src + {df} * dst, 0.0, 1.0);")
        else:
            L.append("\tvec4 res = src;")
        if cmask and cmask.group(1).upper() == "RGB": L.append("\tres.a = dst.a;")
        L.append("\tCOLOR = res;")
        L.append("}")
        meta = {"uniforms": {u: {"kind": k, "unity": n} for u, (k, n) in ctx.unis.items()}, "props": {k: [v_[0], v_[1]] for k, v_ in props.items()}}
        res.append(("\n".join(L) + "\n", meta))
    return res


def safe(name):
    return re.sub(r'[^A-Za-z0-9]+', '_', name).strip('_')


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    if sys.argv[1:2] == ["--source"]:
        # one shader from a ShaderLab text extracted by hand (e.g. from a CDN bundle) when the Unity export is not
        # at hand: regenerates that shader only and merges it into the existing index (blit shaders untouched)
        f = Path(sys.argv[2]); text = f.read_text(errors="ignore")
        n = re.search(r'^\s*Shader\s+"([^"]+)"', text, re.M).group(1)
        srcs = {n: (f, text)}; names = [n]
        index = json.loads((OUT / "index.json").read_text())
        index.pop(n, None)
        return generate(srcs, names, index, blits=False)
    srcs = shader_sources()
    names = sys.argv[1:] or sorted(srcs)
    return generate(srcs, names, {}, blits=True)


def generate(srcs, names, index, blits):
    ok = fail = 0
    for n in names:
        if n not in srcs: continue
        f, text = srcs[n]
        lod = lod_of(text)
        if '"WATER_REFLECTIVE"' in text and '"WATER_SIMPLE"' in text:
            ws = gen_water(n, text)
            if ws:
                for key, wsrc, wmeta in ws:
                    fn = f"{safe(n)}_{key}"
                    (OUT / f"{fn}.gdshader").write_text(notan(wsrc))
                    index.setdefault(n, {})[key] = {**wmeta, "gdshader": f"res://shaders/gen/{fn}.gdshader"}
                    ok += 1
                continue
        # A shader with ForwardBase but no PrePassBase is a forward shader even in deferred rendering (Unity uses the
        # forward passes for transparent objects; e.g. Global Fog/Transparent Diffuse has PrePassFinal only as a fallback).
        if ('"PrePassFinal"' not in text or '"PrePassBase"' not in text) and '"ForwardBase"' in text:
            for lm in (False, True):
                try:
                    r = gen_forward(n, text, lm)
                except SystemExit as e:
                    print(f"FAIL {n} fwd lm={lm}: {e}"); fail += 1; continue
                if not r: continue
                src, meta = r; fn = f"{safe(n)}_fwd{'_lm' if lm else ''}"
                (OUT / f"{fn}.gdshader").write_text(notan(src))
                index.setdefault(n, {})["lm" if lm else "nolm"] = {**meta, "lod": lod, "gdshader": f"res://shaders/gen/{fn}.gdshader"}; ok += 1
            continue
        if '"PrePassFinal"' not in text and '"ForwardBase"' not in text and ('"LIGHTMODE"="Vertex"' in text or 'Program "' not in text.split("Fallback")[0]):
            try:
                r = gen_ff(n, text)
            except SystemExit as e:
                print(f"FAIL {n} (ff): {e}"); fail += 1; continue
            if r:
                src, meta = r; fn = f"{safe(n)}_ff"
                (OUT / f"{fn}.gdshader").write_text(notan(src))
                index.setdefault(n, {})["nolm"] = {**meta, "lod": lod, "gdshader": f"res://shaders/gen/{fn}.gdshader"}; ok += 1
                continue
            # a Vertex pass with its own programs is not fixed function: the program generators below take it
        if '"PrePassFinal"' not in text and "GrabPass" in text:
            try:
                chain = gen_alpha_mask_chain(n, text)
            except SystemExit as e:
                print(f"FAIL {n} (alpha mask): {e}"); fail += 1; chain = None
            if chain:
                fn = safe(n); paths = []
                for pi, (src, _) in enumerate(chain):
                    pf = fn if pi == 0 else f"{fn}_pass{pi + 1}"
                    (OUT / f"{pf}.gdshader").write_text(notan(src)); paths.append(f"res://shaders/gen/{pf}.gdshader")
                meta = chain[0][1]
                for _, m2 in chain[1:]: meta["uniforms"].update(m2["uniforms"]); meta["props"].update(m2["props"])
                index.setdefault(n, {})["nolm"] = {**meta, "lod": lod, "queue": queue_of(text), "gdshader": paths[0], "next_passes": paths[1:]}
                ok += len(chain)
                continue
        if '"PrePassFinal"' not in text and "SOFTPARTICLES_ON" in text:
            try:
                r = gen_always(n, text, soft=True)
            except SystemExit as e:
                print(f"FAIL {n} (always soft): {e}"); fail += 1; r = None
            if r:
                src, meta = r; fn = safe(n) + "_soft"
                (OUT / f"{fn}.gdshader").write_text(notan(src))
                if "next_pass_src" in meta:
                    (OUT / f"{fn}_pass2.gdshader").write_text(notan(meta.pop("next_pass_src"))); meta["next_pass"] = f"res://shaders/gen/{fn}_pass2.gdshader"
                index.setdefault(n, {})["soft"] = {**meta, "lod": lod, "gdshader": f"res://shaders/gen/{fn}.gdshader"}; ok += 1
        if '"PrePassFinal"' not in text:
            try:
                r = gen_always(n, text)
            except SystemExit as e:
                print(f"FAIL {n} (always): {e}"); fail += 1; continue
            if r:
                src, meta = r; fn = safe(n)
                (OUT / f"{fn}.gdshader").write_text(notan(src))
                if "next_pass_src" in meta:
                    (OUT / f"{fn}_pass2.gdshader").write_text(notan(meta.pop("next_pass_src"))); meta["next_pass"] = f"res://shaders/gen/{fn}_pass2.gdshader"
                index.setdefault(n, {})["nolm"] = {**meta, "lod": lod, "gdshader": f"res://shaders/gen/{fn}.gdshader"}; ok += 1
            continue
        for lm in (False, True):
            try:
                r = gen_deferred(n, text, lm)
            except SystemExit as e:
                print(f"FAIL {n} lm={lm}: {e}"); fail += 1; continue
            if not r: continue
            src, meta = r
            fn = f"{safe(n)}{'_lm' if lm else ''}"
            (OUT / f"{fn}.gdshader").write_text(notan(src))
            index.setdefault(n, {})["lm" if lm else "nolm"] = {**meta, "lod": lod, "gdshader": f"res://shaders/gen/{fn}.gdshader"}
            ok += 1
    if not blits:
        (OUT / "index.json").write_text(json.dumps(index, indent=1))
        print(f"generated {ok} shaders, {fail} failures")
        return
    # image-effect shaders (Hidden/*, Graphics.Blit): every pass
    blit_index = {}
    (OUT / "blit").mkdir(exist_ok=True)
    for n, (f, text) in sorted(srcs.items()):
        if not n.startswith("Hidden/") or '"LIGHTMODE"' in text: continue
        try:
            passes = gen_blit(n, text)
        except SystemExit as e:
            print(f"FAIL {n} (blit): {e}"); fail += 1; continue
        entry = []
        for pi, r in enumerate(passes):
            if not r: entry.append(None); continue
            src_, meta = r; fn = f"{safe(n)}_p{pi}"
            (OUT / "blit" / f"{fn}.gdshader").write_text(notan(src_))
            entry.append({**meta, "lod": lod, "gdshader": f"res://shaders/gen/blit/{fn}.gdshader"}); ok += 1
        if any(entry): blit_index[n] = entry
    (OUT / "blit_index.json").write_text(json.dumps(blit_index, indent=1))
    (OUT / "index.json").write_text(json.dumps(index, indent=1))
    print(f"generated {ok} shaders, {fail} failures, {len(index)} Unity shaders")


if __name__ == "__main__":
    main()
