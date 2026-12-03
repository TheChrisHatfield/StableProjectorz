import json
import socket


def rpc(port, method, params=None, timeout=8):
    s = socket.socket()
    s.settimeout(timeout)
    try:
        s.connect(("127.0.0.1", port))
        req = {"jsonrpc": "2.0", "id": 1, "method": method, "params": params or {}}
        s.sendall((json.dumps(req) + "\n").encode("utf-8"))
        data = b""
        while b"\n" not in data:
            chunk = s.recv(65536)
            if not chunk:
                break
            data += chunk
        return json.loads(data.split(b"\n", 1)[0].decode("utf-8"))
    finally:
        s.close()


def main():
    for port in (5555, 5557):
        try:
            status = rpc(port, "spz.cmd.agent_bridge_get_status")
            print("PORT", port, json.dumps(status)[:2000])
        except Exception as e:
            print("PORT", port, "FAIL", type(e).__name__, e)


if __name__ == "__main__":
    main()
