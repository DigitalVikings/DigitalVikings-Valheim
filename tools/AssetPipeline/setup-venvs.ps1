<#
.SYNOPSIS
    Resumable, sequential (one-package-at-a-time) setup for AssetPipeline Python venvs.
    Designed for slow connections and leverages the local uv cache (%LOCALAPPDATA%\uv\cache).
#>
[CmdletBinding()]
param(
    [string[]]$Targets = @("2d", "3d")
)

$ErrorActionPreference = "Continue"
$env:UV_CONCURRENT_DOWNLOADS = "1"
$env:UV_CONCURRENT_INSTALLS = "1"

$scriptDir = $PSScriptRoot
$logFile = Join-Path $scriptDir "venv-setup.log"

$uvExe = (Get-Command uv -ErrorAction SilentlyContinue).Source
if (-not $uvExe) {
    $fallback = Join-Path $env:USERPROFILE ".local\bin\uv.exe"
    if (Test-Path $fallback) { $uvExe = $fallback } else { throw "uv executable not found." }
}

function Write-Log([string]$Message) {
    $line = "[{0}] {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $Message
    Add-Content -Path $logFile -Value $line -Encoding UTF8
}

Write-Log "=== AssetPipeline sequential venv setup started (targets: $($Targets -join ', ')) ==="

$totalFailed = @()

foreach ($t in $Targets) {
    $venvName = ".venv_$t"
    $venvDir = Join-Path $scriptDir $venvName
    $reqFile = Join-Path $scriptDir "requirements-$t.txt"
    $pyExe = Join-Path $venvDir "Scripts\python.exe"

    if (-not (Test-Path $reqFile)) {
        Write-Log "[$venvName] ERROR missing $reqFile"
        $totalFailed += "$venvName`:<missing-req-file>"
        continue
    }

    if (-not (Test-Path $pyExe)) {
        Write-Log "[$venvName] Creating venv with Python 3.12..."
        & $uvExe venv $venvDir --python 3.12 2>&1 | ForEach-Object { Write-Log "[$venvName] $_" }
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $pyExe)) {
            Write-Log "[$venvName] ERROR failed to create venv"
            $totalFailed += "$venvName`:<venv-create>"
            continue
        }
    }

    $installed = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    (& $uvExe pip freeze --python $pyExe 2>$null) | Where-Object { $_ -and $_ -notmatch '^Using Python' } | ForEach-Object {
        [void]$installed.Add($_.Trim())
    }

    $packages = @(Get-Content $reqFile | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith("#") })
    $total = $packages.Count
    $idx = 0
    Write-Log "[$venvName] Processing $total packages sequentially (already installed: $($installed.Count))..."

    foreach ($pkg in $packages) {
        $idx++
        if ($installed.Contains($pkg)) {
            Write-Log "[$venvName] [$idx/$total] SKIP $pkg"
            continue
        }

        $ok = $false
        for ($attempt = 1; $attempt -le 2; $attempt++) {
            & $uvExe pip install --python $pyExe --no-deps --extra-index-url https://download.pytorch.org/whl/cu128 --index-strategy unsafe-best-match "$pkg" 2>&1 | Out-Null
            if ($LASTEXITCODE -eq 0) {
                $ok = $true
                break
            }
            if ($attempt -eq 1) {
                Write-Log "[$venvName] [$idx/$total] RETRY $pkg"
                Start-Sleep -Seconds 2
            }
        }

        if ($ok) {
            Write-Log "[$venvName] [$idx/$total] OK $pkg"
        } else {
            Write-Log "[$venvName] [$idx/$total] FAIL $pkg"
            $totalFailed += "${venvName}:$pkg"
        }
    }
}

if ($totalFailed.Count -eq 0) {
    Write-Log "[DONE] All requested venv packages installed successfully with 0 failures."
} else {
    Write-Log "[DONE] Finished with $($totalFailed.Count) failure(s): $($totalFailed -join '; ')"
}
