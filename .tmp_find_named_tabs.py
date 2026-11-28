import sqlite3, json, os, re
from pathlib import Path

DB = Path(os.environ["APPDATA"]) / "Cursor/User/globalStorage/state.vscdb"
ROOT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz")
con = sqlite3.connect(str(DB))
cur = con.cursor()

# 1) Dump all localAgentProjects with StableProjectorz / SPZ / ADDON / Live in name or workspace
projects = json.loads(cur.execute("SELECT value FROM ItemTable WHERE key='glass.localAgentProjects.v1'").fetchone()[0])
print("=== localAgentProjects matching ===")
for p in projects:
    blob = json.dumps(p)
    if any(x.lower() in blob.lower() for x in ["stableprojectorz", "go_addon", "addon_dev", "\"live\"", "spz", "DRIVE_DOWNLOADS/Stable"]):
        print(json.dumps(p, indent=2)[:800])
        print("---")

# 2) Exact name search across ALL ItemTable values (keys only listing for size, sample values)
needles = ["GO_ADDON_DEV", "GO ADDON DEV", "GO_ADDON", "ADDON_DEV", "\"Live\"", "name\":\"Live", "name\":\"SPZ", "SPZ_GO"]
print("\n=== DB value scans ===")
rows = cur.execute("SELECT key, value FROM ItemTable").fetchall()
for needle in needles:
    nlow = needle.lower()
    hits = []
    for k, v in rows:
        if isinstance(v, bytes):
            try:
                t = v.decode("utf-8")
            except Exception:
                continue
        else:
            t = str(v)
        if nlow in t.lower():
            # extract context
            idx = t.lower().find(nlow)
            ctx = t[max(0, idx - 80) : idx + 120]
            hits.append((k, ctx.replace("\n", " ")))
    print(f"\nneedle {needle!r}: {len(hits)} hits")
    for k, ctx in hits[:12]:
        print(f"  KEY {k}")
        print(f"    ...{ctx}...")

# 3) workspaceMetadata full
wm = cur.execute("SELECT value FROM ItemTable WHERE key='workspaceMetadata.entries'").fetchone()
if wm:
    print("\n=== workspaceMetadata ===")
    print(wm[0] if isinstance(wm[0], str) else wm[0].decode("utf-8", errors="replace"))

# 4) additionalProjects full
ap = cur.execute("SELECT value FROM ItemTable WHERE key='cursor/glass.additionalProjects'").fetchone()
print("\n=== additionalProjects ===")
print(ap[0] if isinstance(ap[0], str) else ap[0].decode("utf-8", errors="replace"))

# 5) composer names containing Live / SPZ / ADDON / GO
headers = json.loads(cur.execute("SELECT value FROM ItemTable WHERE key='composer.composerHeaders'").fetchone()[0])
print("\n=== composer names of interest ===")
for c in headers.get("allComposers", []):
    name = c.get("name") or ""
    if any(x in name for x in ["Live", "SPZ", "ADDON", "GO_", "Workspace", "workspace", "Repo", "repo"]):
        print(f"  {name!r}  workspace={c.get('workspaceIdentifier') or c.get('workspace')} id={c.get('composerId')}")

con.close()
