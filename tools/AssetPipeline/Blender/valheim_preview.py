"""
Headless 4-View Studio Preview Renderer for Valheim Blender Assets.

Renders Front, Side, Top, and 3/4 Iso views via BLENDER_WORKBENCH and composites
them into a single 2x2 contact sheet PNG (`preview.png`) so agents can visually
inspect 3D silhouettes and proportions before compiling AssetBundles.
"""

import os
import sys
import math
import argparse
import tempfile
import numpy as np
import bpy
from mathutils import Vector, Quaternion


def _compute_mesh_bounds(objects):
    mesh_objs = [o for o in objects if o.type == "MESH"]
    if not mesh_objs:
        return Vector((0.0, 0.0, 0.5)), 1.0

    mins = Vector((float("inf"), float("inf"), float("inf")))
    maxs = Vector((float("-inf"), float("-inf"), float("-inf")))
    for obj in mesh_objs:
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            mins.x = min(mins.x, wc.x)
            mins.y = min(mins.y, wc.y)
            mins.z = min(mins.z, wc.z)
            maxs.x = max(maxs.x, wc.x)
            maxs.y = max(maxs.y, wc.y)
            maxs.z = max(maxs.z, wc.z)

    center = (mins + maxs) * 0.5
    radius = max(0.15, (maxs - mins).length * 0.5)
    return center, radius


def _look_at(cam_obj, target):
    direction = (target - cam_obj.location).normalized()
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def _setup_pbr_studio(scene, target, radius=1.0, world_strength=0.7):
    """Set up BLENDER_EEVEE + distance-scaled 3-point studio lighting."""
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 24
    if scene.world is None:
        scene.world = bpy.data.worlds.new("PreviewWorld")
    if hasattr(scene.world, "use_nodes") and not scene.world.use_nodes:
        scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background") if scene.world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.055, 0.075, 1.0)
        bg.inputs["Strength"].default_value = world_strength

    dist_scale = max(0.75, float(radius) * 1.65)
    energy_scale = dist_scale * dist_scale
    lights = []
    specs = [
        ("PreviewKey", (1.4, -1.6, 1.4), 95.0, (1.0, 0.94, 0.86)),
        ("PreviewFill", (-1.5, -1.2, 0.5), 45.0, (0.65, 0.80, 1.0)),
        ("PreviewRim", (0.2, 1.6, 1.1), 110.0, (0.55, 0.88, 1.0)),
    ]
    for name, off, energy, color in specs:
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy * energy_scale
        ld.color = color
        ld.size = 1.0 * dist_scale
        lo = bpy.data.objects.new(name, ld)
        lo.location = target + Vector(off) * dist_scale
        direction = (target - lo.location).normalized()
        lo.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lo)
        lights.append((lo, ld))
    return lights


def render_preview_sheet(out_png, objects=None, tile_size=384, pbr=False, show_back=False):
    """
    Render a 2x2 contact sheet (Top-Left: Front, Top-Right: Right,
    Bottom-Left: Top or Back when `show_back=True`, Bottom-Right: 3/4 Iso) into `out_png`.
    Set `pbr=True` to use BLENDER_EEVEE + 3-point studio lighting (ideal for textured assets).
    """
    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
    targets = objects if objects is not None else list(bpy.context.scene.objects)
    center, radius = _compute_mesh_bounds(targets)

    scene = bpy.context.scene
    temp_lights = []
    if pbr:
        temp_lights = _setup_pbr_studio(scene, center, radius=radius)
    else:
        scene.render.engine = "BLENDER_WORKBENCH"
        scene.display.shading.light = "STUDIO"
        scene.display.shading.color_type = "MATERIAL"
        scene.display.shading.show_specular_highlight = True
        scene.display.shading.show_cavity = True
        if scene.world is None:
            scene.world = bpy.data.worlds.new("PreviewWorld")
        scene.world.color = (0.11, 0.13, 0.16)

    scene.render.resolution_x = tile_size
    scene.render.resolution_y = tile_size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = radius * 2.6
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    prev_cam = scene.camera
    scene.camera = cam_obj

    dist = radius * 3.5
    views = [
        ("front", Vector((0.0, -dist, 0.0))),
        ("right", Vector((dist, 0.0, 0.0))),
        ("back", Vector((0.0, dist, 0.0))) if show_back else ("top", Vector((0.0, -0.01, dist))),
        ("iso", Vector((dist * 0.72, -dist * 0.72, dist * 0.55))),
    ]

    tiles = []
    with tempfile.TemporaryDirectory() as tmpdir:
        for idx, (label, offset) in enumerate(views):
            cam_obj.location = center + offset
            _look_at(cam_obj, center)
            tile_path = os.path.join(tmpdir, f"{idx}_{label}.png")
            scene.render.filepath = tile_path
            bpy.ops.render.render(write_still=True)

            img = bpy.data.images.load(tile_path)
            arr = np.array(img.pixels[:], dtype=np.float32).reshape((tile_size, tile_size, 4))
            tiles.append(arr)
            bpy.data.images.remove(img)

    # Restore camera & clean up temporary camera/light objects
    scene.camera = prev_cam
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)
    for lo, ld in temp_lights:
        bpy.data.objects.remove(lo, do_unlink=True)
        bpy.data.lights.remove(ld, do_unlink=True)

    _composite_2x2_sheet(tiles, tile_size, out_png)
    print(f"[valheim_preview] Saved 4-view preview sheet: {out_png}")
    return out_png


def _composite_2x2_sheet(tiles, tile_size, out_png):
    """Composite 4 RGBA numpy tile buffers into a 2x2 grid with slate dividers."""
    grid = np.zeros((tile_size * 2, tile_size * 2, 4), dtype=np.float32)
    grid[tile_size : tile_size * 2, 0:tile_size] = tiles[0]
    grid[tile_size : tile_size * 2, tile_size : tile_size * 2] = tiles[1]
    grid[0:tile_size, 0:tile_size] = tiles[2]
    grid[0:tile_size, tile_size : tile_size * 2] = tiles[3]

    divider = np.array([0.32, 0.42, 0.55, 1.0], dtype=np.float32)
    grid[tile_size - 1 : tile_size + 1, :] = divider
    grid[:, tile_size - 1 : tile_size + 1] = divider

    out_img = bpy.data.images.new("PreviewSheet", width=tile_size * 2, height=tile_size * 2, alpha=True)
    out_img.pixels.foreach_set(grid.ravel())
    out_img.filepath_raw = os.path.abspath(out_png)
    out_img.file_format = "PNG"
    out_img.save()
    bpy.data.images.remove(out_img)
    return out_png


def render_creature_pose_sheet(out_png, arm_obj, mesh_obj, tile_size=384):
    """
    Render a 2x2 pose-verification sheet evaluating the skinned creature across
    (1) Idle Rest, (2) Walk Stride, (3) Run Gallop, and (4) Attack1 Bite Lunge.
    """
    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
    center, radius = _compute_mesh_bounds([mesh_obj])
    scene = bpy.context.scene
    prev_cam = scene.camera
    prev_action = arm_obj.animation_data.action if arm_obj.animation_data else None
    prev_frame = scene.frame_current

    temp_lights = _setup_pbr_studio(scene, center, radius=radius, world_strength=0.65)
    scene.render.resolution_x = tile_size
    scene.render.resolution_y = tile_size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    cam_data = bpy.data.cameras.new("PoseCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = radius * 2.5
    cam_obj = bpy.data.objects.new("PoseCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    dist = max(2.0, radius * 3.8)
    cam_obj.location = center + Vector((-0.82, -0.52, 0.24)).normalized() * dist
    _look_at(cam_obj, center)

    pose_specs = [
        ("Idle", 1),
        ("Walk", 1),
        ("Run", 1),
        ("Attack1", 13),
    ]
    tiles = []
    try:
        with tempfile.TemporaryDirectory() as tmpdir:
            for idx, (act_name, frame) in enumerate(pose_specs):
                act = bpy.data.actions.get(act_name)
                if act and arm_obj.animation_data:
                    arm_obj.animation_data.action = act
                scene.frame_set(frame)
                bpy.context.view_layer.update()

                tile_path = os.path.join(tmpdir, f"pose_{idx}_{act_name}.png")
                scene.render.filepath = tile_path
                bpy.ops.render.render(write_still=True)

                img = bpy.data.images.load(tile_path)
                tiles.append(np.array(img.pixels[:], dtype=np.float32).reshape((tile_size, tile_size, 4)))
                bpy.data.images.remove(img)
    finally:
        if arm_obj.animation_data and prev_action:
            arm_obj.animation_data.action = prev_action
        scene.frame_set(prev_frame)
        scene.camera = prev_cam
        bpy.data.objects.remove(cam_obj, do_unlink=True)
        bpy.data.cameras.remove(cam_data, do_unlink=True)
        for lo, ld in temp_lights:
            bpy.data.objects.remove(lo, do_unlink=True)
            bpy.data.lights.remove(ld, do_unlink=True)

    _composite_2x2_sheet(tiles, tile_size, out_png)
    print(f"[valheim_preview] Saved 4-pose creature sheet: {out_png}")
    return out_png


ICON_CAMERA_PRESETS = {
    "weapon": (Vector((0.30, -0.93, 0.20)).normalized(), 35.0),
    "item": (Vector((0.32, -0.92, 0.22)).normalized(), 28.0),
    "armor": (Vector((0.36, -0.91, 0.16)).normalized(), 0.0),
    "shield": (Vector((0.40, -0.88, 0.24)).normalized(), 0.0),
    "piece": (Vector((0.55, -0.76, 0.34)).normalized(), 0.0),
    "creature": (Vector((0.52, -0.80, 0.28)).normalized(), 0.0),
    "generic": (Vector((0.46, -0.84, 0.28)).normalized(), 0.0),
}


def _compute_camera_plane_bounds(targets, cam_quat):
    """Project evaluated world-space vertices onto the camera plane for tight icon framing."""
    cam_right = cam_quat @ Vector((1.0, 0.0, 0.0))
    cam_up = cam_quat @ Vector((0.0, 1.0, 0.0))
    depsgraph = bpy.context.evaluated_depsgraph_get()

    min_u = min_v = float("inf")
    max_u = max_v = float("-inf")
    found = False
    for obj in targets:
        if obj.type != "MESH":
            continue
        eval_obj = obj.evaluated_get(depsgraph)
        mesh_eval = eval_obj.to_mesh()
        try:
            mw = eval_obj.matrix_world
            for v in mesh_eval.vertices:
                wp = mw @ v.co
                u = wp.dot(cam_right)
                v_coord = wp.dot(cam_up)
                min_u = min(min_u, u)
                max_u = max(max_u, u)
                min_v = min(min_v, v_coord)
                max_v = max(max_v, v_coord)
                found = True
        finally:
            eval_obj.to_mesh_clear()

    if not found:
        return 0.0, 0.0, 1.0, 1.0
    return (min_u + max_u) * 0.5, (min_v + max_v) * 0.5, max(0.05, max_u - min_u), max(0.05, max_v - min_v)


def render_inventory_icon(out_png, objects=None, size=128, kind="weapon", roll_deg=None, samples=24):
    """
    Render a tight, transparent-background RGBA Valheim inventory icon (`<Name>_icon.png`)
    using BLENDER_EEVEE studio + silhouette rim lighting and orthographic plane-projected framing.
    """
    out_abs = os.path.abspath(out_png)
    os.makedirs(os.path.dirname(out_abs), exist_ok=True)

    targets = [o for o in (objects if objects is not None else bpy.context.scene.objects) if o.type == "MESH"]
    if not targets:
        raise RuntimeError("No mesh objects available to render inventory icon.")

    center, radius = _compute_mesh_bounds(targets)
    offset_dir, preset_roll = ICON_CAMERA_PRESETS.get(kind, ICON_CAMERA_PRESETS["generic"])
    final_roll = preset_roll if roll_deg is None else float(roll_deg)

    cam_quat = (-offset_dir).normalized().to_track_quat("-Z", "Y")
    if abs(final_roll) > 1e-4:
        cam_quat = cam_quat @ Quaternion((0.0, 0.0, 1.0), math.radians(final_roll))

    u0, v0, span_u, span_v = _compute_camera_plane_bounds(targets, cam_quat)
    cam_right = cam_quat @ Vector((1.0, 0.0, 0.0))
    cam_up = cam_quat @ Vector((0.0, 1.0, 0.0))
    icon_center = center + cam_right * (u0 - center.dot(cam_right)) + cam_up * (v0 - center.dot(cam_up))

    scene = bpy.context.scene
    prev_cam = scene.camera
    prev_engine = scene.render.engine
    prev_film = scene.render.film_transparent
    prev_res_x = scene.render.resolution_x
    prev_res_y = scene.render.resolution_y
    prev_pct = scene.render.resolution_percentage
    prev_fmt = scene.render.image_settings.file_format
    prev_mode = scene.render.image_settings.color_mode
    prev_depth = scene.render.image_settings.color_depth
    prev_path = scene.render.filepath

    temp_lights = []
    cam_data = bpy.data.cameras.new("IconCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = max(span_u, span_v) * 1.14
    cam_data.clip_start = 0.01
    cam_data.clip_end = max(50.0, radius * 20.0)
    cam_obj = bpy.data.objects.new("IconCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)

    try:
        temp_lights = _setup_pbr_studio(scene, icon_center, radius=radius, world_strength=0.45)
        scene.eevee.taa_render_samples = samples
        scene.render.film_transparent = True
        scene.render.resolution_x = int(size)
        scene.render.resolution_y = int(size)
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"
        scene.render.image_settings.color_mode = "RGBA"
        scene.render.image_settings.color_depth = "8"

        cam_obj.location = icon_center + offset_dir * max(2.5, radius * 4.5)
        cam_obj.rotation_euler = cam_quat.to_euler()
        scene.camera = cam_obj
        scene.render.filepath = out_abs
        bpy.ops.render.render(write_still=True)
    finally:
        scene.camera = prev_cam
        scene.render.engine = prev_engine
        scene.render.film_transparent = prev_film
        scene.render.resolution_x = prev_res_x
        scene.render.resolution_y = prev_res_y
        scene.render.resolution_percentage = prev_pct
        scene.render.image_settings.file_format = prev_fmt
        scene.render.image_settings.color_mode = prev_mode
        scene.render.image_settings.color_depth = prev_depth
        scene.render.filepath = prev_path
        bpy.data.objects.remove(cam_obj, do_unlink=True)
        bpy.data.cameras.remove(cam_data, do_unlink=True)
        for lo, ld in temp_lights:
            bpy.data.objects.remove(lo, do_unlink=True)
            bpy.data.lights.remove(ld, do_unlink=True)

    print(f"[valheim_preview] Saved {size}x{size} transparent inventory icon: {out_abs}")
    return out_abs


def _standalone_cli():
    SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
    if SCRIPT_DIR not in sys.path:
        sys.path.insert(0, SCRIPT_DIR)
    from valheim_rig import clear_scene
    from valheim_presets import create_valheim_material

    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Standalone Valheim transparent icon renderer.")
    p.add_argument("--input", required=True, help="Input finished .fbx/.obj/.glb path")
    p.add_argument("--out", required=True, help="Output _icon.png path")
    p.add_argument("--kind", default="weapon", choices=list(ICON_CAMERA_PRESETS.keys()))
    p.add_argument("--size", type=int, default=128)
    p.add_argument("--roll", type=float, default=None, help="Optional camera roll degrees")
    p.add_argument("--shader", default="Creature")
    p.add_argument("--albedo", default=None)
    p.add_argument("--normal", default=None)
    p.add_argument("--metallic", default=None)
    p.add_argument("--roughness", default=None)
    p.add_argument("--emission", default=None)
    p.add_argument("--emission-strength", type=float, default=2.8)
    args = p.parse_args(argv)

    clear_scene()
    ext = os.path.splitext(args.input)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=args.input)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=args.input)
    elif ext == ".obj":
        bpy.ops.wm.obj_import(filepath=args.input)
    else:
        raise ValueError(f"Unsupported input extension: {ext}")

    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError(f"No mesh found in {args.input}")

    if args.albedo:
        mat = create_valheim_material(
            shader_softref=args.shader,
            material_name=f"JVLmock_{args.shader}_Icon",
            albedo_path=args.albedo,
            normal_path=args.normal,
            metallic_path=args.metallic,
            roughness_path=args.roughness,
            emission_path=args.emission,
            normal_strength=0.95,
            emission_strength=args.emission_strength if args.emission else 0.0,
        )
        for m in meshes:
            m.data.materials.clear()
            m.data.materials.append(mat)

    render_inventory_icon(args.out, objects=meshes, size=args.size, kind=args.kind, roll_deg=args.roll)


if __name__ == "__main__":
    _standalone_cli()
