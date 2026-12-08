# StableProjectorz Add-on System

A powerful API system that allows you to control and automate StableProjectorz from external programs, scripts, and web applications.

## 🚀 Quick Start

### For Python Users

```python
import spz

# Connect to StableProjectorz
api = spz.get_api()

# Move camera
api.cameras.set_pos(0, 1.0, 2.0, 3.0)

# Get scene info
print(f"Total meshes: {api.scene.get_total_mesh_count()}")
```

### For Web/HTTP Users

```bash
# Get scene information
curl http://localhost:5557/api/v1/scene/info

# Move camera
curl -X POST http://localhost:5557/api/v1/cameras/0/position \
  -H "Content-Type: application/json" \
  -d '{"x": 1.0, "y": 2.0, "z": 3.0}'
```

## 📚 Documentation

- **[Getting Started Guide](GETTING_STARTED.md)** - Start here if you're new!
- **[REST API Documentation](REST_API_DOCUMENTATION.md)** - Complete HTTP API reference (every route, with request bodies)
- **[Python and JSON-RPC Reference](PYTHON_AND_RPC_API_REFERENCE.md)** - Python `spz` client, the TCP wire format, and the full RPC method catalog
- **[Hybrid API Implementation](HYBRID_API_IMPLEMENTATION.md)** - Architecture overview
- **[Edge Cases Analysis](EDGE_CASES_ANALYSIS.md)** - Error handling and validation

## 🎯 Features

### ✅ What You Can Do

- **Camera Control** - Move, rotate, adjust FOV
- **Mesh Operations** - Position, rotation, scale, selection
- **Scene Information** - Get mesh counts, bounds, IDs
- **Stable Diffusion / Forge Neo** - Set prompts, trigger generation, check status. Powered by **Forge Neo** with modern image models: **SD 1.5**, **SDXL** (and refiner), **Mugen**, **FLUX.1** and **FLUX.2-klein**, **Chroma**, **Lumina**, **Z-Image-Turbo**, **Anima**, **Wan 2.1**, **Qwen-Image**, **Krea-2**, **ERNIE-Image**, and **PiD**
- **Projection Cameras** - Control projection camera positions
- **Project Management** - Save/load projects programmatically
- **ControlNet** - Enable/disable units, set weights
- **Background/Skybox** - Adjust colors and gradients
- **UI Creation** - Create panels, buttons, sliders, inputs, dropdowns

### 🔌 Two Connection Methods

1. **Python API (TCP)** - Port 5555
   - Fast, efficient for Python scripts
   - Persistent connections
   - Use `spz.py` library

2. **HTTP REST API** - Port 5557
   - Works with any HTTP client
   - Perfect for web applications
   - No library needed

## 📦 Installation

### Installing Add-ons

StableProjectorz includes a **Blender-style add-on installation system**:

- **Drag-and-Drop:** Simply drag a zip file into the window to install
- **File Browser:** Use "Install from File" button in Add-on Manager
- **Management:** Enable/disable/remove add-ons from the Add-on Manager panel

See [Add-on Installation Guide](ADDON_INSTALLATION.md) for complete details.

### Python API Library

1. Copy `spz.py` from `Assets/StreamingAssets/AddonSystem/spz.py` to your project
2. That's it! No dependencies required.

### HTTP/Web

No installation needed! Just make HTTP requests to `http://localhost:5557/api/v1/`

## 💡 Examples

### Python Example: Camera Animation

```python
import spz
import math
import time

api = spz.get_api()

# Animate camera in a circle
for i in range(360):
    angle = i * math.pi / 180
    x = 5 * math.cos(angle)
    z = 5 * math.sin(angle)
    api.cameras.set_pos(0, x, 2.0, z)
    time.sleep(0.1)
```

### JavaScript Example: Web Dashboard

```javascript
// Get scene info
fetch('http://localhost:5557/api/v1/scene/info')
  .then(r => r.json())
  .then(data => {
    console.log(`Total meshes: ${data.total_meshes}`);
  });

// Move camera
fetch('http://localhost:5557/api/v1/cameras/0/position', {
  method: 'POST',
  headers: {'Content-Type': 'application/json'},
  body: JSON.stringify({x: 1.0, y: 2.0, z: 3.0})
});
```

### Batch Operations (Python)

```python
import spz

api = spz.get_api()

# Get all meshes
mesh_ids = api.scene.get_all_mesh_ids()

# Move all meshes up by 1 unit (batch operation - fast!)
positions = []
for mesh_id in mesh_ids:
    pos = api.models.get_pos(mesh_id)
    if pos:
        positions.append((pos['x'], pos['y'] + 1.0, pos['z']))

api.models.set_positions(mesh_ids, positions)
```

## 🏗️ Architecture

The add-on system uses a hybrid approach:

```
Python Addons  ──TCP (5555)──┐
                              ├──► JSON-RPC Dispatcher
Web/Remote     ──HTTP (5557)──┘
```

- **TCP JSON-RPC** - For Python add-ons (efficient, persistent)
- **HTTP REST API** - For web/remote clients (standard, flexible)

## 📋 API Overview

### Python API Structure

Every namespace is an attribute of `spz.get_api()`. Each method and its signature is listed in the [Python and JSON-RPC reference](PYTHON_AND_RPC_API_REFERENCE.md).

```python
api.addon          # Capabilities and context snapshot
api.agent_bridge   # SPZ MCP agent-bridge settings
api.cameras        # Viewport cameras: position, rotation, FOV
api.view_cameras   # Multi View Z slots: active, current, POVs, projection
api.models         # Meshes: selection, transforms, visibility, import
api.scene          # Mesh counts and bounds
api.sd             # Stable Diffusion: prompts, generate, status, ControlNet, skybox
api.gen3d          # 3D generation
api.export         # Texture and mesh export to a path
api.workflow       # Workflow mode
api.controlnet     # ControlNet units
api.background     # Skybox gradient colours
api.project        # Save and load project
api.projection     # Projection camera stack
api.ui             # Add-on panels, widgets, themes, icons
api.editor         # Side panel layout
api.display        # Windowed and fullscreen mode
api.ui_chrome      # Ribbon tabs, cursor, UI scale, status text, EventSystem
api.paint          # Brush, layers, palettes, viewport strokes
```

### HTTP REST API Structure

Base URL: `http://127.0.0.1:5557/api/v1`. Routes are grouped by area (`cameras`, `view-cameras`, `meshes`, `scene`, `sd`, `paint`, `ui`, `chrome`, and others). Every route, with its request body, is listed in the [REST reference](REST_API_DOCUMENTATION.md).

Examples:
- `GET /api/v1/cameras/0/position` - Get camera position
- `POST /api/v1/cameras/0/position` - Set camera position
- `GET /api/v1/scene/info` - Get scene information
- `POST /api/v1/sd/generate` - Trigger generation


## 🔧 Configuration

### Enable/Disable Servers

In Unity Inspector (`Addon_MGR` component):
- `_enableHttpServer` - Enable HTTP REST API (default: true)
- `_httpServerPort` - HTTP server port (default: 5557)
- `_serverPort` - TCP server port (default: 5555)

### CORS Settings

**FastAPI HTTP Server (Recommended):**
- Automatically started by the Python add-on server
- Default port: 5557
- Interactive docs: `http://localhost:5557/docs`
- Install dependencies: `pip install -r StreamingAssets/AddonSystem/requirements.txt`

The FastAPI server allows all origins (`allow_origins=["*"]`). The origin list is not configurable.

**Legacy C# HTTP Server (Deprecated):**
In Unity Inspector (`Addon_HttpServer` component):
- `_enableCors` - Enable CORS headers (default: true). There is no origin list; it allows all origins.

## 🐛 Troubleshooting

### Connection Issues

**Problem:** "Connection refused" or "Failed to connect"

**Solutions:**
1. Make sure StableProjectorz is running
2. Check Unity console for add-on system startup messages
3. Verify ports (5555 for Python, 5557 for HTTP)
4. Check firewall settings

### Python Import Errors

**Problem:** Can't import `spz` module

**Solutions:**
1. Copy `spz.py` to your project folder
2. Or add the folder to Python path:
   ```python
   import sys
   sys.path.append('/path/to/spz.py')
   ```

### CORS Errors (Browser)

**Problem:** Browser blocks requests

**Solutions:**
1. CORS is enabled by default
2. Make sure you're accessing from `localhost`
3. Check `_allowedOrigins` setting in Unity

## 📖 Full Documentation

- **[Getting Started](GETTING_STARTED.md)** - Beginner-friendly guide
- **[REST API Reference](REST_API_DOCUMENTATION.md)** - Complete HTTP API docs
- **[Edge Cases](EDGE_CASES_ANALYSIS.md)** - Error handling guide
- **[Implementation Details](HYBRID_API_IMPLEMENTATION.md)** - Architecture deep dive

## 🤝 Contributing

Found a bug or want to add a feature? Check the codebase structure:

- `FastPath_API.cs` - Core API implementation
- `Addon_SocketServer.cs` - TCP JSON-RPC server
- `http_server.py` - FastAPI HTTP REST API server (Python)
- `Addon_HttpServer.cs` - Legacy C# HTTP server (deprecated)
- `spz.py` - Python client library

## 📝 License

Part of the StableProjectorz project. See main project license.

## 🙏 Acknowledgments

Built for the StableProjectorz community to enable powerful automation and integration capabilities.

---

**Ready to get started?** Check out the [Getting Started Guide](GETTING_STARTED.md)!
