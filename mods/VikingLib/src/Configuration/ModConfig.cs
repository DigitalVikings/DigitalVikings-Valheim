using BepInEx.Configuration;
using UnityEngine;
using VikingLib.Combat.Telemetry;

namespace VikingLib.Configuration
{
    public enum StaminaRegenMode
    {
        Vanilla = 0,
        Flat = 1,
        AlwaysOn = 2,
        Custom = 3
    }

    public static class ModConfig
    {
        // 01 - General
        public static ConfigEntry<bool> CustomTooltipEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> PersistStatusEffectsAcrossLogout { get; private set; } = null!;

        // 02 - Telemetry
        public static ConfigEntry<DamageLoggingMode> LoggingMode { get; private set; } = null!;
        public static ConfigEntry<DamageLogVerbosity> LogVerbosity { get; private set; } = null!;
        public static ConfigEntry<bool> LogShowStagger { get; private set; } = null!;
        public static ConfigEntry<bool> LogShowPush { get; private set; } = null!;
        public static ConfigEntry<bool> LogDropYields { get; private set; } = null!;

        // 03 - Status & Enemy HUD
        public static ConfigEntry<StaggerBarDisplayMode> EnemyStaggerBarMode { get; private set; } = null!;
        public static ConfigEntry<StaggerBarDisplayMode> EnemyStatusEffectsMode { get; private set; } = null!;
        public static ConfigEntry<bool> EnemyStatusEffectsShowText { get; private set; } = null!;
        public static ConfigEntry<bool> EnableCustomStatusEffectIcons { get; private set; } = null!;

        // 04 - VikingHub UI
        public static ConfigEntry<HubThemePreset> HubTheme { get; private set; } = null!;
        public static ConfigEntry<HubFontPreset> HubFont { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> HubToggleHotkey { get; private set; } = null!;
        public static ConfigEntry<bool> EnableBackdropBlur { get; private set; } = null!;
        public static ConfigEntry<bool> PauseInSingleplayer { get; private set; } = null!;
        public static event System.Action? OnHubAppearanceChanged;

        // 05 - Regeneration
        public static ConfigEntry<bool> ContinuousHealthRegenEnabled { get; private set; } = null!;
        public static ConfigEntry<float> HealthRegenCombatDelay { get; private set; } = null!;
        public static ConfigEntry<float> HealthRegenCombatCooldownMultiplier { get; private set; } = null!;
        public static ConfigEntry<StaminaRegenMode> StaminaRegenPreset { get; private set; } = null!;
        public static ConfigEntry<float> StaminaRegenBase { get; private set; } = null!;
        public static ConfigEntry<float> StaminaRegenLowMultiplier { get; private set; } = null!;
        public static ConfigEntry<float> StaminaRegenLockoutDelay { get; private set; } = null!;

        // 06 - Vigor
        internal const float DefaultBaseVigorCapacity = 7500f;
        internal const float DefaultFoodStaminaToVigorFactor = 150f;
        internal const float DefaultCircadianDrainPerDay = 0.08f;
        internal const float DefaultVigorRegenFloor = 0.50f;
        internal const float DefaultVigorRegenExponent = 0.25f;
        internal const float DefaultVigorMaxStaminaFloor = 0.50f;
        internal const float DefaultVigorMaxStaminaExponent = 0.25f;
        internal const float DefaultBedRestRecoveryPerSecond = 0.0125f;
        internal const float DefaultDeathVigorTax = 0.25f;

        public static ConfigEntry<bool> VigorEnabled { get; private set; } = null!;
        public static ConfigEntry<float> BaseVigorCapacity { get; private set; } = null!;
        public static ConfigEntry<float> FoodStaminaToVigorFactor { get; private set; } = null!;
        public static ConfigEntry<float> CircadianDrainPerDay { get; private set; } = null!;
        public static ConfigEntry<float> VigorRegenFloor { get; private set; } = null!;
        public static ConfigEntry<float> VigorRegenExponent { get; private set; } = null!;
        public static ConfigEntry<float> VigorMaxStaminaFloor { get; private set; } = null!;
        public static ConfigEntry<float> VigorMaxStaminaExponent { get; private set; } = null!;
        public static ConfigEntry<float> BedRestRecoveryPerSecond { get; private set; } = null!;
        public static ConfigEntry<float> DeathVigorTax { get; private set; } = null!;
        public static ConfigEntry<KeyCode> BedSetSpawnModifierKey { get; private set; } = null!;
        public static ConfigEntry<bool> ShowVigorHud { get; private set; } = null!;
        public static ConfigEntry<bool> ShowStaminaCapOverlay { get; private set; } = null!;
        public static ConfigEntry<bool> VigorHudUseCustomPosition { get; private set; } = null!;
        public static ConfigEntry<float> VigorHudPosX { get; private set; } = null!;
        public static ConfigEntry<float> VigorHudPosY { get; private set; } = null!;
        public static ConfigEntry<float> VigorHudScale { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            var orphanedEntries = ConfigHelper.GetOrphanedEntries(config);
            bool migratedAny = false;

            // -----------------------------------------------------------------
            // 01 - General
            // -----------------------------------------------------------------
            CustomTooltipEnabled = ConfigHelper.Bind(
                config,
                "01 - General",
                "CustomTooltipEnabled",
                false,
                "If true, replaces vanilla item tooltips with VikingLib's hammered-bronze tooltip layout. Defaults to false (vanilla-faithful).",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: false,
                legacySections: "1 - General"
            );

            PersistStatusEffectsAcrossLogout = ConfigHelper.Bind(
                config,
                "01 - General",
                "PersistStatusEffectsAcrossLogout",
                false,
                "If true, preserves active temporary status effects (Forsaken powers, meads, potions, and custom VikingLib buffs) across world logout and reconnection. Defaults to false (vanilla clears them).",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: false,
                legacySections: "1 - General"
            );

            // -----------------------------------------------------------------
            // 02 - Telemetry
            // -----------------------------------------------------------------
            LoggingMode = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "DamageLoggingMode",
                DamageLoggingMode.PlayerOnly,
                "Combat inspection logging mode. PlayerOnly logs all hits involving the local player to the BepInEx console. AllCombat logs all hits. Off disables logging with zero overhead.",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            LogVerbosity = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "DamageLogVerbosity",
                DamageLogVerbosity.Standard,
                "Controls how much detail is printed per combat log entry. Minimal = header, final taken damage, and triggered effects; Standard = weapon roll summary, per-layer Absorbed/Taken/Passed, and effects; Detailed = adds full roll pipeline steps, per-layer Kept vectors, and poise breakdown.",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            LogShowStagger = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "LogShowStagger",
                true,
                "If true, includes the Stagger channel in combat hit vectors and displays Poise & Stagger breakdowns in Detailed mode.",
                orphanedEntries,
                ref migratedAny,
                order: 85,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            LogShowPush = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "LogShowPush",
                false,
                "If true, includes the Push (knockback force) channel in weapon Base/Out lines and Defense Stack hit vectors.",
                orphanedEntries,
                ref migratedAny,
                order: 84,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            LogDropYields = ConfigHelper.Bind(
                config,
                "02 - Telemetry",
                "LogDropYields",
                true,
                "If true, logs extra drop yield calculations, bonus roll chances, and roll outcomes to the BepInEx console when items are dropped or gathered with an active yield multiplier.",
                orphanedEntries,
                ref migratedAny,
                order: 80,
                isAdminOnly: false,
                legacySections: "2 - Telemetry"
            );

            // -----------------------------------------------------------------
            // 03 - Status & Enemy HUD
            // -----------------------------------------------------------------
            EnemyStaggerBarMode = ConfigHelper.Bind(
                config,
                "03 - Status & Enemy HUD",
                "EnemyStaggerBarMode",
                StaggerBarDisplayMode.AllEnemies,
                "Controls the display of the amber poise bar under enemy and boss health bars in EnemyHud.",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: false,
                legacySections: new[] { "03 - HUD & Compendium", "05 - Stagger & Physical Triad", "5 - Stagger & Physical Triad" }
            );

            EnemyStatusEffectsMode = ConfigHelper.Bind(
                config,
                "03 - Status & Enemy HUD",
                "EnemyStatusEffectsMode",
                StaggerBarDisplayMode.AllEnemies,
                "Controls the display of active status effect chips (Bleed, Vulnerable, Crippled, Burning, etc.) under enemy and boss health bars in EnemyHud.",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: false,
                legacySections: new[] { "03 - HUD & Compendium", "06 - UI & Tooltips", "4 - UI & Tooltips" }
            );

            EnemyStatusEffectsShowText = ConfigHelper.Bind(
                config,
                "03 - Status & Enemy HUD",
                "EnemyStatusEffectsShowText",
                true,
                "If true, displays values and timers on enemy status effect chips (e.g. remaining bleed damage, vulnerable percent, burning duration).",
                orphanedEntries,
                ref migratedAny,
                order: 89,
                isAdminOnly: false,
                legacySections: new[] { "03 - HUD & Compendium", "06 - UI & Tooltips", "4 - UI & Tooltips" }
            );

            EnableCustomStatusEffectIcons = ConfigHelper.Bind(
                config,
                "03 - Status & Enemy HUD",
                "EnableCustomStatusEffectIcons",
                true,
                "If true, replaces status effect icons whenever a matching PNG exists in assets/status-icons or BepInEx/config/VikingLib/status-icons. Unmatched effects keep their original icon.",
                orphanedEntries,
                ref migratedAny,
                order: 85,
                isAdminOnly: false
            );

            EnableCustomStatusEffectIcons.SettingChanged += (_, _) =>
                VikingLib.StatusEffects.StatusEffectIconOverrideRegistry.ReapplyLive();

            // -----------------------------------------------------------------
            // 04 - VikingHub UI
            // -----------------------------------------------------------------
            HubTheme = ConfigHelper.Bind(
                config,
                "04 - VikingHub UI",
                "HubTheme",
                HubThemePreset.OakBronze,
                "Visual theme preset for the unified VikingHub UI. Hot-switches immediately while the Hub is open.",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: false,
                legacySections: "10 - VikingHub UI"
            );

            HubFont = ConfigHelper.Bind(
                config,
                "04 - VikingHub UI",
                "HubFont",
                HubFontPreset.Averia,
                "Typography font used across VikingHub UI panels. Defaults to Valheim's native Averia TMP font; hot-switches immediately.",
                orphanedEntries,
                ref migratedAny,
                order: 95,
                isAdminOnly: false,
                legacySections: "10 - VikingHub UI"
            );

            HubToggleHotkey = ConfigHelper.Bind(
                config,
                "04 - VikingHub UI",
                "HubToggleHotkey",
                new KeyboardShortcut(KeyCode.H),
                "Direct hotkey to toggle the unified VikingHub UI in-game.",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: false,
                legacySections: "10 - VikingHub UI"
            );

            EnableBackdropBlur = ConfigHelper.Bind(
                config,
                "04 - VikingHub UI",
                "EnableBackdropBlur",
                true,
                "Capture and softly blur the game world behind the VikingHub UI when opened.",
                orphanedEntries,
                ref migratedAny,
                order: 85,
                isAdminOnly: false,
                legacySections: "10 - VikingHub UI"
            );

            PauseInSingleplayer = ConfigHelper.Bind(
                config,
                "04 - VikingHub UI",
                "PauseInSingleplayer",
                true,
                "Pause the game in singleplayer while the VikingHub UI is open. Multiplayer sessions continue running normally.",
                orphanedEntries,
                ref migratedAny,
                order: 84,
                isAdminOnly: false,
                legacySections: "10 - VikingHub UI"
            );

            HubTheme.SettingChanged += (_, _) => OnHubAppearanceChanged?.Invoke();
            HubFont.SettingChanged += (_, _) => OnHubAppearanceChanged?.Invoke();

            // -----------------------------------------------------------------
            // 05 - Regeneration
            // -----------------------------------------------------------------
            ContinuousHealthRegenEnabled = ConfigHelper.Bind(
                config,
                "05 - Regeneration",
                "ContinuousHealthRegenEnabled",
                false,
                "If true, replaces Valheim's 10-second pulsed food heal with continuous per-frame health regeneration and the SE_Wounded combat regen delay. Defaults to false (vanilla 10s food pulse routed through VikingLib's HealthRegen stat).",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: true,
                legacySections: new[] { "04 - Character Stats", "4 - Character Stats" }
            );

            HealthRegenCombatDelay = ConfigHelper.Bind(
                config,
                "05 - Regeneration",
                "HealthRegenCombatDelay",
                15.0f,
                "Cooldown delay in seconds after taking direct physical or attacker combat damage during which continuous health regeneration is reduced (s).",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 60.0f),
                isAdminOnly: true,
                legacySections: new[] { "04 - Character Stats", "4 - Character Stats" }
            );

            HealthRegenCombatCooldownMultiplier = ConfigHelper.Bind(
                config,
                "05 - Regeneration",
                "HealthRegenCombatCooldownMultiplier",
                0.333f,
                "Fraction of health regeneration remaining while under the combat cooldown delay (0.333 = one third regen rate). Set to 0.0 to completely pause regen.",
                orphanedEntries,
                ref migratedAny,
                order: 89,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 1.0f),
                isAdminOnly: true,
                legacySections: new[] { "04 - Character Stats", "4 - Character Stats" }
            );

            StaminaRegenPreset = ConfigHelper.Bind(
                config,
                "05 - Regeneration",
                "StaminaRegenMode",
                StaminaRegenMode.Vanilla,
                "Stamina regeneration profile. Vanilla: (6.0 pts/s, 1.0x low-stamina bonus, 1.0s lockout). Flat: (9.0 pts/s, 0.0x low-stamina bonus, 1.0s lockout). AlwaysOn: (3.0 pts/s, 0.0x low-stamina bonus, 0.0s lockout). Custom: uses StaminaRegenBase, StaminaRegenLowMultiplier, and StaminaRegenLockoutDelay.",
                orphanedEntries,
                ref migratedAny,
                order: 80,
                isAdminOnly: true,
                legacySections: new[] { "04 - Character Stats", "4 - Character Stats" }
            );

            StaminaRegenBase = ConfigHelper.Bind(
                config,
                "05 - Regeneration",
                "StaminaRegenBase",
                6.0f,
                "Base stamina regeneration rate in pts/s (used when StaminaRegenMode = Custom; vanilla is 6.0 pts/s).",
                orphanedEntries,
                ref migratedAny,
                order: 75,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 30.0f),
                isAdminOnly: true,
                legacySections: new[] { "04 - Character Stats", "4 - Character Stats" }
            );

            StaminaRegenLowMultiplier = ConfigHelper.Bind(
                config,
                "05 - Regeneration",
                "StaminaRegenLowMultiplier",
                1.0f,
                "Extra stamina regeneration multiplier when stamina is empty (x; used when StaminaRegenMode = Custom). 0.0 = flat regen at all stamina levels; 1.0 = vanilla 2x regen at 0% stamina.",
                orphanedEntries,
                ref migratedAny,
                order: 74,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 3.0f),
                isAdminOnly: true,
                legacySections: new[] { "04 - Character Stats", "4 - Character Stats" }
            );

            StaminaRegenLockoutDelay = ConfigHelper.Bind(
                config,
                "05 - Regeneration",
                "StaminaRegenLockoutDelay",
                1.0f,
                "Lockout delay in seconds after spending stamina before regeneration resumes (s; used when StaminaRegenMode = Custom). 0.0 = always ticks with no lockout; 1.0 = vanilla.",
                orphanedEntries,
                ref migratedAny,
                order: 73,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 5.0f),
                isAdminOnly: true,
                legacySections: new[] { "04 - Character Stats", "4 - Character Stats" }
            );

            // -----------------------------------------------------------------
            // 06 - Vigor
            // -----------------------------------------------------------------
            VigorEnabled = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "Enabled",
                false,
                "Master toggle for the Vigor long-term stamina system and two-step bed resting. Defaults to false (vanilla-faithful).",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            BaseVigorCapacity = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "BaseVigorCapacity",
                DefaultBaseVigorCapacity,
                "Unfed base Vigor Capacity in stamina points (total regenerated short-term stamina to deplete Vigor from 100% to 0%).",
                orphanedEntries,
                ref migratedAny,
                order: 70,
                acceptableValues: new AcceptableValueRange<float>(100f, 50000f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            FoodStaminaToVigorFactor = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "FoodStaminaToVigorFactor",
                DefaultFoodStaminaToVigorFactor,
                "Vigor Capacity points added per 1 point of active food stamina (with defaults, ~2-3 active days well-fed and longer late-game).",
                orphanedEntries,
                ref migratedAny,
                order: 68,
                acceptableValues: new AcceptableValueRange<float>(0f, 500f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            CircadianDrainPerDay = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "CircadianDrainPerDay",
                DefaultCircadianDrainPerDay,
                "Passive Vigor fraction drained per full Valheim day while awake (0.0 to 1.0, e.g. 0.08 = 8%/day).",
                orphanedEntries,
                ref migratedAny,
                order: 65,
                acceptableValues: new AcceptableValueRange<float>(0f, 1f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            VigorRegenFloor = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorRegenFloor",
                DefaultVigorRegenFloor,
                "Minimum stamina regeneration multiplier at 0% Vigor (alpha in alpha + (1 - alpha) * x^beta).",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                acceptableValues: new AcceptableValueRange<float>(0.05f, 1f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            VigorRegenExponent = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorRegenExponent",
                DefaultVigorRegenExponent,
                "Curve exponent (beta) shaping how stamina regeneration tapers as Vigor drops (lower values keep regen higher until low Vigor).",
                orphanedEntries,
                ref migratedAny,
                order: 59,
                acceptableValues: new AcceptableValueRange<float>(0.1f, 3f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            VigorMaxStaminaFloor = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorMaxStaminaFloor",
                DefaultVigorMaxStaminaFloor,
                "Minimum Max Stamina multiplier at 0% Vigor (1.0 disables max-stamina capping).",
                orphanedEntries,
                ref migratedAny,
                order: 55,
                acceptableValues: new AcceptableValueRange<float>(0.1f, 1f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            VigorMaxStaminaExponent = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorMaxStaminaExponent",
                DefaultVigorMaxStaminaExponent,
                "Curve exponent (beta) shaping how Max Stamina tapers as Vigor drops (lower values keep Max Stamina higher until low Vigor).",
                orphanedEntries,
                ref migratedAny,
                order: 54,
                acceptableValues: new AcceptableValueRange<float>(0.1f, 3f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            BedRestRecoveryPerSecond = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "BedRestRecoveryPerSecond",
                DefaultBedRestRecoveryPerSecond,
                "Vigor fraction recovered per second while lying awake in a bed (fraction/s, e.g. 0.0125 = 1.25%/s).",
                orphanedEntries,
                ref migratedAny,
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(0f, 0.25f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            DeathVigorTax = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "DeathVigorTax",
                DefaultDeathVigorTax,
                "Vigor fraction lost on death (never restores Vigor).",
                orphanedEntries,
                ref migratedAny,
                order: 45,
                acceptableValues: new AcceptableValueRange<float>(0f, 1f),
                isAdminOnly: true,
                legacySections: "11 - Vigor"
            );

            BedSetSpawnModifierKey = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "BedSetSpawnModifierKey",
                KeyCode.LeftAlt,
                "Modifier key held with Use (E) on a bed to claim or set spawn point (LeftAlt also accepts RightAlt; LeftShift also accepts RightShift).",
                orphanedEntries,
                ref migratedAny,
                order: 30,
                isAdminOnly: false,
                legacySections: "11 - Vigor"
            );

            ShowVigorHud = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "ShowVigorHud",
                true,
                "Show the independent Vigor HUD bar near the minimap.",
                orphanedEntries,
                ref migratedAny,
                order: 25,
                isAdminOnly: false,
                legacySections: "11 - Vigor"
            );

            ShowStaminaCapOverlay = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "ShowStaminaCapOverlay",
                false,
                "Show the darkened Vigor-exhaustion cap overlay on the stamina bar when Max Stamina is reduced.",
                orphanedEntries,
                ref migratedAny,
                order: 24,
                isAdminOnly: false,
                legacySections: "11 - Vigor"
            );

            VigorHudUseCustomPosition = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorHudUseCustomPosition",
                false,
                "Override automatic below-minimap anchoring with custom X/Y coordinates.",
                orphanedEntries,
                ref migratedAny,
                order: 20,
                isAdminOnly: false,
                legacySections: "11 - Vigor"
            );

            VigorHudPosX = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorHudPosX",
                -30f,
                "Custom top-right anchored X offset in pixels for the Vigor HUD bar.",
                orphanedEntries,
                ref migratedAny,
                order: 19,
                isAdminOnly: false,
                legacySections: "11 - Vigor"
            );

            VigorHudPosY = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorHudPosY",
                -242f,
                "Custom top-right anchored Y offset in pixels for the Vigor HUD bar.",
                orphanedEntries,
                ref migratedAny,
                order: 18,
                isAdminOnly: false,
                legacySections: "11 - Vigor"
            );

            VigorHudScale = ConfigHelper.Bind(
                config,
                "06 - Vigor",
                "VigorHudScale",
                1.0f,
                "Visual scale multiplier for the Vigor HUD bar.",
                orphanedEntries,
                ref migratedAny,
                order: 17,
                acceptableValues: new AcceptableValueRange<float>(0.5f, 2.0f),
                isAdminOnly: false,
                legacySections: "11 - Vigor"
            );

            VigorEnabled.SettingChanged += (_, _) => VikingLib.Vigor.VigorManager.OnConfigChanged();
            BaseVigorCapacity.SettingChanged += (_, _) => VikingLib.Vigor.VigorManager.OnConfigChanged();
            FoodStaminaToVigorFactor.SettingChanged += (_, _) => VikingLib.Vigor.VigorManager.OnConfigChanged();
            VigorRegenFloor.SettingChanged += (_, _) => VikingLib.Vigor.VigorManager.OnConfigChanged();
            VigorRegenExponent.SettingChanged += (_, _) => VikingLib.Vigor.VigorManager.OnConfigChanged();
            VigorMaxStaminaFloor.SettingChanged += (_, _) => VikingLib.Vigor.VigorManager.OnConfigChanged();
            VigorMaxStaminaExponent.SettingChanged += (_, _) => VikingLib.Vigor.VigorManager.OnConfigChanged();

            // Strip removed deprecated sections and keys after migrating retained entries
            ConfigHelper.PurgeOrphanedSections(
                orphanedEntries,
                ref migratedAny,
                "03 - Combat Defaults", "3 - Combat Defaults",
                "03 - HUD & Compendium",
                "04 - Character Stats", "4 - Character Stats",
                "05 - Stagger & Physical Triad", "5 - Stagger & Physical Triad",
                "06 - UI & Tooltips", "4 - UI & Tooltips",
                "09 - UI & Compendium", "9 - UI & Auga Integration", "09 - UI & Auga Integration",
                "10 - VikingHub UI",
                "11 - Vigor"
            );

            ConfigHelper.PurgeOrphanedKeys(
                orphanedEntries,
                ref migratedAny,
                ("01 - General", "Enabled"),
                ("01 - General", "EnableCharacterStats"),
                ("01 - General", "TooltipExpandKey"),
                ("01 - General", "TooltipExpandBehavior"),
                ("02 - Telemetry", "DamageLogFormat"),
                ("02 - Telemetry", "ShowCombatChatFeedback"),
                ("04 - VikingHub UI", "EnableLayoutValidator")
            );

            ConfigHelper.SaveIfMigrated(config, migratedAny);
        }
    }

    /// <summary>
    /// Governs how multi-target damage falloff is computed.
    /// </summary>
    public enum CleaveScalingMode
    {
        Continuous,
        Geometric,
        Vanilla
    }

    /// <summary>
    /// Governs the mathematical armor mitigation model used in Phase 3 (Mitigation).
    /// </summary>
    public enum ArmorMitigationModel
    {
        LinearEHP,
        VanillaPiecewise
    }

    /// <summary>
    /// Governs the block damage absorption formula inside VikingLib's BlockingToolLayer.
    /// </summary>
    public enum BlockMitigationModel
    {
        Linear = 0,
        VanillaPiecewise = 1
    }

    /// <summary>
    /// Governs the display of enemy HUD bars and status effect chips.
    /// </summary>
    public enum StaggerBarDisplayMode
    {
        AllEnemies,
        BossesOnly,
        Off
    }

    /// <summary>
    /// Governs the stacking and refresh behavior of bleeding status effect slices.
    /// </summary>
    public enum BleedRefreshModel
    {
        Independent,
        SeverityGatedRefresh
    }

    /// <summary>
    /// Governs how poison damage-over-time effects stack and expire inside VikingLib.
    /// </summary>
    public enum PoisonModel
    {
        VanillaStrongestWins = 0,
        MultiSliceStacking = 1
    }

    /// <summary>
    /// Visual theme preset for the unified VikingHub UI.
    /// </summary>
    public enum HubThemePreset
    {
        OakBronze,
        BasicPrototype
    }

    /// <summary>
    /// Font preset for the unified VikingHub UI.
    /// </summary>
    public enum HubFontPreset
    {
        Averia,
        LiberationSans
    }
}
