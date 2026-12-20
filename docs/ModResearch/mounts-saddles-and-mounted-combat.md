# Mounts, Saddles & Mounted Combat in Valheim

## 1. System Overview

Cavalry mechanics and beast riding in *Valheim* govern overland travel, creature transport, and mounted warfare (`Sadle.cs`, `Tameable.cs`). First introduced for Plains Loxen (`LoxSadle`) and subsequently expanded for Ashlands Asksvin (`AsksvinSadle`), saddles allow players to tame, mount, and directly steer colossal beasts using dedicated forward, backward, turn, and sprint controls (`IDoodadController`).

Mounting an animal provides heavy kinetic locomotion: mounted beasts smash through minor trees, trample small pests, and traverse rough wilderness while the rider's personal stamina remains untouched. In return, the mount tracks its own stamina pool, leveled and preserved by the player’s dedicated Riding skill (`Skills.SkillType.Ride`).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Mount mechanics are driven by the following components:
- **`Sadle.cs`**: The interactive saddle piece mounted to tameable creatures:
  - Manages networked player control via `RPC_RequestControl` and `RPC_Controls`.
  - Player Attachment: Invokes `Player.AttachStart(m_attachPoint, m_character.gameObject, hideWeapons: false, ...)`.
  - Locomotion Driver: `UpdateRiding(float dt)` inspects speed states (`Stop`, `Walk`, `Run`, `Turn`) and overrides monster locomotion via `m_monsterAI.MoveTowards(m_controlDir, isRunning)`.
  - Stamina Management:
    - Houses an independent saddle stamina pool (`m_maxStamina = 100f`).
    - Running drains `m_runStaminaDrain * dt * (1.0 - 0.5 * RidingSkill)`.
    - Swimming drains stamina; depleting stamina while swimming inflicts drowning damage (`UpdateDrown()`).
- **`Skills.SkillType.Ride`**:
  - Increments passively while galloping (`m_speed == Speed.Run`).
  - Scales stamina efficiency from $1.0\text{x}$ down to $0.5\text{x}$ at Ride level 100.
- **Mounted Combat**:
  - Because `hideWeapons: false` is passed to `AttachStart`, players can draw weapons, aim bows, and swing melee tools while mounted.

### Technical Limitations & Observed Behaviors
1. **The High-Saddle Melee Whiff Disconnect**:
   - The player's weapon origin joint is anchored to the saddle atop a 4-meter-tall, 5-meter-wide Lox.
   - Standard melee weapons (swords, maces, daggers, axes) feature short attack reach ($1.5\,\text{m}$ to $2.2\,\text{m}$). Consequently, downward swings from the saddle whiff completely into empty air above enemies standing on the ground beside the beast. Mounted combat is functionally broken for 80% of melee weapons without spears or polearms.
2. **Mount Artificial Clumsiness & Turning Radii**:
   - Tamed mounts steer through Valheim's `MonsterAI` pathfinding layer rather than a direct physics vehicle model. Turning has heavy sluggish acceleration, and attempting to navigate through dense forest trees or base gates results in frequent pathing deadlocks and stutter.
3. **Absence of Saddlebags & Cargo Capacity**:
   - A 5-ton adult Lox possesses immense carrying strength, yet vanilla saddles provide zero inventory storage slots. Players cannot store ore, timber, or supplies in saddlebags, forcing them to haul wooden carts on foot.
4. **Restricted Species Gating**:
   - Only two creatures in the entire game can be saddled: Lox and Asksvin. Boars, wolves, and deer cannot be saddled or ridden in vanilla, leaving early-to-midgame traversal completely on foot.
5. **No Trample Damage / Charging Mechanics**:
   - Galloping full speed into a horde of Greydwarves deals no kinetic impact damage. The mount simply bumps into the enemies and stops dead in its tracks.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[OdinMountedCombat](https://thunderstore.io/c/valheim/p/OdinPlus/OdinMountedCombat/)** | *OdinPlus* | Complete mounted combat overhaul: enables downward weapon reach compensation, custom mounted attack animations, and mounted spellcasting. | Harmony patch intercepting `Attack.GetMeleeAttackDir` and weapon spherecast heights. |
| **[RideableTames](https://thunderstore.io/c/valheim/p/Qua8ion/RideableTames/)** | *Qua8ion* | Universal saddle system allowing players to ride boars, wolves, deer, and bears using standard vanilla controls. | Prefab injector attaching `Sadle` components to all tameable quadrupeds. |
| **[Wolf Riding](https://thunderstore.io/c/valheim/p/ZAP/Wolf_Riding/)** | *ZAP* | Dedicated wolf cavalry mod: craftable wolf saddles, wolf barding armor, high-speed leaping, and saddlebags. | Custom piece and equipment extension for tamed wolves. |
| **[MountTweaks](https://thunderstore.io/c/valheim/p/MountTweaks/MountTweaks/)** | *MountTweaks* | Configurable stamina multipliers, acceleration boosts, easy-mount interaction prompts, and container saddlebags. | Configuration patch on `Sadle` fields and ZDO storage. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Universal Animal Riding (Boars/Wolves)**: Solved by *RideableTames* and *Wolf Riding*.
- **Mounted Melee Hitbox Compensation**: Covered by *OdinMountedCombat*.
- **Saddlebag Storage Containers**: Solved by *MountTweaks*.

### Open Technical White Space (Unaddressed)

1. **Kinetic Trample Damage & Charge Stagger (`VikingHusbandry` Integration)**:
   - *Current State*: Galloping into mobs stops the mount dead in its tracks with zero damage.
   - *White Space*: Physics-evaluated cavalry charges:
     - Galloping at full speed builds kinetic momentum ($E_k = \frac{1}{2} M v^2$).
     - Colliding with smaller humanoids (Greydwarves, Skeletons, Fulings) knocks them flying with heavy blunt damage and forced stagger, allowing cavalry to charge through infantry lines.

2. **Cavalry Lances & Couched Charge Mechanics (`VikingWeapons` Integration)**:
   - *Current State*: Polearms use standard standing thrust animations while mounted.
   - *White Space*: Dedicated cavalry lances:
     - Lowering the lance while sprinting couched locks the weapon forward without consuming attack stamina.
     - Impact damage scales proportionally with mount forward velocity:
       $$\text{Damage}_{\text{couched}} = \text{BaseDamage} \times \left(1.0 + 2.5 \times \frac{v_{\text{mount}}}{v_{\text{max}}}\right)$$
     - Transforms lox and asksvin into terrifying anti-boss siege battering rams.

3. **Mount Barding & Craftable Equine/Beast Armor**:
   - *Current State*: Mounts have raw unarmored health pools and die quickly in late-game zones.
   - *White Space*: Multi-tier craftable beast barding:
     - Bronze, Iron, and Carapace barding sets crafted at the forge.
     - Adds physical armor mitigation (`Character.GetBodyArmor`) to the mount, dramatically increasing survivability during base defense and overland raids.

4. **Carriage & Wagon Hitching (The Heavy Freight Train)**:
   - *Current State*: Carts can only be dragged on foot by a human player.
   - *White Space*: Saddle harness hitching:
     - Hitch wooden carts directly to the rear saddle of a tamed Lox or pair of boars.
     - Transports 5,000+ kg of copper and iron across continents with beast horsepower, solving overland mining logistics without portal cheese.
