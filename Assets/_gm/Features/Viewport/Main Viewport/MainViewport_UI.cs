using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using System;


namespace spz {

	public class MainViewport_UI : MonoBehaviour{
	    public static MainViewport_UI instance { get; private set; } = null;

	    [SerializeField] RectTransform _container_rectTransf;

	    public RectTransform mainViewportRect =>_viewportRect;
	    [SerializeField] RectTransform _viewportRect;
	    [Space(10)]
	    [SerializeField] RectTransform _viewport_holder_rect;
	    [SerializeField] RectTransform _viewportWithRibbons_rect;
	    [SerializeField] RectTransform _viewport_LeftVerticalRibbon_rect;
	    [SerializeField] RectTransform _viewport_RightVerticalRibbon_rect;
	    /// <summary>Inner viewport left strip (e.g. Gen Art column). Hidden with <see cref="ViewportFullViewOnScreen_Driver"/> full view.</summary>
	    public RectTransform innerLeftRibbonRect => _viewport_LeftVerticalRibbon_rect;
	    /// <summary>Inner viewport right strip (e.g. workflow ribbon). Hidden with <see cref="ViewportFullViewOnScreen_Driver"/> full view.</summary>
	    public RectTransform innerRightRibbonRect => _viewport_RightVerticalRibbon_rect;
	    public RectTransform innerViewportRect =>
		    InnerViewport_SizeReference.instance != null ? InnerViewport_SizeReference.instance.rectTransf : null;

	    [SerializeField] GameObject _depthCamera_PreviewRect;
	    [SerializeField] GameObject _contentCamera_PreviewRect;
	    [SerializeField] RawImage _mainCamera_rawImg;
	    [SerializeField] RawImage_with_aspect _depthCamera_rawImg;
	    [SerializeField] RawImage_with_aspect _contentCamera_rawImg;
	    [Space]
	    [SerializeField] Viewport_ContextMenu_MGR_UI _viewportContextMenu_mgr;
	    [SerializeField, Tooltip("Unity Editor only: when enabled, logs (throttled) if add-on modal is open but viewport raycast still reports hover.")]
	    bool _logAddonModalViewportDisagreementsInEditor;
	    float _nextAddonModalHoverDiagUnscaledTime = -999f;

	    Vector2 _viewport_initial_offset_min;
	    Vector2 _viewport_initial_offset_max;

	    //calculated at the start of each frame, our Update() is earliest in execution order
	    public Vector2 cursorMainViewportPos01 { get; private set; }
	    public Vector2 cursorInnerViewportPos01 { get; private set; }//fitted inside main viewport & is usually smaller.

	    /// <summary>Maps a point in inner-viewport 01 (where the view RT is drawn) to normalized coords in <see cref="mainViewportRect"/> for UI anchors.</summary>
	    static Vector2 SafePointToNormalized(Rect rect, Vector2 localPoint) {
		    if (Mathf.Abs(rect.width) < 1e-4f || Mathf.Abs(rect.height) < 1e-4f)
			    return new Vector2(0.5f, 0.5f);
		    return Rect.PointToNormalized(rect, localPoint);
	    }

	    public Vector2 InnerViewport01ToMainViewport01 (Vector2 inner01){
	        if (innerViewportRect == null || _viewportRect == null) return inner01;
	        Vector2 pInInnerLocal = Rect.NormalizedToPoint(innerViewportRect.rect, inner01);
	        Vector3 world = innerViewportRect.TransformPoint(new Vector3(pInInnerLocal.x, pInInnerLocal.y, 0f));
	        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, world);
	        RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewportRect, screen, null, out Vector2 localMain);
	        return Rect.PointToNormalized(_viewportRect.rect, localMain);
	    }

	    public bool isCursorHoveringMe(){
	        //those ones are on different canvas than this Viewport, so it's important to manually check if they are on:
	        if(CheckForUpdates_MGR.instance != null && CheckForUpdates_MGR.instance.isShowing){ return false; }
	        if(WelcomeScreenCMD_MGR._isShowing){ return false; }
	        if(WelcomeScreenNovices_MGR.instance != null && WelcomeScreenNovices_MGR.instance._isShowing){ return false; }
	        if(LoadIntroScreen_Panel_UI.isShowing){ return false; }
	        if(_viewportContextMenu_mgr != null && _viewportContextMenu_mgr.isShowing){ return false; }
	        // Dock lives on a DontSave overlay canvas. RaycastAll can miss it; card rect only (not fullscreen). Spec R1.8.
	        if(DownloadManager2Dock_UI.IsPointerOverLiveCard()){ return false; }
	        // No AddonManager_UI.IsModalOpen gate (matches OLD_TEST_REPO): raycast order already reflects modal overlay; a blunt false could stall pin/MMB pan.
	        if (MainViewport_UI_EventListener.instance == null){ return false; }
	        bool over = MainViewport_UI_EventListener.instance.TryRaycastTowardsSelf();
	        DiagnoseAddonModalViewportRaycast(over);
	        return over;
	    }

	    void DiagnoseAddonModalViewportRaycast(bool overViewport){
#if UNITY_EDITOR
	        if (!_logAddonModalViewportDisagreementsInEditor){ return; }
	        if (!AddonManager_UI.IsModalOpen || !overViewport){ return; }
	        if (Time.unscaledTime < _nextAddonModalHoverDiagUnscaledTime){ return; }
	        _nextAddonModalHoverDiagUnscaledTime = Time.unscaledTime + 2f;
	        Debug.LogWarning(
	            "[MainViewport_UI] AddonManager_UI.IsModalOpen is true but TryRaycastTowardsSelf() is still true — input may leak under the add-on overlay or canvas sort/blocker needs review (see AddonManager_UI blocker + MainViewport_RaycastBlocker).");
#endif
	    }


	    //Returns true even if cursor hovers a header, or some panel. As long as cursor is inside my horizontal span.
	    public bool IsCursorInside_my_width(){
	        if(CheckForUpdates_MGR.instance != null && CheckForUpdates_MGR.instance.isShowing){ return false; }
	        if(WelcomeScreenCMD_MGR._isShowing){ return false; }
	        if(WelcomeScreenNovices_MGR.instance != null && WelcomeScreenNovices_MGR.instance._isShowing){ return false; }
	        if(LoadIntroScreen_Panel_UI.isShowing){ return false; }
	        if (MainViewport_UI_EventListener.instance == null){ return false; }
	        return MainViewport_UI_EventListener.instance.IsCursorIn_my_width();
	    }

	    public enum Showing{  UsualView, Depth, Reserved_A, Reserved_B, Reserved_C, }
	    public Showing showing { get; private set; } = Showing.UsualView;
    
	    public static Action<Showing,Showing> Act_OnChanged_ShowingMode { get; set; } = null; //previous, current (what's showing now)
    

	    void Change_Showing( Showing whatToShow ){
	        Showing prev = this.showing;
	        this.showing = whatToShow;
	        Act_OnChanged_ShowingMode?.Invoke(prev,whatToShow);
	    }


	    public void ToggleShowDepth(bool isEnable){
	        hideAll_PreviewPanels();
	        if(showing != Showing.Depth && isEnable){
	            Change_Showing(Showing.Depth);
	            _depthCamera_PreviewRect.SetActive(true);
	        }
	        else if(showing == Showing.Depth && !isEnable){
	            Change_Showing(Showing.UsualView);
	        }
	    }


	    void hideAll_PreviewPanels(){
	        _depthCamera_PreviewRect.SetActive(false);
	        _contentCamera_PreviewRect.SetActive(false);
	    }



	    //invoked every frame. Checks if we quickly right-clicked
	    void OpenContextMenuMaybe(){
	        if (KeyMousePenInput.isKey_alt_pressed() || KeyMousePenInput.isKey_Shift_pressed()){ return; }
        
	        //now see if ctrl is held down and the user pressed down RMB this frame:
	        if(!KeyMousePenInput.isKey_CtrlOrCommand_pressed()){ return;}
	        if(!KeyMousePenInput.isRMBpressedThisFrame()){ return;}
	        //show context menu, if can:
	        if(_viewportContextMenu_mgr == null || _viewportContextMenu_mgr.isShowing){ return; }
	        _viewportContextMenu_mgr.Show();
	    }


	    void OnEarlyUpdate(){
	        var sk = Global_Skeleton_UI.instance;
	        if (sk == null) {
		        return;
	        }
	        // ensure our recttransform has the same placement as defined by the ui-skeleton:
	        // Skeleton main cell is authoritative. Do not Place_onto_MainViewport_between_ribbons:
	        // that copies mainViewportRect onto its ancestor (circular) and sticks ~1k square in FULL SRN.
	        sk.Place_onto_MainViewport(_container_rectTransf);
	        // Overlay width can settle after the toggle's ForceLayoutRefresh; only nudge the
	        // right-edge ribbon's anchoredPosition (do not rewrite holder offsets every frame).
	        ApplyOpenRightInnerRibbonInset();

	        //refresh our cursor pos, so that others can query (reuse) our cursor pos during their Update()
	        if (Application.isFocused){//only if focused, else bothers people who work in other windows.
	            Vector2 cursorScreenPixelPos = KeyMousePenInput.cursorScreenPos();
        
	            if (_viewportRect == null) return;
	            RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewportRect, cursorScreenPixelPos, null, out Vector2 localPoint);
	            cursorMainViewportPos01 = SafePointToNormalized(_viewportRect.rect, localPoint);

	            var inner = innerViewportRect;
	            if (inner == null) return;
	            RectTransformUtility.ScreenPointToLocalPointInRectangle(inner, cursorScreenPixelPos, null, out localPoint);
	            cursorInnerViewportPos01 = SafePointToNormalized(inner.rect, localPoint);
	        }
	    }


	    void Update(){
	        OpenContextMenuMaybe();

	        //don't move/animate, it's too distracting:
	        //  
	        //  bool ui_ribbonsSwapped = Settings_MGR.instance.get_viewport_isSwapVerticalRibbons();
	        //  
	        //  DimensionMode currMode = DimensionMode_MGR.instance._dimensionMode;
	        //  
	        //  switch (currMode){
	        //      case DimensionMode.dim_3d:
	        //          if (ui_ribbonsSwapped){
	        //              _viewport_holder_rect.offsetMin = Vector2.MoveTowards(_viewport_holder_rect.offsetMin, 
	        //                                                                    Vector2.zero,  Time.deltaTime*300);
	        //          }
	        //          else { 
	        //              _viewport_holder_rect.offsetMax = Vector2.MoveTowards(_viewport_holder_rect.offsetMax, 
	        //                                                                    Vector2.zero,  Time.deltaTime*300);
	        //          }
	        //          break;
	        //      case DimensionMode.dim_uv:
	        //      case DimensionMode.dim_sd:
	        //      default:
	        //          if (ui_ribbonsSwapped) {
	        //              _viewport_holder_rect.offsetMin = Vector2.MoveTowards(_viewport_holder_rect.offsetMin, 
	        //                                                                    _viewport_initial_offset_min,  Time.deltaTime*300);
	        //          }else{
	        //              _viewport_holder_rect.offsetMax = Vector2.MoveTowards(_viewport_holder_rect.offsetMax, 
	        //                                                                    _viewport_initial_offset_max,  Time.deltaTime*300);
	        //          }
	        //          break;
	        //  }
	    }


	    void LateUpdate(){
	        if(UserCameras_MGR.instance == null){ return; }

	        UserCameras_MGR_CamTextures ct =  UserCameras_MGR.instance.camTextures;
	        if (ct == null) {
	            ShowOrderOfProjections_maybe();
	            return;
	        }

	        //keep updating, because render texture might be destroyed and new one allocated, during resizing, etc.
	        if (_mainCamera_rawImg != null)
	            _mainCamera_rawImg.texture =  ct._viewCam_RT_ref;
	        _depthCamera_rawImg?.ShowTexture_dontOwn( ct._SD_depthCam_RT_R32_contrast, 0, isGenerated:false,  CameraTexType.DepthUserCamera);
	        _contentCamera_rawImg?.ShowTexture_dontOwn( ct._contentCam_RT_ref, 0, isGenerated:false,  CameraTexType.ContentUserCam);
	        ShowOrderOfProjections_maybe();
	    }


	    void ShowOrderOfProjections_maybe(){
	        ProjectorCameras_MGR projs = ProjectorCameras_MGR.instance;
	        if(projs ==null){ return; } //scenes are probably still loading
	        if (Keyboard.current == null){ return; }

	        bool key_held =  Keyboard.current.rKey.isPressed;
	        bool key_down =  Keyboard.current.rKey.wasPressedThisFrame;
	        bool hovering =  isCursorHoveringMe() && KeyMousePenInput.isSomeInputFieldActive()==false;

	        if (!hovering || !key_held){
	            projs._showOrderOfProjections = false;
	            return;
	        }
	        projs._showOrderOfProjections = true;
	        //user wants to erase the mask. Exit the inpaint for comfort, to avoid user frustration:
	        if (key_down){ 
	            WorkflowRibbon_UI.instance?.Set_CurrentMode( WorkflowRibbon_CurrMode.ProjectionsMasking, playAttentionAnim:true);
	        }
	    }


	    void OnSettings_ViewportInCenter(bool keepInCenter){
	        if (keepInCenter){
	            _viewportWithRibbons_rect.SetSiblingIndex(1);
	        }else{
	            _viewportWithRibbons_rect.SetAsLastSibling();
	        }
	    }


	    void OnSettings_VerticalRibbonsSwapped(bool isSwapped){
	        RectTransform leftRect  = _viewport_LeftVerticalRibbon_rect;
	        RectTransform rightRect = _viewport_RightVerticalRibbon_rect;
	        if (leftRect == null || rightRect == null) {
		        return;
	        }
	        if (isSwapped){
	            leftRect.anchorMin = new Vector2(1, 0);
	            leftRect.anchorMax = new Vector2(1, 1);
	            leftRect.pivot     = new Vector2(1, 0.5f);
	            leftRect.anchoredPosition = Vector2.zero;

	            rightRect.anchorMin = new Vector2(0, 0);
	            rightRect.anchorMax = new Vector2(0, 1);
	            rightRect.pivot     = new Vector2(0, 0.5f);
	            rightRect.anchoredPosition = Vector2.zero;

	            _viewport_holder_rect.offsetMin = new Vector2(rightRect.sizeDelta.x, 0);
	            _viewport_holder_rect.offsetMax = new Vector2(-leftRect.sizeDelta.x, 0);
	            ApplyOpenRightInnerRibbonInset();
	            return;
	        }//else not swapped:

	        rightRect.anchorMin = new Vector2(1, 0);
	        rightRect.anchorMax = new Vector2(1, 1);
	        rightRect.pivot     = new Vector2(1, 0.5f);
	        rightRect.anchoredPosition = Vector2.zero;

	        leftRect.anchorMin = new Vector2(0, 0);
	        leftRect.anchorMax = new Vector2(0, 1);
	        leftRect.pivot     = new Vector2(0, 0.5f);
	        leftRect.anchoredPosition = Vector2.zero;

	        _viewport_initial_offset_min = _viewport_holder_rect.offsetMin = new Vector2(leftRect.sizeDelta.x, 0);
	        _viewport_initial_offset_max = _viewport_holder_rect.offsetMax = new Vector2(-rightRect.sizeDelta.x, 0);
	        ApplyOpenRightInnerRibbonInset();
	    }

	    /// <summary>
	    /// Breathing room between a collapsed side panel's screen edge and the inner vertical ribbon
	    /// (full view / FULL SRN). Same px on left and right. The pad stays; the viewport holder
	    /// extends under it so the gap is the 3D view, not a leftover strip of the hidden column.
	    /// </summary>
	    const float ScreenEdgeRibbonPadPx = 12f;

	    /// <summary>
	    /// Horizontal space the inner ribbon that sits on the screen's right edge occupies in full view
	    /// (its width plus the screen-edge pad). Corner launchers (Settings gear, thank-you, help) shift
	    /// left by this so the ribbon does not occlude them. 0 when the ribbon rects are not wired.
	    /// </summary>
	    public float GetFullViewRightRibbonFootprintPx() {
		    RectTransform leftRect = _viewport_LeftVerticalRibbon_rect;
		    RectTransform rightRect = _viewport_RightVerticalRibbon_rect;
		    if (leftRect == null || rightRect == null) {
			    return 0f;
		    }
		    bool swapped = Settings_MGR.instance != null && Settings_MGR.instance.get_viewport_isSwapVerticalRibbons();
		    RectTransform edgeRibbon = swapped ? leftRect : rightRect;
		    return edgeRibbon.sizeDelta.x + ScreenEdgeRibbonPadPx;
	    }

	    /// <summary>
	    /// OPEN RIGHT overlay: shift the inner ribbon that sits on the right edge left by the overlay
	    /// width (do not grow the holder to the overlay edge — leftover aspect / view RT stay the slot).
	    /// Collapsed side panels (FULL SRN, and the left column during overlay): pad that screen-edge
	    /// ribbon in, and extend the holder under the pad so it is viewport background.
	    /// </summary>
	    void ApplyOpenRightInnerRibbonInset() {
		    RectTransform leftRect = _viewport_LeftVerticalRibbon_rect;
		    RectTransform rightRect = _viewport_RightVerticalRibbon_rect;
		    if (leftRect == null || rightRect == null) {
			    return;
		    }
		    float rightInset = 0f;
		    float leftInset = 0f;
		    bool overlayDock = ViewportFullViewOnScreen_Driver.IsRightDockOverlay;
		    bool extendHolderRight = false;
		    bool extendHolderLeft = false;
		    var sk = Global_Skeleton_UI.instance;
		    bool leftVisible = true;
		    bool rightVisible = true;
		    bool haveVis = sk != null && sk.TryGetSidePanelVisibility(out leftVisible, out rightVisible);
		    if (sk != null && overlayDock)
			    rightInset = sk.GetRightDockOverlayWidth();
		    // Right panel collapsed (not overlay): pad the edge ribbon in from the screen edge.
		    // Overlay mode keeps its own inset so the axis gizmo still lines up with the overlay edge.
		    else if (haveVis && !rightVisible) {
			    rightInset = ScreenEdgeRibbonPadPx;
			    extendHolderRight = true;
		    }
		    if (haveVis && !leftVisible) {
			    leftInset = ScreenEdgeRibbonPadPx;
			    extendHolderLeft = true;
		    }
		    bool swapped = Settings_MGR.instance != null && Settings_MGR.instance.get_viewport_isSwapVerticalRibbons();
		    RectTransform visualRight = swapped ? leftRect : rightRect;
		    RectTransform visualLeft = swapped ? rightRect : leftRect;
		    Vector2 wantRight = new Vector2(-rightInset, 0f);
		    Vector2 wantLeft = new Vector2(leftInset, 0f);
		    if ((visualRight.anchoredPosition - wantRight).sqrMagnitude > 0.01f)
			    visualRight.anchoredPosition = wantRight;
		    if ((visualLeft.anchoredPosition - wantLeft).sqrMagnitude > 0.01f)
			    visualLeft.anchoredPosition = wantLeft;

		    if (_viewport_holder_rect == null) {
			    return;
		    }
		    // Always write (change-guarded): leaving FULL SRN must put the holder back between
		    // ribbons even if ForceLayoutRefresh has not run yet. Overlay never sets extendRight,
		    // so the paint column's leftover slot stays -rightW.
		    float leftW = swapped ? rightRect.sizeDelta.x : leftRect.sizeDelta.x;
		    float rightW = swapped ? leftRect.sizeDelta.x : rightRect.sizeDelta.x;
		    Vector2 wantMin = new Vector2(extendHolderLeft ? 0f : leftW, 0f);
		    Vector2 wantMax = new Vector2(extendHolderRight ? 0f : -rightW, 0f);
		    if ((_viewport_holder_rect.offsetMin - wantMin).sqrMagnitude > 0.01f)
			    _viewport_holder_rect.offsetMin = wantMin;
		    if ((_viewport_holder_rect.offsetMax - wantMax).sqrMagnitude > 0.01f)
			    _viewport_holder_rect.offsetMax = wantMax;
	    }

	    /// <summary>
	    /// Re-run viewport-in-center and left/right inner vertical ribbon anchoring after the skeleton side columns
	    /// change size (e.g. OPEN RIGHT from full view) so Gen Art / workflow strips stay on the correct edges.
	    /// </summary>
	    public void ReapplyInnerRibbonLayoutFromSettings() {
		    if (Settings_MGR.instance == null) {
			    return;
		    }
		    OnSettings_ViewportInCenter(Settings_MGR.instance.get_viewport_in_center());
		    OnSettings_VerticalRibbonsSwapped(Settings_MGR.instance.get_viewport_isSwapVerticalRibbons());
	    }


	#region init
	    void Awake(){
	        if(instance != null){  DestroyImmediate(this.gameObject); return; }
	        instance = this;
	        Settings_MGR._Act_viewportInCenterChanged += OnSettings_ViewportInCenter;
	        Settings_MGR._Act_verticalRibbonsSwapped += OnSettings_VerticalRibbonsSwapped;
	        _viewport_initial_offset_min = _viewport_holder_rect.offsetMin;
	        _viewport_initial_offset_max = _viewport_holder_rect.offsetMax;
	    }

	    void Start(){
	        if (EarlyUpdate_callbacks_MGR.instance != null)
		        EarlyUpdate_callbacks_MGR.instance.onEarlyUpdate2 += OnEarlyUpdate;
	        if (Settings_MGR.instance != null)
		        ReapplyInnerRibbonLayoutFromSettings();
	    }

	    void OnDestroy(){
	        Settings_MGR._Act_viewportInCenterChanged -= OnSettings_ViewportInCenter;
	        Settings_MGR._Act_verticalRibbonsSwapped -= OnSettings_VerticalRibbonsSwapped;
	        if (instance == this) instance = null;
	        if (EarlyUpdate_callbacks_MGR.instance != null){
	            EarlyUpdate_callbacks_MGR.instance.onEarlyUpdate2 -= OnEarlyUpdate;
	        }
	    }
	#endregion
	}
}//end namespace
