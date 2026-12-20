using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingLib.Combat.Attacks;
using VikingLib.Equipment;
using VikingWeapons.Combat;
using VikingWeapons.Configuration;

namespace VikingWeapons.Patches
{
    /// <summary>
    /// Dynamically scales attack animation playback speed for specific weapon steps
    /// (e.g. faster Axe & Club secondary attacks, sword speed compensation, and snappy spear pokes).
    /// Intercepts both Attack.Start and CharacterAnimEvent.Speed to prevent embedded animation
    /// clip speed events (such as sword_secondary's slow-motion 0.2x curve) from overriding speed.
    /// Also manages 2-stage secondary chains (claw kick -> pounce) and riposte execution.
    /// </summary>
    [HarmonyPatch]
    public static class WeaponAttackSpeedPatch
    {
        private static readonly AccessTools.FieldRef<ZSyncAnimation, Animator> AnimatorRef =
            AccessTools.FieldRefAccess<ZSyncAnimation, Animator>("m_animator");

        private static readonly AccessTools.FieldRef<CharacterAnimEvent, Character> CharacterAnimRef =
            AccessTools.FieldRefAccess<CharacterAnimEvent, Character>("m_character");

        private static readonly AccessTools.FieldRef<Attack, ZSyncAnimation> AttackZanimRef =
            AccessTools.FieldRefAccess<Attack, ZSyncAnimation>("m_zanim");

        [HarmonyPatch(typeof(Attack), nameof(Attack.Start))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)] // Executes after VikingLib baseline stat scaling
        public static void PostfixAttackStart(Attack __instance, bool __result, Humanoid character, ZSyncAnimation zanim)
        {
            if (!ModConfig.ModEnabled.Value || !__result || character == null || zanim == null) return;

            var weapon = __instance.GetWeapon() ?? character.GetCurrentWeapon();
            if (weapon?.m_shared == null) return;

            bool isSecondary = weapon.m_shared.m_secondaryAttack != null &&
                               __instance.m_attackAnimation == weapon.m_shared.m_secondaryAttack.m_attackAnimation;

            if (isSecondary)
            {
                if (EquipmentRegistry.IsFamily(weapon, EquipmentIds.Sword1H) &&
                    ModConfig.SwordOverhaulEnabled.Value &&
                    ModConfig.SwordRiposteEnabled.Value &&
                    WeaponSecondaryStateManager.IsRiposteEligible(character))
                {
                    WeaponSecondaryStateManager.ConsumeRiposte(character, __instance);
                    CombatFeedbackCues.FadeOutRiposteGlow(character, 0.85f);
                }

                if (EquipmentRegistry.Resolve(weapon) is WieldableArchetype wieldable)
                {
                    MultiplyAnimSpeed(zanim, wieldable.GetAttackSpeedMultiplier(character, weapon, __instance, isSecondary: true));
                }
            }
            else
            {
                if (EquipmentRegistry.Resolve(weapon) is WieldableArchetype wieldable)
                {
                    MultiplyAnimSpeed(zanim, wieldable.GetAttackSpeedMultiplier(character, weapon, __instance, isSecondary: false));
                }
            }
        }

        [HarmonyPatch(typeof(CharacterAnimEvent), nameof(CharacterAnimEvent.Speed))]
        [HarmonyPrefix]
        public static bool PrefixCharacterAnimEventSpeed(CharacterAnimEvent __instance, ref float speedScale)
        {
            if (!ModConfig.ModEnabled.Value || __instance == null) return true;
            var character = CharacterAnimRef(__instance);
            var humanoid = character as Humanoid;
            if (humanoid == null) return true;

            var currentAttack = HumanoidAttackHelper.GetCurrentAttack(humanoid);
            var weapon = humanoid.GetCurrentWeapon();
            if (weapon?.m_shared == null) return true;

            if (EquipmentRegistry.Resolve(weapon) is WieldableArchetype wieldable)
            {
                bool isSecondary = HumanoidAttackHelper.IsCurrentAttackSecondary(humanoid);
                speedScale = wieldable.AdjustAnimEventSpeed(humanoid, weapon, currentAttack, isSecondary, speedScale);
            }

            return true;
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.Stop))]
        [HarmonyPostfix]
        public static void PostfixAttackStop(Attack __instance)
        {
            WeaponSecondaryStateManager.ClearRiposteAttack(__instance);
        }

        private static void MultiplyAnimSpeed(ZSyncAnimation zanim, float factor)
        {
            if (zanim == null || Mathf.Approximately(factor, 1.0f)) return;
            var animator = AnimatorRef(zanim);
            if (animator == null) return;
            float currentSpeed = animator.speed;
            zanim.SetSpeed(currentSpeed * factor);
        }
    }
}
