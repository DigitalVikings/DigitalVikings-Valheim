# Valheim Research Dossier: Shields, Bucklers, Tower Shields & Blocking Archetypes

## 1. System Overview
Defensive combat in Valheim is mediated primarily through equipped shields and weapon blocking. Handled in `Humanoid.BlockAttack`, the engine partitions shields into three canonical archetypes: lightweight **Bucklers** (high timed parry multiplier, low baseline block), balanced **Round Shields** (moderate block, standard parry), and massive **Tower Shields** (extreme static block armor, heavy movement penalty, zero parry multiplier). 

While the system provides satisfying audiovisual feedback on successful parries, the underlying mathematical architecture suffers from acute structural problems: a catastrophic "guard-break leakage" where stagger overflow bypasses damage mitigation entirely, an unviable design space for Tower Shields (which lack active offensive utility while suffering punitive $-20\%$ movement speed), and a binary $180^\circ$ planar block hemisphere that ignores realistic angle-of-incidence glancing physics.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Defensive checks are executed inside `Humanoid.BlockAttack(HitData hit, Character attacker)`:

1. **Directional Frontal Gate**:
   ```csharp
   if (Vector3.Dot(hit.m_dir, base.transform.forward) > 0f) return false;
   ```
   Checks whether the incoming hit vector is facing toward the defender. Any hit within a flat $180^\circ$ frontal cone is eligible for blocking; flanking or glancing blows are treated identically to direct center-line impacts.

2. **Timed Block (Parry) Window**:
   ```csharp
   bool flag = currentBlocker.m_shared.m_timedBlockBonus > 1f && m_blockTimer != -1f && m_blockTimer < 0.25f;
   ```
   A parry is triggered if the shield possesses `m_timedBlockBonus > 1f` and has been raised for less than $0.25$ seconds. Because Tower Shields have `m_timedBlockBonus = 1.0f`, they are hard-coded out of the parry state.

3. **Block Armor & Damage Reduction**:
   ```csharp
   float timedBlockBonus = currentBlocker.GetBlockPower(skillFactor);
   if (flag) timedBlockBonus *= currentBlocker.m_shared.m_timedBlockBonus;
   HitData.DamageTypes damageTypes = hit.m_damage.Clone();
   damageTypes.ApplyArmor(timedBlockBonus);
   float num = totalBlockableDamage - damageTypes.GetTotalBlockableDamage();
   ```
   The shield's block power is fed directly into `HitData.DamageTypes.ApplyArmor` as effective armor.

4. **Stagger Meter & Guard Break Penalty**:
   ```csharp
   float totalStaggerDamage = damageTypes.GetTotalStaggerDamage();
   bool staggered = AddStaggerDamage(totalStaggerDamage, hit.m_dir, null);
   bool success = HaveStamina() && !staggered;
   if (success) {
       hit.BlockDamage(num);
       DamageText.instance.ShowText(DamageText.TextType.Blocked, hit.m_point + Vector3.up * 0.5f, num);
   }
   ```
   If residual post-mitigation damage overflows the player's stagger threshold or drains stamina below zero, `success` evaluates to `false`. Crucially, when `success` is `false`, **`hit.BlockDamage(num)` is completely skipped**. The defender suffers the full unblocked hit damage directly to their health pool in addition to entering the helpless staggered state.

5. **Deflection & Attacker Knockback**:
   On successful non-staggered block, non-ranged attackers suffer deflection impulse:
   ```csharp
   hitData.m_pushForce = currentBlocker.GetDeflectionForce() * num6;
   attacker.Damage(hitData);
   ```

### Technical Limitations
- **Catastrophic Guard-Break Double Jeopardy**: In vanilla, failing a block check due to stagger overflow denies the defender any partial damage absorption. A player holding a heavy iron tower shield who is hit by a blow $1$ damage point over their stagger threshold takes 100% of the raw unmitigated damage to their HP as if they were standing completely unprotected.
- **The Tower Shield Paradox**: Because Tower Shields cannot parry, they cannot inflict the staggered state on attacking enemies. Consequently, enemies never receive the $2.0\times$ stagger damage vulnerability bonus from a Tower Shield user. Combined with the steep $-20\%$ movement speed penalty and heavy stamina drain on successive hits, Tower Shields are mathematically inferior to bucklers and round shields in almost every PvE encounter.
- **Binary Flat $180^\circ$ Hemisphere**: Any attack arriving between $-90^\circ$ and $+90^\circ$ relative to the player's facing direction receives 100% block efficiency. There is no graduated deflection curve based on contact angle $\theta = \arccos(\hat{d}_{\text{hit}} \cdot \hat{f}_{\text{player}})$.
- **Zero Offensive Bash Archetypes**: Shields lack dedicated melee attack combos or shield-slam utility. While bucklers excel as passive parry triggers, tower shields lack any active kinetic role in formation fighting or crowd control.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **Make Tower Shields Great Again** | [FactoriaTeam](https://thunderstore.io/c/valheim/p/FactoriaTeam/Make_Tower_Shields_Great_Again/) | Tower shield stat buff & knockback damage | Grants tower shields passive elemental/pierce resistances and retaliatory knockback on block. | Hardcoded prefab stat mutator; does not fix underlying guard-break damage leakage or add active bash abilities. |
| **ShieldBalance** | [HotdogKnights](https://thunderstore.io/c/valheim/p/HotdogKnights/ShieldBalance/) | Guard break leakage mitigation | Intercepts `BlockAttack` so partial damage is absorbed even when the player's guard breaks. | Surgical and effective patch for the leakage bug, but does not address parry mechanics or shield archetypes. |
| **PPR — Perfect Parry & Reflect** | [LJS](https://thunderstore.io/c/valheim/p/LJS/PPR_Perfect_Parry_And_Reflect/) | Micro-timed perfect parry & projectile reflection | Adds tight iframe parrying and bounces arrows/spells back toward attackers. | High-fantasy arcade mechanics; does not address tower shield utility or directional shield facing. |
| **Parry Rebalanced for Very Hard** | [ScottDark](https://thunderstore.io/c/valheim/p/ScottDark/Parry_Rebalanced_for_Very_Hard/) | World difficulty parry calculation fix | Normalizes enemy parry stagger thresholds on Hard/Very Hard difficulty settings. | Focused strictly on world slider difficulty math rather than core shield architecture. |
| **ConfigurableParrying** | [localcc](https://thunderstore.io/c/valheim/p/localcc/ConfigurableParrying/) | Configurable parry window slider | Exposes vanilla $0.25$s parry timer to configuration files. | Simple scalar patch; does not alter blocking curves or add new mechanics. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Retaining partial armor mitigation upon guard-break/stagger (*ShieldBalance*).
- Stat buffs, retaliation knockback, and elemental resistance injection for tower shields (*Make Tower Shields Great Again*).
- Projectile deflection upon parry (*PPR*).

### Open Architectural White Space
- **Graduated Angle-of-Incidence Block Mitigation**:
  - Replacing the binary `Dot > 0f` check with a continuous trigonometric curve: $\text{BlockPower}_{\text{eff}} = \text{BlockPower} \times \cos^n(\theta_{\text{incident}})$. Hits directly on the shield centerline absorb 100% force, while glancing impacts at $75^\circ$ suffer deflection leakage, rewarding active crosshair tracking.
- **Active Tower Shield Stance & Phalanx Bash**:
  - Granting Tower Shields an active alternate attack ($M_2 + M_1$): a forward kinetic shield-bash that consumes stamina to inflict heavy blunt stagger damage and knockback in a $3$m cone, transforming tower shields into frontline crowd-control weapons.
- **Braced Defense Stance**:
  - Implementing an immobile "Brace" stance for Tower Shields: holding block while crouched locks player movement completely but increases effective block armor by $+100\%$, reduces stagger build-up by $75\%$, and protects behind-standing allies against ranged projectiles.
- **Buckler Critical Riposte Window**:
  - Integrating buckler parries directly with `VikingLib`'s critical strike engine: parrying with a buckler tags the attacker with an exposed weak-point status that grants $+100\%$ critical strike chance for $1.5$ seconds, reinforcing its high-risk, high-reward dueling identity.
- **Shield Wall Formation Bonuses (`VikingAI`)**:
  - When players and tamed NPC companions stand within $2$m of each other with shields raised, applying a stacking passive defense aura that reduces block stamina consumption by $10\%$ per adjacent ally (up to $40\%$).
