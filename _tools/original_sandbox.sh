#!/bin/sh
# Runs a command (default: the ORIGINAL Contract Wars client under Wine) in a private user+mount+network namespace:
#   only loopback, gw-01/cdn-01.contractwarsgame.com -> 127.0.0.1 (private /etc/hosts, files-only nsswitch),
#   _tools/replay_server.py answering on port 80, display = a private Xvfb. Nothing can reach the live servers.
#   _tools/original_sandbox.sh [--moder] [-- command args...]      log: $CW_SANDBOX_LOG (default /tmp/claude-1000/cw_sandbox)
# Inside, `$CW_SHOT <file.png>` takes a screenshot of the Xvfb screen.
set -e
CW=$HOME/Desktop/CW
OUT=${CW_SANDBOX_LOG:-/tmp/claude-1000/cw_sandbox}; mkdir -p "$OUT"
MODER=""; if [ "$1" = "--moder" ]; then MODER="--moder"; shift; fi
[ "$1" = "--" ] && shift
printf "127.0.0.1 localhost $(hostname)\n127.0.0.1 gw-01.contractwarsgame.com cdn-01.contractwarsgame.com\n" > "$OUT/hosts"
sed 's/^hosts:.*/hosts: files/' /etc/nsswitch.conf > "$OUT/nsswitch.conf"
exec unshare -r -m -n sh -c '
  set -e
  ip link set lo up
  mount --bind "$0/hosts" /etc/hosts
  mount --bind "$0/nsswitch.conf" /etc/nsswitch.conf
  python3 -I "$1/_tools/replay_server.py" $2 --port 80 2> "$0/replay.log" &
  Xvfb :77 -screen 0 1024x768x24 -nolisten tcp > "$0/xvfb.log" 2>&1 &
  sleep 2
  export DISPLAY=:77
  shift 2
  if [ $# -eq 0 ]; then cd "$HOME/.wine/drive_c/Games/CWClient"; exec wine CWClient.exe -force-opengl; fi
  exec "$@"
' "$OUT" "$CW" "$MODER" "$@"
