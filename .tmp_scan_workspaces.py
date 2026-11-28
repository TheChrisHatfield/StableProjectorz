from pathlib import Path
import json
import sqlite3
import os

base = Path(os.environ["APPDATA"]) / "Cursor/User/globalStorage"
print("state files:")
for p in sorted(base.glob("state*")):
    print(f"  {p.name} {p.stat().st_size}")

for p in [base / "state.vscdb", base / "state.vscdb.backup"]:
    if not p.exists():
        continue
    print(f"\n=== {p.name} ===")
    con = sqlite3.connect(f"file:{p}?mode=ro", uri=True)
    cur = con.cursor()
    row = cur.execute(
        "SELECT value FROM ItemTable WHERE key=?",
        ("cursor/glass.additionalProjects",),
    ).fetchone()
    if row:
        t = row[0].decode() if isinstance(row[0], bytes) else row[0]
        print("additionalProjects:", t)
    # scan for GO_ADDON_DEV in any value
    for key, val in cur.execute("SELECT key, value FROM ItemTable"):
        if not isinstance(val, (bytes, str)):
            continue
        t = val.decode("utf-8", errors="ignore") if isinstance(val, bytes) else val
        if "GO_ADDON_DEV" in t or "ADDON_DEV" in t:
            if "terminal.history" in key:
                continue
            print("HIT", key)
    con.close()

print("\n=== code-workspace names (shallow) ===")
for drive in ["F:/DRIVE_DOWNLOADS", "D:/DRIVE_DOWNLOADS", "E:/DRIVE_DOWNLOADS"]:
    root = Path(drive)
    if not root.exists():
        continue
    for child in root.iterdir():
        if not child.is_dir():
            continue
        for p in child.glob("*.code-workspace"):
            try:
                data = json.loads(p.read_text(encoding="utf-8"))
            except Exception:
                continue
            names = [f.get("name") for f in data.get("folders") or [] if isinstance(f, dict)]
            print(p, names)
        # one level deeper
        try:
            for sub in child.iterdir():
                if sub.is_dir():
                    for p in sub.glob("*.code-workspace"):
                        try:
                            data = json.loads(p.read_text(encoding="utf-8"))
                        except Exception:
                            continue
                        names = [f.get("name") for f in data.get("folders") or [] if isinstance(f, dict)]
                        print(p, names)
        except Exception:
            pass
