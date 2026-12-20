# Research Dossier: Structural Magic & Wards

## 1. System Overview
Structural magic and wards in *Valheim* define stationary objects that establish localized zones of control, protection, or rule alteration. Rather than casting mobile, character-centric spells, this system anchors mechanical influence to physical monuments, totems, and base structures. The native system is embodied by the `guard_stone` (Ward), which creates a 32m radius sphere of access control and damage alerting.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Vanilla warding and localized zone mechanics operate through `PrivateArea.cs`, `EffectArea.cs`, and `Beacon.cs`:

1. **The Ward Piece (`guard_stone`)**:
   - `PrivateArea.cs` manages the native Ward. It registers permitted players via player IDs (`m_permittedPlayers`) stored in its ZDO.
   - When active (`m_enabled`), it defines an interaction radius (default 32m).
   - `PrivateArea.m_allAreas`: Static collection tracking all active wards across loaded sectors.

2. **Access Control & Telemetry**:
   - Blocks unauthorized players from opening doors, chests, or interacting with structures in multiplayer.
   - Triggers visual flash effects and audio alerts (`m_flashEffect`) when structural damage occurs within its sphere.
   - Triggers a loud notification banner when unauthorized players enter the perimeter.

3. **Environmental Areas (`EffectArea.cs`)**:
   - Generic trigger collider component used across pieces (fireplaces for warmth, shelter triggers, ward zones). Applies passive status effects (`SE_Rested`, `Warm`) on characters within its trigger volume.

### Technical Limitations & Observed Behaviors
- **Passive PvP Focus**: The vanilla `PrivateArea` is primarily designed as an anti-griefing / permission boundary for multiplayer PvP servers. In single-player or cooperative PvE, its functionality is largely reduced to flashing when a structure takes damage.
- **Absence of PvE Defensive Utility**: Vanilla wards do not actively repel, debuff, or damage hostile mobs. Mobs attack the ward piece itself or structures within its radius without mechanical penalty.
- **Binary State**: The ward is either active or deactivated; it does not consume fuel or charges, nor does it scale its defensive capabilities based on player progression, resources, or offerings.
- **Fixed Sphere Volumes**: Localized influence relies on simple spherical radial distances (`Vector3.Distance` or spherical trigger colliders), lacking structural propagation (e.g. following room enclosures or connected foundation grids).

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Trade-Offs |
| :--- | :--- | :--- | :--- |
| [**VikingWards**](https://thunderstore.io/c/valheim/p/DigitalVikings/VikingWards/) | *DigitalVikings* | Deity Consecration & Runic Slates | Expands vanilla Wards into runic altars dedicated to 5 Norse Deities (Odin, Thor, Freya, Njord, Heimdall). Features 5-tier material offerings, interactive slate UI (`WardSlateDialog`), scalable aura radii (16m to 64m), and full `VikingLib` 3-tier stat integration. |
| [**WardIsLove**](https://valheim.hexium.gg/mods/Azumatt/WardIsLove) | *Azumatt* | Comprehensive Ward Overhaul | Overhauls the vanilla ward with extensive toggles: structural repair auras, PvE creature damage/pushback, fire suppression, weather protection, and stamina/health regeneration fields. Uses patches on `PrivateArea` and optionally adds custom ward variants. |
| [**WardMeBruh**](https://thunderstore.io/c/valheim/p/Vapok/WardMeBruh/) | *Vapok* | Ward Networking & Base Upkeep | Adds hierarchical ward linking (compound and nested sub-wards), automated piece repair, fuel feeding, and physical barrier spheres. Code-only patch on `PrivateArea`. |
| [**Favor of the Gods**](https://thunderstore.io/c/valheim/p/Northarun/Favor_of_the_Gods/) | *Northarun* | Shrines & Divine Blessings | Adds five large deity shrines with offering altars, favor progression tiers, localized aura effects, and timed blót festivals. Introduces custom piece prefabs and assets. |
| [**BuildBeacon**](https://thunderstore.io/c/valheim/p/xaivous/BuildBeacon/) | *xaivous* | Trophy-Driven Build Auras | Enables hanging conquered boss trophies around a central rune beacon to discount or remove building material costs within its radius. Prefab extension. |
| [**ZenWards**](https://thunderstore.io/c/valheim/p/ZenDragon/ZenWards/) | *ZenDragon* | Autonomous Base Defense | Grants vanilla wards the ability to target hostile mobs with elemental attacks and repair nearby pieces using fuel. Code-only patch on `PrivateArea`. |

---

## 4. Architectural Roadmap for Mod Suite Expansion

### Implemented & Evolving Architecture: `VikingWards`

```
                            ┌────────────────────────────────────────┐
                            │          Vanilla PrivateArea           │
                            │      (guard_stone Ward Piece)          │
                            └───────────────────┬────────────────────┘
                                                │
                                                ▼
┌───────────────────────┐            ┌──────────────────────┐            ┌───────────────────────┐
│ Interactive Slate UI  │ ─────────► │ WardConduitManager   │ ─────────► │  VikingLib Stat Tokens│
│ (Consecration Dialog) │            │ (ZDO Offering Tiers) │            │ (Stamina, Eitr, Armor)│
└───────────────────────┘            └──────────┬───────────┘            └───────────────────────┘
                                                │
                                                ▼
                                     ┌──────────────────────┐
                                     │   DamagePipeline     │
                                     │ Thor Lightning Procs │
                                     │ Heimdall Gate Armor  │
                                     └──────────────────────┘
```

#### 1. Five-Deity Consecration Matrix
- **Odin (Wisdom & Arcane Focus)**: $+25\%$ Eitr capacity, $+15\%$ Crafting skill gain rate, Hugin presence during invasions.
- **Thor (Storm & Martial Might)**: Retaliatory lightning strikes against attacking mobs (`DamagePipeline.ReflectDamage`), $+20\%$ Physical Stagger resistance.
- **Freya (Fertility & Hearth)**: $+30\%$ Livestock breeding rate, $+25\%$ Crop growth speed, continuous passive structure repair.
- **Njord (Seas & Winds)**: Harbor calm water dampening, $+50\%$ Boat hull impact resistance, $+20\%$ Fish bite rate.
- **Heimdall (Vigilance & Fortification)**: Ward damage alarm broadcasts across the entire map, $+25\,\text{AC}$ gate and door armor reinforcement, prevents stealth infiltration.

#### 2. Material-Gated Runic Slates (Anti-Cheat Economy)
- Unlocking higher tiers requires physical item sacrifices (e.g. Bronze Nails for Tier II, Silver for Tier III, Black Metal for Tier IV, Flametal for Tier V).
- Material discovery silhouettes: Players only see the names and icons of materials their character has already discovered (`Player.IsKnownMaterial`); undiscovered ingredients appear as mystery runic silhouettes.

#### 3. Save Portability & Network Synchronization
- Persisted 100% in the Ward's ZDO:
  - `ward.m_nview.GetZDO().Set("VW_ActiveGod", (int)deity)`
  - `ward.m_nview.GetZDO().Set("VW_UnlockedMask", unlockedBitmask)`
- Client UI and player stat synchronizer (`WardStatSyncService`) evaluate active proximity via `SpatialCharacterGrid` and update `CharacterStatManager` tokens reactively.
