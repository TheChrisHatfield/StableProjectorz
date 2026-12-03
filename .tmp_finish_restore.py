import json
import sqlite3
import shutil
from pathlib import Path

ROOT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz")
info = json.loads((ROOT / ".tmp_restored_tabs.json").read_text(encoding="utf-8"))
remaining = info["all_existing"][40:]  # already opened first 40

# Open remaining via cursor
import subprocess
cursor = r"C:\Users\YoDaddy\AppData\Local\Programs\cursor\resources\app\bin\cursor.CMD"
BATCH = 15
for i in range(0, len(remaining), BATCH):
    batch = remaining[i : i + BATCH]
    print(f"opening batch {i}-{i+len(batch)}")
    subprocess.run([cursor, "-r"] + batch, check=False)

# Inject remapped editor memento + history into NEW workspace DB
APP = Path.home() / "AppData/Roaming/Cursor/User/workspaceStorage"
NEW = APP / "d5f70c7bc603fb197f708567193505a7"
OLD = APP / "3a047d2cb947460e7bfac0bb7585e335"

# Read remapped editor state
remapped_editor = (ROOT / ".tmp_key_memento_workbench.parts.editor.REMAPPED.json").read_text(encoding="utf-8")

# Remap history.entries
hist = (ROOT / ".tmp_key_history.entries.json").read_text(encoding="utf-8")
hist = hist.replace(
    "file:///d%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
    "file:///f%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
)
hist = hist.replace(
    "/d:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
    "/f:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
)

# Remap textFileEditor memento too
tfe_path = ROOT / ".tmp_key_memento_workbench.editors.files.textFileEditor.json"
tfe = tfe_path.read_text(encoding="utf-8") if tfe_path.exists() else None
if tfe:
    tfe = tfe.replace(
        "file:///d%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
        "file:///f%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
    )
    tfe = tfe.replace(
        "/d:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
        "/f:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
    )
    tfe = tfe.replace(
        r"d:\\DRIVE_DOWNLOADS\\Stable_Projectoz_Dev_Build\\",
        r"f:\\DRIVE_DOWNLOADS\\Stable_Projectoz_Dev_Build\\",
    )

# Backup new DB then upsert keys
db = NEW / "state.vscdb"
backup = NEW / "state.vscdb.pre_tab_restore"
if db.exists() and not backup.exists():
    shutil.copy2(db, backup)

# New workspace may have empty/corrupt DB — recreate ItemTable if needed
con = sqlite3.connect(str(db))
cur = con.cursor()
cur.execute("CREATE TABLE IF NOT EXISTS ItemTable (key TEXT UNIQUE ON CONFLICT REPLACE, value BLOB)")
updates = {
    "memento/workbench.parts.editor": remapped_editor,
    "history.entries": hist,
}
if tfe:
    updates["memento/workbench.editors.files.textFileEditor"] = tfe

for k, v in updates.items():
    cur.execute("INSERT OR REPLACE INTO ItemTable (key, value) VALUES (?, ?)", (k, v))
    print(f"upserted {k} ({len(v)} chars)")
con.commit()
con.close()
print(f"Remaining opened: {len(remaining)}")
print("Workspace DB patched. Reload Window to lock tabs in if needed.")
