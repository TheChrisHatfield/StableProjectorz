import base64, hashlib, json, urllib.request
from pathlib import Path
from PIL import Image
import numpy as np

DEPTH = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_live_flux_depth.png")
OUT_CN = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_live_forge_api_with_cn.png")
OUT_NO = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_live_flux_no_cn_8step.png")

img_b64 = base64.b64encode(DEPTH.read_bytes()).decode()
base = {
    "prompt": "a red glossy cube on a table, studio lighting",
    "negative_prompt": "",
    "seed": 1,
    "steps": 8,
    "cfg_scale": 1,
    "width": 256,
    "height": 256,
    "sampler_name": "Euler",
    "scheduler": "Simple",
    "batch_size": 1,
    "n_iter": 1,
}
payload = dict(base)
payload["alwayson_scripts"] = {
    "controlnet": {
        "args": [{
            "enabled": True,
            "image": img_b64,
            "module": "None",
            "model": "FLUX.1-dev-ControlNet-Union-Pro",
            "weight": 0.85,
            "resize_mode": "Scale to Fit (Inner Fit)",
            "low_vram": False,
            "processor_res": 512,
            "threshold_a": 0.5,
            "threshold_b": 0.5,
            "guidance_start": 0.0,
            "guidance_end": 1.0,
            "control_mode": "Balanced",
            "pixel_perfect": False,
            "type_filter": "Depth",
        }]
    }
}

req = urllib.request.Request(
    "http://127.0.0.1:7860/sdapi/v1/txt2img",
    data=json.dumps(payload).encode(),
    headers={"Content-Type": "application/json"},
    method="POST",
)
with urllib.request.urlopen(req, timeout=300) as r:
    data = json.loads(r.read().decode())
raw = base64.b64decode(data["images"][0])
OUT_CN.write_bytes(raw)
info = str(data.get("info", ""))
a = np.asarray(Image.open(OUT_CN).convert("RGB"), dtype=np.float32)
b = np.asarray(Image.open(OUT_NO).convert("RGB"), dtype=np.float32)
d = np.abs(a - b)
print("api_with_cn", len(raw), "sha", hashlib.sha256(raw).hexdigest()[:16])
print("mean_abs_vs_no_cn", float(d.mean()), "max", float(d.max()), "same_bytes", OUT_CN.read_bytes() == OUT_NO.read_bytes())
print("info_cn", "ControlNet" in info)
print("info_snip", info[:500].replace("\n", " "))
