"""Step 1 route "simple shape -> Blender directly": a bevelled box in one palette colour (blocks, curbs, crates).

  blender -b --factory-startup --python Tools/AssetPipeline/simple_box.py -- --name Prop_WheelStop --size 1.6 0.16 0.12 --bevel 0.025 --color concrete

Out: <out>/<name>/<name>.fbx + <name>_Base.png (same layout as bake.py, so Unity setup is identical; no normal map - nothing to bake)
"""
import argparse
import json
import sys
from pathlib import Path

import bpy

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets" / "04. Datas" / "ArtDirection" / "ArtDirection.json"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--name", required=True)
    ap.add_argument("--size", type=float, nargs=3, required=True, help="x y z in metres (x = length)")
    ap.add_argument("--bevel", type=float, default=0.02)
    ap.add_argument("--color", default="concrete", help="ArtDirection palette id (surface roles)")
    ap.add_argument("--out", default=str(ROOT / "Assets" / "06. Models" / "Props" / "Pipeline"))
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])

    art = json.loads(ART.read_text(encoding="utf-8"))
    entry = next(p for p in art["palette"] if p["id"] == a.color)
    if entry["role"] not in ("base", "mid"):
        raise SystemExit(f"{a.color} is not a surface colour (role {entry['role']})")
    out_dir = Path(a.out) / a.name
    out_dir.mkdir(parents=True, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, a.size[2] / 2))
    obj = bpy.context.active_object
    obj.name = a.name
    obj.scale = a.size
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=True)  # origin = world 0 = bottom centre
    mod = obj.modifiers.new("Bevel", "BEVEL")
    mod.width, mod.segments = a.bevel, 2
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth_by_angle()
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project()
    bpy.ops.object.mode_set(mode="OBJECT")

    img = bpy.data.images.new(a.name + "_Base", 16, 16)
    rgb = [int(entry["hex"][i:i + 2], 16) / 255.0 for i in (1, 3, 5)]
    img.pixels[:] = (rgb + [1.0]) * 256
    img.filepath_raw = str(out_dir / f"{a.name}_Base.png")
    img.file_format = "PNG"
    img.save()

    bpy.ops.export_scene.fbx(filepath=str(out_dir / f"{a.name}.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=False,
                             mesh_smooth_type="FACE", path_mode="STRIP")
    print("REPORT", json.dumps({"prop": a.name, "triangles": sum(len(p.vertices) - 2 for p in obj.data.polygons), "color": a.color}))


main()
