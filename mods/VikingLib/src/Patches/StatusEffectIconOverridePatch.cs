using HarmonyLib;
using VikingLib.StatusEffects;

namespace VikingLib.Patches
{
    /// <summary>
    /// Applies optional custom status effect icon overrides from <see cref="StatusEffectIconOverrideRegistry"/>
    /// whenever Valheim initializes or copies <see cref="ObjectDB"/>.
    /// </summary>
    [HarmonyPatch]
    public static class StatusEffectIconOverridePatch
    {
        [HarmonyPatch(typeof(ObjectDB), "Awake")]
        [HarmonyPostfix]
        public static void PostfixAwake(ObjectDB __instance)
        {
            StatusEffectIconOverrideRegistry.ApplyOverrides(__instance);
        }

        [HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.CopyOtherDB))]
        [HarmonyPostfix]
        public static void PostfixCopyOtherDB(ObjectDB __instance)
        {
            StatusEffectIconOverrideRegistry.ApplyOverrides(__instance);
        }
    }
}
