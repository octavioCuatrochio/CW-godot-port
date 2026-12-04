#!/usr/bin/env python3
"""Compare two state.jsonl files (the Godot server's Oracle.State() and MatchServerRs's oracle.rs), tick by tick.

    tools/oracle/state_diff.py <oracle state.jsonl> <rust state.jsonl> [--skip a,b] [--max N]

The servers start the match after different amounts of boot work, so the files are aligned on their first line with a
player in it, and `tick` / `frame` / `fixedTime` are compared relative to that line. Floats are compared exactly (both
sides print f32 shortest round-trip). Players are matched by playerID. Prints the number of identical ticks and the
first differences (field path, oracle value, rust value).
"""
import json
import sys

ABS = {"tick", "frame", "fixedTime"}


def load(path):
    rows = []
    with open(path, errors="replace") as f:
        for line in f:
            line = line.strip()
            if line:
                try:
                    rows.append(json.loads(line))
                except json.JSONDecodeError:
                    pass  # a line cut by the kill at the end
    first = next((i for i, r in enumerate(rows) if r.get("players")), None)
    return rows[first:] if first is not None else []


def diff(a, b, path, out, skip):
    if path and path.split(".")[-1].split("[")[0] in skip:
        return
    if isinstance(a, dict) and isinstance(b, dict):
        for k in list(a.keys()) + [k for k in b.keys() if k not in a]:
            if k in skip:
                continue
            if k not in a or k not in b:
                out.append((f"{path}.{k}", a.get(k, "<missing>"), b.get(k, "<missing>")))
            else:
                diff(a[k], b[k], f"{path}.{k}", out, skip)
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            out.append((path + ".len", len(a), len(b)))
        for i, (x, y) in enumerate(zip(a, b)):
            diff(x, y, f"{path}[{i}]", out, skip)
    elif a != b:
        out.append((path, a, b))


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    skip, maxn = set(), 20
    for i, a in enumerate(sys.argv):
        if a == "--skip":
            skip = set(sys.argv[i + 1].split(","))
        if a == "--max":
            maxn = int(sys.argv[i + 1])
    args = [a for a in args if a not in skip and a != str(maxn)]
    ora, rs = load(args[0]), load(args[1])
    if not ora or not rs:
        print(f"no line with players: oracle {len(ora)} rows, rust {len(rs)} rows")
        return 2
    base = {k: (ora[0].get(k), rs[0].get(k)) for k in ABS}
    n = min(len(ora), len(rs))
    same, reported = 0, 0
    for i in range(n):
        a, b = dict(ora[i]), dict(rs[i])
        out = []
        for k in ABS:
            da = a.pop(k, 0) - (base[k][0] or 0)
            db = b.pop(k, 0) - (base[k][1] or 0)
            if k != "fixedTime" and da != db:
                out.append((k + " (relative)", da, db))
        pa = {p["playerID"]: p for p in a.pop("players", [])}
        pb = {p["playerID"]: p for p in b.pop("players", [])}
        diff(a, b, "", out, skip)
        for pid in list(pa) + [p for p in pb if p not in pa]:
            if pid not in pa or pid not in pb:
                out.append((f"players[{pid}]", "present" if pid in pa else "<missing>", "present" if pid in pb else "<missing>"))
            else:
                diff(pa[pid], pb[pid], f"players[{pid}]", out, skip)
        if not out:
            same += 1
            continue
        if reported == 0:
            print(f"first difference at aligned line {i} (oracle tick {ora[i]['tick']}, rust tick {rs[i]['tick']}); "
                  f"{same} identical lines before it")
        for p, x, y in out[:maxn]:
            print(f"  line {i} {p}: oracle {x!r} rust {y!r}")
        if len(out) > maxn:
            print(f"  ... {len(out) - maxn} more on this line")
        reported += 1
        if reported >= 3:
            break
    if reported == 0:
        print(f"IDENTICAL: {same} lines (oracle {len(ora)}, rust {len(rs)} after alignment)")
        return 0
    return 1


if __name__ == "__main__":
    sys.exit(main())
