#!/bin/bash
# Phase 13 soak / perf run of the Rust match server: one server with bots against a master (MasterServer /v1 or
# LegacyBackend), `--cw-perf` lines every 10 s, then a summary and pass/fail on the PLAN.md gate:
#   no frame over 50 ms after the warm-up, RSS growth under the limit, no "[cw] exception" lines.
#   tools/soak/soak.sh <backend host:port> [seconds=21600] [map=interchange] [mode=TeamElimination] [bots=12]
# Env: PORT (27115), WARMUP (120 s: navmesh bake and the first joins are not steady state), RSS_GROWTH_KIB (20480),
#      OUT (log dir, default ./soak_<date>), BIN (target/release/cw-match-server), EXTRA (more server args).
# Clients joining and leaving (the "live" part of the gate) come from outside: real clients, or the Godot client's
# replay mode pointed at 127.0.0.1:$PORT. The bots fill the rest (fill mode: quota minus humans).
set -u
here=$(cd "$(dirname "$0")/../.." && pwd)
BACKEND=${1:?backend host:port}; SECS=${2:-21600}; MAP=${3:-interchange}; MODE=${4:-TeamElimination}; BOTS=${5:-12}
PORT=${PORT:-27115}; WARMUP=${WARMUP:-120}; RSS_GROWTH_KIB=${RSS_GROWTH_KIB:-20480}
BIN=${BIN:-$here/target/release/cw-match-server}
OUT=${OUT:-$PWD/soak_$(date +%Y%m%d_%H%M%S)}
mkdir -p "$OUT"
[ -x "$BIN" ] || (cd "$here" && cargo build --release -p cw-server) || exit 1
echo "soak: $MAP $MODE, $BOTS bots, $SECS s, port $PORT, log $OUT/server.log"
timeout --signal=INT "$SECS" "$BIN" --cw-net "server=$BACKEND" --cw-dedicated \
  --cw-game-args "--map=$MAP --port=$PORT --maxPlayers=$BOTS --mode=$MODE --gameName=Soak" \
  --cw-bot-quota "$BOTS" --cw-bot-join-after-player 0 --cw-perf 10 ${EXTRA:-} > "$OUT/server.log" 2>&1
code=$?
# 124 = timeout's own exit (the run lasted the full time); 130 = SIGINT handled
python3 - "$OUT/server.log" "$WARMUP" "$RSS_GROWTH_KIB" "$code" <<'EOF'
import re, sys
log, warm, growth_lim, code = sys.argv[1], float(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4])
rx = re.compile(r"\[perf\] t (\d+) s: (\d+) frames \(([\d.]+)/s\), work avg ([\d.]+) ms max ([\d.]+) ms \(cpu ([\d.]+) ms\), over 50 ms (\d+) \(total \d+\), rss (\d+) KiB, players (\d+) \+ (\d+) bots")
rows, exc = [], 0
for line in open(log, errors="replace"):
    m = rx.search(line)
    if m: rows.append([float(g) for g in m.groups()])
    if "[cw] exception" in line or "panicked" in line: exc += 1
steady = [r for r in rows if r[0] >= warm]
if not steady: print(f"FAIL: no [perf] lines after the {warm:.0f} s warm-up (exit {code})"); sys.exit(1)
avg = sum(r[3] for r in steady) / len(steady); worst = max(r[4] for r in steady); over = sum(int(r[6]) for r in steady)
rss0, rss1 = steady[0][7], steady[-1][7]; bots = min(r[9] for r in steady)
worst_cpu = max(r[5] for r in steady if r[4] == worst)
print(f"steady {steady[0][0]:.0f}..{steady[-1][0]:.0f} s: work avg {avg:.3f} ms, worst frame {worst:.3f} ms (cpu {worst_cpu:.3f} ms), frames over 50 ms {over}, "
      f"rss {rss0:.0f} -> {rss1:.0f} KiB ({rss1-rss0:+.0f}), bots >= {bots:.0f}, exceptions {exc}, exit {code}")
ok = over == 0 and rss1 - rss0 <= growth_lim and exc == 0 and code in (0, 124, 130)
print("PASS" if ok else "FAIL")
sys.exit(0 if ok else 1)
EOF
