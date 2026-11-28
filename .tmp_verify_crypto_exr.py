import json
import struct
import zlib
from pathlib import Path
import numpy as np

path = Path(r"C:\Users\YoDaddy\AppData\LocalLow\StableProjectorz\Stable Projectorz 2_4_5\Cryptomatte\cryptomatte_cam0.exr")
side = path.with_suffix(".json")
data = path.read_bytes()


def mm3(name: str) -> int:
    key = name.encode("utf-8")
    c1, c2 = 0xCC9E2D51, 0x1B873593
    h = 0
    nblocks = len(key) // 4
    for i in range(nblocks):
        k = struct.unpack_from("<I", key, i * 4)[0]
        k = (k * c1) & 0xFFFFFFFF
        k = ((k << 15) | (k >> 17)) & 0xFFFFFFFF
        k = (k * c2) & 0xFFFFFFFF
        h ^= k
        h = ((h << 13) | (h >> 19)) & 0xFFFFFFFF
        h = (h * 5 + 0xE6546B64) & 0xFFFFFFFF
    tail = 0
    ti = nblocks * 4
    rem = len(key) & 3
    if rem >= 3:
        tail ^= key[ti + 2] << 16
    if rem >= 2:
        tail ^= key[ti + 1] << 8
    if rem >= 1:
        tail ^= key[ti]
        tail = (tail * c1) & 0xFFFFFFFF
        tail = ((tail << 15) | (tail >> 17)) & 0xFFFFFFFF
        tail = (tail * c2) & 0xFFFFFFFF
        h ^= tail
    h ^= len(key)
    h ^= h >> 16
    h = (h * 0x85EBCA6B) & 0xFFFFFFFF
    h ^= h >> 13
    h = (h * 0xC2B2AE35) & 0xFFFFFFFF
    h ^= h >> 16
    exp = (h >> 23) & 255
    if exp in (0, 255):
        h ^= 1 << 23
    return h


def cstr(buf: bytes, i: int):
    j = buf.index(0, i)
    return buf[i:j].decode("ascii"), j + 1


magic, version = struct.unpack_from("<II", data, 0)
assert magic == 20000630, magic
assert (version & 0x1000) == 0, "multipart"
i = 8
attrs = {}
while True:
    name, i = cstr(data, i)
    if name == "":
        break
    _typ, i = cstr(data, i)
    size = struct.unpack_from("<I", data, i)[0]
    i += 4
    attrs[name] = data[i : i + size]
    i += size


def chlist(b: bytes):
    names = []
    p = 0
    types = []
    while p < len(b):
        if b[p] == 0:
            break
        n, p = cstr(b, p)
        ptype = struct.unpack_from("<i", b, p)[0]
        p += 16
        names.append(n)
        types.append(ptype)
    return names, types


ch, types = chlist(attrs["channels"])
comp = attrs["compression"][0]
xmin, ymin, xmax, ymax = struct.unpack_from("<iiii", attrs["dataWindow"])
w = xmax - xmin + 1
h = ymax - ymin + 1

crypto = {}
for k, v in attrs.items():
    if not k.startswith("cryptomatte/"):
        continue
    parts = k.split("/")
    bid, key = parts[1], parts[2]
    crypto.setdefault(bid, {})[key] = v.decode("utf-8", "replace")


def parse_manifest(s: str):
    names, hexes = [], []
    pending = None
    idx = 0
    while idx < len(s):
        if s[idx] != '"':
            idx += 1
            continue
        end = idx + 1
        tok = []
        while end < len(s):
            c = s[end]
            if c == "\\" and end + 1 < len(s):
                tok.append(s[end + 1])
                end += 2
                continue
            if c == '"':
                break
            tok.append(c)
            end += 1
        token = "".join(tok)
        if pending is None:
            pending = token
        else:
            names.append(pending)
            hexes.append(token)
            pending = None
        idx = end + 1
    return names, hexes


layers = []
for bid, d in crypto.items():
    names, hexes = parse_manifest(d.get("manifest", "{}"))
    layers.append(
        {
            "id": bid,
            "name": d.get("name", ""),
            "hash": d.get("hash", ""),
            "conversion": d.get("conversion", ""),
            "names": names,
            "hexes": hexes,
        }
    )


def zip_undo(raw: bytes) -> bytes:
    n = len(raw)
    d = np.frombuffer(raw, dtype=np.uint8).astype(np.int32, copy=True)
    if n > 1:
        d[1:] -= 128
    t = np.cumsum(d) & 255
    out = np.empty(n, dtype=np.uint8)
    half = (n + 1) // 2
    out[0::2] = t[:half]
    out[1::2] = t[half:]
    return out.tobytes()


scan = w * len(ch) * 4
chunks = (h + 15) // 16
table = i
pixels = bytearray(h * scan)
ok_chunks = 0
for chunk in range(chunks):
    off = struct.unpack_from("<Q", data, table + chunk * 8)[0]
    y0, packed_len = struct.unpack_from("<ii", data, off)
    packed = data[off + 8 : off + 8 + packed_len]
    raw = zip_undo(zlib.decompress(packed))
    lines = min(16, h - y0)
    need = lines * scan
    assert len(raw) >= need, (chunk, len(raw), need)
    pixels[y0 * scan : y0 * scan + need] = raw[:need]
    ok_chunks += 1


pix = np.frombuffer(pixels, dtype="<u4").reshape(h, len(ch), w)
obj = next(L for L in layers if "CryptoObject" in L["name"])
want = int(obj["hexes"][0], 16) if obj["hexes"] else None
id_chs = [
    i
    for i, c in enumerate(ch)
    if c.startswith(obj["name"]) and c.rsplit(".", 1)[-1].lower() in ("r", "b")
]
cov_i = ch.index("ViewLayer.CryptoObject00.g") if "ViewLayer.CryptoObject00.g" in ch else None
comb_r = ch.index("ViewLayer.Combined.R") if "ViewLayer.Combined.R" in ch else None
hits = int((pix[:, id_chs[0], :] == want).sum()) if id_chs and want is not None else 0
seen = set()
for ci in id_chs:
    uniq = np.unique(pix[:, ci, :])
    for bits in uniq.tolist():
        if bits:
            seen.add(f"{int(bits):08x}")
nonzero_cov = 0
if cov_i is not None:
    cov = pix[:, cov_i, :].view("<f4")
    nonzero_cov = int((cov > 0).sum())
comb_nonzero = 0
if comb_r is not None:
    cr = pix[:, comb_r, :].view("<f4")
    comb_nonzero = int((cr != 0).sum())

name = "MAN_FINAL_MESH_BASE"
psyop = f"{mm3(name):08x}"
report = {
    "magic_ok": magic == 20000630,
    "compression_zip": comp == 3,
    "all_channels_float": all(t == 2 for t in types),
    "size": [w, h],
    "channel_count": len(ch),
    "has_combined_R": "ViewLayer.Combined.R" in ch,
    "has_object00_r": "ViewLayer.CryptoObject00.r" in ch,
    "sidecar": json.loads(side.read_text()),
    "layers": [
        {
            **{k: L[k] for k in ("name", "hash", "conversion", "names", "hexes")},
            "rank_r_count": sum(1 for c in ch if c.startswith(L["name"]) and c.endswith(".r")),
        }
        for L in layers
    ],
    "psyop_MAN_FINAL_MESH_BASE": psyop,
    "ui_hex": "c503dd9a",
    "hash_match_ui": psyop == "c503dd9a",
    "object_id_channel_count": len(id_chs),
    "object_id_pixels": hits,
    "coverage_pixels": nonzero_cov,
    "combined_R_nonzero": comb_nonzero,
    "distinct_id_hexes_in_r_or_b": sorted(seen),
    "zip_chunks_ok": ok_chunks,
    "file_bytes": len(data),
}
print(json.dumps(report, indent=2))
