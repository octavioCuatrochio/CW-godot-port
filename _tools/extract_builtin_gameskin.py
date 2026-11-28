#!/usr/bin/env python3
"""Unity's built-in game GUISkin ("GameSkin": what GUI.skin is when the game sets none) from the original client's
`CWClient_Data/Resources/unity default resources` -> CW_Godot/data/unity/builtin_gameskin.json.

The serialized object follows its name: m_Font (PPtr), then the GUIStyles in GUISkin field order (box, button, toggle,
label, textField, textArea, window, horizontalSlider ... ScrollView), then m_CustomStyles. Unity 4 GUIStyle layout
(little endian, strings length-prefixed and padded to 4):
  m_Name; 8 states (normal, hover, active, focused, onNormal, onHover, onActive, onFocused) = background PPtr
  (fileID, pathID int32) + text colour (4 float); m_Border/m_Margin/m_Padding/m_Overflow (4 int each: left, right,
  top, bottom); m_Font PPtr; m_FontSize, m_FontStyle, m_Alignment (int); m_WordWrap, m_RichText (bool, padded);
  m_TextClipping, m_ImagePosition (int); m_ContentOffset (2 float); m_FixedWidth, m_FixedHeight (float);
  m_StretchWidth, m_StretchHeight (bool, padded).
Check: each record is 4 + len(name) + pad + 312 bytes (box 316, toggle 320), and the names come out in field order.
Backgrounds: the referenced built-in Texture2D objects -> data/unity/builtin_gameskin/<pathID>.png.
  _tools/venv/bin/python -I _tools/extract_builtin_gameskin.py [path to 'unity default resources']"""
import json, os, struct, sys, zlib

SRC = sys.argv[1] if len(sys.argv) > 1 else os.path.expanduser(
    "~/.wine/drive_c/Games/CWClient/CWClient_Data/Resources/unity default resources")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "CW_Godot", "data", "unity", "builtin_gameskin.json")
TEX_DIR = os.path.join(os.path.dirname(OUT), "builtin_gameskin")
FIELDS = ["box", "button", "toggle", "label", "textField", "textArea", "window", "horizontalSlider",
          "horizontalSliderThumb", "verticalSlider", "verticalSliderThumb", "horizontalScrollbar",
          "horizontalScrollbarThumb", "horizontalScrollbarLeftButton", "horizontalScrollbarRightButton",
          "verticalScrollbar", "verticalScrollbarThumb", "verticalScrollbarUpButton", "verticalScrollbarDownButton",
          "scrollView"]
STATES = ["normal", "hover", "active", "focused", "onNormal", "onHover", "onActive", "onFocused"]


def read_string(b, j):
    n = struct.unpack_from("<i", b, j)[0]
    s = b[j + 4:j + 4 + n].decode("utf-8")
    return s, j + 4 + n + (-n % 4)


def read_style(b, j):
    st = {}
    st["name"], j = read_string(b, j)
    for s in STATES:
        fid, pid = struct.unpack_from("<ii", b, j)
        st[s] = {"background": pid if pid else None, "textColor": [round(c, 6) for c in struct.unpack_from("<4f", b, j + 8)]}
        j += 24
    for r in ("border", "margin", "padding", "overflow"):
        st[r] = list(struct.unpack_from("<4i", b, j)); j += 16   # left, right, top, bottom
    fid, pid = struct.unpack_from("<ii", b, j); st["font"] = pid if pid else None; j += 8
    st["fontSize"], st["fontStyle"], st["alignment"] = struct.unpack_from("<3i", b, j); j += 12
    st["wordWrap"], st["richText"] = bool(b[j]), bool(b[j + 1]); j += 4
    st["clipping"], st["imagePosition"] = struct.unpack_from("<2i", b, j); j += 8
    st["contentOffset"] = list(struct.unpack_from("<2f", b, j)); j += 8
    st["fixedWidth"], st["fixedHeight"] = struct.unpack_from("<2f", b, j); j += 8
    st["stretchWidth"], st["stretchHeight"] = bool(b[j]), bool(b[j + 1]); j += 4
    return st, j


def object_table(b):
    """serialized file v9 (Unity 4.1 player, no type trees): big-endian header (metadata size, file size, version,
    data offset, endianness), then unity version string, platform, type count (0), one int, object count and 20-byte
    entries (pathID, byte start, byte size, typeID, classID int16, isDestroyed int16)"""
    ver, data_off = struct.unpack_from(">I", b, 8)[0], struct.unpack_from(">I", b, 12)[0]
    if ver != 9:
        sys.exit(f"serialized file version {ver}, expected 9")
    j = b.index(b"\0", 20) + 1 + 4 + 4 + 4
    n = struct.unpack_from("<i", b, j)[0]; j += 4
    objs = {}
    for _ in range(n):
        pid, st, sz, _tid, cid, _d = struct.unpack_from("<iIIihh", b, j); j += 20
        objs[pid] = (data_off + st, sz, cid)
    return objs


def read_texture(b, objs, pid):
    """Unity 4.1 Texture2D: m_Name, m_Width, m_Height, m_CompleteImageSize, m_TextureFormat, m_MipMap/m_IsReadable/
    m_ReadAllowed (padded), m_ImageCount, m_TextureDimension, m_TextureSettings (filter, aniso, mip bias, wrap),
    m_LightmapFormat, m_ColorSpace, image data (size + bytes, rows bottom-up). Formats used here: 2 ARGB4444 (16-bit
    words, nibbles A R G B high to low), 5 ARGB32 (bytes A R G B). Check: the data ends at the object size (up to 3 bytes of alignment padding)."""
    o, size, cid = objs[pid]
    if cid != 28:
        sys.exit(f"path ID {pid} is class {cid}, not Texture2D")
    name, j = read_string(b, o)
    w, h, _cis, fmt = struct.unpack_from("<4i", b, j); j += 16 + 4 + 16
    _bias, _wrap, _lmf, _cs, dsz = struct.unpack_from("<f4i", b, j); j += 20
    if not 0 <= size - (j + dsz - o) < 4:   # objects are padded to 4 bytes
        sys.exit(f"layout check failed for texture {pid} {name!r}")
    d = b[j:j + dsz]; rows = []
    for y in range(h - 1, -1, -1):   # PNG rows top-down
        row = bytearray()
        for x in range(w):
            i = y * w + x
            if fmt == 2:
                v = struct.unpack_from("<H", d, i * 2)[0]
                a, r, g, bl = (v >> 12) & 15, (v >> 8) & 15, (v >> 4) & 15, v & 15
                row += bytes((r * 17, g * 17, bl * 17, a * 17))
            elif fmt == 5:
                a, r, g, bl = d[i * 4:i * 4 + 4]; row += bytes((r, g, bl, a))
            else:
                sys.exit(f"texture {pid} {name!r}: format {fmt} not handled")
        rows.append(bytes(row))
    return name, w, h, rows


def png(w, h, rows):
    def chunk(t, data):
        return struct.pack(">I", len(data)) + t + data + struct.pack(">I", zlib.crc32(t + data) & 0xffffffff)
    raw = b"".join(b"\0" + r for r in rows)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b"")


def main():
    b = open(SRC, "rb").read()
    i = b.find(b"\x08\x00\x00\x00GameSkin\x00\x00\x00\x00")
    if i < 0:
        sys.exit("GameSkin not found")
    j = i + 12   # after the m_Name "GameSkin" (length prefix + 8 bytes)
    fid, pid = struct.unpack_from("<ii", b, j); font = pid if pid else None; j += 8
    skin = {"font": font}
    for f in FIELDS:
        st, j2 = read_style(b, j)
        if not st["name"] or not st["name"].replace(" ", "").isalnum():
            sys.exit(f"layout check failed at {f}: name {st['name']!r}")
        skin[f] = st; j = j2
    n = struct.unpack_from("<i", b, j)[0]; j += 4
    if not 0 <= n < 200:
        sys.exit(f"layout check failed: {n} custom styles")
    custom = []
    for _ in range(n):
        st, j = read_style(b, j); custom.append(st)
    skin["customStyles"] = custom
    # the style backgrounds: built-in Texture2D objects of the same file, by path ID
    os.makedirs(TEX_DIR, exist_ok=True)
    objs = object_table(b)
    ids = sorted({st[s]["background"] for st in [skin[f] for f in FIELDS] + custom for s in STATES if st[s]["background"]})
    for pid in ids:
        name, w, h, rgba = read_texture(b, objs, pid)
        open(os.path.join(TEX_DIR, f"{pid}.png"), "wb").write(png(w, h, rgba))
    print(f"{TEX_DIR}: {len(ids)} background textures")
    json.dump(skin, open(OUT, "w"), indent=1)
    print(f"{OUT}: {len(FIELDS)} styles + {n} custom; " +
          ", ".join(f"{f}={skin[f]['name']}" for f in FIELDS[:6]) +
          f"; label normal text {skin['label']['normal']['textColor']} size {skin['label']['fontSize']}")


if __name__ == "__main__":
    main()
