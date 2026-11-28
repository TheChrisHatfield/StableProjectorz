import json
import re
import urllib.parse
import subprocess
import shutil
import sqlite3
from pathlib import Path

ROOT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz")
MEMENTO = ROOT / ".tmp_key_memento_workbench.parts.editor.json"
OUT_LIST = ROOT / ".tmp_restored_tabs.txt"
OUT_JSON = ROOT / ".tmp_restored_tabs.json"
OUT_MISSING = ROOT / ".tmp_restored_tabs_missing.txt"

OLD_PREFIX = "d:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/"
NEW_PREFIX = "F:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/"
OLD_URI = "file:///d%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/"
NEW_URI = "file:///f%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/"


def uri_to_path(uri: str) -> str:
    # file:///d%3A/... or file:///d:/...
    u = uri
    if u.startswith("file:///"):
        u = u[len("file:///") :]
    u = urllib.parse.unquote(u)
    # /d:/foo -> d:/foo
    if re.match(r"^/[a-zA-Z]:/", u):
        u = u[1:]
    return u.replace("/", "\\")


def remap_path(path: str) -> str:
    p = path.replace("/", "\\")
    low = p.lower()
    old = r"d:\drive_downloads\stable_projectoz_dev_build\stableprojectorz"
    new = r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz"
    if low.startswith(old):
        return new + p[len(old) :]
    # sibling paths under Dev_Build (Context_Ref, TEST_ADDONS)
    old_root = r"d:\drive_downloads\stable_projectoz_dev_build"
    new_root = r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build"
    if low.startswith(old_root):
        return new_root + p[len(old_root) :]
    return p


text = MEMENTO.read_text(encoding="utf-8")
data = json.loads(text)

# Walk editors in leaf order
editors = data["editorpart.state"]["serializedGrid"]["root"]["data"][0]["data"]["editors"]
mru = data["editorpart.state"]["serializedGrid"]["root"]["data"][0]["data"].get("mru", [])

paths_in_order = []
for ed in editors:
    val = ed.get("value", "")
    try:
        inner = json.loads(val)
    except Exception:
        continue
    uri = None
    if "resource" in inner:
        uri = inner["resource"]
    elif "resourceJSON" in inner:
        rj = inner["resourceJSON"]
        uri = rj.get("external") or ("file://" + rj.get("path", ""))
    if not uri:
        continue
    win_path = remap_path(uri_to_path(uri))
    paths_in_order.append(win_path)

# Prefer MRU order for opening (most recent first), unique
ordered = []
seen = set()
for idx in mru:
    if 0 <= idx < len(paths_in_order):
        p = paths_in_order[idx]
        k = p.lower()
        if k not in seen:
            seen.add(k)
            ordered.append(p)
for p in paths_in_order:
    k = p.lower()
    if k not in seen:
        seen.add(k)
        ordered.append(p)

existing = []
missing = []
for p in ordered:
    if Path(p).exists():
        existing.append(p)
    else:
        missing.append(p)

# Skip noisy .meta unless user wants everything — keep them if they were open
# Cap open count to keep UI usable; still list all
OPEN_CAP = 40
to_open = existing[:OPEN_CAP]

OUT_LIST.write_text("\n".join(existing), encoding="utf-8")
OUT_MISSING.write_text("\n".join(missing), encoding="utf-8")
OUT_JSON.write_text(
    json.dumps(
        {
            "total_old_tabs": len(paths_in_order),
            "unique": len(ordered),
            "existing": len(existing),
            "missing": len(missing),
            "opening": to_open,
            "all_existing": existing,
            "missing_paths": missing,
        },
        indent=2,
    ),
    encoding="utf-8",
)

print(f"Old tabs: {len(paths_in_order)} unique={len(ordered)}")
print(f"Existing on F:: {len(existing)}  missing: {len(missing)}")
print(f"Opening first {len(to_open)} (MRU-first)")
for p in to_open[:15]:
    print(" ", p)
if len(to_open) > 15:
    print(f"  ... +{len(to_open)-15} more")

# Find cursor CLI
candidates = [
    shutil.which("cursor"),
    r"C:\Users\YoDaddy\AppData\Local\Programs\cursor\Cursor.exe",
    r"C:\Users\YoDaddy\AppData\Local\Programs\Cursor\Cursor.exe",
]
cursor = next((c for c in candidates if c and Path(c).exists()), None)
if not cursor:
    # try common install
    for c in candidates:
        print(" missing candidate", c)
    raise SystemExit("cursor CLI/exe not found")

# Open in reuse-window
cmd = [cursor, "-r"] + to_open
print("\nRunning:", cursor, "-r", f"<{len(to_open)} files>")
# Avoid huge argv issues: open in batches of 15
BATCH = 15
for i in range(0, len(to_open), BATCH):
    batch = to_open[i : i + BATCH]
    subprocess.run([cursor, "-r"] + batch, check=False)

# Also remapped memento for optional DB inject
remapped = text
remapped = remapped.replace(
    "file:///d%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/",
    "file:///f%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/",
)
remapped = remapped.replace(
    "file:///d%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
    "file:///f%3A/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
)
remapped = remapped.replace(
    "/d:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/",
    "/f:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/",
)
remapped = remapped.replace(
    "/d:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
    "/f:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/",
)
remapped = remapped.replace(
    r"d:\\DRIVE_DOWNLOADS\\Stable_Projectoz_Dev_Build\\",
    r"f:\\DRIVE_DOWNLOADS\\Stable_Projectoz_Dev_Build\\",
)
(ROOT / ".tmp_key_memento_workbench.parts.editor.REMAPPED.json").write_text(remapped, encoding="utf-8")
print("Wrote remapped memento")
print("DONE")
