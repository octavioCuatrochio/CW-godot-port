#!/bin/bash
# Play the game with the Godot editor binary (godot-mono), set up for 4 cores (REWRITE.md):
#   - .NET server GC with 4 heaps (the editor binary starts .NET from Godot's own runtimeconfig, so the game's
#     csproj GC settings only apply to exported builds; these variables do the same here)
#   - optimised GodotSharp: the editor binary always loads GodotSharp/Api/Debug next to its own executable, an
#     unoptimised build (every Godot math type, call and StringName runs as MinOpt code). This runs a copy of the binary
#     (cached under ~/.cache/cw-godot) whose Api/Debug holds the same build's Release assemblies, as exported release
#     builds use. CW_GODOTSHARP=debug runs the installed binary as is.
#   - the game's 4 job threads are the default (--cw-threads N to change)
# Extra arguments go to the game, e.g. ./play.sh --cw-debug
here=$(cd "$(dirname "$0")" && pwd)
export DOTNET_gcServer=${DOTNET_gcServer:-1} DOTNET_GCHeapCount=${DOTNET_GCHeapCount:-4} DOTNET_gcConcurrent=${DOTNET_gcConcurrent:-1}
godot=$("$here/godot_release_api.sh") || exit 1
exec "$godot" --path "$here" -- "$@"
