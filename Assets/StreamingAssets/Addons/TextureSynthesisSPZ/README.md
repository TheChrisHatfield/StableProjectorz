# Texture Synthesis SPZ add-on

Friendly buttons for the [texture-synthesis-sdxl-lora](https://huggingface.co/dog-god/texture-synthesis-sdxl-lora) SDXL LoRA inside StableProjectorz.

## Before you start (one-time)

1. **Use SDXL in Forge/Neo** — this LoRA does not work on Flux/Klein-only setups.
2. **Download the LoRA** from Hugging Face and put the `.safetensors` file in your Forge **LoRA** folder.
3. **Match the name** — in the add-on panel, set **LoRA name** to the filename *without* `.safetensors` (must match what Forge expects in the prompt).
4. **Enable the add-on** — Add-on Manager → **Texture Synthesis (SDXL LoRA)** → Load.
5. **Open the ribbon tab** for this add-on and keep **depth ControlNet** on for projection work (recommended on the model card).

## Everyday use

1. Type what you are texturing in **Subject** (e.g. `rusty iron barrel, industrial`).
2. Set **Asset name** and **Export folder** (subdir under your project data dir).
3. Click a labeled map icon (Albedo, Normal, Roughness, …) — same idea as ART thumbnails on the ribbon.
4. SPZ fills prompts, generates, and (if enabled) saves `raw/{Asset}_{map}.png` and shows it on that icon.
5. **Generate all** runs each map, then can **Encode PBR pack** automatically.
6. Open `{Export folder}/pbr/` in Blender or Painter: `BaseColor.png`, `Normal.png`, `Roughness.png`, …

## PBR encoder

Converts AI exports into DCC-friendly names and formats (OpenGL normals, grayscale roughness/metal/AO). Install **Pillow** on the add-on Python for full conversion (`pip install pillow`). Without Pillow, files are copied with standard names only.

## Tips

- Generation size **1024** is the usual SDXL sweet spot.
- If the LoRA does nothing, the name in the panel almost always does not match the file on disk.
- Encoder improves usability; it is not a guarantee of physically correct PBR — review maps in your DCC.
