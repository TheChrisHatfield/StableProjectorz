# Builds the full StableProjectorz Windows installer (Inno Setup 6).
# Payload includes IL2CPP player + Forge Neo + classic Forge (models + venv).
# Expect ~200+ GB source and a long compile; output under dist\installer\.
#
# Usage (repo root):
#   powershell -ExecutionPolicy Bypass -File .\scripts\build_full_installer.ps1

[CmdletBinding()]
param(
    [string]$RepoRoot = "",
    [switch]$SkipSizeCheck
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path -Parent $PSScriptRoot
}
$RepoRoot = (Resolve-Path -LiteralPath $RepoRoot).Path

$isccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    throw "Inno Setup 6 ISCC.exe not found. Install with: winget install JRSoftware.InnoSetup"
}

$required = @(
    (Join-Path $RepoRoot "Build_IL2CPP\StableProjectorz.exe"),
    (Join-Path $RepoRoot "Build_IL2CPP\StableProjectorz_Data"),
    (Join-Path $RepoRoot "Build_IL2CPP\stable-diffusion-webui-forge\webui\models"),
    (Join-Path $RepoRoot "Build_IL2CPP\stable-diffusion-webui-forge\webui\venv\pyvenv.cfg"),
    (Join-Path $RepoRoot "Build_IL2CPP\stable-diffusion-webui-forge\system\python\python.exe"),
    (Join-Path $RepoRoot "sd-webui-forge-neo\launch.py"),
    (Join-Path $RepoRoot "sd-webui-forge-neo\webui.bat"),
    (Join-Path $RepoRoot "installer\StableProjectorz.iss"),
    (Join-Path $RepoRoot "installer\postinstall\Finalize-SpzInstall.ps1")
)
foreach ($p in $required) {
    if (-not (Test-Path -LiteralPath $p)) {
        throw "Missing required path for full installer: $p"
    }
}

if (-not $SkipSizeCheck) {
    $forge = Join-Path $RepoRoot "Build_IL2CPP\stable-diffusion-webui-forge"
    $bytes = (Get-ChildItem $forge -Recurse -File -Force -EA SilentlyContinue | Measure-Object Length -Sum).Sum
    $gb = [math]::Round($bytes / 1GB, 1)
    Write-Host "[build_full_installer] Classic Forge payload ~$gb GB (models+venv+system)."
    Write-Host "[build_full_installer] GitHub Releases cannot host this as one asset (~2 GB limit)."
    Write-Host "[build_full_installer] Output will be disk-spanned under dist\installer\."
}

$outDir = Join-Path $RepoRoot "dist\installer"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$iss = Join-Path $RepoRoot "installer\StableProjectorz.iss"
Write-Host "[build_full_installer] Compiling with $iscc"
Write-Host "[build_full_installer] Script $iss"

& $iscc "/DSpzRepoRoot=$RepoRoot" $iss
if ($LASTEXITCODE -ne 0) {
    throw "ISCC failed with exit code $LASTEXITCODE"
}

Write-Host "[build_full_installer] Done. See $outDir"
Get-ChildItem -LiteralPath $outDir | Sort-Object Name | Format-Table Name, Length, LastWriteTime -AutoSize
