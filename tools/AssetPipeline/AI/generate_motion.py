"""
Local Text-to-Motion generator using MoMask (EricGuo5513/momask-codes) on CUDA.
Generates a .bvh motion file from a natural-language prompt for Blender retargeting.

Usage:
  AssetPipeline/.venv_3d/Scripts/python.exe AssetPipeline/AI/generate_motion.py \
      --prompt "a person throws a heavy right hand uppercut punch" \
      --duration 1.4 \
      --out "AssetPipeline/Staging/VikingWeapons/uppercut_ai.bvh"
"""
import argparse
import glob
import os
import shutil
import subprocess
import sys
import tempfile


def main():
    parser = argparse.ArgumentParser(description="Generate BVH motion from text prompt via local MoMask.")
    parser.add_argument("--prompt", required=True, help="Text description of the motion.")
    parser.add_argument("--duration", type=float, default=1.4, help="Target duration in seconds (at 20 fps).")
    parser.add_argument("--out", required=True, help="Output .bvh file path.")
    parser.add_argument("--seed", type=int, default=42, help="Random seed.")
    args = parser.parse_args()

    script_dir = os.path.dirname(os.path.abspath(__file__))
    momask_dir = os.path.join(script_dir, "momask-codes")
    if not os.path.isdir(momask_dir):
        print(f"[ERROR] MoMask directory not found at {momask_dir}", file=sys.stderr)
        sys.exit(1)

    # HumanML3D runs at 20 fps and expects motion length divisible by 4
    raw_frames = max(20, int(round(args.duration * 20.0)))
    motion_length = ((raw_frames + 3) // 4) * 4

    out_bvh = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(out_bvh), exist_ok=True)

    with tempfile.TemporaryDirectory(prefix="momask_gen_") as tmp_dir:
        prompt_file = os.path.join(tmp_dir, "prompt.txt")
        with open(prompt_file, "w", encoding="utf-8") as f:
            f.write(f"{args.prompt}#{motion_length}\n")

        cmd = [
            sys.executable,
            "gen_t2m.py",
            "--gpu_id", "0",
            "--ext", "dv_gen",
            "--text_path", prompt_file,
            "--seed", str(args.seed),
            "--repeat_times", "1",
        ]
        print(f"[MoMask] Generating '{args.prompt}' ({motion_length} frames @ 20fps)...")
        proc = subprocess.run(cmd, cwd=momask_dir, check=False)

        # Locate generated .bvh under generation/dv_gen/ (gen_t2m writes .bvh before optional .mp4 plot)
        gen_root = os.path.join(momask_dir, "generation", "dv_gen")
        bvh_files = sorted(glob.glob(os.path.join(gen_root, "**", "*.bvh"), recursive=True), key=os.path.getmtime, reverse=True)
        if not bvh_files:
            print(f"[ERROR] No .bvh output found under {gen_root} (exit={proc.returncode})", file=sys.stderr)
            sys.exit(proc.returncode or 1)

        shutil.copy2(bvh_files[0], out_bvh)
        print(f"[MoMask] Saved BVH -> {out_bvh}")


if __name__ == "__main__":
    main()
