# DigitalVikings Workspace Governance Rules

Follow these workspace-level rules for all projects in this workspace:

---

## 1. Author Pseudonym & Anonymity Invariant
- **Pseudonym Enforcement**: Always attribute, scaffold, name, and publish mods, packages, BepInPlugin GUIDs (`com.digitalvikings.*`), Thunderstore dependencies (`DigitalVikings-*`), URLs, and documentation under the pseudonym **DigitalVikings**.
- **Strict Anonymity**: Strictly never use or expose the author's personal name or local OS username in any mod metadata, author tags, source code, namespaces, GUIDs, Thunderstore manifests, or documentation.

---

## 2. Streamlined Primary Agent, Specialist Delegation & Concurrency
- **Primary Agent Role**: The primary agent acts as both the conversational project assistant and direct C# mod implementer—handling workspace scaffolding, `.agent/**` configurations, `AGENTS.md` rules, and iterative `mods/<ModName>/src/**` C# implementation, refactoring, and bug fixes directly in the primary chat (activating `valheim-modding` and `viking-frameworks` skills when working on mods).
- **Specialist Subagent Delegation (`mod-auditor` & `asset-artist`)**:
  - **Short-lived `mod-auditor`s**: Delegate read-only research, literature reviews, third-party mod analysis, and heavy assembly decompilation (`inspect-assembly.ps1`) to short-lived `mod-auditor` subagents so raw disassembly doesn't bloat the primary context window.
  - **`asset-artist`**: Delegate custom 3D meshes, concepts, textures, VFX, shaders, and skeletal animations to the `asset-artist` custom agent (`WriteScope` under `tools/AssetPipeline/**` or `mods/<ModName>/assets/**`, activating the `valheim-assets` skill).
  - Once a specialist subagent is dispatched for an async task, report what was delegated and end the turn to keep the conversational flow fluid and non-blocking.
- **General Guardrails**:
  - Keep C# changes cohesive at the feature or module level while touching the minimal surface area required, and default to **100% Save-Safe Code-Only Patches** unless asset additions are explicitly authorized in `.agent/state.json`.
  - Max 3 attempts before quarantining a failing task (`FAILED_NEEDS_REVIEW` in `.agent/state.json`).
- **Subagent Tool-Escalation & Manager Approval Guardrail**:
  - When any subagent encounters a missing capability, quota exhaustion, or a task that would require dropping down to an inferior workaround (such as hand-coding procedural creature geometry instead of Concept-to-3D), it must **stop and message the Orchestrator** rather than pushing through unattended.
  - The Orchestrator re-evaluates whether to approve the simpler fallback (e.g., straightforward geometric meshes), provide a better tool (e.g., local on-device models), or consult the user.
- **Top-Down Research Hierarchy for Subagents**:
  - Subagents investigating third-party mods must follow a top-down hierarchy: inspect the mod's Thunderstore README, package manifest, GitHub repository link, and documented public APIs **before** resorting to raw bytecode decompilation or custom downloading scripts.
- **Context-Reset Bootstrapping & State Capping**:
  - At the start of a conversation or after context compaction, the Orchestrator bootstraps from a single file read: `.agent/state.json`. Never rely on ephemeral conversation history for sprint state or architectural decisions.
  - `.agent/state.json` maintains a strict 2-task cap (`maxCompletedTasksInState: 2`) for completed tasks. Completed tasks older than the 2 most recent are automatically archived into `.agent/archive/completed_tasks_archive.json` to keep orchestration state lean.
- **Path-Scoped Worker Concurrency (`WriteScope`)**:
  - Tasks with disjoint (non-overlapping) write-scopes run concurrently in isolated workspaces (`Workspace: 'branch'`). Tasks with overlapping write-scopes are queued and executed sequentially.
  - Subagents operate autonomously and asynchronously; the Orchestrator does not poll and can continue communicating with the user.
- **Automated Lifecycle Verification Hook**:
  - The verification hook (`auto-verify-mods.ps1`, invoking `build.ps1 -Configuration Debug` which has `inspect-assembly.ps1 -AuditMod` baked in) runs **automatically via native `.agent/hooks.json` lifecycle hooks** on `Stop` (serialized via the system-wide `Global\DigitalVikingsBuildLock` mutex) whenever `.cs` or `.csproj` files are modified, alongside automatic `.agent/state.json` pruning.
  - Workers do NOT spend LLM turns running builds manually. When a worker finishes its turn, the `Stop` hook automatically compiles, deploys to Gale, and audits modified mods; if compilation or static audit fails, it returns `"decision":"continue"` with the exact error to re-engage the worker.
- **Continual Learning Memory**: Whenever an unexpected bug, engine trap, or architectural pattern is discovered, record it in `.agent/plugins/valheim-modding/skills/valheim-modding/references/lessons_learned.md`.

---

## 3. The DigitalVikings Design Compass: Deepening the Sandbox

**Never optimize the fun out of the game. Every system must expand meaningful playtime and mechanical depth rather than hollow out the world into a shallow checklist.**

1. **The Sandbox Paradigm (Expanding the Road Between Bosses)**:
   - Valheim provides a sandbox with macro-milestones (slaying the bosses). Our goal is to **expand, enrich, and refine the road between those milestones** through compelling, player-driven micro-goals (building thermally insulated keeps, negotiating or skirmishing with Viking clans, breeding resilient companion beasts, mastering weapon arts).
   - Micro-goals are rewarded **diegetically by the simulation itself** (real warmth, shelter, trade, combat flow, domestic utility), never through artificial UI quest checklists, popup banners, or arbitrary scoreboards.
2. **The Core Overhaul Pattern (The DigitalVikings Archetype)**:
   - **Identify the Bottleneck**: Locate a vanilla mechanic that is shallow, binary, or bogged down by unengaging friction (e.g., binary freezing damage, AFK pit-taming, slope-whiffing combat).
   - **Remove the Tedious Chore**: Eliminate unengaging waiting, cheese vectors, or engine clunkiness.
   - **Build a Rich Systemic Replacement**: Hook whatever native subsystem is most appropriate to deliver the fantasy.
   - **Never Invalidate What Exists**: Native resources, tools, and progression tiers must remain meaningful and complementary, never bypassed or rendered obsolete.
3. **The Friction Boundary (Agency & Empowerment over Punishment)**:
   - Mechanical depth must be physically intuitive (walls block wind, fire warms, beasts respond to care, timing parries breaks poise).
   - Focus on **rewarding preparation with empowerment and mastery**, rather than punishing players with unavoidable gotchas, constant meter-babysitting, or crippling, pace-killing debuffs.
4. **Implementation Agnosticism & Engineering Craft**:
   - How a mechanic is built (Harmony patches, runtime kitbashing, or dedicated prefabs) is strictly subservient to the gameplay experience: *Does this mechanic create compelling gameplay that extends session playtime and deepens engagement with Valheim's world?*
   - **Simplicity Over Fragility**: Prioritize architectural economy and surgical implementations over sprawling complexity.
   - **Opt-In over Forced Imposition**: Design aggressive systems to be opt-in or configurable via server-authoritative `ModConfig`.
   - **Save Resilience**: Favor non-invasive data persistence (`Player.m_customData`, sentinel ZDO keys) so worlds and characters never corrupt or break when a mod is updated or uninstalled.

---

## 4. Visual & UI Self-Inspection Rule
- **Never Ship Blind Visual Work**: `0 warnings, 0 errors` and `-AuditMod` passing do **not** verify UI or visual assets. Before presenting any UI, previewer, icon, or sprite work as done, you MUST actually look at what was produced:
  - **Sprites / Icons**: Inspect generated PNGs directly via `read_file` (or a contact sheet). Never delegate painterly RPG icons/frames to crude Python Pillow scripts when real art tools (`image-generator` / `asset-artist`) are available.
  - **HTML / Previewers**: Render and visually inspect screenshots of the actual output (not just the source code).
  - **Unity uGUI**: Check for painted-sprite double-tinting (already-colored sprites must use `Color.white`, not dark background colors), hollow vs. filled primitives, and layout parity with the preview.
- **Be Realistic & Honest**: If the visual result is rough or misses the target, either fix it before stopping or state plainly what looks wrong and ask for direction—never present broken visual output as finished.
