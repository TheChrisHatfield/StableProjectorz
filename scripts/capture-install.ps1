# capture-install.ps1
# Two modes:
#
#  1. Launch mode (default). Runs a Download Manager entry .bat (the same cmd /c call the hub makes)
#     and keeps EVERY line of its command-window output, timestamped.
#       scripts\capture-install.bat ["<entry bat>"]
#
#  2. Watch mode (-WatchPid, used by the hub). Does NOT start the bat. It follows a process the hub
#     already started: it tails the hub's stdout temp log (-TailLog, hidden mode only) and samples
#     bytes until that process has been gone and quiet for -IdleStopSeconds.
#       capture-install.ps1 -EntryBat "<bat>" -WatchPid <pid> [-TailLog "<hub temp log>"]
#
# Output folder: <repo>\logs\install-capture\<yyyyMMdd-HHmmss>\  (suffix -2, -3 if the second is taken)
#   capture.log    every line from the bat, in order, plus a heartbeat line after a silent stretch
#   progress.log   only lines that carry a byte count or a percent (download meters)
#   issues.log     only lines that look like errors / warnings / failed steps
#   phases.csv     lines that name a phase (downloading, installing, collecting, loading, ...)
#   system.txt     machine + pack state at the start (GPU, disk, init flag, folder listing, baselines)
#   inventory.csv  every file under the pack root at start: relative path, bytes
#   downloads.csv  one row per download (byte meter and/or pip banner size); rewritten live so a
#                  still-running watch already has first/last seen, expected MB, bytes seen, MB/s
#   samples.csv    one row per sample (default every 5 s, longer if the pack walk is slow): pack root MB,
#                  HF cache MB, pip cache MB, network MB received, MB/s for each, and active=1 when bytes move
#   activity.csv   the samples grouped into active / idle stretches with bytes moved in each (live)
#   priors.txt     backend size notes (~14GB total) as they appear — overall-download prior
#   live-metrics.txt  running totals (download count, pack/pip/hf/net MB) while the session is open
#   summary.txt    exit code, duration, line counts, byte totals before/after, active vs idle time,
#                  last 40 lines
#
# Pack root: the folder that contains code\ (walk up from the entry bat). Hub bats live in
# run-stableprojectorz\; bytes land in code\ / tools\, not in the bat folder.
# Watch tail: \r meters are line ends (same as the hub dock), not one blob at 100%.
#
# Usage (launch mode):
#   scripts\capture-install.bat
#   scripts\capture-install.bat "F:\...\trellis2-spz\run-stableprojectorz\run-stableprojectorz.bat"
#
# In launch mode the bat keeps running after install (it starts the server). Close the server window or
# press Ctrl+C here when you have seen what you need. Exit code: the bat's exit code (2 if the entry bat is missing).

[CmdletBinding()]
param(
    [string]$EntryBat = "",
    [string]$OutRoot = "",
    [int]$HeartbeatSeconds = 30,
    [int]$SampleSeconds = 5,
    [double]$ActiveMBps = 0.5,
    [int]$WatchPid = 0,
    [string]$TailLog = "",
    [int]$IdleStopSeconds = 120
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$watchMode = ($WatchPid -gt 0)

if([string]::IsNullOrWhiteSpace($EntryBat)){
    $EntryBat = Join-Path $repo "Build_IL2CPP\gen3d\trellis2-spz\run-stableprojectorz\run-stableprojectorz.bat"
}
if(-not (Test-Path -LiteralPath $EntryBat -PathType Leaf)){
    Write-Host "Entry bat not found: $EntryBat" -ForegroundColor Red
    exit 2
}
$EntryBat = (Resolve-Path -LiteralPath $EntryBat).Path
$batDir = Split-Path -Parent $EntryBat
# Entry bats sit in a how-to folder; models/venv land next to code\. Walk up to that pack root.
function Get-PackRoot([string]$fromDir){
    $d = $fromDir
    for($i = 0; $i -lt 6 -and -not [string]::IsNullOrEmpty($d); $i++){
        if(Test-Path -LiteralPath (Join-Path $d "code") -PathType Container){ return $d }
        $parent = Split-Path -Parent $d
        if([string]::IsNullOrEmpty($parent) -or $parent -eq $d){ break }
        $d = $parent
    }
    return $fromDir
}
$packDir = Get-PackRoot $batDir
$codeDir = Join-Path $packDir "code"
$hfDir = if($env:HF_HOME){ $env:HF_HOME } else { Join-Path $env:USERPROFILE ".cache\huggingface" }
$pipDir = if($env:PIP_CACHE_DIR){ $env:PIP_CACHE_DIR } else { Join-Path $env:LOCALAPPDATA "pip\Cache" }

if([string]::IsNullOrWhiteSpace($OutRoot)){
    $OutRoot = Join-Path $repo "logs\install-capture"
}
$stampName = Get-Date -Format "yyyyMMdd-HHmmss"
$session = Join-Path $OutRoot $stampName
# Two runs in the same second must not share (and overwrite) a session folder.
$n = 2
while(Test-Path -LiteralPath $session){ $session = Join-Path $OutRoot ($stampName + "-" + $n); $n++ }
New-Item -ItemType Directory -Path $session -Force | Out-Null

$logPath       = Join-Path $session "capture.log"
$progressPath  = Join-Path $session "progress.log"
$issuesPath    = Join-Path $session "issues.log"
$phasesPath    = Join-Path $session "phases.csv"
$systemPath    = Join-Path $session "system.txt"
$inventoryPath = Join-Path $session "inventory.csv"
$downloadsPath = Join-Path $session "downloads.csv"
$samplesPath   = Join-Path $session "samples.csv"
$activityPath  = Join-Path $session "activity.csv"
$priorsPath    = Join-Path $session "priors.txt"
$livePath      = Join-Path $session "live-metrics.txt"
$summaryPath   = Join-Path $session "summary.txt"

$utf8 = New-Object System.Text.UTF8Encoding($false)
function New-Writer([string]$path){
    $w = New-Object System.IO.StreamWriter($path, $false, $utf8)
    $w.AutoFlush = $true
    return $w
}

function Format-Csv([string]$v){ '"' + ($v -replace '"', '""') + '"' }

function Get-PortOpen([int]$port){
    $c = New-Object System.Net.Sockets.TcpClient
    try {
        $ar = $c.BeginConnect("127.0.0.1", $port, $null, $null)
        if(-not $ar.AsyncWaitHandle.WaitOne(200)){ return $false }
        return [bool]$c.Connected
    } catch { return $false } finally { $c.Close() }
}

function Get-FreeGB(){
    try {
        $root = [System.IO.Path]::GetPathRoot($packDir)
        return [math]::Round([System.IO.DriveInfo]::new($root).AvailableFreeSpace / 1GB, 2)
    } catch { return -1 }
}

# Cumulative bytes received across all network adapters; -1 when the counter is unavailable.
function Get-NetReceivedBytes(){
    # .NET counters: about 0.2 s per call. Get-NetAdapterStatistics took about 1.5 s, which stalled output reading.
    try {
        $total = [int64]0
        foreach($ni in [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces()){
            if($ni.OperationalStatus -eq [System.Net.NetworkInformation.OperationalStatus]::Up -and
               $ni.NetworkInterfaceType -ne [System.Net.NetworkInformation.NetworkInterfaceType]::Loopback){
                $total += $ni.GetIPv4Statistics().BytesReceived
            }
        }
        return $total
    } catch { return [int64]-1 }
}

# Files under a folder, excluding this capture's own session folder (matters if -OutRoot is inside the pack).
function Get-PathFiles([string]$path){
    Get-ChildItem -LiteralPath $path -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { -not $_.FullName.StartsWith($session, [StringComparison]::OrdinalIgnoreCase) }
}

# Total bytes of all files under a folder (0 when the folder does not exist).
function Get-TreeBytes([string]$path){
    if(-not (Test-Path -LiteralPath $path -PathType Container)){ return [int64]0 }
    $sum = (Get-PathFiles $path | Measure-Object -Property Length -Sum).Sum
    return [int64]$sum
}

# ---------------------------------------------------------------- system snapshot
$sys = New-Object System.Collections.Generic.List[string]
$sys.Add("capture started : " + (Get-Date).ToString("o"))
$sys.Add("mode            : " + $(if($watchMode){ "watch (pid " + $WatchPid + ", tail log " + $(if($TailLog){ $TailLog } else { "none, samples only" }) + ")" } else { "launch" }))
$sys.Add("entry bat       : " + $EntryBat)
$sys.Add("bat folder      : " + $batDir)
$sys.Add("pack folder     : " + $packDir + $(if($packDir -eq $batDir){ "  (no code\\ above the bat; sampling the bat folder)" } else { "  (code\\ pack root)" }))
$sys.Add("hf cache folder : " + $hfDir)
$sys.Add("pip cache folder: " + $pipDir)
$sys.Add("OS              : " + [Environment]::OSVersion.VersionString)
$sys.Add("PowerShell      : " + $PSVersionTable.PSVersion)
$sys.Add("user            : " + $env:USERNAME)
$sys.Add("free disk       : " + (Get-FreeGB) + " GB on " + [System.IO.Path]::GetPathRoot($packDir))
if(Get-Command nvidia-smi -ErrorAction SilentlyContinue){
    $sys.Add("nvidia-smi      : " + ((& nvidia-smi --query-gpu=name,memory.total,driver_version --format=csv,noheader 2>&1) -join " | "))
} else { $sys.Add("nvidia-smi      : not on PATH") }
$sys.Add("code\install.py : " + (Test-Path -LiteralPath (Join-Path $codeDir "install.py")))
$sys.Add("init flag       : " + (Test-Path -LiteralPath (Join-Path $codeDir "trellis2_init_done.txt")) + "  (True = the bat skips first-time install)")
$sys.Add("pack top level  : " + ((Get-ChildItem -LiteralPath $packDir -Name -ErrorAction SilentlyContinue) -join ", "))
$sys.Add("code top level  : " + ((Get-ChildItem -LiteralPath $codeDir -Name -ErrorAction SilentlyContinue) -join ", "))

# Byte baseline: full file inventory of the pack folder, HF cache total, and network counter, before the bat runs.
$invFiles = @(Get-PathFiles $packDir)
$packBytesBefore = [int64](($invFiles | Measure-Object -Property Length -Sum).Sum)
$hfBytesBefore = Get-TreeBytes $hfDir
$pipBytesBefore = Get-TreeBytes $pipDir
$netBytesBefore = Get-NetReceivedBytes
$invFiles | ForEach-Object {
    [pscustomobject]@{ path = $_.FullName.Substring($packDir.Length).TrimStart('\','/'); bytes = $_.Length }
} | Export-Csv -LiteralPath $inventoryPath -NoTypeInformation -Encoding UTF8
$sys.Add("pack bytes before: " + [math]::Round($packBytesBefore / 1MB, 1) + " MB in " + $invFiles.Count + " files")
$sys.Add("hf cache before  : " + [math]::Round($hfBytesBefore / 1MB, 1) + " MB (" + $hfDir + ")")
$sys.Add("pip cache before : " + [math]::Round($pipBytesBefore / 1MB, 1) + " MB (" + $pipDir + ")")
if($netBytesBefore -ge 0){
    $sys.Add("net received     : " + [math]::Round($netBytesBefore / 1MB, 1) + " MB cumulative (IPv4 counters of up non-loopback adapters; host-wide, includes other traffic)")
} else { $sys.Add("net received     : unavailable (network counter failed; network column stays empty)") }
[System.IO.File]::WriteAllLines($systemPath, $sys, $utf8)
$sys | ForEach-Object { Write-Host $_ -ForegroundColor DarkGray }

# ---------------------------------------------------------------- state
$meterPattern   = '(\d+(?:\.\d+)?)\s*([KMGT]?i?B?)\s*/\s*(\d+(?:\.\d+)?)\s*([KMGT]i?B)'
$speedPattern   = '(\d+(?:\.\d+)?)\s*([KMGT]i?B)\s*/\s*s(?:ec)?\b'
$percentPattern = '(\d+)%'
$issuePattern   = '(?i)\b(error|traceback|exception|failed|warning|could not|no matching distribution|not found)\b'
$phasePattern   = '(?i)\b(download(ing)?|install(ing)?|collect(ing)?|extract(ing)?|build(ing)?|compil(ing)?|load(ing)?|start(ing)?|complete[d]?|done|finished|error|failed)\b'
# progress.log keeps one line per whole-percent step per download (the meter redraws many times a second).
$lastBucket = @{}
# One record per byte-meter key (text before the meter): first/last seen, expected and seen bytes.
$downloads = @{}

function Get-UnitBytes([string]$unit){
    $k = $unit.ToUpperInvariant().Replace('I','').Replace('B','')
    switch($k){
        'K' { return 1KB }
        'M' { return 1MB }
        'G' { return 1GB }
        'T' { return 1TB }
        default { return 1 }
    }
}

# Returns @{ key; bucket; done; total; speed } for a line with a meter or a percent, otherwise $null.
# done/total are bytes (0 when the line only has a percent); speed is bytes/s or $null.
function Get-ProgressInfo([string]$text){
    $speed = $null
    $sp = [regex]::Match($text, $speedPattern)
    if($sp.Success){
        $speed = [double]::Parse($sp.Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture) * (Get-UnitBytes $sp.Groups[2].Value)
    }
    $m = [regex]::Match($text, $meterPattern)
    if($m.Success){
        $totalUnit = $m.Groups[4].Value
        $doneUnit = if([string]::IsNullOrEmpty($m.Groups[2].Value)){ $totalUnit } else { $m.Groups[2].Value }
        $total = [double]::Parse($m.Groups[3].Value, [Globalization.CultureInfo]::InvariantCulture) * (Get-UnitBytes $totalUnit)
        $done  = [double]::Parse($m.Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture) * (Get-UnitBytes $doneUnit)
        if($total -le 0){ return $null }
        $bucket = [int][math]::Floor(100.0 * $done / $total)
        $prefix = $text.Substring(0, $m.Index).Trim()
    } else {
        $p = [regex]::Match($text, $percentPattern)
        if(-not $p.Success){ return $null }
        $bucket = [int]$p.Groups[1].Value
        $prefix = $text.Substring(0, $p.Index).Trim()
        $done = [double]0
        $total = [double]0
    }
    if([string]::IsNullOrEmpty($prefix)){ $prefix = "_" }
    return @{ key = $prefix; bucket = $bucket; done = $done; total = $total; speed = $speed }
}

# pip/HF banner size: "Downloading torch-….whl (3461.4 MB)" — expected bytes before any meter tick.
function Get-BannerSize([string]$text){
    if($text -notmatch '(?i)Downloading'){ return $null }
    if($text -match '(?i)\.whl\.metadata'){ return $null }
    $m = [regex]::Match($text, '\((\d+(?:\.\d+)?)\s*(GB|MB)\)', [Text.RegularExpressions.RegexOptions]::IgnoreCase)
    if(-not $m.Success){ return $null }
    $v = [double]::Parse($m.Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture)
    $bytes = if($m.Groups[2].Value -match '(?i)^G'){ $v * 1GB } else { $v * 1MB }
    $name = $text.Substring(0, $m.Index).Trim()
    if([string]::IsNullOrEmpty($name)){ $name = "_" }
    return @{ key = $name; total = $bytes }
}

# Backend overall prior, e.g. "(~14GB total)".
function Get-ExpectedTotalMB([string]$text){
    $m = [regex]::Match($text, '~\s*(\d+(?:\.\d+)?)\s*(GB|MB)\s*total', [Text.RegularExpressions.RegexOptions]::IgnoreCase)
    if(-not $m.Success){
        $m = [regex]::Match($text, '(?:about|approx(?:imately)?)\s+(\d+(?:\.\d+)?)\s*(GB|MB)\b', [Text.RegularExpressions.RegexOptions]::IgnoreCase)
    }
    if(-not $m.Success){
        $m = [regex]::Match($text, '(\d+(?:\.\d+)?)\s*(GB|MB)\s*total', [Text.RegularExpressions.RegexOptions]::IgnoreCase)
    }
    if(-not $m.Success){ return $null }
    $v = [double]::Parse($m.Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture)
    if($m.Groups[2].Value -match '(?i)^G'){ return $v * 1024.0 }
    return $v
}

function Ensure-DownloadRow([string]$key, [string]$stamp, [datetime]$utc){
    if($downloads.ContainsKey($key)){ return $downloads[$key] }
    $downloads[$key] = @{
        label = $key; first_stamp = $stamp; first_utc = $utc
        last_stamp = $stamp; last_utc = $utc; lines = 0
        expected_bytes = [int64]0; max_done_bytes = [int64]0; last_speed = $null
        source = "meter"
    }
    return $downloads[$key]
}

$writer   = New-Writer $logPath
$progress = New-Writer $progressPath
$issues   = New-Writer $issuesPath
$phases   = New-Writer $phasesPath
$samples  = New-Writer $samplesPath
$phases.WriteLine('"time","line"')
$samples.WriteLine("time_utc,elapsed_s,pack_mb,pack_rate_mb_s,hf_mb,hf_rate_mb_s,pip_mb,pip_rate_mb_s,net_mb,net_rate_mb_s,active")
$lines = 0
$issueLines = 0
$startUtc = [DateTime]::UtcNow
$lastLineUtc = $startUtc
$lastActiveUtc = $startUtc
$prevSampleUtc = $startUtc
$prevPackBytes = $packBytesBefore
$prevHfBytes = $hfBytesBefore
$prevPipBytes = $pipBytesBefore
$prevNetBytes = $netBytesBefore
$packBytesAfter = $packBytesBefore
$hfBytesAfter = $hfBytesBefore
$pipBytesAfter = $pipBytesBefore
$netBytesAfter = $netBytesBefore
$script:expectedTotalMB = 0.0
$script:expectedTotalStamp = ""
$script:pendingLabel = ""
$sampleLog = New-Object System.Collections.Generic.List[object]
$exitCode = $null
$interrupted = $false
$script:sampleIntervalS = [double]$SampleSeconds
$script:lastSampleUtc = $startUtc
$script:lastHeartbeatUtc = $startUtc

function Get-Stamp(){
    $elapsed = [DateTime]::UtcNow - $startUtc
    return '[' + (Get-Date).ToString('HH:mm:ss') + ' +' + $elapsed.ToString('hh\:mm\:ss\.fff') + ']'
}

# Takes one measurement of pack, HF cache, pip cache and network bytes; rates since the previous sample.
function Get-Sample(){
    $nowUtc = [DateTime]::UtcNow
    $dt = [math]::Max(0.001, ($nowUtc - $script:prevSampleUtc).TotalSeconds)
    # Time the folder walks. If they get slow (very large pack), the sample interval stretches so
    # sampling stays a small share of wall time (walk time <= 25% of the interval).
    $walk = [Diagnostics.Stopwatch]::StartNew()
    $packNow = Get-TreeBytes $packDir
    $hfNow = Get-TreeBytes $hfDir
    $pipNow = Get-TreeBytes $pipDir
    $walk.Stop()
    $script:sampleIntervalS = [math]::Max([double]$SampleSeconds, [math]::Min(120.0, 4.0 * $walk.Elapsed.TotalSeconds))
    $netNow = Get-NetReceivedBytes
    $packRate = ($packNow - $script:prevPackBytes) / $dt / 1MB
    $hfRate = ($hfNow - $script:prevHfBytes) / $dt / 1MB
    $pipRate = ($pipNow - $script:prevPipBytes) / $dt / 1MB
    $netRate = $null
    if($netNow -ge 0 -and $script:prevNetBytes -ge 0){
        $netRate = [math]::Max(0, ($netNow - $script:prevNetBytes) / $dt / 1MB)
    }
    $active = ($packRate -ge $ActiveMBps) -or ($pipRate -ge $ActiveMBps) -or ($null -ne $netRate -and $netRate -ge $ActiveMBps)
    $script:prevSampleUtc = $nowUtc
    $script:prevPackBytes = $packNow
    $script:prevHfBytes = $hfNow
    $script:prevPipBytes = $pipNow
    $script:packBytesAfter = $packNow
    $script:hfBytesAfter = $hfNow
    $script:pipBytesAfter = $pipNow
    if($netNow -ge 0){
        $script:prevNetBytes = $netNow
        $script:netBytesAfter = $netNow
    }
    return @{ utc = $nowUtc; pack = $packNow; packRate = $packRate; hf = $hfNow; hfRate = $hfRate;
              pip = $pipNow; pipRate = $pipRate; net = $netNow; netRate = $netRate; active = $active }
}

# Writes one samples.csv row and keeps it for activity.csv.
function Write-SampleRow($s){
    $elapsedS = [math]::Round(($s.utc - $startUtc).TotalSeconds, 1)
    $netMb = ''
    $netRateMb = ''
    if($s.net -ge 0){ $netMb = [math]::Round($s.net / 1MB, 1) }
    if($null -ne $s.netRate){ $netRateMb = [math]::Round($s.netRate, 2) }
    $samples.WriteLine(('{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10}' -f $s.utc.ToString('o'), $elapsedS,
        [math]::Round($s.pack / 1MB, 1), [math]::Round($s.packRate, 2),
        [math]::Round($s.hf / 1MB, 1), [math]::Round($s.hfRate, 2),
        [math]::Round($s.pip / 1MB, 1), [math]::Round($s.pipRate, 2), $netMb, $netRateMb, [int][bool]$s.active))
    if($s.active){ $script:lastActiveUtc = $s.utc }
    $sampleLog.Add([pscustomobject]@{ elapsed = $elapsedS; active = [bool]$s.active; pack = [int64]$s.pack; pip = [int64]$s.pip; net = [int64]$s.net })
}

function Get-DownloadRows(){
    foreach($d in ($downloads.Values | Sort-Object { $_.first_utc })){
        $dur = ($d.last_utc - $d.first_utc).TotalSeconds
        $expected = [int64]$d.expected_bytes
        $done = [int64]$d.max_done_bytes
        $avg = $null
        if($dur -gt 0 -and $done -gt 0){ $avg = [math]::Round($done / $dur / 1MB, 2) }
        $lastSpeed = $null
        if($null -ne $d.last_speed){ $lastSpeed = [math]::Round($d.last_speed / 1MB, 2) }
        [pscustomobject]@{
            label = $d.label
            source = $(if($d.source){ $d.source } else { "meter" })
            first_seen = $d.first_stamp
            last_seen = $d.last_stamp
            duration_s = [math]::Round($dur, 1)
            expected_mb = [math]::Round($expected / 1MB, 1)
            done_mb = [math]::Round($done / 1MB, 1)
            complete = ($expected -gt 0 -and $done -ge $expected)
            observed_avg_mb_s = $avg
            last_reported_mb_s = $lastSpeed
            progress_lines = $d.lines
        }
    }
}

function Write-ActivityCsv(){
    $segs = New-Object System.Collections.Generic.List[object]
    $cur = $null
    $prevRow = [pscustomobject]@{ elapsed = 0; active = $false; pack = [int64]$packBytesBefore; pip = [int64]$pipBytesBefore; net = [int64]$netBytesBefore }
    foreach($r in $sampleLog){
        $state = if($r.active){ 'active' } else { 'idle' }
        $dp = $r.pack - $prevRow.pack
        $dPip = 0
        if($null -ne $r.pip -and $null -ne $prevRow.pip){ $dPip = $r.pip - $prevRow.pip }
        $dn = 0
        if($r.net -ge 0 -and $prevRow.net -ge 0){ $dn = $r.net - $prevRow.net }
        if($null -eq $cur -or $cur.state -ne $state){
            if($null -ne $cur){ $segs.Add($cur) }
            $startS = $prevRow.elapsed
            $cur = @{ state = $state; start = $startS; end = $r.elapsed; pack = [int64]0; pip = [int64]0; net = [int64]0 }
        }
        $cur.end = $r.elapsed
        $cur.pack += $dp
        $cur.pip += $dPip
        $cur.net += $dn
        $prevRow = $r
    }
    if($null -ne $cur){ $segs.Add($cur) }
    $segRows = foreach($g in $segs){
        [pscustomobject]@{
            state = $g.state
            start_s = $g.start
            end_s = $g.end
            duration_s = [math]::Round($g.end - $g.start, 1)
            pack_mb_added = [math]::Round($g.pack / 1MB, 2)
            pip_mb_added = [math]::Round($g.pip / 1MB, 2)
            net_mb_received = $(if($netBytesBefore -ge 0){ [math]::Round($g.net / 1MB, 2) } else { '' })
        }
    }
    $segRows | Export-Csv -LiteralPath $activityPath -NoTypeInformation -Encoding UTF8
    return $segs
}

# Live files so a watch that outlives the install still has download metrics.
function Write-LiveDownloadFiles(){
    $dlRows = @(Get-DownloadRows)
    $dlRows | Export-Csv -LiteralPath $downloadsPath -NoTypeInformation -Encoding UTF8
    [void](Write-ActivityCsv)
    $dlCount = $dlRows.Count
    $dlComplete = @($dlRows | Where-Object { $_.complete }).Count
    $live = New-Object System.Collections.Generic.List[string]
    $live.Add("updated_utc        : " + [DateTime]::UtcNow.ToString("o"))
    $live.Add("downloads_seen     : " + $dlCount)
    $live.Add("downloads_complete : " + $dlComplete)
    $live.Add("expected_total_mb  : " + $(if($script:expectedTotalMB -gt 0){ [math]::Round($script:expectedTotalMB, 1) } else { "unknown" }))
    $live.Add("pack_mb            : " + [math]::Round($script:packBytesAfter / 1MB, 1))
    $live.Add("pip_cache_mb       : " + [math]::Round($script:pipBytesAfter / 1MB, 1))
    $live.Add("hf_cache_mb        : " + [math]::Round($script:hfBytesAfter / 1MB, 1))
    if($script:netBytesAfter -ge 0 -and $netBytesBefore -ge 0){
        $live.Add("net_received_mb    : " + [math]::Round(($script:netBytesAfter - $netBytesBefore) / 1MB, 1))
    } else { $live.Add("net_received_mb    : unavailable") }
    $live.Add("lines_captured     : " + $script:lines)
    [System.IO.File]::WriteAllLines($livePath, $live, $utf8)
}

# Timers: byte samples on their own schedule, and a heartbeat line after a silent stretch.
function Invoke-Timers(){
    $now = [DateTime]::UtcNow
    $elapsed = $now - $startUtc
    $idle = $now - $script:lastLineUtc
    $sampleDue = ($now - $script:lastSampleUtc).TotalSeconds -ge $script:sampleIntervalS
    $beatDue = ($idle.TotalSeconds -ge $HeartbeatSeconds) -and (($now - $script:lastHeartbeatUtc).TotalSeconds -ge $HeartbeatSeconds)
    if($sampleDue -or $beatDue){
        $s = Get-Sample
        $script:lastSampleUtc = $now
        Write-SampleRow $s
        Write-LiveDownloadFiles
    }
    if($beatDue){
        $portOpen = Get-PortOpen 7960
        $freeGb = Get-FreeGB
        $hb = '### heartbeat ' + (Get-Date).ToString('HH:mm:ss') +
              ' elapsed=' + $elapsed.ToString('hh\:mm\:ss') +
              ' lines=' + $script:lines +
              ' last_output_ago=' + [int]$idle.TotalSeconds + 's' +
              ' pack=' + [math]::Round($s.pack / 1MB, 1) + 'MB' +
              ' pack_rate=' + [math]::Round($s.packRate, 2) + 'MB/s' +
              ' pip=' + [math]::Round($s.pip / 1MB, 1) + 'MB' +
              ' hf=' + [math]::Round($s.hf / 1MB, 1) + 'MB' +
              ' free_disk=' + $freeGb + 'GB' +
              ' port7960_open=' + $portOpen
        $writer.WriteLine($hb)
        Write-Host $hb -ForegroundColor DarkCyan
        $script:lastHeartbeatUtc = $now
    }
}

# Watch mode: reads whatever was appended to the tail log since the last call (complete lines only).
$script:tailPos = [int64]0
$script:tailPartial = ''
# The tail file is opened once and held for the whole watch. The hub deletes its temp log when its job ends;
# with FILE_SHARE_DELETE and an open handle, the data stays readable and the bat's later writes still land here.
$script:tailFs = $null
function Read-TailLines(){
    $out = New-Object System.Collections.Generic.List[string]
    if([string]::IsNullOrEmpty($TailLog)){ return ,$out }
    try {
        if($null -eq $script:tailFs){
            if(-not (Test-Path -LiteralPath $TailLog)){ return ,$out }
            $script:tailFs = [System.IO.File]::Open($TailLog, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read,
                [System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete)
        }
        $fs = $script:tailFs
        if($fs.Length -lt $script:tailPos){ $script:tailPos = 0; $script:tailPartial = '' }
        $fs.Position = $script:tailPos
        $sr = New-Object System.IO.StreamReader($fs, $utf8, $false, 4096, $true)
        $data = $sr.ReadToEnd()
        $script:tailPos = $fs.Position
        $text = $script:tailPartial + $data
        # Hub meters use bare \r. Treat CR and LF as line ends (CRLF is one break).
        $buf = New-Object System.Text.StringBuilder
        for($i = 0; $i -lt $text.Length; $i++){
            $ch = $text[$i]
            if($ch -eq "`r" -or $ch -eq "`n"){
                if($ch -eq "`n" -and $i -gt 0 -and $text[$i - 1] -eq "`r"){ continue }
                $line = $buf.ToString()
                [void]$buf.Clear()
                if($line -ne ''){ $out.Add($line) }
            } else { [void]$buf.Append($ch) }
        }
        $script:tailPartial = $buf.ToString()
    } catch { }
    return ,$out
}

# ---------------------------------------------------------------- run the bat (launch mode) or follow it (watch mode)
$proc = New-Object System.Diagnostics.Process
$reader = $null
if(-not $watchMode){
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = Join-Path $env:SystemRoot "System32\cmd.exe"
    # Same shape as the hub: cmd /c call <bat>, stderr merged into stdout. stdin stays the console,
    # so choice / set /p / pause prompts still wait for a real key press.
    $psi.Arguments = '/d /c call "' + $EntryBat + '" 2>&1'
    $psi.WorkingDirectory = $batDir
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $false
    # Python buffers stdout when it is a pipe; unbuffered output keeps download lines timestamped when they happen.
    $psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1"
    try { $psi.StandardOutputEncoding = [Console]::OutputEncoding } catch { }
    $proc.StartInfo = $psi
}

Write-Host ""
Write-Host "=== capture running. Output folder: $session" -ForegroundColor Cyan
try {
    $queue = New-Object System.Collections.Generic.Queue[string]
    $pending = $null
    if($watchMode){
        Write-Host "    watch mode: following pid $WatchPid" -ForegroundColor DarkGray
    } else {
        [void]$proc.Start()
        $reader = $proc.StandardOutput
        # One ordered read: each line is read with ReadLineAsync and the timers run while we wait.
        # (Event callbacks run on separate threads and can write lines out of order.)
        $pending = $reader.ReadLineAsync()
    }
    while($true){
        if($queue.Count -eq 0){
            if($watchMode){
                foreach($l in (Read-TailLines)){ $queue.Enqueue($l) }
                if($queue.Count -eq 0){
                    Invoke-Timers
                    # Stop once the hub process is gone and nothing has moved for IdleStopSeconds.
                    $hubAlive = $null -ne (Get-Process -Id $WatchPid -ErrorAction SilentlyContinue)
                    $quietS = [math]::Min(([DateTime]::UtcNow - $lastLineUtc).TotalSeconds, ([DateTime]::UtcNow - $lastActiveUtc).TotalSeconds)
                    if(-not $hubAlive -and $quietS -ge $IdleStopSeconds){ break }
                    Start-Sleep -Milliseconds 1000
                    continue
                }
            } else {
                if(-not $pending.Wait(1000)){
                    Invoke-Timers
                    continue
                }
                $t = $pending.Result
                if($null -eq $t){ break }
                $queue.Enqueue($t)
                $pending = $reader.ReadLineAsync()
            }
        }
        $text = $queue.Dequeue()
        $nowLineUtc = [DateTime]::UtcNow
        $lastLineUtc = $nowLineUtc
        $stamp = Get-Stamp
        $writer.WriteLine($stamp + ' ' + $text)
        $lines++
        Write-Host $text
        if([regex]::IsMatch($text, $phasePattern)){ $phases.WriteLine((Format-Csv $stamp) + ',' + (Format-Csv $text)) }
        $exp = Get-ExpectedTotalMB $text
        if($null -ne $exp -and $exp -gt $script:expectedTotalMB){
            $script:expectedTotalMB = $exp
            $script:expectedTotalStamp = $stamp
            $priorLines = @(
                "expected_total_mb : " + [math]::Round($exp, 1)
                "first_seen        : " + $stamp
                "line              : " + $text
            )
            [System.IO.File]::WriteAllLines($priorsPath, $priorLines, $utf8)
        }
        $fromMirror = [regex]::Match($text, '(?i)^Downloading\s+(.+?)\s+from\s+mirror\b')
        if($fromMirror.Success){ $script:pendingLabel = $fromMirror.Groups[1].Value.Trim() }
        $banner = Get-BannerSize $text
        if($null -ne $banner -and $banner.total -gt 0){
            $script:pendingLabel = $banner.key
            $d = Ensure-DownloadRow $banner.key $stamp $nowLineUtc
            $d.source = "banner"
            $d.last_stamp = $stamp
            $d.last_utc = $nowLineUtc
            if($banner.total -gt $d.expected_bytes){ $d.expected_bytes = [int64]$banner.total }
        }
        $info = Get-ProgressInfo $text
        if($null -ne $info){
            $meterKey = $info.key
            if(($meterKey -eq "_" -or $meterKey -match '^-+$') -and -not [string]::IsNullOrEmpty($script:pendingLabel)){
                $meterKey = $script:pendingLabel
            }
            $prev = $lastBucket[$meterKey]
            if($null -eq $prev -or $info.bucket -gt $prev){
                $progress.WriteLine($stamp + ' ' + $text)
                $lastBucket[$meterKey] = $info.bucket
            }
            if($info.total -gt 0){
                $d = Ensure-DownloadRow $meterKey $stamp $nowLineUtc
                $d.source = "meter"
                $d.last_stamp = $stamp
                $d.last_utc = $nowLineUtc
                $d.lines++
                $d.expected_bytes = [int64]$info.total
                if($info.done -gt $d.max_done_bytes){ $d.max_done_bytes = [int64]$info.done }
                if($null -ne $info.speed){ $d.last_speed = $info.speed }
            }
        }
        if([regex]::IsMatch($text, $issuePattern)){ $issues.WriteLine($stamp + ' ' + $text); $issueLines++ }
        if(([DateTime]::UtcNow - $script:lastSampleUtc).TotalSeconds -ge $script:sampleIntervalS){
            Invoke-Timers
        }
    }
    if(-not $watchMode){
        $proc.WaitForExit()
        $exitCode = $proc.ExitCode
    }
} catch {
    $interrupted = $true
    Write-Host ("Capture interrupted: " + $_.Exception.Message) -ForegroundColor Yellow
} finally {
    $writer.Flush()
    $total = [DateTime]::UtcNow - $startUtc
    $allLines = @()
    if(Test-Path -LiteralPath $logPath){
        # Shared read: the writer still has the file open until Dispose below.
        $fs = [System.IO.File]::Open($logPath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
        $sr = New-Object System.IO.StreamReader($fs, $utf8)
        $allText = $sr.ReadToEnd()
        $sr.Close()
        $allLines = @($allText -split "\r?\n" | Where-Object { $_ -ne "" })
    }
    # Final measurement (after the bat stopped or was interrupted).
    Write-SampleRow (Get-Sample)
    Write-LiveDownloadFiles
    $packDelta = $packBytesAfter - $packBytesBefore
    $hfDelta = $hfBytesAfter - $hfBytesBefore
    $pipDelta = $pipBytesAfter - $pipBytesBefore
    $netDelta = -1
    if($netBytesBefore -ge 0 -and $netBytesAfter -ge 0){ $netDelta = $netBytesAfter - $netBytesBefore }

    $dlRows = @(Get-DownloadRows)
    $segs = Write-ActivityCsv
    $activeSec = 0
    $idleSec = 0
    foreach($g in $segs){
        if($g.state -eq 'active'){ $activeSec += ($g.end - $g.start) } else { $idleSec += ($g.end - $g.start) }
    }

    $dlCount = @($dlRows).Count
    $dlComplete = @($dlRows | Where-Object { $_.complete }).Count
    $phaseCount = [math]::Max(0, (@(Get-Content -LiteralPath $phasesPath).Count) - 1)
    $durSec = [math]::Max(0.001, $total.TotalSeconds)
    $tailStart = [Math]::Max(0, $allLines.Length - 40)
    $summary = New-Object System.Collections.Generic.List[string]
    $summary.Add("capture finished : " + (Get-Date).ToString("o"))
    if($watchMode){
        $summary.Add("bat exit code    : n/a (watch mode; the hub owns the bat)")
    } else {
        $summary.Add("bat exit code    : " + $(if($null -eq $exitCode){ "not finished (interrupted or still running)" } else { $exitCode }))
    }
    $summary.Add("interrupted      : " + $interrupted)
    $summary.Add("duration         : " + $total.ToString('hh\:mm\:ss'))
    $summary.Add("lines captured   : " + $lines)
    $summary.Add("issue lines      : " + $issueLines + "  (see issues.log)")
    $summary.Add("phase lines      : " + $phaseCount + "  (see phases.csv)")
    $summary.Add("")
    $summary.Add("--- bytes ---")
    $summary.Add("pack before      : " + [math]::Round($packBytesBefore / 1MB, 1) + " MB")
    $summary.Add("pack after       : " + [math]::Round($packBytesAfter / 1MB, 1) + " MB")
    $summary.Add("pack added       : " + [math]::Round($packDelta / 1MB, 1) + " MB  (avg " + [math]::Round($packDelta / $durSec / 1MB, 2) + " MB/s over duration)")
    $summary.Add("pip cache added  : " + [math]::Round($pipDelta / 1MB, 1) + " MB  (avg " + [math]::Round($pipDelta / $durSec / 1MB, 2) + " MB/s over duration)")
    $summary.Add("hf cache added   : " + [math]::Round($hfDelta / 1MB, 1) + " MB  (avg " + [math]::Round($hfDelta / $durSec / 1MB, 2) + " MB/s over duration)")
    if($netDelta -ge 0){
        $summary.Add("net received     : " + [math]::Round($netDelta / 1MB, 1) + " MB  (avg " + [math]::Round($netDelta / $durSec / 1MB, 2) + " MB/s over duration)")
    } else { $summary.Add("net received     : unavailable") }
    $summary.Add("expected total   : " + $(if($script:expectedTotalMB -gt 0){ [math]::Round($script:expectedTotalMB, 1).ToString() + " MB  (see priors.txt)" } else { "not stated" }))
    $summary.Add("downloads seen   : " + $dlCount + "  complete: " + $dlComplete + "  (see downloads.csv, samples.csv, live-metrics.txt)")
    $summary.Add("")
    $summary.Add("--- time ---")
    $summary.Add("active (bytes moving) : " + [math]::Round($activeSec, 1) + " s  (threshold " + $ActiveMBps + " MB/s)")
    $summary.Add("idle                  : " + [math]::Round($idleSec, 1) + " s  (see activity.csv)")
    $summary.Add("")
    $summary.Add("--- last 40 lines of capture.log ---")
    for($i = $tailStart; $i -lt $allLines.Length; $i++){ $summary.Add($allLines[$i]) }
    [System.IO.File]::WriteAllLines($summaryPath, $summary, $utf8)
    $writer.Dispose()
    $progress.Dispose()
    $issues.Dispose()
    $phases.Dispose()
    $samples.Dispose()
    if($null -ne $script:tailFs){ $script:tailFs.Dispose(); $script:tailFs = $null }
    if(-not $watchMode -and -not $proc.HasExited){
        Write-Host "The bat is still running (it may be the 3D server). Close its window to stop it." -ForegroundColor Yellow
    }
    Write-Host ""
    Write-Host "=== capture written to: $session" -ForegroundColor Green
    Write-Host "    capture.log / progress.log / issues.log / phases.csv / system.txt / inventory.csv / downloads.csv / samples.csv / activity.csv / priors.txt / live-metrics.txt / summary.txt"
}
# Return the bat's exit code so callers can tell a failed install from a successful one.
if($null -ne $exitCode){ exit $exitCode }
