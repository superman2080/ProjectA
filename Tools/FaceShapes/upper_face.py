"""오가타 · 오노의 눈 · 눈썹 이동량(키라는 원본의 EA_* 셰이프를 쓴다). face_shapes.py가 부른다. 단위 m, +Z 위."""
import math
from mathutils import Vector

# xc 얼굴 가운데 · ex 눈 가운데(xc에서) · ew 눈 반폭 · top/bot 눈꺼풀 끝 z · brow (안쪽 x, 바깥 x, 아래 z, 위 z) · skip 눈알 · 안경 덩어리의 정점 수
CFG = {
    'ogata': dict(xc=.0014, ex=.0330, ew=.0185, top=1.7544, bot=1.7438, brow=(.0095, .0585, 1.7569, 1.7723), skip={379, 4858}, gain=1.0),
    'ono':   dict(xc=.0022, ex=.0420, ew=.0220, top=1.5564, bot=1.5458, brow=(.0170, .0710, 1.5679, 1.5890), skip={380, 375, 264, 10}, gain=1.7),
}
# 눈썹 안쪽 · 바깥 높이, 미간 좁힘, 윗눈꺼풀, 아랫눈꺼풀 (+ = 위)
EMOTION = {
    'Face_Happy':     (.0012, .0018, 0, -.0010, .0022),
    'Face_Angry':     (-.0036, .0020, .0022, -.0016, .0012),
    'Face_Sad':       (.0046, -.0026, .0008, -.0012, 0),
    'Face_Relaxed':   (.0004, -.0008, 0, -.0030, 0),
    'Face_Surprised': (.0056, .0044, 0, .0022, -.0008),
}


def ss(a, b, x):
    t = max(0., min(1., (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def upper_face(name, me, P, K, comp, outer):
    c = CFG[name]
    skip = {i for ids in comp.values() if len(ids) in c['skip'] for i in ids}
    bi, bo, bz0, bz1 = c['brow']
    mid = (c['top'] + c['bot']) / 2
    out = {n: [Vector() for _ in P] for n in EMOTION}
    for i, p in enumerate(P):
        if i in skip or p.z < c['bot'] - .012 or p.z > bz1 + .035 or p.y > -.055: continue
        x = p.x - c['xc']; ax = abs(x); side = 1 if x > 0 else -1
        t = ss(bi, bo, ax)
        front = 1 - ss(-.085, -.055, p.y)
        brow = ss(c['top'] + .001, bz0 + .002, p.z) * (1 - ss(bz1, bz1 + .035, p.z)) * front
        u = min(1., abs(ax - c['ex']) / c['ew']); open_ = (1 - u * u)
        upper = open_ * ss(mid - .001, mid + .002, p.z) * (1 - ss(c['top'] + .002, bz0 + .003, p.z))
        lower = open_ * (1 - ss(mid - .002, mid + .001, p.z)) * ss(c['bot'] - .011, c['bot'] - .001, p.z)
        # 가운데(미간)는 양쪽 안쪽 눈썹의 반만 따라간다.
        centre = .5 + .5 * ss(0, bi, ax)
        for n, (inner, outr, squeeze, lid_u, lid_l) in EMOTION.items():
            d = out[n][i]
            d.z = brow * (inner * (1 - t) * centre + outr * t) + upper * lid_u + lower * lid_l
            d.x = -side * squeeze * brow * (1 - t) * ss(0, bi, ax)
            d.z = d.z - upper * lid_u - lower * lid_l; d *= c['gain'] * (1.45 if n == 'Face_Angry' and name == 'ono' else 1); d.z += upper * lid_u + lower * lid_l   # gain은 눈썹만
    return out
