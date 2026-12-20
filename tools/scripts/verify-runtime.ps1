<#
.SYNOPSIS
    Autonomous headless Valheim Dedicated Server runtime smoke-test against a Gale BepInEx profile.

.DESCRIPTION
    Boots Valheim Dedicated Server (`valheim_server.exe`) headless (`-nographics -batchmode`)
    using Doorstop target injection into the specified Gale profile (default: VanillaPlus-DEV),
    isolates world saves inside a temporary `-savedir`, runs through Chainloader, ObjectDB,
    ZNetScene, ZoneSystem, DungeonDB, and Game Server startup, and audits `BepInEx\LogOutput.log`
    for plugin load failures, Harmony exceptions, or unhandled managed C# errors.

.EXAMPLE
    .\scripts\verify-runtime.ps1
    .\scripts\verify-runtime.ps1 -FocusMod VikingQoL
    .\scripts\verify-runtime.ps1 -InstallServer
#>
[CmdletBinding()]
param(
    [string]$Profile = "VanillaPlus-DEV",
    [string]$ModManager = "Gale",
    [string]$FocusMod = "",
    [int]$TimeoutSec = 65,
    [int]$PostReadyWaitSec = 4,
    [int]$Port = 2499,
    [string]$ServerDir = "$env:LOCALAPPDATA\ValheimDedicatedServer",
    [string]$ValheimClientDir = "C:\Program Files (x86)\Steam\steamapps\common\Valheim",
    [switch]$FreshWorld,
    [switch]$InstallServer
)

$ErrorActionPreference = "Stop"
$workspaceRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path

$profilesRoot = if ($ModManager -eq "Gale") {
    "$env:APPDATA\com.kesomannen.gale\valheim\profiles"
} else {
    "$env:APPDATA\r2modmanPlus-local\Valheim\profiles"
}

$profileDir = Join-Path $profilesRoot $Profile
$preloader = Join-Path $profileDir "BepInEx\core\BepInEx.Preloader.dll"
$pluginsDir = Join-Path $profileDir "BepInEx\plugins"
$bepLog = Join-Path $profileDir "BepInEx\LogOutput.log"

if (!(Test-Path $preloader)) {
    throw "BepInEx preloader not found in profile '$Profile': $preloader"
}

$srvExe = Join-Path $ServerDir "valheim_server.exe"
if (!(Test-Path $srvExe)) {
    if (!$InstallServer) {
        throw "Valheim Dedicated Server not found at '$ServerDir'. Re-run with -InstallServer to download anonymously via SteamCMD (~2.1 GB)."
    }
    $steamCmdDir = "$env:LOCALAPPDATA\SteamCMD"
    $steamCmdExe = Join-Path $steamCmdDir "steamcmd.exe"
    if (!(Test-Path $steamCmdExe)) {
        Write-Host "[RuntimeVerify] Downloading portable SteamCMD..." -ForegroundColor Cyan
        New-Item -ItemType Directory -Path $steamCmdDir -Force | Out-Null
        $zipPath = Join-Path $env:TEMP "steamcmd.zip"
        Invoke-WebRequest -Uri "https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip" -OutFile $zipPath -UseBasicParsing
        Expand-Archive -Path $zipPath -DestinationPath $steamCmdDir -Force
        Remove-Item $zipPath -Force
    }
    Write-Host "[RuntimeVerify] Installing Valheim Dedicated Server (app 896660) anonymously..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Path $ServerDir -Force | Out-Null
    & $steamCmdExe +force_install_dir $ServerDir +login anonymous +app_update 896660 validate +quit
    if (!(Test-Path $srvExe)) { throw "SteamCMD finished but valheim_server.exe is still missing." }
}

# Ensure Doorstop files are present in ServerDir without installing a global BepInEx folder there
foreach ($dsItem in @("winhttp.dll", ".doorstop_version", "doorstop_config.ini", "doorstop_libs")) {
    $dst = Join-Path $ServerDir $dsItem
    if (!(Test-Path $dst)) {
        $src = Join-Path $ValheimClientDir $dsItem
        if (Test-Path $src) {
            Copy-Item -Path $src -Destination $dst -Recurse -Force
        }
    }
}
if (!(Test-Path (Join-Path $ServerDir "winhttp.dll"))) {
    $profileWinhttp = Join-Path $profileDir "winhttp.dll"
    if (Test-Path $profileWinhttp) {
        Copy-Item -Path $profileWinhttp -Destination (Join-Path $ServerDir "winhttp.dll") -Force
    } else {
        throw "Doorstop winhttp.dll missing in both '$ValheimClientDir' and '$profileDir'."
    }
}

$mutex = New-Object System.Threading.Mutex($false, "Global\DigitalVikingsRuntimeLock")
$hasLock = $false

try {
    try {
        $hasLock = $mutex.WaitOne([TimeSpan]::FromSeconds(90))
    } catch [System.Threading.AbandonedMutexException] {
        $hasLock = $true
    }
    if (!$hasLock) { throw "Timed out waiting for DigitalVikingsRuntimeLock." }

    $saveDir = Join-Path $env:TEMP "DV_RuntimeSmokeSave"
    if (Test-Path $saveDir) { Remove-Item -Recurse -Force $saveDir }
    $worldsLocal = Join-Path $saveDir "worlds_local"
    New-Item -ItemType Directory -Path $worldsLocal -Force | Out-Null

    $worldCacheDir = Join-Path $ServerDir "SmokeWorldCache"
    if (!$FreshWorld -and (Test-Path (Join-Path $worldCacheDir "DV_SmokeWorld.db"))) {
        Copy-Item (Join-Path $worldCacheDir "DV_SmokeWorld.*") $worldsLocal -Force
    }

    $unityLog = Join-Path $saveDir "unity_server.log"
    $prevSteamAppId = $env:SteamAppId
    $env:SteamAppId = "892970"
    $launchUtc = [DateTime]::UtcNow.AddSeconds(-1)
    $proc = $null

    try {
        Write-Host "[RuntimeVerify] Launching headless Valheim server against profile '$Profile'..." -ForegroundColor Cyan
        $argList = @(
            "-nographics", "-batchmode",
            "-name", "`"DV_RuntimeSmoke`"",
            "-port", "$Port",
            "-world", "`"DV_SmokeWorld`"",
            "-password", "`"smoketest`"",
            "-public", "0",
            "-savedir", "`"$saveDir`"",
            "-logfile", "`"$unityLog`"",
            "--doorstop-enabled", "true",
            "--doorstop-target-assembly", "`"$preloader`""
        )
        $proc = Start-Process -FilePath $srvExe -WorkingDirectory $ServerDir -ArgumentList $argList -PassThru

        $reachedChainloader = $false
        $reachedObjectDb = $false
        $reachedZNet = $false
        $reachedServer = $false
        $crashedEarly = $false
        $earlyExitCode = 0

        function Read-SharedText([string]$Path) {
            if (!(Test-Path $Path)) { return "" }
            try {
                $fs = [System.IO.FileStream]::new($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
                try {
                    $sr = [System.IO.StreamReader]::new($fs, [System.Text.Encoding]::UTF8, $true)
                    try { return $sr.ReadToEnd() } finally { $sr.Dispose() }
                } finally { $fs.Dispose() }
            } catch {
                return ""
            }
        }

        for ($elapsed = 0; $elapsed -lt $TimeoutSec; $elapsed++) {
            if ($proc.HasExited) {
                $crashedEarly = $true
                $earlyExitCode = $proc.ExitCode
                break
            }
            Start-Sleep -Seconds 1

            $bepText = ""
            if ((Test-Path $bepLog) -and ((Get-Item $bepLog).LastWriteTimeUtc -ge $launchUtc)) {
                $bepText = Read-SharedText $bepLog
            }
            $unityText = Read-SharedText $unityLog

            if (!$reachedChainloader -and $bepText -match "Chainloader ready") { $reachedChainloader = $true }
            if (!$reachedObjectDb -and ($bepText -match "Sanitized \d+ native prefabs|DungeonDB Start|Zonesystem Start")) { $reachedObjectDb = $true }
            if (!$reachedZNet -and ($bepText -match "Loading: ZNet Start" -or $unityText -match "Loading: ZNet Start")) { $reachedZNet = $true }
            if (!$reachedServer -and ($unityText -match "Game server connected" -or $bepText -match "Game server connected")) {
                $reachedServer = $true
                Start-Sleep -Seconds $PostReadyWaitSec
                break
            }
        }
    } finally {
        if ($proc -and !$proc.HasExited) {
            Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
            Start-Sleep -Milliseconds 400
        }
        $env:SteamAppId = $prevSteamAppId
    }

    # Cache freshly generated smoke world for faster future checks
    if ((Test-Path (Join-Path $worldsLocal "DV_SmokeWorld.db"))) {
        New-Item -ItemType Directory -Path $worldCacheDir -Force | Out-Null
        Copy-Item (Join-Path $worldsLocal "DV_SmokeWorld.*") $worldCacheDir -Force
    }

    if (!(Test-Path $bepLog) -or ((Get-Item $bepLog).LastWriteTimeUtc -lt $launchUtc)) {
        throw "BepInEx LogOutput.log was not updated during run; Doorstop may have failed to inject '$preloader'."
    }

    $logLines = Get-Content $bepLog
    $unityLines = if (Test-Path $unityLog) { Get-Content $unityLog } else { @() }

    # Extract loaded DigitalVikings mods + total loaded plugins
    $loadedLines = @($logLines | Where-Object { $_ -match "^\[Info\s*:\s*BepInEx\]\s+Loading\s+\[(.+?)\]\s+\((.+?)\)" })
    $dvLoaded = @($loadedLines | Where-Object { $_ -match "com\.digitalvikings\." })

    # Expected deployed workspace mods present in pluginsDir
    $expectedMods = @()
    foreach ($dir in (Get-ChildItem $workspaceRoot -Directory)) {
        $csproj = Join-Path $dir.FullName "$($dir.Name).csproj"
        if (Test-Path $csproj) {
            $deployedDll = Join-Path $pluginsDir "$($dir.Name)\$($dir.Name).dll"
            if (Test-Path $deployedDll) {
                $expectedMods += $dir.Name
            }
        }
    }
    if ($FocusMod -and ($expectedMods -notcontains $FocusMod)) {
        $deployedFocus = Join-Path $pluginsDir "$FocusMod\$FocusMod.dll"
        if (!(Test-Path $deployedFocus)) {
            throw "FocusMod '$FocusMod' is not deployed in '$pluginsDir'."
        }
        $expectedMods += $FocusMod
    }

    $missingMods = @()
    foreach ($mod in $expectedMods) {
        if (!($loadedLines -match "\b$([regex]::Escape($mod))\b")) {
            $missingMods += $mod
        }
    }

    # Scan for real managed/BepInEx/Harmony errors while filtering expected NullGfxDevice headless graphics warnings
    $benignGfxPattern = @(
        "Texture2DArray is not supported",
        "Failed to create 2D array texture",
        "AsyncResourceUpload failed",
        "custom render path shader",
        "Hidden/VideoDecode",
        "Hidden/VideoComposite",
        "Could not find video decode shader pass",
        "shader <not found>",
        "Hidden/Dof/DepthOfFieldHdr",
        "Hidden/SunShaftsComposite",
        "Hidden/SimpleClear"
    ) -join "|"

    $realErrors = [System.Collections.ArrayList]::new()
    for ($idx = 0; $idx -lt $logLines.Count; $idx++) {
        $line = $logLines[$idx]
        $isErrorTag = $line -match "^\[Error\s*:"
        $isManagedEx = $line -match "(NullReferenceException|MissingMethodException|MissingFieldException|TypeLoadException|MethodAccessException|HarmonyException|ReflectionTypeLoadException|InvalidOperationException|ArgumentException):"
        if (($isErrorTag -or $isManagedEx) -and ($line -notmatch $benignGfxPattern)) {
            $snippet = $line
            if (($idx + 1) -lt $logLines.Count -and $logLines[$idx + 1] -match "^\s*at\s+|Stack trace:") {
                $snippet += " | " + $logLines[$idx + 1].Trim()
            }
            [void]$realErrors.Add($snippet)
        }
    }

    Write-Host "`n=== Runtime Verification Summary ($Profile) ===" -ForegroundColor Cyan
    Write-Host ("  Milestones : Chainloader={0}, WorldDB/Zone={1}, ZNet={2}, GameServer={3}" -f $reachedChainloader, $reachedObjectDb, $reachedZNet, $reachedServer)
    Write-Host ("  Plugins    : {0} total loaded, {1} DigitalVikings mods active" -f $loadedLines.Count, $dvLoaded.Count)
    foreach ($m in $dvLoaded) { Write-Host "    $m" -ForegroundColor Gray }

    $failed = $false
    if ($crashedEarly) {
        Write-Host "  [FAIL] Server exited unexpectedly with ExitCode=$earlyExitCode" -ForegroundColor Red
        $failed = $true
    }
    if (!$reachedChainloader -or !$reachedObjectDb -or !$reachedZNet) {
        Write-Host "  [FAIL] Failed to reach ZNet/World initialization within ${TimeoutSec}s." -ForegroundColor Red
        $failed = $true
    }
    if ($missingMods.Count -gt 0) {
        Write-Host ("  [FAIL] Deployed workspace mods failed to load: {0}" -f ($missingMods -join ", ")) -ForegroundColor Red
        $failed = $true
    }
    if ($realErrors.Count -gt 0) {
        Write-Host ("  [FAIL] Detected {0} runtime error(s)/exception(s):" -f $realErrors.Count) -ForegroundColor Red
        foreach ($err in $realErrors | Select-Object -First 15) {
            Write-Host "    $err" -ForegroundColor Red
        }
        $failed = $true
    }

    if ($failed) {
        exit 1
    }

    Write-Host "`n[PASS] Headless Valheim runtime boot succeeded with 0 mod/Harmony errors." -ForegroundColor Green
    exit 0
} finally {
    if ($hasLock) {
        try { $mutex.ReleaseMutex() } catch {}
    }
    $mutex.Dispose()
}
