"""Download FLUX.1-dev NF4 stack for 16GB Tesla T10 + Forge Neo."""
from __future__ import annotations

import os
import sys

from huggingface_hub import hf_hub_download

CKPT_DIR = r"D:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\Build_IL2CPP\stable-diffusion-webui-forge\webui\models\Stable-diffusion"
VAE_DIR = r"D:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\Build_IL2CPP\stable-diffusion-webui-forge\webui\models\VAE"
TE_DIR = r"E:\DRIVE_DOWNLOADS\FORGE_NEO_TRUE_REPO\neo\models\text_encoder"

DOWNLOADS = [
    ("lllyasviel/flux1-dev-bnb-nf4", "flux1-dev-bnb-nf4-v2.safetensors", CKPT_DIR),
    ("comfyanonymous/flux_text_encoders", "clip_l.safetensors", TE_DIR),
    ("comfyanonymous/flux_text_encoders", "t5xxl_fp8_e4m3fn_scaled.safetensors", TE_DIR),
    ("Kijai/flux-fp8", "flux-vae-bf16.safetensors", VAE_DIR),
]


def main() -> int:
    for repo, filename, dest_dir in DOWNLOADS:
        os.makedirs(dest_dir, exist_ok=True)
        out_name = "ae.safetensors" if filename == "flux-vae-bf16.safetensors" else filename
        dest_path = os.path.join(dest_dir, out_name)
        if os.path.isfile(dest_path):
            print(f"SKIP exists {dest_path} ({os.path.getsize(dest_path)/1e9:.2f} GB)")
            continue
        print(f"DOWNLOAD {repo}/{filename} -> {dest_path}")
        path = hf_hub_download(
            repo_id=repo,
            filename=filename,
            local_dir=dest_dir,
            local_dir_use_symlinks=False,
        )
        if path != dest_path and os.path.isfile(path):
            if filename == "flux-vae-bf16.safetensors":
                os.replace(path, dest_path)
                print(f"RENAMED to {dest_path}")
            else:
                print(f"WARN expected {dest_path} got {path}")
        print(f"OK {dest_path} ({os.path.getsize(dest_path)/1e9:.2f} GB)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
