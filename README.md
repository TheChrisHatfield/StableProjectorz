<h1 align="center">StableProjectorz: A free tool for making 3D and textures via StableDiffusion</h1>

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

## Download & install (regular users — recommended)

You do **not** need Unity and you do **not** need to compile anything. Use the prebuilt Windows release.

### 1. Download the prebuilt zip

1. Open this repo’s **[Releases](https://github.com/TheChrisHatfield/StableProjectorz/releases)** page.
2. Open the latest release.
3. Download **`StableProjectorz-Win64-IL2CPP-portable.zip`**.

### 2. Extract it

1. Right-click the zip → **Extract All…** (or unzip with 7-Zip / WinRAR).
2. Choose a simple folder you can find again, for example:  
   `C:\StableProjectorz\`
3. After extracting you should see a folder named **`StableProjectorz-Win64`**.

**Do not** move files out of that folder or rename the inner pieces. The layout must stay like this (same idea as a local `Build_IL2CPP` install):

```text
StableProjectorz-Win64\
  StableProjectorz.exe          ← the app
  UnityPlayer.dll
  GameAssembly.dll
  … other player files …
  StableProjectorz_Data\
  D3D12\
  sd-webui-forge-neo\           ← Forge Neo (required; sits next to the exe)
    webui-user.bat
    webui.bat
    launch.py
    models\
    …
```

StableProjectorz finds **Forge Neo** automatically because `sd-webui-forge-neo` lives **next to** `StableProjectorz.exe`. If you separate those folders, the diffusion backend will not start.

### 3. Install / first-time setup

1. **Windows 64-bit PC** with a recent **NVIDIA GPU** and up-to-date GPU drivers (Forge Neo / Stable Diffusion need this for generation).
2. **Internet** on the first launch so Forge Neo can create its Python environment and download runtime packages.
3. **Git for Windows** is recommended (Forge Neo’s installer may call `git`). Install from [https://git-scm.com/download/win](https://git-scm.com/download/win) if you do not have it.
4. Add at least one Stable Diffusion **checkpoint** model:  
   put a `.safetensors` (or `.ckpt`) file into  
   `StableProjectorz-Win64\sd-webui-forge-neo\models\Stable-diffusion\`  
   (that folder is empty in the zip on purpose — models are large and you choose your own).
5. Optional: add LoRAs under `sd-webui-forge-neo\models\Lora\`, VAEs under `models\VAE\`, and so on.

No Unity Editor install is required for the prebuilt.

### 4. Launch and run

1. Open `StableProjectorz-Win64`.
2. Double-click **`StableProjectorz.exe`**.
3. On startup the app looks for Forge Neo beside the exe and launches it (same flow as a local build). The first WebUI start can take **several minutes** while it creates a local `venv` and installs dependencies — leave it alone until it finishes.
4. When Forge is ready it listens on port **7860** (default). In StableProjectorz, use the **SERV** / connection UI to connect to that local Forge (same machine).
5. Import or generate a mesh, paint / mask as needed, then run generation from the normal UI.

**Tips**
* Keep the whole `StableProjectorz-Win64` folder together if you move the app to another drive.
* Closing StableProjectorz may leave a Forge / console process running; you can close that window when you are done.
* If generation never starts, confirm Forge Neo is running, a model is in `models\Stable-diffusion\`, and SERV shows connected on **:7860**.

### 5. What this zip is (and is not)

* **Is:** a portable Windows player + a clean **Forge Neo** tree, laid out like a working local install, with **no** build-machine usernames or drive letters baked in.
* **Is not:** a copy of a giant local Forge with your personal models / Python `venv` (those are created on *your* PC on first run).

Full packaging notes for maintainers: **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)** → *Portable GitHub Release zip*.

---

## Setup & building

### Portable executable (no Unity required)

Most people should run the prebuilt Windows player — you do not need to compile.

**Where to find it**
*   **GitHub Releases (main portable app):** open **[Releases](https://github.com/TheChrisHatfield/StableProjectorz/releases)** on this repo (`download-manager-2` / latest). Download **`StableProjectorz-Win64-IL2CPP-portable.zip`** (for example from release `win64-portable-2026-12-01`).
*   **After you unpack / build locally:** the executable is `StableProjectorz.exe` inside `StableProjectorz-Win64\` (release zip) or `Build_IL2CPP\StableProjectorz.exe` (dev build). Forge Neo must sit beside it as `sd-webui-forge-neo\`.
*   **In-app Download Manager 2:** used for **Gen3D catalog packs** and related installers once the app is running — it is **not** where the portable `StableProjectorz.exe` zip is published. Get the app zip from **Releases** (full steps above under **Download & install**).

**How to use the portable executable**
1. Download `StableProjectorz-Win64-IL2CPP-portable.zip` from **Releases**.
2. Extract the zip to a folder you can find later (for example `C:\StableProjectorz\`).
3. Open the extracted **`StableProjectorz-Win64`** folder. Keep every file together — especially `StableProjectorz.exe` and `sd-webui-forge-neo\`.
4. Put at least one Stable Diffusion checkpoint into  
   `StableProjectorz-Win64\sd-webui-forge-neo\models\Stable-diffusion\`.
5. Double-click **`StableProjectorz.exe`**.
6. Wait for Forge Neo on first launch (it may create a local Python environment; this can take several minutes).
7. In the app, connect **SERV** to local Forge on port **7860**, then import or generate a mesh and run texturing as usual.

### Build from source (developers)

Use this path only if you want to change the code or build your own exe. Regular users should use the portable executable steps above (or **Download & install**).

*   **Requirements:** Unity 6 (6000.x). Unity Personal is free and includes the full Editor. Install the **Windows Build Support (IL2CPP)** module in Unity Hub for the same editor version as `ProjectSettings/ProjectVersion.txt`.
*   **Codebase:** Located entirely in `Assets/_gm`.
*   **Windows one-click build:** Double-click **`build_for_testing.bat`** in the repo root (same folder as `Assets`). First run often takes 10–30 minutes. Output: `Build_IL2CPP\StableProjectorz.exe` (keep `sd-webui-forge-neo` next to that exe, same layout as the release zip). Full steps and troubleshooting: **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)**.
*   **Package a portable zip** (player + clean Neo):  
    `powershell -ExecutionPolicy Bypass -File .\scripts\package_portable_release.ps1`  
    → writes `dist\StableProjectorz-Win64-IL2CPP-portable.zip` (same layout as the GitHub Release asset).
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
*   **Pipeline:** `StableDiffusion_Hub` → `SD_Generate_PayloadMaker` → `SD_Generate_NetworkSender` (Talks to A1111/Forge via JSON).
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

## 🔌 9. Add-on System (Fully Fleshed Out!)

StableProjectorz includes a **comprehensive add-on system** with two powerful capabilities:

**External Control API** - Control and automate StableProjectorz from external programs, scripts, and web applications via Python API or HTTP REST API. This is a production-ready API system with extensive capabilities.

**Internal Add-ons** - Install and manage add-ons that work within StableProjectorz itself (Blender-style). Simply drag-and-drop zip files to install, or use the Add-on Manager panel. Enable/disable add-ons, create custom tools, and extend functionality directly within the application.

### 🚀 Two Ways to Connect

**Python API (TCP JSON-RPC)** - Port 5555
*   Fast, efficient for Python scripts and automation
*   Persistent connections with full bidirectional communication
*   Use the included `spz.py` library - no installation needed!

**HTTP REST API** - Port 5557
*   Standard HTTP protocol - works with any language or tool
*   Perfect for web dashboards, JavaScript, and remote control
*   CORS enabled for web applications
*   No library needed - just make HTTP requests!

### ✨ Complete Feature Set

The add-on system provides programmatic access to:

*   **Camera Control** - Move, rotate, adjust FOV, get all camera info
*   **Mesh Operations** - Position, rotation, scale, visibility, selection (with batch operations)
*   **Scene Information** - Mesh counts, IDs, bounds, selection status
*   **Stable Diffusion** - Set prompts, trigger generation, check status, stop generation
*   **3D Generation** - Trigger 3D model generation, check status
*   **Projection Cameras** - Control projection camera positions and rotations
*   **Project Management** - Save/load projects, get project info (path, version, data directory)
*   **ControlNet** - Enable/disable units, set weights, get/set models
*   **Background/Skybox** - Set/get skybox colors, check gradient status
*   **Export Operations** - Export 3D models with textures, projection textures, view textures
*   **Workflow Control** - Get/set workflow mode
*   **Dynamic UI Creation** - Create panels, sliders, text inputs, dropdowns from add-ons

### 📚 Comprehensive Documentation

*   **[Getting Started Guide](Assets/_gm/Features/AddonSystem/GETTING_STARTED.md)** - Beginner-friendly 5-minute quick start
*   **[User Guide](Assets/_gm/Features/AddonSystem/USER_GUIDE.md)** - Complete guide with examples and troubleshooting
*   **[Quick Reference](Assets/_gm/Features/AddonSystem/QUICK_REFERENCE.md)** - Cheat sheet for common commands
*   **[REST API Documentation](Assets/_gm/Features/AddonSystem/REST_API_DOCUMENTATION.md)** - Complete HTTP API reference

### 💡 Quick Examples

**Python:**
```python
import spz
api = spz.get_api()
api.cameras.set_pos(0, 1.0, 2.0, 3.0)
api.sd.trigger_generation()
```

**HTTP/JavaScript:**
```javascript
fetch('http://localhost:5557/api/v1/scene/info')
  .then(r => r.json())
  .then(console.log);
```

**cURL:**
```bash
curl http://localhost:5557/api/v1/scene/info
```

### 🎯 Use Cases

**External Control:**
*   **Automation** - Automate repetitive workflows and batch operations
*   **Custom Tools** - Build your own control panels and dashboards
*   **Integration** - Connect StableProjectorz with other tools and pipelines
*   **Remote Control** - Control StableProjectorz from another computer or device
*   **Scripting** - Write Python scripts for complex multi-step operations

**Internal Add-ons:**
*   **Extend Functionality** - Install add-ons that add new features directly to StableProjectorz
*   **Custom Workflows** - Create add-ons for specialized workflows
*   **UI Extensions** - Add custom panels, buttons, and tools within the application
*   **Easy Installation** - Drag-and-drop zip files or use the Add-on Manager (just like Blender!)

### 📦 What's Included

*   **Python Client Library** (`Assets/StreamingAssets/AddonSystem/spz.py`) - Ready to use
*   **HTTP REST API Server** - Built-in web server for remote access
*   **Add-on Installation System** - Drag-and-drop zip installation (Blender-style)
*   **Add-on Manager UI** - Manage, enable/disable, and remove add-ons
*   **Example Add-ons** (`Assets/StreamingAssets/Addons/`) - Learn from working examples
*   **Full Documentation** - Multiple guides for all skill levels
*   **Production Ready** - Validated, error-handled, and performance-optimized

**See [Add-on System Documentation](Assets/_gm/Features/AddonSystem/README.md) for complete details!**