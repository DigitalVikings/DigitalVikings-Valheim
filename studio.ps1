<#
.SYNOPSIS
    Launches the DigitalVikings Studio Command Center local web UI on http://localhost:5177.
#>
[CmdletBinding()]
param(
    [int]$Port = 5177,
    [switch]$NoBrowser
)

$ErrorActionPreference = "Stop"
$workspaceRoot = $PSScriptRoot
$projPath = Join-Path $workspaceRoot "tools\StudioCommandCenter\StudioCommandCenter.csproj"

$userDotNet = "$env:LocalAppData\Microsoft\dotnet"
if (Test-Path "$userDotNet\dotnet.exe") {
    $env:DOTNET_ROOT = $userDotNet
    $env:Path = "$userDotNet;$env:Path"
    $dotnetExe = "$userDotNet\dotnet.exe"
} else {
    $dotnetExe = "dotnet"
}

$url = "http://localhost:$Port"
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " DigitalVikings Studio Command Center" -ForegroundColor Cyan
Write-Host " URL: $url" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Cyan

if (-not $NoBrowser) {
    Start-Job -ScriptBlock {
        param($targetUrl)
        Start-Sleep -Seconds 3
        Start-Process $targetUrl
    } -ArgumentList $url | Out-Null
}

Push-Location $workspaceRoot
try {
    & $dotnetExe run --project $projPath --no-launch-profile -- --urls $url
} finally {
    Pop-Location
}
