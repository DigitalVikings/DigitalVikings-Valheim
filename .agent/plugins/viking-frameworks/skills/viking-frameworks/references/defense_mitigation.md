# VikingLib Defense & Mitigation Reference

VikingLib unifies defensive calculations across players, monsters, building pieces (`WearNTear`), and natural destructibles (`TreeBase`, `TreeLog`, `MineRock`, `MineRock5`) via `EntityDefenseRegistry`, `EntityDefenseData`, and strongly-typed `ResistanceStat` tokens.

---

## 1. Normalized Defense: `EntityDefenseData`

```csharp
public class EntityDefenseData
{
    public float PhysicalArmor { get; set; } // Applied to Blunt, Slash, Pierce
    public float MagicArmor { get; set; }    // Applied to Fire, Frost, Lightning, Poison, Spirit
    public Dictionary<DamageType, float> TypeArmorOverrides { get; }
    public Dictionary<DamageType, float> Resistances { get; }
}
```

Resolution order in `GetArmorForType(DamageType type)`:
1. `DamageType.TrueDamage` $\to 0$.
2. `TypeArmorOverrides` match $\to$ custom override.
3. Physical (`Blunt`, `Slash`, `Pierce`) $\to$ `PhysicalArmor`.
4. Elemental (`Fire`, `Frost`, `Lightning`, `Poison`, `Spirit`) $\to$ `MagicArmor`.
5. Chop/Pickaxe $\to 0$ unless explicit override set.

---

## 2. Continuous Resistance Multipliers

Vanilla discrete modifiers map to continuous float multipliers:
- `Immune` $\to 0.00\text{x}$
- `VeryResistant` $\to 0.25\text{x}$
- `Resistant` $\to 0.50\text{x}$
- `Normal` $\to 1.00\text{x}$
- `Weak` $\to 1.50\text{x}$
- `VeryWeak` $\to 2.00\text{x}$

In combat feedback, damage text colors map to the nearest vanilla tier via `EntityDefenseRegistry.ToVanillaModifier(multiplier)`.

### Tier 3 Exclusivity for Character Resistances
Declarative resistance tokens (`CharacterStats.ResistancePhysical`, `ResistanceFire`, etc.) inherit from `ResistanceStat` and permit **only Tier 3 Compounding Multipliers**:
```csharp
CharacterStats.ResistanceFire.AddMultiplier(player, 0.80f, "Fire Ward Relic");
// Flat and Additive % calls are compile-time rejected CS1061
```
$$\text{Final Resistance} = \text{Base Resistance} \times \prod \text{Resistance Multipliers}$$

---

## 3. Armor Mitigation Models

Configurable in `com.digitalvikings.vikinglib.cfg` via `ModConfig.ArmorModel`:

### Mode A: Linear EHP Model (Default)
$$\text{Penetrated Armor} = \max\Big(0,\; \text{Base Armor} \times (1 - \text{ArmorPenetrationPercent}) - \text{ArmorPenetrationFlat}\Big)$$
$$\text{Effective Armor} = \text{Penetrated Armor} \times (1 + \text{ArmorEfficiency} + \text{TypeEfficiency})$$
$$\text{Damage Multiplier} = \frac{K}{K + \text{Effective Armor}} \quad (K = 60.0)$$

### Mode B: Vanilla Piecewise Model
$$\text{Damage} = \begin{cases}
\dfrac{\text{Incoming}^2}{4 \times \text{Effective Armor}} & \text{if } \text{Incoming} < 2 \times \text{Effective Armor} \\
\text{Incoming} - \text{Effective Armor} & \text{if } \text{Incoming} \ge 2 \times \text{Effective Armor}
\end{cases}$$

### Armor Invariants
- `BodyArmor` accepts **Flat values only** (no Tier 2 % or Tier 3 multipliers).
- Scaling is driven strictly by asymptotic `ArmorEfficiency` tokens.
- Elemental damage types bypass physical armor and do not permit armor efficiency.

---

## 4. Custom Entity Defenses

```csharp
var golemDefense = new EntityDefenseData(physicalArmor: 80f, magicArmor: 20f);
golemDefense.SetResistance(DamageType.Pickaxe, 2.0f);
golemDefense.SetResistance(DamageType.Slash, 0.15f);
EntityDefenseRegistry.Register("MyCustomGolem", golemDefense);
```
Non-character entities (`WearNTear`, `MineRock5`, `TreeBase`) are queried transparently via `EntityDefenseRegistry.GetDefense(IDestructible)`.
