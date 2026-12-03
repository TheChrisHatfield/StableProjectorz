import base64, hashlib, json, urllib.request
from pathlib import Path

DEPTH = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_live_flux_depth.png")
WITH = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_live_flux_cn_8step.png")
OUT = Path(r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz\.tmp_live_flux_no_cn_8step.png")

def b64(p):
    return base64.b64encode(p.read_bytes()).decode()

payload = {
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

req = urllib.request.Request(
    "http://127.0.0.1:7860/sdapi/v1/txt2img",
    data=json.dumps(payload).encode(),
    headers={"Content-Type": "application/json"},
    method="POST",
)
with urllib.request.urlopen(req, timeout=300) as r:
    data = json.loads(r.read().decode())
img = base64.b64decode(data["images"][0])
OUT.write_bytes(img)
info = data.get("info", "")
w = WITH.read_bytes() if WITH.exists() else b""
print("no_cn", len(img), "with_cn", len(w), "same", w == img)
print("sha_no", hashlib.sha256(img).hexdigest()[:16])
if w:
    print("sha_with", hashlib.sha256(w).hexdigest()[:16])
print("info_has_cn", "ControlNet" in str(info))
print("info_snip", str(info)[:400])
