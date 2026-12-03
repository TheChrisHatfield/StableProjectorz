namespace spz {

	/// <summary>
	/// Rich-text body for the version popup "CURRENT FEATURES" view (footer Updates).
	/// Source of truth for what the installed build includes - not a changelog.
	/// </summary>
	public static class VersionPopup_CurrentFeatures {

		const string B = "\u2022";

		static string Bullet(string line) =>
			$"<b>{B}</b> <indent=2%>{line}</indent>";

		/// <summary>TMP rich text shown under CURRENT FEATURES when the user is on this build.</summary>
		public static string RichText {
			get {
				return string.Join("\n", new[] {
					"<b>Core workflow:</b>",
					Bullet("Collaborative artist-driven 3D texturing powered by neural networks (Stable Diffusion)"),
					Bullet("Import meshes (OBJ / FBX / GLB), multi-UDIM UV paint targets, and export textured 3D"),
					Bullet("Multi-view / multi-camera projection painting into UV accumulation with depth-aware bake"),
					Bullet("Inpaint masks, projection masks, ControlNet, and ShadowR delighting helpers"),
					Bullet("View and icon upscale paths (including x2 / x4 on projection icons)"),
					"",
					"<b>Paint tab:</b>",
					Bullet("Krita-style Layers, Brush (size / hardness / custom alphas), Color, and Brush Presets"),
					Bullet("Layer stack paint with visibility, smudge / erase routing, and stroke undo"),
					Bullet("Palette load from ACO / ASE / GPL; ABR brush alpha import"),
					Bullet("Tablet / pen pressure unified with mouse via the shared input layer"),
					"",
					"<b>AI image generation (Forge Neo):</b>",
					Bullet("Local Forge Neo backend (SERV, default port 7860) with classic Forge model/venv bundling on full installs"),
					Bullet("Modern model families: SD 1.5, SDXL (+ refiner), FLUX.1 / FLUX.2-klein, Mugen, Chroma, Lumina, Z-Image-Turbo, Anima, Wan 2.1, Qwen-Image, Krea-2, ERNIE-Image, PiD, and related Neo paths"),
					Bullet("Prompt / camera / mask GenData archive so generations can be reloaded with their POV state"),
					"",
					"<b>3D generation:</b>",
					Bullet("Gen3D mode: prompt/image → mesh via catalog generators (e.g. Trellis / Hunyuan)"),
					Bullet("Dynamic generator parameter UI from the WebUI handshake"),
					Bullet("Download Manager 2 floating hub - catalog Download still uses today's row flow; the dock observes jobs, bats, and SERV for Gen3D packs"),
					"",
					"<b>Viewport & cameras:</b>",
					Bullet("View / depth / content / normals / vertex-color cameras for SD payloads"),
					Bullet("Camera pins and middle-mouse perspective-center pan"),
					Bullet("Mesh click-select via mesh-ID picking"),
					"",
					"<b>Themes & chrome:</b>",
					Bullet("Builtin StableProjectorz UI plus Nomad theme (BoundChrome gated apply / restore)"),
					Bullet("Command ribbon, settings, help tips, and footer catalogue / updates / settings controls"),
					"",
					"<b>Automation & agents:</b>",
					Bullet("Blender-style Add-on Manager (zip install, enable / disable)"),
					Bullet("Python TCP JSON-RPC API on port 5555 (spz.py) and HTTP REST API on port 5557"),
					Bullet("SPZ MCP add-on - opt-in loopback agent bridge for spz-mcp / LLM tool control of the live session"),
					Bullet("FastPath commands, agent-bridge settings RPCs, and add-on-driven dynamic UI"),
					"",
					"<b>Bundled add-ons (10):</b>",
					Bullet("Multi View Z - orbit view cameras around selection (subject stays still)"),
					Bullet("Viewport Axis Gizmo - on-viewport axis snap"),
					Bullet("FULL/SRN Viewport - fullscreen / screen view next to Gen Art"),
					Bullet("Nomad Theme - Nomad palette, scales, strip icons, ribbon icon-only"),
					Bullet("Texture Synthesis (SDXL LoRA) - PBR map buttons, UV export, DCC pack"),
					Bullet("Gen Complete Audio - sound when SD generation finishes"),
					Bullet("SPZ GO - Blender exchange + auto-install bridge; Painter and ZBrush packages included"),
					Bullet("SPZ MCP - Listen / port / token for external agents (spz-mcp)"),
					Bullet("Cloud Inference - Generate via cloud GPUs through a local Forge-compatible shim"),
					Bullet("GPU Flow - adaptive NVML pacing for the Python add-on server"),
				});
			}
		}
	}
}
