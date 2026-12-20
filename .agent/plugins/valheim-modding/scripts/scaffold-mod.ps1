<#
.SYNOPSIS
    Scaffolds a complete, ready-to-build, ready-to-package Valheim BepInEx + Jötunn mod project.

.DESCRIPTION
    Creates an SDK-style C# project targeting netstandard2.1 with HarmonyX, BepInEx,
    Jötunn soft-dependency, server-authoritative config sync, local machine overrides,
    automated build/deploy scripts, Thunderstore packaging, and placeholder assets.

.PARAMETER ModName
    The name of the new mod (e.g., 'BoatsExpanded', 'BetterFarming').

.PARAMETER Author
    The author or team name for BepInPlugin and Thunderstore manifest (default: 'DigitalVikings').

.PARAMETER DestinationPath
    The directory where the new mod project folder should be created (default: current directory).

.PARAMETER ValheimPath
    Path to the Valheim installation folder (default: 'C:\Program Files (x86)\Steam\steamapps\common\Valheim').

.PARAMETER R2ModmanProfile
    The r2modman profile name for automatic build deployment (default: 'DEV').

.EXAMPLE
    & ".agent\plugins\valheim-modding\scripts\scaffold-mod.ps1" -ModName "SailingTweaks"
#>

[CmdletBinding()]
param (
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$ModName,

    [string]$Author = "DigitalVikings",
    [string]$DestinationPath = ".",
    [string]$ValheimPath = "C:\Program Files (x86)\Steam\steamapps\common\Valheim",
    [string]$ModManager = "Gale",
    [string]$Profile = "VanillaPlus-DEV",
    [switch]$WithAssets,
    [switch]$WithAnimations
)

if ($WithAnimations) { $WithAssets = $true }

$ErrorActionPreference = "Stop"

# Ensure clean mod name and GUID
$ModName = $ModName.Trim()
$ModGuid = "com.$($Author.ToLower()).$($ModName.ToLower())"
$targetDir = Join-Path (Resolve-Path $DestinationPath).Path $ModName

if (Test-Path $targetDir) {
    Write-Warning "Directory '$targetDir' already exists. Files will be created or updated within."
} else {
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
}

Write-Host "Scaffolding Valheim mod '$ModName' at: $targetDir" -ForegroundColor Cyan

# ----------------------------------------------------
# 1. Directory Structure
# ----------------------------------------------------
$srcDir = Join-Path $targetDir "src"
$configDir = Join-Path $srcDir "Configuration"
$patchesDir = Join-Path $srcDir "Patches"

New-Item -ItemType Directory -Path $srcDir -Force | Out-Null
New-Item -ItemType Directory -Path $configDir -Force | Out-Null
New-Item -ItemType Directory -Path $patchesDir -Force | Out-Null

if ($WithAssets) {
    $assetsDir = Join-Path $targetDir "assets"
    $srcAssetsDir = Join-Path $srcDir "Assets"
    New-Item -ItemType Directory -Path $assetsDir -Force | Out-Null
    New-Item -ItemType Directory -Path $srcAssetsDir -Force | Out-Null
}

# ----------------------------------------------------
# 2. .gitignore
# ----------------------------------------------------
$gitignoreContent = @"
# Build outputs
bin/
obj/
dist/

# Local machine environment configuration
Environment.props

# IDE / Editor configuration
.vs/
.vscode/
.idea/
*.user
*.suo
*.userosscache
*.sln.docstates

# OS files
Thumbs.db
[Dd]esktop.ini
.DS_Store
"@
Set-Content -Path (Join-Path $targetDir ".gitignore") -Value $gitignoreContent -Encoding UTF8

# ----------------------------------------------------
# 3. nuget.config
# ----------------------------------------------------
$nugetContent = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="BepInEx" value="https://nuget.bepinex.dev/v3/index.json" />
  </packageSources>
</configuration>
"@
Set-Content -Path (Join-Path $targetDir "nuget.config") -Value $nugetContent -Encoding UTF8

# ----------------------------------------------------
# 4. Environment.props & Environment.props.template
# ----------------------------------------------------
$envTemplateContent = @"
<Project>
  <PropertyGroup>
    <!-- Path to your Valheim installation folder containing valheim_Data -->
    <ValheimPath Condition="'`$(ValheimPath)' == ''">$ValheimPath</ValheimPath>

    <!-- Active mod manager: Gale or r2modman -->
    <ModManager Condition="'`$(ModManager)' == ''">$ModManager</ModManager>

    <!-- Active profile name for automatic test deployment -->
    <Profile Condition="'`$(Profile)' == ''">$Profile</Profile>

    <!-- Backward-compatibility alias for older tooling -->
    <R2ModmanProfile>`$(Profile)</R2ModmanProfile>

    <!-- Active profile root directory -->
    <ProfilePluginsDir Condition="'`$(ModManager)' == 'Gale'">`$(APPDATA)\com.kesomannen.gale\valheim\profiles\`$(Profile)\BepInEx\plugins</ProfilePluginsDir>
    <ProfilePluginsDir Condition="'`$(ModManager)' != 'Gale'">`$(APPDATA)\r2modmanPlus-local\Valheim\profiles\`$(Profile)\BepInEx\plugins</ProfilePluginsDir>

    <!-- Path where the compiled mod DLL is automatically deployed after building -->
    <DeployPath>`$(ProfilePluginsDir)\`$(AssemblyName)</DeployPath>
  </PropertyGroup>
</Project>
"@
Set-Content -Path (Join-Path $targetDir "Environment.props.template") -Value $envTemplateContent -Encoding UTF8
Set-Content -Path (Join-Path $targetDir "Environment.props") -Value $envTemplateContent -Encoding UTF8

# ----------------------------------------------------
# 5. Project File: <ModName>.csproj
# ----------------------------------------------------
$csprojContent = @"
<Project Sdk="Microsoft.NET.Sdk">

  <!-- Import local environment path overrides -->
  <Import Project="Environment.props" Condition="Exists('Environment.props')" />

  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <AssemblyName>$ModName</AssemblyName>
    <RootNamespace>$ModName</RootNamespace>
    <Product>$ModName</Product>
    <Version>1.0.0</Version>
    <Authors>$Author</Authors>
    <LangVersion>11</LangVersion>
    <Nullable>enable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <NoWarn>`$(NoWarn);MSB3277</NoWarn>

    <!-- Default game path if not defined in Environment.props -->
    <ValheimPath Condition="'`$(ValheimPath)' == ''">$ValheimPath</ValheimPath>
    <ValheimManagedPath>`$(ValheimPath)\valheim_Data\Managed</ValheimManagedPath>
  </PropertyGroup>

  <!-- BepInEx and Harmony Packages -->
  <ItemGroup>
    <PackageReference Include="BepInEx.Core" Version="5.4.21" />
    <PackageReference Include="HarmonyX" Version="2.10.2" />
  </ItemGroup>

  <!-- Game and Unity Assemblies -->
  <ItemGroup>
    <Reference Include="assembly_valheim">
      <HintPath>`$(ValheimManagedPath)\assembly_valheim.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="assembly_utils">
      <HintPath>`$(ValheimManagedPath)\assembly_utils.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="assembly_guiutils">
      <HintPath>`$(ValheimManagedPath)\assembly_guiutils.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.CoreModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.PhysicsModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.PhysicsModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.AnimationModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.AnimationModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.ParticleSystemModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.ParticleSystemModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.UI">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.UI.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.UIModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.UIModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="Unity.TextMeshPro">
      <HintPath>`$(ValheimManagedPath)\Unity.TextMeshPro.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.TextRenderingModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.TextRenderingModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.InputLegacyModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.InputLegacyModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.AssetBundleModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.AssetBundleModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.ImageConversionModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.ImageConversionModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.AudioModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.AudioModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.JSONSerializeModule">
      <HintPath>`$(ValheimManagedPath)\UnityEngine.JSONSerializeModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="Jotunn">
      <HintPath Condition="Exists('`$(ProfilePluginsDir)\ValheimModding-Jotunn\Jotunn.dll')">`$(ProfilePluginsDir)\ValheimModding-Jotunn\Jotunn.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>

  <!-- Automated Post-Build Deployment -->
  <Target Name="DeployMod" AfterTargets="Build" Condition="'`$(DeployPath)' != ''">
    <MakeDir Directories="`$(DeployPath)" Condition="!Exists('`$(DeployPath)')" />
    <ItemGroup>
      <DeployFiles Include="`$(TargetPath)" />
      <DeployFiles Include="`$(TargetDir)`$(TargetName).pdb" Condition="Exists('`$(TargetDir)`$(TargetName).pdb')" />
      <DeployAssetFiles Include="assets\**\*" Condition="Exists('assets')" />
    </ItemGroup>
    <Copy SourceFiles="@(DeployFiles)" DestinationFolder="`$(DeployPath)" SkipUnchangedFiles="true" />
    <Copy SourceFiles="@(DeployAssetFiles)" DestinationFiles="@(DeployAssetFiles->'`$(DeployPath)\assets\%(RecursiveDir)%(Filename)%(Extension)')" SkipUnchangedFiles="true" Condition="'@(DeployAssetFiles)' != ''" />
    <Message Importance="High" Text="[$ModName] Deployed mod files to `$(DeployPath)" />
  </Target>

</Project>
"@
Set-Content -Path (Join-Path $targetDir "$ModName.csproj") -Value $csprojContent -Encoding UTF8

# ----------------------------------------------------
# 6. build.ps1 (delegates to shared workspace build runner)
# ----------------------------------------------------
$buildScriptContent = @"
[CmdletBinding()]
param (
    [string]`$Configuration = "Release",
    [switch]`$Rebuild,
    [switch]`$Package,
    [switch]`$SkipAudit,
    [switch]`$Clean,
    [switch]`$CleanOtherMods,
    [switch]`$CleanThisMod,
    [switch]`$PurgeConfig
)

`$sharedRunner = Join-Path `$PSScriptRoot "..\.agent\scripts\invoke-mod-build.ps1"
if (-not (Test-Path `$sharedRunner)) {
    throw "Shared build runner not found at: `$sharedRunner"
}
& `$sharedRunner -ModDir `$PSScriptRoot @PSBoundParameters
"@
Set-Content -Path (Join-Path $targetDir "build.ps1") -Value $buildScriptContent -Encoding UTF8

# ----------------------------------------------------
# 7. manifest.json
# ----------------------------------------------------
$manifestContent = @"
{
  "name": "$ModName",
  "version_number": "1.0.0",
  "website_url": "",
  "description": "A Valheim mod created with the Valheim modding framework.",
  "dependencies": [
    "denikson-BepInExPack_Valheim-5.4.2202",
    "ValheimModding-Jotunn-2.20.1"
  ]
}
"@
Set-Content -Path (Join-Path $targetDir "manifest.json") -Value $manifestContent -Encoding UTF8

# ----------------------------------------------------
# 8. README.md
# ----------------------------------------------------
$readmeContent = @"
# $ModName

A Valheim mod developed with BepInEx, HarmonyX, and Jötunn.

---

## 🌟 Features

- Feature 1: Description of your first feature.
- Feature 2: Description of your second feature.
- **Dedicated Server Sync**: Gameplay configurations automatically synchronize from server to clients.

---

## 📦 Installation

### Automatic (Recommended)
Install using **r2modman** or the **Thunderstore Mod Manager** with one click.

### Manual
1. Ensure both **BepInExPack Valheim** and **Jötunn, the Valheim Library** are installed.
2. Download and extract `$ModName.dll` into your `Valheim/BepInEx/plugins/` folder.

---

## ⚙️ Configuration

- Configuration generates automatically at `BepInEx/config/$ModGuid.cfg`.
- Settings can be tweaked via configuration file or in-game using the BepInEx Configuration Manager (**F1**).

---

## 🧩 Compatibility

$ModName is designed to work smoothly alongside most Valheim mods. If using other mods modifying the same game mechanics, ensure overlapping settings are configured properly.

---

## 👏 Credits & Acknowledgments

- Developed by **$Author**.
- Built with **BepInEx**, **HarmonyX**, and **Jötunn**.
"@
Set-Content -Path (Join-Path $targetDir "README.md") -Value $readmeContent -Encoding UTF8

# ----------------------------------------------------
# 8b. changelogs/v1.0.0.md & CHANGELOG.md
# ----------------------------------------------------
$changelogsDir = Join-Path $targetDir "changelogs"
New-Item -ItemType Directory -Path $changelogsDir | Out-Null
$today = (Get-Date).ToString("yyyy-MM-dd")
$initialChunk = @"
## [1.0.0] - $today

### Added
- Initial release of $ModName.
"@
Set-Content -Path (Join-Path $changelogsDir "v1.0.0.md") -Value $initialChunk -Encoding UTF8

$initialChangelog = @"
# Changelog

All notable changes to **$ModName** will be documented in this file.

$initialChunk
"@
Set-Content -Path (Join-Path $targetDir "CHANGELOG.md") -Value $initialChangelog -Encoding UTF8

# ----------------------------------------------------
# 9. Default 256x256 Placeholder icon.png
# ----------------------------------------------------
Add-Type -AssemblyName System.Drawing
$iconBmp = New-Object System.Drawing.Bitmap(256, 256)
$g = [System.Drawing.Graphics]::FromImage($iconBmp)
$g.Clear([System.Drawing.Color]::FromArgb(24, 28, 36))

$pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(70, 130, 180), 6)
$g.DrawRectangle($pen, 6, 6, 244, 244)

$font = New-Object System.Drawing.Font("Arial", 18, [System.Drawing.FontStyle]::Bold)
$brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(220, 235, 250))
$format = New-Object System.Drawing.StringFormat
$format.Alignment = [System.Drawing.StringAlignment]::Center
$format.LineAlignment = [System.Drawing.StringAlignment]::Center

$rect = New-Object System.Drawing.RectangleF(10, 10, 236, 236)
$g.DrawString($ModName, $font, $brush, $rect, $format)

$pen.Dispose()
$font.Dispose()
$brush.Dispose()
$format.Dispose()
$g.Dispose()

$iconBmp.Save((Join-Path $targetDir "icon.png"), [System.Drawing.Imaging.ImageFormat]::Png)
$iconBmp.Dispose()

# ----------------------------------------------------
# 10. C# Source Code
# ----------------------------------------------------

# Plugin.cs
$pluginCode = @"
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using $ModName.Configuration;

namespace $ModName
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency("com.jotunn.jotunn", BepInDependency.DependencyFlags.SoftDependency)]
    public class $($ModName)Plugin : BaseUnityPlugin
    {
        public const string ModGuid = "$ModGuid";
        public const string ModName = "$ModName";
        public const string ModVersion = "1.0.0";

        internal static ManualLogSource Log = null!;
        private Harmony _harmony = null!;

        private void Awake()
        {
            Log = Logger;
            Log.LogInfo(`$"{ModName} v{ModVersion} initializing...");

            // Initialize configuration
            ModConfig.Init(Config);

            // Apply Harmony patches
            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll();

            Log.LogInfo(`$"{ModName} v{ModVersion} loaded successfully.");

            // Listen for server synchronization events if Jotunn is active
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.jotunn.jotunn"))
            {
                HookJotunnSync();
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void HookJotunnSync()
        {
            Jotunn.Managers.SynchronizationManager.OnConfigurationSynchronized += (sender, args) =>
            {
                Log.LogInfo("Server configuration synchronized successfully.");
            };
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }
}
"@
Set-Content -Path (Join-Path $srcDir "Plugin.cs") -Value $pluginCode -Encoding UTF8

# ConfigurationManagerAttributes.cs
$attributesCode = @"
namespace $ModName.Configuration
{
    /// <summary>
    /// Custom attributes recognized by BepInEx ConfigurationManager and Jotunn SynchronizationManager.
    /// Used for categories, display ordering, and server-authoritative multiplayer synchronization.
    /// </summary>
    public class ConfigurationManagerAttributes
    {
        public bool? Browsable;
        public string? Category;
        public bool? DefaultValue;
        public bool? HideDefaultButton;
        public bool? HideSettingName;
        public string? Description;
        public int? Order;
        public bool? ReadOnly;
        public bool? IsAdvanced;

        /// <summary>
        /// If true, this setting is synchronized from server to clients in multiplayer,
        /// and can only be modified by server admins.
        /// </summary>
        public bool? IsAdminOnly;
    }
}
"@
Set-Content -Path (Join-Path $configDir "ConfigurationManagerAttributes.cs") -Value $attributesCode -Encoding UTF8

# ModConfig.cs
$configCode = @"
using BepInEx.Configuration;

namespace $ModName.Configuration
{
    public static class ModConfig
    {
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            ModEnabled = Bind(
                config,
                "01 - General",
                "Enabled",
                true,
                "Master switch to enable or disable all features of $ModName.",
                order: 100,
                isAdminOnly: true
            );
        }

        private static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false)
        {
            var tags = new ConfigurationManagerAttributes
            {
                Order = order,
                Category = section,
                IsAdminOnly = isAdminOnly
            };
            var configDesc = new ConfigDescription(description, acceptableValues, tags);
            return config.Bind(section, key, defaultValue, configDesc);
        }
    }
}
"@
Set-Content -Path (Join-Path $configDir "ModConfig.cs") -Value $configCode -Encoding UTF8

if ($WithAssets) {
    $assetLoaderCode = @"
using System;
using System.IO;
using System.Reflection;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;
using UnityEngine.Rendering;

namespace $ModName.Assets
{
    /// <summary>
    /// Loads Unity AssetBundles (embedded or from the plugin's assets/ folder),
    /// restores Valheim SoftRef shaders from JVLmock_* stubs, and attaches
    /// Valheim runtime components cleanly in C#.
    /// </summary>
    public static class ModAssetLoader
    {
        public static AssetBundle? LoadBundle(string bundleFileName)
        {
            var assembly = Assembly.GetExecutingAssembly();
            foreach (string resName in assembly.GetManifestResourceNames())
            {
                if (resName.EndsWith(bundleFileName, StringComparison.OrdinalIgnoreCase))
                {
                    AssetBundle? embedded = AssetUtils.LoadAssetBundleFromResources(bundleFileName, assembly);
                    if (embedded != null) return embedded;
                }
            }

            string pluginDir = Path.GetDirectoryName(assembly.Location) ?? string.Empty;
            string diskPath = Path.Combine(pluginDir, "assets", bundleFileName);
            if (!File.Exists(diskPath))
            {
                $($ModName)Plugin.Log.LogError(`$"AssetBundle not found on disk or embedded: {diskPath}");
                return null;
            }

            return AssetBundle.LoadFromFile(diskPath);
        }

        /// <summary>
        /// Replaces JVLmock_&lt;SoftRefName&gt; stub shaders with Valheim's real runtime shaders
        /// (e.g. Piece, Creature, Player, AlphaParticle, LitParticles, WeaponGlow).
        /// Safe to call inside PrefabManager.OnVanillaPrefabsAvailable.
        /// </summary>
        public static void RestoreValheimShaders(GameObject root, string fallbackSoftRef = "Creature")
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material mat = mats[i];
                    if (mat == null || mat.shader == null) continue;

                    string shaderName = mat.shader.name;
                    if (!shaderName.StartsWith("JVLmock_", StringComparison.Ordinal)) continue;

                    string softRefName = shaderName.Substring("JVLmock_".Length);
                    Shader? realShader = PrefabManager.Cache.GetPrefab<Shader>(softRefName)
                        ?? PrefabManager.Cache.GetPrefab<Shader>(fallbackSoftRef);

                    if (realShader != null)
                    {
                        mat.shader = realShader;
                        changed = true;
                    }
                }
                if (changed)
                {
                    renderer.sharedMaterials = mats;
                }
            }
        }

        /// <summary>
        /// Wires required Valheim weapon/item components onto a bundle prefab.
        /// </summary>
        public static ItemDrop AttachWeaponComponents(GameObject prefab, bool persistent = true)
        {
            prefab.layer = 12; // item
            var rb = prefab.GetComponent<Rigidbody>() ?? prefab.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.useGravity = true;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            var nview = prefab.GetComponent<ZNetView>() ?? prefab.AddComponent<ZNetView>();
            nview.m_persistent = persistent;
            nview.m_type = ZDO.ObjectType.Default;

            if (prefab.GetComponent<ZSyncTransform>() == null)
            {
                var sync = prefab.AddComponent<ZSyncTransform>();
                sync.m_syncPosition = true;
                sync.m_syncRotation = true;
            }

            var itemDrop = prefab.GetComponent<ItemDrop>() ?? prefab.AddComponent<ItemDrop>();
            itemDrop.m_autoPickup = true;
            itemDrop.m_autoDestroy = true;
            return itemDrop;
        }

        /// <summary>
        /// Wires required Valheim building piece components onto a bundle prefab.
        /// </summary>
        public static Piece AttachPieceComponents(GameObject prefab, float maxHealth = 200f)
        {
            prefab.layer = 10; // piece
            var nview = prefab.GetComponent<ZNetView>() ?? prefab.AddComponent<ZNetView>();
            nview.m_persistent = true;
            nview.m_type = ZDO.ObjectType.Solid;

            var piece = prefab.GetComponent<Piece>() ?? prefab.AddComponent<Piece>();
            var wear = prefab.GetComponent<WearNTear>() ?? prefab.AddComponent<WearNTear>();
            wear.m_health = maxHealth;

            Transform? newLod = prefab.transform.Find("New");
            if (newLod != null) wear.m_new = newLod.gameObject;
            Transform? wornLod = prefab.transform.Find("Worn");
            if (wornLod != null) wear.m_worn = wornLod.gameObject;
            Transform? brokenLod = prefab.transform.Find("Broken");
            if (brokenLod != null) wear.m_broken = brokenLod.gameObject;

            return piece;
        }

        /// <summary>
        /// Wires TimedDestruction (and optional ZNetView) onto a VFX prefab to prevent leaks.
        /// </summary>
        public static void AttachVfxComponents(GameObject prefab, float timeoutSeconds = 5f, bool networked = false)
        {
            if (networked && prefab.GetComponent<ZNetView>() == null)
            {
                var nview = prefab.AddComponent<ZNetView>();
                nview.m_persistent = false;
                nview.m_type = ZDO.ObjectType.Default;
            }

            var timed = prefab.GetComponent<TimedDestruction>() ?? prefab.AddComponent<TimedDestruction>();
            timed.m_timeout = timeoutSeconds;
            timed.m_triggerOnAwake = true;
        }

        /// <summary>
        /// Loads a PNG/JPG texture in linear color space (required for normal &amp; metallic/gloss maps).
        /// When swizzleNormalDxt5nm is true, packs RGB tangent normal into (R=1, G=G, B=1, A=R) so
        /// both Unity UnpackNormalDXT5nm (wy) and UnpackNormalmapRGorAG (x*w, y) decode identically.
        /// </summary>
        public static Texture2D? LoadTextureLinear(string fullPath, bool swizzleNormalDxt5nm = false)
        {
            if (!File.Exists(fullPath)) return null;
            byte[] bytes = File.ReadAllBytes(fullPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear: true);
            if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: false))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }

            if (swizzleNormalDxt5nm)
            {
                Color32[] pixels = tex.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 p = pixels[i];
                    pixels[i] = new Color32(255, p.g, 255, p.r);
                }
                tex.SetPixels32(pixels);
                tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            }

            return tex;
        }

        private static string ResolveAssetPath(string relOrFullPath)
        {
            if (Path.IsPathRooted(relOrFullPath)) return relOrFullPath;
            string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
            return Path.Combine(pluginDir, "assets", relOrFullPath);
        }

        /// <summary>
        /// Zero-Unity runtime PBR material builder backed by Valheim SoftRef shaders (`Custom/Creature`, `Piece`, etc.).
        /// Supports albedo (sRGB), tangent normal (linear DXT5nm), RGBA MetallicSmoothness (linear), and HDR emission.
        /// </summary>
        public static Material? CreateRuntimeMaterial(
            string shaderSoftRef,
            Color? tint = null,
            string? textureRelPath = null,
            string? normalRelPath = null,
            string? metallicGlossRelPath = null,
            string? emissionRelPath = null,
            Color? emissionColor = null,
            float? metallic = null,
            float? smoothness = null)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;

            Shader? shader = PrefabManager.Cache.GetPrefab<Shader>(shaderSoftRef)
                ?? PrefabManager.Cache.GetPrefab<Shader>("Creature");
            if (shader == null) return null;

            var mat = new Material(shader);
            if (tint.HasValue)
            {
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint.Value);
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint.Value);
            }

            if (!string.IsNullOrWhiteSpace(textureRelPath))
            {
                string fullTex = ResolveAssetPath(textureRelPath);
                if (File.Exists(fullTex))
                {
                    Texture2D tex = AssetUtils.LoadTexture(fullTex, false);
                    if (tex != null && mat.HasProperty("_MainTex"))
                    {
                        if (string.Equals(shaderSoftRef, "AlphaParticle", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(shaderSoftRef, "LitParticles", StringComparison.OrdinalIgnoreCase))
                        {
                            tex.wrapMode = TextureWrapMode.Clamp;
                        }
                        mat.SetTexture("_MainTex", tex);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(normalRelPath))
            {
                Texture2D? normTex = LoadTextureLinear(ResolveAssetPath(normalRelPath), swizzleNormalDxt5nm: true);
                if (normTex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normTex);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            if (!string.IsNullOrWhiteSpace(metallicGlossRelPath))
            {
                Texture2D? mgTex = LoadTextureLinear(ResolveAssetPath(metallicGlossRelPath), swizzleNormalDxt5nm: false);
                if (mgTex != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", mgTex);
                    if (mat.HasProperty("_UseGlossmap")) mat.SetFloat("_UseGlossmap", 1f);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic ?? 1f);
                    mat.EnableKeyword("_METALLICGLOSSMAP");
                }
            }
            else
            {
                if (metallic.HasValue && mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic.Value);
                if (smoothness.HasValue && mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness.Value);
            }

            if (!string.IsNullOrWhiteSpace(emissionRelPath))
            {
                string fullEm = ResolveAssetPath(emissionRelPath);
                if (File.Exists(fullEm))
                {
                    Texture2D emTex = AssetUtils.LoadTexture(fullEm, false);
                    if (emTex != null && mat.HasProperty("_EmissionMap"))
                    {
                        mat.SetTexture("_EmissionMap", emTex);
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.SetColor("_EmissionColor", emissionColor ?? Color.white);
                        }
                        mat.EnableKeyword("_EMISSION");
                    }
                }
            }
            else if (emissionColor.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emissionColor.Value);
                mat.EnableKeyword("_EMISSION");
            }

            return mat;
        }

        /// <summary>
        /// Zero-Unity runtime weapon/item prefab builder from an exported Blender .obj mesh.
        /// Default modelLocalEuler = (90, 0, 0) aligns Blender +Z-haft / +X-edge meshes directly
        /// onto Valheim RightHand_Attach space (+Z haft, +X cutting edge) like AxeJotunBane &amp; SwordSilver.
        /// </summary>
        public static GameObject? CreateRuntimeWeaponPrefab(
            string objRelPath,
            string prefabName,
            string shaderSoftRef = "Creature",
            Vector3? colliderCenter = null,
            Vector3? colliderSize = null,
            Color? tint = null,
            string? textureRelPath = null,
            string? normalRelPath = null,
            string? metallicGlossRelPath = null,
            string? emissionRelPath = null,
            Color? emissionColor = null,
            Vector3? modelLocalEuler = null)
        {
            string objPath = ResolveAssetPath(objRelPath);
            if (!File.Exists(objPath))
            {
                $($ModName)Plugin.Log.LogError(`$"Runtime OBJ not found: {objPath}");
                return null;
            }

            Mesh mesh = AssetUtils.LoadMesh(objPath);
            string safeName = prefabName.Replace(" ", "_").Replace(")", "_");
            var root = new GameObject(safeName);
            root.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(root);

            var attach = new GameObject("attach");
            attach.layer = 12;
            attach.transform.SetParent(root.transform, false);

            var model = new GameObject("Model");
            model.layer = 12;
            model.transform.SetParent(attach.transform, false);
            model.transform.localRotation = Quaternion.Euler(modelLocalEuler ?? new Vector3(90f, 0f, 0f));
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = model.AddComponent<MeshRenderer>();
            Material? mat = CreateRuntimeMaterial(
                shaderSoftRef,
                tint,
                textureRelPath,
                normalRelPath,
                metallicGlossRelPath,
                emissionRelPath,
                emissionColor);
            if (mat != null) mr.sharedMaterial = mat;

            var colObj = new GameObject("collider");
            colObj.layer = 12;
            colObj.transform.SetParent(attach.transform, false);
            if (colliderCenter == null && colliderSize == null)
            {
                colObj.transform.localRotation = model.transform.localRotation;
            }
            var box = colObj.AddComponent<BoxCollider>();
            box.center = colliderCenter ?? mesh.bounds.center;
            box.size = colliderSize ?? mesh.bounds.size;

            AttachWeaponComponents(root, persistent: true);
            return root;
        }

        /// <summary>
        /// Zero-Unity runtime building piece prefab builder from an exported Blender .obj mesh.
        /// </summary>
        public static GameObject? CreateRuntimePiecePrefab(
            string objRelPath,
            string prefabName,
            float maxHealth = 200f,
            string shaderSoftRef = "Piece",
            Vector3[]? snapPoints = null,
            Color? tint = null,
            string? textureRelPath = null,
            string? normalRelPath = null,
            string? metallicGlossRelPath = null,
            string? emissionRelPath = null,
            Color? emissionColor = null)
        {
            string objPath = ResolveAssetPath(objRelPath);
            if (!File.Exists(objPath))
            {
                $($ModName)Plugin.Log.LogError(`$"Runtime OBJ not found: {objPath}");
                return null;
            }

            Mesh mesh = AssetUtils.LoadMesh(objPath);
            string safeName = prefabName.Replace(" ", "_").Replace(")", "_");
            var root = new GameObject(safeName);
            root.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(root);

            var box = root.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = mesh.bounds.size;

            var newLod = new GameObject("New");
            newLod.layer = 10;
            newLod.transform.SetParent(root.transform, false);
            var lodGroup = newLod.AddComponent<LODGroup>();

            var model = new GameObject("Model");
            model.layer = 10;
            model.transform.SetParent(newLod.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = model.AddComponent<MeshRenderer>();
            Material? mat = CreateRuntimeMaterial(
                shaderSoftRef,
                tint,
                textureRelPath,
                normalRelPath,
                metallicGlossRelPath,
                emissionRelPath,
                emissionColor);
            if (mat != null) mr.sharedMaterial = mat;
            lodGroup.SetLODs(new[] { new LOD(0.08f, new Renderer[] { mr }) });

            if (snapPoints != null)
            {
                for (int i = 0; i < snapPoints.Length; i++)
                {
                    var snap = new GameObject(`$"`$hud_snappoint_{i}");
                    snap.layer = 10;
                    snap.transform.SetParent(root.transform, false);
                    snap.transform.localPosition = snapPoints[i];
                    snap.SetActive(false);
                }
            }

            AttachPieceComponents(root, maxHealth);
            return root;
        }

        /// <summary>
        /// Zero-Unity runtime particle VFX prefab builder with Valheim SoftRef shader,
        /// size/alpha lifetime curves, LightFlicker accessibility, and TimedDestruction.
        /// </summary>
        public static GameObject CreateRuntimeVfxPrefab(
            string prefabName,
            Color color,
            float duration = 1.2f,
            float startLifetime = 0.75f,
            float startSpeed = 3.0f,
            float startSize = 0.25f,
            int burstCount = 24,
            bool addPointLight = true,
            float timeoutSeconds = 3.5f,
            string shape = "Sphere",
            string? spriteRelPath = null,
            float endSizeMultiplier = 0.25f,
            int layer = 8,
            bool networked = false,
            float lightRange = 4.5f,
            float lightIntensity = 1.8f)
        {
            string safeName = prefabName.Replace(" ", "_").Replace(")", "_");
            var root = new GameObject(safeName);
            root.layer = layer;
            root.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(root);

            ConfigureRuntimeParticleEmitter(
                root,
                color,
                duration,
                startLifetime,
                startSpeed,
                startSize,
                burstCount,
                gravityModifier: 0f,
                shape: shape,
                shapeRadius: 0.25f,
                shapeAngle: 25f,
                spriteRelPath: spriteRelPath,
                stretchMode: false,
                endSizeMultiplier: endSizeMultiplier,
                endAlpha: 0f
            );

            if (addPointLight)
            {
                AttachVfxPointLight(root.transform, color, lightRange, lightIntensity, startLifetime);
            }

            AttachVfxComponents(root, timeoutSeconds, networked: networked);
            return root;
        }

        /// <summary>
        /// Zero-Unity multi-stage composite VFX prefab builder:
        /// Core Flash + Radial Stretched Sparks + Rising Smoke + Expanding Ground Rune Shockwave + LightFlicker.
        /// </summary>
        public static GameObject CreateRuntimeCompositeVfxPrefab(
            string prefabName,
            Color primaryColor,
            Color? secondaryColor = null,
            string? glowSpriteRelPath = null,
            string? sparkSpriteRelPath = null,
            string? smokeSpriteRelPath = null,
            string? runeRingSpriteRelPath = null,
            string? shockwaveObjRelPath = null,
            float shockwaveStartScale = 0.35f,
            float shockwaveEndScale = 3.2f,
            float duration = 1.4f,
            float timeoutSeconds = 4.0f,
            bool addPointLight = true,
            float lightRange = 5.5f,
            float lightIntensity = 2.4f,
            bool networked = false)
        {
            string safeName = prefabName.Replace(" ", "_").Replace(")", "_");
            var root = new GameObject(safeName);
            root.layer = 8;
            root.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(root);

            // Stage 1: Core Flash on root
            ConfigureRuntimeParticleEmitter(
                root,
                primaryColor,
                duration: duration,
                startLifetime: 0.32f,
                startSpeed: 0f,
                startSize: 1.0f,
                burstCount: 2,
                gravityModifier: 0f,
                shape: "Sphere",
                shapeRadius: 0.1f,
                shapeAngle: 25f,
                spriteRelPath: glowSpriteRelPath,
                stretchMode: false,
                endSizeMultiplier: 2.3f,
                endAlpha: 0f
            );

            // Stage 2: Radial velocity-stretched sparks
            var sparksObj = new GameObject("RadialSparks");
            sparksObj.layer = 8;
            sparksObj.transform.SetParent(root.transform, false);
            ConfigureRuntimeParticleEmitter(
                sparksObj,
                Color.Lerp(primaryColor, Color.white, 0.3f),
                duration: duration * 0.75f,
                startLifetime: 0.55f,
                startSpeed: 5.5f,
                startSize: 0.16f,
                burstCount: 24,
                gravityModifier: 0.35f,
                shape: "Sphere",
                shapeRadius: 0.25f,
                shapeAngle: 25f,
                spriteRelPath: sparkSpriteRelPath ?? glowSpriteRelPath,
                stretchMode: true,
                endSizeMultiplier: 0.25f,
                endAlpha: 0f
            );

            // Stage 3: Rising wispy smoke puff
            Color smokeColor = secondaryColor ?? new Color(
                Mathf.Lerp(primaryColor.r, 1f, 0.35f),
                Mathf.Lerp(primaryColor.g, 1f, 0.35f),
                Mathf.Lerp(primaryColor.b, 1f, 0.35f),
                0.45f
            );
            var smokeObj = new GameObject("RisingSmoke");
            smokeObj.layer = 8;
            smokeObj.transform.SetParent(root.transform, false);
            ConfigureRuntimeParticleEmitter(
                smokeObj,
                smokeColor,
                duration: duration,
                startLifetime: 1.15f,
                startSpeed: 1.2f,
                startSize: 0.65f,
                burstCount: 10,
                gravityModifier: -0.15f,
                shape: "Cone",
                shapeRadius: 0.45f,
                shapeAngle: 28f,
                spriteRelPath: smokeSpriteRelPath,
                stretchMode: false,
                endSizeMultiplier: 1.85f,
                endAlpha: 0f
            );

            // Stage 4: Expanding ground rune shockwave mesh
            if (!string.IsNullOrWhiteSpace(shockwaveObjRelPath))
            {
                string objPath = ResolveAssetPath(shockwaveObjRelPath);
                if (File.Exists(objPath))
                {
                    Mesh ringMesh = AssetUtils.LoadMesh(objPath);
                    var ringObj = new GameObject("GroundRuneShockwave");
                    ringObj.layer = 8;
                    ringObj.transform.SetParent(root.transform, false);
                    ringObj.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                    var mr = ringObj.AddComponent<MeshRenderer>();
                    Material? ringMat = CreateRuntimeMaterial(
                        "AlphaParticle",
                        primaryColor,
                        textureRelPath: runeRingSpriteRelPath,
                        emissionColor: primaryColor
                    );
                    if (ringMat != null) mr.sharedMaterial = ringMat;

                    var anim = ringObj.AddComponent<ExpandAndFadeRing>();
                    anim.m_duration = Mathf.Max(0.25f, duration * 0.55f);
                    anim.m_startScale = shockwaveStartScale;
                    anim.m_endScale = shockwaveEndScale;
                    anim.m_startColor = primaryColor;
                }
            }

            // Stage 5: Accessible burst point light
            if (addPointLight)
            {
                AttachVfxPointLight(root.transform, primaryColor, lightRange, lightIntensity, Mathf.Min(0.65f, duration * 0.5f));
            }

            AttachVfxComponents(root, timeoutSeconds, networked: networked);
            return root;
        }

        /// <summary>
        /// Mounts a Layer-12 TrailRenderer + _base/_tip anchors under attach/equiped/trail on a weapon prefab.
        /// </summary>
        public static TrailRenderer AttachWeaponTrail(
            GameObject weaponPrefab,
            Color trailColor,
            string? spriteRelPath = null,
            float time = 0.28f,
            float width = 0.22f,
            float tipOffset = 0.85f)
        {
            Transform attach = weaponPrefab.transform.Find("attach") ?? weaponPrefab.transform;
            Transform? equipedTr = attach.Find("equiped");
            GameObject equiped;
            if (equipedTr == null)
            {
                equiped = new GameObject("equiped");
                equiped.layer = 12;
                equiped.transform.SetParent(attach, false);
                equiped.SetActive(false);
            }
            else
            {
                equiped = equipedTr.gameObject;
                equiped.layer = 12;
            }

            Transform? trailTr = equiped.transform.Find("trail");
            GameObject trailObj;
            if (trailTr == null)
            {
                trailObj = new GameObject("trail");
                trailObj.layer = 12;
                trailObj.transform.SetParent(equiped.transform, false);
            }
            else
            {
                trailObj = trailTr.gameObject;
                trailObj.layer = 12;
            }

            var tr = trailObj.GetComponent<TrailRenderer>() ?? trailObj.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.minVertexDistance = 0.08f;
            tr.autodestruct = false;
            tr.widthCurve = new AnimationCurve(
                new Keyframe(0f, width),
                new Keyframe(0.7f, width * 0.35f),
                new Keyframe(1f, 0f)
            );
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(trailColor, 0f), new GradientColorKey(trailColor, 1f) },
                new[] { new GradientAlphaKey(trailColor.a, 0f), new GradientAlphaKey(0f, 1f) }
            );
            tr.colorGradient = grad;

            Material? trailMat = CreateRuntimeMaterial("AlphaParticle", trailColor, textureRelPath: spriteRelPath);
            if (trailMat != null) tr.sharedMaterial = trailMat;

            if (trailObj.transform.Find("_base") == null)
            {
                var baseAnchor = new GameObject("_base");
                baseAnchor.layer = 12;
                baseAnchor.transform.SetParent(trailObj.transform, false);
                baseAnchor.transform.localPosition = Vector3.zero;
            }

            if (trailObj.transform.Find("_tip") == null)
            {
                var tipAnchor = new GameObject("_tip");
                tipAnchor.layer = 12;
                tipAnchor.transform.SetParent(trailObj.transform, false);
                tipAnchor.transform.localPosition = new Vector3(0f, 0f, tipOffset);
            }

            return tr;
        }

        private static void ConfigureRuntimeParticleEmitter(
            GameObject target,
            Color color,
            float duration,
            float startLifetime,
            float startSpeed,
            float startSize,
            int burstCount,
            float gravityModifier,
            string shape,
            float shapeRadius,
            float shapeAngle,
            string? spriteRelPath,
            bool stretchMode,
            float endSizeMultiplier,
            float endAlpha)
        {
            var ps = target.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = duration;
            main.loop = false;
            main.startLifetime = startLifetime;
            main.startSpeed = startSpeed;
            main.startSize = startSize;
            main.gravityModifier = gravityModifier;
            main.startColor = color;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            if (burstCount > 0)
            {
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });
            }

            var shapeMod = ps.shape;
            shapeMod.enabled = true;
            shapeMod.shapeType = shape.Trim().ToLowerInvariant() switch
            {
                "cone" => ParticleSystemShapeType.Cone,
                "hemisphere" => ParticleSystemShapeType.Hemisphere,
                "circle" => ParticleSystemShapeType.Circle,
                _ => ParticleSystemShapeType.Sphere,
            };
            shapeMod.radius = Mathf.Max(0.01f, shapeRadius);
            shapeMod.angle = Mathf.Clamp(shapeAngle, 0f, 89f);

            if (Mathf.Abs(endSizeMultiplier - 1f) > 0.001f)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                var curve = new AnimationCurve(
                    new Keyframe(0f, 1f),
                    new Keyframe(1f, Mathf.Max(0f, endSizeMultiplier))
                );
                sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var alphaGrad = new Gradient();
            alphaGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.35f),
                    new GradientAlphaKey(Mathf.Clamp01(endAlpha), 1f)
                }
            );
            col.color = new ParticleSystem.MinMaxGradient(alphaGrad);

            var psRenderer = target.GetComponent<ParticleSystemRenderer>();
            Material? mat = CreateRuntimeMaterial("AlphaParticle", color, textureRelPath: spriteRelPath);
            if (mat != null) psRenderer.sharedMaterial = mat;

            if (stretchMode)
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                psRenderer.lengthScale = 2.5f;
                psRenderer.velocityScale = 0.25f;
            }
            else
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        private static void AttachVfxPointLight(Transform parent, Color color, float range, float intensity, float startLifetime)
        {
            var lightObj = new GameObject("Point light");
            lightObj.layer = 8;
            lightObj.transform.SetParent(parent, false);
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;

            var flicker = lightObj.AddComponent<LightFlicker>();
            flicker.m_ttl = Mathf.Max(0.15f, startLifetime * 1.1f);
            flicker.m_fadeDuration = Mathf.Max(0.1f, startLifetime * 0.7f);
            flicker.m_fadeInDuration = 0.05f;
            flicker.m_flashingLightsSetting = LightFlicker.LightFlashSettings.Off;
        }

        /// <summary>
        /// Loads a transparent PNG icon (e.g. from Blender render_inventory_icon) into a Unity Sprite.
        /// </summary>
        public static Sprite? LoadSprite(string spriteRelPath)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            string fullPath = ResolveAssetPath(spriteRelPath);
            if (!File.Exists(fullPath))
            {
                $($ModName)Plugin.Log.LogError(`$"Runtime sprite PNG not found: {fullPath}");
                return null;
            }
            return AssetUtils.LoadSpriteFromFile(fullPath);
        }

        /// <summary>
        /// Zero-Unity RIFF/WAVE PCM loader supporting 16-bit/8-bit/32f mono or stereo .wav files.
        /// </summary>
        public static AudioClip? LoadWavAudioClip(string wavRelPath, string? clipName = null)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            string fullPath = ResolveAssetPath(wavRelPath);
            if (!File.Exists(fullPath))
            {
                $($ModName)Plugin.Log.LogError(`$"Runtime WAV not found: {fullPath}");
                return null;
            }

            byte[] bytes = File.ReadAllBytes(fullPath);
            if (bytes.Length < 44 || bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F')
            {
                return null;
            }

            ushort audioFormat = 1;
            ushort channels = 1;
            int sampleRate = 44100;
            ushort bitsPerSample = 16;
            int dataOffset = -1;
            int dataSize = 0;

            int pos = 12;
            while (pos + 8 <= bytes.Length)
            {
                string chunkId = System.Text.Encoding.ASCII.GetString(bytes, pos, 4);
                int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
                int payload = pos + 8;
                if (chunkSize < 0 || payload + chunkSize > bytes.Length) break;

                if (chunkId == "fmt " && chunkSize >= 16)
                {
                    audioFormat = BitConverter.ToUInt16(bytes, payload);
                    channels = BitConverter.ToUInt16(bytes, payload + 2);
                    sampleRate = BitConverter.ToInt32(bytes, payload + 4);
                    bitsPerSample = BitConverter.ToUInt16(bytes, payload + 14);
                }
                else if (chunkId == "data")
                {
                    dataOffset = payload;
                    dataSize = chunkSize;
                    break;
                }

                pos = payload + chunkSize + (chunkSize & 1);
            }

            if (dataOffset < 0 || dataSize <= 0 || channels == 0) return null;
            int bytesPerSample = Mathf.Max(1, bitsPerSample / 8);
            int totalSamples = dataSize / bytesPerSample;
            int frames = totalSamples / channels;
            if (frames <= 0) return null;

            var pcm = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                int off = dataOffset + i * bytesPerSample;
                if (audioFormat == 3 && bitsPerSample == 32)
                    pcm[i] = Mathf.Clamp(BitConverter.ToSingle(bytes, off), -1f, 1f);
                else if (bitsPerSample == 16)
                    pcm[i] = BitConverter.ToInt16(bytes, off) / 32768f;
                else if (bitsPerSample == 8)
                    pcm[i] = (bytes[off] - 128) / 128f;
            }

            string finalName = clipName ?? Path.GetFileNameWithoutExtension(fullPath);
            var clip = AudioClip.Create(finalName, frames, channels, sampleRate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        /// <summary>
        /// Zero-Unity ZSFX prefab builder wired to AudioSource + Valheim SFX AudioMixerGroup + TimedDestruction.
        /// Note: AudioSource is attached before ZSFX because ZSFX.Awake() reads AudioSource unconditionally.
        /// </summary>
        public static GameObject? CreateRuntimeSfxPrefab(
            string prefabName,
            string[] wavRelPaths,
            float minPitch = 0.90f,
            float maxPitch = 1.10f,
            float minVol = 0.65f,
            float maxVol = 0.85f,
            float timeoutSeconds = 3.5f,
            bool networked = false)
        {
            var clips = new System.Collections.Generic.List<AudioClip>();
            foreach (string p in wavRelPaths)
            {
                AudioClip? clip = LoadWavAudioClip(p);
                if (clip != null) clips.Add(clip);
            }
            if (clips.Count == 0 && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) return null;

            string safeName = prefabName.Replace(" ", "_").Replace(")", "_");
            var root = new GameObject(safeName);
            root.layer = 0;
            root.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(root);

            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 4f;
            src.maxDistance = 30f;
            if (AudioMan.instance != null && AudioMan.instance.m_masterMixer != null)
            {
                var groups = AudioMan.instance.m_masterMixer.FindMatchingGroups("SFX");
                if (groups != null && groups.Length > 0) src.outputAudioMixerGroup = groups[0];
            }

            var zsfx = root.AddComponent<ZSFX>();
            zsfx.m_audioClips = clips.ToArray();
            zsfx.m_playOnAwake = true;
            zsfx.m_minPitch = minPitch;
            zsfx.m_maxPitch = maxPitch;
            zsfx.m_minVol = minVol;
            zsfx.m_maxVol = maxVol;
            zsfx.m_distanceReverb = true;
            zsfx.GenerateHash();

            AttachVfxComponents(root, timeoutSeconds, networked: networked);
            return root;
        }
    }

    /// <summary>
    /// Lightweight runtime animator for Zero-Unity ground rune shockwave meshes (`ShockwaveRing.obj`).
    /// Smoothly expands scale with ease-out cubic falloff and fades AlphaParticle/emission alpha.
    /// </summary>
    public sealed class ExpandAndFadeRing : MonoBehaviour
    {
        public float m_duration = 0.75f;
        public float m_startScale = 0.35f;
        public float m_endScale = 3.2f;
        public Color m_startColor = Color.white;

        private MeshRenderer? _renderer;
        private Material? _matInstance;
        private float _elapsed;

        private void OnEnable()
        {
            _elapsed = 0f;
            transform.localScale = Vector3.one * m_startScale;
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (_renderer != null)
            {
                _renderer.enabled = true;
                if (_matInstance == null && _renderer.sharedMaterial != null)
                {
                    _matInstance = _renderer.material;
                }
                ApplyAlpha(m_startColor.a);
            }
        }

        private void Update()
        {
            float dur = Mathf.Max(0.01f, m_duration);
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / dur);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            transform.localScale = Vector3.one * Mathf.Lerp(m_startScale, m_endScale, eased);
            ApplyAlpha(m_startColor.a * (1f - t * t));

            if (t >= 1f && _renderer != null)
            {
                _renderer.enabled = false;
            }
        }

        private void ApplyAlpha(float alpha)
        {
            if (_matInstance == null) return;
            var c = new Color(m_startColor.r, m_startColor.g, m_startColor.b, Mathf.Clamp01(alpha));
            if (_matInstance.HasProperty("_Color")) _matInstance.SetColor("_Color", c);
            if (_matInstance.HasProperty("_TintColor")) _matInstance.SetColor("_TintColor", c);
            if (_matInstance.HasProperty("_EmissionColor"))
            {
                _matInstance.SetColor("_EmissionColor", new Color(c.r, c.g, c.b, 1f) * Mathf.Clamp01(alpha));
            }
        }

        private void OnDestroy()
        {
            if (_matInstance != null)
            {
                Destroy(_matInstance);
                _matInstance = null;
            }
        }
    }
}
"@
    Set-Content -Path (Join-Path $srcAssetsDir "ModAssetLoader.cs") -Value $assetLoaderCode -Encoding UTF8
}

if ($WithAnimations) {
    $animDriverCode = @"
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace $ModName.Assets
{
    /// <summary>
    /// Injects custom Humanoid AnimationClips onto Valheim's Player Animator using
    /// PlayableGraph + optional AvatarMask upper-body blending, without replacing
    /// vanilla Player_animator. Damps CharacterAnimEvent IK and root motion cleanly.
    /// </summary>
    public static class PlayableAnimationDriver
    {
        private sealed class ActiveGraph
        {
            public PlayableGraph Graph;
            public AnimationPlayableOutput Output;
            public float TargetWeight;
            public float CurrentWeight;
            public float FadeSpeed;
            public float RemainingTime;
            public bool Loop;
        }

        private static readonly Dictionary<Animator, ActiveGraph> Active = new Dictionary<Animator, ActiveGraph>();

        public static float GetActiveWeight(Animator animator)
        {
            return Active.TryGetValue(animator, out ActiveGraph? state) ? state.CurrentWeight : 0f;
        }

        public static void PlayClip(
            Animator animator,
            AnimationClip clip,
            AvatarMask? upperBodyMask = null,
            bool loop = false,
            float fadeSeconds = 0.2f)
        {
            if (animator == null || clip == null) return;
            StopImmediate(animator);

            var graph = PlayableGraph.Create(`$"$($ModName)_{clip.name}");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            var output = AnimationPlayableOutput.Create(graph, "$ModName", animator);
            var clipPlayable = AnimationClipPlayable.Create(graph, clip);
            clipPlayable.SetApplyFootIK(false);

            if (upperBodyMask != null)
            {
                var layerMixer = AnimationLayerMixerPlayable.Create(graph, 2);
                layerMixer.SetInputWeight(0, 0f);
                layerMixer.SetInputWeight(1, 1f);
                layerMixer.SetLayerMaskFromAvatarMask(1, upperBodyMask);
                graph.Connect(clipPlayable, 0, layerMixer, 1);
                output.SetSourcePlayable(layerMixer);
            }
            else
            {
                output.SetSourcePlayable(clipPlayable);
            }

            output.SetWeight(0f);
            graph.Play();

            Active[animator] = new ActiveGraph
            {
                Graph = graph,
                Output = output,
                TargetWeight = 1f,
                CurrentWeight = 0f,
                FadeSpeed = fadeSeconds > 0.01f ? 1f / fadeSeconds : 100f,
                RemainingTime = loop ? float.PositiveInfinity : clip.length,
                Loop = loop
            };
        }

        public static void Stop(Animator animator, float fadeSeconds = 0.25f)
        {
            if (animator != null && Active.TryGetValue(animator, out ActiveGraph? state))
            {
                state.TargetWeight = 0f;
                state.FadeSpeed = fadeSeconds > 0.01f ? 1f / fadeSeconds : 100f;
            }
        }

        public static void StopImmediate(Animator animator)
        {
            if (animator != null && Active.TryGetValue(animator, out ActiveGraph? state))
            {
                if (state.Graph.IsValid()) state.Graph.Destroy();
                Active.Remove(animator);
            }
        }

        internal static void Tick(float dt)
        {
            if (Active.Count == 0) return;

            var toRemove = new List<Animator>();
            foreach (KeyValuePair<Animator, ActiveGraph> kv in Active)
            {
                Animator anim = kv.Key;
                ActiveGraph state = kv.Value;
                if (anim == null || !state.Graph.IsValid())
                {
                    toRemove.Add(anim!);
                    continue;
                }

                if (!state.Loop && state.TargetWeight > 0f)
                {
                    state.RemainingTime -= dt;
                    if (state.RemainingTime <= 0.2f)
                    {
                        state.TargetWeight = 0f;
                    }
                }

                state.CurrentWeight = Mathf.MoveTowards(state.CurrentWeight, state.TargetWeight, state.FadeSpeed * dt);
                state.Output.SetWeight(state.CurrentWeight);

                if (state.TargetWeight <= 0f && state.CurrentWeight <= 0.001f)
                {
                    state.Graph.Destroy();
                    toRemove.Add(anim);
                }
            }

            foreach (Animator anim in toRemove)
            {
                Active.Remove(anim);
            }
        }
    }

    /// <summary>
    /// Zero-Unity runtime skeletal animation player driven by Blender-exported `.valheim_anim.json`
    /// files (`valheim_rig.export_runtime_anim`). Applies top-down character-space bone aim
    /// rotations in LateUpdate so custom Humanoid animations work without Unity AssetBundles.
    /// </summary>
    public static class RuntimeBoneAnimationDriver
    {
        [Serializable]
        public sealed class RuntimeAnimClip
        {
            public string clipName = "";
            public float fps = 30f;
            public int frameCount = 1;
            public float duration = 1f;
            public bool loop = false;
            public bool upperBodyOnly = true;
            public BoneTrack[] tracks = Array.Empty<BoneTrack>();
            public AnimEventMarker[] events = Array.Empty<AnimEventMarker>();
        }

        [Serializable]
        public sealed class BoneTrack
        {
            public string boneName = "";
            public float[] dirs = Array.Empty<float>();
        }

        [Serializable]
        public sealed class AnimEventMarker
        {
            public string functionName = "";
            public float time = 0f;
        }

        private sealed class ActiveRuntimeAnim
        {
            public RuntimeAnimClip Clip = null!;
            public Transform CharacterRoot = null!;
            public Dictionary<string, Transform> Bones = null!;
            public float Elapsed;
            public float CurrentWeight;
            public float TargetWeight;
            public float FadeSpeed;
            public int NextEventIndex;
            public Action<string>? OnEvent;
        }

        private static readonly Dictionary<string, string> BoneChildMap = new Dictionary<string, string>
        {
            ["Spine"] = "Spine1",
            ["Spine1"] = "Spine2",
            ["Spine2"] = "Neck",
            ["Neck"] = "Head",
            ["Head"] = "Jaw",
            ["LeftShoulder"] = "LeftArm",
            ["LeftArm"] = "LeftForeArm",
            ["LeftForeArm"] = "LeftHand",
            ["LeftHand"] = "LeftHandMiddle1",
            ["RightShoulder"] = "RightArm",
            ["RightArm"] = "RightForeArm",
            ["RightForeArm"] = "RightHand",
            ["RightHand"] = "RightHandMiddle1",
            ["LeftUpLeg"] = "LeftLeg",
            ["LeftLeg"] = "LeftFoot",
            ["LeftFoot"] = "LeftToeBase",
            ["RightUpLeg"] = "RightLeg",
            ["RightLeg"] = "RightFoot",
            ["RightFoot"] = "RightToeBase",
        };

        private static readonly Dictionary<Animator, ActiveRuntimeAnim> Active = new Dictionary<Animator, ActiveRuntimeAnim>();

        public static RuntimeAnimClip? LoadClip(string animRelJsonPath)
        {
            string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
            string fullPath = Path.Combine(pluginDir, "assets", animRelJsonPath);
            if (!File.Exists(fullPath))
            {
                $($ModName)Plugin.Log.LogError(`$"Runtime animation JSON not found: {fullPath}");
                return null;
            }
            return JsonUtility.FromJson<RuntimeAnimClip>(File.ReadAllText(fullPath));
        }

        public static float GetActiveWeight(Animator animator)
        {
            return Active.TryGetValue(animator, out ActiveRuntimeAnim? state) ? state.CurrentWeight : 0f;
        }

        public static void Play(
            Animator animator,
            RuntimeAnimClip clip,
            float fadeSeconds = 0.2f,
            Action<string>? onEvent = null)
        {
            if (animator == null || clip == null || clip.tracks == null) return;
            Character? ch = animator.GetComponentInParent<Character>();
            Transform root = ch != null ? ch.transform : animator.transform;

            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (!bones.ContainsKey(t.name))
                {
                    bones[t.name] = t;
                }
            }

            Active[animator] = new ActiveRuntimeAnim
            {
                Clip = clip,
                CharacterRoot = root,
                Bones = bones,
                Elapsed = 0f,
                CurrentWeight = 0f,
                TargetWeight = 1f,
                FadeSpeed = fadeSeconds > 0.01f ? 1f / fadeSeconds : 100f,
                NextEventIndex = 0,
                OnEvent = onEvent,
            };
        }

        public static void Stop(Animator animator, float fadeSeconds = 0.2f)
        {
            if (animator != null && Active.TryGetValue(animator, out ActiveRuntimeAnim? state))
            {
                state.TargetWeight = 0f;
                state.FadeSpeed = fadeSeconds > 0.01f ? 1f / fadeSeconds : 100f;
            }
        }

        internal static void TickAndApply(Animator animator, float dt)
        {
            if (animator == null || !Active.TryGetValue(animator, out ActiveRuntimeAnim? state)) return;
            if (state.CharacterRoot == null)
            {
                Active.Remove(animator);
                return;
            }

            state.Elapsed += dt;
            float dur = Mathf.Max(0.05f, state.Clip.duration);

            if (state.Clip.events != null)
            {
                float norm = state.Clip.loop ? (state.Elapsed % dur) / dur : Mathf.Clamp01(state.Elapsed / dur);
                while (state.NextEventIndex < state.Clip.events.Length && norm >= state.Clip.events[state.NextEventIndex].time)
                {
                    state.OnEvent?.Invoke(state.Clip.events[state.NextEventIndex].functionName);
                    state.NextEventIndex++;
                }
            }

            if (!state.Clip.loop && state.Elapsed >= dur - 0.18f)
            {
                state.TargetWeight = 0f;
            }

            state.CurrentWeight = Mathf.MoveTowards(state.CurrentWeight, state.TargetWeight, state.FadeSpeed * dt);
            if (state.TargetWeight <= 0f && state.CurrentWeight <= 0.001f)
            {
                Active.Remove(animator);
                return;
            }

            float sampleTime = state.Clip.loop ? (state.Elapsed % dur) : Mathf.Min(state.Elapsed, dur);
            float fIdx = (sampleTime / dur) * Mathf.Max(0, state.Clip.frameCount - 1);
            int f0 = Mathf.Clamp(Mathf.FloorToInt(fIdx), 0, Mathf.Max(0, state.Clip.frameCount - 1));
            int f1 = Mathf.Clamp(f0 + 1, 0, Mathf.Max(0, state.Clip.frameCount - 1));
            float frac = fIdx - f0;

            foreach (BoneTrack track in state.Clip.tracks)
            {
                if (!state.Bones.TryGetValue(track.boneName, out Transform bone)) continue;
                if (!BoneChildMap.TryGetValue(track.boneName, out string childName)) continue;
                if (!state.Bones.TryGetValue(childName, out Transform child)) continue;
                if (track.dirs == null || track.dirs.Length < (f1 + 1) * 3) continue;

                int i0 = f0 * 3;
                int i1 = f1 * 3;
                var d0 = new Vector3(track.dirs[i0], track.dirs[i0 + 1], track.dirs[i0 + 2]);
                var d1 = new Vector3(track.dirs[i1], track.dirs[i1 + 1], track.dirs[i1 + 2]);
                Vector3 targetLocalDir = Vector3.Slerp(d0, d1, frac).normalized;
                if (targetLocalDir.sqrMagnitude < 0.001f) continue;

                Vector3 targetWorldDir = state.CharacterRoot.TransformDirection(targetLocalDir);
                Vector3 curWorldDir = (child.position - bone.position).normalized;
                if (curWorldDir.sqrMagnitude < 0.001f) continue;

                Quaternion aimDelta = Quaternion.FromToRotation(curWorldDir, targetWorldDir);
                Quaternion desiredWorldRot = aimDelta * bone.rotation;
                bone.rotation = Quaternion.Slerp(bone.rotation, desiredWorldRot, state.CurrentWeight);
            }
        }
    }

    [HarmonyPatch(typeof(CharacterAnimEvent))]
    internal static class PlayableAnimationPatches
    {
        [HarmonyPatch("CustomLateUpdate")]
        [HarmonyPostfix]
        private static void LateUpdatePostfix(CharacterAnimEvent __instance, Animator ___m_animator)
        {
            if (__instance == null) return;
            if (Player.m_localPlayer != null && __instance.GetComponentInParent<Player>() == Player.m_localPlayer)
            {
                PlayableAnimationDriver.Tick(Time.deltaTime);
            }
            if (___m_animator != null)
            {
                RuntimeBoneAnimationDriver.TickAndApply(___m_animator, Time.deltaTime);
            }
        }

        [HarmonyPatch("OnAnimatorIK")]
        [HarmonyPostfix]
        private static void OnAnimatorIKPostfix(Animator ___m_animator)
        {
            if (___m_animator == null) return;
            float w = Mathf.Max(
                PlayableAnimationDriver.GetActiveWeight(___m_animator),
                RuntimeBoneAnimationDriver.GetActiveWeight(___m_animator));
            if (w <= 0.001f) return;

            float keep = 1f - w;
            ___m_animator.SetLookAtWeight(keep);
            ___m_animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, keep);
            ___m_animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, keep);
            ___m_animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, keep);
            ___m_animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, keep);
        }

        [HarmonyPatch("OnAnimatorMove")]
        [HarmonyPrefix]
        private static bool OnAnimatorMovePrefix(Animator ___m_animator)
        {
            if (___m_animator == null) return true;
            float w = Mathf.Max(
                PlayableAnimationDriver.GetActiveWeight(___m_animator),
                RuntimeBoneAnimationDriver.GetActiveWeight(___m_animator));
            return w <= 0.01f;
        }
    }
}
"@
    Set-Content -Path (Join-Path $srcAssetsDir "PlayableAnimationDriver.cs") -Value $animDriverCode -Encoding UTF8
}

Write-Host "Scaffolding complete!" -ForegroundColor Green
Write-Host "Next steps:" -ForegroundColor Cyan
Write-Host "  cd '$targetDir'"
Write-Host "  .\build.ps1                 # Compile and deploy to $Profile profile"
Write-Host "  .\build.ps1 -Package        # Compile and bundle Thunderstore zip in dist/"
