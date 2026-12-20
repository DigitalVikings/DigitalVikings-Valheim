<#
.SYNOPSIS
    Syncs in-game dev profile configuration values back to C# source code defaults across DigitalVikings mods.

.DESCRIPTION
    Scans BepInEx config files (.cfg) from the active Valheim dev profile (auto-resolved from Environment.props / Gale / r2modman),
    parses sections, types, and values, locates the corresponding Config.Bind calls in C# source code (ModConfig.cs),
    and updates default values in C# source to match in-game tuned settings.

.PARAMETER ProfileConfigPath
    Path to the BepInEx config directory containing com.digitalvikings.*.cfg files.
    If omitted, auto-resolves from Environment.props (defaults to Gale VanillaPlus-DEV profile).

.PARAMETER Mod
    Optional filter to sync a specific mod directory or GUID (e.g. 'VikingWeapons' or 'com.digitalvikings.vikingweapons').

.PARAMETER DryRun
    If set, analyzes configs and reports detected differences without modifying any C# source files.

.PARAMETER Build
    If set, triggers .\build.ps1 -Configuration Debug on every mod repository where defaults were updated.

.EXAMPLE
    .\sync-config-defaults.ps1 -DryRun
    Preview all detected configuration diffs across all mods.

.EXAMPLE
    .\sync-config-defaults.ps1 -Mod VikingWeapons
    Sync in-game config defaults back to VikingWeapons source code.

.EXAMPLE
    .\sync-config-defaults.ps1 -Build
    Sync all mods and rebuild updated mods in Debug configuration.
#>

[CmdletBinding()]
param (
    [string]$ProfileConfigPath,
    [string]$Mod,
    [switch]$DryRun,
    [switch]$Build
)

$ErrorActionPreference = "Stop"
$invCulture = [System.Globalization.CultureInfo]::InvariantCulture
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

# Workspace Root Resolution
$workspaceRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " DigitalVikings Config Defaults Synchronizer" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# 1. Resolve ProfileConfigPath from Environment.props / Gale / r2modman / Thunderstore
if (-not $ProfileConfigPath) {
    # Check Environment.props across workspace
    $envPropsCandidates = Get-ChildItem -Path $workspaceRoot -Recurse -Filter "Environment.props" | Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' }
    $modManager = "Gale"
    $profile = "VanillaPlus-DEV"

    foreach ($ep in $envPropsCandidates) {
        try {
            $xml = [xml](Get-Content $ep.FullName)
            if ($xml.Project.PropertyGroup.ModManager) {
                $modManager = $xml.Project.PropertyGroup.ModManager.Trim()
            }
            if ($xml.Project.PropertyGroup.Profile) {
                $profile = $xml.Project.PropertyGroup.Profile.Trim()
                break
            } elseif ($xml.Project.PropertyGroup.R2ModmanProfile) {
                $profile = $xml.Project.PropertyGroup.R2ModmanProfile.Trim()
                break
            }
        } catch { }
    }

    $candidatePaths = @(
        # Gale profile path
        (Join-Path $env:APPDATA "com.kesomannen.gale\valheim\profiles\$profile\BepInEx\config"),
        # r2modman profile path
        (Join-Path $env:APPDATA "r2modmanPlus-local\Valheim\profiles\$profile\BepInEx\config"),
        # Thunderstore Mod Manager profile path
        (Join-Path $env:APPDATA "Thunderstore Mod Manager\DataFolder\Valheim\profiles\$profile\BepInEx\config"),
        # Fallback Gale default
        (Join-Path $env:APPDATA "com.kesomannen.gale\valheim\profiles\VanillaPlus-DEV\BepInEx\config"),
        # Fallback r2modman default
        (Join-Path $env:APPDATA "r2modmanPlus-local\Valheim\profiles\VanillaPlus-DEV\BepInEx\config")
    )

    foreach ($cand in $candidatePaths) {
        if (Test-Path $cand) {
            $hasConfigs = Get-ChildItem -Path $cand -Filter "com.digitalvikings.*.cfg" -ErrorAction SilentlyContinue
            if ($hasConfigs) {
                $ProfileConfigPath = $cand
                break
            }
        }
    }

    if (-not $ProfileConfigPath) {
        Write-Error "Could not locate active profile config path for profile '$profile' ($modManager)."
        exit 1
    }
} elseif (-not (Test-Path $ProfileConfigPath)) {
    Write-Error "Specified ProfileConfigPath does not exist: '$ProfileConfigPath'"
    exit 1
}

Write-Host "Profile Config Path: $ProfileConfigPath" -ForegroundColor Gray
if ($Mod) {
    Write-Host "Mod Filter:          $Mod" -ForegroundColor Gray
}
Write-Host "Execution Mode:      $(if ($DryRun) { 'DRY RUN (Preview Only)' } else { 'ACTIVE (Modifying C# Source)' })" -ForegroundColor $(if ($DryRun) { 'Yellow' } else { 'Green' })
if ($Build) {
    Write-Host "Build After Sync:    Enabled (Debug)" -ForegroundColor Gray
}
Write-Host ""

# Client-specific screen position coordinates that should NOT be synced as global mod defaults
$excludedScreenLayoutKeys = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$null = $excludedScreenLayoutKeys.Add("ThermometerPositionX")
$null = $excludedScreenLayoutKeys.Add("ThermometerPositionY")
$null = $excludedScreenLayoutKeys.Add("UseCustomPosition")

# 2. Known GUID to Folder Map
$knownModDirs = @{
    "com.digitalvikings.vikinglib"       = "VikingLib"
    "com.digitalvikings.vikingqol"       = "VikingQoL"
    "com.digitalvikings.vikingweapons"   = "VikingWeapons"
    "com.digitalvikings.vikingclimate"   = "VikingClimate"
    "com.digitalvikings.vikingskills"     = "VikingSkills"
    "com.digitalvikings.vikinghusbandry" = "VikingHusbandry"
    "com.digitalvikings.restedrites"     = "RestedRites"
    "com.digitalvikings.vikingai"        = "VikingAI"
    "com.digitalvikings.vikingfactions"  = "VikingFactions"
    "com.digitalvikings.vikingfoes"      = "VikingFoes"
    "com.digitalvikings.vikingwards"     = "VikingWards"
    "com.digitalvikings.xpandedportal"   = "XpandedPortal"
}

# 3. Collect Config Files
$cfgFiles = Get-ChildItem -Path $ProfileConfigPath -Filter "com.digitalvikings.*.cfg" -File
if ($cfgFiles.Count -eq 0) {
    Write-Warning "No com.digitalvikings.*.cfg files found in '$ProfileConfigPath'."
    exit 0
}

$totalModsAnalyzed = 0
$totalSettingsAnalyzed = 0
$totalDiffsDetected = 0
$modifiedMods = [System.Collections.Generic.HashSet[string]]::new()
$allDiffReports = [System.Collections.Generic.List[object]]::new()

foreach ($cfgFile in $cfgFiles) {
    $guid = $cfgFile.BaseName.ToLowerInvariant()

    # Determine mod folder
    $modFolder = $null
    if ($knownModDirs.ContainsKey($guid)) {
        $modFolder = $knownModDirs[$guid]
    } else {
        $stripped = $guid -replace '^com\.digitalvikings\.', ''
        $candidateDir = Get-ChildItem -Path $workspaceRoot -Directory | Where-Object { $_.Name -like $stripped } | Select-Object -First 1
        if ($candidateDir) {
            $modFolder = $candidateDir.Name
        }
    }

    if (-not $modFolder) {
        Write-Warning "Could not map GUID '$guid' to any workspace directory. Skipping."
        continue
    }

    $modPath = Join-Path $workspaceRoot $modFolder
    if (-not (Test-Path $modPath)) {
        Write-Warning "Directory '$modPath' for GUID '$guid' does not exist. Skipping."
        continue
    }

    # Apply -Mod filter if provided
    if ($Mod) {
        $filterLower = $Mod.ToLowerInvariant()
        $matchesMod = ($modFolder.ToLowerInvariant() -eq $filterLower) -or
                      ($guid -eq $filterLower) -or
                      ($modFolder.ToLowerInvariant() -like "*$filterLower*") -or
                      ($guid -like "*$filterLower*")
        if (-not $matchesMod) {
            continue
        }
    }

    $totalModsAnalyzed++

    # Locate config files in mod
    $targetConfigFiles = [System.Collections.Generic.List[string]]::new()
    $primaryModConfig = Join-Path $modPath "src\Configuration\ModConfig.cs"
    if (Test-Path $primaryModConfig) {
        $targetConfigFiles.Add($primaryModConfig)
    } else {
        $candidates = Get-ChildItem -Path $modPath -Recurse -Filter "*Config.cs" | Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' }
        if ($candidates) {
            foreach ($c in $candidates) { $targetConfigFiles.Add($c.FullName) }
        } else {
            $allCs = Get-ChildItem -Path $modPath -Recurse -Filter "*.cs" | Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' }
            foreach ($c in $allCs) { $targetConfigFiles.Add($c.FullName) }
        }
    }

    if ($targetConfigFiles.Count -eq 0) {
        Write-Warning "[$modFolder] No C# configuration source files found. Skipping."
        continue
    }

    # Parse .cfg into structured Map: Section -> Key -> @{ Value; Default; Type }
    $cfgSections = @{}
    $currentSection = ""
    $currentType = ""
    $currentDef = ""
    foreach ($line in (Get-Content $cfgFile.FullName)) {
        $tr = $line.Trim()
        if ($tr -match '^\[(.*)\]$') {
            $currentSection = $matches[1].Trim()
            if (-not $cfgSections.ContainsKey($currentSection)) {
                $cfgSections[$currentSection] = @{}
            }
        }
        elseif ($tr -match '^#\s*Setting type:\s*(.+)$') {
            $currentType = $matches[1].Trim()
        }
        elseif ($tr -match '^#\s*Default value:\s*(.*)$') {
            $currentDef = $matches[1].Trim()
        }
        elseif ($tr -match '^([^#=][^=]*?)\s*=\s*(.*)$') {
            $k = $matches[1].Trim()
            $v = $matches[2].Trim()
            if ($currentSection -ne "") {
                $cfgSections[$currentSection][$k] = @{
                    Value = $v
                    Default = $currentDef
                    Type = $currentType
                }
            }
            $currentDef = ""
            $currentType = ""
        }
    }

    $modDiffCount = 0

    foreach ($filePath in $targetConfigFiles) {
        $csharpCode = [System.IO.File]::ReadAllText($filePath)
        $fileModified = $false

        # Resolve section string constants in file (e.g. const string SectionClubs = "05 - Clubs & Maces";)
        $constants = @{}
        $constMatches = [regex]::Matches($csharpCode, 'const\s+string\s+([A-Za-z0-9_]+)\s*=\s*"([^"]+)"')
        foreach ($cm in $constMatches) {
            $constants[$cm.Groups[1].Value] = $cm.Groups[2].Value
        }

        # Extract all Bind / config.Bind / BindWithMigration calls
        $bindPattern = '(?s)(?:config\.)?Bind(?:WithMigration)?(?:\s*<[^>]+>)?\s*\(\s*(?:config\s*,\s*)?(?:"(?<secLit>[^"]+)"|(?<secId>[A-Za-z0-9_]+))\s*,\s*(?:"(?<oldSec>[^"]+)"\s*,\s*)?"(?<key>[^"]+)"\s*,\s*(?<def>[^,)\r\n]+)'
        $bindMatches = [regex]::Matches($csharpCode, $bindPattern)

        foreach ($bm in $bindMatches) {
            $secLit = $bm.Groups['secLit'].Value
            $secId = $bm.Groups['secId'].Value
            $key = $bm.Groups['key'].Value
            $csDefault = $bm.Groups['def'].Value.Trim()
            $totalSettingsAnalyzed++

            # Skip personal screen position overrides
            if ($excludedScreenLayoutKeys.Contains($key)) {
                continue
            }

            # Resolve section name
            $secName = if ($secLit) { $secLit } elseif ($constants.ContainsKey($secId)) { $constants[$secId] } else { $secId }

            # Look up entry in .cfg: exact section first
            $cfgEntry = $null
            if ($cfgSections.ContainsKey($secName) -and $cfgSections[$secName].ContainsKey($key)) {
                $cfgEntry = $cfgSections[$secName][$key]
            } else {
                # Fallback to normalized section name (e.g. "7 - Trophy Rites (Swamp)" vs "07 - Trophy Rites (Swamp)")
                $cleanSec = $secName -replace '^\d+\s*[-.]\s*', ''
                foreach ($s in $cfgSections.Keys) {
                    $cleanS = $s -replace '^\d+\s*[-.]\s*', ''
                    if ($cleanS -eq $cleanSec -and $cfgSections[$s].ContainsKey($key)) {
                        $cfgEntry = $cfgSections[$s][$key]
                        break
                    }
                }
            }

            if (-not $cfgEntry) {
                continue
            }

            $cfgVal = $cfgEntry.Value
            $cfgType = $cfgEntry.Type

            if (-not $cfgType) {
                if ($csDefault -eq "true" -or $csDefault -eq "false") { $cfgType = "Boolean" }
                elseif ($csDefault.EndsWith("f") -or $csDefault.Contains(".")) { $cfgType = "Single" }
                elseif ($csDefault -match '^\d+$') { $cfgType = "Int32" }
            }

            $isDiff = $false
            $formattedVal = $null

            switch -Regex ($cfgType) {
                '^(Single|float)$' {
                    $parsedFloat = 0.0
                    if ([float]::TryParse($cfgVal, [System.Globalization.NumberStyles]::Float, $invCulture, [ref]$parsedFloat)) {
                        $formattedVal = $parsedFloat.ToString("0.0##############", $invCulture) + "f"
                        $parsedCs = 0.0
                        $cleanCs = $csDefault.TrimEnd('f', 'F')
                        if ([float]::TryParse($cleanCs, [System.Globalization.NumberStyles]::Float, $invCulture, [ref]$parsedCs)) {
                            if ([Math]::Abs($parsedCs - $parsedFloat) -gt 0.0001) {
                                $isDiff = $true
                            }
                        } else {
                            $isDiff = $true
                        }
                    }
                }
                '^(Double|double)$' {
                    $parsedDouble = 0.0
                    if ([double]::TryParse($cfgVal, [System.Globalization.NumberStyles]::Float, $invCulture, [ref]$parsedDouble)) {
                        $formattedVal = $parsedDouble.ToString("0.0##############", $invCulture)
                        $parsedCs = 0.0
                        $cleanCs = $csDefault.TrimEnd('d', 'D')
                        if ([double]::TryParse($cleanCs, [System.Globalization.NumberStyles]::Float, $invCulture, [ref]$parsedCs)) {
                            if ([Math]::Abs($parsedCs - $parsedDouble) -gt 0.0000001) {
                                $isDiff = $true
                            }
                        } else {
                            $isDiff = $true
                        }
                    }
                }
                '^(Int32|int)$' {
                    $parsedInt = 0
                    if ([int]::TryParse($cfgVal, [System.Globalization.NumberStyles]::Integer, $invCulture, [ref]$parsedInt)) {
                        $formattedVal = $parsedInt.ToString($invCulture)
                        $parsedCs = 0
                        if ([int]::TryParse($csDefault, [System.Globalization.NumberStyles]::Integer, $invCulture, [ref]$parsedCs)) {
                            if ($parsedCs -ne $parsedInt) {
                                $isDiff = $true
                            }
                        } else {
                            $isDiff = $true
                        }
                    }
                }
                '^(Boolean|bool)$' {
                    $boolVal = $cfgVal.Trim().ToLowerInvariant() -eq "true"
                    $formattedVal = if ($boolVal) { "true" } else { "false" }
                    if ($csDefault.ToLowerInvariant() -ne $formattedVal) {
                        $isDiff = $true
                    }
                }
                '^(String|string)$' {
                    # If C# default is a named identifier (e.g. DefaultReservoirTable) and cfg value is identical to cfg default, do not replace
                    if ($csDefault -match '^[A-Za-z_][A-Za-z0-9_]*$' -and $cfgVal -eq $cfgEntry.Default) {
                        $isDiff = $false
                    } else {
                        $unquoted = $csDefault.Trim('"')
                        if ($unquoted -ne $cfgVal) {
                            $isDiff = $true
                            $formattedVal = '"' + $cfgVal.Replace('\', '\\').Replace('"', '\"') + '"'
                        }
                    }
                }
                default {
                    # Enums / KeyCodes
                    if ($csDefault -match '\.') {
                        $prefix = $csDefault.Substring(0, $csDefault.LastIndexOf('.'))
                        $oldMember = $csDefault.Substring($csDefault.LastIndexOf('.') + 1)
                        $formattedVal = "$prefix.$cfgVal"
                        if ($oldMember -ne $cfgVal) {
                            $isDiff = $true
                        }
                    } else {
                        $formattedVal = "$cfgType.$cfgVal"
                        if ($csDefault -ne $formattedVal -and $csDefault -ne $cfgVal) {
                            $isDiff = $true
                        }
                    }
                }
            }

            if ($isDiff -and $formattedVal) {
                $totalDiffsDetected++
                $modDiffCount++
                $allDiffReports.Add([PSCustomObject]@{
                    Mod = $modFolder
                    Section = $secName
                    Key = $key
                    OldDefault = $csDefault
                    NewDefault = $formattedVal
                    Type = $cfgType
                    FilePath = $filePath
                })

                Write-Host "  [$modFolder] [$secName] ${key}: $csDefault -> $formattedVal" -ForegroundColor Yellow

                if (-not $DryRun) {
                    # Precise replacement: target the exact defaultValue token immediately after "$key",
                    $escapedKey = [regex]::Escape($key)
                    $targetPattern = "(?s)((?:config\.)?Bind(?:WithMigration)?(?:\s*<[^>]+>)?\s*\([^;]*?(?<!legacyKey\d?\s*:\s*)`"$escapedKey`"\s*,\s*)([^,)\r\n]+)"
                    $csharpCode = [regex]::Replace($csharpCode, $targetPattern, "`${1}$formattedVal", 1)
                    $fileModified = $true
                    $null = $modifiedMods.Add($modFolder)
                }
            }
        }

        if (-not $DryRun -and $fileModified) {
            [System.IO.File]::WriteAllText($filePath, $csharpCode, $utf8NoBom)
        }
    }
}

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " Config Sync Summary" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "Profile Config Path: $ProfileConfigPath" -ForegroundColor Gray
Write-Host "Execution Mode:      $(if ($DryRun) { 'DRY RUN (Preview Only)' } else { 'ACTIVE (Changes Applied)' })" -ForegroundColor $(if ($DryRun) { 'Yellow' } else { 'Green' })
Write-Host "Mods Analyzed:       $totalModsAnalyzed" -ForegroundColor Gray
Write-Host "Settings Analyzed:   $totalSettingsAnalyzed" -ForegroundColor Gray
Write-Host "Diffs Detected:      $totalDiffsDetected" -ForegroundColor $(if ($totalDiffsDetected -gt 0) { 'Yellow' } else { 'Green' })
Write-Host "Mods Updated:        $($modifiedMods.Count)" -ForegroundColor $(if ($modifiedMods.Count -gt 0) { 'Green' } else { 'Gray' })
Write-Host "============================================================" -ForegroundColor Cyan

# 4. Optional Build Trigger
if ($Build -and -not $DryRun -and $modifiedMods.Count -gt 0) {
    Write-Host ""
    Write-Host "Triggering Debug builds on updated mods in dependency order..." -ForegroundColor Cyan
    $orderedMods = @("VikingLib", "VikingAI") + ($modifiedMods | Where-Object { $_ -ne "VikingLib" -and $_ -ne "VikingAI" })
    foreach ($updatedMod in $orderedMods) {
        if (-not $modifiedMods.Contains($updatedMod)) { continue }
        $buildScript = Join-Path $workspaceRoot "$updatedMod\build.ps1"
        if (Test-Path $buildScript) {
            Write-Host "--> Building $updatedMod..." -ForegroundColor Cyan
            Push-Location (Join-Path $workspaceRoot $updatedMod)
            try {
                powershell -ExecutionPolicy Bypass -File .\build.ps1 -Configuration Debug
                if ($LASTEXITCODE -ne 0) {
                    Write-Error "Build failed for $updatedMod with exit code $LASTEXITCODE."
                } else {
                    Write-Host "--> Successfully built $updatedMod." -ForegroundColor Green
                }
            } finally {
                Pop-Location
            }
        } else {
            Write-Warning "No build.ps1 found in $updatedMod. Skipping build."
        }
    }
}
