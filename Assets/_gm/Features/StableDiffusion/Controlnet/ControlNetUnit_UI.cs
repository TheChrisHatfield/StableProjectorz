using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

namespace spz {

	//if we are opened, control net is considered "active"
	public class ControlNetUnit_UI : MonoBehaviour{

	    // Is it to be merely shown as a popup next to the controlnet thumbnails under the text prompts.
	    // If so, it's just meant to mirror some specific controlnet panel.
	    [SerializeField] bool _isForPreviewOnly = false;

	    [Space(10)]
	    [SerializeField] RectTransform _headerTransf;
	    [SerializeField] TextMeshProUGUI _mainHeader;
	    [SerializeField] Image _mainHeaderImage;
	    [SerializeField] Button _headerRibbon_button;
	    [SerializeField] LayoutElement _myLayoutElement;//for this entire unit box (contains header and contents)
	    [SerializeField] GameObject _contents;//hidden when we are collapsed.
	    [Space(10)]
	    [SerializeField] CollapsableSection_UI _collapsableSection;
	    [Space(10)]
	    [SerializeField] Toggle _lowVRAM_toggle;

	    public ControlNetUnit_Dropdowns dropdowns => _dropdowns;
	    [SerializeField] ControlNetUnit_Dropdowns _dropdowns;
	    [SerializeField] ControlnetPreprocessor_UI _preprocessor;
	    [Space(10)]
	    [SerializeField] ControlNetUnit_DownloadHelper _downloadHelper;
	    [Space(10)]
	    [SerializeField] ControlNetUnit_ImagesDisplay _imgsDisplay;
	    [Space(10)]
	    [SerializeField] CircleSlider_Snapping_UI _controlWeight_slider;
	    [SerializeField] CircleSlider_Snapping_UI _startingControl_step;
	    [SerializeField] CircleSlider_Snapping_UI _endingControl_step;
	    [Space(10)]
	    [SerializeField] GameObject _headerMenu_go;//contains some buttons. Can hide when we are collapsed.
	    [SerializeField] Toggle _balanced_toggle;
	    [SerializeField] Toggle _promptImportant_toggle;
	    [SerializeField] Toggle _ctrlNetImportant_toggle;
	    [Space(10)]
	    [SerializeField] ControlNetUnit_ThreshSliders _threshSliders;
    
	    bool _wasCreatedViaLoad = false;


	    public bool isActivated => _collapsableSection._isExpanded;

	    int _listedSlotIndex = -1;

	    /// <summary>Agent / MCP: expand or collapse this unit (activation gates Klein co-opt).</summary>
	    /// <summary>
	    /// List index label. Sibling index drifts once an add-slot button shares the content parent.
	    /// Cryptomatte is what-to-send (right-click on the preview), not a Forge model name — surface it on the bar.
	    /// </summary>
	    public void SetListedSlotIndex(int index) {
	        if (index < 0) return;
	        _listedSlotIndex = index;
	        RefreshSlotHeader();
	    }

	    public void RefreshSlotHeader() {
	        if (_isForPreviewOnly || _mainHeader == null) return;
	        int index = _listedSlotIndex >= 0 ? _listedSlotIndex : transform.GetSiblingIndex();
	        string title = "ControlNet " + index;
	        if (IsCryptomatteWhatToSend())
	            title += " · Cryptomatte";
	        _mainHeader.text = title;
	        EnsureRemoveSlotButton();
	    }

	    void OnRemoveSlotClicked() {
	        var list = SD_ControlNetsList_UI.instance;
	        if (list == null) return;
	        list.RemoveUserControlNetSlot(_listedSlotIndex);
	    }

	    /// <summary>
	    /// Added slots (index at or past the default five) get a remove control on the header.
	    /// The default set does not.
	    /// </summary>
	    void EnsureRemoveSlotButton() {
	        if (_isForPreviewOnly) return;
	        Transform host = _headerRibbon_button != null ? _headerRibbon_button.transform : transform;
	        Transform existing = host.Find(SD_ControlNetsList_UI.RemoveControlNetSlotButtonName);
	        bool canRemove = SD_ControlNetsList_UI.CanRemoveControlNetSlot(
	            _listedSlotIndex,
	            SD_ControlNetsList_UI.instance != null
	                ? SD_ControlNetsList_UI.instance.numTotalUnitsExisting()
	                : _listedSlotIndex + 1);
	        if (!canRemove) {
	            if (existing != null) existing.gameObject.SetActive(false);
	            return;
	        }
	        Button button;
	        if (existing == null) {
	            var go = new GameObject(SD_ControlNetsList_UI.RemoveControlNetSlotButtonName, typeof(RectTransform));
	            go.transform.SetParent(host, false);
	            var le = go.AddComponent<LayoutElement>();
	            le.ignoreLayout = true;
	            var face = go.AddComponent<Image>();
	            face.raycastTarget = true;
	            button = go.AddComponent<Button>();
	            button.targetGraphic = face;
	            button.onClick.AddListener(OnRemoveSlotClicked);
	            var textGo = new GameObject("Text", typeof(RectTransform));
	            textGo.transform.SetParent(go.transform, false);
	            var textRect = textGo.GetComponent<RectTransform>();
	            textRect.anchorMin = Vector2.zero;
	            textRect.anchorMax = Vector2.one;
	            textRect.offsetMin = Vector2.zero;
	            textRect.offsetMax = Vector2.zero;
	            textGo.AddComponent<TextMeshProUGUI>();
	        } else {
	            existing.gameObject.SetActive(true);
	            button = existing.GetComponent<Button>();
	        }
	        StyleRemoveSlotButton(button);
	    }

	    /// <summary>
	    /// Extra-slot remove control. A full-height brown face with a missing minus glyph read as a stray overlay on the green header.
	    /// Match the P/B/C chips and draw an ASCII x in the header font.
	    /// </summary>
	    void StyleRemoveSlotButton(Button button) {
	        if (button == null) return;
	        button.transform.SetAsLastSibling();
	        var rt = button.transform as RectTransform;
	        if (rt != null) {
	            rt.anchorMin = new Vector2(1f, 0.5f);
	            rt.anchorMax = new Vector2(1f, 0.5f);
	            rt.pivot = new Vector2(1f, 0.5f);
	            rt.sizeDelta = new Vector2(22f, 22f);
	            rt.anchoredPosition = new Vector2(-6f, 0f);
	        }
	        var face = button.targetGraphic as Image;
	        if (face == null)
	            face = button.GetComponent<Image>();
	        // Authored chip color is snapshotted by Nomad chrome. Builtin restore can
	        // replay an older full-bar brown, so the chip is written again after that.
	        var chip = new Color(0.12f, 0.16f, 0.12f, 0.92f);
	        if (face != null) {
	            face.raycastTarget = true;
	            face.color = chip;
	        }
	        var tmp = button.GetComponentInChildren<TextMeshProUGUI>(true);
	        ApplyRemoveSlotLabel(tmp);
	        SD_ControlNetsList_UI.ApplyAddControlNetSlotButtonChrome(button);
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            if (face != null)
	                face.color = chip;
	            ApplyRemoveSlotLabel(tmp);
	        }
	    }

	    void ApplyRemoveSlotLabel(TextMeshProUGUI tmp) {
	        if (tmp == null) return;
	        tmp.text = "x";
	        tmp.fontSize = 14f;
	        tmp.fontStyle = FontStyles.Bold;
	        tmp.alignment = TextAlignmentOptions.Center;
	        tmp.color = Color.white;
	        tmp.raycastTarget = false;
	        tmp.enableWordWrapping = false;
	        if (_mainHeader != null && _mainHeader.font != null)
	            tmp.font = _mainHeader.font;
	        else if (TMP_Settings.defaultFontAsset != null)
	            tmp.font = TMP_Settings.defaultFontAsset;
	    }

	    public bool TrySetActivated(bool wantOpen){
	        if (_collapsableSection == null) return false;
	        if (isActivated == wantOpen) return true;
	        _collapsableSection.OpenOrCloseSelf(wantOpen, dur: 0f);
	        return isActivated == wantOpen;
	    }

	    /// <summary>
	    /// Toggle the collapsable section open/closed
	    /// </summary>
	    public void ToggleSection() {
		    if (!_isForPreviewOnly) {
			    _collapsableSection.OpenOrCloseSelf(!isActivated, dur: 0.2f);
		    }
	    }

	    //When StableProjectorz was launched for the first time, there are no models at all (user needs to download them)
	    //Other scripts will query this static value, and can refuse to do things while it's false.
	    public static bool hasAtLeastSomeModel => ControlNetUnit_Dropdowns.hasAtLeastSomeModel;

	    public bool isReferencePreprocessor() => _preprocessor.isReferencePreprocessor();
	    public string currPreprocessorName() => _preprocessor.currPreprocessorName();
	    public bool is_currPreprocessor_none => _preprocessor.is_currPreprocessor_none;



	    //for "Control Mode": https://github.com/Mikubill/sd-webui-controlnet/wiki/API#controlnetunitrequest-json-object
	    public enum ControlMode { Balanced=0, MyPromptMoreImportant=1, CtrlNetMoreImportant=2, }
	    ControlMode _controlMode =  ControlMode.Balanced;
	    public static string ControlMode_tostr(ControlMode mode){
	        switch (mode){//Automatic1111 needs exact string, with spaces (no longer accepts integers, from May2024).
	            case ControlMode.Balanced: return "Balanced";            //so, using this method to convert to str.
	            case ControlMode.MyPromptMoreImportant: return "My prompt is more important";
	            case ControlMode.CtrlNetMoreImportant: return "ControlNet is more important";//inside 'sd-webui-controlnet/scripts/enums.py'
	            default: return "Balanced";
	        }
	    }

	    public bool isForInpaint() => _dropdowns != null && _dropdowns.HasString("inpaint");//does this unit help to reproduce image in masked areas.
	    
	    /// <summary>
	    /// Get control weight (for add-on API)
	    /// </summary>
	    public float GetControlWeight() {
	        return _controlWeight_slider != null ? _controlWeight_slider.value : 1f;
	    }
	    
	    /// <summary>
	    /// Set control weight (for add-on API)
	    /// </summary>
	    public void SetControlWeight(float weight) {
	        if (_controlWeight_slider != null) {
	            _controlWeight_slider.SetSliderValue(weight, invokeCallback: true);
	        }
	    }
	    public bool isForDepth() => !IsCryptomatteWhatToSend()
	        && ((_dropdowns != null && _dropdowns.HasString("depth"))
	            || (_imgsDisplay != null && _imgsDisplay._whatImageToSend == WhatImageToSend_CTRLNET.Depth));
	    public bool isForNormals() => (_dropdowns != null && _dropdowns.HasString("norm"))
	        || (_imgsDisplay != null && _imgsDisplay._whatImageToSend == WhatImageToSend_CTRLNET.Normals);
	    public bool isForColors() => _dropdowns != null && _dropdowns.HasString("vert");
	    public string currModelName() => _dropdowns != null ? _dropdowns.currModelName() : "None";
	    public bool is_currModel_none => _dropdowns != null && _dropdowns.is_currModel_none;


	    // For example to also show this texture in some preview-thumbnail elsewhere.
	    // Beware, the texture might be destroyed, so your thumb might show black.
	    // DO NOT USE THIS FOR SD-GENERATION ARGUMENTS, instead use GetArgs_forGenerationRequest().
	    public Texture visibleTexture_ref => _imgsDisplay.getTexture_ref_ownedBySomeone(returnPlaceholder_ifNone:true);

	    // DO NOT USE THIS FOR SD-GENERATION ARGUMENTS, instead use GetArgs_forGenerationRequest().
	    public WhatImageToSend_CTRLNET _whatImageToSend  => _imgsDisplay._whatImageToSend;

	    /// <summary>True when a CustomFile bitmap is still loaded (even if what-to-send was cleared).</summary>
	    public bool HasLoadedCustomFileBitmap() =>
	        _imgsDisplay != null && _imgsDisplay.HasLoadedCustomFileBitmap();

	    /// <summary>Disposable CustomFile copy regardless of activation / what-to-send. Caller destroys.</summary>
	    public Texture2D TryGetDisposableLoadedCustomFileBitmap(){
	        if (_imgsDisplay == null || !_imgsDisplay.HasLoadedCustomFileBitmap()) return null;
	        return _imgsDisplay.GetCustomImg_sysFile_disposableCpy();
	    }

	    /// <summary>
	    /// True when this unit can seed Klein img2img pixel init (CustomFile / ContentCam).
	    /// Depth is structure via SD_KleinStructureChannel, not pixel init.
	    /// </summary>
	    public bool IsKleinImg2ImgInitSource() =>
	        isActivated
	        && is_currModel_none
	        && _imgsDisplay != null
	        && _imgsDisplay.IsKleinImg2ImgInitSource();

	    public Texture2D TryGetDisposableKleinImg2ImgInit(out string sourceLabel){
	        sourceLabel = "";
	        if (!isActivated || !is_currModel_none || _imgsDisplay == null) return null;
	        return _imgsDisplay.TryGetDisposableKleinImg2ImgInit(out sourceLabel);
	    }

	    /// <summary>Agent / MCP: set what-to-send (ContentCam / CustomFile / None / …).</summary>
	    public bool TrySetWhatImageToSend(WhatImageToSend_CTRLNET what, bool allowOpenFileDialog = false){
	        if (_imgsDisplay == null) return false;
	        return _imgsDisplay.TrySetWhatImageToSend(what, allowOpenFileDialog);
	    }


	    // Usually for copying values between this unit-ui and a Thumbnail-ui
	    // (next to the text prompts, inside input panel).
	    // Allows us to be affected when the user adjusts sliders inside thumbnail/its preview panel.
	    public void CopyFromAnother( ControlNetUnit_UI other ){
	        if (other == null) return;
	        //DO NOT copy _isForPreviewOnly. Usually we invoke this methond between a preview and a non-preview.
	        if (_lowVRAM_toggle != null && other._lowVRAM_toggle != null)
	            _lowVRAM_toggle.isOn = other._lowVRAM_toggle.isOn;
	        _dropdowns?.CopyFromAnother(other._dropdowns);
	        _preprocessor?.CopyFromAnother(other._preprocessor);
	        _imgsDisplay?.CopyFromAnother(other._imgsDisplay);

	        void setSlider_ifDifferent(CircleSlider_Snapping_UI slider, CircleSlider_Snapping_UI otherSlider){
	            if (slider == null || otherSlider == null) return;
	            if(slider.value == otherSlider.value){ return; }//to avoid duplicate callbacks
	            slider.SetSliderValue(otherSlider.value, invokeCallback:true);
	        }
	        setSlider_ifDifferent(_controlWeight_slider, other._controlWeight_slider);
	        setSlider_ifDifferent(_startingControl_step, other._startingControl_step);
	        setSlider_ifDifferent(_endingControl_step,  other._endingControl_step);

	        if (_balanced_toggle != null && other._balanced_toggle != null)
	            _balanced_toggle.isOn = other._balanced_toggle.isOn;
	        if (_promptImportant_toggle != null && other._promptImportant_toggle != null)
	            _promptImportant_toggle.isOn = other._promptImportant_toggle.isOn;
	        if (_ctrlNetImportant_toggle != null && other._ctrlNetImportant_toggle != null)
	            _ctrlNetImportant_toggle.isOn = other._ctrlNetImportant_toggle.isOn;

	        _threshSliders?.CopyFromAnother(other._threshSliders);
	        _controlMode = other._controlMode;
	    }



	    //provides a summary of the current settings,
	    //so that we can send a Generate request to stable diffusion.
	    // We can use what's already in 'intermediates' arg, or actually add stuff to it.
	    // WILL RETURN NULL IF THIS UNIT DOESN'T WANT TO PARTICIPATE FOR SOME REASON.
	    public ControlNetUnit_NetworkArgs GetArgs_forGenerationRequest( SD_GenRequestArgs_byproducts intermediates ){
	        if (!isActivated){ return null; }//show that we are not participating

	        // No CN weights selected — never send alwayson ControlNet (preprocessor alone is not enough).
	        if (is_currModel_none){ return null; }

	        string cnModel = currModelName();
	        string sdCkpt = null;
	        try { sdCkpt = SD_InputPanel_UI.instance?.models?.selectedModel_name; } catch { /* */ }

	        var workflowOptions = SD_WorkflowOptionsRibbon_UI.instance;
	        bool ignoreDepthOrNorms = workflowOptions != null && workflowOptions.ignoreDepthOrNormals;
	        // FLUX.1 Union-Pro Gen Art is depth-conditioned; the SD "ignore depth" toggle must not
	        // drop the alwayson unit (that is unconstrained Flux / fail-closed, depending on txt vs img2img).
	        bool keepFluxDepthControl =
	            (SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(sdCkpt)
	             && ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(cnModel))
	            || (SD_OptionsPacket.CheckpointLooksFlux2Dev(sdCkpt)
	                && ControlNetArchitectureRouter.IsFlux2FunAlwaysOnCandidate(cnModel))
	            || (SD_OptionsPacket.CheckpointLooksAnima(sdCkpt)
	                && ControlNetArchitectureRouter.IsAnimaLlLiteAlwaysOnCandidate(cnModel));
	        if (!keepFluxDepthControl){
	            if(isForDepth() && ignoreDepthOrNorms){ return null; }
	            if(isForNormals() && ignoreDepthOrNorms){ return null; }
	        }

	        // Bail out before allocating disposable bitmaps (CustomFile copies are not stored in intermediates).
	        var cnArch = ControlNetArchitectureRouter.Classify(cnModel);
	        if (cnArch.kind == ControlNetArchitecture.Kind.FluxIpAdapter){
	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Skipped ControlNet: XLabs Flux IP-Adapter is not mesh-depth InstantX (use InstantX Union-Pro for Gen Art depth).",
	                    false, 4f, false);
	            }
	            return null;
	        }
	        if ((cnArch.IsInstantXFlux || cnArch.IsFlux2FunUnion
	             || cnArch.kind == ControlNetArchitecture.Kind.AnimaLlLite)
	            && IsCryptomatteWhatToSend()){
	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Skipped ControlNet: InstantX / Fun-Union / Anima mesh-depth is not sent from a Cryptomatte slot.",
	                    false, 4f, false);
	            }
	            return null;
	        }

	        if (cnArch.kind == ControlNetArchitecture.Kind.Krea2DepthLoRA){
	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Skipped ControlNet: Krea-2 depth-control LoRA is a prompt weight, not a ControlNet model.",
	                    false, 4f, false);
	            }
	            return null;
	        }
	        if (ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(cnModel, sdCkpt)){
	            if (Viewport_StatusText.instance != null){
	                string msg = SD_OptionsPacket.CheckpointNeedsKleinModules(sdCkpt)
	                    ? "Skipped ControlNet: Flux.2 Klein uses mesh-depth ImageStitch structure (not Fun-Union / SD1.5/XL CN)."
	                    : cnArch.IsInstantXFlux
	                        ? "Skipped ControlNet: InstantX Flux ControlNet needs a FLUX.1 / Chroma / SVDQ-Flux checkpoint."
	                    : cnArch.IsFlux2FunUnion
	                        || ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2(cnModel)
	                        ? "Skipped ControlNet: Fun-Union / Flux2 CN needs a FLUX.2-dev checkpoint (not SD1.5/XL)."
	                    : cnArch.kind == ControlNetArchitecture.Kind.AnimaLlLite
	                        ? "Skipped ControlNet: Anima LLLite DiT needs an Anima checkpoint (not SD1.5/XL or FLUX.1)."
	                        : "Skipped ControlNet: model family mismatch (use SD1.5 CN with SD1.5 checkpoint, XL CN with XL).";
	                Viewport_StatusText.instance?.ShowStatusText(msg, false, 4f, false);
	            }
	            return null;
	        }
	        if (isForInpaint()){
	            var trib = WorkflowRibbon_UI.instance;
	            if (trib == null) return null;
	            bool isImg2Img = trib.isMode_using_img2img();

	            if(!isImg2Img || !trib.has_brushed_mask() ){ return null; }//indicate that we won't participate.

	            if(intermediates.screenSpaceMask_NE_disposableTex==null){
	                Texture2D skipAntiEdge_;
	                Texture2D withAntiEdge_;
	                var painter = Inpaint_MaskPainter.instance;
	                if (painter == null) return null;
	                painter.GetDisposable_ScreenMask( forceFullWhite:false, out skipAntiEdge_, out withAntiEdge_ );
	                intermediates.screenSpaceMask_NE_disposableTex = skipAntiEdge_;
	                intermediates.screenSpaceMask_WE_disposableTex = withAntiEdge_;
	                // Payload usually adjusts WE before this. This branch only runs when NE was missing,
	                // so the fresh mask is still "white = brush".
	                intermediates.StampIsolationDecisionFromSettings();
	                bool outsideBrush = Settings_MGR.instance != null && Settings_MGR.instance.get_sd_inpaintingMaskInvert();
	                if (outsideBrush)
	                    intermediates.inpainting_mask_invert = 1;
	                if (InpaintMaskIsolation.ProjectionMaskShouldComplement(
	                        outsideBrush,
	                        intermediates.isolationFlipAtRequest,
	                        intermediates.strictIsolationAtRequest))
	                    SD_Generate_PayloadMaker.InvertScreenMaskRgbInPlace(withAntiEdge_);
	            }
	        }

	        // InstantX / Fun-Union / Anima mesh-depth: ContentCam is the clay viewport.
	        // With preprocessor None that RGB is sent as the control plate, so Flux.1-Kontext
	        // and Union-Pro reconstruct the orange silhouette instead of the albedo prompt.
	        // Capture Depth even if the Depth toggle is missing and TrySet fails.
	        WhatImageToSend_CTRLNET whatToSend = _imgsDisplay != null
	            ? _imgsDisplay._whatImageToSend
	            : WhatImageToSend_CTRLNET.None;
	        if (keepFluxDepthControl
	            && whatToSend != WhatImageToSend_CTRLNET.Depth
	            && whatToSend != WhatImageToSend_CTRLNET.Normals
	            && whatToSend != WhatImageToSend_CTRLNET.CustomFile
	            && whatToSend != WhatImageToSend_CTRLNET.Cryptomatte){
	            TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth, allowOpenFileDialog: false);
	            whatToSend = WhatImageToSend_CTRLNET.Depth;
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Mesh-depth Gen Art uses Depth, not ContentCam. ContentCam reconstructs the clay.",
	                false, 5f, false);
	        }

	        Texture2D imageToSend = getDisposableTexture_toSend(intermediates, whatToSend);
	        // Depth/ContentCam/etc. with a null capture would encode to "" and Neo often fails the whole job.
	        if (imageToSend == null && !isForInpaint()){
	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Skipped ControlNet: no control image available for this unit.", false, 4f, false);
	            }
	            return null;
	        }

	        string inputImgStr = TextureTools_SPZ.TextureToBase64(imageToSend);
	        if (string.IsNullOrEmpty(inputImgStr) && !isForInpaint()){
	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Skipped ControlNet: control image encode failed.", false, 4f, false);
	            }
	            return null;
	        }
	        // CustomFile copies are not stored on intermediates — free after encode.
	        if ((whatToSend == WhatImageToSend_CTRLNET.CustomFile
	                || whatToSend == WhatImageToSend_CTRLNET.Cryptomatte)
	            && imageToSend != null){
	            UnityEngine.Object.Destroy(imageToSend);
	        }
	        HowToResizeImg_CTRLNET resizeMode = whatToSend == WhatImageToSend_CTRLNET.CustomFile
	            || whatToSend == WhatImageToSend_CTRLNET.Cryptomatte?
	                                                                            _imgsDisplay._customImg_howResize 
	                                                                          : HowToResizeImg_CTRLNET.ScaleToFit_InnerFit;
	        var wireReq = new ControlNetForgeWire.WireRequest {
	            checkpointName = sdCkpt,
	            controlNetModelName = cnModel,
	            whatToSend = whatToSend,
	            uiPreprocessorModule = _preprocessor != null ? _preprocessor.currPreprocessorName() : "None",
	        };
	        var wire = ControlNetForgeWire.Resolve(wireReq);
		        return new ControlNetUnit_NetworkArgs {
	            enabled = true,
	            image = inputImgStr,
	            resize_mode = ControlNetUnit_ImagesDisplay.HowToResizeImg_tostr(resizeMode),
	            // InstantX Flux Union + Flux.1 fill 16GB; LOW VRAM / sequential CN load is required.
	            low_vram = _lowVRAM_toggle.isOn || keepFluxDepthControl,
	            processor_res = _preprocessor.get_processor_res(),
	            threshold_a = _threshSliders.threshold_A,
	            threshold_b = _threshSliders.threshold_B,
	            model = currModelName(),
	            module = wire.module,
	            union_control_type = wire.unionControlType,
	            type_filter = wire.typeFilter,
	            weight = _controlWeight_slider.value,
	            guidance_start = _startingControl_step.value,
	            guidance_end = _endingControl_step.value,
	            control_mode = ControlMode_tostr(_controlMode),
	        };
	    }

	    /// <summary>Resolve Forge wire fields for diagnostics (same path as generation payload).</summary>
	    public ControlNetForgeWire.WireResult PeekForgeWireForDiagnostics(string checkpointName){
	        return ControlNetForgeWire.Resolve(new ControlNetForgeWire.WireRequest {
	            checkpointName = checkpointName,
	            controlNetModelName = currModelName(),
	            whatToSend = _imgsDisplay != null ? _imgsDisplay._whatImageToSend : WhatImageToSend_CTRLNET.None,
	            uiPreprocessorModule = _preprocessor != null ? _preprocessor.currPreprocessorName() : "None",
	        });
	    }

	    /// <summary>
	    /// Any of the 5+ ControlNet slots can tap Cryptomatte. Records EXR/C=6 routing
	    /// on <paramref name="intermediates"/>; caller must not pack RGB <c>image</c>.
	    /// </summary>
	    public bool IsCryptomatteWhatToSend() =>
	        _imgsDisplay != null && _imgsDisplay._whatImageToSend == WhatImageToSend_CTRLNET.Cryptomatte;

	    public CryptomatteSlotRoute CollectCryptomatteSlotDonor() {
	        int ix = -1;
	        var list = SD_ControlNetsList_UI.instance;
	        if (list != null) {
	            int n = list.numTotalUnitsExisting();
	            for (int i = 0; i < n; ++i) {
	                if (list.GetUnit(i) == this) {
	                    ix = i;
	                    break;
	                }
	            }
	        }
	        return new CryptomatteSlotRoute {
	            unitIndex = ix,
	            packIndex = 1,
	            cameraIndex = -1,
	            strength = _controlWeight_slider != null ? _controlWeight_slider.value : 0.85f,
	            startPercent = _startingControl_step != null ? _startingControl_step.value : 0f,
	            endPercent = _endingControl_step != null ? _endingControl_step.value : 1f,
	            exrFiles = null,
	            previewPath = CryptomatteCapture.LastPreviewPath ?? "",
	            modelPath = currModelName(),
	        };
	    }


	    Texture2D getDisposableTexture_toSend(
	        SD_GenRequestArgs_byproducts intermediates,
	        WhatImageToSend_CTRLNET whatToSend){
	        var cams = UserCameras_MGR.instance != null ? UserCameras_MGR.instance.camTextures : null;
	        switch (whatToSend){
	            case WhatImageToSend_CTRLNET.None:
	                return null;

	            case WhatImageToSend_CTRLNET.Depth:
	                //if depth was already generated while collecting these args,
	                //then just use it instead of creating one more:
	                Texture2D depth =  intermediates.depth_disposableTex;
	                if(depth == null){
	                    if (cams == null) return null;
	                    // Snapshot must match CN preview (_SD_depthCam_RT_R32_contrast); render if payload runs before LateUpdate.
	                    Update_callbacks_MGR.content_depthRender?.Invoke();
	                    depth = cams.GetDisposable_DepthTexture();
	                    intermediates.depth_disposableTex = depth;
	                }
	                return depth;

	            case WhatImageToSend_CTRLNET.Normals:
	                //if view-normals was already generated while collecting these args,
	                //then just use it instead of creating one more:
	                Texture2D normals =  intermediates.viewNormals_disposableTex;
	                if(normals == null){
	                    if (cams == null) return null;
	                    normals = cams.GetDisposable_NormalsTexture();
	                    intermediates.viewNormals_disposableTex = normals;
	                }
	                return normals;

	            case WhatImageToSend_CTRLNET.VertexColors:
	                //if texture was already generated while collecting these args,
	                //then just use it instead of creating one more:
	                Texture2D tex =  intermediates.vertexColors_disposableTex;
	                if(tex == null){
	                    if (cams == null) return null;
	                    tex = cams.GetDisposable_VertexColorsTexture();
	                    intermediates.vertexColors_disposableTex = tex;
	                }
	                return tex;

	            case WhatImageToSend_CTRLNET.ContentCam:
	                //if texture was already generated while collecting these args,
	                //then just use it instead of creating one more:
	                Texture2D viewTex =  intermediates.usualView_disposableTexture;
	                if(viewTex == null){
	                    if (cams == null) return null;
	                    viewTex = cams.GetDisposable_ContentCamTexture(applyInpaintColorLayer: true);
	                    intermediates.usualView_disposableTexture = viewTex;
	                }
	                return viewTex;

	            case WhatImageToSend_CTRLNET.CustomFile:
	                //NOTICE: not storing to intermediates, because each CTRLNet might have its own custom img.
	                return _imgsDisplay.GetCustomImg_sysFile_disposableCpy();

	            case WhatImageToSend_CTRLNET.Cryptomatte:
	                return _imgsDisplay.GetCryptomattePreview_disposableCpy();

	            default:
	                Debug.LogError("unknown WhatImageToSend type");
	                break;
	        }
	        return null;
	    }


	    void OnControlModeToggle(bool isOn, ControlMode mode){
	        if(!isOn){ return; }
	        _controlMode = mode;
	        RefreshBoundChromeSelection();
	    }


	    void OnOpenCloseSelf(bool isOpen){
	        if (_headerMenu_go != null)
	            _headerMenu_go.SetActive(isOpen);
	        if (isOpen)
	            RefreshBoundChromeSelection();
	    }
    
	    void OnHeaderButton(){
	        if(_isForPreviewOnly){ return; }//ignore collapsing, always keep expanded.
	        _collapsableSection.OpenCloseSelf();
	    }
     

	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyThemeTokens;
	        if (_lowVRAM_toggle != null)
	            _lowVRAM_toggle.onValueChanged.RemoveListener(OnLowVramChromeChanged);
	    }


	    void Awake(){
	        if(!_wasCreatedViaLoad){ InitCollapsableSection(isFromAwake:true); }

	        if (_balanced_toggle != null)
	            _balanced_toggle.onValueChanged.AddListener( (isOn)=>OnControlModeToggle(isOn,ControlMode.Balanced) );
	        if (_promptImportant_toggle != null)
	            _promptImportant_toggle.onValueChanged.AddListener( (isOn)=>OnControlModeToggle(isOn,ControlMode.MyPromptMoreImportant) );
	        if (_ctrlNetImportant_toggle != null)
	            _ctrlNetImportant_toggle.onValueChanged.AddListener( (isOn)=>OnControlModeToggle(isOn,ControlMode.CtrlNetMoreImportant) );
	        if (_lowVRAM_toggle != null)
	            _lowVRAM_toggle.onValueChanged.AddListener(OnLowVramChromeChanged);

	        SpzUiThemeOps.ThemeChanged += ApplyThemeTokens;
	        ApplyThemeTokens();
	    }

	    void OnEnable() {
	        ApplyThemeTokens();
	    }

	    void OnLowVramChromeChanged(bool _) {
	        RefreshBoundChromeSelection();
	    }

	    /// <summary>Re-tint flat toggle cells after P/B/C/LOW selection changes.</summary>
	    public void RefreshBoundChromeSelection() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(transform);
	            _preprocessor?.ApplyThemeTokens();
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        ThemeHeaderModeToggles(t);
	        // Non-header toggles are real checkboxes (resize/context) — never ThemeFlatToggleCell
	        // (that hides Checkmark glyphs and undoes ApplyThemeTokens checkbox silo).
	        // Preprocessor res radios are bevel chips — owned by ControlnetPreprocessor_UI.
	        foreach (var toggle in GetComponentsInChildren<Toggle>(true)) {
	            if (toggle == null || IsHeaderModeToggle(toggle)) continue;
	            if (_preprocessor != null && _preprocessor.OwnsResToggle(toggle)) continue;
	            ThemeCheckboxToggle(toggle, t);
	        }
	        _preprocessor?.ApplyThemeTokens();
	    }

	    /// <summary>
	    /// Nomad flat chrome for ControlNet unit shell: header, P/B/C/LOW, fields, labels, dials.
	    /// Leaves preview RawImage content untouched (domain texture, not chrome).
	    /// </summary>
	    void ApplyThemeTokens() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(transform);
	            // Preprocessor res chip/slideOut are ownership roots — may sit outside unit transform.
	            _preprocessor?.ApplyThemeTokens();
	            _downloadHelper?.ApplyThemeTokens();
	            // Restore can replay a snapshotted full-bar remove face. Re-chip it after.
	            EnsureRemoveSlotButton();
	            return;
	        }
	        var t = SpzUiThemeOps.Active;

	        if (_mainHeaderImage != null) {
	            SpzUiThemeOps.ApplyBoundChromeGraphic(_mainHeaderImage, t.tabActive);
	            SpzUiThemeOps.ApplyRoundedControlSprite(_mainHeaderImage, markEligible: true);
	            _mainHeaderImage.preserveAspect = false;
	        }

	        // Prefab: "header (text)" is an earlier sibling of "invis surface (button)".
	        // ApplyBoundChromeSelectable SolidSquare fill made that hit surface opaque and covered the title.
	        // Keep the ribbon face transparent (raycast only); bar color comes from _mainHeaderImage.
	        if (_headerRibbon_button != null) {
	            SpzUiThemeOps.EnsureSelectableHitFace(_headerRibbon_button);
	            if (_headerRibbon_button.targetGraphic != null) {
	                var face = _headerRibbon_button.targetGraphic;
	                SpzUiThemeOps.SnapshotAuthoredGraphicForTheme(face);
	                Color c = face.color;
	                face.color = new Color(c.r, c.g, c.b, 0f);
	                face.raycastTarget = true;
	            }
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(_headerRibbon_button);
	        }

	        // After hit-surface wiring so SetAsLastSibling keeps glyphs above the ribbon.
	        ThemeControlNetUnitTitle(t);
	        EnsureRemoveSlotButton();

	        ThemeHeaderModeToggles(t);

	        if (_contents != null) {
	            var contentsImg = _contents.GetComponent<Image>();
	            if (contentsImg != null)
	                SpzUiThemeOps.ApplyBoundChromeGraphic(contentsImg, t.panelBg);
	        }
	        var rootImg = GetComponent<Image>();
	        if (rootImg != null)
	            SpzUiThemeOps.ApplyBoundChromeGraphic(rootImg, t.panelBg);

	        // Role matrix aligns Nomad with traditional CN chrome (dropdowns, buttons, dials).
	        // Download slide owned by ControlNetUnit_DownloadHelper — SkipDownloadSlides avoids dual ThemeChanged.
	        SpzUiThemeOps.ApplyBoundChromeRolesUnder(transform, new SpzUiThemeRoleMatrixOptions {
	            CompactLooseLabels = false,
	            SkipDownloadSlides = true,
	            Exclude = c => {
	                if (ReferenceEquals(c, _headerRibbon_button)) return true;
	                if (c != null && c.gameObject != null
	                    && c.gameObject.name == SD_ControlNetsList_UI.RemoveControlNetSlotButtonName)
	                    return true;
	                if (c is TextMeshProUGUI tmp && ReferenceEquals(tmp, _mainHeader)) return true;
	                if (c is Toggle tog) {
	                    if (IsHeaderModeToggle(tog)) return true;
	                    if (_preprocessor != null && _preprocessor.OwnsResToggle(tog)) return true;
	                }
	                return false;
	            },
	        });
	        _downloadHelper?.ApplyThemeTokens();
	        // Loose field captions (weight/start/end) — ReadableBody, not Compact truncate crowding dials.
	        foreach (var tmp in GetComponentsInChildren<TextMeshProUGUI>(true)) {
	            if (tmp == null) continue;
	            if (ReferenceEquals(tmp, _mainHeader)) continue;
	            if (tmp.GetComponentInParent<CircleSlider_Snapping_UI>(true) != null) continue;
	            if (tmp.GetComponentInParent<TMP_Dropdown>(true) != null) continue;
	            if (tmp.GetComponentInParent<Toggle>(true) != null) continue;
	            if (tmp.GetComponentInParent<Button>(true) != null) continue;
	            if (tmp.GetComponentInParent<SlideOut_Widget_UI>(true) != null) continue;
	            SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, 11f);
	            tmp.raycastTarget = false;
	        }

	        // Checkbox silo for resize/context (matrix used ThemeCheckboxToggle without ReadableBody labels —
	        // re-assert label ReadableBody for non-header toggles owned here).
	        foreach (var toggle in GetComponentsInChildren<Toggle>(true)) {
	            if (toggle == null || IsHeaderModeToggle(toggle)) continue;
	            if (_preprocessor != null && _preprocessor.OwnsResToggle(toggle)) continue;
	            ThemeCheckboxToggle(toggle, t);
	        }

	        _preprocessor?.ApplyThemeTokens();
	        EnsureRemoveSlotButton();
	    }

	    /// <summary>
	    /// Collapsed unit bars must show "ControlNet N". StripLabel metrics are for vertical workflow
	    /// stacks — not wide CTRL headers. Title must draw above the transparent header hit surface.
	    /// </summary>
	    void ThemeControlNetUnitTitle(SpzUiThemeOps.ThemeTokens t) {
	        if (_mainHeader == null) return;
	        // Unhide if a prior theme path disabled the Graphic.
	        var hidden = _mainHeader.GetComponent<SpzUiThemeHiddenGraphic>();
	        if (hidden != null) {
	            _mainHeader.enabled = true;
	            if (Application.isPlaying)
	                Destroy(hidden);
	            else
	                DestroyImmediate(hidden);
	        }
	        if (!_mainHeader.gameObject.activeSelf)
	            _mainHeader.gameObject.SetActive(true);
	        _mainHeader.enabled = true;
	        if (string.IsNullOrWhiteSpace(_mainHeader.text))
	            _mainHeader.text = "ControlNet " + transform.GetSiblingIndex();
	        // Capture authored size once — EnsureDesignFontPt(14) permanently rewrote designPt so Leave
	        // SPZ could never recover the prefab ~23pt title.
	        float authoredPt = _mainHeader.fontSize > 0.05f ? _mainHeader.fontSize : 14f;
	        SpzUiThemeOps.ResolveOrCaptureDesignFontPt(_mainHeader, authoredPt);
	        SpzUiThemeOps.ApplyBoundChromeTmp(_mainHeader, t.textPrimary, authoredPt);
	        // Nomad compact display in the masked header strip (Grid/CTRL litmus) — do not overwrite designPt.
	        _mainHeader.fontSize = 14f * Mathf.Clamp(SpzUiThemeOps.Active.fontScale, SpzUiThemeOps.ScaleTokenMin, SpzUiThemeOps.ScaleTokenMax);
	        // Mild tracking — keep title inside the masked header strip (Grid/CTRL litmus).
	        _mainHeader.characterSpacing = 2f;
	        _mainHeader.overflowMode = TextOverflowModes.Overflow;
	        _mainHeader.raycastTarget = false;
	        // Prefab sibling order: title then opaque-capable hit surface — draw title last.
	        _mainHeader.transform.SetAsLastSibling();
	        try {
	            _mainHeader.UpdateMeshPadding();
	            _mainHeader.ForceMeshUpdate(ignoreActiveState: true);
	        }
	        catch (System.Exception) { /* headless TMP */ }
	    }

	    void ThemeHeaderModeToggles(SpzUiThemeOps.ThemeTokens t) {
	        ThemeFlatToggleCell(_promptImportant_toggle, t); // P
	        ThemeFlatToggleCell(_balanced_toggle, t);         // B
	        ThemeFlatToggleCell(_ctrlNetImportant_toggle, t); // C
	        ThemeFlatToggleCell(_lowVRAM_toggle, t);          // LOW
	    }

	    bool IsHeaderModeToggle(Toggle toggle) {
	        return ReferenceEquals(toggle, _balanced_toggle)
	            || ReferenceEquals(toggle, _promptImportant_toggle)
	            || ReferenceEquals(toggle, _ctrlNetImportant_toggle)
	            || ReferenceEquals(toggle, _lowVRAM_toggle);
	    }

	    /// <summary>
	    /// Flat dark cell (no lime/cyan bevel plate). Selected = subtle accent mix; letter stays reverse-out.
	    /// Header P/B/C/LOW only — routes through <see cref="SpzUiThemeOps.ThemeFlatToolToggle"/> (face raycast litmus).
	    /// </summary>
	    static void ThemeFlatToggleCell(Toggle toggle, SpzUiThemeOps.ThemeTokens t) {
	        if (toggle == null) return;
	        Color fill = toggle.isOn
	            ? Color.Lerp(t.controlBg, t.accent, 0.14f)
	            : t.controlBg;
	        SpzUiThemeOps.ThemeFlatToolToggle(toggle, fill, t.accent, t.textPrimary);
	    }

	    /// <summary>Context-menu / resize checkboxes — keep ON glyph; tint success.</summary>
	    static void ThemeCheckboxToggle(Toggle toggle, SpzUiThemeOps.ThemeTokens t) {
	        if (toggle == null) return;
	        SpzUiThemeOps.ThemeCheckboxToggle(toggle, t.controlBg, t.accent, t.success);
	        foreach (var tmp in toggle.GetComponentsInChildren<TextMeshProUGUI>(true)) {
	            if (tmp == null) continue;
	            SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, 12f);
	        }
	    }


	    //either via Awake() or Load(), or both. (order might change depending if gameObj is active or not)
	    void InitCollapsableSection(bool isFromAwake, bool isPreferOpen=false){ 
        
	        _headerRibbon_button.onClick.RemoveAllListeners();
	        _headerRibbon_button.onClick.AddListener( OnHeaderButton );

	        _collapsableSection.onOpenOrClose -= OnOpenCloseSelf;
	        _collapsableSection.onOpenOrClose += OnOpenCloseSelf;

	        RefreshSlotHeader();
	        //check if wasn't spawned by loading a project-save file:
	        if(isFromAwake){
	            //only first unit is opened. Rest start collapsed.
	            //The add-slot button can sit in front of a newly spawned unit, so "first" means
	            //no earlier ControlNet unit, not sibling index 0.
	            bool isFirst = true;
	            if (transform.parent != null) {
	                int mine = transform.GetSiblingIndex();
	                for (int s = 0; s < mine; s++) {
	                    if (transform.parent.GetChild(s).GetComponent<ControlNetUnit_UI>() != null) {
	                        isFirst = false;
	                        break;
	                    }
	                }
	            }
	            _collapsableSection.OpenOrCloseSelf( isFirst, dur:0 );
	        }else{
	            _collapsableSection.OpenOrCloseSelf( isPreferOpen, dur:0 );
	        }
	    }


	    public void OnRefresh_WebuiInfo_Complete(){
	        bool isNeedDownloadMandatoryModel;
	        _dropdowns.OnRefreshInfo_Complete( out isNeedDownloadMandatoryModel );
	        _downloadHelper?.OnRefreshInfoComplete( isNeedDownloadMandatoryModel );
	    }

   
	    public void Save(int ix, ControlNetUnit_SL unit_sl, string dataDir){

	        unit_sl.isEnabled = isActivated;

	        _preprocessor.Save(unit_sl);

	        unit_sl.isLowVram = _lowVRAM_toggle.isOn;
	        //for "Control Mode": https://github.com/Mikubill/sd-webui-controlnet/wiki/API#controlnetunitrequest-json-object
	        unit_sl.controlMode =  _controlMode.ToString();
        
	        unit_sl.controlWeight = _controlWeight_slider.value;
	        unit_sl.startingControl_step = _startingControl_step.value;
	        unit_sl.endingControl_step = _endingControl_step.value;

	        _dropdowns.Save(unit_sl);
	        _imgsDisplay.Save(ix, unit_sl, dataDir);
	    }

    
	    public void Load(ControlNetUnit_SL unit_sl, string dataDir){
	        _wasCreatedViaLoad = true;

	        InitCollapsableSection(isFromAwake:false, isPreferOpen:unit_sl.isEnabled);

	        _preprocessor.Load(unit_sl);
	        Load_ControlMode(unit_sl);

	        _lowVRAM_toggle.isOn =  unit_sl.isLowVram;
	        _controlWeight_slider.SetSliderValue( unit_sl.controlWeight, true);
	        _startingControl_step.SetSliderValue( unit_sl.startingControl_step, true);
	        _endingControl_step.SetSliderValue( unit_sl.endingControl_step, true);

	        _dropdowns.Load(unit_sl);
	        _imgsDisplay.Load(unit_sl, dataDir);
	        RefreshSlotHeader();
	        ApplyThemeTokens();
	    }


	    void Load_ControlMode( ControlNetUnit_SL unit_sl ){
	        object parsedMode;
	        bool parsed = Enum.TryParse( typeof(ControlMode), unit_sl.controlMode, out parsedMode);
	        ControlMode mode = parsed? (ControlMode)parsedMode : ControlMode.Balanced;
	        switch (mode){
	            case ControlMode.Balanced: _balanced_toggle.isOn = true; break;
	            case ControlMode.MyPromptMoreImportant: _promptImportant_toggle.isOn = true; break;
	            case ControlMode.CtrlNetMoreImportant: _ctrlNetImportant_toggle.isOn = true; break;
	            default: Debug.Log("unknown ControlMode type"); break;
	        }
	    }

	}
}//end namespace
