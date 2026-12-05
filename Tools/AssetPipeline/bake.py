"""Steps 4-5 — Blender (headless) cleanup + palette colour + normal bake for one prop.

  blender -b --factory-startup --python Tools/AssetPipeline/bake.py -- --prop Prop_X [--work C:/AI/AssetPipelineWork] [--out "Assets/06. Models/Props/Pipeline"]

In:  <work>/<prop>/shape_high.glb (TripoSG) + concept.png (RGBA)
Out: <out>/<prop>/<prop>.fbx + <prop>_Base.png (palette colours only) + <prop>_Normal.png (from the high-poly)

Colour: the concept image is a 3/4 view, so the view is found first by matching the mesh silhouette
to the image alpha (yaw x elevation grid search). Each low-poly face visible from that view samples
the image; hidden faces copy the nearest visible face. Colours are clustered and every cluster snaps
to the nearest surface colour of the ArtDirection palette (roles base/mid) - big flat colour blocks.
"""
import argparse
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets" / "04. Datas" / "ArtDirection" / "ArtDirection.json"
PROPS = Path(__file__).with_name("props.json")
SURFACE_ROLES = ("base", "mid")
GRID = 96


def args_after_dashes():
    ap = argparse.ArgumentParser()
    ap.add_argument("--prop", required=True)
    ap.add_argument("--work", default="C:/AI/AssetPipelineWork")
    ap.add_argument("--out", default=str(ROOT / "Assets" / "06. Models" / "Props" / "Pipeline"))
    ap.add_argument("--clusters", type=int, default=3)
    return ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])


def hex_to_linear(h):
    c = [int(h[i:i + 2], 16) / 255.0 for i in (1, 3, 5)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def srgb_to_lab(rgb):
    """sRGB 0..1 -> CIE Lab (D65). Colour distances are taken here, not in RGB (wood must not snap to grey)."""
    lin = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    xyz = lin @ np.array([[0.4124, 0.2126, 0.0193], [0.3576, 0.7152, 0.1192], [0.1805, 0.0722, 0.9505]])
    xyz /= np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[:, 1] - 16, 500 * (f[:, 0] - f[:, 1]), 200 * (f[:, 1] - f[:, 2])], 1)


# ---------- scene ----------

def import_high(path):
    bpy.ops.import_scene.gltf(filepath=str(path))
    obj = next(o for o in bpy.context.selected_objects if o.type == "MESH")
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # keep only the largest connected piece - floaters and stray background chunks go
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    seen, parts = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, part = [f], []
        seen.add(f.index)
        while stack:
            cur = stack.pop()
            part.append(cur)
            for e in cur.edges:
                for nb in e.link_faces:
                    if nb.index not in seen:
                        seen.add(nb.index)
                        stack.append(nb)
        parts.append(part)
    keep = {f.index for f in max(parts, key=len)}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def normalize(obj, longest):
    co = np.array([v.co[:] for v in obj.data.vertices])
    size = co.max(0) - co.min(0)
    s = longest / size.max()
    center = (co.max(0) + co.min(0)) / 2
    offset = Vector((-center[0] * s, -center[1] * s, -co.min(0)[2] * s))  # pivot = bottom centre
    for v in obj.data.vertices:
        v.co = Vector(v.co) * s + offset
    obj.data.update()


def make_low(high, triangles):
    low = high.copy()
    low.data = high.data.copy()
    low.name = high.name + "_low"
    bpy.context.collection.objects.link(low)
    ratio = min(1.0, triangles / max(len(high.data.polygons), 1))
    mod = low.modifiers.new("Decimate", "DECIMATE")
    mod.ratio = ratio
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")
    return low


# ---------- view search ----------

def view_basis(yaw_deg, elev_deg):
    """Camera looks along d at the object; right/up span the image. yaw 0 = looking along +Y (object front = -Y)."""
    y, e = math.radians(yaw_deg), math.radians(elev_deg)
    d = np.array([math.sin(y) * math.cos(e), math.cos(y) * math.cos(e), -math.sin(e)])
    right = np.cross(d, [0, 0, 1.0]); right /= np.linalg.norm(right)
    up = np.cross(right, d)
    return d, right, up


def mask_from_points(px, py):
    """Occupancy grid of projected points, normalised to their bounding square."""
    x0, x1, y0, y1 = px.min(), px.max(), py.min(), py.max()
    side = max(x1 - x0, y1 - y0) or 1.0
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    gx = np.clip(((px - cx) / side + 0.5) * (GRID - 1), 0, GRID - 1).astype(int)
    gy = np.clip((0.5 - (py - cy) / side) * (GRID - 1), 0, GRID - 1).astype(int)
    m = np.zeros((GRID, GRID), bool)
    m[gy, gx] = True
    return m, (cx, cy, side)


def dilate(m, n=1):
    for _ in range(n):
        m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m


def image_mask(alpha):
    ys, xs = np.nonzero(alpha > 0.5)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    side = max(x1 - x0, y1 - y0)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    gx = ((xs - cx) / side + 0.5) * (GRID - 1)
    gy = ((ys - cy) / side + 0.5) * (GRID - 1)
    m = np.zeros((GRID, GRID), bool)
    m[np.clip(gy.astype(int), 0, GRID - 1), np.clip(gx.astype(int), 0, GRID - 1)] = True
    return m, (cx, cy, side)


def find_view(points, img_mask):
    best = (-1, 0, 0)
    for elev in range(0, 46, 5):
        for yaw in range(-180, 180, 6):
            d, right, up = view_basis(yaw, elev)
            m, _ = mask_from_points(points @ right, points @ up)
            m = dilate(m, 1)
            iou = (m & img_mask).sum() / max((m | img_mask).sum(), 1)
            if iou > best[0]:
                best = (iou, yaw, elev)
    return best


# ---------- colour ----------

def face_colours(low, high_pts, rgba, view):
    iou, yaw, elev = view
    d, right, up = view_basis(yaw, elev)
    _, (mcx, mcy, mside) = mask_from_points(high_pts @ right, high_pts @ up)
    _, (icx, icy, iside) = image_mask(rgba[..., 3])
    h, w = rgba.shape[:2]

    bm = bmesh.new()
    bm.from_mesh(low.data)
    bm.faces.ensure_lookup_table()
    bvh = BVHTree.FromBMesh(bm)
    to_cam = Vector((-d).tolist())
    n_faces = len(bm.faces)
    cols = np.zeros((n_faces, 3))
    seen = np.zeros(n_faces, bool)
    for f in bm.faces:
        c = f.calc_center_median()
        if f.normal.dot(to_cam) < 0.05:
            continue
        hit = bvh.ray_cast(c + f.normal * 1e-4 + to_cam * 1e-4, to_cam)
        if hit[0] is not None:
            continue
        p = np.array(c[:])
        u = ((p @ right) - mcx) / mside
        v = ((p @ up) - mcy) / mside
        x = int(round(icx + u * iside))
        y = int(round(icy - v * iside))
        if not (1 <= x < w - 1 and 1 <= y < h - 1):
            continue
        patch = rgba[y - 1:y + 2, x - 1:x + 2]
        ok = patch[..., 3] > 0.5
        if ok.sum() == 0:
            continue
        cols[f.index] = patch[..., :3][ok].mean(0)
        seen[f.index] = True

    centers = [f.calc_center_median() for f in bm.faces]
    kd = KDTree(int(seen.sum()))
    for i in np.nonzero(seen)[0]:
        kd.insert(centers[i], int(i))
    kd.balance()
    for i in np.nonzero(~seen)[0]:
        cols[i] = cols[kd.find(centers[i])[1]]
    areas = np.array([f.calc_area() for f in bm.faces])
    adjacency = [[e.link_faces[k].index for e in f.edges for k in range(len(e.link_faces)) if e.link_faces[k].index != f.index] for f in bm.faces]
    bm.free()
    return cols, areas, adjacency, seen.mean()


def kmeans(x, weights, k, iters=25, seed=0):
    rng = np.random.default_rng(seed)
    c = x[rng.choice(len(x), size=min(k, len(x)), replace=False, p=weights / weights.sum())]
    for _ in range(iters):
        lab = np.argmin(((x[:, None] - c[None]) ** 2).sum(-1), 1)
        for j in range(len(c)):
            m = lab == j
            if m.any():
                c[j] = (x[m] * weights[m, None]).sum(0) / weights[m].sum()
    return lab, c


def snap_to_palette(face_rgb, areas, adjacency, palette_srgb, k):
    # lightness counts less than hue/chroma: the concept's shading must not split one material into ink + paper
    weight = np.array([0.35, 1.0, 1.0])
    face_lab, pal_lab = srgb_to_lab(face_rgb) * weight, srgb_to_lab(palette_srgb) * weight
    lab, centers = kmeans(face_lab, areas, k)
    snap = np.argmin(((centers[:, None] - pal_lab[None]) ** 2).sum(-1), 1)
    idx = snap[lab]
    for _ in range(8):  # majority filter over neighbours - removes speckles and highlight patches
        new = idx.copy()
        for f, nb in enumerate(adjacency):
            if nb:
                vals, counts = np.unique(idx[nb], return_counts=True)
                if counts.max() > len(nb) / 2:
                    new[f] = vals[counts.argmax()]
        idx = new
    return merge_small_regions(idx, areas, adjacency)


def merge_small_regions(idx, areas, adjacency, min_share=0.03):
    """Connected same-colour regions smaller than min_share of the surface take their neighbours' colour."""
    total = areas.sum()
    for _ in range(4):
        region = -np.ones(len(idx), int)
        regions = []
        for start in range(len(idx)):
            if region[start] >= 0:
                continue
            stack, members = [start], []
            region[start] = len(regions)
            while stack:
                f = stack.pop()
                members.append(f)
                for nb in adjacency[f]:
                    if region[nb] < 0 and idx[nb] == idx[start]:
                        region[nb] = len(regions)
                        stack.append(nb)
            regions.append(members)
        changed = False
        for members in sorted(regions, key=lambda m: areas[m].sum()):
            if areas[members].sum() >= min_share * total:
                continue
            border = [idx[nb] for f in members for nb in adjacency[f] if idx[nb] != idx[members[0]]]
            if border:
                vals, counts = np.unique(border, return_counts=True)
                idx[members] = vals[counts.argmax()]
                changed = True
        if not changed:
            break
    return idx


# ---------- bake ----------

def new_image(name, size, non_color, fill):
    # unused texture space gets a sensible fill (dominant colour / flat normal) so mip seams never bleed black
    img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
    if non_color:
        img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(np.tile(np.array([*fill, 1.0], np.float32), size * size))
    return img


def bake(high, low, face_idx, areas, palette_lin, palette_srgb, size, out_dir, name, cage):
    mesh = low.data
    attr = mesh.color_attributes.new("PaletteColor", "FLOAT_COLOR", "CORNER")
    for poly in mesh.polygons:
        col = palette_lin[face_idx[poly.index]]
        for li in poly.loop_indices:
            attr.data[li].color = (*col, 1.0)

    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    attr_node = nt.nodes.new("ShaderNodeVertexColor")
    attr_node.layer_name = "PaletteColor"
    nt.links.new(attr_node.outputs["Color"], bsdf.inputs["Base Color"])
    tex = nt.nodes.new("ShaderNodeTexImage")
    nt.nodes.active = tex
    low.data.materials.clear()
    low.data.materials.append(mat)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 4
    scene.render.bake.margin = 8
    scene.view_settings.view_transform = "Standard"  # palette values must survive the bake unchanged

    counts = np.bincount(face_idx, weights=areas, minlength=len(palette_lin))  # by surface area
    used = [i for i in range(len(palette_lin)) if counts[i] > 0]
    used_srgb = np.array([palette_srgb[i] for i in used], np.float32)
    base = new_image(name + "_Base", size, False, palette_srgb[int(counts.argmax())])
    tex.image = base
    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_selected_to_active=False)
    # snap every pixel to the exact palette colours in use - the bake drifts a few levels and blends island edges
    px = np.empty(size * size * 4, np.float32)
    base.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    nearest = np.argmin(((px[:, None, :3] - used_srgb[None]) ** 2).sum(-1), 1)
    px[:, :3] = used_srgb[nearest]
    base.pixels.foreach_set(px.ravel())
    base.filepath_raw = str(out_dir / f"{name}_Base.png"); base.file_format = "PNG"; base.save()

    normal = new_image(name + "_Normal", size, True, (0.5, 0.5, 1.0))
    tex.image = normal
    high.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type="NORMAL", use_selected_to_active=True, cage_extrusion=cage, max_ray_distance=cage * 2, normal_space="TANGENT")
    normal.filepath_raw = str(out_dir / f"{name}_Normal.png"); normal.file_format = "PNG"; normal.save()

    # final material for export: the two baked maps
    nt.nodes.remove(attr_node)
    base_node = nt.nodes.new("ShaderNodeTexImage"); base_node.image = base
    nt.links.new(base_node.outputs["Color"], bsdf.inputs["Base Color"])
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    tex.image = normal
    nt.links.new(tex.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 1.0
    mesh.color_attributes.remove(mesh.color_attributes["PaletteColor"])


def main():
    a = args_after_dashes()
    art = json.loads(ART.read_text(encoding="utf-8"))
    cfg = json.loads(PROPS.read_text(encoding="utf-8"))
    prop = next(p for p in cfg["props"] if p["name"] == a.prop)
    budget = cfg["budgets"][prop["tier"]]
    work = Path(a.work) / a.prop
    out_dir = Path(a.out) / a.prop
    out_dir.mkdir(parents=True, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    high = import_high(work / "shape_high.glb")
    normalize(high, prop["longest"])
    low = make_low(high, budget["triangles"])

    img = bpy.data.images.load(str(work / "concept.png"))
    w, h = img.size
    rgba = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]  # Blender stores bottom row first
    high_pts = np.array([v.co[:] for v in high.data.vertices])
    if len(high_pts) > 60000:
        high_pts = high_pts[np.random.default_rng(0).choice(len(high_pts), 60000, replace=False)]
    img_mask, _ = image_mask(rgba[..., 3])
    view = find_view(high_pts, img_mask)

    face_rgb, areas, adjacency, seen = face_colours(low, high_pts, rgba, view)
    surface = [p for p in art["palette"] if p["role"] in SURFACE_ROLES]
    palette_srgb = np.array([[int(p["hex"][i:i + 2], 16) / 255.0 for i in (1, 3, 5)] for p in surface])
    face_idx = snap_to_palette(face_rgb, areas, adjacency, palette_srgb, a.clusters)
    palette_lin = [hex_to_linear(p["hex"]) for p in surface]

    bake(high, low, face_idx, areas, palette_lin, [list(c) for c in palette_srgb], budget["texture"], out_dir, a.prop, cage=prop["longest"] * 0.02)

    bpy.ops.object.select_all(action="DESELECT")
    low.select_set(True)
    low.name = a.prop
    bpy.ops.export_scene.fbx(filepath=str(out_dir / f"{a.prop}.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=False,
                             mesh_smooth_type="FACE", path_mode="STRIP")
    used = {surface[i]["id"]: round(float(areas[face_idx == i].sum() / areas.sum()), 3) for i in np.unique(face_idx)}
    report = {"prop": a.prop, "triangles_high": len(high.data.polygons), "triangles_low": len(low.data.polygons),
              "view": {"iou": round(view[0], 3), "yaw": view[1], "elev": view[2]}, "visible_faces": round(float(seen), 3),
              "palette_area": used}
    (out_dir / f"{a.prop}_report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print("REPORT", json.dumps(report))


main()
