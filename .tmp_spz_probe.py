import json
import socket


def rpc(port, payload, timeout=8):
    s = socket.socket()
    s.settimeout(timeout)
    try:
        s.connect(("127.0.0.1", port))
        s.sendall((json.dumps(payload) + "\n").encode("utf-8"))
        data = b""
        while b"\n" not in data:
            chunk = s.recv(1 << 20)
            if not chunk:
                break
            data += chunk
        line = data.split(b"\n", 1)[0]
        return json.loads(line.decode("utf-8"))
    finally:
        s.close()


def main():
    try:
        obj = rpc(8765, {"id": "1", "tool": "describe", "params": {}})
    except Exception as e:
        print("BRIDGE_FAIL", type(e).__name__, e)
        return
    print("ok", obj.get("ok"), "err", obj.get("error"))
    res = obj.get("result") or {}
    tools = res.get("tools") or []
    print("protocol", res.get("protocol_version"), "tools", len(tools))
    print(", ".join(t.get("name", "") for t in tools))


if __name__ == "__main__":
    main()
