# Klein Depth-as-img2img probe — result

Run: `20260801_230819_klein_depth_img2img`

## SPZ side (OK)

- `prepare_flux_klein_test`: `klein_init_source=Depth`, `klein_depth_img2img_armed=true`
- CN models: `None` / `None` / `None` (no Fun-Union)
- `generate` confirmed: `started=gen_art`, `generating_what=img2img`

## Neo side (FAIL — hung)

- Progress stuck at `job=scripts_img2img`, `sampling_steps=0`, `progress≈0.01`, ETA ~50k s
- `params.txt` **not** updated (still prior XL juggernaut + XL depth + IP-Adapter run)
- No `SD_ProjTextures` generations recorded
- Interrupt/skip from SPZ + Neo API cleared SPZ busy flag but Neo job name lingered

## Conclusion

Wiring into img2img with Depth init is confirmed on the SPZ side. Neo never entered sampling — hang is in Forge Neo `scripts_img2img` prep (likely script/alwayson or Klein img2img path), not Fun-Union CN.

## Next

1. Restart Neo (or clear stuck job) after XL→Klein switch.
2. Retry Gen Art; expect `params.txt` with Klein + denoising_strength + **no** ControlNet lines.
3. If hang repeats with empty alwayson_scripts, bisect Soft Inpaint / mask / init encode size.
