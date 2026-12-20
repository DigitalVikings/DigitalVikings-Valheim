"""
Local GPU Image-to-3D Generator for Valheim Assets (`AssetPipeline/AI/image_to_3d.py`).

Uses Hunyuan3D-2mini (0.6B DiT shape pipeline, pure PyTorch + scikit-image marching cubes,
zero C++/MSVC build tools required) on the local NVIDIA RTX GPU (`AssetPipeline/.venv_3d`).
Automatically extracts foreground alpha if input has a solid backdrop and exports `.glb`.
"""

import os
import sys
import time
import subprocess
import argparse


AI_DIR = os.path.dirname(os.path.abspath(__file__))
HY3D_DIR = os.path.join(AI_DIR, ".cache", "Hunyuan3D-2")


def ensure_hy3dgen():
    if not os.path.isdir(os.path.join(HY3D_DIR, "hy3dgen")):
        os.makedirs(os.path.dirname(HY3D_DIR), exist_ok=True)
        print(f"[image_to_3d] Cloning Tencent-Hunyuan/Hunyuan3D-2 source into {HY3D_DIR}...")
        subprocess.check_call(
            ["git", "clone", "--depth", "1", "https://github.com/Tencent-Hunyuan/Hunyuan3D-2.git", HY3D_DIR]
        )
    if HY3D_DIR not in sys.path:
        sys.path.insert(0, HY3D_DIR)


def run_image_to_3d(
    image_path,
    out_glb,
    model_id="tencent/Hunyuan3D-2mini",
    subfolder="hunyuan3d-dit-v2-mini",
    steps=30,
    octree=320,
    seed=42,
):
    ensure_hy3dgen()
    import torch
    from PIL import Image
    from hy3dgen.shapegen import Hunyuan3DDiTFlowMatchingPipeline

    if not torch.cuda.is_available():
        raise RuntimeError("CUDA GPU not available in this Python environment.")

    t0 = time.time()
    print(f"[image_to_3d] GPU: {torch.cuda.get_device_name(0)} | Loading {model_id}/{subfolder}...")

    img = Image.open(image_path).convert("RGBA")
    alpha = img.getchannel("A")
    if alpha.getextrema()[0] >= 250:
        from hy3dgen.rembg import BackgroundRemover
        img = BackgroundRemover()(img.convert("RGB"))

    kwargs = {"use_safetensors": True, "device": "cuda"}
    if subfolder:
        kwargs["subfolder"] = subfolder
    pipe = Hunyuan3DDiTFlowMatchingPipeline.from_pretrained(model_id, **kwargs)

    gen = torch.Generator(device="cuda").manual_seed(seed)
    mesh = pipe(
        image=img,
        num_inference_steps=steps,
        octree_resolution=octree,
        num_chunks=20000,
        generator=gen,
        output_type="trimesh",
    )[0]

    os.makedirs(os.path.dirname(os.path.abspath(out_glb)), exist_ok=True)
    mesh.export(out_glb)
    dt = time.time() - t0
    print(f"[image_to_3d] Exported {len(mesh.faces)} tris -> {out_glb} in {dt:.1f}s")
    return out_glb


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Convert a 2D concept image into a sculpted 3D .glb on local GPU.")
    p.add_argument("--image", required=True, help="Input concept/cutout PNG")
    p.add_argument("--out", required=True, help="Output .glb path")
    p.add_argument("--model", default="tencent/Hunyuan3D-2mini")
    p.add_argument("--subfolder", default="hunyuan3d-dit-v2-mini")
    p.add_argument("--steps", type=int, default=30)
    p.add_argument("--octree", type=int, default=320)
    p.add_argument("--seed", type=int, default=42)
    args = p.parse_args()

    run_image_to_3d(
        args.image,
        args.out,
        model_id=args.model,
        subfolder=args.subfolder,
        steps=args.steps,
        octree=args.octree,
        seed=args.seed,
    )
