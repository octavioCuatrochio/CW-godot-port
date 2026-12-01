#!/bin/bash
# Exports the match server as a standalone headless binary: build/CWMatchServer.x86_64 (+ its .pck and data_* folder).
# Godot "dedicated server" export (preset "Match Server (Linux)" in CW_Godot/export_presets.cfg): same game code as the
# client, visual resources stripped. Needs Godot's .NET export templates for this exact version.
set -e
here=$(cd "$(dirname "$0")" && pwd)
GODOT=${GODOT:-godot-mono}
ver=$("$GODOT" --version | sed -E 's/^([0-9.]+\.[a-z]+)\..*/\1/')
tpl="${XDG_DATA_HOME:-$HOME/.local/share}/godot/export_templates/$ver.mono"
[ -d "$tpl" ] || { echo "missing .NET export templates: $tpl (Godot editor > Editor > Manage Export Templates, .NET build)" >&2; exit 1; }
mkdir -p "$here/build"
cd "$here/../CW_Godot"
"$GODOT" --headless --export-release "Match Server (Linux)" "$here/build/CWMatchServer.x86_64"
echo "built $here/build/CWMatchServer.x86_64"
