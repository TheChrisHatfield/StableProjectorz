using System;
using System.Collections.Generic;
using System.IO;

namespace spz {

	/// <summary>
	/// Resolves a ControlNet dropdown name to a Forge family by sampling the file header
	/// (same properties Forge uses). Filename heuristics are fallback only.
	/// </summary>
	public static class ControlNetArchitectureRouter {
	    struct CacheEntry {
	        public long writeTicks;
	        public ControlNetArchitecture arch;
	    }

	    static readonly Dictionary<string, CacheEntry> _pathCache =
	        new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
	    static readonly Dictionary<string, ControlNetArchitecture> _testOverrides =
	        new Dictionary<string, ControlNetArchitecture>(StringComparer.OrdinalIgnoreCase);

	    static string _dirCacheFolder;
	    static long _dirCacheTicks;
	    static long _dirCacheForceUtcTicks;
	    static string[] _dirCacheNames;
	    static string[] _dirCacheFullPaths;
	    const long DirCacheForceGapTicks = 2L * TimeSpan.TicksPerSecond;

	    static int _modelListSig;
	    static bool _modelListCacheValid;
	    static bool _modelListHasFlux1Candidate;
	    static bool _modelListHasFlux2FunCandidate;
	    static bool _modelListHasAnimaCandidate;

	    /// <summary>EditMode: inject keys as if the named weight were on disk (Krea, etc.).</summary>
	    public static void SetTestKeys(string modelListName, IReadOnlyList<string> keys){
	        string id = NormalizeModelListName(modelListName);
	        if (string.IsNullOrEmpty(id)) return;
	        var arch = ControlNetArchitecture.ClassifyFromKeys(keys);
	        _testOverrides[id] = arch;
	        string stem = Path.GetFileNameWithoutExtension(id);
	        if (!string.IsNullOrEmpty(stem))
	            _testOverrides[stem] = arch;
	        _modelListCacheValid = false;
	    }

	    public static void ClearTestKeys(){
	        _testOverrides.Clear();
	        _pathCache.Clear();
	        _dirCacheFolder = null;
	        _dirCacheNames = null;
	        _dirCacheFullPaths = null;
	        _dirCacheForceUtcTicks = 0;
	        _modelListSig = 0;
	        _modelListCacheValid = false;
	        _modelListHasFlux1Candidate = false;
	        _modelListHasFlux2FunCandidate = false;
	        _modelListHasAnimaCandidate = false;
	    }

	    static bool TryGetOverride(string normalizedId, out ControlNetArchitecture arch){
	        arch = default;
	        if (string.IsNullOrEmpty(normalizedId)) return false;
	        if (_testOverrides.TryGetValue(normalizedId, out arch)) return true;
	        string stem = Path.GetFileNameWithoutExtension(normalizedId);
	        if (!string.IsNullOrEmpty(stem) && _testOverrides.TryGetValue(stem, out arch))
	            return true;
	        return false;
	    }

	    public static ControlNetArchitecture Classify(string modelListName){
	        if (string.IsNullOrEmpty(modelListName)
	            || modelListName.Equals("None", StringComparison.OrdinalIgnoreCase))
	            return new ControlNetArchitecture(ControlNetArchitecture.Kind.Unknown, "none");

	        string id = NormalizeModelListName(modelListName);
	        if (TryGetOverride(id, out var testArch))
	            return testArch;

	        if (TryFindLocalFile(modelListName, out string path)
	            && TryClassifyFile(path, out var fromFile)
	            && fromFile.kind != ControlNetArchitecture.Kind.Unknown)
	            return fromFile;

	        return GuessFromFileName(modelListName);
	    }

	    public static ControlNetForgeWire.WireFamily WireFamilyFor(
	        string checkpointName, string controlNetModelName){
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return ControlNetForgeWire.WireFamily.SkippedOtherPath;
	        if (IsKrea2DepthLoRACandidate(controlNetModelName)
	            && SD_OptionsPacket.CheckpointLooksKrea2(checkpointName))
	            return ControlNetForgeWire.WireFamily.SkippedOtherPath;
	        var arch = Classify(controlNetModelName);
	        if (arch.kind != ControlNetArchitecture.Kind.Unknown)
	            return arch.ToWireFamily();
	        return GuessWireFamilyFromFileName(controlNetModelName);
	    }

	    /// <summary>
	    /// True if Forge's model_list contains a FLUX.1 InstantX/union candidate.
	    /// Cached on list identity so Gen Art <c>isCanGenerate</c> does not re-sniff headers every frame.
	    /// </summary>
	    public static bool ModelListHasFlux1AlwaysOnCandidate(string[] modelList){
	        int sig = 0;
	        if (modelList != null){
	            unchecked {
	                sig = 17;
	                for (int i = 0; i < modelList.Length; i++){
	                    string n = modelList[i] ?? "";
	                    sig = sig * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(n);
	                }
	            }
	        }
	        EnsureModelListFamilyCache(modelList, sig);
	        return _modelListHasFlux1Candidate;
	    }

	    public static bool ModelListHasFlux2FunCandidate(string[] modelList){
	        int sig = 0;
	        if (modelList != null){
	            unchecked {
	                sig = 17;
	                for (int i = 0; i < modelList.Length; i++){
	                    string n = modelList[i] ?? "";
	                    sig = sig * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(n);
	                }
	            }
	        }
	        EnsureModelListFamilyCache(modelList, sig);
	        return _modelListHasFlux2FunCandidate;
	    }

	    public static bool ModelListHasAnimaLlLiteCandidate(string[] modelList){
	        int sig = 0;
	        if (modelList != null){
	            unchecked {
	                sig = 17;
	                for (int i = 0; i < modelList.Length; i++){
	                    string n = modelList[i] ?? "";
	                    sig = sig * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(n);
	                }
	            }
	        }
	        EnsureModelListFamilyCache(modelList, sig);
	        return _modelListHasAnimaCandidate;
	    }

	    static void EnsureModelListFamilyCache(string[] modelList, int sig){
	        if (_modelListCacheValid && sig == _modelListSig)
	            return;
	        _modelListCacheValid = true;
	        _modelListSig = sig;
	        bool flux1 = false, flux2 = false, anima = false;
	        if (modelList != null){
	            for (int i = 0; i < modelList.Length; i++){
	                if (!flux1 && IsFlux1AlwaysOnCandidate(modelList[i]))
	                    flux1 = true;
	                if (!flux2 && IsFlux2FunAlwaysOnCandidate(modelList[i]))
	                    flux2 = true;
	                if (!anima && IsAnimaLlLiteAlwaysOnCandidate(modelList[i]))
	                    anima = true;
	                if (flux1 && flux2 && anima) break;
	            }
	        }
	        _modelListHasFlux1Candidate = flux1;
	        _modelListHasFlux2FunCandidate = flux2;
	        _modelListHasAnimaCandidate = anima;
	    }

	    public static bool IsAnimaLlLiteAlwaysOnCandidate(string modelListName){
	        if (string.IsNullOrEmpty(modelListName)
	            || modelListName.Equals("None", StringComparison.OrdinalIgnoreCase))
	            return false;
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(modelListName))
	            return true;
	        return Classify(modelListName).kind == ControlNetArchitecture.Kind.AnimaLlLite;
	    }

	    public static bool IsFlux2FunAlwaysOnCandidate(string modelListName){
	        if (string.IsNullOrEmpty(modelListName)
	            || modelListName.Equals("None", StringComparison.OrdinalIgnoreCase))
	            return false;
	        return Classify(modelListName).IsFlux2FunUnion;
	    }
	    public static bool IsFlux1AlwaysOnCandidate(string modelListName){
	        if (string.IsNullOrEmpty(modelListName)
	            || modelListName.Equals("None", StringComparison.OrdinalIgnoreCase))
	            return false;
	        var arch = Classify(modelListName);
	        if (arch.kind == ControlNetArchitecture.Kind.FluxIpAdapter)
	            return false;
	        if (arch.IsFlux2FunUnion) return false;
	        if (arch.IsInstantXFlux) return true;
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(modelListName))
	            return false;
	        return ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(modelListName)
	               || ControlNetForgeWire.ControlNetModelLooksFluxDedicated(modelListName);
	    }

	    public static bool IsKrea2DepthLoRACandidate(string modelListName){
	        if (string.IsNullOrEmpty(modelListName)
	            || modelListName.Equals("None", StringComparison.OrdinalIgnoreCase))
	            return false;
	        if (Classify(modelListName).kind == ControlNetArchitecture.Kind.Krea2DepthLoRA)
	            return true;
	        return ControlNetUnit_Dropdowns.ControlNetModelLooksKrea2DepthLoRA(modelListName);
	    }

	    public static bool ShouldAutoArmDepth(string modelListName, string checkpointName){
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return false;
	        var arch = Classify(modelListName);
	        if (arch.kind == ControlNetArchitecture.Kind.Krea2DepthLoRA)
	            return false;
	        if (arch.IsInstantXFlux)
	            return SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName);
	        if (arch.kind == ControlNetArchitecture.Kind.FluxIpAdapter)
	            return false;
	        if (arch.kind == ControlNetArchitecture.Kind.AnimaLlLite
	            || ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(modelListName))
	            return SD_OptionsPacket.CheckpointLooksAnima(checkpointName);
	        if (arch.IsFlux2FunUnion)
	            return SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName);
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(modelListName)
	            && SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName))
	            return true;
	        if (SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName)
	            && IsFlux1AlwaysOnCandidate(modelListName))
	            return true;
	        return arch.IsUnionMultimode && SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName);
	    }

	    public static bool IsFamilyMismatch(string controlNetModelName, string checkpointName){
	        if (string.IsNullOrEmpty(controlNetModelName)
	            || controlNetModelName.Equals("None", StringComparison.OrdinalIgnoreCase))
	            return false;
	        if (string.IsNullOrEmpty(checkpointName)) return false;
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return true;

	        var arch = Classify(controlNetModelName);
	        // The depth LoRA is never a ControlNet slot, including on a Krea-2 checkpoint.
	        if (arch.kind == ControlNetArchitecture.Kind.Krea2DepthLoRA)
	            return true;
	        if (arch.IsInstantXFlux)
	            return !SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName);
	        if (arch.kind == ControlNetArchitecture.Kind.FluxIpAdapter)
	            return !SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName);
	        if (arch.kind == ControlNetArchitecture.Kind.AnimaLlLite
	            || ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(controlNetModelName))
	            return !SD_OptionsPacket.CheckpointLooksAnima(checkpointName);
	        if (arch.IsFlux2FunUnion)
	            return !SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName);

	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(controlNetModelName))
	            return !SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName);
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(controlNetModelName))
	            return !SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName);
	        if (SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName))
	            return true;
	        // Remaining InstantX-host leftovers (SDXL union_promax, unknown, LoRA, LLLite, CLDM).
	        if (SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName))
	            return true;
	        if (SD_OptionsPacket.CheckpointLooksForgeDitWithoutInstantXCn(checkpointName))
	            return true;
	        return ControlNetUnit_Dropdowns.ControlNetModelLooksXl(controlNetModelName)
	               != ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName);
	    }

	    public static int FindPreferredFlux1Index(string[] choices){
	        if (choices == null || choices.Length == 0) return -1;
	        int bestUnion = -1, bestInstantX = -1, nameUnion = -1, nameDedicated = -1;
	        for (int i = 0; i < choices.Length; i++){
	            string c = choices[i];
	            if (string.IsNullOrEmpty(c) || c.Equals("None", StringComparison.OrdinalIgnoreCase))
	                continue;
	            var arch = Classify(c);
	            if (arch.kind == ControlNetArchitecture.Kind.FluxIpAdapter
	                || arch.IsFlux2FunUnion)
	                continue;
	            if (arch.kind == ControlNetArchitecture.Kind.InstantXFluxUnion && bestUnion < 0)
	                bestUnion = i;
	            if (arch.IsInstantXFlux && bestInstantX < 0)
	                bestInstantX = i;
	            if (nameUnion < 0 && ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(c))
	                nameUnion = i;
	            if (nameDedicated < 0 && ControlNetForgeWire.ControlNetModelLooksFluxDedicated(c))
	                nameDedicated = i;
	        }
	        if (bestUnion >= 0) return bestUnion;
	        if (bestInstantX >= 0) return bestInstantX;
	        if (nameUnion >= 0) return nameUnion;
	        return nameDedicated;
	    }

	    public static string NormalizeModelListName(string modelListName){
	        if (string.IsNullOrEmpty(modelListName)) return "";
	        string n = modelListName.Trim();
	        int bracket = n.LastIndexOf('[');
	        if (bracket > 0) n = n.Substring(0, bracket).TrimEnd();
	        return n;
	    }

	    static ControlNetArchitecture GuessFromFileName(string modelListName){
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(modelListName))
	            return new ControlNetArchitecture(ControlNetArchitecture.Kind.Flux2FunUnion, "filename_flux2");
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(modelListName)
	            || ControlNetForgeWire.ControlNetModelLooksSdxlUnion(modelListName))
	            return new ControlNetArchitecture(ControlNetArchitecture.Kind.DiffusersUnion, "filename_union");
	        if (ControlNetForgeWire.ControlNetModelLooksFluxDedicated(modelListName))
	            return new ControlNetArchitecture(ControlNetArchitecture.Kind.InstantXFluxDedicated, "filename_flux_dedicated");
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(modelListName))
	            return new ControlNetArchitecture(ControlNetArchitecture.Kind.AnimaLlLite, "filename_anima_lllite");
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksKrea2DepthLoRA(modelListName))
	            return new ControlNetArchitecture(ControlNetArchitecture.Kind.Krea2DepthLoRA, "filename_krea2_depth_lora");
	        return new ControlNetArchitecture(ControlNetArchitecture.Kind.Unknown, "filename_unknown");
	    }

	    static ControlNetForgeWire.WireFamily GuessWireFamilyFromFileName(string controlNetModelName){
	        string cn = controlNetModelName ?? "";
	        if (ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(cn)
	            || ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(cn)
	            || ControlNetForgeWire.ControlNetModelLooksSdxlUnion(cn))
	            return ControlNetForgeWire.WireFamily.UnionMultimode;
	        if (ControlNetForgeWire.ControlNetModelLooksFluxDedicated(cn))
	            return ControlNetForgeWire.WireFamily.FluxDedicated;
	        return ControlNetForgeWire.WireFamily.ClassicSd15OrXl;
	    }

	    static bool TryClassifyFile(string absolutePath, out ControlNetArchitecture arch){
	        arch = default;
	        try {
	            long ticks = File.GetLastWriteTimeUtc(absolutePath).Ticks;
	            if (_pathCache.TryGetValue(absolutePath, out var cached) && cached.writeTicks == ticks){
	                arch = cached.arch;
	                return arch.kind != ControlNetArchitecture.Kind.Unknown
	                       || cached.arch.detectNote == "unrecognized_keys";
	            }
	            if (!string.Equals(Path.GetExtension(absolutePath), ".safetensors",
	                    StringComparison.OrdinalIgnoreCase)){
	                return false;
	            }
	            if (!ControlNetSafetensorsHeader.TryReadTensorNames(absolutePath, out var names, out _))
	                return false;
	            arch = ControlNetArchitecture.ClassifyFromKeys(names);
	            _pathCache[absolutePath] = new CacheEntry { writeTicks = ticks, arch = arch };
	            return true;
	        } catch {
	            return false;
	        }
	    }

	    static bool TryFindLocalFile(string modelListName, out string absolutePath){
	        absolutePath = "";
	        if (!SD_SysInfo_MGR.TryResolveControlNetModelsDir(
	                "/models/ControlNet/",
	                "/extensions/sd-webui-controlnet/models/",
	                out string dir, out _))
	            return false;
	        string folder = dir.Replace('/', Path.DirectorySeparatorChar).TrimEnd('\\', '/');
	        if (!Directory.Exists(folder)) return false;

	        string want = Path.GetFileName(NormalizeModelListName(modelListName));
	        if (string.IsNullOrEmpty(want)) return false;
	        string wantNoExt = Path.GetFileNameWithoutExtension(want);

	        try {
	            EnsureDirCache(folder);
	            if (TryMatchCached(want, wantNoExt, out absolutePath))
	                return true;
	            EnsureDirCache(folder, force: true);
	            return TryMatchCached(want, wantNoExt, out absolutePath);
	        } catch {
	            return false;
	        }
	    }

	    static bool TryMatchCached(string want, string wantNoExt, out string absolutePath){
	        absolutePath = "";
	        if (_dirCacheNames == null) return false;
	        int stemHit = -1;
	        for (int i = 0; i < _dirCacheNames.Length; i++){
	            string fn = _dirCacheNames[i];
	            if (string.Equals(fn, want, StringComparison.OrdinalIgnoreCase)){
	                absolutePath = _dirCacheFullPaths[i];
	                return true;
	            }
	            if (stemHit >= 0 || !fn.EndsWith(".safetensors", StringComparison.OrdinalIgnoreCase))
	                continue;
	            string stem = Path.GetFileNameWithoutExtension(fn);
	            if (string.Equals(stem, wantNoExt, StringComparison.OrdinalIgnoreCase)
	                || string.Equals(stem, want, StringComparison.OrdinalIgnoreCase))
	                stemHit = i;
	        }
	        if (stemHit < 0) return false;
	        absolutePath = _dirCacheFullPaths[stemHit];
	        return true;
	    }

	    static void EnsureDirCache(string folder, bool force = false){
	        long ticks = Directory.GetLastWriteTimeUtc(folder).Ticks;
	        if (force) {
	            long now = DateTime.UtcNow.Ticks;
	            if (_dirCacheFolder == folder && _dirCacheNames != null
	                && now - _dirCacheForceUtcTicks < DirCacheForceGapTicks)
	                return;
	            _dirCacheForceUtcTicks = now;
	        } else if (_dirCacheFolder == folder && _dirCacheTicks == ticks && _dirCacheNames != null)
	            return;
	        string[] files = ListFilesIncludingSubfolders(folder);
	        _dirCacheFolder = folder;
	        _dirCacheTicks = ticks;
	        _dirCacheNames = new string[files.Length];
	        _dirCacheFullPaths = new string[files.Length];
	        for (int i = 0; i < files.Length; i++){
	            _dirCacheFullPaths[i] = files[i];
	            _dirCacheNames[i] = Path.GetFileName(files[i]);
	        }
	    }

	    static string[] ListFilesIncludingSubfolders(string folder){
	        try {
	            return Directory.GetFiles(folder, "*.safetensors", SearchOption.AllDirectories);
	        } catch (System.Exception) {
	            try { return Directory.GetFiles(folder, "*.safetensors"); }
	            catch (System.Exception) { return System.Array.Empty<string>(); }
	        }
	    }
	}
}
