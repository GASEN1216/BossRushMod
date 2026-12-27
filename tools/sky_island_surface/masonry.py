"""石作：桥墩、中继圆台、钟庭立柱与塔基、码头门柱、池沿、小石座。out/mesh/stone_<岛>_<格>.bytes、stone_bridge_<桥>_<格>.bytes。

旧件是八棱柱、圆盘、切角长方体，刷一层石色，近看就是积木。这里按原件的位置和轮廓一块块砌：错缝、倒角、每块深浅不一，
缝里发暗长苔，顶上铺散石板，雨痕从檐下往下淌。外形处处不超出原件，碰撞和走路的高度不变。
墩脚的六棱岩块换成岩层石，并进 land_bridge_<桥>（借地表着色器的岩层）。
材质：Solid + 石面层（_Baked = 1）；顶点色 rgb = 色调 / 2，法线 w = 遮蔽。
用法：python -X utf8 masonry.py
"""
import sys
import zlib
from pathlib import Path

import numpy as np
import shapely
import shapely.geometry as sg
from PIL import Image
from scipy.spatial import Voronoi

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import rocks  # noqa: E402
from geo import unit  # noqa: E402

CELL = 34.0
UP = np.array([0, 1., 0])
LIME, CHALK, SLATE, SOIL = np.array([1.0, .97, .90]), np.array([1.24, 1.20, 1.10]), np.array([.60, .68, .72]), np.array([.34, .33, .22])
MOSS = np.array([.50, .64, .27])


def seed(*key):
    return zlib.crc32("/".join(map(str, key)).encode())


class Pile:
    """攒一堆石件，按格子写盘。"""

    def __init__(self, name):
        self.name, self.rows = name, []
        self.damp = geo.Noise(seed(name, "damp"))

    def add(self, p, n, t, tint, ao, moss=0.0):
        """moss：这批件最多长多少苔；朝天的、背阴的先长。"""
        p, n = np.asarray(p, float), np.asarray(n, float)
        tint = np.broadcast_to(np.asarray(tint, float), (len(p), 3)).copy()
        if moss:
            q = self.damp.at(p[:, 0] / 1.7 + p[:, 1] / 2.3, p[:, 2] / 1.7 - p[:, 1] / 3.1) + .5 * self.damp.at(p[:, 0] / .6 + 31, p[:, 2] / .6 + p[:, 1] / .7)
            k = np.clip(q * .9 + n[:, 1] * .35 - .30 + moss * .5, 0, 1) * np.clip(moss * 1.4, 0, .85)
            tint += (MOSS * tint.mean(1, keepdims=True) - tint) * k[:, None]
        c = np.concatenate([np.clip(tint / 2, 0, 1), np.zeros((len(p), 1))], 1)
        self.rows.append((geo.pack(p, n, c, p[:, [0, 2]], np.broadcast_to(ao, len(p))), np.asarray(t), p.mean(0)))

    def write(self):
        cells = {}
        for v, t, c in self.rows:
            cells.setdefault((int(np.floor(c[0] / CELL)), int(np.floor(c[2] / CELL))), []).append((v, t))
        total = 0
        for i, key in enumerate(sorted(cells)):
            v, t = geo.merge(cells[key])
            total += geo.save("stone_%s_%02d" % (self.name, i), v, [t])[1]
        geo.trim("stone_" + self.name, len(cells))
        return total


def tone(rng, base, spread=.10):
    """一块一个深浅：多数相近，少数泛黄、发青或被烟火熏黑。"""
    c = np.asarray(base) * np.exp(rng.normal(0, spread))
    c = c * np.exp(np.array([1, .1, -1.4]) * rng.normal(0, .035))
    pick = rng.random()
    return c * (.72 if pick < .06 else 1.14 if pick > .94 else 1)


# ---------------------------------------------------------------- 砌墙
def wall(pile, low, high, y0, y1, course, length, key, base=LIME, edge=.055, depth=.055, moss=.35, stain=0.0, flip=0):
    """照上下两圈多边形（同样多的角，逆时针）砌一圈错缝石墙。面在原轮廓以内，缝再往里缩 depth。"""
    rng = np.random.default_rng(seed(key))
    low, high = np.asarray(low, float), np.asarray(high, float)
    k, tall = len(low), y1 - y0
    count = max(1, int(round(tall / course)))
    cuts = y0 + tall * np.linspace(0, 1, count + 1)
    cuts[1:-1] += rng.uniform(-.13, .13, count - 1) * tall / count
    ring = lambda y: low + (high - low) * ((y - y0) / tall)
    mid = ring((y0 + y1) / 2)
    centre = mid.mean(0)
    face = np.zeros((k, 3))
    for q in range(k):
        a, b = mid[q], mid[(q + 1) % k]
        along = np.array([b[0] - a[0], 0, b[1] - a[1]])
        rise = ((high[q] + high[(q + 1) % k]) - (low[q] + low[(q + 1) % k])) / 2
        n = np.cross(along, [rise[0], tall, rise[1]])
        n /= np.linalg.norm(n)
        out = (a + b) / 2 - centre
        face[q] = n if n[0] * out[0] + n[2] * out[1] > 0 else -n
    mitre = np.array([(face[q - 1] + face[q]) / (1 + face[q - 1] @ face[q]) for q in range(k)])
    streak = geo.Noise(seed(key, "streak"))
    for j in range(count):
        a, b = cuts[j], cuts[j + 1]
        q = ring((a + b) / 2)
        side = np.linalg.norm(np.roll(q, -1, 0) - q, axis=1)
        run = np.r_[0, np.cumsum(side)]
        total = run[-1]
        m = max(3, int(round(total / length)))
        joint = (np.arange(m) + rng.uniform(-.24, .24, m) + ((j + flip) % 2) * .5) / m * total
        for c in run[:-1]:                                   # 接缝落在棱角边上会切出一条细石片，挪开
            d = (joint - c + total / 2) % total - total / 2
            joint = np.where(np.abs(d) < .24, c + np.where(d >= 0, .24, -.24), joint)
        joint = np.sort(joint % total)
        ys, rows = np.array([a, a + edge, b - edge, b]), np.array([-1, 0, 0, 1])
        for i in range(m):
            s0, s1 = joint[i], joint[(i + 1) % m] + (total if i == m - 1 else 0)
            if s1 - s0 < .12:
                continue
            e = min(edge, (s1 - s0) * .3)
            cols = [(s0, -1), (s0 + e, 0)]
            turns = [c + shift for shift in (0, total) for c in run[:-1] if s0 + e < c + shift < s1 - e]
            plan = []
            for s, f in cols + [(c, None) for c in sorted(turns)] + [(s1 - e, 0), (s1, 1)]:
                if f is None:
                    g = int(np.argmin(np.abs(run[:-1] - s % total)))
                    plan += [((g - 1) % k, 1.0, 0, g), (g, 0.0, 0, g)]
                else:
                    g = min(int(np.searchsorted(run, s % total, side="right")) - 1, k - 1)
                    plan.append((g, (s % total - run[g]) / side[g], f, -1))
            sunk = -rng.uniform(0, .035) - (.05 if rng.random() < .05 else 0)
            lean = rng.normal(0, .012, 2)
            p, n = np.zeros((4, len(plan), 3)), np.zeros((4, len(plan), 3))
            for r in range(4):
                line = ring(ys[r])
                for c, (g, f, border, corner) in enumerate(plan):
                    at = line[g] * (1 - f) + line[(g + 1) % k] * f
                    out = face[g] if corner < 0 else mitre[corner]
                    inside = rows[r] == 0 and border == 0
                    off = sunk + (c / max(len(plan) - 1, 1) - .5) * lean[0] + (r / 3 - .5) * lean[1] if inside else -depth
                    p[r, c] = np.array([at[0], ys[r], at[1]]) + out * min(off, 0)
                    d = line[(g + 1) % k] - line[g]
                    d = np.array([d[0], 0, d[1]]) / max(np.linalg.norm(d), 1e-9)
                    n[r, c] = face[g] * .66 + d * border * .75 + UP * rows[r] * .75 if not inside else face[g]
            t = []
            w = len(plan)
            for c in range(w - 1):
                if plan[c][3] >= 0 and plan[c][3] == plan[c + 1][3]:
                    continue                                 # 同一个棱角的两份顶点
                for r in range(3):
                    x = r * w + c
                    t += [(x, x + 1, x + w), (x + 1, x + w + 1, x + w)]
            t = np.array(t)
            p, n = p.reshape(-1, 3), unit(n.reshape(-1, 3))
            fn = np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]])
            big = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]).sum(0)
            if (big if np.linalg.norm(big) > 1e-9 else fn) @ n.sum(0) < 0:
                t = t[:, ::-1]
            inner = np.array([(rows[r] == 0) and plan[c][2] == 0 for r in range(4) for c in range(w)])
            c = np.tile(tone(rng, base), (len(p), 1))
            if stain:                                        # 檐下的雨痕
                u = np.arctan2(p[:, 2] - centre[1], p[:, 0] - centre[0]) * 3.0
                wet = np.clip(streak.at(u * 2.2 + 40, p[:, 1] * .05) * 1.4 + .1, 0, 1) * np.exp(-(y1 - p[:, 1]) / stain)
                c = c * (1 - .42 * wet[:, None])
            pile.add(p, n, t, c, np.where(inner, .97, .46), moss)


# ---------------------------------------------------------------- 铺石板
def inset(poly, by):
    """多边形每条边往里挪 by，角点按两边夹角走。poly 逆时针（x 右、z 上看）。"""
    d = np.roll(poly, -1, 0) - poly
    d = d / np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
    n = np.stack([-d[:, 1], d[:, 0]], -1)
    a, b = np.roll(n, 1, 0), n
    m = (a + b) / np.maximum(1 + (a * b).sum(1, keepdims=True), .35)
    return poly + m * by


def tidy(shape, least):
    """shapely 图形 → 一个个逆时针外圈，太短的边并掉。"""
    out = []
    for g in getattr(shape, "geoms", [shape]):
        if g.geom_type != "Polygon" or g.area < least:
            continue
        g = g.simplify(.012)
        p = np.array(g.exterior.coords)[:-1]
        keep = np.linalg.norm(p - np.roll(p, 1, 0), axis=1) > .02
        p = p[keep]
        if len(p) < 3:
            continue
        area = (p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]).sum()
        out.append(p if area > 0 else p[::-1])
    return out


def slabs(pile, shape, y, key, base=LIME, gap=.022, bevel=.040, drop=.050, moss=.30, sink=.018, spread=.10):
    """把一块平面图形做成一块铺地石：缩出石缝，外缘倒角落进缝里，面上各朝一点点歪。"""
    rng = np.random.default_rng(seed(key))
    for poly in tidy(shape.buffer(-gap - .045, join_style=2).buffer(.045, join_style=2), .02):       # 被星角切剩的尖刺一并磨掉
        b = min(bevel, np.ptp(poly, axis=0).min() * .18)
        for _ in range(4):
            top = inset(poly, b)
            if sg.Polygon(top).is_valid:
                break
            b *= .5
        n, c = len(poly), poly.mean(0)
        lean = np.clip(rng.normal(0, .010, 2), -.018, .018) * min(1, .55 / np.linalg.norm(poly - c, axis=1).max())
        lift = -min(abs(rng.normal(0, sink)), sink * 1.2)     # 别沉到填缝土底下去
        h = lambda q: y + lift + (q - c) @ lean
        p = np.concatenate([np.stack([poly[:, 0], h(poly) - drop, poly[:, 1]], -1), np.stack([top[:, 0], h(top), top[:, 1]], -1), [[top[:, 0].mean(), h(top).mean(), top[:, 1].mean()]]])
        d = np.roll(poly, -1, 0) - np.roll(poly, 1, 0)
        d = d / np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
        out = np.stack([d[:, 1], np.zeros(n), -d[:, 0]], -1)
        flat = unit(np.array([-lean[0], 1, -lean[1]]))
        nor = np.concatenate([unit(out * .75 + UP * .62), unit(flat + out * .16), flat[None]])
        i, j = np.arange(n), (np.arange(n) + 1) % n
        t = np.concatenate([np.stack([i, i + n, j], -1), np.stack([j, i + n, j + n], -1)])
        star = sg.Polygon(top)
        if star.is_valid and star.contains(sg.Point(top.mean(0))) and star.convex_hull.area < star.area * 1.12:
            t = np.concatenate([t, np.stack([i + n, np.full(n, 2 * n), j + n], -1)])
        else:                                                # 凹得厉害的（星角之间的填石）老老实实剖分
            tri = shapely.constrained_delaunay_triangles(star.buffer(0))
            where = {tuple(np.round(q, 6)): k for k, q in enumerate(top)}
            for g in tri.geoms:
                ids = [where.get(tuple(np.round(q, 6))) for q in np.array(g.exterior.coords)[:3]]
                if None not in ids and len(set(ids)) == 3:
                    t = np.concatenate([t, [[k + n for k in ids]]])
        f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        t = np.where((f[:, 1] < 0)[:, None], t[:, ::-1], t)
        pile.add(p, nor, t, tone(rng, base, spread), np.concatenate([np.full(n, .42), np.full(n, .94), [1.0]]), moss)


def bed(pile, centre, r, y, key):
    """石缝底下的填土。"""
    n = 40
    a = np.arange(n) / n * 2 * np.pi
    p = np.concatenate([[[centre[0], y, centre[1]]], np.stack([centre[0] + np.cos(a) * r, np.full(n, y), centre[1] + np.sin(a) * r], -1)])
    t = np.stack([np.zeros(n, int), (np.arange(n) + 1) % n + 1, np.arange(n) + 1], -1)
    if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]])[1] < 0:
        t = t[:, ::-1]
    pile.add(p, np.tile(UP, (n + 1, 1)), t, SOIL, .7, .8)


def floor(pile, shape, y):
    """一块平面填缝土，形状随意（可以带洞）。"""
    for g in getattr(shape, "geoms", [shape]):
        tri = np.array([np.array(q.exterior.coords)[:3] for q in shapely.constrained_delaunay_triangles(g).geoms])
        p = np.stack([tri[..., 0], np.full(tri.shape[:2], y), tri[..., 1]], -1).reshape(-1, 3)
        t = np.arange(len(p)).reshape(-1, 3)
        down = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])[:, 1] < 0
        pile.add(p, np.tile(UP, (len(p), 1)), np.where(down[:, None], t[:, ::-1], t), SOIL, .7, .8)


def crazy(pile, area, y, size, key, **more):
    """散铺的不规则石板（泰森多边形），铺满一块平面图形。"""
    rng = np.random.default_rng(seed(key, "crazy"))
    x0, z0, x1, z1 = area.bounds
    gx, gz = np.meshgrid(np.arange(x0 - size * 2, x1 + size * 2, size), np.arange(z0 - size * 2, z1 + size * 2, size))
    pts = np.stack([gx, gz], -1).reshape(-1, 2) + rng.uniform(-.36, .36, (gx.size, 2)) * size
    v = Voronoi(pts)
    for i, r in enumerate(v.point_region):
        ring = v.regions[r]
        if -1 in ring or len(ring) < 3:
            continue
        cell = sg.Polygon(v.vertices[ring]).intersection(area)
        if not cell.is_empty and cell.area > .06:
            slabs(pile, cell, y, (key, i), **more)


def sector(r0, r1, a0, a1, step=.32):
    n = max(2, int(np.ceil(abs(a1 - a0) * r1 / step)) + 1)
    a = np.linspace(a0, a1, n)
    out = np.stack([np.cos(a), np.sin(a)], -1)
    return sg.Polygon(np.concatenate([out * r1, out[::-1] * r0]) if r0 > 1e-3 else np.concatenate([out * r1, [[0, 0]]]))


def medallion(pile, centre, r, y, key, points=8):
    """中继平台的石盘：外一圈压边石，里面几圈放射石板，正中一颗八角罗盘星——每个星角一半白石一半青石，按年轮错开拼。"""
    from shapely.affinity import translate
    rng = np.random.default_rng(seed(key))
    put = lambda shape, tag, **k: slabs(pile, translate(shape, *centre), y, (key, tag), **k)
    kerb, star = r - .62, r * .62
    turn = np.radians(0)
    # 星：四长四短，绕着 120 度偏过来的正北（画面朝上）
    tips = [(turn + i * np.pi / 4, star if i % 2 == 0 else star * .66) for i in range(points)]
    notch = star * .30
    halves = []
    for i, (a, reach) in enumerate(tips):
        for s, base in ((-1, CHALK), (1, SLATE)):
            b = a + s * np.pi / points
            halves.append((sg.Polygon([(0, 0), (np.cos(a) * reach, np.sin(a) * reach), (np.cos(b) * notch, np.sin(b) * notch)]).buffer(0), base, (i, s)))
    whole = shapely.union_all([h[0] for h in halves]).buffer(.004)
    for shape, base, tag in halves:
        cuts = [0] + list(np.cumsum(rng.uniform(.62, 1.0, 12)) + .30)
        for j in range(len(cuts) - 1):
            piece = shape.intersection(sg.Point(0, 0).buffer(cuts[j + 1], 24).difference(sg.Point(0, 0).buffer(cuts[j], 24)) if cuts[j] else sg.Point(0, 0).buffer(cuts[j + 1], 24))
            if not piece.is_empty and piece.area > .015:
                put(piece, ("star",) + tag + (j,), base=base * .92, gap=.012, bevel=.020, drop=.030, moss=.10, sink=.006, spread=.07)
    # 星与压边之间：一圈圈放射石板，碰到星角就让开
    rings = np.linspace(notch * .9, kerb, max(3, int(round((kerb - notch) / .92))) + 1)
    for j in range(len(rings) - 1):
        n = max(8, int(round(2 * np.pi * (rings[j] + rings[j + 1]) / 2 / 1.05 / 8)) * 8)
        shift = (j % 2) * .5
        for i in range(n):
            a0, a1 = (i + shift) / n * 2 * np.pi, (i + 1 + shift) / n * 2 * np.pi
            piece = sector(rings[j], rings[j + 1], a0, a1).difference(whole)
            if not piece.is_empty and piece.area > .05:
                put(piece, ("ring", j, i), moss=.28)
    n = int(round(2 * np.pi * r / 1.25))
    a = (np.arange(n) + rng.uniform(-.10, .10, n)) / n * 2 * np.pi
    for i, (a0, a1) in enumerate(zip(a, np.append(a[1:], a[0] + 2 * np.pi))):
        put(sector(kerb, r, a0, a1), ("kerb", i), base=LIME * .90, bevel=.06, drop=.07, moss=.45)
    bed(pile, centre, r - .05, y - .040, key)                 # 填缝土盖过桥板最高的那几块


def circle(r, n=28):
    a = np.arange(n) / n * 2 * np.pi
    return np.stack([np.cos(a) * r, np.sin(a) * r], -1)


# ---------------------------------------------------------------- 池沿
def kerbstones(pile, half, centre, y0, y1, width, length, key, base, rough, corner):
    """水池一圈岸石：沿长方形水面的边摆，转角走圆。rough 越大越像天然石块：宽窄、里外、高低都不齐。"""
    rng = np.random.default_rng(seed(key))
    line = np.array(sg.box(-half[0], -half[1], half[0], half[1]).buffer(-corner).buffer(corner, 12).exterior.coords)[:-1]
    p = np.stack([line[:, 0], np.zeros(len(line)), line[:, 1]], -1)
    p, s, total = geo.resample(p, .06)
    if (p[:, 0] * np.roll(p[:, 2], -1) - np.roll(p[:, 0], -1) * p[:, 2]).sum() < 0:
        p = p[::-1]
    count = int(round(total / length))
    cut = (np.arange(count) + rng.uniform(-.25, .25, count) * (1 + rough)) / count * total
    cut = np.append(np.sort(cut), np.sort(cut)[0] + total)
    at = lambda q: np.stack([np.interp(q % total, np.append(s, total), np.append(p[:, k], p[0, k])) for k in (0, 2)], -1)
    for i in range(count):
        a, b = cut[i] + .018 + rough * .02, cut[i + 1] - .018 - rough * .02
        if b - a < .12:
            continue
        n = max(3, int((b - a) / .28) + 2)
        u = np.linspace(a, b, n)
        c = at(u)
        d = unit(at(u + .05) - at(u - .05))
        out = np.stack([d[:, 1], -d[:, 0]], -1)                      # 逆时针走，右手边是池外
        w = width * (1 + rough * rng.uniform(-.28, .30))
        slide = rough * rng.uniform(-.10, .10)
        top = y1 + rough * rng.uniform(-.09, .05) - abs(rng.normal(0, .012))
        tilt = rng.normal(0, .02 + rough * .05, 2)
        pinch = np.ones(n)
        pinch[[0, -1]] = 1 - (.10 + rough * .22)
        wob = 1 + rough * .16 * np.sin(np.linspace(0, 3.1, n) * rng.uniform(.6, 1.6) + rng.random() * 6)
        # 断面：外脚 → 外棱 → 外肩 → 内肩 → 内棱 → 内脚（没进水里）
        shape = ((.50, y0, .35), (.50, top - .055, .62), (.41, top, .97), (-.41, top, .97), (-.50, top - .055, .62), (-.52, y0 - .22, .35))
        rows, nor, ao = [], [], []
        lean = (.95, .70, .16, .16, .70, .95)
        for r, (x, y, shade) in enumerate(shape):
            side = 1 if x > 0 else -1
            off = (x * w * wob * pinch + slide)[:, None]
            q = c + out * off
            h = np.full(n, y) if r in (0, 5) else y + (u - u.mean()) * tilt[0] + x * w * tilt[1] - (1 - pinch) * .10
            rows.append(np.stack([centre[0] + q[:, 0], h, centre[1] + q[:, 1]], -1))
            v = np.stack([out[:, 0] * side * lean[r], np.full(n, 1 - lean[r] * .75), out[:, 1] * side * lean[r]], -1)
            v[0] -= np.array([d[0, 0], 0, d[0, 1]]) * .55
            v[-1] += np.array([d[-1, 0], 0, d[-1, 1]]) * .55
            nor.append(unit(v))
            ao.append(np.full(n, shade) * np.where(pinch < 1, .72, 1))
        k = len(shape)
        q, v = np.concatenate(rows), np.concatenate(nor)
        i0, j0 = np.meshgrid(np.arange(k - 1), np.arange(n - 1), indexing="ij")
        x = (i0 * n + j0).reshape(-1)
        t = np.concatenate([np.stack([x, x + 1, x + n], -1), np.stack([x + 1, x + n + 1, x + n], -1)])
        # 两头封口
        for e, sign in ((0, -1), (n - 1, 1)):
            ring = np.arange(k) * n + e
            base_ = len(q)
            q = np.concatenate([q, q[ring]])
            v = np.concatenate([v, np.tile(np.array([d[e, 0], .15, d[e, 1]]) * sign, (k, 1))])
            ao.append(np.full(k, .42))
            t = np.concatenate([t, [(base_, base_ + g, base_ + g + 1) for g in range(1, k - 1)]])
        f = np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]])
        flip = (f * v[t].sum(1)).sum(1) < 0
        t = np.where(flip[:, None], t[:, ::-1], t)
        pile.add(q, unit(v), t, tone(rng, base, .09 + rough * .06), np.concatenate(ao), .45 + rough * .35)


# ---------------------------------------------------------------- 车出来的小座
def turned(pile, centre, y0, profile, key, base=CHALK, sides=20):
    """石座：一段段转出来的断面（半径, 高）。"""
    rng = np.random.default_rng(seed(key))
    a = np.arange(sides) / sides * 2 * np.pi
    out = np.stack([np.cos(a), np.zeros(sides), np.sin(a)], -1)
    prof = np.asarray(profile, float)
    chip = 1 - .012 * rng.random((len(prof), sides)) - .05 * (rng.random((len(prof), sides)) < .05)
    p = np.array([centre[0], y0, centre[1]]) + out[None] * (prof[:, :1] * chip)[..., None] + UP * prof[:, 1][:, None, None]
    d = np.gradient(prof, axis=0)
    slope = np.stack([d[:, 1], -d[:, 0]], -1)
    slope /= np.maximum(np.linalg.norm(slope, axis=1, keepdims=True), 1e-9)
    n = out[None] * slope[:, 0][:, None, None] + UP * slope[:, 1][:, None, None]
    i, j = np.meshgrid(np.arange(len(prof) - 1), np.arange(sides), indexing="ij")
    x, y = (i * sides + j).reshape(-1), (i * sides + (j + 1) % sides).reshape(-1)
    t = np.concatenate([np.stack([x, y, x + sides], -1), np.stack([y, y + sides, x + sides], -1)])
    p, n = p.reshape(-1, 3), n.reshape(-1, 3)
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    t = np.where(((f * n[t].sum(1)).sum(1) < 0)[:, None], t[:, ::-1], t)
    ao = np.repeat(np.clip(.52 + .5 * (prof[:, 1] - prof[0, 1]) / .5, .52, 1) * np.where(np.gradient(prof[:, 0]) > .02, .8, 1), sides)
    pile.add(p, unit(n), t, tone(rng, base, .05), ao, .35)


# ---------------------------------------------------------------- 按原件的位置砌
def ring_at(m, tris, high):
    """一件棱柱上圈或下圈的角点（逆时针）。"""
    v = np.unique(np.round(m["v"][m["t"][tris]].reshape(-1, 3), 3), axis=0)
    y = v[:, 1].max() if high else v[:, 1].min()
    q = v[np.abs(v[:, 1] - y) < .02][:, [0, 2]]
    c = q.mean(0)
    q = q[np.linalg.norm(q - c, axis=1) > .3]
    return q[np.argsort(np.arctan2(q[:, 1] - c[1], q[:, 0] - c[0]))], y


def shrink(q, by):
    c = q.mean(0)
    r = np.linalg.norm(q - c, axis=1, keepdims=True)
    return c + (q - c) * (r - by) / r


def piers(bridge, pile):
    """桥墩：墩身缩进一圈，顶上一道挑出来的压顶石，腰上一道箍，墩顶散铺石板。返回墩顶外圈，给草和藤落脚。"""
    m = geo.load("VIS_Bridge_%s_Limestone" % bridge)
    label, count = geo.parts(m)
    tops = []
    for k in range(count):
        low, y0 = ring_at(m, label == k, False)
        high, y1 = ring_at(m, label == k, True)
        at = lambda y: low + (high - low) * ((y - y0) / (y1 - y0))
        key = (bridge, k)
        crown, belt = y1 - .95, y0 + (y1 - y0) * .46
        wall(pile, shrink(at(belt + .7), .26), shrink(at(crown), .26), belt + .7, crown, .84, 1.70, key + ("shaft",), stain=3.2)
        wall(pile, shrink(at(belt), .08), shrink(at(belt + .7), .08), belt, belt + .7, .7, 1.45, key + ("belt",), base=LIME * 1.06)
        wall(pile, shrink(at(y0), .26), shrink(at(belt), .26), y0, belt, 1.15, 2.3, key + ("foot",), base=LIME * .92)
        wall(pile, shrink(at(crown), .02), shrink(at(y1 - .03), .02), crown, y1 - .03, .5, 1.35, key + ("crown",), base=LIME * 1.08, edge=.07, flip=k)
        cap = shrink(at(y1 - .03), .02)
        crazy(pile, sg.Polygon(shrink(cap, .01)), y1, 1.15, key + ("top",), moss=.55)
        bed(pile, cap.mean(0), float(np.linalg.norm(cap - cap.mean(0), axis=1).min()) * .96, y1 - .062, key)
        tops.append((cap, y1))
    return tops


def footing(bridge):
    """墩脚的六棱岩块 → 岩层石。"""
    m = geo.load("VIS_Bridge_%s_Rock" % bridge)
    label, count = geo.parts(m)
    out = []
    for k in range(count):
        v = m["v"][m["t"][label == k]].reshape(-1, 3)
        pack, t = rocks.carve(v, v[:, 1].min() - 9, "bridge/%s/rock/%d" % (bridge, k))
        out.append((pack, t))
    return out


def relays():
    """中继平台正中那块石盘：桥号 → 圆心、半径、桥面高（旧石灰石盘比桥面高 5 厘米）。"""
    out = {}
    for name in geo.names("VIS_Bridge_", "_GroundDetail_Limestone"):
        v = geo.load(name)["v"]
        low, high = v.min(0), v.max(0)
        bridge = name[len("VIS_Bridge_"):-len("_GroundDetail_Limestone")]
        out[bridge] = (np.array([(low[0] + high[0]) / 2, (low[2] + high[2]) / 2]), float(high[0] - low[0]) / 2, float(high[1]) - .05)
    return out


def octagon(m, tris, at):
    """切角柱某个高度附近一圈角点。"""
    v = np.unique(np.round(m["v"][m["t"][tris]].reshape(-1, 3), 3), axis=0)
    ys = np.unique(np.round(v[:, 1], 2))
    y = ys[np.argmin(np.abs(ys - at))]
    q = v[np.abs(v[:, 1] - y) < .02][:, [0, 2]]
    c = q.mean(0)
    q = q[np.argsort(np.arctan2(q[:, 1] - c[1], q[:, 0] - c[0]))]
    hull = np.array(sg.MultiPoint(q).convex_hull.exterior.coords)[:-1]
    area = (hull[:, 0] * np.roll(hull[:, 1], -1) - np.roll(hull[:, 0], -1) * hull[:, 1]).sum()
    return hull if area > 0 else hull[::-1]


def cut_corner(q, by):
    """往里缩一圈，切角保持 45 度。"""
    return np.array(sg.Polygon(q).buffer(-by, join_style=2).simplify(.001).exterior.coords)[:-1][::-1] if by else q


def court():
    """归航钟庭：两根大立柱与塔基。高处的拱石照旧。"""
    pile = Pile("H")
    m = geo.load("VIS_H_Limestone")
    label, count = geo.parts(m)
    low, high, tris = geo.boxes(m, label, count)
    for k in np.nonzero(tris == 60)[0]:
        q = octagon(m, label == k, 40)
        y0, y1 = low[k][1] + 2.1, high[k][1]
        c = (low[k] + high[k])[[0, 2]] / 2
        body = c + (q - c) * (1 - .05)
        shaft = (q - c) * .90
        wall(pile, body, body, y0, y0 + 13.6, .82, 1.55, ("H", "pillar", int(k)), base=LIME * 1.04, stain=2.2)
        wall(pile, c + (q - c) * .995, c + (q - c) * .995, y0 + 13.6, y0 + 14.4, .8, 1.4, ("H", "band", int(k)), base=CHALK)
        wall(pile, body, body, y0 + 14.4, y1, 1.2, 2.4, ("H", "upper", int(k)), base=LIME * 1.04)
    m = geo.load("VIS_H_Chalk")
    label, count = geo.parts(m)
    low, high, tris = geo.boxes(m, label, count)
    for k in np.nonzero(tris == 60)[0]:
        q = octagon(m, label == k, (low[k][1] + high[k][1]) / 2)
        y0, y1 = low[k][1], high[k][1]
        c = (low[k] + high[k])[[0, 2]] / 2
        step = c + (q - c) * .965
        wall(pile, q, q, y0, y0 + .95, .95, 1.5, ("H", "plinth", int(k)), base=CHALK * .94, moss=.6)
        wall(pile, step, step, y0 + .95, y1 - .05, .60, 1.25, ("H", "base", int(k)), base=CHALK)
        ledge = sg.Polygon(q).buffer(-.01, join_style=2).difference(sg.Polygon(step).buffer(-.18, join_style=2))
        border(pile, ledge, c, y0 + .95, 1.2, ("H", "ledge", int(k)), CHALK * .96)
        top = sg.Polygon(step).buffer(-.01, join_style=2).difference(sg.Polygon(c + shaft))
        border(pile, top, c, y1 - .05, 1.1, ("H", "seat", int(k)), CHALK)
    return pile


def border(pile, shape, centre, y, length, key, base):
    """一圈平台面：按放射线切成一块块压边石。"""
    r = 12.0
    c = np.asarray(centre)
    n = int(round(shape.length / 2 / length))
    rng = np.random.default_rng(seed(key))
    a = (np.arange(n) + rng.uniform(-.15, .15, n)) / n * 2 * np.pi
    for i in range(n):
        a0, a1 = a[i], a[(i + 1) % n] + (2 * np.pi if i == n - 1 else 0)
        wedge = sg.Polygon([c, c + r * np.array([np.cos(a0), np.sin(a0)]), c + r * 1.2 * np.array([np.cos((a0 + a1) / 2), np.sin((a0 + a1) / 2)]), c + r * np.array([np.cos(a1), np.sin(a1)])])
        slabs(pile, shape.intersection(wedge), y, (key, i), base=base, moss=.5)
    floor(pile, shape.buffer(-.03, join_style=2), y - .040)


def gate():
    """登云码头的一对门柱：柱础、一节节鼓石、柱头。"""
    pile = Pile("A")
    m = geo.load("VIS_A_Limestone")
    label, count = geo.parts(m)
    low, high, _ = geo.boxes(m, label, count)
    for k in range(count):
        c, r = (low[k] + high[k])[[0, 2]] / 2, float(high[k][0] - low[k][0]) / 2
        y0, y1 = low[k][1], high[k][1]
        q = circle(1, 16)
        wall(pile, c + q * r, c + q * r, y0, y0 + .52, .52, 1.1, ("A", k, "base"), base=LIME * .95, moss=.6)
        wall(pile, c + q * r * .84, c + q * r * .80, y0 + .52, y1 - .62, .92, 1.75, ("A", k, "drum"), base=LIME * 1.05, stain=1.8, edge=.035, depth=.030)
        wall(pile, c + q * r * .86, c + q * r, y1 - .62, y1 - .30, .32, 1.0, ("A", k, "neck"), base=CHALK)
        wall(pile, c + q * r, c + q * r, y1 - .30, y1 - .04, .26, 1.0, ("A", k, "cap"), base=CHALK)
        slabs(pile, sg.Polygon(c + q * r * .98), y1, ("A", k, "lid"), base=CHALK)
    return pile


def pools():
    """镜水寺的镜池：整齐的切石；蛙鸣池：大小不一的岸石。"""
    out = []
    for sid, half, width, length, base, rough, corner in (("F", (24.0, 15.03), .56, 1.45, CHALK * .92, .10, .9), ("S1", (9.03, 6.03), .66, .78, LIME * .92, 1.0, 1.6)):
        pile = Pile(sid)
        m = geo.load("VIS_%s_Ivory" % sid)
        label, count = geo.parts(m)
        low, high, tris = geo.boxes(m, label, count)
        k = int(np.nonzero(tris == 240)[0][0])
        kerbstones(pile, half, (low[k] + high[k])[[0, 2]] / 2, low[k][1], high[k][1], width, length, (sid, "kerb"), base, rough, corner)
        out.append(pile)
    return out


def blank_masks():
    """中继浮岛借地表着色器：没有路、没有田，全是草皮。"""
    folder = geo.OUT / "masks"
    for name, colour in (("mask_bridge", (0, 0, 255, 255)), ("more_bridge", (0, 0, 0, 255))):
        Image.new("RGBA", (16, 16), colour).save(folder / (name + ".png"))


def main():
    for old in list((geo.OUT / "mesh").glob("stone_*.bytes")) + list((geo.OUT / "mesh").glob("land_bridge_*.bytes")):
        old.unlink()
    blank_masks()
    count = 0
    relay = relays()
    for name in geo.names("VIS_Bridge_", "_Limestone"):
        if "GroundDetail" in name:
            continue
        bridge = name[len("VIS_Bridge_"):-len("_Limestone")]
        pile = Pile("bridge_" + bridge)
        piers(bridge, pile)
        rock = footing(bridge)
        if bridge in relay:
            centre, r, deck = relay[bridge]
            medallion(pile, centre, r, deck + .078, (bridge, "relay"))
        count += pile.write()
        v, t = geo.merge(rock)
        count += geo.save("land_bridge_" + bridge, v, [t])[1]
    for pile in [court(), gate()] + pools():
        count += pile.write()
    print("stone tris", count)


if __name__ == "__main__":
    main()
