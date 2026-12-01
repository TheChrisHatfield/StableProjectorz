"""Write the two-cube GO-export fixture used by EditMode import tests."""
from __future__ import annotations

import math
import os
import sys

import bpy
from mathutils import Euler, Vector

_FIXTURE_DIR = os.path.join(
    os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
    "scripts", "fixtures",
)
OUT = os.path.join(_FIXTURE_DIR, "blender_two_object_axis.fbx")
OUT_MESH_ONLY = os.path.join(_FIXTURE_DIR, "blender_two_object_axis_mesh_only.fbx")


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def main():
    clear_scene()
    bpy.ops.mesh.primitive_cube_add(size=0.2, location=(0.0, 0.0, 0.0))
    a = bpy.context.active_object
    a.name = "A"
    bpy.ops.mesh.primitive_cube_add(size=0.2, location=(2.0, 0.0, 0.0))
    b = bpy.context.active_object
    b.name = "B"
    b.rotation_euler = Euler((0.0, 0.0, math.radians(90.0)), "XYZ")
    bpy.context.view_layer.update()

    export_root = bpy.data.objects.new("SPZ_MultiSelectRoot", None)
    bpy.context.scene.collection.objects.link(export_root)
    bpy.ops.object.select_all(action="DESELECT")
    for target in (a, b):
        world = target.matrix_world.copy()
        target.parent = export_root
        target.matrix_world = world
        target.select_set(True)
    export_root.select_set(True)
    bpy.context.view_layer.objects.active = export_root
    bpy.context.view_layer.update()

    os.makedirs(_FIXTURE_DIR, exist_ok=True)
    kwargs = dict(
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_space_transform=True,
        bake_space_transform=False,
        use_selection=True,
        path_mode="AUTO",
        object_types={"EMPTY", "MESH"},
    )
    ret = bpy.ops.export_scene.fbx(filepath=OUT, **kwargs)
    print("FIXTURE", ret, OUT, "bytes", os.path.getsize(OUT), flush=True)
    print("B world +X", list(b.matrix_world.to_3x3() @ Vector((1, 0, 0))), flush=True)

    kwargs_mesh = dict(kwargs)
    kwargs_mesh["object_types"] = {"MESH"}
    ret2 = bpy.ops.export_scene.fbx(filepath=OUT_MESH_ONLY, **kwargs_mesh)
    print("FIXTURE_MESH_ONLY", ret2, OUT_MESH_ONLY, "bytes", os.path.getsize(OUT_MESH_ONLY), flush=True)


if __name__ == "__main__":
    main()
    sys.exit(0)
