# Builds the full StableProjectorz Windows installer (Inno Setup 6).
# Payload includes IL2CPP player + Forge Neo + classic Forge (models + venv).
# Maps short SUBST drives so deep Python package paths stay under MAX_PATH.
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

$playerRoot = Join-Path $RepoRoot "Build_IL2CPP"
$forgeRoot = Join-Path $RepoRoot "Build_IL2CPP\stable-diffusion-webui-forge"
$neoRoot = Join-Path $RepoRoot "sd-webui-forge-neo"

$required = @(
    (Join-Path $playerRoot "StableProjectorz.exe"),
    (Join-Path $playerRoot "StableProjectorz_Data"),
    (Join-Path $forgeRoot "webui\models"),
    (Join-Path $forgeRoot "webui\venv\pyvenv.cfg"),
    (Join-Path $forgeRoot "system\python\python.exe"),
    (Join-Path $neoRoot "launch.py"),
    (Join-Path $neoRoot "webui.bat"),
    (Join-Path $RepoRoot "installer\StableProjectorz.iss"),
    (Join-Path $RepoRoot "installer\postinstall\Finalize-SpzInstall.ps1")
)
foreach ($p in $required) {
    if (-not (Test-Path -LiteralPath $p)) {
        throw "Missing required path for full installer: $p"
    }
}

if (-not $SkipSizeCheck) {
    $bytes = (Get-ChildItem $forgeRoot -Recurse -File -Force -EA SilentlyContinue | Measure-Object Length -Sum).Sum
    $gb = [math]::Round($bytes / 1GB, 1)
    Write-Host "[build_full_installer] Classic Forge payload ~$gb GB (models+venv+system)."
    Write-Host "[build_full_installer] GitHub Releases cannot host this as one asset (~2 GB limit)."
    Write-Host "[build_full_installer] Output will be disk-spanned under dist\installer\."
}

$outDir = Join-Path $RepoRoot "dist\installer"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

# Short drive letters avoid MAX_PATH failures inside system\python\Lib\site-packages\...
$playerDrive = "P"
$forgeDrive = "G"
$neoDrive = "N"

function Clear-Subst([string]$letter) {
    $exists = cmd /c "subst" | Select-String -Pattern "^${letter}:" -SimpleMatch
    if ($exists) {
        cmd /c "subst ${letter}: /d" | Out-Null
    }
}

function Set-Subst([string]$letter, [string]$target) {
    Clear-Subst $letter
    $null = cmd /c "subst ${letter}: `"$target`""
    if ($LASTEXITCODE -ne 0) {
        throw "subst ${letter}: -> $target failed (exit $LASTEXITCODE). Close apps using that drive letter."
    }
    if (-not (Test-Path -LiteralPath "${letter}:\")) {
        throw "subst ${letter}: did not become available."
    }
    Write-Host "[build_full_installer] ${letter}: => $target"
}

$iss = Join-Path $RepoRoot "installer\StableProjectorz.iss"
try {
    Set-Subst $playerDrive $playerRoot
    Set-Subst $forgeDrive $forgeRoot
    Set-Subst $neoDrive $neoRoot

    Write-Host "[build_full_installer] Compiling with $iscc"
    Write-Host "[build_full_installer] Script $iss"

    & $iscc `
        "/DSpzRepoRoot=$RepoRoot" `
        "/DSpzPlayerRoot=${playerDrive}:" `
        "/DSpzForgeRoot=${forgeDrive}:" `
        "/DSpzNeoRoot=${neoDrive}:" `
        $iss
    if ($LASTEXITCODE -ne 0) {
        throw "ISCC failed with exit code $LASTEXITCODE"
    }
}
finally {
    Clear-Subst $playerDrive
    Clear-Subst $forgeDrive
    Clear-Subst $neoDrive
}

Write-Host "[build_full_installer] Done. See $outDir"
Get-ChildItem -LiteralPath $outDir | Sort-Object Name | Format-Table Name, Length, LastWriteTime -AutoSize
