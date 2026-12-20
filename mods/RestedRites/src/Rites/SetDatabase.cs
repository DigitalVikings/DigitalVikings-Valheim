using System;
using System.Collections.Generic;
using RestedRites.Configuration;
using UnityEngine;
using VikingLib.Stats;

namespace RestedRites.Rites
{
    public static class SetDatabase
    {
        private static readonly Dictionary<SetId, TrophySet> SetsById = new();
        private static readonly Dictionary<TrophyId, TrophySet> SetByTrophy = new();

        public static bool IsNearTree(Vector3 pos, float radius)
        {
            var colliders = Physics.OverlapSphere(pos, radius);
            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (col != null && (col.GetComponentInParent<TreeBase>() != null || col.GetComponentInParent<TreeLog>() != null))
                {
                    return true;
                }
            }
            return false;
        }

        static SetDatabase()
        {
            // 4-Piece Sets
            Register(new TrophySet(
                SetId.PioneersOfTheWilds,
                "Pioneers of the Wilds",
                new[] { TrophyId.Boar, TrophyId.Deer, TrophyId.Neck, TrophyId.Hare },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_Pioneers_2pc_SprintEfficiency.Value:0}% Sprint Stamina Efficiency when carry weight is below {ModConfig.Set_Pioneers_2pc_WeightThreshold.Value:0}%",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.SprintEfficiency, ModConfig.Set_Pioneers_2pc_SprintEfficiency.Value * 0.01f, "Pioneers of the Wilds (2pc)",
                        c => c is Player player && player.GetInventory().GetTotalWeight() < player.GetMaxCarryWeight() * (ModConfig.Set_Pioneers_2pc_WeightThreshold.Value * 0.01f), owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_Pioneers_3pc_ForagingYield.Value:0}% Double gather & drop roll yield",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.ForagingYield, ModConfig.Set_Pioneers_3pc_ForagingYield.Value * 0.01f, "Pioneers of the Wilds (3pc)", null, owner)
                },
                fourPieceBonusGetter: () => $"+{ModConfig.Set_Pioneers_4pc_MoveSpeed.Value:0}% Movement Speed",
                fourPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.JogSpeed, ModConfig.Set_Pioneers_4pc_MoveSpeed.Value * 0.01f, "Pioneers of the Wilds (4pc)", null, owner)
                }
            ));

            Register(new TrophySet(
                SetId.TheRestlessBarrow,
                "The Restless Barrow",
                new[] { TrophyId.Skeleton, TrophyId.RancidRemains, TrophyId.Ghost, TrophyId.Wraith },
                twoPieceBonusGetter: () => $"-{ModConfig.Set_RestlessBarrow_2pc_PierceResistance.Value:0}% Piercing damage taken",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Multiplier(CharacterStats.ResistancePiercing, Math.Max(0f, 1f - ModConfig.Set_RestlessBarrow_2pc_PierceResistance.Value * 0.01f), "The Restless Barrow (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_RestlessBarrow_3pc_SneakMultiplier.Value:0.#}x Sneak attack damage multiplier",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.DamageSneak, ModConfig.Set_RestlessBarrow_3pc_SneakMultiplier.Value, "The Restless Barrow (3pc)", null, owner)
                },
                fourPieceBonusGetter: () => $"+{ModConfig.Set_RestlessBarrow_4pc_CrouchSpeed.Value:0}% Sneak movement speed & +{ModConfig.Set_RestlessBarrow_4pc_SneakEfficiency.Value:0}% Sneak Stamina Efficiency",
                fourPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.CrouchSpeed, ModConfig.Set_RestlessBarrow_4pc_CrouchSpeed.Value * 0.01f, "The Restless Barrow (4pc)", null, owner),
                    StatModifier.Increased(CharacterStats.SneakEfficiency, ModConfig.Set_RestlessBarrow_4pc_SneakEfficiency.Value * 0.01f, "The Restless Barrow (4pc)", null, owner)
                }
            ));

            Register(new TrophySet(
                SetId.TheEarthshakers,
                "The Earthshakers",
                new[] { TrophyId.Troll, TrophyId.StoneGolem, TrophyId.Morgen, TrophyId.JotunnWarrior },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_Earthshakers_2pc_PickaxeDamage.Value:0}% Pickaxe damage to rocks, ore deposits, and barriers",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.DamagePickaxe, ModConfig.Set_Earthshakers_2pc_PickaxeDamage.Value * 0.01f, "The Earthshakers (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_Earthshakers_3pc_Knockback.Value:0}% Knockback force dealt & +{ModConfig.Set_Earthshakers_3pc_StaggerDamage.Value:0}% stagger power",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.KnockbackDealt, ModConfig.Set_Earthshakers_3pc_Knockback.Value * 0.01f, "The Earthshakers (3pc)", null, owner),
                    StatModifier.Increased(CharacterStats.StaggerDamage, ModConfig.Set_Earthshakers_3pc_StaggerDamage.Value * 0.01f, "The Earthshakers (3pc)", null, owner)
                },
                fourPieceBonusGetter: () => $"+{ModConfig.Set_Earthshakers_4pc_CleaveEfficiency.Value:0}% Multi-target cleave damage efficiency",
                fourPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.CleaveEfficiency, ModConfig.Set_Earthshakers_4pc_CleaveEfficiency.Value * 0.01f, "The Earthshakers (4pc)", null, owner)
                }
            ));

            Register(new TrophySet(
                SetId.ThePlainsTribe,
                "The Plains Tribe",
                new[] { TrophyId.Fuling, TrophyId.Surtling, TrophyId.Wolf, TrophyId.Growth },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_PlainsTribe_2pc_DamageVsAfflicted.Value:0}% Damage vs tarred, slowed, or staggered enemies",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.DamageAgainstAfflicted, ModConfig.Set_PlainsTribe_2pc_DamageVsAfflicted.Value * 0.01f, "The Plains Tribe (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_PlainsTribe_3pc_MaxStamina.Value:0} Max Stamina & +{ModConfig.Set_PlainsTribe_3pc_DodgeEfficiency.Value:0}% Dodge Stamina Efficiency",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Flat(CharacterStats.MaxStamina, ModConfig.Set_PlainsTribe_3pc_MaxStamina.Value, "The Plains Tribe (3pc)", null, owner),
                    StatModifier.Increased(CharacterStats.DodgeEfficiency, ModConfig.Set_PlainsTribe_3pc_DodgeEfficiency.Value * 0.01f, "The Plains Tribe (3pc)", null, owner)
                },
                fourPieceBonusGetter: () => $"Adds +{ModConfig.Set_PlainsTribe_4pc_FireDamagePercent.Value:0}% Fire damage to all physical damage dealt"
                // fourPieceModifiers handled via Phase 1 pipeline handler
            ));

            Register(new TrophySet(
                SetId.BeastmastersOfTheHearth,
                "Beastmasters of the Hearth",
                new[] { TrophyId.Lox, TrophyId.Asksvin, TrophyId.Bear, TrophyId.Moose },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_Beastmasters_2pc_StillStaminaRegen.Value:0}% Stamina regeneration while standing completely still",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.StaminaRegen, ModConfig.Set_Beastmasters_2pc_StillStaminaRegen.Value * 0.01f, "Beastmasters of the Hearth (2pc)",
                        c => c.GetVelocity().sqrMagnitude < 0.05f, owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_Beastmasters_3pc_CartEfficiency.Value:0}% Cart Cargo Efficiency & +{ModConfig.Set_Beastmasters_3pc_ToolEfficiency.Value:0}% Tool Stamina Efficiency",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.CartWeightEfficiency, ModConfig.Set_Beastmasters_3pc_CartEfficiency.Value * 0.01f, "Beastmasters of the Hearth (3pc)", null, owner),
                    StatModifier.Increased(CharacterStats.ToolStaminaEfficiency, ModConfig.Set_Beastmasters_3pc_ToolEfficiency.Value * 0.01f, "Beastmasters of the Hearth (3pc)", null, owner)
                },
                fourPieceBonusGetter: () => $"+{ModConfig.Set_Beastmasters_4pc_MountEfficiency.Value:0}% Mount Stamina Efficiency and +{ModConfig.Set_Beastmasters_4pc_MountSpeed.Value:0}% Mount Speed",
                fourPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.RidingStaminaEfficiency, ModConfig.Set_Beastmasters_4pc_MountEfficiency.Value * 0.01f, "Beastmasters of the Hearth (4pc)", null, owner),
                    StatModifier.Increased(CharacterStats.RidingSpeed, ModConfig.Set_Beastmasters_4pc_MountSpeed.Value * 0.01f, "Beastmasters of the Hearth (4pc)", null, owner)
                }
            ));

            Register(new TrophySet(
                SetId.WeaversOfEitr,
                "Weavers of Eitr",
                new[] { TrophyId.Cultist, TrophyId.Gjall, TrophyId.FallenValkyrie, TrophyId.JotunnWitch },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_WeaversOfEitr_2pc_EitrRegen.Value:0}% Eitr regeneration & +{ModConfig.Set_WeaversOfEitr_2pc_SpellEfficiency.Value:0}% Spell Eitr Efficiency",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.EitrRegen, ModConfig.Set_WeaversOfEitr_2pc_EitrRegen.Value * 0.01f, "Weavers of Eitr (2pc)", null, owner),
                    StatModifier.Increased(CharacterStats.AttackEitrEfficiency, ModConfig.Set_WeaversOfEitr_2pc_SpellEfficiency.Value * 0.01f, "Weavers of Eitr (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_WeaversOfEitr_3pc_MaxEitr.Value:0} Max Eitr",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Flat(CharacterStats.MaxEitr, ModConfig.Set_WeaversOfEitr_3pc_MaxEitr.Value, "Weavers of Eitr (3pc)", null, owner)
                },
                fourPieceBonusGetter: () => $"+{ModConfig.Set_WeaversOfEitr_4pc_SpellEfficiency.Value:0}% Spell Eitr Efficiency",
                fourPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.AttackEitrEfficiency, ModConfig.Set_WeaversOfEitr_4pc_SpellEfficiency.Value * 0.01f, "Weavers of Eitr (4pc)", null, owner)
                }
            ));

            // 3-Piece Sets
            Register(new TrophySet(
                SetId.ChildrenOfTheForest,
                "Children of the Forest",
                new[] { TrophyId.Greydwarf, TrophyId.GreydwarfBrute, TrophyId.GreydwarfShaman },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_ChildrenOfForest_2pc_WoodYield.Value:0}% Wood yield from trees",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.WoodcuttingYield, ModConfig.Set_ChildrenOfForest_2pc_WoodYield.Value * 0.01f, "Children of the Forest (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_ChildrenOfForest_3pc_HealthRegen.Value:0}% Health regeneration within {ModConfig.Set_ChildrenOfForest_3pc_TreeRadius.Value:0}m of any tree",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.HealthRegen, ModConfig.Set_ChildrenOfForest_3pc_HealthRegen.Value * 0.01f, "Children of the Forest (3pc)",
                        c => IsNearTree(c.transform.position, ModConfig.Set_ChildrenOfForest_3pc_TreeRadius.Value), owner)
                }
            ));

            Register(new TrophySet(
                SetId.TheDraugrRevenants,
                "The Draugr Revenants",
                new[] { TrophyId.Draugr, TrophyId.DraugrElite, TrophyId.Vile },
                twoPieceBonusGetter: () => $"Landing a sneak attack grants +{ModConfig.Set_DraugrRevenants_2pc_AttackSpeed.Value:0}% Attack Speed and -{ModConfig.Set_DraugrRevenants_2pc_PhysicalReduction.Value:0}% Physical damage taken for {ModConfig.Set_DraugrRevenants_2pc_Duration.Value:0}s",
                threePieceBonusGetter: () => $"{Math.Max(0f, (1f - ModConfig.Set_DraugrRevenants_3pc_LastStandCooldownSeconds.Value / (ModConfig.Vile_CooldownSeconds.Value > 0.01f ? ModConfig.Vile_CooldownSeconds.Value : 600f)) * 100f):0}% Cooldown reduction on Last Stand (down to {(ModConfig.Set_DraugrRevenants_3pc_LastStandCooldownSeconds.Value / 60f):0.#}m) & restores full stamina"
                // Handled via RestedRitesStatAdapter pipeline hooks
            ));

            Register(new TrophySet(
                SetId.TheGelatinousHorde,
                "The Gelatinous Horde",
                new[] { TrophyId.Blob, TrophyId.FrostBlob, TrophyId.LavaBlob },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_GelatinousHorde_2pc_JumpHeight.Value:0}% Jump height & -{ModConfig.Set_GelatinousHorde_2pc_FallResistance.Value:0}% fall damage",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.JumpHeight, ModConfig.Set_GelatinousHorde_2pc_JumpHeight.Value * 0.01f, "The Gelatinous Horde (2pc)", null, owner),
                    StatModifier.Multiplier(CharacterStats.ResistanceFall, Math.Max(0f, 1f - ModConfig.Set_GelatinousHorde_2pc_FallResistance.Value * 0.01f), "The Gelatinous Horde (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"Slime Splash: Melee hits suffered emit slime chilling attackers ({ModConfig.Set_GelatinousHorde_3pc_ChillDuration.Value:0}s)"
                // Handled via DamagePipeline.OnHitTaken
            ));

            Register(new TrophySet(
                SetId.TheBloodbound,
                "The Bloodbound",
                new[] { TrophyId.Bat, TrophyId.Leech, TrophyId.CharredWarrior },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_Bloodbound_2pc_StaminaOnKill.Value:0} Stamina restored on kill",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Flat(CharacterStats.StaminaOnKill, ModConfig.Set_Bloodbound_2pc_StaminaOnKill.Value, "The Bloodbound (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"{ModConfig.Set_Bloodbound_3pc_DamageMultiplier.Value:0.#}x Damage on your next attack after killing an enemy"
                // Handled via DamagePipeline.OnKill empower
            ));

            Register(new TrophySet(
                SetId.TheHiveChitin,
                "The Hive Chitin",
                new[] { TrophyId.Seeker, TrophyId.SeekerSoldier, TrophyId.Tick },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_HiveChitin_2pc_BaseArmor.Value:0} Base Armor",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Flat(CharacterStats.BodyArmor, ModConfig.Set_HiveChitin_2pc_BaseArmor.Value, "The Hive Chitin (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"Carapace Counter: Reflect {ModConfig.Set_HiveChitin_3pc_ReflectPercent.Value:0}% damage when Carapace Ward triggers"
                // Handled via DamagePipeline.OnHitTaken
            ));

            Register(new TrophySet(
                SetId.UndergroundDelvers,
                "Underground Delvers",
                new[] { TrophyId.Dvergr, TrophyId.Mole, TrophyId.Barka },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_UndergroundDelvers_2pc_DurabilityEfficiency.Value:0}% Tool and Weapon Durability Efficiency",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.DurabilityEfficiency, ModConfig.Set_UndergroundDelvers_2pc_DurabilityEfficiency.Value * 0.01f, "Underground Delvers (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_UndergroundDelvers_3pc_MiningYield.Value:0}% Mining yield & +{ModConfig.Set_UndergroundDelvers_3pc_CryptArmor.Value:0} Armor in caves and crypts",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.MiningYield, ModConfig.Set_UndergroundDelvers_3pc_MiningYield.Value * 0.01f, "Underground Delvers (3pc)", null, owner),
                    StatModifier.Flat(CharacterStats.BodyArmor, ModConfig.Set_UndergroundDelvers_3pc_CryptArmor.Value, "Underground Delvers (3pc)", c => c is Player player && player.InInterior(), owner)
                }
            ));

            Register(new TrophySet(
                SetId.TidecallersOfTheAbyss,
                "Tidecallers of the Abyss",
                new[] { TrophyId.Serpent, TrophyId.BonemawSerpent, TrophyId.Seal },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_Tidecallers_2pc_SwimEfficiency.Value:0}% Swim Stamina Efficiency & +{ModConfig.Set_Tidecallers_2pc_WaterDamageReduction.Value:0}% damage reduction in water",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.SwimEfficiency, ModConfig.Set_Tidecallers_2pc_SwimEfficiency.Value * 0.01f, "Tidecallers of the Abyss (2pc)", null, owner),
                    StatModifier.Multiplier(CharacterStats.ResistancePhysical, Math.Max(0f, 1f - ModConfig.Set_Tidecallers_2pc_WaterDamageReduction.Value * 0.01f), "Tidecallers of the Abyss (2pc)", c => c.InWater(), owner),
                    StatModifier.Multiplier(CharacterStats.ResistanceElemental, Math.Max(0f, 1f - ModConfig.Set_Tidecallers_2pc_WaterDamageReduction.Value * 0.01f), "Tidecallers of the Abyss (2pc)", c => c.InWater(), owner)
                },
                threePieceBonusGetter: () => $"+{ModConfig.Set_Tidecallers_3pc_ShipSailSpeed.Value:0}% Ship sailing speed",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.ShipSailSpeed, ModConfig.Set_Tidecallers_3pc_ShipSailSpeed.Value * 0.01f, "Tidecallers of the Abyss (3pc)", null, owner)
                }
            ));

            Register(new TrophySet(
                SetId.WingsOfPrey,
                "Wings of Prey",
                new[] { TrophyId.Drake, TrophyId.Deathsquito, TrophyId.Volture },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_WingsOfPrey_2pc_PiercingDamage.Value:0}% Piercing damage & +{ModConfig.Set_WingsOfPrey_2pc_BlockEfficiency.Value:0}% Shield Block & Bow Draw Stamina Efficiency",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.DamagePiercing, ModConfig.Set_WingsOfPrey_2pc_PiercingDamage.Value * 0.01f, "Wings of Prey (2pc)", null, owner),
                    StatModifier.Increased(CharacterStats.BlockStaminaEfficiency, ModConfig.Set_WingsOfPrey_2pc_BlockEfficiency.Value * 0.01f, "Wings of Prey (2pc)", null, owner),
                    StatModifier.Increased(CharacterStats.BowDrawStaminaEfficiency, ModConfig.Set_WingsOfPrey_2pc_BowDrawEfficiency.Value * 0.01f, "Wings of Prey (2pc)", null, owner)
                },
                threePieceBonusGetter: () => $"Dive Bomb: Attacks from mid-air or elevation deal +{ModConfig.Set_WingsOfPrey_3pc_AirborneDamage.Value:0}% damage",
                threePieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.DamageWhileAirborne, ModConfig.Set_WingsOfPrey_3pc_AirborneDamage.Value * 0.01f, "Wings of Prey (3pc)", null, owner)
                }
            ));

            // 2-Piece Sets
            Register(new TrophySet(
                SetId.TheGoblinChieftains,
                "The Goblin Chieftains",
                new[] { TrophyId.FulingBerserker, TrophyId.FulingShaman },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_GoblinChieftains_2pc_StaminaOnStagger.Value:0} Stamina restored upon staggering an enemy",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Flat(CharacterStats.StaminaOnCauseStagger, ModConfig.Set_GoblinChieftains_2pc_StaminaOnStagger.Value, "The Goblin Chieftains (2pc)", null, owner)
                }
            ));

            Register(new TrophySet(
                SetId.TheFenrisKin,
                "The Fenris Kin",
                new[] { TrophyId.Fenring, TrophyId.Ulv },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_FenrisKin_2pc_ComboFinisherDamage.Value:0}% Damage on the 3rd hit of weapon combo chains",
                twoPieceModifiers: (p, owner) => new[] {
                    StatModifier.Increased(CharacterStats.DamageComboFinisher, ModConfig.Set_FenrisKin_2pc_ComboFinisherDamage.Value * 0.01f, "The Fenris Kin (2pc)", null, owner)
                }
            ));

            Register(new TrophySet(
                SetId.TheCharredDuo,
                "The Charred Duo",
                new[] { TrophyId.CharredMarksman, TrophyId.CharredWarlock },
                twoPieceBonusGetter: () => $"+{ModConfig.Set_CharredDuo_2pc_ElementalArrowDamage.Value:0}% Damage dealt with elemental arrows"
                // Handled via Phase 1 pipeline handler
            ));
        }

        private static void Register(TrophySet set)
        {
            SetsById[set.Id] = set;
            foreach (var trophy in set.Members)
            {
                SetByTrophy[trophy] = set;
            }
        }

        public static IEnumerable<TrophySet> GetAllSets() => SetsById.Values;

        public static bool TryGetSet(SetId id, out TrophySet set)
        {
            return SetsById.TryGetValue(id, out set!);
        }

        public static bool TryGetSetForTrophy(TrophyId trophy, out TrophySet set)
        {
            return SetByTrophy.TryGetValue(trophy, out set!);
        }
    }
}
