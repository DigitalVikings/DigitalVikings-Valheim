# VikingLib: Character Stats & Dual-Space Engine

VikingLib establishes complete ownership over character statistics, continuous regeneration, action resource drains, locomotion speeds, physical jump mechanics, and loot yields across both players and creatures.

---

## 1. Dual-Space Architecture

VikingLib cleanly decouples **Developer / Player Space** from **Native Engine Space**:

```mermaid
flowchart TD
    subgraph DevSpace ["1. Developer & Player Space (3-Tier Engine)"]
        Flat["Tier 1 Flat\n(+1.0m height, +25 Max HP)"]
        Inc["Tier 2 Additive %\n(+30% Precision, +20% Swords, +50% Efficiency)"]
        Mult["Tier 3 Multipliers\n(1.5x Cavalry Speed, 0.8x Fire Resistance)"]
        StatVal["Evaluated Stat Value\n(CharacterStatManager.GetStat)"]
        Flat --> StatVal
        Inc --> StatVal
        Mult --> StatVal
    end

    subgraph TransformLayer ["2. Transformation Layer"]
        Kinetic["Kinetic Physics: v = v0 * sqrt(h / 1.7)"]
        Asymp["Asymptotic Efficiency: Cost = Base / ((1 + Eff) * Mult)"]
        PrecisionRecip["Inverse Spread: Spread = Base / Precision"]
        StealthRecip["Inverse Visibility: TargetVis = Base / Concealment"]
        OverCrit["Multi-Crit Tier Stacking: Floor(Crit) + Frac Roll"]
        ResistComp["Multiplicative Mitigation: Taken = Base * Mult"]
    end

    subgraph NativeEngine ["3. Native Valheim Engine"]
        Phys["Rigidbody.set_linearVelocity"]
        AI["BaseAI Eye Raycast"]
        Attack["Attack.FireProjectileBurst"]
        Pipeline["DamagePipeline Phase 1 & 4"]
    end

    StatVal -->|JumpHeight| Kinetic --> Phys
    StatVal -->|Efficiencies| Asymp
    StatVal -->|Precision| PrecisionRecip --> Attack
    StatVal -->|Concealment| StealthRecip --> AI
    StatVal -->|CritChance| OverCrit --> Pipeline
    StatVal -->|Resistances| ResistComp --> Pipeline
```

---

## 2. Standard 3-Tier Engine vs. Asymptotic Efficiency Engine

### A. Standard 3-Tier Engine (Linear & Physical Stats)
Used for: Vitals, Locomotion Speeds, Precision, Concealment, Food Effectiveness, Offensive Multipliers, and Loot Yields.

$$\text{Final Stat} = (\text{Base} + \sum \text{Tier 1 Flat}) \times \max(0, 1 + \sum \text{Tier 2 Additive\%}) \times \prod \text{Tier 3 Multipliers}$$

- **Tier 1 (`Flat`)**: Added directly to base value before scaling (e.g. $+25\text{ HP}$, $+1.0\text{m}$ jump height). Restricted to `PhysicalStat`.
- **Tier 2 (`IncreasedPercent`)**: Additive relative percentages summed together: $\max(0, 1 + \sum \text{Increased\%})$.
- **Tier 3 (`Multiplier`)**: Independent compounding products: $\prod \text{Multipliers}$ (e.g. $1.25\times$ speed, $1.5\times$ damage).

### B. Asymptotic Efficiency Engine (Action Drains, Durability & Armor)
Used for: `SprintEfficiency`, `JumpEfficiency`, `DodgeEfficiency`, `SneakEfficiency`, `SwimEfficiency`, `AttackStaminaEfficiency`, `AttackEitrEfficiency`, `AttackHealthEfficiency`, `BowDrawStaminaEfficiency`, `FishingStaminaEfficiency`, `BlockStaminaEfficiency`, `ToolStaminaEfficiency`, `DurabilityEfficiency`, `CartWeightEfficiency`, and `ArmorEfficiency`.

$$\text{Effective Action Cost / Wear / Mass} = \frac{\text{Base Value}}{(1 + \sum \text{Tier 2 Efficiency\%}) \times \prod \text{Tier 3 Multipliers}}$$

- $+100\%$ Efficiency cuts resource drain/wear in half ($50\%$).
- $+200\%$ Efficiency reduces drain to one-third ($33.3\%$).
- Eliminates the zero-cost exploit: costs never drop to 0 or negative values.

### C. Resistance Stat Tier 3 Exclusivity
All damage resistance tokens inherit from `ResistanceStat`. Prohibited from adding flat or additive percentages. Resistances always scale multiplicatively:
$$\text{Damage Taken} = \text{Base Damage} \times \prod \text{Resistance Multipliers}$$

---

## 3. Registering Modifiers in Code

```csharp
using VikingLib.Stats;

// Add a flat +20 Max Health
CharacterStatManager.AddModifier(player, CharacterStats.Health, 
    new StatModifier(StatModifierType.Flat, 20f, "Bear Pelt"));

// Add +25% Sprint Efficiency
CharacterStatManager.AddModifier(player, CharacterStats.SprintEfficiency, 
    new StatModifier(StatModifierType.IncreasedPercent, 0.25f, "Wolf Boots"));

// Add a 1.2x Cavalry Speed Multiplier
CharacterStatManager.AddModifier(player, CharacterStats.SpeedMounted, 
    new StatModifier(StatModifierType.Multiplier, 1.20f, "Spurred Saddle"));
```
To remove a modifier upon buff expiration or equipment removal:
```csharp
CharacterStatManager.RemoveModifiersBySource(player, "Bear Pelt");
```
