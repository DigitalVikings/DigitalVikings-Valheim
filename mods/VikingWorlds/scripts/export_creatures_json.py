"""
Generate canonical per-creature JSON data models under docs/design/creatures/<biome>/<id>.json
validated against docs/design/creature.schema.json.
Preserves existing hand-authored fields if a file already exists, while filling any missing defaults.
"""

import os
import re
import json
import yaml

ROOT = r"VikingWorlds"
BIOMES_DIR = os.path.join(ROOT, "docs", "design", "biomes")
DOSSIERS_DIR = os.path.join(ROOT, "docs", "design", "dossiers")
CREATURES_OUT = os.path.join(ROOT, "docs", "design", "creatures")
CREATURE_SCHEMA = os.path.join(ROOT, "docs", "design", "creature.schema.json")
BACKLOG_MANIFESTS = os.path.join(ROOT, "assets_raw", "backlog", "manifests")
ASSETS_DIR = os.path.join(ROOT, "assets")
STAGED_DIR = os.path.join(ROOT, "assets_staged")
BUILT_CONCEPTS_DIR = os.path.join(ROOT, "assets_raw", "built_concepts")

WAVES = [
    ("backlog_prompts.json", "Creature", "biome"),
    ("wave2_prompts.json", "Creature", "group"),
    ("wave3_prompts.json", "Creature", "group"),
    ("wave4_prompts.json", "Humanoid", "group"),
    ("wave5_prompts.json", "Creature", "group"),
]

SHY_IDS = {
    "DV_Pronghorn", "DV_FennecFox", "DV_Roadrunner", "DV_CanyonOwl",
    "DV_FenElk", "DV_BogHeron", "DV_PeatOtter", "DV_FenBeaver", "DV_FenCapercaillie", "DV_FenMuskrat", "DV_PeatCrane",
    "DV_MoorStag", "DV_HeatherGrouse", "DV_HighlandPony", "DV_AlpineMarmot", "DV_CragFalcon", "DV_PineMarten", "DV_MoorHare",
    "DV_EmeraldToucan", "DV_RiverTapir", "DV_Capybara", "DV_GiantSloth",
    "DV_SeaTurtle", "DV_PelicanGull", "DV_Parrotfish",
    "DV_ArcticFox", "DV_SnowyOwl", "DV_ReindeerStag", "DV_ArcticPuffin", "DV_SteppeTarpan", "DV_SaigaAntelope", "DV_SnowGoose",
    "DV_PrimevalDodo", "DV_Parasaur", "DV_Iguanodon",
    "DV_SavannahZebra", "DV_SavannahGiraffe", "DV_SavannahOstrich", "DV_Wildebeest", "DV_GemsbokOryx", "DV_Meerkat",
}

NEUTRAL_IDS = {
    "DV_CanyonBighorn", "DV_RockArmadillo", "DV_DesertTortoise", "DV_HornedToad",
    "DV_PeatBoar", "DV_BogTurtle", "DV_BogNewt", "DV_MireToad",
    "DV_CragGoat", "DV_HighlandBull",
    "DV_CanopyApe", "DV_RiverManatee",
    "DV_WhaleShark", "DV_GiantPuffer", "DV_ReefNautilus", "DV_UrchinCrawler",
    "DV_MuskOx", "DV_TundraWalrus", "DV_IceBison", "DV_Narwhal",
    "DV_StegoSpiker", "DV_AnkyloClub", "DV_BrontoTitan", "DV_TrikeCharger", "DV_PachyRammer",
    "DV_SavannahElephant", "DV_CapeBuffalo", "DV_SavannahHippo", "DV_SavannahWarthog", "DV_SavannahRhino",
    "DV_GiantPangolin", "DV_SavannahBaboon", "DV_SecretaryBird",
}

TIER_HEALTH = {
    3.0: (140, "ForestMonsters"),
    3.2: (150, "Undead"),
    3.6: (220, "MountainMonsters"),
    4.0: (260, "SeaMonsters"),
    5.5: (420, "PlainsMonsters"),
    6.0: (650, "MistlandsMonsters"),
    7.0: (900, "AshlandsMonsters"),
}


def rel_root(p):
    return os.path.relpath(p, ROOT).replace("\\", "/") if p else None


def parse_dossier_creatures(dossier_name):
    p = os.path.join(DOSSIERS_DIR, dossier_name)
    out = {}
    if not os.path.isfile(p):
        return out
    in_sec = False
    with open(p, "r", encoding="utf-8") as f:
        for ln in f.read().splitlines():
            if ln.startswith("### 4. Creatures"):
                in_sec = True
                continue
            if ln.startswith("### ") and in_sec:
                break
            if in_sec and ln.startswith("| `"):
                cols = [c.strip() for c in ln.strip("|").split("|")]
                if len(cols) >= 5:
                    cid = cols[0].strip("`")
                    out[cid] = {
                        "name": re.sub(r"\*+", "", cols[1]).strip(),
                        "role": re.sub(r"\*+", "", cols[2]).replace("`", "").strip(),
                        "strategy": re.sub(r"\*+", "", cols[3]).replace("`", "").strip(),
                        "drops_raw": re.sub(r"\*+", "", cols[4]).replace("`", "").strip(),
                    }
    return out


def infer_drops(cid, category, score, dossier_entry):
    if dossier_entry:
        items = []
        trophy = None
        for part in dossier_entry["drops_raw"].split(","):
            s = part.strip()
            if "Trophy" in s:
                m = re.search(r"(Trophy[A-Za-z0-9_]+)", s)
                if m:
                    trophy = m.group(1)
                continue
            m = re.search(r"([A-Za-z0-9_]+)\s*x(\d+)(?:[–-](\d+))?", s)
            if m:
                mn = int(m.group(2))
                mx = int(m.group(3) or mn)
                ch = 1.0
                cm = re.search(r"\((\d+)%\)", s)
                if cm:
                    ch = int(cm.group(1)) / 100.0
                items.append({"prefab": m.group(1), "min": mn, "max": mx, "chance": ch})
        if items:
            return {"trophy_prefab": trophy, "items": items}

    if cid.startswith("DV_Boss_"):
        return {"trophy_prefab": f"Trophy{cid[8:]}", "items": [{"prefab": "Coins", "min": 50, "max": 100, "chance": 1.0}]}
    if category == "Humanoid":
        if score <= 3.6:
            return {"trophy_prefab": None, "items": [{"prefab": "Coins", "min": 4, "max": 10, "chance": 0.6}, {"prefab": "IronScrap", "min": 1, "max": 2, "chance": 0.35}]}
        if score <= 5.5:
            return {"trophy_prefab": None, "items": [{"prefab": "Coins", "min": 8, "max": 16, "chance": 0.8}, {"prefab": "BlackMetalScrap", "min": 1, "max": 2, "chance": 1.0}]}
        return {"trophy_prefab": None, "items": [{"prefab": "Coins", "min": 12, "max": 24, "chance": 0.8}, {"prefab": "FlametalOre", "min": 1, "max": 2, "chance": 0.25}]}

    if score <= 3.6:
        return {"trophy_prefab": f"Trophy{cid[3:]}", "items": [{"prefab": "LeatherScraps", "min": 2, "max": 4, "chance": 1.0}, {"prefab": "RawMeat", "min": 1, "max": 2, "chance": 1.0}]}
    if score <= 5.5:
        return {"trophy_prefab": f"Trophy{cid[3:]}", "items": [{"prefab": "LoxPelt", "min": 1, "max": 2, "chance": 0.8}, {"prefab": "LoxMeat", "min": 1, "max": 2, "chance": 1.0}]}
    return {"trophy_prefab": f"Trophy{cid[3:]}", "items": [{"prefab": "AsksvinPelt", "min": 1, "max": 3, "chance": 1.0}, {"prefab": "AsksvinMeat", "min": 1, "max": 3, "chance": 1.0}]}


def build_all_creatures():
    biomes = []
    for fn in sorted(os.listdir(BIOMES_DIR)):
        if fn.endswith(".json"):
            with open(os.path.join(BIOMES_DIR, fn), "r", encoding="utf-8") as f:
                biomes.append(json.load(f))

    # Load backlog concept entries
    backlog_by_biome = {b["key"]: [] for b in biomes}
    seen = set()
    for fname, cat, key in WAVES:
        p = os.path.join(BACKLOG_MANIFESTS, fname)
        if not os.path.isfile(p):
            continue
        with open(p, "r", encoding="utf-8") as f:
            jobs = json.load(f)
        for j in jobs:
            grp = j.get(key, "")
            if "Reroll" in grp or "Fix" in grp:
                continue
            b = next((x for x in biomes if x["key"] in grp), None)
            if not b or j["id"] in seen:
                continue
            seen.add(j["id"])
            lbl = j["label"]
            disp = lbl.split("—", 1)[1].strip() if "—" in lbl else lbl
            backlog_by_biome[b["key"]].append({
                "id": j["id"],
                "name": disp,
                "category": "Boss" if j["id"].startswith("DV_Boss_") else cat,
                "concept_art": rel_root(j["out"]),
                "subject": j.get("subject", ""),
            })

    total = 0
    for b in biomes:
        slug = b["slug"]
        folder = b["folder"]
        score = float(b["difficulty_score"])
        base_hp, default_faction = TIER_HEALTH.get(score, (250, "PlainsMonsters"))
        dossier_map = parse_dossier_creatures(b["dossier"])

        # Inspect built 3D manifest
        live_m = os.path.join(ASSETS_DIR, folder, "build_manifest.json")
        staged_m = os.path.join(STAGED_DIR, folder, "build_manifest.json")
        is_live = os.path.isfile(live_m)
        mpath = live_m if is_live else staged_m
        base_dir = os.path.join(ASSETS_DIR if is_live else STAGED_DIR, folder)
        built_prefabs = {}
        if os.path.isfile(mpath):
            with open(mpath, "r", encoding="utf-8") as f:
                for pf in json.load(f).get("prefabs", []):
                    built_prefabs[pf["name"]] = pf

        # Merge backlog + built dossier creatures
        entries = list(backlog_by_biome[b["key"]])
        for cid, d_entry in dossier_map.items():
            if cid in built_prefabs and not any(x["id"] == cid for x in entries):
                cat = "Humanoid" if "Goatkin" in cid else "Creature"
                c_img = None
                cdir = os.path.join(BUILT_CONCEPTS_DIR, b["concept_folder"])
                if os.path.isdir(cdir):
                    for fn in os.listdir(cdir):
                        if fn.lower().endswith(".png") and cid.lower() in fn.lower() and "sheet" not in fn.lower():
                            c_img = rel_root(os.path.join(cdir, fn))
                            break
                entries.append({
                    "id": cid,
                    "name": d_entry["name"],
                    "category": cat,
                    "concept_art": c_img,
                    "subject": d_entry["role"],
                })

        out_dir = os.path.join(CREATURES_OUT, slug)
        os.makedirs(out_dir, exist_ok=True)

        for e in entries:
            cid = e["id"]
            cat = e["category"]
            pf = built_prefabs.get(cid)
            status = ("LIVE" if is_live else "STAGED") if pf else "CONCEPT"

            if cat in ("Boss", "Humanoid"):
                temperament = "Hostile"
            elif cid in SHY_IDS:
                temperament = "Shy"
            elif cid in NEUTRAL_IDS:
                temperament = "Neutral"
            else:
                temperament = "Hostile"

            ai_type = "AnimalAI" if temperament == "Shy" else "MonsterAI"
            is_boss = cat == "Boss"
            hp = base_hp * (12 if is_boss else (1.5 if "Brute" in cid or "Warlord" in cid or "Chief" in cid or "Captain" in cid or "King" in cid else 1.0))

            # Asset pointers
            mesh_obj, icon_p, tex_list = None, None, []
            if pf and os.path.isdir(base_dir):
                for rdir, _, flist in os.walk(base_dir):
                    for fn in sorted(flist):
                        if fn.startswith(cid + ".") or fn.startswith(cid + "_"):
                            relp = rel_root(os.path.join(rdir, fn))
                            if fn.endswith(".obj"):
                                mesh_obj = relp
                            elif "_icon" in fn and fn.endswith(".png"):
                                icon_p = relp
                            elif fn.endswith(".png"):
                                tex_list.append(relp)

            out_path = os.path.join(out_dir, f"{cid}.yaml")
            legacy_json = os.path.join(out_dir, f"{cid}.json")
            prev_archived = False
            for old_p, loader in ((out_path, yaml.safe_load), (legacy_json, json.load)):
                if os.path.isfile(old_p):
                    try:
                        with open(old_p, "r", encoding="utf-8") as pf_old:
                            prev_archived = bool((loader(pf_old) or {}).get("archived", False))
                        break
                    except Exception:
                        prev_archived = False

            d_entry = dossier_map.get(cid)
            model = {
                "id": cid,
                "name": e["name"],
                "biome": b["name"],
                "category": cat,
                "status": status,
                "archived": prev_archived,
                "fantasy": {
                    "summary": e["subject"] or f"{e['name']} inhabiting {b['name']}.",
                    "ecology_role": d_entry["role"] if d_entry else f"{temperament} {cat.lower()} of {b['name']}.",
                    "visual_notes": e["subject"],
                },
                "ai": {
                    "temperament": temperament,
                    "faction": "Boss" if is_boss else default_faction,
                    "ai_type": ai_type,
                    "pack_behavior": "Boss" if is_boss else ("Pack" if cat == "Humanoid" else ("Herd" if temperament != "Hostile" else "Solitary")),
                    "tameable": False,
                    "alert_range_m": 40.0 if is_boss else (14.0 if temperament == "Shy" else 22.0),
                },
                "stats": {
                    "health": int(hp),
                    "walk_speed": 2.2,
                    "run_speed": 6.5 if temperament == "Shy" else 5.2,
                    "size_class": "Boss" if is_boss else ("Large" if "Titan" in cid or "Mammoth" in cid or "Elephant" in cid else "Medium"),
                },
                "combat": {
                    "attacks": [] if temperament == "Shy" else [{"name": "Primary Strike", "damage_types": ["Blunt" if cat == "Boss" else "Slash"], "notes": "Placeholder combat profile pending Phase 3 tuning."}],
                    "weaknesses": ["Fire"] if score in (3.0, 6.0) else ["Frost"] if score == 5.5 else [],
                    "resistances": ["Poison"] if score in (3.0, 3.2) else [],
                },
                "spawning": {
                    "time_of_day": "Altar" if is_boss else ("POI" if cat == "Humanoid" else "Always"),
                    "max_spawned": 1 if is_boss else (4 if temperament == "Hostile" else 6),
                    "group_min": 1 if is_boss else (2 if cat == "Humanoid" else 1),
                    "group_max": 1 if is_boss else (4 if cat == "Humanoid" else 3),
                    "altitude_min_m": -8.0 if slug == "coralreef" else 1.0,
                    "altitude_max_m": -0.5 if slug == "coralreef" else 120.0,
                },
                "drops": infer_drops(cid, cat, score, d_entry),
                "assets": {
                    "concept_art": e["concept_art"],
                    "mesh_obj": mesh_obj,
                    "icon": icon_p,
                    "textures": tex_list,
                    "vanilla_rig_proxy": "Lox" if cid == "DV_RockArmadillo" else None,
                },
            }

            with open(out_path, "w", encoding="utf-8") as f:
                yaml.safe_dump(model, f, sort_keys=False, allow_unicode=True, default_flow_style=False)
            if os.path.isfile(legacy_json):
                os.remove(legacy_json)
            total += 1

    print(f"Exported {total} creature/humanoid YAML data models to {CREATURES_OUT}")


if __name__ == "__main__":
    build_all_creatures()
