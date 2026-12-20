---
name: viking-frameworks
description: Comprehensive guide and API reference for the DigitalVikings foundational libraries: VikingLib (combat damage pipeline, 3-tier math, character stats, weapon profiles, status effects, HitData protocol) and VikingAI (brain pipeline, spatial grid, context steering, smart affordances, sensory perception, NPC simulation). Activate whenever implementing or debugging combat mechanics, damage calculations, weapons, status effects, creature AI, navigation, steering, or NPC behaviors.
---

# DigitalVikings Core Frameworks (VikingLib & VikingAI)

This skill is the definitive developer guide and API manual for building gameplay systems on top of **VikingLib** (`com.digitalvikings.vikinglib`) and **VikingAI** (`com.digitalvikings.vikingai`).

---

## Architecture Navigation & Reference Guides

Detailed technical specifications and code examples are organized into modular reference files:

### VikingLib (Combat, Math, Stats, Status Effects)
- [**Combat Pipeline & 3-Tier Math**](references/combat_pipeline.md): The 6-phase `DamagePipeline`, Flat / Additive % / Multiplier formulas, and telemetry trace.
- [**Character Stats & Modifiers**](references/character_stats.md): `CharacterStatManager`, tokenized stats, Dual-Space architecture, and asymptotic efficiency engine.
- [**Status Effects & Multi-Slice**](references/status_effects.md): Multi-slice architecture, independent duration timers, shortest-deadline-first absorption shields, and canonical status effects.
- [**Weapon Profiles & Combos**](references/weapon_profiles.md): `WeaponAttackProfile`, attack step modifiers, combo keys, and custom weapon archetypes.
- [**HitData Protocol & Networking**](references/hitdata_protocol.md): Binary serialization schema, magic header `0x564B4C42`, stream rewinding, and RPC propagation.
- [**Defense & Armor Mitigation**](references/defense_mitigation.md): `EntityDefenseData`, piecewise armor calculations, continuous resistances, and non-character destructibles.
- [**Skill System & Event Contracts**](references/skill_system.md): Isolating native skill channels, custom perk systems, and canceling vanilla death penalties.

### VikingAI (Tactics, Navigation, Steering, NPCs)
- [**AI Brain Pipeline & Tactics**](references/ai_pipeline.md): Single-winner `BrainPipeline`, `IAIBrainModule`, sensory perception, and combat pack tokens.
- [**Navigation & Context Steering**](references/navigation_steering.md): `NavGraphManager`, `SteeringPipeline`, `ISteeringContributor`, and combat strafing.
- [**Spatial Grid & Smart Affordances**](references/spatial_and_affordances.md): `SpatialCharacterGrid`, `PieceRegistry`, and `AffordanceRegistry` slot reservations.
- [**NPC Simulation & Equipment**](references/npc_simulation.md): `AgentProfileRegistry`, `NpcEquipmentController`, `VirtualAgentDirector`, and settlement roles.
