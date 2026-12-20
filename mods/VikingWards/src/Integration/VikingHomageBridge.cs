using VikingHomage.Core;
using VikingWards.Conduits;

namespace VikingWards.Integration
{
    /// <summary>
    /// Direct strongly-typed bridge to VikingHomage's FavorEngine, boss milestones, and hotkey.
    /// </summary>
    public static class VikingHomageBridge
    {
        public static string GetHotkeyLabel()
        {
            var key = VikingHomage.Configuration.ModConfig.SpellRadialHotkey?.Value ?? UnityEngine.KeyCode.Q;
            return key.ToString();
        }

        public static DeityId ToHomageDeity(DeityType deity)
        {
            return deity switch
            {
                DeityType.Odin => DeityId.Odin,
                DeityType.Thor => DeityId.Thor,
                DeityType.Freya => DeityId.Freya,
                DeityType.Heimdall => DeityId.Heimdall,
                DeityType.Tyr => DeityId.Tyr,
                _ => DeityId.Odin
            };
        }

        public static float GetFavor(Player? player, DeityType deity)
        {
            if (player == null || deity == DeityType.None) return 0f;
            return FavorEngine.GetFavor(player, ToHomageDeity(deity));
        }

        public static float GetFavorCap(Player? player)
        {
            return FavorEngine.GetFavorCap(player);
        }

        public static float GetDisfavorThreshold(Player? player)
        {
            return FavorEngine.GetDisfavorThreshold(player);
        }

        public static float GetOverflowRemainingSeconds(Player? player, DeityType deity)
        {
            if (player == null || deity == DeityType.None) return 0f;
            return FavorEngine.GetOverflowRemainingSeconds(player, ToHomageDeity(deity));
        }

        public static bool HasDefeatedBoss(Player? player, string? bossKey)
        {
            return FavorEngine.HasDefeatedBoss(player, bossKey);
        }

        public static string GetBossDisplayName(string? bossKey)
        {
            return FavorEngine.GetBossDisplayName(bossKey);
        }

        public static bool TrySpendFavor(Player? player, DeityType deity, float amount)
        {
            if (player == null || deity == DeityType.None || amount <= 0f) return false;
            float current = GetFavor(player, deity);
            if (current < amount) return false;
            FavorEngine.SpendFavor(player, ToHomageDeity(deity), amount);
            return true;
        }

        public static float GrantRefundFavor(Player? player, DeityType deity, float amount, float graceSeconds)
        {
            if (player == null || deity == DeityType.None || amount <= 0f) return 0f;
            return FavorEngine.GrantRefundFavor(player, ToHomageDeity(deity), amount, graceSeconds);
        }
    }
}
