#!/bin/bash
# Differential test: the C# MasterServer and MasterServerRs on two copies of the same data dir, the same /v1 and game API
# requests, then the answers and the files they leave are compared byte for byte. Also: accounts made by either server log in on
# the other (same accounts.json, same PBKDF2).
#   tools/diff_csharp.sh [outdir]     (ARCHIVE=... to pick archive.jsonl; exit code 0 = identical)
set -u
HERE=$(cd "$(dirname "$0")/.." && pwd); CW=$(cd "$HERE/.." && pwd)
OUT=${1:-$(mktemp -d)}; rm -rf "$OUT"; mkdir -p "$OUT"
CPORT=${CPORT:-18190}; RPORT=${RPORT:-18191}; KEY=diff-official-key
ARCH=${ARCHIVE:-$(ls "$CW/CW_Godot/data/server/archive.jsonl" "$CW/CW_Godot/build/linux/data/server/archive.jsonl" 2>/dev/null | head -1)}
[ -n "$ARCH" ] || { echo "no archive.jsonl (set ARCHIVE=...)"; exit 1; }

(cd "$CW/MasterServer" && dotnet build 2>&1 | grep -E ' error ' ) && exit 1
(cd "$HERE" && cargo build --release -q) || exit 1
CS=(dotnet "$CW/MasterServer/bin/Debug/net10.0/CWMasterServer.dll"); RS=("$HERE/target/release/cw-master-server")

# root: the archive, and a seed profile = the recorded `load` (the fresh-player profile is made from it)
mkdir -p "$OUT/root/CW_Godot/data/server" "$OUT/c"
# the archive + a few synthetic recordings (test fixtures, not game data) so mastering, suits, camos, recorded clans and
# rating tables are exercised too
python3 -I - "$ARCH" "$OUT/root/CW_Godot/data/server/archive.jsonl" <<'PY'
import base64, json, shutil, sys
shutil.copyfile(sys.argv[1], sys.argv[2])
fix = {
	"adm.php?q=customization/player/load": {"user_id": "1", "mp": "50", "mp_exp": "0", "mod_states": {"4": {"exp": 0, "camo": {}, "meta": {"-1": {"1": True}}, "total_exp": 0}}, "wear_states": {"camos": {"7": True}}},
	"adm.php?q=customization/client/weapon/": {"result": 0, "data": {"4": {"meta": {"-1": {"mods": {"1": {"mp": 0}, "2": {"mp": 0}}}, "0": {"gp": 0, "mods": {}}, "1": {"gp": 10, "mods": {"1": {"mp": 5}, "2": {"mp": 100}}}}}}},
	"adm.php?q=customization/client/mod": {"result": 0, "data": {"7": {"id": 7, "type": "camo", "for_character": 1, "price_for_character": 3, "currency_for_character": 2, "free": 0}, "8": {"id": 8, "type": 3, "for_character": 1, "price_for_character": 10, "currency_for_character": 1, "free": 0}}},
	"adm.php?q=customization/player/load_suits": {"result": 0, "1": {}},
	"clans.php?action=list_clans": {"result": 0, "list": [{"clan_id": "500", "tag": "OLD", "name": "Old Guard", "tag_color": "fff", "members_count": "3", "max_users": "3"}]},
	"clans.php?action=clan_info&clan_id=500": {"result": 0, "claninfo": {"clan_id": "500", "tag": "OLD", "members_count": "2", "max_users": "10"}, "clan_userlist": [], "clan_requests": []},
	"?action=getrating&type=1": {"result": 0, "data": [{"user_id": "1", "repa": "7"}]},
}
with open(sys.argv[2], "a") as f:
	for url, ans in fix.items():
		f.write(json.dumps({"method": "POST", "url": "http://gw-01.contractwarsgame.com/" + url, "body": "", "status": 200, "message": "OK",
			"headers": [["content-type", "text/html"]], "data": base64.b64encode(json.dumps(ans).encode()).decode()}) + "\n")
PY
python3 -I - "$ARCH" "$OUT/root/CW_Godot/data/server/profile_local.json" <<'EOF'
import base64, json, sys, zlib
seed = None
for line in open(sys.argv[1]):
    try: r = json.loads(line)
    except ValueError: continue
    if r.get("status") == 200 and "action=load&" in r["url"]:
        d = base64.b64decode(r.get("data") or "")
        try: d = zlib.decompress(d)
        except zlib.error: pass
        seed = d
if seed is None: sys.exit("no recorded load in the archive")
open(sys.argv[2], "wb").write(seed)
EOF
printf '{"officialServerKeys":["%s"],"serverTtlSeconds":60}' "$KEY" > "$OUT/c/config.json"

PIDS=(); trap 'kill ${PIDS[*]} 2>/dev/null' EXIT
start() {   # start <name> <port> <datadir> <cmd...>
	local name=$1 port=$2 data=$3; shift 3
	"$@" --port "$port" --root "$OUT/root" --data "$data" > "$OUT/$name.log" 2>&1 & PIDS+=($!)
	until curl -s -o /dev/null "http://127.0.0.1:$port/v1/health"; do sleep 0.3; done
}
stop() { kill "${PIDS[@]}" 2>/dev/null; wait "${PIDS[@]}" 2>/dev/null; PIDS=(); }
q() { curl -s -o "$OUT/body" -w '%{http_code}' "$@"; echo " $(cat "$OUT/body")"; }   # status + body
reg() { q -X POST "http://127.0.0.1:$1/v1/auth/register" -d "$2"; }

# 1. two accounts made by the C# server, one by the Rust server (all in the shared starting data). New players get
# plenty of money, so the game API's purchases below succeed.
start c0 $CPORT "$OUT/c" "${CS[@]}"; stop
python3 -I - "$OUT/c/fresh_profile.json" <<'PY'
import json, sys
p = json.load(open(sys.argv[1]))
p["data"].update(cr=5000000, gp=50000, sp=40, bg=30)
open(sys.argv[1], "w").write(json.dumps(p, separators=(",", ":")))
PY
start c0 $CPORT "$OUT/c" "${CS[@]}"
reg $CPORT '{"email":"alice@example.test","password":"alice-password","nick":"Alice <&>"}' > /dev/null
reg $CPORT '{"email":"bob+x@example.test","password":"bob-password"}' > /dev/null
stop
start r0 $RPORT "$OUT/c" "${RS[@]}"
reg $RPORT '{"email":"carol@example.test","password":"carol-password","nick":"Carol"}' > /dev/null
stop
cp -r "$OUT/c" "$OUT/r"
ids=($(python3 -I -c 'import json,sys; [print(a["id"], a["authHash"]) for a in json.load(open(sys.argv[1]))]' "$OUT/c/accounts.json"))
A=${ids[0]}; AH=${ids[1]}; B=${ids[2]}; C=${ids[4]}; CH=${ids[5]}

# 2. the same requests to both
python3 -I -c 'import zlib,sys; sys.stdout.buffer.write(zlib.compress(b"{\"data\":{\"currentLevel\":9,\"username\":\"\\u00c9t\\u00e9 \\ud83d\\ude00\",\"weapons\":[{\"x\":1}]},\"stats\":{\"kills\":[1,2,3]}}"))' > "$OUT/save.z"
run() {
	local p=$1 u="http://127.0.0.1:$1/v1"
	q "$u/health"
	q -X POST "$u/servers" -H "X-Server-Key: $KEY" -d '{"proto":"cw-enet/1","port":7777,"name":"Official","players":3,"junk":1,"hostInfo":{"name":"Official","proto":"cw-enet/1"}}'
	q -X POST "$u/servers" -d '{"proto":"cw-enet/1","port":7778,"name":"b community"}'
	q -X POST "$u/servers" -d '{"proto":"cw-enet/1","port":7779,"name":"A community"}'
	q -X POST "$u/servers" -d '{"proto":"other/1","port":7780}'
	q -X POST "$u/servers" -H "X-Server-Key: wrong" -d '{"proto":"cw-enet/1","port":7780}'
	q "$u/servers"; q "$u/servers?proto=cw-enet%2F1"; q "$u/servers?proto=none"
	q -X POST "$u/players/verify" -d "{\"id\":$A,\"hash\":\"$AH\",\"port\":7778}"
	q -X POST "$u/players/verify" -d "{\"id\":\"$C\",\"hash\":\"$CH\",\"port\":7777}"
	q -X POST "$u/players/verify" -d "{\"id\":$A,\"hash\":\"x$AH\",\"port\":7778}"
	q -X POST "$u/players/verify" -d "{\"id\":$A,\"hash\":\"$AH\",\"port\":9}"
	for id in $A $B $C 42; do
		q "$u/profiles/$id" -H "X-Server-Key: $KEY"; q "$u/profiles/$id?port=7778"; q "$u/profiles/$id"
		q "$u/profiles/$id/mastering" -H "X-Server-Key: $KEY"; q "$u/profiles/$id/mastering"
	done
	q -X POST "$u/profiles/$A/save" -H "X-Server-Key: $KEY" --data-binary @"$OUT/save.z"
	q -X POST "$u/profiles/$B/save" -H "X-Server-Key: $KEY" --data-binary 'json=%7B%22data%22%3A%7B%22gp%22%3A77%7D%2C%22class%22%3Anull%7D'
	q -X POST "$u/profiles/$B/save" -H "X-Server-Key: $KEY" --data-binary 'nope'
	q -X POST "$u/profiles/$C/save" --data-binary @"$OUT/save.z"
	q -X POST "$u/profiles/$C/mastering" -H "X-Server-Key: $KEY" -d '{}'
	q -X PATCH "$u/profiles/$C" -H "X-Server-Key: $KEY" -d '{"stats":{"k":[1]},"user_id":"9","extra":"a+b"}'
	q -X PATCH "$u/profiles/$C" -d '{}'
	for id in $A $B $C; do q "$u/profiles/$id" -H "X-Server-Key: $KEY"; done
	q "$u/gamedata/setting/getGlobals"; q "$u/gamedata/setting/getMaps"; q "$u/gamedata/setting/none"
	q -X POST "$u/auth/login" -d '{"email":"nobody@example.test","password":"whatever-pw"}'
	q -X POST "$u/auth/login" -d '{"email":"ALICE@example.test","password":"wrong-password"}'
	q -X POST "$u/auth/register" -d '{"email":"alice@example.test","password":"alice-password"}'
	q -X POST "$u/auth/register" -d '{"email":"bad","password":"alice-password"}'
	q -X POST "$u/auth/import" -d '{"email":"x@example.test","password":"long-enough"}'
	q "$u/profile"; q -X POST "$u/tickets" -d '{"server":"1.2.3.4:5"}'
	q -X POST "$u/health" -d '{'; q "$u/nothing"
	q -X DELETE "$u/servers/7779"; q -X DELETE "$u/servers/7779"; q "$u/servers"
}
start c $CPORT "$OUT/c" "${CS[@]}"; start r $RPORT "$OUT/r" "${RS[@]}"
run $CPORT > "$OUT/c.txt"; run $RPORT > "$OUT/r.txt"

# 3. the game's web API: each request to the C# server, then the same to the Rust server (same second: rent ends and
# dates agree), one cookie jar per player per server. zlib answers are compared unpacked; per-login secrets masked.
show() { python3 -I -c '
import re, sys, zlib
b = open(sys.argv[1], "rb").read()
try: b = zlib.decompress(b)
except zlib.error: pass
t = b.decode("utf-8", "replace")
t = re.sub(r"\"sessionHash\":\"[0-9a-f]+\"", "\"sessionHash\":\"S\"", t)
t = re.sub(r"\"time\":\"[0-9]+\"", "\"time\":\"T\"", t)
print(t)' "$1"; }
gq() {   # gq <who> <target> [curl args...]: the same game request to both servers
	local who=$1 target=$2; shift 2
	for side in c r; do
		local port=$CPORT; [ $side = r ] && port=$RPORT
		local code; code=$(curl -s -o "$OUT/gbody" -w '%{http_code}' -c "$OUT/jar.$side.$who" -b "$OUT/jar.$side.$who" -X POST "http://127.0.0.1:$port$target" "$@")
		echo "$code $(show "$OUT/gbody")" >> "$OUT/game.$side.txt"
	done
}
python3 -I -c 'import zlib,sys; sys.stdout.buffer.write(zlib.compress(b"{\"data\":{\"currentLevel\":3,\"playerClass\":1},\"class\":{\"x\":2}}"))' > "$OUT/csave.z"
gq anon "/?action=load"
gq anon "/?action=init&platform=standalone&version=1.6797&email=nobody%40example.test&password=x&savePass=False&passHashed=False"
gq anon "/?action=init&platform=standalone&version=1.6797&email=alice%40example.test&password=wrong&savePass=False&passHashed=False"
gq a "/?action=init&platform=standalone&version=1.6797&email=alice%40example.test&password=alice-password&savePass=True&passHashed=False"
gq b "/?action=init&platform=standalone&version=1.6797&email=bob%2Bx%40example.test&password=bob-password&savePass=False&passHashed=False"
gq k "/?action=init&platform=standalone&version=1.6797&email=carol%40example.test&password=carol-password&savePass=False&passHashed=False"
gq a "/?action=load"
gq k "/adm.php?q=setting/getGlobals&platform=standalone"
for t in buysp buyNickChanges "buykit&kit_index=1" "buykit&kit_index=9" "buyset&set_index=1" "buy_wtask&weapon_index=1" \
	"make_undestructible&weapon_index=0" "repair&weapon_index=5&amount=3" "repair&weapon_index=5&amount=1" "weaponUnlock&weapon_index=2" "weaponUnlock&weapon_index=999" \
	"premiumWeaponUnlock&weapon_index=15&rentOption=0" "premiumWeaponUnlock&weapon_index=3&rentOption=4" "premiumWeaponUnlock&weapon_index=4&rentOption=7" \
	"skillUnlock&skill_index=0" "skillRent&skill_index=1&rentOption=0" "skillUnlock&skill_index=2" reset_skills "skillUnlock&skill_index=0" reset_skillscr \
	"buybox&box_id=0" "buybox&box_id=1" clearNewLevel "vote&votefor=1&vote=1" "vote&votefor=2" "skipContract&type=1&id=2" "skipContract&type=7" \
	performContracts getAttempts "buyRoulette&count=2" getAttempts \
	"wl_add&user_id=5" "wl_add&user_id=6" "wl_remove&user_id=5" wl_list awh keepalive gethosts nothingRecorded; do
	gq k "/?action=$t"
done
for q in nicknamecolor/ff0000 load mp/buy/3 mod/buy/4/-1/2 mod/buy/4/1/1 meta/buy/4/1 mod/buy/4/1/1 mod/buy/4/1/2 meta/buy/4/0 wtask/unlock/4 \
	set_wtask_info/4 set_weapon_info/4 set_weapon_info/5 camo/buy/7 camo/buy/8 camo/buy/9 camo/set/7/2 camo/set/9/2 camo/unset/2 load_suits load; do
	gq k "/adm.php?q=customization/player/$q"
done
gq k "/adm.php?q=customization/player/save_suits/4/1" --data-binary '{"1_0":5,"camo":7}'
gq k "/adm.php?q=customization/player/load_suits"
for q in customization/player/save ladder/skill/3 suspecter/report setting/none; do gq k "/adm.php?q=$q"; done
gq k "/?action=save" --data-binary @"$OUT/csave.z"
gq k "/?action=load"
C1=clan_id=1
for t in list_clans "check&needle=abc&haystack_type=1" "create_clan&clan_type=1&clan_tag=ABC&clan_name=Alpha+Team&clan_color=ff0000&clan_url=x%2By" \
	"create_clan&clan_type=1&clan_tag=ABC&clan_name=Other" "check&needle=abc&haystack_type=1" clan_info "transfer&credits=100&gp=5" get_transactions \
	"post_message&text=hi+all%21" "save_ratio&ratio=0.335" upgrade_clan "set_color&color=00ff00" "set_link&link=http%3A%2F%2Fx" \
	"buySkill&skill_id=0" "rentSkill&skill_id=1&rent_option=0" list_clans; do
	gq a "/clans.php?action=$t"
done
for t in "send_request&$C1" "revoke_request&$C1" "send_request&clan_id=500" "send_request&clan_id=501" resetClanRequests "send_request&$C1" "clan_info&$C1" \
	"clan_info&clan_id=500" list_clans; do gq b "/clans.php?action=$t"; done
for t in "accept_request&user_id=$B" "assign_officer&user_id=$B" "dismiss_officer&user_id=$B" "assign_alt_leader&user_id=$B" \
	"buySkill&skill_id=2" "kick_from_clan&user_id=42" clan_info; do
	gq a "/clans.php?action=$t"
done
gq b "/?action=load"; gq b "/clans.php?action=exit_from_clan"; gq b "/?action=resetClanRequests"; gq a "/clans.php?action=clan_info"
gq anon "/ms/?action=list"; gq anon "/?action=gethosts"
# logins across: each server logs in every account (tokens differ: compared without them)
for p in $CPORT $RPORT; do
	for a in alice@example.test:alice-password bob+x@example.test:bob-password carol@example.test:carol-password; do
		q -X POST "http://127.0.0.1:$p/v1/auth/login" -d "{\"email\":\"${a%%:*}\",\"password\":\"${a#*:}\"}" | sed -E 's/"token":"[0-9a-f]{64}"/"token":"T"/'
	done > "$OUT/login.$p.txt"
done
stop

fail=0
sed -i -E 's/"date":"[0-9: -]+"/"date":"D"/g' "$OUT/game.c.txt" "$OUT/game.r.txt"
diff "$OUT/game.c.txt" "$OUT/game.r.txt" > "$OUT/game.diff" || { echo "game API answers differ: $OUT/game.diff"; head -20 "$OUT/game.diff"; fail=1; }
for f in world.json misses.jsonl; do
	[ "$(sed -E 's/"(date|time)":"[^"]*"/"\1":"X"/g' "$OUT/c/$f")" = "$(sed -E 's/"(date|time)":"[^"]*"/"\1":"X"/g' "$OUT/r/$f")" ] || { echo "file differs: $f"; fail=1; }
done
diff <(sed 's/^/  /' "$OUT/c.txt") <(sed 's/^/  /' "$OUT/r.txt") > "$OUT/answers.diff" || { echo "answers differ: $OUT/answers.diff"; head -20 "$OUT/answers.diff"; fail=1; }
diff "$OUT/login.$CPORT.txt" "$OUT/login.$RPORT.txt" > /dev/null || { echo "logins differ"; diff "$OUT/login.$CPORT.txt" "$OUT/login.$RPORT.txt"; fail=1; }
grep -q '^200 ' "$OUT/login.$CPORT.txt" && [ "$(grep -c '^200 ' "$OUT/login.$RPORT.txt")" = 3 ] || { echo "a login failed"; fail=1; }
for f in config.json fresh_profile.json $(cd "$OUT/c" && ls profiles/*.json); do
	cmp -s "$OUT/c/$f" "$OUT/r/$f" || { echo "file differs: $f"; fail=1; }
done
# accounts.json: same but for the session secrets the logins added (random)
strip() { python3 -I -c 'import json,sys; a=json.load(open(sys.argv[1])); [x.update(sessions=len(x["sessions"]), gameSessionHash=x["gameSessionHash"] is None) for x in a]; print(json.dumps(a))' "$1"; }
[ "$(strip "$OUT/c/accounts.json")" = "$(strip "$OUT/r/accounts.json")" ] || { echo "accounts.json differs"; fail=1; }
echo "$(wc -l < "$OUT/c.txt") /v1 + $(wc -l < "$OUT/game.c.txt") game API answers, $(ls "$OUT/c/profiles" | wc -l) profiles compared: $([ $fail = 0 ] && echo identical || echo DIFFERENT) ($OUT)"
exit $fail
