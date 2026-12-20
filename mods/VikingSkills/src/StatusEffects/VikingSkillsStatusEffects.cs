using VikingLib.Stats;
using VikingLib.StatusEffects;

namespace VikingSkills.StatusEffects
{
    public static class VikingSkillsStatusEffects
    {
        public const string FlurryId = "SE_VS_Flurry";
        public const string WindrunnerId = "SE_VS_Windrunner";
        public const string AdrenalineId = "SE_VS_Adrenaline";
        public const string ShadowveilId = "SE_VS_Shadowveil";
        public const string StoneGuardId = "SE_VS_StoneGuard";
        public const string ShrugItOffId = "SE_VS_ShrugItOff";
        public const string TenacityAdrenalineId = "SE_VS_TenacityAdrenaline";
        public const string BulwarkId = "SE_VS_Bulwark";
        public const string VengeanceId = "SE_VS_Vengeance";
        public const string BattleRhythmId = "SE_VS_BattleRhythm";

        private static bool _initialized = false;

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            // 1. Flurry: On kill buff granting attack speed & move speed
            StatusEffectBuilder.Create(FlurryId)
                .WithName("Flurry")
                .WithTooltip("Adrenaline surges upon slaying a foe! +15% attack speed and +10% movement speed.")
                .WithDuration(8.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.AttackSpeed, 0.15f)
                .WithIncreasedModifier(CharacterStats.JogSpeed, 0.10f)
                .BuildAndRegister();

            // 2. Windrunner: Movement speed upon dodging an attack
            StatusEffectBuilder.Create(WindrunnerId)
                .WithName("Windrunner")
                .WithTooltip("Momentum gained from evading an attack! +15% movement speed.")
                .WithDuration(6.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.JogSpeed, 0.15f)
                .BuildAndRegister();

            // 3. Adrenaline Surge: Taking damage boosts damage and stamina recovery
            StatusEffectBuilder.Create(AdrenalineId)
                .WithName("Adrenaline Surge")
                .WithTooltip("Wounds ignite fury! +15% melee damage and +25% stamina regeneration.")
                .WithDuration(5.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.DamageMelee, 0.15f)
                .WithIncreasedModifier(CharacterStats.StaminaRegen, 0.25f)
                .BuildAndRegister();

            // 4. Shadowveil: Stealth kill grants concealment and crouch speed
            StatusEffectBuilder.Create(ShadowveilId)
                .WithName("Shadowveil")
                .WithTooltip("Slain quarry masks your presence. +40% concealment and +25% crouch speed.")
                .WithDuration(8.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.Concealment, 0.40f)
                .WithIncreasedModifier(CharacterStats.CrouchSpeed, 0.25f)
                .BuildAndRegister();

            // 5. Stone Guard: Temporary physical resistance after rolling or heavy hits
            StatusEffectBuilder.Create(StoneGuardId)
                .WithName("Stone Guard")
                .WithTooltip("Braced against impact! +15% physical damage resistance.")
                .WithDuration(4.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithMultiplierModifier(CharacterStats.ResistancePhysical, 0.85f)
                .BuildAndRegister();

            // 6. Shrug It Off: 10s health regen buff (25% of damage taken), cancelled if hit again
            StatusEffectBuilder.Create(ShrugItOffId)
                .WithName("Shrug It Off")
                .WithTooltip("Recovering 25% of the last blow's damage over 10s. Stops immediately if hit again.")
                .WithDuration(10.0f)
                .AsMultiSlice(SliceAggregationMode.Sum, maxSlices: 1, defaultSliceValue: 0f, defaultDuration: 10.0f)
                .WithFlatModifier(CharacterStats.HealthRegen, 1.0f)
                .BuildAndRegister();

            // 7. Blood Rush (Tenacity): 10s stamina regen & move speed on heavy hit
            StatusEffectBuilder.Create(TenacityAdrenalineId)
                .WithName("Blood Rush")
                .WithTooltip("Heavy impact fuels your stride! +20% stamina regeneration and +10% movement speed.")
                .WithDuration(10.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.StaminaRegen, 0.20f)
                .WithIncreasedModifier(CharacterStats.JogSpeed, 0.10f)
                .BuildAndRegister();

            // 8. Bulwark of the North: Stacking physical damage reduction (4 stacks, 20s)
            StatusEffectBuilder.Create(BulwarkId)
                .WithName("Bulwark of the North")
                .WithTooltip("Hardened by battle: +2% physical damage reduction per stack (up to 4 stacks).")
                .WithDuration(20.0f)
                .WithMaxStacks(4, StackPolicy.IntensityAndRefresh, scaleModifiers: true)
                .WithMultiplierModifier(CharacterStats.ResistancePhysical, 0.98f)
                .BuildAndRegister();

            // 9. Vengeance: Next melee strike within 6s deals +15% damage
            StatusEffectBuilder.Create(VengeanceId)
                .WithName("Vengeance")
                .WithTooltip("Your next melee strike deals +15% damage.")
                .WithDuration(6.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithCharges(1, ChargeConsumeTrigger.MeleeHitDelivered)
                .WithIncreasedModifier(CharacterStats.DamageMelee, 0.15f)
                .BuildAndRegister();

            // 10. Battle Rhythm: 10s +10% stamina regen after dealing damage to an enemy
            StatusEffectBuilder.Create(BattleRhythmId)
                .WithName("Battle Rhythm")
                .WithTooltip("Combat tempo sustains you: +10% stamina regeneration.")
                .WithDuration(10.0f)
                .WithMaxStacks(1, StackPolicy.RefreshDurationOnly)
                .WithIncreasedModifier(CharacterStats.StaminaRegen, 0.10f)
                .BuildAndRegister();
        }
    }
}
