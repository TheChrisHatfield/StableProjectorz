# Canonical CM Pager agents + aliases. Dot-source from lane/pager/tests.
# Add or remove an id / alias HERE ONLY. Pager and lane have no N-cap and no
# hard-coded roster beyond this file (inbox is scripts/agents-cm-inbox/<id>.last).

$script:AgentsCmCanonicalIds = @('b9', 'cursor', 't1', 'w5', 't9')

# Extra spellings. Canonical ids are also valid inputs (filled below).
$script:AgentsCmAliases = @{
	'stableprojectorz-b9' = 'b9'
	'cursor-grok-4.6'     = 'cursor'
	't1-t3'               = 't1'
	'wave5'               = 'w5'
	'tern_t9'             = 't9'
}

foreach ($id in $script:AgentsCmCanonicalIds) {
	$script:AgentsCmAliases[$id] = $id
}

function Test-AgentsCmAllowedAgent([string]$id) {
	if ([string]::IsNullOrWhiteSpace($id)) { return $false }
	$key = $id.Trim().ToLowerInvariant()
	return $script:AgentsCmAliases.ContainsKey($key)
}

function Get-AgentsCmAllowedAgentHelp {
	return ($script:AgentsCmCanonicalIds -join '|')
}
