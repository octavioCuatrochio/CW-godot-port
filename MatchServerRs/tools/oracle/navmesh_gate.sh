#!/bin/bash
# Phase 12 gate: the bot navmesh baked by the Rust server equals the Godot server's (the oracle), per map.
#   tools/oracle/navmesh_gate.sh <outdir> <map>[:<mode>]...   (mode: one the map has, default Deathmatch)
# Both read the launcher's converted install (CW_CONVERTED_ROOT, default ~/Games/Contract Wars/converted): the Godot
# server then loads the level from it instead of downloading the original bundle.
# Godot: LegacyBackend on loopback (BPORT, a local account) + the dedicated server headless with one bot and
# --cw-oracle-dump, until navmesh_<map>.txt appears (Oracle.NavMesh). Rust: the navmesh_dump example (same bake path as
# the server). Then compares the two files (cw-nav/src/dump.rs format: f32 bits, polygons, FNV hash).
OUT=${1:?outdir}; shift; MAPS=("$@"); [ ${#MAPS[@]} -gt 0 ] || MAPS=(bay7)
BPORT=${BPORT:-18091}; GPORT=${GPORT:-27016}; WAIT=${WAIT:-240}
HERE=$(cd "$(dirname "$0")/../.." && pwd); CW=$(cd "$HERE/.." && pwd)
mkdir -p "$OUT/godot" "$OUT/rust" "$OUT/backend"
ARCH=${ARCHIVE:-$(ls "$CW/CW_Godot/data/server/archive.jsonl" "$CW/CW_Godot/build/linux/data/server/archive.jsonl" 2>/dev/null | head -1)}
[ -n "$ARCH" ] || { echo "no archive.jsonl (set ARCHIVE=...)"; exit 1; }
mkdir -p "$OUT/root/CW_Godot/data/server" && ln -sf "$ARCH" "$OUT/root/CW_Godot/data/server/archive.jsonl"
(cd "$CW/LegacyBackend" && exec dotnet bin/Debug/net10.0/CWServer.dll --port $BPORT --root "$OUT/root" --data "$OUT/backend" > "$OUT/backend.log" 2>&1) &
BACK=$!; SRV=; trap 'kill $BACK $SRV 2>/dev/null' EXIT
until curl -s -o /dev/null http://127.0.0.1:$BPORT/; do sleep 1; kill -0 $BACK 2>/dev/null || { cat "$OUT/backend.log"; exit 1; }; done
(cd "$HERE" && cargo build --release -q -p cw-game --example navmesh_dump 2>"$OUT/cargo.log") || { cat "$OUT/cargo.log"; exit 1; }
godot=$("$CW/CW_Godot/godot_release_api.sh") || exit 1
export CW_CONVERTED_ROOT=${CW_CONVERTED_ROOT:-$HOME/Games/Contract Wars/converted}
fail=0
for spec in "${MAPS[@]}"; do
  map=${spec%%:*}; mode=Deathmatch; [ "$spec" != "$map" ] && mode=${spec#*:}
  "$HERE/target/release/examples/navmesh_dump" "$OUT/rust" "$map" > "$OUT/rust_$map.log" 2>&1
  rm -f "$OUT/godot/navmesh_$map.txt"
  CW_LOGIN_EMAIL=matchserver@local CW_LOGIN_PASS=local DOTNET_gcServer=0 \
    "$godot" --headless --path "$CW/CW_Godot" -- --cw-net server=127.0.0.1:$BPORT --cw-dedicated \
    --cw-game-args "--map=$map --port=$GPORT --maxPlayers=4 --mode=$mode --gameName=NavGate" \
    --cw-bot-quota 1 --cw-bot-join-after-player 0 --cw-oracle-dump "$OUT/godot" > "$OUT/godot_$map.log" 2>&1 &
  SRV=$!
  for i in $(seq $WAIT); do
    [ -s "$OUT/godot/navmesh_$map.txt" ] && break; kill -0 $SRV 2>/dev/null || break
    # the oracle can't host the map: its level bundle isn't in the offline archive
    grep -q "no recorded response for .*Levels/$map.unity3d" "$OUT/godot_$map.log" 2>/dev/null && break
    sleep 1
  done
  sleep 1; kill $SRV 2>/dev/null; wait $SRV 2>/dev/null; SRV=
  g="$OUT/godot/navmesh_$map.txt"; r="$OUT/rust/navmesh_$map.txt"
  if [ ! -s "$g" ] || [ ! -s "$r" ]; then echo "$map: MISSING (godot $(test -s "$g" && echo ok || echo none), rust $(test -s "$r" && echo ok || echo none))"; fail=1; continue; fi
  # compare everything but the decimal columns (C# "R" and Rust print the same floats differently; the bits are compared)
  if cmp -s <(awk '{ if ($1=="v") print $1,$2,$3,$4,$5; else print }' "$g") <(awk '{ if ($1=="v") print $1,$2,$3,$4,$5; else print }' "$r"); then
    echo "$map: EQUAL ($(grep -m1 '^polygons' "$r"), $(tail -1 "$r"))"
  else
    echo "$map: DIFFERENT godot [$(grep -m1 '^vertices' "$g"), $(grep -m1 '^polygons' "$g"), $(tail -1 "$g")] rust [$(grep -m1 '^vertices' "$r"), $(grep -m1 '^polygons' "$r"), $(tail -1 "$r")]"
    fail=1
  fi
done
exit $fail
