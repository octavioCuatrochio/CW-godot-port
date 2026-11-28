#!/usr/bin/env python3
"""Mirror public CDN files (one URL per line in the given list) into ~/Desktop/CW/Unity/_cdn/<path after /standalone/>.
Static content only (bundles, images); no account data is sent. Idempotent; 404s are recorded in _cdn/missing.txt.
  python3 -I _tools/fetch_cdn_urls.py <url-list.txt>"""
import sys, time, urllib.error, urllib.request
from pathlib import Path
ROOT = Path.home() / "Desktop/CW/Unity/_cdn"; UA = {"User-Agent": "UnityPlayer/4.1.5f1"}
urls = [u.strip() for u in Path(sys.argv[1]).read_text().splitlines() if u.strip()]
missing = []; got = 0; nbytes = 0
for u in urls:
    rel = u.split("/standalone/", 1)[1]; dst = ROOT / rel
    if dst.exists() and dst.stat().st_size > 0: continue
    dst.parent.mkdir(parents=True, exist_ok=True)
    for attempt in range(3):
        try:
            with urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=120) as r: data = r.read()
            dst.write_bytes(data); got += 1; nbytes += len(data); break
        except urllib.error.HTTPError as e:
            missing.append(f"{e.code} {u}"); break
        except Exception as e:
            if attempt == 2: missing.append(f"ERR {type(e).__name__} {u}")
            time.sleep(2)
mf = ROOT / "missing.txt"   # merged with earlier runs' list (one line per URL)
old = mf.read_text().splitlines() if mf.exists() else []
mf.write_text("\n".join(sorted(set(l for l in old + missing if l.strip()))) + "\n")
print(f"downloaded {got} files, {nbytes/1e6:.1f} MB; missing {len(missing)} (see {ROOT/'missing.txt'})")
