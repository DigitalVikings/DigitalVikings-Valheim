# Continual Learning Ledger: Valheim Engine Lessons & Traps

This living ledger preserves discovered runtime engine bugs, Harmony traps, and architectural solutions across context resets. All agents must consult this ledger before implementing changes.

---

## 1. Forsaken Power & Status Effect Session Wipes
- **Engine Trap**: Valheim's `Player.Save` does not serialize active status effects managed by `SEMan`. Logging out completely wipes active Forsaken powers, potion buffs, and temporary debuffs.
- **Root Cause**: Vanilla only serializes food (`m_foods`) and player inventory; `SEMan.m_statusEffects` is transient in memory.
- **Architectural Solution**: `VikingLib` status effect serialization patch captures active effects, remaining timers, and multi-slices into `Player.m_customData` upon world save / player logout and reinstantiates them upon character spawn.

## 2. Eikthyr Power Stamina Calculation Trap
- **Engine Trap**: The in-game description of Eikthyr specifies `-60%` Run/Jump stamina usage, but vanilla maps this to additive efficiency instead of compounding reduction, causing math discrepancies when combined with skill factors and rested buffs.
- **Architectural Solution**: In `VikingLib`, all percentage reductions must use Tier 3 compounding multipliers (`ctx.AddMultiplier(0.40f)`) rather than additive tier 2 percentage boosts to guarantee predictable stacking across perks.

## 3. Network Desynchronization via `ZDO.Remove*`
- **Engine Trap**: Calling `ZDO.RemoveInt`, `ZDO.RemoveFloat`, or `ZDO.RemoveLong` deletes the key locally, but remote peers never remove the key because `ZDO.Deserialize` only iterates incoming key-value pairs to add or update.
- **Observed in the Wild**: Identified in `shudnal/Seasons` (v1.10.5) where `SeasonalSnowStorage.RemoveLegacyMetadata` called `ZDO.RemoveInt`, failing to clear snow states on dedicated server peers.
- **Architectural Solution**: Always write explicit sentinels (`0`, `0.0f`, `""`, `false`) to update remote clients.

## 4. Slope Combat Melee Pitch-Angle Whiffs
- **Engine Trap**: `Attack.GetMeleeAttackDir` clamps attack hitboxes to the horizontal ground plane regardless of player camera elevation, causing up to 80% miss rates when fighting on slopes $\ge 15^\circ$.
- **Architectural Solution**: `VikingWeapons` transpiler on `Attack.DoMeleeAttack` dynamically pitches the raycast and box-overlap vectors along `Player.GetLookDir()` when attacking while ungrounded or on angled terrain.

## 5. Mono.Cecil Enum Custom Attribute Resolution
- **Engine Trap**: Inspecting mod assemblies with `Mono.Cecil` without registering search directories causes `AssemblyResolutionException` when resolving enum parameters inside custom attributes (e.g. `BepInDependency.DependencyFlags`).
- **Architectural Solution**: `il-inspector` must always configure `DefaultAssemblyResolver` with the target mod directory, `valheim_Data/Managed`, and BepInEx core directories before calling `ReadAssembly`.

## 6. Shared Prefab Mutation Invariant (`m_shared`)
- **Engine Trap**: Directly modifying `item.m_shared.m_weight`, `m_damages`, or `m_armor` alters the global prefab across all players, inventory instances, and future sessions until the game client restarts.
- **Architectural Solution**: Intercept values via property getters or consumer methods (`ItemDrop.ItemData.GetWeight()`, `Character.Damage()`).

---

### Continual Learning Protocol:
When any agent discovers a new engine trap, resolves a subtle bug, or identifies a failure mode:
1. Log the symptom, root cause, and architectural fix in this document under a new numbered section.
2. If the trap is generalizable, add a static CIL check to `inspect-assembly.ps1 -AuditMod`.

## 7. Orchestrator Heavy Work & Reverse-Engineering Hierarchy
- **Engine/Harness Trap**: The Orchestrator running terminal commands, scratch scripts, downloads, or decompilations directly blocks the primary conversation, pollutes context memory, and falls into low-level brute-force CIL disassembly while missing obvious high-level APIs.
- **Architectural Solution**:
  1. **Strict Delegation Invariant**: The Orchestrator is strictly prohibited from running terminal commands, decompilations, or codebase edits directly. It only plans and delegates to subagents via `invoke_subagent`.
  2. **Top-Down Research Hierarchy**: Subagents must inspect the Thunderstore README, package manifest, GitHub repo link, and public API documentation *before* attempting raw CIL decompilation or custom downloading scripts.

## 8. Third-Party Season Detection & Global Key Fallbacks
- **Engine/Mod Trap**: Relying exclusively on `ZoneSystem.instance.GetGlobalKey("season_*")` fails when interfacing with major season mods like `shudnal/Seasons`, because its `enableSeasonalGlobalKeys` config defaults to `false` and is server-only when enabled.
- **Architectural Solution**: Implement a decoupled, reflection-based season resolver checking `BepInEx.Bootstrap.Chainloader.PluginInfos["shudnal.Seasons"]` and reading `Seasons.seasonState.GetCurrentSeason()`, retaining `ZoneSystem.instance.GetGlobalKey` only as a secondary fallback for `Seasonality`.

## 9. Project Auga Automatic Panel Restyling Hijack (`AutoRestyle`)
- **Engine/Mod Trap**: When declaring a soft dependency on Project Auga (`randyknapp.mods.auga`), Auga automatically identifies the mod as an Auga dependent and executes `AugaPanelRestyler.RestyleInPlace` across all newly instantiated UI GameObjects. This strips custom textures (`Image.sprite = null`) and replaces them with Auga's flat brown panel theme, wiping bespoke HUD graphics (such as custom thermometers, dials, or frames).
- **Architectural Solution**:
  1. Call `Auga.API.AutoRestyle_Exclude(ModGuid)` via reflection in the plugin's `Awake()` method before any UI is instantiated.
  2. Add `AugaUnity.AutoRestyled` component to custom HUD root objects as a secondary guard so Auga's object scanner never overwrites them.

## 10. BepInEx Config Definition Forbidden Characters
- **Engine Trap**: In BepInEx 5.x, calling `Config.Bind` throws a fatal `ArgumentException: Cannot use any of the following characters in section and key names: = \n \t \ " ' [ ]` during plugin `Awake` if any section name or key name contains any of these characters.
- **Observed in the Wild**: Section name `"14 - Trophy Rites (Hildir's Request)"` contained a single quote `'`, causing mod initialization to throw an uncaught exception.
- **Architectural Solution**: Section names and config keys must strictly exclude `=`, `\n`, `\t`, `\`, `"`, `'`, `[`, and `]`. E.g., sanitize `"Hildir's Request"` to `"Hildir"`.

## 11. Valheim Character Pushback Damping & Dynamic Force Application
- **Engine Trap**: In Valheim, character pushback (`Character.ApplyPushback`) does not apply an instantaneous impulse; instead, it sets `m_pushForce = dir * (pushForce * 2.5 / mass)` which linearly decays towards zero at 100 units/second in `UpdatePushback`. Each tick that `m_pushForce != Vector3.zero`, `Character.AddPushbackForce` clamps horizontal pushback velocity to at most 20 m/s (`if (num < 20f) velocity += normalized * (20f - num)`). The instant `m_pushForce` reaches zero, `Character.UpdateWalking` treats the sudden lack of pushback as an overspeed relative to walk speed and instantly applies a negative velocity change (`ForceMode.VelocityChange`), stopping the enemy dead in its tracks. Thus, total slide distance is governed entirely by push duration: $\text{Distance} = \frac{\text{pushForce}}{2 \times \text{mass}}$.
- **Mod Trap**: Vanilla Atgeir secondary spin has `m_forceMultiplier = 5.0` (delivering $30 \times 5 = 150$ push force, or 1.5m slide on a 50kg Draugr). Treating `PolearmSecondaryKnockbackMultiplier` as a raw multiplier defaulted to `2.0` nerfed knockback by 60% ($60 / 100 = 0.6$m slide, lasting only 30ms before walking physics cancelled it). Furthermore, applying modifiers only at `ObjectDB.Awake` failed to update weapons when tuned in-game via Configuration Manager.
- **Architectural Solution**:
  1. Always calibrate weapon force multipliers relative to baseline native multipliers ($5.0 \times \text{mult}$).
  2. Implement knockback and stagger overrides dynamically inside `DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers)` so config changes apply immediately to live attacks without world reloads.
  3. Hook `config.SettingChanged` to invoke `WeaponPrefabPatch.ApplyPrefabModifications(ObjectDB.instance)` for instant in-memory prefab synchronization.

- **Valheim Bed Sleeping vs Spawn Point Invariant**:
  - `Bed.m_spawnPoint` is situated on the floor adjacent to the bed piece for player respawn/waking clearances, not atop the mattress.
  - Anchoring an NPC's sleep position directly to `m_spawnPoint` causes the actor to lie flat on the floorboards rotated orthogonally to the bed frame.
  - Sleep poses must anchor directly to the mattress center (`bed.transform.position + Vector3.up * 0.45f`) and lengthwise alignment (`bed.transform.rotation`), only transitioning the actor to `bed.m_spawnPoint` upon waking/detaching.

- **Non-Player Character Physics Attachment & Floating Suppression**:
  - `Character.UpdateWalking` forces `m_body.useGravity = true` on non-Player characters every frame unless `Character.IsAttached()` returns `true`.
  - Without patching `Character.IsAttached` and actively ignoring furniture colliders (`Physics.IgnoreCollision`), physics depenetration (`maxDepenetrationVelocity`) forcibly repels sleeping/sitting humanoid capsules, launching them into mid-air suspensions.

- **Context Steering Fallback & Obstacle Avoidance Traps**:
  - In radial context steering maps, when obstacle danger eclipses all forward interest rays, falling back to `desiredDir` forces the agent to march headfirst into the obstacle indefinitely (e.g. stonecutters, partition walls).
  - The resolver must dynamically evaluate the clearest ray (`Danger < threshold`) with the lowest angular deviation, and movement controllers must monitor forward displacement to trigger lateral unstick maneuvers when blocked.

---

## 12. Unity Mecanim Negative Playback & Animation Event Suppression
- **Problem**: Playing an animation backwards via `animator.speed < 0f` (e.g. for reversed attack motions like Hook & Drag) causes two fatal issues in Unity Mecanim:
  1. Unity **suppresses all `AnimationEvent` calls** when playback speed is negative. Neither `CharacterAnimEvent.OnAttackTrigger` nor `CharacterAnimEvent.Speed` fire. Without `OnAttackTrigger`, `Attack.DoMeleeAttack()` never executes.
  2. Mecanim transitions usually check "Exit Time = 1.0" when moving forward. Moving backwards toward `0.0` never hits forward exit conditions, freezing the character in the attack pose indefinitely.
- **Solution**:
  1. Jump the state to `normalizedTime = 1.0f` on the attack layer (`animator.Play(state, layer, 1.0f)`) and set `animator.speed = -1.0f`.
  2. Drive attack triggering explicitly via a tracked coroutine (`attack.OnAttackTrigger()` at calibrated offset).
  3. Suppress native `CharacterAnimEvent.Speed` and `OnAttackTrigger` via Prefix patches while the reversed attack is registered in an active hash set.
  4. On completion, interruption (`Attack.Abort`), or cleanup (`Attack.Stop`), restore `animator.speed = 1.0f` and fire `zanim.SetTrigger("attack_abort")` to cleanly transition the animator back to locomotion/idle.

---

## 13. VikingLib `DamagePipeline` Environmental Hits (`ctx.Target == null`)
- **Framework Trap**: `VikingLib` routes environmental destructible hits (`TreeBase`, `TreeLog`, `MineRock5`, `Destructible`, `WearNTear`) through `DamagePipeline` so attacker weapon/skill modifiers apply to chopping and mining. On those hits, `ctx.Attacker` is the `Player`, while `ctx.Target` is `null` (because the target is not a `Character`).
- **Observed Bug**: `RestedRitesStatAdapter.OnPostHitProcs` checked `ctx.Attacker is Player` without verifying `ctx.Target` was a hostile `Character`, causing on-hit combat procs (like the Fenring Trophy speed boost and its audio effect) to fire on every tree chop, rock strike, or barrel smash.
- **Architectural Solution**: Every combat proc handler in `DamagePhase.PostHitProcs` must gate on a strict combatant check (`ctx.Target != null && ctx.Target != ctx.Attacker && !ctx.Target.IsPlayer() && !ctx.Target.IsTamed() && BaseAI.IsEnemy(ctx.Attacker, ctx.Target)` and `ctx.Hit.GetTotalDamage() > 0f`).

---

## 13. Container Multiplayer ZDO & Crafting/Auga Traps
- **Container Split-Brain & Empty-ZDO Wipe**:
  - `Container.OnContainerChanged` is a silent no-op when `!IsOwner()`. Calling `Save()` directly while `!IsOwner()` increments local `DataRevision` and causes `ZDOMan.RPC_ZDOData` to silently drop authoritative updates from the true owner (`revision <= zDO.DataRevision`).
  - Calling `ClaimOwnership()` while another player has a chest open (`m_inUse == true`) prevents `InventoryGui.Hide` -> `SetInUse(false)` from executing on the previous owner (fails `IsOwner()` guard), locking them in `m_inUse == true` so `Container.Load()` skips forever.
  - Calling `Save()` before `CheckForChanges()` finishes loading `ZDOVars.s_items` (`m_lastRevision == uint.MaxValue`) overwrites chest contents with an empty inventory.
  - Never call `ClaimOwnership()` on `Container` instances with `m_rootObjectOverride != null` (ships/carts), as that steals vehicle steering ownership.
- **`m_requireOnlyOneIngredient` Crafting Bypass**:
  - In `InventoryGui.DoCrafting`, recipes flagged `m_requireOnlyOneIngredient` call `Recipe.GetAmount(...)` -> `Player.GetFirstRequiredItem(...)` and `player.GetInventory().RemoveItem(...)` directly, completely bypassing `Player.ConsumeResources`.
- **Project Auga `AugaCraftingPanel` Wire Bypass**:
  - `AugaUnity.AugaCraftingPanel.PostSetupRequirementList` checks `player.m_inventory.CountItems(...)` via `CountAtBestQuality` directly instead of `Player.HaveRequirementItems`, leaving requirement wires red unless explicitly patched.

## 14. Custom/Vegetation & Custom/Grass Wind Weights (UV2.y / Local Y, Not COLOR0)
- **Neither shader reads Vertex Color (`COLOR0`) for wind sway**:
  - DXBC `vs_4_0` disassembly of Valheim's `Custom/Vegetation` (`Oak1`) and `Custom/Grass` (`instanced_meadows_grass`) confirms wind weights never read `COLOR0`.
  - `Custom/Vegetation` reads `v.vertex.y / _Height` when `_UV2Height == 0`, or **`UV2.y` (`TEXCOORD1.y`) when `_UV2Height != 0`**, combined with a radial ripple deadzone around local `(x = 0, z = 0)`.
  - `Custom/Grass` (`InstanceRenderer`, Layer `20`) reads `v.vertex.y / _Height` (`_Height = 0.5`) with foliage cards rooted at ground `Y = 0` (Blender `Z = 0`).
  - **Rule**: Populate `UV1`/`UV2.y` (`UVMap_Wind`) and align foliage pivots to local origin with roots at `Z = 0` in Blender instead of painting vertex colors for wind.
- **Prefab Layers & Tree Chain**: `Oak1` uses Layer `0` (`TreeBase`, child `viewblock` Layer `25`, `leaf_particles` Layer `8`), `Oak_log` uses Layer `0` (`TreeLog`), `OakStub` uses Layer `0` (`Destructible`), and instanced grass uses Layer `20` (`InstanceRenderer`).

---

## 15. `UnityEngine.JsonUtility` Silent `List<CustomClass>` Drop in BepInEx Plugins
- **Engine Trap**: `UnityEngine.JsonUtility.ToJson` / `FromJson` silently omits **all** `List<CustomClass>` fields (without throwing an exception!) when the custom class is defined inside a runtime-loaded BepInEx plugin assembly, because Unity's native C++ serializer only registers `[Serializable]` custom types from build-time Unity assemblies (`ScriptingAssemblies.json`). Primitives and `List<string>` serialize normally, producing valid-looking truncated JSON (e.g., `{"Version":1,"LockedActiveSlots":[]}`).
- **Observed Bug**: `VikingNutrition` persisted `PersistedNutritionData` via `JsonUtility.ToJson`, silently dropping `List<PersistedEchoRecord> Echoes` and `List<PersistedDigestedCount> Digested` on every save (wiping all Nourishments and Achievement progress on world reload). `FoodOverrideStore` and `VikingLib`'s `StatusEffectPersistencePatch` had the same latent bug.
- **Architectural Solution**: Never use `UnityEngine.JsonUtility` for custom DTOs or nested lists in BepInEx mods. Use **`Newtonsoft.Json`** (`JsonConvert.SerializeObject` / `JsonConvert.DeserializeObject`), which is already shipped natively in `valheim_Data\Managed\Newtonsoft.Json.dll` (`<Reference Include="Newtonsoft.Json"><HintPath>$(ValheimManagedPath)\Newtonsoft.Json.dll</HintPath><Private>false</Private></Reference>`).

---

## 16. `PrivateArea.IsPermitted(long playerID)` Excludes the Ward Creator
- **Engine Trap**: Vanilla `PrivateArea.IsPermitted(long playerID)` **only** checks the *additional* permitted players ZDO list (`pu_id*`); it does **not** return `true` for the player who built the ward (`Piece.GetCreator()`). In vanilla Valheim, `PrivateArea.HaveLocalAccess()` explicitly checks `m_piece.IsCreator()` before calling `IsPermitted(...)`.
- **Observed Bug**: `VikingWards`'s `WardConduitManager.IsPlayerPermitted` delegated directly to `PrivateArea.IsPermitted`, causing `IsPlayerInsideActiveWard` to return `false` for the ward's own creator (breaking Freya's Health Regen and all other player-targeted ward buffs in solo play and for ward owners).
- **Architectural Solution**: Always check `piece != null && playerId != 0L && piece.GetCreator() == playerId` before falling back to `PrivateArea.IsPermitted(playerId)`.


## 12. Inventory Item Instantiation Deep-Clones `m_shared` & `m_attack`
- **Engine Trap**: `Inventory.AddItem` / `Inventory.Load` calls `UnityEngine.Object.Instantiate(itemPrefab)` for each loaded or added item, deep-cloning `ItemDrop.ItemData.SharedData` and `m_attack` into separate instances per inventory item rather than sharing the `ObjectDB.instance.m_items` template.
- **Architectural Solution**: `PrefabModifierRegistry.ReapplyAll()` must restore snapshots and reapply modifiers on both `ObjectDB.instance.m_items` and all live `Player.GetAllPlayers()` inventories (plus `VanillaEquipmentAdapter.SyncEquipment(player)`) so runtime config toggles take effect immediately on already-held items.

---

## 17. Unity uGUI Painted-Sprite Double-Tinting & Blind Visual Handoffs
- **UI/Workflow Trap**: Multiplying already-painted dark sprites (`panel_outer.png`, `card_bg.png`) by a dark `Image.color` (`#1D1510`) turns bronze/wood frames into pitch-black mud; tinting full-color icons with a flat accent color destroys their palette; stacking solid circle sprites for "range rings" draws opaque overlapping discs instead of hollow rings.
- **Architectural Solution**:
  1. Render painted 9-sliced frames, plaques, and full-color icons with `Color.white` (reserve `Image.color` tinting strictly for white/grayscale masks and bar fills).
  2. Always visually inspect generated PNGs (`read_file`) and rendered preview screenshots before presenting UI work; if results fall short, fix them or report the gap honestly instead of presenting them as complete.

---

## 18. TextMeshProUGUI `LiberationSans SDF Font Asset was not found` Log Spam
- **Engine Trap**: Creating a `TextMeshProUGUI` on an active `GameObject` (e.g., `new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI))`) triggers `TextMeshProUGUI.Awake()` *before* `tmp.font = font` runs. Because Valheim's `TMP_Settings.defaultFontAsset` references a missing `LiberationSans SDF`, Unity logs a warning for every single text object created.
- **Architectural Solution**: Create the `GameObject` without `TextMeshProUGUI`, call `go.SetActive(false)`, add `TextMeshProUGUI`, assign `tmp.font` (from `VikingHubTheme.GetValheimFont()` / `AveriaSerifLibre`) **while inactive**, then call `go.SetActive(true)`. Zero warnings on `Awake()`.
