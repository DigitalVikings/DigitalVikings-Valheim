#nullable enable
using VikingLib.UI.Tooltip.Model;
using VikingSkills.Configuration;
using VikingSkills.Keystones;

namespace VikingSkills.UI
{
    /// <summary>
    /// Enriches weapon and shield tooltips in-game with the local player's currently attuned
    /// special-mechanic keystones from <see cref="KeystoneManager"/>.
    /// </summary>
    public sealed class SkillsTooltipContributor : ITooltipContributor
    {
        public int Priority => 120;

        public bool CanContribute(ITooltipContext context)
        {
            if (context == null || ModConfig.ModEnabled == null || !ModConfig.ModEnabled.Value) return false;
            if (Player.m_localPlayer == null) return false;
            if (!context.TryGetSubject<ItemDrop.ItemData>(out var item) || item?.m_shared == null) return false;

            return ResolveRelevantSkill(item.m_shared) != Skills.SkillType.None;
        }

        public void Contribute(TooltipDocument document, ITooltipContext context)
        {
            if (document == null || context == null || ModConfig.ModEnabled == null || !ModConfig.ModEnabled.Value) return;
            var player = Player.m_localPlayer;
            if (player == null) return;
            if (!context.TryGetSubject<ItemDrop.ItemData>(out var item) || item?.m_shared == null) return;

            var skill = ResolveRelevantSkill(item.m_shared);
            if (skill == Skills.SkillType.None) return;

            var active = KeystoneManager.GetActiveKeystones(player, skill);
            if (active.Count == 0) return;

            int order = 68;
            for (int i = 0; i < active.Count; i++)
            {
                var ks = active[i];
                if (ks == null || !ks.IsSpecialMechanic) continue;

                string? targetAttack = SkillTooltipMetadata.GetTargetAttackTitle(ks.Id);
                if (!string.IsNullOrWhiteSpace(targetAttack))
                {
                    document.AddAttackEffect(targetAttack!, ks.Name, ks.Description, iconId: "keystone");
                }
                else
                {
                    document.AddCallout(
                        title: ks.Name,
                        body: ks.Description,
                        tag: null,
                        tone: TooltipTone.Accent,
                        visibility: TooltipVisibility.Always,
                        order: order++,
                        iconId: "keystone");
                }
            }
        }

        private static Skills.SkillType ResolveRelevantSkill(ItemDrop.ItemData.SharedData shared)
        {
            if (shared.m_itemType == ItemDrop.ItemData.ItemType.Shield)
                return Skills.SkillType.Blocking;

            if (shared.m_itemType is ItemDrop.ItemData.ItemType.OneHandedWeapon
                or ItemDrop.ItemData.ItemType.TwoHandedWeapon
                or ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
                or ItemDrop.ItemData.ItemType.Bow)
            {
                return shared.m_skillType;
            }

            return Skills.SkillType.None;
        }
    }
}
