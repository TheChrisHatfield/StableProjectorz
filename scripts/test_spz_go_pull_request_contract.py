"""Contract: SPZ Import (host → SPZ) writes a pull-request marker; the Blender bridge watches for
it, consumes it, and pushes the current selection back over the import endpoint.

Both sides use the same marker filename and neither side loads an arbitrary file, so Import stays
"the host hands SPZ its model" (spz-go-multi-dcc R9) rather than a path load.
"""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
SHIP = ROOT / "Assets" / "StreamingAssets" / "Addons" / "StableProjectorzGO" / "BlenderBridge" / "__init__.py"
EXTERNAL = ROOT / "External" / "Blender_SpzBridge" / "__init__.py"
SECTIONS_CS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "AddonUI_MGR.SpzGoSections.cs"

MARKER = "spz_go_pull_request.json"


class SpzGoPullRequestContractTests(unittest.TestCase):
	def test_ship_and_external_bridge_are_synced(self):
		self.assertTrue(SHIP.is_file(), f"missing ship bridge: {SHIP}")
		self.assertTrue(EXTERNAL.is_file(), f"missing External bridge: {EXTERNAL}")
		self.assertEqual(
			SHIP.read_bytes(),
			EXTERNAL.read_bytes(),
			"StreamingAssets BlenderBridge/__init__.py must match External/Blender_SpzBridge/__init__.py",
		)

	def test_blender_bridge_watches_and_consumes_pull_request(self):
		src = SHIP.read_text(encoding="utf-8")
		self.assertIn(f'EXCHANGE_PULL_REQUEST = "{MARKER}"', src)
		self.assertIn("respond_to_spz_pull", src)
		self.assertIn("def _consume_spz_pull_request", src)
		self.assertIn("_consume_spz_pull_request(exdir)", src)
		self.assertIn("def _push_selection_to_spz", src)
		# The request must be consumed inside the persistent watch timer, not only on manual Export.
		idx_timer = src.find("def _exchange_watch_timer")
		idx_consume_call = src.find("_consume_spz_pull_request(exdir)")
		self.assertGreater(idx_timer, 0)
		self.assertGreater(idx_consume_call, idx_timer)
		# Watcher handshake must not sit on the 120s REST timeout or an 8s empty-folder poll,
		# or SPZ Import's marker is written and Blender never reads it.
		self.assertIn("timeout_s=_PROJECT_INFO_TIMEOUT_S", src)
		self.assertIn("return _WATCH_RESOLVE_RETRY_S", src)
		self.assertIn("def _mesh_targets_from_context", src)
		self.assertIn("def _ops_export_scene_fbx", src)
		self.assertIn("pending_spz_go_pull", src)
		self.assertIn("def _answer_http_pending_pull", src)

	def test_pull_waits_for_a_selected_mesh_and_ignores_other_hosts(self):
		src = SHIP.read_text(encoding="utf-8")
		body_start = src.find("def _consume_spz_pull_request")
		body_end = src.find("def _clear_stale_pull_request")
		body = src[body_start:body_end]
		self.assertIn("pull_request_targets_host", body)
		idx_wait = body.find("no mesh selected")
		idx_remove = body.find("os.remove(req)")
		self.assertGreater(idx_wait, 0)
		self.assertLess(idx_wait, idx_remove, "must not delete the marker before a mesh is selected")

	def test_pull_request_deletes_marker_before_push(self):
		"""Delete-then-push so a repeat Import press writes a fresh marker and retries."""
		src = SHIP.read_text(encoding="utf-8")
		body_start = src.find("def _consume_spz_pull_request")
		body_end = src.find("def _clear_stale_pull_request")
		self.assertGreater(body_start, 0)
		self.assertGreater(body_end, body_start)
		body = src[body_start:body_end]
		idx_remove = body.find("os.remove(req)")
		idx_push = body.find("_push_selection_to_spz(")
		self.assertGreater(idx_remove, 0, "must remove the marker")
		self.assertGreater(idx_push, idx_remove, "must push after removing the marker")

	def test_unregister_stops_the_import_waiter(self):
		src = EXTERNAL.read_text(encoding="utf-8")
		body_start = src.find("def unregister(")
		self.assertGreater(body_start, 0)
		body = src[body_start:body_start + 900]
		self.assertIn("_go_import_timer", body)
		self.assertIn("_go_timer_state = None", body)
		self.assertLess(body.find("_go_import_timer"), body.find("stop_listener"),
		                "import waiter must be stopped before the listener thread is joined")

	def test_stale_marker_cleared_at_enable(self):
		src = SHIP.read_text(encoding="utf-8")
		self.assertIn("def _clear_stale_pull_request", src)
		self.assertIn("_clear_stale_pull_request(exdir)", src)
		# Cleared as part of seeding so enable never fires an unrequested push.
		idx_seed = src.find("def _seed_watch_fingerprint")
		# Search from the seed function: the watcher timer also calls this helper earlier in the file.
		idx_clear = src.find("_clear_stale_pull_request(exdir)", idx_seed)
		self.assertGreater(idx_seed, 0)
		self.assertGreater(idx_clear, idx_seed)

	def test_manual_export_and_pull_share_push_helper(self):
		"""Manual Export and the pull request must write the same file / hit the same endpoint."""
		src = SHIP.read_text(encoding="utf-8")
		go_export = src.find("class SPZ_OT_go_export")
		self.assertGreater(go_export, 0)
		tail = src[go_export:go_export + 800]
		self.assertIn("_push_selection_to_spz(context)", tail)

	def test_spz_side_writes_marker_and_reports_requested(self):
		cs = SECTIONS_CS.read_text(encoding="utf-8")
		self.assertIn(f'SpzGoPullRequestFileName = "{MARKER}"', cs)
		self.assertIn("void SpzGoRequestImportFromHost", cs)
		# SPZ writes the marker into the host exchange folder; it does not import a file itself.
		self.assertIn("SpzGoPullRequestFileName", cs)
		self.assertIn("Waiting for ", cs)
		self.assertIn("CoSpzGoWaitForHostPull", cs)
		self.assertIn("pending_spz_go_pull", Path(ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "Addon_HttpServer.cs").read_text(encoding="utf-8"))
		self.assertNotIn("do_import_from_path", cs)


if __name__ == "__main__":
	unittest.main()
