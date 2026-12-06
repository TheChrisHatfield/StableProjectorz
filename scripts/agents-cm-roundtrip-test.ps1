# Canonical id list + alias resolve (lane lock helpers from the old turn protocol are gone).
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'agents-cm-lane.ps1')

$want = @('b9', 'cursor', 't1', 'w5', 't9')
$got = @($script:AgentsCmCanonicalIds)
if ($got.Count -ne $want.Count) { throw "canonical count $($got.Count) want $($want.Count)" }
foreach ($id in $want) {
	if ($got -notcontains $id) { throw "missing canonical id $id (have $($got -join ','))" }
}

$map = @{
	'b9'                  = 'b9'
	'stableprojectorz-b9' = 'b9'
	'cursor'              = 'cursor'
	'cursor-grok-4.6'     = 'cursor'
	't1'                  = 't1'
	't1-t3'               = 't1'
	'w5'                  = 'w5'
	'wave5'               = 'w5'
	't9'                  = 't9'
	'tern_t9'             = 't9'
}
foreach ($k in $map.Keys) {
	$r = Resolve-AgentsCmId $k
	if ($r -ne $map[$k]) { throw "Resolve-AgentsCmId $k => $r want $($map[$k])" }
}
if ((Resolve-AgentsCmId 'Tern_T9') -ne 't9') { throw 'Tern_T9 must resolve to t9' }
if (Test-AgentsCmAllowedAgent 'nope') { throw 'nope must not be allowed' }
if (-not (Test-AgentsCmAllowedAgent 'Tern_T9')) { throw 'Tern_T9 must be allowed' }
if ((Get-AgentsCmAllowedAgentHelp) -ne 'b9|cursor|t1|w5|t9') { throw "help $(Get-AgentsCmAllowedAgentHelp)" }

Write-Output "ROUNDTRIP_OK ids $($got -join ',')"
