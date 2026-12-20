"""
Procedural Seamless PBR Texture & Atlas Generator for Valheim Mods.

Requires Python 3 + numpy + Pillow (`py`). Generates synchronized:
  - *_albedo.png             (sRGB RGBA/RGB)
  - *_normal.png             (Linear tangent-space OpenGL +Y normal map)
  - *_metallic.png           (Linear grayscale for Blender Principled BSDF)
  - *_roughness.png          (Linear grayscale for Blender Principled BSDF)
  - *_metallic_smoothness.png (Linear RGBA: R=Metallic, A=1-Roughness for Unity Custom/Creature & Standard)
  - *_emission.png           (sRGB HDR emissive rune/glow map)

Key advantage over naive noise: `seamless_fbm()` uses modulo-wrapped toroidal
lattices so cylindrical wraps (wood hafts, leather grips, bronze collars) join
with zero UV seam at U=0 / U=1.
"""

import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def _cubic_smoothstep(t):
    return t * t * (3.0 - 2.0 * t)


def seamless_fbm(h, w, octaves=(4, 8, 16, 32, 64), seed=42, tile_x=True, tile_y=True):
    """
    Generate smooth, optionally periodically seamless FBM noise of shape (h, w) in [0, 1].
    When `tile_x=True`, values and gradients wrap smoothly across x=0 <-> x=w-1.
    """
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
        ty = _cubic_smoothstep(fy - y0)[:, None]
        tx = _cubic_smoothstep(fx - x0)[None, :]

        if tile_y:
            y0m = y0 % gh
            y1m = (y0 + 1) % gh
        else:
            y0m = np.clip(y0, 0, gh - 1)
            y1m = np.clip(y0 + 1, 0, gh - 1)

        if tile_x:
            x0m = x0 % gw
            x1m = (x0 + 1) % gw
        else:
            x0m = np.clip(x0, 0, gw - 1)
            x1m = np.clip(x0 + 1, 0, gw - 1)

        c00 = grid[np.ix_(y0m, x0m)]
        c10 = grid[np.ix_(y0m, x1m)]
        c01 = grid[np.ix_(y1m, x0m)]
        c11 = grid[np.ix_(y1m, x1m)]

        top = c00 * (1.0 - tx) + c10 * tx
        bot = c01 * (1.0 - tx) + c11 * tx
        val = top * (1.0 - ty) + bot * ty

        wgt = 0.5 ** idx
        acc += val * wgt
        weight_sum += wgt

    return acc / max(1e-6, weight_sum)


def height_to_normal(height_map, strength=3.5, wrap_x=False, wrap_y=False):
    """Convert [0..1] height field to uint8 OpenGL/Blender/Unity tangent-space RGB normal map."""
    if wrap_x:
        dx = 0.5 * (np.roll(height_map, -1, axis=1) - np.roll(height_map, 1, axis=1))
    else:
        dx = np.gradient(height_map, axis=1)
    if wrap_y:
        dy = 0.5 * (np.roll(height_map, -1, axis=0) - np.roll(height_map, 1, axis=0))
    else:
        dy = np.gradient(height_map, axis=0)

    nx = -dx * strength
    ny = -dy * strength
    nz = np.ones_like(height_map)
    norm = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    r = ((nx / norm) * 0.5 + 0.5) * 255.0
    g = ((-ny / norm) * 0.5 + 0.5) * 255.0
    b = ((nz / norm) * 0.5 + 0.5) * 255.0
    return np.stack([r, g, b], axis=-1).clip(0, 255).astype(np.uint8)


def pack_metallic_smoothness(metallic, roughness):
    """Pack linear Metallic (RGB) and Smoothness = 1 - Roughness (Alpha) for Unity shaders."""
    m = (np.clip(metallic, 0.0, 1.0) * 255.0).astype(np.uint8)
    s = (np.clip(1.0 - roughness, 0.0, 1.0) * 255.0).astype(np.uint8)
    return np.stack([m, m, m, s], axis=-1)


def make_ash_wood_tile(size=512, seed=7):
    """Horizontally seamless weathered ash wood tile."""
    H = size
    u = np.linspace(0.0, 1.0, H, dtype=np.float32)[None, :]
    warp = seamless_fbm(H, H, (3, 6, 12), seed=seed, tile_x=True) * 2.2
    rings = 0.5 + 0.5 * np.sin((u * 6.0 + warp) * 2.0 * math.pi)
    pores = seamless_fbm(H, H, (16, 48, 96), seed=seed + 4, tile_x=True)
    streaks = seamless_fbm(H, H, (4, 64), seed=seed + 9, tile_x=True)
    val = np.clip(0.55 * rings + 0.25 * pores + 0.20 * streaks, 0.0, 1.0)

    albedo = np.stack([
        0.15 + 0.16 * val,
        0.085 + 0.095 * val,
        0.042 + 0.048 * val,
    ], axis=-1)
    height = 0.22 * val
    metallic = np.zeros((H, H), dtype=np.float32)
    roughness = 0.70 + 0.16 * (1.0 - val)
    emission = np.zeros((H, H, 3), dtype=np.float32)
    return albedo, height, metallic, roughness, emission


def make_leather_wrap_tile(size=512, wraps_u=3, wraps_v=7, seed=41):
    """
    Horizontally seamless overlapping leather grip straps with bevel-lap shadow
    and stitched seams along each strap edge.
    """
    H = size
    u = np.linspace(0.0, 1.0, H, endpoint=False, dtype=np.float32)[None, :]
    v = np.linspace(0.0, 1.0, H, endpoint=False, dtype=np.float32)[:, None]

    # Periodic helix coordinate: integer wraps_u guarantees seamless U=0 <-> U=1 wrap!
    phase = (u * wraps_u + v * wraps_v) % 1.0
    # Sawtooth profile gives authentic layered overlap step + lip shadow
    strap_bevel = np.clip(phase / 0.14, 0.0, 1.0) * (1.0 - np.clip((phase - 0.88) / 0.12, 0.0, 1.0))
    edge_wear = np.clip(1.0 - np.abs(phase - 0.16) / 0.10, 0.0, 1.0) * 0.22

    pebble = seamless_fbm(H, H, (12, 32, 64), seed=seed, tile_x=True)
    creases = seamless_fbm(H, H, (6, 18), seed=seed + 5, tile_x=True)

    # Subtle hand-stitched dashes along strap edge (phase ~ 0.20)
    stitch_band = np.exp(-((phase - 0.22) / 0.022) ** 2)
    dash = np.clip(np.sin((u * wraps_u * 24.0 + v * wraps_v * 24.0) * math.pi), 0.0, 1.0)
    stitches = stitch_band * (dash ** 2)

    tone = np.clip(0.45 * strap_bevel + 0.30 * pebble + 0.25 * creases + edge_wear, 0.0, 1.0)
    albedo = np.stack([
        0.09 + 0.14 * tone + 0.12 * stitches,
        0.048 + 0.075 * tone + 0.10 * stitches,
        0.028 + 0.040 * tone + 0.07 * stitches,
    ], axis=-1)
    height = 0.34 * strap_bevel + 0.08 * pebble + 0.12 * stitches
    metallic = np.zeros((H, H), dtype=np.float32)
    roughness = np.clip(0.56 + 0.24 * (1.0 - strap_bevel) - 0.10 * edge_wear, 0.3, 0.9)
    emission = np.zeros((H, H, 3), dtype=np.float32)
    return albedo, height, metallic, roughness, emission


def make_bronze_tile(size=512, seed=53):
    """Horizontally seamless hammered Viking bronze with recessed verdigris patina."""
    H = size
    noise = seamless_fbm(H, H, (6, 16, 40), seed=seed, tile_x=True)
    brush = seamless_fbm(H, H, (4, 48), seed=seed + 3, tile_x=True)
    patina = np.clip((0.46 - noise) * 3.0, 0.0, 1.0)

    bronze = np.stack([
        0.54 + 0.18 * brush,
        0.38 + 0.13 * brush,
        0.16 + 0.07 * brush,
    ], axis=-1)
    verdigris = np.stack([0.15, 0.30, 0.25], axis=-1)
    albedo = bronze * (1.0 - 0.50 * patina[..., None]) + verdigris * (0.50 * patina[..., None])
    height = 0.18 * noise + 0.06 * brush
    metallic = 0.88 * (1.0 - 0.55 * patina)
    roughness = 0.28 + 0.44 * patina
    emission = np.zeros((H, H, 3), dtype=np.float32)
    return albedo, height, metallic, roughness, emission


def draw_nordic_frost_rune(draw, cx, cy, scale=1.0):
    """Default Norse frost-binding rune emblem drawn inside PIL grayscale mask."""
    s = scale
    draw.polygon(
        [(cx, cy - 82 * s), (cx + 54 * s, cy), (cx, cy + 82 * s), (cx - 54 * s, cy)],
        outline=215,
        width=max(2, int(6 * s)),
    )
    draw.line([(cx, cy - 68 * s), (cx, cy + 68 * s)], fill=255, width=max(2, int(8 * s)))
    draw.line([(cx, cy - 16 * s), (cx - 32 * s, cy - 48 * s)], fill=255, width=max(2, int(7 * s)))
    draw.line([(cx, cy - 16 * s), (cx + 32 * s, cy - 48 * s)], fill=255, width=max(2, int(7 * s)))
    draw.line([(cx, cy + 16 * s), (cx - 28 * s, cy + 44 * s)], fill=255, width=max(2, int(6 * s)))
    draw.line([(cx, cy + 16 * s), (cx + 28 * s, cy + 44 * s)], fill=255, width=max(2, int(6 * s)))
    draw.line([(cx - 34 * s, cy), (cx + 34 * s, cy)], fill=235, width=max(2, int(5 * s)))


def make_forged_blade_tile(
    size=512,
    bevel_u=0.72,
    rune_center_uv=(0.48, 0.50),
    rune_scale=0.92,
    rune_color=(0.12, 0.80, 1.0),
    seed=23,
):
    """
    Forged hammered iron spine + crisp grind line at `bevel_u` + brushed honed steel edge
    + engraved glowing frost rune centered cleanly at `rune_center_uv` inside the cheek island.
    """
    H = size
    u = np.linspace(0.0, 1.0, H, dtype=np.float32)[None, :]
    hammer = seamless_fbm(H, H, (8, 18, 36), seed=seed, tile_x=False, tile_y=False)
    fine = seamless_fbm(H, H, (32, 64), seed=seed + 6, tile_x=False, tile_y=False)
    # Directional grind streaks mostly across U (edge grind direction)
    grind = seamless_fbm(H, H, (64, 8), seed=seed + 11, tile_x=False, tile_y=False)

    # Crisp transition band (2.5% width) right at bevel_u so grind line snaps cleanly to geometry ridge
    bevel_mask = np.clip((u - (bevel_u - 0.012)) / 0.024, 0.0, 1.0)
    edge_gleam = np.clip((u - bevel_u) / max(0.05, 1.0 - bevel_u), 0.0, 1.0)

    forged = np.stack([
        0.11 + 0.11 * hammer + 0.03 * fine,
        0.12 + 0.12 * hammer + 0.03 * fine,
        0.14 + 0.13 * hammer + 0.03 * fine,
    ], axis=-1)
    honed = np.stack([
        0.58 + 0.18 * grind + 0.14 * edge_gleam,
        0.62 + 0.18 * grind + 0.14 * edge_gleam,
        0.68 + 0.16 * grind + 0.14 * edge_gleam,
    ], axis=-1)

    albedo = forged * (1.0 - bevel_mask[..., None]) + honed * bevel_mask[..., None]
    height = 0.38 * hammer * (1.0 - bevel_mask) + 0.06 * grind * bevel_mask
    metallic = np.broadcast_to(0.82 * (1.0 - bevel_mask) + 0.94 * bevel_mask, (H, H)).copy()
    roughness = (0.58 - 0.12 * fine) * (1.0 - bevel_mask) + (0.16 + 0.10 * grind) * bevel_mask
    emission = np.zeros((H, H, 3), dtype=np.float32)

    if rune_center_uv is not None:
        mask_img = Image.new("L", (H, H), 0)
        draw = ImageDraw.Draw(mask_img)
        cx = int(rune_center_uv[0] * H)
        cy = int(rune_center_uv[1] * H)
        draw_nordic_frost_rune(draw, cx, cy, scale=rune_scale * (H / 512.0))

        rune_core = np.array(mask_img, dtype=np.float32) / 255.0
        rune_halo = np.array(mask_img.filter(ImageFilter.GaussianBlur(radius=3.5)), dtype=np.float32) / 255.0

        rc = np.array(rune_color, dtype=np.float32)
        height -= 0.45 * rune_core
        albedo = albedo * (1.0 - 0.55 * rune_core[..., None]) + rc[None, None, :] * (0.85 * rune_core[..., None])
        metallic *= (1.0 - 0.65 * rune_core)
        glow = np.clip(rune_core * 1.45 + rune_halo * 0.60, 0.0, 1.5)
        emission = glow[..., None] * rc[None, None, :]

    return albedo, height, metallic, roughness, emission


def generate_weapon_pbr_atlas(
    out_dir,
    prefix="weapon",
    atlas_size=1024,
    bevel_u=0.72,
    rune_center_uv=(0.48, 0.50),
    rune_color=(0.12, 0.80, 1.0),
):
    """
    Build a 4-quadrant 1024x1024 PBR texture atlas for Norse weapons:
      Bottom-Left  (U 0..0.5, V 0..0.5): Seamless Ash Wood
      Bottom-Right (U 0.5..1, V 0..0.5): Forged Iron + Crisp Grind Bevel + Frost Rune
      Top-Left     (U 0..0.5, V 0.5..1): Seamless Stitched Leather Grip
      Top-Right    (U 0.5..1, V 0.5..1): Seamless Patinated Bronze Trim
    Returns dict of written PNG paths.
    """
    os.makedirs(out_dir, exist_ok=True)
    S = atlas_size
    H = S // 2

    albedo = np.zeros((S, S, 3), dtype=np.float32)
    height = np.zeros((S, S), dtype=np.float32)
    metallic = np.zeros((S, S), dtype=np.float32)
    roughness = np.ones((S, S), dtype=np.float32) * 0.6
    emission = np.zeros((S, S, 3), dtype=np.float32)

    tiles = {
        (slice(H, S), slice(0, H)): make_ash_wood_tile(H),
        (slice(H, S), slice(H, S)): make_forged_blade_tile(
            H, bevel_u=bevel_u, rune_center_uv=rune_center_uv, rune_color=rune_color
        ),
        (slice(0, H), slice(0, H)): make_leather_wrap_tile(H),
        (slice(0, H), slice(H, S)): make_bronze_tile(H),
    }

    for (ys, xs), (a, h, m, r, e) in tiles.items():
        albedo[ys, xs] = a
        height[ys, xs] = h
        metallic[ys, xs] = m
        roughness[ys, xs] = r
        emission[ys, xs] = e

    # Compute normals per quadrant with horizontal wrap enabled for cylindrical tiles!
    normal = np.zeros((S, S, 3), dtype=np.uint8)
    normal[H:S, 0:H] = height_to_normal(height[H:S, 0:H], strength=3.6, wrap_x=True)
    normal[H:S, H:S] = height_to_normal(height[H:S, H:S], strength=4.2, wrap_x=False)
    normal[0:H, 0:H] = height_to_normal(height[0:H, 0:H], strength=4.5, wrap_x=True)
    normal[0:H, H:S] = height_to_normal(height[0:H, H:S], strength=3.4, wrap_x=True)

    met_smooth = pack_metallic_smoothness(metallic, roughness)

    paths = {
        "albedo": os.path.join(out_dir, f"{prefix}_albedo.png"),
        "normal": os.path.join(out_dir, f"{prefix}_normal.png"),
        "metallic": os.path.join(out_dir, f"{prefix}_metallic.png"),
        "roughness": os.path.join(out_dir, f"{prefix}_roughness.png"),
        "metallic_smoothness": os.path.join(out_dir, f"{prefix}_metallic_smoothness.png"),
        "emission": os.path.join(out_dir, f"{prefix}_emission.png"),
    }

    Image.fromarray((albedo.clip(0, 1) * 255).astype(np.uint8)).save(paths["albedo"])
    Image.fromarray(normal).save(paths["normal"])
    Image.fromarray((metallic.clip(0, 1) * 255).astype(np.uint8)).save(paths["metallic"])
    Image.fromarray((roughness.clip(0, 1) * 255).astype(np.uint8)).save(paths["roughness"])
    Image.fromarray(met_smooth, mode="RGBA").save(paths["metallic_smoothness"])
    Image.fromarray((emission.clip(0, 1) * 255).astype(np.uint8)).save(paths["emission"])

    print(f"[valheim_textures] Wrote 6-map {S}x{S} PBR set ({prefix}_*.png) to {out_dir}")
    return paths


def _extract_foreground_mask(rgba_or_rgb):
    """
    Extract [0..1] foreground alpha mask from RGBA or uniform-background RGB image.
    Uses border-connected flood fill guarded by gradient edges so dark interior
    leather/iron parts are never keyed out on dark studio backdrops.
    """
    from collections import deque

    arr = np.asarray(rgba_or_rgb, dtype=np.float32) / 255.0
    if arr.shape[-1] == 4 and np.min(arr[..., 3]) < 0.95:
        return arr[..., :3], arr[..., 3]

    rgb = arr[..., :3]
    h, w, _ = rgb.shape
    corners = np.concatenate([
        rgb[:6, :6].reshape(-1, 3),
        rgb[:6, -6:].reshape(-1, 3),
        rgb[-6:, :6].reshape(-1, 3),
        rgb[-6:, -6:].reshape(-1, 3),
    ], axis=0)
    bg = np.median(corners, axis=0)
    dist = np.linalg.norm(rgb - bg[None, None, :], axis=-1)

    # Edge magnitude stops flood fill at dark outline contours
    gx = np.abs(np.diff(rgb, axis=1, prepend=rgb[:, :1, :])).mean(axis=-1)
    gy = np.abs(np.diff(rgb, axis=0, prepend=rgb[:1, :, :])).mean(axis=-1)
    edge = gx + gy

    is_bg_candidate = (dist < 0.085) & (edge < 0.055)
    bg_mask = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if is_bg_candidate[0, x]:
            bg_mask[0, x] = True
            q.append((0, x))
        if is_bg_candidate[h - 1, x]:
            bg_mask[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(1, h - 1):
        if is_bg_candidate[y, 0]:
            bg_mask[y, 0] = True
            q.append((y, 0))
        if is_bg_candidate[y, w - 1]:
            bg_mask[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg_mask[ny, nx] and is_bg_candidate[ny, nx]:
                bg_mask[ny, nx] = True
                q.append((ny, nx))

    # Expand foreground softly inward 1px to shave halo
    mask = (~bg_mask).astype(np.float32)
    mask_img = Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(radius=0.8))
    mask = np.asarray(mask_img, dtype=np.float32) / 255.0
    return rgb, mask


def _bleed_rgb_into_background(rgb, mask, iterations=12):
    """Dilate foreground RGB outward into transparent pixels to prevent UV seam halos."""
    out = rgb.copy()
    valid = (mask > 0.5).astype(np.float32)
    for _ in range(iterations):
        acc = np.zeros_like(out)
        wsum = np.zeros((out.shape[0], out.shape[1]), dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            rolled_v = np.roll(valid, (dy, dx), axis=(0, 1))
            rolled_c = np.roll(out, (dy, dx), axis=(0, 1))
            acc += rolled_c * rolled_v[..., None]
            wsum += rolled_v
        fill = (valid < 0.5) & (wsum > 0.0)
        out[fill] = acc[fill] / np.maximum(wsum[fill, None], 1e-4)
        valid[fill] = 1.0
    return out


def concept_to_pbr_maps(concept_path, out_dir, prefix="concept", size=1024, emission_thresh=0.72, organic=False):
    """
    Convert a studio concept PNG into a tightly cropped foreground cutout (`*_cutout.png`)
    plus a synchronized 6-map PBR texture set derived from albedo luminance, chroma, and glow.
    """
    os.makedirs(out_dir, exist_ok=True)
    img = Image.open(concept_path).convert("RGBA")
    rgb, mask = _extract_foreground_mask(img)

    # Tight bounding box around foreground alpha
    ys, xs = np.where(mask > 0.25)
    if len(xs) > 16 and len(ys) > 16:
        pad = 6
        x0 = max(0, int(xs.min()) - pad)
        x1 = min(rgb.shape[1], int(xs.max()) + pad + 1)
        y0 = max(0, int(ys.min()) - pad)
        y1 = min(rgb.shape[0], int(ys.max()) + pad + 1)
        rgb = rgb[y0:y1, x0:x1]
        mask = mask[y0:y1, x0:x1]

    # Save crisp aspect-preserving square padded RGBA cutout (for Image-to-3D input)
    cutout_rgba = np.concatenate([rgb, mask[..., None]], axis=-1)
    crop_img = Image.fromarray((np.clip(cutout_rgba, 0.0, 1.0) * 255).astype(np.uint8), mode="RGBA")
    cw, ch = crop_img.size
    side = int(max(cw, ch) * 1.12)
    sq_img = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq_img.paste(crop_img, ((side - cw) // 2, (side - ch) // 2))
    cutout_path = os.path.join(out_dir, f"{prefix}_cutout.png")
    sq_img.resize((size, size), Image.LANCZOS).save(cutout_path)

    # Use tight-box crop stretched to UV square for bleed/projection onto bounding-box UVs
    uv_crop = crop_img.resize((size, size), Image.LANCZOS)
    cr = np.asarray(uv_crop, dtype=np.float32) / 255.0
    bleed_rgb = _bleed_rgb_into_background(cr[..., :3], cr[..., 3], iterations=18)

    lum = 0.299 * bleed_rgb[..., 0] + 0.587 * bleed_rgb[..., 1] + 0.114 * bleed_rgb[..., 2]
    max_c = np.max(bleed_rgb, axis=-1)
    min_c = np.min(bleed_rgb, axis=-1)
    sat = (max_c - min_c) / np.maximum(max_c, 1e-4)

    # Heuristic PBR material cues from hand-painted concept color:
    # Cool desaturated pixels -> metallic iron/steel; warm rich tones -> wood/leather;
    # vibrant bright glow pixels -> HDR emission. For organic creatures, gate metallic
    # to bright specular armor/plates so dark cool-gray fur stays matte.
    warmth = bleed_rgb[..., 0] - bleed_rgb[..., 2]
    metal = np.clip((0.42 - sat) * 2.5 * np.clip(0.35 - warmth, 0.0, 1.0) * 3.0, 0.05, 0.92)
    if organic:
        metal = np.clip(metal * np.clip((lum - 0.34) * 5.0, 0.0, 1.0), 0.02, 0.78)
        roughness = np.clip(0.84 - 0.45 * metal - 0.10 * lum, 0.25, 0.92)
    else:
        roughness = np.clip(0.75 - 0.52 * metal - 0.12 * lum, 0.18, 0.88)

    # Multi-scale normal detail from luminance micro-contrast
    blur = np.asarray(
        Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=6.0)),
        dtype=np.float32,
    ) / 255.0
    detail_h = np.clip(0.5 + (lum - blur) * 1.8, 0.0, 1.0)
    normal = height_to_normal(detail_h, strength=4.0, wrap_x=False)

    glow_local = np.clip((lum - blur) * 4.5, 0.0, 1.0)
    glow_chroma = np.clip((sat - 0.18) * 3.5, 0.0, 1.0)
    glow_lum = np.clip((lum - 0.50) * 3.0, 0.0, 1.0)
    glow_mask = np.clip(glow_lum * glow_chroma * np.maximum(0.35, glow_local), 0.0, 1.25)
    emission = bleed_rgb * glow_mask[..., None]

    met_smooth = pack_metallic_smoothness(metal, roughness)
    paths = {
        "cutout": cutout_path,
        "albedo": os.path.join(out_dir, f"{prefix}_albedo.png"),
        "normal": os.path.join(out_dir, f"{prefix}_normal.png"),
        "metallic": os.path.join(out_dir, f"{prefix}_metallic.png"),
        "roughness": os.path.join(out_dir, f"{prefix}_roughness.png"),
        "metallic_smoothness": os.path.join(out_dir, f"{prefix}_metallic_smoothness.png"),
        "emission": os.path.join(out_dir, f"{prefix}_emission.png"),
    }
    Image.fromarray((np.clip(bleed_rgb, 0.0, 1.0) * 255).astype(np.uint8)).save(paths["albedo"])
    Image.fromarray(normal).save(paths["normal"])
    Image.fromarray((np.clip(metal, 0.0, 1.0) * 255).astype(np.uint8)).save(paths["metallic"])
    Image.fromarray((np.clip(roughness, 0.0, 1.0) * 255).astype(np.uint8)).save(paths["roughness"])
    Image.fromarray(met_smooth, mode="RGBA").save(paths["metallic_smoothness"])
    Image.fromarray((np.clip(emission, 0.0, 1.0) * 255).astype(np.uint8)).save(paths["emission"])

    print(f"[valheim_textures] Extracted cutout + 6 PBR maps ({prefix}_*.png) to {out_dir}")
    return paths


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description="Generate Valheim PBR atlases or concept PBR maps.")
    parser.add_argument("--out", required=True, help="Output directory")
    parser.add_argument("--prefix", default="weapon", help="Output PNG prefix")
    parser.add_argument("--size", type=int, default=1024, help="Output pixel size")
    parser.add_argument("--bevel-u", type=float, default=0.72, help="Normalized grind transition inside steel quadrant")
    parser.add_argument("--concept", default=None, help="Optional 2D concept PNG to crop & convert into PBR maps")
    parser.add_argument("--organic", action="store_true", help="Gate metallic highlights so dark fur/pelt stays matte")
    args = parser.parse_args()

    if args.concept:
        concept_to_pbr_maps(args.concept, args.out, prefix=args.prefix, size=args.size, organic=args.organic)
    else:
        generate_weapon_pbr_atlas(
            out_dir=args.out,
            prefix=args.prefix,
            atlas_size=args.size,
            bevel_u=args.bevel_u,
        )
