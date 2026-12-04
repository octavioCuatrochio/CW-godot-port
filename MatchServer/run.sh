#!/bin/bash
# Runs one match server: headless (no window, no GPU). Settings: match.env, or the file given as $1.
# The server is the Rust binary (MatchServerRs, `./build.sh`): build/cw-match-server when there is one, else
# MatchServerRs/target/release/cw-match-server. ENGINE=godot runs the Godot dedicated server instead (the oracle for
# development, and the legacy RakNet server): the exported build/CWMatchServer.x86_64, else the project from source.
set -e
here=$(cd "$(dirname "$0")" && pwd)
cfg=${1:-$here/match.env}
[ -f "$cfg" ] || { echo "missing $cfg (copy match.env.example)" >&2; exit 1; }
set -a; . "$cfg"; set +a
: "${MAP:?}" "${PORT:?}" "${MAX_PLAYERS:?}" "${BACKEND:?}"

game_args="--map=$MAP --port=$PORT --maxPlayers=$MAX_PLAYERS"
[ -n "$NAME" ] && game_args+=" --gameName=$NAME"
[ -n "$MODE" ] && game_args+=" --mode=$MODE"
[ -n "$PASSWORD" ] && game_args+=" --pass=$PASSWORD"
[ -n "$PUBLIC_IP" ] && game_args+=" --ip=$PUBLIC_IP"   # the address players are told (else the first non-loopback one, which may be a Docker/VPN interface)

args=(--cw-net "server=$BACKEND" --cw-dedicated --cw-game-args "$game_args")
[ "$DEBUG" = 1 ] && args+=(--cw-debug)
# server-side bots (see match.env.example)
[ -n "$BOTS" ] && args+=(--cw-bot-quota "$BOTS")
[ -n "$BOT_DIFFICULTY" ] && args+=(--cw-bot-difficulty "$BOT_DIFFICULTY")
[ -n "$BOT_QUOTA_MODE" ] && args+=(--cw-bot-quota-mode "$BOT_QUOTA_MODE")
[ -n "$BOT_JOIN_AFTER_PLAYER" ] && args+=(--cw-bot-join-after-player "$BOT_JOIN_AFTER_PLAYER")
[ -n "$BOT_CHATTER" ] && args+=(--cw-bot-chatter "$BOT_CHATTER")
[ "$BOT_DEBUG" = 1 ] && args+=(--cw-bot-debug 1)
[ -n "$SERVER_THREADS" ] && args+=(--cw-threads "$SERVER_THREADS")

[ -n "$GAME_DIR" ] && export CW_CONVERTED_ROOT="$GAME_DIR/converted" CW_CDN_DIR="$GAME_DIR/cdn"

if [ "${ENGINE:-rust}" != godot ]; then
  # official servers send X-Server-Key (MasterServer config.json officialServerKeys); without one the server is a
  # community server: listed, unranked, never saves profiles
  export CW_SERVER_KEY="${SERVER_KEY:-}"
  [ -n "$PERF" ] && args+=(--cw-perf "$PERF")   # a [perf] line every PERF seconds
  # baked navmeshes are reused from here (default ~/.cache/cw-match-server/navmesh; NAV_CACHE=off always bakes)
  [ -n "$NAV_CACHE" ] && args+=(--cw-nav-cache "$NAV_CACHE")
  bin="$here/build/cw-match-server"
  [ -x "$bin" ] || bin="$here/../MatchServerRs/target/release/cw-match-server"
  [ -x "$bin" ] || { echo "no Rust match server: run $here/build.sh" >&2; exit 1; }
  exec "$bin" "${args[@]}"
fi

# ---- the Godot dedicated server (ENGINE=godot)
: "${ACCOUNT_EMAIL:?ENGINE=godot logs in with ACCOUNT_EMAIL / ACCOUNT_PASS}"
case "${TRANSPORT:-enet}" in
  enet) ;;
  raknet) args+=(--cw-transport raknet) ;;
  *) echo "TRANSPORT must be enet or raknet" >&2; exit 1 ;;
esac
export CW_LOGIN_EMAIL="$ACCOUNT_EMAIL" CW_LOGIN_PASS="$ACCOUNT_PASS"
# GC: workstation, concurrent (also over the exported build's server-GC runtimeconfig). Measured with 12 bots for ~5 min:
# server GC (4 heaps) collected rarely but each young collection paused the whole server 0.8-2 s on the ~2 GB heap;
# workstation GC pauses ~15 ms, ~70 times a minute, which fits inside the server's 50 ms frame (main thread ~20 ms busy).
export DOTNET_gcServer=${DOTNET_gcServer:-0} DOTNET_gcConcurrent=${DOTNET_gcConcurrent:-1}
bin="$here/build/CWMatchServer.x86_64"
if [ -x "$bin" ]; then exec "$bin" --headless -- "${args[@]}"
else
  godot=$("$here/../CW_Godot/godot_release_api.sh") || exit 1
  exec "$godot" --headless --path "$here/../CW_Godot" -- "${args[@]}"
fi
