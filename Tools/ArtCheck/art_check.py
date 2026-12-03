"""Art direction checker — tests images against Assets/04. Datas/ArtDirection/ArtDirection.json.

Usage:
  python Tools/ArtCheck/art_check.py --mode scene <png or folder>...   # in-game screen captures
  python Tools/ArtCheck/art_check.py --mode image <png or folder>...   # generated art / textures

Exit code 0 = all pass, 1 = at least one FAIL. WARN lines do not fail.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RULES = ROOT / "Assets" / "04. Datas" / "ArtDirection" / "ArtDirection.json"


def load_rules():
    return json.loads(RULES.read_text(encoding="utf-8"))


def to_hsv(path, max_side=320):
    img = Image.open(path).convert("RGBA")
    img.thumbnail((max_side, max_side))
    a = np.asarray(img).astype(np.float32) / 255.0
    rgb, alpha = a[..., :3].reshape(-1, 3), a[..., 3].reshape(-1)
    rgb = rgb[alpha > 0.5]  # transparent pixels are not part of the picture
    mx, mn = rgb.max(1), rgb.min(1)
    v = mx
    s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    d = np.maximum(mx - mn, 1e-6)
    r, g, b = rgb[:, 0], rgb[:, 1], rgb[:, 2]
    h = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return h, s, v


def in_hue(h, lo, hi):
    return (h >= lo) & (h < hi) if lo < hi else (h >= lo) | (h < hi)  # wraps around 360 (red)


def hue_shares(rules, h):
    total = max(len(h), 1)
    return {e["name"]: (in_hue(h, e["min"], e["max"]).sum() / total, e["rule"]) for e in rules["hues"]}


def check(path, mode, rules):
    h, s, v = to_hsv(path)
    fails, warns, info = [], [], []
    if len(v) == 0:
        return ["no visible pixels (fully transparent)"], warns, info
    if mode == "scene":
        sc = rules["screen"]
        dark = (v < sc["darkValueMax"]).mean()
        lit_mask = (v >= sc["litValueMin"]) & (s >= sc["litSaturationMin"])
        lit = lit_mask.mean()
        closeup = any(k in Path(path).stem for k in sc.get("closeupKeywords", []))
        info.append(f"dark {dark:.0%} (target {sc['darkRatioMin']:.0%}~{sc['darkRatioMax']:.0%}), colored light {lit:.0%} (max {sc['litRatioMax']:.0%})"
                    + ("  [close-up: ratios not checked]" if closeup else ""))
        if not closeup and not sc["darkRatioMin"] <= dark <= sc["darkRatioMax"]:
            fails.append(f"dark ratio {dark:.0%} out of range")
        if not closeup and lit > sc["litRatioMax"]:
            fails.append(f"colored light {lit:.0%} > {sc['litRatioMax']:.0%}")
        forbidden_max, red_warn, hs = sc["forbiddenShareMax"], sc["redShareWarn"], h[lit_mask]
        screen_min, limited_warn = sc["forbiddenScreenMin"], sc["limitedShareWarn"]
    else:
        im = rules["image"]
        hi_mask = (v >= im["highSaturationValueMin"]) & (s >= im["highSaturationMin"])
        hi = hi_mask.mean()
        surface = (s > im["surfaceSaturationMax"]).mean()
        info.append(f"over-surface-saturation {surface:.0%}, near-pure color {hi:.0%} (max {im['highSaturationRatioMax']:.0%})")
        if hi > im["highSaturationRatioMax"]:
            fails.append(f"near-pure color {hi:.0%} > {im['highSaturationRatioMax']:.0%}")
        forbidden_max, red_warn = im["forbiddenShareMax"], None
        screen_min, limited_warn = im["forbiddenScreenMin"], rules["screen"]["limitedShareWarn"]
        hs = h[(v >= im["highSaturationValueMin"]) & (s >= rules["screen"]["litSaturationMin"])]
    # Hue shares are measured among colored pixels (so small neon areas still show up),
    # but a forbidden hue only fails when it also covers enough of the whole picture.
    shares = hue_shares(rules, hs)
    colored_fraction = len(hs) / max(len(v), 1)
    info.append("hues (of colored pixels) " + " ".join(f"{n}:{p:.0%}" for n, (p, _) in shares.items() if p >= 0.01))
    for name, (p, rule) in shares.items():
        screen_share = p * colored_fraction
        if rule == "forbidden" and p > forbidden_max and screen_share >= screen_min:
            fails.append(f"forbidden hue {name}: {p:.1%} of colored pixels (max {forbidden_max:.1%}), {screen_share:.2%} of picture (min {screen_min:.2%})")
        if rule == "reserved" and red_warn is not None and p > red_warn:
            warns.append(f"red {p:.0%}: red is for Kira and enemies only; check it is not background/HUD")
        if rule == "limited" and p > limited_warn:
            warns.append(f"{name} {p:.0%}: limited hue")
    return fails, warns, info


def collect(paths):
    for p in map(Path, paths):
        if p.is_dir():
            yield from sorted(p.rglob("*.png"))
        else:
            yield p


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--mode", choices=["scene", "image"], required=True)
    ap.add_argument("paths", nargs="+")
    args = ap.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    rules = load_rules()
    failed = 0
    skip = tuple(rules["image"].get("skipSuffixes", [])) if args.mode == "image" else ()
    files = [f for f in collect(args.paths) if not (skip and f.stem.endswith(skip))]
    if not files:
        print("FAIL  no png files found")
        sys.exit(1)
    for path in files:
        fails, warns, info = check(path, args.mode, rules)
        print(f"{'FAIL' if fails else 'PASS'}  {path.parent.name}/{path.name}")
        for line in info:
            print(f"      {line}")
        for line in fails:
            print(f"      FAIL {line}")
        for line in warns:
            print(f"      WARN {line}")
        failed += bool(fails)
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
