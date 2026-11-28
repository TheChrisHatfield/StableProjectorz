import hashlib
import json
import os
import sqlite3
import subprocess
import time
from pathlib import Path
from urllib.parse import quote

ROOT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build")
SPZ_REPO = ROOT / "StableProjectorz"
TEST_ADDONS = ROOT / "TEST_ADDONS"
GO_ADDON = SPZ_REPO / "Assets" / "StreamingAssets" / "Addons" / "StableProjectorzGO"
BLENDER_BRIDGE = SPZ_REPO / "External" / "Blender_SpzBridge"

DB = Path(os.environ["APPDATA"]) / "Cursor/User/globalStorage/state.vscdb"
STORAGE = Path(os.environ["APPDATA"]) / "Cursor/User/globalStorage/storage.json"


def file_uri(path: Path) -> str:
    # VS Code style: file:///f%3A/foo/bar
    s = path.resolve().as_posix()
    if len(s) >= 2 and s[1] == ":":
        drive = s[0].lower()
        rest = s[2:]
        return f"file:///{drive}%3A{quote(rest, safe='/')}"
    return "file:///" + quote(s, safe="/")


def workspace_id_for_config(config_path: Path) -> str:
    # VS Code/Cursor: MD5 of configPath URI string
    return hashlib.md5(file_uri(config_path).encode("utf-8")).hexdigest()


def write_workspace(path: Path, folders: list[dict]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    data = {"folders": folders, "settings": {}}
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
    print(f"wrote {path}")


# --- Create named workspaces ---
live_ws = SPZ_REPO / "Live.code-workspace"
spz_ws = ROOT / "SPZ.code-workspace"
go_ws = ROOT / "GO_ADDON_DEV.code-workspace"

write_workspace(
    live_ws,
    [{"name": "Live", "path": "."}],
)
write_workspace(
    spz_ws,
    [
        {"name": "SPZ", "path": "StableProjectorz"},
        {"name": "Context_Ref", "path": "Context_Ref"},
    ],
)
go_folders = [{"name": "GO_ADDON_DEV", "path": "StableProjectorz/Assets/StreamingAssets/Addons/StableProjectorzGO"}]
if TEST_ADDONS.exists():
    go_folders.append({"name": "TEST_ADDONS", "path": "TEST_ADDONS"})
if BLENDER_BRIDGE.exists():
    go_folders.append({"name": "Blender_SpzBridge", "path": "StableProjectorz/External/Blender_SpzBridge"})
write_workspace(go_ws, go_folders)

workspaces = [
    ("Live", live_ws, SPZ_REPO),
    ("SPZ", spz_ws, ROOT),
    ("GO_ADDON_DEV", go_ws, ROOT),
]

# --- Build additionalProjects entries ---
now = int(time.time() * 1000)
new_projects = []
recent_entries = []
for name, ws_path, display_root in workspaces:
    wid = workspace_id_for_config(ws_path)
    uri = file_uri(ws_path)
    print(f"{name}: id={wid}")
    print(f"  uri={uri}")
    cfg = {
        "$mid": 1,
        "fsPath": str(ws_path),
        "_sep": 1,
        "external": uri,
        "path": "/" + str(ws_path).replace("\\", "/"),
        "scheme": "file",
    }
    # normalize path drive letter like existing entries
    cfg["path"] = "/" + ws_path.drive.replace(":", ":").upper() + ws_path.as_posix()[2:] if ws_path.drive else cfg["path"]
    # Match hive-code style path: /E:/DRIVE_...
    drive = ws_path.drive  # e.g. F:
    cfg["path"] = f"/{drive[0].upper()}:{ws_path.as_posix()[2:]}"
    cfg["fsPath"] = str(ws_path)

    new_projects.append(
        {
            "type": "workspace",
            "id": f"workspace:{wid}",
            "name": name,
            "lastUsedAt": now,
            "displayPath": str(display_root),
            "workspaceIdentifier": {"id": wid, "configPath": cfg},
        }
    )
    recent_entries.append({"workspace": {"id": wid, "configPath": uri}})

# --- Patch state.vscdb (targeted keys only) ---
backup = DB.with_suffix(".vscdb.pre_named_tabs")
if not backup.exists():
    # don't copy 26GB — skip full backup; write key-level backup instead
    pass

con = sqlite3.connect(str(DB))
cur = con.cursor()

# additionalProjects
row = cur.execute(
    "SELECT value FROM ItemTable WHERE key=?",
    ("cursor/glass.additionalProjects",),
).fetchone()
existing = json.loads(row[0]) if row else []
# Remove prior Live/SPZ/GO_ADDON_DEV if re-running
existing = [p for p in existing if p.get("name") not in {"Live", "SPZ", "GO_ADDON_DEV"}]
merged = new_projects + existing
cur.execute(
    "INSERT OR REPLACE INTO ItemTable (key, value) VALUES (?, ?)",
    ("cursor/glass.additionalProjects", json.dumps(merged)),
)
print(f"additionalProjects now {len(merged)} entries")

# recentlyOpenedPathsList — prepend workspace entries
row = cur.execute(
    "SELECT value FROM ItemTable WHERE key=?",
    ("history.recentlyOpenedPathsList",),
).fetchone()
hist = json.loads(row[0]) if row else {"entries": []}
entries = hist.get("entries") or []
# drop old versions of these workspace URIs
new_uris = {e["workspace"]["configPath"] for e in recent_entries}
entries = [
    e
    for e in entries
    if not (
        isinstance(e, dict)
        and isinstance(e.get("workspace"), dict)
        and e["workspace"].get("configPath") in new_uris
    )
]
hist["entries"] = recent_entries + entries
cur.execute(
    "INSERT OR REPLACE INTO ItemTable (key, value) VALUES (?, ?)",
    ("history.recentlyOpenedPathsList", json.dumps(hist)),
)

# Save a small sidecar backup of what we wrote
sidecar = SPZ_REPO / ".tmp_named_tabs_restore.json"
sidecar.write_text(
    json.dumps({"projects": new_projects, "recent": recent_entries}, indent=2),
    encoding="utf-8",
)

con.commit()
con.close()

# Also update storage.json profileAssociations lightly
try:
    storage = json.loads(STORAGE.read_text(encoding="utf-8"))
    workspaces_map = storage.setdefault("profileAssociations", {}).setdefault("workspaces", {})
    for name, ws_path, _ in workspaces:
        workspaces_map[file_uri(ws_path)] = "__default__profile__"
    STORAGE.write_text(json.dumps(storage, indent=4), encoding="utf-8")
    print("updated storage.json profileAssociations")
except Exception as e:
    print("storage.json update skipped:", e)

# Materialize by opening each workspace briefly in a new window would spam UI.
# Instead write Open-in-Cursor launchers (same pattern as hive-code).
launcher = """@echo off
setlocal
set "WORKSPACE=%~dp0{ws_name}"
set "CURSOR_EXE=%LOCALAPPDATA%\\Programs\\cursor\\Cursor.exe"
if exist "%CURSOR_EXE%" (
  start "" "%CURSOR_EXE%" "%WORKSPACE%"
  exit /b 0
)
where cursor >nul 2>&1
if %errorlevel%==0 (
  start "" cursor "%WORKSPACE%"
  exit /b 0
)
echo Cursor not found.
pause
exit /b 1
"""
(SPZ_REPO / "Open-Live-in-Cursor.bat").write_text(
    launcher.format(ws_name="Live.code-workspace"), encoding="utf-8"
)
(ROOT / "Open-SPZ-in-Cursor.bat").write_text(
    launcher.format(ws_name="SPZ.code-workspace"), encoding="utf-8"
)
(ROOT / "Open-GO_ADDON_DEV-in-Cursor.bat").write_text(
    launcher.format(ws_name="GO_ADDON_DEV.code-workspace"), encoding="utf-8"
)

print("DONE — registered Live / SPZ / GO_ADDON_DEV (no window switch).")
print(f"  {live_ws}")
print(f"  {spz_ws}")
print(f"  {go_ws}")
print("Open Agents project picker or the Open-*-in-Cursor.bat launchers.")
