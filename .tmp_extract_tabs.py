import sqlite3
import os
import json
import re
from pathlib import Path

APP = Path(os.environ["APPDATA"]) / "Cursor" / "User" / "workspaceStorage"
OLD = APP / "3a047d2cb947460e7bfac0bb7585e335" / "state.vscdb"
CUR = APP / "d5f70c7bc603fb197f708567193505a7" / "state.vscdb"
WAL = APP / "3a047d2cb947460e7bfac0bb7585e335" / "state.vscdb-wal"


def dump_db(db_path: Path, label: str):
    print(f"\n==== {label}: {db_path} exists={db_path.exists()} size={db_path.stat().st_size if db_path.exists() else 0}")
    if not db_path.exists():
        return
    # Copy to temp to avoid lock issues
    tmp = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz") / f".tmp_{label}.vscdb"
    data = db_path.read_bytes()
    # Also try merging WAL by opening with sqlite if possible; for safety copy main only
    tmp.write_bytes(data)
    con = sqlite3.connect(str(tmp))
    cur = con.cursor()
    try:
        rows = cur.execute("SELECT key, value FROM ItemTable").fetchall()
    except Exception as e:
        print("read failed:", e)
        con.close()
        return
    print(f"keys: {len(rows)}")
    interesting = []
    for k, v in rows:
        kl = (k or "").lower()
        if any(s in kl for s in ["editor", "backup", "history", "opened", "tabs", "group", "part", "layout", "memento", "files.entries"]):
            interesting.append(k)
    for k in sorted(interesting):
        print(" KEY:", k)

    def as_text(v):
        if isinstance(v, bytes):
            return v.decode("utf-8", errors="replace")
        return str(v)

    # Prefer keys that hold open editors
    prefer = [
        "memento/workbench.parts.editor",
        "history.entries",
        "workbench.explorer.treeViewState",
        "aiService.generations",
        "composer.composerData",
    ]
    for key in prefer:
        row = cur.execute("SELECT value FROM ItemTable WHERE key=?", (key,)).fetchone()
        if not row:
            continue
        text = as_text(row[0])
        out = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz") / f".tmp_{label}_{key.replace('/', '_')}.json"
        out.write_text(text, encoding="utf-8", errors="replace")
        print(f" wrote {out.name} ({len(text)} chars)")
        # Extract file URIs
        uris = sorted(set(re.findall(r'file:///[^"\\\s]+', text)))
        print(f"  file URIs found: {len(uris)}")
        for u in uris[:80]:
            print("   ", u[:200])

    # Also scan all values for open editors / resource URIs under StableProjectorz
    hits = []
    for k, v in rows:
        text = as_text(v)
        if "StableProjectorz" in text or "workbench.editor" in text or "editors" in (k or "").lower():
            if any(x in text for x in [".cs", ".md", ".py", ".json", "Assets/", "docs/"]):
                uris = re.findall(r'(?:file:///[^"\\]+|vscode-file://[^"\\]+)', text)
                if uris or "StableProjectorz" in text:
                    hits.append((k, len(text), len(uris)))
    print("\n hit keys:")
    for h in sorted(hits, key=lambda x: -x[1])[:40]:
        print(" ", h)

    con.close()


dump_db(OLD, "old_d")
dump_db(CUR, "cur_f")

# Also try reading WAL as text for URIs (best-effort)
if WAL.exists():
    raw = WAL.read_bytes()
    text = raw.decode("utf-8", errors="ignore")
    uris = sorted(set(re.findall(r'file:///d%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/[^"\\\x00]+', text)))
    print(f"\n==== WAL URI hits: {len(uris)}")
    for u in uris[:100]:
        print(" ", u)
