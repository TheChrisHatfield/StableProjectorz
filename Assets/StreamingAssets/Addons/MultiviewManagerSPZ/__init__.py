"""
SPZ Multiview Manager

Makes multiview easier without replacing the built-in camera-count ribbon:
  1. Focus dial — radio-style pick among the views you already enabled
  2. Solo / Show all — isolate that column, then restore the layout
  3. Bookmark this view — save/recall that one camera's pose
  4. Layout presets — save/load the whole multiview setup by name
"""

from __future__ import annotations

import json
import os
import sys
from typing import Any, Dict, List, Optional

_root = os.path.dirname(os.path.abspath(__file__))
if _root not in sys.path:
    sys.path.insert(0, _root)

addon_system_dir = os.path.join(_root, "..", "..", "AddonSystem")
if os.path.exists(addon_system_dir):
    sys.path.insert(0, addon_system_dir)

try:
    import spz
except ImportError:
    print("[MultiviewManagerSPZ] Error: Could not import spz module")
    raise

ADDON_ID = "MultiviewManagerSPZ"
ADDON_TITLE = "SPZ Multiview Manager"

MAX_SLOTS = 6
_panel = None
_el: Dict[str, Any] = {}
_pre_isolate_snapshot: Optional[Dict[str, Any]] = None

_SLOT_PATH = os.path.join(_root, "slot_bookmarks.json")
_PRESETS_PATH = os.path.join(_root, "presets.json")


def _clear_pre_isolate() -> None:
    global _pre_isolate_snapshot
    _pre_isolate_snapshot = None


def _api():
    return spz.get_api()


def _show(msg: str, duration: float = 2.5) -> None:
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


def _load_json(path: str) -> dict:
    try:
        if os.path.isfile(path):
            with open(path, "r", encoding="utf-8") as f:
                data = json.load(f)
            if isinstance(data, dict):
                return data
    except Exception as e:
        print(f"[{ADDON_ID}] Failed to load {path}: {e}")
    return {}


def _save_json(path: str, payload: dict) -> None:
    try:
        with open(path, "w", encoding="utf-8") as f:
            json.dump(payload, f, indent=2)
    except Exception as e:
        print(f"[{ADDON_ID}] Failed to save {path}: {e}")


def _view_state() -> dict:
    try:
        return _api().view_cameras.get_state() or {}
    except Exception:
        return {}


def _pov_snapshot() -> dict:
    try:
        snap = _api().view_cameras.get_povs() or {}
        if snap.get("success") is False and not snap.get("povs"):
            return {}
        return snap
    except Exception:
        return {}


def _slot_label(index: int) -> str:
    return f"View {index + 1}"


def _active_count() -> int:
    state = _view_state()
    n = int(state.get("num_active", 1) or 1)
    return max(1, min(MAX_SLOTS, n))


def _working_view_index() -> int:
    """Dial is 1-based among currently active views (same order as the POV pins)."""
    n = _active_count()
    raw = int(_panel_value("focus_dial", 1) or 1)
    return max(0, min(n - 1, raw - 1))


def _sync_focus_dial() -> None:
    if _panel is None or not _el.get("focus_dial"):
        return
    n = _active_count()
    cur = int(_view_state().get("current_index", 0) or 0)
    cur = max(0, min(n - 1, cur))
    try:
        # Slider max is fixed at create time; clamp value to active count.
        _panel.set_value(_el["focus_dial"], float(cur + 1))
    except Exception:
        pass


def _preset_names() -> List[str]:
    presets = _load_json(_PRESETS_PATH)
    names = sorted(presets.keys())
    return names if names else ["(none)"]


def _preset_dropdown_index() -> int:
    raw = _panel_value("preset_pick", 0)
    try:
        return max(0, int(raw))
    except (TypeError, ValueError):
        return 0


def _preset_name_from_panel() -> str:
    name = str(_panel_value("preset_name", "") or "").strip()
    if name:
        return name
    names = _preset_names()
    if not names or names == ["(none)"]:
        return ""
    idx = _preset_dropdown_index()
    if 0 <= idx < len(names) and names[idx] != "(none)":
        return names[idx]
    return ""


def _refresh_preset_name_hint() -> None:
    if _panel is None or not _el.get("preset_name"):
        return
    names = _preset_names()
    if names and names[0] != "(none)":
        try:
            _panel.set_value(_el["preset_name"], names[0])
        except Exception:
            pass
    if _el.get("preset_pick"):
        try:
            _panel.set_value(_el["preset_pick"], 0)
        except Exception:
            pass


def _capture_pre_isolate_if_multiview() -> None:
    global _pre_isolate_snapshot
    if _pre_isolate_snapshot is not None:
        return
    snap = _pov_snapshot()
    num = int(snap.get("num_enabled", 0) or 0)
    if num > 1 and snap.get("povs"):
        _pre_isolate_snapshot = snap


# --- Primary actions: one dial drives solo + bookmark ---

def solo_focused_view() -> None:
    """Solo the view currently selected on the focus dial."""
    n = _active_count()
    if n <= 1:
        _show("Only one view is on — use the Multiview ribbon to enable more cameras first")
        return
    idx = _working_view_index()
    state = _view_state()
    active = state.get("active")
    if isinstance(active, list) and idx < len(active) and not active[idx]:
        _show(f"{_slot_label(idx)} is not enabled")
        return
    _capture_pre_isolate_if_multiview()
    ok = _api().view_cameras.isolate(idx)
    if ok:
        _api().view_cameras.set_current(idx)
        _show(f"Solo {_slot_label(idx)} · Show all to return")
    else:
        _show(f"Could not solo {_slot_label(idx)}")


def show_all_views() -> None:
    global _pre_isolate_snapshot
    povs = None
    if _pre_isolate_snapshot and _pre_isolate_snapshot.get("povs"):
        povs = _pre_isolate_snapshot["povs"]
    if not povs:
        _show("Nothing to restore — solo a view first")
        return
    ok = _api().view_cameras.restore_povs(povs)
    if ok:
        _pre_isolate_snapshot = None
        _sync_focus_dial()
        _show("All views restored")
    else:
        _show("Failed to restore multiview layout")


def save_focused_bookmark() -> None:
    """Save pose / FOV / pin for the dial-selected view only."""
    idx = _working_view_index()
    snap = _pov_snapshot()
    povs = snap.get("povs") or []
    if idx >= len(povs):
        _show(f"No camera data for {_slot_label(idx)}")
        return
    bookmarks = _load_json(_SLOT_PATH)
    bookmarks[str(idx)] = povs[idx]
    _save_json(_SLOT_PATH, bookmarks)
    _show(f"Saved bookmark for {_slot_label(idx)}")


def recall_focused_bookmark() -> None:
    idx = _working_view_index()
    bookmarks = _load_json(_SLOT_PATH)
    pov = bookmarks.get(str(idx))
    if not pov:
        _show(f"No bookmark yet for {_slot_label(idx)} — Save this view first")
        return
    ok = _api().view_cameras.apply_slot_pov(idx, pov)
    if ok:
        _api().view_cameras.set_current(idx)
        _show(f"Recalled {_slot_label(idx)}")
    else:
        _show(f"Failed to recall {_slot_label(idx)}")


def save_layout_preset() -> None:
    name = str(_panel_value("preset_name", "") or "").strip()
    if not name:
        _show("Type a name for this layout first")
        return
    snap = _pov_snapshot()
    if not snap.get("povs"):
        _show("Could not capture multiview layout")
        return
    presets = _load_json(_PRESETS_PATH)
    presets[name] = {
        "povs": snap["povs"],
        "num_enabled": snap.get("num_enabled"),
        "current_index": snap.get("current_index"),
    }
    _save_json(_PRESETS_PATH, presets)
    try:
        if _el.get("preset_name"):
            _panel.set_value(_el["preset_name"], name)
    except Exception:
        pass
    _show(f"Saved layout '{name}'")


def load_layout_preset() -> None:
    pick = _preset_name_from_panel()
    if not pick or pick == "(none)":
        _show("Type or pick a layout name to load")
        return
    presets = _load_json(_PRESETS_PATH)
    entry = presets.get(pick)
    if not entry or not entry.get("povs"):
        _show(f"No layout named '{pick}'")
        return
    ok = _api().view_cameras.restore_povs(entry["povs"])
    if ok:
        _clear_pre_isolate()
        if entry.get("current_index") is not None:
            _api().view_cameras.set_current(int(entry["current_index"]))
        _sync_focus_dial()
        _show(f"Loaded layout '{pick}'")
    else:
        _show(f"Failed to load '{pick}'")


def delete_layout_preset() -> None:
    pick = _preset_name_from_panel()
    if not pick or pick == "(none)":
        _show("Type or pick a layout name to delete")
        return
    presets = _load_json(_PRESETS_PATH)
    if pick not in presets:
        _show(f"No layout named '{pick}'")
        return
    del presets[pick]
    _save_json(_PRESETS_PATH, presets)
    _refresh_preset_name_hint()
    _show(f"Deleted layout '{pick}'")


def register() -> None:
    global _panel, _el
    api = _api()
    _panel = api.ui.create_panel(ADDON_ID, ADDON_TITLE)
    if not _panel:
        raise RuntimeError(
            f"{ADDON_ID}: create_panel failed — refusing load so Unity tears down the ribbon shell"
        )

    _el = {}
    state = _view_state()
    n = max(1, min(MAX_SLOTS, int(state.get("num_active", 1) or 1)))
    cur = max(0, min(n - 1, int(state.get("current_index", 0) or 0)))

    # One dial = which view you're working with (solo + bookmark target).
    # Camera count stays on the built-in Multiview ribbon — do not duplicate it here.
    # Labels stay short: foldouts carry the noun; buttons carry the verb (280px face, no wrap soup).
    _el["focus_dial"] = _panel.add_slider("View", 1, MAX_SLOTS, cur + 1)
    _panel.add_button("Solo", "solo_focused_view")
    _panel.add_button("Show All", "show_all_views")

    book = _panel.add_foldout("Pose bookmark", start_open=True)
    if book:
        b = type(_panel)(_panel._client, book, ADDON_ID)
        b.add_button("Save Pose", "save_focused_bookmark")
        b.add_button("Recall Pose", "recall_focused_bookmark")
    else:
        _panel.add_button("Save Pose", "save_focused_bookmark")
        _panel.add_button("Recall Pose", "recall_focused_bookmark")

    lay = _panel.add_foldout("Layout presets", start_open=True)
    if lay:
        p = type(_panel)(_panel._client, lay, ADDON_ID)
        _el["preset_name"] = p.add_text_input("Name", "")
        _el["preset_pick"] = p.add_dropdown("Saved", _preset_names(), 0)
        p.add_button("Save", "save_layout_preset")
        p.add_button("Load", "load_layout_preset")
        p.add_button("Delete", "delete_layout_preset")
        _panel.collapse_foldout(lay)
    else:
        _el["preset_name"] = _panel.add_text_input("Name", "")
        _el["preset_pick"] = _panel.add_dropdown("Saved", _preset_names(), 0)
        _panel.add_button("Save", "save_layout_preset")
        _panel.add_button("Load", "load_layout_preset")
        _panel.add_button("Delete", "delete_layout_preset")

    print(f"[{ADDON_ID}] registered")


def unregister() -> None:
    global _panel, _el, _pre_isolate_snapshot
    _panel = None
    _el = {}
    _pre_isolate_snapshot = None
    print(f"[{ADDON_ID}] unregistered")
