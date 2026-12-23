# VikingWeapons

**VikingWeapons** overhauls Valheim's melee weapons and shields so each weapon class has a distinct combat role and attack identity.

![Spear Pointed Forward](https://raw.githubusercontent.com/DigitalVikings/DigitalVikings-Valheim/main/mods/VikingWeapons/spear_pointed_forward.png)

---

## Weapons

- **Swords (1H)**: Fast primary 3-hit combo dealing slash damage with focused single-target damage and reduced cleave. Secondary thrust deals pierce damage.
- **Axes (1H)**: Primary 3-hit combo dealing slash damage. Secondary overhead chop deals slash damage faster than vanilla and deals bonus chop damage to felled trees and fallen logs.
- **Battleaxes (2H)**: Primary 3-hit combo dealing slash damage with wide sweeping cleave. Secondary pommel jab deals blunt damage with heavy stagger and knockback, and no longer deals chop damage.
- **Clubs & Maces (1H)**: Primary 3-hit combo dealing blunt damage. Secondary uppercut deals blunt damage and heavily amplified damage against staggered enemies.
- **Sledges (2H)**: Primary overhead slam dealing blunt damage in a full area of effect. Adds a fast secondary haft jab dealing blunt damage with high stagger and knockback for quick interrupts.
- **Polearms (Atgeirs)**: Primary 3-hit combo dealing pierce damage. Secondary 360° spin deals slash damage with moderate cleave and knockback instead of guaranteed stagger.
- **Spears (1H)**: Held point-forward in an underhand grip. Primary forward thrust deals pierce damage; secondary switches to an overhand throw.
- **Knives & Daggers (1H)**: Low-stamina flurry primary 3-hit combo dealing slash damage on the first two hits and pierce damage (`2x` unaware ambush) on the thrust finisher. The `6x` unaware ambush bonus is reserved for the piercing secondary leap-strike.
- **Fists & Claws**: Fast primary 2-hit combo with vanilla `4x`/`6x` backstab removed (piercing damage still inherits the standard `2x` unaware ambush bonus). Secondary kick deals blunt damage.

---

## Shields

- **Bucklers**: Lightweight parrying shields. Blocking wears down attacker poise, while timed parries deliver a large retaliatory poise burst.
- **Round Shields**: Balanced shields. Blocking deals steady retaliatory poise damage, and timed parries trigger a strong poise burst.
- **Tower Shields**: Heavy defensive shields that cannot parry. Blocking wears down attacker poise over repeated hits, balanced by a heavier movement speed penalty while equipped.

---

## Combat Overhaul & Armor Durability

- **Combat Mechanics (`02 - Combat Mechanics`)**: Registers the opinionated overhaul preset into `VikingLib` — decoupled Blunt poise/stagger, Slash bleed, Pierce `Exposed` openings, HP-breakpoint Flinch interrupts, `Geometric` cleave scaling, and stacking multi-slice Poison venom.
- **Blocking & Guard (`03 - Blocking & Guard`)**: Linear block budget, `SE_ParryStance` timing window, upfront Raise / continuous Hold guard stamina drain, Tower Shield parry exclusion, and retaliatory shield/weapon poise damage.
- **Armor & Durability (`04 - Armor & Durability`)**: Asymptotic `LinearEHP` physical-only armor mitigation, direct 1:1 normalized armor durability wear with tabulated Q1 per-piece armor and cape durabilities (`+25%`/upgrade), normalized shield wear, and reverse world-object tool wear with Too-Hard metallic clink SFX.

---

## Configuration

Every combat system and weapon family (`01 - General` through `13 - Fists & Claws`) can be toggled or tuned in-game via Configuration Manager, with settings synced from the server in multiplayer. Fine-grained per-step damage, cleave, stagger, guard stamina, and spear model offset sliders are tucked behind Configuration Manager's **Advanced** toggle.

---

*Developed by **DigitalVikings**.*
