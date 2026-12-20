<#
.SYNOPSIS
    Headless Blender -> Unity 6000.0.75f1 AssetBundle build runner for Valheim mods.

.DESCRIPTION
    Discovers headless Blender and Unity 6000.0.75f1 CLI binaries, optionally runs a
    Blender Python (`bpy`) script to generate FBX/textures + `build_manifest.json`
    into `AssetPipeline/Staging/<ModName>/`, then runs Unity batchmode to compile
    a Valheim-compatible `.bundle` directly into `<ModName>/assets/`.

.PARAMETER CheckTools
    Checks whether Blender and Unity 6000.0.75f1 are installed and prints install commands if missing.

.PARAMETER ModName
    Target mod directory name under the workspace root (e.g. 'VikingWeapons').

.PARAMETER BlenderScript
    Optional path to a Blender Python script to execute headlessly before Unity compilation.

.PARAMETER StagingDir
    Optional override for the staging folder (defaults to AssetPipeline/Staging/<ModName>).

.EXAMPLE
    .\scripts\build-asset-bundle.ps1 -CheckTools
    .\scripts\build-asset-bundle.ps1 -ModName "MyNewMod" -BlenderScript "AssetPipeline\Blender\templates\example_weapon.py"
#>
[CmdletBinding()]
param (
    [switch]$CheckTools,
    [string]$ModName,
    [string]$BlenderScript,
    [string]$StagingDir
)

$ErrorActionPreference = "Stop"

$workspaceRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$pipelineRoot = Join-Path $workspaceRoot "AssetPipeline"
$unityProjectDir = Join-Path $pipelineRoot "UnityProject"

function Find-BlenderExe {
    if ($env:BLENDER_PATH -and (Test-Path $env:BLENDER_PATH)) { return $env:BLENDER_PATH }
    $cmd = Get-Command "blender" -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $searchRoots = @(
        "$env:ProgramFiles\Blender Foundation",
        "$env:LOCALAPPDATA\Programs\Blender Foundation",
        "${env:ProgramFiles(x86)}\Steam\steamapps\common\Blender"
    )
    foreach ($root in $searchRoots) {
        if (Test-Path $root) {
            $exe = Get-ChildItem -Path $root -Filter "blender.exe" -Recurse -ErrorAction SilentlyContinue |
                Sort-Object FullName -Descending | Select-Object -First 1
            if ($exe) { return $exe.FullName }
        }
    }
    return $null
}

function Find-UnityExe {
    if ($env:UNITY_PATH -and (Test-Path $env:UNITY_PATH)) { return $env:UNITY_PATH }
    $cmd = Get-Command "unity" -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $hubRoots = @(
        "$env:ProgramFiles\Unity\Hub\Editor",
        "$env:LOCALAPPDATA\Programs\Unity\Hub\Editor"
    )
    foreach ($hubRoot in $hubRoots) {
        if (Test-Path $hubRoot) {
            # Prefer exact Valheim version 6000.0.75f1, fallback to any 6000.0.*
            $exact = Join-Path $hubRoot "6000.0.75f1\Editor\Unity.exe"
            if (Test-Path $exact) { return $exact }

            $fallback = Get-ChildItem -Path $hubRoot -Directory -Filter "6000.0.*" -ErrorAction SilentlyContinue |
                Sort-Object Name -Descending |
                ForEach-Object { Join-Path $_.FullName "Editor\Unity.exe" } |
                Where-Object { Test-Path $_ } | Select-Object -First 1
            if ($fallback) { return $fallback }
        }
    }
    return $null
}

$blenderExe = Find-BlenderExe
$unityExe = Find-UnityExe

if ($CheckTools) {
    Write-Host "=== Valheim Headless Asset Pipeline Tool Check ===" -ForegroundColor Cyan
    if ($blenderExe) {
        Write-Host "[OK] Blender: $blenderExe" -ForegroundColor Green
    } else {
        Write-Host "[MISSING] Blender CLI not found." -ForegroundColor Yellow
        Write-Host "  Install via winget: winget install BlenderFoundation.Blender" -ForegroundColor Gray
    }

    if ($unityExe) {
        Write-Host "[OK] Unity Editor: $unityExe" -ForegroundColor Green
    } else {
        Write-Host "[MISSING] Unity 6000.0.75f1 Editor not found." -ForegroundColor Yellow
        Write-Host "  1. Install Unity Hub: winget install Unity.UnityHub" -ForegroundColor Gray
        Write-Host "  2. Install exact Valheim editor via Unity Hub URI:" -ForegroundColor Gray
        Write-Host "     unityhub://6000.0.75f1/26349cd2a5c8" -ForegroundColor White
    }

    $pyCheck = & py -c "import PIL, numpy; print('OK')" 2>$null
    if ($pyCheck -eq "OK") {
        Write-Host "[OK] Python (PIL + numpy) available via 'py'" -ForegroundColor Green
    } else {
        Write-Host "[WARN] Python PIL/numpy not detected via 'py'" -ForegroundColor Yellow
    }

    $aiPy = Join-Path $pipelineRoot ".venv_3d\Scripts\python.exe"
    if (Test-Path $aiPy) {
        $cudaInfo = & $aiPy -c "import torch; print(torch.cuda.get_device_name(0) if torch.cuda.is_available() else 'NO_CUDA')" 2>$null
        if ($cudaInfo -and $cudaInfo -ne "NO_CUDA") {
            Write-Host "[OK] Local AI Image-to-3D GPU ready: $cudaInfo (.venv_3d)" -ForegroundColor Green
        } else {
            Write-Host "[WARN] .venv_3d exists but CUDA GPU not detected" -ForegroundColor Yellow
        }
    } else {
        Write-Host "[INFO] Optional local GPU Image-to-3D (.venv_3d) not configured." -ForegroundColor Gray
    }
    return
}

if ([string]::IsNullOrWhiteSpace($ModName)) {
    throw "Parameter -ModName is required unless -CheckTools is specified."
}

$modDir = Join-Path $workspaceRoot $ModName
if (-not (Test-Path $modDir)) {
    throw "Target mod directory not found: $modDir"
}

if ([string]::IsNullOrWhiteSpace($StagingDir)) {
    $StagingDir = Join-Path $pipelineRoot "Staging\$ModName"
}
New-Item -ItemType Directory -Path $StagingDir -Force | Out-Null

# Step 1: Optional headless Blender pass
if (-not [string]::IsNullOrWhiteSpace($BlenderScript)) {
    if (-not $blenderExe) {
        throw "Blender is not installed. Run '.\scripts\build-asset-bundle.ps1 -CheckTools' for install instructions."
    }
    $resolvedScript = (Resolve-Path $BlenderScript).Path
    Write-Host "[Blender] Running headless script: $resolvedScript" -ForegroundColor Cyan
    & $blenderExe --background --python $resolvedScript -- --mod $ModName --out $StagingDir
    if ($LASTEXITCODE -ne 0) {
        throw "Blender exited with code $LASTEXITCODE"
    }
}

$manifestPath = Join-Path $StagingDir "build_manifest.json"
if (-not (Test-Path $manifestPath)) {
    throw "Missing build_manifest.json in staging directory: $StagingDir"
}

$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$bundleName = $manifest.bundleName.Trim().ToLowerInvariant()
if ([string]::IsNullOrWhiteSpace($bundleName)) {
    throw "build_manifest.json must specify a non-empty 'bundleName'."
}

# Step 2: Headless Unity AssetBundle compilation
if (-not $unityExe) {
    throw "Unity 6000.0.75f1 is not installed. Run '.\scripts\build-asset-bundle.ps1 -CheckTools' for install instructions."
}

$unityStagingRel = "Assets/_Staging/$ModName"
$unityStagingAbs = Join-Path $unityProjectDir "Assets\_Staging\$ModName"
$unityOutputAbs = Join-Path $unityProjectDir "BuildOutput\$ModName"
$logFile = Join-Path $StagingDir "unity_build.log"

if (Test-Path $unityStagingAbs) { Remove-Item -Recurse -Force $unityStagingAbs }
if (Test-Path $unityOutputAbs) { Remove-Item -Recurse -Force $unityOutputAbs }
New-Item -ItemType Directory -Path $unityStagingAbs -Force | Out-Null
New-Item -ItemType Directory -Path $unityOutputAbs -Force | Out-Null

# Copy staging files into Unity project
Copy-Item -Path "$StagingDir\*" -Destination $unityStagingAbs -Recurse -Force

try {
    Write-Host "[Unity] Compiling AssetBundle '$bundleName' via $unityExe..." -ForegroundColor Cyan
    $unityArgs = @(
        "-batchmode",
        "-quit",
        "-nographics",
        "-projectPath", "`"$unityProjectDir`"",
        "-executeMethod", "DigitalVikings.AssetPipeline.AssetBundleBuilder.BuildFromCli",
        "-stagingAssetDir", "`"$unityStagingRel`"",
        "-manifestPath", "`"$unityStagingRel/build_manifest.json`"",
        "-outputDir", "`"$unityOutputAbs`"",
        "-logFile", "`"$logFile`""
    )

    $proc = Start-Process -FilePath $unityExe -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
    if ($proc.ExitCode -ne 0) {
        Write-Host "[Unity] Build failed (exit $($proc.ExitCode)). Tail of $logFile :" -ForegroundColor Red
        if (Test-Path $logFile) { Get-Content $logFile -Tail 40 }
        throw "Unity batchmode build failed."
    }

    $builtBundle = Join-Path $unityOutputAbs $bundleName
    if (-not (Test-Path $builtBundle)) {
        throw "Expected bundle not produced at: $builtBundle"
    }

    $modAssetsDir = Join-Path $modDir "assets"
    New-Item -ItemType Directory -Path $modAssetsDir -Force | Out-Null
    $destBundle = Join-Path $modAssetsDir "$bundleName.bundle"
    Copy-Item -Path $builtBundle -Destination $destBundle -Force

    Write-Host "[SUCCESS] Built and deployed AssetBundle -> $destBundle" -ForegroundColor Green
} finally {
    # Keep Unity project Assets/_Staging clean
    if (Test-Path $unityStagingAbs) { Remove-Item -Recurse -Force $unityStagingAbs }
    $metaFile = "$unityStagingAbs.meta"
    if (Test-Path $metaFile) { Remove-Item -Force $metaFile }
}
