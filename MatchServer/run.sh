#!/bin/bash
# Runs one match server: headless (no window, no GPU). Settings: match.env, or the file given as $1.
# Uses the exported build (build/CWMatchServer.x86_64, see build.sh) when there is one, else the game project from source.
set -e
here=$(cd "$(dirname "$0")" && pwd)
cfg=${1:-$here/match.env}
[ -f "$cfg" ] || { echo "missing $cfg (copy match.env.example)" >&2; exit 1; }
set -a; . "$cfg"; set +a
: "${MAP:?}" "${PORT:?}" "${MAX_PLAYERS:?}" "${BACKEND:?}" "${ACCOUNT_EMAIL:?}"

game_args="--map=$MAP --port=$PORT --maxPlayers=$MAX_PLAYERS"
[ -n "$NAME" ] && game_args+=" --gameName=$NAME"
[ -n "$MODE" ] && game_args+=" --mode=$MODE"
[ -n "$PASSWORD" ] && game_args+=" --pass=$PASSWORD"
[ -n "$PUBLIC_IP" ] && game_args+=" --ip=$PUBLIC_IP"   # the address players are told (else the first non-loopback one, which may be a Docker/VPN interface)

args=(--cw-net "server=$BACKEND" --cw-dedicated --cw-game-args "$game_args")
case "${TRANSPORT:-enet}" in
  enet) ;;
  raknet) args+=(--cw-transport raknet) ;;
  *) echo "TRANSPORT must be enet or raknet" >&2; exit 1 ;;
esac
[ "$DEBUG" = 1 ] && args+=(--cw-debug)
# server-side bots (see match.env.example)
[ -n "$BOTS" ] && args+=(--cw-bot-quota "$BOTS")
[ -n "$BOT_DIFFICULTY" ] && args+=(--cw-bot-difficulty "$BOT_DIFFICULTY")
[ -n "$BOT_QUOTA_MODE" ] && args+=(--cw-bot-quota-mode "$BOT_QUOTA_MODE")
[ -n "$BOT_JOIN_AFTER_PLAYER" ] && args+=(--cw-bot-join-after-player "$BOT_JOIN_AFTER_PLAYER")
[ -n "$BOT_CHATTER" ] && args+=(--cw-bot-chatter "$BOT_CHATTER")
[ "$BOT_DEBUG" = 1 ] && args+=(--cw-bot-debug 1)

[ -n "$GAME_DIR" ] && export CW_CONVERTED_ROOT="$GAME_DIR/converted" CW_CDN_DIR="$GAME_DIR/cdn"
export CW_LOGIN_EMAIL="$ACCOUNT_EMAIL" CW_LOGIN_PASS="$ACCOUNT_PASS"

# 4 cores (REWRITE.md): the game's job threads (default 4, SERVER_THREADS to change). From source, the optimised
# GodotSharp copy of the editor binary (CW_Godot/play.sh: the installed editor loads an unoptimised GodotSharp); the
# exported build already has the optimised one.
# GC: workstation, concurrent (also over the exported build's server-GC runtimeconfig). Measured with 12 bots for ~5 min:
# server GC (4 heaps) collected rarely but each young collection paused the whole server 0.8-2 s on the ~2 GB heap;
# workstation GC pauses ~15 ms, ~70 times a minute, which fits inside the server's 50 ms frame (main thread ~20 ms busy).
export DOTNET_gcServer=${DOTNET_gcServer:-0} DOTNET_gcConcurrent=${DOTNET_gcConcurrent:-1}
[ -n "$SERVER_THREADS" ] && args+=(--cw-threads "$SERVER_THREADS")

bin="$here/build/CWMatchServer.x86_64"
if [ -x "$bin" ]; then exec "$bin" --headless -- "${args[@]}"
else
  godot=$("$here/../CW_Godot/godot_release_api.sh") || exit 1
  exec "$godot" --headless --path "$here/../CW_Godot" -- "${args[@]}"
fi
