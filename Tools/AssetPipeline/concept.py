"""Step 2 — concept image for a prop (shape source for TripoSG), via the local WebUI API.

Prompt = ArtDirection.json `propConcept3D` (localPrefix + tags + prop description + positive).
Background removal happens in shape.py (rembg) - pick one concept_<seed>_raw.png and copy it to concept_source.png.

  python Tools/AssetPipeline/concept.py [--only Prop_A,Prop_B] [--seeds 2] [--work C:/AI/AssetPipelineWork]
"""
import argparse
import base64
import io
import json
import urllib.request
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets" / "04. Datas" / "ArtDirection" / "ArtDirection.json"
PROPS = Path(__file__).with_name("props.json")


def block(art, block_id):
    return next(p for p in art["prompts"] if p["id"] == block_id)


def txt2img(url, prompt, negative, seed, checkpoint):
    body = {
        "prompt": prompt, "negative_prompt": negative, "seed": seed,
        "width": 1024, "height": 1024, "steps": 30, "cfg_scale": 7.0, "sampler_name": "Euler a",
        "override_settings": {"sd_model_checkpoint": checkpoint, "CLIP_stop_at_last_layers": 1},
    }
    req = urllib.request.Request(url + "/sdapi/v1/txt2img", json.dumps(body).encode(), {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=600) as r:
        data = json.load(r)
    return Image.open(io.BytesIO(base64.b64decode(data["images"][0]))).convert("RGB")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    ap.add_argument("--seeds", type=int, default=2)
    ap.add_argument("--seed", type=int, default=19991227)
    ap.add_argument("--checkpoint", default="sd_xl_base_1.0")  # Pony checkpoints draw people instead of objects
    ap.add_argument("--url", default="http://127.0.0.1:7860")
    ap.add_argument("--work", default="C:/AI/AssetPipelineWork")
    args = ap.parse_args()

    art = json.loads(ART.read_text(encoding="utf-8"))
    cfg = json.loads(PROPS.read_text(encoding="utf-8"))
    b = block(art, "propConcept3D")
    only = {n for n in args.only.split(",") if n}
    for prop in cfg["props"]:
        if only and prop["name"] not in only:
            continue
        out = Path(args.work) / prop["name"]
        out.mkdir(parents=True, exist_ok=True)
        prompt = f'{b["localPrefix"]} {prop.get("tags", "")}, {prop["description"]} {b["positive"]}'
        negative = f'{b["localNegative"]}, {b["negative"]}'
        for i in range(args.seeds):
            seed = args.seed + i
            img = txt2img(args.url, prompt, negative, seed, args.checkpoint)
            img.save(out / f"concept_{seed}_raw.png")
            print(f'{prop["name"]} seed {seed} -> {out / f"concept_{seed}_raw.png"}')


if __name__ == "__main__":
    main()
