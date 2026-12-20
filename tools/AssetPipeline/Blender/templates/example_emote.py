"""
Template: Headless Blender Humanoid Animation Generator (`example_emote.py`).

Builds the 53-bone Valheim Humanoid skeleton, keys a looping salute / war-cry
pose animation, exports FBX, and writes `build_manifest.json` with Unity Humanoid
clip import + AnimationEvent configuration.

Usage:
  blender --background --python AssetPipeline/Blender/templates/example_emote.py -- --mod MyMod
"""

import os
import sys
import argparse
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_LIB = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
if BLENDER_LIB not in sys.path:
    sys.path.insert(0, BLENDER_LIB)

from valheim_rig import (
    clear_scene,
    create_valheim_humanoid_armature,
    set_bone_euler,
    export_valheim_fbx,
    export_runtime_anim,
)
from valheim_presets import write_build_manifest


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--mod", default="ExampleMod")
    parser.add_argument("--out", default=None)
    return parser.parse_args(argv)


def key_chest_salute(arm_obj):
    """Key a 45-frame (1.5s @ 30fps) Viking chest-thump salute on the right arm + upper spine."""
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = 45

    # Frame 1: Rest
    set_bone_euler(arm_obj, 1, "Spine2", 0, 0, 0)
    set_bone_euler(arm_obj, 1, "RightArm", 0, 0, 0)
    set_bone_euler(arm_obj, 1, "RightForeArm", 0, 0, 0)

    # Frame 15: Raise right fist across chest
    set_bone_euler(arm_obj, 15, "Spine2", 8, 0, 0)
    set_bone_euler(arm_obj, 15, "RightArm", -45, 35, 30)
    set_bone_euler(arm_obj, 15, "RightForeArm", 0, 105, 0)

    # Frame 30: Hold salute
    set_bone_euler(arm_obj, 30, "Spine2", 8, 0, 0)
    set_bone_euler(arm_obj, 30, "RightArm", -45, 35, 30)
    set_bone_euler(arm_obj, 30, "RightForeArm", 0, 105, 0)

    # Frame 45: Return to rest
    set_bone_euler(arm_obj, 45, "Spine2", 0, 0, 0)
    set_bone_euler(arm_obj, 45, "RightArm", 0, 0, 0)
    set_bone_euler(arm_obj, 45, "RightForeArm", 0, 0, 0)

    bpy.ops.object.mode_set(mode="OBJECT")


def main():
    args = parse_args()
    workspace_root = os.path.abspath(os.path.join(BLENDER_LIB, "..", ".."))
    staging_dir = args.out or os.path.join(workspace_root, "AssetPipeline", "Staging", args.mod)

    clear_scene()
    arm = create_valheim_humanoid_armature(include_attach_sockets=False)
    key_chest_salute(arm)

    fbx_path = os.path.join(staging_dir, "Anim_VikingSalute.fbx")
    export_valheim_fbx(fbx_path, objects=[arm], include_armature=True, bake_anim=True, fps=30)
    export_runtime_anim(
        arm,
        os.path.join(staging_dir, "Anim_VikingSalute.valheim_anim.json"),
        clip_name="VikingSalute",
        fps=30,
        loop=False,
        upper_body_only=True,
    )

    write_build_manifest(
        staging_dir,
        bundle_name=args.mod.lower(),
        entries={
            "animations": [
                {
                    "clipName": "VikingSalute",
                    "fbxFile": "Anim_VikingSalute.fbx",
                    "rigType": "Humanoid",
                    "loop": False,
                    "events": []
                }
            ],
            "avatarMasks": [
                {
                    "name": "UpperBodyMask",
                    "preset": "UpperBody"
                }
            ]
        },
    )


if __name__ == "__main__":
    main()
