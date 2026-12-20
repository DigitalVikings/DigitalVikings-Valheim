"""
Valheim Universal 3D Asset Finishing Adapter (`valheim_adapter.py`).

Takes ANY raw sculpted or neural 3D mesh (`.glb`, `.gltf`, `.fbx`, `.obj` from
Hunyuan3D / TripoSG / kitbashing) and turns it into a Valheim-ready asset:
  1. Imports & merges multi-mesh hierarchies into one clean object.
  2. Scales, aligns pivot/grip, and orients to Valheim conventions:
     - Weapons: length along +Z, cutting edge/broad flare along +X, grip at Z=0.
     - Pieces/Props: rests cleanly on Z=0 ground plane.
  3. Decimates dense sculpted geometry down to game-ready triangle budget.
  4. Either preserves embedded PBR textures or projects a tightly cropped cutout
     concept texture (`--cutout`) + derived normal/metallic/roughness/emission maps.
  5. Exports `.fbx`, `.obj`, `build_manifest.json`, and a 4-view EEVEE preview sheet.
"""

import os
import sys
import math
import argparse
import bpy
import bmesh
from mathutils import Vector, Euler

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from valheim_rig import (
    clear_scene,
    export_valheim_fbx,
    create_valheim_humanoid_armature,
    bind_armor_to_humanoid,
    fit_and_bind_quadruped,
)
from valheim_preview import render_preview_sheet, render_inventory_icon, render_creature_pose_sheet
from valheim_presets import (
    ensure_clean_mesh,
    create_valheim_material,
    create_procedural_surface_material,
    bake_procedural_pbr_maps,
    bake_multiview_pbr_atlas,
    generate_lod_copy,
    add_piece_corner_snappoints,
    compute_unity_bounds,
    export_valheim_obj,
    write_build_manifest,
)


DEFAULT_KIND_LENGTHS = {
    "weapon": 0.92,
    "shield": 0.85,
    "armor": 0.72,
    "piece": 1.50,
    "creature": 1.40,
    "item": 0.45,
    "generic": 0.60,
}

ARMOR_SLOT_Z = {
    "chest": 1.24,
    "helmet": 1.69,
    "cape": 1.08,
    "legs": 0.52,
}


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Finish raw 3D mesh into Valheim-ready asset.")
    p.add_argument("--input", required=True, help="Input .glb/.gltf/.fbx/.obj path")
    p.add_argument("--out", required=True, help="Output staging directory")
    p.add_argument("--name", required=True, help="Valheim prefab name (no spaces or ')')")
    p.add_argument("--mod", default="CustomMod", help="Bundle/Mod name for build_manifest.json")
    p.add_argument(
        "--kind",
        default="weapon",
        choices=["weapon", "item", "shield", "armor", "piece", "creature", "generic"],
    )
    p.add_argument("--length", type=float, default=None, help="Target longest dimension in meters (defaults by --kind)")
    p.add_argument("--grip-frac", type=float, default=0.22, help="Weapon grip fraction along length from butt")
    p.add_argument("--target-tris", type=int, default=1800, help="Max polygon triangle budget")
    p.add_argument("--shader", default="Creature", help="Valheim SoftRef shader (Creature, Piece, Player)")
    p.add_argument("--euler", default="0,0,0", help="Optional pre-alignment Euler XYZ degrees, e.g. '0,0,90'")
    p.add_argument("--uv-mode", default="auto", choices=["auto", "planar", "smart", "multiview"], help="UV projection strategy")
    p.add_argument("--material-preset", default=None, help="Procedural curvature surface preset (forged_iron, dark_steel, silver_runic, bronze, carved_stone, hardwood, leather, bone)")
    p.add_argument("--bake-pbr", action="store_true", help="Bake 360-degree procedural shader into PBR PNG maps via headless Cycles")
    p.add_argument("--bake-size", type=int, default=1024, help="Baked PBR atlas resolution in pixels")
    p.add_argument("--snappoints", action="store_true", help="Attach $hud_snappoint_* bounds empties for build pieces")
    p.add_argument("--piece-lods", action="store_true", help="Export Worn and Broken decimated LOD FBXs for build pieces")
    p.add_argument("--rig-armor", action="store_true", help="Auto-bind armor mesh to Valheim 53-bone Humanoid Armature")
    p.add_argument("--rig-creature", action="store_true", help="Auto-fit Generic quadruped rig + synthesize Idle/Walk/Run/Attack1/Stagger Actions")
    p.add_argument("--armor-slot", default="chest", choices=["chest", "helmet", "cape", "legs"])
    p.add_argument("--proj-axis", default="auto", choices=["auto", "y", "x"], help="Multiview bake split axis: y (Front/Back) or x (Left/Right creature flanks)")
    p.add_argument("--albedo", default=None, help="Optional front cutout-aligned albedo PNG")
    p.add_argument("--cutout", default=None, help="Optional RGBA cutout PNG for silhouette orientation matching")
    p.add_argument("--normal", default=None, help="Optional front normal PNG")
    p.add_argument("--metallic", default=None, help="Optional front metallic PNG")
    p.add_argument("--roughness", default=None, help="Optional front roughness PNG")
    p.add_argument("--emission", default=None, help="Optional front emission PNG")
    p.add_argument("--back-albedo", default=None, help="Optional asymmetric back-view albedo PNG for multiview SmartAtlas baking")
    p.add_argument("--back-normal", default=None, help="Optional back-view normal PNG")
    p.add_argument("--back-metallic", default=None, help="Optional back-view metallic PNG")
    p.add_argument("--back-roughness", default=None, help="Optional back-view roughness PNG")
    p.add_argument("--back-emission", default=None, help="Optional back-view emission PNG")
    p.add_argument("--show-back", action="store_true", help="Show Back view instead of Top view in the 4-view preview sheet")
    p.add_argument("--tile-size", type=int, default=448, help="Preview tile resolution")
    p.add_argument("--icon-size", type=int, default=128, help="Transparent inventory icon resolution (px)")
    p.add_argument("--icon-roll", type=float, default=None, help="Optional camera roll degrees for inventory icon")
    p.add_argument("--no-icon", action="store_true", help="Skip generating <Name>_icon.png")
    return p.parse_args(argv)


def import_and_merge(filepath, name):
    ext = os.path.splitext(filepath)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=filepath)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=filepath)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=filepath)
    else:
        raise ValueError(f"Unsupported mesh extension: {ext}")

    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for obj in list(bpy.context.scene.objects):
        if obj.type != "MESH":
            bpy.data.objects.remove(obj, do_unlink=True)

    if not meshes:
        raise RuntimeError(f"No mesh objects found in {filepath}")

    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()

    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.rotation_mode = "XYZ"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return obj


def _mesh_tri_count(obj):
    return sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)


def decimate_if_needed(obj, target_tris):
    cur = _mesh_tri_count(obj)
    if target_tris <= 0 or cur <= target_tris:
        return cur
    bpy.context.view_layer.objects.active = obj
    for _ in range(4):
        if cur <= target_tris:
            break
        ratio = max(0.02, min(1.0, float(target_tris) / float(cur)))
        mod = obj.modifiers.new("ValheimBudget", "DECIMATE")
        mod.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=mod.name)
        nxt = _mesh_tri_count(obj)
        if nxt >= cur:
            break
        cur = nxt
    return cur


def orient_and_scale(obj, kind, target_length, grip_frac, pre_euler_deg, armor_slot="chest"):
    rx, ry, rz = [math.radians(float(v.strip())) for v in pre_euler_deg.split(",")]
    if any(abs(v) > 1e-4 for v in (rx, ry, rz)):
        obj.rotation_euler = Euler((rx, ry, rz), "XYZ")
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    verts = obj.data.vertices
    xs = [v.co.x for v in verts]
    ys = [v.co.y for v in verts]
    zs = [v.co.z for v in verts]
    spans = (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))

    if kind in ("weapon", "item"):
        # Weapons/items place longest axis along +Z and broad face orthogonal to Y
        longest_idx = max(range(3), key=lambda i: spans[i])
        if longest_idx == 0:
            obj.rotation_euler = Euler((0.0, math.radians(90.0), 0.0), "XYZ")
        elif longest_idx == 1:
            obj.rotation_euler = Euler((math.radians(90.0), 0.0, 0.0), "XYZ")
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    elif kind == "shield":
        # Shields place thinnest thickness axis along Y (boss facing Y) and longest face upright
        thinnest_idx = min(range(3), key=lambda i: spans[i])
        if thinnest_idx == 0:
            obj.rotation_euler = Euler((0.0, 0.0, math.radians(90.0)), "XYZ")
        elif thinnest_idx == 2:
            obj.rotation_euler = Euler((math.radians(90.0), 0.0, 0.0), "XYZ")
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    elif kind == "creature":
        # Quadrupeds align longest horizontal axis along Y (nose -> -Y, tail -> +Y)
        if spans[0] > spans[1]:
            obj.rotation_euler = Euler((0.0, 0.0, math.radians(90.0)), "XYZ")
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.select_all(action="DESELECT")
            obj.select_set(True)
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    # Uniform scale so reference span == target_length
    zs = [v.co.z for v in obj.data.vertices]
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    max_span = max(1e-4, max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)))
    span_ref = max(1e-4, max(zs) - min(zs)) if kind in ("weapon", "item") else max_span
    scale = target_length / span_ref

    for v in obj.data.vertices:
        v.co *= scale

    if kind in ("weapon", "item"):
        # Make broad face orthogonal to Y (thin in Y, wide in X) so weapons align edge +X
        xs = [v.co.x for v in obj.data.vertices]
        ys = [v.co.y for v in obj.data.vertices]
        if (max(ys) - min(ys)) > (max(xs) - min(xs)):
            obj.rotation_euler = Euler((0.0, 0.0, math.radians(90.0)), "XYZ")
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    verts = obj.data.vertices
    xs = [v.co.x for v in verts]
    ys = [v.co.y for v in verts]
    zs = [v.co.z for v in verts]
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    min_z, max_z = min(zs), max(zs)
    cz = (min_z + max_z) * 0.5

    flipped_weapon_z = False
    if kind in ("weapon", "item"):
        # Identify haft centerline from lower 35% of weapon, then ensure blade flare projects +X
        grip_band = min_z + 0.35 * (max_z - min_z)
        shaft_xs = [v.co.x for v in verts if v.co.z <= grip_band]
        haft_x = (sum(shaft_xs) / len(shaft_xs)) if shaft_xs else cx

        min_x, max_x = min(xs), max(xs)
        right_reach = max_x - haft_x
        left_reach = haft_x - min_x
        if left_reach > right_reach * 1.05:
            flipped_weapon_z = True
            for v in verts:
                v.co.x = -(v.co.x - haft_x) + haft_x
                v.co.y = -(v.co.y - cy) + cy

        # Shift grip origin to (0, 0, 0) along Z and haft centerline
        grip_z = min_z + grip_frac * (max_z - min_z)
        for v in verts:
            v.co.x -= haft_x
            v.co.y -= cy
            v.co.z -= grip_z
    elif kind == "shield":
        for v in verts:
            v.co.x -= cx
            v.co.y -= cy
            v.co.z -= cz
    elif kind == "armor":
        target_z = ARMOR_SLOT_Z.get(armor_slot, 1.24)
        for v in verts:
            v.co.x -= cx
            v.co.y -= cy
            v.co.z = (v.co.z - cz) + target_z
    elif kind == "creature":
        # Ensure nose end (higher top-elevation head/ears) faces -Y, then ground feet at Z=0
        y_span = max(1e-4, max(ys) - min(ys))
        y_lo, y_hi = min(ys), max(ys)
        front_zs = sorted(v.co.z for v in verts if v.co.y <= y_lo + 0.25 * y_span)
        rear_zs = sorted(v.co.z for v in verts if v.co.y >= y_hi - 0.25 * y_span)
        f_top = front_zs[int(0.95 * (len(front_zs) - 1))] if front_zs else 0.0
        r_top = rear_zs[int(0.95 * (len(rear_zs) - 1))] if rear_zs else 0.0
        flip_180 = r_top > f_top + 0.03 * (max(zs) - min_z)
        for v in verts:
            vx = -(v.co.x - cx) if flip_180 else (v.co.x - cx)
            vy = -(v.co.y - cy) if flip_180 else (v.co.y - cy)
            v.co.x = vx
            v.co.y = vy
            v.co.z -= min_z
    else:
        for v in verts:
            v.co.x -= cx
            v.co.y -= cy
            v.co.z -= min_z

    obj.data.update()
    return flipped_weapon_z


def _cutout_points_left(cutout_path):
    """Return True if an RGBA cutout image's upper bulk extends left of its lower haft."""
    if not cutout_path or not os.path.exists(cutout_path):
        return None
    import numpy as np

    img = bpy.data.images.load(cutout_path, check_existing=True)
    try:
        w, h = img.size[0], img.size[1]
        if w <= 0 or h <= 0 or img.channels < 4:
            return None
        px = np.empty(w * h * img.channels, dtype=np.float32)
        img.pixels.foreach_get(px)
        alpha = px.reshape(h, w, img.channels)[:, :, 3]
        ys, xs = np.where(alpha > 0.5)
        if len(xs) < 16:
            return None
        y_lo, y_hi = int(ys.min()), int(ys.max())
        dy = max(1, y_hi - y_lo)
        low_xs = xs[ys <= y_lo + int(0.35 * dy)]
        haft_x = float(low_xs.mean()) if len(low_xs) else float(xs.mean())
        left_reach = haft_x - float(xs.min())
        right_reach = float(xs.max()) - haft_x
        return left_reach > right_reach * 1.05
    finally:
        if img.users == 0:
            bpy.data.images.remove(img)


def _cutout_head_right(cutout_path):
    """For side-view creature cutouts, return True if highest silhouette peak sits right of center."""
    if not cutout_path or not os.path.exists(cutout_path):
        return False
    import numpy as np

    img = bpy.data.images.load(cutout_path, check_existing=True)
    try:
        w, h = img.size[0], img.size[1]
        if w <= 0 or h <= 0 or img.channels < 4:
            return False
        px = np.empty(w * h * img.channels, dtype=np.float32)
        img.pixels.foreach_get(px)
        alpha = px.reshape(h, w, img.channels)[:, :, 3]
        ys, xs = np.where(alpha > 0.5)
        if len(xs) < 16:
            return False
        x_lo, x_hi = int(xs.min()), int(xs.max())
        dx = max(1, x_hi - x_lo)
        left_ys = ys[xs <= x_lo + int(0.30 * dx)]
        right_ys = ys[xs >= x_hi - int(0.30 * dx)]
        l_top = float(np.percentile(left_ys, 95)) if len(left_ys) else 0.0
        r_top = float(np.percentile(right_ys, 95)) if len(right_ys) else 0.0
        return r_top > l_top
    finally:
        if img.users == 0:
            bpy.data.images.remove(img)


def project_cutout_uvs(obj, flip_u=False, pad=0.025):
    """
    Map aligned (X, Z) silhouette cleanly onto [pad .. 1-pad] UV coordinates
    for orthographic front/back concept projection without edge transparency bleed.
    """
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()

    xs = [v.co.x for v in bm.verts] or [0.0]
    zs = [v.co.z for v in bm.verts] or [0.0]
    min_x, max_x = min(xs), max(xs)
    min_z, max_z = min(zs), max(zs)
    dx = max(1e-4, max_x - min_x)
    dz = max(1e-4, max_z - min_z)
    span = 1.0 - 2.0 * pad

    for face in bm.faces:
        for lp in face.loops:
            nx = (lp.vert.co.x - min_x) / dx
            if flip_u:
                nx = 1.0 - nx
            u = pad + nx * span
            v = pad + ((lp.vert.co.z - min_z) / dz) * span
            lp[uv_layer].uv = (max(pad, min(1.0 - pad, u)), max(pad, min(1.0 - pad, v)))

    bm.to_mesh(obj.data)
    bm.free()
    for p in obj.data.polygons:
        p.use_smooth = True


def main():
    args = parse_args()
    os.makedirs(args.out, exist_ok=True)
    clear_scene()

    target_length = args.length if args.length is not None else DEFAULT_KIND_LENGTHS.get(args.kind, 0.92)
    obj = import_and_merge(args.input, args.name)
    raw_tris = _mesh_tri_count(obj)
    flipped_z = orient_and_scale(
        obj, args.kind, target_length, args.grip_frac, args.euler, armor_slot=args.armor_slot
    )
    final_tris = decimate_if_needed(obj, args.target_tris)
    print(f"[valheim_adapter] '{args.name}' ({args.kind}): {raw_tris} -> {final_tris} tris")

    uv_mode = args.uv_mode
    if uv_mode == "auto":
        if args.albedo and (args.back_albedo or args.kind == "creature"):
            uv_mode = "multiview"
        elif args.albedo and args.kind in ("weapon", "item"):
            uv_mode = "planar"
        else:
            uv_mode = "smart"

    proj_axis = args.proj_axis
    if proj_axis == "auto":
        proj_axis = "x" if args.kind == "creature" else "y"

    if uv_mode == "multiview" and args.albedo:
        cutout_guess = args.cutout or (
            args.albedo.replace("_albedo.png", "_cutout.png")
            if args.albedo.endswith("_albedo.png")
            else None
        )
        if proj_axis == "x":
            head_right = _cutout_head_right(cutout_guess)
            flip_front_u = bool(head_right)
            flip_back_u = bool(head_right)
        else:
            cutout_left = _cutout_points_left(cutout_guess) if args.kind in ("weapon", "item") else None
            flip_front_u = bool(cutout_left) if cutout_left is not None else flipped_z
            flip_back_u = not flip_front_u
        front_maps = {
            "albedo": args.albedo,
            "normal": args.normal,
            "metallic": args.metallic,
            "roughness": args.roughness,
            "emission": args.emission,
        }
        back_maps = {
            "albedo": args.back_albedo,
            "normal": args.back_normal,
            "metallic": args.back_metallic,
            "roughness": args.back_roughness,
            "emission": args.back_emission,
        }
        bake_multiview_pbr_atlas(
            obj,
            args.out,
            args.name,
            front_maps=front_maps,
            back_maps=back_maps,
            flip_front_u=flip_front_u,
            flip_back_u=flip_back_u,
            proj_axis=proj_axis,
            size=args.bake_size,
            shader_softref=args.shader,
            emission_strength=3.0 if (args.emission or args.back_emission) else 0.0,
        )
    elif uv_mode == "planar":
        cutout_guess = args.cutout or (
            args.albedo.replace("_albedo.png", "_cutout.png")
            if args.albedo and args.albedo.endswith("_albedo.png")
            else None
        )
        cutout_left = _cutout_points_left(cutout_guess) if args.kind in ("weapon", "item") else None
        flip_u = bool(cutout_left) if cutout_left is not None else flipped_z
        project_cutout_uvs(obj, flip_u=flip_u)
    else:
        ensure_clean_mesh(obj, auto_uv=True, smooth_angle_deg=42.0)

    if uv_mode == "multiview" and args.albedo:
        for p in obj.data.polygons:
            p.use_smooth = True
    elif args.material_preset:
        mat = create_procedural_surface_material(
            preset=args.material_preset,
            shader_softref=args.shader,
            material_name=f"JVLmock_{args.shader}_{args.name}",
        )
        obj.data.materials.clear()
        obj.data.materials.append(mat)
        if args.bake_pbr:
            bake_procedural_pbr_maps(
                obj,
                args.out,
                args.name,
                preset=args.material_preset,
                size=args.bake_size,
                shader_softref=args.shader,
            )
    elif args.albedo:
        mat = create_valheim_material(
            shader_softref=args.shader,
            material_name=f"JVLmock_{args.shader}_{args.name}",
            albedo_path=args.albedo,
            normal_path=args.normal,
            metallic_path=args.metallic,
            roughness_path=args.roughness,
            emission_path=args.emission,
            normal_strength=0.95,
            emission_strength=2.8 if args.emission else 0.0,
        )
        obj.data.materials.clear()
        obj.data.materials.append(mat)
    else:
        for p in obj.data.polygons:
            p.use_smooth = True
        if args.bake_pbr:
            fallback_preset = "carved_stone" if args.kind == "piece" else "forged_iron"
            obj.data.materials.clear()
            obj.data.materials.append(
                create_procedural_surface_material(fallback_preset, args.shader)
            )
            bake_procedural_pbr_maps(
                obj,
                args.out,
                args.name,
                preset=fallback_preset,
                size=args.bake_size,
                shader_softref=args.shader,
            )
        elif not obj.data.materials:
            obj.data.materials.append(create_valheim_material(args.shader))

    export_objects = [obj]
    creature_arm = None
    creature_actions = {}
    if args.rig_armor:
        arm_obj = create_valheim_humanoid_armature("Armature", include_attach_sockets=False)
        bind_armor_to_humanoid(obj, arm_obj)
        export_objects = [arm_obj, obj]
    elif args.rig_creature:
        creature_arm, creature_actions = fit_and_bind_quadruped(obj, "Armature")
        export_objects = [creature_arm, obj]

    if args.snappoints:
        snaps = add_piece_corner_snappoints(obj, parent=obj)
        export_objects.extend(snaps)

    fbx_path = os.path.join(args.out, f"{args.name}.fbx")
    obj_path = os.path.join(args.out, f"{args.name}.obj")
    preview_path = os.path.join(args.out, f"{args.name}_preview.png")

    has_arm = bool(args.rig_armor or args.rig_creature)
    export_valheim_fbx(
        fbx_path,
        objects=export_objects,
        include_armature=has_arm,
        bake_anim=bool(args.rig_creature),
        all_actions=bool(args.rig_creature),
    )
    export_valheim_obj(obj_path, objects=[obj])
    render_preview_sheet(
        preview_path,
        objects=[obj],
        tile_size=args.tile_size,
        pbr=True,
        show_back=bool(args.show_back or args.back_albedo or args.kind in ("armor", "creature")),
    )
    if creature_arm is not None:
        pose_path = os.path.join(args.out, f"{args.name}_poses.png")
        render_creature_pose_sheet(pose_path, creature_arm, obj, tile_size=args.tile_size)

    extra_assets = []
    if not args.no_icon:
        icon_path = os.path.join(args.out, f"{args.name}_icon.png")
        render_inventory_icon(
            icon_path,
            objects=[obj],
            size=args.icon_size,
            kind=args.kind,
            roll_deg=args.icon_roll,
        )
        extra_assets.append(f"{args.name}_icon.png")

    lod_files = {}
    if args.piece_lods:
        for suffix, ratio in (("Worn", 0.65), ("Broken", 0.40)):
            lod = generate_lod_copy(obj, f"{args.name}_{suffix}", decimate_ratio=ratio)
            lod_fbx = os.path.join(args.out, f"{args.name}_{suffix}.fbx")
            export_valheim_fbx(lod_fbx, objects=[lod])
            lod_files[suffix.lower()] = f"{args.name}_{suffix}.fbx"
            bpy.data.objects.remove(lod, do_unlink=True)

    bounds = compute_unity_bounds(obj)
    prefab_entry = {
        "name": args.name,
        "kind": args.kind,
        "fbxFile": f"{args.name}.fbx",
        "shaderSoftRef": args.shader,
        "collider": bounds,
        "includeTrail": args.kind == "weapon",
    }
    if lod_files:
        prefab_entry["lods"] = lod_files
    if args.rig_armor:
        prefab_entry["skinned"] = True
        prefab_entry["armorSlot"] = args.armor_slot
    elif args.rig_creature:
        prefab_entry["skinned"] = True

    anim_entries = [
        {
            "clipName": f"{args.name}_{aname}",
            "fbxFile": f"{args.name}.fbx",
            "rigType": "Generic",
            "loop": aname in ("Idle", "Walk", "Run"),
        }
        for aname in creature_actions
    ]

    write_build_manifest(
        args.out,
        bundle_name=args.mod.lower(),
        entries={"prefabs": [prefab_entry], "animations": anim_entries, "extraAssets": extra_assets},
    )


if __name__ == "__main__":
    main()
