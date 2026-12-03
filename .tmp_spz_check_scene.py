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
    obj = json.loads(buf.split(b"\n", 1)[0].decode("utf-8", "replace"))
    if not obj.get("ok"):
        raise RuntimeError(f"{tool}: {obj}")
    return obj.get("result")


def main():
    state = call("get_app_state")
    status = call("get_generation_status")
    sd = call("get_sd_gen_settings")

    # Best-effort CN unit details if tool exists
    cn_units = None
    try:
        desc = call("describe")
        names = {t.get("name") for t in (desc.get("tools") or [])}
        if "get_controlnet_units" in names:
            cn_units = call("get_controlnet_units")
        elif "list_controlnet_units" in names:
            cn_units = call("list_controlnet_units")
    except Exception as exc:
        print("cn detail skipped:", exc)

    shot = call("get_viewport_screenshot", {})
    out = Path(".tmp_mcp_scene_check.png")
    key = "image_png_base64" if "image_png_base64" in shot else None
    if key:
        raw = base64.b64decode(shot[key])
        out.write_bytes(raw)
        # rough non-black check
        nonzero = sum(1 for b in raw[100:5000] if b not in (0, 255))
        print(f"screenshot: {out} bytes={len(raw)} wh={shot.get('width')}x{shot.get('height')} sample_nonzero~{nonzero}")

    report = {
        "model_loaded": state.get("model_loaded"),
        "model_name": state.get("model_name"),
        "mesh_count": state.get("mesh_count"),
        "selected_count": state.get("selected_count"),
        "sd_connected": state.get("sd_connected"),
        "sd_url": state.get("sd_url"),
        "sd_checkpoint": sd.get("sd_checkpoint"),
        "sd_sampler": sd.get("sd_sampler"),
        "sd_steps": sd.get("sd_steps"),
        "sd_cfg_scale": sd.get("sd_cfg_scale"),
        "sd_width": sd.get("sd_width"),
        "sd_height": sd.get("sd_height"),
        "controlnet_models": sd.get("controlnet_models"),
        "klein_checkpoint": sd.get("klein_checkpoint"),
        "klein_img2img_from_cn": sd.get("klein_img2img_from_cn"),
        "can_gen_art": sd.get("can_gen_art") or status.get("can_gen_art"),
        "can_gen_bg": status.get("can_gen_bg"),
        "is_generating": status.get("is_generating"),
        "cooldown_seconds_left": status.get("cooldown_seconds_left"),
        "positive_prompt_len": len(sd.get("positive_prompt") or ""),
        "cn_units_detail": cn_units,
    }
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
