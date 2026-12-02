#!/bin/bash
# Installs what the build needs (if missing) and compiles the game for Linux:
#   build/linux/CWRecomp.x86_64 (+ CWRecomp.pck and data_CWRecomp_linuxbsd_x86_64/)
#
#   ./compile_linux.sh            release build
#   ./compile_linux.sh debug      debug build (console output, debug checks)
#
# What it installs, without root, only when missing:
#   - .NET SDK 10 (the game's C#)                     -> ~/.dotnet (Microsoft's dotnet-install.sh)
#   - Godot .NET editor, the version in CWRecomp.csproj -> CW_Godot/.tools/ (used when $GODOT / godot-mono on PATH is
#     not that version)
#   - Godot's .NET export templates for that version   -> ~/.local/share/godot/export_templates/<ver>.stable.mono
# Needs curl and unzip (asks the package manager for them with sudo if missing).
#
# The game's assets (assets/, data/, levels/) are not in git: compile from a working copy that has them. The export is
# big (several GB): keep ~15 GB free. The first run imports the whole project, which takes a long time.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
cd "$here"

mode=release
[ "${1:-}" = debug ] && mode=debug
ver=$(sed -nE 's/.*Godot\.NET\.Sdk\/([0-9.]+).*/\1/p' CWRecomp.csproj | head -1)   # e.g. 4.7.2
[ -n "$ver" ] || { echo "can't read the Godot version from CWRecomp.csproj" >&2; exit 1; }
tools="$here/.tools"
say() { echo "[compile] $*"; }

need_pkg() {   # need_pkg <command> : installs the package of the same name with the system's package manager
  command -v "$1" >/dev/null && return
  say "installing $1 (sudo)"
  if command -v pacman >/dev/null; then sudo pacman -S --needed --noconfirm "$1"
  elif command -v apt-get >/dev/null; then sudo apt-get update && sudo apt-get install -y "$1"
  elif command -v dnf >/dev/null; then sudo dnf install -y "$1"
  elif command -v zypper >/dev/null; then sudo zypper install -y "$1"
  else echo "please install $1" >&2; exit 1; fi
}
need_pkg curl
need_pkg unzip

# --- .NET SDK 10 ---
if ! { command -v dotnet >/dev/null && dotnet --list-sdks | grep -q '^10\.'; }; then
  if [ -x "$HOME/.dotnet/dotnet" ] && "$HOME/.dotnet/dotnet" --list-sdks | grep -q '^10\.'; then :; else
    say "installing the .NET 10 SDK into ~/.dotnet"
    curl -fsSL https://dot.net/v1/dotnet-install.sh -o "/tmp/dotnet-install.$$.sh"
    bash "/tmp/dotnet-install.$$.sh" --channel 10.0 --install-dir "$HOME/.dotnet"
    rm -f "/tmp/dotnet-install.$$.sh"
  fi
  export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"
fi
say "dotnet $(dotnet --version)"

# --- Godot .NET editor (the version the project is built with) ---
is_ver() { "$1" --version 2>/dev/null | grep -q "^$ver\.stable\.mono"; }
GODOT=${GODOT:-}
if [ -z "$GODOT" ] || ! is_ver "$GODOT"; then
  GODOT=""
  command -v godot-mono >/dev/null && is_ver godot-mono && GODOT=$(command -v godot-mono)
fi
if [ -z "$GODOT" ]; then
  GODOT=$(find "$tools/godot-$ver" -maxdepth 2 -type f -name "Godot_v${ver}-stable_mono_linux*.x86_64" 2>/dev/null | head -1)
  if [ -z "$GODOT" ]; then
    say "downloading Godot $ver .NET"
    mkdir -p "$tools"
    zip="$tools/godot-$ver.zip"
    curl -fL --progress-bar "https://github.com/godotengine/godot/releases/download/$ver-stable/Godot_v${ver}-stable_mono_linux_x86_64.zip" -o "$zip"
    rm -rf "$tools/godot-$ver" && unzip -q "$zip" -d "$tools/godot-$ver" && rm -f "$zip"
    GODOT=$(find "$tools/godot-$ver" -maxdepth 2 -type f -name "Godot_v${ver}-stable_mono_linux*.x86_64" | head -1)
    chmod +x "$GODOT"
  fi
fi
say "godot $GODOT ($("$GODOT" --version))"

# --- export templates ---
tpl="${XDG_DATA_HOME:-$HOME/.local/share}/godot/export_templates/$ver.stable.mono"
if [ ! -f "$tpl/linux_release.x86_64" ]; then
  say "downloading Godot $ver .NET export templates"
  mkdir -p "$tools" "$tpl"
  tpz="$tools/templates-$ver.tpz"
  curl -fL --progress-bar "https://github.com/godotengine/godot/releases/download/$ver-stable/Godot_v${ver}-stable_mono_export_templates.tpz" -o "$tpz"
  rm -rf "$tools/templates" && unzip -q "$tpz" -d "$tools" && cp -r "$tools/templates/." "$tpl/" && rm -rf "$tools/templates" "$tpz"
fi

# --- compile ---
[ -d assets ] && [ -d data/unity ] || say "warning: assets/ or data/unity/ is missing: the build will lack the game's assets"
say "building the C# code"
dotnet build CWRecomp.csproj -c "$([ $mode = debug ] && echo Debug || echo ExportRelease)" -v quiet -nologo
say "importing the project (slow the first time)"
"$GODOT" --headless --path "$here" --import
out="$here/build/linux"
mkdir -p "$out"
say "exporting ($mode) to $out"
"$GODOT" --headless --path "$here" "--export-$mode" "Client (Linux)" "$out/CWRecomp.x86_64"
[ -f "$out/CWRecomp.x86_64" ] || { echo "export failed (no $out/CWRecomp.x86_64)" >&2; exit 1; }
say "done: $out/CWRecomp.x86_64"
