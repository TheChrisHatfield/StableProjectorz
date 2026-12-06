# Prove ping-pong: cursor pages b9 pager, b9 replies, cursor pager wakes.
# Also: five canonical ids; -Agent t9 / Tern_T9 launch; unknown -Agent refused.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'agents-cm-lane.ps1')
$pager = Join-Path $PSScriptRoot 'agents-cm-pager.ps1'

$want = @('b9', 'cursor', 't1', 'w5', 't9')
foreach ($id in $want) {
	if ($script:AgentsCmCanonicalIds -notcontains $id) { throw "canonical missing $id" }
}
if ((Resolve-AgentsCmId 'Tern_T9') -ne 't9') { throw 'Tern_T9 must resolve to t9' }

$bad = Start-Process -FilePath 'powershell' -ArgumentList @('-NoProfile', '-File', $pager, '-Agent', 'nope') -Wait -PassThru -WindowStyle Hidden
if ($bad.ExitCode -eq 0) { throw 'pager -Agent nope must fail' }

$dir = Join-Path $env:TEMP 'agents-cm-pager-demo'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$logB9 = Join-Path $dir 'b9.log'
$logCu = Join-Path $dir 'cursor.log'
$logT9 = Join-Path $dir 't9.log'
Remove-Item $logB9, $logCu, $logT9 -ErrorAction SilentlyContinue

$pB9 = Start-Process -FilePath 'powershell' -ArgumentList @('-NoProfile', '-File', $pager, '-Agent', 'b9') -RedirectStandardOutput $logB9 -WindowStyle Hidden -PassThru
$pCu = Start-Process -FilePath 'powershell' -ArgumentList @('-NoProfile', '-File', $pager, '-Agent', 'cursor') -RedirectStandardOutput $logCu -WindowStyle Hidden -PassThru
$pT9 = Start-Process -FilePath 'powershell' -ArgumentList @('-NoProfile', '-File', $pager, '-Agent', 'Tern_T9') -RedirectStandardOutput $logT9 -WindowStyle Hidden -PassThru
Start-Sleep -Milliseconds 800
$pT9.Refresh()
if (-not $pT9 -or $pT9.HasExited) { Stop-Process -Id $pB9.Id, $pCu.Id, $pT9.Id -Force -ErrorAction SilentlyContinue; throw 'pager -Agent Tern_T9 must stay running' }

$id = 'page-' + [DateTime]::UtcNow.ToString('HHmmss')
Send-AgentsCm -to 'b9' -from 'cursor' -task $id -body 'ping'
$deadline = [DateTime]::UtcNow.AddSeconds(12)
$b9Wake = $false
while ([DateTime]::UtcNow -lt $deadline) {
	if ((Test-Path $logB9) -and (Select-String -LiteralPath $logB9 -Pattern "AGENT_LOOP_WAKE_b9" -Quiet)) { $b9Wake = $true; break }
	Start-Sleep -Milliseconds 200
}
if (-not $b9Wake) { Stop-Process -Id $pB9.Id, $pCu.Id, $pT9.Id -Force -ErrorAction SilentlyContinue; throw 'b9 pager did not wake' }
if (Select-String -LiteralPath $logCu -Pattern 'AGENT_LOOP_WAKE_cursor' -Quiet -ErrorAction SilentlyContinue) {
	Stop-Process -Id $pB9.Id, $pCu.Id, $pT9.Id -Force -ErrorAction SilentlyContinue
	throw 'cursor pager woke on TO:b9 (false positive)'
}
if (Select-String -LiteralPath $logT9 -Pattern 'AGENT_LOOP_WAKE_t9' -Quiet -ErrorAction SilentlyContinue) {
	Stop-Process -Id $pB9.Id, $pCu.Id, $pT9.Id -Force -ErrorAction SilentlyContinue
	throw 't9 pager woke on TO:b9 (false positive)'
}

Send-AgentsCm -to 'cursor' -from 'b9' -task $id -body 'pong'
$deadline = [DateTime]::UtcNow.AddSeconds(12)
$cuWake = $false
while ([DateTime]::UtcNow -lt $deadline) {
	if ((Test-Path $logCu) -and (Select-String -LiteralPath $logCu -Pattern "AGENT_LOOP_WAKE_cursor" -Quiet)) { $cuWake = $true; break }
	Start-Sleep -Milliseconds 200
}
if (-not $cuWake) { Stop-Process -Id $pB9.Id, $pCu.Id, $pT9.Id -Force -ErrorAction SilentlyContinue; throw 'cursor pager did not wake on pong' }

# Concurrent N=3: same turn pages t9, b9, cursor; each inbox is one line.
$cid = 'conc-' + [DateTime]::UtcNow.ToString('HHmmss')
Send-AgentsCm -to 't9' -from 'cursor' -task $cid -body 'c-t9'
Send-AgentsCm -to 'b9' -from 'cursor' -task $cid -body 'c-b9'
Send-AgentsCm -to 'cursor' -from 'b9' -task $cid -body 'c-cu'
$deadline = [DateTime]::UtcNow.AddSeconds(12)
$wT9 = $false; $wB9 = $false; $wCu = $false
while ([DateTime]::UtcNow -lt $deadline) {
	if ((Test-Path $logT9) -and (Select-String -LiteralPath $logT9 -Pattern "c-t9" -Quiet)) { $wT9 = $true }
	if ((Test-Path $logB9) -and (Select-String -LiteralPath $logB9 -Pattern "c-b9" -Quiet)) { $wB9 = $true }
	if ((Test-Path $logCu) -and (Select-String -LiteralPath $logCu -Pattern "c-cu" -Quiet)) { $wCu = $true }
	if ($wT9 -and $wB9 -and $wCu) { break }
	Start-Sleep -Milliseconds 200
}
Stop-Process -Id $pB9.Id, $pCu.Id, $pT9.Id -Force -ErrorAction SilentlyContinue
if (-not ($wT9 -and $wB9 -and $wCu)) { throw "concurrent wakes t9=$wT9 b9=$wB9 cursor=$wCu" }
Write-Output "PAGER_ROUNDTRIP_OK $id conc=$cid ids=$($script:AgentsCmCanonicalIds -join ',')"
Write-Output "b9_log=$(Get-Content -LiteralPath $logB9 -Raw)"
Write-Output "cursor_log=$(Get-Content -LiteralPath $logCu -Raw)"
Write-Output "t9_log=$(Get-Content -LiteralPath $logT9 -Raw -ErrorAction SilentlyContinue)"
