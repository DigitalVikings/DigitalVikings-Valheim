"""
Deterministic 8-Region Mask Blót Wheel Slicer & Compositor for VikingHomage
Uses blot_wheel_mask.png (0 or 255 per RGB channel) to slice blot_wheel_master.png
with pixel-exact boundaries:
  - Blue (0,0,255): Odin
  - Magenta (255,0,255): Thor
  - Yellow (255,255,0): Tyr
  - Cyan (0,255,255): Heimdall
  - White (255,255,255): Freya
  - Green (0,255,0): Bowl Iron Rim
  - Red (255,0,0): Bowl Ember Coals
  - Black (0,0,0): Wooden Frame & Spokes (+ exterior)

Usage:
    py scripts/composite_blot_wheel.py
"""

import os
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance
from scipy.ndimage import distance_transform_edt, gaussian_filter, sobel

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)

RAW_DIR = os.path.join(PROJECT_ROOT, "VikingHomage", "assets_raw", "wheel")
OUT_DIR = os.path.join(PROJECT_ROOT, "VikingHomage", "assets", "wheel")
MASTER_PATH = os.path.join(RAW_DIR, "blot_wheel_master.png")
MASK_PATH = os.path.join(RAW_DIR, "blot_wheel_mask.png")
PREVIEW_PATH = os.path.join(PROJECT_ROOT, "preview_out", "blot_wheel_preview.png")
DISFAVOR_CMP_PATH = os.path.join(PROJECT_ROOT, "preview_out", "blot_wheel_disfavor_options.png")

SIZE = 1024
SCALE = SIZE / 512.0
DEITIES = ["odin", "thor", "tyr", "heimdall", "freya"]
DEITY_RGB = {
    "odin": (False, False, True),
    "thor": (True, False, True),
    "tyr": (True, True, False),
    "heimdall": (False, True, True),
    "freya": (True, True, True),
}


def decode_masks(mask_img, size=SIZE):
    m_resized = mask_img.convert("RGB").resize((size, size), Image.Resampling.NEAREST)
    arr = np.array(m_resized)
    r_on = arr[..., 0] > 127
    g_on = arr[..., 1] > 127
    b_on = arr[..., 2] > 127

    masks = {}
    for god, (rr, gg, bb) in DEITY_RGB.items():
        m = (r_on == rr) & (g_on == gg) & (b_on == bb)
        masks[god] = gaussian_filter(m.astype(np.float32), sigma=0.6)

    masks["bowl_rim"] = gaussian_filter(((~r_on) & g_on & (~b_on)).astype(np.float32), sigma=0.6)
    masks["bowl_coals"] = gaussian_filter((r_on & (~g_on) & (~b_on)).astype(np.float32), sigma=0.6)
    masks["frame"] = gaussian_filter(((~r_on) & (~g_on) & (~b_on)).astype(np.float32), sigma=0.6)
    return masks


def make_disfavor_variant(master_512, mask, god_name, mode):
    dist_in = distance_transform_edt(mask > 0.5).astype(np.float32)

    if mode == "frosted":
        # Option A: -100% sat, -35% lightness + scaled spread scatter + cold ash tint
        base = ImageEnhance.Color(master_512).enhance(0.0)
        base = ImageEnhance.Brightness(base).enhance(0.65)
        arr = np.array(base, dtype=np.float32)
        rng = np.random.default_rng(seed=100 + DEITIES.index(god_name))
        yy, xx = np.indices((SIZE, SIZE))
        rad_px = max(3, int(round(3.0 * SCALE)))
        dy = rng.integers(-rad_px, rad_px + 1, size=(SIZE, SIZE))
        dx = rng.integers(-rad_px, rad_px + 1, size=(SIZE, SIZE))
        sy = np.clip(yy + dy, 0, SIZE - 1)
        sx = np.clip(xx + dx, 0, SIZE - 1)
        scattered = arr[sy, sx]
        scattered[..., 0] *= 0.94
        scattered[..., 1] *= 0.96
        scattered[..., 2] *= 1.03
        scattered[..., 3] = mask * 255.0
        return Image.fromarray(np.clip(scattered, 0, 255).astype(np.uint8), "RGBA")

    if mode == "soot":
        # Option B: -100% sat, -45% lightness + heavy dark soot blur creeping inward from edges
        base = ImageEnhance.Color(master_512).enhance(0.0)
        base = ImageEnhance.Brightness(base).enhance(0.55)
        arr = np.array(base, dtype=np.float32)
        soot_fade = np.clip(dist_in / 28.0, 0.14, 1.0)
        arr[..., 0] *= soot_fade
        arr[..., 1] *= soot_fade
        arr[..., 2] *= soot_fade
        arr[..., 3] = mask * 255.0
        return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")

    # Option C ("evil_red"): -100% sat, -48% lightness + smoldering crimson-red inner edge blur
    base = ImageEnhance.Color(master_512).enhance(0.0)
    base = ImageEnhance.Brightness(base).enhance(0.52)
    arr = np.array(base, dtype=np.float32)
    red_edge = np.clip(1.0 - dist_in / 22.0, 0.0, 1.0) * 0.72
    arr[..., 0] = arr[..., 0] * (1.0 - red_edge) + 185.0 * red_edge
    arr[..., 1] = arr[..., 1] * (1.0 - red_edge) + 22.0 * red_edge
    arr[..., 2] = arr[..., 2] * (1.0 - red_edge) + 18.0 * red_edge
    arr[..., 3] = mask * 255.0
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")


def make_sector_variants(master_512, mask, god_name):
    dist_in = distance_transform_edt(mask > 0.5).astype(np.float32)
    edge_vignette = np.clip(dist_in / 18.0, 0.45, 1.0)

    # 1. Dim (Dormant / 0% favor): -100% sat, -50% lightness + subtle dark edge blur
    dim_pil = ImageEnhance.Color(master_512).enhance(0.0)
    dim_pil = ImageEnhance.Brightness(dim_pil).enhance(0.50)
    dim_arr = np.array(dim_pil, dtype=np.float32)
    dim_arr[..., 0] *= edge_vignette
    dim_arr[..., 1] *= edge_vignette
    dim_arr[..., 2] *= edge_vignette
    dim_arr[..., 3] = mask * 255.0
    Image.fromarray(np.clip(dim_arr, 0, 255).astype(np.uint8), "RGBA").save(
        os.path.join(OUT_DIR, f"sector_{god_name}_dim.png")
    )

    # 2. Lit (Fully Charged): unmodified master artwork slice
    lit_arr = np.array(master_512, dtype=np.float32)
    lit_arr[..., 3] = mask * 255.0
    Image.fromarray(np.clip(lit_arr, 0, 255).astype(np.uint8), "RGBA").save(
        os.path.join(OUT_DIR, f"sector_{god_name}_lit.png")
    )

    # 3. Glow: transparent no-op
    Image.fromarray(np.zeros((SIZE, SIZE, 4), dtype=np.uint8), "RGBA").save(
        os.path.join(OUT_DIR, f"sector_{god_name}_glow.png")
    )

    # 4. Petrified (Disfavored): save Option A (frosted) as active default
    make_disfavor_variant(master_512, mask, god_name, "frosted").save(
        os.path.join(OUT_DIR, f"sector_{god_name}_petrified.png")
    )


def make_wheel_frame(master_512, frame_mask):
    c = (SIZE - 1) / 2.0
    yy, xx = np.indices((SIZE, SIZE), dtype=np.float32)
    r = np.sqrt((xx - c) ** 2 + (yy - c) ** 2)
    outer_cut = np.clip((SIZE * (251.5 / 512.0) - r + 1.5) / 3.0, 0.0, 1.0)

    arr = np.array(master_512, dtype=np.float32)
    arr[..., 3] = frame_mask * outer_cut * 255.0
    frame = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    frame.save(os.path.join(OUT_DIR, "wheel_frame.png"))
    return frame


def make_overlays(masks):
    c = (SIZE - 1) / 2.0
    yy, xx = np.indices((SIZE, SIZE), dtype=np.float32)
    theta = (np.degrees(np.arctan2(xx - c, -(yy - c))) + 360.0) % 360.0
    bowl_rim = masks["bowl_rim"]

    for idx, god_name in enumerate(DEITIES):
        m = masks[god_name]
        dist_in = distance_transform_edt(m > 0.5).astype(np.float32)
        # Pure-white tintable inner-edge glow strictly inside the deity's pane mask
        rim_glow = (np.clip(1.0 - dist_in / (13.0 * SCALE), 0.0, 1.0) ** 1.4) * m
        sel_arr = np.zeros((SIZE, SIZE, 4), dtype=np.float32)
        sel_arr[..., 0] = 255.0
        sel_arr[..., 1] = 255.0
        sel_arr[..., 2] = 255.0
        sel_arr[..., 3] = rim_glow * 220.0
        Image.fromarray(np.clip(sel_arr, 0, 255).astype(np.uint8), "RGBA").save(
            os.path.join(OUT_DIR, f"select_{god_name}.png")
        )

        # Zero-bleed directional sheen strictly on bowl_rim (Green mask)
        diff = ((theta - idx * 72.0 + 180.0) % 360.0) - 180.0
        ang_w = np.clip(1.0 - np.abs(diff) / 40.0, 0.0, 1.0)
        aff_alpha = gaussian_filter(bowl_rim * ang_w, sigma=1.5) * (bowl_rim > 0.5)
        aff_arr = np.zeros((SIZE, SIZE, 4), dtype=np.float32)
        aff_arr[..., 0] = 255.0
        aff_arr[..., 1] = 185.0
        aff_arr[..., 2] = 80.0
        aff_arr[..., 3] = np.clip(aff_alpha * 1.15, 0.0, 1.0) * 160.0
        Image.fromarray(np.clip(aff_arr, 0, 255).astype(np.uint8), "RGBA").save(
            os.path.join(OUT_DIR, f"affinity_{god_name}.png")
        )


def make_bowl_and_embers(master_full, mask_full):
    mw, mh = master_full.size
    frac = 140.0 / 512.0
    side = int(round(min(mw, mh) * frac))
    left = (mw - side) // 2
    top = (mh - side) // 2

    bowl_crop = master_full.crop((left, top, left + side, top + side))
    mask_crop = mask_full.convert("RGB").crop((left, top, left + side, top + side))
    bs = side
    marr = np.array(mask_crop)
    is_rim = (marr[..., 0] <= 127) & (marr[..., 1] > 127) & (marr[..., 2] <= 127)
    is_coals = (marr[..., 0] > 127) & (marr[..., 1] <= 127) & (marr[..., 2] <= 127)
    bowl_alpha = gaussian_filter((is_rim | is_coals).astype(np.float32), sigma=0.8)

    barr = np.array(bowl_crop, dtype=np.float32)
    barr[..., 3] = bowl_alpha * 255.0
    bowl_img = Image.fromarray(np.clip(barr, 0, 255).astype(np.uint8), "RGBA")
    bowl_img.save(os.path.join(OUT_DIR, "combustion_bowl.png"))

    # Extract sharp glowing ridges/crevices between individual coals inside bowl_coals
    r_ch, g_ch, b_ch = barr[..., 0], barr[..., 1], barr[..., 2]
    lum = 0.299 * r_ch + 0.587 * g_ch + 0.114 * b_ch
    gx = sobel(lum, axis=1)
    gy = sobel(lum, axis=0)
    crevice_edges = np.clip((np.hypot(gx, gy) - 22.0) / 115.0, 0.0, 1.0)
    ember_heat = np.clip((r_ch - b_ch * 1.25) / 110.0, 0.0, 1.0)
    ridges = np.clip(np.maximum(ember_heat * 0.95, crevice_edges * ember_heat * 1.35), 0.0, 1.0) * is_coals.astype(np.float32)
    ridge_bloom = np.clip(ridges * 0.95 + gaussian_filter(ridges, sigma=1.0) * 0.55, 0.0, 1.0) * is_coals.astype(np.float32)
    glow_arr = np.zeros((bs, bs, 4), dtype=np.float32)
    glow_arr[..., 0] = 255.0
    glow_arr[..., 1] = np.clip(115.0 + 130.0 * ridges, 0, 255)
    glow_arr[..., 2] = np.clip(25.0 + 75.0 * ridges, 0, 255)
    glow_arr[..., 3] = ridge_bloom * 245.0
    Image.fromarray(np.clip(glow_arr, 0, 255).astype(np.uint8), "RGBA").save(
        os.path.join(OUT_DIR, "bowl_embers_glow.png")
    )
    return bowl_img


def compose_wheel_sample(master_512, masks, frame_img, bowl_img, disfavor_mode):
    canvas = Image.new("RGBA", (SIZE, SIZE), (24, 22, 20, 255))
    for god in DEITIES:
        if god == "thor":
            canvas.alpha_composite(Image.open(os.path.join(OUT_DIR, f"sector_{god}_dim.png")))
        elif god == "tyr":
            canvas.alpha_composite(make_disfavor_variant(master_512, masks[god], god, disfavor_mode))
        else:
            canvas.alpha_composite(Image.open(os.path.join(OUT_DIR, f"sector_{god}_lit.png")))

    sel_odin = Image.open(os.path.join(OUT_DIR, "select_odin.png")).convert("RGBA")
    sarr = np.array(sel_odin, dtype=np.float32)
    sarr[..., 0] = 89.0
    sarr[..., 1] = 199.0
    sarr[..., 2] = 255.0
    canvas.alpha_composite(Image.fromarray(sarr.astype(np.uint8), "RGBA"))
    canvas.alpha_composite(frame_img)

    bowl_px = int(round(SIZE * 140.0 / 512.0))
    bowl_scaled = bowl_img.resize((bowl_px, bowl_px), Image.Resampling.LANCZOS)
    boff = (SIZE - bowl_px) // 2
    canvas.alpha_composite(bowl_scaled, (boff, boff))
    canvas.alpha_composite(Image.open(os.path.join(OUT_DIR, "affinity_odin.png")))
    return canvas


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(os.path.dirname(PREVIEW_PATH), exist_ok=True)

    master_full = Image.open(MASTER_PATH).convert("RGBA")
    mask_full = Image.open(MASK_PATH)
    master_512 = master_full.resize((SIZE, SIZE), Image.Resampling.LANCZOS)
    masks = decode_masks(mask_full, SIZE)

    for god in DEITIES:
        make_sector_variants(master_512, masks[god], god)

    frame_img = make_wheel_frame(master_512, masks["frame"])
    make_overlays(masks)
    bowl_img = make_bowl_and_embers(master_full, mask_full)

    compose_wheel_sample(master_512, masks, frame_img, bowl_img, "frosted").save(PREVIEW_PATH)

    # 3-option Disfavor comparison sheet (Tyr bottom-right shows A / B / C)
    sheet = Image.new("RGBA", (SIZE * 3, SIZE + 40), (20, 18, 16, 255))
    draw = ImageDraw.Draw(sheet)
    labels = [("frosted", "A: Frosted / Spread-Noise"), ("soot", "B: Soot-Blackened"), ("evil_red", "C: Evil Red-Edge Blur")]
    for idx, (mode, label) in enumerate(labels):
        sample = compose_wheel_sample(master_512, masks, frame_img, bowl_img, mode)
        sheet.alpha_composite(sample, (idx * SIZE, 40))
        draw.text((idx * SIZE + 16, 12), label, fill=(235, 220, 190, 255))
    sheet.save(DISFAVOR_CMP_PATH)
    print(f"Generated Blót Wheel assets + disfavor comparison at {DISFAVOR_CMP_PATH}")


if __name__ == "__main__":
    main()
