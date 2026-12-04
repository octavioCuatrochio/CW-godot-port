#!/bin/bash
# Builds the match server: the Rust binary (MatchServerRs, `cargo build --release -p cw-server`) copied to
# build/cw-match-server. `./build.sh android` cross-compiles it for aarch64-linux-android (cargo-ndk, the NDK in
# ~/Android/Sdk/ndk or ANDROID_NDK_HOME) to build/android/cw-match-server. `./build.sh godot` exports the Godot dedicated
# server (the oracle, ENGINE=godot in run.sh) as build/CWMatchServer.x86_64 (+ .pck): preset "Match Server (Linux)" in
# CW_Godot/export_presets.cfg, needs Godot's .NET export templates for this exact version.
set -e
here=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$here/build"
case "${1:-rust}" in
  rust)
    (cd "$here/../MatchServerRs" && cargo build --release -p cw-server)
    cp "$here/../MatchServerRs/target/release/cw-match-server" "$here/build/cw-match-server"
    echo "built $here/build/cw-match-server" ;;
  android)
    command -v cargo-ndk >/dev/null || { echo "missing cargo-ndk (cargo install cargo-ndk; rustup target add aarch64-linux-android)" >&2; exit 1; }
    if [ -z "$ANDROID_NDK_HOME" ]; then ANDROID_NDK_HOME=$(ls -d "$HOME"/Android/Sdk/ndk/* 2>/dev/null | sort -V | tail -1); export ANDROID_NDK_HOME; fi
    [ -d "$ANDROID_NDK_HOME" ] || { echo "no Android NDK (ANDROID_NDK_HOME or ~/Android/Sdk/ndk/<version>)" >&2; exit 1; }
    (cd "$here/../MatchServerRs" && cargo ndk -t arm64-v8a --platform 30 build --release -p cw-server)
    mkdir -p "$here/build/android"
    cp "$here/../MatchServerRs/target/aarch64-linux-android/release/cw-match-server" "$here/build/android/cw-match-server"
    echo "built $here/build/android/cw-match-server" ;;
  godot)
    GODOT=${GODOT:-godot-mono}
    ver=$("$GODOT" --version | sed -E 's/^([0-9.]+\.[a-z]+)\..*/\1/')
    tpl="${XDG_DATA_HOME:-$HOME/.local/share}/godot/export_templates/$ver.mono"
    [ -d "$tpl" ] || { echo "missing .NET export templates: $tpl (Godot editor > Editor > Manage Export Templates, .NET build)" >&2; exit 1; }
    cd "$here/../CW_Godot"
    "$GODOT" --headless --export-release "Match Server (Linux)" "$here/build/CWMatchServer.x86_64"
    echo "built $here/build/CWMatchServer.x86_64" ;;
  *) echo "usage: $0 [rust|android|godot]" >&2; exit 1 ;;
esac
