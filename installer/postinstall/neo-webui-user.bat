@echo off
REM Forge Neo user launch — uses the bundled classic Forge portable Python + venv
REM and shared models (junction created by Finalize-SpzInstall.ps1). Relative only.

set "SPZ_CLASSIC=%~dp0..\stable-diffusion-webui-forge"
set "PYTHON=%SPZ_CLASSIC%\system\python\python.exe"
set "VENV_DIR=%SPZ_CLASSIC%\webui\venv"
set "GIT="

set COMMANDLINE_ARGS=

call webui.bat
