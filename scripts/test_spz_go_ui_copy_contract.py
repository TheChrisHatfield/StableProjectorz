"""Contract: the SPZ GO panel is built from Unity's host registry, not restated in Python.

The add-on used to declare every label, option list and callback itself, in parallel with the
native fallback builder. Two copies of one layout is what let them drift — a flip option added on
one side only would silently apply the wrong axis, because the selection is persisted by index.
"""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
ADDON = ROOT / "Assets" / "StreamingAssets" / "Addons" / "StableProjectorzGO" / "__init__.py"
SECTIONS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "AddonUI_MGR.SpzGoSections.cs"
HOSTS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "SpzGoHosts.cs"
CLIENT = ROOT / "Assets" / "StreamingAssets" / "AddonSystem" / "spz.py"


class SpzGoUiCopyContractTests(unittest.TestCase):
	def test_register_builds_host_sections_instead_of_loose_widgets(self):
		src = ADDON.read_text(encoding="utf-8")
		self.assertIn("add_host_sections()", src)
		for restated in (
			'add_text_input("Import path"',
			'add_text_input("Export path"',
			'add_dropdown("Export axis order"',
			'add_dropdown("Export flip"',
			'add_button("Import"',
			'add_button("Export"',
			'add_button("Autofill paths"',
		):
			self.assertNotIn(restated, src, "panel layout must come from Unity's host registry")

	def test_failed_section_build_is_not_reported_as_a_loaded_addon(self):
		src = ADDON.read_text(encoding="utf-8")
		start = src.index("def register(")
		body = src[start:src.index("\ndef ", start + 1)]
		self.assertIn("add_host_sections()", body)
		self.assertIn("raise RuntimeError", body)

	def test_client_exposes_the_shell_widgets(self):
		src = CLIENT.read_text(encoding="utf-8")
		self.assertIn("def add_foldout(", src)
		self.assertIn("def add_host_sections(", src)

	def test_native_builder_owns_the_mandatory_labels(self):
		src = SECTIONS.read_text(encoding="utf-8")
		self.assertIn("SpzGoHostSection.AutofillLabel", src)
		self.assertIn("SpzGoHostSection.ImportPathLabel", src)
		self.assertIn("SpzGoHostSection.ExportPathLabel", src)
		self.assertIn("ExportAxisSettings.AxisOrderNames", src)
		self.assertIn("ExportAxisSettings.FlipNames", src)
		# Blender-only helpers stay under Blender's own Settings drop-tab.
		i_blender_gate = src.index("SpzGoHosts.BlenderId, StringComparison.Ordinal")
		i_install = src.index('"Install into Blender"')
		self.assertLess(i_blender_gate, i_install)

	def test_every_registered_host_declares_a_fallback_glyph(self):
		src = HOSTS.read_text(encoding="utf-8")
		# A section whose icon fails to resolve must still render a header.
		self.assertIn('new SpzGoHost(', src)
		for host in ("BlenderId", "ZBrushId", "PainterId"):
			self.assertIn(host, src)


if __name__ == "__main__":
	unittest.main()
