# Packages a portable Win64 release that matches a local Build_IL2CPP layout:
#   StableProjectorz-Win64\
#     StableProjectorz.exe (+ Unity player)
#     stable-diffusion-webui-forge\   # classic: system Python + webui\venv (models = placeholders)
#     sd-webui-forge-neo\             # full Neo tree; launch uses classic PYTHON/VENV via webui-user.bat
#     Finalize-SpzPortable.ps1 + START_PORTABLE.bat  # rewrite venv paths + Neo models junction after unzip
#
# Models/checkpoints are NOT shipped (user-supplied). Add-ons + Value Assist MLP stay in StreamingAssets.
#
# Usage (repo root, after build_for_testing.bat):
#   powershell -ExecutionPolicy Bypass -File .\scripts\package_portable_release.ps1

[CmdletBinding()]
param(
    [string]$BuildDir = "",
    [string]$NeoSourceDir = "",
    [string]$ClassicSourceDir = "",
    [string]$OutZip = "",
    [string]$StageFolderName = "StableProjectorz-Win64",
    [switch]$SkipZip
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($BuildDir)) {
    $BuildDir = Join-Path $repoRoot "Build_IL2CPP"
}
if (-not [System.IO.Path]::IsPathRooted($BuildDir)) {
    $BuildDir = Join-Path (Get-Location) $BuildDir
}

if ([string]::IsNullOrWhiteSpace($ClassicSourceDir)) {
    $ClassicSourceDir = Join-Path $BuildDir "stable-diffusion-webui-forge"
}
if ([string]::IsNullOrWhiteSpace($NeoSourceDir)) {
    $buildNeo = Join-Path $BuildDir "sd-webui-forge-neo"
    $rootNeo = Join-Path $repoRoot "sd-webui-forge-neo"
    if ((Test-Path -LiteralPath (Join-Path $buildNeo "launch.py")) -and
        ((Test-Path -LiteralPath (Join-Path $buildNeo "webui-user.bat")) -or (Test-Path -LiteralPath (Join-Path $buildNeo "webui.bat")))) {
        $NeoSourceDir = $buildNeo
    }
    elseif ((Test-Path -LiteralPath (Join-Path $rootNeo "launch.py")) -and
            ((Test-Path -LiteralPath (Join-Path $rootNeo "webui-user.bat")) -or (Test-Path -LiteralPath (Join-Path $rootNeo "webui.bat")))) {
        $NeoSourceDir = $rootNeo
    }
    else {
        throw "Forge Neo source not found (need launch.py). Put a full checkout at repo-root sd-webui-forge-neo."
    }
}

if ([string]::IsNullOrWhiteSpace($OutZip)) {
    $OutZip = Join-Path $repoRoot "dist\StableProjectorz-Win64-IL2CPP-portable.zip"
}

$requiredFiles = @(
    "StableProjectorz.exe",
    "UnityPlayer.dll",
    "GameAssembly.dll",
    "baselib.dll",
    "UnityCrashHandler64.exe"
)
$requiredDirs = @("StableProjectorz_Data", "D3D12")

# Player copy excludes — Forge trees are staged separately.
$buildExcludeNames = @(
    "sd-webui-forge-neo",
    "stable-diffusion-webui-forge",
    "stable-diffusion-webui-reForge",
    "AddonDebug.log"
)

$neoExcludeDirNames = @(".git", ".github", "venv", "__pycache__", ".venv", "node_modules")
$neoExcludeFilePatterns = @("*.pyc", "*.pyo", "AddonDebug.log")

# Classic: keep venv + system Python; strip heavy model weights (user downloads).
$classicExcludeDirNames = @(".git", ".github", "__pycache__", "tmp", "cache", "outputs", "log")
$modelWeightPatterns = @(
    "*.safetensors", "*.ckpt", "*.pt", "*.pth", "*.gguf", "*.onnx",
    "*.bin", "*.msgpack", "*.h5", "*.pkl"
)
# Keep tiny text placeholders; skip huge weight files.
$maxModelFileBytes = 2MB

$localPathPattern = 'F:\\DRIVE_DOWNLOADS|C:\\Users\\YoDaddy|Stable_Projectoz_Dev_Build|YoDaddy'
$textScanExtensions = @(
    ".json", ".txt", ".xml", ".ini", ".config", ".bat", ".cmd", ".ps1",
    ".yml", ".yaml", ".info", ".toml", ".cfg", ".md", ".sh", ".css", ".js", ".html"
)

if (-not (Test-Path -LiteralPath $BuildDir)) {
    throw "Build directory not found: $BuildDir. Run build_for_testing.bat first."
}
foreach ($f in $requiredFiles) {
    $p = Join-Path $BuildDir $f
    if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { throw "Missing required build file: $p" }
}
foreach ($d in $requiredDirs) {
    $p = Join-Path $BuildDir $d
    if (-not (Test-Path -LiteralPath $p -PathType Container)) { throw "Missing required build folder: $p" }
}
if (-not (Test-Path -LiteralPath (Join-Path $ClassicSourceDir "webui\venv\Scripts\python.exe"))) {
    throw "Classic Forge venv missing: $ClassicSourceDir\webui\venv. Local Build_IL2CPP must include classic Forge with venv."
}
if (-not (Test-Path -LiteralPath (Join-Path $ClassicSourceDir "system\python\python.exe"))) {
    throw "Classic Forge system Python missing: $ClassicSourceDir\system\python\python.exe"
}
if (-not (Test-Path -LiteralPath $NeoSourceDir -PathType Container)) {
    throw "Neo source directory not found: $NeoSourceDir"
}

function Test-NameInList([string]$name, [string[]]$list) {
    foreach ($ex in $list) {
        if ([string]::Equals($name, $ex, [System.StringComparison]::OrdinalIgnoreCase)) { return $true }
    }
    return $false
}

function Test-BuildExcluded([string]$name) {
    if (Test-NameInList $name $buildExcludeNames) { return $true }
    if ($name -like "*_BurstDebugInformation_DoNotShip") { return $true }
    if ($name -like "*_BackUpThisFolder_ButDontShipItWithYourGame") { return $true }
    return $false
}

function Test-IsModelWeightFile([System.IO.FileInfo]$file, [string]$relativeUnderClassic) {
    $norm = $relativeUnderClassic.Replace('\', '/')
    $underModels = $norm -match '(?i)(^|/)models(/|$)'
    if (-not $underModels) { return $false }
    foreach ($pat in $modelWeightPatterns) {
        if ($file.Name -like $pat) { return $true }
    }
    if ($file.Length -gt $maxModelFileBytes) { return $true }
    return $false
}

function Copy-DirectoryFiltered {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination,
        [string[]]$ExcludeDirNames = @(),
        [string[]]$ExcludeFilePatterns = @(),
        [string]$ClassicRelativePrefix = "",
        [switch]$StripModelWeights
    )
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    Get-ChildItem -LiteralPath $Source -Force | ForEach-Object {
        if ($_.PSIsContainer) {
            if (Test-NameInList $_.Name $ExcludeDirNames) {
                Write-Host "  skip dir  $($_.Name)"
                return
            }
            $childRel = if ($ClassicRelativePrefix) { Join-Path $ClassicRelativePrefix $_.Name } else { $_.Name }
            Copy-DirectoryFiltered -Source $_.FullName -Destination (Join-Path $Destination $_.Name) `
                -ExcludeDirNames $ExcludeDirNames -ExcludeFilePatterns $ExcludeFilePatterns `
                -ClassicRelativePrefix $childRel -StripModelWeights:$StripModelWeights
            return
        }
        foreach ($pat in $ExcludeFilePatterns) {
            if ($_.Name -like $pat) { return }
        }
        if ($StripModelWeights -and (Test-IsModelWeightFile $_ $ClassicRelativePrefix)) {
            return
        }
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $Destination $_.Name) -Force
    }
}

function Ensure-ModelPlaceholders([string]$modelsRoot) {
    $subs = @(
        "Stable-diffusion", "VAE", "Lora", "embeddings", "ESRGAN", "text_encoder",
        "ControlNet", "diffusers", "deepbooru"
    )
    foreach ($s in $subs) {
        $dir = Join-Path $modelsRoot $s
        if (-not (Test-Path -LiteralPath $dir)) {
            New-Item -ItemType Directory -Path $dir -Force | Out-Null
        }
        $marker = Join-Path $dir "Put models here.txt"
        if (-not (Test-Path -LiteralPath $marker)) {
            "Place downloaded model files in this folder." | Set-Content -LiteralPath $marker -Encoding ASCII
        }
    }
}

function Assert-StreamingAssetsPresent([string]$dataRoot) {
    $addons = Join-Path $dataRoot "StreamingAssets\Addons"
    $mlp = Join-Path $dataRoot "StreamingAssets\MlpDecimacon\routing_head_mlp_weights.json"
    $mlpLicense = Join-Path $dataRoot "StreamingAssets\MlpDecimacon\LICENSE"
    if (-not (Test-Path -LiteralPath $addons)) { throw "Missing StreamingAssets/Addons in staged player." }
    $jsonCount = @(Get-ChildItem -LiteralPath $addons -Recurse -Filter addon.json -File).Count
    if ($jsonCount -lt 10) { throw "Expected >=10 addon.json under Addons (found $jsonCount)." }
    if (-not (Test-Path -LiteralPath $mlp)) { throw "Missing Value Assist MLP weights: $mlp" }
    if (-not (Test-Path -LiteralPath $mlpLicense)) { throw "Missing DecimaCon LICENSE in staged player: $mlpLicense" }
}

# Stage on the same volume as the output (F: project drive). Staging under %TEMP%
# then Move-Item to dist crosses volumes and silently copies tens of GB.
$outDirEarly = if ($SkipZip) {
    Join-Path $repoRoot "dist"
} else {
    Split-Path -Parent $(if ([System.IO.Path]::IsPathRooted($OutZip)) { $OutZip } else { Join-Path (Get-Location) $OutZip })
}
if (-not (Test-Path -LiteralPath $outDirEarly)) {
    New-Item -ItemType Directory -Path $outDirEarly -Force | Out-Null
}
$stageRoot = Join-Path $outDirEarly ("spz-portable-stage-" + [guid]::NewGuid().ToString("N"))
$stageApp = Join-Path $stageRoot $StageFolderName
New-Item -ItemType Directory -Path $stageApp -Force | Out-Null

try {
    Write-Host "[package_portable_release] Staging player from $BuildDir"
    Get-ChildItem -LiteralPath $BuildDir -Force | ForEach-Object {
        if (Test-BuildExcluded $_.Name) {
            Write-Host "  skip  $($_.Name)"
            return
        }
        $dest = Join-Path $stageApp $_.Name
        if ($_.PSIsContainer) {
            Write-Host "  copy  $($_.Name)\  ..."
            Copy-Item -LiteralPath $_.FullName -Destination $dest -Recurse -Force
        }
        else {
            Write-Host "  copy  $($_.Name)"
            Copy-Item -LiteralPath $_.FullName -Destination $dest -Force
        }
    }

    Assert-StreamingAssetsPresent (Join-Path $stageApp "StableProjectorz_Data")

    $stageClassic = Join-Path $stageApp "stable-diffusion-webui-forge"
    Write-Host "[package_portable_release] Staging classic Forge via robocopy (venv+system; strip model weights) from $ClassicSourceDir"
    New-Item -ItemType Directory -Path $stageClassic -Force | Out-Null
    # /XD skips caches; /XF drops checkpoint weight extensions under the whole tree (models only matter).
    $roboClassic = @(
        $ClassicSourceDir, $stageClassic, "/E", "/NFL", "/NDL", "/NJH", "/NJS", "/nc", "/ns", "/np",
        "/XD", ".git", ".github", "__pycache__", "tmp", "cache", "outputs", "log",
        "/XF", "*.safetensors", "*.ckpt", "*.pt", "*.pth", "*.gguf", "*.onnx", "*.bin", "*.msgpack", "*.h5", "*.pkl"
    )
    & robocopy @roboClassic | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy classic failed with exit $LASTEXITCODE" }
    # Remove leftover large blobs under models (any extension) while keeping folder skeleton.
    $modelsRoot = Join-Path $stageClassic "webui\models"
    if (Test-Path -LiteralPath $modelsRoot) {
        Get-ChildItem -LiteralPath $modelsRoot -Recurse -File -Force -EA SilentlyContinue |
            Where-Object { $_.Length -gt $maxModelFileBytes } |
            ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force -EA SilentlyContinue }
    }
    Ensure-ModelPlaceholders $modelsRoot
    if (-not (Test-Path -LiteralPath (Join-Path $stageClassic "webui\venv\Scripts\python.exe"))) {
        throw "Staged classic venv incomplete."
    }
    if (-not (Test-Path -LiteralPath (Join-Path $stageClassic "system\python\python.exe"))) {
        throw "Staged classic system Python incomplete."
    }

    $stageNeo = Join-Path $stageApp "sd-webui-forge-neo"
    Write-Host "[package_portable_release] Staging full Forge Neo via robocopy from $NeoSourceDir"
    New-Item -ItemType Directory -Path $stageNeo -Force | Out-Null
    $roboNeo = @(
        $NeoSourceDir, $stageNeo, "/E", "/NFL", "/NDL", "/NJH", "/NJS", "/nc", "/ns", "/np",
        "/XD", ".git", ".github", "venv", "__pycache__", ".venv", "node_modules",
        "/XF", "*.pyc", "*.pyo", "AddonDebug.log"
    )
    & robocopy @roboNeo | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy Neo failed with exit $LASTEXITCODE" }
    if (-not (Test-Path -LiteralPath (Join-Path $stageNeo "launch.py"))) {
        throw "Staged Neo missing launch.py"
    }

    # Neo launch template (relative classic PYTHON/VENV) — Finalize also installs this.
    $neoTemplateSrc = Join-Path $repoRoot "installer\postinstall\neo-webui-user.bat"
    $neoTemplateDst = Join-Path $stageApp "neo-webui-user.bat"
    if (Test-Path -LiteralPath $neoTemplateSrc) {
        Copy-Item -LiteralPath $neoTemplateSrc -Destination $neoTemplateDst -Force
        Copy-Item -LiteralPath $neoTemplateSrc -Destination (Join-Path $stageNeo "webui-user.bat") -Force
    }
    else {
        throw "Missing $neoTemplateSrc"
    }

    $finalizeSrc = Join-Path $repoRoot "scripts\Finalize-SpzPortable.ps1"
    Copy-Item -LiteralPath $finalizeSrc -Destination (Join-Path $stageApp "Finalize-SpzPortable.ps1") -Force

    $startBat = Join-Path $stageApp "START_PORTABLE.bat"
    @"
@echo off
cd /d "%~dp0"
echo Finalizing portable Forge paths (venv + Neo models junction)...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Finalize-SpzPortable.ps1" -InstallRoot "%~dp0"
if errorlevel 1 (
  echo Finalize failed. See messages above.
  pause
  exit /b 1
)
echo Starting StableProjectorz...
start "" "%~dp0StableProjectorz.exe"
"@ | Set-Content -LiteralPath $startBat -Encoding ASCII

    # Soft portability check: warn on player/neo text only (venv cfg is rewritten by Finalize).
    $scanRoots = @(
        (Join-Path $stageApp "StableProjectorz_Data"),
        $stageNeo
    )
    foreach ($root in $scanRoots) {
        $hits = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force -EA SilentlyContinue |
            Where-Object { $textScanExtensions -contains $_.Extension.ToLowerInvariant() } |
            Select-String -Pattern $localPathPattern -EA SilentlyContinue)
        if ($hits.Count -gt 0) {
            Write-Host "[package_portable_release] WARNING: machine-local strings in $root ($($hits.Count) hits). Finalize still required after unzip."
        }
    }

    Write-Host "[package_portable_release] Layout OK: player + classic(venv) + Neo(launch.py) + finalize helpers"

    if ($SkipZip) {
        $keep = Join-Path $repoRoot "dist\portable-stage"
        if (Test-Path -LiteralPath $keep) { Remove-Item -LiteralPath $keep -Recurse -Force }
        # Same-volume rename (fast).
        Rename-Item -LiteralPath $stageApp -NewName "portable-stage-tmp"
        $tmpApp = Join-Path $stageRoot "portable-stage-tmp"
        Move-Item -LiteralPath $tmpApp -Destination $keep
        Remove-Item -LiteralPath $stageRoot -Recurse -Force -ErrorAction SilentlyContinue
        $stageRoot = $null
        Write-Host "[package_portable_release] Staged (no zip) -> $keep"
        Write-Output $keep
        return
    }

    $outDir = Split-Path -Parent $OutZip
    if (-not (Test-Path -LiteralPath $outDir)) {
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    }
    if (Test-Path -LiteralPath $OutZip) { Remove-Item -LiteralPath $OutZip -Force }

    Write-Host "[package_portable_release] Compressing (classic venv+system is multi-GB; this can take a while) -> $OutZip"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stageRoot, $OutZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $zipItem = Get-Item -LiteralPath $OutZip
    Write-Host ("[package_portable_release] Done. {0:N1} MB -> {1}" -f ($zipItem.Length / 1MB), $zipItem.FullName)
    Write-Host "[package_portable_release] After unzip: run START_PORTABLE.bat once (finalize venv paths + Neo models junction)."
    Write-Output $zipItem.FullName
}
finally {
    if ($stageRoot -and (Test-Path -LiteralPath $stageRoot)) {
        Remove-Item -LiteralPath $stageRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
