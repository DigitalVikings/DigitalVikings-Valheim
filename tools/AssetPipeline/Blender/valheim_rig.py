"""
Valheim Humanoid Rig & Unity FBX Exporter for Headless Blender (`bpy`).

Constructs the exact 53-bone Valheim Player Humanoid skeleton (`Hips`..`RightToeBase`)
plus equipment attachment sockets (`RightHand_Attach`, `LeftHand_Attach`, etc.),
and exports clean Unity-ready FBX files.

Coordinate conventions in Blender (Z-up, -Y forward):
  - Character faces -Y (Unity +Z forward after FBX export with axis_forward='-Z', axis_up='Y').
  - +X in Blender maps to -X or +X depending on Unity import; keep right/left symmetric
    relative to character facing -Y (so Left = +X in Blender, Right = -X in Blender).
  - 1 Blender unit = 1 meter (Valheim human height ~ 1.80 m).
"""

import os
import math
import bpy
from mathutils import Vector

# Exact 53-bone skinned hierarchy matching Player.prefab (Visual/body SkinnedMeshRenderer)
HUMANOID_BONES_ORDERED = [
    "Hips",
    "Spine", "Spine1", "Spine2",
    "Neck", "Head", "Jaw",
    "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
    "LeftHandThumb1", "LeftHandThumb2", "LeftHandThumb3",
    "LeftHandIndex1", "LeftHandIndex2", "LeftHandIndex3",
    "LeftHandMiddle1", "LeftHandMiddle2", "LeftHandMiddle3",
    "LeftHandRing1", "LeftHandRing2", "LeftHandRing3",
    "LeftHandPinky1", "LeftHandPinky2", "LeftHandPinky3",
    "RightShoulder", "RightArm", "RightForeArm", "RightHand",
    "RightHandThumb1", "RightHandThumb2", "RightHandThumb3",
    "RightHandIndex1", "RightHandIndex2", "RightHandIndex3",
    "RightHandMiddle1", "RightHandMiddle2", "RightHandMiddle3",
    "RightHandRing1", "RightHandRing2", "RightHandRing3",
    "RightHandPinky1", "RightHandPinky2", "RightHandPinky3",
    "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase",
    "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase",
]


def clear_scene():
    """Reset the current Blender scene to an empty state."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _add_bone(armature_data, name, head, tail, parent=None, connect=False, roll=0.0):
    bone = armature_data.edit_bones.new(name)
    bone.head = Vector(head)
    bone.tail = Vector(tail)
    bone.roll = roll
    if parent is not None:
        bone.parent = parent
        bone.use_connect = connect
    return bone


def create_valheim_humanoid_armature(name="Armature", include_attach_sockets=True):
    """
    Create the 53-bone Valheim Humanoid armature in rest pose (T-pose, ~1.80m tall, facing -Y).
    Returns the created Armature Object.
    """
    arm_data = bpy.data.armatures.new(name)
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    # Spine & Head
    hips = _add_bone(arm_data, "Hips", (0.0, 0.0, 0.96), (0.0, 0.0, 1.08))
    spine = _add_bone(arm_data, "Spine", (0.0, 0.0, 1.08), (0.0, 0.0, 1.22), hips, connect=True)
    spine1 = _add_bone(arm_data, "Spine1", (0.0, 0.0, 1.22), (0.0, 0.0, 1.36), spine, connect=True)
    spine2 = _add_bone(arm_data, "Spine2", (0.0, 0.0, 1.36), (0.0, 0.0, 1.50), spine1, connect=True)
    neck = _add_bone(arm_data, "Neck", (0.0, 0.0, 1.50), (0.0, 0.0, 1.60), spine2, connect=True)
    head = _add_bone(arm_data, "Head", (0.0, 0.0, 1.60), (0.0, 0.0, 1.80), neck, connect=True)
    _add_bone(arm_data, "Jaw", (0.0, -0.04, 1.63), (0.0, -0.10, 1.59), head, connect=False)

    # Arms (Left = +X, Right = -X when facing -Y)
    for side, sx in (("Left", 1.0), ("Right", -1.0)):
        shoulder = _add_bone(
            arm_data, f"{side}Shoulder",
            (sx * 0.05, 0.0, 1.46), (sx * 0.18, 0.0, 1.46),
            spine2, connect=False
        )
        arm = _add_bone(
            arm_data, f"{side}Arm",
            (sx * 0.18, 0.0, 1.46), (sx * 0.45, 0.0, 1.46),
            shoulder, connect=True
        )
        forearm = _add_bone(
            arm_data, f"{side}ForeArm",
            (sx * 0.45, 0.0, 1.46), (sx * 0.70, 0.0, 1.46),
            arm, connect=True
        )
        hand = _add_bone(
            arm_data, f"{side}Hand",
            (sx * 0.70, 0.0, 1.46), (sx * 0.79, 0.0, 1.46),
            forearm, connect=True
        )

        # Fingers (Thumb + 4 fingers, 3 phalanges each)
        finger_specs = [
            ("Thumb", (0.02, -0.03, -0.01), 0.025),
            ("Index", (0.08, -0.025, 0.0), 0.024),
            ("Middle", (0.085, -0.008, 0.0), 0.026),
            ("Ring", (0.082, 0.009, 0.0), 0.024),
            ("Pinky", (0.075, 0.024, 0.0), 0.020),
        ]
        for fname, offset, seg_len in finger_specs:
            base = Vector((sx * (0.70 + offset[0]), offset[1], 1.46 + offset[2]))
            dir_vec = Vector((sx * 0.7, -0.3, -0.1)).normalized() if fname == "Thumb" else Vector((sx, 0.0, 0.0))
            p1 = _add_bone(arm_data, f"{side}Hand{fname}1", base, base + dir_vec * seg_len, hand, connect=False)
            p2 = _add_bone(arm_data, f"{side}Hand{fname}2", p1.tail, p1.tail + dir_vec * (seg_len * 0.85), p1, connect=True)
            _add_bone(arm_data, f"{side}Hand{fname}3", p2.tail, p2.tail + dir_vec * (seg_len * 0.7), p2, connect=True)

    # Legs
    for side, sx in (("Left", 1.0), ("Right", -1.0)):
        up_leg = _add_bone(
            arm_data, f"{side}UpLeg",
            (sx * 0.10, 0.0, 0.94), (sx * 0.10, 0.0, 0.52),
            hips, connect=False
        )
        leg = _add_bone(
            arm_data, f"{side}Leg",
            (sx * 0.10, 0.0, 0.52), (sx * 0.10, 0.0, 0.09),
            up_leg, connect=True
        )
        foot = _add_bone(
            arm_data, f"{side}Foot",
            (sx * 0.10, 0.0, 0.09), (sx * 0.10, -0.12, 0.02),
            leg, connect=True
        )
        _add_bone(
            arm_data, f"{side}ToeBase",
            (sx * 0.10, -0.12, 0.02), (sx * 0.10, -0.20, 0.02),
            foot, connect=True
        )

    bpy.ops.object.mode_set(mode="OBJECT")

    if include_attach_sockets:
        attach_specs = [
            ("LeftHand_Attach", "LeftHand", (0.76, -0.02, 1.45)),
            ("RightHand_Attach", "RightHand", (-0.76, -0.02, 1.45)),
            ("Helmet_attach", "Head", (0.0, 0.0, 1.72)),
            ("BackShield_attach", "Spine2", (0.0, 0.14, 1.42)),
            ("BackOneHanded_attach", "Spine2", (0.08, 0.12, 1.44)),
            ("BackTwohanded_attach", "Spine2", (0.0, 0.13, 1.46)),
            ("BackBow_attach", "Spine2", (-0.06, 0.13, 1.45)),
            ("BackAtgeir_attach", "Spine2", (0.06, 0.13, 1.45)),
            ("BackTool_attach", "Hips", (0.14, 0.08, 0.98)),
        ]
        for sock_name, parent_bone, world_pos in attach_specs:
            empty = bpy.data.objects.new(sock_name, None)
            empty.empty_display_size = 0.05
            empty.location = Vector(world_pos)
            bpy.context.collection.objects.link(empty)
            empty.parent = arm_obj
            empty.parent_type = "BONE"
            empty.parent_bone = parent_bone

    return arm_obj


def set_bone_euler(arm_obj, frame, bone_name, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    """Set XYZ Euler rotation keyframe (degrees) on a pose bone."""
    pb = arm_obj.pose.bones[bone_name]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = (math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg))
    pb.keyframe_insert(data_path="rotation_euler", frame=frame)


def set_bone_location(arm_obj, frame, bone_name, x=0.0, y=0.0, z=0.0):
    """Set local position keyframe on a pose bone (e.g., Hips vertical bob)."""
    pb = arm_obj.pose.bones[bone_name]
    pb.location = Vector((x, y, z))
    pb.keyframe_insert(data_path="location", frame=frame)


def export_valheim_fbx(
    filepath,
    objects=None,
    include_armature=False,
    bake_anim=False,
    fps=30,
    all_actions=False,
):
    """
    Export selected objects (or whole scene if objects is None) to Unity-ready FBX.
    Uses axis_forward='-Z', axis_up='Y' and FBX_SCALE_UNITS so 1m in Blender = 1 unit in Unity.
    """
    os.makedirs(os.path.dirname(os.path.abspath(filepath)), exist_ok=True)
    bpy.context.scene.render.fps = fps

    bpy.ops.object.select_all(action="DESELECT")
    targets = objects if objects is not None else list(bpy.context.scene.objects)
    for obj in targets:
        obj.select_set(True)
    if targets:
        bpy.context.view_layer.objects.active = targets[0]

    object_types = {"MESH", "EMPTY"}
    if include_armature:
        object_types.add("ARMATURE")

    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types=object_types,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=not include_armature,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=bake_anim,
        bake_anim_use_all_bones=bake_anim,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=all_actions,
        bake_anim_simplify_factor=0.1,
        path_mode="COPY",
        embed_textures=True,
    )
    print(f"[valheim_rig] Exported FBX: {filepath}")


def create_reference_humanoid_body(arm_obj, name="ReferenceBody"):
    """
    Create a low-poly Valheim-proportioned humanoid proxy mesh bound with automatic
    bone weights to `arm_obj` (for transferring skin weights onto custom armor/cloaks).
    """
    parts = []
    limb_specs = [
        ((0.0, 0.0, 1.24), (0.17, 0.11, 0.30)),   # Torso
        ((0.0, 0.0, 1.69), (0.10, 0.11, 0.12)),   # Head
        ((0.45, 0.0, 1.46), (0.28, 0.06, 0.06)),  # Left arm
        ((-0.45, 0.0, 1.46), (0.28, 0.06, 0.06)), # Right arm
        ((0.10, 0.0, 0.50), (0.08, 0.08, 0.44)),  # Left leg
        ((-0.10, 0.0, 0.50), (0.08, 0.08, 0.44)), # Right leg
    ]
    for idx, (loc, scale) in enumerate(limb_specs):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=loc)
        part = bpy.context.active_object
        part.scale = scale
        bpy.ops.object.transform_apply(scale=True)
        parts.append(part)

    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    body = parts[0]
    body.name = name

    # Pre-create all 53 vertex groups in exact order and bind with automatic weights
    for bone_name in HUMANOID_BONES_ORDERED:
        if bone_name not in body.vertex_groups:
            body.vertex_groups.new(name=bone_name)

    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    return body


def bind_armor_to_humanoid(armor_obj, arm_obj, reference_body=None):
    """
    Transfer skin weights onto a procedural `attach_skin` armor/cloak mesh and
    ensure all 53 Valheim Humanoid vertex groups exist in exact index order.
    """
    temp_body = None
    if reference_body is None:
        temp_body = create_reference_humanoid_body(arm_obj, "_TempWeightDonor")
        reference_body = temp_body

    # Ensure exact 53-bone group order on target mesh
    armor_obj.vertex_groups.clear()
    for bone_name in HUMANOID_BONES_ORDERED:
        armor_obj.vertex_groups.new(name=bone_name)

    # Transfer nearest-surface vertex weights from reference body
    dt = armor_obj.modifiers.new(name="WeightTransfer", type="DATA_TRANSFER")
    dt.object = reference_body
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    bpy.context.view_layer.objects.active = armor_obj
    bpy.ops.object.modifier_apply(modifier=dt.name)

    # Parent to armature with Armature modifier
    armor_obj.parent = arm_obj
    arm_mod = armor_obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj

    if temp_body is not None:
        bpy.data.objects.remove(temp_body, do_unlink=True)
    return armor_obj


def export_runtime_anim(
    arm_obj,
    out_json,
    clip_name,
    fps=30,
    loop=False,
    upper_body_only=True,
    events=None,
):
    """
    Export a zero-Unity runtime skeletal animation (`.valheim_anim.json`) by sampling
    top-down bone direction vectors in Unity character space (`(-x, z, -y)`).
    Works with `RuntimeBoneAnimationDriver` in Valheim without needing Unity AssetBundles.
    """
    import json

    os.makedirs(os.path.dirname(os.path.abspath(out_json)), exist_ok=True)
    scene = bpy.context.scene
    start_f = scene.frame_start
    end_f = scene.frame_end
    total_frames = max(1, end_f - start_f + 1)
    duration = (total_frames - 1) / float(fps) if total_frames > 1 else (1.0 / float(fps))

    bone_order = [
        "Spine", "Spine1", "Spine2", "Neck", "Head",
        "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand",
        "RightShoulder", "RightArm", "RightForeArm", "RightHand",
    ]
    if not upper_body_only:
        bone_order = [
            "LeftUpLeg", "LeftLeg", "LeftFoot",
            "RightUpLeg", "RightLeg", "RightFoot",
        ] + bone_order

    # Capture rest directions to filter only bones that actually move (plus chain parents)
    rest_dirs = {}
    for bname in bone_order:
        b = arm_obj.data.bones.get(bname)
        if b is not None:
            v = (b.tail_local - b.head_local).normalized()
            rest_dirs[bname] = (-v.x, v.z, -v.y)

    frames = []
    moved_bones = set()
    world_rot = arm_obj.matrix_world.to_3x3()

    for f in range(start_f, end_f + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        frame_dirs = {}
        for bname in bone_order:
            pb = arm_obj.pose.bones.get(bname)
            if pb is None:
                continue
            vb = (world_rot @ (pb.tail - pb.head)).normalized()
            vu = (round(-vb.x, 5), round(vb.z, 5), round(-vb.y, 5))
            frame_dirs[bname] = vu
            if bname in rest_dirs:
                rx, ry, rz = rest_dirs[bname]
                if abs(vu[0] - rx) + abs(vu[1] - ry) + abs(vu[2] - rz) > 0.005:
                    moved_bones.add(bname)
        frames.append(frame_dirs)

    # Emit compact tracks in topological parent-to-child order for animated bones only
    tracks = []
    for bname in bone_order:
        if bname not in moved_bones:
            continue
        flat_dirs = []
        for fdict in frames:
            vx, vy, vz = fdict[bname]
            flat_dirs.extend([vx, vy, vz])
        tracks.append({
            "boneName": bname,
            "dirs": flat_dirs,
        })

    payload = {
        "clipName": clip_name,
        "fps": fps,
        "frameCount": total_frames,
        "duration": round(duration, 4),
        "loop": bool(loop),
        "upperBodyOnly": bool(upper_body_only),
        "tracks": tracks,
        "events": events or [],
    }

    with open(out_json, "w", encoding="utf-8") as fh:
        json.dump(payload, fh, indent=2)
    print(f"[valheim_rig] Exported runtime animation JSON ({len(tracks)} animated bones, {total_frames} frames): {out_json}")
    return out_json


def _add_aligned_bone(arm_data, name, head, tail, z_hint, parent=None, connect=False):
    bone = _add_bone(arm_data, name, head, tail, parent=parent, connect=connect)
    bone.align_roll(Vector(z_hint))
    return bone


def _slice_quadruped_landmarks(mesh_obj):
    """
    Analyze aligned quadruped vertices (facing -Y, feet at Z=0, centered X=0)
    and return torso/spine/head/tail/4-paw anatomical coordinates.
    """
    verts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
    xs = [v.x for v in verts]
    ys = [v.y for v in verts]
    zs = [v.z for v in verts]

    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    min_z, max_z = min(zs), max(zs)
    span_x = max(0.25, max_x - min_x)
    span_y = max(0.40, max_y - min_y)
    span_z = max(0.30, max_z - min_z)

    def _band_z_stats(y_lo, y_hi):
        pts = [v for v in verts if y_lo <= v.y <= y_hi]
        if not pts:
            return min_y + 0.5 * span_y, min_z + 0.55 * span_z, min_z + 0.72 * span_z
        zs_band = sorted(v.z for v in pts)
        n = len(zs_band)
        z_med = zs_band[int(0.55 * (n - 1))]
        z_top = zs_band[int(0.90 * (n - 1))]
        y_avg = sum(v.y for v in pts) / n
        return y_avg, z_med, z_top

    # Spine contour from rear pelvis (+Y) toward nose (-Y)
    _, pelvis_z, _ = _band_z_stats(min_y + 0.62 * span_y, min_y + 0.80 * span_y)
    _, mid_z, _ = _band_z_stats(min_y + 0.38 * span_y, min_y + 0.62 * span_y)
    _, chest_z, _ = _band_z_stats(min_y + 0.22 * span_y, min_y + 0.40 * span_y)
    head_y, head_zc, head_zt = _band_z_stats(min_y, min_y + 0.20 * span_y)
    tail_y, tail_zc, _ = _band_z_stats(min_y + 0.82 * span_y, max_y)

    pelvis_z = max(min_z + 0.42 * span_z, min(min_z + 0.78 * span_z, pelvis_z))
    chest_z = max(min_z + 0.44 * span_z, min(min_z + 0.80 * span_z, chest_z))
    mid_z = max(min_z + 0.43 * span_z, (pelvis_z + chest_z) * 0.5 + 0.04 * span_z)
    head_z = max(chest_z + 0.03 * span_z, (head_zc + head_zt) * 0.5)

    # Detect actual front/rear paw centers inside lower 38% of height
    leg_verts = [v for v in verts if v.z <= min_z + 0.38 * span_z]
    y_split = min_y + 0.50 * span_y
    default_paws = {
        "LeftFront": (span_x * 0.22, min_y + 0.30 * span_y, min_z + 0.02 * span_z),
        "RightFront": (-span_x * 0.22, min_y + 0.30 * span_y, min_z + 0.02 * span_z),
        "LeftBack": (span_x * 0.22, min_y + 0.72 * span_y, min_z + 0.02 * span_z),
        "RightBack": (-span_x * 0.22, min_y + 0.72 * span_y, min_z + 0.02 * span_z),
    }

    paws = {}
    for key, (dx, dy, dz) in default_paws.items():
        is_left = key.startswith("Left")
        is_front = key.endswith("Front")
        quad = [
            v for v in leg_verts
            if ((v.x >= 0.0) if is_left else (v.x < 0.0))
            and ((v.y < y_split) if is_front else (v.y >= y_split))
        ]
        if len(quad) >= 8:
            # Lowest 30% of that leg gives crisp paw ground center
            quad_sorted = sorted(quad, key=lambda v: v.z)
            low = quad_sorted[: max(4, len(quad_sorted) // 3)]
            px = sum(v.x for v in low) / len(low)
            py = sum(v.y for v in low) / len(low)
            pz = min(v.z for v in low) + 0.015 * span_z
            paws[key] = Vector((px, py, pz))
        else:
            paws[key] = Vector((dx, dy, dz))

    # Symmetrize X subtly for natural rest stance while keeping detected Y spacing
    front_x = max(0.06 * span_x, (abs(paws["LeftFront"].x) + abs(paws["RightFront"].x)) * 0.5)
    back_x = max(0.06 * span_x, (abs(paws["LeftBack"].x) + abs(paws["RightBack"].x)) * 0.5)
    paws["LeftFront"].x = front_x
    paws["RightFront"].x = -front_x
    paws["LeftBack"].x = back_x
    paws["RightBack"].x = -back_x

    return {
        "min_y": min_y,
        "max_y": max_y,
        "min_z": min_z,
        "max_z": max_z,
        "span_y": span_y,
        "span_z": span_z,
        "pelvis": Vector((0.0, min_y + 0.70 * span_y, pelvis_z)),
        "spine": Vector((0.0, min_y + 0.53 * span_y, mid_z)),
        "chest": Vector((0.0, min_y + 0.33 * span_y, chest_z)),
        "neck": Vector((0.0, min_y + 0.21 * span_y, (chest_z + head_z) * 0.5)),
        "head": Vector((0.0, min_y + 0.13 * span_y, head_z)),
        "snout": Vector((0.0, min_y + 0.02 * span_y, head_z - 0.04 * span_z)),
        "jaw_tip": Vector((0.0, min_y + 0.03 * span_y, head_z - 0.11 * span_z)),
        "tail_base": Vector((0.0, min_y + 0.78 * span_y, pelvis_z + 0.02 * span_z)),
        "tail_mid": Vector((0.0, min_y + 0.90 * span_y, (pelvis_z + tail_zc) * 0.5)),
        "tail_tip": Vector((0.0, max(max_y - 0.02 * span_y, tail_y), tail_zc)),
        "paws": paws,
    }


def _assign_unweighted_vertices(mesh_obj, arm_obj):
    """Guarantee zero unweighted vertices (fixes stray vertices on non-manifold AI fur/spikes)."""
    deform_bones = [b for b in arm_obj.data.bones if b.use_deform]
    if not deform_bones:
        return 0

    for b in deform_bones:
        if b.name not in mesh_obj.vertex_groups:
            mesh_obj.vertex_groups.new(name=b.name)

    arm_mat = arm_obj.matrix_world
    mesh_mat = mesh_obj.matrix_world
    segments = [
        (b.name, arm_mat @ b.head_local, arm_mat @ b.tail_local)
        for b in deform_bones
    ]

    fixed = 0
    for vert in mesh_obj.data.vertices:
        total_w = sum(g.weight for g in vert.groups)
        if total_w > 0.01:
            continue
        wp = mesh_mat @ vert.co
        best_name = segments[0][0]
        best_d2 = float("inf")
        for bname, a, b in segments:
            ab = b - a
            ab2 = max(1e-8, ab.dot(ab))
            t = max(0.0, min(1.0, (wp - a).dot(ab) / ab2))
            closest = a + ab * t
            d2 = (wp - closest).length_squared
            if d2 < best_d2:
                best_d2 = d2
                best_name = bname
        mesh_obj.vertex_groups[best_name].add([vert.index], 1.0, "REPLACE")
        fixed += 1
    return fixed


def create_quadruped_armature(mesh_obj, name="Armature"):
    """
    Construct a geometry-fitted Valheim Generic quadruped armature inside `mesh_obj`
    (`Pelvis`, `Spine`, `Spine1`, `Neck`, `Head`, `Jaw`, `Tail..Tail2`, 4 legs).
    """
    lm = _slice_quadruped_landmarks(mesh_obj)
    arm_data = bpy.data.armatures.new(name)
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    # Root CG + Spine / Neck / Head / Jaw (aligned with Z-up local roll)
    cg = _add_aligned_bone(arm_data, "CG", lm["pelvis"] + Vector((0, 0.04, 0)), lm["pelvis"], (0, 0, 1))
    pelvis = _add_aligned_bone(arm_data, "Pelvis", lm["pelvis"], lm["spine"], (0, 0, 1), parent=cg, connect=False)
    spine = _add_aligned_bone(arm_data, "Spine", lm["spine"], lm["chest"], (0, 0, 1), parent=pelvis, connect=True)
    neck = _add_aligned_bone(arm_data, "Neck", lm["chest"], lm["neck"], (0, 0, 1), parent=spine, connect=True)
    head = _add_aligned_bone(arm_data, "Head", lm["neck"], lm["snout"], (0, 0, 1), parent=neck, connect=True)
    _add_aligned_bone(
        arm_data, "Jaw",
        lm["head"] + Vector((0.0, -0.02 * lm["span_y"], -0.05 * lm["span_z"])),
        lm["jaw_tip"],
        (0, 0, 1), parent=head, connect=False,
    )

    # Tail chain
    tail = _add_aligned_bone(arm_data, "Tail", lm["tail_base"], lm["tail_mid"], (0, 0, 1), parent=pelvis, connect=False)
    _add_aligned_bone(arm_data, "Tail1", lm["tail_mid"], lm["tail_tip"], (0, 0, 1), parent=tail, connect=True)

    # Front & Back limbs (aligned with local +Z facing -Y forward for clean sagittal swing)
    for side, sx in (("Left", 1.0), ("Right", -1.0)):
        fp = lm["paws"][f"{side}Front"]
        sh_root = Vector((sx * max(0.05, abs(fp.x) * 0.55), fp.y + 0.03 * lm["span_y"], lm["chest"].z))
        shoulder = _add_aligned_bone(arm_data, f"{side}Shoulder", sh_root, Vector((fp.x, fp.y, lm["chest"].z * 0.78)), (0, -1, 0), parent=spine, connect=False)
        upper_f = _add_aligned_bone(arm_data, f"{side}FrontUpper", shoulder.tail, Vector((fp.x, fp.y + 0.02 * lm["span_y"], fp.z + (lm["chest"].z - fp.z) * 0.42)), (0, -1, 0), parent=shoulder, connect=True)
        lower_f = _add_aligned_bone(arm_data, f"{side}FrontLower", upper_f.tail, Vector((fp.x, fp.y, fp.z + 0.04 * lm["span_z"])), (0, -1, 0), parent=upper_f, connect=True)
        _add_aligned_bone(arm_data, f"{side}FrontPaw", lower_f.tail, fp + Vector((0, -0.06 * lm["span_y"], 0)), (0, -1, 0), parent=lower_f, connect=True)

        bp = lm["paws"][f"{side}Back"]
        hip_root = Vector((sx * max(0.05, abs(bp.x) * 0.55), bp.y - 0.02 * lm["span_y"], lm["pelvis"].z))
        thigh = _add_aligned_bone(arm_data, f"{side}BackUpper", hip_root, Vector((bp.x, bp.y - 0.03 * lm["span_y"], bp.z + (lm["pelvis"].z - bp.z) * 0.48)), (0, -1, 0), parent=pelvis, connect=False)
        calf = _add_aligned_bone(arm_data, f"{side}BackLower", thigh.tail, Vector((bp.x, bp.y + 0.03 * lm["span_y"], bp.z + 0.05 * lm["span_z"])), (0, -1, 0), parent=thigh, connect=True)
        _add_aligned_bone(arm_data, f"{side}BackPaw", calf.tail, bp + Vector((0, -0.06 * lm["span_y"], 0)), (0, -1, 0), parent=calf, connect=True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def _reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)


def generate_quadruped_actions(arm_obj, fps=30):
    """
    Generate Valheim Generic creature Blender Actions (`Idle`, `Walk`, `Run`, `Attack1`, `Stagger`)
    keyed cleanly in sagittal/lateral axes (`Fake User` enabled so FBX exports all clips).
    """
    arm_obj.animation_data_create()
    bpy.context.scene.render.fps = fps
    actions = {}

    def _begin_action(name, end_frame):
        _reset_pose(arm_obj)
        act = bpy.data.actions.new(name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        bpy.context.scene.frame_start = 1
        bpy.context.scene.frame_end = end_frame
        actions[name] = (act, end_frame)
        return act

    def _pose_limb(f, prefix, upper_deg, lower_deg=0.0):
        if f"{prefix}Upper" in arm_obj.pose.bones:
            set_bone_euler(arm_obj, f, f"{prefix}Upper", rx_deg=upper_deg)
        if f"{prefix}Lower" in arm_obj.pose.bones:
            set_bone_euler(arm_obj, f, f"{prefix}Lower", rx_deg=lower_deg)

    # 1. Idle (gentle breathing + tail sway)
    _begin_action("Idle", 40)
    for f, breath, yaw in ((1, 0.0, 0.0), (14, 3.0, 8.0), (28, -1.5, -8.0), (40, 0.0, 0.0)):
        set_bone_euler(arm_obj, f, "Spine", rx_deg=breath)
        set_bone_euler(arm_obj, f, "Head", rx_deg=-breath * 0.8, rz_deg=yaw * 0.4)
        set_bone_euler(arm_obj, f, "Tail", rz_deg=yaw * 1.4, rx_deg=4.0 + breath)
        set_bone_euler(arm_obj, f, "Tail1", rz_deg=yaw * 1.8)

    # 2. Walk (diagonal 4-beat stride cycle)
    _begin_action("Walk", 28)
    for f, a in ((1, 22.0), (8, 0.0), (15, -22.0), (22, 0.0), (28, 22.0)):
        _pose_limb(f, "LeftFront", -a, max(0.0, a * 0.9))
        _pose_limb(f, "RightBack", -a, max(0.0, a * 0.7))
        _pose_limb(f, "RightFront", a, max(0.0, -a * 0.9))
        _pose_limb(f, "LeftBack", a, max(0.0, -a * 0.7))
        bob = 0.025 if (f in (8, 22)) else -0.015
        set_bone_location(arm_obj, f, "CG", z=bob)
        set_bone_euler(arm_obj, f, "Head", rx_deg=3.0 if bob > 0 else -3.0)
        set_bone_euler(arm_obj, f, "Tail", rz_deg=a * 0.35, rx_deg=6.0)

    # 3. Run (bounding gallop: front pair reaches while hind pair drives)
    _begin_action("Run", 18)
    for f, fr_a, bk_a, arch, bob in (
        (1, -38.0, 34.0, 10.0, 0.05),
        (6, 10.0, -16.0, -6.0, -0.03),
        (10, 36.0, -34.0, -12.0, -0.01),
        (14, -12.0, 12.0, 4.0, 0.03),
        (18, -38.0, 34.0, 10.0, 0.05),
    ):
        _pose_limb(f, "LeftFront", fr_a, 18.0 if fr_a < 0 else -8.0)
        _pose_limb(f, "RightFront", fr_a * 0.88, 16.0 if fr_a < 0 else -6.0)
        _pose_limb(f, "LeftBack", bk_a, -14.0 if bk_a > 0 else 20.0)
        _pose_limb(f, "RightBack", bk_a * 0.88, -12.0 if bk_a > 0 else 18.0)
        set_bone_location(arm_obj, f, "CG", z=bob)
        set_bone_euler(arm_obj, f, "Spine", rx_deg=arch)
        set_bone_euler(arm_obj, f, "Neck", rx_deg=arch * 0.5)
        set_bone_euler(arm_obj, f, "Head", rx_deg=-arch * 0.6)
        set_bone_euler(arm_obj, f, "Tail", rx_deg=-arch * 0.9)

    # 4. Attack1 (coil back -> snapping bite lunge -> recover)
    _begin_action("Attack1", 24)
    for f, spine_p, neck_p, jaw_p, fr_p, bk_p, fwd in (
        (1, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0),
        (7, 14.0, 10.0, -12.0, 26.0, -24.0, 0.05),     # Coil crouch back
        (13, -18.0, -12.0, -36.0, -40.0, 30.0, -0.18),  # Lunging snap open
        (16, -12.0, -16.0, 2.0, -28.0, 20.0, -0.14),    # Bite clamp
        (24, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0),
    ):
        set_bone_location(arm_obj, f, "CG", y=fwd)
        set_bone_euler(arm_obj, f, "Spine", rx_deg=spine_p)
        set_bone_euler(arm_obj, f, "Neck", rx_deg=neck_p)
        set_bone_euler(arm_obj, f, "Head", rx_deg=neck_p * 0.5)
        set_bone_euler(arm_obj, f, "Jaw", rx_deg=jaw_p)
        _pose_limb(f, "LeftFront", fr_p, 18.0 if fr_p < 0 else 0.0)
        _pose_limb(f, "RightFront", fr_p * 0.9, 18.0 if fr_p < 0 else 0.0)
        _pose_limb(f, "LeftBack", bk_a := bk_p, 10.0)
        _pose_limb(f, "RightBack", bk_a, 10.0)

    # 5. Stagger (recoil back + head flinch)
    _begin_action("Stagger", 18)
    for f, sp, hd, fr in ((1, 0.0, 0.0, 0.0), (6, 18.0, 24.0, -28.0), (18, 0.0, 0.0, 0.0)):
        set_bone_euler(arm_obj, f, "Spine", rx_deg=sp)
        set_bone_euler(arm_obj, f, "Head", rx_deg=hd, rz_deg=sp * 0.7)
        _pose_limb(f, "LeftFront", fr)
        _pose_limb(f, "RightFront", fr)

    # Restore Idle action at frame 1 so default preview sits in clean stance
    arm_obj.animation_data.action = actions["Idle"][0]
    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()
    return actions


def fit_and_bind_quadruped(mesh_obj, arm_name="Armature", create_actions=True, fps=30):
    """
    Create a geometry-fitted quadruped armature inside `mesh_obj`, bind smooth automatic
    weights (plus nearest-bone guarantee on 100% of vertices), and author 5 creature Actions.
    """
    arm_obj = create_quadruped_armature(mesh_obj, name=arm_name)

    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    fixed = _assign_unweighted_vertices(mesh_obj, arm_obj)
    actions = generate_quadruped_actions(arm_obj, fps=fps) if create_actions else {}
    print(
        f"[valheim_rig] Quadruped rigged '{mesh_obj.name}': "
        f"{len(arm_obj.data.bones)} bones, {fixed} unweighted verts snapped, "
        f"{len(actions)} Actions ({', '.join(actions.keys())})."
    )
    return arm_obj, actions


# ==============================================================================
# BVH Retargeting & Interactive .blend Preview Saving
# ==============================================================================

_BVH_TO_VALHEIM_BONE_MAP = {
    "hips": "Hips",
    "pelvis": "Hips",
    "root": "Hips",
    "spine": "Spine",
    "spine1": "Spine1",
    "spine2": "Spine2",
    "chest": "Spine1",
    "upperchest": "Spine2",
    "neck": "Neck",
    "head": "Head",
    "leftshoulder": "LeftShoulder",
    "l_collar": "LeftShoulder",
    "leftarm": "LeftArm",
    "leftupperarm": "LeftArm",
    "l_shoulder": "LeftArm",
    "leftforearm": "LeftForeArm",
    "leftlowerarm": "LeftForeArm",
    "l_elbow": "LeftForeArm",
    "lefthand": "LeftHand",
    "l_wrist": "LeftHand",
    "rightshoulder": "RightShoulder",
    "r_collar": "RightShoulder",
    "rightarm": "RightArm",
    "rightupperarm": "RightArm",
    "r_shoulder": "RightArm",
    "rightforearm": "RightForeArm",
    "rightlowerarm": "RightForeArm",
    "r_elbow": "RightForeArm",
    "righthand": "RightHand",
    "r_wrist": "RightHand",
    "leftupleg": "LeftUpLeg",
    "leftthigh": "LeftUpLeg",
    "l_hip": "LeftUpLeg",
    "leftleg": "LeftLeg",
    "leftshin": "LeftLeg",
    "l_knee": "LeftLeg",
    "leftfoot": "LeftFoot",
    "l_ankle": "LeftFoot",
    "lefttoebase": "LeftToeBase",
    "l_foot": "LeftToeBase",
    "rightupleg": "RightUpLeg",
    "rightthigh": "RightUpLeg",
    "r_hip": "RightUpLeg",
    "rightleg": "RightLeg",
    "rightshin": "RightLeg",
    "r_knee": "RightLeg",
    "rightfoot": "RightFoot",
    "r_ankle": "RightFoot",
    "righttoebase": "RightToeBase",
    "r_foot": "RightToeBase",
}


def _normalize_bvh_bone_name(name):
    n = name.strip().lower()
    if ":" in n:
        n = n.split(":")[-1]
    return n.replace("mixamorig_", "").replace(" ", "")


def retarget_bvh_to_valheim(bvh_path, valheim_arm, target_fps=30):
    """
    Imports a BVH motion capture / AI-generated clip, retargets bone rotations and
    scaled Hips root translation onto `valheim_arm`, bakes keyframes, and cleans up
    the temporary BVH armature. Returns (start_frame, end_frame).
    """
    bvh_path = os.path.abspath(bvh_path)
    if not os.path.exists(bvh_path):
        raise FileNotFoundError(f"BVH file not found: {bvh_path}")

    existing_objs = set(bpy.data.objects)
    bpy.ops.import_anim.bvh(filepath=bvh_path, axis_forward='-Z', axis_up='Y', use_fps_scale=True)
    new_objs = [o for o in bpy.data.objects if o not in existing_objs and o.type == 'ARMATURE']
    if not new_objs:
        raise RuntimeError(f"No armature imported from {bvh_path}")
    src_arm = new_objs[0]

    scene = bpy.context.scene
    scene.render.fps = int(target_fps)

    start_f = 1
    end_f = 30
    if src_arm.animation_data and src_arm.animation_data.action:
        r = src_arm.animation_data.action.frame_range
        start_f = max(1, int(round(r[0])))
        end_f = max(start_f + 1, int(round(r[1])))
    scene.frame_start = start_f
    scene.frame_end = end_f

    src_hips = src_arm.pose.bones.get("Hips") or src_arm.pose.bones[0]
    dst_hips = valheim_arm.pose.bones.get("Hips")

    src_arm_rot = src_arm.matrix_world.to_quaternion()
    dst_arm_rot = valheim_arm.matrix_world.to_quaternion()

    src_hips_rest_pos = src_arm.matrix_world @ src_arm.data.bones[src_hips.name].head_local
    dst_hips_rest_pos = valheim_arm.matrix_world @ valheim_arm.data.bones[dst_hips.name].head_local
    src_h = max(0.2, abs(src_hips_rest_pos.z))
    dst_h = max(0.2, abs(dst_hips_rest_pos.z))
    scale_ratio = dst_h / src_h

    def _bone_depth(bone):
        d = 0
        p = bone.parent
        while p is not None:
            d += 1
            p = p.parent
        return d

    bone_pairs = []
    for sb in src_arm.pose.bones:
        norm = _normalize_bvh_bone_name(sb.name)
        target_name = _BVH_TO_VALHEIM_BONE_MAP.get(norm)
        if target_name and target_name in valheim_arm.pose.bones:
            bone_pairs.append((sb.name, target_name))
    bone_pairs.sort(key=lambda pair: _bone_depth(valheim_arm.data.bones[pair[1]]))

    src_rest_world = {
        s_name: src_arm_rot @ src_arm.data.bones[s_name].matrix_local.to_quaternion()
        for s_name, _ in bone_pairs
    }
    dst_rest_world = {
        d_name: dst_arm_rot @ valheim_arm.data.bones[d_name].matrix_local.to_quaternion()
        for _, d_name in bone_pairs
    }

    bpy.context.view_layer.objects.active = valheim_arm
    bpy.ops.object.mode_set(mode='POSE')
    for f in range(start_f, end_f + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()

        if dst_hips and src_hips:
            src_hips_pos = src_arm.matrix_world @ src_hips.matrix.translation
            delta_world_pos = (src_hips_pos - src_hips_rest_pos) * scale_ratio
            dst_hips.location = dst_rest_world[dst_hips.name].inverted() @ delta_world_pos
            dst_hips.keyframe_insert(data_path="location", frame=f)

        computed_world = {}
        for src_name, dst_name in bone_pairs:
            src_pb = src_arm.pose.bones[src_name]
            dst_pb = valheim_arm.pose.bones[dst_name]

            src_cur_world = src_arm_rot @ src_pb.matrix.to_quaternion()
            delta_world = src_cur_world @ src_rest_world[src_name].inverted()
            target_world = delta_world @ dst_rest_world[dst_name]

            if dst_pb.parent is not None:
                parent_world = computed_world.get(
                    dst_pb.parent.name,
                    dst_arm_rot @ dst_pb.parent.bone.matrix_local.to_quaternion()
                )
                rest_local = (
                    dst_pb.parent.bone.matrix_local.to_quaternion().inverted()
                    @ dst_pb.bone.matrix_local.to_quaternion()
                )
                local_q = (parent_world @ rest_local).inverted() @ target_world
            else:
                local_q = dst_rest_world[dst_name].inverted() @ target_world

            dst_pb.rotation_mode = 'QUATERNION'
            dst_pb.rotation_quaternion = local_q
            dst_pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
            computed_world[dst_name] = target_world

    bpy.ops.object.mode_set(mode='OBJECT')
    bpy.data.objects.remove(src_arm, do_unlink=True)

    return start_f, end_f


def save_blend_preview(filepath):
    """Saves the current Blender scene to a .blend file for interactive inspection."""
    filepath = os.path.abspath(filepath)
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=filepath)
    print(f"[valheim_rig] Saved interactive Blender preview -> {filepath}")
