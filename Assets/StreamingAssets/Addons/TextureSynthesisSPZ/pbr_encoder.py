"""
Convert raw texture-synthesis exports into DCC-friendly PBR filenames and sane image formats.

Requires Pillow for full conversion (grayscale linearization, normal normalize, optional OpenGL Y).
Without Pillow, files are copied with standard names + manifest only.
"""

from __future__ import annotations

import json
import math
import os
import shutil
from typing import Any, Dict, Optional

Image = None  # type: ignore


def pillow_available() -> bool:
    """True when Pillow can be imported now (retries after a mid-session pip install)."""
    return _pil() is not None


def _pil():
    global Image
    if Image is not None:
        return Image
    try:
        import importlib

        importlib.invalidate_caches()
        from PIL import Image as PilImage

        Image = PilImage
        return Image
    except ImportError:
        Image = None
        return None


def release_pillow() -> None:
    """Drop a cached PIL module so uninstall is visible without restarting Python."""
    global Image
    Image = None
    import sys

    for name in list(sys.modules):
        if name == "PIL" or name.startswith("PIL."):
            sys.modules.pop(name, None)

# Matches Substance Painter PBR Metallic Roughness pack labels (SPZ GO bridge).
DCC_FILE_NAMES: Dict[str, str] = {
    "albedo": "BaseColor.png",
    "normal": "Normal.png",
    "roughness": "Roughness.png",
    "metallic": "Metallic.png",
    "height": "Height.png",
    "ao": "AmbientOcclusion.png",
    "specular": "Specular.png",
}

PACK_LABEL_MAP: Dict[str, str] = {
    "basecolor": "albedo",
    "normal": "normal",
    "roughness": "roughness",
    "metallic": "metallic",
    "height": "height",
    "ambientocclusion": "ao",
    "specular": "specular",
}


def _encode_grayscale_map(img: "Image.Image") -> "Image.Image":
    return img.convert("L")


def _encode_normal_map(img: "Image.Image", flip_y: bool) -> "Image.Image":
    rgb = img.convert("RGB")
    try:
        import numpy as np
        arr = np.asarray(rgb, dtype=np.float32) / 255.0
        n = arr * 2.0 - 1.0
        if flip_y:
            n[..., 1] *= -1.0
        length = np.sqrt((n * n).sum(axis=2, keepdims=True))
        too_small = length < 1e-5
        length = np.maximum(length, 1e-5)
        n = n / length
        n[..., 0] = np.where(too_small[..., 0], 0.0, n[..., 0])
        n[..., 1] = np.where(too_small[..., 0], 0.0, n[..., 1])
        n[..., 2] = np.where(too_small[..., 0], 1.0, n[..., 2])
        out = ((n * 0.5 + 0.5) * 255.0).clip(0, 255).astype(np.uint8)
        return Image.fromarray(out, mode="RGB")
    except ImportError:
        w, h = rgb.size
        out = Image.new("RGB", (w, h))
        px = rgb.load()
        opx = out.load()
        for y in range(h):
            for x in range(w):
                r, g, b = px[x, y]
                nx = (r / 255.0) * 2.0 - 1.0
                ny = (g / 255.0) * 2.0 - 1.0
                nz = (b / 255.0) * 2.0 - 1.0
                if flip_y:
                    ny = -ny
                length = math.sqrt(nx * nx + ny * ny + nz * nz)
                if length < 1e-5:
                    nx, ny, nz = 0.0, 0.0, 1.0
                else:
                    nx /= length
                    ny /= length
                    nz /= length
                opx[x, y] = (
                    int(max(0, min(255, round((nx * 0.5 + 0.5) * 255)))),
                    int(max(0, min(255, round((ny * 0.5 + 0.5) * 255)))),
                    int(max(0, min(255, round((nz * 0.5 + 0.5) * 255)))),
                )
        return out


def _encode_albedo(img: "Image.Image") -> "Image.Image":
    return img.convert("RGB")


def _copy_or_encode(src: str, dest: str, map_key: str, options: Dict[str, Any]) -> None:
    if not os.path.isfile(src):
        return
    os.makedirs(os.path.dirname(dest) or ".", exist_ok=True)
    pil = _pil()
    if pil is None:
        shutil.copy2(src, dest)
        return
    img = pil.open(src)
    try:
        img.load()
        flip_y = bool(options.get("normal_opengl", False))
        if map_key == "albedo":
            out = _encode_albedo(img)
        elif map_key == "normal":
            out = _encode_normal_map(img, flip_y=flip_y)
        elif map_key in ("roughness", "metallic", "ao", "height", "specular"):
            out = _encode_grayscale_map(img)
        else:
            out = img.convert("RGB")
        out.save(dest, format="PNG")
        if out is not img:
            out.close()
    finally:
        img.close()


def build_pbr_pack(
    raw_by_map: Dict[str, str],
    output_dir: str,
    asset_name: str,
    options: Optional[Dict[str, Any]] = None,
) -> Dict[str, Any]:
    """
    Write DCC-ready PNGs under output_dir and a material_manifest.json.

    raw_by_map: keys from TextureSynthesisSPZ (albedo, normal, …) → path to raw PNG from SPZ export.
    """
    options = options or {}
    os.makedirs(output_dir, exist_ok=True)
    written: Dict[str, str] = {}
    for map_key, dcc_name in DCC_FILE_NAMES.items():
        src = raw_by_map.get(map_key)
        if not src or not os.path.isfile(src):
            continue
        dest = os.path.join(output_dir, dcc_name)
        _copy_or_encode(src, dest, map_key, options)
        if os.path.isfile(dest):
            written[map_key] = dest

    manifest = {
        "asset": asset_name,
        "workflow": "metallic_roughness",
        "maps": {k: os.path.basename(v) for k, v in written.items()},
        "painter_pack_labels": PACK_LABEL_MAP,
        "encoder": "TextureSynthesisSPZ.pbr_encoder",
        "pillow": pillow_available(),
        "note": (
            "AI-generated maps — verify normal space and roughness linearization in your DCC. "
            "Encoder normalizes normals and grayscale channels; it does not relight or delight albedo."
        ),
    }
    manifest_path = os.path.join(output_dir, "material_manifest.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    return {"output_dir": output_dir, "manifest": manifest_path, "maps": written}
