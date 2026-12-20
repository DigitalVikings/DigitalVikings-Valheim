---
name: valheim-modding
description: Expert guide, architectural patterns, and runtime lifecycle for developing, patching, building, and packaging Valheim BepInEx and Jötunn mods.
---

# Valheim Modding Framework

The **Valheim Modding Framework** is the authoritative knowledge base and toolkit for developing, patching, and maintaining mods for Valheim using BepInEx and Jötunn.

> **Target Game Baseline**: Valheim is at **1.0** with **Deep North** released. Always treat Ashlands and Deep North content, biomes, weapons, and mechanics as live vanilla content—never as unannounced or future updates.

---

## Technical Reference Guides

Detailed architectural patterns, runtime hooks, asset pipelines, and reverse-engineering instructions are organized in modular reference files:

- [**Runtime Patterns & HarmonyX Engine Hooks**](references/runtime_patterns.md): HarmonyX patching rules, declaring types, virtual dispatch, `FieldRefAccess`, `CodeMatcher` transpilers, `__runOriginal` side-effect guards, `[HarmonyFinalizer]` exception safety, VFX lifecycles, and `m_customData` vs `ZDO` persistence.
- [**Reverse Engineering & Static Analysis**](references/reverse_engineering.md): Offline CIL bytecode inspection, Mono.Cecil analysis, 15 static engine-bug audit rules (`-AuditMod`), asset inspection (`inspect-assets.ps1`), and bytecode traps.
- [**Toolchain, Scaffolding & Packaging**](references/toolchain_scaffolding.md): SDK-style `.csproj`, `Environment.props`, `scaffold-mod.ps1`, automated building and Thunderstore packaging (`build.ps1`), and Jötunn server configuration sync.
- [**Headless Asset & Animation Pipeline**](references/asset_and_animation_pipeline.md): Reference architecture for Unity `6000.0.75f1` batchmode `.bundle` compilation, `PlayableGraph` clip injection, `JVLmock_*` SoftRef shader restoration, and prefab layer/component rules. *(For hands-on asset authoring, activate the dedicated `valheim-assets` skill or dispatch `asset-artist`.)*
- [**Visual & Documentation Design Guides**](references/design_guides.md): 128x128 keystone talent icons (`apply-keystone-art.ps1`), 256x256 3D chiseled Norse thumbnails (`apply-thumbnail-banner.ps1`), and player-centric README guidelines.
- [**Mod Research & Literature Reviews**](references/mod_research.md): Objective literature review methodology, Thunderstore offline search CLI, decompiling third-party mods, and technical white space mapping.
- [**Continual Learning Ledger: Engine Lessons & Traps**](references/lessons_learned.md): Living ledger of discovered Valheim runtime engine bugs, Harmony traps, third-party mod interactions, and architectural solutions.

---

## Autonomous Helper Scripts Quick Reference

The framework provides three offline PowerShell scripts under `scripts/`:

```powershell
# 1. Decompile method or class to readable C# source code (-Decompile) or CIL bytecode offline
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type ZNet -Method LoadWorld -Decompile
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type Attack -Method DoMeleeAttack

# 2. Audit a compiled mod DLL for self-inflicted CIL engine bugs and Harmony traps (-Quiet prints only if issues exist)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -AuditMod "C:\path\to\MyMod.dll" -Quiet

# 3. Informational lookup of which Top-100 Thunderstore mods patch a target method or system
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -WhoPatches Character.RPC_Damage

# 4. Search and inspect 14,000+ Thunderstore mods offline
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\search-mods.ps1" -Query "stamina" -Category "Gameplay" -MinDownloads 5000
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\search-mods.ps1" -Inspect "shudnal/Seasons"

# 5. Inspect any prefab's GameObject hierarchy & MonoBehaviour fields, search assets, or look up $localization keys
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Prefab piece_chest_wood
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Localization item_backstab
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Search axe

# 6. Scaffold a ready-to-build BepInEx + Jötunn mod project (defaults to Author = DigitalVikings)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\scaffold-mod.ps1" -ModName "MyNewMod"

# 7. Boot-test deployed mods headlessly against Valheim Dedicated Server (`VanillaPlus-DEV`, runtime errors + Chainloader/ObjectDB/ZNet check)
powershell -ExecutionPolicy Bypass -File "scripts\verify-runtime.ps1" -FocusMod "MyNewMod"
```
