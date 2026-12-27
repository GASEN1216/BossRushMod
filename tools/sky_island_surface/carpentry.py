"""木活：桥面、护栏、立柱、桌椅板凳，out/mesh/wood_<岛>_<格>.bytes 与 wood_bridge_<桥>_<段>.bytes。

旧场景的木件是方块和六棱柱，一根护栏三四十米不断头，桥面是一整张贴图。这里照着每个图元的位置和尺寸重做：
桥面一块块铺板（宽窄、色差、端头参差、缝），护栏按立柱断成一根根略弯的圆木、绑上麻绳，厚板拆成几条木板，其余的留形状、换木纹走向。
外形不超出原件一两厘米，碰撞、摆位、走路的高度都不变。树干、树枝、板根归 plants.py。
材质：Solid + 木面层（_Baked = 1）；顶点色 rgb = 色调 / 2，法线 w = 遮蔽，UV 顺着木纹（每张 2.4 米）。
"""
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import lifeparts  # noqa: E402
from geo import prims, rod, unit  # noqa: E402
from plants import trunks  # noqa: E402

CELL, TILE = 34.0, 2.4
# 色调（乘在木面层上）：栏杆、立柱与暗梁、浅板、桥板、麻绳
TONE = {"Sky_Wood": (1.02, .90, .76), "Sky_WoodDark": (.52, .44, .38), "Sky_WoodLight": (1.42, 1.32, 1.16), "deck": (1.12, 1.02, .90), "rope": (1.75, 1.62, 1.20)}


# 旧件里两根长梁不是木头：码头门头整根贴着瓦片图，鸣风栈道挂铜铃的横梁是一根黄铜管。都改成原木，隔几米绑一道绳
BEAMS = {"A": "VIS_A_Teal", "E": "VIS_E_Brass"}


def moored(sid, v):
    """别处整只重做的：码头边停的飞艇（airship.py）、磨坊前的大水轮（waterwheel.py）。"""
    x, y, z = v.mean(0)
    return sid == "A" and x < -55.6 or sid == "C" and -204.8 < x < -193.6 and -74.9 < z < -72.0 and y > 9.9


def seed(*key):
    return zlib.crc32("/".join(map(str, key)).encode())


# ---------------------------------------------------------------- 拆图元
def block(v, count):
    """倒角方盒：中心、三个轴（行）、三个尺寸；不是就返回 None。"""
    if len(v) == 32 and count == 60:
        q = v[8:16]
        ex, ez = q[1] - q[0], q[3] - q[2]
        ey = v[24:32].mean(0) - v[:8].mean(0)
    elif len(v) == 8 and count == 12:
        near = np.argsort(np.linalg.norm(v - v[0], axis=1))
        ex, ey, ez = v[near[1]] - v[0], v[near[2]] - v[0], v[near[3]] - v[0]
        if abs(np.dot(unit(ex), unit(ey))) > .1:
            ey, ez = ez, v[near[4]] - v[0]
    else:
        return None
    axes = np.stack([unit(ex), unit(ey), unit(ez)])
    if np.abs(axes @ axes.T - np.eye(3)).max() > .06:
        return None
    p = (v - v.mean(0)) @ axes.T
    size = np.ptp(p, axis=0)
    return v.mean(0) + (p.max(0) + p.min(0)) / 2 @ axes, axes, size


# ---------------------------------------------------------------- 造形
class Pile:
    """攒一堆木件，按格子写盘。"""

    def __init__(self, name, ground=None):
        self.name, self.ground, self.rows = name, ground, []

    def add(self, p, n, t, tint, uv, ao):
        p = np.asarray(p, float)
        ao = np.broadcast_to(ao, len(p)).astype(float)
        if self.ground is not None:                       # 贴地的一截发暗、发潮
            low = np.clip((p[:, 1] - self.ground) / .45, 0, 1)
            ao = ao * (.58 + .42 * low)
        c = np.concatenate([np.clip(np.broadcast_to(tint, (len(p), 3)) / 2, 0, 1), np.zeros((len(p), 1))], 1)
        self.rows.append((geo.pack(p, n, c, uv, ao), np.asarray(t), p.mean(0)))

    def write(self, split=True):
        cells = {}
        for v, t, c in self.rows:
            cells.setdefault((int(np.floor(c[0] / CELL)), int(np.floor(c[2] / CELL))) if split else 0, []).append((v, t))
        total = 0
        for i, key in enumerate(sorted(cells)):
            v, t = geo.merge(cells[key])
            total += geo.save("wood_%s_%02d" % (self.name, i), v, [t])[1]
        geo.trim("wood_" + self.name, len(cells))
        return len(cells), total


def shade(rng, tone, spread=.13):
    """一根一个深浅：多数相近，少数晒得发白或发黑。"""
    c = np.array(TONE[tone]) * np.exp(rng.normal(0, spread)) * np.exp(rng.normal(0, .035, 3))
    pick = rng.random()
    return np.clip(c * (.70 if pick < .08 else 1.25 if pick > .93 else 1), .05, 1.95)


def sweep(pile, path, radius, tone, key, sides=8, caps=(True, True), bow=0.0, tint=None, every=.62):
    """沿折线的一根圆木：粗细略有起伏、断面不圆，两头露出断面。半径处处不超过原件。every：每隔多少米一圈（弯得急的要密）。"""
    rng = np.random.default_rng(seed(key))
    path = np.asarray(path, float)
    along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    n = max(2, int(np.ceil(along[-1] / every)) + 1)
    s = np.linspace(0, along[-1], n)
    c = np.stack([np.interp(s, along, path[:, k]) for k in range(3)], -1)
    r = np.interp(s / max(along[-1], 1e-6), np.linspace(0, 1, len(np.atleast_1d(radius))), np.atleast_1d(radius))
    d = unit(np.gradient(c, axis=0))
    side = unit(np.cross(d, np.where(np.abs(d[:, 1:2]) > .9, [[1., 0, 0]], [[0, 1., 0]])))
    for i in range(1, n):
        q = side[i - 1] - d[i] * (side[i - 1] @ d[i])
        side[i] = q / np.linalg.norm(q)
    up = np.cross(d, side)
    if bow:
        a = rng.random() * 6.2832
        c = c + (side * np.cos(a) + up * np.sin(a)) * (np.sin(s / along[-1] * np.pi) * bow)[:, None]
    ang = np.arange(sides + 1) / sides * 2 * np.pi
    lobe = 1 - .10 * (.5 + .5 * np.sin(ang * 2 + rng.random() * 6)) - .06 * (.5 + .5 * np.sin(ang * 3 + rng.random() * 6))
    grow = 1 - .07 * rng.random(n)
    rr = r[:, None] * lobe[None] * grow[:, None]
    out = np.cos(ang)[None, :, None] * side[:, None] + np.sin(ang)[None, :, None] * up[:, None]
    p = (c[:, None] + out * rr[..., None]).reshape(-1, 3)
    i, j = np.meshgrid(np.arange(n - 1), np.arange(sides), indexing="ij")
    q = (i * (sides + 1) + j).reshape(-1)
    t = np.concatenate([np.stack([q, q + 1, q + sides + 1], -1), np.stack([q + 1, q + sides + 2, q + sides + 1], -1)])
    o = out.reshape(-1, 3)
    f = np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]])
    if f @ o[t[0, 0]] < 0:
        t = t[:, ::-1]
    base = rng.random(2) * 4
    round_ = float(np.mean(r)) * 2 * np.pi / TILE
    uv = np.stack([np.repeat((s / TILE)[:, None], sides + 1, 1).reshape(-1) + base[0], np.repeat((ang / (2 * np.pi) * round_)[None], n, 0).reshape(-1) + base[1]], -1)
    tint = shade(rng, tone) if tint is None else tint
    pile.add(p, o, t, tint, uv, np.repeat(np.where((np.arange(n) == 0) | (np.arange(n) == n - 1), .80, 1.0)[:, None], sides + 1, 1).reshape(-1))
    for end, on in ((0, caps[0]), (n - 1, caps[1])):
        if not on:
            continue
        ring = p[end * (sides + 1):(end + 1) * (sides + 1) - 1]
        face = -d[0] if end == 0 else d[-1]
        q = np.concatenate([c[end][None] + face * .004, ring])
        tri = np.stack([np.zeros(sides, int), np.arange(sides) + 1, (np.arange(sides) + 1) % sides + 1], -1)
        if np.cross(q[tri[0, 1]] - q[0], q[tri[0, 2]] - q[0]) @ face < 0:
            tri = tri[:, ::-1]
        pile.add(q, np.tile(face, (len(q), 1)), tri, np.clip(np.asarray(tint) * (1.12, 1.02, .86), 0, 1.95), (q - c[end]) @ np.stack([side[end], up[end]], 1) * .5 + base, np.r_[1.0, np.full(sides, .72)])
    return c, d


def plank(pile, centre, a, b, c, size, tone, key, tint=None, ends=(0.0, 0.0), warp=.006):
    """一条木板：a 顺木纹、b 板宽、c 板厚。边棱倒角、边线略弯。ends 两端再伸出多少。"""
    rng = np.random.default_rng(seed(key))
    l, w, h = size
    ch = min(.020, .16 * w, .22 * h)
    n = max(2, int(np.ceil(l / 1.25)) + 1)
    s = np.linspace(-l / 2 - ends[0], l / 2 + ends[1], n)
    left, right = -w / 2 + rng.uniform(0, warp, n), w / 2 - rng.uniform(0, warp, n)
    top, low = np.full(n, h / 2) - rng.uniform(0, min(warp, h * .04), n), np.full(n, -h / 2)
    # 断面八个点：上下各一条倒角
    b0, b1 = left[:, None], right[:, None]
    ys = np.concatenate([b0, b0, b0 + ch, b1 - ch, b1, b1, b1 - ch, b0 + ch], 1)
    zs = np.concatenate([low[:, None] + ch, top[:, None] - ch, top[:, None], top[:, None], top[:, None] - ch, low[:, None] + ch, low[:, None], low[:, None]], 1)
    ring = centre + s[:, None, None] * a + ys[..., None] * b + zs[..., None] * c      # (n, 8, 3)
    shapes, normals, uvs, tris, aos = [], [], [], [], []
    base = rng.random(2) * 4
    turn = np.stack([-b, unit(-b + c), c, unit(b + c), b, unit(b - c), -c, unit(-b - c)])
    run, k = 0.0, 0
    for f in range(8):
        e = (f + 1) % 8
        wide = float(np.linalg.norm(ring[0, e] - ring[0, f]))
        q = ring[:, [f, e]].reshape(-1, 3)
        face = np.tile(turn[f], (len(q), 1))
        i = np.arange(n - 1) * 2
        t = np.concatenate([np.stack([i, i + 1, i + 2], -1), np.stack([i + 1, i + 3, i + 2], -1)])
        if np.cross(q[t[0, 1]] - q[t[0, 0]], q[t[0, 2]] - q[t[0, 0]]) @ turn[f] < 0:
            t = t[:, ::-1]
        shapes.append(q)
        normals.append(face)
        uvs.append(np.stack([np.repeat(s, 2) / TILE + base[0], np.tile([run, run + wide], n) / TILE + base[1]], -1))
        tris.append(t + k)
        aos.append(np.full(len(q), {2: 1.0, 1: .92, 3: .92, 0: .62, 4: .62}.get(f, .40)))
        run += wide
        k += len(q)
    tint = shade(rng, tone) if tint is None else tint
    pile.add(np.concatenate(shapes), np.concatenate(normals), np.concatenate(tris), tint, np.concatenate(uvs), np.concatenate(aos))
    for end, face in ((0, -a), (n - 1, a)):
        q = ring[end]
        t = np.stack([np.zeros(6, int), np.arange(1, 7), np.arange(2, 8)], -1)
        if np.cross(q[1] - q[0], q[2] - q[0]) @ face < 0:
            t = t[:, ::-1]
        pile.add(q, np.tile(face, (8, 1)), t, np.clip(np.asarray(tint) * (.92, .82, .70), 0, 1.95), np.stack([(q - centre) @ b, (q - centre) @ c], -1) * .6 + base, .66)


def slab(pile, centre, axes, size, tone, key):
    """一块方料：又宽又薄的拆成几条木板，其余是一根方木。"""
    order = np.argsort(-size)
    a, b, c = (axes[k] for k in order)
    l, w, h = (float(size[k]) for k in order)
    if c[1] < -.5:
        c = -c
    if np.dot(np.cross(a, b), c) < 0:
        b = -b
    rng = np.random.default_rng(seed(key))
    if w > .52 and h < .45 * w and h < .55:
        n = max(2, int(round(w / rng.uniform(.30, .38))))
        cut = np.linspace(-w / 2, w / 2, n + 1)
        cut[1:-1] += rng.normal(0, .02, n - 1) * min(1, w / n / .3)
        for i in range(n):
            pieces = [(-l / 2, l / 2)]
            if l > 5:                                     # 长板接一两道头，错开
                k = max(2, int(round(l / rng.uniform(3.0, 4.2))))
                at = np.linspace(-l / 2, l / 2, k + 1)
                at[1:-1] += rng.uniform(-.7, .7, k - 1)
                pieces = list(zip(at[:-1], at[1:]))
            for j, (x0, x1) in enumerate(pieces):
                gap = rng.uniform(.006, .014)
                plank(pile, centre + a * (x0 + x1) / 2 + b * (cut[i] + cut[i + 1]) / 2 - c * rng.uniform(0, .008), a, b, c, (x1 - x0 - .012, cut[i + 1] - cut[i] - gap, h), tone, "%s/%d/%d" % (key, i, j))
        return n
    plank(pile, centre, a, b, c, (l, w, h), tone, key, warp=.010)
    return 1


def keep(pile, m, tri, v, tone, key):
    """认不出的形状（车过的、拼合的）：留原形，只换木纹走向和深浅。"""
    rng = np.random.default_rng(seed(key))
    c = v.mean(0)
    s, axis = np.linalg.svd(v - c, full_matrices=False)[1:]
    grain = axis[0] if s[0] > 1.25 * s[1] else np.array([0, 1., 0]) if abs(axis[2][1]) < .8 else axis[0]
    p = m["v"][m["t"][tri]]
    f = unit(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]))
    side = np.cross(f, grain)
    flat = np.linalg.norm(side, axis=1) < .35
    side = np.where(flat[:, None], np.cross(f, unit(np.array([.7, .1, .7]))), side)
    side = unit(side)
    run = unit(np.cross(side, f))
    base = rng.random(2) * 4
    uv = np.stack([((p - c) * run[:, None]).sum(-1), ((p - c) * side[:, None]).sum(-1)], -1).reshape(-1, 2) / TILE + base
    n = m["n"][m["tl"][tri]].reshape(-1, 3)
    pile.add(p.reshape(-1, 3), n, np.arange(len(p) * 3).reshape(-1, 3), shade(rng, tone), uv, .95)


def rope(pile, at, axis, radius, key):
    """绕三圈的麻绳。"""
    rng = np.random.default_rng(seed(key, "rope"))
    axis = unit(axis)
    side = unit(np.cross(axis, [0, 1., 0] if abs(axis[1]) < .9 else [1., 0, 0]))
    up = np.cross(axis, side)
    ang = np.arange(9) / 8 * 2 * np.pi
    out = np.cos(ang)[:, None] * side + np.sin(ang)[:, None] * up
    rows = [(-.085, .000, .45), (-.055, .030, 1), (-.028, .016, .55), (0, .034, 1), (.028, .016, .55), (.055, .030, 1), (.085, .000, .45)]
    tilt = side * rng.normal(0, .10) + up * rng.normal(0, .10)
    p = np.concatenate([at + axis * h + out * (radius + b) + axis * (out @ tilt)[:, None] * .5 for h, b, _ in rows])
    n = np.concatenate([unit(out + axis * np.sign(h) * (.5 if abs(h) > .06 else 0)) for h, _, _ in rows])
    q = (np.arange(6)[:, None] * 9 + np.arange(8)[None]).reshape(-1)
    t = np.concatenate([np.stack([q, q + 1, q + 9], -1), np.stack([q + 1, q + 10, q + 9], -1)])
    if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]]) @ n[t[0, 0]] < 0:
        t = t[:, ::-1]
    pile.add(p, n, t, shade(rng, "rope", .08), np.stack([np.tile(ang * radius / TILE, 7), np.repeat([r[0] for r in rows], 9) / TILE], -1) + rng.random(2), np.repeat([r[2] for r in rows], 9))


# ---------------------------------------------------------------- 护栏
def chains(rods):
    """首尾相接的横杆连成一条折线。"""
    ends = {}
    key = lambda q: tuple(np.round(q / .03).astype(int))
    for i, (a, b, r) in enumerate(rods):
        ends.setdefault(key(a), []).append(i)
        ends.setdefault(key(b), []).append(i)
    used, out = set(), []
    for i in range(len(rods)):
        if i in used:
            continue
        used.add(i)
        line = [rods[i][0], rods[i][1]]
        for front in (False, True):
            while True:
                tip = line[0] if front else line[-1]
                near = [j for j in ends.get(key(tip), []) if j not in used and abs(rods[j][2] - rods[i][2]) < .03]
                if not near:
                    break
                j = near[0]
                used.add(j)
                a, b, _ = rods[j]
                far = b if np.linalg.norm(a - tip) < np.linalg.norm(b - tip) else a
                line.insert(0, far) if front else line.append(far)
        out.append((np.array(line), rods[i][2]))
    return out


def rails(pile, lines, posts, key):
    """护栏横杆：在立柱处断开，一根一根搭上去，每个交点绑一道绳。"""
    feet = np.array([[p[0][0], p[0][1], p[0][2], p[1][1]] for p in posts]) if posts else np.zeros((0, 4))
    for n, (line, radius) in enumerate(lines):
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
        s = np.arange(0, run[-1], .08)
        at = np.stack([np.interp(s, run, line[:, k]) for k in range(3)], -1)
        stops = []
        if len(feet):
            d = np.linalg.norm(at[:, None, [0, 2]] - feet[None, :, [0, 2]], axis=-1)
            for j in np.nonzero(d.min(0) < .42)[0]:
                i = int(d[:, j].argmin())
                if feet[j, 1] - .2 < at[i, 1] < feet[j, 3] + .2:
                    stops.append((s[i], j))
        stops.sort()
        cut = [0.0] + [x for x, _ in stops if .5 < x < run[-1] - .5] + [run[-1]]
        cut = [cut[0]] + [b for a, b in zip(cut, cut[1:]) if b - a > .3 or b == cut[-1]]
        rng = np.random.default_rng(seed(key, "rail", n))
        for i, (a, b) in enumerate(zip(cut, cut[1:])):
            if b - a > 5.4:                               # 两柱之间太长（没有立柱的一段）就自己断
                k = int(np.ceil(b - a) / 3.6) + 1
                spans = list(zip(np.linspace(a, b, k)[:-1], np.linspace(a, b, k)[1:]))
            else:
                spans = [(a, b)]
            for j, (x0, x1) in enumerate(spans):
                x0, x1 = max(x0 - rng.uniform(.06, .16), 0), min(x1 + rng.uniform(.06, .16), run[-1])
                q = np.r_[x0, run[(run > x0 + .05) & (run < x1 - .05)], x1]
                p = np.stack([np.interp(q, run, line[:, k]) for k in range(3)], -1)
                p = p + rng.normal(0, .010, (1, 3)) + np.linspace(-1, 1, len(p))[:, None] * rng.normal(0, .010, (1, 3))
                taper = np.array([1.0, rng.uniform(.86, .97)]) * radius
                sweep(pile, p, taper if rng.random() < .5 else taper[::-1], "Sky_Wood", "%s/%d/%d/%d" % (key, n, i, j), 8, bow=.012)
        for x, j in stops:
            i = int(np.clip(x / .08, 0, len(at) - 1))
            rope(pile, np.array([feet[j, 0], at[i, 1], feet[j, 2]]), np.array([0, 1., 0]), .185, "%s/%d/%d" % (key, n, j))


def living(sid, m):
    """哪些图元是长着的树：plants.py 重做过的干与板根，加上干周围的树枝。"""
    wood = trunks(sid)
    mids = np.array([(w[2] + w[3]) / 2 for w in wood]) if wood else np.zeros((0, 3))
    feet = np.array([[(w[2][0] + w[3][0]) / 2, (w[2][2] + w[3][2]) / 2] for w in wood if w[0]])
    boughs = [(w[2] - .02, w[3] + .02) for w in wood if len(w[1]) == 72]      # 树拱：两节焊成一根，按图元只认得出半根

    def grown(v, tris):
        mid = (v.min(0) + v.max(0)) / 2
        if any((v.min(0) > low).all() and (v.max(0) < high).all() for low, high in boughs):
            return True
        if len(mids) and np.linalg.norm(mids - mid, axis=1).min() < .03:
            return True
        # 直的圆木是柴垛、树桩；树枝和板根一头粗一头尖，认不成圆木
        return (tris, len(v)) == (32, 18) and len(feet) > 0 and np.linalg.norm(feet - mid[[0, 2]], axis=1).min() < 5.5 and not rod(v, tris)
    return grown


def timbers(pile, names, sid):
    """一座岛（或一座桥）的所有木件。返回各类件数。"""
    rods, posts, count = [], [], dict(rod=0, slab=0, post=0, keep=0, rail=0, tree=0)
    grown = lambda v, tris: False
    for name in names:
        m = geo.load(name)
        if name == "VIS_%s_Wood" % sid:
            grown = living(sid, m)
        tone = m["mats"][0]
        life = lifeparts.stored(sid, m)
        if name == "VIS_%s_%s" % (sid, tone[4:]):
            life |= lifeparts.owned(sid, tone[4:], m)
        for k, (tri, v) in enumerate(prims(m)):
            key = "%s/%d" % (name, k)
            if moored(sid, v) or life[tri[0]]:               # 停着的飞艇、生活摆件（life.py）、货箱货台桌凳（yard.py）整只另做
                continue
            if name == "VIS_%s_Wood" % sid and grown(v, len(tri)):
                count["tree"] += 1                        # 树干、树枝、板根：plants.py 已重做
                continue
            r = rod(v, len(tri))
            if r:
                a, b, ra, rb, sides = r
                length = np.linalg.norm(b - a)
                flat = abs(b[1] - a[1]) < .35 * length
                if tone == "Sky_Wood" and sides == 6 and flat and .10 < ra < .18:
                    rods.append((a, b, ra))
                    continue
                if tone == "Sky_WoodDark" and sides == 8 and not flat and .15 < ra < .23 and 1.2 < length < 1.8:
                    lo, hi = (a, b) if a[1] < b[1] else (b, a)
                    posts.append((lo, hi, ra))
                    continue
                if name.startswith("VIS_Bridge") and tone == "Sky_WoodDark" and ra > .27:
                    continue                              # 旧纵梁：stringers 重做
                if length < 1.1 * max(ra, rb):            # 圆片（桌面、桶盖）
                    keep(pile, m, tri, v, tone, key)
                    count["keep"] += 1
                    continue
                r0 = max(ra, rb)
                sweep(pile, [a, b], (ra, rb), tone, key, 6 if r0 < .06 else 8 if r0 < .3 else 12)
                count["rod"] += 1
                continue
            q = block(v, len(tri))
            if q:
                count["slab"] += slab(pile, *q, tone, key)
                continue
            keep(pile, m, tri, v, tone, key)
            count["keep"] += 1
    for k, (lo, hi, r) in enumerate(posts):
        sweep(pile, [lo - [0, .05, 0], hi], (r * 1.02, r * .96), "Sky_WoodDark", "%s/post/%d" % (sid, k), 9, caps=(False, True))
        count["post"] += 1
    lines = chains(rods)
    rails(pile, lines, posts, sid)
    count["rail"] = len(lines)
    return count


# ---------------------------------------------------------------- 桥面
def deck(pile, bridge):
    """一行行横铺的桥板。板面与旧桥面同高（碰撞就在那里），端头参差；岸边的几行发潮长苔。"""
    rng = np.random.default_rng(seed("deck", bridge["id"]))
    sec = np.array(bridge["crossSections"], float)
    mid = sec.mean(1)
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))]
    total = run[-1]
    at = lambda s, side: np.stack([np.interp(s, run, sec[:, side, k]) for k in range(3)], -1)
    steps = []
    while sum(steps) < total:
        steps.append(rng.uniform(.27, .46))
    cuts = np.r_[0, np.cumsum(steps)] * total / sum(steps)
    boards = 0
    for i, (s0, s1) in enumerate(zip(cuts, cuts[1:])):
        gap = rng.uniform(.010, .026)
        a0, b0, a1, b1 = (at(s, side) for s, side in ((s0 + gap / 2, 0), (s0 + gap / 2, 1), (s1 - gap / 2, 0), (s1 - gap / 2, 1)))
        wide = np.linalg.norm((b0 + b1 - a0 - a1) / 2)
        n = max(1, int(round(wide / rng.uniform(3.1, 4.7))))
        u = np.linspace(0, 1, n + 1)
        u[1:-1] += rng.uniform(-.16, .16, n - 1) / n * 1.6
        u[0], u[-1] = -rng.uniform(-.01, .13) / wide, 1 + rng.uniform(-.01, .13) / wide
        for j in range(n):
            u0, u1 = u[j] + .008 / wide, u[j + 1] - .008 / wide
            skew = rng.normal(0, .006, 2)
            corner = lambda q, w, d: q[0] + (q[1] - q[0]) * w + unit((a1 + b1 - a0 - b0)) * d
            p00, p01, p10, p11 = corner((a0, b0), u0, skew[0]), corner((a0, b0), u1, skew[1]), corner((a1, b1), u0, skew[0]), corner((a1, b1), u1, skew[1])
            board(pile, p00, p01, p10, p11, bridge["id"], i, j, rng, min(s0, total - s1), (u0 + u1) / 2)
            boards += 1
    return boards


def board(pile, p00, p01, p10, p11, bid, i, j, rng, shore, across):
    """桥板：四角可以不是矩形（弯桥上里窄外宽）。"""
    l = np.linalg.norm(p01 - p00)
    n = max(2, int(np.ceil(l / 1.3)) + 1)
    f = np.linspace(0, 1, n)[:, None]
    low, high = p00 + (p01 - p00) * f, p10 + (p11 - p10) * f
    a, b = unit(p01 - p00), unit((p10 + p11 - p00 - p01))
    up = unit(np.cross(a, b))
    up = up if up[1] > 0 else -up
    lift = np.clip(rng.normal(.008, .006), 0, .022)
    tilt = rng.normal(0, .006, 2)                          # 每块板略有高低、歪斜
    low = low + up * (lift + tilt[0]) + b * rng.uniform(0, .008, (n, 1))
    high = high + up * (lift - tilt[0] * .5) - b * rng.uniform(0, .008, (n, 1))
    ch, th = .017, .075
    ring = np.stack([low - up * th, low - up * ch, low + b * ch, high - b * ch, high - up * ch, high - up * th], 1)
    face = np.stack([-b, unit(-b + up), up, up, unit(b + up), b])
    lean = unit(up + a * rng.normal(0, .02) + b * rng.normal(0, .035))
    face[2] = face[3] = lean
    p, nor = ring.reshape(-1, 3), np.tile(face, (n, 1))
    q = (np.arange(n - 1)[:, None] * 6 + np.arange(5)[None]).reshape(-1)
    t = np.concatenate([np.stack([q, q + 1, q + 6], -1), np.stack([q + 1, q + 7, q + 6], -1)])
    if np.cross(p[t[2, 1]] - p[t[2, 0]], p[t[2, 2]] - p[t[2, 0]]) @ up < 0:
        t = t[:, ::-1]
    base = rng.random(2) * 4
    s = f[:, 0] * l / TILE
    w = np.linalg.norm(high[0] - low[0])
    uv = np.stack([np.repeat(s, 6) + base[0], np.tile(np.array([-th, -ch, ch, w - ch, w, w + th]) / TILE, n) + base[1]], -1)
    tint = shade(rng, "deck", .12)
    damp = np.clip(1.3 - shore / 2.6, 0, 1) * rng.random() + (rng.random() < .06) * .5
    tint = tint * (1 - .45 * damp) + np.array([.42, .52, .24]) * .45 * damp
    edge = np.abs(np.repeat(f[:, 0], 6) - .5) * 2
    tone = tint[None] * (1 - .10 * edge ** 6 * (abs(across - .5) > .2))[:, None]
    pile.add(p, nor, t, tone, uv, np.tile([.25, .72, 1, 1, .72, .25], n))
    for end, out in ((0, -a), (n - 1, a)):
        r = ring[end]
        tri = np.stack([np.zeros(4, int), np.arange(1, 5), np.arange(2, 6)], -1)
        if np.cross(r[1] - r[0], r[2] - r[0]) @ out < 0:
            tri = tri[:, ::-1]
        pile.add(r, np.tile(out, (6, 1)), tri, np.clip(tint * (.86, .76, .64), 0, 1.95), np.stack([(r - r[0]) @ b, (r - r[0]) @ up], -1) * .6 + base, .6)


def shadow(pile, bridge):
    """板缝底下的一层暗面：缝里看到的是桥底的阴影，不是一条条发亮的云。"""
    sec = np.array(bridge["crossSections"], float)
    a, b = sec[:, 0], sec[:, 1]
    side = unit(b - a) * .24
    p = np.stack([a + side, b - side], 1).reshape(-1, 3) + np.array([0, -.14, 0])
    k = np.arange(len(sec) - 1) * 2
    t = np.concatenate([np.stack([k, k + 1, k + 2], -1), np.stack([k + 1, k + 3, k + 2], -1)])
    if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]])[1] < 0:
        t = t[:, ::-1]
    pile.add(p, np.tile([0., 1, 0], (len(p), 1)), t, (.16, .13, .11), p[:, [0, 2]] / TILE, .2)


def stringers(pile, bridge):
    """桥板底下的纵梁：两边各一根粗木，从侧面看得见。"""
    sec = np.array(bridge["crossSections"], float)
    for side in (0, 1):
        line = sec[:, side] + np.array([0, -.36, 0])
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
        k = max(1, int(round(run[-1] / 6.5)))
        for i, (a, b) in enumerate(zip(np.linspace(0, run[-1], k + 1)[:-1], np.linspace(0, run[-1], k + 1)[1:])):
            q = np.r_[a, run[(run > a + .1) & (run < b - .1)], b]
            sweep(pile, np.stack([np.interp(q, run, line[:, c]) for c in range(3)], -1), .27, "Sky_WoodDark", "%s/stringer/%d/%d" % (bridge["id"], side, i), 9)


def beams(pile, sid):
    for k, (tri, v) in enumerate(prims(geo.load(BEAMS[sid]))):
        r = rod(v, len(tri))
        if not r or np.linalg.norm(r[1] - r[0]) < 12:
            continue
        a, b, ra, rb, _ = r
        c, d = sweep(pile, [a, b], (ra, rb), "Sky_Wood", "%s/beam/%d" % (sid, k), 12, bow=.03)
        count = max(2, int(round(np.linalg.norm(b - a) / 3.1)))
        for i in range(count):
            rope(pile, a + (b - a) * (i + .5) / count, b - a, max(ra, rb) * .98, "%s/beam/%d/%d" % (sid, k, i))


def main(only=None):
    for old in (geo.OUT / "mesh").glob("wood_*.bytes"):
        if not only and "_ship" not in old.name:
            old.unlink()
    wood = lambda n: geo.index()[n]["mats"][0] in ("Sky_Wood", "Sky_WoodDark", "Sky_WoodLight") and "GroundDetail" not in n and "_Cliff_" not in n and not n.startswith("VIS_Ground_")
    for sid in geo.ISLANDS:
        if only and sid not in only:
            continue
        pile = Pile(sid, geo.ISLANDS[sid][1])
        count = timbers(pile, [n for n in geo.names("VIS_%s_" % sid) if wood(n)], sid)
        if sid in BEAMS:
            beams(pile, sid)
        print(sid, count, pile.write(), flush=True)
    for bridge in geo.layout()["bridges"]:
        if only and bridge["id"] not in only:
            continue
        pile = Pile("bridge_" + bridge["id"])
        boards = deck(pile, bridge)
        shadow(pile, bridge)
        stringers(pile, bridge)
        names = [n for n in geo.names("VIS_Bridge_%s_" % bridge["id"]) if wood(n)]
        count = timbers(pile, names, bridge["id"])
        print(bridge["id"], "boards", boards, count, pile.write(), flush=True)


if __name__ == "__main__":
    main(sys.argv[1:] or None)
