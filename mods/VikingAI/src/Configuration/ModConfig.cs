using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;

namespace VikingAI.Configuration
{
    public static class ModConfig
    {
        // 01 - General & Navigation
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> EnableUnifiedNavGraph { get; private set; } = null!;
        public static ConfigEntry<bool> EnableTileSeamCostFix { get; private set; } = null!;
        public static ConfigEntry<float> TileSeamCostModifier { get; private set; } = null!;
        public static ConfigEntry<int> MaxAsyncTileBuildsPerTick { get; private set; } = null!;

        // 02 - Locomotion & Followers
        public static ConfigEntry<bool> EnableContextSteering { get; private set; } = null!;
        public static ConfigEntry<bool> EnableCrowdSeparation { get; private set; } = null!;
        public static ConfigEntry<bool> EnableFollowerFormations { get; private set; } = null!;
        public static ConfigEntry<bool> EnablePlayerYieldOnApproach { get; private set; } = null!;
        public static ConfigEntry<float> DoorAutoCloseDelay { get; private set; } = null!;

        // 03 - Vanilla Enemy Behavior (Opt-In/Out)
        public static ConfigEntry<bool> VanillaEnemiesUsePackTokens { get; private set; } = null!;
        public static ConfigEntry<float> MaxSimultaneousAttackTokens { get; private set; } = null!;
        public static ConfigEntry<bool> VanillaHumanoidsStrafeInCombat { get; private set; } = null!;
        public static ConfigEntry<bool> VanillaEnemiesJumpLedges { get; private set; } = null!;
        public static ConfigEntry<bool> VanillaEnemiesBreachWeakWalls { get; private set; } = null!;
        public static ConfigEntry<bool> VanillaEnemiesUseSensoryEngine { get; private set; } = null!;

        // 04 - Sensory & Stealth Engine
        public static ConfigEntry<bool> EnableSensoryPerceptionEngine { get; private set; } = null!;
        public static ConfigEntry<float> VisionConeHalfAngle { get; private set; } = null!;
        public static ConfigEntry<float> MaxVisualRange { get; private set; } = null!;
        public static ConfigEntry<float> MaxHearingRange { get; private set; } = null!;
        public static ConfigEntry<float> SuspicionGainRate { get; private set; } = null!;
        public static ConfigEntry<float> AlertGainRate { get; private set; } = null!;
        public static ConfigEntry<float> DetectionDecayRate { get; private set; } = null!;
        public static ConfigEntry<float> SearchDurationSeconds { get; private set; } = null!;

        // 05 - Virtual Simulation
        public static ConfigEntry<bool> EnableUnloadedZoneSimulation { get; private set; } = null!;
        public static ConfigEntry<bool> EnableFollowerPortalTransit { get; private set; } = null!;
        public static ConfigEntry<float> VirtualTickIntervalSeconds { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            var orphanedEntries = GetOrphanedEntries(config);
            bool migratedAny = false;

            // 01 - General & Navigation
            ModEnabled = Bind(
                config, "01 - General & Navigation", "Enabled", true,
                "Master switch to enable or disable all features of VikingAI.",
                orphanedEntries, ref migratedAny,
                order: 100, isAdminOnly: true,
                legacySections: "1 - General & Navigation");

            EnableUnifiedNavGraph = Bind(
                config, "01 - General & Navigation", "EnableUnifiedNavGraph", true,
                "Enables the 2.5D clearance navigation graph overlay for door traversal, ledge jumping, and siege breach costing.",
                orphanedEntries, ref migratedAny,
                order: 90, isAdminOnly: true,
                legacySections: "1 - General & Navigation");

            EnableTileSeamCostFix = Bind(
                config, "01 - General & Navigation", "EnableTileSeamCostFix", true,
                "Reduces vanilla Pathfinding's 10x tile-border link penalty so creatures cross 32m tile boundaries without zig-zagging.",
                orphanedEntries, ref migratedAny,
                order: 80, isAdminOnly: true,
                legacySections: "1 - General & Navigation");

            TileSeamCostModifier = Bind(
                config, "01 - General & Navigation", "TileSeamCostModifier", 1.2f,
                "Traversal cost multiplier for 32m tile boundary links (vanilla default is 10.0).",
                orphanedEntries, ref migratedAny,
                order: 70, acceptableValues: new AcceptableValueRange<float>(1.0f, 10.0f), isAdminOnly: true,
                legacySections: "1 - General & Navigation");

            MaxAsyncTileBuildsPerTick = Bind(
                config, "01 - General & Navigation", "MaxAsyncTileBuildsPerTick", 3,
                "Maximum number of stale NavMesh tiles processed when multiple agent sizes are active simultaneously.",
                orphanedEntries, ref migratedAny,
                order: 60, acceptableValues: new AcceptableValueRange<int>(1, 8), isAdminOnly: true,
                legacySections: "1 - General & Navigation");

            // 02 - Locomotion & Followers
            EnableContextSteering = Bind(
                config, "02 - Locomotion & Followers", "EnableContextSteering", true,
                "Enables the 16-direction context steering pipeline, eliminating sharp turn-stutter and doorway clipping.",
                orphanedEntries, ref migratedAny,
                order: 100, isAdminOnly: true,
                legacySections: "2 - Locomotion & Followers");

            EnableCrowdSeparation = Bind(
                config, "02 - Locomotion & Followers", "EnableCrowdSeparation", true,
                "Applies local spatial-hash separation forces so packs and followers do not collapse into a single overlapping collider.",
                orphanedEntries, ref migratedAny,
                order: 90, isAdminOnly: true,
                legacySections: "2 - Locomotion & Followers");

            EnableFollowerFormations = Bind(
                config, "02 - Locomotion & Followers", "EnableFollowerFormations", true,
                "Distributes tamed followers and companions into polar formation slots behind the player instead of converging on one point.",
                orphanedEntries, ref migratedAny,
                order: 80, isAdminOnly: true,
                legacySections: "2 - Locomotion & Followers");

            EnablePlayerYieldOnApproach = Bind(
                config, "02 - Locomotion & Followers", "EnablePlayerYieldOnApproach", true,
                "Causes tamed animals and friendly NPCs to step laterally aside when the player walks toward them in hallways or doorways.",
                orphanedEntries, ref migratedAny,
                order: 70, isAdminOnly: true,
                legacySections: "2 - Locomotion & Followers");

            DoorAutoCloseDelay = Bind(
                config, "02 - Locomotion & Followers", "DoorAutoCloseDelay", 2.0f,
                "Seconds after passing through a doorway before an NPC or companion automatically closes the door behind them.",
                orphanedEntries, ref migratedAny,
                order: 60, acceptableValues: new AcceptableValueRange<float>(0.5f, 10.0f), isAdminOnly: true,
                legacySections: "2 - Locomotion & Followers");

            // 03 - Vanilla Enemy Behavior (Opt-In/Out)
            VanillaEnemiesUsePackTokens = Bind(
                config, "03 - Vanilla Enemy Behavior", "VanillaEnemiesUsePackTokens", false,
                "If enabled, vanilla hostile creatures coordinate attacks via Attack Tokens and flanking rings instead of independent random circling.",
                orphanedEntries, ref migratedAny,
                order: 100, isAdminOnly: true,
                legacySections: "3 - Vanilla Enemy Behavior");

            MaxSimultaneousAttackTokens = Bind(
                config, "03 - Vanilla Enemy Behavior", "MaxSimultaneousAttackTokens", 2.5f,
                "Maximum simultaneous melee attack token budget per targeted player (Humanoid = 1.0, Large/Troll = 1.5).",
                orphanedEntries, ref migratedAny,
                order: 90, acceptableValues: new AcceptableValueRange<float>(1.0f, 8.0f), isAdminOnly: true,
                legacySections: "3 - Vanilla Enemy Behavior");

            VanillaHumanoidsStrafeInCombat = Bind(
                config, "03 - Vanilla Enemy Behavior", "VanillaHumanoidsStrafeInCombat", false,
                "If enabled, vanilla humanoid enemies (Skeletons, Draugr, Fulings) lock their facing onto the target and strafe/backstep in combat.",
                orphanedEntries, ref migratedAny,
                order: 80, isAdminOnly: true,
                legacySections: "3 - Vanilla Enemy Behavior");

            VanillaEnemiesJumpLedges = Bind(
                config, "03 - Vanilla Enemy Behavior", "VanillaEnemiesJumpLedges", false,
                "If enabled, agile vanilla creatures can jump up 0.4m-1.6m ledges when a player perches on a rock or step.",
                orphanedEntries, ref migratedAny,
                order: 70, isAdminOnly: true,
                legacySections: "3 - Vanilla Enemy Behavior");

            VanillaEnemiesBreachWeakWalls = Bind(
                config, "03 - Vanilla Enemy Behavior", "VanillaEnemiesBreachWeakWalls", false,
                "If enabled, raiding/hostile creatures evaluate structural HP/DPS breach costs to focus on weak doors/walls when sealed out.",
                orphanedEntries, ref migratedAny,
                order: 60, isAdminOnly: true,
                legacySections: "3 - Vanilla Enemy Behavior");

            VanillaEnemiesUseSensoryEngine = Bind(
                config, "03 - Vanilla Enemy Behavior", "VanillaEnemiesUseSensoryEngine", false,
                "If enabled, vanilla wild creatures use the 4-stage physical sun/shadow, foliage cover, and sound investigation stealth model.",
                orphanedEntries, ref migratedAny,
                order: 50, isAdminOnly: true,
                legacySections: "3 - Vanilla Enemy Behavior");

            // 04 - Sensory & Stealth Engine
            EnableSensoryPerceptionEngine = Bind(
                config, "04 - Sensory & Stealth Engine", "EnableSensoryPerceptionEngine", true,
                "Master switch for the Character-to-Character sensory perception, sunlight/shadow raycast, and foliage concealment engine.",
                orphanedEntries, ref migratedAny,
                order: 100, isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            VisionConeHalfAngle = Bind(
                config, "04 - Sensory & Stealth Engine", "VisionConeHalfAngle", 60.0f,
                "Half-angle in degrees of an unalerted agent's forward vision cone (60 = 120-degree cone).",
                orphanedEntries, ref migratedAny,
                order: 90, acceptableValues: new AcceptableValueRange<float>(15.0f, 180.0f), isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            MaxVisualRange = Bind(
                config, "04 - Sensory & Stealth Engine", "MaxVisualRange", 40.0f,
                "Maximum distance in meters at which an agent can visually spot a target under full illumination.",
                orphanedEntries, ref migratedAny,
                order: 80, acceptableValues: new AcceptableValueRange<float>(10.0f, 100.0f), isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            MaxHearingRange = Bind(
                config, "04 - Sensory & Stealth Engine", "MaxHearingRange", 25.0f,
                "Maximum omnidirectional distance in meters at which an agent can hear movement and equipment noise.",
                orphanedEntries, ref migratedAny,
                order: 70, acceptableValues: new AcceptableValueRange<float>(5.0f, 80.0f), isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            SuspicionGainRate = Bind(
                config, "04 - Sensory & Stealth Engine", "SuspicionGainRate", 2.5f,
                "Detection gained per second when a target is heard or faintly glimpsed.",
                orphanedEntries, ref migratedAny,
                order: 60, acceptableValues: new AcceptableValueRange<float>(0.1f, 10.0f), isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            AlertGainRate = Bind(
                config, "04 - Sensory & Stealth Engine", "AlertGainRate", 3.0f,
                "Detection gained per second when a target is clearly seen inside the vision cone.",
                orphanedEntries, ref migratedAny,
                order: 50, acceptableValues: new AcceptableValueRange<float>(0.1f, 10.0f), isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            DetectionDecayRate = Bind(
                config, "04 - Sensory & Stealth Engine", "DetectionDecayRate", 0.5f,
                "Detection lost per second when a target breaks both line of sight and hearing.",
                orphanedEntries, ref migratedAny,
                order: 40, acceptableValues: new AcceptableValueRange<float>(0.05f, 5.0f), isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            SearchDurationSeconds = Bind(
                config, "04 - Sensory & Stealth Engine", "SearchDurationSeconds", 8.0f,
                "Seconds an investigating or searching agent inspects the last known target position before returning to idle.",
                orphanedEntries, ref migratedAny,
                order: 30, acceptableValues: new AcceptableValueRange<float>(2.0f, 60.0f), isAdminOnly: true,
                legacySections: "4 - Sensory & Stealth Engine");

            // 05 - Virtual Simulation
            EnableUnloadedZoneSimulation = Bind(
                config, "05 - Virtual Simulation", "EnableUnloadedZoneSimulation", true,
                "Enables 1 Hz ZDO simulation and deterministic catch-up for registered settlement NPCs and patrols in unloaded zones.",
                orphanedEntries, ref migratedAny,
                order: 100, isAdminOnly: true,
                legacySections: "5 - Virtual Simulation");

            EnableFollowerPortalTransit = Bind(
                config, "05 - Virtual Simulation", "EnableFollowerPortalTransit", true,
                "Automatically brings active party companions (with CanTraversePortals enabled on their profile) through portals and dungeon transitions.",
                orphanedEntries, ref migratedAny,
                order: 90, isAdminOnly: true,
                legacySections: "5 - Virtual Simulation");

            VirtualTickIntervalSeconds = Bind(
                config, "05 - Virtual Simulation", "VirtualTickIntervalSeconds", 1.0f,
                "Interval in seconds between background ZDO ticks for unloaded virtual agents.",
                orphanedEntries, ref migratedAny,
                order: 80, acceptableValues: new AcceptableValueRange<float>(0.25f, 10.0f), isAdminOnly: true,
                legacySections: "5 - Virtual Simulation");

            if (migratedAny)
            {
                config.Save();
            }
        }

        private static Dictionary<ConfigDefinition, string>? GetOrphanedEntries(ConfigFile config)
        {
            if (config == null) return null;

            try
            {
                var getter = AccessTools.PropertyGetter(typeof(ConfigFile), "OrphanedEntries");
                return getter?.Invoke(config, null) as Dictionary<ConfigDefinition, string>;
            }
            catch
            {
                return null;
            }
        }

        private static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            Dictionary<ConfigDefinition, string>? orphanedEntries,
            ref bool migratedAny,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false,
            params string[] legacySections)
        {
            var tags = new global::ConfigurationManagerAttributes
            {
                Order = order,
                Category = section,
                IsAdminOnly = isAdminOnly
            };
            var configDesc = new ConfigDescription(description, acceptableValues, tags);
            var entry = config.Bind(section, key, defaultValue, configDesc);

            if (orphanedEntries != null && legacySections != null && legacySections.Length > 0)
            {
                foreach (var legacySection in legacySections)
                {
                    if (string.IsNullOrEmpty(legacySection)) continue;

                    var legacyDef = new ConfigDefinition(legacySection, key);
                    if (orphanedEntries.TryGetValue(legacyDef, out string rawValue))
                    {
                        try
                        {
                            T migratedValue = TomlTypeConverter.ConvertToValue<T>(rawValue);
                            entry.Value = migratedValue;
                            orphanedEntries.Remove(legacyDef);
                            migratedAny = true;
                        }
                        catch (Exception ex)
                        {
                            VikingAIPlugin.Log?.LogWarning(
                                $"[VikingAI] Failed to migrate config '{legacySection}.{key}' -> '{section}.{key}': {ex.Message}");
                        }
                        break;
                    }
                }
            }

            return entry;
        }
    }
}
