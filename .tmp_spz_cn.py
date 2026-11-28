import json
import socket


def call(tool, params=None, timeout=20):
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


def main():
    opts = call("spz_cmd", {"method": "spz.cmd.get_sd_workflow_options", "params": {}})
    print("OPTS", json.dumps(opts.get("result") or opts, indent=2)[:2500])
    count = call("spz_cmd", {"method": "spz.cmd.get_controlnet_unit_count", "params": {}})
    print("CN_COUNT", json.dumps(count.get("result") or count)[:500])
    n = int(((count.get("result") or {}).get("count") or 0))
    for i in range(min(n, 4)):
        for method in (
            "spz.cmd.get_controlnet_unit_enabled",
            "spz.cmd.get_controlnet_unit_model",
            "spz.cmd.get_controlnet_unit_weight",
        ):
            r = call("spz_cmd", {"method": method, "params": {"index": i, "unit_index": i}})
            print(i, method.split("_")[-1], json.dumps(r.get("result") or r)[:400])


if __name__ == "__main__":
    main()
