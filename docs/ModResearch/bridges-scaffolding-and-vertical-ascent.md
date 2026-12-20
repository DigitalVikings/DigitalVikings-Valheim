# Valheim Research Dossier: Bridges, Scaffolding & Vertical Ascent Engineering

## 1. System Overview
Vertical architectural engineering and chasm bridging represent the greatest structural challenges in Valheim base construction. When navigating fjords, glacial canyons, and mountainous terrain, players must span wide geological ravines or hoist heavy cargo up multi-story clifftop strongholds. Handled primarily through `WearNTear.cs`, `Piece.cs`, and `Player.UpdatePlacementGhost`, building physics enforce a color-coded structural integrity hierarchy (Blue/Ground $\to$ Green $\to$ Yellow $\to$ Orange $\to$ Red $\to$ Collapse).

While this load-bearing system produces stunning authentic timber framing, it creates severe structural bottlenecks in vertical logistics: spanning rivers or ocean channels requires sinking stone pillars into deep water where swimming locks the construction hammer, vertical movement is restricted to rigid wooden ladders and stair treads with no rope hoists or mechanical lifts, and constructing tall towers requires erecting massive matrices of disposable wood scaffolding that consume hundreds of core wood logs only to be dismantled.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Bridging and vertical engineering are constrained by three subsystems:

1. **`WearNTear.cs` Structural Graph & Span Limits**:
   - Each piece evaluates distance from a grounded foundation (`m_supports = true`).
   - Material types define max structural integrity:
     - Standard Wood: can extend horizontally $\approx 8$–$10$ meters before snapping.
     - Core Wood: extends horizontally up to $\approx 12$–$14$ meters.
     - Iron-Reinforced Wood: can reach $\approx 24$ meters horizontal cantilever.
   - To cross an ocean strait or deep river wider than $25$ meters, players must construct submerged vertical foundation piers down to the seabed.

2. **The Underwater Construction Barrier (`Player.InWater`)**:
   - When a player wades into water deeper than waist level, the character enters the swimming locomotion state (`m_swim = true`).
   - In the swimming state, **the hammer tool is forcefully unequipped and building actions are disabled**.
   - Placing submerged foundation piers requires tedious hacks: constructing diving ramps to launch the player underwater, raising the ocean floor with a hoe, or placing submerged workbenches.

3. **Vertical Ascent Limitations**:
   - Valheim provides only two vertical ascent pieces: steep wooden ladders ($45^\circ$) and wooden stairs ($26^\circ$).
   - Characters carrying heavy carts cannot climb ladders, and ascending steep stairs with a cart consumes massive stamina while risking backwards cart runaway rolling.

### Technical Limitations
- **The Deep-Water Bridging Dilemma**: Players cannot build bridges across navigable shipping channels without blocking their own Longship masts. Longships require a vertical clearance of at least $10$ to $12$ meters beneath the bridge deck, necessitating towering suspension pillars that exceed standard wood support limits.
- **Absence of Kinetic Drawbridges & Moving Portcullises**: Vanilla Valheim pieces are strictly static rigid meshes. There are no pivoting drawbridges, folding spans, or iron portcullises that can be raised with winches.
- **Zero Mechanical Cargo Lifts or Pulley Hoists**: Raising metal ores from a coastal dock up a $50$-meter sheer cliff to a mountain fortress requires either sprinting up dozens of switchback staircases or carving serpentine road switchbacks for carts.
- **Disposable Scaffolding Waste**: Erecting high cathedral roofs or towering watchtowers requires building temporary wooden lattice towers that clutter the build site and take longer to demolish than the actual fortress took to build.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **DynamicPlatforms Bridges** | [Muji](https://thunderstore.io/c/valheim/p/Muji/DynamicPlatforms_Bridges/) | Moving kinetic bridges (Drawbridges, Fold-up) | Adds functional mechanical drawbridges, double-span bascules, and vertical lifts with smooth physics. | Standalone custom asset suite; requires external configuration and careful piece placement. |
| **DynamicPlatforms Elevators** | [Muji](https://thunderstore.io/c/valheim/p/Muji/DynamicPlatforms_Elevators/) | Functional vertical elevators & lifts | Implements moving lift cabins with custom floor call buttons, collision bounds, and player parenting. | Highly complex script framework; can cause multiplayer desync if clients have high latency. |
| **SimpleElevators** | [blacks7ar](https://thunderstore.io/c/valheim/p/blacks7ar/SimpleElevators/) | Vertical and diagonal moving platforms | Adds compact wooden/iron lifts for vertical towers and steep mountainside transport. | Focuses on passenger transport; lacks integrated cart lock-in clamps or rope winch mechanics. |
| **ValheimFloorPlan** | [RetiredCoders](https://thunderstore.io/c/valheim/p/RetiredCoders/ValheimFloorPlan/) | Scaffold planning & support aids | Displays structural stress heatmaps and generates temporary structural scaffolding frameworks. | Planning and blueprint overlay; does not provide in-game reusable lightweight scaffolding pieces. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Kinetic opening drawbridges and folding bridge spans (*DynamicPlatforms Bridges*).
- Mechanical vertical elevators and clifftop passenger lifts (*DynamicPlatforms Elevators*, *SimpleElevators*).
- Structural load visualization (*ValheimFloorPlan*).

### Open Architectural White Space
- **Diegetic Norse Rope Cranes & Ore Bucket Winches**:
  - Buildable wooden A-frame derrick with an iron winch and woven hemp rope: players place a cargo crate or cart on a coastal loading dock and crank the winch from the clifftop fortress, hoisting $2{,}000$kg of ore directly up the cliff face.
- **Lightweight Reusable Modular Scaffolding Pieces**:
  - Craftable lightweight bamboo/fir scaffolding frames: cost 1 wood each, provide $100\%$ grounding support for building, and can be dismantled in a single keystroke from the ground (triggering an instant chain collapse that returns all materials directly to player inventory).
- **Submerged Pier Construction Floatation Pontoon**:
  - A buildable wooden work-raft (*caisson*) that can be moored in deep water: walking on the raft allows full building hammer usage and extends placement reach downwards into deep water, allowing players to sink stone bridge pilings to the seabed cleanly without diving exploits.
- **Drawbridge Winches with Pulley Counterweights**:
  - Adding a hinged wooden drawbridge piece that connects to an iron crank wheel: turning the wheel raises the bridge deck to let Longship masts pass beneath, while severing the connection drops the bridge shut during raids.
- **Suspension Bridges with Tension Cables**:
  - Introducing heavy iron braided cables that anchor into clifftop rock faces, transferring horizontal tension and allowing ultra-wide $40$m bridge spans across chasms without intermediate vertical pillars.
