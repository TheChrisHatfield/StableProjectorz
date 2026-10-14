# SPDX-License-Identifier: MIT
"""
Copy the SPZ GO ZBrush bridge into a user-writable ZBrush scripts folder.

Standalone (does not launch ZBrush): StableProjectorz normally copies the files itself, but this
script mirrors that so the install is reproducible/manual too:

  python install_into_zbrush.py --src <ZBrushBridgeDir> [--dest <ZBrushUserScriptsDir>]

Stdout markers (parsed by SPZ if invoked):
  SPZ_GO_INSTALL_OK: <dest>
  SPZ_GO_INSTALL_FAIL: <reason>

Never targets Program Files — ZBrush keeps user scripts under the user profile / Documents.
"""

from __future__ import annotations

import argparse
import os
import re
import shutil
import sys

SHIP_FILES = ("spz_zbrush_bridge.py", "spz_http.py")
DEST_SUBDIR = "SpzGoBridge"


def find_zbrush_user_scripts() -> str:
    """User-writable ZBrush data folder (Windows). '' when unknown.

    ZBrush 2026 keeps its user data under Public Documents (e.g.
    ``C:\\Users\\Public\\Documents\\ZBrushData2026``), not the personal Documents folder, so search
    there first. We install into a ``SpzGoBridge`` subfolder of the ZBrushData root (writable without
    elevation); the user loads the script once via ZPlugin/ZScript → Python → Load.
    """
    canonical, loose = [], []
    public_docs = os.path.join(os.environ.get("PUBLIC", r"C:\Users\Public"), "Documents")
    home = os.path.expanduser("~")
    for base in (public_docs, os.path.join(home, "Documents"), home):
        if not os.path.isdir(base):
            continue
        try:
            for name in os.listdir(base):
                low = name.lower()
                full = os.path.join(base, name)
                if not os.path.isdir(full):
                    continue
                if low.startswith("zbrushdata"):
                    canonical.append(full)
                elif "zbrush" in low:
                    loose.append(full)
        except OSError:
            pass
    # "ZBrushData<year>" is what ZBrush actually creates; a folder that merely says "zbrush" (a
    # scratch/projects folder) is a last resort. Ranking them together lets a recently touched
    # scratch folder win and the bridge lands somewhere ZBrush never reads.
    if canonical:
        # Highest year wins (2026 before 2025); mtime breaks ties within the same year.
        def year_key(p: str):
            m = re.search(r"zbrushdata(\d{4})", os.path.basename(p), re.I)
            year = int(m.group(1)) if m else 0
            try:
                mtime = os.path.getmtime(p)
            except OSError:
                mtime = 0.0
            return (year, mtime)

        canonical.sort(key=year_key, reverse=True)
        return canonical[0]
    loose.sort(key=lambda p: os.path.getmtime(p) if os.path.exists(p) else 0, reverse=True)
    return loose[0] if loose else ""


def copy_ship_files(src: str, dest: str) -> str:
    """Copy SHIP_FILES into dest. Empty string means success.

    Every source is checked before a live file is replaced, and the new bytes land in a side
    file first, so a missing ship file cannot overwrite a bridge the user already has.
    """
    for name in SHIP_FILES:
        if not os.path.isfile(os.path.join(src, name)):
            return "missing ship file " + name
    staged = []
    try:
        os.makedirs(dest, exist_ok=True)
        for name in SHIP_FILES:
            tmp = os.path.join(dest, name + ".spz_new")
            shutil.copy2(os.path.join(src, name), tmp)
            staged.append(tmp)
        for name in SHIP_FILES:
            tmp = os.path.join(dest, name + ".spz_new")
            os.replace(tmp, os.path.join(dest, name))
            staged.remove(tmp)
    except OSError as e:
        return "copy failed: " + str(e)
    finally:
        for tmp in list(staged):
            try:
                if os.path.isfile(tmp):
                    os.remove(tmp)
            except OSError:
                pass
    return ""


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Install SPZ GO ZBrush bridge")
    ap.add_argument("--src", required=True, help="Path to shipped ZBrushBridge folder")
    ap.add_argument("--dest", default="", help="ZBrush user scripts dir (auto-resolved if omitted)")
    args = ap.parse_args(argv if argv is not None else sys.argv[1:])

    src = os.path.abspath(args.src)
    if not os.path.isdir(src):
        print("SPZ_GO_INSTALL_FAIL: ship dir missing: " + src)
        return 1

    dest_root = args.dest or find_zbrush_user_scripts()
    if not dest_root:
        print("SPZ_GO_INSTALL_FAIL: could not resolve a ZBrush user scripts folder — pass --dest")
        return 1
    dest = os.path.join(dest_root, DEST_SUBDIR)
    err = copy_ship_files(src, dest)
    if err:
        print("SPZ_GO_INSTALL_FAIL: " + err)
        return 1

    print("SPZ_GO_INSTALL_OK: " + dest)
    return 0


if __name__ == "__main__":
    sys.exit(main())
