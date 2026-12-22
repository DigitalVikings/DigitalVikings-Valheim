using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;
using VikingLib.Configuration;
using VikingLib.Stats;

namespace VikingLib.UI.Tooltip
{
    /// <summary>
    /// Extensible engine for generating and customizing weapon tooltips.
    /// Provides a clean, compact Base Tooltip at-a-glance, and an expandable
    /// Tabular Attack Matrix ("Combat Dossier") with common combat properties.
    /// 
    /// Color Convention:
    /// - Yellow (&lt;color=yellow&gt; / #FFD700): Additive Tier 2 bonuses (e.g. +18%, duration, stamina/eitr values).
    /// - Orange (&lt;color=#EAA858&gt; / &lt;color=orange&gt;): Compounding Tier 3 multipliers (e.g. 4x stagger damage, 2.0x finisher, 1.5x backstab).
    /// - Green (#1B9B37): Positive upgrade comparison deltas and food duration bonuses.
    /// - Crimson (#B91C1C): Bleed damage and physical bleed mechanics.
    /// - Amber (#F59E0B): Stagger damage values and physical stagger buildup.
    /// </summary>
    public static class TooltipEngine
    {
        /// <summary>
        /// Delegate for downstream mods to append custom badge rows or trait descriptions to weapon tooltips.
        /// </summary>
        public delegate IEnumerable<string>? CustomTooltipLineProvider(ItemTooltipContext context);

        private sealed class PrioritizedLineProvider
        {
            public int Priority { get; }
            public CustomTooltipLineProvider Provider { get; }

            public PrioritizedLineProvider(int priority, CustomTooltipLineProvider provider)
            {
                Priority = priority;
                Provider = provider;
            }
        }

        private static readonly List<ITooltipSection> _sections = new();
        private static readonly List<PrioritizedLineProvider> _customLineProviders = new();

        public static void RegisterSection(ITooltipSection section)
        {
            if (section == null) return;
            _sections.Add(section);
            _sections.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        /// <summary>
        /// Retrieves custom lines contributed by registered downstream line providers.
        /// </summary>
        public static List<string> GetCustomLines(ItemTooltipContext context)
        {
            var customLines = new List<string>();
            if (_customLineProviders.Count == 0 || context == null) return customLines;

            for (int i = 0; i < _customLineProviders.Count; i++)
            {
                var lines = _customLineProviders[i].Provider(context);
                if (lines != null)
                {
                    foreach (var line in lines)
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            customLines.Add(line);
                        }
                    }
                }
            }
            return customLines;
        }

        /// <summary>
        /// Registers a callback for downstream mods to inject custom formatted lines or trait badges into weapon tooltips.
        /// </summary>
        /// <param name="provider">Callback receiving ItemTooltipContext and returning lines of text.</param>
        /// <param name="priority">Ordering priority (lower numbers render earlier).</param>
        public static void RegisterLineProvider(CustomTooltipLineProvider provider, int priority = 100)
        {
            if (provider == null) return;
            _customLineProviders.Add(new PrioritizedLineProvider(priority, provider));
            _customLineProviders.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        /// <summary>
        /// Registers a callback for downstream mods to inject custom formatted lines or trait badges into weapon tooltips.
        /// </summary>
        /// <param name="provider">Callback receiving item and player, returning lines of text.</param>
        /// <param name="priority">Ordering priority (lower numbers render earlier).</param>
        public static void RegisterLineProvider(Func<ItemDrop.ItemData?, Player?, IEnumerable<string>?> provider, int priority = 100)
        {
            if (provider == null) return;
            RegisterLineProvider(ctx => provider(ctx.Item, ctx.Player), priority);
        }

        /// <summary>
        /// Determines whether an item is a weapon or attacking tool eligible for custom tooltips.
        /// Pure shields are explicitly excluded so their primary defensive stats remain vanilla.
        /// </summary>
        public static bool IsWeaponOrTool(ItemDrop.ItemData? item)
        {
            if (item?.m_shared == null) return false;

            // Pure shields are handled via native shield format
            if (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield) return false;

            // Weapons
            if (item.m_shared.m_itemType is ItemDrop.ItemData.ItemType.OneHandedWeapon
                or ItemDrop.ItemData.ItemType.TwoHandedWeapon
                or ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
                or ItemDrop.ItemData.ItemType.Bow)
            {
                return true;
            }

            // Harvesting tools with attacks or damage
            if (item.m_shared.m_itemType is ItemDrop.ItemData.ItemType.Tool or ItemDrop.ItemData.ItemType.Torch)
            {
                if (item.m_shared.m_attack != null &&
                    (item.m_shared.m_damages.GetTotalDamage() > 0 ||
                     item.m_shared.m_damages.m_chop > 0 ||
                     item.m_shared.m_damages.m_pickaxe > 0))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Formats a signed percentage value cleanly (e.g. -5%, -7.5%, +3%, 0%).
        /// </summary>
        internal static string FormatSignedPercent(float percent)
        {
            return $"{percent:+0.#;-0.#;0}%";
        }

        /// <summary>
        /// Determines whether the extended combat dossier is currently active (Hold or Toggle).
        /// </summary>
        public static bool IsExpanded() => false;

        /// <summary>
        /// Generates the complete tooltip for a weapon or tool, switching between
        /// compact base view and the full extended combat dossier.
        /// </summary>
        public static string FormatFullTooltip(ItemDrop.ItemData item, int qualityLevel, bool crafting, float worldLevel)
        {
            if (item?.m_shared == null) return "";

            return FormatBaseWeaponTooltip(item, qualityLevel, crafting, worldLevel);
        }

        /// <summary>
        /// Compact, clean base tooltip: identity, utility, primary_1 practical damage, and expand hint.
        /// Secondary stats (block, parry, knockback, backstab, stamina) are relegated to the extended view.
        /// </summary>
        private static string FormatBaseWeaponTooltip(ItemDrop.ItemData item, int qualityLevel, bool crafting, float worldLevel)
        {
            var sb = new StringBuilder();

            // 1. Description / flavor text
            string desc = item.m_shared.m_description;
            if (!string.IsNullOrEmpty(desc))
            {
                sb.Append(LocalizeSafe(desc));
                sb.Append("\n"); // Blank line before stats
            }

            // 2. Quality
            if (item.m_shared.m_maxQuality > 1)
            {
                sb.Append($"\n$item_quality: <color=orange>{qualityLevel}</color>");
            }

            // 4. Weight
            sb.Append($"\n$item_weight: <color=orange>{item.GetWeight():0.0}</color>");

            // 5. Crafter Name
            if (!string.IsNullOrEmpty(item.m_crafterName))
            {
                sb.Append($"\n$item_crafter: <color=orange>{item.m_crafterName}</color>");
            }

            // 6. Durability
            float maxDurability = item.GetMaxDurability(qualityLevel);
            if (maxDurability > 0f)
            {
                if (crafting)
                {
                    sb.Append($"\n$item_durability: <color=orange>{maxDurability:0}</color>");
                }
                else
                {
                    sb.Append($"\n$item_durability: <color=orange>{item.m_durability:0}/{maxDurability:0}</color>");
                }
            }

            // 7. Repair Station Level
            if (item.m_shared.m_canBeReparied && !crafting && ObjectDB.instance != null)
            {
                var recipe = ObjectDB.instance.GetRecipe(item);
                if (recipe != null && recipe.m_minStationLevel > 0)
                {
                    sb.Append($"\n$item_repairlevel: <color=orange>{recipe.m_minStationLevel}</color>");
                }
            }

            // 6. Movement Speed Modifier
            if (Mathf.Abs(item.m_shared.m_movementModifier) > 0.001f)
            {
                string moveStr = (item.m_shared.m_movementModifier * 100f).ToString("+0;-0");
                sb.Append($"\n$item_movement_modifier: <color=orange>{moveStr}%</color>");

                if (GetLocalPlayerSafe() is Player localPlayer)
                {
                    float totalMoveMod = localPlayer.GetEquipmentMovementModifier();
                    if (Mathf.Abs(totalMoveMod - item.m_shared.m_movementModifier) > 0.001f)
                    {
                        string totalStr = FormatSignedPercent(totalMoveMod * 100f);
                        sb.Append($" ($item_total: <color=yellow>{totalStr}</color>)");
                    }
                }
            }

            // 7. Equip Status Effect
            if (item.m_shared.m_equipStatusEffect != null)
            {
                sb.Append($"\n{item.m_shared.m_equipStatusEffect.GetTooltipString()}");
            }

            // 8. Primary Damage (evaluated practical range for primary_1)
            Character? attacker = GetLocalPlayerSafe();
            var baseDamages = item.GetDamage(qualityLevel, worldLevel);
            DamagePipeline.EvaluatePreviewDamages(
                attacker,
                item,
                baseDamages,
                item.m_shared.m_skillType,
                out var ranges,
                out _,
                out _,
                stepKey: "primary_1"
            );

            var combatTypes = ranges
                .Where(kvp => kvp.Value.Min > 0.01f || kvp.Value.Max > 0.01f)
                .ToList();

            foreach (var kvp in combatTypes)
            {
                string rangeStr = FormatRange(kvp.Value.Min, kvp.Value.Max);
                string typeLabel = GetLocalizedDamageType(kvp.Key);
                string typeColor = GetDamageTypeColor(kvp.Key);
                sb.Append($"\n{typeLabel}: <color={typeColor}>{rangeStr}</color>");

                if (Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled)
                {
                    if (kvp.Key == DamageType.Slash)
                    {
                        float slashBleedPercent = Combat.Defense.Layers.CombatRulesRegistry.SlashBleedPercent;
                        if (attacker != null)
                        {
                            slashBleedPercent += CharacterStatManager.GetStat(attacker, CharacterStatType.SlashBleedPercent);
                        }

                        if (slashBleedPercent > 0.001f)
                        {
                            float minBleed = kvp.Value.Min * slashBleedPercent;
                            float maxBleed = kvp.Value.Max * slashBleedPercent;
                            string bleedStr = FormatRange(minBleed, maxBleed);
                            sb.Append($"\n    <color=#B91C1C>Bleed: +{bleedStr}</color>");
                        }
                    }
                    else if (kvp.Key == DamageType.Blunt)
                    {
                        float stagMult = item.m_shared.m_attack?.m_staggerMultiplier ?? 1.0f;
                        if (attacker != null)
                        {
                            stagMult *= CharacterStatManager.GetStat(attacker, CharacterStatType.StaggerDamage);
                        }

                        float minStag = kvp.Value.Min * stagMult;
                        float maxStag = kvp.Value.Max * stagMult;
                        string stagStr = FormatRange(minStag, maxStag);
                        sb.Append($"\n    <color=#F59E0B>Stagger: {stagStr}</color>");
                    }
                }
            }

            // Expand hint removed (unified hammered-bronze tooltip displays everything directly)

            // Custom section extensions
            var ctx = new ItemTooltipContext(item, qualityLevel, crafting, worldLevel, GetLocalPlayerSafe());
            foreach (var sec in _sections)
            {
                if (sec.ShouldRender(ctx))
                {
                    string secText = sec.Render(ctx);
                    if (!string.IsNullOrEmpty(secText))
                    {
                        sb.Append($"\n{secText}");
                    }
                }
            }

            return LocalizeSafe(sb.ToString());
        }

        /// <summary>
        /// Backward-compatibility helper for standalone damage string queries (e.g. recipes or crafting upgrades).
        /// </summary>
        public static string FormatDamageTooltip(ItemTooltipContext? context, HitData.DamageTypes baseDamages, Skills.SkillType skillType)
        {
            Character? attacker = context?.Player ?? GetLocalPlayerSafe();
            ItemDrop.ItemData? weapon = context?.Item;

            DamagePipeline.EvaluatePreviewDamages(
                attacker,
                weapon,
                baseDamages,
                skillType,
                out var ranges,
                out _,
                out _,
                stepKey: "primary_1");

            var combatTypes = ranges
                .Where(kvp => kvp.Value.Min > 0.01f || kvp.Value.Max > 0.01f)
                .ToList();

            var sb = new StringBuilder();
            foreach (var kvp in combatTypes)
            {
                string rangeStr = FormatRange(kvp.Value.Min, kvp.Value.Max);
                string typeLabel = GetLocalizedDamageType(kvp.Key);
                string typeColor = GetDamageTypeColor(kvp.Key);
                sb.Append($"\n{typeLabel}: <color={typeColor}>{rangeStr}</color>");
            }

            return sb.ToString();
        }

        public static string FormatRange(float min, float max)
        {
            int minInt = Mathf.RoundToInt(min);
            int maxInt = Mathf.RoundToInt(max);
            return (minInt == maxInt) ? $"{minInt}" : $"{minInt} - {maxInt}";
        }

        public static string GetKeyLabel(KeyCode key) => key switch
        {
            KeyCode.LeftShift or KeyCode.RightShift => "Shift",
            KeyCode.LeftAlt or KeyCode.RightAlt => "Alt",
            KeyCode.LeftControl or KeyCode.RightControl => "Ctrl",
            _ => key.ToString()
        };

        public static string GetLocalizedDamageType(DamageType type)
        {
            string tag = type switch
            {
                DamageType.Blunt => "$inventory_blunt",
                DamageType.Slash => "$inventory_slash",
                DamageType.Pierce => "$inventory_pierce",
                DamageType.Chop => "$inventory_chop",
                DamageType.Pickaxe => "$inventory_pickaxe",
                DamageType.Fire => "$inventory_fire",
                DamageType.Frost => "$inventory_frost",
                DamageType.Lightning => "$inventory_lightning",
                DamageType.Poison => "$inventory_poison",
                DamageType.Spirit => "$inventory_spirit",
                _ => type.ToString()
            };

            string localized = LocalizeSafe(tag);
            if (type == DamageType.Chop)
            {
                localized += " <color=#888888>(Trees)</color>";
            }
            else if (type == DamageType.Pickaxe)
            {
                localized += " <color=#888888>(Mining)</color>";
            }
            return localized;
        }

        public static string GetDamageTypeColor(DamageType type) => type switch
        {
            DamageType.Blunt or DamageType.Slash or DamageType.Pierce or DamageType.Chop or DamageType.Pickaxe => "yellow",
            DamageType.Fire => "#FF7744",
            DamageType.Frost => "#88DDFF",
            DamageType.Lightning => "#C088FF",
            DamageType.Poison => "#66DD44",
            DamageType.Spirit => "#FFFFA0",
            DamageType.TrueDamage => "#FF4444",
            _ => "yellow"
        };

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static Player? GetLocalPlayerSafe()
        {
            try
            {
                return Player.m_localPlayer;
            }
            catch
            {
                return null;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static string LocalizeSafe(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            try
            {
                return Localization.instance != null ? Localization.instance.Localize(text) : text;
            }
            catch
            {
                return text;
            }
        }
    }
}
