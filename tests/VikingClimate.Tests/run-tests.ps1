param(
    [switch]$OpenDashboard
)

$ErrorActionPreference = "Stop"

# Auto-sync exported Valheim builds from VanillaPlus-DEV into Fixtures/
$exportDir = Join-Path $env:APPDATA "com.kesomannen.gale\valheim\profiles\VanillaPlus-DEV\BepInEx\config\VikingClimate_Builds"
$fixturesDir = Join-Path $PSScriptRoot "Fixtures"
if (Test-Path $exportDir) {
    New-Item -ItemType Directory -Path $fixturesDir -Force | Out-Null
    Copy-Item (Join-Path $exportDir "*.json") $fixturesDir -Force -ErrorAction SilentlyContinue
}

$userDotNet = "$env:LocalAppData\Microsoft\dotnet"
if (Test-Path "$userDotNet\dotnet.exe") {
    $env:DOTNET_ROOT = $userDotNet
    $dotnetExe = "$userDotNet\dotnet.exe"
} else {
    $dotnetExe = "dotnet"
}

Push-Location $PSScriptRoot
try {
    & $dotnetExe test --verbosity normal
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    $dashboard = Join-Path $PSScriptRoot "Reports\dashboard.html"
    if (Test-Path $dashboard) {
        Write-Host ""
        Write-Host "Dashboard generated: $dashboard" -ForegroundColor Green
        if ($OpenDashboard) {
            Start-Process $dashboard
        }
    }
} finally {
    Pop-Location
}
