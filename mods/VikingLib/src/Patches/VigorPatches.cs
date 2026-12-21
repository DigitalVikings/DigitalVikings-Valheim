using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingLib.Configuration;
using VikingLib.Vigor;

namespace VikingLib.Patches
{
    /// <summary>
    /// Lifecycle, stamina-regen coupling, persistence, and two-step bed interaction patches for the Vigor system.
    /// </summary>
    [HarmonyPatch]
    public static class VigorPatches
    {
        private static readonly AccessTools.FieldRef<Bed, ZNetView> _bedNViewRef =
            AccessTools.FieldRefAccess<Bed, ZNetView>("m_nview");

        private static readonly MethodInfo? _bedGetOwner = AccessTools.Method(typeof(Bed), "GetOwner");
        private static readonly MethodInfo? _bedGetOwnerName = AccessTools.Method(typeof(Bed), "GetOwnerName");
        private static readonly MethodInfo? _bedIsMine = AccessTools.Method(typeof(Bed), "IsMine");
        private static readonly MethodInfo? _bedSetOwner = AccessTools.Method(typeof(Bed), "SetOwner");
        private static readonly MethodInfo? _bedCheckEnemies = AccessTools.Method(typeof(Bed), "CheckEnemies");
        private static readonly MethodInfo? _bedCheckExposure = AccessTools.Method(typeof(Bed), "CheckExposure");
        private static readonly MethodInfo? _bedCheckFire = AccessTools.Method(typeof(Bed), "CheckFire");
        private static readonly MethodInfo? _bedCheckWet = AccessTools.Method(typeof(Bed), "CheckWet");
        private static readonly MethodInfo? _playerTakeInput = AccessTools.Method(typeof(Character), "TakeInput") ?? AccessTools.Method(typeof(Player), "TakeInput");

        // =========================================================================
        // 1. Stamina Regeneration Tracking & Vigor Tick
        // =========================================================================

        [HarmonyPatch(typeof(Player), "UpdateStats", new[] { typeof(float) })]
        [HarmonyPrefix]
        public static void PrefixUpdateStats(Player __instance, out float __state)
        {
            __state = __instance == Player.m_localPlayer ? __instance.GetStamina() : 0f;
        }

        [HarmonyPatch(typeof(Player), "UpdateStats", new[] { typeof(float) })]
        [HarmonyPostfix]
        public static void PostfixUpdateStats(Player __instance, float dt, float __state)
        {
            if (__instance != Player.m_localPlayer) return;
            float gained = Mathf.Max(0f, __instance.GetStamina() - __state);
            VigorManager.Tick(__instance, dt, gained);
        }

        // =========================================================================
        // 2. Save / Load / Spawn / Sleep / Death Lifecycle
        // =========================================================================

        [HarmonyPatch(typeof(Player), nameof(Player.Save))]
        [HarmonyPrefix]
        public static void PrefixSave(Player __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            VigorManager.SaveToCustomData(__instance);
        }

        [HarmonyPatch(typeof(Player), nameof(Player.Load))]
        [HarmonyPostfix]
        public static void PostfixLoad(Player __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            VigorManager.LoadFromCustomData(__instance);
            VigorManager.SyncModifiers(__instance, force: true);
        }

        [HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
        [HarmonyPostfix]
        public static void PostfixOnSpawned(Player __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            VigorManager.SyncModifiers(__instance, force: true);
        }

        [HarmonyPatch(typeof(Player), nameof(Player.SetSleeping))]
        [HarmonyPostfix]
        public static void PostfixSetSleeping(Player __instance, bool sleep)
        {
            if (__instance != Player.m_localPlayer) return;
            if (!sleep)
            {
                VigorManager.OnSleepWakeUp(__instance);
            }
        }

        [HarmonyPatch(typeof(Player), "OnDeath")]
        [HarmonyPostfix]
        public static void PostfixOnDeath(Player __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            VigorManager.OnDeath(__instance);
        }

        [HarmonyPatch(typeof(Player), nameof(Player.AttachStop))]
        [HarmonyPostfix]
        public static void PostfixAttachStop(Player __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            VigorManager.ClearBedState(__instance);
        }

        // =========================================================================
        // 3. Second [E] Press While Lying in Bed -> Initiate Sleep
        // =========================================================================

        [HarmonyPatch(typeof(Player), "Update")]
        [HarmonyPrefix]
        public static void PrefixPlayerUpdate(Player __instance)
        {
            if (__instance != Player.m_localPlayer) return;
            if (!VigorManager.IsActive) return;
            if (!VigorManager.IsLyingInBed(__instance) || VigorManager.IsTryingToSleep(__instance)) return;
            if (__instance.IsSleeping() || !InvokeTakeInput(__instance) || Hud.InRadial()) return;
            if (Time.frameCount <= VigorManager.GetLayDownFrame(__instance)) return;

            if (ZInput.GetButtonDown("Use") || ZInput.GetButtonDown("JoyUse"))
            {
                TryInitiateSleep(__instance, VigorManager.GetRestingBed(__instance));
            }
        }

        // =========================================================================
        // 4. Two-Step Bed Hover & Interact (E = Lay Down / Sleep, Mod+E = Claim / Set Spawn)
        // =========================================================================

        [HarmonyPatch(typeof(Bed), nameof(Bed.GetHoverText))]
        [HarmonyPrefix]
        public static bool PrefixBedGetHoverText(Bed __instance, bool __runOriginal, ref string __result)
        {
            if (!__runOriginal) return false;
            if (!VigorManager.IsActive) return true;

            long owner = InvokeGetOwner(__instance);
            string ownerName = InvokeGetOwnerName(__instance);
            string modLabel = GetModifierLabel();

            if (owner == 0L || string.IsNullOrEmpty(ownerName))
            {
                __result = Localization.instance.Localize(
                    $"$piece_bed_unclaimed\n[<color=yellow><b>$KEY_Use</b></color>] Lay Down\n[<color=yellow><b>{modLabel} + $KEY_Use</b></color>] $piece_bed_claim");
                return false;
            }

            string text = ownerName + "'s $piece_bed";
            if (InvokeIsMine(__instance))
            {
                if (__instance.IsCurrent())
                {
                    __result = Localization.instance.Localize(
                        text + "\n[<color=yellow><b>$KEY_Use</b></color>] Lay Down");
                }
                else
                {
                    __result = Localization.instance.Localize(
                        text + $"\n[<color=yellow><b>$KEY_Use</b></color>] Lay Down\n[<color=yellow><b>{modLabel} + $KEY_Use</b></color>] $piece_bed_setspawn");
                }
                return false;
            }

            __result = Localization.instance.Localize(text);
            return false;
        }

        [HarmonyPatch(typeof(Bed), nameof(Bed.Interact))]
        [HarmonyPrefix]
        public static bool PrefixBedInteract(Bed __instance, Humanoid human, bool repeat, bool alt, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal) return false;
            if (!VigorManager.IsActive) return true;

            if (repeat || human is not Player player)
            {
                __result = false;
                return false;
            }

            var nview = _bedNViewRef(__instance);
            if (nview == null || nview.GetZDO() == null)
            {
                __result = false;
                return false;
            }

            long owner = InvokeGetOwner(__instance);
            bool isMine = InvokeIsMine(__instance);

            if (owner != 0L && !isMine)
            {
                __result = false;
                return false;
            }

            // Case A: Modifier + Use -> Claim / Set Spawn
            if (IsSetSpawnModifierHeld())
            {
                if (owner == 0L)
                {
                    if (!InvokeCheckExposure(__instance, player))
                    {
                        __result = false;
                        return false;
                    }

                    long playerId = Game.instance.GetPlayerProfile().GetPlayerID();
                    string playerName = Game.instance.GetPlayerProfile().GetName();
                    InvokeSetOwner(__instance, playerId, playerName);
                    Game.instance.GetPlayerProfile().SetCustomSpawnPoint(__instance.GetSpawnPoint());
                    player.Message(MessageHud.MessageType.Center, "$msg_spawnpointset");
                }
                else if (isMine)
                {
                    if (__instance.IsCurrent())
                    {
                        player.Message(MessageHud.MessageType.Center, "$msg_spawnpointset");
                    }
                    else if (InvokeCheckExposure(__instance, player))
                    {
                        Game.instance.GetPlayerProfile().SetCustomSpawnPoint(__instance.GetSpawnPoint());
                        player.Message(MessageHud.MessageType.Center, "$msg_spawnpointset");
                    }
                }

                __result = false;
                return false;
            }

            // Case B: Plain Use -> Lay Down (or advance to Sleep if already lying in this bed)
            if (VigorManager.GetRestingBed(player) == __instance && player.IsAttached())
            {
                if (Time.frameCount > VigorManager.GetLayDownFrame(player))
                {
                    TryInitiateSleep(player, __instance);
                }
                __result = false;
                return false;
            }

            if (!player.IsAttached())
            {
                player.AttachStart(__instance.m_spawnPoint, __instance.gameObject, hideWeapons: true, isBed: false, onShip: false, "attach_bed", new Vector3(0f, 0.5f, 0f));
                VigorManager.SetBedState(player, __instance, tryingToSleep: false);

                string hint = EnvMan.CanSleep()
                    ? "Resting in bed — Press [E] to sleep"
                    : "Resting in bed — Recovering Vigor";
                player.Message(MessageHud.MessageType.Center, hint);
            }

            __result = false;
            return false;
        }

        private static void TryInitiateSleep(Player player, Bed? bed)
        {
            if (player == null || bed == null) return;

            if (!EnvMan.CanSleep())
            {
                player.Message(MessageHud.MessageType.Center, "$msg_cantsleep");
                return;
            }

            if (!InvokeCheckEnemies(bed, player)) return;
            if (!InvokeCheckExposure(bed, player)) return;
            if (!InvokeCheckFire(bed, player)) return;
            if (!InvokeCheckWet(bed, player)) return;

            VigorManager.SetBedState(player, bed, tryingToSleep: true);

            var nview = player.GetComponent<ZNetView>();
            if (nview != null && nview.IsValid())
            {
                nview.GetZDO()?.Set(ZDOVars.s_inBed, true);
            }
        }

        private static bool IsSetSpawnModifierHeld()
        {
            KeyCode key = ModConfig.BedSetSpawnModifierKey != null ? ModConfig.BedSetSpawnModifierKey.Value : KeyCode.LeftAlt;
            return key switch
            {
                KeyCode.LeftAlt or KeyCode.RightAlt => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt),
                KeyCode.LeftShift or KeyCode.RightShift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                KeyCode.LeftControl or KeyCode.RightControl => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
                _ => Input.GetKey(key)
            };
        }

        private static string GetModifierLabel()
        {
            KeyCode key = ModConfig.BedSetSpawnModifierKey != null ? ModConfig.BedSetSpawnModifierKey.Value : KeyCode.LeftAlt;
            return key switch
            {
                KeyCode.LeftAlt or KeyCode.RightAlt => "Alt",
                KeyCode.LeftShift or KeyCode.RightShift => "Shift",
                KeyCode.LeftControl or KeyCode.RightControl => "Ctrl",
                _ => key.ToString()
            };
        }

        private static long InvokeGetOwner(Bed bed) =>
            _bedGetOwner != null ? (long)_bedGetOwner.Invoke(bed, null) : 0L;

        private static string InvokeGetOwnerName(Bed bed) =>
            _bedGetOwnerName != null ? (string)_bedGetOwnerName.Invoke(bed, null) : string.Empty;

        private static bool InvokeIsMine(Bed bed) =>
            _bedIsMine != null && (bool)_bedIsMine.Invoke(bed, null);

        private static void InvokeSetOwner(Bed bed, long uid, string name) =>
            _bedSetOwner?.Invoke(bed, new object[] { uid, name });

        private static bool InvokeCheckEnemies(Bed bed, Player player) =>
            _bedCheckEnemies == null || (bool)_bedCheckEnemies.Invoke(bed, new object[] { player });

        private static bool InvokeCheckExposure(Bed bed, Player player) =>
            _bedCheckExposure == null || (bool)_bedCheckExposure.Invoke(bed, new object[] { player });

        private static bool InvokeCheckFire(Bed bed, Player player) =>
            _bedCheckFire == null || (bool)_bedCheckFire.Invoke(bed, new object[] { player });

        private static bool InvokeCheckWet(Bed bed, Player player) =>
            _bedCheckWet == null || (bool)_bedCheckWet.Invoke(bed, new object[] { player });

        private static bool InvokeTakeInput(Player player) =>
            _playerTakeInput == null || (bool)_playerTakeInput.Invoke(player, null);
    }
}
