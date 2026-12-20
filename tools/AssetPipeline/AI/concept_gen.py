"""
Local GPU 2D Concept Art & Multi-View Generator for Valheim Assets (`AssetPipeline/AI/concept_gen.py`).

Uses Black Forest Labs' Apache-2.0 `FLUX.2-klein-4B` (ungated, 4-step distilled) via
`diffusers.Flux2KleinPipeline` on the local NVIDIA RTX GPU (`AssetPipeline/.venv_2d`).
Supports both text-to-image orthographic concept generation (`--preset creature-ortho`)
and image-conditioned editing / back-view turnarounds (`--input-image`).
"""

import os
import sys
import json
import time
import argparse


PRESET_TEMPLATES = {
    "creature-ortho": (
        "Strictly orthographic side profile view facing right, centered full-body {subject}, "
        "all legs and silhouette cleanly separated with zero overlap, flat solid dark charcoal background, "
        "stylized Valheim Norse hand-painted low-poly texture style, crisp readable silhouette, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-legless": (
        "Strictly orthographic side profile view facing right, centered full-body {subject}, "
        "completely limbless legless body with zero legs and zero feet, flat solid dark charcoal background, "
        "stylized Valheim Norse hand-painted low-poly texture style, crisp readable silhouette, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-winged": (
        "Centered clear three-quarter side view facing right of {subject}, "
        "full body and limbs cleanly separated with zero overlap, flat solid dark charcoal background, "
        "stylized Valheim Norse hand-painted low-poly texture style, crisp readable silhouette, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-topdown": (
        "Centered elevated three-quarter top-down view facing right of {subject}, "
        "full symmetrical body and fins clearly visible with zero overlap, flat solid dark charcoal background, "
        "stylized Valheim Norse hand-painted low-poly texture style, crisp readable silhouette, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "poi-concept": (
        "Centered isometric three-quarter studio diorama model of {subject}, "
        "isolated on a small weathered terrain patch floating over a flat solid dark charcoal background, "
        "stylized Valheim Norse hand-painted low-poly game asset style, crisp architectural silhouette, "
        "no text, no labels, no watermark."
    ),
    "prop-ortho": (
        "Centered studio product view of {subject}, flat solid dark charcoal background, "
        "stylized Valheim Norse hand-painted weathered texture, crisp silhouette, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-realistic": (
        "Strictly orthographic side profile view facing right, centered full-body 3D dark Norse fantasy game creature concept render of {subject}, "
        "all legs and silhouette cleanly separated with zero overlap, grounded realistic anatomy and natural weight, "
        "richly textured coarse fur, weathered hide or matte scales with realistic painterly detail, "
        "muted earthy Nordic color palette, moody overcast rim-lit studio lighting on a flat solid dark charcoal background, "
        "realistic digital painting, NOT cartoon, NOT flat vector art, NOT cel-shaded, NOT comic outlines, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-realistic-legless": (
        "Strictly orthographic side profile view facing right, centered full-body 3D dark Norse fantasy game creature concept render of {subject}, "
        "completely limbless serpentine body with ZERO legs, ZERO feet, and ZERO arms, grounded realistic anatomy and heavy coiled muscle weight, "
        "richly textured matte scales or wet skin with realistic painterly detail, muted earthy Nordic palette, "
        "moody overcast rim-lit studio lighting on a flat solid dark charcoal background, "
        "realistic digital painting, NOT cartoon, NOT flat vector art, NOT cel-shaded, NOT comic outlines, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-realistic-aquatic": (
        "Strictly orthographic side profile swimming view facing right, centered full-body 3D dark Norse fantasy marine creature concept render of {subject}, "
        "purely aquatic swimming fish or marine body with fins or tentacles ONLY, strictly ZERO legs, ZERO feet, ZERO claws, ZERO wings, "
        "grounded realistic marine biology and natural proportions, richly textured wet scales, weathered hide or cephalopod skin with realistic painterly detail, "
        "muted earthy Nordic ocean palette, moody overcast rim-lit studio lighting on a flat solid dark charcoal background, "
        "realistic digital painting, NOT cartoon, NOT flat vector art, NOT cel-shaded, NOT comic outlines, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-realistic-3q": (
        "Centered clear three-quarter side view facing right, full-body 3D dark Norse fantasy game creature concept render of {subject}, "
        "full body and limbs cleanly separated with zero overlap, grounded realistic anatomy and natural weight, "
        "richly textured coarse feathers, weathered stone, hide or matte scales with realistic painterly detail, "
        "muted earthy Nordic color palette, moody overcast rim-lit studio lighting on a flat solid dark charcoal background, "
        "realistic digital painting, NOT cartoon, NOT flat vector art, NOT cel-shaded, NOT comic outlines, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "creature-realistic-topdown": (
        "Centered elevated three-quarter top-down view facing right, full-body 3D dark Norse fantasy game creature concept render of {subject}, "
        "full symmetrical body clearly visible with zero overlap, grounded realistic natural anatomy, "
        "richly textured weathered skin, mottled hide, barnacles or carapace with realistic painterly detail, muted earthy Nordic palette, "
        "moody overcast rim-lit studio lighting on a flat solid dark charcoal background, "
        "realistic digital painting, NOT cartoon, NOT flat vector art, NOT cel-shaded, NOT comic outlines, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "humanoid-realistic": (
        "Centered full-body three-quarter front-right 3D dark Norse fantasy game character concept render of {subject}, "
        "standing in a grounded combat-ready A-pose with arms, weapons and legs cleanly separated with zero overlap, "
        "gritty realistic anatomy, heavy believable proportions, richly weathered fur, scales, scarred skin, worn leather, bone and tarnished metal, "
        "muted earthy dark Norse fantasy color palette, moody overcast rim-lit studio lighting on a flat solid dark charcoal background, "
        "realistic digital painting, NOT cartoon, NOT flat vector art, NOT cel-shaded, NOT comic outlines, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "sketchbook-ortho": (
        "Strictly orthographic side profile view facing right, centered full-body {subject}, "
        "all legs and silhouette cleanly separated with zero overlap, flat solid dark charcoal background, "
        "detailed Valheim Norse hand-painted fantasy concept art illustration, rich visible painterly brushwork, "
        "textured layered shading, sculpted fur tufts, weathered scales and crisp readable silhouette, "
        "NOT flat minimalist vector clipart, NOT photorealistic 3D render, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "sketchbook-3q": (
        "Centered clear three-quarter side view facing right of {subject}, "
        "full body and limbs cleanly separated with zero overlap, flat solid dark charcoal background, "
        "detailed Valheim Norse hand-painted fantasy concept art illustration, rich visible painterly brushwork, "
        "textured layered shading, weathered hide, feathers or stone detail and crisp readable silhouette, "
        "NOT flat minimalist vector clipart, NOT photorealistic 3D render, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "sketchbook-legless": (
        "Strictly orthographic side profile view facing right, centered full-body {subject}, "
        "completely limbless serpentine body with ZERO legs and ZERO feet, flat solid dark charcoal background, "
        "detailed Valheim Norse hand-painted fantasy concept art illustration, rich visible painterly brushwork, "
        "textured layered shading, weathered scales and crisp readable silhouette, "
        "NOT flat minimalist vector clipart, NOT photorealistic 3D render, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "sketchbook-aquatic": (
        "Strictly orthographic side profile swimming view facing right, centered full-body {subject}, "
        "purely aquatic swimming body with fins or tentacles ONLY, strictly ZERO legs, ZERO feet, ZERO wings, "
        "flat solid dark charcoal background, detailed Valheim Norse hand-painted fantasy concept art illustration, "
        "rich visible painterly brushwork, textured layered shading, weathered scales and crisp readable silhouette, "
        "NOT flat minimalist vector clipart, NOT photorealistic 3D render, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "sketchbook-topdown": (
        "Centered elevated three-quarter top-down view facing right of {subject}, "
        "full symmetrical body clearly visible with zero overlap, flat solid dark charcoal background, "
        "detailed Valheim Norse hand-painted fantasy concept art illustration, rich visible painterly brushwork, "
        "textured layered shading and crisp readable silhouette, "
        "NOT flat minimalist vector clipart, NOT photorealistic 3D render, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "sketchbook-humanoid": (
        "Centered full-body three-quarter front-right view of {subject}, "
        "standing in a grounded combat-ready A-pose with arms, weapons and legs cleanly separated with zero overlap, "
        "flat solid dark charcoal background, detailed Valheim Norse hand-painted fantasy concept art illustration, "
        "rich visible painterly brushwork, textured layered shading, weathered fur, scales, leather, bone and iron, "
        "crisp readable silhouette, NOT flat minimalist vector clipart, NOT photorealistic 3D render, "
        "no text, no labels, no ground plane, no cast shadow."
    ),
    "raw": "{subject}",
}


def build_prompt(subject, preset="creature-ortho"):
    template = PRESET_TEMPLATES.get(preset, PRESET_TEMPLATES["raw"])
    return template.format(subject=subject.strip())


def _build_mask_image(width, height, mask_path=None, mask_box=None, feather=12):
    from PIL import Image, ImageDraw, ImageFilter

    if mask_path:
        mask = Image.open(mask_path).convert("L").resize((width, height), Image.Resampling.BILINEAR)
    elif mask_box:
        mask = Image.new("L", (width, height), 0)
        draw = ImageDraw.Draw(mask)
        for box_str in str(mask_box).split(";"):
            parts = [float(v.strip()) for v in box_str.split(",") if v.strip()]
            if len(parts) != 4:
                raise ValueError(f"mask_box must be 'x0,y0,x1,y1' normalized 0..1, got: {box_str!r}")
            x0, y0, x1, y1 = parts
            px0, py0 = max(0, int(x0 * width)), max(0, int(y0 * height))
            px1, py1 = min(width, int(x1 * width)), min(height, int(y1 * height))
            draw.rectangle([px0, py0, px1, py1], fill=255)
    else:
        return None

    if feather and feather > 0:
        mask = mask.filter(ImageFilter.GaussianBlur(radius=float(feather)))
    return mask


def run_concept_gen(
    prompt,
    out_png,
    model_id="black-forest-labs/FLUX.2-klein-4B",
    width=1024,
    height=1024,
    steps=4,
    guidance=1.0,
    seed=42,
    input_image=None,
    mask_image=None,
    mask_box=None,
    strength=0.85,
    feather=12,
    cpu_offload=True,
):
    import torch
    from PIL import Image
    from diffusers import Flux2KleinPipeline, Flux2KleinInpaintPipeline

    if not torch.cuda.is_available():
        raise RuntimeError("CUDA GPU not available in AssetPipeline/.venv_2d.")

    t0 = time.time()
    is_inpaint = bool(input_image and (mask_image or mask_box))
    pipe_cls = Flux2KleinInpaintPipeline if is_inpaint else Flux2KleinPipeline
    print(f"[concept_gen] GPU: {torch.cuda.get_device_name(0)} | Loading {model_id} ({pipe_cls.__name__})...")

    pipe = pipe_cls.from_pretrained(
        model_id,
        torch_dtype=torch.bfloat16,
    )
    if cpu_offload:
        pipe.enable_model_cpu_offload()
    else:
        pipe.to("cuda")

    gen = torch.Generator(device="cpu" if cpu_offload else "cuda").manual_seed(seed)
    if is_inpaint:
        base_img = Image.open(input_image).convert("RGB")
        w, h = base_img.size
        mask_pil = _build_mask_image(w, h, mask_path=mask_image, mask_box=mask_box, feather=feather)
        edited = pipe(
            prompt=prompt,
            image=base_img,
            mask_image=mask_pil,
            width=w,
            height=h,
            strength=float(strength),
            num_inference_steps=steps,
            guidance_scale=guidance,
            generator=gen,
        ).images[0]
        image = Image.composite(edited.resize((w, h), Image.Resampling.LANCZOS), base_img, mask_pil)
        width, height = w, h
    else:
        call_kwargs = {
            "prompt": prompt,
            "width": width,
            "height": height,
            "num_inference_steps": steps,
            "guidance_scale": guidance,
            "generator": gen,
        }
        if input_image:
            call_kwargs["image"] = Image.open(input_image).convert("RGB")
        image = pipe(**call_kwargs).images[0]

    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
    image.save(out_png)
    dt = time.time() - t0
    print(f"[concept_gen] Saved {width}x{height} -> {out_png} in {dt:.1f}s")
    return out_png


def run_batch_concept_gen(
    jobs,
    model_id="black-forest-labs/FLUX.2-klein-4B",
    default_width=1280,
    default_height=768,
    default_steps=4,
    default_guidance=1.0,
    cpu_offload=True,
    skip_existing=True,
):
    import torch
    from PIL import Image
    from diffusers import Flux2KleinPipeline, Flux2KleinInpaintPipeline

    if not torch.cuda.is_available():
        raise RuntimeError("CUDA GPU not available in AssetPipeline/.venv_2d.")

    pending = [j for j in jobs if not (skip_existing and os.path.isfile(j["out"]))]
    if not pending:
        print(f"[concept_gen] All {len(jobs)} batch outputs already exist; nothing to generate.")
        return

    gen_jobs = [j for j in pending if not (j.get("input_image") and (j.get("mask") or j.get("mask_box")))]
    inpaint_jobs = [j for j in pending if j.get("input_image") and (j.get("mask") or j.get("mask_box"))]

    def run_group(group_jobs, is_inpaint):
        if not group_jobs:
            return
        pipe_cls = Flux2KleinInpaintPipeline if is_inpaint else Flux2KleinPipeline
        t_load = time.time()
        print(f"[concept_gen] GPU: {torch.cuda.get_device_name(0)} | Loading {model_id} ({pipe_cls.__name__}) for {len(group_jobs)} job(s)...")
        pipe = pipe_cls.from_pretrained(model_id, torch_dtype=torch.bfloat16)
        if cpu_offload:
            pipe.enable_model_cpu_offload()
        else:
            pipe.to("cuda")
        print(f"[concept_gen] Model ready in {time.time() - t_load:.1f}s")

        for idx, job in enumerate(group_jobs, 1):
            t0 = time.time()
            out_png = job["out"]
            w = int(job.get("width", default_width))
            h = int(job.get("height", default_height))
            steps = int(job.get("steps", default_steps))
            guidance = float(job.get("guidance", default_guidance))
            seed = int(job.get("seed", 42))
            preset = job.get("preset", "creature-ortho")
            final_prompt = job["prompt"] if "prompt" in job else build_prompt(job["subject"], preset)

            gen = torch.Generator(device="cpu" if cpu_offload else "cuda").manual_seed(seed)
            if is_inpaint:
                base_img = Image.open(job["input_image"]).convert("RGB")
                bw, bh = base_img.size
                mask_pil = _build_mask_image(
                    bw, bh,
                    mask_path=job.get("mask"),
                    mask_box=job.get("mask_box"),
                    feather=int(job.get("feather", 12)),
                )
                edited = pipe(
                    prompt=final_prompt,
                    image=base_img,
                    mask_image=mask_pil,
                    width=bw,
                    height=bh,
                    strength=float(job.get("strength", 0.85)),
                    num_inference_steps=steps,
                    guidance_scale=guidance,
                    generator=gen,
                ).images[0]
                image = Image.composite(edited.resize((bw, bh), Image.Resampling.LANCZOS), base_img, mask_pil)
                w, h = bw, bh
            else:
                call_kwargs = {
                    "prompt": final_prompt,
                    "width": w,
                    "height": h,
                    "num_inference_steps": steps,
                    "guidance_scale": guidance,
                    "generator": gen,
                }
                if job.get("input_image"):
                    call_kwargs["image"] = Image.open(job["input_image"]).convert("RGB")
                image = pipe(**call_kwargs).images[0]

            os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
            image.save(out_png)
            print(f"[concept_gen] [{idx}/{len(group_jobs)}] Saved {w}x{h} -> {out_png} ({time.time() - t0:.1f}s)", flush=True)

        del pipe
        torch.cuda.empty_cache()

    run_group(gen_jobs, is_inpaint=False)
    run_group(inpaint_jobs, is_inpaint=True)


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Generate local GPU 2D concept art via FLUX.2-klein-4B.")
    p.add_argument("--subject", help="Subject description wrapped by --preset (or use --prompt directly)")
    p.add_argument("--prompt", help="Exact full prompt (overrides --subject and --preset)")
    p.add_argument("--batch-json", help="JSON file containing a list of job dicts ({subject|prompt, out, width, height, seed, preset})")
    p.add_argument("--overwrite", action="store_true", help="Regenerate existing files in --batch-json mode")
    p.add_argument(
        "--preset",
        choices=list(PRESET_TEMPLATES.keys()),
        default="creature-ortho",
        help="Prompt wrapper preset for AssetPipeline Image-to-3D inputs",
    )
    p.add_argument("--out", help="Output .png path (required outside --batch-json mode)")
    p.add_argument("--model", default="black-forest-labs/FLUX.2-klein-4B")
    p.add_argument("--width", type=int, default=1024)
    p.add_argument("--height", type=int, default=1024)
    p.add_argument("--steps", type=int, default=4)
    p.add_argument("--guidance", type=float, default=1.0)
    p.add_argument("--seed", type=int, default=42)
    p.add_argument("--input-image", help="Optional reference image for Image-to-Image editing / turnarounds")
    p.add_argument("--mask", help="Optional grayscale mask PNG (white=inpaint, black=keep) for surgical inpainting")
    p.add_argument("--mask-box", help="Normalized 'x0,y0,x1,y1' (0..1) region(s) separated by ';' for surgical inpainting")
    p.add_argument("--strength", type=float, default=0.85, help="Inpainting denoise strength (0..1)")
    p.add_argument("--feather", type=int, default=12, help="Mask Gaussian feather radius in pixels")
    p.add_argument("--no-offload", action="store_true", help="Keep entire pipeline resident in VRAM instead of CPU offload")
    args = p.parse_args()

    if args.batch_json:
        with open(args.batch_json, "r", encoding="utf-8") as f:
            jobs = json.load(f)
        run_batch_concept_gen(
            jobs=jobs,
            model_id=args.model,
            default_width=args.width,
            default_height=args.height,
            default_steps=args.steps,
            default_guidance=args.guidance,
            cpu_offload=not args.no_offload,
            skip_existing=not args.overwrite,
        )
        sys.exit(0)

    if not args.out:
        p.error("--out is required unless --batch-json is provided.")
    if args.prompt:
        final_prompt = args.prompt
    elif args.subject:
        final_prompt = build_prompt(args.subject, args.preset)
    else:
        p.error("Provide either --subject, --prompt, or --batch-json.")

    print(f"[concept_gen] Prompt: {final_prompt}")
    run_concept_gen(
        prompt=final_prompt,
        out_png=args.out,
        model_id=args.model,
        width=args.width,
        height=args.height,
        steps=args.steps,
        guidance=args.guidance,
        seed=args.seed,
        input_image=args.input_image,
        mask_image=args.mask,
        mask_box=args.mask_box,
        strength=args.strength,
        feather=args.feather,
        cpu_offload=not args.no_offload,
    )
