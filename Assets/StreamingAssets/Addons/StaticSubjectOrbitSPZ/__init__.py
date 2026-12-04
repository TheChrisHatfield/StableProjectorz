"""
Multi View Z

Poses the existing view cameras on a sphere around the selected bounds center.
Presets write the cameras. Reset restores the default Orbit. Generate stays the normal Generate Art button.
"""

from __future__ import annotations

import os
import sys
import tempfile
from typing import Any, Dict, List

_root = os.path.dirname(os.path.abspath(__file__))
if _root not in sys.path:
    sys.path.insert(0, _root)

addon_system_dir = os.path.join(_root, "..", "..", "AddonSystem")
if os.path.exists(addon_system_dir):
    sys.path.insert(0, addon_system_dir)

try:
    import spz
except ImportError:
    print("[StaticSubjectOrbitSPZ] Error: Could not import spz module")
    raise

import orbit_pose as pose
import orbit_preview
import orbit_user_presets as user_presets

ADDON_ID = "StaticSubjectOrbitSPZ"
ADDON_TITLE = "Multi View Z"

HELP = (
    "• Select only the character\n"
    "• Pick a preset, then Generate Art (not BG)\n"
    "• Depth or Klein mesh-depth on\n"
    "• Blur 0 · Ignore Depth off · preprocessor None\n"
    "• Local connection · clear skybox · no background\n"
    "• Re-fit after FOV, orbit, pan, or image size\n"
    "• Cardinal, Orbit, and Trio follow the mesh shape\n"
    "• Custom keeps a zoom you framed and fans it into the current preset\n"
    "• Look around orbits the model and leaves the preset cameras still\n"
    "• Tap a lit number to edit that shot, then Look around to leave it\n"
    "• Blend after Generate is on unless you turn it off\n"
    "• Add cameras (under Camera preview) is Catalog, Remove slot, and +/−\n"
    "• Named setups (under Presets) is Save / Load for your own lists\n"
    "• Save names a setup (angles, heading, FOV, Custom zoom) for later Load"
)

_panel = None
_el: Dict[str, Any] = {}
_modules: List[str] = pose.default_modules()
_locked = 0
_shot_edit = False
_layout = "orbit"
_custom_prior = None
# Preview square view type: "layout" (camera diagram) or "depth" (per-camera depth grid).
_preview_view = "layout"

_DIAL_ON = "#2F6F4E"
_DIAL_LOCKED = "#3C7DFF"
_DIAL_OFF = "#2A2A2A"

# Square camera-layout preview above Origin (open by default; the foldout collapses it).
_PREVIEW_CELL = 240
_PREVIEW_PATH = os.path.join(tempfile.gettempdir(), "spz_multiview_z_preview.png")
# Preview arrows (‹ ›) under the square. Larger than the default 28 px so they are easy to hit.
_PREVIEW_ARROW_SIDE = 36
# Caption under the preview square; it names the view that is showing.
_PREVIEW_CAPTION_LAYOUT = "Camera layout"
_PREVIEW_CAPTION_DEPTH = "Depth"
_SAVED_NONE = user_presets.NONE_LABEL
_user_presets = user_presets.UserPresetStore()
_saved_labels_shown: List[str] = [_SAVED_NONE]

# Depth preview is live: the square is bound to the same live depth texture the ControlNet Depth thumb shows.
# The C# side redraws it every frame, so there is no Python re-render loop.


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


def _set(key: str, value: Any) -> None:
    if _panel is None or not _el.get(key):
        return
    try:
        _panel.set_value(_el[key], value)
    except Exception:
        pass


def _catalog_ids() -> List[str]:
    return list(pose.CATALOG.keys())


def _module_line() -> str:
    if not _modules:
        return "(empty)"
    return ", ".join(f"{i + 1} {name}" for i, name in enumerate(_modules))


def _read_heading() -> float:
    try:
        return float(_panel_value("heading", 0.0) or 0.0)
    except (TypeError, ValueError):
        return 0.0


def _read_fov() -> float:
    try:
        return pose.clamp_fov(float(_panel_value("fov", 40.0) or 40.0))
    except (TypeError, ValueError):
        return 40.0


def _read_auto_blend(default: bool = True) -> bool:
    raw = _panel_value("auto_blend", default)
    if isinstance(raw, str):
        return raw.strip().lower() not in ("0", "false", "off", "")
    if raw is None:
        return default
    return bool(raw)


def _refresh_module_line() -> None:
    _set("modules", _module_line())


def _read_bounds():
    try:
        return _api().scene.get_selected_meshes_bounds()
    except Exception:
        return None


def _refresh_preview() -> None:
    """Redraw the preview square for the active view type (layout diagram or depth grid)."""
    if _panel is None or not _el.get("preview"):
        return
    if _preview_view == "depth":
        _set_depth_live(True)
        return
    try:
        snap = _api().view_cameras.get_povs() or {}
    except Exception:
        snap = {}
    if not orbit_preview.write_layout_png(_PREVIEW_PATH, snap, _read_bounds()):
        return
    try:
        _panel.set_art_icon_image(_el["preview"], _PREVIEW_PATH)
    except Exception:
        pass


def _set_depth_live(on: bool) -> bool:
    """Bind the preview square to the live depth texture (the one ControlNet Depth thumb shows), or release it.
    The C# side copies the thumb's pattern: R-channel shader, redrawn every frame, depth lock held while on."""
    if _panel is None or not _el.get("preview"):
        return False
    try:
        return bool(_panel.set_art_icon_live_depth(_el["preview"], on))
    except Exception as e:
        print(f"[{ADDON_ID}] live depth bind: {e}")
        return False


def _set_preview_caption(text: str) -> None:
    """Name the view under the preview square (Camera layout / Depth), so the user knows what is showing."""
    if _panel is None or not _el.get("preview"):
        return
    try:
        _panel.set_art_icon_label(_el["preview"], text)
    except Exception as e:
        print(f"[{ADDON_ID}] preview caption: {e}")


def show_layout_view() -> None:
    global _preview_view
    _preview_view = "layout"
    _set_preview_caption(_PREVIEW_CAPTION_LAYOUT)
    # Swap the layout PNG in first. set_art_icon_image releases the depth bind in the same UI call,
    # so the square never sits on an empty white face between the two.
    _refresh_preview()
    _set_depth_live(False)  # no-op when the PNG already released it; covers a failed PNG write
    _set("status", "Camera layout: where each enabled view camera sits around the mesh.")


def show_depth_view() -> None:
    global _preview_view
    _preview_view = "depth"
    if _panel is None or not _el.get("preview"):
        return
    if _set_depth_live(True):
        _set_preview_caption(_PREVIEW_CAPTION_DEPTH)
        _set("status", "Live depth: the same depth ControlNet Depth sends for the current view camera.")
        return
    # Live bind failed on the switch itself: fall back to the layout diagram so the square, caption and mode agree.
    _preview_view = "layout"
    _set_preview_caption(_PREVIEW_CAPTION_LAYOUT)
    _refresh_preview()  # PNG first, same seamless order as show_layout_view
    _set_depth_live(False)
    _set("status", "Live depth could not start. Showing the camera layout.")


_PREVIEW_VIEWS = ("layout", "depth")


def _step_preview_view(step: int) -> None:
    """Left / right arrow: move through the preview views and wrap at the ends."""
    current = _PREVIEW_VIEWS.index(_preview_view) if _preview_view in _PREVIEW_VIEWS else 0
    target = _PREVIEW_VIEWS[(current + step) % len(_PREVIEW_VIEWS)]
    if target == "depth":
        show_depth_view()
    else:
        show_layout_view()


def preview_view_prev() -> None:
    _step_preview_view(-1)


def preview_view_next() -> None:
    _step_preview_view(1)


def refresh_preview() -> None:
    """Click on the preview square: redraw it."""
    _refresh_preview()


def refresh_origin() -> None:
    bounds = _read_bounds()
    if not bounds:
        _set("origin", "select a mesh")
        return
    c = bounds["center"]
    _set("origin", f"{c['x']:.2f}, {c['y']:.2f}, {c['z']:.2f}")


def _sync_dial() -> None:
    global _locked
    if _locked >= len(_modules):
        _locked = 0
    _paint_dial()


def _paint_dial() -> None:
    keys = _el.get("dial") or []
    n = len(_modules)
    for i, element_id in enumerate(keys):
        if not element_id:
            continue
        if _shot_edit and i == _locked and i < n:
            color = _DIAL_LOCKED
        elif i < n:
            color = _DIAL_ON
        else:
            color = _DIAL_OFF
        try:
            _panel.set_art_icon_face(element_id, color)
        except Exception:
            pass


def look_around() -> None:
    global _shot_edit
    try:
        ok = bool(_api().view_cameras.free_look())
    except Exception:
        ok = False
    if not ok:
        _show("Pick a preset first")
        return
    _shot_edit = False
    _sync_dial()
    msg = "Look around. This orbit does not move the preset cameras."
    _set("status", msg)
    _show(msg, duration=4.0)


def _lock_camera(index: int) -> None:
    global _locked, _shot_edit
    if index < 0 or index >= len(_modules):
        _show(f"{index + 1} is not in this set")
        return
    try:
        ok = bool(_api().view_cameras.set_current(index))
    except Exception:
        ok = False
    if not ok:
        _set("status", f"could not lock camera {index + 1}")
        _show(f"Could not lock camera {index + 1}")
        return
    _locked = index
    _shot_edit = True
    _sync_dial()
    _refresh_preview()
    msg = f"Camera {index + 1}. Orbit or pan to change this shot."
    _set("status", msg)
    _show(msg, duration=4.0)


def select_camera_1() -> None:
    _lock_camera(0)


def select_camera_2() -> None:
    _lock_camera(1)


def select_camera_3() -> None:
    _lock_camera(2)


def select_camera_4() -> None:
    _lock_camera(3)


def select_camera_5() -> None:
    _lock_camera(4)


def select_camera_6() -> None:
    _lock_camera(5)


def add_catalog_module() -> None:
    global _layout
    layout_before = _layout
    _layout = ""
    ids = _catalog_ids()
    before = list(_modules)
    reason = pose.append_module(_modules, ids[_catalog_index()])
    _refresh_module_line()
    if reason:
        _layout = layout_before
        _set("status", reason)
        _show(reason)
        return
    if apply_orbit():
        return
    _layout = layout_before
    _modules[:] = before
    _refresh_module_line()
    _sync_dial()


def _catalog_index() -> int:
    ids = _catalog_ids()
    raw = _panel_value("catalog", 0)
    if isinstance(raw, str) and raw in ids:
        return ids.index(raw)
    try:
        return max(0, min(len(ids) - 1, int(raw)))
    except (TypeError, ValueError):
        return 0


def _remove_index() -> int:
    try:
        slot = int(float(_panel_value("remove_slot", 1) or 1))
    except (TypeError, ValueError):
        slot = 1
    return slot - 1


def remove_catalog_module() -> None:
    global _locked, _layout
    if len(_modules) <= 1:
        _set("status", "keep one module")
        _show("Keep at least one module")
        return
    layout_before = _layout
    _layout = ""
    before = list(_modules)
    locked_before = _locked
    index = _remove_index()
    reason = pose.remove_at(_modules, index)
    _refresh_module_line()
    if reason:
        _layout = layout_before
        _set("status", reason)
        _show(reason)
        return
    _locked = pose.lock_after_remove(locked_before, index, len(_modules))
    if apply_orbit():
        return
    _layout = layout_before
    _modules[:] = before
    _locked = locked_before
    _refresh_module_line()
    _sync_dial()


def _replace_modules(modules: List[str]) -> None:
    global _modules, _locked
    before = list(_modules)
    locked_before = _locked
    _modules = list(modules)
    _locked = 0
    _refresh_module_line()
    if apply_orbit():
        return
    _modules = before
    _locked = locked_before
    _refresh_module_line()
    _sync_dial()


def _apply_layout(name: str) -> None:
    global _layout, _modules, _locked
    before_layout = _layout
    before = list(_modules)
    locked_before = _locked
    _layout = name
    if apply_orbit():
        return
    _layout = before_layout
    _modules = before
    _locked = locked_before
    _refresh_module_line()
    _sync_dial()


def use_cardinal() -> None:
    _apply_layout("cardinal")


def use_orbit() -> None:
    _apply_layout("orbit")


def reset_modules() -> None:
    """Turn off the orbit cameras and leave the normal single station camera."""
    global _layout, _modules, _locked, _shot_edit, _custom_prior
    before_layout = _layout
    before = list(_modules)
    locked_before = _locked
    prior_before = _custom_prior
    _layout = ""
    _modules = ["front"]
    _locked = 0
    _custom_prior = None
    _refresh_module_line()
    try:
        ok = bool(_api().view_cameras.exit_to_station())
    except Exception:
        ok = False
    if ok:
        _shot_edit = False
        _sync_dial()
        _refresh_preview()
        msg = "One station camera. Extra views are off."
        _set("status", msg)
        _show(msg, duration=4.0)
        return
    _layout = before_layout
    _modules = before
    _locked = locked_before
    _custom_prior = prior_before
    _refresh_module_line()
    _sync_dial()
    _set("status", "could not reset cameras")
    _show("Could not reset the cameras")


def use_trio() -> None:
    _apply_layout("trio")


def _aspect_from(snap: dict) -> float:
    try:
        aspect = float(snap.get("content_aspect", 1.0) or 1.0)
        if aspect > 1e-4:
            return aspect
    except (TypeError, ValueError):
        pass
    return 1.0


def _installed_slots(snap: dict):
    """Slot count from the POV snapshot. None when the snapshot did not say."""
    raw = snap.get("count", None)
    if raw is None or raw == "":
        return None
    try:
        count = int(raw)
    except (TypeError, ValueError):
        return None
    if count < 1:
        return None
    return min(pose.MAX_SLOTS, count)


def apply_orbit() -> bool:
    global _modules, _locked, _shot_edit
    if not _modules:
        _set("status", "add a module")
        _show("Add a module first")
        return False
    try:
        bounds = _api().scene.get_selected_meshes_bounds()
    except Exception:
        bounds = None
    if not bounds:
        _set("origin", "select a mesh")
        _set("status", "select a mesh")
        _show("Select a mesh first")
        return False
    try:
        snap = _api().view_cameras.get_povs() or {}
    except Exception:
        snap = {}
    installed = _installed_slots(snap)
    if installed is None:
        _set("status", "could not read view cameras")
        _show("Could not read the view cameras")
        return False
    if len(_modules) > installed and not _layout:
        msg = f"only {installed} view cameras are installed"
        _set("status", msg)
        _show(msg)
        return False
    size = (bounds["size"]["x"], bounds["size"]["y"], bounds["size"]["z"])
    shape = pose.shape_class(size)
    modules_before = list(_modules)
    locked_before = _locked
    if _layout:
        adapted = pose.modules_for_preset(_layout, size)
        if len(adapted) > installed:
            msg = f"only {installed} view cameras are installed"
            _set("status", msg)
            _show(msg)
            return False
        if adapted != _modules:
            _modules = list(adapted)
            _locked = 0
            _refresh_module_line()
    try:
        if _custom_prior:
            kept = pose.adapt_modules_to_view(_modules, _custom_prior, _aspect_from(snap))
            kept_ids = [item[0] for item in kept]
            if kept_ids != list(_modules):
                _modules = kept_ids
                if _locked >= len(_modules):
                    _locked = max(0, len(_modules) - 1)
                _refresh_module_line()
            povs = pose.build_povs_from_prior(
                _modules,
                _custom_prior,
                aspect=_aspect_from(snap),
                installed_slots=installed,
                disabled_poses=snap.get("povs") or [],
            )
        else:
            povs = pose.build_povs(
                _modules,
                origin=(bounds["center"]["x"], bounds["center"]["y"], bounds["center"]["z"]),
                size=(bounds["size"]["x"], bounds["size"]["y"], bounds["size"]["z"]),
                fov=_read_fov(),
                front_heading_deg=_read_heading(),
                aspect=_aspect_from(snap),
                installed_slots=installed,
                disabled_poses=snap.get("povs") or [],
            )
        ok = _api().view_cameras.snap_povs(povs)
    except Exception:
        ok = False
    refresh_origin()
    if ok:
        if _custom_prior:
            msg = f"Custom {_layout or 'view'}: {len(_modules)} angles keep this zoom. Press Generate Art."
        else:
            msg = f"Wrote {len(_modules)} modules ({shape}). Press Generate Art."
        _set("status", msg)
        _show(msg, duration=4.0)
        _shot_edit = False
        _sync_dial()
        _refresh_preview()
        return True
    _modules = modules_before
    _locked = locked_before
    _refresh_module_line()
    _set("status", "snap failed")
    _show("Could not snap the view cameras")
    _sync_dial()
    return False


def _live_pose(snap: dict):
    if not isinstance(snap, dict):
        return None
    live = snap.get("live")
    if isinstance(live, dict) and live.get("position") and live.get("rotation"):
        return live
    povs = snap.get("povs") or []
    try:
        ix = int(snap.get("current_index") or 0)
    except (TypeError, ValueError):
        ix = 0
    for entry in povs:
        if isinstance(entry, dict) and int(entry.get("index", -1)) == ix:
            return entry
    return povs[0] if povs and isinstance(povs[0], dict) else None


def use_custom() -> None:
    """Frame the station camera, then fan that zoom into the current preset."""
    global _custom_prior
    bounds = _read_bounds()
    if not bounds:
        _set("origin", "select a mesh")
        _set("status", "select a mesh")
        _show("Select a mesh first")
        return
    try:
        snap = _api().view_cameras.get_povs() or {}
    except Exception:
        snap = {}
    live = _live_pose(snap)
    if not live:
        _set("status", "could not read the camera")
        _show("Could not read the camera")
        return
    pos = live.get("position") or {}
    rot = live.get("rotation") or {}
    try:
        fov = float(live.get("fov") or _read_fov())
    except (TypeError, ValueError):
        fov = _read_fov()
    center = bounds["center"]
    prior = pose.prior_from_camera(
        (pos.get("x", 0.0), pos.get("y", 0.0), pos.get("z", 0.0)),
        (rot.get("x", 0.0), rot.get("y", 0.0), rot.get("z", 0.0), rot.get("w", 1.0)),
        fov,
        (center["x"], center["y"], center["z"]),
    )
    previous = _custom_prior
    fov_before = _panel_value("fov", None)
    _custom_prior = prior
    _set("fov", round(prior["fov"], 1))
    if apply_orbit():
        return
    _custom_prior = previous
    if fov_before is not None:
        _set("fov", fov_before)


def refit_orbit() -> None:
    apply_orbit()


def _saved_dropdown_labels() -> List[str]:
    names = _user_presets.names()
    return names if names else [_SAVED_NONE]


def _sync_saved_dropdown(select_name: str = "") -> None:
    global _saved_labels_shown
    if _panel is None or not _el.get("saved_presets"):
        return
    labels = _saved_dropdown_labels()
    ix = 0
    want = user_presets.sanitize_name(select_name)
    if want:
        for i, name in enumerate(labels):
            if name.lower() == want.lower():
                ix = i
                break
    try:
        ok = _panel.set_dropdown_options(_el["saved_presets"], labels, ix)
    except Exception:
        ok = False
    if ok:
        _saved_labels_shown = list(labels)


def _selected_saved_name() -> str:
    labels = list(_saved_labels_shown) if _saved_labels_shown else _saved_dropdown_labels()
    raw = _panel_value("saved_presets", 0)
    try:
        if isinstance(raw, bool):
            raise TypeError("dropdown index")
        ix = int(raw)
    except (TypeError, ValueError):
        want = user_presets.sanitize_name(raw)
        if want:
            for i, name in enumerate(labels):
                if name.lower() == want.lower():
                    return name
        ix = 0
    if ix < 0 or ix >= len(labels):
        return ""
    name = labels[ix]
    return "" if name == _SAVED_NONE else name


def save_user_preset() -> None:
    name = user_presets.sanitize_name(_panel_value("preset_name", ""))
    if not name:
        msg = "Type a name for this preset, then Save"
        _set("status", msg)
        _show(msg, duration=4.0)
        return
    rec = {
        "name": name,
        "modules": list(_modules),
        "layout": _layout or "",
        "heading": _read_heading(),
        "fov": _read_fov(),
        "custom_prior": _custom_prior,
        "auto_blend": _read_auto_blend(True),
    }
    err = _user_presets.upsert(rec)
    if err:
        _set("status", err)
        _show(err)
        return
    _sync_saved_dropdown(name)
    msg = f"Saved preset “{name}”"
    _set("status", msg)
    _show(msg, duration=4.0)


def load_user_preset() -> None:
    global _layout, _modules, _locked, _custom_prior
    name = _selected_saved_name() or user_presets.sanitize_name(_panel_value("preset_name", ""))
    rec = _user_presets.get(name)
    if rec is None:
        msg = "Pick a saved preset to load"
        _set("status", msg)
        _show(msg)
        return
    heading_before = _panel_value("heading", None)
    fov_before = _panel_value("fov", None)
    blend_before = _panel_value("auto_blend", None)
    name_before = _panel_value("preset_name", None)
    layout_before = _layout
    modules_before = list(_modules)
    locked_before = _locked
    prior_before = _custom_prior
    prior = rec.get("custom_prior")
    aim = prior.get("aim") if isinstance(prior, dict) else None
    if prior is not None and isinstance(aim, (list, tuple)) and len(aim) == 3:
        prior = dict(prior)
        prior["aim"] = (float(aim[0]), float(aim[1]), float(aim[2]))
    _set("preset_name", rec["name"])
    _set("heading", rec["heading"])
    _set("fov", rec["fov"])
    _set("auto_blend", rec["auto_blend"])
    set_auto_blend()
    # Exact saved cameras — do not re-run Cardinal/Orbit/Trio shape retarget on Load.
    _layout = ""
    _custom_prior = prior
    _modules = list(rec["modules"])
    _locked = 0
    _refresh_module_line()
    if apply_orbit():
        _sync_saved_dropdown(rec["name"])
        msg = f"Loaded preset “{rec['name']}”"
        _set("status", msg)
        _show(msg, duration=4.0)
        return
    _layout = layout_before
    _modules = modules_before
    _locked = locked_before
    _custom_prior = prior_before
    _refresh_module_line()
    _sync_dial()
    if heading_before is not None:
        _set("heading", heading_before)
    if fov_before is not None:
        _set("fov", fov_before)
    if blend_before is not None:
        _set("auto_blend", blend_before)
        set_auto_blend()
    if name_before is not None:
        _set("preset_name", name_before)


def delete_user_preset() -> None:
    name = _selected_saved_name() or user_presets.sanitize_name(_panel_value("preset_name", ""))
    err = _user_presets.delete(name)
    if err:
        _set("status", err)
        _show(err)
        return
    _sync_saved_dropdown()
    msg = f"Deleted preset “{name}”"
    _set("status", msg)
    _show(msg, duration=4.0)


def delete_all_user_presets() -> None:
    n = len(_user_presets.all())
    unread = bool(getattr(_user_presets, "_unreadable", False))
    err = _user_presets.delete_all()
    if err:
        _set("status", err)
        _show(err)
        return
    _sync_saved_dropdown()
    if unread:
        msg = "Preset file was unreadable and was moved aside"
    elif n <= 0:
        msg = "No saved presets"
    else:
        msg = f"Deleted {n} saved presets"
    _set("status", msg)
    _show(msg, duration=4.0)


def set_auto_blend() -> None:
    enabled = _read_auto_blend(True)
    try:
        _api().view_cameras.set_auto_blend(enabled)
    except Exception:
        pass


def register() -> None:
    global _panel, _el, _modules, _preview_view, _saved_labels_shown
    # Re-register: release the old depth bind and start on the layout view so the new cell's
    # caption ("Camera layout") matches what the square shows.
    _set_depth_live(False)
    _preview_view = "layout"
    api = _api()
    _panel = api.ui.create_panel(ADDON_ID, ADDON_TITLE)
    if not _panel:
        raise RuntimeError(
            f"{ADDON_ID}: create_panel failed — refusing load so Unity tears down the ribbon shell"
        )
    _el = {}
    _modules = pose.default_modules()
    # Camera preview first: right under the panel title, above Origin. Open by default.
    preview_fold = _panel.add_foldout("Camera preview", start_open=True)
    preview_host = type(_panel)(_panel._client, preview_fold, ADDON_ID) if preview_fold else _panel
    preview_row = preview_host.add_art_icon_row(cell_width=_PREVIEW_CELL, cell_height=_PREVIEW_CELL, columns=1)
    preview_cell_host = type(_panel)(_panel._client, preview_row, ADDON_ID) if preview_row else preview_host
    _el["preview"] = preview_cell_host.add_art_icon(
        "Camera layout",
        "refresh_preview",
        icon="Image",
        face_color="#262626",
        tooltip="Enabled cameras around the selected mesh. Click to refresh.",
        width=_PREVIEW_CELL,
        height=_PREVIEW_CELL,
    )
    # View switch under the preview square: left / right arrows step between camera layout and depth.
    # Centered under the preview square (the square is centered by its art-icon row).
    view_row = preview_host.add_inline_button_row(align="center")
    view_host = type(_panel)(_panel._client, view_row, ADDON_ID) if view_row else preview_host
    view_host.add_button(
        "‹",
        "preview_view_prev",
        compact=True,
        compact_side=_PREVIEW_ARROW_SIDE,
        tooltip="Previous preview: camera layout or depth",
    )
    view_host.add_button(
        "›",
        "preview_view_next",
        compact=True,
        compact_side=_PREVIEW_ARROW_SIDE,
        tooltip="Next preview: camera layout or depth",
    )
    compose_fold = preview_host.add_foldout(
        "Add cameras",
        start_open=True,
        tooltip="Build the 1–6 angle list. Catalog picks the next shot; + adds it; − removes a slot.",
    )
    compose_host = type(_panel)(_panel._client, compose_fold, ADDON_ID) if compose_fold else preview_host
    _el["modules"] = compose_host.add_text_input(
        "Modules",
        _module_line(),
        read_only=True,
        tooltip="The 1–6 angles in this set. Cardinal / Orbit / Trio rewrite this list.",
    )
    _el["catalog"] = compose_host.add_dropdown(
        "Catalog",
        _catalog_ids(),
        0,
        tooltip="Angle to add with +. Does not change cameras until you press +.",
    )
    _el["remove_slot"] = compose_host.add_slider(
        "Remove slot",
        1,
        pose.MAX_SLOTS,
        1,
        tooltip="Which camera number − removes. Slot 1 is the first in Modules.",
    )
    sign_row = compose_host.add_inline_button_row()
    sign_host = type(_panel)(_panel._client, sign_row, ADDON_ID) if sign_row else compose_host
    sign_host.add_button("+", "add_catalog_module", compact=True, compact_side=32, tooltip="Add angle")
    sign_host.add_button("−", "remove_catalog_module", compact=True, compact_side=32, tooltip="Remove angle")
    # Camera settings foldout: right under Camera preview. Holds the 1-6 camera dial, Look around, and Blend after Generate.
    camera_fold = _panel.add_foldout("Camera settings", start_open=True)
    camera_host = type(_panel)(_panel._client, camera_fold, ADDON_ID) if camera_fold else _panel
    dial_row = camera_host.add_art_icon_row()
    dial_host = type(_panel)(_panel._client, dial_row, ADDON_ID) if dial_row else camera_host
    _el["dial"] = [
        dial_host.add_art_icon(str(i + 1), f"select_camera_{i + 1}", icon="Circle", face_color=_DIAL_ON)
        for i in range(pose.MAX_SLOTS)
    ]
    _sync_dial()
    camera_host.add_button(
        "Look around",
        "look_around",
        tooltip="Orbit the model without moving the preset cameras",
    )
    # Blend sits directly under Look around so the end user reads them as one pair.
    _el["auto_blend"] = camera_host.add_toggle(
        "Blend after Generate",
        default_on=True,
        callback="set_auto_blend",
        tooltip="Turn off to keep the single view after Generate. The 1–6 paint numbers stay hidden.",
    )
    # Presets stay a drop-tab, but they always live inside Camera settings (not a sibling of Settings).
    preset_fold = camera_host.add_foldout("Presets", start_open=True)
    preset_host = type(_panel)(_panel._client, preset_fold, ADDON_ID) if preset_fold else camera_host
    preset_host.add_button("Cardinal", "use_cardinal")
    preset_host.add_button("Orbit", "use_orbit")
    preset_host.add_button("Trio", "use_trio")
    preset_host.add_button(
        "Custom",
        "use_custom",
        tooltip="Frame a close-up on the station camera, then fan that zoom into Cardinal, Orbit, or Trio",
    )
    preset_host.add_button("Re-fit", "refit_orbit")
    preset_host.add_button("Reset", "reset_modules", tooltip="Turn off the extra cameras and return to one station camera")
    library_fold = preset_host.add_foldout(
        "Named setups",
        start_open=True,
        tooltip="Save this camera list under a name, or load one you saved earlier.",
    )
    library_host = type(_panel)(_panel._client, library_fold, ADDON_ID) if library_fold else preset_host
    _el["preset_name"] = library_host.add_text_input(
        "Name",
        "",
        tooltip="Type a name, then Save. Load and Delete use the Saved list or this name.",
    )
    saved_labels = _saved_dropdown_labels()
    _saved_labels_shown = list(saved_labels)
    _el["saved_presets"] = library_host.add_dropdown(
        "Saved",
        saved_labels,
        0,
        tooltip="Your saved camera setups. Load applies them. Delete removes the selected one.",
    )
    save_row = library_host.add_inline_button_row()
    save_host = type(_panel)(_panel._client, save_row, ADDON_ID) if save_row else library_host
    save_host.add_button(
        "Save",
        "save_user_preset",
        compact=True,
        compact_side=32,
        icon="Save",
        tooltip="Save the current cameras under the name above",
    )
    save_host.add_button(
        "Load",
        "load_user_preset",
        compact=True,
        compact_side=32,
        icon="Folder",
        tooltip="Apply the selected saved preset",
    )
    save_host.add_button(
        "Delete",
        "delete_user_preset",
        compact=True,
        compact_side=32,
        icon="Trash",
        tooltip="Delete the selected saved preset",
    )
    save_host.add_button(
        "Delete all",
        "delete_all_user_presets",
        compact=True,
        compact_side=32,
        icon="TrashAll",
        tooltip="Delete every saved preset in the local list",
    )
    # Leave Camera preview / Add cameras / Presets / Named setups open.

    # Settings foldout: origin, heading, FOV (module catalog lives under Camera preview).
    settings_fold = _panel.add_foldout("Settings", start_open=True)
    settings_host = type(_panel)(_panel._client, settings_fold, ADDON_ID) if settings_fold else _panel
    _el["origin"] = settings_host.add_text_input("Origin", "select a mesh", read_only=True)
    _el["heading"] = settings_host.add_slider("Front heading", -180, 180, 0)
    _el["fov"] = settings_host.add_slider("FOV", 1, 179, 40)
    _el["status"] = _panel.add_text_input("Status", "Orbit is ready. A preset writes the cameras.", read_only=True)
    help_fold = _panel.add_foldout("Before Generate", start_open=True)
    help_host = type(_panel)(_panel._client, help_fold, ADDON_ID) if help_fold else _panel
    _el["help"] = help_host.add_text_input("Notes", HELP, read_only=True, grow=True)
    if help_fold:
        _panel.collapse_foldout(help_fold)
    refresh_origin()
    set_auto_blend()
    _refresh_preview()
    print(f"[{ADDON_ID}] registered")


def unregister() -> None:
    global _panel, _el
    _set_depth_live(False)
    _panel = None
    _el = {}
    print(f"[{ADDON_ID}] unregistered")
