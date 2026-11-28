# Compare: Klein Depth img2img vs XL ControlNet GT

Date: 2026-08-01

## Runs

| Label | Folder | Result |
|-------|--------|--------|
| Klein Depth img2img (retry) | `.tmp_gen_compare/20260801_231814_klein_depth_img2img_retry` | **OK** — Neo completed |
| Klein first attempt | `.tmp_gen_compare/20260801_230819_klein_depth_img2img` | Neo hung `scripts_img2img` (cleared; stale XL params) |
| XL GT (prior) | `.tmp_gen_compare/20260801_215035_traditional_sd` | juggernautXL + XL depth + 2× IP-Adapter |

## Neo evidence (Klein retry)

```
Model: flux-2-klein-4b
Steps: 4, Sampler: Euler, CFG: 1.0, Size: 512×512
Denoising strength: 0.45
Modules: flux2_klein_4b_vae + qwen3_4b_flux2_klein
ControlNet: (none — not listed)
```

SPZ: CN dropdowns all `None`, `klein_init_source=Depth`, `SD_ProjTextures=1`.

## Verdict

1. **Wiring green:** Depth-as-img2img (no Fun-Union) reached Neo and produced a projection (`params_changed`, denoising 0.45, no CN lines).
2. **First-job hang:** After a long XL session / interrupt, Neo can stick on `scripts_img2img` at step 0; retry after idle succeeded in ~25s.
3. **Structure lock vs XL GT:** Depth-as-init is weaker than XL depth ControlNet — expect softer silhouette adherence; tune denoise / consider RefControl LoRA next if mesh lock is still insufficient.

## Production note

Keep SDXL + XL depth CN for Gen Art until Klein mesh lock matches GT visually. Klein Depth img2img is a validated alternate path, not yet a drop-in replacement.
