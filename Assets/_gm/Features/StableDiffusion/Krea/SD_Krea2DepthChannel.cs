using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Krea-2 mesh depth at generation resolution via Patil depth-control LoRA (not Union-Pro).
	/// The init plate is the traditional depth RT: cameras that are active in the hierarchy,
	/// each at the perspective-center pin stored on that camera.
	/// Forge applies the LoRA from <c>models/Lora</c>; weights are also kept under ControlNet/Krea2.
	/// </summary>
	public static class SD_Krea2DepthChannel {
	    public const string DepthLoRAStem = "depth-control-lora";
	    public const string DepthLoRAFileName = DepthLoRAStem + ".safetensors";
	    public const float DefaultDepthLoRAWeight = 1f;
	    /// <summary>Patil / SPZ probe default for depth-structure img2img (see compare notes).</summary>
	    public const float DefaultDepthImg2ImgDenoise = 0.45f;

	    /// <summary>Forge loads LoRAs from models/Lora (or loras), not from the ControlNet tree.</summary>
	    public static bool ForgeLoadsLoRAFromSubdir(string subRel){
	        if (string.IsNullOrEmpty(subRel)) return false;
	        string n = subRel.Replace('\\', '/').Trim('/').ToLowerInvariant();
	        return n == "lora" || n == "loras" || n.EndsWith("/lora") || n.EndsWith("/loras");
	    }

	    public static bool IsDepthLoRAInstalled(){
	        string[] folders = { "Lora", "loras" };
	        for (int i = 0; i < folders.Length; i++){
	            if (!ForgeLoadsLoRAFromSubdir(folders[i])) continue;
	            if (TryResolveUnderForgeSubdir(folders[i], DepthLoRAFileName, out _))
	                return true;
	        }
	        return false;
	    }

	    public static bool TryResolveDepthLoRAPath(out string absolutePath){
	        absolutePath = "";
	        if (TryResolveUnderForgeSubdir("ControlNet/Krea2", DepthLoRAFileName, out absolutePath))
	            return true;
	        if (TryResolveUnderForgeSubdir("Lora", DepthLoRAFileName, out absolutePath))
	            return true;
	        if (TryResolveUnderForgeSubdir("loras", DepthLoRAFileName, out absolutePath))
	            return true;
	        return false;
	    }

	    /// <summary>
	    /// Sysinfo Data path is usually the WebUI root (<c>…/neo</c>). Forge stores weights under <c>models/</c>.
	    /// Some installs report the models folder itself as the data path.
	    /// </summary>
	    public static string FileUnderModels(string subRel, string fileName){
	        string rel = NormalizedSubdir(subRel);
	        return Path.Combine("models", rel, fileName ?? "");
	    }

	    /// <summary>Paths to try, models-root first, then a data path that already is the models folder.</summary>
	    public static string[] CandidateWeightPaths(string dataPath, string subRel, string fileName){
	        string root = (dataPath ?? "").Replace('/', Path.DirectorySeparatorChar)
	            .TrimEnd(Path.DirectorySeparatorChar);
	        string rel = NormalizedSubdir(subRel);
	        string name = fileName ?? "";
	        string underModels = Path.Combine(root, "models", rel, name);
	        string leaf = Path.GetFileName(root);
	        if (string.Equals(leaf, "models", StringComparison.OrdinalIgnoreCase)){
	            string direct = Path.Combine(root, rel, name);
	            if (!string.Equals(direct, underModels, StringComparison.OrdinalIgnoreCase))
	                return new[]{ underModels, direct };
	        }
	        return new[]{ underModels };
	    }

	    static string NormalizedSubdir(string subRel){
	        string rel = (subRel ?? "").Replace('\\', '/').Trim('/');
	        return rel.Replace('/', Path.DirectorySeparatorChar);
	    }

	    static bool TryResolveUnderForgeSubdir(string subRel, string fileName, out string absolutePath){
	        absolutePath = "";
	        if (!SD_SysInfo_MGR.TryGetSdDataPath(out string dataPath)) return false;
	        string[] candidates = CandidateWeightPaths(dataPath, subRel, fileName);
	        for (int i = 0; i < candidates.Length; i++){
	            if (!File.Exists(candidates[i])) continue;
	            absolutePath = candidates[i];
	            return true;
	        }
	        return false;
	    }

	    /// <summary>
	    /// Redo at 0 means "return the init unchanged." The init here is the depth plate, so that
	    /// would send a gray image. Use the depth default unless the user raised redo above zero.
	    /// </summary>
	    public static float ResolveImg2ImgDenoise(float redo){
	        if (redo <= 0.01f) redo = DefaultDepthImg2ImgDenoise;
	        return Mathf.Clamp(redo, 0.15f, 0.85f);
	    }

	    public static void AppendDepthLoRAToPrompt(ref string positive, float weight = DefaultDepthLoRAWeight){
	        if (positive == null) positive = "";
	        string tag = $"<lora:{DepthLoRAStem}:{weight:0.##}>";
	        if (positive.IndexOf("<lora:" + DepthLoRAStem, StringComparison.OrdinalIgnoreCase) >= 0)
	            return;
	        positive = $"{tag} {positive}".Trim();
	    }

	    public static bool CanCaptureMeshDepth() => SD_KleinStructureChannel.CanCaptureMeshDepth();

	    public static bool TryCaptureMeshDepthDisposable(out Texture2D depthRgba, out string failReason){
	        return SD_KleinStructureChannel.TryCaptureMeshDepthDisposable(out depthRgba, out failReason);
	    }

	    /// <summary>True when Krea-2 checkpoint + depth LoRA on disk can drive Gen Art from mesh depth.</summary>
	    public static bool IsGenArtDepthRouteReady(string checkpointName){
	        return SD_OptionsPacket.CheckpointLooksKrea2(checkpointName) && IsDepthLoRAInstalled();
	    }

	    /// <summary>
	    /// Only projection Gen Art replaces the init with the depth plate.
	    /// Color, Where Empty, and the other modes keep the painted picture.
	    /// </summary>
	    public static bool ShouldUseDepthPlateInit(WorkflowRibbon_CurrMode mode){
	        return mode == WorkflowRibbon_CurrMode.ProjectionsMasking;
	    }

	    /// <summary>
	    /// Krea-2 Edit accepts extra images through ImageStitch while img2img init stays the depth plate.
	    /// The extra image is an activated ControlNet unit set to None with a Custom File loaded.
	    /// No extra file means depth-only, unchanged.
	    /// </summary>
	    public static bool TryAttachReferenceImage(Dictionary<string, AlwaysOn_Value> alwayson){
	        if (alwayson == null) return false;
	        var list = SD_ControlNetsList_UI.instance;
	        if (list == null) return false;
	        if (!list.TryGetDisposableKleinImg2ImgInitForLabel("CustomFile", out Texture2D tex, out _)
	            || tex == null)
	            return false;
	        try {
	            string b64 = TextureTools_SPZ.TextureToBase64(tex);
	            if (string.IsNullOrEmpty(b64)) return false;
	            alwayson[SD_KleinStructureChannel.AlwaysOnScriptName] =
	                ImageStitch_AlwaysOnArgs.FromReferenceBase64(b64, 1024);
	            return true;
	        } finally {
	            UnityEngine.Object.Destroy(tex);
	        }
	    }
	}
}
