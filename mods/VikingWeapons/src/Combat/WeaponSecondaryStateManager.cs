using System.Runtime.CompilerServices;
using UnityEngine;
using VikingLib.Combat.Attacks;

namespace VikingWeapons.Combat
{
    /// <summary>
    /// Manages transient state for weapon secondary mechanics:
    /// 1. Duelist Riposte window and active attack tracking for 1H Swords.
    /// 2. 2-Stage secondary kick-to-pounce combo chaining for Fist/Claw weapons.
    /// </summary>
    public static class WeaponSecondaryStateManager
    {
        // -------------------------------------------------------------
        // 1. Sword Riposte State
        // -------------------------------------------------------------
        private sealed class RiposteInfo
        {
            public float WindowExpiresAt = -100f;
            public Attack? ActiveRiposteAttack;
            public float RiposteStartTime = -100f;
        }

        private static readonly ConditionalWeakTable<Humanoid, RiposteInfo> _riposteStates = new();

        public static void OpenRiposteWindow(Humanoid humanoid, float duration)
        {
            if (humanoid == null || duration <= 0f) return;
            var info = _riposteStates.GetOrCreateValue(humanoid);
            info.WindowExpiresAt = Time.time + duration;
        }

        public static bool IsRiposteEligible(Humanoid humanoid)
        {
            if (humanoid == null || !_riposteStates.TryGetValue(humanoid, out var info)) return false;
            return Time.time <= info.WindowExpiresAt;
        }

        public static void ConsumeRiposte(Humanoid humanoid, Attack attack)
        {
            if (humanoid == null) return;
            var info = _riposteStates.GetOrCreateValue(humanoid);
            info.WindowExpiresAt = -100f;
            info.ActiveRiposteAttack = attack;
            info.RiposteStartTime = Time.time;
        }

        public static bool IsActiveRiposteAttack(Humanoid humanoid, Attack? attack)
        {
            if (humanoid == null || !_riposteStates.TryGetValue(humanoid, out var info)) return false;
            if (attack != null && info.ActiveRiposteAttack == attack) return true;
            return info.RiposteStartTime > 0f && (Time.time - info.RiposteStartTime <= 2.0f);
        }

        public static void ClearRiposteAttack(Attack? attack)
        {
            if (attack == null) return;
            var character = HumanoidAttackHelper.GetCharacter(attack);
            if (character != null && _riposteStates.TryGetValue(character, out var info))
            {
                if (info.ActiveRiposteAttack == attack)
                {
                    info.ActiveRiposteAttack = null;
                    info.RiposteStartTime = -100f;
                }
            }
        }
    }
}
