using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System;
using UnityEngine.EventSystems;

namespace spz {

	public enum MultiView_StartEditMode_Args{
	    None = 0, 
	    DontFocusTheCamera = 1,
	}

	//this enum is flags. 0, 1,2,4,8 etc
	//We stop edit when number of cameras becomes more than 1.
	public enum MultiView_StopEdit_Args{ 
	    Nothing = 0,
	    RestoreToPriorPositions=1,
	    FocusTheCamera = 2,
	};
    

	public class MultiView_Ribbon_UI : MonoBehaviour {
	    public static MultiView_Ribbon_UI instance { get; private set; } = null;

	    [SerializeField] MultiView_SortButtons_UI _sortPins_Button;
	    [SerializeField] Button _BlendCams_button;
	    [SerializeField] GameObject _blendCams_space;
	    [SerializeField] Animation _BlendCams_button_anim;
	    [SerializeField] Toggle _showGrid_toggle;
	    [Space(10)]
	    [SerializeField] SliderUI_Snapping _numCameras_slider;
	    [SerializeField] TextMeshProUGUI _numCams_numberText;
	    [Space(10)]
	    [SerializeField] List<Toggle> _editPOV_toggles;//allow to enable editing (brushing, etc) specific POV of the projection.
	    [SerializeField] GameObject _turnMeON_ifEditingMode;

	    MultiView_StopEdit_Args _stopEdit_args;
	    int _prevSliderValue = 0;
	    int _wantedNumCams   = 0;//we'll ensure everything respects this number, during LateUpdate.
	    /// <summary>Slider / orbit intent. May be greater than cameras currently drawn as columns.</summary>
	    public int WantedNumViewCameras => _wantedNumCams;

	    /// <summary>
	    /// Traditional multi-view columns and Multi View Z share this slider.
	    /// Blend Cams can drop <see cref="WantedNumViewCameras"/> to 1 while the slider/icon still hold N.
	    /// </summary>
	    public int CaptureNumViewCameras() {
		    int n = Mathf.Max(1, _wantedNumCams);
		    if (_numCameras_slider != null)
			    n = Mathf.Max(n, Mathf.RoundToInt(_numCameras_slider.value));
		    int icon = currIcon_numPovs();
		    if (icon > n) n = icon;
		    return Mathf.Clamp(n, 1, UserCameras_MGR.MAX_NUM_VIEW_CAMERAS);
	    }

	    // Helps to figure out which brush-mask to tweak (what we will be painting)
	    // Even if we have 4 pov inside a generation, current camera might be #2,  but currentPovIx might be #3, etc
	    // NOTICE 5 - sibling index because they are arranged in reversed order in hieararchy.
	    public int currentPovIx {
	        get {
	            if (_editPOV_toggles == null) return 0;
	            for (int i = 0; i < _editPOV_toggles.Count; i++) {
	                var t = _editPOV_toggles[i];
	                if (t != null && t.isOn)
	                    return 5 - t.transform.GetSiblingIndex();
	            }
	            return 0;
	        }
	    }
	    public int hoveredPovIx { get; private set; } = -1; //cursor might be hovering a pov-toggle, but not click it yet. Useful for previewing via checker-texture.
	    public bool _isEditingMode{ get; private set; } = false;
	    public bool _isShowGrid => _showGrid_toggle != null && _showGrid_toggle.isOn;

	    public static Action<MultiView_StartEditMode_Args> OnStartEditMode { get; set; } = null;
	    public static Action<MultiView_StopEdit_Args> OnStop1_EditMode { get; set; } = null;
	    public static Action OnStop2_EditMode { get; set; } = null;//invoked after 'OnStopEditMode'. Helps to order things.
    



	    void OnCameraPlacements_Restored(GenData2D genData) {
	        // A missing or empty POV list must not zero the camera count. Zero turns every view camera off.
	        if (genData == null || genData.povInfos == null || genData.povInfos.numEnabled < 1) return;
	        _wantedNumCams = genData.povInfos.numEnabled;
	    }


	    void OnSlider_NumCameras(float val){
	        int sliderNum = Mathf.RoundToInt(val);
	        if (_numCams_numberText != null)
	            _numCams_numberText.text = sliderNum.ToString();
	        _wantedNumCams = sliderNum;
	        //DO NOT update the _prevSliderValue, it's done in LateUpdate.
	    }


	    void OnViewCamera_Toggled(int camIx, bool isOn){
	        if (UserCameras_MGR.instance == null) return;
	        int numCams =  UserCameras_MGR.instance.numActiveViewCameras();
	        _wantedNumCams = numCams;
	        // Keep prev in sync so LateUpdate does not call EnableExactly_N (contiguous 0..N-1)
	        // and remaps an arbitrary non-trailing camera toggle.
	        _prevSliderValue = numCams;
	        if (_numCams_numberText != null)
		        _numCams_numberText.text = numCams.ToString();
	        if (_numCameras_slider != null)
		        _numCameras_slider.SetSliderValue(numCams, invokeCallback:false);
	    }


	    public int currIcon_numPovs(){
	        IconUI icon = Art2D_IconsUI_List.instance?._mainSelectedIcon;
	        if(icon == null){ return 1; }
	        if(icon._genData==null){ return 1; }
	        return icon._genData.povInfos.numEnabled;
	    }

	    void OnToggleButton_EditMode() => _wantedNumCams = 1;

	    /// <summary>
	    /// Multi View Z Reset: drop the quiet orbit and leave one station camera.
	    /// Both camera-count counters move together so LateUpdate does not enter Blend Cams
	    /// and turn the extra views back on.
	    /// </summary>
	    public void ExitOrbitToSingleStation() {
		    UserCameras_MGR.OrbitPresetArmed = false;
		    UserCameras_MGR.OrbitCaptureHidesExtraViews = false;
		    UserCameras_MGR.instance?.SyncOrbitCaptureCameraEnabled();
		    UserCameras_MGR.instance?.ClearOrbitPresetHold();
		    CamerasMGR_PinsZone_UI.instance?.SetOrbitPinsHidden(false);
		    if (_isEditingMode)
			    StopEditMode(MultiView_StopEdit_Args.Nothing, keepEdit_if_currIcon_has_1_POV: false);
		    var cams = UserCameras_MGR.instance;
		    cams?.EnableExactly_N_ViewCameras(1);
		    cams?.SyncOrbitCaptureCameraEnabled();
		    cams?.TrySetCurrentViewCameraIndex(0);
		    _wantedNumCams = 1;
		    _prevSliderValue = 1;
		    if (_numCams_numberText != null)
			    _numCams_numberText.text = "1";
		    if (_numCameras_slider != null)
			    _numCameras_slider.SetSliderValue(1, invokeCallback: false);
		    CamerasMGR_PinsZone_UI.instance?.ApplyCurrentDefaultPinLayout();
	    }

	    /// <summary>
	    /// After an orbit Generate finishes, enter Blend Cams (edit / paint mode) the same way the button does.
	    /// </summary>
	    public void EnterBlendModeAfterOrbitGeneration(GenData2D gen) {
		    bool orbit = UserCameras_MGR.OrbitPresetArmed
		        || UserCameras_MGR.OrbitCaptureHidesExtraViews
		        || UserCameras_MGR.OrbitFreeLook;
		    if (!orbit) { return; }
		    bool blend = UserCameras_MGR.OrbitAutoBlendAfterGenerate
		        && gen != null && gen.povInfos != null && gen.povInfos.numEnabled > 1
		        && !_isEditingMode;
		    UserCameras_MGR.instance?.ReleaseOrbitToTraditional();
		    if (blend)
			    _wantedNumCams = 1;
	    }

	    void OnOrderPins_Button(){
	        int numCamsSlider = _numCameras_slider != null ? Mathf.RoundToInt(_numCameras_slider.value) : 0;
	        int numCamsIcon   = currIcon_numPovs();
	        // OG had `int _wantedNumCams` here (shadowed field — pins never updated wanted count). Assign the field.
	        _wantedNumCams = Mathf.Max(numCamsSlider, numCamsIcon);
	        CamerasMGR_PinsZone_UI.instance?.OnOrderPinsButton();
	        _stopEdit_args = MultiView_StopEdit_Args.RestoreToPriorPositions;
	    }

	    void OnWillDispose_GenerationData(GenData2D genData){
	        int numCamsSlider = _numCameras_slider != null ? Mathf.RoundToInt(_numCameras_slider.value) : 0;
	        int numCamsIcon = currIcon_numPovs();
	        _wantedNumCams = Mathf.Max(numCamsSlider, numCamsIcon);
	        _stopEdit_args = MultiView_StopEdit_Args.Nothing;
	    }


	    void OnWorkflowMode_Toggled(){
	        //Nov 2024 Commented out, annoying:
	        // _wantedNumCams = 1;
	        if (_BlendCams_button_anim != null)
	            _BlendCams_button_anim.Play(); //to catch user's attention.
	    }

	    void OnWorkflowMode_Changed(WorkflowRibbon_CurrMode _) => OnWorkflowMode_Toggled();


	    void EarlyUpdate(){
	        Vector2 cursorPos = KeyMousePenInput.cursorScreenPos();
	        bool contains = RectTransformUtility.RectangleContainsScreenPoint(transform as RectTransform, cursorPos);

	        if (_turnMeON_ifEditingMode != null)
	            _turnMeON_ifEditingMode.SetActive(_isEditingMode);

	        if (_isEditingMode){
	            bool isToggleShown(int ix) =>
	                _editPOV_toggles != null
	                && ix >= 0 && ix < _editPOV_toggles.Count
	                && _editPOV_toggles[ix] != null
	                && _editPOV_toggles[ix].gameObject.activeSelf;

	            if(Input.GetKeyDown(KeyCode.F1) && isToggleShown(0)){ _editPOV_toggles[0].isOn = true; }
	            if(Input.GetKeyDown(KeyCode.F2) && isToggleShown(1)){ _editPOV_toggles[1].isOn = true; }
	            if(Input.GetKeyDown(KeyCode.F3) && isToggleShown(2)){ _editPOV_toggles[2].isOn = true; }
	            if(Input.GetKeyDown(KeyCode.F4) && isToggleShown(3)){ _editPOV_toggles[3].isOn = true; }
	            if(Input.GetKeyDown(KeyCode.F5) && isToggleShown(4)){ _editPOV_toggles[4].isOn = true; }
	            if(Input.GetKeyDown(KeyCode.F6) && isToggleShown(5)){ _editPOV_toggles[5].isOn = true; }
            
	            if (_BlendCams_button != null)
	                _BlendCams_button.gameObject.SetActive(false);
	            if (_blendCams_space != null)
	                _blendCams_space.gameObject.SetActive(false);
	        }
	        else{//not editing mode:
	            bool isOn =  currIcon_numPovs() > 1;
	            if (_BlendCams_button != null)
	                _BlendCams_button.gameObject.SetActive(isOn);
	            if (_blendCams_space != null)
	                _blendCams_space.gameObject.SetActive(isOn);
	        }
	    }


	    void LateUpdate(){
	        if (UserCameras_MGR.instance == null) { return; } //scenes are probably still loading.
	        if (ModelsHandler_3D.instance == null) { return; }
	        if (CryptomatteCapture.IsHoldingViewCameras) { return; }

	        LateUpdate_PrntHints_maybe();
	        LateUpdate_EnsureEditPOV_Toggles();

	        if(_prevSliderValue == _wantedNumCams){
	            LateUpdate_Done();
	            return; //because slider still sends callback even if not incremented to next integer.
	        }

	        int previousWanted = _prevSliderValue;
	        UserCameras_MGR.OrbitPresetArmed = false;
	        UserCameras_MGR.instance?.ClearOrbitPresetHold();
	        bool restoreScreenCameras = UserCameras_MGR.OrbitCaptureHidesExtraViews;
	        if (restoreScreenCameras) {
		        UserCameras_MGR.OrbitCaptureHidesExtraViews = false;
		        UserCameras_MGR.instance?.SyncOrbitCaptureCameraEnabled();
		        CamerasMGR_PinsZone_UI.instance?.SetOrbitPinsHidden(false);
	        }
	        if (_numCameras_slider != null)
	            _numCameras_slider.SetSliderValue( _wantedNumCams, invokeCallback:false);
	        UserCameras_MGR.instance?.EnableExactly_N_ViewCameras( _wantedNumCams );
	        if (restoreScreenCameras) {
		        UserCameras_MGR.instance?.SyncOrbitCaptureCameraEnabled();
	        }

	        // Enable alone leaves leftover perspective centers; nearest-pin hover then drives the wrong cam.
	        if (MultiviewPinLayoutRules.ShouldAutoLayoutPinsAfterCamCountChange(previousWanted, _wantedNumCams)) {
	            CamerasMGR_PinsZone_UI.instance?.ApplyCurrentDefaultPinLayout();
	        }
        
	        if(_wantedNumCams > 1){
	            StopEditMode(_stopEdit_args, keepEdit_if_currIcon_has_1_POV:false);
	        }else{
	            StartEditMode(MultiView_StartEditMode_Args.DontFocusTheCamera);
	        }
	        LateUpdate_Done();
	    }

	    void LateUpdate_PrntHints_maybe(){
	        // Only on a count change. While the count stays above 2 this used to call
	        // ShowStatusText every frame with the progress bar hidden, so Generate never kept its bar.
	        if (_prevSliderValue == _wantedNumCams) { return; }
	        if(_prevSliderValue == 1  && _wantedNumCams == 2){//incremented from 1 to 2, so, show tooltip.
	            string msg = "Arrange numbers to cover more pixels.   Zoom, drag, rotate to capture different sides.  Avoid overlap."
	                    +"\nPut 'variants, strong shadows' into Negative Prompt.   Increase resolution.   Press 'Blend Cams' to adjust.";
	            Viewport_StatusText.instance?.ShowStatusText(msg, false, 13, false);
	        }else if(_wantedNumCams > 2){
	            string msg = "Orbit/Zoom/Pan while hovering numbers.  Or press BlendCams to enter Editing/Painting mode.";
	            Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false);
	        }
	    }

	    void LateUpdate_EnsureEditPOV_Toggles(){
	        if (_editPOV_toggles == null || _editPOV_toggles.Count == 0) return;
	        int iconPovs = currIcon_numPovs();
	        for (int i=0; i<_editPOV_toggles.Count; i++){
	            var tog = _editPOV_toggles[i];
	            if (tog == null) continue;
	            bool need_gameObj_on  = i < iconPovs;
	            bool toggleWasEnabled = tog.isOn;

	            tog.gameObject.SetActive(need_gameObj_on);
	            // Only activate entire gameObject of 0th toggle if more than 1 camera.
	            // Otherwise the single toggle looks weird:
	            if (_editPOV_toggles[0] != null)
	                _editPOV_toggles[0].gameObject.SetActive(iconPovs>1);

	            if(toggleWasEnabled && tog.gameObject.activeSelf==false){
	                // Prefer a still-visible POV; never force hidden toggle[0] when iconPovs<=1.
	                bool reassigned = false;
	                for (int j = 0; j < _editPOV_toggles.Count; j++){
	                    var other = _editPOV_toggles[j];
	                    if (other != null && other.gameObject.activeSelf){
	                        other.isOn = true;
	                        reassigned = true;
	                        break;
	                    }
	                }
	                if (!reassigned && iconPovs <= 1){
	                    // Single-cam / no visible POV edits — leave toggles alone (all inactive).
	                }
	            }
	        }
	        RefreshPovAndGridChromeSelection();
	    }

	    void LateUpdate_Done(){ 
	        _prevSliderValue = _wantedNumCams;
	        _stopEdit_args = MultiView_StopEdit_Args.Nothing;
	    }
    

	    void StartEditMode( MultiView_StartEditMode_Args arg = MultiView_StartEditMode_Args.None ){
	        if(_isEditingMode){ return; }

	        if(currIcon_numPovs() > 1){ 
	            string msg = "Blending the Cameras:  help each camera know better where to project."+
	                         "\nUse the white brush.  Change between cameras via F1, F2, etc.";
	            Viewport_StatusText.instance?.ShowStatusText(msg, false, 10, false);
	        }
	        _isEditingMode = true;
	        OnStartEditMode?.Invoke(arg);
	        UserCameras_MGR.instance?.PresentEditModeCamera(currentPovIx);
	    }


	    void StopEditMode(MultiView_StopEdit_Args howToStop, bool keepEdit_if_currIcon_has_1_POV=true){
	        if(!_isEditingMode){ return; }
	        if(keepEdit_if_currIcon_has_1_POV  &&  currIcon_numPovs() <= 1){ return;} //remain in the editing mode

	        _isEditingMode = false;
	        OnStop1_EditMode?.Invoke( howToStop );
	        OnStop2_EditMode?.Invoke();
	    }

	    /// <summary>
	    /// Orbit-rig snap only. Sets both camera-count counters so <see cref="LateUpdate"/> does not
	    /// lerp pins onto the prefab layout, and leaves edit mode when more than one slot is on.
	    /// Does not call <c>ApplyCurrentDefaultPinLayout</c>.
	    /// </summary>
	    public void LeaveEditModeForOrbitSnap(int enabledCount){
	        if (enabledCount < 1) { return; }
	        _wantedNumCams = enabledCount;
	        _prevSliderValue = enabledCount;
	        if (_numCams_numberText != null)
		        _numCams_numberText.text = enabledCount.ToString();
	        if (_numCameras_slider != null)
		        _numCameras_slider.SetSliderValue(enabledCount, invokeCallback: false);
	        if (enabledCount > 1)
		        StopEditMode(MultiView_StopEdit_Args.Nothing, keepEdit_if_currIcon_has_1_POV: false);
	    }


	    void On_SD_willGenerateArt(GenData2D newGenData){
	        if (newGenData == null || newGenData.povInfos == null) return;
	        if(newGenData.povInfos.numEnabled <= 1){ return; }
	        if (_BlendCams_button_anim != null)
	            _BlendCams_button_anim.Play();//else, is multiview, so play attention-animation.
	    }


	#region init / deinit
	    void Awake(){
	        if(instance != null){ DestroyImmediate(this); return; }
	        instance = this;
	        UserCameras_MGR._Act_OnRestoreCameraPlacements += OnCameraPlacements_Restored;
	        UserCameras_MGR._Act_OnTogledViewCamera += OnViewCamera_Toggled;

	        if (EarlyUpdate_callbacks_MGR.instance != null)
	            EarlyUpdate_callbacks_MGR.instance.onEarlyUpdate3 += EarlyUpdate;
	        Init_NumCams_Slider();

	        if (_sortPins_Button != null){ 
	            _sortPins_Button.onClick += OnOrderPins_Button;
	        }
	        if (_BlendCams_button != null)
	            _BlendCams_button.onClick.AddListener( OnToggleButton_EditMode );

	        GenData2D_Archive.OnWillDispose_GenerationData += OnWillDispose_GenerationData;

	        if (_turnMeON_ifEditingMode != null)
	            _turnMeON_ifEditingMode.SetActive(false);

	        SpzUiThemeOps.ThemeChanged += ApplyMultiviewChromeThemeTokens;
	        WirePovChromeSelectionRefresh();
	        ApplyMultiviewChromeThemeTokens();
	    }

	    void OnEnable() {
	        ApplyMultiviewChromeThemeTokens();
	    }

	    void Start(){
	        WorkflowRibbon_UI._Act_OnModeChanged += OnWorkflowMode_Changed;

	        _prevSliderValue = 0;
	        _isEditingMode = false;
	        OnToggleButton_EditMode();

	        if (_editPOV_toggles != null && _editPOV_toggles.Count > 0) {
	            for (int i = 0; i < _editPOV_toggles.Count; i++) {
	                if (_editPOV_toggles[i] != null)
	                    _editPOV_toggles[i].SetIsOnWithoutNotify(false);
	            }
	            if (_editPOV_toggles[0] != null)
	                _editPOV_toggles[0].isOn = true;//to invoke the OnEditPov_Toggle() callback.
	        }
	        RefreshPovAndGridChromeSelection();

	        GenData2D_Archive.OnWillGenerate += On_SD_willGenerateArt;
        
	        Settings_MGR._Act_verticalRibbonsSwapped += OnSettings_ToolRibbonSwapped;
	        if (Settings_MGR.instance != null)
	            OnSettings_ToolRibbonSwapped( Settings_MGR.instance.get_viewport_isSwapVerticalRibbons() );
	    }

	    /// <summary>
	    /// Nomad hides POV Checkmark bevel plates — selection is flat fill only.
	    /// Re-tint fills whenever POV/grid selection changes (ThemeChanged alone is not enough).
	    /// </summary>
	    void WirePovChromeSelectionRefresh() {
	        if (_editPOV_toggles != null) {
	            for (int i = 0; i < _editPOV_toggles.Count; i++) {
	                var pov = _editPOV_toggles[i];
	                if (pov == null) continue;
	                pov.onValueChanged.RemoveListener(OnPovOrGridChromeChanged);
	                pov.onValueChanged.AddListener(OnPovOrGridChromeChanged);
	            }
	        }
	        if (_showGrid_toggle != null) {
	            _showGrid_toggle.onValueChanged.RemoveListener(OnPovOrGridChromeChanged);
	            _showGrid_toggle.onValueChanged.AddListener(OnPovOrGridChromeChanged);
	        }
	    }

	    void OnPovOrGridChromeChanged(bool isOn) {
		    RefreshPovAndGridChromeSelection();
		    if (!isOn || !_isEditingMode) { return; }
		    // The number only highlighted a POV. Show that camera and arm the white brush.
		    UserCameras_MGR.instance?.PresentEditModeCamera(currentPovIx);
		    SD_BrushRibbon_UI_Direction.instance?.ArmProjectionPaint();
	    }

	    /// <summary>Re-apply flat selected fills from current isOn (BoundChrome only).</summary>
	    public void RefreshPovAndGridChromeSelection() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            if (_showGrid_toggle != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_showGrid_toggle.transform);
	            if (_editPOV_toggles != null) {
	                for (int i = 0; i < _editPOV_toggles.Count; i++) {
	                    var pov = _editPOV_toggles[i];
	                    if (pov != null)
	                        SpzUiThemeOps.RestoreBoundChromeUnder(pov.transform);
	                }
	            }
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if (_showGrid_toggle != null) {
	            Color normal = _showGrid_toggle.isOn
	                ? Color.Lerp(t.tabActive, t.accent, 0.45f)
	                : t.controlBg;
	            // Ensure before fill — POV/grid prefab faces can be null after layout remaps (gen path).
	            SpzUiThemeOps.EnsureSelectableHitFace(_showGrid_toggle);
	            SpzUiThemeOps.ApplyBoundChromeSelectable(_showGrid_toggle, normal, t.accent);
	            if (_showGrid_toggle.graphic is Image gTick && gTick != _showGrid_toggle.targetGraphic)
	                SpzUiThemeOps.HideAuthoredGraphicForTheme(gTick);
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(_showGrid_toggle);
	        }
	        if (_editPOV_toggles == null) return;
	        for (int i = 0; i < _editPOV_toggles.Count; i++) {
	            var pov = _editPOV_toggles[i];
	            if (pov == null) continue;
	            Color normal = pov.isOn
	                ? Color.Lerp(t.controlBg, t.accent, 0.14f)
	                : t.controlBg;
	            SpzUiThemeOps.EnsureSelectableHitFace(pov);
	            SpzUiThemeOps.ApplyBoundChromeSelectable(pov, normal, t.accent);
	            if (pov.graphic is Image tick && tick != pov.targetGraphic)
	                SpzUiThemeOps.HideAuthoredGraphicForTheme(tick);
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(pov);
	        }
	    }

	    /// <summary>Themes Multiview ribbon chrome — not POV edit semantics.</summary>
	    void ApplyMultiviewChromeThemeTokens() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(transform);
	            if (_BlendCams_button != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_BlendCams_button.transform);
	            if (_showGrid_toggle != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_showGrid_toggle.transform);
	            if (_numCameras_slider != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_numCameras_slider.transform);
	            if (_sortPins_Button != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_sortPins_Button.transform);
	            if (_editPOV_toggles != null) {
	                foreach (var pov in _editPOV_toggles) {
	                    if (pov != null)
	                        SpzUiThemeOps.RestoreBoundChromeUnder(pov.transform);
	                }
	            }
	            SpzUiThemeOps.RefreshScaledLayoutGroupsUnder(transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        var rootImg = GetComponent<Image>();
	        if (rootImg != null)
	            SpzUiThemeOps.ApplyBoundChromeGraphic(rootImg, t.panelBg);
	        if (_BlendCams_button != null) {
	            // Ensure face before Compact — Compact clears label raycasts (gen Blend Cams hit path).
	            SpzUiThemeOps.EnsureSelectableHitFace(_BlendCams_button);
	            if (SpzUiThemeOps.IsAuthoredIconFace(_BlendCams_button.targetGraphic)) {
	                if (_BlendCams_button.targetGraphic is Image blendFace)
	                    SpzUiThemeOps.ApplyBoundChromeIconTint(blendFace, t.iconTint);
	            } else {
	                SpzUiThemeOps.ApplyBoundChromeSelectable(_BlendCams_button, t.controlBg, t.accent);
	            }
	            var label = _BlendCams_button.GetComponentInChildren<TextMeshProUGUI>(true);
	            if (label != null)
	                SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(label, t.textPrimary, 11f);
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(_BlendCams_button);
	        }
	        // Ensure GRID/POV faces BEFORE label TMP — StripLabel/Tmp clear label raycasts under Nomad;
	        // if Refresh ran after and face was null, POV digits / Grid stayed dead (gen path).
	        RefreshPovAndGridChromeSelection();
	        if (_showGrid_toggle != null) {
	            var gLabel = _showGrid_toggle.GetComponentInChildren<TextMeshProUGUI>(true);
	            if (gLabel != null)
	                SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(gLabel, t.textPrimary, 11f);
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(_showGrid_toggle);
	        }
	        if (_numCams_numberText != null) {
	            SpzUiThemeOps.ApplyBoundChromeDialValueTmp(_numCams_numberText, t.textPrimary, 14f);
	            _numCams_numberText.raycastTarget = false;
	        }
	        // Num-cams SliderUI_Snapping owns ApplyNomadSliderChrome via ThemeChanged —
	        // dual Ribbon apply fought leave Restore and could leave sticky Nomad thumb chrome.
	        if (_editPOV_toggles != null) {
	            foreach (var pov in _editPOV_toggles) {
	                if (pov == null) continue;
	                var povLabel = pov.GetComponentInChildren<TextMeshProUGUI>(true);
	                if (povLabel != null)
	                    SpzUiThemeOps.ApplyBoundChromeCompactToolLabelTmp(povLabel, t.textPrimary, 11f);
	                SpzUiThemeOps.ClearNonFaceRaycastsForTheme(pov);
	            }
	        }
	        if (_sortPins_Button != null) {
	            var sortBtn = _sortPins_Button.GetComponent<Button>();
	            if (sortBtn != null) {
	                SpzUiThemeOps.EnsureSelectableHitFace(sortBtn);
	                SpzUiThemeOps.ApplyBoundChromeSelectable(sortBtn, t.controlBg, t.accent);
	            }
	            foreach (var tmp in _sortPins_Button.GetComponentsInChildren<TextMeshProUGUI>(true))
	                SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, 11f);
	            if (sortBtn != null)
	                SpzUiThemeOps.ClearNonFaceRaycastsForTheme(sortBtn);
	        }
	        foreach (var lg in GetComponentsInChildren<LayoutGroup>(true))
	            SpzUiThemeOps.ApplyScaledLayoutGroup(lg);
	    }

	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyMultiviewChromeThemeTokens;
	        if (_editPOV_toggles != null) {
	            for (int i = 0; i < _editPOV_toggles.Count; i++) {
	                var pov = _editPOV_toggles[i];
	                if (pov != null)
	                    pov.onValueChanged.RemoveListener(OnPovOrGridChromeChanged);
	            }
	        }
	        if (_showGrid_toggle != null)
	            _showGrid_toggle.onValueChanged.RemoveListener(OnPovOrGridChromeChanged);
	        UserCameras_MGR._Act_OnRestoreCameraPlacements -= OnCameraPlacements_Restored;
	        UserCameras_MGR._Act_OnTogledViewCamera -= OnViewCamera_Toggled;
	        Settings_MGR._Act_verticalRibbonsSwapped -= OnSettings_ToolRibbonSwapped;
	        WorkflowRibbon_UI._Act_OnModeChanged -= OnWorkflowMode_Changed;
	        GenData2D_Archive.OnWillDispose_GenerationData -= OnWillDispose_GenerationData;
	        GenData2D_Archive.OnWillGenerate -= On_SD_willGenerateArt;
	        if (_sortPins_Button != null)
	            _sortPins_Button.onClick -= OnOrderPins_Button;

	        if (EarlyUpdate_callbacks_MGR.instance != null){
	            EarlyUpdate_callbacks_MGR.instance.onEarlyUpdate3 -= EarlyUpdate;
	        }
	        if (ReferenceEquals(instance, this))
	            instance = null;
	    }


	    void Init_NumCams_Slider(){
	        if (_numCameras_slider == null) return;
	        _numCameras_slider.onValueChanged.AddListener( OnSlider_NumCameras );
	    }

    
	    // User toggled a setting to change the arrangement of the UI panels.
	    // We need to adjust the slide-outs, so that they still make sense:
	    void OnSettings_ToolRibbonSwapped(bool isSwapped){
       
	    }
	#endregion

	}
}//end namespace
