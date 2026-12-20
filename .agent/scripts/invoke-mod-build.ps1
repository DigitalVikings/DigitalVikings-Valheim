[CmdletBinding()]
param (
    [Parameter(Mandatory = $true)]
    [string]$ModDir,
    [string]$Configuration = "Release",
    [switch]$Rebuild,
    [switch]$Package,
    [switch]$SkipAudit,
    [switch]$Clean,
    [switch]$CleanOtherMods,
    [switch]$CleanThisMod,
    [switch]$PurgeConfig
)

$ErrorActionPreference = "Stop"

$ModDir = (Resolve-Path $ModDir).Path
$modName = (Get-Item $ModDir).Name

$csprojFile = Get-ChildItem -Path $ModDir -Filter "*.csproj" | Select-Object -First 1
if ($csprojFile) {
    $modName = $csprojFile.BaseName
}

$modGuid = "com.digitalvikings.$($modName.ToLower())"
$srcDir = Join-Path $ModDir "src"
if (Test-Path $srcDir) {
    $pluginFile = Get-ChildItem -Path $srcDir -Filter "*Plugin*.cs" -Recurse | Select-Object -First 1
    if ($pluginFile) {
        $pluginRaw = Get-Content $pluginFile.FullName -Raw
        if ($pluginRaw -match 'ModGuid\s*=\s*"([^"]+)"') {
            $modGuid = $matches[1]
        }
    }
}

# Resolve active mod manager and profile from root Environment.props (fallback to mod-local)
$modManager = "Gale"
$profile = "VanillaPlus-DEV"
$rootEnvProps = Join-Path $PSScriptRoot "..\..\Environment.props"
$envPropsPath = if (Test-Path $rootEnvProps) { $rootEnvProps } else { Join-Path $ModDir "Environment.props" }
if (Test-Path $envPropsPath) {
    try {
        [xml]$xml = Get-Content $envPropsPath
        if ($xml.Project.PropertyGroup.ModManager) {
            $modManager = $xml.Project.PropertyGroup.ModManager.Trim()
        }
        if ($xml.Project.PropertyGroup.Profile) {
            $profile = $xml.Project.PropertyGroup.Profile.Trim()
        } elseif ($xml.Project.PropertyGroup.R2ModmanProfile) {
            $profile = $xml.Project.PropertyGroup.R2ModmanProfile.Trim()
        }
    } catch { }
}

$profilesRoot = if ($modManager -eq "Gale") {
    "$env:APPDATA\com.kesomannen.gale\valheim\profiles"
} else {
    "$env:APPDATA\r2modmanPlus-local\Valheim\profiles"
}

$pluginsDir = "$profilesRoot\$profile\BepInEx\plugins"
$modsYml = "$profilesRoot\$profile\mods.yml"
$thisDeployDir = Join-Path $pluginsDir $modName
$thisConfigPath = "$profilesRoot\$profile\BepInEx\config\$modGuid.cfg"

# ---------------------------------------------------------
# Action 1: Clean ONLY this mod
# ---------------------------------------------------------
if ($CleanThisMod) {
    Write-Host "Cleaning $modName deployment from profile '$profile'..." -ForegroundColor Cyan

    if (Test-Path $thisDeployDir) {
        Remove-Item -Recurse -Force $thisDeployDir
        Write-Host "[Clean] Removed deployed plugin: $thisDeployDir" -ForegroundColor Yellow
    }

    if ($PurgeConfig -and (Test-Path $thisConfigPath)) {
        Remove-Item -Force $thisConfigPath
        Write-Host "[Clean] Purged mod configuration: $thisConfigPath" -ForegroundColor Yellow
    }

    @("bin", "obj", "dist") | ForEach-Object {
        $p = Join-Path $ModDir $_
        if (Test-Path $p) { Remove-Item -Recurse -Force $p; Write-Host "[Clean] Removed local $_/" -ForegroundColor Gray }
    }

    Write-Host "CleanThisMod completed successfully!" -ForegroundColor Green
    return
}

# ---------------------------------------------------------
# Action 2: Clean other polluting dev mods
# ---------------------------------------------------------
if ($Clean -or $CleanOtherMods) {
    Write-Host "Scanning profile '$profile' for other unmanaged dev mods to purge..." -ForegroundColor Cyan

    $managedNames = @()
    if (Test-Path $modsYml) {
        $managedNames = (Get-Content $modsYml | Select-String 'name:\s+(.+)' | ForEach-Object { $_.Matches.Groups[1].Value.Trim() })
    }

    if (Test-Path $pluginsDir) {
        Get-ChildItem $pluginsDir -Directory | Where-Object {
            $_.Name -notin $managedNames -and $_.Name -ne $modName
        } | ForEach-Object {
            Write-Host "[Clean] Purging polluting dev mod: $($_.Name)" -ForegroundColor Yellow
            Remove-Item -Recurse -Force $_.FullName
        }

        Get-ChildItem -Path $pluginsDir -File -Filter "*.dll" | ForEach-Object {
            Write-Host "[Clean] Purging stray root DLL: $($_.Name)" -ForegroundColor Yellow
            Remove-Item -Force $_.FullName
        }
    }

    @("bin", "obj", "dist") | ForEach-Object {
        $localPath = Join-Path $ModDir $_
        if (Test-Path $localPath) {
            Remove-Item -Recurse -Force $localPath
            Write-Host "[Clean] Removed local folder: $_/" -ForegroundColor Gray
        }
    }

    Write-Host "Clean completed! All 3rd-party dependencies preserved intact." -ForegroundColor Green
    return
}

# ---------------------------------------------------------
# Action 3: Build, Audit, Changelog & Package
# ---------------------------------------------------------
$userDotNet = "$env:LocalAppData\Microsoft\dotnet"
if (Test-Path "$userDotNet\dotnet.exe") {
    $env:DOTNET_ROOT = $userDotNet
    $dotnetExe = "$userDotNet\dotnet.exe"
    $env:Path = "$userDotNet;$env:Path"
} else {
    $dotnetExe = "dotnet"
}

Push-Location $ModDir
try {
    # Synchronize version across manifest.json (Single Source of Truth), .csproj, and *Plugin*.cs
    $manifest = $null
    $manifestPath = Join-Path $ModDir "manifest.json"
    if (Test-Path $manifestPath) {
        $manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
        $syncVersion = $manifest.version_number
        $csprojPath = Join-Path $ModDir "$modName.csproj"
        if (Test-Path $csprojPath) {
            $csprojRaw = Get-Content $csprojPath -Raw
            $csprojUpdated = $csprojRaw -replace '<Version>[^<]+</Version>', "<Version>$syncVersion</Version>"
            if ($csprojRaw -ne $csprojUpdated) {
                Set-Content -Path $csprojPath -Value $csprojUpdated -NoNewline -Encoding UTF8
                Write-Host "[VersionSync] Updated $modName.csproj -> v$syncVersion" -ForegroundColor Cyan
            }
        }

        if ($pluginFile) {
            $pluginRaw = Get-Content $pluginFile.FullName -Raw
            $pluginUpdated = $pluginRaw -replace 'ModVersion\s*=\s*"[^"]+"', "ModVersion = `"$syncVersion`""
            if ($pluginRaw -ne $pluginUpdated) {
                Set-Content -Path $pluginFile.FullName -Value $pluginUpdated -NoNewline -Encoding UTF8
                Write-Host "[VersionSync] Updated $($pluginFile.Name) -> v$syncVersion" -ForegroundColor Cyan
            }
        }

        # Pin-drift check: warn if manifest.json dependency pin for VikingLib/VikingAI lags local version_number
        if (Test-Path $csprojPath) {
            $csprojCheckRaw = Get-Content $csprojPath -Raw
            $projRefMatches = [regex]::Matches($csprojCheckRaw, '<ProjectReference\s+[^>]*Include\s*=\s*"([^"]+)"')
            foreach ($m in $projRefMatches) {
                $refPath = $m.Groups[1].Value
                $refFileName = [System.IO.Path]::GetFileNameWithoutExtension($refPath)
                if ($refFileName -in @("VikingLib", "VikingAI", "VikingHomage")) {
                    $refDir = Split-Path -Parent (Join-Path $ModDir $refPath)
                    $refManifestPath = Join-Path $refDir "manifest.json"
                    if (Test-Path $refManifestPath) {
                        $refManifest = Get-Content $refManifestPath -Raw | ConvertFrom-Json
                        $currentDepVer = $refManifest.version_number
                        $deps = @($manifest.dependencies)
                        $pinPattern = "^DigitalVikings-$([regex]::Escape($refFileName))-(.+)$"
                        $matchedPin = $deps | Where-Object { $_ -match $pinPattern } | Select-Object -First 1
                        if ($matchedPin) {
                            $pinnedVer = ([regex]::Match($matchedPin, $pinPattern)).Groups[1].Value
                            if ($pinnedVer -ne $currentDepVer) {
                                Write-Warning "[PinDrift] $modName/manifest.json pins '$matchedPin', but local $refFileName/manifest.json is v$currentDepVer."
                            }
                        } else {
                            Write-Warning "[PinDrift] $modName.csproj references $refFileName, but $modName/manifest.json has no 'DigitalVikings-$refFileName-$currentDepVer' dependency entry."
                        }
                    }
                }
            }
        }
    }

    Write-Host "Building $modName [$Configuration]..." -ForegroundColor Cyan

    $buildArgs = @("build", (Join-Path $ModDir "$modName.csproj"), "-c", $Configuration)
    if ($Rebuild) {
        $buildArgs += "--no-incremental"
    }

    & $dotnetExe @buildArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE"
    }

    Write-Host "Build and deployment completed successfully!" -ForegroundColor Green

    $builtDll = Join-Path $ModDir "bin\$Configuration\netstandard2.1\$modName.dll"
    if (-not (Test-Path $builtDll)) {
        $dllMatch = Get-ChildItem -Path (Join-Path $ModDir "bin\$Configuration\netstandard2.1") -Filter "*.dll" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($dllMatch) {
            $builtDll = $dllMatch.FullName
        }
    }

    if (-not $SkipAudit) {
        $auditScript = Join-Path $PSScriptRoot "..\plugins\valheim-modding\scripts\inspect-assembly.ps1"
        if ((Test-Path $auditScript) -and (Test-Path $builtDll)) {
            & powershell -NoProfile -ExecutionPolicy Bypass -File $auditScript -AuditMod $builtDll -Quiet
            if ($LASTEXITCODE -ne 0) {
                throw "Static bytecode audit (-AuditMod) failed for $modName.dll"
            }
        }
    }

    # Compose CHANGELOG.md from changelogs/v*.md if present
    $changelogsDir = Join-Path $ModDir "changelogs"
    $changelogPath = Join-Path $ModDir "CHANGELOG.md"
    if (Test-Path $changelogsDir) {
        $modDisplayName = if ($manifest -and $manifest.name) { $manifest.name } else { $modName }
        $logHeader = "# Changelog`n`nAll notable changes to **$modDisplayName** will be documented in this file.`n"
        $versionFiles = @(Get-ChildItem -Path $changelogsDir -Filter "v*.md" | ForEach-Object {
            if ($_.BaseName -match '^v?(\d+\.\d+\.\d+.*)$') {
                [PSCustomObject]@{
                    File    = $_
                    Version = [version]($matches[1].Split('-')[0])
                    Raw     = Get-Content $_.FullName -Raw
                }
            }
        } | Sort-Object -Property Version -Descending)
        if ($versionFiles.Count -gt 0) {
            $composed = $logHeader + "`n" + (($versionFiles | ForEach-Object { $_.Raw.Trim() }) -join "`n`n") + "`n"
            $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
            [System.IO.File]::WriteAllText($changelogPath, $composed, $utf8NoBom)
            Write-Host "[Changelog] Composed root CHANGELOG.md from $($versionFiles.Count) version fragment(s)." -ForegroundColor Cyan
        }
    }

    if ($Package) {
        Write-Host "Packaging Thunderstore release zip..." -ForegroundColor Cyan

        $iconPath = Join-Path $ModDir "icon.png"
        $readmePath = Join-Path $ModDir "README.md"

        if (-not (Test-Path $manifestPath)) { throw "Missing manifest.json" }
        if (-not (Test-Path $iconPath)) { throw "Missing icon.png" }
        if (-not (Test-Path $readmePath)) { throw "Missing README.md" }
        if (-not (Test-Path $changelogPath)) { throw "Missing CHANGELOG.md" }

        $version = $manifest.version_number
        $pkgName = if ($manifest.name) { $manifest.name } else { $modName }

        $changelogRaw = Get-Content $changelogPath -Raw
        if ($changelogRaw -notmatch "##\s*\[$([regex]::Escape($version))\]") {
            throw "CHANGELOG.md is missing an entry header for version [$version] (expected '## [$version] - YYYY-MM-DD')"
        }

        if (-not (Test-Path $builtDll)) {
            throw "Missing compiled assembly in bin\$Configuration\netstandard2.1\"
        }
        $targetPdb = [System.IO.Path]::ChangeExtension($builtDll, ".pdb")

        $distDir = Join-Path $ModDir "dist"
        if (-not (Test-Path $distDir)) {
            New-Item -ItemType Directory -Path $distDir | Out-Null
        }

        $stagingDir = Join-Path $distDir "staging"
        if (Test-Path $stagingDir) {
            Remove-Item -Recurse -Force $stagingDir
        }
        New-Item -ItemType Directory -Path $stagingDir | Out-Null

        Copy-Item $manifestPath -Destination $stagingDir
        Copy-Item $iconPath -Destination $stagingDir
        Copy-Item $readmePath -Destination $stagingDir
        Copy-Item $changelogPath -Destination $stagingDir
        Copy-Item $builtDll -Destination $stagingDir
        if (Test-Path $targetPdb) {
            Copy-Item $targetPdb -Destination $stagingDir
        }

        Get-ChildItem -Path $ModDir -File -Filter "*.png" | Where-Object { $_.Name -ne "icon.png" -and $_.Name -ne "icon_raw.png" } | ForEach-Object {
            Copy-Item $_.FullName -Destination $stagingDir
        }

        $assetsSrc = Join-Path $ModDir "assets"
        if (Test-Path $assetsSrc) {
            Copy-Item -Recurse -Force $assetsSrc -Destination (Join-Path $stagingDir "assets")
        }

        $zipFileName = "$pkgName-$version.zip"
        $zipPath = Join-Path $distDir $zipFileName
        if (Test-Path $zipPath) {
            Remove-Item -Force $zipPath
        }

        Compress-Archive -Path "$stagingDir\*" -DestinationPath $zipPath -Force
        Remove-Item -Recurse -Force $stagingDir

        Write-Host "[Package] Created release zip: $zipPath" -ForegroundColor Green
    }
} finally {
    Pop-Location
}
