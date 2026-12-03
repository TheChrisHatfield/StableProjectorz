"""Deploy Krea-2 Turbo (Comfy-Org fp8) + depth/pose control from HF cache to Forge Neo folders."""
from __future__ import annotations

import os
import shutil
from pathlib import Path

from huggingface_hub import hf_hub_download

HF_COMFY = "Comfy-Org/Krea-2"
HF_DEPTH = "Patil/Krea-2-depth-controlnet"
HF_POSE = "thedeoxen/Krea-2-pose-controlnet"

FORGE_ROOTS = [
    Path(r"E:\DRIVE_DOWNLOADS\FORGE_NEO_TRUE_REPO\neo"),
    Path(
        r"D:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz"
        r"\Build_IL2CPP\stable-diffusion-webui-forge\webui"
    ),
]

DOWNLOADS = [
    (HF_COMFY, "diffusion_models/krea2_turbo_fp8_scaled.safetensors"),
    (HF_COMFY, "text_encoders/qwen3vl_4b_fp8_scaled.safetensors"),
    (HF_COMFY, "vae/qwen_image_vae.safetensors"),
    (HF_DEPTH, "depth-control-lora.safetensors"),
    (HF_POSE, "krea2_turbo_openpose_controlnet.safetensors"),
]

DEPLOY = [
    ("diffusion_models/krea2_turbo_fp8_scaled.safetensors", "models/Stable-diffusion/krea2_turbo_fp8_scaled.safetensors"),
    ("text_encoders/qwen3vl_4b_fp8_scaled.safetensors", "models/text_encoder/qwen3vl_4b_fp8_scaled.safetensors"),
    ("vae/qwen_image_vae.safetensors", "models/VAE/qwen_image_vae.safetensors"),
    ("depth-control-lora.safetensors", "models/ControlNet/Krea2/depth-control-lora.safetensors"),
    ("depth-control-lora.safetensors", "models/Lora/depth-control-lora.safetensors"),
    (
        "krea2_turbo_openpose_controlnet.safetensors",
        "models/ControlNet/Krea2/krea2_turbo_openpose_controlnet.safetensors",
    ),
]


def hf_fetch(repo: str, filename: str) -> Path:
    path = hf_hub_download(repo_id=repo, filename=filename)
    return Path(path)


def deploy_file(src: Path, dest: Path) -> None:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.is_file() and dest.stat().st_size == src.stat().st_size:
        print(f"SKIP exists {dest} ({dest.stat().st_size / 1e9:.2f} GB)")
        return
    print(f"COPY {src.name} -> {dest}")
    shutil.copy2(src, dest)
    print(f"OK {dest} ({dest.stat().st_size / 1e9:.2f} GB)")


def main() -> int:
    fetched: dict[str, Path] = {}
    for repo, filename in DOWNLOADS:
        key = Path(filename).name
        if key in fetched:
            continue
        print(f"FETCH {repo}/{filename}")
        fetched[key] = hf_fetch(repo, filename)

    for root in FORGE_ROOTS:
        if not root.is_dir():
            print(f"WARN missing forge root {root}")
            continue
        print(f"=== deploy -> {root} ===")
        for hf_rel, rel_dest in DEPLOY:
            src_name = Path(hf_rel).name
            src = fetched[src_name]
            deploy_file(src, root / rel_dest)

    print(
        "\nNote: official krea/Krea-2-Turbo and krea/Krea-2-Raw are gated on Hugging Face."
        "\nComfy-Org fp8 Turbo stack is deployed. For Raw, accept the license on HF and run:"
        "\n  huggingface-cli login"
        "\n  hf download krea/Krea-2-Raw raw.safetensors --local-dir <Stable-diffusion>"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
