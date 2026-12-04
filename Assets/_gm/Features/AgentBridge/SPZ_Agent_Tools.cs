using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	// Main-thread pump for the diagnostics tools. Created by SPZ_Agent_Tools.DiagBoot.
	// Frame sampling, exception screenshots and transition snapshots run from here.
	public sealed class SPZ_Agent_DiagHost : MonoBehaviour {
		public static SPZ_Agent_DiagHost instance { get; private set; }

		public static void Ensure() {
			if (instance != null) return;
			var go = new GameObject("SPZ_Agent_Diagnostics");
			DontDestroyOnLoad(go);
			go.AddComponent<SPZ_Agent_DiagHost>();
		}

		void Awake() {
			if (instance != null && instance != this) { Destroy(gameObject); return; }
			instance = this;
		}

		void OnDestroy() {
			if (instance == this) instance = null;
		}

		void Update() {
			SPZ_Agent_Tools.DiagFrameTick();
		}
	}


	// The catalogue the bridge exposes. Deliberately curated rather than auto-derived
	// from every StaticEvents id: most of those ids are internal UI plumbing
	// ("SetButtonsInteractable"), and handing an agent 87 undocumented switches is a
	// good way to get unpredictable behaviour. Broad access is still available through
	// 'list_events' + 'invoke_event' for anyone who wants it.
	//
	// Every tool must answer exactly once, via ok(...) or fail(...). Answering from a
	// later frame is fine and expected (see get_viewport_screenshot).
	public static class SPZ_Agent_Tools {

	    static readonly Dictionary<string, AgentTool> _tools = new Dictionary<string, AgentTool>(StringComparer.Ordinal);
	    static bool _registered = false;

	    public static AgentTool Find(string name){
	        if (name == null){ return null; }
	        return _tools.TryGetValue(name, out AgentTool t) ? t : null;
	    }


	    public static void RegisterAll(){
	        // Upsert catalogue each boot (safe if bridge re-inits after domain reload).
	        _registered = true;

	        Add("describe", "Describe the tool catalogue",
	            "Protocol version and the full catalogue of available tools. Call this first.",
	            null, Tool_Describe,
	            readOnly: true, idempotent: true);

	        Add("get_app_state", "Read app state",
	            "Snapshot of the app: version, WebUI connections, loaded 3D model, UDIM tiles, selection, and whether a generation is running.",
	            null, Tool_GetAppState,
	            readOnly: true, idempotent: true);

	        // Read-only, but not idempotent: the viewport changes as the user navigates,
	        // so two identical calls legitimately return different pixels.
	        Add("get_viewport_screenshot", "Capture the viewport",
	            "PNG capture of a region of the main 3D viewport, as base64. Coordinates are viewport-normalized, (0,0) bottom-left to (1,1) top-right.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("min_x", "number", false, "Left edge, 0..1. Default 0."),
	                new AgentParamDesc("min_y", "number", false, "Bottom edge, 0..1. Default 0."),
	                new AgentParamDesc("max_x", "number", false, "Right edge, 0..1. Default 1."),
	                new AgentParamDesc("max_y", "number", false, "Top edge, 0..1. Default 1."),
	            },
	            Tool_Screenshot,
	            readOnly: true, idempotent: false, returnsImage: true);

	        Add("inspect_ui_state", "Inspect live UI state",
	            "Read-only snapshot of UI objects whose names match name_contains (comma-separated, case-insensitive). For each match: hierarchy path, activeSelf, activeInHierarchy, CanvasGroup alpha/interactable/blocksRaycasts, and size. Also lists every visible (alpha > 0.01) CanvasGroup in the right-hand column, which is where overlapping 2D/3D strips live. Includes the current DimensionMode and whether WorkflowRibbon_UI is ready.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("name_contains", "string", false, "Comma-separated name fragments. Default: Workflow_Ribbon,BrushRibbon,Direction."),
	                new AgentParamDesc("max_nodes", "integer", false, "Cap on matched objects returned. Default 200."),
	            },
	            Tool_InspectUiState,
	            readOnly: true, idempotent: true);

	        Add("get_console_log", "Read the Unity console",
	            "Buffered Unity console messages (logs, warnings, errors, exceptions, asserts), oldest first, after since_seq. Poll with since_seq = next_since_seq from the last reply. 'gap' is true if messages were dropped from the buffer before you read them.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("since_seq", "integer", false, "Return entries with seq greater than this. Default 0 (from the start of the buffer)."),
	                new AgentParamDesc("max_entries", "integer", false, "Cap per reply, 1..500. Default 100."),
	                new AgentParamDesc("min_level", "string", false, "all | warning | error. Default all."),
	            },
	            Tool_GetConsoleLog,
	            readOnly: true, idempotent: false);

	        Add("list_exception_screenshots", "List exception screenshots",
	            "Screenshots taken automatically when an error or exception is logged (rate-limited to one per 2 s, last 30 kept). Each entry links to the log seq that triggered it.",
	            null, Tool_ListExceptionScreenshots,
	            readOnly: true, idempotent: false);

	        Add("get_exception_screenshot", "Get an exception screenshot",
	            "PNG of one exception screenshot, as base64. Pass the file name from list_exception_screenshots.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("file", "string", true, "File name, e.g. exc_000012_20261202_134501.png."),
	            },
	            Tool_GetExceptionScreenshot,
	            readOnly: true, idempotent: true, returnsImage: true);

	        Add("get_mode_transitions", "Log of SD / 3D / UV mode switches",
	            "Every DimensionMode change, newest last. Each record has the UI snapshot 'before' (taken when the change fired, before the UI reacts) and 'after' (3 frames later). Snapshots use the same filter as inspect_ui_state.",
	            null, Tool_GetModeTransitions,
	            readOnly: true, idempotent: false);

	        Add("get_runtime_perf", "Frame timing and memory",
	            "Frame time over the last ~600 frames (avg, p95, max, approximate FPS), plus Unity memory counters and the quality/target frame settings.",
	            null, Tool_GetRuntimePerf,
	            readOnly: true, idempotent: false);

	        Add("get_scene_stats", "Loaded scenes and GameObject counts",
	            "Loaded scenes, and total and active GameObject counts overall and per scene. Walks every scene transform, so call it on demand, not in a loop.",
	            null, Tool_GetSceneStats,
	            readOnly: true, idempotent: true);

	        Add("get_event_subscriptions", "Subscriber counts for key events",
	            "Number of subscribers and their method names for a curated list of static events (dimension mode, theme, workflow mode).",
	            null, Tool_GetEventSubscriptions,
	            readOnly: true, idempotent: true);

	        Add("set_dimension_mode", "Switch SD / 3D / UV mode",
	            "Switch the app's dimension mode exactly as the SD / 3D / UV choice button does (same handlers, same theme and status text). Returns the mode after the switch. Switching to the current mode re-runs the switch handlers (status text, theme refresh, change event), so it is not a silent no-op.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("mode", "string", true, "sd | 3d | uv."),
	            },
	            Tool_SetDimensionMode,
	            readOnly: false, idempotent: true, destructive: false);

	        Add("press_ui_button", "Press a UI button by path",
	            "Invoke the onClick of the Button at exactly this hierarchy path (copy paths from inspect_ui_state). Calls onClick directly, so hover and pointer events do not run. Fails if the path is missing or ambiguous, or the object is not an active, interactable Button.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("path", "string", true, "Full hierarchy path, as printed by inspect_ui_state."),
	            },
	            Tool_PressUiButton,
	            readOnly: false, idempotent: false, destructive: true);

	        Add("get_runtime_info", "Build and runtime info",
	            "Product and Unity version, platform, editor or player, data and log paths, graphics device, memory size, frame and scene counts.",
	            null, Tool_GetRuntimeInfo,
	            readOnly: true, idempotent: true);

	        Add("read_log_tail", "Read the end of the Unity log file",
	            "Last N lines of Application.consoleLogPath (Editor.log or Player.log), optionally only lines containing a substring. Reads at most the last 2 MB. Use it for compile errors and history older than get_console_log's buffer.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("lines", "integer", false, "Lines to return, 1..2000. Default 200."),
	                new AgentParamDesc("contains", "string", false, "Case-insensitive substring filter applied before the cap."),
	            },
	            Tool_ReadLogTail,
	            readOnly: true, idempotent: true);

	        Add("get_component_fields", "Read component fields at a path",
	            "Read-only values of the public and [SerializeField] fields of each component on the object at this exact hierarchy path (copy paths from inspect_ui_state). Fields only, no properties, so reading has no side effects. Values longer than 200 characters are truncated; object references show type and name.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("path", "string", true, "Full hierarchy path."),
	                new AgentParamDesc("component", "string", false, "Case-insensitive substring of the component type name. Default: all components."),
	                new AgentParamDesc("max_fields", "integer", false, "Cap across all components, 1..500. Default 150."),
	            },
	            Tool_GetComponentFields,
	            readOnly: true, idempotent: true);

	        Add("wait_frames", "Wait N frames",
	            "Answer after N frames have passed. Use it to let the UI settle between actions (for example after set_dimension_mode or press_ui_button) instead of guessing with sleeps. N is capped at 600.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("frames", "integer", false, "Frames to wait, 1..600. Default 1."),
	            },
	            Tool_WaitFrames,
	            readOnly: true, idempotent: false, timeoutMs: 120000);

	        Add("set_component_field", "Set a component field",
	            "Write one public or [SerializeField] field on a component at a unique hierarchy path. Allowed types: bool, int, float, double, string, enum, Vector2/3/4, Color. Raw field write: it does not run property setters or fire UI callbacks (for example a Slider's onValueChanged). Returns before and after values. In the Editor the change is recorded for Undo.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("path", "string", true, "Full hierarchy path."),
	                new AgentParamDesc("component", "string", true, "Exact component type name, e.g. Slider."),
	                new AgentParamDesc("field", "string", true, "Exact field name."),
	                new AgentParamDesc("value", "string", true, "New value as JSON: number, bool, string, enum name, or [x,y,z] / {r,g,b,a} for vectors and colors."),
	            },
	            Tool_SetComponentField,
	            readOnly: false, idempotent: true, destructive: true);

	        Add("read_texture", "Read a texture as PNG",
	            "Read a texture to PNG, either the texture a UI Image, RawImage, or Renderer shows at a hierarchy path, or a Resources asset by name. Reads the full texture, not a sprite rect, and downscales to max_size. Uses a GPU blit and a synchronous readback, so call it on demand.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("path", "string", false, "Hierarchy path of an object showing the texture."),
	                new AgentParamDesc("resource", "string", false, "Resources path, e.g. Textures/icon. Used when path is empty."),
	                new AgentParamDesc("max_size", "integer", false, "Longest side in pixels, 16..1024. Default 512."),
	            },
	            Tool_ReadTexture,
	            readOnly: true, idempotent: true, returnsImage: true);

	        Add("press_key", "Press keys",
	            "Hold one key or a combination (e.g. 'Escape', 'F2', 'Ctrl+Z', 'Ctrl+Shift+S') on the Input System keyboard for N frames, then release. Keys are Input System Key names; ctrl, shift and alt map to the left modifier.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("keys", "string", true, "Key or '+'-joined combination, up to 4 keys."),
	                new AgentParamDesc("hold_frames", "integer", false, "Frames to hold, 1..60. Default 2."),
	            },
	            Tool_PressKey,
	            readOnly: false, idempotent: false, destructive: true, timeoutMs: 60000);

	        Add("get_compile_status", "Editor compile status",
	            "Editor only. Whether scripts are compiling or the Editor is updating, plus recent compile errors (error CS...) from the console buffer. In a player build it reports available:false. Test Runner results are not wired (see notes in the handler).",
	            null, Tool_GetCompileStatus,
	            readOnly: true, idempotent: true);

	        Add("list_generations", "List stored generations",
	            "How many stored generations exist per kind, plus the GUID of the most recent one. Each generation keeps its camera POV, prompts, result textures and masks.",
	            null, Tool_ListGenerations,
	            readOnly: true, idempotent: true);

	        Add("list_events", "List UI event ids",
	            "Every StaticEvents id currently registered by the running UI, with the parameter types each one expects. This is the raw action surface.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("filter", "string", false, "Case-insensitive substring to narrow the list, e.g. 'Settings:'."),
	            },
	            Tool_ListEvents,
	            readOnly: true, idempotent: true);

	        // The only writing tool here. What it does depends entirely on the id, and
	        // some ids delete work (clearing generations, resetting settings), so it is
	        // flagged destructive so that a client can ask the user before firing it.
	        Add("invoke_event", "Fire a UI event",
	            "Fire a StaticEvents id, the same way the corresponding UI control would. Use list_events to discover ids and their argument types. Reports an error if the id is unknown or the arguments don't match.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("id",   "string", true,  "Event id, e.g. 'Settings:OpenSettingsPanel'."),
	                new AgentParamDesc("args", "array",  false, "Arguments, in order. Omit for a no-argument event."),
	            },
	            Tool_InvokeEvent,
	            readOnly: false, idempotent: false, destructive: true);

	        Add("get_sd_gen_settings", "Read SD Gen Art settings",
	            "Current Stable Diffusion UI: checkpoint, VAE, sampler, scheduler, steps, CFG, seed, resolution, prompts, ControlNet models, can_gen flags.",
	            null, Tool_GetSdGenSettings,
	            readOnly: true, idempotent: true);

	        Add("list_sd_options", "List SD dropdown options",
	            "Available checkpoint / sampler / scheduler / VAE / ControlNet model names from the live UI dropdowns.",
	            null, Tool_ListSdOptions,
	            readOnly: true, idempotent: true);

	        Add("set_sd_gen_settings", "Set SD Gen Art settings",
	            "Update SD UI fields used for Gen Art (checkpoint, VAE, sampler, scheduler, steps, CFG, seed, size, prompts). Optional clear_controlnet_models. Klein checkpoints auto-attach TE+VAE modules on options sync.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("checkpoint", "string", false, "SD checkpoint dropdown name, e.g. flux-2-klein-4b."),
	                new AgentParamDesc("vae", "string", false, "VAE dropdown name (e.g. None or flux2_klein_4b_vae)."),
	                new AgentParamDesc("sampler", "string", false, "Sampler name, e.g. Euler."),
	                new AgentParamDesc("scheduler", "string", false, "Scheduler name, e.g. automatic / simple."),
	                new AgentParamDesc("steps", "number", false, "Sampling steps."),
	                new AgentParamDesc("cfg_scale", "number", false, "CFG scale."),
	                new AgentParamDesc("seed", "number", false, "Seed integer (-1 for random if UI allows)."),
	                new AgentParamDesc("width", "number", false, "Generation width."),
	                new AgentParamDesc("height", "number", false, "Generation height."),
	                new AgentParamDesc("positive_prompt", "string", false, "Replace positive prompt text."),
	                new AgentParamDesc("negative_prompt", "string", false, "Replace negative prompt text."),
	                new AgentParamDesc("clear_controlnet_models", "boolean", false, "If true, set every ControlNet unit model to None."),
	            },
	            Tool_SetSdGenSettings,
	            readOnly: false, idempotent: true, destructive: false);

	        Add("set_controlnet_unit", "Set one ControlNet unit",
	            "Change a ControlNet unit's model, weight, what-to-send, and/or activation by index (0-based). For Klein img2img co-opt: model None, what_to_send Depth (structure) / CustomFile / ContentCam, activated true.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("unit", "number", true, "ControlNet unit index (0-based)."),
	                new AgentParamDesc("model", "string", false, "ControlNet model name, or None to clear."),
	                new AgentParamDesc("weight", "number", false, "Control weight."),
	                new AgentParamDesc("what_to_send", "string", false, "None|Depth|Normals|VertexColors|ContentCam|CustomFile|Cryptomatte. CustomFile does not open a file picker. Cryptomatte routes EXR/C=6 packs, not Forge RGB."),
	                new AgentParamDesc("activated", "boolean", false, "Expand (true) or collapse (false) the unit."),
	            },
	            Tool_SetControlNetUnit,
	            readOnly: false, idempotent: true, destructive: false);

	        Add("generate", "Start Gen Art or Gen BG",
	            "Same as pressing GEN ART / GEN BG. Respects Klein ControlNet bypass and normal depth/normals gates.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("backgrounds", "boolean", false, "If true, Gen BG; else Gen Art. Default false."),
	            },
	            Tool_Generate,
	            readOnly: false, idempotent: false, destructive: true);

	        Add("prepare_flux_klein_test", "Preset Flux.2 Klein Gen Art test",
	            "Convenience: flux-2-klein-4b, Euler, 4 steps, CFG 1.0, 512x512; applies Klein structure layout (all CN models None; unit 0 Depth as ImageStitch structure intent, not img2img init). Does not clear CustomFile bitmaps.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("checkpoint", "string", false, "Override checkpoint name. Default flux-2-klein-4b."),
	                new AgentParamDesc("width", "number", false, "Width. Default 512."),
	                new AgentParamDesc("height", "number", false, "Height. Default 512."),
	                new AgentParamDesc("structure_trace", "boolean", false, "If true, enable dev klein_structure_trace for this session."),
	            },
	            Tool_PrepareFluxKleinTest,
	            readOnly: false, idempotent: true, destructive: false);

	        // Full autonomy: same surface as add-on JSON-RPC (FastPath + UI chrome).
	        Add("list_spz_commands", "List all spz.cmd / spz.ui methods",
	            "Returns the full Addon_SocketServer API catalogue (camera, mesh, workflow, paint, project, export, UI). Use with spz_cmd.",
	            null, Tool_ListSpzCommands,
	            readOnly: true, idempotent: true);

	        Add("spz_cmd", "Call any spz.cmd or spz.ui method",
	            "Dispatches through Addon_SocketServer. ProcessRequestDirect for sync cmds; cryptomatte Arm/Write/List IDs use the sliced pack waiter (same async path as TCP :5555). Pass method (e.g. spz.cmd.set_camera_pos) and params object.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("method", "string", true, "e.g. spz.cmd.select_all_meshes, spz.cmd.cryptomatte_arm, spz.ui.get_theme."),
	                new AgentParamDesc("params", "object", false, "JSON-RPC params object for that method."),
	            },
	            Tool_SpzCmd,
	            readOnly: false, idempotent: false, destructive: true, timeoutMs: 360000);

	        Add("get_generation_status", "Generation / can-gen status",
	            "Whether Gen Art/BG can run, if a generation is in flight, kind, cooldown, Klein bypass flags.",
	            null, Tool_GetGenerationStatus,
	            readOnly: true, idempotent: true);

	        Add("stop_generation", "Interrupt current generation",
	            "Same as pressing Stop / cancel on Gen Art.",
	            null, Tool_StopGeneration,
	            readOnly: false, idempotent: true, destructive: true);

	        Add("focus_camera", "Focus view camera on selection",
	            "F-key equivalent: frame selected meshes in a view camera.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("camera_index", "number", false, "View camera index. Default: current view camera."),
	            },
	            Tool_FocusCamera,
	            readOnly: false, idempotent: true, destructive: false);

	        Add("show_status", "Show viewport status text",
	            "HUD message in the main viewport (agent feedback).",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("text", "string", true, "Message to show."),
	                new AgentParamDesc("duration", "number", false, "Seconds visible. Default 3."),
	            },
	            Tool_ShowStatus,
	            readOnly: false, idempotent: true, destructive: false);

	        Add("get_cryptomatte_pipeline", "Cryptomatte test checklist",
	            "Read-only: mesh, multi-view cameras, ControlNet Cryptomatte tap, EXR dump on disk, clown preview, Forge alwayson (not Comfy upload), can-gen. Use this to see what is missing before Gen Art.",
	            null, Tool_GetCryptomattePipeline,
	            readOnly: true, idempotent: true);

	        Add("prepare_cryptomatte_pipeline", "Set Cryptomatte controller + optional Arm/Write",
	            "Sets one ControlNet unit to Cryptomatte (activated). Optional Arm Capture / Write EXR / clown preview via the async pack waiter (not ProcessRequestDirect). Returns the same checklist as get_cryptomatte_pipeline plus applied steps. Cardinal/multi-view: enable N view cameras first.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("unit", "number", false, "ControlNet unit index. Default 0."),
	                new AgentParamDesc("weight", "number", false, "Control weight."),
	                new AgentParamDesc("model", "string", false, "ControlNet dropdown name if you must pick a slot model (crypto folder is PlayerPrefs SpzCryptoFluxModelPath when Union is selected)."),
	                new AgentParamDesc("setup_controller", "boolean", false, "Set what_to_send=Cryptomatte and activated. Default true."),
	                new AgentParamDesc("arm", "boolean", false, "Run spz.cmd.cryptomatte_arm (sliced depth pack). Default false."),
	                new AgentParamDesc("write", "boolean", false, "Run spz.cmd.cryptomatte_write after arm (or alone if EXRs can write from live mattes). Default false."),
	                new AgentParamDesc("preview", "boolean", false, "Refresh clown preview (per-camera PNG, including from EXR dump). Default false."),
	                new AgentParamDesc("save_npy", "boolean", false, "When write is true, save C=6 npy. Default true."),
	            },
	            Tool_PrepareCryptomattePipeline,
	            readOnly: false, idempotent: false, destructive: false, timeoutMs: 360000);

	        // ---- Paint control (brush / layers / palette / stroke). Escape hatch remains spz_cmd. ----
	        Add("get_brush_settings", "Read brush settings",
	            "Current brush size/spacing/angle/roundness/opacity, stamp index+name, color, tool mode, symmetry, depth limit, workflow mode.",
	            null, Tool_GetBrushSettings,
	            readOnly: true, idempotent: true);

	        Add("list_brushes", "List brush alphas",
	            "Catalogue of loaded brush stamps (built-in + ABR/custom) with index and name. Use set_brush stamp_index or stamp_name to select.",
	            null, Tool_ListBrushes,
	            readOnly: true, idempotent: true);

	        Add("set_brush", "Set brush settings / select stamp",
	            "Update brush scalars and/or select stamp by index or name; optional color (r,g,b,a), tool_mode (0=Paint,1=Smudge,2=Erase), symmetry_x, tip_follows_stroke, scatter_mode, depth_limit.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("size01", "number", false, "Brush size 0..1."),
	                new AgentParamDesc("spacing01", "number", false, "Stamp spacing 0..1."),
	                new AgentParamDesc("angle_deg", "number", false, "Tip angle in degrees."),
	                new AgentParamDesc("roundness01", "number", false, "Tip roundness 0..1."),
	                new AgentParamDesc("opacity01", "number", false, "Brush opacity 0..1."),
	                new AgentParamDesc("stamp_index", "number", false, "Brush alpha index from list_brushes."),
	                new AgentParamDesc("stamp_name", "string", false, "Brush alpha name (exact, then case-insensitive, then substring)."),
	                new AgentParamDesc("r", "number", false, "Brush color red 0..1."),
	                new AgentParamDesc("g", "number", false, "Brush color green 0..1."),
	                new AgentParamDesc("b", "number", false, "Brush color blue 0..1."),
	                new AgentParamDesc("a", "number", false, "Brush color alpha 0..1. Default 1."),
	                new AgentParamDesc("tool_mode", "number", false, "0=Paint, 1=Smudge, 2=Erase."),
	                new AgentParamDesc("symmetry_x", "boolean", false, "Toggle X paint symmetry."),
	                new AgentParamDesc("tip_follows_stroke", "boolean", false, "Rotate tip along stroke."),
	                new AgentParamDesc("scatter_mode", "number", false, "0..2 scatter mode."),
	                new AgentParamDesc("depth_limit", "number", false, "Depth-limit slider 0..1."),
	            },
	            Tool_SetBrush,
	            readOnly: false, idempotent: true, destructive: false);

	        Add("get_paint_layers", "Read paint layer stack",
	            "Inpaint layer stack: active_index and layers[{index,name,visible,opacity}].",
	            null, Tool_GetPaintLayers,
	            readOnly: true, idempotent: true);

	        Add("manage_paint_layer", "Add/remove/reorder/edit paint layer",
	            "action: set_active | set_visible | set_opacity | set_name | add | remove | move. Requires index for most actions; name for add/set_name; visible/opacity/from/to as needed.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("action", "string", true, "set_active|set_visible|set_opacity|set_name|add|remove|move."),
	                new AgentParamDesc("index", "number", false, "Layer index."),
	                new AgentParamDesc("name", "string", false, "Layer name (add / set_name)."),
	                new AgentParamDesc("visible", "boolean", false, "For set_visible."),
	                new AgentParamDesc("opacity", "number", false, "For set_opacity (0..1)."),
	                new AgentParamDesc("from", "number", false, "For move: source index."),
	                new AgentParamDesc("to", "number", false, "For move: destination index."),
	            },
	            Tool_ManagePaintLayer,
	            readOnly: false, idempotent: false, destructive: true);

	        Add("get_palette", "Read current palette swatches",
	            "Current in-memory palette name + swatches[{index,r,g,b,a}].",
	            null, Tool_GetPalette,
	            readOnly: true, idempotent: true);

	        Add("list_palettes", "List palette files",
	            "ACO/ASE/GPL files in the user Palettes folder (path + name).",
	            null, Tool_ListPalettes,
	            readOnly: true, idempotent: true);

	        Add("load_palette", "Load a palette file",
	            "Replace the current palette from a path or filename under the Palettes folder.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("path", "string", false, "Absolute path or filename in Palettes folder."),
	                new AgentParamDesc("name", "string", false, "Alias for path/filename."),
	            },
	            Tool_LoadPalette,
	            readOnly: false, idempotent: true, destructive: false);

	        Add("set_swatch", "Edit / add / remove / apply palette swatch",
	            "action: set | add | remove | apply. set/add need r,g,b[,a]; set/remove/apply need index. apply copies the swatch into the brush color.",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("action", "string", true, "set|add|remove|apply."),
	                new AgentParamDesc("index", "number", false, "Swatch index."),
	                new AgentParamDesc("r", "number", false, "Red 0..1."),
	                new AgentParamDesc("g", "number", false, "Green 0..1."),
	                new AgentParamDesc("b", "number", false, "Blue 0..1."),
	                new AgentParamDesc("a", "number", false, "Alpha 0..1. Default 1."),
	            },
	            Tool_SetSwatch,
	            readOnly: false, idempotent: false, destructive: false);

	        Add("paint_stroke", "Paint a viewport stroke",
	            "Synthetic brush stroke as a viewport-normalized polyline ((0,0) bottom-left → (1,1) top-right). Uses the active MaskPainter for the current workflow unless painter is set (inpaint|background|projections).",
	            new List<AgentParamDesc>{
	                new AgentParamDesc("points", "array", true, "Polyline of {x,y} or [x,y] in viewport 01."),
	                new AgentParamDesc("painter", "string", false, "inpaint|background|projections. Default: resolve from workflow mode."),
	            },
	            Tool_PaintStroke,
	            readOnly: false, idempotent: false, destructive: true);
	    }


	    static void Add(string name, string title, string description, List<AgentParamDesc> prms,
	                    AgentToolHandler handler,
	                    bool readOnly = false, bool idempotent = false,
	                    bool destructive = false, bool returnsImage = false, int timeoutMs = 0){
	        var desc = new AgentToolDesc{
	            name = name,
	            title = title,
	            description = description,
	            returnsImage = returnsImage,
	            readOnly = readOnly,
	            destructive = destructive,
	            idempotent = idempotent,
	            timeoutMs = timeoutMs,
	            prms = prms ?? new List<AgentParamDesc>()
	        };
	        _tools[name] = new AgentTool(desc, handler);
	    }


	    // ---------------- tools ----------------

	    static void Tool_Describe(JObject prms, Action<object> ok, Action<string> fail){
	        var catalogue = new List<AgentToolDesc>();
	        foreach (var kv in _tools){ catalogue.Add(kv.Value.desc); }
	        catalogue.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

	        ok(new Dictionary<string, object>{
	            { "protocol_version", SPZ_Agent_Protocol.PROTOCOL_VERSION },
	            { "app",              SPZ_Agent_Protocol.APP_NAME },
	            { "app_version",      SP_Version.currVersion },
	            { "tools",            catalogue },
	        });
	    }


	    static void Tool_GetAppState(JObject prms, Action<object> ok, Action<string> fail){
	        var state = new Dictionary<string, object>{
	            { "app_version", SP_Version.currVersion },
	            { "sd_connected",  Connection_MGR.is_sd_connected },
	            { "gen3d_connected", Connection_MGR.is_3d_connected },
	            { "sd_url",    Connection_MGR.A1111_IP_AND_PORT },
	            { "gen3d_url", Connection_MGR.GEN3D_URL },
	        };

	        var models = ModelsHandler_3D.instance;
	        if (models == null){
	            state["model_loaded"] = false;
	            state["note"] = "ModelsHandler_3D not ready yet (scenes still loading).";
	        }else{
	            state["model_loaded"]   = models.hasModelRootGO;
	            state["model_name"]     = models.currModelRootGO_name();
	            state["is_importing"]   = models._isImportingModel;
	            state["mesh_count"]     = models.meshes?.Count ?? 0;
	            state["selected_count"] = models.selectedMeshes?.Count ?? 0;
	            state["udim_count"]     = models._allKnownUdims?.Count ?? 0;
	        }

	        var hub = StableDiffusion_Hub.instance;
	        state["is_generating"] = hub != null && hub._generating;

	        try {
	            var sd = CollectSdGenSettings();
	            if (sd != null){
	                foreach (var kv in sd){ state[kv.Key] = kv.Value; }
	            }
	        } catch { /* SD panel may still be loading */ }

	        ok(state);
	    }


	    // Screenshot_MGR calls StopAllCoroutines() when it starts a capture, so a second
	    // request would silently kill the first one's callback and leave that command
	    // hanging until it times out. Serialise here instead.
	    static bool _screenshotInFlight = false;
	    static int _screenshotFlightGen = 0;

	    static void Tool_Screenshot(JObject prms, Action<object> ok, Action<string> fail){
	        var mgr = Screenshot_MGR.instance;
	        if (mgr == null){ fail("Screenshot_MGR is not ready yet (scenes still loading)."); return; }
	        if (_screenshotInFlight){ fail("A screenshot is already in progress; retry shortly."); return; }

	        float minX = Mathf.Clamp01(ReadFloat(prms, "min_x", 0f));
	        float minY = Mathf.Clamp01(ReadFloat(prms, "min_y", 0f));
	        float maxX = Mathf.Clamp01(ReadFloat(prms, "max_x", 1f));
	        float maxY = Mathf.Clamp01(ReadFloat(prms, "max_y", 1f));
	        if (maxX <= minX || maxY <= minY){ fail("Empty region: max_x/max_y must be greater than min_x/min_y."); return; }

	        int flight = ++_screenshotFlightGen;
	        _screenshotInFlight = true;
	        bool answered = false;
	        void FinishFlight() {
	            if (flight != _screenshotFlightGen) return;
	            _screenshotInFlight = false;
	        }
	        try{
	            mgr.ScreenshotViewport_viaScript(new Vector2(minX, minY), new Vector2(maxX, maxY),
	                (min, max, tex) => {
	                    if (answered) {
	                        if (tex != null) UnityEngine.Object.Destroy(tex);
	                        return;
	                    }
	                    answered = true;
	                    FinishFlight();
	                    if (tex == null){ fail("Capture returned no texture."); return; }
	                    try{
	                        byte[] png = tex.EncodeToPNG();
	                        if (png == null){ fail("Could not encode the capture to PNG."); return; }
	                        ok(new Dictionary<string, object>{
	                            { "image_png_base64", Convert.ToBase64String(png) },
	                            { "width",  tex.width },
	                            { "height", tex.height },
	                        });
	                    }catch (Exception ex){
	                        fail($"{ex.GetType().Name} while encoding the capture: {ex.Message}");
	                    }finally{
	                        // The callback owns this texture ("plzDeleteLater").
	                        UnityEngine.Object.Destroy(tex);
	                    }
	                });
	            var host = Coroutines_MGR.instance;
	            if (host != null)
	                host.StartCoroutine(ScreenshotWatchdog_crtn(flight, () => {
	                    if (answered) return;
	                    answered = true;
	                    FinishFlight();
	                    fail("Screenshot timed out (capture callback never fired).");
	                }));
	        }catch (Exception ex){
	            answered = true;
	            FinishFlight();
	            fail($"{ex.GetType().Name}: {ex.Message}");
	        }
	    }


	    static IEnumerator ScreenshotWatchdog_crtn(int flight, Action onTimeout){
	        const float timeoutSec = 15f;
	        float elapsed = 0f;
	        while (elapsed < timeoutSec){
	            if (flight != _screenshotFlightGen || !_screenshotInFlight)
	                yield break;
	            elapsed += Time.unscaledDeltaTime;
	            yield return null;
	        }
	        onTimeout?.Invoke();
	    }


	static void Tool_InspectUiState(JObject prms, Action<object> ok, Action<string> fail){
	        string filter = prms?.Value<string>("name_contains");
	        if (string.IsNullOrEmpty(filter)) filter = "Workflow_Ribbon,BrushRibbon,Direction";
	        var needles = new List<string>();
	        foreach (var part in filter.Split(',')) {
	            string p = part.Trim();
	            if (p.Length > 0) needles.Add(p);
	        }
	        int maxNodes = prms?.Value<int?>("max_nodes") ?? 200;

	        var matches = new List<Dictionary<string, object>>();
	        int totalMatches = 0;
	        var rightVisible = new List<Dictionary<string, object>>();

	        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
	            if (t == null || !t.gameObject.scene.IsValid()) continue;
	            string path = PathOfTransform(t);

	            bool named = false;
	            foreach (var n in needles) {
	                if (path.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) { named = true; break; }
	            }
	            if (named) {
	                totalMatches++;
	                if (matches.Count < maxNodes) {
	                    var d = new Dictionary<string, object>{
	                        { "path", path },
	                        { "active_self", t.gameObject.activeSelf },
	                        { "active_in_hierarchy", t.gameObject.activeInHierarchy },
	                    };
	                    var cg = t.GetComponent<CanvasGroup>();
	                    if (cg != null) {
	                        d["canvas_group_alpha"] = cg.alpha;
	                        d["canvas_group_interactable"] = cg.interactable;
	                        d["canvas_group_blocks_raycasts"] = cg.blocksRaycasts;
	                    }
	                    if (t is RectTransform rt) {
	                        d["size"] = new Dictionary<string, object>{ { "w", rt.rect.width }, { "h", rt.rect.height } };
	                    }
	                    matches.Add(d);
	                }
	            }

	            // Visible CanvasGroups in the right-hand column: the overlap candidates.
	            var group = t.GetComponent<CanvasGroup>();
	            if (group != null && t.gameObject.activeInHierarchy && group.alpha > 0.01f
	                && path.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0
	                && rightVisible.Count < maxNodes) {
	                rightVisible.Add(new Dictionary<string, object>{
	                    { "path", path },
	                    { "alpha", group.alpha },
	                    { "blocks_raycasts", group.blocksRaycasts },
	                });
	            }
	        }

	        var dimMode = DimensionMode_MGR.instance != null
	            ? DimensionMode_MGR.instance._dimensionMode.ToString()
	            : "DimensionMode_MGR not ready";

	        ok(new Dictionary<string, object>{
	            { "dimension_mode", dimMode },
	            { "workflow_ribbon_ready", WorkflowRibbon_UI.instance != null },
	            { "name_filters", needles },
	            { "matched_total", totalMatches },
	            { "matched", matches },
	            { "visible_right_column_canvas_groups", rightVisible },
	        });
	    }

	    // Names may contain '/' or '%'. Escape them so one path string maps to exactly one object.
	static string EscapeSegment(string s){ return (s ?? "").Replace("%", "%25").Replace("/", "%2F"); }

    static string PathOfTransform(Transform t){
	        var sb = new System.Text.StringBuilder(EscapeSegment(t.name));
	        for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, EscapeSegment(p.name) + "/");
	        return sb.ToString();
	    }

	// ---------------- diagnostics (read-only) ----------------
	// Log and screenshot buffers are written from Unity's log thread, so they sit behind _logLock.
	// Everything else runs on the main thread.

	const string DefaultUiFilter = "Workflow_Ribbon,BrushRibbon,Direction";
	const int LOG_CAP = 1000;
	const int SHOT_CAP = 30;
	const int TRANSITION_CAP = 50;
	const int FRAME_CAP = 600;
	const float SHOT_MIN_INTERVAL_S = 2f;
	const int MAX_LOG_MSG = 2000;
	const int MAX_LOG_STACK = 1500;

	sealed class DiagLogEntry {
		public long seq;
		public long utcTicks;
		public string type;
		public string message;
		public string stack;
	}

	static readonly object _logLock = new object();
	static readonly List<DiagLogEntry> _logs = new List<DiagLogEntry>();
	static long _logSeq = 0;
	static long _pendingShotSeq = 0;           // non-zero: a screenshot is wanted for this log seq
	static float _lastShotRealtime = -999f;    // main thread only, guarded by _logLock anyway
	static readonly List<Dictionary<string, object>> _shots = new List<Dictionary<string, object>>();

	static readonly List<Dictionary<string, object>> _transitions = new List<Dictionary<string, object>>();
	static long _transitionSeq = 0;
	static DimensionMode? _lastMode = null;

	static readonly float[] _frameMs = new float[FRAME_CAP];
	static int _frameWrite = 0;
	static int _frameFilled = 0;

	static bool _logHookRegistered = false;


	// Runs after each scene load. Re-subscribes idempotently (-= then +=).
	// Startup cleanup: the in-memory _shots list is cleared on play entry, so screenshots from earlier sessions
	// would otherwise pile up on disk with no cap. Keep the newest SHOT_CAP exc_*.png files and delete the rest.
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	static void PruneDiagScreenshotsOnPlayEntry(){
	    try{
	        string dir = ScreenshotFolder();
	        if (!Directory.Exists(dir)) return;
	        var files = new List<FileInfo>(new DirectoryInfo(dir).GetFiles("exc_*.png"));
	        files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
	        for (int i = SHOT_CAP; i < files.Count; i++){
	            try{ files[i].Delete(); } catch (Exception){ /* locked or already gone: skip */ }
	        }
	    }catch (Exception){
	        // Cleanup is best-effort; a failure here must not block startup.
	    }
	}

	// Runs on every play-mode entry, including with domain reload off, where static state would otherwise carry over.
	// _logSeq and _transitionSeq are not reset, so since_seq cursors held by agents stay monotonic.
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	static void ResetDiagStateOnPlayEntry(){
	    lock (_logLock){
	        _logs.Clear();
	        _pendingShotSeq = 0;
	        _shots.Clear();
	    }
	    _lastShotRealtime = -999f;
	    _transitions.Clear();
	    _lastMode = null;
	    _keyPressInFlight = false;
	    _frameWrite = 0;
	    _frameFilled = 0;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	static void DiagBoot(){
	    Application.logMessageReceivedThreaded -= OnUnityLog;
	    Application.logMessageReceivedThreaded += OnUnityLog;
	    _logHookRegistered = true;

	    DimensionMode_MGR._Act_OnDimensionChanged -= OnDimensionChangedDiag;
	    DimensionMode_MGR._Act_OnDimensionChanged += OnDimensionChangedDiag;
	    if (DimensionMode_MGR.instance != null) _lastMode = DimensionMode_MGR.instance._dimensionMode;

	    SPZ_Agent_DiagHost.Ensure();
	}

	// May run on any thread. Must not log (that would recurse).
	static void OnUnityLog(string condition, string stackTrace, LogType type){
	    var e = new DiagLogEntry{
	        utcTicks = DateTime.UtcNow.Ticks,
	        type = type.ToString(),
	        message = Trunc(condition, MAX_LOG_MSG),
	        stack = Trunc(stackTrace, MAX_LOG_STACK),
	    };
	    lock (_logLock){
	        e.seq = ++_logSeq;
	        _logs.Add(e);
	        if (_logs.Count > LOG_CAP) _logs.RemoveRange(0, _logs.Count - LOG_CAP);
	        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
	            _pendingShotSeq = e.seq;
	    }
	}

	static string Trunc(string s, int max){
	    if (string.IsNullOrEmpty(s)) return "";
	    return s.Length <= max ? s : s.Substring(0, max) + "...[truncated]";
	}

	// Main thread, once per frame, from SPZ_Agent_DiagHost.Update.
	internal static void DiagFrameTick(){
	    _frameMs[_frameWrite] = Time.unscaledDeltaTime * 1000f;
	    _frameWrite = (_frameWrite + 1) % FRAME_CAP;
	    if (_frameFilled < FRAME_CAP) _frameFilled++;

	    long seq = 0;
	    lock (_logLock){
	        float now = Time.realtimeSinceStartup;
	        if (_pendingShotSeq > 0 && now - _lastShotRealtime >= SHOT_MIN_INTERVAL_S){
	            seq = _pendingShotSeq;
	            _pendingShotSeq = 0;
	            _lastShotRealtime = now;
	        }
	    }
	    if (seq > 0){
	        var host = SPZ_Agent_DiagHost.instance;
	        if (host != null) host.StartCoroutine(ShotAtEndOfFrame(seq));
	    }
	}

	static string ScreenshotFolder(){
	    return Path.Combine(Application.persistentDataPath, "spz_diagnostics", "exception_screens");
	}

	// ScreenCapture must run at end of frame, so the shot waits for WaitForEndOfFrame.
	static IEnumerator ShotAtEndOfFrame(long seq){
	    yield return new WaitForEndOfFrame();
	    string dir = ScreenshotFolder();
	    string name = $"exc_{seq:D6}_{DateTime.Now:yyyyMMdd_HHmmss}.png";
	    bool captured = false;
	    try{
	        Directory.CreateDirectory(dir);
	        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
	        captured = true;
	    }catch (Exception){
	        // Swallowed on purpose: logging here would retrigger the screenshot.
	    }
	    if (!captured) yield break;
	    lock (_logLock){
	        _shots.Add(new Dictionary<string, object>{
	            { "file", name },
	            { "log_seq", seq },
	            { "frame", Time.frameCount },
	            { "utc", DateTime.UtcNow.ToString("o") },
	        });
	        while (_shots.Count > SHOT_CAP){
	            string old = _shots[0]["file"] as string;
	            _shots.RemoveAt(0);
	            try{ File.Delete(Path.Combine(dir, old)); } catch (Exception){ }
	        }
	    }
	}

	// Log text can carry credentials (tokens, API keys, Authorization headers). Redact the value,
	// keep the label so the line stays useful for debugging. Applied to output only, never to stored entries.
	static readonly System.Text.RegularExpressions.Regex _secretPattern = new System.Text.RegularExpressions.Regex(
	    @"(?i)((?:bearer|api[_-]?key|access[_-]?token|refresh[_-]?token|token|secret|password|passwd|authorization)(?:\s*[:=]\s*|\s+))[^\s,;""'}\]]+");

	static string Redact(string s){
	    if (string.IsNullOrEmpty(s)) return s;
	    return _secretPattern.Replace(s, m => m.Groups[1].Value + "<redacted>");
	}

	static bool PassesLevel(string type, string minLevel){
	    switch (minLevel){
	        case "warning": return type != "Log";
	        case "error":   return type == "Error" || type == "Exception" || type == "Assert";
	        default:        return true;
	    }
	}

	static void Tool_GetConsoleLog(JObject prms, Action<object> ok, Action<string> fail){
	    long since = prms?.Value<long?>("since_seq") ?? 0;
	    int max = Mathf.Clamp(prms?.Value<int?>("max_entries") ?? 100, 1, 500);
	    string minLevel = (prms?.Value<string>("min_level") ?? "all").ToLowerInvariant();

	    var outList = new List<Dictionary<string, object>>();
	    long latest, oldest, nextSince;
	    bool more = false;
	    lock (_logLock){
	        latest = _logSeq;
	        oldest = _logs.Count > 0 ? _logs[0].seq : 0;
	        nextSince = latest;
	        foreach (var e in _logs){
	            if (e.seq <= since) continue;
	            if (!PassesLevel(e.type, minLevel)) continue;
	            if (outList.Count >= max){ more = true; break; }
	            var d = new Dictionary<string, object>{
	                { "seq", e.seq },
	                { "utc", new DateTime(e.utcTicks, DateTimeKind.Utc).ToString("o") },
	                { "type", e.type },
	                { "message", Redact(e.message) },
	            };
	            if (e.type != "Log") d["stack"] = Redact(e.stack);
	            outList.Add(d);
	            nextSince = e.seq;
	        }
	    }
	    // Only page forward when there is more to read; otherwise jump to the latest seq.
	    if (!more) nextSince = latest;

	    ok(new Dictionary<string, object>{
	        { "log_hook_registered", _logHookRegistered },
	        { "last_seq", latest },
	        { "oldest_buffered_seq", oldest },
	        { "gap", since > 0 && oldest > since + 1 },
	        { "next_since_seq", nextSince },
	        { "entries", outList },
	    });
	}

	static void Tool_ListExceptionScreenshots(JObject prms, Action<object> ok, Action<string> fail){
	    var copy = new List<Dictionary<string, object>>();
	    lock (_logLock){ foreach (var s in _shots) copy.Add(s); }
	    ok(new Dictionary<string, object>{
	        { "folder", ScreenshotFolder() },
	        { "count", copy.Count },
	        { "shots", copy },
	    });
	}

	static void Tool_GetExceptionScreenshot(JObject prms, Action<object> ok, Action<string> fail){
	    string file = prms?.Value<string>("file");
	    // Only a bare file name inside our folder is allowed, so no path traversal.
	    if (string.IsNullOrEmpty(file) || file != Path.GetFileName(file) || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)){
	        fail("file must be a bare .png file name from list_exception_screenshots."); return;
	    }
	    string path = Path.Combine(ScreenshotFolder(), file);
	    if (!File.Exists(path)){ fail("No such screenshot: " + file); return; }
	    byte[] bytes;
	    try{ bytes = File.ReadAllBytes(path); }
	    catch (Exception ex){ fail($"{ex.GetType().Name} reading screenshot: {ex.Message}"); return; }
	    ok(new Dictionary<string, object>{
	        { "image_png_base64", Convert.ToBase64String(bytes) },
	    });
	}

	// Main thread. Subscribed in DiagBoot. Must never throw: this runs inside
	// DimensionMode_MGR._Act_OnDimensionChanged, and an exception would skip the remaining
	// subscribers and PurgeStaleLockers.
	static void OnDimensionChangedDiag(DimensionMode mode){
	    try{
	        var rec = new Dictionary<string, object>{
	            { "seq", ++_transitionSeq },
	            { "utc", DateTime.UtcNow.ToString("o") },
	            { "frame", Time.frameCount },
	            { "from", _lastMode.HasValue ? _lastMode.Value.ToString() : "unknown" },
	            { "to", mode.ToString() },
	            { "before", BuildUiSnapshot(DefaultUiFilter, 80) },
	            { "after", null },
	            { "after_frame", null },
	        };
	        _lastMode = mode;
	        _transitions.Add(rec);
	        while (_transitions.Count > TRANSITION_CAP) _transitions.RemoveAt(0);

	        var host = SPZ_Agent_DiagHost.instance;
	        if (host != null) host.StartCoroutine(FillTransitionAfter(rec));
	        else rec["after"] = "diagnostics host missing";
	    }catch (Exception ex){
	        Debug.LogWarning("[SPZ_Agent_Tools] mode-transition diagnostic failed: " + ex.GetType().Name + ": " + ex.Message);
	    }
	}

	static IEnumerator FillTransitionAfter(Dictionary<string, object> rec){
	    for (int i = 0; i < 3; i++) yield return null;
	    try{
	        rec["after"] = BuildUiSnapshot(DefaultUiFilter, 80);
	        rec["after_frame"] = Time.frameCount;
	    }catch (Exception ex){
	        rec["after"] = new Dictionary<string, object>{ { "error", ex.GetType().Name + ": " + ex.Message } };
	        Debug.LogWarning("[SPZ_Agent_Tools] mode-transition after-snapshot failed: " + ex.GetType().Name + ": " + ex.Message);
	    }
	}

	// Reuses inspect_ui_state so the snapshot logic lives in one place.
	static Dictionary<string, object> BuildUiSnapshot(string filter, int maxNodes){
    Dictionary<string, object> result = null;
    string err = null;
    // This runs inside the DimensionMode_MGR event invoke. An exception here would skip the other
    // subscribers and PurgeStaleLockers, so a diagnostic must never escape it.
    try{
        Tool_InspectUiState(
            new JObject{ ["name_contains"] = filter, ["max_nodes"] = maxNodes },
            o => result = o as Dictionary<string, object>,
            e => err = e);
    }catch (Exception ex){
        err = ex.GetType().Name + ": " + ex.Message;
        Debug.LogWarning("[SPZ_Agent_Tools] UI snapshot failed: " + err);
    }
    return result ?? new Dictionary<string, object>{ { "error", err ?? "inspect_ui_state produced no result" } };
	}

	static void Tool_GetModeTransitions(JObject prms, Action<object> ok, Action<string> fail){
	    // Copy on the main thread: 'after' is filled in later by a coroutine, and the
	    // bridge serializes the reply on its own thread. Shared live dicts would race.
	    var copy = new List<Dictionary<string, object>>(_transitions.Count);
	    foreach (var rec in _transitions) copy.Add(new Dictionary<string, object>(rec));
	    ok(new Dictionary<string, object>{
	        { "count", copy.Count },
	        { "transitions", copy },
	    });
	}

	static void Tool_GetRuntimePerf(JObject prms, Action<object> ok, Action<string> fail){
	    int n = _frameFilled;
	    var samples = new float[n];
	    for (int i = 0; i < n; i++){
	        int idx = (_frameWrite - 1 - i + FRAME_CAP) % FRAME_CAP;
	        samples[i] = _frameMs[idx];
	    }
	    double avg = 0, max = 0, p95 = 0;
	    if (n > 0){
	        var sorted = (float[])samples.Clone();
	        Array.Sort(sorted);
	        foreach (var s in samples){ avg += s; if (s > max) max = s; }
	        avg /= n;
	        p95 = sorted[Mathf.Clamp((int)(0.95 * (n - 1)), 0, n - 1)];
	    }

	    ok(new Dictionary<string, object>{
	        { "frames_sampled", n },
	        { "avg_ms", Math.Round(avg, 2) },
	        { "p95_ms", Math.Round(p95, 2) },
	        { "max_ms", Math.Round(max, 2) },
	        { "approx_fps", avg > 0 ? Math.Round(1000.0 / avg, 1) : 0.0 },
	        { "memory", new Dictionary<string, object>{
	            { "total_allocated_bytes", UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() },
	            { "total_reserved_bytes",  UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() },
	            { "mono_used_bytes",       UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() },
	            { "mono_heap_bytes",       UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() },
	            { "gc_managed_bytes",      GC.GetTotalMemory(false) },
	        }},
	        { "frame_count", Time.frameCount },
	        { "target_frame_rate", Application.targetFrameRate },
	        { "vsync_count", QualitySettings.vSyncCount },
	        { "graphics_device", SystemInfo.graphicsDeviceName },
	    });
	}

	static void Tool_GetSceneStats(JObject prms, Action<object> ok, Action<string> fail){
	    var scenes = new List<Dictionary<string, object>>();
	    for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++){
	        var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
	        scenes.Add(new Dictionary<string, object>{
	            { "name", s.name },
	            { "is_loaded", s.isLoaded },
	            { "root_count", s.rootCount },
	        });
	    }

	    int total = 0, active = 0;
	    var perScene = new Dictionary<string, int>();
	    foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)){
	        if (t == null || !t.gameObject.scene.IsValid()) continue;
	        total++;
	        if (t.gameObject.activeInHierarchy) active++;
	        string sn = t.gameObject.scene.name ?? "";
	        perScene.TryGetValue(sn, out int c);
	        perScene[sn] = c + 1;
	    }

	    ok(new Dictionary<string, object>{
	        { "scenes", scenes },
	        { "gameobjects_total", total },
	        { "gameobjects_active", active },
	        { "gameobjects_per_scene", perScene },
	    });
	}

	static void Tool_GetEventSubscriptions(JObject prms, Action<object> ok, Action<string> fail){
	    var list = new List<Dictionary<string, object>>();
	    AddDelegateInfo(list, "DimensionMode_MGR._Act_OnDimensionChanged", typeof(DimensionMode_MGR), "_Act_OnDimensionChanged");
	    AddDelegateInfo(list, "SpzUiThemeOps.ThemeChanged", typeof(SpzUiThemeOps), "ThemeChanged");
	    AddDelegateInfo(list, "WorkflowRibbon_UI._Act_OnModeChanged", typeof(WorkflowRibbon_UI), "_Act_OnModeChanged");
	    ok(new Dictionary<string, object>{
	        { "log_hook_registered", _logHookRegistered },
	        { "events", list },
	    });
	}

	static void AddDelegateInfo(List<Dictionary<string, object>> list, string label, Type owner, string member){
	    var info = new Dictionary<string, object>{ { "event", label } };
	    try{
	        const BindingFlags F = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
	        var prop = owner.GetProperty(member, F);
	        var field = prop == null ? owner.GetField(member, F) : null;
	        if (prop == null && field == null){
	            info["found"] = false;
	            list.Add(info);
	            return;
	        }
	        info["found"] = true;
	        // Events and auto-properties both resolve to a delegate value here.
	        var del = (prop != null ? prop.GetValue(null) : field.GetValue(null)) as Delegate;
	        var targets = new List<string>();
	        int count = 0;
	        if (del != null){
	            foreach (var h in del.GetInvocationList()){
	                count++;
	                if (targets.Count < 20)
	                    targets.Add((h.Method.DeclaringType != null ? h.Method.DeclaringType.Name : "?") + "." + h.Method.Name);
	            }
	        }
	        info["subscriber_count"] = count;
	        info["subscribers"] = targets;
	    }catch (Exception ex){
	        info["error"] = ex.GetType().Name + ": " + ex.Message;
	    }
	    list.Add(info);
	}


	static void Tool_SetDimensionMode(JObject prms, Action<object> ok, Action<string> fail){
	    string raw = (prms?.Value<string>("mode") ?? "").Trim().ToLowerInvariant();
	    DimensionMode target;
	    switch (raw){
	        case "sd":  case "dim_sd":                    target = DimensionMode.dim_sd; break;
	        case "3d":  case "gen3d": case "dim_gen_3d":  target = DimensionMode.dim_gen_3d; break;
	        case "uv":  case "dim_uv":                    target = DimensionMode.dim_uv; break;
	        default: fail("mode must be sd, 3d, or uv."); return;
	    }
	    var mgr = DimensionMode_MGR.instance;
	    if (mgr == null){ fail("DimensionMode_MGR is not ready yet (scenes still loading)."); return; }
	    bool accepted;
	    try{
	        accepted = mgr.RequestModeFromAgent(target);
	    }catch (Exception ex){
	        fail($"{ex.GetType().Name} while switching mode: {ex.Message}"); return;
	    }
	    if (!accepted){ fail("That mode is not available right now: its button is missing, inactive, not interactable, or a click lock is active."); return; }
	    ok(new Dictionary<string, object>{
	        { "requested", target.ToString() },
	        { "dimension_mode", mgr._dimensionMode.ToString() },
	    });
	}

	static void Tool_PressUiButton(JObject prms, Action<object> ok, Action<string> fail){
	    string path = prms?.Value<string>("path");
	    if (string.IsNullOrEmpty(path)){ fail("path is required."); return; }

	    Transform found = null;
	    int hits = 0;
	    foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)){
	        if (t == null || !t.gameObject.scene.IsValid()) continue;
	        if (PathOfTransform(t) != path) continue;
	        hits++;
	        found = t;
	    }
	    if (hits == 0){ fail("No object at that path. Copy the path from inspect_ui_state."); return; }
	    if (hits > 1){ fail($"{hits} objects share that path, so the call is ambiguous."); return; }

	    var button = found.GetComponent<Button>();
	    if (button == null){ fail("The object at that path has no Button component."); return; }
	    if (!found.gameObject.activeInHierarchy){ fail("The button is inactive."); return; }
	    if (!button.IsInteractable() || GlobalClickBlocker.isLocked()){ fail("The button is not interactable right now."); return; }

	    try{
	        button.onClick.Invoke();
	    }catch (Exception ex){
	        fail($"{ex.GetType().Name} inside the button's onClick: {ex.Message}"); return;
	    }
	    ok(new Dictionary<string, object>{ { "path", path }, { "pressed", true } });
	}

	// ---------------- inspection and timing (read-only) ----------------

	static void Tool_GetRuntimeInfo(JObject prms, Action<object> ok, Action<string> fail){
	    ok(new Dictionary<string, object>{
	        { "product_name", Application.productName },
	        { "app_version", Application.version },
	        { "unity_version", Application.unityVersion },
	        { "platform", Application.platform.ToString() },
	        { "is_editor", Application.isEditor },
	        { "data_path", Application.dataPath },
	        { "persistent_data_path", Application.persistentDataPath },
	        { "console_log_path", Application.consoleLogPath },
	        { "graphics_device", SystemInfo.graphicsDeviceName },
	        { "system_memory_mb", SystemInfo.systemMemorySize },
	        { "processor_count", SystemInfo.processorCount },
	        { "target_frame_rate", Application.targetFrameRate },
	        { "frame_count", Time.frameCount },
	        { "realtime_since_startup_s", Math.Round(Time.realtimeSinceStartup, 1) },
	        { "scenes_loaded", UnityEngine.SceneManagement.SceneManager.sceneCount },
	    });
	}

	static void Tool_ReadLogTail(JObject prms, Action<object> ok, Action<string> fail){
	    int lines = Mathf.Clamp(prms?.Value<int?>("lines") ?? 200, 1, 2000);
	    string contains = prms?.Value<string>("contains");
	    string path = Application.consoleLogPath;
	    if (string.IsNullOrEmpty(path) || !File.Exists(path)){ fail("Log file not found: " + path); return; }

	    const long MAX_READ = 2L * 1024 * 1024;
	    try{
	        // Unity keeps the log open for writing, so share read/write/delete.
	        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)){
	            long start = Math.Max(0L, fs.Length - MAX_READ);
	            fs.Seek(start, SeekOrigin.Begin);
	            var buf = new byte[fs.Length - start];
	            int total = 0;
	            while (total < buf.Length){
	                int n = fs.Read(buf, total, buf.Length - total);
	                if (n <= 0) break;
	                total += n;
	            }
	            string text = System.Text.Encoding.UTF8.GetString(buf, 0, total);
	            var all = new List<string>(text.Split('\n'));
	            // If we started mid-file, the first piece is a partial line: drop it.
	            if (start > 0 && all.Count > 0) all.RemoveAt(0);

	            var matched = new List<string>();
	            foreach (var raw in all){
	                string line = raw.TrimEnd('\r');
	                if (string.IsNullOrEmpty(line)) continue;
	                if (!string.IsNullOrEmpty(contains) && line.IndexOf(contains, StringComparison.OrdinalIgnoreCase) < 0) continue;
	                matched.Add(Redact(line));
	            }
	            int from = Math.Max(0, matched.Count - lines);
	            var tail = matched.GetRange(from, matched.Count - from);

	            ok(new Dictionary<string, object>{
	                { "path", path },
	                { "bytes_read", total },
	                { "matched_in_window", matched.Count },
	                { "lines", tail },
	            });
	        }
	    }catch (Exception ex){
	        fail($"{ex.GetType().Name} reading the log: {ex.Message}");
	    }
	}

	static Transform FindUniqueTransformByPath(string path, out string error){
	    error = null;
	    Transform found = null;
	    int hits = 0;
	    foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)){
	        if (t == null || !t.gameObject.scene.IsValid()) continue;
	        if (PathOfTransform(t) != path) continue;
	        hits++;
	        found = t;
	    }
	    if (hits == 0) error = "No object at that path. Copy the path from inspect_ui_state.";
	    else if (hits > 1) error = $"{hits} objects share that path, so the call is ambiguous.";
	    return hits == 1 ? found : null;
	}

	static string FormatFieldValue(object v, bool redactStrings = false){
	    if (v == null) return "null";
	    if (v is UnityEngine.Object uo) return uo ? uo.GetType().Name + ":" + uo.name : "destroyed";
	    if (v is string s) return redactStrings ? "<string redacted, " + s.Length + " chars>" : Trunc(s, 200);
	    if (v.GetType().IsPrimitive || v is Enum || v is Vector2 || v is Vector3 || v is Vector4
	        || v is Color || v is Rect || v is Quaternion)
	        return Trunc(v.ToString(), 200);
	    return "<" + v.GetType().Name + ">";
	}

	static void Tool_GetComponentFields(JObject prms, Action<object> ok, Action<string> fail){
	    string path = prms?.Value<string>("path");
	    if (string.IsNullOrEmpty(path)){ fail("path is required."); return; }
	    string filter = prms?.Value<string>("component");
	    int maxFields = Mathf.Clamp(prms?.Value<int?>("max_fields") ?? 150, 1, 500);

	    Transform t = FindUniqueTransformByPath(path, out string err);
	    if (t == null){ fail(err); return; }

	    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
	    var comps = new List<Dictionary<string, object>>();
	    int budget = maxFields;
	    foreach (var c in t.GetComponents<Component>()){
	        if (c == null || budget <= 0) continue;
	        string typeName = c.GetType().Name;
	        if (!string.IsNullOrEmpty(filter) && typeName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

	        var fields = new Dictionary<string, object>();
	        foreach (var f in c.GetType().GetFields(F)){
	            if (budget <= 0) break;
	            if (f.IsStatic || f.Name.IndexOf('<') >= 0) continue;
	            // Public fields and [SerializeField] fields only: the same set Unity's inspector shows.
	            if (!f.IsPublic && !f.IsDefined(typeof(UnityEngine.SerializeField), true)) continue;
	            try{
	                fields[f.Name] = FormatFieldValue(f.GetValue(c), redactStrings: true);
	            }catch (Exception ex){
	                fields[f.Name] = "<" + ex.GetType().Name + ">";
	            }
	            budget--;
	        }

	        var entry = new Dictionary<string, object>{
	            { "type", typeName },
	            { "fields", fields },
	        };
	        if (c is Behaviour b) entry["enabled"] = b.enabled;
	        comps.Add(entry);
	    }

	    ok(new Dictionary<string, object>{
	        { "path", path },
	        { "active_self", t.gameObject.activeSelf },
	        { "active_in_hierarchy", t.gameObject.activeInHierarchy },
	        { "components", comps },
	    });
	}

	static void Tool_WaitFrames(JObject prms, Action<object> ok, Action<string> fail){
	    int frames = Mathf.Clamp(prms?.Value<int?>("frames") ?? 1, 1, 600);
	    SPZ_Agent_DiagHost.Ensure();
	    var host = SPZ_Agent_DiagHost.instance;
	    if (host == null){ fail("Diagnostics host is not available."); return; }
	    int startFrame = Time.frameCount;
	    host.StartCoroutine(WaitFrames_crtn(frames, () => ok(new Dictionary<string, object>{
	        { "frames_waited", frames },
	        { "start_frame", startFrame },
	        { "end_frame", Time.frameCount },
	    })));
	}

	static IEnumerator WaitFrames_crtn(int frames, Action done){
	    for (int i = 0; i < frames; i++) yield return null;
	    done();
	}

	// ---------------- write, texture, input, compile (main thread) ----------------

	static bool _keyPressInFlight = false;

	static bool IsAllowedFieldType(Type t){
	    return t == typeof(string) || t == typeof(bool) || t == typeof(int) || t == typeof(float)
	        || t == typeof(double) || t.IsEnum || t == typeof(Vector2) || t == typeof(Vector3)
	        || t == typeof(Vector4) || t == typeof(Color);
	}

	static object ConvertJsonForField(JToken tok, Type t){
	    if (t == typeof(string)) return tok.Type == JTokenType.Null ? null : tok.ToString();
	    if (t.IsEnum) return Enum.Parse(t, tok.ToString(), true);
	    if (t == typeof(bool)) return tok.Value<bool>();
	    if (t == typeof(int)) return tok.Value<int>();
	    if (t == typeof(float)) return tok.Value<float>();
	    if (t == typeof(double)) return tok.Value<double>();
	    return tok.ToObject(t); // vectors and colors: [x,y,z] / {x,y,z} / {r,g,b,a}
	}

	static void Tool_SetComponentField(JObject prms, Action<object> ok, Action<string> fail){
	    string path = prms?.Value<string>("path");
	    string compName = prms?.Value<string>("component");
	    string fieldName = prms?.Value<string>("field");
	    JToken valueTok = prms?["value"];
	    if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(compName) || string.IsNullOrEmpty(fieldName) || valueTok == null){
	        fail("path, component, field and value are all required."); return;
	    }
	    // The bridge must not rewrite its own state through itself.
	    if (compName.StartsWith("SPZ_Agent", StringComparison.Ordinal)){
	        fail("Agent bridge components cannot be edited through the bridge."); return;
	    }

	    Transform t = FindUniqueTransformByPath(path, out string err);
	    if (t == null){ fail(err); return; }

	    var matches = new List<Component>();
	    foreach (var c in t.GetComponents<Component>()){
	        if (c != null && c.GetType().Name == compName) matches.Add(c);
	    }
	    if (matches.Count == 0){ fail("No component named " + compName + " on that object."); return; }
	    if (matches.Count > 1){ fail("More than one " + compName + " on that object, so the call is ambiguous."); return; }
	    Component target = matches[0];

	    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
	    FieldInfo field = target.GetType().GetField(fieldName, F);
	    if (field == null || field.IsStatic || field.IsInitOnly || field.Name.IndexOf('<') >= 0){
	        fail("No writable instance field named " + fieldName + "."); return;
	    }
	    if (!field.IsPublic && !field.IsDefined(typeof(UnityEngine.SerializeField), true)){
	        fail("Field " + fieldName + " is neither public nor [SerializeField]."); return;
	    }
	    if (!IsAllowedFieldType(field.FieldType)){
	        fail("Field type " + field.FieldType.Name + " is not editable through the bridge."); return;
	    }

	    object before = field.GetValue(target);
	    object after;
	    try{
	        after = ConvertJsonForField(valueTok, field.FieldType);
	    }catch (Exception ex){
	        fail($"Could not convert the value to {field.FieldType.Name}: {ex.Message}"); return;
	    }

	    bool undoRecorded = false;
#if UNITY_EDITOR
	    UnityEditor.Undo.RecordObject(target, "Agent set " + fieldName);
	    undoRecorded = true;
#endif
	    try{
	        field.SetValue(target, after);
	    }catch (Exception ex){
	        fail($"{ex.GetType().Name} setting the field: {ex.Message}"); return;
	    }

	    ok(new Dictionary<string, object>{
	        { "path", path },
	        { "component", compName },
	        { "field", fieldName },
	        { "type", field.FieldType.Name },
	        { "before", FormatFieldValue(before, redactStrings: true) },
	        { "after", FormatFieldValue(field.GetValue(target), redactStrings: true) },
	        { "undo_recorded", undoRecorded },
	    });
	}

	static Texture FindTextureOn(GameObject go){
	    var raw = go.GetComponent<RawImage>();
	    if (raw != null && raw.texture != null) return raw.texture;
	    var img = go.GetComponent<Image>();
	    if (img != null && img.sprite != null && img.sprite.texture != null) return img.sprite.texture;
	    var r = go.GetComponent<Renderer>();
	    if (r != null && r.sharedMaterial != null && r.sharedMaterial.mainTexture != null) return r.sharedMaterial.mainTexture;
	    return null;
	}

	static void Tool_ReadTexture(JObject prms, Action<object> ok, Action<string> fail){
	    string path = prms?.Value<string>("path");
	    string resource = prms?.Value<string>("resource");
	    int maxSize = Mathf.Clamp(prms?.Value<int?>("max_size") ?? 512, 16, 1024);

	    Texture src = null;
	    if (!string.IsNullOrEmpty(path)){
	        Transform t = FindUniqueTransformByPath(path, out string err);
	        if (t == null){ fail(err); return; }
	        src = FindTextureOn(t.gameObject);
	        if (src == null){ fail("No texture on that object (checked RawImage, Image sprite, and Renderer material)."); return; }
	    } else if (!string.IsNullOrEmpty(resource)){
	        src = Resources.Load<Texture>(resource);
	        if (src == null){ fail("No Resources texture named " + resource + "."); return; }
	    } else {
	        fail("Pass either path or resource."); return;
	    }

	    float scale = Mathf.Min(1f, (float)maxSize / Mathf.Max(src.width, src.height));
	    int tw = Mathf.Max(1, Mathf.RoundToInt(src.width * scale));
	    int th = Mathf.Max(1, Mathf.RoundToInt(src.height * scale));

	    byte[] png = null;
	    string error = null;
	    RenderTexture rt = RenderTexture.GetTemporary(tw, th, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
	    RenderTexture prevActive = RenderTexture.active;
	    Texture2D readback = null;
	    try{
	        Graphics.Blit(src, rt);
	        RenderTexture.active = rt;
	        readback = new Texture2D(tw, th, TextureFormat.RGBA32, false);
	        readback.ReadPixels(new Rect(0, 0, tw, th), 0, 0);
	        readback.Apply();
	        png = readback.EncodeToPNG();
	    }catch (Exception ex){
	        error = $"{ex.GetType().Name} reading the texture: {ex.Message}";
	    }finally{
	        RenderTexture.active = prevActive;
	        RenderTexture.ReleaseTemporary(rt);
	        if (readback != null) UnityEngine.Object.Destroy(readback);
	    }

	    if (error != null){ fail(error); return; }
	    if (png == null){ fail("Could not encode the texture to PNG."); return; }
	    ok(new Dictionary<string, object>{
	        { "image_png_base64", Convert.ToBase64String(png) },
	        { "width", tw },
	        { "height", th },
	        { "source_width", src.width },
	        { "source_height", src.height },
	    });
	}

	static bool ParseKeyToken(string token, out UnityEngine.InputSystem.Key key){
	    switch (token.Trim().ToLowerInvariant()){
	        case "ctrl":  key = UnityEngine.InputSystem.Key.LeftCtrl;  return true;
	        case "shift": key = UnityEngine.InputSystem.Key.LeftShift; return true;
	        case "alt":   key = UnityEngine.InputSystem.Key.LeftAlt;   return true;
	    }
	    return Enum.TryParse(token.Trim(), true, out key) && key != UnityEngine.InputSystem.Key.None;
	}

	static IEnumerator ReleaseKeys_crtn(UnityEngine.InputSystem.Keyboard kb, int frames, Action done){
	    for (int i = 0; i < frames; i++) yield return null;
	    if (kb != null)
	        UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
	    done();
	}

	static void Tool_PressKey(JObject prms, Action<object> ok, Action<string> fail){
	    string combo = prms?.Value<string>("keys");
	    if (string.IsNullOrEmpty(combo)){ fail("keys is required, e.g. 'Escape' or 'Ctrl+Z'."); return; }

	    var keys = new List<UnityEngine.InputSystem.Key>();
	    foreach (var part in combo.Split('+')){
	        if (!ParseKeyToken(part, out UnityEngine.InputSystem.Key k)){
	            fail("Unknown key '" + part.Trim() + "'. Use Input System key names, e.g. A, F2, Escape, Enter."); return;
	        }
	        keys.Add(k);
	    }
	    if (keys.Count == 0 || keys.Count > 4){ fail("Use between 1 and 4 keys."); return; }

	    var kb = UnityEngine.InputSystem.Keyboard.current;
	    if (kb == null){ fail("No keyboard device is connected."); return; }
	    int hold = Mathf.Clamp(prms?.Value<int?>("hold_frames") ?? 2, 1, 60);

	    // One press at a time: a second press's release would clear the first press's keys early.
	    if (_keyPressInFlight){ fail("Another key press is still in progress; retry after it finishes."); return; }

	    SPZ_Agent_DiagHost.Ensure();
	    var host = SPZ_Agent_DiagHost.instance;
	    if (host == null){ fail("Diagnostics host is not available; no keys were pressed."); return; }

	    _keyPressInFlight = true;
	    UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys.ToArray()));
	    string shown = combo;
	    host.StartCoroutine(ReleaseKeys_crtn(kb, hold, () => {
	        _keyPressInFlight = false;
	        ok(new Dictionary<string, object>{
	            { "keys", shown },
	            { "held_frames", hold },
	        });
	    }));
	}

	static void Tool_GetCompileStatus(JObject prms, Action<object> ok, Action<string> fail){
#if UNITY_EDITOR
	    var errors = new List<Dictionary<string, object>>();
	    lock (_logLock){
	        for (int i = _logs.Count - 1; i >= 0 && errors.Count < 20; i--){
	            var e = _logs[i];
	            if ((e.type == "Error" || e.type == "Exception") && e.message.IndexOf("error CS", StringComparison.OrdinalIgnoreCase) >= 0){
	                errors.Add(new Dictionary<string, object>{ { "seq", e.seq }, { "message", Redact(e.message) } });
	            }
	        }
	    }
	    // Newest first in the list; reverse so the reply reads oldest to newest.
	    errors.Reverse();
	    ok(new Dictionary<string, object>{
	        { "available", true },
	        { "is_compiling", UnityEditor.EditorApplication.isCompiling },
	        { "is_updating", UnityEditor.EditorApplication.isUpdating },
	        { "is_playing", UnityEditor.EditorApplication.isPlaying },
	        { "recent_compile_errors", errors },
	        // Not wired: TestRunnerApi lives in UnityEditor.TestRunner, which Assembly-CSharp does not reference.
	        // Wiring it needs an Editor-only assembly (asmdef) that references that assembly and forwards results here.
	        { "test_runner", "not wired" },
	    });
#else
	    ok(new Dictionary<string, object>{
	        { "available", false },
	        { "reason", "Compile status exists only in the Unity Editor. This is a player build." },
	    });
#endif
	}

	static void Tool_ListGenerations(JObject prms, Action<object> ok, Action<string> fail){
	        var archive = GenData2D_Archive.instance;
	        if (archive == null){ fail("GenData2D_Archive is not ready yet (scenes still loading)."); return; }

	        var byKind = new Dictionary<string, int>();
	        foreach (GenerationData_Kind kind in Enum.GetValues(typeof(GenerationData_Kind))){
	            var found = archive.FindAll_GenData_ofKind(kind);
	            byKind[kind.ToString()] = found?.Count ?? 0;
	        }

	        Guid latest = archive.latestGeneration_GUID;
	        ok(new Dictionary<string, object>{
	            { "count_by_kind", byKind },
	            { "latest_guid", latest == default ? null : latest.ToString() },
	        });
	    }


	    static void Tool_ListEvents(JObject prms, Action<object> ok, Action<string> fail){
	        string filter = prms?.Value<string>("filter");
	        var listed = new List<object>();

	        foreach (string id in StaticEvents.GetRegisteredIds()){
	            if (string.IsNullOrEmpty(filter) == false &&
	                id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0){ continue; }

	            Type[] types = StaticEvents.GetParameterTypes(id);
	            var names = new List<string>();
	            if (types != null){ foreach (Type t in types){ names.Add(t.Name); } }
	            listed.Add(new Dictionary<string, object>{
	                { "id", id },
	                { "param_types", names },
	            });
	        }
	        ok(new Dictionary<string, object>{ { "events", listed }, { "count", listed.Count } });
	    }


	    static void Tool_InvokeEvent(JObject prms, Action<object> ok, Action<string> fail){
	        string id = prms?.Value<string>("id");
	        if (string.IsNullOrEmpty(id)){ fail("Missing required parameter 'id'."); return; }

	        var args = new List<object>();
	        if (prms["args"] is JArray arr){
	            foreach (JToken tok in arr){
	                if (tok.Type == JTokenType.Null){ args.Add(null); continue; }
	                // Only scalars can be mapped onto an Action<...> parameter.
	                if (tok is JValue val){ args.Add(val.Value); continue; }
	                fail($"Argument of type '{tok.Type}' is not supported; pass strings, numbers or booleans.");
	                return;
	            }
	        }

	        if (StaticEvents.TryInvokeDynamic(id, args.ToArray(), out string error) == false){
	            fail(error);
	            return;
	        }
	        ok(new Dictionary<string, object>{ { "invoked", id } });
	    }


	    static void Tool_GetSdGenSettings(JObject prms, Action<object> ok, Action<string> fail){
	        var sd = CollectSdGenSettings();
	        if (sd == null){ fail("SD_InputPanel_UI is not ready yet."); return; }
	        ok(sd);
	    }


	    static void Tool_ListSdOptions(JObject prms, Action<object> ok, Action<string> fail){
	        var cnModels = new List<string>();
	        var cn = SD_ControlNetsList_UI.instance;
	        if (cn?._models?.model_list != null){
	            foreach (string m in cn._models.model_list) cnModels.Add(m);
	        }
	        ok(new Dictionary<string, object>{
	            { "checkpoints", SD_Neural_Models.instance?.ListCheckpointNames() ?? new List<string>() },
	            { "samplers", SD_Samplers.instance?.ListSamplerNames() ?? new List<string>() },
	            { "schedulers", SD_Scheduler.instance?.ListSchedulerNames() ?? new List<string>() },
	            { "vaes", SD_VAE.instance?.ListVAENames() ?? new List<string>() },
	            { "controlnet_models", cnModels },
	            { "controlnet_unit_count", cn != null ? cn.numTotalUnitsExisting() : 0 },
	        });
	    }


	    static void Tool_SetSdGenSettings(JObject prms, Action<object> ok, Action<string> fail){
	        if (prms == null){ fail("Missing parameters."); return; }
	        var applied = new Dictionary<string, object>();
	        var errors = new List<string>();

	        ApplyNamedSelect(prms, "checkpoint", applied, errors,
	            () => SD_Neural_Models.instance,
	            (SD_Neural_Models m, string n, out string r, out string e) => m.TrySelectModelByName(n, out r, out e));
	        ApplyNamedSelect(prms, "vae", applied, errors,
	            () => SD_VAE.instance,
	            (SD_VAE m, string n, out string r, out string e) => m.TrySelectVAEByName(n, out r, out e));
	        ApplyNamedSelect(prms, "sampler", applied, errors,
	            () => SD_Samplers.instance,
	            (SD_Samplers m, string n, out string r, out string e) => m.TrySelectSamplerByName(n, out r, out e));
	        ApplyNamedSelect(prms, "scheduler", applied, errors,
	            () => SD_Scheduler.instance,
	            (SD_Scheduler m, string n, out string r, out string e) => m.TrySelectSchedulerByName(n, out r, out e));

	        var panel = SD_InputPanel_UI.instance;
	        if (panel == null){ errors.Add("SD_InputPanel_UI not ready"); }
	        else {
	            if (HasNum(prms, "steps")){
	                float steps = prms["steps"].Value<float>();
	                panel.sampleSteps_slider?.SetSliderValue(steps, invokeCallback: true);
	                applied["steps"] = steps;
	            }
	            if (HasNum(prms, "cfg_scale")){
	                float cfg = prms["cfg_scale"].Value<float>();
	                panel.CFG_scale_slider?.SetSliderValue(cfg, invokeCallback: true);
	                applied["cfg_scale"] = cfg;
	            }
	            if (HasNum(prms, "seed")){
	                int seed = Mathf.RoundToInt(prms["seed"].Value<float>());
	                panel.seed_intField?.SetValue(seed.ToString());
	                applied["seed"] = seed;
	            }
	            bool hasW = HasNum(prms, "width");
	            bool hasH = HasNum(prms, "height");
	            if (hasW || hasH){
	                int w = hasW ? Mathf.RoundToInt(prms["width"].Value<float>()) : panel.width;
	                int h = hasH ? Mathf.RoundToInt(prms["height"].Value<float>()) : panel.height;
	                panel.SetWidthHeight(w, h);
	                applied["width"] = w;
	                applied["height"] = h;
	            }
	        }

	        var prompts = StableDiffusion_Prompts_UI.instance;
	        if (prms["positive_prompt"] != null && prms["positive_prompt"].Type != JTokenType.Null){
	            if (prompts == null) errors.Add("StableDiffusion_Prompts_UI not ready");
	            else {
	                string p = prms.Value<string>("positive_prompt") ?? "";
	                prompts.SetPositivePrompt(p);
	                applied["positive_prompt"] = p;
	            }
	        }
	        if (prms["negative_prompt"] != null && prms["negative_prompt"].Type != JTokenType.Null){
	            if (prompts == null) errors.Add("StableDiffusion_Prompts_UI not ready");
	            else {
	                string n = prms.Value<string>("negative_prompt") ?? "";
	                prompts.SetNegativePrompt(n);
	                applied["negative_prompt"] = n;
	            }
	        }

	        if (HasBool(prms, "clear_controlnet_models") && prms["clear_controlnet_models"].Value<bool>()){
	            var cn = SD_ControlNetsList_UI.instance;
	            if (cn == null){ errors.Add("SD_ControlNetsList_UI not ready"); }
	            else {
	                applied["controlnet_models_cleared"] = cn.ClearAllUnitModelsToNone();
	            }
	        }

	        if (errors.Count > 0 && applied.Count == 0){
	            fail(string.Join("; ", errors));
	            return;
	        }

	        var result = CollectSdGenSettings() ?? new Dictionary<string, object>();
	        result["applied"] = applied;
	        if (errors.Count > 0) result["warnings"] = errors;
	        ok(result);
	    }


	    static void Tool_SetControlNetUnit(JObject prms, Action<object> ok, Action<string> fail){
	        if (prms == null || !HasNum(prms, "unit")){ fail("Missing required parameter 'unit'."); return; }
	        int unitIx = Mathf.RoundToInt(prms["unit"].Value<float>());
	        var cn = SD_ControlNetsList_UI.instance;
	        if (cn == null){ fail("SD_ControlNetsList_UI not ready."); return; }
	        var unit = cn.GetUnit(unitIx);
	        if (unit == null){ fail($"ControlNet unit {unitIx} not found (count={cn.numTotalUnitsExisting()})."); return; }

	        var applied = new Dictionary<string, object>{ { "unit", unitIx } };
	        string model = prms.Value<string>("model");
	        if (!string.IsNullOrEmpty(model)){
	            if (unit.dropdowns == null){
	                fail("ControlNet model dropdowns not ready");
	                return;
	            }
	            if (!unit.dropdowns.TrySelectModelByName(model, out string resolved, out string err)){
	                fail(err ?? "ControlNet model select failed");
	                return;
	            }
	            applied["model"] = resolved;
	            string sdCkpt = null;
	            try { sdCkpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }
	            if (!resolved.Equals("None", StringComparison.OrdinalIgnoreCase)
	                && ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(resolved, sdCkpt)){
	                unit.dropdowns.TrySelectModelNone();
	                fail("ControlNet '" + resolved + "' does not match checkpoint '"
	                     + (sdCkpt ?? "") + "' (Forge family mismatch).");
	                return;
	            }
	        }
	        if (HasNum(prms, "weight")){
	            float w = prms["weight"].Value<float>();
	            unit.SetControlWeight(w);
	            applied["weight"] = w;
	        }
	        string whatToSend = prms.Value<string>("what_to_send");
	        if (!string.IsNullOrEmpty(whatToSend)){
	            if (!Enum.TryParse(typeof(WhatImageToSend_CTRLNET), whatToSend, ignoreCase: true, out object parsed)
	                || parsed == null){
	                fail("what_to_send must be None|Depth|Normals|VertexColors|ContentCam|CustomFile|Cryptomatte");
	                return;
	            }
	            var want = (WhatImageToSend_CTRLNET)parsed;
	            if (!unit.TrySetWhatImageToSend(want, allowOpenFileDialog: false)){
	                fail("Failed to set what_to_send=" + whatToSend);
	                return;
	            }
	            applied["what_to_send"] = unit._whatImageToSend.ToString();
	        }
	        if (HasBool(prms, "activated")){
	            bool wantOpen = prms["activated"].Value<bool>();
	            if (!unit.TrySetActivated(wantOpen)){
	                fail("Failed to set activated=" + wantOpen);
	                return;
	            }
	            applied["activated"] = unit.isActivated;
	        }
	        // Re-check after activated — common call sets what_to_send then activated:true.
	        if (unit._whatImageToSend == WhatImageToSend_CTRLNET.CustomFile
	            && unit.isActivated
	            && unit.is_currModel_none
	            && !unit.IsKleinImg2ImgInitSource()){
	            fail("what_to_send=CustomFile but no image is loaded on unit " + unitIx
	                 + ". Load a CustomFile or use Depth/ContentCam.");
	            return;
	        }
	        ok(new Dictionary<string, object>{
	            { "applied", applied },
	            { "model", unit.currModelName() },
	            { "weight", unit.GetControlWeight() },
	            { "what_to_send", unit._whatImageToSend.ToString() },
	            { "activated", unit.isActivated },
	            { "klein_img2img_eligible", unit.IsKleinImg2ImgInitSource() },
	        });
	    }


	    static void Tool_Generate(JObject prms, Action<object> ok, Action<string> fail){
	        var hub = StableDiffusion_Hub.instance;
	        if (hub == null){ fail("StableDiffusion_Hub not ready."); return; }
	        bool backgrounds = HasBool(prms, "backgrounds") && prms["backgrounds"].Value<bool>();
	        hub.isCanGenerate(out bool canArt, out bool canBg);
	        if (backgrounds && !canBg){ fail("Cannot Gen BG right now (cooldown, disconnected, or busy)."); return; }
	        if (!backgrounds && !canArt){ fail("Cannot Gen Art right now (need matching ControlNet, Klein mesh-depth, or unconstrained DiT; or busy/disconnected)."); return; }
	        // Match UI DenyWithMessage gates the agent can_* snapshot misses (empty CustomFile, CN download, import…).
	        if (hub.DenyWithMessage_ifCantGenerate(allow_without_controlnets: backgrounds)){
	            fail("Generation denied (see viewport status: ControlNet/CustomFile/import/download/busy).");
	            return;
	        }
	        hub.Generate(backgrounds);
	        // Confirm the request was actually POSTed — empty init / start failures abort asynchronously.
	        if (Coroutines_MGR.instance == null){
	            ok(new Dictionary<string, object>{
	                { "started", backgrounds ? "gen_bg" : "gen_art" },
	                { "is_generating", hub._generating },
	                { "confirmed", false },
	                { "warning", "Coroutines_MGR missing; could not confirm request was sent." },
	            });
	            return;
	        }
	        Coroutines_MGR.instance?.StartCoroutine(ConfirmGenerateStarted_crtn(hub, backgrounds, ok, fail));
	    }


	    static IEnumerator ConfirmGenerateStarted_crtn(
	        StableDiffusion_Hub hub, bool backgrounds, Action<object> ok, Action<string> fail){
	        bool sawBusy = false;
	        for (int i = 0; i < 120; i++){
	            yield return null;
	            if (hub == null){
	                fail("StableDiffusion_Hub disappeared while confirming generate.");
	                yield break;
	            }
	            if (hub._generating || hub._finalPreparations_beforeGen)
	                sawBusy = true;
	            // Finalize_GenerationRequest clears prep and leaves _generating true until Neo finishes.
	            if (hub._generating && !hub._finalPreparations_beforeGen){
	                ok(new Dictionary<string, object>{
	                    { "started", backgrounds ? "gen_bg" : "gen_art" },
	                    { "is_generating", true },
	                    { "confirmed", true },
	                    { "generating_what", hub._isGeneratingWhat.ToString() },
	                });
	                yield break;
	            }
	            // Only treat as abort after we actually observed prep/busy — avoids racing Start_GenerationRequest.
	            if (sawBusy && !hub._generating && !hub._finalPreparations_beforeGen){
	                fail("Generation aborted before the request was sent (missing init image or start failed).");
	                yield break;
	            }
	            // DenyWithMessage / no coroutine: never enters prep — fail soon instead of waiting ~120 frames.
	            if (!sawBusy && i >= 12){
	                fail("Generation did not start (denied or never entered prep).");
	                yield break;
	            }
	        }
	        if (hub._generating){
	            ok(new Dictionary<string, object>{
	                { "started", backgrounds ? "gen_bg" : "gen_art" },
	                { "is_generating", true },
	                { "confirmed", true },
	                { "generating_what", hub._isGeneratingWhat.ToString() },
	                { "note", "still_preparing_after_wait" },
	            });
	        } else {
	            fail(sawBusy
	                ? "Generation aborted before the request was sent (missing init image or start failed)."
	                : "Generation did not start (denied or never entered prep).");
	        }
	    }


	    static void Tool_PrepareFluxKleinTest(JObject prms, Action<object> ok, Action<string> fail){
	        string ckpt = prms?.Value<string>("checkpoint");
	        if (string.IsNullOrEmpty(ckpt)) ckpt = "flux-2-klein-4b";
	        int w = 512, h = 512;
	        if (prms != null){
	            if (HasNum(prms, "width")) w = Mathf.RoundToInt(prms["width"].Value<float>());
	            if (HasNum(prms, "height")) h = Mathf.RoundToInt(prms["height"].Value<float>());
	            if (prms["structure_trace"] != null && prms["structure_trace"].Type == JTokenType.Boolean
	                && prms["structure_trace"].Value<bool>())
	                KleinStructureTrace.ForceEnableForProbe();
	        }
	        Tool_SetSdGenSettings(new JObject{
	            ["checkpoint"] = ckpt,
	            // ImageStitch/RefControl encode depth through sd_vae — None breaks structure lock.
	            ["vae"] = "flux2_klein_4b_vae",
	            ["sampler"] = "Euler",
	            ["steps"] = 4,
	            ["cfg_scale"] = 1.0,
	            ["width"] = w,
	            ["height"] = h,
	            // Keep CustomFile bitmaps; layout arms Depth as ImageStitch structure (no Fun-Union).
	            ["clear_controlnet_models"] = false,
	        }, result => {
	            bool vaeOk = SD_Neural_Models.EnsureKleinSdVaeSelected(ckpt);
	            string vaeName = SD_VAE.instance != null ? SD_VAE.instance.selectedVAE_name : "";
	            if (!vaeOk){
	                fail("Klein prepare failed: VAE flux2_klein_4b_vae not in dropdown / not selected.");
	                return;
	            }
	            var cn = SD_ControlNetsList_UI.instance;
	            bool structureArmed = false;
	            string fluxCn = "";
	            string initLabel = "";
	            if (cn != null)
	                structureArmed = cn.TryApplyKleinControlNetLayout(out fluxCn, out initLabel);
	            bool structureReady = SD_KleinStructureChannel.CanCaptureMeshDepth();
	            if (!structureArmed || !structureReady){
	                fail("Klein structure layout failed (need mesh depth RT; CN models None; ImageStitch channel).");
	                return;
	            }
	            Texture2D styleProbe = null;
	            bool hasCustomFileBitmap = cn != null
	                && cn.TryGetDisposableLoadedCustomFileBitmap(out styleProbe, out _);
	            if (styleProbe != null) UnityEngine.Object.DestroyImmediate(styleProbe);
	            if (result is Dictionary<string, object> dict){
	                dict["klein_structure_armed"] = structureArmed;
	                // Legacy key: was depth-as-img2img; now means structure channel ready.
	                dict["klein_depth_img2img_armed"] = structureArmed;
	                dict["klein_flux_controlnet_selected"] = false;
	                if (!string.IsNullOrEmpty(fluxCn)) dict["klein_flux_controlnet"] = fluxCn;
	                // Style readiness: loaded bitmap (unit may be deactivated after layout).
	                dict["klein_customfile_preferred"] = hasCustomFileBitmap;
	                dict["klein_customfile_loaded"] = hasCustomFileBitmap;
	                dict["klein_contentcam_armed"] =
	                    initLabel != null && initLabel.IndexOf("ContentCam", System.StringComparison.Ordinal) >= 0;
	                dict["klein_depth_armed"] = structureReady;
	                dict["klein_structure_channel"] = SD_KleinStructureChannel.AlwaysOnScriptName;
	                dict["sd_vae"] = vaeName ?? "";
	                dict["klein_vae_ok"] = vaeOk;
	                if (!string.IsNullOrEmpty(initLabel)) dict["klein_init_source"] = initLabel;
	                var trace = KleinStructureTrace.SnapshotOrNull();
	                if (trace != null) dict["klein_structure_trace"] = trace;
	            }
	            ok(result);
	        }, fail);
	    }


	    static void Tool_GetBrushSettings(JObject prms, Action<object> ok, Action<string> fail){
	        DispatchSpzCmd("spz.cmd.get_brush_settings", new JObject(), ok, fail);
	    }

	    static void Tool_ListBrushes(JObject prms, Action<object> ok, Action<string> fail){
	        DispatchSpzCmd("spz.cmd.list_brushes", new JObject(), ok, fail);
	    }

	    static void Tool_SetBrush(JObject prms, Action<object> ok, Action<string> fail){
	        if (prms == null){ fail("Missing parameters."); return; }
	        var applied = new Dictionary<string, object>();
	        var errors = new List<string>();

	        void Run(string method, JObject callParams, string label){
	            DispatchSpzCmd(method, callParams, result => {
	                applied[label] = result;
	            }, err => {
	                errors.Add(label + ": " + err);
	            });
	        }

	        // DispatchSpzCmd is sync for these FastPath cmds (ok/fail called inline).
	        if (HasNum(prms, "size01"))
	            Run("spz.cmd.set_brush_size", new JObject{ ["value"] = prms["size01"] }, "size01");
	        if (HasNum(prms, "spacing01"))
	            Run("spz.cmd.set_brush_spacing", new JObject{ ["value"] = prms["spacing01"] }, "spacing01");
	        if (HasNum(prms, "angle_deg"))
	            Run("spz.cmd.set_brush_angle", new JObject{ ["value"] = prms["angle_deg"] }, "angle_deg");
	        if (HasNum(prms, "roundness01"))
	            Run("spz.cmd.set_brush_roundness", new JObject{ ["value"] = prms["roundness01"] }, "roundness01");
	        if (HasNum(prms, "opacity01"))
	            Run("spz.cmd.set_brush_opacity", new JObject{ ["value"] = prms["opacity01"] }, "opacity01");
	        if (HasNum(prms, "stamp_index"))
	            Run("spz.cmd.set_brush_stamp_index", new JObject{ ["index"] = prms["stamp_index"] }, "stamp_index");
	        string stampName = prms.Value<string>("stamp_name");
	        if (!string.IsNullOrEmpty(stampName))
	            Run("spz.cmd.set_brush_stamp_name", new JObject{ ["name"] = stampName }, "stamp_name");
	        if (HasNum(prms, "r") && HasNum(prms, "g") && HasNum(prms, "b")) {
	            var colorParams = new JObject{
	                ["r"] = prms["r"], ["g"] = prms["g"], ["b"] = prms["b"],
	                ["a"] = HasNum(prms, "a") ? prms["a"] : 1f,
	            };
	            Run("spz.cmd.set_brush_color", colorParams, "color");
	        }
	        if (HasNum(prms, "tool_mode"))
	            Run("spz.cmd.set_brush_tool_mode", new JObject{ ["mode"] = prms["tool_mode"] }, "tool_mode");
	        if (prms["symmetry_x"] != null)
	            Run("spz.cmd.set_brush_symmetry_x", new JObject{ ["value"] = prms["symmetry_x"] }, "symmetry_x");
	        if (prms["tip_follows_stroke"] != null)
	            Run("spz.cmd.set_brush_tip_follows_stroke", new JObject{ ["value"] = prms["tip_follows_stroke"] }, "tip_follows_stroke");
	        if (HasNum(prms, "scatter_mode"))
	            Run("spz.cmd.set_brush_scatter_mode", new JObject{ ["mode"] = prms["scatter_mode"] }, "scatter_mode");
	        if (HasNum(prms, "depth_limit"))
	            Run("spz.cmd.set_brush_depth_limit", new JObject{ ["value"] = prms["depth_limit"] }, "depth_limit");

	        if (applied.Count == 0 && errors.Count == 0){
	            fail("No brush fields provided.");
	            return;
	        }
	        if (applied.Count == 0){
	            fail(string.Join("; ", errors));
	            return;
	        }
	        ok(new Dictionary<string, object>{
	            { "success", errors.Count == 0 },
	            { "applied", applied },
	            { "errors", errors },
	        });
	    }

	    static void Tool_GetPaintLayers(JObject prms, Action<object> ok, Action<string> fail){
	        DispatchSpzCmd("spz.cmd.get_paint_layers", new JObject(), ok, fail);
	    }

	    static void Tool_ManagePaintLayer(JObject prms, Action<object> ok, Action<string> fail){
	        string action = prms?.Value<string>("action");
	        if (string.IsNullOrEmpty(action)){ fail("Missing required parameter 'action'."); return; }
	        action = action.Trim().ToLowerInvariant();
	        switch (action) {
	            case "set_active":
	                DispatchSpzCmd("spz.cmd.set_active_paint_layer",
	                    new JObject{ ["index"] = prms["index"] }, ok, fail);
	                break;
	            case "set_visible":
	                DispatchSpzCmd("spz.cmd.set_paint_layer_visible",
	                    new JObject{ ["index"] = prms["index"], ["visible"] = prms["visible"] }, ok, fail);
	                break;
	            case "set_opacity":
	                DispatchSpzCmd("spz.cmd.set_paint_layer_opacity",
	                    new JObject{ ["index"] = prms["index"], ["opacity"] = prms["opacity"] ?? prms["value"] }, ok, fail);
	                break;
	            case "set_name":
	                DispatchSpzCmd("spz.cmd.set_paint_layer_name",
	                    new JObject{ ["index"] = prms["index"], ["name"] = prms["name"] }, ok, fail);
	                break;
	            case "add":
	                DispatchSpzCmd("spz.cmd.add_paint_layer",
	                    new JObject{ ["name"] = prms["name"] }, ok, fail);
	                break;
	            case "remove":
	                DispatchSpzCmd("spz.cmd.remove_paint_layer",
	                    new JObject{ ["index"] = prms["index"] }, ok, fail);
	                break;
	            case "move":
	                DispatchSpzCmd("spz.cmd.move_paint_layer",
	                    new JObject{ ["from"] = prms["from"], ["to"] = prms["to"] }, ok, fail);
	                break;
	            default:
	                fail("Unknown action '" + action + "'. Use set_active|set_visible|set_opacity|set_name|add|remove|move.");
	                break;
	        }
	    }

	    static void Tool_GetPalette(JObject prms, Action<object> ok, Action<string> fail){
	        DispatchSpzCmd("spz.cmd.get_palette", new JObject(), ok, fail);
	    }

	    static void Tool_ListPalettes(JObject prms, Action<object> ok, Action<string> fail){
	        DispatchSpzCmd("spz.cmd.list_palettes", new JObject(), ok, fail);
	    }

	    static void Tool_LoadPalette(JObject prms, Action<object> ok, Action<string> fail){
	        string path = prms?.Value<string>("path") ?? prms?.Value<string>("name");
	        if (string.IsNullOrEmpty(path)){ fail("Missing path or name."); return; }
	        DispatchSpzCmd("spz.cmd.load_palette", new JObject{ ["path"] = path }, ok, fail);
	    }

	    static void Tool_SetSwatch(JObject prms, Action<object> ok, Action<string> fail){
	        string action = prms?.Value<string>("action");
	        if (string.IsNullOrEmpty(action)){ fail("Missing required parameter 'action'."); return; }
	        action = action.Trim().ToLowerInvariant();
	        switch (action) {
	            case "set":
	                DispatchSpzCmd("spz.cmd.set_swatch_color", new JObject{
	                    ["index"] = prms["index"],
	                    ["r"] = prms["r"], ["g"] = prms["g"], ["b"] = prms["b"],
	                    ["a"] = prms["a"] ?? 1f,
	                }, ok, fail);
	                break;
	            case "add":
	                DispatchSpzCmd("spz.cmd.add_swatch", new JObject{
	                    ["r"] = prms["r"], ["g"] = prms["g"], ["b"] = prms["b"],
	                    ["a"] = prms["a"] ?? 1f,
	                }, ok, fail);
	                break;
	            case "remove":
	                DispatchSpzCmd("spz.cmd.remove_swatch",
	                    new JObject{ ["index"] = prms["index"] }, ok, fail);
	                break;
	            case "apply":
	                DispatchSpzCmd("spz.cmd.apply_swatch_to_brush",
	                    new JObject{ ["index"] = prms["index"] }, ok, fail);
	                break;
	            default:
	                fail("Unknown action '" + action + "'. Use set|add|remove|apply.");
	                break;
	        }
	    }

	    static void Tool_PaintStroke(JObject prms, Action<object> ok, Action<string> fail){
	        if (prms?["points"] == null){ fail("Missing required parameter 'points'."); return; }
	        var call = new JObject{ ["points"] = prms["points"] };
	        string painter = prms.Value<string>("painter");
	        if (!string.IsNullOrEmpty(painter)) call["painter"] = painter;
	        DispatchSpzCmd("spz.cmd.paint_viewport_stroke", call, ok, fail);
	    }

	    static void Tool_ListSpzCommands(JObject prms, Action<object> ok, Action<string> fail){
	        DispatchSpzCmd("spz.cmd.get_api_capabilities", new JObject(), ok, fail);
	    }


	    static void Tool_SpzCmd(JObject prms, Action<object> ok, Action<string> fail){
	        string method = prms?.Value<string>("method");
	        if (string.IsNullOrEmpty(method)){ fail("Missing required parameter 'method'."); return; }
	        JObject callParams = prms["params"] as JObject;
	        if (callParams == null && prms["params"] != null && prms["params"].Type == JTokenType.Object)
	            callParams = (JObject)prms["params"];
	        callParams ??= new JObject();
	        // Allow flat params alongside method (convenience): copy sibling keys except method/params.
	        if (prms != null){
	            foreach (var prop in prms.Properties()){
	                if (prop.Name == "method" || prop.Name == "params") continue;
	                if (callParams[prop.Name] == null)
	                    callParams[prop.Name] = prop.Value;
	            }
	        }
	        DispatchSpzCmd(method, callParams, ok, fail);
	    }


	    static void Tool_GetGenerationStatus(JObject prms, Action<object> ok, Action<string> fail){
	        var hub = StableDiffusion_Hub.instance;
	        bool canArt = false, canBg = false;
	        hub?.isCanGenerate(out canArt, out canBg);
	        float cooldownLeft = 0f;
	        if (hub != null && Time.unscaledTime < hub._generationCooldownUntil)
	            cooldownLeft = hub._generationCooldownUntil - Time.unscaledTime;
	        string ckpt = SD_InputPanel_UI.instance?.models?.selectedModel_name ?? "";
	        bool gen3dBusy = Gen3D_API.instance != null && Gen3D_API.instance.isBusy;
	        bool hubBusy = hub != null && hub._generating;
	        ok(new Dictionary<string, object>{
	            { "is_generating", hubBusy || gen3dBusy },
	            { "is_gen3d_busy", gen3dBusy },
	            { "generating_what", hubBusy
	                ? hub._isGeneratingWhat.ToString()
	                : (gen3dBusy ? "gen3d" : "nothing") },
	            { "final_preparations", hub != null && hub._finalPreparations_beforeGen },
	            { "cooldown_seconds_left", cooldownLeft },
	            { "can_gen_art", canArt },
	            { "can_gen_bg", canBg },
	            { "sd_connected", Connection_MGR.is_sd_connected },
	            { "sd_checkpoint", ckpt },
	            { "klein_checkpoint", SD_OptionsPacket.CheckpointNeedsKleinModules(ckpt) },
	            // Legacy bypass: Klein checkpoint selected (structure fail-closed on generate).
	            { "klein_gen_art_bypass", StableDiffusion_Hub.IsActiveCheckpointKlein() },
	            // Ready = Klein + depth RT warm (cheap poll). Payload still CanCaptureMeshDepth fail-closed.
	            { "klein_structure_ready",
	                StableDiffusion_Hub.IsActiveCheckpointKlein()
	                && SD_KleinStructureChannel.HasMeshDepthRt() },
	            // Warm = depth contrast RT currently allocated (preview lock).
	            { "klein_depth_rt_warm", SD_KleinStructureChannel.HasMeshDepthRt() },
	            { "klein_img2img_from_cn",
	                StableDiffusion_Hub.IsActiveCheckpointKlein()
	                && SD_ControlNetsList_UI.instance != null
	                && SD_ControlNetsList_UI.instance.HasKleinImg2ImgInitSource() },
	            { "klein_structure_channel", SD_KleinStructureChannel.AlwaysOnScriptName },
	            { "klein_refcontrol_lora", SD_KleinStructureChannel.RefControlLoraName },
	            { "klein_last_reject_reason", KleinStructureTrace.LastRejectReason },
	            { "is_importing", ModelsHandler_3D.instance != null && ModelsHandler_3D.instance._isImportingModel },
	            { "is_project_busy", FastPath_API.instance != null && FastPath_API.instance.IsProjectOperationInProgress() },
	            { "klein_structure_trace", KleinStructureTrace.SnapshotOrNull() },
	        });
	    }


	    static void Tool_StopGeneration(JObject prms, Action<object> ok, Action<string> fail){
	        // Hub.OnStopGenerate_Button alone no-ops for Gen3D / custom workflows — use the
	        // multicast cancel bus, same as FastPath_API.StopGeneration.
	        var hub = StableDiffusion_Hub.instance;
	        bool hubBusy = hub != null && hub._generating;
	        bool gen3dBusy = Gen3D_API.instance != null && Gen3D_API.instance.isBusy;
	        if (!hubBusy && !gen3dBusy){
	            fail("Nothing is generating (SD hub idle, no Gen3D job).");
	            return;
	        }
	        GenerateButtons_UI.OnCancelGenerationButton?.Invoke();
	        ok(new Dictionary<string, object>{
	            { "was_generating", true },
	            { "was_sd", hubBusy },
	            { "was_gen3d", gen3dBusy },
	            { "is_generating", (hub != null && hub._generating)
	                               || (Gen3D_API.instance != null && Gen3D_API.instance.isBusy) },
	        });
	    }


	    static void Tool_FocusCamera(JObject prms, Action<object> ok, Action<string> fail){
	        var cams = UserCameras_MGR.instance;
	        if (cams == null){ fail("UserCameras_MGR not ready."); return; }
	        int count = cams.GetViewCameraCount();
	        int ix;
	        if (HasNum(prms, "camera_index"))
	            ix = Mathf.RoundToInt(prms["camera_index"].Value<float>());
	        else
	            ix = cams.CurrentViewCameraIndex;
	        if (count <= 0 || ix < 0 || ix >= count){
	            fail($"camera_index {ix} out of range (0..{Mathf.Max(0, count - 1)}).");
	            return;
	        }
	        cams.FocusViewCamera(ix);
	        ok(new Dictionary<string, object>{ { "focused_camera_index", ix } });
	    }


	    static void Tool_ShowStatus(JObject prms, Action<object> ok, Action<string> fail){
	        string text = prms?.Value<string>("text");
	        if (string.IsNullOrEmpty(text)){ fail("Missing required parameter 'text'."); return; }
	        float dur = HasNum(prms, "duration") ? prms["duration"].Value<float>() : 3f;
	        if (Viewport_StatusText.instance == null){ fail("Viewport_StatusText not ready."); return; }
	        Viewport_StatusText.instance?.ShowStatusText(text, false, dur, false);
	        ok(new Dictionary<string, object>{ { "shown", text }, { "duration", dur } });
	    }


	    static void Tool_GetCryptomattePipeline(JObject prms, Action<object> ok, Action<string> fail){
	        ok(BuildCryptomattePipelineReport());
	    }


	    static void Tool_PrepareCryptomattePipeline(JObject prms, Action<object> ok, Action<string> fail){
	        prms ??= new JObject();
	        bool setup = !HasBool(prms, "setup_controller") || prms["setup_controller"].Value<bool>();
	        bool arm = HasBool(prms, "arm") && prms["arm"].Value<bool>();
	        bool write = HasBool(prms, "write") && prms["write"].Value<bool>();
	        bool preview = HasBool(prms, "preview") && prms["preview"].Value<bool>();
	        bool saveNpy = !HasBool(prms, "save_npy") || prms["save_npy"].Value<bool>();
	        int unitIx = HasNum(prms, "unit") ? Mathf.RoundToInt(prms["unit"].Value<float>()) : 0;
	        var applied = new Dictionary<string, object>();

	        if (setup) {
	            var set = new JObject {
	                ["unit"] = unitIx,
	                ["what_to_send"] = "Cryptomatte",
	                ["activated"] = true,
	            };
	            if (HasNum(prms, "weight")) set["weight"] = prms["weight"];
	            string model = prms.Value<string>("model");
	            if (!string.IsNullOrEmpty(model)) set["model"] = model;
	            bool setDone = false;
	            string setErr = null;
	            Tool_SetControlNetUnit(set, _ => { setDone = true; }, e => { setErr = e; });
	            if (!string.IsNullOrEmpty(setErr)) { fail(setErr); return; }
	            if (!setDone) { fail("ControlNet Cryptomatte setup did not complete."); return; }
	            applied["controller"] = "Cryptomatte unit " + unitIx;
	        }

	        void Finish(object pack) {
	            var report = BuildCryptomattePipelineReport();
	            report["applied"] = applied;
	            if (pack != null) report["pack"] = pack;
	            ok(report);
	        }

	        void AfterWrite() {
	            if (!preview) { Finish(applied); return; }
	            DispatchSpzCmd("spz.cmd.cryptomatte_preview", new JObject { ["step"] = 0 },
	                r => { applied["preview"] = true; Finish(r); }, fail);
	        }

	        void AfterArm() {
	            if (!write) { AfterWrite(); return; }
	            var wparams = new JObject { ["save_npy"] = saveNpy };
	            DispatchSpzCmd("spz.cmd.cryptomatte_write", wparams,
	                r => { applied["write"] = true; AfterWrite(); }, fail);
	        }

	        if (arm) {
	            DispatchSpzCmd("spz.cmd.cryptomatte_arm", new JObject(),
	                r => { applied["arm"] = true; AfterArm(); }, fail);
	            return;
	        }
	        if (write) {
	            AfterArm();
	            return;
	        }
	        AfterWrite();
	    }


	    static Dictionary<string, object> BuildCryptomattePipelineReport() {
	        var missing = new List<string>();
	        var report = new Dictionary<string, object>();

	        var models = ModelsHandler_3D.instance;
	        bool mesh = models != null && models.hasModelRootGO;
	        report["model_loaded"] = mesh;
	        report["mesh_count"] = models?.meshes?.Count ?? 0;
	        if (!mesh) missing.Add("Load a 3D model");

	        var cams = UserCameras_MGR.instance;
	        int live = cams != null ? cams.numActiveViewCameras() : 0;
	        int wanted = MultiView_Ribbon_UI.instance != null
	            ? Mathf.Max(MultiView_Ribbon_UI.instance.WantedNumViewCameras, MultiView_Ribbon_UI.instance.CaptureNumViewCameras())
	            : 0;
	        report["view_cameras_active"] = live;
	        report["view_cameras_wanted"] = wanted;
	        report["cryptomatte_notes"] = CryptomatteCapture.Notes.Count;
	        report["last_armed_slots"] = CryptomatteCapture.LastArmedSlotCount;
	        if (wanted > 1 && live < wanted)
	            missing.Add("Multi View / Cardinal: wanted " + wanted + " cameras, " + live + " active");

	        string[] exrs = CryptomatteCapture.WrittenExrFilesStillOnDisk() ?? Array.Empty<string>();
	        report["exr_count"] = exrs.Length;
	        report["exr_files"] = exrs;
	        report["last_written_exr"] = CryptomatteCapture.LastWrittenExr ?? "";
	        report["dump_dir"] = Path.Combine(Application.persistentDataPath, "Cryptomatte");
	        if (exrs.Length == 0) missing.Add("Arm Capture then Write EXR (no cryptomatte_cam*.exr on disk)");

	        report["preview_path"] = CryptomatteCapture.LastPreviewPath ?? "";
	        report["preview_camera_count"] = CryptomatteCapture.PreviewCameraCount();
	        report["preview_view_camera"] = CryptomatteCapture.PreviewViewCameraIndex();

	        var cn = SD_ControlNetsList_UI.instance;
	        bool tap = cn != null && cn.HasActivatedCryptomatteTap();
	        report["cryptomatte_tap"] = tap;
	        string slotModel = "";
	        report["controlnet_unit_count"] = 0;
	        if (cn != null) {
	            try { report["controlnet_unit_count"] = cn.numTotalUnitsExisting(); } catch { /* */ }
	            try {
	                var u0 = cn.GetUnit(0);
	                if (u0 != null) slotModel = u0.currModelName() ?? "";
	            } catch { /* */ }
	        }
	        if (!tap) missing.Add("Activate a ControlNet unit with what-to-send Cryptomatte");

	        string cryptoSlotModel = slotModel;
	        if (cn != null) {
	            try {
	                int n = cn.numTotalUnitsExisting();
	                for (int i = 0; i < n; i++) {
	                    var u = cn.GetUnit(i);
	                    if (u == null || !u.isActivated || !u.IsCryptomatteWhatToSend()) continue;
	                    cryptoSlotModel = u.currModelName() ?? "";
	                    break;
	                }
	            } catch { /* */ }
	        }
	        report["cryptomatte_slot_model"] = cryptoSlotModel;
	        if (tap && (string.IsNullOrEmpty(cryptoSlotModel)
	                    || string.Equals(cryptoSlotModel, "None", StringComparison.OrdinalIgnoreCase)))
	            missing.Add("Pick a Forge ControlNet model on the Cryptomatte unit (model None does not send alwayson)");

	        var hub = StableDiffusion_Hub.instance;
	        bool canArt = false, canBg = false;
	        hub?.isCanGenerate(out canArt, out canBg);
	        report["can_gen_art"] = canArt;
	        report["sd_connected"] = Connection_MGR.is_sd_connected;
	        report["sd_checkpoint"] = SD_InputPanel_UI.instance?.models?.selectedModel_name ?? "";
	        if (!Connection_MGR.is_sd_connected) missing.Add("SD / Forge webui not connected");
	        if (tap && !canArt && Connection_MGR.is_sd_connected)
	            missing.Add("Gen Art still gated (checkpoint/busy/cooldown) even with Cryptomatte tap");

	        report["missing"] = missing.ToArray();
	        report["ready"] = missing.Count == 0;
	        return report;
	    }


	    // ---------------- helpers ----------------

	    static void DispatchSpzCmd(string method, JObject callParams, Action<object> ok, Action<string> fail){
	        var server = Addon_SocketServer.instance;
	        if (server == null){ fail("Addon_SocketServer not ready."); return; }
	        try {
	            JObject @params = callParams ?? new JObject();
	            if (Addon_SocketServer.DefersResponseUntilCryptomattePackIdle(method)) {
	                server.BeginCryptomattePackPublish(method, @params, result => FinishSpzCmdResult(result, ok, fail));
	                return;
	            }
	            var request = new JObject{
	                ["method"] = method,
	                ["params"] = @params,
	            };
	            JObject envelope = server.ProcessRequestDirect(request);
	            if (envelope == null){ fail("ProcessRequestDirect returned null."); return; }
	            if (envelope["error"] != null){
	                string msg = envelope["error"]?["message"]?.ToString()
	                             ?? envelope["error"]?.ToString()
	                             ?? "spz_cmd error";
	                fail(msg);
	                return;
	            }
	            FinishSpzCmdResult(envelope["result"], ok, fail);
	        } catch (Exception ex){
	            fail($"{ex.GetType().Name}: {ex.Message}");
	        }
	    }

	    static void FinishSpzCmdResult(object result, Action<object> ok, Action<string> fail){
	        if (result is JObject jo && jo["success"] != null && jo["success"].Type != JTokenType.Null
	            && jo["success"].Type != JTokenType.None) {
	            try {
	                if (!jo["success"].ToObject<bool>()) {
	                    fail(jo["error"]?.ToString() ?? "spz_cmd reported success:false");
	                    return;
	                }
	            } catch { /* non-bool success token — fall through */ }
	        }
	        ok(result != null ? result : new Dictionary<string, object>{ { "success", true } });
	    }

	    delegate bool NamedSelectFn<T>(T inst, string name, out string resolved, out string error);

	    static void ApplyNamedSelect<T>(JObject prms, string key, Dictionary<string, object> applied, List<string> errors,
	                                    System.Func<T> get, NamedSelectFn<T> select) where T : class {
	        string name = prms.Value<string>(key);
	        if (string.IsNullOrEmpty(name)) return;
	        T inst = get();
	        if (inst == null){ errors.Add(typeof(T).Name + " not ready"); return; }
	        if (!select(inst, name, out string resolved, out string err)){
	            errors.Add(err ?? (key + " select failed"));
	            return;
	        }
	        applied[key] = resolved;
	    }

	    static bool HasNum(JObject prms, string key){
	        return prms != null && prms[key] != null && prms[key].Type != JTokenType.Null;
	    }

	    static bool HasBool(JObject prms, string key){
	        return HasNum(prms, key); // JSON bool tokens are non-null here
	    }

	    static Dictionary<string, object> CollectSdGenSettings(){
	        var panel = SD_InputPanel_UI.instance;
	        if (panel == null) return null;

	        var cnModels = new List<string>();
	        var cnList = SD_ControlNetsList_UI.instance;
	        if (cnList != null){
	            for (int i = 0; i < cnList.numTotalUnitsExisting(); i++){
	                var u = cnList.GetUnit(i);
	                if (u == null) continue;
	                cnModels.Add(u.currModelName() ?? "None");
	            }
	        }

	        string ckpt = panel.models != null ? panel.models.selectedModel_name : "";
	        var prompts = StableDiffusion_Prompts_UI.instance;
	        bool canArt = false, canBg = false;
	        StableDiffusion_Hub.instance?.isCanGenerate(out canArt, out canBg);

	        return new Dictionary<string, object>{
	            { "sd_checkpoint", ckpt },
	            { "sd_vae", panel.sd_vae != null ? panel.sd_vae.selectedVAE_name : "" },
	            { "sd_sampler", panel.samplers != null ? panel.samplers.selectedSampler_name : "" },
	            { "sd_scheduler", panel.scheduler != null ? panel.scheduler.selectedScheduler_name : "" },
	            { "sd_steps", panel.sampleSteps_slider != null ? panel.sampleSteps_slider.value : 0f },
	            { "sd_cfg_scale", panel.CFG_scale_slider != null ? panel.CFG_scale_slider.value : 0f },
	            { "sd_seed", panel.seed_intField != null ? panel.seed_intField.recentVal : 0 },
	            { "sd_width", panel.width },
	            { "sd_height", panel.height },
	            { "positive_prompt", prompts != null ? prompts.positivePrompt : "" },
	            { "negative_prompt", prompts != null ? prompts.negativePrompt : "" },
	            { "controlnet_models", cnModels },
	            { "controlnet_units", cnList != null ? cnList.CollectLiveUnitWirePreview() : new List<Dictionary<string, object>>() },
	            { "can_gen_art", canArt },
	            { "can_gen_bg", canBg },
	            { "klein_checkpoint", SD_OptionsPacket.CheckpointNeedsKleinModules(ckpt) },
	            // Legacy bypass: Klein checkpoint selected (structure fail-closed on generate).
	            { "klein_gen_art_bypass", StableDiffusion_Hub.IsActiveCheckpointKlein() },
	            // Ready = Klein + depth RT warm (cheap). Payload still CanCaptureMeshDepth fail-closed.
	            { "klein_structure_ready",
	                StableDiffusion_Hub.IsActiveCheckpointKlein()
	                && SD_KleinStructureChannel.HasMeshDepthRt() },
	            { "klein_depth_rt_warm", SD_KleinStructureChannel.HasMeshDepthRt() },
	            { "klein_img2img_from_cn",
	                StableDiffusion_Hub.IsActiveCheckpointKlein()
	                && SD_ControlNetsList_UI.instance != null
	                && SD_ControlNetsList_UI.instance.HasKleinImg2ImgInitSource() },
	            { "klein_structure_channel", SD_KleinStructureChannel.AlwaysOnScriptName },
	            { "klein_refcontrol_lora", SD_KleinStructureChannel.RefControlLoraName },
	            { "klein_last_reject_reason", KleinStructureTrace.LastRejectReason },
	            { "klein_structure_trace", KleinStructureTrace.SnapshotOrNull() },
	            { "controlnet_forge_wire_last", ControlNetForgeTrace.LastSentSnapshotOrNull() },
	            { "controlnet_forge_wire_trace", ControlNetForgeTrace.SnapshotOrNull() },
	        };
	    }

	    static float ReadFloat(JObject prms, string key, float fallback){
	        if (prms == null){ return fallback; }
	        JToken tok = prms[key];
	        if (tok == null || tok.Type == JTokenType.Null){ return fallback; }
	        try{ return tok.Value<float>(); }catch (Exception){ return fallback; }
	    }
	}
}//end namespace
