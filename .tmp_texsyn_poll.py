import json, socket, time, base64, pathlib

HOST, PORT = "127.0.0.1", 8765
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
            raise RuntimeError("closed")
        buf += chunk
    resp = json.loads(buf.split(b"\n", 1)[0].decode())
    if not resp.get("ok"):
        raise RuntimeError(resp.get("error") or resp)
    return resp.get("result")


def main():
    s = socket.create_connection((HOST, PORT), 5)
    idle = False
    try:
        for i in range(50):
            st = call(s, "get_generation_status", {})
            busy = bool(st.get("is_generating") or st.get("final_preparations"))
            print(
                "poll",
                i,
                "gen",
                st.get("is_generating"),
                "what",
                st.get("generating_what"),
                "prep",
                st.get("final_preparations"),
            )
            if i > 0 and not busy:
                idle = True
                print("IDLE")
                break
            time.sleep(3)
        shot = call(s, "get_viewport_screenshot", {}, timeout=45)
        p = OUT / "viewport_after_albedo_gen.png"
        p.write_bytes(base64.b64decode(shot["image_png_base64"]))
        print("SHOT", shot.get("width"), shot.get("height"), p, "idle", idle)
    finally:
        s.close()


if __name__ == "__main__":
    main()
