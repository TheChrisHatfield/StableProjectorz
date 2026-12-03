using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace spz {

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
