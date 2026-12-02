#!/usr/bin/env python3
"""Top-down picture of a bot navmesh dump (CW_BOT_NAVDUMP=<file.json> with --cw-bot-debug 1 on the server).

  python3 _tools/plot_botnav.py dump.json out.png [--zoom x0,z0,x1,z1]

Grey: walkable polygons (darker = lower), cyan: jump links, coloured dots: each bot's trail (one per second, a larger
dot at its last position). Needs Pillow."""
import json, sys
from PIL import Image, ImageDraw

src, out = sys.argv[1], sys.argv[2]
d = json.load(open(src))
V = d["verts"]
xs = [v[0] for v in V]; zs = [v[2] for v in V]; ys = [v[1] for v in V]
x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)
if "--zoom" in sys.argv:
    x0, z0, x1, z1 = map(float, sys.argv[sys.argv.index("--zoom") + 1].split(","))
W = 1400
scale = W / max(x1 - x0, 1e-3)
H = int((z1 - z0) * scale) + 1
y0, y1 = min(ys), max(ys)
img = Image.new("RGB", (W, H), (20, 20, 24))
g = ImageDraw.Draw(img)
P = lambda x, z: ((x - x0) * scale, (z - z0) * scale)
for poly in d["polys"]:
    pts = [P(V[i][0], V[i][2]) for i in poly]
    h = sum(V[i][1] for i in poly) / len(poly)
    c = int(70 + 150 * (h - y0) / max(y1 - y0, 1e-3))
    g.polygon(pts, fill=(c, c, c), outline=(c - 30, c - 30, c - 30))
for l in d["links"]:
    g.line([P(l[0], l[2]), P(l[3], l[5])], fill=(0, 220, 255), width=2)
palette = [(255, 80, 80), (80, 255, 80), (90, 140, 255), (255, 220, 60), (255, 90, 255), (60, 255, 255), (255, 150, 40), (200, 200, 255)]
bots = sorted({t[0] for t in d["trail"]})
for k, b in enumerate(bots):
    col = palette[k % len(palette)]
    pts = [t for t in d["trail"] if t[0] == b]
    for t in pts:
        x, z = P(t[2], t[4]); g.ellipse([x - 2, z - 2, x + 2, z + 2], fill=col)
    if pts:
        x, z = P(pts[-1][2], pts[-1][4]); g.ellipse([x - 6, z - 6, x + 6, z + 6], outline=col, width=2)
        g.text((x + 8, z - 6), f"{b} {pts[-1][5]}", fill=col)
img.save(out)
print(f"{out}: {W}x{H}, {len(d['polys'])} polys, {len(d['links'])} links, {len(bots)} bots")
