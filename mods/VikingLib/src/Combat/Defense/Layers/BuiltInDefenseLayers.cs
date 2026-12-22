#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Combat.Attacks;
using VikingLib.Combat.Stagger;
using VikingLib.Combat.Telemetry;
using VikingLib.Configuration;
using VikingLib.Equipment;
using VikingLib.Patches;
using VikingLib.Stats;
using VikingLib.StatusEffects;

namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// Registers VikingLib's 4 modular, vanilla-faithful layer contributors into <see cref="DefenseStackRegistry"/>:
    /// BlockingToolLayer (100), BarrierLayer (200), ArmorLayer (300), and TerminalLayer (1000).
    /// Each contributor inspects the IDestructible independently and attaches itself only when applicable.
    /// </summary>
    public static class BuiltInDefenseLayers
    {
        public const string OwnerId = "com.digitalvikings.vikinglib";

        public const string BlockingToolLayerId = "blocking_tool";
        public const string BarrierLayerId = "barrier";
        public const string ArmorLayerId = "armor";
        public const string TerminalLayerId = "terminal";

        private static bool _registered;

        public static void RegisterAll()
        {
            if (_registered) return;
            _registered = true;

            DefenseStackRegistry.RegisterLayerContributor(OwnerId, ContributeBlockingToolLayer);
            DefenseStackRegistry.RegisterLayerContributor(OwnerId, ContributeBarrierLayer);
            DefenseStackRegistry.RegisterLayerContributor(OwnerId, ContributeArmorLayer);
            DefenseStackRegistry.RegisterLayerContributor(OwnerId, ContributeTerminalLayer);
        }

        // ------------------------------------------------------------------
        // Contributor 1: BlockingToolLayer (Priority 100)
        // ------------------------------------------------------------------
        private sealed class BlockingToolLayer : DefenseLayerBase
        {
            private readonly ItemDrop.ItemData _blocker;

            public BlockingToolLayer(ItemDrop.ItemData blocker, string displayName)
                : base(BlockingToolLayerId, displayName, 100)
            {
                _blocker = blocker;
                PoolUnit = "Durability";
            }

            public override bool CommitPool(in HitVector applied, in HitOrigin origin)
            {
                if (_blocker.m_shared == null || !_blocker.m_shared.m_useDurability) return false;

                float wear = applied.TotalDamage;
                if (wear <= 0.0001f) return false;

                _blocker.m_durability = Mathf.Max(0f, _blocker.m_durability - wear);
                return _blocker.m_durability <= 0f;
            }
        }

        private sealed class VanillaBlockOutcome
        {
            public bool GuardHeld = true;
            public bool StaminaAlreadyDrained;
            public float CapturedIncomingDamage;
            public float CapturedIncomingStagger;
        }

        private sealed class CaptureIncomingDamageTransform : IHitVectorTransform
        {
            private readonly VanillaBlockOutcome _outcome;
            public string Name => "CaptureIncoming";

            public CaptureIncomingDamageTransform(VanillaBlockOutcome outcome)
            {
                _outcome = outcome;
            }

            public HitVector Apply(in HitVector input)
            {
                _outcome.CapturedIncomingDamage = input.TotalDamage;
                _outcome.CapturedIncomingStagger = input.Stagger;
                return input;
            }

            public string Describe() => Name;
        }

        private sealed class VanillaBlockGuardTransform : IHitVectorTransform
        {
            private readonly Humanoid _humanoid;
            private readonly float _effectiveBlockPower;
            private readonly bool _isParry;
            private readonly bool _useGuardStamina;
            private readonly VanillaBlockOutcome _outcome;

            public string Name => "VanillaBlockGuard";

            public VanillaBlockGuardTransform(
                Humanoid humanoid,
                float effectiveBlockPower,
                bool isParry,
                bool useGuardStamina,
                VanillaBlockOutcome outcome)
            {
                _humanoid = humanoid;
                _effectiveBlockPower = effectiveBlockPower;
                _isParry = isParry;
                _useGuardStamina = useGuardStamina;
                _outcome = outcome;
            }

            public HitVector Apply(in HitVector proposedKept)
            {
                float blocked = proposedKept.TotalDamage;
                float penetratingStagger = Mathf.Max(0f, _outcome.CapturedIncomingStagger - proposedKept.Stagger);
                float loadRatio = Mathf.Clamp01(blocked / _effectiveBlockPower);

                if (!_useGuardStamina)
                {
                    float staminaCost = _isParry
                        ? _humanoid.m_perfectBlockStaminaDrain
                        : (_humanoid.m_blockStaminaDrain * loadRatio);

                    _humanoid.GetSEMan()?.ModifyBlockStaminaUsage(staminaCost, ref staminaCost, minZero: false);
                    if (staminaCost > 0f) _humanoid.UseStamina(staminaCost);
                    else if (staminaCost < 0f) _humanoid.AddStamina(-staminaCost);
                    _outcome.StaminaAlreadyDrained = true;
                }

                bool wouldBreak = StaggerManager.WouldBreakPoise(_humanoid, penetratingStagger);
                _outcome.GuardHeld = _humanoid.HaveStamina() && !wouldBreak;
                return _outcome.GuardHeld ? proposedKept : HitVector.Zero;
            }

            public string Describe() => Name;
        }

        private static void ContributeBlockingToolLayer(IDestructible target, DamageContext ctx, HitOrigin origin, DefenseStackBuilder builder)
        {
            if (ctx.IsPreview || ctx.IsCancelled || !ctx.Hit.m_blockable) return;
            if (ctx.Flags.HasFlag(DamageFlags.CannotBeBlocked)) return;
            if (target is not Humanoid humanoid) return;
            if (!humanoid.IsBlocking() || humanoid.IsDead() || humanoid.GetHealth() <= 0f) return;

            // Front arc facing check (matches vanilla Humanoid.BlockAttack)
            if (Vector3.Dot(ctx.Hit.m_dir, humanoid.transform.forward) > 0f) return;

            ItemDrop.ItemData? blocker = CharacterStatsHelper.GetCurrentBlocker(humanoid);
            if (blocker?.m_shared == null) return;

            // Neutralize vanilla RPC_Damage BlockAttack so blocking never double-executes
            ctx.Hit.m_blockable = false;

            bool overhaul = CombatRulesRegistry.StaggerOverhaulEnabled;
            bool parryEnabled = CombatRulesRegistry.ParryStanceEnabled;
            bool hasParryStance = parryEnabled &&
                                  humanoid.GetSEMan()?.HaveStatusEffect(CanonicalStatusEffects.ParryStanceId.GetStableHashCode()) == true;
            bool canParry = DefenseStackRegistry.CanBlockerParry(humanoid, blocker);
            bool isParry = !ctx.Flags.HasFlag(DamageFlags.CannotBeParried) && canParry && hasParryStance;

            float baseBlock = blocker.GetBaseBlockPower(blocker.m_quality);
            float blockPower = baseBlock * CharacterStatManager.GetStat(humanoid, CharacterStatType.BlockPowerMultiplier);

            float parryBonus = blocker.m_shared.m_timedBlockBonus;
            if (isParry)
            {
                parryBonus *= CharacterStatManager.GetStat(humanoid, CharacterStatType.ParryMultiplier);
            }

            float effectiveBlockPower = isParry ? blockPower * parryBonus : blockPower;
            if (isParry)
            {
                humanoid.GetSEMan()?.ModifyTimedBlockBonus(ref effectiveBlockPower);
            }
            effectiveBlockPower = Mathf.Max(0.001f, effectiveBlockPower);

            string blockerName = !string.IsNullOrEmpty(blocker.m_shared.m_name)
                ? (Localization.instance != null ? Localization.instance.Localize(blocker.m_shared.m_name) : blocker.m_shared.m_name)
                : "Shield";

            bool useLayeredDur = CombatRulesRegistry.LayeredDurabilityEnabled;
            var itemProfile = DefenseStackRegistry.ResolveItemProfile(blocker);
            var layer = new BlockingToolLayer(blocker, isParry ? $"Parry ({blockerName})" : $"Block ({blockerName})");

            // --- Split pipeline ---
            var splitMask = new ChannelScaleTransform("BlockMask", 1f);
            splitMask.SetMask(HitChannelMask.Utility, 0f);
            splitMask.SetWeight(HitChannel.Push, 0f);

            // In overhaul mode, parry keeps 100% of Stagger (0 guard strain passed to body);
            // passive block passes BlockImpactToPoiseRatio to body by keeping (1 - ratio).
            // In vanilla mode, Stagger follows the blocked damage ratio proportionally.
            if (overhaul)
            {
                float impactRatio = Mathf.Clamp01(CombatRulesRegistry.BlockImpactToPoiseRatio);
                splitMask.SetWeight(HitChannel.Stagger, isParry ? 1f : (1f - impactRatio));
            }
            else
            {
                splitMask.SetWeight(HitChannel.Stagger, 1f);
            }

            // Exclude body-immune damage types from block absorption
            if (ctx.Defense != null)
            {
                for (int i = 0; i < 10; i++)
                {
                    var ch = (HitChannel)i;
                    if (ch.TryToDamageType(out var dt) && ctx.Defense.GetResistanceForType(dt) <= 0.0001f)
                    {
                        splitMask.SetWeight(ch, 0f);
                    }
                }
            }

            if (itemProfile?.SplitScaleOverride != null)
            {
                splitMask = splitMask.Compose(itemProfile.SplitScaleOverride, "BlockMask+Item");
            }
            layer.SplitTransforms.Add(splitMask);

            bool useGuardStamina = Block.GuardStaminaManager.IsActiveFor(humanoid, blocker);
            VanillaBlockOutcome? vanillaOutcome = overhaul ? null : new VanillaBlockOutcome();

            if (vanillaOutcome != null)
            {
                layer.SplitTransforms.Add(new CaptureIncomingDamageTransform(vanillaOutcome));
            }

            IHitVectorTransform blockTransform = CombatRulesRegistry.BlockModel == BlockMitigationModel.Linear
                ? new GroupBudgetCapTransform("BlockBudget", HitChannelMask.AllDamage, effectiveBlockPower)
                : new ArmorCurveTransform(
                    "BlockPiecewise",
                    HitChannelMask.AllDamage,
                    ArmorMitigationModel.VanillaPiecewise,
                    scaleConstant: 60f,
                    uniformArmor: effectiveBlockPower,
                    evaluateGroupTotal: true);

            if (!overhaul)
            {
                blockTransform = new ProportionalFollowSplitTransform(blockTransform, HitChannelMask.AllDamage, HitChannel.Stagger);
            }
            layer.SplitTransforms.Add(blockTransform);

            if (vanillaOutcome != null)
            {
                layer.SplitTransforms.Add(new VanillaBlockGuardTransform(
                    humanoid, effectiveBlockPower, isParry, useGuardStamina, vanillaOutcome));
            }

            string splitDesc = CombatRulesRegistry.BlockModel == BlockMitigationModel.Linear
                ? $"Budget {effectiveBlockPower:F0}"
                : $"Piecewise {effectiveBlockPower:F0}";

            // --- Resistance pipeline (durability wear) ---
            string? wearDesc = null;
            if (useLayeredDur)
            {
                var resScale = new ChannelScaleTransform("BlockDurabilityRes", 1f);
                resScale.SetMask(HitChannelMask.Kinetic, 0f);
                if (blocker.m_shared.m_damageModifiers.Count > 0)
                {
                    HitData.DamageModifiers blockerMods = default;
                    blockerMods.Apply(blocker.m_shared.m_damageModifiers);
                    resScale = resScale.Compose(ChannelScaleTransform.FromDamageModifiers(blockerMods, "BlockerMods"), "BlockerRes");
                }

                float wearAtFull = itemProfile?.WearAtFullBlockOverride ?? CombatRulesRegistry.ShieldWearAtFullBlock;
                float wBase = wearAtFull / Mathf.Max(1f, baseBlock);
                if (blocker.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Shield)
                {
                    wBase *= CombatRulesRegistry.WeaponBlockWearMultiplier;
                }
                wBase *= Game.m_durabilityRate;
                float durEff = CharacterStatManager.GetStat(humanoid, CharacterStatType.DurabilityEfficiency);
                if (durEff > 0.001f)
                {
                    wBase *= 1f / Mathf.Max(0.01f, 1f + durEff);
                }
                resScale.MultiplyMask(HitChannelMask.AllDamage, wBase);

                if (itemProfile?.ResistanceScaleOverride != null)
                {
                    resScale = resScale.Compose(itemProfile.ResistanceScaleOverride, "BlockerRes+Item");
                }
                layer.ResistanceTransforms.Add(resScale);
                wearDesc = $"Wear x{wBase:0.##}";
            }
            else if (blocker.m_shared.m_useDurability)
            {
                float flatWear = blocker.m_shared.m_useDurabilityDrain * Game.m_durabilityRate;
                float durEff = CharacterStatManager.GetStat(humanoid, CharacterStatType.DurabilityEfficiency);
                if (durEff > 0.001f)
                {
                    flatWear *= 1f / Mathf.Max(0.01f, 1f + durEff);
                }
                layer.ResistanceTransforms.Add(new TargetTotalWearTransform("VanillaFlatBlockWear", HitChannelMask.AllDamage, flatWear));
                wearDesc = $"Wear {flatWear:0.#}";
            }
            else
            {
                layer.ResistanceTransforms.Add(ChannelScaleTransform.ZeroChannels(HitChannelMask.All, "BlockerNoWear"));
            }

            layer.TraceSummary = wearDesc != null ? $"{splitDesc}, {wearDesc}" : splitDesc;

            // --- Layer-local reaction ---
            layer.Reactions.Add((in LayerTransaction tx) =>
            {
                if (vanillaOutcome != null && !vanillaOutcome.GuardHeld) return;

                float damageBlocked = tx.Kept.TotalDamage;
                float incomingDamage = tx.Incoming.TotalDamage;
                if (damageBlocked <= 0.001f && incomingDamage <= 0.001f) return;

                float blockLoadRatio = Mathf.Clamp01(damageBlocked / effectiveBlockPower);
                Character? attacker = tx.Origin.Owner;

                ctx.Flags |= DamageFlags.WasBlocked;
                if (isParry) ctx.Flags |= DamageFlags.WasParried;
                ctx.Hit.m_statusEffectHash = 0;

                // Vanilla hit-time stamina drain only when no GuardStamina CostProvider is active
                if (!useGuardStamina && (vanillaOutcome == null || !vanillaOutcome.StaminaAlreadyDrained))
                {
                    float staminaCost = isParry
                        ? humanoid.m_perfectBlockStaminaDrain
                        : (humanoid.m_blockStaminaDrain * blockLoadRatio);

                    humanoid.GetSEMan()?.ModifyBlockStaminaUsage(staminaCost, ref staminaCost, minZero: false);
                    if (staminaCost > 0f) humanoid.UseStamina(staminaCost);
                    else if (staminaCost < 0f) humanoid.AddStamina(-staminaCost);
                }

                // Native block feedback
                DamageText.instance?.ShowText(DamageText.TextType.Blocked, tx.Origin.HitPoint + Vector3.up * 0.5f, damageBlocked);
                humanoid.RaiseSkill(Skills.SkillType.Blocking, isParry ? 2f : 1f);
                blocker.m_shared.m_blockEffect?.Create(tx.Origin.HitPoint, Quaternion.identity, null, 1f, -1, humanoid.GetZDOID());

                if (blocker.m_shared.m_buildBlockCharges)
                {
                    ref int charges = ref CharacterStatsHelper.GetBlockChargesRef(humanoid);
                    ref float chargeTimer = ref CharacterStatsHelper.GetBlockChargeRemoveTimerRef(humanoid);
                    charges++;
                    chargeTimer = 0f;
                    var visEquip = CharacterStatsHelper.GetVisEquipment(humanoid);
                    if (visEquip?.m_leftHand != null)
                    {
                        blocker.m_shared.m_blockChargeEffects?.Create(visEquip.m_leftHand.position, humanoid.transform.rotation, null, 1f, charges, humanoid.GetZDOID());
                        if (charges >= blocker.m_shared.m_maxBlockCharges)
                        {
                            blocker.m_shared.m_attack?.StartWithoutAnimation(humanoid, humanoid.GetComponent<Rigidbody>(), visEquip, blocker);
                            charges = 0;
                        }
                    }
                }

                if (attacker != null && !isParry)
                {
                    humanoid.AddAdrenaline(blocker.m_shared.m_blockAdrenaline);
                }

                if (isParry && attacker != null)
                {
                    humanoid.m_perfectBlockEffect?.Create(tx.Origin.HitPoint, Quaternion.identity, null, 1f, -1, humanoid.GetZDOID());
                    humanoid.AddAdrenaline(blocker.m_shared.m_perfectBlockAdrenaline);

                    float perfectStamRegen = blocker.m_shared.m_perfectBlockStaminaRegen;
                    if (perfectStamRegen > 0f) humanoid.AddStamina(perfectStamRegen);

                    if (blocker.m_shared.m_perfectBlockStatusEffect != null)
                    {
                        humanoid.GetSEMan()?.AddStatusEffect(blocker.m_shared.m_perfectBlockStatusEffect, resetTime: true, blocker.m_worldLevel, humanoid.GetSkillLevel(Skills.SkillType.Blocking), -1);
                    }
                    else if (humanoid.m_perfectBlockStatusEffect != null)
                    {
                        humanoid.GetSEMan()?.AddStatusEffect(humanoid.m_perfectBlockStatusEffect, resetTime: true, blocker.m_worldLevel, humanoid.GetSkillLevel(Skills.SkillType.Blocking), -1);
                    }
                }

                // Deflection knockback & stagger retaliation unified into a single non-recursive reaction hit
                float deflectScale = 1f - Mathf.Clamp01(blockLoadRatio * 0.5f);
                float reactionPush = (attacker != null && !tx.Origin.RawHit.m_ranged)
                    ? Mathf.Max(0f, blocker.GetDeflectionForce() * deflectScale)
                    : 0f;

                float reactionStagger = 0f;
                if (attacker != null && !attacker.IsDead())
                {
                    if (isParry)
                    {
                        if (overhaul)
                        {
                            float parryPoiseStat = CharacterStatManager.GetStat(humanoid, CharacterStatType.ParryPoiseMultiplier);
                            float configParryMult = StaggerManager.GetShieldPoiseMultiplier(blocker, isParry: true);
                            reactionStagger = Mathf.Max(0f, blockPower * parryBonus * parryPoiseStat * configParryMult);
                        }
                        else if (attacker.m_staggerWhenBlocked && StaggerManager.CanBeStaggered(attacker))
                        {
                            reactionStagger = StaggerManager.GetEffectiveThreshold(attacker);
                        }
                    }
                    else if (overhaul &&
                             CombatRulesRegistry.ShieldPoiseRetaliationEnabled &&
                             humanoid.IsPlayer() &&
                             !tx.Origin.RawHit.m_ranged &&
                             blocker.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield)
                    {
                        float ratio = StaggerManager.GetShieldPoiseMultiplier(blocker, isParry: false);
                        reactionStagger = Mathf.Max(0f, blockPower * ratio);
                    }
                }

                StatusEffectRegistry.ConsumeCharges(humanoid, ChargeConsumeTrigger.BlockParry);
                DamagePipeline.RaiseBlock(humanoid, attacker, tx.Origin.RawHit, isParry);

                if (isParry && attacker != null && !attacker.IsDead())
                {
                    DamagePipeline.RaiseParry(humanoid, attacker, tx.Origin.RawHit);

                    if (overhaul && CombatRulesRegistry.EnablePierceExposed && EntityDefenseRegistry.CanBeExposed(attacker))
                    {
                        StatusEffectRegistry.Apply(attacker, CanonicalStatusEffects.ExposedId, customDuration: CombatRulesRegistry.ExposedDurationSeconds);
                        ctx.Trace?.RecordStep(DamagePhase.TargetDefenses, "Exposed (Parry)",
                            $"Applied Exposed ({CombatRulesRegistry.ExposedDurationSeconds:F1}s) to {attacker.GetHoverName()}", 1f);
                    }
                }

                if (attacker != null && !attacker.IsDead() && (reactionPush > 0.001f || reactionStagger > 0.001f))
                {
                    Vector3 deflectDir = attacker.transform.position - humanoid.transform.position;
                    deflectDir.y = 0f;
                    if (deflectDir.sqrMagnitude > 0.0001f) deflectDir.Normalize();
                    else deflectDir = -tx.Origin.HitDir;

                    var deflectHit = new HitData
                    {
                        m_pushForce = reactionPush,
                        m_dir = deflectDir,
                        m_point = tx.Origin.HitPoint,
                        m_blockable = false,
                        m_dodgeable = false
                    };
                    deflectHit.SetAttacker(humanoid);

                    var deflectInfo = new WeaponAttackInfo(
                        isParry ? "parry_retaliation" : "block_deflection",
                        isParry ? "Parry Retaliation" : "Block Deflection",
                        blocker)
                    {
                        IsReaction = true,
                        Delivery = (byte)HitDelivery.Reaction,
                        ReactionStagger = reactionStagger,
                        Flags = DamageFlags.IsReaction | DamageFlags.IsReflected
                    };
                    WeaponAttackRegistry.RegisterHitAttack(deflectHit, deflectInfo);

                    if (overhaul && DamageText.instance != null && reactionStagger > 0.5f)
                    {
                        string label = isParry ? $"Parry Poise {reactionStagger:0}" : $"Poise {reactionStagger:0}";
                        DamageText.instance.ShowText(DamageText.TextType.Bonus, attacker.GetTopPoint() + Vector3.up * 0.5f, label, humanoid.IsPlayer());
                    }

                    attacker.Damage(deflectHit);
                }
            });

            builder.AddLayer(layer);
        }

        // ------------------------------------------------------------------
        // Contributor 2: BarrierLayer (Priority 200) — SE_Ward & vanilla SE_Shield
        // ------------------------------------------------------------------
        private sealed class BarrierLayer : DefenseLayerBase
        {
            private readonly Character _owner;
            private readonly List<VikingStatusEffect> _vikingShields;
            private readonly List<SE_Shield> _vanillaShields;

            public BarrierLayer(Character owner, List<VikingStatusEffect> vikingShields, List<SE_Shield> vanillaShields)
                : base(BarrierLayerId, "Magic Barrier", 200)
            {
                _owner = owner;
                _vikingShields = vikingShields;
                _vanillaShields = vanillaShields;
                PoolUnit = "Barrier";
            }

            public override bool CommitPool(in HitVector applied, in HitOrigin origin)
            {
                float remaining = applied.TotalDamage;
                if (remaining <= 0.001f) return false;

                bool brokeAny = false;

                for (int i = _vikingShields.Count - 1; i >= 0 && remaining > 0.001f; i--)
                {
                    var vse = _vikingShields[i];
                    if (vse.CurrentShieldCapacity <= 0.001f) continue;
                    float absorbed = vse.AbsorbDamage(remaining);
                    remaining -= absorbed;
                    if (vse.CurrentShieldCapacity <= 0.001f) brokeAny = true;
                }

                for (int i = _vanillaShields.Count - 1; i >= 0 && remaining > 0.001f; i--)
                {
                    var shield = _vanillaShields[i];
                    float total = CharacterStatsHelper.GetShieldTotalAbsorb(shield);
                    ref float dmg = ref CharacterStatsHelper.GetShieldDamageRef(shield);
                    float avail = Mathf.Max(0f, total - dmg);
                    if (avail <= 0.001f) continue;

                    float take = Mathf.Min(remaining, avail);
                    dmg += take;
                    remaining -= take;
                    shield.m_hitEffects?.Create(origin.HitPoint, Quaternion.LookRotation(-origin.HitDir), _owner.transform);
                    if (dmg >= total - 0.001f) brokeAny = true;
                }

                return brokeAny;
            }
        }

        private static void ContributeBarrierLayer(IDestructible target, DamageContext ctx, HitOrigin origin, DefenseStackBuilder builder)
        {
            if (ctx.IsPreview || ctx.IsCancelled || target is not Character character) return;
            var seman = character.GetSEMan();
            if (seman == null) return;

            var active = seman.GetStatusEffects();
            if (active == null || active.Count == 0) return;

            List<VikingStatusEffect>? vikingShields = null;
            List<SE_Shield>? vanillaShields = null;
            float totalCap = 0f;

            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] is VikingStatusEffect vse && vse.CurrentShieldCapacity > 0.001f)
                {
                    vikingShields ??= new List<VikingStatusEffect>(2);
                    vikingShields.Add(vse);
                    totalCap += vse.CurrentShieldCapacity;
                }
                else if (active[i] is SE_Shield seShield)
                {
                    float avail = Mathf.Max(0f, CharacterStatsHelper.GetShieldTotalAbsorb(seShield) - CharacterStatsHelper.GetShieldDamageRef(seShield));
                    if (avail > 0.001f)
                    {
                        vanillaShields ??= new List<SE_Shield>(2);
                        vanillaShields.Add(seShield);
                        totalCap += avail;
                    }
                }
            }

            if (totalCap <= 0.001f) return;

            var layer = new BarrierLayer(character, vikingShields ?? new List<VikingStatusEffect>(0), vanillaShields ?? new List<SE_Shield>(0));
            if (vanillaShields != null && vanillaShields.Count > 0)
            {
                // Exact vanilla SE_Shield parity: a breaking hit is 100% absorbed with zero overflow
                layer.SplitTransforms.Add(ChannelScaleTransform.ZeroChannels(HitChannelMask.Kinetic | HitChannelMask.Utility, "VanillaShieldAbsorbAll"));
                layer.TraceSummary = $"Cap {totalCap:F0}, 100%";
            }
            else
            {
                layer.SplitTransforms.Add(ChannelScaleTransform.ZeroChannels(HitChannelMask.Kinetic | HitChannelMask.Utility, "BarrierMask"));
                layer.SplitTransforms.Add(new GroupBudgetCapTransform("BarrierCapacity", HitChannelMask.AllDamage, totalCap));
                layer.TraceSummary = $"Cap {totalCap:F0}";
            }
            layer.ResistanceTransforms.Add(ChannelScaleTransform.ZeroChannels(HitChannelMask.Kinetic, "BarrierRes"));
            builder.AddLayer(layer);
        }

        // ------------------------------------------------------------------
        // Contributor 3: ArmorLayer (Priority 300)
        // ------------------------------------------------------------------
        private sealed class ArmorLayer : DefenseLayerBase
        {
            private readonly Player? _player;
            private readonly List<ItemDrop.ItemData>? _armorPieces;

            public ArmorLayer(Player? player, List<ItemDrop.ItemData>? armorPieces)
                : base(ArmorLayerId, "Body Armor", 300)
            {
                _player = player;
                _armorPieces = armorPieces;
                PoolUnit = "Durability";
            }

            public override bool CommitPool(in HitVector applied, in HitOrigin origin)
            {
                if (_player == null || _armorPieces == null || _armorPieces.Count == 0)
                    return false;

                float totalWear = applied.TotalDamage;
                if (totalWear <= 0.0001f) return false;

                float armorSum = 0f;
                for (int i = 0; i < _armorPieces.Count; i++)
                {
                    armorSum += Mathf.Max(0f, _armorPieces[i].GetArmor());
                }

                bool brokeAny = false;
                for (int i = 0; i < _armorPieces.Count; i++)
                {
                    var piece = _armorPieces[i];
                    if (piece.m_shared == null || !piece.m_shared.m_useDurability) continue;

                    float share = armorSum > 0.001f
                        ? Mathf.Max(0f, piece.GetArmor()) / armorSum
                        : 1f / _armorPieces.Count;
                    float pieceWear = totalWear * share;
                    piece.m_durability = Mathf.Max(0f, piece.m_durability - pieceWear);
                    if (piece.m_durability <= 0f) brokeAny = true;
                }

                return brokeAny;
            }
        }

        private static void ContributeArmorLayer(IDestructible target, DamageContext ctx, HitOrigin origin, DefenseStackBuilder builder)
        {
            if (ctx.IsPreview || ctx.IsCancelled || target is not Character character) return;
            if (ctx.Flags.HasFlag(DamageFlags.IgnoresArmor) || ctx.Flags.HasFlag(DamageFlags.TrueDamage)) return;

            float generalEff = CharacterStatManager.GetStat(character, CharacterStatType.ArmorEfficiency);
            float bluntEff = generalEff + CharacterStatManager.GetStat(character, CharacterStatType.BluntArmorEfficiency);
            float slashEff = generalEff + CharacterStatManager.GetStat(character, CharacterStatType.SlashArmorEfficiency);
            float pierceEff = generalEff + CharacterStatManager.GetStat(character, CharacterStatType.PierceArmorEfficiency);

            float bluntArmor = ctx.Defense.GetArmorForType(DamageType.Blunt);
            float slashArmor = ctx.Defense.GetArmorForType(DamageType.Slash);
            float pierceArmor = ctx.Defense.GetArmorForType(DamageType.Pierce);
            float fireArmor = ctx.Defense.GetArmorForType(DamageType.Fire);
            float frostArmor = ctx.Defense.GetArmorForType(DamageType.Frost);
            float lightArmor = ctx.Defense.GetArmorForType(DamageType.Lightning);
            float poisonArmor = ctx.Defense.GetArmorForType(DamageType.Poison);
            float spiritArmor = ctx.Defense.GetArmorForType(DamageType.Spirit);

            if (bluntArmor <= 0f && slashArmor <= 0f && pierceArmor <= 0f &&
                fireArmor <= 0f && frostArmor <= 0f && lightArmor <= 0f && poisonArmor <= 0f && spiritArmor <= 0f)
            {
                return;
            }

            Player? player = character as Player;
            bool layeredDur = CombatRulesRegistry.LayeredDurabilityEnabled;
            bool overhaulStagger = CombatRulesRegistry.StaggerOverhaulEnabled;
            List<ItemDrop.ItemData>? pieces = player != null ? CharacterStatsHelper.GetEquippedArmorPieces(player) : null;

            var layer = new ArmorLayer(player, pieces);
            HitChannelMask armorZeroMask = overhaulStagger
                ? (HitChannelMask.Kinetic | HitChannelMask.Utility)
                : (HitChannelMask.Push | HitChannelMask.Utility);
            layer.SplitTransforms.Add(ChannelScaleTransform.ZeroChannels(armorZeroMask, "ArmorMask"));

            var curve = new ArmorCurveTransform(
                "ArmorCurve",
                HitChannelMask.Physical | HitChannelMask.Elemental,
                CombatRulesRegistry.ArmorModel,
                CombatRulesRegistry.ArmorScaleConstant,
                uniformArmor: 0f,
                penetrationFlat: ctx.ArmorPenetrationFlat,
                penetrationPercent: ctx.ArmorPenetrationPercent);

            curve.SetChannelArmor(HitChannel.Blunt, bluntArmor, bluntEff);
            curve.SetChannelArmor(HitChannel.Slash, slashArmor, slashEff);
            curve.SetChannelArmor(HitChannel.Pierce, pierceArmor, pierceEff);
            curve.SetChannelArmor(HitChannel.Fire, fireArmor, 0f);
            curve.SetChannelArmor(HitChannel.Frost, frostArmor, 0f);
            curve.SetChannelArmor(HitChannel.Lightning, lightArmor, 0f);
            curve.SetChannelArmor(HitChannel.Poison, poisonArmor, 0f);
            curve.SetChannelArmor(HitChannel.Spirit, spiritArmor, 0f);

            IHitVectorTransform armorSplit = overhaulStagger
                ? curve
                : new ProportionalFollowSplitTransform(curve, HitChannelMask.Physical | HitChannelMask.Lightning, HitChannel.Stagger);
            layer.SplitTransforms.Add(armorSplit);

            float physAC = Mathf.Max(bluntArmor, Mathf.Max(slashArmor, pierceArmor));
            string? armorWearDesc = null;

            if (pieces != null && pieces.Count > 0)
            {
                float totalMaxDur = 0f;
                float totalArmor = 0f;
                for (int i = 0; i < pieces.Count; i++)
                {
                    totalMaxDur += pieces[i].GetMaxDurability();
                    totalArmor += Mathf.Max(0f, pieces[i].GetArmor());
                }

                float? explicitWearRatio = CombatRulesRegistry.ArmorWearRatio;
                float wArmor;
                if (explicitWearRatio.HasValue)
                {
                    wArmor = Mathf.Max(0f, explicitWearRatio.Value);
                }
                else
                {
                    float hitsToBreak = layeredDur ? Mathf.Max(1f, CombatRulesRegistry.ArmorHardHitsToBreak) : 200f;
                    float maxWearRatio = layeredDur ? 0.25f : 0.10f;
                    wArmor = Mathf.Min(maxWearRatio, (totalMaxDur / hitsToBreak) / Mathf.Max(1f, totalArmor));
                }
                wArmor *= Game.m_durabilityRate;
                float durEff = CharacterStatManager.GetStat(character, CharacterStatType.DurabilityEfficiency);
                if (durEff > 0.001f)
                {
                    wArmor *= 1f / Mathf.Max(0.01f, 1f + durEff);
                }
                wArmor = Mathf.Clamp01(wArmor);

                var res = new ChannelScaleTransform("ArmorDurabilityRes", wArmor);
                res.SetMask(HitChannelMask.Kinetic, 0f);
                layer.ResistanceTransforms.Add(res);
                armorWearDesc = $"Wear x{wArmor:0.##}";
            }
            else
            {
                layer.ResistanceTransforms.Add(ChannelScaleTransform.ZeroChannels(HitChannelMask.All, "ArmorNoLayerWear"));
            }

            layer.TraceSummary = armorWearDesc != null ? $"AC {physAC:F0}, {armorWearDesc}" : $"AC {physAC:F0}";
            builder.AddLayer(layer);
        }

        // ------------------------------------------------------------------
        // Contributor 4: TerminalLayer (Priority 1000) — All IDestructibles
        // ------------------------------------------------------------------
        private sealed class CharacterTerminalLayer : DefenseLayerBase
        {
            private readonly Character _target;
            private readonly DamageContext _ctx;

            public CharacterTerminalLayer(Character target, DamageContext ctx)
                : base(TerminalLayerId, target.GetHoverName(), 1000)
            {
                _target = target;
                _ctx = ctx;
                PoolUnit = "HP";
            }

            public override bool CommitPool(in HitVector applied, in HitOrigin origin)
            {
                applied.WriteToDamageContext(_ctx);
                _ctx.Hit.m_pushForce = Mathf.Max(0f, applied.Push);

                if (applied.Stagger > 0.001f && !_ctx.IsPreview && !_ctx.IsCancelled)
                {
                    float prevPoise = StaggerManager.GetCurrentPoise(_target);
                    bool broke = StaggerManager.AddPoiseDamage(_target, applied.Stagger, origin.HitDir, origin.Owner);
                    _ctx.BlockHandledStagger = true;
                    if (broke) _ctx.CausedStagger = true;

                    if (_ctx.Trace != null)
                    {
                        float threshold = StaggerManager.GetEffectiveThreshold(_target);
                        if (broke)
                        {
                            _ctx.Trace.RecordStep(
                                DamagePhase.PostHitProcs,
                                "Staggered",
                                $"{_target.GetHoverName()} (poise {threshold:F1}/{threshold:F1})",
                                threshold);
                        }
                        var poiseRec = _ctx.PoiseRecord ?? new PoiseTraceRecord();
                        poiseRec.TargetName = _target.GetHoverName();
                        poiseRec.EffectiveThreshold = threshold;
                        poiseRec.PreviousPoise = prevPoise;
                        poiseRec.CurrentPoise = StaggerManager.GetCurrentPoise(_target);
                        poiseRec.BrokePoise = broke;
                        poiseRec.FinalPoiseDamage = applied.Stagger;
                        if (poiseRec.BasePoiseDamage <= 0.001f) poiseRec.BasePoiseDamage = applied.Stagger;
                        _ctx.Trace.RecordPoise(poiseRec);
                    }
                }
                else if (_ctx.Flags.HasFlag(DamageFlags.WasBlocked))
                {
                    _ctx.BlockHandledStagger = true;
                }

                return _target.GetHealth() - applied.TotalDamage <= 0f;
            }
        }

        private sealed class ObjectTerminalLayer : DefenseLayerBase
        {
            private readonly DamageContext _ctx;

            public ObjectTerminalLayer(DamageContext ctx, string displayName)
                : base(TerminalLayerId, displayName, 1000)
            {
                _ctx = ctx;
                PoolUnit = "Structure";
            }

            public override bool CommitPool(in HitVector applied, in HitOrigin origin)
            {
                applied.WriteToDamageContext(_ctx);
                return false;
            }
        }

        private static void ContributeTerminalLayer(IDestructible target, DamageContext ctx, HitOrigin origin, DefenseStackBuilder builder)
        {
            if (target is Character character)
            {
                var layer = new CharacterTerminalLayer(character, ctx);

                var res = new ChannelScaleTransform("BodyResistances", 1f);
                float maxResistDmg = 0f;
                float minResistMult = 1f;

                for (int i = 0; i < 10; i++)
                {
                    var ch = (HitChannel)i;
                    if (!ch.TryToDamageType(out var dt)) continue;

                    float mult = ctx.Defense.GetResistanceForType(dt);
                    if (dt == DamageType.Chop && !ctx.Defense.Resistances.ContainsKey(DamageType.Chop)) mult = 0f;
                    else if (dt == DamageType.Pickaxe && !ctx.Defense.Resistances.ContainsKey(DamageType.Pickaxe)) mult = 0f;

                    var resStat = CharacterStatManager.GetResistanceStat(dt);
                    if (resStat.HasValue) mult *= CharacterStatManager.GetStat(character, resStat.Value);
                    if (dt.IsPhysical()) mult *= CharacterStatManager.GetStat(character, CharacterStatType.ResistancePhysical);
                    else if (dt.IsElemental()) mult *= CharacterStatManager.GetStat(character, CharacterStatType.ResistanceElemental);

                    res.SetWeight(ch, Mathf.Max(0f, mult));

                    float dmg = ctx.GetDamage(dt) * mult;
                    if (dmg > maxResistDmg)
                    {
                        maxResistDmg = dmg;
                        minResistMult = mult;
                    }
                }

                // Stagger & Push resistance
                if (!StaggerManager.CanBeStaggered(character))
                {
                    res.SetWeight(HitChannel.Stagger, 0f);
                }
                else if (origin.IsReaction || CombatRulesRegistry.StaggerOverhaulEnabled)
                {
                    res.SetWeight(HitChannel.Stagger, 1f);
                }
                else
                {
                    float stagDmgSum = 0f;
                    float stagResWeighted = 0f;
                    foreach (var ch in new[] { HitChannel.Blunt, HitChannel.Slash, HitChannel.Pierce, HitChannel.Lightning })
                    {
                        if (ch.TryToDamageType(out var sdt))
                        {
                            float d = ctx.GetDamage(sdt);
                            if (d > 0.001f)
                            {
                                stagDmgSum += d;
                                stagResWeighted += d * res.GetWeight(ch);
                            }
                        }
                    }
                    res.SetWeight(HitChannel.Stagger, stagDmgSum > 0.001f ? (stagResWeighted / stagDmgSum) : 1f);
                }
                res.SetWeight(HitChannel.Push, 1f);

                layer.ResistanceTransforms.Add(res);
                layer.TraceSummary = BuildMultiplierSummary(ctx, origin, res, includeStagger: true);
                DamagePipeline.CurrentSignificantModifier = EntityDefenseRegistry.ToVanillaModifier(minResistMult);

                if (origin.Delivery is HitDelivery.Melee or HitDelivery.Area && origin.Owner is Player)
                {
                    layer.Reactions.Add((in LayerTransaction tx) =>
                    {
                        if (CombatRulesRegistry.WorldObjectToolWearEnabled)
                        {
                            ReverseReactionNetwork.ApplyWeaponWear(
                                tx.Origin.Owner,
                                tx.Origin.SourceWeapon,
                                tx.Origin.SourcePrefabId,
                                wearAmount: 1.0f,
                                tx.Origin.HitPoint);
                        }
                        else if (!AttackModifierPatch.SwingAppliedVanillaWear)
                        {
                            AttackModifierPatch.SwingAppliedVanillaWear = true;
                            var weapon = tx.Origin.SourceWeapon ?? (tx.Origin.Owner as Humanoid)?.GetCurrentWeapon();
                            if (weapon?.m_shared != null && weapon.m_shared.m_useDurability)
                            {
                                ReverseReactionNetwork.ApplyWeaponWear(
                                    tx.Origin.Owner,
                                    weapon,
                                    tx.Origin.SourcePrefabId,
                                    wearAmount: weapon.m_shared.m_useDurabilityDrain,
                                    tx.Origin.HitPoint);
                            }
                        }
                    });
                }

                builder.AddLayer(layer);
                return;
            }

            // Non-character IDestructible (TreeBase, TreeLog, MineRock, MineRock5, Destructible, WearNTear)
            int minToolTier = GetObjectMinToolTier(target, out bool isTree, out bool isStone, out bool isPiece);
            bool tooHard = origin.ToolTier < minToolTier;
            string displayName = target is Component c ? c.gameObject.name.Replace("(Clone)", "") : target.GetType().Name;

            var objLayer = new ObjectTerminalLayer(ctx, displayName);
            var objRes = new ChannelScaleTransform("ObjectResistances", 1f);

            float objMaxDmg = 0f;
            float objMinMult = 1f;
            for (int i = 0; i < 10; i++)
            {
                var ch = (HitChannel)i;
                if (!ch.TryToDamageType(out var dt)) continue;

                float mult = tooHard ? 0f : ctx.Defense.GetResistanceForType(dt);
                objRes.SetWeight(ch, Mathf.Max(0f, mult));

                float dmg = ctx.GetDamage(dt) * mult;
                if (dmg > objMaxDmg)
                {
                    objMaxDmg = dmg;
                    objMinMult = mult;
                }
            }
            objRes.SetMask(HitChannelMask.Kinetic, 0f);
            objLayer.ResistanceTransforms.Add(objRes);
            objLayer.TraceSummary = tooHard
                ? $"Tier {origin.ToolTier} < {minToolTier}"
                : BuildMultiplierSummary(ctx, origin, objRes, includeStagger: false);
            DamagePipeline.CurrentSignificantModifier = EntityDefenseRegistry.ToVanillaModifier(objMinMult);

            if (origin.Delivery is HitDelivery.Melee or HitDelivery.Area && origin.Owner is Player)
            {
                objLayer.Reactions.Add((in LayerTransaction tx) =>
                {
                    var weapon = tx.Origin.SourceWeapon ?? (tx.Origin.Owner as Humanoid)?.GetCurrentWeapon();
                    if (!CombatRulesRegistry.WorldObjectToolWearEnabled)
                    {
                        if (!AttackModifierPatch.SwingAppliedVanillaWear &&
                            weapon?.m_shared != null && weapon.m_shared.m_useDurability)
                        {
                            AttackModifierPatch.SwingAppliedVanillaWear = true;
                            ReverseReactionNetwork.ApplyWeaponWear(
                                tx.Origin.Owner,
                                weapon,
                                tx.Origin.SourcePrefabId,
                                wearAmount: weapon.m_shared.m_useDurabilityDrain,
                                tx.Origin.HitPoint);
                        }
                        return;
                    }

                    var family = weapon != null ? EquipmentRegistry.Resolve(weapon) : null;
                    bool isAxe = family != null && family.HasTag(EquipmentTags.Woodcutting);
                    bool isPickaxe = family != null && family.HasTag(EquipmentTags.Mining);

                    float wear;
                    if (isTree)
                    {
                        float baseWear = 1.0f + 0.5f * minToolTier;
                        wear = isAxe
                            ? baseWear * Mathf.Clamp(1f + 0.35f * (minToolTier - tx.Origin.ToolTier), 0.4f, 2.5f)
                            : baseWear * 2.0f;
                    }
                    else if (isStone)
                    {
                        float baseWear = 1.0f + 0.5f * minToolTier;
                        wear = isPickaxe
                            ? baseWear * Mathf.Clamp(1f + 0.35f * (minToolTier - tx.Origin.ToolTier), 0.4f, 2.5f)
                            : baseWear * 2.5f;
                    }
                    else
                    {
                        wear = isPiece ? 1.0f : 0.5f;
                    }

                    if (tooHard)
                    {
                        wear = Mathf.Max(wear, 2.0f);
                    }

                    string? sfx = null;
                    if (tooHard || (isStone && !isPickaxe))
                    {
                        sfx = IsMetallicTool(weapon) ? "sfx_metal_blocked" : "sfx_rock_hit";
                    }

                    ReverseReactionNetwork.ApplyWeaponWear(
                        tx.Origin.Owner,
                        tx.Origin.SourceWeapon,
                        tx.Origin.SourcePrefabId,
                        wear,
                        tx.Origin.HitPoint,
                        sfx);
                });
            }

            builder.AddLayer(objLayer);
        }

        private static string BuildMultiplierSummary(
            DamageContext ctx,
            in HitOrigin origin,
            ChannelScaleTransform res,
            bool includeStagger)
        {
            List<string>? parts = null;
            for (int i = 0; i < 10; i++)
            {
                var ch = (HitChannel)i;
                if (!ch.TryToDamageType(out var dt)) continue;
                if (ctx.GetDamage(dt) <= 0.01f) continue;

                float mult = res.GetWeight(ch);
                if (Mathf.Abs(mult - 1f) <= 0.01f) continue;

                parts ??= new List<string>(4);
                parts.Add($"{ch} x{mult:0.##}");
            }

            if (includeStagger && origin.RawHit != null &&
                (origin.RawHit.m_staggerMultiplier > 0.01f || origin.RawHit.m_damage.m_blunt > 0.01f))
            {
                float stagWeight = res.GetWeight(HitChannel.Stagger);
                if (Mathf.Abs(stagWeight - 1f) > 0.01f)
                {
                    parts ??= new List<string>(4);
                    parts.Add($"Stagger x{stagWeight:0.##}");
                }
            }

            return parts != null ? string.Join(", ", parts) : string.Empty;
        }

        private static int GetObjectMinToolTier(IDestructible target, out bool isTree, out bool isStone, out bool isPiece)
        {
            isTree = false;
            isStone = false;
            isPiece = false;

            if (target is TreeBase tb) { isTree = true; return tb.m_minToolTier; }
            if (target is TreeLog tl) { isTree = true; return tl.m_minToolTier; }
            if (target is MineRock mr) { isStone = true; return mr.m_minToolTier; }
            if (target is MineRock5 mr5) { isStone = true; return mr5.m_minToolTier; }
            if (target is WearNTear) { isPiece = true; return 0; }
            if (target is global::Destructible d)
            {
                isTree = d.m_destructibleType == DestructibleType.Tree;
                isStone = d.m_destructibleType == DestructibleType.Default &&
                          d.gameObject.name.IndexOf("rock", StringComparison.OrdinalIgnoreCase) >= 0;
                return d.m_minToolTier;
            }
            return 0;
        }

        private static bool IsMetallicTool(ItemDrop.ItemData? weapon)
        {
            if (weapon?.m_shared == null) return false;
            string name = (weapon.m_dropPrefab != null ? weapon.m_dropPrefab.name : weapon.m_shared.m_name) ?? string.Empty;
            if (name.IndexOf("Club", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Wood", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Flint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Antler", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Bone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Stone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Torch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Unarmed", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            return true;
        }
    }
}
