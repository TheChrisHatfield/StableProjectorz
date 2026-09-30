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
	    }

	    public readonly Kind kind;
	    public readonly string detectNote;

	    public ControlNetArchitecture(Kind kind, string detectNote){
	        this.kind = kind;
	        this.detectNote = detectNote ?? "";
	    }

	    public bool IsInstantXFlux =>
	        kind == Kind.InstantXFluxUnion || kind == Kind.InstantXFluxDedicated;

	    public bool IsUnionMultimode =>
	        kind == Kind.InstantXFluxUnion || kind == Kind.DiffusersUnion;

	    public ControlNetForgeWire.WireFamily ToWireFamily(){
	        switch (kind) {
	            case Kind.InstantXFluxUnion:
	            case Kind.DiffusersUnion:
	                return ControlNetForgeWire.WireFamily.UnionMultimode;
	            case Kind.InstantXFluxDedicated:
	                return ControlNetForgeWire.WireFamily.FluxDedicated;
	            case Kind.LlLite:
	            case Kind.IpAdapter:
	                return ControlNetForgeWire.WireFamily.ClassicSd15OrXl;
	            case Kind.ControlLora:
	            case Kind.ClassicCldm:
	            default:
	                return ControlNetForgeWire.WireFamily.ClassicSd15OrXl;
	        }
	    }

	    /// <summary>Same key gate Forge uses before InstantX construction.</summary>
	    public static bool HasInstantXFluxEmbedder(IReadOnlyList<string> keys){
	        return HasExactOrSuffix(keys, "controlnet_x_embedder.weight");
	    }

	    public static ControlNetArchitecture ClassifyFromKeys(IReadOnlyList<string> keys){
	        if (keys == null || keys.Count == 0)
	            return new ControlNetArchitecture(Kind.Unknown, "no_keys");

	        if (HasPrefix(keys, "lllite_dit"))
	            return new ControlNetArchitecture(Kind.LlLite, "lllite_dit");

	        if (HasExactOrSuffix(keys, "lora_controlnet") || KeyEquals(keys, "lora_controlnet"))
	            return new ControlNetArchitecture(Kind.ControlLora, "lora_controlnet");

	        // IP-Adapter image encoder / ipadapter keys — not mesh-depth InstantX.
	        if (HasPrefix(keys, "image_proj.") || HasPrefix(keys, "ip_adapter."))
	            return new ControlNetArchitecture(Kind.IpAdapter, "ip_adapter");

	        if (HasInstantXFluxEmbedder(keys)){
	            bool union = HasPrefix(keys, "controlnet_mode_embedder");
	            return union
	                ? new ControlNetArchitecture(Kind.InstantXFluxUnion, "controlnet_x_embedder+mode_embedder")
	                : new ControlNetArchitecture(Kind.InstantXFluxDedicated, "controlnet_x_embedder");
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
	            if (k != null && k.StartsWith(prefix, StringComparison.Ordinal))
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
