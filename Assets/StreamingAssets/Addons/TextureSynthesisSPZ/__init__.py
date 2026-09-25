"""
TextureSynthesisSPZ

Panel helpers for texture-synthesis-3d-base-condensed (SDXL).
Sets prompts + triggers SPZ texture generation; optional queue for all map types.
"""

from __future__ import annotations

import hashlib
import json
import os
import re
import subprocess
import sys
import threading
import time
from typing import Any, Dict, List, Optional

_root = os.path.dirname(os.path.abspath(__file__))
if _root not in sys.path:
    sys.path.insert(0, _root)

addon_system_dir = os.path.join(_root, "..", "..", "AddonSystem")
if os.path.exists(addon_system_dir):
    sys.path.insert(0, addon_system_dir)

try:
    import spz
except ImportError:
    print("[TextureSynthesisSPZ] Error: Could not import spz module")
    raise

ADDON_ID = "TextureSynthesisSPZ"
ADDON_TITLE = "Texture Synthesis"
_DEFAULT_LORA_NAME = "texture-synthesis-3d-base-condensed"

_SETTINGS_PATH = os.path.join(_root, "settings.json")

_panel = None
_el: Dict[str, Any] = {}

_batch_lock = threading.Lock()
_batch_stop = threading.Event()
_batch_thread: Optional[threading.Thread] = None
_export_lock = threading.Lock()
_pipeline_busy = False
_run_epoch = 0
_pillow_busy = False

_DEFAULT_SETTINGS = {
    "lora_name": _DEFAULT_LORA_NAME,
    "lora_weight": 1.0,
    "view_phrase": "",
    "subject": (
        "full-body stylized hand-painted texture of a bald male character, "
        "smooth warm skin tones across head and body, subtle painterly tone "
        "variation around joints and muscles, diffuse shading to define form "
        "without directional light, no shadows, clean skin detail, consistent "
        "tone mapping across UVs, professional albedo texture for NPR rendering"
    ),
    # Forge extra-networks only parse <lora:name:w> (see neo/modules/extra_networks.py).
    "lora_tag_style": "angle",
    "asset_name": "BaldMale",
    "export_subdir": "TextureSynthesisExports",
    "auto_export_after_gen": True,
    "auto_encode_pbr_after_batch": True,
    "export_dilate": True,
    "normal_opengl": False,
    # Other maps iterate on the finished UV photo instead of inventing a new texture.
    "derive_from_final_uv": True,
}

_raw_exports: Dict[str, str] = {}
_raw_lock = threading.Lock()
_last_map_key: str = "albedo"

# Trigger tokens from the Hugging Face model card (heighmap spelling is intentional).
MAP_TYPES: Dict[str, Dict[str, str]] = {
    "albedo": {
        "label": "Albedo",
        "map_phrase": "albedo map",
        "trigger": "colormap",
        "extra": "muted realistic colors",
        "glyph": "Image",
        "face": "#C4A882",
        "negative": (
            "shadows, strong lighting, rim light, specular highlights, reflections, "
            "photorealistic lighting, baked lighting, ambient occlusion in color"
        ),
    },
    "normal": {
        "label": "Normal",
        "map_phrase": "normal map",
        "trigger": "normalmap",
        "extra": "normal map",
        "glyph": "Mesh",
        "face": "#7A8CFF",
        "negative": "color, albedo, lighting, shadows, photograph",
    },
    "roughness": {
        "label": "Roughness",
        "map_phrase": "roughness map",
        "trigger": "roughmap",
        "extra": "black and white, small roughness variations, roughmap",
        "glyph": "Grid",
        "face": "#8A8A8A",
        "negative": "color, lighting, shadows, photograph",
    },
    "height": {
        "label": "Height",
        "map_phrase": "height map",
        "trigger": "heighmap",
        "extra": "black and white, height displacement, heighmap",
        "glyph": "Expand",
        "face": "#4A4A52",
        "negative": "color, lighting, shadows, photograph",
    },
    "specular": {
        "label": "Specular",
        "map_phrase": "specular map",
        "trigger": "specmap",
        "extra": "black and white, specmap",
        "glyph": "Drop",
        "face": "#D4C48A",
        "negative": "color, albedo, strong lighting, photograph",
    },
    "ao": {
        "label": "AO",
        "map_phrase": "ambient occlusion map",
        "trigger": "ambmap",
        "extra": "black and white, ambmap",
        "glyph": "Eye",
        "face": "#3A322C",
        "negative": "color, lighting, photograph",
    },
    "metallic": {
        "label": "Metallic",
        "map_phrase": "metallic map",
        "trigger": "metalmap",
        "extra": "black and white, metalmap",
        "glyph": "Bullseye",
        "face": "#B8BCC4",
        "negative": "color, lighting, shadows, photograph",
    },
}

MAP_ORDER: List[str] = [
    "albedo",
    "normal",
    "roughness",
    "height",
    "specular",
    "ao",
    "metallic",
]

# Img2img re-think below this reprints the current albedo onto a non-albedo map.
# Albedo itself keeps the user's re-think and ControlNet setup.
_MAP_DENOISE_FLOOR = 0.75
_NON_ALBEDO_DENOISE = 0.85
# Derive-from-final-UV eases a high re-think so the map translates the finished photo.
_DERIVE_DENOISE = 0.55
_DERIVE_DENOISE_CEILING = 0.65

# Phrases that describe the albedo portrait. They stay on Albedo and are cut from other maps.
_APPEARANCE_SNIPS: tuple = (
    "professional albedo texture for npr rendering",
    "smooth warm skin tones across head and body",
    "subtle painterly tone variation around joints and muscles",
    "diffuse shading to define form without directional light",
    "consistent tone mapping across uvs",
    "clean skin detail",
    "warm skin tones",
    "skin tones",
    "skin tone",
    "hand-painted",
    "hand painted",
    "painterly",
)

# Substrings that must not survive a map switch (normalized). Bare "height"/"normal" are too broad.
_MAP_PROSE_MARKERS: Dict[str, tuple] = {
    "albedo": ("colormap", "albedo map", "albedo texture", "albedo", "muted realistic colors"),
    "normal": ("normalmap", "normal map"),
    "roughness": ("roughmap", "roughness map", "roughness variations"),
    "height": ("heighmap", "height map", "height displacement"),
    "specular": ("specmap", "specular map"),
    "ao": ("ambmap", "ambient occlusion"),
    "metallic": ("metalmap", "metallic map"),
}

# Dropdown labels inject these exact strings. Index 0 is empty (recommended for UV sheets).
VIEW_PHRASE_NONE_LABEL = "(none)"
VIEW_PHRASE_PRESETS: List[str] = [
    "",
    "a front view",
    "a front right view",
    "a front left view",
    "a three-quarter view",
    "a back view",
    "a side view",
    "a top view",
    "a bottom view",
    "orthographic character UV layout",
]
_view_phrase_inject: List[str] = list(VIEW_PHRASE_PRESETS)


def _api():
    return spz.get_api()


def _show(msg: str, duration: float = 3.0) -> None:
    try:
        _api().ui_chrome.show_status_text(msg, duration=duration)
    except Exception:
        print(f"[{ADDON_ID}] {msg}")


def _load_settings() -> dict:
    settings = dict(_DEFAULT_SETTINGS)
    try:
        if os.path.isfile(_SETTINGS_PATH):
            with open(_SETTINGS_PATH, "r", encoding="utf-8") as f:
                data = json.load(f)
            if isinstance(data, dict):
                settings.update(data)
    except Exception as e:
        print(f"[{ADDON_ID}] Failed to load settings: {e}")
    try:
        settings["lora_weight"] = float(settings.get("lora_weight", 1.0))
    except (TypeError, ValueError):
        settings["lora_weight"] = 1.0
    settings["lora_name"] = _resolve_lora_name(settings.get("lora_name"))
    settings["view_phrase"] = str(settings.get("view_phrase", "") or "").strip()
    settings["subject"] = str(settings.get("subject", "") or "").strip()
    settings["lora_tag_style"] = _resolve_lora_tag_style(settings.get("lora_tag_style"))
    settings["asset_name"] = str(settings.get("asset_name", "Material") or "Material").strip()
    settings["export_subdir"] = str(settings.get("export_subdir", "TextureSynthesisExports") or "TextureSynthesisExports").strip()
    settings["auto_export_after_gen"] = bool(settings.get("auto_export_after_gen", True))
    settings["auto_encode_pbr_after_batch"] = bool(settings.get("auto_encode_pbr_after_batch", True))
    settings["export_dilate"] = bool(settings.get("export_dilate", True))
    settings["normal_opengl"] = bool(settings.get("normal_opengl", False))
    settings["derive_from_final_uv"] = bool(settings.get("derive_from_final_uv", True))
    last = settings.get("last_map_key")
    if last in MAP_TYPES:
        settings["last_map_key"] = last
    else:
        settings.pop("last_map_key", None)
    return settings


def _resolve_lora_name(raw: Any) -> str:
    """Blank LoRA filename always falls back to the condensed texture LoRA — never generate without it."""
    name = str(raw or "").strip()
    lower = name.lower()
    for suffix in (".safetensors", ".ckpt", ".pt", ".bin"):
        if lower.endswith(suffix):
            name = name[: -len(suffix)]
            break
    name = name.strip()
    return name or _DEFAULT_LORA_NAME


def _resolve_lora_tag_style(raw: Any) -> str:
    """Forge Neo extra-networks only parse <lora:name:w>; saved 'plain' never loads the file."""
    del raw
    return "angle"


def _panel_bool(key: str, default: bool) -> bool:
    val = _panel_value(key, default)
    if isinstance(val, bool):
        return val
    if isinstance(val, (int, float)):
        return val != 0
    if isinstance(val, str):
        return val.strip().lower() in ("1", "true", "yes", "on")
    return bool(val)


def _save_settings_file(settings: dict) -> None:
    payload = dict(settings)
    payload["lora_name"] = _resolve_lora_name(payload.get("lora_name"))
    payload["lora_tag_style"] = _resolve_lora_tag_style(payload.get("lora_tag_style"))
    try:
        with open(_SETTINGS_PATH, "w", encoding="utf-8") as f:
            json.dump(payload, f, indent=2)
    except Exception as e:
        print(f"[{ADDON_ID}] Failed to save settings: {e}")


def _panel_value(key: str, default: Any = None) -> Any:
    if _panel is None:
        return default
    element = _el.get(key)
    if not element:
        return default
    try:
        val = _panel.get_value(element)
        return default if val is None else val
    except Exception:
        return default


def _panel_text(key: str, fallback: str, *, keep_blank: bool) -> str:
    """Read a panel text field. Missing widget → fallback. keep_blank=False treats '' as fallback."""
    if not _el.get(key):
        return fallback
    val = _panel_value(key, None)
    if val is None:
        return fallback
    text = str(val).strip()
    if text:
        return text
    return text if keep_blank else fallback


def _view_phrase_labels(injects: Optional[List[str]] = None) -> List[str]:
    rows = injects if injects is not None else VIEW_PHRASE_PRESETS
    return [VIEW_PHRASE_NONE_LABEL if not (p or "").strip() else p for p in rows]


def _view_phrase_index(phrase: str, injects: Optional[List[str]] = None) -> int:
    rows = injects if injects is not None else VIEW_PHRASE_PRESETS
    want = " ".join((phrase or "").lower().split())
    for i, preset in enumerate(rows):
        if " ".join((preset or "").lower().split()) == want:
            return i
    return 0


def _phrase_matches_preset(phrase: str, injects: Optional[List[str]] = None) -> bool:
    rows = injects if injects is not None else VIEW_PHRASE_PRESETS
    want = " ".join((phrase or "").lower().split())
    for preset in rows:
        if " ".join((preset or "").lower().split()) == want:
            return True
    return False


def _split_saved_view_phrase(saved: str) -> tuple:
    """Preset dropdown index + custom field seed. Custom wins at generate time if non-empty."""
    saved = (saved or "").strip()
    if _phrase_matches_preset(saved):
        return _view_phrase_index(saved), ""
    return 0, saved


def _resolve_view_phrase(custom: str, dropdown_raw, fallback: str = "") -> str:
    custom = (custom or "").strip()
    if custom:
        return custom
    if dropdown_raw is None or isinstance(dropdown_raw, bool):
        return (fallback or "").strip()
    if isinstance(dropdown_raw, str) and not dropdown_raw.strip().replace(".", "", 1).isdigit():
        return dropdown_raw.strip()
    try:
        ix = int(float(dropdown_raw))
    except (TypeError, ValueError):
        return str(dropdown_raw).strip()
    if 0 <= ix < len(_view_phrase_inject):
        return (_view_phrase_inject[ix] or "").strip()
    return (fallback or "").strip()


def _view_phrase_from_panel(fallback: str) -> str:
    custom = _panel_text("view_phrase_custom", "", keep_blank=True)
    raw = _panel_value("view_phrase", None) if _el.get("view_phrase") else None
    return _resolve_view_phrase(custom, raw, fallback)


def _remembered_map_key(settings: Optional[dict] = None) -> str:
    if _last_map_key in MAP_TYPES:
        return _last_map_key
    if settings:
        last = settings.get("last_map_key")
        if last in MAP_TYPES:
            return last
    return "albedo"


def _read_panel_settings() -> dict:
    base = _load_settings()
    try:
        weight = float(_panel_value("lora_weight", base["lora_weight"]))
    except (TypeError, ValueError):
        weight = base["lora_weight"]
    return {
        "lora_name": _resolve_lora_name(_panel_text("lora_name", base["lora_name"], keep_blank=False)),
        "lora_weight": max(0.0, min(2.0, weight)),
        "view_phrase": _view_phrase_from_panel(base["view_phrase"]),
        "subject": _panel_text("subject", base["subject"], keep_blank=True),
        "lora_tag_style": _resolve_lora_tag_style(base.get("lora_tag_style")),
        "asset_name": _panel_text("asset_name", base["asset_name"], keep_blank=False),
        "export_subdir": _panel_text("export_subdir", base["export_subdir"], keep_blank=False),
        "auto_export_after_gen": _panel_bool("auto_export", base["auto_export_after_gen"]),
        "auto_encode_pbr_after_batch": _panel_bool("auto_encode_pbr", base["auto_encode_pbr_after_batch"]),
        "export_dilate": _panel_bool("export_dilate", base["export_dilate"]),
        "normal_opengl": _panel_bool("normal_opengl", base.get("normal_opengl", False)),
        "derive_from_final_uv": _panel_bool("derive_from_final", base.get("derive_from_final_uv", True)),
        "last_map_key": _remembered_map_key(base),
    }


def _safe_export_subdir(raw: Any) -> str:
    sub = str(raw or "TextureSynthesisExports").replace("\\", "/").strip().strip("/")
    if not sub or os.path.isabs(sub) or ".." in sub.split("/"):
        return "TextureSynthesisExports"
    return sub


def _export_root(settings: dict) -> str:
    base = ""
    try:
        base = _api().project.get_data_dir_or_session() or ""
    except Exception:
        base = ""
    if not base:
        base = os.path.join(os.path.expanduser("~"), "Documents", "StableProjectorz")
    return os.path.join(base, _safe_export_subdir(settings.get("export_subdir")))


def _raw_png_path(settings: dict, map_key: str, *, create: bool = False) -> str:
    asset = settings.get("asset_name") or "Material"
    safe = "".join(c if c.isalnum() or c in "-_" else "_" for c in asset)
    raw_dir = os.path.join(_export_root(settings), "raw")
    if create:
        os.makedirs(raw_dir, exist_ok=True)
    return os.path.join(raw_dir, f"{safe}_{map_key}.png")


def _record_raw_export(map_key: str, path: str) -> None:
    global _last_map_key
    with _raw_lock:
        _raw_exports[map_key] = path
        if map_key in MAP_TYPES:
            _last_map_key = map_key


def _remember_completed_map(map_key: str) -> None:
    """Remember a slot only after that map's generation actually finished.

    Re-reads the live panel so a long gen does not write the click-time snapshot
    over a toggle or subject the user changed while it was running.
    """
    global _last_map_key
    if map_key not in MAP_TYPES:
        return
    with _raw_lock:
        _last_map_key = map_key
    current = _read_panel_settings()
    current["last_map_key"] = map_key
    _save_settings_file(current)


def _restore_existing_map_previews(settings: dict) -> None:
    """Reload cell thumbnails without pretending the last MAP_ORDER file is the active UV slot."""
    global _last_map_key
    for key in MAP_ORDER:
        written = _resolve_written_png(_raw_png_path(settings, key))
        if not written:
            continue
        with _raw_lock:
            _raw_exports[key] = written
        _refresh_art_icon(key, written)
    last = settings.get("last_map_key")
    if last in MAP_TYPES:
        _last_map_key = last


def _snapshot_raw_exports() -> Dict[str, str]:
    with _raw_lock:
        return dict(_raw_exports)


def _resolve_written_png(path: str) -> Optional[str]:
    """SPZ writes the exact PNG for 1 UDIM, or `{stem}_{udim}.png` for tiles."""
    if os.path.isfile(path):
        return path
    directory = os.path.dirname(path)
    if not directory or not os.path.isdir(directory):
        return None
    stem, ext = os.path.splitext(os.path.basename(path))
    ext_l = ext.lower()
    matches = []
    for name in os.listdir(directory):
        if not name.lower().endswith(ext_l):
            continue
        other, _ = os.path.splitext(name)
        if other == stem:
            matches.append(os.path.join(directory, name))
            continue
        prefix = stem + "_"
        if not other.startswith(prefix):
            continue
        tile = other[len(prefix):]
        # Save_MGR may write `{stem}_AO.png` dilation sidecars; never treat those as the map.
        if tile.upper() == "AO" or tile.upper().startswith("AO"):
            continue
        # UDIM tiles are digits (1001). Do not let `hero_ao` steal `hero_albedo.png`.
        if tile.isdigit():
            matches.append(os.path.join(directory, name))
    if not matches:
        return None
    matches.sort()
    return matches[0]


def _export_map_to_disk(map_key: str, settings: dict) -> Optional[str]:
    path = _raw_png_path(settings, map_key, create=True)
    last_err = "busy"
    for _ in range(40):
        with _export_lock:
            try:
                ok = _api().export.export_projection_textures_to_path(
                    path, is_dilate=bool(settings.get("export_dilate", True))
                )
            except Exception as e:
                print(f"[{ADDON_ID}] export failed: {e}")
                ok = False
                last_err = str(e)
                # Long-op socket timeout is 300s; do not stack forty of those.
                if "timed out" in last_err.lower() or "timeout" in last_err.lower():
                    break
            written = _resolve_written_png(path) if ok else None
            if written:
                _record_raw_export(map_key, written)
                return written
            last_err = "no PNG written" if ok else last_err if last_err else "busy"
        if ok:
            # TCP can return success a beat before the PNG is visible; do not abort the wait.
            for _ in range(24):
                time.sleep(0.25)
                written = _resolve_written_png(path)
                if written:
                    _record_raw_export(map_key, written)
                    return written
            break
        time.sleep(0.5)
    _show(f"Export failed for {MAP_TYPES.get(map_key, {}).get('label', map_key)} ({last_err})")
    return None


def _run_pbr_encoder(settings: dict) -> None:
    raw = _snapshot_raw_exports()
    existing = {k: p for k, p in raw.items() if p and os.path.isfile(p)}
    if not existing:
        _show("No exported maps yet — generate + export first")
        return
    try:
        from pbr_encoder import build_pbr_pack
    except ImportError as e:
        _show(f"PBR encoder missing: {e}")
        return
    asset = settings.get("asset_name") or "Material"
    out_dir = os.path.join(_export_root(settings), "pbr")
    result = build_pbr_pack(
        existing,
        out_dir,
        asset,
        {"normal_opengl": bool(settings.get("normal_opengl", False))},
    )
    maps = result.get("maps") or {}
    if not maps:
        _show("PBR encoder wrote a manifest but no map files")
        return
    _show(f"PBR pack ({len(maps)} maps): {result.get('output_dir', out_dir)}")


def _refresh_art_icon(map_key: str, path: str) -> None:
    if _panel is None or not path:
        return
    elem = _el.get(f"icon_{map_key}")
    if not elem:
        return
    try:
        _panel.set_art_icon_image(elem, path)
    except Exception as e:
        print(f"[{ADDON_ID}] art icon preview failed: {e}")


def _after_generation_pass(map_key: str, settings: dict) -> None:
    if not settings.get("auto_export_after_gen", True):
        return
    path = _export_map_to_disk(map_key, settings)
    if path:
        label = MAP_TYPES.get(map_key, {}).get("label", map_key)
        _show(f"Saved raw {label} → {path}", duration=4.0)
        _refresh_art_icon(map_key, path)
        _warn_if_duplicate_uv(map_key, path)


def format_lora_tag(lora_name: str, weight: float, style: str = "angle") -> str:
    name = (lora_name or "").strip()
    if not name:
        return ""
    w = f"{weight:.2f}".rstrip("0").rstrip(".")
    if style == "plain":
        return f"lora:{name}:{w}"
    return f"<lora:{name}:{w}>"


def _norm_bit(text: str) -> str:
    return " ".join((text or "").lower().split())


def _split_prompt_bits(text: str) -> List[str]:
    return [p.strip() for p in (text or "").split(",") if p.strip()]


def _map_inject_bits(map_key: str, settings: dict) -> List[str]:
    spec = MAP_TYPES[map_key]
    bits = [spec["trigger"], spec["map_phrase"]]
    extra = (spec.get("extra") or "").strip()
    if extra:
        for piece in _split_prompt_bits(extra):
            if piece and piece not in bits:
                bits.append(piece)
    view = (settings.get("view_phrase") or "").strip()
    if view:
        bits.append(view)
    return [b for b in bits if b]


def _all_map_token_norms() -> set:
    toks = set()
    for spec in MAP_TYPES.values():
        for key in ("trigger", "map_phrase", "extra"):
            raw = (spec.get(key) or "").strip()
            if not raw:
                continue
            toks.add(_norm_bit(raw))
            for piece in _split_prompt_bits(raw):
                toks.add(_norm_bit(piece))
    return toks


def _marker_in_normalized(marker: str, nb: str) -> bool:
    marker = (marker or "").strip()
    if not marker or not nb:
        return False
    if " " in marker:
        return marker in nb
    return re.search(rf"(?:^| ){re.escape(marker)}(?:$| )", nb) is not None


def _snip_appearance(bit: str, map_key: str) -> str:
    """Albedo keeps skin/IP-Adapter prose. Other maps keep the character, not the portrait colors."""
    if map_key == "albedo":
        return (bit or "").strip()
    text = bit or ""
    for phrase in _APPEARANCE_SNIPS:
        text = re.sub(re.escape(phrase), " ", text, flags=re.IGNORECASE)
    text = re.sub(r"\s+", " ", text).strip(" ,")
    words = [w for w in re.split(r"[^a-z0-9-]+", text.lower()) if w]
    glue = {"a", "an", "of", "the", "and", "texture", "stylized", "full-body", "full", "body", "across"}
    if not words or all(w in glue for w in words):
        return ""
    return text


def _cn_model_parks_for_non_albedo(model: str) -> bool:
    """Depth stays. IP-Adapter units repaint every map as the albedo portrait."""
    compact = re.sub(r"[^a-z0-9]", "", (model or "").lower())
    return "ipadapter" in compact


def _park_plan(units: List[dict]) -> List[dict]:
    plan = []
    for unit in units or []:
        if not unit.get("enabled"):
            continue
        if not _cn_model_parks_for_non_albedo(str(unit.get("model") or "")):
            continue
        try:
            index = int(unit["index"])
            weight = float(unit.get("weight") or 0)
        except (KeyError, TypeError, ValueError):
            continue
        plan.append({"index": index, "enabled": True, "weight": weight})
    return plan


def _bit_is_foreign_map_prose(bit: str, map_key: str) -> bool:
    """Drop leftover 'albedo texture' (etc.) when generating a different map type."""
    nb = _norm_bit(bit)
    if not nb:
        return False
    for other, markers in _MAP_PROSE_MARKERS.items():
        if other == map_key:
            continue
        for marker in markers:
            if _marker_in_normalized(marker, nb):
                return True
    return False


def _view_phrase_strip_norms(settings: Optional[dict] = None) -> set:
    """Drop previous camera templates so changing View phrase does not stack angles."""
    toks = set()
    for preset in VIEW_PHRASE_PRESETS:
        p = (preset or "").strip()
        if not p:
            continue
        toks.add(_norm_bit(p))
        for piece in _split_prompt_bits(p):
            toks.add(_norm_bit(piece))
    extra = ((settings or {}).get("view_phrase") or "").strip()
    if extra:
        toks.add(_norm_bit(extra))
        for piece in _split_prompt_bits(extra):
            toks.add(_norm_bit(piece))
    return toks


def _is_lora_tag_for(name: str, bit: str) -> bool:
    n = (name or "").strip().lower()
    if not n:
        return False
    for suffix in (".safetensors", ".ckpt", ".pt", ".bin"):
        if n.endswith(suffix):
            n = n[: -len(suffix)]
            break
    compact = bit.lower().replace(" ", "")
    needles = (n, f"{n}.safetensors", f"{n}.ckpt", f"{n}.pt", f"{n}.bin")
    for needle in needles:
        if compact.startswith(f"lora:{needle}:") or compact.startswith(f"<lora:{needle}:"):
            return True
    return False


def _coerce_live_prompt(raw) -> str:
    if raw is None:
        return ""
    if isinstance(raw, dict):
        raw = raw.get("prompt") or raw.get("value") or raw.get("positive") or ""
    return str(raw).strip()


def build_positive_prompt(map_key: str, settings: dict, existing: str = "") -> str:
    """Inject map tokens + LoRA into the live right-hand prompt; skip bits already present."""
    spec = MAP_TYPES.get(map_key)
    if not spec:
        raise ValueError(f"unknown map type: {map_key}")
    subject = (settings.get("subject") or "").strip()
    existing = _coerce_live_prompt(existing)
    if not existing and not subject:
        raise ValueError("subject is empty")
    lora_name = _resolve_lora_name(settings.get("lora_name"))
    lora = format_lora_tag(
        lora_name,
        float(settings.get("lora_weight", 1.0)),
        _resolve_lora_tag_style(settings.get("lora_tag_style")),
    )
    known_map = _all_map_token_norms()
    known_view = _view_phrase_strip_norms(settings)
    kept: List[str] = []
    seen = set()
    for bit in _split_prompt_bits(existing):
        nb = _norm_bit(bit)
        if nb in known_map or nb in known_view or _is_lora_tag_for(lora_name, bit):
            continue
        if _bit_is_foreign_map_prose(bit, map_key):
            continue
        bit = _snip_appearance(bit, map_key)
        nb = _norm_bit(bit)
        if not nb or nb in seen:
            continue
        seen.add(nb)
        kept.append(bit)

    head: List[str] = []
    for bit in _map_inject_bits(map_key, settings):
        nb = _norm_bit(bit)
        if nb in seen:
            continue
        seen.add(nb)
        head.append(bit)
    if lora:
        head.append(lora)

    if not kept:
        for bit in _split_prompt_bits(subject):
            nb = _norm_bit(bit)
            if not nb or nb in seen:
                continue
            if nb in known_map or _bit_is_foreign_map_prose(bit, map_key):
                continue
            bit = _snip_appearance(bit, map_key)
            nb = _norm_bit(bit)
            if not nb or nb in seen:
                continue
            seen.add(nb)
            kept.append(bit)
    if not kept:
        raise ValueError("subject is empty")

    return ", ".join(p for p in (head + kept) if p)


def build_negative_prompt(map_key: str) -> str:
    spec = MAP_TYPES.get(map_key)
    if not spec:
        return "low quality, blurry, watermark, text"
    base = (
        "low quality, blurry, smudge, watermark, text, multiple objects, background clutter"
    )
    extra = spec.get("negative", "")
    if extra:
        return f"{base}, {extra}"
    return base


def _denoising_from_options(opts) -> Optional[float]:
    if not isinstance(opts, dict) or opts.get("success") is False:
        return None
    raw = opts.get("denoising_strength")
    if raw is None:
        return None
    try:
        value = float(raw)
    except (TypeError, ValueError):
        return None
    if value != value:
        return None
    return value


def _denoise_target(current: Optional[float], floor: float = _MAP_DENOISE_FLOOR) -> Optional[float]:
    """Return the floor when img2img re-think would reprint the current albedo."""
    if current is None or current >= floor:
        return None
    return floor


def _map_denoise_target(current: Optional[float], derive: bool) -> Optional[float]:
    """Fresh maps raise a low re-think. Derive eases a high one so the finished UV stays."""
    if current is None:
        return None
    if derive:
        if current > _DERIVE_DENOISE_CEILING:
            return _DERIVE_DENOISE
        return None
    return _denoise_target(current, _NON_ALBEDO_DENOISE)


def _raise_denoise_for_map(sd, floor: float = _MAP_DENOISE_FLOOR) -> Optional[float]:
    """Bump re-think for this gen. Returns the previous value to restore, or None."""
    try:
        opts = sd.get_generation_options()
    except Exception:
        return None
    return _adjust_denoise_for_map(sd, _denoise_target(_denoising_from_options(opts), floor), derive=False)


def _adjust_denoise_for_map(sd, target: Optional[float], *, derive: bool) -> Optional[float]:
    """Set re-think to target. Returns the previous value, or None when unchanged."""
    if sd is None or target is None:
        return None
    try:
        opts = sd.get_generation_options()
    except Exception:
        return None
    current = _denoising_from_options(opts)
    if current is None or abs(current - target) < 0.02:
        return None
    try:
        ok = bool(sd.set_denoising_strength(target))
    except Exception:
        ok = False
    if not ok:
        if derive:
            _show("Could not ease re-think — this map may wander off the finished UV")
        else:
            _show("Could not raise re-think — low denoise keeps the current albedo on every map")
        return None
    if derive:
        _show(f"Eased re-think to {target:.2f} so this map stays on the finished UV", duration=4.0)
    else:
        _show(f"Raised re-think to {target:.2f} so this map is not a copy of the current UV", duration=4.0)
    return current


def _restore_denoise(sd, previous: Optional[float]) -> None:
    if sd is None or previous is None:
        return
    try:
        sd.set_denoising_strength(previous)
    except Exception as e:
        print(f"[{ADDON_ID}] could not restore re-think: {e}")


def _read_cn_units(sd) -> List[dict]:
    try:
        count_raw = sd.controlnet_unit_count()
    except Exception:
        return []
    if not isinstance(count_raw, dict) or not count_raw.get("success", False):
        return []
    try:
        count = int(count_raw.get("count") or 0)
    except (TypeError, ValueError):
        return []
    units = []
    for i in range(max(0, count)):
        try:
            model_r = sd.get_controlnet_model(i)
            en_r = sd.get_controlnet_enabled(i)
            w_r = sd.get_controlnet_weight(i)
        except Exception:
            continue
        model = str(model_r.get("model") or "") if isinstance(model_r, dict) and model_r.get("success") else ""
        enabled = bool(isinstance(en_r, dict) and en_r.get("success") and en_r.get("enabled"))
        weight = 0.0
        if isinstance(w_r, dict) and w_r.get("success"):
            try:
                weight = float(w_r.get("weight") or 0)
            except (TypeError, ValueError):
                weight = 0.0
        what = ""
        getter = getattr(sd, "get_controlnet_what_to_send", None)
        if callable(getter):
            try:
                what_r = getter(i)
            except Exception:
                what_r = None
            if isinstance(what_r, dict) and what_r.get("success"):
                what = str(what_r.get("what_to_send") or "")
        units.append({
            "index": i,
            "model": model,
            "enabled": enabled,
            "weight": weight,
            "what_to_send": what,
        })
    return units


def _cn_model_is_tile(model: str) -> bool:
    """Match a tile model name, not a substring inside words like versatile."""
    parts = re.sub(r"[^a-z0-9]+", " ", (model or "").lower()).split()
    if "ipadapter" in "".join(parts):
        return False
    return "tile" in parts


def _tile_arm_plan(units: List[dict]) -> Optional[dict]:
    """An already-on tile ControlNet can follow the finished UV via ContentCam.

    A switched-off tile unit stays off. Turning it on would copy the albedo photo
    onto normal / roughness / metal.
    """
    for unit in units or []:
        if not unit.get("enabled"):
            continue
        model = str(unit.get("model") or "")
        if not _cn_model_is_tile(model):
            continue
        what = str(unit.get("what_to_send") or "")
        if not what:
            continue
        return {
            "index": int(unit["index"]),
            "model": model,
            "enabled": True,
            "weight": float(unit.get("weight") or 0),
            "what_to_send": what,
        }
    return None


def _arm_tile_from_final_uv(sd, units: List[dict]) -> Optional[dict]:
    plan = _tile_arm_plan(units)
    if plan is None or not hasattr(sd, "set_controlnet_what_to_send"):
        return None
    if str(plan.get("what_to_send") or "") == "ContentCam":
        return None
    idx = plan["index"]
    try:
        ok = bool(sd.set_controlnet_what_to_send(idx, "ContentCam"))
    except Exception:
        ok = False
    if not ok:
        return None
    return {
        "index": idx,
        "what_to_send": plan["what_to_send"],
        "enabled": True,
        "weight": plan["weight"],
        "weight_changed": False,
    }


def _snapshot_prompts(sd) -> dict:
    """None means the read failed — restore must not blank the field."""
    snap = {"positive": None, "negative": None}
    if sd is None:
        return snap
    try:
        snap["positive"] = sd.get_positive_prompt()
    except Exception:
        snap["positive"] = None
    try:
        snap["negative"] = sd.get_negative_prompt()
    except Exception:
        snap["negative"] = None
    return snap


def _restore_prompts(sd, snap: Optional[dict]) -> None:
    if sd is None or not snap:
        return
    positive = snap.get("positive")
    negative = snap.get("negative")
    if positive is not None:
        try:
            sd.set_positive_prompt(positive)
        except Exception as e:
            print(f"[{ADDON_ID}] could not restore positive prompt: {e}")
    if negative is not None:
        try:
            sd.set_negative_prompt(negative)
        except Exception as e:
            print(f"[{ADDON_ID}] could not restore negative prompt: {e}")


def _apply_consistency_gate(sd, map_key: str, derive_from_final: bool = False) -> dict:
    """Albedo keeps depth + IP-Adapter + re-think + the portrait prompt.

    Other maps park IP-Adapter and remember the prompt. With Derive maps from
    final UV they ease a high re-think and point a loaded tile ControlNet at
    the current projector view. Without it they raise a low re-think to 0.85.
    """
    snap = {"denoise": None, "units": [], "prompts": None, "map_key": map_key, "tile": None}
    if map_key == "albedo" or map_key not in MAP_TYPES or sd is None:
        return snap
    derive = bool(derive_from_final)
    snap["prompts"] = _snapshot_prompts(sd)
    try:
        opts = sd.get_generation_options()
    except Exception:
        opts = None
    current = _denoising_from_options(opts)
    snap["denoise"] = _adjust_denoise_for_map(
        sd, _map_denoise_target(current, derive), derive=derive
    )
    units = _read_cn_units(sd)
    plan = _park_plan(units)
    parked = []
    for unit in plan:
        try:
            ok = bool(sd.set_controlnet_enabled(unit["index"], False))
        except Exception:
            ok = False
        if ok:
            parked.append(unit)
    snap["units"] = parked
    if derive:
        snap["tile"] = _arm_tile_from_final_uv(sd, units)
    label = MAP_TYPES.get(map_key, {}).get("label", map_key)
    if derive:
        tile_note = (
            " Tile ControlNet is using that same view."
            if snap.get("tile")
            else " Depth stays on the mesh."
        )
        park_note = " IP-Adapter parked." if parked else ""
        _show(
            f"{label}: deriving from the finished UV.{park_note}{tile_note} "
            "Those settings return when the map finishes.",
            duration=5.0,
        )
    elif parked:
        _show(
            f"{label}: parked IP-Adapter so this map can leave the albedo portrait. "
            "Depth stays on. Those ControlNet settings return when the map finishes.",
            duration=5.0,
        )
    return snap


def _restore_tile_unit(sd, tile: Optional[dict]) -> None:
    if sd is None or not tile:
        return
    idx = tile.get("index")
    previous = tile.get("what_to_send")
    if previous and hasattr(sd, "set_controlnet_what_to_send"):
        try:
            sd.set_controlnet_what_to_send(idx, previous)
        except Exception as e:
            print(f"[{ADDON_ID}] could not restore tile ControlNet image: {e}")
    if tile.get("weight_changed"):
        try:
            sd.set_controlnet_weight(idx, tile.get("weight"))
        except Exception as e:
            print(f"[{ADDON_ID}] could not restore tile ControlNet weight: {e}")
    if not tile.get("enabled"):
        try:
            sd.set_controlnet_enabled(idx, False)
        except Exception as e:
            print(f"[{ADDON_ID}] could not restore tile ControlNet enable: {e}")


def _restore_consistency_gate(sd, snap: Optional[dict]) -> None:
    if sd is None or not snap:
        return
    _restore_tile_unit(sd, snap.get("tile"))
    for unit in snap.get("units") or []:
        try:
            sd.set_controlnet_weight(unit["index"], unit["weight"])
        except Exception as e:
            print(f"[{ADDON_ID}] could not restore ControlNet weight {unit.get('index')}: {e}")
        try:
            sd.set_controlnet_enabled(unit["index"], True)
        except Exception as e:
            print(f"[{ADDON_ID}] could not restore ControlNet unit {unit.get('index')}: {e}")
    _restore_denoise(sd, snap.get("denoise"))
    _restore_prompts(sd, snap.get("prompts"))


def _png_fingerprint(path: str) -> Optional[str]:
    try:
        size = os.path.getsize(path)
        with open(path, "rb") as f:
            head = f.read(65536)
            tail = b""
            if size > 65536:
                f.seek(size - 65536)
                tail = f.read(65536)
    except OSError:
        return None
    digest = hashlib.sha256()
    digest.update(str(size).encode("ascii"))
    digest.update(head)
    digest.update(tail)
    return digest.hexdigest()


def _warn_if_duplicate_uv(map_key: str, path: str) -> None:
    fp = _png_fingerprint(path)
    if not fp:
        return
    with _raw_lock:
        others = [(k, p) for k, p in _raw_exports.items() if k != map_key and p and p != path]
    for other, other_path in others:
        if _png_fingerprint(other_path) != fp:
            continue
        label = MAP_TYPES.get(map_key, {}).get("label", map_key)
        other_label = MAP_TYPES.get(other, {}).get("label", other)
        _show(
            f"{label} UV matches {other_label} — this map did not leave the previous texture",
            duration=6.0,
        )
        return


def _apply_prompts_and_generate(map_key: str, settings: dict) -> bool:
    sd = _api().sd
    if not sd.is_connected():
        _show("Stable Diffusion not connected — start Forge/Neo first")
        return False
    if sd.is_generating():
        _show("Already generating — wait or Stop in SPZ")
        return False
    try:
        existing = ""
        try:
            existing = sd.get_positive_prompt()
        except Exception:
            existing = None
        if existing is None:
            _show("Could not read the live prompt — not replacing it blindly")
            return False
        positive = build_positive_prompt(map_key, settings, existing=existing)
    except ValueError as e:
        _show(str(e))
        return False
    negative = build_negative_prompt(map_key)
    try:
        if not sd.set_positive_prompt(positive):
            _show("Could not set positive prompt")
            return False
        if not sd.set_negative_prompt(negative):
            _show("Could not set negative prompt")
            return False
        if not sd.trigger_generation():
            _show("Generate failed to start")
            return False
    except Exception as e:
        _show(f"Could not start generation: {e}")
        return False
    label = MAP_TYPES[map_key]["label"]
    _show(f"Generating {label} map…")
    return True


def _try_claim_pipeline() -> bool:
    global _pipeline_busy
    with _batch_lock:
        if _pipeline_busy:
            _show("Texture synthesis is already running")
            return False
        _pipeline_busy = True
        return True


def _release_pipeline() -> None:
    global _pipeline_busy
    with _batch_lock:
        _pipeline_busy = False


def _generate_map(map_key: str) -> None:
    """Return before Unity RPCs so HTTP /invoke_callback cannot 8s-false-fail."""
    if not _try_claim_pipeline():
        return
    epoch = _run_epoch
    try:
        threading.Thread(
            target=_generate_map_worker,
            args=(map_key, epoch),
            name=f"{ADDON_ID}-gen-{map_key}",
            daemon=True,
        ).start()
    except Exception:
        if epoch == _run_epoch:
            _release_pipeline()
        raise


def _generate_map_worker(map_key: str, epoch: int) -> None:
    sd = None
    gate = None
    try:
        if epoch != _run_epoch:
            return
        settings = _read_panel_settings()
        _save_settings_file(settings)
        if epoch != _run_epoch:
            return
        sd = _api().sd
        gate = _apply_consistency_gate(
            sd, map_key, bool(settings.get("derive_from_final_uv", True))
        )
        if not _apply_prompts_and_generate(map_key, settings):
            return
        _wait_generate_then_export(map_key, settings, epoch)
    finally:
        if sd is not None and gate is not None:
            _restore_consistency_gate(sd, gate)
        if epoch == _run_epoch:
            _release_pipeline()


def _wait_generate_then_export(map_key: str, settings: dict, epoch: int) -> None:
    if epoch != _run_epoch:
        return
    sd = _api().sd
    if not _wait_until_generation_finishes(sd, epoch=epoch):
        _show("Timed out or cancelled — skipped export (would have been a stale map)")
        return
    if epoch != _run_epoch:
        return
    time.sleep(0.35)
    if epoch != _run_epoch:
        return
    _remember_completed_map(map_key)
    _after_generation_pass(map_key, settings)


def generate_albedo() -> None:
    _generate_map("albedo")


def generate_normal() -> None:
    _generate_map("normal")


def generate_roughness() -> None:
    _generate_map("roughness")


def generate_height() -> None:
    _generate_map("height")


def generate_specular() -> None:
    _generate_map("specular")


def generate_ao() -> None:
    _generate_map("ao")


def generate_metallic() -> None:
    _generate_map("metallic")


def save_settings() -> None:
    settings = _read_panel_settings()
    _save_settings_file(settings)
    _show("Texture synthesis settings saved")


def _wait_until_generation_finishes(
    sd, poll: float = 0.4, timeout: float = 600.0, never_busy_grace: float = 8.0, epoch: Optional[int] = None
) -> bool:
    """Wait until a triggered gen actually runs, then finishes.

    Polling `is_generating()` as idle on the first sample used to export the previous UV.
    If the busy flag is never sampled, fail closed: exporting anyway stamps the last albedo
    onto Normal / Roughness / Height. A bumped `_run_epoch` (reload) aborts so a leftover
    thread cannot write into the new panel session. Cancel before the gen is busy skips
    export. Cancel after it is busy waits until that map finishes so the gate is not
    restored mid-sample.
    """
    deadline = time.time() + timeout
    never_busy_until = time.time() + never_busy_grace
    saw_busy = False
    unknown_polls = 0
    while time.time() < deadline:
        if epoch is not None and epoch != _run_epoch:
            return False
        try:
            busy = bool(sd.is_generating())
            unknown_polls = 0
        except Exception:
            unknown_polls += 1
            if unknown_polls >= 6:
                return False
            time.sleep(poll)
            continue
        if busy:
            saw_busy = True
        elif saw_busy:
            return True
        elif _batch_stop.is_set() or time.time() > never_busy_until:
            return False
        time.sleep(poll)
    return False


def _batch_worker() -> None:
    epoch = _run_epoch
    sd = None
    try:
        sd = _api().sd
        settings = _read_panel_settings()
        _save_settings_file(settings)
        for key in MAP_ORDER:
            if epoch != _run_epoch:
                break
            if _batch_stop.is_set():
                _show("Batch cancelled")
                break
            gate = _apply_consistency_gate(
                sd, key, bool(settings.get("derive_from_final_uv", True))
            )
            stop_batch = False
            try:
                if not _apply_prompts_and_generate(key, settings):
                    stop_batch = True
                elif not _wait_until_generation_finishes(sd, epoch=epoch):
                    stop_batch = True
                    if epoch != _run_epoch:
                        pass
                    elif _batch_stop.is_set():
                        _show("Batch cancelled")
                    else:
                        _show("Batch timed out waiting for generation")
                else:
                    time.sleep(0.35)
                    if epoch == _run_epoch:
                        _remember_completed_map(key)
                        _after_generation_pass(key, settings)
                        time.sleep(0.5)
                    else:
                        stop_batch = True
            finally:
                _restore_consistency_gate(sd, gate)
            if stop_batch:
                break
        else:
            if epoch == _run_epoch and not _batch_stop.is_set():
                if settings.get("auto_encode_pbr_after_batch", True):
                    _run_pbr_encoder(settings)
                else:
                    _show("All maps generated — run Encode PBR pack if needed")
    finally:
        if epoch != _run_epoch:
            return
        with _batch_lock:
            global _batch_thread
            _batch_thread = None
        _batch_stop.clear()
        _release_pipeline()


def generate_all_maps() -> None:
    global _batch_thread, _pipeline_busy
    with _batch_lock:
        if _pipeline_busy or (_batch_thread is not None and _batch_thread.is_alive()):
            _show("Texture synthesis is already running")
            return
        _pipeline_busy = True
        _batch_stop.clear()
        try:
            _batch_thread = threading.Thread(target=_batch_worker, name=f"{ADDON_ID}-batch", daemon=True)
            _batch_thread.start()
        except Exception:
            _pipeline_busy = False
            _batch_thread = None
            raise
    _show("Batch started — maps run one after another")


def cancel_batch() -> None:
    _batch_stop.set()
    _show("Cancelling after current gen…")


def encode_pbr_pack() -> None:
    if not _try_claim_pipeline():
        return
    settings = _read_panel_settings()
    _save_settings_file(settings)
    epoch = _run_epoch
    try:
        threading.Thread(
            target=_encode_pack_worker,
            args=(settings, epoch),
            name=f"{ADDON_ID}-encode",
            daemon=True,
        ).start()
    except Exception:
        if epoch == _run_epoch:
            _release_pipeline()
        raise
    _show("Encoding PBR pack…")


def _encode_pack_worker(settings: dict, epoch: int) -> None:
    try:
        if epoch != _run_epoch:
            return
        _run_pbr_encoder(settings)
    finally:
        if epoch == _run_epoch:
            _release_pipeline()


def export_current_mesh_map() -> None:
    """Export the UV currently on the mesh using the last generated map slot (not always albedo)."""
    if not _try_claim_pipeline():
        return
    settings = _read_panel_settings()
    _save_settings_file(settings)
    epoch = _run_epoch
    try:
        threading.Thread(
            target=_export_current_worker,
            args=(settings, epoch),
            name=f"{ADDON_ID}-export-now",
            daemon=True,
        ).start()
    except Exception:
        if epoch == _run_epoch:
            _release_pipeline()
        raise
    _show("Exporting current UV…")


def _export_current_worker(settings: dict, epoch: int) -> None:
    try:
        if epoch != _run_epoch:
            return
        with _raw_lock:
            key = _remembered_map_key(settings)
        path = _export_map_to_disk(key, settings)
        if epoch != _run_epoch:
            return
        if path:
            label = MAP_TYPES.get(key, {}).get("label", key)
            _show(f"Exported current UV as {label} → {path}", duration=4.0)
            _refresh_art_icon(key, path)
        else:
            _show("Export UV now failed — SPZ was busy or wrote no PNG")
    finally:
        if epoch == _run_epoch:
            _release_pipeline()


def on_derive_toggle() -> None:
    save_settings()


def on_auto_export_toggle() -> None:
    save_settings()


def on_auto_encode_toggle() -> None:
    save_settings()


_PILLOW_INFO = (
    "Pillow is installed. It runs full PBR encoding: grayscale roughness/metal/AO, "
    "normalized normals, and optional OpenGL Y flip. Without it, exports keep standard "
    "filenames but are mostly copied, not converted."
)
_PILLOW_STATUS_ON = "Installed — full PBR encode"
_PILLOW_STATUS_OFF = "Not installed — maps copy names only"


def _drop_loaded_pillow() -> None:
    import gc
    import sys

    for name in list(sys.modules):
        if name == "PIL" or name.startswith("PIL."):
            sys.modules.pop(name, None)
    try:
        from pbr_encoder import release_pillow

        release_pillow()
    except Exception:
        pass
    gc.collect()


def _pillow_pkg_present() -> bool:
    """True if pip still has a Pillow dist — does not load _imaging.pyd (Windows uninstall lock)."""
    try:
        import importlib
        import importlib.metadata as md

        importlib.invalidate_caches()
        md.version("pillow")
        return True
    except Exception:
        return False


def _pillow_is_installed() -> bool:
    try:
        import importlib

        importlib.invalidate_caches()
        from PIL import Image  # noqa: F401

        return True
    except ImportError:
        return False


def _pip_err_tail(proc) -> str:
    raw = ((proc.stderr or "") + "\n" + (proc.stdout or "")).strip()
    raw = " ".join(raw.split())
    if len(raw) > 280:
        raw = "…" + raw[-280:]
    return raw or "unknown error"


def _pillow_status_text() -> str:
    return _PILLOW_STATUS_ON if _pillow_is_installed() else _PILLOW_STATUS_OFF


def _pillow_action_label() -> str:
    return "Pillow installed (info)" if _pillow_is_installed() else "Install Pillow"


def _refresh_pillow_indicator() -> None:
    if _panel is None:
        return
    status = _el.get("pillow_status")
    if status:
        try:
            _panel.set_value(status, _pillow_status_text())
        except Exception:
            pass
    action = _el.get("pillow_action")
    if action:
        try:
            _panel.set_value(action, _pillow_action_label())
        except Exception:
            pass
    uninstall = _el.get("pillow_uninstall")
    if uninstall:
        try:
            _panel.set_value(
                uninstall,
                "Uninstall Pillow" if _pillow_is_installed() else "Pillow not installed",
            )
        except Exception:
            pass


def pillow_info() -> None:
    if _pillow_is_installed():
        _show(_PILLOW_INFO, duration=7.0)
    else:
        _show(
            "Pillow is not installed. Tap Install Pillow for full PBR map conversion.",
            duration=5.0,
        )


def _run_pip(cmd) -> subprocess.CompletedProcess:
    env = dict(os.environ)
    env["PIP_DISABLE_PIP_VERSION_CHECK"] = "1"
    kw = dict(
        args=cmd,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=300,
        env=env,
    )
    if os.name == "nt":
        kw["creationflags"] = getattr(subprocess, "CREATE_NO_WINDOW", 0)
    return subprocess.run(**kw)


def _pip_pillow_worker(epoch: int, uninstall: bool) -> None:
    global _pillow_busy
    cmd = (
        [sys.executable, "-m", "pip", "uninstall", "-y", "pillow", "Pillow"]
        if uninstall
        else [sys.executable, "-m", "pip", "install", "pillow"]
    )
    try:
        if uninstall:
            # Parent process must release _imaging.pyd before pip can delete it on Windows.
            _drop_loaded_pillow()
        try:
            proc = _run_pip(cmd)
        except subprocess.TimeoutExpired:
            if epoch == _run_epoch:
                _show("Pillow pip timed out — try again or run pip manually.")
            return
        except Exception as e:
            if epoch == _run_epoch:
                _show(f"Pillow pip error: {e}")
            return

        if uninstall and proc.returncode != 0:
            _drop_loaded_pillow()
            try:
                proc = _run_pip(cmd)
            except Exception:
                pass

        if uninstall:
            _drop_loaded_pillow()
            gone = not _pillow_pkg_present()
            _refresh_pillow_indicator()
            if gone:
                _show(
                    "Pillow uninstalled — Encode PBR will copy names only until you install it again.",
                    duration=6.0,
                )
                return
            err = _pip_err_tail(proc)
            _show(f"Pillow uninstall failed: {err}", duration=8.0)
            return
        if proc.returncode == 0 and _pillow_is_installed():
            _refresh_pillow_indicator()
            _show(_PILLOW_INFO, duration=8.0)
            return
        _refresh_pillow_indicator()
        if proc.returncode == 0:
            _show("pip finished but Pillow could not be imported — check the add-on Python log.")
            return
        _show(f"Pillow install failed: {_pip_err_tail(proc)}", duration=8.0)
    finally:
        _pillow_busy = False


def _start_pillow_pip(*, uninstall: bool) -> None:
    global _pillow_busy
    if _pillow_busy:
        _show("Pillow pip already running")
        return
    _pillow_busy = True
    _show(
        "Uninstalling Pillow…" if uninstall else "Installing Pillow for the add-on Python…",
        duration=2.5,
    )
    try:
        threading.Thread(
            target=_pip_pillow_worker,
            args=(_run_epoch, uninstall),
            name=f"{ADDON_ID}-pillow",
            daemon=True,
        ).start()
    except Exception as e:
        _pillow_busy = False
        _show(f"Could not start Pillow pip: {e}")


def install_pillow() -> None:
    if _pillow_is_installed():
        pillow_info()
        return
    _start_pillow_pip(uninstall=False)


def uninstall_pillow() -> None:
    if not _pillow_pkg_present() and not _pillow_is_installed():
        _show("Pillow is not installed.")
        return
    # Drop C-extension before pip so Windows can delete _imaging.pyd.
    _drop_loaded_pillow()
    _start_pillow_pip(uninstall=True)


def _map_hover_tip(map_key: str) -> str:
    label = MAP_TYPES.get(map_key, {}).get("label", map_key)
    if map_key == "albedo":
        return (
            "Generate the albedo on the current UV. "
            "Keeps depth, IP-Adapter, re-think, and the portrait prompt."
        )
    return (
        f"Generate the {label} map. With Derive on, it starts from the finished UV "
        "and parks IP-Adapter until this map finishes."
    )


_HOVER = {
    "subject": "Character description. Used when the right-hand prompt has none. Drag the bar under the box to resize it.",
    "lora_weight": "How strongly Forge applies the texture LoRA. 1 is the usual strength.",
    "view_phrase": "Camera line added to the prompt. (none) is the right choice for a UV sheet.",
    "view_custom": "If this is not empty, it replaces the View phrase dropdown.",
    "asset": "File name stem for exported maps, such as BaldMale_normal.png.",
    "export_folder": "Folder under the project data directory. Not a full disk path.",
    "derive": "Albedo stays the projector loop. Other maps start from the finished UV and leave a switched-off tile ControlNet off.",
    "advanced": "LoRA file name. Forge only loads a tag written with angle brackets: lora, name, weight.",
    "lora_file": "File name in Forge's LoRA folder. Blank uses texture-synthesis-3d-base-condensed.",
    "export_fold": "Save each finished UV, then pack the maps for Blender or Painter.",
    "auto_export": "Write the UV to a PNG when that map finishes.",
    "auto_encode": "After Generate all, build the DCC pack (BaseColor, Normal, and the rest).",
    "dilate": "Pad island edges so the DCC does not show seams.",
    "opengl": "Flip the normal Y channel for OpenGL. Off keeps DirectX.",
    "pillow": "Packs channels into the DCC files. Without it, maps are copied as-is.",
    "pillow_install": "Install Pillow into the add-on Python.",
    "pillow_remove": "Remove Pillow from the add-on Python.",
    "encode": "Build the DCC pack from maps that are already exported.",
    "export_now": "Save the texture currently on the mesh into the last finished map slot.",
    "generate_all": "Run every map in order, then encode the PBR pack if that option is on.",
    "cancel": "Stop after the map that is generating now.",
    "save": "Write this panel to settings.json.",
}


def register() -> None:
    global _panel, _el, _pipeline_busy, _run_epoch, _batch_thread, _pillow_busy, _view_phrase_inject
    with _batch_lock:
        _run_epoch += 1
        _batch_stop.clear()
        _pipeline_busy = False
        _batch_thread = None
        _pillow_busy = False
    api = _api()
    _panel = api.ui.create_panel(ADDON_ID, ADDON_TITLE)
    if not _panel:
        raise RuntimeError(
            f"{ADDON_ID}: create_panel failed — refusing load so Unity tears down the ribbon shell"
        )

    settings = _load_settings()
    _el = {}

    _el["subject"] = _panel.add_text_input("Subject", settings["subject"], grow=True, tooltip=_HOVER["subject"])
    _el["lora_weight"] = _panel.add_slider("LoRA weight", 0.0, 2.0, float(settings["lora_weight"]), tooltip=_HOVER["lora_weight"])
    _view_phrase_inject = list(VIEW_PHRASE_PRESETS)
    view_ix, custom_seed = _split_saved_view_phrase(settings.get("view_phrase", ""))
    view_dd = _panel.add_dropdown("View phrase", _view_phrase_labels(_view_phrase_inject), view_ix, tooltip=_HOVER["view_phrase"])
    if view_dd:
        _el["view_phrase"] = view_dd
    _el["view_phrase_custom"] = _panel.add_text_input("Custom view phrase", custom_seed, tooltip=_HOVER["view_custom"])
    _el["asset_name"] = _panel.add_text_input(
        "Asset name", settings["asset_name"], tooltip=_HOVER["asset"]
    )
    _el["export_subdir"] = _panel.add_text_input(
        "Export folder", settings["export_subdir"], tooltip=_HOVER["export_folder"]
    )
    _el["derive_from_final"] = _panel.add_toggle(
        "Derive maps from final UV",
        bool(settings.get("derive_from_final_uv", True)),
        "on_derive_toggle",
        tooltip=_HOVER["derive"],
    )

    adv = _panel.add_foldout("Advanced", start_open=True, tooltip=_HOVER["advanced"])
    if adv:
        adv_host = type(_panel)(_panel._client, adv, ADDON_ID)
        _el["lora_name"] = adv_host.add_text_input("LoRA filename", settings["lora_name"], tooltip=_HOVER["lora_file"])
        _panel.collapse_foldout(adv)

    out = _panel.add_foldout("Export & PBR", start_open=True, tooltip=_HOVER["export_fold"])
    out_host = _panel
    if out:
        out_host = type(_panel)(_panel._client, out, ADDON_ID)
    _el["auto_export"] = out_host.add_toggle(
        "Auto-save PNG after gen",
        bool(settings.get("auto_export_after_gen", True)),
        "on_auto_export_toggle",
        tooltip=_HOVER["auto_export"],
    )
    _el["auto_encode_pbr"] = out_host.add_toggle(
        "Encode PBR after batch",
        bool(settings.get("auto_encode_pbr_after_batch", True)),
        "on_auto_encode_toggle",
        tooltip=_HOVER["auto_encode"],
    )
    _el["export_dilate"] = out_host.add_toggle(
        "Dilate UV export",
        bool(settings.get("export_dilate", True)),
        "on_auto_export_toggle",
        tooltip=_HOVER["dilate"],
    )
    _el["normal_opengl"] = out_host.add_toggle(
        "OpenGL normals (flip Y)",
        bool(settings.get("normal_opengl", False)),
        "on_auto_export_toggle",
        tooltip=_HOVER["opengl"],
    )
    _el["pillow_status"] = out_host.add_text_input(
        "Pillow", _pillow_status_text(), read_only=True, tooltip=_HOVER["pillow"]
    )
    _el["pillow_action"] = out_host.add_button(
        _pillow_action_label(), "install_pillow", tooltip=_HOVER["pillow_install"]
    )
    _el["pillow_uninstall"] = out_host.add_button(
        "Uninstall Pillow" if _pillow_is_installed() else "Pillow not installed",
        "uninstall_pillow",
        tooltip=_HOVER["pillow_remove"],
    )
    out_host.add_button("Encode PBR pack", "encode_pbr_pack", tooltip=_HOVER["encode"])
    out_host.add_button("Export UV now", "export_current_mesh_map", tooltip=_HOVER["export_now"])

    row = _panel.add_art_icon_row()
    icon_host = type(_panel)(_panel._client, row, ADDON_ID) if row else _panel
    placed = 0
    for key in MAP_ORDER:
        spec = MAP_TYPES[key]
        eid = icon_host.add_art_icon(
            spec["label"],
            f"generate_{key}",
            icon=spec.get("glyph") or "Image",
            face_color=spec.get("face") or "",
            tooltip=_map_hover_tip(key),
        )
        if not eid and icon_host is not _panel:
            eid = _panel.add_art_icon(
                spec["label"],
                f"generate_{key}",
                icon=spec.get("glyph") or "Image",
                face_color=spec.get("face") or "",
                tooltip=_map_hover_tip(key),
            )
        if eid:
            _el[f"icon_{key}"] = eid
            placed += 1
    if placed == 0:
        for key in MAP_ORDER:
            _panel.add_button(MAP_TYPES[key]["label"], f"generate_{key}", tooltip=_map_hover_tip(key))

    _panel.add_button("Generate all", "generate_all_maps", tooltip=_HOVER["generate_all"])
    _panel.add_button("Cancel batch", "cancel_batch", tooltip=_HOVER["cancel"])
    _panel.add_button("Save settings", "save_settings", tooltip=_HOVER["save"])

    _restore_existing_map_previews(settings)

    print(f"[{ADDON_ID}] registered")


def unregister() -> None:
    global _panel, _el, _run_epoch, _batch_thread, _pipeline_busy, _view_phrase_inject
    with _batch_lock:
        _run_epoch += 1
        _batch_stop.set()
        _batch_thread = None
        _pipeline_busy = False
    _view_phrase_inject = list(VIEW_PHRASE_PRESETS)
    _panel = None
    _el = {}
    print(f"[{ADDON_ID}] unregistered")
