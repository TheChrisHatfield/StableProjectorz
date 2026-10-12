using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System;

namespace spz {

	//For example, after sending GET at the start of the app,
	//to find out what model is actually being used in web-ui.
	[Serializable]
	public class SD_OptionsPacket{
	    public string sd_model_checkpoint; //currently used neural net (base model) for stable diffusion. For example "ema-pruned-1.5"
	    public string sd_vae;
	    /// <summary>Classic A1111/Forge only. Neo has no such opt — must not be POSTed (KeyError).</summary>
	    public string hires_fix_refiner_pass;
	    public string upscaler_for_img2img;
	    public bool tiling;
	    /// <summary>Forge Neo extra weights (text encoder / VAE). Required for Flux.2 Klein.</summary>
	    public string[] forge_additional_modules;
	    //there are a lot more fields, see GET /sdapi/v1/options

	    public const string KleinTextEncoderModule = "qwen3_4b_flux2_klein.safetensors";
	    public const string KleinVaeModule = "flux2_klein_4b_vae.safetensors";
	    public const string Krea2TextEncoderModule = "qwen3vl_4b_fp8_scaled.safetensors";
	    public const string Krea2VaeModule = "qwen_image_vae.safetensors";
	    public const string Flux1ClipModule = "clip_l.safetensors";
	    public const string Flux1T5Module = "t5xxl_fp8_e4m3fn_scaled.safetensors";
	    public const string Flux1VaeModule = "ae.safetensors";

	    public static bool CheckpointNeedsKrea2Modules(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Krea2)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.Krea2)) return false;
	        return CheckpointLooksKrea2(checkpointName);
	    }

	    public static bool CheckpointNeedsKleinModules(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        var arch = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        // A header that is not Flux.2 is a different family, even if the file was renamed to "klein".
	        if (arch.kind != ForgeNeoUnetArchitecture.Kind.Unknown
	            && arch.kind != ForgeNeoUnetArchitecture.Kind.Flux2)
	            return false;
	        // This Forge build's only Flux.2 classes are Klein 4B (3072) and 9B (4096).
	        // Both need the external Qwen stack. The filename is not part of that decision.
	        // Width 0 means the header shapes were not read.
	        if (arch.kind == ForgeNeoUnetArchitecture.Kind.Flux2 && arch.ditHidden != 0)
	            return arch.ditHidden == 3072 || arch.ditHidden == 4096;
	        string n = checkpointName.ToLowerInvariant();
	        // Unread width: Klein and a bare flux2 name share the family token.
	        // "klein" must be its own token so "notklein" does not match.
	        bool hasKlein = SD_VAE.VaeLabelContainsToken(n, "klein");
	        bool hasFlux2 = SD_VAE.VaeLabelContainsToken(n, "flux2")
	            || SD_VAE.VaeLabelContainsToken(n, "flux-2")
	            || SD_VAE.VaeLabelContainsToken(n, "flux.2");
	        if (arch.kind == ForgeNeoUnetArchitecture.Kind.Flux2)
	            return hasKlein;
	        return hasKlein && hasFlux2;
	    }

	    /// <summary>FLUX.1 / schnell / dev (not Flux.2, not Klein). Keys first, then filename.</summary>
	    public static bool CheckpointLooksFlux1(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (CheckpointNeedsKleinModules(checkpointName)) return false;
	        var k = ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName);
	        if (k == ForgeNeoUnetArchitecture.Kind.Flux2) return false;
	        if (k == ForgeNeoUnetArchitecture.Kind.Flux1 || k == ForgeNeoUnetArchitecture.Kind.SvdqFlux)
	            return true;
	        if (k != ForgeNeoUnetArchitecture.Kind.Unknown) return false;
	        if (CheckpointLooksFlux2DevByFileName(checkpointName)) return false;
	        return CheckpointLooksFlux1ByFileName(checkpointName);
	    }

	    static bool CheckpointLooksFlux1ByFileName(string checkpointName){
	        string n = checkpointName.ToLowerInvariant().Replace('\\', '/');
	        return SD_VAE.VaeLabelContainsToken(n, "flux.1")
	            || SD_VAE.VaeLabelContainsToken(n, "flux1")
	            || SD_VAE.VaeLabelContainsToken(n, "flux-1");
	    }

	    static bool CheckpointLooksFlux2DevByFileName(string checkpointName){
	        string n = checkpointName.ToLowerInvariant();
	        return SD_VAE.VaeLabelContainsToken(n, "flux2")
	            || SD_VAE.VaeLabelContainsToken(n, "flux-2")
	            || SD_VAE.VaeLabelContainsToken(n, "flux.2");
	    }

	    public static bool CheckpointLooksFlux2Dev(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (CheckpointNeedsKleinModules(checkpointName)) return false;
	        var k = ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName);
	        if (k == ForgeNeoUnetArchitecture.Kind.Flux2) return true;
	        if (k != ForgeNeoUnetArchitecture.Kind.Unknown) return false;
	        return CheckpointLooksFlux2DevByFileName(checkpointName);
	    }

	    static bool KeyKindIs(string checkpointName, ForgeNeoUnetArchitecture.Kind want){
	        return ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName) == want;
	    }

	    static bool KeyKindKnownNot(string checkpointName, ForgeNeoUnetArchitecture.Kind want){
	        var k = ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName);
	        return k != ForgeNeoUnetArchitecture.Kind.Unknown && k != want;
	    }

	    public static bool CheckpointLooksChroma(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Chroma)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.Chroma)) return false;
	        string n = checkpointName.ToLowerInvariant().Replace('\\', '/');
	        if (n.Contains("chromatic")) return false;
	        return n.Contains("chroma");
	    }

	    public static bool CheckpointLooksSvdqFlux(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.SvdqFlux)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.SvdqFlux)) return false;
	        string n = checkpointName.ToLowerInvariant();
	        return n.Contains("svdq") || n.Contains("nunchaku");
	    }

	    public static bool CheckpointLooksInstantXControlNetHost(string checkpointName){
	        var a = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        if (a.IsInstantXControlNetHost) return true;
	        if (a.kind != ForgeNeoUnetArchitecture.Kind.Unknown) return false;
	        return (CheckpointLooksFlux1ByFileName(checkpointName)
	                && !CheckpointNeedsKleinModules(checkpointName)
	                && !CheckpointLooksFlux2DevByFileName(checkpointName))
	               || CheckpointLooksChroma(checkpointName)
	               || CheckpointLooksSvdqFlux(checkpointName);
	    }

	    public static bool CheckpointLooksLumina2(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Lumina2)
	            && !CheckpointLooksZImageByFileName(checkpointName))
	            return true;
	        if (ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName) != ForgeNeoUnetArchitecture.Kind.Unknown
	            && !KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Lumina2))
	            return false;
	        if (CheckpointLooksZImageByFileName(checkpointName)) return false;
	        return checkpointName.ToLowerInvariant().Contains("lumina");
	    }

	    static bool CheckpointLooksZImageByFileName(string checkpointName){
	        string n = checkpointName.ToLowerInvariant().Replace('\\', '/');
	        return n.Contains("z-image") || n.Contains("z_image") || n.Contains("zimage");
	    }

	    public static bool CheckpointLooksZImage(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Lumina2)
	            && CheckpointLooksZImageByFileName(checkpointName))
	            return true;
	        if (ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName) != ForgeNeoUnetArchitecture.Kind.Unknown)
	            return CheckpointLooksZImageByFileName(checkpointName)
	                   && KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Lumina2);
	        return CheckpointLooksZImageByFileName(checkpointName);
	    }

	    public static bool CheckpointLooksWan(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Wan)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.Wan)) return false;
	        string n = checkpointName.ToLowerInvariant().Replace('\\', '/');
	        return n.Contains("wan2") || n.Contains("wan-2") || n.Contains("wan.2")
	               || n.Contains("wan2.1") || n.Contains("wan2.2") || n.Contains("wan-ai");
	    }

	    public static bool CheckpointLooksAnima(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Anima)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.Anima)) return false;
	        string n = checkpointName.ToLowerInvariant();
	        if (n.Contains("animation")) return false;
	        return SD_VAE.VaeLabelContainsToken(n, "anima");
	    }

	    public static bool CheckpointLooksErnieImage(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Ernie)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.Ernie)) return false;
	        return checkpointName.ToLowerInvariant().Contains("ernie");
	    }

	    /// <summary>
	    /// The selected dropdown entry is a LoRA file, not a base checkpoint.
	    /// Header keys win over the filename, so a glued title like Krea2VividlySurreal
	    /// is not sent to Forge as the UNet.
	    /// </summary>
	    public static bool CheckpointFileIsNetworkLoRA(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        return ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName)
	            == ForgeNeoUnetArchitecture.Kind.NetworkLoRA;
	    }

	    /// <summary>
	    /// bitsandbytes NF4 checkpoint. Forge Neo has no loader for
	    /// <c>quant_state.bitsandbytes__nf4</c>, so the packed width becomes the Flux hidden size.
	    /// </summary>
	    public static bool CheckpointFileIsBitsAndBytesNf4(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        var k = ForgeNeoCheckpointRouter.TryClassifyKeys(checkpointName);
	        if (k == ForgeNeoUnetArchitecture.Kind.BitsAndBytesNf4) return true;
	        if (k != ForgeNeoUnetArchitecture.Kind.Unknown) return false;
	        string n = checkpointName.ToLowerInvariant();
	        return SD_VAE.VaeLabelContainsToken(n, "nf4")
	            && (SD_VAE.VaeLabelContainsToken(n, "bnb") || n.Contains("bitsandbytes"));
	    }

	    public static string BitsAndBytesNf4SelectedAsCheckpointMessage(string checkpointName){
	        string stem = CheckpointStem(checkpointName);
	        if (string.IsNullOrEmpty(stem)) stem = "This file";
	        return stem + " was skipped on purpose. It is a bitsandbytes NF4 file, which Forge cannot load. This is not an error. Choose an FP8 or FP16 Flux checkpoint instead.";
	    }

	    /// <summary>
	    /// This Forge build's Flux.2 classes are Klein 4B (3072) and 9B (4096).
	    /// A wider header, such as FLUX.2-dev at 6144, matches neither class.
	    /// Width 0 means the header was not read, so the file is left alone.
	    /// </summary>
	    public static bool CheckpointFileIsUnsupportedFlux2Width(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        var arch = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        if (arch.kind != ForgeNeoUnetArchitecture.Kind.Flux2) return false;
	        if (arch.ditHidden == 0) return false;
	        return arch.ditHidden != 3072 && arch.ditHidden != 4096;
	    }

	    public static string UnsupportedFlux2WidthMessage(string checkpointName){
	        string stem = CheckpointStem(checkpointName);
	        if (string.IsNullOrEmpty(stem)) stem = "This file";
	        int hidden = ForgeNeoCheckpointRouter.TryClassify(checkpointName).ditHidden;
	        return stem + " was skipped on purpose. It is a Flux.2 file with hidden size " + hidden
	            + ". This Forge build only loads Flux.2 Klein 4B (3072) and 9B (4096). This is not an error. Choose flux-2-klein-4b instead.";
	    }

	    public static string NetworkLoRASelectedAsCheckpointMessage(string checkpointName){
	        string stem = CheckpointStem(checkpointName);
	        if (string.IsNullOrEmpty(stem)) stem = "This file";
	        return stem + " is a LoRA, not a checkpoint. Select the base model "
	            + "(for Krea-2, the turbo or raw checkpoint) and add <lora:" + stem
	            + ":1> to the prompt. Forge loads LoRAs from models/Lora, not from the checkpoint folder.";
	    }

	    static string CheckpointStem(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return "";
	        string stem = checkpointName.Replace('\\', '/');
	        int slash = stem.LastIndexOf('/');
	        if (slash >= 0 && slash < stem.Length - 1) stem = stem.Substring(slash + 1);
	        if (stem.EndsWith(".safetensors", StringComparison.OrdinalIgnoreCase))
	            stem = stem.Substring(0, stem.Length - ".safetensors".Length);
	        else if (stem.EndsWith(".ckpt", StringComparison.OrdinalIgnoreCase))
	            stem = stem.Substring(0, stem.Length - ".ckpt".Length);
	        return stem;
	    }

	    public static bool CheckpointLooksKrea2(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.Krea2)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.Krea2)) return false;
	        string n = checkpointName.ToLowerInvariant().Replace('\\', '/');
	        // Civitai titles glue the family to the rest ("krea2" then a letter).
	        // A header that is only LoRA deltas is Kind.NetworkLoRA and blocks this guess.
	        if (FileStemStartsWithFamily(n, "krea2")) return true;
	        return SD_VAE.VaeLabelContainsToken(n, "krea-2")
	            || SD_VAE.VaeLabelContainsToken(n, "krea2")
	            || SD_VAE.VaeLabelContainsToken(n, "krea.2")
	            || SD_VAE.VaeLabelContainsToken(n, "krea_2");
	    }

	    /// <summary>
	    /// True when the filename stem starts with <paramref name="family"/>.
	    /// A following letter is a glued title. A following digit is a different name (krea20).
	    /// </summary>
	    static bool FileStemStartsWithFamily(string checkpointName, string family){
	        if (string.IsNullOrEmpty(checkpointName) || string.IsNullOrEmpty(family)) return false;
	        string stem = checkpointName;
	        int slash = stem.LastIndexOf('/');
	        if (slash >= 0 && slash < stem.Length - 1) stem = stem.Substring(slash + 1);
	        if (stem.EndsWith(".safetensors", StringComparison.Ordinal))
	            stem = stem.Substring(0, stem.Length - ".safetensors".Length);
	        else if (stem.EndsWith(".ckpt", StringComparison.Ordinal))
	            stem = stem.Substring(0, stem.Length - ".ckpt".Length);
	        if (!stem.StartsWith(family, StringComparison.Ordinal)) return false;
	        if (stem.Length == family.Length) return true;
	        return !char.IsDigit(stem[family.Length]);
	    }

	    public static bool CheckpointLooksQwenImage(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.QwenImage)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.QwenImage)) return false;
	        string n = checkpointName.ToLowerInvariant().Replace('\\', '/');
	        if (n.Contains("qwen3")) return false;
	        return n.Contains("qwen-image") || n.Contains("qwen_image") || n.Contains("qwenimage");
	    }

	    public static bool CheckpointLooksPiD(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (KeyKindIs(checkpointName, ForgeNeoUnetArchitecture.Kind.PiD)) return true;
	        if (KeyKindKnownNot(checkpointName, ForgeNeoUnetArchitecture.Kind.PiD)) return false;
	        string n = checkpointName.ToLowerInvariant().Replace('\\', '/');
	        return n.Contains("pid-") || n.Contains("pid_") || n.Contains("/pid/")
	               || n.Contains("pid1") || (n.Contains("nvidia") && n.Contains("pid"));
	    }

	    public static bool CheckpointLooksForgeDitWithoutInstantXCn(string checkpointName){
	        var a = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        if (a.IsDitWithoutInstantXCn) return true;
	        if (a.kind != ForgeNeoUnetArchitecture.Kind.Unknown) return false;
	        return CheckpointLooksLumina2(checkpointName)
	               || CheckpointLooksZImage(checkpointName)
	               || CheckpointLooksWan(checkpointName)
	               || CheckpointLooksAnima(checkpointName)
	               || CheckpointLooksErnieImage(checkpointName)
	               || CheckpointLooksKrea2(checkpointName)
	               || CheckpointLooksQwenImage(checkpointName)
	               || CheckpointLooksPiD(checkpointName);
	    }

	    /// <summary>
	    /// Forge sets <c>dynamic_args.kontext</c> when the checkpoint path contains "kontext".
	    /// ImageStitch refs and img2img init are copied into the transformer. Clay ContentCam
	    /// as a ref reconstructs the orange mesh; mesh lock is Union-Pro Depth, not ContentCam.
	    /// </summary>
	    public static bool CheckpointLooksFlux1Kontext(string checkpointName){
	        if (!CheckpointLooksFlux1(checkpointName)) return false;
	        return SD_VAE.VaeLabelContainsToken(checkpointName, "kontext");
	    }

	    /// <summary>Distilled FLUX.1 schnell — Forge sampling must stay CFG 1 / few steps.</summary>
	    public static bool CheckpointLooksFlux1Schnell(string checkpointName){
	        if (!CheckpointLooksFlux1(checkpointName)) return false;
	        // "notschnell" contains the letters but is not the distilled stack.
	        return SD_VAE.VaeLabelContainsToken(checkpointName, "schnell");
	    }

	    /// <summary>
	    /// InstantX Union-Pro + leftover SD1.5 sliders (CFG 7.5 / 30 steps) reconstructs the clay
	    /// ContentCam instead of painting from the prompt. Schnell: CFG 1, steps 1–8.
	    /// Dev / Kontext: CFG 1 (distilled guidance is already ~3.5).
	    /// </summary>
	    /// <summary>
	    /// DPM++ 2M's automatic schedule is Karras. On Flux, Klein, Krea, and Anima that schedule
	    /// locks the depth image, so the mesh comes back as a flat silhouette. Euler is left alone.
	    /// SDXL keeps DPM++ 2M.
	    /// </summary>
	    public static bool TryUseFlowFamilySampler(string checkpointName, ref string sampler, ref string scheduler){
	        if (!UsesEulerFlowRecipe(checkpointName)) return false;
	        if (SamplerIsFluxFlow(sampler) && !SchedulerIsKarras(scheduler)) return false;
	        sampler = "Euler";
	        scheduler = "Simple";
	        return true;
	    }

	    public static bool UsesEulerFlowRecipe(string checkpointName){
	        return CheckpointLooksFlux1(checkpointName)
	            || CheckpointLooksInstantXControlNetHost(checkpointName)
	            || CheckpointNeedsKleinModules(checkpointName)
	            || CheckpointLooksForgeDitWithoutInstantXCn(checkpointName)
	            || CheckpointLooksZImage(checkpointName);
	    }

	    static bool SamplerIsFluxFlow(string sampler){
	        if (string.IsNullOrEmpty(sampler)) return false;
	        if (string.Equals(sampler, "Euler", StringComparison.OrdinalIgnoreCase)) return true;
	        if (string.Equals(sampler, "Euler a", StringComparison.OrdinalIgnoreCase)) return true;
	        return sampler.IndexOf("RF", StringComparison.Ordinal) >= 0;
	    }

	    static bool SchedulerIsKarras(string scheduler){
	        return !string.IsNullOrEmpty(scheduler)
	            && scheduler.IndexOf("karras", StringComparison.OrdinalIgnoreCase) >= 0;
	    }

	    public static bool TryClampFlux1ForgeSampling(string checkpointName, ref int steps, ref float cfgScale){
	        if (!CheckpointLooksFlux1(checkpointName)) return false;
	        bool changed = false;
	        if (CheckpointLooksFlux1Schnell(checkpointName)){
	            int clampedSteps = Mathf.Clamp(steps, 1, 8);
	            if (clampedSteps != steps){
	                steps = clampedSteps;
	                changed = true;
	            }
	        }
	        if (Mathf.Abs(cfgScale - 1f) > 0.01f){
	            cfgScale = 1f;
	            changed = true;
	        }
	        return changed;
	    }

	    /// <summary>
	    /// Fun-Union + leftover SD1.5 CFG 7.5 reconstructs the depth plate. Cap CFG like FLUX.1-dev.
	    /// </summary>
	    public static bool TryClampFlux2ForgeSampling(string checkpointName, ref int steps, ref float cfgScale){
	        if (!CheckpointLooksFlux2Dev(checkpointName)) return false;
	        if (cfgScale < 5f) return false;
	        cfgScale = 3.5f;
	        return true;
	    }

	    /// <summary>
	    /// Krea-2 turbo is distilled at CFG 1 / 8 steps. Anima leftover 20 / 4 is below the old
	    /// CFG≥5 gate, so it was sent as-is and the depth plate decoded as speckle.
	    /// </summary>
	    public static bool TryClampKrea2ForgeSampling(string checkpointName, ref int steps, ref float cfgScale){
	        if (!CheckpointLooksKrea2(checkpointName)) return false;
	        bool changed = false;
	        int clampedSteps = Mathf.Clamp(steps, 1, 8);
	        if (clampedSteps != steps){
	            steps = clampedSteps;
	            changed = true;
	        }
	        if (Mathf.Abs(cfgScale - 1f) > 0.01f){
	            cfgScale = 1f;
	            changed = true;
	        }
	        return changed;
	    }

	    /// <summary>
	    /// Distilled Qwen / Z-Image / Wan / Ernie / PiD. Leftover Flux 20 / 3.5 or Anima 20 / 4
	    /// is sent as-is unless clamped, same speckle path as Krea turbo.
	    /// </summary>
	    public static bool TryClampTurboDitForgeSampling(string checkpointName, ref int steps, ref float cfgScale){
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (CheckpointLooksKrea2(checkpointName) || CheckpointNeedsKleinModules(checkpointName))
	            return false;
	        int maxSteps;
	        if (CheckpointLooksQwenImage(checkpointName)) maxSteps = 8;
	        else if (CheckpointLooksZImage(checkpointName)) maxSteps = 9;
	        else if (CheckpointLooksWan(checkpointName) || CheckpointLooksPiD(checkpointName)) maxSteps = 4;
	        else if (CheckpointLooksErnieImage(checkpointName)) maxSteps = 8;
	        else return false;
	        bool changed = false;
	        int clampedSteps = Mathf.Clamp(steps, 1, maxSteps);
	        if (clampedSteps != steps){
	            steps = clampedSteps;
	            changed = true;
	        }
	        if (Mathf.Abs(cfgScale - 1f) > 0.01f){
	            cfgScale = 1f;
	            changed = true;
	        }
	        return changed;
	    }

	    /// <summary>Klein distilled stack is 4 steps / CFG 1. Leftover Anima 20 / 4 is not a Flux.2-dev cap.</summary>
	    public static bool TryClampKleinForgeSampling(string checkpointName, ref int steps, ref float cfgScale){
	        if (!CheckpointNeedsKleinModules(checkpointName)) return false;
	        bool changed = false;
	        int clampedSteps = Mathf.Clamp(steps, 1, 4);
	        if (clampedSteps != steps){
	            steps = clampedSteps;
	            changed = true;
	        }
	        if (Mathf.Abs(cfgScale - 1f) > 0.01f){
	            cfgScale = 1f;
	            changed = true;
	        }
	        return changed;
	    }

	    /// <summary>Anima LLLite + leftover CFG 7.5 overfits the control plate. Cap to the Anima recipe, CFG 4.</summary>
	    public static bool TryClampAnimaForgeSampling(string checkpointName, ref int steps, ref float cfgScale){
	        if (!CheckpointLooksAnima(checkpointName)) return false;
	        if (cfgScale < 5f) return false;
	        cfgScale = 4f;
	        return true;
	    }

	    /// <summary>
	    /// True Forge Neo <c>set_config</c> KeyErrors on unknown option keys.
	    /// Only emit keys SPZ intentionally manages (forge-neo-swap).
	    /// </summary>
	    public string ToOutboundJson(){
	        var parts = new System.Collections.Generic.List<string>(5);
	        if (!string.IsNullOrEmpty(sd_model_checkpoint))
	            parts.Add("\"sd_model_checkpoint\":" + QuoteJson(sd_model_checkpoint));
	        if (!string.IsNullOrEmpty(sd_vae))
	            parts.Add("\"sd_vae\":" + QuoteJson(sd_vae));
	        parts.Add("\"tiling\":" + (tiling ? "true" : "false"));
	        if (!string.IsNullOrEmpty(upscaler_for_img2img))
	            parts.Add("\"upscaler_for_img2img\":" + QuoteJson(upscaler_for_img2img));
	        if (forge_additional_modules != null){
	            var quoted = new string[forge_additional_modules.Length];
	            for (int i = 0; i < forge_additional_modules.Length; i++)
	                quoted[i] = QuoteJson(forge_additional_modules[i] ?? "");
	            parts.Add("\"forge_additional_modules\":[" + string.Join(",", quoted) + "]");
	        }
	        // Omit hires_fix_refiner_pass — absent from Neo shared.opts.data_labels.
	        return "{" + string.Join(",", parts) + "}";
	    }

	    static string QuoteJson(string s){
	        if (s == null) return "\"\"";
	        return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
	    }
	}

	public class SD_Options_Fetcher : MonoBehaviour{
	    public static SD_Options_Fetcher instance { get; private set; }
	    public static Action<SD_OptionsPacket> Act_onOptionsRetrieved { get; set; }
	    public static Action<SD_OptionsPacket> Act_onWillSendOptions_AmmendPlz { get; set; }
	    public static Action<UnityWebRequest.Result,string> Act_OnSendOptions_done { get; set; }
	    public SD_OptionsPacket currentOptions { get; private set; }

	    bool _isSendingReceiving = false;
	    bool _wantsToSend_Asap = false;
	    bool _neverSentYet = true;
	    /// <summary>True while POST /options is in flight. Forge reloads the checkpoint on that request and stops answering pings.</summary>
	    public bool IsPostingOptions { get; private set; }

	    void Awake(){
	        if (instance != null){ DestroyImmediate(this); return; }
	        instance = this;
	    }

	    void Start(){
	        StartCoroutine(FetchOptionsPeriodically());
	    }

	    public void SubmitOptions_Asap(){
	        if(currentOptions == null) { 
	            return; //keep waiting until we receive options from webui at least once.
	        }
	        _wantsToSend_Asap = true;
	        if (!_isSendingReceiving){
	            StartCoroutine(SendOptionsRequest());
	        }
	    }

	    IEnumerator FetchOptionsPeriodically(){
	        while (true){
	            if (!_isSendingReceiving){
	                yield return StartCoroutine(FetchOptions());
	            }
	            yield return new WaitForSeconds(3);
	        }
	    }

	    IEnumerator FetchOptions(){
	        //Don't send network request to webui if rendering, else it seems to stuck it sometimes.
	        if(StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating){ yield break; }
	        // Restart paints the not-connected caption. Posting the previous options packet would
	        // look like the old checkpoint is still live, and a bad body must not stick the poll.
	        if (SdDisconnectPlaceholder.ShouldHoldCatalogs()) yield break;

	        _isSendingReceiving = true;
	        try {
		        using (UnityWebRequest request = UnityWebRequest.Get(Connection_MGR.A1111_SD_API_URL + "/options")) {
			        yield return request.SendWebRequest();
			        bool isBad = request.result == UnityWebRequest.Result.ConnectionError;
			        isBad |= request.result == UnityWebRequest.Result.ProtocolError;
			        if (isBad)
				        yield break;
			        string body = request.downloadHandler != null ? request.downloadHandler.text : null;
			        SD_OptionsPacket parsed = null;
			        if (!string.IsNullOrWhiteSpace(body)) {
				        try { parsed = JsonUtility.FromJson<SD_OptionsPacket>(body); }
				        catch { parsed = null; }
			        }
			        if (parsed == null)
				        yield break;
			        currentOptions = parsed;
			        try { Act_onOptionsRetrieved?.Invoke(currentOptions); }
			        catch (System.Exception e) { UnityEngine.Debug.LogException(e); }
		        }// dispose before nested send — options polling is frequent

		        if (_wantsToSend_Asap || _neverSentYet){// if never sent yet, send once.
			        yield return (SendOptionsRequest());// It gives ability for important settings to activate from start.
		        }                                       // For example, refiner wants to be in done the first pass, not after upscale.
	        } finally {
		        // A failed request, a thrown callback, or a stopped poll must not stick the busy flag.
		        _isSendingReceiving = false;
	        }
	    }

	    IEnumerator SendOptionsRequest(){
	        if (currentOptions == null) {
	            _isSendingReceiving = false;
	            yield break;
	        }
	        _neverSentYet = false;
	        _isSendingReceiving = true;
	        _wantsToSend_Asap = false;

	        string beforeCkpt = currentOptions.sd_model_checkpoint ?? "";
	        string beforeVae = currentOptions.sd_vae ?? "";
	        string beforeMods = JoinModules(currentOptions.forge_additional_modules);
	        Act_onWillSendOptions_AmmendPlz?.Invoke(currentOptions);
	        string afterCkpt = currentOptions.sd_model_checkpoint ?? "";
	        string afterVae = currentOptions.sd_vae ?? "";
	        string afterMods = JoinModules(currentOptions.forge_additional_modules);
	        SdForgeExternalModules.TryListInstalled(out var listedForAnima);
	        bool animaOmitted = afterCkpt.Length == 0
	            && SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(beforeCkpt, listedForAnima, out _);
	        // Blanking a forbidden name does not load a new model. The skip message must stay up.
	        bool droppedForbidden = afterCkpt.Length == 0
	            && (SD_OptionsPacket.CheckpointFileIsNetworkLoRA(beforeCkpt)
	                || SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(beforeCkpt)
	                || SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(beforeCkpt)
	                || animaOmitted)
	            && beforeVae == afterVae
	            && beforeMods == afterMods;
	        bool reloadsCheckpoint = !droppedForbidden
	            && (beforeCkpt != afterCkpt || beforeVae != afterVae || beforeMods != afterMods);
	        if (reloadsCheckpoint)
	            LaunchWebUIBatFile.NotifyCheckpointLoadStarted();

	        string json = currentOptions.ToOutboundJson();
	        byte[] jsonToSend = new System.Text.UTF8Encoding().GetBytes(json);
	        bool isBad = true;
	        IsPostingOptions = true;
	        try {
		        using (UnityWebRequest request = new UnityWebRequest(Connection_MGR.A1111_SD_API_URL + "/options", "POST")) {
			        request.uploadHandler = new UploadHandlerRaw(jsonToSend);
			        request.downloadHandler = new DownloadHandlerBuffer();

			        request.SetRequestHeader("Content-Type", "application/json");

			        yield return request.SendWebRequest();
			        isBad = request.result == UnityWebRequest.Result.ConnectionError
			            || request.result == UnityWebRequest.Result.ProtocolError;
			        if (isBad){
				        Debug.LogError("Error sending options: " + request.error);
			        }
			        try { Act_OnSendOptions_done?.Invoke(request.result, request.error); }
			        catch (System.Exception e) { UnityEngine.Debug.LogException(e); isBad = true; }
		        }
	        } finally {
		        _isSendingReceiving = false;
		        IsPostingOptions = false;
	        }
	        if (reloadsCheckpoint)
	            LaunchWebUIBatFile.NotifyCheckpointLoadFinished(!isBad);
	        // Drain coalesced SubmitOptions_Asap calls that arrived mid-POST (e.g. Klein VAE heal).
	        if (_wantsToSend_Asap && currentOptions != null)
	            yield return SendOptionsRequest();
	    }

	    static string JoinModules(string[] mods){
	        if (mods == null || mods.Length == 0) return "";
	        return string.Join("\n", mods);
	    }
	}
}//end namespace
