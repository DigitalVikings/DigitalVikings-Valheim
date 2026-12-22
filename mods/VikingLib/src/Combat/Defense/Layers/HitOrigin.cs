#nullable enable
using UnityEngine;

namespace VikingLib.Combat.Defense.Layers
{
    public enum HitDelivery : byte
    {
        Melee = 0,
        Ranged = 1,
        Area = 2,
        Status = 3,
        Environmental = 4,
        Reaction = 5
    }

    /// <summary>
    /// Provenance metadata carried alongside a <see cref="HitVector"/> through every layer
    /// so reactions know who dealt the hit, with what source/delivery, and whether recursion is blocked.
    /// </summary>
    public readonly struct HitOrigin
    {
        public Character? Owner { get; }
        public ItemDrop.ItemData? SourceWeapon { get; }
        public string SourcePrefabId { get; }
        public HitDelivery Delivery { get; }
        public int ToolTier { get; }
        public bool IsReaction { get; }
        public HitData RawHit { get; }
        public Vector3 HitPoint { get; }
        public Vector3 HitDir { get; }

        public HitOrigin(
            Character? owner,
            ItemDrop.ItemData? sourceWeapon,
            string sourcePrefabId,
            HitDelivery delivery,
            int toolTier,
            bool isReaction,
            HitData rawHit,
            Vector3 hitPoint,
            Vector3 hitDir)
        {
            Owner = owner;
            SourceWeapon = sourceWeapon;
            SourcePrefabId = sourcePrefabId ?? string.Empty;
            Delivery = delivery;
            ToolTier = toolTier;
            IsReaction = isReaction;
            RawHit = rawHit;
            HitPoint = hitPoint;
            HitDir = hitDir;
        }
    }
}
