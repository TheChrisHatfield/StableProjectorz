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


# Full viewport
shot = call("get_viewport_screenshot", {})
out = Path(".tmp_mcp_scene_full_viewport.png")
out.write_bytes(base64.b64decode(shot["image_png_base64"]))
print("full shot", out.stat().st_size, "size", shot.get("width"), shot.get("height"))

# Peek events that might help visibility
try:
    events = call("list_events", {"filter": "Camera"})
    names = [e.get("id") or e.get("name") for e in (events if isinstance(events, list) else events.get("events", []))]
    print("camera events sample:", names[:30])
except Exception as exc:
    print("events", exc)

call("focus_camera", {})
shot2 = call("get_viewport_screenshot", {})
out2 = Path(".tmp_mcp_scene_after_focus.png")
out2.write_bytes(base64.b64decode(shot2["image_png_base64"]))
print("after focus", out2.stat().st_size)
