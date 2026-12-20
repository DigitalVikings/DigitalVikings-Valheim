# Unity 6000.0.75f1 Setup Dossier (PC-Side Action Items)

**Current Status**:
- **Ready Now (No PC Access Needed)**: Blender `5.3.0`, Python `3.14` (`PIL` + `numpy`), `image-generator`, and the **Zero-Unity Runtime Pipeline** (`ModAssetLoader` `.obj` + `.png` + `ParticleSystem` + `RuntimeBoneAnimationDriver` `.valheim_anim.json`) are all installed and verified.
- **Pending (Requires Physical / Interactive PC Access)**: Installing and activating **Unity `6000.0.75f1`** for compiling native Unity `.bundle` archives (`AnimationClip`s, `AvatarMask`s, skinned armor meshes, and complex bundle prefabs).

---

## Why This Couldn't Be Completed Remotely
1. **Windows UAC Elevation**: The agent shell runs un-elevated (`Administrator: False`) and cannot approve Windows UAC prompts.
2. **Unity Account License**: Unity 6 `-batchmode` enforces a Unity ID license check via Unity Hub before it can compile AssetBundles.

---

## 2-Minute Setup Checklist When You're Back at the PC

The `4.03 GB` Unity installer is **already downloaded** on disk—no re-download needed.

### Step 1: Install Unity `6000.0.75f1` (Elevated PowerShell)
Run in an **Administrator PowerShell** window:
```powershell
Start-Process -Wait -FilePath "$env:LOCALAPPDATA\Packages\UnityTechnologies.UnityHub_2vrhnee42bhxm\LocalCache\Roaming\UnityHub\downloads\UnitySetup64-6000.0.75f1.exe" -ArgumentList '/S /D="C:\Program Files\Unity\Hub\Editor\6000.0.75f1"'
```
*(Or open **Unity Hub** from the Start Menu and approve its pending `6000.0.75f1` install prompt.)*

### Step 2: Activate Free Unity Personal License (One-Time)
1. Open **Unity Hub**.
2. Sign in with your Unity ID.
3. Click **Settings (gear) → Licenses → Add → Get a free personal license**.
4. Confirm `C:\Program Files\Unity\Hub\Editor\6000.0.75f1\Editor\Unity.exe` appears under **Installs** (use **Locate** if installed manually via Step 1).

### Step 3: Verify the Entire Headless Pipeline
Run from `.`:
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".\scripts\build-asset-bundle.ps1" -CheckTools
powershell -NoProfile -ExecutionPolicy Bypass -File ".\scripts\test-asset-pipeline.ps1"
```
Once `test-asset-pipeline.ps1` prints `[PASS]` across all 3 steps (including Unity `.bundle` compilation and `inspect-assets.ps1 -AuditBundle`), agents can compile full `.bundle` files headlessly with zero further manual steps.
