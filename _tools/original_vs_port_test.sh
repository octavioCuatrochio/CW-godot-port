#!/bin/bash
# Join test: the REAL original client (Wine, in the private namespace) connects to OUR dedicated Godot server over
# --cw-transport raknet. Run only via original_sandbox.sh (loopback-only namespace + replay_server for the original's
# login/CDN). Our own backend + dedicated server are started here, independent of replay_server.
#   _tools/original_sandbox.sh --moder -- _tools/original_vs_port_test.sh [map] [outdir]
set -e
MAP=${1:-bay7}; OUT=${2:-/tmp/claude-1000/cw_sandbox}; mkdir -p "$OUT"
CW=$HOME/Desktop/CW
BPORT=18091; GPORT=27015
# shot is documented by original_sandbox.sh but never actually defined there; use ImageMagick directly.
shot() { import -display "${DISPLAY:-:77}" -window root "$1" 2>>"$OUT/trace.log" || true; }

cd "$CW/server"
timeout 300 dotnet bin/Debug/net10.0/CWServer.dll --port $BPORT --data "$OUT/backend_data" > "$OUT/our_backend.log" 2>&1 &
BACK=$!
until curl -s -o /dev/null http://127.0.0.1:$BPORT/ 2>/dev/null; do sleep 1; kill -0 $BACK 2>/dev/null || { echo "backend died"; exit 1; }; done

cd "$CW/CW_Godot"
CW_NETLOG=1 CW_LOGIN_EMAIL=dedicated@lan timeout 290 xvfb-run -a -s "-screen 0 1366x768x24" \
  godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768 -- \
  --cw-debug --cw-net "server=127.0.0.1:$BPORT" --cw-transport raknet \
  --cw-dedicated --cw-render-from 100000s --cw-game-args "--map=$MAP --port=$GPORT --maxPlayers=8" \
  --cw-click "@Login+1.5:732,439" --cw-quit 270s > "$OUT/our_dedicated.log" 2>&1 &
DED=$!
echo "dedicated PID=$DED"
for i in $(seq 90); do
  grep -q "server listening" "$OUT/our_dedicated.log" 2>/dev/null && break
  if ! kill -0 $DED 2>/dev/null; then
    echo "dedicated server died (exit $?); log tail:"; tail -60 "$OUT/our_dedicated.log"
    kill $BACK 2>/dev/null; exit 1
  fi
  sleep 1
done
echo "our dedicated server (RakNet) is up on port $GPORT"

# ---- drive the real original client under Wine on the sandbox's own :77 display ----
cd "$HOME/.wine/drive_c/Games/CWClient"
WINEDEBUG=-all wine CWClient.exe -force-opengl > "$OUT/original_client.log" 2>&1 &
WINE=$!
echo "waiting for the original's window..."
for i in $(seq 60); do
  if xdotool search --name "Contract Wars" >/dev/null 2>&1; then break; fi
  sleep 1
done
WIN=$(xdotool search --name "Contract Wars" | head -1)
if [ -z "$WIN" ]; then echo "original client window never appeared"; kill $WINE $DED $BACK 2>/dev/null; exit 1; fi
# give the window time to finish mapping before any focus call (an early one crashed it: X_SetInputFocus BadMatch)
sleep 5
xdotool windowfocus --sync "$WIN" 2>/dev/null || true
sleep 1
shot "$OUT/original_premenu.png"

# autologins with the saved hash (HISTORY.md (PROGRESS_ARCHIVE)); poll with screenshots instead of one fixed guess
# (DXVK+Wine first boot is slow: a single 15s wait was still on the splash "LOADING GAME" spinner)
for t in 15 30 45 60 75 90 105 120; do
  sleep 15
  xdotool windowactivate --sync "$WIN" 2>/dev/null || xdotool windowfocus "$WIN" 2>/dev/null || true
  shot "$OUT/original_wait_${t}s.png"
done

# console: backquote opens it, type the connect command, held Return (original runs at 5-15 FPS under llvmpipe)
xdotool key --window "$WIN" grave
sleep 1
xdotool type --window "$WIN" --delay 80 "connect 127.0.0.1 $GPORT"
sleep 1
xdotool keydown --window "$WIN" Return; sleep 0.4; xdotool keyup --window "$WIN" Return
echo "sent: connect 127.0.0.1 $GPORT"
sleep 10
shot "$OUT/original_after_connect.png"

sleep 8
shot "$OUT/original_final.png"

kill $WINE 2>/dev/null || true; sleep 1; kill -9 $WINE 2>/dev/null || true
sleep 3
kill $DED 2>/dev/null || true; wait $DED 2>/dev/null || true
kill $BACK 2>/dev/null || true; wait $BACK 2>/dev/null || true
echo "---- our_dedicated.log tail ----"; tail -40 "$OUT/our_dedicated.log"
echo "---- original_client.log tail ----"; tail -40 "$OUT/original_client.log"
exit 0
