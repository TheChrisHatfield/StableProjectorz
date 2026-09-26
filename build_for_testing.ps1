# StableProjectorz - Build for testing (Win64)
# Run: .\build_for_testing.ps1  or  .\build_for_testing.ps1 -Clean
# Or double-click build_for_testing.bat

param([switch]$Clean)

$ErrorActionPreference = "Continue"

function Wait-SpzBuildClose {
    # A failed pause must not turn a successful build into a failed exit code.
    if ($env:CI -or $env:GITHUB_ACTIONS -or $env:TF_BUILD) { return }
    try {
        Read-Host "Press Enter to close" | Out-Null
    } catch { }
}

$ProjectRoot = $PSScriptRoot
$ProjectPath = $ProjectRoot.TrimEnd('\', '/')
$BuildPath = Join-Path $ProjectRoot "Build_IL2CPP\StableProjectorz.exe"
$LogFile = Join-Path $ProjectRoot "build_output.txt"
$LogTemp = Join-Path $ProjectRoot "build_log_temp.txt"
$LogRef = Join-Path $ProjectRoot "build_output_reference.txt"
$BuildDir = Join-Path $ProjectRoot "Build_IL2CPP"
$LockFile = Join-Path $ProjectRoot "Library\lock"

# Find Unity (ProjectVersion + Hub, UNITY_EXE, or build_for_testing.local.ps1)
. (Join-Path $ProjectRoot "scripts\Resolve-SpzUnityEditor.ps1")
try {
    $UnityExe = Resolve-SpzUnityEditor -ProjectRoot $ProjectRoot
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    Wait-SpzBuildClose
    exit 1
}

Write-Host ""
Write-Host "Building StableProjectorz for testing..."
Write-Host "Project: $ProjectPath"
Write-Host "Output: $BuildPath"
Write-Host "Log: $LogFile"
Write-Host "Unity: $UnityExe"
Write-Host ""

# An open Editor holds Library\lock. Stop it (and its helper processes) before
# any Library mutation, then continue the build. Set SPZ_BUILD_ALLOW_UNITY_RUNNING=1
# to leave an existing Editor running (the build may still fail on the lock).
if (-not $env:SPZ_BUILD_ALLOW_UNITY_RUNNING) {
    $unityProcessNames = @("Unity", "UnityCrashHandler64", "UnityShaderCompiler")
    $unityProcs = @(Get-Process -Name $unityProcessNames -ErrorAction SilentlyContinue)
    if ($unityProcs.Count -gt 0) {
        $detail = ($unityProcs | ForEach-Object { "$($_.ProcessName) PID $($_.Id)" }) -join ", "
        Write-Host "Unity is already running: $detail"
        Write-Host "Closing those process trees so the build can continue..."
        # Stop-Process does not kill children. A surviving helper can keep Library\lock.
        # Close Editor trees first, then any helpers that outlive the parent.
        foreach ($editor in @($unityProcs | Where-Object { $_.ProcessName -eq "Unity" })) {
            & taskkill.exe /F /T /PID $editor.Id 2>$null | Out-Null
        }
        $deadline = (Get-Date).AddSeconds(20)
        do {
            Start-Sleep -Milliseconds 400
            $unityProcs = @(Get-Process -Name $unityProcessNames -ErrorAction SilentlyContinue)
            if ($unityProcs.Count -gt 0) {
                foreach ($left in $unityProcs) {
                    & taskkill.exe /F /T /PID $left.Id 2>$null | Out-Null
                }
            }
        } while ($unityProcs.Count -gt 0 -and (Get-Date) -lt $deadline)
        $unityProcs = @(Get-Process -Name $unityProcessNames -ErrorAction SilentlyContinue)
        if ($unityProcs.Count -gt 0) {
            $still = ($unityProcs | ForEach-Object { "$($_.ProcessName) PID $($_.Id)" }) -join ", "
            Write-Host "ERROR: Could not close Unity ($still). End it in Task Manager, then run the build again."
            Write-Host ""
            Wait-SpzBuildClose
            exit 1
        }
        Write-Host "Unity closed. Continuing the build."
        Write-Host ""
    }
}

# Close running build exe so the next build can overwrite (avoids "user-mapped section open")
$procs = Get-Process -Name "StableProjectorz" -ErrorAction SilentlyContinue
if ($procs) {
    Write-Host "Stopping running StableProjectorz.exe ($($procs.Count) process(es))..."
    $procs | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
    Write-Host "Done."
}

if ($Clean) {
    $dataDir = Join-Path $BuildDir "StableProjectorz_Data"
    $backupDir = Join-Path $BuildDir "StableProjectorz_BackUpThisFolder_ButDontShipItWithYourGame"
    if (Test-Path $dataDir) { Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue }
    if (Test-Path $backupDir) { Remove-Item $backupDir -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "Clean: removed Data and BackUp folders before Unity starts."
} else {
    # BuildForTesting.BuildWin64 forces a clean whenever Unity is in batch mode.
    # WebUI folders under Build_IL2CPP are preserved by that clean. -Clean only
    # deletes Data/BackUp earlier, so a locked exe can be removed before Unity opens.
    Write-Host "Batch mode cleans Build_IL2CPP inside Unity (WebUI folders are kept)."
    Write-Host "Use -Clean to delete Data and BackUp before Unity starts."
}

if (Test-Path $LockFile -ErrorAction SilentlyContinue) {
    Remove-Item $LockFile -Force -ErrorAction SilentlyContinue
    Write-Host "Removed Library\lock"
}

# Stale UPM "resolved" state can register PackageCache paths with no files on disk.
# Editor script compile then misses ugui/TMP/Mathematics and fails with CS0246.
$packageCacheDir = Join-Path $ProjectRoot "Library\PackageCache"
$packageMgrDir = Join-Path $ProjectRoot "Library\PackageManager"
$pkgCount = @(Get-ChildItem $packageCacheDir -Directory -ErrorAction SilentlyContinue).Count
if ($pkgCount -lt 10) {
    Write-Host "PackageCache is empty/incomplete ($pkgCount entries). Forcing UPM re-resolve..."
    Remove-Item (Join-Path $packageMgrDir "projectResolution.json") -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $packageMgrDir "ProjectCache") -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $packageMgrDir "ProjectCache.md5") -Force -ErrorAction SilentlyContinue
    $resolveLog = Join-Path $ProjectRoot "pkg_resolve_log.txt"
    $resolveArgs = @(
        "-batchmode", "-nographics", "-quit",
        "-projectPath", $ProjectPath,
        "-logFile", $resolveLog
    )
    $resolveProc = Start-Process -FilePath $UnityExe -ArgumentList $resolveArgs -PassThru
    Wait-Process -Id $resolveProc.Id -Timeout 300 -ErrorAction SilentlyContinue
    if (-not $resolveProc.HasExited) {
        Write-Host "ERROR: Package resolve Unity is still running after 5 minutes. Stopping it so the project lock is released."
        try { Stop-Process -Id $resolveProc.Id -Force -ErrorAction SilentlyContinue } catch { }
        Wait-SpzBuildClose
        exit 1
    }
    $pkgCount = @(Get-ChildItem $packageCacheDir -Directory -ErrorAction SilentlyContinue).Count
    if ($pkgCount -lt 10) {
        Write-Host "ERROR: PackageCache still empty after resolve ($pkgCount). Check network / $resolveLog"
        Wait-SpzBuildClose
        exit 1
    }
    Write-Host "PackageCache restored ($pkgCount packages)."
} else {
    Write-Host "PackageCache OK ($pkgCount packages)."
}

Write-Host ""
Write-Host "This may take 10-30 minutes. Do not open this project in Unity Editor while building."
Write-Host "Build indicators: progress bar updates every 3s; 'Still building...' heartbeat every ~15s."
Write-Host "When done you will see: *** BUILD FINISHED. Unity exit code: N ***"
Write-Host ""

# Reference log size for progress estimation
$refSize = 0
if (Test-Path $LogRef -ErrorAction SilentlyContinue) {
    $refSize = (Get-Item $LogRef -ErrorAction SilentlyContinue).Length
}
$estTotalSec = 25 * 60
# Kill only when the Unity log stops growing, or when an absolute cap is hit.
# A fixed 40-minute kill was stopping live IL2CPP builds on slower machines.
$stallKillMin = 20
$absoluteCapMin = 180

function Test-BuildSucceededFromLog {
    param([string]$Path)
    if (-not (Test-Path $Path -ErrorAction SilentlyContinue)) { return $false }
    try {
        $hits = Select-String -Path $Path -Pattern "\[BuildForTesting\] Build succeeded\.|Build Finished, Result: Success\." -SimpleMatch:$false -ErrorAction SilentlyContinue
        return ($null -ne $hits -and $hits.Count -gt 0)
    } catch {
        return $false
    }
}

function Wait-ForBuildExe {
    param(
        [string]$ExactPath,
        [string]$BuildDir,
        [int]$TimeoutSeconds = 45
    )
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        if (Test-Path $ExactPath -ErrorAction SilentlyContinue) {
            return $ExactPath
        }
        # Fallback: resolve any produced game exe (exclude crash handler).
        if (Test-Path $BuildDir -ErrorAction SilentlyContinue) {
            $exe = Get-ChildItem $BuildDir -Filter *.exe -File -ErrorAction SilentlyContinue |
                Where-Object { $_.Name -ne "UnityCrashHandler64.exe" } |
                Sort-Object LastWriteTime -Descending |
                Select-Object -First 1
            if ($exe -and (Test-Path $exe.FullName -ErrorAction SilentlyContinue)) {
                return $exe.FullName
            }
        }
        Start-Sleep -Milliseconds 500
    }
    return $null
}

function Test-LogFromThisLaunch {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path -ErrorAction SilentlyContinue)) { return $false }
    if (-not $script:SpzUnityLaunchTime) { return $true }
    $written = (Get-Item -LiteralPath $Path).LastWriteTime
    return ($written -ge $script:SpzUnityLaunchTime.AddSeconds(-5))
}

function RunUnityBuild {
    param([string]$ExtraArgs)

    # A previous build_log_temp.txt must not count as this launch. Unity -logFile
    # usually overwrites, but a failed start leaves the old success marker in place.
    $script:SpzUnityLaunchTime = Get-Date
    if (Test-Path -LiteralPath $LogTemp -ErrorAction SilentlyContinue) {
        Remove-Item -LiteralPath $LogTemp -Force -ErrorAction SilentlyContinue
    }
    
    $arguments = "$ExtraArgs -quit -projectPath `"$ProjectPath`" -executeMethod BuildForTesting.BuildWin64 -logFile `"$LogTemp`""
    Write-Host "  Unity command: $UnityExe $arguments"
    Write-Host ""

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $UnityExe
    $psi.Arguments = $arguments
    $psi.WorkingDirectory = $ProjectPath
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $false

    $p = $null
    try {
        $p = [System.Diagnostics.Process]::Start($psi)
    } catch {
        Write-Host "ERROR: Failed to start Unity: $_"
        return -1
    }

    Write-Host "  Build started (PID $($p.Id)). Heartbeat below..."
    Write-Host ""

    $start = Get-Date
    $heartbeat = 0
    $code = $null
    $lastLogSize = -1
    $lastGrowth = Get-Date

    while ($p -and -not $p.HasExited) {
        $elapsedMin = ((Get-Date) - $start).TotalMinutes

        $curSize = 0
        if (Test-Path $LogTemp -ErrorAction SilentlyContinue) {
            $curSize = (Get-Item $LogTemp -ErrorAction SilentlyContinue).Length
        }
        if ($curSize -ne $lastLogSize) {
            $lastLogSize = $curSize
            $lastGrowth = Get-Date
        }
        $stallMin = ((Get-Date) - $lastGrowth).TotalMinutes
        if ($stallMin -ge $stallKillMin -or $elapsedMin -ge $absoluteCapMin) {
            Write-Host ""
            if ($elapsedMin -ge $absoluteCapMin) {
                Write-Host "  (Timeout: $absoluteCapMin min absolute cap - stopping Unity.)"
            } else {
                Write-Host "  (Timeout: Unity log has not grown for $stallKillMin min - stopping process.)"
            }
            try {
                if (-not $p.HasExited) {
                    $p.Kill()
                    $p.WaitForExit(60000) | Out-Null
                }
            } catch {
                Write-Host "  (Could not terminate Unity process: $_)"
            }
            $code = 124
            break
        }

        if ($refSize -gt 1000 -and $curSize -gt 0) {
            $pct = [Math]::Min(95, [int](($curSize / $refSize) * 100))
            $status = "Log ${pct}% (vs reference)"
        } else {
            $elapsed = ((Get-Date) - $start).TotalSeconds
            $pct = [Math]::Min(95, [int](($elapsed / $estTotalSec) * 100))
            $status = "Est. ${pct}% (time)"
        }

        $barWidth = 50
        $filled = [int]($pct / 100 * $barWidth)
        $empty = $barWidth - $filled
        $bar = ("[" + ("=" * $filled) + (" " * $empty) + "]")
        Write-Host ("`r  $bar $status - do not close") -NoNewline

        $heartbeat++
        if ($heartbeat -ge 5) {
            $min = [int]$elapsedMin
            $kb = [int]($curSize / 1024)
            Write-Host ""
            Write-Host "  Still building... $min min elapsed, log $kb KB. Unity running (PID $($p.Id))."
            $heartbeat = 0
        }

        Start-Sleep -Seconds 3
    }

    # Clear the in-place progress line (\r + NoNewline) so following output is readable.
    Write-Host ""

    if ($null -eq $code -and $p) {
        try {
            if (-not $p.HasExited) { $p.WaitForExit() }
            $code = $p.ExitCode
        } catch {
            $code = 1
        }
        if ($null -eq $code) { $code = 0 }
    }

    if ($p) {
        try { $p.Dispose() } catch { }
    }

    return $code
}

# First attempt: batch mode
Write-Host "Launching Unity in batch mode..."
$exitCode = RunUnityBuild "-batchmode"

# If 198 (license/headless entitlement issue), retry without batchmode
if ($exitCode -eq 198) {
    Write-Host ""
    Write-Host "  Exit 198: Unity batch mode license check failed."
    Write-Host "  Retrying WITHOUT -batchmode (Unity window will open briefly)..."
    Write-Host ""
    if (Test-Path $LogTemp -ErrorAction SilentlyContinue) {
        Remove-Item $LogTemp -Force -ErrorAction SilentlyContinue
    }
    $exitCode = RunUnityBuild ""
}

# Copy log only when this launch wrote it. A leftover file is a previous build.
if ((Test-Path $LogTemp -ErrorAction SilentlyContinue) -and (Test-LogFromThisLaunch $LogTemp)) {
    Copy-Item $LogTemp $LogFile -Force -ErrorAction SilentlyContinue
}

Write-Host ""
Write-Host ""
Write-Host "  *** BUILD FINISHED. Unity exit code: $exitCode ***"
Write-Host ""

# Immediate exit with almost no log = project lock / second instance, not a compile error.
if ($exitCode -ne 0 -and (Test-LogFromThisLaunch $LogFile)) {
    $logLen = (Get-Item $LogFile -ErrorAction SilentlyContinue).Length
    $hasBuildMarker = $false
    try {
        $hasBuildMarker = $null -ne (Select-String -Path $LogFile -SimpleMatch "[BuildForTesting]" -ErrorAction SilentlyContinue | Select-Object -First 1)
    } catch { }
    if ($logLen -lt 4096 -and -not $hasBuildMarker) {
        Write-Host ""
        Write-Host "  Hint: Log is very short and BuildForTesting never started. Usually the Unity Editor"
        Write-Host "  still has this project open, or a stuck Unity process holds the Library lock."
        Write-Host "  Close all Unity windows for this project, end any stray Unity.exe in Task Manager if needed, then rebuild."
        Write-Host ""
    }
}

# Ground truth: BuildForTesting success marker in this launch's log, then exit code fallback.
$logIndicatesSuccess = $false
if (Test-LogFromThisLaunch $LogFile) {
    $logIndicatesSuccess = Test-BuildSucceededFromLog $LogFile
}
if (-not $logIndicatesSuccess -and (Test-LogFromThisLaunch $LogTemp)) {
    $logIndicatesSuccess = Test-BuildSucceededFromLog $LogTemp
}
$resolvedBuildPath = $BuildPath
if ($logIndicatesSuccess) {
    $waited = Wait-ForBuildExe -ExactPath $BuildPath -BuildDir $BuildDir -TimeoutSeconds 60
    if ($waited) { $resolvedBuildPath = $waited }
}
$buildLooksSuccessful = $logIndicatesSuccess -or ($exitCode -eq 0)
if (Test-Path $LogTemp -ErrorAction SilentlyContinue) {
    Remove-Item $LogTemp -Force -ErrorAction SilentlyContinue
}

if ($buildLooksSuccessful -and (Test-Path $resolvedBuildPath -ErrorAction SilentlyContinue)) {
    if ($exitCode -ne 0 -and $logIndicatesSuccess) {
        Write-Host "Note: Unity exited with code $exitCode, but build log reports success. Treating as successful build."
    }
    if ($resolvedBuildPath -ne $BuildPath) {
        Write-Host "Note: expected output path differed; resolved build exe at: $resolvedBuildPath"
    }
    Write-Host "Build succeeded: $resolvedBuildPath"
    $ts = (Get-Item $resolvedBuildPath).LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss")
    Write-Host "Exe timestamp: $ts"
    $dataFolder = Join-Path $BuildDir "StableProjectorz_Data"
    if (Test-Path $dataFolder) { Write-Host "Data folder: OK" }
    else { Write-Host "WARNING: StableProjectorz_Data missing." }
    if (Test-Path $LogFile -ErrorAction SilentlyContinue) {
        Copy-Item $LogFile $LogRef -Force -ErrorAction SilentlyContinue
    }
    Write-Host ""
    Write-Host "Done. Build completed successfully."
    Write-Host ""
    Wait-SpzBuildClose
    exit 0
}

if (Test-Path $BuildPath -ErrorAction SilentlyContinue) {
    Write-Host "WARNING: Unity exited with code $exitCode but exe exists (may be from a previous build)."
    Write-Host "Exe: $BuildPath"
    Write-Host "Check $LogFile for errors (e.g. script compile failure, build failure)."
    Write-Host ""
    if (Test-Path $LogFile -ErrorAction SilentlyContinue) {
        Write-Host "--- Last 15 lines of build_output.txt ---"
        try {
            $lines = Get-Content $LogFile -Tail 15 -ErrorAction SilentlyContinue
            foreach ($line in $lines) { Write-Host "  $line" }
        } catch { }
        Write-Host "--- end ---"
    }
    Write-Host ""
    Wait-SpzBuildClose
    exit 1
}

# Build failed - no exe or Unity failed
Write-Host "ERROR: No exe produced. Unity exit code: $exitCode"
Write-Host ""
if (Test-Path $LogFile -ErrorAction SilentlyContinue) {
    Write-Host "--- Last 15 lines of build_output.txt ---"
    try {
        $lines = Get-Content $LogFile -Tail 15 -ErrorAction SilentlyContinue
        foreach ($line in $lines) { Write-Host "  $line" }
    } catch {
        Write-Host "  (Could not read log file)"
    }
    Write-Host "--- end ---"
    Write-Host ""
    Write-Host "Full log: $LogFile"
} else {
    Write-Host "No log file was produced. Unity may have crashed before writing any output."
}
Write-Host ""
Wait-SpzBuildClose
exit 1
