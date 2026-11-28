import sqlite3
import json
import os
from pathlib import Path

APP = Path(os.environ["APPDATA"]) / "Cursor" / "User" / "globalStorage"
DB = APP / "state.vscdb"
ROOT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz")
OUT = ROOT / ".tmp_glass_projects"
OUT.mkdir(exist_ok=True)

KEYS = [
    "glass.localAgentProjects.v1",
    "glass.localAgentProjectMembership.v1",
    "glass.cloudAgentProjects.v1",
    "glass.cloudAgentProjectMembership.v1",
    "cursor/glass.additionalProjects",
    "cursor/glass.removedProjects",
    "composer.composerHeaders",
    "workspaceMetadata.entries",
]

con = sqlite3.connect(str(DB))
cur = con.cursor()

for key in KEYS:
    row = cur.execute("SELECT value FROM ItemTable WHERE key=?", (key,)).fetchone()
    if not row:
        print(f"MISSING {key}")
        continue
    val = row[0]
    text = val.decode("utf-8", errors="replace") if isinstance(val, bytes) else str(val)
    safe = key.replace("/", "__")
    path = OUT / f"{safe}.json"
    path.write_text(text, encoding="utf-8")
    print(f"\n==== {key} ({len(text)} chars) ====")
    try:
        data = json.loads(text)
    except Exception as e:
        print("json fail", e)
        print(text[:1500])
        continue

    # Search for names
    blob = json.dumps(data)
    for needle in ["GO_ADDON_DEV", "ADDON_DEV", "Live", "SPZ", "StableProjectorz", "GO_ADDON"]:
        if needle.lower() in blob.lower():
            print(f"  CONTAINS '{needle}'")

    # Print structure summaries
    if isinstance(data, dict):
        print("dict keys:", list(data.keys())[:30])
        # if projects list
        for k, v in data.items():
            if isinstance(v, list) and v:
                print(f"  list '{k}' len={len(v)}")
                for item in v[:40]:
                    if isinstance(item, dict):
                        name = item.get("name") or item.get("title") or item.get("label") or item.get("displayName")
                        pathv = item.get("path") or item.get("uri") or item.get("rootPath") or item.get("workspaceUri")
                        pid = item.get("id") or item.get("projectId")
                        print(f"    name={name!r} id={pid!r} path={pathv!r}")
                    else:
                        print("   ", item)
            elif isinstance(v, dict) and len(v) < 50:
                # membership maps
                print(f"  dict '{k}' keys sample:", list(v.keys())[:15])
    elif isinstance(data, list):
        print("list len", len(data))
        for item in data[:50]:
            if isinstance(item, dict):
                name = item.get("name") or item.get("title") or item.get("label") or item.get("displayName")
                pathv = item.get("path") or item.get("uri") or item.get("rootPath")
                print(f"  name={name!r} path={pathv!r} keys={list(item.keys())[:12]}")

# Also grep composer headers for relevant titles
row = cur.execute("SELECT value FROM ItemTable WHERE key=?", ("composer.composerHeaders",)).fetchone()
if row:
    text = row[0].decode("utf-8", errors="replace") if isinstance(row[0], bytes) else str(row[0])
    data = json.loads(text)
    # structure unknown - search titles
    def walk(o, path=""):
        if isinstance(o, dict):
            title = o.get("name") or o.get("title") or o.get("label")
            if title and any(x in str(title) for x in ["GO_ADDON", "Live", "SPZ", "ADDON_DEV", "Stable"]):
                print(f"HEADER HIT path={path} title={title!r} keys={list(o.keys())[:15]}")
            for k, v in o.items():
                walk(v, path + "/" + str(k)[:40])
        elif isinstance(o, list):
            for i, v in enumerate(o[:5000]):
                walk(v, path + f"[{i}]")
    print("\n==== composer header title hits ====")
    walk(data)

con.close()
