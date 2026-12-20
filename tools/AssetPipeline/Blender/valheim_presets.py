"""
Valheim Blender Modeling, Material, LOD, Collider & SnapPoint Presets.

Provides reusable headless `bpy` primitives for building Valheim-ready
weapons, tools, armor, and build pieces without manual Blender GUI work.
"""

import os
import json
import math
import bpy
import bmesh
from mathutils import Vector


def ensure_clean_mesh(obj, auto_uv=True, smooth_angle_deg=38.0):
    """Apply scale/rotation, recalculate normals outside, and unwrap UVs."""
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.update_edit_mesh(obj.data)

    if auto_uv:
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math_rad(smooth_angle_deg), island_margin=0.02)

    bpy.ops.object.mode_set(mode="OBJECT")

    # Set smooth shading on faces where appropriate
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def math_rad(deg):
    return math.radians(deg)


def split_sharp_edges(bm, angle_deg=35.0):
    """Split edges sharper than `angle_deg` inside `bm` so smooth faces stay clean post-join."""
    thresh = math.radians(angle_deg)
    sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > thresh]
    if sharp:
        bmesh.ops.split_edges(bm, edges=sharp)
    return len(sharp)


def unwrap_cylindrical_quadrant(bm, u0, v0, u1, v1, seam_tol=0.5):
    """
    UV-unwrap a Z-aligned cylindrical mesh into quadrant [u0..u1, v0..v1] without
    360-degree seam wrap smearing on faces crossing the +/-pi boundary.
    """
    uv_layer = bm.loops.layers.uv.verify()
    zs = [v.co.z for v in bm.verts] or [0.0]
    min_z, max_z = min(zs), max(zs)
    dz = max(1e-4, max_z - min_z)

    for face in bm.faces:
        raw_t = [((math.atan2(lp.vert.co.y, lp.vert.co.x) + math.pi) / (2.0 * math.pi)) for lp in face.loops]
        crosses_seam = (max(raw_t) - min(raw_t)) > seam_tol
        for lp, t in zip(face.loops, raw_t):
            if crosses_seam and t < 0.25:
                t = 1.0
            vz = (lp.vert.co.z - min_z) / dz
            lp[uv_layer].uv = (u0 + t * (u1 - u0), v0 + vz * (v1 - v0))


def unwrap_blade_quadrant(
    bm,
    u0,
    v0,
    u1,
    v1,
    edge_axis="x",
    bevel_coord=None,
    bevel_u=0.72,
):
    """
    Assign non-stretching multi-island UVs inside blade quadrant [u0..u1, v0..v1]:
      - Cheek faces (broad sides) map spine..bevel_coord onto [u0 .. bevel_u_uv]
        and bevel_coord..edge onto [bevel_u_uv .. u1], snapping the grind line directly
        to the 3D bevel shoulder.
      - Poll, spine, and bottom beard rim faces map strictly into forged-iron margin
        [u0 .. u0 + 0.28*(u1-u0)] so edge highlights never smear onto narrow rims.
    `edge_axis`: '+x'/'x' when edge points along +X (Valheim attach parity), or '-y'/'y' for -Y.
    """
    uv_layer = bm.loops.layers.uv.verify()
    zs = [v.co.z for v in bm.verts] or [0.0]
    min_z, max_z = min(zs), max(zs)
    dz = max(1e-4, max_z - min_z)

    axis = edge_axis.lower().lstrip("+-")
    sign = -1.0 if edge_axis.startswith("-") else 1.0
    vals = [(getattr(v.co, axis) * sign) for v in bm.verts] or [0.0]
    min_e, max_e = min(vals), max(vals)
    de = max(1e-4, max_e - min_e)

    bevel_signed = (bevel_coord * sign) if bevel_coord is not None else (min_e + bevel_u * de)
    b_lo = max(1e-4, bevel_signed - min_e)
    b_hi = max(1e-4, max_e - bevel_signed)

    # Cheek normal lies orthogonal to edge axis & Z
    flat_idx = 1 if axis == "x" else 0
    for face in bm.faces:
        is_cheek = abs(face.normal[flat_idx]) >= 0.45
        for lp in face.loops:
            co = lp.vert.co
            e_val = getattr(co, axis) * sign
            vz = (co.z - min_z) / dz
            if not is_cheek:
                # Narrow poll/top/bottom rim -> forged iron region only
                t_rim = 0.05 + 0.20 * ((e_val - min_e) / de)
                u = u0 + t_rim * (u1 - u0)
                v = v0 + vz * (v1 - v0)
            else:
                if e_val <= bevel_signed:
                    t_local = ((e_val - min_e) / b_lo) * bevel_u
                else:
                    t_local = bevel_u + ((e_val - bevel_signed) / b_hi) * (1.0 - bevel_u)
                u = u0 + max(0.0, min(1.0, t_local)) * (u1 - u0)
                v = v0 + vz * (v1 - v0)
            lp[uv_layer].uv = (u, v)


SURFACE_PRESETS = {
    "forged_iron": {
        "base": (0.16, 0.17, 0.19, 1.0),
        "edge": (0.48, 0.50, 0.54, 1.0),
        "metallic": 0.88,
        "roughness": 0.42,
        "bump": 0.25,
        "noise_scale": 14.0,
    },
    "dark_steel": {
        "base": (0.10, 0.11, 0.13, 1.0),
        "edge": (0.40, 0.44, 0.48, 1.0),
        "metallic": 0.92,
        "roughness": 0.32,
        "bump": 0.18,
        "noise_scale": 16.0,
    },
    "silver_runic": {
        "base": (0.56, 0.60, 0.66, 1.0),
        "edge": (0.85, 0.90, 0.96, 1.0),
        "metallic": 0.95,
        "roughness": 0.24,
        "bump": 0.15,
        "noise_scale": 18.0,
    },
    "bronze": {
        "base": (0.46, 0.29, 0.13, 1.0),
        "edge": (0.76, 0.56, 0.28, 1.0),
        "metallic": 0.90,
        "roughness": 0.34,
        "bump": 0.22,
        "noise_scale": 14.0,
    },
    "carved_stone": {
        "base": (0.24, 0.25, 0.26, 1.0),
        "edge": (0.44, 0.45, 0.44, 1.0),
        "metallic": 0.0,
        "roughness": 0.86,
        "bump": 0.48,
        "noise_scale": 9.0,
    },
    "hardwood": {
        "base": (0.22, 0.13, 0.07, 1.0),
        "edge": (0.36, 0.24, 0.14, 1.0),
        "metallic": 0.0,
        "roughness": 0.74,
        "bump": 0.32,
        "noise_scale": 18.0,
    },
    "leather": {
        "base": (0.19, 0.11, 0.06, 1.0),
        "edge": (0.34, 0.22, 0.13, 1.0),
        "metallic": 0.0,
        "roughness": 0.68,
        "bump": 0.28,
        "noise_scale": 22.0,
    },
    "bone": {
        "base": (0.64, 0.59, 0.48, 1.0),
        "edge": (0.78, 0.74, 0.64, 1.0),
        "metallic": 0.0,
        "roughness": 0.62,
        "bump": 0.24,
        "noise_scale": 15.0,
    },
}


def create_procedural_surface_material(preset="forged_iron", shader_softref="Creature", material_name=None):
    """
    Create a 360-degree curvature-aware (`Geometry.Pointiness`) & procedural noise
    Blender PBR material with edge-wear highlights and micro-bump for bulky props,
    shields, helmets, armor, and build pieces.
    """
    cfg = SURFACE_PRESETS.get(preset, SURFACE_PRESETS["forged_iron"])
    mat_name = material_name or f"JVLmock_{shader_softref}_{preset}"
    mat = bpy.data.materials.new(name=mat_name)
    mat.diffuse_color = cfg["base"]
    if hasattr(mat, "use_nodes") and not mat.use_nodes:
        mat.use_nodes = True

    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF") or nodes.new("ShaderNodeBsdfPrincipled")

    geom = nodes.new("ShaderNodeNewGeometry")
    tex_coord = nodes.new("ShaderNodeTexCoord")

    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = cfg["noise_scale"]
    noise.inputs["Detail"].default_value = 6.0
    noise.inputs["Roughness"].default_value = 0.62
    links.new(tex_coord.outputs["Object"], noise.inputs["Vector"])

    def _sock(sockets, name, stype):
        for s in sockets:
            if s.name == name and s.type == stype:
                return s
        return sockets[name]

    # Combine Pointiness edge-wear with noise variation cleanly
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.46
    ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
    ramp.color_ramp.elements[1].position = 0.58
    ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    links.new(geom.outputs["Pointiness"], ramp.inputs["Fac"])

    mix_mask = nodes.new("ShaderNodeMix")
    mix_mask.data_type = "FLOAT"
    _sock(mix_mask.inputs, "Factor", "VALUE").default_value = 0.45
    links.new(ramp.outputs["Color"], _sock(mix_mask.inputs, "A", "VALUE"))
    links.new(noise.outputs["Fac"], _sock(mix_mask.inputs, "B", "VALUE"))

    color_mix = nodes.new("ShaderNodeMix")
    color_mix.data_type = "RGBA"
    _sock(color_mix.inputs, "A", "RGBA").default_value = cfg["base"]
    _sock(color_mix.inputs, "B", "RGBA").default_value = cfg["edge"]
    links.new(_sock(mix_mask.outputs, "Result", "VALUE"), _sock(color_mix.inputs, "Factor", "VALUE"))
    links.new(_sock(color_mix.outputs, "Result", "RGBA"), bsdf.inputs["Base Color"])

    rough_map = nodes.new("ShaderNodeMapRange")
    rough_map.inputs["From Min"].default_value = 0.0
    rough_map.inputs["From Max"].default_value = 1.0
    r_base = cfg["roughness"]
    rough_map.inputs["To Min"].default_value = min(0.95, r_base + 0.14)
    rough_map.inputs["To Max"].default_value = max(0.10, r_base - 0.14)
    links.new(_sock(mix_mask.outputs, "Result", "VALUE"), rough_map.inputs["Value"])
    links.new(rough_map.outputs["Result"], bsdf.inputs["Roughness"])

    bsdf.inputs["Metallic"].default_value = cfg["metallic"]

    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = cfg["bump"]
    bump.inputs["Distance"].default_value = 0.012
    links.new(noise.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def bake_procedural_pbr_maps(obj, out_dir, prefix, preset="forged_iron", size=512, shader_softref="Creature"):
    """
    Bake the active procedural node material on `obj` (must already have UV coords)
    into synchronized 6-map Valheim PBR PNGs (`_albedo`, `_normal`, `_metallic`,
    `_roughness`, `_metallic_smoothness`, `_emission`) using headless Cycles CPU bake,
    then replace the procedural material with a clean image-backed PBR material.
    """
    import numpy as np

    os.makedirs(out_dir, exist_ok=True)
    if not obj.data.materials:
        assign_material(obj, create_procedural_surface_material(preset, shader_softref))

    mat = obj.data.materials[0]
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links

    scene = bpy.context.scene
    prev_engine = scene.render.engine
    prev_samples = getattr(scene.cycles, "samples", 16) if hasattr(scene, "cycles") else 16

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 8
    scene.cycles.use_adaptive_sampling = False
    scene.render.bake.margin = 8

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    def _run_bake(bake_type, img_name, colorspace):
        img = bpy.data.images.new(img_name, width=size, height=size, alpha=False)
        img.colorspace_settings.name = colorspace
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = img
        for n in nodes:
            n.select = False
        tex.select = True
        nodes.active = tex
        bpy.ops.object.bake(type=bake_type)
        out_path = os.path.join(out_dir, f"{img_name}.png")
        img.filepath_raw = out_path
        img.file_format = "PNG"
        img.save()
        return img, out_path

    # Bake unlit sRGB Albedo via temporary Emission shader so Metallic > 0 never darkens DIFFUSE pass
    bsdf = nodes.get("Principled BSDF")
    mat_out = next((n for n in nodes if n.type == "OUTPUT_MATERIAL"), None)
    base_links = list(bsdf.inputs["Base Color"].links) if bsdf else []
    if bsdf and mat_out and base_links:
        emit = nodes.new("ShaderNodeEmission")
        links.new(base_links[0].from_socket, emit.inputs["Color"])
        prev_surf_links = list(mat_out.inputs["Surface"].links)
        for l in prev_surf_links:
            links.remove(l)
        links.new(emit.outputs["Emission"], mat_out.inputs["Surface"])
        albedo_img, albedo_path = _run_bake("EMIT", f"{prefix}_albedo", "sRGB")
        for l in list(mat_out.inputs["Surface"].links):
            links.remove(l)
        links.new(bsdf.outputs["BSDF"], mat_out.inputs["Surface"])
    else:
        scene.render.bake.use_pass_direct = False
        scene.render.bake.use_pass_indirect = False
        scene.render.bake.use_pass_color = True
        albedo_img, albedo_path = _run_bake("DIFFUSE", f"{prefix}_albedo", "sRGB")

    rough_img, rough_path = _run_bake("ROUGHNESS", f"{prefix}_roughness", "Non-Color")
    norm_img, normal_path = _run_bake("NORMAL", f"{prefix}_normal", "Non-Color")

    # Derive flat/preset metallic PNG and packed RGBA metallic_smoothness PNG cleanly
    met_val = float(SURFACE_PRESETS.get(preset, SURFACE_PRESETS["forged_iron"])["metallic"])
    px_r = np.empty(size * size * rough_img.channels, dtype=np.float32)
    rough_img.pixels.foreach_get(px_r)
    rough_arr = px_r.reshape(size, size, rough_img.channels)[:, :, 0]
    smooth_arr = np.clip(1.0 - rough_arr, 0.0, 1.0)

    met_img = bpy.data.images.new(f"{prefix}_metallic", width=size, height=size, alpha=False)
    met_img.colorspace_settings.name = "Non-Color"
    met_px = np.full((size, size, 4), 1.0, dtype=np.float32)
    met_px[:, :, :3] = met_val
    met_img.pixels.foreach_set(met_px.ravel())
    met_path = os.path.join(out_dir, f"{prefix}_metallic.png")
    met_img.filepath_raw = met_path
    met_img.file_format = "PNG"
    met_img.save()

    ms_img = bpy.data.images.new(f"{prefix}_metallic_smoothness", width=size, height=size, alpha=True)
    ms_img.colorspace_settings.name = "Non-Color"
    ms_px = np.zeros((size, size, 4), dtype=np.float32)
    ms_px[:, :, 0] = met_val
    ms_px[:, :, 1] = met_val
    ms_px[:, :, 2] = met_val
    ms_px[:, :, 3] = smooth_arr
    ms_img.pixels.foreach_set(ms_px.ravel())
    ms_path = os.path.join(out_dir, f"{prefix}_metallic_smoothness.png")
    ms_img.filepath_raw = ms_path
    ms_img.file_format = "PNG"
    ms_img.save()

    scene.render.engine = prev_engine
    if hasattr(scene, "cycles"):
        scene.cycles.samples = prev_samples

    baked_mat = create_valheim_material(
        shader_softref=shader_softref,
        material_name=f"JVLmock_{shader_softref}_{prefix}",
        albedo_path=albedo_path,
        normal_path=normal_path,
        metallic_path=met_path,
        roughness_path=rough_path,
    )
    assign_material(obj, baked_mat)
    print(f"[valheim_presets] Baked {size}x{size} PBR atlas for '{prefix}' ({preset})")
    return {
        "albedo": albedo_path,
        "normal": normal_path,
        "metallic": met_path,
        "roughness": rough_path,
        "metallic_smoothness": ms_path,
    }


def _assign_planar_uv(mesh_data, uv_layer_name, axis_u="x", flip_u=False, pad=0.025):
    """Write bounding-box orthographic (U_axis, Z) UV projection into named UV layer."""
    uv_layer = mesh_data.uv_layers.get(uv_layer_name) or mesh_data.uv_layers.new(name=uv_layer_name)
    mesh_data.uv_layers.active = uv_layer

    bm = bmesh.new()
    bm.from_mesh(mesh_data)
    uv_bm = bm.loops.layers.uv.get(uv_layer_name) or bm.loops.layers.uv.verify()

    us = [(v.co.y if axis_u == "y" else v.co.x) for v in bm.verts] or [0.0]
    zs = [v.co.z for v in bm.verts] or [0.0]
    min_u, max_u = min(us), max(us)
    min_z, max_z = min(zs), max(zs)
    du = max(1e-4, max_u - min_u)
    dz = max(1e-4, max_z - min_z)
    span = 1.0 - 2.0 * pad

    for face in bm.faces:
        for lp in face.loops:
            coord_u = lp.vert.co.y if axis_u == "y" else lp.vert.co.x
            nu = (coord_u - min_u) / du
            if flip_u:
                nu = 1.0 - nu
            u = pad + nu * span
            v = pad + ((lp.vert.co.z - min_z) / dz) * span
            lp[uv_bm].uv = (max(pad, min(1.0 - pad, u)), max(pad, min(1.0 - pad, v)))

    bm.to_mesh(mesh_data)
    bm.free()


def bake_multiview_pbr_atlas(
    obj,
    out_dir,
    prefix,
    front_maps,
    back_maps=None,
    flip_front_u=False,
    flip_back_u=True,
    proj_axis="y",
    size=1024,
    shader_softref="Creature",
    emission_strength=2.6,
):
    """
    Combine two opposite orthographic concept PBR maps using surface-normal blending
    + 3D grazing-rim grain breakup, and bake ALL 6 channels onto one non-overlapping
    Smart-UV texture atlas via Cycles.

    - `proj_axis="y"` (armor/props): projects `(X, Z)` along Front `-Y` / Back `+Y`.
    - `proj_axis="x"` (quadruped creatures): projects `(Y, Z)` along Left `+X` / Right `-X`.
    """
    import numpy as np

    os.makedirs(out_dir, exist_ok=True)
    back_maps = back_maps or {}

    # 1. Author projection UV layers plus final non-overlapping SmartAtlas
    for existing in list(obj.data.uv_layers):
        obj.data.uv_layers.remove(existing)

    u_axis = "y" if proj_axis == "x" else "x"
    _assign_planar_uv(obj.data, "ProjFront", axis_u=u_axis, flip_u=flip_front_u)
    _assign_planar_uv(obj.data, "ProjBack", axis_u=u_axis, flip_u=flip_back_u)

    smart_uv = obj.data.uv_layers.new(name="SmartAtlas")
    obj.data.uv_layers.active = smart_uv
    smart_uv.active_render = True

    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(
        angle_limit=math.radians(82.0 if proj_axis == "x" else 66.0),
        island_margin=0.008 if proj_axis == "x" else 0.015,
    )
    bpy.ops.object.mode_set(mode="OBJECT")

    scene = bpy.context.scene
    prev_engine = scene.render.engine
    prev_samples = getattr(scene.cycles, "samples", 16) if hasattr(scene, "cycles") else 16
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 8
    scene.cycles.use_adaptive_sampling = False
    scene.render.bake.margin = 10

    def _sock(sockets, name, stype):
        for s in sockets:
            if s.name == name and s.type == stype:
                return s
        return sockets[name]

    def _make_bake_mat():
        mat = bpy.data.materials.new(name="_MultiViewBakeTmp")
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        nodes.clear()
        out_n = nodes.new("ShaderNodeOutputMaterial")
        tc = nodes.new("ShaderNodeTexCoord")
        sep = nodes.new("ShaderNodeSeparateXYZ")
        links.new(tc.outputs["Normal"], sep.inputs["Vector"])

        # Object-space split normal: Y (-Y Front -> +Y Back) or X (+X Left -> -X Right)
        split_ch = "X" if proj_axis == "x" else "Y"
        mr = nodes.new("ShaderNodeMapRange")
        mr.clamp = True
        mr.inputs["From Min"].default_value = -0.18
        mr.inputs["From Max"].default_value = 0.18
        mr.inputs["To Min"].default_value = 1.0 if proj_axis == "x" else 0.0
        mr.inputs["To Max"].default_value = 0.0 if proj_axis == "x" else 1.0
        links.new(sep.outputs[split_ch], mr.inputs["Value"])

        # Grazing weight peaks on dorsal/belly edges perpendicular to projection axis
        abs_n = nodes.new("ShaderNodeMath")
        abs_n.operation = "ABSOLUTE"
        links.new(sep.outputs[split_ch], abs_n.inputs[0])
        graz = nodes.new("ShaderNodeMapRange")
        graz.clamp = True
        graz.inputs["From Min"].default_value = 0.0
        graz.inputs["From Max"].default_value = 0.30
        graz.inputs["To Min"].default_value = 1.0
        graz.inputs["To Max"].default_value = 0.0
        links.new(abs_n.outputs["Value"], graz.inputs["Value"])

        uv_f = nodes.new("ShaderNodeUVMap")
        uv_f.uv_map = "ProjFront"
        uv_b = nodes.new("ShaderNodeUVMap")
        uv_b.uv_map = "ProjBack"
        return mat, nodes, links, out_n, tc, mr.outputs["Result"], graz.outputs["Result"], uv_f.outputs["UV"], uv_b.outputs["UV"]

    def _tex_or_val(nodes, links, uv_out, path, colorspace, fallback_rgba):
        if path and os.path.exists(path):
            t = nodes.new("ShaderNodeTexImage")
            t.image = bpy.data.images.load(path, check_existing=True)
            t.image.colorspace_settings.name = colorspace
            t.extension = "EXTEND"
            links.new(uv_out, t.inputs["Vector"])
            return t.outputs["Color"]
        v = nodes.new("ShaderNodeRGB")
        v.outputs[0].default_value = fallback_rgba
        return v.outputs[0]

    def _bake_img(nodes, name, colorspace):
        img = bpy.data.images.new(name, width=size, height=size, alpha=False)
        img.colorspace_settings.name = colorspace
        tgt = nodes.new("ShaderNodeTexImage")
        tgt.image = img
        for n in nodes:
            n.select = False
        tgt.select = True
        nodes.active = tgt
        bpy.ops.object.bake(type="EMIT")
        out_path = os.path.join(out_dir, f"{name}.png")
        img.filepath_raw = out_path
        img.file_format = "PNG"
        img.save()
        return img, out_path

    def _bake_scalar_or_color(key, out_suffix, colorspace, fallback_rgba, add_grazing_grain=False):
        mat, nodes, links, out_n, tc, w_back, w_graz, uv_f, uv_b = _make_bake_mat()
        f_path = front_maps.get(key)
        b_path = back_maps.get(key) or (None if (key == "emission" and proj_axis == "y") else f_path)
        s_f = _tex_or_val(nodes, links, uv_f, f_path, colorspace, fallback_rgba)
        s_b = _tex_or_val(nodes, links, uv_b, b_path, colorspace, (0.0, 0.0, 0.0, 1.0) if key == "emission" else fallback_rgba)

        mix = nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        links.new(w_back, _sock(mix.inputs, "Factor", "VALUE"))
        links.new(s_f, _sock(mix.inputs, "A", "RGBA"))
        links.new(s_b, _sock(mix.inputs, "B", "RGBA"))
        out_col = _sock(mix.outputs, "Result", "RGBA")

        if add_grazing_grain:
            # Break horizontal rim stretching on steep side/top edges while preserving local material hue
            noise = nodes.new("ShaderNodeTexNoise")
            noise.inputs["Scale"].default_value = 34.0
            noise.inputs["Detail"].default_value = 6.0
            links.new(tc.outputs["Object"], noise.inputs["Vector"])

            g_gain = nodes.new("ShaderNodeMapRange")
            g_gain.inputs["From Min"].default_value = 0.0
            g_gain.inputs["From Max"].default_value = 1.0
            g_gain.inputs["To Min"].default_value = 0.78
            g_gain.inputs["To Max"].default_value = 1.24
            links.new(noise.outputs["Fac"], g_gain.inputs["Value"])

            tint = nodes.new("ShaderNodeMix")
            tint.data_type = "RGBA"
            tint.blend_type = "MULTIPLY"
            links.new(w_graz, _sock(tint.inputs, "Factor", "VALUE"))
            links.new(out_col, _sock(tint.inputs, "A", "RGBA"))
            links.new(g_gain.outputs["Result"], _sock(tint.inputs, "B", "RGBA"))
            out_col = _sock(tint.outputs, "Result", "RGBA")

        emit = nodes.new("ShaderNodeEmission")
        links.new(out_col, emit.inputs["Color"])
        links.new(emit.outputs["Emission"], out_n.inputs["Surface"])

        assign_material(obj, mat)
        img, path = _bake_img(nodes, f"{prefix}_{out_suffix}", colorspace)
        bpy.data.materials.remove(mat)
        return img, path

    albedo_img, albedo_path = _bake_scalar_or_color("albedo", "albedo", "sRGB", (0.5, 0.5, 0.5, 1.0), add_grazing_grain=True)
    met_img, met_path = _bake_scalar_or_color("metallic", "metallic", "Non-Color", (0.15, 0.15, 0.15, 1.0))
    rough_img, rough_path = _bake_scalar_or_color("roughness", "roughness", "Non-Color", (0.55, 0.55, 0.55, 1.0))

    emit_path = None
    if front_maps.get("emission") or back_maps.get("emission"):
        _, emit_path = _bake_scalar_or_color("emission", "emission", "sRGB", (0.0, 0.0, 0.0, 1.0))

    # Bake Normal map by transforming ProjFront / ProjBack tangent-space normals cleanly into SmartAtlas space
    mat_n, nodes_n, links_n, out_nn, tc_n, w_back_n, w_graz_n, uv_fn, uv_bn = _make_bake_mat()
    bsdf_n = nodes_n.new("ShaderNodeBsdfPrincipled")
    fn_col = _tex_or_val(nodes_n, links_n, uv_fn, front_maps.get("normal"), "Non-Color", (0.5, 0.5, 1.0, 1.0))
    bn_col = _tex_or_val(nodes_n, links_n, uv_bn, back_maps.get("normal") or front_maps.get("normal"), "Non-Color", (0.5, 0.5, 1.0, 1.0))

    nf = nodes_n.new("ShaderNodeNormalMap")
    nf.uv_map = "ProjFront"
    nf.inputs["Strength"].default_value = 0.95
    links_n.new(fn_col, nf.inputs["Color"])

    nb = nodes_n.new("ShaderNodeNormalMap")
    nb.uv_map = "ProjBack"
    nb.inputs["Strength"].default_value = 0.95
    links_n.new(bn_col, nb.inputs["Color"])

    nmix = nodes_n.new("ShaderNodeMix")
    nmix.data_type = "VECTOR"
    links_n.new(w_back_n, _sock(nmix.inputs, "Factor", "VALUE"))
    links_n.new(nf.outputs["Normal"], _sock(nmix.inputs, "A", "VECTOR"))
    links_n.new(nb.outputs["Normal"], _sock(nmix.inputs, "B", "VECTOR"))

    links_n.new(_sock(nmix.outputs, "Result", "VECTOR"), bsdf_n.inputs["Normal"])
    links_n.new(bsdf_n.outputs["BSDF"], out_nn.inputs["Surface"])
    assign_material(obj, mat_n)

    norm_img = bpy.data.images.new(f"{prefix}_normal", width=size, height=size, alpha=False)
    norm_img.colorspace_settings.name = "Non-Color"
    tgt_n = nodes_n.new("ShaderNodeTexImage")
    tgt_n.image = norm_img
    for n in nodes_n:
        n.select = False
    tgt_n.select = True
    nodes_n.active = tgt_n
    bpy.ops.object.bake(type="NORMAL")
    normal_path = os.path.join(out_dir, f"{prefix}_normal.png")
    norm_img.filepath_raw = normal_path
    norm_img.file_format = "PNG"
    norm_img.save()
    bpy.data.materials.remove(mat_n)

    # Pack Metallic-Smoothness RGBA (R=Metallic, A=1-Roughness) for Unity Custom/Creature
    px_m = np.empty(size * size * met_img.channels, dtype=np.float32)
    met_img.pixels.foreach_get(px_m)
    m_arr = px_m.reshape(size, size, met_img.channels)[:, :, 0]

    px_r = np.empty(size * size * rough_img.channels, dtype=np.float32)
    rough_img.pixels.foreach_get(px_r)
    r_arr = px_r.reshape(size, size, rough_img.channels)[:, :, 0]

    ms_img = bpy.data.images.new(f"{prefix}_metallic_smoothness", width=size, height=size, alpha=True)
    ms_img.colorspace_settings.name = "Non-Color"
    ms_px = np.zeros((size, size, 4), dtype=np.float32)
    ms_px[:, :, 0] = m_arr
    ms_px[:, :, 1] = m_arr
    ms_px[:, :, 2] = m_arr
    ms_px[:, :, 3] = np.clip(1.0 - r_arr, 0.0, 1.0)
    ms_img.pixels.foreach_set(ms_px.ravel())
    ms_path = os.path.join(out_dir, f"{prefix}_metallic_smoothness.png")
    ms_img.filepath_raw = ms_path
    ms_img.file_format = "PNG"
    ms_img.save()

    # Remove temporary projection UVs so exported asset holds a single clean SmartAtlas UV channel
    for tmp_uv in ("ProjFront", "ProjBack"):
        layer = obj.data.uv_layers.get(tmp_uv)
        if layer:
            obj.data.uv_layers.remove(layer)

    scene.render.engine = prev_engine
    if hasattr(scene, "cycles"):
        scene.cycles.samples = prev_samples

    baked_mat = create_valheim_material(
        shader_softref=shader_softref,
        material_name=f"JVLmock_{shader_softref}_{prefix}",
        albedo_path=albedo_path,
        normal_path=normal_path,
        metallic_path=met_path,
        roughness_path=rough_path,
        emission_path=emit_path,
        normal_strength=0.95,
        emission_strength=emission_strength if emit_path else 0.0,
    )
    assign_material(obj, baked_mat)
    print(f"[valheim_presets] Baked {size}x{size} multiview SmartAtlas PBR maps for '{prefix}'")
    return {
        "albedo": albedo_path,
        "normal": normal_path,
        "metallic": met_path,
        "roughness": rough_path,
        "metallic_smoothness": ms_path,
        "emission": emit_path,
    }


def create_valheim_material(
    shader_softref="Creature",
    material_name=None,
    albedo_path=None,
    normal_path=None,
    metallic_path=None,
    roughness_path=None,
    emission_path=None,
    base_color=(0.75, 0.75, 0.75, 1.0),
    metallic=0.1,
    roughness=0.55,
    normal_strength=1.0,
    emission_color=None,
    emission_strength=1.0,
):
    """
    Create a Blender material named `JVLmock_<shader_softref>` (or custom name)
    wired with full PBR texture maps so EEVEE previews match Unity AssetBundles.
    """
    mat_name = material_name or f"JVLmock_{shader_softref}"
    mat = bpy.data.materials.new(name=mat_name)
    mat.diffuse_color = base_color
    if hasattr(mat, "use_nodes") and not mat.use_nodes:
        mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links

    bsdf = nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = nodes.new("ShaderNodeBsdfPrincipled")

    bsdf.inputs["Base Color"].default_value = base_color
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness

    def attach_tex(path, colorspace, target_input):
        if path and os.path.exists(path):
            tex_node = nodes.new("ShaderNodeTexImage")
            tex_node.image = bpy.data.images.load(path)
            tex_node.image.colorspace_settings.name = colorspace
            links.new(tex_node.outputs["Color"], bsdf.inputs[target_input])
            return tex_node
        return None

    attach_tex(albedo_path, "sRGB", "Base Color")
    attach_tex(metallic_path, "Non-Color", "Metallic")
    attach_tex(roughness_path, "Non-Color", "Roughness")

    if normal_path and os.path.exists(normal_path):
        norm_img = nodes.new("ShaderNodeTexImage")
        norm_img.image = bpy.data.images.load(normal_path)
        norm_img.image.colorspace_settings.name = "Non-Color"
        norm_map = nodes.new("ShaderNodeNormalMap")
        norm_map.inputs["Strength"].default_value = normal_strength
        links.new(norm_img.outputs["Color"], norm_map.inputs["Color"])
        links.new(norm_map.outputs["Normal"], bsdf.inputs["Normal"])

    if "Emission Color" in bsdf.inputs:
        if emission_path and os.path.exists(emission_path):
            attach_tex(emission_path, "sRGB", "Emission Color")
            bsdf.inputs["Emission Strength"].default_value = emission_strength
        elif emission_color is not None:
            bsdf.inputs["Emission Color"].default_value = emission_color
            bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat


def assign_material(obj, mat):
    """Replace all material slots on a mesh object with `mat`."""
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def generate_lod_copy(source_obj, new_name, decimate_ratio=0.35):
    """Duplicate `source_obj` and decimate it for Valheim `largelod` / `Worn` / `Broken` LODs."""
    lod_obj = source_obj.copy()
    lod_obj.data = source_obj.data.copy()
    lod_obj.name = new_name
    bpy.context.collection.objects.link(lod_obj)

    mod = lod_obj.modifiers.new(name="LODDecimate", type="DECIMATE")
    mod.ratio = max(0.05, min(1.0, decimate_ratio))
    bpy.context.view_layer.objects.active = lod_obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return lod_obj


def add_snappoint(name, location, parent=None):
    """Create a Valheim `$hud_snappoint_<name>` empty at `location`."""
    snap_name = name if name.startswith("$hud_snappoint_") else f"$hud_snappoint_{name}"
    empty = bpy.data.objects.new(snap_name, None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = 0.08
    empty.location = Vector(location)
    bpy.context.collection.objects.link(empty)
    if parent is not None:
        empty.parent = parent
    return empty


def add_piece_corner_snappoints(obj, parent=None):
    """Attach cardinal base & top `$hud_snappoint_*` markers around a piece's world bounds."""
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs = [c.x for c in corners]
    ys = [c.y for c in corners]
    zs = [c.z for c in corners]
    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    min_z, max_z = min(zs), max(zs)
    cx = (min_x + max_x) * 0.5
    cy = (min_y + max_y) * 0.5
    specs = {
        "base_center": (cx, cy, min_z),
        "base_n": (cx, max_y, min_z),
        "base_s": (cx, min_y, min_z),
        "base_e": (max_x, cy, min_z),
        "base_w": (min_x, cy, min_z),
        "top_center": (cx, cy, max_z),
    }
    return [add_snappoint(k, loc, parent=parent) for k, loc in specs.items()]


def compute_unity_bounds(obj):
    """
    Return Unity-space (Y-up, Z-forward) bounding box center and size
    matching `valheim_rig.export_valheim_fbx` axis conversion (`-Z` forward, `Y` up).
    Blender (x, y, z) -> Unity (-x, z, y) or (x, z, -y); extent sizes map as (sx, sz, sy).
    """
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs = [c.x for c in corners]
    ys = [c.y for c in corners]
    zs = [c.z for c in corners]
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    cz = (min(zs) + max(zs)) * 0.5
    sx = max(0.02, max(xs) - min(xs))
    sy = max(0.02, max(ys) - min(ys))
    sz = max(0.02, max(zs) - min(zs))
    return {
        "center": [round(cx, 4), round(cz, 4), round(-cy, 4)],
        "size": [round(sx, 4), round(sz, 4), round(sy, 4)],
    }


def write_build_manifest(staging_dir, bundle_name, entries):
    """
    Write `build_manifest.json` in `staging_dir` for Unity AssetBundleBuilder.
    `entries` is a dict containing optional lists: `prefabs`, `animations`, `vfx`, `avatarMasks`, `extraAssets`.
    """
    os.makedirs(staging_dir, exist_ok=True)
    manifest_path = os.path.join(staging_dir, "build_manifest.json")
    payload = {
        "bundleName": bundle_name,
        "prefabs": entries.get("prefabs", []),
        "animations": entries.get("animations", []),
        "vfx": entries.get("vfx", []),
        "avatarMasks": entries.get("avatarMasks", []),
        "extraAssets": entries.get("extraAssets", []),
    }
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2)
    print(f"[valheim_presets] Wrote Unity build manifest: {manifest_path}")
    return manifest_path


def export_valheim_obj(filepath, objects=None):
    """
    Export static mesh(es) to triangulated Unity-oriented OBJ (optional zero-Unity
    fallback compatible with Jötunn `AssetUtils.LoadMesh`).
    """
    os.makedirs(os.path.dirname(os.path.abspath(filepath)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    targets = objects if objects is not None else [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for obj in targets:
        obj.select_set(True)
    if targets:
        bpy.context.view_layer.objects.active = targets[0]

    bpy.ops.wm.obj_export(
        filepath=filepath,
        export_selected_objects=True,
        forward_axis="NEGATIVE_Z",
        up_axis="Y",
        export_triangulated_mesh=True,
        export_uv=True,
        export_normals=True,
        export_materials=True,
    )
    print(f"[valheim_presets] Exported OBJ: {filepath}")
    return filepath
