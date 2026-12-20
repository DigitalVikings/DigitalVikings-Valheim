# Throwing Weapons, Tactical Consumables & Thrown Spears in Valheim

## 1. System Overview

Ranged auxiliary combat in *Valheim* provides burst damage, area-of-effect crowd control, and flexible engagement options through thrown weapons and tactical grenades. Mechanics center primarily on the Spear secondary attack (`m_secondaryAttack`), which allows the player to physically cast their equipped main-hand spear like a javelin with high velocity, piercing armor and inflicting massive stagger on impact.

Additionally, players craft tactical throwable consumables: Ooze Bombs (inflicting persistent poison clouds in tight crypt hallways) and Bilebombs (releasing fiery tar bursts that slow and burn clusters of enemies in the Mistlands). However, vanilla throwing mechanics suffer from severe gameplay penalties: thrown spears permanently disarm the player upon release, clipping through terrain or falling into deep water where they cannot be recovered, while throwing bombs lack aim arcs or impact bounce prediction.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Thrown weapons are managed through the following components:
- **`Attack.cs`**:
  - `FireProjectileBurst()`: Spawns the spear or bomb projectile prefab:
    $$\vec{v}_{\text{spawn}} = \vec{v}_{\text{aim}} \times v_{\text{velocity}}$$
  - Spear Disarm Hook: When casting a spear, `Attack.OnAttackTriggered` removes the spear item instance from the player's equipped weapon slot (`Humanoid.UnequipItem`), transforming the weapon into a physical projectile entity.
- **`Projectile.cs`**:
  - Trajectory Physics: Integrates gravity and linear drag per fixed step (`FixedUpdate`).
  - Terminal Impact: On collision with a target or terrain:
    - Deals `HitData` damage and stagger.
    - Spawns an `ItemDrop` pickup prefab representing the grounded spear.
    - If the projectile impacts deep water, the spear sinks to the seafloor, making it unrecoverable without console commands or high-level swim/diving mods.
- **`OozeBomb` & `Bilebomb` (`ItemDrop`)**:
  - Grenade consumables that burst on contact, instantiating an `AoE` component that ticks elemental damage and debuffs over a finite spherical radius.

### Technical Limitations & Observed Behaviors
1. **The Disarmed Spear Loss Hazard**:
   - Throwing a high-tier upgraded spear (e.g., Carapace Spear or Fang Spear) in uneven terrain carries catastrophic risk:
     - Thrown over a cliff or into water: sinks or slides into unreachable crevices.
     - Thrown into dense brush: becomes visually invisible in tall grass.
     - Thrown into unloaded chunks: despawns or falls through the world mesh.
   - Players are left completely empty-handed mid-combat, forced to sprint into enemy melee range to retrieve their weapon.
2. **Absence of Weapon Recall or Tether Mechanics**:
   - Vanilla provides no way to tether, retrieve, or recall a thrown spear. Once released, the weapon is treated as generic ground litter.
3. **Flat Parabolic Arc Blindness (No Throw Trajectory Preview)**:
   - Thrown bombs and spears possess heavy ballistic drop. Because vanilla provides no trajectory prediction line or crosshair compensation, throwing bombs at long distance is pure guesswork.
4. **Lack of Dedicated Throwing Weapon Classes**:
   - There are no light stackable throwing axes (Franciscas), throwing daggers, or javelins in vanilla; the only throwable weapon is the player's primary two-handed or one-handed spear.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[FearNoSpear](https://thunderstore.io/c/valheim/p/sighsorry/FearNoSpear/)** | *sighsorry* | Prevents lost spears by projecting vertical light beams on grounded spears, minimap tracking pins, and a `!myspear` chat recovery locator. | Visual indicator and ZDO tracker for active spear pickups. |
| **[SpearRecall](https://thunderstore.io/c/valheim/p/Dyls123/SpearRecall/)** | *Dyls123* | Teleports your thrown spear back into your hand upon keypress at the cost of stamina or Eitr, with hotbar cooldown indicators. | Player input listener executing `Inventory.AddItem` on grounded spear ZNetViews. |
| **[ComboSpear](https://thunderstore.io/c/valheim/p/AndyTheDemon/ComboSpear/)** | *AndyTheDemon* | Custom combat animation overhaul adding fluid combos and throwing attacks where the spear is caught back in hand. | Custom animation state machine overriding spear attacks. |
| **[TrueFlightCrosshair](https://thunderstore.io/c/valheim/p/CSand/TrueFlightCrosshair/)** | *CSand* | Dynamic HUD crosshair calculating real-time ballistic projectile drops for thrown spears, bows, and bombs. | Client-side trajectory math and crosshair projection overlay. |
| **[ProjectileTweaks](https://thunderstore.io/c/valheim/p/Searica/ProjectileTweaks/)** | *Searica* | Configurable gravity, velocity, and bounce properties for thrown spears, bombs, and projectiles. | Code-only patch on `Projectile.FixedUpdate`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Thrown Spear Tracking & Beacons**: Solved by *FearNoSpear*, eliminating lost spears in brush.
- **Magical Recall**: Addressed by *SpearRecall*, allowing Eitr-fueled javelin returns.
- **Ballistic Trajectory HUD**: Solved by *TrueFlightCrosshair*.

### Open Technical White Space (Unaddressed)

1. **Leather Wrist Lanyards & Physical Spear Retrieval (`VikingWeapons` Integration)**:
   - *Current State*: Spears either disappear into the distance or require magical teleportation mods.
   - *White Space*: Diegetic leather retrieval lanyards:
     - Craftable "Lanyard Spear Grip" modification at the forge.
     - Throwing the spear unspools a visible physical leather cord connecting the spear to the player's wrist.
     - Pressing secondary attack again yanks the cord, ripping the spear out of the enemy's flesh (dealing secondary bleed damage) and reeling it directly back into the hand.

2. **Stackable Throwing Axes (The Norse Francisca)**:
   - *Current State*: The only thrown weapon is a single primary weapon spear.
   - *White Space*: Dedicated stackable throwing axes:
     - Crafted in bundles of 5–10 axes.
     - Fast throwing animation with high stagger and shield-splintering bonuses against blocking humanoids, without disarming the player's primary weapon.

3. **Napalm Pitch Pots & Oil Flask Surface Spills**:
   - *Current State*: Bombs create brief cloud bursts.
   - *White Space*: Volumetric surface fire propagation:
     - Thrown oil flasks shatter on terrain, coating a 4-meter area in flammable crude oil (`Tar`).
     - Hitting the oiled surface with fire arrows, torches, or campfires ignites a persistent wall of fire that blocks narrow choke points and burns charging hordes.

4. **Caltdrops & Concealed Floor Spikes**:
   - *Current State*: Traps are bulky hammer-built wooden pieces.
   - *White Space*: Hotbar-throwable tactical caltrops:
     - Dropped instantly while sprinting backwards.
     - Pursuing wolves and fulings step on the iron spikes, suffering immediate foot crippling slows ($-50\%$ speed for 6s) and bleed status effects.
