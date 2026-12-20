"""
Standardized Keystone Compositor for VikingSkills
Deterministic pipeline: Raw Interior Art -> Circular Aperture Clip -> Master Uniform Border Overlay -> Target 128x128 Game Asset

Usage:
    py scripts/composite_keystone.py --generate-border
    py scripts/composite_keystone.py --input raw.png --output axes_20a.png
    py scripts/composite_keystone.py --all
    py scripts/composite_keystone.py --skill clubs
"""

import sys
import os
import argparse
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
SKILLS_DIR = os.path.join(PROJECT_ROOT, "VikingSkills")

DEFAULT_TEMPLATE_DIR = os.path.join(SKILLS_DIR, "assets_raw", "templates")
DEFAULT_BORDER_PATH = os.path.join(DEFAULT_TEMPLATE_DIR, "keystone_border.png")
DEFAULT_RAW_DIR = os.path.join(SKILLS_DIR, "assets_raw", "keystones")
DEFAULT_OUTPUT_DIR = os.path.join(SKILLS_DIR, "assets", "keystones")

MASTER_SIZE = 1024
TARGET_SIZE = 128


def generate_master_border(output_path=DEFAULT_BORDER_PATH, size=MASTER_SIZE):
    """
    Generates the canonical 3D chiseled Norse stone/bronze keystone border once.
    The resulting PNG has a transparent interior circular aperture and transparent corners.
    """
    os.makedirs(os.path.dirname(output_path), exist_ok=True)

    cx, cy = (size - 1) / 2.0, (size - 1) / 2.0
    yy, xx = np.indices((size, size))
    r = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)

    # Outer radius leaves a 6px anti-aliased safety margin
    r_outer = (size / 2.0) - 6.0
    # Inner aperture radius (~78% of outer radius)
    r_inner = r_outer * 0.785

    ring_mask = (r <= r_outer) & (r >= r_inner)
    dist_edge = distance_transform_edt(ring_mask)
    max_d = np.max(dist_edge)
    h = dist_edge / max_d

    # 3D surface normals
    dy, dx = np.gradient(h)
    nz = np.full_like(h, 0.45)
    norm = np.sqrt(dx ** 2 + dy ** 2 + nz ** 2)
    nx, ny, nz = dx / norm, dy / norm, nz / norm

    # Top-left directional sunlight matching Valheim aesthetic
    lx, ly, lz = -0.65, -0.65, 0.75
    l_len = np.sqrt(lx ** 2 + ly ** 2 + lz ** 2)
    lx, ly, lz = lx / l_len, ly / l_len, lz / l_len
    diffuse = np.maximum(0.12, nx * lx + ny * ly + nz * lz)

    # Blinn-Phong specular glint
    vx, vy, vz = 0.0, 0.0, 1.0
    hx, hy, hz = lx + vx, ly + vy, lz + vz
    h_len = np.sqrt(hx ** 2 + hy ** 2 + hz ** 2)
    hx, hy, hz = hx / h_len, hy / h_len, hz / h_len
    specular = np.maximum(0.0, nx * hx + ny * hy + nz * hz) ** 14

    # Norse aged bronze / dark iron palette
    base_r = 150.0 * diffuse + 115.0 * specular
    base_g = 125.0 * diffuse + 100.0 * specular
    base_b = 92.0 * diffuse + 75.0 * specular

    # Subtle groove/crevice darkening at inner and outer boundaries
    edge_dark = np.clip(dist_edge / 3.5, 0.0, 1.0)
    base_r *= edge_dark
    base_g *= edge_dark
    base_b *= edge_dark

    border_arr = np.zeros((size, size, 4), dtype=np.uint8)
    border_arr[..., 0] = np.clip(base_r, 0, 255).astype(np.uint8)
    border_arr[..., 1] = np.clip(base_g, 0, 255).astype(np.uint8)
    border_arr[..., 2] = np.clip(base_b, 0, 255).astype(np.uint8)

    # Subpixel anti-aliased alpha boundary
    alpha_outer = np.clip(r_outer + 0.5 - r, 0.0, 1.0)
    alpha_inner = np.clip(r - (r_inner - 0.5), 0.0, 1.0)
    border_arr[..., 3] = (alpha_outer * alpha_inner * 255.0).astype(np.uint8)

    border_img = Image.fromarray(border_arr, "RGBA")
    border_img.save(output_path, "PNG")
    print(f"[Keystone] Generated canonical master border: {output_path} ({size}x{size})")
    return border_img


def composite_keystone(
    raw_path,
    output_path,
    border_path=DEFAULT_BORDER_PATH,
    target_size=TARGET_SIZE,
    master_size=MASTER_SIZE
):
    """
    Processes: raw image -> center crop -> circular mask -> master border overlay -> target resolution save.
    """
    if not os.path.exists(border_path):
        generate_master_border(border_path, size=master_size)

    border_img = Image.open(border_path).convert("RGBA")
    if border_img.size != (master_size, master_size):
        border_img = border_img.resize((master_size, master_size), Image.Resampling.LANCZOS)

    raw = Image.open(raw_path).convert("RGBA")

    # 1. Square crop centered on subject
    w, h = raw.size
    min_dim = min(w, h)
    left = (w - min_dim) // 2
    top = (h - min_dim) // 2
    raw_square = raw.crop((left, top, left + min_dim, top + min_dim))
    raw_resized = raw_square.resize((master_size, master_size), Image.Resampling.LANCZOS)

    # 2. Determine inner aperture radius from the border image
    border_alpha = np.array(border_img)[..., 3]
    cx, cy = (master_size - 1) / 2.0, (master_size - 1) / 2.0
    yy, xx = np.indices((master_size, master_size))
    r = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)

    # Aperture boundary where border starts fading in (r_inner)
    inner_pixels = r[border_alpha > 10]
    r_inner = float(inner_pixels.min()) if len(inner_pixels) > 0 else (master_size / 2.0) * 0.785

    # 3. Clip interior art to circle slightly overlapping inner border rim to prevent subpixel seams
    clip_radius = r_inner + 6.0
    mask_alpha = np.clip(clip_radius + 0.5 - r, 0.0, 1.0) * 255.0
    mask_img = Image.fromarray(mask_alpha.astype(np.uint8), "L")

    # 4. Composite: clipped raw interior + master border stamped on top
    canvas = Image.new("RGBA", (master_size, master_size), (0, 0, 0, 0))
    canvas.paste(raw_resized, (0, 0), mask=mask_img)
    canvas.paste(border_img, (0, 0), mask=border_img)

    # 5. Downsample to target game asset size (128x128)
    final_icon = canvas.resize((target_size, target_size), Image.Resampling.LANCZOS)

    os.makedirs(os.path.dirname(output_path), exist_ok=True)
    final_icon.save(output_path, "PNG")
    print(f"[Keystone] Composited: {os.path.basename(raw_path)} -> {output_path} ({target_size}x{target_size})")


def batch_process(raw_dir=DEFAULT_RAW_DIR, output_dir=DEFAULT_OUTPUT_DIR, filter_skill=None):
    if not os.path.exists(raw_dir):
        print(f"[Keystone] Raw directory not found: {raw_dir}")
        return

    count = 0
    for root, dirs, files in os.walk(raw_dir):
        for f in files:
            if not f.lower().endswith((".png", ".jpg", ".jpeg")):
                continue

            rel_path = os.path.relpath(os.path.join(root, f), raw_dir)
            parts = rel_path.split(os.sep)

            if filter_skill:
                if len(parts) > 1 and parts[0].lower() != filter_skill.lower():
                    continue

            raw_file = os.path.join(root, f)
            out_rel = os.path.splitext(rel_path)[0] + ".png"
            out_file = os.path.join(output_dir, out_rel)

            composite_keystone(raw_file, out_file)
            count += 1

    print(f"[Keystone] Batch completed: processed {count} icons.")


def main():
    parser = argparse.ArgumentParser(description="Deterministic Keystone Compositor for VikingSkills")
    parser.add_argument("--generate-border", action="store_true", help="Regenerate master border template")
    parser.add_argument("--border-path", default=DEFAULT_BORDER_PATH, help="Path to master border template PNG")
    parser.add_argument("--input", "-i", help="Path to raw interior PNG/JPG")
    parser.add_argument("--output", "-o", help="Path to output composited PNG")
    parser.add_argument("--skill", "-s", help="Filter batch processing to a specific skill folder")
    parser.add_argument("--all", "-a", action="store_true", help="Batch composite all files from assets_raw to assets")
    parser.add_argument("--size", type=int, default=TARGET_SIZE, help="Output icon resolution (default: 128)")
    args = parser.parse_args()

    if args.generate_border:
        generate_master_border(args.border_path)
        return

    if args.input and args.output:
        composite_keystone(args.input, args.output, border_path=args.border_path, target_size=args.size)
        return

    if args.all or args.skill:
        batch_process(filter_skill=args.skill)
        return

    parser.print_help()


if __name__ == "__main__":
    main()
