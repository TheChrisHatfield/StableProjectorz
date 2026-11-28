import json
import socket


def mcp(tool, params=None, timeout=90):
    s = socket.socket()
    s.settimeout(timeout)
    s.connect(("127.0.0.1", 8765))
    s.sendall((json.dumps({"id": "1", "tool": tool, "params": params or {}}) + "\n").encode())
    data = b""
    while b"\n" not in data:
        chunk = s.recv(1 << 20)
        if not chunk:
            break
        data += chunk
    s.close()
    return json.loads(data.split(b"\n", 1)[0].decode())


def cmd(method, params=None, timeout=90):
    return mcp("spz_cmd", {"method": method, "params": params or {}}, timeout)


def rpc5555(method, params=None, timeout=360):
    s = socket.socket()
    s.settimeout(timeout)
    s.connect(("127.0.0.1", 5555))
    req = {"jsonrpc": "2.0", "id": 1, "method": method, "params": params or {}}
    s.sendall((json.dumps(req) + "\n").encode())
    data = b""
    while b"\n" not in data:
        chunk = s.recv(1 << 20)
        if not chunk:
            break
        data += chunk
    s.close()
    return json.loads(data.split(b"\n", 1)[0].decode())


def main():
    path = cmd("spz.cmd.get_project_path")
    print("PATH", json.dumps(path.get("result")))
    print("SET_WHAT", json.dumps(cmd("spz.cmd.set_controlnet_unit_what_to_send", {
        "unit_index": 4,
        "what_to_send": "Cryptomatte",
    }).get("result")))
    print("SET_EN", json.dumps(cmd("spz.cmd.set_controlnet_unit_enabled", {
        "unit_index": 4,
        "enabled": True,
    }).get("result")))
    w = cmd("spz.cmd.get_controlnet_unit_what_to_send", {"unit_index": 4})
    e = cmd("spz.cmd.get_controlnet_unit_enabled", {"unit_index": 4})
    print("VERIFY_U4", json.dumps({"what": (w.get("result") or {}).get("what_to_send"),
                                   "enabled": (e.get("result") or {}).get("enabled")}))
    print("STATUS_BEFORE", json.dumps(rpc5555("spz.cmd.cryptomatte_status", timeout=30).get("result")))
    print("ARM", json.dumps(rpc5555("spz.cmd.cryptomatte_arm").get("result"))[:4000])
    print("WRITE", json.dumps(rpc5555("spz.cmd.cryptomatte_write", {"save_npy": True}).get("result"))[:4000])
    print("PREVIEW", json.dumps(cmd("spz.cmd.cryptomatte_preview", {"step": 0}).get("result"))[:2000])
    print("STATUS_AFTER", json.dumps(rpc5555("spz.cmd.cryptomatte_status", timeout=30).get("result"))[:3000])


if __name__ == "__main__":
    main()
