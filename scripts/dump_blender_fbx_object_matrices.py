"""Dump the matrices Blender's FBX exporter actually writes for a two-mesh parent-empty scene.

Mirrors StableProjectorzGO _export_fbx_for_spz parenting + kwargs.
Run: blender --background --python scripts/dump_blender_fbx_object_matrices.py
"""
from __future__ import annotations

import math
import os
import sys
import tempfile

import bpy
from mathutils import Euler, Matrix, Vector


def log(*a):
    print("DUMP:", *a, flush=True)


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def make_cube(name, location, rot_z_deg):
    bpy.ops.mesh.primitive_cube_add(size=0.2, location=location)
    ob = bpy.context.active_object
    ob.name = name
    ob.rotation_euler = Euler((0.0, 0.0, math.radians(rot_z_deg)), "XYZ")
    bpy.context.view_layer.update()
    return ob


def dump_tx(label, loc, rot, scale, matrix):
    log(label, "loc", tuple(round(x, 6) for x in loc))
    log(label, "rot_euler_deg", tuple(round(math.degrees(x), 4) for x in rot))
    log(label, "scale", tuple(round(x, 6) for x in scale))
    log(label, "matrix_row0", tuple(round(x, 6) for x in matrix[0]))
    log(label, "matrix_row1", tuple(round(x, 6) for x in matrix[1]))
    log(label, "matrix_row2", tuple(round(x, 6) for x in matrix[2]))
    log(label, "matrix_row3", tuple(round(x, 6) for x in matrix[3]))


def main():
    clear_scene()
    a = make_cube("A", (0.0, 0.0, 0.0), 0.0)
    b = make_cube("B", (2.0, 0.0, 0.0), 90.0)
    log("blender A world", [round(x, 6) for x in a.matrix_world.translation])
    log("blender B world", [round(x, 6) for x in b.matrix_world.translation])
    log("blender B world +X", [round(x, 6) for x in (b.matrix_world.to_3x3() @ Vector((1, 0, 0)))])

    targets = [a, b]
    lifted = []
    export_root = bpy.data.objects.new("SPZ_MultiSelectRoot", None)
    bpy.context.scene.collection.objects.link(export_root)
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
        log(target.name, "after parent local", [round(x, 6) for x in target.matrix_local.translation])
        log(target.name, "after parent world", [round(x, 6) for x in target.matrix_world.translation])
    export_root.select_set(True)
    bpy.context.view_layer.objects.active = export_root
    bpy.context.view_layer.update()

    from io_scene_fbx.fbx_utils import ObjectWrapper

    recorded = []
    orig = ObjectWrapper.fbx_object_matrix

    def wrapped(self, scene_data, rest=False, local_space=False, global_space=False):
        m = orig(self, scene_data, rest=rest, local_space=local_space, global_space=global_space)
        try:
            is_global = (not local_space and
                         (global_space or not (self._tag in {'DP', 'BO'} or self.has_valid_parent(scene_data.objects))))
            recorded.append({
                "name": getattr(self, "name", str(self)),
                "type": getattr(self.bdata, "type", "?"),
                "local_space": local_space,
                "global_space": global_space,
                "is_global": is_global,
                "has_valid_parent": self.has_valid_parent(scene_data.objects),
                "use_bake": self.use_bake_space_transform(scene_data),
                "matrix": m.copy(),
            })
        except Exception as e:
            recorded.append({"name": "ERR", "err": str(e)})
        return m

    ObjectWrapper.fbx_object_matrix = wrapped

    fd, path = tempfile.mkstemp(suffix=".fbx")
    os.close(fd)
    kwargs = dict(
        filepath=path,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_space_transform=True,
        bake_space_transform=False,
        use_selection=True,
        object_types={"EMPTY", "MESH"},
        path_mode="AUTO",
    )
    try:
        ret = bpy.ops.export_scene.fbx(**kwargs)
        log("export ret", ret, "path", path, "size", os.path.getsize(path))
    finally:
        ObjectWrapper.fbx_object_matrix = orig

    seen = set()
    for rec in recorded:
        key = (rec.get("name"), rec.get("local_space"), rec.get("global_space"), rec.get("is_global"))
        if key in seen:
            continue
        seen.add(key)
        if "err" in rec:
            log("WRAP ERR", rec["err"])
            continue
        m = rec["matrix"]
        loc, rot, sca = m.decompose()
        log("---", rec["name"], "type", rec["type"],
            "is_global", rec["is_global"],
            "has_valid_parent", rec["has_valid_parent"],
            "use_bake", rec["use_bake"],
            "local_space", rec["local_space"])
        dump_tx(rec["name"], loc, rot, sca, m)

    # Restore
    for target, parent, world in reversed(lifted):
        target.parent = parent
        target.matrix_world = world
    bpy.data.objects.remove(export_root, do_unlink=True)

    try:
        os.remove(path)
    except OSError:
        pass
    log("done")


if __name__ == "__main__":
    main()
    sys.exit(0)
