"""
Converts raw .jpg/.jpeg spell icons with flat magenta (#FF00FF) backgrounds in
VikingHomage/assets_raw/spells/ into clean 256x256 transparent RGBA PNGs in
VikingHomage/assets/spells/ with border flood-fill keying, wide glow-halo
unmixing, magenta despill, and contact-sheet generation.
"""

import argparse
import math
import os
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation, gaussian_filter, label

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
RAW_DIR = os.path.join(PROJECT_ROOT, "VikingHomage", "assets_raw", "spells")
OUT_DIR = os.path.join(PROJECT_ROOT, "VikingHomage", "assets", "spells")
CONTACT_SHEET_PATH = os.path.join(PROJECT_ROOT, "preview_out", "spell_icons_sheet.png")

TARGET_SIZE = 256


def sample_corner_key(arr: np.ndarray) -> tuple[float, float, float]:
    h, w, _ = arr.shape
    patch = max(4, min(h, w) // 64)
    corners = np.concatenate(
        [
            arr[:patch, :patch].reshape(-1, 3),
            arr[:patch, -patch:].reshape(-1, 3),
            arr[-patch:, :patch].reshape(-1, 3),
            arr[-patch:, -patch:].reshape(-1, 3),
        ],
        axis=0,
    )
    med = np.median(corners, axis=0)
    return float(med[0]), float(med[1]), float(med[2])


def process_icon(in_path: str, out_id: str) -> str:
    img = Image.open(in_path).convert("RGB")
    arr = np.asarray(img, dtype=np.float32) / 255.0
    h, w, _ = arr.shape
    r, g, b = arr[..., 0], arr[..., 1], arr[..., 2]

    kr, kg, kb = sample_corner_key(arr)
    ex = np.minimum(r, b) - g
    rb_diff = np.abs(r - b)

    # Step A: Border flood-fill (including pastel pink/peach glow over magenta) + interior enclosed holes
    magenta_bg = (ex > 0.18) & (r > 0.50) & (b > 0.50) & (rb_diff < 0.20)
    magenta_glow = (r > 0.90) & (b > 0.36) & (r >= b - 0.06) & (g < 0.86) & ((r + b) - 1.5 * g > 0.22)
    cand = magenta_bg | magenta_glow
    labeled, _ = label(cand)
    border_labels = set()
    border_labels.update(np.unique(labeled[0, :]).tolist())
    border_labels.update(np.unique(labeled[-1, :]).tolist())
    border_labels.update(np.unique(labeled[:, 0]).tolist())
    border_labels.update(np.unique(labeled[:, -1]).tolist())
    border_labels.discard(0)

    bg_mask = np.isin(labeled, list(border_labels))
    interior_holes = (ex > 0.55) & (g < 0.22) & (r > 0.82) & (b > 0.82) & (rb_diff < 0.14)
    bg_mask = bg_mask | interior_holes

    # Step B: Tight ink-edge feathering + wide glow-halo unmixing
    edge_iters = max(2, w // 512)
    glow_iters = max(8, w // 48)
    edge = binary_dilation(bg_mask, iterations=edge_iters) & (~bg_mask)
    glow_zone = binary_dilation(bg_mask, iterations=glow_iters) & (~bg_mask)

    alpha = np.where(bg_mask, 0.0, 1.0).astype(np.float32)
    alpha[edge] = np.clip((0.30 - ex[edge]) / 0.22, 0.0, 1.0)

    glow_pixels = glow_zone & (ex > 0.04) & (rb_diff < 0.30) & ((r + b) > 1.15)
    if np.any(glow_pixels):
        alpha_glow = np.clip(1.0 - (ex / 0.72), 0.0, 1.0)
        alpha_glow = gaussian_filter(alpha_glow, sigma=1.0)
        alpha = np.where(glow_pixels, np.minimum(alpha, alpha_glow), alpha)

    # Remove tiny isolated JPEG dust specks in the background
    fg_prelim = alpha > 0.15
    fg_labels, num_fg = label(fg_prelim)
    if num_fg > 1:
        counts = np.bincount(fg_labels.ravel())
        tiny_ids = np.where(counts < 16)[0]
        for tid in tiny_ids:
            if tid == 0:
                continue
            speck = fg_labels == tid
            if np.mean(ex[speck]) > 0.10:
                alpha[speck] = 0.0

    # Unmix background color on semi-transparent glow/edge pixels + despill collar
    unmix_mask = (alpha > 0.01) & (alpha < 0.99)
    r_out = r.copy()
    g_out = g.copy()
    b_out = b.copy()
    if np.any(unmix_mask):
        a_safe = np.maximum(alpha[unmix_mask], 0.06)
        r_out[unmix_mask] = np.clip((r[unmix_mask] - (1.0 - alpha[unmix_mask]) * kr) / a_safe, 0.0, 1.0)
        g_out[unmix_mask] = np.clip((g[unmix_mask] - (1.0 - alpha[unmix_mask]) * kg) / a_safe, 0.0, 1.0)
        b_out[unmix_mask] = np.clip((b[unmix_mask] - (1.0 - alpha[unmix_mask]) * kb) / a_safe, 0.0, 1.0)

    collar = binary_dilation(bg_mask, iterations=3) & (~bg_mask)
    despill_mask = (alpha < 0.99) | (collar & (ex > 0.06))
    excess = np.maximum(0.0, np.minimum(r_out, b_out) - g_out)
    r_out = np.where(despill_mask, np.clip(r_out - excess, 0.0, 1.0), r_out)
    b_out = np.where(despill_mask, np.clip(b_out - excess, 0.0, 1.0), b_out)

    rgba = np.stack([r_out, g_out, b_out, alpha], axis=-1)
    rgba_u8 = np.clip(rgba * 255.0, 0, 255).astype(np.uint8)

    # Step C: Tight crop, pad to square at 86% fill, LANCZOS resize to 256x256
    ys, xs = np.where(alpha > 0.08)
    if len(ys) == 0 or len(xs) == 0:
        raise RuntimeError(f"Icon {out_id} keyed out completely!")

    y0, y1 = int(ys.min()), int(ys.max()) + 1
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    cropped = Image.fromarray(rgba_u8[y0:y1, x0:x1], "RGBA")

    cw, ch = cropped.size
    side = int(round(max(cw, ch) / 0.86))
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    ox = (side - cw) // 2
    oy = (side - ch) // 2
    canvas.paste(cropped, (ox, oy), cropped)

    final_img = canvas.resize((TARGET_SIZE, TARGET_SIZE), Image.Resampling.LANCZOS)
    out_path = os.path.join(OUT_DIR, f"{out_id}.png")
    final_img.save(out_path, "PNG", optimize=True)
    size_kb = os.path.getsize(out_path) / 1024.0
    print(f"Saved {out_id}.png ({cw}x{ch} -> {TARGET_SIZE}x{TARGET_SIZE}, {size_kb:.1f} KB)")
    return out_path


def build_contact_sheet(paths: list[tuple[str, str]]) -> None:
    if not paths:
        return
    os.makedirs(os.path.dirname(CONTACT_SHEET_PATH), exist_ok=True)
    cols = 6
    rows = math.ceil(len(paths) / cols)
    cell_w, cell_h = 160, 184
    sheet = Image.new("RGBA", (cols * cell_w, rows * cell_h), (26, 29, 36, 255))
    draw = ImageDraw.Draw(sheet)

    for idx, (out_id, path) in enumerate(paths):
        r = idx // cols
        c = idx % cols
        x0 = c * cell_w
        y0 = r * cell_h
        icon = Image.open(path).convert("RGBA").resize((128, 128), Image.Resampling.LANCZOS)
        sheet.paste(icon, (x0 + 16, y0 + 12), icon)
        draw.text((x0 + 8, y0 + 148), out_id[:22], fill=(220, 224, 232, 255))

    sheet.save(CONTACT_SHEET_PATH, "PNG")
    print(f"Contact sheet saved to {CONTACT_SHEET_PATH}")


def main() -> None:
    parser = argparse.ArgumentParser(description="Clean magenta-keyed spell icons.")
    parser.add_argument("icons", nargs="*", help="Optional specific raw filenames or spell IDs to process.")
    args = parser.parse_args()

    os.makedirs(OUT_DIR, exist_ok=True)
    raw_files = sorted(
        f for f in os.listdir(RAW_DIR) if f.lower().endswith((".jpg", ".jpeg"))
    )

    if args.icons:
        wanted = {os.path.splitext(x)[0].lower() for x in args.icons}
        raw_files = [f for f in raw_files if os.path.splitext(f)[0].lower() in wanted]

    processed: list[tuple[str, str]] = []
    for fname in raw_files:
        out_id = os.path.splitext(fname)[0]
        out_path = process_icon(os.path.join(RAW_DIR, fname), out_id)
        processed.append((out_id, out_path))

    build_contact_sheet(processed)
    print(f"Processed {len(processed)} spell icons successfully.")


if __name__ == "__main__":
    main()
