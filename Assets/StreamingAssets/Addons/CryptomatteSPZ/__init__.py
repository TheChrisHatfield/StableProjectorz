"""
SPZ Cryptomatte

Add-on surface for object cryptomattes. The Psyop hash lives in
CryptomatteHash and is reached through spz.cmd.cryptomatte_id.
This add-on does not replace the depth blit.
"""

from __future__ import annotations

import os
import sys
import threading
from typing import Any, Dict, Optional

_root = os.path.dirname(os.path.abspath(__file__))
if _root not in sys.path:
    sys.path.insert(0, _root)

addon_system_dir = os.path.join(_root, "..", "..", "AddonSystem")
if os.path.exists(addon_system_dir):
    sys.path.insert(0, addon_system_dir)

try:
    import spz
except ImportError:
    print("[CryptomatteSPZ] Error: Could not import spz module")
    raise

ADDON_ID = "CryptomatteSPZ"
ADDON_TITLE = "SPZ Cryptomatte"

_panel = None
_el: Dict[str, Any] = {}
_job_lock = threading.Lock()


def _api():
    return spz.get_api()


def _show(msg: str, duration: float = 3.0) -> None:
    try:
        _api().ui_chrome.show_status_text(msg, duration=duration)
    except Exception:
        print(f"[{ADDON_ID}] {msg}")


def _panel_value(key: str, default: Any = None) -> Any:
    if _panel is None:
        return default
    element = _el.get(key)
    if not element:
        return default
    try:
        val = _panel.get_value(element)
        return default if val is None else val
    except Exception:
        return default


def _rpc(method: str, params: Optional[Dict[str, Any]] = None) -> Dict[str, Any]:
    result = _api()._client._send_request(method, params or {})
    if isinstance(result, dict):
        return result
    return {"success": False, "error": str(result or "RPC returned no result")}


def _apply_preview(path: Any) -> str:
    if not path:
        return ""
    if _panel is None:
        return f"Preview saved {path}"
    preview = _el.get("preview")
    if not preview:
        return f"Preview saved {path}. Reload the Cryptomatte add-on to show it."
    try:
        ok = _panel.set_art_icon_image(preview, str(path))
    except Exception as exc:
        return f"Preview failed: {exc}"
    if not ok:
        return f"Preview failed to load {path}"
    return ""


def _start_job(worker, name: str, busy: str, pending: str = "") -> bool:
    if not _job_lock.acquire(blocking=False):
        _show(busy, duration=8.0)
        return False
    if pending:
        _show(pending, duration=120.0)
    try:
        threading.Thread(target=worker, name=name, daemon=True).start()
    except Exception:
        _job_lock.release()
        raise
    return True


def arm_capture() -> None:
    _start_job(
        _arm_capture_worker,
        "CryptomatteSPZ-arm",
        "Cryptomatte is already running",
        "Capturing cryptomatte…",
    )


def write_exr() -> None:
    _start_job(
        _write_exr_worker,
        "CryptomatteSPZ-write",
        "Cryptomatte is already running",
        "Writing cryptomatte EXR…",
    )


def _arm_capture_worker() -> None:
    try:
        result = _rpc("spz.cmd.cryptomatte_arm")
        if not result or not result.get("success"):
            _show(str((result or {}).get("error") or "Arm failed"), duration=8.0)
            return
        extra = _apply_preview(result.get("preview_path"))
        first = str(result.get("object_name") or "").strip()
        if first and _panel is not None:
            name_el = _el.get("name")
            if name_el:
                try:
                    _panel.set_value(name_el, first)
                except Exception:
                    pass
        names = result.get("object_names") or []
        captured = f"Cryptomatte captured {result.get('camera_count')} camera(s)"
        if first:
            captured = f"{captured}  {first}"
        if len(names) > 1:
            captured = f"{captured}  names {len(names)}"
        preview_error = str(result.get("preview_error") or "").strip()
        warning = str(result.get("warning") or "").strip()
        parts = [p for p in (extra, preview_error, warning, captured) if p]
        _show("  ".join(parts), duration=8.0)
    except Exception as exc:
        _show(f"Arm failed: {exc}", duration=8.0)
    finally:
        _job_lock.release()


def capture_status() -> None:
    if not _job_lock.acquire(blocking=False):
        _show("Cryptomatte is already running", duration=8.0)
        return
    try:
        result = _rpc("spz.cmd.cryptomatte_status")
        if not result or not result.get("success"):
            _show(str((result or {}).get("error") or "No cryptomatte captured yet"), duration=8.0)
            return
        cameras = result.get("cameras") or []
        extra = _apply_preview(result.get("preview_path"))
        if not cameras:
            _show(extra or "No cryptomatte captured yet", duration=8.0)
            return
        first = cameras[0]
        keys = first.get("manifest_keys") or []
        summary = (
            f"{len(cameras)} matte(s), cam {first.get('view_camera_index')} "
            f"{first.get('width')}x{first.get('height')} "
            f"{first.get('drawn_count')}/{first.get('mesh_count')} drawn"
        )
        if keys:
            summary = f"{keys[0]}  {summary}"
        err = result.get("error")
        warning = str(result.get("warning") or "").strip()
        parts = [p for p in (err, extra, warning, summary) if p]
        _show(". ".join(parts), duration=8.0)
    except Exception as exc:
        _show(f"Status failed: {exc}", duration=8.0)
    finally:
        _job_lock.release()


def _write_exr_worker() -> None:
    try:
        directory = str(_panel_value("directory", "") or "").strip().strip('"')
        params: Dict[str, Any] = {}
        if directory:
            params["directory"] = directory
        result = _rpc("spz.cmd.cryptomatte_write", params)
        if not result or not result.get("success"):
            _show(str((result or {}).get("error") or "EXR write failed"), duration=8.0)
            return
        files = result.get("files") or []
        name = result.get("object_name") or ""
        hex_id = result.get("id_hex") or ""
        exrs = [f for f in files if str(f).lower().endswith(".exr")]
        path = exrs[0] if exrs else (files[0] if files else "EXR written")
        more = f"  {len(exrs)} EXRs" if len(exrs) > 1 else ""
        _show(
            f"{name} {hex_id}  layers {result.get('layer_count')}  "
            f"ranks {result.get('rank_count')}  names {result.get('manifest_count')}  "
            f"ids {result.get('ids_in_pixels')}  {path}{more}".strip(),
            duration=8.0,
        )
    except Exception as exc:
        _show(f"EXR write failed: {exc}", duration=8.0)
    finally:
        _job_lock.release()


def preview_id() -> None:
    if not _job_lock.acquire(blocking=False):
        _show("Cryptomatte is already running", duration=8.0)
        return
    try:
        name = str(_panel_value("name", "") or "").strip()
        if not name:
            _show("Type an object name", duration=8.0)
            return
        raw_cam = str(_panel_value("camera", "") or "").strip()
        params: Dict[str, Any] = {"name": name}
        if raw_cam != "":
            try:
                params["camera_index"] = int(raw_cam)
            except ValueError:
                _show("Camera slot must be a number, or empty for one camera", duration=8.0)
                return
        result = _rpc("spz.cmd.cryptomatte_id", params)
        if not result or not result.get("success"):
            _show(str((result or {}).get("error") or "Cryptomatte id failed"), duration=8.0)
            return
        _show(f"{result.get('manifest_key')}  {result.get('id_hex')}", duration=8.0)
    except Exception as exc:
        _show(f"Cryptomatte id failed: {exc}", duration=8.0)
    finally:
        _job_lock.release()


def register() -> None:
    global _panel, _el
    api = _api()
    _panel = api.ui.create_panel(ADDON_ID, ADDON_TITLE)
    if not _panel:
        raise RuntimeError(
            f"{ADDON_ID}: create_panel failed — refusing load so Unity tears down the ribbon shell"
        )
    _el = {}
    _el["name"] = _panel.add_text_input("Object", "")
    _el["camera"] = _panel.add_text_input("Camera slot", "")
    _el["directory"] = _panel.add_text_input("EXR folder", "")
    try:
        _panel.add_art_icon_row()
        _el["preview"] = _panel.add_art_icon("Preview", "capture_status", icon="Image")
        if not _el["preview"]:
            print(f"[{ADDON_ID}] preview art icon was not created")
    except Exception as exc:
        _el["preview"] = None
        print(f"[{ADDON_ID}] preview art icon failed: {exc}")
    _panel.add_button("Preview Id", "preview_id")
    _panel.add_button("Arm Capture", "arm_capture")
    _panel.add_button("Capture Status", "capture_status")
    _panel.add_button("Write EXR", "write_exr")
    print(f"[{ADDON_ID}] registered")


def unregister() -> None:
    global _panel, _el
    _panel = None
    _el = {}
    print(f"[{ADDON_ID}] unregistered")
