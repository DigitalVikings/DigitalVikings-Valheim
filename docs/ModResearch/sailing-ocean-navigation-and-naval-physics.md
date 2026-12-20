# Valheim Research Dossier: Sailing, Ocean Navigation & Naval Physics

## 1. System Overview
Maritime seafaring lies at the very heart of the Viking fantasy in Valheim. Because world maps are generated as sprawling archipelagos separated by stormy oceans, naval voyages are essential for transporting un-teleportable metal ores (Copper, Tin, Iron, Silver, Black Metal) and exploring distant biomes. Navigational physics are governed through `Ship.cs`, `ShipControlls.cs`, `WaterVolume.cs`, and `EnvMan.cs`.

The sailing system implements realistic buoyant waterline tracking, dynamic sailcloth animation (`MagicaCloth`), wind direction vector alignment, and progressive speed gears (Paddle, Half-Sail, Full-Sail). However, maritime gameplay is plagued by severe technical and cooperative limitations: ships cannot be anchored or safely moored (causing them to drift out to sea or smash against docks until destroyed by collision wear), only a single player operates the ship while crew members stand idle, Viking longships feature zero interactive oar banks, and sails suffer zero structural stress or cloth tears during violent ocean storms.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Naval mechanics in Valheim are driven primarily through `Ship.cs`:

1. **Buoyancy & Hydrodynamics**:
   - Evaluated across multiple sample points (`m_previousCenter`, `m_previousLeft`, `m_previousRight`, `m_previousForward`, `m_previousBack`) querying `WaterVolume`.
   - The ship's `Rigidbody` applies upward buoyant force scaled by submerged depth (`m_force`, `m_forceDistance`) and damps angular rocking (`m_damping`, `m_angularDamping`).

2. **Wind Aerodynamics & Speed Gears**:
   - `Ship.Speed` defines 5 discrete states: `Stop`, `Back`, `Slow` (manual rudder paddling at $1$ m/s), `Half` (reefed sail), and `Full` (unfurled sail).
   - Wind force is calculated from the angle between `EnvMan.instance.GetWindDir()` and `base.transform.forward`. Sailing within a forward $90^\circ$ dead zone provides zero sail propulsion, forcing the player to drop to paddle speed or activate the Forsaken power of Moder (`IsWindControllActive()`).
   - Sail cloth simulation uses `MagicaCloth` to procedurally billow based on apparent wind velocity and gear setting (`m_sailBlendWeightCurve`).

3. **Collision & Hull Degradation (`WearNTear.cs`)**:
   - Hitting ground obstacles or high wave crests applies kinetic damage:
     ```csharp
     if (linearVelocity > m_minWaterImpactForce) {
         m_destructible.Damage(new HitData { m_damage = { m_blunt = m_waterImpactDamage } });
     }
     ```
   - Capsizing triggers continuous inverted crushing damage (`m_upsideDownDmg = 20f` per second).
   - In Ashlands, non-resistant ships take continuous thermal damage (`m_ashlandsDmgTimer`).
   - Upon destruction, floating cargo crates (`m_floating`) spawn holding the ship's inventory and fractional resource recovery pieces.

### Technical Limitations
- **Total Absence of Anchors or Mooring Ropes**: Vanilla ships possess no physical anchor mechanism. Leaving a longship near a shore or wooden pier exposes it to relentless wave bobbing, bouncing the hull repeatedly against docks until `WearNTear` destroys the ship, or allowing offshore ocean currents to slowly drift it kilometers away.
- **Single-Operator Crew Boredom**: Only one player can interact with `ShipControlls`. In multiplayer crews of 4 to 10 Vikings, every passenger is reduced to a passive spectator holding onto a mast spar, with no mechanical influence over navigation, sail trim, or ship speed.
- **Absence of Historical Norse Oar Banks**: Historical Viking drakkars and knarrs were powered by banks of 16 to 32 rowers during headwinds or calm seas. In Valheim, paddling is executed solely by the solo helmsman wiggling a tiny stern sweep rudder, creeping forward at an agonizing crawl.
- **Storm-Immune Rigging**: Sailing with full canvas deployed directly into a howling gale or sea serpent tempest incurs zero mechanical penalty to the mast, rigging, or sail cloth. Players never need to reef sails to prevent capsizing.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **BoatAnchor** | [KalellModding](https://thunderstore.io/c/valheim/p/KalellModding/BoatAnchor/) | Interactive hotkey boat anchor | Drops an anchor that locks the vessel's XZ horizontal coordinates while allowing natural wave pitch/heave. | Minimalist script-only fix; lacks physical anchor chains, winch pieces, or weight-based depth limits. |
| **AllHandsOnboard** | [SomeName](https://thunderstore.io/c/valheim/p/SomeName/AllHandsOnboard/) | Multiplayer rowing rhythm minigame & oars | Adds physical oar benches for passengers, synchronized rowing rhythm bonuses, and HUD feedback. | Focuses on active player rowing; does not integrate with NPC companion rowing (`VikingAI`) or dock mooring ropes. |
| **ValheimRAFT** | [zolantris / team0](https://thunderstore.io/c/valheim/p/team0/ValheimRAFT/) | Full custom ship construction & mobile bases | Enables building fully customized ships piece-by-piece with custom sails, anchors, and onboard rooms. | Highly complex physics override; prone to multiplayer sync issues and conflicts with vanilla ship prefabs. |
| **BoatAdditions** | [blacks7ar](https://thunderstore.io/c/valheim/p/blacks7ar/BoatAdditions/) | New ships, night lanterns & anchors | Adds several historical boat types with integrated anchors and mountable lanterns. | Content pack adding new vessels rather than systemically upgrading vanilla Karve and Longship mechanics. |
| **OceanAdventures** | [Rollstuhltreter](https://thunderstore.io/c/valheim/p/Rollstuhltreter/OceanAdventures/) | Sea encounters, wrecks & voyages | Introduces dynamic maritime events, castaways, and smuggler encounters. | Focuses on world encounters rather than vessel navigation physics, oar banks, or mooring loops. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Horizontal XZ position locking via hotkey anchors (*BoatAnchor*, *BoatAdditions*).
- Interactive multi-crew oar rowing minigames (*AllHandsOnboard*).
- Modular custom vessel construction (*ValheimRAFT*).

### Open Architectural White Space
- **Physical Mooring Cleats & Pier Bollards**:
  - Replacing magical coordinate-locking anchors with diegetic mooring ropes: crafting wooden bollards on docks and throwing tie-off lines from the bow/stern, holding the vessel securely against piers with soft spring damping to prevent collision damage.
- **Autonomous Settlement NPC Rowers (`VikingAI`)**:
  - Allowing tamed companions, mercenaries, or settlement thralls to man longship oar stations: rowers automatically stroke in rhythm during calms or headwinds, scaling ship paddle speed from $1$ m/s up to $6$ m/s based on crew count.
- **Dynamic Rigging Stress & Sail Reefing in Storms**:
  - Introducing aerodynamic sail stress: during severe ocean gales (`EnvMan.m_windSpeed > 0.8`), sailing under Full Sail strains the mast, causing incremental hull wear and sharp tilting. Reefing to Half-Sail or furling completely stabilizes the vessel.
- **Customizable Gunwale Shields & Lantern Mounts**:
  - Adding snap-points along the gunwales of Karves and Longships for mounting player-crafted Round Shields (diegetically showcasing clan emblems) and brass lanterns to pierce nocturnal ocean fogs.
- **Navigational Sunstone (*Sólarsteinn*) & Sea Charts**:
  - Equipping an optical calcite sunstone crystal to locate the obscured sun during dense ocean fog or storms, restoring wind direction indicators on the HUD.
