param([int]$Loop, [string]$Msg, [string[]]$Files)
$root = "F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz"
Set-Location $root
foreach ($f in $Files) {
    if (-not (Test-Path $f)) { Write-Error "Missing $f"; exit 1 }
    git add -- "$f"
}
git commit -m $Msg
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
git rev-parse --short HEAD
