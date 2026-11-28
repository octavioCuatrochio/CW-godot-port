#!/usr/bin/env python3
"""Extract the Unity AssetBundles recorded by the port's WebArchive (CW_Godot/data/server/archive.jsonl).

For each recorded response whose body is a bundle (`UnityWeb`/`UnityRaw` header), export it with the patched AssetRipper
(Unity-project mode) and write CW_Godot/data/webbundles/<sha1>/{index.json, <asset files>}.
The sha1 is of the bytes the game received, which is how `LocalContent.FromMemory` identifies a downloaded bundle.

Run:  python3 -I _tools/extract_web_bundles.py      (from ~/Desktop/CW; idempotent, skips bundles already extracted)
      python3 -I _tools/extract_web_bundles.py --fetch-missing <godot log>
          first downloads every public CDN file (cdn-01.contractwarsgame.com) that a replay run logged as
          "offline: no recorded response" and appends it to the archive. No account data is sent (static files).
"""
import base64, hashlib, json, re, shutil, subprocess, sys, time, urllib.error, urllib.parse, urllib.request
from pathlib import Path

CW = Path.home() / "Desktop/CW"
ARCHIVE = CW / "CW_Godot/data/server/archive.jsonl"
OUT = CW / "CW_Godot/data/webbundles"
WORK = CW / "Unity/_bundles_web"
AR = CW / "_tools/AssetRipper_patched"
PORT = 7779


def post(path, **form):
    data = urllib.parse.urlencode(form).encode()
    with urllib.request.urlopen(urllib.request.Request(f"http://localhost:{PORT}{path}", data=data), timeout=600) as r:
        return r.status


CDN = "cdn-01.contractwarsgame.com"


def fetch_missing(log):
    urls = []
    for m in re.finditer(r"offline: no recorded response for (\S+)", Path(log).read_text(errors="ignore")):
        u = m.group(1)
        if u.startswith(CDN + "/") and ("http://" + u) not in urls:
            urls.append("http://" + u)
    print(f"{len(urls)} missing CDN files")
    with ARCHIVE.open("a") as out:
        for u in urls:
            try:
                with urllib.request.urlopen(urllib.request.Request(u, headers={"User-Agent": "UnityPlayer/4.1.5f1"}), timeout=60) as r:
                    data, status, msg = r.read(), r.status, r.reason
            except urllib.error.HTTPError as e:
                data, status, msg = e.read(), e.code, e.reason
            out.write(json.dumps({"method": "GET", "url": u, "body": "", "status": status, "message": msg, "headers": [],
                                  "data": base64.b64encode(data).decode()}) + "\n")
            print(f"  {status} {len(data):>9} {u}")


def main():
    if len(sys.argv) == 3 and sys.argv[1] == "--fetch-missing":
        fetch_missing(sys.argv[2])
    bundles = {}
    for line in ARCHIVE.read_text().splitlines():
        if not line.strip():
            continue
        try:
            e = json.loads(line)
        except json.JSONDecodeError:
            continue   # line cut off by an interrupted run
        data = base64.b64decode(e["data"])
        if data[:8] in (b"UnityWeb", b"UnityRaw"):
            bundles[hashlib.sha1(data).hexdigest()] = (e["url"], data)
    todo = {h: v for h, v in bundles.items() if not (OUT / h / "index.json").exists()}
    print(f"{len(bundles)} recorded bundles, {len(todo)} to extract")
    if not todo:
        return
    WORK.mkdir(exist_ok=True)
    proc = subprocess.Popen([str(AR / "AssetRipper.GUI.Free"), "--headless", "--port", str(PORT)], cwd=AR,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        for _ in range(120):
            try:
                urllib.request.urlopen(f"http://localhost:{PORT}/", timeout=2); break
            except Exception:
                time.sleep(0.5)
        for h, (url, data) in todo.items():
            name = Path(urllib.parse.urlparse(url).path).stem
            src = WORK / h / (name + ".unity3d"); src.parent.mkdir(parents=True, exist_ok=True); src.write_bytes(data)
            exp = WORK / h / "export"; shutil.rmtree(exp, ignore_errors=True)
            post("/Reset"); post("/LoadFile", Path=str(src)); post("/Export/UnityProject", Path=str(exp))
            assets = []
            dst = OUT / h; dst.mkdir(parents=True, exist_ok=True)
            root = exp / "ExportedProject/Assets"
            for f in sorted(root.rglob("*")):
                if f.suffix.lower() in (".png", ".jpg", ".tga") and f.is_file():
                    shutil.copy(f, dst / f.name)
                    assets.append({"kind": "texture", "name": f.stem, "file": f.name})
            # main asset: the AssetBundle object's m_MainAsset (class 142); a single-asset bundle's only asset otherwise
            main = None
            for f in root.rglob("*.asset"):
                t = f.read_text(errors="ignore")
                if "AssetBundle:" in t:
                    m = re.search(r"m_MainAsset:\s*\n\s*preloadIndex: \d+\s*\n\s*preloadSize: \d+\s*\n\s*asset: \{fileID: (-?\d+)", t)
                    main = m.group(1) if m else None
            if len(assets) == 1:
                assets[0]["main"] = True
            elif assets:
                print(f"  {name}: {len(assets)} assets, main asset fileID {main} (not mapped yet)")
            (dst / "index.json").write_text(json.dumps({"url": url, "name": name, "assets": assets}, indent=1))
            print(f"  {name}: {[a['name'] for a in assets]}")
    finally:
        proc.terminate()


if __name__ == "__main__":
    sys.exit(main())
