#!/usr/bin/env python3
"""Spanish level splash pictures (the loading screen's map picture, img/levelsplash/<map>.jpg on the CDN).

The originals carry the map name and description baked in (Russian, some also English). For each picture: the text
pixels inside the text block are found (brighter than the local background) and filled from their surroundings, then
the Spanish title (korataki, the game's wide font) and description (DNC57) are drawn right-aligned where the original
text was. Output: CW_Godot/data/lang/es/levelsplash/<map>.jpg (loaded instead of the CDN picture when Spanish is on).

    python3 _tools/lang_es/splash_es.py [<cdn img/levelsplash dir>] [only-these-names...]
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
FONTS = os.path.join(ROOT, "CW_Godot", "assets", "fonts")
OUT = os.path.join(ROOT, "CW_Godot", "data", "lang", "es", "levelsplash")
SRC = os.path.expanduser("~/Games/Contract Wars/cdn/img/levelsplash")

RIGHT = 837          # right edge of the text column (all maps)
TITLE_TOP = 346      # top of the title glyphs
TITLE_SIZE = 30
DESC_SIZE = 17
DESC_PITCH = 17.5    # line pitch of the description
DESC_GAP = 6         # title bottom -> first description line

SAWMILL = ("Un viejo aserradero privado al norte, justo detrás de la autopista M-14 que separa la ciudad de las afueras. "
           "Según la inteligencia, es el puesto de mando de reserva camuflado de «TerraGroup Labs», con un sistema "
           "de control automatizado autónomo.")
EVAC = ("Al principio del conflicto, la base de emergencias de Protección Civil sirvió como punto de evacuación de reserva "
        "de la población de Tarkov. Después la ocuparon las fuerzas USEC para convertirla en taller de reparación y "
        "estación de repostaje.")
INTERCHANGE = ("El nudo de transporte del sureste es un eslabón clave de la red viaria de la ciudad. Es un enlace "
               "estratégico que une la infraestructura portuaria con las afueras de Tarkov.")
TERMINAL = ("La zona portuaria de descarga del sur, «Paradigm Shipping Terminal», es la puerta principal de las mercancías "
            "que llegan por mar. TerraGroup Labs tiene aquí su propia zona restringida, donde se guardan materiales, "
            "carga y documentación de los laboratorios de la región.")

# name: (title, description, left edge of the original text block, bottom of the original text block, width to wrap at)
MAPS = {
    "bay5": ("PUERTO 5", "La quinta zona de carga es un área vigilada donde TerraGroup Labs almacena mercancías bajo la "
             "tapadera de la empresa Paradigm Shipping.", 465, 430, 380),
    "bay7": ("PUERTO 7", "La zona vecina de clasificación y almacenamiento de carga está junto a Bay 5 y pertenece a "
             "Valiant, un gran operador de transporte marítimo.", 430, 432, 400),
    "bridge": ("PUENTE", "Durante la evacuación de personal y documentos, un grupo de USEC quedó atrapado en un atasco en "
               "el puente que une Tarkov y Norvinsk. Se envió un grupo BEAR a interceptarlo para destruir los vehículos "
               "con el material y a las fuerzas USEC.", 450, 442, 390),
    "construction": ("OBRAS", "Obra junto al Complejo Químico n.º 16, comprado ilegalmente por Terra Group Labs. Según "
                     "información sin confirmar, en los edificios y estructuras subterráneas del complejo hay "
                     "laboratorios, y la propia obra se usa como sistema de paso de reserva.", 150, 494, 560),
    "day7": ("DÍA 7", "Zona de descarga vecina a Bay5. En su retirada, los combatientes de USEC se atrincheraron en la "
             "zona portuaria e impidieron a las fuerzas de la ONU y de BEAR desplegarse para controlar los accesos a "
             "la ciudad.", 410, 432, 420),
    "evac": ("EVACUACIÓN", EVAC, 345, 432, 490),
    "evac2": ("EVAC 2", EVAC, 345, 497, 490),
    "interchange": ("NUDO VIAL", INTERCHANGE, 450, 428, 380),
    "interchange_dm": ("NUDO VIAL", INTERCHANGE, 450, 428, 380),
    "lake": ("LAGO SVETLOE", "El lago Svetloe es un embalse ampliado artificialmente para tomar agua para la "
             "refrigeración del Complejo Químico n.º 16. Los terrenos industriales del complejo se arrendaron "
             "ilegalmente a «TerraGroupLabs».", 390, 432, 440),
    "lighthouse": ("FARO", "El faro del cabo Dalni era un punto estratégico importante de la ciudad. Al principio del "
                   "conflicto, USEC lo usó como punto de desembarco y atrajo a los grupos de BEAR, enviados a acabar "
                   "con la presencia de la CMP rival.", 295, 432, 495),
    "old_sawmill": ("ASERRADERO", SAWMILL, 415, 442, 420),
    "old_sawmill2": ("ASERRADERO 2", SAWMILL, 370, 442, 460),
    "old_sawmill_dm": ("ASERRADERO DM", SAWMILL, 415, 442, 420),
    "parkside": ("PARQUE DM", "Zona cerrada del parque forestal al norte de Tarkov. Durante el enfrentamiento entre CMP, "
                 "USEC la usó como base de paso para reparar y repostar vehículos.", 400, 432, 380),
    "station": ("ESTACIÓN", "El faro del cabo Dalni era un punto estratégico importante de la ciudad. El combate en el "
                "edificio de la antigua estación de radar fue el momento clave y decisivo de la operación de "
                "infiltración de USEC en la región.", 375, 462, 450),
    "terminal": ("TERMINAL", TERMINAL, 410, 442, 425),
    "terminal_dm": ("TERMINAL DM", TERMINAL, 415, 447, 420),
}

# extra labels: name -> [(erase box, [(centre x, top y, text, colour, size)])]
EXTRA = {
    "terminal": [((340, 498, 425, 532), [(382, 499, "DESTRUIR", (225, 60, 50), 14), (382, 514, "CONTENEDOR", (235, 235, 235), 14)]),
                 ((825, 522, 915, 556), [(870, 523, "DESTRUIR", (225, 60, 50), 14), (870, 538, "ALMACÉN N.º 3", (235, 235, 235), 14)])],
}

# hardcore: its own layout (centred lines in the wide font); (box to erase, [(centre x, top y, text, colour, size)])
HARDCORE = [
    ((280, 448, 750, 462), [(522, 451, "MODO DE REALISMO AUMENTADO", (230, 200, 200), 8)]),
    ((190, 506, 850, 522), [(270, 509, "MÁS EXPERIENCIA", (215, 215, 215), 9), (455, 509, "HERIDAS", (215, 215, 215), 9),
                            (705, 509, "SIN EFECTO DE HABILIDADES", (215, 215, 215), 9)]),
    ((210, 548, 810, 564), [(365, 551, "INTERFAZ DE COMBATE SIMPLIFICADA", (215, 215, 215), 9),
                            (685, 551, "50 DE BLINDAJE, 1 GRANADA", (215, 215, 215), 9)]),
    ((390, 584, 650, 600), [(527, 587, "CASTIGO POR MATAR ALIADOS", (215, 215, 215), 9)]),
    ((390, 614, 670, 630), [(527, 617, "CLASIFICACIÓN PROPIA (EXP, K/D)", (215, 215, 215), 9)]),
    ((430, 648, 630, 664), [(527, 651, "MÁS DAÑO", (215, 215, 215), 9)]),
    ((330, 698, 720, 714), [(527, 701, "PARA LOS VERDADEROS MAESTROS DE CONTRACT WARS", (120, 25, 25), 9)]),
]


def font(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), size)


def erase(img, box, thresh=16, strict=True):
    """fill the text pixels inside box from their surroundings"""
    x0, y0, x1, y1 = box
    pad = 14
    X0, Y0, X1, Y1 = max(x0 - pad, 0), max(y0 - pad, 0), min(x1 + pad, img.width), min(y1 + pad, img.height)
    reg = img.crop((X0, Y0, X1, Y1))
    a = np.asarray(reg).astype(np.float32)
    lum = a.mean(2)
    bg = np.asarray(Image.fromarray(lum.astype(np.uint8)).filter(ImageFilter.GaussianBlur(7))).astype(np.float32)
    sat = a.max(2) - a.min(2)
    m = (lum - bg) > thresh   # the text: brighter than its surroundings
    if strict:
        m &= (lum > 120) & (sat < 70)   # and near-white (the map texts; badges and hardcore lines are coloured)
    inner = np.zeros_like(m)
    inner[y0 - Y0:y1 - Y0, x0 - X0:x1 - X0] = True
    m &= inner
    mi = Image.fromarray((m * 255).astype(np.uint8))
    m = np.asarray(mi.filter(ImageFilter.MaxFilter(7))) > 0                       # text + its soft edge/shadow: refilled
    keep = (np.asarray(mi.filter(ImageFilter.MaxFilter(13))) == 0).astype(np.float32)   # sampled: clear of any glow

    def blur(ch, r):
        return np.asarray(Image.fromarray(ch.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32)

    out = a.copy()
    est = None
    for r in (32, 16, 8, 4):     # normalised convolution, coarse to fine: each level only where it has enough neighbours
        den = blur(keep * 255, r)[..., None] / 255
        num = np.stack([blur(a[..., c] * keep, r) for c in range(3)], 2)
        fill = num / np.maximum(den, 1e-4)
        est = fill if est is None else np.where(den > 0.25, fill, est)
    out = np.where(m[..., None], est, out)
    # a touch of grain so the filled area doesn't look smeared flat
    noise = np.random.default_rng(1).normal(0, 2.0, out.shape[:2])[..., None]
    out = np.where(m[..., None], out + noise, out)
    img.paste(Image.fromarray(out.clip(0, 255).astype(np.uint8)), (X0, Y0))


def erase_rows(img, box):
    """fill a thin text strip by interpolating each column between the rows just above and below it (hardcore: keeps
    its vertical circuit lines and gradient)"""
    x0, y0, x1, y1 = box
    a = np.asarray(img).astype(np.float32).copy()
    top = a[y0 - 2:y0, x0:x1].mean(0)
    bot = a[y1:y1 + 2, x0:x1].mean(0)
    for i, y in enumerate(range(y0, y1)):
        t = (i + 0.5) / (y1 - y0)
        a[y, x0:x1] = top * (1 - t) + bot * t
    img.paste(Image.fromarray(a.clip(0, 255).astype(np.uint8)))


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


def shadowed(d, xy, text, f, fill, anchor):
    x, y = xy
    d.text((x + 1, y + 1), text, font=f, fill=(0, 0, 0, 170), anchor=anchor)
    d.text((x, y), text, font=f, fill=fill, anchor=anchor)


def make(name, src_dir):
    img = Image.open(os.path.join(src_dir, name + ".jpg")).convert("RGB")
    if name == "hardcore":
        for box, labels in HARDCORE:
            erase_rows(img, box)
        ov = Image.new("RGBA", img.size)
        d = ImageDraw.Draw(ov)
        for box, labels in HARDCORE:
            for cx, y, text, col, size in labels:
                shadowed(d, (cx, y), text, font("korataki_0.ttf", size), col + (255,), "mt")
        img = Image.alpha_composite(img.convert("RGBA"), ov).convert("RGB")
        return img
    title, desc, left, bottom, width = MAPS[name]
    erase(img, (left - 6, TITLE_TOP - 1, RIGHT + 8, bottom + 3))
    for box, _ in EXTRA.get(name, []):
        erase(img, box, thresh=10, strict=False)
    ov = Image.new("RGBA", img.size)
    d = ImageDraw.Draw(ov)
    tf = font("korataki_0.ttf", TITLE_SIZE)
    shadowed(d, (RIGHT, TITLE_TOP), title, tf, (255, 255, 255, 255), "rt")
    df = font("DNC57_0.otf", DESC_SIZE)
    y = TITLE_TOP + tf.getbbox("A", anchor="lt")[3] + DESC_GAP
    for line in wrap(desc, df, width):
        shadowed(d, (RIGHT, round(y)), line, df, (240, 240, 240, 255), "rt")
        y += DESC_PITCH
    for _, labels in EXTRA.get(name, []):
        for cx, ly, text, col, size in labels:
            shadowed(d, (cx, ly), text, font("DNC57_0.otf", size), col + (255,), "mt")
    return Image.alpha_composite(img.convert("RGBA"), ov).convert("RGB")


def main():
    args = sys.argv[1:]
    src = SRC
    if args and os.path.isdir(args[0]):
        src, args = args[0], args[1:]
    names = args or sorted(list(MAPS) + ["hardcore"])
    os.makedirs(OUT, exist_ok=True)
    for n in names:
        make(n, src).save(os.path.join(OUT, n + ".jpg"), quality=92)
        print("wrote", n)


if __name__ == "__main__":
    main()
