using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	public class ControlNetUnits_ThumbsList_UI : MonoBehaviour
	{
	    [SerializeField] List<RectTransform> _listHover;
	    [Space(10)]
	    [SerializeField] RectTransform _thumbs_parent;
	    [SerializeField] ControlNetUnit_Thumb_UI _thumb_PREFAB;
	    [Space(10)]
	    [SerializeField] ControlNetUnit_UI _unit_previewPanel;
	    [SerializeField] CanvasGroup _unit_previewPanel_canvGrp;

	    List<ControlNetUnit_Thumb_UI> _thumbs = new List<ControlNetUnit_Thumb_UI>(); // Initialize the list

	    public ControlNetUnit_Thumb_UI _clickedThumb { get; private set; } = null;
	    public bool isShowing_previewPanel => _unit_previewPanel.gameObject.activeSelf;
	    public bool _isHoveringSomePanels { get; private set; } = false;


	    void Update(){
	        // Ensure thumbs match the ControlNet units
	        RemoveThumb_withDeadUnits();
	        SD_ControlNetsList_UI.instance?.DoForEvery_CtrlUnit( Match_Thumbs_to_Units );
	        EnsureThumbAddSlotButton();
	        //Refresh BEFORE the hide, in case if we need
	        //to urgently apply info (custom image picked, etc)
	        Refresh_the_real_ControlUnit(); 
	        HidePanel_maybe();              
	    }

	    /// <summary>
	    /// Same + slot action as the CTRL NETS list, sitting after the thumb slots.
	    /// </summary>
	    void EnsureThumbAddSlotButton() {
	        if (_thumbs_parent == null) return;
	        var list = SD_ControlNetsList_UI.instance;
	        if (list == null) return;
	        var button = list.EnsureAddControlNetSlotButton(
	            _thumbs_parent,
	            "+",
	            preferredWidth: 56f,
	            preferredHeight: -1f,
	            expandWidth: false);
	        if (button != null) {
	            button.transform.SetAsLastSibling();
	            button.interactable = list.numTotalUnitsExisting() < SD_ControlNetsList_UI.MaxControlNetUnitCount;
	        }
	    }
    
	    void RemoveThumb_withDeadUnits(){
	        for(int i=0; i<_thumbs.Count; ++i){
	            ControlNetUnit_Thumb_UI thumb = _thumbs[i];
	            if (thumb == null) { _thumbs.RemoveAt(i); i--; continue; }
	            if(thumb._myUnit != null){ continue; }
	            if (ReferenceEquals(_clickedThumb, thumb))
		            _clickedThumb = null;
	            Destroy(thumb.gameObject);
	            _thumbs.RemoveAt(i);
	            i--;
	        }
	    }


	    void Match_Thumbs_to_Units(ControlNetUnit_UI unit, int ix){
	        if (ix < 0) return;
	        if(ix >= _thumbs.Count){
	            if (!InstantiateThumb(unit)) return;
	        }
	        if (ix >= _thumbs.Count || _thumbs[ix] == null) return;
	        _thumbs[ix].OnUpdate();
	    }


	    bool InstantiateThumb( ControlNetUnit_UI unit ){
	        if (_thumb_PREFAB == null || _thumbs_parent == null) return false;
	        ControlNetUnit_Thumb_UI newThumb = Instantiate(_thumb_PREFAB.gameObject, _thumbs_parent)
	                                                .GetComponent<ControlNetUnit_Thumb_UI>();
	        if (newThumb == null) return false;
	        _thumbs.Add(newThumb);
	        newThumb.Init(ownerList:this, myUnit:unit);
	        return true;
	    }


	    void Refresh_the_real_ControlUnit(){
	        //copy the data from the preview panel into the actual true Controlnet Unit.
	        //For example, if we chagned some value in the preview panel, we nede to change it in the actual unit too.
	        if(_clickedThumb==null || _clickedThumb._myUnit == null){ return; }
	        _clickedThumb._myUnit.CopyFromAnother(_unit_previewPanel);
	    }


	    int _pretendHover_numFrames = 0;
	    void HidePanel_maybe(){
	        // if we are picking a custom image inside the panel, we need to complete its assignment
	        // and to Copy into the its actual ControlNetUnit.
	        // If so, don't reset the _clickedThumb, keep waiting. (takes 2 frames)
	        _pretendHover_numFrames--;
	        if(_pretendHover_numFrames > 0){ return; }

	        _isHoveringSomePanels = false;
	        Vector2 cursorPos =  KeyMousePenInput.cursorScreenPos();
	        if (_listHover != null) {
	        for(int i=0; i<_listHover.Count; ++i){
	            if (_listHover[i] == null) continue;
	            bool objON = _listHover[i].gameObject.activeSelf;
	            _isHoveringSomePanels |=  objON && RectTransformUtility.RectangleContainsScreenPoint(_listHover[i], cursorPos);
	            if(_isHoveringSomePanels){ break; }
	        }
	        }
	        if(_isHoveringSomePanels){ _pretendHover_numFrames=1; return;}
	        if (KeyMousePenInput.isLMBpressed()){ _pretendHover_numFrames=1; return; }//maybe dragging some sliders inside the previewPanel.
	        if (_unit_previewPanel_canvGrp == null || _unit_previewPanel == null) { _clickedThumb = null; return; }
	        _unit_previewPanel_canvGrp.alpha = 0;
	        _unit_previewPanel_canvGrp.interactable = false;
	        _unit_previewPanel_canvGrp.blocksRaycasts = false;
	        _unit_previewPanel.gameObject.SetActive(false);
	        _clickedThumb = null;
	    }

    
	    void OnClickThumb_ShowPanel( ControlNetUnit_Thumb_UI clickedThumb ){
	        if (clickedThumb == null || clickedThumb._myUnit == null || _unit_previewPanel == null) return;
	        _clickedThumb = clickedThumb;
	        //copy the data from the actual true ControlnetUnit into the preview panel.
	        _unit_previewPanel.CopyFromAnother( _clickedThumb._myUnit );
	        if (_unit_previewPanel_canvGrp == null) return;

	        _unit_previewPanel_canvGrp.alpha = 1.0f;
	        _unit_previewPanel_canvGrp.interactable = true;
	        _unit_previewPanel_canvGrp.blocksRaycasts = true;
	        _unit_previewPanel.gameObject.SetActive(true);
	    }


	    void Start(){
	        ControlNetUnit_Thumb_UI._Act_OnUnitThumb_Pressed += OnClickThumb_ShowPanel;

	        //remove placeholders:
	        int numChildren = _thumbs_parent.childCount;
	        for(int i=0; i<numChildren; ++i){
	            DestroyImmediate( _thumbs_parent.GetChild(0).gameObject );
	        }
	        SpzUiThemeOps.ThemeChanged += ApplyControlNetListChromeThemeTokens;
	        ApplyControlNetListChromeThemeTokens();
	    }

	    void OnDestroy() {
	        SpzUiThemeOps.ThemeChanged -= ApplyControlNetListChromeThemeTokens;
	        ControlNetUnit_Thumb_UI._Act_OnUnitThumb_Pressed -= OnClickThumb_ShowPanel;
	    }

	    /// <summary>Themes ControlNet thumbs strip chrome — not unit preview content / domain state.</summary>
	    void ApplyControlNetListChromeThemeTokens() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(transform);
	            if (_thumbs_parent != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_thumbs_parent);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if (_thumbs_parent != null) {
	            var img = _thumbs_parent.GetComponent<Image>();
	            if (img != null)
	                SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.panelBg);
	            foreach (var lg in _thumbs_parent.GetComponentsInChildren<LayoutGroup>(true)) {
	                if (lg.GetComponentInParent<ControlNetUnit_Thumb_UI>() != null) continue;
	                SpzUiThemeOps.ApplyScaledLayoutGroup(lg);
	            }
	        }
	        // Outer panelBg owned by CommandRibbon_UI — skip dual root tint (Art/mesh list litmus).
	        if (_thumbs_parent != null) {
	            var add = _thumbs_parent.Find(SD_ControlNetsList_UI.AddControlNetSlotButtonName);
	            if (add != null)
	                SD_ControlNetsList_UI.ApplyAddControlNetSlotButtonChrome(add.GetComponent<Button>());
	        }
	    }
	}
}//end namespace
