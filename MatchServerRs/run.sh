#!/bin/bash
# Runs one match server: headless (no window, no GPU). Settings: match.env, or the file given as $1.
# The server is build/cw-match-server (`./build.sh`) when there is one, else target/release/cw-match-server.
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

[ -n "$GAME_DIR" ] && export CW_CONVERTED_ROOT="$GAME_DIR/converted" CW_CDN_DIR="$GAME_DIR/cdn"

# official servers send X-Server-Key (MasterServerRs data/config.json officialServerKeys); without one the server is a
# community server: listed, unranked, never saves profiles
export CW_SERVER_KEY="${SERVER_KEY:-}"
[ -n "$PERF" ] && args+=(--cw-perf "$PERF")   # a [perf] line every PERF seconds
# baked navmeshes are reused from here (default ~/.cache/cw-match-server/navmesh; NAV_CACHE=off always bakes)
[ -n "$NAV_CACHE" ] && args+=(--cw-nav-cache "$NAV_CACHE")
# log files: LOG_DIR/match-<port>-YYYY-MM-DD.log (default logs/ here; LOG_DIR=off = the terminal only)
args+=(--cw-log-dir "${LOG_DIR:-$here/logs}" --cw-log-keep-days "${LOG_KEEP_DAYS:-30}")
bin="$here/build/cw-match-server"
[ -x "$bin" ] || bin="$here/target/release/cw-match-server"
[ -x "$bin" ] || { echo "no match server binary: run $here/build.sh" >&2; exit 1; }
exec "$bin" "${args[@]}"
