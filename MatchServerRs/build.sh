#!/bin/bash
# Builds the match server (`cargo build --release -p cw-server`) and copies it to build/cw-match-server.
# `./build.sh android` cross-compiles it for aarch64-linux-android (cargo-ndk, the NDK in ~/Android/Sdk/ndk or
# ANDROID_NDK_HOME) to build/android/cw-match-server.
set -e
here=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$here/build"
case "${1:-rust}" in
  rust)
    (cd "$here" && cargo build --release -p cw-server)
    cp "$here/target/release/cw-match-server" "$here/build/cw-match-server"
    echo "built $here/build/cw-match-server" ;;
  android)
    command -v cargo-ndk >/dev/null || { echo "missing cargo-ndk (cargo install cargo-ndk; rustup target add aarch64-linux-android)" >&2; exit 1; }
    if [ -z "$ANDROID_NDK_HOME" ]; then ANDROID_NDK_HOME=$(ls -d "$HOME"/Android/Sdk/ndk/* 2>/dev/null | sort -V | tail -1); export ANDROID_NDK_HOME; fi
    [ -d "$ANDROID_NDK_HOME" ] || { echo "no Android NDK (ANDROID_NDK_HOME or ~/Android/Sdk/ndk/<version>)" >&2; exit 1; }
    (cd "$here" && cargo ndk -t arm64-v8a --platform 30 build --release -p cw-server)
    mkdir -p "$here/build/android"
    cp "$here/target/aarch64-linux-android/release/cw-match-server" "$here/build/android/cw-match-server"
    echo "built $here/build/android/cw-match-server" ;;
  *) echo "usage: $0 [rust|android]" >&2; exit 1 ;;
esac
