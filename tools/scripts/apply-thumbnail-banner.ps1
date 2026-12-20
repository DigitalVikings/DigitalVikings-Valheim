<#
.SYNOPSIS
    Applies the standardized, 3D chiseled Norse title banner to mod thumbnail icons (256x256).

.DESCRIPTION
    Wraps composite_thumbnail.py to render 3D Euclidean Distance Transform (EDT) prism-chisel
    typography directly over background artwork, with anchored baseline, auto-width filling,
    and two-tone elemental glowing auras.

.PARAMETER All
    Processes all 8 mods in the repository automatically.

.PARAMETER InputPath
    Path to the source raw artwork (PNG, JPEG, etc.).

.PARAMETER OutputPath
    Destination path for the composited 256x256 PNG icon. Defaults to <dirname>/icon.png.

.PARAMETER Prefix
    Prefix text (default "VIKING").

.PARAMETER Suffix
    Suffix text (e.g. "FOES", "WEAPONS", "CLIMATE", "HUSBANDRY", "LIB", "SKILLS", "WARDS").

.EXAMPLE
    .\scripts\apply-thumbnail-banner.ps1 -All
    .\scripts\apply-thumbnail-banner.ps1 -InputPath RestedRites/icon_raw.png -OutputPath RestedRites/icon.png -Prefix "RESTED" -Suffix "RITES"
#>

[CmdletBinding(DefaultParameterSetName = "Single")]
param(
    [Parameter(ParameterSetName = "All", Mandatory = $true)]
    [switch]$All,

    [Parameter(ParameterSetName = "Single", Mandatory = $true, Position = 0)]
    [string]$InputPath,

    [Parameter(ParameterSetName = "Single", Position = 1)]
    [string]$OutputPath,

    [Parameter(ParameterSetName = "Single", Position = 2)]
    [string]$Prefix = "VIKING",

    [Parameter(ParameterSetName = "Single", Position = 3)]
    [string]$Suffix = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$pythonExe = "%USERPROFILE%\\AppData\Local\Python\bin\python.exe"
$scriptPath = Join-Path $PSScriptRoot "composite_thumbnail.py"

if (-not (Test-Path $pythonExe)) {
    throw "Python executable not found at $pythonExe"
}

if ($All) {
    Write-Host "Compositing thumbnails across all mods..." -ForegroundColor Cyan
    & $pythonExe $scriptPath --all
    exit $LASTEXITCODE
}

if (-not (Test-Path $InputPath)) {
    throw "Input file not found: $InputPath"
}

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $parentDir = Split-Path $InputPath -Parent
    if ([string]::IsNullOrEmpty($parentDir)) { $parentDir = "." }
    $OutputPath = Join-Path $parentDir "icon.png"
}

if ([string]::IsNullOrWhiteSpace($Suffix) -and $Prefix -eq "VIKING") {
    $folderName = Split-Path (Resolve-Path $InputPath) -Parent | Split-Path -Leaf
    if ($folderName -match "^Viking(.+)$") {
        $Suffix = $Matches[1].ToUpperInvariant()
    } elseif ($folderName -eq "RestedRites") {
        $Prefix = "RESTED"
        $Suffix = "RITES"
    }
}

& $pythonExe $scriptPath --input $InputPath --output $OutputPath --prefix $Prefix --suffix $Suffix
