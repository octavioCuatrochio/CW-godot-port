#!/bin/bash
# Regression gate (AGENTS.md "Build and test"): bay7 + bay5 match shots vs _baseline/, then the multiplayer tests.
#   _tools/gate.sh [quick] [outdir]      quick = shots only;  MAPS="bay7" limits the maps;  outdir default /tmp/cw_gate
# Shots: MATCH START+9, rendering from +5 (at +3 the slow first rendered frame raced the scripted join click), crop to the
# 1024x768 centre, compared with _baseline/<map>_2.png (run-to-run noise: bay7 ~7, bay5 ~21 MAE). Prints MATCH START count,
# MAE and the distinct ERROR lines (known: *_add levels missing, keepalive cast).
cd ~/Desktop/CW
S=${2:-/tmp/cw_gate}; mkdir -p "$S"
for m in ${MAPS:-bay7 bay5}; do
  CW_MAP=$m CW_TIMEOUT=400 _tools/run_match.sh --cw-render-from "@MATCH START+5" --cw-shot "@MATCH START+9:$S/m_$m.png" --cw-quit "@MATCH START+10" > "$S/m_$m.log" 2>&1
  python3 -I -c "from PIL import Image; Image.open('$S/m_$m.png').crop((171,0,1195,768)).save('$S/m_${m}c.png')" 2>/dev/null
  echo "$m $(grep -c 'MATCH START' "$S/m_$m.log") $(python3 -I _tools/compare_frames.py "$S/m_${m}c.png" _baseline/${m}_2.png 2>/dev/null | head -1) errors: $(grep -E '^ERROR' "$S/m_$m.log" | grep -v _add | cut -c1-100 | sort | uniq -c | tr '\n' ';')"
done
[ "$1" = quick ] && exit 0
bash _tools/mp_fight.sh > "$S/mfight.log" 2>&1
echo "fight: $(ls /tmp/cw_fight/data/profiles | wc -l) profiles, MatchEnd $(grep -c 'rpc in MatchEndFromServer' /tmp/cw_fight/alice.log /tmp/cw_fight/bob.log | tr '\n' ' '); ded errors: $(grep -E '^ERROR' /tmp/cw_fight/ded.log | cut -c1-80 | sort | uniq -c | sort -rn | head -3 | tr '\n' ';')"
bash _tools/mp_test.sh > "$S/mptest.log" 2>&1
echo "mp_test: $(grep -c idsave /tmp/cw_mp/backend.log) idsave, spawn $(grep -c SpawnFromServer /tmp/cw_mp/cli.log)"
