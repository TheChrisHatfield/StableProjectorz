# Texture Synthesis SPZ add-on

Friendly buttons for the **texture-synthesis-3d-base-condensed** SDXL LoRA inside StableProjectorz.

## Before you start (one-time)

1. **Use SDXL in Forge/Neo** — this LoRA does not work on Flux/Klein-only setups.
2. **Download the LoRA** and put the `.safetensors` file in your Forge **LoRA** folder.
3. **LoRA file** — put `texture-synthesis-3d-base-condensed.safetensors` in Forge’s LoRA folder. The add-on always injects that filename unless you open **Advanced** and type a different one (blank still falls back to the default).
4. **Enable the add-on** — Add-on Manager → **Texture Synthesis (SDXL LoRA)** → Load.
5. **Open the ribbon tab** and keep **depth ControlNet** on for projection work.

## Everyday use

1. **Subject** is used when the right-hand SD prompt is empty. If that prompt already has your description, map clicks inject colormap/LoRA tags into it and skip duplicates. **LoRA weight** (top of the tab, default 1) is how strongly Forge applies the texture LoRA. **View phrase** is a dropdown of camera templates (`(none)` recommended for UV sheets). **Custom view phrase** overrides the dropdown whenever it is not empty.
2. Set **Asset name** and **Export folder** (subdir under your project data dir).
3. Click a labeled map icon (Albedo, Normal, Roughness, …).
4. Albedo prompts look like: `colormap, albedo map, muted realistic colors, <lora:texture-synthesis-3d-base-condensed:1>, {subject}`. Forge only *loads* the LoRA from the angle-bracket tag; a plain `lora:name:1` is just prompt text.
5. **Generate all** runs each map, then can **Encode PBR pack** automatically.
6. Open `{Export folder}/pbr/` in Blender or Painter: `BaseColor.png`, `Normal.png`, `Roughness.png`, …

## PBR encoder

Converts AI exports into DCC-friendly names and formats (OpenGL normals, grayscale roughness/metal/AO). **Export & PBR** shows a **Pillow** field (`Installed — full PBR encode` or `Not installed — maps copy names only`). **Install Pillow** / **Uninstall Pillow** run pip on the add-on Python and refresh the field in place. Without Pillow, files are copied with standard names only.

## Tips

- After editing the add-on on disk, use **Load addons now** so Python re-imports (hot HTTP reload now invalidates bytecode).
- Generation size **1024** is the usual SDXL sweet spot.
- **Albedo** keeps your re-think slider and ControlNet stack (depth plus IP-Adapter). That is the portrait.
- **Normal, Roughness, Height, Specular, AO, Metallic** park IP-Adapter for that one generation, leave depth on, and raise re-think if it is below 0.85. Skin-tone sentences are left out of those prompts. When the map finishes, IP-Adapter, re-think, and the albedo positive/negative prompts go back.
