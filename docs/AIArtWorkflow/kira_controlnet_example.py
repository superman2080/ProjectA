import json, base64, urllib.request, sys
img = base64.b64encode(open('kira_render.png','rb').read()).decode()
P = ("1girl, solo, petite, full body, fighting stance, holding katana, two-handed, looking at viewer, expressionless, cold eyes, "
     "black hair, hair bun, red hair ribbon, long sidelocks, red eyes, pale skin, bandaid on cheek, (solid red knit scarf:1.3), "
     "black hooded coat, (black coat:1.2), thin white stripes on coat, dark turtleneck, black gloves, (black pantyhose:1.3), black boots, lace-up boots")
NEG = "jewelry, mask, sunglasses, school uniform, multiple girls, text, sign text, grey coat, red hair, white pantyhose, white legwear, striped scarf, white scarf, red coat, red stripes"
def cn(module, model, w, end):
    return {"enabled": True, "image": img, "module": module, "model": model, "weight": w,
            "guidance_start": 0.0, "guidance_end": end, "pixel_perfect": True,
            "resize_mode": "Crop and Resize", "control_mode": "Balanced"}
base = {"styles": ["Game_Character"], "seed": 19991227, "steps": 28, "cfg_scale": 6.5, "sampler_name": "Euler a",
        "width": 832, "height": 1216, "negative_prompt": NEG,
        "override_settings": {"sd_model_checkpoint": "waiANIPONYXL_v140", "CLIP_stop_at_last_layers": 2},
        "override_settings_restore_afterwards": True}
ad = {"args": [True, False, {"ad_model": "face_yolov8n.pt", "ad_denoising_strength": 0.35}]}
jobs = {
 "kira_cn_street_v2": ("txt2img", dict(base, prompt=P + ", night, city street, snow, 1990s, neon lights, blurry background, cinematic lighting",
     alwayson_scripts={"ControlNet": {"args": [cn("canny", "xinsir_canny_v2_sdxl [ab7dc06d]", 0.65, 0.8),
                                              cn("depth_anything", "xinsir_depth_sdxl [e590f04c]", 0.5, 0.7)]}, "ADetailer": ad})),
}
for name, (ep, body) in jobs.items():
    req = urllib.request.Request(f"http://127.0.0.1:7860/sdapi/v1/{ep}", json.dumps(body).encode(), {"Content-Type": "application/json"})
    try: d = json.load(urllib.request.urlopen(req, timeout=900))
    except urllib.error.HTTPError as e: print(name, e.read()[:500]); continue
    for i, im in enumerate(d["images"]):
        open(f"{name}_{i}.png", "wb").write(base64.b64decode(im))
    print(name, len(d["images"]), "ControlNet" in d["info"] or "Control" in d["info"])
