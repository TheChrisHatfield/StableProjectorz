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


def spz(method, **params):
    return call("spz_cmd", {"method": method, **params})


# Collapse unit1 ContentCam co-opt so Hub does not force img2img
print("u1 clear", call("set_controlnet_unit", {
    "unit": 1,
    "model": "None",
    "what_to_send": "None",
    "activated": False,
}))

# Ensure unit0 depth CN strong
print("u0", call("set_controlnet_unit", {
    "unit": 0,
    "model": "FLUX.2-dev-Fun-Controlnet-Union",
    "what_to_send": "Depth",
    "activated": True,
    "weight": 1.0,
}))

# Try sync view -> projection camera if cmds exist
for m, kwargs in (
    ("spz.cmd.set_projection_camera_pos", None),
    ("spz.cmd.set_camera_pos", None),
):
    pass

cam = spz("spz.cmd.get_camera_pos")
rot = spz("spz.cmd.get_camera_rot")
fov = spz("spz.cmd.get_camera_fov")
print("view cam", cam, rot, fov)

# Best-effort: set projection camera to match view
for method, payload in (
    ("spz.cmd.set_projection_camera_pos", {"x": cam.get("x"), "y": cam.get("y"), "z": cam.get("z")}),
    ("spz.cmd.set_projection_camera_rot", {"x": rot.get("x"), "y": rot.get("y"), "z": rot.get("z"), "w": rot.get("w")}),
):
    try:
        print(method, spz(method, **{k: v for k, v in payload.items() if v is not None}))
    except Exception as exc:
        print(method, "->", exc)

sd = call("get_sd_gen_settings")
print("klein_img2img", sd.get("klein_img2img_from_cn"), "cn", sd.get("controlnet_models"))
st = call("get_generation_status")
print("can_gen", st.get("can_gen_art"))

print("generate", call("generate", {"backgrounds": False}))
for i in range(120):
    time.sleep(2)
    st = call("get_generation_status")
    print(f"t+{2*(i+1)}s gen={st.get('is_generating')} what={st.get('generating_what')}")
    if not st.get("is_generating") and i > 0:
        break

shot = call("get_viewport_screenshot", {})
out = Path(".tmp_mcp_proj_txt2img_depth.png")
out.write_bytes(base64.b64decode(shot["image_png_base64"]))
print("saved", out, out.stat().st_size)
print("gens", call("list_generations"))
print("after img2img flag", call("get_sd_gen_settings").get("klein_img2img_from_cn"))
