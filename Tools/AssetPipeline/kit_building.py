"""Alley building kit — every detailed module is built from separate PARTS (one FBX per part) and assembled in Unity.
docs/ExploreTutorialStreet Step 2.

  blender -b --factory-startup --python Tools/AssetPipeline/kit_building.py -- [--out "Assets/06. Models/Props/AlleyKit"]

Frame (Blender, metres): X along the wall, Y outward from the wall, Z up. The wall face is the plane y = 0,
the ground is z = 0. Exported parts are rotated 180 deg about Z so Unity reads them as (x, up, outward).

Z-fighting rule (user decision): no two faces may lie on the same plane facing the same way while overlapping.
Touching parts either interpenetrate (>= 3 mm) or keep a gap (>= 3 mm); wall-mounted parts stay >= 5 mm off the wall;
plates on the ground sit 5 mm above it. Every assembled module is checked against that (plus the wall / ground planes)
and the build FAILS on a violation.

Out: <out>/Parts/<part>.fbx + <out>/kit.json (modules -> parts, Unity-space positions, palette material ids).
"""
import argparse
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
WALL_GAP = 0.005


# ---------- geometry ----------

def box(bm, x0, x1, y0, y1, z0, z1):
    vs = [bm.verts.new(v) for v in [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                                     (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]]
    for f in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        bm.faces.new([vs[i] for i in f])


def cyl(bm, p0, p1, r, seg=10):
    """Cylinder from p0 to p1 (capped)."""
    p0, p1 = Vector(p0), Vector(p1)
    axis = p1 - p0
    rot = axis.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
    m = Matrix.Translation((p0 + p1) / 2) @ rot
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=axis.length, matrix=m)


def plane_y(bm, x0, x1, y, z0, z1):
    """One-sided quad facing +Y (outward)."""
    vs = [bm.verts.new(v) for v in [(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)]]
    bm.faces.new(list(reversed(vs)))


PARTS = {}


def part(name, material):
    def deco(fn):
        PARTS[name] = (fn, material)
        return fn
    return deco


# window 0.9 x 0.9 opening, frame depth 0.06 (y 0..0.06 in part space, module puts it 5 mm off the wall)
W, H, FB, FD = 0.9, 0.9, 0.06, 0.06


@part("WinFrame", "steelNavy")
def _(bm):
    box(bm, -W / 2, W / 2, 0, FD, 0, FB)                 # bottom
    box(bm, -W / 2, W / 2, 0, FD, H - FB, H)             # top
    box(bm, -W / 2, -W / 2 + FB, 0, FD, FB - 0.004, H - FB + 0.004)  # sides interpenetrate top/bottom 4 mm
    box(bm, W / 2 - FB, W / 2, 0, FD, FB - 0.004, H - FB + 0.004)


@part("WinGlassLit", "sodium")
def _(bm):
    plane_y(bm, -W / 2 + FB - 0.004, W / 2 - FB + 0.004, 0.02, FB - 0.004, H - FB + 0.004)


@part("WinGlassCool", "fluorescent")
def _(bm):
    plane_y(bm, -W / 2 + FB - 0.004, W / 2 - FB + 0.004, 0.02, FB - 0.004, H - FB + 0.004)


@part("WinGlassDark", "ink")
def _(bm):
    plane_y(bm, -W / 2 + FB - 0.004, W / 2 - FB + 0.004, 0.02, FB - 0.004, H - FB + 0.004)


@part("WinMullion", "darkGrey")
def _(bm):
    box(bm, -0.015, 0.015, 0.03, 0.05, FB - 0.004, H - FB + 0.004)     # vertical, 1 cm in front of glass
    box(bm, -W / 2 + FB - 0.004, W / 2 - FB + 0.004, 0.03, 0.05, H / 2 - 0.015, H / 2 + 0.015)


@part("WinBlind", "paper")
def _(bm):
    n = 9
    z0, z1 = FB + 0.01, H - FB - 0.01
    for i in range(n):
        z = z0 + (z1 - z0) * (i + 0.5) / n
        box(bm, -W / 2 + FB + 0.01, W / 2 - FB - 0.01, 0.006, 0.012, z - 0.02, z + 0.02)   # behind the glass (y 0.02)


@part("WinSill", "concrete")
def _(bm):
    box(bm, -W / 2 - 0.06, W / 2 + 0.06, -0.01, 0.12, -0.05, 0.004)   # into the wall 1 cm, 4 mm into the frame


@part("WinGrille", "darkGrey")
def _(bm):
    y0, y1 = 0.09, 0.11
    for i in range(7):
        x = -W / 2 + 0.05 + (W - 0.1) * i / 6
        cyl(bm, (x, (y0 + y1) / 2, -0.02), (x, (y0 + y1) / 2, H + 0.02), 0.008, 6)
    for z in (0.05, H - 0.05):
        box(bm, -W / 2 - 0.02, W / 2 + 0.02, y0 - 0.004, y1 + 0.004, z - 0.012, z + 0.012)
    for x in (-W / 2 - 0.01, W / 2 + 0.01):
        box(bm, x - 0.012, x + 0.012, -0.01, y0 + 0.004, H / 2 - 0.012, H / 2 + 0.012)   # brackets into the wall


# back door 1.0 x 2.1
DW, DH = 1.0, 2.1


@part("DoorFrame", "darkGrey")
def _(bm):
    t, d = 0.08, 0.08
    box(bm, -DW / 2, -DW / 2 + t, 0, d, 0, DH)
    box(bm, DW / 2 - t, DW / 2, 0, d, 0, DH)
    box(bm, -DW / 2 + t - 0.004, DW / 2 - t + 0.004, 0, d, DH - t, DH)


@part("DoorSlab", "steelNavy")
def _(bm):
    box(bm, -DW / 2 + 0.084, DW / 2 - 0.084, 0.012, 0.05, 0.006, DH - 0.084)   # recessed 3 cm, 4 mm clear of the frame, 6 mm above ground


@part("DoorHandle", "concrete")
def _(bm):
    box(bm, 0.28, 0.31, 0.045, 0.085, 0.98, 1.10)
    box(bm, 0.2, 0.31, 0.075, 0.095, 1.02, 1.05)


@part("DoorCanopy", "concrete")
def _(bm):
    box(bm, -0.65, 0.65, -0.02, 0.55, DH + 0.12, DH + 0.17)


# balcony
@part("BalconySlab", "concrete")
def _(bm):
    box(bm, -0.8, 0.8, -0.02, 0.7, 0, 0.1)


@part("BalconyRail", "darkGrey")
def _(bm):
    top = 0.1 + 0.95
    for x in [-0.78 + 0.26 * i for i in range(7)]:
        cyl(bm, (x, 0.66, 0.096), (x, 0.66, top + 0.01), 0.015, 6)
    for x in (-0.78, 0.78):
        cyl(bm, (x, 0.0, 0.096), (x, 0.0, top + 0.01), 0.015, 6)          # wall-side posts touch the slab, not the wall
    box(bm, -0.8, 0.8, 0.64, 0.68, top - 0.02, top + 0.02)
    for x in (-0.8, 0.76):
        box(bm, x, x + 0.04, -0.02, 0.68, top - 0.02, top + 0.02)


# exterior stair, one flight rising +X from z 0 to z 3 (attach to a balcony / landing)
@part("StairStringer", "steelNavy")
def _(bm):
    for y in (0.04, 0.56):   # 0.6 m wide service stair — the foot stays out of the walk area
        n = 12
        for i in range(n):
            x0, x1 = -1.5 + 3.0 * i / n, -1.5 + 3.0 * (i + 1) / n + 0.004
            z = 3.0 * (i + 0.5) / n
            box(bm, x0, x1, y - 0.02, y + 0.02, z - 0.16, z + 0.04)


@part("StairTread", "darkGrey")
def _(bm):
    n = 12
    for i in range(n):
        x = -1.5 + 3.0 * (i + 0.5) / n
        z = 3.0 * (i + 0.5) / n + 0.04
        box(bm, x - 0.11, x + 0.11, 0.056, 0.544, z - 0.035, z - 0.005)   # between the stringers (gap 4 mm), top 5 mm under theirs


@part("StairRail", "darkGrey")
def _(bm):
    for i in range(0, 13, 3):
        x = -1.5 + 3.0 * i / 12
        z = 3.0 * i / 12
        cyl(bm, (x, 0.6, z), (x, 0.6, z + 0.95), 0.014, 6)
    cyl(bm, (-1.5, 0.6, 0.95), (1.5, 0.6, 3.95), 0.02, 6)


# roof
@part("TankBody", "concrete")
def _(bm):
    cyl(bm, (0, 0, 0.6), (0, 0, 1.8), 0.6, 16)


@part("TankLegs", "steelNavy")
def _(bm):
    for x in (-0.4, 0.4):
        for y in (-0.4, 0.4):
            box(bm, x - 0.03, x + 0.03, y - 0.03, y + 0.03, 0, 0.62)   # 2 cm into the tank


@part("RoofRail", "darkGrey")
def _(bm):
    for x in [-2.4 + 0.6 * i for i in range(9)]:
        cyl(bm, (x, 0, -0.02), (x, 0, 0.9), 0.015, 6)
    box(bm, -2.45, 2.45, -0.02, 0.02, 0.88, 0.92)


# wall equipment
@part("GasMeter", "fadedYellow")
def _(bm):
    box(bm, -0.15, 0.15, 0.0, 0.14, 1.1, 1.5)


@part("GasPipe", "concrete")
def _(bm):
    cyl(bm, (0.05, 0.07, 1.104), (0.05, 0.07, 0.6), 0.02, 8)
    cyl(bm, (0.05, -0.01, 0.62), (0.05, 0.09, 0.62), 0.02, 8)


@part("SignBox", "darkGrey")
def _(bm):
    box(bm, -0.12, 0.12, 0.08, 0.68, 0, 1.8)
    box(bm, -0.03, 0.03, -0.01, 0.084, 0.2, 0.3)
    box(bm, -0.03, 0.03, -0.01, 0.084, 1.5, 1.6)


def _sign_faces(bm):
    plane_x = lambda x, sgn: [bm.verts.new(v) for v in [(x, 0.12, 0.08), (x, 0.64, 0.08), (x, 0.64, 1.72), (x, 0.12, 1.72)]]
    for x, sgn in ((0.125, 1), (-0.125, -1)):
        vs = plane_x(x, sgn)
        bm.faces.new(vs if sgn > 0 else list(reversed(vs)))


@part("SignFaceCyan", "neonCyan")
def _(bm):
    _sign_faces(bm)


@part("SignFaceMagenta", "magenta")
def _(bm):
    _sign_faces(bm)


@part("CableSpan", "ink")
def _(bm):
    """Overhead cable bundle across the alley: X from wall to wall (ends 3 cm inside both walls), sag 35 cm."""
    n = 12
    for k, (dy, dz) in enumerate(((0, 0), (0.06, -0.05), (-0.05, 0.04))):
        pts = []
        for i in range(n + 1):
            t = i / n
            x = -2.03 + 4.06 * t
            z = dz - 0.35 * 4 * t * (1 - t)
            pts.append((x, dy, z))
        for a, b in zip(pts, pts[1:]):
            cyl(bm, a, b, 0.012 - k * 0.002, 5)


@part("DrainCover", "darkGrey")
def _(bm):
    box(bm, -0.25, 0.25, 0.0, 0.5, 0.005, 0.02)   # 5 mm above the ground


# ---------- modules (Blender frame) ----------
MODULES = {
    "Mod_WindowLit":   [("WinFrame", (0, WALL_GAP, 0)), ("WinGlassLit", (0, WALL_GAP, 0)), ("WinMullion", (0, WALL_GAP, 0)), ("WinSill", (0, WALL_GAP, 0))],
    "Mod_WindowCool":  [("WinFrame", (0, WALL_GAP, 0)), ("WinGlassCool", (0, WALL_GAP, 0)), ("WinBlind", (0, WALL_GAP, 0)), ("WinSill", (0, WALL_GAP, 0))],
    "Mod_WindowDark":  [("WinFrame", (0, WALL_GAP, 0)), ("WinGlassDark", (0, WALL_GAP, 0)), ("WinMullion", (0, WALL_GAP, 0)), ("WinSill", (0, WALL_GAP, 0))],
    "Mod_WindowGrille": [("WinFrame", (0, WALL_GAP, 0)), ("WinGlassDark", (0, WALL_GAP, 0)), ("WinSill", (0, WALL_GAP, 0)), ("WinGrille", (0, WALL_GAP, 0))],
    "Mod_BackDoor":    [("DoorFrame", (0, WALL_GAP, 0)), ("DoorSlab", (0, WALL_GAP, 0)), ("DoorHandle", (0, WALL_GAP, 0)), ("DoorCanopy", (0, WALL_GAP, 0))],
    "Mod_Balcony":     [("BalconySlab", (0, 0, 0)), ("BalconyRail", (0, 0, 0))],
    "Mod_Stair":       [("StairStringer", (0, WALL_GAP + 0.01, 0)), ("StairTread", (0, WALL_GAP + 0.01, 0)), ("StairRail", (0, WALL_GAP + 0.01, 0))],
    "Mod_WaterTank":   [("TankBody", (0, 0, 0)), ("TankLegs", (0, 0, 0))],
    "Mod_RoofRail":    [("RoofRail", (0, -0.3, 0))],   # on the roof, 30 cm in from the alley edge
    "Mod_Cable":       [("CableSpan", (0, 0, 0))],
    "Mod_GasMeter":    [("GasMeter", (0, WALL_GAP, 0)), ("GasPipe", (0, WALL_GAP, 0))],
    "Mod_SignCyan":    [("SignBox", (0, 0, 0)), ("SignFaceCyan", (0, 0, 0))],
    "Mod_SignMagenta": [("SignBox", (0, 0, 0)), ("SignFaceMagenta", (0, 0, 0))],
    "Mod_DrainCover":  [("DrainCover", (0, 0, 0))],
}
WALL_MOUNTED = {m for m in MODULES if m not in ("Mod_WaterTank", "Mod_RoofRail", "Mod_DrainCover", "Mod_Cable")}


def build_part(name):
    fn, _ = PARTS[name]
    bm = bmesh.new()
    fn(bm)
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if len(f.verts) > 0 and not _is_single_plane(bm)])
    return bm


def _is_single_plane(bm):
    return len(bm.faces) <= 2 and all(abs(f.normal.y) > 0.99 or abs(f.normal.x) > 0.99 for f in bm.faces)


# ---------- z-fighting check ----------

def faces_world(bm, offset):
    out = []
    for f in bm.faces:
        n = f.normal.normalized()
        pts = [v.co + Vector(offset) for v in f.verts]
        out.append((n, n.dot(pts[0]), pts))
    return out


def overlap_2d(pa, pb, n):
    axes = [i for i in range(3) if abs(n[i]) < 0.9]
    a0 = [min(p[i] for p in pa) for i in axes]; a1 = [max(p[i] for p in pa) for i in axes]
    b0 = [min(p[i] for p in pb) for i in axes]; b1 = [max(p[i] for p in pb) for i in axes]
    return all(min(a1[k], b1[k]) - max(a0[k], b0[k]) > 1e-4 for k in range(len(axes)))


def check_module(mod, parts):
    faces = []
    for idx, (pname, off) in enumerate(parts):
        bm = build_part(pname)
        bm.normal_update()
        faces += [(idx, pname, *f) for f in faces_world(bm, off)]
        bm.free()
    problems = []
    # the wall (y = 0, facing +Y) and the ground (z = 0, facing +Z) are surfaces too
    for (i, pn, n, d, pts) in faces:
        if mod in WALL_MOUNTED and n.y > 0.999 and abs(d) < 0.003:
            problems.append(f"{pn}: face on the wall plane")
        if n.z > 0.999 and abs(d) < 0.003:
            problems.append(f"{pn}: face on the ground plane")
    for a in range(len(faces)):
        ia, pa_name, na, da, pa = faces[a]
        for b in range(a + 1, len(faces)):
            ib, pb_name, nb, db, pb = faces[b]
            if ia == ib or na.dot(nb) < 0.999 or abs(da - db) > 0.003:
                continue
            if overlap_2d(pa, pb, na):
                problems.append(f"{pa_name} / {pb_name}: coplanar faces at {da:.3f}")
    return sorted(set(problems))


# ---------- export ----------

def export_part(name, out_dir):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bm = build_part(name)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    mesh.transform(Matrix.Rotation(math.pi, 4, "Z"))   # Unity then reads (x, up, outward)
    for p in mesh.polygons:
        p.use_smooth = False
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(out_dir / f"{name}.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             axis_forward="-Y", axis_up="Z", mesh_smooth_type="FACE")
    return sum(len(p.vertices) - 2 for p in mesh.polygons)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / "Assets" / "06. Models" / "Props" / "AlleyKit"))
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    out = Path(a.out)
    (out / "Parts").mkdir(parents=True, exist_ok=True)

    failures = {m: check_module(m, p) for m, p in MODULES.items()}
    failures = {m: p for m, p in failures.items() if p}
    if failures:
        for m, p in failures.items():
            print("ZFIGHT", m, p)
        raise SystemExit("z-fighting check failed - nothing exported")

    tris = {name: export_part(name, out / "Parts") for name in PARTS}
    kit = {
        "note": "Generated by Tools/AssetPipeline/kit_building.py. Unity space: x along the wall, y up, z outward. Assembled by the Unity menu Tools/Explore Tutorial/Assemble Alley Kit.",
        "wallGap": WALL_GAP,
        "parts": {n: {"material": PARTS[n][1], "triangles": tris[n]} for n in PARTS},
        "modules": {m: [{"part": p, "position": [o[0], o[2], o[1]]} for p, o in parts] for m, parts in MODULES.items()},
        "wallMounted": sorted(WALL_MOUNTED),
    }
    (out / "kit.json").write_text(json.dumps(kit, indent=2), encoding="utf-8")
    print("REPORT", json.dumps({"parts": len(PARTS), "modules": len(MODULES), "zfight": "pass",
                                "moduleTriangles": {m: sum(tris[p] for p, _ in parts) for m, parts in MODULES.items()}}))


main()
