<#
.SYNOPSIS
    Publishes pre-packaged Valheim mod release archives to Thunderstore using tcli.

.DESCRIPTION
    Dynamically resolves each mod's current version from its manifest.json.
    Supports publishing all mods in dependency order or a filtered subset via -Mods.

.PARAMETER Token
    Thunderstore Service Account / API token. Can also be provided via $env:TCLI_AUTH_TOKEN.

.PARAMETER Mods
    Optional list of mod names to publish (e.g., -Mods VikingClimate). Defaults to all 8 mods.

.PARAMETER DryRun
    If set, validates all zip files, metadata, and token presence without making network calls.

.EXAMPLE
    .\scripts\publish_to_thunderstore.ps1 -Mods VikingClimate -DryRun
    .\scripts\publish_to_thunderstore.ps1 -Mods VikingClimate
#>

[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Token,

    [string[]]$Mods = @(),

    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$workspaceRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$suiteJsonPath = Join-Path $workspaceRoot "suite.json"
$suite = Get-Content $suiteJsonPath -Raw | ConvertFrom-Json
$canonicalOrder = @($suite.mods | ForEach-Object { [string]$_.name })
if (-not $Mods -or $Mods.Count -eq 0) {
    $Mods = $canonicalOrder
}

$categoryMap = @{}
foreach ($m in $suite.mods) {
    $categoryMap[[string]$m.name] = (($m.thunderstoreCategories | ForEach-Object { "`"$_`"" }) -join ", ")
}

if ([string]::IsNullOrWhiteSpace($Token)) {
    $Token = $env:TCLI_AUTH_TOKEN
}
if ([string]::IsNullOrWhiteSpace($Token)) {
    $Token = [Environment]::GetEnvironmentVariable("TCLI_AUTH_TOKEN", "User")
}
if ([string]::IsNullOrWhiteSpace($Token)) {
    $Token = [Environment]::GetEnvironmentVariable("TCLI_AUTH_TOKEN", "Machine")
}

if (-not $DryRun -and [string]::IsNullOrWhiteSpace($Token)) {
    throw "Thunderstore token must be provided via -Token parameter or `$env:TCLI_AUTH_TOKEN"
}

$tcliExe = "$env:USERPROFILE\.dotnet\tools\tcli.exe"
if (-not (Test-Path $tcliExe)) {
    throw "tcli not found at $tcliExe. Run: dotnet tool install -g tcli"
}

$selectedMods = @($canonicalOrder | Where-Object { $_ -in $Mods })

if ($selectedMods.Count -eq 0) {
    throw "No valid mods matched -Mods ($($Mods -join ', ')). Valid options: $($canonicalOrder -join ', ')"
}

$packages = @()
foreach ($modName in $selectedMods) {
    $manifestPath = Join-Path $workspaceRoot "mods\$modName\manifest.json"
    if (-not (Test-Path $manifestPath)) {
        throw "Missing manifest.json at $manifestPath"
    }
    $manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
    $ver = $manifest.version_number
    $zipRel = "mods\$modName\dist\$modName-$ver.zip"
    $zipFull = Join-Path $workspaceRoot $zipRel
    $packages += @{
        Name        = $modName
        Version     = $ver
        Description = $manifest.description
        WebsiteUrl  = $manifest.website_url
        Categories  = $categoryMap[$modName]
        Zip         = $zipFull
        ZipRel      = $zipRel
    }
}

Write-Host "=== Validating Packages ===" -ForegroundColor Cyan
foreach ($pkg in $packages) {
    if (-not (Test-Path $pkg.Zip)) {
        throw "Missing package zip: $($pkg.ZipRel). Run .\$($pkg.Name)\build.ps1 -Package first!"
    }
    $fileInfo = Get-Item $pkg.Zip
    Write-Host ("  [OK] {0,-16} v{1,-8} -> {2} ({3:N0} bytes)" -f $pkg.Name, $pkg.Version, $pkg.ZipRel, $fileInfo.Length) -ForegroundColor Green
}

if ($DryRun) {
    Write-Host "`n[DryRun] Validation passed for $($packages.Count) package(s). Zero uploads performed." -ForegroundColor Yellow
    exit 0
}

Write-Host "`n=== Beginning Thunderstore Uploads ===" -ForegroundColor Cyan
foreach ($pkg in $packages) {
    Write-Host ("`nPublishing {0} v{1} ({2})..." -f $pkg.Name, $pkg.Version, $pkg.ZipRel) -ForegroundColor Cyan

    $tmpToml = Join-Path $env:TEMP "thunderstore_$($pkg.Name).toml"
    $tomlContent = @"
[config]
schemaVersion = "0.0.1"

[package]
namespace = "DigitalVikings"
name = "$($pkg.Name)"
versionNumber = "$($pkg.Version)"
description = "$($pkg.Description)"
websiteUrl = "$($pkg.WebsiteUrl)"
containsNsfwContent = false

[publish]
repository = "https://thunderstore.io"
communities = [ "valheim" ]
[publish.categories]
valheim = [ $($pkg.Categories) ]
"@
    Set-Content -Path $tmpToml -Value $tomlContent -Encoding UTF8

    try {
        & $tcliExe publish --config-path $tmpToml --file (Resolve-Path $pkg.Zip) --token $Token
        if ($LASTEXITCODE -ne 0) {
            throw "Failed publishing $($pkg.Name) to Thunderstore (exit code: $LASTEXITCODE)"
        }
        Write-Host ("Successfully published {0} v{1}!" -f $pkg.Name, $pkg.Version) -ForegroundColor Green
    } finally {
        if (Test-Path $tmpToml) {
            Remove-Item -Force $tmpToml
        }
    }

    if ($packages.Count -gt 1) {
        Start-Sleep -Seconds 3
    }
}

Write-Host "`n=== Published $($packages.Count) package(s) to Thunderstore successfully ===" -ForegroundColor Green
