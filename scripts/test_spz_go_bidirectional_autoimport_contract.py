"""Contract: SPZ Export stamps .spz_go_ready; Blender auto-watches + FBX scale/axis lock both ways."""
from pathlib import Path
import importlib.util
import os
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[1]
SHIP = ROOT / "Assets" / "StreamingAssets" / "Addons" / "StableProjectorzGO" / "BlenderBridge" / "__init__.py"
EXTERNAL = ROOT / "External" / "Blender_SpzBridge" / "__init__.py"
SAVE_MGR = ROOT / "Assets" / "_gm" / "Features" / "Save Load Import Export" / "Save_MGR.cs"


class SpzGoBidirectionalAutoimportContractTests(unittest.TestCase):
	def test_ship_and_external_bridge_are_synced(self):
		self.assertTrue(SHIP.is_file(), f"missing ship bridge: {SHIP}")
		self.assertTrue(EXTERNAL.is_file(), f"missing External bridge: {EXTERNAL}")
		self.assertEqual(
			SHIP.read_bytes(),
			EXTERNAL.read_bytes(),
			"StreamingAssets BlenderBridge/__init__.py must match External/Blender_SpzBridge/__init__.py",
		)

	def test_blender_auto_import_watch_and_scale_lock(self):
		src = SHIP.read_text(encoding="utf-8")
		self.assertIn("auto_import_from_spz", src)
		self.assertIn("_exchange_watch_timer", src)
		self.assertIn(".spz_go_ready", src)
		self.assertIn('axis_forward=_FBX_AXIS_FORWARD', src)
		self.assertIn('axis_up=_FBX_AXIS_UP', src)
		self.assertIn('apply_scale_options="FBX_SCALE_ALL"', src)
		self.assertIn("bpy.app.timers.register(_exchange_watch_timer", src)
		self.assertIn("_seed_watch_fingerprint", src)
		self.assertIn("_apply_spz_export_scale_litmus", src)
		self.assertIn("scale_undid_fit", src)

	def test_post_enable_stamp_is_not_treated_as_leftover(self):
		http = ROOT / "External" / "Blender_SpzBridge" / "spz_http.py"
		spec = importlib.util.spec_from_file_location("spz_http_stamp", http)
		mod = importlib.util.module_from_spec(spec)
		spec.loader.exec_module(mod)
		enabled = time.time()
		with tempfile.TemporaryDirectory() as tmp:
			stamp = os.path.join(tmp, "from_spz.spz_go_ready")
			with open(stamp, "w", encoding="utf-8") as handle:
				handle.write("spz_go_ready=1\n")
			os.utime(stamp, (enabled - 60, enabled - 60))
			self.assertTrue(mod.ready_stamp_predates_enable(stamp, enabled))
			os.utime(stamp, (enabled + 2, enabled + 2))
			self.assertFalse(mod.ready_stamp_predates_enable(stamp, enabled + 0))
			self.assertTrue(mod.ready_stamp_predates_enable(os.path.join(tmp, "missing.spz_go_ready"), enabled))
		src = EXTERNAL.read_text(encoding="utf-8")
		seed = src.find("ready_stamp_predates_enable(stamp, _watch_enabled_at)")
		self.assertGreater(seed, 0)
		body = src[seed:src.find("if _watch_last_ready_fp", seed)]
		self.assertIn("return _WATCH_IDLE_S", body)
		self.assertIn("_watch_needs_seed = False", body)
		self.assertIn("_watch_enabled_at = time.time()", src)

	def test_project_switch_rereads_exchange_dir_and_keeps_a_live_stamp(self):
		src = EXTERNAL.read_text(encoding="utf-8")
		self.assertNotIn("_HTTP_RESOLVE_CACHE_S", src)
		self.assertIn("if _exchange_refresh_inflight or now < _watch_http_fail_until:", src)
		self.assertIn("ready_stamp_predates_enable(stamp, switched_from)", src)
		self.assertIn("ready_stamp_predates_enable(req, stale_before)", src)
		self.assertLess(src.find("switched_from = None"), src.find("_consume_spz_pull_request(exdir)"))
		self.assertLess(
			src.find("_consume_spz_pull_request(exdir)"),
			src.find("ready_stamp_predates_enable(stamp, switched_from)"),
		)
		consume = src.find("def _consume_spz_pull_request")
		self.assertGreater(consume, 0)
		body = src[consume:src.find("def _clear_stale_pull_request", consume)]
		self.assertIn("temp_override", body)
		self.assertLess(body.find("_view3d_override_kwargs()"), body.find("no mesh selected"))
		export = src.find("def _export_fbx_for_spz")
		export_body = src[export:src.find("def _push_selection_to_spz", export)]
		self.assertIn("target.matrix_world = world", export_body)
		self.assertIn("bake_space_transform=False", export_body)
		self.assertIn("SPZ_MultiSelectRoot", export_body)

	def test_unity_writes_ready_stamp_after_textures(self):
		src = SAVE_MGR.read_text(encoding="utf-8")
		self.assertIn("TryWriteSpzGoExchangeReadyStamp", src)
		self.assertIn(".spz_go_ready", src)
		self.assertIn("scale_undid_fit=1", src)
		# Stamp only after texture OnComplete, not immediately after mesh write.
		idx_complete = src.find("void OnComplete( bool texturesWritten )")
		idx_stamp = src.find("TryWriteSpzGoExchangeReadyStamp( meshPathForStamp )")
		self.assertGreater(idx_complete, 0)
		self.assertGreater(idx_stamp, idx_complete)

	def test_unity_fbx_export_undoes_fit_for_cube_litmus(self):
		helper = ROOT / "Assets" / "_gm" / "Features" / "3D Models" / "ModelsHandler3D_ImportHelper.cs"
		container = ROOT / "Assets" / "_gm" / "Features" / "3D Models" / "Objs3D_Container.cs"
		h = helper.read_text(encoding="utf-8")
		c = container.read_text(encoding="utf-8")
		self.assertIn("TryBeginFbxExportAuthoringScale", h)
		self.assertIn("EndFbxExportAuthoringScale", h)
		self.assertIn("BlenderDefaultCubeEdgeMeters", c)
		self.assertIn("SpzFitTargetMaxDimension", c)


if __name__ == "__main__":
	unittest.main()
