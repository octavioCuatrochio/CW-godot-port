#!/usr/bin/env python3
"""Spanish league logo: assets/textures/league_logo.png has "CW / ЛИГА" baked in (the original art, shown in every
language). Writes CW_Godot/data/lang/es/textures/league_logo.png with "LIGA": the Cyrillic word is erased (the diagonal
stripe background repeats every 8 px along both axes, so each pixel is taken 24 rows below, scaled for the radial fade)
and "LIGA" is drawn in the title font with the original gold strokes and dark outline. Run from the repo root."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont
ROOT = os.getcwd()
SRC = os.path.join(ROOT, 'CW_Godot/assets/textures/league_logo.png')
OUT = os.path.join(ROOT, 'CW_Godot/data/lang/es/textures/league_logo.png')
FONT = os.path.join(ROOT, 'CW_Godot/assets/fonts/korataki_0.ttf')
X0, X1, Y0, Y1 = 35, 96, 64, 82          # the Cyrillic word with its outline and shadow (rows above 63 belong to "CW")
GOLD_TOP, GOLD_BOT, DARK = (196, 154, 96), (150, 110, 64), (10, 8, 8)

im = np.asarray(Image.open(SRC).convert('RGBA')).astype(float)
out = im.copy()
for y in range(Y0, Y1):
    src = im[y + 24]
    # radial fade: scale by the ratio of the stripes' strength just outside the word, in this row vs. the source row
    side = list(range(18, X0 - 2)) + list(range(X1 + 2, 110))
    k = (im[y, side, 3].mean() + 1) / (src[side, 3].mean() + 1)
    for x in range(X0, X1):
        p = src[x].copy(); p[3] = min(255, p[3] * k)
        out[y, x] = p
img = Image.fromarray(out.clip(0, 255).astype('uint8'), 'RGBA')

# "LIGA": the original word's cap height (~11 px), centred under "CW". Drawn at 4x and scaled down (the title font's
# glyphs are too coarse at 11 px), letter by letter with fixed spacing; dark outline as the original, gold gradient fill.
S = 4
font = ImageFont.truetype(FONT, 11 * S * 100 // 72)
text, GAP = 'LIGA', 2 * S
boxes = [font.getbbox(c) for c in text]
top = min(b[1] for b in boxes); bot = max(b[3] for b in boxes)
w = sum(b[2] - b[0] for b in boxes) + GAP * (len(text) - 1)
scale = 11 * S / (bot - top)                      # cap height exactly 11 px after scaling down
PAD = 3 * S                                       # room for the outline
cw, ch = w + 2 * PAD, (bot - top) + 2 * PAD
mask = Image.new('L', (cw, ch)); outline = Image.new('L', (cw, ch))
dm, do = ImageDraw.Draw(mask), ImageDraw.Draw(outline)
x = PAD
for c, b in zip(text, boxes):
    dm.text((x - b[0], PAD - top), c, font=font, fill=255, stroke_width=S // 2, stroke_fill=255)   # a little bolder (more closes the G)
    do.text((x - b[0], PAD - top), c, font=font, fill=255, stroke_width=3 * S, stroke_fill=255)
    x += b[2] - b[0] + GAP
# the title font is wider than the original lettering: squeeze to the original word's width (~52 px), keep the height
TARGET = 52
nw, nh = round(cw / S * TARGET / (w / S)), round(ch / S)
px, py = round((X0 + X1) / 2 - nw / 2), 66 - PAD // S
def place(layer):
    full = Image.new('L', img.size); full.paste(layer.resize((nw, nh), Image.LANCZOS), (px, py)); return full
mask, outline = place(mask), place(outline)
shadow = Image.new('RGBA', img.size, DARK + (0,)); shadow.putalpha(outline)
img = Image.alpha_composite(img, shadow)
grad = Image.new('RGBA', img.size)
for y in range(img.height):
    t = min(1, max(0, (y - 66) / 11))
    c = tuple(round(GOLD_TOP[i] * (1 - t) + GOLD_BOT[i] * t) for i in range(3))
    ImageDraw.Draw(grad).line([(0, y), (img.width, y)], fill=c + (255,))
grad.putalpha(mask)
img = Image.alpha_composite(img, grad)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
img.save(OUT)
print(OUT, 'width', TARGET, 'from', round(w / S))
