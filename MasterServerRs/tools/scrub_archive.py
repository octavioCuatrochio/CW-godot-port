#!/usr/bin/env python3
"""A copy of archive.jsonl fit for a public server (HARDENING.md): the recording account's credentials and session
secrets removed. The master server matches recordings by method, path and parameter *names* first, so the names stay;
only the values are replaced.

  python3 -I tools/scrub_archive.py <archive.jsonl> <out.jsonl>

Removed: the values of email / password / hash / sessionHash / sig / ss / token parameters in the URLs and form bodies,
every Set-Cookie / Cookie header, and the session fields of the recorded login answers (hash, sessionHash, ss, user_id).
"""
import base64
import json
import sys
import zlib
from urllib.parse import parse_qsl, urlsplit, urlunsplit

SECRET_PARAMS = {"email", "password", "pass", "hash", "sessionhash", "sig", "ss", "token", "secret", "auth_key", "access_token"}
SECRET_ANSWER_FIELDS = {"hash": "", "sessionHash": "", "ss": "none", "user_id": 0}


def scrub_query(q: str) -> str:
    # every other parameter stays byte for byte as recorded: the master matches recordings on the raw text, so even a
    # harmless re-encoding (q=setting/getWeaponsEn -> setting%2FgetWeaponsEn) makes the recording unreachable
    out = []
    for part in q.split("&"):
        k, sep, v = part.partition("=")
        name = parse_qsl(k + "=", keep_blank_values=True)[0][0] if k else ""
        out.append(k + sep + ("x" if sep and v and name.lower() in SECRET_PARAMS else v))
    return "&".join(out)


def scrub_answer(data_b64: str) -> str:
    raw = base64.b64decode(data_b64 or "")
    try:
        text, packed = zlib.decompress(raw), True
    except zlib.error:
        text, packed = raw, False
    try:
        j = json.loads(text)
    except ValueError:
        return data_b64
    if not isinstance(j, dict) or "sessionHash" not in j:
        return data_b64
    for k, v in SECRET_ANSWER_FIELDS.items():
        if k in j:
            j[k] = v
    out = json.dumps(j, separators=(",", ":")).encode()
    return base64.b64encode(zlib.compress(out) if packed else out).decode()


def main(src: str, dst: str) -> None:
    n = changed = 0
    with open(src, encoding="utf-8") as f, open(dst, "w", encoding="utf-8") as o:
        for line in f:
            if not line.strip():
                continue
            r = json.loads(line)
            before = json.dumps(r, sort_keys=True)
            u = urlsplit(r["url"])
            r["url"] = urlunsplit((u.scheme, u.netloc, u.path, scrub_query(u.query), u.fragment))
            if r.get("body") and "=" in r["body"] and "{" not in r["body"][:1]:
                r["body"] = scrub_query(r["body"])
            r["headers"] = [h for h in (r.get("headers") or []) if not (h and h[0] and h[0].lower() in ("set-cookie", "cookie"))]
            if r.get("data"):
                r["data"] = scrub_answer(r["data"])
            n += 1
            changed += json.dumps(r, sort_keys=True) != before
            o.write(json.dumps(r, ensure_ascii=False) + "\n")
    print(f"{n} recordings, {changed} scrubbed -> {dst}")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
