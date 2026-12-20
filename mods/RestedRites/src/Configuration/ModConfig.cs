using System.Collections.Generic;
using BepInEx.Configuration;
using VikingLib.Configuration;

namespace RestedRites.Configuration
{
    public enum ProgressionModel
    {
        Reservoir,
        Uniform,
        LinearFormula,
        Custom
    }

    public static class ModConfig
    {
        public const string DefaultReservoirTable =
@"1: 100.0, 0.0, 0.0, 0.0
2: 100.0, 7.5, 0.0, 0.0
3: 100.0, 15.0, 0.0, 0.0
4: 100.0, 22.5, 0.0, 0.0
5: 100.0, 30.0, 0.0, 0.0
6: 100.0, 37.5, 0.0, 0.0
7: 100.0, 45.0, 0.0, 0.0
8: 100.0, 50.0, 2.5, 0.0
9: 100.0, 50.0, 10.0, 0.0
10: 100.0, 50.0, 17.5, 0.0
11: 100.0, 50.0, 25.0, 0.0
12: 100.0, 50.0, 32.5, 0.0
13: 100.0, 52.5, 37.5, 0.0
14: 100.0, 55.0, 42.5, 0.0
15: 100.0, 55.0, 42.5, 7.5
16: 100.0, 55.0, 42.5, 15.0
17: 100.0, 55.0, 42.5, 22.5
18: 100.0, 55.0, 42.5, 30.0
19: 100.0, 57.5, 45.0, 32.5
20: 100.0, 60.0, 47.5, 35.0
21: 100.0, 62.5, 50.0, 37.5
22: 100.0, 65.0, 52.5, 40.0
23: 100.0, 67.5, 55.0, 42.5
24: 100.0, 70.0, 57.5, 45.0";

        public const string DefaultUniformTable =
@"1: 100.0, 0.0, 0.0, 0.0
2: 53.8, 53.8, 0.0, 0.0
3: 57.5, 57.5, 0.0, 0.0
4: 61.3, 61.3, 0.0, 0.0
5: 65.0, 65.0, 0.0, 0.0
6: 68.8, 68.8, 0.0, 0.0
7: 72.5, 72.5, 0.0, 0.0
8: 50.8, 50.8, 50.8, 0.0
9: 53.3, 53.3, 53.3, 0.0
10: 55.8, 55.8, 55.8, 0.0
11: 58.3, 58.3, 58.3, 0.0
12: 60.8, 60.8, 60.8, 0.0
13: 63.3, 63.3, 63.3, 0.0
14: 65.8, 65.8, 65.8, 0.0
15: 51.3, 51.3, 51.3, 51.3
16: 53.1, 53.1, 53.1, 53.1
17: 55.0, 55.0, 55.0, 55.0
18: 56.9, 56.9, 56.9, 56.9
19: 58.8, 58.8, 58.8, 58.8
20: 60.6, 60.6, 60.6, 60.6
21: 62.5, 62.5, 62.5, 62.5
22: 64.4, 64.4, 64.4, 64.4
23: 66.3, 66.3, 66.3, 66.3
24: 68.1, 68.1, 68.1, 68.1";

        public static readonly string[] DefaultReservoirRows = new string[]
        {
            "100.0, 0.0, 0.0, 0.0",   // Comfort 1
            "100.0, 7.5, 0.0, 0.0",   // Comfort 2
            "100.0, 15.0, 0.0, 0.0",  // Comfort 3
            "100.0, 22.5, 0.0, 0.0",  // Comfort 4
            "100.0, 30.0, 0.0, 0.0",  // Comfort 5
            "100.0, 37.5, 0.0, 0.0",  // Comfort 6
            "100.0, 45.0, 0.0, 0.0",  // Comfort 7
            "100.0, 50.0, 2.5, 0.0",  // Comfort 8
            "100.0, 50.0, 10.0, 0.0", // Comfort 9
            "100.0, 50.0, 17.5, 0.0", // Comfort 10
            "100.0, 50.0, 25.0, 0.0", // Comfort 11
            "100.0, 50.0, 32.5, 0.0", // Comfort 12
            "100.0, 52.5, 37.5, 0.0", // Comfort 13
            "100.0, 55.0, 42.5, 0.0", // Comfort 14
            "100.0, 55.0, 42.5, 7.5",  // Comfort 15
            "100.0, 55.0, 42.5, 15.0", // Comfort 16
            "100.0, 55.0, 42.5, 22.5", // Comfort 17
            "100.0, 55.0, 42.5, 30.0", // Comfort 18
            "100.0, 57.5, 45.0, 32.5", // Comfort 19
            "100.0, 60.0, 47.5, 35.0", // Comfort 20
            "100.0, 62.5, 50.0, 37.5", // Comfort 21
            "100.0, 65.0, 52.5, 40.0", // Comfort 22
            "100.0, 67.5, 55.0, 42.5", // Comfort 23
            "100.0, 70.0, 57.5, 45.0"  // Comfort 24
        };

        // Section 1 - General
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> EarlyGameItemStands { get; private set; } = null!;
        public static ConfigEntry<bool> LogRestingTransitions { get; private set; } = null!;

        // Section 2 - Rested Duration
        public static ConfigEntry<bool> EnableCustomDuration { get; private set; } = null!;
        public static ConfigEntry<float> BaseDurationMinutes { get; private set; } = null!;
        public static ConfigEntry<float> DurationPerComfortSeconds { get; private set; } = null!;

        // Section 3 - Power & Progression
        public static ConfigEntry<ProgressionModel> ProgressionType { get; private set; } = null!;
        public static ConfigEntry<float> CommonScalingFactor { get; private set; } = null!;
        public static ConfigEntry<int> Checkpoint1 { get; private set; } = null!;
        public static ConfigEntry<int> Checkpoint2 { get; private set; } = null!;
        public static ConfigEntry<int> Checkpoint3 { get; private set; } = null!;
        public static ConfigEntry<int> Checkpoint4 { get; private set; } = null!;
        public static ConfigEntry<float> PowerIncrement { get; private set; } = null!;

        // Section 3.1 - Custom Progression Table
        public static ConfigEntry<string>[] CustomComfortRows { get; private set; } = new ConfigEntry<string>[25];

        // Section 4 - Baseline Rested
        public static ConfigEntry<bool> EnableBaselineRestedBuff { get; private set; } = null!;
        public static ConfigEntry<float> BaselineHealthRegen { get; private set; } = null!;
        public static ConfigEntry<float> BaselineStaminaRegen { get; private set; } = null!;
        public static ConfigEntry<float> BaselineEitrRegen { get; private set; } = null!;
        public static ConfigEntry<float> BaselineSkillXP { get; private set; } = null!;

        // Section 5 - Trophy Rites (Meadows)
        public static ConfigEntry<float> Boar_FoodDuration { get; private set; } = null!;
        public static ConfigEntry<float> Deer_StaminaRegen { get; private set; } = null!;
        public static ConfigEntry<float> Neck_DoubleGather { get; private set; } = null!;

        // Section 6 - Trophy Rites (Black Forest)
        public static ConfigEntry<float> Greydwarf_ChopDamage { get; private set; } = null!;
        public static ConfigEntry<float> GreydwarfBrute_BluntDamage { get; private set; } = null!;
        public static ConfigEntry<float> GreydwarfShaman_HealthRegen { get; private set; } = null!;
        public static ConfigEntry<float> Skeleton_RangedDamage { get; private set; } = null!;
        public static ConfigEntry<float> RancidRemains_PoisonDamage { get; private set; } = null!;
        public static ConfigEntry<float> Troll_MeleeReach { get; private set; } = null!;
        public static ConfigEntry<float> Ghost_PhysicalResistance { get; private set; } = null!;

        // Section 7 - Trophy Rites (Swamp)
        public static ConfigEntry<float> Abomination_DurationBonusPercent { get; private set; } = null!;
        public static ConfigEntry<float> Blob_MaxHealth { get; private set; } = null!;
        public static ConfigEntry<float> Draugr_SneakDamage { get; private set; } = null!;
        public static ConfigEntry<float> DraugrElite_SlashingDamage { get; private set; } = null!;
        public static ConfigEntry<float> Leech_HealthOnKill { get; private set; } = null!;
        public static ConfigEntry<float> Surtling_FireResistance { get; private set; } = null!;
        public static ConfigEntry<float> Wraith_FallDamageReduction { get; private set; } = null!;
        public static ConfigEntry<float> Wraith_JumpHeight { get; private set; } = null!;

        // Section 8 - Trophy Rites (Mountains)
        public static ConfigEntry<float> Bat_DamageAtNight { get; private set; } = null!;
        public static ConfigEntry<float> Cultist_EitrRegen { get; private set; } = null!;
        public static ConfigEntry<float> Drake_FrostResistance { get; private set; } = null!;
        public static ConfigEntry<float> Fenring_MoveSpeed { get; private set; } = null!;
        public static ConfigEntry<float> Fenring_Duration { get; private set; } = null!;
        public static ConfigEntry<float> StoneGolem_PickaxeDamage { get; private set; } = null!;
        public static ConfigEntry<float> Ulv_AttackSpeed { get; private set; } = null!;
        public static ConfigEntry<float> Wolf_MoveSpeed { get; private set; } = null!;

        // Section 9 - Trophy Rites (Plains)
        public static ConfigEntry<float> Deathsquito_PiercingDamage { get; private set; } = null!;
        public static ConfigEntry<float> Fuling_DamageVsStaggered { get; private set; } = null!;
        public static ConfigEntry<float> FulingBerserker_StaggerDamage { get; private set; } = null!;
        public static ConfigEntry<float> FulingShaman_MaxStamina { get; private set; } = null!;
        public static ConfigEntry<float> Growth_TarProcChanceHeavy { get; private set; } = null!;
        public static ConfigEntry<float> Growth_TarProcChanceLight { get; private set; } = null!;
        public static ConfigEntry<float> Growth_TarDuration { get; private set; } = null!;
        public static ConfigEntry<float> Lox_ToolStaminaEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Vile_HealPercent { get; private set; } = null!;
        public static ConfigEntry<float> Vile_CooldownSeconds { get; private set; } = null!;

        // Section 10 - Trophy Rites (Ocean)
        public static ConfigEntry<float> Serpent_SwimSpeed { get; private set; } = null!;

        // Section 11 - Trophy Rites (Mistlands)
        public static ConfigEntry<float> Hare_JumpStaminaEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Gjall_ElementalMagicDamage { get; private set; } = null!;
        public static ConfigEntry<float> Seeker_CriticalStrikeChance { get; private set; } = null!;
        public static ConfigEntry<float> SeekerSoldier_CooldownSeconds { get; private set; } = null!;
        public static ConfigEntry<float> SeekerSoldier_DamageMitigation { get; private set; } = null!;
        public static ConfigEntry<float> Tick_BloodMagicHealthEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Dvergr_SkillXP { get; private set; } = null!;

        // Section 12 - Trophy Rites (Ashlands)
        public static ConfigEntry<float> Asksvin_MountSpeedAndEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> BonemawSerpent_ShipSailSpeed { get; private set; } = null!;
        public static ConfigEntry<float> FallenValkyrie_MaxEitr { get; private set; } = null!;
        public static ConfigEntry<float> CharredMarksman_DrawAndReloadSpeed { get; private set; } = null!;
        public static ConfigEntry<float> Morgen_ExecuteDamage { get; private set; } = null!;
        public static ConfigEntry<float> Volture_BlockStaminaEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> CharredWarlock_ElementalResistance { get; private set; } = null!;
        public static ConfigEntry<float> CharredWarrior_TwoHandedDamage { get; private set; } = null!;

        // Section 13 - Trophy Rites (Deep North)
        public static ConfigEntry<float> Bear_BerserkDamage { get; private set; } = null!;
        public static ConfigEntry<float> Seal_SwimStaminaEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Moose_CartCargoEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Mole_MiningYield { get; private set; } = null!;
        public static ConfigEntry<float> Barka_BaseArmor { get; private set; } = null!;
        public static ConfigEntry<float> FrostBlob_ChillProcChanceHeavy { get; private set; } = null!;
        public static ConfigEntry<float> FrostBlob_ChillProcChanceLight { get; private set; } = null!;
        public static ConfigEntry<float> FrostBlob_ChillDuration { get; private set; } = null!;
        public static ConfigEntry<float> LavaBlob_CookingYield { get; private set; } = null!;
        public static ConfigEntry<float> JotunnWarrior_KnockbackDealt { get; private set; } = null!;
        public static ConfigEntry<float> JotunnWitch_EitrSpellEfficiency { get; private set; } = null!;

        // Section 14 - Trophy Rites (Hildir)
        public static ConfigEntry<float> Brenna_FireballDamagePercent { get; private set; } = null!;
        public static ConfigEntry<float> Brenna_BlastRadius { get; private set; } = null!;
        public static ConfigEntry<float> Geirrhafa_DodgeStaminaEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Zil_DamageReduction { get; private set; } = null!;
        public static ConfigEntry<float> Steil_StaggerPoise { get; private set; } = null!;

        // Section 15 - Set Bonuses (4-Piece)
        public static ConfigEntry<float> Set_Pioneers_2pc_SprintEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_Pioneers_2pc_WeightThreshold { get; private set; } = null!;
        public static ConfigEntry<float> Set_Pioneers_3pc_ForagingYield { get; private set; } = null!;
        public static ConfigEntry<float> Set_Pioneers_4pc_MoveSpeed { get; private set; } = null!;

        public static ConfigEntry<float> Set_RestlessBarrow_2pc_PierceResistance { get; private set; } = null!;
        public static ConfigEntry<float> Set_RestlessBarrow_3pc_SneakMultiplier { get; private set; } = null!;
        public static ConfigEntry<float> Set_RestlessBarrow_4pc_CrouchSpeed { get; private set; } = null!;
        public static ConfigEntry<float> Set_RestlessBarrow_4pc_SneakEfficiency { get; private set; } = null!;

        public static ConfigEntry<float> Set_Earthshakers_2pc_PickaxeDamage { get; private set; } = null!;
        public static ConfigEntry<float> Set_Earthshakers_3pc_Knockback { get; private set; } = null!;
        public static ConfigEntry<float> Set_Earthshakers_3pc_StaggerDamage { get; private set; } = null!;
        public static ConfigEntry<float> Set_Earthshakers_4pc_CleaveEfficiency { get; private set; } = null!;

        public static ConfigEntry<float> Set_PlainsTribe_2pc_DamageVsAfflicted { get; private set; } = null!;
        public static ConfigEntry<float> Set_PlainsTribe_3pc_MaxStamina { get; private set; } = null!;
        public static ConfigEntry<float> Set_PlainsTribe_3pc_DodgeEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_PlainsTribe_4pc_FireDamagePercent { get; private set; } = null!;

        public static ConfigEntry<float> Set_Beastmasters_2pc_StillStaminaRegen { get; private set; } = null!;
        public static ConfigEntry<float> Set_Beastmasters_3pc_CartEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_Beastmasters_3pc_ToolEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_Beastmasters_4pc_MountEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_Beastmasters_4pc_MountSpeed { get; private set; } = null!;

        public static ConfigEntry<float> Set_WeaversOfEitr_2pc_EitrRegen { get; private set; } = null!;
        public static ConfigEntry<float> Set_WeaversOfEitr_2pc_SpellEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_WeaversOfEitr_3pc_MaxEitr { get; private set; } = null!;
        public static ConfigEntry<float> Set_WeaversOfEitr_4pc_SpellEfficiency { get; private set; } = null!;

        // Section 16 - Set Bonuses (3-Piece)
        public static ConfigEntry<float> Set_ChildrenOfForest_2pc_WoodYield { get; private set; } = null!;
        public static ConfigEntry<float> Set_ChildrenOfForest_3pc_HealthRegen { get; private set; } = null!;
        public static ConfigEntry<float> Set_ChildrenOfForest_3pc_TreeRadius { get; private set; } = null!;

        public static ConfigEntry<float> Set_DraugrRevenants_2pc_AttackSpeed { get; private set; } = null!;
        public static ConfigEntry<float> Set_DraugrRevenants_2pc_PhysicalReduction { get; private set; } = null!;
        public static ConfigEntry<float> Set_DraugrRevenants_2pc_Duration { get; private set; } = null!;
        public static ConfigEntry<float> Set_DraugrRevenants_3pc_LastStandCooldownSeconds { get; private set; } = null!;

        public static ConfigEntry<float> Set_GelatinousHorde_2pc_JumpHeight { get; private set; } = null!;
        public static ConfigEntry<float> Set_GelatinousHorde_2pc_FallResistance { get; private set; } = null!;
        public static ConfigEntry<float> Set_GelatinousHorde_3pc_ChillDuration { get; private set; } = null!;

        public static ConfigEntry<float> Set_Bloodbound_2pc_StaminaOnKill { get; private set; } = null!;
        public static ConfigEntry<float> Set_Bloodbound_3pc_DamageMultiplier { get; private set; } = null!;

        public static ConfigEntry<float> Set_HiveChitin_2pc_BaseArmor { get; private set; } = null!;
        public static ConfigEntry<float> Set_HiveChitin_3pc_ReflectPercent { get; private set; } = null!;

        public static ConfigEntry<float> Set_UndergroundDelvers_2pc_DurabilityEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_UndergroundDelvers_3pc_MiningYield { get; private set; } = null!;
        public static ConfigEntry<float> Set_UndergroundDelvers_3pc_CryptArmor { get; private set; } = null!;

        public static ConfigEntry<float> Set_Tidecallers_2pc_SwimEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_Tidecallers_2pc_WaterDamageReduction { get; private set; } = null!;
        public static ConfigEntry<float> Set_Tidecallers_3pc_ShipSailSpeed { get; private set; } = null!;

        public static ConfigEntry<float> Set_WingsOfPrey_2pc_PiercingDamage { get; private set; } = null!;
        public static ConfigEntry<float> Set_WingsOfPrey_2pc_BlockEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_WingsOfPrey_2pc_BowDrawEfficiency { get; private set; } = null!;
        public static ConfigEntry<float> Set_WingsOfPrey_3pc_AirborneDamage { get; private set; } = null!;

        // Section 17 - Set Bonuses (2-Piece)
        public static ConfigEntry<float> Set_GoblinChieftains_2pc_StaminaOnStagger { get; private set; } = null!;
        public static ConfigEntry<float> Set_FenrisKin_2pc_ComboFinisherDamage { get; private set; } = null!;
        public static ConfigEntry<float> Set_CharredDuo_2pc_ElementalArrowDamage { get; private set; } = null!;

        // Section 18 - UI & Feedback
        public static ConfigEntry<bool> DisplayModifiedTooltips { get; private set; } = null!;
        public static ConfigEntry<bool> EnableSensoryFeedback { get; private set; } = null!;
        public static ConfigEntry<bool> EnableCombatFloatingText { get; private set; } = null!;

        // Section 19 - Debug
        public static ConfigEntry<bool> DebugCombatLogging { get; private set; } = null!;

        private static Dictionary<ConfigDefinition, string>? s_orphanedEntries;
        private static bool s_migratedAny;

        public static void Init(ConfigFile config)
        {
            s_orphanedEntries = ConfigHelper.GetOrphanedEntries(config);
            s_migratedAny = false;

            // Section 01 - General
            ModEnabled = Bind(
                config,
                "01 - General",
                "Enabled",
                true,
                "Master switch to enable or disable all features of RestedRites.",
                order: 100,
                isAdminOnly: true
            );

            EarlyGameItemStands = Bind(
                config,
                "01 - General",
                "EarlyGameItemStands",
                true,
                "Lowers the recipe of item stands (both vertical and horizontal) from Fine Wood and Bronze Nails to 4 Wood and 1 Leather Scraps, enabling trophy mounting and rite attunement in the Meadows.",
                order: 90,
                isAdminOnly: true
            );

            LogRestingTransitions = Bind(
                config,
                "01 - General",
                "LogRestingTransitions",
                true,
                "Logs detailed diagnostic reasons whenever the player loses the Resting status effect inside or outside a base.",
                order: 80,
                isAdminOnly: true
            );

            // Section 2 - Rested Duration
            EnableCustomDuration = Bind(
                config,
                "02 - Rested Duration",
                "EnableCustomDuration",
                true,
                "Master toggle ('vanilla killswitch') for custom Rested duration. When disabled (false), duration reverts to vanilla formula (8 min base + 1 min per comfort level above 1).",
                order: 100,
                isAdminOnly: true
            );

            BaseDurationMinutes = Bind(
                config,
                "02 - Rested Duration",
                "BaseDurationMinutes",
                10.0f,
                "Base Rested duration in minutes at Comfort 1 under the custom linear formula (default: 10.0 minutes).",
                order: 90,
                isAdminOnly: true
            );

            DurationPerComfortSeconds = Bind(
                config,
                "02 - Rested Duration",
                "DurationPerComfortSeconds",
                20.0f,
                "Extra Rested duration added per comfort level above Comfort 1 (default: 20.0 seconds).",
                order: 80,
                isAdminOnly: true
            );

            // Section 3 - Power & Progression
            ProgressionType = Bind(
                config,
                "03 - Power & Progression",
                "ProgressionType",
                ProgressionModel.Reservoir,
                "Selects the power progression model across Comfort 1-24.\nReservoir: Primary anchor starts at 100%, cascading surplus into supporting slots (never weakens the main trophy).\nUniform: Equal distribution across active slots, redistributing at Comfort 2, 8, 15.\nLinearFormula: Formulaic scaling using Checkpoint1-4 and PowerIncrement below.\nCustom: Uses individual per-comfort entries in section [03.1 - Custom Progression Table].",
                order: 110,
                isAdminOnly: true
            );

            Checkpoint1 = Bind(
                config,
                "03 - Power & Progression",
                "Checkpoint1",
                1,
                "First comfort checkpoint to unlock Slot 1 (used by LinearFormula model).",
                order: 100,
                isAdminOnly: true
            );

            Checkpoint2 = Bind(
                config,
                "03 - Power & Progression",
                "Checkpoint2",
                5,
                "Second comfort checkpoint to unlock Slot 2 (used by LinearFormula model).",
                order: 90,
                isAdminOnly: true
            );

            Checkpoint3 = Bind(
                config,
                "03 - Power & Progression",
                "Checkpoint3",
                10,
                "Third comfort checkpoint to unlock Slot 3 (used by LinearFormula model).",
                order: 80,
                isAdminOnly: true
            );

            Checkpoint4 = Bind(
                config,
                "03 - Power & Progression",
                "Checkpoint4",
                15,
                "Fourth comfort checkpoint to unlock Slot 4 (used by LinearFormula model).",
                order: 70,
                isAdminOnly: true
            );

            PowerIncrement = Bind(
                config,
                "03 - Power & Progression",
                "PowerIncrement",
                0.075f,
                "Power increment added to the total power budget per comfort level above 1 (default: 0.075 = +7.5% per level, used by LinearFormula model).",
                order: 60,
                isAdminOnly: true
            );

            CommonScalingFactor = Bind(
                config,
                "03 - Power & Progression",
                "CommonScalingFactor",
                1.0f,
                "Global scaling factor that multiplies the potency of all attuned trophy rites (default: 1.0).",
                order: 50,
                isAdminOnly: true
            );

            // Section 3.1 - Custom Progression Table
            for (int c = 1; c <= 24; c++)
            {
                CustomComfortRows[c] = Bind(
                    config,
                    "03.1 - Custom Progression Table",
                    $"Comfort_{c:D2}",
                    DefaultReservoirRows[c - 1],
                    $"Slot 1, 2, 3, 4 power percentages at Comfort {c} (format: 'Slot1, Slot2, Slot3, Slot4'). Active when ProgressionType is set to Custom.",
                    order: 250 - c * 10,
                    isAdminOnly: true
                );
            }

            // Section 4 - Baseline Rested
            EnableBaselineRestedBuff = Bind(
                config,
                "04 - Baseline Rested",
                "EnableBaselineRestedBuff",
                false,
                "Enables baseline vanilla Rested buff regeneration and skill multipliers. When disabled (default: false), baseline Rested multipliers are power-neutral (1.0x regen, 0% bonus XP), leaving all stat boosts to attuned trophy rites.",
                order: 100,
                isAdminOnly: true
            );

            BaselineHealthRegen = Bind(
                config,
                "04 - Baseline Rested",
                "BaselineHealthRegen",
                1.5f,
                "Baseline health regen multiplier when Rested (Vanilla default is 1.5 = +50% health regen).",
                order: 90,
                isAdminOnly: true
            );

            BaselineStaminaRegen = Bind(
                config,
                "04 - Baseline Rested",
                "BaselineStaminaRegen",
                2.0f,
                "Baseline stamina regen multiplier when Rested (Vanilla default is 2.0 = +100% stamina regen).",
                order: 80,
                isAdminOnly: true
            );

            BaselineEitrRegen = Bind(
                config,
                "04 - Baseline Rested",
                "BaselineEitrRegen",
                2.0f,
                "Baseline eitr regen multiplier when Rested (Vanilla default is 2.0 = +100% eitr regen).",
                order: 70,
                isAdminOnly: true
            );

            BaselineSkillXP = Bind(
                config,
                "04 - Baseline Rested",
                "BaselineSkillXP",
                1.5f,
                "Baseline skill XP multiplier when Rested (Vanilla default is 1.5 = +50% increased skill XP).",
                order: 60,
                isAdminOnly: true
            );

            // Section 5 - Trophy Rites (Meadows)
            Boar_FoodDuration = Bind(
                config,
                "05 - Trophy Rites (Meadows)",
                "Boar_FoodDuration",
                50.0f,
                "Gluttonous Digestion (Boar): Food duration increase percentage at 100% power (default: +50%).",
                order: 30,
                isAdminOnly: true
            );

            Deer_StaminaRegen = Bind(
                config,
                "05 - Trophy Rites (Meadows)",
                "Deer_StaminaRegen",
                60.0f,
                "Stag's Stride (Deer): Stamina regeneration rate increase percentage at 100% power (default: +60%).",
                order: 20,
                isAdminOnly: true
            );

            Neck_DoubleGather = Bind(
                config,
                "05 - Trophy Rites (Meadows)",
                "Neck_DoubleGather",
                25.0f,
                "Forager's Eye (Neck): Double gather chance percentage at 100% power (default: 25%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 6 - Trophy Rites (Black Forest)
            Greydwarf_ChopDamage = Bind(
                config,
                "06 - Trophy Rites (Black Forest)",
                "Greydwarf_WoodChoppingDamage",
                40.0f,
                "Timberjack (Greydwarf): Wood chopping damage increase percentage at 100% power (default: +40%).",
                order: 70,
                isAdminOnly: true
            );

            GreydwarfBrute_BluntDamage = Bind(
                config,
                "06 - Trophy Rites (Black Forest)",
                "GreydwarfBrute_BluntDamage",
                30.0f,
                "Brute Force (Greydwarf Brute): Blunt damage dealt increase percentage at 100% power (default: +30%).",
                order: 60,
                isAdminOnly: true
            );

            GreydwarfShaman_HealthRegen = Bind(
                config,
                "06 - Trophy Rites (Black Forest)",
                "GreydwarfShaman_HealthRegen",
                50.0f,
                "Regrowth (Greydwarf Shaman): Health regeneration rate increase percentage at 100% power (default: +50%).",
                order: 50,
                isAdminOnly: true
            );

            Skeleton_RangedDamage = Bind(
                config,
                "06 - Trophy Rites (Black Forest)",
                "Skeleton_RangedDamage",
                30.0f,
                "Deadeye (Skeleton): Ranged damage dealt increase percentage at 100% power (default: +30%).",
                order: 40,
                isAdminOnly: true
            );

            RancidRemains_PoisonDamage = Bind(
                config,
                "06 - Trophy Rites (Black Forest)",
                "RancidRemains_PoisonDamage",
                40.0f,
                "Festering Touch (Rancid Remains): Percentage of physical hit dealt as poison DoT over 5s at 100% power (default: 40%).",
                order: 30,
                isAdminOnly: true
            );

            Troll_MeleeReach = Bind(
                config,
                "06 - Trophy Rites (Black Forest)",
                "Troll_MeleeReach",
                20.0f,
                "Giant's Reach (Troll): Melee weapon reach increase percentage at 100% power (default: +20%).",
                order: 20,
                isAdminOnly: true
            );

            Ghost_PhysicalResistance = Bind(
                config,
                "06 - Trophy Rites (Black Forest)",
                "Ghost_PhysicalResistance",
                25.0f,
                "Ethereal Form (Ghost): Physical damage taken reduction percentage at 100% power (default: -25%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 7 - Trophy Rites (Swamp)
            Abomination_DurationBonusPercent = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "Abomination_DurationBonusPercent",
                100.0f,
                "Ancient Slumber (Abomination): Rested duration bonus percentage at 100% power by slowing Rested decay (default: +100% = 2.0x duration / 0.5x decay rate).",
                order: 70,
                isAdminOnly: true
            );

            Blob_MaxHealth = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "Blob_MaxHealth",
                60.0f,
                "Gelatinous (Blob): Maximum health bonus at 100% power (default: +60 HP).",
                order: 60,
                isAdminOnly: true
            );

            Draugr_SneakDamage = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "Draugr_SneakAttackMultiplier",
                2.0f,
                "Ambush (Draugr): Sneak attack damage multiplier bonus at 100% power (default: +2.0x).",
                order: 50,
                isAdminOnly: true
            );

            DraugrElite_SlashingDamage = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "DraugrElite_SlashingDamage",
                30.0f,
                "Warrior's Edge (Draugr Elite): Slashing damage dealt increase percentage at 100% power (default: +30%).",
                order: 40,
                isAdminOnly: true
            );

            Leech_HealthOnKill = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "Leech_HealthOnKill",
                10.0f,
                "Sanguine Harvest (Leech): Flat health restored on enemy kill at 100% power (default: +6 HP).",
                order: 30,
                isAdminOnly: true
            );

            Surtling_FireResistance = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "Surtling_FireResistance",
                30.0f,
                "Fireward (Surtling): Fire damage taken reduction percentage at 100% power (default: -30%).",
                order: 20,
                isAdminOnly: true
            );

            Wraith_FallDamageReduction = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "Wraith_FallDamageReduction",
                90.0f,
                "Gliding Shroud (Wraith): Fall damage taken reduction percentage at 100% power (default: -90%).",
                order: 15,
                isAdminOnly: true
            );

            Wraith_JumpHeight = Bind(
                config,
                "07 - Trophy Rites (Swamp)",
                "Wraith_JumpHeight",
                50.0f,
                "Gliding Shroud (Wraith): Jump height increase percentage at 100% power (default: +50%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 8 - Trophy Rites (Mountains)
            Bat_DamageAtNight = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "Bat_DamageAtNight",
                35.0f,
                "Nocturnal Hunter (Bat): Damage dealt at night increase percentage at 100% power (default: +35%).",
                order: 70,
                isAdminOnly: true
            );

            Cultist_EitrRegen = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "Cultist_EitrRegen",
                70.0f,
                "Inner Flame (Cultist): Eitr regeneration rate increase percentage at 100% power (default: +70%).",
                order: 60,
                isAdminOnly: true
            );

            Drake_FrostResistance = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "Drake_FrostResistance",
                30.0f,
                "Frostveil (Drake): Frost damage taken reduction percentage at 100% power (default: -30%).",
                order: 50,
                isAdminOnly: true
            );

            Fenring_MoveSpeed = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "Fenring_MoveSpeedOnHit",
                35.0f,
                "Predator's Rush (Fenring): Movement speed increase percentage on hit for 4s at 100% power (default: +35%).",
                order: 40,
                isAdminOnly: true
            );

            Fenring_Duration = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "Fenring_Duration",
                4.0f,
                "Predator's Rush (Fenring): Duration in seconds of movement speed boost on hit (default: 4.0s).",
                order: 35,
                isAdminOnly: true
            );

            StoneGolem_PickaxeDamage = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "StoneGolem_PickaxeDamage",
                40.0f,
                "Crag Shatter (Stone Golem): Pickaxe damage to stone and ore deposits increase percentage at 100% power (default: +40%).",
                order: 30,
                isAdminOnly: true
            );

            Ulv_AttackSpeed = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "Ulv_MeleeAttackSpeed",
                15.0f,
                "Feral Haste (Ulv): Melee weapon attack swing speed increase percentage at 100% power (default: +15%).",
                order: 20,
                isAdminOnly: true
            );

            Wolf_MoveSpeed = Bind(
                config,
                "08 - Trophy Rites (Mountains)",
                "Wolf_MovementSpeed",
                20.0f,
                "Pack Pace (Wolf): Jogging and running movement speed increase percentage at 100% power (default: +20%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 9 - Trophy Rites (Plains)
            Deathsquito_PiercingDamage = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Deathsquito_PiercingDamage",
                30.0f,
                "Needle Sting (Deathsquito): Piercing damage dealt increase percentage at 100% power (default: +30%).",
                order: 70,
                isAdminOnly: true
            );

            Fuling_DamageVsStaggered = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Fuling_DamageVsStaggered",
                50.0f,
                "Opportunist (Fuling): Damage dealt against staggered targets increase percentage at 100% power (default: +50%).",
                order: 60,
                isAdminOnly: true
            );

            FulingBerserker_StaggerDamage = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "FulingBerserker_StaggerDamage",
                40.0f,
                "Unbridled Fury (Fuling Berserker): Stagger buildup force dealt increase percentage at 100% power (default: +40%).",
                order: 50,
                isAdminOnly: true
            );

            FulingShaman_MaxStamina = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "FulingShaman_MaxStamina",
                60.0f,
                "Totemic Endurance (Fuling Shaman): Maximum stamina bonus at 100% power (default: +60 Stamina).",
                order: 40,
                isAdminOnly: true
            );

            Growth_TarProcChanceHeavy = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Growth_TarProcChanceHeavy",
                75.0f,
                "Tar Coating (Growth): Tar proc chance percentage on heavy and ranged attacks at 100% power (default: 75%).",
                order: 35,
                isAdminOnly: true
            );

            Growth_TarProcChanceLight = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Growth_TarProcChanceLight",
                40.0f,
                "Tar Coating (Growth): Tar proc chance percentage on light attacks (default: 40%).",
                order: 30,
                isAdminOnly: true
            );

            Growth_TarDuration = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Growth_TarDuration",
                8.0f,
                "Tar Coating (Growth): Duration in seconds of the Tarred debuff applied on proc (default: 8.0 seconds).",
                order: 25,
                isAdminOnly: true
            );

            Lox_ToolStaminaEfficiency = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Lox_ToolStaminaEfficiency",
                100.0f,
                "Laborer's Mettle (Lox): Tool stamina efficiency increase percentage at 100% power (default: +100%).",
                order: 20,
                isAdminOnly: true
            );

            Vile_HealPercent = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Vile_HealPercent",
                35.0f,
                "Last Stand (Vile): Percentage of Max HP healed upon surviving a lethal blow at 100% power (default: 35%).",
                order: 15,
                isAdminOnly: true
            );

            Vile_CooldownSeconds = Bind(
                config,
                "09 - Trophy Rites (Plains)",
                "Vile_CooldownSeconds",
                600.0f,
                "Last Stand (Vile): Cooldown in seconds between lethal defiance triggers (default: 600.0s = 10 minutes).",
                order: 10,
                isAdminOnly: true
            );

            // Section 10 - Trophy Rites (Ocean)
            Serpent_SwimSpeed = Bind(
                config,
                "10 - Trophy Rites (Ocean)",
                "Serpent_SwimSpeed",
                100.0f,
                "Leviathan Glide (Serpent): Swim speed increase percentage at 100% power (default: +100%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 11 - Trophy Rites (Mistlands)
            Hare_JumpStaminaEfficiency = Bind(
                config,
                "11 - Trophy Rites (Mistlands)",
                "Hare_JumpStaminaEfficiency",
                100.0f,
                "Bunny's Hop (Hare): Jump stamina efficiency increase percentage at 100% power (default: +100%).",
                order: 60,
                isAdminOnly: true
            );

            Gjall_ElementalMagicDamage = Bind(
                config,
                "11 - Trophy Rites (Mistlands)",
                "Gjall_ElementalMagicDamage",
                30.0f,
                "Gjall's Inferno (Gjall): Elemental magic damage increase percentage at 100% power (default: +30%).",
                order: 50,
                isAdminOnly: true
            );

            Seeker_CriticalStrikeChance = Bind(
                config,
                "11 - Trophy Rites (Mistlands)",
                "Seeker_CriticalStrikeChance",
                25.0f,
                "Razor Precision (Seeker): Critical strike chance bonus percentage at 100% power (default: +25%).",
                order: 40,
                isAdminOnly: true
            );

            SeekerSoldier_CooldownSeconds = Bind(
                config,
                "11 - Trophy Rites (Mistlands)",
                "SeekerSoldier_CooldownSeconds",
                75.0f,
                "Carapace Ward (Seeker Soldier): Base cooldown in seconds between damage absorption procs at 100% power (default: 75.0s; scales with power: cd = base / power).",
                order: 35,
                isAdminOnly: true
            );

            SeekerSoldier_DamageMitigation = Bind(
                config,
                "11 - Trophy Rites (Mistlands)",
                "SeekerSoldier_DamageMitigation",
                80.0f,
                "Carapace Ward (Seeker Soldier): Percentage of incoming damage absorbed when ward triggers (default: 80%).",
                order: 30,
                isAdminOnly: true
            );

            Tick_BloodMagicHealthEfficiency = Bind(
                config,
                "11 - Trophy Rites (Mistlands)",
                "Tick_BloodMagicHealthEfficiency",
                50.0f,
                "Spare Vitality (Tick): Blood magic health cost reduction percentage at 100% power (default: +50%).",
                order: 20,
                isAdminOnly: true
            );

            Dvergr_SkillXP = Bind(
                config,
                "11 - Trophy Rites (Mistlands)",
                "Dvergr_SkillExperienceGain",
                50.0f,
                "Dvergr's Wisdom (Dvergr): Skill experience improvement percentage at 100% power (default: +50%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 12 - Trophy Rites (Ashlands)
            Asksvin_MountSpeedAndEfficiency = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "Asksvin_MountSpeedAndEfficiency",
                40.0f,
                "Cavalry Charge (Asksvin): Mount speed and riding stamina efficiency increase percentage at 100% power (default: +40%).",
                order: 80,
                isAdminOnly: true
            );

            BonemawSerpent_ShipSailSpeed = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "BonemawSerpent_ShipSailSpeed",
                45.0f,
                "Sea Drake's Wake (Bonemaw Serpent): Ship sailing speed increase percentage at 100% power (default: +45%).",
                order: 70,
                isAdminOnly: true
            );

            FallenValkyrie_MaxEitr = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "FallenValkyrie_MaxEitr",
                60.0f,
                "Valkyrie's Aether (Fallen Valkyrie): Maximum Eitr bonus at 100% power (default: +60 Eitr).",
                order: 60,
                isAdminOnly: true
            );

            CharredMarksman_DrawAndReloadSpeed = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "CharredMarksman_DrawAndReloadSpeed",
                45.0f,
                "Snapdraw (Charred Marksman): Bow draw speed and crossbow reload speed increase percentage at 100% power (default: +45%).",
                order: 50,
                isAdminOnly: true
            );

            Morgen_ExecuteDamage = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "Morgen_ExecuteDamage",
                50.0f,
                "Morgen's Cull (Morgen): Damage dealt against low health enemies (<35% HP) increase percentage at 100% power (default: +50%).",
                order: 40,
                isAdminOnly: true
            );

            Volture_BlockStaminaEfficiency = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "Volture_BlockStaminaEfficiency",
                75.0f,
                "Wingshield (Volture): Shield block stamina efficiency increase percentage at 100% power (default: +75%).",
                order: 30,
                isAdminOnly: true
            );

            CharredWarlock_ElementalResistance = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "CharredWarlock_ElementalResistance",
                20.0f,
                "Cinder Shield (Charred Warlock): Elemental damage taken reduction percentage at 100% power (default: -20%).",
                order: 20,
                isAdminOnly: true
            );

            CharredWarrior_TwoHandedDamage = Bind(
                config,
                "12 - Trophy Rites (Ashlands)",
                "CharredWarrior_TwoHandedDamage",
                25.0f,
                "Juggernaut (Charred Warrior): Two-handed weapon damage dealt increase percentage at 100% power (default: +25%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 13 - Trophy Rites (Deep North)
            Bear_BerserkDamage = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "Bear_BerserkDamage",
                50.0f,
                "Ursine Ferocity (Bear): Damage dealt while at low health (<35% HP) increase percentage at 100% power (default: +50%).",
                order: 90,
                isAdminOnly: true
            );

            Seal_SwimStaminaEfficiency = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "Seal_SwimStaminaEfficiency",
                100.0f,
                "Aquatic Endurance (Seal): Swim stamina efficiency increase percentage at 100% power (default: +100%).",
                order: 80,
                isAdminOnly: true
            );

            Moose_CartCargoEfficiency = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "Moose_CartCargoEfficiency",
                75.0f,
                "Draft Hauler (Moose): Cart cargo weight efficiency increase percentage at 100% power (default: +75%).",
                order: 70,
                isAdminOnly: true
            );

            Mole_MiningYield = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "Mole_MiningYield",
                30.0f,
                "Subterranean Greed (Mole): Mining yield and drop roll bonus percentage at 100% power (default: +30%).",
                order: 60,
                isAdminOnly: true
            );

            Barka_BaseArmor = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "Barka_BaseArmor",
                25.0f,
                "Frosted Hide (Barka): Flat base armor bonus at 100% power (default: +25 Armor).",
                order: 50,
                isAdminOnly: true
            );

            FrostBlob_ChillProcChanceHeavy = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "FrostBlob_ChillProcChanceHeavy",
                75.0f,
                "Numbing Touch (Frost Blob): Chill proc chance percentage on heavy and ranged attacks at 100% power (default: 75%).",
                order: 45,
                isAdminOnly: true
            );

            FrostBlob_ChillProcChanceLight = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "FrostBlob_ChillProcChanceLight",
                40.0f,
                "Numbing Touch (Frost Blob): Chill proc chance percentage on light attacks (default: 40%).",
                order: 40,
                isAdminOnly: true
            );

            FrostBlob_ChillDuration = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "FrostBlob_ChillDuration",
                8.0f,
                "Numbing Touch (Frost Blob): Duration in seconds of the Chill debuff applied on proc (default: 8.0 seconds).",
                order: 35,
                isAdminOnly: true
            );

            LavaBlob_CookingYield = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "LavaBlob_CookingYield",
                25.0f,
                "Furnace Core (Lava Blob): Extra cooking food yield chance percentage at 100% power (default: +25%).",
                order: 30,
                isAdminOnly: true
            );

            JotunnWarrior_KnockbackDealt = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "JotunnWarrior_KnockbackDealt",
                60.0f,
                "Titan's Swat (Jötunn Warrior): Knockback force dealt increase percentage at 100% power (default: +60%).",
                order: 20,
                isAdminOnly: true
            );

            JotunnWitch_EitrSpellEfficiency = Bind(
                config,
                "13 - Trophy Rites (Deep North)",
                "JotunnWitch_EitrSpellEfficiency",
                35.0f,
                "Rime Weaver (Jötunn Witch): Eitr spell cost efficiency increase percentage at 100% power (default: +35%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 14 - Trophy Rites (Hildir)
            Brenna_FireballDamagePercent = Bind(
                config,
                "14 - Trophy Rites (Hildir)",
                "Brenna_FireballDamagePercent",
                35.0f,
                "Brenna's Pyre (Brenna): Percentage of critical/sneak attack damage dealt as AoE Fire blast at 100% power (default: 35%).",
                order: 50,
                isAdminOnly: true
            );

            Brenna_BlastRadius = Bind(
                config,
                "14 - Trophy Rites (Hildir)",
                "Brenna_BlastRadius",
                4.0f,
                "Brenna's Pyre (Brenna): Radius in meters of the Fireball explosion triggered by critical/sneak attacks (default: 4.0m).",
                order: 45,
                isAdminOnly: true
            );

            Geirrhafa_DodgeStaminaEfficiency = Bind(
                config,
                "14 - Trophy Rites (Hildir)",
                "Geirrhafa_DodgeStaminaEfficiency",
                35.0f,
                "Mountain Prowler (Geirrhafa): Dodge stamina efficiency increase percentage at 100% power (default: +35%).",
                order: 40,
                isAdminOnly: true
            );

            Zil_DamageReduction = Bind(
                config,
                "14 - Trophy Rites (Hildir)",
                "Zil_DamageReduction",
                12.0f,
                "Shamanic Aegis (Zil): Physical and elemental damage reduction percentage at 100% power (default: -12%).",
                order: 30,
                isAdminOnly: true
            );

            Steil_StaggerPoise = Bind(
                config,
                "14 - Trophy Rites (Hildir)",
                "Steil_StaggerPoiseThreshold",
                75.0f,
                "Unstoppable Poise (Steil): Stagger poise threshold increase percentage at 100% power (default: +75%).",
                order: 20,
                isAdminOnly: true
            );

            // Section 15 - Set Bonuses (4-Piece)
            Set_Pioneers_2pc_SprintEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Pioneers_2pc_SprintEfficiency",
                15.0f,
                "Pioneers of the Wilds (2pc): Sprint stamina efficiency increase percentage while carry weight is below threshold (default: +15%).",
                order: 240,
                isAdminOnly: true
            );

            Set_Pioneers_2pc_WeightThreshold = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Pioneers_2pc_WeightThreshold",
                50.0f,
                "Pioneers of the Wilds (2pc): Carry weight percentage threshold to activate sprint efficiency bonus (default: 50%).",
                order: 235,
                isAdminOnly: true
            );

            Set_Pioneers_3pc_ForagingYield = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Pioneers_3pc_ForagingYield",
                5.0f,
                "Pioneers of the Wilds (3pc): Double gather and drop roll yield bonus percentage (default: +5%).",
                order: 230,
                isAdminOnly: true
            );

            Set_Pioneers_4pc_MoveSpeed = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Pioneers_4pc_MovementSpeed",
                25.0f,
                "Pioneers of the Wilds (4pc): Movement speed increase percentage (default: +25%).",
                order: 220,
                isAdminOnly: true
            );

            Set_RestlessBarrow_2pc_PierceResistance = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "RestlessBarrow_2pc_PierceResistance",
                35.0f,
                "The Restless Barrow (2pc): Piercing damage taken reduction percentage (default: -35%).",
                order: 210,
                isAdminOnly: true
            );

            Set_RestlessBarrow_3pc_SneakMultiplier = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "RestlessBarrow_3pc_SneakMultiplier",
                1.0f,
                "The Restless Barrow (3pc): Sneak attack damage multiplier bonus (default: +1.0x).",
                order: 200,
                isAdminOnly: true
            );

            Set_RestlessBarrow_4pc_CrouchSpeed = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "RestlessBarrow_4pc_CrouchSpeed",
                20.0f,
                "The Restless Barrow (4pc): Sneak crouching movement speed increase percentage (default: +20%).",
                order: 195,
                isAdminOnly: true
            );

            Set_RestlessBarrow_4pc_SneakEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "RestlessBarrow_4pc_SneakEfficiency",
                35.0f,
                "The Restless Barrow (4pc): Sneak stamina efficiency increase percentage (default: +35%).",
                order: 190,
                isAdminOnly: true
            );

            Set_Earthshakers_2pc_PickaxeDamage = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Earthshakers_2pc_PickaxeDamage",
                40.0f,
                "The Earthshakers (2pc): Pickaxe damage to rocks, ore deposits, and barriers increase percentage (default: +40%).",
                order: 180,
                isAdminOnly: true
            );

            Set_Earthshakers_3pc_Knockback = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Earthshakers_3pc_Knockback",
                25.0f,
                "The Earthshakers (3pc): Knockback force dealt increase percentage (default: +25%).",
                order: 175,
                isAdminOnly: true
            );

            Set_Earthshakers_3pc_StaggerDamage = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Earthshakers_3pc_StaggerPower",
                25.0f,
                "The Earthshakers (3pc): Stagger buildup power dealt increase percentage (default: +25%).",
                order: 170,
                isAdminOnly: true
            );

            Set_Earthshakers_4pc_CleaveEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Earthshakers_4pc_CleaveEfficiency",
                35.0f,
                "The Earthshakers (4pc): Multi-target cleave damage efficiency increase percentage (default: +35%).",
                order: 160,
                isAdminOnly: true
            );

            Set_PlainsTribe_2pc_DamageVsAfflicted = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "PlainsTribe_2pc_DamageVsAfflicted",
                25.0f,
                "The Plains Tribe (2pc): Damage dealt against tarred, slowed, or staggered enemies increase percentage (default: +25%).",
                order: 150,
                isAdminOnly: true
            );

            Set_PlainsTribe_3pc_MaxStamina = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "PlainsTribe_3pc_MaxStamina",
                25.0f,
                "The Plains Tribe (3pc): Flat maximum stamina bonus (default: +25 Stamina).",
                order: 145,
                isAdminOnly: true
            );

            Set_PlainsTribe_3pc_DodgeEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "PlainsTribe_3pc_DodgeEfficiency",
                20.0f,
                "The Plains Tribe (3pc): Dodge stamina efficiency increase percentage (default: +20%).",
                order: 140,
                isAdminOnly: true
            );

            Set_PlainsTribe_4pc_FireDamagePercent = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "PlainsTribe_4pc_FireDamagePercent",
                15.0f,
                "The Plains Tribe (4pc): Percentage of physical damage dealt converted/added as bonus Fire damage (default: 15%).",
                order: 130,
                isAdminOnly: true
            );

            Set_Beastmasters_2pc_StillStaminaRegen = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Beastmasters_2pc_StillStaminaRegen",
                75.0f,
                "Beastmasters of the Hearth (2pc): Stamina regeneration rate increase percentage while standing completely still (default: +75%).",
                order: 120,
                isAdminOnly: true
            );

            Set_Beastmasters_3pc_CartEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Beastmasters_3pc_CartEfficiency",
                75.0f,
                "Beastmasters of the Hearth (3pc): Cart cargo weight efficiency increase percentage (default: +75%).",
                order: 115,
                isAdminOnly: true
            );

            Set_Beastmasters_3pc_ToolEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Beastmasters_3pc_ToolEfficiency",
                25.0f,
                "Beastmasters of the Hearth (3pc): Tool stamina efficiency increase percentage (default: +25%).",
                order: 110,
                isAdminOnly: true
            );

            Set_Beastmasters_4pc_MountEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Beastmasters_4pc_MountStaminaEfficiency",
                50.0f,
                "Beastmasters of the Hearth (4pc): Riding/mount stamina efficiency increase percentage (default: +50%).",
                order: 105,
                isAdminOnly: true
            );

            Set_Beastmasters_4pc_MountSpeed = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "Beastmasters_4pc_MountSpeed",
                20.0f,
                "Beastmasters of the Hearth (4pc): Mount movement speed increase percentage (default: +20%).",
                order: 100,
                isAdminOnly: true
            );

            Set_WeaversOfEitr_2pc_EitrRegen = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "WeaversOfEitr_2pc_EitrRegen",
                15.0f,
                "Weavers of Eitr (2pc): Eitr regeneration rate increase percentage (default: +15%).",
                order: 90,
                isAdminOnly: true
            );

            Set_WeaversOfEitr_2pc_SpellEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "WeaversOfEitr_2pc_SpellEitrEfficiency",
                10.0f,
                "Weavers of Eitr (2pc): Spell Eitr efficiency increase percentage (default: +10%).",
                order: 85,
                isAdminOnly: true
            );

            Set_WeaversOfEitr_3pc_MaxEitr = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "WeaversOfEitr_3pc_MaxEitr",
                30.0f,
                "Weavers of Eitr (3pc): Flat maximum Eitr bonus (default: +30 Eitr).",
                order: 80,
                isAdminOnly: true
            );

            Set_WeaversOfEitr_4pc_SpellEfficiency = Bind(
                config,
                "15 - Set Bonuses (4-Piece)",
                "WeaversOfEitr_4pc_SpellEitrEfficiency",
                25.0f,
                "Weavers of Eitr (4pc): Spell Eitr efficiency increase percentage (default: +25%).",
                order: 70,
                isAdminOnly: true
            );

            // Section 16 - Set Bonuses (3-Piece)
            Set_ChildrenOfForest_2pc_WoodYield = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "ChildrenOfForest_2pc_WoodYield",
                20.0f,
                "Children of the Forest (2pc): Wood yield bonus percentage from trees (default: +20%).",
                order: 210,
                isAdminOnly: true
            );

            Set_ChildrenOfForest_3pc_HealthRegen = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "ChildrenOfForest_3pc_HealthRegen",
                20.0f,
                "Children of the Forest (3pc): Health regeneration rate increase percentage while near trees (default: +20%).",
                order: 205,
                isAdminOnly: true
            );

            Set_ChildrenOfForest_3pc_TreeRadius = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "ChildrenOfForest_3pc_TreeRadius",
                20.0f,
                "Children of the Forest (3pc): Distance radius in meters from trees required to activate health regeneration (default: 20.0m).",
                order: 200,
                isAdminOnly: true
            );

            Set_DraugrRevenants_2pc_AttackSpeed = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "DraugrRevenants_2pc_AttackSpeed",
                20.0f,
                "The Draugr Revenants (2pc): Attack speed increase percentage granted upon landing a sneak attack (default: +20%).",
                order: 195,
                isAdminOnly: true
            );

            Set_DraugrRevenants_2pc_PhysicalReduction = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "DraugrRevenants_2pc_PhysicalReduction",
                30.0f,
                "The Draugr Revenants (2pc): Physical damage taken reduction percentage granted upon landing a sneak attack (default: -30%).",
                order: 190,
                isAdminOnly: true
            );

            Set_DraugrRevenants_2pc_Duration = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "DraugrRevenants_2pc_Duration",
                10.0f,
                "The Draugr Revenants (2pc): Duration in seconds of the Revenant's Fury buff granted upon landing a sneak attack (default: 10.0s).",
                order: 185,
                isAdminOnly: true
            );

            Set_DraugrRevenants_3pc_LastStandCooldownSeconds = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "DraugrRevenants_3pc_LastStandCooldownSeconds",
                300.0f,
                "The Draugr Revenants (3pc): Cooldown in seconds for Last Stand when 3 pieces are equipped (default: 300.0s = 5 minutes).",
                order: 180,
                isAdminOnly: true
            );

            Set_GelatinousHorde_2pc_JumpHeight = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "GelatinousHorde_2pc_JumpHeight",
                25.0f,
                "The Gelatinous Horde (2pc): Jump height increase percentage (default: +25%).",
                order: 170,
                isAdminOnly: true
            );

            Set_GelatinousHorde_2pc_FallResistance = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "GelatinousHorde_2pc_FallDamageReduction",
                50.0f,
                "The Gelatinous Horde (2pc): Fall damage taken reduction percentage (default: -50%).",
                order: 165,
                isAdminOnly: true
            );

            Set_GelatinousHorde_3pc_ChillDuration = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "GelatinousHorde_3pc_ChillDuration",
                4.0f,
                "The Gelatinous Horde (3pc): Slime Splash chill debuff duration in seconds applied to melee attackers (default: 4.0 seconds).",
                order: 160,
                isAdminOnly: true
            );

            Set_Bloodbound_2pc_StaminaOnKill = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "Bloodbound_2pc_StaminaOnKill",
                20.0f,
                "The Bloodbound (2pc): Flat stamina restored upon killing an enemy (default: +20 Stamina).",
                order: 150,
                isAdminOnly: true
            );

            Set_Bloodbound_3pc_DamageMultiplier = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "Bloodbound_3pc_EmpoweredDamageMultiplier",
                2.0f,
                "The Bloodbound (3pc): Damage multiplier on your next attack after killing an enemy (default: 2.0x).",
                order: 140,
                isAdminOnly: true
            );

            Set_HiveChitin_2pc_BaseArmor = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "HiveChitin_2pc_BaseArmor",
                15.0f,
                "The Hive Chitin (2pc): Flat base armor bonus (default: +15 Armor).",
                order: 130,
                isAdminOnly: true
            );

            Set_HiveChitin_3pc_ReflectPercent = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "HiveChitin_3pc_ReflectPercent",
                50.0f,
                "The Hive Chitin (3pc): Percentage of raw damage reflected back to attacker when Carapace Ward triggers (default: 50%).",
                order: 120,
                isAdminOnly: true
            );

            Set_UndergroundDelvers_2pc_DurabilityEfficiency = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "UndergroundDelvers_2pc_DurabilityEfficiency",
                100.0f,
                "Underground Delvers (2pc): Tool and weapon durability loss efficiency increase percentage (default: +100%).",
                order: 110,
                isAdminOnly: true
            );

            Set_UndergroundDelvers_3pc_MiningYield = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "UndergroundDelvers_3pc_MiningYield",
                20.0f,
                "Underground Delvers (3pc): Mining yield bonus percentage from ore deposits (default: +20%).",
                order: 105,
                isAdminOnly: true
            );

            Set_UndergroundDelvers_3pc_CryptArmor = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "UndergroundDelvers_3pc_CryptArmor",
                10.0f,
                "Underground Delvers (3pc): Flat armor bonus while inside caves, crypts, and dungeons (default: +10 Armor).",
                order: 100,
                isAdminOnly: true
            );

            Set_Tidecallers_2pc_SwimEfficiency = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "Tidecallers_2pc_SwimEfficiency",
                50.0f,
                "Tidecallers of the Abyss (2pc): Swim stamina efficiency increase percentage (default: +50%).",
                order: 90,
                isAdminOnly: true
            );

            Set_Tidecallers_2pc_WaterDamageReduction = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "Tidecallers_2pc_WaterDamageReduction",
                30.0f,
                "Tidecallers of the Abyss (2pc): Damage taken reduction percentage while swimming in water (default: -30%).",
                order: 85,
                isAdminOnly: true
            );

            Set_Tidecallers_3pc_ShipSailSpeed = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "Tidecallers_3pc_ShipSailSpeed",
                15.0f,
                "Tidecallers of the Abyss (3pc): Ship sailing speed increase percentage (default: +15%).",
                order: 80,
                isAdminOnly: true
            );

            Set_WingsOfPrey_2pc_PiercingDamage = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "WingsOfPrey_2pc_PiercingDamage",
                15.0f,
                "Wings of Prey (2pc): Piercing damage dealt increase percentage (default: +15%).",
                order: 70,
                isAdminOnly: true
            );

            Set_WingsOfPrey_2pc_BlockEfficiency = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "WingsOfPrey_2pc_BlockEfficiency",
                20.0f,
                "Wings of Prey (2pc): Shield block stamina efficiency increase percentage (default: +20%).",
                order: 65,
                isAdminOnly: true
            );

            Set_WingsOfPrey_2pc_BowDrawEfficiency = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "WingsOfPrey_2pc_BowDrawEfficiency",
                20.0f,
                "Wings of Prey (2pc): Bow draw stamina efficiency increase percentage (default: +20%).",
                order: 60,
                isAdminOnly: true
            );

            Set_WingsOfPrey_3pc_AirborneDamage = Bind(
                config,
                "16 - Set Bonuses (3-Piece)",
                "WingsOfPrey_3pc_AirborneDamage",
                35.0f,
                "Wings of Prey (3pc): Damage dealt while airborne or jumping increase percentage (default: +35%).",
                order: 50,
                isAdminOnly: true
            );

            // Section 17 - Set Bonuses (2-Piece)
            Set_GoblinChieftains_2pc_StaminaOnStagger = Bind(
                config,
                "17 - Set Bonuses (2-Piece)",
                "GoblinChieftains_2pc_StaminaOnStagger",
                15.0f,
                "The Goblin Chieftains (2pc): Flat stamina restored upon staggering an enemy (default: +15 Stamina).",
                order: 30,
                isAdminOnly: true
            );

            Set_FenrisKin_2pc_ComboFinisherDamage = Bind(
                config,
                "17 - Set Bonuses (2-Piece)",
                "FenrisKin_2pc_ComboFinisherDamage",
                30.0f,
                "The Fenris Kin (2pc): Damage dealt on the 3rd hit of weapon combo chains increase percentage (default: +30%).",
                order: 20,
                isAdminOnly: true
            );

            Set_CharredDuo_2pc_ElementalArrowDamage = Bind(
                config,
                "17 - Set Bonuses (2-Piece)",
                "CharredDuo_2pc_ElementalArrowDamage",
                25.0f,
                "The Charred Duo (2pc): Damage dealt with elemental, poison, and spirit arrows increase percentage (default: +25%).",
                order: 10,
                isAdminOnly: true
            );

            // Section 18 - UI & Feedback
            DisplayModifiedTooltips = Bind(
                config,
                "18 - UI & Feedback",
                "DisplayModifiedTooltips",
                true,
                "Displays dynamically buffed values for damage, stamina, knockback, backstab, and stagger directly on weapon tooltips.",
                order: 100,
                isAdminOnly: false
            );

            EnableSensoryFeedback = Bind(
                config,
                "18 - UI & Feedback",
                "EnableSensoryFeedback",
                true,
                "Plays subtle native visual particle effects and audio cues on trophy attunement, defensive wards, and major combat procs.",
                order: 90,
                isAdminOnly: false
            );

            EnableCombatFloatingText = Bind(
                config,
                "18 - UI & Feedback",
                "EnableCombatFloatingText",
                true,
                "Shows native floating combat text for Carapace Ward deflection and healing procs.",
                order: 80,
                isAdminOnly: false
            );

            // Section 19 - Debug
            DebugCombatLogging = Bind(
                config,
                "19 - Debug",
                "DebugCombatLogging",
                false,
                "Logs detailed combat calculations (base roll, rite multiplier, target armor reduction, and final damage) to the BepInEx console and HUD.",
                order: 10,
                isAdminOnly: false
            );

            ConfigHelper.SaveIfMigrated(config, s_migratedAny);
            s_orphanedEntries = null;
        }

        private static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false)
        {
            if (section.Length >= 2 && section[0] == '0' && char.IsDigit(section[1]))
            {
                return ConfigHelper.Bind(
                    config,
                    section,
                    key,
                    defaultValue,
                    description,
                    s_orphanedEntries,
                    ref s_migratedAny,
                    order: order,
                    acceptableValues: acceptableValues,
                    isAdminOnly: isAdminOnly,
                    legacySections: section.Substring(1));
            }

            return ConfigHelper.Bind(
                config,
                section,
                key,
                defaultValue,
                description,
                order: order,
                acceptableValues: acceptableValues,
                isAdminOnly: isAdminOnly);
        }
    }
}
