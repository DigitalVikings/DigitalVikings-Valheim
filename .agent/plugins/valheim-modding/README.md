# Valheim Modding Framework Plugin

This plugin serves as the authoritative developer reference, architectural guide, reverse-engineering toolkit, and skill suite for developing **Valheim BepInEx and Jötunn mods**.

---

## Component Skills

| Skill | Description | Focus Area |
| :--- | :--- | :--- |
| **`valheim-modding`** | Central index, quick reference, and navigational hub for Valheim modding. | Overview & Directory |
| **`valheim-architecture`** | Core design philosophy: Declarative registries, snapshot state, native illusion UI, and persistence boundaries (`m_customData` vs `ZDO`). | Mod Architecture |
| **`valheim-runtime-patterns`** | HarmonyX guidelines, declaring types, virtual dispatch traps, `FieldRefAccess`, `CodeMatcher` transpilers, VFX lifecycles, and physics. | Runtime Hooks & Patches |
| **`valheim-reverse-engineering`** | Autonomous static CIL analysis, Mono.Cecil inspection, UnityFS asset extraction, and hardcoded bytecode traps. | Static Analysis & Decompilation |
| **`valheim-toolchain-scaffolding`** | SDK-style `.csproj` setup, `Environment.props`, automated scaffolding (`scaffold-mod.ps1`), build automation, and Jötunn server sync. | Build Automation & Toolchain |

---

## Offline Autonomous Tooling (`scripts/`)

The plugin includes self-contained, offline PowerShell and .NET tools located in `scripts/`:

### 1. `inspect-assembly.ps1`
Decompile C# source (`-Decompile`) or CIL bytecode, inspect classes across all Valheim & Jötunn assemblies, trace method call sites, find field reads/writes, and run static CIL engine-bug audits offline:
```powershell
# Decompile a method or class to readable C# source code (-Decompile / -d)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type ZNet -Method LoadWorld -Decompile

# Decompile a specific method to raw CIL bytecode
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type Attack -Method DoMeleeAttack

# Inspect class structure, fields, and method signatures (across assembly_valheim, assembly_utils, assembly_guiutils, Jotunn, etc.)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type ZInput

# Trace all call sites across the game assembly
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -CallsTo ModifyDamage

# Find all reads/writes to a specific private or public field
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -FieldAccess m_currentAttackCainLevel

# Run a static CIL engine-bug audit on a compiled mod DLL (-Quiet prints only if issues exist)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -AuditMod "C:\path\to\MyMod.dll" -Quiet

# Informational lookup: query which Top-100 Thunderstore mods patch a method or functional system
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -WhoPatches Character.RPC_Damage
```

### 2. `inspect-assets.ps1`
Inspect any prefab's GameObject hierarchy and serialized MonoBehaviour fields, search SoftRef asset manifests, or query Valheim's embedded English localization dictionary offline:
```powershell
# Inspect a prefab's GameObject hierarchy, layers, active flags, and MonoBehaviour fields
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Prefab piece_chest_wood

# Look up vanilla $localization keys and English text from resources.assets
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Localization item_backstab

# Search SoftRef asset manifests (and automatically inspect matched ItemDrop weapons)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Search axe
```

### 3. `scaffold-mod.ps1`
Scaffolds a complete, ready-to-build, ready-to-deploy, ready-to-package Valheim mod in seconds (automatically runs `-AuditMod -Quiet` on build):
```powershell
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\scaffold-mod.ps1" -ModName "MyNewMod"
```

---

## Development Invariants (`rules/AGENTS.md`)
1. **Never Mutate `item.m_shared`**: Prevents permanent global prefab corruption in `ObjectDB`.
2. **Target Declaring Types**: HarmonyX requires base declaring types, not derived classes.
3. **Patch Exact Overriding Classes**: Virtual method overrides on intermediate classes must be targeted directly.
4. **Surgical Transpilers**: Use `CodeMatcher` rather than rewriting 100+ line vanilla methods.
5. **Autonomous Offline Reverse Engineering**: Use `inspect-assembly.ps1` (`-Decompile`, `-AuditMod`) and `inspect-assets.ps1` (`-Prefab`, `-Localization`, `-Search`); never ask the user to decompile.
6. **VFX Lifetime Management**: Guard spawned particle effects with `TimedDestruction` / `Destroy(vfx, 5f)`.
7. **RPC Deserialization Object Identity**: Treat deserialized `HitData` as distinct instances across network RPC boundaries.
8. **ZDO & ZDOID Persistence Safety**: Never persist session-volatile `ZDOID`s across sessions or call local-only `ZDO.Remove*` for networked state.
9. **Harmony Coexistence & Finalizer Safety**: Guard side-effecting prefixes with `bool __runOriginal`, restore temporary state in `[HarmonyFinalizer]`, and use `_harmony.UnpatchSelf()`.
10. **Zero Per-Frame Scene / ZDO Scans**: Never call `FindObjectsOfType*` or `ZDOMan.GetAllZDOsWithPrefab*` in `Update` or periodic timers.
