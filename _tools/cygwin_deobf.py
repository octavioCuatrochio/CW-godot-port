#!/usr/bin/env python3
"""Read cygwin_x32r.dll through its ConfuserEx protection.

The assembly (Unity 4 client, `CWClient_Data/Managed/cygwin_x32r.dll`) is obfuscated in three ways: string literals are
`_E01B._E000("encoded", key)` against a 16-byte key table, every body is control-flow flattened into `switch (num ^ c)`
state machines, and names are `m__E0xx`. This script does the string layer and flattens the decompiled source back into
readable statements. Point it at an ILSpy export of the assembly.

  cygwin_deobf.py strings  <file.cs>...          # every encoded literal -> plain text
  cygwin_deobf.py annotate <in.cs> <out.cs>      # rewrite the literals in place
  cygwin_deobf.py condense <in.cs>               # drop the CFF bookkeeping lines, keep the statements

The decoder is `out[i] = (char)(in[i] ^ (res[key & 15] | key))`; `res` is the 16-byte embedded resource `uzYB` and the
resource name itself is decoded from `_E01B._E001()` ("\\u0001\\u000e-6" XOR 't'). `annotate` + `condense` is what
`CygWin32L.recomposed.cs` in `_reference/unity_player_decomp/cygwin/` was read from; the block order inside a body is
the order the state machine runs, so read the assignments, not the switches.
"""
import re
import sys

RES = bytes.fromhex("b9cd6d7551e9e18304c7b1dd966dbc7a")          # uzYB
ESCAPE = re.compile(r'\\u([0-9a-fA-F]{4})|\\n|\\t|\\"|\\\\')
CALL = re.compile(r'_E01B\._E000\("((?:[^"\\]|\\.)*)",\s*(-?\d+)\)')
NOISE = re.compile(
    r'^\s*(int num\d* = |num\d* = |num\d* \^= |goto |switch \(|case |default:|break;|continue;|return true;|return false;|'
    r'\{|\}|IL_|end_IL_|//)'
)


def unescape(s):
    def rep(m):
        if len(m.group(0)) == 6:
            return chr(int(m.group(1), 16))
        return {"\\n": "\n", "\\t": "\t", '\\"': '"', "\\\\": "\\"}[m.group(0)]
    return ESCAPE.sub(rep, s)


def decode(encoded, key):
    mask = RES[key & 15] | key
    return "".join(chr(ord(c) ^ (mask & 0xFFFF)) for c in encoded)


def literals(path):
    with open(path, encoding="utf-8") as f:
        for m in CALL.finditer(f.read()):
            yield unescape(m.group(1)), int(m.group(2))


def cmd_strings(paths):
    seen = {}
    for p in paths:
        for enc, key in literals(p):
            seen[(enc, key)] = decode(enc, key)
    for (enc, key), text in sorted(seen.items(), key=lambda kv: kv[1]):
        print(f"{key:>6}  {text!r}")


def cmd_annotate(src, dst):
    with open(src, encoding="utf-8") as f:
        text = f.read()
    text = CALL.sub(lambda m: '"' + decode(unescape(m.group(1)), int(m.group(2))).replace('"', '\\"') + '"', text)
    with open(dst, "w", encoding="utf-8") as f:
        f.write(text)
    print(dst)


def cmd_condense(path, out=sys.stdout):
    with open(path, encoding="utf-8") as f:
        for line in f:
            if line.strip() and not NOISE.match(line):
                out.write(line)


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    cmd, rest = sys.argv[1], sys.argv[2:]
    if cmd == "strings":
        cmd_strings(rest)
    elif cmd == "annotate" and len(rest) == 2:
        cmd_annotate(*rest)
    elif cmd == "condense" and len(rest) == 1:
        cmd_condense(rest[0])
    else:
        sys.exit(__doc__)
