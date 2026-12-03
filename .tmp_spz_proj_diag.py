import base64
import json
import socket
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


def save_shot(name, params=None):
    shot = call("get_viewport_screenshot", params or {})
    out = Path(name)
    out.write_bytes(base64.b64decode(shot["image_png_base64"]))
    print(f"saved {out} {shot.get('width')}x{shot.get('height')} bytes={out.stat().st_size}")
    return out


state = call("get_app_state")
sd = call("get_sd_gen_settings")
status = call("get_generation_status")
print("STATE", json.dumps({
    "model": state.get("model_name"),
    "selected": state.get("selected_count"),
    "udim": state.get("udim_count"),
    "ckpt": sd.get("sd_checkpoint"),
    "size": [sd.get("sd_width"), sd.get("sd_height")],
    "cn": sd.get("controlnet_models"),
    "klein_img2img": sd.get("klein_img2img_from_cn"),
    "can_gen": status.get("can_gen_art"),
    "generating": status.get("is_generating"),
}, indent=2))

desc = call("describe")
tools = {t["name"]: t for t in desc.get("tools") or []}
print("relevant tools:", sorted(n for n in tools if any(k in n for k in (
    "control", "gen", "project", "mask", "workflow", "camera", "spz"
))))

# Try list_generations + any projection-related spz cmds
if "list_generations" in tools:
    print("generations", json.dumps(call("list_generations"), indent=2)[:2000])

if "list_events" in tools:
    ev = call("list_events", {"filter": "Project"})
    ids = []
    items = ev if isinstance(ev, list) else ev.get("events") or ev.get("items") or []
    for e in items:
        if isinstance(e, dict):
            ids.append(e.get("id") or e.get("name"))
        else:
            ids.append(str(e))
    print("Project events:", ids[:40])
    ev2 = call("list_events", {"filter": "Mask"})
    items2 = ev2 if isinstance(ev2, list) else ev2.get("events") or ev2.get("items") or []
    ids2 = [(e.get("id") if isinstance(e, dict) else str(e)) for e in items2]
    print("Mask events sample:", ids2[:30])

save_shot(".tmp_mcp_proj_off_viewport.png")

# Probe set_controlnet_unit params and current unit 0/1 via set readback if get missing
if "set_controlnet_unit" in tools:
    print("set_controlnet_unit params", tools["set_controlnet_unit"].get("params"))

# Ask spz for workflow / camera if available
if "spz_cmd" in tools:
    for method in (
        "spz.cmd.get_api_capabilities",
        "spz.cmd.get_workflow_state",
        "spz.cmd.get_camera_state",
    ):
        try:
            r = call("spz_cmd", {"method": method})
            print(method, json.dumps(r, indent=2)[:1800])
        except Exception as exc:
            print(method, "->", exc)
