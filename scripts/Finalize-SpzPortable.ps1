# Relocate classic Forge venv paths to this portable root and wire Forge Neo
# to classic system Python + venv + models (junction). Run once after unzip
# (or whenever the folder is moved). Same contract as installer Finalize-SpzInstall.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$InstallRoot
)

$ErrorActionPreference = "Stop"
$InstallRoot = (Resolve-Path -LiteralPath $InstallRoot).Path.TrimEnd('\', '/')

$classicRoot = Join-Path $InstallRoot "stable-diffusion-webui-forge"
$classicWebui = Join-Path $classicRoot "webui"
$classicPython = Join-Path $classicRoot "system\python\python.exe"
$pyvenv = Join-Path $classicWebui "venv\pyvenv.cfg"
$activateBat = Join-Path $classicWebui "venv\Scripts\activate.bat"
$neoRoot = Join-Path $InstallRoot "sd-webui-forge-neo"
$neoModels = Join-Path $neoRoot "models"
$classicModels = Join-Path $classicWebui "models"
$neoUserBat = Join-Path $neoRoot "webui-user.bat"
$templateNeoBat = Join-Path $InstallRoot "neo-webui-user.bat"
if (-not (Test-Path -LiteralPath $templateNeoBat)) {
    $templateNeoBat = Join-Path $InstallRoot "installer\neo-webui-user.bat"
}

function Write-Log([string]$msg) {
    Write-Host "[Finalize-SpzPortable] $msg"
}

if (-not (Test-Path -LiteralPath $classicPython)) {
    throw "Bundled classic Forge python missing: $classicPython"
}
if (-not (Test-Path -LiteralPath (Join-Path $classicWebui "venv\Scripts\python.exe"))) {
    throw "Bundled classic Forge venv missing under $classicWebui\venv"
}
if (-not (Test-Path -LiteralPath $classicModels)) {
    New-Item -ItemType Directory -Path $classicModels -Force | Out-Null
}

# --- Rewrite pyvenv.cfg to this portable root ---
if (Test-Path -LiteralPath $pyvenv) {
    $pythonHome = Join-Path $classicRoot "system\python"
    $exe = Join-Path $pythonHome "python.exe"
    @"
home = $pythonHome
implementation = CPython
version_info = 3.10.6.final.0
virtualenv = 20.35.4
include-system-site-packages = false
base-prefix = $pythonHome
base-exec-prefix = $pythonHome
base-executable = $exe
"@ | Set-Content -LiteralPath $pyvenv -Encoding ASCII
    Write-Log "Rewrote pyvenv.cfg -> $pythonHome"
}

if (Test-Path -LiteralPath $activateBat) {
    $text = Get-Content -LiteralPath $activateBat -Raw
    $venvDir = Join-Path $classicWebui "venv"
    $text = [regex]::Replace($text, '(?m)^set VIRTUAL_ENV=.*$', "set VIRTUAL_ENV=$venvDir")
    Set-Content -LiteralPath $activateBat -Value $text -Encoding ASCII
    Write-Log "Rewrote activate.bat VIRTUAL_ENV"
}

# --- Neo: share classic models via junction (placeholders until user adds weights) ---
if (-not (Test-Path -LiteralPath $neoRoot)) {
    throw "Forge Neo folder missing: $neoRoot"
}
if (-not (Test-Path -LiteralPath (Join-Path $neoRoot "launch.py"))) {
    throw "Forge Neo incomplete (no launch.py): $neoRoot"
}

if (Test-Path -LiteralPath $neoModels) {
    $item = Get-Item -LiteralPath $neoModels -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        cmd /c "rmdir `"$neoModels`""
    }
    else {
        Remove-Item -LiteralPath $neoModels -Recurse -Force
    }
}
cmd /c "mklink /J `"$neoModels`" `"$classicModels`""
if ($LASTEXITCODE -ne 0) {
    throw "Failed to junction Neo models -> classic models"
}
Write-Log "Junction: sd-webui-forge-neo\models -> classic webui\models"

# --- Neo webui-user.bat: relative PYTHON + VENV_DIR into classic ---
if (-not (Test-Path -LiteralPath $templateNeoBat)) {
    # Inline fallback (same as installer\postinstall\neo-webui-user.bat)
    @"
@echo off
REM Forge Neo user launch — uses bundled classic Forge portable Python + venv.
set "SPZ_CLASSIC=%~dp0..\stable-diffusion-webui-forge"
set "PYTHON=%SPZ_CLASSIC%\system\python\python.exe"
set "VENV_DIR=%SPZ_CLASSIC%\webui\venv"
set "GIT="
set COMMANDLINE_ARGS=
call webui.bat
"@ | Set-Content -LiteralPath $neoUserBat -Encoding ASCII
}
else {
    Copy-Item -LiteralPath $templateNeoBat -Destination $neoUserBat -Force
}
Write-Log "Installed Neo webui-user.bat (shared classic python/venv)"
Write-Log "Done. Portable root: $InstallRoot"
