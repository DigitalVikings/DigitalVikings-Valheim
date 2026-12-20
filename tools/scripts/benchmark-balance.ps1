<#
.SYNOPSIS
    Offline Valheim Vanilla Balance Benchmark Extractor & Query Tool.

.DESCRIPTION
    Pulls real serialized combat, armor, shield, food, and creature stats directly
    from Valheim's SoftRef bundles via `inspect-assets.ps1 -Balance -Json`, caches
    `ModResearch/valheim_vanilla_balance.json`, and builds a concise benchmark sheet
    at `ModResearch/VALHEIM_BALANCE_BENCHMARKS.md`.

    Supports instant filtering (`-Filter`) and category queries (`-Category`) so
    designers and agents never guess weapon DPS, stamina ratios, armor curves, or
    creature HP tiers when tuning mods.

.EXAMPLE
    .\scripts\benchmark-balance.ps1
    .\scripts\benchmark-balance.ps1 -Filter Axe -Category weapons
    .\scripts\benchmark-balance.ps1 -Filter Wolf -Category creatures
#>
[CmdletBinding()]
param(
    [ValidateSet("all", "weapons", "shields", "armor", "foods", "creatures")]
    [string]$Category = "all",
    [string]$Filter = "",
    [switch]$RefreshCache
)

$ErrorActionPreference = "Stop"
$workspaceRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$researchDir = Join-Path $workspaceRoot "ModResearch"
if (-not (Test-Path $researchDir)) { New-Item -ItemType Directory -Path $researchDir -Force | Out-Null }

$jsonCachePath = Join-Path $researchDir "valheim_vanilla_balance.json"
$markdownPath = Join-Path $researchDir "VALHEIM_BALANCE_BENCHMARKS.md"
$inspectAssets = Join-Path $workspaceRoot ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1"

if ($RefreshCache -or -not (Test-Path $jsonCachePath)) {
    Write-Host "[Balance] Extracting vanilla stats from Valheim SoftRef bundles..." -ForegroundColor Cyan
    $rawJson = powershell -NoProfile -ExecutionPolicy Bypass -File $inspectAssets -Balance -Json
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($rawJson)) {
        throw "inspect-assets.ps1 -Balance -Json failed."
    }
    Set-Content -Path $jsonCachePath -Value $rawJson -Encoding UTF8
}

$data = Get-Content -Path $jsonCachePath -Raw | ConvertFrom-Json

# Generate consolidated Markdown benchmark sheet whenever full cache is built or refreshed
if ($RefreshCache -or -not (Test-Path $markdownPath)) {
    $sb = [System.Text.StringBuilder]::new()
    [void]$sb.AppendLine("# Valheim Vanilla Balance Benchmarks (Offline Extracted)")
    [void]$sb.AppendLine("")
    [void]$sb.AppendLine("Auto-extracted directly from Valheim's serialized prefabs via `scripts/benchmark-balance.ps1`.")
    [void]$sb.AppendLine("Use these curves to anchor new weapons (`VikingWeapons`), creatures (`VikingFoes`), wards, and skills (`VikingSkills`).")
    [void]$sb.AppendLine("")

    [void]$sb.AppendLine("## 1. Player Weapons & Magic Staves ($($data.weapons.Count) items)")
    [void]$sb.AppendLine("| Prefab | Skill | Base Dmg | Max Lvl Dmg | Stamina | Dmg/Stam | Parry | Breakdown |")
    [void]$sb.AppendLine("| :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- |")
    foreach ($w in $data.weapons) {
        [void]$sb.AppendLine("| ``$($w.prefab)`` | $($w.skill) | $($w.baseDamage) | $($w.maxDamage) | $($w.stamina) | $($w.dmgPerStamina) | $($w.parryBonus)x | $($w.breakdown) |")
    }
    [void]$sb.AppendLine("")

    [void]$sb.AppendLine("## 2. Shields ($($data.shields.Count) items)")
    [void]$sb.AppendLine("| Prefab | Block Power | Max Block | Deflect | Parry Bonus | Move Mod |")
    [void]$sb.AppendLine("| :--- | ---: | ---: | ---: | ---: | ---: |")
    foreach ($s in $data.shields) {
        [void]$sb.AppendLine("| ``$($s.prefab)`` | $($s.blockPower) | $($s.maxBlock) | $($s.deflect) | $($s.parryBonus)x | $($s.moveMod) |")
    }
    [void]$sb.AppendLine("")

    [void]$sb.AppendLine("## 3. Armor Pieces ($($data.armor.Count) items)")
    [void]$sb.AppendLine("| Prefab | Slot | Base Armor | Max Armor | Move Mod |")
    [void]$sb.AppendLine("| :--- | :--- | ---: | ---: | ---: |")
    foreach ($a in $data.armor) {
        [void]$sb.AppendLine("| ``$($a.prefab)`` | $($a.slot) | $($a.armor) | $($a.maxArmor) | $($a.moveMod) |")
    }
    [void]$sb.AppendLine("")

    [void]$sb.AppendLine("## 4. Food & Consumables ($($data.foods.Count) items)")
    [void]$sb.AppendLine("| Prefab | HP | Stamina | Eitr | Total Pool | Duration (s) | Regen |")
    [void]$sb.AppendLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: |")
    foreach ($f in $data.foods) {
        [void]$sb.AppendLine("| ``$($f.prefab)`` | $($f.health) | $($f.stamina) | $($f.eitr) | $($f.totalPool) | $($f.durationSec) | $($f.regen) |")
    }
    [void]$sb.AppendLine("")

    [void]$sb.AppendLine("## 5. Creatures ($($data.creatures.Count) entities)")
    [void]$sb.AppendLine("| Prefab | Group | HP | Walk / Run | Damage Modifiers |")
    [void]$sb.AppendLine("| :--- | :--- | ---: | :--- | :--- |")
    foreach ($c in $data.creatures) {
        [void]$sb.AppendLine("| ``$($c.prefab)`` | $($c.group) | $($c.health) | $($c.walkSpeed) / $($c.runSpeed) | $($c.modifiers) |")
    }

    Set-Content -Path $markdownPath -Value $sb.ToString() -Encoding UTF8
}

function Show-Filtered($title, $rows) {
    $matched = if ([string]::IsNullOrWhiteSpace($Filter)) { $rows } else {
        $rows | Where-Object { $_.prefab -match [regex]::Escape($Filter) -or ($_.skill -and $_.skill -match [regex]::Escape($Filter)) -or ($_.group -and $_.group -match [regex]::Escape($Filter)) }
    }
    if ($matched.Count -eq 0) { return }
    Write-Host "`n=== $title ($($matched.Count) shown) ===" -ForegroundColor Cyan
    $matched | Select-Object -First 25 | Format-Table -AutoSize
}

if ($Category -in @("all", "weapons"))   { Show-Filtered "Weapons" $data.weapons }
if ($Category -in @("all", "shields"))   { Show-Filtered "Shields" $data.shields }
if ($Category -in @("all", "armor"))     { Show-Filtered "Armor" $data.armor }
if ($Category -in @("all", "foods"))     { Show-Filtered "Foods" $data.foods }
if ($Category -in @("all", "creatures")) { Show-Filtered "Creatures" $data.creatures }

Write-Host "[OK] Benchmark JSON: $jsonCachePath" -ForegroundColor Green
Write-Host "[OK] Benchmark Sheet: $markdownPath" -ForegroundColor Green
