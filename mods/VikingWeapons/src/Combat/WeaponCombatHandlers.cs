using VikingLib.Combat.Stagger;
using VikingWeapons.Configuration;

namespace VikingWeapons.Combat
{
    public static class WeaponCombatHandlers
    {
        public static void Init()
        {
            StaggerManager.ShieldPoiseMultiplierProvider = (_, isParry) =>
            {
                if (!ModConfig.ModEnabled.Value || !ModConfig.ShieldOverhaulEnabled.Value)
                    return null;

                if (!ModConfig.ShieldPoiseRetaliationEnabled.Value)
                    return 0f;

                return isParry
                    ? ModConfig.ShieldParryPoiseMultiplier.Value
                    : ModConfig.ShieldBlockPoiseRatio.Value;
            };
        }
    }
}
