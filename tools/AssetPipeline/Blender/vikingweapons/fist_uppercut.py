"""
Headless Blender Valheim Humanoid Combat Animation: Fist / Claw Uppercut (`fist_uppercut`).

Builds the 53-bone Valheim Player Humanoid skeleton (`valheim_rig.create_valheim_humanoid_armature`),
keys a weighty, snappy 25-frame (0.80s @ 30fps) non-looping right-hand uppercut with hip drop,
shoulder coil, explosive upward torso/arm drive, left-hand chin guard, clenched fists, and
controlled recovery to neutral combat stance.

Outputs:
  - `Anim_FistUppercut.fbx` (Unity Humanoid FBX)
  - `fist_uppercut.valheim_anim.json` (Zero-Unity runtime fallback)
  - `build_manifest.json` (`bundleName: "vikingweapons_anims"`, `clipName: "fist_uppercut"`,
    `rigType: "Humanoid"`, `loop: false`, with `TrailOn`, `Hit`, `TrailOff` events)
  - `fist_uppercut_preview.png` (2x3 3/4-view keyframe contact sheet)
  - `fist_uppercut_side_preview.png` (2x3 side-profile keyframe contact sheet)

Usage:
  blender --background --python-exit-code 1 --python AssetPipeline/Blender/vikingweapons/fist_uppercut.py -- --mod VikingWeapons
"""

import os
import sys
import math
import argparse
import tempfile
import numpy as np
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_LIB = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
if BLENDER_LIB not in sys.path:
    sys.path.insert(0, BLENDER_LIB)

from valheim_rig import (
    clear_scene,
    create_valheim_humanoid_armature,
    create_reference_humanoid_body,
    set_bone_euler,
    set_bone_location,
    export_valheim_fbx,
    export_runtime_anim,
)
from valheim_presets import write_build_manifest


FPS = 30
FRAME_START = 1
FRAME_END = 25  # 24 intervals / 30 fps = 0.80s

ANIM_EVENTS = [
    {
        "functionName": "TrailOn",
        "time": 0.30,
        "normalizedTime": True,
        "floatParameter": 0.0,
        "stringParameter": "",
    },
    {
        "functionName": "Hit",
        "time": 0.46,
        "normalizedTime": True,
        "floatParameter": 0.0,
        "stringParameter": "",
    },
    {
        "functionName": "TrailOff",
        "time": 0.68,
        "normalizedTime": True,
        "floatParameter": 0.0,
        "stringParameter": "",
    },
]


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--mod", default="VikingWeapons")
    parser.add_argument("--out", default=None)
    parser.add_argument("--skip-preview", action="store_true")
    return parser.parse_args(argv)


def _curl_fist(arm_obj, frame, side, curl_factor=1.0):
    """Curl all 5 fingers on `side` ('Left' or 'Right') into a tight fighting fist."""
    # For Right hand: local +Z is Up, +Y is Out (-X_w), +X is Back (+Y_w).
    # Curling fingers inward toward palm (forward/-Y_w = -X_local) is positive Z rotation on Right,
    # and negative Z rotation on Left.
    sz = 1.0 if side == "Right" else -1.0
    c = float(curl_factor)

    for fname in ("Index", "Middle", "Ring", "Pinky"):
        set_bone_euler(arm_obj, frame, f"{side}Hand{fname}1", 0.0, 0.0, sz * 68.0 * c)
        set_bone_euler(arm_obj, frame, f"{side}Hand{fname}2", 0.0, 0.0, sz * 78.0 * c)
        set_bone_euler(arm_obj, frame, f"{side}Hand{fname}3", 0.0, 0.0, sz * 58.0 * c)

    # Thumb wraps across the front of the curled fingers
    set_bone_euler(arm_obj, frame, f"{side}HandThumb1", -18.0 * c, sz * 25.0 * c, sz * 42.0 * c)
    set_bone_euler(arm_obj, frame, f"{side}HandThumb2", 0.0, 0.0, sz * 48.0 * c)
    set_bone_euler(arm_obj, frame, f"{side}HandThumb3", 0.0, 0.0, sz * 35.0 * c)


def _key_pose(arm_obj, frame, hips_loc, rotations, fist_curl=1.0):
    """Apply hips location + bone euler rotations + clenched fists at `frame`."""
    set_bone_location(arm_obj, frame, "Hips", *hips_loc)
    for bname, (rx, ry, rz) in rotations.items():
        set_bone_euler(arm_obj, frame, bname, rx, ry, rz)
    _curl_fist(arm_obj, frame, "Right", fist_curl)
    _curl_fist(arm_obj, frame, "Left", fist_curl)


def key_fist_uppercut(arm_obj):
    """
    Key a 25-frame (0.80s @ 30fps) weighty right-hand Fist / Claw Uppercut.

    Bone local axes (verified on create_valheim_humanoid_armature):
      - Hips/Spine/Head: +X = Left, +Y = Up, +Z = Forward (-Y_world)
          rx > 0 leans forward; ry > 0 twists torso LEFT; rz > 0 tilts right shoulder DOWN
          Hips loc: (x=Left, y=Up, z=Forward)
      - RightShoulder/Arm/ForeArm/Hand: +X = Back, +Y = Right (-X_w), +Z = Up
          rx > 0 raises arm UP (rx < 0 lowers arm DOWN to side)
          ry > 0 external rotation (palm forward/up); ry < 0 internal rotation
          rz > 0 swings arm/elbow FORWARD; rz < 0 swings BACKWARD
      - LeftShoulder/Arm/ForeArm/Hand: +X = Forward, +Y = Left (+X_w), +Z = Up
          rx > 0 raises arm UP (rx < 0 lowers arm DOWN to side)
          ry > 0 internal rotation; ry < 0 external rotation
          rz < 0 swings arm/elbow FORWARD; rz > 0 swings BACKWARD
      - UpLeg/Leg: +X = Left, +Y = Down, +Z = Back
          rx < 0 lifts thigh forward; rx > 0 swings leg/shin backward (bends knee)
    """
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.frame_start = FRAME_START
    scene.frame_end = FRAME_END

    # 1) Neutral Brawler Combat Stance (Frames 1 & 25)
    # Athletic crouch, left foot slightly forward, both fists guarding chest/chin.
    neutral_loc = (0.0, -0.04, 0.0)
    neutral_rot = {
        "Hips": (4.0, -10.0, 0.0),
        "Spine": (4.0, -4.0, 0.0),
        "Spine1": (3.0, -2.0, 0.0),
        "Spine2": (3.0, 4.0, 0.0),
        "Neck": (-4.0, 6.0, 0.0),
        "Head": (-4.0, 6.0, 0.0),
        # Right arm: relaxed guard near chest/ribs
        "RightShoulder": (0.0, 0.0, 8.0),
        "RightArm": (-58.0, 12.0, 34.0),
        "RightForeArm": (10.0, 18.0, 96.0),
        "RightHand": (0.0, 0.0, 6.0),
        # Left arm: high guard near chin/cheek
        "LeftShoulder": (0.0, 0.0, -10.0),
        "LeftArm": (-52.0, -16.0, -44.0),
        "LeftForeArm": (14.0, -22.0, -108.0),
        "LeftHand": (0.0, 0.0, -6.0),
        # Athletic stance legs (left slightly forward, right anchored back)
        "LeftUpLeg": (-18.0, 4.0, -4.0),
        "LeftLeg": (24.0, 0.0, 0.0),
        "LeftFoot": (-6.0, 0.0, 0.0),
        "RightUpLeg": (8.0, -6.0, 4.0),
        "RightLeg": (18.0, 0.0, 0.0),
        "RightFoot": (-14.0, 0.0, 0.0),
    }

    # 2) Early Anticipation (Frame 4, t=0.10s) - beginning to drop & coil right
    antic_loc = (-0.02, -0.08, -0.02)
    antic_rot = {
        "Hips": (7.0, -18.0, 4.0),
        "Spine": (6.0, -8.0, 4.0),
        "Spine1": (5.0, -6.0, 4.0),
        "Spine2": (4.0, -6.0, 4.0),
        "Neck": (-5.0, 18.0, -5.0),
        "Head": (-5.0, 16.0, -5.0),
        "RightShoulder": (-8.0, 0.0, -4.0),
        "RightArm": (-68.0, 22.0, 12.0),
        "RightForeArm": (6.0, 34.0, 88.0),
        "RightHand": (-6.0, 10.0, 4.0),
        # Left hand tightens guard near chin
        "LeftShoulder": (4.0, 0.0, -14.0),
        "LeftArm": (-46.0, -20.0, -52.0),
        "LeftForeArm": (18.0, -24.0, -114.0),
        "LeftHand": (0.0, 0.0, -8.0),
        "LeftUpLeg": (-26.0, 6.0, -5.0),
        "LeftLeg": (36.0, 0.0, 0.0),
        "LeftFoot": (-10.0, 0.0, 0.0),
        "RightUpLeg": (2.0, -8.0, 6.0),
        "RightLeg": (32.0, 0.0, 0.0),
        "RightFoot": (-20.0, 0.0, 0.0),
    }

    # 3) Peak Windup / Deep Coil (Frame 8, t=0.233s, ~29% - TrailOn @ 30%)
    # Hips dropped, right shoulder coiled back & down, fist loaded low by right hip,
    # left hand tucked tightly guarding chin.
    windup_loc = (-0.04, -0.13, -0.04)
    windup_rot = {
        "Hips": (10.0, -26.0, 8.0),
        "Spine": (8.0, -10.0, 6.0),
        "Spine1": (6.0, -10.0, 6.0),
        "Spine2": (6.0, -12.0, 6.0),
        "Neck": (-8.0, 26.0, -8.0),
        "Head": (-8.0, 28.0, -8.0),
        # Right shoulder drops & retracts; fist drops to hip/waist level, palm facing up
        "RightShoulder": (-14.0, 0.0, -14.0),
        "RightArm": (-76.0, 35.0, -12.0),
        "RightForeArm": (4.0, 52.0, 92.0),
        "RightHand": (-10.0, 14.0, 8.0),
        # Left hand holds crisp high guard near chin
        "LeftShoulder": (10.0, 0.0, -18.0),
        "LeftArm": (-34.0, -24.0, -64.0),
        "LeftForeArm": (22.0, -24.0, -118.0),
        "LeftHand": (0.0, 0.0, -8.0),
        # Loaded legs ready to explode upward
        "LeftUpLeg": (-32.0, 8.0, -6.0),
        "LeftLeg": (46.0, 0.0, 0.0),
        "LeftFoot": (-14.0, 0.0, 0.0),
        "RightUpLeg": (-4.0, -10.0, 8.0),
        "RightLeg": (46.0, 0.0, 0.0),
        "RightFoot": (-26.0, 0.0, 0.0),
    }

    # 4) Explosive Mid-Drive (Frame 10, t=0.300s, 37.5%)
    # Hips surge forward & up, torso snaps left, right fist scoops upward through ribcage line.
    drive_loc = (0.01, -0.03, 0.06)
    drive_rot = {
        "Hips": (2.0, 6.0, -4.0),
        "Spine": (1.0, 6.0, -3.0),
        "Spine1": (0.0, 6.0, -3.0),
        "Spine2": (-2.0, 8.0, -4.0),
        "Neck": (0.0, -12.0, 4.0),
        "Head": (0.0, -12.0, 4.0),
        # Right arm driving forward & upward along tight centerline arc
        "RightShoulder": (4.0, 0.0, 16.0),
        "RightArm": (-34.0, 44.0, 48.0),
        "RightForeArm": (8.0, 48.0, 102.0),
        "RightHand": (-6.0, 8.0, 10.0),
        # Left arm pulls slightly back/down for rotational counterbalance while guarding jaw
        "LeftShoulder": (-4.0, 0.0, 4.0),
        "LeftArm": (-56.0, -12.0, -24.0),
        "LeftForeArm": (14.0, -18.0, -104.0),
        "LeftHand": (0.0, 0.0, -6.0),
        # Legs driving upward, stepping into the punch
        "LeftUpLeg": (-22.0, -4.0, -3.0),
        "LeftLeg": (26.0, 0.0, 0.0),
        "LeftFoot": (-6.0, 0.0, 0.0),
        "RightUpLeg": (14.0, 8.0, 3.0),
        "RightLeg": (18.0, 0.0, 0.0),
        "RightFoot": (-18.0, 0.0, 0.0),
    }

    # 5) Impact Apex (Frame 12, t=0.367s, ~46% - Hit @ 46%)
    # Full explosive uppercut extension! Right fist rockets FORWARD & UPWARD past chin/brow height,
    # hips & chest twisted strongly left, right shoulder driven high, front foot firmly planted.
    hit_loc = (0.04, -0.01, 0.12)
    hit_rot = {
        "Hips": (-3.0, 22.0, -8.0),
        "Spine": (-3.0, 10.0, -5.0),
        "Spine1": (-3.0, 10.0, -5.0),
        "Spine2": (-3.0, 12.0, -6.0),
        "Neck": (4.0, -24.0, 8.0),
        "Head": (5.0, -26.0, 8.0),
        # Right arm: shoulder elevated, upper arm driven forward & up, forearm punches UP+FORWARD in front of face
        "RightShoulder": (14.0, 0.0, 28.0),
        "RightArm": (6.0, 48.0, 78.0),
        "RightForeArm": (6.0, 24.0, 62.0),
        "RightHand": (-6.0, 4.0, 8.0),
        # Left arm stays tight guarding chest/jaw while counterbalancing right-side torque
        "LeftShoulder": (-2.0, 0.0, 4.0),
        "LeftArm": (-48.0, -14.0, -24.0),
        "LeftForeArm": (16.0, -20.0, -110.0),
        "LeftHand": (0.0, 0.0, -6.0),
        # Grounded athletic leg drive: front foot planted, back leg driving forward
        "LeftUpLeg": (-12.0, -10.0, -2.0),
        "LeftLeg": (12.0, 0.0, 0.0),
        "LeftFoot": (0.0, 0.0, 0.0),
        "RightUpLeg": (22.0, 16.0, 2.0),
        "RightLeg": (12.0, 0.0, 0.0),
        "RightFoot": (-20.0, 0.0, 0.0),
    }

    # 6) Follow-Through Apex / Deceleration (Frame 15, t=0.467s, 58%)
    # Slight controlled upward overshoot at the top so impact feels weighty, not robotic.
    follow_loc = (0.04, -0.01, 0.13)
    follow_rot = {
        "Hips": (-4.0, 25.0, -7.0),
        "Spine": (-3.0, 11.0, -5.0),
        "Spine1": (-3.0, 11.0, -4.0),
        "Spine2": (-3.0, 12.0, -5.0),
        "Neck": (4.0, -26.0, 7.0),
        "Head": (5.0, -28.0, 7.0),
        "RightShoulder": (16.0, 0.0, 26.0),
        "RightArm": (14.0, 44.0, 76.0),
        "RightForeArm": (6.0, 20.0, 56.0),
        "RightHand": (-5.0, 4.0, 6.0),
        "LeftShoulder": (-2.0, 0.0, 2.0),
        "LeftArm": (-46.0, -14.0, -28.0),
        "LeftForeArm": (16.0, -20.0, -110.0),
        "LeftHand": (0.0, 0.0, -6.0),
        "LeftUpLeg": (-14.0, -10.0, -2.0),
        "LeftLeg": (14.0, 0.0, 0.0),
        "LeftFoot": (0.0, 0.0, 0.0),
        "RightUpLeg": (22.0, 16.0, 2.0),
        "RightLeg": (14.0, 0.0, 0.0),
        "RightFoot": (-20.0, 0.0, 0.0),
    }

    # 7) Recovery Pull-Back (Frame 18, t=0.567s, ~71% - just past TrailOff @ 68%)
    # Pulling right fist smoothly back toward guard, torso unwinding to center.
    recover_loc = (0.02, -0.02, 0.06)
    recover_rot = {
        "Hips": (0.0, 6.0, -2.0),
        "Spine": (1.0, 3.0, -1.0),
        "Spine1": (1.0, 2.0, -1.0),
        "Spine2": (0.0, 4.0, -1.0),
        "Neck": (-1.0, -6.0, 2.0),
        "Head": (-1.0, -6.0, 2.0),
        "RightShoulder": (6.0, 0.0, 14.0),
        "RightArm": (-28.0, 28.0, 46.0),
        "RightForeArm": (10.0, 24.0, 96.0),
        "RightHand": (-2.0, 2.0, 8.0),
        "LeftShoulder": (-2.0, 0.0, -4.0),
        "LeftArm": (-54.0, -14.0, -34.0),
        "LeftForeArm": (12.0, -20.0, -106.0),
        "LeftHand": (0.0, 0.0, -6.0),
        "LeftUpLeg": (-18.0, -2.0, -3.0),
        "LeftLeg": (22.0, 0.0, 0.0),
        "LeftFoot": (-5.0, 0.0, 0.0),
        "RightUpLeg": (14.0, 4.0, 3.0),
        "RightLeg": (16.0, 0.0, 0.0),
        "RightFoot": (-16.0, 0.0, 0.0),
    }

    _key_pose(arm_obj, 1, neutral_loc, neutral_rot, fist_curl=0.95)
    _key_pose(arm_obj, 4, antic_loc, antic_rot, fist_curl=1.0)
    _key_pose(arm_obj, 8, windup_loc, windup_rot, fist_curl=1.0)
    _key_pose(arm_obj, 10, drive_loc, drive_rot, fist_curl=1.0)
    _key_pose(arm_obj, 12, hit_loc, hit_rot, fist_curl=1.0)
    _key_pose(arm_obj, 15, follow_loc, follow_rot, fist_curl=1.0)
    _key_pose(arm_obj, 18, recover_loc, recover_rot, fist_curl=0.98)
    _key_pose(arm_obj, 25, neutral_loc, neutral_rot, fist_curl=0.95)

    # Smooth Bezier interpolation with auto-clamped handles (no overshoot wobble)
    if arm_obj.animation_data and arm_obj.animation_data.action:
        action = arm_obj.animation_data.action
        action.name = "fist_uppercut"
        fcurves = []
        if hasattr(action, "fcurves"):
            fcurves = list(action.fcurves)
        elif hasattr(action, "layers"):
            # Blender 5.x layered Action API
            for layer in action.layers:
                for strip in layer.strips:
                    for bag in strip.channelbags:
                        fcurves.extend(bag.fcurves)
        for fc in fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "BEZIER"
                kp.handle_left_type = "AUTO_CLAMPED"
                kp.handle_right_type = "AUTO_CLAMPED"

    bpy.ops.object.mode_set(mode="OBJECT")


def _build_visual_mannequin(arm_obj):
    """
    Create a clean, readable articulated Viking mannequin attached to `arm_obj` bones
    exclusively for keyframe contact-sheet verification (removed before FBX export).
    Right fist is colored bright amber-orange so the uppercut arc reads unmistakably.
    """
    created = []

    def make_mat(name, rgba):
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = rgba
            bsdf.inputs["Roughness"].default_value = 0.55
        return mat

    mat_body = make_mat("MannequinBody", (0.34, 0.42, 0.52, 1.0))
    mat_armor = make_mat("MannequinTorso", (0.24, 0.29, 0.36, 1.0))
    mat_rfist = make_mat("MannequinRightFist", (0.95, 0.42, 0.12, 1.0))
    mat_lfist = make_mat("MannequinLeftFist", (0.28, 0.72, 0.88, 1.0))
    mat_head = make_mat("MannequinHead", (0.76, 0.64, 0.54, 1.0))

    # Attach capsules/boxes directly to individual bones via BONE parenting for zero skinning blur
    bone_parts = [
        ("Hips", (0.14, 0.08, 0.10), mat_armor),
        ("Spine", (0.14, 0.08, 0.10), mat_armor),
        ("Spine1", (0.16, 0.09, 0.11), mat_armor),
        ("Spine2", (0.19, 0.10, 0.11), mat_armor),
        ("Head", (0.10, 0.12, 0.11), mat_head),
        ("RightArm", (0.055, 0.14, 0.055), mat_body),
        ("RightForeArm", (0.048, 0.13, 0.048), mat_body),
        ("RightHand", (0.068, 0.075, 0.068), mat_rfist),
        ("LeftArm", (0.055, 0.14, 0.055), mat_body),
        ("LeftForeArm", (0.048, 0.13, 0.048), mat_body),
        ("LeftHand", (0.065, 0.072, 0.065), mat_lfist),
        ("RightUpLeg", (0.075, 0.21, 0.075), mat_body),
        ("RightLeg", (0.060, 0.21, 0.060), mat_body),
        ("RightFoot", (0.055, 0.085, 0.045), mat_armor),
        ("LeftUpLeg", (0.075, 0.21, 0.075), mat_body),
        ("LeftLeg", (0.060, 0.21, 0.060), mat_body),
        ("LeftFoot", (0.055, 0.085, 0.045), mat_armor),
    ]

    for bname, scale, mat in bone_parts:
        bone = arm_obj.data.bones[bname]
        mid = (bone.head_local + bone.tail_local) * 0.5
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=(0.0, 0.0, 0.0))
        obj = bpy.context.active_object
        obj.name = f"_Preview_{bname}"
        obj.scale = scale
        bpy.ops.object.transform_apply(scale=True)
        obj.data.materials.append(mat)

        # Parent to bone so it inherits exact pose transform
        obj.parent = arm_obj
        obj.parent_type = "BONE"
        obj.parent_bone = bname
        # In Blender BONE parenting, child origin is at bone TAIL; shift back by -0.5 * bone.length along local +Y
        obj.matrix_parent_inverse.identity()
        obj.location = Vector((0.0, -0.5 * bone.length, 0.0))
        created.append(obj)

    # Add a small nose/visor pointer on Head facing forward (+Z in Head local space = -Y world)
    bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.035, depth=0.08, location=(0.0, 0.0, 0.0))
    visor = bpy.context.active_object
    visor.name = "_Preview_Visor"
    visor.data.materials.append(mat_lfist)
    visor.parent = arm_obj
    visor.parent_type = "BONE"
    visor.parent_bone = "Head"
    visor.matrix_parent_inverse.identity()
    visor.location = Vector((0.0, -0.09, 0.11))
    visor.rotation_euler = (math.radians(90.0), 0.0, 0.0)
    created.append(visor)

    # Add a subtle ground reference disc
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=0.65, depth=0.02, location=(0.0, 0.0, -0.01))
    floor = bpy.context.active_object
    floor.name = "_Preview_Floor"
    floor.data.materials.append(make_mat("MannequinFloor", (0.14, 0.16, 0.20, 1.0)))
    created.append(floor)

    return created


def render_keyframe_contact_sheet(arm_obj, out_png, cam_dir, frames, tile_size=360):
    """Render a 2x3 contact sheet across 6 keyframes using BLENDER_EEVEE."""
    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 16
    if scene.world is None:
        scene.world = bpy.data.worlds.new("AnimPreviewWorld")
    if hasattr(scene.world, "use_nodes") and not scene.world.use_nodes:
        scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background") if scene.world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = (0.05, 0.065, 0.09, 1.0)
        bg.inputs["Strength"].default_value = 0.8

    target = Vector((0.0, -0.05, 0.96))
    lights = []
    for lname, off, energy, col in (
        ("KeyLight", (-2.2, -2.5, 2.6), 320.0, (1.0, 0.95, 0.88)),
        ("FillLight", (2.4, -1.8, 1.4), 140.0, (0.65, 0.82, 1.0)),
        ("RimLight", (0.2, 2.6, 2.2), 260.0, (0.55, 0.85, 1.0)),
    ):
        ld = bpy.data.lights.new(lname, type="AREA")
        ld.energy = energy
        ld.color = col
        ld.size = 1.6
        lo = bpy.data.objects.new(lname, ld)
        lo.location = target + Vector(off)
        lo.rotation_euler = (target - lo.location).normalized().to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lo)
        lights.append((lo, ld))

    cam_data = bpy.data.cameras.new("AnimCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 2.25
    cam_obj = bpy.data.objects.new("AnimCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.location = target + Vector(cam_dir).normalized() * 4.5
    cam_obj.rotation_euler = (target - cam_obj.location).normalized().to_track_quat("-Z", "Y").to_euler()
    prev_cam = scene.camera
    scene.camera = cam_obj

    scene.render.resolution_x = tile_size
    scene.render.resolution_y = tile_size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    tiles = []
    with tempfile.TemporaryDirectory() as tmpdir:
        for idx, f in enumerate(frames):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            tile_path = os.path.join(tmpdir, f"frame_{idx}_{f}.png")
            scene.render.filepath = tile_path
            bpy.ops.render.render(write_still=True)

            img = bpy.data.images.load(tile_path)
            tiles.append(np.array(img.pixels[:], dtype=np.float32).reshape((tile_size, tile_size, 4)))
            bpy.data.images.remove(img)

    # Composite 2 rows x 3 columns (top row = frames 0..2, bottom row = frames 3..5)
    # Note: Blender image pixels are bottom-to-top, so top row is y in [tile_size : 2*tile_size]
    cols, rows = 3, 2
    grid = np.zeros((tile_size * rows, tile_size * cols, 4), dtype=np.float32)
    for idx, tile in enumerate(tiles[:6]):
        r = idx // cols  # 0 = top, 1 = bottom
        c = idx % cols
        y0 = (rows - 1 - r) * tile_size
        x0 = c * tile_size
        grid[y0 : y0 + tile_size, x0 : x0 + tile_size] = tile

    divider = np.array([0.32, 0.42, 0.55, 1.0], dtype=np.float32)
    grid[tile_size - 1 : tile_size + 1, :] = divider
    grid[:, tile_size - 1 : tile_size + 1] = divider
    grid[:, tile_size * 2 - 1 : tile_size * 2 + 1] = divider

    out_img = bpy.data.images.new("AnimContactSheet", width=tile_size * cols, height=tile_size * rows, alpha=True)
    out_img.pixels.foreach_set(grid.ravel())
    out_img.filepath_raw = os.path.abspath(out_png)
    out_img.file_format = "PNG"
    out_img.save()
    bpy.data.images.remove(out_img)

    scene.camera = prev_cam
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)
    for lo, ld in lights:
        bpy.data.objects.remove(lo, do_unlink=True)
        bpy.data.lights.remove(ld, do_unlink=True)

    print(f"[fist_uppercut] Saved 2x3 keyframe contact sheet ({frames}): {out_png}")
    return out_png


def main():
    args = parse_args()
    workspace_root = os.path.abspath(os.path.join(BLENDER_LIB, "..", ".."))
    staging_dir = args.out or os.path.join(workspace_root, "AssetPipeline", "Staging", args.mod)
    os.makedirs(staging_dir, exist_ok=True)

    clear_scene()
    arm = create_valheim_humanoid_armature(include_attach_sockets=False)
    key_fist_uppercut(arm)

    # Render keyframe contact sheets BEFORE exporting (and delete mannequin afterward)
    if not args.skip_preview:
        mannequin_objs = _build_visual_mannequin(arm)
        key_frames = [1, 8, 10, 12, 15, 25]
        # 3/4 Front-Right view (character faces -Y, Right is -X)
        render_keyframe_contact_sheet(
            arm,
            os.path.join(staging_dir, "fist_uppercut_preview.png"),
            cam_dir=(-0.72, -0.82, 0.22),
            frames=key_frames,
            tile_size=360,
        )
        # Right Side-Profile view (shows forward step-in, hip drop, and vertical uppercut arc)
        render_keyframe_contact_sheet(
            arm,
            os.path.join(staging_dir, "fist_uppercut_side_preview.png"),
            cam_dir=(-1.0, -0.05, 0.08),
            frames=key_frames,
            tile_size=360,
        )
        for obj in mannequin_objs:
            bpy.data.objects.remove(obj, do_unlink=True)

    # Export Unity-ready Humanoid FBX
    fbx_path = os.path.join(staging_dir, "Anim_FistUppercut.fbx")
    export_valheim_fbx(fbx_path, objects=[arm], include_armature=True, bake_anim=True, fps=FPS)

    # Export zero-Unity runtime animation JSON (both to staging and directly to <ModName>/assets/)
    runtime_events = [
        {"functionName": e["functionName"], "time": e["time"]}
        for e in ANIM_EVENTS
    ]
    staging_json = os.path.join(staging_dir, "fist_uppercut.valheim_anim.json")
    export_runtime_anim(
        arm,
        staging_json,
        clip_name="fist_uppercut",
        fps=FPS,
        loop=False,
        upper_body_only=False,
        events=runtime_events,
    )

    mod_assets_dir = os.path.join(workspace_root, args.mod, "assets")
    os.makedirs(mod_assets_dir, exist_ok=True)
    mod_json = os.path.join(mod_assets_dir, "fist_uppercut.valheim_anim.json")
    export_runtime_anim(
        arm,
        mod_json,
        clip_name="fist_uppercut",
        fps=FPS,
        loop=False,
        upper_body_only=False,
        events=runtime_events,
    )

    # Write build_manifest.json for Unity 6000.0.75f1 AssetBundle compilation
    write_build_manifest(
        staging_dir,
        bundle_name="vikingweapons_anims",
        entries={
            "animations": [
                {
                    "clipName": "fist_uppercut",
                    "fbxFile": "Anim_FistUppercut.fbx",
                    "rigType": "Humanoid",
                    "loop": False,
                    "events": ANIM_EVENTS,
                }
            ]
        },
    )


if __name__ == "__main__":
    main()
