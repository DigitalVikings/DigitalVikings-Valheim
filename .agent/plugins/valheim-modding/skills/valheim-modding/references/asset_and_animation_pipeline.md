# Valheim Headless Asset & Animation Pipeline Reference

This guide defines the **agent-driven, zero-GUI asset & animation pipeline** for Valheim (`Unity 6000.0.75f1`), turning natural-language prompts into compiled `.bundle` files and C# runtime wiring via headless **Blender (`bpy`)** and **Unity `-batchmode`**.

---

## 1. End-to-End Architecture

```
Prompt / Spec
   ├── 2D Textures / Icons ──▶ image-generator / Python PIL ──▶ Staging PNGs
   ├── 3D Meshes & Anim   ──▶ Headless Blender (`bpy`)      ──▶ Staging FBX + build_manifest.json
   └── Pure VFX / Masks   ──▶ build_manifest.json (JSON)    ──┘
                                                               │
                                                               ▼
   scripts/build-asset-bundle.ps1 ──▶ Unity 6000.0.75f1 (-batchmode -quit)
                                                               │
                                                               ▼
   <ModName>/assets/<bundle>.bundle ──▶ ModAssetLoader + Jötunn + PlayableAnimationDriver
```

### Tool Check & CLI Runner
```powershell
# Check whether Blender CLI and Unity 6000.0.75f1 are installed
.\scripts\build-asset-bundle.ps1 -CheckTools

# Run a headless Blender script + compile AssetBundle into <ModName>/assets/
.\scripts\build-asset-bundle.ps1 -ModName "MyMod" -BlenderScript "AssetPipeline\Blender\templates\example_weapon.py"

# Compile directly from an existing AssetPipeline/Staging/<ModName>/build_manifest.json (e.g. pure VFX or AvatarMasks)
.\scripts\build-asset-bundle.ps1 -ModName "MyMod"
# Run end-to-end pipeline smoke test (Blender + C# Scaffold/Audit + Unity if installed)
.\scripts\test-asset-pipeline.ps1

# Statically audit a compiled .bundle file for naming, shader, layer, and AnimationClip issues
.\.agent\plugins\valheim-modding\scripts\inspect-assets.ps1 -AuditBundle "MyMod\assets\mymod.bundle"
```

---

## 2. Blender Authoring Library (`AssetPipeline/Blender/`)

- **`valheim_rig.py`**:
  - `create_valheim_humanoid_armature()` builds the exact **53-bone Valheim Player Humanoid skeleton** (`Hips` `[0]` through `RightToeBase` `[52]`) plus equipment attachment sockets (`LeftHand_Attach`, `RightHand_Attach`, `Helmet_attach`, `BackShield_attach`, `BackOneHanded_attach`, `BackTwohanded_attach`, `BackBow_attach`, `BackAtgeir_attach`, `BackTool_attach`).
  - `bind_armor_to_humanoid(armor_obj, arm_obj)` transfers vertex weights from a proportional mannequin onto custom `attach_skin` armor/cloaks while preserving the exact 53-bone order.
  - Scale & orientation: 1 Blender unit = 1 meter (~1.80m Viking height, facing `-Y`, Z-up). `export_valheim_fbx(...)` converts cleanly to Unity (`axis_forward='-Z'`, `axis_up='Y'`, `FBX_SCALE_UNITS`).
  - `set_bone_euler(arm, frame, bone_name, rx, ry, rz)` / `set_bone_location(...)` simplify procedural keyframing.
- **`valheim_preview.py`**:
  - `render_preview_sheet(out_png, objects=None)` renders a 2×2 headless `BLENDER_WORKBENCH` contact sheet (Front, Right, Top, 3/4 Iso) so agents can inspect silhouettes via `read_file` before compiling the AssetBundle.
- **`valheim_presets.py`**:
  - `create_valheim_material(shader_softref="Creature", ...)` names materials `JVLmock_<SoftRefName>` so Unity + Jötunn map them to Valheim's real shaders.
  - `ensure_clean_mesh(obj, auto_uv=True)` applies transforms, recalculates normals, and runs headless `uv.smart_project`.
  - `generate_lod_copy(obj, name, decimate_ratio)` creates `largelod` / `Worn` / `Broken` meshes.
  - `add_snappoint(name, location, parent)` creates `$hud_snappoint_<name>` empties.
  - `compute_unity_bounds(obj)` calculates Unity-space `BoxCollider` center/size for `build_manifest.json`.
  - `export_valheim_obj(filepath, objects)` exports triangulated Unity-oriented `.obj` meshes.
  - `write_build_manifest(staging_dir, bundle_name, entries)` emits `build_manifest.json`.
- **Templates**: `AssetPipeline/Blender/templates/example_weapon.py`, `example_piece.py`, `example_emote.py`, and `AssetPipeline/UnityProject/Assets/Templates/example_vfx_manifest.json`.

---

## 3. Unity `6000.0.75f1` Headless Compiler (`AssetPipeline/UnityProject/`)

`AssetBundleBuilder.BuildFromCli` reads `build_manifest.json` and builds `.bundle` files without referencing `assembly_valheim.dll` (Valheim components like `ZNetView`, `ItemDrop`, `Piece`, `WearNTear`, `TimedDestruction` are wired in typed C# via `ModAssetLoader`):

- **`prefabs[]`**:
  - `kind: "weapon"` / `"item"` → Root on Layer `12` (`item`), `attach` child, `collider` (`BoxCollider`), optional inactive `equiped` child.
  - `kind: "piece"` → Root on Layer `10` (`piece`), `BoxCollider`, `New` child with `LODGroup`, and `$hud_snappoint_*` inactive empties.
  - `kind: "generic"` → Root on Layer `0` (`Default`).
- **`animations[]`**:
  - Configures `ModelImporter` (`rigType`: `"Humanoid"` or `"Generic"`), sets `loopTime`, attaches `AnimationEvent`s (`Hit`, `TrailOn`, `TrailOff`, `Chain`, `ResetChain`, `Speed`, `FootStep`), and extracts standalone `.anim` assets.
- **`avatarMasks[]`**:
  - Generates `UpperBody` (`AvatarMask` enabling spine/head/arms/hands and disabling root/legs/foot IK) or `FullBody` masks.
- **`vfx[]`**:
  - Procedurally constructs `ParticleSystem` + `ParticleSystemRenderer` prefabs (Layer `0`) with `JVLmock_AlphaParticle` / `JVLmock_LitParticles` shaders and optional child `Point light` (Layer `8`).

---

## 4. Valheim Layers & Shader Restoration Trap

### Critical Shader Rule
`Jotunn`'s `MockManager.FixShader` resolves `JVLmock_<Name>` via `AssetManager.GetSoftReference<Shader>(name)`, which keys SoftRef `.shader` assets by **filename without extension**, **NOT** by Unity shader path (`Custom/Piece`):

| Use Case | Valheim Shader Name | `JVLmock_*` Stub / SoftRef Key |
| :--- | :--- | :--- |
| Build Pieces | `Custom/Piece` | `JVLmock_Piece` (`Piece`) |
| Weapons, Items, Creatures | `Custom/Creature` | `JVLmock_Creature` (`Creature`) |
| Player / Skinned Armor | `Custom/Player` | `JVLmock_Player` (`Player`) |
| Static Rocks / Props | `Custom/StaticRock` | `JVLmock_StaticRock` (`StaticRock`) |
| Vegetation | `Custom/Vegetation` | `JVLmock_Vegetation` (`Vegetation`) |
| Particles (Alpha / Lit) | `Custom/AlphaParticle` / `Custom/LitParticles` | `JVLmock_AlphaParticle` / `JVLmock_LitParticles` |
| Particles (Standard Unlit) | `Particles/Standard Unlit2` | `JVLmock_Particle Standard Unlit` |
| Weapon Glow / Trails | `Unlit/WeaponGlow` | `JVLmock_WeaponGlow` (`WeaponGlow`) |

`ModAssetLoader.RestoreValheimShaders(prefab)` resolves these automatically on `PrefabManager.OnVanillaPrefabsAvailable` (skipping dedicated servers where `SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null`).

### Layer & Naming Invariants
- **No Spaces or `)` with `ZNetView`**: Jötunn's `GameObjectExtension.IsValid()` rejects networked prefab names containing spaces `' '` or `')'`.
- **Layers**: `0` (`Default` — VFX/SFX/Creature `Visual`), `8` (`effect` — Point lights), `9` (`character` — Creature root), `10` (`piece` — Build pieces + `$hud_snappoint_*`), `12` (`item` — Dropped items + `attach`).
- **Skinned Armor (`attach_skin`)**: Must call `Jotunn.Utils.BoneReorder.ApplyOnEquipmentChanged()` in `Awake()` unless vertex weights strictly match Valheim's 53-bone index order `[0..52]`.
- **VFX Lifecycle**: Always attach `TimedDestruction` (`m_triggerOnAwake = true`) to custom VFX/SFX prefabs (`ModAssetLoader.AttachVfxComponents`).

---

## 5. Runtime Custom Animation & Zero-Unity Fallback

Mods created with `scaffold-mod.ps1 -WithAnimations` include both paths in `src/Assets/`:

1. **Unity `.bundle` Path (`PlayableAnimationDriver`)**:
   - Injects Humanoid `AnimationClip`s onto `Player`'s `Animator` via `PlayableGraph` + `AnimationLayerMixerPlayable` + `AvatarMask` without mutating `Player_animator`.
2. **Zero-Unity Runtime Path (`ModAssetLoader` + `RuntimeBoneAnimationDriver`)**:
   - **3D Weapons, Pieces & VFX**: `ModAssetLoader.CreateRuntimeWeaponPrefab` / `CreateRuntimePiecePrefab` / `CreateRuntimeVfxPrefab` construct Valheim prefabs directly at runtime from Blender-exported `.obj` + `.png` + `PrefabManager.Cache.GetPrefab<Shader>` + `ParticleSystem` + `TimedDestruction`.
   - **Skeletal Animations**: `RuntimeBoneAnimationDriver` loads Blender-exported `.valheim_anim.json` (`valheim_rig.export_runtime_anim`) via `JsonUtility` and applies top-down character-space bone aim rotations in `CharacterAnimEvent.CustomLateUpdate` (`Quaternion.FromToRotation`) with `upperBodyOnly` support and event callbacks (`Hit`, `TrailOn`, `TrailOff`).
- **IK & Root Motion Damping**: Patches `CharacterAnimEvent.OnAnimatorIK` and `OnAnimatorMove` to scale down vanilla look-at/foot IK and root motion proportionally while either driver is active.
- **Combat Clips**: Any clip played as an attack must define `AnimationEvent` markers for `Hit` (or `OnAttackTrigger`), `TrailOn`/`TrailOff`, and `Chain`/`ResetChain`.
- **Multiplayer Sync**: Synchronize active custom clip name/start tick via custom `ZDO` keys (writing explicit `""` / `0` sentinels on stop, never `ZDO.Remove*`) or `ZRoutedRpc`.
