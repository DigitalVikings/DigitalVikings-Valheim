## In-Game Visual Foe Bestiary
- Add a visual bestiary tab inside `VikingHub` showcasing every creature's resistances, attack damage types, attack impact force, flinch rules, combat immunities (bleed, concussion, exposed), poise, cleave, and afflictions so players can learn creature identities diegetically instead of reading external tables.
- Consider optional progressive discovery as players encounter or defeat creatures, plus visibility for enemies added by other mods and alignment with the Studio Command Center bestiary tool.

## Tabulate Enemy Attack Impact Force
- Tabulate per-creature and per-attack kinetic impact values for blocking (heavy Troll/Lox vs light Deathsquito/Skeleton Archer) using `VikingLib`'s kinetic impact override hooks instead of the default `m_pushForce` heuristic.
- Evaluate block pushback feel once tabulated impact values are wired up.

## Enemy Flinch Rules & Combat Immunities
- Baseline Valheim 1.0 creature immunities (bleed, concussion, `Exposed`, and flinch) are registered in `VikingFoes`.
- Remaining work: tabulate per-creature flinch breakpoint thresholds and do a fine-grained review across all remaining biomes and variants.
