#!/bin/bash
# Offline multiplayer test: LegacyBackend/ backend + a dedicated match server + one client, each its own account, all on
# loopback, under Xvfb (nothing on the desktop, nothing to the internet). Logs/screens -> $OUT.
#   _tools/mp_test.sh [map] [outdir]     (CW_EXTRA="--cw-transport raknet": extra switches for both instances)
MAP=${1:-bay7}; OUT=${2:-/tmp/cw_mp}; BPORT=18090; GPORT=27015
mkdir -p "$OUT/data"; cd ~/Desktop/CW
# a backend from an earlier run still on the port would make this one fail to bind
for i in $(seq 30); do ss -ltn | grep -q ":$BPORT " || break; sleep 2; done
(cd LegacyBackend && exec timeout 250 dotnet bin/Debug/net10.0/CWServer.dll --port $BPORT --data "$OUT/data" > "$OUT/backend.log" 2>&1) &
BACK=$!; trap 'kill $BACK 2>/dev/null' EXIT
until curl -s -o /dev/null http://127.0.0.1:$BPORT/; do sleep 1; done
G=(godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768 --max-fps 60 --)
cd CW_Godot
CW_NETLOG=1 CW_LOGIN_EMAIL=dedicated@lan timeout 240 xvfb-run -a -s "-screen 0 1366x768x24" "${G[@]}" --cw-debug --cw-net server=127.0.0.1:$BPORT ${CW_EXTRA:-} \
  --cw-dedicated --cw-render-from 100000s --cw-game-args "--map=$MAP --port=$GPORT --maxPlayers=8" --cw-click "@Login+1.5:732,439" --cw-quit 230s > "$OUT/ded.log" 2>&1 &
DED=$!
until grep -q "server listening" "$OUT/ded.log" 2>/dev/null; do sleep 1; kill -0 $DED 2>/dev/null || exit 1; done
CW_NETLOG=1 CW_LOGIN_EMAIL=alice@lan timeout 120 xvfb-run -a -s "-screen 0 1366x768x24" "${G[@]}" --cw-debug --cw-net server=127.0.0.1:$BPORT ${CW_EXTRA:-} \
  --cw-render-from "@rpc SpawnFromServer+1" --cw-game-args "--connect --ip=127.0.0.1 --port=$GPORT" --cw-click "@Login+1.5:732,439" \
  --cw-click "@LoadProfile Finished+3:698,503" --cw-click "@LoadLevel loaded all content+6:1003,616" --cw-click "@LoadLevel loaded all content+8:1003,616" \
  --cw-click "@LoadLevel loaded all content+11:683,300" --cw-click "@LoadLevel loaded all content+13:683,300" --cw-click "@LoadLevel loaded all content+16:585,551" \
  --cw-click "@rpc RoundStartFromServer+2:683,300" --cw-click "@rpc RoundStartFromServer+4:683,300" --cw-click "@rpc RoundStartFromServer+6:683,300" \
  --cw-shot "@rpc SpawnFromServer+3:$OUT/client.png" --cw-quit "@rpc SpawnFromServer+5" > "$OUT/cli.log" 2>&1
echo "client exit $?"
# the match server saves the leaving player (idsave), then stop it
sleep 6; kill $DED 2>/dev/null; wait $DED 2>/dev/null
