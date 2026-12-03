import base64
import json
import socket
from pathlib import Path


def call(tool, params=None, timeout=45):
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
    obj = json.loads(buf.split(b"\n", 1)[0])
    if not obj.get("ok"):
        raise RuntimeError(obj)
    return obj["result"]


shot = call(
    "get_viewport_screenshot",
    {"min_x": 0.15, "min_y": 0.1, "max_x": 0.85, "max_y": 0.9},
)
out = Path(".tmp_mcp_scene_setup_viewport.png")
out.write_bytes(base64.b64decode(shot["image_png_base64"]))
print("saved", out, out.stat().st_size)

sd = call("get_sd_gen_settings")
print("checkpoint", sd.get("sd_checkpoint"))
print("cn", sd.get("controlnet_models"))
print("klein_img2img", sd.get("klein_img2img_from_cn"))
print("can_gen_art", sd.get("can_gen_art"))
