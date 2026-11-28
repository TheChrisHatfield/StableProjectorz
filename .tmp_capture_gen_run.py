#!/usr/bin/env python3
"""Capture SPZ + Neo generation evidence for Klein vs traditional comparison."""
from __future__ import annotations

import argparse
import base64
import json
import shutil
import socket
import time
from datetime import datetime
from pathlib import Path

HOST, PORT = "127.0.0.1", 8765
NEO_ROOT = Path(r"E:\DRIVE_DOWNLOADS\FORGE_NEO_TRUE_REPO\neo")
OUT_ROOT = Path(__file__).resolve().parent / ".tmp_gen_compare"


def call(tool: str, params: dict | None = None, timeout: float = 60.0):
    s = socket.create_connection((HOST, PORT), timeout=5)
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


def spz(method: str, **params):
    return call("spz_cmd", {"method": method, **params})


def snapshot(label: str, run_dir: Path) -> dict:
    run_dir.mkdir(parents=True, exist_ok=True)
    data = {
        "captured_at": datetime.now().isoformat(timespec="seconds"),
        "label": label,
    }
    try:
        data["app_state"] = call("get_app_state")
    except Exception as e:
        data["app_state_error"] = str(e)
    try:
        data["sd_settings"] = call("get_sd_gen_settings")
    except Exception as e:
        data["sd_settings_error"] = str(e)
    try:
        data["gen_status"] = call("get_generation_status")
    except Exception as e:
        data["gen_status_error"] = str(e)
    try:
        data["generations"] = call("list_generations")
    except Exception as e:
        data["generations_error"] = str(e)

    cn = {}
    for i in range(3):
        try:
            cn[str(i)] = {
                "enabled": spz("spz.cmd.get_controlnet_unit_enabled", unit=i, index=i, unit_index=i),
                "model": spz("spz.cmd.get_controlnet_unit_model", unit=i, index=i, unit_index=i),
                "weight": spz("spz.cmd.get_controlnet_unit_weight", unit=i, index=i, unit_index=i),
            }
        except Exception as e:
            cn[str(i)] = {"error": str(e)}
    data["controlnet_units"] = cn

    try:
        data["workflow"] = spz("spz.cmd.get_sd_workflow_options")
    except Exception as e:
        data["workflow_error"] = str(e)
    try:
        data["camera_pos"] = spz("spz.cmd.get_camera_pos")
        data["camera_rot"] = spz("spz.cmd.get_camera_rot")
        data["camera_fov"] = spz("spz.cmd.get_camera_fov")
        data["proj_cam_pos"] = spz("spz.cmd.get_projection_camera_pos")
        data["proj_cam_rot"] = spz("spz.cmd.get_projection_camera_rot")
    except Exception as e:
        data["camera_error"] = str(e)

    # Neo params.txt (best evidence of what Forge actually ran)
    params_txt = NEO_ROOT / "params.txt"
    if params_txt.exists():
        dest = run_dir / "neo_params.txt"
        shutil.copy2(params_txt, dest)
        data["neo_params_mtime"] = params_txt.stat().st_mtime
        data["neo_params_text"] = params_txt.read_text(encoding="utf-8", errors="replace")
        data["neo_params_copied"] = str(dest)

    # Viewport screenshot
    try:
        shot = call("get_viewport_screenshot", {}, timeout=45)
        raw = shot.get("image_png_base64")
        if raw:
            png = run_dir / "viewport.png"
            png.write_bytes(base64.b64decode(raw))
            data["viewport"] = {
                "path": str(png),
                "width": shot.get("width"),
                "height": shot.get("height"),
                "bytes": png.stat().st_size,
            }
    except Exception as e:
        data["viewport_error"] = str(e)

    # Copy recent Neo outputs if any
    out_dirs = [NEO_ROOT / "outputs", NEO_ROOT / "tmp"]
    copied = []
    cutoff = time.time() - 3600
    for od in out_dirs:
        if not od.exists():
            continue
        for f in od.rglob("*"):
            if not f.is_file():
                continue
            if f.suffix.lower() not in {".png", ".jpg", ".jpeg", ".txt", ".json"}:
                continue
            if f.stat().st_mtime < cutoff:
                continue
            dest = run_dir / "neo_files" / f.name
            dest.parent.mkdir(parents=True, exist_ok=True)
            try:
                shutil.copy2(f, dest)
                copied.append(str(dest))
            except Exception:
                pass
    data["neo_recent_files_copied"] = copied[:40]

    (run_dir / "snapshot.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
    return data


def wait_for_generation(label: str, timeout_s: float = 600.0, poll_s: float = 2.0) -> Path:
    """Wait until a generation starts then finishes; snapshot before/after."""
    stamp = datetime.now().strftime("%Y%m%d_%H%M%S")
    run_dir = OUT_ROOT / f"{stamp}_{label}"
    run_dir.mkdir(parents=True, exist_ok=True)

    print(f"[{label}] armed -> {run_dir}")
    print(f"[{label}] waiting for generation to START (timeout {timeout_s:.0f}s)...")

    params_path = NEO_ROOT / "params.txt"
    params_mtime0 = params_path.stat().st_mtime if params_path.exists() else 0.0
    before = snapshot(f"{label}_before", run_dir / "before")
    (run_dir / "before_summary.txt").write_text(
        json.dumps(
            {
                "ckpt": (before.get("sd_settings") or {}).get("sd_checkpoint"),
                "cn": (before.get("sd_settings") or {}).get("controlnet_models"),
                "params_mtime": params_mtime0,
            },
            indent=2,
        ),
        encoding="utf-8",
    )

    t0 = time.time()
    saw_busy = False
    while time.time() - t0 < timeout_s:
        try:
            st = call("get_generation_status")
        except Exception as e:
            print("bridge error", e)
            time.sleep(poll_s)
            continue
        busy = bool(st.get("is_generating") or st.get("final_preparations"))
        if busy and not saw_busy:
            saw_busy = True
            print(f"[{label}] generation STARTED: {st.get('generating_what')}")
        if saw_busy and not busy:
            # params.txt update is a good completion signal too
            time.sleep(1.0)
            print(f"[{label}] generation FINISHED — capturing...")
            after = snapshot(f"{label}_after", run_dir / "after")
            params_mtime1 = params_path.stat().st_mtime if params_path.exists() else 0.0
            summary = {
                "label": label,
                "run_dir": str(run_dir),
                "started": True,
                "params_changed": params_mtime1 > params_mtime0,
                "checkpoint": (after.get("sd_settings") or {}).get("sd_checkpoint"),
                "controlnet_models": (after.get("sd_settings") or {}).get("controlnet_models"),
                "neo_params": after.get("neo_params_text"),
                "viewport": after.get("viewport"),
                "generations": after.get("generations"),
            }
            (run_dir / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
            print(json.dumps({k: summary[k] for k in summary if k != "neo_params"}, indent=2))
            if summary.get("neo_params"):
                print("--- neo_params.txt ---")
                print(summary["neo_params"])
            return run_dir
        # Also detect params.txt change even if bridge miss busy flag
        if params_path.exists() and params_path.stat().st_mtime > params_mtime0 + 0.5:
            if not saw_busy:
                # wait a moment for gen to settle
                print(f"[{label}] neo params.txt changed — waiting for idle...")
                saw_busy = True
                # don't capture yet; wait for idle
        time.sleep(poll_s)

    # Timeout: still snapshot
    print(f"[{label}] TIMEOUT — capturing current state")
    snapshot(f"{label}_timeout", run_dir / "timeout")
    raise TimeoutError(f"No completed generation for {label} within {timeout_s}s")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("label", help="Run label, e.g. klein_flux_cn or traditional_sdxl")
    ap.add_argument("--timeout", type=float, default=900.0)
    ap.add_argument("--snapshot-only", action="store_true", help="Capture once now, do not wait")
    args = ap.parse_args()
    OUT_ROOT.mkdir(parents=True, exist_ok=True)
    if args.snapshot_only:
        stamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        run_dir = OUT_ROOT / f"{stamp}_{args.label}_snap"
        data = snapshot(args.label, run_dir)
        print(json.dumps({"run_dir": str(run_dir), "ckpt": (data.get("sd_settings") or {}).get("sd_checkpoint")}, indent=2))
        return
    wait_for_generation(args.label, timeout_s=args.timeout)


if __name__ == "__main__":
    main()
