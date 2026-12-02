#!/bin/bash
# Build MasterServer for Android (arm64, NativeAOT) and install it on a device over ADB, then (re)start it.
#   ./android_deploy.sh [adb serial]        e.g. ./android_deploy.sh 192.168.1.44:5555
# On the device (/data/local/tmp/cwmaster, no root needed):
#   app/CWMasterServer   the server (one native file)      app/lib/      OpenSSL 3 (see below)
#   root/CW_Godot/data/server/   archive.jsonl + profile_local.json (the game data the server reads)
#   data/                accounts, profiles, config.json (kept across deploys)
#   start.sh / stop.sh   port 8080 on all interfaces, log in server.log. Not started at boot.
# Why NativeAOT: the linux-bionic self-contained build (Mono) crashes in monovm_initialize outside an Android app.
# Why OpenSSL: .NET's crypto (PBKDF2, SHA-256) needs OpenSSL; Android's own libssl (BoringSSL) lacks its symbols.
# The libraries come from Termux's openssl package (aarch64, depends only on libc), checked against the repo's SHA-256.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/.." && pwd)
serial=${1:-}
adb() { if [ -n "$serial" ]; then command adb -s "$serial" "$@"; else command adb "$@"; fi; }
ndk=${ANDROID_NDK_ROOT:-$(ls -d "$HOME/Android/Sdk/ndk/"* | sort -V | tail -1)}
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
dev=/data/local/tmp/cwmaster

echo "== build (NDK $(basename "$ndk"))"
PATH="$ndk/toolchains/llvm/prebuilt/linux-x86_64/bin:$PATH" dotnet publish "$here/MasterServer.csproj" -c Release \
	-r linux-bionic-arm64 -p:PublishAot=true -p:DisableUnsupportedError=true -p:PublishAotUsingRuntimePack=true \
	-p:SelfContained=true -o "$work/out" | grep -E "error|warning IL|->" || true
[ -x "$work/out/CWMasterServer" ] || { echo "build failed"; exit 1; }

echo "== OpenSSL (Termux openssl, aarch64)"
idx=https://packages.termux.dev/apt/termux-main
curl -sf -m 60 "$idx/dists/stable/main/binary-aarch64/Packages.gz" | zcat > "$work/Packages"
read -r file sha < <(awk '/^Package: openssl$/{f=1} f&&/^Filename:/{fn=$2} f&&/^SHA256:/{print fn, $2; exit}' "$work/Packages")
curl -sf -m 120 -o "$work/openssl.deb" "$idx/$file"
echo "$sha  $work/openssl.deb" | sha256sum -c --quiet
mkdir "$work/deb" && (cd "$work/deb" && bsdtar -xf ../openssl.deb && bsdtar -xf data.tar.*)
lib="$work/deb/data/data/com.termux/files/usr/lib"

echo "== install to $dev"
adb shell "P=\$(pidof CWMasterServer); [ -n \"\$P\" ] && kill \$P; mkdir -p $dev/app/lib $dev/root/CW_Godot/data/server $dev/data $dev/tmp" || true
adb push "$work/out/CWMasterServer" "$dev/app/" >/dev/null
adb push "$lib/libssl.so.3" "$lib/libcrypto.so.3" "$dev/app/lib/" >/dev/null
adb shell "cd $dev/app/lib && cp libssl.so.3 libssl.so && cp libcrypto.so.3 libcrypto.so"
# game data: pushed only when it changed (archive.jsonl is ~350 MB)
for f in archive.jsonl profile_local.json; do
	local_sum=$(sha256sum "$root/CW_Godot/data/server/$f" | cut -d' ' -f1)
	dev_sum=$(adb shell "sha256sum $dev/root/CW_Godot/data/server/$f 2>/dev/null" | cut -d' ' -f1 || true)
	[ "$local_sum" = "$dev_sum" ] || adb push "$root/CW_Godot/data/server/$f" "$dev/root/CW_Godot/data/server/" >/dev/null
done
cat > "$work/start.sh" <<'EOF'
#!/system/bin/sh
# CW Remastered master server on this device: port 8080, all interfaces. Log: /data/local/tmp/cwmaster/server.log
D=/data/local/tmp/cwmaster
mkdir -p $D/tmp
export HOME=$D TMPDIR=$D/tmp LD_LIBRARY_PATH=$D/app/lib   # OpenSSL 3 (Termux build): Android's own libssl lacks what .NET needs
if pidof CWMasterServer >/dev/null; then echo "already running"; exit 0; fi
cd $D
setsid nohup $D/app/CWMasterServer --port 8080 --lan --root $D/root --data $D/data >> $D/server.log 2>&1 < /dev/null &
echo "started"
EOF
printf '#!/system/bin/sh\nP=$(pidof CWMasterServer) && kill $P && echo "stopped" || echo "not running"\n' > "$work/stop.sh"
adb push "$work/start.sh" "$work/stop.sh" "$dev/" >/dev/null
adb shell "chmod 755 $dev/*.sh $dev/app/CWMasterServer; $dev/start.sh"

ip=$(adb shell "ip -4 addr show wlan0 2>/dev/null; ip -4 addr show eth0 2>/dev/null" | awk '/inet /{sub(/\/.*/,"",$2); print $2; exit}')
for _ in $(seq 1 20); do r=$(curl -s -m 3 "http://$ip:8080/v1/health" || true); [ -n "$r" ] && break; sleep 3; done
echo "== http://$ip:8080/v1/health -> ${r:-no answer}"
echo "Point the launcher's Remastered server at $ip:8080 (user://launcher.json, \"address\")."
