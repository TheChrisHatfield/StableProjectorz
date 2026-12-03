using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	// Other scripts can look at my size, to deduce the position and size
	// of other viewports, such as Depth or Content viewports.
	// Those might be disabled/inactive, but I am always active.
	//
	// Anchors are stretched vertically through the midline of this RectTransform.
	// The RectTransform is centered in the viewport.
	// It tells its aspect ratio fitter the aspect.
	// Aspect ratio fitter has "Fit in Parent" mode, so it will always be inside the main large viewport
	public class InnerViewport_SizeReference : MonoBehaviour{
	    public static InnerViewport_SizeReference instance { get; private set; }
	    [SerializeField] AspectRatioFitter _aspectFitter;
    
	    public RectTransform rectTransf => _myRectTransf;
	    [SerializeField] RectTransform _myRectTransf;

	    void EarlyUpdate(){
	        if (_aspectFitter == null) return;
	        float aspect;
	        var mainRect = MainViewport_UI.instance != null ? MainViewport_UI.instance.mainViewportRect : null;
	        var leftoverParent = _myRectTransf != null ? _myRectTransf.parent as RectTransform : null;
	        var leftover = leftoverParent != null ? leftoverParent : mainRect;
	        // FULL SRN and OPEN RIGHT overlay: fit the leftover parent (after MainViewport EarlyUpdate2
	        // placed the container on the skeleton cell). SD W/H stays at monitor size; using that 16:9
	        // here letterboxes (e.g. 1504×1080) inside the leftover slot.
	        if (ViewportFullViewOnScreen_Driver.ShouldHideMirroredLeftColumnContent() && leftover != null) {
		        var r = leftover.rect;
		        aspect = r.height > 1e-4f ? r.width / r.height : 1f;
	        } else {
		        Vector2 sd_widthHeight = SD_InputPanel_UI.instance?.widthHeight() ?? new Vector2Int(512, 512);
		        aspect = sd_widthHeight.x / Mathf.Max(1e-4f, sd_widthHeight.y);
	        }
	        _aspectFitter.aspectRatio = aspect;
	    }

	    void Awake(){
	        if(instance != null){  DestroyImmediate(this); return; }
	        instance = this;
	        if (EarlyUpdate_callbacks_MGR.instance != null)
		        EarlyUpdate_callbacks_MGR.instance.onEarlyUpdate3 += EarlyUpdate;
	    }

	    private void OnDestroy(){
	        if (instance == this) instance = null;
	        if (EarlyUpdate_callbacks_MGR.instance != null){
	            EarlyUpdate_callbacks_MGR.instance.onEarlyUpdate3 -= EarlyUpdate;
	        }
	    }
	}
}//end namespace
