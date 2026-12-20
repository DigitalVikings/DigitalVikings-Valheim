# Runestones, Lore Delivery, Inscriptions & Vegvisir in Valheim

## 1. System Overview

Environmental narrative, worldbuilding, and mythological wayfinding in *Valheim* are delivered primarily through monolith stones and ancient runic carvings (`RuneStone.cs`). Runestones serve two distinct structural purposes: atmospheric lore delivery (recording the historical journals, poetry, warnings, and burial elegies of previous fallen Vikings who traversed the Tenth World before the player) and the **Vegvisir** ("Wayfinder") runestones that unveil the coordinates of hidden boss altars on the player's map.

Interacting with a runestone displays an illuminated Norse rune modal (`TextViewer.instance.ShowText`), registers the text entry in the player’s personal compendium journal (`Player.AddKnownText`), and—in the case of Vegvisir stones—triggers global location discovery (`Game.DiscoverClosestLocation`), placing an immutable boss pin onto the world minimap.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Runestones and narrative wayfinding are orchestrated by the following components:
- **`RuneStone.cs`**: The interactive MonoBehaviour attached to carved stone prefabs:
  - Supports static text fields (`m_topic`, `m_label`, `m_text`) or randomized seed-stable selections (`m_randomTexts` via `GetRandomText()`).
  - Wayfinding Discovery:
    ```csharp
    if (!string.IsNullOrEmpty(m_locationName)) {
        Game.instance.DiscoverClosestLocation(m_locationName, base.transform.position, m_pinName, (int)m_pinType, m_showMap);
    }
    ```
    Queries the world's pre-generated location database (`ZoneSystem.m_locationInstances`) to find the nearest boss altar matching `m_locationName`, permanently placing a map pin at those exact coordinates.
  - Lore Persistence: Calls `player.AddKnownText(label, text)`, appending the reading to `Player.m_knownTexts` dictionary (serialized in `Player.Save`).
- **`TextViewer.cs`**: The full-screen UI dialog displaying runic inscriptions in styled Norse typography with audio clatter effects.
- **`BossStone.cs`**: Attaches to sacrificial stones at world origin, triggering dream cinematics (`CinematicsManager.SetDreamCinematic`) when boss heads are mounted.

### Technical Limitations & Observed Behaviors
1. **The Instant GPS Vegvisir Dilemma**:
   - Interacting with a Vegvisir runestone instantly places an omniscient GPS marker on the minimap pointing directly to the boss altar 3,000–5,000 meters away across oceans.
   - This bypasses all navigational deduction, landmarks, or poetic orientation; exploration immediately devolves into straight-line sailing toward the 2D map pin.
2. **Zero Inscription Crafting by Players**:
   - In vanilla, players cannot carve their own runestones. Commemorating fallen clan members, marking treacherous mountain trails, or leaving inscribed warning tablets near troll caves is impossible outside placing wooden text signs on sticks.
3. **Buried Compendium Isolation**:
   - Texts logged into `Player.m_knownTexts` are relegated to a buried sub-tab in the inventory menu. Entries lack geographic coordinates, dates of discovery, or interactive map links.
4. **Read-Once Monotony**:
   - Once read, standard lore runestones offer zero mechanical utility, gameplay buffs, or recurring interaction. They become inert background static in the landscape.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Custom Vegvisir](https://thunderstore.io/c/valheim/p/Allegiant_Games/Custom_Vegvisir/)** | *Allegiant_Games* | Configurable colored Runestones/Vegvisirs displaying custom lore and placing custom map pins for modded landmarks and dungeons. | Configuration patch on `RuneStone.Interact`. |
| **[UsefulRunestones](https://thunderstore.io/c/valheim/p/sighsorry/UsefulRunestones/)** | *sighsorry* | Grants dynamic exploration rewards: pinless runestones reveal weighted world pins, and Vegvisirs grant temporary biome status effect buffs upon reading. | Harmony patch intercepting `RuneStone.Interact`. |
| **[VegvisirCompass](https://thunderstore.io/c/valheim/p/Mushroom_Vikings/VegvisirCompass/)** | *Mushroom_Vikings* | Restructures Vegvisirs for No-Map playstyles by looting a consumable directional magnetic compass rather than stamping a map pin. | Custom item prefab and `RuneStone` drop override. |
| **[VegvisirDirections](https://thunderstore.io/c/valheim/p/TwentyOneZ/VegvisirDirections/)** | *TwentyOneZ* | Eliminates map pins entirely: physically rotates the player's camera to face the exact angular azimuth of the boss altar upon interaction. | Camera rotation patch on `RuneStone.Interact`. |
| **[Venture No Vegvisir Hints](https://thunderstore.io/c/valheim/p/VentureValheim/Venture_No_Vegvisir_Hints/)** | *VentureValheim* | Disables the minimap pin generation on boss Vegvisirs for hardcore manual exploration. | Prefix patch on `Game.DiscoverClosestLocation`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Diegetic Compass / Azimuth Guidance**: Solved by *VegvisirCompass* and *VegvisirDirections*, removing GPS map pins.
- **Custom Lore Injection**: Solved by *Custom Vegvisir* for server modpacks.
- **Temporary Runestone Buffs**: Addressed by *sighsorry/UsefulRunestones*.

### Open Technical White Space (Unaddressed)

1. **Player-Carved Monoliths & Memorial Runestones (`VikingEpigraphy`)**:
   - *Current State*: Runestones are purely static procedural world props.
   - *White Space*: Hammer-buildable stone runestones:
     - Players erect stone slabs in settlements or along trails.
     - Interacting with an iron chisel opens an inscription interface allowing players to carve custom Norse epitaphs, clan creeds, or directions.
     - Inscribed stones persist across server reboots via `m_customData` or ZDO string arrays and display glowing red runes at night.

2. **Poetic Norse Stanza Navigation (Riddle Wayfinding)**:
   - *Current State*: Vegvisir stamps an exact dot on the minimap.
   - *White Space*: Procedurally generated poetic riddles:
     - The Vegvisir inscribes a 4-line edda stanza describing landmarks:
       *"Seek the horned beast where the thunder splits the southern pines, beneath the three standing stones where the mist weeps into the bog."*
     - Generates evocative environmental scouting without digital HUD handholding.

3. **Ancestral Attunement & Historical Waypoints**:
   - *Current State*: Reading a runestone adds text to a flat UI list.
   - *White Space*: World-map lore linking:
     - Each discovered runestone marks an unobtrusive ancient glyph on the full-screen map.
     - Hovering over the glyph allows players to re-read the poem or journal entry, reconstructing the journey of previous explorers across the continent.

4. **Runic Ward Inscriptions & Territory Blessings**:
   - *Current State*: Runestones have no defensive or active capabilities.
   - *White Space*: Consecrated runestones:
     - Carving specific runic binding formulas (e.g., Algiz for protection, Sowilo for warmth) onto roadside runestones repels minor wildlife within a 15-meter radius, creating safe roadside travel networks between player towns.
