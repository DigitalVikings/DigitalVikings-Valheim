"""
Headless Mixamo FBX / BVH Animation Retargeter for Valheim's 53-Bone Humanoid Rig.

Imports an external `.fbx` or `.bvh` motion clip, maps Mixamo / Unity / BVH bone
names onto `valheim_rig.create_valheim_humanoid_armature()`, transfers rotations,
bakes cleanly to keyframes, and exports BOTH:
  - `<clipName>.fbx` (for Unity AssetBundle `Animator` + `PlayableAnimationDriver`)
  - `<clipName>.valheim_anim.json` (for Zero-Unity `RuntimeBoneAnimationDriver`)
  - `build_manifest.json` entry with Valheim combat AnimationEvents.
"""

import os
import sys
import math
import argparse
import bpy
from mathutils import Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from valheim_rig import (
    clear_scene,
    create_valheim_humanoid_armature,
    export_valheim_fbx,
    export_runtime_anim,
    HUMANOID_BONES_ORDERED,
)
from valheim_presets import write_build_manifest


# Common aliases -> canonical Valheim HUMANOID_BONES_ORDERED names
BONE_ALIASES = {
    "hips": "Hips", "pelvis": "Hips", "root": "Hips",
    "spine": "Spine", "spine01": "Spine",
    "spine1": "Spine1", "spine02": "Spine1", "chest": "Spine1",
    "spine2": "Spine2", "spine03": "Spine2", "upperchest": "Spine2",
    "neck": "Neck", "head": "Head",
    "leftshoulder": "LeftShoulder", "claviclel": "LeftShoulder",
    "leftarm": "LeftArm", "leftupperarm": "LeftArm", "upperarml": "LeftArm",
    "leftforearm": "LeftForeArm", "leftlowerarm": "LeftForeArm", "lowerarml": "LeftForeArm",
    "lefthand": "LeftHand", "handl": "LeftHand",
    "rightshoulder": "RightShoulder", "clavicler": "RightShoulder",
    "rightarm": "RightArm", "rightupperarm": "RightArm", "upperarmr": "RightArm",
    "rightforearm": "RightForeArm", "rightlowerarm": "RightForeArm", "lowerarmr": "RightForeArm",
    "righthand": "RightHand", "handr": "RightHand",
    "leftupleg": "LeftUpLeg", "leftthigh": "LeftUpLeg", "thighl": "LeftUpLeg",
    "leftleg": "LeftLeg", "leftshin": "LeftLeg", "calfl": "LeftLeg",
    "leftfoot": "LeftFoot", "footl": "LeftFoot",
    "lefttoebase": "LeftToeBase", "toel": "LeftToeBase",
    "rightupleg": "RightUpLeg", "rightthigh": "RightUpLeg", "thighr": "RightUpLeg",
    "rightleg": "RightLeg", "rightshin": "RightLeg", "calfr": "RightLeg",
    "rightfoot": "RightFoot", "footr": "RightFoot",
    "righttoebase": "RightToeBase", "toer": "RightToeBase",
}


def _normalize_bone_key(name):
    s = name
    for pref in ("mixamorig:", "mixamorig_", "Bip01 ", "Bip001 ", "DEF-", "ORG-"):
        if s.startswith(pref):
            s = s[len(pref):]
    return "".join(ch for ch in s.lower() if ch.isalnum())


def map_source_to_valheim(src_arm):
    """Build {valheim_bone_name: src_bone_name} map."""
    canonical = {_normalize_bone_key(b): b for b in HUMANOID_BONES_ORDERED}
    mapping = {}
    for sb in src_arm.data.bones:
        k = _normalize_bone_key(sb.name)
        target = BONE_ALIASES.get(k) or canonical.get(k)
        if target and target not in mapping:
            mapping[target] = sb.name
    return mapping


def parse_events(spec):
    if not spec:
        return []
    events = []
    for item in spec.split(","):
        item = item.strip()
        if ":" not in item:
            continue
        fn, t_str = item.split(":", 1)
        events.append({
            "functionName": fn.strip(),
            "time": float(t_str.strip()),
            "normalizedTime": True,
        })
    return events


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Retarget FBX/BVH animation onto Valheim Humanoid rig.")
    p.add_argument("--input", required=True, help="Source .fbx or .bvh clip")
    p.add_argument("--out", required=True, help="Output directory")
    p.add_argument("--clip-name", required=True, help="Output clip name (e.g. Anim_OverheadCleave)")
    p.add_argument("--mod", default="CustomMod", help="Mod/bundle name")
    p.add_argument("--fps", type=int, default=30)
    p.add_argument("--loop", action="store_true")
    p.add_argument("--upper-body", action="store_true", help="Mark clip as UpperBody AvatarMask compatible")
    p.add_argument("--events", default="TrailOn:0.20,Hit:0.45,TrailOff:0.70", help="Comma-separated fn:normTime events")
    return p.parse_args(argv)


def retarget_clip(src_path, out_dir, clip_name, mod_name, fps=30, loop=False, upper_body=False, events=None):
    clear_scene()
    ext = os.path.splitext(src_path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=src_path, automatic_bone_orientation=True)
    elif ext == ".bvh":
        bpy.ops.import_anim.bvh(filepath=src_path)
    else:
        raise ValueError(f"Unsupported animation file: {ext}")

    src_arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    if not src_arms:
        raise RuntimeError(f"No Armature found inside {src_path}")
    src_arm = src_arms[0]

    # Determine animation frame range from source action
    scene = bpy.context.scene
    scene.render.fps = fps
    if src_arm.animation_data and src_arm.animation_data.action:
        f0, f1 = src_arm.animation_data.action.frame_range
        start_f = int(round(f0))
        end_f = max(start_f + 1, int(round(f1)))
    else:
        start_f, end_f = 1, 30
    scene.frame_start = start_f
    scene.frame_end = end_f

    valheim_arm = create_valheim_humanoid_armature("Armature", include_attach_sockets=True)
    bone_map = map_source_to_valheim(src_arm)
    if not bone_map:
        raise RuntimeError("Could not map any bones from source armature to Valheim skeleton.")
    print(f"[valheim_retarget] Mapped {len(bone_map)} bones from '{src_arm.name}' ({start_f}..{end_f})")

    # Transfer world-space pose delta from source rest bone directions onto Valheim pose bones
    bpy.context.view_layer.objects.active = valheim_arm
    bpy.ops.object.mode_set(mode="POSE")

    src_rest_dirs = {}
    for tb_name, sb_name in bone_map.items():
        sb = src_arm.data.bones[sb_name]
        v = (src_arm.matrix_world.to_3x3() @ (sb.tail_local - sb.head_local))
        if v.length > 1e-5:
            src_rest_dirs[tb_name] = v.normalized()

    val_rest_dirs = {}
    for tb_name in bone_map:
        vb = valheim_arm.data.bones.get(tb_name)
        if vb is not None:
            v = (valheim_arm.matrix_world.to_3x3() @ (vb.tail_local - vb.head_local))
            if v.length > 1e-5:
                val_rest_dirs[tb_name] = v.normalized()

    for f in range(start_f, end_f + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        # Apply top-down in Valheim bone order so parent poses update children accurately
        for tb_name in HUMANOID_BONES_ORDERED:
            sb_name = bone_map.get(tb_name)
            if not sb_name or tb_name not in val_rest_dirs or tb_name not in src_rest_dirs:
                continue
            spb = src_arm.pose.bones.get(sb_name)
            tpb = valheim_arm.pose.bones.get(tb_name)
            if spb is None or tpb is None:
                continue

            src_dir = (src_arm.matrix_world.to_3x3() @ (spb.tail - spb.head)).normalized()
            q_delta = src_rest_dirs[tb_name].rotation_difference(src_dir)
            desired_dir = (q_delta @ val_rest_dirs[tb_name]).normalized()

            cur_dir = (valheim_arm.matrix_world.to_3x3() @ (tpb.tail - tpb.head)).normalized()
            q_step = cur_dir.rotation_difference(desired_dir)

            tpb.rotation_mode = "QUATERNION"
            # Convert world rotation step into local bone quaternion
            bone_mat_w = (valheim_arm.matrix_world.to_3x3() @ tpb.matrix.to_3x3()).normalized()
            q_local_step = (bone_mat_w.inverted() @ q_step.to_matrix() @ bone_mat_w).to_quaternion()
            tpb.rotation_quaternion = (tpb.rotation_quaternion @ q_local_step).normalized()
            tpb.keyframe_insert(data_path="rotation_quaternion", frame=f)
            bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode="OBJECT")

    # Remove source objects before exporting clean Valheim clip
    for o in list(bpy.context.scene.objects):
        if o != valheim_arm and o.parent != valheim_arm:
            bpy.data.objects.remove(o, do_unlink=True)

    fbx_path = os.path.join(out_dir, f"{clip_name}.fbx")
    json_path = os.path.join(out_dir, f"{clip_name}.valheim_anim.json")
    export_valheim_fbx(fbx_path, objects=[valheim_arm], include_armature=True, bake_anim=True, fps=fps)
    export_runtime_anim(
        valheim_arm,
        json_path,
        clip_name=clip_name,
        fps=fps,
        loop=loop,
        upper_body_only=upper_body,
        events=events or [],
    )
    write_build_manifest(
        out_dir,
        bundle_name=mod_name.lower(),
        entries={
            "animations": [
                {
                    "clipName": clip_name,
                    "fbxFile": f"{clip_name}.fbx",
                    "rigType": "Humanoid",
                    "loop": bool(loop),
                    "events": events or [],
                }
            ]
        },
    )


if __name__ == "__main__":
    args = parse_args()
    retarget_clip(
        args.input,
        args.out,
        args.clip_name,
        args.mod,
        fps=args.fps,
        loop=args.loop,
        upper_body=args.upper_body,
        events=parse_events(args.events),
    )
