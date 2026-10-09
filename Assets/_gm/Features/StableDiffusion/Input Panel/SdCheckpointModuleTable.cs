using System;

namespace spz {

	/// <summary>
	/// Extra Forge modules for the checkpoint currently selected in <see cref="SD_Neural_Models"/>.
	/// The family comes from the safetensors header. The filename is used only when that header
	/// was not read, or when two Flux.2 files share a header and only one of them needs modules.
	/// </summary>
	public readonly struct SdCheckpointModules {
	    public readonly string TextEncoderModule;
	    public readonly string TextEncoderModule2;
	    public readonly string VaeModule;
	    public readonly string VaeMatchToken;
	    /// <summary>Klein must send its VAE even when the dropdown still says None.</summary>
	    public readonly bool ForceVaeUnlessDropdownMatches;

	    public SdCheckpointModules(string textEncoder, string vaeModule, string vaeMatchToken, bool forceVaeUnlessDropdownMatches, string textEncoder2 = ""){
	        TextEncoderModule = textEncoder ?? "";
	        TextEncoderModule2 = textEncoder2 ?? "";
	        VaeModule = vaeModule ?? "";
	        VaeMatchToken = vaeMatchToken ?? "";
	        ForceVaeUnlessDropdownMatches = forceVaeUnlessDropdownMatches;
	    }

	    public string[] AdditionalModules{
	        get{
	            var list = new System.Collections.Generic.List<string>(3);
	            if (!string.IsNullOrEmpty(TextEncoderModule)) list.Add(TextEncoderModule);
	            if (!string.IsNullOrEmpty(TextEncoderModule2)) list.Add(TextEncoderModule2);
	            if (!string.IsNullOrEmpty(VaeModule)) list.Add(VaeModule);
	            return list.ToArray();
	        }
	    }

	    public string ResolveOutboundVae(string dropdownVae){
	        bool dropdownMatches = !string.IsNullOrEmpty(dropdownVae)
	            && !string.IsNullOrEmpty(VaeMatchToken)
	            && SD_VAE.VaeLabelContainsToken(dropdownVae, VaeMatchToken);
	        if (ForceVaeUnlessDropdownMatches)
	            return dropdownMatches ? dropdownVae : VaeModule;
	        if (dropdownMatches) return dropdownVae;
	        bool unset = string.IsNullOrEmpty(dropdownVae)
	            || dropdownVae.Equals("None", StringComparison.OrdinalIgnoreCase)
	            || dropdownVae.Equals("Automatic", StringComparison.OrdinalIgnoreCase);
	        // A Klein VAE left on a Krea checkpoint is not a user choice of "ae".
	        if (unset || IsOtherFamilyModuleVae(dropdownVae))
	            return VaeModule;
	        return dropdownVae;
	    }

	    bool IsOtherFamilyModuleVae(string dropdownVae){
	        if (string.IsNullOrEmpty(dropdownVae)) return false;
	        if (!string.Equals(VaeMatchToken, "flux2_klein", StringComparison.OrdinalIgnoreCase)
	            && SD_VAE.VaeLabelContainsToken(dropdownVae, "flux2_klein"))
	            return true;
	        if (!string.Equals(VaeMatchToken, "qwen_image", StringComparison.OrdinalIgnoreCase)
	            && SD_VAE.VaeLabelContainsToken(dropdownVae, "qwen_image"))
	            return true;
	        return false;
	    }
	}

	public static class SdCheckpointModuleTable {
	    public static bool TryResolve(string checkpointName, out SdCheckpointModules modules) =>
	        TryResolve(checkpointName, null, out modules);

	    /// <param name="installedModules">
	    /// Header-classified files from the Forge text-encoder and VAE folders.
	    /// Null means those folders were not read, so each role uses its usual file name.
	    /// </param>
	    public static bool TryResolve(string checkpointName, System.Collections.Generic.IReadOnlyList<SdForgeExternalModules.ListedModule> installedModules, out SdCheckpointModules modules){
	        modules = default;
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        var roles = SdForgeExternalModules.RolesFor(checkpointName);
	        if (roles == null || roles.Length == 0) return false;

	        var arch = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        bool forceVae = SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName);
	        string text = "";
	        string text2 = "";
	        string vae = "";
	        string vaeToken = "";
	        bool any = false;
	        for (int i = 0; i < roles.Length; i++){
	            var role = roles[i];
	            if (arch.kind != ForgeNeoUnetArchitecture.Kind.Unknown
	                && role.SkipWhenEmbedded != ForgeNeoUnetArchitecture.Embedded.None
	                && (arch.embedded & role.SkipWhenEmbedded) == role.SkipWhenEmbedded)
	                continue;
	            string picked = SdForgeExternalModules.Pick(role, installedModules);
	            if (string.IsNullOrEmpty(picked)) continue;
	            any = true;
	            if (role.IsVae){
	                vae = picked;
	                vaeToken = role.VaeMatchToken;
	            } else if (text.Length == 0){
	                text = picked;
	            } else {
	                text2 = picked;
	            }
	        }
	        if (!any) return false;
	        modules = new SdCheckpointModules(text, vae, vaeToken, forceVae, text2);
	        return true;
	    }

	    /// <summary>
	    /// Anima's pipeline loads Qwen3 0.6B (hidden 1024). A scanned folder with only the
	    /// Klein 4B encoder is not that file. Null means the folders were not read.
	    /// </summary>
	    public static bool TryAnimaMissingTextEncoderMessage(
	        string checkpointName,
	        System.Collections.Generic.IReadOnlyList<SdForgeExternalModules.ListedModule> installed,
	        out string message){
	        message = null;
	        if (installed == null || !SD_OptionsPacket.CheckpointLooksAnima(checkpointName))
	            return false;
	        var arch = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        if (arch.kind != ForgeNeoUnetArchitecture.Kind.Unknown
	            && (arch.embedded & ForgeNeoUnetArchitecture.Embedded.QwenText) == ForgeNeoUnetArchitecture.Embedded.QwenText)
	            return false;
	        for (int i = 0; i < installed.Count; i++){
	            var file = installed[i];
	            if (file.Kind == SdForgeExternalModules.ModuleKind.Qwen3 && file.Hidden == 1024)
	                return false;
	        }
	        string stem = checkpointName ?? "";
	        stem = stem.Replace('\\', '/');
	        int slash = stem.LastIndexOf('/');
	        if (slash >= 0 && slash < stem.Length - 1) stem = stem.Substring(slash + 1);
	        if (stem.EndsWith(".safetensors", System.StringComparison.OrdinalIgnoreCase))
	            stem = stem.Substring(0, stem.Length - ".safetensors".Length);
	        if (string.IsNullOrEmpty(stem)) stem = "This checkpoint";
	        message = stem + " needs a Qwen3 0.6B text encoder (width 1024). The text-encoder folder has none. This is not an error in the checkpoint. Add qwen3_0.6b.safetensors there. The 4B Klein encoder is a different width and will not be used.";
	        return true;
	    }
}
}
