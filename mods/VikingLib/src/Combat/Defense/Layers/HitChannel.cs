#nullable enable
using System;

namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// Fixed 12-channel representation of every combat and environmental channel flowing through
    /// VikingLib's Layered Defense stack: the 10 Valheim damage types plus Stagger and Push.
    /// </summary>
    public enum HitChannel : byte
    {
        Blunt = 0,
        Slash = 1,
        Pierce = 2,
        Chop = 3,
        Pickaxe = 4,
        Fire = 5,
        Frost = 6,
        Lightning = 7,
        Poison = 8,
        Spirit = 9,
        Stagger = 10,
        Push = 11
    }

    /// <summary>
    /// Bitmask over the 12 fixed <see cref="HitChannel"/> slots.
    /// </summary>
    [Flags]
    public enum HitChannelMask : ushort
    {
        None = 0,
        Blunt = 1 << 0,
        Slash = 1 << 1,
        Pierce = 1 << 2,
        Chop = 1 << 3,
        Pickaxe = 1 << 4,
        Fire = 1 << 5,
        Frost = 1 << 6,
        Lightning = 1 << 7,
        Poison = 1 << 8,
        Spirit = 1 << 9,
        Stagger = 1 << 10,
        Push = 1 << 11,

        Physical = Blunt | Slash | Pierce,
        Utility = Chop | Pickaxe,
        Elemental = Fire | Frost | Lightning | Poison | Spirit,
        AllDamage = Physical | Utility | Elemental,
        Kinetic = Stagger | Push,
        All = AllDamage | Kinetic
    }

    public static class HitChannelExtensions
    {
        public const int ChannelCount = 12;

        public static HitChannelMask ToMask(this HitChannel channel) =>
            (HitChannelMask)(1 << (int)channel);

        public static bool Contains(this HitChannelMask mask, HitChannel channel) =>
            (mask & channel.ToMask()) != 0;

        public static bool IsDamageChannel(this HitChannel channel) =>
            (int)channel < 10;

        public static bool IsKineticChannel(this HitChannel channel) =>
            channel is HitChannel.Stagger or HitChannel.Push;

        public static bool TryToHitChannel(this DamageType damageType, out HitChannel channel)
        {
            switch (damageType)
            {
                case DamageType.Blunt: channel = HitChannel.Blunt; return true;
                case DamageType.Slash: channel = HitChannel.Slash; return true;
                case DamageType.Pierce: channel = HitChannel.Pierce; return true;
                case DamageType.Chop: channel = HitChannel.Chop; return true;
                case DamageType.Pickaxe: channel = HitChannel.Pickaxe; return true;
                case DamageType.Fire: channel = HitChannel.Fire; return true;
                case DamageType.Frost: channel = HitChannel.Frost; return true;
                case DamageType.Lightning: channel = HitChannel.Lightning; return true;
                case DamageType.Poison: channel = HitChannel.Poison; return true;
                case DamageType.Spirit: channel = HitChannel.Spirit; return true;
                default: channel = HitChannel.Blunt; return false;
            }
        }

        public static bool TryToDamageType(this HitChannel channel, out DamageType damageType)
        {
            switch (channel)
            {
                case HitChannel.Blunt: damageType = DamageType.Blunt; return true;
                case HitChannel.Slash: damageType = DamageType.Slash; return true;
                case HitChannel.Pierce: damageType = DamageType.Pierce; return true;
                case HitChannel.Chop: damageType = DamageType.Chop; return true;
                case HitChannel.Pickaxe: damageType = DamageType.Pickaxe; return true;
                case HitChannel.Fire: damageType = DamageType.Fire; return true;
                case HitChannel.Frost: damageType = DamageType.Frost; return true;
                case HitChannel.Lightning: damageType = DamageType.Lightning; return true;
                case HitChannel.Poison: damageType = DamageType.Poison; return true;
                case HitChannel.Spirit: damageType = DamageType.Spirit; return true;
                default: damageType = DamageType.Blunt; return false;
            }
        }
    }
}
