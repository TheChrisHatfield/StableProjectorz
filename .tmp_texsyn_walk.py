"""Drive Texture Synthesis via the SPZ agent bridge (127.0.0.1:8765)."""
from __future__ import annotations

import base64
import json
import pathlib
import socket
import time
import urllib.error
import urllib.request

HOST, PORT = "127.0.0.1", 8765
HTTP = "http://127.0.0.1:5557"
OUT = pathlib.Path(__file__).resolve().parent / ".tmp_texsyn_demo"
OUT.mkdir(exist_ok=True)


def call(sock, tool, params=None, timeout=45):
    req = {"id": str(time.time_ns()), "tool": tool, "params": params or {}}
    sock.sendall((json.dumps(req, separators=(",", ":")) + "\n").encode())
    sock.settimeout(timeout)
    buf = b""
    while b"\n" not in buf:
        chunk = sock.recv(1024 * 1024)
        if not chunk:
            raise RuntimeError("bridge closed")
        buf += chunk
    resp = json.loads(buf.split(b"\n", 1)[0].decode())
    if not resp.get("ok"):
        raise RuntimeError(str(resp.get("error") or resp))
    return resp.get("result")


def http_json(path, payload, timeout=60):
    body = json.dumps(payload).encode()
    req = urllib.request.Request(
        HTTP + path,
        data=body,
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.status, json.loads(r.read().decode())


def shot(sock, name):
    data = call(sock, "get_viewport_screenshot", {}, timeout=45)
    path = OUT / name
    path.write_bytes(base64.b64decode(data["image_png_base64"]))
    print("SHOT", data.get("width"), data.get("height"), path)
    return path


def main():
    s = socket.create_connection((HOST, PORT), 5)
    try:
        state = call(s, "get_app_state")
        keep = (
            "app_version",
            "sd_connected",
            "sd_url",
            "model_loaded",
            "model_name",
            "mesh_count",
            "selected_count",
            "udim_count",
            "is_generating",
            "sd_checkpoint",
            "sd_vae",
            "sd_steps",
            "sd_width",
            "sd_height",
            "can_gen_art",
        )
        print("STATE", json.dumps({k: state.get(k) for k in keep}, default=str))
        st = call(s, "get_generation_status")
        print(
            "GEN",
            st.get("is_generating"),
            st.get("generating_what"),
            "prep",
            st.get("final_preparations"),
        )
        if st.get("is_generating") or st.get("final_preparations"):
            print("STOP leftover gen")
            try:
                print("STOP_RES", call(s, "stop_generation", {}))
            except Exception as e:
                print("STOP_ERR", e)
            time.sleep(1.5)

        tabs = call(s, "spz_cmd", {"method": "spz.cmd.get_ribbon_tabs", "params": {}})
        print("TABS", tabs.get("tabs") if isinstance(tabs, dict) else tabs)
        call(s, "show_status", {"text": "NPR albedo prompt + condensed LoRA", "duration": 4})
        try:
            print("UNLOAD", http_json("/unload_addon", {"addon_id": "TextureSynthesisSPZ"}))
        except Exception as e:
            print("UNLOAD_ERR", e)
        time.sleep(0.4)
        try:
            print("LOAD", http_json("/load_addon", {"addon_id": "TextureSynthesisSPZ"}))
        except Exception as e:
            print("LOAD_ERR", e)
        time.sleep(1.0)
        sw = call(
            s,
            "spz_cmd",
            {
                "method": "spz.cmd.set_ribbon_tab",
                "params": {"tab": "addon_TextureSynthesisSPZ"},
            },
        )
        print("SWITCH", sw)
        try:
            print("FOCUS", call(s, "focus_camera", {}))
        except Exception as e:
            print("FOCUS_ERR", e)
        shot(s, "retry_01_tab.png")

        sd = call(s, "get_sd_gen_settings")
        print("PROMPT_BEFORE", (sd.get("positive_prompt") or "")[:240])

        try:
            code, body = http_json(
                "/invoke_callback",
                {"addon_id": "TextureSynthesisSPZ", "callback": "generate_albedo"},
            )
            print("INVOKE", code, body)
        except urllib.error.HTTPError as e:
            print("INVOKE_HTTP", e.code, e.read()[:400])
            return
        except Exception as e:
            print("INVOKE_ERR", e)
            return

        time.sleep(0.8)
        sd2 = call(s, "get_sd_gen_settings")
        print("PROMPT_AFTER", (sd2.get("positive_prompt") or "")[:320])
        print("NEG_AFTER", (sd2.get("negative_prompt") or "")[:200])
        shot(s, "retry_02_started.png")

        idle = False
        for i in range(80):
            g = call(s, "get_generation_status")
            busy = bool(g.get("is_generating") or g.get("final_preparations"))
            if i % 5 == 0 or not busy:
                print(
                    "poll",
                    i,
                    "gen",
                    g.get("is_generating"),
                    "what",
                    g.get("generating_what"),
                    "prep",
                    g.get("final_preparations"),
                )
            if i > 0 and not busy:
                idle = True
                break
            time.sleep(2)
        print("DONE_IDLE", idle)
        shot(s, "retry_03_after.png")
    finally:
        s.close()


if __name__ == "__main__":
    main()
