#nullable enable
using System.Runtime.CompilerServices;
using Jotunn.Configs;
using Jotunn.Managers;
using UnityEngine;
using VikingLib.UI.Hub;

namespace VikingSkills.Data
{
    /// <summary>
    /// Registers and tracks VikingSkills' native Body skills (Tenacity &amp; Endurance) via Jötunn's SkillManager.
    /// </summary>
    public static class BodySkills
    {
        public static Skills.SkillType Tenacity { get; private set; } = Skills.SkillType.None;
        public static Skills.SkillType Endurance { get; private set; } = Skills.SkillType.None;

        private static bool _initialized;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            var asm = typeof(BodySkills).Assembly;

            Sprite? tenacityIcon = VikingHubTheme.LoadEmbeddedSprite(asm, "skill_tenacity.png");
            Tenacity = SkillManager.Instance.AddSkill(new SkillConfig
            {
                Identifier = "com.digitalvikings.vikingskills.tenacity",
                Name = "Tenacity",
                Description = "Grit and fortitude forged by surviving direct blows. Increases Max Health.",
                Icon = tenacityIcon,
                IncreaseStep = 1.0f
            });

            Sprite? enduranceIcon = VikingHubTheme.LoadEmbeddedSprite(asm, "skill_endurance.png");
            Endurance = SkillManager.Instance.AddSkill(new SkillConfig
            {
                Identifier = "com.digitalvikings.vikingskills.endurance",
                Name = "Endurance",
                Description = "Stamina conditioning and hauling capacity built through exertion.",
                Icon = enduranceIcon,
                IncreaseStep = 1.0f
            });
        }

        public static bool IsTenacity(Skills.SkillType skillType) =>
            Tenacity != Skills.SkillType.None && skillType == Tenacity;

        public static bool IsEndurance(Skills.SkillType skillType) =>
            Endurance != Skills.SkillType.None && skillType == Endurance;

        public static bool IsBodySkill(Skills.SkillType skillType) =>
            IsTenacity(skillType) || IsEndurance(skillType);

        public static string? GetDisplayName(Skills.SkillType skillType)
        {
            if (IsTenacity(skillType)) return "Tenacity";
            if (IsEndurance(skillType)) return "Endurance";
            return null;
        }
    }
}
