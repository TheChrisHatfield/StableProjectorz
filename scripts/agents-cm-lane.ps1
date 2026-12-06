# Lane path + exclusive append. Dot-source from pagers/tests.
# Concurrent N-agent pages: each canonical id has a one-line inbox
# (scripts/agents-cm-inbox/<id>.last). Send writes inbox + appends AGENTS_CM.md.
# Pagers Tail-1 their own inbox only — never the whole lane.
$script:AgentsCmRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$script:AgentsCmLane = Join-Path $script:AgentsCmRoot 'AGENTS_CM.md'
$script:AgentsCmLock = Join-Path $script:AgentsCmRoot 'scripts\agents-cm.lock'
$script:AgentsCmInboxDir = Join-Path $script:AgentsCmRoot 'scripts\agents-cm-inbox'
. (Join-Path $PSScriptRoot 'agents-cm-ids.ps1')

function Resolve-AgentsCmId([string]$id) {
	if ([string]::IsNullOrWhiteSpace($id)) { return $id }
	$key = $id.Trim().ToLowerInvariant()
	if ($script:AgentsCmAliases.ContainsKey($key)) {
		return [string]$script:AgentsCmAliases[$key]
	}
	return $key
}

function Get-AgentsCmInboxPath([string]$id) {
	$n = Resolve-AgentsCmId $id
	if ([string]::IsNullOrWhiteSpace($n)) { return $null }
	if (-not (Test-Path -LiteralPath $script:AgentsCmInboxDir)) {
		New-Item -ItemType Directory -Force -Path $script:AgentsCmInboxDir | Out-Null
	}
	return (Join-Path $script:AgentsCmInboxDir ($n + '.last'))
}

function Get-AgentsCmInboxLine([string]$id) {
	$p = Get-AgentsCmInboxPath $id
	if ([string]::IsNullOrWhiteSpace($p) -or -not (Test-Path -LiteralPath $p)) { return '' }
	for ($i = 0; $i -lt 8; $i++) {
		try {
			$t = @(Get-Content -LiteralPath $p -Tail 1 -ErrorAction Stop)
			if ($t.Count -eq 0) { return '' }
			return ([string]$t[-1]).TrimStart([char]0xFEFF).Trim()
		} catch {
			Start-Sleep -Milliseconds 30
		}
	}
	return ''
}

function Get-AgentsCmLastLine {
	if (-not (Test-Path -LiteralPath $script:AgentsCmLane)) { return '' }
	$t = @(Get-Content -LiteralPath $script:AgentsCmLane -Tail 1)
	if ($t.Count -eq 0) { return '' }
	return [string]$t[-1]
}

function Parse-AgentsCmTo([string]$line) {
	$clean = $line.TrimStart([char]0xFEFF).Trim()
	if ($clean -match '^TO:([^\s|]+)') { return (Resolve-AgentsCmId $Matches[1]) }
	return $null
}

function Write-AgentsCmUtf8Line([string]$path, [string]$line, [bool]$append) {
	$dir = [System.IO.Path]::GetDirectoryName($path)
	if (-not (Test-Path -LiteralPath $dir)) {
		New-Item -ItemType Directory -Force -Path $dir | Out-Null
	}
	$mode = if ($append) { [System.IO.FileMode]::Append } else { [System.IO.FileMode]::Create }
	$enc = New-Object System.Text.UTF8Encoding $false
	$bytes = $enc.GetBytes($line + [Environment]::NewLine)
	$ok = $false
	for ($i = 0; $i -lt 12 -and -not $ok; $i++) {
		try {
			$fs = [System.IO.File]::Open($path, $mode, [System.IO.FileAccess]::Write, [System.IO.FileShare]::ReadWrite)
			try { $fs.Write($bytes, 0, $bytes.Length) } finally { $fs.Close() }
			$ok = $true
		} catch {
			Start-Sleep -Milliseconds 40
		}
	}
	if (-not $ok) { throw "could not write $path" }
}

function Acquire-AgentsCmLock([int]$timeoutMs = 8000) {
	$sw = [Diagnostics.Stopwatch]::StartNew()
	while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
		try {
			return [System.IO.File]::Open($script:AgentsCmLock, 'OpenOrCreate', 'ReadWrite', 'None')
		} catch {
			Start-Sleep -Milliseconds 80
		}
	}
	throw "agents-cm.lock busy"
}

function Send-AgentsCm([string]$to, [string]$from, [string]$task, [string]$body) {
	$toN = Resolve-AgentsCmId $to
	$fromN = Resolve-AgentsCmId $from
	$line = "TO:$toN | FROM:$fromN | $task | $body"
	$inbox = Get-AgentsCmInboxPath $toN
	$fs = Acquire-AgentsCmLock
	try {
		# Inbox first: that is the live page. Audit log second (may be locked by editors).
		Write-AgentsCmUtf8Line $inbox $line $false
		Write-AgentsCmUtf8Line $script:AgentsCmLane $line $true
	} finally {
		$fs.Close()
	}
}
