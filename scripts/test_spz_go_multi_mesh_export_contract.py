"""Contract: Blender → SPZ export writes EVERY selected mesh into the exchange FBX.

Before this, _export_fbx_for_spz exported only the active object, so a multi-select
Import/Export silently dropped all but one mesh. SPZ's loader already builds one child
per mesh node, so a multi-mesh FBX is the only thing needed for multi-object import.
"""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
SHIP = ROOT / "Assets" / "StreamingAssets" / "Addons" / "StableProjectorzGO" / "BlenderBridge" / "__init__.py"
EXTERNAL = ROOT / "External" / "Blender_SpzBridge" / "__init__.py"


def _export_body(src: str) -> str:
    start = src.index("def _export_fbx_for_spz(")
    end = src.index("def _push_selection_to_spz(")
    return src[start:end]


class SpzGoMultiMeshExportContract(unittest.TestCase):
    def test_ship_and_external_bridge_are_synced(self):
        self.assertEqual(SHIP.read_bytes(), EXTERNAL.read_bytes())

    def test_export_collects_every_selected_mesh(self):
        body = _export_body(EXTERNAL.read_text(encoding="utf-8"))
        self.assertIn('getattr(o, "type", None) == "MESH"', body)
        self.assertIn("for o in context.selected_objects", body)
        # The old single-object path must be gone.
        self.assertNotIn("target = act", body)
        self.assertNotIn("[target])", body)

    def test_export_always_includes_empty_so_parent_root_is_written(self):
        body = _export_body(EXTERNAL.read_text(encoding="utf-8"))
        self.assertIn('object_types={"EMPTY", "MESH", "ARMATURE", "OTHER"}', body)

    def test_every_target_is_selected_before_fbx_write(self):
        body = _export_body(EXTERNAL.read_text(encoding="utf-8"))
        idx_loop = body.index("for target in targets:")
        idx_select = body.index("target.select_set(True)", idx_loop)
        idx_write = body.index("_ops_export_scene_fbx(use_selection=True", idx_select)
        self.assertLess(idx_loop, idx_select)
        self.assertLess(idx_select, idx_write)

    def test_parents_restored_for_all_lifted_targets(self):
        body = _export_body(EXTERNAL.read_text(encoding="utf-8"))
        self.assertIn("lifted.append", body)
        self.assertIn("for target, parent, world in reversed(lifted):", body)

    def test_albedo_written_from_all_targets(self):
        body = _export_body(EXTERNAL.read_text(encoding="utf-8"))
        self.assertIn("_write_exchange_albedo_beside_fbx(filepath, targets)", body)

    def test_write_albedo_emits_per_object_sidecar(self):
        src = EXTERNAL.read_text(encoding="utf-8")
        self.assertIn("_exchange_object_albedo_name", src)
        self.assertIn("_iter_mesh_images([obj])", src)
        self.assertIn("_find_exchange_texture_for_object", src)


if __name__ == "__main__":
    unittest.main()
