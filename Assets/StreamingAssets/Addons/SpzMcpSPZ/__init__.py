"""
SpzMcpSPZ (SPZ MCP)

Lite panel that turns the host agent bridge socket on/off and sets port/token
for spz-mcp clients. The C# host owns the listener; this add-on only drives
settings over JSON-RPC.
"""

from __future__ import annotations

import os
import sys
from typing import Optional

addon_system_dir = os.path.join(os.path.dirname(__file__), "..", "..", "AddonSystem")
if os.path.exists(addon_system_dir):
    sys.path.insert(0, addon_system_dir)

try:
    import spz
except ImportError:
    print("[SpzMcpSPZ] Error: Could not import spz module")
    raise


ADDON_ID = "SpzMcpSPZ"
ADDON_TITLE = "SPZ MCP"

_panel = None
_el = {}


def _show(msg: str, duration: float = 2.5) -> None:
    try:
        spz.get_api().ui_chrome.show_status_text(msg, duration=duration)
    except Exception:
        print(f"[{ADDON_ID}] {msg}")


def _get_status() -> dict:
    try:
        result = spz.get_api().agent_bridge.get_status()
        return result if isinstance(result, dict) else {}
    except Exception as e:
        return {"success": False, "error": str(e)}


def _apply_settings(listen: bool, port: int, token: str) -> dict:
    try:
        result = spz.get_api().agent_bridge.apply_settings(listen=listen, port=port, token=token)
        return result if isinstance(result, dict) else {}
    except Exception as e:
        return {"success": False, "error": str(e)}


def _panel_value_text(key: str, default: str = "") -> str:
    if _panel is None:
        return default
    element = _el.get(key)
    if not element:
        return default
    try:
        raw = _panel.get_value(element)
    except Exception:
        return default
    if raw is None:
        return default
    return str(raw).strip()


def _panel_listen_desired() -> bool:
    raw = _panel_value_text("listen", "Off").lower()
    return raw in ("1", "true", "on", "yes", "listen")


def _panel_port() -> int:
    raw = _panel_value_text("port", "8765")
    try:
        port = int(float(raw))
    except (TypeError, ValueError):
        return 8765
    if port < 1 or port > 65535:
        return 8765
    return port


def _format_status(status: dict) -> str:
    if not status:
        return "Status unavailable"
    if status.get("success") is False and status.get("error"):
        return f"Error: {status.get('error')}"
    listening = bool(status.get("listening"))
    listen = bool(status.get("listen"))
    addon_enabled = bool(status.get("addon_enabled", True))
    host = status.get("host", "127.0.0.1")
    port = status.get("port", 8765)
    has_token = bool(status.get("has_token"))
    last_error = str(status.get("last_error") or "").strip()
    if not addon_enabled:
        return "Add-on disabled (enable in Add-on Manager)"
    if listening:
        tok = "token on" if has_token else "no token"
        return f"Listening on {host}:{port} ({tok})"
    if listen:
        if last_error:
            return f"Want listen but stopped — {last_error}"
        return f"Listen on, not bound yet ({host}:{port})"
    return f"Stopped (port {port})"


def _refresh_status_field(status: Optional[dict] = None) -> None:
    if _panel is None:
        return
    sid = _el.get("status")
    if not sid:
        return
    if status is None:
        status = _get_status()
    try:
        _panel.set_value(sid, _format_status(status))
    except Exception:
        pass
    # Mirror host listen flag into the Listen field when refreshing.
    lid = _el.get("listen")
    if lid and isinstance(status, dict) and "listen" in status:
        try:
            _panel.set_value(lid, "On" if status.get("listen") else "Off")
        except Exception:
            pass
    pid = _el.get("port")
    if pid and isinstance(status, dict) and status.get("port") is not None:
        try:
            _panel.set_value(pid, str(int(status.get("port"))))
        except Exception:
            pass


def refresh_status() -> bool:
    status = _get_status()
    _refresh_status_field(status)
    _show(_format_status(status), duration=2.0)
    return bool(status.get("success", True))


def enable_listen() -> bool:
    if _panel is None:
        return False
    _panel.set_value(_el["listen"], "On")
    return apply_settings()


def disable_listen() -> bool:
    if _panel is None:
        return False
    _panel.set_value(_el["listen"], "Off")
    return apply_settings()


def apply_settings() -> bool:
    if _panel is None:
        return False
    listen = _panel_listen_desired()
    port = _panel_port()
    token = _panel_value_text("token", "")
    _panel.set_value(_el["port"], str(port))
    status = _apply_settings(listen, port, token)
    _refresh_status_field(status)
    ok = bool(status.get("success"))
    if ok:
        _show(_format_status(status), duration=2.5)
    else:
        _show(str(status.get("error") or "Apply failed"), duration=3.5)
    return ok


def register() -> None:
    global _panel

    api = spz.get_api()
    status = _get_status()
    listen_default = "On" if status.get("listen") else "Off"
    port_default = str(int(status.get("port") or 8765))
    token_default = ""

    _panel = api.ui.create_panel(ADDON_ID, ADDON_TITLE)
    if not _panel:
        raise RuntimeError(
            f"[{ADDON_ID}] create_panel failed — refusing successful load so Unity tears down the ribbon shell"
        )

    _el["status"] = _panel.add_text_input("Status", _format_status(status))
    _el["listen"] = _panel.add_text_input("Listen (On/Off)", listen_default)
    _el["port"] = _panel.add_text_input("Port (loopback)", port_default)
    _el["token"] = _panel.add_text_input("Token (optional)", token_default)

    _panel.add_button("Enable Listen", "enable_listen")
    _panel.add_button("Disable Listen", "disable_listen")
    _panel.add_button("Apply Settings", "apply_settings")
    _panel.add_button("Refresh Status", "refresh_status")

    print(f"[{ADDON_ID}] Registered")
    _show("SPZ MCP panel ready. Enable Listen + Apply so spz-mcp can connect.", duration=3.5)


def unregister() -> None:
    global _panel
    # Turning the add-on off in Add-on Manager stops the host listener via C# gate.
    _panel = None
    print(f"[{ADDON_ID}] Unregistered")
