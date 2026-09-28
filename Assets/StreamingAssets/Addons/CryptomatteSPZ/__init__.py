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

_DEPTH_PREVIEW_PX = 354  # ControlNet left depth ImagesDisplay preferredWidth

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
        idxs = result.get("view_camera_indices") or []
        if idxs:
            captured = f"{captured}  slots {list(idxs)}"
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
    _start_job(
        _capture_status_worker,
        "CryptomatteSPZ-status",
        "Cryptomatte is already running",
    )


def _capture_status_worker() -> None:
    try:
        result = _rpc("spz.cmd.cryptomatte_status")
        if not result or not result.get("success"):
            _show(str((result or {}).get("error") or "No cryptomatte captured yet"), duration=8.0)
            return
        cameras = result.get("cameras") or []
        extra = _apply_preview(result.get("preview_path"))
        if not cameras:
            last_exr = str(result.get("exr_file") or "").strip()
            warning = str(result.get("warning") or "").strip()
            if last_exr:
                parts = [p for p in (extra, warning, last_exr) if p]
                _show("  ".join(parts), duration=8.0)
                return
            _show(extra or "No cryptomatte captured yet", duration=8.0)
            return
        first = cameras[0]
        keys = first.get("manifest_keys") or []
        cam_ids = [
            str(c.get("view_camera_index"))
            for c in cameras
            if c.get("view_camera_index") is not None
        ]
        slots = ",".join(cam_ids) if cam_ids else str(first.get("view_camera_index"))
        w, h = first.get("width"), first.get("height")
        size = f"{w}x{h}" if w and h else (str(first.get("exr_file") or "").strip() or "EXR")
        drawn = first.get("drawn_count")
        meshes = first.get("mesh_count")
        drawn_s = f"{drawn}/{meshes} names" if first.get("exr_file") else f"{drawn}/{meshes} drawn"
        summary = f"{len(cameras)} matte(s), cam {slots} {size} {drawn_s}"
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
        params: Dict[str, Any] = {
            "save_npy": _toggle_on("save_npy", True),
            "npy_prefix": str(_panel_value("npy_prefix", "crypto_pack_c6") or "crypto_pack_c6").strip(),
            "id_normalize": _choice("id_normalize", _ID_NORMALIZE, "uint32_to_unit"),
            "L": _slider_int("L", 3),
        }
        if directory:
            params["directory"] = directory
        result = _rpc("spz.cmd.cryptomatte_write", params)
        err = str((result or {}).get("error") or "")
        if (not result or not result.get("success")) and "No cryptomatte capture" in err:
            armed = _rpc("spz.cmd.cryptomatte_arm")
            if not armed or not armed.get("success"):
                _show(str((armed or {}).get("error") or err or "Arm failed"), duration=8.0)
                return
            extra_arm = _apply_preview(armed.get("preview_path"))
            result = _rpc("spz.cmd.cryptomatte_write", params)
            if extra_arm and result and result.get("success"):
                result = dict(result)
                warn = str(result.get("warning") or "").strip()
                result["warning"] = "  ".join(p for p in (extra_arm, warn) if p)
        if not result or not result.get("success"):
            _show(str((result or {}).get("error") or "EXR write failed"), duration=8.0)
            return
        files = result.get("files") or []
        name = result.get("object_name") or ""
        hex_id = result.get("id_hex") or ""
        exrs = [f for f in files if str(f).lower().endswith(".exr")]
        path = result.get("exr_file") or (exrs[0] if exrs else (files[0] if files else "EXR written"))
        cam_n = int(result.get("camera_count") or 0)
        if cam_n < 1:
            cam_n = len(exrs)
        if _panel is not None:
            exr_el = _el.get("exr_file")
            if exr_el:
                try:
                    # Blank keeps List object IDs packing every cryptomatte_camN.exr.
                    _panel.set_value(exr_el, "" if cam_n > 1 else str(path))
                except Exception:
                    pass
        more = f"  {len(exrs)} EXRs" if len(exrs) > 1 else ""
        if cam_n:
            more = f"  {cam_n} camera EXRs"
        leftover = result.get("leftover_id_count")
        leftover_s = f"  leftover {leftover}" if leftover is not None else ""
        extra = _apply_preview(result.get("preview_path"))
        warning = str(result.get("warning") or "").strip()
        c6 = result.get("c6_shape") or []
        npy = result.get("npy_path") or ""
        c6_s = f"  C=6 {c6}" if c6 else ""
        npy_s = f"  {npy}" if npy else ""
        listed = [str(n) for n in (result.get("object_names") or []) if str(n).strip()]
        hexes = result.get("object_hexes") or []
        if listed:
            lines = [f"Blender objects in this matte — {len(listed)}"]
            if cam_n > 1:
                lines[0] = f"Blender objects in {cam_n} camera EXRs — {len(listed)} (first EXR names)"
            for i, obj in enumerate(listed, start=1):
                hx = str(hexes[i - 1]).strip() if i - 1 < len(hexes) else ""
                lines.append(f"{i}. {obj}  {hx}".rstrip())
            _set_id_list("\n".join(lines))
        written = (
            f"{name} {hex_id}  layers {result.get('layer_count')}  "
            f"ranks {result.get('rank_count')}  names {result.get('manifest_count')}  "
            f"ids {result.get('ids_in_pixels')}{leftover_s}{c6_s}  {path}{more}{npy_s}".strip()
        )
        parts = [p for p in (extra, warning, written) if p]
        _show("  ".join(parts), duration=8.0)
    except Exception as exc:
        _show(f"EXR write failed: {exc}", duration=8.0)
    finally:
        _job_lock.release()


def preview_id() -> None:
    _start_job(
        _preview_id_worker,
        "CryptomatteSPZ-id",
        "Cryptomatte is already running",
    )


def preview_next_cam() -> None:
    _start_job(
        lambda: _preview_cam_worker(1),
        "CryptomatteSPZ-preview",
        "Cryptomatte is already running",
    )


def preview_prev_cam() -> None:
    _start_job(
        lambda: _preview_cam_worker(-1),
        "CryptomatteSPZ-preview",
        "Cryptomatte is already running",
    )


def _preview_cam_worker(step: int) -> None:
    try:
        result = _rpc("spz.cmd.cryptomatte_preview", {"step": int(step)})
        if not result or not result.get("success"):
            _show(str((result or {}).get("error") or "Clown preview failed"), duration=8.0)
            return
        extra = _apply_preview(result.get("preview_path"))
        cam = result.get("view_camera_index")
        n = result.get("camera_count")
        summary = f"Clown cam {cam} of {n}"
        parts = [p for p in (extra, summary) if p]
        _show("  ".join(parts), duration=8.0)
    except Exception as exc:
        _show(f"Clown preview failed: {exc}", duration=8.0)
    finally:
        _job_lock.release()


def _preview_id_worker() -> None:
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
        ids = result.get("ids") or []
        if len(ids) > 1:
            bits = "  ".join(
                f"cam {row.get('camera_token')} {row.get('manifest_key')} {row.get('id_hex')}"
                for row in ids
            )
            _show(bits, duration=8.0)
            return
        _show(f"{result.get('manifest_key')}  {result.get('id_hex')}", duration=8.0)
    except Exception as exc:
        _show(f"Cryptomatte id failed: {exc}", duration=8.0)
    finally:
        _job_lock.release()


_LAYER_MODE = ["object"]
_ID_NORMALIZE = ["uint32_to_unit", "raw_float"]


def _choice(key: str, options: list, default: str) -> str:
    val = _panel_value(key, None)
    if val is None:
        return default
    if isinstance(val, str):
        s = val.strip()
        if s == "":
            return default
        if s in options:
            return s
        val = s
    try:
        ix = int(val)
        if 0 <= ix < len(options):
            return options[ix]
    except (TypeError, ValueError):
        pass
    raise ValueError(f"{key} must be one of {options}")


def _toggle_on(key: str, default: bool) -> bool:
    val = _panel_value(key, default)
    if val is None:
        return default
    if isinstance(val, bool):
        return val
    if isinstance(val, (int, float)):
        return bool(val)
    if isinstance(val, str):
        s = val.strip().lower()
        if s == "":
            return default
        if s in ("1", "true", "on", "yes"):
            return True
        if s in ("0", "false", "off", "no"):
            return False
        raise ValueError(f"{key} must be true or false")
    return default


def _slider_int(key: str, default: int) -> int:
    val = _panel_value(key, default)
    if val is None:
        return default
    try:
        n = int(round(float(val)))
    except (TypeError, ValueError):
        raise ValueError("L is locked to 3")
    if n != 3:
        raise ValueError("L is locked to 3")
    return n


def _set_id_list(text: str) -> None:
    if _panel is None:
        return
    box = _el.get("id_list")
    if not box:
        return
    try:
        _panel.set_value(box, text)
    except Exception:
        pass


def list_object_ids() -> None:
    _start_job(
        _list_object_ids_worker,
        "CryptomatteSPZ-list-ids",
        "Cryptomatte is already running",
        "Listing object IDs…",
    )


def _list_object_ids_worker() -> None:
    try:
        layer_mode = _choice("layer_mode", _LAYER_MODE, "object")
        ranks = _slider_int("L", 3)
        id_normalize = _choice("id_normalize", _ID_NORMALIZE, "uint32_to_unit")
        debug_preview = _toggle_on("debug_preview", True)
        save_npy = _toggle_on("save_npy", True)
        npy_prefix = str(_panel_value("npy_prefix", "crypto_pack_c6") or "crypto_pack_c6").strip()
        exr_file = str(_panel_value("exr_file", "") or "").strip().strip('"')
        if not exr_file:
            exr_file = str(_panel_value("directory", "") or "").strip().strip('"')
        params: Dict[str, Any] = {
            "layer_mode": layer_mode,
            "L": ranks,
            "id_normalize": id_normalize,
            "debug_preview": debug_preview,
            "save_npy": save_npy,
            "npy_prefix": npy_prefix,
        }
        if exr_file:
            params["exr_file"] = exr_file
        result = _rpc("spz.cmd.cryptomatte_list_ids", params)
        if not result or not result.get("success"):
            err = str((result or {}).get("error") or "List object IDs failed")
            _set_id_list(err)
            _show(err, duration=8.0)
            return
        names = [str(n) for n in (result.get("names") or []) if str(n).strip()]
        leftover = int(result.get("leftover_id_count") or 0)
        cams = result.get("cameras") or []
        cam_n = int(result.get("camera_count") or len(cams) or 1)
        lines = [f"Blender objects in this matte — {len(names)}"]
        if cam_n > 1:
            lines[0] = f"Blender objects in {cam_n} camera EXRs — {len(names)}"
        lines.append("Type a name in Object to isolate that part.")
        if leftover:
            lines.append(f"{leftover} leftover region(s) have no Blender name — skip those.")
        for cam in cams:
            ix = cam.get("view_camera_index")
            exr = cam.get("exr_file") or ""
            if cam_n > 1:
                lines.append(f"cam {ix}  {exr}  C=6 {cam.get('c6_shape')}")
                hexes = cam.get("hexes") or []
                for i, cam_name in enumerate(cam.get("names") or []):
                    label = str(cam_name).strip()
                    if not label:
                        continue
                    hx = str(hexes[i]).strip() if i < len(hexes) else ""
                    lines.append(f"  {label}  {hx}".rstrip())
        if cam_n <= 1:
            hexes = []
            if cams:
                hexes = cams[0].get("hexes") or []
            for i, name in enumerate(names, start=1):
                hx = str(hexes[i - 1]).strip() if i - 1 < len(hexes) else ""
                lines.append(f"{i}. {name}  {hx}".rstrip())
        npy_paths = result.get("npy_paths") or []
        if save_npy and npy_paths:
            for npy in npy_paths:
                lines.append(f"C=6 npy {npy}")
        elif save_npy and result.get("npy_path"):
            lines.append(f"C=6 npy {result.get('npy_path')}  shape {result.get('c6_shape')}")
        elif result.get("c6_shape"):
            lines.append(f"C=6 pack shape {result.get('c6_shape')}  cov0 {result.get('cov0_sum')}")
        text = "\n".join(lines)
        _set_id_list(text)
        extra = ""
        if debug_preview:
            extra = _apply_preview(result.get("preview_path"))
        warning = str(result.get("warning") or "").strip()
        toast = lines[0]
        if leftover:
            toast = f"{toast}  {leftover} leftover region(s)"
        parts = [p for p in (extra, warning, toast) if p]
        _show("  ".join(parts), duration=8.0)
    except Exception as exc:
        _set_id_list(str(exc))
        _show(f"List object IDs failed: {exc}", duration=8.0)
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
        # Parent into the row (same as Texture Synthesis / Orbit). A panel-level
        # add_art_icon leaves this row empty at 354px and puts the preview elsewhere.
        preview_px = _DEPTH_PREVIEW_PX
        preview_row = _panel.add_art_icon_row(
            cell_width=preview_px, cell_height=preview_px, columns=1
        )
        preview_host = (
            type(_panel)(_panel._client, preview_row, ADDON_ID) if preview_row else _panel
        )
        _el["preview"] = preview_host.add_art_icon(
            "Preview",
            "capture_status",
            icon="Image",
            width=preview_px,
            height=preview_px,
        )
        if not _el["preview"] and preview_host is not _panel:
            _el["preview"] = _panel.add_art_icon(
                "Preview",
                "capture_status",
                icon="Image",
                width=preview_px,
                height=preview_px,
            )
        if not _el["preview"]:
            print(f"[{ADDON_ID}] preview art icon was not created")
        arrow_row = _panel.add_inline_button_row()
        arrow_host = (
            type(_panel)(_panel._client, arrow_row, ADDON_ID) if arrow_row else _panel
        )
        arrow_host.add_button("←", "preview_prev_cam", tooltip="Previous clown camera", compact=True)
        arrow_host.add_button("→", "preview_next_cam", tooltip="Next clown camera", compact=True)
    except Exception as exc:
        print(f"[{ADDON_ID}] preview art icon failed: {exc}")
    _panel.add_button("Preview Id", "preview_id")
    _panel.add_button("Arm Capture", "arm_capture")
    _panel.add_button("Capture Status", "capture_status")
    _panel.add_button("Write EXR", "write_exr")
    conv = _panel.add_foldout("Converter", start_open=True)
    host = type(_panel)(_panel._client, conv, ADDON_ID) if conv else _panel
    _el["layer_mode"] = host.add_dropdown(
        "layer_mode",
        _LAYER_MODE,
        0,
        tooltip="Object-level cryptomatte (one ID per mesh). Material mode is later.",
    )
    _el["L"] = host.add_slider("L", 3, 3, 3, tooltip="Top ranks per pixel (locked to 3).")
    _el["id_normalize"] = host.add_dropdown(
        "id_normalize",
        _ID_NORMALIZE,
        0,
        tooltip="How object IDs are scaled. Must match training (leave on uint32_to_unit).",
    )
    _el["debug_preview"] = host.add_toggle(
        "debug_preview",
        True,
        tooltip="Show clown-color preview after List object IDs.",
    )
    _el["save_npy"] = host.add_toggle(
        "save_npy",
        True,
        tooltip="Save the Strategy A C=6 tensor as .npy next to the EXR.",
    )
    _el["npy_prefix"] = host.add_text_input(
        "npy_prefix",
        "crypto_pack_c6",
        tooltip="Filename prefix for the saved C=6 .npy pack.",
    )
    _el["exr_file"] = host.add_text_input(
        "exr_file",
        "",
        tooltip="EXR to list. Filled after Write EXR, or paste a path.",
    )
    host.add_button("List object IDs", "list_object_ids")
    _el["id_list"] = host.add_text_input(
        "Object IDs",
        "Write an EXR, then List object IDs.",
        grow=True,
        read_only=True,
    )
    print(f"[{ADDON_ID}] registered")


def unregister() -> None:
    global _panel, _el
    _panel = None
    _el = {}
    print(f"[{ADDON_ID}] unregistered")
