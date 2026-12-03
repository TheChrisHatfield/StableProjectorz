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


print("status before", call("get_generation_status"))
print("generate", call("generate", {"backgrounds": False}, timeout=30))

# Poll until idle
for i in range(90):
    time.sleep(2)
    st = call("get_generation_status")
    print(f"t+{2*(i+1)}s generating={st.get('is_generating')} what={st.get('generating_what')} cooldown={st.get('cooldown_seconds_left')}")
    if not st.get("is_generating") and float(st.get("cooldown_seconds_left") or 0) <= 0.5:
        # allow one extra tick if just finished
        if i > 0:
            break

shot = call("get_viewport_screenshot", {})
out = Path(".tmp_mcp_proj_after_regen.png")
out.write_bytes(base64.b64decode(shot["image_png_base64"]))
print("saved", out, out.stat().st_size)
print("gens", call("list_generations"))
