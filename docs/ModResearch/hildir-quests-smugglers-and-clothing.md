# Valheim Research Dossier: Hildir's Quests, Bounties & Outlaw Micro-Dungeons

## 1. System Overview
With the *Hildir's Request* update, Valheim introduced its first structured questing and NPC contract system. Anchored around the wandering merchant **Hildir** (Haldor's sister located in Meadows clearings), the loop combines map wayfinding, sealed brass treasure retrieval, and bespoke mini-boss encounters inside targeted micro-dungeons: **Brenna** in the Smoldering Tomb (Black Forest), **Geirrhafa** in the Howling Cavern (Mountain), and **Zil & Thungr** in the Sealed Tower (Plains).

While this content update successfully injected human narrative and dynamic boss mechanics outside the core Forsaken progression, the architecture remains rigidly one-and-done: once the three brass chests are returned, Hildir’s camp becomes completely static, the reward pool is restricted strictly to cosmetic vanity garments with negligible survival value, and the engine lacks any dynamic bounty generation, merchant smuggling operations, or recurring mercenary contracts.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Hildir’s progression is governed across four subsystems:

1. **`Trader.cs` Quest Key Tracking**:
   - Interacting with Hildir queries world state for global keys (`hildir1`, `hildir2`, `hildir3`).
   - Hildir reads the player's map table to pinpoint micro-dungeon locations across the seed.
   - Returning each sealed brass chest (`HildirChest1`, `HildirChest2`, `HildirChest3`) unlocks higher tier inventory categories in Hildir's shop (`StoreGui.cs`) and unlocks the buildable Barber Station.

2. **Micro-Dungeons & Boss Mechanics (`DungeonGenerator.cs` & `MonsterAI`)**:
   - **Smoldering Tomb**: A compact skeleton crypt featuring *Brenna*, a flame-wreathed skeleton warrior who hurls fiery cinder projectiles.
   - **Howling Cavern**: A vertical frost cave housing *Geirrhafa*, an agile fenring shaman who channels freezing frost-breath storms.
   - **Sealed Tower**: A massive exterior vertical stone fortress in the Plains, featuring *Zil* (a fireball-slinging goblin shaman) riding atop *Thungr* (a massive brute with crushing AoE sweeps).

3. **Vanity Garment Attributes (`ItemDrop.ItemData.m_shared`)**:
   - Rewards consist of tunics, dresses, cloaks, and hats.
   - Garments provide only $1$ Armor point, negligible cold resistance, and modest stamina reduction for farming or sprinting (e.g. $-8\%$ run stamina).
   - In late-game biomes (Mistlands, Ashlands), vanity clothing is completely unviable for open-world exploration.

### Technical Limitations
- **Server-Wide One-and-Done Exhaustion**: When a single player on a multiplayer server clears the Sealed Tower and delivers the brass chest to Hildir, the quest is permanently completed globally. Other server members who did not participate miss the quest narrative and boss encounter entirely.
- **Complete Stagnation Post-Delivery**: After returning all three chests, Hildir offers zero ongoing dialogue, recurring contracts, or merchant missions. Her camp remains an inert cosmetic boutique for the remainder of the world's lifecycle.
- **Cosmetic Disconnection from Core Survival**: The vanity clothes are effectively novelties worn only inside player longhouses. They lack any integration with stealth camouflage, heat mitigation in Ashlands, or charisma trading discounts with Haldor.
- **Absence of Procedural Bounty Contracts**: The engine lacks an autonomous bounty framework that can dynamically task players with hunting elite 2-star roaming outlaws or clearing infested ruins for gold and rare materials.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **HildirsQuest** | [Smoothbrain](https://thunderstore.io/c/valheim/p/Smoothbrain/HildirsQuest/) | Per-player quest tracking & multi-drops | Decouples Hildir quest keys from global server state so each player can complete the quest independently. | Surgical multiplayer synchronization fix; does not add new recurring contracts or bounties. |
| **HaldorBounties** | [ProfMags](https://thunderstore.io/c/valheim/p/ProfMags/HaldorBounties/) | Rotating daily trader bounty board | Adds daily monster hunting contracts to the trader UI with tiered rewards and biome gating. | Excellent contract framework; focused on Haldor rather than expanding Hildir's micro-dungeons or smuggling lore. |
| **Bounties** | [Digitalroot](https://thunderstore.io/c/valheim/p/Digitalroot/Bounties/) | Massive contract suite for Epic Loot | Generates hundreds of mob and mini-boss contracts across all world biomes. | High-fantasy RPG framework tied heavily to *Epic Loot*; diverges from grounded Norse expedition themes. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Per-player quest isolation on dedicated servers (*HildirsQuest*).
- Procedural daily monster hunting bounties (*HaldorBounties*, *Bounties*).
- Tiered mercenary rewards and contract difficulty gating (*HaldorBounties*).

### Open Architectural White Space
- **Smuggler Contraband & Merchant Caravans (`VikingAI`)**:
  - Transforming Hildir into an active black-market smuggler: taking contraband cargo runs (e.g., carrying un-refined Dwarven Dvergr relics or rare meads) across stormy seas to designated hidden coves to earn black coins (*Silfr*).
- **Dynamic Outlaw Hideouts & Rogue Viking Warbands (`VikingFoes` / `VikingFactions`)**:
  - Procedurally generating renegade Viking outlaw camps in the Black Forest and Plains: rogue human NPCs who wield bows, shields, and axes, offering high-tier bounty targets that drop stolen trade goods.
- **Camouflage & Social Disguise in Vanity Clothes**:
  - Granting functional mechanical roles to Hildir's clothing:
    - *Commoner Tunics*: reduce predator aggro radius by $25\%$ when tending farm crops.
    - *Noble Cloaks*: grant a $+15\%$ purchase discount at Haldor's shop and unlock unique dialogue options.
    - *Outlaw Hoods*: suppress name tags and map markers in PvP multiplayer servers.
- **Micro-Dungeon Infestation Replays**:
  - After delivering the initial chests, Hildir's micro-dungeons (Smoldering Tomb, Sealed Tower) periodically becoming re-infested by new outlaw warlords, offering repeatable high-challenge end-game assault encounters.
