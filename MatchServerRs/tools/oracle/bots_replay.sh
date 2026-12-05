#!/bin/bash
# Phase 12 gate (seeded bots_N): the same bot match on the Godot server (the oracle) and on MatchServerRs, both with the
# virtual clock (--cw-oracle-clock: 50 ms frames, no pacing, synchronous bake and path answers on the next bot tick) and
# the same --cw-bot-seed, then tools/oracle/state_diff.py on their state.jsonl.
#   tools/oracle/bots_replay.sh <outdir> [map=bay7] [mode=Deathmatch] [bots=4] [seed=1] [ticks=1200]
# Backends on loopback: LegacyBackend (the Godot server logs in with a local account) and MasterServerRs (/v1, Rust).
# No human joins: the bots play alone (--cw-bot-join-after-player 0). TICKS counts state lines with players.
OUT=${1:?outdir}; MAP=${2:-bay7}; MODE=${3:-Deathmatch}; BOTS=${4:-4}; SEED=${5:-1}; TICKS=${6:-1200}
LPORT=${LPORT:-18092}; MPORT=${MPORT:-18093}; GPORT=${GPORT:-27017}; RPORT=${RPORT:-27018}; WAIT=${WAIT:-900}
HERE=$(cd "$(dirname "$0")/../.." && pwd); CW=$(cd "$HERE/.." && pwd)
# REUSE_ORACLE=1: keep the oracle run already in <outdir>/godot and only run the Rust server again
if [ "${REUSE_ORACLE:-0}" = 1 ]; then rm -rf "$OUT/rust"; else rm -rf "$OUT/godot" "$OUT/rust"; fi; mkdir -p "$OUT/godot" "$OUT/rust" "$OUT/legacy" "$OUT/master"
ARCH=${ARCHIVE:-$(ls "$CW/CW_Godot/data/server/archive.jsonl" "$CW/CW_Godot/build/linux/data/server/archive.jsonl" 2>/dev/null | head -1)}
[ -n "$ARCH" ] || { echo "no archive.jsonl (set ARCHIVE=...)"; exit 1; }
mkdir -p "$OUT/root/CW_Godot/data/server" && ln -sf "$ARCH" "$OUT/root/CW_Godot/data/server/archive.jsonl"
PIDS=(); trap 'kill ${PIDS[*]} 2>/dev/null' EXIT
(cd "$CW/LegacyBackend" && exec dotnet bin/Debug/net10.0/CWServer.dll --port $LPORT --root "$OUT/root" --data "$OUT/legacy" > "$OUT/legacy.log" 2>&1) & PIDS+=($!)
(cd "$CW/MasterServerRs" && cargo build --release -q && exec target/release/cw-master-server --port $MPORT --root "$OUT/root" --data "$OUT/master" > "$OUT/master.log" 2>&1) & PIDS+=($!)
for p in $LPORT $MPORT; do until curl -s -o /dev/null http://127.0.0.1:$p/; do sleep 0.5; done; done
(cd "$HERE" && cargo build --release -q -p cw-server 2>"$OUT/cargo.log") || { cat "$OUT/cargo.log"; exit 1; }
godot=$("$CW/CW_Godot/godot_release_api.sh") || exit 1
# both servers read the launcher's converted install (the Godot one then loads the level from it, not the bundle)
export CW_CONVERTED_ROOT=${CW_CONVERTED_ROOT:-$HOME/Games/Contract Wars/converted}
# the same virtual UTC base on both (HtmlLayer.serverUtc = base + whole virtual seconds); kept in <outdir> for REUSE_ORACLE
[ "${REUSE_ORACLE:-0}" = 1 ] && [ -s "$OUT/utc" ] || date +%s > "$OUT/utc"
BOTARGS=(--cw-bot-quota "$BOTS" --cw-bot-join-after-player 0 --cw-bot-seed "$SEED" --cw-oracle-clock --cw-oracle-utc "$(cat "$OUT/utc")")
# EXTRA="--cw-bot-debug 1 ...": more switches for both servers
read -r -a EXTRA_ARR <<< "${EXTRA:-}"; BOTARGS+=("${EXTRA_ARR[@]}")
GAME="--port=PORT --maxPlayers=$((BOTS + 2)) --map=$MAP --mode=$MODE --gameName=BotsReplay"
lines() { local n; n=$(grep -c '"players":\[{' "$1" 2>/dev/null); echo "${n:-0}"; }
# run one server until its state.jsonl has TICKS lines with players (or it exits, or WAIT seconds)
run() {
  local pid=$1 f=$2
  for i in $(seq $WAIT); do [ "$(lines "$f")" -ge "$TICKS" ] && break; kill -0 $pid 2>/dev/null || break; sleep 1; done
  kill $pid 2>/dev/null; wait $pid 2>/dev/null
}
# 1. the oracle
if [ "${REUSE_ORACLE:-0}" != 1 ]; then
CW_LOGIN_EMAIL=matchserver@local CW_LOGIN_PASS=local DOTNET_gcServer=0 \
  "$godot" --headless --fixed-fps 20 --path "$CW/CW_Godot" -- --cw-net server=127.0.0.1:$LPORT --cw-dedicated \
  --cw-game-args "${GAME/PORT/$GPORT}" "${BOTARGS[@]}" --cw-oracle-dump "$OUT/godot" > "$OUT/godot.log" 2>&1 & GP=$!; PIDS+=($GP)
run $GP "$OUT/godot/state.jsonl"
fi
# 2. Rust, its match started in the frame the oracle's started in (same accumulated game time)
GF=$(head -1 "$OUT/godot/state.jsonl" | python3 -c 'import json,sys; print(json.loads(sys.stdin.readline())["frame"])') || { echo "the oracle wrote no state"; exit 1; }
echo "oracle match frame $GF"
"$HERE/target/release/cw-match-server" --cw-net server=127.0.0.1:$MPORT --cw-dedicated \
  --cw-game-args "${GAME/PORT/$RPORT}" "${BOTARGS[@]}" --cw-oracle-game-frame "$GF" --cw-oracle-dump "$OUT/rust" > "$OUT/rust.log" 2>&1 & RP=$!; PIDS+=($RP)
run $RP "$OUT/rust/state.jsonl"
echo "godot: $(lines "$OUT/godot/state.jsonl") lines with players; rust: $(lines "$OUT/rust/state.jsonl")"
python3 "$HERE/tools/oracle/state_diff.py" "$OUT/godot/state.jsonl" "$OUT/rust/state.jsonl" ${DIFFARGS:-}
