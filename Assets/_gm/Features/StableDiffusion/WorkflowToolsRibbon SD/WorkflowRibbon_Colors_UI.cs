using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace spz {

	public class WorkflowRibbon_Colors_UI : MonoBehaviour, IWorkflowModeToggle{
	    [SerializeField] Toggle _toggle;
	    [SerializeField] Animation _anim;
	    [SerializeField] SlideOut_Widget_UI _options_slideOut;
	    [SerializeField] MouseHoverSensor_UI _options_mouseHover;
	    [Space(10)]
	    [SerializeField] Button _bakeColors_button;//to extract brushed paint into a separate icon.
    
	    public bool isOn => _toggle.isOn;
	    public Action<bool> onValueChanged { get; set; } = null;
	    public Action onBakeColors_button { get; set; } = null;


	    bool _isDoingCallback = false;

	    float _next_hintTime  = 0;
	    int _num_hintsShown = 0;
	    int _hints_spacing = 15;

	    static int _latestHintShown_frame = 0;
	    public static bool didShowHint_thisFrame(){ return _latestHintShown_frame==Time.frameCount;}


	    public void EnableToggle(bool playAttentionAnim =false){
	        _toggle.isOn = true;
	        if(playAttentionAnim){ _anim.Play(); }
	        ShowHint_maybe();
	    }

	    public void SetOffWithoutNotify(){
	        _toggle.SetIsOnWithoutNotify(false);
	    }

	    void ShowHint_maybe(){
	        if(Time.time < _next_hintTime){ return; }
	        if(_num_hintsShown > 3){ return; }
	        var dims = DimensionMode_MGR.instance;
	        if (dims == null || !dims.allows_sd_viewport_paint) { return; }
	        string msg = "Color-Inpaint:  GenArt will respect the colors according to the Re-do slider." +
	                     "\nRight click for color pallete.  Alt+Click to sample a color.  1,2,3 etc for Brush Strength.";
	        Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false);
	        _num_hintsShown++;
	        _next_hintTime = Time.time + _hints_spacing*_num_hintsShown;
	        _latestHintShown_frame = Time.frameCount;
	    }

	    void OnValueChanged(bool isOn){
	        if(_isDoingCallback){ return; }//avoid recursion
	        _isDoingCallback = true;
	        onValueChanged?.Invoke(isOn);
	        _isDoingCallback = false;
	    }

	    void OnButton_BakeColors(){
	        onBakeColors_button?.Invoke();
	    }


	    // User toggled a setting to change the arrangement of the UI panels.
	    // We need to adjust the slide-outs, so that they still make sense:
	    void OnSettings_ToolRibbonSwapped(bool isSwapped){
	        if(_options_slideOut.isFlipped() == isSwapped){ return; }
	        _options_slideOut.Flip_if_possible();
	    }


	    void Update(){
	        if(isOn  &&  _options_mouseHover.isHovering){
	            _options_slideOut.Toggle_if_Different(true);
	        }
	        if (!isOn){
	            _options_slideOut.Toggle_if_Different(false);
	        }
	    }

	    void Awake(){
	        _toggle.onValueChanged.AddListener( OnValueChanged );
	        _bakeColors_button.onClick.AddListener( OnButton_BakeColors );
	        SpzUiThemeOps.ThemeChanged += ApplyThemeTokens;
	    }

	    void Start(){
	        Settings_MGR._Act_verticalRibbonsSwapped += OnSettings_ToolRibbonSwapped;
	        OnSettings_ToolRibbonSwapped(Settings_MGR.instance.get_viewport_isSwapVerticalRibbons());
	        ApplyThemeTokens();
	    }

	    void OnEnable() {
	        ApplyThemeTokens();
	    }

	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyThemeTokens;
	        Settings_MGR._Act_verticalRibbonsSwapped -= OnSettings_ToolRibbonSwapped;
	    }

	    void ApplyThemeTokens() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            if (_options_slideOut != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_options_slideOut.transform);
	            if (_bakeColors_button != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_bakeColors_button.transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if (_options_slideOut != null) {
	            var root = _options_slideOut.transform;
	            var panelImg = root.GetComponent<Image>();
	            if (panelImg != null)
	                SpzUiThemeOps.ApplyBoundChromeGraphic(panelImg, t.panelBg);
	            foreach (var img in root.GetComponentsInChildren<Image>(true)) {
	                if (img == null || img == panelImg) continue;
	                string n = img.gameObject.name ?? "";
	                if (n.IndexOf("Slide", System.StringComparison.OrdinalIgnoreCase) >= 0
	                    || n.IndexOf("Panel", System.StringComparison.OrdinalIgnoreCase) >= 0
	                    || n.IndexOf("Background", System.StringComparison.OrdinalIgnoreCase) >= 0)
	                    SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.panelBg);
	            }
	            // Selectables before Compact — Compact clears label raycasts (bake/options dead clicks).
	            foreach (var btn in root.GetComponentsInChildren<Button>(true)) {
	                if (btn == null) continue;
	                if (SpzUiThemeOps.IsAuthoredIconFace(btn.targetGraphic)) {
	                    SpzUiThemeOps.EnsureSelectableHitFace(btn);
	                    if (btn.targetGraphic is Image optFace)
	                        SpzUiThemeOps.ApplyBoundChromeIconTint(optFace, t.iconTint);
	                    SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	                    continue;
	                }
	                SpzUiThemeOps.ApplyBoundChromeSelectable(btn, t.controlBg, t.accent);
	            }
	            foreach (var tog in root.GetComponentsInChildren<Toggle>(true)) {
	                if (tog == null) continue;
	                // Checkboxes — ThemeCheckboxToggle keeps ON glyphs (SolidSquare hides Checkmark).
	                SpzUiThemeOps.ThemeCheckboxToggle(tog, t.controlBg, t.accent, t.success);
	            }
	            foreach (var tmp in root.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) {
	                if (tmp == null) continue;
	                Color ink = SpzUiThemeOps.InkOnControlFace(t);
	                if (tmp.GetComponentInParent<Button>(true) != null
	                    || tmp.GetComponentInParent<Toggle>(true) != null)
	                    // Compact Truncate+UpperCase ate bake / options labels under Nomad.
	                    SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, ink, 11f);
	                else {
	                    SpzUiThemeOps.ApplyBoundChromeTmp(tmp, t.textPrimary);
	                    tmp.characterSpacing = 0f;
	                }
	            }
	            foreach (var btn in root.GetComponentsInChildren<Button>(true)) {
	                if (btn == null) continue;
	                SpzUiThemeOps.EnsureSelectableHitFace(btn);
	                SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	            }
	            foreach (var tog in root.GetComponentsInChildren<Toggle>(true)) {
	                if (tog == null) continue;
	                SpzUiThemeOps.EnsureSelectableHitFace(tog);
	                SpzUiThemeOps.ClearNonFaceRaycastsForTheme(tog);
	            }
	        }
	        if (_bakeColors_button != null) {
	            SpzUiThemeOps.EnsureSelectableHitFace(_bakeColors_button);
	            if (SpzUiThemeOps.IsAuthoredIconFace(_bakeColors_button.targetGraphic)) {
	                if (_bakeColors_button.targetGraphic is Image bakeFace)
	                    SpzUiThemeOps.ApplyBoundChromeIconTint(bakeFace, t.iconTint);
	            } else {
	                SpzUiThemeOps.ApplyBoundChromeSelectable(_bakeColors_button, t.controlBg, t.accent);
	            }
	            var bakeLabel = _bakeColors_button.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
	            if (bakeLabel != null)
	                SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(bakeLabel, SpzUiThemeOps.InkOnControlFace(t), 11f);
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(_bakeColors_button);
	        }
	    }
	}
}//end namespace
