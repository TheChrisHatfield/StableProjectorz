# SPDX-License-Identifier: MIT
"""
Copy the SPZ GO Substance Painter bridge into the user's Painter python folder.

Standalone (does not launch Painter). StableProjectorz normally copies the files itself
(FastPath_API.TryInstallSpzGoPainterBridge); this script does the same work:

  python install_into_painter.py --src <PainterBridgeDir> [--python-root <...\\python>]

Layout written (mirrors the ZBrush bridge: a startup hook plus a module folder):
  <python>/startup/spz_go_autoload.py     - always loaded by Painter at launch
  <python>/modules/SpzGo/spz_painter_bridge.py
  <python>/modules/SpzGo/spz_http.py

Legacy flat files from the first Painter bridge (<python>/plugins/spz_painter_plugin.py and
<python>/plugins/spz_http.py) are removed. Painter's loader treats every module in plugins/ as a
plugin and expects start_plugin() on each, and the old layout needed a manual enable anyway.

Stdout markers:
  SPZ_GO_INSTALL_OK: <module dir>
  SPZ_GO_INSTALL_FAIL: <reason>

Never writes to Program Files. The target is Painter's own log path first (the folder it scans), then
the newest Painter user tree under Documents (highest version in the folder name, then newest mtime).
"""

from __future__ import annotations

import argparse
import os
import re
import shutil
import sys
from typing import Iterable, List, Tuple

STARTUP_FILES = ("spz_go_autoload.py",)
MODULE_FILES = ("spz_painter_bridge.py", "spz_http.py")
SHIP_FILES = MODULE_FILES + STARTUP_FILES
MODULE_SUBDIR = os.path.join("modules", "SpzGo")
STARTUP_SUBDIR = "startup"
LEGACY_PLUGIN_FILES = ("spz_painter_plugin.py", "spz_http.py")


def _is_painter_user_root_name(folder_name: str) -> bool:
    low = (folder_name or "").lower()
    return "painter" in low and ("substance" in low or "allegorithmic" in low)


def _parse_painter_version(path_or_name: str) -> Tuple[int, ...]:
    # Only the number after "Painter" - ignore the "3" in "3D".
    name = os.path.basename(path_or_name.rstrip("\\/"))
    m = re.search(r"Painter\s+(\d+(?:\.\d+)*)", name, re.I)
    if not m:
        return (0,)
    parts = [int(x) for x in m.group(1).split(".") if x.isdigit()]
    return tuple(parts[:4]) if parts else (0,)


def _collect_painter_user_roots(docs: str) -> List[str]:
    roots: List[str] = []
    fixed = (
        os.path.join(docs, "Adobe", "Adobe Substance 3D Painter"),
        os.path.join(docs, "Allegorithmic", "Substance Painter"),
        os.path.join(docs, "Substance 3D Painter"),
    )
    for r in fixed:
        if os.path.isdir(r):
            roots.append(r)

    def scan_vendor(vendor: str) -> None:
        if not os.path.isdir(vendor):
            return
        try:
            for name in os.listdir(vendor):
                full = os.path.join(vendor, name)
                if os.path.isdir(full) and _is_painter_user_root_name(name):
                    roots.append(full)
        except OSError:
            pass

    scan_vendor(os.path.join(docs, "Adobe"))
    scan_vendor(os.path.join(docs, "Allegorithmic"))
    return roots


def pick_painter_python_root(documents_roots: Iterable[str]) -> str:
    """Return the python folder under the newest existing Painter user tree, or ''."""
    painter_roots: List[str] = []
    for docs in documents_roots:
        if docs and os.path.isdir(docs):
            painter_roots.extend(_collect_painter_user_roots(docs))
    seen = set()
    uniq: List[str] = []
    for r in painter_roots:
        key = os.path.normcase(os.path.normpath(r))
        if key in seen:
            continue
        seen.add(key)
        uniq.append(r)
    if not uniq:
        return ""

    def sort_key(p: str):
        try:
            mtime = os.path.getmtime(p)
        except OSError:
            mtime = 0.0
        return (_parse_painter_version(p), mtime)

    best = max(uniq, key=sort_key)
    return os.path.join(best, "python")


PLUGIN_SEARCH_RE = re.compile(r"Plugins search path\s*:\s*\[([^\]]*)\]")
QUOTED_RE = re.compile(r"'([^']*)'")
PAINTER_LOG_TAIL_BYTES = 16 * 1024 * 1024  # same bound as FastPath_API.ReadPainterLogText


def painter_log_python_roots(log_path: str) -> List[str]:
    """User python folders from Painter's own log (last session wins), resources folders dropped.

    This is the folder the running Painter scans, so it works when Documents is redirected.
    """
    try:
        size = os.path.getsize(log_path)
        with open(log_path, "rb") as f:
            if size > PAINTER_LOG_TAIL_BYTES:
                f.seek(size - PAINTER_LOG_TAIL_BYTES)
            text = f.read().decode("utf-8", errors="replace")
    except OSError:
        return []
    matches = PLUGIN_SEARCH_RE.findall(text)
    if not matches:
        return []
    out: List[str] = []
    for raw in QUOTED_RE.findall(matches[-1]):
        p = raw.replace("/", "\\").rstrip("\\")
        if not p or "\\resources\\" in p.lower():
            continue
        if os.path.basename(p).lower() != "python":
            continue
        out.append(p)
    return out


def find_painter_python_root() -> str:
    """User-writable Painter python folder. '' when Painter has never created its user tree.

    Order matches FastPath_API.LocatePainter: Painter's own log first, then Documents trees.
    """
    local = os.environ.get("LOCALAPPDATA") or os.path.join(os.path.expanduser("~"), "AppData", "Local")
    log_path = os.path.join(local, "Adobe", "Adobe Substance 3D Painter", "log.txt")
    for p in painter_log_python_roots(log_path):
        if os.path.isdir(p) or os.path.isdir(os.path.dirname(p)):
            return p
    home = os.path.expanduser("~")
    return pick_painter_python_root([os.path.join(home, "Documents")])


def copy_named_files(src: str, dest: str, names) -> str:
    """Copy names from src into dest. Returns '' on success.

    Sources are checked first, and the new bytes land in side files before any live file is
    replaced, so a missing ship file cannot leave a half-updated bridge.
    """
    names = tuple(names)
    for name in names:
        if not os.path.isfile(os.path.join(src, name)):
            return "missing ship file " + name
    staged: List[str] = []
    try:
        os.makedirs(dest, exist_ok=True)
        for name in names:
            tmp = os.path.join(dest, name + ".spz_new")
            shutil.copy2(os.path.join(src, name), tmp)
            staged.append(tmp)
        for name in names:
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


def remove_legacy_plugin_files(python_root: str) -> List[str]:
    """Delete the flat first-generation bridge files from python/plugins/. Returns the removed paths."""
    removed: List[str] = []
    plugins = os.path.join(python_root, "plugins")
    for name in LEGACY_PLUGIN_FILES:
        path = os.path.join(plugins, name)
        try:
            if os.path.isfile(path):
                os.remove(path)
                removed.append(path)
        except OSError:
            pass
    return removed


def install(src: str, python_root: str) -> Tuple[str, str]:
    """Install the bridge. Returns (module_dir, error). error is '' on success."""
    module_dir = os.path.join(python_root, MODULE_SUBDIR)
    startup_dir = os.path.join(python_root, STARTUP_SUBDIR)
    # Prove every ship file exists before either live folder is replaced.
    for name in SHIP_FILES:
        if not os.path.isfile(os.path.join(src, name)):
            return module_dir, "missing ship file " + name
    err = copy_named_files(src, module_dir, MODULE_FILES)
    if err:
        return module_dir, err
    err = copy_named_files(src, startup_dir, STARTUP_FILES)
    if err:
        return module_dir, err
    remove_legacy_plugin_files(python_root)
    return module_dir, ""


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Install SPZ GO Substance Painter bridge")
    ap.add_argument("--src", required=True, help="Path to shipped PainterBridge folder")
    ap.add_argument("--python-root", default="", help="Painter user python folder (auto-resolved if omitted)")
    args = ap.parse_args(argv if argv is not None else sys.argv[1:])

    src = os.path.abspath(args.src)
    if not os.path.isdir(src):
        print("SPZ_GO_INSTALL_FAIL: ship dir missing: " + src)
        return 1
    python_root = args.python_root or find_painter_python_root()
    if not python_root:
        print(
            "SPZ_GO_INSTALL_FAIL: could not resolve a Painter python folder - "
            "open Substance Painter once (to create its Documents tree) or pass --python-root"
        )
        return 1
    module_dir, err = install(src, python_root)
    if err:
        print("SPZ_GO_INSTALL_FAIL: " + err)
        return 1
    print("SPZ_GO_INSTALL_OK: " + module_dir)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
