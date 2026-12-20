<#
.SYNOPSIS
    End-to-end smoke test for the Valheim Headless Asset & Animation Pipeline.

.DESCRIPTION
    Verifies:
      1. Headless Blender (`example_weapon.py`, `example_emote.py`, `example_piece.py`)
         generates valid FBX, build_manifest.json, and 4-view preview PNGs.
      2. `scaffold-mod.ps1 -WithAnimations` generates a clean C# mod project that
         compiles with 0 warnings/errors and passes `inspect-assembly.ps1 -AuditMod`.
      3. If Unity 6000.0.75f1 is installed (and licensed), compiles a real AssetBundle
         via `build-asset-bundle.ps1` and audits it with `inspect-assets.ps1 -AuditBundle`.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$workspaceRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$tmpRoot = Join-Path $env:TEMP "DV_AssetPipelineSmokeTest"
if (Test-Path $tmpRoot) { Remove-Item -Recurse -Force $tmpRoot }
New-Item -ItemType Directory -Path $tmpRoot -Force | Out-Null

function Find-BlenderExe {
    if ($env:BLENDER_PATH -and (Test-Path $env:BLENDER_PATH)) { return $env:BLENDER_PATH }
    $cmd = Get-Command "blender" -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    foreach ($root in @("$env:ProgramFiles\Blender Foundation", "$env:LOCALAPPDATA\Programs\Blender Foundation")) {
        if (Test-Path $root) {
            $exe = Get-ChildItem -Path $root -Filter "blender.exe" -Recurse -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
            if ($exe) { return $exe.FullName }
        }
    }
    return $null
}

function Find-UnityExe {
    if ($env:UNITY_PATH -and (Test-Path $env:UNITY_PATH)) { return $env:UNITY_PATH }
    foreach ($hubRoot in @("$env:ProgramFiles\Unity\Hub\Editor", "$env:LOCALAPPDATA\Programs\Unity\Hub\Editor")) {
        $exact = Join-Path $hubRoot "6000.0.75f1\Editor\Unity.exe"
        if (Test-Path $exact) { return $exact }
    }
    return $null
}

try {
    Write-Host "=== 1. Blender Headless Authoring & PBR Texture Smoke Test ===" -ForegroundColor Cyan
    $blenderExe = Find-BlenderExe
    if (-not $blenderExe) { throw "Blender not found." }

    $stagingDir = Join-Path $tmpRoot "Staging"
    New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

    $texScript = Join-Path $workspaceRoot "AssetPipeline\Blender\valheim_textures.py"
    Write-Host "  Running valheim_textures.py..." -ForegroundColor Gray
    py $texScript --out $stagingDir --prefix "smoketest" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_textures.py failed" }
    foreach ($t in @("smoketest_albedo.png", "smoketest_normal.png", "smoketest_metallic.png", "smoketest_roughness.png", "smoketest_metallic_smoothness.png", "smoketest_emission.png")) {
        $tp = Join-Path $stagingDir $t
        if (-not (Test-Path $tp)) { throw "Missing generated texture map: $tp" }
        Write-Host "  [OK] $t ($((Get-Item $tp).Length) bytes)" -ForegroundColor Green
    }

    foreach ($tpl in @("example_weapon.py", "example_emote.py", "example_piece.py")) {
        $scriptPath = Join-Path $workspaceRoot "AssetPipeline\Blender\templates\$tpl"
        Write-Host "  Running $tpl..." -ForegroundColor Gray
        & $blenderExe --background --python-exit-code 1 --python $scriptPath -- --mod "SmokeTestMod" --out $stagingDir | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Blender template failed: $tpl" }
    }

    $vfxScript = Join-Path $workspaceRoot "AssetPipeline\Blender\valheim_vfx.py"
    $vfxSpriteOnlyDir = Join-Path $tmpRoot "VfxSpritesOnly"
    Write-Host "  Running valheim_vfx.py (--sprites-only via py)..." -ForegroundColor Gray
    py $vfxScript --sprites-only --out $vfxSpriteOnlyDir | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_vfx.py --sprites-only failed" }
    foreach ($sp in @("vfx_glow_soft.png", "vfx_spark_streak.png", "vfx_smoke_puff.png", "vfx_rune_ring.png")) {
        $spPath = Join-Path $vfxSpriteOnlyDir $sp
        if (-not (Test-Path $spPath)) { throw "Missing --sprites-only VFX sprite: $spPath" }
    }

    Write-Host "  Running valheim_vfx.py (Blender meshes + EEVEE preview + manifest merge)..." -ForegroundColor Gray
    & $blenderExe --background --python-exit-code 1 --python $vfxScript -- --out $stagingDir --prefix "FrostRune" --mod "SmokeTestMod" --merge-manifest | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_vfx.py Blender pass failed" }

    foreach ($vfxOut in @(
        "vfx_glow_soft.png", "vfx_spark_streak.png", "vfx_smoke_puff.png", "vfx_rune_ring.png",
        "ShockwaveRing.fbx", "ShockwaveRing.obj", "SlashArc.fbx", "SlashArc.obj",
        "FrostRune_vfx_preview.png"
    )) {
        $vp = Join-Path $stagingDir $vfxOut
        if (-not (Test-Path $vp)) { throw "Missing expected VFX pipeline output: $vp" }
        Write-Host "  [OK] $vfxOut ($((Get-Item $vp).Length) bytes)" -ForegroundColor Green
    }

    $biomeScript = Join-Path $workspaceRoot "AssetPipeline\Blender\valheim_biome_art.py"
    $biomeTexOnlyDir = Join-Path $tmpRoot "BiomeTerrainOnly"
    Write-Host "  Running valheim_biome_art.py (--terrain-only via py)..." -ForegroundColor Gray
    py $biomeScript --terrain-only --biome savannah --out $biomeTexOnlyDir | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_biome_art.py --terrain-only failed" }
    foreach ($bt in @(
        "Savannah_terrain_albedo.png", "Savannah_terrain_normal.png",
        "Savannah_terrain_metallic_smoothness.png", "Savannah_terrain_tiled_proof.png"
    )) {
        $btPath = Join-Path $biomeTexOnlyDir $bt
        if (-not (Test-Path $btPath)) { throw "Missing --terrain-only biome texture: $btPath" }
    }

    Write-Host "  Running valheim_biome_art.py (Blender trees/clutter + EEVEE biome preview)..." -ForegroundColor Gray
    & $blenderExe --background --python-exit-code 1 --python $biomeScript -- --biome savannah --out $stagingDir --name "Savannah" --mod "SmokeTestMod" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_biome_art.py Blender pass failed" }

    foreach ($bOut in @(
        "SavannahTree.fbx", "SavannahTree_Log.fbx", "SavannahTree_Stub.fbx",
        "Savannah_GrassClutter.fbx", "Savannah_biome_preview.png"
    )) {
        $bp = Join-Path $stagingDir $bOut
        if (-not (Test-Path $bp)) { throw "Missing expected Biome pipeline output: $bp" }
        Write-Host "  [OK] $bOut ($((Get-Item $bp).Length) bytes)" -ForegroundColor Green
    }

    Write-Host "  Running 360-degree adapter, PBR bake, armor rig, piece LODs, and Mixamo retarget checks..." -ForegroundColor Gray
    $advDir = Join-Path $tmpRoot "AdvancedStaging"
    $advScript = Join-Path $workspaceRoot "AssetPipeline\Blender\templates\verify_advanced_assets.py"
    $adapterScript = Join-Path $workspaceRoot "AssetPipeline\Blender\valheim_adapter.py"
    $retargetScript = Join-Path $workspaceRoot "AssetPipeline\Blender\valheim_retarget.py"

    & $blenderExe --background --python-exit-code 1 --python $advScript -- --mode make-fixtures --dir $advDir | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Failed generating advanced Blender test fixtures" }

    & $blenderExe --background --python-exit-code 1 --python $adapterScript -- `
        --input (Join-Path $advDir "raw_shield.obj") --out $advDir --name "SmartShield" --mod "SmokeTestMod" `
        --kind shield --target-tris 900 --material-preset dark_steel --bake-pbr --bake-size 256 --tile-size 256 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_adapter.py shield+bake failed" }

    & $blenderExe --background --python-exit-code 1 --python $adapterScript -- `
        --input (Join-Path $advDir "raw_armor.obj") --out $advDir --name "IronCuirass" --mod "SmokeTestMod" `
        --kind armor --armor-slot chest --rig-armor --target-tris 900 --material-preset forged_iron --tile-size 256 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_adapter.py armor rig failed" }

    & $blenderExe --background --python-exit-code 1 --python $adapterScript -- `
        --input (Join-Path $advDir "raw_shield.obj") --out $advDir --name "WardPlinth" --mod "SmokeTestMod" `
        --kind piece --snappoints --piece-lods --target-tris 900 --material-preset carved_stone --tile-size 256 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_adapter.py piece LOD/snappoint failed" }

    & $blenderExe --background --python-exit-code 1 --python $adapterScript -- `
        --input (Join-Path $advDir "raw_wolf.obj") --out $advDir --name "DirePup" --mod "SmokeTestMod" `
        --kind creature --rig-creature --target-tris 900 --material-preset leather --tile-size 256 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_adapter.py creature auto-rig failed" }

    & $blenderExe --background --python-exit-code 1 --python $retargetScript -- `
        --input (Join-Path $advDir "mixamo_swing.fbx") --out $advDir --clip-name "Anim_RetargetedSwing" --mod "SmokeTestMod" --upper-body | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "valheim_retarget.py failed" }

    & $blenderExe --background --python-exit-code 1 --python $advScript -- --mode verify-outputs --dir $advDir | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Advanced output verification failed" }

    foreach ($advOut in @(
        "SmartShield.fbx", "SmartShield_albedo.png", "SmartShield_normal.png", "SmartShield_metallic_smoothness.png", "SmartShield_preview.png", "SmartShield_icon.png",
        "IronCuirass.fbx", "IronCuirass_icon.png", "WardPlinth.fbx", "WardPlinth_Worn.fbx", "WardPlinth_Broken.fbx", "WardPlinth_icon.png",
        "DirePup.fbx", "DirePup_poses.png", "DirePup_icon.png",
        "Anim_RetargetedSwing.fbx", "Anim_RetargetedSwing.valheim_anim.json"
    )) {
        $ap = Join-Path $advDir $advOut
        if (-not (Test-Path $ap)) { throw "Missing advanced pipeline output: $ap" }
        Write-Host "  [OK] $advOut ($((Get-Item $ap).Length) bytes)" -ForegroundColor Green
    }

    foreach ($expected in @(
        "VikingRuneAxe.fbx", "VikingRuneAxe.obj", "VikingRuneAxe_preview.png",
        "Anim_VikingSalute.fbx", "Anim_VikingSalute.valheim_anim.json",
        "VikingRunePillar.fbx", "VikingRunePillar.obj", "VikingRunePillar_preview.png",
        "build_manifest.json"
    )) {
        $p = Join-Path $stagingDir $expected
        if (-not (Test-Path $p)) { throw "Missing expected Blender output: $p" }
        Write-Host "  [OK] $expected ($((Get-Item $p).Length) bytes)" -ForegroundColor Green
    }

    Write-Host "`n=== 2. C# Scaffolding, Build & Static Audit Test ===" -ForegroundColor Cyan
    $scaffoldScript = Join-Path $workspaceRoot ".agent\plugins\valheim-modding\scripts\scaffold-mod.ps1"
    powershell -NoProfile -ExecutionPolicy Bypass -File $scaffoldScript -ModName "SmokeTestMod" -DestinationPath $tmpRoot -WithAnimations | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "scaffold-mod.ps1 failed" }

    $modDir = Join-Path $tmpRoot "SmokeTestMod"
    $vfxSmokeCs = @"
using SmokeTestMod.Assets;
using UnityEngine;

namespace SmokeTestMod.Assets
{
    internal static class VfxPipelineSmokeCheck
    {
        public static void VerifySignatures(GameObject weapon)
        {
            _ = ModAssetLoader.CreateRuntimeVfxPrefab("vfx_smoke_test", Color.cyan);
            _ = ModAssetLoader.CreateRuntimeCompositeVfxPrefab(
                "vfx_frost_rune_nova",
                new Color(0.25f, 0.85f, 1f, 1f),
                glowSpriteRelPath: "vfx_glow_soft.png",
                sparkSpriteRelPath: "vfx_spark_streak.png",
                smokeSpriteRelPath: "vfx_smoke_puff.png",
                runeRingSpriteRelPath: "vfx_rune_ring.png",
                shockwaveObjRelPath: "ShockwaveRing.obj"
            );
            _ = ModAssetLoader.AttachWeaponTrail(weapon, Color.cyan, spriteRelPath: "vfx_spark_streak.png");
        }
    }
}
"@
    Set-Content -Path (Join-Path $modDir "src\Assets\VfxPipelineSmokeCheck.cs") -Value $vfxSmokeCs -Encoding UTF8

    $csproj = Join-Path $modDir "SmokeTestMod.csproj"
    $dotnet = "$env:LocalAppData\Microsoft\dotnet\dotnet.exe"
    if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

    & $dotnet build $csproj -c Debug -p:DeployPath="" -p:TreatWarningsAsErrors=true --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }

    $dllPath = Join-Path $modDir "bin\Debug\netstandard2.1\SmokeTestMod.dll"
    $inspectAsm = Join-Path $workspaceRoot ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1"
    powershell -NoProfile -ExecutionPolicy Bypass -File $inspectAsm -AuditMod $dllPath -Quiet
    if ($LASTEXITCODE -ne 0) { throw "inspect-assembly.ps1 -AuditMod failed" }
    Write-Host "  [OK] SmokeTestMod compiled and passed -AuditMod" -ForegroundColor Green

    Write-Host "`n=== 3. Unity 6000.0.75f1 AssetBundle & -AuditBundle Test ===" -ForegroundColor Cyan
    $unityExe = Find-UnityExe
    if (-not $unityExe) {
        Write-Host "  [SKIP] Unity 6000.0.75f1 not installed yet; skipping Unity batchmode bundle compilation." -ForegroundColor Yellow
    } else {
        $bundleRunner = Join-Path $workspaceRoot "scripts\build-asset-bundle.ps1"
        powershell -NoProfile -ExecutionPolicy Bypass -File $bundleRunner -ModName "SmokeTestMod" -StagingDir $stagingDir
        if ($LASTEXITCODE -ne 0) { throw "Unity AssetBundle build failed" }

        $builtBundle = Join-Path $modDir "assets\smoketestmod.bundle"
        $inspectAssets = Join-Path $workspaceRoot ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1"
        powershell -NoProfile -ExecutionPolicy Bypass -File $inspectAssets -AuditBundle $builtBundle
        if ($LASTEXITCODE -ne 0) { throw "inspect-assets.ps1 -AuditBundle failed" }
        Write-Host "  [OK] Built and audited $builtBundle" -ForegroundColor Green
    }

    Write-Host "`n[PASS] Asset Pipeline Smoke Test completed." -ForegroundColor Green
} finally {
    if (Test-Path $tmpRoot) { Remove-Item -Recurse -Force $tmpRoot }
}
