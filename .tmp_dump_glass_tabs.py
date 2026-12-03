import sqlite3
import json
import os
from pathlib import Path

APP = Path(os.environ["APPDATA"]) / "Cursor" / "User" / "globalStorage"
DB = APP / "state.vscdb"
ROOT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz")
OUT = ROOT / ".tmp_glass_tabs"

OLD_WS = "3a047d2cb947460e7bfac0bb7585e335"  # D: Dev_Build
NEW_WS = "d5f70c7bc603fb197f708567193505a7"  # F: Dev_Build

OUT.mkdir(exist_ok=True)

con = sqlite3.connect(str(DB))
cur = con.cursor()
rows = cur.execute(
    "SELECT key, value FROM ItemTable WHERE key LIKE ?",
    ("cursor/glass.tabs.v2/%",),
).fetchall()
print(f"glass.tabs.v2 keys: {len(rows)}")

for key, val in rows:
    if isinstance(val, bytes):
        text = val.decode("utf-8", errors="replace")
    else:
        text = str(val)
    safe = key.replace("/", "__").replace(":", "_")
    p = OUT / f"{safe}.json"
    p.write_text(text, encoding="utf-8")
    print(f"\n=== {key} ({len(text)} chars) ===")
    # pretty preview
    try:
        data = json.loads(text)
        print(json.dumps(data, indent=2)[:2500])
    except Exception:
        print(text[:2500])

# Also search any key mentioning GO_ADDON / Live / SPZ in glass/agent context
hits = cur.execute(
    "SELECT key, length(value) FROM ItemTable WHERE key LIKE '%glass%' OR key LIKE '%agent%tab%' OR key LIKE '%composer%Header%'"
).fetchall()
print("\nrelated keys:")
for k, ln in hits:
    if any(s in k.lower() for s in ["tab", "glass", "header", "composer"]):
        print(f"  {k} len={ln}")

con.close()
