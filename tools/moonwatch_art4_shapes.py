"""望月川第四批美术：石头、灌木、树冠、针叶、竹叶、草垛的造型。

以前全图 4.2 万块石头、灌木、竹叶、树冠用的是同一个十二面体，只换颜色和缩放，怎么打光都像塑料块。
这里按官方农场镇的路数重做：石头是带圆角的厚块面、平顶；枝叶是一层压一层带缺口的裙摆，叶尖亮、层缝暗。
每个造型都收在单位盒里（x z 在 ±0.5，y 在 ±0.5），直接套用原实例的矩阵，轮廓和碰撞不变。

返回 Shape(pos, normal, tint, tri, cls)：tint 是相对底色的明暗（顶点画出来的层次），cls 是材质库类别号。
纯函数，不读包、不写文件；`python -X utf8 tools/moonwatch_art4_shapes.py` 自检。
"""
import functools
import math
from collections import namedtuple

import numpy as np
from scipy.spatial import HalfspaceIntersection

Shape = namedtuple("Shape", "pos normal tint tri cls")
# 材质库层号，与 tools/build_moonwatch_materials.py 的 LAYERS 同序
(PAINT, METAL, RUST, WOOD, BOARD, CONCRETE, ROCK, BRICK, FABRIC, STRAW, LEAVES, BARK, RUBBER, GLASS, RUBBLE, SHEET,
 DIRT, GRASS, CLODS, SHINGLE, PAVING, TILE, MOSS, PLANKS, ROOFTILE, PLASTER) = range(26)
UP = np.array([0.0, 1.0, 0.0])


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def shape(pos, normal, tint, tri, cls):
    pos = np.asarray(pos, "f8")
    n = len(pos)
    tint = np.broadcast_to(np.asarray(tint, "f8").reshape(-1, 1) if np.ndim(tint) == 1 and len(tint) == n else tint, (n, 3)).copy() if np.ndim(tint) != 0 else np.full((n, 3), float(tint))
    return Shape(pos, unit(np.asarray(normal, "f8")), tint, np.asarray(tri, "i4").reshape(-1, 3), np.full(n, cls, "u1") if np.ndim(cls) == 0 else np.asarray(cls, "u1"))


def join(parts):
    base, tri = 0, []
    for p in parts:
        tri.append(p.tri + base)
        base += len(p.pos)
    return Shape(*(np.concatenate([getattr(p, k) for p in parts]) for k in ("pos", "normal", "tint")), np.concatenate(tri), np.concatenate([p.cls for p in parts]))


def place(p, move=(0, 0, 0), scale=1.0, yaw=0.0, pitch=0.0, roll=0.0, tint=None):
    """缩放 → 俯仰 → 翻滚 → 偏航 → 平移。"""
    cy, sy, cp, sp, cr, sr = math.cos(yaw), math.sin(yaw), math.cos(pitch), math.sin(pitch), math.cos(roll), math.sin(roll)
    r = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]]) @ np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
    s = np.broadcast_to(np.asarray(scale, "f8"), (3,))
    pos = (p.pos * s) @ r.T + np.asarray(move, "f8")
    return Shape(pos, unit((p.normal / s) @ r.T), p.tint if tint is None else p.tint * np.asarray(tint), p.tri[:, ::-1] if np.prod(s) < 0 else p.tri, p.cls)      # 镜像过的要把面翻回来


def outward(pos, tri, normal):
    """按顶点法线统一绕序（Unity：法线 = 顺时针正面，这里只保证几何法线与顶点法线同侧，写包时再定）。"""
    p = pos[tri]
    face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    bad = (face * normal[tri].sum(1)).sum(1) < 0
    tri = tri.copy()
    tri[bad] = tri[bad][:, ::-1]
    return tri


def settle(p, pos):
    """改过顶点位置以后：去掉压扁的面，统一绕序；挪过的顶点法线跟着新面走（修平的顶就按平顶受光）。"""
    face = np.cross(pos[p.tri[:, 1]] - pos[p.tri[:, 0]], pos[p.tri[:, 2]] - pos[p.tri[:, 0]])
    tri = outward(pos, p.tri[np.linalg.norm(face, axis=1) > 1e-7], p.normal)
    moved = np.abs(pos - p.pos).max(1) > 1e-6
    if moved.any():
        face = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]])
        total = np.zeros_like(pos)
        for k in range(3):
            np.add.at(total, tri[:, k], face)
        normal = np.where(moved[:, None], unit(unit(total) * 1.5 + p.normal), p.normal)
        p = p._replace(normal=normal)
        tri = outward(pos, tri, normal)
    return p._replace(pos=pos, tri=tri)


# ---------------------------------------------------------------- 石头
def polytope(planes):
    """凸多面体：每个平面一张按外法线逆时针排好的多边形。"""
    hs = HalfspaceIntersection(planes, np.zeros(3))
    pts = hs.intersections
    keep, uniq = [], []
    for p in pts:
        for j, q in enumerate(uniq):
            if np.abs(p - q).max() < 1e-6:
                keep.append(j)
                break
        else:
            keep.append(len(uniq))
            uniq.append(p)
    v = np.array(uniq)
    faces = []
    for a in planes:
        on = np.flatnonzero(np.abs(v @ a[:3] + a[3]) < 1e-6)
        if len(on) < 3:
            continue
        n = a[:3]
        c = v[on].mean(0)
        x = unit(v[on[0]] - c)
        y = np.cross(n, x)
        order = np.argsort(np.arctan2((v[on] - c) @ y, (v[on] - c) @ x))
        faces.append((on[order], n))
    return v, faces


def bevel(v, faces, width, rng, wobble=0.0):
    """面往里收一圈，棱边和尖角补成斜面。主面顶点用面法线，斜面上法线自然过渡，看上去就是磨圆的棱。"""
    pos, nor, corner, tri = [], [], {}, []
    for f, (loop, n) in enumerate(faces):
        k = len(loop)
        p = v[loop]
        c = p.mean(0)
        edge = np.roll(p, -1, 0) - p
        inward = np.cross(n, unit(edge))
        reach = min(((c - p) * inward).sum(1).min() * .55, width)
        base = len(pos)
        lean = unit(n + rng.normal(0, .045, 3))
        for i in range(k):
            a, b = inward[i - 1], inward[i]
            # 两条内移边线的交点
            s = (a + b) * reach / (1 + a @ b)
            q = p[i] + s
            pos.append(q + n * rng.normal(0, wobble))
            nor.append(unit(lean + unit(q - c) * .12))
            corner[f, loop[i]] = base + i
        for i in range(1, k - 1):
            tri.append((base, base + i, base + i + 1))
    owner = {}
    around = {}
    for f, (loop, n) in enumerate(faces):
        for i, a in enumerate(loop):
            b = loop[(i + 1) % len(loop)]
            owner[a, b] = f
            around.setdefault(a, []).append(f)
    for (a, b), f in owner.items():
        g = owner.get((b, a))
        if g is None or a > b:
            continue
        i, j, k, l = corner[f, a], corner[f, b], corner[g, b], corner[g, a]
        tri += [(i, l, k), (i, k, j)]
    for a, fs in around.items():
        if len(fs) < 3:
            continue
        # 绕顶点排序
        m = unit(sum(faces[f][1] for f in fs))
        x = unit(np.cross(m, [.31, .17, .93]))
        y = np.cross(m, x)
        ids = sorted((corner[f, a] for f in fs), key=lambda i: math.atan2((pos[i] - v[a]) @ y, (pos[i] - v[a]) @ x))
        for i in range(1, len(ids) - 1):
            tri.append((ids[0], ids[i], ids[i + 1]))
    pos, nor, tri = np.array(pos), np.array(nor), np.array(tri)
    return pos, nor, outward(pos, tri, nor)


@functools.lru_cache(None)
def rock(seed, sides=7, flat=.8, soft=.075):
    """厚块石：顶面近平、侧面略收、棱边磨圆。seed 决定造型。"""
    for attempt in range(400):
        rng = np.random.default_rng(seed * 977 + attempt)
        rows = []
        az = np.sort((np.arange(sides) + rng.uniform(-.32, .32, sides)) / sides * 2 * np.pi)
        for a in az:
            el = rng.uniform(-.10, .42)
            n = np.array([math.cos(a) * math.cos(el), math.sin(el), math.sin(a) * math.cos(el)])
            rows.append((*n, -.47 * rng.uniform(.84, 1.02)))
        for a in rng.choice(az, 3, replace=False) + rng.uniform(-.3, .3, 3):
            el = rng.uniform(.75, 1.1)
            n = np.array([math.cos(a) * math.cos(el), math.sin(el), math.sin(a) * math.cos(el)])
            rows.append((*n, -rng.uniform(.47, .56)))
        top = unit(np.array([rng.normal(0, .16), 1, rng.normal(0, .16)]))
        rows.append((*top, -flat * .5 - rng.uniform(.03, .1)))
        rows.append((0, -1, 0, -.5))
        planes = np.array(rows)
        v, faces = polytope(planes)
        gap = min(np.linalg.norm(v[l] - v[np.roll(l, -1)], axis=1).min() for l, _ in faces)
        area = min(np.linalg.norm(np.cross(v[l[1:-1]] - v[l[0]], v[l[2:]] - v[l[0]]).sum(0)) / 2 for l, _ in faces)
        if gap > .085 and area > .018 and len(faces) >= sides + 2:
            break
    else:
        raise AssertionError("rock %d" % seed)
    p, n, t = bevel(v, faces, soft, rng, .004)
    size = p.max(0) - p.min(0)
    p, n = (p - (p.max(0) + p.min(0)) / 2) / size, unit(n * size)
    t = outward(p, t, n)
    # 底面看不见，去掉朝下的主面
    face = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    t = t[unit(face)[:, 1] > -.9]
    used, t = np.unique(t, return_inverse=True)
    p, n, t = p[used], n[used], t.reshape(-1, 3)
    # 画出来的层次：越低越暗，朝上的面稍亮
    tone = .70 + .30 * np.clip((p[:, 1] + .5) / .8, 0, 1) + .08 * np.clip(n[:, 1], 0, 1) + rng.normal(0, .015, len(p))
    return shape(p, n, tone, t, ROCK)


@functools.lru_cache(None)
def icosphere(level):
    g = (1 + 5 ** .5) / 2
    v = [(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)]
    v = [unit(np.array(p, "f8")) for p in v]
    t = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    for _ in range(level):
        mid, out = {}, []

        def half(a, b):
            k = (min(a, b), max(a, b))
            if k not in mid:
                mid[k] = len(v)
                v.append(unit(v[a] + v[b]))
            return mid[k]
        for a, b, c in t:
            x, y, z = half(a, b), half(b, c), half(c, a)
            out += [(a, x, z), (b, y, x), (c, z, y), (x, y, z)]
        t = out
    return np.array(v), np.array(t, "i4")


@functools.lru_cache(None)
def pebble(seed, level=1):
    """河滩石、果子：圆滑的鹅卵石。"""
    rng = np.random.default_rng(seed + 5000)
    v, t = icosphere(level)
    k = rng.normal(0, 1, (4, 3))
    bump = sum(np.cos(v @ a * 1.7 + i) for i, a in enumerate(k)) * .045
    p = v * (1 + bump)[:, None]
    p = (p - (p.max(0) + p.min(0)) / 2) / (p.max(0) - p.min(0))
    n = unit(v + rng.normal(0, .04, v.shape))
    tone = .72 + .30 * np.clip(p[:, 1] + .5, 0, 1)
    return shape(p, n, tone, t, ROCK)


def ball(level=0, cls=LEAVES, low=.66):
    v, t = icosphere(level)
    return shape(v * .5, v, low + (1.12 - low) * np.clip(v[:, 1] * .5 + .5, 0, 1), t, cls)


# ---------------------------------------------------------------- 枝叶：一层压一层带缺口的裙摆
def skirt(rng, lobes, top, hem, centre=(0, 0), notch=.17, drop=.06, phase=0.0, shade=(.50, 1.10, .74), round_=.55, core=None):
    """一层：上圈（top：半径、高）藏在上一层底下，下摆（hem：半径、高）是一圈圆叶瓣，瓣间一道缺口。
    shade：上圈、叶瓣、缺口的明暗。core 给出尖顶高度时不要上圈，直接收成一点。"""
    m = lobes * 3
    k = np.arange(m) % 3                                           # 0 瓣左、1 瓣右、2 缺口
    a = phase + (np.arange(lobes).repeat(3) + np.where(k == 0, -.20, np.where(k == 1, .24, .52)) + rng.uniform(-.05, .05, m)) / lobes * 2 * np.pi
    lobe = rng.uniform(-.05, .06, lobes).repeat(3)
    r = hem[0] * np.where(k < 2, 1 + lobe, 1 - notch)
    y = hem[1] + np.where(k < 2, -drop, drop) + rng.uniform(-.35, .35, lobes).repeat(3) * drop
    outer = np.stack([np.cos(a) * r, y, np.sin(a) * r], -1)
    leaf = k < 2
    if core is None:
        b = phase + np.arange(lobes) / lobes * 2 * np.pi
        inner = np.stack([np.cos(b) * top[0], np.full(lobes, top[1]), np.sin(b) * top[0]], -1)
        ni = unit(np.stack([np.cos(b) * round_ * .6, np.full(lobes, 1.0), np.sin(b) * round_ * .6], -1))
        tri = [q for i in range(lobes) for q in ((m + i, 3 * i, 3 * i + 1), (m + i, 3 * i + 1, 3 * i + 2), (m + i, 3 * i + 2, m + (i + 1) % lobes), (m + (i + 1) % lobes, 3 * i + 2, (3 * i + 3) % m))]
        tone = np.concatenate([np.where(leaf, shade[1], shade[2]), np.full(lobes, shade[0])])
    else:
        inner, ni = np.array([[0, core, 0]]), UP[None]
        tri = [(m, i, (i + 1) % m) for i in range(m)]
        tone = np.concatenate([np.where(leaf, shade[1], shade[2]), [shade[0]]])
    pos = np.concatenate([outer, inner])
    pos[:, 0] += centre[0]
    pos[:, 2] += centre[1]
    out = unit(np.stack([np.cos(a), np.where(leaf, round_ * 1.1, round_ * 1.5), np.sin(a)], -1))
    nor = np.concatenate([out, ni])
    tone = tone * (1 + rng.uniform(-.06, .06, len(tone)))
    tri = np.array(tri)
    return shape(pos, nor, tone, outward(pos, tri, nor), LEAVES)


def warm(p, tips=(1.10, 1.03, .72), gaps=(.86, .96, 1.10)):
    """叶尖偏黄、层缝偏冷：按明暗给颜色，和官方树一样靠色相拉开层次。"""
    k = np.clip((p.tint[:, :1] - .55) / .55, 0, 1)
    return p._replace(tint=p.tint * (np.array(gaps) * (1 - k) + np.array(tips) * k))


@functools.lru_cache(None)
def bush(seed, lobes=8, layers=3):
    """一团灌木 / 阔叶树冠：下宽上圆，几层叶裙一层压一层，顶上一片圆帽。"""
    rng = np.random.default_rng(seed + 100)
    parts = []
    ys = np.linspace(-.42, .16, layers)
    for i, y in enumerate(ys):
        k = i / max(layers - 1, 1)
        r = .5 * math.sqrt(max(1 - (max(y + .06, -.05) / .60) ** 2, .05)) * (.98 if i else .92)
        rise = (ys[1] - ys[0]) * 1.12 if layers > 1 else .4
        parts.append(skirt(rng, max(lobes - i, 5), (r * .60, y + rise * .80), (r, y), centre=rng.normal(0, .015, 2), phase=rng.uniform(0, 6.28),
                           notch=.15, drop=.045, shade=(.44 + .06 * k, 1.0 + .08 * k, .66 + .05 * k), round_=.50 + .45 * k))
    parts.append(skirt(rng, max(lobes - layers, 5), None, (.335, .315), centre=rng.normal(0, .02, 2), phase=rng.uniform(0, 6.28), notch=.16, drop=.045, shade=(1.12, 1.10, .80), round_=1.5, core=.5))
    p = join(parts)
    low, high = p.pos.min(0), p.pos.max(0)
    return warm(p._replace(pos=(p.pos - (low + high) / 2) / (high - low)))


@functools.lru_cache(None)
def tier(seed, lobes=8, cap=True):
    """针叶树的一层：尖顶、微微外撇、下摆带缺口。替换原来的一个圆锥。cap=False：上面还压着一层，越往里越暗。"""
    rng = np.random.default_rng(seed + 900)
    m = lobes * 2
    ph = rng.uniform(0, 6.28)
    a = ph + (np.arange(m) + rng.uniform(-.14, .14, m)) / m * 2 * np.pi
    tip = np.arange(m) % 2 == 0
    r = np.where(tip, .52 + rng.uniform(-.02, .03, m), .425 + rng.uniform(-.02, .02, m))
    y = np.where(tip, -.5, -.37) + rng.uniform(-.02, .02, m)
    hem = np.stack([np.cos(a) * r, y, np.sin(a) * r], -1)
    b = ph + np.arange(lobes) / lobes * 2 * np.pi
    mid = np.stack([np.cos(b) * .285, np.full(lobes, -.02), np.sin(b) * .285], -1)
    pos = np.concatenate([hem, mid, [[rng.normal(0, .015), .5, rng.normal(0, .015)]]])
    tri = []
    for i in range(lobes):
        t0, n0, n1, j = 2 * i, 2 * i + 1, (2 * i - 1) % m, (i + 1) % lobes
        tri += [(m + i, t0, n0), (m + i, n1, t0), (m + i, n0, m + j), (m + lobes, m + i, m + j)]
    nor = np.concatenate([unit(np.stack([np.cos(a), np.where(tip, .75, 1.0), np.sin(a)], -1)), unit(np.stack([np.cos(b), np.full(lobes, .62), np.sin(b)], -1)), UP[None]])
    tone = np.concatenate([np.where(tip, 1.16, .82), np.full(lobes, .80 if cap else .62), [1.16 if cap else .34]]) * (1 + rng.uniform(-.05, .05, m + lobes + 1))
    tri = outward(pos, np.array(tri), nor)
    return warm(shape(pos, nor, tone, tri, LEAVES))


@functools.lru_cache(None)
def trunk(seed, sides=7, flare=1.55, taper=.72):
    """树干：根部外撇、往上收，竖向树皮。替换原来的圆柱（半径 0.5、高 1）。"""
    rng = np.random.default_rng(seed + 1700)
    a = rng.uniform(0, 6.28) + np.arange(sides) / sides * 2 * np.pi
    rings, tone = [], []
    for y, k, s in ((-.5, flare, .55), (-.36, 1.06, .82), (.5, taper, 1.0)):
        r = .5 * k * (1 + rng.uniform(-.09, .09, sides) * (2 if y == -.5 else 1))
        rings.append(np.stack([np.cos(a) * r, np.full(sides, y), np.sin(a) * r], -1))
        tone.append(np.full(sides, s) * (1 + rng.uniform(-.06, .06, sides)))
    pos = np.concatenate(rings)
    nor = np.tile(np.stack([np.cos(a), np.full(sides, .12), np.sin(a)], -1), (3, 1))
    nor[:sides, 1] = .7
    tri = []
    for k in range(2):
        for i in range(sides):
            j = (i + 1) % sides
            tri += [(k * sides + i, k * sides + sides + i, k * sides + j), (k * sides + j, k * sides + sides + i, k * sides + sides + j)]
    return shape(pos, nor, np.concatenate(tone), outward(pos, np.array(tri), nor), BARK)


def blade(rng, root, yaw, length, width, lift, droop, tone=(.62, 1.12)):
    """一片长叶：沿中脊折起，先扬后垂。6 个顶点 4 个三角。"""
    d = np.array([math.cos(yaw), 0, math.sin(yaw)])
    s = np.array([-d[2], 0, d[0]])
    p0 = np.asarray(root, "f8")
    p1 = p0 + d * length * .5 + UP * lift
    p2 = p0 + d * length + UP * (lift - droop)
    pos = np.array([p0, p1 + UP * width * .28, p2, p1 + s * width * .5, p1 - s * width * .5])
    up = unit(UP + d * .35)
    nor = np.array([up, up, unit(UP * .8 + d), unit(up + s * .7), unit(up - s * .7)])
    tri = np.array([(0, 3, 1), (0, 1, 4), (1, 3, 2), (1, 2, 4)])
    k = rng.uniform(.92, 1.08)
    return shape(pos, nor, np.array([tone[0], (tone[0] + tone[1]) / 2, tone[1], .92 * tone[1], .8 * tone[1]]) * k, outward(pos, tri, nor), LEAVES)


@functools.lru_cache(None)
def spray(seed, count=11):
    """竹叶 / 蕨叶的一簇：从中间往外挑、尖上垂下来。"""
    rng = np.random.default_rng(seed + 2500)
    parts = []
    for i in range(count):
        layer = i % 3
        yaw = i * 2.39996 + rng.uniform(-.3, .3)
        parts.append(blade(rng, (rng.normal(0, .05), -.12 + .2 * layer, rng.normal(0, .05)), yaw, rng.uniform(.40, .54) * (1 - .12 * layer), rng.uniform(.15, .21), rng.uniform(.10, .22), rng.uniform(.18, .46)))
    p = join(parts)
    low, high = p.pos.min(0), p.pos.max(0)
    return warm(p._replace(pos=(p.pos - (low + high) / 2) / np.maximum(high - low, .3) * np.array([1, 1, 1])), tips=(1.08, 1.05, .74))


@functools.lru_cache(None)
def cane(seed, sides=5):
    """竹竿：三个竹节各鼓一圈。"""
    rng = np.random.default_rng(seed + 3100)
    a = np.arange(sides) / sides * 2 * np.pi
    levels = [(-.5, .5, .72)]
    for y in (-.24, .02, .27):
        levels += [(y - .012, .46, .96), (y, .58, 1.22), (y + .016, .44, .70)]
    levels.append((.5, .38, 1.04))
    pos = np.concatenate([np.stack([np.cos(a) * r, np.full(sides, y), np.sin(a) * r], -1) for y, r, _ in levels])
    nor = np.tile(np.stack([np.cos(a), np.zeros(sides), np.sin(a)], -1), (len(levels), 1))
    tri = [q for k in range(len(levels) - 1) for i in range(sides) for q in ((k * sides + i, k * sides + sides + i, k * sides + (i + 1) % sides), (k * sides + (i + 1) % sides, k * sides + sides + i, k * sides + sides + (i + 1) % sides))]
    tone = np.repeat([s for _, _, s in levels], sides) * (1 + rng.uniform(-.03, .03, len(pos)))
    return shape(pos, nor, tone, outward(pos, np.array(tri), nor), BARK)


@functools.lru_cache(None)
def spike(seed):
    """芦苇穗、荆棘尖：弯一点的三棱锥。"""
    rng = np.random.default_rng(seed + 3300)
    a = rng.uniform(0, 6.28) + np.arange(3) / 3 * 2 * np.pi
    lean = rng.normal(0, .12, 2)
    pos = np.concatenate([np.stack([np.cos(a) * .5, np.full(3, -.5), np.sin(a) * .5], -1), np.stack([np.cos(a) * .3 + lean[0] * .4, np.full(3, .05), np.sin(a) * .3 + lean[1] * .4], -1), [[lean[0], .5, lean[1]]]])
    nor = np.concatenate([np.stack([np.cos(a), np.full(3, .3), np.sin(a)], -1)] * 2 + [UP[None]])
    tri = [q for i in range(3) for q in ((i, 3 + i, (i + 1) % 3), ((i + 1) % 3, 3 + i, 3 + (i + 1) % 3), (3 + i, 6, 3 + (i + 1) % 3))]
    return shape(pos, nor, np.array([.62] * 3 + [.92] * 3 + [1.15]), outward(pos, np.array(tri), nor), LEAVES)


def thatch(rng, n, top, hem, ragged=.03, bulge=.012, shade=(.62, .96, 1.08), lie=1.0):
    """压着一圈的草：n 绺，每绺中脊鼓起、两边收进缝里，檐口长短不齐。top / hem：(半径, 高)。"""
    w = rng.uniform(.72, 1.28, n)
    e = rng.uniform(0, 6.28) + np.concatenate([[0], np.cumsum(w)]) / w.sum() * 2 * np.pi
    slope = np.array([top[1] - hem[1], hem[0] - top[0]]) * [1, lie]
    slope = slope / np.linalg.norm(slope)                                       # 外法线：（往外, 往上）
    pos, nor, tone, tri = [], [], [], []
    for i in range(n):
        k, long_, drop = rng.uniform(.86, 1.12), rng.uniform(-ragged, ragged), rng.uniform(-ragged, ragged)
        base = len(pos)
        for a, side, lift in ((e[i], -1, 0), ((e[i] + e[i + 1]) / 2 + rng.uniform(-.03, .03), 0, 1), (e[i + 1], 1, 0)):
            d, s = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)])
            for t, u in enumerate((0, .52, 1)):
                r = top[0] + (hem[0] - top[0]) * u + (long_ if t == 2 else 0) - (.05 * hem[0] * (t == 2) if side else 0)
                y = top[1] + (hem[1] - top[1]) * u + (drop if t == 2 else 0) + .045 * (t == 1) * (hem[0] - top[0]) + (.02 * (t == 2) if side else 0)
                out = d * slope[0] + UP * slope[1]
                pos.append(d * r + UP * y + out * bulge * lift * (1 if t else .5))
                nor.append(out + s * side * .42 + d * .10 * t)
                tone.append(shade[t] * k * (1.05 if lift else .80))
        for j in (0, 1):
            for t in (0, 1):
                p, q = base + 3 * j + t, base + 3 * j + 3 + t
                tri += [(p, p + 1, q), (q, p + 1, q + 1)]
    pos, nor = np.array(pos), unit(np.array(nor))
    return shape(pos, nor, np.array(tone), outward(pos, np.array(tri), nor), STRAW)


@functools.lru_cache(None)
def haystack(seed):
    """草垛（y 0..1）：竖着码的垛身，上面苫两层草帘，檐口垂着参差的草梢，顶上扎一把草尖；脚下散一圈碎草。"""
    rng = np.random.default_rng(seed + 4100)
    parts = [thatch(rng, 19, (.420, .455), (.462, .012), .010, .014, (.66, 1.0, .78), .4),
             thatch(rng, 23, (.250, .720), (.520, .425), .030, .016, (.58, .98, 1.06)),
             thatch(rng, 15, (.035, .965), (.375, .600), .030, .018, (1.02, 1.04, 1.10)),
             thatch(rng, 6, (.012, 1.02), (.070, .925), .012, .006, (1.12, 1.0, .82), .5)]
    ring = skirt(rng, 13, (.42, .03), (.56, .010), phase=rng.uniform(0, 6.28), notch=.18, drop=.002, shade=(.60, .86, .74), round_=2.5)
    p = join(parts + [ring._replace(cls=np.full(len(ring.pos), STRAW, "u1"))])
    q = p.pos.copy()
    lean = rng.normal(0, .012, 2)
    q[:, 0], q[:, 1], q[:, 2] = q[:, 0] + lean[0] * q[:, 1] * 2, np.clip(q[:, 1], .004, 1), q[:, 2] + lean[1] * q[:, 1] * 2
    return warm(settle(p, q), tips=(1.0, 1.0, .97), gaps=(.94, .92, .88))


def oblong(a, b, r):
    """圆角矩形轮廓（半长 a、半宽 b、圆角 r）：按弧长取点。→ (周长, 取点函数：0..1 → 位置, 外法线)。"""
    r = min(r, a, b)
    t = np.linspace(0, np.pi / 2, 7)
    pos, nor = [], []
    for i, (cx, cz) in enumerate(((a - r, b - r), (-(a - r), b - r), (-(a - r), -(b - r)), (a - r, -(b - r)))):
        n = np.stack([np.cos(t + i * np.pi / 2), np.sin(t + i * np.pi / 2)], -1)
        pos.append(np.array([cx, cz]) + n * r)
        nor.append(n)
    pos, nor = np.concatenate(pos + [pos[0][:1]]), np.concatenate(nor + [nor[0][:1]])
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pos, axis=0), axis=1))])

    def at(s):
        s = np.asarray(s, "f8") % 1 * run[-1]
        p, n = (np.stack([np.interp(s, run, q[:, 0]), np.interp(s, run, q[:, 1])], -1) for q in (pos, nor))
        return p, n / np.linalg.norm(n, axis=1, keepdims=True)
    return float(run[-1]), at


def fringe(rng, at, lobes, top, hem, notch=.06, drop=.03, shade=(.52, 1.08, .74), tilt=.5):
    """沿任意轮廓垂下来的一圈叶瓣。top / hem：(往外多少, 高)，单位米。"""
    k = np.arange(lobes * 3) % 3
    s = (np.arange(lobes).repeat(3) + np.where(k == 0, -.22, np.where(k == 1, .24, .52)) + rng.uniform(-.06, .06, lobes * 3)) / lobes + rng.uniform(0, 1)
    p, n = at(s)
    out = hem[0] + np.where(k < 2, rng.uniform(-.02, .035, lobes).repeat(3), -notch)
    y = hem[1] + np.where(k < 2, -drop, drop) + rng.uniform(-.5, .5, lobes).repeat(3) * drop
    pos = [np.stack([p[:, 0] + n[:, 0] * out, y, p[:, 1] + n[:, 1] * out], -1)]
    q, m = at((np.arange(lobes) + 0.0) / lobes + s[0] + .22 / lobes)
    pos.append(np.stack([q[:, 0] + m[:, 0] * top[0], np.full(lobes, top[1]) + rng.uniform(-.02, .02, lobes), q[:, 1] + m[:, 1] * top[0]], -1))
    nor = np.concatenate([np.stack([n[:, 0], np.where(k < 2, tilt, tilt * 1.6), n[:, 1]], -1), np.stack([m[:, 0], np.full(lobes, tilt * 1.6), m[:, 1]], -1)])
    b = 3 * lobes
    tri = np.array([q for i in range(lobes) for q in ((b + i, 3 * i, 3 * i + 1), (b + i, 3 * i + 1, 3 * i + 2), (b + i, 3 * i + 2, b + (i + 1) % lobes), (b + (i + 1) % lobes, 3 * i + 2, (3 * i + 3) % b))])
    tone = np.concatenate([np.where(k < 2, shade[1], shade[2]), np.full(lobes, shade[0])]) * (1 + rng.uniform(-.07, .07, 4 * lobes))
    pos, nor = np.concatenate(pos), unit(nor)
    return shape(pos, nor, tone, outward(pos, tri, nor), LEAVES)


def main():
    count = {}
    for name, items in (("rock", [rock(i) for i in range(12)]), ("rock_small", [rock(40 + i, 5, .8, .09) for i in range(8)]), ("pebble", [pebble(i) for i in range(6)]), ("bush", [bush(i) for i in range(12)]),
                        ("crown", [bush(i, 11, 4) for i in range(8)]), ("tier", [tier(i) for i in range(8)]), ("trunk", [trunk(i) for i in range(6)]), ("spray", [spray(i) for i in range(8)]), ("cane", [cane(0)]),
                        ("spike", [spike(i) for i in range(6)]), ("haystack", [haystack(i) for i in range(4)]), ("ball", [ball()])):
        for p in items:
            assert np.isfinite(p.pos).all() and np.isfinite(p.normal).all(), name
            assert abs(np.linalg.norm(p.normal, axis=1) - 1).max() < 1e-6, name
            f = np.cross(p.pos[p.tri[:, 1]] - p.pos[p.tri[:, 0]], p.pos[p.tri[:, 2]] - p.pos[p.tri[:, 0]])
            assert np.linalg.norm(f, axis=1).min() > 1e-8, (name, "退化面")
            assert ((f * p.normal[p.tri].sum(1)).sum(1) >= 0).all(), (name, "绕序")
            low, high = p.pos.min(0), p.pos.max(0)
            y0 = 0 if name == "haystack" else -.5
            assert (low > [-.62, y0 - .02, -.62]).all() and (high < [.62, y0 + 1.02, .62]).all() or name in ("trunk", "cane"), (name, low, high)
        count[name] = (max(len(p.pos) for p in items), max(len(p.tri) for p in items))
    print("MOONWATCH_ART4_SHAPES_OK", count)


if __name__ == "__main__":
    main()
