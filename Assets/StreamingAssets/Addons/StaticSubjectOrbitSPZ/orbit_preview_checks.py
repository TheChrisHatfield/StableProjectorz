"""Python checks for the Multi View Z camera-layout preview PNG."""

from __future__ import annotations

import os
import struct
import tempfile
import unittest
import zlib

import orbit_preview as preview

_IDENTITY = {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}
_BOUNDS = {"center": {"x": 0.0, "y": 0.0, "z": 0.0}, "size": {"x": 1.0, "y": 2.0, "z": 1.0}}


def _cam(index, x, z, enabled=True):
    return {
        "index": index,
        "was_enabled": enabled,
        "position": {"x": x, "y": 0.0, "z": z},
        "rotation": dict(_IDENTITY),
        "fov": 40.0,
    }


def _decode(png: bytes):
    """Return (width, height, rows) with rows as lists of (r, g, b) tuples."""
    assert png[:8] == b"\x89PNG\r\n\x1a\n"
    pos = 8
    idat = b""
    width = height = 0
    while pos < len(png):
        (length,) = struct.unpack(">I", png[pos:pos + 4])
        tag = png[pos + 4:pos + 8]
        data = png[pos + 8:pos + 8 + length]
        if tag == b"IHDR":
            width, height, depth, ctype = struct.unpack(">IIBB", data[:10])
            assert depth == 8 and ctype == 2
        elif tag == b"IDAT":
            idat += data
        pos += 12 + length
    raw = zlib.decompress(idat)
    stride = width * 3
    rows = []
    for y in range(height):
        line = raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)]
        rows.append([tuple(line[x * 3:x * 3 + 3]) for x in range(width)])
    return width, height, rows


class OrbitPreviewChecks(unittest.TestCase):
    def test_empty_scene_still_produces_square_png(self):
        png = preview.render_layout_png({"povs": []}, None)
        w, h, _rows = _decode(png)
        self.assertEqual((w, h), (preview.PREVIEW_PX, preview.PREVIEW_PX))

    def test_enabled_camera_dot_is_green_and_current_is_blue(self):
        snap = {"povs": [_cam(0, 2.0, 0.0), _cam(1, -2.0, 0.0)], "current_index": 1}
        w, h, rows = _decode(preview.render_layout_png(snap, _BOUNDS))
        cx, cy = w / 2.0, h / 2.0
        scale = (w * 0.42) / (2.0 * 1.15)
        # Camera 0 sits at world x=+2 (screen right); camera 1 at x=-2 (screen left).
        # Sample 7px off the dot center: inside the 10px disc, clear of the centered digit.
        right = rows[int(round(cy))][int(round(cx + 2.0 * scale + 7))]
        left = rows[int(round(cy))][int(round(cx - 2.0 * scale - 7))]
        self.assertEqual(right, preview._CAM_ON)
        self.assertEqual(left, preview._CAM_CURRENT)

    def test_disabled_camera_is_not_drawn(self):
        snap = {"povs": [_cam(0, 2.0, 0.0, enabled=False)], "current_index": 0}
        w, h, rows = _decode(preview.render_layout_png(snap, _BOUNDS))
        cx, cy = w / 2.0, h / 2.0
        scale = (w * 0.42) / (2.0 * 1.15)
        self.assertNotIn(rows[int(round(cy))][int(round(cx + 2.0 * scale + 7))], (preview._CAM_ON, preview._CAM_CURRENT))

    def test_malformed_pose_is_skipped_not_fatal(self):
        snap = {"povs": [{"index": 0, "was_enabled": True, "position": None}], "current_index": 0}
        w, _h, _rows = _decode(preview.render_layout_png(snap, _BOUNDS))
        self.assertEqual(w, preview.PREVIEW_PX)

    def test_write_layout_png_writes_file_without_leaving_tmp(self):
        path = os.path.join(tempfile.gettempdir(), "orbit_preview_check.png")
        try:
            self.assertTrue(preview.write_layout_png(path, {"povs": [_cam(0, 1.0, 1.0)]}, _BOUNDS))
            with open(path, "rb") as f:
                self.assertEqual(f.read(8), b"\x89PNG\r\n\x1a\n")
            self.assertFalse(os.path.exists(path + ".tmp"))
        finally:
            for p in (path, path + ".tmp"):
                if os.path.exists(p):
                    os.remove(p)

    def test_non_finite_pose_fails_cleanly(self):
        bad = _cam(0, float("nan"), 0.0)
        path = os.path.join(tempfile.gettempdir(), "orbit_preview_nan.png")
        self.assertFalse(preview.write_layout_png(path, {"povs": [bad]}, _BOUNDS))
        self.assertFalse(os.path.exists(path))


if __name__ == "__main__":
    unittest.main()
