using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.Configuration;

namespace VikingQoL.Core
{
    public enum TxOperation : byte
    {
        Consume = 0,
        Withdraw = 1,
        Deposit = 2,
        Sort = 3
    }

    public enum TxStatus : byte
    {
        Committed = 0,
        Partial = 1,
        NotOwnerForwardRejected = 2,
        AccessDenied = 3,
        OutOfRange = 4,
        ChestNotReady = 5,
        InvalidContainer = 6,
        InventoryFull = 7
    }

    public struct TxItemSpec
    {
        public string PrefabName;
        public string SharedName;
        public int Amount;
        public int Quality;
        public int Variant;
        public long CrafterID;
        public string CrafterName;
        public int WorldLevel;
        public float Durability;
        public bool PickedUp;
        public bool Cheated;
        public Dictionary<string, string>? CustomData;

        public TxItemSpec WithAmount(int newAmount)
        {
            TxItemSpec copy = this;
            copy.Amount = newAmount;
            if (CustomData != null)
            {
                copy.CustomData = new Dictionary<string, string>(CustomData);
            }
            return copy;
        }
    }

    /// <summary>
    /// Owner-routed multiplayer chest transaction service.
    /// Never calls ClaimOwnership() and never directly mutates non-owned Container inventories.
    /// </summary>
    public static class ContainerTransactionService
    {
        private const string RpcTxRequest = "VQoL_TxRequest";
        private const string RpcTxResponse = "VQoL_TxResponse";
        private const string RpcSetLabel = "VQoL_SetLabel";
        private const float PendingTtlSeconds = 6f;

        private readonly struct ContainerKey : IEquatable<ContainerKey>
        {
            public readonly ZDOID ZdoId;
            public readonly int LocalX;
            public readonly int LocalY;
            public readonly int LocalZ;

            public ContainerKey(ZDOID zdoId, Vector3 localPos)
            {
                ZdoId = zdoId;
                LocalX = Mathf.RoundToInt(localPos.x * 100f);
                LocalY = Mathf.RoundToInt(localPos.y * 100f);
                LocalZ = Mathf.RoundToInt(localPos.z * 100f);
            }

            public bool Equals(ContainerKey other)
            {
                return ZdoId == other.ZdoId
                    && LocalX == other.LocalX
                    && LocalY == other.LocalY
                    && LocalZ == other.LocalZ;
            }

            public override bool Equals(object? obj) => obj is ContainerKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = ZdoId.GetHashCode();
                    hash = (hash * 397) ^ LocalX;
                    hash = (hash * 397) ^ LocalY;
                    hash = (hash * 397) ^ LocalZ;
                    return hash;
                }
            }
        }

        private sealed class PendingDebitEntry
        {
            public long TxId;
            public ContainerKey Key;
            public string SharedName = string.Empty;
            public int Quality;
            public int Amount;
            public uint ZdoRevisionAtSend;
            public int ExpectedRemaining;
            public float ExpiresAt;
        }

        private sealed class PendingTxRecord
        {
            public long TxId;
            public TxOperation Operation;
            public ZDOID ZdoId;
            public Vector3 LocalPos;
            public bool AllowVehicles;
            public bool LeaveOne;
            public float MaxRange;
            public long TargetPeerId;
            public int RetryCount;
            public float ExpiresAt;
            public List<TxItemSpec> Items = new List<TxItemSpec>();
            public ZDOID RefundZdoId;
            public Vector3 RefundLocalPos;
            public Action<List<TxItemSpec>>? OnWithdrawComplete;
        }

        private static readonly AccessTools.FieldRef<List<PrivateArea>>? AllPrivateAreasRef = CreateAllPrivateAreasRef();
        private static readonly AccessTools.FieldRef<PrivateArea, Piece>? PrivateAreaPieceRef = CreatePrivateAreaPieceRef();
        private static readonly Func<PrivateArea, bool>? PrivateAreaIsEnabled = CreatePrivateAreaIsEnabled();
        private static readonly Func<PrivateArea, Vector3, float, bool>? PrivateAreaIsInside = CreatePrivateAreaIsInside();
        private static readonly Func<PrivateArea, long, bool>? PrivateAreaIsPermitted = CreatePrivateAreaIsPermitted();

        private static readonly List<PendingDebitEntry> PendingDebits = new List<PendingDebitEntry>();
        private static readonly Dictionary<long, PendingTxRecord> PendingTransactions = new Dictionary<long, PendingTxRecord>();

        private static WeakReference<ZRoutedRpc>? _registeredRpc;
        private static long _nextTxId = 1;
        private static float _lastPruneTime;

        private static AccessTools.FieldRef<List<PrivateArea>>? CreateAllPrivateAreasRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(PrivateArea), "m_allAreas");
            return f != null ? AccessTools.StaticFieldRefAccess<List<PrivateArea>>(f) : null;
        }

        private static AccessTools.FieldRef<PrivateArea, Piece>? CreatePrivateAreaPieceRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(PrivateArea), "m_piece");
            return f != null ? AccessTools.FieldRefAccess<PrivateArea, Piece>("m_piece") : null;
        }

        private static Func<PrivateArea, bool>? CreatePrivateAreaIsEnabled()
        {
            MethodInfo? m = AccessTools.Method(typeof(PrivateArea), "IsEnabled");
            return m != null ? (Func<PrivateArea, bool>)Delegate.CreateDelegate(typeof(Func<PrivateArea, bool>), m) : null;
        }

        private static Func<PrivateArea, Vector3, float, bool>? CreatePrivateAreaIsInside()
        {
            MethodInfo? m = AccessTools.Method(typeof(PrivateArea), "IsInside", new[] { typeof(Vector3), typeof(float) });
            return m != null ? (Func<PrivateArea, Vector3, float, bool>)Delegate.CreateDelegate(typeof(Func<PrivateArea, Vector3, float, bool>), m) : null;
        }

        private static Func<PrivateArea, long, bool>? CreatePrivateAreaIsPermitted()
        {
            MethodInfo? m = AccessTools.Method(typeof(PrivateArea), "IsPermitted", new[] { typeof(long) });
            return m != null ? (Func<PrivateArea, long, bool>)Delegate.CreateDelegate(typeof(Func<PrivateArea, long, bool>), m) : null;
        }

        public static void ClearPendingState()
        {
            PendingDebits.Clear();
            PendingTransactions.Clear();
        }

        public static void TickTimeouts()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _lastPruneTime < 0.5f)
            {
                return;
            }
            _lastPruneTime = now;

            PruneExpiredDebits(now);

            if (PendingTransactions.Count == 0)
            {
                return;
            }

            List<long>? expiredIds = null;
            foreach (KeyValuePair<long, PendingTxRecord> kv in PendingTransactions)
            {
                if (now >= kv.Value.ExpiresAt)
                {
                    expiredIds ??= new List<long>();
                    expiredIds.Add(kv.Key);
                }
            }

            if (expiredIds == null)
            {
                return;
            }

            for (int i = 0; i < expiredIds.Count; i++)
            {
                long id = expiredIds[i];
                if (PendingTransactions.TryGetValue(id, out PendingTxRecord? rec))
                {
                    PendingTransactions.Remove(id);
                    RemovePendingDebitsForTx(id);

                    if (rec.Operation == TxOperation.Deposit)
                    {
                        RefundDepositItems(rec, rec.Items);
                        if (Configuration.ModConfig.DiagnosticLogging.Value)
                        {
                            VikingQoLPlugin.Log.LogWarning($"[TxService] Deposit tx {id} timed out; refunded {rec.Items.Count} item stack(s).");
                        }
                    }
                }
            }
        }

        public static int GetAvailableCount(Container container, string sharedName, int quality = -1)
        {
            return GetAvailableCount(container, sharedName, quality, leaveOne: false);
        }

        public static int GetAvailableCount(Container container, string sharedName, int quality, bool leaveOne)
        {
            TickTimeouts();

            if (!ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
            {
                return 0;
            }

            Inventory? inv = container.GetInventory();
            if (inv == null)
            {
                return 0;
            }

            int rawCount = inv.CountItems(sharedName, quality);
            if (rawCount <= 0)
            {
                return 0;
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || zdo == null || nview.IsOwner())
            {
                return leaveOne ? Mathf.Max(0, rawCount - 1) : rawCount;
            }

            PruneExpiredDebits(Time.realtimeSinceStartup);

            int reserved = 0;
            if (PendingDebits.Count > 0)
            {
                Vector3 localPos = GetLocalPositionRelativeToNetView(container);
                ContainerKey key = new ContainerKey(zdo.m_uid, localPos);

                for (int i = PendingDebits.Count - 1; i >= 0; i--)
                {
                    PendingDebitEntry debit = PendingDebits[i];
                    if (!debit.Key.Equals(key))
                    {
                        continue;
                    }

                    if (zdo.DataRevision > debit.ZdoRevisionAtSend && (quality < 0 || debit.Quality == quality) && debit.SharedName == sharedName)
                    {
                        if (rawCount <= debit.ExpectedRemaining)
                        {
                            PendingDebits.RemoveAt(i);
                            continue;
                        }
                    }

                    if (debit.SharedName == sharedName && (quality < 0 || debit.Quality < 0 || debit.Quality == quality))
                    {
                        reserved += debit.Amount;
                    }
                }
            }

            int netCount = Mathf.Max(0, rawCount - reserved);
            return leaveOne ? Mathf.Max(0, netCount - 1) : netCount;
        }

        public static int ConsumeFromContainers(
            Player player,
            IReadOnlyList<Container> containers,
            string sharedName,
            int quality,
            int amountNeeded,
            float maxRange,
            bool allowVehicles)
        {
            return ConsumeFromContainers(player, containers, sharedName, quality, amountNeeded, maxRange, allowVehicles, leaveOne: false);
        }

        public static int ConsumeFromContainers(
            Player player,
            IReadOnlyList<Container> containers,
            string sharedName,
            int quality,
            int amountNeeded,
            float maxRange,
            bool allowVehicles,
            bool leaveOne)
        {
            if (amountNeeded <= 0 || containers.Count == 0)
            {
                return 0;
            }

            int remaining = amountNeeded;
            for (int i = 0; i < containers.Count && remaining > 0; i++)
            {
                Container container = containers[i];
                int available = GetAvailableCount(container, sharedName, quality, leaveOne);
                if (available <= 0)
                {
                    continue;
                }

                int toTake = Math.Min(remaining, available);
                var specs = new List<TxItemSpec>(1)
                {
                    new TxItemSpec
                    {
                        PrefabName = string.Empty,
                        SharedName = sharedName,
                        Amount = toTake,
                        Quality = quality,
                        CrafterName = string.Empty
                    }
                };

                int taken = ExecuteOrDispatch(
                    player,
                    container,
                    TxOperation.Consume,
                    specs,
                    maxRange,
                    allowVehicles,
                    leaveOne,
                    out _);

                remaining -= taken;
            }

            return amountNeeded - remaining;
        }

        public static void ConsumeBatchAcrossContainers(
            Player player,
            IReadOnlyList<Container> containers,
            IReadOnlyList<(string sharedName, int itemQuality, int deficit)> deficits,
            float maxRange,
            bool allowVehicles)
        {
            ConsumeBatchAcrossContainers(player, containers, deficits, maxRange, allowVehicles, leaveOne: false);
        }

        public static void ConsumeBatchAcrossContainers(
            Player player,
            IReadOnlyList<Container> containers,
            IReadOnlyList<(string sharedName, int itemQuality, int deficit)> deficits,
            float maxRange,
            bool allowVehicles,
            bool leaveOne)
        {
            if (deficits.Count == 0 || containers.Count == 0)
            {
                return;
            }

            int[] remaining = new int[deficits.Count];
            for (int d = 0; d < deficits.Count; d++)
            {
                remaining[d] = deficits[d].deficit;
            }

            for (int c = 0; c < containers.Count; c++)
            {
                Container container = containers[c];
                List<TxItemSpec>? batchForChest = null;

                for (int d = 0; d < deficits.Count; d++)
                {
                    if (remaining[d] <= 0)
                    {
                        continue;
                    }

                    (string sharedName, int itemQuality, int _) = deficits[d];
                    int avail = GetAvailableCount(container, sharedName, itemQuality, leaveOne);
                    if (avail <= 0)
                    {
                        continue;
                    }

                    int take = Math.Min(remaining[d], avail);
                    remaining[d] -= take;

                    batchForChest ??= new List<TxItemSpec>();
                    batchForChest.Add(new TxItemSpec
                    {
                        PrefabName = string.Empty,
                        SharedName = sharedName,
                        Amount = take,
                        Quality = itemQuality,
                        CrafterName = string.Empty
                    });
                }

                if (batchForChest != null && batchForChest.Count > 0)
                {
                    ExecuteOrDispatch(
                        player,
                        container,
                        TxOperation.Consume,
                        batchForChest,
                        maxRange,
                        allowVehicles,
                        leaveOne,
                        out _);
                }
            }
        }

        public static int WithdrawBatchFromContainer(
            Player player,
            Container container,
            List<TxItemSpec> specs,
            float maxRange,
            bool allowVehicles,
            bool leaveOne)
        {
            if (specs.Count == 0)
            {
                return 0;
            }

            int withdrawn = ExecuteOrDispatch(
                player,
                container,
                TxOperation.Withdraw,
                specs,
                maxRange,
                allowVehicles,
                leaveOne,
                out List<TxItemSpec>? localPayloads);

            if (localPayloads != null && localPayloads.Count > 0)
            {
                GiveItemsToPlayer(player, localPayloads);
            }

            return withdrawn;
        }

        /// <summary>
        /// Withdraws matching items from a container (local or remote owner) and invokes
        /// <paramref name="onWithdrawn"/> strictly with the actually debited item payloads.
        /// </summary>
        public static void WithdrawForCallback(
            Player player,
            Container container,
            List<TxItemSpec> specs,
            float maxRange,
            bool allowVehicles,
            bool leaveOne,
            Action<List<TxItemSpec>> onWithdrawn)
        {
            if (player == null || container == null || specs.Count == 0 || onWithdrawn == null)
            {
                return;
            }

            ExecuteOrDispatch(
                player,
                container,
                TxOperation.Withdraw,
                specs,
                maxRange,
                allowVehicles,
                leaveOne,
                out List<TxItemSpec>? localPayloads,
                onWithdrawn);

            if (localPayloads != null && localPayloads.Count > 0)
            {
                onWithdrawn(localPayloads);
            }
        }

        public static int DepositBatchToContainer(
            Player player,
            Container container,
            List<(ItemDrop.ItemData item, int amount)> itemsToDeposit,
            float maxRange,
            bool allowVehicles)
        {
            if (itemsToDeposit.Count == 0 || player == null)
            {
                return 0;
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null)
            {
                return 0;
            }

            if (!ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
            {
                return 0;
            }

            Inventory playerInv = player.GetInventory();

            if (nview.IsOwner())
            {
                Inventory? chestInv = container.GetInventory();
                if (chestInv == null)
                {
                    return 0;
                }

                int totalMoved = 0;
                using (new ContainerBatchScope(container, allowEmptySave: true))
                {
                    for (int i = 0; i < itemsToDeposit.Count; i++)
                    {
                        (ItemDrop.ItemData sourceItem, int desiredAmount) = itemsToDeposit[i];
                        if (sourceItem == null || desiredAmount <= 0 || sourceItem.m_stack <= 0)
                        {
                            continue;
                        }

                        int moveAmount = Math.Min(desiredAmount, sourceItem.m_stack);
                        ItemDrop.ItemData clone = sourceItem.Clone();
                        clone.m_stack = moveAmount;
                        clone.m_equipped = false;

                        bool fullFit = chestInv.AddItem(clone);
                        int leftover = fullFit ? 0 : clone.m_stack;
                        int added = moveAmount - leftover;

                        if (added > 0)
                        {
                            playerInv.RemoveItem(sourceItem, added);
                            totalMoved += added;
                        }
                    }
                }

                return totalMoved;
            }

            // Non-owned chest: never mutate remote m_inventory directly and never call ClaimOwnership().
            // Move items from player inventory into PendingDepositEscrow until VQoL_TxResponse confirms.
            long ownerPeer = zdo.GetOwner();
            if (ownerPeer == 0L || ZRoutedRpc.instance == null)
            {
                return 0;
            }

            var escrowSpecs = new List<TxItemSpec>(itemsToDeposit.Count);
            int totalEscrowed = 0;

            for (int i = 0; i < itemsToDeposit.Count; i++)
            {
                (ItemDrop.ItemData sourceItem, int desiredAmount) = itemsToDeposit[i];
                if (sourceItem == null || desiredAmount <= 0 || sourceItem.m_stack <= 0)
                {
                    continue;
                }

                int moveAmount = Math.Min(desiredAmount, sourceItem.m_stack);
                TxItemSpec spec = FromItemData(sourceItem, moveAmount);
                if (playerInv.RemoveItem(sourceItem, moveAmount))
                {
                    escrowSpecs.Add(spec);
                    totalEscrowed += moveAmount;
                }
            }

            if (escrowSpecs.Count == 0)
            {
                return 0;
            }

            Vector3 localPos = GetLocalPositionRelativeToNetView(container);
            long txId = _nextTxId++;
            var record = new PendingTxRecord
            {
                TxId = txId,
                Operation = TxOperation.Deposit,
                ZdoId = zdo.m_uid,
                LocalPos = localPos,
                AllowVehicles = allowVehicles,
                LeaveOne = false,
                MaxRange = maxRange,
                TargetPeerId = ownerPeer,
                RetryCount = 0,
                ExpiresAt = Time.realtimeSinceStartup + PendingTtlSeconds,
                Items = escrowSpecs
            };

            PendingTransactions[txId] = record;
            SendTxRequest(ownerPeer, player.GetPlayerID(), record);
            return totalEscrowed;
        }

        public static bool SortContainer(
            Player player,
            Container container,
            SortCriteriaMode criteria,
            float maxRange = 16f,
            bool allowVehicles = true)
        {
            if (player == null || container == null || !container)
            {
                return false;
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null)
            {
                return false;
            }

            if (!ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
            {
                return false;
            }

            if (nview.IsOwner())
            {
                Inventory? inv = container.GetInventory();
                if (inv == null)
                {
                    return false;
                }

                using (new ContainerBatchScope(container, allowEmptySave: true))
                {
                    SortInventoryInPlace(inv, criteria);
                }

                return true;
            }

            long ownerPeer = zdo.GetOwner();
            if (ownerPeer == 0L || ZRoutedRpc.instance == null)
            {
                return false;
            }

            Vector3 localPos = GetLocalPositionRelativeToNetView(container);
            long txId = _nextTxId++;
            var specs = new List<TxItemSpec>(1)
            {
                new TxItemSpec
                {
                    PrefabName = string.Empty,
                    SharedName = string.Empty,
                    Amount = (int)criteria,
                    CrafterName = string.Empty
                }
            };

            var record = new PendingTxRecord
            {
                TxId = txId,
                Operation = TxOperation.Sort,
                ZdoId = zdo.m_uid,
                LocalPos = localPos,
                AllowVehicles = allowVehicles,
                LeaveOne = false,
                MaxRange = maxRange,
                TargetPeerId = ownerPeer,
                RetryCount = 0,
                ExpiresAt = Time.realtimeSinceStartup + PendingTtlSeconds,
                Items = specs
            };

            PendingTransactions[txId] = record;
            SendTxRequest(ownerPeer, player.GetPlayerID(), record);
            return true;
        }

        public static int UnloadVehicleToContainers(
            Player player,
            Container vehicle,
            IReadOnlyList<Container> destContainers,
            float maxRange,
            Action<int>? onAsyncCompleted = null)
        {
            if (player == null || vehicle == null || !vehicle || destContainers.Count == 0)
            {
                return 0;
            }

            ZNetView? vehicleNview = ContainerLoadGuard.GetNetView(vehicle);
            ZDO? vehicleZdo = vehicleNview?.GetZDO();
            if (vehicleNview == null || !vehicleNview.IsValid() || vehicleZdo == null)
            {
                return 0;
            }

            if (!ContainerLoadGuard.EnsureLoadedForReadOrWrite(vehicle))
            {
                return 0;
            }

            Inventory? vehicleInv = vehicle.GetInventory();
            if (vehicleInv == null || vehicleInv.NrOfItems() == 0)
            {
                return 0;
            }

            List<ItemDrop.ItemData> sourceItems = vehicleInv.GetAllItems();
            if (sourceItems.Count == 0)
            {
                return 0;
            }

            var snapshot = new List<ItemDrop.ItemData>(sourceItems.Count);
            var remainingPerItem = new Dictionary<ItemDrop.ItemData, int>(sourceItems.Count);
            for (int i = 0; i < sourceItems.Count; i++)
            {
                ItemDrop.ItemData item = sourceItems[i];
                if (item != null && item.m_stack > 0)
                {
                    snapshot.Add(item);
                    remainingPerItem[item] = item.m_stack;
                }
            }

            if (snapshot.Count == 0)
            {
                return 0;
            }

            if (vehicleNview.IsOwner())
            {
                int totalMoved = 0;
                Vector3 vehicleLocalPos = GetLocalPositionRelativeToNetView(vehicle);

                using (new ContainerBatchScope(vehicle, allowEmptySave: true))
                {
                    for (int c = 0; c < destContainers.Count; c++)
                    {
                        Container dest = destContainers[c];
                        if (dest == null || dest == vehicle || ContainerRegistry.IsInUseByOtherPlayer(dest) || !ContainerLoadGuard.EnsureLoadedForReadOrWrite(dest))
                        {
                            continue;
                        }

                        Inventory? destInv = dest.GetInventory();
                        ZNetView? destNview = ContainerLoadGuard.GetNetView(dest);
                        ZDO? destZdo = destNview?.GetZDO();
                        if (destInv == null || destNview == null || !destNview.IsValid() || destZdo == null)
                        {
                            continue;
                        }

                        int emptySlots = Math.Max(0, destInv.GetEmptySlots());
                        var batchForDest = new List<(ItemDrop.ItemData item, int amount)>();

                        for (int i = 0; i < snapshot.Count; i++)
                        {
                            ItemDrop.ItemData item = snapshot[i];
                            if (!remainingPerItem.TryGetValue(item, out int remaining) || remaining <= 0)
                            {
                                continue;
                            }

                            if (!destInv.ContainsItemByName(item.m_shared.m_name))
                            {
                                continue;
                            }

                            int stackSpace = destInv.FindFreeStackSpace(item.m_shared.m_name, item.m_worldLevel);
                            int maxNewStackRoom = emptySlots * Math.Max(1, item.m_shared.m_maxStackSize);
                            int capacity = stackSpace + maxNewStackRoom;
                            if (capacity <= 0)
                            {
                                continue;
                            }

                            int sendAmount = Math.Min(remaining, capacity);
                            batchForDest.Add((item, sendAmount));

                            int overflow = Math.Max(0, sendAmount - stackSpace);
                            if (overflow > 0)
                            {
                                int maxStack = Math.Max(1, item.m_shared.m_maxStackSize);
                                int slotsUsed = (overflow + maxStack - 1) / maxStack;
                                emptySlots = Math.Max(0, emptySlots - slotsUsed);
                            }

                            remainingPerItem[item] = remaining - sendAmount;
                        }

                        if (batchForDest.Count == 0)
                        {
                            continue;
                        }

                        if (destNview.IsOwner())
                        {
                            using (new ContainerBatchScope(dest, allowEmptySave: true))
                            {
                                for (int i = 0; i < batchForDest.Count; i++)
                                {
                                    (ItemDrop.ItemData src, int amt) = batchForDest[i];
                                    if (src == null || amt <= 0 || src.m_stack <= 0)
                                    {
                                        continue;
                                    }

                                    int moveAmount = Math.Min(amt, src.m_stack);
                                    ItemDrop.ItemData clone = src.Clone();
                                    clone.m_stack = moveAmount;
                                    clone.m_equipped = false;

                                    bool fullFit = destInv.AddItem(clone);
                                    int leftover = fullFit ? 0 : clone.m_stack;
                                    int added = moveAmount - leftover;
                                    if (added > 0)
                                    {
                                        vehicleInv.RemoveItem(src, added);
                                        totalMoved += added;
                                    }
                                }
                            }
                        }
                        else
                        {
                            long ownerPeer = destZdo.GetOwner();
                            if (ownerPeer == 0L || ZRoutedRpc.instance == null)
                            {
                                continue;
                            }

                            var escrowSpecs = new List<TxItemSpec>(batchForDest.Count);
                            int escrowed = 0;
                            for (int i = 0; i < batchForDest.Count; i++)
                            {
                                (ItemDrop.ItemData src, int amt) = batchForDest[i];
                                if (src == null || amt <= 0 || src.m_stack <= 0)
                                {
                                    continue;
                                }

                                int moveAmount = Math.Min(amt, src.m_stack);
                                TxItemSpec spec = FromItemData(src, moveAmount);
                                if (vehicleInv.RemoveItem(src, moveAmount))
                                {
                                    escrowSpecs.Add(spec);
                                    escrowed += moveAmount;
                                }
                            }

                            if (escrowSpecs.Count > 0)
                            {
                                long txId = _nextTxId++;
                                var record = new PendingTxRecord
                                {
                                    TxId = txId,
                                    Operation = TxOperation.Deposit,
                                    ZdoId = destZdo.m_uid,
                                    LocalPos = GetLocalPositionRelativeToNetView(dest),
                                    AllowVehicles = false,
                                    LeaveOne = false,
                                    MaxRange = maxRange,
                                    TargetPeerId = ownerPeer,
                                    RetryCount = 0,
                                    ExpiresAt = Time.realtimeSinceStartup + PendingTtlSeconds,
                                    Items = escrowSpecs,
                                    RefundZdoId = vehicleZdo.m_uid,
                                    RefundLocalPos = vehicleLocalPos
                                };
                                PendingTransactions[txId] = record;
                                SendTxRequest(ownerPeer, player.GetPlayerID(), record);
                                totalMoved += escrowed;
                            }
                        }
                    }
                }

                return totalMoved;
            }

            // Remote-owned vehicle: never call ClaimOwnership(). Request Withdraw from vehicle owner and deposit on response.
            long vehicleOwner = vehicleZdo.GetOwner();
            if (vehicleOwner == 0L || ZRoutedRpc.instance == null)
            {
                return 0;
            }

            var withdrawSpecs = new List<TxItemSpec>();
            var destListCopy = new List<Container>(destContainers);

            for (int c = 0; c < destListCopy.Count; c++)
            {
                Container dest = destListCopy[c];
                if (dest == null || dest == vehicle || ContainerRegistry.IsInUseByOtherPlayer(dest) || !ContainerLoadGuard.EnsureLoadedForReadOrWrite(dest))
                {
                    continue;
                }

                Inventory? destInv = dest.GetInventory();
                if (destInv == null)
                {
                    continue;
                }

                int emptySlots = Math.Max(0, destInv.GetEmptySlots());
                for (int i = 0; i < snapshot.Count; i++)
                {
                    ItemDrop.ItemData item = snapshot[i];
                    if (!remainingPerItem.TryGetValue(item, out int remaining) || remaining <= 0)
                    {
                        continue;
                    }

                    if (!destInv.ContainsItemByName(item.m_shared.m_name))
                    {
                        continue;
                    }

                    int stackSpace = destInv.FindFreeStackSpace(item.m_shared.m_name, item.m_worldLevel);
                    int capacity = stackSpace + emptySlots * Math.Max(1, item.m_shared.m_maxStackSize);
                    if (capacity <= 0)
                    {
                        continue;
                    }

                    int pullAmount = Math.Min(remaining, capacity);
                    withdrawSpecs.Add(FromItemData(item, pullAmount));

                    int overflow = Math.Max(0, pullAmount - stackSpace);
                    if (overflow > 0)
                    {
                        int maxStack = Math.Max(1, item.m_shared.m_maxStackSize);
                        emptySlots = Math.Max(0, emptySlots - (overflow + maxStack - 1) / maxStack);
                    }

                    remainingPerItem[item] = remaining - pullAmount;
                }
            }

            if (withdrawSpecs.Count == 0)
            {
                return 0;
            }

            Vector3 vehLocalPos = GetLocalPositionRelativeToNetView(vehicle);
            long wTxId = _nextTxId++;
            float expiresAt = Time.realtimeSinceStartup + PendingTtlSeconds;

            var withdrawRecord = new PendingTxRecord
            {
                TxId = wTxId,
                Operation = TxOperation.Withdraw,
                ZdoId = vehicleZdo.m_uid,
                LocalPos = vehLocalPos,
                AllowVehicles = true,
                LeaveOne = false,
                MaxRange = maxRange,
                TargetPeerId = vehicleOwner,
                RetryCount = 0,
                ExpiresAt = expiresAt,
                Items = withdrawSpecs,
                OnWithdrawComplete = payloads =>
                {
                    int deposited = DepositSpecsToContainers(player, destListCopy, payloads, maxRange);
                    onAsyncCompleted?.Invoke(deposited);
                }
            };

            PendingTransactions[wTxId] = withdrawRecord;
            SendTxRequest(vehicleOwner, player.GetPlayerID(), withdrawRecord);
            return -1; // Async remote unload dispatched
        }

        private static int DepositSpecsToContainers(
            Player player,
            List<Container> destContainers,
            List<TxItemSpec> payloads,
            float maxRange)
        {
            if (payloads.Count == 0)
            {
                return 0;
            }

            var remainingSpecs = new List<TxItemSpec>(payloads);
            int totalDeposited = 0;

            for (int c = 0; c < destContainers.Count && remainingSpecs.Count > 0; c++)
            {
                Container dest = destContainers[c];
                if (dest == null || !dest || ContainerRegistry.IsInUseByOtherPlayer(dest) || !ContainerLoadGuard.EnsureLoadedForReadOrWrite(dest))
                {
                    continue;
                }

                Inventory? destInv = dest.GetInventory();
                ZNetView? destNview = ContainerLoadGuard.GetNetView(dest);
                ZDO? destZdo = destNview?.GetZDO();
                if (destInv == null || destNview == null || !destNview.IsValid() || destZdo == null)
                {
                    continue;
                }

                if (destNview.IsOwner())
                {
                    using (new ContainerBatchScope(dest, allowEmptySave: true))
                    {
                        for (int i = remainingSpecs.Count - 1; i >= 0; i--)
                        {
                            TxItemSpec spec = remainingSpecs[i];
                            if (!destInv.ContainsItemByName(spec.SharedName))
                            {
                                continue;
                            }

                            ItemDrop.ItemData? created = CreateItemData(spec, spec.Amount);
                            if (created == null)
                            {
                                continue;
                            }

                            ItemDrop.ItemData clone = created.Clone();
                            bool fullFit = destInv.AddItem(clone);
                            int leftover = fullFit ? 0 : clone.m_stack;
                            int added = spec.Amount - leftover;
                            totalDeposited += added;

                            if (leftover <= 0)
                            {
                                remainingSpecs.RemoveAt(i);
                            }
                            else
                            {
                                remainingSpecs[i] = spec.WithAmount(leftover);
                            }
                        }
                    }
                }
                else
                {
                    long ownerPeer = destZdo.GetOwner();
                    if (ownerPeer == 0L || ZRoutedRpc.instance == null)
                    {
                        continue;
                    }

                    int emptySlots = Math.Max(0, destInv.GetEmptySlots());
                    var toSend = new List<TxItemSpec>();
                    for (int i = remainingSpecs.Count - 1; i >= 0; i--)
                    {
                        TxItemSpec spec = remainingSpecs[i];
                        if (!destInv.ContainsItemByName(spec.SharedName))
                        {
                            continue;
                        }

                        int stackSpace = destInv.FindFreeStackSpace(spec.SharedName, spec.WorldLevel);
                        int maxStack = 1;
                        if (ObjectDB.instance != null && !string.IsNullOrEmpty(spec.PrefabName))
                        {
                            GameObject? prefab = ObjectDB.instance.GetItemPrefab(spec.PrefabName);
                            ItemDrop? drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                            if (drop != null)
                            {
                                maxStack = Math.Max(1, drop.m_itemData.m_shared.m_maxStackSize);
                            }
                        }

                        int capacity = stackSpace + emptySlots * maxStack;
                        if (capacity <= 0)
                        {
                            continue;
                        }

                        int sendAmt = Math.Min(spec.Amount, capacity);
                        toSend.Add(spec.WithAmount(sendAmt));
                        totalDeposited += sendAmt;

                        int overflow = Math.Max(0, sendAmt - stackSpace);
                        if (overflow > 0)
                        {
                            emptySlots = Math.Max(0, emptySlots - (overflow + maxStack - 1) / maxStack);
                        }

                        if (sendAmt >= spec.Amount)
                        {
                            remainingSpecs.RemoveAt(i);
                        }
                        else
                        {
                            remainingSpecs[i] = spec.WithAmount(spec.Amount - sendAmt);
                        }
                    }

                    if (toSend.Count > 0)
                    {
                        long txId = _nextTxId++;
                        var record = new PendingTxRecord
                        {
                            TxId = txId,
                            Operation = TxOperation.Deposit,
                            ZdoId = destZdo.m_uid,
                            LocalPos = GetLocalPositionRelativeToNetView(dest),
                            AllowVehicles = false,
                            LeaveOne = false,
                            MaxRange = maxRange,
                            TargetPeerId = ownerPeer,
                            RetryCount = 0,
                            ExpiresAt = Time.realtimeSinceStartup + PendingTtlSeconds,
                            Items = toSend
                        };
                        PendingTransactions[txId] = record;
                        SendTxRequest(ownerPeer, player.GetPlayerID(), record);
                    }
                }
            }

            if (remainingSpecs.Count > 0)
            {
                GiveItemsToPlayer(player, remainingSpecs);
            }

            return totalDeposited;
        }

        public static void SetContainerLabel(Player player, Container container, string label)
        {
            if (player == null || container == null || !container)
            {
                return;
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null)
            {
                return;
            }

            string sanitized = (label ?? string.Empty).Trim();
            if (sanitized.Length > 40)
            {
                sanitized = sanitized.Substring(0, 40);
            }

            if (nview.IsOwner())
            {
                zdo.Set(ContainerRegistry.CustomLabelZdoKey, sanitized);
                ZDOMan.instance?.ForceSendZDO(zdo.m_uid);
                return;
            }

            long ownerPeer = zdo.GetOwner();
            if (ownerPeer == 0L || ZRoutedRpc.instance == null)
            {
                return;
            }

            ZPackage pkg = new ZPackage();
            pkg.Write(player.GetPlayerID());
            pkg.Write(zdo.m_uid);
            pkg.Write(GetLocalPositionRelativeToNetView(container));
            pkg.Write(sanitized);
            ZRoutedRpc.instance.InvokeRoutedRPC(ownerPeer, RpcSetLabel, pkg);
        }

        private static void OnSetLabelRequest(long senderPeerId, ZPackage pkg)
        {
            long senderPlayerId = pkg.ReadLong();
            ZDOID zdoId = pkg.ReadZDOID();
            Vector3 localPos = pkg.ReadVector3();
            string label = pkg.ReadString() ?? string.Empty;

            if (label.Length > 40)
            {
                label = label.Substring(0, 40);
            }

            ZDO? zdo = ZDOMan.instance?.GetZDO(zdoId);
            ZNetView? rootView = zdo != null ? ZNetScene.instance?.FindInstance(zdo) : null;
            Container? container = rootView != null ? ContainerRegistry.FindMatchingContainer(rootView, localPos) : null;
            if (container == null || rootView == null || !rootView.IsValid() || !rootView.IsOwner())
            {
                return;
            }

            if (!ContainerRegistry.CheckContainerAccess(container, senderPlayerId)
                || !CheckWardAccessForPeer(container.transform.position, senderPlayerId))
            {
                return;
            }

            ZDO? targetZdo = ContainerLoadGuard.GetNetView(container)?.GetZDO() ?? zdo;
            if (targetZdo == null)
            {
                return;
            }

            targetZdo.Set(ContainerRegistry.CustomLabelZdoKey, label.Trim());
            ZDOMan.instance?.ForceSendZDO(targetZdo.m_uid);
        }

        private static int ExecuteOrDispatch(
            Player player,
            Container container,
            TxOperation op,
            List<TxItemSpec> specs,
            float maxRange,
            bool allowVehicles,
            bool leaveOne,
            out List<TxItemSpec>? localPayloads,
            Action<List<TxItemSpec>>? onWithdrawComplete = null)
        {
            localPayloads = null;
            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null)
            {
                return 0;
            }

            if (!ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
            {
                return 0;
            }

            if (nview.IsOwner())
            {
                Inventory? inv = container.GetInventory();
                if (inv == null)
                {
                    return 0;
                }

                int totalAffected = 0;
                if (op == TxOperation.Withdraw)
                {
                    localPayloads = new List<TxItemSpec>();
                }

                using (new ContainerBatchScope(container, allowEmptySave: true))
                {
                    for (int i = 0; i < specs.Count; i++)
                    {
                        TxItemSpec spec = specs[i];
                        totalAffected += RemoveMatchingFromInventory(inv, spec, leaveOne, localPayloads);
                    }
                }

                return totalAffected;
            }

            long ownerPeer = zdo.GetOwner();
            if (ownerPeer == 0L || ZRoutedRpc.instance == null)
            {
                return 0;
            }

            Vector3 localPos = GetLocalPositionRelativeToNetView(container);
            ContainerKey key = new ContainerKey(zdo.m_uid, localPos);
            long txId = _nextTxId++;
            float expiresAt = Time.realtimeSinceStartup + PendingTtlSeconds;

            Inventory? remoteSnapshotInv = container.GetInventory();
            int totalRequested = 0;

            for (int i = 0; i < specs.Count; i++)
            {
                TxItemSpec spec = specs[i];
                if (spec.Amount <= 0)
                {
                    continue;
                }

                int currentRaw = remoteSnapshotInv != null ? remoteSnapshotInv.CountItems(spec.SharedName, spec.Quality) : 0;
                PendingDebits.Add(new PendingDebitEntry
                {
                    TxId = txId,
                    Key = key,
                    SharedName = spec.SharedName,
                    Quality = spec.Quality,
                    Amount = spec.Amount,
                    ZdoRevisionAtSend = zdo.DataRevision,
                    ExpectedRemaining = Mathf.Max(0, currentRaw - spec.Amount),
                    ExpiresAt = expiresAt
                });

                totalRequested += spec.Amount;
            }

            var record = new PendingTxRecord
            {
                TxId = txId,
                Operation = op,
                ZdoId = zdo.m_uid,
                LocalPos = localPos,
                AllowVehicles = allowVehicles,
                LeaveOne = leaveOne,
                MaxRange = maxRange,
                TargetPeerId = ownerPeer,
                RetryCount = 0,
                ExpiresAt = expiresAt,
                Items = new List<TxItemSpec>(specs),
                OnWithdrawComplete = onWithdrawComplete
            };

            PendingTransactions[txId] = record;
            SendTxRequest(ownerPeer, player.GetPlayerID(), record);
            return totalRequested;
        }

        private static int RemoveMatchingFromInventory(
            Inventory inv,
            TxItemSpec spec,
            bool leaveOne,
            List<TxItemSpec>? withdrawnOut)
        {
            if (spec.Amount <= 0)
            {
                return 0;
            }

            List<ItemDrop.ItemData> allItems = inv.GetAllItems();
            int totalMatching = 0;
            for (int i = 0; i < allItems.Count; i++)
            {
                ItemDrop.ItemData item = allItems[i];
                if (IsMatchingItem(item, spec.SharedName, spec.Quality))
                {
                    totalMatching += item.m_stack;
                }
            }

            int maxAllowedToTake = leaveOne ? Math.Max(0, totalMatching - 1) : totalMatching;
            int remaining = Math.Min(spec.Amount, maxAllowedToTake);
            if (remaining <= 0)
            {
                return 0;
            }

            int takenTotal = 0;
            for (int i = allItems.Count - 1; i >= 0 && remaining > 0; i--)
            {
                ItemDrop.ItemData item = allItems[i];
                if (!IsMatchingItem(item, spec.SharedName, spec.Quality))
                {
                    continue;
                }

                int take = Math.Min(remaining, item.m_stack);
                if (take <= 0)
                {
                    continue;
                }

                if (withdrawnOut != null)
                {
                    withdrawnOut.Add(FromItemData(item, take));
                }

                inv.RemoveItem(item, take);
                remaining -= take;
                takenTotal += take;
            }

            return takenTotal;
        }

        private static bool IsMatchingItem(ItemDrop.ItemData item, string sharedName, int quality)
        {
            if (item == null || item.m_stack <= 0)
            {
                return false;
            }

            if (item.m_shared.m_name != sharedName)
            {
                return false;
            }

            if (quality >= 0 && item.m_quality != quality)
            {
                return false;
            }

            return item.m_worldLevel >= Game.m_worldLevel;
        }

        private static void SendTxRequest(long targetPeerId, long senderPlayerId, PendingTxRecord record)
        {
            ZPackage pkg = new ZPackage();
            pkg.Write(record.TxId);
            pkg.Write((byte)record.Operation);
            pkg.Write(senderPlayerId);
            pkg.Write(record.ZdoId);
            pkg.Write(record.LocalPos);
            pkg.Write(record.AllowVehicles);
            pkg.Write(record.LeaveOne);
            pkg.Write(record.MaxRange);
            pkg.Write(record.Items.Count);
            for (int i = 0; i < record.Items.Count; i++)
            {
                WriteItemSpec(pkg, record.Items[i]);
            }

            ZRoutedRpc.instance.InvokeRoutedRPC(targetPeerId, RpcTxRequest, pkg);
        }

        private static void OnTxRequest(long senderPeerId, ZPackage pkg)
        {
            long txId = pkg.ReadLong();
            TxOperation op = (TxOperation)pkg.ReadByte();
            long senderPlayerId = pkg.ReadLong();
            ZDOID zdoId = pkg.ReadZDOID();
            Vector3 localPos = pkg.ReadVector3();
            bool allowVehicles = pkg.ReadBool();
            bool leaveOne = pkg.ReadBool();
            float maxRange = pkg.ReadSingle();

            int count = pkg.ReadInt();
            var items = new List<TxItemSpec>(Mathf.Clamp(count, 0, 256));
            for (int i = 0; i < count; i++)
            {
                items.Add(ReadItemSpec(pkg));
            }

            ZDO? zdo = ZDOMan.instance?.GetZDO(zdoId);
            ZNetView? rootView = zdo != null ? ZNetScene.instance?.FindInstance(zdo) : null;
            Container? container = rootView != null ? ContainerRegistry.FindMatchingContainer(rootView, localPos) : null;

            if (container == null || rootView == null || !rootView.IsValid())
            {
                SendTxResponse(senderPeerId, txId, op, TxStatus.InvalidContainer, op == TxOperation.Deposit ? items : null);
                return;
            }

            if (!rootView.IsOwner())
            {
                SendTxResponse(senderPeerId, txId, op, TxStatus.NotOwnerForwardRejected, items);
                return;
            }

            if (!ContainerRegistry.IsValidStorageContainer(container, allowVehicles))
            {
                SendTxResponse(senderPeerId, txId, op, TxStatus.InvalidContainer, op == TxOperation.Deposit ? items : null);
                return;
            }

            if (!ContainerRegistry.CheckContainerAccess(container, senderPlayerId)
                || !CheckWardAccessForPeer(container.transform.position, senderPlayerId))
            {
                SendTxResponse(senderPeerId, txId, op, TxStatus.AccessDenied, op == TxOperation.Deposit ? items : null);
                return;
            }

            if (senderPeerId != ZNet.GetUID())
            {
                ZNetPeer? peer = ZNet.instance?.GetPeer(senderPeerId);
                float clampedMaxRange = Mathf.Clamp(maxRange, 1f, 200f) + 8f;
                if (peer == null || Vector3.Distance(peer.GetRefPos(), container.transform.position) > clampedMaxRange)
                {
                    SendTxResponse(senderPeerId, txId, op, TxStatus.OutOfRange, op == TxOperation.Deposit ? items : null);
                    return;
                }
            }

            if (!ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
            {
                SendTxResponse(senderPeerId, txId, op, TxStatus.ChestNotReady, op == TxOperation.Deposit ? items : null);
                return;
            }

            Inventory? inv = container.GetInventory();
            if (inv == null)
            {
                SendTxResponse(senderPeerId, txId, op, TxStatus.InvalidContainer, op == TxOperation.Deposit ? items : null);
                return;
            }

            List<TxItemSpec>? responsePayloads = null;
            TxStatus status = TxStatus.Committed;

            using (new ContainerBatchScope(container, allowEmptySave: true))
            {
                if (op == TxOperation.Consume)
                {
                    int requestedSum = 0;
                    int takenSum = 0;
                    for (int i = 0; i < items.Count; i++)
                    {
                        requestedSum += items[i].Amount;
                        takenSum += RemoveMatchingFromInventory(inv, items[i], leaveOne, null);
                    }

                    if (takenSum < requestedSum)
                    {
                        status = TxStatus.Partial;
                    }
                }
                else if (op == TxOperation.Sort)
                {
                    SortCriteriaMode criteria = items.Count > 0 && Enum.IsDefined(typeof(SortCriteriaMode), items[0].Amount)
                        ? (SortCriteriaMode)items[0].Amount
                        : SortCriteriaMode.Type;
                    SortInventoryInPlace(inv, criteria);
                }
                else if (op == TxOperation.Withdraw)
                {
                    responsePayloads = new List<TxItemSpec>();
                    int requestedSum = 0;
                    int takenSum = 0;
                    for (int i = 0; i < items.Count; i++)
                    {
                        requestedSum += items[i].Amount;
                        takenSum += RemoveMatchingFromInventory(inv, items[i], leaveOne, responsePayloads);
                    }

                    if (takenSum < requestedSum)
                    {
                        status = TxStatus.Partial;
                    }
                }
                else if (op == TxOperation.Deposit)
                {
                    responsePayloads = new List<TxItemSpec>();
                    int totalAdded = 0;
                    int totalRefunded = 0;

                    for (int i = 0; i < items.Count; i++)
                    {
                        TxItemSpec spec = items[i];
                        if (spec.Amount <= 0)
                        {
                            continue;
                        }

                        ItemDrop.ItemData? created = CreateItemData(spec, spec.Amount);
                        if (created == null)
                        {
                            responsePayloads.Add(spec);
                            totalRefunded += spec.Amount;
                            continue;
                        }

                        ItemDrop.ItemData clone = created.Clone();
                        bool fullFit = inv.AddItem(clone);
                        int leftover = fullFit ? 0 : clone.m_stack;
                        int added = spec.Amount - leftover;
                        totalAdded += added;

                        if (leftover > 0)
                        {
                            responsePayloads.Add(spec.WithAmount(leftover));
                            totalRefunded += leftover;
                        }
                    }

                    if (totalRefunded > 0)
                    {
                        status = totalAdded > 0 ? TxStatus.Partial : TxStatus.InventoryFull;
                    }
                }
            }

            SendTxResponse(senderPeerId, txId, op, status, responsePayloads);
        }

        private static void SendTxResponse(
            long targetPeerId,
            long txId,
            TxOperation op,
            TxStatus status,
            List<TxItemSpec>? payloads)
        {
            if (ZRoutedRpc.instance == null)
            {
                return;
            }

            ZPackage pkg = new ZPackage();
            pkg.Write(txId);
            pkg.Write((byte)op);
            pkg.Write((byte)status);
            int count = payloads?.Count ?? 0;
            pkg.Write(count);
            for (int i = 0; i < count; i++)
            {
                WriteItemSpec(pkg, payloads![i]);
            }

            ZRoutedRpc.instance.InvokeRoutedRPC(targetPeerId, RpcTxResponse, pkg);
        }

        private static void OnTxResponse(long senderPeerId, ZPackage pkg)
        {
            long txId = pkg.ReadLong();
            TxOperation op = (TxOperation)pkg.ReadByte();
            TxStatus status = (TxStatus)pkg.ReadByte();
            int count = pkg.ReadInt();

            var payloads = new List<TxItemSpec>(Mathf.Clamp(count, 0, 256));
            for (int i = 0; i < count; i++)
            {
                payloads.Add(ReadItemSpec(pkg));
            }

            PendingTransactions.TryGetValue(txId, out PendingTxRecord? record);

            if (status == TxStatus.NotOwnerForwardRejected && record != null && record.RetryCount == 0)
            {
                ZDO? zdo = ZDOMan.instance?.GetZDO(record.ZdoId);
                long newOwner = zdo != null ? zdo.GetOwner() : 0L;

                if (newOwner == ZNet.GetUID() && zdo != null)
                {
                    PendingTransactions.Remove(txId);
                    RemovePendingDebitsForTx(txId);
                    ExecuteLocalFallbackOnNewOwner(record, zdo);
                    return;
                }

                if (newOwner != 0L && newOwner != record.TargetPeerId && Player.m_localPlayer != null && ZRoutedRpc.instance != null)
                {
                    record.RetryCount = 1;
                    record.TargetPeerId = newOwner;
                    record.ExpiresAt = Time.realtimeSinceStartup + PendingTtlSeconds;

                    for (int i = 0; i < PendingDebits.Count; i++)
                    {
                        if (PendingDebits[i].TxId == txId)
                        {
                            PendingDebits[i].ExpiresAt = record.ExpiresAt;
                        }
                    }

                    SendTxRequest(newOwner, Player.m_localPlayer.GetPlayerID(), record);
                    return;
                }
            }

            PendingTransactions.Remove(txId);
            RemovePendingDebitsForTx(txId);

            if (op == TxOperation.Withdraw && payloads.Count > 0)
            {
                if (record?.OnWithdrawComplete != null)
                {
                    record.OnWithdrawComplete(payloads);
                }
                else
                {
                    GiveItemsToLocalPlayer(payloads);
                }
            }
            else if (op == TxOperation.Deposit)
            {
                if (payloads.Count > 0)
                {
                    RefundDepositItems(record, payloads);
                }
                else if (status != TxStatus.Committed && record != null && record.Items.Count > 0)
                {
                    RefundDepositItems(record, record.Items);
                }
            }
        }

        private static void ExecuteLocalFallbackOnNewOwner(PendingTxRecord record, ZDO zdo)
        {
            ZNetView? rootView = ZNetScene.instance?.FindInstance(zdo);
            Container? container = rootView != null ? ContainerRegistry.FindMatchingContainer(rootView, record.LocalPos) : null;
            Player? localPlayer = Player.m_localPlayer;

            if (container == null || !container || !ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
            {
                if (record.Operation == TxOperation.Deposit)
                {
                    RefundDepositItems(record, record.Items);
                }
                return;
            }

            Inventory? inv = container.GetInventory();
            if (inv == null)
            {
                if (record.Operation == TxOperation.Deposit)
                {
                    RefundDepositItems(record, record.Items);
                }
                return;
            }

            var extraPayloads = new List<TxItemSpec>();
            using (new ContainerBatchScope(container, allowEmptySave: true))
            {
                if (record.Operation == TxOperation.Consume)
                {
                    for (int i = 0; i < record.Items.Count; i++)
                    {
                        RemoveMatchingFromInventory(inv, record.Items[i], record.LeaveOne, null);
                    }
                }
                else if (record.Operation == TxOperation.Sort)
                {
                    SortCriteriaMode criteria = record.Items.Count > 0 && Enum.IsDefined(typeof(SortCriteriaMode), record.Items[0].Amount)
                        ? (SortCriteriaMode)record.Items[0].Amount
                        : SortCriteriaMode.Type;
                    SortInventoryInPlace(inv, criteria);
                }
                else if (record.Operation == TxOperation.Withdraw)
                {
                    for (int i = 0; i < record.Items.Count; i++)
                    {
                        RemoveMatchingFromInventory(inv, record.Items[i], record.LeaveOne, extraPayloads);
                    }
                }
                else if (record.Operation == TxOperation.Deposit)
                {
                    for (int i = 0; i < record.Items.Count; i++)
                    {
                        TxItemSpec spec = record.Items[i];
                        ItemDrop.ItemData? created = CreateItemData(spec, spec.Amount);
                        if (created == null)
                        {
                            extraPayloads.Add(spec);
                            continue;
                        }

                        ItemDrop.ItemData clone = created.Clone();
                        bool fullFit = inv.AddItem(clone);
                        int leftover = fullFit ? 0 : clone.m_stack;
                        if (leftover > 0)
                        {
                            extraPayloads.Add(spec.WithAmount(leftover));
                        }
                    }
                }
            }

            if (record.Operation == TxOperation.Withdraw && extraPayloads.Count > 0)
            {
                if (record.OnWithdrawComplete != null)
                {
                    record.OnWithdrawComplete(extraPayloads);
                }
                else if (localPlayer != null)
                {
                    GiveItemsToPlayer(localPlayer, extraPayloads);
                }
            }
            else if (record.Operation == TxOperation.Deposit && extraPayloads.Count > 0)
            {
                RefundDepositItems(record, extraPayloads);
            }
        }

        private static void RefundDepositItems(PendingTxRecord? record, List<TxItemSpec> specs)
        {
            if (specs.Count == 0)
            {
                return;
            }

            if (record != null && !record.RefundZdoId.IsNone())
            {
                ZDO? refundZdo = ZDOMan.instance?.GetZDO(record.RefundZdoId);
                ZNetView? refundView = refundZdo != null ? ZNetScene.instance?.FindInstance(refundZdo) : null;
                Container? refundContainer = refundView != null ? ContainerRegistry.FindMatchingContainer(refundView, record.RefundLocalPos) : null;
                if (refundContainer != null && refundView != null && refundView.IsOwner() && ContainerLoadGuard.EnsureLoadedForReadOrWrite(refundContainer))
                {
                    Inventory? refundInv = refundContainer.GetInventory();
                    if (refundInv != null)
                    {
                        var unplaced = new List<TxItemSpec>();
                        using (new ContainerBatchScope(refundContainer, allowEmptySave: true))
                        {
                            for (int i = 0; i < specs.Count; i++)
                            {
                                TxItemSpec spec = specs[i];
                                ItemDrop.ItemData? created = CreateItemData(spec, spec.Amount);
                                if (created == null)
                                {
                                    unplaced.Add(spec);
                                    continue;
                                }

                                ItemDrop.ItemData clone = created.Clone();
                                bool fit = refundInv.AddItem(clone);
                                int leftover = fit ? 0 : clone.m_stack;
                                if (leftover > 0)
                                {
                                    unplaced.Add(spec.WithAmount(leftover));
                                }
                            }
                        }

                        if (unplaced.Count == 0)
                        {
                            return;
                        }

                        RefundItemsToLocalPlayer(unplaced);
                        return;
                    }
                }
            }

            RefundItemsToLocalPlayer(specs);
        }

        public static void SortInventoryInPlace(Inventory inv, SortCriteriaMode criteria)
        {
            if (inv == null)
            {
                return;
            }

            List<ItemDrop.ItemData> items = inv.GetAllItems();
            if (items == null || items.Count == 0)
            {
                return;
            }

            MergeAndSortItemList(items, criteria);

            int width = Math.Max(1, inv.GetWidth());
            for (int i = 0; i < items.Count; i++)
            {
                items[i].m_gridPos = new Vector2i(i % width, i / width);
            }
        }

        public static void MergeAndSortItemList(List<ItemDrop.ItemData> items, SortCriteriaMode criteria)
        {
            if (items.Count <= 1)
            {
                return;
            }

            // Merge stackable items cleanly if safe (identical type, quality, worldLevel, variant, and empty customData)
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData target = items[i];
                if (target == null || target.m_stack <= 0 || target.m_shared.m_maxStackSize <= 1)
                {
                    continue;
                }

                if (target.m_stack >= target.m_shared.m_maxStackSize)
                {
                    continue;
                }

                if (target.m_customData != null && target.m_customData.Count > 0)
                {
                    continue;
                }

                for (int j = i + 1; j < items.Count; j++)
                {
                    ItemDrop.ItemData source = items[j];
                    if (source == null || source.m_stack <= 0)
                    {
                        continue;
                    }

                    if (source.m_customData != null && source.m_customData.Count > 0)
                    {
                        continue;
                    }

                    if (target.m_shared.m_name == source.m_shared.m_name
                        && target.m_quality == source.m_quality
                        && target.m_worldLevel == source.m_worldLevel
                        && target.m_variant == source.m_variant)
                    {
                        int space = target.m_shared.m_maxStackSize - target.m_stack;
                        if (space <= 0)
                        {
                            break;
                        }

                        int move = Math.Min(space, source.m_stack);
                        target.m_stack += move;
                        source.m_stack -= move;
                    }
                }
            }

            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (items[i] == null || items[i].m_stack <= 0)
                {
                    items.RemoveAt(i);
                }
            }

            if (items.Count <= 1)
            {
                return;
            }

            var localizedCache = new Dictionary<string, string>(items.Count, StringComparer.Ordinal);
            string GetName(ItemDrop.ItemData item)
            {
                string key = item.m_shared.m_name ?? string.Empty;
                if (!localizedCache.TryGetValue(key, out string? loc))
                {
                    loc = Localization.instance != null ? Localization.instance.Localize(key) : key;
                    localizedCache[key] = loc;
                }
                return loc;
            }

            items.Sort((a, b) =>
            {
                if (ReferenceEquals(a, b))
                {
                    return 0;
                }

                int cmp = 0;
                switch (criteria)
                {
                    case SortCriteriaMode.Name:
                        cmp = string.Compare(GetName(a), GetName(b), StringComparison.OrdinalIgnoreCase);
                        break;

                    case SortCriteriaMode.Type:
                        cmp = ItemGenealogySortHelper.CompareByGenealogy(a, b);
                        break;

                    case SortCriteriaMode.Weight:
                        cmp = b.GetWeight().CompareTo(a.GetWeight());
                        if (cmp == 0)
                        {
                            cmp = string.Compare(GetName(a), GetName(b), StringComparison.OrdinalIgnoreCase);
                        }
                        break;

                    case SortCriteriaMode.StackSize:
                        cmp = b.m_stack.CompareTo(a.m_stack);
                        if (cmp == 0)
                        {
                            cmp = string.Compare(GetName(a), GetName(b), StringComparison.OrdinalIgnoreCase);
                        }
                        break;
                }

                if (cmp == 0)
                {
                    cmp = b.m_quality.CompareTo(a.m_quality);
                }
                if (cmp == 0)
                {
                    cmp = b.m_stack.CompareTo(a.m_stack);
                }
                return cmp;
            });
        }

        private static bool CheckWardAccessForPeer(Vector3 pos, long playerId)
        {
            if (AllPrivateAreasRef == null || PrivateAreaPieceRef == null || PrivateAreaIsEnabled == null || PrivateAreaIsInside == null || PrivateAreaIsPermitted == null)
            {
                return true;
            }

            List<PrivateArea>? areas = AllPrivateAreasRef();
            if (areas == null || areas.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < areas.Count; i++)
            {
                PrivateArea area = areas[i];
                if (area == null || !area || !PrivateAreaIsEnabled(area) || !PrivateAreaIsInside(area, pos, 0f))
                {
                    continue;
                }

                Piece piece = PrivateAreaPieceRef(area);
                bool isCreator = piece != null && piece.GetCreator() == playerId;
                if (!isCreator && !PrivateAreaIsPermitted(area, playerId))
                {
                    return false;
                }
            }

            return true;
        }

        private static Vector3 GetLocalPositionRelativeToNetView(Container container)
        {
            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            if (nview == null || !nview)
            {
                return Vector3.zero;
            }

            return nview.transform.InverseTransformPoint(container.transform.position);
        }

        private static void PruneExpiredDebits(float now)
        {
            for (int i = PendingDebits.Count - 1; i >= 0; i--)
            {
                if (now >= PendingDebits[i].ExpiresAt)
                {
                    PendingDebits.RemoveAt(i);
                }
            }
        }

        private static void RemovePendingDebitsForTx(long txId)
        {
            for (int i = PendingDebits.Count - 1; i >= 0; i--)
            {
                if (PendingDebits[i].TxId == txId)
                {
                    PendingDebits.RemoveAt(i);
                }
            }
        }

        private static void GiveItemsToLocalPlayer(List<TxItemSpec> specs)
        {
            Player? player = Player.m_localPlayer;
            if (player != null)
            {
                GiveItemsToPlayer(player, specs);
            }
        }

        private static void RefundItemsToLocalPlayer(List<TxItemSpec> specs)
        {
            Player? player = Player.m_localPlayer;
            if (player != null)
            {
                GiveItemsToPlayer(player, specs);
            }
        }

        internal static void GiveItemsToPlayer(Player player, List<TxItemSpec> specs)
        {
            Inventory inv = player.GetInventory();
            for (int i = 0; i < specs.Count; i++)
            {
                TxItemSpec spec = specs[i];
                if (spec.Amount <= 0)
                {
                    continue;
                }

                ItemDrop.ItemData? created = CreateItemData(spec, spec.Amount);
                if (created == null)
                {
                    continue;
                }

                ItemDrop.ItemData clone = created.Clone();
                bool added = inv.AddItem(clone);
                if (!added && clone.m_stack > 0 && clone.m_dropPrefab != null)
                {
                    Vector3 dropPos = player.transform.position + Vector3.up * 0.5f;
                    ItemDrop.DropItem(clone, clone.m_stack, dropPos, Quaternion.identity);
                }
            }
        }

        public static TxItemSpec FromItemData(ItemDrop.ItemData item, int amount)
        {
            return new TxItemSpec
            {
                PrefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : string.Empty,
                SharedName = item.m_shared.m_name,
                Amount = amount,
                Quality = item.m_quality,
                Variant = item.m_variant,
                CrafterID = item.m_crafterID,
                CrafterName = item.m_crafterName ?? string.Empty,
                WorldLevel = item.m_worldLevel,
                Durability = item.m_durability,
                PickedUp = item.m_pickedUp,
                Cheated = item.m_cheated,
                CustomData = item.m_customData != null && item.m_customData.Count > 0
                    ? new Dictionary<string, string>(item.m_customData)
                    : null
            };
        }

        private static ItemDrop.ItemData? CreateItemData(TxItemSpec spec, int amount)
        {
            if (ObjectDB.instance == null || string.IsNullOrEmpty(spec.PrefabName))
            {
                return null;
            }

            GameObject? prefab = ObjectDB.instance.GetItemPrefab(spec.PrefabName);
            if (prefab == null)
            {
                return null;
            }

            ItemDrop? itemDrop = prefab.GetComponent<ItemDrop>();
            if (itemDrop == null)
            {
                return null;
            }

            ItemDrop.ItemData data = itemDrop.m_itemData.Clone();
            data.m_dropPrefab = prefab;
            data.m_stack = Mathf.Clamp(amount, 1, Math.Max(1, data.m_shared.m_maxStackSize));
            data.m_quality = Mathf.Max(1, spec.Quality);
            data.m_variant = spec.Variant;
            data.m_crafterID = spec.CrafterID;
            data.m_crafterName = spec.CrafterName ?? string.Empty;
            data.m_worldLevel = (byte)Mathf.Clamp(spec.WorldLevel, 0, 255);
            data.m_durability = spec.Durability > 0f ? spec.Durability : data.GetMaxDurability();
            data.m_pickedUp = spec.PickedUp;
            data.m_cheated = spec.Cheated;
            Dictionary<string, string>? customData = data.m_customData;
            if (customData != null)
            {
                if (customData.Count > 0)
                {
                    customData.Clear();
                }

                if (spec.CustomData != null)
                {
                    foreach (KeyValuePair<string, string> kv in spec.CustomData)
                    {
                        customData[kv.Key] = kv.Value;
                    }
                }
            }

            return data;
        }

        private static void WriteItemSpec(ZPackage pkg, TxItemSpec spec)
        {
            pkg.Write(spec.PrefabName ?? string.Empty);
            pkg.Write(spec.SharedName ?? string.Empty);
            pkg.Write(spec.Amount);
            pkg.Write(spec.Quality);
            pkg.Write(spec.Variant);
            pkg.Write(spec.CrafterID);
            pkg.Write(spec.CrafterName ?? string.Empty);
            pkg.Write(spec.WorldLevel);
            pkg.Write(spec.Durability);
            pkg.Write(spec.PickedUp);
            pkg.Write(spec.Cheated);

            int customCount = spec.CustomData?.Count ?? 0;
            pkg.Write(customCount);
            if (customCount > 0 && spec.CustomData != null)
            {
                foreach (KeyValuePair<string, string> kv in spec.CustomData)
                {
                    pkg.Write(kv.Key);
                    pkg.Write(kv.Value);
                }
            }
        }

        private static TxItemSpec ReadItemSpec(ZPackage pkg)
        {
            var spec = new TxItemSpec
            {
                PrefabName = pkg.ReadString(),
                SharedName = pkg.ReadString(),
                Amount = pkg.ReadInt(),
                Quality = pkg.ReadInt(),
                Variant = pkg.ReadInt(),
                CrafterID = pkg.ReadLong(),
                CrafterName = pkg.ReadString(),
                WorldLevel = pkg.ReadInt(),
                Durability = pkg.ReadSingle(),
                PickedUp = pkg.ReadBool(),
                Cheated = pkg.ReadBool()
            };

            int customCount = pkg.ReadInt();
            if (customCount > 0)
            {
                spec.CustomData = new Dictionary<string, string>(customCount);
                for (int i = 0; i < customCount; i++)
                {
                    string key = pkg.ReadString();
                    string val = pkg.ReadString();
                    spec.CustomData[key] = val;
                }
            }

            return spec;
        }

        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        internal static class ZNetSceneAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                ZRoutedRpc? rpc = ZRoutedRpc.instance;
                if (rpc == null)
                {
                    return;
                }

                if (_registeredRpc != null && _registeredRpc.TryGetTarget(out ZRoutedRpc? existing) && ReferenceEquals(existing, rpc))
                {
                    return;
                }

                rpc.Register<ZPackage>(RpcTxRequest, OnTxRequest);
                rpc.Register<ZPackage>(RpcTxResponse, OnTxResponse);
                rpc.Register<ZPackage>(RpcSetLabel, OnSetLabelRequest);
                _registeredRpc = new WeakReference<ZRoutedRpc>(rpc);
            }
        }
    }
}
