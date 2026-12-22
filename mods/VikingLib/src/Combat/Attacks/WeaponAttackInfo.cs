using System;
using System.Collections.Generic;

namespace VikingLib.Combat.Attacks
{
    /// <summary>
    /// Runtime metadata associated with an ongoing attack or HitData instance.
    /// Tracks which attack step was executed and references the weapon's profile.
    /// </summary>
    public class WeaponAttackInfo
    {
        /// <summary>
        /// Key identifying the specific attack step (e.g. "primary_1", "primary_3", "secondary").
        /// </summary>
        public string StepKey { get; set; } = "primary_1";

        /// <summary>
        /// Human-readable label for telemetry and debugging (e.g. "Primary Hit 1", "Combo Finisher (Hit 3/3)").
        /// </summary>
        public string DisplayName { get; set; } = "Primary Hit 1";

        /// <summary>
        /// The weapon item data used to perform the attack, if available.
        /// </summary>
        public ItemDrop.ItemData? Weapon { get; set; }

        /// <summary>
        /// The profile dictating multipliers for this weapon.
        /// </summary>
        public WeaponAttackProfile Profile { get; set; }

        /// <summary>
        /// Total number of targets hit by this attack swing.
        /// </summary>
        public int TargetCount { get; set; } = 1;

        /// <summary>
        /// 0-indexed position of this target in the attack's chronological blade sweep order.
        /// </summary>
        public int TargetIndex { get; set; } = 0;

        /// <summary>
        /// Indicates whether this hit is part of a pickaxe swing striking multiple ore chunks.
        /// </summary>
        public bool IsPickaxeSpecial { get; set; } = false;

        /// <summary>
        /// The total number of rock/ore chunks struck by this pickaxe swing.
        /// </summary>
        public int PickaxeChunkCount { get; set; } = 1;

        /// <summary>
        /// Indicates whether this hit was emitted as a layer reaction (prevents recursive reactions).
        /// </summary>
        public bool IsReaction { get; set; } = false;

        /// <summary>
        /// Delivery classification (<see cref="VikingLib.Combat.Defense.Layers.HitDelivery"/> as byte).
        /// </summary>
        public byte Delivery { get; set; } = 0;

        /// <summary>
        /// Serialized prefab or item name fallback for remote reverse-wear reactions.
        /// </summary>
        public string WeaponPrefabId { get; set; } = "";

        /// <summary>
        /// Optional stagger/poise carried by a reaction hit (e.g. parry or shield block retaliation).
        /// </summary>
        public float ReactionStagger { get; set; } = 0f;

        /// <summary>
        /// Ammunition item used for ranged/projectile attacks, if available.
        /// </summary>
        public ItemDrop.ItemData? Ammo { get; set; }

        /// <summary>
        /// Serialized prefab or item name fallback for ammunition metadata.
        /// </summary>
        public string AmmoPrefabId { get; set; } = "";

        /// <summary>
        /// Whether per-attack damage roll metadata was captured directly at attack origin.
        /// </summary>
        public bool HasCapturedRoll { get; set; }

        /// <summary>
        /// Captured skill/variance roll factor for this attack instance.
        /// </summary>
        public float CapturedRollFactor { get; set; } = 1.0f;

        /// <summary>
        /// Captured lower bound of the roll distribution for this attack instance.
        /// </summary>
        public float CapturedRollLower { get; set; }

        /// <summary>
        /// Captured upper bound of the roll distribution for this attack instance.
        /// </summary>
        public float CapturedRollUpper { get; set; }

        /// <summary>
        /// Captured roll pipeline steps for telemetry display.
        /// </summary>
        public List<Roll.RollStepRecord>? CapturedRollSteps { get; set; }

        /// <summary>
        /// Whether this attack is a bow draw attack subject to Bow Draw Tier 3 scaling.
        /// </summary>
        public bool IsBowDraw { get; set; }

        /// <summary>
        /// Draw completion fraction [0..1] captured at release time.
        /// </summary>
        public float BowDrawPercentage { get; set; } = 1.0f;

        /// <summary>
        /// Extensible 32-bit bitmask for custom combat flags or proc conditions.
        /// </summary>
        public uint CustomFlags { get; set; } = 0;

        /// <summary>
        /// Combat flags carried by this attack (convenience accessor for CustomFlags mapped to DamageFlags).
        /// </summary>
        public DamageFlags Flags
        {
            get => (DamageFlags)CustomFlags;
            set => CustomFlags = (uint)value;
        }

        public WeaponAttackInfo(string stepKey, string displayName, ItemDrop.ItemData? weapon = null, WeaponAttackProfile? profile = null)
        {
            StepKey = stepKey;
            DisplayName = displayName;
            Weapon = weapon;
            Profile = profile ?? new WeaponAttackProfile();
            if (weapon?.m_dropPrefab != null)
            {
                WeaponPrefabId = weapon.m_dropPrefab.name;
            }
            else if (weapon?.m_shared != null && !string.IsNullOrEmpty(weapon.m_shared.m_name))
            {
                WeaponPrefabId = weapon.m_shared.m_name;
            }
        }

        /// <summary>
        /// Creates a memberwise copy of this attack metadata.
        /// </summary>
        public WeaponAttackInfo Clone()
        {
            return new WeaponAttackInfo(StepKey, DisplayName, Weapon, Profile)
            {
                TargetCount = TargetCount,
                TargetIndex = TargetIndex,
                IsPickaxeSpecial = IsPickaxeSpecial,
                PickaxeChunkCount = PickaxeChunkCount,
                IsReaction = IsReaction,
                Delivery = Delivery,
                WeaponPrefabId = WeaponPrefabId,
                ReactionStagger = ReactionStagger,
                Ammo = Ammo,
                AmmoPrefabId = AmmoPrefabId,
                HasCapturedRoll = HasCapturedRoll,
                CapturedRollFactor = CapturedRollFactor,
                CapturedRollLower = CapturedRollLower,
                CapturedRollUpper = CapturedRollUpper,
                CapturedRollSteps = CapturedRollSteps != null ? new List<Roll.RollStepRecord>(CapturedRollSteps) : null,
                IsBowDraw = IsBowDraw,
                BowDrawPercentage = BowDrawPercentage,
                CustomFlags = CustomFlags
            };
        }

        /// <summary>
        /// Serializes VikingLib hit metadata into a ZPackage stream.
        /// </summary>
        public void Serialize(ZPackage pkg)
        {
            pkg.Write((short)TargetIndex);
            pkg.Write((short)TargetCount);
            pkg.Write(IsPickaxeSpecial);
            pkg.Write((short)PickaxeChunkCount);
            pkg.Write(CustomFlags);
            pkg.Write(StepKey ?? "");
            pkg.Write(DisplayName ?? "");
            pkg.Write(IsReaction);
            pkg.Write(Delivery);
            pkg.Write(WeaponPrefabId ?? "");
            pkg.Write(ReactionStagger);
            pkg.Write(AmmoPrefabId ?? "");
            pkg.Write(HasCapturedRoll);
            pkg.Write(CapturedRollFactor);
            pkg.Write(CapturedRollLower);
            pkg.Write(CapturedRollUpper);
            pkg.Write(IsBowDraw);
            pkg.Write(BowDrawPercentage);
        }

        /// <summary>
        /// Deserializes VikingLib hit metadata from a ZPackage stream and resolves weapon profile.
        /// </summary>
        public static WeaponAttackInfo Deserialize(ZPackage pkg, byte version, HitData? hit)
        {
            short targetIndex = pkg.ReadShort();
            short targetCount = pkg.ReadShort();
            bool isPickaxeSpecial = pkg.ReadBool();
            short pickaxeChunkCount = pkg.ReadShort();
            uint customFlags = pkg.ReadUInt();
            string stepKey = pkg.ReadString();
            string displayName = pkg.ReadString();

            bool isReaction = false;
            byte delivery = 0;
            string weaponPrefabId = "";
            float reactionStagger = 0f;
            string ammoPrefabId = "";
            bool hasCapturedRoll = false;
            float capturedRollFactor = 1.0f;
            float capturedRollLower = 0f;
            float capturedRollUpper = 0f;
            bool isBowDraw = false;
            float bowDrawPercentage = 1.0f;
            if (version >= 2)
            {
                isReaction = pkg.ReadBool();
                delivery = pkg.ReadByte();
                weaponPrefabId = pkg.ReadString();
            }
            if (version >= 3)
            {
                reactionStagger = pkg.ReadSingle();
            }
            if (version >= 4)
            {
                ammoPrefabId = pkg.ReadString();
                hasCapturedRoll = pkg.ReadBool();
                capturedRollFactor = pkg.ReadSingle();
                capturedRollLower = pkg.ReadSingle();
                capturedRollUpper = pkg.ReadSingle();
                isBowDraw = pkg.ReadBool();
                bowDrawPercentage = pkg.ReadSingle();
            }

            var attacker = hit?.GetAttacker() as Humanoid;
            var weapon = attacker != null ? attacker.GetCurrentWeapon() : null;
            var profile = WeaponAttackRegistry.GetProfile(weapon);

            ItemDrop.ItemData? ammo = null;
            if (!string.IsNullOrEmpty(ammoPrefabId) && ObjectDB.instance != null)
            {
                ammo = ObjectDB.instance.GetItemPrefab(ammoPrefabId)?.GetComponent<ItemDrop>()?.m_itemData;
            }

            return new WeaponAttackInfo(stepKey, displayName, weapon, profile)
            {
                TargetIndex = targetIndex,
                TargetCount = targetCount,
                IsPickaxeSpecial = isPickaxeSpecial,
                PickaxeChunkCount = pickaxeChunkCount,
                IsReaction = isReaction,
                Delivery = delivery,
                WeaponPrefabId = weaponPrefabId,
                ReactionStagger = reactionStagger,
                Ammo = ammo,
                AmmoPrefabId = ammoPrefabId,
                HasCapturedRoll = hasCapturedRoll,
                CapturedRollFactor = capturedRollFactor,
                CapturedRollLower = capturedRollLower,
                CapturedRollUpper = capturedRollUpper,
                IsBowDraw = isBowDraw,
                BowDrawPercentage = bowDrawPercentage,
                CustomFlags = customFlags
            };
        }
    }
}
