#nullable enable
using System;
using System.Collections.Generic;

namespace VikingSkills.Keystones
{
    public sealed class SkillTooltipKeystoneInfo
    {
        public string KeystoneId { get; }
        public int SkillTypeId { get; }
        public string Name { get; }
        public string Description { get; }
        public string? TargetAttackTitle { get; }

        public SkillTooltipKeystoneInfo(
            string keystoneId,
            int skillTypeId,
            string name,
            string description,
            string? targetAttackTitle = null)
        {
            KeystoneId = keystoneId;
            SkillTypeId = skillTypeId;
            Name = name;
            Description = description;
            TargetAttackTitle = targetAttackTitle;
        }
    }

    /// <summary>
    /// Pure-C# canonical registry of VikingSkills' special-mechanic weapon/shield keystones
    /// that enrich item tooltips (zero Unity/BepInEx dependencies).
    /// Compiled directly by both VikingSkills (in-game) and VikingLib's TooltipPreviewer so they never drift.
    /// </summary>
    public static class SkillTooltipMetadata
    {
        private static readonly SkillTooltipKeystoneInfo[] _all =
        {
            // Swords (1)
            new("sword_40_bleed", 1, "Severing Gash",
                "Critical hits with swords inflict bleeding wounds over 10s."),

            // Knives (2)
            new("knife_100_flurry", 2, "Blood Flurry",
                "Slaying an enemy grants Flurry (+15% attack speed, +10% move speed for 8s)."),

            // Clubs / Maces / Sledges (3)
            new("club_40_sunder", 3, "Concussive Sunder",
                "Staggering an enemy increases all physical damage they take by 10% for 6s."),

            // Blocking / Shields (6)
            new("block_40_riposte", 6, "Riposte Stance",
                "A successful parry empowers your next melee attack by +25% damage."),
            new("block_60_fort", 6, "Fortified Guard",
                "Blocking an attack grants Fortified (+20% armor efficiency on next hit taken)."),

            // Bows (8)
            new("bow_100_cripple", 8, "Pinning Arrow",
                "Arrow hits inflict Crippled (reduces target movement speed by 15% for 6s).",
                targetAttackTitle: "Primary"),

            // Unarmed / Fists (11)
            new("unarmed_100_adren", 11, "Adrenaline Surge",
                "Taking damage grants Adrenaline Surge (+15% melee damage, +25% stamina regen for 5s)."),

            // Crossbows (14)
            new("crossbow_40_bleed", 14, "Barbed Quarrel",
                "Crossbow critical hits inflict bleeding wounds over 8s.",
                targetAttackTitle: "Primary")
        };

        public static IReadOnlyList<SkillTooltipKeystoneInfo> GetForSkill(int skillTypeId)
        {
            var result = new List<SkillTooltipKeystoneInfo>();
            for (int i = 0; i < _all.Length; i++)
            {
                if (_all[i].SkillTypeId == skillTypeId)
                {
                    result.Add(_all[i]);
                }
            }
            return result;
        }

        public static string? GetTargetAttackTitle(string? keystoneId)
        {
            if (string.IsNullOrEmpty(keystoneId)) return null;
            for (int i = 0; i < _all.Length; i++)
            {
                if (string.Equals(_all[i].KeystoneId, keystoneId, StringComparison.OrdinalIgnoreCase))
                {
                    return _all[i].TargetAttackTitle;
                }
            }
            return null;
        }
    }
}
