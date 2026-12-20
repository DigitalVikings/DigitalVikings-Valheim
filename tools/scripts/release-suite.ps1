<#
.SYNOPSIS
    Automated multi-mod release orchestrator for the DigitalVikings Valheim mod suite.

.DESCRIPTION
    Orchestrates the end-to-end release lifecycle across DigitalVikings mods:
    1. Dependency-ordered discovery and targeting
    2. Pre-flight verification (manifest version, changelogs/v<X.Y.Z>.md fragment existence)
    3. Compilation, packaging, and static engine auditing (Release rebuild + package)
    4. Git staging, author-locked committing, tagging, and pushing to GitHub remote
    5. Thunderstore package uploading in dependency order via tcli

.PARAMETER Mods
    Explicit list of mod names to release (e.g. -Mods VikingClimate, VikingWeapons).
    If omitted and -All is not set, automatically discovers modified mods via git status.

.PARAMETER All
    Releases all 11 mods in canonical dependency order.

.PARAMETER DryRun
    Simulates the release pipeline: validates metadata, changelogs, git statuses,
    and displays the execution plan without modifying files, building, or publishing.

.PARAMETER SkipAudit
    Skips the post-build static Harmony & engine audit (inspect-assembly.ps1 -AuditMod).

.PARAMETER SkipGit
    Skips git staging, committing, tagging, and remote push.

.PARAMETER SkipPublish
    Skips publishing packages to Thunderstore.

.PARAMETER CommitMessage
    Custom git commit message. If omitted, defaults to "Release <ModName> v<Version>".

.EXAMPLE
    .\release-suite.ps1 -DryRun
    .\release-suite.ps1 -Mods VikingClimate -DryRun
    .\release-suite.ps1 -Mods VikingLib, VikingWeapons
    .\release-suite.ps1 -All
#>

[CmdletBinding()]
param(
    [string[]]$Mods,
    [switch]$All,
    [switch]$DryRun,
    [switch]$SkipAudit,
    [switch]$SkipGit,
    [switch]$SkipPublish,
    [string]$CommitMessage
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$workspaceRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$suiteJsonPath = Join-Path $workspaceRoot "suite.json"
$suite = Get-Content $suiteJsonPath -Raw | ConvertFrom-Json
$canonicalOrder = @($suite.mods | ForEach-Object { [string]$_.name })
$modsRoot = Join-Path $workspaceRoot "mods"

$publishScript = Join-Path $PSScriptRoot "publish_to_thunderstore.ps1"

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " DigitalVikings Release Suite Orchestrator" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan
if ($DryRun) {
    Write-Host "MODE: DRY RUN (No changes, builds, commits, or uploads)" -ForegroundColor Yellow
} else {
    Write-Host "MODE: LIVE RELEASE" -ForegroundColor Green
}
Write-Host ""

# -------------------------------------------------------------------------
# Step 1: Target Resolution
# -------------------------------------------------------------------------
$selectedMods = @()

if ($Mods -and $Mods.Count -gt 0) {
    # Validate explicitly requested mods against canonical registry
    foreach ($m in $Mods) {
        if ($m -notin $canonicalOrder) {
            Write-Error "Unknown mod '$m'. Valid options are: $($canonicalOrder -join ', ')"
            exit 1
        }
    }
    # Preserve canonical dependency ordering among selected mods
    $selectedMods = @($canonicalOrder | Where-Object { $_ -in $Mods })
} elseif ($All) {
    $selectedMods = @($canonicalOrder)
} else {
    Write-Host "[Discovery] Auto-discovering mods with uncommitted or pending release changes..." -ForegroundColor Cyan
    foreach ($modName in $canonicalOrder) {
        $modDir = Join-Path $modsRoot $modName
        if (-not (Test-Path $modDir)) { continue }

        $hasChanges = $false
        $lastTag = (git -C $workspaceRoot tag -l "$modName/v*" --sort=-v:refname 2>$null | Select-Object -First 1)
        if ($lastTag) {
            $diff = git -C $workspaceRoot diff --name-only "$lastTag..HEAD" -- "mods/$modName" 2>$null
            if ($diff) { $hasChanges = $true }
        }
        $dirty = git -C $workspaceRoot status --porcelain -- "mods/$modName" 2>$null
        if ($dirty) { $hasChanges = $true }

        if ($hasChanges) {
            $selectedMods += $modName
        }
    }

    if ($selectedMods.Count -eq 0) {
        Write-Host "[Discovery] No modified or pending mods detected across git repositories." -ForegroundColor Yellow
        Write-Host "Use -Mods <names> or -All to target specific mods for release." -ForegroundColor Gray
        exit 0
    }
}

Write-Host "Targeted Mods ($($selectedMods.Count)): $($selectedMods -join ', ')" -ForegroundColor Cyan
Write-Host ""

# -------------------------------------------------------------------------
# Step 2: Pre-Flight Verification (Versions & Changelog Fragments)
# -------------------------------------------------------------------------
Write-Host "=== Step 2: Pre-Flight Verification ===" -ForegroundColor Cyan
$preFlightErrors = @()
$modPlan = @()

foreach ($modName in $selectedMods) {
    $modDir = Join-Path $modsRoot $modName
    $manifestPath = Join-Path $modDir "manifest.json"
    $buildScriptPath = Join-Path $modDir "build.ps1"

    if (-not (Test-Path $modDir)) {
        $preFlightErrors += "[$modName] Mod directory not found: $modDir"
        continue
    }
    if (-not (Test-Path $manifestPath)) {
        $preFlightErrors += "[$modName] manifest.json not found"
        continue
    }
    if (-not (Test-Path $buildScriptPath)) {
        $preFlightErrors += "[$modName] build.ps1 not found"
        continue
    }

    $manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
    $version = $manifest.version_number
    if ([string]::IsNullOrWhiteSpace($version)) {
        $preFlightErrors += "[$modName] version_number is missing or empty in manifest.json"
        continue
    }

    # Verify changelog fragment existence: changelogs/v<X.Y.Z>.md
    $changelogFragment = Join-Path $modDir "changelogs\v$version.md"
    if (-not (Test-Path $changelogFragment)) {
        $preFlightErrors += "[$modName] Missing required changelog fragment: changelogs\v$version.md. Create this fragment before releasing!"
    }

    # Inspect C# csproj version for synchronization visibility
    $csprojPath = Join-Path $modDir "$modName.csproj"
    $csprojVersion = "N/A"
    if (Test-Path $csprojPath) {
        try {
            [xml]$csprojXml = Get-Content $csprojPath
            $csprojVersion = ($csprojXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1)
        } catch { }
    }

    # Inspect Plugin.cs for ModVersion constant
    $pluginCs = Get-ChildItem -Path (Join-Path $modDir "src") -Filter "*Plugin*.cs" -Recurse 2>$null | Select-Object -First 1
    $pluginVersion = "N/A"
    if ($pluginCs -and (Test-Path $pluginCs.FullName)) {
        $content = Get-Content $pluginCs.FullName -Raw
        if ($content -match 'ModVersion\s*=\s*"([^"]+)"') {
            $pluginVersion = $matches[1]
        }
    }

    $modPlan += [PSCustomObject]@{
        Name              = $modName
        Version           = $version
        Dir               = $modDir
        ManifestPath      = $manifestPath
        BuildScript       = $buildScriptPath
        ChangelogFragment = $changelogFragment
        CsprojVersion     = $csprojVersion
        PluginVersion     = $pluginVersion
        HasChangelog      = (Test-Path $changelogFragment)
    }

    $syncStatus = if ($version -eq $csprojVersion -and $version -eq $pluginVersion) { "[In Sync]" } else { "[Will Sync on Build]" }
    Write-Host ("  [PreFlight] {0,-16} v{1,-8} {2,-20} Changelog: {3}" -f $modName, $version, $syncStatus, $(if (Test-Path $changelogFragment) { "OK" } else { "MISSING" })) -ForegroundColor $(if (Test-Path $changelogFragment) { "Green" } else { "Red" })
}

if ($preFlightErrors.Count -gt 0) {
    Write-Host ""
    Write-Host "Pre-Flight Verification FAILED with $($preFlightErrors.Count) error(s):" -ForegroundColor Red
    foreach ($err in $preFlightErrors) {
        Write-Host "  ✖ $err" -ForegroundColor Red
    }
    exit 1
}

Write-Host "  Pre-flight checks passed for all $($modPlan.Count) mod(s)!" -ForegroundColor Green
Write-Host ""

if ($DryRun) {
    Write-Host "=== Dry Run Plan ===" -ForegroundColor Yellow
    foreach ($item in $modPlan) {
        Write-Host ("`nMod: {0} (v{1})" -f $item.Name, $item.Version) -ForegroundColor Cyan
        $skipAuditFlag = if ($SkipAudit) { " -SkipAudit" } else { "" }
        Write-Host "  1. Build, Audit & Package: powershell -ExecutionPolicy Bypass -File .\mods\$($item.Name)\build.ps1 -Configuration Release -Rebuild -Package$skipAuditFlag" -ForegroundColor Gray
        if (-not $SkipGit) {
            Write-Host "  3. Git Commit:      git commit -m `"Release $($item.Name) v$($item.Version)`"" -ForegroundColor Gray
            Write-Host "  4. Git Tag & Push:  git tag -a `"$($item.Name)/v$($item.Version)`" ; git push origin main --tags" -ForegroundColor Gray
        } else {
            Write-Host "  3. Git Operations:  [SKIPPED via -SkipGit]" -ForegroundColor DarkGray
        }
    }
    if (-not $SkipPublish) {
        Write-Host "`nThunderstore Upload Plan:" -ForegroundColor Cyan
        Write-Host "  Publish Script: powershell -ExecutionPolicy Bypass -File `"$publishScript`" -Mods $($selectedMods -join ', ') -DryRun" -ForegroundColor Gray
    } else {
        Write-Host "`nThunderstore Upload: [SKIPPED via -SkipPublish]" -ForegroundColor DarkGray
    }
    Write-Host "`n[DryRun] Simulation completed successfully. Zero changes committed or uploaded." -ForegroundColor Yellow
    exit 0
}

# -------------------------------------------------------------------------
# Step 3: Compilation, Packaging & Static Audit
# -------------------------------------------------------------------------
Write-Host "=== Step 3: Compilation, Packaging & Static Audit ===" -ForegroundColor Cyan

foreach ($item in $modPlan) {
    $modName = $item.Name
    $version = $item.Version
    Write-Host "`n--- Building & Packaging $modName v$version ---" -ForegroundColor Cyan

    # Execute mod's build script with Release, Rebuild, and Package flags (includes static audit unless -SkipAudit)
    Push-Location $item.Dir
    try {
        $buildParams = @("-ExecutionPolicy", "Bypass", "-File", $item.BuildScript, "-Configuration", "Release", "-Rebuild", "-Package")
        if ($SkipAudit) {
            $buildParams += "-SkipAudit"
        }
        & powershell @buildParams
        if ($LASTEXITCODE -ne 0) {
            throw "Build, audit, or packaging failed for $modName (exit code: $LASTEXITCODE)"
        }
    } finally {
        Pop-Location
    }

    # Verify release package zip was created
    $expectedZip = Join-Path $item.Dir "dist\$modName-$version.zip"
    if (-not (Test-Path $expectedZip)) {
        throw "Expected release zip not found at: $expectedZip"
    }
    $zipInfo = Get-Item $expectedZip
    Write-Host ("  [Package OK] {0} ({1:N0} bytes)" -f (Split-Path $expectedZip -Leaf), $zipInfo.Length) -ForegroundColor Green
}

Write-Host "`nAll $($modPlan.Count) mod(s) built, packaged, and verified successfully!" -ForegroundColor Green
Write-Host ""

# -------------------------------------------------------------------------
# Step 4: Git Staging, Commit, Tagging & Push
# -------------------------------------------------------------------------
if (-not $SkipGit) {
    Write-Host "=== Step 4: Git Commit, Tagging & Remote Push (Monorepo) ===" -ForegroundColor Cyan

    # Ensure author config is locked to DigitalVikings
    git config --global user.name "DigitalVikings"
    git config --global user.email "DigitalVikings@users.noreply.github.com"
    git config --global core.autocrlf true

    if (-not (Test-Path (Join-Path $workspaceRoot ".git"))) {
        Write-Warning "Monorepo root is not a git repository; skipping git operations."
    } else {
        git -C $workspaceRoot add -A
        $status = git -C $workspaceRoot status --porcelain
        if ($status) {
            $summary = ($modPlan | ForEach-Object { "$($_.Name) v$($_.Version)" }) -join ", "
            $msg = if ($CommitMessage) { $CommitMessage } else { "Release: $summary" }
            git -C $workspaceRoot commit -m "$msg"
            Write-Host "  [Git Commit] '$msg'" -ForegroundColor Green
        } else {
            Write-Host "  [Git Commit] Working tree clean, no new changes to commit" -ForegroundColor Yellow
        }

        foreach ($item in $modPlan) {
            $tagName = "$($item.Name)/v$($item.Version)"
            git -C $workspaceRoot tag -a $tagName -m "Release $($item.Name) v$($item.Version)" -f
            Write-Host "  [Git Tag] Created tag $tagName" -ForegroundColor Green
        }

        $currentBranch = (git -C $workspaceRoot branch --show-current)
        if ([string]::IsNullOrWhiteSpace($currentBranch)) { $currentBranch = "main" }
        Write-Host "  Pushing to GitHub (origin/$currentBranch --tags)..." -ForegroundColor Cyan
        git -C $workspaceRoot push origin $currentBranch --tags
        if ($LASTEXITCODE -ne 0) {
            throw "Failed pushing monorepo git changes"
        }
        Write-Host "  [Git Push OK] Monorepo pushed to GitHub successfully" -ForegroundColor Green
    }
    Write-Host ""
} else {
    Write-Host "=== Step 4: Git Operations Skipped (-SkipGit) ===" -ForegroundColor Yellow
    Write-Host ""
}

# -------------------------------------------------------------------------
# Step 5: Thunderstore Publication
# -------------------------------------------------------------------------
if (-not $SkipPublish) {
    Write-Host "=== Step 5: Thunderstore Publishing ===" -ForegroundColor Cyan

    if (-not (Test-Path $publishScript)) {
        throw "Publish script not found at: $publishScript"
    }

    $publishModNames = @($modPlan | ForEach-Object { $_.Name })
    Write-Host "Invoking Thunderstore publisher for: $($publishModNames -join ', ')..." -ForegroundColor Cyan

    & powershell -ExecutionPolicy Bypass -File $publishScript -Mods $publishModNames
    if ($LASTEXITCODE -ne 0) {
        throw "Thunderstore publication failed (exit code: $LASTEXITCODE)"
    }
    Write-Host ""
} else {
    Write-Host "=== Step 5: Thunderstore Publishing Skipped (-SkipPublish) ===" -ForegroundColor Yellow
    Write-Host ""
}

Write-Host "============================================================" -ForegroundColor Green
Write-Host " Release Suite Completed Successfully for $($modPlan.Count) Mod(s)!" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
