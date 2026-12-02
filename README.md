<h1 align="center">StableProjectorz: Open Source collaborative artist-driven 3D texturing tool powered by neural networks.</h1>

<p align="center">
  <img src="Assets/_gm/Art/Previews/StableProjectorz-opensource-preview-wide.png" width="100%" alt="StableProjectorz Banner" />
</p>

**StableProjectorz** is a tool for texturing 3D models using StableDiffusion.<br>
It also supports generating 3D models from 2D images.<br>

Official page: [StableProjectorz](https://stableprojectorz.com/) <br>
Our Discord server: [here](https://discord.gg/aWbnX2qan2)  
**License:** [AGPL-3.0](LICENSE)

<p align="center">
  <img src="Assets/_gm/Art/Previews/Github-title.png" width="100%" alt="StableProjectorz Banner" />
</p>

## How to get StableProjectorz (pick one)

You do **not** need Unity unless you want to **compile from source** (path C).

| Path | Who it is for | What you download | Models |
| --- | --- | --- | --- |
| **A. Full installer** | Normal Windows install (Program Files) | `StableProjectorz-Win64-Setup.exe` **and every** `Setup-*.bin` | Bundled when that release includes them |
| **B. Portable** | Run from a folder, no Setup | **All four** `…portable.7z.001`–`.004` parts | **You add** checkpoints after unzip |
| **C. Compile** | Developers | This git repo | Use your local Forge trees |

**Where to click:** GitHub **[Releases](https://github.com/TheChrisHatfield/StableProjectorz/releases)** (feature work is on branch `download-manager-2`). Open the release named for **portable** and/or **installer**. GitHub’s per-file cap is ~2 GB, so large packs are **split** — download **every** part into the **same folder**.

Current portable release: **[win64-portable-2026-12-01](https://github.com/TheChrisHatfield/StableProjectorz/releases/tag/win64-portable-2026-12-01)** (`Windows portable + dual Forge`).

---

### A. Full installer (recommended when a Setup release is published)

Puts the app under Program Files. Bundles the player, **Forge Neo**, and **classic Forge** (`system` Python + `venv`). If that release also ships **models**, you should not need a first-run “create environment” or extra checkpoint hunt for the bundled set.

1. Open **[Releases](https://github.com/TheChrisHatfield/StableProjectorz/releases)**.
2. Open the **full installer** release (files named `StableProjectorz-Win64-Setup.exe` + `StableProjectorz-Win64-Setup-*.bin`).
3. Download **the `.exe` and every `.bin`** into **one folder**. Missing a volume = Setup cannot finish.
4. Plan **220+ GB** free if models are included (often **200+ GB** of weights).
5. Run **`StableProjectorz-Win64-Setup.exe`**. Keep the `.bin` files beside it. Prefer an install path **without spaces** (default `C:\Program Files\StableProjectorz`).
6. Finish the wizard (it rewrites Forge paths for *this* PC and wires Neo to classic models/venv).
7. Start from the Start Menu, or `C:\Program Files\StableProjectorz\StableProjectorz.exe`.
8. Wait for Forge (**port 7860**). In the app, **SERV** → local Forge on **:7860**. Then import/generate a mesh, paint, generate.

**If Releases only lists portable `.7z` parts and no `Setup.exe`:** use path **B** below, or wait for an installer release / host named in the notes.

**Tips:** uninstall via Add or Remove Programs. Closing the app may leave a Forge window running. In-app **Download Manager 2** is for **Gen3D catalog packs**, not for installing StableProjectorz.

```text
C:\Program Files\StableProjectorz\
  StableProjectorz.exe
  StableProjectorz_Data\
  sd-webui-forge-neo\
  stable-diffusion-webui-forge\     ← classic Forge + Python + venv (+ models if bundled)
```

---

### B. Portable executable (no installer)

Runs from a folder. Includes the player, **classic Forge venv + system Python**, and **Forge Neo** (`launch.py` wired to that venv). **Does not include SD/Flux checkpoint weights** — drop your own models in after extract.

1. Open **[win64-portable-2026-12-01](https://github.com/TheChrisHatfield/StableProjectorz/releases/tag/win64-portable-2026-12-01)** (or the latest portable release).
2. Download **all** of these into **one folder**:
   - `StableProjectorz-Win64-IL2CPP-portable.7z.001`
   - `StableProjectorz-Win64-IL2CPP-portable.7z.002`
   - `StableProjectorz-Win64-IL2CPP-portable.7z.003`
   - `StableProjectorz-Win64-IL2CPP-portable.7z.004`
   - `README-PORTABLE.txt` (optional, same steps)
3. Install [7-Zip](https://www.7-zip.org/) if needed. Extract **from the `.001` file** (7-Zip reads the rest automatically):
   ```
   "C:\Program Files\7-Zip\7z.exe" x StableProjectorz-Win64-IL2CPP-portable.7z.001
   ```
4. That produces `StableProjectorz-Win64-IL2CPP-portable.zip`. Unzip it to a folder **without spaces** (example: `D:\SPZ\`).
5. Double-click **`START_PORTABLE.bat` once** (rewrites venv paths for *this* folder and junctions Neo `models` → classic `models`). Then it starts `StableProjectorz.exe`. Later you can run the exe directly.
6. Copy your checkpoints into
   `stable-diffusion-webui-forge\webui\models\Stable-diffusion\`
   (and VAE / LoRA folders as needed). Placeholders only ship in those folders.
7. **SERV** → Forge on **:7860**. Same workflow as a local compile, minus pre-bundled weights.

---

### C. Compile from this repo (developers)

Use this only to change the code or make your own player / packs. Full bat / IL2CPP notes: **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)**.

1. **Unity 6** via [Unity Hub](https://unity.com/download) — exact version in `ProjectSettings/ProjectVersion.txt`. Add module **Windows Build Support (IL2CPP)**. Open this project once in the Editor (activates Personal license), then **close Unity**.
2. Double-click **`build_for_testing.bat`** in the repo root (same folder as `Assets`). Wait for **Build succeeded**. Play from `Build_IL2CPP\StableProjectorz.exe`.
3. **Portable pack** (after a successful bat build):
   `powershell -ExecutionPolicy Bypass -File .\scripts\package_portable_release.ps1`
   → `dist\StableProjectorz-Win64-IL2CPP-portable.zip` (split for GitHub with 7-Zip volumes if over ~2 GB).
4. **Full installer pack** (Inno Setup 6; needs classic Forge **with models**, often **200+ GB**):
   `powershell -ExecutionPolicy Bypass -File .\scripts\build_full_installer.ps1`
   → `dist\installer\StableProjectorz-Win64-Setup.exe` + `Setup-*.bin`.

---

## Setup & building

Maintainer detail for the packs above lives in **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)** (portable zip + full installer scripts). End users should use **A** or **B**; developers use **C**.

## 📝 Contribution Rules
1.  **Nested Prefabs:** Keep UI separated in Prefabs. Don't modify prefabs externally. Save your work directly inside a deepest prefab itself, to prevent merge conflicts.
2.  **Communication:** Prefer singleton-pattern, to talk between scripts. For example  `MyCoolScript.instance`; Avoid drag-and-drop references. Initialize Singletons in `Awake()`.
3.  **Folders:** keep prefabs, scenes, scripts inside subfolders of `Features`. Do not use separate `Prefabs`, `Scenes`, `Scripts` folders.
4.  **Memory:** If you spawned a `RenderTexture` make sure to release it, to aviod memory leaks.
5.  **Variables:** Use `[SerializeField] private` instead of `public`.
6.  **Naming:** `_underscoreForMemberVariables`.

## 🖼️ Forge Neo Image Generation

Image generation in this project is powered by **Forge Neo** (`sd-webui-forge-neo`). The families below are the ones Neo’s model guesser / diffusion engines recognize in this workspace (`modules_forge/packages/huggingface_guess/model_list.py` and matching `backend/huggingface` configs). Load a matching checkpoint (and modules) in Forge Neo, then generate from StableProjectorz as usual.

*   **SD 1.5** (`runwayml/stable-diffusion-v1-5`) — Classic Stable Diffusion 1.5 text-to-image, img2img, and inpainting workflows (including ControlNet-style SD1.5 pipelines).
*   **SDXL** (`stabilityai/stable-diffusion-xl-base-1.0`) **and SDXL Refiner** (`stabilityai/stable-diffusion-xl-refiner-1.0`) — Higher-resolution SDXL generation; use the refiner as a second pass for detail. Advanced SDXL checkpoints may use v-prediction, zero-terminal SNR, or rectified-flow variants when tagged in the checkpoint / path.
*   **Mugen** (`CabalResearch/Mugen`) — SDXL-based flow model; Neo exposes a **Shift** control on the XL preset for this family.
*   **FLUX.1** — **FLUX.1-dev** (`black-forest-labs/FLUX.1-dev`) for guided high-quality Flux generation, and **FLUX.1-schnell** (`black-forest-labs/FLUX.1-schnell`) for faster few-step Flux-style flow. Path names containing `kontext` are treated as **Flux Kontext** edit / multi-image workflows.
*   **FLUX.2-klein** — **4B** and **9B** (`black-forest-labs/FLUX.2-klein-4B`, `FLUX.2-klein-9B`). Modern Flux.2 image models; enable Neo’s Flux.2-Klein img2img setting for regular img2img, and use ImageStitch-style multi-image inputs where supported. (Not FLUX.2-Dev.)
*   **Chroma** (`Chroma` / Chroma1-HD family) — Flux-schnell–related image model path for Chroma checkpoints.
*   **Lumina** (`neta-art/Neta-Lumina`) — Lumina-Image-2.0 / Neta-Lumina (and related NetaYume-Lumina) text-to-image transformers.
*   **Z-Image-Turbo** (`Tongyi-MAI/Z-Image-Turbo`) — Fast Lumina2-family turbo image generation (`z-image` / `z-image-turbo` style checkpoints).
*   **Anima** (`circlestone-labs/Anima`) — Anima image generation; **Anima Edit** is available with the dedicated edit LoRA (enable in Neo Settings → Stable Diffusion).
*   **Wan 2.1** — **T2V** and **I2V** 14B (`Wan-AI/Wan2.1-T2V-14B`, `Wan-AI/Wan2.1-I2V-14B`) for text-to-video and image-to-video. Neo also documents Wan 2.2 14B workflows (refiner high/low-noise switching; FFmpeg needed to export video).
*   **Qwen-Image** (`Qwen/Qwen-Image`) — Qwen text-to-image; paths containing both `qwen` and `edit` are detected as **Qwen-Image-Edit** for image editing / multi-image edit flows.
*   **Krea-2** (`krea/Krea-2-Raw`) — Krea 2 image generation (`Turbo` / `Raw` variants).
*   **ERNIE-Image** (`baidu/ERNIE-Image`) — ERNIE image generation (`ernie-image` / `ernie-image-turbo`).
*   **PiD** (`nvidia/PiD`) — Pixel / detail upscaler model family (`sdxl` / `qwen` / `flux1` / `flux2` variants — not PixelDiT). Use **PiD Integrated** in Neo to upscale automatically after generation.

---

Watch the video about the codebase (as of Jan 2026) for a quick-start:

<div align="center">
  <a href="https://www.youtube.com/watch?v=uzz3KtbvIEk">
    <img src="Assets/_gm/Art/Previews/codebase-video-thumb.jpg" alt="Watch the Video" />
  </a>
</div>

## 📂 1. Architecture & Patterns
*   **Scene Management:** We use **Additive Loading**. `Start_Scene_Global` scene loads UI and manager-scenes separately to prevent merge conflicts.
*   **Update Loop:** `Update_callbacks_MGR` dispatches events (Navigation, Depth, Rendering) in a strict order. Using `Update()` for other things.
*   **Workflow:** Use **Nested Prefabs**. Avoid editing Scene files directly; edit the Prefab to keep Git diffs clean.

## 🧊 2. The 3D World
*   **Access:** `ModelsHandler_3D.instance` is the singleton entry point for all 3D data.
*   **Structure:**
    *   `Objs3D_Container`: Maps every sub-mesh to a unique ID for later retrieval.
    *   `UDIMs_Helper`: Scans UVs to detect tiles (1001, 1002, etc.).
*   **Importer:** `ModelsHandler3D_ImportHelper` uses **AssimpNet** to load OBJ/FBX/GLB at runtime.

## 🎥 3. The Camera System
Managed by `UserCameras_MGR`. Culling Planes are fixed (0.25–1000) for float precision.<br>
*   **View Camera**: Renders high-res image for user to see. Also renders a viewport depth texture, for mesh-clicking, etc.
*   **Depth Camera:** Renders black and white image to send to StableDiffusion (not an exact viewport depth).
*   **Content Camera:** Renders the square resolution to send to StableDiffusion (e.g., 512x512).
*   **Normals Camera:** Renders View-Space normals to send to StableDiffusion (Red=Right, Green=Up).
*   **Vertex-Colors Camera:** Renders Colors encoded in mesh-vertexes to send to StableDiffusion.
*   **Multi-View Logic:** We use **Perspective Shift** (via UI Pins) to arrange multiple cameras in one viewport.

## 🎨 4. Rendering Pipeline
*   **ProjectorCamera:** Spawns at the user's viewpoint. "Shines" the AI image inside the `_accumulation_uv_RT` texture.
*   **Target:** `Objects_Renderer_MGR` renders into `_accumulation_uv_RT`.
*   **Texture Arrays:** The target is a **RenderUDIMs** object (Texture Array). Each slice represents one UDIM tile.
*   **The Loop:** Clear Black → Bake Projections (respecting depth) → Dilate (Anti-Seam) → Display on Mesh.

## 🧠 5. AI Integration
*   **Image generation backend:** Powered by **Forge Neo** (`sd-webui-forge-neo`), which supports modern image models (families defined in Neo’s `huggingface_guess` model list / diffusion engines).
*   **Forge Neo–supported image models** (from `sd-webui-forge-neo/modules_forge/packages/huggingface_guess/model_list.py` and matching `backend/huggingface` configs):
    *   **Stable Diffusion 1.5** (`runwayml/stable-diffusion-v1-5`)
    *   **Stable Diffusion XL** base (`stabilityai/stable-diffusion-xl-base-1.0`) and **SDXL Refiner** (`stabilityai/stable-diffusion-xl-refiner-1.0`)
    *   **Mugen** (`CabalResearch/Mugen`)
    *   **FLUX.1-dev** and **FLUX.1-schnell** (`black-forest-labs/FLUX.1-dev`, `FLUX.1-schnell`)
    *   **FLUX.2-klein** 4B / 9B (`black-forest-labs/FLUX.2-klein-4B`, `FLUX.2-klein-9B`)
    *   **Chroma** (`Chroma`)
    *   **Lumina / Neta-Lumina** (`neta-art/Neta-Lumina`)
    *   **Z-Image-Turbo** (`Tongyi-MAI/Z-Image-Turbo`)
    *   **Anima** (`circlestone-labs/Anima`)
    *   **Wan 2.1** T2V / I2V 14B (`Wan-AI/Wan2.1-T2V-14B`, `Wan-AI/Wan2.1-I2V-14B`)
    *   **Qwen-Image** (`Qwen/Qwen-Image`)
    *   **Krea-2** (`krea/Krea-2-Raw`)
    *   **ERNIE-Image** (`baidu/ERNIE-Image`)
    *   **PiD** (`nvidia/PiD`)
*   **Agent / MCP control add-on:** For LLM agents and external tools, enable the bundled **SPZ MCP** add-on (`SpzMcpSPZ`) in the Add-on Manager — it opts into the local loopback agent-bridge socket (port/token) used by **spz-mcp**. That is the supported path for posting agent / MCP control into the running app (not a separate undocumented endpoint).
*   **Pipeline:** `StableDiffusion_Hub` → `SD_Generate_PayloadMaker` → `SD_Generate_NetworkSender` (Talks to Forge Neo / Forge via JSON).
*   **Storage:** `GenData2D_Archive` stores **Information Objects**, not loose files.
    *   **`GenData2D`**: Remembers the Camera-params (POV), Prompts, Result Textures, and User Masks.
    *   This allows "Reloading" the exact state of a generation later.

## 🧊 6. 3D Generation
Managed by `Gen3D_MGR`.
1.  **Handshake:** Queries external WebUI (Trellis/Hunyuan) for required parameters.
2.  **Dynamic UI:** Parses response to spawn sliders/inputs automatically (`Gen3D_InputPanelBuilder_UI`).
3.  **Generates:** Submits a request to the Webui, with the inputs as JSON.
4.  **Import:** waits for resulting GLB mesh and feeds it to `ModelsHandler_3D`.

## 🖌️ 7. Paint Tab

The **Paint tab** lets you paint on your model’s UV layout (masks for inpainting, details, or vertex colors). The UI uses a **Krita-style** layout: **Layers**, **Brush** (size, hardness, custom shapes), **Color** / palettes, and **Brush Presets**.

**Quick usage:**
*   **Open:** Click the **Paint** tab in the main UI.
*   **Layers:** The bottom layer holds the scene; **+ Layer** adds a new layer and sets it active. **Click a layer row** to make it active (blue highlight). Use the eye icon to show/hide, and the red button to delete.
*   **Brush:** Set size and hardness (soft/medium/hard round), or pick a **custom brush shape** from the alpha picker (see [Custom Brush Alphas](Assets/_gm/Features/Paint/BrushAlphas_README.md)).
*   **Color:** Choose a color; load palettes from **ACO**, **ASE**, or **GPL** files via **Load palette…** or by placing files in the `StableProjectorz/Palettes` folder (under your app data path).

**Full guide:** [**How to Use the Paint Tab**](Assets/_gm/Features/Paint/PAINT_TAB_USER_GUIDE.md) — layers, brush, color, palettes, and tips.

## 🖱️ 8. Input System
*   **`KeyMousePenInput`:** Static helper class.
*   **Abstraction:** Unifies Mouse clicks and Tablet Pen pressure into a single API.
*   **Coords:** Tracks cursor in Screen Pixels and Viewport Space (0–1).

## 🔌 9. Add-on System

StableProjectorz ships a **Blender-style Add-on Manager** plus a production **external control API**. You can install zip add-ons (drag-and-drop or Install from File), enable/disable them in the manager, and automate the app from Python or HTTP.

This tree currently bundles **10 managed add-ons** under `Assets/StreamingAssets/Addons/` (each with an `addon.json`). They fall into these types:

*   **Viewport & camera** — Multi View Z (static-subject orbit), Viewport Axis Gizmo, FULL/SRN Viewport
*   **Theme / chrome** — Nomad Theme (BoundChrome / ribbon icon-only; theme API rpc 1.18)
*   **Texture & generation helpers** — Texture Synthesis (SDXL LoRA + PBR pack), Gen Complete Audio
*   **DCC bridges** — **SPZ GO** (Blender exchange + auto-install bridge; includes Painter and ZBrush bridge packages under the same add-on)
*   **AI / agents / cloud** — **SPZ MCP** (agent bridge for spz-mcp), Cloud Inference (remote Forge / fal / tunnel shim)
*   **Performance** — GPU Flow (adaptive GPU pacing + `/api/v1/gpu-flow/*`)

### Bundled add-ons (by `displayName`)

| Add-on | Role |
| --- | --- |
| **Multi View Z** | Orbit existing view cameras around selection bounds (subject stays still) |
| **Viewport Axis Gizmo** | On-viewport orientation gizmo; click an axis to snap the camera |
| **FULL/SRN Viewport** | On-screen FULL/SRN next to Gen Art for fullscreen / screen view |
| **Nomad Theme** | Nomad palette, scales, strip icons, CommandRibbon icon-only |
| **Texture Synthesis (SDXL LoRA)** | Albedo / normal / roughness / height / specular / AO / metallic map buttons, UV export, DCC PBR pack |
| **Gen Complete Audio** | Plays a custom sound when SD generation finishes |
| **SPZ GO** | Blender import/export paths, auto-install Blender bridge, exchange folder; Painter + ZBrush bridges included |
| **SPZ MCP** | Opt-in loopback socket for **spz-mcp** / external agents (Listen, port, token, Apply Settings) |
| **Cloud Inference** | Run Generate against cloud GPUs via a local Forge-compatible shim (SERV follows) |
| **GPU Flow (adaptive pacing)** | Optional NVML-based pacing for the Python add-on server |

### AI agents: SPZ MCP (call out)

When an AI client or MCP host needs to **control StableProjectorz**, enable **SPZ MCP** (`SpzMcpSPZ`) in the Add-on Manager. That add-on turns on the host **agent bridge** (loopback JSON socket). External **spz-mcp** then connects (typically `127.0.0.1`) and republishes the app’s live tool catalogue to the LLM — the supported way to post agent/MCP control into the running session. See also §5 AI Integration and `External/spz-mcp/`.

### External control API (updates)

Two built-in transports (no separate install for the servers themselves):

*   **Python API (TCP JSON-RPC)** — port **5555**, `spz.py` client (`Assets/StreamingAssets/AddonSystem/spz.py`)
*   **HTTP REST API** — port **5557**, CORS enabled (`/api/v1/...`)

Programmatic surface includes cameras, meshes/scene, **Forge Neo / SD** generate + stop (modern model families listed in §5), 3D generation, projection cameras, projects, ControlNet, background/skybox, export, workflow mode, and dynamic UI creation from add-ons. Recent system work also covers hybrid FastPath commands, agent-bridge settings RPCs used by SPZ MCP, ribbon/dock chrome bridging, and GPU Flow REST hooks when that add-on is enabled.

### Install & manage

1. Open **Add-on Manager**.
2. Drag a `.zip` onto the window, or use **Install from File**.
3. Enable / disable / remove add-ons from the list (same idea as Blender).

Docs: [Getting Started](Assets/_gm/Features/AddonSystem/GETTING_STARTED.md) · [User Guide](Assets/_gm/Features/AddonSystem/USER_GUIDE.md) · [Quick Reference](Assets/_gm/Features/AddonSystem/QUICK_REFERENCE.md) · [REST API](Assets/_gm/Features/AddonSystem/REST_API_DOCUMENTATION.md) · [Add-on System README](Assets/_gm/Features/AddonSystem/README.md)

### Quick examples

**Python:**
```python
import spz
api = spz.get_api()
api.cameras.set_pos(0, 1.0, 2.0, 3.0)
api.sd.trigger_generation()
```

**HTTP:**
```bash
curl http://localhost:5557/api/v1/scene/info
```
