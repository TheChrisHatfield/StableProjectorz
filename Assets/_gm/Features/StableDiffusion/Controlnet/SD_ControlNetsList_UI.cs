using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace spz {

	public class SD_ControlNetsList_UI : MonoBehaviour{
	    public static SD_ControlNetsList_UI instance { get; private set; } = null;

	    [SerializeField] Transform _controlUnits_parent;
	    [SerializeField] ControlNetUnit_UI _controlNet_PREFAB;
	    [SerializeField] List<ControlNetUnit_UI> _controlNet_units;

	    /// <summary>
	    /// Floor set by the tab default, + slot, and project load. Host <c>control_net_unit_count</c>
	    /// may still grow the list; it must not delete slots below this floor. 0 means "follow the host exactly."
	    /// </summary>
	    int _userMinimumUnitCount = DefaultDisplayedControlNetUnitCount;
	    /// <summary>
	    /// After the user removes an added slot, the host refresh must not recreate it.
	    /// Negative means the user has not capped the list.
	    /// </summary>
	    int _userSlotCeiling = -1;
	    Coroutine _hostFetchLoop;

	    public const string AddControlNetSlotButtonName = "AddControlNetSlotBtn";
	    public const string RemoveControlNetSlotButtonName = "RemoveControlNetSlotBtn";

	    Coroutines_MGR crtnMgr => Coroutines_MGR.instance;

	    /// <summary>Prefer Coroutines_MGR so fetches survive disable; local StartCoroutine if hub missing.</summary>
	    Coroutine StartCtrlNetCrtn(IEnumerator e) {
	        if (crtnMgr != null) return crtnMgr.StartCoroutine(e);
	        return StartCoroutine(e);
	    }


	    public static string API_URL => Connection_MGR.A1111_IP_AND_PORT + "/controlnet";

	    /// <summary>
	    /// Neo/Forge UI default when <c>/controlnet/settings</c> is absent and sysinfo Config is still 0
	    /// (forge-neo-swap R3). Matches Forge Neo / reForge <c>control_net_unit_count</c> default.
	    /// </summary>
	    public const int DefaultCtrlNetUnitCountWhenUnknown = 3;

	    /// <summary>
	    /// Slots on the Control Net tab before the user adds one or a project load replaces the floor.
	    /// Also the count written into Forge / Forge Neo <c>config.json</c> when that setting is missing or still at Forge's stock 3.
	    /// </summary>
	    public const int DefaultDisplayedControlNetUnitCount = 5;

	    /// <summary>Forge's ControlNet slider maximum. The tab will not add or keep more than this.</summary>
	    public const int MaxControlNetUnitCount = 10;

	    //will be fetched from network, via API json:
	    public CTRLnets_ModelList _models { get; private set; }  = new CTRLnets_ModelList();
	    public CTRLnets_PreprocessorsList _preprocessors_list { get; private set; }  = new CTRLnets_PreprocessorsList();
	    public ControlTypesResponse _net_types { get; private set; }  = new ControlTypesResponse(); //not used at the moment.

	    public int numTotalUnitsExisting() => _controlNet_units.Count;
	    public int numActiveUnits() => _controlNet_units.Count(u => u.isActivated);
	    
	    /// <summary>
	    /// Get ControlNet unit by index (for add-on API)
	    /// </summary>
	    /// <summary>Forge ControlNet weight names currently listed (may be null before the catalog fetch).</summary>
	    public string[] CatalogModelNames {
	        get {
	            // _models is constructed at load, so the object existing is not a fetch.
	            // model_list stays null until Forge answers. An empty array is a finished fetch.
	            if (_models == null) return null;
	            return _models.model_list;
	        }
	    }

	    public bool HasControlNetUnitSlot =>
	        _controlNet_units != null && _controlNet_units.Count > 0;

	    public ControlNetUnit_UI GetUnit(int index) {
	        if (index < 0 || index >= _controlNet_units.Count) return null;
	        return _controlNet_units[index];
	    }

	    ControlNetUnit_UI FirstNonCryptomatteUnit(){
	        if (_controlNet_units == null) return null;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u != null && !u.IsCryptomatteWhatToSend())
	                return u;
	        }
	        return null;
	    }

	    public bool Has_Active_Inpainting_CTRLUnit() =>  _controlNet_units.Any( u=> u.isActivated && u.isForInpaint() );

	    public bool Has_Depth_CTRLUnit(bool onlyActive, bool only_if_validModel){
	        foreach(var u in _controlNet_units){
	            if(!u.isForDepth()){ continue; }
	            if(onlyActive && !u.isActivated){ continue; }
	            if(only_if_validModel && !IsUnitModelValidForActiveCheckpoint(u)){ continue; }
	            return true;
	        }
	        return false;
	    }

	    public bool Has_Normals_CTRLUnit(bool onlyActive, bool only_if_validModel){
	        foreach(var u in _controlNet_units){
	            if(!u.isForNormals()){ continue; }
	            if(onlyActive && !u.isActivated){ continue; }
	            if(only_if_validModel && !IsUnitModelValidForActiveCheckpoint(u)){ continue; }
	            return true;
	        }
	        return false;
	    }

	    /// <summary>
	    /// Poll-safe: Union-Pro / dedicated Flux.1 weights are assigned (unit may still be collapsed).
	    /// isCanGenerate must not require isActivated — arm happens on Gen Art click, not every frame.
	    /// </summary>
	    public bool HasFlux1AlwaysOnCandidate(){
	        if (_controlNet_units == null) return false;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.is_currModel_none) continue;
	            if (!IsUnitModelValidForActiveCheckpoint(u)) continue;
	            string n = u.currModelName();
	            if (ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(n))
	                return true;
	        }
	        return ControlNetArchitectureRouter.ModelListHasFlux1AlwaysOnCandidate(
	            _models != null ? _models.model_list : null);
	    }

	    /// <summary>Poll-safe Fun-Union catalog / assigned unit (may still be collapsed).</summary>
	    public bool HasFlux2FunAlwaysOnCandidate(){
	        if (_controlNet_units == null) return false;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.is_currModel_none) continue;
	            if (!IsUnitModelValidForActiveCheckpoint(u)) continue;
	            if (ControlNetArchitectureRouter.IsFlux2FunAlwaysOnCandidate(u.currModelName()))
	                return true;
	        }
	        return ControlNetArchitectureRouter.ModelListHasFlux2FunCandidate(
	            _models != null ? _models.model_list : null);
	    }

	    public bool HasAnimaLlLiteAlwaysOnCandidate(){
	        if (_controlNet_units == null) return false;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.is_currModel_none) continue;
	            if (!IsUnitModelValidForActiveCheckpoint(u)) continue;
	            if (ControlNetArchitectureRouter.IsAnimaLlLiteAlwaysOnCandidate(u.currModelName()))
	                return true;
	        }
	        return ControlNetArchitectureRouter.ModelListHasAnimaLlLiteCandidate(
	            _models != null ? _models.model_list : null);
	    }

	    /// <summary>
	    /// Model None is invalid for depth/normals gates. Family-mismatched weights (e.g. SD1.5 CN on
	    /// Klein) are also invalid — GetArgs skips them, so the gate must not treat them as ready.
	    /// </summary>
	    static bool IsUnitModelValidForActiveCheckpoint(ControlNetUnit_UI u){
	        if (u == null || u.is_currModel_none) return false;
	        string sdCkpt = null;
	        try { sdCkpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }
	        return !ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(u.currModelName(), sdCkpt);
	    }

	    public int Num_Active_Reference_CTRLUnit() => _controlNet_units.Count( u=>u.isActivated && u.isReferencePreprocessor() );

	    /// <summary>
	    /// Agent / MCP: set every unit model dropdown to None and clear Depth/ContentCam/CustomFile
	    /// what-to-send so leftover CustomFile/ContentCam does not force Klein img2img after clear CN.
	    /// Depth structure is re-armed by TryApplyKleinControlNetLayout (ImageStitch, not init).
	    /// Returns how many units had their model set to None.
	    /// </summary>
	    public int ClearAllUnitModelsToNone(){
	        int n = 0;
	        if (_controlNet_units == null) return 0;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.dropdowns == null) continue;
	            if (u.dropdowns.TrySelectModelNone()) n++;
	            // Model None + leftover ContentCam/CustomFile would still force Klein img2img pixel init.
	            // Cryptomatte is a Comfy C=6 tap — keep it on any slot.
	            if (u._whatImageToSend == WhatImageToSend_CTRLNET.Depth
	                || u._whatImageToSend == WhatImageToSend_CTRLNET.ContentCam
	                || u._whatImageToSend == WhatImageToSend_CTRLNET.CustomFile){
	                u.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.None, allowOpenFileDialog: false);
	            }
	        }
	        return n;
	    }

	    /// <summary>
	    /// Klein Gen Art layout: clear Fun-Union; mark unit 0 Depth as structure intent (UI);
	    /// mesh depth attaches via SD_KleinStructureChannel (ImageStitch), not img2img init.
	    /// Returns true when mesh depth structure can be captured.
	    /// </summary>
	    public bool TryApplyKleinControlNetLayout(out string fluxCnResolved, out string initSourceLabel){
	        fluxCnResolved = "";
	        initSourceLabel = "";
	        if (_controlNet_units == null || _controlNet_units.Count == 0) return false;

	        ClearAllUnitModelsToNone();

	        ArmKleinStructureIntentWithoutWipingCryptomatte();

	        ControlNetUnit_UI customUnit = null;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u != null && u.HasLoadedCustomFileBitmap()){ customUnit = u; break; }
	        }
	        if (customUnit != null){
	            var styleUnit = GetUnit(1);
	            var u0 = GetUnit(0);
	            if (styleUnit != null && styleUnit != u0 && !styleUnit.IsCryptomatteWhatToSend()){
	                if (!styleUnit.HasLoadedCustomFileBitmap())
	                    styleUnit.CopyFromAnother(customUnit);
	                styleUnit.dropdowns?.TrySelectModelNone();
	                styleUnit.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.CustomFile, allowOpenFileDialog: false);
	                styleUnit.TrySetActivated(false);
	            }
	            ArmKleinStructureIntentWithoutWipingCryptomatte();
	        }

	        bool structureReady = SD_KleinStructureChannel.CanCaptureMeshDepth();
	        initSourceLabel = structureReady ? "Structure:Depth" : "";
	        if (TryPeekKleinImg2ImgInitSource(out _, out string pixelLabel) && !string.IsNullOrEmpty(pixelLabel))
	            initSourceLabel = string.IsNullOrEmpty(initSourceLabel)
	                ? pixelLabel
	                : initSourceLabel + "+" + pixelLabel;
	        return structureReady;
	    }

	    /// <summary>
	    /// ImageStitch structure preview uses Depth what-to-send. Skip units already tapped as Cryptomatte
	    /// so Klein prepare cannot steal that slot.
	    /// </summary>
	    void ArmKleinStructureIntentWithoutWipingCryptomatte() {
	        ControlNetUnit_UI target = null;
	        for (int i = 0; i < _controlNet_units.Count; i++) {
	            var u = _controlNet_units[i];
	            if (u == null || u.IsCryptomatteWhatToSend()) continue;
	            target = u;
	            break;
	        }
	        if (target == null) return;
	        target.dropdowns?.TrySelectModelNone();
	        var u0 = target;
	        if (u0.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth, allowOpenFileDialog: false))
	            u0.TrySetActivated(true);
	    }

	    /// <summary>
	    /// Flux.2 Klein pixel init only: CustomFile then ContentCam (never Depth — structure channel).
	    /// </summary>
	    public bool TryGetDisposableKleinImg2ImgInit(out Texture2D tex, out int unitIndex, out string sourceLabel){
	        tex = null;
	        unitIndex = -1;
	        sourceLabel = "";
	        if (_controlNet_units == null) return false;

	        if (TryPickKleinInit(WhatImageToSend_CTRLNET.CustomFile, out tex, out unitIndex, out sourceLabel))
	            return true;
	        if (TryPickKleinInit(WhatImageToSend_CTRLNET.ContentCam, out tex, out unitIndex, out sourceLabel))
	            return true;
	        return false;
	    }

	    /// <summary>
	    /// Fetch only the peeked Klein pixel init kind (CustomFile / ContentCam — never Depth).
	    /// Avoids silently substituting ContentCam when CustomFile capture fails.
	    /// </summary>
	    public bool TryGetDisposableKleinImg2ImgInitForLabel(string sourceLabel, out Texture2D tex, out int unitIndex){
	        tex = null;
	        unitIndex = -1;
	        if (_controlNet_units == null || string.IsNullOrEmpty(sourceLabel)) return false;
	        WhatImageToSend_CTRLNET want;
	        if (string.Equals(sourceLabel, "CustomFile", System.StringComparison.Ordinal))
	            want = WhatImageToSend_CTRLNET.CustomFile;
	        else if (string.Equals(sourceLabel, "ContentCam", System.StringComparison.Ordinal))
	            want = WhatImageToSend_CTRLNET.ContentCam;
	        else
	            return false;
	        return TryPickKleinInit(want, out tex, out unitIndex, out _);
	    }

	    public bool HasKleinImg2ImgInitSource(){
	        return TryPeekKleinImg2ImgInitSource(out _, out _);
	    }

	    /// <summary>
	    /// Any unit with a loaded CustomFile bitmap (activation / what-to-send ignored).
	    /// Used for RefControl ImageStitch style ref — prepare deactivates CustomFile slots.
	    /// </summary>
	    public bool TryGetDisposableLoadedCustomFileBitmap(out Texture2D tex, out int unitIndex){
	        tex = null;
	        unitIndex = -1;
	        if (_controlNet_units == null) return false;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null) continue;
	            Texture2D cpy = u.TryGetDisposableLoadedCustomFileBitmap();
	            if (cpy == null) continue;
	            tex = cpy;
	            unitIndex = i;
	            return true;
	        }
	        return false;
	    }

	    /// <summary>
	    /// Activated Klein co-opt unit armed for CustomFile but with no bitmap loaded.
	    /// </summary>
	    public bool HasArmedEmptyKleinCustomFile(){
	        if (_controlNet_units == null) return false;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || !u.isActivated) continue;
	            if (u._whatImageToSend != WhatImageToSend_CTRLNET.CustomFile) continue;
	            if (!u.is_currModel_none) continue;
	            if (u.IsKleinImg2ImgInitSource()) continue; // has valid bitmap
	            return true;
	        }
	        return false;
	    }

	    /// <summary>
	    /// Describes the preferred Klein pixel init without allocating a texture.
	    /// CustomFile then ContentCam — Depth is never a pixel init.
	    /// </summary>
	    public bool TryPeekKleinImg2ImgInitSource(out int unitIndex, out string sourceLabel){
	        unitIndex = -1;
	        sourceLabel = "";
	        if (_controlNet_units == null) return false;
	        if (TryPeekKleinInit(WhatImageToSend_CTRLNET.CustomFile, out unitIndex, out sourceLabel))
	            return true;
	        if (TryPeekKleinInit(WhatImageToSend_CTRLNET.ContentCam, out unitIndex, out sourceLabel))
	            return true;
	        return false;
	    }

	    bool TryPeekKleinInit(WhatImageToSend_CTRLNET want, out int unitIndex, out string sourceLabel){
	        unitIndex = -1;
	        sourceLabel = "";
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u._whatImageToSend != want) continue;
	            if (!u.IsKleinImg2ImgInitSource()) continue;
	            unitIndex = i;
	            if (want == WhatImageToSend_CTRLNET.CustomFile) sourceLabel = "CustomFile";
	            else sourceLabel = "ContentCam";
	            return true;
	        }
	        return false;
	    }

	    bool TryPickKleinInit(WhatImageToSend_CTRLNET want, out Texture2D tex, out int unitIndex, out string sourceLabel){
	        tex = null;
	        unitIndex = -1;
	        sourceLabel = "";
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u._whatImageToSend != want) continue;
	            Texture2D got = u.TryGetDisposableKleinImg2ImgInit(out string label);
	            if (got == null) continue;
	            tex = got;
	            unitIndex = i;
	            sourceLabel = label;
	            return true;
	        }
	        return false;
	    }

	    public List<string> curentModels_of_DepthOrNormal_units(){
	        var names = new List<string>();
	        for(int i=0; i<_controlNet_units.Count; ++i){
	            var unit = _controlNet_units[i];
	            if(!unit.isActivated){ continue; }
            
	            bool isForDepth = _controlNet_units[i].isForDepth();
	            bool isForNorms = _controlNet_units[i].isForNormals();
	            if(!isForDepth && !isForNorms){ continue; }

	            string n = _controlNet_units[i].currModelName();
	            if(string.IsNullOrEmpty(n)){ continue; }
	            names.Add(n);
	        }
	        return names;
	    }


	    /// <summary>
	    /// Swap family-mismatched CN weights (e.g. leftover SD1.5 depth on XL) to a compatible model
	    /// before payload build so Gen Art does not silently drop depth.
	    /// Klein-4B: no compatible CN — disarm models to None so UI matches skipped alwayson payload.
	    /// FLUX.2-dev: prefer Fun-Union / Flux2 CN when healing depth/normals units.
	    /// </summary>
	    public int TryHealFamilyMismatchedModels(){
	        if (_controlNet_units == null) return 0;
	        string sdCkpt = null;
	        try { sdCkpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }
	        if (string.IsNullOrEmpty(sdCkpt)) return 0;

	        // Klein: Fun-Union / any CN weight is mismatch — clear model; Depth what-to-send is structure UI only.
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(sdCkpt)){
	            int cleared = 0;
	            for (int i = 0; i < _controlNet_units.Count; i++){
	                var u = _controlNet_units[i];
	                if (u == null || u.dropdowns == null || u.is_currModel_none) continue;
	                if (!u.dropdowns.TrySelectModelNone()) continue;
	                cleared++;
	            }
	            // Ensure mesh depth structure RT after clearing Fun-Union (not Depth-as-init).
	            if (!SD_KleinStructureChannel.CanCaptureMeshDepth()){
	                var u0 = GetUnit(0);
	                if (u0 != null){
	                    u0.dropdowns?.TrySelectModelNone();
	                    u0.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth, allowOpenFileDialog: false);
	                    u0.TrySetActivated(true);
	                }
	                SD_KleinStructureChannel.EnsureDepthRendered();
	                cleared = Mathf.Max(cleared, 1);
	            }
	            return cleared;
	        }

	        string[] models = _models != null ? _models.model_list : null;
	        if (models == null || models.Length == 0) return 0;

	        string replacement = null;
	        if (SD_OptionsPacket.CheckpointLooksFlux2Dev(sdCkpt)){
	            int fluxIx = ControlNetUnit_Dropdowns.FindPreferredFlux2ModelIndex(models);
	            if (fluxIx >= 0) replacement = models[fluxIx];
	        } else if (SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(sdCkpt)){
	            int flux1Ix = ControlNetUnit_Dropdowns.FindPreferredFlux1UnionModelIndex(models);
	            if (flux1Ix >= 0) replacement = models[flux1Ix];
	        } else {
	            replacement = ControlNetUnit_Dropdowns.FindPreferredDepthModelName(models, sdCkpt);
	        }
	        if (string.IsNullOrEmpty(replacement))
	            return ClearFamilyMismatchedModelsToNone(sdCkpt);
	        // Refuse a "heal" that would still mismatch (e.g. Klein with only SD1.5 depth installed).
	        if (ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(replacement, sdCkpt))
	            return ClearFamilyMismatchedModelsToNone(sdCkpt);

	        int healed = 0;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || !u.isActivated || u.dropdowns == null) continue;
	            if (u.IsCryptomatteWhatToSend()) continue;
	            // Only rewrite a depth, normals, or Flux2 weight. What-to-send Depth is the usual
	            // image source and must not turn a canny/openpose/lineart pick into diffusers depth.
	            // Capture role before model swap — Fun-Union names lack "depth"/"norm" substrings.
	            string modelName = u.currModelName() ?? "";
	            bool wasDepth = modelName.IndexOf("depth", StringComparison.OrdinalIgnoreCase) >= 0;
	            bool wasNorms = modelName.IndexOf("norm", StringComparison.OrdinalIgnoreCase) >= 0;
	            bool wasFlux2 = ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2(modelName)
	                || ControlNetArchitectureRouter.IsFlux2FunAlwaysOnCandidate(modelName);
	            bool wasFlux1Union = ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(modelName)
	                || ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(modelName);
	            bool wasAnima = ControlNetArchitectureRouter.IsAnimaLlLiteAlwaysOnCandidate(modelName);
	            if (!wasDepth && !wasNorms && !wasFlux2 && !wasFlux1Union && !wasAnima) continue;
	            // Keep explicit None — refreshes must not re-force Fun-Union and block disable.
	            if (u.is_currModel_none) continue;
	            if (!ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(u.currModelName(), sdCkpt))
	                continue;
	            if (!u.dropdowns.TrySelectModelByName(replacement, out _, out _)) continue;
	            if (wasDepth || wasFlux2 || wasFlux1Union || wasAnima){
	                u.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth, allowOpenFileDialog: false);
	            } else if (wasNorms){
	                u.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Normals, allowOpenFileDialog: false);
	            }
	            healed++;
	        }
	        return healed;
	    }

	    /// <summary>
	    /// No compatible replacement (Krea/Wan/Lumina, empty InstantX/Fun-Union/Anima catalog):
	    /// drop leftover weights so the dropdown matches skipped alwayson, don't leave SD1.5 selected.
	    /// </summary>
	    int ClearFamilyMismatchedModelsToNone(string sdCkpt){
	        if (_controlNet_units == null) return 0;
	        int cleared = 0;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.dropdowns == null || u.is_currModel_none) continue;
	            if (u.IsCryptomatteWhatToSend()) continue;
	            if (!ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(u.currModelName(), sdCkpt))
	                continue;
	            if (!u.dropdowns.TrySelectModelNone()) continue;
	            cleared++;
	        }
	        return cleared;
	    }

	    /// <summary>
	    /// FLUX.1 Union-Pro only participates when the unit is expanded (isActivated).
	    /// Collapse would skip alwayson and look like unconstrained txt2img. Arm on generate, not per-frame.
	    /// </summary>
	    public int TryEnsureFlux1UnionDepthUnitArmed(){
	        if (_controlNet_units == null) return 0;
	        string sdCkpt = null;
	        try { sdCkpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }
	        if (!SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(sdCkpt)) return 0;
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(sdCkpt)) return 0;

	        ControlNetUnit_UI pick = null;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.is_currModel_none || u.IsCryptomatteWhatToSend()) continue;
	            if (!ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(u.currModelName()))
	                continue;
	            pick = u;
	            break;
	        }
	        if (pick == null) {
	            string[] models = _models != null ? _models.model_list : null;
	            int ix = ControlNetUnit_Dropdowns.FindPreferredFlux1UnionModelIndex(models);
	            if (ix < 0 || models == null) return 0;
	            pick = FirstNonCryptomatteUnit();
	            if (pick == null || pick.dropdowns == null) return 0;
	            if (!pick.dropdowns.TrySelectModelByName(models[ix], out _, out _)) return 0;
	        }
	        if (!pick.isActivated && !pick.TrySetActivated(true))
	            return 0;
	        string cnName = pick.currModelName() ?? "";
	        if (ControlNetArchitectureRouter.ShouldAutoArmDepth(cnName, sdCkpt)
	            || cnName.ToLowerInvariant().Contains("depth"))
	            pick.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth, allowOpenFileDialog: false);
	        return pick.isActivated ? 1 : 0;
	    }

	    public int TryEnsureFlux2FunUnionDepthUnitArmed(){
	        if (_controlNet_units == null) return 0;
	        string sdCkpt = null;
	        try { sdCkpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }
	        if (!SD_OptionsPacket.CheckpointLooksFlux2Dev(sdCkpt)) return 0;
	        if (SD_OptionsPacket.CheckpointNeedsKleinModules(sdCkpt)) return 0;

	        ControlNetUnit_UI pick = null;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.is_currModel_none || u.IsCryptomatteWhatToSend()) continue;
	            if (!ControlNetArchitectureRouter.IsFlux2FunAlwaysOnCandidate(u.currModelName()))
	                continue;
	            pick = u;
	            break;
	        }
	        if (pick == null) {
	            string[] models = _models != null ? _models.model_list : null;
	            int ix = ControlNetUnit_Dropdowns.FindPreferredFlux2ModelIndex(models);
	            if (ix < 0 || models == null) return 0;
	            pick = FirstNonCryptomatteUnit();
	            if (pick == null || pick.dropdowns == null) return 0;
	            if (!pick.dropdowns.TrySelectModelByName(models[ix], out _, out _)) return 0;
	        }
	        if (!pick.isActivated && !pick.TrySetActivated(true))
	            return 0;
	        string cnName = pick.currModelName() ?? "";
	        if (ControlNetArchitectureRouter.ShouldAutoArmDepth(cnName, sdCkpt)
	            || cnName.ToLowerInvariant().Contains("depth"))
	            pick.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth, allowOpenFileDialog: false);
	        return pick.isActivated ? 1 : 0;
	    }

	    public int TryEnsureAnimaLlLiteDepthUnitArmed(){
	        if (_controlNet_units == null) return 0;
	        string sdCkpt = null;
	        try { sdCkpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }
	        if (!SD_OptionsPacket.CheckpointLooksAnima(sdCkpt)) return 0;

	        ControlNetUnit_UI pick = null;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null || u.is_currModel_none || u.IsCryptomatteWhatToSend()) continue;
	            if (!ControlNetArchitectureRouter.IsAnimaLlLiteAlwaysOnCandidate(u.currModelName()))
	                continue;
	            pick = u;
	            break;
	        }
	        if (pick == null) {
	            string[] models = _models != null ? _models.model_list : null;
	            int ix = ControlNetUnit_Dropdowns.FindPreferredAnimaLlLiteIndex(models);
	            if (ix < 0 || models == null) return 0;
	            pick = FirstNonCryptomatteUnit();
	            if (pick == null || pick.dropdowns == null) return 0;
	            if (!pick.dropdowns.TrySelectModelByName(models[ix], out _, out _)) return 0;
	        }
	        if (!pick.isActivated && !pick.TrySetActivated(true))
	            return 0;
	        string cnName = pick.currModelName() ?? "";
	        if (ControlNetArchitectureRouter.ShouldAutoArmDepth(cnName, sdCkpt)
	            || cnName.IndexOf("depth", StringComparison.OrdinalIgnoreCase) >= 0)
	            pick.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth, allowOpenFileDialog: false);
	        return pick.isActivated ? 1 : 0;
	    }

	    public bool HasActivatedCryptomatteTap(){
	        if (_controlNet_units == null) return false;
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u != null && u.isActivated && u.IsCryptomatteWhatToSend())
	                return true;
	        }
	        return false;
	    }

	    // Provides a summary of the current settings for All ControlNet units,
	    // so that we can send a Generate request to stable diffusion.
	    // We can use what's already in 'intermediates' arg, or actually add stuff to it.
	    // NOTICE: some unit might refuse to participate (if some conditions are not met).
	    // If so, the array inside the args will be shorter.
	    /// <summary>Heal a mismatched unit and arm the depth ControlNet that matches the active checkpoint.</summary>
	    public void ArmMeshDepthForActiveCheckpoint(){
	        TryHealFamilyMismatchedModels();
	        TryEnsureFlux1UnionDepthUnitArmed();
	        TryEnsureFlux2FunUnionDepthUnitArmed();
	        TryEnsureAnimaLlLiteDepthUnitArmed();
	    }

	    public ControlNet_NetworkArgs GetArgs_forGenerationRequest( SD_GenRequestArgs_byproducts intermediates ){

	        // Once per generate, not from the per-frame Gen Art gate (that snapped the dropdown).
	        TryHealFamilyMismatchedModels();
	        TryEnsureFlux1UnionDepthUnitArmed();
	        TryEnsureFlux2FunUnionDepthUnitArmed();
	        TryEnsureAnimaLlLiteDepthUnitArmed();

	        var args_ofValid_units = new List<ControlNetUnit_NetworkArgs>();
	        if (_controlNet_units == null){
	            AppendCryptomatteSlotRoutes(intermediates);
	            return new ControlNet_NetworkArgs{ args = args_ofValid_units.ToArray() };
	        }

	        int numUnits = _controlNet_units.Count;
	        for(int i=0; i<numUnits; ++i){
	            var unit = _controlNet_units[i];
	            if (unit == null) continue;
	            ControlNetUnit_NetworkArgs arg = unit.GetArgs_forGenerationRequest(intermediates);
	            if(arg!=null){
	                args_ofValid_units.Add(arg);
	                ControlNetForgeTrace.RecordFromUnitArgs(i, arg,
	                    SD_InputPanel_UI.instance?.models?.selectedModel_name);
	            }
	        }
	        AppendCryptomatteSlotRoutes(intermediates);
	        ControlNet_NetworkArgs cnArgs = new ControlNet_NetworkArgs{
	            args = args_ofValid_units.ToArray(),
	        };
	        return cnArgs;
	    }

	    /// <summary>
	    /// Live unit snapshot for agents (no generate). Includes resolved Forge Neo type_filter.
	    /// </summary>
	    public List<Dictionary<string, object>> CollectLiveUnitWirePreview(){
	        var rows = new List<Dictionary<string, object>>();
	        if (_controlNet_units == null) return rows;
	        string ckpt = null;
	        try { ckpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }
	        for (int i = 0; i < _controlNet_units.Count; i++){
	            var u = _controlNet_units[i];
	            if (u == null) continue;
	            var wire = u.PeekForgeWireForDiagnostics(ckpt);
	            string what = u._whatImageToSend.ToString();
	            rows.Add(new Dictionary<string, object> {
	                { "unit", i },
	                { "activated", u.isActivated },
	                { "model", u.currModelName() ?? "None" },
	                { "what_to_send", what },
	                { "family", wire.family.ToString() },
	                { "module", wire.module ?? "" },
	                { "type_filter", wire.typeFilter ?? "" },
	                { "union_control_type", wire.unionControlType ?? "" },
	                { "would_send", u.isActivated && !u.is_currModel_none },
	            });
	        }
	        return rows;
	    }

	    /// <summary>
	    /// When Forge alwayson ControlNet is skipped (Klein / cloud), still record Cryptomatte slot routes.
	    /// One Cryptomatte tap (any of the 5 slots) fans N camera EXRs into packs 1..6.
	    /// </summary>
	    public void AppendCryptomatteSlotRoutes(SD_GenRequestArgs_byproducts intermediates) {
	        if (intermediates == null) return;
	        intermediates.cryptomatteSlots = null;
	        if (_controlNet_units == null) return;
	        var donors = new List<CryptomatteSlotRoute>();
	        for (int i = 0; i < _controlNet_units.Count; ++i) {
	            var unit = _controlNet_units[i];
	            if (unit == null || !unit.isActivated || !unit.IsCryptomatteWhatToSend()) continue;
	            donors.Add(unit.CollectCryptomatteSlotDonor());
	        }
	        if (donors.Count == 0) return;
	        string[] exrs = CryptomatteCapture.WrittenExrFilesStillOnDisk() ?? Array.Empty<string>();
	        if (exrs.Length > CryptomatteSlotRoute.MaxPacksOnOneNode && Viewport_StatusText.instance != null) {
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Cryptomatte: only the first " + CryptomatteSlotRoute.MaxPacksOnOneNode
	                + " camera EXRs attach as C=6 packs (crypto_c6 … crypto_c6_6).",
	                false, 5f, false);
	        }
	        var packs = CryptomatteSlotRoute.FanOutCameraPacks(donors, exrs);
	        for (int i = 0; i < packs.Count; i++) {
	            if (packs[i].exrFiles != null && packs[i].exrFiles.Length == 1)
	                packs[i].cameraIndex = CryptomatteCapture.ViewCameraIndexFromExrPath(packs[i].exrFiles[0]);
	            intermediates.AddCryptomatteSlot(packs[i]);
	        }
	    }


	    public void DoForEvery_CtrlUnit( Action<ControlNetUnit_UI,int> act_unitAndIndex ){
	        if (_controlNet_units == null || act_unitAndIndex == null) return;
	        for(int i=0; i<_controlNet_units.Count; ++i){
	            ControlNetUnit_UI unit = _controlNet_units[i];
	            if (unit == null) continue;
	            try {
	                act_unitAndIndex( unit, i);
	            } catch (Exception ex) {
	                Debug.LogWarning("[ControlNets] Unit " + i + " callback failed: " + ex.Message);
	            }
	        }
	    }

	    public void Save(StableProjectorz_SL spz){
	        if (spz == null) return;
	        spz.controlNetUnits_panel = new ControlNetUnits_Panel_SL();
	        spz.controlNetUnits_panel.ctrl_units = new List<ControlNetUnit_SL>();
	        if (_controlNet_units == null) return;

	        for(int i=0; i<_controlNet_units.Count; ++i){
	            if (_controlNet_units[i] == null) continue;
	            var unit_sl = new ControlNetUnit_SL();
	            try {
	                _controlNet_units[i].Save(i, unit_sl, spz.filepath_dataDir);
	                spz.controlNetUnits_panel.ctrl_units.Add(unit_sl);
	            } catch (Exception ex) {
	                Debug.LogWarning("[ControlNets] Save unit " + i + " failed: " + ex.Message);
	            }
	        }
	    }

	    public void Load(StableProjectorz_SL spz){
	        if (spz.controlNetUnits_panel == null || spz.controlNetUnits_panel.ctrl_units == null) return;
	        //remove any old unit:
	        EnsureExact_num_CTRLnets(0, instantDestroy_excess:true);
	        //load new units:
	        List<ControlNetUnit_SL> unitsSL = spz.controlNetUnits_panel.ctrl_units;
	        int loadedCount = ClampControlNetUnitCount(unitsSL.Count);
	        EnsureExact_num_CTRLnets( loadedCount, instantDestroy_excess:true );
	        // Saved slot count is the user's floor so the next host fetch cannot drop added units.
	        _userMinimumUnitCount = loadedCount;
	        // A project that saved extras keeps that count; the host must not append more until the user adds.
	        _userSlotCeiling = loadedCount > DefaultDisplayedControlNetUnitCount ? loadedCount : -1;

	        if (_controlNet_units == null) return;
	        for (int i=0; i<loadedCount && i<_controlNet_units.Count; ++i){
	             if (_controlNet_units[i] == null || unitsSL[i] == null) continue;
	             try {
	                 _controlNet_units[i].Load(unitsSL[i], spz.filepath_dataDir);
	             } catch (Exception ex) {
	                 Debug.LogWarning("[ControlNets] Load unit " + i + " failed: " + ex.Message);
	             }
	        }
	    }

	    void Start() {
	        EnsureAddControlNetSlotButton(
	            _controlUnits_parent,
	            "+ Control slot",
	            preferredWidth: -1f,
	            preferredHeight: 32f,
	            expandWidth: true);
	        ApplyAddSlotButtonsChrome();
	        SpzUiThemeOps.ThemeChanged += OnAddSlotThemeChanged;
	    }

	    void OnDestroy() {
	        SpzUiThemeOps.ThemeChanged -= OnAddSlotThemeChanged;
	        if (_hostFetchLoop != null) {
	            if (crtnMgr != null) crtnMgr.StopCoroutine(_hostFetchLoop);
	            else StopCoroutine(_hostFetchLoop);
	            _hostFetchLoop = null;
	        }
	        if (ReferenceEquals(instance, this))
	            instance = null;
	    }

	    void OnAddSlotThemeChanged() {
	        ApplyAddSlotButtonsChrome();
	    }

	    /// <summary>
	    /// Append one ControlNet unit using the same prefab as the host-spawned slots.
	    /// The new unit starts collapsed (same as every slot after the first).
	    /// </summary>
	    public ControlNetUnit_UI AddUserControlNetSlot() {
	        if (_controlNet_PREFAB == null || _controlUnits_parent == null) return null;
	        if (_controlNet_units == null)
	            _controlNet_units = new List<ControlNetUnit_UI>();
	        if (_controlNet_units.Count >= MaxControlNetUnitCount) return null;

	        int wanted = _controlNet_units.Count + 1;
	        _userMinimumUnitCount = Mathf.Max(_userMinimumUnitCount, wanted);
	        if (_userSlotCeiling >= 0)
	            _userSlotCeiling = Mathf.Max(_userSlotCeiling, wanted);
	        EnsureExact_num_CTRLnets(wanted, instantDestroy_excess: false);
	        if (_controlNet_units.Count == 0) return null;

	        ControlNetUnit_UI unit = _controlNet_units[_controlNet_units.Count - 1];
	        if (unit != null
	            && _models != null && _models.model_list != null
	            && _preprocessors_list != null && _preprocessors_list.module_list != null) {
	            unit.OnRefresh_WebuiInfo_Complete();
	        }
	        return unit;
	    }

	    /// <summary>
	    /// Host count is the webui/default size. User minimum keeps added slots when the host reports fewer.
	    /// A non-negative <paramref name="userCeiling"/> stops that host from recreating a slot the user removed.
	    /// Never above <see cref="MaxControlNetUnitCount"/>.
	    /// </summary>
	    public static int ResolveWantedUnitCount(int hostCount, int userMinimum, int userCeiling = -1) {
	        if (hostCount < 0) hostCount = 0;
	        if (userMinimum < 0) userMinimum = 0;
	        int wanted = Mathf.Max(hostCount, userMinimum);
	        if (userCeiling >= 0)
	            wanted = Mathf.Min(wanted, userCeiling);
	        return ClampControlNetUnitCount(wanted);
	    }

	    /// <summary>
	    /// The first <see cref="DefaultDisplayedControlNetUnitCount"/> slots are the default set and cannot be removed.
	    /// Only a later slot, and only while the list is longer than that default, can.
	    /// </summary>
	    public static bool CanRemoveControlNetSlot(int index, int totalCount) {
	        return totalCount > DefaultDisplayedControlNetUnitCount
	            && index >= DefaultDisplayedControlNetUnitCount
	            && index < totalCount;
	    }

	    /// <summary>
	    /// Remove one user-added slot. The default five stay. The next host refresh keeps this shorter list.
	    /// </summary>
	    public bool RemoveUserControlNetSlot(int index) {
	        if (_controlNet_units == null) return false;
	        if (!CanRemoveControlNetSlot(index, _controlNet_units.Count)) return false;
	        var unit = _controlNet_units[index];
	        _controlNet_units.RemoveAt(index);
	        if (unit != null)
	            Destroy(unit.gameObject);
	        int count = _controlNet_units.Count;
	        _userMinimumUnitCount = Mathf.Max(DefaultDisplayedControlNetUnitCount, count);
	        _userSlotCeiling = count;
	        PlaceUnitsBeforeAddButton();
	        return true;
	    }

	    public static int ClampControlNetUnitCount(int count) {
	        if (count < 0) count = 0;
	        return Mathf.Min(count, MaxControlNetUnitCount);
	    }

	    /// <summary>
	    /// Raise a Forge <c>config.json</c> so <c>control_net_unit_count</c> is at least
	    /// <see cref="DefaultDisplayedControlNetUnitCount"/> and never above <see cref="MaxControlNetUnitCount"/>.
	    /// A higher in-range value is left alone. Corrupt JSON is returned unchanged.
	    /// </summary>
	    public static string RaiseForgeConfigUnitCount(string json, out bool changed) {
	        changed = false;
	        JObject obj;
	        if (string.IsNullOrWhiteSpace(json))
	            obj = new JObject();
	        else {
	            try { obj = JObject.Parse(json); }
	            catch { return json; }
	        }

	        bool hasUnit = TryReadConfigInt(obj, "control_net_unit_count", out int current);
	        bool hasLegacy = TryReadConfigInt(obj, "control_net_max_models_num", out int legacy);
	        int next = (!hasUnit || current < DefaultDisplayedControlNetUnitCount)
	            ? DefaultDisplayedControlNetUnitCount
	            : Mathf.Min(current, MaxControlNetUnitCount);
	        int legacyNext = legacy;
	        if (hasLegacy) {
	            legacyNext = legacy < DefaultDisplayedControlNetUnitCount
	                ? DefaultDisplayedControlNetUnitCount
	                : Mathf.Min(legacy, MaxControlNetUnitCount);
	        }
	        bool unitChange = !hasUnit || current != next;
	        bool legacyChange = hasLegacy && legacy != legacyNext;
	        if (!unitChange && !legacyChange) return json;
	        obj["control_net_unit_count"] = next;
	        if (legacyChange)
	            obj["control_net_max_models_num"] = legacyNext;
	        changed = true;
	        return obj.ToString(Formatting.Indented);
	    }

	    static bool TryReadConfigInt(JObject obj, string key, out int value) {
	        value = 0;
	        if (obj == null || obj[key] == null || obj[key].Type == JTokenType.Null) return false;
	        try { value = obj[key].ToObject<int>(); return true; }
	        catch { return false; }
	    }

	    /// <summary>
	    /// Idempotent + slot control parented under the unit list or the thumbs strip.
	    /// </summary>
	    public Button EnsureAddControlNetSlotButton(
	        Transform parent,
	        string label,
	        float preferredWidth,
	        float preferredHeight,
	        bool expandWidth) {

	        if (parent == null) return null;
	        Transform existing = parent.Find(AddControlNetSlotButtonName);
	        if (existing != null) {
	            existing.SetAsLastSibling();
	            return existing.GetComponent<Button>();
	        }

	        var go = new GameObject(AddControlNetSlotButtonName, typeof(RectTransform));
	        go.transform.SetParent(parent, false);
	        go.transform.SetAsLastSibling();

	        var le = go.AddComponent<LayoutElement>();
	        le.preferredWidth = preferredWidth;
	        le.preferredHeight = preferredHeight;
	        le.minWidth = expandWidth ? -1f : 56f;
	        le.minHeight = preferredHeight > 0f ? preferredHeight : 48f;
	        le.flexibleWidth = expandWidth ? 1f : 0f;
	        le.flexibleHeight = expandWidth ? 0f : 1f;

	        var face = go.AddComponent<Image>();
	        face.color = new Color(0.18f, 0.18f, 0.18f, 0.95f);
	        face.raycastTarget = true;

	        var button = go.AddComponent<Button>();
	        button.targetGraphic = face;
	        button.onClick.AddListener(() => AddUserControlNetSlot());

	        var textGo = new GameObject("Text", typeof(RectTransform));
	        textGo.transform.SetParent(go.transform, false);
	        var textRect = textGo.GetComponent<RectTransform>();
	        textRect.anchorMin = Vector2.zero;
	        textRect.anchorMax = Vector2.one;
	        textRect.offsetMin = Vector2.zero;
	        textRect.offsetMax = Vector2.zero;
	        var tmp = textGo.AddComponent<TextMeshProUGUI>();
	        tmp.text = label;
	        tmp.fontSize = expandWidth ? 14f : 22f;
	        tmp.color = Color.white;
	        tmp.alignment = TextAlignmentOptions.Center;
	        tmp.raycastTarget = false;
	        if (TMP_Settings.defaultFontAsset != null)
	            tmp.font = TMP_Settings.defaultFontAsset;

	        ApplyAddControlNetSlotButtonChrome(button);
	        return button;
	    }

	    public static void ApplyAddControlNetSlotButtonChrome(Button button) {
	        if (button == null) return;
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(button.transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        SpzUiThemeOps.ApplyBoundChromeSelectable(button, t.controlBg, t.accent);
	        foreach (var tmp in button.GetComponentsInChildren<TMP_Text>(true)) {
	            if (tmp == null) continue;
	            SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, SpzUiThemeOps.InkOnControlFace(t), 14f);
	        }
	    }

	    void ApplyAddSlotButtonsChrome() {
	        if (_controlUnits_parent == null) return;
	        var button = _controlUnits_parent.Find(AddControlNetSlotButtonName)?.GetComponent<Button>();
	        ApplyAddControlNetSlotButtonChrome(button);
	    }


	    void Awake(){
	        if (instance != null){ DestroyImmediate(this);return; }
	        instance = this;
	        _hostFetchLoop = StartCtrlNetCrtn( FetchContiniously() );
	    }


	    IEnumerator FetchContiniously(){
        
	        DEBUG_FetchContiniously(0);

	        while (this != null){
	            if (!Connection_MGR.is_sd_connected){ 
	                yield return new WaitForSeconds(0.25f); 
	                continue; 
	            }
	            DEBUG_FetchContiniously(1);
            
	            yield return Fetch_WebuiInfo_crtn();
	            yield return new WaitForSeconds(3f);

	            DEBUG_FetchContiniously(2);
	        }
	    }

	    IEnumerator Fetch_WebuiInfo_crtn(){
	        DEBUG_FetchInfo(0);

	        DEBUG_FetchInfo(1);
	      //models list:
	        bool success = false;
	        System.Action<bool,string> onResult =  (isSuccess,text) => { 
	            success=isSuccess;
	            if (!isSuccess) return;
	            var parsed = CTRLnets_ModelList.CreateFromJSON(text);
	            if (parsed == null) { success = false; return; }
	            _models = parsed;
	        };
	        yield return FetchData_crtn(API_URL+"/model_list?update=true", onResult);
	        if (this == null) yield break;
	        if (!success){ yield break; }

	        DEBUG_FetchInfo(2);
	        //modules list:
	        success = false;
	        onResult =  (isSuccess,text) => { 
	            success=isSuccess;
	            if (!isSuccess) return;
	            var parsed = CTRLnets_PreprocessorsList.CreateFromJSON(text);
	            if (parsed == null) { success = false; return; }
	            _preprocessors_list = parsed;
	        };
	        yield return FetchData_crtn(API_URL+"/module_list?alias_names=false", onResult);
	        if (this == null) yield break;
	        if (!success){ yield break; }

	        DEBUG_FetchInfo(3);

	        //control net types:
	        success = false;
	        onResult =  (isSuccess,text) => { 
	            success=isSuccess;
	            _net_types = ControlTypesResponse.CreateFromJSON(text);
	        }; 
	        yield return FetchData_crtn(API_URL+"/control_types", onResult);
	        if (this == null) yield break;
	        //COMMENTED OUT KEPT FOR PRECAUTION:
	        //Some people had 404 for /control_types  (these are just presets of model+preprocessor, bulletpoints).
	        //But I'm not relying on them, so don't break and continue as if nothing happened:
	        //   if (!success){ yield break; }

	        DEBUG_FetchInfo(4);

	        int num_ctrlnetUnits = 0;
	        System.Action<int> on_set_numUnits = (int num)=>{ num_ctrlnetUnits=num; };
	        yield return FetchData_numCtrlUnits(on_set_numUnits);
	        if (this == null) yield break;
	        // Resolve never returns 0 under normal Neo/Forge defaults; keep guard for safety.
	        if(num_ctrlnetUnits==0){
	            UnityEngine.Debug.LogWarning("[ControlNet] Unit count resolved to 0; skipping EnsureExact this pass (will retry on next fetch).");
	            yield break;
	        }

	        int wantedUnits = ResolveWantedUnitCount(num_ctrlnetUnits, _userMinimumUnitCount, _userSlotCeiling);
	        EnsureExact_num_CTRLnets( wantedUnits, instantDestroy_excess:true );

	        DEBUG_FetchInfo(8, _controlNet_units.Count.ToString());
	        if (_controlNet_units != null) {
	            for (int i = 0; i < _controlNet_units.Count; i++) {
	                var u = _controlNet_units[i];
	                if (u == null) continue;
	                try { u.OnRefresh_WebuiInfo_Complete(); }
	                catch (System.Exception ex) { UnityEngine.Debug.LogException(ex); }
	            }
	        }
	    }


	    // Coroutine to handle the web request
	    IEnumerator FetchData_crtn( string url,  Action<bool,string> onResult ){
	        //Don't send network request to webui if rendering, else it seems to stuck it sometimes.
	        if(StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating){ yield break; }

	        DEBUG_FetchData(0);
	        UnityWebRequest request = UnityWebRequest.Get(url);
	        try {
	            yield return request.SendWebRequest();

	            bool isBad = request.result == UnityWebRequest.Result.ConnectionError;
	                isBad |= request.result == UnityWebRequest.Result.ProtocolError;
	            if (isBad){
	                DEBUG_FetchData(1, request.error);
	                onResult?.Invoke(false, "");
	            }else{
	                string body = request.downloadHandler != null ? request.downloadHandler.text : null;
	                DEBUG_FetchData(2, (body ?? "") + "\n\n");
	                onResult?.Invoke(true, body);
	            }
	        } finally {
	            request.Dispose();
	        }
	    }


	    // Attempts to get parameter 'number of control units', from webui.
	    // Tries legacy A1111 GET /controlnet/settings; Neo/reForge omit that route (404 expected).
	    // Then sysinfo Config; brief retry for race; then keep existing units or Neo default 3 (forge-neo-swap R3).
	    IEnumerator FetchData_numCtrlUnits( System.Action<int> on_set_numUnits ){

	        DEBUG_FetchInfo(5);
	        bool settingsOk = false;
	        int settingsUnits = 0;

	        System.Action<bool,string> onResult =  (isSuccess,text) => { 
	            settingsOk=isSuccess;
	            if (!isSuccess){ return; }
	            CTRLnets_Settings settings = CTRLnets_Settings.CreateFromJSON(text);
	            settingsUnits = settings != null ? settings.num_units() : 0;
	        };

	        yield return FetchData_crtn(API_URL+"/settings", onResult);
	        if (this == null) yield break;
	        if (settingsOk && settingsUnits > 0){
	            on_set_numUnits( settingsUnits );
	            DEBUG_FetchInfo(6, "success");
	            yield break; 
	        }
	        if (settingsOk && settingsUnits <= 0){
	            UnityEngine.Debug.LogWarning("[ControlNet] /controlnet/settings returned 0 units; falling through to sysinfo/default.");
	        } else {
	            // Neo: missing /settings is expected — do not treat as “no ControlNet.”
	            UnityEngine.Debug.Log("[ControlNet] /controlnet/settings unavailable (expected on Forge Neo / reForge); using sysinfo/default.");
	        }

	        int sysinfoUnits = 0;
	        if (SD_SysInfo_MGR.instance != null && SD_SysInfo_MGR.instance.sysInfo != null
	            && SD_SysInfo_MGR.instance.sysInfo.Config != null) {
	            sysinfoUnits = SD_SysInfo_MGR.instance.sysInfo.Config.num_units();
	        }
	        // Sysinfo polls every ~5s; CN fetch can win the race with Config still zero.
	        for (int attempt = 0; attempt < 6 && sysinfoUnits <= 0; attempt++) {
	            yield return new WaitForSeconds(0.5f);
	            if (SD_SysInfo_MGR.instance == null || SD_SysInfo_MGR.instance.sysInfo?.Config == null)
	                continue;
	            sysinfoUnits = SD_SysInfo_MGR.instance.sysInfo.Config.num_units();
	        }

	        int existing = _controlNet_units != null ? _controlNet_units.Count : 0;
	        int resolved = ResolveCtrlNetUnitCount(settingsOk, settingsUnits, sysinfoUnits, existing);
	        on_set_numUnits( resolved );
	        DEBUG_FetchInfo(7, resolved.ToString());
	    }

	    /// <summary>
	    /// Pure unit-count resolver for Neo/Forge/A1111 (forge-neo-swap R3). Prefer settings &gt;0,
	    /// then sysinfo &gt;0, then keep existing UI units, else Neo default.
	    /// </summary>
	    public static int ResolveCtrlNetUnitCount(bool settingsOk, int settingsUnits, int sysinfoUnits, int existingUnits) {
	        if (settingsOk && settingsUnits > 0)
	            return settingsUnits;
	        if (sysinfoUnits > 0)
	            return sysinfoUnits;
	        if (existingUnits > 0)
	            return existingUnits;
	        return DefaultCtrlNetUnitCountWhenUnknown;
	    }


	    void EnsureExact_num_CTRLnets(int wantedNum, bool instantDestroy_excess){
	        wantedNum = ClampControlNetUnitCount(wantedNum);
	        DEBUG_EnsureCount(0);
	        if (_controlNet_units == null)
	            _controlNet_units = new List<ControlNetUnit_UI>();
	        int count = _controlNet_units.Count;
	        int excess = count - wantedNum;
	        if(excess==0){
	            DEBUG_EnsureCount(1);
	            PlaceUnitsBeforeAddButton();
	            return; //all good.
	        }

	        bool hadExcess = destroyExcess(count, excess, instantDestroy_excess);
	        if(hadExcess){
	            PlaceUnitsBeforeAddButton();
	            return;
	        }

	        DEBUG_EnsureCount(3, Mathf.Abs(excess).ToString() + " adding new ones" );

	        for(int i=0; i<Mathf.Abs(excess); ++i){
	            var unit = Instantiate(_controlNet_PREFAB, _controlUnits_parent);
	            _controlNet_units.Add(unit);
	        }
	        PlaceUnitsBeforeAddButton();
	    }

	    /// <summary>
	    /// Units stay in list order; the add button stays the last sibling so it is not counted as a unit.
	    /// </summary>
	    void PlaceUnitsBeforeAddButton() {
	        if (_controlNet_units == null) return;
	        for (int i = 0; i < _controlNet_units.Count; i++) {
	            var unit = _controlNet_units[i];
	            if (unit == null) continue;
	            unit.transform.SetSiblingIndex(i);
	            unit.SetListedSlotIndex(i);
	        }
	        if (_controlUnits_parent == null) return;
	        Transform add = _controlUnits_parent.Find(AddControlNetSlotButtonName);
	        if (add != null) {
	            add.SetAsLastSibling();
	            var addButton = add.GetComponent<Button>();
	            if (addButton != null)
	                addButton.interactable = _controlNet_units.Count < MaxControlNetUnitCount;
	        }
	    }


	    bool destroyExcess(int count, int excess, bool instantDestroy_excess){
	        if(excess<=0){ return false;}
	        //too many:
	        DEBUG_EnsureCount(2, excess.ToString()+ " removing redundant ones");
	        for (int i=0; i<excess; ++i){
	            var unit = _controlNet_units[count-i-1];
	            if (unit == null) continue;
	            if(instantDestroy_excess){
	                DestroyImmediate(unit.gameObject);
	            }else{
	                Destroy(unit.gameObject);
	            }
	        }
	        _controlNet_units.RemoveRange(count-excess, excess);
	        return true;
	    }


    
	    void DEBUG_FetchContiniously(int KeyIx, string suffix=""){
	        #if SP_VERBOSE_CTRLNET_DEBUG
	        Dictionary<int, string> dict = new Dictionary<int, string>(){
	            {0, "SD_ControlNetsList_UI::FetchContiniously() CTRLNets List FetchContiniously entered"},
	            {1, "SD_ControlNetsList_UI::FetchContiniously() CTRLNets List starting the RefreshInfo_fromNet_crnt"},
	            {2, "\n\n\n\n\n\n\n\n\n\n" },
	        };
	        Debug.Log(dict[KeyIx] + suffix);
	        #endif
	    }


	    void DEBUG_FetchInfo(int KeyIx, string suffix=""){
	        #if SP_VERBOSE_CTRLNET_DEBUG
	        Dictionary<int, string> dict = new Dictionary<int, string>(){
	            {0, "\n\n--SD_ControlNetsList_UI::FetchInfo() CTRLNetsList entered RefreshInfo_fromNet_crnt()\n\n"},
	            {1, "\n\n--SD_ControlNetsList_UI::FetchInfo() CTRLNetsList going to fetch models"},
	            {2, "\n\n--SD_ControlNetsList_UI::FetchInfo() CTRLNetsList going to fetch modules" },
	            {3, "\n\n--SD_ControlNetsList_UI::FetchInfo() CTRLNetsList going to fetch control types" },
	            {4, "\n\n--SD_ControlNetsList_UI::FetchInfo() CTRLNetsList going to fetch settings" },
	            {5, "\n\n--SD_ControlNetsList_UI::FetchInfo() FetchData_numCtrlUnits() started."  },
	            {6, "\n\n--SD_ControlNetsList_UI::FetchInfo() FetchData_numCtrlUnits() legacy a1111 queried: "  },
	            {7, "\n\n--SD_ControlNetsList_UI::FetchInfo() FetchData_numCtrlUnits() Forge queried. "  },
	            {8, "\n\n--SD_ControlNetsList_UI::FetchInfo() _controlNet_units.Count: "  },
	        };
	        Debug.Log(dict[KeyIx] + suffix);
	        #endif
	    }


	    void DEBUG_FetchData(int KeyIx, string suffix=""){
	        #if SP_VERBOSE_CTRLNET_DEBUG
	        Dictionary<int, string> dict = new Dictionary<int, string>(){
	            {0, "------SD_ControlNetsList_UI::FetchData() CTRLNET going to fetch info"},
	            {1, "------SD_ControlNetsList_UI::FetchData() Error: "},
	            {2, "------SD_ControlNetsList_UI::FetchData() CTRLNET obtained info:\n\n" },
	        };
	        Debug.Log(dict[KeyIx] + suffix);
	        #endif
	    }


	    void DEBUG_EnsureCount(int KeyIx, string suffix=""){
	        #if SP_VERBOSE_CTRLNET_DEBUG
	        Dictionary<int, string> dict = new Dictionary<int, string>(){
	            {0, "------SD_ControlNetsList_UI::EnsureCount() EnsureExact_num_CTRLnets entered"},
	            {1, "------SD_ControlNetsList_UI::EnsureCount() excess 0, all good"},
	            {2, $"------SD_ControlNetsList_UI::EnsureCount() too many "},
	            {3, $"------SD_ControlNetsList_UI::EnsureCount() too few "},
	        };
	        Debug.Log(dict[KeyIx] + suffix);
	        #endif
	    }
	}




	//response to  GET /model_list?update=true

	    [Serializable]
	    public class CTRLnets_ModelList{
	        public string[] model_list;
	        public static CTRLnets_ModelList CreateFromJSON(string jsonString){
	            if (string.IsNullOrWhiteSpace(jsonString)) return null;
	            try {
	                var settings = new JsonSerializerSettings{ TypeNameHandling = TypeNameHandling.Auto, };
	                return JsonConvert.DeserializeObject<CTRLnets_ModelList>(jsonString, settings);
	            } catch {
	                return null;
	            }
	        }
	    }


	//response to GET /module_list?alias_names=false

	    [System.Serializable]
	    public class CTRLnets_SliderDetail{
	        public string name;
	        public float value;
	        public float min;
	        public float max;
	        public float step;
	    }

	    [System.Serializable]
	    public class CTRLnets_ModuleDetail{
	        public bool model_free;
	        public CTRLnets_SliderDetail[] sliders;
	    }

	    [System.Serializable]
	    public class CTRLnets_PreprocessorsList{
	        public string[] module_list;
	        public Dictionary<string, CTRLnets_ModuleDetail> module_detail;
	        public static CTRLnets_PreprocessorsList CreateFromJSON(string jsonString){
	            if (string.IsNullOrWhiteSpace(jsonString)) return null;
	            try {
	                var settings = new JsonSerializerSettings{ TypeNameHandling = TypeNameHandling.Auto, };
	                return JsonConvert.DeserializeObject<CTRLnets_PreprocessorsList>(jsonString, settings);
	            } catch {
	                return null;
	            }
	        }
	    }


	//response to AFTER GET /control_types

	    public class ControlTypeDetails
	    {
	        [JsonProperty("module_list")]
	        public string[] module_list;
	        [JsonProperty("model_list")]
	        public string[] model_list;
	        [JsonProperty("default_option")]
	        public string default_option;
	        [JsonProperty("default_model")]
	        public string default_model;
	    }

	    public class ControlTypesResponse
	    {
	        [JsonProperty("control_types")]
	        public Dictionary<string, ControlTypeDetails> control_types;
	        public static ControlTypesResponse CreateFromJSON(string jsonString){
	            try{
	                // Use class-type information, to support inheritance of objects:
	                var settings = new JsonSerializerSettings{ TypeNameHandling = TypeNameHandling.Auto, };
	                return JsonConvert.DeserializeObject<ControlTypesResponse>(jsonString, settings);
	            }
	            catch (Exception e){ // Catching a more general exception
	                UnityEngine.Debug.LogError("Exception during JSON deserialization: " + e.Message);
	                return null;
	            }
	        }
	    }


	//response to GET /settings
	    [System.Serializable]
	    public class CTRLnets_Settings{
	        public int control_net_unit_count; //how many actual NET UNITS, not the model types.
	        public int control_net_max_models_num; //older variant of the count, some users had it.
	        public int num_units(){ 
	            return Mathf.Max(control_net_unit_count, control_net_max_models_num); 
	        }

	        public static CTRLnets_Settings CreateFromJSON(string jsonString){
	            if (string.IsNullOrWhiteSpace(jsonString)) return null;
	            try {
	                var settings = new JsonSerializerSettings{ TypeNameHandling = TypeNameHandling.Auto, };
	                return JsonConvert.DeserializeObject<CTRLnets_Settings>(jsonString, settings);
	            } catch {
	                return null;
	            }
	        }
	    }
}//end namespace
