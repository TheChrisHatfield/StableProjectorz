# Autonomous hunt loop driver: run EditMode contract tests for a loop range, then advance state.
param(
    [int]$FromLoop = 139,
    [int]$ToLoop = 143,
    [string]$ProjectRoot = "F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz"
)

$ErrorActionPreference = "Stop"
$runTests = Join-Path $ProjectRoot ".tmp_run_editmode.ps1"
if (-not (Test-Path $runTests)) {
    Write-Error "Missing $runTests"
}

for ($n = $FromLoop; $n -le $ToLoop; $n++) {
    $filter = "HuntLoop${n}ContractTests"
    Write-Host "=== $filter ==="
    & $runTests -Filter $filter
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$statePath = Join-Path $ProjectRoot ".hive\hunt-loop-state.json"
if (Test-Path $statePath) {
    $state = Get-Content $statePath -Raw | ConvertFrom-Json
    $state.last_completed_loop = $ToLoop
    $state.next_loop = $ToLoop + 1
    $state | ConvertTo-Json | Set-Content $statePath -Encoding utf8
}

Write-Host "Hunt loop $FromLoop..$ToLoop contract tests finished."
