"""얼굴 셰이프 굽기(docs/FaceExpression) — VRM을 읽어 감정 5 + 입 모양 5의 정점 이동량과 이 정점 목록을 .bytes로 쓴다.

blender -b --factory-startup -P Tools/FaceShapes/face_shapes.py -- <kira|ogata|ono> <vrm> <out.bytes> [미리보기 폴더]

VRM은 읽기만 한다. Unity 쪽은 Character/Editor/FaceShapeBaker.cs가 받아 메시 사본에 붙인다.
좌표는 블렌더 기준(+Z 위, -Y 앞), 단위 m.
"""
import bpy, sys, math, os, shutil, struct, tempfile
from bisect import bisect_left
from collections import defaultdict
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

# xc 입 가운데 · hw 입 반폭 · seam 입술 선 z(가운데) · s 키라 대비 얼굴 크기 · deep 입술 틈 깊이 · mid 입안 위아래 경계 z
# upper · lower · tongue · gum_u · gum_l: 입안의 떨어진 덩어리를 정점 수로 가리킨다(윗니 · 아랫니 · 혀 · 위아래 잇몸). 윗니만 흰 머티리얼을 받는다.
CFG = {
    'kira':  dict(xc=.0011, hw=.0137, scan=(1.462, 1.474), s=1.0, deep=.0065, mid=1.4675, lift=.0030, drop=.0006,
                  upper=[508], lower=[505], tongue=[312]),
    'ogata': dict(xc=.0017, hw=.0275, scan=(1.674, 1.684), s=1.5, deep=.0080, mid=1.6825, lift=.0045, drop=.0012, dark=True,
                  upper=[350], lower=[318], tongue=[182]),
    'ono':   dict(xc=.0022, hw=.0345, scan=(1.462, 1.471), s=1.6, deep=.0060, mid=1.4665, lift=.0035, drop=0,
                  upper=[101, 46, 45, 44, 69, 168, 175], lower=[164, 117], tongue=[364], gum_u=[263], gum_l=[415], dark=True),
}

args = sys.argv[sys.argv.index('--') + 1:]
NAME, SRC, OUT = args[:3]
PREVIEW = args[3] if len(args) > 3 else None
C = CFG[NAME]; XC, HW, S = C['xc'], C['hw'], C['s']

bpy.ops.wm.read_factory_settings(use_empty=True)
tmp = os.path.join(tempfile.mkdtemp(), NAME + '.glb'); shutil.copy(SRC, tmp)
bpy.ops.import_scene.gltf(filepath=tmp)
scene = bpy.context.scene
obj = next(o for o in scene.objects if o.type == 'MESH' and o.name.startswith('Head'))
me = obj.data
assert (obj.matrix_world - Matrix.Identity(4)).to_translation().length < 1e-5
P = [v.co.copy() for v in me.vertices]
N = len(P)


def ss(a, b, x):
    t = max(0., min(1., (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ── 정점 묶기: 같은 자리 + 같은 쪽을 보는 정점만 같은 점(UV 이음). 반대를 보면 맞닿은 두 입술이다.
bucket, K = defaultdict(list), []
for v in me.vertices:
    b = tuple(round(q * 2e5) for q in v.co)
    for j, n in enumerate(bucket[b]):
        if n.dot(v.normal) > 0: break
    else:
        j = len(bucket[b]); bucket[b].append(v.normal.copy())
    K.append(b + (j,))
nsum, isum, parent = defaultdict(Vector), defaultdict(Vector), {k: k for k in K}


def find(a):
    while parent[a] != a:
        parent[a] = parent[parent[a]]; a = parent[a]
    return a


for f in me.polygons:
    for i in f.vertices:
        nsum[K[i]] += f.normal * f.area; isum[i] += f.normal * f.area
        parent[find(K[i])] = find(K[f.vertices[0]])
NZ = []                                              # 정점 자신의 면이 먼저 — 묶은 값은 두 입술이 꼬집힌 자리에서 서로 지워진다
for i, k in enumerate(K):
    z = isum[i].normalized().z
    NZ.append(z if abs(z) > .2 else nsum[k].normalized().z)
comp = defaultdict(list)
for i, k in enumerate(K): comp[find(k)].append(i)

YC0 = -.1300                                          # 이보다 앞은 얼굴 겉
role = {}
for ids in comp.values():
    c = sum((P[i] for i in ids), Vector()) / len(ids)
    if abs(c.x - XC) > HW or abs(c.z - C['mid']) > .03 or c.y < YC0: continue
    for r in ('upper', 'lower', 'tongue', 'gum_u', 'gum_l'):
        if len(ids) in C.get(r, ()):
            if r == 'upper' and c.z < C['mid']: r = 'lower'      # 같은 크기의 아랫니 조각
            for i in ids: role[i] = r
    print('PART', len(ids), 'z %.4f..%.4f' % (min(P[i].z for i in ids), max(P[i].z for i in ids)), role.get(ids[0]))

# ── 입술 선 z · 틈의 앞 y를 x마다 잰다.
bvh = BVHTree.FromPolygons(P, [f.vertices[:] for f in me.polygons])


def front_y(x, z):
    h = bvh.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0]
    return h.y if h else 9.


XS, SEAM, CREASE = [], [], []
for k in range(-20, 21):
    x = XC + HW * 1.02 * k / 20; best = (-9,)
    lo, hi = C['scan']
    for j in range(int((hi - lo) / 1e-4)):
        z = lo + j * 1e-4
        near = front_y(x, z)
        best = max(best, (min(near, .5) - front_y(x, z - .0025) / 2 - front_y(x, z + .0025) / 2, z, near))
    XS.append(x); SEAM.append(best[1]); CREASE.append(best[2])
med = lambda a: [sorted(a[max(0, i - 2):i + 3])[len(a[max(0, i - 2):i + 3]) // 2] for i in range(len(a))]
SEAM, CREASE = med(SEAM), med(CREASE)


def table(t, x):
    i = bisect_left(XS, x)
    if i <= 0: return t[0]
    if i >= len(XS): return t[-1]
    k = (x - XS[i - 1]) / (XS[i] - XS[i - 1])
    return t[i - 1] * (1 - k) + t[i] * k


SZ, YC = table(SEAM, XC), table(CREASE, XC)          # 가운데 입술 선
CZ = (SEAM[0] + SEAM[-1]) / 2                        # 입꼬리 높이
print('LIP seam %.4f corner %.4f crease %.4f' % (SZ, CZ, YC))

# ── 밖에서 보이는 정점 = 겉피부. 안 보이면 입술 틈 · 입안.
DIRS = [Vector(d).normalized() for d in ((0, -1, 0), (.6, -1, 0), (-.6, -1, 0), (0, -1, .8), (0, -1, -.8), (1, -.2, 0), (-1, -.2, 0), (0, -.2, -1))]


def near_mouth(p):
    return abs(p.x - XC) < HW * 1.5 + .008 and p.y < YC + .075 and abs(p.z - SZ) < .024 * S


outer = [True] * N
for i, p in enumerate(P):
    if near_mouth(p):
        outer[i] = any(bvh.ray_cast(p + d * 2e-4 + me.vertices[i].normal * 1e-4, d)[0] is None for d in DIRS)


def is_upper(i):
    p = P[i]; seam = table(SEAM, p.x)
    if outer[i] and abs(p.z - seam) > .0007: return p.z > seam
    if abs(NZ[i]) > .2: return NZ[i] < 0
    return p.z > (seam if outer[i] else C['mid'])


UP = [is_upper(i) if near_mouth(p) else p.z > SZ for i, p in enumerate(P)]


def jaw_weight(i, width=1.0):
    """1 = 아래턱과 같이 움직인다."""
    p = P[i]; r = role.get(i)
    if r: return {'upper': 0., 'gum_u': 0., 'lower': 1., 'gum_l': 1., 'tongue': .85}[r]
    if p.z > SZ + .015 * S: return 0.
    u = min(1., abs(p.x - XC) / (HW * .93 * width))
    prof = (1 - u * u) ** .9
    if not outer[i]: prof = max(prof, ss(C['deep'] * .6, C['deep'] * 1.4, p.y - table(CREASE, p.x)))
    w0 = 1 - ss(CZ - .014 * S, CZ + .012 * S, p.z)
    if not outer[i] or p.y < YC + .012: w = w0 * (1 - prof) if UP[i] else w0 + (1 - w0) * prof
    else: w = w0
    return w if not outer[i] else w * (1 - ss(YC + .016 * S, YC + .044 * S, p.y))


PIV = Vector((XC, YC + .084 * S, SZ + .020 * S))
W = [jaw_weight(i) for i in range(N)]


def lip_mask(i):
    """입 둘레 겉피부 + 입술 틈: 이 · 혀 · 깊은 입안은 0."""
    p = P[i]
    if i in role or not near_mouth(p): return 0.
    d = p.y - table(CREASE, p.x)
    return (1 - ss(C['deep'] * .5, C['deep'] * 1.3, d)) if not outer[i] else 1 - ss(.020 * S, .034 * S, p.y - YC)


LM = [lip_mask(i) for i in range(N)]


def mouth(jaw=0., lift=0., wide=0., pout=0., corner=0., corner_out=0., mid=0.):
    """jaw 턱 각도(도) · lift 윗입술 들기(m) · wide 입 너비 비율 · pout 내밀기(m) · corner 입꼬리 높이(m) · mid 입술 가운데 높이(m)"""
    rot = Matrix.Rotation(math.radians(jaw), 3, 'X'); out = []
    for i, p in enumerate(P):
        d = (rot @ (p - PIV) + PIV - p) * W[i] if jaw else Vector()
        if role.get(i) in ('upper', 'gum_u'): d.z -= C['drop'] * min(1, jaw / 5)
        if role.get(i) in ('lower', 'gum_l'): d.z -= .0022 * S * min(1, jaw / 3)      # 아랫니는 입술 뒤로 숨긴다(조각처럼 보인다)
        m = LM[i]
        if m > 0:
            x = p.x - XC; u = abs(x) / HW; dz = p.z - table(SEAM, p.x)
            if lift and UP[i]: d.z += lift * (1 - min(1, u) ** 2) * (1 - ss(.001 * S, .012 * S, dz)) * m
            ring = math.exp(-(dz / (.009 * S)) ** 2) * m
            if wide: d.x += wide * x * ring * (1 - ss(HW * .9, HW * 2.0, abs(x)))
            if pout: d.y -= pout * ring * (1 - ss(HW * .2, HW * 1.3, abs(x)))
            if corner or corner_out:
                g = math.exp(-((abs(x) - HW) / (.0065 * S)) ** 2 - ((p.z - CZ) / (.0080 * S)) ** 2) * m
                d.z += corner * g; d.x += math.copysign(corner_out, x) * g
            if mid: d.z += mid * math.exp(-(x / (.007 * S)) ** 2 - (dz / (.008 * S)) ** 2) * m
        out.append(d)
    return out


def add(*fields): return [sum(ds, Vector()) for ds in zip(*fields)]


def existing(name):
    k = me.shape_keys.key_blocks[name].data
    return [k[i].co - P[i] for i in range(N)]


L = C['lift']
SHAPES = {
    'Mouth_Aa': mouth(jaw=7.0, lift=L, wide=-.08),
    'Mouth_Ih': mouth(jaw=2.4, lift=L * .7, wide=.10),
    'Mouth_Ou': mouth(jaw=2.6, lift=L * .3, wide=-.36, pout=.0022 * S),
    'Mouth_Ee': mouth(jaw=4.0, lift=L * .9, wide=.07),
    'Mouth_Oh': mouth(jaw=5.0, lift=L * .5, wide=-.26, pout=.0014 * S),
}
FACE = {
    'Face_Happy': mouth(corner=.0026 * S, corner_out=.0012 * S, mid=-.0004 * S),
    'Face_Angry': mouth(corner=-.0024 * S, corner_out=.0006 * S, mid=.0010 * S),
    'Face_Sad': mouth(corner=-.0020 * S, corner_out=-.0008 * S, mid=.0005 * S),
    'Face_Relaxed': mouth(corner=.0008 * S),
    'Face_Surprised': mouth(jaw=2.6, lift=L * .3, wide=-.18),
}
if NAME == 'kira':
    for n in FACE:
        e = n[5:].lower(); FACE[n] = add(FACE[n], existing(f'EA_{e}_eye'), existing(f'EA_brow_{e}'))
else:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from upper_face import upper_face
    for n, ds in upper_face(NAME, me, P, K, comp, outer).items(): FACE[n] = add(FACE[n], ds)
SHAPES = {**FACE, **SHAPES}
teeth = sorted(i for i, r in role.items() if r == 'upper')       # 아랫니는 반측면에서 흰 점으로 튀어 뺀다
teeth_set = set(teeth)
# 입안 텍스처가 피부색인 모델(dark)은 입안 · 혀도 떼어 어두운 머티리얼을 준다.
inner = [i for i in range(N) if C.get('dark') and i not in teeth_set
         and (role.get(i) in ('lower', 'tongue', 'gum_u', 'gum_l') or not outer[i] and P[i].y - table(CREASE, P[i].x) > C['deep'] * .3)]

with open(OUT, 'wb') as f:
    f.write(struct.pack('<4sii', b'FACE', 1, N))
    for p in P: f.write(struct.pack('<3f', *p))
    for part in (teeth, inner): f.write(struct.pack(f'<i{len(part)}i', len(part), *part))
    f.write(struct.pack('<i', len(SHAPES)))
    for n, ds in SHAPES.items():
        used = [i for i, d in enumerate(ds) if d.length > 1e-6]
        f.write(struct.pack('<i', len(n)) + n.encode() + struct.pack('<i', len(used)))
        for i in used: f.write(struct.pack('<i3f', i, *ds[i]))
        print('SHAPE', n, len(used), 'max %.4f' % max(d.length for d in ds))

if PREVIEW:
    for part, color in ((teeth, (.93, .92, .90, 1)), (inner, (.23, .10, .09, 1))):
        mat = bpy.data.materials.new('part'); mat.use_nodes = True
        img = bpy.data.images.new('part', 4, 4); img.pixels = list(color) * 16
        t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img; mat.node_tree.nodes.active = t
        me.materials.append(mat); ids = set(part)
        for f in me.polygons:
            if all(i in ids for i in f.vertices): f.material_index = len(me.materials) - 1
    if not me.shape_keys: obj.shape_key_add(name='Basis')
    for n, ds in SHAPES.items():
        k = obj.shape_key_add(name=n, from_mix=False)
        for i, d in enumerate(ds): k.data[i].co = P[i] + d
    keys = me.shape_keys.key_blocks
    blink = 'EA_blink' if NAME == 'kira' else 'Blink'
    r = scene.render; r.engine = 'BLENDER_WORKBENCH'; r.resolution_x = r.resolution_y = 380
    scene.display.shading.light = 'FLAT'; scene.display.shading.color_type = 'TEXTURE'; scene.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.type = 'ORTHO'; cam.data.clip_start = .001
    states = [('neutral', {})] + [(n, {n: 1}) for n in SHAPES] + [(f'{e}+Aa', {f'Face_{e}': 1, 'Mouth_Aa': .8}) for e in ('Angry', 'Sad', 'Surprised', 'Happy')]
    if blink in keys: states += [(f'{e}+blink', {f'Face_{e}': 1, blink: 1}) for e in ('Angry', 'Sad', 'Relaxed')]
    for si, (n, ws) in enumerate(states):
        for k in keys: k.value = ws.get(k.name, 0)
        for vi, (ang, scale, z) in enumerate(((0, .17 * (1 + (S - 1) * .35), SZ + .034 * S), (35, .17 * (1 + (S - 1) * .35), SZ + .034 * S), (0, .052 * S, SZ - .003))):
            a = math.radians(ang); c = Vector((XC, YC + .045, z)); cam.data.ortho_scale = scale
            cam.location = c + Vector((math.sin(a) * 2, -math.cos(a) * 2, 0)); cam.rotation_euler = (math.pi / 2, 0, a)
            r.filepath = os.path.join(PREVIEW, f'{NAME}_{si:02d}_{vi}.png'); bpy.ops.render.render(write_still=True)
    print('STATES', '|'.join(n for n, _ in states))
