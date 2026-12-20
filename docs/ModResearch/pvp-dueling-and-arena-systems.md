# PvP Mechanics, Dueling & Arena Combat Rules in Valheim

## 1. System Overview

Player-versus-player (PvP) combat in *Valheim* provides an optional martial arena for competitive testing, sparring, and territorial warfare (`Player.IsPVPEnabled()`, `Character.m_pvp`). Unlike survival sandboxes that enforce open-world full-loot PvP by default, Valheim implements an opt-in consensual model: players toggle their personal PvP flag on or off via a small sword icon in their inventory screen. Damage between players can only occur if *both* the attacker and the defender have their PvP flags simultaneously enabled.

However, Valheim’s combat math was designed exclusively for PvE engagements against high-health monstrosities (trolls with 600 HP, fuling berserkers with 800 HP). Because player characters possess modest health pools (100–250 HP even with endgame foods) while weapons deal 100–200 base damage per strike, vanilla PvP is characterized by sudden, unengaging "rocket tag" one-shots, inescapable stagger loops, and catastrophic death penalties that drain skills and drop inventory into tombstones upon defeat.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
PvP resolution is controlled by the following components:
- **`Player.IsPVPEnabled()` & `ZDOVars.s_pvp`**:
  - Toggles the networked boolean flag on the player’s ZDO.
  - Mutual Consent Rule:
    ```csharp
    if (IsPlayer() && !IsPVPEnabled() && attacker != null && attacker.IsPlayer() && !hit.m_ignorePVP) {
        return; // Suppress damage completely
    }
    ```
    Furthermore, in `Attack.DoMeleeAttack`, if the attacker has PvP disabled, their attacks pass through other players without triggering collision hits.
- **`Character.RPC_Damage(long sender, HitData hit)`**:
  - Evaluates standard PvE mitigation equations on player victims:
    - Stagger: If hit stagger damage exceeds player stagger threshold (based on max health), the defender enters a 2-second immobilized stagger state.
    - Armor: Piecewise armor reduction.
  - Slaying a player invokes `Player.OnDeath()`: wipes food, drops a `TombStone` container with full inventory, inflicts 5% skill point drain across all skills, and initiates a 10-second respawn back at base.

### Technical Limitations & Observed Behaviors
1. **The "One-Shot Rocket Tag" Paradox**:
   - Weapons tuned for PvE deal massive burst damage. A single secondary spin attack from a Blackmetal Atgeir deals over 200 physical damage and $3.0\text{x}$ stagger.
   - In PvP, this results in instantaneous deaths or single-hit stagger locks where the victim dies before regaining control, eliminating tactical fencing or parry exchanges.
2. **Punitive Death Consequences for Casual Sparring**:
   - Friendly sparring in a clan settlement triggers the standard death sequence: inventory drops into a tombstone, food buffs are wiped, and character skills degrade by 5%.
   - The extreme friction of dying discourages casual dueling or training matches between clan mates.
3. **Opt-In Combat Log Cheesing**:
   - Because PvP requires both flags to be enabled, players in an active duel can simply open their inventory and toggle PvP off mid-fight to become instantaneously invulnerable to their opponent's incoming strikes.
4. **Lack of Territorial Arena Bounds (The "Holmgang" Void)**:
   - There is no native arena boundary system. Dueling players chase each other across mountains and oceans, agroing wild monsters and disrupting base buildings.
5. **Absence of Weapon Tier Normalization**:
   - Dueling between players of differing gear tiers (e.g., Bronze armor vs Padded/Carapace armor) is completely non-viable due to linear weapon damage progression.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Sparring](https://thunderstore.io/c/valheim/p/isimp/Sparring/)** | *isimp* | Safe dueling mod: when a player reaches 1 HP during a duel, they yield and drop to one knee instead of dying, avoiding item loss and skill penalties. | Harmony prefix on `Player.OnDeath` intercepting lethal player hits. |
| **[Quads Arena](https://thunderstore.io/c/valheim/p/Quads_Lab/Quads_Arena/)** | *Quads_Lab* | Hammer-buildable stone colosseum piece with automated wave spawners, spectator stands, and dedicated PvP dueling rings. | Custom piece prefabs and encounter script manager. |
| **[Valheim PvP Tweaks](https://thunderstore.io/c/valheim/p/Tristan/Valheim_PvP_Tweaks/)** | *Tristan* | Scales player-to-player damage multipliers, normalizes stagger thresholds, and adds dueling rules to prevent one-shots. | Code-only patch on `Character.RPC_Damage`. |
| **[InvasionMod](https://thunderstore.io/c/valheim/p/NullPointerTeam/InvasionMod/)** | *NullPointerTeam* | *Dark Souls*-inspired invasion mechanics allowing players to invade other multiplayer servers as phantom hostiles. | Custom networking protocol managing phantom player spawning. |
| **[FightMeBro](https://thunderstore.io/c/valheim/p/EardwulfDoesMods/FightMeBro/)** | *EardwulfDoesMods* | Enforces mandatory PvP on dedicated servers by permanently locking the PvP flag enabled upon player spawn. | Code-only lock on `Player.SetPVP`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Safe Non-Lethal Sparring**: Solved by *isimp/Sparring*, preventing skill loss and tombstone generation.
- **Dedicated Colosseum Arenas**: Covered by *Quads Arena*.
- **Mandatory Hardcore PvP Locking**: Solved by *FightMeBro*.

### Open Technical White Space (Unaddressed)

1. **Holmgang Arena Boundary & Formal Challenge Rituals (`VikingHolmgang`)**:
   - *Current State*: Dueling is an informal toggling of the inventory icon with no ring boundaries.
   - *White Space*: Diegetic Norse *Holmgang* dueling:
     - Challenging another player lays down an inscribed ox-hide boundary ring ($15\,\text{m}$ diameter).
     - Stepping outside the ring or being knocked out of bounds forfeits the duel.
     - Combat damage within the ring scales with an asymptotic damage dampener ($M_{\text{pvp}} = 0.35\text{x}$), extending duels into tactical 45-second martial clashes rather than 1-second one-shots.

2. **Equitable Gear Normalization & Tournament Tiers**:
   - *Current State*: High-tier gear stomps low-tier gear unconditionally.
   - *White Space*: Standardized tournament mode:
     - Entering an arena temporarily normalizes player effective armor and weapon damage to a standardized baseline tier (e.g. Iron tier stats), allowing skill-based fencing regardless of endgame character progression.

3. **In-Combat PvP Toggle Cooldown & Anti-Cowardice Lock**:
   - *Current State*: Players can toggle PvP off instantly during combat.
   - *White Space*: Combat timer lock:
     - Disabling the PvP flag initiates a 30-second cooldown timer that resets if the player takes or deals damage, preventing toggle-cheesing during combat.

4. **Wager Stakes & Clan Glory Tournaments**:
   - *Current State*: Defeating another player yields nothing or takes their entire tombstone inventory.
   - *White Space*: Structured wager pools:
     - Dueling players stake specific items (e.g. 100 gold coins, 10 silver ingots, or a trophy) in a central wager chest at the arena.
     - The winner receives the staked bounty upon concluding the match without looting personal equipment.
