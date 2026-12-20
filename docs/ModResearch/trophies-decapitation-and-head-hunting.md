# Valheim Research Dossier: Trophies, Heads & Decapitation Hunting Mechanics

## 1. System Overview
Trophies in Valheim represent the severed heads of defeated fauna, humanoids, and mythological beasts. Handled via `CharacterDrop.cs`, trophies are categorized as rare miscellaneous drops ($5\%$ to $10\%$ drop rate) governed by an internal pseudo-random pity-timer system. Beyond their role as summoning offerings at boss altars (`OfferingBowl.cs`) and decorative wall displays on item stands (`ItemStand.cs`), trophies are notoriously underutilized, quickly accumulating as unusable inventory bloat in late-game longhouses.

Mechanically, the game treats trophies strictly as generic inventory items disconnected from the combat actions that produced them. Valheim features zero decapitation, limb dismemberment, or execution mechanics; a boar or troll killed by a crushing hammer blow or a piercing arrow drops the exact same pristine severed head as one slain with a battleaxe. Furthermore, the drop probability is completely divorced from combat skill, execution precision, or stealth ambushes.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Trophy generation and handling are governed by two subsystems:

1. **`CharacterDrop.cs` & Pseudo-Random Distribution**:
   - Creature prefabs attach a `CharacterDrop` component containing a list of `Drop` structs (`m_prefab`, `m_amountMin/Max`, `m_chance`, `m_levelMultiplier`).
   - For rare drops with `m_chance <= 0.3f`, Valheim implements a pseudo-random distribution algorithm to prevent extended dry streaks:
     ```csharp
     int num5 = drop.m_prefab.name.GetStableHashCode() + (int)(num2 * 1000f);
     if (s_pseudoCounter.TryGetValue(num5, out var value)) {
         num6 = value - 1;
     } else {
         num6 = UnityEngine.Random.Range(0, (int)(1f / num2 * 2f));
         s_pseudoCounter[num5] = num6;
     }
     ```
   - If the counter ticks to zero, the drop is guaranteed.
   - **Ephemeral Memory Trap**: `s_pseudoCounter` is an in-memory static `Dictionary<int, int>`. Because it is never serialized to world or player save files, **all pity-counter progress is completely erased upon logging out or restarting the dedicated server**.

2. **Visual Presentation & Physics (`Ragdoll.cs` & `ItemDrop.cs`)**:
   - When a character dies, `Character.OnDeath` instantiates a `Ragdoll` GameObject while `CharacterDrop.OnDeath` ejects items with a randomized upward impulse (`insideUnitSphere * 5f`).
   - The ragdoll mesh remains completely intact; no bones are severed, decoupled, or hidden upon death.

3. **Boss Trophy Audio Lore (`Chat.cs` / `ZNetView`)**:
   - Mounted boss trophies contain hardcoded speech triggers (`Chat.instance.SetNpcText`) that periodically broadcast cryptic mythological whispers when a player approaches their mount.

### Technical Limitations
- **Combat-Independent Drop Logic**: A trophy's drop roll is purely RNG-based. Landing an execution blow with a Dane axe, scoring a massive sneak-attack backstab, or parrying a boss delivers zero mechanical bonus toward severing the creature's head.
- **Absence of Kinetic Decapitation & Dismemberment**: Valheim's ragdoll system is completely monolithic. There is no bone detachment or head scaling/hiding logic to diegetically reflect that the creature's head was severed and dropped on the grass.
- **Ephemeral Pity Counter Reset**: Players hunting rare trophies (e.g. Fenring, Cultist, or Seeker Soldier trophies) can kill 20 consecutive enemies without a drop, only for a server reboot to reset `s_pseudoCounter` back to zero, re-triggering the full dry streak.
- **Mid-to-Late Game Inventory Stagnation**: Beyond crafting specific equipment (e.g., Fishing Bait, Fenris Hood, Butcher Knife) or mounting one of each head on a wall, hundreds of surplus trophies serve no mechanical purpose, forcing players to incinerate them in the Obliterator.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **UsefulTrophies** | [probablykory](https://thunderstore.io/c/valheim/p/probablykory/UsefulTrophies/) | Consume trophies for skill XP & gold | Provides a sink for surplus heads by converting them into random skill progression. | Arcade-style consume mechanic; disconnects heads from Norse lore, hunting rituals, and visceral combat. |
| **TrophyEater** | [Harchytek](https://thunderstore.io/c/valheim/p/Harchytek/TrophyEater/) | Direct consumption of heads for buffs | Allows eating monster heads to refresh Forsaken powers and gain XP. | Breaks Viking immersion by having characters literally eat raw troll and draugr heads. |
| **TrophyPercent** | [Combifightet](https://thunderstore.io/c/valheim/p/Combifightet/TrophyPercent/) | HUD display for pity-timer counters | Exposes internal `s_pseudoCounter` values to HUD tooltips so players can track drop chances. | Read-only inspection; does not fix server-reboot pity loss or add execution combat mechanics. |
| **HeadRest** | [NullV3ct0r](https://thunderstore.io/c/valheim/p/NullV3ct0r/HeadRest/) | Boss trophy comfort aura | Adds comfort bonuses to nearby mounted boss trophies in base. | Limited strictly to comfort integers on wall mounts; ignores hunting, combat, or common monster heads. |
| **ValheimStarTrophies** | [Rodo](https://thunderstore.io/c/valheim/p/Rodo/ValheimStarTrophies/) | Star-scaled creature trophy variants | Generates distinct visual models and scaled stats for 1-star and 2-star trophy variants. | Adds asset variations, but relies entirely on vanilla random drop math without execution mechanics. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Resource sinks converting excess trophies into XP or gold (*UsefulTrophies*, *TrophyEater*).
- Displaying internal pseudo-random pity timers to players (*TrophyPercent*).
- Scaling trophy visuals and values by creature star level (*ValheimStarTrophies*).

### Open Architectural White Space
- **Execution Decapitation System (`VikingWeapons` / `VikingLib`)**:
  - Intercepting `Character.RPC_Damage` when lethal damage is dealt via sharp cutting weapons (Axes, Swords, Knives): if the final strike is a Critical Strike or deals $>150\%$ of the target's remaining health, trigger a **Decapitation Execution**.
  - Automatically forces a 100% guaranteed trophy drop from `CharacterDrop.GenerateDropList()`, while triggering an arterial blood splatter VFX and detaching/hiding the `Head` bone on the spawned `Ragdoll`.
- **Persistent Pity-Timer Serialization**:
  - Serializing `CharacterDrop.s_pseudoCounter` into `Player.m_customData` or `ZoneSystem` global state, ensuring bad-luck protection is preserved across game sessions and server restarts.
- **Diegetic Trophy Effigies & Ward Totems (`VikingWards` / `VikingFactions`)**:
  - Replacing arcadey "eating" with authentic Norse skull poles (*Nithing poles* / *Skallagrim totems*): mounting trophies on wooden stakes outside player homesteads emits an intimidation aura that lowers enemy morale, increases flee chance, or suppresses raid spawns for that specific creature faction.
- **Hunter's Bestiary & Head-Hunting Rites**:
  - Preserving heads via tanning or salt smoking to create equippable belt relics that grant passive creature-specific tracking advantages (e.g., increased detection radius for hidden drakes or wolves in blizzards).
