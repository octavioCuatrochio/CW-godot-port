#!/bin/bash
# Play against server-side bots on this machine: starts MasterServer (the remaster's backend: the game's web API and
# /v1 on one port; create the account in the launcher with "start fresh") and one Rust match server with bots, both on
# loopback. Then pick "Local (bots)" in the launcher and join CW_Server.
#   ./local_bots.sh [map] [mode] [bots] [difficulty]
#   ./local_bots.sh interchange TeamElimination 8 hard
# Modes: Deathmatch (free-for-all), TeamElimination (team deathmatch), TargetDesignation, TacticalConquest.
# Ctrl+C stops both. Data (accounts/profiles of this local master) stays in MatchServer/local/.
set -e
here=$(cd "$(dirname "$0")" && pwd)
MAP=${1:-bay7}; MODE=${2:-Deathmatch}; BOTS=${3:-7}; DIFF=${4:-normal}
BPORT=18090
mkdir -p "$here/local/master"

# the recorded game data (CW_Godot/data/server/archive.jsonl); an exported client build keeps its own copy
root="$here/.."
if [ ! -f "$root/CW_Godot/data/server/archive.jsonl" ]; then
  alt=$(ls "$root"/CW_Godot/build/*/data/server/archive.jsonl 2>/dev/null | head -1)
  [ -n "$alt" ] || { echo "no recorded game data: CW_Godot/data/server/archive.jsonl" >&2; exit 1; }
  root="$here/local/root"; mkdir -p "$root/CW_Godot/data/server"
  ln -sf "$alt" "$root/CW_Godot/data/server/archive.jsonl"
fi

(cd "$here/../MasterServer" && dotnet build 2>&1 | grep -E ' error |Error\(s\)' | grep -v ' 0 Error' || true)
dotnet "$here/../MasterServer/bin/Debug/net10.0/CWMasterServer.dll" --port $BPORT --data "$here/local/master" --root "$root" > "$here/local/master.log" 2>&1 &
BACK=$!
trap 'kill $BACK 2>/dev/null' EXIT
until curl -s -o /dev/null http://127.0.0.1:$BPORT/v1/health; do sleep 1; kill -0 $BACK 2>/dev/null || { echo "master failed: $here/local/master.log"; exit 1; }; done
echo "master on 127.0.0.1:$BPORT"
[ -x "$here/build/cw-match-server" ] || [ -x "$here/../MatchServerRs/target/release/cw-match-server" ] || "$here/build.sh"

# the launcher entry (added once; the launcher's other servers are left alone)
cfg="$HOME/.local/share/godot/app_userdata/CW Recomp/launcher.json"
if [ -f "$cfg" ] && ! grep -q '"Local (bots)"' "$cfg"; then
  python3 - "$cfg" "$BPORT" <<'PY'
import json, sys
p, port = sys.argv[1], sys.argv[2]
d = json.load(open(p))
d.setdefault("servers", []).append({"name": "Local (bots)", "mode": "server", "address": f"127.0.0.1:{port}"})
json.dump(d, open(p, "w"), indent=2)
print('launcher: added the server "Local (bots)"')
PY
fi

cat > "$here/local/match.env" <<ENV
NAME=CW_Server
MAP=$MAP
MODE=$MODE
PORT=27015
MAX_PLAYERS=12
PUBLIC_IP=127.0.0.1
BACKEND=127.0.0.1:$BPORT
BOTS=$BOTS
BOT_DIFFICULTY=$DIFF
DEBUG=${DEBUG:-}
BOT_DEBUG=${DEBUG:-}
ENV
echo "match server: $MAP $MODE, $BOTS bots ($DIFF). In the launcher pick \"Local (bots)\", log in (or start fresh), join CW_Server."
"$here/run.sh" "$here/local/match.env"
