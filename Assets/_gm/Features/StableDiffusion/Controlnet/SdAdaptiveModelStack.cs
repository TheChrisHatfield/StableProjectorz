using System;
using System.Collections.Generic;

namespace spz {

	/// <summary>Sampler, scheduler, steps, and CFG that match a checkpoint family.</summary>
	public readonly struct SdStackRecipe {
	    public readonly string Sampler;
	    public readonly string Scheduler;
	    public readonly int Steps;
	    public readonly float Cfg;
	    public readonly string VaeContains;

	    public SdStackRecipe(string sampler, string scheduler, int steps, float cfg, string vaeContains){
	        Sampler = sampler ?? "";
	        Scheduler = scheduler ?? "";
	        Steps = steps;
	        Cfg = cfg;
	        VaeContains = vaeContains ?? "";
	    }
	}

	/// <summary>What the adaptive pass last wrote, so a later save can see that the user changed it.</summary>
	public readonly struct SdStackSnapshot {
	    public readonly string Checkpoint;
	    public readonly string Sampler;
	    public readonly string Scheduler;
	    public readonly int Steps;
	    public readonly float Cfg;
	    public readonly string Vae;

	    public SdStackSnapshot(string checkpoint, string sampler, string scheduler, int steps, float cfg, string vae){
	        Checkpoint = checkpoint ?? "";
	        Sampler = sampler ?? "";
	        Scheduler = scheduler ?? "";
	        Steps = steps;
	        Cfg = cfg;
	        Vae = vae ?? "";
	    }
	}

	/// <summary>
	/// On a fresh session, or when the open SPZ is not siloed, pick the on-disk checkpoint whose
	/// depth stack is present and apply that family's sampler / scheduler / steps / CFG / VAE.
	/// Saving a file the user edited sets <c>adaptiveStackSiloed</c> on that file only. The recipe
	/// itself stays the default for every other file.
	/// </summary>
	public static class SdAdaptiveModelStack {
	    /// <summary>The open file asked not to have defaults reapplied.</summary>
	    public static bool ActiveFileSiloed { get; private set; }
	    public static bool AppliedThisSession { get; private set; }

	    static bool _haveBaseline;
	    static SdStackSnapshot _baseline;
	    static bool _applying;
	    static bool _loadingFile;
	    static int _programmaticDepth;
	    /// <summary>User changed the stack before the first apply. Do not overwrite that edit.</summary>
	    static bool _userAdjustedBeforeApply;
	    /// <summary>Checkpoint the user picked before sampler/VAE catalogs could accept the recipe.</summary>
	    static string _pendingUserCheckpoint;
	    static bool _pendingControlNetArm;

	    public static bool UserHeldStackBeforeApply => _userAdjustedBeforeApply;
	    public static bool HasPendingUserCheckpoint => !string.IsNullOrEmpty(_pendingUserCheckpoint);

	    public static void BeginFileLoad(){ _loadingFile = true; }
	    public static void EndFileLoad(){ _loadingFile = false; }
	    public static bool IsLoadingFile => _loadingFile;
	    public static bool IsProgrammaticWrite => _programmaticDepth > 0;

	    /// <summary>Catalog refresh and saved-name restore. Not a user edit.</summary>
	    public static ProgrammaticStackWrite SuppressUserAdjust(){
	        _programmaticDepth++;
	        return default;
	    }

	    public readonly struct ProgrammaticStackWrite : IDisposable {
	        public void Dispose(){
	            if (_programmaticDepth > 0) _programmaticDepth--;
	        }
	    }

	    /// <summary>Call when an SPZ is opened. Siloed files skip the adaptive pass; others may receive it.</summary>
	    public static void NoteFileOpened(bool adaptiveStackSiloed){
	        ActiveFileSiloed = adaptiveStackSiloed;
	        AppliedThisSession = adaptiveStackSiloed;
	        _userAdjustedBeforeApply = false;
	        _pendingUserCheckpoint = null;
	        _pendingControlNetArm = false;
	        if (!adaptiveStackSiloed)
	            _haveBaseline = false;
	    }

	    /// <summary>Dropdown edit that did not come from the adaptive pass.</summary>
	    public static void NotifyUserAdjustedStack(){
	        if (_applying || _loadingFile || _programmaticDepth > 0 || AppliedThisSession || ActiveFileSiloed) return;
	        _userAdjustedBeforeApply = true;
	    }

	    public static void ResetForTests(){
	        ActiveFileSiloed = false;
	        AppliedThisSession = false;
	        _haveBaseline = false;
	        _baseline = default;
	        _applying = false;
	        _loadingFile = false;
	        _programmaticDepth = 0;
	        _userAdjustedBeforeApply = false;
	        _pendingUserCheckpoint = null;
	        _pendingControlNetArm = false;
	    }

	    public static bool SnapshotsMatch(SdStackSnapshot a, SdStackSnapshot b){
	        return string.Equals(a.Checkpoint, b.Checkpoint, StringComparison.OrdinalIgnoreCase)
	            && string.Equals(a.Sampler, b.Sampler, StringComparison.OrdinalIgnoreCase)
	            && string.Equals(a.Scheduler, b.Scheduler, StringComparison.OrdinalIgnoreCase)
	            && a.Steps == b.Steps
	            && Math.Abs(a.Cfg - b.Cfg) < 0.05f
	            && VaeMatches(a.Vae, b.Vae);
	    }

	    static bool VaeMatches(string baseline, string current){
	        baseline = baseline ?? "";
	        current = current ?? "";
	        if (string.Equals(baseline, current, StringComparison.OrdinalIgnoreCase)) return true;
	        if (string.IsNullOrEmpty(baseline) || string.IsNullOrEmpty(current)) return false;
	        string stemA = VaeStem(baseline);
	        string stemB = VaeStem(current);
	        if (string.Equals(stemA, stemB, StringComparison.OrdinalIgnoreCase)) return true;
	        // "qwen_image" is the prefix of "qwen_image_vae". "vae" is only a suffix of that name.
	        return VaeStemIsPrefix(stemA, stemB) || VaeStemIsPrefix(stemB, stemA);
	    }

	    static string VaeStem(string name){
	        string n = name.Trim();
	        int bracket = n.LastIndexOf('[');
	        if (bracket > 0) n = n.Substring(0, bracket).TrimEnd();
	        n = n.Replace('\\', '/');
	        int slash = n.LastIndexOf('/');
	        if (slash >= 0 && slash < n.Length - 1) n = n.Substring(slash + 1);
	        if (n.EndsWith(".safetensors", StringComparison.OrdinalIgnoreCase))
	            n = n.Substring(0, n.Length - ".safetensors".Length);
	        else if (n.EndsWith(".ckpt", StringComparison.OrdinalIgnoreCase))
	            n = n.Substring(0, n.Length - ".ckpt".Length);
	        else if (n.EndsWith(".pt", StringComparison.OrdinalIgnoreCase))
	            n = n.Substring(0, n.Length - ".pt".Length);
	        return n;
	    }

	    static bool VaeStemIsPrefix(string prefix, string longer){
	        if (string.IsNullOrEmpty(prefix) || prefix.Length < 6) return false;
	        if (string.IsNullOrEmpty(longer) || longer.Length <= prefix.Length) return false;
	        if (!longer.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
	        return !char.IsLetterOrDigit(longer[prefix.Length]);
	    }

	    /// <summary>
	    /// True when this save should mark the file siloed. An already-siloed file stays siloed.
	    /// A file still sitting on the last applied recipe stays on the shared default.
	    /// </summary>
	    public static bool ShouldSiloOnSave(bool alreadySiloed, bool haveBaseline, SdStackSnapshot baseline, SdStackSnapshot current){
	        if (alreadySiloed) return true;
	        if (!haveBaseline) return false;
	        return !SnapshotsMatch(baseline, current);
	    }

	    public static SdStackRecipe Recommend(string checkpointName){
	        if (SD_OptionsPacket.CheckpointLooksFlux1Schnell(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 4, 1f, "");
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 4, 1f, "flux2_klein");
	        if (SD_OptionsPacket.CheckpointLooksKrea2(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 8, 1f, "qwen_image");
	        if (SD_OptionsPacket.CheckpointLooksQwenImage(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 8, 1f, "qwen_image");
	        if (SD_OptionsPacket.CheckpointLooksZImage(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 9, 1f, "ae");
	        if (SD_OptionsPacket.CheckpointLooksWan(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksPiD(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 4, 1f, "");
	        if (SD_OptionsPacket.CheckpointLooksErnieImage(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 8, 1f, "");
	        if (SD_OptionsPacket.CheckpointLooksLumina2(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 32, 4f, "");
	        if (SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 20, 3.5f, "");
	        // Flux.1-dev / Kontext: distilled guidance is already ~3.5. Panel CFG 3.5 on top
	        // plus a long negative collapses to a white dummy. Live Gen Art locked CFG 1 / 20.
	        if (SD_OptionsPacket.CheckpointLooksFlux1(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 20, 1f, "");
	        if (SD_OptionsPacket.CheckpointLooksAnima(checkpointName))
	            return new SdStackRecipe("Euler", "Simple", 20, 4f, "");
	        if (ControlNetUnit_Dropdowns.CheckpointLooksXl(checkpointName))
	            return new SdStackRecipe("DPM++ 2M", "Karras", 30, 7f, "");
	        return new SdStackRecipe("Euler", "Simple", 20, 7f, "");
	    }

	    /// <summary>
	    /// Higher is a better default. A checkpoint only scores for gen-resolution depth when a matching
	    /// ControlNet (or Klein/Krea path) is in the catalog — missing weights are not chosen.
	    /// </summary>
	    public static int ScoreCheckpoint(string checkpointName, string[] controlNetNames){
	        if (string.IsNullOrEmpty(checkpointName)) return int.MinValue;
	        var profile = SdGenArtMeshRouting.Resolve(checkpointName);
	        int depthIx = ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(controlNetNames, checkpointName);
	        bool depthReady = depthIx >= 0
	            || profile.UsesKleinStructureChannel
	            || profile.UsesKrea2DepthLoRA;

	        int score = profile.MeshDepthPath switch {
	            GenArtMeshDepthPath.Flux1UnionDepth => 100,
	            GenArtMeshDepthPath.Flux2FunUnionDepth => 90,
	            GenArtMeshDepthPath.Krea2DepthLoRA => 85,
	            GenArtMeshDepthPath.AnimaLlLiteDepth => 80,
	            GenArtMeshDepthPath.KleinStructureChannel => 70,
	            GenArtMeshDepthPath.SdxlClassicDepth => 40,
	            GenArtMeshDepthPath.Sd15ClassicDepth => 20,
	            GenArtMeshDepthPath.DiTWithoutForgeMeshCn => 10,
	            _ => 0,
	        };
	        if (!depthReady && profile.RequiresMeshControlNetCatalog)
	            score -= 60;
	        if (profile.IndependentSubjectScale && profile.UsesGenResolutionMeshDepth)
	            score += 5;
	        return score;
	    }

	    public static string ChooseBestCheckpoint(string[] checkpointNames, string[] controlNetNames, string currentName){
	        if (checkpointNames == null || checkpointNames.Length == 0) return currentName ?? "";
	        bool currentListed = false;
	        if (!string.IsNullOrEmpty(currentName)){
	            for (int i = 0; i < checkpointNames.Length; i++){
	                if (string.Equals(checkpointNames[i], currentName, StringComparison.OrdinalIgnoreCase)){
	                    currentListed = true;
	                    break;
	                }
	            }
	        }
	        string best = currentListed ? currentName : "";
	        int bestScore = currentListed
	            ? ScoreCheckpoint(currentName, controlNetNames)
	            : int.MinValue;
	        for (int i = 0; i < checkpointNames.Length; i++){
	            string name = checkpointNames[i];
	            if (string.IsNullOrEmpty(name)) continue;
	            int score = ScoreCheckpoint(name, controlNetNames);
	            if (score > bestScore){
	                bestScore = score;
	                best = name;
	            }
	        }
	        return best;
	    }

	    /// <summary>
	    /// One-shot after catalogs exist for the open file. Skipped when that file is siloed,
	    /// and not repeated until another unsiloed file is opened.
	    /// </summary>
	    public static bool TryApplyStartupDefaults(){
	        if (TryFlushUserCheckpointRecipe()) return true;
	        TryArmPendingControlNet();
	        if (HasPendingUserCheckpoint) return false;
	        if (ActiveFileSiloed || AppliedThisSession || _userAdjustedBeforeApply) return false;
	        var models = SD_Neural_Models.instance;
	        if (models == null || !models.HasValidModels) return false;
	        models.AbandonPendingProjectModelIfMissing();
	        if (models.HasPendingProjectModel) return false;

	        var cn = SD_ControlNetsList_UI.instance;
	        string[] cnNames = cn != null ? cn.CatalogModelNames : null;
	        // Null means the ControlNet list has not arrived. An empty list is a finished fetch:
	        // Klein and Krea have no ControlNet slot, and still need their sampler and VAE.
	        if (cn == null || cnNames == null) return false;

	        string current = models.selectedModel_name;
	        var names = models.ListCheckpointNames();
	        string best = ChooseBestCheckpoint(names.ToArray(), cnNames, current);
	        if (string.IsNullOrEmpty(best)) return false;

	        bool applied = false;
	        _applying = true;
	        try {
	        var recipe = Recommend(best);
	        if (!RecipeCatalogsReady(recipe)) return false;
	        // A foreign VAE clear that fails after the checkpoint swap never sets AppliedThisSession,
	        // so the next poll rewrites steps and ControlNet again.
	        if (!ForeignVaeCatalogReady(best)) return false;

	        if (!string.Equals(best, current, StringComparison.OrdinalIgnoreCase)){
	            if (!models.TrySelectModelByName(best, out _, out _))
	                return false;
	        }

	        ApplyRecipe(recipe);
	        if (!ClearForeignFamilyVae(best)) return false;
	        SD_Samplers.instance?.ClearPreferredFromLoad();
	        SD_Scheduler.instance?.ClearPreferredFromLoad();
	        SD_VAE.instance?.ClearPreferredFromLoad();
	        var live = ReadCurrentSnapshot();
	        string ckpt = string.IsNullOrEmpty(live.Checkpoint) ? best : live.Checkpoint;
	        _baseline = new SdStackSnapshot(ckpt, live.Sampler, live.Scheduler, live.Steps, live.Cfg, live.Vae);
	        _haveBaseline = true;
	        AppliedThisSession = true;
	        // Heal swaps a mismatched weight. It does not fill an empty unit.
	        // Arm after _applying drops, and again on the next poll if the units are not built yet.
	        if (cnNames.Length > 0)
	            _pendingControlNetArm = true;
	        applied = true;
	        } finally {
	            _applying = false;
	        }
	        if (applied)
	            TryArmPendingControlNet();
	        return applied;
	    }

	    /// <summary>
	    /// User picked a checkpoint in the dropdown. Fill that family's sampler, scheduler,
	    /// steps, CFG, VAE, and mesh-depth ControlNet. A file load does not come through here.
	    /// If the catalogs are not ready yet, the pick is kept and flushed by the startup poll
	    /// so the adaptive best-checkpoint pass cannot replace the model the user just chose.
	    /// </summary>
	    public static bool ApplyForUserCheckpointPick(string checkpointName){
	        if (_loadingFile || _applying || _programmaticDepth > 0 || string.IsNullOrEmpty(checkpointName))
	            return false;
	        _pendingUserCheckpoint = checkpointName;
	        return TryFlushUserCheckpointRecipe();
	    }

	    public static bool TryFlushUserCheckpointRecipe(){
	        if (string.IsNullOrEmpty(_pendingUserCheckpoint)) return false;
	        if (_loadingFile || _applying) return false;
	        string checkpoint = _pendingUserCheckpoint;
	        var recipe = Recommend(checkpoint);
	        if (!RecipeCatalogsReady(recipe)) return false;
	        if (!VaeCatalogReadyForPick(checkpoint, recipe)) return false;

	        bool applied = false;
	        _applying = true;
	        try {
	            ApplyRecipe(recipe);
	            if (!ClearForeignFamilyVae(checkpoint)) return false;
	            // A project load may still be waiting to restore the previous VAE or sampler.
	            // Leaving that pending puts qwen_image back on the checkpoint the user just chose.
	            SD_Samplers.instance?.ClearPreferredFromLoad();
	            SD_Scheduler.instance?.ClearPreferredFromLoad();
	            SD_VAE.instance?.ClearPreferredFromLoad();
	            _pendingUserCheckpoint = null;
	            _pendingControlNetArm = true;
	            applied = true;
	        } finally {
	            _applying = false;
	        }
	        if (applied)
	            TryArmPendingControlNet();
	        if (applied && !AppliedThisSession && !ActiveFileSiloed)
	            _userAdjustedBeforeApply = true;
	        return applied;
	    }

	    static bool VaeCatalogReadyForPick(string checkpointName, SdStackRecipe recipe){
	        var vae = SD_VAE.instance;
	        if (vae == null) return true;
	        bool mustWrite = !string.IsNullOrEmpty(recipe.VaeContains)
	            || VaeIsForeignToCheckpoint(vae.selectedVAE_name, checkpointName);
	        if (!mustWrite) return true;
	        return vae.HasLiveVaeCatalog;
	    }

	    static void TryArmPendingControlNet(){
	        if (!_pendingControlNetArm || _loadingFile || _applying) return;
	        if (!ControlNetCatalogReadyForPick()) return;
	        var cn = SD_ControlNetsList_UI.instance;
	        // The model list can arrive before any unit exists. Dropping the flag then never retries.
	        if (cn == null || !cn.HasControlNetUnitSlot) return;
	        _applying = true;
	        try {
	            SD_ControlNetsList_UI.instance?.ArmMeshDepthForActiveCheckpoint();
	        } catch { /* CN list may be unavailable during early boot */ }
	        finally {
	            _applying = false;
	        }
	        _pendingControlNetArm = false;
	    }

	    static bool ControlNetCatalogReadyForPick(){
	        var cn = SD_ControlNetsList_UI.instance;
	        if (cn == null) return false;
	        var names = cn.CatalogModelNames;
	        return names != null && names.Length > 0;
	    }

	    /// <summary>True when this VAE module belongs to a different checkpoint family.</summary>
	    public static bool VaeIsForeignToCheckpoint(string vaeName, string checkpointName){
	        if (string.IsNullOrEmpty(vaeName)) return false;
	        bool kleinVae = SD_VAE.VaeLabelContainsToken(vaeName, "flux2_klein");
	        bool qwenVae = SD_VAE.VaeLabelContainsToken(vaeName, "qwen_image");
	        bool fluxAe = SD_VAE.VaeLabelContainsToken(vaeName, "ae");
	        if (kleinVae && !SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName)) return true;
	        bool wantsFluxAe = SD_OptionsPacket.CheckpointLooksFlux1(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksSvdqFlux(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksChroma(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksZImage(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksLumina2(checkpointName);
	        if (fluxAe && !wantsFluxAe) return true;
	        // Anima and Qwen-Image use AutoencoderKLQwenImage, the same file as Krea-2.
	        bool keepsQwenVae = SD_OptionsPacket.CheckpointLooksKrea2(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksAnima(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksQwenImage(checkpointName);
	        if (qwenVae && !keepsQwenVae) return true;
	        return false;
	    }

	    static bool ForeignVaeCatalogReady(string checkpointName){
	        var vae = SD_VAE.instance;
	        if (vae == null) return true;
	        if (!VaeIsForeignToCheckpoint(vae.selectedVAE_name, checkpointName)) return true;
	        return vae.HasLiveVaeCatalog;
	    }

	    static bool ClearForeignFamilyVae(string checkpointName){
	        var vae = SD_VAE.instance;
	        if (vae == null) return true;
	        if (!VaeIsForeignToCheckpoint(vae.selectedVAE_name, checkpointName)) return true;
	        if (!vae.HasLiveVaeCatalog) return false;
	        if (vae.TrySelectVAEByName("Automatic", out _, out _)) return true;
	        if (vae.TrySelectVAEByName("None", out _, out _)) return true;
	        // The list is real and has neither label. Retrying would re-apply the recipe forever.
	        return true;
	    }

	    /// <summary>Flag to write into this SPZ. Does not change the shared recipe.</summary>
	    public static bool SiloFlagForSave(){
	        bool silo = _userAdjustedBeforeApply
	            || HasPendingUserCheckpoint
	            || ShouldSiloOnSave(ActiveFileSiloed, _haveBaseline, _baseline, ReadCurrentSnapshot());
	        if (silo)
	            ActiveFileSiloed = true;
	        return silo;
	    }

	    static SdStackSnapshot ReadCurrentSnapshot(){
	        string ckpt = SD_Neural_Models.instance != null ? SD_Neural_Models.instance.selectedModel_name : "";
	        string sampler = SD_Samplers.instance != null && SD_Samplers.instance.value != null
	            ? SD_Samplers.instance.value.name : "";
	        string scheduler = SD_Scheduler.instance != null && SD_Scheduler.instance.value != null
	            ? SD_Scheduler.instance.value.name : "";
	        var panel = SD_InputPanel_UI.instance;
	        int steps = panel != null && panel.sampleSteps_slider != null
	            ? (int)Math.Round(panel.sampleSteps_slider.value) : 0;
	        float cfg = panel != null && panel.CFG_scale_slider != null
	            ? panel.CFG_scale_slider.value : 0f;
	        string vae = SD_VAE.instance != null ? SD_VAE.instance.selectedVAE_name : "";
	        return new SdStackSnapshot(ckpt, sampler, scheduler, steps, cfg, vae);
	    }

	    readonly struct AppliedNames {
	        public readonly string Sampler;
	        public readonly string Scheduler;
	        public readonly string Vae;
	        public AppliedNames(string sampler, string scheduler, string vae){
	            Sampler = sampler ?? "";
	            Scheduler = scheduler ?? "";
	            Vae = vae ?? "";
	        }
	    }

	    /// <summary>A disconnect placeholder is not a catalog the recipe can write into.</summary>
	    public static bool CatalogLooksLive(int optionCount, string firstOption){
	        if (optionCount <= 0) return false;
	        if (optionCount == 1 && SdDisconnectPlaceholder.IsPlaceholder(firstOption)) return false;
	        return true;
	    }

	    /// <summary>Exact label, or -1. A partial match would bind "Euler" to "Euler a".</summary>
	    public static int FindExactCatalogName(IList<string> options, string want){
	        if (options == null || string.IsNullOrEmpty(want)) return -1;
	        string needle = want.Trim();
	        for (int i = 0; i < options.Count; i++){
	            if (string.Equals(options[i], needle, StringComparison.OrdinalIgnoreCase))
	                return i;
	        }
	        return -1;
	    }

	    static bool RecipeCatalogsReady(SdStackRecipe recipe){
	        if (!string.IsNullOrEmpty(recipe.Sampler)){
	            var samplers = SD_Samplers.instance;
	            if (samplers == null || !samplers.HasLiveSamplerCatalog) return false;
	        }
	        if (!string.IsNullOrEmpty(recipe.Scheduler)){
	            var sched = SD_Scheduler.instance;
	            if (sched == null || !sched.HasLiveSchedulerCatalog) return false;
	        }
	        if (!string.IsNullOrEmpty(recipe.VaeContains)){
	            var vae = SD_VAE.instance;
	            if (vae == null || !vae.HasLiveVaeCatalog) return false;
	        }
	        return true;
	    }

	    static AppliedNames ApplyRecipe(SdStackRecipe recipe){
	        string sampler = recipe.Sampler;
	        string scheduler = recipe.Scheduler;
	        string vae = recipe.VaeContains;
	        var samplers = SD_Samplers.instance;
	        if (samplers != null && !string.IsNullOrEmpty(recipe.Sampler)
	            && samplers.TrySelectSamplerByName(recipe.Sampler, out string resolvedSampler, out _, exactOnly: true)
	            && !string.IsNullOrEmpty(resolvedSampler))
	            sampler = resolvedSampler;
	        var sched = SD_Scheduler.instance;
	        if (sched != null && !string.IsNullOrEmpty(recipe.Scheduler)
	            && sched.TrySelectSchedulerByName(recipe.Scheduler, out string resolvedSched, out _, exactOnly: true)
	            && !string.IsNullOrEmpty(resolvedSched))
	            scheduler = resolvedSched;
	        var panel = SD_InputPanel_UI.instance;
	        if (panel != null){
	            if (panel.sampleSteps_slider != null)
	                panel.sampleSteps_slider.SetSliderValue(recipe.Steps, true);
	            if (panel.CFG_scale_slider != null)
	                panel.CFG_scale_slider.SetSliderValue(recipe.Cfg, true);
	        }
	        if (!string.IsNullOrEmpty(recipe.VaeContains)){
	            var vaeUi = SD_VAE.instance;
	            if (vaeUi != null && vaeUi.TrySelectVAEByName(recipe.VaeContains, out string resolvedVae, out _)
	                && !string.IsNullOrEmpty(resolvedVae))
	                vae = resolvedVae;
	        } else if (SD_VAE.instance != null) {
	            vae = SD_VAE.instance.selectedVAE_name ?? "";
	        }
	        return new AppliedNames(sampler, scheduler, vae);
	    }
	}
}
