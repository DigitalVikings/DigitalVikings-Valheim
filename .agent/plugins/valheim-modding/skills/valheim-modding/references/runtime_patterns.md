# Valheim Runtime Patterns & HarmonyX Engine Hooks Reference

HarmonyX is the patching engine used by BepInEx for Valheim. This guide details critical engine traps, performance idioms, and architectural invariants.

---

## 1. HarmonyX Patching Traps

### A. Base Declaring Type Invariant
HarmonyX resolves target methods using `AccessTools.DeclaredMethod`. If a method is declared on a base class (`Character.Jump`, `Character.GetNoiseRange`, `Humanoid.BlockAttack`), patching `Player` directly fails at startup with `Undefined target method`.
- **Rule**: Patch the declaring base type and filter for the instance:
  ```csharp
  [HarmonyPatch(typeof(Character), nameof(Character.Jump))]
  public static class SafeJumpPatch
  {
      public static void Prefix(Character __instance)
      {
          if (__instance != Player.m_localPlayer) return;
          // Local player jump logic
      }
  }
  ```

### B. Intermediate Virtual Override Trap
When an intermediate class overrides a virtual method (such as `SE_Stats.GetTooltipString` overriding `StatusEffect.GetTooltipString`), patching the base class (`StatusEffect`) **will never execute** for derived instances (`SE_Rested`) due to virtual dispatch.
- **Rule**: Target the exact class that implements the override:
  ```csharp
  [HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.GetTooltipString))]
  ```

### C. Prefix Side-Effects & The `__runOriginal` Guard
In HarmonyX, **every prefix executes even after an earlier prefix returns `false`**. Any prefix performing side effects (consuming resources, moving items, spawning output) and skipping the vanilla method must accept `bool __runOriginal`:
```csharp
[HarmonyPriority(Priority.Last)]
public static bool Prefix(Player __instance, bool __runOriginal)
{
    if (!__runOriginal) return false; // Another mod already ran
    // Perform custom logic...
    return false;
}
```

### D. Temporary State Restoration via `[HarmonyFinalizer]`
When mutating state in a `Prefix` to be restored after execution, restore it in a `[HarmonyFinalizer]` rather than a `Postfix` so exceptions inside the target method never leak mutated state:
```csharp
public static void Finalizer(Player __instance, Exception __exception)
{
    // Guaranteed to run even if the target threw an exception
}
```

### E. Safe Unpatching
Never call `harmony.UnpatchAll()` without arguments (which unpatches all loaded mods). Call `_harmony?.UnpatchSelf()`.

---

## 2. Shared Prefab Mutation Invariant (`m_shared`)

Every `ItemDrop.ItemData` points to a shared prefab registered in `ObjectDB`. Mutating `item.m_shared.m_weight`, `m_damages`, or `m_armor` alters the global prefab across all players and game sessions.
- **Rule**: Intercept calculations via property getters or consumer calculation methods:
  ```csharp
  [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetWeight))]
  public static class WeightPatch
  {
      public static void Postfix(ItemDrop.ItemData __instance, ref float __result)
      {
          if (__instance.m_dropPrefab?.name == "IronOre") __result *= 0.5f;
      }
  }
  ```

---

## 3. High-Performance Field Access (`FieldRefAccess`)

Avoid reflection in high-frequency hooks (`Update`, `FixedUpdate`, combat sweeps). Cache static field access delegates:
```csharp
private static readonly AccessTools.FieldRef<Attack, int> CurrentAttackChainLevelRef =
    AccessTools.FieldRefAccess<Attack, int>("m_currentAttackCainLevel"); // Iron Gate typo in vanilla

int chain = CurrentAttackChainLevelRef(__instance);
```

---

## 4. Surgical Transpilers with `CodeMatcher`

Never copy-paste and rewrite whole 100+ line vanilla methods (e.g. `Attack.DoMeleeAttack`). Use `HarmonyTranspiler` and `CodeMatcher`:
```csharp
[HarmonyPatch(typeof(Attack), "DoMeleeAttack")]
[HarmonyTranspiler]
private static IEnumerable<CodeInstruction> TranspileDoMeleeAttack(IEnumerable<CodeInstruction> instructions)
{
    return new CodeMatcher(instructions)
        .MatchForward(useEnd: false,
            new CodeMatch(OpCodes.Ldc_R4, 2f),
            new CodeMatch(OpCodes.Callvirt, AccessTools.Method(typeof(HitData.DamageTypes), nameof(HitData.DamageTypes.Modify), new[] { typeof(float) })))
        .ThrowIfInvalid("Could not locate combo multiplier")
        .Set(OpCodes.Call, AccessTools.Method(typeof(MyPatch), nameof(GetCustomMultiplier)))
        .InstructionEnumeration();
}
```

---

## 5. VFX Lifecycle & Memory Leaks

Native Valheim VFX prefabs often lack `TimedDestruction` components:
```csharp
GameObject vfx = UnityEngine.Object.Instantiate(prefab, spawnPos, Quaternion.identity);
if (vfx.GetComponent<TimedDestruction>() == null)
{
    UnityEngine.Object.Destroy(vfx, 5f);
}
```
Always verify `hit.m_point != Vector3.zero` before spawning effects to avoid world-origin `(0, 0, 0)` artifacts.

---

## 6. Persistence Boundaries: `Player.m_customData` vs `ZDO`

| Persistence Layer | Best Used For | Lifecycle & Storage |
| :--- | :--- | :--- |
| `Player.m_customData` | Player traits, attuned perks, personal progression. | Serialized into `.fch` player save files. Zero network sync overhead. Survives deaths, world hops. |
| `ZDO` | Base pieces, world containers, dropped items, structure health. | Stored in world `.db` files. Synchronized across peers via `ZNetScene`. |

### Critical ZDO Invariants
1. **Never Persist or Cache `ZDOID` Across Sessions**: `ZDO.Load` renumbers `ZDOID`s from 0 on every world load; `ZDOID.Reset` clears lookup tables on menu trips. Store custom persistent IDs or use `ZDO.SetConnection`.
2. **Never Use `ZDO.Remove*` for Networked State**: `Remove*` only deletes keys locally; remote peers ignore removals during `ZDO.Deserialize`. Always write sentinel values (`0`, `""`, `false`).
3. **Bandwidth Budget**: Moving entities resend their entire ZDO on every position step (capped at ~10 KB at 20 Hz). Keep large collections and high-frequency counters off moving creatures/ships.

---

## 7. Per-Frame Allocation Invariant

Never call `FindObjectsOfType`, `FindObjectsByType`, `Resources.FindObjectsOfTypeAll`, or `ZDOMan.GetAllZDOsWithPrefab*` inside `Update`, `LateUpdate`, `FixedUpdate`, or timers reachable from them (causes 10-40 ms frame spikes). Track instances via `Awake`/`OnDestroy` or query static collections (`Player.GetAllPlayers()`, `Character.GetAllCharacters()`).
