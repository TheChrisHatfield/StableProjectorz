# SPZ GO — ZBrush bridge (ZBrush 2026)

File-exchange bridge between ZBrush and StableProjectorz. **Not** a Blender-style live mesh stream:
ZBrush has no dependable always-on background timer, so handoffs are explicit palette buttons you tap
(GoZ-style).

Mesh I/O uses the **ZBrush 2026 Python API** (`zbrush.commands`), confirmed against the install's own
type stubs at `Documentation/python-api/stubs/zbrush/commands.pyi`:

- Export: `set_next_filename(path)` → `press("Tool:Export")`
- Import: `set_next_filename(path)` → `press("Tool:Import")`
- Palette: `add_subpalette(...)` + `add_button(...)`; status via `set_notebar_text(...)`

## Install

From StableProjectorz: open the **SPZ GO** panel → ZBrush section → **Settings** → **Install into
ZBrush**. That one click:

1. Finds the user ZBrush tree (newest `ZBrushData<year>` under Public Documents, then a Maxon
   `ZBrush_<hash>` asset folder, then a loose zbrush folder). It never writes Program Files or
   `GoZApps`.
2. Copies `spz_zbrush_bridge.py` + `spz_http.py` to `…\ZStartup\Python\SpzGo\`.
3. Copies only `spz_go_autoload.py` to `…\ZStartup\Python\SpzGoAutoload\`.
4. Appends that autoload folder to the **user** `ZBRUSH_PLUGIN_PATH` (other entries stay).

Quit ZBrush if it is open, then start it. ZBrush runs every `*.py` on `ZBRUSH_PLUGIN_PATH` at
startup, so **Tool:SPZ GO** and **ZPlugin:SPZ GO** are already there (the same two palettes GoZ
uses; this does not register a GoZ app). The logo in SPZ lights up once the files and
marker are on disk.

> ZBrush 2026 keeps user data under **Public Documents**, e.g.
> `C:\Users\Public\Documents\ZBrushData2026`.

Manual/reproducible install:

```
python install_into_zbrush.py --src <this folder> [--dest <ZBrushData dir>]
```

`--no-startup` copies files without touching `ZBRUSH_PLUGIN_PATH`. If startup registration was
skipped, load `ZStartup\Python\SpzGo\spz_zbrush_bridge.py` once from **ZPlugin → Python Scripting →
Load**.

## Buttons (after ZBrush starts)

The startup hook registers **`Tool:SPZ GO`** and **`ZPlugin:SPZ GO`**. Each has three buttons:
   - **Import from SPZ** — pull the current SPZ model into the active Tool.
   - **Export to SPZ** — push the active Tool/SubTool to SPZ.
   - **Answer SPZ request** — tap after pressing *Import for ZBrush* in SPZ.

Scripted use is also available from the Python console:

```python
import spz_zbrush_bridge as spz
spz.spz_import()             # SPZ → ZBrush: pull the current SPZ model
spz.spz_export()             # ZBrush → SPZ: push the active Tool/SubTool
spz.spz_poll_pull_request()  # answer a pending SPZ Import request once
```

## Protocol (shared with the Blender bridge, tested both sides)

- Exchange root: `<SPZ project data_dir>/StableProjectorzGO_exchange/zbrush/`
- SPZ → ZBrush: SPZ writes `from_spz.fbx` + `from_spz.spz_go_ready` stamp.
- ZBrush → SPZ: ZBrush writes `from_zbrush.obj` and POSTs `/api/v1/meshes/import`.
- SPZ Import request marker: `spz_go_pull_request.json` (consumed by `spz_poll_pull_request`).

## Status

The exchange protocol and SPZ REST endpoints match the shipping Blender bridge and are covered by
contract tests. The ZBrush-side mesh ops now call the **confirmed** ZBrush 2026 Python API (the guessed
`export_tool` / `run_zscript` / raw `[IPress,…]` ZScript strings have been removed).

Remaining live check: an **interactive round-trip in ZBrush** (Import a mesh, sculpt, Export back)
to confirm the OBJ export template and Tool:Import behavior on real geometry. This needs a human click
in ZBrush and is tracked in `docs/specs/spz-go-multi-dcc/tasks.md`.
