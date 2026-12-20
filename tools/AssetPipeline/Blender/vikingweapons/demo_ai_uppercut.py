import os
import sys

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_ROOT = os.path.dirname(SCRIPT_DIR)
if BLENDER_ROOT not in sys.path:
    sys.path.insert(0, BLENDER_ROOT)

import valheim_rig
import valheim_preview

WORKSPACE_ROOT = os.path.dirname(os.path.dirname(BLENDER_ROOT))
STAGING_DIR = os.path.join(WORKSPACE_ROOT, "AssetPipeline", "Staging", "VikingWeapons")
BVH_PATH = os.path.join(STAGING_DIR, "uppercut_ai.bvh")
BLEND_PATH = os.path.join(STAGING_DIR, "uppercut_ai.blend")
PREVIEW_PATH = os.path.join(STAGING_DIR, "uppercut_ai_preview.png")
FBX_PATH = os.path.join(STAGING_DIR, "Anim_UppercutAI.fbx")


def main():
    valheim_rig.clear_scene()
    arm = valheim_rig.create_valheim_humanoid_armature("Armature", include_attach_sockets=True)
    body = valheim_rig.create_reference_humanoid_body(arm, name="ReferenceBody")

    start_f, end_f = valheim_rig.retarget_bvh_to_valheim(BVH_PATH, arm, target_fps=30)
    valheim_rig.save_blend_preview(BLEND_PATH)

    # Render 2x3 keyframe contact sheet
    span = max(1, end_f - start_f)
    frames = [
        start_f,
        start_f + int(span * 0.25),
        start_f + int(span * 0.42),
        start_f + int(span * 0.58),
        start_f + int(span * 0.78),
        end_f,
    ]
    valheim_preview.render_preview_sheet(
        PREVIEW_PATH,
        objects=[body],
    )

    valheim_rig.export_valheim_fbx(FBX_PATH, objects=[arm], bake_anim=True)
    print(f"[demo_ai_uppercut] Done: frames {start_f}..{end_f}, blend={BLEND_PATH}, preview={PREVIEW_PATH}")


if __name__ == "__main__":
    main()
