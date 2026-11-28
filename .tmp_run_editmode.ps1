# Helper: run Unity EditMode tests by filter and print a compact pass/fail summary.
param([Parameter(Mandatory=$true)][string]$Filter)

$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.6f1\Editor\Unity.exe"
$proj  = "F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz"
$res   = "$proj\.tmp_editmode_results.xml"
$log   = "$proj\.tmp_editmode_log.txt"

Remove-Item $res, $log -ErrorAction SilentlyContinue

# NOTE: never pass -quit with -runTests; the test runner exits on its own and -quit races it,
# aborting the run before any test executes (and leaving no results file).
& $unity -batchmode -projectPath $proj -runTests -testPlatform EditMode `
    -testFilter $Filter -testResults $res -logFile $log | Out-Null

if (-not (Test-Path $res)) {
    Write-Output "NO RESULTS FILE - run did not execute tests"
    if (Test-Path $log) {
        Select-String -Path $log -Pattern "error CS|Compilation failed|Aborting batchmode" |
            Select-Object -First 20 | ForEach-Object { $_.Line }
    }
    exit 1
}

$x = [xml](Get-Content $res)
$r = $x.'test-run'
Write-Output "RESULT=$($r.result) total=$($r.total) passed=$($r.passed) failed=$($r.failed) skipped=$($r.skipped)"

if ([int]$r.failed -gt 0) {
    Write-Output "--- failures ---"
    $x.SelectNodes("//test-case[@result='Failed']") | ForEach-Object {
        Write-Output ("FAILED: " + $_.fullname)
        $m = $_.SelectSingleNode("failure/message")
        if ($m) { Write-Output ("  " + $m.InnerText.Trim()) }
        $s = $_.SelectSingleNode("failure/stack-trace")
        if ($s) { ($s.InnerText.Trim() -split "`n" | Select-Object -First 6) | ForEach-Object { Write-Output ("    " + $_.Trim()) } }
    }
}
