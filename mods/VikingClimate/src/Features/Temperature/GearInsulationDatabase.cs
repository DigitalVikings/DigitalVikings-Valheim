#nullable enable
using System;
using System.Collections.Generic;

namespace VikingClimate.Features.Temperature
{
    public enum InsulationSlot
    {
        Other = 0,
        Helmet = 1,
        Chest = 2,
        Legs = 3,
        Shoulder = 4
    }

    /// <summary>
    /// Single-source-of-truth pure-C# gear insulation lookup and heuristic fallback (zero Unity/BepInEx dependencies).
    /// Compiled directly by both VikingClimate (at runtime via <see cref="GearInsulationRegistry"/>) and
    /// VikingLib's TooltipPreviewer so insulation values never drift.
    /// </summary>
    public static class GearInsulationDatabase
    {
        private static readonly Dictionary<string, float> _gearInsulation = new(StringComparer.OrdinalIgnoreCase)
        {
            // Helms - Prefab and Shared Tokens
            { "HelmetLeather", 0.05f },
            { "$item_helmet_leather", 0.05f },
            { "HelmetTrollLeather", 0.07f },
            { "$item_helmet_trollleather", 0.07f },
            { "HelmetBronze", 0.03f },
            { "$item_helmet_bronze", 0.03f },
            { "HelmetIron", 0.03f },
            { "$item_helmet_iron", 0.03f },
            { "HelmetRoot", 0.06f },
            { "$item_helmet_root", 0.06f },
            { "HelmetPadded", 0.12f },
            { "$item_helmet_padded", 0.12f },
            { "HelmetDrake", 0.15f },
            { "$item_helmet_drake", 0.15f },
            { "HelmetFenris", 0.12f },
            { "HelmetFenring", 0.12f },
            { "$item_helmet_fenris", 0.12f },
            { "$item_helmet_fenring", 0.12f },
            { "HelmetMage", 0.10f },
            { "$item_helmet_mage", 0.10f },
            { "HelmetMage_Ashlands", 0.11f },
            { "HelmetCarapace", 0.08f },
            { "$item_helmet_carapace", 0.08f },
            { "HelmetFlametal", 0.06f },
            { "$item_helmet_flametal", 0.06f },
            { "HelmetAshlandsMedium", 0.08f },
            { "HelmetAshlandsMediumHood", 0.08f },
            { "$item_helmet_ashlandsmedium", 0.08f },

            // Chests - Prefab and Shared Tokens
            { "ArmorRags", 0.05f },
            { "ArmorRagsChest", 0.05f },
            { "$item_chest_rags", 0.05f },
            { "$item_rags_chest", 0.05f },
            { "ArmorLeatherChest", 0.10f },
            { "$item_chest_leather", 0.10f },
            { "ArmorTrollLeatherChest", 0.12f },
            { "$item_chest_trollleather", 0.12f },
            { "ArmorBronzeChest", 0.08f },
            { "$item_chest_bronze", 0.08f },
            { "ArmorIronChest", 0.09f },
            { "$item_chest_iron", 0.09f },
            { "ArmorRootChest", 0.11f },
            { "$item_chest_root", 0.11f },
            { "ArmorPaddedChest", 0.22f }, // Thick quilted linen gambeson
            { "ArmorPaddedCuirass", 0.22f },
            { "$item_chest_padded", 0.22f },
            { "ArmorWolfChest", 0.30f },   // Heavy alpine wolf pelt
            { "$item_chest_wolf", 0.30f },
            { "ArmorFenrisChest", 0.26f },
            { "ArmorFenringChest", 0.26f },
            { "$item_chest_fenris", 0.26f },
            { "$item_chest_fenring", 0.26f },
            { "ArmorMageChest", 0.18f },   // Heavy woven eitr fabric
            { "$item_chest_mage", 0.18f },
            { "ArmorMageChest_Ashlands", 0.18f },
            { "ArmorCarapaceChest", 0.12f },
            { "$item_chest_carapace", 0.12f },
            { "ArmorFlametalChest", 0.10f },
            { "$item_chest_flametal", 0.10f },
            { "ArmorAskChest", 0.14f },
            { "ArmorAshlandsMediumChest", 0.14f },
            { "$item_chest_ask", 0.14f },

            // Legs - Prefab and Shared Tokens
            { "ArmorRagsLegs", 0.05f },
            { "$item_legs_rags", 0.05f },
            { "$item_rags_legs", 0.05f },
            { "ArmorLeatherLegs", 0.08f },
            { "$item_legs_leather", 0.08f },
            { "ArmorTrollLeatherLegs", 0.10f },
            { "$item_legs_trollleather", 0.10f },
            { "ArmorBronzeLegs", 0.06f },
            { "$item_legs_bronze", 0.06f },
            { "ArmorIronLegs", 0.07f },
            { "$item_legs_iron", 0.07f },
            { "ArmorRootLegs", 0.09f },
            { "$item_legs_root", 0.09f },
            { "ArmorPaddedLegs", 0.18f },
            { "ArmorPaddedGreaves", 0.18f },
            { "$item_legs_padded", 0.18f },
            { "ArmorWolfLegs", 0.25f },
            { "$item_legs_wolf", 0.25f },
            { "ArmorFenrisLegs", 0.22f },
            { "ArmorFenringLegs", 0.22f },
            { "$item_legs_fenris", 0.22f },
            { "$item_legs_fenring", 0.22f },
            { "ArmorMageLegs", 0.14f },
            { "$item_legs_mage", 0.14f },
            { "ArmorMageLegs_Ashlands", 0.14f },
            { "ArmorCarapaceLegs", 0.10f },
            { "$item_legs_carapace", 0.10f },
            { "ArmorFlametalLegs", 0.08f },
            { "$item_legs_flametal", 0.08f },
            { "ArmorAskLegs", 0.12f },
            { "ArmorAshlandsMediumlegs", 0.12f },
            { "$item_legs_ask", 0.12f },

            // Capes & Cloaks - Prefab and Shared Tokens
            { "CapeDeerHide", 0.08f },
            { "$item_cape_deerhide", 0.08f },
            { "CapeTrollHide", 0.10f },
            { "$item_cape_trollhide", 0.10f },
            { "CapeLinen", 0.10f },
            { "$item_cape_linen", 0.10f },
            { "CapeWolf", 0.20f },
            { "$item_cape_wolf", 0.20f },
            { "CapeLox", 0.22f },
            { "$item_cape_lox", 0.22f },
            { "CapeFeather", 0.20f },
            { "$item_cape_feather", 0.20f },
            { "CapeAsk", 0.22f },
            { "CapeAsksvin", 0.22f },
            { "$item_cape_ask", 0.22f },
            { "CapeAsh", 0.24f },
            { "$item_cape_ash", 0.24f }
        };

        public static float GetInsulation(
            string? prefabName,
            string? sharedName,
            string? localizedName,
            InsulationSlot slot,
            bool hasFrostResistance)
        {
            if (slot == InsulationSlot.Other) return 0.0f;

            // 1. Direct dictionary check with prefab name
            if (!string.IsNullOrEmpty(prefabName))
            {
                if (_gearInsulation.TryGetValue(prefabName!, out float val)) return val;

                string stripped = prefabName!.Replace("(Clone)", "").Trim();
                if (_gearInsulation.TryGetValue(stripped, out val)) return val;
            }

            // 2. Shared token and localized name check
            if (!string.IsNullOrEmpty(sharedName) && _gearInsulation.TryGetValue(sharedName!, out float sharedVal))
                return sharedVal;

            if (!string.IsNullOrEmpty(localizedName) && _gearInsulation.TryGetValue(localizedName!, out float locVal))
                return locVal;

            // 3. Native Frost resistance fallback
            if (hasFrostResistance) return 0.22f;

            // 4. Keyword heuristics fallback for modded or non-standard gear
            string combined = $"{prefabName ?? string.Empty} {sharedName ?? string.Empty} {localizedName ?? string.Empty}".ToLowerInvariant();

            if (combined.Contains("wolf") || combined.Contains("fenris") || combined.Contains("fenring") || combined.Contains("lox")) return 0.20f;
            if (combined.Contains("padded")) return 0.16f;

            if (combined.Contains("iron"))
            {
                if (combined.Contains("chest") || combined.Contains("scale") || slot == InsulationSlot.Chest) return 0.09f;
                if (combined.Contains("leg") || combined.Contains("greaves") || slot == InsulationSlot.Legs) return 0.07f;
                if (combined.Contains("helmet") || combined.Contains("helm") || slot == InsulationSlot.Helmet) return 0.03f;
                return 0.07f;
            }

            if (combined.Contains("bronze"))
            {
                if (combined.Contains("chest") || combined.Contains("cuirass") || slot == InsulationSlot.Chest) return 0.08f;
                if (combined.Contains("leg") || combined.Contains("leggings") || slot == InsulationSlot.Legs) return 0.06f;
                if (combined.Contains("helmet") || combined.Contains("helm") || slot == InsulationSlot.Helmet) return 0.03f;
                return 0.05f;
            }

            if (combined.Contains("carapace"))
            {
                if (combined.Contains("chest") || slot == InsulationSlot.Chest) return 0.12f;
                if (combined.Contains("leg") || slot == InsulationSlot.Legs) return 0.10f;
                if (combined.Contains("helmet") || combined.Contains("helm") || slot == InsulationSlot.Helmet) return 0.08f;
                return 0.08f;
            }

            if (combined.Contains("flametal"))
            {
                if (combined.Contains("chest") || slot == InsulationSlot.Chest) return 0.10f;
                if (combined.Contains("leg") || slot == InsulationSlot.Legs) return 0.08f;
                if (combined.Contains("helmet") || combined.Contains("helm") || slot == InsulationSlot.Helmet) return 0.06f;
                return 0.07f;
            }

            if (combined.Contains("troll") || combined.Contains("leather")) return 0.08f;
            if (combined.Contains("cape") || combined.Contains("cloak")) return 0.10f;
            if (combined.Contains("armor") || combined.Contains("helmet") || combined.Contains("chest") || combined.Contains("legs")) return 0.05f;

            return slot switch
            {
                InsulationSlot.Chest => 0.05f,
                InsulationSlot.Legs => 0.04f,
                InsulationSlot.Helmet => 0.03f,
                InsulationSlot.Shoulder => 0.06f,
                _ => 0.0f
            };
        }
    }
}
