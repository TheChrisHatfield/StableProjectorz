using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace spz {

	public class ExportSave_UI_MGR : MonoBehaviour{
	    public static ExportSave_UI_MGR instance { get; private set; } = null;
    
	    [Space(10)]
	    [SerializeField] Button _save_button;
	    [SerializeField] Button _export_finalTex_dilate_button;//with dilation (anti-seam)
	    [SerializeField] Button _export_finalTex_NoDilate_button;//with dilation (anti-seam)
	    [SerializeField] Button _export_views_button; //whatever the camera is observing (view,depth,normals,etc)
	    [SerializeField] Button _export_all_art_icons; //whatever the camera is observing (view,depth,normals,etc)
	    [SerializeField] Button _export_all_artBG_icons; //whatever the camera is observing (view,depth,normals,etc)
	    [SerializeField] Button _export_3d_button;
	    [Space(10)]
	    [SerializeField] Button _save_project_button;
	    [SerializeField] Button _load_project_button;
	    [Space(10)]
	    [SerializeField] SlideOut_Widget_UI _options_slideOut;//contains save,load, export, filtering etc.
	    [SerializeField] List<MouseHoverSensor_UI> _optionSlideOut_hoverAreas;

	    public static Action OnExportFinalTex_Button { get; set; } = null;//with texture-dilation (anti-seam).
	    public static Action OnExportFinalTex_NoDilate_Button { get; set; } = null;//without texture-dilation
	    public static Action OnExportViews_Button { get; set; } = null; //export whatever camera is obsering (view,depth,normals,etc)
	    public static Action OnExportAllArt_Icons_Button { get; set; } = null; 
	    public static Action OnExportAllArtBG_Icons_Button { get; set; } = null;
	    public static Action OnExport3D_Button { get; set; } = null;
	    public static Action OnSaveProject_Button { get; set; } = null;
	    public static Action OnLoadProject_Button { get; set; } = null;
    

	    //when we can expand the options slide-out (save/load, export, etc)
	    void OnOptionsHoverStart( PointerEventData p ) {
	        if (_options_slideOut == null) return;
	        _options_slideOut.Toggle_if_Different(true);
	    }

	    static void WireMenuButton(Button button, Action action) {
	        if (button == null) return;
	        button.onClick.AddListener(() => action?.Invoke());
	    }


	    void Awake(){
	        if (instance != null){ DestroyImmediate(this.gameObject); return; }
	        instance = this;

	        WireMenuButton(_save_button, () => OnExportFinalTex_Button?.Invoke());
	        WireMenuButton(_export_finalTex_dilate_button, () => OnExportFinalTex_Button?.Invoke());
	        WireMenuButton(_export_finalTex_NoDilate_button, () => OnExportFinalTex_NoDilate_Button?.Invoke());
	        WireMenuButton(_export_views_button, () => OnExportViews_Button?.Invoke());
	        WireMenuButton(_export_all_art_icons, () => OnExportAllArt_Icons_Button?.Invoke());
	        WireMenuButton(_export_all_artBG_icons, () => OnExportAllArtBG_Icons_Button?.Invoke());
	        WireMenuButton(_export_3d_button, () => OnExport3D_Button?.Invoke());
	        WireMenuButton(_save_project_button, () => OnSaveProject_Button?.Invoke());
	        WireMenuButton(_load_project_button, () => OnLoadProject_Button?.Invoke());
	        if (_optionSlideOut_hoverAreas != null) {
	            for (int i = 0; i < _optionSlideOut_hoverAreas.Count; i++) {
	                var h = _optionSlideOut_hoverAreas[i];
	                if (h != null)
	                    h.onSurfaceEnter += OnOptionsHoverStart;
	            }
	        }

	        SpzUiThemeOps.ThemeChanged += ApplyThemeTokens;
	        ApplyThemeTokens();
	    }

	    void OnEnable() {
	        ApplyThemeTokens();
	    }

	    void OnDestroy() {
	        SpzUiThemeOps.ThemeChanged -= ApplyThemeTokens;
	        if (instance == this)
	            instance = null;
	    }

	    /// <summary>Colors save/export/load menu buttons from the active palette (ownership refs only).</summary>
	    void ApplyThemeTokens() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            if (_options_slideOut != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_options_slideOut.transform);
	            RestoreMenuButton(_save_button);
	            RestoreMenuButton(_export_finalTex_dilate_button);
	            RestoreMenuButton(_export_finalTex_NoDilate_button);
	            RestoreMenuButton(_export_views_button);
	            RestoreMenuButton(_export_all_art_icons);
	            RestoreMenuButton(_export_all_artBG_icons);
	            RestoreMenuButton(_export_3d_button);
	            RestoreMenuButton(_save_project_button);
	            RestoreMenuButton(_load_project_button);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if (_options_slideOut != null) {
	            var panelImg = _options_slideOut.GetComponent<UnityEngine.UI.Image>();
	            if (panelImg != null)
	                SpzUiThemeOps.ApplyBoundChromeGraphic(panelImg, t.panelBg);
	        }
	        ThemeMenuButton(_save_button, t);
	        ThemeMenuButton(_export_finalTex_dilate_button, t);
	        ThemeMenuButton(_export_finalTex_NoDilate_button, t);
	        ThemeMenuButton(_export_views_button, t);
	        ThemeMenuButton(_export_all_art_icons, t);
	        ThemeMenuButton(_export_all_artBG_icons, t);
	        ThemeMenuButton(_export_3d_button, t);
	        ThemeMenuButton(_save_project_button, t);
	        ThemeMenuButton(_load_project_button, t);
	    }

	    static void RestoreMenuButton(Button btn) {
	        if (btn == null) return;
	        // Full unwind: ColorBlocks / TMP tracking / font scale — not Graphic colors alone.
	        SpzUiThemeOps.RestoreBoundChromeUnder(btn.transform);
	    }

	    static void ThemeMenuButton(Button btn, SpzUiThemeOps.ThemeTokens t) {
	        if (btn == null) return;
	        SpzUiThemeOps.EnsureSelectableHitFace(btn);
	        if (SpzUiThemeOps.IsAuthoredIconFace(btn.targetGraphic)) {
	            if (btn.targetGraphic is Image face)
	                SpzUiThemeOps.ApplyBoundChromeIconTint(face, t.iconTint);
	        } else {
	            SpzUiThemeOps.ApplyBoundChromeSelectable(btn, t.controlBg, t.accent);
	        }
	        var label = btn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
	        if (label != null)
	            // Compact Truncate+UpperCase ate long Export/Save labels ("Don't Close", "Export views…").
	            SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(label, t.textPrimary, 11f);
	        SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	    }
	}
}//end namespace
