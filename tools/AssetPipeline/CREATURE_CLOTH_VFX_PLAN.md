# Non-Humanoid Creatures, Cloth Physics & Richer VFX Plan (`DigitalVikings`)

Grounded in Valheim prefab inspection (`CapeWolf`, `CapeLinen`, `Wolf`, `Boar`, `VisEquipment`, `ZSyncAnimation`, `CharacterAnimEvent`).

---

## 1. Skinned Armor & Cloth Physics Pipeline (Capes, Tunics, Banners)
### Engine Facts Observed
- Valheim armor and capes use an inactive `attach_skin` child hierarchy; at equip time, `VisEquipment.AttachArmor` / `AttachItem` reassigns every `SkinnedMeshRenderer.rootBone` and `.bones` directly to `Player`'s `m_bodyModel` bone array (count and exact bone order must match `Player.prefab`).
- Vanilla capes (`CapeWolf`, `CapeLinen`) use **`MagicaCloth2.MagicaCloth`** (`VisEquipment.SetupCloth` initializes and maps `VisEquipment.m_clothColliders` via `ReplaceTransform(m_boneMap)`), alongside `UnityEngine.Cloth` reset hooks in `Character.RPC_ResetCloth`.

### Implementation Steps
1. **Blender Armor & Cape Slot Export (`valheim_rig.py` + `valheim_adapter.py`)**:
   - Paint weight gradients cleanly onto cape vertex groups (`ArmorPin` mask for collar/shoulder locked vertices vs free flowing hem) and preserve UV + vertex color channels in `.fbx`.
2. **Unity Prefab Builder (`AssetBundleBuilder.cs`)** *(after Unity `6000.0.75f1` activation)*:
   - Add `"armor"` prefab kind constructing `Root (Layer 12) -> attach (Layer 12, dropped weapon/drop view) + attach_skin (inactive, Layer 0/9, SkinnedMeshRenderer wired to matching 53-bone Humanoid transform array)` + `ItemDrop` shader restoration.
   - Add optional `ClothSpec` attaching `UnityEngine.Cloth` (zero-dependency fallback) or reflection-wired `MagicaCloth2` constraints pinned by vertex color/weight threshold.

---

## 2. Non-Humanoid Creature Rigging & Generic Locomotion
### Engine Facts Observed
- Vanilla quadrupeds (`Wolf`, `Boar`) use **Generic `Animator`** controllers (no Humanoid Avatar):
  - Visual hierarchy: `Visual` (`LODGroup`, `LevelEffects`) → Model GO (`Animator`, `CharacterAnimEvent`, `AnimationEffect`) → Skeleton Root (`CG`/`Pelvis`) + `SkinnedMeshRenderer`.
  - Required Animator parameters synced by `ZSyncAnimation` / `Character` / `MonsterAI`:
    - Floats: `forward_speed`, `sideway_speed`, `turn_speed`, `tilt`.
    - Bools: `alert`, `inWater`, `onGround`, `sleeping`, `dead`, `falling`.
    - Triggers: `attack1` (or custom `m_attackAnimation`), `attack_abort`, `stagger`, `consume`.
  - Optional `"Head"` bone child enables automatic `CharacterAnimEvent` look-at IK; 4 foot transforms wire cleanly into `FootStep.m_feet`.

### Implementation Steps
1. **Generic Rig Archetypes (`valheim_rig.py`)**: Add `create_quadruped_armature()` (Pelvis, Spine0..2, Neck, Head, Jaw, Tail0..2, L/R Front/Rear Limb chains) + automatic heat-map/voxel weight binding for AI-sculpted `.glb` creatures.
2. **Motion Synthesis & Retargeting (`valheim_retarget.py`)**: Support Generic quadruped gait curves (`idle`, `walk`, `run`, `attack1`, `stagger`, `death`) exported cleanly into multi-clip `.fbx` files.
3. **Unity Generic Controller Compiler (`AssetBundleBuilder.cs`)**: Generate `AnimatorController` assets automatically from `build_manifest.json` `"creatures"` specs wired directly to `forward_speed`, `turn_speed`, `alert`, `attack1`, and `stagger` transitions, plus `FootStep` and `CapsuleCollider` fitting.

---

## 3. Richer VFX Beyond Sphere Bursts (`AssetBundleBuilder.cs` & `ModAssetLoader`)
1. **Weapon Slash Ribbons & Projectile Trails**: `TrailRenderer` + `WeaponGlow` / `AlphaParticle` gradient curves attached to `attach/equiped` sockets (`--kind vfx_trail`).
2. **Ground Rune Decals & AoE Rings**: Custom Blender-projected flat rune meshes with additive/alpha SoftRef shader + scale/fade animation curves (`VikingWards` dome/pulse rings, boss ground telegraphs).
3. **Multi-Stage Composite VFX**: Sub-emitters (initial burst + lingering embers/frost mist + dynamic `Point light` fade curves + bundled `ZSFX` trigger).
