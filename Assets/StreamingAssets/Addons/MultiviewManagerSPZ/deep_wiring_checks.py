"""Static wiring checks for MultiviewManagerSPZ (run: python deep_wiring_checks.py)."""

from __future__ import annotations

import os

_ROOT = os.path.dirname(os.path.abspath(__file__))
_INIT = os.path.join(_ROOT, "__init__.py")
_SPZ = os.path.normpath(os.path.join(_ROOT, "..", "..", "AddonSystem", "spz.py"))
_SOCKET = os.path.normpath(
    os.path.join(_ROOT, "..", "..", "..", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs")
)
_FAST = os.path.normpath(
    os.path.join(_ROOT, "..", "..", "..", "_gm", "Features", "AddonSystem", "FastPath_API.cs")
)
_MGR = os.path.normpath(
    os.path.join(_ROOT, "..", "..", "..", "_gm", "Features", "Camera", "UserCameras_MGR.cs")
)


def _read(path: str) -> str:
    with open(path, "r", encoding="utf-8") as f:
        return f.read()


def check(ok: bool, msg: str) -> None:
    if not ok:
        raise SystemExit(f"FAIL: {msg}")
    print(f"OK: {msg}")


def main() -> None:
    init = _read(_INIT)
    spz = _read(_SPZ)
    socket = _read(_SOCKET)
    fast = _read(_FAST)

    check("ADDON_TITLE = \"SPZ Multiview Manager\"" in init, "display title is SPZ Multiview Manager")
    check("create_panel(ADDON_ID" in init, "register creates ribbon panel")
    check("focus_dial" in init, "one focus dial selects working view")
    check("add_button(\"Solo\"" in init, "primary solo label is short")
    check("add_button(\"Show All\"" in init, "show-all pairs with solo")
    check("Save Pose" in init and "Recall Pose" in init, "bookmark verbs are parallel")
    check("Layout presets" in init, "layout foldout owns noun context")
    check("add_button(\"Solo this" not in init, "no long sentence button labels")
    check("save_focused_bookmark" in init, "bookmark save targets dial view")
    check("solo_focused_view" in init, "solo uses dial selection")
    check("show_all_views" in init, "show all restores layout")
    check("save_layout_preset" in init, "global layout save")
    check("Active cameras" not in init, "does not duplicate native camera-count slider")
    check("isolate_view_1" not in init, "no redundant View 1-6 button row")
    check("Set as current" not in init, "no confusing orbit-current button")
    check("Apply count" not in init, "no apply-count duplicate of Multiview ribbon")

    for rpc in (
        "get_view_camera_povs",
        "isolate_view_camera",
        "restore_view_camera_povs",
        "apply_view_camera_slot_pov",
    ):
        check(rpc in spz, f"spz.py exposes {rpc}")
        check(f"spz.cmd.{rpc}" in socket, f"Addon_SocketServer handles {rpc}")

    check("GetViewCameraPovsJson" in fast, "FastPath get POV snapshot")
    check("RestoreViewCameraPovsFromJson" in fast, "FastPath restore POV snapshot")
    check("TryIsolateViewCamera" in _read(_MGR), "UserCameras_MGR isolate helper")

    print("All MultiviewManagerSPZ wiring checks passed.")


if __name__ == "__main__":
    main()
