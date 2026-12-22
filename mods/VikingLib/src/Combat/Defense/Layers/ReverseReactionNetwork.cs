#nullable enable
using HarmonyLib;
using UnityEngine;
using VikingLib.Stats;

namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// Routes reverse weapon/tool durability wear and tactile feedback SFX back to the owning
    /// attacker client cleanly across singleplayer and multiplayer (ZRoutedRpc).
    /// </summary>
    [HarmonyPatch]
    public static class ReverseReactionNetwork
    {
        private const string RpcName = "VikingLib_WeaponWear";
        private static bool _rpcRegistered;

        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        [HarmonyPostfix]
        public static void PostfixZNetSceneAwake()
        {
            EnsureRegistered();
        }

        public static void EnsureRegistered()
        {
            if (ZRoutedRpc.instance == null) return;
            try
            {
                ZRoutedRpc.instance.Register<string, float, Vector3, string>(RpcName, RPC_WeaponWear);
                _rpcRegistered = true;
            }
            catch
            {
                // Already registered for this session
                _rpcRegistered = true;
            }
        }

        public static void ResetRegistration()
        {
            _rpcRegistered = false;
        }

        public static void ApplyWeaponWear(
            Character? attacker,
            ItemDrop.ItemData? weapon,
            string fallbackPrefabId,
            float wearAmount,
            Vector3 hitPoint,
            string? sfxPrefab = null)
        {
            if (wearAmount <= 0.0001f && string.IsNullOrEmpty(sfxPrefab)) return;

            if (attacker == null || attacker == Player.m_localPlayer)
            {
                ApplyLocalWearAndSfx(attacker as Player ?? Player.m_localPlayer, weapon, fallbackPrefabId, wearAmount, hitPoint, sfxPrefab);
                return;
            }

            if (attacker is Player remotePlayer && ZRoutedRpc.instance != null)
            {
                if (!_rpcRegistered) EnsureRegistered();
                var nview = CharacterStatsHelper.GetNView(remotePlayer);
                long peerId = nview != null && nview.IsValid() ? nview.GetZDO().GetOwner() : 0L;
                if (peerId != 0L)
                {
                    ZRoutedRpc.instance.InvokeRoutedRPC(peerId, RpcName, fallbackPrefabId ?? string.Empty, wearAmount, hitPoint, sfxPrefab ?? string.Empty);
                }
            }
        }

        private static void RPC_WeaponWear(long sender, string prefabId, float wearAmount, Vector3 hitPoint, string sfxPrefab)
        {
            ApplyLocalWearAndSfx(Player.m_localPlayer, null, prefabId, wearAmount, hitPoint, sfxPrefab);
        }

        private static void ApplyLocalWearAndSfx(
            Player? player,
            ItemDrop.ItemData? explicitWeapon,
            string? prefabId,
            float wearAmount,
            Vector3 hitPoint,
            string? sfxPrefab)
        {
            if (player != null && wearAmount > 0.0001f)
            {
                ItemDrop.ItemData? targetItem = explicitWeapon ?? player.GetCurrentWeapon();
                if (targetItem == null && !string.IsNullOrEmpty(prefabId))
                {
                    targetItem = CharacterStatsHelper.GetRightItem(player) ?? CharacterStatsHelper.GetLeftItem(player);
                }

                if (targetItem?.m_shared != null && targetItem.m_shared.m_useDurability)
                {
                    float wear = wearAmount * Game.m_durabilityRate;
                    float durEff = CharacterStatManager.GetStat(player, CharacterStatType.DurabilityEfficiency);
                    if (durEff > 0.001f)
                    {
                        wear *= 1f / Mathf.Max(0.01f, 1f + durEff);
                    }
                    targetItem.m_durability = Mathf.Max(0f, targetItem.m_durability - wear);
                }
            }

            if (!string.IsNullOrEmpty(sfxPrefab) && hitPoint != Vector3.zero)
            {
                SpawnFeedbackSfx(sfxPrefab!, hitPoint);
            }
        }

        private static void SpawnFeedbackSfx(string prefabName, Vector3 point)
        {
            if (ZNetScene.instance == null) return;
            GameObject? prefab = ZNetScene.instance.GetPrefab(prefabName);
            if (prefab == null) return;

            GameObject instance = Object.Instantiate(prefab, point, Quaternion.identity);
            if (instance != null && instance.GetComponent<TimedDestruction>() == null)
            {
                Object.Destroy(instance, 5f);
            }
        }
    }
}
