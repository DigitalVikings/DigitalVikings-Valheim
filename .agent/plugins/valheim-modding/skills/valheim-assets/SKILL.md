---
name: valheim-assets
description: Lead Technical Artist workflow for vibe-coding Valheim 3D weapons, pieces, armors, PBR textures, VFX, and skeletal animations using Concept-to-3D (local GPU Hunyuan3D-2 / TripoSG), headless Blender finishing (`valheim_adapter.py`, `valheim_presets.py`, `valheim_rig.py`, `valheim_textures.py`), Mixamo/BVH retargeting, EEVEE visual critique, and Unity/Zero-Unity runtime handoff. Activate when designing, generating, importing, rigging, animating, or troubleshooting custom mod assets.
---

# Valheim Assets & Animation Production Pipeline

You are the **Lead Technical Artist** translating natural-language creative direction into **game-ready, Valheim-native 3D assets and animations** (`Unity 6000.0.75f1` + `Blender 5.3` + local `RTX 5080` GPU inference).

---

## 1. Pick the Right Production Method (Never Default to Raw `bmesh` Art)

Choose the simplest tool that delivers genuinely appealing silhouettes and Valheim parity:

| Target Asset | Best Generation Stack | Key Helper |
| :--- | :--- | :--- |
| **Hero Weapons, Shields, Helmets, Trophies, Props** | 2D Concept (`generate_image`) → Crop/PBR (`valheim_textures.py --concept`) → RTX 5080 Image-to-3D (`.glb`) → Headless Blender Finishing & Projection | `tools/AssetPipeline/AI/image_to_3d.py` + `valheim_adapter.py` |
| **Architectural Build Pieces, Pillars, Runestones, Hard-Surface Tools** | Blender Modifiers / Curves / Booleans / Clean Bevels + Shared Low-Res Atlas ([procedural_style_guide.md](references/procedural_style_guide.md)) | `valheim_presets.py` + `valheim_textures.py` |
| **Armor / Cloaks (`attach_skin`)** | 3D mesh fitted around Valheim mannequin → Automated 53-bone weight transfer (`BoneReorder`-safe) | `valheim_rig.bind_armor_to_humanoid()` |
| **Humanoid Combat Swings & Emotes** | Existing `.fbx`/`.bvh` motion retargeted onto Valheim's 53-bone Humanoid skeleton, OR expressive key-pose curves | `valheim_rig.py` (`set_bone_euler`, `export_runtime_anim`) |
| **Procedural Magic / Elemental VFX** | `valheim_vfx.py` (4×256 RGBA sprites + `ShockwaveRing`/`SlashArc` meshes + EEVEE sheet) → `vfx[]` / `includeTrail` in `build_manifest.json` OR `ModAssetLoader.CreateRuntimeCompositeVfxPrefab` / `AttachWeaponTrail` | `valheim_vfx.py` + `ModAssetLoader` / `AssetBundleBuilder.cs` |
| **Custom Biome Terrain, Trees & Clutter** | Seamless toroidal terrain PBR + 2×2 tiled proof + bark PBR + leaf/grass alpha-cutout cards + `Tree`/`Tree_Log`/`Tree_Stub` + `GrassClutter` (`UV2.y` / local-Y wind) + EEVEE biome sheet | `tools/AssetPipeline/Blender/valheim_biome_art.py` |

---

## 2. Mandatory Valheim Asset Invariants (Audited Against Vanilla Prefabs)

1. **Weapon Orientation (`RightHand_Attach` Parity)**:
   - Author upright in Blender: haft runs along **`+Z`**, grip origin sits at **`(0, 0, 0)`** (butt ~`-0.16m`, head ~`+0.40m..+0.78m`), and cutting edge / heavy blade face points toward **`+X`**.
   - When mounted via `ModAssetLoader.CreateRuntimeWeaponPrefab`, default `modelLocalEuler = (90, 0, 0)` matches vanilla `AxeJotunBane` and `SwordSilver` (`attach` child rotated `+Z` along hand forward, `+X` edge out).
2. **Poly Budgets**:
   - 1H/2H Weapons & Tools: `1,000 – 2,500` triangles (`decimate_if_needed` handles dense neural meshes automatically).
   - Build Pieces: `200 – 1,500` triangles (`New` + optional `Worn` / `Broken` LODs + `$hud_snappoint_*`).
3. **Valheim Layers & Naming**:
   - No spaces `' '` or `')'` anywhere in networked prefab names (`ZNetView` / Jötunn `IsValid()` rejects them).
   - Layers: `0` Default/VFX, `8` effect lights, `9` character, `10` piece + `$hud_snappoint_*`, `12` item + `attach`.
4. **Shader & Linear Texture Packing**:
   - Name Blender/Unity materials `JVLmock_<SoftRefKey>` (`Creature`, `Piece`, `Player`, `AlphaParticle`, `LitParticles`, `WeaponGlow`, `Vegetation`, `Grass`, `Heightmap`, `StaticRock`).
   - Unity/Valheim `Custom/Creature` uses `_MainTex`, `_BumpMap` (linear DXT5nm swizzled `(R=255, G=G, B=255, A=R)` at runtime), `_MetallicGlossMap` (`R=Metallic, A=1-Roughness`, `_UseGlossmap=1`), and `_EmissionMap` / `_EmissionColor`.
   - `Custom/Vegetation` (`UV2.y` / local `Y` wind weights, not `COLOR0`) and `Custom/Grass` (`local Y`, ground root at `Z=0`) drive biome tree sway and clutter wind cleanly without vertex color painting.
   - `valheim_textures.py` automatically outputs all 6 maps including `*_metallic_smoothness.png`.

---

## 3. Standard Visual Production Loop

1. **Concept Gate (2D First — Local GPU `FLUX.2-klein-4B` or Cloud `image-generator`)**:
   - Never manually script organic creature/character `bmesh` geometry unattended. Either use local on-device generation (`AssetPipeline\.venv_2d\Scripts\python.exe AssetPipeline\AI\concept_gen.py --subject "..." --preset creature-ortho --out concept.png`) or Orchestrator `image-generator`; if neither produces an acceptable concept or you believe simple hand-crafted Blender geometry is genuinely appropriate for a geometric prop, **consult the Orchestrator for explicit manager approval** before proceeding.
     > *"Strictly orthographic side profile view facing right, dark charcoal flat background, stylized Viking hand-painted low-poly aesthetic, crisp silhouette, all legs separated, no text, no cast shadows."*
   - Extract tightly cropped RGBA cutout + derived PBR maps:
     ```powershell
     py AssetPipeline\Blender\valheim_textures.py --concept concept.png --out AssetPipeline\Staging\<ModName> --prefix <AssetName>
     ```
2. **Local GPU Sculpt (`.glb`)**:
   - Run local RTX 5080 Image-to-3D (`AssetPipeline\.venv_3d\Scripts\python.exe AssetPipeline\AI\image_to_3d.py --image ... --out ...`).
3. **Blender Finish & Orientation Lock**:
   - **Planar/Silhouette Weapons**: Run `valheim_adapter.py` with `--kind weapon --uv-mode auto` + concept PBR maps.
   - **Hero Asymmetric Armor / Creatures / Complex Props (Multi-View SmartAtlas Bake)**: When front/back asymmetry matters (fur cape back vs chest rune front, shield back straps vs heraldry), have the Orchestrator generate a matching Back Concept referenced to the Front Concept (`image-generator`), extract `front_*` and `back_*` maps via `valheim_textures.py`, and run `valheim_adapter.py` with `--back-albedo` (auto-selects `--uv-mode multiview`). Blender normal-blends Front (`-Y`), Back (`+Y`), and 3D grazing-rim grain directly into a single non-overlapping 1024×1024 `SmartAtlas` PBR texture set (`--show-back` renders Front/Right/Back/Iso).
   - **Quadruped Beasts & Monsters (`--kind creature --rig-creature`)**: Generate an orthogonal full side-profile concept, extract PBR maps, sculpt `.glb`, and run `valheim_adapter.py --kind creature --rig-creature` (auto-selects `--proj-axis x` Left/Right `SmartAtlas` baking, slices paw/spine landmarks to fit a Generic quadruped skeleton with `"Head"`/`"Jaw"`/`"Tail"` + 4 legs, snaps 100% of vertices, synthesizes `Idle`/`Walk`/`Run`/`Attack1`/`Stagger` FBX Actions, and renders `<PrefabName>_poses.png` for visual rig verification).
   - **Single-Material 360° Shields, Stone Pieces & Tools**: Use `--uv-mode smart --material-preset <forged_iron|dark_steel|silver_runic|bronze|carved_stone|hardwood|leather|bone> --bake-pbr` for uniform procedural curvature edge-wear + micro-normal baking (plus `--snappoints --piece-lods` for pieces, or `--rig-armor --armor-slot <chest|helmet|cape|legs>` to transfer 53-bone Humanoid weights).
   ```powershell
   & "$env:LOCALAPPDATA\Programs\Blender Foundation\blender-5.3.0-windows-x64\blender.exe" --background --python-exit-code 1 --python AssetPipeline\Blender\valheim_adapter.py -- `
     --input raw.glb --out AssetPipeline\Staging\<ModName> --name <PrefabName> --mod <ModName> `
     --kind shield --target-tris 1600 --material-preset dark_steel --bake-pbr

   # Procedural VFX sprites (256x256 RGBA), ShockwaveRing/SlashArc meshes, & EEVEE VFX preview sheet
   & "$env:LOCALAPPDATA\Programs\Blender Foundation\blender-5.3.0-windows-x64\blender.exe" --background --python-exit-code 1 --python AssetPipeline\Blender\valheim_vfx.py -- `
     --out AssetPipeline\Staging\<ModName> --prefix FrostRune --mod <ModName> --merge-manifest

   # Custom Biome Art (toroidal terrain PBR, bark/leaf/grass cutouts, Tree/Log/Stub + GrassClutter, & EEVEE sheet)
   & "$env:LOCALAPPDATA\Programs\Blender Foundation\blender-5.3.0-windows-x64\blender.exe" --background --python-exit-code 1 --python AssetPipeline\Blender\valheim_biome_art.py -- `
     --biome savannah --out AssetPipeline\Staging\<ModName> --name Savannah --mod <ModName> --merge-manifest
   ```
4. **Mandatory EEVEE Self-Critique (`read_file`)**:
   - `valheim_adapter.py` automatically outputs both `<PrefabName>_preview.png` (4-view studio sheet) and a transparent `<PrefabName>_icon.png` (`128×128` RGBA orthographic hero icon, added to `build_manifest.json` `extraAssets`; customize with `--icon-size` / `--icon-roll` or standalone via `valheim_preview.py`).
   - Always inspect `<PrefabName>_preview.png` and `<PrefabName>_icon.png` via `read_file` before reporting completion! Verify:
     - Edge/blade faces `+X` cleanly and haft runs `+Z`.
     - Zero floating caps, zero stretched/mirrored UV seams, clean edge bevel lighting, crisp icon silhouette.
     - If proportions or alignment look off, adjust `--euler` / `--grip-frac` / `--target-tris` or re-bake and re-render before handing off.
5. **Runtime / Bundle Handoff**:
   - Copy `<PrefabName>.obj`, `<Prefix>_*.png` (and `<PrefabName>.valheim_anim.json` if animated) to `mods/<ModName>/assets/` for immediate Zero-Unity `ModAssetLoader` wiring, **and** keep `<PrefabName>.fbx` + `build_manifest.json` ready in `tools/AssetPipeline/Staging/<ModName>/` for `tools/scripts/build-asset-bundle.ps1` (headless) or project-scoped `unityMCP` when Unity Editor is open on `tools/AssetPipeline/UnityProject`.
