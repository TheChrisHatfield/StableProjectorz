using System;

namespace spz {

	/// <summary>How Gen Art attaches mesh geometry (depth / structure) for a checkpoint family.</summary>
	public enum GenArtMeshDepthPath {
	    /// <summary>No mesh-depth route detected (missing CN catalog or unknown checkpoint).</summary>
	    None = 0,
	    /// <summary>SDXL <c>diffusers_xl_depth_full</c> (and kin). Strong lock; SDXL subject-scale bias.</summary>
	    SdxlClassicDepth = 1,
	    /// <summary>SD1.5 depth CN.</summary>
	    Sd15ClassicDepth = 2,
	    /// <summary>FLUX.1 InstantX / Union-Pro always-on depth.</summary>
	    Flux1UnionDepth = 3,
	    /// <summary>FLUX.2-dev Fun-Controlnet-Union.</summary>
	    Flux2FunUnionDepth = 4,
	    /// <summary>Anima LLLite DiT depth.</summary>
	    AnimaLlLiteDepth = 5,
	    /// <summary>Flux.2 Klein ImageStitch / structure channel (not Fun-Union).</summary>
	    KleinStructureChannel = 6,
	    /// <summary>Forge DiT without SPZ mesh-depth CN pairing (Krea-2, Wan, Lumina, …).</summary>
	    DiTWithoutForgeMeshCn = 7,
	    /// <summary>Krea-2 depth-control LoRA + per-camera gen-resolution mesh depth (img2img init).</summary>
	    Krea2DepthLoRA = 8,
	}

	/// <summary>
	/// Header- and family-aware Gen Art routing (not a static model allowlist).
	/// Separates (1) SDXL-style viewport subject-scale coupling from
	/// (2) whether mesh depth is applied at generation resolution via a matched ControlNet / structure path.
	/// </summary>
	public readonly struct GenArtMeshRoutingProfile {
	    public GenArtMeshDepthPath MeshDepthPath { get; }
	    public ForgeNeoUnetArchitecture.Kind CheckpointKind { get; }
	    /// <summary>True for SDXL checkpoints — distant / small-in-frame detail tends to degrade.</summary>
	    public bool SubjectScaleCoupledToViewport { get; }
	    /// <summary>
	    /// Multi View Z depth is rendered at gen resolution and can lock mesh when <see cref="MeshDepthPath"/>
	    /// is a matched Forge mesh-depth route (not prompt-only DiT).
	    /// </summary>
	    public bool UsesGenResolutionMeshDepth { get; }
	    public string DetectNote { get; }

	    public GenArtMeshRoutingProfile(
	        GenArtMeshDepthPath meshDepthPath,
	        ForgeNeoUnetArchitecture.Kind checkpointKind,
	        bool subjectScaleCoupledToViewport,
	        bool usesGenResolutionMeshDepth,
	        string detectNote){
	        MeshDepthPath = meshDepthPath;
	        CheckpointKind = checkpointKind;
	        SubjectScaleCoupledToViewport = subjectScaleCoupledToViewport;
	        UsesGenResolutionMeshDepth = usesGenResolutionMeshDepth;
	        DetectNote = detectNote ?? "";
	    }

	    /// <summary>Gen Art gate may proceed without an active depth unit (Forge has no mesh CN for this DiT).</summary>
	    public bool BypassesForgeMeshControlNet =>
	        MeshDepthPath == GenArtMeshDepthPath.DiTWithoutForgeMeshCn;

	    public bool UsesKrea2DepthLoRA =>
	        MeshDepthPath == GenArtMeshDepthPath.Krea2DepthLoRA;

	    /// <summary>Checkpoint is not SDXL — subject detail is not on the SDXL proximity curve.</summary>
	    public bool IndependentSubjectScale => !SubjectScaleCoupledToViewport;

	    /// <summary>Needs a ControlNet model on disk + armed unit (Union / XL depth / LLLite).</summary>
	    public bool RequiresMeshControlNetCatalog =>
	        MeshDepthPath == GenArtMeshDepthPath.SdxlClassicDepth
	        || MeshDepthPath == GenArtMeshDepthPath.Sd15ClassicDepth
	        || MeshDepthPath == GenArtMeshDepthPath.Flux1UnionDepth
	        || MeshDepthPath == GenArtMeshDepthPath.Flux2FunUnionDepth
	        || MeshDepthPath == GenArtMeshDepthPath.AnimaLlLiteDepth;

	    public bool UsesKleinStructureChannel =>
	        MeshDepthPath == GenArtMeshDepthPath.KleinStructureChannel;

	    /// <summary>
	    /// No Forge mesh ControlNet. Depth is the img2img init. An optional Custom File
	    /// on a None unit is an extra reference image. Add the next family in
	    /// <see cref="SdGenArtMeshRouting.IsImg2ImgDepthPlatePath"/>.
	    /// </summary>
	    public bool UsesImg2ImgDepthPlate =>
	        SdGenArtMeshRouting.IsImg2ImgDepthPlatePath(MeshDepthPath);

	    public bool AcceptsExtraReferenceImage => UsesImg2ImgDepthPlate;
	}

	public static class SdGenArtMeshRouting {
	    public static GenArtMeshRoutingProfile Resolve(string checkpointName){
	        return Resolve(checkpointName, controlNetModelName: null);
	    }

	    /// <param name="controlNetModelName">Active depth CN selection, or null/None.</param>
	    public static GenArtMeshRoutingProfile Resolve(
	        string checkpointName,
	        string controlNetModelName){
	        if (string.IsNullOrEmpty(checkpointName)
	            || checkpointName.Equals("None", StringComparison.OrdinalIgnoreCase)){
	            return new GenArtMeshRoutingProfile(
	                GenArtMeshDepthPath.None,
	                ForgeNeoUnetArchitecture.Kind.Unknown,
	                subjectScaleCoupledToViewport: false,
	                usesGenResolutionMeshDepth: false,
	                "empty_checkpoint");
	        }

	        var arch = ForgeNeoCheckpointRouter.TryClassify(checkpointName);
	        GenArtMeshDepthPath path = ClassifyPath(checkpointName, arch);
	        bool sdxlCoupled = ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName);

	        bool genResDepth = path switch {
	            GenArtMeshDepthPath.KleinStructureChannel => true,
	            GenArtMeshDepthPath.Krea2DepthLoRA => SD_Krea2DepthChannel.IsDepthLoRAInstalled(),
	            GenArtMeshDepthPath.DiTWithoutForgeMeshCn => false,
	            GenArtMeshDepthPath.None => false,
	            _ => true,
	        };

	        if (!string.IsNullOrEmpty(controlNetModelName)
	            && !controlNetModelName.Equals("None", StringComparison.OrdinalIgnoreCase)){
	            if (path == GenArtMeshDepthPath.Krea2DepthLoRA) {
	                if (!ControlNetArchitectureRouter.IsKrea2DepthLoRACandidate(controlNetModelName)
	                    || !SD_OptionsPacket.CheckpointLooksKrea2(checkpointName))
	                    genResDepth = false;
	            } else if (ControlNetArchitectureRouter.IsFamilyMismatch(controlNetModelName, checkpointName)
	                || !ControlNetArchitectureRouter.ShouldAutoArmDepth(controlNetModelName, checkpointName)){
	                genResDepth = false;
	            } else if (path == GenArtMeshDepthPath.DiTWithoutForgeMeshCn) {
	                genResDepth = false;
	            }
	        } else if (path != GenArtMeshDepthPath.KleinStructureChannel
	                   && path != GenArtMeshDepthPath.Krea2DepthLoRA
	                   && path != GenArtMeshDepthPath.DiTWithoutForgeMeshCn
	                   && path != GenArtMeshDepthPath.None) {
	            genResDepth = false;
	        }

	        return new GenArtMeshRoutingProfile(
	            path,
	            arch.kind,
	            subjectScaleCoupledToViewport: sdxlCoupled,
	            usesGenResolutionMeshDepth: genResDepth,
	            arch.detectNote);
	    }

	    static GenArtMeshDepthPath ClassifyPath(
	        string checkpointName,
	        ForgeNeoUnetArchitecture arch){
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return GenArtMeshDepthPath.KleinStructureChannel;

	        if (SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName))
	            return GenArtMeshDepthPath.Flux2FunUnionDepth;

	        if (SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName))
	            return GenArtMeshDepthPath.Flux1UnionDepth;

	        if (SD_OptionsPacket.CheckpointLooksAnima(checkpointName))
	            return GenArtMeshDepthPath.AnimaLlLiteDepth;

	        if (SD_OptionsPacket.CheckpointLooksKrea2(checkpointName)){
	            if (SD_Krea2DepthChannel.IsDepthLoRAInstalled())
	                return GenArtMeshDepthPath.Krea2DepthLoRA;
	            return GenArtMeshDepthPath.DiTWithoutForgeMeshCn;
	        }

	        if (SD_OptionsPacket.CheckpointLooksForgeDitWithoutInstantXCn(checkpointName))
	            return GenArtMeshDepthPath.DiTWithoutForgeMeshCn;

	        if (ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName))
	            return GenArtMeshDepthPath.SdxlClassicDepth;

	        if (arch.kind == ForgeNeoUnetArchitecture.Kind.Unknown
	            && SD_OptionsPacket.CheckpointLooksFlux1(checkpointName))
	            return GenArtMeshDepthPath.Flux1UnionDepth;

	        return GenArtMeshDepthPath.Sd15ClassicDepth;
	    }

	    /// <summary>
	    /// Families that send mesh depth as the img2img picture and do not arm a ControlNet.
	    /// A new model of that kind is added here, not as another branch in the payload maker.
	    /// </summary>
	    public static bool IsImg2ImgDepthPlatePath(GenArtMeshDepthPath path){
	        return path == GenArtMeshDepthPath.Krea2DepthLoRA;
	    }

	    /// <summary>
	    /// Gen Art for this checkpoint does not need a Depth/Normals ControlNet unit.
	    /// The classic SD gate ("download a Depth Control Net") must not run for these families.
	    /// </summary>
	    public static bool AllowsGenArtWithoutControlNetUnit(string checkpointName){
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName)) return true;
	        var profile = Resolve(checkpointName);
	        return profile.UsesKrea2DepthLoRA
	            || profile.BypassesForgeMeshControlNet
	            || profile.UsesKleinStructureChannel;
	    }

	    /// <summary>
	    /// Pick the depth ControlNet list index for a checkpoint using header-aware pairing
	    /// (delegates to existing heal logic).
	    /// </summary>
	    public static int FindPreferredDepthModelIndex(string[] choices, string checkpointName){
	        return ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(choices, checkpointName);
	    }
	}
}
