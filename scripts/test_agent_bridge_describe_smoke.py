#!/usr/bin/env python3
"""Smoke: if SPZ MCP / Agent Bridge is listening on 127.0.0.1:8765, call describe.

Exit 0 on success or when the socket is closed (feature off / not listening).
Exit 1 only when a connection succeeds but the protocol answer is wrong.
"""
from __future__ import annotations

import json
import socket
import sys


HOST = "127.0.0.1"
PORT = 8765


def main() -> int:
    try:
        with socket.create_connection((HOST, PORT), timeout=1.5) as sock:
            sock.settimeout(5.0)
            req = json.dumps({"id": "smoke", "tool": "describe", "params": {}}) + "\n"
            sock.sendall(req.encode("utf-8"))
            line = b""
            while not line.endswith(b"\n"):
                chunk = sock.recv(4096)
                if not chunk:
                    break
                line += chunk
    except (ConnectionRefusedError, TimeoutError, OSError) as e:
        print(f"[agent-bridge-smoke] not listening ({e}); skip OK")
        return 0

    raw = line.decode("utf-8", errors="replace").strip()
    try:
        resp = json.loads(raw)
    except json.JSONDecodeError:
        print(f"[agent-bridge-smoke] bad JSON: {raw[:200]}")
        return 1

    if not resp.get("ok"):
        print(f"[agent-bridge-smoke] describe failed: {resp.get('error')}")
        return 1
    tools = (resp.get("result") or {}).get("tools") or []
    names = {t.get("name") for t in tools if isinstance(t, dict)}
    if "describe" not in names:
        print(f"[agent-bridge-smoke] catalogue missing describe: {names}")
        return 1
    print(f"[agent-bridge-smoke] ok protocol_version={(resp.get('result') or {}).get('protocol_version')} tools={len(tools)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
