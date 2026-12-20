using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace VikingQoL.Core
{
    internal static class ItemGenealogySortHelper
    {
        private sealed class SortCategory
        {
            public readonly int Rank;
            public readonly string FamilyKey;

            public SortCategory(int rank, string familyKey)
            {
                Rank = rank;
                FamilyKey = familyKey;
            }
        }

        private static readonly ConditionalWeakTable<ItemDrop.ItemData.SharedData, SortCategory> CategoryCache =
            new ConditionalWeakTable<ItemDrop.ItemData.SharedData, SortCategory>();

        private static readonly Dictionary<string, int> FamilyRanks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            // Melee Weapons (10-29)
            ["sword_1h"] = 10,
            ["greatsword_2h"] = 11,
            ["axe_1h"] = 12,
            ["battleaxe_2h"] = 13,
            ["dual_axes"] = 14,
            ["mace_1h"] = 15,
            ["sledge_2h"] = 16,
            ["polearm"] = 17,
            ["spear_1h"] = 18,
            ["knife_1h"] = 19,
            ["dual_knives"] = 20,
            ["fist_weapon"] = 21,
            ["unarmed"] = 22,
            ["torch"] = 25,

            // Ranged & Magic Weapons (30-39)
            ["bow"] = 30,
            ["crossbow"] = 31,
            ["thrown_weapon"] = 32,
            ["staff"] = 35,

            // Shields (40-49)
            ["shield_buckler"] = 40,
            ["shield_round"] = 41,
            ["shield_tower"] = 42,

            // Tools (50-59)
            ["pickaxe"] = 50,
            ["tool_build"] = 51,
            ["tool_farming"] = 52,
            ["tool_fishing"] = 53,
            ["tool_novelty"] = 54,

            // Wearables (60-69)
            ["wearable_helmet"] = 60,
            ["wearable_chest"] = 61,
            ["wearable_legs"] = 62,
            ["wearable_cape"] = 63,
            ["wearable_armor"] = 64,
            ["wearable_utility"] = 65,
            ["wearable_trinket"] = 66,

            // Consumables (70-79)
            ["consumable_food"] = 70,
            ["consumable_mead"] = 71,
            ["consumable_misc"] = 72,

            // Ammunition (80-89)
            ["ammo_arrow"] = 80,
            ["ammo_bolt"] = 81,
            ["ammo_turret"] = 82,
            ["resource_fishing_bait"] = 83,

            // Resources & Misc (90-99)
            ["resource_material"] = 90,
            ["resource_husbandry"] = 91,
            ["resource_key_relic"] = 92,
            ["resource_trophy"] = 93,
            ["resource_misc"] = 95
        };

        private static bool _reflectionInitialized;
        private static MethodInfo? _resolveMethod;
        private static PropertyInfo? _archetypeIdProp;

        public static int CompareByGenealogy(ItemDrop.ItemData a, ItemDrop.ItemData b)
        {
            SortCategory catA = GetCategory(a);
            SortCategory catB = GetCategory(b);

            int cmp = catA.Rank.CompareTo(catB.Rank);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = string.Compare(catA.FamilyKey, catB.FamilyKey, StringComparison.OrdinalIgnoreCase);
            if (cmp != 0)
            {
                return cmp;
            }

            string nameA = GetLocalizedName(a);
            string nameB = GetLocalizedName(b);
            return string.Compare(nameA, nameB, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetLocalizedName(ItemDrop.ItemData item)
        {
            string raw = item.m_shared?.m_name ?? string.Empty;
            return Localization.instance != null ? Localization.instance.Localize(raw) : raw;
        }

        private static SortCategory GetCategory(ItemDrop.ItemData item)
        {
            ItemDrop.ItemData.SharedData? shared = item.m_shared;
            if (shared == null)
            {
                return new SortCategory(99, "resource_misc");
            }

            if (CategoryCache.TryGetValue(shared, out SortCategory? cached))
            {
                return cached;
            }

            string? familyId = TryResolveFromVikingLib(item, out string? archetypeTypeName);
            if (string.IsNullOrEmpty(familyId))
            {
                familyId = ResolveFallbackFamilyId(shared);
            }

            int rank = ResolveRank(familyId!, archetypeTypeName);
            var resolved = new SortCategory(rank, familyId!);
            CategoryCache.Add(shared, resolved);
            return resolved;
        }

        private static string? TryResolveFromVikingLib(ItemDrop.ItemData item, out string? archetypeTypeName)
        {
            archetypeTypeName = null;
            EnsureVikingLibReflection();

            if (_resolveMethod == null || _archetypeIdProp == null)
            {
                return null;
            }

            try
            {
                object? archetype = _resolveMethod.Invoke(null, new object[] { item });
                if (archetype == null)
                {
                    return null;
                }

                archetypeTypeName = archetype.GetType().Name;
                return _archetypeIdProp.GetValue(archetype) as string;
            }
            catch
            {
                return null;
            }
        }

        private static void EnsureVikingLibReflection()
        {
            if (_reflectionInitialized)
            {
                return;
            }

            _reflectionInitialized = true;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly asm = assemblies[i];
                if (!string.Equals(asm.GetName().Name, "VikingLib", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Type? regType = asm.GetType("VikingLib.Equipment.EquipmentRegistry", throwOnError: false);
                Type? archType = asm.GetType("VikingLib.Equipment.ItemArchetype", throwOnError: false);
                if (regType != null && archType != null)
                {
                    _resolveMethod = regType.GetMethod("Resolve", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(ItemDrop.ItemData) }, null);
                    _archetypeIdProp = archType.GetProperty("Id", BindingFlags.Public | BindingFlags.Instance);
                }
                break;
            }
        }

        private static int ResolveRank(string familyId, string? archetypeTypeName)
        {
            if (FamilyRanks.TryGetValue(familyId, out int rank))
            {
                return rank;
            }

            if (!string.IsNullOrEmpty(archetypeTypeName))
            {
                if (archetypeTypeName!.Contains("MeleeWeapon")) return 28;
                if (archetypeTypeName.Contains("RangedWeapon") || archetypeTypeName.Contains("MagicWeapon")) return 38;
                if (archetypeTypeName.Contains("Shield")) return 48;
                if (archetypeTypeName.Contains("Tool")) return 58;
                if (archetypeTypeName.Contains("Wearable") || archetypeTypeName.Contains("Utility") || archetypeTypeName.Contains("Trinket")) return 68;
                if (archetypeTypeName.Contains("Food") || archetypeTypeName.Contains("Mead") || archetypeTypeName.Contains("Consumable")) return 78;
                if (archetypeTypeName.Contains("Ammo")) return 88;
            }

            return 99;
        }

        private static string ResolveFallbackFamilyId(ItemDrop.ItemData.SharedData shared)
        {
            return shared.m_itemType switch
            {
                ItemDrop.ItemData.ItemType.Shield => shared.m_timedBlockBonus <= 1.01f
                    ? "shield_tower"
                    : (shared.m_timedBlockBonus >= 2.0f ? "shield_buckler" : "shield_round"),
                ItemDrop.ItemData.ItemType.Bow => "bow",
                ItemDrop.ItemData.ItemType.Torch => "torch",
                ItemDrop.ItemData.ItemType.Tool => shared.m_skillType == Skills.SkillType.Farming
                    ? "tool_farming"
                    : (shared.m_skillType == Skills.SkillType.Fishing ? "tool_fishing" : "tool_build"),
                ItemDrop.ItemData.ItemType.Helmet => "wearable_helmet",
                ItemDrop.ItemData.ItemType.Chest => "wearable_chest",
                ItemDrop.ItemData.ItemType.Legs => "wearable_legs",
                ItemDrop.ItemData.ItemType.Shoulder => "wearable_cape",
                ItemDrop.ItemData.ItemType.Utility => "wearable_utility",
                ItemDrop.ItemData.ItemType.Trinket => "wearable_trinket",
                ItemDrop.ItemData.ItemType.Consumable => (shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f)
                    ? "consumable_food"
                    : "consumable_mead",
                ItemDrop.ItemData.ItemType.Ammo => string.Equals(shared.m_ammoType, "$item_fishingbait", StringComparison.OrdinalIgnoreCase)
                    ? "resource_fishing_bait"
                    : (string.Equals(shared.m_ammoType, "$ammo_bolts", StringComparison.OrdinalIgnoreCase) ? "ammo_bolt" : "ammo_arrow"),
                ItemDrop.ItemData.ItemType.AmmoNonEquipable => "ammo_turret",
                ItemDrop.ItemData.ItemType.Trophy => "resource_trophy",
                ItemDrop.ItemData.ItemType.Material => "resource_material",
                ItemDrop.ItemData.ItemType.OneHandedWeapon or
                ItemDrop.ItemData.ItemType.TwoHandedWeapon or
                ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft or
                ItemDrop.ItemData.ItemType.Attach_Atgeir => ResolveFallbackWeaponFamilyId(shared),
                _ => "resource_misc"
            };
        }

        private static string ResolveFallbackWeaponFamilyId(ItemDrop.ItemData.SharedData shared)
        {
            if (shared.m_skillType == Skills.SkillType.ElementalMagic || shared.m_skillType == Skills.SkillType.BloodMagic)
            {
                return "staff";
            }

            return shared.m_skillType switch
            {
                Skills.SkillType.Swords => shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon ? "greatsword_2h" : "sword_1h",
                Skills.SkillType.Axes => shared.m_animationState == ItemDrop.ItemData.AnimationState.DualAxes
                    ? "dual_axes"
                    : (shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon ? "battleaxe_2h" : "axe_1h"),
                Skills.SkillType.Clubs => shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon ? "sledge_2h" : "mace_1h",
                Skills.SkillType.Polearms => "polearm",
                Skills.SkillType.Spears => "spear_1h",
                Skills.SkillType.Knives => shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon ? "dual_knives" : "knife_1h",
                Skills.SkillType.Unarmed => string.Equals(shared.m_name, "Unarmed", StringComparison.OrdinalIgnoreCase) ? "unarmed" : "fist_weapon",
                Skills.SkillType.Pickaxes => "pickaxe",
                Skills.SkillType.Bows => "bow",
                Skills.SkillType.Crossbows => "crossbow",
                _ => "resource_misc"
            };
        }
    }
}
