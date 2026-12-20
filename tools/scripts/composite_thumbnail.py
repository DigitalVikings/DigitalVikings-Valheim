"""
Standardized 3D Chiseled Norse Thumbnail Compositor
Produces 256x256 Thunderstore package icons with:
- Anchored baseline positioning (fixed distance from bottom edge)
- Edge-to-edge width-filling (left-anchored for full-width, centered for short titles)
- 3D Euclidean Distance Transform (EDT) prism-chisel geometry with Blinn-Phong lighting
- Multi-tier electric luminous aura and dark silhouette boundary for crisp legibility
"""

import sys
import os
import argparse
import numpy as np
from PIL import Image, ImageFont, ImageDraw, ImageFilter
from scipy.ndimage import distance_transform_edt

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
DEFAULT_FONT_PATH = os.path.join(PROJECT_ROOT, "assets", "fonts", "norse", "Norsebold.otf")

# Canonical color profiles for the mod suite
THEME_PRESETS = {
    "FOES": {
        "suffix_color": (255, 35, 70),
        "suffix_glow": (255, 10, 45)
    },
    "WEAPONS": {
        "suffix_color": (255, 145, 10),
        "suffix_glow": (255, 100, 0)
    },
    "CLIMATE": {
        "suffix_color": (45, 185, 255),
        "suffix_glow": (0, 160, 255)
    },
    "HUSBANDRY": {
        "suffix_color": (50, 255, 120),
        "suffix_glow": (10, 240, 70)
    },
    "LIB": {
        "suffix_color": (200, 115, 255),
        "suffix_glow": (170, 70, 255)
    },
    "SKILLS": {
        "suffix_color": (175, 105, 255),
        "suffix_glow": (140, 60, 255)
    },
    "WARDS": {
        "suffix_color": (255, 215, 30),
        "suffix_glow": (255, 190, 0)
    },
    "RESTED": {
        "prefix_color": (255, 248, 235),
        "prefix_glow": (255, 215, 130),
        "suffix_color": (255, 155, 45),
        "suffix_glow": (255, 120, 20)
    }
}

def composite_thumbnail(
    input_path,
    output_path,
    prefix_text="VIKING",
    suffix_text="",
    font_path=DEFAULT_FONT_PATH,
    prefix_color=(130, 245, 255),
    suffix_color=(255, 35, 70),
    prefix_glow=(0, 240, 255),
    suffix_glow=(255, 10, 45),
    target_width=236,
    max_height=42,
    max_font_size=52,
    bottom_margin=12,
    scale=3
):
    W, H = 256 * scale, 256 * scale
    bm_scaled = bottom_margin * scale
    target_w_scaled = target_width * scale
    max_h_scaled = max_height * scale

    has_space = bool(prefix_text and suffix_text)
    full_text = f"{prefix_text} {suffix_text}" if has_space else (prefix_text or suffix_text)
    dummy = Image.new("L", (W * 2, H * 2), 0)
    d = ImageDraw.Draw(dummy)

    # 1. Scale font size to fit target_width or max_height/max_font_size
    sz = 16
    while sz < max_font_size:
        f_next = ImageFont.truetype(font_path, int((sz + 1) * scale))
        bb = d.textbbox((0, 0), full_text, font=f_next)
        w = bb[2] - bb[0]
        h = bb[3] - bb[1]
        if w > target_w_scaled or h > max_h_scaled:
            break
        sz += 1

    font = ImageFont.truetype(font_path, int(sz * scale))
    bb_full = d.textbbox((0, 0), full_text, font=font)
    total_w = bb_full[2] - bb_full[0]

    # 2. Measure prefix and suffix
    prefix_with_space = (prefix_text + " ") if has_space else prefix_text
    bb_p = d.textbbox((0, 0), prefix_with_space, font=font)
    w_prefix = bb_p[2] - bb_p[0]

    # 3. Horizontal placement:
    # Always center text horizontally within W!
    # - When total_w == target_w_scaled (236px), left and right margins are both (256 - 236) / 2 = 10px.
    # - When total_w < target_w_scaled (e.g. VIKINGLIB), left and right margins are equal, perfectly centering the title!
    start_x = (W - total_w) // 2

    # 4. Vertical placement:
    # Fixed bottom margin anchoring: align bottom of glyph bounding box to (H - bm_scaled)
    start_y = (H - bm_scaled) - bb_full[3]

    # Render masks
    mask_p_img = Image.new("L", (W, H), 0)
    dp = ImageDraw.Draw(mask_p_img)
    dp.text((start_x, start_y), prefix_text, font=font, fill=255)

    mask_s_img = Image.new("L", (W, H), 0)
    if suffix_text:
        ds = ImageDraw.Draw(mask_s_img)
        ds.text((start_x + w_prefix, start_y), suffix_text, font=font, fill=255)

    m_p = np.array(mask_p_img) > 128
    m_s = np.array(mask_s_img) > 128
    m_total = m_p | m_s

    # 5. 3D Distance Transform (Prism Bevel)
    dist = distance_transform_edt(m_total)
    max_d = 5.5 * scale
    height = np.clip(dist, 0, max_d)

    # Surface normals
    gy, gx = np.gradient(height)
    strength = 1.35
    nx = -gx * strength
    ny = -gy * strength
    nz = np.ones_like(nx)
    norm = np.sqrt(nx**2 + ny**2 + nz**2)
    nx /= norm
    ny /= norm
    nz /= norm

    # Directional light (top-left)
    lx, ly, lz = -0.65, -0.65, 0.75
    l_mag = np.sqrt(lx**2 + ly**2 + lz**2)
    lx, ly, lz = lx / l_mag, ly / l_mag, lz / l_mag
    diffuse = np.clip(nx * lx + ny * ly + nz * lz, 0.05, 1.0)[..., None]

    # Specular glint
    hx, hy, hz = lx, ly, lz + 1.0
    h_mag = np.sqrt(hx**2 + hy**2 + hz**2)
    hx, hy, hz = hx / h_mag, hy / h_mag, hz / h_mag
    spec = (np.clip(nx * hx + ny * hy + nz * hz, 0.0, 1.0) ** 14)[..., None]

    # Color mapping
    rgb = np.zeros((H, W, 3), dtype=np.float32)
    cp = np.array(prefix_color, dtype=np.float32) / 255.0
    cs = np.array(suffix_color, dtype=np.float32) / 255.0

    layer_p = cp * (diffuse * 0.76 + 0.30) + (spec * 0.90)
    layer_s = cs * (diffuse * 0.76 + 0.30) + (spec * 0.90)

    rgb += np.clip(layer_p, 0, 1) * m_p[..., None]
    rgb += np.clip(layer_s, 0, 1) * m_s[..., None]

    chisel_img = Image.fromarray((rgb * 255).astype(np.uint8), mode="RGB")
    chisel_img.putalpha(Image.fromarray((m_total * 255).astype(np.uint8), mode="L"))

    # Multi-Stage Vibrant Outer Glow
    glow_composite = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    glow_passes = [
        (20 * scale, 50),
        (10 * scale, 95),
        (5 * scale, 160),
        (2 * scale, 220)
    ]

    for m_img, g_col in [(mask_p_img, prefix_glow), (mask_s_img, suffix_glow)]:
        if m_img.getbbox() is None: continue
        for r, a in glow_passes:
            b = m_img.filter(ImageFilter.GaussianBlur(r))
            g_layer = Image.new("RGBA", (W, H), g_col + (a,))
            glow_composite.paste(g_layer, (0, 0), b)

    # Enhanced Dark Silhouette / Shade
    dark_shadow_mask = Image.fromarray((m_total * 255).astype(np.uint8), mode="L").filter(ImageFilter.GaussianBlur(4 * scale))
    dark_shadow = Image.new("RGBA", (W, H), (4, 6, 10, 220))

    outline_size = (int(3.0 * scale) // 2 * 2) + 1
    outline_mask = Image.fromarray((m_total * 255).astype(np.uint8), mode="L").filter(ImageFilter.MaxFilter(outline_size))
    dark_outline = Image.new("RGBA", (W, H), (4, 6, 8, 250))

    # Assemble text composite
    text_comp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    text_comp.paste(dark_shadow, (0, int(2.0 * scale)), dark_shadow_mask)
    text_comp.paste(glow_composite, (0, 0), glow_composite)
    text_comp.paste(dark_outline, (0, 0), outline_mask)
    text_comp.paste(chisel_img, (0, 0), chisel_img)

    fg = text_comp.resize((256, 256), Image.Resampling.LANCZOS)

    # Background loading & soft bottom vignette
    if os.path.exists(input_path):
        bg = Image.open(input_path).convert("RGBA").resize((256, 256), Image.Resampling.LANCZOS)
    else:
        bg = Image.new("RGBA", (256, 256), (10, 14, 22, 255))

    vignette = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    vd = ImageDraw.Draw(vignette)
    for y in range(175, 256):
        prog = (y - 175) / 81.0
        alpha = int(prog ** 1.6 * 145)
        vd.line([(0, y), (256, y)], fill=(4, 6, 10, alpha))

    bg = Image.alpha_composite(bg, vignette)
    final = Image.alpha_composite(bg, fg)

    out_dir = os.path.dirname(output_path)
    if out_dir and not os.path.exists(out_dir):
        os.makedirs(out_dir, exist_ok=True)

    final.save(output_path, "PNG")
    margin_l = start_x // scale
    margin_r = (W - (start_x + total_w)) // scale
    print(f"Generated thumbnail: {output_path} (Font sz: {sz}px, total_w: {total_w//scale}px, margin_l: {margin_l}px, margin_r: {margin_r}px)")

def composite_all():
    mods = [
        ("RestedRites", "RESTED", "RITES"),
        ("VikingLib", "VIKING", "LIB"),
        ("VikingClimate", "VIKING", "CLIMATE"),
        ("VikingFoes", "VIKING", "FOES"),
        ("VikingWeapons", "VIKING", "WEAPONS"),
        ("VikingSkills", "VIKING", "SKILLS"),
        ("VikingWards", "VIKING", "WARDS"),
        ("VikingHusbandry", "VIKING", "HUSBANDRY")
    ]
    for folder, prefix, suffix in mods:
        inp = os.path.join(PROJECT_ROOT, folder, "icon_raw.png")
        out = os.path.join(PROJECT_ROOT, folder, "icon.png")
        if not os.path.exists(inp):
            print(f"Skipping {folder}: {inp} not found yet")
            continue
        
        prefix_c = (130, 245, 255)
        prefix_g = (0, 240, 255)
        suffix_c = (255, 35, 70)
        suffix_g = (255, 10, 45)

        preset_key = suffix.upper() if suffix else prefix.upper()
        if preset_key in THEME_PRESETS:
            p_cfg = THEME_PRESETS[preset_key]
            if "prefix_color" in p_cfg: prefix_c = p_cfg["prefix_color"]
            if "prefix_glow" in p_cfg: prefix_g = p_cfg["prefix_glow"]
            if "suffix_color" in p_cfg: suffix_c = p_cfg["suffix_color"]
            if "suffix_glow" in p_cfg: suffix_g = p_cfg["suffix_glow"]

        composite_thumbnail(
            input_path=inp,
            output_path=out,
            prefix_text=prefix,
            suffix_text=suffix,
            prefix_color=prefix_c,
            suffix_color=suffix_c,
            prefix_glow=prefix_g,
            suffix_glow=suffix_g
        )

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Generate chiseled Norse thumbnail icon.")
    parser.add_argument("--all", action="store_true", help="Process all 8 mods in repository")
    parser.add_argument("--input", "-i", help="Input artwork path")
    parser.add_argument("--output", "-o", help="Output 256x256 PNG path")
    parser.add_argument("--prefix", "-p", default="VIKING", help="Prefix title text")
    parser.add_argument("--suffix", "-s", default="", help="Suffix title text")
    parser.add_argument("--preset", choices=list(THEME_PRESETS.keys()), help="Theme preset name")

    args = parser.parse_args()

    if args.all:
        composite_all()
        sys.exit(0)

    if not args.input or not args.output:
        parser.error("--input and --output are required unless --all is specified")

    prefix_c = (130, 245, 255)
    prefix_g = (0, 240, 255)
    suffix_c = (255, 35, 70)
    suffix_g = (255, 10, 45)

    preset_key = args.preset or args.suffix.upper()
    if preset_key in THEME_PRESETS:
        p_cfg = THEME_PRESETS[preset_key]
        if "prefix_color" in p_cfg: prefix_c = p_cfg["prefix_color"]
        if "prefix_glow" in p_cfg: prefix_g = p_cfg["prefix_glow"]
        if "suffix_color" in p_cfg: suffix_c = p_cfg["suffix_color"]
        if "suffix_glow" in p_cfg: suffix_g = p_cfg["suffix_glow"]

    composite_thumbnail(
        input_path=args.input,
        output_path=args.output,
        prefix_text=args.prefix,
        suffix_text=args.suffix,
        prefix_color=prefix_c,
        suffix_color=suffix_c,
        prefix_glow=prefix_g,
        suffix_glow=suffix_g
    )
