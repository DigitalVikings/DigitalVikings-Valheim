using System.Collections.Generic;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;
using VikingLib.Equipment;
using VikingLib.Prefabs;
using VikingLib.UI.Tooltip;
using VikingLib.UI.Tooltip.Model;
using VikingWeapons.Combat;
using VikingWeapons.Configuration;

namespace VikingWeapons.Families
{
    /// <summary>
    /// Cohesive OOP family overhauls for VikingWeapons.
    /// Each family class owns its attack profile, prefab tuning, combat hooks, speed scaling, and tooltips.
    /// </summary>
    public static class WeaponFamilyOverhauls
    {
        private static readonly WeaponFamilyTooltipContributor TooltipContributor = new();

        public static void RegisterAll()
        {
            PrefabModifierRegistry.BeginBatch();
            try
            {
                EquipmentRegistry.ClearFamilyOverrides(VikingWeaponsPlugin.ModGUID);
                WeaponAttackRegistry.ClearOverrides(VikingWeaponsPlugin.ModGUID);
                TooltipDocumentPipeline.UnregisterContributor(TooltipContributor);

                if (!ModConfig.ModEnabled.Value) return;

                TooltipDocumentPipeline.RegisterContributor(TooltipContributor);

                if (ModConfig.SwordOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Sword1H, new Sword1HOverhaul());

                if (ModConfig.AxeOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Axe1H, new Axe1HOverhaul());

                if (ModConfig.BattleaxeOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Battleaxe2H, new Battleaxe2HOverhaul());

                if (ModConfig.ClubOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Mace1H, new Mace1HOverhaul());

                if (ModConfig.SledgeSecondaryEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Sledge2H, new Sledge2HOverhaul());

                if (ModConfig.PolearmOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Polearm, new PolearmOverhaul());

                if (ModConfig.SpearOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Spear1H, new Spear1HOverhaul());

                if (ModConfig.KnifeOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Knife1H, new Knife1HOverhaul());

                if (ModConfig.FistOverhaulEnabled.Value)
                {
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.Unarmed, new UnarmedOverhaul());
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.FistWeapon, new FistWeaponOverhaul());
                }

                if (ModConfig.ShieldOverhaulEnabled.Value)
                    EquipmentRegistry.RegisterFamilyOverride(VikingWeaponsPlugin.ModGUID, EquipmentIds.TowerShield, new TowerShieldOverhaul());
            }
            finally
            {
                PrefabModifierRegistry.ReapplyAll();
                PrefabModifierRegistry.EndBatch();
            }
        }

        public static void UnregisterAll()
        {
            TooltipDocumentPipeline.UnregisterContributor(TooltipContributor);
        }

        internal static WeaponFamilyTuning CreateLiveTuning() => new()
        {
            SwordPrimaryCleave = ModConfig.SwordPrimaryCleave.Value,
            SwordDamageMultiplier = ModConfig.SwordDamageMultiplier.Value,
            SwordFinisherMultiplier = ModConfig.SwordFinisherMultiplier.Value,
            SwordSecondaryDamageMultiplier = ModConfig.SwordSecondaryDamageMultiplier.Value,
            SwordSecondaryCleave = ModConfig.SwordSecondaryCleave.Value,
            SwordSecondaryPierce = ModConfig.SwordSecondaryPierce.Value,
            SwordRiposteEnabled = ModConfig.SwordRiposteEnabled.Value,
            SwordRiposteWindowSeconds = ModConfig.SwordRiposteWindowSeconds.Value,
            SwordRiposteSpeedMultiplier = ModConfig.SwordRiposteSpeedMultiplier.Value,
            SwordRiposteDamageMultiplier = ModConfig.SwordRiposteDamageMultiplier.Value,

            AxePrimaryCleave = ModConfig.AxePrimaryCleave.Value,
            AxeFinisherMultiplier = ModConfig.AxeFinisherMultiplier.Value,
            AxeSecondaryDamageMultiplier = ModConfig.AxeSecondaryDamageMultiplier.Value,
            AxeSecondaryCleave = ModConfig.AxeSecondaryCleave.Value,
            AxeSecondaryLogChopMultiplier = ModConfig.AxeSecondaryLogChopMultiplier.Value,

            BattleaxeSecondaryDamageTypeBlunt = ModConfig.BattleaxeSecondaryDamageTypeBlunt.Value,
            BattleaxePrimaryCleave = ModConfig.BattleaxePrimaryCleave.Value,
            BattleaxeDamageMultiplier = ModConfig.BattleaxeDamageMultiplier.Value,
            BattleaxeFinisherMultiplier = ModConfig.BattleaxeFinisherMultiplier.Value,
            BattleaxePrimaryStaggerMultiplier = ModConfig.BattleaxePrimaryStaggerMultiplier.Value,
            BattleaxeSecondaryDamageMultiplier = ModConfig.BattleaxeSecondaryDamageMultiplier.Value,
            BattleaxeSecondaryStaggerMultiplier = ModConfig.BattleaxeSecondaryStaggerMultiplier.Value,

            ClubPrimaryCleave = ModConfig.ClubPrimaryCleave.Value,
            ClubDamageMultiplier = ModConfig.ClubDamageMultiplier.Value,
            ClubFinisherMultiplier = ModConfig.ClubFinisherMultiplier.Value,
            ClubSecondaryDamageMultiplier = ModConfig.ClubSecondaryDamageMultiplier.Value,
            ClubSecondaryCleave = ModConfig.ClubSecondaryCleave.Value,
            ClubSecondaryStaggerMultiplier = ModConfig.ClubSecondaryStaggerMultiplier.Value,
            ClubSecondaryStaggerDamageMultiplier = ModConfig.ClubSecondaryStaggerDamageMultiplier.Value,

            SledgeSecondaryDamageRatio = ModConfig.SledgeSecondaryDamageRatio.Value,

            PolearmSecondarySlashDamage = ModConfig.PolearmSecondarySlashDamage.Value,
            PolearmSecondaryDamageMultiplier = ModConfig.PolearmSecondaryDamageMultiplier.Value,
            PolearmSecondaryCleave = ModConfig.PolearmSecondaryCleave.Value,

            SpearPrimaryReach = ModConfig.SpearPrimaryReach.Value,

            KnifePrimarySlashDamage = ModConfig.KnifePrimarySlashDamage.Value,
            KnifeFinisherPierceDamage = ModConfig.KnifeFinisherPierceDamage.Value,
            KnifeSecondaryPierceDamage = ModConfig.KnifeSecondaryPierceDamage.Value,
            KnifePrimaryCleave = ModConfig.KnifePrimaryCleave.Value,
            KnifeDamageMultiplier = ModConfig.KnifeDamageMultiplier.Value,
            KnifeFinisherMultiplier = ModConfig.KnifeFinisherMultiplier.Value,
            KnifeSecondaryDamageMultiplier = ModConfig.KnifeSecondaryDamageMultiplier.Value,
            KnifeSecondaryCleave = ModConfig.KnifeSecondaryCleave.Value,

            FistSecondaryBluntDamage = ModConfig.FistSecondaryBluntDamage.Value,
            FistPrimaryCleave = ModConfig.FistPrimaryCleave.Value,
            FistDamageMultiplier = ModConfig.FistDamageMultiplier.Value,
            FistSecondaryDamageMultiplier = ModConfig.FistSecondaryDamageMultiplier.Value,
            FistSecondaryCleave = ModConfig.FistSecondaryCleave.Value,

            TowerShieldMovementModifier = ModConfig.TowerShieldMovementModifier.Value
        };
    }

    internal sealed class WeaponFamilyTooltipContributor : ITooltipContributor
    {
        public int Priority => 50;

        public bool CanContribute(ITooltipContext context)
        {
            if (!ModConfig.ModEnabled.Value) return false;
            if (!context.TryGetSubject<ItemDrop.ItemData>(out var item) || item == null) return false;
            if (!context.TryGetMetadata<ItemArchetype>("archetype", out var archetype)) return false;

            return archetype is Sword1HOverhaul or Mace1HOverhaul or Axe1HOverhaul;
        }

        public void Contribute(TooltipDocument document, ITooltipContext context)
        {
            if (!context.TryGetSubject<ItemDrop.ItemData>(out var item) || item == null) return;
            if (!context.TryGetMetadata<ItemArchetype>("archetype", out var archetype) || archetype == null) return;

            if (!item.HaveSecondaryAttack()) return;

            var passive = WeaponFamilyProfiles.TryGetPassiveCallout(archetype.Id, WeaponFamilyOverhauls.CreateLiveTuning());
            if (!passive.HasValue) return;

            if (!string.IsNullOrWhiteSpace(passive.Value.TargetAttack))
            {
                document.AddAttackEffect(
                    targetAttackTitle: passive.Value.TargetAttack!,
                    title: passive.Value.Title,
                    body: passive.Value.Body,
                    iconId: "keystone");
            }
            else
            {
                document.AddCallout(
                    title: passive.Value.Title,
                    body: passive.Value.Body,
                    tag: null,
                    tone: TooltipTone.Accent,
                    visibility: TooltipVisibility.Always,
                    order: 68,
                    iconId: "keystone");
            }
        }
    }

    public sealed class Sword1HOverhaul : MeleeWeaponArchetype
    {
        public Sword1HOverhaul()
            : base(EquipmentIds.Sword1H, "1H Sword", Skills.SkillType.Swords, EquipmentIds.Sword1H,
                   Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }) { }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildSword1H(WeaponFamilyOverhauls.CreateLiveTuning());

        public override void OnParry(Humanoid defender, Character? attacker, HitData hit)
        {
            if (ModConfig.SwordRiposteEnabled.Value)
            {
                WeaponSecondaryStateManager.OpenRiposteWindow(defender, ModConfig.SwordRiposteWindowSeconds.Value);
                CombatFeedbackCues.PlayRiposteReady(defender, ModConfig.SwordRiposteWindowSeconds.Value);
            }
        }

        public override void OnAttackerModifiers(DamageContext ctx, WeaponAttackInfo attackInfo)
        {
            if (ctx.IsPreview || !ModConfig.SwordRiposteEnabled.Value || attackInfo.StepKey != "secondary") return;
            if (ctx.Attacker is not Humanoid humanoid) return;

            var currentAttack = HumanoidAttackHelper.GetCurrentAttack(humanoid);
            if (WeaponSecondaryStateManager.IsActiveRiposteAttack(humanoid, currentAttack))
            {
                float mult = ModConfig.SwordRiposteDamageMultiplier.Value;
                if (mult > 1.001f)
                {
                    ctx.AddMultiplier(mult, "Sword Riposte", DamageType.Pierce);
                }
            }
        }

        public override float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary)
        {
            if (isSecondary)
            {
                return ModConfig.SwordRiposteEnabled.Value && WeaponSecondaryStateManager.IsActiveRiposteAttack(character, attack)
                    ? ModConfig.SwordRiposteSpeedMultiplier.Value
                    : 1.0f;
            }
            return ModConfig.SwordAttackSpeedMultiplier.Value;
        }

        public override float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale)
        {
            return speedScale * GetAttackSpeedMultiplier(character, weapon, attack, isSecondary);
        }
    }

    public sealed class Axe1HOverhaul : MeleeWeaponArchetype
    {
        public Axe1HOverhaul()
            : base(EquipmentIds.Axe1H, "1H Axe", Skills.SkillType.Axes, EquipmentIds.Axe1H,
                   Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded, EquipmentTags.Woodcutting }) { }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildAxe1H(WeaponFamilyOverhauls.CreateLiveTuning());

        public override void OnAttackerModifiers(DamageContext ctx, WeaponAttackInfo attackInfo)
        {
            if (ctx.IsPreview || attackInfo.StepKey != "secondary") return;
            if (!EnvironmentalTargetHelper.IsFelledTree(ctx)) return;

            float mult = ModConfig.AxeSecondaryLogChopMultiplier.Value;
            if (mult > 1.001f)
            {
                ctx.AddMultiplier(mult, "Axe Log Splitter", DamageType.Chop);
            }
        }

        public override float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary)
        {
            return isSecondary && ModConfig.AxeSecondarySpeedEnabled.Value ? ModConfig.AxeSecondarySpeedMultiplier.Value : 1.0f;
        }

        public override float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale)
        {
            if (!ModConfig.AxeSecondarySpeedEnabled.Value) return speedScale;
            string currentAnim = attack?.m_attackAnimation ?? weapon.m_shared?.m_secondaryAttack?.m_attackAnimation ?? "";
            return currentAnim == "axe_secondary" ? speedScale * ModConfig.AxeSecondarySpeedMultiplier.Value : speedScale;
        }
    }

    public sealed class Battleaxe2HOverhaul : MeleeWeaponArchetype
    {
        public Battleaxe2HOverhaul()
            : base(EquipmentIds.Battleaxe2H, "2H Battleaxe", Skills.SkillType.Axes, EquipmentIds.Battleaxe2H,
                   Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded, EquipmentTags.Woodcutting }) { }

        public override void ConfigurePrefab(ItemDrop.ItemData.SharedData shared, ItemDrop.ItemData item)
        {
            if (shared.m_attack != null)
            {
                shared.m_attack.m_staggerMultiplier = ModConfig.BattleaxePrimaryStaggerMultiplier.Value;
                shared.m_attack.m_forceMultiplier = ModConfig.BattleaxePrimaryKnockbackMultiplier.Value;
            }
            if (shared.m_secondaryAttack != null)
            {
                shared.m_secondaryAttack.m_staggerMultiplier = ModConfig.BattleaxeSecondaryStaggerMultiplier.Value;
                shared.m_secondaryAttack.m_forceMultiplier = ModConfig.BattleaxeSecondaryKnockbackMultiplier.Value;
            }
        }

        public override WeaponAttackProfile BuildAttackProfile()
        {
            var profile = WeaponFamilyProfiles.BuildBattleaxe2H(WeaponFamilyOverhauls.CreateLiveTuning());
            float pForce = ModConfig.BattleaxePrimaryKnockbackMultiplier.Value;
            profile.Steps["primary_1"].ForceMultiplier = pForce;
            profile.Steps["primary_2"].ForceMultiplier = pForce;
            profile.Steps["primary_3"].ForceMultiplier = pForce;
            profile.Steps["secondary"].ForceMultiplier = ModConfig.BattleaxeSecondaryKnockbackMultiplier.Value;
            return profile;
        }

        public override void OnAttackerModifiers(DamageContext ctx, WeaponAttackInfo attackInfo)
        {
            if (attackInfo.Weapon?.m_shared == null) return;
            if (attackInfo.StepKey == "secondary")
            {
                ctx.Hit.m_damage.m_chop = 0f;
                ctx.SetDamage(DamageType.Chop, 0f);
                ctx.Hit.m_staggerMultiplier = ModConfig.BattleaxeSecondaryStaggerMultiplier.Value;
                ctx.Hit.m_pushForce = attackInfo.Weapon.m_shared.m_attackForce * ModConfig.BattleaxeSecondaryKnockbackMultiplier.Value;
            }
            else
            {
                ctx.Hit.m_staggerMultiplier = ModConfig.BattleaxePrimaryStaggerMultiplier.Value;
                ctx.Hit.m_pushForce = attackInfo.Weapon.m_shared.m_attackForce * ModConfig.BattleaxePrimaryKnockbackMultiplier.Value;
            }
        }
    }

    public sealed class Mace1HOverhaul : MeleeWeaponArchetype
    {
        public Mace1HOverhaul()
            : base(EquipmentIds.Mace1H, "1H Mace / Club", Skills.SkillType.Clubs, EquipmentIds.Mace1H,
                   Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }) { }

        public override void ConfigurePrefab(ItemDrop.ItemData.SharedData shared, ItemDrop.ItemData item)
        {
            if (shared.m_secondaryAttack != null)
            {
                shared.m_secondaryAttack.m_staggerMultiplier = ModConfig.ClubSecondaryStaggerMultiplier.Value;
            }
        }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildMace1H(WeaponFamilyOverhauls.CreateLiveTuning());

        public override void OnAttackerModifiers(DamageContext ctx, WeaponAttackInfo attackInfo)
        {
            if (ctx.IsPreview || ctx.Target == null || !ctx.Target.IsStaggering()) return;
            if (attackInfo.StepKey != "secondary") return;

            float mult = ModConfig.ClubSecondaryStaggerDamageMultiplier.Value;
            if (mult > 1.001f)
            {
                ctx.AddMultiplier(mult, "Mace Stagger Executioner");
                CombatFeedbackCues.PlayStaggerExecutionerHit(ctx.Hit.m_point, ctx.Hit.m_dir);
            }
        }

        public override float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary)
        {
            return isSecondary && ModConfig.ClubSecondarySpeedEnabled.Value ? ModConfig.ClubSecondarySpeedMultiplier.Value : 1.0f;
        }

        public override float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale)
        {
            if (!ModConfig.ClubSecondarySpeedEnabled.Value) return speedScale;
            string currentAnim = attack?.m_attackAnimation ?? weapon.m_shared?.m_secondaryAttack?.m_attackAnimation ?? "";
            return currentAnim == "club_secondary" ? speedScale * ModConfig.ClubSecondarySpeedMultiplier.Value : speedScale;
        }
    }

    public sealed class Sledge2HOverhaul : MeleeWeaponArchetype
    {
        public Sledge2HOverhaul()
            : base(EquipmentIds.Sledge2H, "2H Sledge", Skills.SkillType.Clubs, EquipmentIds.Sledge2H,
                   Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded }) { }

        public override void ConfigurePrefab(ItemDrop.ItemData.SharedData shared, ItemDrop.ItemData item)
        {
            if (shared.m_secondaryAttack == null)
            {
                shared.m_secondaryAttack = new Attack();
            }
            shared.m_secondaryAttack.m_attackAnimation = "battleaxe_secondary";
            shared.m_secondaryAttack.m_attackType = Attack.AttackType.Horizontal;
            shared.m_secondaryAttack.m_hitTerrain = true;
            shared.m_secondaryAttack.m_attackStamina = 12f;
            shared.m_secondaryAttack.m_speedFactor = 0.2f;
            shared.m_secondaryAttack.m_speedFactorRotation = 0.2f;
            shared.m_secondaryAttack.m_damageMultiplier = ModConfig.SledgeSecondaryDamageRatio.Value;
            shared.m_secondaryAttack.m_forceMultiplier = 2.0f;
            shared.m_secondaryAttack.m_staggerMultiplier = 3.0f;
            shared.m_secondaryAttack.m_attackRange = 2.5f;
            shared.m_secondaryAttack.m_attackHeight = 1.0f;
            shared.m_secondaryAttack.m_attackAngle = 30f;
            shared.m_secondaryAttack.m_attackRayWidth = 0.5f;
            shared.m_secondaryAttack.m_lowerDamagePerHit = true;
            shared.m_secondaryAttack.m_multiHit = true;
        }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildSledge2H(WeaponFamilyOverhauls.CreateLiveTuning());

        public override float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary)
            => isSecondary ? 1.4f : 1.0f;

        public override float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale)
            => isSecondary ? speedScale * 1.4f : speedScale;
    }

    public sealed class PolearmOverhaul : MeleeWeaponArchetype
    {
        public PolearmOverhaul()
            : base(EquipmentIds.Polearm, "Polearm (Atgeir)", Skills.SkillType.Polearms, EquipmentIds.Polearm,
                   Handedness.TwoHanded, tags: new[] { EquipmentTags.TwoHanded }) { }

        public override void ConfigurePrefab(ItemDrop.ItemData.SharedData shared, ItemDrop.ItemData item)
        {
            if (shared.m_secondaryAttack == null) return;
            shared.m_secondaryAttack.m_staggerMultiplier = 1.0f;
            shared.m_secondaryAttack.m_forceMultiplier = 5.0f * ModConfig.PolearmSecondaryKnockbackMultiplier.Value;
        }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildPolearm(WeaponFamilyOverhauls.CreateLiveTuning());

        public override void OnAttackerModifiers(DamageContext ctx, WeaponAttackInfo attackInfo)
        {
            if (ctx.IsPreview || attackInfo.StepKey != "secondary" || attackInfo.Weapon?.m_shared == null) return;

            ctx.Hit.m_staggerMultiplier = 1.0f;

            float baseForce = attackInfo.Weapon.m_shared.m_attackForce * 5.0f;
            float mult = ModConfig.PolearmSecondaryKnockbackMultiplier.Value;
            if (mult > 0f)
            {
                ctx.Hit.m_pushForce = baseForce * mult;
            }

            var horizontalDir = new Vector3(ctx.Hit.m_dir.x, 0f, ctx.Hit.m_dir.z);
            if (horizontalDir.sqrMagnitude < 0.001f && ctx.Attacker != null && ctx.Target != null)
            {
                horizontalDir = ctx.Target.transform.position - ctx.Attacker.transform.position;
                horizontalDir.y = 0f;
                ctx.Hit.m_dir = horizontalDir.sqrMagnitude > 0.001f
                    ? horizontalDir.normalized
                    : ctx.Attacker.transform.forward;
            }
        }
    }

    public sealed class Spear1HOverhaul : MeleeWeaponArchetype
    {
        public Spear1HOverhaul()
            : base(EquipmentIds.Spear1H, "1H Spear", Skills.SkillType.Spears, EquipmentIds.Spear1H,
                   Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }) { }

        public override void ConfigurePrefab(ItemDrop.ItemData.SharedData shared, ItemDrop.ItemData item)
        {
            if (shared.m_attack == null) return;
            string desiredAnim = ModConfig.SpearPrimaryAnimation.Value;
            if (!string.IsNullOrEmpty(desiredAnim)) shared.m_attack.m_attackAnimation = desiredAnim;
            if (ModConfig.SpearPrimaryReach.Value > 0f) shared.m_attack.m_attackRange = ModConfig.SpearPrimaryReach.Value;
            if (ModConfig.SpearPrimaryHeight.Value > 0f) shared.m_attack.m_attackHeight = ModConfig.SpearPrimaryHeight.Value;
        }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildSpear1H(WeaponFamilyOverhauls.CreateLiveTuning());

        public override float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary)
        {
            if (!isSecondary && ModConfig.SpearPrimaryAnimation.Value == "sword_secondary" && ModConfig.SpearPokeSpeedMultiplier.Value > 0f)
            {
                return ModConfig.SpearPokeSpeedMultiplier.Value;
            }
            return 1.0f;
        }

        public override float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale)
        {
            string currentAnim = attack?.m_attackAnimation ?? weapon.m_shared?.m_attack?.m_attackAnimation ?? "";
            if (currentAnim == "sword_secondary")
            {
                float baseSpeed = speedScale <= 0.25f ? 1.0f : 1.5f;
                return baseSpeed * ModConfig.SpearPokeSpeedMultiplier.Value;
            }
            return speedScale;
        }
    }

    public sealed class Knife1HOverhaul : MeleeWeaponArchetype
    {
        public Knife1HOverhaul()
            : base(EquipmentIds.Knife1H, "1H Knife", Skills.SkillType.Knives, EquipmentIds.Knife1H,
                   Handedness.OneHanded, tags: new[] { EquipmentTags.OneHanded }) { }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildKnife1H(WeaponFamilyOverhauls.CreateLiveTuning());
    }

    public class UnarmedOverhaul : MeleeWeaponArchetype
    {
        public UnarmedOverhaul()
            : this(EquipmentIds.Unarmed, "Unarmed", Handedness.OneHanded, new[] { EquipmentTags.OneHanded }) { }

        protected UnarmedOverhaul(string id, string name, Handedness handedness, string[] tags)
            : base(id, name, Skills.SkillType.Unarmed, id, handedness, tags: tags) { }

        public override WeaponAttackProfile BuildAttackProfile() =>
            WeaponFamilyProfiles.BuildUnarmedOrFist(WeaponFamilyOverhauls.CreateLiveTuning());

        public override float GetAttackSpeedMultiplier(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary)
            => isSecondary ? ModConfig.FistSecondaryAttackSpeedMultiplier.Value : ModConfig.FistPrimaryAttackSpeedMultiplier.Value;

        public override float AdjustAnimEventSpeed(Humanoid character, ItemDrop.ItemData weapon, Attack? attack, bool isSecondary, float speedScale)
        {
            float mult = GetAttackSpeedMultiplier(character, weapon, attack, isSecondary);
            return Mathf.Abs(mult - 1.0f) > 0.001f ? speedScale * mult : speedScale;
        }
    }

    public sealed class FistWeaponOverhaul : UnarmedOverhaul
    {
        public FistWeaponOverhaul()
            : base(EquipmentIds.FistWeapon, "Fist / Claw Weapon", Handedness.TwoHanded, new[] { EquipmentTags.TwoHanded, EquipmentTags.DualWield }) { }
    }

    public sealed class TowerShieldOverhaul : ShieldArchetype
    {
        public TowerShieldOverhaul()
            : base(EquipmentIds.TowerShield, "Tower Shield", canParry: false) { }

        public override void ConfigurePrefab(ItemDrop.ItemData.SharedData shared, ItemDrop.ItemData item)
        {
            shared.m_movementModifier = ModConfig.TowerShieldMovementModifier.Value;
        }
    }
}
