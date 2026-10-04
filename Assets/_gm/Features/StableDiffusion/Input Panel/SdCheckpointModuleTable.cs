using System;

namespace spz {

	/// <summary>
	/// Extra Forge modules for the checkpoint currently selected in <see cref="SD_Neural_Models"/>.
	/// The family comes from the safetensors header. The filename is used only when that header
	/// was not read, or when two Flux.2 files share a header and only one of them needs modules.
	/// </summary>
	public readonly struct SdCheckpointModules {
	    public readonly string TextEncoderModule;
	    public readonly string VaeModule;
	    public readonly string VaeMatchToken;
	    /// <summary>Klein must send its VAE even when the dropdown still says None.</summary>
	    public readonly bool ForceVaeUnlessDropdownMatches;

	    public SdCheckpointModules(string textEncoder, string vaeModule, string vaeMatchToken, bool forceVaeUnlessDropdownMatches){
	        TextEncoderModule = textEncoder ?? "";
	        VaeModule = vaeModule ?? "";
	        VaeMatchToken = vaeMatchToken ?? "";
	        ForceVaeUnlessDropdownMatches = forceVaeUnlessDropdownMatches;
	    }

	    public string[] AdditionalModules => new[] { TextEncoderModule, VaeModule };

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
	    public static bool TryResolve(string checkpointName, out SdCheckpointModules modules){
	        modules = default;
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName)){
	            modules = new SdCheckpointModules(
	                SD_OptionsPacket.KleinTextEncoderModule,
	                SD_OptionsPacket.KleinVaeModule,
	                "flux2_klein",
	                forceVaeUnlessDropdownMatches: true);
	            return true;
	        }
	        if (SD_OptionsPacket.CheckpointNeedsKrea2Modules(checkpointName)){
	            modules = new SdCheckpointModules(
	                SD_OptionsPacket.Krea2TextEncoderModule,
	                SD_OptionsPacket.Krea2VaeModule,
	                "qwen_image",
	                forceVaeUnlessDropdownMatches: false);
	            return true;
	        }
	        return false;
	    }
	}
}
