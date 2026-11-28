#!/bin/bash
# Mirror every CDN file the client can request into Unity/_cdn (public static files; no account data sent).
# 1. the game's own URL builders list them (offline replay run): weapons/hands/lods, mastering mods + lods, mod/camo icons
#    and camo textures, all levels + _add + .meta, level splashes, help images, splash, Events/Winter/Snow
# 2. fetch_cdn_urls.py downloads what is missing (404s -> Unity/_cdn/missing.txt)
# 3. bundles only in the original install's Cache are copied in with the 4-byte StandaloneCacher prefix stripped
set -e
OUT=${1:-/tmp/cw_cdn_all.txt}
cd ~/Desktop/CW/CW_Godot
timeout 150 xvfb-run -a -s "-screen 0 1366x768x24" godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768 -- \
  --cw-debug --cw-click "@Login+1.5:732,439" --cw-list-content "@LoadProfile Finished+6:$OUT" --cw-quit "@LoadProfile Finished+8" > /dev/null 2>&1 || true
cd ~/Desktop/CW && python3 -I _tools/fetch_cdn_urls.py "$OUT"
C=~/.wine/drive_c/Games/CWClient/Cache
[ -f "$C/Snow.unity3d" ] && [ ! -f Unity/_cdn/Events/Winter/Snow.unity3d ] && mkdir -p Unity/_cdn/Events/Winter && tail -c +5 "$C/Snow.unity3d" > Unity/_cdn/Events/Winter/Snow.unity3d
echo done
