"""
Migrate VikingWorlds from scattered folders (assets/, assets_staged/, assets_raw/, docs/design/)
into the unified convention-over-configuration layout:
  content/biomes/<slug>/
    biome.yaml
    banner.png
    textures/                  (biome terrain PBR maps)
    creatures/<id>/            (config.yaml, concept/, model/, trophy/)
    humanoids/<id>/            (config.yaml, concept/, model/, equipment/, variants/, trophy/)
    pois/<id>/                 (config.yaml, concept/, pieces/)
    flora/<id>/                (config.yaml, concept/, model/)
    props/<id>/                (config.yaml, concept/, model/)
"""

import json
import os
import re
import shutil
import sys
import yaml

ROOT = r"VikingWorlds"
CONTENT_BIOMES = os.path.join(ROOT, "content", "biomes")

ASSETS_DIR = os.path.join(ROOT, "assets")
STAGED_DIR = os.path.join(ROOT, "assets_staged")
BANNERS_DIR = os.path.join(ROOT, "assets_raw", "biome_banners")
BUILT_CONCEPTS_DIR = os.path.join(ROOT, "assets_raw", "built_concepts")
BACKLOG_MANIFESTS = os.path.join(ROOT, "assets_raw", "backlog", "manifests")
BIOME_SCHEMAS_DIR = os.path.join(ROOT, "docs", "design", "biomes")
CREATURES_DIR = os.path.join(ROOT, "docs", "design", "creatures")
DOSSIERS_DIR = os.path.join(ROOT, "docs", "design", "dossiers")
ARCHIVED_ITEMS_PATH = os.path.join(ROOT, "docs", "design", "archived_items.json")

SCRIPTS_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, SCRIPTS_DIR)

import build_wiki  # noqa: E402


def _copy_if_exists(src, dst):
    if src and os.path.isfile(src):
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.copy2(src, dst)
        return True
    return False


def _place_asset_file(src_path, target_dir, prefix):
    """Map <prefix>.obj -> mesh.obj, <prefix>_icon.png -> icon.png, <prefix>_<tex>.png -> textures/<tex>.png, etc."""
    fn = os.path.basename(src_path)
    stem, ext = os.path.splitext(fn)
    ext_low = ext.lower()

    if stem == prefix:
        if ext_low in (".obj", ".fbx", ".mtl", ".glb"):
            dst = os.path.join(target_dir, f"mesh{ext_low}")
        else:
            dst = os.path.join(target_dir, fn)
    elif stem.startswith(prefix + "_"):
        suffix = stem[len(prefix) + 1:]
        if suffix == "icon" and ext_low == ".png":
            dst = os.path.join(target_dir, "icon.png")
        elif suffix.startswith("icon_") and ext_low == ".png":
            dst = os.path.join(target_dir, f"{suffix}.png")
        elif ext_low in (".obj", ".fbx", ".mtl", ".glb"):
            dst = os.path.join(target_dir, f"{suffix.lower()}{ext_low}")
        elif ext_low == ".png":
            dst = os.path.join(target_dir, "textures", f"{suffix}.png")
        else:
            dst = os.path.join(target_dir, fn)
    else:
        dst = os.path.join(target_dir, fn)

    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copy2(src_path, dst)
    return dst


def _collect_prefab_files(biome_slug):
    """Return all 3D asset files for a biome from assets/<slug>/ and assets_staged/<slug>/."""
    files = []
    for base in (os.path.join(ASSETS_DIR, biome_slug), os.path.join(STAGED_DIR, biome_slug)):
        if not os.path.isdir(base):
            continue
        for rdir, _, flist in os.walk(base):
            for fn in sorted(flist):
                if fn == "build_manifest.json" or fn.lower().endswith(".bak.png"):
                    continue
                files.append(os.path.join(rdir, fn))
    return files


def _match_prefix(fn, known_prefixes):
    stem = os.path.splitext(fn)[0]
    best = None
    for p in known_prefixes:
        if stem == p or stem.startswith(p + "_"):
            if best is None or len(p) > len(best):
                best = p
    return best


def main():
    os.makedirs(CONTENT_BIOMES, exist_ok=True)

    archived_set = build_wiki.load_archived_items()
    concepts_by_biome = build_wiki.load_concepts()
    built_by_biome = build_wiki.load_built_prefabs()

    counts = {
        "biomes": 0,
        "creatures": 0,
        "humanoids": 0,
        "pois": 0,
        "flora": 0,
        "props": 0,
        "trophies": 0,
        "terrain_textures": 0,
        "unmatched": [],
    }

    for b in build_wiki.BIOMES:
        bk = b["key"]
        slug = b["slug"]
        b_out = os.path.join(CONTENT_BIOMES, slug)
        os.makedirs(b_out, exist_ok=True)

        # 1. biome.yaml + banner.png
        biome_json_path = os.path.join(BIOME_SCHEMAS_DIR, f"{slug}.json")
        with open(biome_json_path, "r", encoding="utf-8") as f:
            bdata = json.load(f)
        with open(os.path.join(b_out, "biome.yaml"), "w", encoding="utf-8") as f:
            yaml.safe_dump(bdata, f, sort_keys=False, allow_unicode=True, default_flow_style=False)
        _copy_if_exists(
            os.path.join(BANNERS_DIR, f"{slug}_banner.png"),
            os.path.join(b_out, "banner.png"),
        )
        counts["biomes"] += 1

        # Track object directories by id and trophy prefab -> parent object dir
        obj_dirs = {}
        trophy_to_parent = {}

        # 2. Creatures & Humanoids from docs/design/creatures/<slug>/*.yaml
        c_src_dir = os.path.join(CREATURES_DIR, slug)
        if os.path.isdir(c_src_dir):
            for fn in sorted(os.listdir(c_src_dir)):
                if not fn.endswith((".yaml", ".yml")):
                    continue
                with open(os.path.join(c_src_dir, fn), "r", encoding="utf-8") as f:
                    cm = yaml.safe_load(f) or {}

                cid = cm["id"]
                cat = cm.get("category", "Creature")
                sub_bucket = "humanoids" if cat == "Humanoid" else "creatures"
                odir = os.path.join(b_out, sub_bucket, cid)
                os.makedirs(odir, exist_ok=True)

                old_assets = cm.get("assets") or {}
                concept_rel = old_assets.get("concept_art")
                if concept_rel:
                    c_abs = os.path.join(ROOT, concept_rel)
                    _copy_if_exists(c_abs, os.path.join(odir, "concept", "concept.png"))
                    if c_abs.lower().endswith(".png"):
                        _copy_if_exists(c_abs[:-4] + ".bak.png", os.path.join(odir, "concept", "concept.bak.png"))

                # Pure config.yaml (no assets: block!)
                new_cfg = {
                    "id": cid,
                    "name": cm["name"],
                    "biome": cm["biome"],
                    "category": cat,
                    "in_game": cm.get("status") == "LIVE",
                    "archived": bool(cm.get("archived", False)),
                    "fantasy": cm.get("fantasy", {}),
                    "ai": cm.get("ai", {}),
                    "stats": cm.get("stats", {}),
                    "combat": cm.get("combat", {}),
                    "spawning": cm.get("spawning", {}),
                    "drops": cm.get("drops", {}),
                }
                if old_assets.get("vanilla_rig_proxy"):
                    new_cfg["vanilla_rig_proxy"] = old_assets["vanilla_rig_proxy"]
                if cat == "Humanoid":
                    new_cfg["loadouts"] = cm.get("loadouts", [])

                with open(os.path.join(odir, "config.yaml"), "w", encoding="utf-8") as f:
                    yaml.safe_dump(new_cfg, f, sort_keys=False, allow_unicode=True, default_flow_style=False)

                obj_dirs[cid] = odir
                tpref = (cm.get("drops") or {}).get("trophy_prefab")
                if tpref:
                    trophy_to_parent[tpref] = odir
                counts[sub_bucket] += 1

        # 3. POIs from concepts_by_biome
        for c in concepts_by_biome.get(bk, []):
            if c["category"] != "POI":
                continue
            cid = c["id"]
            odir = os.path.join(b_out, "pois", cid)
            os.makedirs(odir, exist_ok=True)
            _copy_if_exists(c["out"], os.path.join(odir, "concept", "concept.png"))
            if c["out"] and c["out"].lower().endswith(".png"):
                _copy_if_exists(c["out"][:-4] + ".bak.png", os.path.join(odir, "concept", "concept.bak.png"))

            poi_cfg = {
                "id": cid,
                "name": c["display"],
                "biome": b["name"],
                "category": "POI",
                "in_game": False,
                "archived": f"{slug}/{cid}" in archived_set,
                "description": c["subject"] or "",
            }
            with open(os.path.join(odir, "config.yaml"), "w", encoding="utf-8") as f:
                yaml.safe_dump(poi_cfg, f, sort_keys=False, allow_unicode=True, default_flow_style=False)
            obj_dirs[cid] = odir
            counts["pois"] += 1

        # 4. Flora & Minerals from dossier
        dossier = build_wiki.parse_dossier(b["dossier"])
        built_map = built_by_biome.get(bk, {"prefabs": {}})["prefabs"]
        for fl in dossier["flora"]:
            fid = fl["id"]
            pf = built_map.get(fid)
            odir = os.path.join(b_out, "flora", fid)
            os.makedirs(odir, exist_ok=True)
            if pf and pf.get("concept_img"):
                _copy_if_exists(pf["concept_img"], os.path.join(odir, "concept", "concept.png"))
            flora_cfg = {
                "id": fid,
                "name": fl["name"],
                "biome": b["name"],
                "category": "Flora",
                "kind": fl["kind"],
                "in_game": bool(pf and pf.get("status") == "LIVE"),
                "archived": f"{slug}/{fid}" in archived_set,
                "description": f"{fl['kind']} — {fl['strategy']}",
                "drops_html": fl["drops_html"],
            }
            with open(os.path.join(odir, "config.yaml"), "w", encoding="utf-8") as f:
                yaml.safe_dump(flora_cfg, f, sort_keys=False, allow_unicode=True, default_flow_style=False)
            obj_dirs[fid] = odir
            counts["flora"] += 1

        # 5. Collect and route all 3D assets (model/, trophy/, props/, terrain textures/)
        biome_files = _collect_prefab_files(slug)
        # Also detect any remaining built props not yet in obj_dirs
        for pname, pf in built_map.items():
            if pname in obj_dirs or pname in trophy_to_parent:
                continue
            # Check if it's a trophy whose name wasn't matched via trophy_prefab
            if "Trophy" in pname:
                # Fallback: attach to first boss or keep in props if no match
                short = pname.replace("DV_Trophy", "").replace("Trophy", "")
                matched_dir = None
                for oid, odir in obj_dirs.items():
                    if short.lower() in oid.lower():
                        matched_dir = odir
                        break
                if matched_dir:
                    trophy_to_parent[pname] = matched_dir
                    continue

            odir = os.path.join(b_out, "props", pname)
            os.makedirs(odir, exist_ok=True)
            if pf.get("concept_img"):
                _copy_if_exists(pf["concept_img"], os.path.join(odir, "concept", "concept.png"))
            prop_cfg = {
                "id": pname,
                "name": pname,
                "biome": b["name"],
                "category": "Prop",
                "in_game": pf.get("status") == "LIVE",
                "archived": f"{slug}/{pname}" in archived_set,
                "description": f"3D {pf['kind']} asset ({pf['shader'] or 'Valheim shader'}) ready for {b['name']}.",
            }
            with open(os.path.join(odir, "config.yaml"), "w", encoding="utf-8") as f:
                yaml.safe_dump(prop_cfg, f, sort_keys=False, allow_unicode=True, default_flow_style=False)
            obj_dirs[pname] = odir
            counts["props"] += 1

        all_prefixes = list(obj_dirs.keys()) + list(trophy_to_parent.keys())
        for fpath in biome_files:
            fn = os.path.basename(fpath)
            if fn.lower().startswith(slug + "_"):
                dst = os.path.join(b_out, "textures", fn)
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                shutil.copy2(fpath, dst)
                counts["terrain_textures"] += 1
                continue

            pref = _match_prefix(fn, all_prefixes)
            if pref in trophy_to_parent:
                _place_asset_file(fpath, os.path.join(trophy_to_parent[pref], "trophy"), pref)
                counts["trophies"] += 1
            elif pref in obj_dirs:
                _place_asset_file(fpath, os.path.join(obj_dirs[pref], "model"), pref)
            else:
                # Fallback: preserve orphaned DV_<Name>_* textures/meshes in props/<Name>/ (archived)
                m = re.match(r"^(DV_[A-Za-z0-9]+?)(?:_[a-z_]+)?\.[^.]+$", fn)
                if m:
                    orphan_id = m.group(1)
                    odir = os.path.join(b_out, "props", orphan_id)
                    os.makedirs(odir, exist_ok=True)
                    cfg_p = os.path.join(odir, "config.yaml")
                    if not os.path.isfile(cfg_p):
                        with open(cfg_p, "w", encoding="utf-8") as cf:
                            yaml.safe_dump({
                                "id": orphan_id,
                                "name": orphan_id,
                                "biome": b["name"],
                                "category": "Prop",
                                "in_game": False,
                                "archived": True,
                                "description": f"Legacy staged texture/asset set for {b['name']}.",
                            }, cf, sort_keys=False, allow_unicode=True)
                    _place_asset_file(fpath, os.path.join(odir, "model"), orphan_id)
                else:
                    counts["unmatched"].append(os.path.relpath(fpath, ROOT))

    print(json.dumps(counts, indent=2))


if __name__ == "__main__":
    main()
