"""望月川第四批美术：最常见、最显眼的摆件重做造型。

沙袋、草垛、灌木、绿篱、花坛、石堆、树……全图每样一两百件，以前是几何块面拼的，镜头一近就露馅。
每个函数收 (宽, 高, 深) 米和种子，返回以底面中心为原点、单位米、颜色已上好的 Shape；外形收在原来的盒子里，
碰撞、掩体高度和可走范围都不变。枝叶可以比盒子略外伸（树冠本来就在头顶）。
"""
import functools
import math

import numpy as np
from scipy import ndimage

import moonwatch_art4_shapes as S
from moonwatch_art4_nature import linear

TAU = 2 * math.pi


def paint(p, color, vary=0.0, rng=None):
    c = linear(color) if isinstance(color, str) else np.asarray(color)
    k = 1 + (rng.uniform(-vary, vary) if vary else 0)
    return p._replace(tint=np.clip(p.tint * c * k, 0, 1))


def as_class(p, cls):
    return p._replace(cls=np.full(len(p.pos), cls, "u1"))


def pick(rng, colors, weight=None):
    return colors[rng.choice(len(colors), p=weight)]


# ---------------------------------------------------------------- 基本件
@functools.lru_cache(None)
def slab(b=.03, x=1.0, y=1.0, z=1.0, cls=S.CONCRETE):
    """倒角长方体，尺寸为米，中心在原点。棱边一圈斜面，主面平、棱上反光。"""
    h = np.array([x, y, z]) / 2
    b = min(b, h.min() * .45)
    pos, nor, tri = [], [], []
    index = {}
    for ax in range(3):
        for s in (-1, 1):
            n = np.zeros(3)
            n[ax] = s
            u, v = [k for k in range(3) if k != ax]
            for su in (-1, 1):
                for sv in (-1, 1):
                    p = np.zeros(3)
                    p[ax], p[u], p[v] = s * h[ax], su * (h[u] - b), sv * (h[v] - b)
                    key = [0, 0, 0]
                    key[ax], key[u], key[v] = 2 * s, su, sv
                    index[tuple(key)] = len(pos)
                    pos.append(p)
                    nor.append(n)
            q = []
            for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                key = [0, 0, 0]
                key[ax], key[u], key[v] = 2 * s, su, sv
                q.append(index[tuple(key)])
            tri += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]
    def at(ax, signs):
        key = list(signs)
        key[ax] *= 2
        return index[tuple(key)]
    for a in range(3):
        u, v = [k for k in range(3) if k != a]
        for su in (-1, 1):
            for sv in (-1, 1):
                lo, hi = [0, 0, 0], [0, 0, 0]
                lo[a], hi[a] = -1, 1
                lo[u] = hi[u] = su
                lo[v] = hi[v] = sv
                q = [at(u, lo), at(u, hi), at(v, hi), at(v, lo)]
                tri += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                k = (sx, sy, sz)
                tri.append((at(0, k), at(1, k), at(2, k)))
    pos, nor = np.array(pos), np.array(nor)
    tone = .82 + .18 * np.clip(pos[:, 1] / h[1] * .5 + .5, 0, 1)
    p = S.shape(pos, nor, tone, S.outward(pos, np.array(tri), nor), cls)
    down = np.cross(pos[p.tri[:, 1]] - pos[p.tri[:, 0]], pos[p.tri[:, 2]] - pos[p.tri[:, 0]])
    return p._replace(tri=p.tri[S.unit(down)[:, 1] > -.95])


@functools.lru_cache(None)
def sack(seed, sides=7):
    """一只装满的袋子：长 1、高 1、深 1 的扁枕头，两头扎紧，中间塌一点。"""
    rng = np.random.default_rng(seed + 6000)
    rings = [(-.5, .34, .56), (-.30, .96, .95), (.30, .97, .96), (.5, .34, .56)]
    a = np.arange(sides) / sides * TAU
    pos, tone = [], []
    for x, k, s in rings:
        r = 1 + rng.uniform(-.05, .05, sides)
        c, d = np.cos(a), np.sin(a)
        # 超椭圆截面：上下扁、四角圆
        q = (np.abs(c) ** 2.8 + np.abs(d) ** 2.8) ** (-1 / 2.8)
        pos.append(np.stack([np.full(sides, x) + rng.uniform(-.012, .012, sides), d * q * .5 * k * r, c * q * .5 * k * r], -1))
        tone.append(np.full(sides, .78 + .24 * s) * (1 + .10 * d))
    pos = np.concatenate(pos)
    m = len(rings)
    tri = [q for i in range(m - 1) for j in range(sides) for q in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))]
    tri += [(0, j, j + 1) for j in range(1, sides - 1)] + [((m - 1) * sides, (m - 1) * sides + j, (m - 1) * sides + j + 1) for j in range(1, sides - 1)]
    nor = pos / np.array([.5, .5, .5]) ** 2
    nor[:, 0] = np.repeat([-1.2, -.45, .45, 1.2], sides)
    tri = S.outward(pos, np.array(tri), S.unit(nor))
    face = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]])
    tri = tri[S.unit(face)[:, 1] > -.75]                           # 底面压在下一层上，看不见
    return S.shape(pos, nor, np.concatenate(tone), tri, S.FABRIC)


@functools.lru_cache(None)
def tyre(sides=10):
    """轮胎：外径 1、厚 1，平放。胎肩圆，胎口往里翻。"""
    a = np.arange(sides) / sides * TAU
    rings = [(.26, .30, -.6, .7, .55), (.30, .47, -.5, 1, .85), (.44, .50, .5, 1, 1.05), (.5, .30, 1, .35, .95), (.5, -.30, 1, -.35, .75), (.44, -.5, .5, -1, .6)]
    pos = np.concatenate([np.stack([np.cos(a) * r, np.full(sides, y), np.sin(a) * r], -1) for r, y, _, _, _ in rings])
    nor = np.concatenate([np.stack([np.cos(a) * nx, np.full(sides, ny), np.sin(a) * nx], -1) for _, _, nx, ny, _ in rings])
    tone = np.repeat([t for *_, t in rings], sides)
    m = len(rings)
    tri = [q for i in range(m - 1) for j in range(sides) for q in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))]
    # 胎里：从胎口往下一圈黑
    base = len(pos)
    inner = np.stack([np.cos(a) * .30, np.full(sides, -.3), np.sin(a) * .30], -1)
    pos, nor, tone = np.concatenate([pos, inner]), np.concatenate([nor, np.stack([-np.cos(a), np.full(sides, .4), -np.sin(a)], -1)]), np.concatenate([tone, np.full(sides, .16)])
    tri += [q for j in range(sides) for q in ((j, base + j, (j + 1) % sides), ((j + 1) % sides, base + j, base + (j + 1) % sides))]
    return S.shape(pos, nor, tone, S.outward(pos, np.array(tri), nor), S.RUBBER)


@functools.lru_cache(None)
def tread(blocks=13):
    """工程车轮胎：外径 1、厚 1，平放。胎肩上花纹块一凸一凹，胎侧有一道棱，胎口往里翻。"""
    sides = blocks * 2
    a = np.arange(sides) / sides * TAU + np.where(np.arange(sides) % 2, .10, -.10) * TAU / sides
    lug = np.where((np.arange(sides) // 1) % 2, 1.0, .952)
    rows = [(.270, .26, -1, .25, .50, 0), (.300, .46, -.4, 1, .85, 0), (.385, .50, 0, 1, .98, 0), (.400, .47, .3, 1, .80, 0), (.452, .47, .4, 1, 1.08, .5), (.494, .33, 1, .30, 1.12, 1), (.500, 0, 1, 0, .72, 1), (.494, -.33, 1, -.3, .80, 1), (.450, -.50, .5, -1, .5, .5)]
    r = np.array([q[0] * (1 - q[5] * (1 - lug)) for q in rows])
    pos = np.concatenate([np.stack([np.cos(a) * r[i], np.full(sides, q[1]), np.sin(a) * r[i]], -1) for i, q in enumerate(rows)])
    nor = np.concatenate([np.stack([np.cos(a) * q[2], np.full(sides, q[3]), np.sin(a) * q[2]], -1) for q in rows])
    tone = np.concatenate([q[4] * np.where(lug < 1, 1 - .34 * q[5], 1.0) for q in rows])
    m = len(rows)
    tri = [q for i in range(m - 1) for j in range(sides) for q in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))]
    base = len(pos)
    inner = np.stack([np.cos(a) * .33, np.full(sides, -.4), np.sin(a) * .33], -1)
    pos, nor, tone = np.concatenate([pos, inner]), np.concatenate([nor, np.stack([-np.cos(a), np.zeros(sides), -np.sin(a)], -1)]), np.concatenate([tone, np.full(sides, .16)])
    tri += [q for j in range(sides) for q in ((j, base + j, (j + 1) % sides), ((j + 1) % sides, base + j, base + (j + 1) % sides))]
    return S.shape(pos, S.unit(nor), tone, S.outward(pos, np.array(tri), nor), S.RUBBER)


@functools.lru_cache(None)
def mound(seed, cls, sides=12):
    """一堆散料：底面直径 1、高 1，坡面有起伏。"""
    rng = np.random.default_rng(seed + 7000)
    a = np.arange(sides) / sides * TAU
    rows = [(.5, 0, .62), (.42, .20, .82), (.27, .55, .95), (.11, .88, 1.05)]
    pos, tone = [], []
    for r, y, t in rows:
        k = 1 + rng.uniform(-.07, .07, sides)
        pos.append(np.stack([np.cos(a) * r * k, np.maximum(y + rng.uniform(-.04, .04, sides) * (y > 0), 0), np.sin(a) * r * k], -1))
        tone.append(np.full(sides, t))
    pos.append(np.array([[rng.normal(0, .02), 1, rng.normal(0, .02)]]))
    tone.append([1.08])
    pos = np.concatenate(pos)
    tri = [q for i in range(3) for j in range(sides) for q in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))]
    tri += [(3 * sides + j, 4 * sides, 3 * sides + (j + 1) % sides) for j in range(sides)]
    nor = np.concatenate([np.stack([np.cos(a), np.full(sides, .9), np.sin(a)], -1)] * 4 + [S.UP[None]])
    return S.shape(pos, nor, np.concatenate(tone), S.outward(pos, np.array(tri), nor), cls)


@functools.lru_cache(None)
def log(seed, sides=9, rings=4, cls=S.BARK):
    """一段圆木（沿 x，长 1，直径 1）：树皮略有粗细，端面另做浅色年轮。"""
    rng = np.random.default_rng(seed + 7600)
    a = np.arange(sides) / sides * TAU
    pos, tone = [], []
    for i in range(rings):
        r = .5 * (1 + rng.uniform(-.05, .05, sides)) * rng.uniform(.95, 1.0)
        pos.append(np.stack([np.full(sides, i / (rings - 1) - .5), np.sin(a) * r, np.cos(a) * r], -1))
        tone.append(.78 + .22 * np.clip(np.sin(a), 0, 1) + rng.uniform(-.04, .04, sides))
    body = np.concatenate(pos)
    nor = np.tile(np.stack([np.zeros(sides), np.sin(a), np.cos(a)], -1), (rings, 1))
    tri = np.array([q for i in range(rings - 1) for j in range(sides) for q in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))])
    parts = [S.shape(body, nor, np.concatenate(tone), S.outward(body, tri, nor), cls)]
    for s in (-1, 1):
        ring = pos[0 if s < 0 else -1]
        p = np.concatenate([ring, [[s * .5, 0, 0]]])
        n = np.tile([s, 0, 0], (sides + 1, 1)).astype("f8")
        t = np.array([(j, (j + 1) % sides, sides) for j in range(sides)])
        parts.append(S.shape(p, n, np.concatenate([np.full(sides, 1.15), [1.75]]) * np.ones(sides + 1), S.outward(p, t, n), S.WOOD))
    return S.join(parts)


@functools.lru_cache(None)
def stake(sides=5):
    """篱笆桩、竹竿：细长的小件，只留一圈侧面和一个顶。"""
    a = np.arange(sides) / sides * TAU
    ring = lambda y, r: np.stack([np.cos(a) * r, np.full(sides, y), np.sin(a) * r], -1)
    pos = np.concatenate([ring(-.5, .5), ring(.46, .44), [[0, .5, 0]]])
    nor = np.concatenate([np.stack([np.cos(a), np.zeros(sides), np.sin(a)], -1), np.stack([np.cos(a), np.full(sides, .6), np.sin(a)], -1), [[0, 1, 0]]])
    tri = [q for j in range(sides) for q in ((j, sides + j, (j + 1) % sides), ((j + 1) % sides, sides + j, sides + (j + 1) % sides), (sides + j, 2 * sides, sides + (j + 1) % sides))]
    return S.shape(pos, nor, np.array([.66] * sides + [1.02] * sides + [1.2]), S.outward(pos, np.array(tri), nor), S.BARK)


# ---------------------------------------------------------------- 植物
GREENS = ("4a6530", "56733a", "3f5c34", "62793a")
AUTUMN = ("96552f", "a8753a", "7f4730", "7c7c3c", "5b7139", "6a7739")


def haystack(size, seed):
    rng = np.random.default_rng(seed)
    p = paint(S.haystack(seed % 6), pick(rng, ("a3905f", "ac986a", "96875c")), .06, rng)
    return S.place(p, scale=(size[0] * .935, size[1], size[2] * .935), yaw=rng.uniform(0, TAU))


def bush_ball(size, seed):
    rng = np.random.default_rng(seed)
    p = paint(S.bush(seed % 12, 9, 3), pick(rng, GREENS), .08, rng)
    return S.place(p, (0, size[1] / 2, 0), (size[0] * 1.04, size[1], size[2] * 1.04), rng.uniform(0, TAU))


def hedge(size, seed):
    """修剪过的绿篱：四壁一层压一层的叶瓣，顶上修平但有起伏，几处新梢冒头。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    a, b = x / 2 - .06, z / 2 - .06
    run, at = S.oblong(a, b, .20)
    n = max(int(run / .30), 10)
    parts = []
    for hem, top, out, inner, shade in ((.05, .42, -.05, -.16, (.40, .74, .56)), (.30, .66, .00, -.13, (.46, .90, .64)), (.56, .88, .015, -.12, (.54, 1.02, .72)), (.80, .985, -.01, -.24, (1.02, 1.14, .84))):
        parts.append(S.fringe(rng, at, n, (inner, top * y), (out, hem * y), .07, .045, shade, .45))
    # 顶面：错开的一片片叶团，边上略低
    nx, nz = max(int(x / .42), 3), max(int(z / .38), 2)
    for i in range(nx):
        for j in range(nz):
            u, v = ((i + .5 + rng.uniform(-.2, .2)) / nx - .5) * (x - .22), ((j + .5 + rng.uniform(-.15, .15)) / nz - .5) * (z - .22)
            r = rng.uniform(.27, .34)
            h = y * rng.uniform(.955, 1.0)
            q = S.skirt(rng, 6, None, (r, h - .085), (u, v), .14, .022, rng.uniform(0, 6.28), (1.10, 1.06, .80), 1.6, h)
            parts.append(q)
    p = S.warm(S.join(parts), tips=(1.06, 1.03, .78), gaps=(.84, .94, 1.04))
    p = paint(p, pick(rng, ("587438", "617e40", "526d38")), .05, rng)
    pos = p.pos.copy()
    pos[:, 1] = np.clip(pos[:, 1], 0, y * 1.02)
    return S.settle(p, pos)


def fern(size, seed):
    rng = np.random.default_rng(seed)
    parts = []
    for i, (x, z, k) in enumerate(((0, 0, 1.0), (.26, .18, .66), (-.24, .22, .60), (.02, -.28, .62))):
        q = paint(S.spray((seed + i * 3) % 10, 13 if i == 0 else 9), pick(rng, ("4f7034", "5d7c3a", "466631")), .08, rng)
        parts.append(S.place(q, (x * size[0], size[1] * .46 * k, z * size[2]), (size[0] * k, size[1] * .92 * k, size[2] * k), rng.uniform(0, TAU)))
    return S.join(parts)


def blossom(rng, color, r):
    """一小团花：五瓣加花心，远看就是一个有明暗的花球。"""
    a = np.arange(5) / 5 * TAU + rng.uniform(0, TAU)
    b = a + TAU / 10
    pos = np.concatenate([np.stack([np.cos(a), np.full(5, .28), np.sin(a)], -1), np.stack([np.cos(b) * .62, np.full(5, .05), np.sin(b) * .62], -1), [[0, .42, 0]]]) * r
    tri = np.array([q for i in range(5) for q in ((10, i, 5 + i), (10, 5 + (i + 4) % 5, i))])
    nor = np.concatenate([np.stack([np.cos(a) * .5, np.ones(5), np.sin(a) * .5], -1), np.stack([np.cos(b) * .8, np.ones(5), np.sin(b) * .8], -1), [[0, 1, 0]]])
    return paint(S.shape(pos, nor, np.array([1.12] * 5 + [.72] * 5 + [.9]), S.outward(pos, tri, nor), S.LEAVES), color, .08, rng)


def flowering(size, seed, colors=("c65f7a", "d88aa0", "b84f66", "e0c2c8"), greens=GREENS, clumps=3, flowers=7, bloom=1.0):
    rng = np.random.default_rng(seed)
    parts = []
    for i in range(clumps):
        a = i / clumps * TAU + rng.uniform(-.4, .4)
        k = rng.uniform(.56, .68)
        at = np.array([math.cos(a) * size[0] * .20, 0, math.sin(a) * size[2] * .20])
        s = np.array([size[0] * k, size[1] * rng.uniform(.82, 1.0), size[2] * k])
        parts.append(S.place(paint(S.bush(20 + int(rng.integers(12)), 7, 2), pick(rng, greens), .08, rng), at + [0, s[1] / 2, 0], s, rng.uniform(0, TAU)))
        color = pick(rng, colors)
        for _ in range(flowers):
            b, u = rng.uniform(0, TAU), rng.uniform(.25, .92)
            q = np.array([math.cos(b) * u, math.sqrt(max(1 - u * u, 0)), math.sin(b) * u]) * s / 2
            parts.append(S.place(blossom(rng, color, rng.uniform(.10, .15) * bloom), at + [0, s[1] / 2, 0] + q * 1.0))
    return S.join(parts)


def flowerbed(size, seed):
    """花坛：石条围边，土面微拱，一排排花。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    rim = pick(rng, ("8d8a83", "9b968b", "7c7d7c"))
    parts, w, top = [], .17, y * .52
    for sx in (-1, 1):
        n = max(int(z / 1.1), 1)
        for i in range(n):
            parts.append(S.place(paint(slab(.035, w, top, z / n - .012, S.CONCRETE), rim, .07, rng), (sx * (x / 2 - w / 2), top / 2, ((i + .5) / n - .5) * z)))
        n = max(int((x - 2 * w) / 1.2), 1)
        for i in range(n):
            parts.append(S.place(paint(slab(.035, (x - 2 * w) / n - .012, top, w, S.CONCRETE), rim, .07, rng), (((i + .5) / n - .5) * (x - 2 * w), top / 2, sx * (z / 2 - w / 2))))
    nx, nz = max(int(x / .8), 2), 3
    g = np.array([[(i / nx - .5) * (x - 2 * w), top * (.80 + .16 * math.sin(math.pi * i / nx) * math.sin(math.pi * j / nz)), (j / nz - .5) * (z - 2 * w)] for i in range(nx + 1) for j in range(nz + 1)])
    t = np.array([q for i in range(nx) for j in range(nz) for q in ((i * (nz + 1) + j, i * (nz + 1) + j + 1, (i + 1) * (nz + 1) + j + 1), (i * (nz + 1) + j, (i + 1) * (nz + 1) + j + 1, (i + 1) * (nz + 1) + j))])
    parts.append(paint(S.shape(g, np.tile(S.UP, (len(g), 1)), rng.uniform(.88, 1.05, len(g)), S.outward(g, t, np.tile(S.UP, (len(g), 1))), S.CLODS), "4c3a2a"))
    colors = [("d2574a", "e8b54a"), ("e6dcc8", "c9607d"), ("e39a3c", "d9d2bf"), ("b95a86", "e7e0cf")][seed % 4]
    cols, rows = max(int(x / .74), 3), max(int(z / .72), 1)
    for i in range(cols):
        for j in range(rows):
            u, v = ((i + .5) / cols - .5) * (x - .5) + rng.normal(0, .03), ((j + .5) / rows - .5) * (z - .5) + rng.normal(0, .03)
            h = y - top * .85
            parts.append(S.place(paint(S.bush(20 + int(rng.integers(12)), 6, 2), pick(rng, GREENS), .08, rng), (u, top * .85 + h * .40, v), (.64, h * .85, .60), rng.uniform(0, TAU)))
            for k in range(3):
                a = rng.uniform(0, TAU)
                parts.append(S.place(blossom(rng, colors[(i + j) % 2], rng.uniform(.085, .12)), (u + math.cos(a) * .13, top * .85 + h * rng.uniform(.74, .84), v + math.sin(a) * .13)))
    return S.join(parts)


def veggies(size, seed):
    """菜畦：矮竹篱围着，两垄菜。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = []
    for sx in (-1, 1):
        for i in range(max(int(x / .34), 4) + 1):
            parts.append(S.place(paint(stake(), "8f7440", .10, rng), ((i / max(int(x / .34), 4) - .5) * (x - .08), y * .30, sx * (z / 2 - .04)), (.055, y * .6 * rng.uniform(.9, 1.1), .055)))
        for i in range(1, max(int(z / .34), 3)):
            parts.append(S.place(paint(stake(), "8f7440", .10, rng), (sx * (x / 2 - .04), y * .30, (i / max(int(z / .34), 3) - .5) * (z - .08)), (.055, y * .6 * rng.uniform(.9, 1.1), .055)))
        parts.append(S.place(paint(stake(), "a08349"), (0, y * .42, sx * (z / 2 - .035)), (.05, x, .05), roll=math.pi / 2))
        parts.append(S.place(paint(stake(), "a08349"), (sx * (x / 2 - .035), y * .42, 0), (.05, z, .05), pitch=math.pi / 2))
    for j in (-1, 1):
        parts.append(S.place(paint(S.place(as_class(S.pebble(1), S.CLODS), scale=(x * .94, .30, z * .42)), "553f2c"), (0, .03, j * z * .22)))
        n = max(int(x / .46), 4)
        for i in range(n):
            leaf = pick(rng, ("7d9a4c", "8fa858", "5f8240"))
            parts.append(S.place(paint(S.bush(20 + int(rng.integers(12)), 6, 2), leaf, .08, rng), (((i + .5) / n - .5) * (x * .9), .27, j * z * .22), (.42, .30, .42), rng.uniform(0, TAU)))
    return S.join(parts)


def broadleaf(size, seed):
    """野漆树：细高的树干，树冠分成几团，秋色深浅不一。"""
    rng = np.random.default_rng(seed)
    h = size[1]
    w = 2.9 * h / 9
    color = pick(rng, AUTUMN, (.16, .14, .08, .20, .24, .18))
    parts = [S.place(paint(S.trunk(seed % 8, 7, 1.9, .55), "5b4636", .08, rng), (0, h * .33, 0), (size[0] * .62, h * .66, size[2] * .62), rng.uniform(0, TAU))]
    lean = rng.normal(0, .12, 2)
    for i, (y, k, off) in enumerate(((.50, .84, .30), (.60, .74, .34), (.70, .92, .10), (.82, .66, .16), (.92, .44, .04))):
        a = i * 2.4 + rng.uniform(-.4, .4)
        s = np.array([w * k, h * .235 * (.8 + .3 * k), w * k]) * rng.uniform(.94, 1.08)
        parts.append(S.place(paint(S.bush(40 + int(rng.integers(10)), 9, 3), color, .12, rng), (math.cos(a) * w * off + lean[0] * y, h * y, math.sin(a) * w * off + lean[1] * y), s, rng.uniform(0, TAU)))
    return S.join(parts)


def conifer(size, seed):
    """老杉树：六层针叶，下宽上尖，尖上亮。"""
    rng = np.random.default_rng(seed)
    h = size[1]
    w = 3.0 * h / 9 * rng.uniform(.9, 1.08)
    base = np.array(linear(pick(rng, ("34573b", "3f623d", "3a5b43"))))
    parts = [S.place(paint(S.trunk(seed % 8, 7, 1.8, .7), "57402f", .08, rng), (0, h * .16, 0), (size[0] * .60, h * .32, size[2] * .60), rng.uniform(0, TAU))]
    for i in range(6):
        k = i / 5
        r = w * (1 - .80 * k ** 1.12)
        t = h * (.27 - .06 * k)
        parts.append(S.place(paint(S.tier(int(rng.integers(14)), 9 if i < 3 else 7, i == 5), base * (.98 + .5 * k) * np.array([1 + .35 * k, 1 + .12 * k, 1 - .1 * k]), .05, rng), (rng.normal(0, .02), h * (.235 + .655 * k) + t * .10, rng.normal(0, .02)), (r, t, r), rng.uniform(0, TAU)))
    return S.join(parts)


def bamboo(size, seed):
    rng = np.random.default_rng(seed)
    parts = []
    for i in range(9):
        a, r = rng.uniform(0, TAU), rng.uniform(.05, .36)
        x, z, h = math.cos(a) * r * size[0], math.sin(a) * r * size[2], size[1] * rng.uniform(.9, 1.5)
        parts.append(S.place(paint(S.cane(0), pick(rng, ("7c8f3e", "a09a4c")), .08, rng), (x, h / 2, z), (.12, h, .12)))
        for k in (.62, .84, 1.0):
            parts.append(S.place(paint(S.spray(int(rng.integers(10)), 8), pick(rng, ("6f8c38", "839c42", "567436")), .1, rng), (x + rng.normal(0, .1), h * k, z + rng.normal(0, .1)), (1.05, .6, 1.05), rng.uniform(0, TAU)))
    return S.join(parts)


def wildflowers(size, seed):
    rng = np.random.default_rng(seed)
    parts = [fern(np.array(size) * [1, .9, 1], seed)]
    for _ in range(12):
        parts.append(S.place(blossom(rng, pick(rng, ("e2c04e", "e4ddca", "c9707f", "9c7fb8")), rng.uniform(.09, .13)), (rng.uniform(-.42, .42) * size[0], size[1] * rng.uniform(.55, .95), rng.uniform(-.42, .42) * size[2])))
    return S.join(parts)


# ---------------------------------------------------------------- 石与土
# 几块石头各占哪儿，跟着原碰撞摆：(名义尺寸, [(x0, x1, 底, 顶, z0, z1)])，单位米
CAIRN = {
    "长苔的大石头": ((2.5, 1.8, 2), [(-1.25, .55, -.06, .84, -1, 1), (.05, 1.25, -.06, .76, -.94, .97), (-1.17, .60, .25, 1.42, -.66, .90), (.58, 1.18, .25, 1.05, -.60, .34), (-1.10, .31, .80, 1.76, -.44, .79)]),
    "山岩": ((2.5, 1.6, 2), [(-1.25, .45, -.06, .60, -1, 1), (-.05, 1.25, -.06, .55, -.95, 1), (-1.18, .36, .10, 1.18, -.91, .77), (.38, 1.20, .10, .87, -.59, .92), (.58, 1.15, .40, 1.14, -.28, .87), (-1.03, .16, .60, 1.52, -.87, .09)]),
    "景观石": ((2.5, 1.6, 2), [(-1.25, .50, -.06, .58, -1, 1), (0, 1.25, -.06, .54, -.95, .96), (-1.20, .40, .05, 1.34, -.90, .77), (.46, 1.23, .05, .95, -.46, .79), (-1.13, .07, .60, 1.60, -.47, .65)]),
    "塌方落石": ((2, 1.2, 2), [(-1, .27, -.06, .39, -.82, 1), (-.87, .26, -.02, .96, -.44, .95), (-.43, .21, .50, 1.19, -.08, .81), (-.68, -.10, -.05, .55, -.76, -.42), (.27, 1, -.06, .61, -.15, .93), (.34, .91, .10, .80, -.06, .59), (.18, .89, -.06, .34, -1, -.18)]),
    "抛石堆": ((3, 1.5, 3), [(-1.5, -.45, -.08, .47, -.75, .72), (-1.15, .10, -.08, .44, -1.5, -.60), (-1.15, .15, -.08, .47, .62, 1.5), (0, 1.15, -.08, .45, -1.48, -.62), (.52, 1.5, -.08, .46, -.72, .70), (.02, 1.18, -.08, .46, .60, 1.48), (-.60, .75, -.05, .46, -.80, .80),
                          (-1.23, -.25, .10, .98, -.79, .50), (-.95, .54, .10, 1.02, .10, 1.25), (-.45, .54, .10, .96, -.75, .30), (.59, 1.46, .10, .82, -.35, .76), (-.22, .88, .10, .76, -1.36, -.66), (-1.08, .19, .60, 1.34, -.26, .84), (-.86, -.07, .90, 1.49, .05, .77)]),
    "弃置窑皮块": ((2.5, 1.3, 2), [(-1.25, .75, -.05, .47, -.74, 1), (.62, 1.25, -.05, .65, -.74, .42), (-1.08, .48, .25, .87, -1, .44), (-.85, .78, .25, .68, .40, .92), (-1.03, -.13, .60, 1.30, -.67, .31), (-.16, .38, .60, 1.07, -.80, .04)]),
    "乱石垒的哨位": ((2.5, 1, 1), [(.66, 1.27, -.05, .42, -.30, .12), (.70, 1.25, -.05, .40, .06, .48), (.10, .68, -.05, .43, -.50, .02), (-.42, .16, -.05, .42, -.50, -.04), (-.38, .24, -.05, .43, -.06, .50), (.18, .67, -.05, .41, 0, .50), (-.86, -.40, -.05, .44, -.46, .06), (-1.25, -.82, -.05, .43, -.46, .02), (-1.22, -.74, -.05, .44, 0, .43), (-.78, -.38, -.05, .43, .02, .44),
                              (.57, 1.17, .34, .86, -.32, .48), (-.17, .22, .34, .74, -.48, .31), (.16, .60, .34, .73, -.46, .30), (-1.24, -.68, .34, .77, -.44, .06), (-1.20, -.64, .34, .76, .02, .50), (-.72, -.16, .34, .76, -.42, .49), (-.18, .41, .62, .86, -.18, .36), (-1.02, -.56, .66, 1.02, -.40, .27), (-.62, -.20, .66, 1.0, -.38, .25)]),
}


BROAD = {"长苔的大石头": (-1.25, 1.25, -1, 1), "山岩": (-1.25, 1.25, -1, 1), "景观石": (-1.25, 1.25, -1, 1), "抛石堆": (-1.5, 1.5, -1.5, 1.5)}      # 最底下一层原来是整块的，几块石头合起来填满它


def boulders(name, colors, green=.6, cls=None, square=False):
    """一组石头，每块照着原碰撞的那一块码：人撞到的和看见的是同一块。原碰撞是八角的，四个角往里收；square：原来就是方块。"""
    nominal, spots = CAIRN[name]

    def make(size, seed):
        rng = np.random.default_rng(seed)
        k = np.asarray(size, "f8") / nominal
        parts = []
        for box in spots:
            low, high = np.array(box[::2]), np.array(box[1::2])
            big = np.ptp(np.stack([low, high]), 0)[[0, 2]].max() > 1.0
            q = S.place(S.rock(int(rng.integers(14)), 7, .8, .075) if big else S.rock(40 + int(rng.integers(10)), 5, .8, .10), yaw=int(rng.integers(4)) * math.pi / 2)
            slack = (high - low) * [.03, 0, .03] + [.015, 0, .015]     # 石头是圆角，比方盒子略放大一点才贴得住
            a, b = q.pos.min(0), q.pos.max(0)
            fit = (high - low + 2 * slack) / (b - a)
            pos = (q.pos - a) * fit + low - slack
            if not square:
                x0, x1, z0, z1 = BROAD[name] if name in BROAD and box[2] < 0 else (box[0], box[1], box[4], box[5])
                mid, half = np.array([x0 + x1, 0, z0 + z1]) / 2, np.array([x1 - x0, 2, z1 - z0]) / 2
                r = np.hypot((pos[:, 0] - mid[0]) / half[0], (pos[:, 2] - mid[2]) / half[2])
                pos[:, [0, 2]] = mid[[0, 2]] + (pos[:, [0, 2]] - mid[[0, 2]]) * np.minimum(1, 1.03 / np.maximum(r, .01))[:, None]
            q = q._replace(pos=pos * k, normal=S.unit(q.normal / (fit * k)))
            parts.append(paint(as_class(q, cls) if cls else q, pick(rng, colors), .06, rng))
        p = S.join(parts)
        m = np.clip((p.normal[:, 1] - .62) / .3, 0, 1)[:, None] * green * rng.uniform(.5, 1.0)
        return p._replace(tint=p.tint * (1 - m) + linear("56612f") * m)
    return make


WARM = ("8a8378", "767269", "9a9284", "6d6a65")
COOL = ("70757a", "82868a", "62686e", "8a8c8b")


# 散料堆原碰撞的几级台阶：(名义尺寸, [(x0, x1, 底, 顶, z0, z1)])，每级都是八角的
PILE = {
    "砂石料堆": ((4, 1.6, 4), [(-2, 2, 0, .53, -2, 2), (.78, 1.94, .53, .83, -.44, .98), (-1.64, .72, .53, 1.09, -.98, 1.66), (-.30, 1.18, .53, .74, -1.80, -.92), (-1.44, .26, 1.09, 1.41, -.26, 1.17), (-1.14, -.10, 1.41, 1.60, .20, 1.12)]),
    "碎石堆": ((4, 1.2, 4), [(-2, 2, 0, .41, -2, 2), (.30, 1.06, .41, .58, -1.54, -.78), (.76, 1.88, .41, .64, -.34, .78), (-1.64, .76, .41, .74, -1.04, 1.36), (-1.32, .12, .74, 1.02, -.36, 1.08), (-.26, .54, .74, 1.01, -.88, -.08), (-1.22, -.30, 1.02, 1.20, -.14, .78)]),
    "煤堆": ((3, 1.4, 3), [(-1.5, 1.5, 0, .46, -1.5, 1.5), (-1.23, .54, .46, .95, -.73, 1.24), (.58, 1.45, .46, .73, -.33, .74), (-.22, .89, .46, .65, -1.35, -.69), (-1.08, .19, .95, 1.23, -.19, .88), (-.86, -.07, 1.23, 1.40, .15, .84)]),
    "锯末堆": ((3, 1, 3), [(-1.5, 1.5, 0, .35, -1.5, 1.5), (-1.38, 1.14, .35, .60, -.96, 1.38), (.07, .83, .35, .50, -1.41, -.81), (-1.20, .48, .60, .81, -.61, 1.10), (-.98, -.13, .81, 1, -.32, .62)]),
    "谷堆": ((3, 1.6, 3), [(-1.5, 1.5, 0, .44, -1.5, 1.5), (-1.19, 1.40, .43, .82, -1.23, 1.23), (-.84, 1.29, .81, 1.13, -1.08, .81), (-.39, .93, 1.12, 1.38, -.91, .50), (-.07, .70, 1.37, 1.54, -.59, .04), (.02, .61, 1.53, 1.60, -.52, -.04)]),
    "灰堆": ((3, .6, 3), [(-1.5, 1.5, 0, .19, -1.5, 1.5), (-1.42, 1.09, .19, .29, -1.21, 1.30), (-1.20, .65, .29, .60, -.81, 1.05)]),
    "鹅卵石堆": ((2, .6, 2), [(-1, 1, 0, .21, -1, 1), (-.15, .59, .21, .29, -.90, -.46), (-.82, .36, .21, .41, -.49, .83), (.39, .97, .21, .33, -.22, .49), (-.72, .13, .41, .53, -.13, .58), (-.57, -.05, .53, .60, .10, .56)]),
    "树皮堆": ((2, .8, 2), [(-1, 1, 0, .29, -1, 1), (-.97, .81, .29, .50, -.87, .87), (-.77, .81, .50, .66, -.58, .60), (-.47, .27, .69, .80, .17, .55)]),
}


@functools.lru_cache(None)
def slope(name, seed):
    """散料堆的高低：贴着那几级台阶抹平，再加一点起伏。→ (高度格, 格子起点)，5 厘米一格。"""
    (w, _, d), steps = PILE[name]
    rng = np.random.default_rng(seed + 7100)
    X, Z = np.meshgrid(np.arange(-w / 2 - .5, w / 2 + .5, .05), np.arange(-d / 2 - .5, d / 2 + .5, .05), indexing="ij")
    h = np.zeros(X.shape)
    for x0, x1, low, high, z0, z1 in steps:
        a, b = (x1 - x0) / 2, (z1 - z0) / 2
        r = np.hypot((X - (x0 + x1) / 2) / a, (Z - (z0 + z1) / 2) / b)
        t = np.clip(((.93 if low < .05 else .97) - r) * (a + b) / 2 / (.26 if low < .05 else .42) + .5, 0, 1)
        h = np.maximum(h, np.where(t > 0, low + (high - low) * t * t * (3 - 2 * t), 0))
    h = ndimage.gaussian_filter(h, 1.5)
    wave = sum(np.sin(X * rng.uniform(2, 7) + Z * rng.uniform(-6, 6) + rng.uniform(0, TAU)) for _ in range(5))
    return h + wave * .012 * np.clip(h / .25, 0, 1), np.array([X[0, 0], Z[0, 0]])


def lie(name, seed, x, z):
    """这一点的坡面有多高（名义尺寸，米）。"""
    h, start = slope(name, seed)
    return ndimage.map_coordinates(h, [(np.atleast_1d(x) - start[0]) / .05, (np.atleast_1d(z) - start[1]) / .05], order=1, mode="nearest")


@functools.lru_cache(None)
def pile_shape(name, cls, seed, sides=24):
    (w, top, d), _ = PILE[name]
    a = np.arange(sides) / sides * TAU
    rows = [1 + .32 / w, 1 + .10 / w, 1 - .10 / w, .90, .78, .63, .46, .28, .12]
    x, z = (np.concatenate([np.concatenate([c * r * m / 2 for r in rows]), [0]]) for c, m in ((np.cos(a), w), (np.sin(a), d)))
    y = lie(name, seed, x, z)
    y[:sides] = -.05
    e = .04
    nor = np.stack([lie(name, seed, x - e, z) - lie(name, seed, x + e, z), np.full(len(x), 2 * e), lie(name, seed, x, z - e) - lie(name, seed, x, z + e)], -1)
    hollow = (lie(name, seed, x - .2, z) + lie(name, seed, x + .2, z) + lie(name, seed, x, z - .2) + lie(name, seed, x, z + .2)) / 4 - y
    tone = np.clip(.72 + .34 * (np.maximum(y, 0) / top) ** .7 - .9 * hollow, .5, 1.12)
    n = len(rows)
    tri = [q for i in range(n - 1) for j in range(sides) for q in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))]
    tri += [((n - 1) * sides + j, n * sides, (n - 1) * sides + (j + 1) % sides) for j in range(sides)]
    pos = np.stack([x, y, z], -1)
    return S.shape(pos, S.unit(nor), tone, S.outward(pos, np.array(tri), nor), cls)


def pile(name, cls, colors, lumps=0):
    """一堆散料：坡脚就在人撞得到的地方。lumps：坡上零星几块大的。"""
    def make(size, seed):
        rng = np.random.default_rng(seed)
        color, form = pick(rng, colors), seed % 5
        (w, _, d), _ = PILE[name]
        k = np.asarray(size, "f8") / PILE[name][0]
        parts = [S.place(paint(pile_shape(name, cls, form), color, .06, rng), scale=k)]
        for _ in range(lumps):
            a, r, t = rng.uniform(0, TAU), rng.uniform(.35, .90), rng.uniform(.14, .30)
            x, z = math.cos(a) * r * w / 2, math.sin(a) * r * d / 2
            parts.append(S.place(paint(S.rock(40 + int(rng.integers(10)), 5, .8, .10), color, .15, rng), np.array([x, lie(name, form, x, z)[0] + t * .16, z]) * k, (t, t * .8, t), rng.uniform(0, TAU)))
        return S.join(parts)
    return make


def heap(cls, colors, lumps=0):
    def make(size, seed):
        rng = np.random.default_rng(seed)
        color = pick(rng, colors)
        parts = [S.place(paint(mound(seed % 6, cls), color, .06, rng), scale=size, yaw=rng.uniform(0, TAU))]
        for _ in range(lumps):
            a, r = rng.uniform(0, TAU), rng.uniform(.30, .50)
            s = rng.uniform(.14, .30)
            parts.append(S.place(paint(S.rock(40 + int(rng.integers(10)), 5, .8, .10), color, .15, rng), (math.cos(a) * r * size[0], (1 - r * 1.8) * size[1] * .4 + s * .3, math.sin(a) * r * size[2]), (s, s * .8, s), rng.uniform(0, TAU)))
        return S.join(parts)
    return make


# ---------------------------------------------------------------- 袋子、轮胎、木头
def sacks(length, height, colors, dirty=.5, fallen=False):
    """按尺寸码一垛袋子：上下错缝，越往下越脏。fallen：顶上一头的袋子破了口、瘪下去，沙子摊在上面，两只滚到脚边。"""
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = size
        rows = max(int(round(y / height)), 1)
        deep = max(int(round(z / .52)), 1)
        parts = []
        for r in range(rows):
            n = max(int(round(x / length)), 1)
            short = r == rows - 1 and rows > 2 and n > 2
            for d in range(deep):
                shift = (r + d) % 2 * .5
                for i in range(n - (1 if short else 0)):
                    if 0 < d < deep - 1 and 0 < i < n - 1 and r < rows - 2:
                        continue
                    u = (i + .5 + (.5 if short else 0)) / n - .5
                    w = x / n
                    at = u * x + (shift - .25) * w * .36
                    s = (min(w * 1.05, x), y / rows * 1.26, z / deep * 1.06)
                    at = max(min(at, x / 2 - s[0] * .48), -x / 2 + s[0] * .48)
                    q = paint(sack(int(rng.integers(8))), pick(rng, colors), .10, rng)
                    flat = fallen and r == rows - 1 and i >= (n - 1) * .5
                    mid = (r + .34) * y / rows if flat else (r + .5) * y / rows
                    q = S.place(q, (at, mid, ((d + .5) / deep - .5) * z), (s[0] * 1.04, s[1] * .62, s[2]) if flat else s, rng.normal(0, .05), 0, rng.normal(-.05 if flat else 0, .03), tint=1 - dirty * .35 * (1 - (r + .5) / rows))
                    parts.append(q)
        if fallen:
            top = (rows - 1) * y / rows
            for v in (-.24, .25):                                       # 塌的那头：两只瘪袋子，当中摊着漏出来的沙
                parts.append(S.place(paint(sack(int(rng.integers(8))), pick(rng, colors), .10, rng), (x * .385, top + height * .24, v * z), (length * .78, height * .78, z * .50), rng.normal(0, .12), 0, rng.normal(-.06, .03)))
            parts.append(S.place(paint(mound(int(rng.integers(6)), S.DIRT), "94815c", .08, rng), (x * .24, top + height * .30, 0), (length * .95, height * .62, z * .62), rng.uniform(0, TAU)))
            for u, v, t in ((.36, .34, .5), (.18, -.40, -.3)):
                parts.append(S.place(paint(sack(int(rng.integers(8))), pick(rng, colors), .10, rng), (u * x, height * .44, v * z), (length * .86, height, .42), t, 0, rng.normal(0, .05), tint=.85))
        p = S.join(parts)
        pos = p.pos.copy()
        pos[:, 1], pos[:, 2] = np.clip(pos[:, 1], 0, y * 1.03), np.clip(pos[:, 2], -z * .62, z * .62)
        return S.settle(p, pos)
    return make


def crenel(colors, worn=False):
    """哨位的沙袋：底下一整排，两头各码高两层，中间留出架枪的口子。worn：袋子旧了瘪了，长了草。"""
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = np.asarray(size, "f8") / (3, 1.2, 1)
        sink, parts = .93 if worn else 1.0, []

        def lay(at, s, yaw=0.0, dark=1.0):
            q = paint(sack(int(rng.integers(8))), pick(rng, colors), .10, rng)
            turn = rng.normal(0, .045)
            if yaw:
                s, turn = (s[2], s[1], s[0]), turn + math.pi / 2
            parts.append(S.place(q, (at[0] * x, at[1] * y, at[2] * z), (s[0] * (z if yaw else x), s[1] * y, s[2] * (x if yaw else z)), turn, 0, rng.normal(0, .03), tint=dark))

        for d in (-1, 1):                                           # 底下一层，两排错缝
            for i in range(4 if d > 0 else 3):
                u, w = ((i - 1) * 1.0, 1.04) if d < 0 else ((-1.25, .52), (-.50, 1.04), (.50, 1.04), (1.25, .52))[i]
                lay((u, .22, d * .245), (w, .52, .54), dark=.74)
        for e in (-1, 1):                                           # 两头：第二层横着码，第三层顺着码
            for i in (-1, 1):
                lay((e * (1.12 + i * .20), .60, .02), (.42, .50, .97), 1, .88)
                lay((e * 1.15, .96 * sink, .065 + i * .205), (.70, .44 * sink, .45))
        for i in (-1, 1):                                           # 中间第二层只码外侧一排，顶上再搭一只瘪的
            lay((i * .37, .60, -.17), (.80, .50, .66), dark=.90)
        lay((.05, .885, -.18), (1.05, .20, .55), dark=1.02)
        if worn:
            for i in range(int(rng.integers(5, 9))):
                parts.append(S.place(wisps(rng, (0, 0, 0), 3, .20), (rng.uniform(-1.3, 1.3) * x, .40 * y, rng.uniform(.10, .42) * z)))
        p = S.join(parts)
        pos = p.pos.copy()
        pos[:, 1] = np.clip(pos[:, 1], -.02, None)
        p = S.settle(p, pos)
        if worn:
            m = np.clip((p.normal[:, 1] - .6) / .35, 0, 1) * np.clip(np.sin(p.pos[:, 0] * 2.3 + seed) + .5, 0, 1) * .55 * (p.cls == S.FABRIC)
            p = p._replace(tint=(p.tint * (1 - m[:, None]) + linear("5a6334") * m[:, None]) * np.where(p.cls == S.FABRIC, .90, 1)[:, None])
        return p
    return make


def tyres(size, seed):
    """一摞装载机的旧轮胎，胎面一圈花纹块，压得一高一低；最上面那只歪一点，胎里积着土长了草。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    rows = max(int(round(y / .40)), 2)
    h, parts = y * .985 / rows, []
    for r in range(rows):
        d = np.array([x, z]) * (.985 if r % 2 == 0 else .955) * rng.uniform(.985, 1.0)
        q = paint(tread(), pick(rng, ("34363a", "2b2d31", "3d3d3c", "45433f")), .10, rng)
        tilt = .014 if r < rows - 1 else .03
        parts.append(S.place(q, (rng.normal(0, .012), (r + .5) * h, rng.normal(0, .012)), (d[0], h * 1.02, d[1]), rng.uniform(0, TAU), rng.normal(0, tilt), rng.normal(0, tilt)))
    parts.append(S.place(paint(mound(int(rng.integers(6)), S.DIRT), "6d5a42", .08, rng), (0, y - h * .72, 0), (x * .60, h * .40, z * .60), rng.uniform(0, TAU)))
    for i in range(int(rng.integers(3, 7))):
        parts.append(S.place(wisps(rng, (0, 0, 0), 3, .24), (rng.normal(0, .10) * x, y - h * .45, rng.normal(0, .10) * z)))
    return S.join(parts)


def fallen(size, seed):
    """倒木：一根带断枝的老树干，上面长苔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    d = min(y, z)
    parts = [S.place(paint(log(seed % 6, 9, 6), "5f4b3a", .08, rng), (0, d * .47, 0), (x * .98, d * .98, d * .98), 0, 0, rng.normal(0, .008))]
    for i in range(4):
        u = rng.uniform(-.38, .42)
        a = rng.uniform(-.9, .9)
        parts.append(S.place(paint(log(int(rng.integers(6)), 6, 2), "57432f", .1, rng), (u * x, d * .62, math.sin(a) * d * .42), (.55 * d + .2, d * .22, d * .22), 0, a, 1.0 + rng.uniform(-.3, .3)))
    p = S.join(parts)
    k = np.clip((p.normal[:, 1] - .6) / .35, 0, 1) * np.clip(np.sin(p.pos[:, 0] * 2.1 + seed) * .8 + .35, 0, 1) * (p.cls == S.BARK)
    return p._replace(tint=p.tint * (1 - .8 * k[:, None]) + linear("566c30") * .8 * k[:, None])


def stump(size, seed):
    rng = np.random.default_rng(seed)
    x, y, z = size
    d = min(x, z)
    trunk = S.trunk(seed % 8, 9, 1.28, .98)
    parts = [S.place(paint(trunk, "5a4433", .08, rng), (0, y / 2, 0), (d * .80, y, d * .80), rng.uniform(0, TAU))]
    top = parts[0].pos[18:27]
    c = top.mean(0)
    for k, (f, t, lift) in enumerate(((1.0, .80, 0), (.90, 1.22, .008), (.45, 1.05, .010))):
        ring = c + (top - c) * f + [0, lift, 0]
        p = np.concatenate([ring, [c + [0, lift, 0]]])
        nor = np.tile(S.UP, (len(p), 1))
        tri = np.array([(j, (j + 1) % 9, 9) for j in range(9)])
        parts.append(paint(S.shape(p, nor, np.full(10, t), S.outward(p, tri, nor), S.WOOD), "a37b4c"))
    return S.join(parts)


def logs(color="6a5140", radius=.16):
    """一垛圆木 / 柴火：端面朝外，层层错开。"""
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = size
        r = min(radius * max(x, z) ** .5, y / 3.2)
        long_ = x >= z
        run, wide = (x, z) if long_ else (z, x)
        parts, row, h = [], 0, r
        while h + r * .8 <= y * 1.02 and row < 7:
            n = max(int((wide - r * (row % 2)) / (2 * r)), 1)
            for i in range(n):
                q = paint(log(int(rng.integers(6)), 7, 2), color, .16, rng)
                k = rng.uniform(.9, 1.04)
                off = ((i + .5) / n - .5) * (wide - r * (row % 2))
                parts.append(S.place(q, (rng.normal(0, .02), h, off) if long_ else (off, h, rng.normal(0, .02)), (run * rng.uniform(.94, 1.0), 2 * r * k, 2 * r * k), 0 if long_ else math.pi / 2))
            h += r * 1.74
            row += 1
        return S.join(parts)
    return make


def firewood(size, seed):
    """柴火垛：一捆捆扎好的柴，下四中三上二码成斜坡，端面朝外；底下垫两根枕木，边上钉一根挡桩。原碰撞就是这九捆。"""
    rng = np.random.default_rng(seed)
    k = np.asarray(size, "f8") / (2, 1.5, 1)
    color, parts = pick(rng, ("7a5c42", "86674a", "6d5340")), []
    for z in (-.33, .33):
        parts.append(S.place(paint(log(int(rng.integers(6)), 6, 2), "5b4636", .08, rng), np.array([0, .085, z]) * k, np.array([1.98, .17, .17]) * k))
    parts.append(S.place(paint(log(int(rng.integers(6)), 5, 2), "6a4f38", .08, rng), np.array([-1.09, .72, -.60]) * k, np.array([1.42, .09, .09]) * k, 0, 0, math.pi / 2 - .03))
    spots = [(0, 0)] + [(math.cos(a), math.sin(a)) for a in np.arange(6) * TAU / 6 + math.pi / 6]
    for row, (start, count, high) in enumerate(((-.69, 4, .43), (-.45, 3, .84), (-.21, 2, 1.25))):
        for i in range(count):
            at = np.array([start + i * .48 + (.24 if row == 9 else 0), high, -.04 if (i + row) % 2 else .04])
            turn, r = rng.uniform(0, 1), .080
            for u, v in spots:
                c, s = math.cos(turn), math.sin(turn)
                q = paint(log(int(rng.integers(6)), 5, 2), color, .18, rng)
                thick = 2 * r * rng.uniform(.90, 1.12)
                parts.append(S.place(q, (at + [(u * c - v * s) * 2 * r, (u * s + v * c) * 2 * r, rng.normal(0, .012)]) * k, np.array([.91 * rng.uniform(.95, 1.0), thick, thick]) * [k[2], k[1], k[0]], math.pi / 2))
            for z in (-.24, .24):                                   # 两道草绳
                parts.append(S.place(paint(turned([(.245, -.018, .8), (.256, 0, 1.1), (.245, .018, .9)], 9, "a58f5e", S.STRAW), "a58f5e", .06, rng), (at + [0, 0, z]) * k, k, 0, math.pi / 2))
    return S.join(parts)


# ---------------------------------------------------------------- 换装：同款扎堆的摆件换几件样子，外廓不变，碰撞照旧对得上
def wheel(r, wide):
    """轮子（轴沿 z）：外胎加一块生锈的轮辐盘。"""
    q = S.place(paint(tyre(9), "2f3033"), (0, 0, 0), (2 * r, wide, 2 * r), 0, math.pi / 2)
    a = np.arange(9) / 9 * TAU
    hub = np.concatenate([np.stack([np.cos(a) * r * .55, np.sin(a) * r * .55, np.full(9, wide * .42)], -1), [[0, 0, wide * .50]]])
    hub = np.concatenate([hub, hub * [1, 1, -1]])
    nor = np.concatenate([np.tile([0, 0, 1.0], (10, 1)), np.tile([0, 0, -1.0], (10, 1))])
    tri = np.array([t for i in range(9) for t in ((i, (i + 1) % 9, 9), (10 + i, 10 + (i + 1) % 9, 19))])
    return S.join([q, paint(S.shape(hub, nor, np.concatenate([np.full(9, .72), [1.1]] * 2), S.outward(hub, tri, nor), S.RUST), "7d6a58")])


def tarp(profile, colors, stripes=None, lumps=.02, step=.19, lift=.05, wheels=None, ropes=2, lash="b7a988", under=None):
    """盖着篷布的东西：x 长向。profile(u) 给出 -1..1 处的顶高（占总高的比例）；四周垂到离地 lift 米、打竖褶，横着勒几道绳；wheels 给出轮轴位置（占半长的比例）和半径。
    stripes：彩条布，[(颜色, 宽米)...] 循环；每条单独一组顶点，边是利落的。"""
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = size
        a, b = x * .5 - .06, z * .5 - .06
        # 沿长向的站位：彩条布按条宽走，其余等分
        if stripes:
            cuts, band, u, i = [-a], [], -a - rng.uniform(0, .2), 0
            while u < a:
                u += stripes[i % len(stripes)][1]
                if u > -a:
                    cuts.append(min(u, a))
                    band.append(i % len(stripes))
                i += 1
        else:
            n = max(int(round(2 * a / step)), 5)
            cuts, band = list(np.linspace(-a, a, n + 1)), None
        cuts = np.array(cuts)
        # 一条横断面：左垂边 → 顶 → 右垂边；t 是顶上的位置，d 是往下垂了多少
        t = np.array([-1, -1, -1, -1, -.82, -.35, .1, .5, .86, 1, 1, 1, 1])
        d = np.array([1, .62, .28, .06, 0, 0, 0, 0, 0, .06, .28, .62, 1])
        ph = rng.uniform(0, TAU, 6)
        wave = lambda s: .30 * np.sin(s * 4.1 + ph[0]) + .42 * np.sin(s * 12.6 + ph[1]) + .28 * np.sin(s * 19.4 + ph[2])
        bump = lambda u, v: np.sin(u * 3.1 + ph[3]) * np.cos(v * 4.3 + ph[4]) * .6 + np.sin(u * 7.7 + v * 5.1 + ph[5]) * .4

        def section(u):
            """世界里 x = u 处的断面，(13, 3)；离两头多近决定下垂。"""
            k = u / a
            top = profile(max(min(k, 1), -1)) * y
            zz = t * b
            h = top * (1 - .06 * np.abs(t) ** 3) + lumps * y * bump(u, zz) - .018 * np.abs(np.sin(u * 4.1 + ph[1]))
            fold = wave(u + zz * .3)
            low = lift + .02 + .075 * (fold + 1) * .5
            hh = np.where(d > 0, h * (1 - d) + low * d, h)
            out = np.sign(t) * (d > .02) * (.010 + d * .034 + np.sqrt(d) * .042 * fold)
            return np.stack([np.full(13, u), np.minimum(hh, y), zz + out], -1), .5 + .5 * fold

        def ends(sign):
            """两头的垂边：把最后一道断面的顶部往下拉。"""
            rows, tones = [], []
            last, _ = section(sign * a)
            for q in (.10, .35, .68, 1.0):
                fold = wave(last[:, 2] * 1.3 + 2.0 + sign)
                low = lift + .02 + .075 * (fold + 1) * .5
                p = last.copy()
                p[:, 1] = last[:, 1] * (1 - q) + np.minimum(low, last[:, 1]) * q
                p[:, 0] = sign * (a + .010 + q * .034 + math.sqrt(q) * .042 * fold) - sign * .05 * (np.abs(t) > .95) * q
                rows.append(p)
                tones.append(.5 + .5 * fold)
            return rows, tones

        def sheet(rows, tones, color):
            """几道断面缝成一块布。rows: 每道 (13,3)。"""
            pos = np.concatenate(rows)
            m, w = len(rows), 13
            i = np.arange(m * w).reshape(m, w)
            p0, p1, p2, p3 = i[:-1, :-1].ravel(), i[1:, :-1].ravel(), i[1:, 1:].ravel(), i[:-1, 1:].ravel()
            alt = (np.arange(len(p0)) + np.arange(len(p0)) // (w - 1)) % 2 == 0
            tri = np.concatenate([np.where(alt[:, None], np.stack([p0, p1, p2], 1), np.stack([p0, p1, p3], 1)), np.where(alt[:, None], np.stack([p0, p2, p3], 1), np.stack([p1, p2, p3], 1))])
            return pos, tri, np.concatenate(tones), np.tile(color, (len(pos), 1)) if np.ndim(color) == 1 else color

        cloth = linear(pick(rng, colors)) if colors else None
        parts = []
        if stripes:
            for i in range(len(cuts) - 1):
                (r0, f0), (r1, f1) = section(cuts[i]), section(cuts[i + 1])
                parts.append(sheet([r0, r1], [f0, f1], linear(stripes[band[i]][0])))
            for sign, k in ((-1, band[0]), (1, band[-1])):
                rows, tones = ends(sign)
                (r0, f0) = section(sign * a)
                parts.append(sheet([r0] + rows, [f0] + tones, linear(stripes[k][0])))
        else:
            rows, tones = zip(*(section(u) for u in cuts))
            (la, ta), (lb, tb) = ends(-1), ends(1)
            parts.append(sheet(la[::-1] + list(rows) + lb, ta[::-1] + list(tones) + tb, cloth))
        base, P, T, F, C = 0, [], [], [], []
        for pos, tri, fold, col in parts:
            P.append(pos)
            T.append(tri + base)
            F.append(fold)
            C.append(col)
            base += len(pos)
        P, T, F, C = np.concatenate(P), np.concatenate(T), np.concatenate(F), np.concatenate(C)
        inside = np.array([0, y * .35, 0])
        T = S.outward(P, T, S.unit(P - inside * [1, 1, 1] - np.stack([P[:, 0] * .7, np.zeros(len(P)), np.zeros(len(P))], -1)))
        face = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
        good = np.linalg.norm(face, axis=1) > 1e-6
        T, face = T[good], face[good]
        # 重合的点（条与条之间、垂边接缝）共用法线，布面连续
        _, same = np.unique(np.rint(P * 500).astype("i4"), axis=0, return_inverse=True)
        same = same.reshape(-1)
        total = np.zeros((same.max() + 1, 3))
        for k in range(3):
            np.add.at(total, same[T[:, k]], face)
        nor = S.unit(total[same])
        steep = 1 - np.clip(nor[:, 1], 0, 1)
        tone = (1.05 - .20 * steep + .46 * (F - .5) * steep) * (1 + .09 * bump(P[:, 0] * 1.7, P[:, 2] * 1.7))
        mud = np.clip(1 - (P[:, 1] - lift) / .30, 0, 1)[:, None] * .42
        tint = np.clip(C * tone[:, None] * (1 - mud) + linear("675841") * mud, 0, 1)
        out = [S.shape(P, nor, np.ones(len(P)), S.outward(P, T, nor), S.FABRIC)._replace(tint=tint)]
        # 勒布的绳子：贴着断面走，往外浮一点
        for i in range(ropes):
            u = (-.62 + 1.24 * i / max(ropes - 1, 1)) * a if ropes > 1 else 0
            line, _ = section(u)
            n = np.stack([np.zeros(13), np.where(np.abs(t) < .9, 1.0, .35 * (d < .1)), np.sign(t) * (np.abs(t) > .9)], -1)
            line = line + S.unit(n) * .014
            wide = np.array([.022, 0, 0])
            pos = np.concatenate([line - wide, line + S.unit(n) * .014, line + wide])
            tri = np.array([q for k in (0, 13) for j in range(12) for q in ((k + j, k + 13 + j, k + j + 1), (k + j + 1, k + 13 + j, k + 14 + j))])
            nn = np.tile(S.unit(n), (3, 1)) + np.repeat([[-.7, 0, 0], [0, 0, 0], [.7, 0, 0]], 13, 0)
            out.append(paint(S.shape(pos, nn, np.repeat([.7, 1.0, .8], 13), S.outward(pos, tri, nn), S.STRAW), lash))
        if wheels:
            spots, r = wheels
            for k in spots:
                for side in (-1, 1):
                    out.append(S.place(wheel(r, .17), (k * a, r, side * (b - .10))))
        if under == "cage":                                        # 布没盖到底：露着笼脚、底框和一截铁栏
            iron, h = linear("5c5f58"), lift + .16
            for sx in (-1, 1):
                for sz in (-1, 1):
                    out.append(wares.chip(.07, h, .07, iron, S.METAL, (sx * (a - .06), h / 2, sz * (b - .06))))
            for q in (-1, 1):
                out += [wares.chip(2 * a - .10, .06, .05, iron, S.METAL, (0, .13, q * (b - .06))), wares.chip(.05, .06, 2 * b - .10, iron, S.METAL, (q * (a - .06), .13, 0))]
                out += [wares.rod((u, .13, q * (b - .06)), (u, h, q * (b - .06)), .013, "7d827a", S.METAL, 5, False) for u in np.linspace(-a + .20, a - .20, max(int(a * 2 / .17), 4))]
                out += [wares.rod((q * (a - .06), .13, w), (q * (a - .06), h, w), .013, "7d827a", S.METAL, 5, False) for w in np.linspace(-b + .20, b - .20, max(int(b * 2 / .17), 4))]
            out.append(wares.chip(2 * a - .12, .05, 2 * b - .12, "4f3f2e", S.PLANKS, (0, .12, 0)))
            out.append(wares.chip(2 * a - .34, h - .14, 2 * b - .34, "14120f", S.RUBBER, (0, .14 + (h - .14) / 2, 0)))
        elif under == "pallet":                                    # 垫在底下的木托盘
            c = linear(pick(rng, ("8a6d48", "7a6144")))
            out += [wares.chip(2 * a + .04, .07, .10, c * .85, S.WOOD, (0, .035, q * (b - .06))) for q in (-1, 0, 1)]
            n = max(int(2 * a / .30), 3)
            out += [wares.chip(2 * a / n * .78, .035, 2 * b + .03, c * rng.uniform(.85, 1.1), S.PLANKS, (((i + .5) / n - .5) * 2 * a, .088, 0)) for i in range(n)]
        return S.join(out)
    return make


def hump(*points):
    xs, ys = np.array(points).T
    return lambda u: float(np.interp(u, xs, ys))


def shut_umbrella(size, seed):
    """收起来的遮阳伞：圆桌、伞杆、扎紧的伞布，三只凳子推在桌子底下。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    a = np.arange(9) / 9 * TAU
    def disc(r, h, thick, color, cls=S.PAINT):
        ring = np.stack([np.cos(a) * r, np.full(9, h), np.sin(a) * r], -1)
        low = np.stack([np.cos(a) * r, np.full(9, h - thick), np.sin(a) * r], -1)
        pos = np.concatenate([ring, [[0, h, 0]], ring, low])
        nor = np.concatenate([np.tile([0, 1., 0], (10, 1)), np.tile(np.stack([np.cos(a), np.zeros(9), np.sin(a)], -1), (2, 1))])
        tri = [(i, (i + 1) % 9, 9) for i in range(9)] + [q for i in range(9) for q in ((10 + i, 19 + i, 10 + (i + 1) % 9), (10 + (i + 1) % 9, 19 + i, 19 + (i + 1) % 9))]
        tone = np.concatenate([np.full(10, 1.0), np.full(9, .9), np.full(9, .62)])
        return paint(S.shape(pos, nor, tone, S.outward(pos, np.array(tri), nor), cls), color)
    def tube(r0, r1, h0, h1, color, cls, sides=7, flute=0.0, at=(0, 0), lean=0.0):
        b = np.arange(sides) / sides * TAU
        k = 1 - flute * (np.arange(sides) % 2)
        rows = [np.stack([np.cos(b) * r * k, np.full(sides, h), np.sin(b) * r * k], -1) for r, h in ((r0, h0), (r1, h1))]
        pos = np.concatenate(rows + [[[0, h1, 0]]])
        out = np.stack([np.cos(b), np.full(sides, .12), np.sin(b)], -1)
        nor = np.concatenate([out, out, [[0, 1., 0]]])
        tri = [q for i in range(sides) for q in ((i, sides + i, (i + 1) % sides), ((i + 1) % sides, sides + i, sides + (i + 1) % sides), (sides + i, 2 * sides, sides + (i + 1) % sides))]
        tone = np.concatenate([np.full(sides, .74) * k, np.full(sides, 1.0) * k, [1.05]])
        p = paint(S.shape(pos, S.unit(nor), tone, S.outward(pos, np.array(tri), nor), cls), color)
        return S.place(p, (at[0], 0, at[1]), 1.0, 0, lean)
    cloth = pick(rng, ("a34a3c", "c8bfa6", "3f6e68", "b98a3c"))
    parts = [disc(.44, .74, .05, "d4cdbb"), tube(.05, .05, 0, .72, "6f7470", S.METAL), tube(.24, .20, 0, .06, "7d7a72", S.CONCRETE), tube(.022, .022, .74, y * .97, "8b8f8c", S.METAL, 5),
             tube(.115, .05, y * .50, y * .93, cloth, S.FABRIC, 10, .28), tube(.13, .12, y * .46, y * .52, cloth, S.FABRIC, 10, .30), tube(.075, .075, y * .62, y * .645, "d9d2c0", S.FABRIC, 7)]
    seat = pick(rng, ("b5533f", "3d6f86", "cfc6b2"))
    for i in range(3):
        t = i / 3 * TAU + rng.uniform(-.3, .3)
        at = (math.cos(t) * .44, math.sin(t) * .44)                 # 凳子推在桌子底下
        parts.append(S.place(tube(.17, .14, 0, .43, seat, S.PAINT, 6, .06), (at[0], 0, at[1]), 1.0, t))
    p = S.join(parts)
    k = np.array([min(x / 2.0, 1.1), 1.0, min(z / 2.0, 1.1)])
    return p._replace(pos=p.pos * k)


def turned(rows, sides, color, cls, top=1.05, vary=0.0, rng=None):
    """车出来的圆件：rows = [(半径, 高, 明暗)...] 自下而上，最后一圈封顶。底面不要。"""
    a = np.arange(sides) / sides * TAU
    pos = np.concatenate([np.stack([np.cos(a) * r, np.full(sides, y), np.sin(a) * r], -1) for r, y, _ in rows] + [np.array([[0, rows[-1][1], 0]])])
    slope = np.gradient(np.array([r for r, _, _ in rows])) / np.maximum(np.gradient(np.array([y for _, y, _ in rows])), 1e-3)
    nor = np.concatenate([np.stack([np.cos(a), np.full(sides, -k), np.sin(a)], -1) for k in np.clip(slope, -2, 2)] + [S.UP[None]])
    m = len(rows)
    tri = [q for i in range(m - 1) for j in range(sides) for q in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))]
    body = S.shape(pos[:-1], nor[:-1], np.repeat([t for _, _, t in rows], sides), S.outward(pos[:-1], np.array(tri), S.unit(nor[:-1])), cls)
    cap = np.concatenate([pos[(m - 1) * sides:m * sides], pos[-1:]])
    t = np.array([(j, (j + 1) % sides, sides) for j in range(sides)])
    up = np.tile(S.UP, (sides + 1, 1))
    return paint(S.join([body, S.shape(cap, up, np.concatenate([np.full(sides, top), [top * .92]]), S.outward(cap, t, up), cls)]), color, vary, rng)


def drum(rng, color, r=.29, h=.88):
    """铁皮油桶：两道凸箍、上下卷边，底下锈得重，盖上有个小口。"""
    b = .012
    q = turned([(r, 0, .50), (r, .30 * h, .80), (r + b, .32 * h, 1.12), (r + b, .345 * h, 1.05), (r, .365 * h, .74), (r, .63 * h, .92), (r + b, .65 * h, 1.14), (r + b, .675 * h, 1.06), (r, .695 * h, .82), (r, .97 * h, 1.0), (r + b, .985 * h, 1.18), (r + b * .5, h, 1.12)], 11, color, S.PAINT, .84, .08, rng)
    k = np.clip(1 - q.pos[:, 1] / (h * rng.uniform(.18, .55)), 0, 1)[:, None] * rng.uniform(.4, .9)
    q = q._replace(tint=q.tint * (1 - k) + linear("6e4630") * k * .8)
    a = rng.uniform(0, TAU)
    return S.join([q, S.place(turned([(.035, 0, .8), (.035, .03, 1.1)], 6, "5a5148", S.METAL), (math.cos(a) * r * .62, h, math.sin(a) * r * .62))])


DRUMS = ("4a6474", "5a6a48", "7d543c", "8f7a42", "43474a", "6f4334")


def drums(size, seed):
    """五只旧油桶围成一圈，高的那种上面还压着一只旧轮胎。原碰撞是个八角墩子，桶挨着它的边站。"""
    rng = np.random.default_rng(seed)
    big = min(size[0], size[2]) / 2
    h, r, start = min(size[1] * .97, .90), big * .36, rng.uniform(0, TAU)
    parts = []
    for i in range(5):
        a = start + i / 5 * TAU
        parts.append(S.place(drum(rng, pick(rng, DRUMS), r, h * rng.uniform(.97, 1.0)), (math.cos(a) * big * .635, 0, math.sin(a) * big * .635), 1.0, rng.uniform(0, TAU)))
    if size[1] > 1.05:
        parts.append(S.place(paint(tread(), "3a3733", .06, rng), (rng.normal(0, .03), h + .13, rng.normal(0, .03)), (big * 1.24, .25, big * 1.24), rng.uniform(0, TAU), rng.uniform(-.03, .03)))
    return S.join(parts)


@functools.lru_cache(None)
def block(x, y, z, cls=S.PLANKS):
    """小木条：五个面，棱上法线略外翻。底面不要。"""
    h = np.array([x, y, z]) / 2
    pos, nor, tri = [], [], []
    for ax, s in ((0, -1), (0, 1), (1, 1), (2, -1), (2, 1)):
        u, v = [k for k in range(3) if k != ax]
        i = len(pos)
        for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            p = np.zeros(3)
            p[ax], p[u], p[v] = s, su, sv
            pos.append(p * h)
            n = p * .16
            n[ax] = s
            nor.append(n)
        tri += [(i, i + 1, i + 2), (i, i + 2, i + 3)]
    pos, nor = np.array(pos), S.unit(np.array(nor))
    return S.shape(pos, nor, .86 + .14 * np.clip(pos[:, 1] / h[1], 0, 1), S.outward(pos, np.array(tri), nor), cls)


def crate(rng, x, y, z, color):
    """钉起来的木箱：箱板一条条拼，四角立档、上下横档压在外面。"""
    parts = []
    w = .055
    n = max(int(round(y / .19)), 2)
    for i in range(n):
        t = rng.uniform(.86, 1.06)
        for s in (-1, 1):
            parts.append(S.place(paint(block(x - .04, y / n - .014, .025), color, .07, rng), (0, (i + .5) * y / n, s * (z / 2 - .03)), tint=t))
            parts.append(S.place(paint(block(.025, y / n - .014, z - .06), color, .07, rng), (s * (x / 2 - .03), (i + .5) * y / n, 0), tint=t))
    m = max(int(round(z / .20)), 2)
    for i in range(m):
        parts.append(S.place(paint(block(x - .02, .025, z / m - .014), color, .10, rng), (0, y - .018, ((i + .5) / m - .5) * (z - .02)), tint=rng.uniform(.95, 1.12)))
    dark = np.array(linear(color)) * .74
    for sx in (-1, 1):
        for sz in (-1, 1):
            parts.append(S.place(paint(block(w, y, w, S.WOOD), dark), (sx * (x / 2 - w / 2), y / 2, sz * (z / 2 - w / 2))))
        for h in (w / 2, y - w / 2 - .02):
            parts.append(S.place(paint(block(x - 2 * w, w, .03, S.WOOD), dark), (0, h, sx * (z / 2 - .012))))
            parts.append(S.place(paint(block(.03, w, z - 2 * w, S.WOOD), dark), (sx * (x / 2 - .012), h, 0)))
    return S.join(parts)


WOODS = ("9c7d55", "8a6d4b", "a68a62", "7d6850")


def crates(size, seed):
    """两层木箱：底下一只码得实，上面那只歪着搁，旁边倚着拆下来的箱板。圆墩子那种碰撞，上面一只转过四十五度正好盖住。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = []
    if x > 1.8:                                                     # 长的：底下并排两只，上面一只
        low = y * .56
        for s in (-1, 1):
            parts.append(S.place(crate(rng, x * .485, low * rng.uniform(.96, 1.0), z * .96, pick(rng, WOODS)), (s * x * .25, 0, 0), 1.0, rng.normal(0, .012)))
        parts.append(S.place(crate(rng, x * .66, y * .97 - low, z * .66, pick(rng, WOODS)), (rng.normal(0, .04), low, rng.normal(0, .03)), 1.0, rng.normal(0, .05)))
        return S.join(parts)
    if x > 1.4:                                                     # 八角墩子
        side, low = x * .735, y * .52
        parts = [S.place(crate(rng, side, low, side, pick(rng, WOODS)), (0, 0, 0)), S.place(crate(rng, side * .93, y * .96 - low, side * .93, pick(rng, WOODS)), (0, low, 0), 1.0, math.pi / 4 + rng.normal(0, .05))]
        for i in range(4):
            a, n = i * math.pi / 2, int(rng.integers(2, 4))
            for k in range(n):
                q = paint(block(.035, y * rng.uniform(.62, .86), side * .74 / n, S.PLANKS), pick(rng, WOODS), .10, rng)
                t = ((k + .5) / n - .5) * side * .8
                out = side / 2 + .085
                parts.append(S.place(q, (math.cos(a) * out - math.sin(a) * t, y * .42, math.sin(a) * out + math.cos(a) * t), 1.0, -a, 0, rng.uniform(.10, .17)))
        return S.join(parts)
    low = y * .55
    return S.join([S.place(crate(rng, x * .97, low, z * .97, pick(rng, WOODS)), (0, 0, 0)), S.place(crate(rng, x * .90, y * .98 - low, z * .90, pick(rng, WOODS)), (0, low, 0), 1.0, rng.normal(0, .06))])


def bar(rng, length, r, color, cls=S.METAL):
    """一根管子 / 钢筋（沿 x）。"""
    q = log(int(rng.integers(6)), 6, 2, cls)
    return S.place(paint(q._replace(cls=np.full(len(q.pos), cls, "u1")), color, .1, rng), scale=(length, 2 * r, 2 * r))


def scrap(size, seed):
    """废铁筐：半截锈透的铁皮筒，筒口卷着边，里头插满钢管、卷边的铁皮和一只轮毂。人碰到的就是这只筒。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, h = min(x, z) * .485, y * .74
    parts = [turned([(r * .97, 0, .45), (r, .05, .70), (r, h * .46, .86), (r + .018, h * .49, 1.10), (r + .018, h * .53, 1.02), (r, h * .56, .80), (r, h * .95, .98), (r + .022, h * .97, 1.15), (r + .018, h, 1.10), (r - .03, h - .01, .8), (r - .04, h * .78, .34)], 15, "7a5644", S.RUST, 0, .10, rng),
             S.place(paint(mound(seed % 6, S.RUBBLE), "5e4a3b", .08, rng), (0, h * .70, 0), (r * 2.02, y * .34, r * 2.02), rng.uniform(0, TAU))]
    for i in range(10):
        a, t = rng.uniform(0, TAU), rng.uniform(-.06, .38)
        q = bar(rng, r * rng.uniform(1.0, 1.75), rng.uniform(.018, .045), pick(rng, ("7a6a5c", "84543a", "5d6264", "6b4a38")), S.RUST if rng.random() < .55 else S.METAL)
        parts.append(S.place(q, (rng.normal(0, r * .14), y * rng.uniform(.84, .95), rng.normal(0, r * .14)), 1.0, a, 0, t))
    for i in range(3):
        a = rng.uniform(0, TAU)
        q = paint(slab(.012, r * rng.uniform(.8, 1.15), .02, r * rng.uniform(.55, .85), S.SHEET), pick(rng, ("8b8f8c", "77553f", "5f7380")), .08, rng)
        parts.append(S.place(q, (math.cos(a) * r * .36, y * rng.uniform(.80, .92), math.sin(a) * r * .36), 1.0, a, rng.normal(0, .35), rng.normal(0, .35)))
    parts.append(S.place(wheel(r * .40, .10), (r * .40, y * .90, -r * .30), 1.0, rng.uniform(0, TAU), rng.uniform(.9, 1.4)))
    p = S.join(parts)
    pos = p.pos.copy()
    out = np.hypot(pos[:, 0], pos[:, 2])
    pos[:, [0, 2]] *= np.minimum(1, r * 1.05 / np.maximum(out, .01))[:, None]
    pos[:, 1] = np.clip(pos[:, 1], 0, y * 1.04)
    return S.settle(p, pos)


def mossy_stump(size, seed):
    """老树桩：苔从顶上漫下来，根边冒几朵蘑菇。"""
    rng = np.random.default_rng(seed)
    p = stump(size, seed)
    high = np.clip(p.pos[:, 1] / size[1] * 1.6 - .5, 0, 1)
    k = np.clip(np.sin(p.pos[:, 0] * 7 + p.pos[:, 2] * 5 + seed) * 1.1 + .35, 0, 1)[:, None] * high[:, None] * .7
    p = p._replace(tint=p.tint * np.where(p.cls == S.WOOD, .62, 1.0)[:, None])
    parts = [p._replace(tint=p.tint * (1 - k) + linear("5d6d33") * k, cls=np.where(k[:, 0] > .5, S.MOSS, p.cls).astype("u1"))]
    for _ in range(int(rng.integers(4, 7))):
        a, h, r = rng.uniform(0, TAU), rng.uniform(.10, .22), rng.uniform(.045, .085)
        at = (math.cos(a) * size[0] * .46, 0, math.sin(a) * size[2] * .46)
        parts.append(S.place(S.join([turned([(r * .30, 0, .7), (r * .26, h, 1.0)], 5, "d8ccb0", S.PLASTER), S.place(turned([(r, 0, .75), (r * .82, r * .38, 1.0), (r * .30, r * .62, 1.1)], 7, pick(rng, ("a5523c", "b98a4a", "8d6a4c")), S.PAINT), (0, h * .92, 0))]), at, 1.0, 0, rng.normal(0, .12), rng.normal(0, .12)))
    return S.join(parts)


def rounds(size, seed):
    """锯下来的几截圆木：两截立着、一截横着，断面朝天。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = min(x, z)
    parts = [S.place(paint(log(int(rng.integers(6)), 9, 3), "664f3c", .08, rng), (-r * .16, y * .40, -r * .10), (y * .80, r * .50, r * .50), rng.uniform(0, TAU), 0, math.pi / 2),
             S.place(paint(log(int(rng.integers(6)), 9, 3), "5e4936", .08, rng), (r * .27, y * .26, -r * .16), (y * .52, r * .38, r * .38), rng.uniform(0, TAU), 0, math.pi / 2),
             S.place(paint(log(int(rng.integers(6)), 8, 3), "6f5842", .08, rng), (r * .06, r * .15, r * .30), (r * .74, r * .30, r * .30), rng.uniform(-.4, .4))]
    return S.join(parts)


def plank_bench(size, seed):
    """木条长凳：水泥腿、三条厚木板，漆掉了一半。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [S.place(paint(slab(.02, .16, y * .84, z * .82, S.CONCRETE), "8b8880", .06, rng), (s * x * .32, y * .42, 0)) for s in (-1, 1)]
    color = pick(rng, ("7d5a3c", "6f6a52", "8a5a44"))
    for i in range(3):
        parts.append(S.place(paint(slab(.014, x, y * .13, z / 3 - .02, S.PLANKS), color, .10, rng), (rng.normal(0, .008), y * .92, (i - 1) * z / 3), 1.0, 0, 0, rng.normal(0, .004)))
    return S.join(parts)


def kerbs(size, seed):
    """路缘石：没码齐的一堆，上层缺了几块，有两块滑下来靠着。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    h, w, l = y / 4, z / 3, x / 3
    parts = []
    for row in range(4):
        for i in range(3):
            for j in range(3):
                if row == 3 and rng.random() < .55 or row == 2 and i == 2 and j > 0:
                    continue
                q = paint(slab(.03, l - .03, h - .008, w - .02, S.CONCRETE), pick(rng, ("99958b", "8b8881", "a5a096")), .09, rng)
                parts.append(S.place(q, (((i + .5) / 3 - .5) * x * .97 + rng.normal(0, .02), (row + .5) * h, ((j + .5) / 3 - .5) * z * .94 + rng.normal(0, .012)), 1.0, rng.normal(0, .025)))
    q = paint(slab(.03, l - .03, h - .008, w - .02, S.CONCRETE), "a5a096", .06, rng)
    parts.append(S.place(q, (x * .34, y * .66, z * .20), 1.0, rng.normal(.2, .1), rng.normal(0, .06), -.42))
    return S.join(parts)


def tree_table(size, seed):
    """电缆盘翻过来当的桌子，四只木墩当凳。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = min(x, z)
    top = turned([(r * .30, y * .90, .70), (r * .31, y * .92, 1.0), (r * .30, y, 1.05)], 14, "9b7f58", S.PLANKS, 1.05)
    parts = [top, turned([(r * .13, 0, .55), (r * .13, y * .90, .85)], 9, "7b6346", S.WOOD), turned([(r * .25, 0, .6), (r * .26, y * .05, .9), (r * .25, y * .10, 1.0)], 14, "86694a", S.PLANKS)]
    for i in range(4):
        a = i / 4 * TAU + rng.uniform(-.2, .2)
        parts.append(S.place(paint(log(int(rng.integers(6)), 8, 2), "6b523c", .10, rng), (math.cos(a) * r * .42, y * .26, math.sin(a) * r * .42), (y * .52, r * .17, r * .17), rng.uniform(0, TAU), 0, math.pi / 2))
    return S.join(parts)


def kit(size, seed):
    """木工具箱：敞口，一根横把手，里头露出锤柄和扳手。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    color = pick(rng, WOODS)
    h = y * .52
    parts = []
    for s in (-1, 1):
        parts.append(S.place(paint(slab(.012, x * .96, h, .035, S.PLANKS), color, .08, rng), (0, h / 2, s * (z / 2 - .02))))
        parts.append(S.place(paint(slab(.012, .04, y * .94, z * .60, S.PLANKS), color, .08, rng), (s * (x / 2 - .02), y * .47, 0)))
    parts.append(S.place(paint(slab(.01, x * .92, .03, z * .92, S.PLANKS), color, .08, rng), (0, .05, 0), tint=.55))
    parts.append(S.place(bar(rng, x * .94, .028, "6d553c", S.WOOD), (0, y * .90, 0)))
    for i in range(5):
        parts.append(S.place(bar(rng, x * rng.uniform(.45, .72), rng.uniform(.014, .024), pick(rng, ("8a5f3a", "6f7678", "a04a38", "5a5f62")), S.METAL if i % 2 else S.WOOD), (rng.normal(0, .06), h * rng.uniform(.72, 1.05), rng.uniform(-.3, .3) * z), 1.0, rng.normal(0, .25), 0, rng.normal(0, .12)))
    return S.join(parts)


def thicket(size, seed):
    """两三丛高矮不一的野草灌木挤在一起，不是一个球。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = []
    for i, (u, v, k) in enumerate(((-.16, -.10, .80), (.22, .12, .62), (-.02, .27, .50))):
        s = (x * k * .84, y * rng.uniform(.70, .98) * (k * .5 + .55), z * k * .84)
        parts.append(S.place(paint(S.bush(20 + int(rng.integers(12)), 8, 3), pick(rng, GREENS), .10, rng), (u * x, s[1] / 2, v * z), s, rng.uniform(0, TAU)))
    for u, v, k in ((.34, -.26, .46), (-.36, .22, .40), (.04, -.40, .36)):
        parts.append(S.place(paint(S.spray(int(rng.integers(10)), 9), pick(rng, ("6d7440", "5f6e3a", "78763f")), .08, rng), (u * x, y * k * .52, v * z), (x * k, y * k * 1.15, z * k), rng.uniform(0, TAU)))
    return S.join(parts)


def blossoming(size, seed):
    """开花的灌木：四丛围一圈，当中再顶起一丛，俯看不露空心。"""
    rng, (x, y, z) = np.random.default_rng(seed + 5), size
    core = S.place(paint(S.bush(20 + int(rng.integers(12)), 7, 2), pick(rng, GREENS), .08, rng), (0, y * .52, 0), (x * .62, y * .98, z * .62), rng.uniform(0, TAU))
    return S.join([flowering(size, seed, ("b9824c", "c2b594", "a65a62", "b9919b"), GREENS, 4, 8, .52), core])


def tired_bed(size, seed):
    """没人管的花坛：花谢了，剩几丛草和枯枝，石条缺了一截。"""
    rng = np.random.default_rng(seed)
    p = flowerbed(size, seed)
    x, y, z = size
    keep = ~np.isin(p.cls[p.tri[:, 0]], (S.LEAVES,))
    used, tri = np.unique(p.tri[keep], return_inverse=True)
    parts = [S.Shape(p.pos[used], p.normal[used], p.tint[used], tri.reshape(-1, 3), p.cls[used])]
    for i in range(5):
        u = ((i + .5) / 5 - .5) * (x - .7) + rng.normal(0, .08)
        k = rng.uniform(.55, 1.0)
        parts.append(S.place(paint(S.spray(int(rng.integers(10)), 9), pick(rng, ("8c8a4c", "7a8443", "9a8450", "66763a")), .1, rng), (u, y * .42 + y * .34 * k, rng.normal(0, .14)), (.95 * k, y * .85 * k, .85 * k), rng.uniform(0, TAU)))
    return S.join(parts)


# ---------------------------------------------------------------- 草捆、饲槽
def wisps(rng, root, n, length, spread=TAU, yaw=0.0, color="c9a85c"):
    """支棱出来的草梗。"""
    parts = [S.blade(rng, np.asarray(root) + rng.normal(0, .03, 3) * [1, .4, 1], yaw + rng.uniform(-.5, .5) * spread, length * rng.uniform(.6, 1.2), rng.uniform(.014, .024), rng.uniform(.01, .07), rng.uniform(.02, .10)) for _ in range(n)]
    return as_class(paint(S.join(parts), color, .12, rng), S.STRAW)


@functools.lru_cache(None)
def pressed(seed, sides=12):
    """一只压实的草捆（长宽高各 1，中心在原点，长边沿 x）：四角圆、面上不平，两道草绳勒进去。"""
    rng = np.random.default_rng(seed + 8800)
    a = (np.arange(sides) + .5) / sides * TAU
    c, d = np.cos(a), np.sin(a)
    q = (np.abs(c) ** 6 + np.abs(d) ** 6) ** (-1 / 6)
    ring = np.stack([d * q, c * q], -1) * .5
    face = S.unit(np.stack([np.zeros(sides), np.sign(d) * np.abs(d * q) ** 5, np.sign(c) * np.abs(c * q) ** 5], -1))
    rows = ((-.5, .90, -.9), (-.47, .975, -.35), (-.27, 1.0, 0), (-.225, .945, 0), (-.18, 1.0, 0), (.18, 1.0, 0), (.225, .945, 0), (.27, 1.0, 0), (.47, .975, .35), (.5, .90, .9))
    pos, nor, tone = [], [], []
    for x, k, lean in rows:
        r = k * (1 + rng.uniform(-.022, .022, (sides, 1)))
        pos.append(np.concatenate([np.full((sides, 1), x) + rng.uniform(-.008, .008, (sides, 1)), ring * r], 1))
        nor.append(face + np.array([lean, 0, 0]))
        tone.append((.84 + .20 * np.clip(ring[:, 0] + .5, 0, 1)) * (.70 if k < .95 and abs(x) < .3 else 1) * (1 + rng.uniform(-.07, .07, sides)))
    m = len(rows)
    tri = [t for i in range(m - 1) for j in range(sides) for t in ((i * sides + j, i * sides + sides + j, i * sides + (j + 1) % sides), (i * sides + (j + 1) % sides, i * sides + sides + j, i * sides + sides + (j + 1) % sides))]
    pos, nor, tone = np.concatenate(pos), S.unit(np.concatenate(nor)), np.concatenate(tone)
    for e, sign in ((0, -1), (m - 1, 1)):                          # 两头是切断的草茬
        b = len(pos)
        pos = np.concatenate([pos, pos[e * sides:e * sides + sides]])
        nor = np.concatenate([nor, np.tile([float(sign), 0, 0], (sides, 1))])
        tone = np.concatenate([tone, np.full(sides, .80) + rng.uniform(-.08, .08, sides)])
        tri += [(b, b + j, b + j + 1) for j in range(1, sides - 1)]
    p = S.shape(pos, nor, tone, S.outward(pos, np.array(tri), nor), S.STRAW)
    face = np.cross(p.pos[p.tri[:, 1]] - p.pos[p.tri[:, 0]], p.pos[p.tri[:, 2]] - p.pos[p.tri[:, 0]])
    return p._replace(tri=p.tri[S.unit(face)[:, 1] > -.8])


def twine(length, h, w):
    """勒住草捆的两道绳。"""
    parts = []
    for x in (-.225, .225):
        for y, z, sy, sz in ((h / 2 * .962, 0, .016, w * .90), (0, w / 2 * .962, h * .90, .016), (0, -w / 2 * .962, h * .90, .016)):
            parts.append(S.place(paint(block(.022, sy, sz, S.FABRIC), "6b4a2c"), (x * length, y, z)))
    return S.join(parts)


HAY = ("c4a25a", "b8954a", "ad9150", "cdb06c")


def bale(rng, length, h, w, color):
    """尺寸为米的一只草捆，底面在 y = 0。"""
    parts = [S.place(paint(pressed(int(rng.integers(8))), color, .07, rng), scale=(length, h, w)), twine(length, h, w)]
    for sign in (-1, 1):
        parts.append(wisps(rng, (sign * length * .49, h * rng.uniform(-.1, .3), rng.uniform(-.25, .25) * w), 3, .13, 1.6, 0 if sign > 0 else math.pi))
    return S.place(S.join(parts), (0, h / 2, 0))


def strewn(rng, x, z, color="b8964e"):
    """脚下散的一圈碎草。"""
    ring = S.skirt(rng, 11, (.42, .035), (.60, .010), phase=rng.uniform(0, TAU), notch=.2, drop=.002, shade=(.60, .86, .74), round_=2.5)
    return S.place(as_class(paint(ring, color, .08, rng), S.STRAW), scale=(x, 1, z))


def bales(loose):
    """草捆垛：底下两只、上面横压两只；loose 的那种顶上散了一只，草摊下来。"""
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = size
        h = y / 2
        parts = [strewn(rng, x, z)]
        for s in (-1, 1):
            parts.append(S.place(bale(rng, z * .97, h * .98, x * .47, pick(rng, HAY)), (s * x * .245, 0, rng.normal(0, .02)), 1.0, math.pi / 2 + rng.normal(0, .035)))
        for i, s in enumerate((-1, 1)):
            if loose and i:
                heap_ = S.place(paint(mound(seed % 6, S.STRAW), pick(rng, HAY), .06, rng), (0, h * .86, s * z * .20), (x * .86, h * .74, z * .62), rng.uniform(0, TAU))
                parts += [heap_, wisps(rng, (x * .15, h * 1.35, s * z * .22), 7, .22), wisps(rng, (-x * .22, h * 1.2, s * z * .26), 6, .20)]
                continue
            parts.append(S.place(bale(rng, x * rng.uniform(.90, .97), h * .98, z * .47, pick(rng, HAY)), (rng.normal(0, .03), h * .97, s * z * .245), 1.0, rng.normal(0, .06)))
        p = S.join(parts)
        pos = p.pos.copy()
        pos[:, 1] = np.clip(pos[:, 1], .003, y * 1.06)
        return S.settle(p, pos)
    return make


def basin(a, b, r, rows, color, cls, n=30):
    """绕一圈的槽壁：圆角矩形轮廓（半长 a、半宽 b、圆角 r）按 rows 的（往里收多少, 高, 明暗）一段一段接起来，折角处硬边。"""
    s = np.arange(n) / n
    ring = [S.oblong(a - d, b - d, max(r - d, .012))[1](s) for d, _, _ in rows]
    pos, nor, tone, tri = [], [], [], []
    for k in range(len(rows) - 1):
        (d0, y0, t0), (d1, y1, t1) = rows[k], rows[k + 1]
        side, up = np.array([y1 - y0, d1 - d0]) / max(math.hypot(y1 - y0, d1 - d0), 1e-9)      # 往上爬的一段朝外，往下走的一段朝里
        base = len(pos) * n
        for (q, m), y, t in ((ring[k], y0, t0), (ring[k + 1], y1, t1)):
            pos.append(np.stack([q[:, 0], np.full(n, y), q[:, 1]], -1))
            nor.append(np.stack([m[:, 0] * side, np.full(n, up), m[:, 1] * side], -1))
            tone.append(np.full(n, t))
        j = np.arange(n)
        i = (j + 1) % n
        tri.append(np.concatenate([np.stack([base + j, base + i, base + n + j], 1), np.stack([base + i, base + n + i, base + n + j], 1)]))
    pos, nor = np.concatenate(pos), S.unit(np.concatenate(nor))
    return paint(S.shape(pos, nor, np.concatenate(tone), S.outward(pos, np.concatenate(tri), nor), cls), color)


def pool(a, b, r, y, color, cls=S.GLASS, n=20):
    """槽里的一片水。"""
    q, _ = S.oblong(a, b, r)[1](np.arange(n) / n)
    pos = np.concatenate([[[0, y, 0]], np.stack([q[:, 0], np.full(n, y), q[:, 1]], -1)])
    nor = np.tile([0., 1., 0.], (n + 1, 1))
    j = np.arange(n)
    return paint(S.shape(pos, nor, np.concatenate([[.82], np.full(n, 1.1)]), S.outward(pos, np.stack([np.zeros(n, int), 1 + j, 1 + (j + 1) % n], 1), nor), cls), color)


def feed(rng, x, y, z, what):
    """槽里装的东西：水面上漂几片草叶，或者半槽干草。"""
    if what == "hay":
        q = S.place(paint(mound(int(rng.integers(6)), S.STRAW), pick(rng, HAY), .08, rng), (rng.normal(0, .1), y - .14, 0), (x * 1.02, .34, z * 1.25))
        return [q, wisps(rng, (-x * .25, y + .02, 0), 6, .20), wisps(rng, (x * .22, y + .03, 0), 6, .20)]
    return [pool(x / 2, z / 2, .05, y, pick(rng, ("2e3d38", "35463c", "3a4136")))] + [wisps(rng, (rng.uniform(-.4, .4) * x, y + .004, rng.uniform(-.2, .2) * z), 2, .10, color="8f8a4a") for _ in range(3)]


def steel_trough(size, seed):
    """镀锌铁皮饮水槽：两头圆、卷边、三道箍，一头装浮球阀。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    color = pick(rng, ("87918e", "7c8a88", "929a93"))
    parts = [basin(x / 2, z / 2, z * .36, ((.10, .10, .60), (.03, y * .92, 1.0), (0, y * .94, 1.05), (.005, y, 1.12), (.045, y, 1.10), (.06, y * .92, .72), (.10, y * .55, .40)), color, S.SHEET)]
    for h in (.34, .66):
        parts.append(basin(x / 2 - .028 - .07 * (1 - h) * .9, z / 2 - .028 - .07 * (1 - h) * .9, z * .33, ((0, y * h - .022, .8), (-.014, y * h, 1.15), (0, y * h + .022, 1.0)), color, S.METAL))
    parts += feed(rng, x - .16, y * .78, z - .16, "water")
    side = rng.choice((-1, 1))
    parts.append(S.place(paint(slab(.015, .26, .10, z * .52, S.PAINT), "8a4a35", .08, rng), (side * (x / 2 - .24), y * 1.0, 0)))
    parts.append(S.place(paint(slab(.01, .05, y * .95, .05, S.RUST), "6b4c39"), (side * (x / 2 + .005), y * .48, z * .12)))
    for u in (-.30, .30):
        parts.append(S.place(paint(block(.12, .11, z * .86, S.WOOD), "5f4b38", .1, rng), (u * x, .055, 0)))
    return S.join(parts)


def wood_trough(size, seed):
    """木板钉的饲槽：叉腿架着，两道铁箍；装水或装草。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    color, floor = pick(rng, ("7d6248", "8a6e50", "6d5944")), y * .40
    parts = []
    for s in (-1, 1):
        for k in range(2):
            parts.append(S.place(paint(slab(.012, x * rng.uniform(.965, .995), y * .29, .045, S.PLANKS), color, .10, rng), (rng.normal(0, .012), floor + y * (.15 + .305 * k), s * (z / 2 - .05 + .012 * k)), 1.0, 0, 0, rng.normal(0, .004)))
        parts.append(S.place(paint(slab(.012, .05, y * .56, z - .13, S.PLANKS), color, .10, rng), (s * (x / 2 - .06), floor + y * .28, 0)))
        parts.append(S.place(paint(block(.045, y * .60, .014, S.RUST), "57402f"), (s * x * .27, floor + y * .30, z / 2 - .008)))
        parts.append(S.place(paint(block(.045, y * .60, .014, S.RUST), "57402f"), (s * x * .27, floor + y * .30, -z / 2 + .008)))
    parts.append(S.place(paint(block(x * .94, .04, z - .12, S.PLANKS), color, .06, rng), (0, floor + .01, 0), tint=.6))
    for u in (-.36, 0, .36):
        for s in (-1, 1):
            parts.append(S.place(paint(block(.075, y * .62, .075, S.WOOD), "5f4a37", .1, rng), (u * x, y * .23, s * z * .30), 1.0, 0, s * .30))
        parts.append(S.place(paint(block(.07, .07, z * .92, S.WOOD), "5f4a37", .1, rng), (u * x, floor - .04, 0)))
    parts += feed(rng, x - .20, y * .80, z - .20, "hay" if rng.random() < .55 else "water")
    return S.join(parts)


def stone_trough(size, seed):
    """老石槽：一整块凿出来的，边角磕碰，槽沿发黑，脚下长青苔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    color = pick(rng, ("8d897d", "7f7c72", "979184"))
    q = basin(x / 2, z / 2, .09, ((0, 0, .62), (.015, y * .30, .86), (.03, y * .93, 1.0), (.06, y * .985, 1.12), (.12, y * .97, 1.02), (.15, y * .90, .66), (.17, y * .55, .38)), color, S.ROCK, 40)
    pos = q.pos.copy()                                             # 凿痕：沿边起伏，不是模子倒的
    wave = np.sin(pos[:, 0] * 9.1 + seed % 13) * np.sin(pos[:, 0] * 4.3 + pos[:, 2] * 7 + seed % 7)
    pos[:, 1] -= np.clip(wave, 0, 1) * .035 * (pos[:, 1] > y * .85)
    pos[:, 2] += wave * .012
    parts = [S.settle(q, pos)] + feed(rng, x - .33, y * .80, z - .33, "water")
    for i in range(7):
        u, s, k = rng.uniform(-.48, .48), rng.choice((-1, 1)), rng.uniform(.14, .30)
        parts.append(S.place(as_class(paint(S.pebble(int(rng.integers(6)), 1), pick(rng, ("5a6a38", "66723f", "4f5f36")), .1, rng), S.MOSS), (u * x, k * .10, s * (z / 2 + .01)), (k * 1.7, k * .55, k * .7), rng.uniform(-.3, .3)))
    return S.join(parts)


CANVAS = ("6a6d4e", "77764f", "857a5b", "5f6a62", "8a8264")
COVER = ("8f9494", "566b78", "77764f", "878478")
TRICOLOR = (("6a8396", .20), ("beb7a4", .11), ("9f6c5f", .15), ("beb7a4", .11))       # 晒褪了色的彩条布
FLAT = hump((-1, .95), (-.55, .985), (0, .965), (.55, .99), (1, .95))
CAR = hump((-1, .50), (-.62, .60), (-.42, .66), (-.24, .96), (.34, .98), (.56, .72), (.9, .66), (1, .56))
LUMPY = hump((-1, .62), (-.6, .86), (-.15, .97), (.2, .84), (.62, .95), (1, .60))
SWAP = {                                                            # 摆件 → (占几成, 换成什么)。脚印和高度都和原件一样，碰撞照旧
    "观光电瓶车": ((.32, "篷布观光车"), (.12, "彩条布观光车")),
    "小轿车": ((.30, "篷布轿车"),),
    "搬出来的课桌堆": ((.18, "彩条布课桌堆"), (.24, "篷布课桌堆"), (.14, "木箱"),),
    "遮阳伞桌": ((.44, "收起的伞桌"),),
    "托盘摞": ((.18, "篷布货垛"), (.05, "彩条布货垛"), (.20, "木箱"), (.12, "麻袋垛")),
    "料车": ((.10, "篷布料车"), (.26, "装石头的料车"), (.18, "装煤的料车")),
    "废轮胎垛": ((.22, "旧油桶"), (.14, "木箱"), (.16, "废铁堆")),
    "废钢丝绳卷": ((.24, "废铁堆"), (.16, "旧油桶")),
    "灌木球": ((.34, "杂灌丛"), (.20, "开花灌木")),
    "树桩": ((.30, "长苔的树桩"), (.22, "圆木墩")),
    "观景石凳": ((.42, "木条长凳"),),
    "路缘石垛": ((.46, "散开的路缘石"),),
    "石桌石凳": ((.38, "线盘木桌"),),
    "工具箱": ((.36, "木工具箱"),),
    "空兽笼": ((.24, "盖布兽笼"),),
    "花坛": ((.30, "荒了的花坛"),),
    "沙袋掩体": ((.32, "半塌的沙袋"),),
    "巡逻哨位沙袋": ((.28, "半塌的哨位"),),
    "干草捆": ((.26, "散了的草捆"),),
    "饮水槽": ((.40, "木饲槽"), (.26, "老石槽")),
}


def swap(kind, dice):
    for share, name in SWAP.get(kind, ()):
        if dice < share:
            return name
        dice -= share
    return kind


BURLAP = ("a08a62", "8f7b58", "ad9870", "7f7152")
OLIVE = ("7c7850", "8c8359", "6c6a48", "95885f")
CEMENT = ("999588", "aaa494", "88857b")
BUILD = {
    "草垛": haystack, "灌木球": bush_ball, "绿篱": hedge, "蕨丛": fern, "野杜鹃丛": flowering, "花坛": flowerbed, "竹篱菜畦": veggies, "野漆树": broadleaf, "老杉树": conifer, "野竹丛": bamboo,
    "一丛蒿草": fern, "野花丛": wildflowers, "长苔的大石头": boulders("长苔的大石头", COOL, .85), "山岩": boulders("山岩", COOL, .35), "塌方落石": boulders("塌方落石", WARM, .1), "景观石": boulders("景观石", ("7e8482", "8d8f89"), .5), "抛石堆": boulders("抛石堆", WARM, .1), "乱石垒的哨位": boulders("乱石垒的哨位", WARM, .3),
    "沙袋掩体": sacks(.90, .37, BURLAP), "巡逻哨位沙袋": crenel(OLIVE), "防汛沙袋垛": sacks(.86, .34, BURLAP), "碎石袋矮墙": sacks(.80, .34, ("8d8778", "7d796d", "9b9280")), "压脚沙袋": sacks(.66, .28, BURLAP),
    "水泥袋垛": sacks(.78, .27, CEMENT, .3), "麻袋垛": sacks(.86, .38, BURLAP), "废轮胎垛": tyres, "轮胎堆": tyres,
    "倒木": fallen, "树桩": stump, "柴火垛": firewood, "柴堆": logs("6f5440", .09), "原木垛": logs("664f3c", .16),
    "谷堆": pile("谷堆", S.STRAW, ("b8954a", "c3a25a")), "锯末堆": pile("锯末堆", S.DIRT, ("b08d5a", "a5814f")), "煤堆": pile("煤堆", S.RUBBLE, ("2f2f33", "38373a"), 7), "砂石料堆": pile("砂石料堆", S.RUBBLE, ("8c8577", "7c776c"), 6), "碎石堆": pile("碎石堆", S.RUBBLE, ("80807b", "6f706e"), 8),
    "灰堆": pile("灰堆", S.DIRT, ("8f8c86", "a19d95")), "鹅卵石堆": pile("鹅卵石堆", S.SHINGLE, ("7d7f7b", "8a8780"), 6), "弃置窑皮块": boulders("弃置窑皮块", ("6e5647", "5f4c40", "7a6150"), 0, square=True),
    "篷布观光车": tarp(FLAT, CANVAS, lift=.34, wheels=((-.62, .62), .29), ropes=2), "彩条布观光车": tarp(FLAT, (), TRICOLOR, lift=.34, wheels=((-.62, .62), .29), ropes=2),
    "篷布轿车": tarp(CAR, COVER, lift=.24, wheels=((-.60, .64), .32), ropes=1), "彩条布课桌堆": tarp(LUMPY, (), TRICOLOR, .035), "篷布课桌堆": tarp(LUMPY, CANVAS, None, .035),
    "旧油桶": drums, "木箱": crates, "废铁堆": scrap, "杂灌丛": thicket, "开花灌木": blossoming, "长苔的树桩": mossy_stump, "圆木墩": rounds, "木条长凳": plank_bench, "散开的路缘石": kerbs, "线盘木桌": tree_table, "木工具箱": kit,
    "盖布兽笼": tarp(FLAT, CANVAS, None, .015, lift=.42, ropes=1, under="cage"), "荒了的花坛": tired_bed, "半塌的沙袋": sacks(.90, .37, BURLAP, fallen=True), "半塌的哨位": crenel(OLIVE, True),
    "干草捆": bales(False), "散了的草捆": bales(True), "饮水槽": steel_trough, "木饲槽": wood_trough, "老石槽": stone_trough,
    "收起的伞桌": shut_umbrella, "篷布货垛": tarp(LUMPY, CANVAS, None, .03, lift=.12, under="pallet"), "彩条布货垛": tarp(LUMPY, (), TRICOLOR, .03, lift=.12, under="pallet"), "篷布料车": tarp(LUMPY, CANVAS, None, .03, lift=.30, wheels=((-.52, .52), .24)),
}

import moonwatch_art4_wares as wares                               # 车、船、帐篷、雕塑、景石：那边要用这里的零件，所以放在最后
import moonwatch_art4_yard as yard                                 # 管材、缸桶、柜子、卡车
import moonwatch_art4_farm as farm                                 # 牛车农具、瓦砖垛、围挡、晾着的衣裳
import moonwatch_art4_goods as goods                               # 竹器、石头家什、摊子、拒马
import moonwatch_art4_signs as signs                               # 牌子、栏杆、路障、断墙
import moonwatch_art4_plant as plant                               # 矿车、箱柜、电气、片场器材

BUILD.update(wares.BUILD)
BUILD.update(yard.BUILD)
BUILD.update(farm.BUILD)
FEW = {                                                             # 全图不到二十件的小摆设：倒角一个不省
    "石碾", "水泥乒乓球台", "鸡鸭笼摞", "竹席", "门板堵的路障", "卖竹器的板车", "集市摊棚", "摊位棚架", "秤杆摊", "田边土地庙", "搬出来的课桌堆", "露天展板", "黑板报架", "水文标尺架", "路锥组", "收费道闸", "接地桩", "渔网桩",
    "售货亭", "旗杆台", "反光板", "断墙", "半截预制板墙", "线缆盘", "戏服箱", "绝缘子箱", "消防沙箱", "煤球垛", "废窑砖堆", "吊车配重块", "焊机柜", "轨道车", "钢筋笼", "生锈的旧料斗", "破碎机斗", "磨锯台", "摄影轨道",
    "灯光架", "导演椅一排", "隔离开关支架", "变压器", "瓷瓶堆", "浮筒", "职工的帆布包", "天线基座", "探照灯架", "加油站废油桶",
}
for part in (goods, signs, plant):
    BUILD.update({name: make if name in FEW else wares.lean(make) for name, make in part.BUILD.items()})
SIZES = {
    "小轿车": (4.5, 1.5, 1.9), "废弃轿车": (4.4, 1.5, 1.8), "观光电瓶车": (3.5, 2, 1.4), "月亮雕塑": (2, 4, 2), "景石（刻着「望月」）": (3, 1.8, 1.5), "翻扣的木船": (5, 1, 1.6), "翻扣的铁皮船": (4.5, .9, 1.5),
    "军用帐篷": (4, 2.4, 3), "猎人帐篷": (3, 2, 3), "报废油罐": (4, 2.2, 2), "码成墙的成品水泥": (6, 2.2, 1.6), "预制涵管": (3, 2, 2), "钢管捆": (6, .9, 1.2), "脚手管捆": (5, 1.05, 1), "水泥电杆垛": (8, .9, 1.2),
    "半埋的钢管": (5, .4, .4), "废电线杆": (7, .4, .4), "倒伏的信号杆": (6, .6, .4), "被风吹倒的气象杆": (4, .4, .3), "护坡石笼": (4, 1.2, 1), "防兽网卷": (3, .9, .8), "油桶垒的掩体": (2.5, 1.1, 1), "水缸": (1, 1, 1),
    "腌菜缸": (.9, 1, .9), "自动售货机": (1, 1.9, .8), "旧冰柜": (1.2, 1.02, .8), "带轮器材柜": (2.1, 1.1, 1.25), "树皮堆": (2, .8, 2), "竹筏": (6, .4, 2), "布景板（画着月亮）": (5, 3, .4), "花池（种着葱）": (3, .6, 1),
    "油罐拖车": (6, 2.6, 2.2), "运兽笼车": (5, 2.6, 2.2), "翻斗车": (4.5, 2.4, 2.2), "运材卡车": (9, 3.2, 2.5), "钢模台车": (5, 2.4, 2),
    **farm.SIZES, **goods.SIZES, **signs.SIZES, **plant.SIZES,
}


def main():
    rng = np.random.default_rng(1)
    sizes = {"干草捆": (1.4, 1, 1), "散了的草捆": (1.4, 1, 1), "饮水槽": (3, .8, .8), "木饲槽": (3, .8, .8), "老石槽": (3, .8, .8), "草垛": (3, 2.5, 3), "野漆树": (.9, 9, .9), "老杉树": (.9, 9, .9), "花坛": (4, .8, 1.5), "绿篱": (6, 1.2, 1), "倒木": (7, .8, .8), "沙袋掩体": (3, 1.2, 1), "野竹丛": (2, 2.5, 2), "蕨丛": (2, 1, 2), "野花丛": (2, .6, 2), "竹篱菜畦": (3, 1.1, 2), "灌木球": (1.5, 1.2, 1.5), "篷布观光车": (3.5, 2, 1.4), "篷布轿车": (4.5, 1.5, 1.9), "收起的伞桌": (2, 2.3, 2)}
    for name, make in BUILD.items():
        size = np.array(SIZES.get(name) or sizes.get(name, (2, 1.2, 1.6)), "f8")
        total = []
        for seed in rng.integers(1 << 20, size=3):
            p = make(size, int(seed))
            assert p.pos[:, 1].min() < .12 * size[1] + .06, (name, "悬空", p.pos[:, 1].min())
            assert np.isfinite(p.pos).all() and (p.tint >= 0).all() and p.tri.max() < len(p.pos), name
            face = np.cross(p.pos[p.tri[:, 1]] - p.pos[p.tri[:, 0]], p.pos[p.tri[:, 2]] - p.pos[p.tri[:, 0]])
            area = np.linalg.norm(face, axis=1)
            wrong = area[(face * p.normal[p.tri].sum(1)).sum(1) < -1e-9].sum() / area.sum()
            assert wrong < .01, (name, "绕序", round(wrong, 3))
            assert p.pos[:, 1].max() <= size[1] * 1.62 and p.pos[:, 1].min() > -.35 * size[1] - .1, (name, p.pos.min(0), p.pos.max(0))
            if name in SIZES:                                       # 车、船、管材这些硬东西：不许比碰撞大出一截，脚要踩在地上
                over = np.maximum(np.abs(p.pos[:, [0, 2]]).max(0) * 2 - size[[0, 2]], 0)
                assert over[0] < .20 and over[1] < (.40 if name == "半埋的钢管" else .13) and p.pos[:, 1].min() < .02 and p.pos[:, 1].max() > size[1] * (.64 if name in ("煤球垛", "板车") else .74), (name, size, p.pos.min(0), p.pos.max(0))
            total.append((len(p.pos), len(p.tri)))
        print(name, max(total), end="  ")
    print("\nMOONWATCH_ART4_KINDS_OK", len(BUILD))


if __name__ == "__main__":
    main()
