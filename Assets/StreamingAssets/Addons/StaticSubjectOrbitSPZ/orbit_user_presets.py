"""Named user presets for Multi View Z. JSON file is the mini-database; no Unity calls."""

from __future__ import annotations

import json
import os
import re
from typing import Any, Dict, List, Optional, Tuple

NONE_LABEL = "(none)"
MAX_PRESETS = 48
MAX_NAME = 48
_NAME_BAD = re.compile(r'[\\/<>:"|?*]')

_VALID_LAYOUTS = ("", "cardinal", "orbit", "trio")


def default_store_path() -> str:
	root = os.environ.get("APPDATA") or os.path.expanduser("~")
	folder = os.path.join(root, "StableProjectorz", "MultiViewZ")
	return os.path.join(folder, "user_presets.json")


def sanitize_name(raw: Any) -> str:
	text = " ".join(str(raw or "").strip().split())
	text = _NAME_BAD.sub("", text).strip()
	if text.lower() == NONE_LABEL.lower():
		return ""
	return text[:MAX_NAME]


def is_module_id(token: Any) -> bool:
	if not isinstance(token, str) or not token:
		return False
	if token in ("front", "front_left", "left", "back_left", "back", "back_right",
	             "right", "front_right", "top", "bottom"):
		return True
	if token.startswith("orbit_"):
		try:
			float(token.split("_", 1)[1])
			return True
		except (TypeError, ValueError, IndexError):
			return False
	return False


def _as_vec3(value: Any) -> Optional[List[float]]:
	if not isinstance(value, (list, tuple)) or len(value) != 3:
		return None
	try:
		return [float(value[0]), float(value[1]), float(value[2])]
	except (TypeError, ValueError):
		return None


def normalize_prior(raw: Any) -> Optional[Dict[str, Any]]:
	if raw is None:
		return None
	if not isinstance(raw, dict):
		return None
	aim = _as_vec3(raw.get("aim"))
	if aim is None:
		return None
	try:
		return {
			"aim": aim,
			"distance": max(0.25, float(raw.get("distance") or 0.25)),
			"fov": max(1.0, min(179.0, float(raw.get("fov") or 40.0))),
			"yaw": float(raw.get("yaw") or 0.0),
			"pitch": float(raw.get("pitch") or 0.0),
		}
	except (TypeError, ValueError):
		return None


def normalize_record(raw: Any) -> Optional[Dict[str, Any]]:
	if not isinstance(raw, dict):
		return None
	name = sanitize_name(raw.get("name"))
	if not name:
		return None
	modules = raw.get("modules")
	if not isinstance(modules, list) or not (1 <= len(modules) <= 6):
		return None
	ids = [str(m) for m in modules]
	if not all(is_module_id(m) for m in ids):
		return None
	layout = str(raw.get("layout") or "")
	if layout not in _VALID_LAYOUTS:
		layout = ""
	try:
		heading = float(raw.get("heading") or 0.0)
		fov = max(1.0, min(179.0, float(raw.get("fov") or 40.0)))
	except (TypeError, ValueError):
		return None
	blend = raw.get("auto_blend", True)
	if isinstance(blend, str):
		auto_blend = blend.strip().lower() not in ("0", "false", "off", "")
	else:
		auto_blend = bool(blend)
	return {
		"name": name,
		"modules": ids,
		"layout": layout,
		"heading": heading,
		"fov": fov,
		"custom_prior": normalize_prior(raw.get("custom_prior")),
		"auto_blend": auto_blend,
	}


class UserPresetStore:
	def __init__(self, path: Optional[str] = None):
		self.path = path or default_store_path()
		self._unreadable = False

	def names(self) -> List[str]:
		return [p["name"] for p in self.all()[:MAX_PRESETS]]

	def all(self) -> List[Dict[str, Any]]:
		rows = []
		for item in self._read().get("presets") or []:
			rec = normalize_record(item)
			if rec:
				rows.append(rec)
		return rows

	def get(self, name: str) -> Optional[Dict[str, Any]]:
		want = sanitize_name(name)
		if not want:
			return None
		for rec in self.all():
			if rec["name"].lower() == want.lower():
				return rec
		return None

	def upsert(self, record: Dict[str, Any]) -> Optional[str]:
		rec = normalize_record(record)
		if rec is None:
			return "name and camera list are required"
		rows = self.all()
		replaced = False
		for i, existing in enumerate(rows):
			if existing["name"].lower() == rec["name"].lower():
				rows[i] = rec
				replaced = True
				break
		if not replaced:
			if len(rows) >= MAX_PRESETS:
				return f"already {MAX_PRESETS} saved presets"
			rows.append(rec)
		err = self._write(rows)
		return err

	def delete(self, name: str) -> Optional[str]:
		want = sanitize_name(name)
		if not want:
			return "pick a saved preset"
		rows = self.all()
		kept = [r for r in rows if r["name"].lower() != want.lower()]
		if len(kept) == len(rows):
			return "no preset with that name"
		return self._write(kept)

	def delete_all(self) -> Optional[str]:
		return self._write([])

	def _read(self) -> Dict[str, Any]:
		if not os.path.isfile(self.path):
			self._unreadable = False
			return {"version": 1, "presets": []}
		data, unreadable = self._load_store()
		self._unreadable = unreadable
		if unreadable or data is None:
			return {"version": 1, "presets": []}
		return data

	def _load_store(self) -> Tuple[Optional[Dict[str, Any]], bool]:
		try:
			with open(self.path, "r", encoding="utf-8") as f:
				data = json.load(f)
		except Exception:
			return None, True
		if not isinstance(data, dict):
			return None, True
		presets = data.get("presets", [])
		if presets is None:
			data = dict(data)
			data["presets"] = []
			return data, False
		if not isinstance(presets, list):
			return None, True
		return data, False

	def _next_quarantine_path(self) -> str:
		dest = self.path + ".bad"
		if not os.path.isfile(dest):
			return dest
		n = 1
		while os.path.isfile(dest + "." + str(n)):
			n += 1
		return dest + "." + str(n)

	def _quarantine_unreadable(self) -> Tuple[Optional[str], Optional[str]]:
		if not os.path.isfile(self.path):
			self._unreadable = False
			return None, None
		_, unreadable = self._load_store()
		if not unreadable:
			self._unreadable = False
			return None, None
		dest = self._next_quarantine_path()
		try:
			os.replace(self.path, dest)
			self._unreadable = False
		except Exception as e:
			return "preset file is unreadable: " + str(e), None
		return None, dest

	def _write(self, rows: List[Dict[str, Any]]) -> Optional[str]:
		err, moved_to = self._quarantine_unreadable()
		if err:
			return err
		folder = os.path.dirname(self.path)
		tmp = self.path + ".tmp"
		try:
			if folder:
				os.makedirs(folder, exist_ok=True)
			payload = {"version": 1, "presets": rows}
			with open(tmp, "w", encoding="utf-8") as f:
				json.dump(payload, f, indent=2)
			os.replace(tmp, self.path)
		except Exception as e:
			try:
				if os.path.isfile(tmp):
					os.remove(tmp)
			except Exception:
				pass
			if moved_to and os.path.isfile(moved_to) and not os.path.isfile(self.path):
				try:
					os.replace(moved_to, self.path)
					self._unreadable = True
				except Exception:
					pass
			return str(e)
		self._unreadable = False
		return None
