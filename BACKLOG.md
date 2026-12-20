# DigitalVikings Studio Backlog & Toolchain Roadmap

Persistent backlog of parked tools, blocked PC setup items, and planned major pipeline expansions (kept separate from `.agent/state.json` sprint history).

---

## 1. Ready for Unity Live Pass
- **Unity `6000.0.75f1` Installed + `CoplayDev/unity-mcp` Wired**
  - **Status**: Unity `6000.0.75f1` is installed at `C:\Program Files\Unity\Hub\Editor\6000.0.75f1`, and `com.coplaydev.unity-mcp` is added to `tools/AssetPipeline/UnityProject/Packages/manifest.json` + `~/.gemini/config/mcp_config.json`.
  - **Follow-on Implementation**:
    - Add `"armor"` (`SkinnedMeshRenderer` + `attach_skin` hierarchy + `Player` SoftRef shader) and `"creature"` (Generic `AnimatorController` + `FootStep`) prefab builders to `tools/AssetPipeline/UnityProject/Assets/Editor/AssetBundleBuilder.cs` (multi-layer VFX, slash ribbons & ground rune decals already implemented offline + in `AssetBundleBuilder.cs`; ready for live Unity compile & visual review).
  - **Verification Gate**: `scripts/test-asset-pipeline.ps1` passes all 3 sections (`Blender` + `C# Audit` + `Unity .bundle` & `-AuditBundle`).

---

## 2. Waiting on In-Person PC Review (Deferred Until Return)
- **Audio & SFX Pipeline — Phase 2–3 (`tools/AssetPipeline/AUDIO_SFX_PLAN.md`)**
  - *Done*: Offline Foley WAV synthesizer (`tools/AssetPipeline/AI/valheim_sfx.py`) + Zero-Unity `ZSFX`/`AudioSource` runtime loader (`ModAssetLoader.LoadWavAudioClip`, `CreateRuntimeSfxPrefab`).
  - *Waiting*: Listening evaluation of generated `.wav` SFX in-game before building local RTX 5080 generative Foley (Phase 2) and Unity Vorbis compression (Phase 3).

---

## 3. Parked Backlog (Medium / Deferred Priority)
- **Standardize `ROADMAP.md` & `BACKLOG.md` Formatting**
  - **Why**: Define a shared lightweight structure separating active sprint items (`ROADMAP.md`) from parked ideas (`BACKLOG.md`) before populating all 16 mods.
- **Custom Studio UI System ("Native-Plus" HUD & VikingLib Dossier UI)**
  - **Why**: High-polish UI tailored cleanly to our taste, specifically solving compatibility/layout clashes between `VikingLib` dossiers (and downstream HUD/panel widgets) and third-party UI overhauls without replacing Valheim's core screens.
  - **Approach**: Responsive normalized-anchor panels using `Norsebold`, rendered `128×128` asset icons, clean `Esc`/gamepad focus handling, and minimal progressive disclosure (wait until core gameplay/PC visual pass).
- **Local GPU Depth-ControlNet 2D Concept Art & Multiview Inpainting**
  - **Why**: Avoid external image-generation quota bottlenecks when generating matched Front / Back / Side concept sheets or localized detail inpainting (e.g. fur cloak back views locked to a front silhouette).
  - **Approach**: Run a local `Diffusers` SDXL / Flux Depth-ControlNet + IP-Adapter workflow inside `tools/AssetPipeline/.venv_3d` on the RTX 5080, conditioning the back view on a Blender depth/silhouette pass of the front-sculpted `.glb`.
- **Live In-World Visual & Combat Client Verification Harness**
  - **Why**: Dedicated server verification (`scripts/verify-runtime.ps1`) catches boot, initialization, and Harmony errors headlessly, but cannot verify in-hand grip visual alignment, armor clipping in motion, or live 2-peer multiplayer RPC/ZDO sync automatically.
  - **Approach**: Optional automated local client launch + test-command driver that equips spawned items, plays animations, captures screenshots for visual review, and exercises client-server ZDO updates.

---

## 4. Active / Ongoing Pipeline Tracks
- **Non-Humanoid Creatures, Cloth Physics & Richer VFX (`tools/AssetPipeline/CREATURE_CLOTH_VFX_PLAN.md`)**
  - *Implemented Remotely*: Geometry-aware quadruped auto-rigger (`fit_and_bind_quadruped`), 5-clip procedural beast locomotion/combat Actions (`Idle`, `Walk`, `Run`, `Attack1`, `Stagger`), side-flank `SmartAtlas` projection (`--proj-axis x`), 4-pose EEVEE verification sheets (`_poses.png`), and offline/Unity multi-layer VFX (`valheim_vfx.py`, `ShockwaveRing`/`SlashArc` meshes, `CreateRuntimeCompositeVfxPrefab`, `AttachWeaponTrail`).
  - *Queued*: `MagicaCloth2` / cape vertex-pinning & Unity AssetBundle live visual review once PC/Unity access is restored.
