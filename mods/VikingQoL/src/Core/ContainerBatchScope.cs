using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace VikingQoL.Core
{
    /// <summary>
    /// Suppresses per-item Container.OnContainerChanged saves during bulk mutations and flushes a single
    /// Inventory.Changed(), Container.Save(), and ZDOMan.ForceSendZDO() on disposal.
    /// </summary>
    public struct ContainerBatchScope : IDisposable
    {
        private static readonly Action<Inventory, bool, bool>? InventoryChangedDelegate = CreateInventoryChangedDelegate();
        private static readonly Dictionary<Container, int> SuppressedContainers = new Dictionary<Container, int>();

        private readonly Container? _container;
        private readonly bool _allowEmptySave;
        private bool _disposed;

        private static Action<Inventory, bool, bool>? CreateInventoryChangedDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Inventory), "Changed", new[] { typeof(bool), typeof(bool) });
            return method != null
                ? (Action<Inventory, bool, bool>)Delegate.CreateDelegate(typeof(Action<Inventory, bool, bool>), method)
                : null;
        }

        public ContainerBatchScope(Container container, bool allowEmptySave)
        {
            _container = container;
            _allowEmptySave = allowEmptySave;
            _disposed = false;

            if (container != null)
            {
                SuppressedContainers.TryGetValue(container, out int depth);
                SuppressedContainers[container] = depth + 1;
            }
        }

        public void Dispose()
        {
            if (_disposed || _container == null)
            {
                return;
            }

            _disposed = true;

            int remainingDepth = 0;
            if (SuppressedContainers.TryGetValue(_container, out int depth))
            {
                remainingDepth = depth - 1;
                if (remainingDepth <= 0)
                {
                    SuppressedContainers.Remove(_container);
                }
                else
                {
                    SuppressedContainers[_container] = remainingDepth;
                }
            }

            if (remainingDepth > 0 || !_container || !_container.IsOwner())
            {
                return;
            }

            Inventory? inv = _container.GetInventory();
            if (inv != null)
            {
                InventoryChangedDelegate?.Invoke(inv, true, false);
            }

            if (_allowEmptySave)
            {
                using (ContainerLoadGuard.AllowEmptySave())
                {
                    ContainerLoadGuard.InvokeSave(_container);
                }
            }
            else
            {
                ContainerLoadGuard.InvokeSave(_container);
            }

            ZDO? zdo = ContainerLoadGuard.GetNetView(_container)?.GetZDO();
            if (zdo != null && ZDOMan.instance != null)
            {
                ZDOMan.instance.ForceSendZDO(zdo.m_uid);
            }
        }

        [HarmonyPatch(typeof(Container), "OnContainerChanged")]
        internal static class ContainerOnContainerChangedPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Container __instance, bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                if (SuppressedContainers.TryGetValue(__instance, out int depth) && depth > 0)
                {
                    return false;
                }

                return true;
            }
        }
    }
}
