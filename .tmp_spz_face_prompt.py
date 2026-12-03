import base64
import json
import socket
import time
from pathlib import Path


def call(tool, params=None, timeout=120):
    s = socket.create_connection(("127.0.0.1", 8765), timeout=5)
    s.settimeout(timeout)
    s.sendall((json.dumps({"id": "1", "tool": tool, "params": params or {}}) + "\n").encode())
    buf = b""
    while b"\n" not in buf:
        chunk = s.recv(1024 * 1024)
        if not chunk:
            break
        buf += chunk
    s.close()
    obj = json.loads(buf.split(b"\n", 1)[0].decode("utf-8", "replace"))
    if not obj.get("ok"):
        raise RuntimeError(f"{tool}: {obj}")
    return obj.get("result")


# Face-locked prompt so even without working CN the silhouette fills with a head, not a full body
face_pos = (
    "close-up portrait face only, head and neck fill the frame, bald male face, "
    "colormap albedo, muted realistic skin tones, painterly NPR texture, "
    "no full body, no torso, no legs, front-facing face matching depth silhouette"
)
face_neg = (
    "full body, standing figure, legs, feet, arms outstretched, wide shot, "
    "multiple people, background, shadows, photorealistic, hair, facial hair"
)

print(call("set_sd_gen_settings", {
    "positive_prompt": face_pos,
    "negative_prompt": face_neg,
    "steps": 4,
    "cfg_scale": 1.0,
    "width": 512,
    "height": 512,
}))

print("u0", call("set_controlnet_unit", {
    "unit": 0,
    "model": "FLUX.2-dev-Fun-Controlnet-Union",
    "what_to_send": "Depth",
    "activated": True,
    "weight": 1.25,
}))
print("u1 off", call("set_controlnet_unit", {
    "unit": 1, "model": "None", "what_to_send": "None", "activated": False,
}))

print("gen", call("generate", {"backgrounds": False}))
for i in range(60):
    time.sleep(2)
    st = call("get_generation_status")
    print(f"t+{2*(i+1)}s gen={st.get('is_generating')} what={st.get('generating_what')}")
    if not st.get("is_generating") and i > 0:
        break

shot = call("get_viewport_screenshot", {})
out = Path(".tmp_mcp_proj_face_prompt.png")
out.write_bytes(base64.b64decode(shot["image_png_base64"]))
print("saved", out, out.stat().st_size)
