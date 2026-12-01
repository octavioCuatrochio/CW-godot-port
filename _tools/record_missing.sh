#!/bin/bash
# Record the never-recorded web API reads (LegacyBackend/ACTIONS.md "READ missing") from the live server with the saved login.
# Record mode: only WebArchive.IsWrite reads leave the machine; writes (incl. GetDailyBonus) are blocked and logged.
# Needs a valid saved session, or a fresh login: CW_LOGIN_PASS=<password> (env only; never written to disk)
# Needs a valid saved session (PlayerPrefs "Password" = last init's sessionHash; it rotates every login and expires).
#   _tools/record_missing.sh > record.log 2>&1 ; then: python3 -I LegacyBackend/tools/inventory.py
cd ~/Desktop/CW/CW_Godot
cp data/server/archive.jsonl "data/server/archive.jsonl.bak"
U=(
"?action=getBalance" "?action=getClanRating" "?action=get_contracts" "?action=wl_list"
"adm.php?q=customization/player/load" "adm.php?q=setting/getLeague" "checknick.php?nick=Test"
"clans.php?action=clan_info&clan_id=10003" "clans.php?action=get_transactions&clan_id=10003" "getrandomhint.php?"
"newsfeed.php?action=get&social_id={socialID}" "?action=overview&user_id=1412185&notask=1" "?action=hall_of_fame_unit"
"clans.php?action=check&needle=DFM&haystack_type=1" "clans.php?action=check&needle=Dotsfam&haystack_type=2"
"adm.php?q=customization/client/mod" "adm.php?q=customization/client/rarity_colors" "adm.php?q=customization/client/weapon/"
"adm.php?q=customization/player/load_suits" "adm.php?q=customization/server/load/{userID}" "adm.php?q=ladder/info"
"adm.php?q=ladder/profileinfo" "adm.php?q=ladder/rating" "adm.php?q=ladder/rating/prev" "adm.php?q=ladder/selfrating"
"?action=GetDailyBonus")   # the last one must show "[WebArchive] blocked" (gate check)
a=(--cw-debug --cw-net record --cw-click "@Login+1.5:732,439"); t=6
for u in "${U[@]}"; do a+=(--cw-http "@LoadProfile Finished+$t:$u"); t=$((t+1)); done
a+=(--cw-quit "@LoadProfile Finished+$((t+8))")
timeout 240 xvfb-run -a -s "-screen 0 1366x768x24" godot-mono --display-driver x11 --rendering-driver opengl3 --resolution 1366x768 -- "${a[@]}"
# a refused login is recorded too and would win the offline replay: if init was refused, restore the archive
if tail -n +$(( $(wc -l < data/server/archive.jsonl.bak) + 1 )) data/server/archive.jsonl | grep 'action=init&' | grep -q 'eyJyZXN1bHQiOjEwMDc'; then
  cp data/server/archive.jsonl.bak data/server/archive.jsonl; echo "[record_missing] init refused: archive restored"; fi
