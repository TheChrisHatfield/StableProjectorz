"""
Headless checks for the SPZ GO Blender bridge. Run inside Blender (4.x or 5.x):

  blender -b --factory-startup --python External/Blender_SpzBridge/tests/test_bridge_blender.py

Exit code 0 means every check passed. The bridge is copied into a temp add-on package first,
because its modules use relative imports and must load as a package.
"""

import importlib
import os
import shutil
import sys
import tempfile
import time
import tomllib

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
BRIDGE = os.path.dirname(HERE)
FAILS = []


def check(name, cond, detail=""):
    print(("PASS " if cond else "FAIL ") + name + ((" — " + str(detail)) if detail and not cond else ""))
    if not cond:
        FAILS.append(name)


def load_bridge():
    tmp = tempfile.mkdtemp(prefix="spz_go_test_")
    pkg = os.path.join(tmp, "spz_blender_bridge")
    shutil.copytree(BRIDGE, pkg, ignore=shutil.ignore_patterns("__pycache__", "tests"))
    sys.path.insert(0, tmp)
    return importlib.import_module("spz_blender_bridge"), tmp


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mesh_object(name, mesh_name=None):
    obj = bpy.data.objects.new(name, bpy.data.meshes.new(mesh_name or name))
    bpy.context.collection.objects.link(obj)
    return obj


def write_png(path, rgb):
    im = bpy.data.images.new("spz_test_write", 2, 2, alpha=False)
    im.pixels = [c for _ in range(4) for c in (rgb[0], rgb[1], rgb[2], 1.0)]
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def main():
    # --- manifest -------------------------------------------------------------------
    with open(os.path.join(BRIDGE, "blender_manifest.toml"), "rb") as f:
        manifest = tomllib.load(f)
    check("manifest tagline <= 64 chars (Blender 5.x validator limit)",
          len(manifest.get("tagline", "")) <= 64, len(manifest.get("tagline", "")))

    bridge, tmp = load_bridge()
    mesh_stream = importlib.import_module("spz_blender_bridge.mesh_stream")

    # --- 1. replace must never delete a user object that shares a name ---------------
    reset_scene()
    user_cube = mesh_object("Cube")
    incoming = mesh_object("Cube")  # Blender renames this to Cube.001
    owned = bridge._spz_owned_objects([incoming.name])
    check("user 'Cube' is not claimed for replacement", user_cube not in owned,
          [o.name for o in owned])

    # --- 2. stream replace keeps the user's object of the same base name -------------
    reset_scene()
    user_plane = mesh_object("Plane")
    pos = np.array([[0, 0, 0], [1, 0, 0], [0, 1, 0], [1, 1, 0]], dtype=np.float32)
    idx = np.array([0, 1, 2, 2, 1, 3], dtype=np.uint32)
    uv = np.array([[0, 0], [1, 0], [0, 1], [1, 1]], dtype=np.float32)
    mesh_stream._pending.put(mesh_stream.Transfer(
        meshes=[mesh_stream.MeshArrays(name="Plane", positions=pos, indices=idx, uv0=uv)], codec=0))
    created = mesh_stream.materialize_next()
    check("stream materializes one object", bool(created) and len(created) == 1)
    check("user 'Plane' survives stream replace",
          bpy.data.objects.get("Plane") is user_plane, [o.name for o in bpy.data.objects])
    check("streamed object is marked for future replacement",
          bool(created) and created[0].get("spz_mesh_stream") is True)

    # --- 3. re-exported texture must show new pixels --------------------------------
    reset_scene()
    tex_path = os.path.join(tmp, "from_spz.png")
    write_png(tex_path, (1.0, 0.0, 0.0))
    target = mesh_object("Target")
    target.data.uv_layers.new(name="UVMap")
    bridge._ensure_image_to_principled_basecolor(target, tex_path)
    write_png(tex_path, (0.0, 0.0, 1.0))
    bridge._ensure_image_to_principled_basecolor(target, tex_path)
    image_node = next(n for n in target.active_material.node_tree.nodes if n.type == "TEX_IMAGE")
    px = tuple(round(v, 2) for v in image_node.image.pixels[0:3])
    check("re-exported texture is reloaded (blue, not stale red)", px == (0.0, 0.0, 1.0), px)

    # --- 4. user's own material is copied, not rewired ------------------------------
    reset_scene()
    user_mat = bpy.data.materials.new("UserMat")
    user_mat.use_nodes = True
    base_links_before = len(user_mat.node_tree.links)
    shared_a = mesh_object("A")
    shared_b = mesh_object("B")
    shared_a.data.materials.append(user_mat)
    shared_b.data.materials.append(user_mat)
    shared_a.data.uv_layers.new(name="UVMap")
    bridge._ensure_image_to_principled_basecolor(shared_a, tex_path)
    check("object gets an SPZ copy of the material", shared_a.active_material is not user_mat)
    check("SPZ copy is marked", bool(shared_a.active_material.get(bridge._SPZ_MATERIAL_MARKER)))
    check("user material is untouched (links unchanged)",
          len(user_mat.node_tree.links) == base_links_before)
    check("other object keeps the user's material", shared_b.active_material is user_mat)
    bridge._ensure_image_to_principled_basecolor(shared_a, tex_path)
    check("re-apply reuses the SPZ copy (no new copies)",
          len([m for m in bpy.data.materials if m.get(bridge._SPZ_MATERIAL_MARKER)]) == 1)

    # --- 5. HTTP hand-off runs off the main thread and calls back on the main thread ---
    got = {}

    def _slow():
        time.sleep(0.05)
        return {"success": True}

    def _done(res, exc):
        got["res"] = res
        got["exc"] = exc

    bridge._submit_http(_slow, _done)
    check("request is in flight right after submit", bridge._main_inflight == 1)
    deadline = time.time() + 5.0
    while "res" not in got and time.time() < deadline:
        time.sleep(0.02)
        bridge._main_drain_timer()
    check("callback receives the worker result", got.get("res") == {"success": True}, got)
    check("in-flight counter returns to zero", bridge._main_inflight == 0)
    check("drain timer stops when idle", bridge._main_drain_timer() is None)

    def _boom():
        raise RuntimeError("unreachable")

    got.clear()
    bridge._submit_http(_boom, _done)
    deadline = time.time() + 5.0
    while "exc" not in got and time.time() < deadline:
        time.sleep(0.02)
        bridge._main_drain_timer()
    check("worker exception is delivered to callback", isinstance(got.get("exc"), RuntimeError), got)

    # --- 6. installer: identical files skip without rewriting prefs -------------------
    install = importlib.import_module("spz_blender_bridge.install_into_blender")
    check("installer sees identical installed copy as current",
          install._same_install(BRIDGE, BRIDGE))
    dest = os.path.join(tmp, "copy")
    os.makedirs(dest)
    for name in install.SHIP_FILES:
        shutil.copy2(os.path.join(BRIDGE, name), os.path.join(dest, name))
    with open(os.path.join(dest, "__init__.py"), "a", encoding="utf-8") as f:
        f.write("\n# same-version edit\n")
    check("same-version content change is detected as not current",
          not install._same_install(BRIDGE, dest))

    shutil.rmtree(tmp, ignore_errors=True)
    if FAILS:
        print("FAILED:", len(FAILS), FAILS)
        sys.exit(1)
    print("ALL PASS")


if __name__ == "__main__":
    main()
