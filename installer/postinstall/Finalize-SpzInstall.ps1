# Relocate classic Forge venv paths to this install root and wire Forge Neo
# to classic models/venv so launch is install-and-run (no manual setup).
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$InstallRoot
)

$ErrorActionPreference = "Stop"
$InstallRoot = $InstallRoot.TrimEnd('\', '/')

$classicRoot = Join-Path $InstallRoot "stable-diffusion-webui-forge"
$classicWebui = Join-Path $classicRoot "webui"
$classicPython = Join-Path $classicRoot "system\python\python.exe"
$pyvenv = Join-Path $classicWebui "venv\pyvenv.cfg"
$activateBat = Join-Path $classicWebui "venv\Scripts\activate.bat"
$neoRoot = Join-Path $InstallRoot "sd-webui-forge-neo"
$neoModels = Join-Path $neoRoot "models"
$classicModels = Join-Path $classicWebui "models"
$neoUserBat = Join-Path $neoRoot "webui-user.bat"
$templateNeoBat = Join-Path $InstallRoot "installer\neo-webui-user.bat"

function Write-Log([string]$msg) {
    Write-Host "[Finalize-SpzInstall] $msg"
}

if (-not (Test-Path -LiteralPath $classicPython)) {
    throw "Bundled classic Forge python missing: $classicPython"
}
if (-not (Test-Path -LiteralPath $classicModels)) {
    throw "Bundled classic Forge models missing: $classicModels"
}

# --- Rewrite pyvenv.cfg to this install (no D:\ / build-machine paths) ---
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
    # VIRTUAL_ENV line may contain old absolute path; force install-local venv.
    $venvDir = Join-Path $classicWebui "venv"
    $text = [regex]::Replace($text, '(?m)^set VIRTUAL_ENV=.*$', "set VIRTUAL_ENV=$venvDir")
    Set-Content -LiteralPath $activateBat -Value $text -Encoding ASCII
    Write-Log "Rewrote activate.bat VIRTUAL_ENV"
}

# Strip leftover machine markers from a few classic config text files if present.
$scan = @(
    (Join-Path $classicWebui "config.json"),
    (Join-Path $classicWebui "ui-config.json"),
    (Join-Path $classicWebui "webui-user.bat"),
    (Join-Path $classicRoot "environment.bat"),
    (Join-Path $classicRoot "run.bat")
) | Where-Object { Test-Path -LiteralPath $_ }

foreach ($f in $scan) {
    $raw = Get-Content -LiteralPath $f -Raw -ErrorAction SilentlyContinue
    if ($null -eq $raw) { continue }
    if ($raw -match 'D:\\PROGRAM_FILES\\STABLE_PROJECTORZ|F:\\DRIVE_DOWNLOADS|C:\\Users\\YoDaddy') {
        Write-Log "WARNING: machine-local path string still present in $f (left unchanged if required by format)."
    }
}

# --- Neo: share classic models via junction (no duplicate ~195 GB) ---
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

# --- Neo webui-user.bat: relative PYTHON + VENV_DIR into classic (no first-run venv create) ---
if (-not (Test-Path -LiteralPath $templateNeoBat)) {
    throw "Missing template $templateNeoBat"
}
Copy-Item -LiteralPath $templateNeoBat -Destination $neoUserBat -Force
Write-Log "Installed Neo webui-user.bat (shared classic python/venv)"

# Ensure classic skip-install flags are NOT forcing skip if we need API — leave webui-user as authored.
Write-Log "Done. Install root: $InstallRoot"
