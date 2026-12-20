# Valheim Reverse Engineering & Static Analysis Reference

Valheim's game logic is compiled into managed Common Intermediate Language (CIL) bytecode inside `valheim_Data/Managed/assembly_valheim.dll`. This makes the game inspectable offline without launching the client or requiring player assistance.

---

## 1. Offline Inspection CLI (`inspect-assembly.ps1`)

Located in `plugins/valheim-modding/scripts/inspect-assembly.ps1`:

```powershell
# Decompile a method or class to readable C#
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type ZNet -Method LoadWorld -Decompile

# Decompile a method to raw CIL bytecode (for CodeMatcher transpilers)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type Attack -Method DoMeleeAttack

# Inspect class structure, fields, and signatures
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Type ZInput

# Trace all callers of a method
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -CallsTo ModifyDamage

# Find all field reads (ldfld) and writes (stfld)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -FieldAccess m_currentAttackCainLevel

# Run static CIL engine-bug audit on compiled mod DLL (-Quiet outputs only errors/warnings)
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -AuditMod "path\to\MyMod.dll" -Quiet

# Reconnaissance: See which Top-100 mods patch a method
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -WhoPatches Character.RPC_Damage

# Download and decompile public Thunderstore mods
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assembly.ps1" -Thunderstore "Wubarrk/Shadows_Of_Midgard" -Type "VisibilitySystem" -Decompile
```

---

## 2. Asset & Localization Inspector (`inspect-assets.ps1`)

Located in `plugins/valheim-modding/scripts/inspect-assets.ps1`:

```powershell
# Inspect GameObject child hierarchy, active flags, and MonoBehaviour fields
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Prefab Boar

# Search SoftRef manifests for prefabs and weapon stats
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Search axe

# Look up native localization tokens and English text from resources.assets
powershell -ExecutionPolicy Bypass -File ".agent\plugins\valheim-modding\scripts\inspect-assets.ps1" -Localization item_backstab
```

---

## 3. Static Engine-Bug Audit Rules (`-AuditMod`)

Validates compiled mod DLLs against 15 static CIL engine-correctness checks:
- `harmony-derived-target`: Flags patching `Player` when method is declared on `Character`/`Humanoid`.
- `harmony-virtual-base-trap`: Flags patching `StatusEffect` when `SE_Stats` overrides the method.
- `mutates-shared-data`: Flags `stfld` writes to `ItemDrop.ItemData.SharedData`.
- `pays-twice`: Flags resource consumption/spawn prefixes skipping vanilla without checking `__runOriginal`.
- `saves-zdoid` / `zdo-remove-key`: Flags session-volatile `ZDOID` persistence or local-only `ZDO.Remove*`.
- `find-every-frame` / `world-zdo-scan`: Traces up to 6 call depths from `Update`/`FixedUpdate` for `FindObjectsOfType*` and `ZDOMan` scans.
- `container-not-chest` / `recipe-cost` / `inventory-height`: Flags unguarded container scans, missing `m_upgraderResource` checks, and inventory drops.

---

## 4. Hardcoded Engine Traps in Bytecode

1. **Typographical Traps**: Iron Gate typos in fields (e.g. `m_currentAttackCainLevel` missing 'h'). Always verify field names with `-Type <TypeName>`.
2. **Hardcoded Combo Finishers**: `Attack.DoMeleeAttack` hardcodes 3rd-hit `ldc.r4 2` in CIL; requires `CodeMatcher` transpiler to modify.
3. **Multi-Target Cleave Penalty**: When multi-target hit occurs, vanilla divides damage by $N \times 0.75$, capping total damage to all targets at $1.333\times$.
4. **RPC Deserialization Object Identity**: When `Character.Damage` sends an RPC, `Character.RPC_Damage` deserializes a brand-new `HitData` instance. `ReferenceEquals` is always false across the network boundary.
5. **Double Stagger & Backstab Traps**: `Character.RPC_Damage` hardcodes `hit.ApplyModifier(2f)` for stagger and `hit.ApplyModifier(hit.m_backstabBonus)` for backstab. Outgoing damage modifications must neutralize these fields or transpile the opcodes to prevent compounding double multiplication.
