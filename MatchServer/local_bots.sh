#!/bin/bash
# Play against server-side bots on this machine: starts LegacyBackend (offline backend: accounts are created on first
# login) and one match server with bots, both on loopback. Then pick "Local (bots)" in the launcher and join CW_Server.
#   ./local_bots.sh [map] [mode] [bots] [difficulty]
#   ./local_bots.sh interchange TeamElimination 8 hard
# Modes: Deathmatch (free-for-all), TeamElimination (team deathmatch), TargetDesignation, TacticalConquest.
# Ctrl+C stops both. Data (accounts/profiles of this local backend) stays in MatchServer/local/.
set -e
here=$(cd "$(dirname "$0")" && pwd)
MAP=${1:-bay7}; MODE=${2:-Deathmatch}; BOTS=${3:-7}; DIFF=${4:-normal}
BPORT=18090
mkdir -p "$here/local/backend"

(cd "$here/../LegacyBackend" && dotnet build 2>&1 | grep -E ' error |Error\(s\)' | grep -v ' 0 Error' || true)
dotnet "$here/../LegacyBackend/bin/Debug/net10.0/CWServer.dll" --port $BPORT --data "$here/local/backend" > "$here/local/backend.log" 2>&1 &
BACK=$!
trap 'kill $BACK 2>/dev/null' EXIT
until curl -s -o /dev/null http://127.0.0.1:$BPORT/; do sleep 1; kill -0 $BACK 2>/dev/null || { echo "backend failed: $here/local/backend.log"; exit 1; }; done
echo "backend on 127.0.0.1:$BPORT"

# the launcher entry (added once; the launcher's other servers are left alone)
cfg="$HOME/.local/share/godot/app_userdata/CW Recomp/launcher.json"
if [ -f "$cfg" ] && ! grep -q '"Local (bots)"' "$cfg"; then
  python3 - "$cfg" "$BPORT" <<'EOF'
import json, sys
p, port = sys.argv[1], sys.argv[2]
d = json.load(open(p))
d.setdefault("servers", []).append({"name": "Local (bots)", "mode": "server", "address": f"127.0.0.1:{port}"})
json.dump(d, open(p, "w"), indent=2)
print('launcher: added the server "Local (bots)"')
EOF
fi

cat > "$here/local/match.env" <<EOF
NAME=CW_Server
MAP=$MAP
MODE=$MODE
PORT=27015
MAX_PLAYERS=12
TRANSPORT=enet
PUBLIC_IP=127.0.0.1
BACKEND=127.0.0.1:$BPORT
ACCOUNT_EMAIL=matchserver@local
ACCOUNT_PASS=local
BOTS=$BOTS
BOT_DIFFICULTY=$DIFF
DEBUG=${DEBUG:-}
BOT_DEBUG=${DEBUG:-}
EOF
echo "match server: $MAP $MODE, $BOTS bots ($DIFF). In the launcher pick \"Local (bots)\", log in with any email/password, join CW_Server."
"$here/run.sh" "$here/local/match.env"
