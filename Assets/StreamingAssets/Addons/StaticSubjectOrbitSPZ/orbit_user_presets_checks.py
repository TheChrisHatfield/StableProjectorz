"""Checks for the Multi View Z named-preset store."""

from __future__ import annotations

import json
import os
import tempfile
import unittest

import orbit_user_presets as store


class OrbitUserPresetChecks(unittest.TestCase):
	def setUp(self):
		self._dir = tempfile.TemporaryDirectory()
		self.path = os.path.join(self._dir.name, "user_presets.json")
		self.db = store.UserPresetStore(self.path)

	def tearDown(self):
		self._dir.cleanup()

	def _sample(self, name="Close face"):
		return {
			"name": name,
			"modules": ["front", "right", "back", "left"],
			"layout": "cardinal",
			"heading": 15.0,
			"fov": 32.5,
			"custom_prior": {
				"aim": [0.1, 1.2, -0.3],
				"distance": 2.5,
				"fov": 32.5,
				"yaw": 10.0,
				"pitch": 5.0,
			},
			"auto_blend": False,
		}

	def test_sanitize_rejects_none_and_paths(self):
		self.assertEqual(store.sanitize_name("  (none)  "), "")
		self.assertEqual(store.sanitize_name("a/b\\c:d"), "abcd")
		self.assertEqual(store.sanitize_name("  Face   three  "), "Face three")

	def test_upsert_roundtrip_and_overwrite(self):
		self.assertIsNone(self.db.upsert(self._sample()))
		got = self.db.get("close face")
		self.assertIsNotNone(got)
		self.assertEqual(got["modules"], ["front", "right", "back", "left"])
		self.assertEqual(got["custom_prior"]["aim"], [0.1, 1.2, -0.3])
		self.assertFalse(got["auto_blend"])
		again = self._sample()
		again["fov"] = 40.0
		self.assertIsNone(self.db.upsert(again))
		self.assertEqual(len(self.db.names()), 1)
		self.assertEqual(self.db.get("Close face")["fov"], 40.0)

	def test_empty_name_is_refused(self):
		bad = self._sample("  ")
		self.assertEqual(self.db.upsert(bad), "name and camera list are required")

	def test_delete_one_and_all(self):
		self.db.upsert(self._sample("A"))
		self.db.upsert(self._sample("B"))
		self.assertIsNone(self.db.delete("A"))
		self.assertEqual(self.db.names(), ["B"])
		self.assertIsNone(self.db.delete_all())
		self.assertEqual(self.db.names(), [])
		self.assertEqual(self.db.all(), [])

	def test_corrupt_file_is_quarantined_on_write(self):
		with open(self.path, "w", encoding="utf-8") as f:
			f.write("{not json")
		self.assertEqual(self.db.names(), [])
		self.assertIsNone(self.db.upsert(self._sample()))
		self.assertTrue(os.path.isfile(self.path + ".bad"))
		self.assertEqual(self.db.names(), ["Close face"])

	def test_non_list_presets_is_quarantined_on_write(self):
		with open(self.path, "w", encoding="utf-8") as f:
			f.write('{"version": 1, "presets": {"Close face": {}}}')
		self.assertEqual(self.db.names(), [])
		self.assertIsNone(self.db.upsert(self._sample()))
		self.assertTrue(os.path.isfile(self.path + ".bad"))
		self.assertEqual(self.db.names(), ["Close face"])

	def test_second_quarantine_does_not_clobber_existing_bad(self):
		with open(self.path + ".bad", "w", encoding="utf-8") as f:
			f.write("keep-me")
		with open(self.path, "w", encoding="utf-8") as f:
			f.write("{not json")
		self.assertIsNone(self.db.upsert(self._sample()))
		with open(self.path + ".bad", "r", encoding="utf-8") as f:
			self.assertEqual(f.read(), "keep-me")
		self.assertTrue(os.path.isfile(self.path + ".bad.1"))
		self.assertEqual(self.db.names(), ["Close face"])

	def test_overwrite_does_not_drop_hand_edited_overflow(self):
		rows = [self._sample(f"P{i}") for i in range(50)]
		with open(self.path, "w", encoding="utf-8") as f:
			json.dump({"version": 1, "presets": rows}, f)
		self.assertEqual(len(self.db.all()), 50)
		self.assertEqual(len(self.db.names()), 48)
		rec = self._sample("P0")
		rec["fov"] = 12.0
		self.assertIsNone(self.db.upsert(rec))
		self.assertEqual(len(self.db.all()), 50)
		self.assertEqual(self.db.get("P0")["fov"], 12.0)
		self.assertEqual(self.db.upsert(self._sample("P50")), "already 48 saved presets")

	def test_string_false_blend_and_zero_heading(self):
		rec = self._sample()
		rec["heading"] = 0
		rec["auto_blend"] = "false"
		self.assertIsNone(self.db.upsert(rec))
		got = self.db.get("Close face")
		self.assertEqual(got["heading"], 0.0)
		self.assertFalse(got["auto_blend"])


if __name__ == "__main__":
	unittest.main()
