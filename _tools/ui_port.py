#!/usr/bin/env python3
"""Mechanical part of porting a game form's IMGUI drawing to the native UI (REWRITE 3.7):
  - the draw method(s) `public override void GameGUI()` (or InterfaceGUI/LateGUI/MasterGUI, and sub-objects' OnGUI)
    become `public void Draw(CW.UI.UiDraw ui)`; calls `x.OnGUI()` become `x.Draw(ui)`;
  - drawing helpers go to the native builder: gui./MainGUI.Instance. {color, BeginGroup, EndGroup, Picture*, TextLabel,
    TextField, Button, RotateGUI, CompositeText*, TextFieldBacgr, CalcWidth, CalcHeight} -> ui.;
    GUI.color -> ui.GuiColor, GUI.DrawTexture/Label/Box/Button/BeginGroup/EndGroup -> ui.*;
  - `Event.current.type != EventType.Repaint` -> false / `== EventType.Repaint` -> true (Draw runs once per frame, as
    the Repaint pass).
Other gui.* members (fonts, textures, Width/Height, Visible ...) stay: they are data, not drawing.
  _tools/ui_port.py <file.cs> [<method> ...]     (methods default: GameGUI)
Prints what it changed; the result still needs a compile check and a look (anything left that uses IMGUI is reported)."""
import re, sys

HELPERS = r"(color|BeginGroup|EndGroup|BeginScrollView|EndScrollView|PictureCentereNoScaleNoBlend|PictureCentereNoScale|PictureCentered|PictureSizedNoBlend|PictureSized|PictureScreenSpace|Picture|RadarPicture|HoverPicture|TextLabel|TextFieldBacgr|TextFieldfloat|TextFieldFloat|TextFieldint|TextFieldInt|TextField|PasswordTextField|ButtonSelected|TextButton|Button|CheckBox|HardcoreToggle|ProtectedToggle|FriendsToggle|ClanToggle|RotateGUI|CompositeTextClean|CompositeText|CalcWidth|CalcHeight|ProgressBarWeaponParam|ProgressDoubleTextured|ProgressDualTexturedTCMode|ProgressDualTextured|ProgressBar|FloatSlider0dot00|FloatSlider|Dropdown|VoteWidget|ProcessingIndicator|DrawCurve|upper|disabled)"


def port(path, methods):
    s = open(path, encoding="utf-8-sig").read()
    o = s
    for spec in methods:
        m, new = spec.split("=") if "=" in spec else (spec, "Draw")
        if m != "OnGUI":   # a Form pass (GameGUI ...) leaves the Form virtual; sub-object OnGUI overrides keep `override`
            s = re.sub(rf"public override void {m}\(\)", f"public void {new}(CW.UI.UiDraw ui)", s)
        s = re.sub(rf"(public|private|protected|internal)( virtual| abstract| override)? void {m}\(\)", rf"\1\2 void {new}(CW.UI.UiDraw ui)", s)
    s = re.sub(r"\.OnGUI\(\)", ".Draw(ui)", s)
    s = re.sub(r"(\bvoid\s+)OnGUI\(\);", r"\1Draw(CW.UI.UiDraw ui);", s)   # interface/abstract declarations
    s = re.sub(r"(?<![\w.])(?<!void )OnGUI\(\);", "Draw(ui);", s)
    s = re.sub(rf"\b(?:gui|mainGUI|MainGUI\.Instance)\.{HELPERS}\b", r"ui.\1", s)
    s = re.sub(r"\bGUI\.color\b", "ui.GuiColor", s)
    s = re.sub(r"\bGUI\.(DrawTexture|Label|Box|Button)\(", r"ui.\1(", s)
    s = re.sub(r"\bGUI\.(Toggle|HorizontalSlider|TextArea|TextField|PasswordField|BeginScrollView)\(", r"ui.Gui\1(", s)
    s = re.sub(r"\bGUI\.EndScrollView\(\)", "ui.GuiEndScrollView()", s)
    s = re.sub(r"\bGUI\.matrix\b", "ui.matrix", s)
    s = re.sub(r"\bGUI\.DrawTextureWithTexCoords\(", "ui.DrawTextureWithTexCoords(", s)
    s = re.sub(r"\bGraphics\.DrawTexture\(", "ui.GraphicsDrawTexture(", s)
    s = re.sub(r"\bGUILayout\.", "ui.Layout.", s)
    s = re.sub(r"Event\.current\.button\s*==\s*0", "true", s)   # native clicks are left-button
    s = re.sub(r"\bGUI\.(SetNextControlName|FocusControl)\(", r"ui.\1(", s)
    s = re.sub(r"\bGUIUtility\.(RotateAroundPivot|ScaleAroundPivot)\(", r"ui.Gui\1(", s)
    s = re.sub(r"Event\.current\.mousePosition", "ui.MousePosition", s)
    s = re.sub(r"Event\.current\.type\s*==\s*EventType\.ScrollWheel", "ui.WheelThisFrame", s)
    s = re.sub(r"\bGUI\.BeginGroup\(", "ui.GuiBeginGroup(", s)
    s = re.sub(r"\bGUI\.EndGroup\(\)", "ui.GuiEndGroup()", s)
    s = re.sub(r"Event\.current\.type\s*!=\s*EventType\.Repaint", "false", s)
    s = re.sub(r"Event\.current\.type\s*==\s*EventType\.Repaint", "true", s)
    s = re.sub(r"!Event\.current\.type\.Equals\(EventType\.Repaint\)", "false", s)
    s = re.sub(r"Event\.current\.type\.Equals\(EventType\.Repaint\)", "true", s)
    if s != o and "CW.UI.UiDraw.Current" not in s and re.search(r"(?<![\w.])ui\.", s):
        # helpers outside Draw that draw: give every class of the file the current builder
        s = re.sub(r"\n((?:internal|public)(?: abstract| sealed| static)? class \w+[^\n]*)\n\{\n",
                   lambda m: "\n" + m.group(1) + "\n{\n\tprivate static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;\n\n", s)
    if s != o:
        open(path, "w", encoding="utf-8").write(s)
    left = sorted(set(re.findall(r"\b(?:GUI(?:Layout|Utility)?|Event)\.[A-Za-z]+", s)))
    print(f"{path}: {'changed' if s != o else 'unchanged'}; IMGUI left: {left}")


def method_spans(s):
    """(name, start, body_start, end) of every method in the file (decompiled layout: '\t<mods> <type> Name(...)\n\t{')"""
    out = []
    for m in re.finditer(r"\n(\t+)(?:(?:public|private|protected|internal|static|override|virtual|abstract|new)\s+)+[\w<>\[\],.? ]+?\s(\w+)\(([^)]*)\)\n\1\{", s):
        indent, name = m.group(1), m.group(2)
        j = s.index("{", m.end() - 1); depth = 0; k = j
        while True:
            depth += s[k] == "{"; depth -= s[k] == "}"; k += 1
            if depth == 0:
                break
        out.append((name, m.start() + 1, j, k))
    return out


def port_scoped(path, passes):
    """Body-scoped port for a class that is also the helper (MainGUI): convert the pass methods (renamed as given) and
    every method of the file they reach; inside them bare helper calls and this.color go to ui."""
    s = open(path, encoding="utf-8-sig").read()
    spans = method_spans(s)
    defined = {n for n, *_ in spans}
    helpers = set(HELPERS[1:-1].split("|"))
    todo = [p.split("=")[0] for p in passes]
    seen = set()
    while todo:
        n = todo.pop()
        if n in seen:
            continue
        seen.add(n)
        for name, a, b, e in spans:
            if name != n:
                continue
            for c in re.findall(r"(?<![\w.])([A-Z]\w*)\(", s[b:e]):
                if c in defined and c not in helpers and c not in seen:
                    todo.append(c)
    # rewrite bottom-up so offsets stay valid
    rename = dict(p.split("=") if "=" in p else (p, p) for p in passes)
    for name, a, b, e in sorted(spans, key=lambda t: -t[1]):
        if name not in seen:
            continue
        body = s[b:e]
        body = re.sub(rf"(?<![\w.])(?:this\.)?{HELPERS}\(", r"ui.\1(", body)
        body = re.sub(r"\bthis\.color\b", "ui.color", body)
        if not re.search(r"\bColor color\b", body):   # MainGUI.color (no local of that name)
            body = re.sub(r"(?<![\w.])color\b", "ui.color", body)
        body = re.sub(r"(?<![\w.])upper\b", "ui.upper", body)   # MainGUI.upper (group offset) lives in the builder
        body = re.sub(r"(?<![\w.])disabled\b", "ui.disabled", body)   # MainGUI.disabled (BeginGroup isDisable) too
        body = re.sub(r"\.OnGUI\(\)", ".Draw(ui)", body)
        body = re.sub(rf"\b(?:gui|mainGUI)\.{HELPERS}\b", r"ui.\1", body)
        body = re.sub(r"\bGUI\.color\b", "ui.GuiColor", body)
        body = re.sub(r"\bGUI\.(DrawTexture|Label|Box|Button)\(", r"ui.\1(", body)
        body = re.sub(r"\bGUI\.(Toggle|HorizontalSlider|TextArea|TextField|PasswordField|BeginScrollView)\(", r"ui.Gui\1(", body)
        body = re.sub(r"\bGUI\.EndScrollView\(\)", "ui.GuiEndScrollView()", body)
        body = re.sub(r"\bGUI\.BeginGroup\(", "ui.GuiBeginGroup(", body)
        body = re.sub(r"\bGUI\.EndGroup\(\)", "ui.GuiEndGroup()", body)
        body = re.sub(r"\bGUI\.matrix\b", "ui.matrix", body)
        body = re.sub(r"\bGUI\.DrawTextureWithTexCoords\(", "ui.DrawTextureWithTexCoords(", body)
        body = re.sub(r"\bGraphics\.DrawTexture\(", "ui.GraphicsDrawTexture(", body)
        body = re.sub(r"\bGUILayout\.", "ui.Layout.", body)
        body = re.sub(r"Event\.current\.button\s*==\s*0", "true", body)   # native clicks are left-button
        body = re.sub(r"\bGUI\.(SetNextControlName|FocusControl)\(", r"ui.\1(", body)
        body = re.sub(r"\bGUIUtility\.(RotateAroundPivot|ScaleAroundPivot)\(", r"ui.Gui\1(", body)
        body = re.sub(r"Event\.current\.mousePosition", "ui.MousePosition", body)
        body = re.sub(r"Event\.current\.type\s*!=\s*EventType\.Repaint", "false", body)
        body = re.sub(r"Event\.current\.type\s*==\s*EventType\.Repaint", "true", body)
        body = re.sub(r"!Event\.current\.type\.Equals\(EventType\.Repaint\)", "false", body)
        body = re.sub(r"Event\.current\.type\.Equals\(EventType\.Repaint\)", "true", body)
        head = s[a:b]
        if name in rename:
            head = re.sub(rf"(public|private|protected|internal)( override| virtual)? void {name}\(\)", rf"public void {rename[name]}(CW.UI.UiDraw ui)", head)
        s = s[:a] + head + body + s[e:]
    open(path, "w", encoding="utf-8").write(s)
    left = sorted(set(re.findall(r"\b(?:GUI(?:Layout|Utility)?|Event)\.[A-Za-z]+", "".join(s[b:e] for n, a, b, e in method_spans(s) if n in seen or n in rename.values()))))
    print(f"{path}: {len(seen)} methods converted ({', '.join(sorted(seen))}); IMGUI left in them: {left}")


if __name__ == "__main__":
    if sys.argv[1] == "--scoped":
        port_scoped(sys.argv[2], sys.argv[3:])
    else:
        port(sys.argv[1], sys.argv[2:] or ["GameGUI"])
