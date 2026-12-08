# Python and JSON-RPC API Reference (TCP port 5555)

> Reference for the current build: `Assets/StreamingAssets/AddonSystem/spz.py` (client signatures) and the `BuildAddonApiCapabilities` catalog in `Assets/_gm/Features/AddonSystem/Addon_SocketServer.cs` (RPC version 1.19). When you add or change a method, update this page and the catalog in the same change. The code is the source of truth.

## Transports

| Transport | Port | Who uses it | Entry point |
| --- | --- | --- | --- |
| JSON-RPC 2.0 over TCP (newline-delimited) | **5555** | Python add-ons, `spz.py`, the in-app Python server | `Addon_SocketServer` (wired from `Addon_MGR`) |
| HTTP REST (FastAPI + uvicorn) | **5557** | Web clients, curl, any HTTP client | `http_server.py` (see [REST reference](REST_API_DOCUMENTATION.md)) |
| Agent bridge (loopback JSON socket) | **8765** by default | `spz-mcp` / external agents (opt-in) | `SpzMcpSPZ` add-on; `spz.agent_bridge.apply_settings(listen, port, token)` |

The TCP wire format is one JSON-RPC 2.0 request per line, terminated by `\n`. Example:

```json
{"jsonrpc": "2.0", "method": "spz.cmd.get_total_mesh_count", "params": {}, "id": 1}
```

A response is one JSON line with `result` or `error`. The Python client raises `RuntimeError` when `error` is present. Long operations (exports, import, project save/load) use a longer timeout (300 s) than other calls (5 s).

## Python client

```python
import spz

api = spz.get_api()              # singleton SPZAPI
api.cameras.set_pos(0, 1.0, 2.0, 3.0)
print(api.scene.get_total_mesh_count())
api.sd.set_positive_prompt('a worn leather satchel, studio light')
api.sd.trigger_generation()
```

Each attribute on `SPZAPI` is a namespace object. Module-level helpers (`spz.cameras()`, `spz.sd()`, `spz.paint()`, ...) return the same objects.

| Attribute | Class | Covers |
| --- | --- | --- |
| `api.addon` | `AddonAPI` | Capabilities and context snapshot |
| `api.agent_bridge` | `AgentBridgeAPI` | SPZ MCP agent-bridge settings |
| `api.cameras` | `CameraAPI` | Viewport camera position, rotation, FOV |
| `api.view_cameras` | `ViewCamerasAPI` | Multi View Z slots, POVs, projection |
| `api.models` | `ModelsAPI` | Mesh selection, transforms, visibility, import |
| `api.scene` | `SceneAPI` | Mesh counts, bounds |
| `api.sd` | `StableDiffusionAPI` | Prompts, generation, status, workflow, ControlNet, skybox |
| `api.gen3d` | `Gen3DAPI` | 3D generation |
| `api.export` | `ExportAPI` | Textures and mesh export to disk |
| `api.workflow` | `WorkflowAPI` | Workflow mode |
| `api.controlnet` | `ControlNetAPI` | ControlNet units |
| `api.background` | `BackgroundAPI` | Skybox gradient colours |
| `api.project` | `ProjectAPI` | Save and load project |
| `api.projection` | `ProjectionAPI` | Projection camera stack |
| `api.ui` | `UIAPI` | Add-on panels, themes, icons |
| `api.editor` | `EditorLayoutAPI` | Side panel layout |
| `api.display` | `DisplayAPI` | Windowed and fullscreen mode |
| `api.ui_chrome` | `UiChromeAPI` | Ribbon tabs, cursor, UI scale, status text, EventSystem |
| `api.paint` | `PaintAPI` | Brush, layers, palettes, viewport strokes |

## Python method reference

### `api.addon` — `AddonAPI`

Capabilities and context snapshot.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_capabilities` | `()` | Return dict: ``spz_cmd``, ``spz_ui``, ``addon_rpc_version``, etc. |
| `get_context` | `()` | Blender-style snapshot: scene, pipelines, brush, paint layers, SD workflow block. |

### `api.agent_bridge` — `AgentBridgeAPI`

SPZ MCP agent-bridge settings.

| Method | Signature | Notes |
| --- | --- | --- |
| `apply_settings` | `(listen=False, port=8765, token='')` |  |
| `get_status` | `()` |  |

### `api.cameras` — `CameraAPI`

Viewport camera position, rotation, FOV.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_all_fovs` | `()` | Get FOVs of all cameras |
| `get_all_positions` | `()` | Get positions of all cameras |
| `get_all_rotations` | `()` | Get rotations of all cameras |
| `get_fov` | `(camera_index)` | Get field of view for one viewport camera. |
| `get_pos` | `(camera_index)` | Get camera position |
| `get_rot` | `(camera_index)` | Get camera rotation (quaternion) for one viewport camera. |
| `set_fov` | `(camera_index, fov)` | Set camera field of view |
| `set_pos` | `(camera_index, x, y, z)` | Set camera position |
| `set_rot` | `(camera_index, x, y, z, w)` | Set camera rotation (quaternion) |

### `api.view_cameras` — `ViewCamerasAPI`

Multi View Z slots, POVs, projection.

| Method | Signature | Notes |
| --- | --- | --- |
| `apply_slot_pov` | `(camera_index, pov)` | Apply pose/FOV/pin to one slot (works when inactive). |
| `exit_to_station` | `()` | Leave Multi View Z quiet capture and keep one station camera. |
| `free_look` | `()` | Orbit the viewport without moving the Multi View Z preset cameras. |
| `get_depth_previews` | `()` | Render the SD depth (what ControlNet Depth sends) for one enabled view camera (the current one if enabled, else the first enabled) into a single PNG. Returns success, preview_path, view_camera_indices ([that 0-based index]), or error. Restores the current camera and navigation lock. Multi View Z itself uses the live depth bind instead. |
| `get_povs` | `()` | Full multiview snapshot: pos/rot/FOV/pin per slot plus active flags. |
| `get_projection` | `(camera_index)` | ``orthographic``, ``orthographic_size``, ``field_of_view`` for one view camera slot (active or not). |
| `get_state` | `()` | Unity dict: ``count``, ``current_index``, ``active`` (bools), ``num_active``, ``note``. |
| `isolate` | `(camera_index)` | Show only one view camera; disables all other slots. |
| `restore_povs` | `(povs)` | Restore a full multiview layout from a list of POV dicts (see get_povs). |
| `set_active` | `(camera_index, active)` | Turn one view camera on or off. |
| `set_auto_blend` | `(enabled)` | When false, Multi View Z leaves Blend Cams for the user after Generate. |
| `set_current` | `(camera_index)` | Focus/orbit target: must be an active camera index. |
| `set_enabled_count` | `(count)` | Enable the first ``count`` view cameras, disable the rest. Returns True if Unity accepted. |
| `set_projection` | `(camera_index, orthographic=None, orthographic_size=None, field_of_view=None)` | Set projection mode / ortho size / FOV. Pass only keys you need (orthographic True/False, sizes, etc.). ``orthographic_size`` alone switches the slot to orthographic and sets size. Returns True if Unity applied at least one change. |

### `api.models` — `ModelsAPI`

Mesh selection, transforms, visibility, import.

| Method | Signature | Notes |
| --- | --- | --- |
| `deselect` | `(mesh_id)` | Deselect a mesh by ID |
| `deselect_all` | `()` | Deselect all meshes |
| `get_bounds` | `(mesh_id)` | Get mesh bounds |
| `get_name` | `(mesh_id)` | Get mesh name |
| `get_pos` | `(mesh_id)` | Get mesh position |
| `get_rot` | `(mesh_id)` | Get mesh rotation (quaternion) |
| `get_scale` | `(mesh_id)` | Get mesh scale |
| `get_selected` | `()` | Get list of selected mesh IDs |
| `get_visibility` | `(mesh_id)` | Get mesh visibility |
| `import_from_file` | `(filepath)` | Load a 3D model from an absolute file path (non-interactive; same as in-app Load model). |
| `select` | `(mesh_id)` | Select a mesh by ID |
| `select_all` | `()` | Select all meshes in scene |
| `set_pos` | `(mesh_id, x, y, z)` | Set mesh position |
| `set_positions` | `(mesh_ids, positions)` | Batch set mesh positions (performance optimization) Args: mesh_ids: List of mesh IDs positions: List of (x, y, z) tuples or dicts with x, y, z Returns: int: Number of successfully updated meshes |
| `set_rot` | `(mesh_id, x, y, z, w)` | Set mesh rotation (quaternion) |
| `set_rotations` | `(mesh_ids, rotations)` | Batch set mesh rotations (performance optimization) Args: mesh_ids: List of mesh IDs rotations: List of (x, y, z, w) tuples or dicts with x, y, z, w Returns: int: Number of successfully updated meshes |
| `set_scale` | `(mesh_id, x, y, z)` | Set mesh scale |
| `set_scales` | `(mesh_ids, scales)` | Batch set mesh scales (performance optimization) Args: mesh_ids: List of mesh IDs scales: List of (x, y, z) tuples or dicts with x, y, z Returns: int: Number of successfully updated meshes |
| `set_visibility` | `(mesh_id, visible)` | Set mesh visibility |

### `api.scene` — `SceneAPI`

Mesh counts, bounds.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_all_mesh_ids` | `()` | Get all mesh IDs in scene |
| `get_selected_mesh_count` | `()` | Get number of selected meshes |
| `get_selected_meshes_bounds` | `()` | Get bounds of all selected meshes |
| `get_total_mesh_count` | `()` | Get total number of meshes in scene |

### `api.sd` — `StableDiffusionAPI`

Prompts, generation, status, workflow, ControlNet, skybox.

| Method | Signature | Notes |
| --- | --- | --- |
| `controlnet_active_count` | `()` |  |
| `controlnet_unit_count` | `()` |  |
| `get_connection_endpoint` | `()` | Current Stable Diffusion SERV ip/port (2D connection strip). |
| `get_controlnet_enabled` | `(unit_index: int)` |  |
| `get_controlnet_model` | `(unit_index: int)` |  |
| `get_controlnet_weight` | `(unit_index: int)` |  |
| `get_controlnet_what_to_send` | `(unit_index: int)` |  |
| `get_generation_options` | `()` | Snapshot for Forge/external tools: denoise, mask blur, toggles, edge, workflow_mode, sd_connected. |
| `get_negative_prompt` | `()` | Get current negative prompt |
| `get_positive_prompt` | `()` | Get current positive prompt |
| `get_skybox_bottom_color` | `()` |  |
| `get_skybox_top_color` | `()` |  |
| `get_workflow_mode` | `()` | Current workflow ribbon mode (e.g. Inpaint_Color, ProjectionsMasking). |
| `is_connected` | `()` | Check if Stable Diffusion service is connected |
| `is_generating` | `()` | Check if generation is in progress |
| `is_skybox_gradient_clear` | `()` |  |
| `mark_sd_disconnected` | `()` | Force the SD SERV strip into the disconnected state. |
| `set_connection_endpoint` | `(ip: str, port: int)` | Point the SD SERV connection at ip:port. |
| `set_controlnet_enabled` | `(unit_index: int, enabled: bool)` |  |
| `set_controlnet_weight` | `(unit_index: int, weight: float)` |  |
| `set_controlnet_what_to_send` | `(unit_index: int, what: str)` |  |
| `set_denoising_strength` | `(value: float)` |  |
| `set_ignore_depth_or_normals` | `(on: bool)` |  |
| `set_mask_blur` | `(value: float)` |  |
| `set_negative_prompt` | `(prompt)` | Set negative prompt |
| `set_positive_prompt` | `(prompt)` | Set positive prompt |
| `set_skybox_color` | `(is_top: bool, r: float, g: float, b: float, a: float = 1.0)` |  |
| `set_soft_inpaint` | `(on: bool)` |  |
| `set_tileable_inpaint` | `(on: bool)` |  |
| `set_workflow_mode` | `(mode: str)` | Set workflow mode by enum name (case-insensitive). |
| `stop_generation` | `()` | Stop current generation |
| `trigger_generation` | `(is_background=False)` | Trigger texture generation |

### `api.gen3d` — `Gen3DAPI`

3D generation.

| Method | Signature | Notes |
| --- | --- | --- |
| `is_connected` | `()` | Check if the external 3D generation service is connected. |
| `is_in_progress` | `()` | Check if 3D generation is in progress |
| `is_ready` | `()` | Check if 3D generation can start |
| `trigger` | `()` | Trigger 3D generation |

### `api.export` — `ExportAPI`

Textures and mesh export to disk.

| Method | Signature | Notes |
| --- | --- | --- |
| `export_3d_with_textures` | `()` | Export 3D model with textures |
| `export_3d_with_textures_to_path` | `(mesh_filepath)` | Export the current 3D model and associated textures to a full mesh file path (no save dialog). |
| `export_projection_textures` | `(is_dilate=True)` | Export projection textures |
| `export_projection_textures_to_path` | `(texture_base_path, is_dilate=True)` | Export projection UV textures to a PNG base path (no save dialog). Blocks until write finishes. |
| `export_view_textures` | `()` | Export view textures (what camera sees) |

### `api.workflow` — `WorkflowAPI`

Workflow mode.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_mode` | `()` | Get current workflow mode |
| `set_mode` | `(mode)` | Set workflow mode Valid modes: - "ProjectionsMasking" - "Inpaint_Color" - "Inpaint_NoColor" - "TotalObject" - "WhereEmpty" - "AntiShade" |

### `api.controlnet` — `ControlNetAPI`

ControlNet units.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_active_unit_count` | `()` | Get number of active ControlNet units |
| `get_unit_count` | `()` | Get total number of ControlNet units |
| `get_unit_enabled` | `(unit_index)` | Get enabled state of a ControlNet unit Args: unit_index: Index of the ControlNet unit (0-based) Returns: bool or None if unit doesn't exist |
| `get_unit_model` | `(unit_index)` | Get ControlNet unit model name Args: unit_index: Index of the ControlNet unit (0-based) Returns: str or None if unit doesn't exist |
| `get_unit_weight` | `(unit_index)` | Get ControlNet unit weight Args: unit_index: Index of the ControlNet unit (0-based) Returns: float or None if unit doesn't exist |
| `set_unit_enabled` | `(unit_index, enabled)` | Enable or disable a ControlNet unit Args: unit_index: Index of the ControlNet unit (0-based) enabled: True to enable, False to disable |
| `set_unit_weight` | `(unit_index, weight)` | Set ControlNet unit weight Args: unit_index: Index of the ControlNet unit (0-based) weight: Control weight (0.0-2.0) |

### `api.background` — `BackgroundAPI`

Skybox gradient colours.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_skybox_bottom_color` | `()` | Get skybox bottom gradient color Returns: dict with r, g, b, a (0.0-1.0) or None if failed |
| `get_skybox_top_color` | `()` | Get skybox top gradient color Returns: dict with r, g, b, a (0.0-1.0) or None if failed |
| `is_gradient_clear` | `()` | Check if skybox gradient is clear (no gradient colors) |
| `set_skybox_color` | `(is_top, r, g, b, a=1.0)` | Set skybox gradient color Args: is_top: True for top color, False for bottom color r, g, b, a: Color components (0.0-1.0) |

### `api.project` — `ProjectAPI`

Save and load project.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_data_dir` | `()` | Get project data directory path when a .spz project is saved. Returns: str or None if unsaved (session exchange folder only — not a saved project). |
| `get_data_dir_or_session` | `()` | Data dir for file exchange: saved project dir, or the per-machine session folder. The Blender bridge uses this same folder over HTTP for unsaved projects — in-app exchange paths must match it, not the stricter get_data_dir(). Returns: str or None if Unity has no folder at all. |
| `get_path` | `()` | Get current project filepath (if saved) Returns: str or None if project hasn't been saved |
| `get_version` | `()` | Get project version string Returns: str or None if failed |
| `is_operation_in_progress` | `()` | Check if save or load operation is in progress Returns: bool: True if save or load is currently running |
| `load` | `()` | Load project (shows file dialog) Note: This is async - returns immediately, actual load happens in background. Use is_operation_in_progress() to check if load is complete. |
| `save` | `()` | Save project (shows file dialog) Note: This is async - returns immediately, actual save happens in background. Use is_operation_in_progress() to check if save is complete. |

### `api.projection` — `ProjectionAPI`

Projection camera stack.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_count` | `()` | Get number of projection cameras |
| `get_pos` | `(camera_index)` | Get projection camera position |
| `get_rot` | `(camera_index)` | Get projection camera rotation (quaternion) |
| `set_pos` | `(camera_index, x, y, z)` | Set projection camera position |
| `set_rot` | `(camera_index, x, y, z, w)` | Set projection camera rotation (quaternion) |

### `api.ui` — `UIAPI`

Add-on panels, themes, icons.

| Method | Signature | Notes |
| --- | --- | --- |
| `apply_theme` | `(theme_id, tokens=None, mode=None)` | Apply a token body or registered preset using replace/patch semantics. ``tokens`` may contain: ``panel_bg``, ``control_bg``, ``field_bg``, ``accent``, ``text_primary``, ``text_muted``, and ``handle``. Colors use ``#RRGGBB`` or ``#RRGGBBAA``. The returned dict includes ``success`` and either the effective palette or an ``error``. Omit ``tokens`` to apply a registered preset by id. ``mode`` may be ``replace`` (default) or ``patch``. |
| `attach_viewport_axis_gizmo` | `(size=None, margin=None, center_icon=None, center_command=None)` | Dock the XYZ orientation gizmo in the top-right of the main 3D viewport. One-shot; safe to retry until Unity returns success. JSON-RPC: ``spz.ui.attach_viewport_axis_gizmo`` with optional params: ``size`` (px, gizmo square), ``margin`` (px from the viewport corner), ``center_icon`` (png path; relative names resolve inside the add-on folder), ``center_command`` (default ``viewport_axis_gizmo_overview`` → frames the scene). |
| `attach_viewport_fullview_ribbon_toggle` | `(button_label=None, command=None)` | Dock FULL/SCREEN above the main viewport Gen Art control (not a command-ribbon tab). One-shot; safe to retry until Unity returns success. JSON-RPC: ``spz.ui.attach_viewport_fullview_toggle`` with optional params: ``button_label`` (str), ``command`` (str, default ``viewport_fullview_toggle`` → ``RibbonDock_CommandBridge``). Omit both to use transport defaults for legacy callers; add-ons should pass explicit ``button_label`` / ``command``. |
| `create_panel` | `(addon_id, title)` | Create a UI panel for an add-on |
| `get_panel` | `(panel_id)` | Get a panel by ID |
| `get_theme` | `()` | Return the active theme, typed token_schema (color\|float), bound surfaces, and composition metadata (rpc 1.13+). |
| `list_line_icons` | `()` | List built-in StudioLineIcon names (icon pack v1, rpc 1.15+). |
| `list_themes` | `()` | Return builtin and registered theme presets plus active catalog state. |
| `register_theme` | `(theme_id, tokens, label=None, owner=None)` | Register or atomically replace a complete host-backed theme preset (colors #RRGGBB[AA]; scales as floats). |
| `reset_theme` | `()` | Restore the built-in StableProjectorz runtime UI color tokens. |
| `set_line_icon` | `(tab, icon)` | Set a CommandRibbon strip tab line glyph by tab name substring (rpc 1.15+). ``tab`` matches strip cell names (e.g. ``Paint``, ``Art``, ``Nomad``). ``icon`` is a name from ``list_line_icons`` (e.g. ``Brush``, ``Mesh``). |
| `unregister_theme` | `(theme_id)` | Remove a registered preset without changing the active palette. |

### `api.editor` — `EditorLayoutAPI`

Side panel layout.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_layout` | `()` | Returns Unity result dict: ``left_visible``, ``right_visible``, ``viewport_expanded``, ``success``. |
| `set_center_max` | `(on: bool)` | On-screen full view (both side columns hidden): ``on`` → ``center_max``; ``off`` → ``center_max_off``. |
| `set_layout` | `(left_visible=True, right_visible=True)` | Alias of ``set_side_panels``. |
| `set_mode` | `(mode)` | ``mode``: ``default`` — both side columns on; ``viewport_focus`` / ``fullscreen_center`` — both off (widest center); ``center_max`` / ``ribbon_right`` — on-screen full view: both skeleton side columns off (center viewport + inner ribbons only; same as in-app toggle); ``center_max_off`` — restore layout saved when entering ``center_max``. Returns True if Unity reported success. |
| `set_side_panels` | `(left_visible=True, right_visible=True)` | Restore or hide side columns. Returns True if Unity reported success. |

### `api.display` — `DisplayAPI`

Windowed and fullscreen mode.

| Method | Signature | Notes |
| --- | --- | --- |
| `get_mode` | `()` | Unity dict: ``fullscreen``, ``fullscreen_mode``, ``exclusive_fullscreen``, ``width``, ``height``, etc. |
| `set_borderless_fullscreen` | `(width=None, height=None)` |  |
| `set_exclusive_fullscreen` | `(width=None, height=None, refresh_rate_hz=None)` |  |
| `set_mode` | `(mode, width=None, height=None, refresh_rate_hz=None)` | ``mode``: ``windowed``, ``exclusive_fullscreen`` (alias ``exclusive``), ``borderless_fullscreen`` (alias ``borderless``). Optional ``width``/``height`` for resolution; ``refresh_rate_hz`` for exclusive mode with explicit resolution. Omitting width/height: fullscreen modes use the primary monitor size; windowed restores the last saved window size (or 1920x1080). Returns True if Unity reported success. |
| `set_windowed` | `(width=None, height=None)` |  |

### `api.ui_chrome` — `UiChromeAPI`

Ribbon tabs, cursor, UI scale, status text, EventSystem.

| Method | Signature | Notes |
| --- | --- | --- |
| `addon_tab_id` | `(addon_folder_id)` | Tab title for an add-on panel: ``addon_<folderId>`` (matches Unity ``AddonRibbonIntegration``). |
| `get_cursor` | `()` | ``lock_mode``, ``visible``. |
| `get_event_system` | `()` |  |
| `get_ribbon_tabs` | `()` | Unity dict with ``tabs`` list and optional ``note``. |
| `get_ui_scale` | `()` |  |
| `get_ui_target_active` | `(target_id)` |  |
| `list_ui_targets` | `()` |  |
| `select_ribbon_tab` | `(tab_title)` | Activate ribbon tab by title (case-insensitive). Returns True if Unity matched a tab. |
| `set_cursor` | `(lock_mode=None, visible=None)` | Set ``lock_mode`` (``None``/``Locked``/``Confined``) and/or ``visible``; pass only what you need. |
| `set_event_system` | `(enabled)` |  |
| `set_ui_scale` | `(scale_multiplier)` |  |
| `set_ui_target_active` | `(target_id, active)` |  |
| `show_status_text` | `(message, duration=2.0, text_is_eta=False, progress_visibility=False)` |  |

### `api.paint` — `PaintAPI`

Brush, layers, palettes, viewport strokes.

| Method | Signature | Notes |
| --- | --- | --- |
| `add_layer` | `(name=None)` |  |
| `add_swatch` | `(r, g, b, a=1.0)` |  |
| `apply_swatch_to_brush` | `(index)` |  |
| `get_brush_settings` | `()` | Return dict from Unity or empty dict if unavailable. |
| `get_layers` | `()` | Return layer stack summary from Unity. |
| `get_palette` | `()` |  |
| `list_brushes` | `()` |  |
| `list_palettes` | `()` |  |
| `load_palette` | `(path_or_name)` |  |
| `move_layer` | `(from_index, to_index)` |  |
| `paint_stroke` | `(points, painter=None)` | Paint a viewport polyline. ``points`` is a list of {x,y} or [x,y] in viewport 01. |
| `remove_layer` | `(index)` |  |
| `remove_swatch` | `(index)` |  |
| `set_active_layer` | `(index)` |  |
| `set_brush_angle` | `(angle_deg)` |  |
| `set_brush_color` | `(r, g, b, a=1.0)` |  |
| `set_brush_opacity` | `(value01)` |  |
| `set_brush_roundness` | `(value01)` |  |
| `set_brush_size` | `(value01)` |  |
| `set_brush_spacing` | `(value01)` |  |
| `set_brush_stamp_index` | `(index)` |  |
| `set_brush_stamp_name` | `(name)` |  |
| `set_brush_tool_mode` | `(mode)` |  |
| `set_layer_name` | `(index, name)` |  |
| `set_layer_opacity` | `(index, opacity01)` |  |
| `set_layer_visible` | `(index, visible)` |  |
| `set_swatch_color` | `(index, r, g, b, a=1.0)` |  |

### Module-level helpers

`spz.get_api()`, and one helper per namespace: `spz.addon()`, `spz.cameras()`, `spz.view_cameras()`, `spz.models()`, `spz.scene()`, `spz.sd()`, `spz.gen3d()`, `spz.export()`, `spz.workflow()`, `spz.controlnet()`, `spz.background()`, `spz.project()`, `spz.projection()`, `spz.ui()`, `spz.editor()`, `spz.display()`, `spz.ui_chrome()`, `spz.paint()`.

## Raw JSON-RPC methods

The build's capability catalog lists **155 `spz.cmd.*`** methods and **29 `spz.ui.*`** methods. Call `spz.cmd.get_api_capabilities` (or `GET /api/v1/meta`) at runtime to read the live list.

Coverage column: **wrapper** means a `spz.py` method calls it. **raw** means JSON-RPC only: no public Python wrapper yet. Raw calls can be made over the TCP socket with the framing above.

| Method | Coverage |
| --- | --- |
| `spz.cmd.add_paint_layer` | wrapper |
| `spz.cmd.add_swatch` | wrapper |
| `spz.cmd.agent_bridge_apply_settings` | wrapper |
| `spz.cmd.agent_bridge_get_status` | wrapper |
| `spz.cmd.apply_swatch_to_brush` | wrapper |
| `spz.cmd.apply_view_camera_slot_pov` | wrapper |
| `spz.cmd.deselect_all_meshes` | wrapper |
| `spz.cmd.deselect_mesh` | wrapper |
| `spz.cmd.exit_orbit_to_station` | wrapper |
| `spz.cmd.export_3d_with_textures` | wrapper |
| `spz.cmd.export_3d_with_textures_to_path` | wrapper |
| `spz.cmd.export_projection_textures` | wrapper |
| `spz.cmd.export_projection_textures_to_path` | wrapper |
| `spz.cmd.export_view_textures` | wrapper |
| `spz.cmd.get_active_controlnet_unit_count` | wrapper |
| `spz.cmd.get_addon_context` | wrapper |
| `spz.cmd.get_all_camera_fovs` | wrapper |
| `spz.cmd.get_all_camera_positions` | wrapper |
| `spz.cmd.get_all_camera_rotations` | wrapper |
| `spz.cmd.get_all_mesh_ids` | wrapper |
| `spz.cmd.get_api_capabilities` | wrapper |
| `spz.cmd.get_brush_settings` | wrapper |
| `spz.cmd.get_camera_fov` | wrapper |
| `spz.cmd.get_camera_pos` | wrapper |
| `spz.cmd.get_camera_rot` | wrapper |
| `spz.cmd.get_controlnet_unit_count` | wrapper |
| `spz.cmd.get_controlnet_unit_enabled` | wrapper |
| `spz.cmd.get_controlnet_unit_model` | wrapper |
| `spz.cmd.get_controlnet_unit_weight` | wrapper |
| `spz.cmd.get_controlnet_unit_what_to_send` | wrapper |
| `spz.cmd.get_cursor_state` | wrapper |
| `spz.cmd.get_display_mode` | wrapper |
| `spz.cmd.get_editor_layout` | wrapper |
| `spz.cmd.get_event_system` | wrapper |
| `spz.cmd.get_manipulation_target_mesh_id` | raw |
| `spz.cmd.get_mesh_bounds` | wrapper |
| `spz.cmd.get_mesh_name` | wrapper |
| `spz.cmd.get_mesh_pos` | wrapper |
| `spz.cmd.get_mesh_rot` | wrapper |
| `spz.cmd.get_mesh_scale` | wrapper |
| `spz.cmd.get_mesh_visibility` | wrapper |
| `spz.cmd.get_negative_prompt` | wrapper |
| `spz.cmd.get_paint_layers` | wrapper |
| `spz.cmd.get_palette` | wrapper |
| `spz.cmd.get_positive_prompt` | wrapper |
| `spz.cmd.get_project_data_dir` | wrapper |
| `spz.cmd.get_project_path` | wrapper |
| `spz.cmd.get_project_version` | wrapper |
| `spz.cmd.get_projection_camera_count` | wrapper |
| `spz.cmd.get_projection_camera_pos` | wrapper |
| `spz.cmd.get_projection_camera_rot` | wrapper |
| `spz.cmd.get_ribbon_tabs` | wrapper |
| `spz.cmd.get_sd_connection` | wrapper |
| `spz.cmd.get_sd_workflow_options` | wrapper |
| `spz.cmd.get_selected_mesh_count` | wrapper |
| `spz.cmd.get_selected_meshes` | wrapper |
| `spz.cmd.get_selected_meshes_bounds` | wrapper |
| `spz.cmd.get_skybox_bottom_color` | wrapper |
| `spz.cmd.get_skybox_top_color` | wrapper |
| `spz.cmd.get_spz_go_pending_pull` | raw |
| `spz.cmd.get_total_mesh_count` | wrapper |
| `spz.cmd.get_ui_scale` | wrapper |
| `spz.cmd.get_ui_target_active` | wrapper |
| `spz.cmd.get_view_camera_povs` | wrapper |
| `spz.cmd.get_view_camera_projection` | wrapper |
| `spz.cmd.get_view_cameras` | wrapper |
| `spz.cmd.get_workflow_mode` | wrapper |
| `spz.cmd.import_3d_model` | wrapper |
| `spz.cmd.is_3d_connected` | wrapper |
| `spz.cmd.is_3d_generation_in_progress` | wrapper |
| `spz.cmd.is_3d_generation_ready` | wrapper |
| `spz.cmd.is_generating` | wrapper |
| `spz.cmd.is_project_operation_in_progress` | wrapper |
| `spz.cmd.is_sd_connected` | wrapper |
| `spz.cmd.is_skybox_gradient_clear` | wrapper |
| `spz.cmd.isolate_view_camera` | wrapper |
| `spz.cmd.list_brushes` | wrapper |
| `spz.cmd.list_palettes` | wrapper |
| `spz.cmd.list_ui_targets` | wrapper |
| `spz.cmd.load_palette` | wrapper |
| `spz.cmd.load_project` | wrapper |
| `spz.cmd.mark_sd_disconnected` | wrapper |
| `spz.cmd.move_paint_layer` | wrapper |
| `spz.cmd.orbit_free_look` | wrapper |
| `spz.cmd.paint_viewport_stroke` | wrapper |
| `spz.cmd.remove_paint_layer` | wrapper |
| `spz.cmd.remove_swatch` | wrapper |
| `spz.cmd.restore_view_camera_povs` | wrapper |
| `spz.cmd.save_project` | wrapper |
| `spz.cmd.select_all_meshes` | wrapper |
| `spz.cmd.select_mesh` | wrapper |
| `spz.cmd.set_active_paint_layer` | wrapper |
| `spz.cmd.set_brush_angle` | wrapper |
| `spz.cmd.set_brush_color` | wrapper |
| `spz.cmd.set_brush_depth_limit` | raw |
| `spz.cmd.set_brush_opacity` | wrapper |
| `spz.cmd.set_brush_roundness` | wrapper |
| `spz.cmd.set_brush_scatter_mode` | raw |
| `spz.cmd.set_brush_size` | wrapper |
| `spz.cmd.set_brush_spacing` | wrapper |
| `spz.cmd.set_brush_stamp_index` | wrapper |
| `spz.cmd.set_brush_stamp_name` | wrapper |
| `spz.cmd.set_brush_symmetry_x` | raw |
| `spz.cmd.set_brush_tip_follows_stroke` | raw |
| `spz.cmd.set_brush_tool_mode` | wrapper |
| `spz.cmd.set_camera_fov` | wrapper |
| `spz.cmd.set_camera_pos` | wrapper |
| `spz.cmd.set_camera_rot` | wrapper |
| `spz.cmd.set_controlnet_unit_enabled` | wrapper |
| `spz.cmd.set_controlnet_unit_weight` | wrapper |
| `spz.cmd.set_controlnet_unit_what_to_send` | wrapper |
| `spz.cmd.set_current_view_camera` | wrapper |
| `spz.cmd.set_cursor_state` | wrapper |
| `spz.cmd.set_display_mode` | wrapper |
| `spz.cmd.set_editor_layout` | wrapper |
| `spz.cmd.set_event_system` | wrapper |
| `spz.cmd.set_mesh_pos` | wrapper |
| `spz.cmd.set_mesh_positions` | wrapper |
| `spz.cmd.set_mesh_rot` | wrapper |
| `spz.cmd.set_mesh_rotations` | wrapper |
| `spz.cmd.set_mesh_scale` | wrapper |
| `spz.cmd.set_mesh_scales` | wrapper |
| `spz.cmd.set_mesh_visibility` | wrapper |
| `spz.cmd.set_negative_prompt` | wrapper |
| `spz.cmd.set_orbit_auto_blend` | wrapper |
| `spz.cmd.set_paint_layer_name` | wrapper |
| `spz.cmd.set_paint_layer_opacity` | wrapper |
| `spz.cmd.set_paint_layer_visible` | wrapper |
| `spz.cmd.set_positive_prompt` | wrapper |
| `spz.cmd.set_projection_camera_pos` | wrapper |
| `spz.cmd.set_projection_camera_rot` | wrapper |
| `spz.cmd.set_ribbon_tab` | wrapper |
| `spz.cmd.set_sd_connection` | wrapper |
| `spz.cmd.set_sd_denoising_strength` | wrapper |
| `spz.cmd.set_sd_ignore_depth_or_normals` | wrapper |
| `spz.cmd.set_sd_inpainting_mask_invert` | raw |
| `spz.cmd.set_sd_mask_blur` | wrapper |
| `spz.cmd.set_sd_soft_inpaint` | wrapper |
| `spz.cmd.set_sd_strict_isolation_flip` | raw |
| `spz.cmd.set_sd_strict_mask_isolation` | raw |
| `spz.cmd.set_sd_tileable_inpaint` | wrapper |
| `spz.cmd.set_skybox_color` | wrapper |
| `spz.cmd.set_swatch_color` | wrapper |
| `spz.cmd.set_ui_scale` | wrapper |
| `spz.cmd.set_ui_target_active` | wrapper |
| `spz.cmd.set_view_camera_active` | wrapper |
| `spz.cmd.set_view_camera_projection` | wrapper |
| `spz.cmd.set_view_cameras_enabled_count` | wrapper |
| `spz.cmd.set_workflow_mode` | wrapper |
| `spz.cmd.show_status_text` | wrapper |
| `spz.cmd.stop_generation` | wrapper |
| `spz.cmd.stream_mesh_to_blender` | wrapper |
| `spz.cmd.trigger_3d_generation` | wrapper |
| `spz.cmd.trigger_texture_generation` | wrapper |
| `spz.cmd.view_camera_depth_previews` | wrapper |

### `spz.ui.*` methods

| Method | Coverage |
| --- | --- |
| `spz.ui.add_art_icon` | wrapper |
| `spz.ui.add_art_icon_row` | wrapper |
| `spz.ui.add_button` | wrapper |
| `spz.ui.add_dropdown` | wrapper |
| `spz.ui.add_foldout` | wrapper |
| `spz.ui.add_host_sections` | wrapper |
| `spz.ui.add_inline_button_row` | wrapper |
| `spz.ui.add_slider` | wrapper |
| `spz.ui.add_text_input` | wrapper |
| `spz.ui.add_toggle` | wrapper |
| `spz.ui.apply_theme` | wrapper |
| `spz.ui.attach_viewport_axis_gizmo` | wrapper |
| `spz.ui.attach_viewport_fullview_toggle` | wrapper |
| `spz.ui.collapse_foldout` | wrapper |
| `spz.ui.create_panel` | wrapper |
| `spz.ui.get_theme` | wrapper |
| `spz.ui.get_value` | wrapper |
| `spz.ui.list_line_icons` | wrapper |
| `spz.ui.list_themes` | wrapper |
| `spz.ui.register_theme` | wrapper |
| `spz.ui.reset_theme` | wrapper |
| `spz.ui.set_art_icon_face` | wrapper |
| `spz.ui.set_art_icon_image` | wrapper |
| `spz.ui.set_art_icon_label` | wrapper |
| `spz.ui.set_art_icon_live_depth` | wrapper |
| `spz.ui.set_dropdown_options` | wrapper |
| `spz.ui.set_line_icon` | wrapper |
| `spz.ui.set_value` | wrapper |
| `spz.ui.unregister_theme` | wrapper |


## Versioning

`addon_rpc_version` (returned by `spz.cmd.get_api_capabilities`) increments when the surface changes. This build reports **1.19**. Check it before relying on newer methods.

