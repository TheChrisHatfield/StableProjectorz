using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace spz {

	// controls similar 2 scripts which can create screenmask:
	// Over the painted areas
	// Over non-painted areas ("Where empty").
	// Those masks can be then sent to StableDiffusion, to tell where to generate.
	public class Inpaint_ScreenMasker : MonoBehaviour
	{
	    [SerializeField] Inpaint_ScreenMasker_Original _masker_original;
	    [SerializeField] Inpaint_ScreenMasker_EmptyNothing _masker_emptyNothing;

	    public RenderTexture ScreenMask_ContentRT_ref(bool withAntiEdge)
	    {
	        if (WorkflowRibbon_UI.instance == null || _masker_emptyNothing == null || _masker_original == null)
	            return null;
	        if (WorkflowRibbon_UI.instance.currentMode()==WorkflowRibbon_CurrMode.WhereEmpty){
	            return withAntiEdge ? _masker_emptyNothing._screenMaskRT_fixedRes_antiEdge
	                                : _masker_emptyNothing._screenMaskRT_skipAntiEdge; 
	        }
	        return withAntiEdge ? _masker_original._screenMaskRT_fixedRes_antiEdge
	                            : _masker_original._screenMaskRT_skipAntiEdge;
	    }

    
	    bool canSkipRenderingMask(){
	        var tRib = WorkflowRibbon_UI.instance;
	        if (tRib == null || MainViewport_UI.instance == null) return true;

	        if(tRib.isMode_using_img2img()==false){ return true; }
	        if(MainViewport_UI.instance.showing != MainViewport_UI.Showing.UsualView){ return true; }

	        bool isHovered =  tRib.isHoveredByCursor ||
	                          tRib.isPressedByCursor || 
	                          (GenerateButtons_Main_UI.instance?.isHovering_GenArtButton??false) ||
	                          (GenerateButtons_Mini_UI.instance?.isHovering_GenArtButton??false);

	        bool isWhereEmpty = tRib.currentMode()==WorkflowRibbon_CurrMode.WhereEmpty
	                            && KeyMousePenInput.isKey_alt_pressed();//orbiting etc

	        bool isTotalObj = tRib.currentMode() == WorkflowRibbon_CurrMode.TotalObject
	                            && KeyMousePenInput.isKey_alt_pressed();//orbiting etc

	        if(!isHovered && !isWhereEmpty && !isTotalObj){ return true; }
	        return false;
	    }


	    // invoked every frame by our update,
	    // but can be also called if user wants to generate with StableDiffusion.
	    public void RenderScreenMask_maybe( RenderUdims objectUV_brushedColorRGBA, bool mustRender ){
	        if (!mustRender && canSkipRenderingMask()){ return; }
	        // mustRender (Stable Diffusion capture) skips the hover early-out, so the ribbon and both maskers still have to exist.
	        var ribbon = WorkflowRibbon_UI.instance;
	        if (ribbon == null || _masker_emptyNothing == null || _masker_original == null)
	            return;
	        if (ribbon.currentMode()==WorkflowRibbon_CurrMode.WhereEmpty){
	            _masker_emptyNothing.RenderScreenMask( objectUV_brushedColorRGBA );
	            RestoreMeshColorAfterMaskRender();
	            return; 
	        }
	        if (objectUV_brushedColorRGBA == null) { return; }
	        _masker_original.RenderScreenMask( objectUV_brushedColorRGBA );
	        RestoreMeshColorAfterMaskRender();
	    }//end()

	    /// <summary>
	    /// OG litmus: the screen mask is a separate texture. The mesh keeps the painted color
	    /// (accumulation). RenderScreenMask equips the mask shader on every renderer and does not
	    /// put the color back; a later content-camera shot would photograph the mask instead of the paint.
	    /// </summary>
	    void RestoreMeshColorAfterMaskRender(){
	        var renderer = Objects_Renderer_MGR.instance;
	        if (renderer == null) return;
	        RenderUdims color = renderer.accumulationTextures_ref();
	        if (color == null || color.texArray == null) return;
	        renderer.ShowFinalMat_on_ALL(color);
	    }


	    void OnUpdate()
	    {
		    if (Inpaint_MaskPainter.instance == null) return;
		    RenderScreenMask_maybe( Inpaint_MaskPainter.instance.GetLayerCompositeOrFallback(), mustRender:false );
	    }

	    void Start() => Update_callbacks_MGR.calc_inpaintScreenMask += OnUpdate;
	    void OnDestroy() => Update_callbacks_MGR.calc_inpaintScreenMask -= OnUpdate;
	}
}//end namespace
