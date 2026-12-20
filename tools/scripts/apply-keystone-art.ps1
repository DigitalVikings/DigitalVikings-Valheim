<#
.SYNOPSIS
    Applies the uniform master Norse border to raw keystone art for VikingSkills.

.DESCRIPTION
    Automates the keystone compositing pipeline:
    Raw Interior Art -> Circular Aperture Clip -> Master Uniform Border Overlay -> Target 128x128 Game Asset.

.PARAMETER All
    Batch-processes all raw icons found in VikingSkills/assets_raw/keystones/ into VikingSkills/assets/keystones/.

.PARAMETER Skill
    Processes only the raw icons under a specific skill subfolder (e.g., -Skill axes).

.PARAMETER InputPath
    Direct path to a single raw art image.

.PARAMETER OutputPath
    Direct path to save the composited icon.

.PARAMETER GenerateBorder
    Forces regeneration of the master keystone_border.png template.

.EXAMPLE
    .\scripts\apply-keystone-art.ps1 -All
    .\scripts\apply-keystone-art.ps1 -Skill clubs
    .\scripts\apply-keystone-art.ps1 -InputPath "raw_axes.png" -OutputPath "VikingSkills\assets\keystones\axes\axes_20a.png"
#>
[CmdletBinding()]
param (
    [switch]$All,
    [string]$Skill,
    [string]$InputPath,
    [string]$OutputPath,
    [switch]$GenerateBorder,
    [int]$Size = 128
)

$ErrorActionPreference = "Stop"

$scriptDir = $PSScriptRoot
$pythonScript = Join-Path $scriptDir "composite_keystone.py"

# Resolve python launcher
$pyExe = "py"
try {
    & $pyExe --version | Out-Null
} catch {
    $pyExe = "python"
}

if ($GenerateBorder) {
    Write-Host "Regenerating master keystone border template..." -ForegroundColor Cyan
    & $pyExe $pythonScript --generate-border
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    return
}

if ($InputPath -and $OutputPath) {
    Write-Host "Compositing single keystone: $InputPath -> $OutputPath" -ForegroundColor Cyan
    & $pyExe $pythonScript --input $InputPath --output $OutputPath --size $Size
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    return
}

if ($Skill) {
    Write-Host "Batch compositing keystones for skill '$Skill'..." -ForegroundColor Cyan
    & $pyExe $pythonScript --skill $Skill --size $Size
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    return
}

if ($All) {
    Write-Host "Batch compositing all keystones from assets_raw to assets..." -ForegroundColor Cyan
    & $pyExe $pythonScript --all --size $Size
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    return
}

Write-Host "Usage: .\scripts\apply-keystone-art.ps1 [-All] [-Skill <name>] [-InputPath <in> -OutputPath <out>] [-GenerateBorder]" -ForegroundColor Yellow
