using System.Collections.Generic;
using UnityEngine;


namespace spz {

	public class SD_Generate_PayloadMaker : MonoBehaviour{
    
	    public void Create_txt2img_payload( out SD_txt2img_payload payload_,
	                                        out SD_GenRequestArgs_byproducts intermediates_,
	                                        bool isMakingBackgrounds = false){
	        var input = SD_InputPanel_UI.instance;
	        var prompts = StableDiffusion_Prompts_UI.instance;
	        intermediates_ = new SD_GenRequestArgs_byproducts();
	        payload_ = null;
	        if (input == null || prompts == null
	            || input.sampleSteps_slider == null || input.CFG_scale_slider == null
	            || input.seed_intField == null){
	            Viewport_StatusText.instance?.ShowStatusText(
	                "txt2img aborted: SD input panel or prompts are not ready.", false, 5f, false);
	            return;
	        }
	        string samplerName = input.samplers?.value?.name??"";
	        string scheduler = input.scheduler?.value?.name??"";

	        string positivePrompt = prompts.positivePrompt;
	        string negativePrompt = prompts.negativePrompt;
	        PostProcess_Prompt(ref positivePrompt, ref negativePrompt);
	        // RefControl Depth LoRA: begin trace first so attach cannot wipe LoRA keys.
	        if (!isMakingBackgrounds && StableDiffusion_Hub.IsActiveCheckpointKlein()){
	            KleinStructureTrace.BeginRequest();
	            SD_KleinStructureChannel.AppendRefControlToPrompt(ref positivePrompt);
	        }

	        payload_ = new SD_txt2img_payload{
	            prompt = positivePrompt,
	            negative_prompt = negativePrompt,
	            sampler_name = samplerName,
	            scheduler = scheduler,
	            batch_size = Mathf.RoundToInt(input.batch_size),
	            n_iter = Mathf.RoundToInt(input.batch_count),
	            steps = Mathf.RoundToInt(input.sampleSteps_slider.value),
	            cfg_scale = input.CFG_scale_slider.value,
	            width = Mathf.RoundToInt(input.width),
	            height = Mathf.RoundToInt(input.height),
	            seed = input.seed_intField.recentVal > 0 ? input.seed_intField.recentVal : UnityEngine.Random.Range(0, int.MaxValue),//manual (not -1), so we can show it in our icon instead of -1.

	            //webui also wants tiling to be enabled via SD_Options, that are sent separately.
	            //This has to be sent too though (else tiling might remain enabled at current webui version, May 2024)
	            tiling = SD_WorkflowOptionsRibbon_UI.instance != null
	                && SD_WorkflowOptionsRibbon_UI.instance.isTileable,

	            // Nov 2024: Turned off, - user will manually press x2 and x4 to upscale images using the img2extra url.
	            //   refiner_checkpoint = SD_Refiner.instance.selectedModel_name,
	            //   refiner_switch_at = SD_Refiner.instance.switchAt01,
	            //   enable_hr = SD_Upscalers.instance.selectedUpscaler_name != "",
	            //   hr_upscaler = SD_Upscalers.instance.selectedUpscaler_name,
	            //   hr_sampler_name = samplerName, //same as the base-model sampler. https://github.com/AUTOMATIC1111/stable-diffusion-webui/issues/8587#issuecomment-1468865769
	            //   hr_scale = SD_Upscalers.instance.upscaleBy,
	            //   hr_second_pass_steps = SD_Upscalers.instance.highresSteps,
	            //   denoising_strength = SD_Upscalers.instance.denoiseStrength,

	            alwayson_scripts = new Dictionary<string,AlwaysOn_Value>(),
	        };
	        ApplyFlux1ForgeSamplingGuards(payload_, isMakingBackgrounds);

	        // Forced-txt2img families (Klein / InstantX / Flux.2 / Anima) keep the real inpaint
	        // screen mask so bake / Soft Inpaint / redo / isolation do not overwrite finished regions.
	        int tw = payload_.width;
	        int th = payload_.height;
	        bool kleinGenArt = !isMakingBackgrounds && StableDiffusion_Hub.IsActiveCheckpointKlein();
	        var workflow = WorkflowRibbon_UI.instance;
	        string sdCkpt = input.models != null ? input.models.selectedModel_name : null;
	        bool captureInpaintBakeMask = SD_KleinStructureChannel.ShouldCaptureInpaintBakeMaskForTxt2img(
	            isMakingBackgrounds,
	            sdCkpt,
	            workflow != null && workflow.isMode_using_img2img(),
	            workflow != null ? workflow.currentMode() : WorkflowRibbon_CurrMode.ProjectionsMasking);

	        if (captureInpaintBakeMask){
	            CaptureKleinTxt2imgInpaintBakeMask(intermediates_);
	            // Required capture that failed used to continue as unconstrained txt2img — bake then
	            // overwrote finished regions with solid-white projection. Abort like structure attach.
	            if (!intermediates_.kleinTxt2imgInpaintBakeMask){
	                intermediates_.kleinStructureAttachFailed = true;
	                if (Viewport_StatusText.instance != null){
	                    Viewport_StatusText.instance?.ShowStatusText(
	                        "Gen Art aborted: inpaint bake mask unavailable.", false, 5f, false);
	                }
	            }
	        } else if (tw > 0 && th > 0){
	            intermediates_.screenSpaceMask_NE_disposableTex =
	                TextureTools_SPZ.CreateSolidColorRGBA32(tw, th, Color.white);
	            intermediates_.screenSpaceMask_WE_disposableTex =
	                TextureTools_SPZ.CreateSolidColorRGBA32(tw, th, Color.white);
	        }
       
	        ControlNetForgeTrace.BeginRequest();
	        // Flux.2 Klein Gen Art: mesh depth → ImageStitch structure (not Fun-Union CN).
	        // Skip controlnet alwayson when Klein — CN models are None / family-mismatched.
	        if (!kleinGenArt){
	            ControlNet_NetworkArgs ctrlNets_args = SD_ControlNetsList_UI.instance != null
	                ? SD_ControlNetsList_UI.instance.GetArgs_forGenerationRequest(intermediates_) : null;
	            if (ctrlNets_args != null && ctrlNets_args.args != null && ctrlNets_args.args.Length > 0) {
	                payload_.alwayson_scripts.Add("controlnet", ctrlNets_args);//https://github.com/Mikubill/sd-webui-controlnet/wiki/API#examples-1
	            } else if (!isMakingBackgrounds
	                       && !Connection_MGR.is_cloud_inference
	                       && (SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(
	                               SD_InputPanel_UI.instance?.models?.selectedModel_name)
	                           || SD_OptionsPacket.CheckpointLooksFlux2Dev(
	                               SD_InputPanel_UI.instance?.models?.selectedModel_name)
	                           || SD_OptionsPacket.CheckpointLooksAnima(
	                               SD_InputPanel_UI.instance?.models?.selectedModel_name))) {
	                intermediates_.forgeControlNetAttachFailed = true;
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Gen Art aborted: ControlNet did not attach (Depth image / expanded unit).",
	                    false, 6f, false);
	            }
	        } else {
	            SD_ControlNetsList_UI.instance?.AppendCryptomatteSlotRoutes(intermediates_);
	            // Still heal Fun-Union / family mismatch to None so UI matches skipped CN alwayson.
	            SD_ControlNetsList_UI.instance?.TryHealFamilyMismatchedModels();
	            if (!SD_KleinStructureChannel.TryAttachMeshDepthStructure(
	                    payload_.alwayson_scripts, intermediates_, "txt2img", "txt2img_noise")){
	                intermediates_.kleinStructureAttachFailed = true;
	                // Style-missing path already shows a specific status; avoid a misleading depth-only message.
	                if (Viewport_StatusText.instance != null
	                    && !string.Equals(KleinStructureTrace.LastRejectReason, "style_ref_missing",
	                        System.StringComparison.Ordinal)){
	                    Viewport_StatusText.instance?.ShowStatusText(
	                        "Klein Gen Art aborted: mesh depth structure channel unavailable.", false, 5f, false);
	                }
	            } else {
	                KleinStructureTrace.Set("bake_allowed", true);
	            }
	        }
	        // Leftover Klein ImageStitch enable+refs apply on Kontext, Qwen-Edit, Klein, and Wan.
	        // Klein attach already wrote the key; otherwise send a disabled unit.
	        SD_KleinStructureChannel.EnsureOffUnlessAttached(payload_.alwayson_scripts);
	    }

	    void ApplyFlux1ForgeSamplingGuards(SD_txt2img_payload payload, bool isMakingBackgrounds){
	        if (payload == null) return;
	        string ckpt = SD_InputPanel_UI.instance?.models?.selectedModel_name;
	        int steps = payload.steps;
	        float cfg = payload.cfg_scale;
	        string sampler = payload.sampler_name;
	        string scheduler = payload.scheduler;
	        bool flow = SD_OptionsPacket.TryUseFlowFamilySampler(ckpt, ref sampler, ref scheduler);
	        bool flux1 = SD_OptionsPacket.TryClampFlux1ForgeSampling(ckpt, ref steps, ref cfg);
	        bool flux2 = !flux1 && SD_OptionsPacket.TryClampFlux2ForgeSampling(ckpt, ref steps, ref cfg);
	        bool anima = !flux1 && !flux2 && SD_OptionsPacket.TryClampAnimaForgeSampling(ckpt, ref steps, ref cfg);
	        bool krea = !flux1 && !flux2 && !anima && SD_OptionsPacket.TryClampKrea2ForgeSampling(ckpt, ref steps, ref cfg);
	        bool klein = !flux1 && !flux2 && !anima && !krea && SD_OptionsPacket.TryClampKleinForgeSampling(ckpt, ref steps, ref cfg);
	        bool turboDit = !flux1 && !flux2 && !anima && !krea && !klein
	            && SD_OptionsPacket.TryClampTurboDitForgeSampling(ckpt, ref steps, ref cfg);
	        if (!flux1 && !flux2 && !anima && !krea && !klein && !turboDit && !flow) return;
	        payload.steps = steps;
	        payload.cfg_scale = cfg;
	        ApplyClampedSamplingToUi(steps, cfg);
	        if (flow){
	            payload.sampler_name = sampler;
	            payload.scheduler = scheduler;
	            ApplyFlux1FlowSamplerToUi(sampler, scheduler);
	        }
	        Viewport_StatusText.instance?.ShowStatusText(
	            flux1 || flux2 || anima || krea || klein || turboDit
	                ? ClampedSamplingMessage(cfg, steps, flux1, flux2, krea, klein, turboDit)
	                : FlowFamilySamplerMessage(ckpt),
	            false, 5f, false);
	    }

	    static string FlowFamilySamplerMessage(string checkpointName){
	        string family = "FLUX.1";
	        if (SD_OptionsPacket.CheckpointLooksKrea2(checkpointName)
	            || SD_OptionsPacket.CheckpointLooksQwenImage(checkpointName)) family = "Qwen";
	        else if (SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName)) family = "Klein";
	        else if (SD_OptionsPacket.CheckpointLooksAnima(checkpointName)) family = "Anima";
	        else if (SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName)) family = "FLUX.2";
	        else if (SD_OptionsPacket.CheckpointLooksZImage(checkpointName)) family = "Z-Image";
	        else if (SD_OptionsPacket.CheckpointLooksWan(checkpointName)) family = "Wan";
	        return family + " sampling sent as Euler / Simple. DPM++ 2M is an SDXL sampler and locks the depth image.";
	    }

	    static string ClampedSamplingMessage(float cfg, int steps,
	        bool flux1, bool flux2, bool krea, bool klein, bool turboDit){
	        string family = flux1 ? "FLUX.1"
	            : flux2 ? "FLUX.2"
	            : krea ? "Krea-2"
	            : klein ? "Klein"
	            : turboDit ? "DiT turbo"
	            : "Anima";
	        return family + $" sampling sent as CFG {cfg:0.#} / {steps} steps (UI leftover sliders ignored).";
	    }

	    static void ApplyClampedSamplingToUi(int steps, float cfg){
	        var panel = SD_InputPanel_UI.instance;
	        if (panel == null) return;
	        using (SdAdaptiveModelStack.SuppressUserAdjust()){
	            panel.sampleSteps_slider?.SetSliderValue(steps, true);
	            panel.CFG_scale_slider?.SetSliderValue(cfg, true);
	        }
	    }

	    static void ApplyFlux1FlowSamplerToUi(string sampler, string scheduler){
	        using (SdAdaptiveModelStack.SuppressUserAdjust()){
	            SD_Samplers.instance?.TrySelectSamplerByName(sampler, out _, out _, exactOnly: true);
	            SD_Scheduler.instance?.TrySelectSchedulerByName(scheduler, out _, out _, exactOnly: true);
	        }
	    }

	    void ApplyFlux1ForgeSamplingGuards(SD_img2img_payload payload, bool isMakingBackgrounds){
	        if (payload == null) return;
	        string ckpt = SD_InputPanel_UI.instance?.models?.selectedModel_name;
	        int steps = payload.steps;
	        float cfg = payload.cfg_scale;
	        string sampler = payload.sampler_name;
	        string scheduler = payload.scheduler;
	        bool flow = SD_OptionsPacket.TryUseFlowFamilySampler(ckpt, ref sampler, ref scheduler);
	        bool flux1 = SD_OptionsPacket.TryClampFlux1ForgeSampling(ckpt, ref steps, ref cfg);
	        bool flux2 = !flux1 && SD_OptionsPacket.TryClampFlux2ForgeSampling(ckpt, ref steps, ref cfg);
	        bool anima = !flux1 && !flux2 && SD_OptionsPacket.TryClampAnimaForgeSampling(ckpt, ref steps, ref cfg);
	        bool krea = !flux1 && !flux2 && !anima && SD_OptionsPacket.TryClampKrea2ForgeSampling(ckpt, ref steps, ref cfg);
	        bool klein = !flux1 && !flux2 && !anima && !krea && SD_OptionsPacket.TryClampKleinForgeSampling(ckpt, ref steps, ref cfg);
	        bool turboDit = !flux1 && !flux2 && !anima && !krea && !klein
	            && SD_OptionsPacket.TryClampTurboDitForgeSampling(ckpt, ref steps, ref cfg);
	        if (!flux1 && !flux2 && !anima && !krea && !klein && !turboDit && !flow) return;
	        payload.steps = steps;
	        payload.cfg_scale = cfg;
	        ApplyClampedSamplingToUi(steps, cfg);
	        if (flow){
	            payload.sampler_name = sampler;
	            payload.scheduler = scheduler;
	            ApplyFlux1FlowSamplerToUi(sampler, scheduler);
	        }
	        Viewport_StatusText.instance?.ShowStatusText(
	            flux1 || flux2 || anima || krea || klein || turboDit
	                ? ClampedSamplingMessage(cfg, steps, flux1, flux2, krea, klein, turboDit)
	                : FlowFamilySamplerMessage(ckpt),
	            false, 5f, false);
	    }

	    /// <summary>Same payload path for traditional (single buffer) and layer system: prompt from UI, init = what's visible (composite), mask from same, denoising = redo slider. SD receives all of this and runs the full diffusion so the model generalizes from the prompt and init, not just copying the init.</summary>
	    public void Create_img2img_payload( bool isMakingBackgrounds,  out SD_img2img_payload payload_, 
	                                        out SD_GenRequestArgs_byproducts intermediates_ ){
	        Texture2D screenMask_skipAntiEdge;
	        Texture2D screenMask_withAntiEdge;
	        Texture2D viewTex;
	        InpaintingFill inpaint_fill;
	        float denoise_strength;
	        img2img_GetTextures_andFill( forceFullWhiteMask:isMakingBackgrounds,  out screenMask_skipAntiEdge, out screenMask_withAntiEdge,
	                                     out viewTex, out inpaint_fill, out denoise_strength);

	        // Dedicated Klein init abort leaves viewTex null — do not encode empty / ContentCam-substitute.
	        if (viewTex == null){
	            if (screenMask_skipAntiEdge != null){ UnityEngine.Object.Destroy(screenMask_skipAntiEdge); screenMask_skipAntiEdge = null; }
	            if (screenMask_withAntiEdge != null){ UnityEngine.Object.Destroy(screenMask_withAntiEdge); screenMask_withAntiEdge = null; }
	            intermediates_ = new SD_GenRequestArgs_byproducts{
	                screenSpaceMask_NE_disposableTex = null,
	                screenSpaceMask_WE_disposableTex = null,
	                usualView_disposableTexture = null,
	            };
	            payload_ = new SD_img2img_payload{
	                width = 0, height = 0,
	                init_images = new string[]{ "" },
	                mask = "",
	                alwayson_scripts = new Dictionary<string,AlwaysOn_Value>(),
	            };
	            return;
	        }

	        // Background / full-white mask paths keep WebUI default (inpaint inside mask). User toggle applies to main viewport img2img only.
	        int inpaintMaskInvert01 = InpaintMaskIsolation.WebUiInvertFlag(
	            isMakingBackgrounds,
	            Settings_MGR.instance != null && Settings_MGR.instance.get_sd_inpaintingMaskInvert());
	        // The depth plate uses a full-white mask. Invert would mean "edit outside the mask",
	        // which is nothing, so the server returns the gray depth image unchanged.
	        if (!isMakingBackgrounds && StableDiffusion_Hub.IsKrea2DepthGenArt())
	            inpaintMaskInvert01 = 0;

	        var input = SD_InputPanel_UI.instance;
	        if (input == null){
	            intermediates_ = new SD_GenRequestArgs_byproducts{
	                screenSpaceMask_NE_disposableTex = screenMask_skipAntiEdge,
	                screenSpaceMask_WE_disposableTex = screenMask_withAntiEdge,
	                usualView_disposableTexture = viewTex,
	            };
	            payload_ = new SD_img2img_payload{
	                width = 0, height = 0,
	                init_images = new string[]{ "" },
	                mask = "",
	                alwayson_scripts = new Dictionary<string,AlwaysOn_Value>(),
	            };
	            if (Viewport_StatusText.instance != null)
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "img2img aborted: SD input panel not ready.", false, 5f, false);
	            return;
	        }

	        int outW = Mathf.RoundToInt(input.width);
	        int outH = Mathf.RoundToInt(input.height);
	        if (outW <= 0 || outH <= 0){
	            if (viewTex != null){ UnityEngine.Object.Destroy(viewTex); viewTex = null; }
	            if (screenMask_skipAntiEdge != null){
	                UnityEngine.Object.Destroy(screenMask_skipAntiEdge);
	                screenMask_skipAntiEdge = null;
	            }
	            if (screenMask_withAntiEdge != null){
	                UnityEngine.Object.Destroy(screenMask_withAntiEdge);
	                screenMask_withAntiEdge = null;
	            }
	            intermediates_ = new SD_GenRequestArgs_byproducts{
	                screenSpaceMask_NE_disposableTex = null,
	                screenSpaceMask_WE_disposableTex = null,
	                usualView_disposableTexture = null,
	            };
	            payload_ = new SD_img2img_payload{
	                width = 0, height = 0,
	                init_images = new string[]{ "" },
	                mask = "",
	                alwayson_scripts = new Dictionary<string,AlwaysOn_Value>(),
	            };
	            if (Viewport_StatusText.instance != null)
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "img2img aborted: invalid width/height in SD input panel.", false, 5f, false);
	            return;
	        }
	        // Pre-Neo / SD1.5 path: keep ContentCam + masks at native capture size for projection.
	        // Neo only needs matching init/mask *encode* sizes — see PrepareImg2ImgEncodePair below.
	        if (viewTex != null && screenMask_skipAntiEdge == null)
	            screenMask_skipAntiEdge = TextureTools_SPZ.CreateSolidColorRGBA32(
	                viewTex.width, viewTex.height, Color.white);

	        intermediates_ =  new SD_GenRequestArgs_byproducts{
	            screenSpaceMask_NE_disposableTex = screenMask_skipAntiEdge,
	            screenSpaceMask_WE_disposableTex = screenMask_withAntiEdge,//so that we can use it later, during projections etc.
	            usualView_disposableTexture   = viewTex,
	            inpainting_mask_invert = inpaintMaskInvert01,
	        };
	        intermediates_.StampIsolationDecisionFromSettings();
	        // Projection bakes where WE is white. The API mask stays the brush (NE + inpainting_mask_invert).
	        // Complement WE when the generated pixels sit outside the brush (WebUI invert, or the post-SD flip
	        // while strict isolation is actually rewriting the result).
	        if (InpaintMaskIsolation.ProjectionMaskShouldComplement(
	                inpaintMaskInvert01 != 0,
	                intermediates_.isolationFlipAtRequest,
	                intermediates_.strictIsolationAtRequest))
	            InvertScreenMaskRgbInPlace(screenMask_withAntiEdge);
        
	        string positivePrompt = StableDiffusion_Prompts_UI.instance != null
	            ? StableDiffusion_Prompts_UI.instance.positivePrompt : "";
	        string negativePrompt = StableDiffusion_Prompts_UI.instance != null
	            ? StableDiffusion_Prompts_UI.instance.negativePrompt : "";
	        PostProcess_Prompt(ref positivePrompt, ref negativePrompt);
	        if (!isMakingBackgrounds && StableDiffusion_Hub.IsActiveCheckpointKlein()){
	            KleinStructureTrace.BeginRequest();
	            SD_KleinStructureChannel.AppendRefControlToPrompt(ref positivePrompt);
	        } else if (!isMakingBackgrounds && StableDiffusion_Hub.IsKrea2DepthGenArt()){
	            SD_Krea2DepthChannel.AppendDepthLoRAToPrompt(ref positivePrompt);
	        }

	        Texture2D encodeInit;
	        Texture2D encodeMask;
	        Texture2D encodeDisposeA;
	        Texture2D encodeDisposeB;
	        // Krea-2 init is the gen-resolution depth plate. Fitting it down to the screen mask
	        // throws away that resolution. Fit the (full white) mask up to the plate instead.
	        bool kreaDepthPlate = !isMakingBackgrounds && StableDiffusion_Hub.IsKrea2DepthGenArt();
	        TextureTools_SPZ.PrepareImg2ImgEncodePair(
	            viewTex, screenMask_skipAntiEdge,
	            out encodeInit, out encodeMask, out encodeDisposeA, out encodeDisposeB,
	            fitMaskToInit: kreaDepthPlate);
	        // Neo output size must match encode init/mask. ContentCam follows the screen mask.
	        // The Krea depth plate keeps its own size. Using panel WxH when capture aspect
	        // differs stretches the result and warps projection bake.
	        int payloadW = outW;
	        int payloadH = outH;
	        if (encodeInit != null && encodeInit.width > 0 && encodeInit.height > 0){
	            payloadW = encodeInit.width;
	            payloadH = encodeInit.height;
	        } else if (encodeMask != null && encodeMask.width > 0 && encodeMask.height > 0){
	            payloadW = encodeMask.width;
	            payloadH = encodeMask.height;
	        }
	        string initB64 = TextureTools_SPZ.TextureToBase64(encodeInit);
	        string maskB64 = encodeMask == null ? "" : TextureTools_SPZ.TextureToBase64(encodeMask);
	        if (encodeDisposeA != null) UnityEngine.Object.Destroy(encodeDisposeA);
	        if (encodeDisposeB != null) UnityEngine.Object.Destroy(encodeDisposeB);

	        payload_ = new SD_img2img_payload {
	            prompt = positivePrompt,
	            negative_prompt = negativePrompt,
	            sampler_name = input.samplers?.value?.name??"",
	            scheduler = input.scheduler?.value?.name??"",
	            batch_size = Mathf.RoundToInt(input.batch_size),
	            n_iter = Mathf.RoundToInt(input.batch_count),
	            steps  = Mathf.RoundToInt(input.sampleSteps_slider != null ? input.sampleSteps_slider.value : 0f),
	            cfg_scale = input.CFG_scale_slider != null ? input.CFG_scale_slider.value : 1f,
	            seed   = input.seed_intField != null && input.seed_intField.recentVal>0
	                ? input.seed_intField.recentVal : Random.Range(0, int.MaxValue),

	            width  = payloadW,
	            height = payloadH,

	            // Nov 2024: Turned off, - user will manually press x2 and x4 to upscale images using the img2extra url.
	            //     width = Mathf.RoundToInt(input.width * SD_Upscalers.instance.upscaleBy),
	            //     height = Mathf.RoundToInt(input.height * SD_Upscalers.instance.upscaleBy),
	            //
	            //     webui wants Upscaler for img2img to be sent via Options, which we do separatelly.
	            //     So will be ignored by webui, but will help us later on, inside StableProjectorz.
	            //     enable_hr_spz = SD_Upscalers.instance.selectedUpscaler_name != "",
	            //     hr_scale_spz = SD_Upscalers.instance.upscaleBy,
	            //     
	            //     refiner_checkpoint = SD_Refiner.instance.selectedModel_name,
	            //     refiner_switch_at = SD_Refiner.instance.switchAt01,

	            //webui also wants tiling to be enabled via Options, that are sent separately.
	            //This has to be sent too though (else tiling might remain enabled at current webui version, May 2024)
	            tiling = SD_WorkflowOptionsRibbon_UI.instance != null && SD_WorkflowOptionsRibbon_UI.instance.isTileable, 

	            inpaint_full_res = (int)0,//whole picture always. User can zoom up if they need to.
	            inpainting_mask_invert = inpaintMaskInvert01, //0 = WebUI inpaint masked (white); 1 = inpaint outside mask (Settings).

	            inpaint_full_res_padding = 0, //how many pixels to add to the mask.  Note, in case of entireShape, silhuette was already dilated by correct number of pixels.
	                                          //For brushed masks, padding is undesirable, could mess up around brushed borders in StableProjectorz (in projection shader)
	            include_init_images = true,
	            init_images = new string[]{ initB64 },
	            mask = maskB64, //send the SKIP-anti-edge. Avoids revealing any black untextured areas to SD.
	            alwayson_scripts = new Dictionary<string,AlwaysOn_Value>(),

	            mask_blur = 0,//ZERO. we don't want to add blur - we probably already added to the mask before by our BlurTextures_MGR.
	                          //Might mess up the blending later
	            denoising_strength = denoise_strength,

	            inpainting_fill = (int)inpaint_fill,
	        };
	        ApplyFlux1ForgeSamplingGuards(payload_, isMakingBackgrounds);

	        // Avoid softInpaint if rendering 'EntireShape' (when we have background active).
	        // We will use LatentNothing, and soft inpaint doesn't work with it.
	        // For more info - see comment inside img2img_GetTextures_andFill().
	        // Klein/Neo: Soft Inpainting scripts often stall or inflate ETA — skip on Flux.2 Klein.
	        // Cloud Inference (fal/Demo): Soft Inpaint is not translated — skip so fal does not 501 Gen Art.
	        string fluxCkptForSoft = input.models != null ? input.models.selectedModel_name : null;
	        bool skipSoftInpaintFlux1 = SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(fluxCkptForSoft)
	            || SD_OptionsPacket.CheckpointLooksFlux2Dev(fluxCkptForSoft)
	            || SD_OptionsPacket.CheckpointLooksAnima(fluxCkptForSoft);
	        SoftInpaintingArgs softInpaint_args =  WorkflowRibbon_UI.instance != null && WorkflowRibbon_UI.instance.is_allow_SoftInpaint()
	            && !StableDiffusion_Hub.IsActiveCheckpointKlein()
	            && !StableDiffusion_Hub.IsKrea2DepthGenArt()
	            && !skipSoftInpaintFlux1
	            && !Connection_MGR.is_cloud_inference
	            && !isMakingBackgrounds
	            && inpaint_fill != InpaintingFill.LatentNothing
	            && Inpaint_MaskPainter.instance != null
	                ? Inpaint_MaskPainter.instance.GetArgs_for_SoftInpaint_GenRequest() : null;
	        if (softInpaint_args != null){
	            payload_.alwayson_scripts.Add("Soft Inpainting", softInpaint_args);
	            intermediates_.isScreenMask_forSoftInpaint = true;
	        } else if (Connection_MGR.is_cloud_inference
	                   && SD_WorkflowOptionsRibbon_UI.instance != null
	                   && SD_WorkflowOptionsRibbon_UI.instance.isSoftInpaint
	                   && Viewport_StatusText.instance != null){
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Soft Inpaint skipped on Cloud Inference (not supported).", false, 3f, false);
	        } else if (StableDiffusion_Hub.IsActiveCheckpointKlein()
	                   && SD_WorkflowOptionsRibbon_UI.instance != null
	                   && SD_WorkflowOptionsRibbon_UI.instance.isSoftInpaint
	                   && Viewport_StatusText.instance != null){
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Soft Inpaint skipped on Flux.2 Klein (Neo compatibility).", false, 3f, false);
	        } else if (StableDiffusion_Hub.IsKrea2DepthGenArt()
	                   && SD_WorkflowOptionsRibbon_UI.instance != null
	                   && SD_WorkflowOptionsRibbon_UI.instance.isSoftInpaint
	                   && Viewport_StatusText.instance != null){
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Soft Inpaint skipped on Krea-2 (depth init is not a color plate).", false, 3f, false);
	        } else if (skipSoftInpaintFlux1
	                   && SD_WorkflowOptionsRibbon_UI.instance != null
	                   && SD_WorkflowOptionsRibbon_UI.instance.isSoftInpaint
	                   && Viewport_StatusText.instance != null){
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Soft Inpaint skipped on FLUX / Anima (mesh-depth Gen Art is txt2img).", false, 3f, false);
	        }
	        bool kleinGenArt = !isMakingBackgrounds && StableDiffusion_Hub.IsActiveCheckpointKlein();
	        bool krea2DepthGenArt = !isMakingBackgrounds && StableDiffusion_Hub.IsKrea2DepthGenArt();
	        ControlNetForgeTrace.BeginRequest();
	        // Cloud shim has no ControlNet translator — do not attach alwayson (fal would 501).
	        // Krea-2 depth is img2img init + LoRA, not a Forge ControlNet unit.
	        if (!kleinGenArt && !krea2DepthGenArt && !Connection_MGR.is_cloud_inference){
	            ControlNet_NetworkArgs ctrlNets_args = SD_ControlNetsList_UI.instance != null
	                ? SD_ControlNetsList_UI.instance.GetArgs_forGenerationRequest(intermediates_) : null;
	            if(ctrlNets_args != null && ctrlNets_args.args != null && ctrlNets_args.args.Length > 0){
	                payload_.alwayson_scripts.Add("controlnet", ctrlNets_args);//https://github.com/Mikubill/sd-webui-controlnet/wiki/API#examples-1
	            } else if (!isMakingBackgrounds
	                       && (SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(
	                               SD_InputPanel_UI.instance?.models?.selectedModel_name)
	                           || SD_OptionsPacket.CheckpointLooksFlux2Dev(
	                               SD_InputPanel_UI.instance?.models?.selectedModel_name)
	                           || SD_OptionsPacket.CheckpointLooksAnima(
	                               SD_InputPanel_UI.instance?.models?.selectedModel_name))) {
	                intermediates_.forgeControlNetAttachFailed = true;
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Gen Art aborted: ControlNet did not attach (Depth image / expanded unit).",
	                    false, 6f, false);
	            }
	        } else {
	            SD_ControlNetsList_UI.instance?.AppendCryptomatteSlotRoutes(intermediates_);
	            if (krea2DepthGenArt){
	                SD_ControlNetsList_UI.instance?.TryHealFamilyMismatchedModels();
	                SD_Krea2DepthChannel.TryAttachReferenceImage(payload_.alwayson_scripts);
	            }
	        }
	        if (kleinGenArt) {
	            // Still heal Fun-Union / family mismatch to None so UI matches skipped CN alwayson.
	            SD_ControlNetsList_UI.instance?.TryHealFamilyMismatchedModels();
	            string pixelKind = "none";
	            if (SD_ControlNetsList_UI.instance != null
	                && SD_ControlNetsList_UI.instance.TryPeekKleinImg2ImgInitSource(out _, out string peekLabel)
	                && !string.IsNullOrEmpty(peekLabel))
	                pixelKind = peekLabel;
	            else if (intermediates_.usualView_disposableTexture != null)
	                pixelKind = "ContentCam";
	            if (!SD_KleinStructureChannel.TryAttachMeshDepthStructure(
	                    payload_.alwayson_scripts, intermediates_, "img2img", pixelKind)){
	                intermediates_.kleinStructureAttachFailed = true;
	                if (Viewport_StatusText.instance != null
	                    && !string.Equals(KleinStructureTrace.LastRejectReason, "style_ref_missing",
	                        System.StringComparison.Ordinal)){
	                    Viewport_StatusText.instance?.ShowStatusText(
	                        "Klein Gen Art aborted: mesh depth structure channel unavailable.", false, 5f, false);
	                }
	            } else {
	                KleinStructureTrace.Set("bake_allowed", true);
	            }
	        }
	        SD_KleinStructureChannel.EnsureOffUnlessAttached(payload_.alwayson_scripts);
	    }



	    public void Create_upscale_payload( Texture2D imgForSending, float upscaleBy, 
	                                        out SD_img2extra_payload payload_){
	        make_upscale_payload(imgForSending, upscaleBy, out payload_);
	    }

	    // requests a view texture and uses that for upscaing
	    public void Create_upscale_payload( float upscaleBy, 
	                                        out SD_img2extra_payload payload_, 
	                                        out SD_GenRequestArgs_byproducts byproducts){
	        payload_ = null;
	        byproducts = new SD_GenRequestArgs_byproducts();
	        var cameras = UserCameras_MGR.instance;
	        var painter = Inpaint_MaskPainter.instance;
	        var workflow = WorkflowRibbon_UI.instance;
	        if (cameras == null || cameras.camTextures == null || painter == null || workflow == null) {
	            if (Viewport_StatusText.instance != null)
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Upscale aborted: cameras, mask painter, or workflow not ready.", false, 5f, false);
	            return;
	        }
	        if (Objects_Renderer_MGR.instance != null)
		        Objects_Renderer_MGR.instance?.EnsureInpaintColorLayerAppliedForCapture();
	        Texture2D viewTex = cameras.camTextures.GetDisposable_ContentCamTexture();
	        if (viewTex == null) {
	            if (Viewport_StatusText.instance != null)
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Upscale aborted: content camera capture was empty.", false, 5f, false);
	            return;
	        }
	        make_upscale_payload(viewTex, upscaleBy, out payload_);
	        byproducts.usualView_disposableTexture = viewTex;
	        if (payload_ == null)
	            return;

	        Texture2D screenMask_skipAntiEdge_;
	        Texture2D screenMask_withAntiEdge_;

	        // If we are in projectionMask, request full white mask. Otherwise it would remain black.
	        // Else, proceed with whatever is needed (TotalObj with anti-edge, etc).
	        var currMode = workflow.currentMode();
	        bool forceFullWhite =  currMode== WorkflowRibbon_CurrMode.ProjectionsMasking;
	        painter.GetDisposable_ScreenMask( forceFullWhite:forceFullWhite,
	                                          out screenMask_skipAntiEdge_, out screenMask_withAntiEdge_);

	        byproducts.screenSpaceMask_NE_disposableTex = screenMask_skipAntiEdge_;
	        byproducts.screenSpaceMask_WE_disposableTex = screenMask_withAntiEdge_;//so that we can use it later, during projections etc.
	        // Same bake-side rule as img2img. Full-white projection masks stay uncomplemented.
	        bool upscaleOutside = !forceFullWhite
	            && Settings_MGR.instance != null
	            && Settings_MGR.instance.get_sd_inpaintingMaskInvert();
	        byproducts.inpainting_mask_invert = upscaleOutside ? 1 : 0;
	        byproducts.StampIsolationDecisionFromSettings();
	        if (InpaintMaskIsolation.ProjectionMaskShouldComplement(
	                upscaleOutside,
	                byproducts.isolationFlipAtRequest,
	                byproducts.strictIsolationAtRequest))
	            InvertScreenMaskRgbInPlace(screenMask_withAntiEdge_);
	    }


	    void make_upscale_payload(Texture2D tex, float upscaleBy, out SD_img2extra_payload payload_){
	        if (tex == null) {
	            payload_ = null;
	            return;
	        }
	        string upscaler_name = SD_Upscalers.instance != null ? SD_Upscalers.instance.selectedUpscaler_name : null;
	        if (string.IsNullOrEmpty(upscaler_name) && SD_Upscalers.instance != null)
	            SD_Upscalers.instance.TryResolveUpscalerForRequest(out upscaler_name, out _);
	        if (string.IsNullOrEmpty(upscaler_name)) {
	            payload_ = null;
	            return;
	        }
	        var imgEntry = new SD_Img2Extra_Image(){  
	            data = TextureTools_SPZ.TextureToBase64(tex), 
	            name = "0"
	        };

	        payload_ = new SD_img2extra_payload{
	            upscaling_resize = upscaleBy,
	            upscaler_1 = upscaler_name,
	            imageList = new List<SD_Img2Extra_Image>{ imgEntry },
	            rslt_imageWidths  = Mathf.RoundToInt(tex.width * upscaleBy),
	            rslt_imageHeights = Mathf.RoundToInt(tex.height * upscaleBy),
	        };
	    }

    
	    // -------------------------------------------------------------------------
	    // Traditional img2img flow (no layer system): base UV + projections + single
	    // paint buffer + lighting/AO → accumulation → content camera captures that →
	    // init_images + mask + denoise + PROMPT sent to SD. Color/redo/Generate use that path.
	    // With layers: same pipeline. Bridge collapses every VISIBLE layer into one
	    // composite, we capture that as init_images, mask from same composite, redo
	    // slider = denoising_strength, prompt from UI. So the generative model receives
	    // prompt + init + mask + denoising and runs the full diffusion (generalizes),
	    // not just reproducing the init. Original fill sends the redo slider as-is
	    // (OG: 0 means the server returns the init image unchanged).
	    // -------------------------------------------------------------------------

	    // If we have bg, we will produce screenMask of the entireShape.
	    void img2img_GetTextures_andFill( bool forceFullWhiteMask, 
	                                      out Texture2D screenMask_skipAntiEdge_, out Texture2D screenMask_withAntiEdge_,
	                                      out Texture2D viewTex_, 
	                                      out InpaintingFill inpaint_fill_,  
	                                      out float denoiseStrength_ ){
	        var camerasMGR = UserCameras_MGR.instance;
	        var painter    = Inpaint_MaskPainter.instance;

	        screenMask_skipAntiEdge_ = null;
	        screenMask_withAntiEdge_ = null;
	        viewTex_ = null;
	        inpaint_fill_ = InpaintingFill.Original;
	        denoiseStrength_ = 0.5f;

	        if (camerasMGR == null || camerasMGR.camTextures == null || painter == null
	            || WorkflowRibbon_UI.instance == null){
	            if (Viewport_StatusText.instance != null)
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "img2img aborted: cameras/mask painter/workflow not ready.", false, 5f, false);
	            return;
	        }

	        // Peek Klein pixel init before ReadPixels so CustomFile can skip ContentCam entirely.
	        // Depth is never pixel init (structure via SD_KleinStructureChannel / ImageStitch).
	        int kleinUnitIx = -1;
	        string kleinSrcLabel = "";
	        bool krea2DepthGenArt = !forceFullWhiteMask && StableDiffusion_Hub.IsKrea2DepthGenArt();
	        bool kleinFromCn = !forceFullWhiteMask
	            && !krea2DepthGenArt
	            && StableDiffusion_Hub.IsActiveCheckpointKlein()
	            && SD_ControlNetsList_UI.instance != null
	            && SD_ControlNetsList_UI.instance.TryPeekKleinImg2ImgInitSource(out kleinUnitIx, out kleinSrcLabel);

	        if (krea2DepthGenArt){
	            if (!SD_Krea2DepthChannel.TryCaptureMeshDepthDisposable(out viewTex_, out string depthFail)){
	                if (Viewport_StatusText.instance != null){
	                    Viewport_StatusText.instance?.ShowStatusText(
	                        $"img2img aborted: Krea-2 mesh depth unavailable ({depthFail}).", false, 5f, false);
	                }
	                return;
	            }
	            inpaint_fill_ = InpaintingFill.Original;
	            float redo = SD_WorkflowOptionsRibbon_UI.instance != null
	                ? SD_WorkflowOptionsRibbon_UI.instance.denoisingStrength
	                : 0f;
	            denoiseStrength_ = SD_Krea2DepthChannel.ResolveImg2ImgDenoise(redo);
	            bool projectionMask = WorkflowRibbon_UI.instance != null
	                && WorkflowRibbon_UI.instance.currentMode() == WorkflowRibbon_CurrMode.ProjectionsMasking;
	            painter.GetDisposable_ScreenMask(forceFullWhite: projectionMask || forceFullWhiteMask,
	                out screenMask_skipAntiEdge_, out screenMask_withAntiEdge_);
	        } else {
	        // CustomFile only: dedicated bitmap. ContentCam uses the single post-Ensure capture below.
	        bool kleinUsesDedicatedInit = kleinFromCn
	            && string.Equals(kleinSrcLabel, "CustomFile", System.StringComparison.Ordinal);

	        if (kleinUsesDedicatedInit){
	            // Stick to the peeked source — do not substitute ContentCam (would drop Klein Original/denoise
	            // and LatentNothing can wipe the init under ProjectionsMasking).
	            if (!SD_ControlNetsList_UI.instance.TryGetDisposableKleinImg2ImgInitForLabel(
	                    kleinSrcLabel, out viewTex_, out kleinUnitIx) || viewTex_ == null){
	                kleinFromCn = false;
	                viewTex_ = null;
	                if (Viewport_StatusText.instance != null){
	                    Viewport_StatusText.instance?.ShowStatusText(
	                        $"img2img aborted: Klein {kleinSrcLabel} init unavailable.", false, 5f, false);
	                }
	                return;
	            }
	        } else {
	            // Apply layer stack immediately before content-cam capture so init matches the viewport
	            // (Objects_Renderer can rebuild accumulation in OnUpdate the same frame).
	            if (!forceFullWhiteMask && Objects_Renderer_MGR.instance != null)
		            Objects_Renderer_MGR.instance?.EnsureInpaintColorLayerAppliedForCapture();
	            viewTex_ = camerasMGR.camTextures.GetDisposable_ContentCamTexture();
	        }
	        }

	        if (!krea2DepthGenArt){
	            painter.GetDisposable_ScreenMask( forceFullWhite:forceFullWhiteMask, 
	                                              out screenMask_skipAntiEdge_, out screenMask_withAntiEdge_ );
        
	            inpaint_fill_ = WorkflowRibbon_UI.instance.Get_InpaintFill();
        
	            // OG: Color and No Color use Original fill, and denoising_strength is the redo slider exactly (including 0).
	            if (inpaint_fill_ == InpaintingFill.Original)
	            {
		            float redo = SD_WorkflowOptionsRibbon_UI.instance != null ? SD_WorkflowOptionsRibbon_UI.instance.denoisingStrength : 0.5f;
		            denoiseStrength_ = redo;
	            }
	            else
		            denoiseStrength_ = 1.0f;
	        }

	        // Klein CN co-opt: Original + redo denoise so LatentNothing (ProjectionsMasking) does not wipe the ref.
	        // ContentCam init is the single post-Ensure capture above — do not TryGet again.
	        if (kleinFromCn && viewTex_ != null){
	            inpaint_fill_ = InpaintingFill.Original;
	            float redo = SD_WorkflowOptionsRibbon_UI.instance != null
	                ? SD_WorkflowOptionsRibbon_UI.instance.denoisingStrength : 0.45f;
	            denoiseStrength_ = Mathf.Clamp(Mathf.Max(redo, 0.15f), 0.15f, 0.85f);
	            // Full-white only for ProjectionsMasking (silhouette bake). WhereEmpty/TotalObject
	            // auto-masks must stay — !has_brushed_mask() used to wipe them.
	            if (WorkflowRibbon_UI.instance.currentMode() == WorkflowRibbon_CurrMode.ProjectionsMasking){
	                if (screenMask_skipAntiEdge_ != null) UnityEngine.Object.Destroy(screenMask_skipAntiEdge_);
	                if (screenMask_withAntiEdge_ != null) UnityEngine.Object.Destroy(screenMask_withAntiEdge_);
	                painter.GetDisposable_ScreenMask(forceFullWhite: true,
	                    out screenMask_skipAntiEdge_, out screenMask_withAntiEdge_);
	            }
	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    $"Klein img2img init from ControlNet {kleinUnitIx} ({kleinSrcLabel}), denoise {denoiseStrength_:0.00}.",
	                    false, 4f, false);
	            }
	        }
	    }



	    /// <summary>
	    /// Klein txt2img cannot send a Neo inpaint mask, but projection + local Soft Inpaint / redo /
	    /// isolation still need the workflow screen mask and ContentCam init so prior albedo survives.
	    /// Covers Color / NoColor / TotalObject / WhereEmpty (all img2img-mode workflows).
	    /// </summary>
	    void CaptureKleinTxt2imgInpaintBakeMask(SD_GenRequestArgs_byproducts intermediates_){
	        if (intermediates_ == null) return;
	        var painter = Inpaint_MaskPainter.instance;
	        var cams = UserCameras_MGR.instance != null ? UserCameras_MGR.instance.camTextures : null;
	        if (painter == null || cams == null){
	            KleinStructureTrace.Set("inpaint_bake_mask", false);
	            KleinStructureTrace.Set("inpaint_bake_mask_fail", "painter_or_cams");
	            return;
	        }

	        if (Objects_Renderer_MGR.instance != null)
	            Objects_Renderer_MGR.instance?.EnsureInpaintColorLayerAppliedForCapture();

	        Texture2D viewTex = cams.GetDisposable_ContentCamTexture();
	        painter.GetDisposable_ScreenMask(forceFullWhite: false,
	            out Texture2D screenMask_skipAntiEdge, out Texture2D screenMask_withAntiEdge);

	        if (screenMask_skipAntiEdge == null || screenMask_withAntiEdge == null){
	            if (viewTex != null) UnityEngine.Object.Destroy(viewTex);
	            if (screenMask_skipAntiEdge != null) UnityEngine.Object.Destroy(screenMask_skipAntiEdge);
	            if (screenMask_withAntiEdge != null) UnityEngine.Object.Destroy(screenMask_withAntiEdge);
	            KleinStructureTrace.Set("inpaint_bake_mask", false);
	            KleinStructureTrace.Set("inpaint_bake_mask_fail", "mask_null");
	            return;
	        }

	        intermediates_.usualView_disposableTexture = viewTex;
	        intermediates_.screenSpaceMask_NE_disposableTex = screenMask_skipAntiEdge;
	        intermediates_.screenSpaceMask_WE_disposableTex = screenMask_withAntiEdge;
	        intermediates_.kleinTxt2imgInpaintBakeMask = true;
	        intermediates_.inpainting_mask_invert = InpaintMaskIsolation.WebUiInvertFlag(
	            isMakingBackgrounds: false,
	            Settings_MGR.instance != null && Settings_MGR.instance.get_sd_inpaintingMaskInvert());

	        var workflow = WorkflowRibbon_UI.instance;
	        var opts = SD_WorkflowOptionsRibbon_UI.instance;
	        InpaintingFill fill = workflow != null ? workflow.Get_InpaintFill() : InpaintingFill.LatentNothing;
	        bool softAllowed = workflow != null && workflow.is_allow_SoftInpaint()
	            && opts != null && opts.isSoftInpaint;
	        float strength = 1f;
	        if (fill == InpaintingFill.Original){
	            float redo = opts != null ? opts.denoisingStrength : 0.5f;
	            strength = Mathf.Clamp01(redo);
	        }
	        intermediates_.kleinSoftInpaintBlend = softAllowed;
	        intermediates_.kleinInpaintBlendStrength = strength;
	        intermediates_.StampIsolationDecisionFromSettings();

	        // Projection samples WE as "bake here". Klein always applies the flip in the local composite,
	        // so the bake mask follows invert XOR flip. Do not binarize WE: anti-edge stays for projection.
	        if (InpaintMaskIsolation.ProjectionMaskShouldComplement(
	                intermediates_.inpainting_mask_invert != 0,
	                intermediates_.isolationFlipAtRequest,
	                flipAffectsResult: true))
	            InvertScreenMaskRgbInPlace(screenMask_withAntiEdge);

	        KleinStructureTrace.Set("inpaint_bake_mask", true);
	        KleinStructureTrace.Set("inpaint_bake_mask_invert", intermediates_.inpainting_mask_invert);
	        KleinStructureTrace.Set("inpaint_soft_blend", softAllowed);
	        KleinStructureTrace.Set("inpaint_blend_strength", strength);
	        KleinStructureTrace.Set("inpaint_fill", fill.ToString());

	        if (Viewport_StatusText.instance != null){
	            string softLabel = softAllowed ? "soft" : "hard";
	            Viewport_StatusText.instance?.ShowStatusText(
	                $"Klein inpaint: local {softLabel} mask composite @ {strength:0.00} (Neo stays txt2img).",
	                false, 3.5f, false);
	        }
	    }

	    /// <summary>White on WE means "bake / edit here". Complements RGB so projection follows WebUI invert.</summary>
	    public static void InvertScreenMaskRgbInPlace(Texture2D mask){
	        if (mask == null) return;
	        Color32[] px = mask.GetPixels32();
	        for (int i = 0; i < px.Length; i++){
	            byte r = InpaintMaskIsolation.ComplementMask(px[i].r);
	            px[i] = new Color32(r, r, r, px[i].a);
	        }
	        mask.SetPixels32(px);
	        mask.Apply(updateMipmaps: false, makeNoLongerReadable: false);
	    }

	    void PostProcess_Prompt(ref string positive, ref string negative){
	        if (positive == null){ positive = ""; }
	        if (negative == null){ negative = ""; }
	        if (Settings_MGR.instance == null) return;
	        negative += Settings_MGR.instance.get_avoid_NSFW_generations() ? 
	                       ", NSFW, sex, porn, penis, vagina"//don't allow (adding to negative prompt)
	                      : ""; //allow
	    }
	}
}//end namespace
