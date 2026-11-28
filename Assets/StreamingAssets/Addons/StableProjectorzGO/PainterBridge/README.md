# SPZ GO — Substance Painter bridge

File-exchange bridge between Substance Painter 12.x and StableProjectorz, built on Painter's Python
API. Does **not** use the Maxon/Adobe Substance Bridge. It follows the same layout as the ZBrush
bridge: one startup hook plus a module folder, installed automatically from SPZ.

## Layout (what the installer writes)

Painter's user python folder is `Documents\Adobe\Adobe Substance 3D Painter\python\`.

| File | Painter folder | Role |
|---|---|---|
| `spz_go_autoload.py` | `python/startup/` | Always loaded by Painter at launch. Calls `start_plugin()`. |
| `spz_painter_bridge.py` | `python/modules/SpzGo/` | Watcher, menu, export/import logic. |
| `spz_http.py` | `python/modules/SpzGo/` | Stdlib REST client for SPZ (127.0.0.1:5557). |

`python/plugins/` is no longer used. Painter loads every module there as a plugin, so the first
bridge's flat files (`spz_painter_plugin.py`, `spz_http.py`) are removed on install.

## Install

From StableProjectorz: **SPZ GO** → Substance Painter section → **Install into Substance
Painter**. SPZ copies the three files above (under Documents, never Program Files) and lights the
logo once `python/modules/SpzGo/spz_painter_bridge.py` is present. Restart Painter afterwards.

Manual / reproducible install:

```
python install_into_painter.py --src <this folder> [--python-root "<...>\Adobe Substance 3D Painter\python"]
```

Output markers: `SPZ_GO_INSTALL_OK: <module dir>` or `SPZ_GO_INSTALL_FAIL: <reason>`.
Every ship file is checked before any live file is replaced.

## Use

Painter's menu bar gets an **SPZ GO** menu:
- **Import from SPZ**: asks SPZ to export its model, then creates a project (or reloads the mesh into
  the open project).
- **Export to SPZ**: exports the open mesh and its texture maps, then posts `/api/v1/meshes/import`.

SPZ can also drive it through the exchange folder (see protocol). Export uses the predefined
preset **glTF PBR Metal Roughness** (preferred names: `metallic roughness`, `standard material`,
`pbr`, `generic`; `2D View` is never chosen while another preset exists).

## Protocol (shared with the Blender bridge)

- Exchange root: `<SPZ project data_dir>/StableProjectorzGO_exchange/painter/`
- SPZ → Painter: SPZ writes `from_spz.fbx` plus `from_spz.spz_go_ready`. The watcher creates a
  project from it, or reloads the mesh into the open project. A stamp left over from before Painter
  started is adopted without opening it.
- Painter → SPZ: Painter writes `from_painter.fbx` and its maps beside it, then POSTs
  `/api/v1/meshes/import` with `host_id: "painter"`.
- SPZ Import request: marker `spz_go_pull_request.json` (`{"host": "painter"}`). The marker is removed
  only after the export succeeds. A failed export keeps it, and the bridge does not retry the same
  file in a loop.
- Painter's Qt main thread runs all Painter API calls. HTTP runs on worker threads and returns
  results through a queue drained by a 100 ms `QTimer`.
- Log: `painter_bridge.log` in the exchange folder, plus Painter's console (`[Python] SPZ GO (Painter)`).

Painter's export also writes glTF files (`Untitled.gltf/.bin/.glb`) beside the maps. They are
side effects of the glTF preset and are harmless to SPZ.

## Tests

- Headless (no Painter needed): `python External/Painter_SpzBridge/tests/test_bridge_painter.py`
  covers installer layout and failure safety, export config (preset url, texture-set names), no
  deprecated `make_callable` calls, pull-request lifecycle, stale stamps, and the autoload hook.
- Live (Painter 12.2.0, Windows): installed to the user tree, then checked via a fake SPZ server:
  startup autoload loads, watcher started, SPZ Import creates a project (menu and stamp), Export to
  SPZ posts the import with three maps (baseColor, normal, occlusionRoughnessMetallic), a new stamp
  while a project is open reloads the mesh, and the pull marker is consumed.

## Known limits

- Painter's GPU check can show a "Configuration Issues" dialog for an outdated driver; the bridge
  starts after the user continues.
- Painter's own console is the only place `print` output appears; the exchange log is authoritative.
- One Painter instance is expected per exchange folder. Two running instances both watch it.
