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

import json
import os
import queue
import re
import shutil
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
    include_textures_with_models: BoolProperty(
        name="Send textures with models",
        default=True,
        description="Blender → SPZ: copy material textures beside the exchange FBX so SPZ imports them with the model",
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
        self.layout.prop(self, "include_textures_with_models")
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


_EXCHANGE_TEX_EXTS = (".png", ".jpg", ".jpeg", ".tga", ".bmp", ".tif", ".tiff", ".webp", ".exr")


def _list_exchange_texture_paths(fbx_path: str) -> list:
    """Image files beside the FBX and inside its Blender `<stem>.fbm` copy folder."""
    if not fbx_path:
        return []
    folder = os.path.dirname(fbx_path)
    if not folder or not os.path.isdir(folder):
        return []
    out = []
    try:
        for name in os.listdir(folder):
            if os.path.splitext(name)[1].lower() in _EXCHANGE_TEX_EXTS:
                out.append(os.path.join(folder, name))
    except OSError:
        pass
    fbm = os.path.join(folder, Path(fbx_path).stem + ".fbm")
    if os.path.isdir(fbm):
        try:
            for name in os.listdir(fbm):
                if os.path.splitext(name)[1].lower() in _EXCHANGE_TEX_EXTS:
                    out.append(os.path.join(fbm, name))
        except OSError:
            pass
    return out


def _sanitize_exchange_name(name: str) -> str:
    raw = (name or "mesh").strip() or "mesh"
    out = []
    for ch in raw:
        if ch.isalnum() or ch in "-_":
            out.append(ch)
        else:
            out.append("_")
    s = "".join(out).strip("_") or "mesh"
    return s[:80]


def _norm_exchange_token(name: str) -> str:
    return _sanitize_exchange_name(name).lower()


def _exchange_object_albedo_name(stem: str, object_name: str) -> str:
    return f"{stem or 'mesh'}__{_sanitize_exchange_name(object_name)}.png"


def _rank_texture_paths(paths, stem: str, object_name: str = "") -> Optional[str]:
    """Pick the best albedo-like image. Ties break by newest mtime, not name.

    When object_name is set (multi-select), a `{stem}__{object}.png` sidecar outranks
    the shared handshake PNG so each mesh keeps its own map.
    """
    if not paths:
        return None
    base = (stem or "").lower()
    token = _norm_exchange_token(object_name)
    sidecar = _exchange_object_albedo_name(stem, object_name).lower() if object_name else ""
    ranked = []
    for path in paths:
        low = os.path.basename(path).lower()
        score = 0
        if sidecar and low == sidecar:
            score += 200
        if token and token in _norm_exchange_token(os.path.splitext(os.path.basename(path))[0]) and len(token) >= 2:
            score += 80
        if base and low.startswith(base):
            score += 100
        if base and base in low:
            score += 40
        if any(k in low for k in ("albedo", "basecolor", "base_color", "diffuse", "color")):
            score += 30
        if "normal" in low or "rough" in low or "metal" in low or "ao" in low:
            score -= 20
        # Blender COPY's .fbm often holds dummy 1x1 maps. Demote tiny/unreadable files instead of
        # excluding them: excluding left an empty ranking, and ranked[0] then crashed the texture
        # apply AFTER the mesh had already imported (mesh yes, textures no).
        try:
            if os.path.getsize(path) <= 256:
                score -= 15
        except OSError:
            score -= 15
        try:
            mtime = os.path.getmtime(path)
        except OSError:
            mtime = 0.0
        ranked.append((score, mtime, path))
    if not ranked:
        return None
    ranked.sort(key=lambda x: (-x[0], -x[1], x[2]))
    return ranked[0][2]


def _find_best_exchange_texture_for_fbx(fbx_path: str) -> Optional[str]:
    """Find best texture candidate written beside the exported FBX (or in its .fbm folder)."""
    return _rank_texture_paths(_list_exchange_texture_paths(fbx_path), Path(fbx_path).stem if fbx_path else "")


def _find_exchange_texture_for_object(fbx_path: str, obj) -> Optional[str]:
    """Per-mesh map when sidecars exist; otherwise the shared handshake PNG."""
    paths = _list_exchange_texture_paths(fbx_path)
    if not paths:
        return None
    stem = Path(fbx_path).stem if fbx_path else ""
    name = getattr(obj, "name", "") if obj is not None else ""
    picked = _rank_texture_paths(paths, stem, object_name=name)
    return picked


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


def _auto_apply_exchange_texture_after_import(fbx_path: str, targets=None) -> bool:
    """Apply exchange textures to the given meshes, matching per object when several maps exist."""
    if targets is None:
        targets = _mesh_targets_for_maps()
    meshes = [o for o in (targets or []) if o is not None and getattr(o, "type", None) == "MESH"]
    if not meshes:
        print("SPZ GO: no target mesh object after import; texture not auto-assigned.")
        return False
    shared = _find_best_exchange_texture_for_fbx(fbx_path)
    applied = 0
    for o in meshes:
        tex = _find_exchange_texture_for_object(fbx_path, o) or shared
        if not tex:
            continue
        _ensure_image_to_principled_basecolor(o, tex)
        applied += 1
        print(f"SPZ GO: auto-assigned texture '{tex}' to '{getattr(o, 'name', '?')}'.")
    if applied == 0:
        print("SPZ GO: no exchange texture found to auto-assign for", fbx_path)
        return False
    return True


def _images_from_node_tree(nt, depth: int = 0):
    if nt is None or depth > 5:
        return
    for node in nt.nodes:
        if getattr(node, "type", None) == "TEX_IMAGE" and getattr(node, "image", None) is not None:
            yield node.image
        nested = getattr(node, "node_tree", None)
        if nested is not None:
            yield from _images_from_node_tree(nested, depth + 1)


def _images_connected_to_base_color(nt, depth: int = 0):
    if nt is None or depth > 8:
        return
    principled = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if principled is None:
        return
    sock = principled.inputs.get("Base Color")
    if sock is None:
        return
    stack = [(sock, 0)]
    seen = set()
    while stack:
        socket, d = stack.pop()
        if socket is None or d > 8:
            continue
        for link in getattr(socket, "links", []) or []:
            node = link.from_node
            if node is None or id(node) in seen:
                continue
            seen.add(id(node))
            if getattr(node, "type", None) == "TEX_IMAGE" and getattr(node, "image", None) is not None:
                yield node.image
            nested = getattr(node, "node_tree", None)
            if nested is not None:
                yield from _images_from_node_tree(nested, d + 1)
            for inp in getattr(node, "inputs", []) or []:
                stack.append((inp, d + 1))


def _iter_object_materials(obj):
    seen = set()
    data = getattr(obj, "data", None)
    if data is not None:
        try:
            for mat in data.materials:
                if mat is not None and id(mat) not in seen:
                    seen.add(id(mat))
                    yield mat
        except Exception:
            pass
    act = getattr(obj, "active_material", None)
    if act is not None and id(act) not in seen:
        yield act


def _iter_mesh_images(objs):
    """Base-Color images first, then any Image Texture on the object's materials."""
    seen = set()
    for obj in objs or []:
        if obj is None or getattr(obj, "type", None) != "MESH":
            continue
        for mat in _iter_object_materials(obj):
            nt = mat.node_tree if getattr(mat, "use_nodes", False) else None
            for img in list(_images_connected_to_base_color(nt)) + list(_images_from_node_tree(nt)):
                if img is None or id(img) in seen:
                    continue
                seen.add(id(img))
                yield img


def _material_image_paths_for_objects(objs) -> list:
    paths = []
    for img in _iter_mesh_images(objs):
        src = bpy.path.abspath(img.filepath) if getattr(img, "filepath", "") else ""
        if src and os.path.isfile(src):
            paths.append(src)
    return paths


def _is_usable_image_file(path: str, min_bytes: int = 256) -> bool:
    try:
        return bool(path) and os.path.isfile(path) and os.path.getsize(path) > min_bytes
    except OSError:
        return False


def _save_blender_image_png(img, dest: str) -> bool:
    """Write a Blender image (file-backed or packed) to dest as PNG."""
    if img is None or not dest:
        return False
    orig_path = getattr(img, "filepath_raw", "")
    orig_fmt = getattr(img, "file_format", "PNG")
    packed = getattr(img, "packed_file", None) is not None
    src = bpy.path.abspath(img.filepath) if getattr(img, "filepath", "") else ""
    try:
        if (
            not packed
            and src
            and os.path.isfile(src)
            and os.path.splitext(src)[1].lower() == ".png"
        ):
            try:
                shutil.copy2(src, dest)
                if _is_usable_image_file(dest):
                    return True
            except OSError as e:
                print("SPZ GO: albedo copy failed:", e)
        try:
            img.save(filepath=dest, save_copy=True)
            if _is_usable_image_file(dest):
                return True
        except TypeError:
            try:
                img.save(filepath=dest)
                if _is_usable_image_file(dest):
                    return True
            except TypeError:
                pass
        except Exception as e:
            print("SPZ GO: image.save(filepath=) failed:", e)
        try:
            img.save_render(dest)
            if _is_usable_image_file(dest):
                return True
        except Exception as e:
            print("SPZ GO: save_render albedo failed:", e)
        try:
            img.filepath_raw = dest
            img.file_format = "PNG"
            img.save()
            return _is_usable_image_file(dest)
        except Exception as e:
            print("SPZ GO: packed albedo save failed:", e)
            return False
    finally:
        try:
            img.filepath_raw = orig_path
            img.file_format = orig_fmt
        except Exception:
            pass


def _write_one_albedo_image(img, dest: str) -> bool:
    if img is None or not dest:
        return False
    if _save_blender_image_png(img, dest):
        print("SPZ GO: wrote material albedo", dest)
        return True
    return False


def _write_exchange_albedo_beside_fbx(fbx_path: str, mesh_objs=None) -> str:
    """Write <stem>.png next to the FBX so SPZ import can load it as UV albedo.

    Multi-select: also write <stem>__<object>.png per mesh so each part keeps its own map.
    Prefer the mesh material's current pixels (packed or node-connected). Blender COPY's
    `<stem>.fbm` often contains dummy 1×1 maps; copying those first made SPZ import a blank.
    """
    if not fbx_path or not _export_textures_enabled():
        return ""
    dest = str(Path(fbx_path).with_suffix(".png"))
    dest_abs = os.path.normcase(os.path.abspath(dest))
    stem = Path(fbx_path).stem
    meshes = [o for o in (mesh_objs or []) if o is not None and getattr(o, "type", None) == "MESH"]
    handshake = ""
    for obj in meshes:
        sidecar = str(Path(fbx_path).with_name(_exchange_object_albedo_name(stem, obj.name)))
        for img in _iter_mesh_images([obj]):
            if _write_one_albedo_image(img, sidecar):
                if not handshake:
                    handshake = sidecar
                break
    for img in _iter_mesh_images(meshes or mesh_objs):
        if _write_one_albedo_image(img, dest):
            return dest
    if handshake and _is_usable_image_file(handshake) and handshake != dest:
        try:
            shutil.copy2(handshake, dest)
            if _is_usable_image_file(dest):
                print("SPZ GO: wrote handshake albedo", dest)
                return dest
        except OSError as e:
            print("SPZ GO: handshake albedo copy failed:", e)
    others = [
        p
        for p in _list_exchange_texture_paths(fbx_path)
        if os.path.normcase(os.path.abspath(p)) != dest_abs and _is_usable_image_file(p)
    ]
    src = _rank_texture_paths(others, stem) or ""
    if src and os.path.isfile(src):
        try:
            if os.path.splitext(src)[1].lower() == ".png":
                shutil.copy2(src, dest)
            else:
                img = bpy.data.images.load(src, check_existing=True)
                if not _save_blender_image_png(img, dest):
                    shutil.copy2(src, dest)
            if _is_usable_image_file(dest):
                print("SPZ GO: wrote exchange albedo", dest)
                return dest
        except Exception as e:
            print("SPZ GO: could not write exchange albedo:", e)
    return handshake if _is_usable_image_file(handshake) else ""


# Unity FBX export uses Y-up / -Z forward–compatible local scales; keep Blender I/O aligned.
_FBX_AXIS_FORWARD = "-Z"
_FBX_AXIS_UP = "Y"


def _view3d_has_mesh_target(window) -> bool:
    """True when this window's view layer has a selected or active mesh."""
    try:
        vl = window.view_layer
        objs = vl.objects
    except Exception:
        return False
    try:
        for obj in objs:
            if getattr(obj, "type", None) != "MESH":
                continue
            if obj.select_get():
                return True
        act = objs.active
        return act is not None and getattr(act, "type", None) == "MESH"
    except Exception:
        return False


def _view3d_override_kwargs():
    """Timer callbacks do not see the 3D View selection. Import must read that view.

    Prefer a window that actually has a mesh selected or active. The first VIEW_3D on
    the window list is often an empty preview, which made SPZ Import wait forever.
    """
    wm = getattr(bpy.context, "window_manager", None)
    if wm is None:
        return None
    candidates = []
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
            candidates.append({"window": window, "area": area, "region": region})
    if not candidates:
        return None
    for c in candidates:
        if _view3d_has_mesh_target(c["window"]):
            return c
    ctx_win = getattr(bpy.context, "window", None)
    if ctx_win is not None:
        for c in candidates:
            if c["window"] == ctx_win:
                return c
    return candidates[0]


def _mesh_targets_from_context(context):
    """Meshes SPZ Import should push: selection first, else the active mesh."""
    selected = list(getattr(context, "selected_objects", None) or [])
    meshes = [o for o in selected if getattr(o, "type", None) == "MESH"]
    if meshes:
        return meshes
    vl = getattr(context, "view_layer", None)
    act = None
    if vl is not None:
        try:
            act = vl.objects.active
        except Exception:
            act = None
    if act is None:
        act = getattr(context, "active_object", None)
    if act is not None and getattr(act, "type", None) == "MESH":
        return [act]
    return []


def _export_textures_enabled() -> bool:
    try:
        return bool(getattr(prefs(), "include_textures_with_models", True))
    except Exception:
        return True


def _ops_export_scene_fbx(use_selection: bool, kwargs: dict) -> set:
    """Run Blender's FBX exporter. If texture COPY fails, retry mesh-only so Import is not a no-op."""
    try:
        ret = bpy.ops.export_scene.fbx(use_selection=use_selection, **kwargs)
    except TypeError as e:
        if "path_mode" not in kwargs and "embed_textures" not in kwargs:
            raise
        print("SPZ GO: FBX texture copy unsupported, exporting mesh only:", e)
        kwargs = dict(kwargs)
        kwargs.pop("path_mode", None)
        kwargs.pop("embed_textures", None)
        return bpy.ops.export_scene.fbx(use_selection=use_selection, **kwargs)
    except RuntimeError as e:
        if kwargs.get("path_mode") != "COPY":
            raise
        print("SPZ GO: FBX texture copy failed, exporting mesh only:", e)
        kwargs = dict(kwargs)
        kwargs.pop("path_mode", None)
        kwargs.pop("embed_textures", None)
        return bpy.ops.export_scene.fbx(use_selection=use_selection, **kwargs)
    if ret and "FINISHED" in ret:
        return ret
    if kwargs.get("path_mode") == "COPY":
        print("SPZ GO: FBX texture copy did not finish, exporting mesh only:", ret)
        kwargs = dict(kwargs)
        kwargs.pop("path_mode", None)
        kwargs.pop("embed_textures", None)
        return bpy.ops.export_scene.fbx(use_selection=use_selection, **kwargs)
    return ret


def _export_fbx_for_spz(context, filepath: str) -> set:
    """
    If any objects are selected: export the *active* object only (or first in selection if active
    is not in the selection), then restore selection. If nothing is selected: `use_selection=False`
    (same as Blender's default File → Export → FBX, i.e. full scene to FBX).

    Scale/axis: apply unit scale + FBX_SCALE_ALL so object/scale adjustments survive the SPZ round-trip.
    Textures: path_mode COPY writes each material image into a `<name>.fbm` folder beside the FBX
    and references it relatively. Blender's default AUTO keeps absolute links that SPZ cannot read
    on another machine, so textures would not arrive with the model.
    """
    kwargs = dict(
        filepath=filepath,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward=_FBX_AXIS_FORWARD,
        axis_up=_FBX_AXIS_UP,
        use_space_transform=True,
        # Bake applied the Y-up map to mesh AND object TRS; Assimp then applied TRS again, so
        # multi-select parts drifted. Keep bake off; a shared export root preserves sibling locals.
        bake_space_transform=False,
        # Last-used File→Export FBX can drop EMPTY. The parent empty must always be in the file.
        object_types={"EMPTY", "MESH", "ARMATURE", "OTHER"},
    )
    if _export_textures_enabled():
        kwargs.update(path_mode="COPY", embed_textures=False)
    if not context.selected_objects:
        meshes = [o for o in context.scene.objects if getattr(o, "type", None) == "MESH"]
        ret = _ops_export_scene_fbx(use_selection=False, kwargs=kwargs)
        if ret and "FINISHED" in ret:
            _write_exchange_albedo_beside_fbx(filepath, meshes)
        return ret
    # Every selected MESH is exported together (multi-select → one FBX → SPZ imports all of them).
    # Non-mesh selections (empties such as SPZ_ExportAxis) are left out of the file.
    act = context.view_layer.objects.active
    targets = [o for o in context.selected_objects if getattr(o, "type", None) == "MESH"]
    if not targets:
        fallback = act if (act is not None and act.select_get()) else context.selected_objects[0]
        targets = [fallback]
    if act is not None and act in targets:
        targets.remove(act)
        targets.insert(0, act)
    old_sel = list(context.selected_objects)
    name_active = (
        context.view_layer.objects.active.name
        if context.view_layer.objects.active is not None
        else None
    )
    # Unparented selected meshes become several FBX roots; Blender then converts each root's
    # location separately and siblings land offset in SPZ. One identity empty as parent keeps
    # world poses as locals under a single root. Restore parents after the write.
    lifted = []  # (obj, parent, world_matrix)
    export_root = None
    try:
        export_root = bpy.data.objects.new("SPZ_MultiSelectRoot", None)
        context.scene.collection.objects.link(export_root)
        export_root.location = (0.0, 0.0, 0.0)
        export_root.rotation_euler = (0.0, 0.0, 0.0)
        export_root.scale = (1.0, 1.0, 1.0)
        bpy.ops.object.select_all(action="DESELECT")
        for target in targets:
            parent = target.parent
            world = target.matrix_world.copy()
            lifted.append((target, parent, world))
            target.parent = export_root
            target.matrix_world = world
            target.select_set(True)
        export_root.select_set(True)
        context.view_layer.objects.active = export_root
        context.view_layer.update()
        ret = _ops_export_scene_fbx(use_selection=True, kwargs=kwargs)
        if ret and "FINISHED" in ret:
            _write_exchange_albedo_beside_fbx(filepath, targets)
        return ret
    finally:
        for target, parent, world in reversed(lifted):
            try:
                target.parent = parent
                target.matrix_world = world
            except Exception as e:
                print("SPZ GO: could not restore parent after export:", e)
        if export_root is not None:
            try:
                bpy.data.objects.remove(export_root, do_unlink=True)
            except Exception as e:
                print("SPZ GO: could not remove multi-select export root:", e)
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
    meshes = _mesh_targets_from_context(context)
    albedo = _write_exchange_albedo_beside_fbx(out, meshes)
    if not albedo:
        albedo = str(Path(out).with_suffix(".png")) if os.path.isfile(str(Path(out).with_suffix(".png"))) else ""
    if albedo:
        print("SPZ GO: albedo for SPZ import:", albedo)
    else:
        print("SPZ GO: no albedo beside", out, "- SPZ will import the mesh only")
    base_url = p.base_url

    def _import_request():
        return spz_http.post_import_3d_model(base_url, out, host_id="blender", albedo_filepath=albedo or None)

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
_WATCH_RESOLVE_RETRY_S = 1.0
_PROJECT_INFO_TIMEOUT_S = 3.0
_HTTP_RESOLVE_FAIL_BACKOFF_S = 15.0
_watch_last_resolve_error = ""
# Folder the watcher last imported against, and when that binding was taken.
# A project save changes data_dir; holding the previous folder for a success cache
# made Export write a stamp Blender was not polling.
_watch_bound_exchange_dir = ""
_watch_bound_exchange_at = 0.0
_exchange_refresh_inflight = False
_watch_pending_pull_host = ""
_watch_pending_pull_ts = 0
_watch_answered_pull_ts = 0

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
        streamed_meshes = [
            obj
            for obj in bpy.data.objects
            if getattr(obj, "type", None) == "MESH" and bool(obj.get("spz_mesh_stream"))
        ]
        if not streamed_meshes:
            if _stream_skip_next_ready_fbx:
                deferred.append((ok, fbx_path, detail))
            else:
                print("SPZ GO: texture completion discarded because streamed geometry failed.")
            continue
        # Target the streamed objects, not the current selection: SPZ finishes writing textures
        # seconds after geometry lands, and any click in between used to send the maps nowhere.
        _auto_apply_exchange_texture_after_import(fbx_path, streamed_meshes)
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
        created_meshes = [o for o in created if getattr(o, "type", None) == "MESH"]
        _auto_apply_exchange_texture_after_import(path, created_meshes or None)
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
        info = spz_http.get_project_info(base_url, timeout_s=_PROJECT_INFO_TIMEOUT_S)
        pending_host = ""
        pending_ts = 0
        exdir = ""
        if isinstance(info, dict):
            pending_host = str(info.get("pending_spz_go_pull") or "").strip().lower()
            try:
                pending_ts = int(info.get("pending_spz_go_pull_ts") or 0)
            except (TypeError, ValueError):
                pending_ts = 0
            if info.get("data_dir_available") and info.get("data_dir"):
                exdir = spz_http.exchange_dir_within_data_dir(info["data_dir"], subdir) or ""
        return {"exdir": exdir, "pending_host": pending_host, "pending_ts": pending_ts}

    def _done(res, err):
        global _watch_cached_exchange_dir, _watch_cached_exchange_at, _watch_http_fail_until
        global _exchange_refresh_inflight, _watch_last_resolve_error
        global _watch_pending_pull_host, _watch_pending_pull_ts
        _exchange_refresh_inflight = False
        if err is not None or not isinstance(res, dict):
            _watch_last_resolve_error = str(err) if err is not None else "SPZ reported no data_dir"
            _watch_http_fail_until = time.time() + _HTTP_RESOLVE_FAIL_BACKOFF_S
            return
        _watch_pending_pull_host = res.get("pending_host") or ""
        try:
            _watch_pending_pull_ts = int(res.get("pending_ts") or 0)
        except (TypeError, ValueError):
            _watch_pending_pull_ts = 0
        exdir = res.get("exdir") or ""
        if exdir:
            _watch_cached_exchange_dir = exdir
            _watch_cached_exchange_at = time.time()
            _watch_http_fail_until = 0.0
            _watch_last_resolve_error = ""
        else:
            # HTTP answered; folder not ready yet. Retry soon instead of a 15s backoff.
            _watch_http_fail_until = 0.0
            _watch_last_resolve_error = "SPZ reported no data_dir"

    _submit_http(_fetch, _done)
    return _watch_cached_exchange_dir or ""


_OPERATOR_PROBE_TIMEOUT_S = 3.0


def _probe_exchange_dir_now(timeout_s: float = _OPERATOR_PROBE_TIMEOUT_S):
    """(exchange_dir, reason). One bounded synchronous handshake with SPZ for an operator click.

    The background refresh can be in its failure backoff, or still in flight, right after enable,
    so a click there used to fail even while SPZ was up. This bypasses the backoff, waits at most
    timeout_s (keeps Blender's UI responsive), and returns the concrete reason when it fails.
    """
    global _watch_cached_exchange_dir, _watch_cached_exchange_at, _watch_http_fail_until
    global _watch_last_resolve_error
    try:
        p = prefs()
    except Exception as e:
        return None, f"add-on preferences unavailable: {e}"
    try:
        info = spz_http.request_json(p.base_url, "GET", "/api/v1/project/info", timeout_s=timeout_s)
    except Exception as e:
        return None, f"SPZ not reachable at {p.base_url}: {e}"
    if not isinstance(info, dict) or not info.get("data_dir_available") or not info.get("data_dir"):
        return None, "SPZ answered but reported no data_dir"
    exdir = spz_http.exchange_dir_within_data_dir(info["data_dir"], p.exchange_subdir)
    if not exdir:
        return None, "SPZ data_dir does not allow the exchange subfolder"
    _watch_cached_exchange_dir = exdir
    _watch_cached_exchange_at = time.time()
    _watch_http_fail_until = 0.0
    _watch_last_resolve_error = ""
    return exdir, ""


def _exchange_dir_for_operator():
    """(exchange_dir, error). Cached folder first; on a cold or failed cache, one bounded live probe.

    Do not kick the background refresh here: that used to start a long GET /project/info and leave
    the watcher inflight, so SPZ Import's pull marker sat unread.
    """
    d = _watch_cached_exchange_dir or ""
    if d:
        return d, ""
    d, why = _probe_exchange_dir_now()
    if d:
        return d, ""
    detail = why or _watch_last_resolve_error or "unknown reason"
    return None, (
        f"SPZ GO could not read the project folder from StableProjectorz ({detail}). "
        "Make sure StableProjectorz is running with HTTP on the add-on base_url, then try again."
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
    # Read the SPZ-side ts before the marker is deleted: on new SPZ builds it matches
    # pending_spz_go_pull_ts, so answering here must also mark that pull answered — otherwise
    # the HTTP fallback pushes the same model a second time on the next watcher tick.
    marker_ts = _pull_request_marker_ts(req)
    # Import means "send the current selection". An empty selection used to export the whole
    # scene. Leave the marker so the next timer tick can push once a mesh is selected.
    # The timer's own context often has no area, so selected_objects is empty even while the
    # 3D View has the mesh the user is looking at. Read that view.
    global _pull_wait_log_at, _watch_answered_pull_ts
    override = _view3d_override_kwargs()
    if override is None:
        now = time.time()
        if now - _pull_wait_log_at > 5.0:
            _pull_wait_log_at = now
            print("SPZ GO: pull request waiting - no 3D View")
        return False
    try:
        with bpy.context.temp_override(**override):
            selected = _mesh_targets_from_context(bpy.context)
            if not selected:
                now = time.time()
                if now - _pull_wait_log_at > 5.0:
                    _pull_wait_log_at = now
                    print("SPZ GO: pull request waiting - no mesh selected (select a mesh in the 3D View)")
                return False
            prev_mode = getattr(bpy.context, "mode", "OBJECT")
            if prev_mode != "OBJECT":
                try:
                    bpy.ops.object.mode_set(mode="OBJECT")
                except Exception as e:
                    print("SPZ GO: pull request waiting - could not leave", prev_mode, e)
                    return False
            try:
                bpy.ops.object.select_all(action="DESELECT")
                for obj in selected:
                    obj.select_set(True)
                bpy.context.view_layer.objects.active = selected[0]
            except Exception as e:
                print("SPZ GO: pull request waiting - could not select mesh:", e)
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
    if ok and marker_ts:
        _watch_answered_pull_ts = marker_ts
    return ok


def _push_live_mesh_to_spz() -> bool:
    """Export the 3D View mesh to SPZ. Used when GET /project/info says Import is waiting."""
    global _pull_wait_log_at
    override = _view3d_override_kwargs()
    if override is None:
        now = time.time()
        if now - _pull_wait_log_at > 5.0:
            _pull_wait_log_at = now
            print("SPZ GO: HTTP pull waiting - no 3D View")
        return False
    try:
        with bpy.context.temp_override(**override):
            selected = _mesh_targets_from_context(bpy.context)
            if not selected:
                now = time.time()
                if now - _pull_wait_log_at > 5.0:
                    _pull_wait_log_at = now
                    print("SPZ GO: HTTP pull waiting - no mesh selected (select a mesh in the 3D View)")
                return False
            prev_mode = getattr(bpy.context, "mode", "OBJECT")
            if prev_mode != "OBJECT":
                try:
                    bpy.ops.object.mode_set(mode="OBJECT")
                except Exception as e:
                    print("SPZ GO: HTTP pull waiting - could not leave", prev_mode, e)
                    return False
            try:
                bpy.ops.object.select_all(action="DESELECT")
                for obj in selected:
                    obj.select_set(True)
                bpy.context.view_layer.objects.active = selected[0]
            except Exception as e:
                print("SPZ GO: HTTP pull waiting - could not select mesh:", e)
                return False
            try:
                ok, msg = _push_selection_to_spz(bpy.context)
            except Exception as e:
                print("SPZ GO: HTTP pull push failed:", e)
                return False
            finally:
                if prev_mode != "OBJECT":
                    restore = "EDIT" if prev_mode == "EDIT_MESH" else prev_mode
                    try:
                        bpy.ops.object.mode_set(mode=restore)
                    except Exception as e:
                        print("SPZ GO: could not restore mode after HTTP pull:", e)
    except Exception as e:
        print("SPZ GO: HTTP pull push failed:", e)
        return False
    print("SPZ GO: HTTP pull ->", "OK" if ok else "FAILED", "-", msg)
    return ok


def _answer_http_pending_pull(exdir: str) -> None:
    """If SPZ Import is waiting (GET /project/info) and the folder marker was missed, push anyway."""
    global _watch_answered_pull_ts
    if (_watch_pending_pull_host or "") != "blender":
        return
    ts = _watch_pending_pull_ts
    if not ts or ts == _watch_answered_pull_ts:
        return
    req = os.path.join(exdir, EXCHANGE_PULL_REQUEST) if exdir else ""
    if req and os.path.isfile(req):
        return
    if _push_live_mesh_to_spz():
        _watch_answered_pull_ts = ts


# A request marker younger than this is a live Import click, not a leftover — even when it
# predates add-on enable. Clicking Import in SPZ and THEN opening/re-enabling Blender used to
# sweep that live request on sight ("stale because it predates enable"), so Import silently did
# nothing. Only markers old enough to be from an abandoned session may be swept.
_PULL_REQUEST_LIVE_AGE_S = 300.0


def _pull_request_is_live(req_path: str) -> bool:
    """True when the marker was written only moments ago (the click the user is waiting on)."""
    try:
        mtime = os.stat(req_path).st_mtime
    except OSError:
        return False
    return (time.time() - mtime) <= _PULL_REQUEST_LIVE_AGE_S


def _pull_request_marker_ts(req_path: str) -> int:
    """The marker's SPZ-side timestamp (matches pending_spz_go_pull_ts on new SPZ builds)."""
    try:
        with open(req_path, "r", encoding="utf-8") as handle:
            data = json.loads(handle.read() or "{}")
        return int(data.get("ts") or 0)
    except (OSError, ValueError, TypeError):
        return 0


def _clear_stale_pull_request(exdir: str) -> None:
    """Drop a leftover request at enable so a stale marker cannot fire an unrequested push.

    Live markers (written moments ago) are kept for the consumer: sweeping them was the
    click-Import-then-open-Blender trap where nothing ever imported.
    """
    if not exdir:
        return
    req = os.path.join(exdir, EXCHANGE_PULL_REQUEST)
    try:
        if os.path.isfile(req) and not _pull_request_is_live(req):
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
        if respond_pull:
            _answer_http_pending_pull(exdir or "")
        return _WATCH_RESOLVE_RETRY_S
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
        if not _consume_spz_pull_request(exdir):
            _answer_http_pending_pull(exdir)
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
        streamed_meshes = [
            obj
            for obj in bpy.data.objects
            if getattr(obj, "type", None) == "MESH" and bool(obj.get("spz_mesh_stream"))
        ]
        if not streamed_meshes:
            return 1.0
        _clear_stream_skip_next_ready_fbx()
        _watch_last_ready_fp = fp
        _auto_apply_exchange_texture_after_import(fbx, streamed_meshes)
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
            chosen = _find_exchange_texture_for_object(fbx, obj) or tex
            _ensure_image_to_principled_basecolor(obj, chosen)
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
        albedo = str(Path(fbx).with_suffix(".png")) if os.path.isfile(str(Path(fbx).with_suffix(".png"))) else ""
        _background_request(
            "import exchange FBX",
            lambda: spz_http.post_import_3d_model(base_url, fbx, host_id="blender", albedo_filepath=albedo or None),
        )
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
        l.prop(p, "include_textures_with_models", text="Send textures with models")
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
