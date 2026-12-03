"""Read the live SPZ agent bridge (same socket the MCP server republishes)."""
import base64
import json
import socket
from pathlib import Path

OUT = Path(__file__).with_name(".tmp_spz_scene_viewport.png")


def call(tool, params=None, timeout=40):
    s = socket.socket()
    s.settimeout(timeout)
    try:
        s.connect(("127.0.0.1", 8765))
        req = {"id": "1", "tool": tool, "params": params or {}}
        s.sendall((json.dumps(req) + "\n").encode("utf-8"))
        data = b""
        while b"\n" not in data:
            chunk = s.recv(1 << 20)
            if not chunk:
                break
            data += chunk
        return json.loads(data.split(b"\n", 1)[0].decode("utf-8"))
    finally:
        s.close()


def slim(obj, drop_keys):
    if isinstance(obj, dict):
        return {k: slim(v, drop_keys) for k, v in obj.items() if k not in drop_keys}
    if isinstance(obj, list):
        return [slim(v, drop_keys) for v in obj[:40]]
    if isinstance(obj, str) and len(obj) > 400:
        return obj[:400] + "…"
    return obj


def main():
    described = call("describe")
    tools = (described.get("result") or {}).get("tools") or []
    print("DESCRIBE", described.get("ok"), "tools", len(tools))
    print("NAMES", ", ".join(t.get("name", "") for t in tools))

    state = call("get_app_state")
    print("STATE", json.dumps(slim(state.get("result") or state, {"image_png_base64"}), indent=2)[:8000])

    settings = call("get_sd_gen_settings")
    print("SD", json.dumps(slim(settings.get("result") or settings, set()), indent=2)[:6000])

    gen = call("get_generation_status")
    print("GEN", json.dumps(slim(gen.get("result") or gen, set()), indent=2)[:2000])

    prompt = call("spz_cmd", {"method": "spz.cmd.get_positive_prompt", "params": {}})
    print("PROMPT", json.dumps(slim(prompt.get("result") or prompt, set()), indent=2)[:2000])

    shot = call("get_viewport_screenshot", {"min_x": 0, "min_y": 0, "max_x": 1, "max_y": 1})
    result = shot.get("result") or {}
    b64 = result.get("image_png_base64")
    print(
        "SHOT ok",
        shot.get("ok"),
        "err",
        shot.get("error"),
        "wh",
        result.get("width"),
        result.get("height"),
        "b64",
        bool(b64),
    )
    if isinstance(b64, str) and b64:
        OUT.write_bytes(base64.b64decode(b64))
        print("WROTE", OUT, OUT.stat().st_size)


if __name__ == "__main__":
    main()
