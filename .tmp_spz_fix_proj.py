import json
import socket


def call(tool, params=None, timeout=60):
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


print("BEFORE")
for i in range(2):
    print(i, "enabled", spz("spz.cmd.get_controlnet_unit_enabled", unit_index=i, index=i, unit=i))
    print(i, "model", spz("spz.cmd.get_controlnet_unit_model", unit_index=i, index=i, unit=i))
    print(i, "weight", spz("spz.cmd.get_controlnet_unit_weight", unit_index=i, index=i, unit=i))

# Unit 0: Flux depth CN at full weight
u0 = call(
    "set_controlnet_unit",
    {
        "unit": 0,
        "model": "FLUX.2-dev-Fun-Controlnet-Union",
        "what_to_send": "Depth",
        "activated": True,
        "weight": 1.0,
    },
)
print("set u0", json.dumps(u0, indent=2)[:1200])

# Unit 1: ContentCam img2img (viewport-aligned) — CustomFile style ref warps projection frustum
u1 = call(
    "set_controlnet_unit",
    {
        "unit": 1,
        "model": "None",
        "what_to_send": "ContentCam",
        "activated": True,
        "weight": 0.0,  # co-opt only; model None
    },
)
print("set u1", json.dumps(u1, indent=2)[:1200])

print("AFTER")
for i in range(2):
    print(i, "enabled", spz("spz.cmd.get_controlnet_unit_enabled", unit_index=i, index=i, unit=i))
    print(i, "model", spz("spz.cmd.get_controlnet_unit_model", unit_index=i, index=i, unit=i))
    print(i, "weight", spz("spz.cmd.get_controlnet_unit_weight", unit_index=i, index=i, unit=i))

sd = call("get_sd_gen_settings")
print("cn models", sd.get("controlnet_models"))
print("klein_img2img", sd.get("klein_img2img_from_cn"))
print("can_gen_art", sd.get("can_gen_art"))
