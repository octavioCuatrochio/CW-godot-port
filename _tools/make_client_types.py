#!/usr/bin/env python3
"""Type trees for the original client's own data files -> CW_Godot/launcherAssets/client_types.json.

The client's player files (CWClient_Data/mainData, sharedassets0.assets, Resources/unity default resources, taken from
the installer by the launcher) are stripped: unlike the CDN bundles they carry no type trees, so the launcher's
converter (SerializedFile / TypeTreeReader) cannot read them by themselves. This script takes the release type trees
Unity 4.1 used for the classes in those files from AssetRipper's TypeTreeDumps (InfoJson/<version>.json,
https://github.com/AssetRipper/TypeTreeDumps), plus the layouts of the game scripts whose MonoBehaviours are stored in
mainData (splash scene). Managed layouts are not in the dumps: they follow Unity's serialization of the fields of the
original classes (src/Game/Assembly-CSharp), checked byte for byte against mainData.

    python3 _tools/make_client_types.py <TypeTreeDumps checkout>

Output: {"versions": {"4.1.5": {"<classID>": node}, ...}, "scripts": {"<class>": [field node, ...]}}
node = [type, name, byteSize, index, isArray, version, metaFlag, [children]]
"""
import json, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUT = HERE.parent / "CW_Godot/launcherAssets/client_types.json"
# mainData: 4.1.5f1, sharedassets0.assets: 4.1.5f1, unity default resources: 4.1.0b3 (closest dump: 4.1.0)
VERSIONS = ["4.1.5", "4.1.0"]
# every class in those three files
CLASSES = [1, 4, 5, 11, 13, 20, 21, 28, 29, 30, 43, 47, 48, 55, 71, 78, 81, 92, 94, 98, 104, 114, 115, 116, 124, 126,
           127, 128, 129, 134, 141, 147, 149, 150, 155, 157, 196]
ALIGN = 0x4000


def conv(n):
    return [n["TypeName"], n["Name"], n["ByteSize"], n["Index"], 1 if n["TypeFlags"] & 1 else 0, n["Version"], n["MetaFlag"],
            [conv(c) for c in n["SubNodes"]]]


# --- managed field layouts (Unity 4 serialization) ---
def leaf(t, name, size, align=False): return [t, name, size, 0, 0, 1, ALIGN if align else 0, []]
def struct(t, name, kids, align=False): return [t, name, -1, 0, 0, 1, ALIGN if align else 0, kids]
def string(name): return struct("string", name, [["Array", "Array", -1, 0, 1, 1, ALIGN, [leaf("SInt32", "size", 4), leaf("char", "data", 1)]]])
def pptr(t, name): return struct(f"PPtr<{t}>", name, [leaf("int", "m_FileID", 4), leaf("int", "m_PathID", 4)])
def f32(name): return leaf("float", name, 4)
def i32(name): return leaf("int", name, 4)
def boolean(name, align=False): return leaf("bool", name, 1, align)
def color(name): return struct("ColorRGBA", name, [f32("r"), f32("g"), f32("b"), f32("a")])
def rect_offset(name): return struct("RectOffset", name, [i32("m_Left"), i32("m_Right"), i32("m_Top"), i32("m_Bottom")])
def style_state(name): return struct("GUIStyleState", name, [pptr("Texture2D", "m_Background"), color("m_TextColor")])


def gui_style(name):
    return struct("GUIStyle", name, [string("m_Name")]
                  + [style_state(k) for k in ("m_Normal", "m_Hover", "m_Active", "m_Focused", "m_OnNormal", "m_OnHover", "m_OnActive", "m_OnFocused")]
                  + [rect_offset(k) for k in ("m_Border", "m_Margin", "m_Padding", "m_Overflow")]
                  + [pptr("Font", "m_Font"), i32("m_FontSize"), i32("m_FontStyle"), i32("m_Alignment"), boolean("m_WordWrap"), boolean("m_RichText", True),
                     i32("m_TextClipping"), i32("m_ImagePosition"), struct("Vector2f", "m_ContentOffset", [f32("x"), f32("y")]), f32("m_FixedWidth"),
                     f32("m_FixedHeight"), boolean("m_StretchWidth"), boolean("m_StretchHeight", True)])


def vector(name, elem): return struct("vector", name, [["Array", "Array", -1, 0, 1, 1, ALIGN, [leaf("SInt32", "size", 4), elem]]])


SKIN_STYLES = ["m_box", "m_button", "m_toggle", "m_label", "m_textField", "m_textArea", "m_window", "m_horizontalSlider",
               "m_horizontalSliderThumb", "m_verticalSlider", "m_verticalSliderThumb", "m_horizontalScrollbar",
               "m_horizontalScrollbarThumb", "m_horizontalScrollbarLeftButton", "m_horizontalScrollbarRightButton",
               "m_verticalScrollbar", "m_verticalScrollbarThumb", "m_verticalScrollbarUpButton", "m_verticalScrollbarDownButton",
               "m_ScrollView"]

# serialized fields after the MonoBehaviour base, in declaration order (base classes first)
SCRIPTS = {
    # Unity's built-in GUISkin ("GameSkin" in unity default resources: GUI.skin while the game sets none)
    "GUISkin": [pptr("Font", "m_Font")] + [gui_style(n) for n in SKIN_STYLES] + [vector("m_CustomStyles", gui_style("data")),
                struct("GUISettings", "m_Settings", [boolean("m_DoubleClickSelectsWord", True), boolean("m_TripleClickSelectsLine", True),
                                                     color("m_CursorColor"), f32("m_CursorFlashSpeed"), color("m_SelectionColor")])],
    "JitFix": [],
    "DelayDestroy": [f32("Time")],
    "SplashController": [string("commandLine"), pptr("Texture2D", "KrutilkaSmall"), gui_style("PercentStyle"), gui_style("LoadingBuildStyle"),
                         gui_style("BytesStyle"), string("BuildVersion"), boolean("buildLoaded", True)],
}


def main():
    src = Path(sys.argv[1] if len(sys.argv) > 1 else HERE / "TypeTreeDumps")
    out = {"versions": {}, "scripts": SCRIPTS}
    for v in VERSIONS:
        d = json.loads((src / "InfoJson" / f"{v}.json").read_text())
        by_id = {c["TypeID"]: c for c in d["Classes"]}
        out["versions"][v] = {str(cid): conv(by_id[cid]["ReleaseRootNode"]) for cid in CLASSES if by_id.get(cid, {}).get("ReleaseRootNode")}
        missing = [cid for cid in CLASSES if str(cid) not in out["versions"][v]]
        if missing: print(f"{v}: no release tree for classes {missing}")
    OUT.write_text(json.dumps(out, separators=(",", ":")) + "\n")
    print(f"{OUT}: {OUT.stat().st_size // 1024} KB, versions {VERSIONS}, scripts {list(SCRIPTS)}")


if __name__ == "__main__":
    main()
