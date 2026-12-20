# VikingLib: Combat Pipeline & 3-Tier Math

The `DamagePipeline` is VikingLib's central execution engine. It replaces Valheim's monolithic, hardcoded damage methods with an extensible 6-phase pipeline that supports priority-sorted handlers, 3-tier mathematical modifier stacking, granular armor mitigation, continuous float resistances, and full combat auditing.

---

## The 6 Execution Phases

Every hit evaluated by `DamagePipeline.ProcessCharacterHit` or `DamagePipeline.ProcessDestructibleHit` executes the following phases in strict order:

```mermaid
flowchart TD
    P0["0. PreCheck\nTarget validation, iframe checks, hit cancellation"] --> P1["1. AttackerModifiers\nWeapon scaling, crits, sneak ambush, cleave, taxonomy buffs"]
    P1 --> P2["2. TargetDefenses\nDefensive perks, damage reduction stances, unyielding buffs"]
    P2 --> P3["3. Mitigation\nBlock, granular piecewise armor, continuous resistances"]
    P3 --> P4["4. Absorption\nWard shields, Eitr barrier bubbles, temporary HP absorption"]
    P4 --> P5["5. Execution\nFatal damage prevention, death defiance, writing back to HitData"]
    P5 --> P6["6. PostHitProcs\nLifesteal healing, thorns retaliation, combat telemetry logging"]
```

| Phase Enum | Phase Name | Execution Priority | Typical Responsibilities |
| :--- | :--- | :--- | :--- |
| `DamagePhase.PreCheck` (0) | Target Validation & Filtering | Priority < 100 | Check target validity, iframes, dodge invulnerability. Call `context.Cancel("reason")` to completely abort the hit. |
| `DamagePhase.AttackerModifiers` (1) | Attacker Modifiers & Scaling | 50 (Cleave/Pickaxe)<br>100 (Crits/Backstab) | Apply multi-target cleave, pickaxe chunk splitting, critical strike rolls, stealth ambush bonuses, weapon combo steps, and attacker taxonomy buffs. |
| `DamagePhase.TargetDefenses` (2) | Target Defensive Perks & Recovery | 100 | Apply stance-based reductions, fortified armor buffs, target-side damage vulnerabilities, and defender `OnDamageTaken` resource recovery matrix (1.0s ICD). |
| `DamagePhase.Mitigation` (3) | Defensive Mitigation | 100 | Evaluate block parry, apply armor mitigation (Linear EHP or Vanilla Piecewise via `ArmorEfficiency`, physical subtypes only), and apply continuous float resistances. |
| `DamagePhase.Absorption` (4) | Damage Absorption Barriers | 100 | Absorb damage into magic barriers (Eitr shields, boss ward bubbles) before health deduction. |
| `DamagePhase.Execution` (5) | Hit Finalization & Execution | 100 | Prevent fatal damage ("death defiance" / second wind), clamp values $\ge 0$, write finalized damage values back to `HitData.m_damage`. |
| `DamagePhase.PostHitProcs` (6) | Post-Hit Procs & Telemetry | 100 | Execute attacker resource recovery matrix on kill / cause stagger (1.0s ICD), trigger thorns/retaliation damage, and dispatch `OnHitTraced` combat audit reports. |

---

## Phase Handlers & Priority System

Handlers are registered per phase. Handlers within the same phase are sorted by an integer priority where **lower numbers run earlier**. Standard default VikingLib handlers run at priority `100` (cleave runs at priority `50`).

### Registration API

```csharp
using VikingLib.Combat;

// Generic registration
DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, priority: 60, ctx =>
{
    // Custom logic
});

// Semantic convenience helpers
DamagePipeline.RegisterTargetFilter(priority: 10, ctx => ...);      // Phase 0
DamagePipeline.RegisterAttackerModifier(priority: 80, ctx => ...);  // Phase 1
DamagePipeline.RegisterTargetModifier(priority: 100, ctx => ...);   // Phase 2
DamagePipeline.RegisterMitigationHandler(priority: 90, ctx => ...); // Phase 3
DamagePipeline.RegisterPostHitProc(priority: 100, ctx => ...);      // Phase 6
```

---

## 3-Tier Modifier Mathematical Engine

VikingLib eliminates modifier ordering bugs and runaway compounding via a rigorous 3-tier mathematical model. Within a phase, modifiers are accumulated into tiers and then resolved together:

$$\text{Final Damage} = \Big(\text{Base Damage} + \sum \text{Flat}\Big) \times \max\Big(0,\; 1 + \sum \text{Increased\%}\Big) \times \prod \text{Multipliers}$$

### Modifier Methods on `DamageContext`

```csharp
// Tier 1: Flat damage addition (e.g. +10 Blunt, or +5 to all types)
ctx.AddFlat(10f, "Iron Spikes", DamageType.Blunt);

// Tier 2: Additive percentage modifier (e.g. +15% increased physical damage)
ctx.AddIncreasedPercent(0.15f, "Berserker Stance", DamageType.Slash);

// Tier 3: Compounding multiplier (e.g. 1.5x critical strike, 0.6x cleave reduction)
ctx.AddMultiplier(1.5f, "Critical Strike");
```

---

## Physical Triad & Stagger Mechanics

### 1. Physical Triad Specialization
- **Blunt (Poise & Crowd Control)**: Blunt damage exclusively builds up poise in a $1:\text{m\_staggerMultiplier}$ ratio toward a pure crowd-control stun.
- **Slash (Post-Mitigation Bleed)**: In Phase 6 (`PostHitProcs`), non-killing hits inflict a slice of `SE_Bleed` over $10\text{s}$ equal to $25\%$ ($+ \text{SlashBleedPercent}$) of **post-mitigation slash damage** (armor and resistances applied). Bloodless targets are immune.
- **Pierce (Innate Precision)**: In Phase 1 (`AttackerModifiers`, priority 80), pierce damage automatically receives an innate $+18\%$ multiplier (Tier 3, `ModConfig.PiercePrecisionMultiplier`).

### 2. Critical Strikes & Sneak Attacks
In `DamagePhase.AttackerModifiers` (priority 100):
1. **Base Player Stats**: Players have configurable base crit chance (`ModConfig.DefaultPlayerCritChance`) and crit multiplier (`ModConfig.DefaultCritMultiplier`).
2. **Pure Crowd-Control Stagger**: Staggered targets take $1.0\text{x}$ baseline damage (neutral crowd control; vanilla's automatic $2.0\text{x}$ crit is removed). Extra damage on staggered targets requires investment in `CharacterStats.DamageAgainstStaggered`.
3. **Decoupled Sneak Attack & Ambush Bonus**: If the target's AI is unalerted, `ctx.Hit.m_backstabBonus > 1.0f`, and the target's backstab cooldown has expired (>300s):
   - A critical strike is **guaranteed** (`DamageFlags.Backstab | DamageFlags.CriticalHit`), scaling with player crit stats.
   - An independent **Stealth Ambush Bonus** is applied:
     $$M_{\text{ambush}} = \frac{m\_backstabBonus}{2.0}$$

---

## Retaliation & Damage Reflection
Never apply recursive damage in a postfix. Always use:
```csharp
DamagePipeline.ReflectDamage(defender, attacker, ctx, ratio: 0.30f, overrideType: null, source: "Thorns");
```
This runs standard mitigation on the attacker and automatically marks the hit with `DamageFlags.IsReflected` to eliminate recursive reflection loops.
