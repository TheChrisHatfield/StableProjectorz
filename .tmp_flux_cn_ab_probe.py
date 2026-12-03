"""Direct Forge API A/B: does InstantX Flux Union-Pro depth actually steer output?

Bypasses Unity entirely. Same seed/prompt/size:
  A = txt2img, no alwayson.
  B = txt2img + alwayson ControlNet (Union-Pro, module None, type_filter Depth,
      synthetic radial depth plate).
If B == A (pixel-identical or near), depth is NOT being applied.
If B differs strongly, depth IS applied.
"""
import base64
import io
import json
import sys
import time
import urllib.request

import numpy as np
from PIL import Image

BASE = "http://127.0.0.1:7860"
OUT_A = r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_ab_no_cn.png"
OUT_B = r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_ab_with_cn.png"
OUT_DEPTH = r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_ab_depth.png"


def wait_up(timeout=600):
    t0 = time.time()
    while time.time() - t0 < timeout:
        try:
            with urllib.request.urlopen(BASE + "/sdapi/v1/options", timeout=5) as r:
                if r.status == 200:
                    return True
        except Exception:
            pass
        time.sleep(5)
    return False


def post(path, payload, timeout=1800):
    req = urllib.request.Request(
        BASE + path,
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json"},
    )
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return json.loads(r.read().decode("utf-8"))


def make_depth_plate(w=512, h=512):
    """Radial bump: bright center (near), dark edges (far). Unmistakable structure."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = w / 2, h / 2
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / (w / 2)
    v = np.clip(1.0 - d, 0, 1) ** 1.5
    img = (v * 255).astype(np.uint8)
    rgb = np.stack([img, img, img], axis=-1)
    im = Image.fromarray(rgb, "RGB")
    im.save(OUT_DEPTH)
    buf = io.BytesIO()
    im.save(buf, format="PNG")
    return base64.b64encode(buf.getvalue()).decode("ascii")


def find_union_model():
    with urllib.request.urlopen(BASE + "/controlnet/model_list", timeout=30) as r:
        data = json.loads(r.read().decode("utf-8"))
    models = data.get("model_list", [])
    for m in models:
        if "union" in m.lower() and "flux" in m.lower():
            return m
    return models[0] if models else None


def decode_first_image(resp):
    imgs = resp.get("images") or []
    if not imgs:
        return None
    b64 = imgs[0]
    if b64.startswith("data:image"):
        b64 = b64.split(",", 1)[1]
    return Image.open(io.BytesIO(base64.b64decode(b64))).convert("RGB")


def main():
    if not wait_up():
        print("FORGE_DOWN")
        return 2

    model = find_union_model()
    print("cn_model:", model)
    if not model:
        print("NO_CN_MODEL")
        return 3

    depth_b64 = make_depth_plate()

    base_payload = {
        "prompt": "a glossy red sphere on a wooden table, studio photo",
        "negative_prompt": "",
        "seed": 12345,
        "width": 512,
        "height": 512,
        "steps": 8,
        "cfg_scale": 1.0,
        "sampler_name": "Euler",
        "scheduler": "Simple",
        "batch_size": 1,
        "n_iter": 1,
    }

    print("running A (no controlnet)...", flush=True)
    resp_a = post("/sdapi/v1/txt2img", dict(base_payload))
    img_a = decode_first_image(resp_a)
    if img_a is None:
        print("A_FAILED", json.dumps(resp_a)[:500])
        return 4
    img_a.save(OUT_A)

    payload_b = dict(base_payload)
    payload_b["alwayson_scripts"] = {
        "controlnet": {
            "args": [{
                "enabled": True,
                "image": depth_b64,
                "module": "None",
                "model": model,
                "weight": 1.0,
                "resize_mode": "Crop and Resize",
                "low_vram": True,
                "processor_res": -1,
                "threshold_a": 0.5,
                "threshold_b": 0.5,
                "guidance_start": 0.0,
                "guidance_end": 1.0,
                "control_mode": "Balanced",
                "type_filter": "Depth",
            }]
        }
    }
    print("running B (Union-Pro depth)...", flush=True)
    resp_b = post("/sdapi/v1/txt2img", payload_b)
    img_b = decode_first_image(resp_b)
    if img_b is None:
        print("B_FAILED", json.dumps(resp_b)[:500])
        return 5
    img_b.save(OUT_B)

    a = np.asarray(img_a, dtype=np.float32)
    b = np.asarray(img_b, dtype=np.float32)
    mean_abs = float(np.mean(np.abs(a - b)))
    max_abs = float(np.max(np.abs(a - b)))
    frac_changed = float(np.mean(np.any(np.abs(a - b) > 8, axis=-1)))
    print(f"RESULT mean_abs={mean_abs:.3f} max_abs={max_abs:.1f} frac_pixels_changed={frac_changed:.4f}")
    print("VERDICT:", "DEPTH_APPLIED" if mean_abs > 5.0 else "DEPTH_IGNORED")
    return 0


if __name__ == "__main__":
    sys.exit(main())
