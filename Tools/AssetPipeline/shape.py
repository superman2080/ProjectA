"""Step 3 — TripoSG geometry from each prop's chosen concept image (local, MIT).

Run with the TripoSG venv (C:\\AI\\TripoSG, see docs/!Guides/Guide_AssetPipeline.md):
  C:/AI/TripoSG/.venv/Scripts/python.exe Tools/AssetPipeline/shape.py [--only Prop_A] [--work C:/AI/AssetPipelineWork]

Input:  <work>/<prop>/concept_source.png  (the chosen concept_<seed>_raw.png, copied by hand)
Output: <work>/<prop>/concept.png        (cut out with rembg IS-Net, Apache-2.0 — TripoSG's RMBG-1.4 is never loaded)
        <work>/<prop>/shape_high.glb
The model is loaded once for the whole batch.
"""
import argparse
import json
import sys
import time
from pathlib import Path

TRIPOSG = Path("C:/AI/TripoSG")
sys.path.insert(0, str(TRIPOSG))
sys.path.insert(0, str(TRIPOSG / "scripts"))

import numpy as np  # noqa: E402
import torch  # noqa: E402
import trimesh  # noqa: E402
from image_process import prepare_image  # noqa: E402
from PIL import Image  # noqa: E402
from rembg import new_session, remove  # noqa: E402
from triposg.pipelines.pipeline_triposg import TripoSGPipeline  # noqa: E402

PROPS = Path(__file__).with_name("props.json")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    ap.add_argument("--work", default="C:/AI/AssetPipelineWork")
    ap.add_argument("--seed", type=int, default=42)
    ap.add_argument("--steps", type=int, default=50)
    args = ap.parse_args()

    only = {n for n in args.only.split(",") if n}
    props = [p for p in json.loads(PROPS.read_text(encoding="utf-8"))["props"] if not only or p["name"] in only]
    seg = new_session("isnet-general-use")
    pipe = TripoSGPipeline.from_pretrained(str(TRIPOSG / "pretrained_weights" / "TripoSG")).to("cuda", torch.float16)

    for prop in props:
        folder = Path(args.work) / prop["name"]
        source = folder / "concept_source.png"
        if not source.exists():
            print(f'{prop["name"]}: no concept_source.png (copy the chosen concept_<seed>_raw.png) - skipped')
            continue
        t0 = time.time()
        concept = folder / "concept.png"
        remove(Image.open(source), session=seg, post_process_mask=True).save(concept)
        img = prepare_image(str(concept), bg_color=np.array([1.0, 1.0, 1.0]), rmbg_net=None)
        out = pipe(
            image=img,
            generator=torch.Generator(device="cuda").manual_seed(args.seed),
            num_inference_steps=args.steps,
            guidance_scale=7.0,
            use_flash_decoder=False,  # flash decoder needs diso (no Windows wheel)
        ).samples[0]
        mesh = trimesh.Trimesh(out[0].astype(np.float32), np.ascontiguousarray(out[1]))
        mesh.export(folder / "shape_high.glb")
        print(f'{prop["name"]}: {len(mesh.faces)} triangles, {time.time() - t0:.0f}s -> {folder / "shape_high.glb"}')


if __name__ == "__main__":
    main()
