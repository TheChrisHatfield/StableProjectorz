# Klein structure channel (mesh depth → Neo ImageStitch)

## Navigation

- Plan: Klein depth orchestration (structure ≠ init)
- Ops: `SD_KleinStructureChannel`, `KleinStructureTrace`
- Neo host probe (this machine): alwayson script **`imagestitch integrated`**

## Intent

Flux.2 Klein Gen Art must condition on **live mesh depth** (content-frustum 3D geometry), like XL depth ControlNet, without:

- Fun-Union / SD1.5/XL ControlNet alwayson
- Depth as `init_images` (Depth-as-init produced depth-plate “albedo”)

## Neo API (C0 probe)

| Field | Value |
|-------|--------|
| alwayson script name | `imagestitch integrated` |
| args | `[enable:bool, reference_images:list[base64], max_side:int]` |
| Ref order | **[0]=RGB style/reference**, **[1]=mesh depth** (RefControl left/right) |
| Style gate | Inpaint Color or No Color with paint: that ContentCam first, including gray value-paint that is not the depth plate. Else CustomFile → ContentCam → `synthetic_albedo_seed`; reject near-gray |
| LoRA | `flux2_klein_4b_refcontrol_depth` + trigger `refcontrol` (required) |
| Why LoRA | Depth-only ImageStitch makes Klein **copy the depth plate**; RefControl teaches depth-as-structure |
| Not used | Fun-Union CN; Depth as `init_images` |
| **sd_vae** | **`flux2_klein_4b_vae.safetensors` required** — `None` breaks ImageStitch depth encode even if `forge_additional_modules` lists the VAE |

## SPZ flow

1. Capture `UserCameras_MGR.camTextures.GetDisposable_DepthTexture()` after depth lock + `content_depthRender`.
2. Attach via `SD_KleinStructureChannel.TryAttachMeshDepthStructure` on Gen Art **txt2img only**.
3. Style ref (ImageStitch image 0): Inpaint Color with a brush uses that ContentCam so the painted RGB reaches Neo. Otherwise CustomFile, then ContentCam, then a synthetic seed. **Never Depth as init**.
4. Hub forces `do_img2Img = false` for Klein Gen Art (see Neo caveat below).
5. `RejectKleinDepthLikeResult` (+ near-gray remap) blocks bake when Neo result ≈ depth plate.
6. Dev traceback: `KleinStructureTrace` / PlayerPrefs `spz.klein.structure_trace.v1` (default off). `LastRejectReason` always recorded.

## Neo caveat (must stay txt2img)

`backend/diffusion_engine/flux2.py` `get_learned_conditioning` **prepends** img2img `ini_latent` ahead of ImageStitch `ref_latents`. That turns SPZ’s `[depth, style]` into `[init, depth, style]` and breaks RefControl Depth LoRA. Gen Art therefore never uses img2img for Klein.

## Inpaint mask isolation (txt2img bake) — full Inpaint surface

Klein cannot send a Neo inpaint mask without breaking RefControl. **All** img2img-mode workflows still get local Inpaint semantics:

| Mode | Capture | Soft Inpaint | Redo | Invert | Flip |
|------|---------|--------------|------|--------|------|
| Inpaint_Color | yes | client soft lerp if toggle on | `kleinInpaintBlendStrength` from redo slider | WE complement when Settings invert | Paint flip XOR |
| Inpaint_NoColor | yes | same | same | same | same |
| TotalObject | yes | same | same | same | same |
| WhereEmpty | yes | Soft UI disallowed | strength=1 (LatentNothing) | same | flip visible |
| ProjectionsMasking | solid white (full plate) | n/a | n/a | n/a | n/a |

Flow:

1. `ShouldCaptureInpaintBakeMaskForTxt2img` → every Inpaint mode (not only brush/auto present).
2. `CaptureKleinTxt2imgInpaintBakeMask` → ContentCam + WE/NE + soft/strength/invert flags.
3. `TryApplyKleinTxt2imgInpaintComposite` → lerp gen↔init by edit weight even when strict isolation is off (Neo never saw a mask; the composite is the inpaint). Strict on only drops soft leakage. Classic img2img is the path that leaves the model image alone when the toggle is off.
4. Projection `_ScreenMaskTexture` = WE (already inverted when needed).

Settings **Inpaint outside brush mask** (`inpainting_mask_invert=1`) means edit *outside* the brush. For “only affect inside the mask”, leave that toggle **off**.

## Fail closed

Missing depth RT or style ref → Gen Art denied / payload aborted (`kleinStructureAttachFailed` / `style_ref_missing`).
