"""旧小件（货箱、掩体、花箱、街灯、晶簇、断柱、石碑、钟架……）重做的底座。

旧件是硬压过面数的扫描式模型，近看全是碎折面。wares.py、relics.py 照它们的落点、朝向、轮廓重新造形（碰撞就是旧模型的表面）。
这里管三件事：每件旧模型立在哪儿、转了多少、放大多少（places）；造形类 Ware（lifekit.Set 加上可以随便歪的小坐标系、岩石、晶体、藤叶）；
还有几样通用做法：凿石块、沙袋、融合体（隐函数出网格）、搭在箱子上的布。
"""
import functools
import re
import sys
from contextlib import contextmanager
from pathlib import Path

import numpy as np
from scipy.spatial import ConvexHull, cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import geo  # noqa: E402
import masonry  # noqa: E402
import plants  # noqa: E402
import rocks  # noqa: E402
from geo import unit  # noqa: E402
from lifekit import CANVAS, IRON, TAU, X, Y, Set, lattice, spine  # noqa: E402

CELL = 34.0
EYE = plants.EYE
DARK, WOOD, LIGHT = "Sky_WoodDark", "Sky_Wood", "Sky_WoodLight"
BARE = np.array([.34, .22, .11])
LIME, CHALK, SAND, SLATE = np.array([1.0, .97, .90]), np.array([1.24, 1.20, 1.10]), np.array([1.10, .98, .80]), np.array([.60, .68, .72])

# 每种旧件第一只的摆法：转过这么多度以后，它的正面朝 -z，长宽顺着两根轴
BASE = {
    "CrateBarrel": 37.5, "CoverCrates": 61.0, "CoverStone": 7.0, "Planter": 37.5, "FarmCart": 37.5, "MarketStall": 68.5, "BannerPole": 0.0, "StreetLamp": 89.5, "BrassLampPost": 84.0,
    "RuneStone": 26.0, "RuinedColumn": 24.0, "StonePlatform": 7.5, "MemorialStele": 11.5, "DuckStatue": 28.0, "Astrolabe": 60.5, "WindBeacon": 3.0, "Pergola": 38.0, "ChimeRack": 40.0,
    "WindPillar": 87.5, "CaveRock": 73.0, "HomecomingBell": 1.0, "BellArch": 32.0, "GlowCrystal": 42.0, "CrystalCluster": 86.0,
    "MushroomCluster": 70.0, "PavilionPillar": 53.0,
}
AFLOAT = ("MushroomCluster",)                                  # 长在岛边小浮岛上的：地面不是岛面，照旧件自己的底
UPRIGHT = ("PavilionPillar",)                                  # 旧件每根各拧各的角：新件一律跟着房子走正


# ================================================================ 旧件立在哪儿
def raw(kind):
    """这种旧件的每一只：岛、三角顶点 (n, 3)。"""
    import roofs
    out = []
    for name in sorted(geo.index()):
        hit = re.fullmatch(r"VIS_(\w+?)_(?:Life_|ArenaCover\d\d_)?Tripo%s" % kind, name)
        if hit:
            m = geo.load(name)
            out += [(hit.group(1), m["v"][m["t"][near]].astype(float).reshape(-1, 3)) for near in roofs.split(m)]
    return out


def turned(yaw):
    c, s = np.cos(yaw), np.sin(yaw)
    return np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])       # 行：局部三个轴在世界里的方向


def settle(ref, p):
    """ref 绕竖轴转、放大、平移以后和 p 重合：返回转角、倍数、平移、最大误差。"""
    def solve(a, b):
        ma, mb = a.mean(0), b.mean(0)
        a, b = a - ma, b - mb
        k = np.sqrt((b ** 2).sum() / (a ** 2).sum())
        yaw = np.arctan2((a[:, 2] * b[:, 0] - a[:, 0] * b[:, 2]).sum(), (a[:, 0] * b[:, 0] + a[:, 2] * b[:, 2]).sum())
        return yaw, k, mb - ma @ turned(yaw) * k
    yaw, k, move = solve(ref, p)
    tree = cKDTree(p)
    for _ in range(12):                                      # 个别三角在网格里换了次序：改按最近点对
        far, near = tree.query(ref @ turned(yaw) * k + move)
        yaw, k, move = solve(ref, p[near])
    return yaw, k, move, float(tree.query(ref @ turned(yaw) * k + move)[0].max())


@functools.lru_cache(None)
def places(kind):
    found = raw(kind)
    sid, ref = found[0]
    axes = turned(np.radians(BASE[kind]))
    q = ref @ axes.T
    floor = ref[:, 1].min() if kind in AFLOAT else geo.ISLANDS[sid][1]
    middle = np.array([(q[:, 0].min() + q[:, 0].max()) / 2, 0, (q[:, 2].min() + q[:, 2].max()) / 2]) @ axes + [0, floor, 0]
    out, seen = [], {}
    for island, p in found:
        yaw, k, move, off = settle(ref, p) if out else (0.0, 1.0, np.zeros(3), 0.0)
        assert off < .03, (kind, island, off)
        seen[island] = seen.get(island, 0) + 1
        out.append(dict(id="%s_%s%d" % (kind, island, seen[island]), kind=kind, island=island, at=middle @ turned(yaw) * k + move, yaw=0.0 if kind in UPRIGHT else np.radians(BASE[kind]) + yaw, scale=float(k)))
    return out


def outline(kind):
    """第一只旧件的三角（局部坐标 (n, 3, 3)）。"""
    row = places(kind)[0]
    return ((raw(kind)[0][1] - row["at"]) @ turned(row["yaw"]).T).reshape(-1, 3, 3)


# ================================================================ 造形类
class Ware(Set):
    """一件旧件的替身。坐标：正面朝 -z、地面 y = 0；with s.sit(...) 可以换进一个歪着、转着、缩着的小坐标系。"""

    def __init__(self, row, bag=None):
        super().__init__(row)
        self.basis, self.origin = turned(row["yaw"]), np.asarray(row["at"], float)
        self.ground = float(row["at"][1]) if row["kind"] in AFLOAT else geo.ISLANDS[row["island"]][1]
        self.bag = bag or plants.Bag(row["island"])
        self.leafy = self.bag.rng
        self.damp = geo.Noise(carpentry.seed(row["island"], "damp"))

    def to(self, p):
        return self.origin + np.asarray(p, float) @ self.basis * self.k

    def way(self, d):
        return np.asarray(d, float) @ self.basis

    @contextmanager
    def sit(self, at=(0, 0, 0), yaw=0.0, x=0.0, z=0.0, k=1.0):
        """换到这样的小坐标系里：原点在 at，先左右歪 z、前后歪 x，再转 yaw。"""
        old = self.basis, self.origin, self.k
        rx, rz = (np.array(m) for m in ([[1, 0, 0], [0, np.cos(x), np.sin(x)], [0, -np.sin(x), np.cos(x)]], [[np.cos(z), np.sin(z), 0], [-np.sin(z), np.cos(z), 0], [0, 0, 1]]))
        self.origin, self.basis, self.k = self.to(at), rz @ rx @ turned(yaw) @ self.basis, self.k * k
        yield self
        self.basis, self.origin, self.k = old

    # ------------------------------------------------ 石头
    def hewn(self, at, size, tint=LIME, yaw=0.0, tilt=(0.0, 0.0), edge=.034, rough=.018, chips=4, step=.24, kind="stone", moss=.45, bend=None):
        """一块凿出来的条石：六个面微微起伏，棱磨圆，崩掉几个角。size 是全长宽高；moss 背阴处长多少苔；bend 把直料弯成楔形、弧形（拱石、压顶）。"""
        half = np.asarray(size, float) / 2
        edge = min(edge, half.min() * .45)
        line = []
        for h in half:
            n = max(2, int(np.ceil(2 * (h - edge) / step)) + 1)
            line.append(np.r_[-h, np.linspace(-(h - edge), h - edge, n), h])
        rows, tris, base = [], [], 0
        for axis in range(3):
            a, b = (axis + 1) % 3, (axis + 2) % 3
            for side in (-1, 1):
                u, v = np.meshgrid(line[a], line[b], indexing="ij")
                p = np.zeros(u.shape + (3,))
                p[..., axis], p[..., a], p[..., b] = side * half[axis], u, v
                r, c = u.shape
                i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing="ij")
                q = (i * c + j).reshape(-1)
                t = np.concatenate([np.stack([q, q + c, q + 1], -1), np.stack([q + 1, q + c, q + c + 1], -1)]) + base
                rows.append(p.reshape(-1, 3))
                tris.append(t if side > 0 else t[:, ::-1])
                base += r * c
        p, t = np.concatenate(rows), np.concatenate(tris)
        p, back = np.unique(np.round(p, 6), axis=0, return_inverse=True)
        t = back.reshape(-1)[t]
        inner = np.clip(p, -(half - edge), half - edge)
        d = p - inner
        p = inner + unit(d) * edge * np.minimum(np.linalg.norm(d, axis=1, keepdims=True) / edge, 1)
        for _ in range(chips):                               # 崩角：斜着一刀，切平
            m = unit(np.sign(self.rng.normal(0, 1, 3)) * self.rng.dirichlet((1.2, 1.2, 1.2)) ** .5)
            lim = (np.abs(m) * half).sum() - self.rng.uniform(.8, 2.1) * edge
            p = p - m * np.maximum(p @ m - lim, 0)[:, None]
        self.count += 1
        lumps = rocks.Lumps((self.id, self.count))
        n = geo.normals(p, t)
        dark = np.clip(.80 + .30 * p[:, 1] / half[1], .55, 1)
        p = p + n * (lumps.at(p, .42) * rough + lumps.at(p + 3, .13) * rough * .45)[:, None]
        p = p if bend is None else bend(p)
        n = geo.normals(p, t)
        a, b = tilt
        m = np.array([[1, 0, 0], [0, np.cos(a), np.sin(a)], [0, -np.sin(a), np.cos(a)]]) @ turned(yaw)
        m = np.array([[np.cos(b), np.sin(b), 0], [-np.sin(b), np.cos(b), 0], [0, 0, 1]]) @ m
        tone = np.asarray(tint, float) * np.exp(self.rng.normal(0, .07)) * np.exp(np.array([1, .1, -1.4]) * self.rng.normal(0, .03))
        worn = np.clip(np.linalg.norm(d, axis=1) / edge, 0, 1)[:, None] * .14 + 1
        self.stone(np.asarray(at, float) + p @ m, n @ m, t, tone * worn, dark, moss, kind)

    def stone(self, p, n, t, tint, ao=1.0, moss=.45, kind="stone"):
        """石料：朝天的、背阴的面上洇一层苔色（和 masonry.py 同一个算法）。"""
        q, up = self.to(p), self.way(n)[:, 1]
        k = self.damp.at(q[:, 0] / 1.7 + q[:, 1] / 2.3, q[:, 2] / 1.7 - q[:, 1] / 3.1) + .5 * self.damp.at(q[:, 0] / .6 + 31, q[:, 2] / .6 + q[:, 1] / .7)
        k = np.clip(k * .9 + up * .35 - .30 + moss * .5, 0, 1) * np.clip(moss * 1.4, 0, .85)
        tint = np.broadcast_to(np.asarray(tint, float), (len(p), 3))
        self.add(kind, p, n, t, tint + (masonry.MOSS * tint.mean(1, keepdims=True) - tint) * k[:, None], None, ao)

    def rock(self, points, key="", level=None):
        """一块天然石头：在这些点的凸包里往里雕，借地面着色器的岩层。"""
        q = self.to(points)
        self.count += 1
        v, t = rocks.carve(q, min(self.ground, q[:, 1].min()), "%s/rock/%s%d" % (self.id, key, self.count), level)
        self.rows.setdefault("land", []).append((v, t))

    def boulder(self, at, size, yaw=0.0, key="", level=None):
        """随手一块石头：半轴 size。"""
        d = unit(self.rng.normal(0, 1, (26, 3)))
        q = np.sign(d) * np.abs(d) ** .8 * np.asarray(size, float)
        self.rock(np.asarray(at, float) + q @ turned(yaw), key, level)

    # ------------------------------------------------ 晶体
    def gem(self, foot, tip, r, tint=(.30, .85, 1.0), sides=6, glow=.25, neck=.70, point=(0, 0)):
        """一根晶柱：六棱、每面宽窄不一，顶上斜着收尖。面面平，棱上亮、根上沉。
        UV 是棱在哪：u 一面里从 -1 到 1，两条棱上正好是 ±1；v 根上 0、肩上 1、尖上 2。着色器照它描棱、照它看见背后那几条棱。"""
        foot, tip = np.asarray(foot, float), np.asarray(tip, float)
        d, long = unit(tip - foot), np.linalg.norm(tip - foot)
        side = unit(np.cross(d, X if abs(d[1]) > .8 else Y))
        far = np.cross(d, side)
        a = (np.arange(sides) + self.rng.uniform(-.17, .17, sides)) / sides * TAU + self.rng.random() * 6
        fat = self.rng.uniform(.86, 1.10, sides)
        ring = lambda q, h: foot + d * np.broadcast_to(h, sides)[:, None] * long + (np.cos(a)[:, None] * side + np.sin(a)[:, None] * far) * (fat * r * q)[:, None]
        shoulder = neck + self.rng.uniform(-.09, .07, sides)
        loops = [ring(.80, 0.0), ring(1.0, .30), ring(.94, shoulder)]
        top = tip + side * r * point[0] + far * r * point[1]
        v, n, c, w = [], [], [], []
        tint = np.asarray(tint, float) * np.exp(self.rng.normal(0, .10, 3) * (.5, .3, .15))
        shade, mark = (.34, .78, 1.0), (np.zeros(sides), .30 / shoulder, np.ones(sides))
        for k in range(sides):
            j = (k + 1) % sides
            for i in range(2):
                q = [loops[i][k], loops[i][j], loops[i + 1][j], loops[i + 1][k]]
                m = unit(np.cross(q[1] - q[0], q[3] - q[0]))
                m = m if m @ (q[0] + q[1] - 2 * (foot + d * ((q[0] - foot) @ d))) > 0 else -m
                v += [q[0], q[1], q[2], q[0], q[2], q[3]]
                n += [m] * 6
                c += [shade[i], shade[i], shade[i + 1], shade[i], shade[i + 1], shade[i + 1]]
                e = [(-1, mark[i][k]), (1, mark[i][j]), (1, mark[i + 1][j]), (-1, mark[i + 1][k])]
                w += [e[0], e[1], e[2], e[0], e[2], e[3]]
            q = [loops[2][k], loops[2][j], top]
            m = unit(np.cross(q[1] - q[0], q[2] - q[0]))
            m = m if m @ (q[0] + q[1] - 2 * (foot + d * ((q[0] - foot) @ d))) > 0 else -m
            half = (q[0] + q[1]) / 2                         # 尖上的面从正中劈开，两条斜棱上的 u 才能都是 ±1
            v += [q[0], half, top, half, q[1], top]
            n += [m] * 6
            c += [1.0, 1.0, 1.25] * 2
            w += [(-1, 1), (0, 1), (-1, 2), (0, 1), (1, 1), (1, 2)]
        v, n, c = np.array(v), np.array(n), np.array(c)
        t = np.arange(len(v)).reshape(-1, 3)
        flip = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * n[t[:, 0]]).sum(1) < 0
        t[flip] = t[flip][:, ::-1]
        self.add("crystal", v, n, t, np.clip(tint * c[:, None], 0, 1.9), None, 1.0, glow * np.clip(c, 0, 1))
        self.rows["crystal"][-1][0]["t"] = w

    # ------------------------------------------------ 草木（叶片借图集，整岛攒在一起）
    def leaves(self, at, out, size, palette="ivy", cells=plants.BROAD, wind=.22, lit=1.0, lay=.6):
        """一把叶簇：at (n, 3)，out 朝外的方向；朝镜头侧过来一点。"""
        at, out = self.to(np.atleast_2d(at)), unit(np.broadcast_to(self.way(out), np.atleast_2d(at).shape))
        rng = self.leafy
        face = unit(out * .8 + EYE * lay + rng.normal(0, .34, at.shape))
        a = unit(np.cross(face, rng.normal(0, 1, at.shape)))
        s = np.broadcast_to(np.asarray(size, float), len(at))[:, None] * self.k * rng.uniform(.78, 1.22, (len(at), 1))
        self.bag.card(at, a * s, np.cross(face, a) * s, cells, unit(out + [0, .5, 0]), palette, np.clip(.70 + .30 * out[:, 1], .5, 1) * lit, wind, foot=.5)

    def creep(self, line, out, size=.20, dense=9.0, palette="ivy", stem=.010, wind=.16, spread=.4):
        """一道贴着爬的藤：细梗，两旁一簇簇叶。out 给每个点朝外的方向（或一个方向）。"""
        c = spine(line, .07)
        out = np.broadcast_to(np.asarray(out, float), np.shape(line)) if np.ndim(out) < 2 else np.asarray(out, float)
        f = np.linspace(0, 1, len(c)) * (len(out) - 1)
        o = unit(np.stack([np.interp(f, np.arange(len(out)), out[:, k]) for k in range(3)], -1))
        long = np.linalg.norm(np.diff(c, axis=0), axis=1).sum()
        if stem:
            self.tube("wood", c[::2], stem, (.55, .50, .40), 5, .16, ends=False)
        n = max(2, int(long * dense))
        k = self.leafy.integers(0, len(c), n)
        d = unit(np.gradient(c, axis=0))[k]
        side = np.cross(d, o[k])
        at = c[k] + side * self.leafy.normal(0, size * spread, (n, 1)) + o[k] * self.leafy.uniform(.02, .06, (n, 1))
        dim = np.where(np.arange(n) % 3 == 0, .62, 1.0)
        for ok in (dim < 1, dim == 1):
            self.leaves(at[ok], o[k][ok], size * (1.15 if ok is not None and dim[ok].mean() < 1 else 1.0), palette, wind=wind, lit=.62 if dim[ok].mean() < 1 else 1.0)

    def coat(self, tri, size, palette="ivy", lit=1.0, out=None):
        """给一层壳（局部坐标的三角）铺满叶片。"""
        w = self.to(tri)
        n = unit(np.cross(w[:, 1] - w[:, 0], w[:, 2] - w[:, 0]))
        if out is not None:
            n = np.where((n * self.way(out)).sum(1, keepdims=True) < 0, -n, n)
        return plants.coat(self.bag, w, n, size * self.k, palette, lit, self.ground)

    def trail(self, at, out, wide, long, palette="ivy", cells=("ivy0", "ivy1", "ivy2"), lean=.05):
        """从沿口垂下来的一挂藤。"""
        at, out = self.to(at), unit(self.way(out) * [1, 0, 1])
        side = np.array([-out[2], 0, out[0]])
        self.bag.hang(at + out * .05 * self.k, side * wide * self.k, (np.array([0, -1., 0]) + out * lean + side * self.leafy.normal(0, .06)) * long * self.k, cells, unit(out + [0, .7, 0]), palette)

    def tufts(self, at, low=.18, high=.36, palette="sedge"):
        """脚边几丛草。"""
        plants.clumps(self.bag, self.to(np.atleast_2d(at)) - [0, .02, 0], low * self.k, high * self.k, palette)

    def thatch(self, at, out, size, palette="straw"):
        """成把翘着的草秆（干草垛、草顶）。"""
        at, out = self.to(at), self.way(out)
        rng, n = self.leafy, len(at)
        up = unit(np.cross(out, rng.normal(0, 1, (n, 3))) + out * .45 + [0, .25, 0])
        right = unit(np.cross(up, unit(out + EYE * .5)))
        s = size * self.k * rng.uniform(.7, 1.25, (n, 1))
        self.bag.card(at, right * s, up * s, ("clump0", "clump1"), unit(out + [0, .4, 0]), palette, rng.uniform(.70, 1.0, n), .10)

    def fern(self, at):
        plants.fern(self.bag, self.to(np.atleast_2d(at)))

    def petals(self, at, look, size, cell="five", palette="pink", wind=.30):
        """一把花头：朝镜头仰着脸。"""
        at = self.to(np.atleast_2d(at))
        rng = self.leafy
        face = unit(np.broadcast_to(self.way(look), at.shape) * .6 + EYE + rng.normal(0, .24, at.shape))
        a = unit(np.cross(face, rng.normal(0, 1, at.shape)))
        s = np.broadcast_to(np.asarray(size, float), len(at))[:, None] * self.k * rng.uniform(.82, 1.18, (len(at), 1))
        self.bag.card(at, a * s, np.cross(face, a) * s, cell, unit(face + [0, .6, 0]), palette, 1, wind, foot=.5)

    def mound(self, at, half, deep, tall, size=.20, palette="shrub", flowers=(), long=None):
        """花箱里鼓起来的一垄密叶：里头一层深绿的底，外面铺叶，花从叶子里探头。flowers：(图集格, 色带, 几朵)。"""
        at, rng = np.asarray(at, float), self.leafy
        along, turn = np.linspace(-1, 1, 11), np.linspace(-.10, np.pi + .10, 11)
        fat = (1 - np.abs(along) ** 6 * .55)[:, None]
        lift = 1 + .22 * self.noise.at(along * 2.6 + 7, np.zeros(11))[:, None]
        p = at + np.stack(np.broadcast_arrays((along * half)[:, None], np.sin(turn)[None] * tall * fat * lift, -np.cos(turn)[None] * deep * fat), -1)
        v, n, t = lattice(p)
        if (n * (v - at)).sum() < 0:
            n, t = -n, t[:, ::-1]
        self.bag.bark(self.to(v), t, self.way(n), v[:, [0, 1]] / 1.6, np.full(len(v), .5), (.15, .34, .09))
        self.coat(v[t], size * 1.15, palette, .82)
        self.coat(v[t], size, palette)
        for cell, tone, many in flowers:
            a, b = rng.uniform(-.92, .92, many), rng.uniform(.30, np.pi - .25, many)
            d = np.stack([rng.normal(0, .25, many), np.sin(b), -np.cos(b)], -1)
            f = np.interp(a, along, (fat * lift)[:, 0])
            head = at + np.stack([a * half, np.sin(b) * tall * f, -np.cos(b) * deep * np.interp(a, along, fat[:, 0])], -1) + unit(d) * rng.uniform(.05, .12, (many, 1))
            self.petals(head, unit(d), .20 if long is None else long, cell, tone)

    # ------------------------------------------------ 常用零件
    def sandbag(self, at, size=(.62, .20, .44), yaw=0.0, tint=(.50, .40, .25), tilt=(0.0, 0.0), sag=.0):
        """一只沙袋：扁圆角的枕头，两头扎口的耳朵，一道缝线。"""
        a, b, c = np.asarray(size, float) / 2
        tone = np.asarray(tint, float) / CANVAS * np.exp(self.rng.normal(0, .09))
        with self.sit(at, yaw, tilt[0], tilt[1]):
            f, t = np.meshgrid(np.linspace(1e-6, np.pi - 1e-6, 10), np.arange(17) / 16 * TAU, indexing="ij")
            bend = lambda q, e: np.sign(q) * np.abs(q) ** e
            q = np.stack([bend(np.cos(f), .62), bend(np.sin(f), .55) * bend(np.sin(t), .85), bend(np.sin(f), .55) * bend(np.cos(t), .62)], -1)
            w = np.arange(17) % 16 / 16 * TAU
            dent = self.noise.at(q[..., 0] * 1.9 + self.count * 7, np.cos(w)[None] * 1.4 + np.sin(w)[None] * .9)
            p = q * (a, b, c) * (1 + .07 * dent)[..., None]
            p[..., 1] -= sag * (1 - q[..., 0] ** 2)
            self.count += 1
            fold = .5 + .5 * np.cos(np.arctan2(q[..., 1], q[..., 2]) * 11) * np.clip((np.abs(q[..., 0]) - .72) / .28, 0, 1)
            self.face("cloth", p, tone * (.90 + .12 * dent + .10 * fold)[..., None], np.stack([p[..., 0], p[..., 2] + p[..., 1]], -1), np.clip(.70 + .34 * q[..., 1] - .22 * (fold < .3), .4, 1), wrap=True)
            for e in (-1, 1):                                # 扎口外头翻开的一撮布
                u, r = np.meshgrid(np.linspace(0, 1, 3), np.arange(11) / 10 * TAU, indexing="ij")
                k = (.20 + .62 * u) * (1 + .22 * np.cos(r * 4) * u)
                self.face("cloth", np.stack([e * (a * .97 + u * a * .16), np.sin(r) * k * b * .9 - b * .06, np.cos(r) * k * c * .50], -1), tone * .92, np.stack([u * .2, r * .1], -1), .85, out=np.stack([0 * r, np.sin(r), np.cos(r)], -1), wrap=True)
                self.tube("wood", [(e * a * .985, np.sin(r) * b * .30 - b * .05, np.cos(r) * c * .22) for r in np.arange(8) / 8 * TAU], .013, carpentry.TONE["rope"], 4, .07, loop=True)

    def throw(self, at, w, d, drop, tint, yaw=0.0, slack=.02, stripe=None, sag=.0, seams=True):
        """搭在箱顶上的一块布：顶上微微坠着，四边垂下来起褶，四角尖尖地耷拉着。w、d 是箱顶大小，drop 垂多长。"""
        line = lambda h: np.r_[np.linspace(-h - drop, -h, 5)[:-1], np.linspace(-h, h, max(6, int(h / .055)) + 1), np.linspace(h, h + drop, 5)[1:]]
        u, v = np.meshgrid(line(w / 2), line(d / 2), indexing="ij")
        over = np.maximum(np.stack([np.abs(u) - w / 2, np.abs(v) - d / 2], -1), 0)
        fall = np.hypot(over[..., 0], over[..., 1])
        turn = np.arctan2(over[..., 1], over[..., 0])        # 角上的布绕着箱角垂成一个尖褶
        crease = np.sin(2 * turn) ** 2
        run = np.where(over[..., 0] > over[..., 1], v, u)
        ripple = np.cos(run * 15 + self.count * 2.3) * np.clip(fall / drop, 0, 1) * (1 - crease)
        push = np.where(fall > 0, .012 + .030 * np.clip(fall / drop, 0, 1) * (1 + ripple * .9) + fall * .20 * crease ** 2, 0)
        x = np.clip(u, -w / 2, w / 2) + np.sign(u) * push * np.cos(turn)
        z = np.clip(v, -d / 2, d / 2) + np.sign(v) * push * np.sin(turn)
        y = slack - fall * (1 + .05 * ripple) + .010 * self.noise.at(u * 4 + self.count, v * 4) - sag * np.clip(1 - (u / w * 2) ** 2, 0, 1) * np.clip(1 - (v / d * 2) ** 2, 0, 1)
        self.count += 1
        edge = np.minimum(w / 2 + drop - np.abs(u), d / 2 + drop - np.abs(v))
        color = np.broadcast_to(np.asarray(tint, float), u.shape + (3,)) / CANVAS * (.92 + .10 * ripple)[..., None]
        if stripe is not None:
            color = np.where(((edge > .05) & (edge < .11))[..., None], np.asarray(stripe, float) / CANVAS, color)
        with self.sit(at, yaw):
            self.sheet(np.stack([x, y, z], -1), color, .016, ao=np.clip(.90 + .12 * ripple - .25 * np.clip(fall / drop, 0, 1), .4, 1), up=Y)

    def bolt(self, at, look, r=.035, tint=IRON * 1.7):
        self.stud(at, look, r, tint)

    def strap(self, a, b, out, wide=.09, thick=.014, tint=IRON * 1.5, nails=2):
        """两点之间一条扁铁，钉头两三颗。out 是朝外的方向。"""
        a, b, out = np.asarray(a, float), np.asarray(b, float), unit(np.asarray(out, float))
        along = unit(b - a)
        across = np.cross(along, out)
        self.plank((a + b) / 2 + out * thick / 2, (np.linalg.norm(b - a), thick, wide), kind="brass", tint=tint, axes=np.stack([along, out, across]), warp=.001)
        for k in np.linspace(.12, .88, nails):
            self.stud(a + (b - a) * k + out * thick, out, wide * .26, tint * 1.15)

    def panel(self, at, look, w, h, tint, kind="fruit", thick=.02, yaw_up=Y):
        """贴在面上的一块平板。"""
        look = unit(np.asarray(look, float))
        side = unit(np.cross(yaw_up, look))
        self.plank(np.asarray(at, float), (w, h, thick), kind=kind, tint=tint, axes=np.stack([side, np.cross(look, side), look]), warp=.001)

    def shell(self, kind, p, n, t, tint, ao=1.0, glow=0.0):
        self.add(kind, p, n, t, tint, None, ao, glow)

    def gather(self):
        """收成 {材质: [(顶点, 三角)]}。"""
        for kind, pile in self.piles.items():
            self.rows.setdefault(kind, []).extend((v, t) for v, t, _ in pile.rows)
        self.piles = {}
        return self.rows


# ================================================================ 融合体
def melt(a, b, k):
    """两团平滑地并在一起（隐函数取小，k 是过渡的宽度）。"""
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def egg(p, at, size, axes=None):
    q = (p - np.asarray(at, float)) @ (np.eye(3) if axes is None else np.asarray(axes, float).T)
    size = np.asarray(size, float)
    k0, k1 = np.linalg.norm(q / size, axis=-1), np.linalg.norm(q / size ** 2, axis=-1)
    return k0 * (k0 - 1) / np.maximum(k1, 1e-9)


def capsule(p, a, b, ra, rb):
    a, b = np.asarray(a, float), np.asarray(b, float)
    h = np.clip((p - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(p - a - h[..., None] * (b - a), axis=-1) - (ra + (rb - ra) * h)


def cast(field, low, high, cell):
    """隐函数（负的在里面）→ 顶点、法线、三角、遮蔽。每个变号的格子里放一个点，再顺着梯度贴回面上。"""
    low, high = np.asarray(low, float), np.asarray(high, float)
    n = np.ceil((high - low) / cell).astype(int) + 1
    axes = [low[k] + np.arange(n[k]) * cell for k in range(3)]
    g = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
    f = np.stack([field(g[i]) for i in range(n[0])])
    inside = f < 0
    total, count = np.zeros(tuple(n - 1) + (3,)), np.zeros(tuple(n - 1))
    corner = np.array([(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)])
    cut = lambda o: tuple(slice(o[k], n[k] - 1 + o[k]) for k in range(3))
    for a in range(8):
        for b in range(a + 1, 8):
            if np.abs(corner[a] - corner[b]).sum() != 1:
                continue
            fa, fb = f[cut(corner[a])], f[cut(corner[b])]
            cross = (fa < 0) != (fb < 0)
            w = np.where(cross, fa / np.where(cross, fa - fb, 1), 0)
            total += np.where(cross[..., None], corner[a] + (corner[b] - corner[a]) * w[..., None], 0)
            count += cross
    live = count > 0
    where = np.full(tuple(n - 1), -1)
    where[live] = np.arange(live.sum())
    p = low + (np.argwhere(live) + total[live] / count[live][:, None]) * cell
    quads = []
    for k in range(3):
        a, b = (k + 1) % 3, (k + 2) % 3
        s0, s1 = [slice(None)] * 3, [slice(None)] * 3
        s0[k], s1[k] = slice(0, n[k] - 1), slice(1, n[k])
        i0, i1 = inside[tuple(s0)], inside[tuple(s1)]
        e = np.argwhere(i0 != i1)
        e = e[(e[:, a] > 0) & (e[:, a] < n[a] - 1) & (e[:, b] > 0) & (e[:, b] < n[b] - 1)]
        c = []
        for da, db in ((-1, -1), (0, -1), (0, 0), (-1, 0)):
            q = e.copy()
            q[:, a] += da
            q[:, b] += db
            c.append(where[q[:, 0], q[:, 1], q[:, 2]])
        c = np.stack(c, -1)
        c[i1[e[:, 0], e[:, 1], e[:, 2]]] = c[i1[e[:, 0], e[:, 1], e[:, 2]]][:, ::-1]
        quads.append(c)
    q = np.concatenate(quads)
    q = q[(q >= 0).all(1)]
    h = cell * .5
    slope = lambda p: np.stack([field(p + e) - field(p - e) for e in np.eye(3) * h], -1) / (2 * h)
    for _ in range(3):
        d = slope(p)
        p = p - d * (field(p) / np.maximum((d ** 2).sum(1), .05))[:, None].clip(-cell, cell)
    m = unit(slope(p))
    # 每个四边形按短的那条对角线劈开
    short = np.linalg.norm(p[q[:, 0]] - p[q[:, 2]], axis=1) < np.linalg.norm(p[q[:, 1]] - p[q[:, 3]], axis=1)
    t = np.concatenate([np.where(short[:, None], q[:, [0, 1, 2]], q[:, [0, 1, 3]]), np.where(short[:, None], q[:, [0, 2, 3]], q[:, [1, 2, 3]])])
    good = np.linalg.norm(np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]), axis=1) > 1e-10
    t = t[good]
    if (np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]) * m[t[:, 0]]).sum() < 0:
        t = t[:, ::-1]
    ao = np.ones(len(p))
    for far, much in ((cell * 2.5, .35), (cell * 7, .40)):
        ao -= much * np.clip(1 - field(p + m * far) / far, 0, 1)
    return p, m, t, np.clip(ao, .25, 1)


def hull(points):
    """凸包的三角（朝外）。"""
    h = ConvexHull(points)
    tri = np.asarray(points)[h.simplices]
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    return np.where((n * h.equations[:, :3]).sum(1)[:, None, None] < 0, tri[:, ::-1], tri)


if __name__ == "__main__":
    for kind in sys.argv[1:] or BASE:
        for row in places(kind):
            print("%-20s (%.2f, %.2f, %.2f) 转 %.1f° × %.3f" % (row["id"], *row["at"], np.degrees(row["yaw"]), row["scale"]))
