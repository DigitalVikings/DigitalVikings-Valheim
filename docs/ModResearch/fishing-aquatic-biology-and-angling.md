# Valheim Research Dossier: Fishing, Aquatic Biology & Coastal Angling

## 1. System Overview
Fishing in Valheim provides a peaceful yet mechanically intricate resource sub-loop that feeds into high-tier culinary recipes (e.g. Fish Wraps, Cooked Fish) and base aesthetics (wall-mounted aquatic trophies). Managed through `FishingFloat.cs`, `Fish.cs`, and `LineConnect.cs`, angling combines ballistic projectile casting, biome-specific bait chemistry, raycast bite detection, and an active stamina tug-of-war reeling mechanic.

Despite significant reworks in the Mistlands update that introduced tiered fish sizes ($1$ to $5$) and biome-specific baits, the fishing system suffers from several critical design bottlenecks: the activity is strictly gated behind finding the wandering trader Haldor (who holds a monopoly on the fishing rod and baseline bait), fish AI frequently suffers from absurd "beaching" exploits where prized 5-star fish jump onto dry sandbars without any rod engagement, and the ecosystem completely lacks passive aquatic infrastructure such as tidal fish weirs, spearfishing, ice-hole jigging, or net-casting.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Angling is mediated through three interconnected components:

1. **`FishingFloat.cs` (Casting & Reeling Loop)**:
   - **Projectile Casting**: The bobber implements `IProjectile`. Cast distance is calculated by holding attack, launching the float with forward impulse and tethering it to the player via a procedural line renderer (`LineConnect.cs`).
   - **Line Tension & Distance**: Tracks Euclidean distance from the rod tip (`_RodTop`). Maximum cast is clamped by `m_maxDistance` ($30$m).
   - **Nibble State Machine**: Nearby fish evaluate the bobber's bait tag (`ZDOVars.s_bait`). If the bait matches the fish's biome recipe, the fish approaches and triggers `RPC_Nibble(fishID, correctBait)`.
   - **Reeling Tug-of-War**: When the player strikes (`LengthXZ(linearVelocity) > 2f`), `TryToHook()` claims the fish via `ZDOVars.s_sessionCatchID`. Holding block reels the fish in, consuming player stamina continuously:
     $$\text{StaminaCost} = \Delta t \times \text{Lerp}(m_{\text{hookedStaminaPerSec}}, m_{\text{maxSkill}}, S_{\text{fishing}}) + \text{FishStaminaUse} \times Q_{\text{fish}}$$
     If the player's stamina drops to zero before the fish reaches `m_breakDistance` ($4$m), the line snaps (`$msg_fishing_lost`) and bait is lost.
   - **Catch Execution**: Once reeled within catch range, `FishingFloat.Catch` places the fish directly into player inventory and rolls `m_extraDrops` (pearls, ancient bark, coins).

2. **`Fish.cs` & Autonomous Aquatic AI**:
   - Fish wander via `BaseAI` paths clamped below the liquid surface (`m_height`).
   - Fish sizes scale from Level 1 to 5, dynamically scaling weight, stamina resistance, and yield multipliers.

3. **Vendor Gatekeeping**:
   - The basic Fishing Rod and initial Fishing Bait are unobtainable via the hammer or crafting bench; they can only be purchased from the merchant Haldor for gold coins.

### Technical Limitations
- **The "Beached Fish" Exploitation Flaw**: Fish AI paths frequently collide with steep shorelines or incoming ocean waves, pitching the fish out of the liquid plane onto dry land. Once beached, fish flop helplessly and can be picked up instantly with $E$, rendering the entire fishing rod, bait crafting, and stamina minigame redundant for shore gatherers.
- **Total Merchant Monopoly**: Gating the fishing rod behind Haldor means players in unfavorable world seeds may explore for 40+ hours through Black Forest, Swamps, and Mountains without ever being able to fish, despite living directly beside rivers and oceans teeming with aquatic fauna.
- **Zero Passive Coastal Infrastructure**: Historical Norse settlements relied extensively on stationary tidal fish weirs (*fiskigarðar*), wicker lobster pots, and drag-nets. In vanilla Valheim, fish can only be captured one by one using a single handheld line.
- **Absence of Spearfishing & Ice Angling**: Handheld spears cannot impale fish in shallow water, and frozen lakes in Deep North / Mountain biomes lack ice-pick hole augering.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **Valheim Deep Waters** | [TrippyMods](https://thunderstore.io/c/valheim/p/TrippyMods/ValheimDeepWaters/) | Massive fishing overhaul & gear tiers | Adds drag-fighting physics, era-specific rods, leaders, tackle boxes, and dozen of new species. | Broad monolithic mod; heavily alters vanilla gear balancing and inventory systems. |
| **CoastalFishing** | [TrippyMods](https://thunderstore.io/c/valheim/p/TrippyMods/CoastalFishing/) | Deployable lobster pots & marine cages | Enables placing stationary traps and buoys from boats to passively capture crustaceans and fish. | Focuses on deep-water boat deployment rather than river weirs, spearfishing, or shore traps. |
| **TheFisher** | [Marlthon](https://thunderstore.io/c/valheim/p/Marlthon/TheFisher/) | Marine fauna expansion & coral reefs | Adds starfish, crabs, and biome-specific aquatic life with map tracking integration. | Primarily an aesthetic asset and creature expansion pack; retains vanilla angling mechanics. |
| **ArcadeFishing** | [ArcadeRoom](https://thunderstore.io/c/valheim/p/ArcadeRoom/ArcadeFishing/) | Visual HUD tension minigame & Angler log | Replaces stamina drain with an interactive tension gauge and catch journal. | Arcade UI overlay; disconnects fishing from physical stamina management and stamina food planning. |
| **FishingBonus** | [Azumatt](https://thunderstore.io/c/valheim/p/Azumatt/FishingBonus/) | Configurable fish drop loot tables | Exposes `m_extraDrops` to custom YAML configuration files for server admins. | Server administration utility; does not alter fish AI, catching methods, or crafting progression. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Deep mechanical tackle customization and drag tension mechanics (*Valheim Deep Waters*).
- Passive maritime crab pots and buoys (*CoastalFishing*).
- New aquatic species and custom loot drop tables (*TheFisher*, *FishingBonus*).

### Open Architectural White Space
- **Early-Game Primitive Fishing Tools**:
  - Decoupling fishing from Haldor by adding craftable early-game gear: bone fishhooks carved from skeleton fragments, hazelwood rods tied with deer sinew, and simple earthworm bait dug up with hoes.
- **Tidal Fish Weirs & Shore Traps (*Fiskigarðar*)**:
  - Buildable wooden wicker fences and funnel baskets placed in intertidal shallows: incoming schools of fish path through the funnel at high tide and become trapped at low tide, providing sustainable settlement food production.
- **Physical Spearfishing Mechanics (`VikingWeapons`)**:
  - Patching `Attack.DoMeleeAttack` and `Projectile` triggers for spears (Flint Spear, Bronze Spear): allowing precision thrusts into shallow water to instantly skewer target fish on contact, bypassing the rod minigame for skilled hunters.
- **Sub-Surface Fish AI & Anti-Beaching Quarantine**:
  - Patching `Fish.Update` so fish automatically reverse course when water depth drops below $0.5$m, preventing them from inadvertently launching themselves onto coastal sands.
- **Mountain & Deep North Ice-Hole Jigging**:
  - Using pickaxes to break holes in frozen lake surfaces, placing ice-fishing stools, and dropping short vertical jigging lines into sub-glacial waters to catch rare arctic char and frost eels.
