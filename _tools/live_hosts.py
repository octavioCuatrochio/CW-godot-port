#!/usr/bin/env python3
"""Read-only live lookups with the game's signed query format (HtmlLayer): login, then the host list.

    _tools/live_hosts.py <email> <password>          -> hosts with players, saved to /tmp/cw_live_hosts.json

    sig = md5(sharedSecret + request_uri + post)      request_uri includes '&expire=<serverUtc+3600>'
The first request (init) signs with the empty secret; the session rides in the PHPSESSID cookie. Nothing here writes:
init creates a session, gethosts is a read. This is how HISTORY.md (RAKNET)'s live tests pick a server (the in-game browser needs
clicks; the list goes stale within hours, so fetch it right before joining).
"""
import hashlib
import http.cookiejar
import json
import sys
import time
import urllib.parse
import urllib.request

BASE = "https://gw-01.contractwarsgame.com"
VERSION = "1.6797"


class Live:
    def __init__(self):
        self.jar = http.cookiejar.CookieJar()
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(self.jar))

    def signed(self, uri, secret, post=""):
        full = f"{uri}&expire={int(time.time()) + 3600}"
        sig = hashlib.md5((secret + full + post).encode()).hexdigest()
        return f"{full}&sig={sig}"

    def post(self, path, body=b"\x00"):
        req = urllib.request.Request(BASE + "/" + path, data=body, method="POST",
                                     headers={"Content-Type": "application/x-www-form-urlencoded",
                                              "User-Agent": "UnityPlayer/4.1.5f1 (http://unity3d.com)"})
        with self.opener.open(req, timeout=30) as r:
            return r.status, r.read()

    def login(self, email, password):
        uri = ("?action=init&platform=standalone&version=" + VERSION
               + "&email=" + urllib.parse.quote(email) + "&password=" + urllib.parse.quote(password)
               + "&savePass=False&passHashed=False")
        st, body = self.post(self.signed(uri, ""))
        return st, json.loads(body)

    def hosts(self, secret, kind="with_friends"):
        st, body = self.post(self.signed("?action=gethosts&type=" + kind + "&version=" + VERSION, secret))
        return st, json.loads(body)


def main(email, password):
    live = Live()
    st, login = live.login(email, password)
    print("init:", st, "result", login.get("result"), "user_id", login.get("user_id"))
    if login.get("result") != 0:
        print(json.dumps(login)[:300])
        return 1
    secret = login.get("ss") or ""
    st, payload = live.hosts(secret)
    hosts = payload.get("hosts", [])
    print("gethosts:", st, len(hosts), "hosts")
    busy = sorted((h for h in hosts if h.get("playerCount", 0) + h.get("spectatorCount", 0) > 0),
                  key=lambda h: -(h.get("playerCount", 0)))
    for h in busy[:15]:
        print(f'  {h.get("ip")}:{h.get("port")} players={h.get("playerCount")} spec={h.get("spectatorCount")} '
              f'map={h.get("mapIndex")} mode={h.get("gameMode")} min={h.get("minLevel")} max={h.get("maxLevel")} '
              f'pass={"y" if h.get("password") else "n"} {h.get("name")}')
    json.dump(busy, open("/tmp/cw_live_hosts.json", "w"), indent=1)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1], sys.argv[2]))
