# VikingLib Skill System Reference

VikingLib decouples native Valheim skill influences across combat, locomotion, defenses, stealth, building, and harvesting. It supports two overhaul paradigms:
- **Type A (Perk Overhauls)**: Decouple native math curves while keeping leveling; attach declarative 3-tier perks via `SkillEvents.OnSkillLevelChanged`.
- **Type C (XP / Class Replacements)**: Disable all native channels via `VanillaSkillIntegration.DisableAll()`, intercept and cancel native XP/death loss via `SkillEvents`, and drive progression via `CharacterStatManager`.

---

## 1. Granular Channels: `VanillaSkillIntegration`

```csharp
using VikingLib.SkillSystem;

// Toggle specific channels
VanillaSkillIntegration.EnableDamageRollScaling = false;       // Clamps rolls to 1.0x card damage
VanillaSkillIntegration.EnableAttackCostScaling = false;        // Disables -33% stamina/eitr/health drain
VanillaSkillIntegration.EnableLocomotionStaminaScaling = false; // Disables sprint/jump/dodge/swim discounts
VanillaSkillIntegration.EnableLocomotionSpeedScaling = false;   // Disables sprint speed/jump height
VanillaSkillIntegration.EnableBlockPowerScaling = false;        // Disables shield block power (+50%)
VanillaSkillIntegration.EnableRangedDrawScaling = false;        // Disables bow draw/crossbow reload
VanillaSkillIntegration.EnableStealthScaling = false;           // Disables sneak noise/visibility discounts
VanillaSkillIntegration.EnableBuildAndCraftScaling = false;     // Disables hammer stamina/durability
VanillaSkillIntegration.EnableDropYieldScaling = false;         // Disables +25% crafting/gathering yields

// Bulk helpers
VanillaSkillIntegration.DisableCombatScaling();
VanillaSkillIntegration.DisableLocomotionScaling();
VanillaSkillIntegration.DisableAll();
VanillaSkillIntegration.ResetToDefaults();
```

---

## 2. Event Lifecycle: `SkillEvents`

```csharp
using VikingLib.SkillSystem;
using VikingLib.Stats;

// React to level changes (Type A)
SkillEvents.OnSkillLevelChanged += (player, skillType, level) =>
{
    if (skillType == Skills.SkillType.Swords && level >= 30f)
    {
        CharacterStatManager.AddModifier(player,
            StatModifier.Increased(CharacterStatType.AttackStaminaEfficiency, 0.20f, "Sword Perk"));
    }
};

// Redirect XP into custom progression (Type C)
SkillEvents.OnRaiseSkill += (character, skillType, factor, args) =>
{
    args.Cancel = true; // Suppress vanilla XP, banner, and telemetry
    MyClassEngine.AddXp(character, factor * 10f);
};

// Suppress vanilla death skill loss (Type C)
SkillEvents.OnDeathPenalty += (player, args) =>
{
    args.Cancel = true;
    MyClassEngine.HandleDeathPenalty(player);
};
```

---

## 3. Native Mechanics via Declarative Tokens

Mods never need Harmony transpilers to adjust native attributes:
```csharp
// +1.0m jump apex height (v = v0 * sqrt(h / 1.7))
CharacterStatManager.AddModifier(player, StatModifier.Flat(CharacterStatType.JumpHeight, 1.0f, "Acrobatics"));

// 2.0x bow draw speed
CharacterStatManager.AddModifier(player, StatModifier.Multiplier(CharacterStatType.BowDrawSpeed, 2.0f, "Quick Draw"));

// Concealment multiplier (2.0x halves AI detection radius)
CharacterStatManager.AddModifier(player, StatModifier.Multiplier(CharacterStatType.Concealment, 2.0f, "Stealth Cloak"));

// Gathering yield (+50% mining yield)
CharacterStatManager.AddModifier(player, StatModifier.Increased(CharacterStatType.MiningYield, 0.50f, "Miner"));
```
