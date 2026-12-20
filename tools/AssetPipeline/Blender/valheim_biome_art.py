"""
Custom Biome Technical-Art Generator for Valheim (Terrain, Canopy Trees & GPU Clutter).

Covers the specialized art primitives required for new biomes (e.g. Savannah, Jungle)
grounded in Valheim's real shader & prefab architecture:
  1. Seamless 2D Tileable Terrain PBR Sets (toroidal modulo FBM + periodic Sobel normals)
     plus 2x2 tiled verification proof sheets.
  2. Botanical Alpha-Cutout Foliage & Clutter Cards (zero dark fringe RGB pre-bleed)
     for canopy leaves/fronds and GPU-instanced ground grass/fern clutter.
  3. Valheim Tree Chain Export (`Tree`, `Tree_Log`, `Tree_Stub`) & `GrassClutter` meshes
     with UV1 (`UV2.y`) normalized wind height for `Custom/Vegetation` (`_UV2Height = 1`),
     strict Y=0/Z=0 ground anchors for `Custom/Grass` (`_Height`), and clean bark/leaf
     sub-materials (`JVLmock_Vegetation`, `JVLmock_Grass`).
  4. 2x2 EEVEE Biome Showcase Render (`<Prefix>_biome_preview.png`).

Usage:
  py AssetPipeline/Blender/valheim_biome_art.py --terrain-only --biome savannah --out staging
  blender --background --python-exit-code 1 --python AssetPipeline/Blender/valheim_biome_art.py -- `
      --biome savannah --out staging --name Savannah --mod BiomeDemo
"""

import argparse
import json
import math
import os
import struct
import sys
import tempfile
import zlib

import numpy as np


# ---------------------------------------------------------------------------
# Portable Zero-Dependency PNG Writer (runs identically inside Blender & py)
# ---------------------------------------------------------------------------

def _save_png(filepath, arr_u8):
    os.makedirs(os.path.dirname(os.path.abspath(filepath)), exist_ok=True)
    h, w = arr_u8.shape[:2]
    ch = 1 if arr_u8.ndim == 2 else arr_u8.shape[2]
    color_type = {1: 0, 3: 2, 4: 6}[ch]
    row_bytes = arr_u8.reshape(h, w * ch)
    raw = b"".join(b"\x00" + row_bytes[y].tobytes() for y in range(h))

    def _chunk(tag, data):
        return (
            struct.pack(">I", len(data))
            + tag
            + data
            + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
        )

    ihdr = struct.pack(">IIBBBBB", w, h, 8, color_type, 0, 0, 0)
    idat = zlib.compress(raw, level=6)
    with open(filepath, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(_chunk(b"IHDR", ihdr))
        f.write(_chunk(b"IDAT", idat))
        f.write(_chunk(b"IEND", b""))
    return filepath


# ---------------------------------------------------------------------------
# Toroidal Periodic Noise & Periodic PBR Baking Math
# ---------------------------------------------------------------------------

def _smoothstep(t):
    return t * t * (3.0 - 2.0 * t)


def seamless_fbm(h, w, octaves=(4, 8, 16, 32, 64), seed=42):
    """Periodic 2D FBM noise in [0, 1] wrapping seamlessly across both X and Y borders."""
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    weight_sum = 0.0
    ys = np.arange(h, dtype=np.float32)
    xs = np.arange(w, dtype=np.float32)

    for idx, freq in enumerate(octaves):
        gh = max(2, int(freq))
        gw = max(2, int(freq))
        grid = rng.random((gh, gw), dtype=np.float32)

        fy = ys * (gh / float(h))
        fx = xs * (gw / float(w))
        y0 = np.floor(fy).astype(np.int32)
        x0 = np.floor(fx).astype(np.int32)
        ty = _smoothstep(fy - y0)[:, None]
        tx = _smoothstep(fx - x0)[None, :]

        y0m, y1m = y0 % gh, (y0 + 1) % gh
        x0m, x1m = x0 % gw, (x0 + 1) % gw

        top = grid[np.ix_(y0m, x0m)] * (1.0 - tx) + grid[np.ix_(y0m, x1m)] * tx
        bot = grid[np.ix_(y1m, x0m)] * (1.0 - tx) + grid[np.ix_(y1m, x1m)] * tx
        val = top * (1.0 - ty) + bot * ty

        wgt = 0.5 ** idx
        acc += val * wgt
        weight_sum += wgt

    return acc / max(1e-6, weight_sum)


def _toroidal_voronoi(h, w, cells=12, seed=7):
    """Seamless periodic Voronoi F1 & edge distance (F2 - F1) for cracked clay/pebbles."""
    rng = np.random.default_rng(seed)
    pts_y = rng.random((cells, cells), dtype=np.float32)
    pts_x = rng.random((cells, cells), dtype=np.float32)

    gy = np.linspace(0.0, float(cells), h, endpoint=False, dtype=np.float32)[:, None]
    gx = np.linspace(0.0, float(cells), w, endpoint=False, dtype=np.float32)[None, :]
    cy = np.floor(gy).astype(np.int32) % cells
    cx = np.floor(gx).astype(np.int32) % cells
    fy = gy - np.floor(gy)
    fx = gx - np.floor(gx)

    f1 = np.full((h, w), 99.0, dtype=np.float32)
    f2 = np.full((h, w), 99.0, dtype=np.float32)

    for dy in (-1, 0, 1):
        ny = (cy + dy) % cells
        for dx in (-1, 0, 1):
            nx = (cx + dx) % cells
            py = pts_y[ny, nx] + float(dy)
            px = pts_x[ny, nx] + float(dx)
            dist = np.sqrt((py - fy) ** 2 + (px - fx) ** 2)
            mask1 = dist < f1
            f2 = np.where(mask1, f1, np.minimum(f2, dist))
            f1 = np.where(mask1, dist, f1)

    return f1, np.clip(f2 - f1, 0.0, 2.0)


def _periodic_normal(height_map, strength=4.0):
    """OpenGL (+Y) tangent normal map with periodic wrap across both axes."""
    dx = 0.5 * (np.roll(height_map, -1, axis=1) - np.roll(height_map, 1, axis=1))
    dy = 0.5 * (np.roll(height_map, -1, axis=0) - np.roll(height_map, 1, axis=0))
    nx = -dx * strength
    ny = -dy * strength
    nz = np.ones_like(height_map)
    norm = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    r = ((nx / norm) * 0.5 + 0.5) * 255.0
    g = ((-ny / norm) * 0.5 + 0.5) * 255.0
    b = ((nz / norm) * 0.5 + 0.5) * 255.0
    return np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)


# ---------------------------------------------------------------------------
# 1. Seamless Tileable Terrain & Bark PBR Texture Generators
# ---------------------------------------------------------------------------

BIOME_PALETTES = {
    "savannah": {
        "soil_dark": (0.36, 0.21, 0.12),
        "soil_mid": (0.58, 0.36, 0.20),
        "accent": (0.72, 0.60, 0.26),      # sun-bleached dry grass / straw patches
        "pebble": (0.64, 0.50, 0.36),
        "roughness_base": 0.88,
        "crack_strength": 0.42,
        "bark_dark": (0.19, 0.15, 0.11),
        "bark_light": (0.38, 0.31, 0.23),
        "leaf_base": (0.20, 0.28, 0.10),
        "leaf_tip": (0.44, 0.52, 0.17),
        "grass_base": (0.36, 0.27, 0.12),
        "grass_tip": (0.78, 0.66, 0.26),
        "world_sky": (0.28, 0.24, 0.18),
        "sun_color": (1.0, 0.88, 0.68),
        "fill_color": (0.55, 0.72, 0.95),
    },
    "jungle": {
        "soil_dark": (0.14, 0.16, 0.09),
        "soil_mid": (0.24, 0.20, 0.13),
        "accent": (0.15, 0.37, 0.12),      # lush emerald moss & leaf litter
        "pebble": (0.34, 0.36, 0.30),
        "roughness_base": 0.68,            # humid damp sheen
        "crack_strength": 0.08,
        "bark_dark": (0.18, 0.14, 0.10),
        "bark_light": (0.34, 0.28, 0.20),
        "leaf_base": (0.06, 0.22, 0.07),
        "leaf_tip": (0.20, 0.52, 0.16),
        "grass_base": (0.06, 0.18, 0.06),
        "grass_tip": (0.24, 0.56, 0.18),
        "world_sky": (0.10, 0.20, 0.17),
        "sun_color": (0.85, 1.0, 0.84),
        "fill_color": (0.38, 0.68, 0.66),
    },
    "meadow": {
        "soil_dark": (0.18, 0.14, 0.09),
        "soil_mid": (0.26, 0.22, 0.12),
        "accent": (0.22, 0.36, 0.14),
        "pebble": (0.42, 0.41, 0.38),
        "roughness_base": 0.82,
        "crack_strength": 0.10,
        "bark_dark": (0.16, 0.12, 0.09),
        "bark_light": (0.30, 0.24, 0.18),
        "leaf_base": (0.12, 0.26, 0.09),
        "leaf_tip": (0.30, 0.48, 0.16),
        "grass_base": (0.14, 0.24, 0.09),
        "grass_tip": (0.36, 0.52, 0.18),
        "world_sky": (0.18, 0.24, 0.30),
        "sun_color": (1.0, 0.94, 0.84),
        "fill_color": (0.55, 0.72, 0.92),
    },
    "ash_sand": {
        "soil_dark": (0.12, 0.11, 0.12),
        "soil_mid": (0.24, 0.21, 0.20),
        "accent": (0.38, 0.25, 0.18),
        "pebble": (0.16, 0.15, 0.16),
        "roughness_base": 0.86,
        "crack_strength": 0.50,
        "bark_dark": (0.09, 0.08, 0.08),
        "bark_light": (0.20, 0.17, 0.16),
        "leaf_base": (0.32, 0.14, 0.08),
        "leaf_tip": (0.72, 0.30, 0.10),
        "grass_base": (0.18, 0.13, 0.11),
        "grass_tip": (0.45, 0.28, 0.16),
        "world_sky": (0.16, 0.11, 0.10),
        "sun_color": (1.0, 0.72, 0.52),
        "fill_color": (0.45, 0.35, 0.38),
    },
}


def generate_biome_terrain_maps(biome, out_dir, prefix=None, size=512, seed=101):
    """Generate seamless toroidal terrain PBR maps + 2x2 tiled verification proof PNG."""
    pal = BIOME_PALETTES[biome]
    prefix = prefix or biome.capitalize()

    macro = seamless_fbm(size, size, octaves=(3, 6, 12), seed=seed)
    detail = seamless_fbm(size, size, octaves=(16, 32, 64, 128), seed=seed + 13)
    fine_grit = seamless_fbm(size, size, octaves=(48, 96, 192), seed=seed + 23)
    accent_noise = seamless_fbm(size, size, octaves=(4, 8, 20, 48), seed=seed + 31)
    warp_u = (seamless_fbm(size, size, octaves=(8, 16, 32), seed=seed + 41) - 0.5) * 0.08
    warp_v = (seamless_fbm(size, size, octaves=(8, 16, 32), seed=seed + 47) - 0.5) * 0.08

    # Domain-warped organic fissures (broken up by accent/grit so zero geometric Voronoi grid)
    f1, edge = _toroidal_voronoi(size, size, cells=7 if biome == "savannah" else 9, seed=seed + 53)
    sy = np.mod(np.arange(size)[:, None] + (warp_v * size).astype(np.int32), size)
    sx = np.mod(np.arange(size)[None, :] + (warp_u * size).astype(np.int32), size)
    edge_w = edge[sy, sx]
    f1_w = f1[sy, sx]

    accent_mask = np.clip((accent_noise - 0.43) * 2.6, 0.0, 1.0)
    dry_patch = np.clip((0.55 - accent_noise) * 3.0, 0.0, 1.0)
    crack_mask = np.clip(1.0 - edge_w / 0.055, 0.0, 1.0) * pal["crack_strength"] * dry_patch * np.clip(detail * 1.4, 0.25, 1.0)
    pebble_mask = np.clip(1.0 - f1_w / 0.22, 0.0, 1.0) * np.clip((fine_grit - 0.52) * 3.5, 0.0, 1.0)
    litter_flecks = np.clip((fine_grit - 0.62) * 4.0, 0.0, 1.0) * accent_mask

    height = (
        0.42 * macro
        + 0.34 * detail
        + 0.18 * fine_grit
        + 0.16 * pebble_mask
        - 0.40 * crack_mask
        + 0.14 * accent_mask
    )

    c_dark = np.array(pal["soil_dark"], dtype=np.float32)
    c_mid = np.array(pal["soil_mid"], dtype=np.float32)
    c_acc = np.array(pal["accent"], dtype=np.float32)
    c_peb = np.array(pal["pebble"], dtype=np.float32)

    base_t = np.clip(0.45 * macro + 0.35 * detail + 0.20 * fine_grit, 0.0, 1.0)[..., None]
    rgb = c_dark * (1.0 - base_t) + c_mid * base_t
    rgb = rgb * (1.0 - accent_mask[..., None] * 0.72) + c_acc * (accent_mask[..., None] * 0.72)
    rgb = rgb * (1.0 - litter_flecks[..., None] * 0.35) + (c_acc * 1.25) * (litter_flecks[..., None] * 0.35)
    rgb = rgb * (1.0 - pebble_mask[..., None] * 0.45) + c_peb * (pebble_mask[..., None] * 0.45)
    rgb = rgb * (1.0 - crack_mask[..., None] * 0.48)

    albedo_u8 = np.clip(rgb * 255.0, 0, 255).astype(np.uint8)
    normal_u8 = _periodic_normal(height, strength=5.0)

    rough = np.clip(
        pal["roughness_base"] - 0.18 * accent_mask - 0.12 * pebble_mask + 0.10 * crack_mask + (detail - 0.5) * 0.12,
        0.35,
        0.96,
    )
    ms_rgba = np.zeros((size, size, 4), dtype=np.uint8)
    ms_rgba[..., 3] = np.clip((1.0 - rough) * 255.0, 0, 255).astype(np.uint8)

    p_albedo = _save_png(os.path.join(out_dir, f"{prefix}_terrain_albedo.png"), albedo_u8)
    p_normal = _save_png(os.path.join(out_dir, f"{prefix}_terrain_normal.png"), normal_u8)
    p_ms = _save_png(os.path.join(out_dir, f"{prefix}_terrain_metallic_smoothness.png"), ms_rgba)

    # 2x2 Seamless Tiling Proof Sheet
    tiled_2x2 = np.tile(albedo_u8, (2, 2, 1))
    p_proof = _save_png(os.path.join(out_dir, f"{prefix}_terrain_tiled_proof.png"), tiled_2x2)

    return {
        "terrain_albedo": p_albedo,
        "terrain_normal": p_normal,
        "terrain_metallic_smoothness": p_ms,
        "terrain_tiled_proof": p_proof,
    }


def generate_bark_maps(biome, out_dir, prefix, size=512, seed=207):
    """Generate vertically striated, horizontally seamless tree bark PBR maps."""
    pal = BIOME_PALETTES[biome]
    ys = np.linspace(0.0, 1.0, size, dtype=np.float32)[:, None]
    xs = np.linspace(0.0, 1.0, size, dtype=np.float32)[None, :]

    grain = seamless_fbm(size, size, octaves=(6, 12, 28, 64), seed=seed)
    coarse = seamless_fbm(size, size, octaves=(4, 8, 16), seed=seed + 9)

    if biome == "jungle":
        # Ringed tropical palm trunk scars + subtle fiber grain
        rings = 0.5 + 0.5 * np.sin((ys * 18.0 + coarse * 0.7) * 2.0 * math.pi)
        ridge = np.clip(rings ** 1.8 * 0.65 + grain * 0.35, 0.0, 1.0)
    else:
        # Twisted vertical acacia furrows (anisotropic stretched domain)
        furrows = 0.5 + 0.5 * np.sin((xs * 14.0 + np.sin(ys * 4.0 * math.pi) * 0.55 + coarse * 1.1) * 2.0 * math.pi)
        ridge = np.clip(furrows * 0.65 + grain * 0.35, 0.0, 1.0)

    c0 = np.array(pal["bark_dark"], dtype=np.float32)
    c1 = np.array(pal["bark_light"], dtype=np.float32)
    rgb = c0 * (1.0 - ridge[..., None]) + c1 * ridge[..., None]

    albedo_u8 = np.clip(rgb * 255.0, 0, 255).astype(np.uint8)
    normal_u8 = _periodic_normal(ridge, strength=6.5)

    p_albedo = _save_png(os.path.join(out_dir, f"{prefix}_bark_albedo.png"), albedo_u8)
    p_normal = _save_png(os.path.join(out_dir, f"{prefix}_bark_normal.png"), normal_u8)
    return {"bark_albedo": p_albedo, "bark_normal": p_normal}


# ---------------------------------------------------------------------------
# 2. Botanical Alpha-Cutout Foliage & Clutter Card Generators
# ---------------------------------------------------------------------------

def _draw_capsule_mask(u, v, x0, y0, x1, y1, r0, r1):
    dx, dy = x1 - x0, y1 - y0
    l2 = dx * dx + dy * dy + 1e-8
    t = np.clip(((u - x0) * dx + (v - y0) * dy) / l2, 0.0, 1.0)
    px = x0 + t * dx
    py = y0 + t * dy
    dist = np.sqrt((u - px) ** 2 + (v - py) ** 2)
    rad = r0 * (1.0 - t) + r1 * t
    return np.clip((rad - dist) / max(1e-4, 0.008) + 0.5, 0.0, 1.0), t


def _draw_leaf_card_textures(biome, out_dir, prefix, size=512):
    """
    Generate crisp alpha-cutout canopy branch/frond card + matching normal map.
    RGB color stays saturated even outside alpha so GPU mipmaps have zero black fringe.
    """
    pal = BIOME_PALETTES[biome]
    v_grid, u_grid = np.mgrid[0:size, 0:size].astype(np.float32)
    u = u_grid / float(size - 1)
    v = 1.0 - v_grid / float(size - 1)  # v=0 bottom stem, v=1 canopy tip

    grain = seamless_fbm(size, size, octaves=(8, 20, 48), seed=313)
    alpha = np.zeros((size, size), dtype=np.float32)
    height = np.zeros((size, size), dtype=np.float32)
    color_t = np.clip(v * 0.75 + grain * 0.25, 0.0, 1.0)
    twig_mask = np.zeros((size, size), dtype=np.float32)

    if biome == "jungle":
        # Sweeping tropical palm frond: arched central rachis + 26 paired leaflets
        arch_x = 0.5 + 0.09 * np.sin(v * math.pi * 0.85)
        dist_mid = np.abs(u - arch_x)
        spine_w = 0.014 * (1.0 - 0.7 * v)
        spine = np.clip((spine_w - dist_mid) / 0.004, 0.0, 1.0) * (v > 0.04) * (v < 0.96)
        twig_mask = np.maximum(twig_mask, spine)
        alpha = np.maximum(alpha, spine)
        height = np.maximum(height, spine * 0.7)

        for i in range(13):
            tv = 0.14 + (i / 12.0) * 0.76
            env = math.sin(max(0.05, min(1.0, (tv - 0.08) / 0.90)) * math.pi)
            span = 0.36 * (0.35 + 0.65 * env)
            base_x = 0.5 + 0.09 * math.sin(tv * math.pi * 0.85)
            for side in (-1.0, 1.0):
                end_x = base_x + side * span
                end_y = tv + 0.10 * (1.0 - 0.35 * tv)
                # Tapered drooping leaflet silhouette
                m, lt = _draw_capsule_mask(u, v, base_x, tv, end_x, end_y, 0.016, 0.002)
                widen = np.sin(np.clip(lt, 0.0, 1.0) * math.pi) * 0.014
                dx, dy = end_x - base_x, end_y - tv
                l2 = dx * dx + dy * dy + 1e-8
                t_p = np.clip(((u - base_x) * dx + (v - tv) * dy) / l2, 0.0, 1.0)
                d_line = np.sqrt((u - (base_x + t_p * dx)) ** 2 + (v - (tv + t_p * dy)) ** 2)
                blade = np.clip((0.012 + widen - d_line) / 0.004, 0.0, 1.0) * (t_p > 0.02)
                alpha = np.maximum(alpha, blade)
                height = np.maximum(height, blade * (0.45 + 0.35 * np.sin(t_p * math.pi)))
                color_t = np.where(blade > 0.2, np.clip(0.25 + 0.65 * lt + grain * 0.15, 0.0, 1.0), color_t)
    else:
        # Acacia / broad canopy branchlet spray: forked woody twigs + feathered leaf puff clusters
        branches = [
            (0.50, 0.04, 0.50, 0.55, 0.016, 0.007),
            (0.50, 0.32, 0.24, 0.72, 0.010, 0.004),
            (0.50, 0.36, 0.76, 0.70, 0.010, 0.004),
            (0.50, 0.52, 0.38, 0.84, 0.008, 0.003),
            (0.50, 0.52, 0.64, 0.84, 0.008, 0.003),
        ]
        for x0, y0, x1, y1, r0, r1 in branches:
            m, _ = _draw_capsule_mask(u, v, x0, y0, x1, y1, r0, r1)
            twig_mask = np.maximum(twig_mask, m)
            alpha = np.maximum(alpha, m)
            height = np.maximum(height, m * 0.35)

        rng = np.random.default_rng(409)
        centers = [
            (0.24, 0.72, 0.15), (0.76, 0.70, 0.15), (0.38, 0.83, 0.14),
            (0.64, 0.83, 0.14), (0.50, 0.68, 0.17), (0.32, 0.55, 0.13),
            (0.68, 0.55, 0.13), (0.50, 0.88, 0.13),
        ]
        for cx, cy, cr in centers:
            for _ in range(18):
                ang = rng.uniform(0.0, 2.0 * math.pi)
                dist = rng.uniform(0.0, cr * 0.78)
                lx = cx + math.cos(ang) * dist
                ly = cy + math.sin(ang) * dist * 0.68
                rx = rng.uniform(0.045, 0.075)
                ry = rx * 0.48
                rot = ang + rng.uniform(-0.4, 0.4)
                du = u - lx
                dv = v - ly
                ru = du * math.cos(rot) + dv * math.sin(rot)
                rv = -du * math.sin(rot) + dv * math.cos(rot)
                ell = np.sqrt((ru / rx) ** 2 + (rv / ry) ** 2) + (grain - 0.5) * 0.18
                leaf = np.clip((1.0 - ell) / 0.08, 0.0, 1.0)
                alpha = np.maximum(alpha, leaf)
                height = np.maximum(height, leaf * (0.4 + 0.5 * np.clip(1.0 - ell, 0.0, 1.0)))

    c_leaf0 = np.array(pal["leaf_base"], dtype=np.float32)
    c_leaf1 = np.array(pal["leaf_tip"], dtype=np.float32)
    c_twig = np.array(pal["bark_light"], dtype=np.float32)

    rgb = c_leaf0 * (1.0 - color_t[..., None]) + c_leaf1 * color_t[..., None]
    rgb = rgb * (1.0 - twig_mask[..., None] * 0.85) + c_twig * (twig_mask[..., None] * 0.85)
    rgb = np.clip(rgb * (0.85 + 0.30 * grain[..., None]), 0.0, 1.0)

    rgba_u8 = np.zeros((size, size, 4), dtype=np.uint8)
    rgba_u8[..., :3] = np.clip(rgb * 255.0, 0, 255).astype(np.uint8)
    rgba_u8[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    norm_u8 = _periodic_normal(height + grain * 0.06, strength=4.5)

    p_alb = _save_png(os.path.join(out_dir, f"{prefix}_leaf_albedo.png"), rgba_u8)
    p_nrm = _save_png(os.path.join(out_dir, f"{prefix}_leaf_normal.png"), norm_u8)
    return {"leaf_albedo": p_alb, "leaf_normal": p_nrm}


def _draw_grass_card_textures(biome, out_dir, prefix, size=512):
    """Generate GPU-instanced ground clutter tuft texture (grass blades or jungle fern)."""
    pal = BIOME_PALETTES[biome]
    v_grid, u_grid = np.mgrid[0:size, 0:size].astype(np.float32)
    u = u_grid / float(size - 1)
    v = 1.0 - v_grid / float(size - 1)  # v=0 ground root, v=1 blade tips

    grain = seamless_fbm(size, size, octaves=(8, 16, 48), seed=511)
    alpha = np.zeros((size, size), dtype=np.float32)
    height = np.zeros((size, size), dtype=np.float32)

    if biome == "jungle":
        # Lush 5-frond radiating jungle fern spray anchored at bottom center
        fronds = [
            (0.50, 0.02, 0.50, 0.92, 0.14),
            (0.49, 0.02, 0.24, 0.78, 0.12),
            (0.51, 0.02, 0.76, 0.78, 0.12),
            (0.47, 0.02, 0.10, 0.48, 0.09),
            (0.53, 0.02, 0.90, 0.48, 0.09),
        ]
        for x0, y0, x1, y1, half_w in fronds:
            dx, dy = x1 - x0, y1 - y0
            l2 = dx * dx + dy * dy + 1e-8
            t = ((u - x0) * dx + (v - y0) * dy) / l2
            inside = (t >= 0.0) & (t <= 1.0)
            t_c = np.clip(t, 0.0, 1.0)
            px = x0 + t_c * dx
            py = y0 + t_c * dy
            d_lat = np.sqrt((u - px) ** 2 + (v - py) ** 2)
            lobes = 0.55 + 0.45 * np.abs(np.sin(t_c * 14.0 * math.pi))
            w_profile = half_w * (np.maximum(0.0, np.sin(t_c * math.pi)) ** 0.7) * lobes
            mask = np.clip((w_profile - d_lat) / 0.006, 0.0, 1.0) * inside
            alpha = np.maximum(alpha, mask)
            height = np.maximum(height, mask * (0.4 + 0.5 * lobes))
    else:
        # 17 tapering curved grass blades anchored at bottom v=0
        rng = np.random.default_rng(733)
        for i in range(17):
            bx = 0.22 + (i / 16.0) * 0.56 + rng.uniform(-0.02, 0.02)
            lean = (bx - 0.5) * 0.75 + rng.uniform(-0.08, 0.08)
            tip_y = rng.uniform(0.62, 0.95)
            w0 = rng.uniform(0.016, 0.026)
            t = np.clip(v / max(0.2, tip_y), 0.0, 1.0)
            curve_x = bx + lean * (t ** 1.45)
            d = np.abs(u - curve_x)
            w_cur = w0 * (1.0 - t * 0.92)
            blade = np.clip((w_cur - d) / 0.004, 0.0, 1.0) * (v <= tip_y) * (v >= 0.0)
            alpha = np.maximum(alpha, blade)
            height = np.maximum(height, blade * (0.5 + 0.5 * (1.0 - d / max(1e-4, w0))))

    c_b = np.array(pal["grass_base"], dtype=np.float32)
    c_t = np.array(pal["grass_tip"], dtype=np.float32)
    t_col = np.clip((v ** 0.85) * 0.82 + grain * 0.18, 0.0, 1.0)[..., None]
    rgb = np.clip((c_b * (1.0 - t_col) + c_t * t_col) * (0.9 + 0.2 * grain[..., None]), 0.0, 1.0)

    rgba_u8 = np.zeros((size, size, 4), dtype=np.uint8)
    rgba_u8[..., :3] = np.clip(rgb * 255.0, 0, 255).astype(np.uint8)
    rgba_u8[..., 3] = np.clip(alpha * 255.0, 0, 255).astype(np.uint8)
    norm_u8 = _periodic_normal(height + grain * 0.05, strength=4.0)

    p_alb = _save_png(os.path.join(out_dir, f"{prefix}_grass_albedo.png"), rgba_u8)
    p_nrm = _save_png(os.path.join(out_dir, f"{prefix}_grass_normal.png"), norm_u8)
    return {"grass_albedo": p_alb, "grass_normal": p_nrm}


# ---------------------------------------------------------------------------
# 3. Headless Blender Foliage/Tree/Clutter Assembly & Showcase Renderer
# ---------------------------------------------------------------------------

def _make_pbr_mat(name, albedo_path, normal_path, alpha_clip=False, roughness=0.78, double_sided=False):
    import bpy

    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = roughness
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if albedo_path and os.path.exists(albedo_path):
        img = bpy.data.images.load(albedo_path, check_existing=True)
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        if alpha_clip:
            nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])

    if normal_path and os.path.exists(normal_path):
        n_img = bpy.data.images.load(normal_path, check_existing=True)
        n_img.colorspace_settings.name = "Non-Color"
        n_tex = nt.nodes.new("ShaderNodeTexImage")
        n_tex.image = n_img
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.85
        nt.links.new(n_tex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    if hasattr(mat, "use_backface_culling"):
        mat.use_backface_culling = not double_sided
    return mat


def _write_uv2_wind_weights(mesh_data, max_height, radial_max=2.6):
    """
    Populate UV1 (`UV2` in Unity) with normalized (radial_dist, height_z / max_height)
    matching Valheim's `Custom/Vegetation` (`_UV2Height = 1`) wind displacement curve.
    """
    import bmesh

    bm = bmesh.new()
    bm.from_mesh(mesh_data)
    uv0 = bm.loops.layers.uv.verify()
    uv1 = bm.loops.layers.uv.get("UVMap_Wind") or bm.loops.layers.uv.new("UVMap_Wind")

    for f in bm.faces:
        for lp in f.loops:
            co = lp.vert.co
            r = min(1.0, math.hypot(co.x, co.y) / max(0.1, radial_max))
            h = max(0.0, min(1.0, co.z / max(0.1, max_height)))
            lp[uv1].uv = (r, h)

    bm.to_mesh(mesh_data)
    bm.free()
    mesh_data.uv_layers.active = mesh_data.uv_layers[0]
    mesh_data.uv_layers[0].active_render = True


def _add_tube_segment(bm, rings, mat_idx=0, cap_start=False, cap_end=False):
    """Extrude a smooth bark cylinder chain across ring descriptors [(Vector, r, tilt_mat)]."""
    import bmesh
    from mathutils import Vector

    sides = 8
    ring_verts = []
    cum_len = 0.0
    prev_pos = None

    for idx, (pos, rad, basis) in enumerate(rings):
        if prev_pos is not None:
            cum_len += (pos - prev_pos).length
        prev_pos = pos
        verts = []
        for s in range(sides):
            ang = 2.0 * math.pi * s / sides
            local = basis @ Vector((math.cos(ang) * rad, math.sin(ang) * rad, 0.0))
            verts.append(bm.verts.new(pos + local))
        ring_verts.append((verts, cum_len))

    uv_layer = bm.loops.layers.uv.verify()
    for r_i in range(len(ring_verts) - 1):
        v0s, len0 = ring_verts[r_i]
        v1s, len1 = ring_verts[r_i + 1]
        for s in range(sides):
            ns = (s + 1) % sides
            face = bm.faces.new((v0s[s], v0s[ns], v1s[ns], v1s[s]))
            face.material_index = mat_idx
            face.smooth = True
            u0 = s / float(sides)
            u1 = (s + 1) / float(sides)
            face.loops[0][uv_layer].uv = (u0, len0 * 0.45)
            face.loops[1][uv_layer].uv = (u1, len0 * 0.45)
            face.loops[2][uv_layer].uv = (u1, len1 * 0.45)
            face.loops[3][uv_layer].uv = (u0, len1 * 0.45)

    for flag, verts in ((cap_start, ring_verts[0][0][::-1]), (cap_end, ring_verts[-1][0])):
        if flag:
            f = bm.faces.new(verts)
            f.material_index = mat_idx
            for lp in f.loops:
                lp[uv_layer].uv = (0.5 + lp.vert.co.x * 0.3, 0.5 + lp.vert.co.y * 0.3)


def _add_card_quad(bm, center, x_axis, y_axis, width, height, bend=0.14, mat_idx=1):
    """Build a 2-segment arched double-sided botanical foliage card with clean [0..1] UVs."""
    from mathutils import Vector

    uv_layer = bm.loops.layers.uv.verify()
    normal_axis = x_axis.cross(y_axis).normalized()
    v_rows = []
    for row_i, tv in enumerate((0.0, 0.5, 1.0)):
        droop = -bend * (tv * tv)
        p_mid = center + y_axis * (tv * height) + normal_axis * droop
        vl = bm.verts.new(p_mid - x_axis * (width * 0.5))
        vr = bm.verts.new(p_mid + x_axis * (width * 0.5))
        v_rows.append((vl, vr, tv))

    for r in range(2):
        l0, r0, tv0 = v_rows[r]
        l1, r1, tv1 = v_rows[r + 1]
        f = bm.faces.new((l0, r0, r1, l1))
        f.material_index = mat_idx
        f.smooth = True
        f.loops[0][uv_layer].uv = (0.0, tv0)
        f.loops[1][uv_layer].uv = (1.0, tv0)
        f.loops[2][uv_layer].uv = (1.0, tv1)
        f.loops[3][uv_layer].uv = (0.0, tv1)


def _basis_from_dir(tangent):
    from mathutils import Vector

    z = tangent.normalized()
    ref = Vector((0.0, 1.0, 0.0)) if abs(z.y) < 0.9 else Vector((1.0, 0.0, 0.0))
    x = ref.cross(z).normalized()
    y = z.cross(x).normalized()
    from mathutils import Matrix
    return Matrix((x, y, z)).transposed()


def _build_acacia_tree_mesh(name, bark_mat, leaf_mat):
    import bpy, bmesh
    from mathutils import Vector, Matrix

    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(bark_mat)
    obj.data.materials.append(leaf_mat)

    bm = bmesh.new()
    # Main trunk rising with gentle organic lean, forking into spreading umbrella boughs
    trunk = [
        (Vector((0.0, 0.0, 0.0)), 0.42, Matrix.Identity(3)),
        (Vector((0.08, -0.05, 1.1)), 0.28, _basis_from_dir(Vector((0.08, -0.05, 1.1)))),
        (Vector((0.12, 0.04, 2.5)), 0.22, _basis_from_dir(Vector((0.04, 0.09, 1.4)))),
        (Vector((0.04, 0.12, 3.6)), 0.16, _basis_from_dir(Vector((-0.08, 0.08, 1.1)))),
    ]
    _add_tube_segment(bm, trunk, mat_idx=0, cap_start=True, cap_end=False)

    branch_tips = []
    bough_specs = [
        ((0.10, 0.02, 2.8), (1.85, 0.65, 5.1)),
        ((0.10, 0.02, 2.9), (-1.75, 0.90, 5.0)),
        ((0.06, 0.08, 3.1), (0.35, -1.95, 5.2)),
        ((0.06, 0.08, 3.2), (-0.75, -1.55, 4.9)),
        ((0.04, 0.12, 3.5), (0.55, 1.85, 5.3)),
        ((0.04, 0.12, 3.5), (-0.15, 0.25, 5.6)),
    ]
    for start, tip in bough_specs:
        p0 = Vector(start)
        p2 = Vector(tip)
        p1 = p0.lerp(p2, 0.5) + Vector((0.0, 0.0, 0.25))
        _add_tube_segment(
            bm,
            [
                (p0, 0.14, _basis_from_dir(p1 - p0)),
                (p1, 0.09, _basis_from_dir(p2 - p1)),
                (p2, 0.04, _basis_from_dir(p2 - p1)),
            ],
            mat_idx=0,
            cap_end=True,
        )
        branch_tips.append(p2)

    # Flat-topped overlapping canopy clusters via crossed alpha cards
    for b_i, tip in enumerate(branch_tips):
        for k in range(5):
            ang = (k / 5.0) * 2.0 * math.pi + b_i * 0.4
            dx, dy = math.cos(ang), math.sin(ang)
            y_dir = Vector((dx * 0.92, dy * 0.92, 0.26)).normalized()
            x_dir = y_dir.cross(Vector((0.0, 0.0, 1.0)))
            if x_dir.length < 0.1:
                x_dir = Vector((1.0, 0.0, 0.0))
            x_dir.normalize()
            card_origin = tip + Vector((dx * 0.15, dy * 0.15, -0.05 + (k % 2) * 0.14))
            _add_card_quad(bm, card_origin, x_dir, y_dir, width=2.25, height=2.15, bend=0.28, mat_idx=1)
        # Crown horizontal cap card for silhouette fullness from above
        _add_card_quad(
            bm,
            tip + Vector((-0.95, 0.0, 0.12)),
            Vector((0.0, 1.0, 0.0)),
            Vector((1.0, 0.0, 0.06)).normalized(),
            width=2.1,
            height=1.95,
            bend=0.18,
            mat_idx=1,
        )

    bm.to_mesh(mesh)
    bm.free()
    _write_uv2_wind_weights(mesh, max_height=5.8, radial_max=3.0)
    return obj


def _build_jungle_palm_mesh(name, bark_mat, leaf_mat):
    import bpy, bmesh
    from mathutils import Vector, Matrix

    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(bark_mat)
    obj.data.materials.append(leaf_mat)

    bm = bmesh.new()
    trunk_pts = [
        (0.00, 0.00, 0.0, 0.34),
        (0.18, -0.06, 1.4, 0.26),
        (0.45, -0.10, 3.0, 0.22),
        (0.62, -0.04, 4.6, 0.18),
        (0.58, 0.05, 6.2, 0.14),
    ]
    rings = []
    for i, (x, y, z, r) in enumerate(trunk_pts):
        p = Vector((x, y, z))
        nxt = Vector(trunk_pts[min(i + 1, len(trunk_pts) - 1)][:3])
        prv = Vector(trunk_pts[max(i - 1, 0)][:3])
        basis = Matrix.Identity(3) if i == 0 else _basis_from_dir(nxt - prv)
        rings.append((p, r, basis))
    _add_tube_segment(bm, rings, mat_idx=0, cap_start=True, cap_end=True)

    crown = Vector(trunk_pts[-1][:3])
    # 12 arching palm fronds in two staggered whorls
    for tier, count, elev, length, width in (
        (0, 7, 0.25, 2.95, 1.55),
        (1, 5, 0.58, 2.35, 1.35),
    ):
        for i in range(count):
            ang = (i / float(count)) * 2.0 * math.pi + tier * 0.45
            rad = Vector((math.cos(ang), math.sin(ang), elev)).normalized()
            side = Vector((-math.sin(ang), math.cos(ang), 0.0)).normalized()
            _add_card_quad(
                bm,
                crown + Vector((0.0, 0.0, -0.10 + tier * 0.12)),
                side,
                rad,
                width=width,
                height=length,
                bend=0.85 if tier == 0 else 0.55,
                mat_idx=1,
            )

    bm.to_mesh(mesh)
    bm.free()
    _write_uv2_wind_weights(mesh, max_height=6.8, radial_max=3.2)
    return obj


def _build_log_and_stub(prefix, bark_mat):
    import bpy, bmesh
    from mathutils import Vector, Matrix

    # Horizontal felled log (Oak_log parity along +Z/Y)
    log_mesh = bpy.data.meshes.new(f"{prefix}Tree_Log_Mesh")
    log_obj = bpy.data.objects.new(f"{prefix}Tree_Log", log_mesh)
    bpy.context.collection.objects.link(log_obj)
    log_obj.data.materials.append(bark_mat)

    bm = bmesh.new()
    b_dir = _basis_from_dir(Vector((0.0, 1.0, 0.0)))
    _add_tube_segment(
        bm,
        [
            (Vector((0.0, -1.7, 0.22)), 0.24, b_dir),
            (Vector((0.04, 0.0, 0.23)), 0.22, b_dir),
            (Vector((-0.03, 1.7, 0.20)), 0.19, b_dir),
        ],
        mat_idx=0,
        cap_start=True,
        cap_end=True,
    )
    bm.to_mesh(log_mesh)
    bm.free()

    # Flared tree stump (OakStub parity at origin)
    stub_mesh = bpy.data.meshes.new(f"{prefix}Tree_Stub_Mesh")
    stub_obj = bpy.data.objects.new(f"{prefix}Tree_Stub", stub_mesh)
    bpy.context.collection.objects.link(stub_obj)
    stub_obj.data.materials.append(bark_mat)

    bm_s = bmesh.new()
    _add_tube_segment(
        bm_s,
        [
            (Vector((0.0, 0.0, 0.0)), 0.46, Matrix.Identity(3)),
            (Vector((0.02, -0.01, 0.40)), 0.30, Matrix.Identity(3)),
            (Vector((0.04, 0.01, 0.82)), 0.27, _basis_from_dir(Vector((0.15, 0.05, 1.0)))),
        ],
        mat_idx=0,
        cap_start=True,
        cap_end=True,
    )
    bm_s.to_mesh(stub_mesh)
    bm_s.free()
    return log_obj, stub_obj


def _build_grass_clutter_mesh(name, grass_mat, width=0.95, height=0.72):
    """Build Valheim Custom/Grass GPU-instanced low-poly star-crossed clutter mesh."""
    import bpy, bmesh
    from mathutils import Vector

    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(grass_mat)

    bm = bmesh.new()
    for i in range(3):
        ang = i * (math.pi / 3.0)
        x_ax = Vector((math.cos(ang), math.sin(ang), 0.0))
        y_ax = Vector((-math.sin(ang) * 0.12, math.cos(ang) * 0.12, 1.0)).normalized()
        _add_card_quad(bm, Vector((0.0, 0.0, 0.0)), x_ax, y_ax, width=width, height=height, bend=0.14, mat_idx=0)
    bm.to_mesh(mesh)
    bm.free()
    return obj


def _export_fbx_and_obj(obj, out_dir, name):
    import bpy

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    fbx_path = os.path.join(out_dir, f"{name}.fbx")
    obj_path = os.path.join(out_dir, f"{name}.obj")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
    )
    bpy.ops.wm.obj_export(
        filepath=obj_path,
        export_selected_objects=True,
        export_materials=True,
        forward_axis="NEGATIVE_Z",
        up_axis="Y",
    )
    return fbx_path, obj_path


def _render_biome_showcase(biome, out_dir, prefix, terrain_maps, tree_obj, log_obj, stub_obj, clutter_obj, preview_copy=None):
    import bpy, bmesh
    from mathutils import Vector

    pal = BIOME_PALETTES[biome]
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 24
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    if scene.world is None:
        scene.world = bpy.data.worlds.new("BiomeWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*pal["world_sky"], 1.0)
        bg.inputs["Strength"].default_value = 0.9

    # Add Sun + Fill Lights
    sun_d = bpy.data.lights.new("BiomeSun", type="SUN")
    sun_d.energy = 3.2
    sun_d.color = pal["sun_color"]
    sun_o = bpy.data.objects.new("BiomeSun", sun_d)
    sun_o.rotation_euler = (math.radians(48.0), math.radians(15.0), math.radians(-35.0))
    bpy.context.collection.objects.link(sun_o)

    fill_d = bpy.data.lights.new("BiomeFill", type="AREA")
    fill_d.energy = 120.0
    fill_d.size = 10.0
    fill_d.color = pal["fill_color"]
    fill_o = bpy.data.objects.new("BiomeFill", fill_d)
    fill_o.location = Vector((-8.0, 6.0, 5.0))
    fill_o.rotation_euler = (Vector((0, 0, 2)) - fill_o.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(fill_o)

    # Tiled 2x2 Terrain Ground Plane (20x20m textured at UV 0..2 so tile boundaries sit right down center!)
    terrain_mat = _make_pbr_mat(
        f"JVLmock_Heightmap_{prefix}",
        terrain_maps["terrain_albedo"],
        terrain_maps["terrain_normal"],
        alpha_clip=False,
        roughness=pal["roughness_base"],
    )
    g_mesh = bpy.data.meshes.new("BiomeGround_Mesh")
    g_obj = bpy.data.objects.new("BiomeGround", g_mesh)
    bpy.context.collection.objects.link(g_obj)
    g_obj.data.materials.append(terrain_mat)

    bm_g = bmesh.new()
    uv_g = bm_g.loops.layers.uv.verify()
    s_half = 9.0
    v0 = bm_g.verts.new((-s_half, -s_half, 0.0))
    v1 = bm_g.verts.new((s_half, -s_half, 0.0))
    v2 = bm_g.verts.new((s_half, s_half, 0.0))
    v3 = bm_g.verts.new((-s_half, s_half, 0.0))
    fg = bm_g.faces.new((v0, v1, v2, v3))
    fg.material_index = 0
    for lp, uv_val in zip(fg.loops, ((0.0, 0.0), (3.0, 0.0), (3.0, 3.0), (0.0, 3.0))):
        lp[uv_g].uv = uv_val
    bm_g.to_mesh(g_mesh)
    bm_g.free()

    # Arrange secondary diorama clutter clones
    clutter_clones = []
    offsets = [(-1.4, -1.2, 0.2), (1.3, -1.5, 1.1), (-1.9, 0.8, 2.0), (1.7, 1.1, 0.7), (0.4, -2.0, 2.5)]
    for ox, oy, rz in offsets:
        c = clutter_obj.copy()
        c.location = Vector((ox, oy, 0.0))
        c.rotation_euler = (0.0, 0.0, rz)
        sc = 0.85 + 0.3 * ((abs(ox) * 0.7) % 1.0)
        c.scale = (sc, sc, sc)
        bpy.context.collection.objects.link(c)
        clutter_clones.append(c)

    cam_d = bpy.data.cameras.new("BiomeCam")
    cam_o = bpy.data.objects.new("BiomeCam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    scene.camera = cam_o

    def _aim(loc, target, lens=36.0):
        cam_d.lens = lens
        cam_o.location = Vector(loc)
        cam_o.rotation_euler = (Vector(target) - Vector(loc)).normalized().to_track_quat("-Z", "Y").to_euler()

    def _vis(tree=True, log=True, stub=True, clutter=True, ground=True):
        tree_obj.hide_render = not tree
        log_obj.hide_render = not log
        stub_obj.hide_render = not stub
        clutter_obj.hide_render = not clutter
        g_obj.hide_render = not ground
        for cc in clutter_clones:
            cc.hide_render = not clutter

    tiles = []
    with tempfile.TemporaryDirectory() as tmp:
        # Tile 0 (Top-Left): 2x2 Seamless Terrain Ground Close-up
        _vis(tree=False, log=False, stub=False, clutter=False, ground=True)
        _aim((0.0, -5.2, 4.8), (0.0, 0.0, 0.0), lens=42.0)
        p0 = os.path.join(tmp, "t0.png")
        scene.render.filepath = p0
        bpy.ops.render.render(write_still=True)

        # Tile 1 (Top-Right): Standing Tree + Log + Stub Chain
        _vis(tree=True, log=True, stub=True, clutter=False, ground=True)
        log_obj.location = Vector((2.8, -1.6, 0.0))
        stub_obj.location = Vector((-2.4, -1.4, 0.0))
        t_h = max((c[2] for c in tree_obj.bound_box), default=6.0)
        _aim((0.4, -(t_h * 1.95), t_h * 0.72), (0.2, 0.0, t_h * 0.48), lens=32.0)
        p1 = os.path.join(tmp, "t1.png")
        scene.render.filepath = p1
        bpy.ops.render.render(write_still=True)

        # Tile 2 (Bottom-Left): Clutter Cluster Close-up (Alpha Cards)
        _vis(tree=False, log=False, stub=False, clutter=True, ground=True)
        clutter_obj.location = Vector((0.0, 0.0, 0.0))
        _aim((1.6, -2.6, 1.35), (0.0, -0.3, 0.35), lens=45.0)
        p2 = os.path.join(tmp, "t2.png")
        scene.render.filepath = p2
        bpy.ops.render.render(write_still=True)

        # Tile 3 (Bottom-Right): Full Biome Diorama Vignette
        _vis(tree=True, log=True, stub=True, clutter=True, ground=True)
        log_obj.location = Vector((2.3, -1.8, 0.0))
        log_obj.rotation_euler = (0.0, 0.0, 0.55)
        stub_obj.location = Vector((-2.1, -1.6, 0.0))
        _aim((5.6, -(t_h * 1.65), t_h * 0.65), (0.2, 0.0, t_h * 0.46), lens=32.0)
        p3 = os.path.join(tmp, "t3.png")
        scene.render.filepath = p3
        bpy.ops.render.render(write_still=True)

        for tp in (p0, p1, p2, p3):
            img = bpy.data.images.load(tp)
            px = np.empty(512 * 512 * 4, dtype=np.float32)
            img.pixels.foreach_get(px)
            arr = (np.clip(px.reshape(512, 512, 4), 0.0, 1.0) * 255.0).astype(np.uint8)
            tiles.append(np.flipud(arr))
            bpy.data.images.remove(img)

    top = np.concatenate([tiles[0], tiles[1]], axis=1)
    bot = np.concatenate([tiles[2], tiles[3]], axis=1)
    sheet = np.concatenate([top, bot], axis=0)
    sheet[511:513, :, :3] = [100, 118, 138]
    sheet[:, 511:513, :3] = [100, 118, 138]

    out_png = os.path.join(out_dir, f"{prefix}_biome_preview.png")
    _save_png(out_png, sheet)
    if preview_copy:
        _save_png(preview_copy, sheet)
    print(f"[valheim_biome_art] Saved 2x2 EEVEE biome showcase: {out_png}")
    return out_png


def run_biome_art(args):
    os.makedirs(args.out, exist_ok=True)
    prefix = args.name or args.biome.capitalize()

    terrain_maps = generate_biome_terrain_maps(args.biome, args.out, prefix=prefix, size=args.tex_size)
    bark_maps = generate_bark_maps(args.biome, args.out, prefix=prefix, size=args.tex_size)
    leaf_maps = _draw_leaf_card_textures(args.biome, args.out, prefix=prefix, size=args.tex_size)
    grass_maps = _draw_grass_card_textures(args.biome, args.out, prefix=prefix, size=args.tex_size)

    if args.terrain_only:
        print(f"[valheim_biome_art] Generated terrain & botanical textures for '{args.biome}' in {args.out}")
        return

    import bpy

    bpy.ops.wm.read_factory_settings(use_empty=True)
    pal = BIOME_PALETTES[args.biome]

    bark_mat = _make_pbr_mat(f"JVLmock_Vegetation_{prefix}Bark", bark_maps["bark_albedo"], bark_maps["bark_normal"], alpha_clip=False, roughness=0.86)
    leaf_mat = _make_pbr_mat(f"JVLmock_Vegetation_{prefix}Leaf", leaf_maps["leaf_albedo"], leaf_maps["leaf_normal"], alpha_clip=True, roughness=0.58 if args.biome == "jungle" else 0.72, double_sided=True)
    grass_mat = _make_pbr_mat(f"JVLmock_Grass_{prefix}Clutter", grass_maps["grass_albedo"], grass_maps["grass_normal"], alpha_clip=True, roughness=0.65, double_sided=True)

    tree_name = f"{prefix}Tree"
    if args.biome == "jungle":
        tree_obj = _build_jungle_palm_mesh(tree_name, bark_mat, leaf_mat)
    else:
        tree_obj = _build_acacia_tree_mesh(tree_name, bark_mat, leaf_mat)

    log_obj, stub_obj = _build_log_and_stub(prefix, bark_mat)
    clutter_obj = _build_grass_clutter_mesh(f"{prefix}_GrassClutter", grass_mat, width=0.95 if args.biome != "jungle" else 1.25, height=0.72 if args.biome != "jungle" else 0.90)

    _export_fbx_and_obj(tree_obj, args.out, tree_name)
    _export_fbx_and_obj(log_obj, args.out, f"{prefix}Tree_Log")
    _export_fbx_and_obj(stub_obj, args.out, f"{prefix}Tree_Stub")
    _export_fbx_and_obj(clutter_obj, args.out, f"{prefix}_GrassClutter")

    _render_biome_showcase(args.biome, args.out, prefix, terrain_maps, tree_obj, log_obj, stub_obj, clutter_obj, preview_copy=args.preview)

    # Merge into build_manifest.json
    manifest_path = os.path.join(args.out, "build_manifest.json")
    manifest = {"bundleName": args.mod.lower(), "prefabs": [], "animations": [], "vfx": [], "avatarMasks": [], "extraAssets": []}
    if os.path.exists(manifest_path):
        with open(manifest_path, "r", encoding="utf-8") as f:
            manifest = json.load(f)

    extra = set(manifest.get("extraAssets") or [])
    for p in list(terrain_maps.values()) + list(bark_maps.values()) + list(leaf_maps.values()) + list(grass_maps.values()):
        extra.add(os.path.basename(p))
    manifest["extraAssets"] = sorted(extra)

    existing = {p.get("name"): p for p in manifest.get("prefabs") or []}
    for pname, fbx, sh in (
        (tree_name, f"{tree_name}.fbx", "Vegetation"),
        (f"{prefix}Tree_Log", f"{prefix}Tree_Log.fbx", "Vegetation"),
        (f"{prefix}Tree_Stub", f"{prefix}Tree_Stub.fbx", "Vegetation"),
        (f"{prefix}_GrassClutter", f"{prefix}_GrassClutter.fbx", "Grass"),
    ):
        existing[pname] = {
            "name": pname,
            "kind": "generic",
            "fbxFile": fbx,
            "shaderSoftRef": sh,
        }
    manifest["prefabs"] = list(existing.values())
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print(f"[valheim_biome_art] Updated manifest & exported {args.biome} tree/clutter kit to {args.out}")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else sys.argv[1:]
    p = argparse.ArgumentParser(description="Generate seamless terrain PBR maps, alpha-cutout trees, and GPU grass clutter for Valheim biomes.")
    p.add_argument("--biome", choices=sorted(BIOME_PALETTES.keys()), default="savannah")
    p.add_argument("--out", required=True, help="Output directory")
    p.add_argument("--name", default=None, help="Prefix for generated biome assets (e.g. Savannah, Jungle)")
    p.add_argument("--mod", default="BiomePack", help="Bundle mod name for build_manifest.json")
    p.add_argument("--tex-size", type=int, default=512, help="Texture size (px)")
    p.add_argument("--terrain-only", action="store_true", help="Only generate terrain, bark & botanical PNG maps (no bpy)")
    p.add_argument("--preview", default=None, help="Optional extra path to save the 2x2 EEVEE showcase PNG")
    return p.parse_args(argv)


if __name__ == "__main__":
    run_biome_art(parse_args())
