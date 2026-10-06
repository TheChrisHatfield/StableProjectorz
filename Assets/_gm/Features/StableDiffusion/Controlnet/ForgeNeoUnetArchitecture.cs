using System;
using System.Collections.Generic;

namespace spz {

	/// <summary>
	/// Forge Neo <c>detect_unet_config</c> families from tensor names only (same order as
	/// <c>huggingface_guess/detection.py</c>). Filename is never used here.
	/// </summary>
	public readonly struct ForgeNeoUnetArchitecture {
	    public enum Kind {
	        Unknown,
	        /// <summary>Safetensors that contain only LoRA deltas. Not a base checkpoint.</summary>
	        NetworkLoRA,
	        Lumina2,
	        Wan,
	        SvdqFlux,
	        Flux2,
	        Chroma,
	        Flux1,
	        Anima,
	        PiD,
	        QwenImage,
	        Krea2,
	        Ernie,
	    }

	    public readonly Kind kind;
	    public readonly string detectNote;

	    public ForgeNeoUnetArchitecture(Kind kind, string detectNote){
	        this.kind = kind;
	        this.detectNote = detectNote ?? "";
	    }

	    public bool IsInstantXControlNetHost =>
	        kind == Kind.Flux1 || kind == Kind.Chroma || kind == Kind.SvdqFlux;

	    public bool IsDitWithoutInstantXCn =>
	        kind == Kind.Lumina2 || kind == Kind.Wan || kind == Kind.Anima
	        || kind == Kind.PiD || kind == Kind.QwenImage || kind == Kind.Krea2
	        || kind == Kind.Ernie || kind == Kind.Flux2;

	    public static ForgeNeoUnetArchitecture ClassifyFromKeys(IReadOnlyList<string> keys){
	        if (keys == null || keys.Count == 0)
	            return new ForgeNeoUnetArchitecture(Kind.Unknown, "no_keys");

	        // A style LoRA dropped in the checkpoint folder has no base weights.
	        // Forge raises "Failed to recognize model" if that file is the selected checkpoint.
	        if (AllKeysAreLoRADeltas(keys))
	            return new ForgeNeoUnetArchitecture(Kind.NetworkLoRA, "lora_deltas_only");

	        if (HasSuf(keys, "cap_embedder.1.weight")
	            && (HasSuf(keys, "noise_refiner.0.attention.k_norm.weight")
	                || HasSuf(keys, "layers.0.attention.to_out.0.qweight")))
	            return new ForgeNeoUnetArchitecture(Kind.Lumina2, "cap_embedder");

	        if (HasPrefix(keys, "head.modulation"))
	            return new ForgeNeoUnetArchitecture(Kind.Wan, "head.modulation");

	        if (HasSuf(keys, "single_transformer_blocks.0.mlp_fc1.qweight"))
	            return new ForgeNeoUnetArchitecture(Kind.SvdqFlux, "svdq_qweight");

	        bool fluxBlocks = HasSuf(keys, "double_blocks.0.img_attn.norm.key_norm.scale")
	                          || HasSuf(keys, "double_blocks.0.img_attn.norm.key_norm.weight");
	        bool fluxIn = HasSuf(keys, "img_in.weight") || HasPrefix(keys, "distilled_guidance_layer");
	        if (fluxBlocks && fluxIn){
	            if (HasSuf(keys, "double_stream_modulation_img.lin.weight"))
	                return new ForgeNeoUnetArchitecture(Kind.Flux2, "flux2_modulation");
	            if (HasPrefix(keys, "distilled_guidance_layer"))
	                return new ForgeNeoUnetArchitecture(Kind.Chroma, "distilled_guidance");
	            return new ForgeNeoUnetArchitecture(Kind.Flux1, "double_blocks");
	        }

	        if (HasSuf(keys, "blocks.0.mlp.layer1.weight")
	            && HasSuf(keys, "llm_adapter.blocks.0.cross_attn.q_proj.weight"))
	            return new ForgeNeoUnetArchitecture(Kind.Anima, "anima_mlp");

	        if (HasSuf(keys, "lq_proj.latent_proj.0.weight"))
	            return new ForgeNeoUnetArchitecture(Kind.PiD, "pid_lq_proj");

	        if (HasSuf(keys, "txt_norm.weight") && HasSuf(keys, "img_in.weight")
	            && HasPrefix(keys, "transformer_blocks."))
	            return new ForgeNeoUnetArchitecture(Kind.QwenImage, "txt_norm");

	        if (HasSuf(keys, "txtfusion.projector.weight"))
	            return new ForgeNeoUnetArchitecture(Kind.Krea2, "txtfusion");

	        if (HasSuf(keys, "layers.0.mlp.linear_fc2.weight"))
	            return new ForgeNeoUnetArchitecture(Kind.Ernie, "ernie_fc2");

	        return new ForgeNeoUnetArchitecture(Kind.Unknown, "unrecognized_keys");
	    }

	    /// <summary>
	    /// True when every tensor name is a LoRA delta (Kohya <c>lora_up</c>/<c>lora_down</c>
	    /// or Diffusers/ai-toolkit <c>lora_A</c>/<c>lora_B</c>). A real checkpoint always has
	    /// at least one base weight, so a mixed file stays on the family path.
	    /// </summary>
	    static bool AllKeysAreLoRADeltas(IReadOnlyList<string> keys){
	        int seen = 0;
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (string.IsNullOrEmpty(k)) continue;
	            seen++;
	            if (k.IndexOf("lora_", StringComparison.OrdinalIgnoreCase) < 0)
	                return false;
	        }
	        return seen > 0;
	    }

	    static bool HasPrefix(IReadOnlyList<string> keys, string prefix){
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (k == null) continue;
	            if (k.StartsWith(prefix, StringComparison.Ordinal)) return true;
	            if (k.IndexOf("." + prefix, StringComparison.Ordinal) >= 0) return true;
	        }
	        return false;
	    }

	    static bool HasSuf(IReadOnlyList<string> keys, string suffixOrExact){
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (string.IsNullOrEmpty(k)) continue;
	            if (string.Equals(k, suffixOrExact, StringComparison.Ordinal)) return true;
	            if (k.Length > suffixOrExact.Length
	                && k.EndsWith(suffixOrExact, StringComparison.Ordinal)
	                && k[k.Length - suffixOrExact.Length - 1] == '.')
	                return true;
	        }
	        return false;
	    }
	}
}
