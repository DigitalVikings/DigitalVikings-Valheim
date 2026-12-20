"""
Procedural Multi-Layer VFX Asset & Sprite Generator for Valheim Mods.

Supports two execution modes:
  1. Pure Python (`py` / venv) for 2D procedural RGBA sprites (`--sprites-only` or `--help`,
     never imports `bpy` so it works cleanly outside Blender).
  2. Headless Blender (`blender --background --python valheim_vfx.py -- ...`) for 2D sprites,
     3D VFX meshes (`ShockwaveRing.fbx/.obj`, `SlashArc.fbx/.obj`) with radial/sweep UVs,
     and an EEVEE studio visual preview sheet (`<Prefix>_vfx_preview.png`).

Usage:
  py AssetPipeline/Blender/valheim_vfx.py --sprites-only --out AssetPipeline/Staging/MyMod
  blender --background --python AssetPipeline/Blender/valheim_vfx.py -- --out AssetPipeline/Staging/MyMod --prefix FrostRune
"""

import argparse
import json
import math
import os
import shutil
import struct
import sys
import tempfile
import zlib

import numpy as np


# ---------------------------------------------------------------------------
# Portable RGBA PNG Writer (PIL if available, zero-dependency zlib fallback)
# ---------------------------------------------------------------------------

def _save_rgba_png(filepath, rgba_u8):
    os.makedirs(os.path.dirname(os.path.abspath(filepath)), exist_ok=True)
    try:
        from PIL import Image

        Image.fromarray(rgba_u8, mode="RGBA").save(filepath)
        return filepath
    except ImportError:
        pass

    h, w, c = rgba_u8.shape
    assert c == 4
    raw_rows = b"".join(b"\x00" + rgba_u8[y].tobytes() for y in range(h))

    def _chunk(tag, data):
        return (
            struct.pack(">I", len(data))
            + tag
            + data
            + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
        )

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    idat = zlib.compress(raw_rows, level=6)
    with open(filepath, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(_chunk(b"IHDR", ihdr))
        f.write(_chunk(b"IDAT", idat))
        f.write(_chunk(b"IEND", b""))
    return filepath


def _smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / max(1e-6, edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _fbm_2d(h, w, octaves=(4, 8, 16, 32), seed=13):
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    weight_sum = 0.0
    ys = np.linspace(0.0, 1.0, h, endpoint=False, dtype=np.float32)
    xs = np.linspace(0.0, 1.0, w, endpoint=False, dtype=np.float32)

    for idx, freq in enumerate(octaves):
        g = max(2, int(freq))
        grid = rng.random((g, g), dtype=np.float32)
        fy = ys * g
        fx = xs * g
        y0 = np.floor(fy).astype(np.int32) % g
        x0 = np.floor(fx).astype(np.int32) % g
        y1 = (y0 + 1) % g
        x1 = (x0 + 1) % g
        ty = _smoothstep(0.0, 1.0, fy - np.floor(fy))[:, None]
        tx = _smoothstep(0.0, 1.0, fx - np.floor(fx))[None, :]

        c00 = grid[np.ix_(y0, x0)]
        c10 = grid[np.ix_(y0, x1)]
        c01 = grid[np.ix_(y1, x0)]
        c11 = grid[np.ix_(y1, x1)]
        val = (c00 * (1.0 - tx) + c10 * tx) * (1.0 - ty) + (c01 * (1.0 - tx) + c11 * tx) * ty
        wgt = 0.5 ** idx
        acc += val * wgt
        weight_sum += wgt

    return acc / max(1e-6, weight_sum)


def _segment_sdf(px, py, ax, ay, bx, by):
    """Exact Euclidean distance from 2D grid (px, py) to segment (ax, ay)-(bx, by)."""
    vx = bx - ax
    vy = by - ay
    wx = px - ax
    wy = py - ay
    denom = vx * vx + vy * vy + 1e-12
    t = np.clip((wx * vx + wy * vy) / denom, 0.0, 1.0)
    dx = wx - t * vx
    dy = wy - t * vy
    return np.sqrt(dx * dx + dy * dy)


# ---------------------------------------------------------------------------
# 2D Procedural 256x256 RGBA Sprite Generators
# ---------------------------------------------------------------------------

def generate_glow_soft(size=256):
    """Smooth radial falloff orb (white RGB, soft Gaussian+smoothstep alpha)."""
    coords = np.linspace(-1.0, 1.0, size, dtype=np.float32)
    xx, yy = np.meshgrid(coords, coords)
    r = np.sqrt(xx * xx + yy * yy)

    core = np.exp(-(r * r) * 14.0)
    halo = np.exp(-(r * r) * 3.8) * (1.0 - _smoothstep(0.45, 0.98, r))
    alpha = np.clip(0.55 * core + 0.72 * halo, 0.0, 1.0) * (1.0 - _smoothstep(0.88, 1.0, r))

    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[..., 0] = 255
    rgba[..., 1] = 255
    rgba[..., 2] = 255
    rgba[..., 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)
    return rgba


def generate_spark_streak(size=256):
    """
    Tapered bright core streak oriented vertically along V (for Unity Stretched Billboard
    and weapon trails). Narrow across X, elongated along Y, zero alpha at all quad borders.
    """
    coords = np.linspace(-1.0, 1.0, size, dtype=np.float32)
    xx, yy = np.meshgrid(coords, coords)

    # Spindle width tapers smoothly toward top/bottom tips
    len_env = np.clip(1.0 - np.abs(yy), 0.0, 1.0) ** 1.35
    half_w = 0.04 + 0.24 * len_env
    u_norm = np.abs(xx) / np.maximum(0.02, half_w)

    core = np.exp(-(u_norm * u_norm) * 5.2) * (1.0 - _smoothstep(0.55, 0.96, np.abs(yy)))
    halo = np.exp(-(u_norm * u_norm) * 1.4) * (1.0 - _smoothstep(0.65, 0.98, np.abs(yy)))
    border_fade = (1.0 - _smoothstep(0.78, 0.98, np.abs(xx))) * (1.0 - _smoothstep(0.80, 0.98, np.abs(yy)))

    alpha = np.clip(0.75 * core + 0.42 * halo, 0.0, 1.0) * border_fade
    lum = np.clip(0.82 + 0.18 * core, 0.0, 1.0)

    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgb_u8 = np.clip(lum * 255.0, 0.0, 255.0).astype(np.uint8)
    rgba[..., 0] = rgb_u8
    rgba[..., 1] = rgb_u8
    rgba[..., 2] = rgb_u8
    rgba[..., 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)
    return rgba


def generate_smoke_puff(size=256, seed=29):
    """Multi-octave organic wispy smoke puff with soft radial alpha edge."""
    coords = np.linspace(-1.0, 1.0, size, dtype=np.float32)
    xx, yy = np.meshgrid(coords, coords)
    r = np.sqrt(xx * xx + yy * yy)

    warp_x = (_fbm_2d(size, size, (3, 6, 12), seed=seed) - 0.5) * 0.28
    warp_y = (_fbm_2d(size, size, (3, 6, 12), seed=seed + 7) - 0.5) * 0.28
    base = _fbm_2d(size, size, (4, 8, 16, 32, 48), seed=seed + 19)
    wisps = _fbm_2d(size, size, (6, 14, 28), seed=seed + 31)

    r_warped = np.sqrt((xx + warp_x) ** 2 + (yy + warp_y) ** 2)
    radial = 1.0 - _smoothstep(0.18, 0.92, r_warped)
    edge_guard = 1.0 - _smoothstep(0.76, 0.98, r)

    density = radial * (0.45 + 0.75 * base) * (0.65 + 0.35 * wisps) * edge_guard
    alpha = np.clip(density * 1.25, 0.0, 1.0)
    shade = np.clip(0.74 + 0.26 * base, 0.0, 1.0)

    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgb_u8 = np.clip(shade * 255.0, 0.0, 255.0).astype(np.uint8)
    rgba[..., 0] = rgb_u8
    rgba[..., 1] = rgb_u8
    rgba[..., 2] = rgb_u8
    rgba[..., 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)
    return rgba


def generate_rune_ring(size=256):
    """Glowing Norse rune circle with geometric notches & clean radial fade."""
    coords = np.linspace(-1.0, 1.0, size, dtype=np.float32)
    xx, yy = np.meshgrid(coords, coords)
    r = np.sqrt(xx * xx + yy * yy)

    # Concentric ward circles
    d_outer = np.abs(r - 0.84)
    d_inner = np.abs(r - 0.62)
    d_sigil = np.abs(r - 0.34)
    ring_sdf = np.minimum(d_outer, np.minimum(d_inner, d_sigil + 0.008))

    # 8 radial compass notches + geometric Elder Futhark-inspired rune staves in [0.64, 0.82]
    rune_sdf = np.full_like(r, 10.0)
    for k in range(8):
        ang = k * (math.pi / 4.0)
        ca, sa = math.cos(ang), math.sin(ang)
        ta, tb = -sa, ca  # tangent

        # Compass ward notch crossing outer ring
        r0, r1 = 0.56, 0.90
        rune_sdf = np.minimum(
            rune_sdf,
            _segment_sdf(xx, yy, r0 * ca, r0 * sa, r1 * ca, r1 * sa),
        )

        # Diamond ward tip at 45 deg intervals
        dm = 0.84
        d_lat = 0.042
        d_rad = 0.048
        px, py = dm * ca, dm * sa
        p_in = ((dm - d_rad) * ca, (dm - d_rad) * sa)
        p_out = ((dm + d_rad) * ca, (dm + d_rad) * sa)
        p_l = (px + d_lat * ta, py + d_lat * tb)
        p_r = (px - d_lat * ta, py - d_lat * tb)
        for a, b in ((p_in, p_l), (p_l, p_out), (p_out, p_r), (p_r, p_in)):
            rune_sdf = np.minimum(rune_sdf, _segment_sdf(xx, yy, a[0], a[1], b[0], b[1]))

        # Mid-arc rune glyph halfway between compass notches
        gang = ang + math.pi / 8.0
        gc, gs = math.cos(gang), math.sin(gang)
        gt_x, gt_y = -gs, gc
        # Vertical stave + angled rune branches
        s0 = (0.655 * gc, 0.655 * gs)
        s1 = (0.805 * gc, 0.805 * gs)
        b_top = (0.76 * gc + 0.055 * gt_x, 0.76 * gs + 0.055 * gt_y)
        b_mid = (0.73 * gc, 0.73 * gs)
        b_bot = (0.69 * gc - 0.052 * gt_x, 0.69 * gs - 0.052 * gt_y)
        rune_sdf = np.minimum(rune_sdf, _segment_sdf(xx, yy, s0[0], s0[1], s1[0], s1[1]))
        rune_sdf = np.minimum(rune_sdf, _segment_sdf(xx, yy, b_mid[0], b_mid[1], b_top[0], b_top[1]))
        if k % 2 == 0:
            rune_sdf = np.minimum(rune_sdf, _segment_sdf(xx, yy, b_mid[0], b_mid[1], b_bot[0], b_bot[1]))
        else:
            b_alt = (0.78 * gc - 0.050 * gt_x, 0.78 * gs - 0.050 * gt_y)
            rune_sdf = np.minimum(rune_sdf, _segment_sdf(xx, yy, s0[0], s0[1], b_alt[0], b_alt[1]))

    # Inner 4-point star sigil
    for k in range(4):
        a0 = k * (math.pi * 0.5)
        a1 = a0 + math.pi * 0.75
        rune_sdf = np.minimum(
            rune_sdf,
            _segment_sdf(xx, yy, 0.34 * math.cos(a0), 0.34 * math.sin(a0), 0.34 * math.cos(a1), 0.34 * math.sin(a1)),
        )

    combined_sdf = np.minimum(ring_sdf, rune_sdf)
    crisp = 1.0 - _smoothstep(0.011, 0.025, combined_sdf)
    glow = np.exp(-((combined_sdf / 0.045) ** 2)) * 0.65
    band_aura = np.exp(-(((r - 0.73) / 0.14) ** 2)) * 0.22
    outer_fade = 1.0 - _smoothstep(0.88, 0.985, r)

    alpha = np.clip((crisp + glow + band_aura) * outer_fade, 0.0, 1.0)
    lum = np.clip(0.85 + 0.15 * crisp, 0.0, 1.0)

    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgb_u8 = np.clip(lum * 255.0, 0.0, 255.0).astype(np.uint8)
    rgba[..., 0] = rgb_u8
    rgba[..., 1] = rgb_u8
    rgba[..., 2] = rgb_u8
    rgba[..., 3] = np.clip(alpha * 255.0, 0.0, 255.0).astype(np.uint8)
    return rgba


def generate_all_sprites(out_dir, size=256):
    """Generate the 4 standard 256x256 RGBA VFX sprites and return their paths dict."""
    os.makedirs(out_dir, exist_ok=True)
    specs = {
        "glow": ("vfx_glow_soft.png", generate_glow_soft(size)),
        "spark": ("vfx_spark_streak.png", generate_spark_streak(size)),
        "smoke": ("vfx_smoke_puff.png", generate_smoke_puff(size)),
        "rune_ring": ("vfx_rune_ring.png", generate_rune_ring(size)),
    }
    paths = {}
    for key, (filename, arr) in specs.items():
        full_path = os.path.join(out_dir, filename)
        _save_rgba_png(full_path, arr)
        paths[key] = full_path
        print(f"[valheim_vfx] Wrote {size}x{size} RGBA sprite: {full_path}")
    return paths


# ---------------------------------------------------------------------------
# Blender 3D VFX Mesh & EEVEE Preview Pipeline (Lazy `bpy` Import)
# ---------------------------------------------------------------------------

def _create_vfx_material(name, texture_path, tint_rgba, emission_strength=3.5):
    import bpy

    mat = bpy.data.materials.new(name=name)
    if not getattr(mat, "use_nodes", True):
        mat.use_nodes = True
    if hasattr(mat, "blend_method"):
        mat.blend_method = "BLEND"
    if hasattr(mat, "surface_render_method"):
        mat.surface_render_method = "BLENDED"
    mat.diffuse_color = tint_rgba

    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out_n = nodes.new("ShaderNodeOutputMaterial")
    transp = nodes.new("ShaderNodeBsdfTransparent")
    emit = nodes.new("ShaderNodeEmission")
    emit.inputs["Strength"].default_value = emission_strength
    mix_sh = nodes.new("ShaderNodeMixShader")
    links.new(transp.outputs["BSDF"], mix_sh.inputs[1])
    links.new(emit.outputs["Emission"], mix_sh.inputs[2])
    links.new(mix_sh.outputs["Shader"], out_n.inputs["Surface"])

    if "Slash" in name:
        # Procedural crescent ribbon alpha from sweep UVs:
        #   U (0..1 along sweep) -> smooth tip fade sin(pi * U)^0.75
        #   V (0..1 inner->outer) -> soft inner trail fading to bright outer cutting rim at V=0.75, 0 at V=1
        tc = nodes.new("ShaderNodeTexCoord")
        sep = nodes.new("ShaderNodeSeparateXYZ")
        links.new(tc.outputs["UV"], sep.inputs["Vector"])

        ramp_u = nodes.new("ShaderNodeValToRGB")
        ramp_u.color_ramp.interpolation = "B_SPLINE"
        elts_u = ramp_u.color_ramp.elements
        elts_u[0].position = 0.0
        elts_u[0].color = (0.0, 0.0, 0.0, 1.0)
        elts_u[1].position = 0.65
        elts_u[1].color = (1.0, 1.0, 1.0, 1.0)
        e_u2 = ramp_u.color_ramp.elements.new(1.0)
        e_u2.color = (0.0, 0.0, 0.0, 1.0)
        links.new(sep.outputs["X"], ramp_u.inputs["Fac"])

        ramp_v = nodes.new("ShaderNodeValToRGB")
        ramp_v.color_ramp.interpolation = "B_SPLINE"
        elts_v = ramp_v.color_ramp.elements
        elts_v[0].position = 0.0
        elts_v[0].color = (0.0, 0.0, 0.0, 1.0)
        elts_v[1].position = 0.78
        elts_v[1].color = (1.0, 1.0, 1.0, 1.0)
        e_v2 = ramp_v.color_ramp.elements.new(1.0)
        e_v2.color = (0.0, 0.0, 0.0, 1.0)
        links.new(sep.outputs["Y"], ramp_v.inputs["Fac"])

        mul = nodes.new("ShaderNodeMath")
        mul.operation = "MULTIPLY"
        links.new(ramp_u.outputs["Color"], mul.inputs[0])
        links.new(ramp_v.outputs["Color"], mul.inputs[1])
        links.new(mul.outputs["Value"], mix_sh.inputs["Fac"])
        emit.inputs["Color"].default_value = tint_rgba
    elif texture_path and os.path.exists(texture_path):
        tex = nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(texture_path, check_existing=True)
        tex.extension = "CLIP"
        links.new(tex.outputs["Alpha"], mix_sh.inputs["Fac"])

        tint_n = nodes.new("ShaderNodeMix")
        tint_n.data_type = "RGBA"
        tint_n.blend_type = "MULTIPLY"
        tint_n.inputs["Factor"].default_value = 1.0
        tint_n.inputs["B"].default_value = tint_rgba
        links.new(tex.outputs["Color"], tint_n.inputs["A"])
        links.new(tint_n.outputs["Result"], emit.inputs["Color"])
    else:
        mix_sh.inputs["Fac"].default_value = tint_rgba[3]
        emit.inputs["Color"].default_value = tint_rgba

    return mat


def build_shockwave_ring_mesh(name="ShockwaveRing", segments=48, rings=5, radius=1.0, z_lift=0.02):
    """
    Build a flat ground disc/ring mesh (UVs mapped [0..1] across X/Y so circular
    rune decals like vfx_rune_ring.png project cleanly onto the ground).
    """
    import bpy
    import bmesh

    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Concentric quad rings from inner radius 0.08 to 1.0 + center fan
    radii = [0.08 + (radius - 0.08) * (i / float(rings)) for i in range(rings + 1)]
    ring_verts = []
    for r in radii:
        row = []
        for s in range(segments):
            ang = (2.0 * math.pi * s) / segments
            x = r * math.cos(ang)
            y = r * math.sin(ang)
            row.append(bm.verts.new((x, y, z_lift)))
        ring_verts.append(row)

    center_v = bm.verts.new((0.0, 0.0, z_lift))

    for s in range(segments):
        s_next = (s + 1) % segments
        bm.faces.new((center_v, ring_verts[0][s], ring_verts[0][s_next]))

    for r_idx in range(rings):
        for s in range(segments):
            s_next = (s + 1) % segments
            v00 = ring_verts[r_idx][s]
            v01 = ring_verts[r_idx][s_next]
            v11 = ring_verts[r_idx + 1][s_next]
            v10 = ring_verts[r_idx + 1][s]
            bm.faces.new((v00, v01, v11, v10))

    bm.normal_update()
    for face in bm.faces:
        for loop in face.loops:
            co = loop.vert.co
            u = 0.5 + 0.5 * (co.x / max(1e-5, radius))
            v = 0.5 + 0.5 * (co.y / max(1e-5, radius))
            loop[uv_layer].uv = (u, v)

    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def build_slash_arc_mesh(
    name="SlashArc",
    segments=32,
    arc_degrees=155.0,
    radius=1.0,
    max_width=0.42,
    camber_z=0.09,
):
    """
    Build a curved crescent ribbon sweep arc mesh with clean sweep UVs:
      - U runs 0..1 along the sweep direction
      - V runs 0..1 across the ribbon width (inner edge -> outer edge)
    """
    import bpy
    import bmesh

    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    half_rad = math.radians(arc_degrees * 0.5)
    inner_verts = []
    outer_verts = []

    for i in range(segments + 1):
        t = i / float(segments)
        ang = -half_rad + (2.0 * half_rad) * t
        taper = math.sin(math.pi * t) ** 0.65
        w = max(0.015, max_width * taper)
        r_mid = radius - w * 0.35
        r_in = r_mid - w * 0.5
        r_out = r_mid + w * 0.5
        z_curve = camber_z * math.sin(math.pi * t)

        ca, sa = math.cos(ang), math.sin(ang)
        vi = bm.verts.new((r_in * ca, r_in * sa, z_curve * 0.35))
        vo = bm.verts.new((r_out * ca, r_out * sa, z_curve))
        inner_verts.append((vi, t))
        outer_verts.append((vo, t))

    for i in range(segments):
        vi0, t0 = inner_verts[i]
        vi1, t1 = inner_verts[i + 1]
        vo1, _ = outer_verts[i + 1]
        vo0, _ = outer_verts[i]
        face = bm.faces.new((vi0, vo0, vo1, vi1))
        uv_coords = [(t0, 0.0), (t0, 1.0), (t1, 1.0), (t1, 0.0)]
        for loop, uv in zip(face.loops, uv_coords):
            loop[uv_layer].uv = uv

    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def _make_studio_quad(name, loc, size, tex_path, tint_rgba, rot_euler=(0.0, 0.0, 0.0)):
    import bpy
    import bmesh

    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    hs = size * 0.5
    v0 = bm.verts.new((-hs, -hs, 0.0))
    v1 = bm.verts.new((hs, -hs, 0.0))
    v2 = bm.verts.new((hs, hs, 0.0))
    v3 = bm.verts.new((-hs, hs, 0.0))
    f = bm.faces.new((v0, v1, v2, v3))
    for loop, uv in zip(f.loops, [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]):
        loop[uv_layer].uv = uv
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = rot_euler
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(_create_vfx_material(f"{name}_Mat", tex_path, tint_rgba, emission_strength=2.6))
    return obj


def render_vfx_preview_sheet(out_png, ring_obj, slash_obj, sprite_paths, tint_rgba, tile_size=384):
    """
    Render a 2x2 EEVEE studio visual preview sheet displaying:
      - Top-Left: Composite 3D studio scene (ShockwaveRing ground rune + SlashArc crescent on dark floor)
      - Top-Right: Top-down view of ShockwaveRing rune decal
      - Bottom-Left: 3/4 view of SlashArc curved energy ribbon
      - Bottom-Right: 2x2 showcase of the 4 generated RGBA sprite textures
    """
    import bpy
    from mathutils import Vector

    from valheim_preview import _composite_2x2_sheet, _look_at, _setup_pbr_studio

    scene = bpy.context.scene
    temp_lights = _setup_pbr_studio(scene, Vector((0.0, 0.0, 0.15)), radius=1.25, world_strength=0.12)
    for lo, ld in temp_lights:
        ld.energy *= 0.18
    bg = scene.world.node_tree.nodes.get("Background") if scene.world and scene.world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = (0.012, 0.016, 0.024, 1.0)

    # Dark matte studio floor so glowing VFX meshes pop cleanly
    bpy.ops.mesh.primitive_plane_add(size=12.0, location=(0.0, 0.0, 0.0))
    floor_obj = bpy.context.active_object
    floor_obj.name = "_VfxStudioFloor"
    floor_mat = bpy.data.materials.new("_VfxFloorMat")
    if not getattr(floor_mat, "use_nodes", True):
        floor_mat.use_nodes = True
    bsdf = floor_mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.015, 0.020, 0.028, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.88
        bsdf.inputs["Metallic"].default_value = 0.0
    floor_obj.data.materials.append(floor_mat)

    # Position SlashArc gracefully above ShockwaveRing for the composite 3D studio hero view
    prev_slash_loc = slash_obj.location.copy()
    prev_slash_rot = slash_obj.rotation_euler.copy()
    slash_obj.location = Vector((-0.25, 0.10, 0.62))
    slash_obj.rotation_euler = (math.radians(-18.0), math.radians(16.0), math.radians(-115.0))

    # Build 2x2 Sprite Showcase quads off at x = 25.0 so they never enter 3D hero views
    sprite_origin = Vector((25.0, 0.0, 0.0))
    sprite_quads = [
        _make_studio_quad("_SpGlow", sprite_origin + Vector((-0.52, 0.52, 0.02)), 0.92, sprite_paths["glow"], tint_rgba),
        _make_studio_quad("_SpSpark", sprite_origin + Vector((0.52, 0.52, 0.02)), 0.92, sprite_paths["spark"], tint_rgba),
        _make_studio_quad("_SpSmoke", sprite_origin + Vector((-0.52, -0.52, 0.02)), 0.92, sprite_paths["smoke"], (0.78, 0.90, 1.0, 1.0)),
        _make_studio_quad("_SpRune", sprite_origin + Vector((0.52, -0.52, 0.02)), 0.92, sprite_paths["rune_ring"], tint_rgba),
    ]

    scene.render.resolution_x = tile_size
    scene.render.resolution_y = tile_size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    cam_data = bpy.data.cameras.new("VfxPreviewCam")
    cam_obj = bpy.data.objects.new("VfxPreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    prev_cam = scene.camera
    scene.camera = cam_obj

    tiles = []
    with tempfile.TemporaryDirectory() as tmpdir:
        # Tile 0: Composite 3D hero (Perspective)
        ring_obj.hide_render = False
        slash_obj.hide_render = False
        floor_obj.hide_render = False
        cam_data.type = "PERSP"
        cam_data.lens = 38.0
        cam_obj.location = Vector((1.75, -1.95, 1.55))
        _look_at(cam_obj, Vector((0.0, 0.0, 0.18)))
        t0 = os.path.join(tmpdir, "0_composite.png")
        scene.render.filepath = t0
        bpy.ops.render.render(write_still=True)
        img0 = bpy.data.images.load(t0)
        tiles.append(np.array(img0.pixels[:], dtype=np.float32).reshape((tile_size, tile_size, 4)))
        bpy.data.images.remove(img0)

        # Tile 1: ShockwaveRing top-down Ortho
        slash_obj.hide_render = True
        cam_data.type = "ORTHO"
        cam_data.ortho_scale = 2.35
        cam_obj.location = Vector((0.0, -0.01, 2.5))
        _look_at(cam_obj, Vector((0.0, 0.0, 0.02)))
        t1 = os.path.join(tmpdir, "1_ring.png")
        scene.render.filepath = t1
        bpy.ops.render.render(write_still=True)
        img1 = bpy.data.images.load(t1)
        tiles.append(np.array(img1.pixels[:], dtype=np.float32).reshape((tile_size, tile_size, 4)))
        bpy.data.images.remove(img1)

        # Tile 2: SlashArc 3/4 Ortho centered squarely on the crescent arc above floor
        ring_obj.hide_render = True
        slash_obj.hide_render = False
        slash_obj.location = Vector((-0.45, 0.0, 0.72))
        slash_obj.rotation_euler = (math.radians(-12.0), math.radians(10.0), math.radians(-15.0))
        cam_data.type = "ORTHO"
        cam_data.ortho_scale = 2.35
        cam_obj.location = Vector((0.15, -0.75, 2.65))
        _look_at(cam_obj, Vector((0.12, 0.0, 0.72)))
        t2 = os.path.join(tmpdir, "2_slash.png")
        scene.render.filepath = t2
        bpy.ops.render.render(write_still=True)
        img2 = bpy.data.images.load(t2)
        tiles.append(np.array(img2.pixels[:], dtype=np.float32).reshape((tile_size, tile_size, 4)))
        bpy.data.images.remove(img2)

        # Tile 3: 2x2 Sprite Texture Atlas Showcase
        floor_obj.hide_render = True
        slash_obj.hide_render = True
        cam_data.type = "ORTHO"
        cam_data.ortho_scale = 2.2
        cam_obj.location = sprite_origin + Vector((0.0, -0.001, 2.5))
        _look_at(cam_obj, sprite_origin)
        t3 = os.path.join(tmpdir, "3_sprites.png")
        scene.render.filepath = t3
        bpy.ops.render.render(write_still=True)
        img3 = bpy.data.images.load(t3)
        tiles.append(np.array(img3.pixels[:], dtype=np.float32).reshape((tile_size, tile_size, 4)))
        bpy.data.images.remove(img3)

    # Restore scene & remove temporary studio objects
    slash_obj.location = prev_slash_loc
    slash_obj.rotation_euler = prev_slash_rot
    ring_obj.hide_render = False
    slash_obj.hide_render = False
    scene.camera = prev_cam
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)
    bpy.data.objects.remove(floor_obj, do_unlink=True)
    bpy.data.materials.remove(floor_mat)
    for q in sprite_quads:
        bpy.data.objects.remove(q, do_unlink=True)
    for lo, ld in temp_lights:
        bpy.data.objects.remove(lo, do_unlink=True)
        bpy.data.lights.remove(ld, do_unlink=True)

    _composite_2x2_sheet(tiles, tile_size, out_png)
    print(f"[valheim_vfx] Saved EEVEE VFX preview sheet: {out_png}")
    return out_png


def _merge_vfx_into_manifest(staging_dir, bundle_name, prefix, tint_rgba):
    manifest_path = os.path.join(staging_dir, "build_manifest.json")
    if os.path.exists(manifest_path):
        with open(manifest_path, "r", encoding="utf-8") as f:
            payload = json.load(f)
    else:
        payload = {
            "bundleName": bundle_name,
            "prefabs": [],
            "animations": [],
            "vfx": [],
            "avatarMasks": [],
            "extraAssets": [],
        }

    vfx_name = f"vfx_{prefix}Nova"
    c = [round(float(x), 3) for x in tint_rgba[:4]]
    composite_spec = {
        "name": vfx_name,
        "layer": 8,
        "shaderSoftRef": "AlphaParticle",
        "textureFile": "vfx_glow_soft.png",
        "renderMode": "Billboard",
        "duration": 1.4,
        "loop": False,
        "startLifetime": 0.35,
        "startSpeed": 0.0,
        "startSize": 1.0,
        "endSizeMultiplier": 2.4,
        "endAlpha": 0.0,
        "emissionRate": 0.0,
        "burstCount": 2,
        "gravityModifier": 0.0,
        "color": c,
        "emissionColor": c,
        "addPointLight": True,
        "lightRange": 5.5,
        "lightIntensity": 2.4,
        "networked": True,
        "timeoutSeconds": 4.0,
        "children": [
            {
                "name": "RadialSparks",
                "layer": 8,
                "shaderSoftRef": "AlphaParticle",
                "textureFile": "vfx_spark_streak.png",
                "renderMode": "Stretch",
                "shapeType": "Sphere",
                "shapeRadius": 0.25,
                "duration": 1.0,
                "loop": False,
                "startLifetime": 0.55,
                "startSpeed": 5.5,
                "startSize": 0.16,
                "endSizeMultiplier": 0.25,
                "endAlpha": 0.0,
                "emissionRate": 0.0,
                "burstCount": 24,
                "gravityModifier": 0.35,
                "color": c,
                "emissionColor": c,
            },
            {
                "name": "GroundRuneShockwave",
                "layer": 8,
                "shaderSoftRef": "AlphaParticle",
                "textureFile": "vfx_rune_ring.png",
                "meshFile": "ShockwaveRing.fbx",
                "renderMode": "Billboard",
                "shapeType": "Circle",
                "shapeRadius": 0.05,
                "duration": 0.85,
                "loop": False,
                "startLifetime": 0.75,
                "startSpeed": 0.0,
                "startSize": 0.5,
                "endSizeMultiplier": 3.6,
                "endAlpha": 0.0,
                "emissionRate": 0.0,
                "burstCount": 1,
                "gravityModifier": 0.0,
                "color": c,
                "emissionColor": c,
            },
            {
                "name": "RisingSmoke",
                "layer": 8,
                "shaderSoftRef": "AlphaParticle",
                "textureFile": "vfx_smoke_puff.png",
                "renderMode": "Billboard",
                "shapeType": "Cone",
                "shapeRadius": 0.45,
                "shapeAngle": 28.0,
                "duration": 1.4,
                "loop": False,
                "startLifetime": 1.15,
                "startSpeed": 1.2,
                "startSize": 0.65,
                "endSizeMultiplier": 1.85,
                "endAlpha": 0.0,
                "emissionRate": 0.0,
                "burstCount": 10,
                "gravityModifier": -0.15,
                "color": [min(1.0, c[0] * 0.7 + 0.3), min(1.0, c[1] * 0.7 + 0.3), min(1.0, c[2] * 0.7 + 0.3), 0.45],
                "emissionColor": [0.0, 0.0, 0.0, 1.0],
            },
        ],
    }

    existing = [v for v in payload.get("vfx", []) if v.get("name") != vfx_name]
    existing.append(composite_spec)
    payload["vfx"] = existing
    if bundle_name:
        payload["bundleName"] = bundle_name

    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2)
    print(f"[valheim_vfx] Merged '{vfx_name}' into {manifest_path}")


def _parse_color(text):
    parts = [float(p.strip()) for p in text.split(",") if p.strip()]
    if len(parts) == 3:
        return (parts[0], parts[1], parts[2], 1.0)
    if len(parts) >= 4:
        return (parts[0], parts[1], parts[2], parts[3])
    raise ValueError(f"Expected R,G,B[,A] floats, got: {text}")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else sys.argv[1:]
    parser = argparse.ArgumentParser(description="Valheim Procedural VFX Sprite, Mesh & EEVEE Preview Generator")
    parser.add_argument("--out", default=os.path.join("AssetPipeline", "Staging", "VFX"), help="Output directory")
    parser.add_argument("--prefix", default="FrostRune", help="Prefix for generated VFX preview sheet")
    parser.add_argument("--mod", default="", help="Optional mod name for build_manifest.json bundleName")
    parser.add_argument("--sprites-only", action="store_true", help="Generate only the 4 256x256 RGBA sprites without Blender")
    parser.add_argument("--sprite-size", type=int, default=256, help="Sprite resolution in pixels (default 256)")
    parser.add_argument("--tile-size", type=int, default=384, help="EEVEE preview tile resolution (default 384)")
    parser.add_argument("--color", default="0.25,0.85,1.0,1.0", help="Primary RGBA tint (default frost cyan)")
    parser.add_argument(
        "--preview",
        nargs="?",
        const="",
        default=None,
        help="Render <Prefix>_vfx_preview.png (optionally pass a destination file/dir to copy a demo preview)",
    )
    parser.add_argument("--no-preview", action="store_true", help="Skip EEVEE preview render in Blender mode")
    parser.add_argument("--merge-manifest", action="store_true", help="Merge a composite VFX spec into build_manifest.json")
    return parser.parse_args(argv)


def main():
    args = parse_args()
    out_dir = os.path.abspath(args.out)
    tint_rgba = _parse_color(args.color)

    sprite_paths = generate_all_sprites(out_dir, size=args.sprite_size)

    if args.sprites_only:
        print("[valheim_vfx] --sprites-only complete.")
        return

    # Lazy import Blender modules only when authoring 3D meshes / EEVEE renders
    script_dir = os.path.dirname(os.path.abspath(__file__))
    if script_dir not in sys.path:
        sys.path.insert(0, script_dir)

    from valheim_presets import assign_material, ensure_clean_mesh, export_valheim_obj
    from valheim_rig import clear_scene, export_valheim_fbx

    clear_scene()

    ring_obj = build_shockwave_ring_mesh("ShockwaveRing")
    ring_mat = _create_vfx_material("JVLmock_AlphaParticle_ShockwaveRing", sprite_paths["rune_ring"], tint_rgba, emission_strength=3.6)
    assign_material(ring_obj, ring_mat)
    ensure_clean_mesh(ring_obj)

    slash_obj = build_slash_arc_mesh("SlashArc")
    slash_mat = _create_vfx_material("JVLmock_AlphaParticle_SlashArc", sprite_paths["spark"], tint_rgba, emission_strength=3.6)
    assign_material(slash_obj, slash_mat)
    ensure_clean_mesh(slash_obj)

    # Export clean FBX & OBJ meshes for both Unity AssetBundles and Zero-Unity runtime loading
    export_valheim_fbx(os.path.join(out_dir, "ShockwaveRing.fbx"), objects=[ring_obj], include_armature=False, bake_anim=False)
    export_valheim_obj(os.path.join(out_dir, "ShockwaveRing.obj"), objects=[ring_obj])

    export_valheim_fbx(os.path.join(out_dir, "SlashArc.fbx"), objects=[slash_obj], include_armature=False, bake_anim=False)
    export_valheim_obj(os.path.join(out_dir, "SlashArc.obj"), objects=[slash_obj])

    if not args.no_preview:
        preview_path = os.path.join(out_dir, f"{args.prefix}_vfx_preview.png")
        render_vfx_preview_sheet(
            preview_path,
            ring_obj=ring_obj,
            slash_obj=slash_obj,
            sprite_paths=sprite_paths,
            tint_rgba=tint_rgba,
            tile_size=args.tile_size,
        )
        if args.preview:
            dest = os.path.abspath(args.preview)
            if dest.lower().endswith(".png"):
                os.makedirs(os.path.dirname(dest), exist_ok=True)
                shutil.copy2(preview_path, dest)
            else:
                os.makedirs(dest, exist_ok=True)
                shutil.copy2(preview_path, os.path.join(dest, os.path.basename(preview_path)))
            print(f"[valheim_vfx] Copied demo preview to: {dest}")

    if args.merge_manifest:
        bundle_name = (args.mod or args.prefix).strip().lower()
        _merge_vfx_into_manifest(out_dir, bundle_name, args.prefix, tint_rgba)


if __name__ == "__main__":
    main()
