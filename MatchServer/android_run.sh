#!/bin/bash
# Starts the Rust match server on an Android device over ADB, as a plain binary in /data/local/tmp/cwmatch (no app, no
# root; the same place MasterServer/android_deploy.sh uses for the master).
#   ./android_run.sh [env file] [adb serial]       defaults: android.env, the only connected device
#   ./android_run.sh --stop [adb serial]
# Build first: ./build.sh android (build/android/cw-match-server). Same settings as match.env (match.env.example);
# BACKEND is as the device sees it (127.0.0.1:8080 = the master server on the same device).
# The device needs the converted game data: DEVICE_CONVERTED (default /data/local/tmp/cwmatch/converted), e.g.
#   adb push "<GAME_DIR>/converted" /data/local/tmp/cwmatch/
# (the Rust server reads only converted/: no .pck, no .NET, no Godot). Log: /data/local/tmp/cwmatch/server.log.
set -e
here=$(cd "$(dirname "$0")" && pwd)
dir=/data/local/tmp/cwmatch
if [ "$1" = --stop ]; then serial=$2; else cfg=${1:-$here/android.env}; serial=$2; fi
adb() { if [ -n "$serial" ]; then command adb -s "$serial" "$@"; else command adb "$@"; fi; }
if [ "$1" = --stop ]; then adb shell "pkill -INT -f $dir/cw-match-server || true"; echo "stopped"; exit 0; fi

[ -f "$cfg" ] || { echo "missing $cfg (see match.env.example)" >&2; exit 1; }
set -a; . "$cfg"; set +a
: "${MAP:?}" "${PORT:?}" "${MAX_PLAYERS:?}" "${BACKEND:?}"
bin="$here/build/android/cw-match-server"
[ -f "$bin" ] || { echo "missing $bin: ./build.sh android" >&2; exit 1; }
conv=${DEVICE_CONVERTED:-$dir/converted}

game_args="--map=$MAP --port=$PORT --maxPlayers=$MAX_PLAYERS"
[ -n "$NAME" ] && game_args+=" --gameName=$NAME"
[ -n "$MODE" ] && game_args+=" --mode=$MODE"
[ -n "$PASSWORD" ] && game_args+=" --pass=$PASSWORD"
[ -n "$PUBLIC_IP" ] && game_args+=" --ip=$PUBLIC_IP"
params=(--cw-net "server=$BACKEND" --cw-dedicated --cw-game-args "$game_args")
[ "$DEBUG" = 1 ] && params+=(--cw-debug)
[ -n "$BOTS" ] && params+=(--cw-bot-quota "$BOTS")
[ -n "$BOT_DIFFICULTY" ] && params+=(--cw-bot-difficulty "$BOT_DIFFICULTY")
[ -n "$BOT_QUOTA_MODE" ] && params+=(--cw-bot-quota-mode "$BOT_QUOTA_MODE")
[ -n "$BOT_JOIN_AFTER_PLAYER" ] && params+=(--cw-bot-join-after-player "$BOT_JOIN_AFTER_PLAYER")
[ -n "$BOT_CHATTER" ] && params+=(--cw-bot-chatter "$BOT_CHATTER")
[ "$BOT_DEBUG" = 1 ] && params+=(--cw-bot-debug 1)
[ -n "$PERF" ] && params+=(--cw-perf "$PERF")
# no $HOME on the device: baked navmeshes are kept next to the binary
params+=(--cw-nav-cache "${NAV_CACHE:-$dir/navcache}")

adb shell "mkdir -p $dir"
adb push "$bin" "$dir/cw-match-server" >/dev/null
# the switches, one per line (--cw-args-file), and the key in the start script (mode 700), both written through stdin
# so neither shows on a command line
printf '%s\n' "${params[@]}" | adb shell "cat > $dir/server.args"
printf '#!/system/bin/sh\ncd %s\nexport CW_CONVERTED_ROOT=%s CW_SERVER_KEY=%s\nexec ./cw-match-server --cw-args-file %s/server.args\n' \
  "$dir" "$conv" "${SERVER_KEY:-}" "$dir" | adb shell "cat > $dir/start.sh; chmod 700 $dir/start.sh $dir/cw-match-server"
adb shell "pkill -INT -f $dir/cw-match-server || true"
adb shell "cd $dir && nohup ./start.sh > server.log 2>&1 &"
echo "started $NAME ($MAP, UDP $PORT) on the device; log: adb shell tail -f $dir/server.log"
