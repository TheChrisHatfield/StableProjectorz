using UnityEngine;

namespace spz {

	/// <summary>
	/// Hover copy for Model / VAE / sampler / scheduler / refresh, keyed to the live checkpoint
	/// family (Forge Neo adaptive stack). Spec: docs/specs/forge-neo-swap/spec.md.
	/// </summary>
	public static class SdAdaptiveStackTooltips {

	    public const string RefreshTip =
	        "Ask Forge to rescan checkpoints, VAEs, samplers, and schedulers. The checkpoint you already picked stays until you change it.";

	    public static void Bind(GameObject go, string message){
	        if (go == null || string.IsNullOrWhiteSpace(message)) return;
	        // TMP_Dropdown caption Label sits on top of the root Image and receives pointer
	        // enter. Authored tips are on that Label. Binding only the dropdown root never shows.
	        var tip = go.GetComponentInChildren<CanShowTooltip_UI>(false);
	        if (tip == null) {
	            Transform label = go.transform.Find("Label");
	            GameObject host = label != null ? label.gameObject : go;
	            tip = host.AddComponent<CanShowTooltip_UI>();
	        }
	        tip.SetHoverDelayBeforeShow(0.1f);
	        tip.set_overrideMessage(message.Trim());
	    }

	    public static void ApplyLive(string checkpointName){
	        SD_Neural_Models.instance?.BindAdaptiveHoverTips(checkpointName);
	        SD_VAE.instance?.BindAdaptiveHoverTip(Vae(checkpointName));
	        SD_Samplers.instance?.BindAdaptiveHoverTip(Sampler(checkpointName));
	        SD_Scheduler.instance?.BindAdaptiveHoverTip(Scheduler(checkpointName));
	    }

	    public static string Model(string checkpointName){
	        if (SD_OptionsPacket.CheckpointLooksFlux1Kontext(checkpointName))
	            return "FLUX.1 Kontext (edit / multi-image). This pick sets Euler, Simple, ae.safetensors, CFG 1, and 20 steps. Mesh lock is Union-Pro depth — not SDXL ControlNet.";
	        if (SD_OptionsPacket.CheckpointLooksFlux1Schnell(checkpointName))
	            return "FLUX.1 schnell (few-step). Keep Euler, Simple, CFG 1, and 4 steps. Mesh lock is Union-Pro depth.";
	        if (SD_OptionsPacket.CheckpointLooksFlux1(checkpointName))
	            return "FLUX.1-dev. This pick sets Euler, Simple, ae.safetensors, CFG 1, and 20 steps. Mesh lock is Union-Pro depth — not SDXL ControlNet.";
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return "Flux.2 Klein. This pick sets Euler, Simple, CFG 1, 4 steps, and the Klein VAE + text-encoder modules.";
	        if (SD_OptionsPacket.CheckpointLooksKrea2(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksQwenImage(checkpointName))
	            return "Krea / Qwen Image. This pick sets Euler, Simple, CFG 1, 8 steps, and qwen_image VAE.";
	        if (SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName))
	            return "FLUX.2-dev. This pick sets Euler, Simple, CFG 3.5, and 20 steps. Mesh lock is Fun-Union ControlNet.";
	        if (ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName))
	            return "SDXL checkpoint. Pair with XL depth ControlNet (CTRL NETS tab). Usual recipe: DPM++ 2M, Karras, ~30 steps, CFG ~7.";
	        return "Checkpoint for Gen Art. Flux / Kontext / Klein use Euler + Simple. SDXL uses DPM++ 2M + Karras and XL depth ControlNet.";
	    }

	    public static string Vae(string checkpointName){
	        if (SD_OptionsPacket.CheckpointLooksFlux1(checkpointName))
	            return "FLUX.1 / Kontext decode with ae.safetensors (Automatic still maps to ae). Leave Klein (flux2_klein) and Qwen (qwen_image) VAEs for those families.";
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return "Klein needs its own VAE (flux2_klein_4b_vae). ae.safetensors is the FLUX.1 / Kontext file, not this one.";
	        if (SD_OptionsPacket.CheckpointLooksKrea2(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksQwenImage(checkpointName))
	            return "Krea / Qwen Image decode with qwen_image VAE. ae.safetensors is the FLUX.1 / Kontext file.";
	        if (ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName))
	            return "SDXL often works with None or Automatic. A custom VAE is optional if colors look washed out.";
	        return "VAE is the image decoder for this checkpoint. FLUX.1 / Kontext: ae.safetensors. Klein: flux2_klein. Krea/Qwen: qwen_image. SDXL: None/Automatic is usually enough.";
	    }

	    public static string Sampler(string checkpointName){
	        if (SD_OptionsPacket.UsesEulerFlowRecipe(checkpointName))
	            return "Keep Euler for Flux / Kontext / Klein / Krea. DPM++ 2M with a Karras schedule flattens mesh depth into a silhouette.";
	        if (ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName))
	            return "SDXL usual sampler is DPM++ 2M. Euler is the Flux / Kontext recipe.";
	        return "How the denoiser walks from noise to the image. Flux families want Euler. SDXL wants DPM++ 2M.";
	    }

	    public static string Scheduler(string checkpointName){
	        if (SD_OptionsPacket.UsesEulerFlowRecipe(checkpointName))
	            return "Keep Simple for Flux / Kontext (the list may show it as 'simple'). Karras is the SDXL schedule and will flatten depth on this family.";
	        if (ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName))
	            return "SDXL usual schedule is Karras. Simple is the Flux / Kontext schedule.";
	        return "The noise timetable for the sampler. Flux families want Simple. SDXL wants Karras.";
	    }
	}
}
