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
	        /// <summary>bitsandbytes NF4 pack. Packed byte counts are not Flux widths.</summary>
	        BitsAndBytesNf4,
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

	    [Flags]
	    public enum Embedded {
	        None = 0,
	        ClipL = 1,
	        T5 = 2,
	        Vae = 4,
	        QwenText = 8,
	        QwenVl = 16,
	        Gemma = 32,
	    }

	    public readonly Kind kind;
	    public readonly string detectNote;
	    /// <summary>Text-encoder / VAE tensors already inside this file. External modules are only for the ones missing.</summary>
	    public readonly Embedded embedded;
	    /// <summary>
	    /// Forge <c>img_in</c> / <c>txt_in</c> first dimension. Flux.2 4B is 3072 and 9B is 4096.
	    /// 0 when the header had names only.
	    /// </summary>
	    public readonly int ditHidden;

	    public ForgeNeoUnetArchitecture(Kind kind, string detectNote, Embedded embedded = Embedded.None, int ditHidden = 0){
	        this.kind = kind;
	        this.detectNote = detectNote ?? "";
	        this.embedded = embedded;
	        this.ditHidden = ditHidden;
	    }

	    public bool IsInstantXControlNetHost =>
	        kind == Kind.Flux1 || kind == Kind.Chroma || kind == Kind.SvdqFlux;

	    public bool IsDitWithoutInstantXCn =>
	        kind == Kind.Lumina2 || kind == Kind.Wan || kind == Kind.Anima
	        || kind == Kind.PiD || kind == Kind.QwenImage || kind == Kind.Krea2
	        || kind == Kind.Ernie || kind == Kind.Flux2;

	    public static ForgeNeoUnetArchitecture ClassifyFromKeys(IReadOnlyList<string> keys) =>
	        ClassifyFromKeys(keys, null);

	    public static ForgeNeoUnetArchitecture ClassifyFromKeys(IReadOnlyList<string> keys, IReadOnlyDictionary<string, int> firstDim){
	        if (keys == null || keys.Count == 0)
	            return new ForgeNeoUnetArchitecture(Kind.Unknown, "no_keys");

	        Embedded embedded = DetectEmbedded(keys);
	        int ditHidden = ReadDitHidden(firstDim);
	        ForgeNeoUnetArchitecture Make(Kind kind, string note) =>
	            new ForgeNeoUnetArchitecture(kind, note, embedded, ditHidden);

	        // A style LoRA dropped in the checkpoint folder has no base weights.
	        // Forge raises "Failed to recognize model" if that file is the selected checkpoint.
	        if (AllKeysAreLoRADeltas(keys))
	            return Make(Kind.NetworkLoRA, "lora_deltas_only");

	        // Packed NF4 stores img_in / txt_in as uint8 [nbytes, 1]. Forge would
	        // read that byte count as hidden size and allocate a huge Linear.
	        if (HasSuf(keys, "quant_state.bitsandbytes__nf4"))
	            return Make(Kind.BitsAndBytesNf4, "bnb_nf4");

	        if (HasSuf(keys, "cap_embedder.1.weight")
	            && (HasSuf(keys, "noise_refiner.0.attention.k_norm.weight")
	                || HasSuf(keys, "layers.0.attention.to_out.0.qweight")))
	            return Make(Kind.Lumina2, "cap_embedder");

	        if (HasPrefix(keys, "head.modulation"))
	            return Make(Kind.Wan, "head.modulation");

	        if (HasSuf(keys, "single_transformer_blocks.0.mlp_fc1.qweight"))
	            return Make(Kind.SvdqFlux, "svdq_qweight");

	        bool fluxBlocks = HasSuf(keys, "double_blocks.0.img_attn.norm.key_norm.scale")
	                          || HasSuf(keys, "double_blocks.0.img_attn.norm.key_norm.weight");
	        bool fluxIn = HasSuf(keys, "img_in.weight") || HasPrefix(keys, "distilled_guidance_layer");
	        if (fluxBlocks && fluxIn){
	            if (HasSuf(keys, "double_stream_modulation_img.lin.weight"))
	                return Make(Kind.Flux2, "flux2_modulation");
	            if (HasPrefix(keys, "distilled_guidance_layer"))
	                return Make(Kind.Chroma, "distilled_guidance");
	            return Make(Kind.Flux1, "double_blocks");
	        }

	        if (HasSuf(keys, "blocks.0.mlp.layer1.weight")
	            && HasSuf(keys, "llm_adapter.blocks.0.cross_attn.q_proj.weight"))
	            return Make(Kind.Anima, "anima_mlp");

	        if (HasSuf(keys, "lq_proj.latent_proj.0.weight"))
	            return Make(Kind.PiD, "pid_lq_proj");

	        if (HasSuf(keys, "txt_norm.weight") && HasSuf(keys, "img_in.weight")
	            && HasPrefix(keys, "transformer_blocks."))
	            return Make(Kind.QwenImage, "txt_norm");

	        if (HasSuf(keys, "txtfusion.projector.weight"))
	            return Make(Kind.Krea2, "txtfusion");

	        if (HasSuf(keys, "layers.0.mlp.linear_fc2.weight"))
	            return Make(Kind.Ernie, "ernie_fc2");

	        return Make(Kind.Unknown, "unrecognized_keys");
	    }

	    /// <summary>Same overwrite order as Forge <c>detect_unet_config</c>: img_in, then txt_in.</summary>
	    static int ReadDitHidden(IReadOnlyDictionary<string, int> firstDim){
	        int hidden = 0;
	        int img = FirstDimOf(firstDim, "img_in.weight");
	        if (img > 0) hidden = img;
	        int txt = FirstDimOf(firstDim, "txt_in.weight");
	        if (txt > 0) hidden = txt;
	        return hidden;
	    }

	    static int FirstDimOf(IReadOnlyDictionary<string, int> dims, string suffix){
	        if (dims == null || string.IsNullOrEmpty(suffix)) return 0;
	        if (dims.TryGetValue(suffix, out int exact) && exact > 0) return exact;
	        foreach (var pair in dims){
	            string key = pair.Key;
	            if (string.IsNullOrEmpty(key) || pair.Value <= 0) continue;
	            if (key.Length > suffix.Length
	                && key.EndsWith(suffix, StringComparison.Ordinal)
	                && key[key.Length - suffix.Length - 1] == '.')
	                return pair.Value;
	        }
	        return 0;
	    }

	    static Embedded DetectEmbedded(IReadOnlyList<string> keys){
	        Embedded flags = Embedded.None;
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (string.IsNullOrEmpty(k)) continue;
	            if (k.IndexOf("clip_l.", StringComparison.OrdinalIgnoreCase) >= 0)
	                flags |= Embedded.ClipL;
	            if (k.IndexOf("t5xxl.", StringComparison.OrdinalIgnoreCase) >= 0)
	                flags |= Embedded.T5;
	            if (k.StartsWith("vae.", StringComparison.OrdinalIgnoreCase)
	                || k.IndexOf(".vae.", StringComparison.OrdinalIgnoreCase) >= 0
	                || k.IndexOf("first_stage_model.", StringComparison.OrdinalIgnoreCase) >= 0)
	                flags |= Embedded.Vae;
	            if (k.IndexOf("qwen3vl", StringComparison.OrdinalIgnoreCase) >= 0)
	                flags |= Embedded.QwenVl;
	            if (k.IndexOf("qwen3_", StringComparison.OrdinalIgnoreCase) >= 0
	                || k.IndexOf("qwen3-", StringComparison.OrdinalIgnoreCase) >= 0)
	                flags |= Embedded.QwenText;
	            if (k.IndexOf("gemma2", StringComparison.OrdinalIgnoreCase) >= 0)
	                flags |= Embedded.Gemma;
	        }
	        return flags;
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
