# Valheim Modding Development Rules

When developing, refactoring, or building Valheim BepInEx and Jötunn mods, follow these strict architectural invariants and runtime constraints:

> **Target Game Baseline**: Valheim is at **1.0** and **Deep North** is released. Treat Ashlands and Deep North biomes, equipment, creatures, and mechanics as live vanilla content.

---

## 1. Shared Prefab Mutation Invariant (`ItemDrop.ItemData.m_shared`)
**Never mutate `item.m_shared` directly on item instances**:
- Every `ItemDrop.ItemData` points to the global shared prefab registered in `ObjectDB`.
- Modifying `item.m_shared.m_weight`, `m_damages`, or `m_armor` alters the global prefab across all players, inventory items, and future game sessions until the game restarts.
- **Rule**: Always intercept calculations via property getters or consumer calculation methods (`ItemDrop.ItemData.GetWeight()`, `Character.Damage()`, `Player.GetBodyArmor()`).

---

## 2. Harmony Declaring Type Invariant
**Always target the base declaring type, never derived types**:
- HarmonyX defaults to `AccessTools.DeclaredMethod`. If a method is declared on a base class (e.g., `Character.GetNoiseRange`, `Character.Jump`, `Humanoid.BlockAttack`), patching `Player` directly fails with `Undefined target method`.
- **Rule**: Always specify the declaring class (e.g. `[HarmonyPatch(typeof(Character), nameof(Character.Jump))]`), and filter for the local player inside the patch:
  ```csharp
  if (__instance != Player.m_localPlayer) return;
  ```

---

## 3. Virtual Dispatch Overriding Class Invariant
**Patch the exact overriding class when targeting virtual methods**:
- When intermediate classes override a virtual method (such as `SE_Stats.GetTooltipString` overriding `StatusEffect.GetTooltipString`), patching the base class (`StatusEffect`) will **never execute** for derived instances (`SE_Rested`) due to virtual dispatch.
- **Rule**: Target the exact class that implements the override:
  ```csharp
  [HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.GetTooltipString))]
  ```

---

## 4. Surgical Patching & Transpiler Invariant
**Never copy-paste and rewrite whole 100+ line vanilla methods**:
- Reimplementing entire vanilla methods (such as `Attack.DoMeleeAttack` or `Character.RPC_Damage`) breaks compatibility with other mods, introduces game regressions, and causes silent breaks when the game updates.
- **Rule**: Use surgical prefixes/postfixes to adjust parameters and return values. When modifying hardcoded constants or branching logic embedded deep within methods, use `HarmonyTranspiler` with `CodeMatcher` to replace only the specific instructions.

---

## 5. Autonomous Offline Reverse Engineering & Static Auditing
**Never ask the player or user to decompile the game or provide disassembly**:
- Valheim's client code and assets are completely inspectable offline in `valheim_Data/Managed/` and `valheim_Data/StreamingAssets/SoftRef/`.
- **Rule**: Use the built-in offline tools:
  - `inspect-assembly.ps1` for C# decompilation (`-Decompile`), CIL bytecode (`-Type`, `-Method`), call graphs (`-CallsTo`), field access (`-FieldAccess`), informational Top-100 patch lookups (`-WhoPatches`), third-party Thunderstore mod extraction/decompilation (`-Thunderstore <Author/ModName>`), and post-build static engine-bug auditing (`-AuditMod -Quiet`).
  - `inspect-assets.ps1` for prefab hierarchies and serialized MonoBehaviour fields (`-Prefab`), SoftRef asset searches (`-Search`), and vanilla `$key` localization lookups (`-Localization`).
- **Benchmarking Against Existing Thunderstore Mods**: When building a system or feature that existing mods also touch, use `inspect-assembly.ps1 -Thunderstore <Author/ModName>` to inspect their compiled assemblies, learn from their techniques, and identify their architectural flaws.
- **Systemic Ambition Over Lowest-Common-Denominator Compatibility**: `-AuditMod` strictly enforces Valheim engine correctness and Harmony hygiene; never compromise or hold back ambitious systemic rewrites (like `VikingLib`) merely to avoid touching methods also patched by Top-100 mods.

---

## 6. VFX & Resource Lifecycle Invariant
**Prevent memory leaks by managing spawned particle and effect lifetimes**:
- Many native Valheim VFX prefabs lack `TimedDestruction` components.
- **Rule**: When instantiating effects via `UnityEngine.Object.Instantiate`:
  ```csharp
  if (vfx.GetComponent<TimedDestruction>() == null)
  {
      UnityEngine.Object.Destroy(vfx, 5f);
  }
  ```
- Always verify spawn coordinates (`hit.m_point != Vector3.zero`) before instantiating effects to avoid spawning particles at world origin `(0, 0, 0)`.

---

## 7. RPC Deserialization Object Identity Invariant
**Never rely on object reference identity across the network / RPC boundary**:
- When `Character.Damage(HitData hit)` sends an RPC, `ZRoutedRpc` serializes `HitData` into a `ZPackage` and instantiates a brand new `HitData` object on the receiving client/server.
- **Rule**: Never use `ReferenceEquals` or expect memory-only reference pointers to persist across `Damage` -> `RPC_Damage`. Use first-class binary serialization or audited out-of-band registries keyed by attacker/timestamp.

---

## 8. ZDO & ZDOID Persistence Invariant
**Never persist `ZDOID` across sessions or use `ZDO.Remove*` for networked state**:
- `ZDO.Load` renumbers every object's `ZDOID` from `0` on every world load, and `ZDOID.Reset` clears the session lookup table on every trip to the main menu. Never save a `ZDOID` into a `ZDO` or config file; store a custom persistent random ID or use `ZDO.SetConnection`.
- `ZDO.RemoveInt` / `Remove*` only deletes the key locally; remote peers receive updates via `ZDO.Deserialize`, which only adds/overwrites keys. Always write an explicit sentinel value (`0`, `""`, `false`) instead of calling `Remove*`.
- Moving entities resend their entire ZDO on every position step (`ZDOMan.SendZDOs` is capped at ~10 KB at 20 Hz). Never store growing collections or high-frequency telemetry on a moving creature/ship's ZDO.

---

## 9. Harmony Prefix Coexistence & Finalizer Invariant
**Ensure prefixes and temporary mutations coexist safely in 100+ mod loadouts**:
- In HarmonyX, every prefix executes even after an earlier prefix returns `false`. Any prefix that performs side effects (consuming resources, moving items, spawning output) and skips the original method must accept `bool __runOriginal` and abort immediately if `!__runOriginal`.
- Never replace `m_customData` dictionaries (`player.m_customData = new ...`) without a null check; always mutate only namespaced keys (`"ModName_Key"`).
- When mutating state in a `Prefix` to be restored after the method runs, restore it in a `[HarmonyFinalizer]` rather than a `Postfix` so exceptions inside the target method never leak state.
- Never call `harmony.UnpatchAll()` without passing your mod's specific Harmony ID (`_harmony.UnpatchSelf()`).

---

## 10. Per-Frame Allocation & Scene Search Invariant
**Never run Unity scene searches or global ZDO scans from per-frame hooks**:
- Calling `FindObjectsOfType`, `FindObjectsByType`, `Resources.FindObjectsOfTypeAll`, or `ZDOMan.GetAllZDOsWithPrefab*` inside `Update`, `LateUpdate`, `FixedUpdate`, or timers reachable from them causes 10–40 ms frame-time spikes in large bases.
- **Rule**: Track live instances via `Awake`/`OnDestroy` registration hooks or query Valheim's built-in static lists (`Player.GetAllPlayers()`, `Character.GetAllCharacters()`).

---

## 11. Ecosystem Versioning & Changelog Invariant
**Maintain strict semantic versioning synchronization and Thunderstore-compliant changelogs across all mods**:
- **Single Source of Truth**: `manifest.json` (`"version_number": "X.Y.Z"`) is the canonical version source. Before compiling or packaging, `build.ps1` must synchronize `<Version>X.Y.Z</Version>` in `<ModName>.csproj` and `public const string ModVersion = "X.Y.Z";` in `src/Plugin.cs`.
- **Semantic Versioning (`MAJOR.MINOR.PATCH`)**:
  - `PATCH` (`0.1.x`): Bug fixes, numerical tuning, performance improvements, UI/tooltip fixes, and compatibility fixes.
  - `MINOR` (`0.x.0`): New features, status effects, mechanics, config sections, or (`VikingLib`) new public APIs.
  - `MAJOR` (`x.0.0`): Major architectural milestones (1.0 release) or breaking changes to persisted `Player.m_customData` / `ZDO` schemas or `VikingLib` binary compatibility.
- **Independent Release Cadence**: Each mod releases independently. Consumer mods pin `"DigitalVikings-VikingLib-<min_version>"` in `manifest.json` to the minimum `VikingLib` version whose API they require.
- **Mandatory Fragmented `CHANGELOG.md` Pattern (`unreleased.md` → `v<X.Y.Z>.md`)**:
  - During local development, log concise end-user bullets into `mods/<ModName>/changelogs/unreleased.md` as changes are completed (still **never** bumping versions autonomously).
  - When cutting a release, promote and clean `unreleased.md` into `changelogs/v<X.Y.Z>.md` stamped with the release date (`## [X.Y.Z] - YYYY-MM-DD`), and clear `unreleased.md`.
  - **Agent Interaction Rule**: When creating or updating release notes, agents must ONLY inspect and modify `changelogs/unreleased.md` or the active version chunk (`changelogs/v<X.Y.Z>.md`). Never read through the entire monolithic history.
  - **Strict Prohibition on Autonomous Version Bumps**: Agents must NEVER bump mod version numbers (`manifest.json`, `.csproj`, `Plugin.cs`, or create new `changelogs/v*.md` fragments) during local development iterations. Version increments are exclusively initiated by explicit user command when cutting a release.
  - **Unpublished Version Invariant**:
    - Never generate intermediate version bumps (`0.1.0` -> `0.1.1` -> `0.2.0`) during unpublished local development.
    - All work prior to the first public upload belongs to the initial release version (`v0.1.0.md` or `v1.0.0.md`). Version increments only occur when preparing a release against an already-published version.
  - **End-User Perspective in Changelogs**: Changelogs must be written strictly for players, server admins, and modpack developers. Strip all internal multi-agent development artifacts, design debate labels (e.g. "Approach B"), class names, method names, internal telemetry, and PR links.
  - **Conciseness & High-Signal Invariant**:
    - **Cap**: 3–6 bullet points maximum per section (`Added`, `Changed`, `Fixed`).
    - **Length**: 1–2 lines per bullet. Omit internal code methods, math equations, or verbose telemetry traces.
    - **Bulk Grouping**: Never enumerate dozens of individual items/creatures. Group mass-balancing into a single summary line.
  - **Programmatic Assembly**: `build.ps1` automatically parses and concatenates all `changelogs/v*.md` files in reverse chronological order to generate the root `CHANGELOG.md` artifact, verifies the current version entry exists, and bundles `CHANGELOG.md` into the root of the Thunderstore `.zip` archive.

---

## 12. BepInEx Configuration Architecture & Neat Layout Invariant
**Enforce structured section numbering, deterministic entry ordering, lossless migrations, character sanitization, and server-authoritative sync**:
- **Sequential Two-Digit Section Numbering**:
  - All configuration sections must follow zero-padded sequential numbering: `[01 - General]`, `[02 - CategoryName]`, etc.
  - Never use unstructured section titles (`[Compatibility]`, `[Cold Debuffs]`), unpadded single digits (`[1. Swords]`), or gaps in section numbering.
- **Deterministic Entry Ordering (Master Toggles at Top)**:
  - In BepInEx ConfigurationManager, entries within a section must be ordered deterministically using `ConfigurationManagerAttributes { Order = ... }`:
    - Master category/system enable toggles: `Order = 100` (always at top).
    - Sub-feature enable toggles: `Order = 90 .. 80`.
    - Multipliers, thresholds, timings, offsets: `Order = 70 .. 10`.
- **Lossless Legacy Section Migration**:
  - When refactoring, renaming, or reordering sections, `ModConfig.Bind<T>` must check for legacy section headers via `config.TryGetEntry<T>` or `OrphanedEntries` inspection.
  - Automatically migrate existing user/server values into the new section definition before purging historical keys. Never reset player tuning on mod updates.
- **Character Sanitization Invariant**:
  - Section names and config keys must strictly exclude BepInEx forbidden characters: `= \n \t \ " ' [ ]` (prevents fatal startup `ArgumentException`).
- **Explicit Units & Server-Authoritative Sync**:
  - Descriptions must explicitly state units (`%`, `s`, `m`, `m/s`, `HP`, `°C`).
  - All balance-affecting settings must be marked server-authoritative (`isAdminOnly: true` / `ConfigurationManagerAttributes.IsAdminOnly = true`).

