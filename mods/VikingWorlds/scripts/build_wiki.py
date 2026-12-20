"""
Generate the VikingWorlds Biome Wiki from the unified content/biomes/ layout:
  - docs/wiki/index.html             (Vanilla -> Custom Biome Progression Matrix)
  - docs/wiki/biomes/<slug>.html     (Overview: Readme, Creatures, Humanoids, POIs, Flora/Minerals, Props)
  - docs/wiki/items/<id>.html        (Dedicated detail page + editor + inpainting + Open Config)
  - docs/review/ASSET_INVENTORY.md   (Markdown summary table)
"""

import html
import json
import os
import yaml

ROOT = r"VikingWorlds"
CONTENT_BIOMES_DIR = os.path.join(ROOT, "content", "biomes")
BIOME_SCHEMA_PATH = os.path.join(ROOT, "docs", "design", "biomes.schema.json")
CREATURE_SCHEMA_PATH = os.path.join(ROOT, "docs", "design", "creature.schema.json")
WIKI_DIR = os.path.join(ROOT, "docs", "wiki")
WIKI_BIOMES_DIR = os.path.join(WIKI_DIR, "biomes")
WIKI_ITEMS_DIR = os.path.join(WIKI_DIR, "items")
INVENTORY_MD = os.path.join(ROOT, "docs", "review", "ASSET_INVENTORY.md")

BUCKET_META = [
    ("creatures", "Creature"),
    ("humanoids", "Humanoid"),
    ("pois", "POI"),
    ("flora", "Flora / Mineral"),
    ("props", "Prop"),
]


def rel_url(target_abs, from_dir):
    url = os.path.relpath(target_abs, from_dir).replace("\\", "/")
    if target_abs.lower().endswith((".png", ".jpg", ".jpeg", ".webp")) and os.path.isfile(target_abs):
        url += f"?v={int(os.path.getmtime(target_abs))}"
    return url


def load_biomes():
    with open(BIOME_SCHEMA_PATH, "r", encoding="utf-8") as f:
        schema = json.load(f)
    req_keys = set(schema.get("required", []))
    allowed_keys = set(schema.get("properties", {}).keys())

    biomes = []
    if not os.path.isdir(CONTENT_BIOMES_DIR):
        return biomes

    for slug in sorted(os.listdir(CONTENT_BIOMES_DIR)):
        byaml = os.path.join(CONTENT_BIOMES_DIR, slug, "biome.yaml")
        if not os.path.isfile(byaml):
            continue
        with open(byaml, "r", encoding="utf-8") as f:
            data = yaml.safe_load(f) or {}
        missing = req_keys - set(data.keys())
        extra = set(data.keys()) - allowed_keys
        if missing or extra:
            raise ValueError(f"Biome schema mismatch in {slug}/biome.yaml: missing={missing}, extra={extra}")
        data["accent"] = data["accent_color"]
        data["tier"] = data["difficulty_label"]
        data["race"] = data["faction_race"]
        data["tagline"] = data["summary"]
        biomes.append(data)
    biomes.sort(key=lambda x: x["key"])
    return biomes


def _collect_rel_files(base_dir):
    out = []
    if not os.path.isdir(base_dir):
        return out
    for rdir, _, flist in os.walk(base_dir):
        for fn in sorted(flist):
            if fn.lower().endswith(".bak.png"):
                continue
            out.append(os.path.relpath(os.path.join(rdir, fn), ROOT).replace("\\", "/"))
    return out


def discover_object_assets(obj_dir):
    concept_png = os.path.join(obj_dir, "concept", "concept.png")
    icon_png = os.path.join(obj_dir, "model", "icon.png")
    if not os.path.isfile(icon_png):
        alt_icon = os.path.join(obj_dir, "trophy", "icon.png")
        icon_png = alt_icon if os.path.isfile(alt_icon) else None

    files = []
    for sub in ("model", "trophy", "equipment", "variants", "pieces"):
        files.extend(_collect_rel_files(os.path.join(obj_dir, sub)))

    trophy_files = _collect_rel_files(os.path.join(obj_dir, "trophy"))
    equip_dir = os.path.join(obj_dir, "equipment")
    equipment_names = sorted(os.listdir(equip_dir)) if os.path.isdir(equip_dir) else []
    var_dir = os.path.join(obj_dir, "variants")
    variant_names = sorted(os.listdir(var_dir)) if os.path.isdir(var_dir) else []

    return {
        "concept_img": concept_png if os.path.isfile(concept_png) else None,
        "icon": icon_png if (icon_png and os.path.isfile(icon_png)) else None,
        "files": files,
        "trophy_files": trophy_files,
        "equipment_names": [e for e in equipment_names if os.path.isdir(os.path.join(equip_dir, e))],
        "variant_names": [v for v in variant_names if os.path.isdir(os.path.join(var_dir, v))],
    }


def load_biome_objects(slug):
    with open(CREATURE_SCHEMA_PATH, "r", encoding="utf-8") as f:
        c_schema = json.load(f)
    c_req = set(c_schema.get("required", []))
    c_allowed = set(c_schema.get("properties", {}).keys())

    bdir = os.path.join(CONTENT_BIOMES_DIR, slug)
    buckets = {b: [] for b, _ in BUCKET_META}

    for bucket, section_label in BUCKET_META:
        sub_dir = os.path.join(bdir, bucket)
        if not os.path.isdir(sub_dir):
            continue
        for oid in sorted(os.listdir(sub_dir)):
            odir = os.path.join(sub_dir, oid)
            cfg_path = os.path.join(odir, "config.yaml")
            if not os.path.isfile(cfg_path):
                continue
            with open(cfg_path, "r", encoding="utf-8") as f:
                cfg = yaml.safe_load(f) or {}

            if bucket in ("creatures", "humanoids"):
                missing = c_req - set(cfg.keys())
                extra = set(cfg.keys()) - c_allowed
                if missing or extra:
                    raise ValueError(f"Creature schema mismatch in {slug}/{bucket}/{oid}/config.yaml: missing={missing}, extra={extra}")

            assets = discover_object_assets(odir)
            is_arch = bool(cfg.get("archived", False))

            if bucket in ("creatures", "humanoids"):
                temp = cfg.get("ai", {}).get("temperament", "Hostile")
                temp_desc = {
                    "Hostile": "Attacks player on sight",
                    "Neutral": "Defends itself if attacked",
                    "Shy": "Runs away if alerted",
                }.get(temp, "Attacks player on sight")
                drops_data = cfg.get("drops", {}).get("items", [])
                drops_html = ", ".join(f'<code>{html.escape(d.get("prefab", ""))}</code>' for d in drops_data)
                item = {
                    "id": oid,
                    "bucket": bucket,
                    "config_path": cfg_path,
                    "title": cfg["name"],
                    "section": cfg["category"],
                    "image": assets["concept_img"] or assets["icon"],
                    "icon": assets["icon"],
                    "files": assets["files"],
                    "trophy_files": assets["trophy_files"],
                    "equipment_names": assets["equipment_names"],
                    "variant_names": assets["variant_names"],
                    "archived": is_arch,
                    "is_boss": cfg["category"] == "Boss",
                    "temperament": (temp, temp_desc),
                    "drops_html": drops_html,
                    "description": cfg.get("fantasy", {}).get("summary", ""),
                    "creature_model": cfg,
                }
            else:
                item = {
                    "id": oid,
                    "bucket": bucket,
                    "config_path": cfg_path,
                    "title": cfg.get("name", oid),
                    "section": section_label,
                    "image": assets["concept_img"] or assets["icon"],
                    "icon": assets["icon"],
                    "files": assets["files"],
                    "trophy_files": [],
                    "equipment_names": [],
                    "variant_names": [],
                    "archived": is_arch,
                    "is_boss": False,
                    "drops_html": cfg.get("drops_html", ""),
                    "description": cfg.get("description", ""),
                    "creature_model": None,
                }
            buckets[bucket].append(item)

    buckets["creatures"].sort(key=lambda x: (0 if x["is_boss"] else 1, x["title"]))
    return buckets


CSS = """
:root {
  --bg: #0f1216;
  --surface: #171b22;
  --surface-2: #1f252f;
  --border: #2c3442;
  --text: #e6dfd1;
  --muted: #9aa3b2;
  --gold: #e0b354;
  --live: #3fb950;
  --staged: #58a6ff;
}
* { box-sizing: border-box; }
body {
  margin: 0; font-family: "Segoe UI", system-ui, -apple-system, sans-serif;
  background: var(--bg); color: var(--text); line-height: 1.55;
}
a { color: var(--gold); text-decoration: none; }
a:hover { text-decoration: underline; }
.topbar {
  background: #0b0d11; border-bottom: 1px solid var(--border);
  padding: 14px 28px; display: flex; justify-content: space-between; align-items: center;
  position: sticky; top: 0; z-index: 20;
}
.brand { font-size: 1.15rem; font-weight: 700; letter-spacing: 0.04em; color: var(--gold); }
.nav { display: flex; gap: 18px; font-size: 0.92rem; flex-wrap: wrap; }
.container { max-width: 1320px; margin: 0 auto; padding: 28px 24px 64px; }
.hero {
  background: linear-gradient(135deg, #181d26 0%, #12161d 100%);
  border: 1px solid var(--border); border-radius: 14px; padding: 24px 28px; margin-bottom: 24px;
}
.hero-split {
  display: grid; grid-template-columns: minmax(260px, 400px) 1fr; gap: 24px; align-items: center;
}
.hero-art {
  border-radius: 10px; overflow: hidden; border: 1px solid var(--border); background: #1c2026;
}
.hero-art img { width: 100%; display: block; object-fit: cover; aspect-ratio: 16 / 9; }
.hero h1 { margin: 0 0 8px; font-size: 2rem; color: #f6efe0; }
.hero p { margin: 0; color: var(--muted); max-width: 860px; }
.readme-kv {
  display: grid; grid-template-columns: 140px 1fr; gap: 6px 14px; margin-top: 12px; font-size: 0.9rem;
}
.readme-kv dt { color: var(--gold); font-weight: 600; }
.readme-kv dd { margin: 0; color: var(--muted); }
.timeline-wrap {
  margin-top: 20px; padding-top: 16px; border-top: 1px solid var(--border);
}
.timeline-header {
  display: flex; justify-content: space-between; align-items: center;
  font-size: 0.84rem; color: var(--muted); margin-bottom: 12px;
}
.timeline-track {
  position: relative; height: 8px; background: var(--surface-2);
  border-radius: 999px; border: 1px solid var(--border); margin: 18px 54px 40px;
}
.timeline-tick {
  position: absolute; top: 50%; transform: translate(-50%, -50%);
  width: 10px; height: 10px; border-radius: 50%; background: #465063; border: 2px solid #171b22;
}
.timeline-tick-label {
  position: absolute; top: 15px; left: 50%; transform: translateX(-50%);
  white-space: nowrap; font-size: 0.72rem; color: var(--muted); text-align: center;
}
.timeline-marker {
  position: absolute; top: 50%; transform: translate(-50%, -50%);
  width: 18px; height: 18px; border-radius: 50%; background: var(--gold);
  border: 3px solid #12151a; box-shadow: 0 0 0 3px rgba(224,179,84,0.32); z-index: 2;
}
@media (max-width: 820px) {
  .hero-split { grid-template-columns: 1fr; }
  .readme-kv { grid-template-columns: 1fr; gap: 2px; }
  .timeline-track { margin: 18px 16px 38px; }
}
.stat-pill {
  background: var(--surface-2); border: 1px solid var(--border);
  border-radius: 999px; padding: 5px 13px; font-size: 0.84rem; color: var(--text);
}
.badge {
  display: inline-block; padding: 2px 9px; border-radius: 999px;
  font-size: 0.7rem; font-weight: 700; letter-spacing: 0.04em; text-transform: uppercase;
}
.badge-boss { background: rgba(217,119,66,0.18); color: #f09760; border: 1px solid rgba(217,119,66,0.45); }
.badge-hostile { background: rgba(229,83,75,0.16); color: #f47067; border: 1px solid rgba(229,83,75,0.42); }
.badge-neutral { background: rgba(88,166,255,0.14); color: #79c0ff; border: 1px solid rgba(88,166,255,0.38); }
.badge-shy { background: rgba(63,185,80,0.14); color: #56d364; border: 1px solid rgba(63,185,80,0.38); }
.badge-archived { background: rgba(154,163,178,0.16); color: #b5bcc9; border: 1px solid rgba(154,163,178,0.4); }

.tier-matrix { display: flex; flex-direction: column; gap: 20px; }
.tier-row {
  display: grid; grid-template-columns: 240px 1fr; gap: 18px; align-items: stretch;
  padding-bottom: 20px; border-bottom: 1px solid rgba(44,52,66,0.55);
}
.tier-row:last-child { border-bottom: none; padding-bottom: 0; }
.vanilla-card {
  background: #12151b; border: 1px dashed #323b4a; border-radius: 12px;
  padding: 16px 18px; display: flex; flex-direction: column; justify-content: center; gap: 6px;
  pointer-events: none; user-select: none; opacity: 0.88;
}
.vanilla-card h2 { margin: 0; font-size: 1.15rem; color: #cfd6e3; }
.vanilla-badge {
  display: inline-block; width: fit-content; padding: 2px 9px; border-radius: 999px;
  font-size: 0.7rem; font-weight: 700; letter-spacing: 0.04em; text-transform: uppercase;
  background: rgba(154,163,178,0.12); color: var(--muted); border: 1px solid rgba(154,163,178,0.3);
}
.tier-custom-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(290px, 1fr)); gap: 18px; }
.tier-empty {
  display: flex; align-items: center; padding: 14px 18px; border-radius: 12px;
  border: 1px dashed rgba(44,52,66,0.45); color: #566070; font-size: 0.88rem;
}
@media (max-width: 820px) { .tier-row { grid-template-columns: 1fr; } }

.biome-card {
  background: var(--surface); border: 1px solid var(--border); border-radius: 12px;
  overflow: hidden; display: flex; flex-direction: column; transition: transform .15s, border-color .15s;
}
.biome-card:hover { transform: translateY(-3px); border-color: var(--gold); text-decoration: none; }
.biome-card img { width: 100%; height: 190px; object-fit: cover; background: #1e2126; display: block; }
.biome-card-body { padding: 16px 18px; flex: 1; display: flex; flex-direction: column; gap: 6px; }
.biome-card h2 { margin: 0; font-size: 1.18rem; color: #f6efe0; }
.biome-meta { font-size: 0.84rem; color: var(--muted); }
.concept-note { font-size: 0.82rem; color: var(--muted); }

.section-title {
  margin: 34px 0 14px; font-size: 1.4rem; color: #f4ebd8;
  border-bottom: 1px solid var(--border); padding-bottom: 8px;
  display: flex; justify-content: space-between; align-items: baseline;
}
.card-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(230px, 1fr)); gap: 16px; }
.faction-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 16px; }
.item-card {
  background: var(--surface); border: 1px solid var(--border); border-radius: 10px;
  overflow: hidden; display: flex; flex-direction: column; transition: transform .13s, border-color .13s;
}
.item-card:hover { transform: translateY(-2px); border-color: var(--gold); text-decoration: none; }
.item-card img { width: 100%; height: 170px; object-fit: contain; background: #22252a; display: block; }
.item-placeholder {
  width: 100%; height: 170px; background: #1c2026; display: flex;
  align-items: center; justify-content: center; color: #6e7785; font-size: 0.85rem;
}
.item-body { padding: 11px 13px; display: flex; flex-direction: column; gap: 5px; }
.item-title { font-weight: 600; font-size: 0.94rem; color: #f0e8d6; }
.item-drops { font-size: 0.8rem; color: var(--muted); }
.item-drops code { background: var(--surface-2); padding: 1px 5px; border-radius: 4px; color: #dcd4c4; }

.detail-layout {
  display: grid; grid-template-columns: minmax(280px, 480px) 1fr; gap: 28px; align-items: start;
}
@media (max-width: 880px) { .detail-layout { grid-template-columns: 1fr; } }
.detail-panel {
  background: var(--surface); border: 1px solid var(--border); border-radius: 12px; padding: 20px 24px;
}
.detail-media {
  background: #22252a; border: 1px solid var(--border); border-radius: 12px; overflow: hidden;
}
.detail-media img { width: 100%; display: block; object-fit: contain; max-height: 460px; }
code { background: var(--surface-2); padding: 2px 6px; border-radius: 5px; font-size: 0.85em; }
.model-grid { display: grid; grid-template-columns: repeat(2, minmax(220px, 1fr)); gap: 14px; margin-top: 18px; }
@media (max-width: 680px) { .model-grid { grid-template-columns: 1fr; } }
.model-box { background: var(--surface-2); border: 1px solid var(--border); border-radius: 10px; padding: 12px 14px; }
.model-box h3 { margin: 0 0 8px; font-size: 0.8rem; text-transform: uppercase; letter-spacing: 0.05em; color: var(--gold); }
.model-kv { display: grid; grid-template-columns: 110px 1fr; gap: 5px 10px; margin: 0; font-size: 0.85rem; }
.model-kv dt { color: var(--muted); }
.model-kv dd { margin: 0; color: #ece4d4; overflow-wrap: anywhere; }
.chip-list { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 6px; }
.chip { background: rgba(255,255,255,0.06); border: 1px solid var(--border); border-radius: 6px; padding: 2px 8px; font-size: 0.78rem; color: #dcd4c4; }

.archive-btn {
  margin-top: 6px; width: fit-content; padding: 3px 9px; border-radius: 6px;
  font-size: 0.74rem; font-weight: 600; cursor: pointer;
  background: rgba(229,83,75,0.10); color: #e68a84; border: 1px solid rgba(229,83,75,0.32);
  transition: background .12s, border-color .12s;
}
.archive-btn:hover { background: rgba(229,83,75,0.22); border-color: rgba(229,83,75,0.6); }
.archive-btn.restore {
  background: rgba(63,185,80,0.10); color: #7ee787; border: 1px solid rgba(63,185,80,0.32);
}
.archive-btn.restore:hover { background: rgba(63,185,80,0.22); border-color: rgba(63,185,80,0.6); }
.archive-details { margin-top: 38px; border: 1px dashed var(--border); border-radius: 10px; padding: 14px 18px; background: #14171c; }
.archive-details summary { cursor: pointer; color: var(--muted); font-weight: 600; font-size: 1rem; }
.archive-details[open] summary { margin-bottom: 16px; color: #dcd4c4; }
.tool-btn {
  padding: 5px 11px; border-radius: 6px; font-size: 0.78rem; font-weight: 600; cursor: pointer;
  background: var(--surface-2); color: #dcd4c4; border: 1px solid var(--border);
}
.tool-btn:hover { border-color: var(--gold); color: #f6efe0; }
.tool-btn.active { background: rgba(217,119,66,0.2); border-color: #f09760; color: #f6efe0; }
.tool-btn.primary { background: rgba(63,185,80,0.16); border-color: rgba(63,185,80,0.48); color: #7ee787; }
.tool-btn.primary:hover { background: rgba(63,185,80,0.28); }
.edit-form { display: none; margin-top: 18px; padding-top: 16px; border-top: 1px solid var(--border); }
.edit-form.open { display: block; }
.edit-grid { display: grid; grid-template-columns: repeat(2, minmax(180px, 1fr)); gap: 10px 14px; }
@media (max-width: 680px) { .edit-grid { grid-template-columns: 1fr; } }
.edit-field { display: flex; flex-direction: column; gap: 4px; font-size: 0.8rem; color: var(--muted); }
.edit-field.full { grid-column: 1 / -1; }
.edit-field input, .edit-field select, .edit-field textarea {
  background: #14171c; color: #f0e8d6; border: 1px solid var(--border); border-radius: 6px;
  padding: 6px 8px; font-family: inherit; font-size: 0.84rem;
}
.edit-field textarea { min-height: 62px; resize: vertical; }
.inpaint-panel { display: none; margin-top: 12px; background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 12px; }
.inpaint-panel.open { display: block; }
.inpaint-stage { position: relative; display: inline-block; width: 100%; }
.inpaint-stage img { width: 100%; display: block; user-select: none; }
#inpaint-canvas { position: absolute; inset: 0; width: 100%; height: 100%; cursor: crosshair; touch-action: none; }
.inpaint-bar { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; margin-bottom: 8px; }
.inpaint-status { margin-top: 8px; font-size: 0.8rem; color: var(--muted); white-space: pre-wrap; }
"""

ARCHIVE_JS = """<script>
async function toggleArchive(biomeSlug, bucket, itemId, archiveState) {
  try {
    const res = await fetch('/api/archive', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ biome: biomeSlug, bucket, id: itemId, archived: archiveState })
    });
    if (!res.ok) throw new Error('HTTP ' + res.status);
    location.reload();
  } catch (err) {
    console.error('Archival update failed:', err);
  }
}
</script>"""


def render_item_card(item, biome_slug, from_dir, card_mode="drops"):
    detail_href = rel_url(os.path.join(WIKI_ITEMS_DIR, f"{biome_slug}_{item['id']}.html"), from_dir)
    img_path = item.get("image")
    img_html = (
        f'<img loading="lazy" src="{rel_url(img_path, from_dir)}" alt="{html.escape(item["title"])}">'
        if img_path
        else '<div class="item-placeholder">3D Asset</div>'
    )
    badges = []
    if item.get("is_boss"):
        badges.append('<span class="badge badge-boss">Forsaken Boss</span>')
    if card_mode == "temperament":
        temp, _ = item.get("temperament", ("Hostile", ""))
        tcls = f"badge-{temp.lower()}"
        badges.append(f'<span class="badge {tcls}">{temp}</span>')
    is_arch = bool(item.get("archived", False))
    if is_arch:
        badges.append('<span class="badge badge-archived">Archived</span>')
    badge_row = f'<div>{" ".join(badges)}</div>' if badges else ""
    drops_html = f'<div class="item-drops">{item["drops_html"]}</div>' if (card_mode == "drops" and item.get("drops_html")) else ""
    arch_btn = ""
    if item["bucket"] in ("creatures", "humanoids", "pois"):
        lbl = "Restore" if is_arch else "Archive"
        bcls = "archive-btn restore" if is_arch else "archive-btn"
        nxt = "false" if is_arch else "true"
        arch_btn = (
            f'<button type="button" class="{bcls}" '
            f'onclick="event.preventDefault();event.stopPropagation();toggleArchive(\'{biome_slug}\',\'{item["bucket"]}\',\'{html.escape(item["id"])}\',{nxt});">'
            f'{lbl}</button>'
        )
    return (
        f'<a class="item-card" href="{detail_href}">'
        f'{img_html}'
        f'<div class="item-body">'
        f'<div class="item-title">{html.escape(item["title"])}</div>'
        f'{badge_row}'
        f'{drops_html}'
        f'{arch_btn}'
        f'</div></a>'
    )


def build_item_detail_page(item, biome, nav_links):
    img_path = item.get("image")
    image_rel = ""
    has_backup = False
    if img_path and img_path.lower().endswith(".png"):
        try:
            image_rel = os.path.relpath(img_path, ROOT).replace("\\", "/")
            has_backup = os.path.isfile(img_path[:-4] + ".bak.png")
        except ValueError:
            image_rel = ""

    cm = item.get("creature_model")
    default_subj = (
        (cm.get("fantasy", {}).get("summary") or item["title"])
        if cm else (item.get("description") or item["title"])
    )
    default_preset = (
        "sketchbook-humanoid" if item["bucket"] == "humanoids"
        else ("raw" if item["bucket"] == "pois" else "sketchbook-ortho")
    )
    preset_opts = "".join(
        f'<option value="{p}"{" selected" if p == default_preset else ""}>{p}</option>'
        for p in ("sketchbook-ortho", "sketchbook-3q", "sketchbook-humanoid", "sketchbook-aquatic", "sketchbook-legless", "sketchbook-topdown", "raw")
    )

    regen_panel_html = f"""
    <div class="inpaint-panel" id="regen-panel">
      <div class="inpaint-bar">
        <label style="font-size:0.78rem;color:var(--muted);">Preset:
          <select id="regen-preset" style="background:#14171c;color:#f0e8d6;border:1px solid var(--border);border-radius:6px;padding:4px 6px;font-size:0.78rem;">
            {preset_opts}
          </select>
        </label>
        <label style="font-size:0.78rem;color:var(--muted);margin-left:auto;">Seed:
          <input type="number" id="regen-seed" value="42" style="width:74px;background:#14171c;color:#f0e8d6;border:1px solid var(--border);border-radius:6px;padding:4px 6px;font-size:0.78rem;">
          <button type="button" class="tool-btn" onclick="document.getElementById('regen-seed').value=Math.floor(Math.random()*90000)+1000">Random</button>
        </label>
      </div>
      <div class="edit-field" style="margin-bottom:8px;">
        <textarea id="regen-subject" style="min-height:66px;font-size:0.8rem;">{html.escape(default_subj)}</textarea>
      </div>
      {f'<label style="display:flex;align-items:center;gap:6px;font-size:0.78rem;color:var(--muted);margin-bottom:8px;"><input type="checkbox" id="regen-use-base" checked> Use current image as base (Image-to-Image)</label>' if image_rel else ''}
      <button type="button" class="tool-btn primary" onclick="runRegenConcept('{biome["slug"]}', '{item["bucket"]}', '{html.escape(item["id"])}')">Generate Concept</button>
      <div class="inpaint-status" id="regen-status">Generates a fresh concept.png (backs up existing image to concept.bak.png).</div>
    </div>"""

    inpaint_btn = (
        '<button type="button" class="tool-btn" id="toggle-inpaint-btn" onclick="toggleInpaintMode()">Inpaint Image (Rect / Lasso)</button>'
        if image_rel else ""
    )
    regen_btn = '<button type="button" class="tool-btn" id="toggle-regen-btn" onclick="toggleRegenMode()">Regenerate Concept</button>'
    revert_btn = (
        f'<button type="button" class="tool-btn" onclick="revertInpaint(\'{html.escape(image_rel)}\')">Revert Backup</button>'
        if (image_rel and has_backup) else ""
    )
    art_action_row = f"""
    <div style="margin-top:10px;display:flex;gap:8px;flex-wrap:wrap;align-items:center;">
      {inpaint_btn}
      {regen_btn}
      {revert_btn}
    </div>"""

    inpaint_controls = ""
    if image_rel:
        if cm:
            vis = cm.get("fantasy", {}).get("summary") or ""
            default_ctx = (
                f"Subject: {cm.get('name', item['title'])} ({cm.get('biome', biome['name'])}, {cm.get('category', item['section'])}). "
                f"Visuals: {vis}. Style: Norse Viking fantasy game concept art, clean neutral dark gray studio background."
            )
        else:
            default_ctx = (
                f"Subject: {item['title']} ({biome['name']}, {item['section']}). "
                f"Description: {item.get('description') or ''}. Style: Norse Viking fantasy game concept art."
            )
        inpaint_controls = f"""
        <div class="inpaint-panel" id="inpaint-panel">
          <div class="inpaint-bar">
            <button type="button" class="tool-btn active" id="mode-rect-btn" onclick="setDrawMode('rect')">Rectangle</button>
            <button type="button" class="tool-btn" id="mode-lasso-btn" onclick="setDrawMode('lasso')">Lasso</button>
            <button type="button" class="tool-btn" onclick="clearInpaintMask()">Clear</button>
            <label style="font-size:0.78rem;color:var(--muted);margin-left:auto;">Strength:
              <input type="range" id="inpaint-strength" min="0.4" max="1.0" step="0.05" value="0.95" style="width:80px;vertical-align:middle;"
                oninput="document.getElementById('inpaint-str-val').textContent=this.value">
              <span id="inpaint-str-val">0.95</span>
            </label>
          </div>
          <div class="edit-field" style="margin-bottom:8px;">
            <input type="text" id="inpaint-prompt" placeholder="Edit instruction (e.g. fix tail armor, or remove signature)...">
          </div>
          <label style="display:flex;align-items:center;gap:6px;font-size:0.78rem;color:var(--muted);margin-bottom:6px;">
            <input type="checkbox" id="inpaint-use-ctx" checked> Include subject &amp; visual context from config
          </label>
          <div class="edit-field" style="margin-bottom:8px;">
            <textarea id="inpaint-context" style="min-height:54px;font-size:0.76rem;color:#b8c0ce;">{html.escape(default_ctx)}</textarea>
          </div>
          <button type="button" class="tool-btn primary" id="run-inpaint-btn" onclick="runInpaint('{html.escape(image_rel)}')">Run Inpaint</button>
          <div class="inpaint-status" id="inpaint-status">Draw one or more rectangles or lasso shapes directly on the image above.</div>
        </div>"""

    media_html = (
        f'<div class="detail-media"><div class="inpaint-stage" id="inpaint-stage">'
        f'<a id="detail-img-link" href="{rel_url(img_path, WIKI_ITEMS_DIR)}" target="_blank">'
        f'<img id="detail-img" src="{rel_url(img_path, WIKI_ITEMS_DIR)}" alt="{html.escape(item["title"])}"></a>'
        f'<canvas id="inpaint-canvas" style="display:none;"></canvas>'
        f'</div></div>{art_action_row}{inpaint_controls}{regen_panel_html}'
        if img_path
        else f'<div class="detail-media"><div class="item-placeholder" style="height:280px;">No Concept Image</div></div>{art_action_row}{regen_panel_html}'
    )

    icon_block = ""
    if item.get("icon") and item["icon"] != img_path:
        icon_block = (
            f'<div style="margin-top:16px;display:flex;align-items:center;gap:12px;">'
            f'<img src="{rel_url(item["icon"], WIKI_ITEMS_DIR)}" style="width:64px;height:64px;border-radius:8px;background:#22252a;border:1px solid var(--border);">'
            f'<span style="font-size:0.86rem;color:var(--muted);">3D Inventory / Build Icon</span></div>'
        )

    files_html = ""
    if item.get("files"):
        flist = "".join(f"<li><code>{html.escape(fp)}</code></li>" for fp in item["files"])
        files_html = f'<h3 style="margin:18px 0 8px;color:#f4ebd8;">Object Files</h3><ul style="margin:0 0 0 18px;color:var(--muted);font-size:0.86rem;">{flist}</ul>'

    drops_block = f'<div style="margin-top:14px;"><strong>Drops:</strong> {item["drops_html"]}</div>' if item.get("drops_html") else ""
    desc_text = item.get("description") or "No extended description yet."

    model_html = ""
    if cm:
        ai = cm.get("ai", {})
        stats = cm.get("stats", {})
        combat = cm.get("combat", {})
        spawn = cm.get("spawning", {})
        fantasy = cm.get("fantasy", {})
        drops = cm.get("drops", {})

        temp = ai.get("temperament", "Hostile")
        tcls = f"badge-{temp.lower()}"

        attacks_chips = "".join(
            f'<span class="chip">{html.escape(a.get("name", ""))}'
            + (f' ({html.escape(", ".join(a["damage_types"]))})' if a.get("damage_types") else "")
            + '</span>'
            for a in combat.get("attacks", [])
        ) or '<span class="chip">TBD</span>'
        weak_chips = "".join(f'<span class="chip">{html.escape(w)}</span>' for w in combat.get("weaknesses", [])) or '<span class="chip">None</span>'
        res_chips = "".join(f'<span class="chip">{html.escape(r)}</span>' for r in combat.get("resistances", [])) or '<span class="chip">None</span>'

        drop_items_html = ", ".join(
            f'<code>{html.escape(d.get("prefab", ""))}</code> ({d.get("min", 1)}-{d.get("max", 1)}, {int(round(d.get("chance", 1.0) * 100))}%)'
            for d in drops.get("items", [])
        ) or "—"
        trophy_line = f'<code>{html.escape(drops["trophy_prefab"])}</code>' if drops.get("trophy_prefab") else "—"
        if item.get("trophy_files"):
            trophy_line += f' <span style="color:var(--live);font-size:0.78rem;">({len(item["trophy_files"])} trophy files bundled)</span>'

        ecology = html.escape(fantasy.get("ecology_role", ""))
        rig_proxy = html.escape(cm.get("vanilla_rig_proxy") or "Custom / TBD")

        equip_line = ", ".join(f"<code>{html.escape(e)}</code>" for e in item.get("equipment_names", [])) or "—"
        var_line = ", ".join(f"<code>{html.escape(v)}</code>" for v in item.get("variant_names", [])) or "—"
        extra_humanoid = ""
        if item["bucket"] == "humanoids":
            extra_humanoid = (
                f'<div style="font-size:0.84rem;color:var(--muted);margin-top:6px;">Equipment: {equip_line} &middot; Variants: {var_line}</div>'
            )

        model_html = f"""
        <div style="margin-top:12px;font-size:0.9rem;color:var(--muted);">
          <div><strong style="color:#ece4d4;">Ecology Role:</strong> {ecology}</div>
        </div>
        <div class="model-grid">
          <div class="model-box">
            <h3>AI &amp; Temperament</h3>
            <dl class="model-kv">
              <dt>Temperament</dt><dd><span class="badge {tcls}">{html.escape(temp)}</span></dd>
              <dt>AI Type</dt><dd><code>{html.escape(ai.get("ai_type", ""))}</code></dd>
              <dt>Faction</dt><dd>{html.escape(ai.get("faction", ""))}</dd>
              <dt>Pack</dt><dd>{html.escape(ai.get("pack_behavior", ""))}</dd>
              <dt>Tameable</dt><dd>{"Yes" if ai.get("tameable") else "No"}</dd>
              <dt>Alert Range</dt><dd>{ai.get("alert_range_m", 0)} m</dd>
            </dl>
          </div>
          <div class="model-box">
            <h3>Character Stats</h3>
            <dl class="model-kv">
              <dt>Health</dt><dd>{stats.get("health", 0)} HP</dd>
              <dt>Size Class</dt><dd>{html.escape(str(stats.get("size_class", "")))}</dd>
              <dt>Walk Speed</dt><dd>{stats.get("walk_speed", 0)} m/s</dd>
              <dt>Run Speed</dt><dd>{stats.get("run_speed", 0)} m/s</dd>
              <dt>Rig Proxy</dt><dd><code>{rig_proxy}</code></dd>
            </dl>
          </div>
          <div class="model-box">
            <h3>Spawning</h3>
            <dl class="model-kv">
              <dt>Time</dt><dd>{html.escape(spawn.get("time_of_day", "Always"))}</dd>
              <dt>Max Active</dt><dd>{spawn.get("max_spawned", 0)}</dd>
              <dt>Group Size</dt><dd>{spawn.get("group_min", 1)}–{spawn.get("group_max", 1)}</dd>
              <dt>Altitude</dt><dd>{spawn.get("altitude_min_m", 0)} m to {spawn.get("altitude_max_m", 0)} m</dd>
            </dl>
          </div>
          <div class="model-box">
            <h3>Combat &amp; Drops</h3>
            <div style="font-size:0.84rem;color:var(--muted);">Attacks:</div>
            <div class="chip-list">{attacks_chips}</div>
            <div style="font-size:0.84rem;color:var(--muted);margin-top:8px;">Weaknesses / Resistances:</div>
            <div class="chip-list">{weak_chips} &middot; {res_chips}</div>
            <div style="font-size:0.84rem;color:var(--muted);margin-top:8px;">Drops: {drop_items_html}</div>
            <div style="font-size:0.84rem;color:var(--muted);margin-top:4px;">Trophy: {trophy_line}</div>
            {extra_humanoid}
          </div>
        </div>"""

    is_arch = bool(item.get("archived", False))
    arch_badge = '<span class="badge badge-archived">Archived</span>' if is_arch else ""
    arch_btn_label = "Restore from Archive" if is_arch else "Mark for Archival"
    arch_btn_cls = "archive-btn restore" if is_arch else "archive-btn"
    arch_next = "false" if is_arch else "true"
    arch_action = (
        f'<button type="button" class="{arch_btn_cls}" '
        f'onclick="toggleArchive(\'{biome["slug"]}\', \'{item["bucket"]}\', \'{html.escape(item["id"])}\', {arch_next})">'
        f'{arch_btn_label}</button>'
    )

    open_cfg_rel = os.path.relpath(item["config_path"], ROOT).replace("\\", "/")
    open_cfg_btn = (
        f'<button type="button" class="tool-btn" onclick="openConfig(\'{biome["slug"]}\', \'{item["bucket"]}\', \'{html.escape(item["id"])}\')" '
        f'title="Open {html.escape(open_cfg_rel)}">Open Config</button>'
    )

    edit_btn_html = ""
    edit_form_html = ""
    if cm:
        ai = cm.get("ai", {})
        stats = cm.get("stats", {})
        combat = cm.get("combat", {})
        spawn = cm.get("spawning", {})
        fantasy = cm.get("fantasy", {})
        drops = cm.get("drops", {})
        attacks_lines = "\n".join(
            f"{a.get('name', '')}: {', '.join(a.get('damage_types', []))}"
            for a in combat.get("attacks", [])
        )
        drops_lines = "\n".join(
            f"{d.get('prefab', '')}, {d.get('min', 1)}, {d.get('max', 1)}, {d.get('chance', 1.0)}"
            for d in drops.get("items", [])
        )
        edit_btn_html = '<button type="button" class="tool-btn" onclick="toggleEditForm()">Edit Properties</button>'

        def _opts(choices, current):
            opts = list(choices)
            if current and current not in opts:
                opts.insert(0, current)
            return "".join(
                f'<option value="{html.escape(c)}"{" selected" if c == current else ""}>{html.escape(c)}</option>'
                for c in opts
            )

        ECOLOGY_ROLES = [
            "Small herbivore",
            "Large herbivore",
            "Small carnivore",
            "Large carnivore",
            "Scavenger",
            "Elemental / Spirit",
            "Humanoid",
            "Miniboss",
            "Boss",
        ]

        edit_form_html = f"""
        <form class="edit-form" id="creature-edit-form" onsubmit="saveCreatureEdits(event, '{biome["slug"]}', '{item["bucket"]}', '{html.escape(item["id"])}')">
          <div class="edit-grid">
            <label class="edit-field full">Display Name
              <input type="text" id="ed-name" value="{html.escape(cm.get('name', ''))}">
            </label>
            <label class="edit-field full">Summary (also feeds Concept Regen &amp; Inpainting)
              <textarea id="ed-summary">{html.escape(fantasy.get('summary', ''))}</textarea>
            </label>
            <label class="edit-field full">Ecology Role
              <select id="ed-ecology">{_opts(ECOLOGY_ROLES, fantasy.get('ecology_role', ''))}</select>
            </label>
            <label class="edit-field">Temperament
              <select id="ed-temp">{_opts(["Hostile", "Neutral", "Shy"], ai.get("temperament", "Hostile"))}</select>
            </label>
            <label class="edit-field">AI Type
              <select id="ed-aitype">{_opts(["MonsterAI", "AnimalAI"], ai.get("ai_type", "MonsterAI"))}</select>
            </label>
            <label class="edit-field">Pack Behavior
              <select id="ed-pack">{_opts(["Solitary", "Pair", "Pack", "Herd", "Boss"], ai.get("pack_behavior", "Solitary"))}</select>
            </label>
            <label class="edit-field">Alert Range (m)
              <input type="number" step="0.5" min="1" id="ed-alert" value="{ai.get('alert_range_m', 20)}">
            </label>
            <label class="edit-field">Health (HP)
              <input type="number" step="1" min="1" id="ed-hp" value="{stats.get('health', 100)}">
            </label>
            <label class="edit-field">Size Class
              <select id="ed-size">{_opts(["Small", "Medium", "Large", "Huge", "Boss"], stats.get("size_class", "Medium"))}</select>
            </label>
            <label class="edit-field">Walk Speed (m/s)
              <input type="number" step="0.1" min="0" id="ed-walk" value="{stats.get('walk_speed', 2.0)}">
            </label>
            <label class="edit-field">Run Speed (m/s)
              <input type="number" step="0.1" min="0" id="ed-run" value="{stats.get('run_speed', 5.0)}">
            </label>
            <label class="edit-field">Spawn Time
              <select id="ed-tod">{_opts(["Always", "Day", "Night", "Altar", "POI"], spawn.get("time_of_day", "Always"))}</select>
            </label>
            <label class="edit-field">Max Active
              <input type="number" step="1" min="1" id="ed-maxspawn" value="{spawn.get('max_spawned', 4)}">
            </label>
            <label class="edit-field">Group Min
              <input type="number" step="1" min="1" id="ed-gmin" value="{spawn.get('group_min', 1)}">
            </label>
            <label class="edit-field">Group Max
              <input type="number" step="1" min="1" id="ed-gmax" value="{spawn.get('group_max', 3)}">
            </label>
            <label class="edit-field">Trophy Prefab
              <input type="text" id="ed-trophy" value="{html.escape(drops.get('trophy_prefab') or '')}">
            </label>
            <label class="edit-field" style="justify-content:end;">
              <span><input type="checkbox" id="ed-tame" {"checked" if ai.get("tameable") else ""}> Tameable</span>
            </label>
            <label class="edit-field">Weaknesses (comma-separated)
              <input type="text" id="ed-weak" value="{html.escape(', '.join(combat.get('weaknesses', [])))}">
            </label>
            <label class="edit-field">Resistances (comma-separated)
              <input type="text" id="ed-res" value="{html.escape(', '.join(combat.get('resistances', [])))}">
            </label>
            <label class="edit-field full">Attacks (one per line: <code>Name: Type1, Type2</code>)
              <textarea id="ed-attacks">{html.escape(attacks_lines)}</textarea>
            </label>
            <label class="edit-field full">Drops (one per line: <code>Prefab, min, max, chance</code>)
              <textarea id="ed-drops">{html.escape(drops_lines)}</textarea>
            </label>
          </div>
          <div style="margin-top:12px;display:flex;gap:8px;align-items:center;">
            <button type="submit" class="tool-btn primary">Save Changes</button>
            <button type="button" class="tool-btn" onclick="toggleEditForm()">Cancel</button>
            <span id="edit-status" style="font-size:0.8rem;color:var(--muted);"></span>
          </div>
        </form>"""

    page = f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{html.escape(item["title"])} — {html.escape(biome["name"])}</title>
<style>{CSS}</style>
</head>
<body>
<header class="topbar">
  <a class="brand" href="../index.html">⚔ VikingWorlds — Biome Atlas</a>
  <nav class="nav"><a href="../index.html">Atlas</a>{nav_links}</nav>
</header>
<main class="container">
  <div style="margin-bottom:16px;font-size:0.9rem;color:var(--muted);">
    <a href="../index.html">Atlas</a> &rsaquo;
    <a href="../biomes/{biome["slug"]}.html">{html.escape(biome["name"])}</a> &rsaquo;
    <span>{html.escape(item["title"])}</span>
  </div>
  <div class="detail-layout">
    <div>{media_html}{icon_block}</div>
    <div class="detail-panel">
      <div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap;margin-bottom:10px;">
        <span class="stat-pill">{html.escape(item["section"])}</span>
        {arch_badge}
        <code>{html.escape(item["id"])}</code>
      </div>
      <h1 style="margin:0 0 10px;color:#f6efe0;font-size:1.75rem;">{html.escape(item["title"])}</h1>
      <p style="color:var(--muted);margin:0;">{html.escape(desc_text)}</p>
      {model_html if model_html else drops_block}
      {files_html}
      {edit_form_html}
      <div id="yaml-viewer" style="display:none;margin-top:14px;">
        <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:6px;font-size:0.8rem;color:var(--muted);">
          <span id="yaml-viewer-path"></span>
          <button type="button" class="tool-btn" onclick="document.getElementById('yaml-viewer').style.display='none'">Close</button>
        </div>
        <pre id="yaml-viewer-code" style="margin:0;padding:12px;background:#14171c;border:1px solid var(--border);border-radius:8px;overflow:auto;max-height:360px;font-size:0.8rem;color:#dcd4c4;"></pre>
      </div>
      <div style="margin-top:22px;display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap;">
        <a href="../biomes/{biome["slug"]}.html">&larr; Back to {html.escape(biome["name"])}</a>
        <div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap;">
          {open_cfg_btn}
          {edit_btn_html}
          {arch_action}
        </div>
      </div>
    </div>
  </div>
</main>
{ARCHIVE_JS}
<script>
async function openConfig(biomeSlug, bucket, itemId) {{
  const box = document.getElementById('yaml-viewer');
  const pathEl = document.getElementById('yaml-viewer-path');
  const codeEl = document.getElementById('yaml-viewer-code');
  try {{
    const res = await fetch('/api/open_config', {{
      method: 'POST',
      headers: {{ 'Content-Type': 'application/json' }},
      body: JSON.stringify({{ biome: biomeSlug, bucket, id: itemId }})
    }});
    const data = await res.json();
    if (!res.ok || !data.ok) throw new Error(data.error || ('HTTP ' + res.status));
    if (box && pathEl && codeEl) {{
      pathEl.textContent = data.path + ' (opened in ' + data.opened_with + ')';
      codeEl.textContent = data.yaml || '';
      box.style.display = 'block';
    }}
  }} catch (err) {{
    if (box && pathEl && codeEl) {{
      pathEl.textContent = 'Error opening config';
      codeEl.textContent = err.message;
      box.style.display = 'block';
    }}
  }}
}}

function toggleEditForm() {{
  const el = document.getElementById('creature-edit-form');
  if (el) el.classList.toggle('open');
}}

async function saveCreatureEdits(ev, biomeSlug, bucket, itemId) {{
  ev.preventDefault();
  const st = document.getElementById('edit-status');
  st.textContent = 'Saving...';
  const attacks = document.getElementById('ed-attacks').value.split('\\n')
    .map(l => l.trim()).filter(Boolean).map(l => {{
      const idx = l.indexOf(':');
      if (idx < 0) return {{ name: l, damage_types: [] }};
      return {{
        name: l.slice(0, idx).trim(),
        damage_types: l.slice(idx + 1).split(',').map(x => x.trim()).filter(Boolean)
      }};
    }});
  const drops = document.getElementById('ed-drops').value.split('\\n')
    .map(l => l.trim()).filter(Boolean).map(l => {{
      const parts = l.split(',').map(x => x.trim());
      return {{
        prefab: parts[0] || '',
        min: parseInt(parts[1] || '1', 10),
        max: parseInt(parts[2] || '1', 10),
        chance: parseFloat(parts[3] || '1.0')
      }};
    }}).filter(d => d.prefab);

  const patch = {{
    name: document.getElementById('ed-name').value,
    fantasy: {{
      summary: document.getElementById('ed-summary').value,
      ecology_role: document.getElementById('ed-ecology').value
    }},
    ai: {{
      temperament: document.getElementById('ed-temp').value,
      ai_type: document.getElementById('ed-aitype').value,
      pack_behavior: document.getElementById('ed-pack').value,
      alert_range_m: parseFloat(document.getElementById('ed-alert').value),
      tameable: document.getElementById('ed-tame').checked
    }},
    stats: {{
      health: parseInt(document.getElementById('ed-hp').value, 10),
      size_class: document.getElementById('ed-size').value,
      walk_speed: parseFloat(document.getElementById('ed-walk').value),
      run_speed: parseFloat(document.getElementById('ed-run').value)
    }},
    spawning: {{
      time_of_day: document.getElementById('ed-tod').value,
      max_spawned: parseInt(document.getElementById('ed-maxspawn').value, 10),
      group_min: parseInt(document.getElementById('ed-gmin').value, 10),
      group_max: parseInt(document.getElementById('ed-gmax').value, 10)
    }},
    combat: {{
      attacks: attacks,
      weaknesses: document.getElementById('ed-weak').value.split(',').map(x => x.trim()).filter(Boolean),
      resistances: document.getElementById('ed-res').value.split(',').map(x => x.trim()).filter(Boolean)
    }},
    drops: {{
      trophy_prefab: document.getElementById('ed-trophy').value.trim(),
      items: drops
    }}
  }};

  try {{
    const res = await fetch('/api/creature/update', {{
      method: 'POST',
      headers: {{ 'Content-Type': 'application/json' }},
      body: JSON.stringify({{ biome: biomeSlug, bucket, id: itemId, patch }})
    }});
    const data = await res.json();
    if (!res.ok || !data.ok) throw new Error(data.error || ('HTTP ' + res.status));
    location.reload();
  }} catch (err) {{
    st.textContent = 'Error: ' + err.message;
  }}
}}

let drawMode = 'rect';
let shapes = [];
let activeShape = null;

function setDrawMode(mode) {{
  drawMode = mode;
  const rBtn = document.getElementById('mode-rect-btn');
  const lBtn = document.getElementById('mode-lasso-btn');
  if (rBtn) rBtn.classList.toggle('active', mode === 'rect');
  if (lBtn) lBtn.classList.toggle('active', mode === 'lasso');
}}

function toggleInpaintMode() {{
  const panel = document.getElementById('inpaint-panel');
  const canvas = document.getElementById('inpaint-canvas');
  const link = document.getElementById('detail-img-link');
  const img = document.getElementById('detail-img');
  if (!panel || !canvas || !img) return;
  const open = panel.classList.toggle('open');
  canvas.style.display = open ? 'block' : 'none';
  if (link) link.style.pointerEvents = open ? 'none' : 'auto';
  if (open) {{
    canvas.width = img.clientWidth;
    canvas.height = img.clientHeight;
    redrawOverlay();
  }}
}}

function clearInpaintMask() {{
  shapes = [];
  activeShape = null;
  redrawOverlay();
}}

function redrawOverlay() {{
  const canvas = document.getElementById('inpaint-canvas');
  if (!canvas) return;
  const ctx = canvas.getContext('2d');
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  const all = activeShape ? [...shapes, activeShape] : shapes;
  ctx.fillStyle = 'rgba(229, 83, 75, 0.36)';
  ctx.strokeStyle = '#ff6b6b';
  ctx.lineWidth = 2;
  for (const s of all) {{
    if (s.type === 'rect') {{
      const x = Math.min(s.x0, s.x1), y = Math.min(s.y0, s.y1);
      const w = Math.abs(s.x1 - s.x0), h = Math.abs(s.y1 - s.y0);
      ctx.fillRect(x, y, w, h);
      ctx.strokeRect(x, y, w, h);
    }} else if (s.type === 'lasso' && s.pts.length > 1) {{
      ctx.beginPath();
      ctx.moveTo(s.pts[0][0], s.pts[0][1]);
      for (let i = 1; i < s.pts.length; i++) ctx.lineTo(s.pts[i][0], s.pts[i][1]);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }}
  }}
}}

(function initInpaintCanvas() {{
  const canvas = document.getElementById('inpaint-canvas');
  if (!canvas) return;
  const getPos = (e) => {{
    const r = canvas.getBoundingClientRect();
    return [(e.clientX - r.left) * (canvas.width / r.width), (e.clientY - r.top) * (canvas.height / r.height)];
  }};
  canvas.addEventListener('pointerdown', (e) => {{
    canvas.setPointerCapture(e.pointerId);
    const [x, y] = getPos(e);
    if (drawMode === 'rect') activeShape = {{ type: 'rect', x0: x, y0: y, x1: x, y1: y }};
    else activeShape = {{ type: 'lasso', pts: [[x, y]] }};
    redrawOverlay();
  }});
  canvas.addEventListener('pointermove', (e) => {{
    if (!activeShape) return;
    const [x, y] = getPos(e);
    if (activeShape.type === 'rect') {{ activeShape.x1 = x; activeShape.y1 = y; }}
    else activeShape.pts.push([x, y]);
    redrawOverlay();
  }});
  canvas.addEventListener('pointerup', () => {{
    if (!activeShape) return;
    shapes.push(activeShape);
    activeShape = null;
    redrawOverlay();
  }});
}})();

async function runInpaint(imageRel) {{
  const st = document.getElementById('inpaint-status');
  const img = document.getElementById('detail-img');
  const canvas = document.getElementById('inpaint-canvas');
  const prompt = (document.getElementById('inpaint-prompt').value || '').trim();
  const context = (document.getElementById('inpaint-context')?.value || '').trim();
  const include_context = Boolean(document.getElementById('inpaint-use-ctx')?.checked);
  const strength = parseFloat(document.getElementById('inpaint-strength').value || '0.85');
  if (!shapes.length) {{ st.textContent = 'Please draw at least one rectangle or lasso selection first.'; return; }}
  if (!prompt) {{ st.textContent = 'Please enter a prompt describing what should fill the selection.'; return; }}

  const mask = document.createElement('canvas');
  mask.width = img.naturalWidth || canvas.width;
  mask.height = img.naturalHeight || canvas.height;
  const sx = mask.width / canvas.width;
  const sy = mask.height / canvas.height;
  const mctx = mask.getContext('2d');
  mctx.fillStyle = '#000000';
  mctx.fillRect(0, 0, mask.width, mask.height);
  mctx.fillStyle = '#ffffff';
  for (const s of shapes) {{
    if (s.type === 'rect') {{
      const x = Math.min(s.x0, s.x1) * sx, y = Math.min(s.y0, s.y1) * sy;
      const w = Math.abs(s.x1 - s.x0) * sx, h = Math.abs(s.y1 - s.y0) * sy;
      mctx.fillRect(x, y, w, h);
    }} else if (s.type === 'lasso' && s.pts.length > 2) {{
      mctx.beginPath();
      mctx.moveTo(s.pts[0][0] * sx, s.pts[0][1] * sy);
      for (let i = 1; i < s.pts.length; i++) mctx.lineTo(s.pts[i][0] * sx, s.pts[i][1] * sy);
      mctx.closePath();
      mctx.fill();
    }}
  }}

  st.textContent = 'Submitting inpaint job...';
  try {{
    const res = await fetch('/api/inpaint', {{
      method: 'POST',
      headers: {{ 'Content-Type': 'application/json' }},
      body: JSON.stringify({{ image_rel: imageRel, mask_data_url: mask.toDataURL('image/png'), prompt, context, include_context, strength }})
    }});
    const data = await res.json();
    if (!res.ok || !data.ok) throw new Error(data.error || ('HTTP ' + res.status));
    const jobId = data.job_id;
    st.textContent = 'Job ' + jobId + ' queued...';
    const poll = setInterval(async () => {{
      const jr = await fetch('/api/jobs/' + jobId);
      const jd = await jr.json();
      st.textContent = jd.status.toUpperCase() + ': ' + (jd.log || '').split('\\n').slice(-3).join(' ');
      if (jd.status === 'done') {{
        clearInterval(poll);
        clearInpaintMask();
        const baseSrc = img.src.split('?')[0];
        img.src = baseSrc + '?t=' + Date.now();
        st.textContent = 'Inpaint complete! Reloading...';
        setTimeout(() => location.replace(location.pathname + '?t=' + Date.now()), 500);
      }} else if (jd.status === 'error') {{
        clearInterval(poll);
      }}
    }}, 1500);
  }} catch (err) {{
    st.textContent = 'Error: ' + err.message;
  }}
}}

async function revertInpaint(imageRel) {{
  try {{
    const res = await fetch('/api/inpaint/revert', {{
      method: 'POST',
      headers: {{ 'Content-Type': 'application/json' }},
      body: JSON.stringify({{ image_rel: imageRel }})
    }});
    const data = await res.json();
    if (!res.ok || !data.ok) throw new Error(data.error || ('HTTP ' + res.status));
    location.reload();
  }} catch (err) {{
    console.error('Revert failed:', err);
  }}
}}

function toggleRegenMode() {{
  const rp = document.getElementById('regen-panel');
  if (rp) rp.classList.toggle('open');
}}

async function runRegenConcept(biomeSlug, bucket, itemId) {{
  const st = document.getElementById('regen-status');
  const subject = (document.getElementById('regen-subject')?.value || '').trim();
  const preset = document.getElementById('regen-preset')?.value || 'sketchbook-ortho';
  const seed = parseInt(document.getElementById('regen-seed')?.value || '42', 10);
  const use_base_image = Boolean(document.getElementById('regen-use-base')?.checked);
  if (!subject) {{ st.textContent = 'Please enter a subject description.'; return; }}
  st.textContent = 'Submitting concept generation job...';
  try {{
    const res = await fetch('/api/regen_concept', {{
      method: 'POST',
      headers: {{ 'Content-Type': 'application/json' }},
      body: JSON.stringify({{ biome: biomeSlug, bucket, id: itemId, subject, preset, seed, use_base_image }})
    }});
    const data = await res.json();
    if (!res.ok || !data.ok) throw new Error(data.error || ('HTTP ' + res.status));
    const jobId = data.job_id;
    st.textContent = 'Job ' + jobId + ' queued...';
    const poll = setInterval(async () => {{
      const jr = await fetch('/api/jobs/' + jobId);
      const jd = await jr.json();
      st.textContent = jd.status.toUpperCase() + ': ' + (jd.log || '').split('\\n').slice(-3).join(' ');
      if (jd.status === 'done') {{
        clearInterval(poll);
        const img = document.getElementById('detail-img');
        if (img) img.src = img.src.split('?')[0] + '?t=' + Date.now();
        st.textContent = 'Concept generated! Reloading...';
        setTimeout(() => location.replace(location.pathname + '?t=' + Date.now()), 500);
      }} else if (jd.status === 'error') {{
        clearInterval(poll);
      }}
    }}, 1500);
  }} catch (err) {{
    st.textContent = 'Error: ' + err.message;
  }}
}}
</script>
</body>
</html>"""
    out_path = os.path.join(WIKI_ITEMS_DIR, f"{biome['slug']}_{item['id']}.html")
    with open(out_path, "w", encoding="utf-8") as f:
        f.write(page)
    return out_path


def build_all():
    os.makedirs(WIKI_BIOMES_DIR, exist_ok=True)
    os.makedirs(WIKI_ITEMS_DIR, exist_ok=True)

    biomes = load_biomes()
    biome_nav = "".join(
        f'<a href="../biomes/{x["slug"]}.html">{html.escape(x["name"].split(" (")[0])}</a>'
        for x in biomes
    )

    biome_counts = {}
    inventory_rows = []

    for b in biomes:
        slug = b["slug"]
        buckets = load_biome_objects(slug)

        creatures_list = [x for x in buckets["creatures"] if not x["archived"]]
        humanoids_list = [x for x in buckets["humanoids"] if not x["archived"]]
        pois_list = [x for x in buckets["pois"] if not x["archived"]]
        flora_list = [x for x in buckets["flora"] if not x["archived"]]
        props_list = [x for x in buckets["props"] if not x["archived"]]
        archived_list = [
            x for bname, _ in BUCKET_META for x in buckets[bname] if x["archived"]
        ]

        biome_counts[slug] = {
            "n_creatures": len(creatures_list) + len(humanoids_list),
            "n_pois": len(pois_list),
        }
        inventory_rows.append(
            f"| {b['name']} | {len(creatures_list)} | {len(humanoids_list)} | {len(pois_list)} | {len(flora_list)} | {len(props_list)} | {b['race']} | [docs/wiki/biomes/{slug}.html](../wiki/biomes/{slug}.html) |"
        )

        for it in creatures_list + humanoids_list + pois_list + flora_list + props_list + archived_list:
            build_item_detail_page(it, b, biome_nav)

        banner_path = os.path.join(CONTENT_BIOMES_DIR, slug, "banner.png")
        banner_html = (
            f'<div class="hero-art"><a href="{rel_url(banner_path, WIKI_BIOMES_DIR)}" target="_blank">'
            f'<img src="{rel_url(banner_path, WIKI_BIOMES_DIR)}" alt="{html.escape(b["name"])}"></a></div>'
            if os.path.isfile(banner_path)
            else ""
        )

        VANILLA_STOPS = [
            (1, "1 · Meadows"),
            (2, "2 · Black Forest"),
            (3, "3 · Swamp"),
            (4, "4 · Mountain"),
            (5, "5 · Plains"),
            (6, "6 · Mistlands"),
            (7, "7 · Ashlands"),
            (8, "8 · Deep North"),
        ]
        ticks_html = "".join(
            f'<div class="timeline-tick" style="left:{((idx - 1) / 7.0) * 100:.2f}%;">'
            f'<div class="timeline-tick-label">{lbl}</div></div>'
            for idx, lbl in VANILLA_STOPS
        )
        score = float(b["difficulty_score"])
        marker_pct = max(0.0, min(100.0, ((score - 1.0) / 7.0) * 100.0))

        page_html = f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{html.escape(b["name"])} — VikingWorlds Wiki</title>
<style>{CSS}</style>
</head>
<body>
<header class="topbar">
  <a class="brand" href="../index.html">⚔ VikingWorlds — Biome Atlas</a>
  <nav class="nav"><a href="../index.html">Atlas</a>{biome_nav}</nav>
</header>
<main class="container">
  <section class="hero" style="border-left: 5px solid {b["accent"]};">
    <div class="hero-split">
      {banner_html}
      <div>
        <h1>{html.escape(b["name"])}</h1>
        <p>{html.escape(b["summary"])}</p>
        <dl class="readme-kv">
          <dt>Core Fantasy</dt><dd>{html.escape(b["fantasy"])}</dd>
          <dt>Terrain</dt><dd>{html.escape(b["terrain_palette"])}</dd>
          <dt>Atmosphere</dt><dd>{html.escape(b["atmosphere"])}</dd>
          <dt>Progression</dt><dd>{html.escape(b["progression_gate"])}</dd>
        </dl>
      </div>
    </div>
    <div class="timeline-wrap">
      <div class="timeline-header">
        <strong>Difficulty Timeline</strong>
        <span>{score:.1f} / 8.0 — {html.escape(b["difficulty_label"])}</span>
      </div>
      <div class="timeline-track">
        {ticks_html}
        <div class="timeline-marker" style="left:{marker_pct:.2f}%;" title="{html.escape(b['name'])} ({score:.1f}/8.0)"></div>
      </div>
    </div>
  </section>

  <h2 class="section-title"><span>Creatures ({len(creatures_list)})</span></h2>
  <div class="card-grid">{"".join(render_item_card(it, slug, WIKI_BIOMES_DIR, card_mode="temperament") for it in creatures_list)}</div>

  <h2 class="section-title"><span>Humanoids — {html.escape(b["race"])} ({len(humanoids_list)})</span></h2>
  <div class="faction-grid">{"".join(render_item_card(it, slug, WIKI_BIOMES_DIR, card_mode="temperament") for it in humanoids_list)}</div>

  <h2 class="section-title"><span>Points of Interest ({len(pois_list)})</span></h2>
  <div class="card-grid">{"".join(render_item_card(it, slug, WIKI_BIOMES_DIR, card_mode="none") for it in pois_list)}</div>

  <h2 class="section-title"><span>Flora &amp; Minerals ({len(flora_list)})</span></h2>
  <div class="card-grid">{"".join(render_item_card(it, slug, WIKI_BIOMES_DIR, card_mode="drops") for it in flora_list)}</div>

  <h2 class="section-title"><span>Props ({len(props_list)})</span></h2>
  <div class="card-grid">{"".join(render_item_card(it, slug, WIKI_BIOMES_DIR, card_mode="none") for it in props_list)}</div>
  {"" if not archived_list else f'<details class="archive-details"><summary>Archived Concepts ({len(archived_list)})</summary><div class="card-grid">{"".join(render_item_card(it, slug, WIKI_BIOMES_DIR, card_mode=("temperament" if it["bucket"] in ("creatures", "humanoids") else "none")) for it in archived_list)}</div></details>'}
</main>
{ARCHIVE_JS}
</body>
</html>"""
        with open(os.path.join(WIKI_BIOMES_DIR, f"{slug}.html"), "w", encoding="utf-8") as f:
            f.write(page_html)

    # 2. Landing page (docs/wiki/index.html)
    biome_by_slug = {b["slug"]: b for b in biomes}
    VANILLA_ROWS = [
        {"num": 1, "name": "Meadows", "accent": "#76a352", "custom_slugs": []},
        {"num": 2, "name": "Black Forest", "accent": "#4d6b47", "custom_slugs": []},
        {"num": 3, "name": "Swamp", "accent": "#687a52", "custom_slugs": ["borealfen", "emeraldjungle", "alpinemoor"]},
        {"num": 4, "name": "Mountain", "accent": "#8aa3b8", "custom_slugs": ["coralreef"]},
        {"num": 5, "name": "Plains", "accent": "#c89f4b", "custom_slugs": ["badlands"]},
        {"num": 6, "name": "Mistlands", "accent": "#7b6ca8", "custom_slugs": ["permafrosttundra"]},
        {"num": 7, "name": "Ashlands", "accent": "#c4573d", "custom_slugs": ["primevalwilds", "savannah"]},
        {"num": 8, "name": "Deep North", "accent": "#9ec5e6", "custom_slugs": []},
    ]

    def build_custom_card(b):
        slug = b["slug"]
        cnt = biome_counts[slug]
        banner_path = os.path.join(CONTENT_BIOMES_DIR, slug, "banner.png")
        thumb = rel_url(banner_path, WIKI_DIR) if os.path.isfile(banner_path) else ""
        return (
            f'<a class="biome-card" href="biomes/{slug}.html">'
            f'<img src="{thumb}" alt="{html.escape(b["name"])}">'
            f'<div class="biome-card-body">'
            f'<h2 style="margin:0;">{html.escape(b["name"])}</h2>'
            f'<div class="biome-meta" style="margin-top:4px;">'
            f'<strong>Unique Creatures:</strong> {cnt["n_creatures"]} &nbsp;·&nbsp; <strong>Unique POIs:</strong> {cnt["n_pois"]}'
            f'</div>'
            f'<div class="concept-note" style="margin-top:4px;">{html.escape(b["tagline"])}</div>'
            f'</div></a>'
        )

    rows_html = []
    for row in VANILLA_ROWS:
        vanilla_html = (
            f'<div class="vanilla-card" style="border-left: 4px solid {row["accent"]};">'
            f'<span class="vanilla-badge">Vanilla · {row["num"]}</span>'
            f'<h2>{row["num"]} · {html.escape(row["name"])}</h2>'
            f'</div>'
        )
        if row["custom_slugs"]:
            custom_cards = "".join(build_custom_card(biome_by_slug[s]) for s in row["custom_slugs"] if s in biome_by_slug)
            right_html = f'<div class="tier-custom-grid">{custom_cards}</div>'
        else:
            right_html = '<div class="tier-empty">—</div>'
        rows_html.append(f'<section class="tier-row">{vanilla_html}{right_html}</section>')

    index_nav = "".join(
        f'<a href="biomes/{x["slug"]}.html">{html.escape(x["name"].split(" (")[0])}</a>'
        for x in biomes
    )
    index_html = f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>VikingWorlds — Biome Atlas &amp; Mod Wiki</title>
<style>{CSS}</style>
</head>
<body>
<header class="topbar">
  <span class="brand">⚔ VikingWorlds — Biome Atlas</span>
  <nav class="nav">{index_nav}</nav>
</header>
<main class="container">
  <div class="tier-matrix">
    {"".join(rows_html)}
  </div>
</main>
</body>
</html>"""
    with open(os.path.join(WIKI_DIR, "index.html"), "w", encoding="utf-8") as f:
        f.write(index_html)

    # 3. Markdown inventory
    os.makedirs(os.path.dirname(INVENTORY_MD), exist_ok=True)
    md_lines = [
        "# VikingWorlds — Content Inventory",
        "",
        "> Auto-generated by `scripts/build_wiki.py` from `content/biomes/<slug>/`.",
        "",
        "| Biome | Creatures | Humanoids | POIs | Flora/Minerals | Props | Unified Faction | Wiki Page |",
        "|---|---:|---:|---:|---:|---:|---|---|",
        *inventory_rows,
        "",
    ]
    with open(INVENTORY_MD, "w", encoding="utf-8") as f:
        f.write("\n".join(md_lines))

    print(f"Generated Wiki at {WIKI_DIR}\\index.html + {len(biomes)} biome pages + item detail pages + {INVENTORY_MD}")


if __name__ == "__main__":
    build_all()
