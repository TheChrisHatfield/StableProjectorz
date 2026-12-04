"""Camera-layout preview PNG for the Multi View Z panel. Pure Python (stdlib only); no Unity calls.

Draws a top-down diagram: the selected mesh footprint in the middle, one numbered dot per
enabled view camera, a tick showing where that camera looks, and the live/current camera
highlighted. The PNG is written to a temp file and shown through the art-icon preview cell.
"""

from __future__ import annotations

import math
import os
import struct
import zlib
from typing import Any, Dict, Iterable, List, Optional

import orbit_pose as pose

PREVIEW_PX = 256

_BG = (38, 38, 38)
_SUBJECT_FILL = (58, 58, 58)
_SUBJECT_EDGE = (110, 110, 110)
_ORIGIN = (150, 150, 150)
_RAY = (60, 96, 74)
_CAM_ON = (47, 111, 78)       # matches the Multi View Z dial green
_CAM_CURRENT = (60, 125, 255)  # matches the Multi View Z dial locked blue
_TICK = (200, 230, 210)
_TEXT = (255, 255, 255)

# 3x5 pixel digits, 1 = ink.
_DIGITS = {
    "0": ["111", "101", "101", "101", "111"],
    "1": ["010", "110", "010", "010", "111"],
    "2": ["111", "001", "111", "100", "111"],
    "3": ["111", "001", "111", "001", "111"],
    "4": ["101", "101", "111", "001", "001"],
    "5": ["111", "100", "111", "001", "111"],
    "6": ["111", "100", "111", "101", "111"],
    "7": ["111", "001", "010", "010", "010"],
    "8": ["111", "101", "111", "101", "111"],
    "9": ["111", "101", "111", "001", "111"],
}


class _Canvas:
    def __init__(self, width: int, height: int, background=_BG):
        self.w = width
        self.h = height
        self.px = bytearray(bytes(background) * (width * height))

    def put(self, x: int, y: int, rgb) -> None:
        if 0 <= x < self.w and 0 <= y < self.h:
            i = (y * self.w + x) * 3
            self.px[i:i + 3] = bytes(rgb)

    def disc(self, cx: float, cy: float, r: float, rgb) -> None:
        r2 = r * r
        for y in range(int(cy - r), int(cy + r) + 1):
            for x in range(int(cx - r), int(cx + r) + 1):
                if (x - cx) ** 2 + (y - cy) ** 2 <= r2:
                    self.put(x, y, rgb)

    def line(self, x0: float, y0: float, x1: float, y1: float, rgb) -> None:
        steps = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for k in range(steps + 1):
            t = k / steps
            self.put(int(round(x0 + (x1 - x0) * t)), int(round(y0 + (y1 - y0) * t)), rgb)

    def fill_rect(self, x0: int, y0: int, x1: int, y1: int, rgb) -> None:
        for y in range(max(0, y0), min(self.h, y1 + 1)):
            for x in range(max(0, x0), min(self.w, x1 + 1)):
                self.put(x, y, rgb)

    def outline_rect(self, x0: int, y0: int, x1: int, y1: int, rgb) -> None:
        self.line(x0, y0, x1, y0, rgb)
        self.line(x1, y0, x1, y1, rgb)
        self.line(x1, y1, x0, y1, rgb)
        self.line(x0, y1, x0, y0, rgb)

    def digit(self, cx: float, cy: float, text: str, rgb, scale: int = 2) -> None:
        glyph_w = 3 * scale
        total = len(text) * (glyph_w + scale) - scale
        x0 = int(round(cx - total / 2.0))
        y0 = int(round(cy - 5 * scale / 2.0))
        for n, ch in enumerate(text):
            rows = _DIGITS.get(ch)
            if not rows:
                continue
            gx = x0 + n * (glyph_w + scale)
            for ry, row in enumerate(rows):
                for rx, bit in enumerate(row):
                    if bit != "1":
                        continue
                    for sy in range(scale):
                        for sx in range(scale):
                            self.put(gx + rx * scale + sx, y0 + ry * scale + sy, rgb)

    def to_png(self) -> bytes:
        raw = bytearray()
        stride = self.w * 3
        for y in range(self.h):
            raw.append(0)  # filter: none
            raw.extend(self.px[y * stride:(y + 1) * stride])

        def chunk(tag: bytes, data: bytes) -> bytes:
            return (struct.pack(">I", len(data)) + tag + data
                    + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF))

        ihdr = struct.pack(">IIBBBBB", self.w, self.h, 8, 2, 0, 0, 0)
        return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr)
                + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b""))


def _vec(d: Any, keys) -> Optional[tuple]:
    if not isinstance(d, dict):
        return None
    try:
        return tuple(float(d[k]) for k in keys)
    except (KeyError, TypeError, ValueError):
        return None


def render_layout_png(snap: Dict[str, Any], bounds: Optional[Dict[str, Any]]) -> bytes:
    """Return PNG bytes for the camera layout. ``snap`` is get_povs(); ``bounds`` is the selected-mesh bounds."""
    size_px = PREVIEW_PX
    canvas = _Canvas(size_px, size_px)

    center = _vec(bounds.get("center") if bounds else None, ("x", "y", "z")) or (0.0, 0.0, 0.0)
    extent = _vec(bounds.get("size") if bounds else None, ("x", "y", "z")) or (0.0, 0.0, 0.0)
    cx, cz = center[0], center[2]
    half_x, half_z = abs(extent[0]) * 0.5, abs(extent[2]) * 0.5

    cams: List[Dict[str, Any]] = []
    for entry in (snap or {}).get("povs") or []:
        if not isinstance(entry, dict) or not entry.get("was_enabled"):
            continue
        pos = _vec(entry.get("position"), ("x", "y", "z"))
        rot = _vec(entry.get("rotation"), ("x", "y", "z", "w"))
        if pos is None or rot is None:
            continue
        cams.append({"index": int(entry.get("index", len(cams))), "pos": pos, "rot": rot})
    try:
        current = int((snap or {}).get("current_index", -1))
    except (TypeError, ValueError):
        current = -1

    reach = max([half_x, half_z] + [math.hypot(c["pos"][0] - cx, c["pos"][2] - cz) for c in cams])
    if reach < 1e-4:
        reach = 1.0
    scale = (size_px * 0.42) / (reach * 1.15)

    def to_px(x: float, z: float):
        return (size_px / 2.0 + (x - cx) * scale, size_px / 2.0 - (z - cz) * scale)

    # Subject footprint (top-down rectangle of the selected bounds).
    x0, y0 = to_px(cx - half_x, cz + half_z)
    x1, y1 = to_px(cx + half_x, cz - half_z)
    canvas.fill_rect(int(x0), int(y0), int(x1), int(y1), _SUBJECT_FILL)
    canvas.outline_rect(int(x0), int(y0), int(x1), int(y1), _SUBJECT_EDGE)

    ox, oy = to_px(cx, cz)
    canvas.line(ox - 6, oy, ox + 6, oy, _ORIGIN)
    canvas.line(ox, oy - 6, ox, oy + 6, _ORIGIN)

    for c in cams:
        px, py = to_px(c["pos"][0], c["pos"][2])
        canvas.line(px, py, ox, oy, _RAY)
        fwd = pose.rotate_vector(c["rot"], (0.0, 0.0, 1.0))
        tip_x, tip_y = to_px(c["pos"][0] + fwd[0] * 0.35 * reach, c["pos"][2] + fwd[2] * 0.35 * reach)
        canvas.line(px, py, tip_x, tip_y, _TICK)

    # Dots last so they sit on top of the rays and ticks.
    for c in cams:
        px, py = to_px(c["pos"][0], c["pos"][2])
        is_current = c["index"] == current
        canvas.disc(px, py, 10, _CAM_CURRENT if is_current else _CAM_ON)
        canvas.digit(px, py, str(c["index"] + 1), _TEXT, scale=2)

    return canvas.to_png()


def write_layout_png(path: str, snap: Dict[str, Any], bounds: Optional[Dict[str, Any]]) -> bool:
    """Render and write the PNG atomically (temp file + replace) so Unity never reads a half-written file."""
    try:
        data = render_layout_png(snap, bounds)
    except (ValueError, TypeError, KeyError, OverflowError):
        return False
    tmp_path = path + ".tmp"
    try:
        with open(tmp_path, "wb") as f:
            f.write(data)
        os.replace(tmp_path, path)
        return True
    except OSError:
        return False
