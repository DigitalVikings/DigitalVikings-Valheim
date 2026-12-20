# Valheim Research Dossier: Ashlands Siege Weapons, Catapults & Fortress Assault

## 1. System Overview
With the Ashlands update, Valheim introduced heavy field siege warfare mechanics to crack impenetrable Charred Fortresses (*Fornbiorg*). Unlike earlier world biomes where structures could be chipped down with pickaxes or iron sledgehammers, Charred Fortress fortifications feature massive structural health pools ($6{,}000$ HP), minimum tool tier restrictions (`m_minToolTier = 5`), and universal resistance profiles to conventional infantry weaponry. To overcome these bastions, the engine implements dedicated kinetic siege systems: the buildable wheeled **Catapult** (`Catapult.cs`) and the engine-driven **Battering Ram** (`SiegeMachine.cs`), alongside automated defenses such as defensive Ballistas (`Turret.cs`).

Mechanically, siege machines in Valheim bridge multi-physics vehicles (`Vagon.cs`), thermodynamic smelter energy loops (`Smelter.cs`), procedural rotational spring dynamics (`FloatDynamics`), and high-impulse projectile trajectories (`Projectile.cs`). However, vanilla siege implementation suffers from severe locomotion clunkiness, zero directional traverse/elevation aiming controls, lack of multi-crew cooperation, single-stack ammo loading friction, and binary fortress breach dynamics.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Siege machinery in Valheim is divided into two distinct class architectures:

1. **`Catapult.cs`**:
   - **Chassis & Stabilization**: Attached to a cart body (`Vagon`), the catapult uses deployable outrigger legs (`List<Switch> m_legs`) that toggle between mobile cart towing mode and anchored firing mode. Lowering the legs dynamically sets rigidbody mass (`m_legDownMass = 500f`) to prevent recoil displacement.
   - **Ammunition & Chambering**: The arm cup features a `Switch` trigger (`m_loadPoint`). Items dropped or interacted into the cup are captured as `m_loadedItem` with a capacity cap of $1$ (`m_maxLoadStack = 1`). While designed for specialized payload bombs (Grausten boulders, Bile bombs), the system permits firing arbitrary inventory prefabs.
   - **Firing Physics**: Upon release, `m_armDynamics` simulates arm travel via `FloatDynamics` and an animation curve (`m_armAnimationCurve`). At the release point, a `Projectile` is instantiated, inheriting damage from `m_loadedItem.GetDamage()`, assigning `m_hitType = HitData.HitType.Catapult`, and setting velocity from `m_projectileVel` with angular dispersion (`m_randomRotationMin/Max`).
   - **Kinetic Passenger Launching**: Catapults feature character launching logic (`CollectLaunchCharacters` / `LaunchCharacters`). Any `Character` overlapping `m_launchCollectArea` is temporarily parented to `m_arm.transform`, then ejected along `m_forceVector` using `launchCharacter.ForceJump(vector * m_launchForce)`.

2. **`SiegeMachine.cs` (Battering Ram)**:
   - **Engine Hybridization**: Combines a `Smelter` component (`m_engine`) with a `Vagon` chassis. The ram requires combustible fuel to run its internal combustion piston engine.
   - **Oscillation & Piston Stroke**: Governed by an alternating state machine (`AnimPhase.Charging` and `AnimPhase.Firing`). During charging, pistons draw backward along `Vector3.back * m_chargeOffsetDistance` driven by `FloatDynamics`. Upon reaching `m_hitDelay`, `m_firingTimer` fires, instantly pulsing an active collision box (`m_aoe.SetActive(true)` for $0.05$ seconds) and triggering `m_punchEffect`.
   - **Towing Requirement**: `m_enabledWhenAttached = true` halts the engine unless actively hitched to a player harness (`m_wagon.IsAttached()`).

3. **Fortress Defense Topology (`WearNTear.cs`)**:
   - `Ashlands_Fortress_Gate_Door` and wall pillars possess $6{,}000$ health, `m_minToolTier = 5`, and assign `m_damages` to `DamageModifier.Resistant` (0.5x) or `DamageModifier.Immune` (0.0x) for blunt, slash, pierce, chop, fire, frost, and lightning, rendering handheld tools ineffective.
   - Gates feature internal self-damaging spike counter-AOEs (`m_damageSelf = 30`) to punish melee attackers.

### Technical Limitations
- **Zero Traverse or Elevation Controls**: The vanilla catapult has zero azimuth (yaw) or elevation (pitch) adjustment mechanisms. Aiming requires unhitching, pushing/re-orienting the heavy wagon chassis manually across rough terrain, re-anchoring legs, and test-firing.
- **Single-Item Reload Friction**: Catapults only accept $1$ projectile per load action (`m_maxLoadStack = 1`). In high-pressure combat surrounded by Charred hordes, players must constantly cycle inventory menus to place individual boulders.
- **Tethered Ram Locomotion Bottlenecks**: The battering ram requires a player to remain continuously hitched to the wagon harness while pulling it forward into a fortress gate. Because `Vagon` physics are heavily penalized by slope angles and ground debris, rams frequently get snagged on rocks or Ashlands lava crust, leaving the towing player completely vulnerable to archers.
- **Binary Wall Collapse Without Debris Breach Physics**: When a wall section breaks, the entire multi-ton stone monolith vanishes into instanced fracture debris, leaving a clean opening. There is no partial structural deformation, scalable breach rubble, or defensive counter-repair under fire.
- **Zero Enemy Anti-Siege Counter-Tactics**: Charred AI enemies lack targeting priority for siege engines; they treat catapults as generic player pieces (`Piece.m_primaryTarget`), failing to execute dedicated sabotage or sortie attacks against siege emplacements.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **Seatapult** | [DFG](https://thunderstore.io/c/valheim/p/DFG/Seatapult/) | Half-sized catapult with manual aiming & ammo chest | Adds azimuth, pitch, and power adjustments via UI; directly links container inventory for ammo. | Script-heavy standalone prefab; does not overhaul vanilla Ashlands catapult mechanics or battering rams. |
| **HarpoonLongboat** | [DFG](https://thunderstore.io/c/valheim/p/DFG/HarpoonLongboat/) | Ship-mounted artillery & ballistas | Mounts functional siege weapons and ballistas to naval vessels for amphibious bombardment. | Limited strictly to custom ship prefabs; does not touch fortress siege dynamics or ground vehicle towing. |
| **BatteringRamFix** | [Wringer](https://thunderstore.io/c/valheim/p/Wringer/BatteringRamFix/) | Prefab repair & hammer dismantling fix | Fixes vanilla bug preventing battering rams from being repaired or dismantled with the hammer. | Pure bugfix; does not address autonomous propulsion, aiming, or multi-crew operation. |
| **ReBallista** | [CozySpaceMarmot](https://thunderstore.io/c/valheim/p/CozySpaceMarmot/ReBallista/) | Predictive tracking, anti-friendly fire for ballistas | Solves ballista friendly fire; introduces trajectory leading and micro-homing. | Focused solely on defensive ballistas (`Turret.cs`), ignoring offensive siege engines (catapults and rams). |
| **ValheimFortress** | [MidnightMods](https://thunderstore.io/c/valheim/p/MidnightMods/ValheimFortress/) | Wave-defense siege encounters | Introduces siege defense waves and shrine defense progression. | Modifies world encounter scripts rather than vehicle siege physics and fortress wall breach mechanics. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Added manual angle/power aiming controls for custom player catapults (*Seatapult*).
- Eliminated friendly-fire penalties and added intelligent target tracking on defensive turrets (*ReBallista*).
- Naval artillery integration for offshore bombardments (*HarpoonLongboat*).

### Open Architectural White Space
- **Surgical Vanilla Catapult Traverse & Pitch Controls**:
  - Patching `Catapult.Update` to introduce interactive wheels or hotkeys ($E$ / mouse-wheel) when interacting with the chassis, allowing players to rotate the turntable yaw ($\pm 45^\circ$) and adjust arm tension/elevation without un-anchoring and dragging the vehicle.
- **Integrated Ammo Hopper & Auto-Feeding Logistics**:
  - Allowing catapults to link directly to nearby resource containers or internal 4-slot hoppers, enabling continuous firing rhythms without requiring manual inventory drag-and-drop on every single shot.
- **Multi-Crew Siege Operation**:
  - Decoupling battering ram operation from a single towed harness: enabling multiple players to man side push-bars (sharing mass reduction via `Vagon.m_baseMass / crewCount`) and operating a manual crank to accelerate ram strike frequency.
- **NPC Siege Sapper Tactics (`VikingAI`)**:
  - Allowing tamed thralls or hirelings to man siege engines, load ammo, and tow rams toward marked fortress gates while players provide cover against Charred Marksmen.
- **Dynamic Breach Rubble & Structural Damage States**:
  - Overhauling `WearNTear` destruction on fortress walls to spawn persistent climbable stone rubble mounds instead of instantly clearing empty doorways, creating defensible choke-points that require clearing or mantling.
