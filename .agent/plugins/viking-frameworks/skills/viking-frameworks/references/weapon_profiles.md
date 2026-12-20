# VikingLib: Weapon Profiles & Combos

VikingLib decouples weapon damage multipliers, combo finishers, secondary attacks, and cleave efficiencies from hardcoded vanilla Unity scripts. Every weapon is mapped to a `WeaponAttackProfile` composed of granular `AttackStepModifiers`.

---

## 1. Core Classes & Architecture

```mermaid
classDiagram
    class WeaponAttackRegistry {
        +Register(string key, WeaponAttackProfile profile)
        +GetProfile(ItemData weapon) WeaponAttackProfile
        +SynthesizeFromNativeAttack(ItemData weapon) WeaponAttackProfile
        +TryGetHitAttack(HitData hit, out WeaponAttackInfo info) bool
    }

    class WeaponAttackProfile {
        +Dictionary~string, AttackStepModifiers~ Steps
        +GetStep(string stepKey) AttackStepModifiers
        +AddStep(string stepKey, float multiplier, float cleave)
        +SetTypeMultiplier(string stepKey, DamageType type, float mult)
        +int PrimaryChainLength
        +bool HasSecondary
    }

    class AttackStepModifiers {
        +float DefaultMultiplier
        +float Cleave
        +Dictionary~DamageType, float~ TypeMultipliers
        +GetMultiplier(DamageType type) float
        +SetMultiplier(DamageType type, float multiplier)
    }

    WeaponAttackRegistry --> WeaponAttackProfile : manages
    WeaponAttackProfile *-- AttackStepModifiers : contains steps
```

### Standard Step Key Conventions
- Primary Combo Chain: `"primary_1"`, `"primary_2"`, ..., `"primary_N"`
- Secondary Attack: `"secondary"`

---

## 2. 4-Tier Profile Lookup Hierarchy

When `WeaponAttackRegistry.GetProfile(weapon)` is evaluated, it resolves via:
1. **Exact Prefab Name**: `weapon.m_dropPrefab.name` (e.g. `"SwordBronze"`, `"Club"`)
2. **Item Shared Name**: `weapon.m_shared.m_name` (e.g. `"$item_sword_bronze"`)
3. **Skill Category Preset**: Category mapped by `weapon.m_shared.m_skillType` (`"category_sword"`, `"category_mace"`, `"category_spear"`)
4. **Dynamic Fallback Synthesis**: Inspects native `Attack` components directly and synthesizes a fallback profile on demand.

---

## 3. Registering Custom Profiles

```csharp
using VikingLib.Combat.Attacks;

var daggerProfile = new WeaponAttackProfile();
daggerProfile.AddStep("primary_1", multiplier: 1.0f, cleave: 0.0f);
daggerProfile.AddStep("primary_2", multiplier: 1.0f, cleave: 0.0f);
daggerProfile.AddStep("primary_3", multiplier: 2.0f, cleave: 0.0f); // Finisher
daggerProfile.AddStep("secondary", multiplier: 3.0f, cleave: 0.0f); // Pounce leap

WeaponAttackRegistry.Register("CustomDagger", daggerProfile);
```
