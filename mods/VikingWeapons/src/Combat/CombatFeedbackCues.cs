using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using VikingWeapons.Configuration;

namespace VikingWeapons.Combat
{
    /// <summary>
    /// Subtle, strictly diegetic visual cues for reactive weapon mechanics:
    /// - Clean native <c>fx_crit</c> on Mace Stagger Executioner hits.
    /// </summary>
    public static class CombatFeedbackCues
    {
        public static void PlayStaggerExecutionerHit(Vector3 hitPoint, Vector3 hitDir)
        {
            if (!CanPlay() || hitPoint == Vector3.zero) return;

            Quaternion rot = hitDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(hitDir) : Quaternion.identity;
            SpawnEffect("fx_crit", hitPoint, rot);
        }

        private static bool CanPlay()
        {
            return ModConfig.ModEnabled.Value &&
                   ModConfig.EnableCombatFeedbackCues.Value &&
                   SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null &&
                   ZNetScene.instance != null;
        }

        private static void SpawnEffect(string prefabName, Vector3 pos, Quaternion rot)
        {
            if (pos == Vector3.zero || ZNetScene.instance == null) return;
            var prefab = ZNetScene.instance.GetPrefab(prefabName);
            if (prefab == null) return;

            var inst = Object.Instantiate(prefab, pos, rot);
            if (inst.GetComponent<TimedDestruction>() == null)
            {
                Object.Destroy(inst, 5f);
            }
        }
    }
}
