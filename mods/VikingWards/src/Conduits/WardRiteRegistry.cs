using System;
using System.Collections.Generic;
using VikingWards.Configuration;

namespace VikingWards.Conduits
{
    public static class WardRiteRegistry
    {
        private static readonly Dictionary<string, WardRiteDefinition> _byId = new();
        private static readonly Dictionary<DeityType, List<WardRiteDefinition>> _byDeity = new();
        private static readonly Dictionary<DeityType, string[]> _baselineQoL = new()
        {
            [DeityType.Odin] = new[] { "ChestVisibility" },
            [DeityType.Thor] = new[] { "AutoRepairGear" },
            [DeityType.Freya] = Array.Empty<string>(),
            [DeityType.Heimdall] = new[] { "QuickStack", "Restock" },
            [DeityType.Tyr] = new[] { "AutoRepairGear" }
        };

        static WardRiteRegistry()
        {
            RegisterOdin();
            RegisterThor();
            RegisterFreya();
            RegisterHeimdall();
            RegisterTyr();
        }

        private static void Register(WardRiteDefinition def)
        {
            _byId[def.Id] = def;
            if (!_byDeity.TryGetValue(def.Deity, out var list))
            {
                list = new List<WardRiteDefinition>();
                _byDeity[def.Deity] = list;
            }
            list.Add(def);
        }

        public static WardRiteDefinition? GetById(string id)
        {
            _byId.TryGetValue(id, out var def);
            return def;
        }

        public static IReadOnlyList<WardRiteDefinition> GetForDeity(DeityType deity)
        {
            if (_byDeity.TryGetValue(deity, out var list))
            {
                return list;
            }
            return Array.Empty<WardRiteDefinition>();
        }

        public static IReadOnlyList<string> GetBaselineQoLFeatures(DeityType deity)
        {
            if (_baselineQoL.TryGetValue(deity, out var features))
            {
                return features;
            }
            return Array.Empty<string>();
        }

        private static void RegisterOdin()
        {
            Register(new WardRiteDefinition("odin_t1", DeityType.Odin, 1, "Mimir's Insight", "ᚩ", "defeated_eikthyr",
                () => $"XP Efficiency increases to +{ModConfig.GetOdinXpEfficiency(1):F0}% inside the ward."));

            Register(new WardRiteDefinition("odin_t2", DeityType.Odin, 2, "Hugin's Sight", "ᚱ", "defeated_gdking",
                () => $"XP Efficiency increases to +{ModConfig.GetOdinXpEfficiency(2):F0}%. Unlocks Chest Search Highlight.",
                "ChestSearchHighlight"));

            Register(new WardRiteDefinition("odin_t3", DeityType.Odin, 3, "Well of Wisdom", "ᛋ", "defeated_bonemass",
                () => $"XP Efficiency increases to +{ModConfig.GetOdinXpEfficiency(3):F0}% inside the ward."));

            Register(new WardRiteDefinition("odin_t4", DeityType.Odin, 4, "Munin's Order", "ᚼ", "defeated_dragon",
                () => $"XP Efficiency increases to +{ModConfig.GetOdinXpEfficiency(4):F0}%. Unlocks Inventory Sorting, Chest Sorting, and Item Favoriting.",
                "InventorySorting", "ItemFavoriting"));

            Register(new WardRiteDefinition("odin_t5", DeityType.Odin, 5, "Thought & Memory", "ᛗ", "defeated_goblinking",
                () => $"XP Efficiency reaches +{ModConfig.GetOdinXpEfficiency(5):F0}% inside the ward."));
        }

        private static void RegisterThor()
        {
            Register(new WardRiteDefinition("thor_t1", DeityType.Thor, 1, "Sparks of Bilskirnir", "ᚦ", "defeated_eikthyr",
                () => $"Crafting Speed increases to +{ModConfig.GetThorCraftSpeed(1):F0}% and Carry Weight to +{ModConfig.GetThorCarryWeight(1):F0} kg."));

            Register(new WardRiteDefinition("thor_t2", DeityType.Thor, 2, "Mjölnir's Sweep", "ᛏ", "defeated_gdking",
                () => $"Crafting Speed +{ModConfig.GetThorCraftSpeed(2):F0}%, Carry Weight +{ModConfig.GetThorCarryWeight(2):F0} kg. Unlocks Radius Building Repair.",
                "RadiusBuildingRepair"));

            Register(new WardRiteDefinition("thor_t3", DeityType.Thor, 3, "Stormforged Anvil", "ᛊ", "defeated_bonemass",
                () => $"Crafting Speed increases to +{ModConfig.GetThorCraftSpeed(3):F0}% and Carry Weight to +{ModConfig.GetThorCarryWeight(3):F0} kg."));

            Register(new WardRiteDefinition("thor_t4", DeityType.Thor, 4, "Forge of Thrudvang", "ᛈ", "defeated_dragon",
                () => $"Crafting Speed +{ModConfig.GetThorCraftSpeed(4):F0}%, Carry Weight +{ModConfig.GetThorCarryWeight(4):F0} kg. Unlocks Craft & Build from Containers.",
                "CraftFromContainers", "BuildFromContainers"));

            Register(new WardRiteDefinition("thor_t5", DeityType.Thor, 5, "Thunder's Mastery", "ᚹ", "defeated_goblinking",
                () => $"Crafting Speed reaches +{ModConfig.GetThorCraftSpeed(5):F0}% and Carry Weight +{ModConfig.GetThorCarryWeight(5):F0} kg."));
        }

        private static void RegisterFreya()
        {
            Register(new WardRiteDefinition("freya_t1", DeityType.Freya, 1, "Sun of the Vanir", "ᚠ", "defeated_eikthyr",
                () => $"Food Duration Efficiency increases to +{ModConfig.GetFreyaFoodDurationEfficiency(1):F0}% inside the ward."));

            Register(new WardRiteDefinition("freya_t2", DeityType.Freya, 2, "Warmth of Sessrúmnir", "ᛃ", "defeated_gdking",
                () => $"Food Duration Efficiency +{ModConfig.GetFreyaFoodDurationEfficiency(2):F0}% and +{ModConfig.FreyaTier2ComfortBonus.Value} base Comfort."));

            Register(new WardRiteDefinition("freya_t3", DeityType.Freya, 3, "Ever-Warm Hearth", "ᚲ", "defeated_bonemass",
                () => $"Food Duration Efficiency increases to +{ModConfig.GetFreyaFoodDurationEfficiency(3):F0}% inside the ward."));

            Register(new WardRiteDefinition("freya_t4", DeityType.Freya, 4, "Bountiful Harvest", "ᛒ", "defeated_dragon",
                () => $"Food Duration Efficiency +{ModConfig.GetFreyaFoodDurationEfficiency(4):F0}%. Unlocks Radius Harvest.",
                "RadiusHarvest"));

            Register(new WardRiteDefinition("freya_t5", DeityType.Freya, 5, "Sanctuary of Fólkvangr", "ᛜ", "defeated_goblinking",
                () => $"Food Duration Efficiency reaches +{ModConfig.GetFreyaFoodDurationEfficiency(5):F0}% inside the ward."));
        }

        private static void RegisterHeimdall()
        {
            Register(new WardRiteDefinition("heimdall_t1", DeityType.Heimdall, 1, "Swift Stride", "ᚺ", "defeated_eikthyr",
                () => $"Movement Speed increases to +{ModConfig.GetHeimdallMoveSpeed(1):F0}% inside the ward."));

            Register(new WardRiteDefinition("heimdall_t2", DeityType.Heimdall, 2, "Bifrost Conduit", "ᛒ", "defeated_gdking",
                () => $"Movement Speed +{ModConfig.GetHeimdallMoveSpeed(2):F0}%. Enables energy recharge for nearby XpandedPortal portals (divided evenly among portals in the ward)."));

            Register(new WardRiteDefinition("heimdall_t3", DeityType.Heimdall, 3, "Road of Himinbjörg", "ᛁ", "defeated_bonemass",
                () => $"Movement Speed increases to +{ModConfig.GetHeimdallMoveSpeed(3):F0}% inside the ward."));

            Register(new WardRiteDefinition("heimdall_t4", DeityType.Heimdall, 4, "Watchman's Veil", "ᚼ", "defeated_dragon",
                () => $"Movement Speed +{ModConfig.GetHeimdallMoveSpeed(4):F0}%, -{ModConfig.HeimdallTier4DetectionReductionPercent.Value:F0}% creature detection radius, and +{ModConfig.HeimdallTier4StaminaRegenPercent.Value:F0}% Stamina Regen."));

            Register(new WardRiteDefinition("heimdall_t5", DeityType.Heimdall, 5, "Golden Wind", "ᛟ", "defeated_goblinking",
                () => $"Movement Speed reaches +{ModConfig.GetHeimdallMoveSpeed(5):F0}% inside the ward."));
        }

        private static void RegisterTyr()
        {
            Register(new WardRiteDefinition("tyr_t1", DeityType.Tyr, 1, "Vanguard Stance", "ᛏ", "defeated_eikthyr",
                () => $"Armor Efficiency increases to +{ModConfig.GetTyrArmorEfficiency(1):F0}% inside the ward."));

            Register(new WardRiteDefinition("tyr_t2", DeityType.Tyr, 2, "Unyielding Endurance", "ᛉ", "defeated_gdking",
                () => $"Armor Efficiency +{ModConfig.GetTyrArmorEfficiency(2):F0}% and +{ModConfig.TyrTier2AttackStaminaEfficiencyPercent.Value:F0}% Attack Stamina Efficiency."));

            Register(new WardRiteDefinition("tyr_t3", DeityType.Tyr, 3, "Shieldwall Rite", "ᚢ", "defeated_bonemass",
                () => $"Armor Efficiency increases to +{ModConfig.GetTyrArmorEfficiency(3):F0}% inside the ward."));

            Register(new WardRiteDefinition("tyr_t4", DeityType.Tyr, 4, "Biting Fetters", "ᛞ", "defeated_dragon",
                () => $"Armor Efficiency +{ModConfig.GetTyrArmorEfficiency(4):F0}%. Hostile creatures inside the ward suffer a {ModConfig.TyrTier4EnemySlowPercent.Value:F0}% movement speed slow."));

            Register(new WardRiteDefinition("tyr_t5", DeityType.Tyr, 5, "Bastion of Valor", "ᚾ", "defeated_goblinking",
                () => $"Armor Efficiency reaches +{ModConfig.GetTyrArmorEfficiency(5):F0}% inside the ward."));
        }
    }
}
