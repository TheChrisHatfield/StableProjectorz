# REST API Reference (HTTP, port 5557)

> Reference for the FastAPI app in `Assets/StreamingAssets/AddonSystem/http_server.py` (routes verified against the build's live route table). When you add or change a route, update this page in the same change. The code is the source of truth.

## Overview

- **Base URL:** `http://127.0.0.1:5557/api/v1` (the server binds loopback by default; port is `_httpServerPort` on `Addon_MGR`).
- **Format:** JSON request and response bodies. Send `Content-Type: application/json` on every `POST`.
- **Transport:** FastAPI + uvicorn. Each request is forwarded to Unity over the JSON-RPC TCP socket on port **5555** (see [Python and JSON-RPC reference](PYTHON_AND_RPC_API_REFERENCE.md)).
- **CORS:** enabled with `allow_origins=["*"]`, all methods and headers.
- **Authentication:** none. The API is for the local machine. Do not expose port 5557 to a network.
- **Interactive docs:** `http://127.0.0.1:5557/docs` (Swagger UI) and `/redoc`. Known issue: in a check against this build, OpenAPI schema generation failed with the GPU Flow routes mounted (`PaceBody` is not fully defined), so `/docs` may not render until that is fixed. This page is the reference in the meantime.

### Readiness

The HTTP server can be up before Unity is linked. Poll `GET /ready` before sending commands. `/ready` reports whether Python is linked to Unity over TCP 5555. `GET /health` is a simple liveness check.

### Responses and errors

- Successful calls return a JSON object or value. Commands that run in Unity return the Unity result object.
- FastAPI validation errors return `422` with a `detail` array.
- `HTTPException` errors return the status code you see with a `detail` string.
- Unity-side failures can come back as a normal `200` with `success: false` and an `error` string. Check `success` and `error` on every command, not just the HTTP status.

## Quick start

```bash
curl http://127.0.0.1:5557/api/v1/meta                  # supported spz.cmd.* / spz.ui.* names + rpc version
curl http://127.0.0.1:5557/api/v1/scene/info
curl -X POST http://127.0.0.1:5557/api/v1/cameras/0/position \
  -H "Content-Type: application/json" -d '{"x": 1.0, "y": 2.0, "z": 3.0}'
curl -X POST http://127.0.0.1:5557/api/v1/sd/generate -H "Content-Type: application/json" -d '{}'
```

## Route index

| Group | Routes |
| --- | --- |
| [Meta / discovery](#meta--discovery) | 2 |
| [Editor layout](#editor-layout) | 2 |
| [Display mode](#display-mode) | 2 |
| [Chrome (ribbon, cursor, UI scale, status, EventSystem)](#chrome-ribbon-cursor-ui-scale-status-eventsystem) | 12 |
| [Cameras (viewport)](#cameras-viewport) | 9 |
| [View cameras (Multi View Z)](#view-cameras-multi-view-z) | 6 |
| [Projection cameras](#projection-cameras) | 5 |
| [Meshes](#meshes) | 18 |
| [Scene](#scene) | 4 |
| [Stable Diffusion / generation](#stable-diffusion--generation) | 21 |
| [3D generation](#3d-generation) | 4 |
| [Project](#project) | 4 |
| [Export](#export) | 5 |
| [Paint](#paint) | 27 |
| [Add-on UI](#add-on-ui) | 17 |
| [GPU Flow (optional)](#gpu-flow-optional) | 2 |
| [Host lifecycle (internal)](#host-lifecycle-internal) | 7 |

Total HTTP routes: **147**. Routes marked *optional* exist only when their add-on is enabled.

## Meta / discovery

### `GET /api/v1/context`

Single snapshot: selection, workflow, SD/gen3d flags, project paths, nested `brush`, `paint_layers`, and `sd_workflow` (requires FastPath ready).

---

### `GET /api/v1/meta`

Supported `spz.cmd.*` / `spz.ui.*` method names and `addon_rpc_version`. Unity serves this even while meshes/cameras are still initializing (no FastPath required).

---

## Editor layout

### `GET /api/v1/editor/layout`

Left/right panel visibility and whether the center viewport span is expanded (no FastPath required).

---

### `POST /api/v1/editor/layout`

Set side column visibility; use `mode=viewport_focus` to collapse both sides (wide center viewport).

| Field | Type | Required |
| --- | --- | --- |
| `mode` | string | no |
| `left_visible` | bool | no |
| `right_visible` | bool | no |

Example body:

```json
{
  "mode": "string",
  "left_visible": true,
  "right_visible": true
}
```

---

## Display mode

### `GET /api/v1/display/mode`

Current fullscreen flag, Unity `FullScreenMode` name, resolution, primary display size.

---

### `POST /api/v1/display/mode`

Switch windowed, OS exclusive fullscreen, or borderless fullscreen; optional resolution and refresh (exclusive).

| Field | Type | Required |
| --- | --- | --- |
| `mode` | stringing | yes |
| `width` | int | no |
| `height` | int | no |
| `refresh_rate_hz` | int | no |

Example body:

```json
{
  "mode": null,
  "width": 0,
  "height": 0,
  "refresh_rate_hz": 0
}
```

---

## Chrome (ribbon, cursor, UI scale, status, EventSystem)

### `GET /api/v1/chrome/cursor`

Cursor lock mode and visibility.

---

### `POST /api/v1/chrome/cursor`

Set cursor lock (None/Locked/Confined) and/or visibility.

| Field | Type | Required |
| --- | --- | --- |
| `lock_mode` | string | no |
| `visible` | bool | no |

Example body:

```json
{
  "lock_mode": "string",
  "visible": true
}
```

---

### `GET /api/v1/chrome/event-system`

Get `/api/v1/chrome/event-system`.

---

### `POST /api/v1/chrome/event-system`

Post `/api/v1/chrome/event-system`.

| Field | Type | Required |
| --- | --- | --- |
| `enabled` | bool | yes |

Example body:

```json
{
  "enabled": true
}
```

---

### `POST /api/v1/chrome/ribbon/tab`

Activate a ribbon tab by title (same strings as `GET .../ribbon/tabs`).

| Field | Type | Required |
| --- | --- | --- |
| `tab` | stringing | yes |

Example body:

```json
{
  "tab": null
}
```

---

### `GET /api/v1/chrome/ribbon/tabs`

Titles of command-ribbon tabs (built-in + add-on).

---

### `POST /api/v1/chrome/status-text`

Viewport status line (same pipeline as in-app tips).

| Field | Type | Required |
| --- | --- | --- |
| `message` | stringing | no |
| `text_is_eta` | bool | no |
| `duration` | float | no |
| `progress_visibility` | bool | no |

Example body:

```json
{
  "message": null,
  "text_is_eta": true,
  "duration": 1.0,
  "progress_visibility": true
}
```

---

### `GET /api/v1/chrome/ui-scale`

Skeleton canvas UI scale (Scale With Screen Size reference resolution).

---

### `POST /api/v1/chrome/ui-scale`

`scale_multiplier` 1 = baseline; higher enlarges UI (clamped ~0.5–2).

| Field | Type | Required |
| --- | --- | --- |
| `scale_multiplier` | float | yes |

Example body:

```json
{
  "scale_multiplier": 1.0
}
```

---

### `GET /api/v1/chrome/ui-targets`

Named GameObject ids for show/hide (built-in + optional registry).

---

### `POST /api/v1/chrome/ui-targets/active`

Post `/api/v1/chrome/ui-targets/active`.

| Field | Type | Required |
| --- | --- | --- |
| `id` | stringing | yes |
| `active` | bool | yes |

Example body:

```json
{
  "id": null,
  "active": true
}
```

---

### `GET /api/v1/chrome/ui-targets/{target_id}/active`

Get `/api/v1/chrome/ui-targets/{target_id}/active`.

---

## Cameras (viewport)

### `GET /api/v1/cameras/fovs`

Get all camera FOVs.

---

### `GET /api/v1/cameras/positions`

Get all camera positions.

---

### `GET /api/v1/cameras/rotations`

Get all camera rotations.

---

### `GET /api/v1/cameras/{camera_id}/fov`

Get camera FOV.

---

### `POST /api/v1/cameras/{camera_id}/fov`

Set camera FOV (JSON body `{"fov": ...}`, not a query param).

| Field | Type | Required |
| --- | --- | --- |
| `fov` | float | yes |

Example body:

```json
{
  "fov": 1.0
}
```

---

### `GET /api/v1/cameras/{camera_id}/position`

Get camera position.

---

### `POST /api/v1/cameras/{camera_id}/position`

Set camera position.

| Field | Type | Required |
| --- | --- | --- |
| `x` | float | yes |
| `y` | float | yes |
| `z` | float | yes |

Example body:

```json
{
  "x": 1.0,
  "y": 1.0,
  "z": 1.0
}
```

---

### `GET /api/v1/cameras/{camera_id}/rotation`

Get camera rotation.

---

### `POST /api/v1/cameras/{camera_id}/rotation`

Set camera rotation.

| Field | Type | Required |
| --- | --- | --- |
| `x` | float | yes |
| `y` | float | yes |
| `z` | float | yes |
| `w` | float | yes |

Example body:

```json
{
  "x": 1.0,
  "y": 1.0,
  "z": 1.0,
  "w": 1.0
}
```

---

## View cameras (Multi View Z)

### `POST /api/v1/view-cameras/active`

Post `/api/v1/view-cameras/active`.

| Field | Type | Required |
| --- | --- | --- |
| `camera_index` | int | yes |
| `active` | bool | yes |

Example body:

```json
{
  "camera_index": 0,
  "active": true
}
```

---

### `POST /api/v1/view-cameras/current`

Post `/api/v1/view-cameras/current`.

| Field | Type | Required |
| --- | --- | --- |
| `camera_index` | int | yes |

Example body:

```json
{
  "camera_index": 0
}
```

---

### `POST /api/v1/view-cameras/enabled-count`

Enable the first `count` view cameras, disable the rest.

| Field | Type | Required |
| --- | --- | --- |
| `count` | int | yes |

Example body:

```json
{
  "count": 0
}
```

---

### `POST /api/v1/view-cameras/projection`

Post `/api/v1/view-cameras/projection`.

| Field | Type | Required |
| --- | --- | --- |
| `camera_index` | int | yes |
| `orthographic` | bool | no |
| `orthographic_size` | float | no |
| `field_of_view` | float | no |

Example body:

```json
{
  "camera_index": 0,
  "orthographic": true,
  "orthographic_size": 1.0,
  "field_of_view": 1.0
}
```

---

### `GET /api/v1/view-cameras/state`

Per-slot active flags, current index, and count (layered composite, not a 2x2 grid).

---

### `GET /api/v1/view-cameras/{camera_index}/projection`

Get `/api/v1/view-cameras/{camera_index}/projection`.

---

## Projection cameras

### `GET /api/v1/projection/cameras/count`

Number of projection cameras in the stack.

---

### `GET /api/v1/projection/cameras/{camera_index}/position`

Get `/api/v1/projection/cameras/{camera_index}/position`.

---

### `POST /api/v1/projection/cameras/{camera_index}/position`

Post `/api/v1/projection/cameras/{camera_index}/position`.

| Field | Type | Required |
| --- | --- | --- |
| `x` | float | yes |
| `y` | float | yes |
| `z` | float | yes |

Example body:

```json
{
  "x": 1.0,
  "y": 1.0,
  "z": 1.0
}
```

---

### `GET /api/v1/projection/cameras/{camera_index}/rotation`

Get `/api/v1/projection/cameras/{camera_index}/rotation`.

---

### `POST /api/v1/projection/cameras/{camera_index}/rotation`

Post `/api/v1/projection/cameras/{camera_index}/rotation`.

| Field | Type | Required |
| --- | --- | --- |
| `x` | float | yes |
| `y` | float | yes |
| `z` | float | yes |
| `w` | float | yes |

Example body:

```json
{
  "x": 1.0,
  "y": 1.0,
  "z": 1.0,
  "w": 1.0
}
```

---

## Meshes

### `GET /api/v1/meshes`

Get all mesh IDs.

---

### `POST /api/v1/meshes/batch/position`

Set multiple mesh positions (batch operation).

No request body.

---

### `POST /api/v1/meshes/batch/rotation`

Batch set mesh rotations (quaternions); same payload shape as TCP `mesh_ids` + `rotations`.

No request body.

---

### `POST /api/v1/meshes/batch/scale`

Batch set mesh scales; same payload shape as TCP `mesh_ids` + `scales`.

No request body.

---

### `POST /api/v1/meshes/import`

Load a 3D model from an absolute file path (no OS dialog; same Assimp path as the app).

| Field | Type | Required |
| --- | --- | --- |
| `filepath` | stringing | yes |
| `host_id` | string | no |
| `albedo_filepath` | string | no |

Example body:

```json
{
  "filepath": null,
  "host_id": "string",
  "albedo_filepath": "string"
}
```

---

### `GET /api/v1/meshes/selected`

Currently selected mesh IDs (same as `spz.cmd.get_selected_meshes`).

---

### `GET /api/v1/meshes/{mesh_id}/bounds`

Get `/api/v1/meshes/{mesh_id}/bounds`.

---

### `POST /api/v1/meshes/{mesh_id}/deselect`

Post `/api/v1/meshes/{mesh_id}/deselect`.

No request body.

---

### `GET /api/v1/meshes/{mesh_id}/name`

Get `/api/v1/meshes/{mesh_id}/name`.

---

### `GET /api/v1/meshes/{mesh_id}/position`

Get mesh position.

---

### `POST /api/v1/meshes/{mesh_id}/position`

Set mesh position.

| Field | Type | Required |
| --- | --- | --- |
| `x` | float | yes |
| `y` | float | yes |
| `z` | float | yes |

Example body:

```json
{
  "x": 1.0,
  "y": 1.0,
  "z": 1.0
}
```

---

### `GET /api/v1/meshes/{mesh_id}/rotation`

Get `/api/v1/meshes/{mesh_id}/rotation`.

---

### `POST /api/v1/meshes/{mesh_id}/rotation`

Post `/api/v1/meshes/{mesh_id}/rotation`.

| Field | Type | Required |
| --- | --- | --- |
| `x` | float | yes |
| `y` | float | yes |
| `z` | float | yes |
| `w` | float | yes |

Example body:

```json
{
  "x": 1.0,
  "y": 1.0,
  "z": 1.0,
  "w": 1.0
}
```

---

### `GET /api/v1/meshes/{mesh_id}/scale`

Get `/api/v1/meshes/{mesh_id}/scale`.

---

### `POST /api/v1/meshes/{mesh_id}/scale`

Scale uses x,y,z like position (Unity `Vector3` scale).

| Field | Type | Required |
| --- | --- | --- |
| `x` | float | yes |
| `y` | float | yes |
| `z` | float | yes |

Example body:

```json
{
  "x": 1.0,
  "y": 1.0,
  "z": 1.0
}
```

---

### `POST /api/v1/meshes/{mesh_id}/select`

Post `/api/v1/meshes/{mesh_id}/select`.

No request body.

---

### `GET /api/v1/meshes/{mesh_id}/visibility`

Get `/api/v1/meshes/{mesh_id}/visibility`.

---

### `POST /api/v1/meshes/{mesh_id}/visibility`

Post `/api/v1/meshes/{mesh_id}/visibility`.

| Field | Type | Required |
| --- | --- | --- |
| `visible` | bool | yes |

Example body:

```json
{
  "visible": true
}
```

---

## Scene

### `POST /api/v1/scene/deselect_all`

Deselect all meshes.

No request body.

---

### `GET /api/v1/scene/info`

Get scene information.

---

### `POST /api/v1/scene/select_all`

Select all meshes.

No request body.

---

### `GET /api/v1/scene/selected_bounds`

Axis-aligned bounds union of all selected meshes (`center` + `size`).

---

## Stable Diffusion / generation

### `GET /api/v1/sd/controlnet/summary`

Get `/api/v1/sd/controlnet/summary`.

---

### `GET /api/v1/sd/controlnet/{unit_index}/enabled`

Get `/api/v1/sd/controlnet/{unit_index}/enabled`.

---

### `POST /api/v1/sd/controlnet/{unit_index}/enabled`

Post `/api/v1/sd/controlnet/{unit_index}/enabled`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | bool | yes |

Example body:

```json
{
  "value": true
}
```

---

### `GET /api/v1/sd/controlnet/{unit_index}/model`

Get `/api/v1/sd/controlnet/{unit_index}/model`.

---

### `GET /api/v1/sd/controlnet/{unit_index}/weight`

Get `/api/v1/sd/controlnet/{unit_index}/weight`.

---

### `POST /api/v1/sd/controlnet/{unit_index}/weight`

Post `/api/v1/sd/controlnet/{unit_index}/weight`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `POST /api/v1/sd/generate`

Trigger Stable Diffusion texture generation (JSON body `{"is_background": true}`).

| Field | Type | Required |
| --- | --- | --- |
| `is_background` | bool | no |

Example body:

```json
{
  "is_background": true
}
```

---

### `POST /api/v1/sd/generation/denoising`

Post `/api/v1/sd/generation/denoising`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `POST /api/v1/sd/generation/ignore_depth_or_normals`

Post `/api/v1/sd/generation/ignore_depth_or_normals`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | bool | yes |

Example body:

```json
{
  "value": true
}
```

---

### `POST /api/v1/sd/generation/mask_blur`

Post `/api/v1/sd/generation/mask_blur`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `GET /api/v1/sd/generation/options`

Forge/WebUI-aligned snapshot: denoising, mask blur, soft/tileable/ignore-depth, edge sliders, workflow mode, `sd_connected`.

---

### `POST /api/v1/sd/generation/soft_inpaint`

Post `/api/v1/sd/generation/soft_inpaint`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | bool | yes |

Example body:

```json
{
  "value": true
}
```

---

### `POST /api/v1/sd/generation/tileable`

Post `/api/v1/sd/generation/tileable`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | bool | yes |

Example body:

```json
{
  "value": true
}
```

---

### `GET /api/v1/sd/prompt`

Get Stable Diffusion prompts.

---

### `POST /api/v1/sd/prompt`

Set Stable Diffusion prompts.

| Field | Type | Required |
| --- | --- | --- |
| `positive` | string | no |
| `negative` | string | no |

Example body:

```json
{
  "positive": "string",
  "negative": "string"
}
```

---

### `GET /api/v1/sd/skybox`

Get `/api/v1/sd/skybox`.

---

### `POST /api/v1/sd/skybox/color`

Post `/api/v1/sd/skybox/color`.

| Field | Type | Required |
| --- | --- | --- |
| `is_top` | bool | no |
| `r` | float | yes |
| `g` | float | yes |
| `b` | float | yes |
| `a` | float | no |

Example body:

```json
{
  "is_top": true,
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

---

### `GET /api/v1/sd/status`

Get Stable Diffusion status.

---

### `POST /api/v1/sd/stop`

Stop Stable Diffusion generation.

No request body.

---

### `GET /api/v1/sd/workflow/mode`

Get `/api/v1/sd/workflow/mode`.

---

### `POST /api/v1/sd/workflow/mode`

Post `/api/v1/sd/workflow/mode`.

| Field | Type | Required |
| --- | --- | --- |
| `mode` | stringing | yes |

Example body:

```json
{
  "mode": null
}
```

---

## 3D generation

### `GET /api/v1/gen3d/connected`

Get `/api/v1/gen3d/connected`.

---

### `GET /api/v1/gen3d/in_progress`

Get `/api/v1/gen3d/in_progress`.

---

### `GET /api/v1/gen3d/ready`

Get `/api/v1/gen3d/ready`.

---

### `POST /api/v1/gen3d/trigger`

Post `/api/v1/gen3d/trigger`.

No request body.

---

## Project

### `GET /api/v1/project/info`

Get project information. Unity `spz.cmd.get_project_path` returns `path` only (never `filepath`). When no project is saved, `path` is unavailable, but `data_dir` can still be set to a per-machine session folder (`data_dir_is_session: true`) so SPZ GO/Blender exchange works without a saved .spz.

---

### `POST /api/v1/project/load`

Load project.

| Field | Type | Required |
| --- | --- | --- |
| `filepath` | stringing | yes |

Example body:

```json
{
  "filepath": null
}
```

---

### `GET /api/v1/project/operation_in_progress`

True while Unity save/load dialog workflow is in progress.

---

### `POST /api/v1/project/save`

Save project.

| Field | Type | Required |
| --- | --- | --- |
| `filepath` | stringing | yes |

Example body:

```json
{
  "filepath": null
}
```

---

## Export

### `POST /api/v1/export/3d_to_path`

Export current scene mesh + texture pack to a known file path (no save dialog).

| Field | Type | Required |
| --- | --- | --- |
| `mesh_filepath` | stringing | yes |

Example body:

```json
{
  "mesh_filepath": null
}
```

---

### `POST /api/v1/export/3d_with_textures`

Post `/api/v1/export/3d_with_textures`.

No request body.

---

### `POST /api/v1/export/mesh_stream`

Push current geometry to Blender without creating or parsing an intermediary FBX.

| Field | Type | Required |
| --- | --- | --- |
| `host` | stringing | no |
| `port` | int | no |
| `codec` | stringing | no |

Example body:

```json
{
  "host": null,
  "port": 0,
  "codec": null
}
```

---

### `POST /api/v1/export/projection_textures`

`is_dilate` matches Unity `ExportProjectionTextures` default.

No request body.

---

### `POST /api/v1/export/view_textures`

Post `/api/v1/export/view_textures`.

No request body.

---

## Paint

Brush, inpaint layer stack, palettes and viewport strokes. Brush values are 0–1 where noted (`value01`).

### `POST /api/v1/paint/brush/angle`

Post `/api/v1/paint/brush/angle`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `POST /api/v1/paint/brush/color`

Post `/api/v1/paint/brush/color`.

| Field | Type | Required |
| --- | --- | --- |
| `r` | float | yes |
| `g` | float | yes |
| `b` | float | yes |
| `a` | float | no |

Example body:

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

---

### `POST /api/v1/paint/brush/opacity`

Post `/api/v1/paint/brush/opacity`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `POST /api/v1/paint/brush/roundness`

Post `/api/v1/paint/brush/roundness`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `GET /api/v1/paint/brush/settings`

Snapshot: size01, spacing01, angle_deg, roundness01, opacity01, brush_index, brush_count, brush_name, symmetry flags.

---

### `POST /api/v1/paint/brush/size`

Post `/api/v1/paint/brush/size`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `POST /api/v1/paint/brush/spacing`

Post `/api/v1/paint/brush/spacing`.

| Field | Type | Required |
| --- | --- | --- |
| `value` | float | yes |

Example body:

```json
{
  "value": 1.0
}
```

---

### `POST /api/v1/paint/brush/stamp_index`

Select brush alpha by index (0–2 built-in soft/medium/hard; 3+ custom / ABR).

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |

Example body:

```json
{
  "index": 0
}
```

---

### `POST /api/v1/paint/brush/stamp_name`

Post `/api/v1/paint/brush/stamp_name`.

| Field | Type | Required |
| --- | --- | --- |
| `name` | stringing | yes |

Example body:

```json
{
  "name": null
}
```

---

### `POST /api/v1/paint/brush/tool_mode`

0=Paint, 1=Smudge, 2=Erase (index reused as mode int).

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |

Example body:

```json
{
  "index": 0
}
```

---

### `GET /api/v1/paint/brushes`

Get `/api/v1/paint/brushes`.

---

### `GET /api/v1/paint/layers`

Inpaint layer stack: active_index and layers[{index, name, visible, opacity}].

---

### `POST /api/v1/paint/layers/active`

Set which inpaint layer receives new strokes.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |

Example body:

```json
{
  "index": 0
}
```

---

### `POST /api/v1/paint/layers/add`

Post `/api/v1/paint/layers/add`.

| Field | Type | Required |
| --- | --- | --- |
| `name` | string | no |

Example body:

```json
{
  "name": "string"
}
```

---

### `POST /api/v1/paint/layers/move`

Post `/api/v1/paint/layers/move`.

| Field | Type | Required |
| --- | --- | --- |
| `from_index` | int | yes |
| `to_index` | int | yes |

Example body:

```json
{
  "from_index": 0,
  "to_index": 0
}
```

---

### `POST /api/v1/paint/layers/name`

Post `/api/v1/paint/layers/name`.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |
| `name` | stringing | yes |

Example body:

```json
{
  "index": 0,
  "name": null
}
```

---

### `POST /api/v1/paint/layers/opacity`

Post `/api/v1/paint/layers/opacity`.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |
| `value` | float | yes |

Example body:

```json
{
  "index": 0,
  "value": 1.0
}
```

---

### `POST /api/v1/paint/layers/remove`

Post `/api/v1/paint/layers/remove`.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |

Example body:

```json
{
  "index": 0
}
```

---

### `POST /api/v1/paint/layers/visible`

Post `/api/v1/paint/layers/visible`.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |
| `visible` | bool | yes |

Example body:

```json
{
  "index": 0,
  "visible": true
}
```

---

### `GET /api/v1/paint/palette`

Get `/api/v1/paint/palette`.

---

### `POST /api/v1/paint/palette/load`

Post `/api/v1/paint/palette/load`.

| Field | Type | Required |
| --- | --- | --- |
| `path` | string | no |
| `name` | string | no |

Example body:

```json
{
  "path": "string",
  "name": "string"
}
```

---

### `POST /api/v1/paint/palette/swatch`

Post `/api/v1/paint/palette/swatch`.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | no |
| `r` | float | no |
| `g` | float | no |
| `b` | float | no |
| `a` | float | no |

Example body:

```json
{
  "index": 0,
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

---

### `POST /api/v1/paint/palette/swatch/add`

Post `/api/v1/paint/palette/swatch/add`.

| Field | Type | Required |
| --- | --- | --- |
| `r` | float | yes |
| `g` | float | yes |
| `b` | float | yes |
| `a` | float | no |

Example body:

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

---

### `POST /api/v1/paint/palette/swatch/apply`

Post `/api/v1/paint/palette/swatch/apply`.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |

Example body:

```json
{
  "index": 0
}
```

---

### `POST /api/v1/paint/palette/swatch/remove`

Post `/api/v1/paint/palette/swatch/remove`.

| Field | Type | Required |
| --- | --- | --- |
| `index` | int | yes |

Example body:

```json
{
  "index": 0
}
```

---

### `GET /api/v1/paint/palettes`

Get `/api/v1/paint/palettes`.

---

### `POST /api/v1/paint/stroke`

Post `/api/v1/paint/stroke`.

| Field | Type | Required |
| --- | --- | --- |
| `points` | array | yes |
| `painter` | string | no |

Example body:

```json
{
  "points": [],
  "painter": "string"
}
```

---

## Add-on UI

Create panels and widgets for add-ons, and manage themes. Add-on panels use `addon_id`. Themes use `theme_id` and `tokens`.

### `POST /api/v1/ui/button`

Post `/api/v1/ui/button`.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `panel_id` | stringing | no |
| `label` | stringing | no |
| `callback` | stringing | no |

Example body:

```json
{
  "addon_id": null,
  "panel_id": null,
  "label": null,
  "callback": null
}
```

---

### `POST /api/v1/ui/dropdown`

Post `/api/v1/ui/dropdown`.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `panel_id` | stringing | no |
| `label` | stringing | no |
| `options` | List[string | no |
| `default` | int | no |

Example body:

```json
{
  "addon_id": null,
  "panel_id": null,
  "label": null,
  "options": null,
  "default": 0
}
```

---

### `POST /api/v1/ui/dropdown_options`

Post `/api/v1/ui/dropdown_options`.

| Field | Type | Required |
| --- | --- | --- |
| `element_id` | stringing | yes |
| `options` | List[string | no |
| `index` | int | no |

Example body:

```json
{
  "element_id": null,
  "options": null,
  "index": 0
}
```

---

### `POST /api/v1/ui/line_icon`

Set a CommandRibbon strip tab line glyph by tab name substring.

| Field | Type | Required |
| --- | --- | --- |
| `tab` | stringing | yes |
| `icon` | stringing | yes |

Example body:

```json
{
  "tab": null,
  "icon": null
}
```

---

### `GET /api/v1/ui/line_icons`

List built-in StudioLineIcon names (icon pack v1, rpc 1.15+).

---

### `POST /api/v1/ui/panel`

Create ribbon tab + panel shell for an add-on (same as Python api.ui.create_panel).

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `title` | stringing | no |

Example body:

```json
{
  "addon_id": null,
  "title": null
}
```

---

### `POST /api/v1/ui/slider`

Post `/api/v1/ui/slider`.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `panel_id` | stringing | no |
| `label` | stringing | no |
| `min` | float | no |
| `max` | float | no |
| `default` | float | no |

Example body:

```json
{
  "addon_id": null,
  "panel_id": null,
  "label": null,
  "min": 1.0,
  "max": 1.0,
  "default": 1.0
}
```

---

### `POST /api/v1/ui/text_input`

Post `/api/v1/ui/text_input`.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `panel_id` | stringing | no |
| `label` | stringing | no |
| `default` | stringing | no |
| `read_only` | bool | no |

Example body:

```json
{
  "addon_id": null,
  "panel_id": null,
  "label": null,
  "default": null,
  "read_only": true
}
```

---

### `GET /api/v1/ui/theme`

Return the active theme plus schema, surfaces, and composition metadata.

---

### `POST /api/v1/ui/theme`

Apply tokens or a registered preset using replace/patch semantics.

| Field | Type | Required |
| --- | --- | --- |
| `theme_id` | stringing | yes |
| `tokens` | Dict[string, any | no |
| `mode` | string | no |

Example body:

```json
{
  "theme_id": null,
  "tokens": null,
  "mode": "string"
}
```

---

### `POST /api/v1/ui/theme/reset`

Restore the built-in StableProjectorz runtime UI color tokens.

No request body.

---

### `GET /api/v1/ui/themes`

List builtin and registered theme presets.

---

### `POST /api/v1/ui/themes/register`

Register or atomically replace a theme preset.

| Field | Type | Required |
| --- | --- | --- |
| `theme_id` | stringing | yes |
| `tokens` | Dict[string, any | yes |
| `label` | string | no |
| `owner` | string | no |

Example body:

```json
{
  "theme_id": null,
  "tokens": null,
  "label": "string",
  "owner": "string"
}
```

---

### `POST /api/v1/ui/themes/unregister`

Remove a registered preset without changing the active palette.

| Field | Type | Required |
| --- | --- | --- |
| `theme_id` | stringing | yes |

Example body:

```json
{
  "theme_id": null
}
```

---

### `POST /api/v1/ui/toggle`

Add a checkbox-style toggle to an add-on panel (rpc 1.14+).

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `panel_id` | stringing | no |
| `label` | stringing | no |
| `default` | bool | no |
| `callback` | string | no |

Example body:

```json
{
  "addon_id": null,
  "panel_id": null,
  "label": null,
  "default": true,
  "callback": "string"
}
```

---

### `POST /api/v1/ui/value`

Post `/api/v1/ui/value`.

| Field | Type | Required |
| --- | --- | --- |
| `element_id` | stringing | yes |
| `value` | any | no |

Example body:

```json
{
  "element_id": null,
  "value": null
}
```

---

### `GET /api/v1/ui/value/{element_id}`

Get `/api/v1/ui/value/{element_id}`.

---

## GPU Flow (optional)

*Optional.* Mounted only when the **GPU Flow** add-on is enabled. Known issue: with these routes mounted, FastAPI's OpenAPI generation fails (`PaceBody` is not fully defined), so `/docs` may not render.

### `POST /api/v1/gpu-flow/pace`

Post `/api/v1/gpu-flow/pace`.

No request body.

---

### `GET /api/v1/gpu-flow/status`

Get `/api/v1/gpu-flow/status`.

---

## Host lifecycle (internal)

*Internal.* Called by the Unity host (add-on load/unload, callbacks, value-change forwarding) and by readiness probes. Scripts normally do not call these.

### `GET /`

Root endpoint — same role as hitting Forge root: confirms local HTTP server is up.

---

### `GET /health`

Health check endpoint.

---

### `POST /invoke_callback`

Invoke an addon function by name. Called by Unity when user clicks an addon panel button.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `callback` | stringing | yes |

Example body:

```json
{
  "addon_id": null,
  "callback": null
}
```

---

### `POST /load_addon`

Load a single addon by id. Called by Unity when an addon is enabled.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |

Example body:

```json
{
  "addon_id": null
}
```

---

### `POST /notify_value_change`

Forward a Unity widget value change to the loaded add-on's optional on_value_change hook.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |
| `element_id` | stringing | yes |
| `element_type` | stringing | yes |
| `value` | any | no |

Example body:

```json
{
  "addon_id": null,
  "element_id": null,
  "element_type": null,
  "value": null
}
```

---

### `GET /ready`

Forge-style split: HTTP is always up when this returns; 'ready' means Python linked to Unity TCP (5555). Unity polls this like SD readiness — distinguish api_up vs unity_linked.

---

### `POST /unload_addon`

Unload a single addon by id. Called by Unity when an addon is disabled.

| Field | Type | Required |
| --- | --- | --- |
| `addon_id` | stringing | yes |

Example body:

```json
{
  "addon_id": null
}
```

---

