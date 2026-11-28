#!/usr/bin/env python3
"""Compare an original-client frame with a port frame of the same view.
  compare_frames.py <original.png> <port.png> [--crop-port X,Y] [--diff out.png]
Port frames at 1366x768 are centre-cropped to 1024x768 (same vertical FOV). Reports the mean absolute error per channel
(0-255) over the frame and per 4x4 region grid, ignoring the HUD text band and the right-hand HUD column."""
import sys
import numpy as np
from PIL import Image
a = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(np.float32)
b = Image.open(sys.argv[2]).convert("RGB")
if b.size == (1366, 768): b = b.crop((171, 0, 171 + 1024, 768))
b = np.asarray(b).astype(np.float32)
mask = np.ones(a.shape[:2], bool)
mask[300:460, 250:780] = False      # spectator hint text
mask[0:260, 930:] = False           # right HUD column
d = np.abs(a - b)
print(f"MAE all: {d[mask].mean():.2f}   R {d[...,0][mask].mean():.2f} G {d[...,1][mask].mean():.2f} B {d[...,2][mask].mean():.2f}")
print(f"mean luminance original {a[mask].mean():.1f}  port {b[mask].mean():.1f}")
H, W = a.shape[:2]
for gy in range(4):
    print("  " + "  ".join(f"{d[gy*H//4:(gy+1)*H//4, gx*W//4:(gx+1)*W//4][mask[gy*H//4:(gy+1)*H//4, gx*W//4:(gx+1)*W//4]].mean():5.1f}" for gx in range(4)))
if "--diff" in sys.argv:
    Image.fromarray(np.clip(d * 3, 0, 255).astype(np.uint8)).save(sys.argv[sys.argv.index("--diff") + 1])
