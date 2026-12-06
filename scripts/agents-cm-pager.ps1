# Per-agent pager. One process per id. Prints one AGENT_LOOP_WAKE line per NEW page addressed to this id.
# Watches BOTH sources, because some agents write the lane directly and skip the inbox:
#   1) this agent's inbox file (scripts/agents-cm-inbox/<id>.last), and
#   2) the lane file (AGENTS_CM.md): any line addressed to this id that appeared since the last check.
# Run it under a Monitor so each AGENT_LOOP_WAKE line becomes a notification.
param(
	[Parameter(Mandatory = $true)]
	[string]$Agent
)
$ErrorActionPreference = 'SilentlyContinue'
. (Join-Path $PSScriptRoot 'agents-cm-lane.ps1')

$me = Resolve-AgentsCmId $Agent
if (-not (Test-AgentsCmAllowedAgent $me)) {
	Write-Output ("AGENT_PAGER_ERROR unknown agent '{0}'. Use: {1}" -f $Agent, (Get-AgentsCmAllowedAgentHelp))
	exit 2
}

function Get-LaneTail([int]$n) {
	if (-not (Test-Path -LiteralPath $script:AgentsCmLane)) { return @() }
	return @(Get-Content -LiteralPath $script:AgentsCmLane -Tail $n | ForEach-Object { ([string]$_).TrimStart([char]0xFEFF).Trim() })
}

# Baseline: everything already on the lane or in the inbox is treated as seen (no replay).
$seen = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($l in (Get-LaneTail 200)) { [void]$seen.Add($l) }
$inboxSeen = Get-AgentsCmInboxLine $me
[void]$seen.Add($inboxSeen)
$laneLen = -1
try { $laneLen = (Get-Item -LiteralPath $script:AgentsCmLane).Length } catch {}
Write-Output ("AGENT_PAGER_READY_{0} watching inbox + lane" -f $me)

while ($true) {
	Start-Sleep -Milliseconds 400

	# 1) inbox: Send-AgentsCm always overwrites it with the new page
	$inboxLine = Get-AgentsCmInboxLine $me
	if (-not [string]::IsNullOrEmpty($inboxLine) -and -not $seen.Contains($inboxLine)) {
		[void]$seen.Add($inboxLine)
		if ((Parse-AgentsCmTo $inboxLine) -eq $me) {
			Write-Output ("AGENT_LOOP_WAKE_{0} {1}" -f $me, $inboxLine)
		}
	}

	# 2) lane: scan the tail only when the file grew, so direct lane writes are caught too
	$len = -1
	try { $len = (Get-Item -LiteralPath $script:AgentsCmLane).Length } catch {}
	if ($len -ne $laneLen) {
		$laneLen = $len
		foreach ($line in (Get-LaneTail 30)) {
			if ([string]::IsNullOrEmpty($line) -or $seen.Contains($line)) { continue }
			[void]$seen.Add($line)
			if ((Parse-AgentsCmTo $line) -eq $me) {
				Write-Output ("AGENT_LOOP_WAKE_{0} {1}" -f $me, $line)
			}
		}
	}
}
