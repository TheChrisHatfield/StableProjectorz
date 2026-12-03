"""Probe Neo: does RefControl + ImageStitch yield color vs depth plate on distilled Klein?"""
import base64, io, json, urllib.request
from pathlib import Path
from PIL import Image, ImageDraw

OUT = str(Path(__file__).resolve().parent)

def uri(img):
    b = io.BytesIO(); img.save(b, format="PNG")
    return "data:image/png;base64," + base64.b64encode(b.getvalue()).decode()

depth = Image.new("RGB", (512, 512), (30, 30, 30))
d = ImageDraw.Draw(depth)
d.ellipse((90, 50, 420, 460), fill=(200, 200, 200))
d.ellipse((170, 140, 250, 220), fill=(80, 80, 80))
d.ellipse((280, 140, 360, 220), fill=(80, 80, 80))

# gray mesh-like ContentCam stand-in
gray_cam = Image.new("RGB", (512, 512), (70, 70, 70))
g = ImageDraw.Draw(gray_cam)
g.ellipse((100, 60, 410, 450), fill=(140, 140, 140))

# colorful style
style = Image.new("RGB", (512, 512), (210, 170, 140))
s = ImageDraw.Draw(style)
s.ellipse((120, 80, 390, 400), fill=(180, 120, 90))
s.ellipse((180, 160, 240, 220), fill=(40, 80, 160))
s.ellipse((280, 160, 340, 220), fill=(40, 80, 160))

def run(name, refs, prompt, steps=4, cfg=1.0):
    payload = {
        "prompt": prompt,
        "steps": steps,
        "cfg_scale": cfg,
        "width": 512,
        "height": 512,
        "sampler_name": "Euler",
        "scheduler": "Beta",
        "seed": 123,
        "batch_size": 1,
        "n_iter": 1,
        "alwayson_scripts": {"imagestitch integrated": {"args": [True, refs, 1024.0]}},
    }
    req = urllib.request.Request(
        "http://127.0.0.1:7860/sdapi/v1/txt2img",
        data=json.dumps(payload).encode(),
        headers={"Content-Type": "application/json"},
    )
    try:
        with urllib.request.urlopen(req, timeout=240) as resp:
            data = json.loads(resp.read().decode())
        b64 = data["images"][0]
        if b64.startswith("data:"):
            b64 = b64.split(",", 1)[1]
        out = Image.open(io.BytesIO(base64.b64decode(b64))).convert("RGB")
        out.save(f"{OUT}/probe_{name}.png")
        px = list(out.resize((64, 64)).getdata())
        dp = list(depth.resize((64, 64)).getdata())
        chroma = sum(max(p) - min(p) for p in px) / len(px) / 255.0
        mad = sum(abs((0.299*a[0]+0.587*a[1]+0.114*a[2]) - (0.299*b[0]+0.587*b[1]+0.114*b[2])) for a, b in zip(px, dp)) / len(px) / 255.0
        print(f"{name}: chroma={chroma:.3f} mad_depth={mad:.3f}")
    except Exception as e:
        print(f"{name}: FAIL {e}")

lora = "<lora:flux2_klein_4b_refcontrol_depth:0.9> refcontrol"
prompt = f"{lora}, bald male face albedo, muted skin tones, painterly texture"

run("A_depth_graycam", [uri(depth), uri(gray_cam)], prompt)
run("B_depth_color", [uri(depth), uri(style)], prompt)
run("C_color_depth", [uri(style), uri(depth)], prompt)  # HF left=ref right=depth
run("D_depth_only", [uri(depth)], prompt)
print("done")
