<h1 align="center">StableProjectorz: Open Source collaborative artist-driven 3D texturing tool powered by neural networks.</h1>

<p align="center">
  <img src="Assets/_gm/Art/Previews/StableProjectorz-opensource-preview-wide.png" width="100%" alt="StableProjectorz Banner" />
</p>

**StableProjectorz** A collaborative artist-driven 3D texturing tool powered by neural networks.<br>

Official page: [StableProjectorz](https://stableprojectorz.com/) <br>
Our Discord server: [here](https://discord.gg/aWbnX2qan2)  
**License:** [AGPL-3.0](LICENSE) for StableProjectorz, **except DecimaCon**.

**DecimaCon exception:** Files under `Assets/_gm/Features/Paint/SmartValuePaint/MlpDecimacon/` and `Assets/StreamingAssets/MlpDecimacon/` are licensed only under the [DecimaCon Distribution License 1.0](Assets/_gm/Features/Paint/SmartValuePaint/MlpDecimacon/LICENSE). You may distribute Unmodified copies of DecimaCon **free of charge as part of a StableProjectorz shipment**. **Modification of DecimaCon is prohibited.** DecimaCon is **not** licensed under GNU AGPL v3. Combining Unmodified DecimaCon with StableProjectorz does not relicense DecimaCon under the AGPL.

<p align="center">
  <img src="Assets/_gm/Art/Previews/Github-title.png" width="100%" alt="StableProjectorz Banner" />
</p>

## How to get StableProjectorz 2.5

[![Install StableProjectorz 2.5 with Pinokio](docs/pinokio-install-badge.png)](https://pinokio.co/apps/github-com-thechrishatfield-stableprojectorz)

Installs StableProjectorz 2.5 through **Pinokio** on Windows. Pinokio downloads the full player + Forge installer pack for you.

[![Download StableProjectorz 2.5 Get MSI](docs/get-msi-install-badge.png)](https://github.com/TheChrisHatfield/StableProjectorz/releases/download/win64-get-2.5/StableProjectorz-Win64-Get.msi)

Windows installer **without Pinokio**. One small MSI from GitHub; it pulls the same full Setup pack from Hugging Face.

### A. Compile from this repo (developers)

Use this only to change the code or make your own player / packs. Full bat / IL2CPP notes: **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)**.

1. **Unity 6** via [Unity Hub](https://unity.com/download) — exact version in `ProjectSettings/ProjectVersion.txt`. Add module **Windows Build Support (IL2CPP)**. Open this project once in the Editor (activates Personal license), then **close Unity**.
2. Double-click **`build_for_testing.bat`** in the repo root (same folder as `Assets`). Wait for **Build succeeded**. Play from `Build_IL2CPP\StableProjectorz.exe`.
3. **Installer pack** (Inno Setup 6; needs classic Forge **with models**, often **200+ GB**):
   `powershell -ExecutionPolicy Bypass -File .\scripts\build_full_installer.ps1`
   → `dist\installer\StableProjectorz-Win64-Setup.exe` + `Setup-*.bin`.

Maintainer detail for the installer pack lives in **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)**. End users use the badges above; developers use this section.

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

## 🧠 5. Diffusion-Based Neural Network Integration
*   **Image generation backend:** Powered by **Forge Neo** (see **Forge Neo Image Generation** above for supported model families).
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

The **Paint tab** lets you paint on your model’s UV layout (masks for inpainting, details, or vertex colors). The UI uses a **Krita-style** layout: **Layers**, **Brush** (size, hardness, custom shapes), **Color** / palettes, **Brush Presets**, and **Value Assist**.

**Quick usage:**
*   **Open:** Click the **Paint** tab in the main UI. Keep the viewport on your model (or UV view); strokes go to the **active layer**.
*   **Layers:** The bottom layer holds the scene. **+ Layer** adds a layer and makes it active. **Click a row** (blue highlight) to paint there. Eye = show/hide; red = delete. Paint bottom-to-top.
*   **Brush:** Set **size** and **hardness** (soft / medium / hard round). Stroke on the viewport to paint. For a non-round stamp, pick one under **Brush Presets**.
*   **Color:** Pick a color in the Color section, then paint. For a saved set of swatches, use **Palettes**.
*   **Brush Presets:** Open the alpha grid; click a thumbnail to stamp with that shape. **Load ABR/PNG…** to add a file, **Refresh** if you dropped files into the BrushAlphas folder while the app is running.
*   **Palettes:** **Load ASE/ACO/GPL…** (or drop files into Palettes and **Refresh**). Click a **swatch** to set the brush color.
*   **Value Assist:** Suggests **value** under the brush as you paint (how light/dark the stroke should be, and related hardness / opacity). It is a customizable, self-adaptive neural network that runs on the **CPU** — not on the GPU — with an **MLP Decimacon** (a CPU-first MLP transformer hybrid: it reads luminance, a five-bin value histogram, and edge under the brush, then proposes highlight / light / midtone / shadow / accent dark plus blend, hardness, width, and opacity; a Thompson scheduler only budgets CPU, not the paint values), so it can adapt to your painting instead of a one-shot lookup. **How:** Tool Options → **Value Assist ▼** → **On**. Optional **Neural** uses that MLP; off is the simple fallback.

**Extendable:** drop-in files and Tool Options, same idea as custom alphas and palettes.
*   **Brush Presets:** Custom brush stamps (text, patterns, details). Drop **PNG**, **TGA**, or Photoshop **ABR** into `StableProjectorz/BrushAlphas` (under your app data path), or use **Load ABR/PNG…** in the Paint tab; **Refresh** rescans. Shipped defaults seed from `StreamingAssets/BrushAlphas`. See [Custom Brush Alphas](Assets/_gm/Features/Paint/BrushAlphas_README.md).
*   **Palettes:** Extra brush colors. Drop **ACO**, **ASE**, or **GPL** into `StableProjectorz/Palettes`, or use **Load ASE/ACO/GPL…**; **Refresh** reloads. Shipped default GPL seeds from `StreamingAssets/Palettes`. Click a swatch to set the brush color. See [Color palettes](Assets/_gm/Features/Paint/ColorPalette/Palettes_README.md).
*   **Value Assist:** A customizable, self-adaptive neural network that runs on the **CPU**, with an **MLP Decimacon** (CPU-first MLP transformer hybrid: luminance, five-bin histogram, and edge in; value bands plus blend, hardness, width, and opacity out; the scheduler only picks how much compute to spend). It watches the paint under the tip and suggests value (lightness plus hardness / opacity) so you can keep painting without picking every step by hand. Open **Value Assist ▼** in Tool Options to turn it **On** and optionally enable **Neural**.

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

When an AI client or MCP host needs to **control StableProjectorz**, enable **SPZ MCP** (`SpzMcpSPZ`) in the Add-on Manager. That add-on turns on the host **agent bridge** (loopback JSON socket). External **spz-mcp** then connects (typically `127.0.0.1`) and republishes the app’s live tool catalogue to the LLM — the supported way to post agent/MCP control into the running session. See also §5 Diffusion-Based Neural Network Integration and `External/spz-mcp/`.

### External control API

Three local transports. The servers are built in; nothing extra is installed for them.

| Transport | Port | Use it for | Reference |
| --- | --- | --- | --- |
| Python client (JSON-RPC 2.0 over TCP) | **5555** | Python scripts and add-ons, via `spz.py` (`Assets/StreamingAssets/AddonSystem/spz.py`) | [Python and JSON-RPC reference](Assets/_gm/Features/AddonSystem/PYTHON_AND_RPC_API_REFERENCE.md) |
| HTTP REST (FastAPI) | **5557** | Web apps, curl, any HTTP client (`/api/v1/...`) | [REST reference](Assets/_gm/Features/AddonSystem/REST_API_DOCUMENTATION.md) |
| Agent bridge (loopback JSON socket, opt-in) | **8765** by default | `spz-mcp` and LLM agents, enabled through the SPZ MCP add-on | SPZ MCP add-on |

What the API covers in this build (JSON-RPC version 1.19):

*   **Cameras:** viewport cameras, Multi View Z view-camera slots (POVs, isolate, projection), and projection cameras.
*   **Scene and meshes:** selection, transforms, visibility, batch edits, bounds, and import from file.
*   **Stable Diffusion / Forge Neo:** prompts, generate and stop, status, generation options, ControlNet units, workflow mode, and skybox colours. Supported model families are listed under **Forge Neo Image Generation**.
*   **3D generation, project, and export:** Gen3D trigger and status, save and load, and texture or mesh export to a path.
*   **Paint:** brush settings, inpaint layer stack, palettes and swatches, and viewport strokes.
*   **UI:** add-on panels and widgets, themes, line icons, ribbon tabs, cursor, UI scale, status text, editor layout, and display mode.
*   **GPU Flow** (optional add-on): status and pacing routes.

### Install & manage

1. Open **Add-on Manager**.
2. Drag a `.zip` onto the window, or use **Install from File**.
3. Enable / disable / remove add-ons from the list (same idea as Blender).

Docs: [Getting Started](Assets/_gm/Features/AddonSystem/GETTING_STARTED.md) · [User Guide](Assets/_gm/Features/AddonSystem/USER_GUIDE.md) · [Quick Reference](Assets/_gm/Features/AddonSystem/QUICK_REFERENCE.md) · [REST API](Assets/_gm/Features/AddonSystem/REST_API_DOCUMENTATION.md) · [Python and JSON-RPC API](Assets/_gm/Features/AddonSystem/PYTHON_AND_RPC_API_REFERENCE.md) · [Add-on System README](Assets/_gm/Features/AddonSystem/README.md)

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
