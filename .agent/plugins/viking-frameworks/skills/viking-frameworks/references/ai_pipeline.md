# VikingAI Brain Pipeline, Sensory Stealth & Pack Tactics Reference

VikingAI structures combat and behavioral decision-making through a utility-scored `BrainPipeline`, an offline-tested 4-stage sensory perception engine, and synchronized melee pack attack tokens.

---

## 1. Utility-Scored `BrainPipeline` & `IAIBrainModule`

Instead of competing Postfixes on `MonsterAI.UpdateAI`, VikingAI evaluates registered `IAIBrainModule` instances. The module returning the highest positive utility score runs its `Tick` method and skips vanilla movement:

| Module | Typical Utility | Condition |
| :--- | :--- | :--- |
| `PackFlankBrainModule` | `70.0` - `75.0` | Alerted in combat, orbiting at 45° flanking ring while waiting for melee attack token |
| `InvestigateBrainModule` | `55.0` | Suspicious/Alerted investigation toward sound or last known position |
| `SmartAffordanceBrainModule` | `35.0` | Non-alerted NPC executing reserved settlement task |
| Vanilla `MonsterAI.UpdateAI` | `0.0` (Fallback) | Runs when all modules score $\le 0$ (unit holding attack token closes in for melee) |

### Custom Brain Module Implementation
```csharp
using VikingAI.Profiles;
using VikingAI.Tactics;

public sealed class FleeBrainModule : IAIBrainModule
{
    public string Id => "MyMod.Flee";

    public float EvaluateUtility(BaseAI ai, Character character, AgentBehaviorProfile profile)
    {
        if (character.GetHealthPercentage() < 0.2f) return 80f; // High priority flee
        return 0f;
    }

    public bool Tick(BaseAI ai, Character character, AgentBehaviorProfile profile, float dt)
    {
        // Execute flee locomotion
        return true; // Skip vanilla MonsterAI this tick
    }
}

// Register during Awake()
BrainPipeline.RegisterModule(new FleeBrainModule());
```

---

## 2. 4-Stage Sensory Perception Engine (`SensoryMemoryController`)

When active, replaces vanilla instant omniscient vision/hearing with a realistic detection ramp:
- **Environmental Sampling (`EnvironmentCoverSampler`)**:
  - Sun raycasting: $35\%$ illumination reduction in shadows; boosted near active fireplaces.
  - Foliage concealment: Samples nearby bushes/shrubs for up to $48\%$ visual concealment crouched ($22\%$ standing).
  - Acoustic noise: Computes noise radius from speed, stance, and humanoid armor weight.
- **Ramp Stages**:
  1. `Unaware` ($< 0.20$)
  2. `Suspicious` ($0.20 - 0.49$): Turns head toward sound/glimpse.
  3. `Alerted` ($0.50 - 0.84$): Paths to `LastKnownPos` to search for duration.
  4. `Engaged` ($\ge 0.85$): Full combat target acquisition and ally call wave.
- **Near-Miss Impulses**: Projectiles passing close trigger sound impulses at the impact site, rather than revealing the sniper's location.

---

## 3. Combat Pack Coordination (`CombatPackCoordinator`)

Prevents enemies from stacking simultaneously into the player:
- **Token Budget**: Each combat target has `MaxSimultaneousAttackTokens` (default `2.5`). Humanoids cost `1.0`, large monsters (Trolls/Brutes) cost `1.5`.
- **Preemption**: Distant token holders are preempted by closer allies after $1.8\,\text{s}$.
- **Flanking Ring**: Attackers without a token maintain an 8-slot orbital ring at $4.4 - 5.9\,\text{m}$ while keeping eyes on the target.
- **Custom Threat Scoring**: Implement `ITargetScorer` to customize how packs pick targets:
  ```csharp
  CombatPackCoordinator.RegisterTargetScorer(new CustomThreatScorer());
  ```
