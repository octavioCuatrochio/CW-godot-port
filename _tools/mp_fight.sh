#!/bin/bash
# Two-player fight test: server/ backend + dedicated Deathmatch server (match ends at --cw-match-points kills) + two
# clients (alice aims at and shoots bob via --cw-aimfire). Nothing rendered (software GL is too slow), all loopback/Xvfb.
#   _tools/mp_fight.sh [map] [outdir]      -> $OUT/{backend,ded,alice,bob}.log, data/profiles/<uid>.json
MAP=${1:-bay7}; OUT=${2:-/tmp/cw_fight}; BPORT=18090; GPORT=27015
mkdir -p "$OUT/data"; cd ~/Desktop/CW
for i in $(seq 30); do ss -ltn | grep -q ":$BPORT \|:$GPORT " || break; sleep 2; done
(cd server && exec timeout 320 dotnet bin/Debug/net10.0/CWServer.dll --port $BPORT --data "$OUT/data" > "$OUT/backend.log" 2>&1) &
BACK=$!; trap 'kill $BACK $DED 2>/dev/null' EXIT
until curl -s -o /dev/null http://127.0.0.1:$BPORT/; do sleep 1; done
G=(godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768 --max-fps 60 --)
cd CW_Godot
CW_NETLOG=1 CW_LOGIN_EMAIL=dedicated@lan timeout 300 xvfb-run -a -s "-screen 0 1366x768x24" "${G[@]}" --cw-debug --cw-net server=127.0.0.1:$BPORT \
  --cw-dedicated --cw-render-from 100000s --cw-match-points 1 --cw-game-args "--map=$MAP --port=$GPORT --maxPlayers=8 --mode=Deathmatch" \
  --cw-click "@Login+1.5:732,439" > "$OUT/ded.log" 2>&1 &
DED=$!
until grep -q "server listening" "$OUT/ded.log" 2>/dev/null; do sleep 1; kill -0 $DED 2>/dev/null || exit 1; done
client() {   # name, extra switches...
  local name=$1; shift
  CW_NETLOG=1 CW_LOGIN_EMAIL=$name@lan timeout 220 xvfb-run -a -s "-screen 0 1366x768x24" "${G[@]}" --cw-debug --cw-net server=127.0.0.1:$BPORT \
    --cw-render-from 100000s --cw-game-args "--connect --ip=127.0.0.1 --port=$GPORT" --cw-click "@Login+1.5:732,439" \
    --cw-click "@LoadProfile Finished+3:698,503" --cw-click "@LoadLevel loaded all content+6:1003,616" --cw-click "@LoadLevel loaded all content+8:1003,616" \
    --cw-click "@LoadLevel loaded all content+11:683,300" --cw-click "@LoadLevel loaded all content+13:683,300" --cw-click "@LoadLevel loaded all content+16:585,551" \
    --cw-click "@rpc RoundStartFromServer+2:683,300" --cw-click "@rpc RoundStartFromServer+4:683,300" --cw-click "@rpc RoundStartFromServer+6:683,300" \
    --cw-quit "@rpc MatchEndFromServer+4" "$@" > "$OUT/$name.log" 2>&1
}
client bob & BOB=$!
client alice --cw-aimfire "@rpc SpawnFromServer+2"
wait $BOB
sleep 3; kill $DED 2>/dev/null; wait $DED 2>/dev/null
