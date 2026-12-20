# DigitalVikings Valheim Modding Ecosystem: Comprehensive Strategic Questionnaire

This questionnaire establishes the overarching design philosophy, mechanical trade-offs, engineering invariants, and development roadmap for the **DigitalVikings** mod suite.

It covers:
- **Section 1**: High-Level Creative Vision & Design Axioms
- **Section 2**: Technical Architecture, Networking & Persistence Invariants
- **Section 3**: Exhaustive Mechanical Deep-Dive across **all 77 Research Domains** in [`ModResearch/`](../ModResearch/README.md)
- **Section 4**: Tactical Roadmap Decisions for the 11 Active Repositories
- **Section 5**: Standalone Mod Scaffolding Ballot
- **Section 6**: Structured Response Matrix

---

# Section 1: High-Level Creative Vision & Design Axioms

### 1.1 Core Gameplay Fantasy
Which creative axis defines the experience delivered by the mod suite?
- [ ] **A. Vanilla-Plus / Diegetic Realism**: Valheim's core survival loop preserved. Depth added through physical simulation (wind, thermodynamics, weight, acoustics), zero immersion-breaking HUD popups or floating numbers, and strict adherence to native Norse low-poly aesthetics.
- [ ] **B. Tactical Action-RPG / High Mastery**: Souls-like discipline. Heavy commitment to combat pacing, strict stamina economics, attack pitch aiming, directional strikes, distinct parry/guard-break windows, posture/poise meters, and lethal combat encounters.
- [ ] **C. ARPG Progression & Build Crafting**: Path of Exile / Diablo depth. Deep talent trees, item affix specialization, socketing/infusion mechanics, randomized enemy affixes, and uncapped end-game scaling.
- [ ] **D. Settler / Living World Simulation**: Living colony simulation. Autonomous NPC thralls, dynamic trade caravans between biomes, territorial beast migrations, domestic farming infrastructure, and automated settlement logistics.
- [ ] **E. Hardcore Wilderness Survival Horror**: Lethal exposure, rapid hypothermia, dynamic metabolism, wound trauma, infection, permadeath/hard death penalties, and pitch-black nocturnal dread.

### 1.2 Survival Friction vs. Convenience Horizon
Where does the mod suite draw the line between rewarding logistics and player convenience?
- **Teleportation & Ore Transport**:
  - [ ] *Vanilla Strict*: Metal strictly barred from portals. Boats, carts, and road networks are mandatory for bulk transport.
  - [ ] *Earned Progression*: Portals start vanilla-restricted, but can be upgraded via end-game infrastructure, dragon tears, or continuous fuel (e.g. Surtling cores/Eitr) to allow metal transport.
  - [ ] *Energy/Mass Cost*: Portals accept all items, but scale player stamina/Eitr drain, transit sickness, or fuel burn based on distance and carried mass.
  - [ ] *Unrestricted*: All items pass freely; challenge is shifted entirely to wilderness survival and combat.
- **Nutrition, Metabolism & Digestion**:
  - [ ] *Vanilla Linear Decay*: HP/Stamina bonus decays linearly to zero over food duration.
  - [ ] *Plateau / Sustained*: Food provides 100% full potency for its duration, then expires abruptly.
  - [ ] *Dynamic Exertion Drain*: Food values burn faster during intense physical activity (sprinting, combat, mining, cold exposure); distinct drink slot and digestion intervals.
- **Death Penalty & Corpse Runs**:
  - [ ] *Vanilla Hardcore*: 5% indiscriminate skill loss across all skills; full inventory dropped into a tombstone.
  - [ ] *Contextual Drain*: Skill loss is capped at milestone floors (e.g., cannot drop below level 20, 40, 60), and only skills relevant to the death context drain (e.g. falling drains Jump/Run, drowning drains Swim).
  - [ ] *Diegetic Recovery*: Corpse runs emit audible/visual beacon runes; retrieving tombstone grants a temporary adrenaline surge to escape danger.
  - [ ] *Adventure Casual*: No skill loss; soulbound hotbar gear or immediate resurrection at nearest camp bed.
- **Equipment Durability & Repair Economics**:
  - [ ] *Vanilla Free*: Workstations repair all gear instantaneously at zero material cost.
  - [ ] *Scrap Material Cost*: Repairing consumes a minor percentage of primary raw materials (iron scraps, wood, leather).
  - [ ] *Field Sharpening / Degradation*: Gear loses maximum durability upon breaking; whetstones and repair kits required in the field.

### 1.3 Power Scaling & Biome Progression Cadence
How should character strength scale from Meadows to Ashlands/Deep North?
- [ ] **Horizontal Mastery**: Gear upgrades provide modest stat boosts ($\le 15\text{--}20\%$). Success in higher biomes demands tactical preparation, damage type matching, food synergies, and combat execution rather than out-leveling.
- [ ] **Vertical Stat Progression**: Steep linear/exponential progression curves. High-tier gear and monsters possess vastly higher HP, armor, and damage values, completely outclassing earlier tiers.
- [ ] **Asymptotic Efficiency**: Continuous diminishing returns via `VikingLib`'s hyperbolic efficiency formulas ($\frac{x}{x + k}$). Every point invested remains meaningful, but runaway exponential power creep is mathematically prevented.

### 1.4 Diegetic Presentation vs. Ludic Feedback
How should mechanical information be communicated to the player?
- [ ] **100% Diegetic**: No floating combat text, no floating enemy health bars. Creature injuries reflected by visible limping, bloodied textures, ragged breathing, and sound cues. All character stats inspected solely through Hugin's Compendium.
- [ ] **Minimalist HUD**: Sparse, low-contrast native Valheim gauges; subtle combat feedback (stagger sparks, deflection clangs), optional toggles for damage numbers.
- [ ] **Full Tactical Overlay**: Floating damage numbers with damage type color coding, visible enemy poise/stagger bars, active buff timers with digital countdowns.

---

# Section 2: Technical Architecture, Networking & Persistence

### 2.1 Asset Policy & Save File Integrity
What is the structural constraint regarding Unity AssetBundles vs. code-only patches?
- [ ] **Strict Code-Only Invariance (100% Save-Safe)**:
  - Zero new custom Unity AssetBundles, zero new custom prefabs registered in `ObjectDB`.
  - All mechanics implemented via surgical Harmony patches, runtime mathematical pipelines, UI injection into vanilla canvases, and data persisted exclusively in `Player.m_customData` or sentinel `ZDO` keys.
  - *Advantage*: The mod suite can be installed or uninstalled at any time from an existing world/server with zero risk of "purple box" missing prefab errors or corrupted `.db`/`.fwl` saves.
- [ ] **Asset-Light / Vanilla Kitbashing**:
  - Create new pieces, tools, or items dynamically at runtime using existing vanilla meshes, textures, and materials recombined via C# scripts.
  - Requires clean orphan-pruning scripts upon mod removal, but avoids distributing heavy binary `.bundle` archives.
- [ ] **Full Asset Integration**:
  - Custom 3D meshes, custom Norse weapon models, high-resolution textures, unique audio clips, and custom Unity particle effects packaged into dedicated `.bundle` files via Jötunn.
  - Mod removal requires running an orphan-cleaner utility on world save files.

### 2.2 Mod Distribution & Packaging Architecture
How should the ecosystem be structured on Thunderstore and GitHub?
- [ ] **Decoupled Unix-Philosophy Micro-Mods (Current Standard)**:
  - Independent, tightly-scoped micro-mods (`VikingWeapons`, `VikingHusbandry`, `VikingClimate`, etc.) building upon independent foundational libraries (`VikingLib`, `VikingAI`).
  - Players and server admins cherry-pick exact systems; each repo maintains independent semantic versioning and configs.
- [ ] **Unified Flagship Overhaul (Monolithic Suite)**:
  - Consolidate all DigitalVikings systems into a single master overhaul (`VikingReforged` or `DigitalVikingsOverhaul`), with sub-system toggles in a unified configuration panel.
- [ ] **Tiered Core + Feature Bundles**:
  - A mandatory core mod (`VikingCore`) that bundles baseline combat, AI, and survival improvements, with optional standalone expansion packs (e.g. `VikingNautical`, `VikingColony`, `VikingMagic`).

### 2.3 Network Synchronization & Authority
What is the primary network architecture for multiplayer gameplay?
- [ ] **Symmetric Peer-to-Peer / Universal**:
  - Symmetrical client/server code. Critical state validated via `ZNet.isServer`, configurations locked via Jötunn `ServerSync`, client-side UI handled locally without network overhead.
- [ ] **Strict Dedicated Server Authority**:
  - All damage calculations, AI decisions, inventory operations, and spatial checks calculated strictly server-side. Vanilla unmodded clients can connect if modifications are fully server-authoritative.
- [ ] **Client-First / Solo Optimization**:
  - Primary optimization focused on singleplayer framerate, GC allocation elimination, and zero-latency input responsiveness, with basic co-op compatibility.

### 2.4 State Persistence Strategy
Where should extended mod data be persisted?
- [ ] **`Player.m_customData` Exclusivity**:
  - Store all player progression, active status effect slices, talent allocations, and cooldowns as namespaced binary-serialized byte strings or JSON strings within `Player.m_customData`.
- [ ] **Hybrid `m_customData` + Non-Growing Sentinel ZDOs**:
  - Player state in `m_customData`; world pieces and structure data in fixed ZDO sentinel keys (avoiding `ZDO.Remove*` network desyncs). High-frequency moving entities never store growing collections in ZDOs.
- [ ] **External World Sidecar Database**:
  - Heavy colony data, trade route histories, and NPC genealogies persisted in an external SQLite or JSON sidecar file adjacent to `<world>.db`.

---

# Section 3: Exhaustive System-by-System Deep Dive (77 Research Domains)

The following 77 mechanical domains represent the complete research archive in [`ModResearch/`](../ModResearch/README.md). For each domain, select your preferred mechanical and architectural path.

---

## Pillar A: Combat, Physical Mastery & Warfare

### A1. Melee Combat, Stagger & Pitch-Angle Hitboxes (`melee-combat-parry-and-stagger.md`)
*Vanilla Limitation*: `Attack.GetMeleeAttackDir` clamps attack pitch to horizontal plane, causing near-total melee miss rates when fighting on slopes ($\ge 15^\circ$). Debris cleave splits weapon damage indiscriminately across grass and rocks.
- [ ] **A1.1 Directional Pitch Transpiler**: Transpile `Attack.DoMeleeAttack` to dynamically orient the attack hitbox along player look direction, guaranteeing true slope combat.
- [ ] **A1.2 Primary Target Priority**: Exclude indestructible terrain, rocks, and foliage from damage-splitting formulas so secondary hits don't siphon damage from enemies.
- [ ] **A1.3 Directional 3-Way Combos**: Introduce mouse-drag or movement-keyed directional strikes (Left Sweep, Right Cleave, Overhead Chop, Thrust) per weapon archetype.

### A2. Shields, Blocking & Defensive Archetypes (`shields-blocking-and-parry-archetypes.md`)
*Vanilla Limitation*: Guard-break leakage allows full damage when block armor is exceeded; Tower shields suffer severe movement penalties with zero parry ability.
- [ ] **A2.1 Three-Tier Archetype Decoupling**: Bucklers (pure parry, 0 base block), Round Shields (balanced block and parry), Tower Shields (passive directional ballistic/melee damage negation, kinetic shield-bash).
- [ ] **A2.2 Deflection & Glancing Blows**: High-angle incoming attacks glance off shields, consuming zero stamina and causing attacker deflection stagger.
- [ ] **A2.3 Shield Wall Mechanics**: Adjacent players with raised round shields form a coordinated shield wall, pooling block armor and granting immunity to knockback.

### A3. Armor, Damage Mitigation & Asymptotic Curves (`armor-defense-and-gear-progression.md`)
*Vanilla Limitation*: Piecewise linear-quadratic mitigation formula bifurcates sharply at $\text{Damage} = 2 \times \text{Armor}$, causing sudden catastrophic damage spikes against high-tier foes while completely trivializing lower-tier foes.
- [ ] **A3.1 Asymptotic Continuous Scaling**: Replace piecewise bifurcation with smooth hyperbolic mitigation ($\text{Reduction} = \frac{\text{Armor}}{\text{Armor} + k \times \text{Damage}}$).
- [ ] **A3.2 Locational Hitbox Damage**: Separate armor values for Head, Chest, and Legs; headshots bypass body armor.
- [ ] **A3.3 Armor Degradation under Heavy Impact**: Blunt crushing hits reduce effective armor rating for the remainder of the encounter unless reinforced by a shield.

### A4. Armor Sets, Synergies & Partial Set Bonuses (`armor-sets-and-passive-set-bonuses.md`)
*Vanilla Limitation*: Vanilla requires a rigid 3-piece or 4-piece set to trigger bonuses; wearing a single mismatched utility piece (e.g. Megingjord, Root Harnesk) completely breaks the set synergy.
- [ ] **A4.1 Graduated Milestones (2/4 and 4/4)**: Grant minor passive perk at 2 pieces and full signature keystone at 4 pieces.
- [ ] **A4.2 Hybrid Mixing Perks**: Allow combining 2 pieces of Heavy Armor + 2 pieces of Light Armor to create unique skirmisher synergies.
- [ ] **A4.3 Weapon-Armor Affinity**: Wearing full leather/wolf gear grants bonuses specifically to daggers, bows, and spears; full bronze/iron/padded grants bonuses to maces, axes, and polearms.

### A5. Ballistics, Archery & Projectile Physics (`ballistics-archery-and-ranged-combat.md`)
*Vanilla Limitation*: Arrow velocities calculate inside an atmospheric vacuum (immune to wind drift); arrow dropoff is purely gravitational with no kinetic energy decay.
- [ ] **A5.1 Aerodynamic Wind Drift**: Crosswinds deflect arrows based on local wind vectors and projectile weight.
- [ ] **A5.2 Kinetic Velocity Damage Scaling**: Arrow damage scales dynamically with remaining kinetic energy; close-range direct hits inflict maximum penetration, while maximum-range arced hits suffer damage dropoff.
- [ ] **A5.3 Quiver Logistics**: Dedicated 3-slot quiver belt allowing seamless ammo cycling via hotkey without inventory clutter.

### A6. Throwing Weapons & Tactical Consumables (`throwing-weapons-and-tactical-consumables.md`)
*Vanilla Limitation*: Thrown spears permanently leave the player inventory upon release, causing frequent loss in deep water or off cliffs; no throwing axes exist.
- [ ] **A6.1 Leather Wrist Lanyard**: Spear automatically recoils to hand via tether, or becomes recallable via stamina expenditure.
- [ ] **A6.2 Stackable Throwing Franciscas**: Craftable stackable Norse throwing axes designed for fast mid-range shield-splitting and stagger.
- [ ] **A6.3 Tactical Flasks (Oil, Tar, Smoke)**: Throwable earthenware flasks that coat surfaces in flammable pitch, sticky tar, or vision-obscuring smoke.

### A7. Mounts, Saddles & Mounted Cavalry (`mounts-saddles-and-mounted-combat.md`)
*Vanilla Limitation*: High saddle positioning causes melee weapons to whiff ground enemies; mounts have no inventory storage and cannot haul wagons.
- [ ] **A7.1 Mounted Attack Pitching & Reach**: Extend melee weapon reach downward while mounted, enabling sweeping strikes against ground foes.
- [ ] **A7.2 Couched Lances & Cavalry Momentum**: Spears and polearms lock forward at full gallop, dealing devastating momentum-multiplied piercing damage.
- [ ] **A7.3 Pack Saddles & Wagon Hitches**: Mounts can be equipped with cargo saddlebags or hitched directly to wooden carts for heavy transport.

### A8. Ashlands Siege Weapons & Fortresses (`ashlands-siege-weapons-and-fortresses.md`)
*Vanilla Limitation*: Catapults lack fine yaw/pitch targeting; fortress gates require repetitive single-payload loading; breach debris disappears instantly.
- [ ] **A8.1 Traversable Field Artillery**: Gimballed catapult aiming with physical wheel elevation, trajectory arc indicators, and multi-munition hoppers.
- [ ] **A8.2 Persistent Breach Debris**: Collapsing fortress walls create climbable rubble ramps rather than vanishing into thin air.
- [ ] **A8.3 Battering Rams & Siege Towers**: Modular wooden siege machines that protect infantry during trench and wall assaults.

### A9. PvP Dueling, Holmgang & Combat Normalization (`pvp-dueling-and-arena-systems.md`)
*Vanilla Limitation*: PvP in Valheim suffers from "rocket-tag" one-shot kills due to disproportionate weapon scaling vs player HP pools; friendly duels trigger severe 5% skill loss upon death.
- [ ] **A9.1 Formal Holmgang Duels**: Bounded ox-hide dueling rings; zero skill loss or gear drop upon duel defeat; auto-concede at 1 HP.
- [ ] **A9.2 PvP Damage Scaling Curve**: Automatic asymptotic damage compression specifically when calculating player-versus-player damage, enabling extended tactical bouts.
- [ ] **A9.3 Arena Wards & Normalized Loadouts**: Arena zones that temporarily normalize gear stats for balanced tournament combat.

### A10. Trophies, Decapitation & Head Hunting (`trophies-decapitation-and-head-hunting.md`)
*Vanilla Limitation*: Trophy drop rates rely on flat RNG; defeating a powerful foe never reflects execution or dismemberment.
- [ ] **A10.1 Precision Decapitation Execution**: Landing a lethal critical strike or parry riposte with bladed weapons triggers a guaranteed kinetic head decapitation and trophy drop.
- [ ] **A10.2 Trophy Wards & Fear Totems**: Mounting severed heads on base palisades emits territorial fear auras that deter lesser creatures of that species.
- [ ] **A10.3 Hunter's Pity Counter**: Incrementally increases trophy drop chances for each consecutive kill of an enemy type until a trophy drops.

### A11. Traps, Automated Ballistas & Base Defense (`traps-defenses-and-automated-siegecraft.md`)
*Vanilla Limitation*: Ballistas target friendly players and pets by default unless expensive trophies are loaded; wooden stake walls destroy themselves after damaging enemies.
- [ ] **A11.1 Friendly-Fire Target Filtering**: Wards and ballistas automatically recognize player owners, clan mates, and tamed creatures.
- [ ] **A11.2 Mechanical Spike & Deadfall Traps**: Reusable tripwire deadfalls, spring-loaded spike pits, and tar chutes that can be reset via the hammer tool.
- [ ] **A11.3 Pneumatic Ammo Routing**: Direct container-to-ballista ammunition feeding through ward aura networks.

---

## Pillar B: Magic, Supernatural Altars & Divine Progression

### B1. Magic, Eitr Dynamics & Low-Tier Cantrip Staves (`magic-eitr-and-elemental-staves.md`)
*Vanilla Limitation*: Magic is 100% locked behind Mistlands; early-to-mid biomes possess 0 base Eitr and no magical combat or utility options.
- [ ] **B1.1 Low-Tier Ritual Staves**: Early/mid-game bone, flint, and bronze staves with utility spells (Light orb, wind push, fire spark, root tether).
- [ ] **B1.2 Innate Base Eitr Progression**: Grant a small baseline pool of Eitr (20–40) that scales naturally with player character progression, allowing low-cost utility cantrips without dedicated Eitr food.
- [ ] **B1.3 Dual-School Spell Weaving**: Elemental and Blood magic combinations (e.g. infusing Blood Bubble shields with Fire thorns or Frost pulses).

### B2. Boss Rituals, Altars & Forsaken Progression (`boss-rituals-altars-and-forsaken-progression.md`)
*Vanilla Limitation*: Forsaken powers are locked behind a 20-minute active cooldown with only 5 minutes of uptime; powers are wiped on logout.
- [ ] **B2.1 Dual Passive/Active Boons**: Forsaken powers grant a permanent subtle passive bonus (e.g. Eikthyr: -15% run stamina; Elder: +15% woodcutting speed) plus an active burst power on a shorter cooldown.
- [ ] **B2.2 Multi-Power Attunement**: Allow players to attune to two Forsaken powers simultaneously (one Primary active, one Secondary passive).
- [ ] **B2.3 Progressive Altar Sacrifices**: Sacrificing higher-tier trophies at boss altars levels up the Forsaken power's duration and efficiency.

### B3. Structural Magic, Wards & Leylines (`structural-magic-and-wards.md`)
*Vanilla Limitation*: Wards (`PrivateArea`) only prevent building manipulation and flash on intrusion; they do not interact with base survival or environmental mechanics.
- [ ] **B3.1 Biome Attunement Fields**: Wards can be attuned with trophies or gems to project protective microclimates (dampening storm damage, freezing, or rain decay).
- [ ] **B3.2 Base Leyline Networks**: Interconnected ward perimeters form energetic webs that transmit comfort bonuses and automate crafting feeds.
- [ ] **B3.3 Protective Barrier Shields**: Active ward barriers that intercept incoming ballistic rocks, drake frost breath, and gjall firebombs.

### B4. Shield Generators & Bubble Defenses (`shield-generators-and-bubble-defenses.md`)
*Vanilla Limitation*: Ashlands shield generator creates an impenetrable dome against projectiles, but enemies walk straight through without impediment; bone fuel runs out rapidly.
- [ ] **B4.1 Kinetic Repulsion Membrane**: Forcefields physically push back lesser enemies and slow heavy siege foes attempting to breach the perimeter.
- [ ] **B4.2 Pneumatic Bone Feeder**: Pipe-routing connections allowing chests to automatically fuel shield generators.
- [ ] **B4.3 Modulated Elemental Tuning**: Configure generator domes to reflect specific damage types (Fire, Frost, Lightning) back at attackers.

### B5. Trophy Offerings & Progression Sinks (`trophy-offerings-and-progression.md`)
*Vanilla Limitation*: Thousands of monster trophies clutter player storage with zero utility beyond crafting 1–2 specific items.
- [ ] **B5.1 Ritual Altar Sinks**: Offer trophies at stone altars to trigger temporary regional blessings (accelerated crop growth, calm seas, predator deterrence).
- [ ] **B5.2 Trophy Trophy Grinding / Alchemy**: Crush trophies in a mortar and pestle to extract elemental pigments, bone meal fertilizers, and potion catalysts.
- [ ] **B5.3 Ancestral Trophy Tribute**: Deposit trophies at family runestones to earn permanent horizontal character perks.

### B6. Status Effects, Multi-Slice Serialization & Combos (`status-effects-and-elemental-afflictions.md`)
*Vanilla Limitation*: Native `SEMan` does not serialize active status effects to disk; relogging wipes all buffs/debuffs (exploited to remove poison/frost, but punitively clearing Forsaken and food effects).
- [ ] **B6.1 Full Multi-Slice Status Effect Serialization**: Persist all active status effect slices, remaining timers, and absorption barriers directly into `Player.m_customData`.
- [ ] **B6.2 Elemental Chemical Reactions**: Wet targets take amplified Lightning shock arcs; frozen targets shattered by Blunt attacks; oiled targets ignited by Fire.
- [ ] **B6.3 Graduated Trauma & Wounds**: Heavy unblocked critical hits inflict persistent wounds (sprained ankles, lacerations) requiring bandages and resting to heal.

---

## Pillar C: Survival, Physiology, Metabolism & Rest

### C1. Cooking, Nutrition & Dynamic Metabolism (`cooking-nutrition-and-metabolism.md`)
*Vanilla Limitation*: Food stats decay linearly to 0% over their lifespan; food does not interact with player physical exertion or climate.
- [ ] **C1.1 Sustained Plateau Nutrition**: Food maintains 100% stat output for the first 75% of its lifespan, then tapers off smoothly during the final 25%.
- [ ] **C1.2 Exertion-Based Caloric Burn**: Heavy physical activity (prolonged sprinting, mining, cold exposure) consumes nutritional energy faster, rewarding well-fed adventurers.
- [ ] **C1.3 Dedicated Drink & Elixir Slot**: Separate the 3 food slots into 3 solid food slots + 1 drink/mead potion slot.

### C2. Cooking Ovens, Cauldrons & Communal Clan Feasts (`cooking-ovens-and-feast-culinary-mechanics.md`)
*Vanilla Limitation*: Cooking requires babysitting raw meat on individual spits; cauldron crafting is instant menu-clicking with no social or preservation mechanics.
- [ ] **C2.1 Communal Clan Feast Platters**: Craft large banquet platters placed on grand tables that provide multi-hour dining buffs to all nearby resting clan members.
- [ ] **C2.2 Smokehouse Curing & Salting**: Hang raw meats in smokehouses with chimney smoke to produce cured jerky that never spoils and provides stamina boosts.
- [ ] **C2.3 Fermentation Cellars & Temperature Cask Aging**: Age meads in cool underground cellars to increase potion potency and duration.

### C3. Comfort, Rest & Structural Room Enclosure Graphs (`comfort-rest-and-homestead-aesthetics.md`)
*Vanilla Limitation*: Comfort calculates via a 10m Euclidean sphere scan, incentivizing players to cram every comfort piece into a single tiny closet bedroom.
- [ ] **C3.1 Structural Graph Room Enclosure**: Evaluate comfort per room bounded by solid walls, doors, and roofs using raycast graph flood-fills.
- [ ] **C3.2 Architectural Aesthetic Bonuses**: Large open timber halls, raised hearths, and glass windows contribute to comfort rather than penalizing distance.
- [ ] **C3.3 Rested Tier Milestones**: Higher comfort tiers grant unique gameplay perks (e.g. bonus carry weight, faster stamina regen, skill XP bonuses) rather than merely extending buff duration.

### C4. Sleep, Dreams, Nightmares & Multiplayer Consensus (`sleep-dreams-nightmares-and-bed-mechanics.md`)
*Vanilla Limitation*: Sleeping in multiplayer requires 100% player consensus; resting in another player's bed overwrites your personal world spawn point.
- [ ] **C4.1 Percentage Sleep Consensus**: World time accelerates smoothly when $\ge 50\%$ of players sleep, preventing single-player AFK deadlocks.
- [ ] **C4.2 Portable Bedrolls & Bivouacs**: Craftable roll-up bedrolls that allow wilderness resting and fast-forwarding time without resetting home spawn points.
- [ ] **C4.3 Prophetic Dreams & Omen Buffs**: Waking up from undisturbed sleep in high-comfort beds grants contextual omens (e.g. increased fishing luck, heightened mining yields).

### C5. Environmental Hazards, Climate & Freezing Curves (`environmental-hazards-and-climate.md`)
*Vanilla Limitation*: Cold and Freezing are binary on/off flags with instant damage; rain instantly applies the Wet debuff without soaking progression.
- [ ] **C5.1 Continuous Thermodynamic Body Temperature**: Gradual body temperature drop; mild shivering reduces stamina regen before hypothermia causes physical HP damage.
- [ ] **C5.2 Progressive Saturation & Waterproofing**: Light drizzles slowly increase wetness; wool and cloaks treated with beeswax or pine tar repel moisture.
- [ ] **C5.3 Extreme Weather Hazards**: Freezing hail storms, whiteout blizzards, and suffocating heatwaves that require specialized cloaks or shelter seeking.

### C6. Thermal Dynamics, Smoke Buoyancy & Ventilation (`thermal-dynamics-smoke-and-ventilation.md`)
*Vanilla Limitation*: Smoke particles use un-optimized Unity Rigidbodies, clustering into 100-particle clouds that lag frame rates; fires warm spaces through solid walls.
- [ ] **C6.1 Cellular Airflow Simulation**: Smoke rises predictably through designed chimney flues and vents; enclosed rooms without chimneys suffocate inhabitants.
- [ ] **C6.2 Convective Heat Radiation**: Heat radiates along line-of-sight and air currents, allowing ducted underfloor heating (Roman hypocaust style).
- [ ] **C6.3 Optimized Particle Pooling**: Eliminate individual Rigidbody smoke calculations in favor of a lightweight volumetric cellular grid.

### C7. Fermentation, Mead Aging & Social Intoxication (`fermentation-mead-horns-and-social-intoxication.md`)
*Vanilla Limitation*: Fermenters operate as 40-minute black boxes; exposing a fermenter to rain during the process permanently wipes all contents.
- [ ] **C7.1 Oak Cask Vintage Aging**: Leaving brewed mead in barrels longer increases potion quality and grants subtle secondary perks.
- [ ] **C7.2 Drinking Horn Toasts (*Skål!*)**: Equippable drinking horns that allow players to raise a toast together, triggering shared morale and stamina boosts.
- [ ] **C7.3 Graduated Intoxication Physics**: Consuming multiple alcoholic meads causes screen sway, slurred emotes, increased blunt resistance, but impaired archery aim.

### C8. Death Consequences, Skill Drainage & Corpse Runs (`death-tombstones-and-player-recovery.md`)
*Vanilla Limitation*: Death inflicts an indiscriminate 5% loss across all skills; corpses in deep water or lava become unrecoverable.
- [ ] **C8.1 Contextual Skill Drainage**: Death only drains skills actively in use during the encounter (e.g. failing in melee drains Sword/Block; falling drains Jump).
- [ ] **C8.2 Safe Skill Tier Milestones**: Skills lock permanently every 25 levels (Level 25, 50, 75); death can never degrade a skill below its highest locked milestone.
- [ ] **C8.3 Buoyant Tombstones & Retrieval Beacons**: Tombstones float reliably on water and lava surfaces, projecting a high-altitude beam of light visible through storms.

---

## Pillar D: Seafaring, Meteorology, Hydrodynamics & Ocean Hunting

### D1. Sailing, Ocean Physics & Multi-Crew Rowing (`sailing-ocean-navigation-and-naval-physics.md` / `seafaring-and-sailing.md`)
*Vanilla Limitation*: Single helmsman controls the entire ship; passengers sit idly with no mechanical involvement; ships drift away and break against docks without anchors.
- [ ] **D1.1 Multi-Crew Oar Benches**: Passengers can take up oars to propel longships forward against headwinds, scaling ship velocity with crew coordination.
- [ ] **D1.2 Physical Anchors & Mooring Ropes**: Deployable stone anchors and dock cleat ropes that lock ships securely in place, preventing shoreline grinding damage.
- [ ] **D1.3 Storm Sail Reefing**: Furling sails during violent gales prevents capsizing and mast structural fracture.

### D2. Ship Customization, Cargo Holds & Maintenance (`seafaring-and-sailing.md`)
*Vanilla Limitation*: Ships have static stats and cannot be upgraded, painted, or customized; ship storage is a fixed internal chest.
- [ ] **D2.1 Modular Ship Upgrades**: Install reinforced dragon figureheads (ramming damage), hull copper plating (durability against serpents), and rowing canopies.
- [ ] **D2.2 Physical Cargo Tiedowns**: Lash carts, timber crates, and caged livestock securely onto the open deck of the Karve and Longship.
- [ ] **D2.3 On-Board Camp Cookers**: Install a small brazier on large vessels for basic underway cooking and resting comfort during long oceanic voyages.

### D3. Meteorology, Dynamic 2D Wind Fields & Storms (`meteorology-weather-and-wind-dynamics.md`)
*Vanilla Limitation*: Wind is a single 100% uniform global vector across the entire game world; wind never varies between islands.
- [ ] **D3.1 Spatial 2D Perlin Wind Fields**: Wind direction and intensity vary across the world map; local squalls, doldrums, and trade wind corridors.
- [ ] **D3.2 Thermal Sea Breezes & Coastal Drafts**: Landmasses generate onshore breezes during the day and offshore breezes at night, creating realistic coastal sailing dynamics.
- [ ] **D3.3 Severe Nautical Squalls**: Rogue waves, water spouts, and thunder squalls that challenge navigational mastery.

### D4. Hydrology, Multi-Elevation Water & Runoff (`hydrology-and-fluid-simulation.md`)
*Vanilla Limitation*: Water exists solely as an infinite flat plane at $Y = 30\text{m}$; rivers cannot flow downhill; mountain streams and high lakes cannot exist.
- [ ] **D4.1 2.5D Surface Water Runoff Solver**: Simulate rainwater runoff down hillsides and trenches, forming temporary puddles, mud bogs, and swollen streams.
- [ ] **D4.2 High-Elevation Tarn Basins**: Support elevated alpine lakes and cascading waterfalls using secondary water surface planes.
- [ ] **D4.3 Sluice Gates & Aqueducts**: Build wooden flumes to channel water into settlement waterwheels and defensive moats.

### D5. Marine Fauna, Ocean Serpents & Whaling (`marine-fauna-serpents-and-ocean-hunting.md`)
*Vanilla Limitation*: Ocean serpents sink rapidly upon death, losing their heavy scales and trophies to the ocean abyss; oceans feel empty between serpent spawns.
- [ ] **D5.1 Buoyant Serpent Carcasses & Whaling**: Defeated marine monsters float on the surface; players can board the floating carcass to butcher meat, blubber, and scales.
- [ ] **D5.2 Ship-Mounted Harpoon Winches**: Mount physical harpoon ballistas on longship bows to reel in thrashing leviathans and sea beasts.
- [ ] **D5.3 Living Oceanic Megafauna**: Non-hostile whales, schools of porpoises, and migrating giant turtles that breathe life into long voyages.

### D6. Fishing, Aquatic Biology & Tidal Weirs (`fishing-aquatic-biology-and-angling.md` / `fishing-aquatic-ecology-and-angling.md`)
*Vanilla Limitation*: Fishing requires purchasing bait from Haldor; fish often beach themselves on shores; minigame is pure stamina attrition.
- [ ] **D6.1 Primitive Bone Hooks & Foraged Bait**: Craft fishing rods and bone hooks early; dig earthworms from mud and harvest grubs from tree stumps.
- [ ] **D6.2 Physical Spear-Fishing**: Spear fish directly in shallow coastal waters and streams using flint/iron spears.
- [ ] **D6.3 Tidal Fish Weirs & Traps**: Construct wooden wicker basket traps and tidal stone weirs along shorelines to automatically catch coastal fish during high tide.

---

## Pillar E: Settlements, Construction, Logistics & Mining

### E1. NPC Companions, Villagers & Settlement Thralls (`npc-companions-and-settlement-ai.md`)
*Vanilla Limitation*: Valheim's world is sterile of friendly humanoids; tames only fight or reproduce; all manual base chores fall on the player.
- [ ] **E1.1 Autonomous Settlement Workers**: Rescue freed thralls or hire Norse villagers who use `VikingAI` affordance slots to chop wood, tend smelters, feed livestock, and plant crops.
- [ ] **E1.2 Dedicated NPC Companion Follower**: A customizable shieldmaiden or warrior companion who levels up skills, equips crafted gear, and assists in dungeon expeditions.
- [ ] **E1.3 Village Morale & Housing**: Villagers require sheltered beds, diverse food rations, and hearthside comfort to maintain high labor productivity.

### E2. Logistics, Networked Portals & Transit Costs (`logistics-portals-and-material-transport.md`)
*Vanilla Limitation*: Portals require rigid 1:1 tag string matching; players build massive "portal hubs" of dozens of gates; zero transit cost or energy requirements.
- [ ] **E2.1 Dial-A-Destination Portal UI**: A single physical portal gate can connect to any discovered destination via a dropdown map interface (`XpandedPortal`).
- [ ] **E2.2 Distance & Mass Energy Consumption**: Portals consume fuel (e.g. Greydwarf eyes, Surtling cores, Eitr) proportional to travel distance and carried weight.
- [ ] **E2.3 Portal Instability & Transit Sickness**: Rapid back-to-back teleportation causes temporary disorienting debuffs or attracts wandering dimensional creatures.

### E3. Structural Integrity, Building Physics & Compression (`structural-integrity-and-building-physics.md`)
*Vanilla Limitation*: Structural stability is a simple graph distance-to-ground formula; physics ignores mass compression, cantilevers, and shear forces.
- [ ] **E3.1 Masonry Compression & Arch Physics**: Stone and brick structures gain stability when configured into compression arches, buttresses, and vaults.
- [ ] **E3.2 Realistic Timber Joist Spanning**: Horizontal wooden beams require vertical post support at realistic structural spans.
- [ ] **E3.3 Foundation Grounding Depth**: Deep-driven wooden foundation piles provide greater vertical structural support on soft marsh soils.

### E4. Weathering, Rain Rot & Protective Maintenance (`weathering-decay-and-structural-maintenance.md`)
*Vanilla Limitation*: Uncovered wood rots down to 50% HP in rain and stops decaying forever; repairing with the hammer is instantaneous and 100% free.
- [ ] **E4.1 Pine Tar Water Repellent**: Coat exposed wooden beams, roofs, and docks with boiled pine tar to render them permanently waterproof.
- [ ] **E4.2 Progressive Structural Collapse**: Untreated wooden structures exposed to rain decay completely to 0% and collapse into salvaged debris if neglected.
- [ ] **E4.3 Material Repair Costs**: Hammer repairs consume small amounts of resin, wood, and stone depending on structural damage.

### E5. Smelting, Kilns & Industrial Metallurgy (`smelting-kilns-and-metallurgical-refining.md`)
*Vanilla Limitation*: Smelters hold only 20 ore/coal; refined metal bars drop loose onto the ground as physics clutter; hoppers must be manually loaded one item at a time.
- [ ] **E5.1 Direct Container Chute-to-Chest Routing**: Connect smelters and kilns directly to adjacent storage chests for automated feeding and bar collection.
- [ ] **E5.2 Crucible Alloying & Tool Casting**: Smelt copper and tin together in an alloy crucible to cast bronze bars directly, bypassing manual 2:1 crafting menus.
- [ ] **E5.3 High-Capacity Blast Furnaces**: Upgraded stone blast furnaces with high-capacity hoppers capable of batch-smelting bulk ores.

### E6. Mining, Geology & Subterranean Excavation (`mining-geology-and-prospecting.md` / `mining-metallurgy-and-geological-excavation.md`)
*Vanilla Limitation*: Copper veins are massive 2.5D spheres that require digging tedious trenches; floating ore segments hang in mid-air due to raycast collision flaws.
- [ ] **E6.1 Structural Vein Collapse (Pop-Mining Fix)**: Hollowed-out ore deposits fracture and collapse dynamically into collectable chunks when their primary foundation anchors are severed.
- [ ] **E6.2 Directional Blasting Powder**: Craft black powder charges to shatter large rock and ore clusters in a single explosive blast.
- [ ] **E6.3 Geological Prospecting Tools**: Geological dowsing rods and prospector picks that reveal vein purity, depth, and ore seam trajectories.

### E7. Inventory Logistics, Storage & Physical Hauling (`inventory-logistics-and-container-storage.md`)
*Vanilla Limitation*: Moving 500 lbs of metal requires tedious manual drag-and-drop between chests; encumbrance completely freezes player movement instantly.
- [ ] **E7.1 Progressive Encumbrance Curve**: Exceeding max carry weight smoothly slows movement speed and increases stamina consumption rather than causing a complete dead stop.
- [ ] **E7.2 Smart Chest Stacking & Auto-Deposit**: 1-click button to deposit all matching inventory items into nearby chests within base radius.
- [ ] **E7.3 Physical Heavy Hauling Crates**: Two-man wooden crates that allow players or NPC thralls to lift and carry bulk ore stacks together.

### E8. Landscaping, Paved Roads & Highway Engineering (`landscaping-paved-roads-and-terrain-leveling.md`)
*Vanilla Limitation*: Paved stone and dirt roads provide zero movement speed or stamina benefits in vanilla Valheim; carts suffer extreme friction on all surfaces.
- [ ] **E8.1 Highway Velocity & Stamina Buffs**: Traveling on paved stone roads grants a +25% sprint speed bonus and -30% run stamina reduction; dirt paths grant +15% sprint speed.
- [ ] **E8.2 Cart Friction Reduction**: Carts roll with minimal rolling resistance on paved roads, enabling heavy transport over long distances.
- [ ] **E8.3 Procedural Desire Paths**: Frequently walked player and cart routes naturally pack down grass into dirt trails over time.

### E9. Bridges, Scaffolding & Vertical Ascent (`bridges-scaffolding-and-vertical-ascent.md`)
*Vanilla Limitation*: Constructing bridge supports in deep water forces the player into a helpless swimming state; building tall towers requires tedious temporary wooden framing.
- [ ] **E9.1 Reusable Modular Scaffolding**: Lightweight wooden scaffolding pieces that snap together rapidly and collapse into a single inventory stack when dismantled.
- [ ] **E9.2 Deep-Water Foundation Pilings**: Extended stone and core-wood pilings that can be driven into deep seabed from the surface of a raft or boat.
- [ ] **E9.3 Mechanical Rope Hoists & Elevators**: Winch-driven wooden platforms that lift players and carts vertically up cliff faces and tall towers.

### E10. Voxel Terrain Systems & Compaction (`voxel-systems-and-terrain-modification.md`)
*Vanilla Limitation*: Terrain modifications are clamped to $\pm 8\text{m}$ vertical offsets; heavy terraforming creates massive `TerrainComp` save-bloat that tanks base framerates.
- [ ] **E10.1 Terrain Modification Optimizer**: Aggressively merge and optimize terrain delta vertices to maintain 60+ FPS in extensively terraformed bases.
- [ ] **E10.2 Natural Terrain Restoration Tools**: Rake tool options that cleanly restore modified terrain back to procedural baseline, reducing save-file size.
- [ ] **E10.3 True Subterranean Tunneling**: Enable tunneling through bedrock to create true underground caverns without surface open-cut trenches.

### E11. Armor Stands, Weapon Displays & Armories (`armor-stands-weapon-racks-and-armory-storage.md`)
*Vanilla Limitation*: Armor stands require tedious piece-by-piece equipping; weapon racks hold only one single item; swapping combat loadouts takes minutes.
- [ ] **E11.1 1-Click Quick-Shift Loadout Swap**: Interact with an armor stand to instantly swap your currently equipped armor and weapons with the stand's loadout.
- [ ] **E11.2 Multi-Weapon Armory Racks**: Wall-mounted racks that hold sets of 5 weapons (spears, shields, bows) in an authentic Norse armory display.
- [ ] **E11.3 Loadout Preset Profiles**: Save distinct equipment presets (Mining, Boss Combat, Sailing, Stealth) switchable at any wardrobe furniture piece.

### E12. Interior Textiles, Banners & Hearthside Comfort (`interior-textiles-banners-and-hearthside-comfort.md`)
*Vanilla Limitation*: Banners and rugs have fixed colors; domestic textiles offer trivial flat comfort values; weaving is non-existent.
- [ ] **E12.1 Clan Heraldry & Custom Loom Weaving**: Craftable upright looms that allow players to weave custom color-patterned clan banners and cloaks.
- [ ] **E12.2 Woolen Blankets & Down Pillows**: Combine sheep/lox wool with bird feathers to craft luxury bedding that accelerates resting recovery.
- [ ] **E12.3 Insulating Wall Tapestries**: Hanging tapestries on exterior walls traps warmth, preventing heat leakage during winter blizzards.

### E13. Raids, Base Sieges & Fortifications (`raids-and-base-defense.md`)
*Vanilla Limitation*: Raids spawn randomly near player bases, with enemies immediately attacking exterior walls and workbenches with simple brute force.
- [ ] **E13.1 Intelligent Siege Tactics**: Raiding parties include sappers with pickaxes, ranged archers who target defenders on battlements, and battering rams against gates.
- [ ] **E13.2 Raid Scouting & Warning Phase**: Warning horns or scout sightings give players 2 minutes to man battlements, light braziers, and arm ballistas.
- [ ] **E13.3 Dynamic Perimeter Defense**: Enemies prioritize attacking defensive gates and palisades over random isolated crafting benches.

### E14. Beekeeping, Apiculture & Terroir Honey (`beekeeping-apiculture-and-honey.md`)
*Vanilla Limitation*: Beehives hold a maximum of 4 honey; hives require 25% open sky; all honey is generic and identical.
- [ ] **E14.1 Flora-Specific Terroir Honey**: Beehives produce distinct honey varieties depending on nearby flowers and crops (Heather Honey, Clover Honey, Pine Wild Honey).
- [ ] **E14.2 Beeswax Waterproofing & Candles**: Extract beeswax for candle lighting, bowstring conditioning, and waterproof leather sealing.
- [ ] **E14.3 High-Capacity Apiary Boxes**: Stackable wooden supers allowing hives to store up to 20 honey before requiring collection.

---

## Pillar F: Agriculture, Forestry, Husbandry & Genetics

### F1. Agriculture, Crop Cultivation & Soils (`agriculture-and-crop-cultivation.md` / `farming-cultivation-crops-and-agriculture.md`)
*Vanilla Limitation*: Planting crops is a tedious single-click clickfest; plants die instantly if placed 1 millimeter too close; crops grow only in their hardcoded biomes.
- [ ] **F1.1 Grid Snapping & Multi-Seed Planters**: Cultivator modes allowing $3\times 3$ or $5\times 5$ multi-seed planting with guaranteed optimal spacing.
- [ ] **F1.2 Microclimate Soil Fertilization**: Enriched compost and ash fertilizing that allows cold-weather crops (Barley, Flax) to grow in Meadow farms.
- [ ] **F1.3 Harvesting Scythe**: Craftable two-handed harvesting scythe that cuts and collects entire mature crop fields in wide sweeping strokes.

### F2. Forestry, Woodcutting & Directional Felling (`forestry-woodcutting-and-tree-propagation.md`)
*Vanilla Limitation*: Tree falling direction is random or influenced by wind; dead stumps never decompose and clutter forests indefinitely.
- [ ] **F2.1 Directional Notch Felling**: Chopping a wedge on one side of a tree trunk guarantees it falls precisely in that direction.
- [ ] **F2.2 Stump Decomposition & Wild Seed Dispersal**: Tree stumps slowly rot away into soil nutrients; mature trees drop wild cones that naturally sprout saplings over seasons.
- [ ] **F2.3 Lumberjack Cant Hooks**: Tools for rolling and maneuvering heavy logs into transport positions.

### F3. Falling Trees, Kinetic Collisions & Logging Hazards (`falling-trees-and-kinetic-physics.md`)
*Vanilla Limitation*: Falling trees inflict crushing damage on the player, but are easily cheesed to shatter other trees; logs roll unpredictably down slopes.
- [ ] **F3.1 Kinetic Tree Bowling Overhaul**: Falling trees realistically splinter, lodge into branches, and transfer momentum into neighboring trees.
- [ ] **F3.2 River Log Fluming**: Roll cut logs into downhill rivers and flumes to float lumber downstream to your coastal settlement sawmill.
- [ ] **F3.3 Realistic Crushing Lethality**: Tree strikes deliver authentic blunt trauma and stagger, rewarding careful logging technique.

### F4. Animal Husbandry, Domestication & Active Subdual (`animal-husbandry-and-domestication.md`)
*Vanilla Limitation*: Taming involves dropping food on the ground and hiding in a sneak squat for 30 minutes; animals in pits tame through walls.
- [ ] **F4.1 Active Subdual & Taming Minigames**: Tame beasts through active subdual (lasso roping, mounting bucking stallions, feeding treats by hand).
- [ ] **F4.2 Feeding Troughs & Herd Management**: Central wooden feeding troughs that automatically sustain nearby herds without loose food item clutter.
- [ ] **F4.3 Livestock Shelter Requirements**: Tamed animals require dry straw bedding and shelter to breed; exposure to cold or rain halts reproduction.

### F5. Beast Genetics, Selective Breeding & Mutations (`beast-genetics-selective-breeding-and-mutations.md`)
*Vanilla Limitation*: Breeding offspring are identical copies of parent star levels; no genetic diversity, size variation, or visual mutations exist.
- [ ] **F5.1 Mendelian Genetic Alleles**: Offspring inherit distinct genetic traits from both parents (stamina pool, sprint speed, carry capacity, aggression, coat color).
- [ ] **F5.2 Phenotypic Coat Variations**: Breed rare wolf coat colors (Silver, Midnight Black, Red, Timber Grey) and lox horn configurations.
- [ ] **F5.3 Inbreeding Depression & Hybrid Vigor**: Crossing distinct wild bloodlines produces robust, vigorous offspring; repetitive inbreeding causes stunted growth.

---

## Pillar G: World Generation, Dungeons, Navigation & Economy

### G1. World Generation, Radial Biomes & River Basins (`world-generation-and-biome-layouts.md`)
*Vanilla Limitation*: Biomes distribute in rigid concentric rings around the world center; rivers are narrow sea-level cuts; continents feel repetitive.
- [ ] **G1.1 Continental Tectonic Landmasses**: Generate massive, distinct continents separated by vast navigable oceans rather than scattered archipelagos.
- [ ] **G1.2 Dynamic River Networks**: Rivers that genuinely flow from inland mountain springs down into coastal fjords.
- [ ] **G1.3 Climate-Driven Biome Placement**: Biomes placed based on elevation, moisture, and temperature gradients rather than purely distance from center.

### G2. Procedural Dungeons & Seamless Caverns (`dungeon-generation-and-interior-spaces.md` / `dungeons-interior-generation-and-procedural-caves.md`)
*Vanilla Limitation*: Dungeons load as separate instances high in the sky ($Y > 3000\text{m}$); once cleared, crypts remain permanently sterile and empty.
- [ ] **G2.1 Seamless Open-World Caverns**: Enter caves and crypts without loading screens directly into the hillside bedrock.
- [ ] **G2.2 Subterranean Strata & Vertical Descents**: Deep multi-level crypts with crumbling staircases descending into lethal lower depths.
- [ ] **G2.3 Dungeon Re-Inhabitation & Dynamic Respawns**: Cleared dungeons slowly re-populate with bandit outlaws, spider nests, or wandering undead over in-game weeks.

### G3. Ashlands Boiling Seas & Magma Thermodynamics (`ashlands-boiling-seas-and-lava-physics.md`)
*Vanilla Limitation*: Ashlands water boiling is a binary ship-damage trigger; Flametal spires permanently sink upon mining; lava kills instantly.
- [ ] **G3.1 Cryomantic Water Cooling**: Cool boiling waters and lava flows using Frost staves or ice bombs to create temporary traversable basalt crusts.
- [ ] **G3.2 Geothermal Forges**: Construct specialized workshops adjacent to magma vents that harness intense geothermal heat for instantaneous smelting.
- [ ] **G3.3 Magma Crust Mining**: Mine Flametal nodes from stable cooled crusts without losing raw ore into the molten depths.

### G4. Cartography, Optical Line-of-Sight & Horizon Revealing (`cartography-exploration-and-world-mapping.md`)
*Vanilla Limitation*: Map fog-of-war clears in a flat 100m radius around the player regardless of elevation; climbing a mountain peak reveals no further than walking in a dense forest.
- [ ] **G4.1 Elevation-Based Horizon Revealing**: Climbing mountain summits and ship crow's nests reveals vast horizons across miles of ocean and coastlines.
- [ ] **G4.2 Diegetic Navigational Tools**: Craftable sunstones (find sun through fog), astrolabes, and navigational charts.
- [ ] **G4.3 Cooperative Cartography Tables**: Share discovered terrain, player notes, and points of interest via interactive settlement map tables.

### G5. Astronomy, Celestial Mechanics & Time (`astronomy-celestial-mechanics-and-time.md`)
*Vanilla Limitation*: Day and night cycle is a fixed 1200-second loop; night is heavily compressed; stars are static skybox textures.
- [ ] **G5.1 Seasonal Axial Tilt & Day Length**: Summer days feature extended sunlight and brief twilight; winter nights are long, freezing, and oppressive.
- [ ] **G5.2 Diegetic Rune Sundials**: Craft carved stone sundials that cast accurate solar shadows to track the time of day.
- [ ] **G5.3 Lunar Phases & Tide Cycles**: Moon phases influence night brightness, ocean wave tides, and nocturnal monster aggression.

### G6. Trade, Merchant Caravans & Regional Economy (`trade-economy-and-merchant-caravans.md`)
*Vanilla Limitation*: Haldor stands motionless in a single spot; auto-sells items for fixed gold; zero price fluctuation or economic depth exists.
- [ ] **G6.1 Regional Supply & Demand Price Elasticity**: Coastal traders pay high gold for inland ores and furs; inland mountain posts pay top coin for fish and sea salt.
- [ ] **G6.2 Traveling Merchant Caravans**: Haldor and Hildir send pack-lox caravans across paved highways between biomes that players can escort for bounty rewards.
- [ ] **G6.3 Currency Sinks & Banking**: Invest gold into settlement treasuries to hire guards, fund infrastructure, and earn merchant trade dividends.

### G7. Hildir's Quests, Bounties & Outlaw Strongholds (`hildir-quests-smugglers-and-clothing.md`)
*Vanilla Limitation*: Hildir offers 3 static chest delivery quests; once completed, her shop offers cosmetic vanity clothing with zero mechanical stats.
- [ ] **G7.1 Procedural Bounty Contracts**: Accept dynamic bounty hunting contracts targeting rogue Viking warbands and minibosses with unique modifiers.
- [ ] **G7.2 Functional Viking Garb**: Upgrade Hildir's tunics and dresses with subtle stealth, bartering, and warmth attributes.
- [ ] **G7.3 Outlaw Fortresses**: Converted procedural ruins occupied by hostile Viking renegades with archers and barricades.

### G8. Dvergr Outposts, Guardstones & Resource Barter (`dvergr-rogues-and-mistlands-resource-warfare.md`)
*Vanilla Limitation*: The only way to obtain Eitr extractors is to pickaxe Dvergr guardstones and slaughter the friendly dwarves, or cheese Gjalls into destroying their towers.
- [ ] **G8.1 Peaceful Barter Contracts**: Trade high-tier metals, gourmet foods, and gems with Dvergr outpost commanders to peacefully purchase Eitr extractors.
- [ ] **G8.2 Outpost Defense Alliances**: Help Dvergr defend their bastions from Seekers to earn reputation, mercenary escort contracts, and access to their crafting stations.
- [ ] **G8.3 Diplomatic Reputation System**: Committing crimes against Dvergr triggers faction hostility across the entire biome.

---

## Pillar H: Senses, AI Behavior, Athletics & Audio-Visuals

### H1. Enemy AI, Tactical Flanking & Pack Coordination (`enemy-ai-and-combat-behavior.md`)
*Vanilla Limitation*: Wild enemies run directly at the player in single file or run in aimless circles waiting for an attack cooldown; zero pack tactics.
- [ ] **H1.1 Coordinated Pack Surrounding**: Wolves, fulings, and greydwarfs use `VikingAI` spatial grids to flank behind the player, feint attacks, and encircle targets.
- [ ] **H1.2 Intelligent Ranged Skirmishing**: Archers keep maximum distance, retreat when rushed, and use environmental cover.
- [ ] **H1.3 Morale & Tactical Retreat**: Injured enemies or lone survivors flee when their pack alpha is slain, seeking reinforcements from nearby camps.

### H2. Stealth, Sensory Perception & Acoustic Occlusion (`stealth-awareness-and-sensory-perception.md`)
*Vanilla Limitation*: Enemy awareness uses omnidirectional wall-penetrating distance checks; sound ignores physical walls; stealth is purely a stamina drain squat.
- [ ] **H2.1 Directional Raycasted Vision Cones**: Enemies detect players only within realistic forward vision angles ($120^\circ$), modified by ambient light and shadows.
- [ ] **H2.2 Acoustic Structural Attenuation**: Footsteps, weapon swings, and mining clatter are heavily muffled by solid stone walls and closed doors.
- [ ] **H2.3 Graduated Suspicion States**: Enemies investigate suspicious noises or flickering torches before transitioning to full alert combat.

### H3. Locomotion, Stamina Athletics & Highway Speed (`locomotion-stamina-and-athletic-mechanics.md`)
*Vanilla Limitation*: Single stamina pool shared between combat and movement, forcing players into awkward jogging rhythms; climbing slopes causes frustrating slip-sliding.
- [ ] **H3.1 Decoupled Out-of-Combat Travel Stamina**: Exploration running outside combat drains stamina at a drastically reduced rate, eliminating travel frustration.
- [ ] **H3.2 Slope Climbing Grip**: Footwear and athletic skill allow walking up steep slopes without sliding backward.
- [ ] **H3.3 Momentum-Based Sprinting**: Sustained sprinting builds forward momentum, increasing jump distance and knockback on collision.

### H4. Climbing, Mantling & Parkour Mobility (`climbing-mantling-and-vertical-mobility.md`)
*Vanilla Limitation*: Players cannot mantle over low waist-height fences or climb onto docks from the water without full jumping; steep cliff faces are impassable walls.
- [ ] **H4.1 Context Ledge Mantling**: Automatically pull character up onto waist-high ledges, dock edges, and boat hulls from water.
- [ ] **H4.2 Alpine Rock Climbing**: Grip vertical rock faces and scale cliffs using stamina, opening new alpine traversal routes.
- [ ] **H4.3 Throwing Grappling Hooks**: Launch weighted rope hooks onto battlements and cliff summits to ascend vertical terrain.

### H5. Feather Fall, Aerial Gliders & Descent Physics (`feather-fall-gliders-and-aerial-descent.md`)
*Vanilla Limitation*: Feather fall is a static passive floating parachute with zero active flight control; fall damage is binary based on velocity.
- [ ] **H5.1 Active Wing Gliding**: Pitch forward to dive for velocity, pull back to glide across long distances from mountain peaks.
- [ ] **H5.2 Thermal Updraft Surfing**: Ride rising heat plumes above forest fires, bonfires, and magma vents to gain altitude.
- [ ] **H5.3 Craftable Leather Glider Canopies**: Early/mid-game lightweight gliders crafted from deer hide and birch wood.

### H6. Soundscapes, Acoustics & Physical Occlusion (`soundscapes-acoustics-and-audio-ecology.md`)
*Vanilla Limitation*: Audio ignores building structures; standing inside a thick stone castle sounds identical to standing outside in a howling gale.
- [ ] **H6.1 Physical Low-Pass Wall Occlusion**: Thunderstorms, wind, and monster shrieks are muffled authentically when indoors behind closed doors.
- [ ] **H6.2 Hearthside Spatial Acoustics**: Gentle rain pattering on wooden thatch roofs; roaring fireplaces echoing realistically in stone halls.
- [ ] **H6.3 Dynamic Threat-Score Music**: Music transitions smoothly from serene exploration themes to graduated tension and intense battle tracks based on nearby enemy danger ratings.

### H7. UI Frameworks, Native Compendium & Sparse Gauges (`ui-frameworks-and-interface-overhauls.md`)
*Vanilla Limitation*: Third-party UI mods often plaster cluttered, modern MMORPG gauges across the screen, breaking Valheim's atmospheric aesthetic.
- [ ] **H7.1 Native Compendium Integration**: Display all deep combat statistics, status effects, and resist matrices cleanly within Hugin's Compendium (`CharacterStatsGlossaryPanel`).
- [ ] **H7.2 Diegetic Minimalist HUD**: Hide HUD entirely when out of combat; health and stamina appear only when damaged or exerting energy.
- [ ] **H7.3 Immersive Tooltips**: Sparse, high-signal item dossiers utilizing Valheim's native parchment styles and font hierarchies.

### H8. Skaldic Music, Norse War Horns & Performance (`skaldic-music-instruments-and-performance.md`)
*Vanilla Limitation*: Valheim has zero playable musical instruments; campfires lack social performance mechanics.
- [ ] **H8.1 Playable Norse Instruments**: Craftable Tagelharpas, bone flutes, and war drums that play authentic Nordic melodies.
- [ ] **H8.2 War Horn Battle Signals**: Blow bronze horns to rally companions, frighten lesser beasts, and grant temporary armor boosts during raids.
- [ ] **H8.3 Hearthside Skaldic Performance**: Playing music around campfires accelerates resting recovery and grants unique inspiration perks.

### H9. Player Emotes, Gestures & Social Animation (`emotes-gestures-and-animation-blending.md`)
*Vanilla Limitation*: Playing an emote locks the entire character body in place, preventing walking or turning; emotes do not interact with NPCs.
- [ ] **H9.1 Upper-Body Masked Animation Blending**: Wave, cheer, point, and salute while walking, running, or sailing.
- [ ] **H9.2 NPC Social Recognition**: Gesturing to friendly villagers or companions elicits appropriate social responses (waving back, bowing, following).
- [ ] **H9.3 Sitting & Lounging Anywhere**: Sit cross-legged on the ground or lean against walls without requiring constructed chairs.

### H10. Grooming, Hair Growth, War Paint & Barbers (`grooming-beards-hair-and-barber-customization.md`)
*Vanilla Limitation*: Character appearance is frozen forever at character creation; beards clip horribly through armor or disappear entirely under helmets.
- [ ] **H10.1 Natural Beard & Hair Growth**: Hair and beards grow slowly over in-game days, requiring craftable bone grooming kits to trim and braid.
- [ ] **H10.2 Woad War Paint & Body Tattoos**: Apply Celtic/Norse woad tattoos at crafting tables to grant minor environmental or intimidation benefits.
- [ ] **H10.3 Dynamic Helmet Hair Masking**: Tuck long hair and beards neatly into armor collars rather than making characters look bald under helms.

### H11. Runestones, Memorial Inscriptions & Wayfinding (`runestones-lore-and-inscriptions.md`)
*Vanilla Limitation*: Runestones are static pre-written developer texts; Vegvisir runestones act as instant GPS map pins; players cannot carve stone.
- [ ] **H11.1 Player-Carved Memorial Runestones**: Carve persistent Nordic runic inscriptions onto standing stones to memorialize fallen comrades or mark territorial borders.
- [ ] **H11.2 Poetic Riddle Wayfinding**: Replace instant Vegvisir map pins with cryptic directional riddles and landmark navigation clues.
- [ ] **H11.3 Ancient Rune Magic Decryption**: Deciphering ancient world runestones unlocks forgotten crafting recipes, lore entries, and passive blessings.

---

# Section 4: Tactical Roadmap for the 11 Active Repositories

Specify your concrete directives for each active repository currently in development:

| Repository | Current Scope | Strategic Direction / Decision Questions |
| :--- | :--- | :--- |
| **`VikingLib`** | 6-phase damage pipeline, 3-tier math, hit protocol, status effects | **Q1**: Should we implement full binary serialization of active status effects (`SEMan`) into `Player.m_customData` so buffs persist across logouts? *(Yes / No / Defer)*: ______<br>**Q2**: Should we extend the damage pipeline with directional armor hitboxes (Head / Body / Legs)? *(Yes / No)*: ______ |
| **`VikingAI`** | Spatial grid, affordance slots, locomotion, brain pipeline | **Q1**: Should we activate settlement work roles (hauling, smelting, farming) for friendly NPCs/tames? *(Yes / No / Defer)*: ______<br>**Q2**: Should `VikingAI` provide tactical flanking routines to wild creatures by default? *(Yes / Keep Opt-in)*: ______ |
| **`VikingWeapons`** | Weapon archetypes, combo step keys, fallback profiles | **Q1**: Should we implement attack pitch-angle transpilers immediately to fix slope combat whiffs? *(Yes / No)*: ______<br>**Q2**: Should weapon archetypes feature distinct 3-way directional strikes? *(Yes / No / Defer)*: ______ |
| **`VikingSkills`** | Skill channel isolation, custom skill contracts | **Q1**: Should `VikingSkills` build standalone Norse skill trees (Sailing, Seithr Magic, Masonry) or remain a pure developer API? *(Build Trees / Pure API)*: ______ |
| **`VikingClimate`** | Environmental temperature, weather hazards | **Q1**: Should full seasonal cycles (Spring, Summer, Autumn, Winter) with visual snow and agriculture shifts be integrated directly into `VikingClimate`? *(Yes / Separate Mod)*: ______ |
| **`VikingHusbandry`**| Taming mechanics, breeding, livestock | **Q1**: Should Mendelian genetic alleles (coat color, size, speed, temperament) replace binary star cloning? *(Yes / No / Defer)*: ______ |
| **`VikingFoes`** | Enemy tactical combat, token distribution | **Q1**: Should `VikingFoes` introduce dynamic morale and tactical retreat when enemy alphas are killed? *(Yes / No)*: ______ |
| **`VikingWards`** | Base wards, defensive barriers, aura effects | **Q1**: Should wards integrate automated ballista ammunition feeding and protective ballistic domes? *(Yes / No)*: ______ |
| **`RestedRites`** | Rested comfort, campfires, bivouacs | **Q1**: Should comfort calculation switch to room-enclosure structural raycasting? *(Yes / No)*: ______<br>**Q2**: Should portable bedrolls be added for wilderness resting? *(Yes / No)*: ______ |
| **`XpandedPortal`** | Portal transit costs, weight limits | **Q1**: Should `XpandedPortal` transition to a dial-a-destination UI to eliminate portal hub clutter? *(Yes / No)*: ______<br>**Q2**: Should metal transport costs scale dynamically by distance and carried mass? *(Yes / No)*: ______ |
| **`VikingFactions`**| Faction relationships, infighting | **Q1**: Should player reputation with Dvergr and other humanoid factions be tracked dynamically and exposed to gameplay dialogue? *(Yes / No)*: ______ |

---

# Section 5: Standalone Mod Scaffolding Ballot

Based on the 77 research dossiers, which **3 to 5 new standalone mods** should be scaffolded next into ``?

Rank your top 5 candidates:
1. Candidate 1: __________________________________________________
2. Candidate 2: __________________________________________________
3. Candidate 3: __________________________________________________
4. Candidate 4: __________________________________________________
5. Candidate 5: __________________________________________________

*Suggested Scaffolding Archetypes*:
- **`VikingNautical`**: Multi-crew rowing, physical anchors, sail reefing, buoyed serpent whaling, and ship customization.
- **`VikingColony`**: Autonomous NPC thralls, settlement tasking, communal feast platters, and village housing morale.
- **`VikingSeithr`**: Early-game ritual cantrip staves, innate base Eitr scaling, and rune-carving progression.
- **`VikingCommerce`**: Traveling merchant caravans, regional price elasticity, and Hildir outlaw bounty contracts.
- **`VikingAthletics`**: Context ledge mantling, alpine rock climbing, momentum sprint leaps, and slope grip.
- **`VikingAcoustics`**: Physical low-pass acoustic wall occlusion, dynamic threat music, and playable skaldic instruments.

---

# Section 6: Structured Response Ballot

Copy and complete this response block to set the project's strategic roadmap:

```markdown
### STRATEGIC ROADMAP RESPONSE BALLOT

#### Section 1: Vision & Friction
- 1.1 Core Fantasy: [A / B / C / D / E]
- 1.2 Teleportation: [Vanilla / Earned / Mass-Cost / Unrestricted]
- 1.2 Nutrition: [Decay / Plateau / Dynamic-Metabolism]
- 1.2 Death Penalty: [Hardcore / Contextual / Diegetic / Casual]
- 1.2 Repair Cost: [Vanilla Free / Scrap Cost / Field Kits]
- 1.3 Progression: [Horizontal / Vertical / Asymptotic]
- 1.4 Presentation: [Diegetic / Minimalist HUD / Tactical Overlay]

#### Section 2: Architecture & Constraints
- 2.1 Asset Policy: [Strict Code-Only / Kitbashing / Full Assets]
- 2.2 Distribution: [Decoupled Micro-Mods / Monolithic / Core+Packs]
- 2.3 Networking: [Symmetric Universal / Server Authority / Solo First]
- 2.4 Persistence: [m_customData / Hybrid ZDO / Sidecar DB]

#### Section 3: Top 3 Pillar Priorities (Rank 1st, 2nd, 3rd)
- 1st Priority Pillar: [Pillar Letter & Name]
- 2nd Priority Pillar: [Pillar Letter & Name]
- 3rd Priority Pillar: [Pillar Letter & Name]

#### Section 4: Active Repository Directives
- VikingLib Status Effect Persistence: [Yes / No / Defer]
- VikingAI Settlement Tasks: [Yes / No / Defer]
- VikingWeapons Slope Pitching: [Yes / No]
- VikingSkills Skill Trees: [Build Trees / Pure API]
- VikingClimate Seasons: [Yes / Separate Mod]
- VikingHusbandry Genetics: [Yes / No]
- VikingFoes Dynamic Morale: [Yes / No]
- VikingWards Ballista Logistics: [Yes / No]
- RestedRites Room Raycasting: [Yes / No]
- XpandedPortal Dial UI: [Yes / No]
- VikingFactions Reputation: [Yes / No]

#### Section 5: Top 3 Scaffolding Candidates
1. __________________________________________________
2. __________________________________________________
3. __________________________________________________

#### Immediate Next Sprint Focus:
[Foundational Combat Polish / Settlement AI / Survival Depth / New Mod Scaffolding]
```
