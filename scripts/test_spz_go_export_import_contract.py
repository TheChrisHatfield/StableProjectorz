"""Contract: Blender Export to SPZ must not finish when Unity import fails."""
from pathlib import Path
import importlib.util
import os
import re
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
BRIDGE = ROOT / "External" / "Blender_SpzBridge" / "__init__.py"


class SpzGoExportImportContractTests(unittest.TestCase):
	def test_go_export_cancels_when_spz_import_fails(self):
		"""go_export delegates to the shared push helper (same file / endpoint as the SPZ pull request);
		a failed SPZ import must not read as a finished export."""
		src = BRIDGE.read_text(encoding="utf-8")
		# go_export now routes through _push_selection_to_spz, shared with the SPZ-driven pull request.
		m = re.search(
			r'bl_idname = "spz\.go_export".*?def execute\(self, context\):(.*?)(?=\nclass |\ndef )',
			src,
			re.S,
		)
		self.assertIsNotNone(m, "spz.go_export execute body not found")
		body = m.group(1)
		self.assertIn("_push_selection_to_spz(context)", body)
		self.assertIn('return {"CANCELLED"}', body)

		# The push helper carries the real import + honest failure branches.
		h = re.search(r'def _push_selection_to_spz\(context\)(.*?)(?=\n# --- |\ndef _go_import_timer|\nclass )', src, re.S)
		self.assertIsNotNone(h, "_push_selection_to_spz body not found")
		helper = h.group(1)
		self.assertIn("post_import_3d_model", helper)
		# Success only on ok; a written-but-not-imported file is an honest failure, not FINISHED.
		self.assertRegex(
			helper,
			re.compile(r'if ok:.*?return True.*?return False.*?File written; SPZ import failed', re.S),
		)


	def test_exchange_subdir_cannot_escape_data_dir(self):
		http_path = ROOT / "External" / "Blender_SpzBridge" / "spz_http.py"
		spec = importlib.util.spec_from_file_location("spz_http_blender_paths", http_path)
		mod = importlib.util.module_from_spec(spec)
		spec.loader.exec_module(mod)
		with tempfile.TemporaryDirectory() as td:
			inside = mod.exchange_dir_within_data_dir(td, "StableProjectorzGO_exchange")
			self.assertTrue(os.path.normcase(inside).startswith(os.path.normcase(os.path.abspath(td))))
			self.assertIsNone(mod.exchange_dir_within_data_dir(td, os.path.join("..", "outside")))
			self.assertIsNone(mod.exchange_dir_within_data_dir(td, os.path.abspath(td)))
			self.assertIsNone(mod.exchange_dir_within_data_dir("", "exchange"))


if __name__ == "__main__":
	unittest.main()
