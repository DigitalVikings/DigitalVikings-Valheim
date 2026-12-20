"""
Headless Fixture Builder & Assertions for 360-Degree Adapter, Armor Weight Transfer,
Build Piece LODs/SnapPoints, and Mixamo Retargeting Smoke Verification.
"""

import os
import sys
import json
import math
import argparse
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_LIB = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
if BLENDER_LIB not in sys.path:
    sys.path.insert(0, BLENDER_LIB)

from valheim_rig import clear_scene, export_valheim_fbx, HUMANOID_BONES_ORDERED


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--mode", required=True, choices=["make-fixtures", "verify-outputs"])
    p.add_argument("--dir", required=True)
    return p.parse_args(argv)


def make_fixtures(out_dir):
    os.makedirs(out_dir, exist_ok=True)

    # 1. Raw 360-degree shield mesh (uv sphere + boss cone, off-axis to test orientation)
    clear_scene()
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.45, depth=0.05, location=(0.2, -0.1, 0.3))
    disc = bpy.context.active_object
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=0.14, location=(0.2, -0.1, 0.34))
    boss = bpy.context.active_object
    bpy.ops.object.select_all(action="DESELECT")
    disc.select_set(True)
    boss.select_set(True)
    bpy.context.view_layer.objects.active = disc
    bpy.ops.object.join()
    bpy.ops.wm.obj_export(filepath=os.path.join(out_dir, "raw_shield.obj"), export_triangulated_mesh=True)

    # 2. Raw chestplate armor torus/shell around origin
    clear_scene()
    bpy.ops.mesh.primitive_cylinder_add(vertices=18, radius=0.22, depth=0.48, location=(0.0, 0.0, 0.0))
    chest = bpy.context.active_object
    chest.scale = (1.15, 0.72, 1.0)
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.wm.obj_export(filepath=os.path.join(out_dir, "raw_armor.obj"), export_triangulated_mesh=True)

    # 2b. Raw quadruped creature proxy (torso + elevated head/ears + 4 legs + tail)
    clear_scene()
    q_parts = [
        ("cube", (0.0, 0.0, 0.55), (0.24, 0.52, 0.20)),     # torso
        ("cube", (0.0, -0.58, 0.78), (0.14, 0.20, 0.14)),   # elevated head
        ("cube", (0.14, -0.32, 0.25), (0.06, 0.07, 0.25)),  # FL leg
        ("cube", (-0.14, -0.32, 0.25), (0.06, 0.07, 0.25)), # FR leg
        ("cube", (0.14, 0.34, 0.25), (0.06, 0.07, 0.25)),   # BL leg
        ("cube", (-0.14, 0.34, 0.25), (0.06, 0.07, 0.25)),  # BR leg
        ("cube", (0.0, 0.64, 0.62), (0.05, 0.22, 0.05)),    # tail
    ]
    q_objs = []
    for _, loc, scl in q_parts:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=loc)
        p = bpy.context.active_object
        p.scale = scl
        bpy.ops.object.transform_apply(scale=True)
        q_objs.append(p)
    bpy.ops.object.select_all(action="DESELECT")
    for p in q_objs:
        p.select_set(True)
    bpy.context.view_layer.objects.active = q_objs[0]
    bpy.ops.object.join()
    bpy.ops.wm.obj_export(filepath=os.path.join(out_dir, "raw_wolf.obj"), export_triangulated_mesh=True)

    # 3. Mixamo-style animated skeleton source FBX for valheim_retarget.py
    clear_scene()
    bpy.ops.object.armature_add(enter_editmode=True, location=(0.0, 0.0, 0.0))
    arm = bpy.context.active_object
    arm.name = "MixamoSource"
    ebs = arm.data.edit_bones
    ebs.remove(ebs[0])

    def _add_bone(name, head, tail, parent=None):
        b = ebs.new(name)
        b.head = head
        b.tail = tail
        if parent:
            b.parent = parent
        return b

    hips = _add_bone("mixamorig:Hips", (0, 0, 0.92), (0, 0, 1.06))
    spine = _add_bone("mixamorig:Spine", (0, 0, 1.06), (0, 0, 1.24), hips)
    spine1 = _add_bone("mixamorig:Spine1", (0, 0, 1.24), (0, 0, 1.44), spine)
    r_sh = _add_bone("mixamorig:RightShoulder", (-0.05, 0, 1.42), (-0.18, 0, 1.44), spine1)
    r_arm = _add_bone("mixamorig:RightArm", (-0.18, 0, 1.44), (-0.45, 0, 1.44), r_sh)
    _add_bone("mixamorig:RightForeArm", (-0.45, 0, 1.44), (-0.68, 0, 1.44), r_arm)
    l_arm = _add_bone("mixamorig:LeftArm", (0.18, 0, 1.44), (0.45, 0, 1.44), spine1)
    _add_bone("mixamorig:LeftForeArm", (0.45, 0, 1.44), (0.68, 0, 1.44), l_arm)

    bpy.ops.object.mode_set(mode="POSE")
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = 16
    for f, ang in ((1, 0.0), (8, -65.0), (16, 45.0)):
        pb_arm = arm.pose.bones["mixamorig:RightArm"]
        pb_arm.rotation_mode = "XYZ"
        pb_arm.rotation_euler = (math.radians(ang), 0.0, math.radians(ang * 0.4))
        pb_arm.keyframe_insert(data_path="rotation_euler", frame=f)

        pb_sp = arm.pose.bones["mixamorig:Spine1"]
        pb_sp.rotation_mode = "XYZ"
        pb_sp.rotation_euler = (math.radians(ang * 0.25), 0.0, 0.0)
        pb_sp.keyframe_insert(data_path="rotation_euler", frame=f)
    bpy.ops.object.mode_set(mode="OBJECT")

    export_valheim_fbx(
        os.path.join(out_dir, "mixamo_swing.fbx"),
        objects=[arm],
        include_armature=True,
        bake_anim=True,
        fps=30,
    )
    print(f"[verify_advanced_assets] Generated fixtures in {out_dir}")


def verify_outputs(out_dir):
    # 1. Verify skinned armor FBX contains full Humanoid Armature & weighted torso vertex groups
    clear_scene()
    armor_fbx = os.path.join(out_dir, "IronCuirass.fbx")
    bpy.ops.import_scene.fbx(filepath=armor_fbx)
    arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert arms and meshes, "Missing Armature or Mesh inside IronCuirass.fbx"
    arm_bones = [b.name for b in arms[0].data.bones]
    vgroups = [g.name for g in meshes[0].vertex_groups]
    assert len(arm_bones) >= len(HUMANOID_BONES_ORDERED), (
        f"Expected >= {len(HUMANOID_BONES_ORDERED)} Armature bones, got {len(arm_bones)}"
    )
    assert len(vgroups) >= 5 and any(b in vgroups for b in ("Spine", "Spine1", "Spine2")), (
        f"Expected weighted torso vertex groups, got {vgroups}"
    )

    # 2. Verify build piece FBX contains $hud_snappoint_* empties
    clear_scene()
    piece_fbx = os.path.join(out_dir, "WardPlinth.fbx")
    bpy.ops.import_scene.fbx(filepath=piece_fbx)
    snaps = [o.name for o in bpy.context.scene.objects if o.name.startswith("$hud_snappoint_")]
    assert len(snaps) >= 6, f"Expected >=6 snappoints in WardPlinth.fbx, got {snaps}"

    # 3. Verify retargeted JSON has non-empty track frames
    anim_json = os.path.join(out_dir, "Anim_RetargetedSwing.valheim_anim.json")
    with open(anim_json, "r", encoding="utf-8") as f:
        data = json.load(f)
    assert len(data.get("tracks", [])) >= 3 and data.get("frameCount", 0) >= 16, (
        f"Invalid retargeted clip JSON: {data.keys()}"
    )
    print(
        f"[verify_advanced_assets] Verified armor ({len(vgroups)} bones), piece ({len(snaps)} snappoints), "
        f"retarget ({len(data['tracks'])} tracks, {data['frameCount']} frames)."
    )

    # 4. Verify rigged quadruped creature FBX has Generic bones + Actions + 100% weighted verts
    clear_scene()
    wolf_fbx = os.path.join(out_dir, "DirePup.fbx")
    bpy.ops.import_scene.fbx(filepath=wolf_fbx)
    c_arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    c_meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert c_arms and c_meshes, "Missing Armature or Mesh inside DirePup.fbx"
    cbones = [b.name for b in c_arms[0].data.bones]
    assert "Head" in cbones and "Jaw" in cbones and len(cbones) >= 18, f"Invalid creature bones: {cbones}"
    unweighted = sum(1 for v in c_meshes[0].data.vertices if sum(g.weight for g in v.groups) <= 0.01)
    assert unweighted == 0, f"Found {unweighted} unweighted vertices on DirePup"
    assert len(bpy.data.actions) >= 5, f"Expected >=5 quadruped Actions, got {len(bpy.data.actions)}"
    print(f"[verify_advanced_assets] Verified creature ({len(cbones)} bones, {len(bpy.data.actions)} actions, 0 unweighted verts).")


if __name__ == "__main__":
    args = parse_args()
    if args.mode == "make-fixtures":
        make_fixtures(args.dir)
    else:
        verify_outputs(args.dir)
