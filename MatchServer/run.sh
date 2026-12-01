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

args=(--cw-net "server=$BACKEND" --cw-dedicated --cw-game-args "$game_args")
case "${TRANSPORT:-enet}" in
  enet) ;;
  raknet) args+=(--cw-transport raknet) ;;
  *) echo "TRANSPORT must be enet or raknet" >&2; exit 1 ;;
esac
[ "$DEBUG" = 1 ] && args+=(--cw-debug)

[ -n "$GAME_DIR" ] && export CW_CONVERTED_ROOT="$GAME_DIR/converted" CW_CDN_DIR="$GAME_DIR/cdn"
export CW_LOGIN_EMAIL="$ACCOUNT_EMAIL" CW_LOGIN_PASS="$ACCOUNT_PASS"

bin="$here/build/CWMatchServer.x86_64"
if [ -x "$bin" ]; then exec "$bin" --headless -- "${args[@]}"
else exec "${GODOT:-godot-mono}" --headless --path "$here/../CW_Godot" -- "${args[@]}"
fi
