# SPDX-License-Identifier: MIT
"""
Copy the SPZ GO ZBrush bridge into a user-writable ZBrush data folder and register it for startup.

Standalone (does not launch ZBrush and does not write the ZBrush install directory). StableProjectorz
normally copies the files itself and sets the user ZBRUSH_PLUGIN_PATH; this script mirrors that:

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

# Bridge modules live in SpzGo. ZBrush runs every *.py on ZBRUSH_PLUGIN_PATH, so the autoload
# file is the only script in SpzGoAutoload — otherwise spz_http.py would execute at startup too.
MODULE_FILES = ("spz_zbrush_bridge.py", "spz_http.py")
AUTOLOAD_FILE = "spz_go_autoload.py"
SHIP_FILES = MODULE_FILES + (AUTOLOAD_FILE,)
MODULE_SUBDIR = os.path.join("ZStartup", "Python", "SpzGo")
AUTOLOAD_SUBDIR = os.path.join("ZStartup", "Python", "SpzGoAutoload")
AUTOLOAD_DIR_NAME = "SpzGoAutoload"
PLUGIN_PATH_VAR = "ZBRUSH_PLUGIN_PATH"


def _search_roots() -> list:
    """Places ZBrush may have already created a user tree. Never Program Files."""
    public_docs = os.path.join(os.environ.get("PUBLIC", r"C:\Users\Public"), "Documents")
    home = os.path.expanduser("~")
    appdata = os.environ.get("APPDATA", "")
    local = os.environ.get("LOCALAPPDATA", "")
    roots = [public_docs, os.path.join(home, "Documents"), home]
    if appdata:
        roots.append(os.path.join(appdata, "Maxon"))
        roots.append(appdata)
    if local:
        roots.append(os.path.join(local, "Maxon"))
    return roots


def _mtime(path: str) -> float:
    try:
        return os.path.getmtime(path)
    except OSError:
        return 0.0


def _is_maxon_asset(path: str) -> bool:
    low = path.replace("/", "\\").lower()
    return "\\maxon\\" in low and "zbrush" in os.path.basename(path).lower()


def find_zbrush_user_scripts() -> str:
    """User-writable ZBrush data folder (Windows). '' when unknown.

    Prefer ``ZBrushData<year>`` (Public Documents first). A Maxon ``ZBrush_<hash>`` user-asset
    folder is next. A directory that merely contains "zbrush" is a last resort, so a scratch
    folder cannot beat the tree ZBrush actually reads.
    """
    canonical, asset, loose = [], [], []
    for base in _search_roots():
        if not os.path.isdir(base):
            continue
        try:
            names = os.listdir(base)
        except OSError:
            continue
        for name in names:
            full = os.path.join(base, name)
            if not os.path.isdir(full):
                continue
            low = name.lower()
            if low.startswith("zbrushdata"):
                canonical.append(full)
            elif _is_maxon_asset(full):
                asset.append(full)
            elif "zbrush" in low:
                loose.append(full)

    def year_key(p: str):
        m = re.search(r"zbrushdata(\d{4})", os.path.basename(p), re.I)
        year = int(m.group(1)) if m else 0
        return (year, _mtime(p))

    if canonical:
        canonical.sort(key=year_key, reverse=True)
        return canonical[0]
    if asset:
        asset.sort(key=_mtime, reverse=True)
        return asset[0]
    loose.sort(key=_mtime, reverse=True)
    return loose[0] if loose else ""


def merge_plugin_path(existing: str, autoload_dir: str) -> str:
    """Append our autoload folder; replace a previous SpzGoAutoload entry; keep every other path."""
    parts = []
    for raw in (existing or "").split(";"):
        item = raw.strip().strip('"')
        if not item:
            continue
        tail = item.rstrip("\\/").split("\\")[-1].split("/")[-1]
        if tail.lower() == AUTOLOAD_DIR_NAME.lower():
            continue
        parts.append(item)
    parts.append(autoload_dir)
    return ";".join(parts)


def register_plugin_path(autoload_dir: str) -> str:
    """Write the user ZBRUSH_PLUGIN_PATH. Empty string means success."""
    if os.name != "nt":
        return "ZBRUSH_PLUGIN_PATH registration is Windows-only"
    import winreg
    import ctypes
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Environment", 0, winreg.KEY_READ | winreg.KEY_SET_VALUE) as key:
            try:
                current, _ = winreg.QueryValueEx(key, PLUGIN_PATH_VAR)
            except FileNotFoundError:
                current = ""
            merged = merge_plugin_path(str(current or ""), autoload_dir)
            winreg.SetValueEx(key, PLUGIN_PATH_VAR, 0, winreg.REG_EXPAND_SZ, merged)
    except OSError as e:
        return "could not write " + PLUGIN_PATH_VAR + ": " + str(e)
    try:
        HWND_BROADCAST = 0xFFFF
        WM_SETTINGCHANGE = 0x001A
        SMTO_ABORTIFHUNG = 0x0002
        ctypes.windll.user32.SendMessageTimeoutW(
            HWND_BROADCAST, WM_SETTINGCHANGE, 0, "Environment", SMTO_ABORTIFHUNG, 1000, ctypes.byref(ctypes.c_void_p())
        )
    except Exception:
        pass
    return ""


def copy_named_files(src: str, dest: str, names) -> str:
    """Copy names from src into dest. Empty string means success.

    Every source is checked before a live file is replaced, and the new bytes land in a side
    file first, so a missing ship file cannot overwrite a bridge the user already has.
    """
    names = tuple(names)
    for name in names:
        if not os.path.isfile(os.path.join(src, name)):
            return "missing ship file " + name
    staged = []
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


def copy_ship_files(src: str, dest: str) -> str:
    return copy_named_files(src, dest, SHIP_FILES)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="Install SPZ GO ZBrush bridge")
    ap.add_argument("--src", required=True, help="Path to shipped ZBrushBridge folder")
    ap.add_argument("--dest", default="", help="ZBrush user data dir (auto-resolved if omitted)")
    ap.add_argument("--no-startup", action="store_true",
                    help="Copy files only; do not register ZBRUSH_PLUGIN_PATH")
    args = ap.parse_args(argv if argv is not None else sys.argv[1:])

    src = os.path.abspath(args.src)
    if not os.path.isdir(src):
        print("SPZ_GO_INSTALL_FAIL: ship dir missing: " + src)
        return 1

    dest_root = args.dest or find_zbrush_user_scripts()
    if not dest_root:
        print("SPZ_GO_INSTALL_FAIL: could not resolve a ZBrush user scripts folder — pass --dest")
        return 1
    module_dest = os.path.join(dest_root, MODULE_SUBDIR)
    autoload_dest = os.path.join(dest_root, AUTOLOAD_SUBDIR)
    # Prove every ship file exists before either live folder is replaced.
    for name in SHIP_FILES:
        if not os.path.isfile(os.path.join(src, name)):
            print("SPZ_GO_INSTALL_FAIL: missing ship file " + name)
            return 1
    err = copy_named_files(src, module_dest, MODULE_FILES)
    if err:
        print("SPZ_GO_INSTALL_FAIL: " + err)
        return 1
    err = copy_named_files(src, autoload_dest, (AUTOLOAD_FILE,))
    if err:
        print("SPZ_GO_INSTALL_FAIL: " + err)
        return 1
    if not args.no_startup:
        reg_err = register_plugin_path(os.path.abspath(autoload_dest))
        if reg_err:
            print("SPZ_GO_INSTALL_FAIL: " + reg_err)
            return 1
    print("SPZ_GO_INSTALL_OK: " + module_dest)
    return 0


if __name__ == "__main__":
    sys.exit(main())
