# Valheim Research Dossier: Dvergr Rogues, Guardstones & Mistlands Resource Warfare

## 1. System Overview
With the Mistlands update, Valheim introduced its first civilized, non-hostile faction of autonomous humanoid inhabitants: the **Dvergr** (Dwarves). Inhabiting carved black marble outposts, harbors, and excavation towers, Dvergr populations comprise three combat specializations: Arbalest Rogues, Pyromancer Fire Mages, and Cryomancer Frost Shamans. The faction serves as an environmental ally against the horrors of the Mistlands (Seekers, Ticks, Gjalls) while guarding the essential technological catalyst for magical progression: **Dvergr Component Crates** containing the Dvergr Extractors needed for Sap extraction (`SapCollector.cs`).

However, the faction mechanics are governed by a severe moral and architectural paradox: because extractors cannot be traded, bartered, or earned through quests, players are forced into an awkward moral corner—either slaughtering their friendly dwarven hosts to plunder their crates, or exploiting enemy AI by luring destructive Gjalls into the tower to destroy the ward indirectly.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Dvergr settlement dynamics are driven across four interconnected subsystems:

1. **`dverger_guardstone` & `PrivateArea.cs`**:
   - Dvergr outposts are protected by a central beacon (`dverger_guardstone`) possessing `PrivateArea`:
     ```csharp
     m_radius = 32f;
     m_ownerFaction = Character.Faction.Dvergr;
     m_enabledByDefault = true;
     ```
   - All surrounding structural pieces (black marble walls, lantern poles, component crates) assign `triggerPrivateArea = 1`.
   - If a player damages any piece or chest within the $32$m radius, the guardstone flashes violently (`m_flashEffect`) and broadcasts an immediate hostility alert to all nearby NPCs belonging to `Character.Faction.Dvergr`.

2. **The "Extractor Theft" Gate**:
   - The Dvergr Extractor is locked inside `TreasureChest_dvergrtower`.
   - Players cannot open the crate while the ward is active (`$piece_noaccess`).
   - Breaking the crate with an iron sledgehammer or pickaxe immediately turns every Dvergr within rendering distance permanently hostile.

3. **`SapCollector.cs` (Yggdrasil Root Siphoning)**:
   - Built on exposed Yggdrasil Roots (`ResourceRoot.cs`) using the stolen Dvergr Extractor.
   - Siphons root sap over time (`m_secPerUnit = 10f`) into refined Eitr raw material.
   - Accumulates up to a hard capacity cap of $4$ sap (`m_maxLevel = 4`). If roots are drained continuously, their regeneration rate slows (`m_drainingSlowText`).

4. **Permanent Extinction (Zero Respawning)**:
   - Dvergr spawned at world locations (Dvergr Town, Excavation Site, Tower Ruins) are non-respawning static entities (`Location.cs`).
   - When a Dvergr outpost is overwhelmed by Seeker swarms or slaughtered by players, **the settlement remains a barren, lifeless ruin forever**.

### Technical Limitations
- **The "Gjall-Kiting" Exploitation Loop**: Because players do not want to fight friendly Dvergr mages directly, the optimal meta-strategy is kiting a wild Gjall to the Dvergr tower. The Gjall's fireball AoE destroys the guardstone and crates without assigning player attacker attribution, allowing players to scoop up extractors while remaining friendly.
- **Absence of Dvergr Trade or Currency**: Despite carrying gold pouches, Dvergr merchants do not exist. Players cannot purchase Dvergr Extractors, Black Core batteries, or Arbalest bolts using gold coins, mead, or raw food.
- **Zero Mercenary Hiring or Formation Marching**: Players cannot hire surviving Dvergr rogues or mages to accompany them into Infested Mines or guard player longhouses.
- **Accidental Aggro Irreversibility**: In chaotic Mistlands battles where players help Dvergr fight Seekers, a single stray arrow or swing that clips a wooden door instantly turns the entire dwarf garrison permanently hostile with zero apology or de-escalation mechanics.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **PeacefulDvergr** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/PeacefulDvergr/) | Disables ward hostility triggers | Prevents Dvergr from becoming hostile when players open component crates or damage walls. | Removes all tension and consequence; turns dwarven forts into free loot grab-bags. |
| **HireDvergr** | [Marlthon](https://thunderstore.io/c/valheim/p/Marlthon/HireDvergr/) | Gold-based mercenary hiring system | Allows hiring nearby Dvergr warriors and mages as bodyguard companions using gold coins. | Focuses on follower AI; does not overhaul Dvergr trade, extractor diplomacy, or outpost rebuilding. |
| **DvergrPeace** | [Azumatt](https://thunderstore.io/c/valheim/p/Azumatt/DvergrPeace/) | Forgiveness timer for friendly fire | Dvergr forgive accidental player hits after a configurable combat cooldown. | Solves combat friendly-fire accidents cleanly; leaves extractor theft dilemmas unaddressed. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Forgiving accidental friendly-fire combat hits (*DvergrPeace*).
- Hiring Dvergr mercenaries with gold coins (*HireDvergr*).
- Disabling extractor crate theft aggro (*PeacefulDvergr*).

### Open Architectural White Space
- **Diplomatic Barter & Extractor Trade Contracts**:
  - Introducing a formal Dvergr Quartermaster NPC: players can legally purchase Dvergr Extractors and Black Marble building pieces by trading luxury goods (e.g. 500 gold coins + 10 Blood Meads + 5 Serpent Meat stews), eliminating the forced slaughter trope.
- **Outpost Reconstruction & Reinforcement Quests**:
  - Helping surviving Dvergr fortify damaged towers: repairing broken walls with the hammer and delivering black marble blocks triggers a reinforcement event where dwarven masons rebuild ballistas and repopulate fallen soldiers.
- **Dvergr Mercenary Squad Tactics (`VikingAI`)**:
  - Hiring a fire mage and arbalest rogue team to delve into Infested Mines: mages provide active frost shielding and illuminating light lanterns while rogues pick off Brood swarms from elevation.
- **Autonomous Sap Pipeline Networks**:
  - Upgrading Sap Collectors with copper pipe routing that directs siphoned sap directly into barrels or nearby Eitr refineries, bypassing the 4-unit manual collection limit.
