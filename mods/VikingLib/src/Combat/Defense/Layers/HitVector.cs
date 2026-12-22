#nullable enable
using System;
using System.Text;

namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// Zero-allocation 12-channel hit vector carrying the 10 Valheim damage types plus Stagger and Push.
    /// </summary>
    public struct HitVector
    {
        public float Blunt;
        public float Slash;
        public float Pierce;
        public float Chop;
        public float Pickaxe;
        public float Fire;
        public float Frost;
        public float Lightning;
        public float Poison;
        public float Spirit;
        public float Stagger;
        public float Push;

        public static readonly HitVector Zero = default;

        public float this[HitChannel channel]
        {
            readonly get => channel switch
            {
                HitChannel.Blunt => Blunt,
                HitChannel.Slash => Slash,
                HitChannel.Pierce => Pierce,
                HitChannel.Chop => Chop,
                HitChannel.Pickaxe => Pickaxe,
                HitChannel.Fire => Fire,
                HitChannel.Frost => Frost,
                HitChannel.Lightning => Lightning,
                HitChannel.Poison => Poison,
                HitChannel.Spirit => Spirit,
                HitChannel.Stagger => Stagger,
                HitChannel.Push => Push,
                _ => 0f
            };
            set
            {
                switch (channel)
                {
                    case HitChannel.Blunt: Blunt = value; break;
                    case HitChannel.Slash: Slash = value; break;
                    case HitChannel.Pierce: Pierce = value; break;
                    case HitChannel.Chop: Chop = value; break;
                    case HitChannel.Pickaxe: Pickaxe = value; break;
                    case HitChannel.Fire: Fire = value; break;
                    case HitChannel.Frost: Frost = value; break;
                    case HitChannel.Lightning: Lightning = value; break;
                    case HitChannel.Poison: Poison = value; break;
                    case HitChannel.Spirit: Spirit = value; break;
                    case HitChannel.Stagger: Stagger = value; break;
                    case HitChannel.Push: Push = value; break;
                }
            }
        }

        public readonly float TotalPhysical => Blunt + Slash + Pierce;

        public readonly float TotalElemental => Fire + Frost + Lightning + Poison + Spirit;

        public readonly float TotalDamage =>
            Blunt + Slash + Pierce + Chop + Pickaxe + Fire + Frost + Lightning + Poison + Spirit;

        public readonly float TotalAll => TotalDamage + Stagger + Push;

        public readonly float SumMask(HitChannelMask mask)
        {
            float sum = 0f;
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                var ch = (HitChannel)i;
                if (mask.Contains(ch))
                {
                    sum += this[ch];
                }
            }
            return sum;
        }

        public static HitVector operator +(in HitVector a, in HitVector b) => new()
        {
            Blunt = a.Blunt + b.Blunt,
            Slash = a.Slash + b.Slash,
            Pierce = a.Pierce + b.Pierce,
            Chop = a.Chop + b.Chop,
            Pickaxe = a.Pickaxe + b.Pickaxe,
            Fire = a.Fire + b.Fire,
            Frost = a.Frost + b.Frost,
            Lightning = a.Lightning + b.Lightning,
            Poison = a.Poison + b.Poison,
            Spirit = a.Spirit + b.Spirit,
            Stagger = a.Stagger + b.Stagger,
            Push = a.Push + b.Push
        };

        public static HitVector operator -(in HitVector a, in HitVector b) => new()
        {
            Blunt = a.Blunt - b.Blunt,
            Slash = a.Slash - b.Slash,
            Pierce = a.Pierce - b.Pierce,
            Chop = a.Chop - b.Chop,
            Pickaxe = a.Pickaxe - b.Pickaxe,
            Fire = a.Fire - b.Fire,
            Frost = a.Frost - b.Frost,
            Lightning = a.Lightning - b.Lightning,
            Poison = a.Poison - b.Poison,
            Spirit = a.Spirit - b.Spirit,
            Stagger = a.Stagger - b.Stagger,
            Push = a.Push - b.Push
        };

        public readonly HitVector Scale(float factor) => new()
        {
            Blunt = Blunt * factor,
            Slash = Slash * factor,
            Pierce = Pierce * factor,
            Chop = Chop * factor,
            Pickaxe = Pickaxe * factor,
            Fire = Fire * factor,
            Frost = Frost * factor,
            Lightning = Lightning * factor,
            Poison = Poison * factor,
            Spirit = Spirit * factor,
            Stagger = Stagger * factor,
            Push = Push * factor
        };

        public static HitVector FromDamageContext(DamageContext ctx, float stagger, float push) => new()
        {
            Blunt = ctx.GetDamage(DamageType.Blunt),
            Slash = ctx.GetDamage(DamageType.Slash),
            Pierce = ctx.GetDamage(DamageType.Pierce),
            Chop = ctx.GetDamage(DamageType.Chop),
            Pickaxe = ctx.GetDamage(DamageType.Pickaxe),
            Fire = ctx.GetDamage(DamageType.Fire),
            Frost = ctx.GetDamage(DamageType.Frost),
            Lightning = ctx.GetDamage(DamageType.Lightning),
            Poison = ctx.GetDamage(DamageType.Poison),
            Spirit = ctx.GetDamage(DamageType.Spirit),
            Stagger = stagger,
            Push = push
        };

        public static HitVector FromHitData(HitData hit, float stagger, float push) => new()
        {
            Blunt = hit.m_damage.m_blunt,
            Slash = hit.m_damage.m_slash,
            Pierce = hit.m_damage.m_pierce,
            Chop = hit.m_damage.m_chop,
            Pickaxe = hit.m_damage.m_pickaxe,
            Fire = hit.m_damage.m_fire,
            Frost = hit.m_damage.m_frost,
            Lightning = hit.m_damage.m_lightning,
            Poison = hit.m_damage.m_poison,
            Spirit = hit.m_damage.m_spirit,
            Stagger = stagger,
            Push = push
        };

        public readonly void WriteToDamageContext(DamageContext ctx)
        {
            ctx.SetDamage(DamageType.Blunt, Math.Max(0f, Blunt));
            ctx.SetDamage(DamageType.Slash, Math.Max(0f, Slash));
            ctx.SetDamage(DamageType.Pierce, Math.Max(0f, Pierce));
            ctx.SetDamage(DamageType.Chop, Math.Max(0f, Chop));
            ctx.SetDamage(DamageType.Pickaxe, Math.Max(0f, Pickaxe));
            ctx.SetDamage(DamageType.Fire, Math.Max(0f, Fire));
            ctx.SetDamage(DamageType.Frost, Math.Max(0f, Frost));
            ctx.SetDamage(DamageType.Lightning, Math.Max(0f, Lightning));
            ctx.SetDamage(DamageType.Poison, Math.Max(0f, Poison));
            ctx.SetDamage(DamageType.Spirit, Math.Max(0f, Spirit));
        }

        public readonly void WriteDamageAndPushTo(HitData hit)
        {
            hit.m_damage.m_blunt = Math.Max(0f, Blunt);
            hit.m_damage.m_slash = Math.Max(0f, Slash);
            hit.m_damage.m_pierce = Math.Max(0f, Pierce);
            hit.m_damage.m_chop = Math.Max(0f, Chop);
            hit.m_damage.m_pickaxe = Math.Max(0f, Pickaxe);
            hit.m_damage.m_fire = Math.Max(0f, Fire);
            hit.m_damage.m_frost = Math.Max(0f, Frost);
            hit.m_damage.m_lightning = Math.Max(0f, Lightning);
            hit.m_damage.m_poison = Math.Max(0f, Poison);
            hit.m_damage.m_spirit = Math.Max(0f, Spirit);
            hit.m_pushForce = Math.Max(0f, Push);
        }

        public readonly string ToShortString()
        {
            var sb = new StringBuilder(64);
            float dmg = TotalDamage;
            if (dmg > 0.01f) sb.Append($"{dmg:F1} dmg");
            if (Stagger > 0.01f)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append($"{Stagger:F1} stg");
            }
            if (Push > 0.01f)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append($"{Push:F1} push");
            }
            return sb.Length > 0 ? sb.ToString() : "0";
        }

        /// <summary>
        /// Formats every non-zero channel (&gt; 0.01) as a compact per-channel vector string,
        /// e.g. <c>[Slash: 45.4, Chop: 14.2, Push: 56.8]</c> or <c>[0]</c>.
        /// </summary>
        public readonly string ToVectorString() => ToVectorString(HitChannelMask.All);

        /// <summary>
        /// Formats every non-zero channel (&gt; 0.01) included in <paramref name="mask"/>.
        /// </summary>
        public readonly string ToVectorString(HitChannelMask mask)
        {
            var sb = new StringBuilder(96);
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                var ch = (HitChannel)i;
                if (!mask.Contains(ch)) continue;
                float val = this[ch];
                if (val <= 0.01f) continue;

                if (sb.Length > 0) sb.Append(", ");
                sb.Append(ch);
                sb.Append(": ");
                sb.Append(val.ToString("F1"));
            }
            return sb.Length > 0 ? $"[{sb}]" : "[0]";
        }

    }
}
