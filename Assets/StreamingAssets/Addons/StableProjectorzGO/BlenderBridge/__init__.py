# SPDX-License-Identifier: MIT
# SPZ GO — Blender side: Import/Export with StableProjectorz over HTTP, shared exchange folder.
# Requires the game: TCP 5555 + HTTP 5557 (see StreamingAssets/AddonSystem).
#
# Headless: POST /api/v1/meshes/import, POST /api/v1/export/3d_to_path
# The in-app add-on: Assets/StreamingAssets/Addons/StableProjectorzGO/
#
# SHIP COPY: Player/StreamingAssets install source. Edit External/Blender_SpzBridge/ then re-copy here.

bl_info = {
    "name": "SPZ GO (HTTP)",
    "author": "StableProjectorz / community",
    "version": (0, 7, 2),
    "blender": (4, 0, 0),
    "location": "3D Viewport: N (toggle sidebar) → top tab 'SPZ GO' (not auto-open; scroll tab row if needed)",
    "description": "Link with StableProjectorz: pull/push 3D via REST; shared exchange folder; FBX and UV (SVG) helpers",
    "category": "Import-Export",
}

import os
import queue
import re
import threading
import time
from pathlib import Path
from typing import Optional, Tuple

# Default names for exchange; Unity autofill uses the same (StableProjectorzGO/__init__.py).
EXCHANGE_FBX_FROM_BLENDER = "from_blender.fbx"
# SPZ writes this marker when the user presses Import for the Blender host: it means "push your
# current selection to me now". Import is host → SPZ, so the pull is driven from Blender's side.
# Same literal as AddonUI_MGR.SpzGoPullRequestFileName; both sides are pinned by contract tests.
EXCHANGE_PULL_REQUEST = "spz_go_pull_request.json"

import bpy
from bpy.props import StringProperty, BoolProperty, IntProperty
from bpy.types import Operator, Panel, AddonPreferences

from . import mesh_stream, spz_http

# blender_manifest "id" — preferences bl_idname and official extension install key
ADDON_ID_MANIFEST = "spz_blender_bridge"

def _package_root_name() -> str:
    """
    Folder name of this add-on = modules key in bpy.context.preferences.addons.
    Do not use the first segment of __name__ — extension installs use bl_ext.*.pkg,
    and split(...)[0] becomes 'bl_ext' (wrong key → 'bl_ext' not found errors).
    """
    try:
        d = os.path.dirname(os.path.realpath(__file__))
        n = os.path.basename(d)
        if n in ("", ".", os.path.sep) or n == os.pathsep:
            return ADDON_ID_MANIFEST
        return n
    except Exception:
        return ADDON_ID_MANIFEST


def _addon_module() -> str:
    """Name Blender uses for this add-on in preferences (same as <package> folder on disk, or manifest id)."""
    return _package_root_name()


# --- Uninstall (defined before StableProjectorzGOPreferences.draw) ---

class SPZ_OT_addon_uninstall(Operator):
    bl_idname = "spz.addon_uninstall"
    bl_label = "Remove SPZ GO…"
    bl_description = (
        "Uninstall this add-on from Blender. Same as removing it in Preferences → Add-ons. "
        "Reinstall from the project zip if needed."
    )
    bl_options = {"REGISTER"}

    def invoke(self, context, event):
        return context.window_manager.invoke_confirm(self, event)

    def execute(self, context):
        remove_keys = []
        for k in (_package_root_name(), ADDON_ID_MANIFEST, "Blender_SpzBridge"):
            if not k or k in remove_keys:
                continue
            if k == "bl_ext":
                continue
            remove_keys.append(k)

        def _remove() -> None:
            last = None
            for mod in remove_keys:
                try:
                    bpy.ops.preferences.addon_remove(module=mod)
                    return
                except Exception as e:
                    last = e
            if last is not None:
                print("SPZ GO: addon_remove failed for", remove_keys, "—", last)

        bpy.app.timers.register(_remove, first_interval=0.1)
        return {"FINISHED"}


# --- Preferences -----------------------------------------------------------------

class StableProjectorzGOPreferences(AddonPreferences):
    # Must be the registered module name: same as prefs.addons key (dev folder, zip, or bl_ext dotted id).
    bl_idname = __name__

    base_url: StringProperty(
        name="Base URL",
        default="http://127.0.0.1:5557",
        description="StableProjectorz HTTP REST (see Assets/StreamingAssets/AddonSystem/http_server.py)",
    )
    exchange_subdir: StringProperty(
        name="Exchange subfolder",
        default="StableProjectorzGO_exchange",
        description="Under project data_dir; use the same in the in-app SPZ GO add-on.",
    )
    uv_svg_name: StringProperty(
        name="UV layout name",
        default="uv_layout",
    )
    spz_pull_basename: StringProperty(
        name="SPZ export base name",
        default="from_spz",
        description="Headless pull from SPZ: mesh+textures written as <name>.fbx under the exchange folder",
    )
    auto_import_from_spz: BoolProperty(
        name="Auto-import when SPZ exports",
        default=True,
        description="Watch the exchange folder; when StableProjectorz finishes Export, import into Blender automatically",
    )
    respond_to_spz_pull: BoolProperty(
        name="Push selection when SPZ requests it",
        default=True,
        description="Watch the exchange folder; when StableProjectorz presses Import for Blender, export the current selection to SPZ automatically",
    )
    prefer_mesh_stream: BoolProperty(
        name="Prefer direct mesh stream",
        default=True,
        description="Receive SPZ geometry directly with bulk mesh writes; use FBX automatically when streaming is unavailable",
    )
    mesh_stream_port: IntProperty(
        name="Mesh stream port",
        default=5560,
        min=1024,
        max=65535,
        description="Loopback-only SPZ GO binary mesh listener",
    )

    def draw(self, context):
        info = self.layout.box()
        info.label(
            text="N-panel: open 3D View, press N (or View → Sidebar), then the tab 'SPZ GO' (scroll the tab bar if you use many add-ons).",
            icon="INFO",
        )
        self.layout.separator()
        self.layout.prop(self, "base_url")
        self.layout.prop(self, "exchange_subdir")
        self.layout.prop(self, "uv_svg_name")
        self.layout.prop(self, "spz_pull_basename")
        self.layout.prop(self, "auto_import_from_spz")
        self.layout.prop(self, "respond_to_spz_pull")
        self.layout.prop(self, "prefer_mesh_stream")
        self.layout.prop(self, "mesh_stream_port")
        self.layout.separator()
        box = self.layout.box()
        box.label(
            text="Uninstall: removes SPZ GO (reinstall the zip to add again).",
            icon="ERROR",
        )
        box.operator("spz.addon_uninstall", icon="TRASH")


def prefs():
    addons = bpy.context.preferences.addons
    keys = [
        __name__,
        ADDON_ID_MANIFEST,
        _package_root_name(),
        "Blender_SpzBridge",  # repo / legacy
        __name__.rsplit(".", 1)[-1] if __name__ else None,
    ]
    seen = set()
    for k in keys:
        if not k or k in seen:
            continue
        if k == "bl_ext":
            continue
        seen.add(k)
        try:
            ad = addons[k]
            p = ad.preferences
        except (KeyError, TypeError):
            continue
        except Exception:
            # Wrong add-on struct / bad key — try next
            continue
        if p is not None and isinstance(p, StableProjectorzGOPreferences):
            return p
    # Key-based lookup can fail when the real module name differs (Extensions, zips, nested bl_ext).
    # Scan all enabled add-ons and match this module's registered AddonPreferences class.
    try:
        for addon in addons:
            try:
                p = addon.preferences
            except (AttributeError, TypeError, ReferenceError):
                continue
            if p is not None and isinstance(p, StableProjectorzGOPreferences):
                return p
    except (TypeError, RuntimeError) as e:
        print("SPZ GO: prefs() addon scan failed:", e)
    raise KeyError(
        "SPZ GO: preferences not found — enable the add-on, or re-enable after an update. "
        "The add-on folder on disk (module name) must be stable; official extension id is '"
        + ADDON_ID_MANIFEST
        + "'."
    )


def _ensure_dir(path: str) -> bool:
    try:
        os.makedirs(path, exist_ok=True)
        return True
    except OSError:
        return False


def _exchange_fbx_path(context) -> Tuple[Optional[str], str]:
    """Return (abs_path to expected FBX, err_msg) — err_msg set only for failure; path may be None."""
    exdir, err = _exchange_dir_for_operator()
    if exdir is None:
        return None, err
    fbx = str(Path(exdir) / EXCHANGE_FBX_FROM_BLENDER)
    return fbx, ""


def _spz_headless_out_fbx() -> Tuple[Optional[str], str]:
    p = prefs()
    exdir, err = _exchange_dir_for_operator()
    if exdir is None:
        return None, err
    base = (bpy.path.clean_name(p.spz_pull_basename) or "from_spz").strip()
    fbx = str(Path(exdir) / f"{base}.fbx")
    return fbx, ""


def _find_best_exchange_texture_for_fbx(fbx_path: str) -> Optional[str]:
    """Find best texture candidate written beside the exported FBX."""
    if not fbx_path:
        return None
    folder = os.path.dirname(fbx_path)
    if not folder or not os.path.isdir(folder):
        return None
    base = Path(fbx_path).stem.lower()
    exts = (".png", ".jpg", ".jpeg", ".tga", ".bmp", ".tif", ".tiff", ".webp", ".exr")
    try:
        files = [f for f in os.listdir(folder) if os.path.splitext(f)[1].lower() in exts]
    except OSError:
        return None
    if not files:
        return None
    ranked = []
    for name in files:
        low = name.lower()
        score = 0
        if low.startswith(base):
            score += 100
        if base in low:
            score += 40
        if any(k in low for k in ("albedo", "basecolor", "base_color", "diffuse", "color")):
            score += 30
        if "normal" in low or "rough" in low or "metal" in low or "ao" in low:
            score -= 20
        try:
            mtime = os.path.getmtime(os.path.join(folder, name))
        except OSError:
            mtime = 0.0
        ranked.append((score, mtime, name))
    # Break ties by newest file, not by name. Older SPZ builds uniquified repeat exports, so an
    # exchange folder can hold "from_spz.png" next to "from_spz 2.png" - and a name sort puts the
    # space before the dot, handing the win to a texture from an earlier export.
    ranked.sort(key=lambda x: (-x[0], -x[1], x[2]))
    best = ranked[0][2]
    return str(Path(folder) / best)


def _ensure_image_to_principled_basecolor(obj, image_path: str):
    """Ensure obj material has UV -> Image Texture -> Principled Base Color wiring."""
    if obj is None or getattr(obj, "type", None) != "MESH":
        return
    if not image_path or not os.path.isfile(image_path):
        return
    mat = obj.active_material
    if mat is None:
        mat = bpy.data.materials.new(name=f"{obj.name}_SPZ")
        mat[_SPZ_MATERIAL_MARKER] = True
        obj.active_material = mat
    elif not mat.get(_SPZ_MATERIAL_MARKER):
        # Never rewire the user's own material: it may be shared with other objects. Give this
        # object an SPZ-owned copy and wire that instead.
        mat = mat.copy()
        mat[_SPZ_MATERIAL_MARKER] = True
        obj.active_material = mat
    mat.use_nodes = True
    nt = mat.node_tree
    if nt is None:
        return
    nodes = nt.nodes
    links = nt.links
    principled = None
    out = None
    for n in nodes:
        if n.type == "BSDF_PRINCIPLED" and principled is None:
            principled = n
        elif n.type == "OUTPUT_MATERIAL" and out is None:
            out = n
    if principled is None:
        principled = nodes.new("ShaderNodeBsdfPrincipled")
        principled.location = (0, 0)
    if out is None:
        out = nodes.new("ShaderNodeOutputMaterial")
        out.location = (280, 0)
    # Ensure BSDF -> Output is connected
    if not any(l.from_node == principled and l.to_node == out for l in links):
        try:
            links.new(principled.outputs["BSDF"], out.inputs["Surface"])
        except Exception:
            pass
    # Image texture node
    tex = None
    for n in nodes:
        if n.type == "TEX_IMAGE" and getattr(getattr(n, "image", None), "filepath", ""):
            if bpy.path.abspath(n.image.filepath) == bpy.path.abspath(image_path):
                tex = n
                break
    if tex is None:
        tex = nodes.new("ShaderNodeTexImage")
        tex.location = (-560, 0)
    try:
        # check_existing returns the cached datablock, so a texture re-exported to the same file
        # kept showing its old pixels. Reload to pick up the rewritten file.
        img = bpy.data.images.load(image_path, check_existing=True)
        try:
            img.reload()
        except Exception as e:
            print("SPZ GO: image reload failed:", e)
        tex.image = img
    except Exception as e:
        print("SPZ GO: could not load image:", image_path, e)
        return
    # UV map node (explicitly uses active UV map for this mesh if present)
    uv = None
    for n in nodes:
        if n.type == "UVMAP":
            uv = n
            break
    if uv is None:
        uv = nodes.new("ShaderNodeUVMap")
        uv.location = (-800, 0)
    try:
        if obj.data and obj.data.uv_layers and obj.data.uv_layers.active:
            uv.uv_map = obj.data.uv_layers.active.name
    except Exception:
        pass
    try:
        if not any(l.from_node == uv and l.to_node == tex and l.to_socket.name == "Vector" for l in links):
            links.new(uv.outputs["UV"], tex.inputs["Vector"])
    except Exception:
        pass
    # Image color -> Principled base color
    try:
        base_in = principled.inputs.get("Base Color")
        if base_in is not None:
            for l in list(base_in.links):
                links.remove(l)
            links.new(tex.outputs["Color"], base_in)
    except Exception:
        pass


def _mesh_targets_for_maps(context=None) -> list:
    """Selected mesh objects, or active mesh if nothing selected."""
    ctx = context if context is not None else bpy.context
    targets = [o for o in ctx.selected_objects if o and o.type == "MESH"]
    if not targets and ctx.active_object and ctx.active_object.type == "MESH":
        targets = [ctx.active_object]
    return targets


def _auto_apply_exchange_texture_after_import(fbx_path: str) -> bool:
    """Apply best exchange texture to selected/active meshes. Returns True if at least one mesh was wired."""
    tex = _find_best_exchange_texture_for_fbx(fbx_path)
    if not tex:
        print("SPZ GO: no exchange texture found to auto-assign for", fbx_path)
        return False
    targets = _mesh_targets_for_maps()
    if not targets:
        print("SPZ GO: no target mesh object selected after import; texture not auto-assigned.")
        return False
    for o in targets:
        _ensure_image_to_principled_basecolor(o, tex)
    print(f"SPZ GO: auto-assigned texture '{tex}' to {len(targets)} mesh object(s).")
    return True


# Unity FBX export uses Y-up / -Z forward–compatible local scales; keep Blender I/O aligned.
_FBX_AXIS_FORWARD = "-Z"
_FBX_AXIS_UP = "Y"


def _view3d_override_kwargs():
    """Timer callbacks do not see the 3D View selection. Import must read that view."""
    wm = getattr(bpy.context, "window_manager", None)
    if wm is None:
        return None
    for window in wm.windows:
        screen = window.screen
        if screen is None:
            continue
        for area in screen.areas:
            if area.type != "VIEW_3D":
                continue
            region = next((r for r in area.regions if r.type == "WINDOW"), None)
            if region is None:
                continue
            return {"window": window, "area": area, "region": region}
    return None


def _export_fbx_for_spz(context, filepath: str) -> set:
    """
    If any objects are selected: export the *active* object only (or first in selection if active
    is not in the selection), then restore selection. If nothing is selected: `use_selection=False`
    (same as Blender's default File → Export → FBX, i.e. full scene to FBX).

    Scale/axis: apply unit scale + FBX_SCALE_ALL so object/scale adjustments survive the SPZ round-trip.
    """
    kwargs = dict(
        filepath=filepath,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward=_FBX_AXIS_FORWARD,
        axis_up=_FBX_AXIS_UP,
        use_space_transform=True,
        bake_space_transform=False,
    )
    if not context.selected_objects:
        return bpy.ops.export_scene.fbx(use_selection=False, **kwargs)
    act = context.view_layer.objects.active
    if act is not None and act.select_get():
        target = act
    else:
        target = context.selected_objects[0]
    old_sel = list(context.selected_objects)
    name_active = (
        context.view_layer.objects.active.name
        if context.view_layer.objects.active is not None
        else None
    )
    # bake_space_transform stays off so a user's object scale still round-trips. A parent
    # (SPZ_ExportAxis, or any empty) is not in the one-object export, so local space would
    # drop the rotation the user is looking at. Lift to world, write, then put the parent back.
    parent = target.parent
    world = target.matrix_world.copy()
    try:
        bpy.ops.object.select_all(action="DESELECT")
        if parent is not None:
            target.parent = None
            target.matrix_world = world
        target.select_set(True)
        context.view_layer.objects.active = target
        return bpy.ops.export_scene.fbx(use_selection=True, **kwargs)
    finally:
        if parent is not None:
            try:
                target.parent = parent
                target.matrix_world = world
            except Exception as e:
                print("SPZ GO: could not restore parent after export:", e)
        try:
            bpy.ops.object.select_all(action="DESELECT")
            for o in old_sel:
                try:
                    o.select_set(True)
                except ReferenceError:
                    pass
            if name_active and name_active in context.view_layer.objects:
                context.view_layer.objects.active = bpy.data.objects[name_active]
        except Exception as e:
            print("SPZ GO: could not fully restore selection after export:", e)


def _push_selection_to_spz(context) -> Tuple[bool, str]:
    """Export the current selection to the exchange FBX and ask SPZ to import it (Blender → SPZ).

    Shared by the manual Export operator and the SPZ-driven pull request, so both paths write the
    same file and hit the same import endpoint. Returns (ok, human message).
    """
    p = prefs()
    exdir, err = _exchange_dir_for_operator()
    if exdir is None:
        return False, err
    if not _ensure_dir(exdir):
        return False, f"Could not create: {exdir}"
    out = str(Path(exdir) / EXCHANGE_FBX_FROM_BLENDER)
    if bpy.ops.export_scene.fbx.poll() is False:
        return False, "SPZ GO: FBX export is not available in this context (3D Viewport object mode)."
    ret = _export_fbx_for_spz(context, out)
    if not (ret and ("FINISHED" in ret)):
        return False, f"Blender FBX export did not finish: {ret!r}"
    base_url = p.base_url

    def _import_request():
        return spz_http.post_import_3d_model(base_url, out, host_id="blender")

    def _on_import_done(res, exc):
        if exc is not None:
            print("SPZ GO: SPZ import request failed:", exc)
            return
        ok = (res.get("success") is True) if isinstance(res, dict) else False
        print("SPZ GO: SPZ import ->", "OK" if ok else f"FAILED {res!r}", "-", out)

    # The FBX is on disk; the SPZ import is a long request, so it runs off the main thread.
    _submit_http(_import_request, _on_import_done)
    return True, f"Export written, SPZ import requested: {out}"


# --- SPZ → Blender: wait for exported FBX, then import ---

_go_timer_state = None
_watch_last_ready_fp = None
_pull_wait_log_at = 0.0
_watch_cached_exchange_dir = ""
_watch_cached_exchange_at = 0.0
# True until we have observed the current exchange stamp once (avoid importing leftovers on enable).
_watch_needs_seed = True
# time.time() when this add-on enabled. A stamp older than this is a leftover; a newer one is a live export.
_watch_enabled_at = 0.0
# Successful stream materialization makes the next FBX a texture-completion artifact, not geometry to import.
_stream_skip_next_ready_fbx = False
# Set when go_import got a stream ACK; converted to _stream_skip_next_ready_fbx only after materialize succeeds.
_stream_skip_pending = False
_stream_skip_pending_since = 0.0
_stream_skip_next_ready_fbx_since = 0.0
_stream_texture_results = queue.Queue()
_watch_http_fail_until = 0.0


_GO_IMPORT_MAX_TICKS = 900  # 900 * 0.2s ≈ 180s fallback wait (HTTP path already waited for textures)
# Drain timer runs only while stream/texture work is in flight; stops completely when idle so Blender
# is not woken on a fixed interval (viewport blink / erratic UI).
_MESH_STREAM_DRAIN_FAST_S = 0.05
_STREAM_SKIP_PENDING_TIMEOUT_S = 12.0
_STREAM_SKIP_FBX_TIMEOUT_S = 45.0
_WATCH_IDLE_S = 3.0
_WATCH_SLOW_S = 8.0
_HTTP_RESOLVE_FAIL_BACKOFF_S = 15.0
# Folder the watcher last imported against, and when that binding was taken.
# A project save changes data_dir; holding the previous folder for a success cache
# made Export write a stamp Blender was not polling.
_watch_bound_exchange_dir = ""
_watch_bound_exchange_at = 0.0
_exchange_refresh_inflight = False

# --- Main-thread hand-off for blocking SPZ HTTP calls -------------------------------------
# SPZ requests used to run on Blender's main thread, so a busy SPZ (export in progress) froze
# the whole UI for as long as the request took (up to 300 s). They now run on a worker thread.
# The callback runs back on the main thread from a timer that stops once nothing is in flight,
# so the persistent watcher is not woken on a fixed interval.
_main_queue = queue.Queue()
_main_inflight = 0


def _main_drain_timer():
    global _main_inflight
    while True:
        try:
            cb, res, err = _main_queue.get_nowait()
        except queue.Empty:
            break
        _main_inflight -= 1
        try:
            cb(res, err)
        except Exception as e:
            print("SPZ GO callback failed:", e)
    return 0.1 if _main_inflight > 0 else None


def _submit_http(fn, on_done) -> None:
    """Run blocking fn() on a worker thread. on_done(result, error) runs on Blender's main thread.

    Must be called on the main thread: it registers the drain timer, and bpy timers are not
    thread-safe. Arguments fn needs must be read from bpy before this call.
    """
    global _main_inflight
    _main_inflight += 1
    if not bpy.app.timers.is_registered(_main_drain_timer):
        bpy.app.timers.register(_main_drain_timer, first_interval=0.05)

    def _work():
        try:
            res, err = fn(), None
        except Exception as e:  # delivered to on_done on the main thread
            res, err = None, e
        _main_queue.put((on_done, res, err))

    threading.Thread(target=_work, name="SPZ GO HTTP", daemon=True).start()


def _arm_stream_skip_pending() -> None:
    global _stream_skip_pending, _stream_skip_pending_since
    _stream_skip_pending = True
    _stream_skip_pending_since = time.time()


def _arm_stream_skip_next_ready_fbx() -> None:
    global _stream_skip_next_ready_fbx, _stream_skip_next_ready_fbx_since
    _stream_skip_next_ready_fbx = True
    _stream_skip_next_ready_fbx_since = time.time()


def _clear_stream_skip_pending() -> None:
    global _stream_skip_pending, _stream_skip_pending_since
    _stream_skip_pending = False
    _stream_skip_pending_since = 0.0


def _clear_stream_skip_next_ready_fbx() -> None:
    global _stream_skip_next_ready_fbx, _stream_skip_next_ready_fbx_since
    _stream_skip_next_ready_fbx = False
    _stream_skip_next_ready_fbx_since = 0.0


def _expire_stale_stream_flags(now: Optional[float] = None) -> None:
    """Drop stream handoff flags that never completed — they would keep fast timers alive forever."""
    global _stream_skip_pending, _stream_skip_pending_since
    global _stream_skip_next_ready_fbx, _stream_skip_next_ready_fbx_since
    now = now if now is not None else time.time()
    if _stream_skip_pending and not mesh_stream.has_pending():
        if _stream_skip_pending_since and (now - _stream_skip_pending_since) > _STREAM_SKIP_PENDING_TIMEOUT_S:
            print("SPZ GO: cleared stale stream pending (no mesh packet arrived).")
            _clear_stream_skip_pending()
    if _stream_skip_next_ready_fbx:
        has_streamed = any(
            getattr(obj, "type", None) == "MESH" and bool(obj.get("spz_mesh_stream"))
            for obj in bpy.data.objects
        )
        if not has_streamed and _stream_skip_next_ready_fbx_since and (
            now - _stream_skip_next_ready_fbx_since
        ) > _STREAM_SKIP_FBX_TIMEOUT_S:
            print("SPZ GO: cleared stale stream texture handoff (no streamed geometry).")
            _clear_stream_skip_next_ready_fbx()


def _mesh_stream_drain_needs_fast_poll() -> bool:
    _expire_stale_stream_flags()
    if _stream_skip_pending or _stream_skip_next_ready_fbx:
        return True
    if mesh_stream.has_pending():
        return True
    try:
        return not _stream_texture_results.empty()
    except Exception:
        return False


def _ensure_mesh_stream_drain_timer() -> None:
    if bpy.app.timers.is_registered(_mesh_stream_drain_timer):
        return
    bpy.app.timers.register(_mesh_stream_drain_timer, first_interval=_MESH_STREAM_DRAIN_FAST_S, persistent=True)


def _mesh_stream_drain_timer():
    """Main-thread bridge from receiver queue to bpy mesh collections."""
    global _stream_skip_next_ready_fbx, _stream_skip_pending
    try:
        created = mesh_stream.materialize_next()
        if created is not None:
            if created and _stream_skip_pending:
                # Arm textures-only skip exactly once per intentional stream ACK.
                _arm_stream_skip_next_ready_fbx()
            elif not created:
                _clear_stream_skip_next_ready_fbx()
            _clear_stream_skip_pending()
    except Exception as e:
        _clear_stream_skip_pending()
        _clear_stream_skip_next_ready_fbx()
        print("SPZ GO mesh stream materialize:", e)
    deferred = []
    while True:
        try:
            ok, fbx_path, detail = _stream_texture_results.get_nowait()
        except queue.Empty:
            break
        if not ok:
            _clear_stream_skip_next_ready_fbx()
            print("SPZ GO: streamed geometry is active, but texture completion failed:", detail)
            continue
        has_streamed_objects = any(
            getattr(obj, "type", None) == "MESH" and bool(obj.get("spz_mesh_stream"))
            for obj in bpy.data.objects
        )
        if not has_streamed_objects:
            if _stream_skip_next_ready_fbx:
                deferred.append((ok, fbx_path, detail))
            else:
                print("SPZ GO: texture completion discarded because streamed geometry failed.")
            continue
        _auto_apply_exchange_texture_after_import(fbx_path)
        _mark_exchange_stamp_seen_for_fbx(fbx_path)
        _clear_stream_skip_next_ready_fbx()
        print("SPZ GO: applied completed textures to streamed geometry.")
    for item in deferred:
        _stream_texture_results.put(item)
    if _mesh_stream_drain_needs_fast_poll():
        return _MESH_STREAM_DRAIN_FAST_S
    return None


def _request_stream_texture_completion(base_url: str, fbx_path: str) -> None:
    """Worker-only HTTP wait; bpy work is handed back to _mesh_stream_drain_timer."""
    try:
        result = spz_http.post_export_3d_to_path(base_url, fbx_path, host_id="blender")
        ok = isinstance(result, dict) and result.get("success") is True
        _stream_texture_results.put((ok, fbx_path, result))
    except Exception as exc:
        _stream_texture_results.put((False, fbx_path, str(exc)))


def _file_fingerprint(path: str):
    """Return (mtime, size) or None if missing/unreadable."""
    try:
        if not os.path.isfile(path):
            return None
        st = os.stat(path)
        return (st.st_mtime, st.st_size)
    except OSError:
        return None


def _mark_exchange_stamp_seen_for_fbx(fbx_path: str) -> None:
    """After any successful import of exchange FBX, ignore that stamp in the auto-watch."""
    global _watch_last_ready_fp, _watch_needs_seed
    if not fbx_path:
        return
    stamp = os.path.splitext(fbx_path)[0] + ".spz_go_ready"
    fp = _file_fingerprint(stamp)
    if fp is not None:
        _watch_last_ready_fp = fp
        _watch_needs_seed = False


_SPZ_IMPORT_MARKER = "spz_go_import"
# Set on materials SPZ created or copied, so later texture applies may rewire them in place.
_SPZ_MATERIAL_MARKER = "spz_go_material"

# Nodes SPZ's exporter synthesises itself. The name is ours rather than the user's model's, so a
# leftover carrying one is always a superseded handoff.
_SPZ_GENERATED_NODE_STEMS = ("SPZ_ExportAxis",)


def spz_name_stem(name: str) -> str:
    """Blender resolves a name collision by appending ".001"; strip that back off."""
    base = name or ""
    if len(base) > 4 and base[-4] == "." and base[-3:].isdigit():
        base = base[:-4]
    return base


def _spz_owned_objects(created_names=()) -> list:
    """Objects a previous SPZ handoff left in the scene — FBX import or direct mesh stream.

    Ownership is marker-only. Name matching was removed: it treated any user object whose base
    name matched an incoming mesh (e.g. the default "Cube") as a superseded SPZ copy and deleted
    it. Objects from bridges before 0.6.0 carry no marker and are left in place for the user to
    delete. `created_names` is unused and kept only for call-site compatibility.
    """
    out = []
    for obj in list(bpy.data.objects):
        try:
            if obj.get(_SPZ_IMPORT_MARKER) or obj.get("spz_mesh_stream"):
                out.append(obj)
        except (ReferenceError, TypeError):
            continue
    return out


def _remove_objects(objs) -> int:
    removed = 0
    for obj in objs:
        try:
            mesh = obj.data if getattr(obj, "type", None) == "MESH" else None
            bpy.data.objects.remove(obj, do_unlink=True)
            removed += 1
            if mesh is not None and mesh.users == 0:
                bpy.data.meshes.remove(mesh)
        except (ReferenceError, TypeError, RuntimeError) as e:
            print("SPZ GO: could not remove superseded object:", e)
    return removed


def _try_import_exchange_fbx(path: str) -> bool:
    """Import FBX + auto-apply maps. Returns True only when import finished."""
    # Re-importing must REPLACE the previous SPZ model, not stack another copy beside it: each
    # export/import cycle used to leave one more duplicate in the scene. Snapshot first so the new
    # objects can be told apart from the ones being superseded.
    before = set(bpy.data.objects)
    try:
        ret = bpy.ops.import_scene.fbx(
            filepath=path,
            global_scale=1.0,
            use_manual_orientation=True,
            axis_forward=_FBX_AXIS_FORWARD,
            axis_up=_FBX_AXIS_UP,
        )
        # bpy ops return a set like {'FINISHED'} / {'CANCELLED'} — no exception on cancel.
        if ret is None or "FINISHED" not in ret:
            print("SPZ GO import_scene.fbx did not finish:", ret, "path=", path)
            return False
        created = [o for o in bpy.data.objects if o not in before]
        for obj in created:
            try:
                obj[_SPZ_IMPORT_MARKER] = True
            except (ReferenceError, TypeError):
                pass
        # Commit the replacement only once the new objects exist, matching the mesh-stream path:
        # a cancelled or failed import must leave the previous model untouched. Ownership is
        # resolved here rather than before the import because the names of what just arrived are
        # what identify the copies it supersedes.
        if created:
            owned = _spz_owned_objects([o.name for o in created])
            dropped = _remove_objects([o for o in owned if o not in created])
            if dropped:
                print(f"SPZ GO: replaced {dropped} superseded SPZ object(s).")
        _apply_spz_export_scale_litmus(path)
        _auto_apply_exchange_texture_after_import(path)
        # Manual Import and auto-watch share this path — prevent the watcher from importing again.
        _mark_exchange_stamp_seen_for_fbx(path)
        return True
    except Exception as e:
        print("SPZ GO import_scene.fbx:", e)
        return False


def _parse_ready_stamp(stamp_path: str) -> dict:
    out = {}
    try:
        with open(stamp_path, "r", encoding="utf-8", errors="replace") as f:
            for line in f:
                line = line.strip()
                if not line or "=" not in line:
                    continue
                k, v = line.split("=", 1)
                out[k.strip()] = v.strip()
    except OSError:
        pass
    return out


def _selected_mesh_max_edge(context) -> float:
    """Max world AABB edge among selected mesh objects (0 if none)."""
    mx = 0.0
    for obj in context.selected_objects:
        if getattr(obj, "type", None) != "MESH":
            continue
        try:
            dims = obj.dimensions
            edge = max(float(dims.x), float(dims.y), float(dims.z))
            if edge > mx:
                mx = edge
        except Exception:
            pass
    return mx


def _apply_spz_export_scale_litmus(fbx_path: str) -> None:
    """
    Litmus: Blender default cube edge = 2m; SPZ fit target max edge = 3u.
    New SPZ exports undo fit before write (scale_undid_fit=1) — leave size alone.
    Legacy exports baked the fit (viewport ~3u) into the FBX — map 3→2 so a fitted
    SPZ model lands at default-cube size in Blender.
    """
    stamp = os.path.splitext(fbx_path)[0] + ".spz_go_ready"
    meta = _parse_ready_stamp(stamp) if os.path.isfile(stamp) else {}
    undid = meta.get("scale_undid_fit", "0") in ("1", "true", "True", "yes")
    if undid:
        return
    try:
        spz_fit = float(meta.get("spz_fit_target", "3") or 3)
        cube = float(meta.get("blender_default_cube_edge", "2") or 2)
    except ValueError:
        spz_fit, cube = 3.0, 2.0
    if spz_fit <= 1e-8:
        return
    factor = cube / spz_fit  # 2/3
    # Freshly imported objects can report stale/zero dimensions until the depsgraph
    # evaluates — update first, or the legacy litmus silently skips and leaves ~3u size.
    try:
        bpy.context.view_layer.update()
    except Exception as e:
        print("SPZ GO scale litmus: view_layer.update failed:", e)
    # Only apply when the import looks like SPZ-fitted size (~fit target), not authoring meters.
    edge = _selected_mesh_max_edge(bpy.context)
    if edge <= 1e-8:
        return
    # Within ~35% of fit target → treat as legacy fitted export.
    if abs(edge - spz_fit) / spz_fit > 0.35:
        return
    for obj in list(bpy.context.selected_objects):
        if getattr(obj, "type", None) != "MESH":
            continue
        try:
            obj.scale = (obj.scale[0] * factor, obj.scale[1] * factor, obj.scale[2] * factor)
        except Exception as e:
            print("SPZ GO scale litmus:", e)
    print(
        f"SPZ GO: applied legacy fit→cube litmus ×{factor:.6g} (edge≈{edge:.4g} → ~{cube})"
    )


def _resolve_exchange_dir_cached() -> str:
    """Exchange folder for the watcher and export operators. Never blocks on SPZ.

    Project info is re-read on a worker thread (at most one request in flight). A save or load
    changes data_dir, so refreshes keep running; this returns the last answer SPZ gave. Failure
    backoff still avoids hammering a down SPZ.
    """
    global _watch_cached_exchange_dir, _watch_cached_exchange_at, _watch_http_fail_until
    global _exchange_refresh_inflight
    now = time.time()
    if _exchange_refresh_inflight or now < _watch_http_fail_until:
        return _watch_cached_exchange_dir or ""
    try:
        p = prefs()
    except Exception:
        return _watch_cached_exchange_dir or ""
    base_url = p.base_url
    subdir = p.exchange_subdir
    _exchange_refresh_inflight = True

    def _fetch():
        info = spz_http.get_project_info(base_url)
        if info.get("data_dir_available") and info.get("data_dir"):
            return spz_http.exchange_dir_within_data_dir(info["data_dir"], subdir) or ""
        return ""

    def _done(res, err):
        global _watch_cached_exchange_dir, _watch_cached_exchange_at, _watch_http_fail_until
        global _exchange_refresh_inflight
        _exchange_refresh_inflight = False
        if err is not None or not res:
            _watch_http_fail_until = time.time() + _HTTP_RESOLVE_FAIL_BACKOFF_S
            return
        _watch_cached_exchange_dir = res
        _watch_cached_exchange_at = time.time()
        _watch_http_fail_until = 0.0

    _submit_http(_fetch, _done)
    return _watch_cached_exchange_dir or ""


def _exchange_dir_for_operator():
    """(exchange_dir, error). Operators use the cached folder; it fills in a few seconds after enable."""
    d = _resolve_exchange_dir_cached()
    if d:
        return d, ""
    return None, (
        "SPZ GO has not read the project folder from StableProjectorz yet. "
        "Make sure StableProjectorz is running with a saved project, then try again."
    )


def _consume_spz_pull_request(exdir: str) -> bool:
    """If SPZ asked Blender to push, delete the marker and export the current selection.

    Delete first, then push: a repeat Import press in SPZ writes a fresh marker, so consuming the
    request up front lets the user retry after a bad-context failure instead of the timer looping
    on a stale file. The push runs on Blender's main thread inside the timer, where FBX export and
    selection are valid.
    """
    req = os.path.join(exdir, EXCHANGE_PULL_REQUEST)
    if not os.path.isfile(req):
        return False
    if not spz_http.pull_request_targets_host(req, "blender"):
        return False
    # Import means "send the current selection". An empty selection used to export the whole
    # scene. Leave the marker so the next timer tick can push once a mesh is selected.
    # The timer's own context often has no area, so selected_objects is empty even while the
    # 3D View has the mesh the user is looking at. Read that view.
    global _pull_wait_log_at
    override = _view3d_override_kwargs()
    if override is None:
        now = time.time()
        if now - _pull_wait_log_at > 5.0:
            _pull_wait_log_at = now
            print("SPZ GO: pull request waiting - no 3D View")
        return False
    try:
        with bpy.context.temp_override(**override):
            selected = getattr(bpy.context, "selected_objects", None) or []
            if not any(getattr(obj, "type", None) == "MESH" for obj in selected):
                now = time.time()
                if now - _pull_wait_log_at > 5.0:
                    _pull_wait_log_at = now
                    print("SPZ GO: pull request waiting - no mesh selected")
                return False
            prev_mode = getattr(bpy.context, "mode", "OBJECT")
            if prev_mode != "OBJECT":
                try:
                    bpy.ops.object.mode_set(mode="OBJECT")
                except Exception as e:
                    print("SPZ GO: pull request waiting - could not leave", prev_mode, e)
                    return False
            try:
                os.remove(req)
            except OSError as e:
                print("SPZ GO: could not consume pull request:", e)
                return False
            try:
                ok, msg = _push_selection_to_spz(bpy.context)
            except Exception as e:  # never let a push error kill the persistent timer
                print("SPZ GO: pull request push failed:", e)
                return False
            finally:
                if prev_mode != "OBJECT":
                    restore = "EDIT" if prev_mode == "EDIT_MESH" else prev_mode
                    try:
                        bpy.ops.object.mode_set(mode=restore)
                    except Exception as e:
                        print("SPZ GO: could not restore mode after pull:", e)
    except Exception as e:
        print("SPZ GO: pull request push failed:", e)
        return False
    print("SPZ GO: pull request ->", "OK" if ok else "FAILED", "-", msg)
    return ok


def _clear_stale_pull_request(exdir: str) -> None:
    """Drop a leftover request at enable so a stale marker cannot fire an unrequested push."""
    if not exdir:
        return
    req = os.path.join(exdir, EXCHANGE_PULL_REQUEST)
    try:
        if os.path.isfile(req):
            os.remove(req)
    except OSError:
        pass


def _exchange_watch_timer():
    """Persistent timer: when SPZ writes from_spz.spz_go_ready, auto-import the FBX."""
    global _watch_last_ready_fp, _watch_needs_seed, _stream_skip_next_ready_fbx
    global _watch_bound_exchange_dir, _watch_bound_exchange_at
    _expire_stale_stream_flags()
    if mesh_stream.has_pending() or mesh_stream.consume_pending_activity():
        _ensure_mesh_stream_drain_timer()
    try:
        p = prefs()
    except Exception:
        return _WATCH_SLOW_S
    auto_import = getattr(p, "auto_import_from_spz", True)
    respond_pull = getattr(p, "respond_to_spz_pull", True)
    if not auto_import and not respond_pull:
        return _WATCH_SLOW_S
    exdir = _resolve_exchange_dir_cached()
    if not exdir or not os.path.isdir(exdir):
        return _WATCH_SLOW_S
    switched_from = None
    if exdir != _watch_bound_exchange_dir:
        if _watch_bound_exchange_dir:
            switched_from = _watch_bound_exchange_at
        _watch_bound_exchange_dir = exdir
        _watch_bound_exchange_at = time.time()
        # A marker already in the folder we just started polling is not a live Import click.
        # Enable clears one at register; a later save/load has to do the same or the leftover
        # pushes the current selection into the project the user just opened.
        stale_before = switched_from if switched_from is not None else (
            _watch_enabled_at if _watch_needs_seed else None
        )
        if stale_before is not None:
            req = os.path.join(exdir, EXCHANGE_PULL_REQUEST)
            if spz_http.ready_stamp_predates_enable(req, stale_before):
                _clear_stale_pull_request(exdir)
    # SPZ Import (host → SPZ) drops a pull request here. Consume it and push the current selection.
    # Handled before the ready-stamp check so a pending request is never starved by SPZ→Blender traffic.
    if getattr(p, "respond_to_spz_pull", True):
        _consume_spz_pull_request(exdir)
    base = (bpy.path.clean_name(p.spz_pull_basename) or "from_spz").strip()
    stamp = os.path.join(exdir, base + ".spz_go_ready")
    fbx = os.path.join(exdir, base + ".fbx")
    fp = _file_fingerprint(stamp)
    if switched_from is not None:
        # data_dir changed (save / load). A stamp older than the last poll of the
        # previous folder was already in the new project. A newer stamp is the export
        # that just landed, and must import.
        if fp is None or spz_http.ready_stamp_predates_enable(stamp, switched_from):
            _watch_last_ready_fp = fp
            _watch_needs_seed = False
            if fp is None:
                return _WATCH_IDLE_S
    if not auto_import:
        return _WATCH_IDLE_S
    if fp is None:
        # No stamp at all — that IS a complete seed. Without this, the first stamp SPZ
        # writes after Blender starts gets adopted as "stale" and the first one-click
        # export silently never imports (user had to export twice).
        if _watch_needs_seed:
            _watch_last_ready_fp = None
            _watch_needs_seed = False
        return _WATCH_IDLE_S
    # First sight of exchange (e.g. SPZ was down at register). Adopt a stamp that was already
    # there. A stamp written after enable is the export the user just ran — importing it is the
    # whole point of the watcher, and adopting it made the first one-click export disappear.
    if _watch_needs_seed:
        if spz_http.ready_stamp_predates_enable(stamp, _watch_enabled_at):
            _watch_last_ready_fp = fp
            _watch_needs_seed = False
            return _WATCH_IDLE_S
        _watch_needs_seed = False
    if _watch_last_ready_fp is not None and fp == _watch_last_ready_fp:
        return _WATCH_IDLE_S
    # New/updated stamp — import if FBX is present and non-trivial.
    mesh_fp = _file_fingerprint(fbx)
    if mesh_fp is None or mesh_fp[1] <= 32:
        return 1.0
    if _stream_skip_next_ready_fbx:
        # Geometry already arrived. The legacy export continued so textures and its ready stamp
        # could complete; consume this stamp and attach maps without duplicating FBX geometry.
        if not any(
            getattr(obj, "type", None) == "MESH" and bool(obj.get("spz_mesh_stream"))
            for obj in bpy.data.objects
        ):
            return 1.0
        _clear_stream_skip_next_ready_fbx()
        _watch_last_ready_fp = fp
        _auto_apply_exchange_texture_after_import(fbx)
        print("SPZ GO: streamed geometry already active; consumed FBX stamp for textures only.")
        return _WATCH_IDLE_S
    if _try_import_exchange_fbx(fbx):
        # Only advance after success so a transient lock/AV miss can retry the same stamp.
        _watch_last_ready_fp = fp
        print("SPZ GO: auto-imported from SPZ export:", fbx)
    else:
        print("SPZ GO: auto-import failed (will retry):", fbx)
        return _WATCH_SLOW_S
    return _WATCH_IDLE_S


def _go_import_timer():
    global _go_timer_state
    if not _go_timer_state:
        return None
    # (path, tick, prior_fingerprint, http_ok) — prior is fingerprint before SPZ export request
    path, n, prior, http_ok = _go_timer_state
    if n > _GO_IMPORT_MAX_TICKS:
        _go_timer_state = None
        print("SPZ GO: timeout waiting for:", path)
        return None
    fp = _file_fingerprint(path)
    if fp is not None and fp[1] > 32:
        # Refuse a pre-existing exchange FBX that was not rewritten — unless HTTP already
        # confirmed export finished (mtime/size can match on coarse FS clocks).
        if prior is not None and fp == prior and not http_ok:
            _go_timer_state = (path, n + 1, prior, http_ok)
            return 0.2
        if _try_import_exchange_fbx(path):
            print("SPZ GO: imported", path)
            _go_timer_state = None
            return None
        # Import cancelled/failed — keep waiting (file may still be flushing).
        _go_timer_state = (path, n + 1, prior, http_ok)
        return 0.5
    _go_timer_state = (path, n + 1, prior, http_ok)
    return 0.2


# --- SPZ → Blender request helpers (main thread starts them; HTTP runs on a worker) -----------

def _background_request(label: str, fn) -> None:
    """Run an SPZ request off the main thread and print its outcome when it returns."""

    def _done(res, exc):
        if exc is not None:
            print(f"SPZ GO {label}: request failed:", exc)
            return
        ok = (res.get("success") is True) if isinstance(res, dict) else False
        print(f"SPZ GO {label}:", "OK" if ok else "FAILED", res)

    _submit_http(fn, _done)


def _request_fbx_export(base_url: str, fbx: str, prior) -> None:
    """Ask SPZ to write the exchange FBX, then import it once the file is there (main thread)."""

    def _req():
        return spz_http.post_export_3d_to_path(base_url, fbx, host_id="blender")

    def _done(res, exc):
        global _go_timer_state
        if exc is not None:
            print("SPZ GO: export request failed:", exc)
            return
        if not (isinstance(res, dict) and res.get("success") is True):
            print("SPZ GO: export request not OK:", res)
            return
        # SPZ has finished writing when it replied. Import now if the file is visible; otherwise
        # let the wait timer poll (AV / slow disk).
        fp = _file_fingerprint(fbx)
        if fp is not None and fp[1] > 32 and _try_import_exchange_fbx(fbx):
            print("SPZ GO: imported", fbx)
            return
        _go_timer_state = (fbx, 0, prior, True)
        if not bpy.app.timers.is_registered(_go_import_timer):
            bpy.app.timers.register(_go_import_timer, first_interval=0.25)

    _submit_http(_req, _done)


def _on_stream_reply(res, exc, base_url: str, fbx: str, prior) -> None:
    """Main-thread continuation of the mesh-stream request. Falls back to FBX on any failure."""
    ok = exc is None and isinstance(res, dict) and res.get("success") is True
    if not ok:
        print("SPZ GO: direct mesh stream unavailable; falling back to FBX:", exc or res)
        _request_fbx_export(base_url, fbx, prior)
        return
    stream_count = int(res.get("mesh_count", 0) or 0)
    # Packet is queued; arm textures-only skip only after materialize succeeds.
    _arm_stream_skip_pending()
    _ensure_mesh_stream_drain_timer()
    threading.Thread(
        target=_request_stream_texture_completion,
        args=(base_url, fbx),
        name="SPZ GO Texture Completion",
        daemon=True,
    ).start()
    print(f"SPZ GO: stream queued ({stream_count} mesh(es)); materialize + textures continue")


def _apply_maps_when_ready(fbx: str, object_names, state: dict):
    """Timer: wait for SPZ's exchange texture, then wire it to the named mesh objects."""
    tex = _find_best_exchange_texture_for_fbx(fbx)
    if tex is None:
        state["tries"] += 1
        if state["tries"] >= 30:
            print("SPZ GO: export OK but no exchange texture found beside the FBX.")
            return None
        return 0.2
    applied = 0
    for name in object_names:
        obj = bpy.data.objects.get(name)
        if obj is not None and obj.type == "MESH":
            _ensure_image_to_principled_basecolor(obj, tex)
            applied += 1
    print(f"SPZ GO: applied SPZ maps to {applied} mesh object(s).")
    return None


# --- Operators -------------------------------------------------------------------

class SPZ_OT_test_connection(Operator):
    bl_idname = "spz.test_connection"
    bl_label = "Test connection"
    bl_description = "GET /api/v1/project/info"

    def execute(self, context):
        p = prefs()
        try:
            info = spz_http.get_project_info(p.base_url)
        except spz_http.SpzHttpError as e:
            self.report({"ERROR"}, str(e))
            return {"CANCELLED"}
        # Flatten a short status line
        self.report(
            {"INFO"},
            f"version={info.get('version')!r} data_dir={info.get('data_dir')!r}",
        )
        return {"FINISHED"}


class SPZ_OT_unity_request_export(Operator):
    bl_idname = "spz.unity_request_export_3d"
    bl_label = "Trigger SPZ export (3D+textures)"
    bl_description = (
        "POST /api/v1/export/3d_with_textures — may open file dialogs in Unity; "
        "use for the same action as the in-app exporter"
    )

    def execute(self, context):
        p = prefs()
        base_url = p.base_url
        _background_request("export 3d_with_textures", lambda: spz_http.post_export_3d_with_textures(base_url))
        self.report({"INFO"}, "Request sent. Complete any save dialogs in StableProjectorz (result in console).")
        return {"FINISHED"}


class SPZ_OT_unity_request_proj_tex(Operator):
    bl_idname = "spz.unity_request_projection_textures"
    bl_label = "Trigger SPZ export (projection textures)"
    bl_options = {"REGISTER"}

    is_dilate: BoolProperty(name="Dilate", default=True)

    def execute(self, context):
        p = prefs()
        base_url = p.base_url
        dilate = self.is_dilate
        _background_request(
            "export projection textures",
            lambda: spz_http.post_export_projection_textures(base_url, is_dilate=dilate),
        )
        self.report({"INFO"}, "Request sent (result in console).")
        return {"FINISHED"}


class SPZ_OT_blender_export_selection_fbx(Operator):
    bl_idname = "spz.blender_export_fbx"
    bl_label = "Export to SPZ exchange (FBX)"
    bl_options = {"REGISTER", "UNDO"}
    bl_description = (
        "With a selection: writes the active object only. With no selection: full-scene export "
        "(use_selection=False) like default FBX, to the exchange from_blender.fbx."
    )

    def execute(self, context):
        exdir, err = _exchange_dir_for_operator()
        if exdir is None:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        if not _ensure_dir(exdir):
            self.report({"ERROR"}, f"Could not create: {exdir}")
            return {"CANCELLED"}
        out = str(Path(exdir) / EXCHANGE_FBX_FROM_BLENDER)
        if bpy.ops.export_scene.fbx.poll() is False:
            self.report(
                {"ERROR"},
                "SPZ GO: FBX export is not available in this context (3D Viewport object mode).",
            )
            return {"CANCELLED"}
        ret = _export_fbx_for_spz(context, out)
        if not (ret and ("FINISHED" in ret)):
            self.report({"ERROR"}, f"Blender FBX export did not finish: {ret!r}")
            return {"CANCELLED"}
        self.report({"INFO"}, f"Wrote: {out}")
        return {"FINISHED"}


class SPZ_OT_go_export(Operator):
    bl_idname = "spz.go_export"
    bl_label = "Export to StableProjectorz"
    bl_options = {"REGISTER", "UNDO"}
    bl_description = (
        "With a selection: write the active object to the exchange FBX. With no selection: full "
        "scene to FBX (use_selection=False) like default File → Export → FBX. Then headless import in SPZ."
    )

    def execute(self, context):
        ok, msg = _push_selection_to_spz(context)
        if ok:
            self.report({"INFO"}, msg)
            return {"FINISHED"}
        # A missing data_dir / bad context is user-facing; a written-but-not-imported file is a warning.
        self.report({"WARNING"} if msg.startswith("File written") else {"ERROR"}, msg)
        return {"CANCELLED"}


class SPZ_OT_go_import(Operator):
    bl_idname = "spz.go_import"
    bl_label = "Import from StableProjectorz"
    bl_options = {"REGISTER", "UNDO"}
    bl_description = (
        "Request headless export from StableProjectorz, then import the exchange FBX here (SPZ to Blender)."
    )

    def execute(self, context):
        p = prefs()
        fbx, err = _spz_headless_out_fbx()
        if fbx is None:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        d = os.path.dirname(fbx)
        if d and not _ensure_dir(d):
            self.report({"ERROR"}, f"Could not create: {d}")
            return {"CANCELLED"}
        base_url = p.base_url
        # Snapshot before SPZ rewrites the file so the wait timer does not import a stale FBX.
        prior = _file_fingerprint(fbx)
        if getattr(p, "prefer_mesh_stream", True):
            port = int(getattr(p, "mesh_stream_port", mesh_stream.DEFAULT_PORT))
            if mesh_stream.ensure_listener(port):
                def _stream_req():
                    return spz_http.post_mesh_stream(base_url, port=port, codec="gzip")

                _submit_http(_stream_req, lambda res, exc: _on_stream_reply(res, exc, base_url, fbx, prior))
                self.report({"INFO"}, "SPZ asked for its mesh stream; geometry arrives when SPZ is ready (see console)")
                return {"FINISHED"}
            print("SPZ GO: mesh listener unavailable; falling back to FBX:", mesh_stream.last_error())
        _request_fbx_export(base_url, fbx, prior)
        self.report({"INFO"}, f"Import ← SPZ requested; waiting for {fbx}")
        return {"FINISHED"}


class SPZ_OT_go_apply_maps_only(Operator):
    bl_idname = "spz.go_apply_maps_only"
    bl_label = "Apply SPZ maps only"
    bl_options = {"REGISTER", "UNDO"}
    bl_description = (
        "Request SPZ headless export to refresh exchange textures, then apply the texture map to "
        "currently selected mesh object(s) without importing/replacing FBX geometry."
    )

    def execute(self, context):
        p = prefs()
        targets = _mesh_targets_for_maps(context)
        if not targets:
            self.report({"ERROR"}, "Select a mesh object before Apply SPZ maps only.")
            return {"CANCELLED"}
        fbx, err = _spz_headless_out_fbx()
        if fbx is None:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        d = os.path.dirname(fbx)
        if d and not _ensure_dir(d):
            self.report({"ERROR"}, f"Could not create: {d}")
            return {"CANCELLED"}
        base_url = p.base_url
        target_names = [o.name for o in targets]

        def _req():
            return spz_http.post_export_3d_to_path(base_url, fbx, host_id="blender")

        def _done(res, exc):
            if exc is not None or not (isinstance(res, dict) and res.get("success") is True):
                print("SPZ GO: maps export failed:", exc or res)
                return
            # SPZ writes the textures after it replies; poll from a timer rather than sleeping here.
            state = {"tries": 0}
            bpy.app.timers.register(
                lambda: _apply_maps_when_ready(fbx, target_names, state), first_interval=0.2
            )

        _submit_http(_req, _done)
        self.report({"INFO"}, "SPZ is writing textures; they apply to the selected mesh(es) when ready")
        return {"FINISHED"}


class SPZ_OT_export_uv_svg(Operator):
    bl_idname = "spz.export_uv_layout_svg"
    bl_label = "Export UV layout (SVG)"
    bl_options = {"REGISTER", "UNDO"}

    @classmethod
    def poll(cls, context):
        obj = context.active_object
        return obj and obj.type == "MESH"

    def execute(self, context):
        p = prefs()
        exdir, err = _exchange_dir_for_operator()
        if exdir is None:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        if not _ensure_dir(exdir):
            self.report({"ERROR"}, f"Could not create: {exdir}")
            return {"CANCELLED"}
        name = f"{bpy.path.clean_name(context.active_object.name)}_{p.uv_svg_name}.svg"
        out = str(Path(exdir) / name)
        w = 2048
        h = 2048
        obj = context.active_object
        prev = obj.mode
        try:
            if prev != "EDIT":
                bpy.ops.object.mode_set(mode="EDIT")
            try:
                bpy.ops.uv.export_layout(
                    filepath=out,
                    check_existing=True,
                    export_all=True,
                    export_tiles="NONE",
                    modified=True,
                    mode="SVG",
                    size=(w, h),
                    opacity=0.25,
                )
            except TypeError:
                bpy.ops.uv.export_layout(
                    filepath=out,
                    export_all=True,
                    modified=True,
                    mode="SVG",
                    size=(w, h),
                    opacity=0.25,
                )
        finally:
            if obj.mode != prev:
                bpy.ops.object.mode_set(mode=prev)
        self.report({"INFO"}, f"Wrote: {out}")
        return {"FINISHED"}


class SPZ_OT_request_spz_import_fbx(Operator):
    bl_idname = "spz.request_spz_import_exchange_fbx"
    bl_label = "Import exchange FBX in SPZ (headless)"
    bl_description = "POST /api/v1/meshes/import for the exchange from_blender.fbx (use Export, or after export to that file)."

    def execute(self, context):
        p = prefs()
        fbx, err = _exchange_fbx_path(context)
        if fbx is None:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        if not os.path.isfile(fbx):
            self.report(
                {"ERROR"},
                f"File not found: {fbx}\nUse 'Export to exchange (FBX)' first (or share a drive both apps read).",
            )
            return {"CANCELLED"}
        base_url = p.base_url
        _background_request("import exchange FBX", lambda: spz_http.post_import_3d_model(base_url, fbx, host_id="blender"))
        self.report({"INFO"}, "SPZ import request sent (result in console).")
        return {"FINISHED"}


class SPZ_OT_request_spz_export_to_path(Operator):
    bl_idname = "spz.request_spz_export_3d_to_path"
    bl_label = "Pull: SPZ → disk (3D+textures, headless)"
    bl_description = "POST /api/v1/export/3d_to_path — writes under exchange folder; no Unity save dialog"

    def execute(self, context):
        p = prefs()
        fbx, err = _spz_headless_out_fbx()
        if fbx is None:
            self.report({"ERROR"}, err)
            return {"CANCELLED"}
        d = os.path.dirname(fbx)
        if d and not _ensure_dir(d):
            self.report({"ERROR"}, f"Could not create: {d}")
            return {"CANCELLED"}
        base_url = p.base_url
        _background_request("pull to disk", lambda: spz_http.post_export_3d_to_path(base_url, fbx, host_id="blender"))
        self.report({"INFO"}, f"Request sent — SPZ writes: {fbx} (+ textures; result in console)")
        return {"FINISHED"}


# --- Panel -----------------------------------------------------------------------

def loaded_bridge_version() -> tuple:
    return tuple(bl_info.get("version") or ())


_disk_version_cache = (0.0, ())


def installed_bridge_version() -> tuple:
    """Version of the add-on source on disk, which can be newer than what this session imported."""
    global _disk_version_cache
    now = time.time()
    checked_at, cached = _disk_version_cache
    if now - checked_at < 30.0:
        return cached
    version = ()
    try:
        with open(__file__, "r", encoding="utf-8", errors="replace") as f:
            m = re.search(r'"version"\s*:\s*\((\d+)\s*,\s*(\d+)\s*,\s*(\d+)\)', f.read())
        if m:
            version = (int(m.group(1)), int(m.group(2)), int(m.group(3)))
    except OSError:
        version = cached
    _disk_version_cache = (now, version)
    return version


def pending_bridge_upgrade() -> tuple:
    """Newer version waiting on disk, or () when this session is current.

    SPZ installs bridge upgrades from a separate background Blender, so a session that is already
    open keeps running whatever it imported at startup — for as long as it stays open. Without
    saying so, every fix shipped in the bridge looks like it simply did not work.
    """
    on_disk = installed_bridge_version()
    return on_disk if on_disk and on_disk > loaded_bridge_version() else ()


class SPZ_PT_main(Panel):
    bl_label = "SPZ GO"
    bl_idname = "SPZ_GO_PT_main"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "SPZ GO"

    @classmethod
    def poll(cls, context):
        # context.area is sometimes None during redraw; space_data is reliable in the 3D Viewport.
        if not context:
            return False
        try:
            sd = context.space_data
            if sd is not None and getattr(sd, "type", None) == "VIEW_3D":
                return True
        except (AttributeError, TypeError, ReferenceError):
            pass
        a = getattr(context, "area", None)
        return a is not None and a.type == "VIEW_3D"

    def draw(self, context):
        l = self.layout
        try:
            p = prefs()
        except Exception as e:
            l.label(text="Could not read add-on preferences", icon="ERROR")
            l.label(text=str(e))
            return
        pending = pending_bridge_upgrade()
        if pending:
            warn = l.box()
            warn.alert = True
            warn.label(text="Restart Blender to finish the SPZ GO update", icon="ERROR")
            warn.label(text="Running %s, installed %s" % (
                ".".join(str(x) for x in loaded_bridge_version()),
                ".".join(str(x) for x in pending)))
        l.label(text="StableProjectorz link (HTTP :5557):", icon="URL")
        l.label(text="• SPZ Export → Blender: undoes fit (cube litmus ~2m)")
        l.label(text="• Blender Export → SPZ: re-fits to SPZ volume (~3u)")
        l.prop(p, "base_url", text="Base URL")
        l.prop(p, "exchange_subdir", text="Exchange subfolder")
        l.prop(p, "prefer_mesh_stream", text="Prefer direct mesh stream")
        l.prop(p, "auto_import_from_spz", text="Auto-import SPZ exports")
        l.separator()
        b = l.box()
        b.label(text="Main (one-click)", icon="LINKED")
        b.operator(
            SPZ_OT_go_import.bl_idname,
            text=SPZ_OT_go_import.bl_label,
            icon="IMPORT",
        )
        b.operator(
            SPZ_OT_go_apply_maps_only.bl_idname,
            text=SPZ_OT_go_apply_maps_only.bl_label,
            icon="TEXTURE",
        )
        b.operator(SPZ_OT_go_export.bl_idname, text=SPZ_OT_go_export.bl_label, icon="EXPORT")
        l.separator()
        l.label(text="Options / test")
        col = l.column(align=True)
        col.operator(SPZ_OT_test_connection.bl_idname, text="Test connection", icon="CONSOLE")
        col.operator(SPZ_OT_unity_request_export.bl_idname, text="SPZ save dialogs export", icon="FILEBROWSER")
        col2 = l.column(align=True)
        col2.operator(SPZ_OT_unity_request_proj_tex.bl_idname, icon="TEXTURE")
        l.label(text="Split headless (advanced)")
        a = l.column(align=True)
        a.operator(SPZ_OT_request_spz_import_fbx.bl_idname, icon="LINKED")
        a.operator(SPZ_OT_request_spz_export_to_path.bl_idname, icon="FILE_TICK")
        a.operator(SPZ_OT_blender_export_selection_fbx.bl_idname, icon="MESH_DATA")
        a.operator(SPZ_OT_export_uv_svg.bl_idname, icon="UV")
        l.label(text="data_dir and exchange subfolder must match the in-app GO add-on.")
        l.separator()
        u = l.box()
        u.label(text="Uninstall (confirms)", icon="TRASH")
        u.operator("spz.addon_uninstall", text="Remove SPZ GO", icon="TRASH")


# --- register -------------------------------------------------------------------

classes = (
    StableProjectorzGOPreferences,
    SPZ_OT_addon_uninstall,
    SPZ_OT_test_connection,
    SPZ_OT_unity_request_export,
    SPZ_OT_unity_request_proj_tex,
    SPZ_OT_blender_export_selection_fbx,
    SPZ_OT_go_export,
    SPZ_OT_go_import,
    SPZ_OT_go_apply_maps_only,
    SPZ_OT_request_spz_import_fbx,
    SPZ_OT_request_spz_export_to_path,
    SPZ_OT_export_uv_svg,
    SPZ_PT_main,
)


def _seed_watch_fingerprint():
    """Ignore an already-present ready stamp so enable doesn't re-import old exports."""
    global _watch_last_ready_fp, _watch_needs_seed
    global _watch_bound_exchange_dir, _watch_bound_exchange_at
    try:
        p = prefs()
        exdir = _resolve_exchange_dir_cached()
        if not exdir:
            _watch_needs_seed = True
            return
        _watch_bound_exchange_dir = exdir
        _watch_bound_exchange_at = time.time()
        base = (bpy.path.clean_name(p.spz_pull_basename) or "from_spz").strip()
        stamp = os.path.join(exdir, base + ".spz_go_ready")
        fp = _file_fingerprint(stamp)
        _watch_last_ready_fp = fp
        # Seeded (even if stamp missing): only future stamp changes should auto-import.
        _watch_needs_seed = False
        # A pull request only means "push now"; a leftover one at enable is not a live request.
        _clear_stale_pull_request(exdir)
    except Exception:
        _watch_last_ready_fp = None
        _watch_needs_seed = True


def register():
    global _watch_needs_seed, _watch_enabled_at
    _watch_enabled_at = time.time()
    for c in classes:
        try:
            bpy.utils.register_class(c)
        except Exception as e:
            print("SPZ GO: register_class failed for", getattr(c, "__name__", str(c)), "—", e)
    _watch_needs_seed = True
    _seed_watch_fingerprint()
    try:
        mesh_stream.ensure_listener(int(getattr(prefs(), "mesh_stream_port", mesh_stream.DEFAULT_PORT)))
    except Exception as e:
        print("SPZ GO: mesh stream listener did not start:", e)
    if not bpy.app.timers.is_registered(_exchange_watch_timer):
        bpy.app.timers.register(_exchange_watch_timer, first_interval=_WATCH_IDLE_S, persistent=True)
    print(
        "SPZ GO: add-on on. 3D View: press N → 'SPZ GO'. Auto-import watches exchange for SPZ Export."
    )


def unregister():
    global _go_timer_state
    # The SPZ-export import waiter is registered on demand and was left running after disable,
    # so a reload could import an FBX from the previous session.
    if bpy.app.timers.is_registered(_go_import_timer):
        try:
            bpy.app.timers.unregister(_go_import_timer)
        except Exception as e:
            print("SPZ GO: unregister import timer:", e)
    _go_timer_state = None
    if bpy.app.timers.is_registered(_mesh_stream_drain_timer):
        try:
            bpy.app.timers.unregister(_mesh_stream_drain_timer)
        except Exception as e:
            print("SPZ GO: unregister mesh stream timer:", e)
    mesh_stream.stop_listener()
    if bpy.app.timers.is_registered(_exchange_watch_timer):
        try:
            bpy.app.timers.unregister(_exchange_watch_timer)
        except Exception as e:
            print("SPZ GO: unregister watch timer:", e)
    for c in reversed(classes):
        try:
            bpy.utils.unregister_class(c)
        except Exception as e:
            print("SPZ GO: unregister_class failed for", getattr(c, "__name__", str(c)), "—", e)
