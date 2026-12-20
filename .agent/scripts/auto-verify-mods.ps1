# Stop Hook: State pruning + Mutex-locked auto-build scoped to mods touched by this conversation
$workspaceRoot = (Resolve-Path "$PSScriptRoot\..\..").Path

# 1. Always prune state.json on Stop (cap completedTasks at maxCompletedTasksInState = 2)
try {
    $statePath = Join-Path $PSScriptRoot "..\state.json"
    $archivePath = Join-Path $PSScriptRoot "..\archive\completed_tasks_archive.json"
    if (Test-Path $statePath) {
        $rawState = [System.IO.File]::ReadAllText($statePath, [System.Text.Encoding]::UTF8)
        $state = $rawState | ConvertFrom-Json

        $maxKeep = 2
        if ($null -ne $state.maxCompletedTasksInState) {
            $maxKeep = [int]$state.maxCompletedTasksInState
        }

        if ($state.completedTasks -and $state.completedTasks.Count -gt $maxKeep) {
            $keep = @($state.completedTasks[0..($maxKeep - 1)])
            $toArchive = @($state.completedTasks[$maxKeep..($state.completedTasks.Count - 1)])

            $archiveDir = [System.IO.Path]::GetDirectoryName($archivePath)
            if (!(Test-Path $archiveDir)) {
                New-Item -ItemType Directory -Path $archiveDir -Force | Out-Null
            }

            $existingArchiveTasks = @()
            if (Test-Path $archivePath) {
                $rawArchive = [System.IO.File]::ReadAllText($archivePath, [System.Text.Encoding]::UTF8)
                $archiveData = $rawArchive | ConvertFrom-Json
                if ($archiveData.completedTasks) {
                    $existingArchiveTasks = @($archiveData.completedTasks)
                }
            }

            $knownIds = New-Object 'System.Collections.Generic.HashSet[string]'
            $mergedTasks = [System.Collections.ArrayList]::new()

            foreach ($task in $toArchive) {
                if ($task.id -and !$knownIds.Contains($task.id)) {
                    [void]$knownIds.Add($task.id)
                    [void]$mergedTasks.Add($task)
                }
            }

            foreach ($task in $existingArchiveTasks) {
                if ($task.id -and !$knownIds.Contains($task.id)) {
                    [void]$knownIds.Add($task.id)
                    [void]$mergedTasks.Add($task)
                }
            }

            $archiveObj = [ordered]@{
                "description"    = "Historical archive of completed tasks older than the active window."
                "totalArchived"  = $mergedTasks.Count
                "completedTasks" = $mergedTasks
            }
            $archiveJson = $archiveObj | ConvertTo-Json -Depth 10
            [System.IO.File]::WriteAllText($archivePath, $archiveJson, [System.Text.Encoding]::UTF8)

            $state.completedTasks = $keep
            $state.archivedTasksPath = ".agent/archive/completed_tasks_archive.json"
            $state.maxCompletedTasksInState = $maxKeep

            $stateJson = $state | ConvertTo-Json -Depth 10
            [System.IO.File]::WriteAllText($statePath, $stateJson, [System.Text.Encoding]::UTF8)
        }
    }
} catch {
    # Fail silently to avoid breaking execution loop
}

# 2. Read Stop hook payload and resolve per-conversation touched mods
$payload = $null
try {
    $rawInput = if ([Console]::IsInputRedirected) { [Console]::In.ReadToEnd() } else { '' }
    if (-not [string]::IsNullOrWhiteSpace($rawInput)) {
        $payload = $rawInput | ConvertFrom-Json
    }
} catch {
    $payload = $null
}

if ($null -ne $payload -and $payload.PSObject.Properties['terminationReason']) {
    $termReason = [string]$payload.terminationReason
    if ($termReason -eq 'USER_CANCELED' -or $termReason -eq 'ERROR') {
        Write-Output '{"decision":"allow"}'
        exit 0
    }
}

$trackingFile = $null
if ($null -ne $payload) {
    if ($payload.PSObject.Properties['artifactDirectoryPath'] -and -not [string]::IsNullOrWhiteSpace([string]$payload.artifactDirectoryPath)) {
        $trackingFile = Join-Path ([string]$payload.artifactDirectoryPath) "scratch\.touched_mods.json"
    } elseif ($payload.PSObject.Properties['conversationId'] -and -not [string]::IsNullOrWhiteSpace([string]$payload.conversationId)) {
        $trackingFile = Join-Path $env:TEMP ("antigravity_hooks\" + [string]$payload.conversationId + "\touched_mods.json")
    }
}

if ([string]::IsNullOrWhiteSpace($trackingFile) -or -not (Test-Path $trackingFile)) {
    Write-Output '{"decision":"allow"}'
    exit 0
}

$touchedMods = New-Object 'System.Collections.Generic.List[string]'
try {
    $rawTouched = [System.IO.File]::ReadAllText($trackingFile, [System.Text.Encoding]::UTF8)
    if (-not [string]::IsNullOrWhiteSpace($rawTouched)) {
        $parsed = $rawTouched | ConvertFrom-Json
        if ($parsed -is [string]) {
            if (-not [string]::IsNullOrWhiteSpace($parsed)) {
                [void]$touchedMods.Add($parsed)
            }
        } elseif ($parsed -is [System.Collections.IEnumerable]) {
            foreach ($item in $parsed) {
                $s = [string]$item
                if (-not [string]::IsNullOrWhiteSpace($s)) {
                    [void]$touchedMods.Add($s)
                }
            }
        }
    }
} catch {
    Write-Output '{"decision":"allow"}'
    exit 0
}

if ($touchedMods.Count -eq 0) {
    Remove-Item -Path $trackingFile -Force -ErrorAction SilentlyContinue
    Write-Output '{"decision":"allow"}'
    exit 0
}

# Order touched mods using suite.json canonical order (fallback: upstream libs first)
$upstreamOrder = @("VikingLib", "VikingAI", "VikingQoL", "VikingHomage")
$suiteJsonPath = Join-Path $workspaceRoot "suite.json"
if (Test-Path $suiteJsonPath) {
    try {
        $suiteData = Get-Content $suiteJsonPath -Raw | ConvertFrom-Json
        if ($suiteData.mods) {
            $upstreamOrder = @($suiteData.mods | ForEach-Object { [string]$_.name })
        }
    } catch {}
}
$orderedMods = New-Object 'System.Collections.Generic.List[string]'
$remainingSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

foreach ($m in $touchedMods) {
    [void]$remainingSet.Add($m)
}

foreach ($up in $upstreamOrder) {
    if ($remainingSet.Contains($up)) {
        [void]$orderedMods.Add($up)
        [void]$remainingSet.Remove($up)
    }
}

$others = @($remainingSet | Sort-Object)
foreach ($other in $others) {
    [void]$orderedMods.Add($other)
}

# 3. Acquire system-wide mutex to prevent concurrent MSBuild collisions
$mutex = New-Object System.Threading.Mutex($false, "Global\DigitalVikingsBuildLock")
$hasHandle = $false

try {
    try {
        $hasHandle = $mutex.WaitOne([TimeSpan]::FromSeconds(90))
    } catch [System.Threading.AbandonedMutexException] {
        $hasHandle = $true
    }

    $unbuilt = New-Object 'System.Collections.Generic.List[string]'
    foreach ($m in $orderedMods) {
        [void]$unbuilt.Add($m)
    }

    foreach ($modName in $orderedMods) {
        $modDir = Join-Path (Join-Path $workspaceRoot "mods") $modName
        $buildScript = Join-Path $modDir "build.ps1"
        if (![System.IO.Directory]::Exists($modDir) -or ![System.IO.File]::Exists($buildScript)) {
            [void]$unbuilt.Remove($modName)
            continue
        }

        $dllPath = Join-Path $modDir "bin\Debug\netstandard2.1\$modName.dll"

        # build.ps1 compiles, deploys to Gale, and runs inspect-assembly.ps1 -AuditMod automatically
        $buildOutput = & powershell -NoProfile -ExecutionPolicy Bypass -File $buildScript -Configuration Debug 2>&1
        if ($LASTEXITCODE -ne 0) {
            $errors = @($buildOutput | Where-Object { $_ -match '(?i)error\s+CS' -or $_ -match '(?i)Build FAILED' -or $_ -match '(?i)Audit' -or $_ -match '(?i)CRITICAL' })
            if ($errors.Count -eq 0) { $errors = @($buildOutput | Select-Object -Last 12) }

            # Persist remaining unbuilt mods (including the failed one)
            $remainJson = ConvertTo-Json -InputObject @($unbuilt.ToArray()) -Compress
            [System.IO.File]::WriteAllText($trackingFile, $remainJson, [System.Text.Encoding]::UTF8)

            $resp = [ordered]@{
                "decision" = "continue"
                "reason"   = "Build or static audit failed in ${modName}:`n" + ($errors -join "`n")
            }
            Write-Output ($resp | ConvertTo-Json -Compress)
            exit 0
        }

        if ([System.IO.File]::Exists($dllPath)) {
            [System.IO.File]::SetLastWriteTimeUtc($dllPath, [DateTime]::UtcNow)
        }

        [void]$unbuilt.Remove($modName)
        if ($unbuilt.Count -gt 0) {
            $remainJson = ConvertTo-Json -InputObject @($unbuilt.ToArray()) -Compress
            [System.IO.File]::WriteAllText($trackingFile, $remainJson, [System.Text.Encoding]::UTF8)
        } else {
            Remove-Item -Path $trackingFile -Force -ErrorAction SilentlyContinue
        }
    }

    Remove-Item -Path $trackingFile -Force -ErrorAction SilentlyContinue
    Write-Output '{"decision":"allow"}'
} finally {
    if ($hasHandle) {
        $mutex.ReleaseMutex()
    }
    $mutex.Dispose()
}
