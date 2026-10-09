using System;
using System.Collections.Generic;
using System.IO;

namespace spz {

	/// <summary>
	/// Forge builds CLIP / T5 / Qwen from <c>forge_additional_modules</c> when those tensors
	/// are not inside the checkpoint. Which file to send comes from that file's tensor names,
	/// not from what the download was called.
	/// </summary>
	public static class SdForgeExternalModules {
	    public enum ModuleKind {
	        Unknown,
	        ClipL,
	        T5,
	        VaeFlux1,
	        VaeFlux2,
	        VaeQwen,
	        VaeSdxl,
	        Qwen3Vl,
	        Qwen3,
	        Gemma2,
	    }

	    public readonly struct ListedModule {
	        public readonly string FileName;
	        public readonly ModuleKind Kind;
	        /// <summary>Qwen hidden size from the header. 0 when the file has no such tensor.</summary>
	        public readonly int Hidden;

	        public ListedModule(string fileName, ModuleKind kind, int hidden = 0){
	            FileName = fileName ?? "";
	            Kind = kind;
	            Hidden = hidden;
	        }
	    }

	    public readonly struct Role {
	        public readonly ModuleKind Kind;
	        public readonly int Hidden;
	        public readonly string PreferredFile;
	        public readonly string VaeMatchToken;
	        public readonly ForgeNeoUnetArchitecture.Embedded SkipWhenEmbedded;
	        public readonly bool IsVae;
	        /// <summary>Usual filename only when the install folders were not read.</summary>
	        public readonly bool PreferEvenIfUnlisted;

	        public Role(ModuleKind kind, int hidden, string preferredFile, ForgeNeoUnetArchitecture.Embedded skipWhenEmbedded, bool isVae, string vaeMatchToken, bool preferEvenIfUnlisted){
	            Kind = kind;
	            Hidden = hidden;
	            PreferredFile = preferredFile ?? "";
	            SkipWhenEmbedded = skipWhenEmbedded;
	            IsVae = isVae;
	            VaeMatchToken = vaeMatchToken ?? "";
	            PreferEvenIfUnlisted = preferEvenIfUnlisted;
	        }
	    }

	    struct CacheEntry {
	        public long writeTicks;
	        public ListedModule module;
	    }

	    static readonly Dictionary<string, CacheEntry> _headerCache =
	        new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);

	    public static bool TryListInstalled(out ListedModule[] modules){
	        modules = null;
	        if (!SD_SysInfo_MGR.TryGetSdDataPath(out string dataPath)) return false;
	        var found = new List<ListedModule>();
	        string root = dataPath.Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);
	        string modelsRoot = string.Equals(Path.GetFileName(root), "models", StringComparison.OrdinalIgnoreCase)
	            ? root
	            : Path.Combine(root, "models");
	        string[] subs = { "text_encoder", "text_encoders", "VAE", "vae" };
	        for (int i = 0; i < subs.Length; i++){
	            string dir = Path.Combine(modelsRoot, subs[i]);
	            if (!Directory.Exists(dir)) continue;
	            string[] files;
	            try { files = Directory.GetFiles(dir, "*.safetensors", SearchOption.AllDirectories); }
	            catch { continue; }
	            for (int f = 0; f < files.Length; f++){
	                if (!files[f].EndsWith(".safetensors", StringComparison.OrdinalIgnoreCase))
	                    continue;
	                if (!TryClassifyFile(files[f], out var listed)) continue;
	                if (listed.Kind == ModuleKind.Unknown) continue;
	                if (found.Exists(m => string.Equals(m.FileName, listed.FileName, StringComparison.OrdinalIgnoreCase)))
	                    continue;
	                found.Add(listed);
	            }
	        }
	        modules = found.ToArray();
	        return true;
	    }

	    public static ModuleKind Classify(IReadOnlyList<string> keys, IReadOnlyDictionary<string, int> firstDim, out int hidden){
	        hidden = 0;
	        if (keys == null || keys.Count == 0) return ModuleKind.Unknown;
	        bool has = false;
	        bool clipLayer11 = false;
	        bool clipLayer23 = false;
	        bool t5 = false;
	        bool qwenVisual = false;
	        bool qwenLayer = false;
	        bool gemma = false;
	        bool vaeMid = false;
	        bool vaeQuant = false;
	        bool vaeFlux2 = false;
	        bool vaeQwen = false;
	        for (int i = 0; i < keys.Count; i++){
	            string k = keys[i];
	            if (string.IsNullOrEmpty(k)) continue;
	            has = true;
	            if (k == "text_model.encoder.layers.11.layer_norm1.weight") clipLayer11 = true;
	            if (k == "text_model.encoder.layers.23.layer_norm1.weight") clipLayer23 = true;
	            if (k == "encoder.block.0.layer.0.SelfAttention.k.weight"
	                || k == "encoder.block.0.layer.0.SelfAttention.k.qweight")
	                t5 = true;
	            if (k == "model.visual.blocks.0.attn.proj.weight") qwenVisual = true;
	            if (k == "model.layers.0.post_attention_layernorm.weight") qwenLayer = true;
	            if (k == "model.layers.0.post_feedforward_layernorm.weight") gemma = true;
	            if (k == "decoder.mid.block_1.norm1.weight") vaeMid = true;
	            if (k == "quant_conv.weight") vaeQuant = true;
	            if (k == "decoder.conv_norm_out.weight") vaeFlux2 = true;
	            if (k == "decoder.middle.0.residual.0.gamma") vaeQwen = true;
	        }
	        if (!has) return ModuleKind.Unknown;
	        if (qwenVisual) return ModuleKind.Qwen3Vl;
	        if (gemma && !qwenLayer) return ModuleKind.Gemma2;
	        if (qwenLayer){
	            if (firstDim != null
	                && firstDim.TryGetValue("model.layers.0.post_attention_layernorm.weight", out int width))
	                hidden = width;
	            return ModuleKind.Qwen3;
	        }
	        if (t5) return ModuleKind.T5;
	        if (clipLayer11 && !clipLayer23) return ModuleKind.ClipL;
	        if (vaeQwen) return ModuleKind.VaeQwen;
	        if (vaeFlux2) return ModuleKind.VaeFlux2;
	        if (vaeMid && vaeQuant) return ModuleKind.VaeSdxl;
	        if (vaeMid && !vaeQuant) return ModuleKind.VaeFlux1;
	        return ModuleKind.Unknown;
	    }

	    public static Role[] RolesFor(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)) return Array.Empty<Role>();
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return KleinRoles(checkpointName);
	        if (SD_OptionsPacket.CheckpointNeedsKrea2Modules(checkpointName))
	            return KreaRoles();
	        if (SD_OptionsPacket.CheckpointLooksChroma(checkpointName))
	            return ChromaRoles();
	        if (SD_OptionsPacket.CheckpointLooksFlux1(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksSvdqFlux(checkpointName))
	            return FluxClipRoles();
	        if (SD_OptionsPacket.CheckpointLooksAnima(checkpointName))
	            return new[] {
	                Text(ModuleKind.Qwen3, 1024, "qwen3_0.6b.safetensors", ForgeNeoUnetArchitecture.Embedded.QwenText, false),
	                Vae(ModuleKind.VaeQwen, SD_OptionsPacket.Krea2VaeModule, "qwen_image", false),
	            };
	        if (SD_OptionsPacket.CheckpointLooksZImage(checkpointName))
	            return new[] {
	                Text(ModuleKind.Qwen3, 2560, "qwen3_4b.safetensors", ForgeNeoUnetArchitecture.Embedded.QwenText, false),
	                Vae(ModuleKind.VaeFlux1, SD_OptionsPacket.Flux1VaeModule, "ae", true),
	            };
	        if (SD_OptionsPacket.CheckpointLooksLumina2(checkpointName))
	            return new[] {
	                Text(ModuleKind.Gemma2, 0, "gemma2_2b.safetensors", ForgeNeoUnetArchitecture.Embedded.Gemma, false),
	                Vae(ModuleKind.VaeFlux1, SD_OptionsPacket.Flux1VaeModule, "ae", true),
	            };
	        if (SD_OptionsPacket.CheckpointLooksQwenImage(checkpointName))
	            return new[] {
	                Text(ModuleKind.Qwen3Vl, 0, SD_OptionsPacket.Krea2TextEncoderModule, ForgeNeoUnetArchitecture.Embedded.QwenVl, false),
	                Vae(ModuleKind.VaeQwen, SD_OptionsPacket.Krea2VaeModule, "qwen_image", false),
	            };
	        return Array.Empty<Role>();
	    }

	    public static string Pick(Role role, IReadOnlyList<ListedModule> installed){
	        if (installed == null || installed.Count == 0)
	            return role.PreferEvenIfUnlisted ? role.PreferredFile : "";
	        for (int i = 0; i < installed.Count; i++){
	            var file = installed[i];
	            if (file.Kind != role.Kind) continue;
	            if (role.Hidden != 0 && file.Hidden != role.Hidden) continue;
	            if (!string.IsNullOrEmpty(file.FileName)) return file.FileName;
	        }
	        return "";
	    }

	    static bool TryClassifyFile(string absolutePath, out ListedModule listed){
	        listed = default;
	        try {
	            long ticks = File.GetLastWriteTimeUtc(absolutePath).Ticks;
	            if (_headerCache.TryGetValue(absolutePath, out var cached) && cached.writeTicks == ticks){
	                listed = cached.module;
	                return true;
	            }
	            if (!ControlNetSafetensorsHeader.TryReadTensorIndex(absolutePath, out var names, out var dims, out _))
	                return false;
	            ModuleKind kind = Classify(names, dims, out int hidden);
	            listed = new ListedModule(Path.GetFileName(absolutePath), kind, hidden);
	            _headerCache[absolutePath] = new CacheEntry { writeTicks = ticks, module = listed };
	            return true;
	        } catch {
	            return false;
	        }
	    }

	    static Role[] FluxClipRoles() => new[] {
	        Text(ModuleKind.ClipL, 0, SD_OptionsPacket.Flux1ClipModule, ForgeNeoUnetArchitecture.Embedded.ClipL, true),
	        Text(ModuleKind.T5, 0, SD_OptionsPacket.Flux1T5Module, ForgeNeoUnetArchitecture.Embedded.T5, true),
	        Vae(ModuleKind.VaeFlux1, SD_OptionsPacket.Flux1VaeModule, "ae", true),
	    };

	    /// <summary>Chroma's pipeline text encoder is T5. CLIP-L is not a slot on that model.</summary>
	    static Role[] ChromaRoles() => new[] {
	        Text(ModuleKind.T5, 0, SD_OptionsPacket.Flux1T5Module, ForgeNeoUnetArchitecture.Embedded.T5, true),
	        Vae(ModuleKind.VaeFlux1, SD_OptionsPacket.Flux1VaeModule, "ae", true),
	    };

	    static Role[] KleinRoles(string checkpointName){
	        int hidden = KleinHidden(checkpointName);
	        string preferred = hidden == 4096
	            ? "qwen3_8b.safetensors"
	            : SD_OptionsPacket.KleinTextEncoderModule;
	        return new[] {
	            Text(ModuleKind.Qwen3, hidden, preferred, ForgeNeoUnetArchitecture.Embedded.QwenText, true),
	            Vae(ModuleKind.VaeFlux2, SD_OptionsPacket.KleinVaeModule, "flux2_klein", true),
	        };
	    }

	    /// <summary>
	    /// Flux.2 unet width from the header. 4096 is the 9B stack (Qwen 8B). 3072 is 4B (Qwen 4B).
	    /// The filename token is used only when that width was not in the header.
	    /// </summary>
	    static int KleinHidden(string checkpointName){
	        var arch = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        if (arch.kind == ForgeNeoUnetArchitecture.Kind.Flux2 && arch.ditHidden >= 4096)
	            return 4096;
	        if (arch.kind == ForgeNeoUnetArchitecture.Kind.Flux2 && arch.ditHidden > 0)
	            return 2560;
	        string n = checkpointName ?? "";
	        if (SD_VAE.VaeLabelContainsToken(n, "9b")) return 4096;
	        return 2560;
	    }

	    static Role[] KreaRoles() => new[] {
	        Text(ModuleKind.Qwen3Vl, 0, SD_OptionsPacket.Krea2TextEncoderModule, ForgeNeoUnetArchitecture.Embedded.QwenVl, true),
	        Vae(ModuleKind.VaeQwen, SD_OptionsPacket.Krea2VaeModule, "qwen_image", true),
	    };

	    static Role Text(ModuleKind kind, int hidden, string preferred, ForgeNeoUnetArchitecture.Embedded skip, bool preferEvenIfUnlisted) =>
	        new Role(kind, hidden, preferred, skip, false, "", preferEvenIfUnlisted);

	    static Role Vae(ModuleKind kind, string preferred, string match, bool preferEvenIfUnlisted) =>
	        new Role(kind, 0, preferred, ForgeNeoUnetArchitecture.Embedded.Vae, true, match, preferEvenIfUnlisted);
	}
}
