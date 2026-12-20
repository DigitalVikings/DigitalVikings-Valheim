using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Stats;
using VikingLib.StatusEffects;
using VikingLib.UI;
using RestedRites.Configuration;
using RestedRites.Patches;
using RestedRites.Rites;

namespace RestedRites.Services
{
    public static class RestedRitesStatAdapter
    {
        public const string OwnerKey = "RestedRites";
        public const string RevenantFrenzyId = "RestedRites_RevenantFrenzy";
        public const string PredatorsRushId = "RestedRites_PredatorsRush";

        private static bool _initialized = false;
        private static bool s_bloodboundEmpowered = false;
        private static Sprite? s_revenantFrenzyIcon;
        private static Sprite? s_predatorsRushIcon;

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            RegisterStatusEffects();

            // 1. Pipeline Phase 1: Attacker Modifiers
            DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, 50, OnAttackerModifiers);

            // 2. Pipeline Defensive Hook: Carapace Ward & Slime Splash
            DamagePipeline.OnHitTaken += OnHitTaken;

            // 3. Pipeline Lethal Hit: Vile Last Stand Death Defiance
            DamagePipeline.OnLethalHit += OnLethalHit;

            // 4. Pipeline OnKill: Bloodbound 3pc Empower
            DamagePipeline.OnKill += OnKill;

            // 5. Pipeline OnCriticalHit: Brenna Fireball Blast
            DamagePipeline.OnCriticalHit += OnCriticalHit;

            // 6. Pipeline Phase 6: PostHitProcs (Fenring, Tar, Chill, Draugr Revenants)
            DamagePipeline.RegisterHandler(DamagePhase.PostHitProcs, 50, OnPostHitProcs);

            // 7. Compendium: Register custom 'Rested Rites' category in Hugin's Compendium
            CharacterStatsGlossaryPanel.RegisterCustomCategory("Rested Rites", ProvideGlossaryCategory, priority: 50);
        }

        private static void RegisterStatusEffects()
        {
            float atkSpeedFrac = ModConfig.Set_DraugrRevenants_2pc_AttackSpeed.Value * 0.01f;
            float physRedFrac = Mathf.Clamp(ModConfig.Set_DraugrRevenants_2pc_PhysicalReduction.Value * 0.01f, 0f, 0.99f);
            float physMult = 1.0f - physRedFrac;
            float duration = ModConfig.Set_DraugrRevenants_2pc_Duration.Value;

            StatusEffectBuilder.Create(RevenantFrenzyId)
                .WithName("Revenant's Fury")
                .WithTooltip($"+{ModConfig.Set_DraugrRevenants_2pc_AttackSpeed.Value:0}% Attack Speed, -{ModConfig.Set_DraugrRevenants_2pc_PhysicalReduction.Value:0}% Physical damage taken")
                .WithIcon(GetRevenantFrenzyIcon())
                .WithDuration(duration)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.AttackSpeed, atkSpeedFrac, "Revenant's Fury")
                .WithMultiplierModifier(CharacterStats.ResistancePhysical, physMult, "Revenant's Fury")
                .BuildAndRegister();

            float fenringSpeedFrac = ModConfig.Fenring_MoveSpeed.Value * 0.01f;
            float fenringDuration = ModConfig.Fenring_Duration.Value;

            StatusEffectBuilder.Create(PredatorsRushId)
                .WithName("Predator's Rush")
                .WithTooltip($"+{ModConfig.Fenring_MoveSpeed.Value:0}% Movement Speed")
                .WithIcon(GetPredatorsRushIcon())
                .WithDuration(fenringDuration)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.JogSpeed, fenringSpeedFrac, "Predator's Rush")
                .BuildAndRegister();
        }

        public static Sprite? GetPredatorsRushIcon()
        {
            if (s_predatorsRushIcon != null) return s_predatorsRushIcon;

            if (ObjectDB.instance != null)
            {
                var item = ObjectDB.instance.GetItemPrefab("TrophyFenring")?.GetComponent<ItemDrop>();
                if (item != null && item.m_itemData.m_shared.m_icons != null && item.m_itemData.m_shared.m_icons.Length > 0 && item.m_itemData.m_shared.m_icons[0] != null)
                {
                    s_predatorsRushIcon = item.m_itemData.m_shared.m_icons[0];
                    return s_predatorsRushIcon;
                }

                var wolfItem = ObjectDB.instance.GetItemPrefab("TrophyWolf")?.GetComponent<ItemDrop>();
                if (wolfItem != null && wolfItem.m_itemData.m_shared.m_icons != null && wolfItem.m_itemData.m_shared.m_icons.Length > 0 && wolfItem.m_itemData.m_shared.m_icons[0] != null)
                {
                    s_predatorsRushIcon = wolfItem.m_itemData.m_shared.m_icons[0];
                    return s_predatorsRushIcon;
                }
            }

            return StatusEffectIconFactory.GetBerserkIcon();
        }

        public static Sprite? GetRevenantFrenzyIcon()
        {
            if (s_revenantFrenzyIcon != null) return s_revenantFrenzyIcon;

            // 1. Load from embedded assembly resource
            s_revenantFrenzyIcon = AssetLoader.LoadEmbeddedSprite(
                typeof(RestedRitesStatAdapter).Assembly,
                "RestedRites.assets.icons.se_revenant_frenzy.png");
            if (s_revenantFrenzyIcon != null) return s_revenantFrenzyIcon;

            // 2. Fallback to procedural icon
            return StatusEffectIconFactory.GetBerserkIcon();
        }

        public static void SyncPlayer(Player? player)
        {
            if (player == null || player != Player.m_localPlayer || !ModConfig.ModEnabled.Value)
            {
                if (player != null)
                {
                    CharacterStatManager.RemoveModifiersByOwner(player, OwnerKey);
                }
                return;
            }

            var seMan = player.GetSEMan();
            if (seMan == null)
            {
                CharacterStatManager.RemoveModifiersByOwner(player, OwnerKey);
                return;
            }

            var rested = seMan.GetStatusEffect(StringExtensionMethods.GetStableHashCode("Rested")) as SE_Rested;
            if (rested == null)
            {
                CharacterStatManager.RemoveModifiersByOwner(player, OwnerKey);
                return;
            }

            int comfort = SERestedPatch.GetComfortLevel(rested);
            var activeEntries = AttunementManager.GetActiveEntries(player, comfort);
            var modifiers = new List<StatModifier>(64);

            // 1. Evaluate Active Trophy Rites
            for (int i = 0; i < activeEntries.Count; i++)
            {
                var entry = activeEntries[i];
                if (RiteDatabase.TryGetRite(entry.PrefabName, out var rite))
                {
                    foreach (var mod in rite.CreateModifiers(player, comfort, i, OwnerKey))
                    {
                        modifiers.Add(mod);
                    }
                }
            }

            // 2. Evaluate Active Set Bonuses
            var activeSetCounts = AttunementManager.GetActiveSetCounts(player);
            foreach (var kvp in activeSetCounts)
            {
                if (SetDatabase.TryGetSet(kvp.Key, out var set))
                {
                    foreach (var mod in set.CreateModifiers(player, kvp.Value, OwnerKey))
                    {
                        modifiers.Add(mod);
                    }
                }
            }

            // 3. Atomically Replace All RestedRites Modifiers
            CharacterStatManager.ReplaceModifiersByOwner(player, OwnerKey, modifiers);
        }

        private static void OnAttackerModifiers(DamageContext ctx)
        {
            if (ctx.Attacker is not Player player || player != Player.m_localPlayer) return;

            // The Bloodbound 3-Piece: Empowered Damage on Next Attack after Kill
            if (s_bloodboundEmpowered && AttunementManager.HasActiveSetBonus(player, SetId.TheBloodbound, 3))
            {
                s_bloodboundEmpowered = false;
                ctx.AddMultiplier(ModConfig.Set_Bloodbound_3pc_DamageMultiplier.Value, "The Bloodbound (Empowered)");
                FeedbackManager.TriggerBloodboundStrike(ctx.Hit.m_point);
            }

            // The Plains Tribe 4-Piece: Fire damage from Physical (using first-class VikingLib API)
            if (AttunementManager.HasActiveSetBonus(player, SetId.ThePlainsTribe, 4))
            {
                ctx.AddExtraDamageFromPhysical(DamageType.Fire, ModConfig.Set_PlainsTribe_4pc_FireDamagePercent.Value * 0.01f, "The Plains Tribe (4pc)");
            }

            // The Charred Duo 2-Piece: Damage with Elemental Arrows
            if (ctx.Hit.m_ranged && AttunementManager.HasActiveSetBonus(player, SetId.TheCharredDuo, 2))
            {
                if (ctx.GetTotalElementalDamage() > 0.01f || ctx.GetDamage(DamageType.Poison) > 0.01f || ctx.GetDamage(DamageType.Spirit) > 0.01f)
                {
                    ctx.AddIncreasedPercent(ModConfig.Set_CharredDuo_2pc_ElementalArrowDamage.Value * 0.01f, "The Charred Duo");
                }
            }
        }

        private static void OnHitTaken(DamageContext ctx)
        {
            if (ctx.Target is not Player player || player != Player.m_localPlayer) return;

            // Seeker Soldier (Carapace Ward): Damage Reduction on First Hit (managed via ProcCooldownManager)
            if (AttunementManager.TryGetActivePower(player, TrophyId.SeekerSoldier, out float wardPower))
            {
                float baseCd = ModConfig.SeekerSoldier_CooldownSeconds.Value;
                float cd = wardPower > 0.01f ? (baseCd / wardPower) : baseCd;
                if (ProcCooldownManager.TryTrigger(player, "RestedRites_CarapaceWard", cd, persist: false))
                {
                    float rawIncoming = ctx.GetTotalDamage();

                    // Apply physical mitigation
                    float mitPercent = ModConfig.SeekerSoldier_DamageMitigation.Value;
                    float mitMult = Mathf.Clamp01(1f - mitPercent * 0.01f);
                    ctx.AddMultiplier(mitMult, "Carapace Ward", DamageType.Blunt);
                    ctx.AddMultiplier(mitMult, "Carapace Ward", DamageType.Slash);
                    ctx.AddMultiplier(mitMult, "Carapace Ward", DamageType.Pierce);
                    FeedbackManager.TriggerCarapaceWard(player, ctx.Hit.m_point);
                    player.Message(MessageHud.MessageType.TopLeft, $"Carapace Ward absorbed {mitPercent:0}% damage! ({cd:F0}s CD)");

                    // The Hive Chitin 3-Piece: Carapace Counter (Reflect damage back via DamagePipeline.ReflectDamage)
                    if (ctx.Attacker != null && AttunementManager.HasActiveSetBonus(player, SetId.TheHiveChitin, 3))
                    {
                        float reflectFrac = ModConfig.Set_HiveChitin_3pc_ReflectPercent.Value * 0.01f;
                        if (DamagePipeline.ReflectDamage(player, ctx.Attacker, ctx, reflectFrac, DamageType.Blunt, "Carapace Counter"))
                        {
                            FeedbackManager.TriggerCarapaceCounter(ctx.Attacker, rawIncoming * reflectFrac);
                            player.Message(MessageHud.MessageType.TopLeft, $"<color=#00FFFF><b>Carapace Counter: Reflected {ModConfig.Set_HiveChitin_3pc_ReflectPercent.Value:0}% damage!</b></color>");
                        }
                    }
                }
            }

            // The Gelatinous Horde 3-Piece: Slime Splash (Chills Melee Attackers via ApplyOnHitStatus)
            if (ctx.Attacker != null && !ctx.Hit.m_ranged && AttunementManager.HasActiveSetBonus(player, SetId.TheGelatinousHorde, 3))
            {
                DamagePipeline.ApplyOnHitStatus(ctx.Attacker, "Frost", 0f, ModConfig.Set_GelatinousHorde_3pc_ChillDuration.Value, player);
            }
        }

        private static void OnLethalHit(DamageContext ctx)
        {
            if (ctx.Target is not Player player || player != Player.m_localPlayer) return;

            // Vile (Last Stand): Survive lethal damage & heal (persisted across relogs via ProcCooldownManager)
            if (AttunementManager.TryGetActivePower(player, TrophyId.Vile, out float vileBonus))
            {
                float cd = AttunementManager.HasActiveSetBonus(player, SetId.TheDraugrRevenants, 3)
                    ? ModConfig.Set_DraugrRevenants_3pc_LastStandCooldownSeconds.Value
                    : ModConfig.Vile_CooldownSeconds.Value;
                if (ProcCooldownManager.TryTrigger(player, "RestedRites_LastStand", cd, persist: true))
                {
                    // Clamps lethal blow to 1 HP
                    ctx.DefyDeath();

                    float healAmount = player.GetMaxHealth() * (vileBonus / 100f);
                    player.Heal(healAmount, true);
                    FeedbackManager.TriggerLastStand(player, healAmount);

                    if (AttunementManager.HasActiveSetBonus(player, SetId.TheDraugrRevenants, 3))
                    {
                        player.AddStamina(player.GetMaxStamina());
                        player.Message(MessageHud.MessageType.Center, "<color=#00FFFF><b>Last Stand: Defied Death & Restored Stamina!</b></color>");
                    }
                    else
                    {
                        player.Message(MessageHud.MessageType.Center, "<color=#FFD700><b>Last Stand: Defied Death!</b></color>");
                    }
                }
            }
        }

        private static void OnKill(Character attacker, Character victim, DamageContext ctx)
        {
            if (attacker is not Player player || player != Player.m_localPlayer) return;

            // The Bloodbound 3-Piece: Empower Next Attack
            if (AttunementManager.HasActiveSetBonus(player, SetId.TheBloodbound, 3))
            {
                s_bloodboundEmpowered = true;
                player.Message(MessageHud.MessageType.TopLeft, $"<color=#FF4500><b>Bloodbound: Next attack deals {ModConfig.Set_Bloodbound_3pc_DamageMultiplier.Value:0.#}x damage!</b></color>");
            }
        }

        private static bool IsValidHostileCombatTarget(Character? attacker, Character? target, DamageContext ctx)
        {
            if (attacker == null || target == null) return false;
            if (target == attacker) return false;
            if (target.IsPlayer()) return false;
            if (target.IsTamed()) return false;
            if (!BaseAI.IsEnemy(attacker, target)) return false;
            if (ctx.GetTotalDamage() <= 0.001f && ctx.Hit.GetTotalDamage() <= 0.001f) return false;
            return true;
        }

        private static void OnCriticalHit(Character attacker, Character victim, DamageContext ctx)
        {
            if (attacker is not Player player || player != Player.m_localPlayer) return;
            if (!IsValidHostileCombatTarget(player, victim, ctx)) return;

            // Brenna (Brenna's Pyre): Crits & Sneak Hits trigger an AoE Fireball Blast
            if (AttunementManager.TryGetActivePower(player, TrophyId.Brenna, out float brennaPower))
            {
                float totalDamage = ctx.GetTotalDamage();
                float aoeFire = totalDamage * (brennaPower / 100f);
                Vector3 burstPoint = ctx.Hit.m_point != Vector3.zero
                    ? ctx.Hit.m_point
                    : (victim != null ? victim.GetCenterPoint() : player.transform.position);

                FeedbackManager.TriggerBrennaFireburst(burstPoint, aoeFire, player);
            }
        }

        private static void OnPostHitProcs(DamageContext ctx)
        {
            if (ctx.Attacker is not Player attacker || attacker != Player.m_localPlayer) return;

            var target = ctx.Target;
            bool isHostileEnemy = IsValidHostileCombatTarget(attacker, target, ctx);

            // The Draugr Revenants 2-Piece: Landing a sneak attack grants Revenant's Fury (+20% Attack Speed, -30% Physical damage taken for 10s)
            if (isHostileEnemy && ctx.Flags.HasFlag(DamageFlags.Backstab) && AttunementManager.HasActiveSetBonus(attacker, SetId.TheDraugrRevenants, 2))
            {
                float duration = ModConfig.Set_DraugrRevenants_2pc_Duration.Value;
                var def = StatusEffectRegistry.GetDefinition(RevenantFrenzyId);
                if (def != null)
                {
                    float atkSpeedFrac = ModConfig.Set_DraugrRevenants_2pc_AttackSpeed.Value * 0.01f;
                    float physRedFrac = Mathf.Clamp(ModConfig.Set_DraugrRevenants_2pc_PhysicalReduction.Value * 0.01f, 0f, 0.99f);
                    float physMult = 1.0f - physRedFrac;

                    def.BaseDuration = duration;
                    def.Tooltip = $"+{ModConfig.Set_DraugrRevenants_2pc_AttackSpeed.Value:0}% Attack Speed, -{ModConfig.Set_DraugrRevenants_2pc_PhysicalReduction.Value:0}% Physical damage taken";
                    def.Modifiers.Clear();
                    def.Modifiers.Add(new StatModifierBlueprint(CharacterStats.AttackSpeed.Type, ModifierTier.IncreasedPercent, atkSpeedFrac, "Revenant's Fury"));
                    def.Modifiers.Add(new StatModifierBlueprint(CharacterStats.ResistancePhysical.Type, ModifierTier.Multiplier, physMult, "Revenant's Fury"));
                }

                var applied = StatusEffectRegistry.Apply(attacker, RevenantFrenzyId, stacks: 1, customDuration: duration);
                if (applied is VikingStatusEffect vse)
                {
                    vse.m_tooltip = $"+{ModConfig.Set_DraugrRevenants_2pc_AttackSpeed.Value:0}% Attack Speed, -{ModConfig.Set_DraugrRevenants_2pc_PhysicalReduction.Value:0}% Physical damage taken";
                }
            }

            // Fenring (Predator's Rush): +Speed on Hit
            if (isHostileEnemy && AttunementManager.TryGetActivePower(attacker, TrophyId.Fenring, out float fenringPower))
            {
                float duration = ModConfig.Fenring_Duration.Value;
                float speedFrac = fenringPower * 0.01f;
                var def = StatusEffectRegistry.GetDefinition(PredatorsRushId);
                var icon = GetPredatorsRushIcon();

                if (def != null)
                {
                    def.BaseDuration = duration;
                    def.Tooltip = $"+{fenringPower:0}% Movement Speed";
                    if (icon != null)
                    {
                        def.Icon = icon;
                    }
                    def.Modifiers.Clear();
                    def.Modifiers.Add(new StatModifierBlueprint(CharacterStats.JogSpeed.Type, ModifierTier.IncreasedPercent, speedFrac, "Predator's Rush"));
                }

                int rushHash = PredatorsRushId.GetStableHashCode();
                bool wasActive = attacker.GetSEMan()?.HaveStatusEffect(rushHash) == true;

                var applied = StatusEffectRegistry.Apply(attacker, PredatorsRushId, stacks: 1, customDuration: duration);
                if (applied is VikingStatusEffect vse)
                {
                    vse.m_tooltip = $"+{fenringPower:0}% Movement Speed";
                    if (icon != null)
                    {
                        vse.m_icon = icon;
                    }
                }

                if (!wasActive)
                {
                    FeedbackManager.TriggerPredatorsRushActivation(attacker);
                }
            }

            // Growth (Tar Coating): Heavy/ranged or light proc chance via ApplyOnHitStatus
            if (isHostileEnemy && target != null && AttunementManager.TryGetActivePower(attacker, TrophyId.Growth, out float tarPower))
            {
                bool isRanged = ctx.Hit.m_ranged;
                float chance = isRanged ? tarPower : ModConfig.Growth_TarProcChanceLight.Value;
                if (UnityEngine.Random.Range(0f, 100f) < chance)
                {
                    DamagePipeline.ApplyOnHitStatus(target, "Tarred", 0f, ModConfig.Growth_TarDuration.Value, attacker);
                    FeedbackManager.TriggerTarProc(target);
                }
            }

            // Frost Blob (Numbing Touch): Heavy/ranged or light proc chance via ApplyOnHitStatus
            if (isHostileEnemy && target != null && AttunementManager.TryGetActivePower(attacker, TrophyId.FrostBlob, out float frostPower))
            {
                bool isRanged = ctx.Hit.m_ranged;
                float chance = isRanged ? frostPower : ModConfig.FrostBlob_ChillProcChanceLight.Value;
                if (UnityEngine.Random.Range(0f, 100f) < chance)
                {
                    DamagePipeline.ApplyOnHitStatus(target, "Frost", 0f, ModConfig.FrostBlob_ChillDuration.Value, attacker);
                    FeedbackManager.TriggerFrostProc(target);
                }
            }
        }

        /// <summary>
        /// Provides structured rows for the 'Rested Rites' category inside Hugin's Compendium (Character Stats panel).
        /// Automatically sparse-pruned by VikingLib when empty.
        /// </summary>
        private static IEnumerable<(string Label, string FormattedValue)>? ProvideGlossaryCategory(Player player)
        {
            if (player == null || !ModConfig.ModEnabled.Value) return null;

            var attunedEntries = AttunementManager.GetAttunedEntries(player);
            if (attunedEntries.Count == 0) return null;

            var rested = player.GetSEMan()?.GetStatusEffect(StringExtensionMethods.GetStableHashCode("Rested")) as SE_Rested;
            bool isRested = rested != null;
            int comfort = isRested ? SERestedPatch.GetComfortLevel(rested) : SERestedPatch.GetPlayerComfort(player);
            int activeSlots = PowerCalculator.GetActiveSlots(comfort);
            int activeCount = isRested ? Math.Min(attunedEntries.Count, activeSlots) : 0;

            var rows = new List<(string Label, string FormattedValue)>();

            string statusVal = isRested
                ? $"{activeCount}/{activeSlots} Active (Comfort {comfort} • {ModConfig.ProgressionType.Value} Model)"
                : $"Inactive (Requires Rested • Comfort {comfort})";

            rows.Add(("Attunement Status", statusVal));

            // 1. Active Rites
            if (activeCount > 0)
            {
                rows.Add(("<color=#FFD700><b>Active Rites:</b></color>", string.Empty));
                for (int i = 0; i < activeCount; i++)
                {
                    var entry = attunedEntries[i];
                    if (!RiteDatabase.TryGetRite(entry.PrefabName, out TrophyRite rite)) continue;

                    float slotPct = PowerCalculator.GetSlotPercent(i, comfort);
                    string slotName = i == 0 ? "Anchor" : $"Slot {i + 1}";
                    string desc = rite.GetFormattedDescription(comfort, i);

                    rows.Add(($"• <color=#00FFFF>{rite.DisplayName}</color> ({rite.CreatureName}) <color=#FFD700>[{slotName}: {slotPct:0.#}%]</color>", desc));
                }
            }

            // 2. Inactive / Stored Rites (grayed out completely)
            int inactiveCount = attunedEntries.Count - activeCount;
            if (inactiveCount > 0)
            {
                string inactiveHeader = isRested
                    ? "<color=#808080><b>Inactive Rites (Requires Higher Comfort):</b></color>"
                    : "<color=#808080><b>Inactive Rites (Requires Rested):</b></color>";

                rows.Add((inactiveHeader, string.Empty));

                for (int i = activeCount; i < attunedEntries.Count; i++)
                {
                    var entry = attunedEntries[i];
                    if (!RiteDatabase.TryGetRite(entry.PrefabName, out TrophyRite rite)) continue;

                    string reason = isRested
                        ? $"Slot {i + 1} • Requires Comfort {AttunementManager.GetRequiredComfortForSlot(i)}"
                        : (i < activeSlots ? $"Slot {i + 1} • Requires Rested" : $"Slot {i + 1} • Requires Rested & Comfort {AttunementManager.GetRequiredComfortForSlot(i)}");

                    string desc = rite.GetBaseDescription();
                    rows.Add(($"<color=#757575>• {rite.DisplayName} ({rite.CreatureName}) [{reason}]: {desc}</color>", string.Empty));
                }
            }

            // 3. Set Synergies (separate line per bonus)
            if (isRested && activeCount > 0)
            {
                var activeSetCounts = AttunementManager.GetActiveSetCounts(player);
                bool hasSetHeader = false;

                foreach (var kvp in activeSetCounts)
                {
                    if (SetDatabase.TryGetSet(kvp.Key, out TrophySet set))
                    {
                        int pieces = kvp.Value;
                        if (pieces >= 2)
                        {
                            if (!hasSetHeader)
                            {
                                rows.Add(("<color=#FFD700><b>Active Set Synergies:</b></color>", string.Empty));
                                hasSetHeader = true;
                            }

                            rows.Add(($"• <color=#00FFFF>{set.Name}</color> ({pieces}/{set.Members.Length} Pieces)", string.Empty));

                            if (set.TwoPieceBonus != null)
                            {
                                rows.Add(("    (2pc) Bonus", set.TwoPieceBonus));
                            }

                            if (set.ThreePieceBonus != null)
                            {
                                if (pieces >= 3)
                                {
                                    rows.Add(("    (3pc) Bonus", set.ThreePieceBonus));
                                }
                                else
                                {
                                    rows.Add(($"<color=#757575>    (3pc) Bonus: {set.ThreePieceBonus} [Requires 3]</color>", string.Empty));
                                }
                            }

                            if (set.FourPieceBonus != null)
                            {
                                if (pieces >= 4)
                                {
                                    rows.Add(("    (4pc) Bonus", set.FourPieceBonus));
                                }
                                else
                                {
                                    rows.Add(($"<color=#757575>    (4pc) Bonus: {set.FourPieceBonus} [Requires 4]</color>", string.Empty));
                                }
                            }
                        }
                    }
                }
            }

            return rows;
        }
    }
}
