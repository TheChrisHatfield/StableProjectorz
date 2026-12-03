# SPZ GO — Substance Painter bridge (EXPERIMENTAL)

File-exchange bridge between Substance Painter and StableProjectorz, built on Painter's Python plugin
API. Does **not** use the Maxon/Adobe Substance Bridge.

Painter has a real plugin lifecycle and Qt, so this bridge runs a background watcher (like the
Blender bridge): it auto-imports fresh SPZ exports and answers SPZ Import requests.

## Install

From StableProjectorz: **SPZ GO** panel → Substance Painter section → **Settings** → **Install into
Substance Painter**. SPZ copies `spz_painter_plugin.py` + `spz_http.py` into your Painter
`python/plugins` folder (under Documents, never Program Files) and lights the logo once installed.

In Painter, enable the plugin from **Python → spz_painter_plugin** (or restart Painter).

Manual/reproducible install:

```
python install_into_painter.py --src <this folder> [--dest <Painter python/plugins dir>]
```

## Protocol (shared with the Blender bridge, tested both sides)

- Exchange root: `<SPZ project data_dir>/StableProjectorzGO_exchange/painter/`
- SPZ → Painter: SPZ writes `from_spz.fbx` + `from_spz.spz_go_ready` stamp → project create/reload.
- Painter → SPZ: Painter exports `from_painter.fbx` (+ maps) and POSTs `/api/v1/meshes/import`.
- SPZ Import request marker: `spz_go_pull_request.json` (consumed by the watcher).
- Painter "PBR Metallic Roughness" preset channels map onto SPZ pack labels (`PACK_LABEL_MAP`).

## Status

The exchange protocol and SPZ REST endpoints match the shipping Blender bridge and are covered by
contract tests. The Painter-side **project create/reload and texture/mesh export need a live-Painter
spike** to confirm the exact `substance_painter` API usage; until then those ops report the spike is
required and the bridge refuses to export when no usable UVs are present. See
`docs/specs/spz-go-multi-dcc/`.
