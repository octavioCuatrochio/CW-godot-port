#!/bin/bash
# Phase 2 gate: the real client (CW_Godot under Xvfb, opengl3) connects over loopback to the Rust stub server (ENet +
# SceneMultiplayer + MsgWelcome only). Modelled on _tools/mp_test.sh; only the dedicated Godot instance is replaced.
# Nothing on the desktop, nothing to the internet (LegacyBackend on loopback).
#   tools/live/stub_gate.sh [outdir] [seconds the client stays]
OUT=${1:-/tmp/cw_stub}; STAY=${2:-60}; BPORT=18090; GPORT=27015
HERE=$(cd "$(dirname "$0")/../.." && pwd); CW=$(cd "$HERE/.." && pwd)
mkdir -p "$OUT/data"
# LegacyBackend reads the recorded API answers (private archive.jsonl, local only) from <root>/CW_Godot/data/server/; use a
# throwaway root that links to whichever copy exists, so the repo tree is not touched.
ARCH=${ARCHIVE:-$(ls "$CW/CW_Godot/data/server/archive.jsonl" "$CW/CW_Godot/build/linux/data/server/archive.jsonl" 2>/dev/null | head -1)}
[ -n "$ARCH" ] || { echo "no archive.jsonl (set ARCHIVE=...)"; exit 1; }
mkdir -p "$OUT/root/CW_Godot/data/server" && ln -sf "$ARCH" "$OUT/root/CW_Godot/data/server/archive.jsonl"
for i in $(seq 30); do ss -ltn | grep -q ":$BPORT " || break; sleep 2; done
(cd "$CW/LegacyBackend" && exec timeout $((STAY+120)) dotnet bin/Debug/net10.0/CWServer.dll --port $BPORT --root "$OUT/root" --data "$OUT/data" > "$OUT/backend.log" 2>&1) &
BACK=$!; trap 'kill $BACK $SRV 2>/dev/null' EXIT
until curl -s -o /dev/null http://127.0.0.1:$BPORT/; do sleep 1; done
"$HERE/target/release/cw-match-server" --cw-dedicated --cw-enet-stub --cw-run-frames $((STAY+90)) --cw-game-args "--map=bay7 --port=$GPORT --maxPlayers=8" > "$OUT/stub.log" 2>&1 &
SRV=$!
until grep -q "server listening" "$OUT/stub.log" 2>/dev/null; do sleep 0.2; kill -0 $SRV 2>/dev/null || { cat "$OUT/stub.log"; exit 1; }; done
G=(godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768 --max-fps 60 --)
cd "$CW/CW_Godot"
CW_NETLOG=1 CW_LOGIN_EMAIL=alice@lan timeout $((STAY+60)) xvfb-run -a -s "-screen 0 1366x768x24" "${G[@]}" --cw-debug --cw-net server=127.0.0.1:$BPORT \
  --cw-game-args "--connect --ip=127.0.0.1 --port=$GPORT" --cw-click "@Login+1.5:732,439" --cw-quit ${STAY}s > "$OUT/cli.log" 2>&1
echo "client exit $?"
echo "--- stub log"; cat "$OUT/stub.log"
echo "--- client [net] lines"; grep -E "\[net|OnConnected|connect" "$OUT/cli.log" | head -40
