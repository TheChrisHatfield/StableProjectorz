# SPDX-License-Identifier: MIT
"""
SPZ GO - Substance Painter bridge. Installed to python/modules/SpzGo/ by install_into_painter.py and
started by spz_go_autoload.py (python/startup/, which Painter always loads).

Protocol (same literals as the Blender bridge and SPZ; pinned by contract tests):
  * SPZ -> Painter: SPZ writes from_spz.fbx + from_spz.spz_go_ready. The watcher creates a project
    from it, or reloads the mesh into the project that is already open.
  * Painter -> SPZ: SPZ drops spz_go_pull_request.json. The watcher exports the mesh and textures to
    from_painter.fbx (+ maps beside it), then POSTs /api/v1/meshes/import.
  * Menu "SPZ GO" in Painter's menu bar: the same two actions on demand.

Painter API calls run on Painter's Qt main thread only. HTTP calls to SPZ run on worker threads;
their results come back through a queue that a QTimer drains, so Painter's UI never waits on SPZ.

Status lines go to the console and to painter_bridge.log in the exchange folder.
"""

from __future__ import annotations

import os
import queue
import threading
import time
from typing import Tuple

try:
    from . import spz_http  # type: ignore
except ImportError:  # Painter loads this file as a flat module from SpzGo/
    import spz_http  # type: ignore

HOST_ID = "painter"
BASE_URL_ENV = "SPZ_BASE_URL"
DEFAULT_BASE_URL = "http://127.0.0.1:5557"
EXCHANGE_ROOT_NAME = "StableProjectorzGO_exchange"
EXCHANGE_SUBDIR = HOST_ID
PULL_REQUEST_NAME = "spz_go_pull_request.json"
SPZ_PULL_BASENAME = "from_spz"
READY_STAMP_SUFFIX = ".spz_go_ready"
PAINTER_PUSH_BASENAME = "from_painter"
LOG_NAME = "painter_bridge.log"
TICK_MS = 100            # drains worker results this often
WATCH_EVERY_TICKS = 15   # ~1.5 s between exchange-folder polls
MIN_FBX_BYTES = 32
# Preferred Painter predefined presets, matched against the preset name (lowercase).
PRESET_HINTS = ("metallic roughness", "standard material", "pbr", "generic")

_timer = None
_menu = None
_tick_count = 0
_http_queue: "queue.Queue" = queue.Queue()
_exdir = None              # resolved exchange folder for the open SPZ project
_exdir_refreshing = False
_exdir_fail_until = 0.0
_exdir_err = ""
_busy = False              # a Painter reload is in flight; see _is_busy()
_busy_since = 0.0
BUSY_TIMEOUT_S = 120.0
_plugin_started_at = 0.0
_stale_pull_cleared = False
_bound_exdir = ""
_bound_at = 0.0
_last_ready_fp = None
_seeded = False
_last_failed_pull_fp = None
_warned_unresolved_at = 0.0


# --- logging ----------------------------------------------------------------------------------

def _log(msg: str) -> None:
    print("SPZ GO (Painter): " + msg)
    if _exdir:
        try:
            with open(os.path.join(_exdir, LOG_NAME), "a", encoding="utf-8") as f:
                f.write(time.strftime("[%Y-%m-%d %H:%M:%S] ") + msg + "\n")
        except OSError:
            pass


def base_url() -> str:
    return os.environ.get(BASE_URL_ENV) or DEFAULT_BASE_URL


def _fingerprint(path: str):
    try:
        st = os.stat(path)
        return (st.st_mtime_ns, st.st_size)
    except OSError:
        return None


# --- worker threads for SPZ HTTP ------------------------------------------------------------------

def _submit_http(fn, on_done) -> None:
    """Run a blocking SPZ call on a worker thread. on_done(result, exc) runs on Painter's main thread."""

    def _work():
        try:
            res, exc = fn(), None
        except Exception as e:  # delivered to on_done
            res, exc = None, e
        _http_queue.put((on_done, res, exc))

    threading.Thread(target=_work, name="SPZ GO Painter HTTP", daemon=True).start()


def _drain_http() -> None:
    while True:
        try:
            cb, res, exc = _http_queue.get_nowait()
        except queue.Empty:
            return
        try:
            cb(res, exc)
        except Exception as e:
            _log("callback failed: " + str(e))


def _refresh_exdir() -> None:
    """Re-read the exchange folder from SPZ on a worker thread (one request in flight at a time)."""
    global _exdir_refreshing
    if _exdir_refreshing or time.time() < _exdir_fail_until:
        return
    _exdir_refreshing = True
    url = base_url()

    def _fetch():
        info = spz_http.get_project_info(url)
        if not (info.get("data_dir_available") and info.get("data_dir")):
            raise RuntimeError("no project data_dir in SPZ - save a StableProjectorz project first")
        return str(info["data_dir"])

    def _done(res, exc):
        global _exdir, _exdir_refreshing, _exdir_fail_until, _exdir_err
        _exdir_refreshing = False
        if exc is not None:
            _exdir_err = str(exc)
            _exdir_fail_until = time.time() + 10.0
            return
        exdir = os.path.join(res, EXCHANGE_ROOT_NAME, EXCHANGE_SUBDIR)
        try:
            os.makedirs(exdir, exist_ok=True)
        except OSError as e:
            _exdir_err = "could not create exchange dir: " + str(e)
            _exdir_fail_until = time.time() + 10.0
            return
        _exdir_err = ""
        _exdir_fail_until = 0.0
        _exdir = exdir

    _submit_http(_fetch, _done)


# --- Painter API (main thread only) -----------------------------------------------------------

def _painter_modules():
    import substance_painter.export as export  # type: ignore
    import substance_painter.project as project  # type: ignore
    import substance_painter.textureset as textureset  # type: ignore
    return project, export, textureset


def _attr_str(obj, attr: str) -> str:
    """Painter exposes names as plain str attributes (PredefinedExportPreset.name / .url) or as
    str subclasses that are also callable (make_callable: TextureSet.name). Calling the latter
    logs a deprecation warning, so a str value is always taken as-is and only non-str callables
    are called."""
    v = getattr(obj, attr, "")
    if isinstance(v, str):
        return str(v)
    return str(v() if callable(v) else v)


def _name_of(obj) -> str:
    return _attr_str(obj, "name")


def _pick_preset(export) -> Tuple[str, str]:
    """(url, name) of the best predefined export preset for SPZ's PBR channels.

    Painter's predefined presets are a fixed list. Prefer a metallic-roughness / standard PBR
    preset; "2D View" is a single base-colour map, so it is never chosen when anything else exists.
    The full list is logged whenever no preferred preset matches, so the choice can be audited.
    """
    presets = list(export.list_predefined_export_presets())
    named = [(_attr_str(p, "name"), p) for p in presets]
    for hint in PRESET_HINTS:
        for name, preset in named:
            if hint in name.lower():
                return _attr_str(preset, "url"), name
    usable = [(n, p) for n, p in named if "2d" not in n.lower()]
    _log("no PBR preset matched; predefined presets: " + ", ".join(n for n, _ in named))
    if usable:
        return _attr_str(usable[0][1], "url"), usable[0][0]
    if named:
        return _attr_str(named[0][1], "url"), named[0][0]
    raise RuntimeError("Painter lists no predefined export presets")


def _open_or_reload(mesh_path: str) -> None:
    """Create the project from mesh_path, or reload the mesh into the project already open.

    Never closes a project: closing silently would drop the user's unsaved work.
    """
    project, _, _ = _painter_modules()
    if _is_busy():
        raise RuntimeError("Painter is busy; try again in a moment")
    if not project.is_open():
        project.create(mesh_file_path=mesh_path, settings=project.Settings())
        _log("created project from " + mesh_path)
        return

    def _status(status):
        _set_busy(False)
        text = str(status)
        if "success" in text.lower():
            _log("reloaded mesh from " + mesh_path)
        else:
            _log("mesh reload failed (" + text + ") for " + mesh_path)

    _set_busy(True)
    try:
        project.reload_mesh(mesh_path, project.MeshReloadingSettings(), _status)
    except Exception:
        _set_busy(False)
        raise


def _set_busy(on: bool) -> None:
    global _busy, _busy_since
    _busy = on
    _busy_since = time.time() if on else 0.0


def _is_busy() -> bool:
    """True while a Painter reload is in flight or Painter reports itself busy.

    Our own flag is cleared by the reload callback. If that callback never arrives (Painter dropped it,
    the user dismissed a dialog), the flag would stay set and the watcher would ignore every later
    request. So the flag expires after BUSY_TIMEOUT_S, and Painter's own is_busy() is also consulted.
    """
    global _busy
    if _busy and time.time() - _busy_since > BUSY_TIMEOUT_S:
        _log("reload callback did not arrive within %d s; clearing the busy flag" % BUSY_TIMEOUT_S)
        _set_busy(False)
    if _busy:
        return True
    try:
        project, _, _ = _painter_modules()
        return bool(project.is_busy())
    except Exception:
        return False


def _export_current_model(exdir: str) -> Tuple[str, str]:
    """Write from_painter.fbx and the texture maps beside it. Returns (mesh_path, summary)."""
    project, export, textureset = _painter_modules()
    if not project.is_open():
        raise RuntimeError("no project is open in Painter - import a model from SPZ first")
    if project.is_busy():
        raise RuntimeError("Painter is busy; try again in a moment")
    mesh_out = os.path.join(exdir, PAINTER_PUSH_BASENAME + ".fbx")
    mesh_res = export.export_mesh(mesh_out, export.MeshExportOption.TriangulatedMesh)
    if not os.path.isfile(mesh_out) or os.path.getsize(mesh_out) <= MIN_FBX_BYTES:
        raise RuntimeError("Painter mesh export wrote nothing: " + repr(mesh_res))

    preset_url, preset_name = _pick_preset(export)
    config = {
        "exportPath": exdir,
        "exportShaderParams": False,
        "defaultExportPreset": preset_url,
        "exportParameters": [
            {"parameters": {"fileFormat": "png", "bitDepth": "16", "paddingAlgorithm": "infinite"}}
        ],
    }
    sets = [{"rootPath": _name_of(s)} for s in textureset.all_texture_sets()]
    if sets:
        config["exportList"] = sets
    tex_res = export.export_project_textures(config)
    status = str(getattr(tex_res, "status", ""))
    if "success" not in status.lower():
        raise RuntimeError("Painter texture export " + status + ": " + str(getattr(tex_res, "message", "")))
    count = sum(len(v) for v in getattr(tex_res, "textures", {}).values())
    return mesh_out, "preset '%s', %d map(s)" % (preset_name, count)


# --- actions ----------------------------------------------------------------------------------

def _push_current_model(exdir: str, on_exported=None) -> None:
    """Export the open project and ask SPZ to import it. The HTTP import runs on a worker thread."""
    mesh_out, summary = _export_current_model(exdir)
    if on_exported is not None:
        on_exported()
    url = base_url()

    def _import_done(res, exc):
        if exc is not None:
            _log("SPZ import request failed: " + str(exc))
        elif isinstance(res, dict) and res.get("success") is True:
            _log("SPZ imported " + mesh_out)
        else:
            _log("SPZ import not OK: " + repr(res))

    _submit_http(lambda: spz_http.post_import_3d_model(url, mesh_out, host_id=HOST_ID), _import_done)
    _log("exported " + summary + " -> " + mesh_out)


def request_import_from_spz() -> None:
    """SPZ -> Painter: ask SPZ to export its model, then open it here once SPZ has written it."""
    exdir = _exdir
    if not exdir:
        raise RuntimeError(_exdir_err or "SPZ has not answered yet - is StableProjectorz running with a saved project?")
    fbx = os.path.join(exdir, SPZ_PULL_BASENAME + ".fbx")
    url = base_url()

    def _req():
        return spz_http.post_export_3d_to_path(url, fbx, host_id=HOST_ID)

    def _done(res, exc):
        if exc is not None or not (isinstance(res, dict) and res.get("success") is True):
            _log("SPZ export request failed: " + str(exc or res))
            return
        if os.path.isfile(fbx) and os.path.getsize(fbx) > MIN_FBX_BYTES:
            _open_from_file(fbx)
        else:
            _log("SPZ reported OK but " + fbx + " is not written")

    _submit_http(_req, _done)
    _log("asked SPZ to export its model")


def request_export_to_spz() -> None:
    """Painter -> SPZ: send the open project's mesh and textures to SPZ."""
    exdir = _exdir
    if not exdir:
        raise RuntimeError(_exdir_err or "SPZ has not answered yet - is StableProjectorz running with a saved project?")
    _push_current_model(exdir)


def _open_from_file(fbx: str) -> None:
    try:
        _open_or_reload(fbx)
    except Exception as e:
        _log("open failed: " + str(e))


# --- pull requests and stamps ------------------------------------------------------------------

def _consume_pull_request(exdir: str) -> None:
    """Answer an SPZ Import request. The marker is removed only after the export succeeds."""
    global _last_failed_pull_fp
    req = os.path.join(exdir, PULL_REQUEST_NAME)
    if not os.path.isfile(req) or not spz_http.pull_request_targets_host(req, HOST_ID):
        return
    fp = _fingerprint(req)
    if fp is not None and fp == _last_failed_pull_fp:
        return

    def _clear_marker():
        try:
            os.remove(req)
        except OSError as e:
            _log("could not clear pull request: " + str(e))

    try:
        _push_current_model(exdir, on_exported=_clear_marker)
        _last_failed_pull_fp = None
    except Exception as e:
        _last_failed_pull_fp = fp
        _log("pull request -> export FAILED: " + str(e) + " (marker kept; press Import in SPZ again)")


def _first_sight_is_leftover(stamp_path: str, fingerprint, started_at: float) -> bool:
    """True when the first stamp seen should not open a Painter project (written before start)."""
    if fingerprint is None:
        return True
    try:
        mtime = os.stat(stamp_path).st_mtime
    except OSError:
        return True
    return mtime < (started_at - 1.0)


def _drop_pull_if_leftover(exdir: str, started_at: float) -> None:
    req = os.path.join(exdir, PULL_REQUEST_NAME)
    if not _first_sight_is_leftover(req, _fingerprint(req), started_at):
        return
    try:
        if os.path.isfile(req):
            os.remove(req)
    except OSError:
        pass


def _clear_stale_pull_once(exdir: str) -> None:
    """A marker already on disk when the bridge starts is a previous session's request."""
    global _stale_pull_cleared
    if _stale_pull_cleared:
        return
    _stale_pull_cleared = True
    _drop_pull_if_leftover(exdir, _plugin_started_at)


def _watch_tick() -> None:
    global _last_ready_fp, _seeded, _bound_exdir, _bound_at, _warned_unresolved_at
    exdir = _exdir
    if not exdir:
        now = time.time()
        if now - _warned_unresolved_at > 15.0:
            _warned_unresolved_at = now
            _log("exchange not resolved - " + (_exdir_err or "waiting for SPZ"))
        return
    switched_from = None
    if exdir != _bound_exdir:
        if _bound_exdir:
            switched_from = _bound_at
        _bound_exdir = exdir
        _bound_at = time.time()
    if switched_from is not None:
        # A project save points at a new exchange folder. Its old marker and stamp are not a new click.
        _drop_pull_if_leftover(exdir, switched_from)
    else:
        _clear_stale_pull_once(exdir)
    if not _is_busy():
        _consume_pull_request(exdir)

    stamp = os.path.join(exdir, SPZ_PULL_BASENAME + READY_STAMP_SUFFIX)
    fp = _fingerprint(stamp)
    if switched_from is not None:
        if _first_sight_is_leftover(stamp, fp, switched_from):
            _last_ready_fp = fp
            _seeded = True
            return
        _seeded = True
    elif not _seeded:
        # Adopt a leftover so opening Painter does not re-import the previous session's export.
        if _first_sight_is_leftover(stamp, fp, _plugin_started_at):
            _last_ready_fp = fp
            _seeded = True
            return
        _seeded = True
    if fp is None or fp == _last_ready_fp or _is_busy():
        return
    fbx = os.path.join(exdir, SPZ_PULL_BASENAME + ".fbx")
    if os.path.isfile(fbx) and os.path.getsize(fbx) > MIN_FBX_BYTES:
        _last_ready_fp = fp
        _log("SPZ export landed - opening " + fbx)
        _open_from_file(fbx)


# --- Qt timer and menu ------------------------------------------------------------------------

def _on_timer() -> None:
    global _tick_count
    try:
        _drain_http()
        _tick_count += 1
        if _tick_count % WATCH_EVERY_TICKS == 0:
            _refresh_exdir()
            _watch_tick()
    except Exception as e:  # a bad tick must not stop the timer
        _log("watch tick failed: " + str(e))


def _run_from_menu(action) -> None:
    try:
        action()
    except Exception as e:
        _log("menu action failed: " + str(e))


def _build_menu():
    from PySide6 import QtGui, QtWidgets  # type: ignore
    import substance_painter.ui as ui  # type: ignore

    menu = QtWidgets.QMenu("SPZ GO")
    act_import = QtGui.QAction("Import from SPZ", menu)
    act_import.triggered.connect(lambda: _run_from_menu(request_import_from_spz))
    act_export = QtGui.QAction("Export to SPZ", menu)
    act_export.triggered.connect(lambda: _run_from_menu(request_export_to_spz))
    menu.addAction(act_import)
    menu.addAction(act_export)
    ui.add_menu(menu)
    return menu


def start_plugin() -> None:
    """Start the watcher. Called by spz_go_autoload.py at Painter startup."""
    global _timer, _menu, _plugin_started_at, _seeded, _stale_pull_cleared
    global _bound_exdir, _bound_at, _tick_count
    close_plugin()
    _plugin_started_at = time.time()
    _seeded = False
    _stale_pull_cleared = False
    _bound_exdir = ""
    _bound_at = 0.0
    _tick_count = 0
    _refresh_exdir()
    try:
        from PySide6 import QtCore  # type: ignore
    except ImportError:
        _log("Qt unavailable - watcher not started")
        return
    _timer = QtCore.QTimer()
    _timer.setInterval(TICK_MS)
    _timer.timeout.connect(_on_timer)
    _timer.start()
    try:
        _menu = _build_menu()
    except Exception as e:
        _log("menu not added: " + str(e))
    _log("watcher started (SPZ " + base_url() + ")")


def close_plugin() -> None:
    global _timer
    if _timer is not None:
        try:
            _timer.stop()
        except Exception:
            pass
        _timer = None
