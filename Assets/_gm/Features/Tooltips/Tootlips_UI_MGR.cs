using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;

namespace spz {

	public class Tootlips_UI_MGR : MonoBehaviour
	{
	    public static Tootlips_UI_MGR instance { get; private set; } = null;

	    /// <summary>Compact tip type — was 17pt and overpowered small Tool Options / dial UI.</summary>
	    const float TooltipFontSize = 11f;

	    [SerializeField] CanvasScaler _canvScaler_ofParent;
	    [SerializeField] RectTransform _tooltip_rectTransf;
	    [SerializeField] CanvasGroup _tooltip_canvGroup;
	    [SerializeField] TextMeshProUGUI _tooltipInvisible_text;
	    [SerializeField] TextMeshProUGUI _tooltipVisible_text;
	    [SerializeField] float _tooltipOffset = 1.0f;

	    CanShowTooltip_UI _currentRequestor = null;
	    float _time_requested_showTooltip = -9999;
	    Canvas _liftedRootCanvas;
	    int _authoredRootSort;
	    bool _authoredRootOverride;
	    RenderMode _authoredRootMode;
	    bool _rootSortLifted;


	    public void ShowTooltipFor( CanShowTooltip_UI forThis){

	        if(forThis!=_currentRequestor && EventSystem.current != null){//sometimes OnPointerExit isn't invoked, so ensure manually:
	            _currentRequestor?.OnPointerExit( new PointerEventData(EventSystem.current) );
	        }

	        //check if focused, to avoid distracting user if not:
	        if(Settings_MGR.instance == null || Settings_MGR.instance.get_isAllowTooltips()==false || Application.isFocused==false){
	            HideCurrentTooltip();
	            return; 
	        }

	        _currentRequestor = forThis;
	        LiftTooltipCanvasAbove(forThis);
        
	        _tooltip_rectTransf.gameObject.SetActive(true);
	        _tooltip_canvGroup.alpha = 0;//will be shown during update. (gives time to resize, etc)
	        _time_requested_showTooltip = Time.time;

	        ApplyTooltipTypeSize();
	        _tooltipInvisible_text.text = forThis.tooltipText;
	        _tooltipVisible_text.text = forThis.tooltipText;
	    }

	    void ApplyTooltipTypeSize() {
	        if (_tooltipInvisible_text != null) {
	            _tooltipInvisible_text.enableAutoSizing = false;
	            _tooltipInvisible_text.fontSize = TooltipFontSize;
	            _tooltipInvisible_text.fontSizeMin = TooltipFontSize;
	            _tooltipInvisible_text.fontSizeMax = TooltipFontSize;
	        }
	        if (_tooltipVisible_text != null) {
	            _tooltipVisible_text.enableAutoSizing = false;
	            _tooltipVisible_text.fontSize = TooltipFontSize;
	            _tooltipVisible_text.fontSizeMin = TooltipFontSize;
	            _tooltipVisible_text.fontSizeMax = TooltipFontSize;
	        }
	    }
    



	    void Update(){
	        if(_currentRequestor == null){
	            if(_rootSortLifted){ HideCurrentTooltip(); }
	            return;
	        }
	        bool timeIsGreater =  Time.time > _time_requested_showTooltip;
	        if(timeIsGreater){//don't reveal if it's still same frame - give it time to update size.
	            _tooltip_canvGroup.alpha = Mathf.Lerp(_tooltip_canvGroup.alpha, 1, Time.deltaTime*7);
	            PositionTooltip();
	        }
	        if(_currentRequestor.isHovered && KeyMousePenInput.isLMBpressed()==false){ return; }
	        HideCurrentTooltip();
	    }

	    void HideCurrentTooltip(){
	        _currentRequestor = null;
	        if(_tooltipInvisible_text != null){ _tooltipInvisible_text.text = " "; }
	        if(_tooltipVisible_text != null){ _tooltipVisible_text.text = " "; }
	        if(_tooltip_canvGroup != null){ _tooltip_canvGroup.alpha = 0; }
	        if(_tooltip_rectTransf != null){ _tooltip_rectTransf.gameObject.SetActive(false); }
	        RestoreTooltipCanvasSort();
	    }

	    /// <summary>
	    /// Overlay docks (Download Manager 2.0 at sort 32000) sit above the authored tooltip
	    /// canvas (sort 55 / nested world 500). Draw the tooltip canvas as overlay just above
	    /// the requestor, then restore.
	    /// </summary>
	    void LiftTooltipCanvasAbove(CanShowTooltip_UI requestor){
	        if(requestor == null || _tooltip_rectTransf == null){ return; }
	        var reqCanvas = requestor.GetComponentInParent<Canvas>();
	        var tipCanvas = _tooltip_rectTransf.GetComponentInParent<Canvas>();
	        if(reqCanvas == null || tipCanvas == null){ return; }
	        if(reqCanvas.renderMode == RenderMode.WorldSpace){ return; }
	        if(!_rootSortLifted){
	            _liftedRootCanvas = tipCanvas;
	            _authoredRootSort = tipCanvas.sortingOrder;
	            _authoredRootOverride = tipCanvas.overrideSorting;
	            _authoredRootMode = tipCanvas.renderMode;
	            _rootSortLifted = true;
	        }
	        tipCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
	        tipCanvas.overrideSorting = true;
	        tipCanvas.sortingOrder = Mathf.Max(_authoredRootSort, reqCanvas.sortingOrder + 1);
	    }

	    void RestoreTooltipCanvasSort(){
	        if(!_rootSortLifted){ return; }
	        if(_liftedRootCanvas != null){
	            _liftedRootCanvas.renderMode = _authoredRootMode;
	            _liftedRootCanvas.sortingOrder = _authoredRootSort;
	            _liftedRootCanvas.overrideSorting = _authoredRootOverride;
	        }
	        _rootSortLifted = false;
	        _liftedRootCanvas = null;
	    }

	    void OnDestroy(){
	        RestoreTooltipCanvasSort();
	        if(instance == this){ instance = null; }
	    }




	    void PositionTooltip(){
	        // Adjust for canvas scaling
	        float SF = calcScaleFactor();
	        Vector2 min = Vector2.zero;
	        Vector2 max = new Vector2(Screen.width, Screen.height);
	        Vector2 toolSize = _tooltip_rectTransf.rect.size * SF;
	        float offset = _tooltipOffset * SF;

	        // Adjust the tooltip position with offset and scaling
	        Vector3 position = new Vector3((Input.mousePosition.x + toolSize.x/2 + offset),
	                                       (Input.mousePosition.y + toolSize.y/2 + offset),
	                                       0f);
	        // Clamp it to the screen size so it doesn't go outside
	        _tooltip_rectTransf.position = new Vector3( Mathf.Clamp(position.x,  min.x + toolSize.x/2,  max.x-toolSize.x/2),
	                                                    Mathf.Clamp(position.y,  min.y + toolSize.y/2,  max.y-toolSize.y/2),
	                                                    _tooltip_rectTransf.position.z );
	    }

	    float calcScaleFactor(){
	        Vector2 screenSize = new Vector2(Screen.width, Screen.height);
	        Vector2 refRes = _canvScaler_ofParent.referenceResolution;
	        float kLogBase = 2;
	        // We take the log of the relative width and height before taking the average.
	        // Then we transform it back in the original space.
	        // the reason to transform in and out of logarithmic space is to have better behavior.
	        // If one axis has twice resolution and the other has half, it should even out if widthOrHeight value is at 0.5.
	        // In normal space the average would be (0.5 + 2) / 2 = 1.25
	        // In logarithmic space the average is (-1 + 1) / 2 = 0
	        float logWidth = Mathf.Log(screenSize.x / refRes.x, kLogBase);
	        float logHeight = Mathf.Log(screenSize.y / refRes.y, kLogBase);
	        float logWeightedAverage = Mathf.Lerp(logWidth, logHeight, _canvScaler_ofParent.matchWidthOrHeight);
	        float scaleFactor = Mathf.Pow(kLogBase, logWeightedAverage);
	        return scaleFactor;
	    }


	    void Awake(){
	        if(instance != null){ DestroyImmediate(this.gameObject); return; }
	        instance = this;
	        ApplyTooltipTypeSize();
	        _tooltip_canvGroup.gameObject.SetActive(false);
	        _tooltip_canvGroup.alpha = 0;
	    }

	}
}//end namespace
