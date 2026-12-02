#!/bin/bash
# Prints the path of a Godot editor binary that loads the Release GodotSharp (see play.sh); builds the cached copy on
# first use. $GODOT (default godot-mono) is the installed editor binary. CW_GODOTSHARP=debug prints it unchanged.
src=$(readlink -f "$(command -v "${GODOT:-godot-mono}")") || { echo "godot binary not found: ${GODOT:-godot-mono}" >&2; exit 1; }
if [ "${CW_GODOTSHARP:-release}" = debug ] || [ ! -d "$(dirname "$src")/GodotSharp/Api/Release" ]; then echo "$src"; exit 0; fi
key=$(stat -c '%s-%Y' "$src")
dir=${XDG_CACHE_HOME:-$HOME/.cache}/cw-godot/$key
if [ ! -x "$dir/$(basename "$src")" ]; then
  echo "[play] setting up the Release GodotSharp copy in $dir (once per Godot install)" >&2
  tmp=$dir.tmp.$$; rm -rf "$tmp"; mkdir -p "$tmp" || exit 1
  cp "$src" "$tmp/" && cp -r "$(dirname "$src")/GodotSharp" "$tmp/GodotSharp" \
    && rm -rf "$tmp/GodotSharp/Api/Debug" && cp -r "$tmp/GodotSharp/Api/Release" "$tmp/GodotSharp/Api/Debug" \
    && rm -rf "$dir" && mv "$tmp" "$dir" || { rm -rf "$tmp"; echo "[play] copy failed, using $src" >&2; echo "$src"; exit 0; }
fi
echo "$dir/$(basename "$src")"
