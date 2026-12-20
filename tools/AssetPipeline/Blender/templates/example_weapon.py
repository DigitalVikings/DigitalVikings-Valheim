"""
Template: Headless Blender Weapon Generator (`example_weapon.py`).

Generates a stylized Viking battleaxe FBX + `build_manifest.json` in
`AssetPipeline/Staging/<ModName>/`, ready for `scripts/build-asset-bundle.ps1`.

Usage:
  blender --background --python AssetPipeline/Blender/templates/example_weapon.py -- --mod MyMod
"""

import os
import sys
import argparse
import bpy
import bmesh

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


def build_axe_mesh(name="VikingRuneAxe_Mesh"):
    """Build a multi-part low-poly bearded axe with grip centered at origin (0, 0, 0)."""
    # 1. Haft (cylinder along Z from -0.22m to +0.68m; grip is at origin)
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.020, depth=0.90, location=(0.0, 0.0, 0.23))
    haft = bpy.context.active_object
    haft.name = f"{name}_Haft"
    assign_material(
        haft,
        create_valheim_material("Creature", "JVLmock_Creature_Wood", base_color=(0.24, 0.14, 0.07, 1.0), metallic=0.0, roughness=0.78),
    )

    # 2. Blade head (beveled wedge near top of haft)
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, -0.09, 0.56))
    blade = bpy.context.active_object
    blade.name = f"{name}_Blade"
    blade.scale = (0.025, 0.22, 0.24)
    bpy.ops.object.transform_apply(scale=True)

    # Taper front edge into a sharp axe edge via BMesh
    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(blade.data)
    for v in bm.verts:
        if v.co.y < -0.05:
            v.co.x *= 0.12
            if v.co.z < 0.0:
                v.co.z -= 0.07  # bearded hook
    bmesh.update_edit_mesh(blade.data)
    bpy.ops.object.mode_set(mode="OBJECT")

    assign_material(
        blade,
        create_valheim_material(
            "Creature",
            "JVLmock_Creature_Steel",
            base_color=(0.55, 0.58, 0.62, 1.0),
            metallic=0.85,
            roughness=0.35,
            emission_color=(0.2, 0.85, 1.0, 1.0),
            emission_strength=1.5,
        ),
    )

    # Join into single mesh keeping both material slots
    bpy.ops.object.select_all(action="DESELECT")
    haft.select_set(True)
    blade.select_set(True)
    bpy.context.view_layer.objects.active = haft
    bpy.ops.object.join()
    haft.name = name
    return ensure_clean_mesh(haft)


def main():
    args = parse_args()
    workspace_root = os.path.abspath(os.path.join(BLENDER_LIB, "..", ".."))
    staging_dir = args.out or os.path.join(workspace_root, "AssetPipeline", "Staging", args.mod)

    clear_scene()
    axe = build_axe_mesh("VikingRuneAxe_Mesh")
    bounds = compute_unity_bounds(axe)

    fbx_path = os.path.join(staging_dir, "VikingRuneAxe.fbx")
    export_valheim_fbx(fbx_path, objects=[axe], include_armature=False, bake_anim=False)
    export_valheim_obj(os.path.join(staging_dir, "VikingRuneAxe.obj"), objects=[axe])
    render_preview_sheet(os.path.join(staging_dir, "VikingRuneAxe_preview.png"), objects=[axe])

    write_build_manifest(
        staging_dir,
        bundle_name=args.mod.lower(),
        entries={
            "prefabs": [
                {
                    "name": "VikingRuneAxe",
                    "kind": "weapon",
                    "fbxFile": "VikingRuneAxe.fbx",
                    "shaderSoftRef": "Creature",
                    "collider": bounds,
                    "includeTrail": True,
                }
            ]
        },
    )


if __name__ == "__main__":
    main()
