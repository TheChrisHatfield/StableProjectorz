import json
import socket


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
    obj = json.loads(buf.split(b"\n", 1)[0].decode("utf-8", "replace"))
    if not obj.get("ok"):
        raise RuntimeError(obj)
    return obj.get("result")


def spz(method, **params):
    return call("spz_cmd", {"method": method, **params})


for i in range(3):
    print(f"--- unit {i} ---")
    for m in (
        "spz.cmd.get_controlnet_unit_enabled",
        "spz.cmd.get_controlnet_unit_model",
        "spz.cmd.get_controlnet_unit_weight",
    ):
        try:
            print(m, spz(m, unit=i, index=i, unit_index=i))
        except Exception as exc:
            print(m, exc)

for m in (
    "spz.cmd.get_projection_camera_count",
    "spz.cmd.get_projection_camera_pos",
    "spz.cmd.get_projection_camera_rot",
    "spz.cmd.get_camera_pos",
    "spz.cmd.get_camera_rot",
    "spz.cmd.get_camera_fov",
    "spz.cmd.get_sd_workflow_options",
    "spz.cmd.get_display_mode",
):
    try:
        print(m, json.dumps(spz(m), indent=2)[:1200])
    except Exception as e:
        print(m, e)

# Also try agent get status
try:
    print("agent_bridge_get_status", json.dumps(spz("spz.cmd.agent_bridge_get_status"), indent=2)[:1500])
except Exception as e:
    print(e)
