# DigitalVikings Framework Invariants (VikingLib & VikingAI)

When developing, refactoring, or building downstream mods on top of **VikingLib** (`com.digitalvikings.vikinglib`) or **VikingAI** (`com.digitalvikings.vikingai`), follow these strict architectural invariants:

---

## 1. Strict Framework Orthogonality
- **Zero Cross-Dependency**: `VikingAI` must never take a compile-time or runtime dependency on `VikingLib`, and `VikingLib` must never depend on `VikingAI`.
- Downstream gameplay mods consuming both bridge them via `VikingAI`'s open interfaces (`ITargetScorer`, `INavTraversalRule`, `ISteeringContributor`, `IAIBrainModule`, `IAffordanceProvider`).

---

## 2. VikingLib Combat & Math Invariants
1. **6-Phase Damage Pipeline**: All damage calculations strictly flow through `DamagePipeline` (`PreCheck` -> `AttackerModifiers` -> `TargetDefenses` -> `Mitigation` -> `Execution` -> `PostHitProcs`).
2. **3-Tier Mathematical Modifier Precedence**:
   - Tier 1 (Flat): `ctx.AddFlat(amount, source, type)`
   - Tier 2 (Additive %): `ctx.AddIncreasedPercent(percent, source, type)`
   - Tier 3 (Compounding Multipliers): `ctx.AddMultiplier(factor, source, type)`
   $$\text{Final Damage} = (\text{Base} + \sum \text{Flat}) \times \max(0, 1 + \sum \text{Increased\%}) \times \prod \text{Multipliers}$$
3. **Pristine Native Fields on `HitData`**: Never hijack native fields (`m_radius`, `m_weakSpot`, `m_toolTier`). Store metadata in `WeaponAttackInfo` and serialize via `HitDataSerializationPatch` (magic marker `0x564B4C42`).
4. **Binary Protocol Stream Safety**: Always check stream bounds (`pkg.GetPos() + 4 <= pkg.Size()`) and rewind on unrecognized non-zero magic.
5. **Multi-Slice Status Effects**: Use `StatusEffectBuilder.AsMultiSlice` and `StatusEffectSlice`. Deplete barriers shortest-duration-first. Validate `EntityDefenseRegistry.CanBleed` before applying bleed.
6. **Proc Cooldown & Reflection**: Use `ProcCooldownManager.TryTrigger`. Reflect damage via `DamagePipeline.ReflectDamage` (tagged with `DamageFlags.IsReflected` to prevent recursive loops).

---

## 3. VikingAI Navigation, Tactics & NPC Invariants
1. **Single-Winner `BrainPipeline` (Zero Double-Pathing)**: Never patch `MonsterAI.UpdateAI` with ad-hoc Postfixes that issue competing `MoveTo` calls. Implement states as `IAIBrainModule`. When utility wins, skip default movement so only one locomotion command runs per tick.
2. **Spatial Grid & `PieceRegistry` Queries**: Never call `Physics.OverlapSphere*` or `FindObjectsOfType*` for entity discovery. Query `SpatialCharacterGrid.QueryRadius` for characters and `PieceRegistry` for interactive world pieces.
3. **Smart Affordance Slot Reservation**: Before interacting with stations, claim slots via `AffordanceRegistry.TryReserve(target, agent)` and release via `ReleaseReservation`.
4. **Decoupled Strafing & Context Steering**: Register custom steering forces via `SteeringPipeline.RegisterContributor`. Lock target facing during strafing via `LocomotionPatches.ActiveLookDirOverride` inside a `try / finally` block.
5. **Vanilla-Equivalence Baseline**: Wild vanilla creatures default to vanilla tactics unless opted in via `ModConfig` or registered `AgentBehaviorProfile`.

