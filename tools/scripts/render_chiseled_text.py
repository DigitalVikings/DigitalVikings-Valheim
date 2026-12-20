"""
Chiseled 3D Norse Typography Renderer
Implements true Euclidean Distance Transform (EDT) prism-chisel heightmaps,
surface normal gradient mapping, Blinn-Phong lighting, micro-fracturing,
and multi-pass luminous glow over raw background art.
"""

import sys
import os
import numpy as np
from PIL import Image, ImageFont, ImageDraw, ImageFilter
from scipy.ndimage import distance_transform_edt, gaussian_filter

DEFAULT_FONT_PATH = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "assets", "fonts", "norse", "Norsebold.otf")

def create_chiseled_typography(
    prefix_text="VIKING",
    suffix_text="FOES",
    font_path=DEFAULT_FONT_PATH,
    canvas_size=(256, 256),
    y_pos=195,
    prefix_color=(200, 240, 255),  # Cold frost silver / cyan
    suffix_color=(255, 80, 95),     # Mod-specific accent (e.g. Crimson for Foes)
    prefix_glow=(0, 210, 255),     # Electric cyan glow
    suffix_glow=(255, 40, 60),     # Mod accent glow
    max_depth=5.0,
    base_font_size=28
):
    # Render at 2x supersampling for ultra-crisp edges and sub-pixel chisel
    scale = 2
    W, H = canvas_size[0] * scale, canvas_size[1] * scale
    y_scaled = y_pos * scale
    
    # Measure text and auto-scale font size if needed
    font_size = base_font_size * scale
    font = ImageFont.truetype(font_path, int(font_size))
    
    full_text = f"{prefix_text} {suffix_text}" if suffix_text else prefix_text
    
    # Dummy image to measure bounding boxes
    dummy = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw_dummy = ImageDraw.Draw(dummy)
    
    prefix_box = draw_dummy.textbbox((0, 0), prefix_text + " ", font=font)
    prefix_w = prefix_box[2] - prefix_box[0]
    
    suffix_box = draw_dummy.textbbox((0, 0), suffix_text, font=font) if suffix_text else (0,0,0,0)
    suffix_w = suffix_box[2] - suffix_box[0]
    
    total_w = prefix_w + suffix_w
    max_allowed_w = W - (24 * scale)
    
    while total_w > max_allowed_w and font_size > 14 * scale:
        font_size -= 1
        font = ImageFont.truetype(font_path, int(font_size))
        prefix_box = draw_dummy.textbbox((0, 0), prefix_text + " ", font=font)
        prefix_w = prefix_box[2] - prefix_box[0]
        suffix_box = draw_dummy.textbbox((0, 0), suffix_text, font=font) if suffix_text else (0,0,0,0)
        suffix_w = suffix_box[2] - suffix_box[0]
        total_w = prefix_w + suffix_w

    start_x = (W - total_w) // 2

    # Create masks for prefix and suffix
    mask_prefix_img = Image.new("L", (W, H), 0)
    draw_p = ImageDraw.Draw(mask_prefix_img)
    draw_p.text((start_x, y_scaled), prefix_text, font=font, fill=255)
    
    mask_suffix_img = Image.new("L", (W, H), 0)
    if suffix_text:
        draw_s = ImageDraw.Draw(mask_suffix_img)
        draw_s.text((start_x + prefix_w, y_scaled), suffix_text, font=font, fill=255)
        
    mask_prefix = np.array(mask_prefix_img) > 128
    mask_suffix = np.array(mask_suffix_img) > 128
    mask_total = mask_prefix | mask_suffix

    # 1. Compute Euclidean Distance Transform (Prism Chisel)
    dist_prefix = distance_transform_edt(mask_prefix)
    dist_suffix = distance_transform_edt(mask_suffix)
    dist_total = distance_transform_edt(mask_total)
    
    # Cap height to create flat plateau if stroke is very thick, or peak ridge
    height_prefix = np.clip(dist_prefix, 0, max_depth * scale)
    height_suffix = np.clip(dist_suffix, 0, max_depth * scale)
    height = height_prefix + height_suffix

    # 2. Add fine stone texture & micro-cracks
    np.random.seed(42)
    noise = np.random.normal(0, 0.25, (H, W))
    noise = gaussian_filter(noise, sigma=0.8)
    height_textured = height + (noise * (height > 0))

    # 3. Calculate Surface Normals via Gradient
    gy, gx = np.gradient(height_textured)
    # Normal vector components
    strength = 1.2
    nx = -gx * strength
    ny = -gy * strength
    nz = np.ones_like(nx)
    norm = np.sqrt(nx**2 + ny**2 + nz**2)
    nx /= norm
    ny /= norm
    nz /= norm

    # 4. Directional Light (Top-Left illumination like Valheim/JVL)
    # Light coming from top-left, pointing towards bottom-right
    lx, ly, lz = -0.65, -0.65, 0.75
    l_mag = np.sqrt(lx**2 + ly**2 + lz**2)
    lx, ly, lz = lx / l_mag, ly / l_mag, lz / l_mag

    # Diffuse lighting (N dot L)
    diffuse = np.clip(nx * lx + ny * ly + nz * lz, 0.05, 1.0)

    # Specular Blinn-Phong highlight (white/light glint on ridges)
    # View direction V is (0, 0, 1)
    hx, hy, hz = lx, ly, lz + 1.0
    h_mag = np.sqrt(hx**2 + hy**2 + hz**2)
    hx, hy, hz = hx / h_mag, hy / h_mag, hz / h_mag
    spec = np.clip(nx * hx + ny * hy + nz * hz, 0.0, 1.0) ** 14

    # 5. Base Chisel Color Composition
    out_rgb = np.zeros((H, W, 3), dtype=np.float32)

    # Prefix lighting
    for c in range(3):
        base_c = prefix_color[c] / 255.0
        # Shadow facet gets darker, highlight facet gets bright specular
        c_layer = base_c * (diffuse * 0.85 + 0.2) + (spec * 0.65)
        out_rgb[..., c] += np.clip(c_layer, 0, 1) * mask_prefix

    # Suffix lighting
    for c in range(3):
        base_c = suffix_color[c] / 255.0
        c_layer = base_c * (diffuse * 0.85 + 0.2) + (spec * 0.65)
        out_rgb[..., c] += np.clip(c_layer, 0, 1) * mask_suffix

    # Convert to PIL Image
    chisel_img = Image.fromarray((out_rgb * 255).astype(np.uint8), mode="RGB")
    chisel_img.putalpha(Image.fromarray((mask_total * 255).astype(np.uint8), mode="L"))

    # 6. Generate Multi-Tier Glow & Silhouette Outline
    # Create dark silhouette boundary
    glow_composite = Image.new("RGBA", (W, H), (0, 0, 0, 0))

    # Outer luminous glow passes (cyan for prefix, accent for suffix)
    for radius, alpha in [(14 * scale, 35), (8 * scale, 55), (4 * scale, 90)]:
        # Prefix glow
        p_blur = mask_prefix_img.filter(ImageFilter.GaussianBlur(radius))
        p_glow_layer = Image.new("RGBA", (W, H), prefix_glow + (alpha,))
        glow_composite.paste(p_glow_layer, (0, 0), p_blur)
        
        # Suffix glow
        if suffix_text:
            s_blur = mask_suffix_img.filter(ImageFilter.GaussianBlur(radius))
            s_glow_layer = Image.new("RGBA", (W, H), suffix_glow + (alpha,))
            glow_composite.paste(s_glow_layer, (0, 0), s_blur)

    # Dark stroke outline around glyphs so they pop against ANY background
    outline_mask = mask_total_img = Image.fromarray((mask_total * 255).astype(np.uint8), mode="L")
    dilated_outline = outline_mask.filter(ImageFilter.MaxFilter(int(3.5 * scale)))
    dark_outline = Image.new("RGBA", (W, H), (8, 10, 14, 230))
    
    # Final Layer Assembly:
    # 1. Glow
    # 2. Dark Outline
    # 3. 3D Chisel Glyphs
    final_text_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    final_text_layer.paste(glow_composite, (0, 0), glow_composite)
    final_text_layer.paste(dark_outline, (0, 0), dilated_outline)
    final_text_layer.paste(chisel_img, (0, 0), chisel_img)

    # Downsample back to target canvas size with high quality Lanczos
    return final_text_layer.resize(canvas_size, Image.Resampling.LANCZOS)

def apply_chiseled_title_to_image(
    background_path,
    output_path,
    prefix="VIKING",
    suffix="FOES",
    suffix_color=(255, 80, 95),
    suffix_glow=(255, 40, 60),
    y_pos=200
):
    bg = Image.open(background_path).convert("RGBA").resize((256, 256), Image.Resampling.LANCZOS)
    
    # Subtle soft ground vignette on the lower 25% of background to enhance text legibility
    vignette = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    v_draw = ImageDraw.Draw(vignette)
    for y in range(180, 256):
        alpha = int(((y - 180) / 76.0) ** 1.5 * 140)
        v_draw.line([(0, y), (256, y)], fill=(4, 6, 10, alpha))
        
    bg = Image.alpha_composite(bg, vignette)
    
    text_overlay = create_chiseled_typography(
        prefix_text=prefix,
        suffix_text=suffix,
        suffix_color=suffix_color,
        suffix_glow=suffix_glow,
        y_pos=y_pos
    )
    
    final_img = Image.alpha_composite(bg, text_overlay)
    final_img.save(output_path, "PNG")
    print(f"Saved: {output_path}")

if __name__ == "__main__":
    artifact_dir = "~/.gemini/antigravity/brain/3fbffd9f-2f48-457e-893d-3b9ce3d69b1d"
    
    # 1. Test JVL replica text (J V L)
    jvl_text = create_chiseled_typography(
        prefix_text="J",
        suffix_text="V L",
        prefix_color=(210, 245, 255),
        suffix_color=(210, 245, 255),
        prefix_glow=(0, 225, 255),
        suffix_glow=(0, 225, 255),
        canvas_size=(256, 256),
        y_pos=90,
        base_font_size=58
    )
    # Background for JVL replica
    jvl_bg = Image.new("RGBA", (256, 256), (10, 14, 22, 255))
    Image.alpha_composite(jvl_bg, jvl_text).save(f"{artifact_dir}/chiseled_jvl_replica.png")

    # 2. Test VIKING FOES over dark atmospheric background
    bg_foes = Image.new("RGBA", (256, 256), (12, 16, 24, 255))
    text_foes = create_chiseled_typography(
        prefix_text="VIKING",
        suffix_text="FOES",
        y_pos=195,
        base_font_size=28
    )
    Image.alpha_composite(bg_foes, text_foes).save(f"{artifact_dir}/chiseled_viking_foes_dark.png")

    # 3. Test RESTED RITES directly over RestedRites/icon_raw.png
    apply_chiseled_title_to_image(
        background_path="RestedRites/icon_raw.png",
        output_path=f"{artifact_dir}/chiseled_rested_rites_overlay.png",
        prefix="RESTED",
        suffix="RITES",
        suffix_color=(255, 210, 140),
        suffix_glow=(255, 160, 40),
        y_pos=200
    )

    # 4. Test VIKING HUSBANDRY (long title auto-scale test)
    bg_husb = Image.new("RGBA", (256, 256), (12, 16, 24, 255))
    text_husb = create_chiseled_typography(
        prefix_text="VIKING",
        suffix_text="HUSBANDRY",
        suffix_color=(120, 230, 120),
        suffix_glow=(40, 220, 80),
        y_pos=200,
        base_font_size=28
    )
    Image.alpha_composite(bg_husb, text_husb).save(f"{artifact_dir}/chiseled_viking_husbandry.png")

    print("Generated all chiseled prototypes successfully.")
