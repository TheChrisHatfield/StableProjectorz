using System;
using System.Collections.Generic;

namespace spz {

	/// <summary>
	/// Forge Neo ControlNet families from state-dict keys (same tests as
	/// <c>modules_forge/supported_controlnet.py</c>), not Hugging Face product names.
	/// </summary>
	public readonly struct ControlNetArchitecture {
	    public enum Kind {
	        Unknown,
	        InstantXFluxUnion,
	        InstantXFluxDedicated,
	        DiffusersUnion,
	        ClassicCldm,
	        ControlLora,
	        LlLite,
	        IpAdapter,
	        /// <summary>XLabs FLUX IP-Adapter (CLIP tokens), not mesh-depth InstantX.</summary>
	        FluxIpAdapter,
	        /// <summary>Forge <c>ControlLLLiteAnimaPatcher</c> (<c>lllite_dit</c>), not generic LLLite.</summary>
	        AnimaLlLite,
	        /// <summary>Alibaba Fun-Union / Flux.2 ControlNet (<c>control_img_in</c>), not InstantX.</summary>
	        Flux2FunUnion,
	        /// <summary>Krea-2 Patil depth-control LoRA (<c>blocks.*.attn.*.A/B</c>), not InstantX.</summary>
	        Krea2DepthLoRA,
	    }

	    public readonly Kind kind;
	    public readonly string detectNote;

	    public ControlNetArchitecture(Kind kind, string detectNote){
	        this.kind = kind;
	        this.detectNote = detectNote ?? "";
	    }

	    public bool IsInstantXFlux =>
	        kind == Kind.InstantXFluxUnion || kind == Kind.InstantXFluxDedicated;

	    /// <summary>Forge can attach this as Flux.1 ControlNet (depth InstantX or XLabs IP).</summary>
	    public bool IsForgeFluxControlNet =>
	        IsInstantXFlux || kind == Kind.FluxIpAdapter;

	    public bool IsUnionMultimode =>
	        kind == Kind.InstantXFluxUnion || kind == Kind.DiffusersUnion
	        || kind == Kind.Flux2FunUnion;

	    public bool IsFlux2FunUnion => kind == Kind.Flux2FunUnion;

	    public ControlNetForgeWire.WireFamily ToWireFamily(){
	        switch (kind) {
	            case Kind.InstantXFluxUnion:
	            case Kind.DiffusersUnion:
	            case Kind.Flux2FunUnion:
	                return ControlNetForgeWire.WireFamily.UnionMultimode;
	            case Kind.InstantXFluxDedicated:
	                return ControlNetForgeWire.WireFamily.FluxDedicated;
	            case Kind.AnimaLlLite:
	            case Kind.FluxIpAdapter:
	            case Kind.LlLite:
	            case Kind.IpAdapter:
	                return ControlNetForgeWire.WireFamily.ClassicSd15OrXl;
	            case Kind.Krea2DepthLoRA:
	                return ControlNetForgeWire.WireFamily.SkippedOtherPath;
	            case Kind.ControlLora:
	            case Kind.ClassicCldm:
	            default:
	                return ControlNetForgeWire.WireFamily.ClassicSd15OrXl;
	        }
	    }

	    /// <summary>
	    /// InstantX / Shakker / Krea-class Flux ControlNet — the families Forge Neo
	    /// actually loads: <c>ControlNetPatcher</c> gates on
	    /// <c>controlnet_x_embedder.weight</c>, then
	    /// <c>convert_instantx_flux_controlnet_state_dict</c> remaps Diffusers
	    /// (<c>x_embedder</c>, <c>transformer_blocks</c>, <c>controlnet_*</c>)
	    /// onto native InstantX (<c>pos_embed_input</c>, <c>double_blocks</c>).
	    /// A Flux UNet without CN residuals is not ControlNet.
	    /// </summary>
	    public static bool LooksLikeInstantXFluxControlNet(IReadOnlyList<string> keys){
	        if (HasExactOrSuffix(keys, "controlnet_x_embedder.weight"))
	            return true;
	        bool cnResidual = HasPrefix(keys, "controlnet_blocks.")
	            || HasPrefix(keys, "controlnet_single_blocks.")
	            || HasPrefix(keys, "controlnet_mode_embedder");
	        if (!cnResidual)
	            return false;
	        // Native InstantX module dump (post-convert names).
	        if (HasExactOrSuffix(keys, "pos_embed_input.weight"))
	            return true;
	        // Diffusers InstantX dump (pre-convert names convert_instantx consumes).
	        bool fluxBackbone = HasExactOrSuffix(keys, "x_embedder.weight")
	            && (HasPrefix(keys, "transformer_blocks.") || HasPrefix(keys, "single_transformer_blocks."));
	        if (fluxBackbone)
	            return true;
	        bool nativeFluxBackbone = HasExactOrSuffix(keys, "img_in.weight")
	            && (HasPrefix(keys, "double_blocks.") || HasPrefix(keys, "single_blocks."));
	        return nativeFluxBackbone;
	    }

	    public static bool LooksLikeXLabsFluxIpAdapter(IReadOnlyList<string> keys){
	        if (!HasExactOrSuffix(keys, "ip_adapter_proj_model.proj.weight"))
	            return false;
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (k == null) continue;
	            if (k.IndexOf("ip_adapter_double_stream_k_proj", StringComparison.Ordinal) < 0)
	                continue;
	            if (k.StartsWith("double_blocks.", StringComparison.Ordinal)
	                || k.IndexOf(".double_blocks.", StringComparison.Ordinal) >= 0)
	                return true;
	        }
	        return false;
	    }

	    public static ControlNetArchitecture ClassifyFromKeys(IReadOnlyList<string> keys){
	        if (keys == null || keys.Count == 0)
	            return new ControlNetArchitecture(Kind.Unknown, "no_keys");

	        if (HasPrefix(keys, "lllite_dit"))
	            return new ControlNetArchitecture(Kind.AnimaLlLite, "lllite_dit");

	        if (LooksLikeKrea2DepthLoRA(keys))
	            return new ControlNetArchitecture(Kind.Krea2DepthLoRA, "krea2_depth_lora");

	        if (HasPrefix(keys, "lllite"))
	            return new ControlNetArchitecture(Kind.LlLite, "lllite");

	        if (HasExactOrSuffix(keys, "lora_controlnet") || KeyEquals(keys, "lora_controlnet"))
	            return new ControlNetArchitecture(Kind.ControlLora, "lora_controlnet");

	        // Fun-Union (VideoX-Fun / FLUX.2): Comfy+Forge loaders gate on control_img_in, not InstantX x_embedder.
	        if (HasExactOrSuffix(keys, "control_img_in.weight"))
	            return new ControlNetArchitecture(Kind.Flux2FunUnion, "control_img_in");

	        if (LooksLikeXLabsFluxIpAdapter(keys))
	            return new ControlNetArchitecture(Kind.FluxIpAdapter, "xlabs_flux_ip");

	        // IP-Adapter image encoder / ipadapter keys — not mesh-depth InstantX.
	        if (HasPrefix(keys, "image_proj.") || HasPrefix(keys, "ip_adapter."))
	            return new ControlNetArchitecture(Kind.IpAdapter, "ip_adapter");

	        if (LooksLikeInstantXFluxControlNet(keys)){
	            bool union = HasPrefix(keys, "controlnet_mode_embedder");
	            return union
	                ? new ControlNetArchitecture(Kind.InstantXFluxUnion, "instantx_flux_union")
	                : new ControlNetArchitecture(Kind.InstantXFluxDedicated, "instantx_flux");
	        }

	        if (HasExactOrSuffix(keys, "control_add_embedding.linear_1.bias")
	            || HasExactOrSuffix(keys, "control_add_embedding.linear_1.weight"))
	            return new ControlNetArchitecture(Kind.DiffusersUnion, "control_add_embedding");

	        if (HasExactOrSuffix(keys, "controlnet_cond_embedding.conv_in.weight")
	            || HasExactOrSuffix(keys, "zero_convs.0.0.weight")
	            || HasExactOrSuffix(keys, "control_model.zero_convs.0.0.weight"))
	            return new ControlNetArchitecture(Kind.ClassicCldm, "cldm_or_diffusers");

	        return new ControlNetArchitecture(Kind.Unknown, "unrecognized_keys");
	    }

	    static bool LooksLikeKrea2DepthLoRA(IReadOnlyList<string> keys){
	        return HasExactOrSuffix(keys, "blocks.0.attn.gate.A")
	               && HasExactOrSuffix(keys, "blocks.0.attn.gate.B");
	    }

	    static bool KeyEquals(IReadOnlyList<string> keys, string exact){
	        for (int i = 0; i < keys.Count; i++){
	            if (string.Equals(keys[i], exact, StringComparison.Ordinal))
	                return true;
	        }
	        return false;
	    }

	    static bool HasPrefix(IReadOnlyList<string> keys, string prefix){
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (k == null) continue;
	            if (k.StartsWith(prefix, StringComparison.Ordinal))
	                return true;
	            // Diffusers / wrapped dumps: "model.controlnet_blocks.0.weight"
	            if (k.IndexOf("." + prefix, StringComparison.Ordinal) >= 0)
	                return true;
	        }
	        return false;
	    }

	    static bool HasExactOrSuffix(IReadOnlyList<string> keys, string suffixOrExact){
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (string.IsNullOrEmpty(k)) continue;
	            if (string.Equals(k, suffixOrExact, StringComparison.Ordinal))
	                return true;
	            if (k.Length > suffixOrExact.Length
	                && k.EndsWith(suffixOrExact, StringComparison.Ordinal)
	                && k[k.Length - suffixOrExact.Length - 1] == '.')
	                return true;
	        }
	        return false;
	    }
	}
}
