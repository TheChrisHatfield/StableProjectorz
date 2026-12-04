### B. Compile from this repo (developers)

Use this only to change the code or make your own player / packs. Full bat / IL2CPP notes: **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)**.

1. **Unity 6** via [Unity Hub](https://unity.com/download) — exact version in `ProjectSettings/ProjectVersion.txt`. Add module **Windows Build Support (IL2CPP)**. Open this project once in the Editor (activates Personal license), then **close Unity**.
2. Double-click **`build_for_testing.bat`** in the repo root (same folder as `Assets`). Wait for **Build succeeded**. Play from `Build_IL2CPP\StableProjectorz.exe`.
3. **Installer pack** (Inno Setup 6; needs classic Forge **with models**, often **200+ GB**):
   `powershell -ExecutionPolicy Bypass -File .\scripts\build_full_installer.ps1`
   → `dist\installer\StableProjectorz-Win64-Setup.exe` + `Setup-*.bin`.

Maintainer detail for the installer pack lives in **[BUILD_INSTRUCTIONS.md](BUILD_INSTRUCTIONS.md)**.
