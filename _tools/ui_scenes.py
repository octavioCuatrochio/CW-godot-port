#!/usr/bin/env python3
"""Writes the native UI scenes CW_Godot/ui/<Form>.tscn (NATIVE_PLAN 3.7, HISTORY.md (REWRITE)).
Art = the form's serialized fields (ui_refs.py), node rects = the numbers in the form's former OnGUI code (cited per
form below), texture sizes = the PNGs. Nothing hand-placed.
  _tools/venv/bin/python -I _tools/ui_scenes.py [Form ...]     (default: all)
"""
import os, struct, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ui_refs

PROJ = os.path.expanduser("~/Desktop/CW/CW_Godot/")          # assets (gitignored, shared)
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "CW_Godot", "ui")


def png_size(res):
    with open(PROJ + res[len("res://"):], "rb") as f:
        h = f.read(24)
    assert h[:8] == b"\x89PNG\r\n\x1a\n", res
    return struct.unpack(">II", h[16:24])


class Scene:
    def __init__(self, script):
        self.ext, self.sub, self.ids, self.nodes = [], [], {}, []
        self.script = self.res("Script", script)
        self.theme = self.res("Theme", "res://ui/cw_theme.tres")

    def res(self, typ, path):
        if path is None:
            return "null"
        if path not in self.ids:
            self.ids[path] = f"{len(self.ids) + 1}"
            self.ext.append(f'[ext_resource type="{typ}" path="{path}" id="{self.ids[path]}"]')
        return f'ExtResource("{self.ids[path]}")'

    def tex(self, path):
        return self.res("Texture2D", path)

    def node(self, name, typ, parent, **props):
        head = f'[node name="{name}" type="{typ}"' + (f' parent="{parent}"' if parent is not None else "") + "]"
        self.nodes.append(head + "".join(f"\n{k.replace('__', '/')} = {v}" for k, v in props.items()))

    def write(self, name):
        os.makedirs(OUT, exist_ok=True)
        body = (f"[gd_scene load_steps={len(self.ext) + len(self.sub) + 1} format=3]\n\n" + "\n".join(self.ext) + "\n\n"
                + "".join(x + "\n\n" for x in self.sub) + "\n\n".join(self.nodes) + "\n")
        with open(os.path.join(OUT, name + ".tscn"), "w") as f:
            f.write(body)
        print(f"ui/{name}.tscn: {len(self.ext)} resources, {len(self.nodes)} nodes")


def rect(x, y, w, h):
    return dict(layout_mode="0", offset_left=f"{x:g}", offset_top=f"{y:g}", offset_right=f"{x + w:g}", offset_bottom=f"{y + h:g}")


FULL = dict(layout_mode="3", anchors_preset="15", anchor_right="1.0", anchor_bottom="1.0", grow_horizontal="2", grow_vertical="2", mouse_filter="2")
# Godot enums used below
ALIGN_RIGHT, AUTOWRAP_WORD, EXPAND_IGNORE, KEEP_ASPECT_CENTERED = "2", "2", "1", "5"


def style_label(s, name, parent, st, **extra):
    """a Label for GUI.Label(rect, text, <GUIStyle>): font/size/normal text colour as theme overrides; padding, alignment
    and wordWrap as metadata for UiText.PlaceStyled (the view sets the rect)"""
    c = st["m_Normal"]["m_TextColor"]
    pad = st["m_Padding"]
    props = dict(layout_mode="0", mouse_filter="2",
                 theme_override_colors__font_color=f"Color({c['r']}, {c['g']}, {c['b']}, {c['a']})",
                 theme_override_font_sizes__font_size=str(st["m_FontSize"] or 14),
                 metadata__pad=f"Vector4({pad['m_Left']}, {pad['m_Right']}, {pad['m_Top']}, {pad['m_Bottom']})",
                 metadata__anchor=str(st["m_Alignment"]), metadata__wrap="true" if st["m_WordWrap"] else "false", **extra)
    if st.get("m_Font"):
        props["theme_override_fonts__font"] = s.res("FontFile", st["m_Font"])
    s.node(name, "Label", parent, **props)


def fields(cls):
    found = list(ui_refs.find(cls))
    assert len(found) == 1, (cls, [f for f, _, _ in found])
    return {k: ui_refs.res(v) for k, v in found[0][2].items()}


def label(s, name, parent, x, y, w, h, align=None):
    p = rect(x, y, w, h)
    p.update(mouse_filter="2", autowrap_mode=AUTOWRAP_WORD)   # TextLabel default wordWrap = true
    if align:
        p["horizontal_alignment"] = align
    s.node(name, "Label", parent, **p)


def kills():
    """KillsGUI.GameGUI (shim-checkpoint): per kill a group (Screen.width - bw*2 - 2, 5 + row*(bh+2) - bh, bw*2, bh*2);
    background at (bw, bh); headshot killMethods[125] at (355,14); weapon killMethods[method] at (369,14), self
    killMethods[123] at (400,14); killer TextLabel (155,13,200,25) size 14 UpperRight; victim (418,13,200,25) size 14."""
    f = fields("KillsGUI")
    s = Scene("res://src/Port/UI/KillsView.cs")
    bg = f["background"]
    bw, bh = png_size(bg)
    methods = "Array[Texture2D]([" + ", ".join(s.tex(t) for t in f["killMethods"]) + "])"
    s.node("KillsGUI", "Control", None, **FULL, theme=s.theme, script=s.script, Background=s.tex(bg), KillMethods=methods)
    s.node("Row", "Control", ".", **rect(0, 0, bw * 2, bh * 2), clip_contents="true", mouse_filter="2", visible="false")
    s.node("Background", "TextureRect", "Row", **rect(bw, bh, bw, bh), texture=s.tex(bg), expand_mode=EXPAND_IGNORE, mouse_filter="2")
    hs = f["killMethods"][125]
    s.node("Headshot", "TextureRect", "Row", **rect(355, 14, *png_size(hs)), texture=s.tex(hs), expand_mode=EXPAND_IGNORE, mouse_filter="2")
    s.node("Weapon", "TextureRect", "Row", **rect(369, 14, 0, 0), expand_mode=EXPAND_IGNORE, mouse_filter="2")
    label(s, "Killer", "Row", 155, 13, 200, 25, ALIGN_RIGHT)
    label(s, "Victim", "Row", 418, 13, 200, 25)
    s.write("KillsGUI")


def match():
    """MatchGUI.GameGUI (shim-checkpoint): blink = PictureCentered(WorldToScreenPoint, blink, scale) ScaleToFit;
    crashedWindow DrawTexture (0,0,Screen.width,Screen.height); victory group (Screen/2 - Width/2, Screen/2 - Height/2,
    Width=800, Height=600): bearSelected at (296,74), usecSelected at (278,117), TextMatchResult labels (script-placed)."""
    f = fields("MatchGUI")
    s = Scene("res://src/Port/UI/MatchView.cs")
    s.node("MatchGUI", "Control", None, **FULL, theme=s.theme, script=s.script)
    s.node("Blink", "TextureRect", ".", **rect(0, 0, 0, 0), texture=s.tex(f["blink"]), expand_mode=EXPAND_IGNORE, stretch_mode=KEEP_ASPECT_CENTERED, mouse_filter="2", visible="false")
    s.node("Crashed", "TextureRect", ".", **FULL, texture=s.tex(f["crashedWindow"]), expand_mode=EXPAND_IGNORE, visible="false")
    s.node("Victory", "Control", ".", **rect(0, 0, 800, 600), clip_contents="true", mouse_filter="2", visible="false")
    for name, key, x, y in (("Bear", "bearSelected", 296, 74), ("Usec", "usecSelected", 278, 117)):
        s.node(name, "TextureRect", "Victory", **rect(x, y, *png_size(f[key])), texture=s.tex(f[key]), expand_mode=EXPAND_IGNORE, mouse_filter="2")
    label(s, "Team", "Victory", 0, 0, 0, 50)
    label(s, "Result", "Victory", 0, 0, 0, 50)
    s.write("MatchGUI")


def battle_screen():
    """BattleScreenGUI.GameGUI (shim-checkpoint). Rects that depend on Screen size are set by the view; fixed ones here:
    killstreak back DrawTexture(gui.black, (13,240,190,20)), labels (15,240,190,20) MiddleLeft 16 and (13,240,185,22)
    MiddleRight 18. Health/armor labels use CWGUI.healthStyle (Micra 30, no padding, no wrap, white)."""
    f = fields("BattleScreenGUI")
    m = fields("MainGUI")
    hs = fields("CWGUI")["healthStyle"]
    s = Scene("res://src/Port/UI/BattleScreenView.cs")
    s.sub.append('[sub_resource type="CanvasItemMaterial" id="additive"]\nblend_mode = 1')   # Additive-GUITexture: Blend SrcAlpha One
    s.sub.append('[sub_resource type="StyleBoxEmpty" id="nopad"]')
    modes = {k: s.tex(f[k]) for k in ("DAMAGED", "NO_AMMO", "DOUBLE", "BURST", "SINGLE", "SINGLE_SHOTGUN", "AUTO")}
    s.node("BattleScreenGUI", "Control", None, **FULL, theme=s.theme, script=s.script,
           **{"Mode" + k.title().replace("_", ""): v for k, v in modes.items()})
    tr = dict(expand_mode=EXPAND_IGNORE, mouse_filter="2", visible="false")
    for i in range(10):   # MainInitialize: 10 blood shards
        s.node(f"Blood{i}", "TextureRect", ".", **rect(0, 0, 0, 0), texture=s.tex(f["Blood"]), **tr)
    for i in range(5):    # AddDirtToFace: at most 5
        s.node(f"Dirt{i}", "TextureRect", ".", **rect(0, 0, 0, 0), texture=s.tex(f["screenDust"]), **tr)
    s.node("Mark", "TextureRect", ".", **rect(0, 0, 0, 0), **tr)
    s.node("MarkAdditive", "TextureRect", ".", **rect(0, 0, 0, 0), material='SubResource("additive")', **tr)
    hfont = s.res("FontFile", hs["m_Font"])
    hl = dict(mouse_filter="2", visible="false", theme_override_fonts__font=hfont, theme_override_font_sizes__font_size=str(hs["m_FontSize"]),
              theme_override_styles__normal='SubResource("nopad")')
    for name, key in (("Hp", "hp"), ("Armor", "armor_icon")):
        s.node(name, "TextureRect", ".", **rect(0, 0, *png_size(f[key])), texture=s.tex(f[key]), **tr)
        s.node(name + "Label", "Label", ".", **rect(0, 0, 150, 300), **hl)
    s.node("KsBack", "TextureRect", ".", **rect(13, 240, 190, 20), texture=s.tex(m["black"]), **tr)
    for name, r in (("KsLabel", (15, 240, 190, 20)), ("KsCount", (13, 240, 185, 22)), ("Support", (0, 0, 200, 30)), ("Clips", (0, 0, 110, 100)),
                    ("Slash", (0, 0, 110, 100)), ("Bag", (0, 0, 100, 100)), ("WeaponName", (0, 0, 350, 100)), ("GrenadeCount", (0, 0, 300, 100))):
        label(s, name, ".", *r)
    s.node("FireMode", "TextureRect", ".", **rect(0, 0, 0, 0), **tr)
    s.node("Grenade", "TextureRect", ".", **rect(0, 0, *png_size(f["GRENADE"])), texture=s.tex(f["GRENADE"]), **tr)
    s.node("HardcoreNoAmmo", "TextureRect", ".", **rect(0, 0, *png_size(f["NO_AMMO"])), texture=s.tex(f["NO_AMMO"]), **tr)
    s.node("Stab", "Control", ".", **FULL, visible="false", rotation="0.785398")   # RotateGUI(45, screen centre)
    for parent in ("Stab", "."):
        for side, key in (("Left", "crossLeft"), ("Right", "crossRight"), ("Up", "crossUp"), ("Down", "crossDown")):
            s.node(("Stab" if parent == "Stab" else "Cross") + side, "TextureRect", parent, **rect(0, 0, *png_size(f[key])), texture=s.tex(f[key]), **tr)
    s.write("BattleScreenGUI")


def chat():
    """ChatGUI.GameGUI/DrawMsg (shim-checkpoint): group ChatGUI.Rect (13,265,1024,1024); rows built by the view.
    Edit box = GUI.TextArea in skin.label: no background, cursor/selection colours from GUIskin m_Settings."""
    f = fields("ChatGUI")
    s = Scene("res://src/Port/UI/ChatView.cs")
    s.sub.append('[sub_resource type="StyleBoxEmpty" id="nopad"]')
    s.node("ChatGUI", "Control", None, **FULL, theme=s.theme, script=s.script,
           Background=s.tex(f["background"]), Background75=s.tex(f["background75"]), BackgroundRadio=s.tex(f["backgroundRadio"]))
    s.node("Group", "Control", ".", **rect(13, 265, 1024, 1024), clip_contents="true", mouse_filter="2")
    s.node("InputBg", "TextureRect", "Group", **rect(0, 0, 0, 0), texture=s.tex(f["background"]), expand_mode=EXPAND_IGNORE, mouse_filter="2", visible="false")
    label(s, "Prefix", "Group", 2, -1, 155, 30)
    # GUIskin m_Settings: m_CursorColor (1,1,1,1), m_SelectionColor (0, 0.3914231, 0.5671642, 1)
    s.node("Edit", "TextEdit", "Group", **rect(0, 0, 0, 0), visible="false", wrap_mode="1", scroll_fit_content_height="false",
           theme_override_styles__normal='SubResource("nopad")', theme_override_styles__focus='SubResource("nopad")',
           theme_override_colors__font_color="Color(1, 1, 1, 1)", theme_override_colors__caret_color="Color(1, 1, 1, 1)",
           theme_override_colors__selection_color="Color(0, 0.3914231, 0.5671642, 1)", theme_override_constants__line_spacing="0")
    s.write("ChatGUI")


def loading():
    """LoadingGUI.GameGUI (shim-checkpoint): black DrawTexture(-10,-10,W+20,H+20) at backgroundAlpha; loadedBG (WWW
    texture) centred; group 800x600 centred: connected -> mouseIcon at (649,506) + GUI.Label readyStyleBg (649,507) /
    readyStyle (649,506); else spinner settings_window[9] at (670,505) rotating about its centre, percent (562,522,100,50),
    KB (562,520,100,50), cancel gui.Button(692,23, server_window[3], [4]); hint TextField (43,506,540,49) 18."""
    f = fields("LoadingGUI")
    m = fields("MainGUI")
    s = Scene("res://src/Port/UI/LoadingView.cs")
    s.node("LoadingGUI", "Control", None, **FULL, theme=s.theme, script=s.script,
           CancelIdle=s.tex(m["server_window"][3]), CancelOver=s.tex(m["server_window"][4]))
    s.node("Black", "TextureRect", ".", **rect(0, 0, 0, 0), texture=s.tex(m["black"]), expand_mode=EXPAND_IGNORE, mouse_filter="2")
    s.node("LevelSplash", "TextureRect", ".", **rect(0, 0, 0, 0), expand_mode=EXPAND_IGNORE, mouse_filter="2", visible="false")
    s.node("Group", "Control", ".", **rect(0, 0, 800, 600), clip_contents="true", mouse_filter="2")
    s.node("Mouse", "TextureRect", "Group", **rect(649, 506, *png_size(f["mouseIcon"])), texture=s.tex(f["mouseIcon"]), expand_mode=EXPAND_IGNORE, mouse_filter="2")
    style_label(s, "ReadyBg", "Group", f["readyStyleBg"])
    style_label(s, "Ready", "Group", f["readyStyle"])
    sp = m["settings_window"][9]
    w, h = png_size(sp)
    s.node("Spinner", "TextureRect", "Group", **rect(670, 505, w, h), texture=s.tex(sp), expand_mode=EXPAND_IGNORE, mouse_filter="2", pivot_offset=f"Vector2({w / 2:g}, {h / 2:g})")
    for n in ("Percent", "Kb", "Hint"):
        label(s, n, "Group", 0, 0, 0, 0)
    s.node("Debug", "Control", "Group", **rect(0, 0, 800, 600), mouse_filter="2")
    s.write("LoadingGUI")


def form_view(cls, pass_, method="Draw", scene=None):
    """a form whose former OnGUI pass now draws through CW.UI.UiDraw (FormView: 0 GameGUI, 1 InterfaceGUI, 2 LateGUI,
    3 MasterGUI); its textures/styles are the form's own serialized fields"""
    def make():
        s = Scene("res://src/Port/UI/FormView.cs")
        s.node(scene or cls, "Control", None, **FULL, theme=s.theme, script=s.script, FormType=f'"{cls}"', Pass=str(pass_), Method=f'"{method}"')
        s.write(scene or cls)
    return make


VIEWS = {"SpectactorGUI": 0, "RadarGUI": 0, "TabGUI": 0, "BannerGUI": 0, "RadioGUI": 0, "MatchResultGUI": 0, "TutorialGUI": 0,
         "CrossHair": 4, "ShowCross": 4, "Thermal": 4, "Binocular": 4,
         "BankGUI": 1, "CamouflageGUI": 1, "CarrierGUI": 1, "HallOfFameGUI": 1, "HelpersGUI": 1, "MainHelpGUI": 1, "MasteringGUI": 1, "RouletteGUI": 1, "SearchGamesGUI": 1, "ServerGUI": 1, "SettingsGUI": 1, "WeaponViewerGUI": 1,
         "PageManager": 2, "SplashGUI": 2,
         "CWGUI": 4, "DebugAnimations": 4, "DecalsAndTracersData": 4, "GuiManager": 4, "LoginGUI": 4, "SplashController": 4}

# forms with a named draw method per pass: scene -> (form, pass, method)
PASSES = {"MainGUI": ("MainGUI", 1, "DrawInterface"), "PopupGUI_Game": ("PopupGUI", 0, "DrawGame"),
          "PopupGUI": ("PopupGUI", 1, "DrawInterface"), "PopupGUI_Standalone": ("PopupGUI", 6, "DrawInterface"),
          "Console": ("Console", 2, "DrawLate"), "Main": ("Main", 4, "Draw"),
          "MainGUI_Master": ("MainGUI", 3, "DrawMaster")}

FORMS = {**{k: form_view(k, v) for k, v in VIEWS.items()}, **{k: form_view(f, p, m, k) for k, (f, p, m) in PASSES.items()}, "LoadingGUI": loading, "ChatGUI": chat, "KillsGUI": kills, "MatchGUI": match, "BattleScreenGUI": battle_screen}

if __name__ == "__main__":
    for name in sys.argv[1:] or FORMS:
        FORMS[name]()
