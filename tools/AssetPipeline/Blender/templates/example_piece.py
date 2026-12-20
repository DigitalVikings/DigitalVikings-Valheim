"""
Template: Headless Blender Building Piece Generator (`example_piece.py`).

Generates a carved Nordic stone & timber rune pillar (`1m x 2m`), adds Valheim
`$hud_snappoint_*` markers, exports FBX + 4-view preview PNG + `build_manifest.json`.

Usage:
  blender --background --python AssetPipeline/Blender/templates/example_piece.py -- --mod MyMod
"""

import os
import sys
import argparse
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_LIB = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
if BLENDER_LIB not in sys.path:
    sys.path.insert(0, BLENDER_LIB)

from valheim_rig import clear_scene, export_valheim_fbx
from valheim_preview import render_preview_sheet
from valheim_presets import (
    ensure_clean_mesh,
    create_valheim_material,
    assign_material,
    add_snappoint,
    compute_unity_bounds,
    export_valheim_obj,
    write_build_manifest,
)


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--mod", default="ExampleMod")
    parser.add_argument("--out", default=None)
    return parser.parse_args(argv)


def build_pillar_mesh(name="VikingRunePillar_Mesh"):
    """Build a 2m tall stone plinth + carved timber column with base pivot at Z=0."""
    # Stone plinth (0.0m to 0.35m)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 0.175))
    plinth = bpy.context.active_object
    plinth.scale = (0.72, 0.72, 0.35)
    bpy.ops.object.transform_apply(scale=True)
    assign_material(
        plinth,
        create_valheim_material("Piece", "JVLmock_Piece_Stone", base_color=(0.35, 0.36, 0.38, 1.0), metallic=0.0, roughness=0.85),
    )

    # Timber shaft (0.35m to 1.85m)
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.22, depth=1.50, location=(0.0, 0.0, 1.10))
    shaft = bpy.context.active_object
    assign_material(
        shaft,
        create_valheim_material("Piece", "JVLmock_Piece_Wood", base_color=(0.28, 0.17, 0.09, 1.0), metallic=0.0, roughness=0.75),
    )

    # Top capstone (1.85m to 2.00m)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 1.925))
    cap = bpy.context.active_object
    cap.scale = (0.64, 0.64, 0.15)
    bpy.ops.object.transform_apply(scale=True)
    assign_material(
        cap,
        create_valheim_material(
            "Piece",
            "JVLmock_Piece_RuneCap",
            base_color=(0.28, 0.32, 0.36, 1.0),
            metallic=0.2,
            roughness=0.6,
            emission_color=(0.15, 0.85, 1.0, 1.0),
            emission_strength=1.2,
        ),
    )

    bpy.ops.object.select_all(action="DESELECT")
    plinth.select_set(True)
    shaft.select_set(True)
    cap.select_set(True)
    bpy.context.view_layer.objects.active = plinth
    bpy.ops.object.join()
    plinth.name = name
    return ensure_clean_mesh(plinth)


def main():
    args = parse_args()
    workspace_root = os.path.abspath(os.path.join(BLENDER_LIB, "..", ".."))
    staging_dir = args.out or os.path.join(workspace_root, "AssetPipeline", "Staging", args.mod)

    clear_scene()
    pillar = build_pillar_mesh("VikingRunePillar_Mesh")
    bounds = compute_unity_bounds(pillar)

    # Add Valheim snap points
    snaps = [
        add_snappoint("bottom", (0.0, 0.0, 0.0), parent=pillar),
        add_snappoint("top", (0.0, 0.0, 2.0), parent=pillar),
        add_snappoint("north", (0.0, -0.36, 1.0), parent=pillar),
        add_snappoint("south", (0.0, 0.36, 1.0), parent=pillar),
    ]

    fbx_path = os.path.join(staging_dir, "VikingRunePillar.fbx")
    export_valheim_fbx(fbx_path, objects=[pillar] + snaps, include_armature=False, bake_anim=False)
    export_valheim_obj(os.path.join(staging_dir, "VikingRunePillar.obj"), objects=[pillar])
    render_preview_sheet(os.path.join(staging_dir, "VikingRunePillar_preview.png"), objects=[pillar])

    write_build_manifest(
        staging_dir,
        bundle_name=args.mod.lower(),
        entries={
            "prefabs": [
                {
                    "name": "piece_rune_pillar",
                    "kind": "piece",
                    "fbxFile": "VikingRunePillar.fbx",
                    "shaderSoftRef": "Piece",
                    "collider": bounds,
                }
            ]
        },
    )


if __name__ == "__main__":
    main()
