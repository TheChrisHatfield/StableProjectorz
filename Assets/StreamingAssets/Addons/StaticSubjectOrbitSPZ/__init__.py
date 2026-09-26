"""
Multi View Z

Poses the existing view cameras on a sphere around the selected bounds center.
Apply writes cameras. Generate stays the normal Generate Art button.
"""

from __future__ import annotations

import os
import sys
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

ADDON_ID = "StaticSubjectOrbitSPZ"
ADDON_TITLE = "Multi View Z"

HELP = (
    "Select only the character. Hide or isolate other meshes. Generate uses that same selection. "
    "A partial inpaint mask blanks other columns outside the txt2img Projections Masking path "
    "(that path uses a white mask; a skybox or background image does not). "
    "Projections Masking Generate is txt2img. The projected picture is the result. "
    "Turn on depth, or Klein mesh-depth, so the orbit is in the control image. "
    "Normals stay blank in the preview until Generate, which forces a three-frame render, "
    "so a normals unit can still be the shot. Use a local connection, not Cloud Inference. "
    "Leave depth blur at 0. Leave Ignore Depth or Normals off. Leave the depth preprocessor on None. "
    "Leave Tileable off. Keep the skybox clear and no background image selected so Generate Art stays txt2img. "
    "Press Generate Art, not Generate BG. "
    "The multi-view FOV slider, orbit, pan, dolly, and focus move the cameras. Re-fit after using them. "
    "Sort / Order-pins replaces the column centers. Re-fit after that too. "
    "Re-fit after changing Stable Diffusion width or height. "
    "A reference-only unit does not carry the orbit. "
    "After Apply the viewport stays one view of the character. The other angles are used only when you press Generate Art. "
    "Moving a view camera afterward does not move that generation."
)

_panel = None
_el: Dict[str, Any] = {}
_modules: List[str] = pose.default_modules()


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


def _refresh_module_line() -> None:
    _set("modules", _module_line())


def _read_bounds():
    try:
        return _api().scene.get_selected_meshes_bounds()
    except Exception:
        return None


def refresh_origin() -> None:
    bounds = _read_bounds()
    if not bounds:
        _set("origin", "select a mesh")
        return
    c = bounds["center"]
    _set("origin", f"{c['x']:.2f}, {c['y']:.2f}, {c['z']:.2f}")


def add_catalog_module() -> None:
    ids = _catalog_ids()
    before = list(_modules)
    reason = pose.append_module(_modules, ids[_catalog_index()])
    _refresh_module_line()
    if reason:
        _set("status", reason)
        _show(reason)
        return
    if apply_orbit():
        return
    _modules[:] = before
    _refresh_module_line()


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
    if len(_modules) <= 1:
        _set("status", "keep one module")
        _show("Keep at least one module")
        return
    before = list(_modules)
    reason = pose.remove_at(_modules, _remove_index())
    _refresh_module_line()
    if reason:
        _set("status", reason)
        _show(reason)
        return
    if apply_orbit():
        return
    _modules[:] = before
    _refresh_module_line()


def use_cardinal() -> None:
    global _modules
    _modules = pose.preset_cardinal()
    _refresh_module_line()
    _set("status", "Cardinal (not written until Apply)")


def use_orbit() -> None:
    global _modules
    _modules = pose.preset_orbit()
    _refresh_module_line()
    _set("status", "Orbit 60 x 6 (not written until Apply)")


def use_trio() -> None:
    global _modules
    _modules = pose.preset_trio()
    _refresh_module_line()
    _set("status", "Trio (not written until Apply)")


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
    if not _modules:
        _set("status", "add a module")
        _show("Add a module before Apply")
        return False
    try:
        bounds = _api().scene.get_selected_meshes_bounds()
    except Exception:
        bounds = None
    if not bounds:
        _set("origin", "select a mesh")
        _set("status", "select a mesh")
        _show("Select a mesh before Apply")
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
    if len(_modules) > installed:
        msg = f"only {installed} view cameras are installed"
        _set("status", msg)
        _show(msg)
        return False
    try:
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
        msg = f"Wrote {len(_modules)} modules. Press Generate Art."
        _set("status", msg)
        _show(msg, duration=4.0)
        return True
    _set("status", "snap failed")
    _show("Could not snap the view cameras")
    return False


def refit_orbit() -> None:
    apply_orbit()


def register() -> None:
    global _panel, _el, _modules
    api = _api()
    _panel = api.ui.create_panel(ADDON_ID, ADDON_TITLE)
    if not _panel:
        raise RuntimeError(
            f"{ADDON_ID}: create_panel failed — refusing load so Unity tears down the ribbon shell"
        )
    _el = {}
    _modules = pose.default_modules()
    _el["origin"] = _panel.add_text_input("Origin", "select a mesh", read_only=True)
    _el["heading"] = _panel.add_slider("Front heading", -180, 180, 0)
    _el["fov"] = _panel.add_slider("FOV", 1, 179, 40)
    _el["modules"] = _panel.add_text_input("Modules", _module_line(), read_only=True)
    _el["catalog"] = _panel.add_dropdown("Catalog", _catalog_ids(), 0)
    _el["remove_slot"] = _panel.add_slider("Remove slot", 1, pose.MAX_SLOTS, 1)
    _panel.add_button("Add", "add_catalog_module")
    _panel.add_button("Remove", "remove_catalog_module")
    _panel.add_button("Cardinal", "use_cardinal")
    _panel.add_button("Orbit", "use_orbit")
    _panel.add_button("Trio", "use_trio")
    _panel.add_button("Re-fit", "refit_orbit")
    _panel.add_button("Apply", "apply_orbit")
    _el["status"] = _panel.add_text_input("Status", "Orbit is ready. Apply writes cameras.", read_only=True)
    _el["help"] = _panel.add_text_input("Before Generate", HELP, read_only=True, grow=True)
    refresh_origin()
    print(f"[{ADDON_ID}] registered")


def unregister() -> None:
    global _panel, _el
    _panel = None
    _el = {}
    print(f"[{ADDON_ID}] unregistered")
