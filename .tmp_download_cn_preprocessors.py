"""Prefetch Forge ControlNet preprocessor weights used by SPZ (depth / edges)."""
from __future__ import annotations

import os
import shutil
import sys

import urllib.request

from huggingface_hub import hf_hub_download

PREPROC = r"D:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\Build_IL2CPP\stable-diffusion-webui-forge\webui\models\ControlNetPreprocessor"

# (repo_id, filename, subdir under PREPROC, optional local name)
HF_FILES = [
    ("lllyasviel/Annotators", "ZoeD_M12_N.pt", "zoedepth", None),
    ("lllyasviel/Annotators", "ControlNetHED.pth", "hed", None),
    (
        "MackinationsAi/Depth-Anything-V2_Safetensors",
        "depth_anything_v2_vitl.safetensors",
        "depth_anything_v2",
        None,
    ),
]

URL_FILES = [
    (
        "https://huggingface.co/spaces/LiheYoung/Depth-Anything/resolve/main/checkpoints/depth_anything_vitl14.pth",
        "depth_anything",
        "depth_anything_vitl14.pth",
    ),
]


def download_one(repo: str, filename: str, subdir: str, local_name: str | None) -> None:
    dest_dir = os.path.join(PREPROC, subdir)
    os.makedirs(dest_dir, exist_ok=True)
    out_name = local_name or os.path.basename(filename)
    dest_path = os.path.join(dest_dir, out_name)
    if os.path.isfile(dest_path) and os.path.getsize(dest_path) > 1000:
        print(f"SKIP {dest_path} ({os.path.getsize(dest_path)/1e6:.1f} MB)")
        return
    print(f"GET {repo} / {filename}")
    path = hf_hub_download(repo_id=repo, filename=filename, local_dir=dest_dir)
    got = path if os.path.isfile(path) else os.path.join(dest_dir, os.path.basename(filename))
    if got != dest_path and os.path.isfile(got):
        if os.path.isfile(dest_path):
            os.remove(dest_path)
        shutil.move(got, dest_path)
    print(f"OK {dest_path} ({os.path.getsize(dest_path)/1e6:.1f} MB)")


def fix_clip_vision() -> None:
    clip_dir = os.path.join(PREPROC, "clip_vision")
    os.makedirs(clip_dir, exist_ok=True)
    for name in ("CLIP-ViT-H-14.safetensors", "CLIP-ViT-bigG.safetensors"):
        src = os.path.join(PREPROC, name)
        dst = os.path.join(clip_dir, name)
        if os.path.isfile(src) and not os.path.isfile(dst):
            shutil.copy2(src, dst)
            print(f"COPY clip_vision {name}")


def download_url(url: str, subdir: str, local_name: str) -> None:
    dest_dir = os.path.join(PREPROC, subdir)
    os.makedirs(dest_dir, exist_ok=True)
    dest_path = os.path.join(dest_dir, local_name)
    if os.path.isfile(dest_path) and os.path.getsize(dest_path) > 1000:
        print(f"SKIP {dest_path} ({os.path.getsize(dest_path)/1e6:.1f} MB)")
        return
    print(f"URL {url}")
    urllib.request.urlretrieve(url, dest_path)
    print(f"OK {dest_path} ({os.path.getsize(dest_path)/1e6:.1f} MB)")


def main() -> int:
    for item in HF_FILES:
        download_one(*item)
    for url, subdir, name in URL_FILES:
        download_url(url, subdir, name)
    fix_clip_vision()
    return 0


if __name__ == "__main__":
    sys.exit(main())
