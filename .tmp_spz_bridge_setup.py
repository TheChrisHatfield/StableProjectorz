#!/usr/bin/env python3
"""Drive SPZ agent bridge to set up Klein + Flux2 ControlNet Gen Art scene."""
from __future__ import annotations

import json
import socket
import sys
from pathlib import Path

HOST, PORT = "127.0.0.1", 8765


def call(tool: str, params: dict | None = None, timeout: float = 60.0):
    s = socket.create_connection((HOST, PORT), timeout=5)
    s.settimeout(timeout)
    req = json.dumps({"id": "1", "tool": tool, "params": params or {}}) + "\n"
    s.sendall(req.encode())
    buf = b""
    while True:
        chunk = s.recv(1024 * 1024)
        if not chunk:
            break
        buf += chunk
        if b"\n" in buf:
            break
    s.close()
    line = buf.split(b"\n", 1)[0].decode("utf-8", "replace")
    obj = json.loads(line)
    if not obj.get("ok"):
        raise RuntimeError(f"{tool} failed: {obj}")
    return obj.get("result")


def dump(label: str, data, limit: int = 3500):
    text = json.dumps(data, indent=2, default=str)
    print(f"\n=== {label} ===")
    print(text[:limit])
    if len(text) > limit:
        print(f"... truncated ({len(text)} chars)")


def main() -> int:
    state = call("get_app_state")
    dump("get_app_state", state)

    status = call("get_generation_status")
    dump("get_generation_status", status)

    sd_before = call("get_sd_gen_settings")
    dump("get_sd_gen_settings (before)", sd_before)

    # List checkpoints so we can pick Klein if needed
    try:
        opts = call("list_sd_options")
        dump("list_sd_options", opts, limit=4000)
    except Exception as exc:
        print(f"list_sd_options skipped: {exc}")

    print("\n=== prepare_flux_klein_test ===")
    prepared = call(
        "prepare_flux_klein_test",
        {"checkpoint": "flux-2-klein-4b", "width": 512, "height": 512},
        timeout=90,
    )
    dump("prepare result", prepared)

    # Prefer Flux2 Fun-Controlnet on unit 0 + Depth if prepare did not select it
    flux_selected = False
    if isinstance(prepared, dict):
        flux_selected = bool(prepared.get("klein_flux_controlnet_selected"))

    if not flux_selected:
        print("\n=== set_controlnet_unit unit0 Flux2 depth (fallback) ===")
        try:
            cn0 = call(
                "set_controlnet_unit",
                {
                    "unit": 0,
                    "model": "Fun-Controlnet-Union",
                    "what_to_send": "Depth",
                    "activated": True,
                    "weight": 1.0,
                },
            )
            dump("unit0", cn0)
        except Exception as exc:
            print(f"unit0 set failed: {exc}")

    # Arm unit 1 for ContentCam img2img if no CustomFile
    init_src = ""
    if isinstance(prepared, dict):
        init_src = str(prepared.get("klein_init_source") or "")
    if init_src != "CustomFile":
        print("\n=== set_controlnet_unit unit1 ContentCam img2img ===")
        try:
            cn1 = call(
                "set_controlnet_unit",
                {
                    "unit": 1,
                    "model": "None",
                    "what_to_send": "ContentCam",
                    "activated": True,
                },
            )
            dump("unit1", cn1)
        except Exception as exc:
            print(f"unit1 set failed: {exc}")

    # Focus camera on selection if meshes exist
    try:
        call("focus_camera", {})
        print("\nfocus_camera: ok")
    except Exception as exc:
        print(f"\nfocus_camera skipped: {exc}")

    sd_after = call("get_sd_gen_settings")
    dump("get_sd_gen_settings (after)", sd_after)

    status_after = call("get_generation_status")
    dump("get_generation_status (after)", status_after)

    # Save a small viewport crop proof (not full base64 dump)
    try:
        shot = call(
            "get_viewport_screenshot",
            {"min_x": 0.2, "min_y": 0.2, "max_x": 0.8, "max_y": 0.8},
            timeout=45,
        )
        if isinstance(shot, dict):
            b64 = shot.get("image_base64") or shot.get("png_base64") or ""
            out = Path(".tmp_mcp_scene_setup_viewport.png")
            # result shapes vary; try common keys
            for key in ("image_base64", "png_base64", "base64", "image"):
                if key in shot and isinstance(shot[key], str) and len(shot[key]) > 100:
                    import base64

                    raw = shot[key]
                    if "," in raw[:40]:
                        raw = raw.split(",", 1)[1]
                    out.write_bytes(base64.b64decode(raw))
                    print(f"\nviewport screenshot saved: {out} ({out.stat().st_size} bytes)")
                    break
            else:
                dump("screenshot meta", {k: (len(v) if isinstance(v, str) else v) for k, v in shot.items()})
    except Exception as exc:
        print(f"screenshot skipped: {exc}")

    print("\nSCENE SETUP COMPLETE")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        raise SystemExit(1)
