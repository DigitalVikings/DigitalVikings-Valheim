# VikingLib: Multi-Slice Status Effects

VikingLib provides a fully decoupled, pure C# status effect framework built on top of native Valheim `StatusEffect`s with zero Unity asset bundle dependencies. It completely eliminates vanilla status effect pathologies (static integer stack clamps, non-independent timers, clunky single-shield pools, and non-commutative modifier math) through the **Multi-Slice Status Effect Architecture** (`StatusEffectSlice`).

---

## 1. Multi-Slice Architecture (`StatusEffectSlice`)

In VikingLib, complex status effects can be composed of independent **slices**:
- **Independent Lifespans (TTL)**: Each slice tracks its own `DurationRemaining` and `TotalDuration`. Slices expire individually without refreshing or prematurely terminating other active slices.
- **Continuous Values**: Slices carry floating-point magnitudes (e.g. 50.0 barrier HP, 30.0 bleed damage, 0.05 vulnerability) rather than discrete stack counts.
- **Independent Periodic Ticks**: DoT slices (such as Bleed) tick at independent intervals, dealing fractional damage:
  $$\text{Tick Damage} = \text{InitialValue} \times \frac{\text{TickInterval}}{\text{TotalDuration}}$$
- **Earliest Deadline First Barrier Depletion**: When absorbing incoming damage, active barrier slices are sorted by `DurationRemaining` ascending. The slice with the shortest remaining duration absorbs damage and breaks first (FIFO).
- **All-Charge Single Trigger Consumption**: Offensive (e.g. Empowered Strike) or defensive (e.g. Fortified) buffs can consume all active slices in a single combat action.

---

## 2. Defining Custom Status Effects: `StatusEffectBuilder`

Located in namespace `VikingLib.StatusEffects`:

### Recipe 1: Multi-Slice Stacking Debuff with Custom Math
```csharp
using VikingLib.Combat;
using VikingLib.Stats;
using VikingLib.StatusEffects;

// Continuous-value debuff scaling physical damage taken via Tier 3 multiplier
var vulnerable = StatusEffectBuilder.Create("Custom_Vulnerable")
    .WithName("Vulnerable")
    .WithTooltip("Defenses compromised! Incoming physical damage increased.")
    .AsMultiSlice(SliceAggregationMode.Sum, maxSlices: 0, defaultSliceValue: 0.01f, defaultDuration: 10.0f)
    .WithSliceResistance(CharacterStats.ResistancePhysical, v => 1.0f + v)
    .WithSliceIconFormat(SliceIconFormat.PositivePercent)
    .BuildAndRegister();
```

### Recipe 2: Multi-Slice Periodic DoT
```csharp
// Multi-slice ticking DoT dealing pure Slash ignoring armor every 2s over 10s
var bleed = StatusEffectBuilder.Create("Custom_Bleed")
    .WithName("Bleeding")
    .WithTooltip("Losing blood continuously over time.")
    .WithSlicePeriodicDamage(DamageType.Slash, defaultDamagePerSlice: 50.0f, tickIntervalSeconds: 2.0f, ignoresArmor: true)
    .WithDuration(10.0f)
    .BuildAndRegister();
```

### Recipe 3: Multi-Slice Damage Absorption Barrier (Shield)
```csharp
// Multi-slice barrier absorbing up to 100 HP per slice, shortest duration depleted first
var ward = StatusEffectBuilder.Create("Custom_Ward")
    .WithName("Aegis Ward")
    .WithTooltip("Protective barrier absorbing damage before health loss.")
    .WithSliceShield(defaultCapacityPerSlice: 100.0f, defaultDuration: 30.0f)
    .BuildAndRegister();
```

### Recipe 4: Next-Hit Single Action Buff
```csharp
// Next-hit offensive buff: all active slices consumed in a single melee strike
var empower = StatusEffectBuilder.Create("Custom_Empower")
    .WithName("Empowered Strike")
    .WithTooltip("The next melee attack lands with devastating momentum.")
    .AsMultiSlice(SliceAggregationMode.Sum, maxSlices: 0, defaultSliceValue: 0.50f, defaultDuration: 15.0f)
    .WithSliceIncreased(CharacterStats.DamagePhysical, scale: 1.0f)
    .WithSliceConsumeAllOnTrigger(ChargeConsumeTrigger.MeleeHitDelivered)
    .WithSliceIconFormat(SliceIconFormat.PositivePercent)
    .BuildAndRegister();
```

---

## 3. Applying Effects in Combat

```csharp
// Apply 3 slices of Vulnerability (each lasts 10s)
StatusEffectRegistry.ApplySlice(target, "Custom_Vulnerable", value: 0.05f, duration: 10f);

// Apply a 75 HP ward shield slice
StatusEffectRegistry.ApplySlice(player, "Custom_Ward", value: 75f, duration: 30f);

// Check if an entity can bleed before applying
if (EntityDefenseRegistry.CanBleed(target))
{
    StatusEffectRegistry.ApplySlice(target, "Custom_Bleed", value: 30f, duration: 10f);
}
```
