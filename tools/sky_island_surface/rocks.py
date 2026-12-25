"""重做的石头与崖外小岛，几何都并进 land_<岛>（岩石用地面着色器的岩层，不多一次绘制）。

石头：旧场景里的椭球石（VIS_*_RockLight、VIS_*_Pebble 的大件）同位重做。新石头只在旧石头的凸包里面往里削，
外形处处不超出原件；人身高以内最多削进去一掌，碰撞还是旧石头那层面，削多了会撞在空气上。离地的脚、碰撞、导航都不动。
小岛：崖外十几米的七边形锥子（VIS_*_RockDeep 的 7 三角件）换成有草檐、有岩层的小浮岛，圆心、半径、锥尖照旧。
"""
import sys
import zlib
from pathlib import Path

import numpy as np
from scipy.spatial import ConvexHull

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402


def seed(*key):
    return zlib.crc32("/".join(map(str, key)).encode())


def ball(level):
    """细分二十面体：方向、三角。"""
    g = (1 + 5 ** .5) / 2
    v = np.array([(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)], float)
    t = np.array([(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)])
    v /= np.linalg.norm(v, axis=1, keepdims=True)
    for _ in range(level):
        e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
        u, k = np.unique(e, axis=0, return_inverse=True)
        k = k.reshape(-1)
        m = v[u[:, 0]] + v[u[:, 1]]
        n, base = len(t), len(v)
        v = np.concatenate([v, m / np.linalg.norm(m, axis=1, keepdims=True)])
        a, b, c = k[:n] + base, k[n:2 * n] + base, k[2 * n:] + base
        t = np.concatenate([np.stack([t[:, 0], a, c], -1), np.stack([a, t[:, 1], b], -1), np.stack([c, b, t[:, 2]], -1), np.stack([a, b, c], -1)])
    return v, t


BALL = {k: ball(k) for k in (2, 3, 4)}


class Lumps:
    """三维值噪声（两张二维噪声错开拼），约 ±1。"""

    def __init__(self, key):
        self.a, self.b = geo.Noise(seed(key, "a")), geo.Noise(seed(key, "b"))

    def at(self, p, size):
        q = p / size
        return .6 * self.a.at(q[:, 0] + q[:, 1] * .71, q[:, 2] - q[:, 1] * .53) + .6 * self.b.at(q[:, 0] - q[:, 2] * .47 + 9.3, q[:, 1] * 1.13 + q[:, 2] * .31)


PALM, REACH = .17, 1.9                       # 人够得着的高度以内，最多往里削多少；够得着多高


def carve(points, ground, key, level=None):
    """旧石头的顶点 → 新石头。先在凸包里切几刀大面，再按层错出台阶、剥几块皮，全部只往里收。"""
    rng = np.random.default_rng(seed(key))
    hull = ConvexHull(points)
    n, off = hull.equations[:, :3], hull.equations[:, 3]
    low, high = points.min(0), points.max(0)
    centre = (low + high) / 2
    size = float((high - low).max())
    d, t = BALL[level or (4 if size > 3.5 else 3 if size > 1.6 else 2)]
    reach = -(n @ centre + off)
    along = d @ n.T
    r = np.where(along > 1e-6, reach / np.maximum(along, 1e-6), 1e9).min(1) * .985
    hull_r = r
    shell = (points - centre)
    # 大面：把鼓出来的肩切平，切多深看这个方向上石头有多厚
    for k in range(9 if size > 1.6 else 6):
        m = rng.normal(0, 1, 3) * (1, .75, 1)
        m /= np.linalg.norm(m)
        if m[1] < -.3:
            continue
        lim = (shell @ m).max() * rng.uniform(.70, .92)
        a = d @ m
        r = np.where(a > 1e-6, np.minimum(r, lim / np.maximum(a, 1e-6)), r)
    # 侧面、够得着的那一截：收回到离旧面一掌以内；顶上和高处随便削
    high_up = np.clip(((centre + d * r[:, None])[:, 1] - ground - REACH) / 1.2, 0, 1)
    top = np.clip((d[:, 1] - .45) / .35, 0, 1)
    r = np.maximum(r, hull_r - PALM - np.maximum(high_up, top) * hull_r)
    p = d * r[:, None]
    noise = Lumps(key)
    # 层理：略斜的一层层，硬层凸、软层缩
    tip = rng.normal(0, .10, 2)
    level = (p[:, 1] + p[:, 0] * tip[0] + p[:, 2] * tip[1] + noise.at(p, size * .45) * size * .035) / (size * rng.uniform(.10, .14))
    band = np.floor(level)
    deep = np.random.default_rng(seed(key, "band")).random(64)[(band.astype(int) % 64)]
    f = level - band
    ledge = deep * .055 + np.exp(-((f - .06) / .10) ** 2) * .045
    side = np.clip(1.35 - np.abs(d[:, 1]) * 1.5, 0, 1)
    rough = np.clip(noise.at(p + 5, size * .22), 0, 2) * .035 + np.clip(noise.at(p - 3, size * .085), 0, 2) * .014
    r = r - np.minimum(r * (ledge * side + rough), .10 + .9 * np.maximum(high_up, top))
    p = centre + d * r[:, None]
    nor = geo.normals(p, t)
    if (nor * d).sum() < 0:
        t, nor = t[:, ::-1], -nor
    up = np.clip((p[:, 1] - ground) / max(high[1] - ground, .1), 0, 1)
    ao = np.clip(.34 + .75 * up ** .55, 0, 1) * (1 - np.clip(ledge * side * 2.2, 0, .3))
    keep = (p[t][..., 1] > ground - .12).any(1)
    t = t[keep]
    used, inverse = np.unique(t, return_inverse=True)
    p, nor, ao = p[used], nor[used], ao[used]
    c = np.tile([1.0, .015, rng.random(), 0.0], (len(p), 1))
    return geo.pack(p, nor, c, p[:, [0, 2]], ao), inverse.reshape(-1, 3)


def stones(sid):
    ground, out = geo.ISLANDS[sid][1], []
    for name, kinds in (("VIS_%s_RockLight" % sid, (42, 80)), ("VIS_%s_Pebble" % sid, (77,)), ("VIS_%s_GroundDetail_Pebble" % sid, (77,))):
        if name not in geo.index():
            continue
        m = geo.load(name)
        label, count = geo.parts(m)
        low, high, tris = geo.boxes(m, label, count)
        for k in np.nonzero(np.isin(tris, kinds))[0]:
            v = m["v"][m["t"][label == k]].reshape(-1, 3)
            if high[k, 1] < ground + .04:
                continue
            out.append(carve(v, ground, "%s/%s/%d" % (sid, name, k)))
    return out


# ---------------------------------------------------------------- 崖外小岛
def cones(sid):
    """旧锥子：(圆心 x, 顶面 y, z)、x 半径、z 半径、锥尖。"""
    m = geo.load("VIS_%s_RockDeep" % sid)
    label, count = geo.parts(m)
    low, high, tris = geo.boxes(m, label, count)
    out = []
    for k in np.nonzero(tris == 7)[0]:
        v = m["v"][m["t"][label == k]].reshape(-1, 3)
        out.append((np.array([(low[k, 0] + high[k, 0]) / 2, high[k, 1], (low[k, 2] + high[k, 2]) / 2]), (high[k, 0] - low[k, 0]) / 2, (high[k, 2] - low[k, 2]) / 2, v[np.argmin(v[:, 1])]))
    return out


def islets(sid):
    return [islet(c, a, b, apex, geo.ISLANDS[sid][1], (sid, "islet", k)) for k, (c, a, b, apex) in enumerate(cones(sid))]


def islet(c, a, b, apex, ground, key, n=56):
    """一座小浮岛：圆心 c、两个半径、锥尖。顶面中央与旧件同高、同半径（上面还立着原来的发光晶簇），边缘往外多一圈草檐。"""
    rng = np.random.default_rng(seed(*key))
    ang = np.arange(n) / n * 2 * np.pi
    lobe, bump, fine = (geo.Noise(seed(*key, i), w) for i, w in enumerate((5, 11, 28)))
    u = ang / (2 * np.pi)
    edge = 1.0 + .10 * lobe.at(u * 5) + .05 * bump.at(u * 11)
    flat = np.stack([np.cos(ang) * a, np.zeros(n), np.sin(ang) * b], -1)
    tall = c[1] - apex[1]
    pos, rock, ao = [], [], []

    def ring(scale, y, k_rock, shade, lean=0.0):
        q = flat * (np.asarray(scale) * edge)[:, None] if np.ndim(scale) else flat * (scale * edge)[:, None]
        q = q + c + (apex - c) * np.array([1, 0, 1]) * lean
        q[:, 1] = y
        pos.append(q)
        rock.append(np.full(n, float(k_rock)))
        ao.append(np.broadcast_to(shade, n).astype(float))

    for s in (.30, .62, .90):
        ring(s, c[1] + .16 * (1 - s) + .05 * bump.at(u * 11, s * 3), 0, 1)
    ring(1.05, c[1] - .05, 0, 1)
    ring(1.13, c[1] - .22, .15, 1)
    ring(1.16, c[1] - .55, .8, .9)
    for i in range(1, 13):
        f = i / 13
        ledge = bump.at(u * 11, f * 6.0)
        ledge = np.sign(ledge) * np.abs(ledge) ** .6
        body = (1 - f) ** .72 * (1.02 + .16 * np.exp(-((f - .16) / .10) ** 2))
        s = body * (1 + .10 * ledge + .10 * lobe.at(u * 5, f * 3)) + .015 * fine.at(u * 28, f * 14)
        ring(np.maximum(s, .02), c[1] - .55 - (tall - .55) * f + .18 * bump.at(u * 11 + 4, f * 5) * (1 - f), 1, np.clip(.50 + .5 * f + .16 * ledge, .3, 1), f)
    m = len(pos)
    top = c + np.array([0, .17, 0])
    p = np.concatenate(pos + [top[None], apex[None] - [[0, .4, 0]]])
    r = np.concatenate(rock + [[0.0], [1.0]])
    s = np.concatenate(ao + [[1.0], [.9]])
    i, j = np.meshgrid(np.arange(m - 1), np.arange(n), indexing="ij")
    q0, q1 = (i * n + j).reshape(-1), (i * n + (j + 1) % n).reshape(-1)
    t = np.concatenate([np.stack([q0, q1, q0 + n], -1), np.stack([q1, q1 + n, q0 + n], -1),
                        np.stack([np.full(n, m * n), (np.arange(n) + 1) % n, np.arange(n)], -1),
                        np.stack([np.full(n, m * n + 1), (m - 1) * n + np.arange(n), (m - 1) * n + (np.arange(n) + 1) % n], -1)])
    nor = geo.normals(p, t)
    if nor[m * n, 1] < 0:
        t, nor = t[:, ::-1], -nor
    col = np.stack([r, np.clip((ground - p[:, 1]) / 48, 0, 1) * .55, np.full(len(p), .35 + .3 * rng.random()), np.zeros(len(p))], -1)
    return geo.pack(p, nor, col, p[:, [0, 2]], s), t


if __name__ == "__main__":
    for sid in geo.ISLANDS:
        a, b = stones(sid), islets(sid)
        print(sid, "stones", len(a), sum(len(t) for _, t in a), "islets", len(b), sum(len(t) for _, t in b), flush=True)
