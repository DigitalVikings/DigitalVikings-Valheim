# Valheim Mod Research & Literature Review Reference

When surveying existing game systems or planning mod concepts, maintain objective, high-density technical dossiers.

---

## 1. Research Principles

- **Objective Technical Tone**: Present mechanics, constraints, and trade-offs factually. Avoid subjective value judgments ("good", "bad", "superior").
- **Empirical Player Demand**: Infer player desire from Thunderstore download metrics and active ecosystem trends rather than speculation.
- **Conceptual Disentanglement**: Rigorously separate intersecting mechanics into clean boundaries (e.g. Raids vs. Creature AI, Combat Damage vs. Armor Mitigation).
- **Link Integrity**: Always link directly to external mods (`[ModName](https://thunderstore.io/c/valheim/p/Author/ModName/)`).

---

## 2. Automated Ecosystem Discovery & Reconnaissance

Use the built-in offline search and disassembly tools:
```powershell
# Search all 14,000+ Thunderstore packages offline
search-mods.ps1 -Query "stamina" -Category "Gameplay" -MinDownloads 1000 -Sort Downloads

# Inspect a mod's Harmony patches, RPCs, and safety audit in <2s
search-mods.ps1 -Inspect "Author/ModName"

# Decompile specific classes from cached mod DLLs
inspect-assembly.ps1 -Thunderstore "Author/ModName" -Type "VisibilitySystem" -Decompile
```

---

## 3. Standard Research Dossier Template

Research documents stored in `ModResearch/` follow a 4-part structure:

### 1. System Overview
Concise 1-2 paragraph summary of the system's role in the gameplay loop.

### 2. Vanilla Implementation & Limitations
- Underlying C# classes (`BaseAI`, `Ship`, `WearNTear`, `ItemDrop.ItemData`), data flow, and components.
- Concrete failure states, computational bottlenecks, elevation breaks, or player cheese vectors.

### 3. Existing Mod Landscape
Comparison table of existing solutions:

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[ExampleMod](url)** | *Author* | Brief summary | Code-only patch / Custom prefabs / YAML DSL |

### 4. Design Potentials & Technical White Space
- **Addressed Potentials**: Approaches already solved by existing mods (marked `[Covered by OtherMod]`).
- **Open Technical White Space**: Untapped mechanics and unaddressed niches where no performant solution exists.
- Categorize by:
  - Code-only / mathematical transformations (100% save-safe).
  - Prefab / item expansions (requires cleanup on uninstall).
  - Persistence mechanisms (`Player.m_customData` vs. `ZDO`).
