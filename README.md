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

## Built artifacts (download)

- **Full installer:** `dist/installer/StableProjectorz-Win64-Setup.exe` (keep matching `StableProjectorz-Win64-Setup-*.bin` volumes beside it)
- **Portable zip:** `dist/StableProjectorz-Win64-IL2CPP-portable.zip`

The installer is the recommended way to install; the portable zip is for running without installation.

## Download & install (regular users — recommended)

You do **not** need Unity and you do **not** need to compile. Use the **full Windows installer**.

The installer puts StableProjectorz under Program Files like a normal app and bundles:

* the StableProjectorz player  
* **Forge Neo** (`sd-webui-forge-neo`)  
* **classic Forge** (`stable-diffusion-webui-forge`), including the **models** and Python environment from the release build  

Post-install wiring relocates machine-local venv paths and points Neo at the bundled classic models/venv so you should **not** need manual model downloads or a first-run “create environment” step for what was bundled.

### 1. Download the installer

1. Open this repo’s **[Releases](https://github.com/TheChrisHatfield/StableProjectorz/releases)** page (branch work lands on `download-manager-2`).
2. Open the latest **full installer** release.
3. Download **`StableProjectorz-Win64-Setup.exe`** and every matching disk volume (`Setup-*.bin` / spanned parts) listed for that release.

**Size note:** A complete bundle is typically **200+ GB** (mostly Stable Diffusion models). GitHub’s per-file limit is ~2 GB, so the installer is published as **disk-spanned volumes** (or linked from an external host named in the release notes). Download **all** parts into the **same folder** before running Setup.

### 2. Install

1. Make sure you have enough free disk space (plan for **220+ GB** free).
2. Run **`StableProjectorz-Win64-Setup.exe`** (keep the other volume files beside it).
3. Accept the license and choose the install folder (default: `C:\Program Files\StableProjectorz`). Prefer a path **without spaces**.
4. Finish the wizard. The last step rewrites Forge paths for *your* PC and wires Neo to the bundled models/venv.
5. Launch from the Start Menu shortcut, or from  
   `C:\Program Files\StableProjectorz\StableProjectorz.exe`.

### 3. Run

1. Start **StableProjectorz**. It auto-finds Forge Neo next to the exe.
2. Wait until Forge is up (port **7860** by default). Bundled checkpoints are already present — you should not need to fetch models or create a venv by hand for the bundled set.
3. In the app, use **SERV** to connect to local Forge on **:7860**.
4. Import or generate a mesh, paint / mask, and run generation.

**Tips**
* Use **Add or Remove Programs** to uninstall.
* Closing the app may leave a Forge process running; you can close that window when finished.
* In-app **Download Manager 2** is for **Gen3D catalog packs**, not for installing StableProjectorz itself.

### What the installer includes

```text
C:\Program Files\StableProjectorz\
  StableProjectorz.exe
  StableProjectorz_Data\
  D3D12\
  sd-webui-forge-neo\                 ← Forge Neo (models junction → classic)
  stable-diffusion-webui-forge\       ← classic Forge + system Python + venv + models
  installer\Finalize-SpzInstall.ps1   ← run once by Setup
```

Maintainer build notes: **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)** → *Full Windows installer*.

---

## Setup & building

### Full installer (end users — no Unity)

1. Get **`StableProjectorz-Win64-Setup`** (+ all volume parts) from **[Releases](https://github.com/TheChrisHatfield/StableProjectorz/releases)** or the host listed in the release notes.
2. Run Setup → install to Program Files → launch from the Start Menu.
3. Connect **SERV** to Forge on **:7860** and work as usual.

No zip extract, no manual checkpoint copy, and no separate Forge install for the bundled model set.

### Build from source (developers)

Use this path only if you want to change the code or build your own player / installer.

*   **Requirements:** Unity 6 (6000.x). Unity Personal is free and includes the full Editor. Install the **Windows Build Support (IL2CPP)** module in Unity Hub for the same editor version as `ProjectSettings/ProjectVersion.txt`.
*   **Codebase:** Located entirely in `Assets/_gm`.
*   **Windows one-click player build:** Double-click **`build_for_testing.bat`** in the repo root (same folder as `Assets`). First run often takes 10–30 minutes. Output: `Build_IL2CPP\StableProjectorz.exe`. Keep classic Forge under `Build_IL2CPP\stable-diffusion-webui-forge` (models/venv) and Forge Neo at repo-root `sd-webui-forge-neo` for the full installer. Details: **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)**.
*   **Build the full installer** (Inno Setup 6; expects the local classic Forge tree with models — often **200+ GB**):  
    `powershell -ExecutionPolicy Bypass -File .\scripts\build_full_installer.ps1`  
    → writes disk-spanned output under `dist\installer\` (`StableProjectorz-Win64-Setup.exe` + volumes).
*   **Build in the Editor:** Open the project in Unity Hub → `Ctrl + Shift + B` → **Build and Run**.
*   **Note:** Keep "Development Build" unchecked for performance.
*   **License:** If you see "No valid Unity Editor license found", open this project once in Unity (Hub → Open), let it load, then close. That activates your free Personal license so `build_for_testing.bat` and other builds work.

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

This tree currently bundles **13 managed add-ons** under `Assets/StreamingAssets/Addons/` (each with an `addon.json`). They fall into these types:

*   **Viewport & camera** — Camera Tools, Multiview Manager, Multi View Z (static-subject orbit), Viewport Axis Gizmo, FULL/SRN Viewport
*   **Mesh & scene** — Mesh Tools
*   **Theme / chrome** — Nomad Theme (BoundChrome / ribbon icon-only; theme API rpc 1.18)
*   **Texture & generation helpers** — Texture Synthesis (SDXL LoRA + PBR pack), Gen Complete Audio
*   **DCC bridges** — **SPZ GO** (Blender exchange + auto-install bridge; includes Painter and ZBrush bridge packages under the same add-on)
*   **AI / agents / cloud** — **SPZ MCP** (agent bridge for spz-mcp), Cloud Inference (remote Forge / fal / tunnel shim)
*   **Performance** — GPU Flow (adaptive GPU pacing + `/api/v1/gpu-flow/*`)

### Bundled add-ons (by `displayName`)

| Add-on | Role |
| --- | --- |
| **Camera Tools** | Advanced 3D viewport camera controls |
| **SPZ Multiview Manager** | Solo a multiview column, bookmark poses, save/load layout presets |
| **Multi View Z** | Orbit existing view cameras around selection bounds (subject stays still) |
| **Viewport Axis Gizmo** | On-viewport orientation gizmo; click an axis to snap the camera |
| **FULL/SRN Viewport** | On-screen FULL/SRN next to Gen Art for fullscreen / screen view |
| **Mesh Tools** | Mesh selection, bounds, and scene helpers with SD hooks |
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
