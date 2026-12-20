# VikingWeapons Roadmap

**Vision:** The vanilla combat equipment overhaul one-stop-shop in the DigitalVikings suite (melee weapons, shields, bows, crossbows, and potentially staffs), built on top of **VikingLib**.

---

## Phase 1 — Architecture & Cleanup (Current Focus)

- **Equipment Genealogy & Registry (`VikingLib`)**:
  - Open, extensible C# class hierarchy (`ItemArchetype` → `EquippableArchetype` → `WeaponArchetype` / `ShieldArchetype` → concrete families such as `Sword1H`, `Greatsword2H`, `DualAxes`, `FistWeapon`, `TowerShield`, etc.).
  - `VikingLib` owns the canonical vanilla 1.0 equipment wiring (including Ashlands & Deep North), a clean subclassing/registration API for downstream mods, a fallback heuristic for unregistered third-party weapons, and startup coverage warnings.
  - Unlocks archetype-aware `StatConditions` and skill hooks for `VikingSkills` and `VikingLib`.
- **Shared Reversible Prefab & Override Sync (`VikingLib`)**:
  - Central snapshot-and-reapply `ObjectDB` modifier registry plus keyed override layers on `WeaponAttackRegistry` / `EquipmentRegistry`, so *any* runtime-configurable DigitalVikings mod can toggle features or tune values live without restarting or clobbering other mods.
- **VikingWeapons Phase 1 Cleanup**:
  - Re-wire `VikingWeapons` onto `VikingLib`'s equipment families and reversible override layer, cleanly separating **2H Greatswords** (Krom, Slayer), **Dual Axes** (Berserkir Axes), **Dual Knives** (Skoll & Hati), and **Fist/Claw Weapons** from 1H Swords, 2H Battleaxes, 1H Knives, and Bare Unarmed.
  - Remove deprecated keys (`BattleaxeHookDragEnabled`), unused placeholders (`SectionBows` until implemented), and hardcoded default numbers in config descriptions.
- **README Rewrite**:
  - Short, clear, number-free breakdown of how each weapon family stands out from vanilla (leaving exact numbers to in-game tooltips).

---

## Phase 2 — Archetype Depth & Equipment Coverage

- **2H Greatswords** (*Krom*, *Slayer*), **Dual Axes** (*Berserkir Axes*), & **Dual Knives** (*Skoll & Hati*): Deferred until vanilla feel is evaluated (already cleanly separated in `VikingLib`).
- **Fist / Claw Weapons**: Reverted to kick-only; explore replacing the secondary attack with a custom uppercut animation (`.bundle` + runtime clip injection).
- **Bows & Crossbows**: Deferred; audit existing archery and bow-animation mods first to decide what to adapt vs. leave to dedicated mods.
- **Staffs / Magic (Future Evaluation)**: Decide whether vanilla magic weapons belong in scope.

---

## Phase 3 — Game Feel & Sensory Feedback

- **Diegetic Combat Cues** *(Completed)*: Subtle amber blade glow on 1H Swords during the Riposte window and native `fx_crit` on Mace Stagger Executioner (`EnableCombatFeedbackCues`).

---

## Phase 4 — Slope Combat v2 (R&D — Stash Before Any Release)

- **Visual Aim Feedback (Must-Have)**: Pitch the upper body / torso / arms to match the vertical attack direction so the player has clear visual feedback on where swings will land.
- **Ground-Hit Prevention Calibration**: Once visual feedback is in place, tune downward pitch deadzone and ground-graze forgiveness so players stop unexpectedly hitting the dirt.
- **Release Guardrail**: Keep `SlopeCombatPatch` stashed/disabled if shipping a release before v2 is ready.
