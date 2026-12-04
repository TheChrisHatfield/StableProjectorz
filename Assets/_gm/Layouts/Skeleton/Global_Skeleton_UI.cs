using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	//different UI sections (located in other scenes) can copy our rect transform values, to position themselves.
	public class Global_Skeleton_UI : MonoBehaviour{
	    public static Global_Skeleton_UI instance { get; private set; } = null;

	    [SerializeField] RectTransform _leftColumn_rTransf;
	    [SerializeField] RectTransform _mainViewport_rTransf;
	    [SerializeField] RectTransform _rightColumn_rTransf;

	    struct SideWidthSnapshot {
		    public float minWidth;
		    public float preferredWidth;
		    public float flexibleWidth;
	    }

	    SideWidthSnapshot _sceneLeftWidths;
	    SideWidthSnapshot _sceneRightWidths;
	    bool _capturedSceneWidths;
	    bool _leftPanelCollapsed;
	    bool _rightPanelCollapsed;

	    /// <summary>Same readiness as <see cref="SetSidePanelVisibility"/> (columns + <see cref="LayoutElement"/> + width snapshot).</summary>
	    public bool TryGetSidePanelVisibility(out bool leftVisible, out bool rightVisible) {
		    leftVisible = !_leftPanelCollapsed;
		    rightVisible = !_rightPanelCollapsed;
		    if (_leftColumn_rTransf == null || _rightColumn_rTransf == null) {
			    return false;
		    }
		    if (_leftColumn_rTransf.GetComponent<LayoutElement>() == null ||
		        _rightColumn_rTransf.GetComponent<LayoutElement>() == null) {
			    return false;
		    }
		    EnsureSceneWidthsCaptured();
		    return _capturedSceneWidths;
	    }

	    /// <summary>
	    /// Collapse side columns by zeroing horizontal <see cref="LayoutElement"/> widths on the skeleton
	    /// (tracked placeholders under the main horizontal layout). Restores scene widths from Awake snapshot.
	    /// </summary>
	    public bool SetSidePanelVisibility(bool leftVisible, bool rightVisible) {
		    if (_leftColumn_rTransf == null || _rightColumn_rTransf == null) {
			    return false;
		    }
		    EnsureSceneWidthsCaptured();
		    var leL = _leftColumn_rTransf.GetComponent<LayoutElement>();
		    var leR = _rightColumn_rTransf.GetComponent<LayoutElement>();
		    if (leL == null || leR == null) {
			    return false;
		    }
		    if (!_capturedSceneWidths) {
			    return false;
		    }

		    ApplySideWidth(leL, leftVisible, _sceneLeftWidths);
		    ApplySideWidth(leR, rightVisible, _sceneRightWidths);
		    _leftPanelCollapsed = !leftVisible;
		    _rightPanelCollapsed = !rightVisible;

		    var row = _leftColumn_rTransf.parent as RectTransform;
		    if (row != null) {
			    LayoutRebuilder.ForceRebuildLayoutImmediate(row);
		    }
		    return true;
	    }

	    /// <summary>After side panel width changes, run a second layout pass on the skeleton row, main viewport, and root canvas.
	    /// Improves responsive sizing when toggling (e.g. open right from fullscreen) so the paint column gets correct width/height.</summary>
	    public void ForceLayoutRefreshAfterPanelResize() {
		    if (_leftColumn_rTransf != null) {
			    var row = _leftColumn_rTransf.parent as RectTransform;
			    if (row != null) {
				    LayoutRebuilder.ForceRebuildLayoutImmediate(row);
			    }
		    }
		    if (_mainViewport_rTransf != null) {
			    LayoutRebuilder.ForceRebuildLayoutImmediate(_mainViewport_rTransf);
		    }
		    Canvas.ForceUpdateCanvases();
		    if (MainViewport_UI.instance != null) {
			    MainViewport_UI.instance?.ReapplyInnerRibbonLayoutFromSettings();
		    }
	    }

	    void EnsureSceneWidthsCaptured() {
		    if (_capturedSceneWidths) {
			    return;
		    }
		    CaptureSceneWidths();
	    }

	    void CaptureSceneWidths() {
		    if (_leftColumn_rTransf == null || _rightColumn_rTransf == null) {
			    return;
		    }
		    var leL = _leftColumn_rTransf.GetComponent<LayoutElement>();
		    var leR = _rightColumn_rTransf.GetComponent<LayoutElement>();
		    if (leL == null || leR == null) {
			    return;
		    }
		    _sceneLeftWidths = new SideWidthSnapshot {
			    minWidth = leL.minWidth,
			    preferredWidth = leL.preferredWidth,
			    flexibleWidth = leL.flexibleWidth,
		    };
		    _sceneRightWidths = new SideWidthSnapshot {
			    minWidth = leR.minWidth,
			    preferredWidth = leR.preferredWidth,
			    flexibleWidth = leR.flexibleWidth,
		    };
		    _capturedSceneWidths = true;
	    }

	    static void ApplySideWidth(LayoutElement le, bool visible, SideWidthSnapshot scene) {
		    if (visible) {
			    le.minWidth = scene.minWidth;
			    le.preferredWidth = scene.preferredWidth;
			    le.flexibleWidth = scene.flexibleWidth;
		    }
		    else {
			    le.minWidth = 0f;
			    le.preferredWidth = 0f;
			    le.flexibleWidth = 0f;
		    }
	    }

	    public void Place_onto_LeftColumn(RectTransform place_me){
	        if (place_me == null || _leftColumn_rTransf == null){ return; }
	        place_me.CopyValsFrom(_leftColumn_rTransf);
	    }
	    public void Place_onto_MainViewport(RectTransform place_me){
	        if (place_me == null || _mainViewport_rTransf == null){ return; }
	        place_me.CopyValsFrom(_mainViewport_rTransf);
	    }

	    public void Place_onto_MainViewport_between_ribbons(RectTransform place_me){
	        if(place_me == null || MainViewport_UI.instance == null){ return; }
	        var mainVp = MainViewport_UI.instance.mainViewportRect;
	        if (mainVp == null){ return; }

	        // Cache original state
	        Transform originalParent = place_me.parent;
	        int originalSiblingIndex = place_me.GetSiblingIndex();

	        // 1. Temporarily parent to the target to inherit its coordinate space
	        // false = reset local position/rotation/scale to match target immediately
	        place_me.SetParent(mainVp, false);

	        // 2. Force stretch to corners (fill the target completely)
	        place_me.anchorMin = Vector2.zero;
	        place_me.anchorMax = Vector2.one;
	        place_me.offsetMin = Vector2.zero;
	        place_me.offsetMax = Vector2.zero;

	        // 3. Return to original parent
	        // true = Unity will recalculate anchors/offsets to maintain the visual position we just set
	        place_me.SetParent(originalParent, true);
	        place_me.SetSiblingIndex(originalSiblingIndex);
	    }

	    public void Place_onto_RightColumn(RectTransform place_me){
	        if (place_me == null || _rightColumn_rTransf == null){ return; }
	        if (ViewportFullViewOnScreen_Driver.IsRightDockOverlay) {
		        PlaceRightColumnOverlay(place_me);
		        return;
	        }
	        place_me.CopyValsFrom(_rightColumn_rTransf);
	    }

	    /// <summary>
	    /// Width of the OPEN RIGHT overlay strip (Awake snapshot, 400px floor). 0 when overlay is off.
	    /// Inner-viewport right ribbon uses this to sit on the overlay's inner edge, not the screen edge.
	    /// </summary>
	    public float GetRightDockOverlayWidth() {
		    if (!ViewportFullViewOnScreen_Driver.IsRightDockOverlay) {
			    return 0f;
		    }
		    EnsureSceneWidthsCaptured();
		    float w = Mathf.Max(_sceneRightWidths.preferredWidth, _sceneRightWidths.minWidth);
		    return w < 64f ? 400f : w;
	    }

	    /// <summary>
	    /// World-space inner (left) edge of the OPEN RIGHT overlay strip at the skeleton row's top.
	    /// False when overlay is off or the row is missing. Viewport chrome (inner ribbons, axis gizmo)
	    /// uses this so widgets stay on the leftover 3D picture, not under the paint column.
	    /// </summary>
	    public bool TryGetRightDockOverlayInnerEdgeWorld(out Vector3 world) {
		    world = Vector3.zero;
		    if (!ViewportFullViewOnScreen_Driver.IsRightDockOverlay) {
			    return false;
		    }
		    var row = _leftColumn_rTransf != null ? _leftColumn_rTransf.parent as RectTransform : null;
		    if (row == null) {
			    return false;
		    }
		    float w = GetRightDockOverlayWidth();
		    if (w < 1f) {
			    return false;
		    }
		    Rect rowRect = row.rect;
		    world = row.TransformPoint(new Vector3(rowRect.xMax - w, rowRect.yMax, 0f));
		    return true;
	    }

	    /// <summary>
	    /// OPEN RIGHT overlay: skeleton right width stays 0 (fullscreen main cell). Pin the paint column
	    /// to the right edge of the skeleton row using the Awake snapshot width.
	    /// </summary>
	    void PlaceRightColumnOverlay(RectTransform place_me) {
		    var row = _leftColumn_rTransf != null ? _leftColumn_rTransf.parent as RectTransform : null;
		    if (row == null) {
			    place_me.CopyValsFrom(_rightColumn_rTransf);
			    return;
		    }
		    float w = GetRightDockOverlayWidth();
		    if (w < 1f) {
			    w = 400f;
		    }
		    Rect rowRect = row.rect;
		    Vector3 wantBL = row.TransformPoint(new Vector3(rowRect.xMax - w, rowRect.yMin, 0f));
		    Vector3 wantTR = row.TransformPoint(new Vector3(rowRect.xMax, rowRect.yMax, 0f));
		    Vector3[] have = new Vector3[4];
		    place_me.GetWorldCorners(have);
		    // Skip the SetParent dance when the column is already on the overlay strip (resize / first apply only).
		    if ((have[0] - wantBL).sqrMagnitude < 1f && (have[2] - wantTR).sqrMagnitude < 1f) {
			    return;
		    }
		    Transform originalParent = place_me.parent;
		    int originalSiblingIndex = place_me.GetSiblingIndex();
		    place_me.SetParent(row, false);
		    place_me.anchorMin = new Vector2(1f, 0f);
		    place_me.anchorMax = new Vector2(1f, 1f);
		    place_me.pivot = new Vector2(1f, 0.5f);
		    place_me.anchoredPosition = Vector2.zero;
		    place_me.sizeDelta = new Vector2(w, 0f);
		    if (originalParent != null) {
			    place_me.SetParent(originalParent, true);
			    place_me.SetSiblingIndex(originalSiblingIndex);
		    }
	    }


	    void Awake(){
	        if(instance != null){ DestroyImmediate(this); return; }
	        instance = this;
	        CaptureSceneWidths();
	    }
	}
}//end namespace
