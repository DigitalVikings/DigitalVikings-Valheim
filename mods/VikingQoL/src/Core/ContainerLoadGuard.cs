using System;
using System.Reflection;
using HarmonyLib;

namespace VikingQoL.Core
{
    /// <summary>
    /// Guards against async Container.Load() races overwriting non-empty chest ZDOs with empty inventories
    /// and prevents truncated/empty ZPackages from wiping populated inventories.
    /// </summary>
    public static class ContainerLoadGuard
    {
        private static readonly AccessTools.FieldRef<Container, ZNetView> NetViewRef =
            AccessTools.FieldRefAccess<Container, ZNetView>("m_nview");

        private static readonly AccessTools.FieldRef<Container, uint> LastRevisionRef =
            AccessTools.FieldRefAccess<Container, uint>("m_lastRevision");

        private static readonly Func<Container, bool>? LoadDelegate = CreateLoadDelegate();
        private static readonly Action<Container>? SaveDelegate = CreateSaveDelegate();

        private static int _allowEmptySaveDepth;

        private static Func<Container, bool>? CreateLoadDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Container), "Load");
            return method != null ? (Func<Container, bool>)Delegate.CreateDelegate(typeof(Func<Container, bool>), method) : null;
        }

        private static Action<Container>? CreateSaveDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Container), "Save");
            return method != null ? (Action<Container>)Delegate.CreateDelegate(typeof(Action<Container>), method) : null;
        }

        public static ZNetView? GetNetView(Container? container)
        {
            if (container == null || !container)
            {
                return null;
            }

            ZNetView? nview = NetViewRef(container);
            if (nview != null)
            {
                return nview;
            }

            return container.m_rootObjectOverride != null
                ? container.m_rootObjectOverride
                : container.GetComponent<ZNetView>();
        }

        public static bool ZdoHasItemPayload(ZDO? zdo)
        {
            if (zdo == null)
            {
                return false;
            }

            byte[]? payload = zdo.GetByteArray(ZDOVars.s_items);
            return payload != null && payload.Length > 8;
        }

        public static bool EnsureLoadedForReadOrWrite(Container? container)
        {
            if (container == null || !container)
            {
                return false;
            }

            Inventory? inv = container.GetInventory();
            if (inv == null)
            {
                return false;
            }

            ZNetView? nview = GetNetView(container);
            if (nview == null || !nview.IsValid())
            {
                return false;
            }

            ZDO? zdo = nview.GetZDO();
            if (zdo == null)
            {
                return false;
            }

            if (inv.NrOfItems() == 0 && ZdoHasItemPayload(zdo))
            {
                if (ContainerRegistry.IsInUseByOtherPlayer(container))
                {
                    return false;
                }

                LastRevisionRef(container) = uint.MaxValue;
                LoadDelegate?.Invoke(container);

                if (inv.NrOfItems() == 0 && ZdoHasItemPayload(zdo))
                {
                    return false;
                }
            }

            return true;
        }

        public static void InvokeSave(Container container)
        {
            SaveDelegate?.Invoke(container);
        }

        public static IDisposable AllowEmptySave()
        {
            return new EmptySaveScope();
        }

        private static bool ShouldAllowInventoryLoad(Inventory? inv, ZPackage? pkg)
        {
            if (inv == null || inv.NrOfItems() == 0)
            {
                return true;
            }

            if (pkg == null || pkg.Size() == 0)
            {
                return false;
            }

            int savedPos = pkg.GetPos();
            try
            {
                if (pkg.Size() - savedPos < 6)
                {
                    return false;
                }

                int version = pkg.ReadInt();
                if (version >= (int)global::Version.Item.Smaller)
                {
                    ushort count = pkg.ReadUShort();
                    if (count > 0 && pkg.GetPos() >= pkg.Size())
                    {
                        return false;
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                pkg.SetPos(savedPos);
            }
        }

        private readonly struct EmptySaveScope : IDisposable
        {
            public EmptySaveScope()
            {
                _allowEmptySaveDepth++;
            }

            public void Dispose()
            {
                if (_allowEmptySaveDepth > 0)
                {
                    _allowEmptySaveDepth--;
                }
            }
        }

        [HarmonyPatch(typeof(Container), "Save")]
        internal static class ContainerSavePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Container __instance, bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                Inventory? inv = __instance.GetInventory();
                if (inv != null && inv.NrOfItems() == 0 && !__instance.IsInUse() && _allowEmptySaveDepth == 0)
                {
                    ZDO? zdo = GetNetView(__instance)?.GetZDO();
                    if (ZdoHasItemPayload(zdo))
                    {
                        if (Configuration.ModConfig.DiagnosticLogging.Value)
                        {
                            VikingQoLPlugin.Log.LogWarning($"[ContainerLoadGuard] Blocked empty Save() wipe on '{__instance.name}' (ZDO still holds item payload).");
                        }
                        return false;
                    }
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.Load), typeof(ZPackage))]
        internal static class InventoryLoadPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Inventory __instance, ZPackage pkg, bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                return ShouldAllowInventoryLoad(__instance, pkg);
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.Load), typeof(ZPackage), typeof(bool))]
        internal static class InventoryLoadBoolPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Inventory __instance, ZPackage pkg, bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                return ShouldAllowInventoryLoad(__instance, pkg);
            }
        }
    }
}
