#!/bin/bash
# Starts the Godot match server app on an Android device over ADB (the Android app build of the game: README.md, Android;
# the oracle path, ENGINE=godot). The Rust server: android_run.sh.
#   ./android_run_godot.sh [env file] [adb serial]       defaults: android.env, the only connected device
#   ./android_run_godot.sh --stop [adb serial]
# Same settings as match.env (match.env.example); BACKEND is as the device sees it (127.0.0.1:8080 = the master server
# on the same device, MasterServer/android_deploy.sh). On the device, in the app's own folder
# /sdcard/Android/data/org.cwremaster.matchserver/files:
#   CWMatchServer.pck      the game's resources (too big for an APK: loaded with --main-pack)
#   game/converted, game/cdn   the converted game data (as the launcher installs it)
#   server/                archive.jsonl + profile_local.json (the recorded web API data, CW_Godot/data/server)
#   server.args            written here on every start: the server's switches, account and paths (one per line)
# The game runs as an Android app: it must stay in the foreground (no screensaver/sleep on the device).
set -e
here=$(cd "$(dirname "$0")" && pwd)
pkg=org.cwremaster.matchserver
dev=/storage/emulated/0/Android/data/$pkg/files   # as the app sees it (/sdcard links here)
if [ "$1" = --stop ]; then serial=$2; else cfg=${1:-$here/android.env}; serial=$2; fi
adb() { if [ -n "$serial" ]; then command adb -s "$serial" "$@"; else command adb "$@"; fi; }
if [ "$1" = --stop ]; then adb shell am force-stop $pkg; echo "stopped"; exit 0; fi

[ -f "$cfg" ] || { echo "missing $cfg (see match.env.example)" >&2; exit 1; }
set -a; . "$cfg"; set +a
: "${MAP:?}" "${PORT:?}" "${MAX_PLAYERS:?}" "${BACKEND:?}" "${ACCOUNT_EMAIL:?}"

game_args="--map=$MAP --port=$PORT --maxPlayers=$MAX_PLAYERS"
[ -n "$NAME" ] && game_args+=" --gameName=$NAME"
[ -n "$MODE" ] && game_args+=" --mode=$MODE"
[ -n "$PASSWORD" ] && game_args+=" --pass=$PASSWORD"
[ -n "$PUBLIC_IP" ] && game_args+=" --ip=$PUBLIC_IP"

# the game's switches, one per line in server.args (the APK starts with `--cw-args-file <folder>/server.args` built in:
# Android doesn't pass launch arguments on to Godot). The account and paths are --cw-env lines in the same file, which
# stays in the app's folder (the command line itself would be printed to the device log).
params=(--cw-net "server=$BACKEND" --cw-dedicated --cw-game-args "$game_args"
	--cw-env "CW_LOGIN_EMAIL=$ACCOUNT_EMAIL" --cw-env "CW_LOGIN_PASS=$ACCOUNT_PASS"
	--cw-env "CW_CONVERTED_ROOT=$dev/game/converted" --cw-env "CW_CDN_DIR=$dev/game/cdn" --cw-env "CW_ARCHIVE_DIR=$dev/server")
[ "${TRANSPORT:-enet}" = raknet ] && params+=(--cw-transport raknet)
[ "$DEBUG" = 1 ] && params+=(--cw-debug)
[ -n "$BOTS" ] && params+=(--cw-bot-quota "$BOTS")
[ -n "$BOT_DIFFICULTY" ] && params+=(--cw-bot-difficulty "$BOT_DIFFICULTY")
[ -n "$BOT_QUOTA_MODE" ] && params+=(--cw-bot-quota-mode "$BOT_QUOTA_MODE")
[ -n "$BOT_JOIN_AFTER_PLAYER" ] && params+=(--cw-bot-join-after-player "$BOT_JOIN_AFTER_PLAYER")
[ -n "$BOT_CHATTER" ] && params+=(--cw-bot-chatter "$BOT_CHATTER")
[ "$BOT_DEBUG" = 1 ] && params+=(--cw-bot-debug 1)
[ -n "$SERVER_THREADS" ] && params+=(--cw-threads "$SERVER_THREADS")

# written through stdin. Not `adb push`: into an app's Android/data folder it fails ("remote fchown failed")
printf '%s\n' "${params[@]}" | adb shell "cat > $dev/server.args"
adb shell "rm -f $dev/server.env"
adb shell am force-stop $pkg
adb shell am start -n $pkg/com.godot.game.GodotAppLauncher >/dev/null
echo "started $NAME ($MAP, UDP $PORT) on the device; log: adb logcat -s godot"
