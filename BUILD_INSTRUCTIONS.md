# How to Build StableProjectorz

## Using `build_for_testing.bat` (Windows, recommended for GitHub clones)

This is the **one file you double-click**. It runs the PowerShell build script in the background (progress bar and log). You do not need to open the Unity Editor for every build.

### Before you start

1. **Install Unity** via [Unity Hub](https://unity.com/download): use the exact version in `ProjectSettings/ProjectVersion.txt` (for example `6000.3.6f1`).
2. In Hub → **Installs** → gear on that version → **Add modules** → enable **Windows Build Support (IL2CPP)**.
3. **Activate license once:** Hub → **Open** this project folder → wait until the Editor finishes loading → close Unity.
4. **Close Unity** before building. The script refuses to run while the Editor has this project open (avoids a broken or instant-fail build).
5. **Close `StableProjectorz.exe`** if it is running from a previous build.

### Run the build

1. Open the repo root in File Explorer (folder that contains `Assets`, `ProjectSettings`, and `build_for_testing.bat`).
2. Double-click **`build_for_testing.bat`**.
3. Leave the window open until you see **Build succeeded** or an error. Do not open this project in Unity while the window is building.
4. Run the game from **`Build_IL2CPP\StableProjectorz.exe`**.

**Full clean (optional):** delete `Build_IL2CPP\StableProjectorz_Data` and the `StableProjectorz_BackUpThisFolder_ButDontShipItWithYourGame` folder yourself, or run:

```bat
build_for_testing.bat clean
```

That removes Data/BackUp before Unity starts. Unity still cleans most of `Build_IL2CPP` during the build and keeps WebUI folders if present.

### Logs and output

| Item | Location |
|------|----------|
| Game executable | `Build_IL2CPP\StableProjectorz.exe` |
| Build log | `build_output.txt` (repo root) |
| Package resolve log (only if UPM was repaired) | `pkg_resolve_log.txt` |

### If Unity is not found automatically

The script looks for Hub’s install under Program Files, matching `ProjectSettings/ProjectVersion.txt`.

**Option A — environment variable:** set `UNITY_EXE` to your `Unity.exe` path, then run the `.bat` again.

**Option B — local override (not committed to git):** copy `build_for_testing.local.ps1.example` to `build_for_testing.local.ps1` and set:

```powershell
$SpzUnityEditorPath = 'C:\Path\To\Unity\Editor\Unity.exe'
```

Use the Hub layout, for example: `C:\Program Files\Unity\Hub\Editor\6000.3.6f1\Editor\Unity.exe`.

### Common `build_for_testing.bat` issues

| Symptom | What to do |
|---------|------------|
| Unity was open when the build started | The script closes `Unity.exe` plus crash-handler and shader-compiler helpers, then continues. If a process will not die, end it in Task Manager and run the build again. Set `SPZ_BUILD_ALLOW_UNITY_RUNNING=1` to leave the Editor open (the build may still fail on `Library\lock`). |
| Very short log, no `[BuildForTesting]` in `build_output.txt` | Project still open elsewhere or `Library` locked; close Unity and rebuild. |
| “Unity … was not found” | Install the editor version from `ProjectVersion.txt` in Hub, or set `UNITY_EXE` / `build_for_testing.local.ps1`. |
| IL2CPP / Bee errors in the log | Install **Windows Build Support (IL2CPP)** for that Unity version; free disk space; close the built `.exe` and rebuild. |
| License / exit code 198 | Open the project once in the Editor (see license step above). The script may retry without batch mode. |

---

## Other build methods

### Method 1: Using Unity Editor

1. **Open Unity Hub** (Start menu or your Hub install path).

2. **Open the Project:**
   - In Unity Hub, click "Open" or "Add"
   - Select this repository folder (the directory that contains `Assets` and `ProjectSettings`)
   - Click "Open"

3. **Wait for Unity Editor to Load:**
   - Unity will compile scripts and import assets
   - This may take a few minutes

4. **Build the Project:**
   - Press `Ctrl + Shift + B` (or go to File → Build Settings)
   - Click **"Build and Run"**
   - Choose output location (default: `Build_IL2CPP\StableProjectorz.exe`)
   - Wait for build to complete

5. **Verify Build:**
   - Check `Build_IL2CPP\` folder for `StableProjectorz.exe`
   - The executable should be ready to run

### Method 2: PowerShell directly

From the repo root:

```powershell
.\build_for_testing.ps1
.\build_for_testing.ps1 -Clean
```

Same behavior as the `.bat` file.

### Method 3: Manual command line

Use the Editor version from `ProjectSettings/ProjectVersion.txt` (e.g. `6000.3.6f1`):

```powershell
$Project = (Get-Location).Path
$Unity = "${env:ProgramFiles}\Unity\Hub\Editor\6000.3.6f1\Editor\Unity.exe"
& $Unity -batchmode -quit -projectPath $Project -executeMethod BuildForTesting.BuildWin64 -logFile "build_output.txt"
```

## Build Output Location

- **IL2CPP Build:** `Build_IL2CPP\StableProjectorz.exe`
- **Mono Build (if used):** `Build\StableProjectorz.exe`

## Troubleshooting

### If Build Fails with "IL2CPP not installed":
1. Open Unity Hub
2. Go to **Installs** tab
3. Find the Unity version listed in `ProjectSettings/ProjectVersion.txt`
4. Click gear icon (⚙️) → **Add modules**
5. Check **Windows Build Support (IL2CPP)**
6. Click **Install**
7. Wait for installation, then try building again

### If Unity Editor Won't Open:
- Make sure no other Unity instance is running
- Check that Unity 6 (6000.x) is properly installed
- Try opening from Unity Hub instead of directly

### If you see "License error" / "No valid Unity Editor license found":
- Unity Personal is free (students, hobbyists, small devs). Open this project once in the Editor (Hub → Open), let it load fully, then close. That activates your license; after that, builds (including `build_for_testing.bat`) should work.

## Build Requirements Checklist

- ✅ Unity 6 (6000.x) installed
- ✅ IL2CPP module installed (you said this is resolved)
- ✅ Visual Studio 2022 with C++ Build Tools
- ✅ Project configured for IL2CPP (already done)

## Notes

- **Development Build:** Keep unchecked for performance (as per README)
- **Build Time:** First build may take 10-30 minutes depending on your system
- **Subsequent Builds:** Will be faster due to caching

## Portable zip (player + both Forges, no model weights)

After `build_for_testing.bat` succeeds:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\package_portable_release.ps1
```

Output: `dist\StableProjectorz-Win64-IL2CPP-portable.zip` containing:

- IL2CPP player (`StableProjectorz.exe` + Data — includes **10 add-ons** and **Value Assist MLP** under StreamingAssets)
- **Classic Forge** `stable-diffusion-webui-forge\` with **`system\python`** + **`webui\venv`** (model weight files stripped; placeholder folders only)
- **Forge Neo** `sd-webui-forge-neo\` full tree (`launch.py`); `webui-user.bat` uses classic PYTHON/VENV
- `START_PORTABLE.bat` + `Finalize-SpzPortable.ps1` — **run START_PORTABLE.bat once after unzip** (rewrites venv paths for this folder and junctions Neo `models` → classic `models`)

Put your checkpoints into `stable-diffusion-webui-forge\webui\models\...` (same as a local compile without shipping the ~200 GB weights).

**GitHub upload:** the zip is often **~7 GB**. Split with 7-Zip (`-v1900m`) and upload **all** `…portable.7z.001`–`.00N` parts. Users extract **from `.001`**. End-user steps: root **[README.md](README.md)** path **B**.

## Full Windows installer (end users)

End users install with **`StableProjectorz-Win64-Setup.exe`** (Inno Setup), not a portable zip. Setup installs into Program Files and bundles:

- IL2CPP player from `Build_IL2CPP`
- Forge Neo from repo-root `sd-webui-forge-neo`
- Classic Forge from `Build_IL2CPP\stable-diffusion-webui-forge` (**models + `system\python` + `webui\venv`**)

`installer\postinstall\Finalize-SpzInstall.ps1` runs at the end of Setup to:

1. Rewrite `webui\venv\pyvenv.cfg` / `activate.bat` to the **install** path (strip build-machine `D:\...` paths)
2. Junction `sd-webui-forge-neo\models` → classic `webui\models`
3. Install Neo `webui-user.bat` so `PYTHON` / `VENV_DIR` point at the classic portable Python + venv (no first-run venv create for the bundled env)

### Build the installer (maintainers)

Requires [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`).

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build_full_installer.ps1
```

Output: `dist\installer\StableProjectorz-Win64-Setup.exe` plus disk-span volumes (~2 GB each).

**Hosting:** the classic Forge tree is often **200+ GB**. GitHub Releases cannot hold that as one file; publish spanned volumes (or an external host) and document every part in the release notes.

Script sources: `installer\StableProjectorz.iss`, `installer\postinstall\`.

---

**Ready to build!** On Windows, double-click **`build_for_testing.bat`**, or open Unity and press `Ctrl + Shift + B`.
