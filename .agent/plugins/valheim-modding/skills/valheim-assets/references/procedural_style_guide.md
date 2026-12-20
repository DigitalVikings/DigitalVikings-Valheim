# Procedural 3D Craft & Style Discipline (Valheim)

Distilled from community best-in-class procedural Valheim modding (`joostliebregts/valheim-storehouse`) for crisp, vanilla-native build pieces, props, and hard-surface geometry authored via headless Blender Python (`bpy`) scripts.

---

## 1. Single `STYLE.md` & Reference Piece Family
- Define one **canonical reference piece** per mod/family and judge every new asset against it at identical scale.
- Enforce **chunky, hand-hewn proportions** with beveled edges (never thin sticks or razor-sharp 90° primitives):
  - Structural posts: `0.12 – 0.16 m`
  - Cross-beams: `0.10 – 0.14 m`
  - Planks & boards: `0.04 – 0.06 m`
  - Heights: low pieces `0.8 – 1.2 m`, tall pieces `2.0 – 2.1 m`, stacked outdoor pieces up to `~2.4 m`.
- Add dark iron bands, corner brackets, and rivet heads where timber meets timber.

## 2. Tiny Shared Atlas on Valheim's `Custom/Piece` Material
- Prefer a single **`128 × 128 px` point-filtered atlas** (~`48 px/m` on timber faces) bound to a copy of Valheim's `Custom/Piece` material (e.g. wood chest material).
- Reuse the same timber grain, end grain, dark iron, and rivet tiles across the whole family instead of inventing new wood tints per piece.
- Any new material (clay, wicker, leather, birch bark, glass) follows the same muted palette logic: slightly desaturated, lighter worn edges, darker crevices — never flat solid color.

## 3. Iterative Numbered Rounds (`_r1`, `_r2`, ..., `_rN`)
- Version procedural piece generators cleanly (`<piece>_r1.py`, `<piece>_r2.py`, …) instead of overwriting prior attempts blindly.
- **Mandatory side-by-side comparison renders**:
  - Render every new piece beside the **canonical reference piece** at identical scale before wiring it into the mod.
  - Render every new round beside its **last 2–3 rounds** (all full/populated) to confirm silhouettes, proportions, and details genuinely improved.

## 4. Automated Zero Z-Fighting Gate & Triangle Budgets
- Check for **coplanar overlapping faces** (same-facing faces lying in the exact same plane) before committing any round.
- Target **`0` coplanar overlaps**, fixed strictly by **geometry** (mm-level insets or offsets), never by shader/depth-bias tricks.
- Keep static frames around `3,000 – 10,000` triangles (and populated composite displays well budgeted for base-scale rendering).

## 5. Gravity & Breaking Symmetry
- Every placed prop or stored item must rest naturally the way gravity leaves it (on the floor, against a wall, or leaning on an earlier copy).
- For mass heaps and clutter, use Blender **rigid-body settling** (`0` clipping, never placed in rigid rows).
- Give every bay/region its own **deterministic random seed** with small yaw/tilt variation so no two heaps or shelves visibly repeat. Humans spot symmetry at a glance.
