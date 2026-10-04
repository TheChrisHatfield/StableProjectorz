using System;
using System.Collections.Generic;

namespace spz {

	/// <summary>
	/// Resolves ControlNet alwayson fields for Forge (classic and Neo). FLUX.1 Union-Pro uses the
	/// same alwayson unit shape as SDXL Union/Promax: baked viewport Depth, module None,
	/// type_filter Depth. Gen Art always POSTs Forge /sdapi — not a separate ComfyUI server.
	/// Neo convert_control_type(unit.type_filter) is how Union mode is selected.
	/// InstantX FLUX Union-Pro uses a different mode table than SDXL Union (Depth is 2, not 1).
	/// SPZ still sends Neo type_filter strings; Forge remaps convert_control_type ints.
	/// </summary>
	public static class ControlNetForgeWire {
	    public enum WireFamily {
	        ClassicSd15OrXl,
	        /// <summary>FLUX Union-Pro, Fun-Union, SDXL Union/Promax — multi-mode weights.</summary>
	        UnionMultimode,
	        FluxDedicated,
	        SkippedOtherPath, // Klein ImageStitch, etc.
	    }

	    public struct WireRequest {
	        public string checkpointName;
	        public string controlNetModelName;
	        public WhatImageToSend_CTRLNET whatToSend;
	        public string uiPreprocessorModule;
	    }

	    public struct WireResult {
	        public WireFamily family;
	        public string module;
	        public string unionControlType; // Mikubill A1111 field; Forge Neo ignores this
	        /// <summary>
	        /// Forge Neo Control Type radio (<c>ControlNetUnit.type_filter</c>). Union-Pro uses this
	        /// as <c>convert_control_type</c> — <c>union_control_type</c> is dropped by Neo from_dict.
	        /// </summary>
	        public string typeFilter;
	        public string note;
	    }

	    static readonly Dictionary<string, string> PreprocessorHintToUnionType =
	        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
	            { "depth", "Depth" },
	            { "canny", "Canny" },
	            { "lineart", "Lineart" },
	            { "line_art", "Lineart" },
	            { "openpose", "OpenPose" },
	            { "pose", "OpenPose" },
	            { "dwpose", "OpenPose" },
	            { "mlsd", "MLSD" },
	            { "softedge", "SoftEdge" },
	            { "hed", "SoftEdge" },
	            { "scribble", "Scribble" },
	            { "tile", "Tile" },
	            { "gray", "Gray" },
	            { "grey", "Gray" },
	        };

	    public static WireFamily ClassifyFamily(string checkpointName, string controlNetModelName){
	        return ControlNetArchitectureRouter.WireFamilyFor(checkpointName, controlNetModelName);
	    }

	    /// <summary>SDXL Union / Promax (not FLUX Fun-Union).</summary>
	    public static bool ControlNetModelLooksSdxlUnion(string cnModelName){
	        if (string.IsNullOrEmpty(cnModelName)) return false;
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(cnModelName)) return false;
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(cnModelName)) return false;
	        string n = cnModelName.ToLowerInvariant().Replace('\\', '/');
	        if (n.Equals("none") || !n.Contains("union")) return false;
	        return ControlNetUnit_Dropdowns.ControlNetModelLooksXl(cnModelName)
	               || n.Contains("sdxl") || n.Contains("union_promax") || n.Contains("union-pro");
	    }

	    /// <summary>
	    /// Single-purpose FLUX ControlNet (XLabs / Shakker depth-v3, canny, …) — not Union / Fun-Union.
	    /// </summary>
	    public static bool ControlNetModelLooksFluxDedicated(string cnModelName){
	        if (string.IsNullOrEmpty(cnModelName)) return false;
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(cnModelName)) return false;
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(cnModelName)) return false;
	        string n = cnModelName.ToLowerInvariant().Replace('\\', '/');
	        if (n.Equals("none")) return false;
	        bool fluxish = SD_VAE.VaeLabelContainsToken(n, "flux") || n.Contains("xlabs");
	        if (!fluxish) return false;
	        // Redux / IP-Adapter filenames are Flux-adjacent but not InstantX mesh-depth ControlNet.
	        if (n.Contains("redux") || n.Contains("ip-adapter") || n.Contains("ipadapter")
	            || n.Contains("ip_adapter"))
	            return false;
	        return n.Contains("depth") || n.Contains("canny") || n.Contains("pose")
	               || n.Contains("fill");
	    }

	    public static WireResult Resolve(in WireRequest req){
	        var family = ClassifyFamily(req.checkpointName, req.controlNetModelName);
	        string uiModule = NormalizeModule(req.uiPreprocessorModule);
	        var arch = ControlNetArchitectureRouter.Classify(req.controlNetModelName);
	        if (arch.kind == ControlNetArchitecture.Kind.AnimaLlLite
	            && req.whatToSend == WhatImageToSend_CTRLNET.Depth){
	            return new WireResult {
	                family = WireFamily.ClassicSd15OrXl,
	                module = "None",
	                unionControlType = null,
	                note = "anima_baked_depth",
	            };
	        }

	        switch (family) {
	            case WireFamily.SkippedOtherPath:
	                return new WireResult {
	                    family = family,
	                    module = uiModule,
	                    unionControlType = null,
	                    note = "klein_or_skip",
	                };
	            case WireFamily.ClassicSd15OrXl:
	                return new WireResult {
	                    family = family,
	                    module = ResolveClassicModule(req.whatToSend, uiModule),
	                    unionControlType = null,
	                    note = "classic",
	                };
	            case WireFamily.FluxDedicated:
	                return new WireResult {
	                    family = family,
	                    module = ResolveFluxDedicatedModule(req.whatToSend, uiModule),
	                    unionControlType = null,
	                    note = "flux_dedicated",
	                };
	            case WireFamily.UnionMultimode:
	                return ResolveUnionMultimode(req.whatToSend, uiModule);
	            default:
	                return new WireResult {
	                    family = WireFamily.ClassicSd15OrXl,
	                    module = uiModule,
	                    unionControlType = null,
	                    note = "fallback",
	                };
	        }
	    }

	    public static void ApplyWireToArgs(ControlNetUnit_NetworkArgs args, in WireRequest req){
	        if (args == null) return;
	        var wire = Resolve(req);
	        args.module = wire.module;
	        args.union_control_type = wire.unionControlType;
	        args.type_filter = wire.typeFilter;
	    }

	    static WireResult ResolveUnionMultimode(WhatImageToSend_CTRLNET whatToSend, string uiModule){
	        // Viewport depth plate (same contract as SDXL): no server preprocessor; Union mode explicit.
	        if (whatToSend == WhatImageToSend_CTRLNET.Depth){
	            return WithUnionMode("None", "Depth", "union_baked_depth");
	        }

	        if (whatToSend == WhatImageToSend_CTRLNET.Normals){
	            string nModule = string.IsNullOrEmpty(uiModule) || uiModule == "None" ? "normalbae" : uiModule;
	            return WithUnionMode(nModule, "NormalMap", "union_normals");
	        }

	        string unionType = InferUnionTypeFromPreprocessor(uiModule);
	        if (whatToSend == WhatImageToSend_CTRLNET.ContentCam
	            || whatToSend == WhatImageToSend_CTRLNET.CustomFile){
	            if (string.IsNullOrEmpty(unionType))
	                unionType = "Depth"; // Gen Art default when arming Depth on Union pick
	            string module = uiModule;
	            if (string.IsNullOrEmpty(module) || module == "None")
	                module = DefaultPreprocessorForUnionType(unionType);
	            return WithUnionMode(module, unionType, "union_rgb_or_file");
	        }

	        return WithUnionMode(uiModule, unionType, "union_default");
	    }

	    static WireResult WithUnionMode(string module, string unionType, string note){
	        if (string.IsNullOrEmpty(unionType))
	            unionType = "Depth";
	        return new WireResult {
	            family = WireFamily.UnionMultimode,
	            module = module,
	            unionControlType = unionType,
	            typeFilter = ToForgeNeoTypeFilter(unionType),
	            note = note,
	        };
	    }

	    /// <summary>
	    /// Forge Neo <c>convert_control_type</c> matches these as substrings of UNION_CONTROLNET_TYPES keys.
	    /// </summary>
	    public static string ToForgeNeoTypeFilter(string unionType){
	        if (string.IsNullOrEmpty(unionType)) return "Depth";
	        switch (unionType) {
	            case "Depth": return "Depth";
	            case "Canny":
	            case "MLSD":
	            case "Lineart": return unionType;
	            case "OpenPose": return "OpenPose";
	            case "SoftEdge":
	            case "Scribble": return "SoftEdge";
	            case "Tile": return "Tile";
	            case "NormalMap":
	            case "Normals": return "NormalMap";
	            case "Inpaint": return "Inpaint";
	            default: return unionType;
	        }
	    }

	    static string DefaultPreprocessorForUnionType(string unionType){
	        if (string.IsNullOrEmpty(unionType)) return "None";
	        switch (unionType) {
	            case "Depth": return "depth_anything_v2";
	            case "Canny": return "canny";
	            case "OpenPose": return "dwpose";
	            case "MLSD": return "mlsd";
	            case "SoftEdge": return "softedge_hed";
	            case "Lineart": return "lineart_standard";
	            case "Tile": return "tile_resample";
	            default: return "None";
	        }
	    }

	    static string ResolveClassicModule(WhatImageToSend_CTRLNET whatToSend, string uiModule){
	        if (whatToSend == WhatImageToSend_CTRLNET.Depth
	            && (string.IsNullOrEmpty(uiModule) || uiModule == "None"))
	            return "None";
	        return uiModule;
	    }

	    static string ResolveFluxDedicatedModule(WhatImageToSend_CTRLNET whatToSend, string uiModule){
	        if (whatToSend == WhatImageToSend_CTRLNET.Depth)
	            return "None";
	        return uiModule;
	    }

	    static string InferUnionTypeFromPreprocessor(string uiModule){
	        if (string.IsNullOrEmpty(uiModule) || uiModule == "None") return null;
	        string low = uiModule.ToLowerInvariant();
	        foreach (var kv in PreprocessorHintToUnionType){
	            if (low.Contains(kv.Key))
	                return kv.Value;
	        }
	        return null;
	    }

	    static string NormalizeModule(string module){
	        if (string.IsNullOrEmpty(module)) return "None";
	        if (module.Equals("none", StringComparison.OrdinalIgnoreCase)) return "None";
	        return module;
	    }
	}
}
