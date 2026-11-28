#!/bin/sh
# inside the sandbox: boot the original, log in, START, host via the console's leakstart, join; screenshots on the way
SP=/tmp/claude-1000/-home-battlestation-Desktop-CW/89dba9e0-2d06-4c5f-a637-609980a0f28c/scratchpad
shot() { import -display :77 -window root "$SP/orig/$1.png" 2>/dev/null; }
cd "$HOME/.wine/drive_c/Games/CWClient"
wine CWClient.exe -force-opengl > "$SP/sb/wine.log" 2>&1 &
waitfor() { # wait until the replay log shows a line matching $1 (max $2 s)
  i=0; while [ $i -lt $2 ]; do grep -q "$1" "$SP/sb/replay.log" && return 0; sleep 1; i=$((i+1)); done; return 1; }
waitfor 'splash_client.jpg' 200; sleep 15; shot f1_login
xdotool mousemove 563 438 click 1; sleep 30; shot f2_after_signin
xdotool mousemove 530 504 click 1; sleep 45; shot f3_menu
xdotool key grave; sleep 3; shot f4_console
for w in $(xdotool search --onlyvisible --name '.*' 2>/dev/null); do echo "win $w name=$(xdotool getwindowname $w) geom=$(xdotool getwindowgeometry $w | tr '\n' ' ')" >> "$SP/sb/flow.log"; done
W=$(xdotool search --name 'Contract Wars' 2>/dev/null | head -1); echo "use $W" >> "$SP/sb/flow.log"
xdotool windowfocus $W 2>>"$SP/sb/flow.log"; xdotool getwindowfocus >> "$SP/sb/flow.log"
sleep 1; xdotool type --delay 150 tutorial; sleep 2; shot f4b_typed
xdotool keydown Return; sleep 0.4; xdotool keyup Return; sleep 8; shot f4c_after
xdotool key grave
i=0; while [ $i -lt 90 ]; do sleep 5; i=$((i+1)); import -display :77 -window root "$SP/orig/_poll.png" 2>/dev/null
  r=$(magick "$SP/orig/_poll.png" -format '%[fx:int(255*p{836,618}.r)] %[fx:int(255*p{836,618}.g)]' info: 2>/dev/null); set -- $r
  [ "${1:-0}" -gt 150 ] && break; done; echo "ready after $((i*5)) s" >> "$SP/sb/flow.log"; sleep 3; shot m_ready
xdotool mousemove 836 618 click 1; sleep 25; shot m_spec
xdotool mousemove 512 300 click 1; sleep 25; shot m_spawn1
sleep 10; shot m_spawn2
