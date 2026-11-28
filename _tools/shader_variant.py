#!/usr/bin/env python3
"""Print the compiled OpenGL (ARB) vertex + fragment program of one keyword variant of a Unity 3.x/4.x shader script.

  python3 -I _tools/shader_variant.py <file.shader> [KEYWORD ...]     (default: SHADOWS_OFF LIGHTMAP_ON DIRLIGHTMAP_OFF)

Sources: AssetRipper_Export/OriginalShaders (CW's own shaders), AssetRipper_Export/BuiltinShaders (Unity built-ins,
extracted from CWClient_Data/Resources/unity default resources). Only the first Pass of the first SubShader whose
LightMode is ForwardBase (or the first pass if none) is searched.
"""
import re, sys
from pathlib import Path


def programs(text):
    """yield (kind 'vp'/'fp', keywords set, program text) for 'opengl' subprograms, in file order"""
    for pm in re.finditer(r'Program "(vp|fp)" \{', text):
        kind = pm.group(1)
        # program block ends at the next 'Program "' or end of pass; subprograms inside
        end = text.find('\nProgram "', pm.end())
        block = text[pm.end(): end if end > 0 else len(text)]
        for sm in re.finditer(r'SubProgram "opengl " \{\s*Keywords \{([^}]*)\}(.*?)"(?:[0-9.]+-)?(!!ARB(?:vp|fp)1\.0.*?)"\s*\}', block, re.S):
            kws = set(re.findall(r'"([^"]+)"', sm.group(1)))
            yield kind, kws, sm.group(2).strip() + "\n" + sm.group(3)


def main():
    path = Path(sys.argv[1]); want = set(sys.argv[2:] or ["SHADOWS_OFF", "LIGHTMAP_ON", "DIRLIGHTMAP_OFF"])
    text = path.read_text(errors="ignore")
    print(text[:text.find("SubShader")].strip()[:1500])
    # restrict to the ForwardBase pass of the first SubShader
    m = re.search(r'Tags \{ "LIGHTMODE"="ForwardBase"', text)
    if m:
        text = text[m.start():]
        nxt = re.search(r'\n Pass \{', text[10:])
        if nxt: text = text[:nxt.start() + 10]
    shown = set()
    for kind, kws, prog in programs(text):
        if want <= kws and kind not in shown:
            shown.add(kind)
            print(f"\n==== {kind} {sorted(kws)}\n{prog}")
    if not shown:
        print("no matching variant; available:", sorted({tuple(sorted(k)) for _, k, _ in programs(text)}))


if __name__ == "__main__":
    main()
