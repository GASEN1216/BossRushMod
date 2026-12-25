"""望月川切图幕布的近景：湖边一截旧木栈台，系船桩拉着缆绳，桩头搁一盏马灯；右边接着湖岸，立着刻「望月」的景石，松枝从画外伸进来。

台面坐标：镜头在 (.97, .51, 5.66) 朝 −z，画面右 = −x，鸭子站在原点；左下角留给标题字。远景画是另外两张图，不在这里。
造型用地图里同一批零件，画面和进图后看到的是同一套东西。写出 ArtSource/Moonwatch/curtain/stage.bin（24 字节顶点 + 三角）和 stage.json，
再由 ArtSource/Moonwatch/curtain/run_curtain.py 打成 Assets/arenas/moonwatch_curtain。
用法：python -X utf8 tools/build_moonwatch_curtain.py
"""
import json
import math
from pathlib import Path

import numba as nb
import numpy as np

import moonwatch_art as art
import moonwatch_art4_model as model
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
import moonwatch_art4_yard as Y
from moonwatch_art4_nature import linear

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "ArtSource/Moonwatch/curtain"
UPRIGHT, ALONG_X, ALONG_Z = 63, 0, 31
SHORE = -.74                                              # 栈台到这里为止，再往右是湖岸
EDGE = -2.46                                              # 栈台朝湖的一头
STONE = np.array([-1.66, 0, -1.42])                       # 景石：整块都在画面里，不能裁掉半个字


class Set:
    """一件件摆上去：造型、纹样走向、随机数、是不是灯焰。"""

    def __init__(self):
        self.rows = []

    def add(self, shape, way=ALONG_X, seed=0, glow=False):
        self.rows.append((shape, way, seed % 32, glow))


def deck(s, rng):
    x = SHORE
    while x < 8.4:
        w = rng.uniform(.150, .186)
        z = 3.75
        while z > EDGE:
            l = rng.uniform(1.5, 2.9)
            end = max(z - l, EDGE)
            if end - EDGE < .5:
                end = EDGE
            c = W.tone(W.pick(rng, ("8a7964", "7d6d59", "958470", "716250", "86735c")), rng, .09)
            wet = .30 * max(0, math.sin(x * 1.7 + 1.1) * math.cos((z + end) * .8 + .6)) + .16 * max(0, 1 - (end - EDGE) / .9)
            p = W.box(w - .009, .05, z - end - .006, c, S.WOOD, (x + w / 2, -.025 + rng.normal(0, .0022), (z + end) / 2), .007, 0, rng.normal(0, .0011), rng.normal(0, .006))
            # 板头发黑、两边起毛
            tip = np.clip(1 - np.minimum(np.abs(p.pos[:, 2] - z), np.abs(p.pos[:, 2] - end)) / .02, 0, 1) * .25
            s.add(p._replace(tint=np.clip(p.tint * (1 - wet - tip)[:, None], 0, 1)), ALONG_Z, int(rng.integers(32)))
            for e in (z - .05, end + .05):
                for q in (-.042, .042):
                    a = np.arange(6) / 6 * 2 * math.pi
                    n = np.stack([x + w / 2 + q + np.cos(a) * .0065, np.full(6, .0045), e + np.sin(a) * .0065], -1)
                    s.add(W.plate(n, "3a2f28", S.RUST, up=(0, 1, 0)))
            z = end
        x += w
    s.add(W.plate([(SHORE - .1, -.14, 3.8), (8.6, -.14, 3.8), (8.6, -.14, EDGE), (SHORE - .1, -.14, EDGE)], "120f0c", S.DIRT, up=(0, 1, 0)))
    x = SHORE - .02
    while x < 8.4:                                        # 朝湖的压边木
        l = rng.uniform(2.1, 2.9)
        p = W.box(l - .012, .15, .17, W.tone("80705b", rng, .06), S.WOOD, (x + l / 2, .052, EDGE - .055), .016, 0, 0, 0, False)
        s.add(W.grime(p, .14, .35), ALONG_X, int(rng.integers(32)))
        for u in (.18, l - .18):
            s.add(S.place(W.lathe([(.022, 0), (.022, .008), (.012, .016), (0, .016)], 6, W.tone("5b4a3e"), S.RUST), (x + u, .127, EDGE - .055)))
        x += l


def rope(s, points, r, color="a3916a", sides=6):
    for a, b in zip(points[:-1], points[1:]):
        s.add(W.rod(a, b, r, color, S.STRAW, sides, False), ALONG_X)


def posts(s, rng):
    spots = (7.4, 5.15, 2.95, .74, SHORE - .12)
    tops = []
    for i, x in enumerate(spots):
        h, r = rng.uniform(.47, .52), .083
        z = EDGE + .075
        p = W.lathe([(r * 1.03, -.02), (r, .10), (r * .98, h - .05), (r * .90, h - .012), (r * .62, h), (0, h + .004)], 14, W.tone("6f5d48", rng, .06), S.BARK, shade=(.55, .8, 1.0, 1.15, 1.2, 1.15))
        s.add(S.place(p, (x, 0, z), 1.0, rng.uniform(0, 6), rng.normal(0, .02), rng.normal(0, .025)), UPRIGHT, int(rng.integers(32)))
        s.add(S.place(W.lathe([(r * .99, -.022), (r + .008, -.018), (r + .008, .018), (r * .99, .022)], 14, W.tone("5f564c"), S.METAL), (x, h - .075, z)))
        for k in range(4):                                # 缠着的缆绳
            q = W.lathe([(r * .98, -.017), (r + .012, -.013), (r + .021, 0), (r + .012, .013), (r * .98, .017)], 14, W.tone("a3916a", rng, .07), S.STRAW, angle=80, shade=(.4, .85, 1.1, .85, .4))
            s.add(S.place(q, (x, h - .15 - k * .033 + rng.normal(0, .002), z), 1.0, 0, rng.normal(0, .05), rng.normal(0, .05)))
        tops.append(np.array([x, h - .19, z - .04]))
    for a, b in zip(tops[:-1], tops[1:]):                 # 桩与桩之间垂着的绳
        t = np.linspace(0, 1, 15)[:, None]
        sag = rng.uniform(.19, .25) * min(1, np.linalg.norm(b - a) / 2.2)
        rope(s, a + (b - a) * t - np.array([0, 1, 0]) * sag * (1 - (2 * t - 1) ** 2), .0165)
    # 脚边盘着的一卷
    c, turns = np.array([2.36, .02, EDGE + .52]), 4.3
    t = np.linspace(0, turns * 2 * math.pi, 78)
    r = .055 + .185 * t / t[-1]
    rope(s, np.stack([c[0] + np.cos(t) * r, c[1] + .006 * np.sin(t * 3) + .012 * (t > t[-1] * .55), c[2] + np.sin(t) * r], -1), .0165)
    e = np.array([c + [math.cos(t[-1]) * r[-1], 0, math.sin(t[-1]) * r[-1]], c + [.36, 0, .10], c + [.52, 0, -.12], [2.86, .03, EDGE + .16]])
    rope(s, e, .0165)
    return tops


def lantern(s, at):
    """马灯：铁皮座、玻璃罩、两根提梁，芯子亮着。"""
    at = np.asarray(at, "f8")
    iron, x = W.tone("54483c"), []
    base = W.lathe([(.062, 0), (.066, .012), (.066, .045), (.050, .060), (.030, .070), (.030, .082), (.040, .086)], 14, iron, S.METAL, shade=(.6, .9, 1.05, 1.2, .8, .9, 1.1))
    hood = W.lathe([(.040, .196), (.050, .200), (.046, .220), (.026, .236), (.026, .256), (.034, .260), (.012, .274), (0, .274)], 14, iron, S.METAL, shade=(.6, 1.05, .95, .8, .85, 1.15, 1.2, 1.2))
    for p in (base, hood):
        s.add(S.place(p, at))
    glass = W.lathe([(.034, .086), (.047, .115), (.049, .140), (.042, .175), (.036, .196)], 14, W.tone("f1b765"), S.GLASS, shade=(.55, .95, 1.1, .9, .6))
    s.add(S.place(glass, at), glow=True)
    for q in (-1, 1):
        pts = [at + [q * .058, .05, 0], at + [q * .072, .10, 0], at + [q * .072, .19, 0], at + [q * .044, .235, 0]]
        for a, b in zip(pts[:-1], pts[1:]):
            s.add(W.rod(a, b, .0055, iron, S.METAL, 5, False), UPRIGHT)
    t = np.linspace(0, math.pi, 9)
    ring = at + np.stack([np.cos(t) * .068, .215 + np.sin(t) * .105, np.sin(t) * -.035], -1)
    for a, b in zip(ring[:-1], ring[1:]):
        s.add(W.rod(a, b, .0045, iron, S.METAL, 5, False), UPRIGHT)


def ground(x, z):
    """湖岸的高低：离栈台越远越高，朝湖那头落下去。"""
    up = np.clip((SHORE - .05 - x) / 1.6, 0, 1)
    h = -.035 + .20 * up * up * (3 - 2 * up) + .016 * np.sin(x * 5.1 + z * 2.3) + .012 * np.sin(z * 6.7 - x * 3.1) + .008 * np.sin(x * 13 + z * 11)
    fall = np.clip((-2.15 - z + .22 * np.sin(x * 1.9)) / .9, 0, 1)
    return h - .46 * fall * fall * (3 - 2 * fall)


def bank(s, rng):
    u, v = np.meshgrid(np.linspace(SHORE + .02, -7.5, 88), np.linspace(-3.7, 3.8, 96), indexing="ij")
    g = np.stack([u, ground(u, v), v], -1)
    mix = .5 + .5 * np.sin(u * 2.9 + 1.3 * np.sin(v * 1.7)) * np.cos(v * 2.4 + u)
    dirt, turf = np.array(linear("6f5f4a")), np.array(linear("66693f"))
    c = dirt + (turf - dirt) * np.clip(mix * 1.5 - .45, 0, 1)[..., None]
    shore = np.clip((-1.95 - v) / .35, 0, 1)[..., None]
    c = c * (1 - .45 * shore)
    side = np.clip(1 - (SHORE - u) / .10, 0, 1)[..., None]
    c = c * (1 - .5 * side)
    p, f = W.skin(g)
    n = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
    f = f if n[:, 1].sum() > 0 else f[:, ::-1]
    m = p[f].mean(1)
    grass = (mix.reshape(-1)[f].mean(1) > .60) & (m[:, 2] > -1.9)
    cls = np.where(m[:, 2] < -2.02, S.SHINGLE, np.where(grass, S.GRASS, S.DIRT))
    s.add(W.crease(p, f, c.reshape(-1, 3), cls, 70, False))
    # 石子：岸线上多，坡上零星
    for i in range(120):
        a = i < 80
        x, z = rng.uniform(-5.6, SHORE - .06), (rng.normal(-2.12, .16) if a else rng.uniform(-1.9, 3.2))
        k = rng.uniform(.035, .10) * (1.25 if a else .7)
        s.add(Y.cobble(rng, np.array([x, float(ground(x, z)) + k * .22, z]), np.array([1.35, .8, 1.0]) * k * 1.6, W.tone(W.pick(rng, ("8f897c", "7a766d", "9a9180", "6c6a66")), rng, .1)), ALONG_X, int(rng.integers(32)))
    # 草：石脚、栈台边、近处右下角。一丛二三十片叶子从同一处往外弯，不是一根根立着的杆
    spots = [(rng.uniform(-3.6, SHORE - .06), rng.uniform(-1.9, 2.9), 1.0) for _ in range(74)]
    for a in rng.uniform(0, 6.28, 40):
        spots.append((STONE[0] + math.cos(a) * rng.uniform(.52, .74), STONE[2] + abs(math.sin(a)) * rng.uniform(.28, .46), .8))
    spots += [(SHORE - rng.uniform(.0, .09), rng.uniform(-2.0, 3.2), .75) for _ in range(44)]
    for x, z, k in spots:
        tint = linear(W.pick(rng, ("7c8a48", "8d9350", "6c7f43", "9b9a5c")))
        k *= rng.uniform(.65, 1.15)
        n = int(rng.integers(18, 28))
        for i in range(n):
            u = (i + .5) / n                              # 里头的直、外头的趴
            q = S.blade(rng, (x + rng.normal(0, .016), float(ground(x, z)) - .012, z + rng.normal(0, .016)), i * 2.4 + rng.uniform(-.3, .3), (.035 + .15 * u) * k, rng.uniform(.013, .021) * k, (.20 - .11 * u) * k * rng.uniform(.8, 1.15), (.02 + .07 * u) * k, (.42, 1.18))
            s.add(q._replace(tint=np.clip(q.tint * tint * rng.uniform(.85, 1.12), 0, 1)), UPRIGHT, int(rng.integers(32)))
    for _ in range(9):                                    # 几茎小白花
        x, z = rng.uniform(-2.7, SHORE - .10), rng.uniform(-1.7, 1.6)
        y, h = float(ground(x, z)), rng.uniform(.13, .24)
        s.add(W.rod((x, y, z), (x + rng.normal(0, .02), y + h, z), .0035, "6d7a3c", S.LEAVES, 4, False), UPRIGHT)
        a = np.arange(6) / 6 * 2 * math.pi
        for i in range(6):
            c0 = np.array([x, y + h, z])
            d = np.array([math.cos(a[i]), .25, math.sin(a[i])]) * .020
            t = np.array([-math.sin(a[i]), 0, math.cos(a[i])]) * .008
            s.add(W.plate([c0, c0 + d * .6 + t, c0 + d, c0 + d * .6 - t], "e4dcc4", S.FABRIC, up=(0, 1, 0)))


def stone(s, rng):
    q = W.boulder(np.array([3.0, 1.8, 1.5]), 5)
    q = S.place(q, STONE + [0, float(ground(STONE[0], STONE[2])) - .03, 0], (.44, .50, .40), math.pi - .16)
    s.add(q._replace(tint=np.clip(q.tint * np.array([1.34, 1.20, 1.02]), 0, 1)), ALONG_X, 9)


def pine(s, rng):
    """右上角伸进来的松枝。"""
    main = np.array([(-3.6, 3.10, -.9), (-2.7, 2.80, -.62), (-2.0, 2.56, -.45), (-1.45, 2.42, -.33), (-1.02, 2.36, -.25), (-.70, 2.27, -.20)])
    r = (.060, .046, .034, .024, .015, .007)
    for a, b, p, q in zip(main[:-1], main[1:], r[:-1], r[1:]):
        s.add(W.rod(a, b, p, "5f4a38", S.BARK, 8, False, q / p), ALONG_X)
    tips = [(main[-1], main[-1] - main[-2])]
    for i in range(1, 6):
        for k in range(3 if i < 5 else 2):
            t = rng.uniform(0, 1)
            a = main[i - 1] + (main[i] - main[i - 1]) * t
            d = np.array([rng.uniform(.10, .42), rng.uniform(-.34, .16), rng.uniform(-.30, .30)])
            d *= rng.uniform(.8, 1.2)
            m = a + d * .55 + [0, .03, 0]
            s.add(W.rod(a, m, .010, "6b5340", S.BARK, 5, False, .7), ALONG_X)
            s.add(W.rod(m, a + d, .007, "6b5340", S.BARK, 5, False, .5), ALONG_X)
            tips += [(a + d, d), (m, d), (a + d * .8, d + rng.normal(0, .1, 3))]
    for at, d in tips:
        d = d / np.linalg.norm(d)
        u = np.cross(d, [0, 1, 0])
        u /= np.linalg.norm(u) + 1e-9
        v = np.cross(u, d)
        tint = linear(W.pick(rng, ("4a6338", "56703c", "3f5834", "627843")))
        n = 26
        for i in range(n):                                # 一束松针：往枝尖方向散开
            a, lean = i * 2.4 + rng.uniform(-.2, .2), rng.uniform(.35, 1.05)
            w = d * math.cos(lean) + (u * math.cos(a) + v * math.sin(a)) * math.sin(lean)
            l = rng.uniform(.13, .19)
            root = at - d * rng.uniform(0, .07)
            tip = root + w * l + [0, -.012, 0]
            side = np.cross(w, [.2, .3, .93])
            side = side / np.linalg.norm(side) * .0048
            p = np.array([root - side, root + side, tip])
            nn = S.unit((np.cross(p[1] - p[0], p[2] - p[0]) + 1e-9)[None])[0]
            nor = np.tile(S.unit((nn * .3 + w * .4 + np.array([0, .8, 0]))[None])[0], (3, 1))
            shape = S.shape(p, nor, np.array([.62, .62, 1.2]), np.array([(0, 1, 2)]), S.LEAVES)
            s.add(shape._replace(tint=np.clip(shape.tint * tint, 0, 1)), UPRIGHT, int(rng.integers(32)))


def reeds(s, rng):
    """左边栈台外的一丛芦苇，高过水面、不挡对岸的楼。"""
    for _ in range(96):
        x, z = rng.uniform(4.5, 9.0), EDGE - rng.uniform(.35, 1.5)
        h = rng.uniform(.42, .98) * (1 if x > 5.0 else .7)
        lean = rng.normal(0, .10, 2) + [.05, 0]
        a, b = np.array([x, -.35, z]), np.array([x + lean[0], h, z + lean[1]])
        c = W.tone(W.pick(rng, ("7f8349", "93905a", "6d7540")), rng, .1)
        s.add(W.rod(a, b, .0065, c, S.LEAVES, 4, False, .5), UPRIGHT)
        for t in rng.uniform(.35, .85, 3):
            q = S.blade(rng, a + (b - a) * t, rng.uniform(0, 6.28), rng.uniform(.16, .34), .017, rng.uniform(.06, .16), rng.uniform(.05, .16))
            s.add(q._replace(tint=np.clip(q.tint * c, 0, 1)), UPRIGHT)
        if rng.random() < .45:
            p = S.spike(int(rng.integers(8)))
            s.add(S.place(p._replace(tint=np.clip(p.tint * linear("9a7a52"), 0, 1)), b + [0, .06, 0], (.030, .17, .030)), UPRIGHT)


def litter(s, rng):
    """栈台上的落叶。"""
    for _ in range(30):
        x, z = rng.uniform(-.6, 4.6), rng.uniform(EDGE + .15, 2.4)
        if abs(x) < .55 and abs(z) < .5:
            continue
        k, a = rng.uniform(.022, .040), rng.uniform(0, 6.28)
        d, t = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)])
        c = np.array([x, .008, z])
        rim = [c - d * k, c - d * k * .3 + t * k * .5 + [0, .012, 0], c + d * k * .5 + t * k * .38 + [0, .010, 0], c + d * k * 1.15 + [0, .004, 0], c + d * k * .5 - t * k * .38 + [0, .013, 0], c - d * k * .3 - t * k * .5 + [0, .009, 0]]
        s.add(W.plate(rim, W.tone(W.pick(rng, ("a8753a", "96552f", "b08d4a", "7f4730")), rng, .1), S.LEAVES, up=(0, 1, 0)), ALONG_X, int(rng.integers(32)))


@nb.njit(parallel=True, cache=True)
def _dark(p, n, lo, hi, tri, cell, start, items, dims, west, rays, reach):
    """每个顶点往外打一把射线，数被近处挡住多少。格子加速。"""
    out = np.ones(len(p))
    m = len(rays)
    for i in nb.prange(len(p)):
        a = n[i]
        u = np.zeros(3)
        if abs(a[0]) < .8:                                # a × x 或 a × y
            u[1], u[2] = a[2], -a[1]
        else:
            u[0], u[2] = -a[2], a[0]
        u /= np.sqrt((u * u).sum())
        v = np.cross(a, u)
        lost = 0.0
        for k in range(m):
            d = u * rays[k, 0] + v * rays[k, 1] + a * rays[k, 2]
            o = p[i] + a * .006
            best = reach
            steps = int(reach / (cell * .7)) + 1
            last = -1
            for q in range(steps):
                c = o + d * (q * cell * .7)
                gx, gy, gz = int((c[0] - west[0]) / cell), int((c[1] - west[1]) / cell), int((c[2] - west[2]) / cell)
                if gx < 0 or gy < 0 or gz < 0 or gx >= dims[0] or gy >= dims[1] or gz >= dims[2]:
                    continue
                g = (gx * dims[1] + gy) * dims[2] + gz
                if g == last:
                    continue
                last = g
                for j in range(start[g], start[g + 1]):
                    e = items[j]
                    p0, p1, p2 = tri[e, 0], tri[e, 1], tri[e, 2]
                    e1, e2 = p1 - p0, p2 - p0
                    h = np.cross(d, e2)
                    det = (e1 * h).sum()
                    if abs(det) < 1e-12:
                        continue
                    f = 1 / det
                    w = o - p0
                    b1 = f * (w * h).sum()
                    if b1 < 0 or b1 > 1:
                        continue
                    r = np.cross(w, e1)
                    b2 = f * (d * r).sum()
                    if b2 < 0 or b1 + b2 > 1:
                        continue
                    l = f * (e2 * r).sum()
                    if .001 < l < best:
                        best = l
                if best < q * cell * .7:
                    break
            if best < reach:
                lost += 1 - (best / reach) ** .8
        out[i] = 1 - lost / m
    return out


def shade(pos, nor, tri, reach=.55, cell=.06, count=40):
    p = pos[tri]
    west = p.min((0, 1)) - .01
    dims = np.ceil((p.max((0, 1)) - west + .02) / cell).astype("i8")
    a, b = np.floor((p.min(1) - west) / cell).astype("i8"), np.floor((p.max(1) - west) / cell).astype("i8")
    keys, ids = [], []
    for i in range(len(p)):
        g = np.stack(np.meshgrid(*[np.arange(a[i, k], b[i, k] + 1) for k in range(3)], indexing="ij"), -1).reshape(-1, 3)
        if len(g) > 27:                                   # 大面片：只登记真碰到的格子
            c = west + (g + .5) * cell
            n = np.cross(p[i, 1] - p[i, 0], p[i, 2] - p[i, 0])
            n /= np.linalg.norm(n) + 1e-12
            g = g[np.abs((c - p[i, 0]) @ n) < cell * .88]
        keys.append((g[:, 0] * dims[1] + g[:, 1]) * dims[2] + g[:, 2])
        ids.append(np.full(len(g), i))
    keys, ids = np.concatenate(keys), np.concatenate(ids)
    o = np.argsort(keys, kind="stable")
    start = np.searchsorted(keys[o], np.arange(dims.prod() + 1))
    k = np.arange(count) + .5
    z, f = np.sqrt(1 - k / count), k * 2.39996
    rays = np.stack([np.cos(f) * np.sqrt(1 - z * z), np.sin(f) * np.sqrt(1 - z * z), z], -1)
    return _dark(pos, S.unit(nor), p.min(1), p.max(1), p, cell, start.astype("i8"), ids[o].astype("i8"), dims, west, rays, reach)


def build():
    rng = np.random.default_rng(1224)
    s = Set()
    deck(s, rng)
    tops = posts(s, rng)
    lantern(s, tops[3] + [0, .19 + .004, .04])
    bank(s, rng)
    stone(s, rng)
    pine(s, rng)
    reeds(s, rng)
    litter(s, rng)
    return s


def flatten(s):
    pos, nor, tint, cls, way, seed, tri, glow, base = [], [], [], [], [], [], [], [], 0
    for q, w, k, g in s.rows:
        pos.append(q.pos)
        nor.append(q.normal)
        tint.append(q.tint)
        cls.append(q.cls)
        way.append(np.full(len(q.pos), w))
        seed.append(np.full(len(q.pos), k))
        tri.append(np.asarray(q.tri) + base)
        glow.append(np.full(len(q.tri), g))
        base += len(q.pos)
    return [np.concatenate(a) for a in (pos, nor, tint, cls, way, seed, tri, glow)]


def main():
    pos, nor, tint, cls, way, seed, tri, glow = flatten(build())
    nor = S.unit(nor)
    face = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]])
    area = np.linalg.norm(face, axis=1)
    wrong = area[(face * nor[tri].sum(1)).sum(1) < -1e-9].sum() / area.sum()
    assert wrong < .02, ("绕序", wrong)
    ao = np.clip(shade(pos, nor, tri), .05, 1) ** 1.15
    out = np.zeros(len(pos), art.RECORD)
    out["pos"] = pos
    out["normal"][:, :3], out["normal"][:, 3] = np.rint(nor * 127), np.rint(ao * 127)
    out["color"][:, :3], out["color"][:, 3] = np.rint(np.sqrt(np.clip(tint, 0, 1)) * 255), 255
    out["uv"] = model.codes(cls, way.astype("u1"), seed.astype("u1"), np.full((len(pos), 2), .5, "f4"))
    parts = [tri[~glow], tri[glow]]                       # 绕序和出击包一样：叉积朝外
    OUT.mkdir(parents=True, exist_ok=True)
    with (OUT / "stage.bin").open("wb") as f:
        f.write(out.tobytes())
        for p in parts:
            f.write(p.astype("<u4").tobytes())
    info = dict(vertices=len(out), triangles=[len(p) for p in parts], stride=out.dtype.itemsize, low=pos.min(0).round(3).tolist(), high=pos.max(0).round(3).tolist(), classes=sorted(int(c) for c in np.unique(cls)))
    (OUT / "stage.json").write_text(json.dumps(info, ensure_ascii=False, indent=1), encoding="utf8", newline="\n")
    print("MOONWATCH_CURTAIN_OK", info)
    return dict(V=pos, N=nor, C=tint, K=cls, W=way, E=seed, T=tri, A=ao, G=glow)


if __name__ == "__main__":
    main()
