# Packages a portable Win64 release zip that mirrors the local install layout:
#   StableProjectorz-Win64\
#     StableProjectorz.exe (+ Unity player DLLs, D3D12, StableProjectorz_Data)
#     sd-webui-forge-neo\          # Forge Neo beside the exe (same discovery as Build_IL2CPP)
#
# Player comes from Build_IL2CPP. Neo comes from a clean portable tree (repo-root
# sd-webui-forge-neo by default): no venv, no .git, no machine-local absolute paths.
# Classic Forge / DoNotShip / logs are never shipped.
#
# Usage (from repo root):
#   powershell -ExecutionPolicy Bypass -File .\scripts\package_portable_release.ps1

[CmdletBinding()]
param(
    [string]$BuildDir = "",
    [string]$NeoSourceDir = "",
    [string]$OutZip = "",
    [string]$StageFolderName = "StableProjectorz-Win64"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($BuildDir)) {
    $BuildDir = Join-Path $repoRoot "Build_IL2CPP"
}
if (-not [System.IO.Path]::IsPathRooted($BuildDir)) {
    $BuildDir = Join-Path (Get-Location) $BuildDir
}

if ([string]::IsNullOrWhiteSpace($NeoSourceDir)) {
    # Prefer a full Neo tree in Build_IL2CPP (launch.py present); else repo-root checkout.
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
        throw "Forge Neo source not found. Expected launch.py + webui-user.bat/webui.bat under Build_IL2CPP\sd-webui-forge-neo or repo-root sd-webui-forge-neo."
    }
}
if (-not [System.IO.Path]::IsPathRooted($NeoSourceDir)) {
    $NeoSourceDir = Join-Path (Get-Location) $NeoSourceDir
}

if ([string]::IsNullOrWhiteSpace($OutZip)) {
    $OutZip = Join-Path $repoRoot "dist\StableProjectorz-Win64-IL2CPP-portable.zip"
}
if (-not [System.IO.Path]::IsPathRooted($OutZip)) {
    $OutZip = Join-Path (Get-Location) $OutZip
}

$requiredFiles = @(
    "StableProjectorz.exe",
    "UnityPlayer.dll",
    "GameAssembly.dll",
    "baselib.dll",
    "UnityCrashHandler64.exe"
)
$requiredDirs = @(
    "StableProjectorz_Data",
    "D3D12"
)

# Never copy these from Build_IL2CPP into the zip (machine WebUI / Unity leftovers / logs).
$buildExcludeNames = @(
    "sd-webui-forge-neo",                 # replaced by clean portable Neo below
    "stable-diffusion-webui-forge",
    "stable-diffusion-webui-reForge",
    "AddonDebug.log"
)

# Strip from Neo tree so the zip is environment-agnostic.
$neoExcludeDirNames = @(
    ".git",
    ".github",
    "venv",
    "__pycache__",
    ".venv",
    "node_modules"
)
$neoExcludeFilePatterns = @(
    "*.pyc",
    "*.pyo",
    "AddonDebug.log"
)

# Path leak patterns that bind the zip to this machine / username / drive.
$localPathPattern = 'F:\\DRIVE_DOWNLOADS|C:\\Users\\YoDaddy|Stable_Projectoz_Dev_Build|YoDaddy'

$textScanExtensions = @(
    ".json", ".txt", ".xml", ".ini", ".config", ".bat", ".cmd", ".ps1",
    ".yml", ".yaml", ".info", ".py", ".toml", ".cfg", ".md", ".sh", ".css", ".js", ".html"
)

if (-not (Test-Path -LiteralPath $BuildDir)) {
    throw "Build directory not found: $BuildDir. Run build_for_testing.bat first."
}
foreach ($f in $requiredFiles) {
    $p = Join-Path $BuildDir $f
    if (-not (Test-Path -LiteralPath $p -PathType Leaf)) {
        throw "Missing required build file: $p"
    }
}
foreach ($d in $requiredDirs) {
    $p = Join-Path $BuildDir $d
    if (-not (Test-Path -LiteralPath $p -PathType Container)) {
        throw "Missing required build folder: $p"
    }
}
if (-not (Test-Path -LiteralPath $NeoSourceDir -PathType Container)) {
    throw "Neo source directory not found: $NeoSourceDir"
}

function Test-NameInList([string]$name, [string[]]$list) {
    foreach ($ex in $list) {
        if ([string]::Equals($name, $ex, [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }
    return $false
}

function Test-BuildExcluded([string]$name) {
    if (Test-NameInList $name $buildExcludeNames) { return $true }
    if ($name -like "*_BurstDebugInformation_DoNotShip") { return $true }
    if ($name -like "*_BackUpThisFolder_ButDontShipItWithYourGame") { return $true }
    return $false
}

function Copy-DirectoryFiltered {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination,
        [string[]]$ExcludeDirNames = @(),
        [string[]]$ExcludeFilePatterns = @()
    )
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    Get-ChildItem -LiteralPath $Source -Force | ForEach-Object {
        if ($_.PSIsContainer) {
            if (Test-NameInList $_.Name $ExcludeDirNames) {
                Write-Host "  skip neo dir  $($_.Name)"
                return
            }
            Copy-DirectoryFiltered -Source $_.FullName -Destination (Join-Path $Destination $_.Name) `
                -ExcludeDirNames $ExcludeDirNames -ExcludeFilePatterns $ExcludeFilePatterns
            return
        }
        foreach ($pat in $ExcludeFilePatterns) {
            if ($_.Name -like $pat) {
                Write-Host "  skip neo file $($_.Name)"
                return
            }
        }
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $Destination $_.Name) -Force
    }
}

function Get-TextFilesForScan([string]$root) {
    Get-ChildItem -LiteralPath $root -Recurse -File -Force -ErrorAction SilentlyContinue |
        Where-Object {
            $ext = $_.Extension.ToLowerInvariant()
            $textScanExtensions -contains $ext
        }
}

function Assert-NoLocalPathLeaks([string]$root, [string]$label) {
    $files = @(Get-TextFilesForScan $root)
    Write-Host "[package_portable_release] Portability scan ($label): $($files.Count) text files"
    $hits = @($files | Select-String -Pattern $localPathPattern -ErrorAction SilentlyContinue)
    if ($hits.Count -gt 0) {
        $sample = ($hits | Select-Object -First 8 | ForEach-Object {
            $rel = $_.Path
            if ($rel.StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase)) {
                $rel = $rel.Substring($root.Length).TrimStart('\', '/')
            }
            "${rel}:$($_.LineNumber)"
        }) -join "; "
        throw "Refusing to package: machine-local path strings in $label ($sample)."
    }
}

$stageRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("spz-portable-" + [guid]::NewGuid().ToString("N"))
$stageApp = Join-Path $stageRoot $StageFolderName
New-Item -ItemType Directory -Path $stageApp -Force | Out-Null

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

$stageNeo = Join-Path $stageApp "sd-webui-forge-neo"
Write-Host "[package_portable_release] Staging portable Forge Neo from $NeoSourceDir"
Copy-DirectoryFiltered -Source $NeoSourceDir -Destination $stageNeo `
    -ExcludeDirNames $neoExcludeDirNames -ExcludeFilePatterns $neoExcludeFilePatterns

# Sanity: launcher must resolve webui-user.bat / webui.bat under Neo beside exe.
$neoLaunchOk = (Test-Path -LiteralPath (Join-Path $stageNeo "launch.py")) -and (
    (Test-Path -LiteralPath (Join-Path $stageNeo "webui-user.bat")) -or
    (Test-Path -LiteralPath (Join-Path $stageNeo "webui.bat"))
)
if (-not $neoLaunchOk) {
    Remove-Item -LiteralPath $stageRoot -Recurse -Force -ErrorAction SilentlyContinue
    throw "Staged sd-webui-forge-neo is incomplete (need launch.py and webui-user.bat or webui.bat)."
}
if (Test-Path -LiteralPath (Join-Path $stageNeo "venv")) {
    Remove-Item -LiteralPath $stageRoot -Recurse -Force -ErrorAction SilentlyContinue
    throw "Staged Neo still contains venv (absolute paths). Refusing to package."
}

Assert-NoLocalPathLeaks -root $stageApp -label "staged release"

$outDir = Split-Path -Parent $OutZip
if (-not (Test-Path -LiteralPath $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}
if (Test-Path -LiteralPath $OutZip) {
    Remove-Item -LiteralPath $OutZip -Force
}

Write-Host "[package_portable_release] Compressing -> $OutZip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageRoot, $OutZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Remove-Item -LiteralPath $stageRoot -Recurse -Force -ErrorAction SilentlyContinue

$zipItem = Get-Item -LiteralPath $OutZip
Write-Host ("[package_portable_release] Done. {0:N1} MB -> {1}" -f ($zipItem.Length / 1MB), $zipItem.FullName)
Write-Host "[package_portable_release] Layout: $StageFolderName\{player + sd-webui-forge-neo\} (mirrors Build_IL2CPP exe+Neo sibling layout)"
Write-Output $zipItem.FullName
