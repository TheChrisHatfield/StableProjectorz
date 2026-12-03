# Klein vs Traditional (SDXL ground truth) — why Flux depth fails

XL run is treated as **ground truth**: mesh-locked projection via depth (+ IP-Adapters).  
Klein run: ControlNet **was received by Neo**, but geometry lock failed.

## Side-by-side (Neo `params.txt` + SPZ snapshots)

| | **Traditional (GT)** | **Klein / Flux** |
|---|---|---|
| Checkpoint | `juggernautXL_ragnarokBy` | `flux-2-klein-4b` + Qwen3 TE + Klein VAE |
| Size | 1024² | 512² |
| Steps / CFG | 30 / 7.5 | 4 / 1.0 |
| Sampler | DPM++ 2M SDE / Exponential | Euler / Flux2 |
| Seed | 1629913797 | 1629913797 |
| CN0 | `diffusers_xl_depth_full` wt 1.0, module **None**, proc 1024 | `FLUX.2-dev-Fun-Controlnet-Union` wt 1.25, module **None**, proc 512 |
| CN1 | IP-Adapter Plus SDXL wt ~0.30 | off |
| CN2 | IP-Adapter Plus Face wt 1.09 | off |
| Prompt | full-body albedo / NPR + LoRA | face-only close-up (test prompt) |
| Workflow | ProjectionsMasking | ProjectionsMasking |
| `ignore_depth` | false | false |
| View↔proj cam | matched | matched |
| Viewport result | Texture wraps head/neck/chest on mesh | Face plate; weak/wrong mesh lock |

## What is *not* the bug (ruled out)

1. **SPZ not sending ControlNet** — Neo logged `ControlNet 0` for both runs with model + weight.
2. **Weight 0** — Klein had **1.25** (earlier 0-weight bug was already fixed for this capture).
3. **Wrong workflow / ignore depth** — both ProjectionsMasking, `ignore_depth_or_normals: false`.
4. **Camera desync** — view and projection cameras match within each run.

## Clues (ranked)

### 1. Primary — CN weights are for FLUX.2-**dev**, not Klein-4B
- Fun-Controlnet-Union is documented for **FLUX.2-dev** (Alibaba PAI / VideoX-Fun).
- HF discussion on that repo: users ask if it works with Klein 4B/9B; answers point to **dev-only**, and that Klein needs a **dedicated** control path (or non-ControlNet ref/edit tricks).
- Neo can still **list** the unit in `params.txt` while the DiT blocks Klein uses never get a compatible residual — looks “wired,” behaves like weak/no depth.
- XL `diffusers_xl_depth_full` is the matching family for Juggernaut XL → strong silhouette lock (GT).

### 2. Secondary — unequal conditioning stack
- GT uses **depth + two IP-Adapters** (style/face). Klein had **depth only**.
- IP-Adapters don’t explain XL mesh lock by themselves (depth does), but they change appearance; fair Flux test should disable CN1/CN2 and match prompt/size.

### 3. Secondary — unfair gen recipe
- 512² / 4 steps / CFG 1 vs 1024² / 30 / 7.5 — Flux2 Klein is meant for few steps, but resolution + prompt differ.
- Klein prompt was face-locked test text; XL used production albedo prompt + LoRA.
- Cameras differed a lot between runs (Klein FOV 22 near bust; XL FOV **1.0** far/tele) — bake framing differs; still XL locked to *its* depth, Klein did not.

### 4. Visual signature of “CN accepted but not obeyed”
- XL: features sit on brow/nose/neck volumes of `MAN_FINAL_MESH_BASE`.
- Klein: image looks like a 2D face render stuffed into the projection mask, not a depth-driven wrap — consistent with **text (+ maybe ignored control)** rather than SDXL-style depth CN.

## Conclusion

| Layer | Status |
|---|---|
| SPZ → Neo ControlNet payload | Working for Klein (model/weight/module present) |
| Neo depth → Klein DiT conditioning | **Likely ineffective** (dev Fun-Union ≠ Klein architecture) |
| SDXL depth → Juggernaut | Working (ground truth) |

**Not an SPZ “forgot depth” bug on this Klein capture.**  
**Root clue: wrong ControlNet family for Klein-4B.** Fix path is a Klein-specific control model / native Klein ref+depth edit workflow, or keep Gen Art projections on SDXL depth until that exists.

## Fairest next A/B (if retesting Flux)
1. Same camera / FOV / seed / 1024² if Neo allows.
2. Same albedo prompt (no face-only override).
3. CN0 only on both (no IP-Adapter on XL).
4. Still expect Klein+Fun-Union to lose — if it does, confirms architecture, not SPZ.

Artifacts: `20260801_214544_klein_flux_cn/`, `20260801_215035_traditional_sd/`.
