# Valheim Visual & Documentation Design Guides Reference

This reference covers the asset pipelines and documentation standards for Valheim mods: 128x128 keystone icons, 256x256 chiseled Norse thumbnails, and player-centric README authoring.

---

## 1. Keystone & Talent Icon Pipeline (128x128)

To avoid irregular borders, mismatched lighting, and distorted frames in large skill trees:
- **Decoupled Interior Art**: Generate 1:1 square master artwork with **strictly no borders, rings, coins, or text**.
  - Positive prompt: `Dark Nordic fantasy game emblem of [SUBJECT], centered composition, dramatic directional lighting, dark twilight background, painterly Valheim aesthetic, dark vignetted edges, high contrast.`
  - Negative prompt: `border, frame, ring, circle, coin, medallion, ornament, outline, boundary, text, letters, watermark, UI elements, square box`
- **Master Border Overlay**: Reuse a single canonical border template (`keystone_border.png`).
- **Compositing Engine (`apply-keystone-art.ps1` / `composite_keystone.py`)**:
  - Crops input to square, applies circular anti-aliased aperture mask, pastes master border, and Lanczos-downsamples to 128x128 32-bit RGBA PNG (<40 KB).
  ```powershell
  # Batch composite all keystones
  .\scripts\apply-keystone-art.ps1 -All
  ```

---

## 2. Thunderstore Package Thumbnails (256x256)

Package icons (`icon.png`) require striking visual contrast in mod manager lists:
- **Master Raw Art (`icon_raw.png`)**: 1024x1024 PNG with centered hero relic and dark lower third. Never bake text into raw art.
- **Official Typography**: Always use `Norsebold.otf` (Valheim's title typeface).
- **3D Chisel Geometry**: Uses Euclidean Distance Transform (`distance_transform_edt`) capped at 5.5px depth with Blinn-Phong lighting:
  - Top-left directional light $\vec{L} = (-0.65, -0.65, 0.75)$.
  - 4-pass luminous aura (radii 20, 10, 5, 2 px).
  - 3.0px dark silhouette stroke.
- **Anchoring**: Baseline locked 12px from bottom edge ($Y=244$px). Horizontal symmetric centering.
- **Two-Tone Palette**:
  - Prefix `"VIKING"` anchored in Frost Cyan (`#82F5FF`).
  - Suffix colored by mod domain (e.g. `LIB` = Arcane Amethyst `#C873FF`, `WEAPONS` = Molten Forge `#FF910A`).
  ```powershell
  # Apply thumbnail banner across all mods
  .\scripts\apply-thumbnail-banner.ps1 -All
  ```

---

## 3. High-Signal README Design

A mod README exists to help a potential player decide in 30 seconds what the mod changes in gameplay:
- **Format**:
  1. Mod Title & 1-line gameplay hook (omit library attributions like "powered by VikingLib" or tooltip/config implementation notes).
  2. Visual preview (if available).
  3. Gameplay changes grouped cleanly by player-facing category (e.g., separate **Weapons** and **Shields** sections; distinct entries per archetype).
  4. Short **Configuration** note (1–2 sentences: configurable in-game via Configuration Manager, server-synced in multiplayer—no file paths or live-sync implementation details).
  5. **Omit Installation & Requirements sections**: Mod managers handle installation and Thunderstore dependencies automatically.
- **Invariants**:
  - **Precise, Factual, Consistent, Qualitative**: Describe gameplay behavior consistently (e.g., Primary / Secondary / special mechanics) without quantitative numbers (multipliers, percentages, and durations belong in in-game tooltips and drift quickly).
  - **Verify Every Claim Against Code**: Never assume adjectives like "broad cleave" or "high stagger"—check actual config defaults against vanilla before stating a change.
  - **Zero Implementation Details or Self-Evident Caveats**: Never mention internal libraries, tooltip rendering, live-toggle mechanics, or obvious separations (e.g., "2H Greatswords are separated from 1H Swords").
  - Author attributed as **DigitalVikings**.
  - Zero exposure of internal agent architecture, prompt debate labels, or personal developer names.
  - No bloated changelog dumps in README (changelogs belong in `CHANGELOG.md`).
