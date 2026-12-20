#nullable enable
using System;
using System.Collections.Generic;
using VikingLib.Equipment;

namespace VikingUpgrades.Core
{
    /// <summary>
    /// Central registry of class-driven equipment upgrade traits and deterministic draft rolling.
    /// </summary>
    public static class UpgradeTraitRegistry
    {
        private static readonly object s_lock = new();
        private static readonly List<UpgradeTraitDefinition> s_ordered = new();
        private static readonly Dictionary<string, UpgradeTraitDefinition> s_byId = new(StringComparer.OrdinalIgnoreCase);

        public static void Register(UpgradeTraitDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));

            lock (s_lock)
            {
                if (s_byId.ContainsKey(definition.Id))
                {
                    for (int i = 0; i < s_ordered.Count; i++)
                    {
                        if (string.Equals(s_ordered[i].Id, definition.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            s_ordered[i] = definition;
                            break;
                        }
                    }
                }
                else
                {
                    s_ordered.Add(definition);
                }

                s_byId[definition.Id] = definition;
            }
        }

        public static UpgradeTraitDefinition? GetById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (s_lock)
            {
                return s_byId.TryGetValue(id, out var def) ? def : null;
            }
        }

        public static IReadOnlyList<UpgradeTraitDefinition> GetAll()
        {
            lock (s_lock)
            {
                return s_ordered.ToArray();
            }
        }

        public static List<UpgradeTraitDefinition> GetEligibleTraits(ItemDrop.ItemData item, ItemArchetype? archetype)
        {
            var result = new List<UpgradeTraitDefinition>();
            if (item?.m_shared == null || archetype == null) return result;

            lock (s_lock)
            {
                for (int i = 0; i < s_ordered.Count; i++)
                {
                    var def = s_ordered[i];
                    if (ItemUpgradeData.GetTraitStacks(item, def.Id) >= def.MaxStacks)
                    {
                        continue;
                    }

                    if (def.IsEligible(archetype, item))
                    {
                        result.Add(def);
                    }
                }
            }

            return result;
        }

        public static List<UpgradeTraitDefinition> RollChoices(ItemDrop.ItemData item, ItemArchetype? archetype, int choiceCount)
        {
            var eligible = GetEligibleTraits(item, archetype);
            if (eligible.Count == 0 || choiceCount <= 0 || choiceCount >= eligible.Count)
            {
                return eligible;
            }

            int seed = ItemUpgradeData.GetOrCreateSeed(item)
                ^ (item.m_quality * 397)
                ^ (ItemUpgradeData.GetTraits(item).Count * 17);
            var rng = new System.Random(seed);

            var pool = new List<UpgradeTraitDefinition>(eligible);
            var picked = new List<UpgradeTraitDefinition>(choiceCount);

            for (int i = 0; i < choiceCount && pool.Count > 0; i++)
            {
                float totalWeight = 0f;
                for (int j = 0; j < pool.Count; j++)
                {
                    totalWeight += pool[j].Weight;
                }

                double roll = rng.NextDouble() * totalWeight;
                float cumulative = 0f;
                int chosenIndex = pool.Count - 1;
                for (int j = 0; j < pool.Count; j++)
                {
                    cumulative += pool[j].Weight;
                    if (roll <= cumulative)
                    {
                        chosenIndex = j;
                        break;
                    }
                }

                picked.Add(pool[chosenIndex]);
                pool.RemoveAt(chosenIndex);
            }

            return picked;
        }

        public static void RegisterDefaults()
        {
            // --- Melee Weapons ---
            Register(new UpgradeTraitDefinition(
                id: "honed_edge",
                displayName: "Honed Edge",
                description: "Increases weapon damage by its per-level forging bonus.",
                isEligible: (arch, _) => arch is MeleeWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 100}% per-level damage",
                maxStacks: 3,
                iconId: "damage_slash"));

            Register(new UpgradeTraitDefinition(
                id: "sweeping_arc",
                displayName: "Sweeping Arc",
                description: "Widens melee cleave against multiple targets.",
                isEligible: (arch, _) => IsCombatMelee(arch),
                formatEffect: (_, _) => "+15% Cleave",
                maxStacks: 1,
                iconId: "damage_slash"));

            Register(new UpgradeTraitDefinition(
                id: "balanced_grip",
                displayName: "Balanced Grip",
                description: "Reduces attack stamina cost.",
                isEligible: (arch, _) => arch is MeleeWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 8}% Stamina Efficiency",
                maxStacks: 3,
                iconId: "stamina"));

            Register(new UpgradeTraitDefinition(
                id: "tempered_steel",
                displayName: "Tempered Steel",
                description: "Increases maximum durability.",
                isEligible: (arch, _) => arch is MeleeWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 35}% Durability",
                maxStacks: 3,
                iconId: "durability"));

            Register(new UpgradeTraitDefinition(
                id: "parry_guard",
                displayName: "Parry Guard",
                description: "Increases block power when parrying or guarding with this weapon.",
                isEligible: (arch, item) => IsCombatMelee(arch) && item.m_shared.m_blockPower > 0f,
                formatEffect: (_, stacks) => $"+{stacks * 15}% Block Power",
                maxStacks: 3,
                iconId: "block"));

            // --- Ranged Weapons ---
            Register(new UpgradeTraitDefinition(
                id: "heavy_draw",
                displayName: "Heavy Draw",
                description: "Increases ranged damage by its per-level forging bonus.",
                isEligible: (arch, _) => arch is RangedWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 100}% per-level damage",
                maxStacks: 3,
                iconId: "damage_pierce"));

            Register(new UpgradeTraitDefinition(
                id: "steady_aim",
                displayName: "Steady Aim",
                description: "Reduces draw and shot stamina drain.",
                isEligible: (arch, _) => arch is RangedWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 8}% Stamina Efficiency",
                maxStacks: 3,
                iconId: "stamina"));

            Register(new UpgradeTraitDefinition(
                id: "reinforced_limbs",
                displayName: "Reinforced Limbs",
                description: "Increases maximum durability.",
                isEligible: (arch, _) => arch is RangedWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 35}% Durability",
                maxStacks: 3,
                iconId: "durability"));

            // --- Magic Weapons ---
            Register(new UpgradeTraitDefinition(
                id: "arcane_focus",
                displayName: "Arcane Focus",
                description: "Increases spell damage by its per-level forging bonus.",
                isEligible: (arch, _) => arch is MagicWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 100}% per-level damage",
                maxStacks: 3,
                iconId: "eitr"));

            Register(new UpgradeTraitDefinition(
                id: "eitr_conduit",
                displayName: "Eitr Conduit",
                description: "Reduces Eitr cost when casting.",
                isEligible: (arch, _) => arch is MagicWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 8}% Eitr Efficiency",
                maxStacks: 3,
                iconId: "eitr"));

            Register(new UpgradeTraitDefinition(
                id: "runed_binding",
                displayName: "Runed Binding",
                description: "Increases maximum durability.",
                isEligible: (arch, _) => arch is MagicWeaponArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 35}% Durability",
                maxStacks: 3,
                iconId: "durability"));

            // --- Shields ---
            Register(new UpgradeTraitDefinition(
                id: "reinforced_rim",
                displayName: "Reinforced Rim",
                description: "Increases block power by its per-level forging bonus.",
                isEligible: (arch, _) => arch is ShieldArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 100}% per-level block power",
                maxStacks: 3,
                iconId: "block"));

            Register(new UpgradeTraitDefinition(
                id: "stalwart_frame",
                displayName: "Stalwart Frame",
                description: "Increases maximum durability.",
                isEligible: (arch, _) => arch is ShieldArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 35}% Durability",
                maxStacks: 3,
                iconId: "durability"));

            Register(new UpgradeTraitDefinition(
                id: "agile_buckling",
                displayName: "Agile Buckling",
                description: "Reduces the movement speed penalty while equipped.",
                isEligible: (arch, item) => arch is ShieldArchetype && item.m_shared.m_movementModifier < 0f,
                formatEffect: (_, stacks) => $"-{stacks * 25}% Move Penalty",
                maxStacks: 3,
                iconId: "speed"));

            Register(new UpgradeTraitDefinition(
                id: "counterpoise",
                displayName: "Counterpoise",
                description: "Increases parry poise retaliation.",
                isEligible: (arch, _) => arch is ShieldArchetype shield && shield.CanParry,
                formatEffect: (_, _) => "+20% Parry Poise",
                maxStacks: 1,
                iconId: "stagger"));

            // --- Armor ---
            Register(new UpgradeTraitDefinition(
                id: "reinforced_plating",
                displayName: "Reinforced Plating",
                description: "Increases armor by its per-level forging bonus.",
                isEligible: (arch, _) => arch is WearableArchetype wearable && wearable.GrantsBodyArmor,
                formatEffect: (_, stacks) => $"+{stacks * 100}% per-level armor",
                maxStacks: 3,
                iconId: "armor"));

            Register(new UpgradeTraitDefinition(
                id: "hardened_weave",
                displayName: "Hardened Weave",
                description: "Increases maximum durability.",
                isEligible: (arch, _) => arch is WearableArchetype wearable && wearable.GrantsBodyArmor,
                formatEffect: (_, stacks) => $"+{stacks * 35}% Durability",
                maxStacks: 3,
                iconId: "durability"));

            Register(new UpgradeTraitDefinition(
                id: "tailored_fit",
                displayName: "Tailored Fit",
                description: "Reduces the movement speed penalty of heavy armor.",
                isEligible: (arch, item) => arch is WearableArchetype wearable && wearable.GrantsBodyArmor && item.m_shared.m_movementModifier < 0f,
                formatEffect: (_, stacks) => $"-{stacks * 25}% Move Penalty",
                maxStacks: 3,
                iconId: "speed"));

            Register(new UpgradeTraitDefinition(
                id: "ward_fire",
                displayName: "Fire Ward",
                description: "Grants resistance against Fire damage.",
                isEligible: (arch, _) => arch is WearableArchetype wearable && wearable.GrantsBodyArmor,
                formatEffect: (_, _) => "+15% Fire Resistance",
                maxStacks: 1,
                iconId: "damage_fire"));

            Register(new UpgradeTraitDefinition(
                id: "ward_frost",
                displayName: "Frost Ward",
                description: "Grants resistance against Frost damage.",
                isEligible: (arch, _) => arch is WearableArchetype wearable && wearable.GrantsBodyArmor,
                formatEffect: (_, _) => "+15% Frost Resistance",
                maxStacks: 1,
                iconId: "damage_frost"));

            Register(new UpgradeTraitDefinition(
                id: "ward_lightning",
                displayName: "Lightning Ward",
                description: "Grants resistance against Lightning damage.",
                isEligible: (arch, _) => arch is WearableArchetype wearable && wearable.GrantsBodyArmor,
                formatEffect: (_, _) => "+15% Lightning Resistance",
                maxStacks: 1,
                iconId: "damage_lightning"));

            Register(new UpgradeTraitDefinition(
                id: "ward_poison",
                displayName: "Poison Ward",
                description: "Grants resistance against Poison damage.",
                isEligible: (arch, _) => arch is WearableArchetype wearable && wearable.GrantsBodyArmor,
                formatEffect: (_, _) => "+15% Poison Resistance",
                maxStacks: 1,
                iconId: "damage_poison"));

            // --- Tools ---
            Register(new UpgradeTraitDefinition(
                id: "enduring_craft",
                displayName: "Enduring Craft",
                description: "Increases maximum durability.",
                isEligible: (arch, _) => arch is ToolArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 35}% Durability",
                maxStacks: 3,
                iconId: "durability"));

            Register(new UpgradeTraitDefinition(
                id: "lightened_haft",
                displayName: "Lightened Haft",
                description: "Reduces tool stamina cost.",
                isEligible: (arch, _) => arch is ToolArchetype,
                formatEffect: (_, stacks) => $"+{stacks * 8}% Stamina Efficiency",
                maxStacks: 3,
                iconId: "stamina"));
        }

        private static bool IsCombatMelee(ItemArchetype arch) =>
            arch is MeleeWeaponArchetype &&
            !arch.HasTag(EquipmentTags.Mining) &&
            !string.Equals(arch.Id, EquipmentIds.Torch, StringComparison.OrdinalIgnoreCase);
    }
}
