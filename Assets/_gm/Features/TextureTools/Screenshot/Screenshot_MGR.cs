using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System;

namespace spz {

	public class Screenshot_MGR : MonoBehaviour
	{
	    public static Screenshot_MGR instance { get; private set; } = null;

	    [SerializeField] Shader _screenshotRegion_sh;
	    [SerializeField] Image _frameImage_moveMe;

	    // Frame has shadow around it, so we spread the image more to compensate:
	    [SerializeField] float _frameOffset_px = 16;

	    Material _screenshotRegion_mat;

	    LocksHashset_OBJ _keepCapturingSnippets = new LocksHashset_OBJ();
	    Vector2 _viewportClickScreenPos = Vector2.zero; // in pixels
	    bool _isDragging = false;
	    bool _forbidFrameImage = false;

	    // Scripted capture in flight — StopAllCoroutines must notify this before killing the coroutine,
	    // otherwise agent/tool callers hang until their own timeout with _screenshotInFlight stuck.
	    Action<Vector2, Vector2, Texture2D> _pendingScriptCaptureCb = null;

	    // Capture RenderTextures that are alive right now. MakeScreenshot_crtn destroys its pair on the
	    // last line, but StopAllCoroutines (cancel, or a superseding scripted request) kills it long
	    // before that — every cancelled capture would orphan a screen-sized RT plus its crop.
	    // A list, not one pair: the mouse-drag path can start a capture without cancelling a scripted one.
	    readonly List<RenderTexture> _inFlightCaptureRTs = new List<RenderTexture>();

	    // minimum screen coord (in pixels), maximum screen coord (in pixels).
	    // NOTICE: each subscribe will BECOME THE OWNER of a texture2D (we clone them as needed).
	    // SO, REMEMBER TO DESTROY YOUR TEXTURE WHEN ITS NO LONGER NEEDED, TO AVOID MEMORY LEAKS.
	    public Action<Vector2, Vector2, Texture2D> _Act_OnTakeScreenshotTexture { get; set; } = null;

	    //A simple notification, without allocating additional textures.
	    // bool: 'isBecauseMouseDragged' true if screenshot was taken because of dragging the mouse.
	    //                               false if screenshot was requested from some script.
	    public static Action<bool> _Act_OnScreenshot { get; set; }


	    public void PrefferCaptureSnippets(object requestor) => _keepCapturingSnippets.Lock(requestor);
	    public void PrefferAvoidSnippets(object originalRequestor) => _keepCapturingSnippets.Unlock(originalRequestor);
	    public bool isPrefferCaptureSnippets() => _keepCapturingSnippets.isLocked();


	    //manually request to grab portion of what's visible in the viewport
	    public void ScreenshotViewport_viaScript(Vector2 minView01, Vector2 maxView01, 
	                                             Action<Vector2,Vector2,Texture2D> onHaveTexture_plzDeleteLater) {
    
	       innerViewport_to_screenPixels(minView01, maxView01, out Vector2 minScreen, out Vector2 maxScreen);

	        // Convert to Vector2Int for pixel precision
	        Vector2Int min_px = new Vector2Int( Mathf.RoundToInt(minScreen.x), Mathf.RoundToInt(minScreen.y));
	        Vector2Int max_px = new Vector2Int( Mathf.RoundToInt(maxScreen.x), Mathf.RoundToInt(maxScreen.y));
	        var size_px = max_px - min_px;
	        // Notify the previous scripted caller before killing its coroutine (null tex = cancelled).
	        CancelPendingScriptCapture();
	        _pendingScriptCaptureCb = onHaveTexture_plzDeleteLater;
	        var routine = StartCoroutine(MakeScreenshot_crtn(min_px, max_px, size_px, onHaveTexture_plzDeleteLater, isBecause_mouseDragged:false));
	        if (routine != null) return;
	        // The capture never runs, so the scripted caller would wait forever for a texture.
	        _pendingScriptCaptureCb = null;
	        try { onHaveTexture_plzDeleteLater?.Invoke(Vector2.zero, Vector2.zero, null); }
	        catch (Exception ex) {
		        Debug.LogWarning("[Screenshot_MGR] failed-start callback threw: " + ex.Message);
	        }
	    }

	    void CancelPendingScriptCapture() {
	        var prev = _pendingScriptCaptureCb;
	        _pendingScriptCaptureCb = null;
	        StopAllCoroutines();
	        DestroyInFlightCaptureRTs();//the killed coroutine can no longer reach its own cleanup
	        // Unlock chrome that a killed mid-frame capture may have left locked.
	        try { SkyboxBackground_MGR.instance?.FullAlpha_StopLock(originalRequestor: this); } catch { /* ignore */ }
	        try { Viewport_StatusText.instance?.PreferVIsible(originalRequestor: this); } catch { /* ignore */ }
	        _forbidFrameImage = false;
	        if (prev != null) {
	            try { prev.Invoke(Vector2.zero, Vector2.zero, null); }
	            catch (Exception ex) {
	                Debug.LogWarning("[Screenshot_MGR] cancelled capture callback threw: " + ex.Message);
	            }
	        }
	    }


	    void innerViewport_to_screenPixels(Vector2 minView01, Vector2 maxView01, out Vector2 minScreen_, out Vector2 maxScreen_ ){
	        minScreen_ = default;
	        maxScreen_ = default;
	        // Get the viewport rect
	        if (MainViewport_UI.instance == null || MainViewport_UI.instance.innerViewportRect == null) return;
	        RectTransform viewportRect = MainViewport_UI.instance.innerViewportRect;
	         // Convert normalized coordinates (0-1) to local viewport coordinates
	        Vector2 minLocal = new Vector2(
	            Mathf.Lerp(viewportRect.rect.xMin, viewportRect.rect.xMax, minView01.x),
	            Mathf.Lerp(viewportRect.rect.yMin, viewportRect.rect.yMax, minView01.y)
	        );
	        Vector2 maxLocal = new Vector2(
	            Mathf.Lerp(viewportRect.rect.xMin, viewportRect.rect.xMax, maxView01.x),
	            Mathf.Lerp(viewportRect.rect.yMin, viewportRect.rect.yMax, maxView01.y)
	        );
	        // Convert local coordinates to world space
	        Vector3 minWorld = viewportRect.TransformPoint(minLocal);
	        Vector3 maxWorld = viewportRect.TransformPoint(maxLocal);
	        // Convert world coordinates to screen space
	        minScreen_ = RectTransformUtility.WorldToScreenPoint(null, minWorld);
	        maxScreen_ = RectTransformUtility.WorldToScreenPoint(null, maxWorld);
	    }


	    void Update(){
	        if (_frameImage_moveMe != null)
		        _frameImage_moveMe.gameObject.SetActive(false);

	        if (!_keepCapturingSnippets.isLocked() || isDoing_somethingElse()){
	            _isDragging = false;
	            return;
	        }
	        Update_FrameImage();

	        // Start dragging if LMB pressed this frame
	        if (KeyMousePenInput.isLMBpressedThisFrame()){
	            // Ensure user is clicking in the viewport
	            if (MainViewport_UI.instance == null || !MainViewport_UI.instance.isCursorHoveringMe()){
	                return;
	            }
	            _viewportClickScreenPos = screenPos_clampedInsideViewport();
	            Update_FrameImage(); // re-update once to avoid jump
	            _isDragging = true;
	            return;
	        }
	        if (!KeyMousePenInput.isLMBpressed() && _isDragging){ // Release drag
	            _isDragging = false;
	            Vector2 currentPos_px = screenPos_clampedInsideViewport();
	            Vector2 min =  Vector2.Min(_viewportClickScreenPos, currentPos_px);
	            Vector2 max =  Vector2.Max(_viewportClickScreenPos, currentPos_px);
	            Vector2Int min_px  = new Vector2Int(Mathf.RoundToInt(min.x), Mathf.RoundToInt(min.y));
	            Vector2Int max_px  = new Vector2Int(Mathf.RoundToInt(max.x), Mathf.RoundToInt(max.y));
	            Vector2Int size_px  = min_px - max_px;
	                       size_px.x = Mathf.Abs(size_px.x);
	                       size_px.y = Mathf.Abs(size_px.y);
	            if(size_px.x<16 && size_px.y<16){ return; }//likely a click, don't take a screenshot.
	            StartCoroutine( MakeScreenshot_crtn(min_px, max_px, size_px, _Act_OnTakeScreenshotTexture, isBecause_mouseDragged:true) );
	        }
	    }

	    bool isDoing_somethingElse(){
	        if (KeyMousePenInput.isKey_alt_pressed()) { return true; }
	        if (KeyMousePenInput.isKey_CtrlOrCommand_pressed()) { return true; }
	        if (KeyMousePenInput.isKey_Shift_pressed()) { return true; }
	        if (KeyMousePenInput.isRMBpressed()) { return true; }
	        // If not dragging, and no fresh LMB press, block
	        if (!_isDragging && !KeyMousePenInput.isLMBpressedThisFrame()) { return true; }
	        return false;
	    }

	    void Update_FrameImage()
	    {
	        if (_frameImage_moveMe == null) return;
	        if (_forbidFrameImage){
	            _frameImage_moveMe.gameObject.SetActive(false);
	            return;
	        }
	        if (_isDragging){
	            _frameImage_moveMe.gameObject.SetActive(true);
	        }
	        Vector2 screenPos = screenPos_clampedInsideViewport();
	        Vector2 size_noPad = screenPos - _viewportClickScreenPos;
	        Vector2 sign = new Vector2(Mathf.Sign(size_noPad.x), Mathf.Sign(size_noPad.y));

	        _frameImage_moveMe.transform.position = new Vector3(
	            _viewportClickScreenPos.x - _frameOffset_px * sign.x,
	            _viewportClickScreenPos.y - _frameOffset_px * sign.y,
	            _frameImage_moveMe.transform.position.z
	        );

	        // *2 => we pad both directions
	        Vector2 size_withPad = size_noPad + new Vector2(
	            _frameOffset_px * 2f * sign.x,
	            _frameOffset_px * 2f * sign.y
	        );
	        Vector2 size_absPad = new Vector2(Mathf.Abs(size_withPad.x), Mathf.Abs(size_withPad.y));
	        _frameImage_moveMe.rectTransform.sizeDelta = size_absPad;

	        // Cancel out canvas scaler. A hidden parent can report 0 and blow the frame up to Infinity.
	        Vector3 parentScale = _frameImage_moveMe.rectTransform.parent != null
	            ? _frameImage_moveMe.rectTransform.parent.lossyScale
	            : Vector3.one;
	        float InvAxis(float s) => Mathf.Abs(s) > 0.0001f ? 1f / s : 1f;
	        _frameImage_moveMe.rectTransform.localScale = new Vector3(
	            InvAxis(parentScale.x),
	            InvAxis(parentScale.y),
	            InvAxis(parentScale.z)
	        );

	        // Flip if needed
	        Vector3 locScale = _frameImage_moveMe.rectTransform.localScale;
	        _frameImage_moveMe.rectTransform.localScale = new Vector3(
	            locScale.x * sign.x,
	            locScale.y * sign.y,
	            locScale.z
	        );
	    }

	    Vector2 screenPos_clampedInsideViewport(){
	        Vector2 screenPos = KeyMousePenInput.cursorScreenPos();
	        if (MainViewport_UI.instance == null || MainViewport_UI.instance.innerViewportRect == null)
	            return screenPos;
	        RectTransform viewportRect = MainViewport_UI.instance.innerViewportRect;

	        // 1) Screen -> local
	        Vector2 localPoint;
	        RectTransformUtility.ScreenPointToLocalPointInRectangle(viewportRect, screenPos, null, out localPoint);

	        // 2) Clamp
	        Rect r = viewportRect.rect;
	        localPoint.x = Mathf.Clamp(localPoint.x, r.xMin, r.xMax);
	        localPoint.y = Mathf.Clamp(localPoint.y, r.yMin, r.yMax);

	        // 3) Local -> screen
	        Vector3 worldPoint = viewportRect.TransformPoint(localPoint);
	        return RectTransformUtility.WorldToScreenPoint(null, worldPoint);
	    }


	    IEnumerator MakeScreenshot_crtn(Vector2Int min_px, Vector2Int max_px, Vector2Int size_px, 
	                                    Action<Vector2,Vector2,Texture2D> onScreenshotRdy, 
	                                    bool isBecause_mouseDragged ){//false if requested from some script
	        if (Screen.width < 1 || Screen.height < 1 || size_px.x < 1 || size_px.y < 1)
	            yield break;
	        // (1) Figure out size
	        RenderTexture screenRT = new RenderTexture(Screen.width, Screen.height, 0);

	        RenderTexture portionRT = new RenderTexture(Mathf.RoundToInt(size_px.x),
	                                                    Mathf.RoundToInt(size_px.y),  0);
	        _inFlightCaptureRTs.Add(screenRT);
	        _inFlightCaptureRTs.Add(portionRT);
	        // Hide the framing-rectangle, capture.
	        // We'll apply alpha during screenshot blit, so make sure skybox manager doesn't apply alpha this frame.
	        _forbidFrameImage = true;
	        if (_frameImage_moveMe != null)
	            _frameImage_moveMe.gameObject.SetActive(false);
	        Viewport_StatusText.instance?.PreferHidden(requestor:this);
	        SkyboxBackground_MGR.instance?.FullAlpha_Lock(requestor:this);
	        try {
	            yield return new WaitForEndOfFrame();
	            ScreenCapture.CaptureScreenshotIntoRenderTexture(screenRT);
	        } finally {
	            SkyboxBackground_MGR.instance?.FullAlpha_StopLock(originalRequestor: this);
	            Viewport_StatusText.instance?.PreferVIsible(originalRequestor:this);
	            _forbidFrameImage = false;
	        }

	        bool isDone = false;
	        bool delivered = false;
	        Action<Texture2D> onTex2D_fetched = (Texture2D tex2D) => {
	            if (tex2D == null || tex2D.width < 1 || tex2D.height < 1) {
	                if (tex2D != null) DestroyImmediate(tex2D);
	                isDone = true;
	                return;
	            }
	            if (!isBecause_mouseDragged && ReferenceEquals(_pendingScriptCaptureCb, onScreenshotRdy))
	                _pendingScriptCaptureCb = null;
	            // Fire the delegates
	            Delegate[] delegates = onScreenshotRdy?.GetInvocationList();
	            if (delegates == null || delegates.Length == 0){
	                DestroyImmediate(tex2D);
	                isDone = true;
	                return;
	            }
	            // All but last
	            for (int i = 0; i < delegates.Length - 1; i++){
	                if (delegates[i] is Action<Vector2, Vector2, Texture2D> cb){
	                    Texture2D copy = new Texture2D(tex2D.width, tex2D.height, tex2D.format, mipCount:tex2D.mipmapCount, !tex2D.isDataSRGB );
	                    Graphics.CopyTexture(tex2D, copy);
	                    cb.Invoke(min_px, max_px, copy);
	                }
	            }
	            // Last
	            if (delegates[delegates.Length - 1] is Action<Vector2, Vector2, Texture2D> lastCb){
	                isDone = true;
	                lastCb.Invoke(min_px, max_px, tex2D);
	                delivered = true;
	            }else{
	                DestroyImmediate(tex2D);
	                isDone = true;
	            }

	            _Act_OnScreenshot?.Invoke(isBecause_mouseDragged);
	        };

	        bool captureFailed = false;
	        try {
		        Grab_Portion(screenRT, portionRT, min_px, max_px, size_px);
	        } catch (Exception ex) {
		        UnityEngine.Debug.LogWarning("[Screenshot_MGR] Capture failed: " + ex.Message);
		        captureFailed = true;
	        }

	        try {
		        if (!captureFailed && _screenshotRegion_mat != null) {
			        TextureTools_SPZ.RenderTexture_to_Texture2D_Async(portionRT, onTex2D_fetched);
			        while (!isDone) { yield return null; }
		        }
		        if (!delivered)
			        NotifyScriptedCaptureFailed(onScreenshotRdy, isBecause_mouseDragged, min_px, max_px);
	        } finally {
		        ReleaseCaptureRT(screenRT);
		        ReleaseCaptureRT(portionRT);
	        }
	    }

	    void NotifyScriptedCaptureFailed(Action<Vector2, Vector2, Texture2D> onScreenshotRdy, bool isBecause_mouseDragged, Vector2Int min_px, Vector2Int max_px) {
	        if (isBecause_mouseDragged) return;
	        if (!ReferenceEquals(_pendingScriptCaptureCb, onScreenshotRdy)) return;
	        _pendingScriptCaptureCb = null;
	        onScreenshotRdy?.Invoke(min_px, max_px, null);
	    }

	    void ReleaseCaptureRT(RenderTexture rt){
	        if (rt == null){ return; }
	        _inFlightCaptureRTs.Remove(rt);
	        DestroyImmediate(rt);
	    }

	    void DestroyInFlightCaptureRTs(){
	        for (int i = 0; i < _inFlightCaptureRTs.Count; i++){
	            if (_inFlightCaptureRTs[i] != null){ DestroyImmediate(_inFlightCaptureRTs[i]); }
	        }
	        _inFlightCaptureRTs.Clear();
	    }


	    // cuts out a region of the screenRT into the portionRT texture.
	    // Applies the mask where the background should remain transparent.
	    void Grab_Portion( RenderTexture screenRT,  RenderTexture portionRT, 
	                       Vector2Int min_px,  Vector2Int max_px,  Vector2Int size_px ){
	        if (_screenshotRegion_mat == null || screenRT == null || portionRT == null) return;
	        // Convert region to 0..1 offset
	        Vector2 min01  =  new Vector2(min_px.x/(float)Screen.width,  min_px.y/(float)Screen.height);
	        Vector2 sizeUV =  new Vector2(size_px.x/(float)Screen.width,  size_px.y/(float)Screen.height);
	        _screenshotRegion_mat.SetVector("_OffsetAndScale", new Vector4(
	            min01.x, min01.y, sizeUV.x, sizeUV.y
	        ));

	        // Set up the background mask
	        var artBg = ArtBG_IconsUI_List.instance;
	        bool clearBG = artBg == null || !artBg.hasBackground( considerGradientColors:true );
	        if(clearBG){
	            // Background is clear and its mask doesn't exist. 
	            // We will use the 2D texture of the viewport-camera instead.
	            // Its Alpha has the silhuettes as white and the rest as black, so can be used as a mask.
	            TextureTools_SPZ.SetKeyword_Material(_screenshotRegion_mat, "USING_TEXTURE_ARRAY", false);
	            _screenshotRegion_mat.SetTexture("_bgTex", null);
	            _screenshotRegion_mat.SetFloat("_hasBgTex", 0);
	            _screenshotRegion_mat.SetTexture("_bgMaskTex", null);
	            _screenshotRegion_mat.SetFloat("_isForceMaskAlpha1", 0);
	        }
	        else{
	            // We will use the background-mask (which is a TextureArray with just 1 slice).
	            // will work with its Red channel, not Alpha.
	            var painter = Background_Painter.instance;
	            Texture bgMask2D = painter != null ? painter.current_BG_MaskRenderUdim()?.texArray : null;
	            TextureTools_SPZ.SetKeyword_Material(_screenshotRegion_mat, "USING_TEXTURE_ARRAY", true);
	            // we also want the actual background texture, because its alpha will
	            // also be used, together with the mask.
	            var icon = artBg._mainSelectedIcon;
	            var slot = icon != null ? icon.texture0() : null;
	            Texture bgTexture = slot != null ? slot.tex2D : null;
	            _screenshotRegion_mat.SetTexture("_bgTex", bgTexture);
	            _screenshotRegion_mat.SetFloat("_hasBgTex", bgTexture != null ? 1 : 0);
	            _screenshotRegion_mat.SetTexture("_bgMaskTex", bgMask2D);
	            _screenshotRegion_mat.SetFloat("_isForceMaskAlpha1", bgMask2D==null?1:0);
	        }

	        var cams = UserCameras_MGR.instance;
	        RenderTexture viewTex2D = cams != null && cams.camTextures != null ? cams.camTextures._viewCam_RT_ref : null;
	        _screenshotRegion_mat.SetTexture("_viewportTex", viewTex2D);

	        // Compute how the background is shown in screen coords, then store as UV offset+scale
	        var bgPainter = Background_Painter.instance;
	        Vector4 bgScreenTransform = ComputeBackgroundScreenRect01( bgPainter != null ? bgPainter.getBackgroundRect() : null );
	        Vector4 viewScreenTransform = ComputeBackgroundScreenRect01( MainViewport_UI.instance != null ? MainViewport_UI.instance.mainViewportRect : null );

	        _screenshotRegion_mat.SetVector("_BG_ScreenRect01", bgScreenTransform);
	        _screenshotRegion_mat.SetVector("_View_ScreenRect01", viewScreenTransform);
	        // Blit
	        TextureTools_SPZ.Blit(screenRT, portionRT, _screenshotRegion_mat);
	    }


	    // Measures how the background is actually displayed on-screen,
	    // then converts that to (offsetX, offsetY, scaleX, scaleY)
	    // in [0..1] "screen UV" space.
	    //
	    // We'll assume you have a RectTransform for the background,
	    // or some object that covers the entire background region
	    // on the Canvas. If your BG is placed differently, adapt accordingly.
	    // 
	    // For example: 
	    //     - 'backgroundRect' is your background's RectTransform
	    //     - we measure its corners in screen space
	    //     - from that, we get offset=(minX/Screen.width, minY/Screen.height)
	    //     - scale=(widthInScreen/Screen.width, heightInScreen/Screen.height)
	    // 
	    // Then in the shader, we'll invert that transform to map the screen
	    // pixel to the BG mask's 0..1 UV.
	    Vector4 ComputeBackgroundScreenRect01(RectTransform bg_RectTransform){
	        // If there's no BG or no relevant rect, return identity
       
	        if (!bg_RectTransform){
	            return new Vector4(0, 0, 1, 1);
	        }
	        // Get the four world corners of the backgroundRect
	        Vector3[] corners = new Vector3[4];
	        bg_RectTransform.GetWorldCorners(corners);

	        // corners[0] is bottom-left, [2] is top-right (depending on pivot).
	        // Let's find min/max in screen space:
	        float minX = float.MaxValue, minY = float.MaxValue;
	        float maxX = float.MinValue, maxY = float.MinValue;

	        for (int i=0; i<4; i++){
	            Vector3 sc = RectTransformUtility.WorldToScreenPoint(null, corners[i]);
	            if(sc.x < minX){ minX = sc.x; }
	            if(sc.y < minY){ minY = sc.y; }
	            if(sc.x > maxX){ maxX = sc.x; }
	            if(sc.y > maxY){ maxY = sc.y; }
	        }
	        float bgWidth = Mathf.Max(2f, (maxX - minX));
	        float bgHeight = Mathf.Max(2f, (maxY - minY));
	        if (Screen.width < 1 || Screen.height < 1)
	            return new Vector4(0, 0, 1, 1);

	        // Convert to [0..1] in screen space
	        float offsetX = minX / Screen.width;
	        float offsetY = minY / Screen.height;
	        float scaleX  = bgWidth / Screen.width;
	        float scaleY  = bgHeight / Screen.height;

	        return new Vector4(offsetX, offsetY, scaleX, scaleY);
	    }

    

	    void Awake(){
	        if (instance != null){
	            DestroyImmediate(this);
	            return;
	        }
	        instance = this;
	        _screenshotRegion_mat = new Material(_screenshotRegion_sh);
	    }

	    void OnDestroy(){
	        DestroyInFlightCaptureRTs();//teardown mid-capture must not orphan the screen-sized RTs
	        DestroyImmediate(_screenshotRegion_mat);
	    }

	}
}//end namespace
