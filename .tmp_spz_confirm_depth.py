import base64
import json
import socket
import struct
import zlib
from pathlib import Path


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


# Project paths + CN state
print("project", spz("spz.cmd.get_project_path"))
print("data_dir", spz("spz.cmd.get_project_data_dir"))
print("u0 model", spz("spz.cmd.get_controlnet_unit_model", unit=0, index=0, unit_index=0))
print("u0 weight", spz("spz.cmd.get_controlnet_unit_weight", unit=0, index=0, unit_index=0))
print("u0 enabled", spz("spz.cmd.get_controlnet_unit_enabled", unit=0, index=0, unit_index=0))
print("sd", {k: call("get_sd_gen_settings").get(k) for k in (
    "sd_checkpoint", "controlnet_models", "klein_checkpoint", "klein_img2img_from_cn", "can_gen_art"
)})

data = spz("spz.cmd.get_project_data_dir")
data_dir = data.get("path") or data.get("data_dir") or data.get("project_data_dir")
print("resolved data_dir", data_dir)
if data_dir:
    p = Path(data_dir)
    depths = sorted(p.glob("depth_*.png"), key=lambda x: x.stat().st_mtime, reverse=True)[:5]
    print("recent depth byproducts:")
    for d in depths:
        print(f"  {d.name} size={d.stat().st_size} mtime={d.stat().st_mtime}")
        # copy latest for inspection
    if depths:
        latest = depths[0]
        out = Path(".tmp_mcp_last_depth_byproduct.png")
        out.write_bytes(latest.read_bytes())
        print("copied", out, "from", latest.name)

# Export view textures if available (may include depth)
try:
    r = spz("spz.cmd.export_view_textures")
    print("export_view_textures", json.dumps(r, indent=2)[:2000])
except Exception as e:
    print("export_view_textures", e)

gens = call("list_generations")
print("gens", gens)
