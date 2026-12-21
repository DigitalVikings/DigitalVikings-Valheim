## Physical triad rework
- Currently blunt inflicts stagger, slash inflicts bleed, and pierce does high direct damage.
- The current pierce effect is boring. Can we think of something better?
- The design needs to also take into account that different enemies are strong/weak against different damage types.

## Block & Stagger-on-Block Streamline
- Review and unify how blocking, parrying, poise, and stagger-on-block interact across `VikingLib` and downstream combat mods so the rules are clear, consistent, and predictable.

## Detailed Stagger Info in Combat Log
- Surface clear stagger damage, poise thresholds, and block/parry stagger outcomes in the combat log to make combat tuning and debugging straightforward.

## Support Staff & Utility Bomb Dossier Details
- Show structured spell metrics in visual dossiers for summoning and support staffs (shield strength, summon caps/scaling, and Eitr/health costs) instead of one-line summaries.
- Enrich utility bomb dossiers with cloud damage-over-time tick rates and applied status effects where not already shown.

## Status Effect HUD, Grouping & Compendium Rework
- Review how status icons are displayed and organized on the HUD: adapt semantic grouping (e.g., buffs, debuffs, cooldowns, and passives/rites) and compact layout options inspired by `StatusGroups`.
- Redesign status icons with cleaner custom artwork and a clutter-free tray inspired by `PerfectStatusHUD`, unifying vanilla effects and all DigitalVikings mods.
- Add a Status Effects Compendium so players can browse icons, categories, and clear explanations of every vanilla and DigitalVikings status effect in-game.
