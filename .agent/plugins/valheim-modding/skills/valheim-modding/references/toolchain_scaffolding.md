# Valheim Toolchain, Scaffolding & Packaging Reference

This guide covers SDK-style project setup, machine-independent environment properties, build automation, Thunderstore packaging, and Jötunn configuration synchronization.

---

## 1. SDK-Style Project Structure

Mods target `.NET Standard 2.1` with C# 11:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>11.0</LangVersion>
    <Nullable>enable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <AssemblyName>MyMod</AssemblyName>
    <RootNamespace>MyMod</RootNamespace>
  </PropertyGroup>

  <!-- Gitignored local machine paths -->
  <Import Project="Environment.props" Condition="Exists('Environment.props')" />

  <ItemGroup>
    <Reference Include="assembly_valheim">
      <HintPath>$(ValheimPath)\valheim_Data\Managed\assembly_valheim.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="assembly_guiutils">
      <HintPath>$(ValheimPath)\valheim_Data\Managed\assembly_guiutils.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine">
      <HintPath>$(ValheimPath)\valheim_Data\Managed\UnityEngine.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>$(ValheimPath)\valheim_Data\Managed\UnityEngine.CoreModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>
</Project>
```

### CS0579 Duplicate Attributes Guard
SDK-style projects compile all `**/*.cs` files recursively. Never leave nested `bin/` or `obj/` directories inside the source tree.

---

## 2. Machine-Independent Paths (`Environment.props`)

Never commit machine-specific paths to git. Use a local `Environment.props` supporting both Gale and r2modman:
```xml
<Project>
  <PropertyGroup>
    <ValheimPath>C:\Program Files (x86)\Steam\steamapps\common\Valheim</ValheimPath>

    <!-- Mod manager: Gale or r2modman -->
    <ModManager>Gale</ModManager>

    <!-- Active profile name for automatic test deployment -->
    <Profile>VanillaPlus-DEV</Profile>

    <!-- Deployment directory -->
    <ProfilePluginsDir Condition="'$(ModManager)' == 'Gale'">$(APPDATA)\com.kesomannen.gale\valheim\profiles\$(Profile)\BepInEx\plugins</ProfilePluginsDir>
    <ProfilePluginsDir Condition="'$(ModManager)' != 'Gale'">$(APPDATA)\r2modmanPlus-local\Valheim\profiles\$(Profile)\BepInEx\plugins</ProfilePluginsDir>
    <DeployPath>$(ProfilePluginsDir)\$(AssemblyName)</DeployPath>
  </PropertyGroup>
</Project>
```

---

## 3. Autonomous Mod Scaffolding (`scaffold-mod.ps1`)

Generate a new mod repository with one command:
```powershell
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\scaffold-mod.ps1" `
    -ModName "SailingTweaks" `
    -Author "DigitalVikings" `
    -DestinationPath "." `
    -ModManager "Gale" `
    -Profile "VanillaPlus-DEV" `
    -WithAssets `
    -WithAnimations
```
Generates `.csproj` (including automatic `assets/` dev-profile deployment), `Environment.props`, `Plugin.cs`, `manifest.json`, default `icon.png`, `README.md`, `build.ps1`, and optional `src/Assets/ModAssetLoader.cs` + `PlayableAnimationDriver.cs`. See [Headless Asset & Animation Pipeline](asset_and_animation_pipeline.md) for Blender + Unity `6000.0.75f1` `.bundle` compilation.

---

## 4. Build Automation (`build.ps1`)

```powershell
# Incremental build and deploy to DEV profile
.\build.ps1

# Clean rebuild
.\build.ps1 -Rebuild

# Package Thunderstore zip with changelog assembly
.\build.ps1 -Package
```

---

## 5. BepInEx Configuration Architecture & Server-Authoritative Sync (Jötunn)

Lock balance-critical settings to server admins and maintain clean, deterministic layouts:
```csharp
using BepInEx.Configuration;

public static ConfigEntry<bool> SystemEnabled;
public static ConfigEntry<float> DamageMultiplier;

private void CreateConfigValues()
{
    // 1. Sequential two-digit numbering & deterministic order (Order = 100 for master toggle)
    SystemEnabled = Config.Bind(
        "01 - General",
        "EnableCombatOverhaul",
        true,
        new ConfigDescription(
            "Master toggle enabling or disabling combat overhaul mechanics.",
            null,
            new ConfigurationManagerAttributes { Order = 100, IsAdminOnly = true }
        )
    );

    // 2. Numerical tunables with explicit units and secondary order (Order = 70 .. 10)
    DamageMultiplier = Config.Bind(
        "02 - Combat Tuning",
        "DamageMultiplier",
        1.0f,
        new ConfigDescription(
            "Global combat damage scaling factor (1.0 = 100% baseline).",
            new AcceptableValueRange<float>(0.1f, 5.0f),
            new ConfigurationManagerAttributes { Order = 50, IsAdminOnly = true }
        )
    );
}

// 3. Lossless legacy migration when refactoring section or key names
private static ConfigEntry<T> BindWithMigration<T>(
    ConfigFile config,
    string newSection,
    string newKey,
    T defaultValue,
    ConfigDescription description,
    string? legacySection = null,
    string? legacyKey = null)
{
    T resolvedValue = defaultValue;

    // Check legacy section / key before registering new entry
    if (legacySection != null && legacyKey != null)
    {
        var legacyDefinition = new ConfigDefinition(legacySection, legacyKey);
        if (config.TryGetEntry<T>(legacyDefinition, out var legacyEntry))
        {
            resolvedValue = legacyEntry.Value;
            config.Remove(legacyDefinition);
        }
    }

    return config.Bind(newSection, newKey, resolvedValue, description);
}
```

### Invariants:
- **Two-Digit Sections**: Zero-padded sequential numbering (`[01 - General]`, `[02 - Mechanics]`). No unstructured headers or gaps.
- **Deterministic Ordering**: `Order = 100` (master category/feature toggles), `Order = 90..80` (sub-feature toggles), `Order = 70..10` (multipliers/thresholds/offsets).
- **Character Sanitization**: Never include `= \n \t \ " ' [ ]` in section headers or config keys.
- **Explicit Units**: Always declare units (`%`, `s`, `m`, `m/s`, `HP`, `°C`) in description text.
- **Server Sync**: Mark gameplay-affecting settings with `IsAdminOnly = true`. Jötunn automatically synchronizes them from dedicated servers upon client connection.
