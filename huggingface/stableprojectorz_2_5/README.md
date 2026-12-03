---
license: agpl-3.0
tags:
  - stableprojectorz
  - windows-installer
pretty_name: StableProjectorz 2.5 Windows Installer
---

# StableProjectorz 2.5 — Windows installer

This Hugging Face repo hosts the **Windows installer payload** for [StableProjectorz](https://github.com/TheChrisHatfield/StableProjectorz): `StableProjectorz-Win64-Setup.exe` plus **85** Inno Setup disk volumes (`StableProjectorz-Win64-Setup-*.bin`).

**License:** [AGPL-3.0](https://www.gnu.org/licenses/agpl-3.0.html)

## Disk space

Plan **220+ GB free** on Windows 10/11 64-bit. The download is about **165 GB**. The installed tree (player + Forge Neo + classic Forge + bundled models) is typically **200+ GB**.

NVIDIA GPU recommended.

## Download every file into one folder

Inno Setup needs the `.exe` **and every** `.bin` in the **same folder**. Missing a volume means Setup cannot finish.

### Hugging Face CLI (recommended)

```bash
hf download ChristopherCandide/stableprojectorz_2_5 --local-dir StableProjectorz-Win64-Setup
```

Or with Python:

```bash
python -m huggingface_hub.cli.hf download ChristopherCandide/stableprojectorz_2_5 --local-dir StableProjectorz-Win64-Setup
```

### Pinokio (recommended for end users)

One listing, publisher **TheChrisHatfield**:

**[pinokio.computer/item?uri=https://github.com/TheChrisHatfield/StableProjectorz](https://pinokio.computer/item?uri=https://github.com/TheChrisHatfield/StableProjectorz)**

With Pinokio installed: [pinokio://?mode=download&url=https://github.com/TheChrisHatfield/StableProjectorz.git](pinokio://?mode=download&url=https://github.com/TheChrisHatfield/StableProjectorz.git)

Click **Install**. Pinokio pulls this Hugging Face repo in one `hf.download` (not file-by-file in the UI), then **Start** runs Setup.

### Manual

On this model page, download:

- `StableProjectorz-Win64-Setup.exe`
- `StableProjectorz-Win64-Setup-1.bin` through `StableProjectorz-Win64-Setup-85.bin`

into **one folder**. Do not skip numbers.

## Install

1. Keep the `.exe` and every `.bin` beside each other.
2. Run **`StableProjectorz-Win64-Setup.exe`**. The wizard asks for remaining disks in order.
3. Prefer an install path **without spaces** (default `C:\Program Files\StableProjectorz`).
4. Start from the Start Menu or `C:\Program Files\StableProjectorz\StableProjectorz.exe`.
5. Wait for Forge on **port 7860**. In the app, **SERV** → local Forge on **:7860**.

Uninstall via Add or Remove Programs.

## Backup host

The same volumes are also on GitHub Releases as a backup: [win64-installer-2026-12-02](https://github.com/TheChrisHatfield/StableProjectorz/releases/tag/win64-installer-2026-12-02). Prefer this Hugging Face repo for a single-folder `hf download`.

Source and license: [github.com/TheChrisHatfield/StableProjectorz](https://github.com/TheChrisHatfield/StableProjectorz) (AGPL-3.0).
