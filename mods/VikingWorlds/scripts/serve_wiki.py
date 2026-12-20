"""
Local HTTP server for the VikingWorlds Wiki with live archival, creature editing,
Open Config, and background GPU inpainting support.

Serves static files from VikingWorlds/ on 127.0.0.1:8765 and exposes:
  POST /api/archive          {"biome": "<slug>", "bucket": "creatures|humanoids|pois|flora|props", "id": "<DV_...>", "archived": true|false}
  POST /api/creature/update  {"biome": "<slug>", "bucket": "creatures|humanoids", "id": "<DV_...>", "patch": { ... }}
  POST /api/open_config      {"biome": "<slug>", "bucket": "...", "id": "<DV_...>"}
  POST /api/inpaint          {"image_rel": "...", "mask_data_url": "...", "prompt": "...", "context": "...", "include_context": true, "strength": 0.85}
  POST /api/inpaint/revert   {"image_rel": "..."}
  POST /api/regen_concept    {"biome": "<slug>", "bucket": "...", "id": "<DV_...>", "subject": "...", "preset": "...", "seed": 42}
  GET  /api/jobs/<job_id>    {"job_id": "...", "status": "queued|running|done|error", "log": "..."}
"""

import base64
import json
import os
import queue
import re
import shutil
import subprocess
import sys
import threading
import uuid
import yaml
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer

ROOT = r"VikingWorlds"
WORKSPACE_ROOT = r"."
CONTENT_BIOMES_DIR = os.path.join(ROOT, "content", "biomes")
INPAINT_TMP_DIR = os.path.join(ROOT, "docs", "design", ".inpaint_tmp")
VENV_PYTHON = os.path.join(WORKSPACE_ROOT, "AssetPipeline", ".venv_2d", "Scripts", "python.exe")
CONCEPT_GEN_PY = os.path.join(WORKSPACE_ROOT, "AssetPipeline", "AI", "concept_gen.py")

SCRIPTS_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, SCRIPTS_DIR)

import build_wiki  # noqa: E402

_LOCK = threading.Lock()
_SAFE_RE = re.compile(r"^[A-Za-z0-9_-]+$")
_VALID_BUCKETS = {"creatures", "humanoids", "pois", "flora", "props"}
_JOB_QUEUE = queue.Queue()
_JOBS = {}


def _job_worker():
    while True:
        job_id, fn = _JOB_QUEUE.get()
        try:
            _JOBS[job_id]["status"] = "running"
            fn(job_id)
            if _JOBS[job_id]["status"] == "running":
                _JOBS[job_id]["status"] = "done"
        except Exception as exc:
            _JOBS[job_id]["status"] = "error"
            _JOBS[job_id]["log"] += f"\nERROR: {exc}"
        finally:
            _JOB_QUEUE.task_done()


threading.Thread(target=_job_worker, daemon=True).start()


def _resolve_config_yaml(biome, bucket, item_id):
    if not _SAFE_RE.match(biome) or not _SAFE_RE.match(item_id) or bucket not in _VALID_BUCKETS:
        raise ValueError("Invalid biome, bucket, or id")
    cfg_path = os.path.join(CONTENT_BIOMES_DIR, biome, bucket, item_id, "config.yaml")
    if not os.path.isfile(cfg_path):
        raise FileNotFoundError(f"Config not found: content/biomes/{biome}/{bucket}/{item_id}/config.yaml")
    return cfg_path


def _resolve_safe_image(image_rel):
    rel_clean = str(image_rel or "").replace("\\", "/").lstrip("/")
    abs_path = os.path.realpath(os.path.join(ROOT, rel_clean))
    root_real = os.path.realpath(ROOT)
    if not abs_path.startswith(root_real + os.sep):
        raise ValueError("Image path outside VikingWorlds root")
    if not abs_path.lower().endswith(".png") or not os.path.isfile(abs_path):
        raise FileNotFoundError(f"Image not found: {rel_clean}")
    return abs_path


def _backup_path_for(abs_img):
    return abs_img[:-4] + ".bak.png"


def _apply_creature_patch(data, patch):
    if "name" in patch and str(patch["name"]).strip():
        data["name"] = str(patch["name"]).strip()

    if "fantasy" in patch and isinstance(patch["fantasy"], dict):
        f_p = patch["fantasy"]
        if "summary" in f_p:
            data["fantasy"]["summary"] = str(f_p["summary"]).strip()
        if "ecology_role" in f_p:
            data["fantasy"]["ecology_role"] = str(f_p["ecology_role"]).strip()

    if "ai" in patch and isinstance(patch["ai"], dict):
        a_p = patch["ai"]
        if a_p.get("temperament") in ("Hostile", "Neutral", "Shy"):
            data["ai"]["temperament"] = a_p["temperament"]
        if a_p.get("ai_type") in ("MonsterAI", "AnimalAI"):
            data["ai"]["ai_type"] = a_p["ai_type"]
        if a_p.get("pack_behavior") in ("Solitary", "Pair", "Pack", "Herd", "Boss"):
            data["ai"]["pack_behavior"] = a_p["pack_behavior"]
        if "tameable" in a_p:
            data["ai"]["tameable"] = bool(a_p["tameable"])
        if "alert_range_m" in a_p:
            data["ai"]["alert_range_m"] = max(1.0, float(a_p["alert_range_m"]))

    if "stats" in patch and isinstance(patch["stats"], dict):
        s_p = patch["stats"]
        if "health" in s_p:
            data["stats"]["health"] = max(1, int(round(float(s_p["health"]))))
        if "walk_speed" in s_p:
            data["stats"]["walk_speed"] = max(0.0, float(s_p["walk_speed"]))
        if "run_speed" in s_p:
            data["stats"]["run_speed"] = max(0.0, float(s_p["run_speed"]))
        if s_p.get("size_class") in ("Small", "Medium", "Large", "Huge", "Boss"):
            data["stats"]["size_class"] = s_p["size_class"]

    if "spawning" in patch and isinstance(patch["spawning"], dict):
        sp_p = patch["spawning"]
        if sp_p.get("time_of_day") in ("Always", "Day", "Night", "Altar", "POI"):
            data["spawning"]["time_of_day"] = sp_p["time_of_day"]
        if "max_spawned" in sp_p:
            data["spawning"]["max_spawned"] = max(1, int(sp_p["max_spawned"]))
        if "group_min" in sp_p:
            data["spawning"]["group_min"] = max(1, int(sp_p["group_min"]))
        if "group_max" in sp_p:
            data["spawning"]["group_max"] = max(data["spawning"]["group_min"], int(sp_p["group_max"]))

    if "combat" in patch and isinstance(patch["combat"], dict):
        c_p = patch["combat"]
        if "attacks" in c_p and isinstance(c_p["attacks"], list):
            cleaned_attacks = []
            for atk in c_p["attacks"]:
                nm = str(atk.get("name", "")).strip()
                if not nm:
                    continue
                dts = [str(x).strip() for x in atk.get("damage_types", []) if str(x).strip()]
                cleaned_attacks.append({"name": nm, "damage_types": dts})
            data["combat"]["attacks"] = cleaned_attacks
        if "weaknesses" in c_p and isinstance(c_p["weaknesses"], list):
            data["combat"]["weaknesses"] = [str(x).strip() for x in c_p["weaknesses"] if str(x).strip()]
        if "resistances" in c_p and isinstance(c_p["resistances"], list):
            data["combat"]["resistances"] = [str(x).strip() for x in c_p["resistances"] if str(x).strip()]

    if "drops" in patch and isinstance(patch["drops"], dict):
        d_p = patch["drops"]
        if "trophy_prefab" in d_p:
            tp = str(d_p["trophy_prefab"] or "").strip()
            data["drops"]["trophy_prefab"] = tp if tp else None
        if "items" in d_p and isinstance(d_p["items"], list):
            cleaned_items = []
            for it in d_p["items"]:
                prefab = str(it.get("prefab", "")).strip()
                if not prefab:
                    continue
                mn = max(0, int(it.get("min", 1)))
                mx = max(max(1, mn), int(it.get("max", 1)))
                ch = min(1.0, max(0.0, float(it.get("chance", 1.0))))
                cleaned_items.append({"prefab": prefab, "min": mn, "max": mx, "chance": ch})
            data["drops"]["items"] = cleaned_items


class WikiRequestHandler(SimpleHTTPRequestHandler):
    def end_headers(self):
        self.send_header("Cache-Control", "no-store, no-cache, must-revalidate, max-age=0")
        super().end_headers()

    def _send_json(self, code, obj):
        body = json.dumps(obj).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def _read_json_body(self, max_bytes=16 * 1024 * 1024):
        length = int(self.headers.get("Content-Length", "0") or 0)
        if length <= 0 or length > max_bytes:
            raise ValueError(f"Invalid Content-Length: {length}")
        return json.loads(self.rfile.read(length).decode("utf-8"))

    def do_GET(self):
        if self.path.startswith("/api/jobs/"):
            job_id = self.path.split("/api/jobs/", 1)[1].split("?")[0].strip()
            job = _JOBS.get(job_id)
            if not job:
                self._send_json(404, {"error": "Job not found"})
                return
            self._send_json(200, job)
            return
        super().do_GET()

    def do_POST(self):
        try:
            if self.path == "/api/archive":
                self._handle_archive()
            elif self.path == "/api/creature/update":
                self._handle_creature_update()
            elif self.path == "/api/open_config":
                self._handle_open_config()
            elif self.path == "/api/inpaint":
                self._handle_inpaint()
            elif self.path == "/api/inpaint/revert":
                self._handle_inpaint_revert()
            elif self.path == "/api/regen_concept":
                self._handle_regen_concept()
            else:
                self.send_error(404, "Unknown endpoint")
        except Exception as exc:
            self._send_json(400, {"ok": False, "error": str(exc)})

    def _handle_archive(self):
        payload = self._read_json_body(8192)
        biome = str(payload.get("biome", "")).strip()
        bucket = str(payload.get("bucket", "creatures")).strip()
        item_id = str(payload.get("id", "")).strip()
        archived = bool(payload.get("archived", True))
        cfg_path = _resolve_config_yaml(biome, bucket, item_id)

        with _LOCK:
            with open(cfg_path, "r", encoding="utf-8") as f:
                data = yaml.safe_load(f) or {}
            data["archived"] = archived
            with open(cfg_path, "w", encoding="utf-8") as f:
                yaml.safe_dump(data, f, sort_keys=False, allow_unicode=True, default_flow_style=False)
            build_wiki.build_all()

        self._send_json(200, {"ok": True, "biome": biome, "bucket": bucket, "id": item_id, "archived": archived})

    def _handle_creature_update(self):
        payload = self._read_json_body(65536)
        biome = str(payload.get("biome", "")).strip()
        bucket = str(payload.get("bucket", "creatures")).strip()
        item_id = str(payload.get("id", "")).strip()
        patch = payload.get("patch", {})
        if not isinstance(patch, dict):
            raise ValueError("patch must be an object")
        cfg_path = _resolve_config_yaml(biome, bucket, item_id)

        with _LOCK:
            with open(cfg_path, "r", encoding="utf-8") as f:
                data = yaml.safe_load(f) or {}
            _apply_creature_patch(data, patch)
            with open(cfg_path, "w", encoding="utf-8") as f:
                yaml.safe_dump(data, f, sort_keys=False, allow_unicode=True, default_flow_style=False)
            build_wiki.build_all()

        self._send_json(200, {"ok": True, "biome": biome, "bucket": bucket, "id": item_id})

    def _handle_open_config(self):
        payload = self._read_json_body(4096)
        biome = str(payload.get("biome", "")).strip()
        bucket = str(payload.get("bucket", "creatures")).strip()
        item_id = str(payload.get("id", "")).strip()
        cfg_path = _resolve_config_yaml(biome, bucket, item_id)

        opened_with = "default"
        try:
            os.startfile(cfg_path)
        except OSError:
            subprocess.Popen(["notepad.exe", cfg_path])
            opened_with = "notepad"
        with open(cfg_path, "r", encoding="utf-8") as f:
            raw_yaml = f.read()
        self._send_json(200, {"ok": True, "path": cfg_path, "opened_with": opened_with, "yaml": raw_yaml})

    def _handle_inpaint(self):
        payload = self._read_json_body(16 * 1024 * 1024)
        abs_img = _resolve_safe_image(payload.get("image_rel", ""))
        prompt = str(payload.get("prompt", "")).strip()
        context = str(payload.get("context", "")).strip()
        include_context = bool(payload.get("include_context", True))
        if not prompt:
            raise ValueError("Inpaint prompt is required")
        final_prompt = f"{prompt}. {context}" if (include_context and context) else prompt
        strength = min(1.0, max(0.05, float(payload.get("strength", 0.95))))
        seed = int(payload.get("seed", uuid.uuid4().int % 90000 + 1000))
        steps = max(4, min(20, int(payload.get("steps", 8))))

        mask_data_url = str(payload.get("mask_data_url", ""))
        if not mask_data_url.startswith("data:image/png;base64,"):
            raise ValueError("mask_data_url must be a base64 PNG data URL")
        mask_bytes = base64.b64decode(mask_data_url.split(",", 1)[1])

        os.makedirs(INPAINT_TMP_DIR, exist_ok=True)
        job_id = uuid.uuid4().hex[:10]
        mask_path = os.path.join(INPAINT_TMP_DIR, f"{job_id}_mask.png")
        with open(mask_path, "wb") as f:
            f.write(mask_bytes)

        bak_path = _backup_path_for(abs_img)
        if not os.path.isfile(bak_path):
            shutil.copy2(abs_img, bak_path)

        _JOBS[job_id] = {
            "job_id": job_id,
            "status": "queued",
            "log": f"Queued inpaint for {os.path.basename(abs_img)}...",
        }

        def run_job(jid):
            cmd = [
                VENV_PYTHON,
                CONCEPT_GEN_PY,
                "--input-image",
                abs_img,
                "--mask",
                mask_path,
                "--prompt",
                final_prompt,
                "--strength",
                f"{strength:.2f}",
                "--steps",
                str(steps),
                "--seed",
                str(seed),
                "--out",
                abs_img,
            ]
            _JOBS[jid]["log"] = f"Running Flux2KleinInpaintPipeline on {os.path.basename(abs_img)}...\n"
            proc = subprocess.run(cmd, cwd=WORKSPACE_ROOT, capture_output=True, text=True)
            _JOBS[jid]["log"] += (proc.stdout or "") + ("\n" + proc.stderr if proc.stderr else "")
            if proc.returncode != 0:
                raise RuntimeError(f"concept_gen.py exited with code {proc.returncode}")
            with _LOCK:
                build_wiki.build_all()

        _JOB_QUEUE.put((job_id, run_job))
        self._send_json(200, {"ok": True, "job_id": job_id})

    def _handle_inpaint_revert(self):
        payload = self._read_json_body(4096)
        abs_img = _resolve_safe_image(payload.get("image_rel", ""))
        bak_path = _backup_path_for(abs_img)
        if not os.path.isfile(bak_path):
            raise FileNotFoundError("No backup (.bak.png) exists for this image yet.")
        with _LOCK:
            shutil.copy2(bak_path, abs_img)
            build_wiki.build_all()
        self._send_json(200, {"ok": True})

    def _handle_regen_concept(self):
        payload = self._read_json_body(32768)
        biome = str(payload.get("biome", "")).strip()
        bucket = str(payload.get("bucket", "creatures")).strip()
        item_id = str(payload.get("id", "")).strip()
        subject = str(payload.get("subject", "")).strip()
        preset = str(payload.get("preset", "sketchbook-ortho")).strip()
        seed = int(payload.get("seed", 42))
        use_base_image = bool(payload.get("use_base_image", False))
        if not subject:
            raise ValueError("Subject prompt is required")
        _resolve_config_yaml(biome, bucket, item_id)

        concept_dir = os.path.join(CONTENT_BIOMES_DIR, biome, bucket, item_id, "concept")
        os.makedirs(concept_dir, exist_ok=True)
        out_png = os.path.join(concept_dir, "concept.png")
        bak_png = _backup_path_for(out_png)
        had_existing = os.path.isfile(out_png)
        if had_existing:
            shutil.copy2(out_png, bak_png)

        job_id = uuid.uuid4().hex[:10]
        _JOBS[job_id] = {
            "job_id": job_id,
            "status": "queued",
            "log": f"Queued concept regeneration for {item_id} (preset={preset}, seed={seed}, base={use_base_image})...",
        }

        def run_job(jid):
            cmd = [
                VENV_PYTHON,
                CONCEPT_GEN_PY,
                "--subject",
                subject,
                "--preset",
                preset,
                "--seed",
                str(seed),
                "--out",
                out_png,
            ]
            if use_base_image and had_existing and os.path.isfile(bak_png):
                cmd.extend(["--input-image", bak_png])
            _JOBS[jid]["log"] = f"Generating concept art for {item_id}...\n"
            proc = subprocess.run(cmd, cwd=WORKSPACE_ROOT, capture_output=True, text=True)
            _JOBS[jid]["log"] += (proc.stdout or "") + ("\n" + proc.stderr if proc.stderr else "")
            if proc.returncode != 0:
                raise RuntimeError(f"concept_gen.py exited with code {proc.returncode}")
            with _LOCK:
                build_wiki.build_all()

        _JOB_QUEUE.put((job_id, run_job))
        self._send_json(200, {"ok": True, "job_id": job_id})

    def log_message(self, format, *args):
        pass


def main():
    build_wiki.build_all()
    handler = partial(WikiRequestHandler, directory=ROOT)
    server = ThreadingHTTPServer(("127.0.0.1", 8765), handler)
    print("Serving VikingWorlds Wiki on http://127.0.0.1:8765/docs/wiki/index.html", flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
