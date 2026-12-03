"""Download Forge-loadable bases for Fun-Union (FLUX.2-dev) and Anima LLLite.

Uses HTTP streaming (no Xet) so a 32 GB file actually lands on E:.
"""
from __future__ import annotations

import os
import sys

os.environ["HF_HUB_DISABLE_XET"] = "1"

from pathlib import Path

import requests
from huggingface_hub import hf_hub_url

DEST = Path(r"E:\DRIVE_DOWNLOADS\FORGE_NEO_TRUE_REPO\neo\models\Stable-diffusion")
DEST.mkdir(parents=True, exist_ok=True)


def stream_download(repo: str, filename: str, dest: Path, retries: int = 40) -> None:
    if dest.is_file() and dest.stat().st_size > 1_000_000_000:
        print(f"skip existing {dest.name} ({dest.stat().st_size / 1e9:.2f} GB)", flush=True)
        return
    url = hf_hub_url(repo, filename)
    tmp = dest.with_suffix(dest.suffix + ".part")
    last_err = None
    for attempt in range(1, retries + 1):
        existing = tmp.stat().st_size if tmp.is_file() else 0
        headers = {"User-Agent": "spz-cn-base-dl/1.0"}
        probe = requests.head(url, headers=headers, allow_redirects=True, timeout=60)
        final_url = probe.url or url
        if existing:
            headers["Range"] = f"bytes={existing}-"
            print(f"resume {dest.name} from {existing / 1e9:.2f} GB (try {attempt})", flush=True)
        else:
            print(f"GET {final_url} (try {attempt})", flush=True)
        try:
            with requests.get(final_url, headers=headers, stream=True, timeout=120, allow_redirects=True) as r:
                if existing and r.status_code == 200:
                    # server ignored Range — keep partial if we already have progress
                    if existing > 0:
                        print("server ignored Range; retrying without rewrite", flush=True)
                        r.close()
                        continue
                r.raise_for_status()
                total = None
                cl = r.headers.get("Content-Length")
                cr = r.headers.get("Content-Range")
                if cr and "/" in cr:
                    try:
                        total = int(cr.rsplit("/", 1)[-1])
                    except ValueError:
                        total = None
                if total is None and cl:
                    total = existing + int(cl)
                mode = "ab" if existing and r.status_code == 206 else "wb"
                if mode == "wb":
                    existing = 0
                written = existing
                last_print = written
                with open(tmp, mode) as f:
                    for chunk in r.iter_content(chunk_size=8 * 1024 * 1024):
                        if not chunk:
                            continue
                        f.write(chunk)
                        written += len(chunk)
                        if written - last_print >= 512 * 1024 * 1024:
                            f.flush()
                            if total:
                                pct = 100.0 * written / total
                                print(
                                    f"  {dest.name} {written / 1e9:.2f}/{total / 1e9:.2f} GB ({pct:.1f}%)",
                                    flush=True,
                                )
                            else:
                                print(f"  {dest.name} {written / 1e9:.2f} GB", flush=True)
                            last_print = written
            if total and tmp.stat().st_size < total:
                raise IOError(f"short file {tmp.stat().st_size} < {total}")
            os.replace(tmp, dest)
            print(f"landed {dest} ({dest.stat().st_size / 1e9:.2f} GB)", flush=True)
            return
        except (requests.RequestException, IOError) as e:
            last_err = e
            print(f"WARN {type(e).__name__}: {e}", flush=True)
            import time
            time.sleep(min(30, 2 * attempt))
    raise RuntimeError(f"failed after {retries} tries: {last_err}")


def main() -> None:
    stream_download(
        "silveroxides/FLUX.2-dev-fp8_scaled",
        "flux2-dev-fp8_scaled.safetensors",
        DEST / "flux2-dev-fp8_scaled.safetensors",
    )
    stream_download(
        "circlestone-labs/Anima",
        "split_files/diffusion_models/anima-base-v1.0.safetensors",
        DEST / "anima-base-v1.0.safetensors",
    )
    print("done", flush=True)
    for p in sorted(DEST.glob("*.safetensors")):
        print(f"  {p.name}\t{p.stat().st_size / 1e9:.2f} GB", flush=True)


if __name__ == "__main__":
    try:
        main()
    except Exception as e:
        print("ERROR", type(e).__name__, e, file=sys.stderr, flush=True)
        raise
