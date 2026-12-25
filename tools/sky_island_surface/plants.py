"""植被网格：树冠、树干、灌木、花、蕨、庄稼、荷叶、披草、垂藤。全部用 leaves.py 的图集拼叶簇卡片。

位置照旧：树长在原来的树干（有碰撞）上，灌木长在原来的灌木位，庄稼只种在原来的田里；其余只有软的花草，不挡路也不挡子弹。
输出 out/mesh/plants_<岛>_<格>.bytes（子网格 0 = 叶片、1 = 树皮），按 34 m 分格，看不见的格不画；out/palette.png 是色带。
顶点：法线 w = 遮蔽；颜色 r = 单片色差、g = 随风幅度、b = 风的相位、a = 色带号 / 255。
用法：python -X utf8 plants.py [岛…]
"""
import functools
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
import shapely.geometry as sg
from PIL import Image
from shapely.ops import unary_union

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import leaves  # noqa: E402
import lifeparts  # noqa: E402
import rootwork  # noqa: E402
from terrain import seed  # noqa: E402

EYE = np.array([.287, .819, -.497])          # 指向镜头（俯仰 55°、偏航 330°，官方镜头不转）
EAST = np.array([.866, 0, .5])               # 画面里的右
CELL = 34.0

# 色带：叶暗、叶亮、花暗、花亮
PALETTE = {
    "fresh": ("#33501c", "#a9c052", "#b0657c", "#ffdce4"), "deep": ("#223c1e", "#769a42", "#b0657c", "#ffdce4"),
    "olive": ("#39431f", "#a5a854", "#b0657c", "#ffdce4"), "gold": ("#8c5a17", "#f3c650", "#b0657c", "#ffdce4"),
    "cherry": ("#3c4a22", "#9dab52", "#b9637f", "#ffe3ea"), "willow": ("#2d4a22", "#a9c263", "#b0657c", "#ffdce4"),
    "shrub": ("#284220", "#87a648", "#b0657c", "#ffdce4"), "fern": ("#264a25", "#91bd58", "#b0657c", "#ffdce4"),
    "ivy": ("#29431f", "#94ae4e", "#7d64b8", "#e4d6ff"), "sedge": ("#33491d", "#8ea548", "#a98440", "#e6cf92"),
    "wheat": ("#5d6d24", "#c9c15a", "#a8842f", "#f7dc86"), "barley": ("#3f5a1f", "#93ad48", "#8a9440", "#cfcb84"),
    "daisy": ("#33501c", "#90ab4c", "#b9bfc4", "#ffffff"), "lavender": ("#43583a", "#8aa06c", "#6b4a8e", "#c6a8e8"),
    "poppy": ("#1f2414", "#93ab50", "#7e170f", "#f6522c"), "blue": ("#2f5026", "#86aa50", "#2f55a8", "#9cc8ff"),
    "yellow": ("#3c561e", "#a0b549", "#b07708", "#ffe25a"), "pink": ("#3a5524", "#93ab50", "#b2466f", "#ffb3cd"),
    "puff": ("#4a5c26", "#a8b45a", "#a9a08c", "#fdf6e2"), "wisteria": ("#2f4a22", "#93ad50", "#5a4596", "#cdb6f6"),
    "lily": ("#1f4a30", "#6f9f58", "#c77e9c", "#fff0f4"), "cabbage": ("#3c6231", "#a6cc6c", "#cfe0a6", "#f4f8dc"),
    "rust": ("#5a2f16", "#d98a3a", "#b0657c", "#ffdce4"), "moss": ("#33471d", "#93a748", "#b0657c", "#ffdce4"),
    "bark": ("#ffffff", "#ffffff", "#ffffff", "#ffffff"), "clover": ("#2a461b", "#7c9c3e", "#b0657c", "#ffdce4"),
    "straw": ("#6f5423", "#e0c272", "#a8842f", "#f7dc86"),
}
INDEX = {n: i for i, n in enumerate(PALETTE)}

# 每座岛：树叶（材质 → 图集格、色带）、草地里的花、林下、边缘垂藤
BROAD, SLIM, FAN, BLOOM = ("broad0", "broad1", "broad2", "broad3"), ("slim0", "slim1"), ("fan0", "fan1"), ("bloom0", "bloom1", "bloom2")
TREES = {"Leaf": (BROAD, "fresh"), "LeafLight": (BROAD, "fresh"), "LeafGold": (FAN, "gold"), "Blossom": (BLOOM, "cherry"), "Forest": (BROAD, "deep")}
THEME = {
    "A": dict(leaf=(BROAD, "fresh"), flowers=(("daisy", "daisy", 3), ("five", "yellow", 2), ("spike", "lavender", 1)), vine="ivy"),
    "B": dict(leaf=(BROAD, "fresh"), flowers=(("daisy", "daisy", 2), ("poppy", "poppy", 2), ("spike", "lavender", 2), ("five", "pink", 2)), vine="wisteria"),
    "C": dict(leaf=(BROAD, "olive"), flowers=(("poppy", "poppy", 3), ("five", "blue", 2), ("daisy", "daisy", 2)), vine="ivy"),
    "D": dict(leaf=(BROAD, "deep"), flowers=(("bell", "blue", 4), ("clover", "clover", 2), ("five", "daisy", 1)), vine="ivy"),
    "E": dict(leaf=(SLIM, "willow"), flowers=(("puff", "puff", 3), ("reed1", "sedge", 3), ("five", "yellow", 1)), vine="ivy"),
    "F": dict(leaf=(SLIM, "willow"), flowers=(("spike", "lavender", 3), ("clover", "clover", 2), ("five", "pink", 1)), vine="wisteria"),
    "G": dict(leaf=(BROAD, "olive"), flowers=(("five", "blue", 3), ("daisy", "daisy", 2), ("puff", "puff", 1)), vine="ivy"),
    "H": dict(leaf=(BROAD, "deep"), flowers=(("daisy", "daisy", 3), ("puff", "puff", 2), ("spike", "lavender", 2)), vine="ivy"),
    "S1": dict(leaf=(FAN, "gold"), flowers=(("five", "yellow", 2), ("clover", "clover", 2), ("bell", "blue", 1)), vine="ivy"),
    "S2": dict(leaf=(BROAD, "fresh"), flowers=(("five", "pink", 3), ("daisy", "daisy", 2)), vine="wisteria"),
    "S3": dict(leaf=(BROAD, "deep"), flowers=(("bell", "blue", 3), ("clover", "clover", 2)), vine="ivy"),
    "S4": dict(leaf=(BROAD, "olive"), flowers=(("puff", "puff", 3), ("five", "blue", 2)), vine="ivy"),
}


def rgb(code):
    return [int(code[i:i + 2], 16) for i in (1, 3, 5)]


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


class Bag:
    """攒卡片与树皮，最后按格子切开写盘。"""

    def __init__(self, sid):
        self.sid = sid
        x, self.ground, z, w, d = geo.ISLANDS[sid]
        self.cards, self.solid = [], []
        self.rng = np.random.default_rng(seed(sid, "plants"))

    def card(self, at, right, up, cell, normal, palette, ao=1.0, wind=.5, hue=None, foot=0.0, puff=None):
        """一批四边形。at (n,3) 是底边中点（foot=0）或中心（foot=.5）；right、up 是整条边的向量；normal 是着色法线。
        puff：叶团中心，四角的法线从那里发散，树冠才是一团而不是一片片纸。"""
        at = np.atleast_2d(np.asarray(at, float))
        n = len(at)
        if not n:
            return
        right, up, normal = (np.broadcast_to(np.asarray(v, float), (n, 3)) for v in (right, up, normal))
        ao, wind = (np.broadcast_to(np.asarray(v, float), n) for v in (ao, wind))
        hue = self.rng.random(n) if hue is None else np.broadcast_to(hue, n)
        names = [cell] * n if isinstance(cell, str) else [cell[i] for i in self.rng.integers(0, len(cell), n)]
        box = np.array([leaves.uv(c) for c in names])
        flip = self.rng.random(n) < .5
        u0, u1 = np.where(flip, box[:, 2], box[:, 0]), np.where(flip, box[:, 0], box[:, 2])
        corner = ((-.5, 0), (.5, 0), (.5, 1), (-.5, 1))
        p = np.stack([at + right * a + up * (b - foot) for a, b in corner], 1)
        t = np.stack([np.stack([np.where(a < 0, u0, u1), np.where(b < .5, box[:, 1], box[:, 3])], -1) for a, b in corner], 1)
        nor = np.repeat(unit(normal)[:, None], 4, 1)
        if puff is not None:
            nor = unit(nor * .75 + unit(p - np.asarray(puff, float).reshape(-1, 1, 3)) * .8)
        lift = np.array([.0, .0, 1.0, 1.0]) if foot < .25 else np.ones(4)
        c = np.stack([np.repeat(hue[:, None], 4, 1), wind[:, None] * lift, np.repeat(self.rng.random(n)[:, None], 4, 1),
                      np.full((n, 4), INDEX[palette] / 255)], -1)
        shade = np.repeat(ao[:, None], 4, 1) * np.where(lift > 0, 1, .55)
        self.cards.append((at, p, nor, c, t, shade))

    def bark(self, p, t, n, uv, ao, tint=(.5, .5, .5)):
        """树皮。tint：顶点色调的一半（.5 = 不变），苔往上爬靠它。"""
        self.solid.append((p, t, n, uv, ao, np.broadcast_to(np.asarray(tint, float), (len(p), 3))))

    def write(self, tag=""):
        """tag：文件名里格号前面的一截（restock.py 的小件叶片是 ware_），各写各的、各清各的。"""
        x, _, z, w, d = geo.ISLANDS[self.sid]
        at, p, n, c, t, shade = (np.concatenate(k) for k in zip(*self.cards))
        key = np.stack([np.floor((at[:, 0] - x) / CELL + .5), np.floor((at[:, 2] - z) / CELL + .5)], -1).astype(int)
        solids = {}
        for q in self.solid:
            mid = q[0].mean(0)
            solids.setdefault((int(np.floor((mid[0] - x) / CELL + .5)), int(np.floor((mid[2] - z) / CELL + .5))), []).append(q)
        total = [0, 0, 0]
        for old in (geo.OUT / "mesh").glob("plants_%s_%s[0-9][0-9].bytes" % (self.sid, tag)):
            old.unlink()
        for cell in sorted({tuple(k) for k in key} | set(solids)):
            pick = np.nonzero((key == cell).all(1))[0]
            pick = pick[np.argsort(p[pick, :, 1].mean(1))[::-1]]         # 高的先画，低的被深度挡掉
            m = len(pick)
            v = geo.pack(p[pick].reshape(-1, 3), n[pick].reshape(-1, 3), c[pick].reshape(-1, 4), t[pick].reshape(-1, 2), shade[pick].reshape(-1)) if m else np.zeros(0, geo.VERTEX)
            base = np.arange(m)[:, None] * 4
            leaf = np.concatenate([base + [0, 2, 1], base + [0, 3, 2]], 1).reshape(-1, 3) if m else np.zeros((0, 3), int)
            tree, tri = [], []
            count = len(v)
            for q, r, s, uv, ao, tint in solids.get(cell, []):
                tree.append(geo.pack(q, s, np.concatenate([tint, np.zeros((len(q), 1))], 1), uv, ao))
                tri.append(np.asarray(r) + count)
                count += len(q)
            v = np.concatenate([v] + tree)
            size = geo.save("plants_%s_%s%d%d" % (self.sid, tag, cell[0] + 3, cell[1] + 3), v, [leaf, np.concatenate(tri) if tri else np.zeros((0, 3), int)])
            total[0] += 1
            total[1] += size[0]
            total[2] += size[1]
        return total


# ---------------------------------------------------------------- 取原来的位置
def blobs(sid):
    """原来的叶团：中心、半径、材质。"""
    ground, out = geo.ISLANDS[sid][1], []
    for mat in ("Leaf", "LeafLight", "Blossom", "LeafGold"):
        name = "VIS_%s_%s" % (sid, mat)
        if name not in geo.index():
            continue
        m = geo.load(name)
        label, count = geo.parts(m)
        low, high, tris = geo.boxes(m, label, count)
        size = high - low
        for k in np.nonzero((size.min(1) > 1.1) & (low[:, 1] > ground + 1.6) & (tris == 88))[0]:
            out.append(((low[k] + high[k]) / 2, size[k] / 2, mat))
    return out


def trunks(sid):
    """原来的树干与横梁、板根：每件的三角、包围盒。"""
    out = []
    m = geo.load("VIS_%s_Wood" % sid)
    label, count = geo.parts(m)
    low, high, tris = geo.boxes(m, label, count)
    size = high - low
    wide = np.maximum(size[:, 0], size[:, 2])
    upright = (tris == 60) & (size[:, 1] > 3) & (wide < 5)
    extra = ((tris == 72) & (wide > 8)) | ((tris == 32) & (size.max(1) > 2)) | ((tris == 36) & (size.max(1) > 8)) if sid == "D" else np.zeros(count, bool)
    life = lifeparts.owned(sid, "Wood", m)                  # 路牌的杆、柴棚的柱子不是树
    for k in np.nonzero(upright | extra)[0]:
        if life[label == k].all():
            continue
        tri = m["v"][m["t"][label == k]]
        if len(tri) != 32 or rings(tri):                    # 同样三十二个三角的还有柴垛里的粗圆木，那是木工的活
            out.append((bool(upright[k]), tri, low[k], high[k]))
    return out


def rootlets(sid):
    """小树脚下的旧根：每棵五条，从干心斜着下到地里。给每条的（圆心, 半径），粗的一头在前。悬根林的大板根在 trunks() 里。"""
    if sid == "D":
        return []
    ground, m, out = geo.ISLANDS[sid][1], geo.load("VIS_%s_Wood" % sid), []
    feet = np.array([[(w[2][0] + w[3][0]) / 2, (w[2][2] + w[3][2]) / 2] for w in trunks(sid) if w[0]])
    life = lifeparts.owned(sid, "Wood", m)
    for t, v in geo.prims(m):
        if (len(t), len(v)) != (32, 18) or life[t[0]] or v[:, 1].min() > ground + .5 or not len(feet):
            continue
        q = rings(m["v"][m["t"][t]])
        if q and np.linalg.norm(feet - q[0][0][[0, 2]], axis=1).min() < .6:
            out.append(q)
    return out


def tube(points, radius, sides=9, ao=None, twist=0.0):
    """沿折线扫出的圆柱（树干、枝）。"""
    points, radius = np.asarray(points, float), np.asarray(radius, float)
    n = len(points)
    along = unit(np.gradient(points, axis=0))
    side = unit(np.cross(along, np.where(np.abs(along[:, 1:2]) > .9, [[1., 0, 0]], [[0, 1., 0]])))
    for i in range(1, n):                       # 顺着上一圈的朝向走，不扭
        s = side[i - 1] - along[i] * (side[i - 1] @ along[i])
        side[i] = s / np.linalg.norm(s)
    other = np.cross(along, side)
    a = np.arange(sides + 1) / sides * 2 * np.pi
    out = np.cos(a)[None, :, None] * side[:, None] + np.sin(a)[None, :, None] * other[:, None]
    p = points[:, None] + out * radius.reshape(n, -1)[:, :, None]
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))])
    round_ = max(1, round(2 * np.pi * float(np.median(radius)) / 1.6))
    uv = np.stack([np.repeat((a / (2 * np.pi) * round_)[None], n, 0), np.repeat((run / 2.6)[:, None], sides + 1, 1)], -1)
    i, j = np.meshgrid(np.arange(n - 1), np.arange(sides), indexing="ij")
    q = (i * (sides + 1) + j).reshape(-1)
    t = np.concatenate([np.stack([q, q + 1, q + sides + 1], -1), np.stack([q + 1, q + sides + 2, q + sides + 1], -1)])
    p = p.reshape(-1, 3)
    nor = geo.normals(p, t)
    if (nor * out.reshape(-1, 3)).sum() < 0:
        t, nor = t[:, ::-1], -nor
    shade = np.broadcast_to((np.ones(n) if ao is None else np.asarray(ao, float)).reshape(n, -1), (n, sides + 1)).reshape(-1)
    return p, t, nor, uv.reshape(-1, 2), shade


def section(tri, y):
    """一件东西在某个高度的水平截面：中心、七十二个方位上离中心多远。"""
    low, high = tri[..., 1].min(1), tri[..., 1].max(1)
    p = []
    for q in tri[(low < y) & (high > y)]:
        for i in range(3):
            u, v = q[i], q[(i + 1) % 3]
            if (u[1] <= y) != (v[1] <= y):
                p.append((u + (v - u) * (y - u[1]) / (v[1] - u[1]))[[0, 2]])
    p = np.array(p)
    c = (p.min(0) + p.max(0)) / 2
    w = np.arange(72) / 72 * 2 * np.pi
    d = np.stack([np.cos(w), np.sin(w)], -1)
    # 旧件是十边柱：用支撑线围出凸轮廓，再往每个方位量
    reach = ((p - c) @ d.T).max(0)
    turn = d @ d.T
    return c, np.where(turn > .05, reach[None] / np.maximum(turn, .05), 1e9).min(1)


def shaft(tri, y):
    """旧树干逐层的中心与轮廓，按离地高度 y 取（两头照最近一层）。"""
    v = tri.reshape(-1, 3)
    low, high = v[:, 1].min(), v[:, 1].max()
    at = np.linspace(low + min(.5, (high - low) * .1), high - min(.6, (high - low) * .1), 6)
    rows = [section(tri, h) for h in at]
    centre, ring = np.array([r[0] for r in rows]), np.array([r[1] for r in rows])
    slope = np.polyfit(at, centre, 1)                       # 旧件是直的：中心连成一条线，两头照着延
    h = low + np.asarray(y, float)
    line = np.stack([slope[0, 0] * h + slope[1, 0], h, slope[0, 1] * h + slope[1, 1]], -1)
    f = np.interp(h, at, np.arange(len(at)))
    i = np.floor(f).astype(int).clip(0, len(at) - 2)
    return line, ring[i] + (ring[i + 1] - ring[i]) * (f - i)[:, None]


def stem(bag, a, b, r0, r1, tri):
    """一根树干：根脊往外爬开，脚踝高就贴进土里；往上有棱有沟、微微拧着；背阴的一侧、靠地的一截长苔。
    碰撞还是原来那根柱子，所以粗细、歪斜、扁圆逐层照旧件来，伸到柱子外面的只有贴地的根。大树再缠一两条爬藤，根脊之间长蕨。"""
    rng, length = bag.rng, float(np.linalg.norm(b - a))
    big = float(np.clip((r0 - .3) / 1.4, 0, 1))
    sides, step = int(14 + 26 * big), .55 + .45 * big
    y = np.concatenate([[-.25, 0, .09, .19, .32, .50, .76, 1.12], np.arange(1.12 + step, length - step * .4, step), length + np.array([0, .12, .16]) * (1 + 2 * big)])
    ang = np.arange(sides + 1) / sides * 2 * np.pi
    u = ang[None] + rng.uniform(-1, 1) * .06 * y[:, None]
    # 根脊：几条，粗细长短不一
    count = int(rng.integers(6, 9) if big > .5 else rng.integers(4, 6))
    ridge = np.zeros((len(y), sides + 1))
    for m in (np.arange(count) + rng.uniform(-.3, .3, count)) / count * 2 * np.pi:
        gap = (u - m + np.pi) % (2 * np.pi) - np.pi
        ridge = np.maximum(ridge, rng.uniform(.55, 1) * np.exp(-(gap / rng.uniform(.17, .30)) ** 2))
    flute = np.zeros_like(ridge)
    for k, amp, turn in ((2, .040, .25), (3, .045, .33), (5, .034, -.45), (8, .022, .60), (13, .012, -.9)):
        flute += amp * rng.uniform(.6, 1.1) * np.sin(k * u + rng.random() * 6.28 + turn * y[:, None])
    flute[:, -1], ridge[:, -1] = flute[:, 0], ridge[:, 0]
    up = np.maximum(y, 0)[:, None]
    line, ring = shaft(tri, y)
    along = unit(line[-1] - line[0])
    side = unit(np.cross(along, [1., 0, 0] if abs(along[1]) > .9 else [0, 1., 0]))
    facing = np.cos(ang)[:, None] * side + np.sin(ang)[:, None] * np.cross(along, side)       # tube() 第一圈的朝向
    k = np.arctan2(facing[:, 2], facing[:, 0]) / (2 * np.pi) * 72 % 72
    k0 = k.astype(int)
    body = (ring[:, k0 % 72] * (1 - k + k0) + ring[:, (k0 + 1) % 72] * (k - k0)) * .94
    lump = (.035 * np.sin(y * 1.3 + rng.random() * 6) + .03 * np.sin(y * 2.9 + rng.random() * 6))[:, None] * np.minimum(up / 1.5, 1)
    rad = body * (1.0 + flute + lump + (.13 * ridge - .04) * np.exp(-up / (1.0 + 2.6 * big))) + (.20 + .26 * big) * (ridge + .16) * np.exp(-up / (.21 + .12 * big))
    rad[-2:] *= [[.62], [.04]]                                # 顶上收口：树冠让开镜头时看得见
    sway = (.03 + .10 * big) * np.clip((up - 1.8) / 2.5, 0, 1) * np.sin(up * (6.28 / max(length, 4)) + rng.random() * 6)
    line = line + sway * np.array([np.cos(q := rng.random() * 6.28), 0, np.sin(q)])
    fold = np.clip(1 + (flute + .06 * ridge) * 6 - .06, .55, 1)
    shade = fold * (.52 + .48 * np.minimum(up / (.7 + big), 1)) * (1 - .30 * (1 - ridge) * np.exp(-up / .45))
    # 苔：靠地的一截最多，成片往上爬，根脊顶上更厚
    grow = geo.Noise(seed(bag.sid, "trunk", round(a[0], 1), round(a[2], 1)), 6)
    moss = np.clip(1.15 - up / (.9 + 2.6 * big) + .75 * grow.at(ang[None] / (2 * np.pi) * 6, y[:, None] * .55) + .25 * ridge * np.exp(-up / .6), 0, 1)
    moss[:, -1] = moss[:, 0]
    tint = .5 + (np.array([.335, .470, .215]) - .5) * (moss * (.9 if bag.sid in ("D", "S3", "F") else .55))[..., None]
    mesh = tube(line, rad, sides, shade)
    bag.bark(*mesh, tint.reshape(-1, 3))
    if big < .5:
        return
    # 爬藤：从根边起步，绕着往上爬，越高越稀；只爬镜头看得见的几面
    p, n = mesh[0].reshape(len(y), sides + 1, 3), mesh[2].reshape(len(y), sides + 1, 3)
    front = np.arctan2(EYE[2], EYE[0])
    base = np.arctan2(p[2, :, 2] - a[2], p[2, :, 0] - a[0])
    for _ in range(int(rng.integers(3, 5))):
        at_ang, h, reach = front + rng.uniform(-1.25, 1.25), .05, rng.uniform(3.0, 7.5)
        drift = rng.uniform(-.35, .35)
        while h < min(reach, length * .7):
            i = int(np.clip(np.searchsorted(y, h), 1, len(y) - 1))
            f = (h - y[i - 1]) / (y[i] - y[i - 1])
            for _ in range(3 if rng.random() < 1.15 - h / reach else 1):
                j = int(np.argmin(np.abs((base - at_ang - rng.normal(0, .14 + .05 * h / reach) + np.pi) % (2 * np.pi) - np.pi)))
                q, d = p[i - 1, j] * (1 - f) + p[i, j] * f, unit(n[i, j])
                face = unit(d * .9 + EYE * .5 + rng.normal(0, .30, 3))
                e = unit(np.cross(face, rng.normal(0, 1, 3)))
                s = rng.uniform(.30, .52)
                bag.card(q + d * rng.uniform(.03, .12), e * s, np.cross(face, e) * s, BROAD, unit(d + [0, .5, 0]), "ivy", rng.uniform(.6, 1.0), .12, foot=.5)
            h += rng.uniform(.10, .20)
            at_ang += drift * .12 + rng.normal(0, .06)
    w = rng.random(34) * 6.2832
    q = np.stack([np.cos(w), np.zeros(34), np.sin(w)], -1)
    at = np.array([a[0], bag.ground, a[2]]) + q * (r0 * 1.08 + rng.uniform(.12, .75, (34, 1)))
    at = at[bag.field("clear", at) > -.4] if "clear" in bag.fields else at
    fern(bag, at[:9] - [0, .02, 0])
    clumps(bag, at[9:26], .26, .52, "fern")
    e = ring_of(rng, len(at[26:]))
    s = rng.uniform(.5, .95, (len(e), 1))
    bag.card(at[26:] + [0, .05, 0], e * s, np.cross(e, [0, 1., 0]) * s, "moss", (0, 1, 0), "moss", .85, 0, foot=.5)


def crown(bag, balls, cells, palette, size, dense=1.0, wind=.6, floor=None):
    """一棵树的叶：每个叶团外壳铺卡片，里面再垫一层暗的，透过缝看见的是叶不是天。"""
    rng = bag.rng
    balls = [(np.asarray(c, float), np.asarray(r, float)) for c, r in balls]
    mid = np.mean([c for c, _ in balls], 0)
    low, high = min(c[1] - r[1] for c, r in balls), max(c[1] + r[1] for c, r in balls)
    puffs = list(balls)
    for c, r in balls:                          # 边上再鼓几个小团，轮廓不规整
        for _ in range(3):
            d = unit(rng.normal(0, 1, 3) * (1, .5, 1) + (0, .25, 0))
            puffs.append((c + d * r * .72, r * rng.uniform(.42, .60)))
    for k, (c, r) in enumerate(puffs):
        area = 4 * np.pi * float(np.prod(r)) ** (2 / 3)
        for inner in ((False, True) if k < len(balls) else (False,)):
            n = max(6, int(area * (1.15 if inner else 2.0) * dense / size ** 2))
            d = unit(rng.normal(0, 1, (n * 2, 3)))
            d = d[d @ EYE > (-.55 if inner else -.42)][:n]             # 背着镜头的一面看不到，少铺
            at = c + d * r * (rng.uniform(.45, .62, (len(d), 1)) if inner else rng.uniform(.84, 1.04, (len(d), 1)))
            hid = np.zeros(len(d), bool)
            for j, (o, q) in enumerate(puffs):
                if j != k:
                    hid |= (((at - o) / (q * .74)) ** 2).sum(1) < 1
            d, at = d[~hid], at[~hid]
            if not len(d):
                continue
            face = unit(d * .9 + EYE * .55 + rng.normal(0, .34, d.shape))
            a = unit(np.cross(face, rng.normal(0, 1, d.shape)))
            s = size * rng.uniform(.80, 1.22, (len(d), 1)) * (1.12 if inner else 1)
            up = (at[:, 1] - low) / max(high - low, .1)
            out = np.linalg.norm((at - mid) * (1, .8, 1), axis=1) / max(np.linalg.norm((np.max([q for _, q in balls], 0) + [np.ptp([o[0] for o, _ in balls]) / 2, 0, np.ptp([o[2] for o, _ in balls]) / 2])), .1)
            ao = np.clip(.34 + .62 * np.clip(up, 0, 1) ** .8 + .16 * out, 0, 1) * (.42 if inner else 1)
            bag.card(at, a * s, np.cross(face, a) * s, cells, unit(d + [0, .35, 0]), palette, ao, wind * (.55 + .45 * np.clip(up, 0, 1)), foot=.5, puff=c - [0, r[1] * .35, 0])


def trees(bag):
    sid, rng, ground = bag.sid, bag.rng, bag.ground
    wood = trunks(sid)
    stems = [w for w in wood if w[0]]
    feet = np.array([[(w[2][0] + w[3][0]) / 2, (w[2][2] + w[3][2]) / 2] for w in stems]) if stems else np.zeros((0, 2))
    groups = {}
    for ball in blobs(sid):
        d = np.linalg.norm(feet - ball[0][[0, 2]], axis=1)
        groups.setdefault(int(np.argmin(d)), []).append(ball)
    for k, (_, tri, low, high) in enumerate(stems):
        v = tri.reshape(-1, 3)
        base, tip = v[v[:, 1] < low[1] + .25], v[v[:, 1] > high[1] - .35]
        a, b = base.mean(0), tip.mean(0)
        r0, r1 = np.linalg.norm((base - a)[:, [0, 2]], axis=1).max(), np.linalg.norm((tip - b)[:, [0, 2]], axis=1).max()
        stem(bag, a, b, r0, r1, tri)
        balls = groups.get(k, [])
        if not balls:
            continue
        for c, r, _ in balls:
            s = a + (b - a) * rng.uniform(.62, .92)
            e = c - np.array([0, r[1] * .25, 0])
            q = np.linspace(0, 1, 6)[:, None]
            bend = s + (e - s) * q + np.array([0, 1, 0]) * (q * (1 - q)) * np.linalg.norm(e - s) * .35
            bag.bark(*tube(bend, np.linspace(r1 * .75, r1 * .22, 6), 6, np.full(6, .5)))
        kinds = {}
        for c, r, mat in balls:
            kinds.setdefault(mat, []).append((c, r))
        for mat, group in kinds.items():
            cells, palette = TREES[mat] if mat != "Leaf" else THEME[sid]["leaf"]
            crown(bag, group, cells, palette, 1.55 if sid == "D" else 1.15)
        # 树下的落叶 / 落花
        reach = max(np.linalg.norm((c - a)[[0, 2]]) + r[0] for c, r, _ in balls)
        bloom = "Blossom" in kinds
        n = int(9 * reach)
        q = rng.random(n) ** .7 * reach
        w = rng.random(n) * 6.2832
        at = np.stack([a[0] + np.cos(w) * q, np.full(n, ground + .035), a[2] + np.sin(w) * q], -1)
        ok = bag.field("foot", at) < .5
        size = rng.uniform(1.0, 1.7, (n, 1))
        ang = rng.random(n) * 6.2832
        rt, fw = np.stack([np.cos(ang), 0 * ang, np.sin(ang)], -1), np.stack([-np.sin(ang), 0 * ang, np.cos(ang)], -1)
        cells, palette = kinds and (("petals",), "cherry") if bloom else (("fallen",), "gold" if "LeafGold" in kinds else "rust")
        bag.card(at[ok], (rt * size)[ok], (fw * size * .5)[ok], cells, (0, 1, 0), palette, 1.0, 0.0, foot=.5)
    # 悬根林：大树的板根与粗枝；架在半空那座拱另扫一整根
    ends = []
    for up, tri, low, high in wood:
        if not up and len(tri) == 36:
            ends.append(tri)
        elif not up and len(tri) == 32:
            c, r = rings(tri)
            (root if c[2, 1] < ground + 1.5 else bough)(bag, c, r)
    if ends:
        arch(bag, ends)
    for c, r in rootlets(sid):
        root(bag, c, r, small=True)


def arch(bag, pieces):
    """悬根林中央的大拱：旧件是四截直圆柱加一块悬空的大疙瘩，接头处露空心。照它们的中轴连成一整根弯过去的老根。"""
    legs = []
    for tri in pieces:
        v = np.unique(np.round(tri.reshape(-1, 3), 3), axis=0)
        axis = np.linalg.svd(v - v.mean(0), full_matrices=False)[2][0]
        s = (v - v.mean(0)) @ axis
        a, b = v[s < 0], v[s > 0]
        legs.append(sorted(((a.mean(0), np.linalg.norm(a - a.mean(0), axis=1).mean()), (b.mean(0), np.linalg.norm(b - b.mean(0), axis=1).mean())), key=lambda q: q[0][1]))
    west, east = (sorted((g for g in legs if (g[0][0][0] < -160) == side), key=lambda g: g[0][0][1]) for side in (True, False))
    knots = [west[0][0], west[0][1], west[1][1], east[1][1], east[0][1], east[0][0]]
    p, r = np.array([k[0] for k in knots]), np.array([k[1] for k in knots])
    top = (p[2] + p[3]) / 2 + [0, 2.6, 0]
    p, r = np.insert(p, 3, top, 0), np.insert(r, 3, 2.1)
    p[[0, -1], 1] = bag.ground - .4
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    from scipy.interpolate import PchipInterpolator
    s = np.linspace(0, run[-1], int(run[-1] / .85))
    line = PchipInterpolator(run, p)(s)
    line[1:-1] = line[1:-1] * .5 + (line[:-2] + line[2:]) * .25
    line += np.stack([np.sin(s * .31), 0 * s, np.cos(s * .27)], -1) * (.35 * np.clip(np.minimum(s, run[-1] - s) / 6, 0, 1))[:, None]
    bag.bark(*braid(bag, line, PchipInterpolator(run, r)(s), "arch"))


def rings(tri):
    """大树的板根和粗枝，旧件是三圈六边、中间折一下的圆木：从贴着树干的一头数，三圈的圆心与半径。不是这种就给 None。"""
    v, k = np.unique(np.round(tri.reshape(-1, 3), 3), axis=0, return_inverse=True)
    t = k.reshape(-1, 3)
    n = unit(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]))
    caps, done = [], np.zeros(len(t), bool)
    for i in range(len(t)):
        same = ~done & (n @ n[i] > .9995) & (np.abs((v[t].mean(1) - v[t[i, 0]]) @ n[i]) < .01)
        if same.sum() == 4:                                 # 六边形的端面：四个共面的三角
            caps.append(np.unique(t[same]))
            done |= same
    if len(caps) != 2 or len(v) != 18:
        return None
    turn = [caps[0], np.setdiff1d(np.arange(18), np.concatenate(caps)), caps[1]]
    c = np.array([v[g].mean(0) for g in turn])
    r = np.array([np.linalg.norm(v[g] - q, axis=1).mean() for g, q in zip(turn, c)])
    return (c, r) if r[0] > r[2] else (c[::-1], r[::-1])


def gnarl(bag, line, r, sides, crest=0.0, wet=0.0):
    """一条老根或老枝：有脊有沟、结疤处鼓起，不是圆管。crest：顶上隆多高；wet：离地多高以内长苔。"""
    rng, line, r = bag.rng, np.asarray(line, float), np.asarray(r, float)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    ang = np.arange(sides + 1) / sides * 2 * np.pi
    f = rng.random(6) * 6.2832
    cut = sum(a * np.sin(k * ang[None] + f[i] + turn * run[:, None]) for i, (k, a, turn) in enumerate(((2, .050, .50), (3, .075, -.62), (5, .050, .90), (6, .022, -1.3))))
    knot = 1 + .060 * np.sin(run * 2.3 + f[4]) + .045 * np.sin(run * 5.1 + f[5])
    top = np.clip(-np.sin(ang), 0, 1)                       # tube() 的第二根轴朝下
    shape = 1 + cut + crest * (top ** 3 - .32 * np.cos(ang) ** 2)
    shape[:, -1] = shape[:, 0]
    high = np.clip((line[:, 1:2] - bag.ground) / 2.6, 0, 1) if wet else np.ones((len(line), 1))
    shade = np.clip(.86 + 2.6 * cut, .45, 1) * (.56 + .44 * high)
    shade[:, -1] = shade[:, 0]
    p, t, n, uv, ao = tube(line, (r * knot)[:, None] * shape, sides, shade)
    grow = geo.Noise(seed(bag.sid, "gnarl", round(float(line[0, 0]), 2), round(float(line[-1, 2]), 2)))
    moss = np.clip(1.25 * n[:, 1] - .15 + .9 * grow.at(p[:, 0] / 1.1 + p[:, 1] / 1.7, p[:, 2] / 1.1) - np.clip((p[:, 1] - bag.ground) / max(wet, .1) - 1, 0, 2), 0, 1) if wet else np.zeros(len(p))
    bag.bark(p, t, n, uv, ao, .5 + (np.array([.330, .470, .205]) - .5) * (moss * .9)[:, None])


def curve(points, r, step):
    """三两个圆心之间顺着弯过去，粗细跟着变。"""
    from scipy.interpolate import CubicSpline, PchipInterpolator
    points = np.asarray(points, float)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))])
    s = np.linspace(0, run[-1], max(4, int(run[-1] / step) + 1))
    return CubicSpline(run, points)(s), PchipInterpolator(run, r)(s)


@functools.lru_cache(None)
def paths(sid):
    """这座岛地面上的寻路网，俯视合成一片。"""
    nav = json.loads((geo.ROOT / "ArtSource/SkyIsland/collision_navigation.json").read_text(encoding="utf-8"))["navigation"]
    tri = np.array(nav["vertices"], float).reshape(-1, 3)[np.array(nav["triangles"], int).reshape(-1, 3)]
    x, y, z, wide, deep = geo.ISLANDS[sid]
    near = (np.abs(tri[:, :, 1] - y).max(1) < .4) & (np.abs(tri[:, :, 0].mean(1) - x) < wide) & (np.abs(tri[:, :, 2].mean(1) - z) < deep)
    return unary_union([sg.Polygon(t[:, [0, 2]]).buffer(.001) for t in tri[near]])


def path_gap(sid, at):
    return paths(sid).distance(sg.Point(at[0], at[2]))


def root(bag, c, r, small=False):
    """树根：从干里斜着下来，脊朝上，梢头贴着地分叉、钻进土里。粗细走向照旧件（碰撞还是那根老圆木），伸出去的只有贴地的梢。
    small：小树的根，梢短、棱少，只在脚边长苔。"""
    rng, ground = bag.rng, bag.ground
    body, thick = curve(c, r, .30 if small else .36)
    out = unit((c[2] - c[1]) * [1, 0, 1])
    side = np.array([-out[2], 0, out[0]])
    f = np.array([.15, .32, .50, .68, .85, 1.0])
    level = np.array([.62, .36, .16, .02, -.16, -.40]) * r[2]
    first = 1 if rng.random() < .5 else -1
    for k in range(int(rng.integers(1, 3) if small else rng.integers(2, 4))):
        turn = rng.uniform(-.35, .35) if k == 0 else first * (1 if k == 1 else -1) * rng.uniform(.55, .95)
        long_ = (rng.uniform(1.15, 1.7) if k == 0 else rng.uniform(.8, 1.25)) * (.5 if small else 1)
        if not small:                                                          # 露出地面的那半截不伸进敌人走的路里：碰撞盒立不到寻路网上（sink.py）
            long_ = min(long_, max(.45, 1.7 * (path_gap(bag.sid, c[2]) - .40)))
        a = turn * np.sqrt(f) + .16 * np.sin(f * 5 + rng.random() * 6)
        head = np.cos(a)[:, None] * out + np.sin(a)[:, None] * side
        tip = c[2] + np.cumsum(head * (np.diff(np.concatenate([[0], f])) * long_)[:, None], 0)
        tip[:, 1] = ground + level
        if k == 0:
            line, wide = np.concatenate([body, tip]), np.concatenate([thick, r[2] * np.array([.93, .80, .64, .48, .32, .16])])
        else:
            line, wide = np.concatenate([body[-3:-1] * [1, 1, 1] - [0, r[2] * .15, 0], tip]), np.concatenate([[r[2] * .55, r[2] * .62], r[2] * np.array([.62, .55, .45, .34, .22, .12])])
        gnarl(bag, line, wide, (18 if k == 0 else 11) if not small else (10 if k == 0 else 7), .24, .7 if small else 2.4)


def bough(bag, c, r):
    """大树的粗枝：顺着旧件弯出去，越走越细，枝头散成几条细的，伸进叶子里。"""
    rng = bag.rng
    ahead = unit(c[2] - c[1])
    end = c[2] + ahead * rng.uniform(.9, 1.5) + np.array([0, .35, 0]) + rng.normal(0, .18, 3)
    line, wide = curve(np.concatenate([c, end[None]]), np.append(r * [1.12, 1, 1], .045), .62)
    gnarl(bag, line, wide, 14)
    for f in rng.uniform(.45, .88, 4):
        i = int(f * (len(line) - 1))
        d = unit(ahead * .8 + rng.normal(0, .55, 3) + [0, .25, 0])
        long_ = rng.uniform(1.1, 2.2)
        q = np.linspace(0, 1, 5)[:, None]
        gnarl(bag, line[i] + d * long_ * q + np.array([0, .3, 0]) * q ** 2 * long_ + rng.normal(0, .05, (5, 3)) * q, np.linspace(wide[i] * .55, .025, 5), 7)


def braid(bag, line, r, key):
    """老悬根：好几股粗根拧在一起，股与股之间是深槽；落地的一头散开、扎进土里；朝上的面长苔、蕨、挂藤。"""
    rng = bag.rng
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    sides = int(np.clip(9 + float(r.mean()) * 14, 9, 46))
    ang = np.arange(sides + 1) / sides * 2 * np.pi
    twist = rng.random() * 6 + run[:, None] * .10
    strand = np.abs(np.sin(3.5 * ang[None] + twist * 3.2 + .5 * np.sin(ang[None] * 2 + twist))) ** .55
    fine = np.abs(np.sin(8 * ang[None] - twist * 2.0)) ** .7
    knob = .10 * (strand - .72) + .028 * (fine - .6) + .030 * np.sin(ang[None] * 2 + twist * .8) + .02
    lump = .030 * np.sin(run * .9 + rng.random() * 6) + .018 * np.sin(run * 2.1 + rng.random() * 6)
    knob[:, -1], strand[:, -1] = knob[:, 0], strand[:, 0]
    rad = r[:, None] * (1 + np.maximum(knob, -.09) + lump[:, None])
    rad = rad + .45 * np.clip(strand - .35, 0, 1) * np.exp(-np.maximum(line[:, 1:2] - bag.ground, 0) / .30)
    shade = (.60 + .40 * np.clip((line[:, 1:2] - bag.ground) / 2.2, 0, 1)) * np.clip(.62 + .55 * strand, .5, 1)
    p, tri, nor, uv, ao = tube(line, rad, sides, shade)
    grow = geo.Noise(seed(bag.sid, "limb", key))
    moss = np.clip(1.5 * nor[:, 1] - .10 + .9 * grow.at(p[:, 0] / 1.9 + p[:, 1] / 2.7, p[:, 2] / 1.9) + np.clip(1 - (p[:, 1] - bag.ground) / 3.5, 0, 1) * .6, 0, 1)
    overgrow(bag, p, tri, nor, .55)
    return p, tri, nor, uv, ao, .5 + (np.array([.330, .470, .205]) - .5) * (moss * .92)[:, None]


def overgrow(bag, p, t, n, per):
    """老木头上寄生的东西：朝上的面长蕨、草和苔垫，侧面往下挂藤。per：每平方米几丛。"""
    rng = bag.rng
    tri, d = p[t], unit(n[t].sum(1))
    area = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) / 2
    grow = geo.Noise(seed(bag.sid, "epiphyte"))
    mid = tri.mean(1)
    lush = grow.at(mid[:, 0] / 2.6 + mid[:, 1] / 3.1, mid[:, 2] / 2.6)

    def scatter(ok, dense):
        w = area * ok
        want = int(w.sum() * dense)
        if not want:
            return np.zeros((0, 3)), np.zeros((0, 3))
        k = rng.choice(len(tri), want, p=w / w.sum())
        return (tri[k] * rng.dirichlet((1, 1, 1), want)[..., None]).sum(1), d[k]
    top = (d[:, 1] > .35) & (d @ EYE > 0)
    q, _ = scatter(top & (lush > -.1), per * .55)
    fern(bag, q - [0, .03, 0])
    q, _ = scatter(top & (lush > -.35), per * 1.2)
    clumps(bag, q - [0, .03, 0], .24, .50, "fern")
    q, o = scatter(top, per * 2.6)
    e = ring_of(rng, len(q))
    e = unit(e - o * (e * o).sum(1, keepdims=True))
    size = rng.uniform(.45, 1.05, (len(q), 1))
    bag.card(q + o * .035, e * size, np.cross(e, o) * size, "moss", unit(o + [0, 1, 0]), "moss", .9, 0, foot=.5)
    q, o = scatter((np.abs(d[:, 1]) < .45) & (d @ EYE > .05) & (lush > .05), per * .55)
    for at, out in zip(q, o):
        out = unit(np.array([out[0], 0, out[2]]))
        side = np.array([-out[2], 0, out[0]])
        length = min(rng.uniform(1.0, 2.8), max(at[1] - bag.ground, .5))
        bag.hang(at + out * .08, side * rng.uniform(.55, .95), (np.array([0, -1., 0]) + out * .05 + side * rng.normal(0, .07)) * length, ("ivy0", "ivy1", "ivy2"), unit(out + [0, .7, 0]), "ivy")


def great(bag):
    """悬根林的四棵巨树：叶团在模型里是褐色皮革片，照着它的外表面铺叶，原来那层由贴图改成深绿当底。"""
    m = geo.load("VIS_D_TripoGreatTree")
    label, count = geo.parts(m)
    low, high, tris = geo.boxes(m, label, count)
    main = np.nonzero(tris > 3000)[0]
    image = np.asarray(Image.open(texture("tripo_great_tree.png")).convert("RGB"), float) / 255
    uv = m["uv"].reshape(-1, 3, 2) if len(m["uv"]) == len(m["t"]) * 3 else m["uv"][m["tl"]]
    mid = uv.mean(1) % 1
    h, w = image.shape[:2]
    tone = image[((1 - mid[:, 1]) * h).astype(int).clip(0, h - 1), (mid[:, 0] * w).astype(int).clip(0, w - 1)]
    leafy = tone[:, 1] > tone[:, 0] * .80                    # 叶是橄榄褐，树干偏红
    for k in main:
        tri = m["v"][m["t"][(label == k) & leafy]]
        f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        area = np.linalg.norm(f, axis=1) / 2
        n = f / np.maximum(area[:, None] * 2, 1e-9)
        c = m["v"][m["t"][label == k]].reshape(-1, 3)
        centre = (c.min(0) + c.max(0)) / 2
        height = np.ptp(c[:, 1])
        for thick, dense, lift, dim in ((1.75, 1.15, (.0, .25), .52), (1.35, 1.75, (.20, .75), 1.0)):
            size = thick * (.80 + height * .012)
            want = int(area.sum() * dense / size ** 2)
            pick = bag.rng.choice(len(tri), want, p=area / area.sum())
            b = bag.rng.dirichlet((1, 1, 1), want)
            at = (tri[pick] * b[..., None]).sum(1)
            d = n[pick]
            d = np.where(((at - centre) * d).sum(1, keepdims=True) < 0, -d, d)
            ok = (d @ EYE > -.30) & (at[:, 1] > c[:, 1].min() + height * .22)
            at, d = at[ok] + d[ok] * bag.rng.uniform(*lift, (ok.sum(), 1)), d[ok]
            face = unit(d * .8 + EYE * .6 + bag.rng.normal(0, .36, d.shape))
            a = unit(np.cross(face, bag.rng.normal(0, 1, d.shape)))
            s = size * bag.rng.uniform(.8, 1.25, (len(at), 1))
            up = (at[:, 1] - c[:, 1].min()) / height
            # 叶团鼓出来的地方亮、夹缝里暗：看这片叶离整棵的中轴多远
            out = np.linalg.norm((at - centre)[:, [0, 2]], axis=1)
            out = out / max(np.percentile(out, 95), .1)
            bag.card(at, a * s, np.cross(face, a) * s, BROAD, unit(d + unit(at - centre) * .6 + [0, .3, 0]), "deep", np.clip(.30 + .55 * up + .18 * out, 0, 1) * dim, .3 + .4 * up, foot=.5)
        print(bag.sid, "great tree", k, "leaf area %.0f, height %.1f" % (area.sum(), height), flush=True)
    # 每棵还带九十来个伞状的硬叶壳（十来条边的多边形），根堆上的最显眼：一个壳裹成一丛叶子，壳本身压成深绿垫在底下
    middle = (low + high) / 2
    for k in np.nonzero(tris <= 3000)[0]:
        here = label == k
        shell = m["v"][m["t"][here]]
        out = unit(np.cross(shell[:, 1] - shell[:, 0], shell[:, 2] - shell[:, 0]))
        out = np.where(((shell.mean(1) - middle[k] + [0, .4, 0]) * out).sum(1, keepdims=True) < 0, -out, out)
        out = out if out[:, 1].mean() > -.1 else -out        # 伞壳都是朝上撑的
        out = np.where((out @ EYE)[:, None] < 0, -out, out)  # 只有一层皮：个别面的朝向是反的，叶片会铺到壳底下去
        near = middle[k][1] < bag.ground + 9
        span = float(np.ptp(shell.reshape(-1, 3), axis=0).max())
        bag.bark(shell.reshape(-1, 3), np.arange(len(shell) * 3).reshape(-1, 3), np.repeat(out, 3, 0), shell.reshape(-1, 3)[:, [0, 2]] / 1.6, np.full(len(shell) * 3, .5), (.15, .34, .09))
        coat(bag, shell, out, np.clip(span * .42, .34, .62) if near else .8, ("shrub", "fern", "deep")[k % 3] if near else "deep", 1.0 if near else .8, low[k][1] - .5)


# 模型自带的灌木、爬藤是橄榄黄的硬疙瘩：按贴图颜色认出这些三角，外面铺一层叶片，底下那层由着色器改成深绿（themes.py 的 LEAFY）
def lining(tri, n, push=.05):
    """叶片底下的衬底：旧叶面收进去五厘米、棱角抹圆，只在叶缝里露出一点深色。"""
    q, inv = np.unique(np.round(tri.reshape(-1, 3), 3), axis=0, return_inverse=True)
    inv = inv.reshape(-1, 3)
    area = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1)
    up = np.zeros_like(q)
    np.add.at(up, inv.reshape(-1), np.repeat(n * area[:, None], 3, 0))
    size = np.linalg.norm(up, axis=1) / np.maximum(np.bincount(inv.reshape(-1), np.repeat(area, 3), len(q)), 1e-9)
    up = unit(up + [0, 1e-9, 0])
    return q - up * push * size[:, None], inv, up


def leafage(bag):
    import bodies
    from themes import LEAFY
    count = 0
    for name in geo.names("VIS_%s_" % bag.sid):
        mat = geo.index()[name]["mats"][0]
        if not mat.startswith("Sky_Tripo") or mat[9:] not in LEAFY:
            continue
        m = geo.load(name)
        size, palette = LEAFY[mat[9:]]
        image = np.asarray(Image.open(texture("tripo" + "".join("_" + ch.lower() if ch.isupper() else ch for ch in mat[9:]) + ".png")).convert("RGB").resize((512, 512), Image.BOX), float) / 255
        ok = olive(image, m["uv"][m["tl"]])
        tri, n = m["v"][m["t"][ok]], geo.unit(m["n"][m["tl"][ok]].sum(1))
        if mat[9:] in bodies.MODELS:                             # 旧屋身不画了，叶片底下那层深绿自己出
            q, t, up = lining(tri, n)
            bag.bark(q, t, up, q[:, [0, 2]] / 1.6, np.full(len(q), .5), (.15, .34, .09))
        count += coat(bag, tri, n, size, palette)
    return count


def lumps(bag):
    """墙角的金黄灌木：颜色认不进橄榄黄，一件件连通着，按件认。整丛套一层深绿壳（凸包），外面铺叶。"""
    from scipy.cluster.hierarchy import fclusterdata
    from scipy.spatial import ConvexHull
    if bag.sid != "B":
        return
    m = geo.load("VIS_B_TripoVillageHouseA")
    label, count = geo.parts(m)
    low, high, _ = geo.boxes(m, label, count)
    image = np.asarray(Image.open(texture("tripo_village_house_a.png")).convert("RGB").resize((512, 512), Image.BOX), float) / 255
    ok = olive(image, m["uv"][m["tl"]], .80, .45, 0)
    p = m["v"][m["t"]]
    area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1)
    share = np.bincount(label, ok * area, count) / np.maximum(np.bincount(label, area, count), 1e-9)
    pick = np.nonzero((share > .6) & (high[:, 1] < bag.ground + 2.0))[0]
    who = fclusterdata((low[pick] + high[pick]) / 2, .62, criterion="distance")
    for k in np.unique(who):
        q = np.unique(p[np.isin(label, pick[who == k])].reshape(-1, 3), axis=0)
        if len(q) < 24:
            continue
        hull = ConvexHull(q)
        middle = q[hull.vertices].mean(0)
        tri = middle + (q[hull.simplices] - middle) * 1.03
        n = unit(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]))
        n = np.where(((tri.mean(1) - middle) * n).sum(1, keepdims=True) < 0, -n, n)
        bag.bark(tri.reshape(-1, 3), np.arange(len(tri) * 3).reshape(-1, 3), np.repeat(n, 3, 0), tri.reshape(-1, 3)[:, [0, 2]] / 1.6, np.full(len(tri) * 3, .5), (.15, .34, .09))
        coat(bag, tri, n, .34, "shrub")


def tubs(bag):
    """窗台花箱：槽里一垄密叶，几条藤从槽口垂下来，花从叶子里探出头。"""
    if bag.sid != "B":
        return
    import facade
    rng = bag.rng
    for at, right, out, half, deep in facade.tubs(bag.sid):
        along, turn = np.linspace(-1, 1, 11), np.linspace(-.12, np.pi * .92, 9)
        fat = (1 - np.abs(along) ** 7 * .60)[:, None]
        tall = .40 + .16 * min(deep / .6, 1)
        lift = np.array([.10, .04, -.03, .08, .02, -.05, .06, .11, -.02, .05, .02])[:, None] * tall * 1.6
        x, y = np.cos(turn)[None] * (deep * .62 + .10) * fat, np.sin(turn)[None] * (tall + lift) * fat
        p = at + out * deep * .46 + (right * (along * (half + .12))[:, None])[:, None] + out * x[..., None] + np.array([0, 1., 0]) * y[..., None]
        i, j = np.meshgrid(np.arange(10), np.arange(8), indexing="ij")
        q = (i * 9 + j).reshape(-1)
        t = np.concatenate([np.stack([q, q + 1, q + 9], -1), np.stack([q + 1, q + 10, q + 9], -1)])
        p = p.reshape(-1, 3)
        n = geo.normals(p, t)
        if ((p - at - out * deep * .4) * n).sum() < 0:
            t, n = t[:, ::-1], -n
        bag.bark(p, t, n, p[:, [0, 1]] / 1.6, np.full(len(p), .5), (.15, .34, .09))
        coat(bag, p[t], unit(n[t].sum(1)), .19, "shrub", low=at[1] - .55)
        for x in np.linspace(-.86, .86, max(3, int(half * 5))) * half + rng.normal(0, .04, max(3, int(half * 5))):
            wide = rng.uniform(.22, .34)
            bag.hang(at + right * x + out * (deep + .045) + [0, .06, 0], right * wide, (np.array([0, -1., 0]) + out * .12 + right * rng.normal(0, .12)) * rng.uniform(.26, .52), ("ivy0", "ivy1", "ivy2"), unit(out + [0, .7, 0]), "ivy")
        many = int(half * 19)
        a, b = rng.uniform(-.92, .92, many) * half, rng.uniform(.15, 2.2, many)
        d = unit(out * np.cos(b)[:, None] + np.array([0, 1., 0]) * np.sin(b)[:, None] + right * rng.normal(0, .25, many)[:, None])
        head = at + out * deep * .46 + right * a[:, None] + out * (np.cos(b) * (deep * .62 + .10))[:, None] + np.array([0, 1., 0]) * (np.sin(b) * tall * 1.02)[:, None] + d * rng.uniform(.05, .13, (many, 1))
        face = unit(d * .6 + EYE + rng.normal(0, .22, (many, 3)))
        e = unit(np.cross(face, rng.normal(0, 1, (many, 3))))
        s = rng.uniform(.15, .24, (many, 1))
        for cell, palette, ok in (("poppy", "poppy", np.arange(many) % 5 < 2), ("five", "pink", np.arange(many) % 5 == 2), ("five", "yellow", np.arange(many) % 5 > 2)):
            bag.card(head[ok], (e * s)[ok], (np.cross(face, e) * s)[ok], cell, unit(face + [0, .6, 0])[ok], palette, 1, .30, foot=.5)


def coat(bag, tri, n, size, palette, lit=1.0, low=None):
    """给一层硬壳（三角、朝外的法线）铺两层叶片：里层大而暗，外层小而亮。返回铺了多少片。"""
    rng = bag.rng
    area = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) / 2
    if area.sum() < .2:
        return 0
    low, count = bag.ground if low is None else low, 0
    for thick, dense, lift, dim in ((1.15, 1.5, (-.02, .05), .55), (1.0, 2.3, (.03, .14), 1.0)):
        want = int(area.sum() * dense / (size * thick) ** 2)
        pick = rng.choice(len(tri), want, p=area / area.sum())
        b = rng.dirichlet((1, 1, 1), want)
        d = n[pick]
        ok = d @ EYE > -.35
        at, d = ((tri[pick] * b[..., None]).sum(1) + d * rng.uniform(*lift, (want, 1)))[ok], d[ok]
        face = unit(d * .8 + EYE * .6 + rng.normal(0, .38, d.shape))
        a = unit(np.cross(face, rng.normal(0, 1, d.shape)))
        s = size * thick * rng.uniform(.75, 1.25, (len(at), 1))
        shade = np.clip(.62 + .30 * (at[:, 1] - low) / 1.4, .5, 1) * np.clip(.72 + .40 * d[:, 1], .5, 1)
        bag.card(at, a * s, np.cross(face, a) * s, BROAD, unit(d + [0, .5, 0]), palette, shade * dim * lit, .22, foot=.5)
        count += len(at)
    return count


def olive(image, uv, green=.90, blue=.56, most=.7):
    """贴图上是不是叶子色（橄榄黄绿）：绿至少是红的几成、蓝至多几成。uv：(n, 3, 2)。most = 0 时返回占比。"""
    w = np.array([[.6, .2, .2], [.2, .6, .2], [.2, .2, .6], [1 / 3, 1 / 3, 1 / 3]])
    q = np.einsum("sk,tkc->tsc", w, uv) % 1
    h, k = image.shape[:2]
    c = image[((1 - q[..., 1]) * h).astype(int).clip(0, h - 1), (q[..., 0] * k).astype(int).clip(0, k - 1)]
    share = ((c[..., 1] > c[..., 0] * green) & (c[..., 2] < c[..., 0] * blue)).mean(1)
    return share > most if most else share


def texture(name):
    sys.path.insert(0, str(geo.ROOT / "tools"))
    from unity_project_path import find_unity_project
    return Path(find_unity_project()) / "Assets/SkyIsland/Textures" / name


# ---------------------------------------------------------------- 花草
def stand(rng, n, lean=.45, sway=.35):
    """站着的卡片：正对镜头、略往后仰，左右有点歪。返回 右、上（单位长）、法线。"""
    tilt = rng.normal(lean, .16, n)
    back = np.array([-.5, 0, .866])
    roll = rng.normal(0, sway, n)
    up = unit(np.array([0, 1., 0]) * np.cos(tilt)[:, None] + back * np.sin(tilt)[:, None] + EAST * np.sin(roll)[:, None] * .5)
    right = unit(EAST + rng.normal(0, .18, (n, 3)) * (1, 0, 1))
    right = unit(right - up * (right * up).sum(1, keepdims=True))
    return right, up, unit(np.array([0, 1., 0]) + EYE * .25 + rng.normal(0, .12, (n, 3)))


def ring_of(rng, n):
    a = rng.random(n) * 6.2832
    return np.stack([np.cos(a), np.zeros(n), np.sin(a)], -1)


def flowers(bag, at, cell, palette, size=1.0):
    """一小丛花：花头朝天略歪；铃兰、薰衣草、芒草是整株站着的。"""
    rng, n = bag.rng, len(at)
    if not n:
        return
    if cell in ("bell", "spike", "reed1"):
        right, up, normal = stand(rng, n)
        w, h = {"bell": (.34, .36), "spike": (.50, .66), "reed1": (.62, 1.15)}[cell]
        s = rng.uniform(.8, 1.2, (n, 1)) * size
        bag.card(at, right * w * s, up * h * s, cell if cell != "reed1" else ("reed1", "reed0"), normal, palette, .95, .7)
        return
    if cell == "clover":
        s = rng.uniform(.35, .62, (n, 1)) * size
        d = ring_of(rng, n)
        bag.card(at + [0, .09, 0], d * s, np.cross(d, [0, 1., 0]) * s, "clover", (0, 1, 0), palette, 1, .15, foot=.5)
        return
    tall = rng.uniform(.14, .34, n) * size
    s = rng.uniform(.13, .22, (n, 1)) * size * (1.15 if cell == "puff" else 1)
    face = unit(np.array([0, 1., 0]) + EYE * .30 + rng.normal(0, .26, (n, 3)))
    a = unit(np.cross(face, ring_of(rng, n)))
    head = at + np.array([0, 1, 0]) * tall[:, None]
    bag.card(head, a * s, np.cross(face, a) * s, cell, unit(face + [0, .6, 0]), palette, 1, .55, foot=.5)
    k = rng.random(n) < .55
    right, up, normal = stand(rng, int(k.sum()))
    bag.card(at[k], right * .34 * size, up * (tall[k] * 1.10)[:, None], ("clump0", "clump1"), normal, palette, .8, .4)


def meadow(bag):
    """草地里的花成片长：先定花丛中心，再往外散；离路近的地方多，草高的地方才有。"""
    sid, rng = bag.sid, bag.rng
    x, ground, z, w, d = geo.ISLANDS[sid]
    kinds = THEME[sid]["flowers"]
    weight = np.array([k[2] for k in kinds], float)
    near = geo.Noise(seed(sid, "drift"))
    for _ in range(int(w * d / 62)):
        c = np.array([x + rng.uniform(-.5, .5) * w, ground, z + rng.uniform(-.5, .5) * d])
        if bag.field("edge", c[None])[0] < .4 or near.at(c[0] / 17, c[2] / 17) < -.45:
            continue
        cell, palette, _ = kinds[rng.choice(len(kinds), p=weight / weight.sum())]
        n = int(rng.uniform(12, 34) * (.45 if cell in ("reed1",) else 1) * (1.4 if cell == "clover" else 1))
        spread = rng.uniform(.8, 2.4)
        off = rng.normal(0, 1, (n, 2)) * spread * (1, rng.uniform(.5, 1))
        turn = rng.random() * 6.28
        off = off @ np.array([[np.cos(turn), np.sin(turn)], [-np.sin(turn), np.cos(turn)]])
        at = np.stack([c[0] + off[:, 0], np.full(n, ground), c[2] + off[:, 1]], -1)
        at = at[(bag.field("tall", at) > .30) & (bag.field("edge", at) > .1)]
        flowers(bag, at, cell, palette)
    # 林下：蕨和三叶草；碎叶团
    n = int(w * d / 9)
    at = np.stack([x + rng.uniform(-.5, .5, n) * w, np.full(n, ground), z + rng.uniform(-.5, .5, n) * d], -1)
    shade = bag.field("shade", at)
    at = at[(shade > .25) & (bag.field("tall", at) > .25) & (rng.random(n) < .55 + .4 * (sid == "D"))]
    fern(bag, at)
    # 高草丛，把平的草地打出高低
    n = int(w * d / 7)
    at = np.stack([x + rng.uniform(-.5, .5, n) * w, np.full(n, ground), z + rng.uniform(-.5, .5, n) * d], -1)
    lush = near.at(at[:, 0] / 9 + 40, at[:, 2] / 9)
    at = at[(lush > .12) & (bag.field("tall", at) > .55) & (bag.field("edge", at) > .2)]
    clumps(bag, at, .50, .86)
    # 再有几片长得特别密的，发黄的一片、深绿的一片，边上带穗；大草坪才有远近层次
    n = int(w * d / 1.5)
    at = np.stack([x + rng.uniform(-.5, .5, n) * w, np.full(n, ground), z + rng.uniform(-.5, .5, n) * d], -1)
    thick = near.at(at[:, 0] / 13 + 7, at[:, 2] / 13 + 3)
    ok = (thick > .40) & (bag.field("tall", at) > .62) & (bag.field("edge", at) > .3) & (rng.random(n) < np.clip((thick - .40) * 7, .25, 1))
    warm = near.at(at[:, 0] / 31 + 60, at[:, 2] / 31) > 0
    clumps(bag, at[ok & warm], .42, .80, "sedge")
    clumps(bag, at[ok & ~warm], .42, .78, "shrub")
    plume = at[ok & (rng.random(n) < .10)]
    right, up, normal = stand(rng, len(plume), .40, .35)
    s = rng.uniform(.8, 1.2, (len(plume), 1))
    bag.card(plume, right * .56 * s, up * 1.0 * s, ("reed1", "reed0"), normal, "sedge", .95, .8)
    # 车前一类贴地的宽叶，零零散散；路边踩过的地方也有
    n = int(w * d / 16)
    at = np.stack([x + rng.uniform(-.5, .5, n) * w, np.full(n, ground), z + rng.uniform(-.5, .5, n) * d], -1)
    at = at[(near.at(at[:, 0] / 6 + 90, at[:, 2] / 6) > .0) & (bag.field("tall", at) > .12) & (bag.field("edge", at) > .2)]
    q = ring_of(rng, len(at))
    s = rng.uniform(.30, .56, (len(at), 1))
    face = unit(np.array([0, 1., 0]) + rng.normal(0, .10, (len(at), 3)))
    bag.card(at + [0, .07, 0], q * s, np.cross(q, face) * s, "dock", (0, 1, 0), "fern", .92, .1, foot=.5)


# 每座岛几片高草：空草坪多的岛多几片
DRIFTS = {"A": 6, "B": 6, "C": 6, "D": 5, "E": 16, "F": 5, "G": 9, "H": 15, "S1": 3, "S2": 3, "S3": 3, "S4": 5}
BANKS = {"E": ("sedge", "barley", "shrub"), "G": ("shrub", "sedge"), "H": ("shrub", "sedge"), "D": ("shrub",), "S3": ("shrub",)}


def drifts(bag):
    """空草坪里成片的高草：挑离路、离实物都远的地方，顺着风向一长片；芯子高、边上矮，花开在一头。
    只是软的草，最高不过膝上一点，藏不住人；撤离点、任务点、头目站位附近不长。"""
    sid, rng = bag.sid, np.random.default_rng(seed(bag.sid, "drifts"))
    x, ground, z, w, d = geo.ISLANDS[sid]
    n = 6000
    at = np.stack([x + rng.uniform(-.5, .5, n) * w, np.full(n, ground), z + rng.uniform(-.5, .5, n) * d], -1)
    room = np.minimum.reduce([bag.field("clear", at), bag.field("edge", at), -bag.field("trail", at)])
    spots = np.array([m["position"] for m in geo.layout()["markers"] if m["island"] == sid], float)
    room = np.minimum(room, np.linalg.norm(at[:, None, [0, 2]] - spots[None, :, [0, 2]], axis=2).min(1) - 1.2)
    rank = np.where((room > 1.7) & (bag.field("tall", at) > .7), room + rng.uniform(0, 3.5, n), -1)
    made, kinds = [], THEME[sid]["flowers"]
    weight = np.array([k[2] for k in kinds], float)
    for k in np.argsort(-rank)[: int((rank > 0).sum())]:
        if len(made) == DRIFTS[sid]:
            break
        if any(np.hypot(*(at[k] - c)[[0, 2]]) < 8.0 for c in made):
            continue
        made.append(at[k])
        size = min(room[k] * .9, rng.uniform(1.9, 3.5))
        a, b, turn = size * rng.uniform(1.2, 1.7), size * rng.uniform(.58, .88), .528 + rng.normal(0, .4)
        q = rng.uniform(-1.2, 1.2, (int(a * b * 1.44 * 4 / .125), 2))
        way = np.arctan2(q[:, 1], q[:, 0])
        v = 1 - np.hypot(q[:, 0], q[:, 1]) / (1 + .24 * np.sin(way * 3 + rng.random() * 6) + .14 * np.sin(way * 5 + rng.random() * 6))
        keep = (v > 0) & (rng.random(len(q)) < np.clip(v * 3.5, .18, 1))
        q, v = q[keep], v[keep]
        u = q * (a, b)
        p = at[k] + np.stack([u[:, 0] * np.cos(turn) - u[:, 1] * np.sin(turn), 0 * v, u[:, 0] * np.sin(turn) + u[:, 1] * np.cos(turn)], -1)
        ok = (bag.field("tall", p) > .45) & (bag.field("clear", p) > .3)
        p, v, q = p[ok], v[ok], q[ok]
        tall = np.clip(v * 1.7, 0, 1)[:, None]
        clumps(bag, p, .24 + .26 * tall, .38 + .38 * tall, str(rng.choice(BANKS.get(sid, ("sedge", "shrub")))), .26)
        plume = p[(v > .35) & (rng.random(len(v)) < .07)]
        if len(plume):
            right, up, normal = stand(rng, len(plume), .40, .35)
            s = rng.uniform(.75, 1.05, (len(plume), 1))
            bag.card(plume, right * .56 * s, up * .95 * s, ("reed1", "reed0"), normal, "sedge", .95, .8)
        cell, palette, _ = kinds[rng.choice(len(kinds), p=weight / weight.sum())]
        if cell == "reed1":
            cell, palette = "five", "yellow"
        flowers(bag, p[(q[:, 0] > rng.uniform(-.1, .35)) & (rng.random(len(v)) < .42)] + [0, .10, 0], cell, palette, 1.15)
    return len(made)


def weeds(bag):
    """路上的杂草：路边一溜矮草、踩不到的角落几丛，石板缝里偶尔一小撮。"""
    rng, (x, ground, z, w, d) = bag.rng, geo.ISLANDS[bag.sid]
    near = geo.Noise(seed(bag.sid, "weeds"))
    n = int(w * d / 2.2)
    at = np.stack([x + rng.uniform(-.5, .5, n) * w, np.full(n, ground - .01), z + rng.uniform(-.5, .5, n) * d], -1)
    path, patch = bag.field("trail", at), near.at(at[:, 0] / 5.5, at[:, 2] / 5.5)
    ok = (bag.field("clear", at) > .1) & (bag.field("edge", at) > .3) & (bag.field("soil", at) < -.3)
    rim = ok & (path > -.55) & (path < .35) & (patch > -.10) & (rng.random(n) < .60)
    mid = ok & (path >= .30) & (patch > .38) & (rng.random(n) < .16)
    clumps(bag, at[rim], .16, .34)
    clumps(bag, at[mid], .12, .24)
    q = at[ok & (path > .0) & (path < 1.6) & (patch > .15) & (rng.random(n) < .10)]
    e = ring_of(rng, len(q))
    size = rng.uniform(.22, .55, (len(q), 1))
    bag.card(q + [0, .016, 0], e * size, np.cross(e, [0, 1., 0]) * size, "moss", (0, 1, 0), "moss", .9, 0, foot=.5)


def clumps(bag, at, low, high, palette="sedge", seeds=.10):
    """草丛：两片交叉的卡片，都从同一点长出来；少数带草籽。"""
    rng, n = bag.rng, len(at)
    if not n:
        return
    s = rng.uniform(low, high, (n, 1)) * np.where(rng.random((n, 1)) < .12, 1.35, 1)
    seeded = rng.random(n) < seeds
    for spin, dim in ((-.62, .74), (.35, 1.0)):
        right, up, normal = stand(rng, n, .46, .30)
        c, k = np.cos(spin), np.sin(spin)
        right = np.stack([right[:, 0] * c - right[:, 2] * k, right[:, 1], right[:, 0] * k + right[:, 2] * c], -1)
        right = unit(right - up * (right * up).sum(1, keepdims=True))
        for pick, cells in ((seeded, ("clump2",)), (~seeded, ("clump0", "clump1"))):
            bag.card(at[pick], (right * s * 1.1)[pick], (up * s * .92)[pick], cells, normal[pick], palette, dim, .75)


def fern(bag, at):
    rng = bag.rng
    for p in at:
        n = rng.integers(4, 7)
        a = rng.random() * 6.28 + np.arange(n) / n * 6.2832 + rng.normal(0, .2, n)
        out = np.stack([np.cos(a), np.zeros(n), np.sin(a)], -1)
        length = rng.uniform(.42, .72, (n, 1))
        up = unit(out + [0, .62, 0]) * length
        side = np.cross(unit(out + [0, .62, 0]), [0, 1., 0])
        bag.card(np.repeat(p[None], n, 0), unit(side) * length * .52, up, ("fern0", "fern1"), unit(out * .4 + [0, 1, 0]), "fern", 1, .35)


def shrubs(bag):
    """原来的灌木位：一圈斜枝加顶上几簇叶。"""
    sid, rng, ground = bag.sid, bag.rng, bag.ground
    m = geo.load("VIS_%s_Forest" % sid)
    label, count = geo.parts(m)
    low, high, tris = geo.boxes(m, label, count)
    spots = [((low[k] + high[k]) / 2, (high[k] - low[k])) for k in np.nonzero((tris == 42) & (low[:, 1] < ground + .4) & (low[:, 1] > ground - .5))[0]]
    for c, size in spots:
        shrub(bag, np.array([c[0], ground, c[2]]), max(size[0], size[2]) * .5 * 1.12, max(size[1], .7) * 1.12)
    return len(spots)


def shrub(bag, foot, r, tall):
    """一丛灌木：脚下在 foot，半径 r，高 tall。"""
    sid, rng, n = bag.sid, bag.rng, 11
    a = rng.random() * 6.28 + np.arange(n) / n * 6.2832 + rng.normal(0, .15, n)
    out = np.stack([np.cos(a), np.zeros(n), np.sin(a)], -1)
    up = unit(out * .72 + [0, 1, 0]) * tall * rng.uniform(.85, 1.15, (n, 1))
    bag.card(foot + out * r * .12, unit(np.cross(up, out)) * r * 1.15, up, ("spray0", "spray1"), unit(out * .55 + [0, 1, 0]), "shrub", .85, .4)
    blossom = rng.random() < .35
    crown(bag, [(foot + [0, tall * .62, 0], np.array([r * .78, tall * .40, r * .78]))], BROAD, "shrub", .55, .9, .35)
    if blossom:
        d = unit(rng.normal(0, 1, (26, 3)) + [0, .9, 0] + EYE)
        at = foot + [0, tall * .62, 0] + d * [r * .92, tall * .5, r * .92]
        cell, palette, _ = THEME[sid]["flowers"][rng.integers(len(THEME[sid]["flowers"]))]
        palette = palette if cell in ("daisy", "five", "poppy") else "pink"
        t = unit(np.cross(d, ring_of(rng, len(d))))
        bag.card(at, t * .15, np.cross(d, t) * .15, "five", d, palette, 1, .4, foot=.5)


def crops(bag):
    """青穗梯田：六块田，三块麦、一块油菜、一块卷心菜、一块薰衣草，顺着垄种，垄向与地表那层一致（东西向）。"""
    m = geo.load("VIS_C_GroundDetail_Soil")
    label, count = geo.parts(m)
    low, high, _ = geo.boxes(m, label, count)
    order = np.lexsort((low[:, 0], -low[:, 2]))
    plan = ("barley", "wheat", "canola", "barley", "cabbage", "lavender")
    rng = bag.rng
    for k, kind in zip(order, plan):
        a, b = low[k], high[k]
        row = .9
        # 地表那层的垄脊落在 .45 + .9k 上，庄稼种在脊上
        z = np.arange(np.ceil((a[2] - .45) / row) * row + .45, b[2], row if kind in ("cabbage", "lavender") else row / 2)
        pitch = {"cabbage": .74, "lavender": .36, "canola": .36}.get(kind, .33)
        x = np.arange(a[0] + .4, b[0] - .3, pitch)
        gx, gz = np.meshgrid(x, z)
        at = np.stack([gx.reshape(-1), np.full(gx.size, bag.ground + .04), gz.reshape(-1)], -1)
        at[:, [0, 2]] += rng.normal(0, .06 if kind == "cabbage" else .09, (len(at), 2))
        at = at[(bag.field("soil", at) > .45) & (bag.field("path", at) < -.35) & (bag.field("clear", at) > .3)]
        n = len(at)
        if kind in ("barley", "wheat"):
            right, up, normal = stand(rng, n, .38, .25)
            s = rng.uniform(.85, 1.15, (n, 1))
            bag.card(at, right * .70 * s, up * .66 * s, ("wheat0", "wheat1"), normal, kind, np.clip(rng.normal(.86, .12, n), .5, 1), .8)
        elif kind == "canola":
            right, up, normal = stand(rng, n, .42)
            bag.card(at, right * .50, up * .46, ("spray0", "spray1"), normal, "yellow", .85, .5)
            for _ in range(3):
                q = at + rng.normal(0, .12, (n, 3)) * (1, 0, 1) + np.array([0, 1, 0]) * rng.uniform(.30, .52, (n, 1))
                d = unit(np.array([0, 1., 0]) + EYE * .4 + rng.normal(0, .3, (n, 3)))
                t = unit(np.cross(d, ring_of(rng, n)))
                bag.card(q, t * .13, np.cross(d, t) * .13, "five", d, "yellow", 1, .7, foot=.5)
        elif kind == "lavender":
            for shift, shade in ((-.10, .72), (.06, 1.0)):
                right, up, normal = stand(rng, n, .42, .55)
                s = rng.uniform(.82, 1.18, (n, 1))
                bag.card(at + [0, 0, 1] * rng.normal(shift, .05, (n, 1)), right * .60 * s, up * .66 * s, "spike", normal, "lavender", shade, .6)
        else:
            cabbages(bag, at)


def cabbages(bag, at):
    rng = bag.rng
    for ring, (count, lean, size, lift) in enumerate(((6, 1.12, .36, .02), (5, .72, .29, .05), (4, .30, .22, .08))):
        for k in range(count):
            a = rng.random(len(at)) * .5 + (k + ring * .5) / count * 6.2832
            out = np.stack([np.cos(a), np.zeros(len(at)), np.sin(a)], -1)
            up = unit(out * np.sin(lean) + np.array([0, 1., 0]) * np.cos(lean)) * size
            side = np.stack([-np.sin(a), np.zeros(len(at)), np.cos(a)], -1) * size * .95
            bag.card(at + out * .02 + [0, lift, 0], side, up, "cabbage", unit(out * .5 + [0, 1, 0]), "cabbage", .70 + .15 * ring, .06)


def pond(bag):
    """水边：角上成丛的芦苇、岸线零星的草，水面一片片荷叶和几朵荷花。"""
    m = geo.load("VIS_%s_Water" % bag.sid)
    label, count = geo.parts(m)
    low, high, _ = geo.boxes(m, label, count)
    size = high - low
    rng = bag.rng
    for k in np.nonzero((size[:, 1] < .3) & (np.minimum(size[:, 0], size[:, 2]) > 4))[0]:
        a, b, level = low[k], high[k], high[k][1]
        pads = []
        for _ in range(int(size[k][0] * size[k][2] / 38) + 3):       # 荷叶成群，靠边多
            u, v = rng.random(2)
            if rng.random() < .75:
                u = np.where(rng.random() < .5, u * .22, 1 - u * .22)
            c = np.array([a[0] + u * size[k][0], a[2] + v * size[k][2]])
            for _ in range(rng.integers(3, 9)):
                r = rng.uniform(.30, .74)
                q = c + rng.normal(0, 1.25, 2)
                if not (a[0] + r < q[0] < b[0] - r and a[2] + r < q[1] < b[2] - r) or any(np.hypot(*(q - o)) < (r + s) * .86 for o, s in pads):
                    continue
                pads.append((q, r))
        for q, r in pads:
            d = ring_of(rng, 1)
            bag.card([[q[0], level + rng.uniform(.012, .03), q[1]]], d * r * 2, np.cross(d, [0, 1., 0]) * r * 2, "lily", (0, 1, 0), "lily", 1, 0, foot=.5)
            if rng.random() < .22:
                for i, (s, h) in enumerate(((.42, .06), (.32, .11), (.20, .15))):
                    d = ring_of(rng, 1)
                    face = unit(np.array([[0, 1., 0]]) + EYE * .15)
                    t = unit(np.cross(face, d))
                    bag.card([[q[0] + .1, level + h, q[1]]], t * s, np.cross(face, t) * s, "daisy" if i else "five", (0, 1, 0), "lily", .8 + .1 * i, 0, foot=.5)
        for q, r in list(pads):                                        # 荷叶边上、岸角的浮萍
            for _ in range(2):
                o = q + rng.normal(0, 1.0, 2)
                e = rng.uniform(.7, 1.5)
                if a[0] + e / 2 < o[0] < b[0] - e / 2 and a[2] + e / 2 < o[1] < b[2] - e / 2:
                    d = ring_of(rng, 1)
                    bag.card([[o[0], level + .006, o[1]]], d * e, np.cross(d, [0, 1., 0]) * e * rng.uniform(.6, 1), "moss", (0, 1, 0), "moss", .95, 0, foot=.5)
        for _ in range(int((size[k][0] + size[k][2]) * 1.1)):          # 芦苇
            side = rng.integers(4)
            u = rng.random()
            corner = rng.random() < .6
            u = (u * .18 if rng.random() < .5 else 1 - u * .18) if corner else u
            q = {0: (a[0] + u * size[k][0], a[2] + .25), 1: (a[0] + u * size[k][0], b[2] - .25), 2: (a[0] + .25, a[2] + u * size[k][2]), 3: (b[0] - .25, a[2] + u * size[k][2])}[int(side)]
            n = rng.integers(2, 6)
            at = np.stack([q[0] + rng.normal(0, .35, n), np.full(n, level - .02), q[1] + rng.normal(0, .35, n)], -1)
            at[:, 0], at[:, 2] = at[:, 0].clip(a[0] + .1, b[0] - .1), at[:, 2].clip(a[2] + .1, b[2] - .1)
            right, up, normal = stand(rng, n, .3, .4)
            s = rng.uniform(.75, 1.2, (n, 1))
            bag.card(at, right * .58 * s, up * 1.10 * s, ("reed0", "reed1"), normal, "sedge", .95, .8)


def along_of(out):
    return np.stack([-out[:, 2], np.zeros(len(out)), out[:, 0]], -1)


def edges(bag):
    """岸缘：草往外披，藤往下垂。"""
    r = np.load(geo.GEO.parent / ("rim_%s.npz" % bag.sid))
    rng = bag.rng
    p, out, wide, mouth, total = r["p"], r["out"], r["wide"], r["mouth"], float(r["total"])
    n = int(total / .30)
    i = rng.integers(0, len(p), n)
    i = i[(mouth[i] < .05) & (r["notch"][i] < .3)]
    n = len(i)
    o = wide[i] * rng.uniform(.62, 1.04, n)
    # 背着镜头的岸，草缘翻下去就看不见了：草种在翻下去之前，脚才埋得住
    away = -(out[i] @ np.array([.5, 0, -.866]))
    q = np.linspace(.1, 1.04, 48)[None]
    seen = q * wide[i][:, None] * away[:, None] - .70 * .30 * np.minimum(wide[i], 1.6)[:, None] * q ** 2.4
    crest = q[0][seen.argmax(1)] * wide[i]
    o = np.where(away > .05, np.minimum(o, crest * rng.uniform(.55, .92, n)), o)
    at = p[i] + out[i] * o[:, None] + np.roll(out[i], 1, 1) * 0
    along = np.stack([-out[i][:, 2], np.zeros(n), out[i][:, 0]], -1)
    at += along * rng.uniform(-.45, .45, (n, 1))
    h = -.30 * np.minimum(wide[i], 1.6) * (o / wide[i]) ** 2.4
    at[:, 1] = bag.ground + h - .06
    lean = rng.uniform(.5, 1.5, n)
    up = unit(np.array([0, 1., 0]) * np.cos(lean)[:, None] + out[i] * np.sin(lean)[:, None])
    s = rng.uniform(.42, .78, (n, 1))
    bag.card(at, along * s * 1.25, up * s, ("fringe0", "fringe1", "tuft"), unit(up * .3 + out[i] * .3 + [0, 1, 0]), "sedge", .95, .7)
    # 泉水两边：蕨、草丛
    bank = np.nonzero((r["calm"] > .25) & (r["notch"] < .35))[0]
    if len(bank):
        j = rng.choice(bank, 46)
        at = p[j] + out[j] * (wide[j] * rng.uniform(.12, .80, 46))[:, None] + along_of(out[j]) * rng.uniform(-.45, .45, (46, 1))
        at[:, 1] = bag.ground - .30 * np.minimum(wide[j], 1.6) * (np.linalg.norm((at - p[j])[:, [0, 2]], axis=1) / wide[j]) ** 2.4 - .02
        fern(bag, at[:20])
        clumps(bag, at[20:], .40, .70)
    # 垂藤：一簇一簇，长短不一
    grow = geo.Noise(seed(bag.sid, "vine"), round(total / 11))
    here = grow.at(r["s"] / total * grow.wrap)
    k = np.nonzero((here > .05) & (mouth < .05) & (r["notch"] < .1))[0]
    for j in k:
        for _ in range(1 + (here[j] > .5)):
            length = rng.uniform(1.6, 3.0) * (1 + 1.1 * max(here[j], 0))
            o = wide[j] * 1.02 + rng.uniform(.02, .20)
            side = np.array([-out[j][2], 0, out[j][0]])
            top = p[j] + out[j] * o + side * rng.uniform(-.5, .5)
            top[1] = bag.ground - .34 * min(wide[j], 1.6) - rng.uniform(.0, .25)
            down = unit(np.array([0, -1., 0]) + out[j] * rng.uniform(-.10, .14) + side * rng.normal(0, .08)) * length
            flower = THEME[bag.sid]["vine"] == "wisteria" and rng.random() < .45
            wide_ = rng.uniform(.75, 1.15) * (1 if not flower else .8)
            # 卡片的「上」是图集的上沿：从下端往上铺，风只吹动下端
            bag.hang(top, side * wide_, down * (1 if not flower else .55), ("wisteria0", "wisteria1") if flower else ("ivy0", "ivy1", "ivy2"),
                     unit(out[j] + [0, .7, 0]), "wisteria" if flower else "ivy")


def gardens(bag):
    """崖外小岛（几何见 rocks.py）：一棵小树、几丛蕨和花，岛缘垂一圈藤。"""
    import rocks
    rng = bag.rng
    for c, a, b, apex in rocks.cones(bag.sid):
        r = min(a, b)
        # 小树：偏一边长，干子歪向外
        lean = rng.random() * 6.2832
        foot = c + np.array([np.cos(lean) * r * .30, .10, np.sin(lean) * r * .30])
        tall = r * rng.uniform(.75, 1.0)
        bend = np.array([np.cos(lean), 0, np.sin(lean)]) * tall * .28
        q = np.linspace(0, 1, 7)[:, None]
        line = foot + np.array([0, 1, 0]) * tall * q + bend * q ** 2
        bag.bark(*tube(line, np.linspace(.20, .07, 7) * r / 3, 7, .55 + .45 * np.minimum(q[:, 0] * 4, 1)))
        top = line[-1]
        balls = [(top + [0, r * .10, 0], np.array([r * .42, r * .30, r * .42]))]
        for k in range(3):
            w = rng.random() * 6.2832
            balls.append((top + np.array([np.cos(w) * r * .32, rng.uniform(-.16, .08) * r, np.sin(w) * r * .32]), np.array([1, .75, 1]) * r * rng.uniform(.24, .32)))
        cells, palette = THEME[bag.sid]["leaf"]
        crown(bag, balls, cells, palette, .85, 1.0, .6)
        n = int(a * b * 2.2)
        w, d = rng.random(n) * 6.2832, rng.random(n) ** .5 * .92
        at = np.stack([c[0] + np.cos(w) * d * a, c[1] + .16 * (1 - d) + .02, c[2] + np.sin(w) * d * b], -1)
        right, up, normal = stand(rng, n, .5)
        rng.uniform(.34, .62, (n, 1))       # 占住这一段随机数，后面的花草才不挪位置
        clumps(bag, at, .42, .74)
        fern(bag, at[: max(3, n // 9)])
        cell, palette, _ = THEME[bag.sid]["flowers"][rng.integers(len(THEME[bag.sid]["flowers"]))]
        flowers(bag, at[-n // 3:], cell, palette)
        n = int((a + b) * 3.1)
        w = np.arange(n) / n * 6.2832 + rng.normal(0, .1, n)
        for k in range(n):
            out = np.array([np.cos(w[k]), 0, np.sin(w[k])])
            edge = c + np.array([out[0] * a, -.30, out[2] * b]) * np.array([1.12, 1, 1.12])
            side = np.array([-out[2], 0, out[0]])
            bag.hang(edge, side * rng.uniform(.6, 1.0), (np.array([0, -1., 0]) + out * rng.uniform(-.2, .05)) * rng.uniform(.9, 2.4), ("ivy0", "ivy1", "ivy2"), unit(out + [0, .7, 0]), "ivy")


def hang(self, top, right, down, cells, normal, palette):
    self.card(top + down, right, -down, cells, normal, palette, 1.0, .5)
    # 摆动在下端：把上下两头的风幅对调，遮蔽反过来
    at, p, n, c, t, shade = self.cards.pop()
    c[..., 1] = c[..., 1].max() * np.array([1, 1, 0, 0])
    self.cards.append((top[None], p, n, c, t, np.full(shade.shape, 1.0) * np.array([.75, .75, .6, .6])))


def field(self, name, at):
    """按位置取 ground.py 的原始数值（最近点）。"""
    f = self.frame
    q = np.floor(f.pixels(at)).astype(int).clip(0, f.size - 1)
    return self.fields[name][q[:, 1], q[:, 0]].astype(float)


Bag.hang, Bag.field = hang, field


def climb(bag, tri):
    """爬墙的藤：照旧藤叶占的地方铺叶，往下垂几条。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    n = unit(f + 1e-9)
    n = np.where((n @ EYE)[:, None] < 0, -n, n)                 # 旧叶是单片，正反不论
    coat(bag, tri, unit(n + EYE * .5), .34, "shrub", 1.0, float(tri[..., 1].min()) - .6)
    q = tri.reshape(-1, 3)
    low, high = q.min(0), q.max(0)
    for _ in range(max(2, int((high[1] - low[1]) * 1.6))):
        at = q[bag.rng.integers(len(q))]
        length = float(np.clip(at[1] - low[1] + .2, .5, 1.5))
        side = unit(np.array([-EYE[2], 0, EYE[0]]))
        bag.hang(at + EYE * .10, side * bag.rng.uniform(.40, .65), (np.array([0, -1., 0]) + side * bag.rng.normal(0, .08)) * length, ("ivy0", "ivy1", "ivy2"), unit(EYE + [0, .6, 0]), "ivy")


def make(sid):
    import bodies
    import facade
    bag = Bag(sid)
    bag.frame = geo.Frame(sid)
    bag.fields = dict(np.load(geo.GEO.parent / ("field_%s.npz" % sid)))
    trees(bag)
    if sid == "D":
        great(bag)
    rootwork.grow(bag)
    n = shrubs(bag)
    meadow(bag)
    drifts(bag)
    if sid == "C":
        crops(bag)
    if sid in ("F", "S1"):
        pond(bag)
    weeds(bag)
    edges(bag)
    gardens(bag)
    leafage(bag)
    lumps(bag)
    tubs(bag)
    for foot, r, tall in facade.bushes(sid):                    # 放在最后：前面各样的随机数不挪位置
        shrub(bag, foot, r, tall)
    bush, vine = bodies.greens(sid)                             # 旧房子墙角、花盆里的灌木和爬墙的藤
    for foot, r, tall in bush:
        shrub(bag, foot, r, tall)
    for tri in vine:
        climb(bag, tri)
    return "%s shrubs %d, cells %d, %d verts, %d tris" % ((sid, n) + tuple(bag.write()))


def palette():
    image = np.zeros((4, 32, 3), np.uint8)
    for i, colors in enumerate(PALETTE.values()):
        image[:, i] = [rgb(c) for c in colors]
    # 行：0 叶暗、1 叶亮、2 花暗、3 花亮（图片第一行 = v 最大，所以倒着存）
    Image.fromarray(image[::-1]).save(geo.OUT / "palette.png")


if __name__ == "__main__":
    palette()
    with ProcessPoolExecutor(2) as pool:
        for line in pool.map(make, sys.argv[1:] or geo.ISLANDS):
            print(line, flush=True)
