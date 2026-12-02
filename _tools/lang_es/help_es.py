#!/usr/bin/env python3
"""Spanish help pictures (the Help screen's screenshots, CDN img/help/help_*.png): small screenshots of the old Russian
interface. Each Russian label (a rough box below) is found inside its box (pixels brighter than the local background),
erased (filled from the surroundings) and redrawn in Spanish (DNC57, the interface font) at the original glyph height and
colour; the wording is the one the Spanish interface uses for the same label. Output:
CW_Godot/data/lang/es/help/<name>.png, served instead of the CDN picture when Spanish is on.

    python3 _tools/lang_es/help_es.py [--debug] [names...]      (--debug: also writes *_boxes.png with the found text)
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
FONT = os.path.join(ROOT, "CW_Godot", "assets", "fonts", "DNC57_0.otf")
OUT = os.path.join(ROOT, "CW_Godot", "data", "lang", "es", "help")
SRC = os.path.expanduser("~/Games/Contract Wars/cdn/img/help")

# name: [(rough box x0, y0, x1, y1, Spanish text, align 'c'|'l'|'r', lines[, font size])]
LABELS = {
    "help_mainmenu": [
        (126, 7, 166, 15, "set", "c", 1, 8), (404, 7, 442, 15, "set", "c", 1, 8),
        (8, 40, 112, 51, "PARTIDA RÁPIDA", "c", 1, 11), (8, 55, 112, 65, "LISTA DE PARTIDAS", "c", 1, 11),
        (8, 69, 112, 79, "AJUSTES", "c", 1, 11), (8, 84, 112, 94, "CARRERA", "c", 1, 11), (8, 98, 112, 108, "AYUDA", "c", 1, 11),
        (1, 165, 104, 172, "Progreso del contrato diario", "l", 1, 8),
        (8, 196, 110, 207, "RECARGAR SALDO", "c", 1, 11),
        (214, 177, 278, 186, "AMIGOS INVITADOS", "c", 1, 8),
        (8, 239, 110, 250, "EQUIPOS DE ARMAS", "c", 1, 10),
        (30, 270, 84, 279, "EQUIPO 1", "c", 1, 11), (30, 284, 84, 293, "EQUIPO 2", "c", 1, 11),
        (30, 298, 84, 307, "EQUIPO 3", "c", 1, 11), (30, 313, 84, 322, "EQUIPO 4", "c", 1, 11),
        (4, 327, 82, 339, "INVITAR AMIGOS", "c", 1, 11),
        (388, 279, 424, 289, "W-TASKS", "c", 1, 10),
        (124, 294, 202, 303, "EQUIPO SELECCIONADO", "l", 1, 10),
    ],
    "help_weapons": [
        (22, 96, 66, 105, "Precisión", "l", 1, 10), (22, 106, 66, 115, "Retroceso", "l", 1, 10),
        (22, 117, 66, 126, "Daño", "l", 1, 10), (22, 128, 66, 137, "Cadencia", "l", 1, 10),
        (22, 139, 66, 148, "Movilidad", "l", 1, 10), (22, 150, 66, 159, "Recarga", "l", 1, 10),
        (22, 161, 66, 170, "Munición", "l", 1, 10), (22, 172, 72, 181, "Calibre", "l", 1, 10),
        (22, 183, 72, 192, "Penetración", "l", 1, 10),
        (74, 161, 148, 170, "4 carg. de 30 bal.", "l", 1, 9),
        (6, 204, 168, 230, "Mira colimadora y silenciador: configuración desarrollada y adoptada por el GSG-9 "
                           "para operar en Bosnia durante la guerra de 1992-95.", "l", 3),
        (300, 74, 410, 84, "Silenciador de fusil", "c", 1, 11),
        (318, 94, 362, 102, "Precisión", "l", 1, 10), (318, 105, 362, 113, "Retroceso", "l", 1, 10),
        (318, 115, 362, 124, "Movilidad", "l", 1, 10), (318, 126, 362, 135, "Daño", "l", 1, 10),
        (318, 137, 368, 146, "Penetración", "l", 1, 10),
        (304, 152, 444, 177, "El silenciador amortigua el disparo y oculta el fogonazo que delata al tirador", "l", 3, 9),
        (316, 211, 366, 223, "Tarea:", "c", 1, 12),
        (262, 226, 436, 238, "Haz 150 tiros a la cabeza a distancia con el AK-105", "c", 1, 11),
    ],
    "help_skills": [
        (18, 13, 58, 23, "HABILIDADES", "c", 1, 10), (78, 13, 118, 23, "RESUMEN", "c", 1, 10),
        (138, 13, 178, 23, "CLASIFICACIÓN", "c", 1, 10), (188, 13, 244, 23, "LOGROS", "c", 1, 10),
        (252, 13, 302, 23, "CONTRATOS", "c", 1, 10), (342, 13, 394, 23, "ESTADÍSTICAS", "c", 1, 10),
        (14, 31, 56, 40, "ARRIBISTA", "c", 1, 9), (58, 31, 100, 40, "EXPLORADOR", "c", 1, 9),
        (104, 31, 150, 40, "ASALTO", "c", 1, 9), (152, 31, 200, 40, "DESTRUCTOR", "c", 1, 9),
        (206, 31, 244, 40, "FRANCOTIRADOR", "c", 1, 9), (252, 31, 294, 40, "ARMERO", "c", 1, 9),
        (330, 31, 416, 41, "SALDO DE LA CUENTA", "c", 1, 10),
        (330, 96, 416, 107, "HABILIDADES", "c", 1, 10),
        (296, 110, 342, 118, "EXPLORADOR", "l", 1, 9), (296, 124, 342, 132, "ASALTO", "l", 1, 9),
        (296, 138, 342, 146, "DESTRUCTOR", "l", 1, 9), (296, 152, 342, 160, "FRANCOTIRADOR", "l", 1, 9),
        (296, 166, 342, 174, "ARMERO", "l", 1, 9),
        (294, 195, 440, 205, "ENTRENAMIENTO BÁSICO DE RECARGA RÁPIDA", "c", 1, 10),
        (298, 209, 440, 237, "Permite recargar el arma principal más rápido", "l", 2, 11),
        (298, 257, 324, 266, "Bonus:", "l", 1, 10),
        (298, 268, 414, 291, "+5 puntos a la velocidad de recarga del arma principal", "l", 2, 11),
        (296, 299, 336, 308, "Coste:", "l", 1, 10),
    ],
    "help_battle": [
        (204, 338, 244, 346, "HAS ABATIDO A:", "c", 1),
        (4, 89, 74, 95, "Dunat-47 voló por una mina", "l", 1),
    ],
}


def blur(ch, r):
    return np.asarray(Image.fromarray(ch.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32)


def text_mask(a, box, thresh):
    """text pixels inside box: brighter (in their brightest channel, so red/yellow text counts) than the local background"""
    x0, y0, x1, y1 = box
    mx = a[..., :3].max(2)
    m = (mx - blur(mx, 4)) > thresh
    inner = np.zeros_like(m)
    inner[y0:y1, x0:x1] = True
    return m & inner


def fill(img, m):
    a = np.asarray(img).astype(np.float32)
    mi = Image.fromarray((m * 255).astype(np.uint8))
    hole = np.asarray(mi.filter(ImageFilter.MaxFilter(3))) > 0
    keep = (np.asarray(mi.filter(ImageFilter.MaxFilter(5))) == 0).astype(np.float32)
    est = None
    for r in (8, 4, 2):
        den = blur(keep * 255, r)[..., None] / 255
        num = np.stack([blur(a[..., c] * keep, r) for c in range(a.shape[2])], 2)
        f = num / np.maximum(den, 1e-4)
        est = f if est is None else np.where(den > 0.25, f, est)
    out = np.where(hole[..., None], est, a)
    return Image.fromarray(out.clip(0, 255).astype(np.uint8), img.mode)


def wrap(text, f, width):
    lines, cur = [], ""
    for w in text.split():
        t = (cur + " " + w).strip()
        if f.getlength(t) <= width or not cur:
            cur = t
        else:
            lines.append(cur)
            cur = w
    if cur:
        lines.append(cur)
    return lines


def make(name, debug=False):
    img = Image.open(os.path.join(SRC, name + ".png")).convert("RGBA")
    a = np.asarray(img).astype(np.float32)
    jobs = []
    allm = np.zeros(a.shape[:2], bool)
    for (x0, y0, x1, y1, text, align, nlines, *fs) in LABELS[name]:
        m = text_mask(a, (x0, y0, x1, y1), 18)
        ys, xs = np.nonzero(m)
        if len(ys) == 0:
            print("  no text found in", name, (x0, y0, x1, y1), text)
            continue
        # the text's own extent: rows/columns where text pixels are dense (button edges and highlights are sparse)
        rows = m[y0:y1].sum(1)
        rr = np.nonzero(rows >= max(2, rows.max() * 0.2))[0]
        cols = m[:, x0:x1].sum(0)
        cc = np.nonzero(cols >= 1)[0]
        tb = (x0 + cc.min(), y0 + rr.min(), x0 + cc.max() + 1, y0 + rr.max() + 1)
        m[:y0 + rr.min() - 1] = False
        m[y0 + rr.max() + 2:] = False
        px = a[m][:, :3]
        lum = px.mean(1)
        col = tuple(int(v) for v in px[lum >= np.percentile(lum, 70)].mean(0))
        cy = float(np.median(ys[(ys >= tb[1]) & (ys < tb[3])]))
        jobs.append(((x0, y0, x1, y1), tb, text, align, nlines, col, fs[0] if fs else None, cy))
        allm |= m
    out = fill(img, allm)
    # multi-line blocks sit on flat panels: the whole box takes the panel colour (the median of a ring just inside it)
    o = np.asarray(out).astype(np.float32).copy()
    for (box, tb, text, align, nlines, col, fsz, cy0) in jobs:
        if nlines > 1:
            x0, y0, x1, y1 = box
            ring = np.concatenate([a[y0, x0:x1], a[y1 - 1, x0:x1], a[y0:y1, x0], a[y0:y1, x1 - 1]])
            med = np.median(ring, 0)
            noise = np.random.default_rng(2).normal(0, 1.5, (y1 - y0, x1 - x0))[..., None]
            o[y0:y1, x0:x1, :3] = med[:3] + noise
    out = Image.fromarray(o.clip(0, 255).astype(np.uint8), out.mode)
    d = ImageDraw.Draw(out)
    dbg = ImageDraw.Draw(img) if debug else None
    for (box, tb, text, align, nlines, col, fsz, cy0) in jobs:
        x0, y0, x1, y1 = box
        line_h = (tb[3] - tb[1]) / nlines
        size = fsz or max(6, round(line_h * 1.25))   # DNC57: cap height ~0.72 em; the original glyph box includes some descent
        while True:
            f = ImageFont.truetype(FONT, size)
            lines = wrap(text, f, x1 - x0) if nlines > 1 else [text]
            if (len(lines) <= nlines and max(f.getlength(l) for l in lines) <= (x1 - x0)) or size <= 6:
                break
            size -= 1
        pitch = line_h if nlines > 1 else 0
        cy = (box[1] + box[3]) / 2 if fsz else cy0
        for i, line in enumerate(lines):
            if nlines == 1:
                y, anchor_v = cy, "m"
            else:
                pitch = size * 0.95
                top = (box[1] + box[3]) / 2 - pitch * len(lines) / 2
                y, anchor_v = top + i * pitch + pitch / 2, "m"
            if align == "c":
                x, ah = (x0 + x1) / 2, "m"
            elif align == "r":
                x, ah = x1, "r"
            else:
                x, ah = (tb[0] if nlines == 1 else box[0] + 1), "l"
            d.text((x, y), line, font=f, fill=col + (255,), anchor=ah + anchor_v)
        if dbg:
            dbg.rectangle(box, outline=(0, 255, 0, 255))
            dbg.rectangle(tb, outline=(255, 0, 255, 255))
    if debug:
        img.save(os.path.join(os.environ.get("HELP_DEBUG_DIR", "."), name + "_boxes.png"))
    return out


def main():
    args = sys.argv[1:]
    debug = "--debug" in args
    args = [x for x in args if x != "--debug"]
    os.makedirs(OUT, exist_ok=True)
    for n in args or list(LABELS):
        make(n, debug).save(os.path.join(OUT, n + ".png"))
        print("wrote", n)


if __name__ == "__main__":
    main()
