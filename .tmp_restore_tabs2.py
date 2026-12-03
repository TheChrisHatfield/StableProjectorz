import sqlite3
import os
import json
import re
import urllib.parse
from pathlib import Path

APP = Path(os.environ["APPDATA"]) / "Cursor" / "User" / "workspaceStorage"
OLD_DIR = APP / "3a047d2cb947460e7bfac0bb7585e335"
OLD = OLD_DIR / "state.vscdb"
WAL = OLD_DIR / "state.vscdb-wal"
ROOT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz")
OUT = ROOT / ".tmp_restored_tabs.json"
LIST = ROOT / ".tmp_restored_tabs.txt"

# Copy DB + WAL so sqlite can checkpoint
tmp = ROOT / ".tmp_old_full.vscdb"
tmp_wal = ROOT / ".tmp_old_full.vscdb-wal"
tmp.write_bytes(OLD.read_bytes())
if WAL.exists():
    tmp_wal.write_bytes(WAL.read_bytes())

con = sqlite3.connect(str(tmp))
# Try to checkpoint WAL into main
try:
    con.execute("PRAGMA wal_checkpoint(FULL)")
except Exception as e:
    print("checkpoint:", e)
cur = con.cursor()
rows = {k: v for k, v in cur.execute("SELECT key, value FROM ItemTable").fetchall()}
print("keys after checkpoint:", len(rows))

# Dump editor-related keys fully
for key in [
    "memento/workbench.editors.files.textFileEditor",
    "memento/workbench.parts.editor",
    "history.entries",
]:
    if key in rows:
        text = rows[key] if isinstance(rows[key], str) else rows[key].decode("utf-8", errors="replace")
        p = ROOT / f".tmp_key_{key.replace('/', '_')}.json"
        p.write_text(text, encoding="utf-8")
        print(f"{key}: {len(text)} chars -> {p.name}")
    else:
        print(f"{key}: MISSING")

# Extract URIs from textFileEditor + history
texts = []
for key in rows:
    if "editor" in key.lower() or key in ("history.entries",):
        v = rows[key]
        texts.append(v if isinstance(v, str) else v.decode("utf-8", errors="replace"))

blob = "\n".join(texts)
# Also scan WAL raw for parts.editor JSON fragment
if WAL.exists():
    wal_txt = WAL.read_bytes().decode("utf-8", errors="ignore")
    blob += "\n" + wal_txt

uris = set(re.findall(r'file:///[dDfF]%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/[^"\\?\s\x00]+', blob))
# Also catch without trailing junk
clean = []
for u in uris:
    # strip at first control-ish or obvious JSON break
    u2 = re.split(r'[\x00-\x1f]|\{|\}', u)[0]
    u2 = u2.rstrip('\\')
    if u2.endswith((".cs", ".md", ".py", ".json", ".txt", ".ps1", ".bat", ".meta", ".prefab", ".asset", ".mdc", ".yaml", ".yml", ".xml", ".shader", ".compute", ".hlsl", ".uss", ".uxml", ".asmdef", ".csv")):
        clean.append(u2)

# Prefer code/docs over meta noise
def score(u: str) -> tuple:
    path = urllib.parse.unquote(u.replace("file:///", "").replace("%3A", ":"))
    ext = Path(path).suffix.lower()
    pri = 0
    if ext in {".cs", ".md", ".py", ".mdc", ".ps1"}:
        pri = 0
    elif ext in {".json", ".txt", ".yaml", ".yml"}:
        pri = 1
    elif ext == ".meta":
        pri = 9
    else:
        pri = 5
    return (pri, path.lower())

uniq = {}
for u in clean:
    # remap D: -> F:
    u_f = re.sub(r"file:///[dD]%3A/", "file:///f%3A/", u)
    path = urllib.parse.unquote(u_f.replace("file:///", "").replace("%3A", ":"))
    # normalize drive letter
    if path.lower().startswith("d:/drive_downloads/stable_projectoz_dev_build/"):
        path = "F:" + path[1:]
    elif path.lower().startswith("f:/drive_downloads/stable_projectoz_dev_build/"):
        path = "F:" + path[1:]
    path = str(Path(path))
    if Path(path).exists():
        uniq[path.lower()] = path

ranked = sorted(uniq.values(), key=lambda p: score("file:///" + p.replace(":", "%3A").replace("\\", "/")))
# Deduplicate keeping order by score
final = []
seen = set()
for p in ranked:
    k = p.lower()
    if k in seen:
        continue
    seen.add(k)
    # skip .meta unless nothing else
    if p.lower().endswith(".meta"):
        continue
    final.append(p)

print(f"\nRestorable existing files: {len(final)}")
for p in final[:60]:
    print(" ", p)

OUT.write_text(json.dumps({"count": len(final), "files": final}, indent=2), encoding="utf-8")
LIST.write_text("\n".join(final), encoding="utf-8")
print(f"\nWrote {OUT} and {LIST}")
con.close()
