#!/bin/bash
# Unattended test: login -> START -> host $CW_MAP -> READY -> join, on Xvfb + OpenGL (never opens a window on the desktop).
# CW_NOJOIN=1 stays in the spectator view (no "join" clicks). CW_RES=1024 renders at 1024x768 like the original captures
# (the menu is centred, so its click positions shift by -171 px). Extra args are appended, e.g.:
#   CW_MAP=bay5 _tools/run_match.sh --cw-render-from "@MATCH START+3" \
#     --cw-shot "@MATCH START+9:/tmp/x.png" --cw-quit "@MATCH START+10" > run.log 2>&1
# Team modes (Target Designation / Team Elimination / Tactical Conquest) show the team-select window before the match starts;
# CW_TEAM=1 (or a map listed in CW_TEAMAPS) also clicks its AUTOSELECT button.
cd ~/Desktop/CW/CW_Godot
W=1366; DX=0; [ "$CW_RES" = "1024" ] && { W=1024; DX=-171; }
x() { echo $(( $1 + DX )); }
args=(--cw-debug
  --cw-click "@Login+1.5:$(x 732),439" --cw-click "@LoadProfile Finished+4:$(x 698),503" --cw-host "@LoadProfile Finished+8:${CW_MAP:-bay7}"
  --cw-click "@Join Finished+${CW_READY:-5}:$(x 1003),616")   # READY on the loading screen (CW_READY: seconds after Join; slow maps need more)
[ -n "$CW_NOJOIN" ] || args+=(--cw-click "@Join Finished+10:$(x 683),300" --cw-click "@Join Finished+13:$(x 683),300")
# team maps: SpectactorGUI.TeamChooseWindow's AUTOSELECT button is gui.Button(new Vector2(158,370)) inside a group centred on
# the screen (the background texture), so it is NOT at (190,402) on screen: measured centre (585,551) at 1366x768 (interchange
# screenshot 2026-11-27). Clicked several times: big maps (interchange) take 30-45 s after "Join Finished" to show it, and
# an early click only dismisses the loading screen (LoadingGUI: any click = READY), which is wanted too.
TEAMMAPS=" ${CW_TEAMAPS:-interchange old_sawmill bridge interchange_dm old_sawmill2} "
if [ "$CW_TEAM" = "1" ] || case "$TEAMMAPS" in *" ${CW_MAP:-bay7} "*) true;; *) false;; esac
then
  [ -n "$CW_NOJOIN" ] || for t in 16 30 45 60; do args+=(--cw-click "@Join Finished+$t:$(x 585),551"); done
fi
[ -n "$CW_MAXMATCHES" ] && args+=(--cw-maxmatches "$CW_MAXMATCHES")
[ -n "$CW_MATCHTIME" ] && args+=(--cw-matchtime "$CW_MATCHTIME")
exec timeout ${CW_TIMEOUT:-500} xvfb-run -a -s "-screen 0 ${W}x768x24" godot-mono --display-driver x11 --rendering-driver opengl3 --resolution ${W}x768 -- "${args[@]}" "$@"
