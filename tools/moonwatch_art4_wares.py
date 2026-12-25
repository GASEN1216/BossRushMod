"""望月川第四批美术：原来用方块叠出来的摆件重做（车、船、帐篷、管材、缸桶、月亮雕塑、望月石……）。

做法和 moonwatch_art4_kinds 一样：收 (宽, 高, 深) 米和种子，返回以底面中心为原点、颜色已上好的 Shape。
外形收在原来的盒子里，碰撞、掩体高度和可走范围都不变。圆的东西就做圆，板的东西就做板，棱边按夹角自动留硬边。
"""
import functools
import math

import numba as nb
import numpy as np

import moonwatch_art4_shapes as S
from moonwatch_art4_nature import linear

TAU = 2 * math.pi
MUD, RUSTY = linear("5b4c3a"), linear("6b4027")
DETAIL = 1.0                                                       # 当前造型的精细度，见 lean


def rounds(n):
    """圆周分几段。"""
    return n if DETAIL >= 1 else max(min(n, 3 if n <= 5 else 5 if n <= 8 else 7), int(round(n * DETAIL)))


def _at(f, k):
    def g(*a, **kw):
        global DETAIL
        old, DETAIL = DETAIL, k
        try:
            return f(*a, **kw)
        finally:
            DETAIL = old
    g.__name__, g.__doc__ = f.__name__, f.__doc__
    return g


def full(f):
    """缓存的公用零件一律按全精度做，不跟着第一个用它的件走。"""
    return functools.lru_cache(None)(_at(f, 1.0))


def lean(f, k=.999):
    """小件减面：圆周段数乘 k；一厘米以下的倒角在画面里不到一个像素，直接做直角。"""
    return _at(f, k)


def pick(rng, colors, weight=None):
    return colors[rng.choice(len(colors), p=weight)]


def tone(color, rng=None, vary=0.0):
    c = linear(color) if isinstance(color, str) else np.asarray(color, "f8")
    return c * (1 + (rng.uniform(-vary, vary) if vary else 0))


# ---------------------------------------------------------------- 折痕：相邻面夹角小就抹顺，大就留硬边
@nb.njit(cache=True)
def _corners(tri, n, face, unit, limit):
    m = tri.shape[0]
    head = np.full(n, -1, np.int64)
    link = np.full(3 * m, -1, np.int64)
    for i in range(3 * m):
        v = tri[i // 3, i % 3]
        link[i], head[v] = head[v], i
    out = np.zeros((m, 3, 3))
    for t in range(m):
        for k in range(3):
            i = head[tri[t, k]]
            while i >= 0:
                o = i // 3
                if unit[t, 0] * unit[o, 0] + unit[t, 1] * unit[o, 1] + unit[t, 2] * unit[o, 2] > limit:
                    for c in range(3):
                        out[t, k, c] += face[o, c]
                i = link[i]
    return out


def crease(pos, tri, color, cls, angle=40, light=True):
    """pos 逐顶点，color 逐顶点或逐面（线性），cls 单个或逐面。绕序朝外。light：朝上的面略亮、朝下略暗。"""
    pos, tri = np.asarray(pos, "f8"), np.asarray(tri, "i8").reshape(-1, 3)
    face = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]])
    size = np.linalg.norm(face, axis=1)
    keep = size > 1e-10
    color = np.asarray(color, "f8")
    per_face = color.ndim == 2 and len(color) == len(tri) and len(color) != len(pos)
    if per_face:
        color = color[keep]
    if np.ndim(cls):
        cls = np.asarray(cls)[keep]
    tri, face, size = tri[keep], face[keep], size[keep]
    unit = face / size[:, None]
    nor = S.unit(_corners(tri, len(pos), face, unit, math.cos(math.radians(angle))))
    t = np.broadcast_to(color[:, None] if per_face else color[tri] if color.ndim == 2 else color, (len(tri), 3, 3)).copy()
    if light:
        t *= (.93 + .09 * nor[..., 1:2])
    k = np.broadcast_to(np.asarray(cls)[:, None] if np.ndim(cls) else cls, (len(tri), 3))
    key = np.concatenate([tri.reshape(-1, 1), np.rint(nor.reshape(-1, 3) * 60), np.rint(t.reshape(-1, 3) * 2047), k.reshape(-1, 1)], 1).astype("i8")
    _, first, index = np.unique(key, axis=0, return_index=True, return_inverse=True)
    return S.Shape(pos[tri.reshape(-1)[first]], nor.reshape(-1, 3)[first], np.clip(t.reshape(-1, 3)[first], 0, 1), index.reshape(-1, 3).astype("i4"), k.reshape(-1)[first].astype("u1"))


def skin(p, around=False, flip=False):
    """(行, 列, 3) 的网 → 顶点与三角。around：每行首尾相接。"""
    r, c = p.shape[:2]
    i = np.arange(r * c).reshape(r, c)
    if around:
        i = np.concatenate([i, i[:, :1]], 1)
    a, b, d, e = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
    tri = np.concatenate([np.stack([a, b, d], 1), np.stack([a, d, e], 1)])
    return p.reshape(-1, 3), tri[:, ::-1] if flip else tri


def merge(parts):
    """[(pos, tri)...] → 一份顶点一份三角，外加每个三角属于第几份。"""
    base, pos, tri, own = 0, [], [], []
    for k, (p, t) in enumerate(parts):
        pos.append(p)
        tri.append(np.asarray(t).reshape(-1, 3) + base)
        own.append(np.full(len(tri[-1]), k))
        base += len(p)
    return np.concatenate(pos), np.concatenate(tri), np.concatenate(own)


def lathe(rows, sides, color, cls, phase=0.0, angle=48, axis="y", shade=None):
    """车件：rows = [(半径, 高)...] 自下而上，外表面朝外；半径 0 = 收尖。shade 逐行明暗。"""
    few = rounds(sides)
    if few < sides:
        angle = max(angle, 360 / few + 2) if 360 / sides < angle else angle            # 少了几段也照旧抹顺，不变成棱柱
    sides = few
    a = np.arange(sides) / sides * TAU + phase
    pos, tri, rowsof, base = [], [], [], 0
    index = []
    for k, (r, y) in enumerate(rows):
        if r < 1e-6:
            pos.append([[0, y, 0]])
            index.append(np.full(sides, base))
            base += 1
            rowsof.append([k])
        else:
            pos.append(np.stack([np.cos(a) * r, np.full(sides, y), np.sin(a) * r], -1))
            index.append(base + np.arange(sides))
            base += sides
            rowsof.append(np.full(sides, k))
    for k in range(len(rows) - 1):
        i, j = index[k], index[k + 1]
        n, m = np.roll(i, -1), np.roll(j, -1)
        tri += [np.stack([i, j, n], 1), np.stack([n, j, m], 1)]
    pos, tri = np.concatenate(pos), np.concatenate(tri)
    tri = tri[(tri[:, 0] != tri[:, 1]) & (tri[:, 1] != tri[:, 2]) & (tri[:, 0] != tri[:, 2])]
    c = np.asarray(color, "f8")
    c = np.broadcast_to(c, (len(rows), 3)) if c.ndim == 1 else c
    if shade is not None:
        c = c * np.asarray(shade, "f8")[:, None]
    q = crease(pos, tri, c[np.concatenate(rowsof).astype(int)], cls, angle)
    if axis == "x":
        q = q._replace(pos=q.pos[:, [1, 0, 2]] * [1, -1, 1], normal=q.normal[:, [1, 0, 2]] * [1, -1, 1])
    elif axis == "z":
        q = q._replace(pos=q.pos[:, [0, 2, 1]] * [1, -1, 1], normal=q.normal[:, [0, 2, 1]] * [1, -1, 1])
    return q


def box(x, y, z, color, cls, at=(0, 0, 0), b=.02, yaw=0.0, pitch=0.0, roll=0.0, floor=True):
    """倒角方块，中心在 at。floor：朝下的面不要。"""
    if DETAIL < 1 and min(b, min(x, y, z) * .225) < .0125:
        return chip(x, y, z, color, cls, at, yaw, pitch, roll, floor)
    h = np.array([x, y, z]) / 2
    b = min(b, h.min() * .45)
    pos, tri = [], []
    signs = [(i, j, k) for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)]
    at_ = {}
    for s in signs:
        for ax in range(3):
            p = np.array(s) * (h - b)
            p[ax] = s[ax] * h[ax]
            at_[s, ax] = len(pos)
            pos.append(p)
    def quad(a, b_, c, d, out):
        n = np.cross(pos[b_] - pos[a], pos[c] - pos[a])
        tri.extend([(a, b_, c), (a, c, d)] if n @ out > 0 else [(a, c, b_), (a, d, c)])
    for ax in range(3):
        u, v = [k for k in range(3) if k != ax]
        for s in (-1, 1):
            if ax == 1 and s < 0 and floor:
                continue
            q = []
            for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                k = [0, 0, 0]
                k[ax], k[u], k[v] = s, su, sv
                q.append(at_[tuple(k), ax])
            o = np.zeros(3)
            o[ax] = s
            quad(*q, o)
    for ax in range(3):
        u, v = [k for k in range(3) if k != ax]
        for su in (-1, 1):
            for sv in (-1, 1):
                lo, hi = [0, 0, 0], [0, 0, 0]
                lo[ax], hi[ax] = -1, 1
                lo[u] = hi[u] = su
                lo[v] = hi[v] = sv
                o = np.zeros(3)
                o[u], o[v] = su, sv
                quad(at_[tuple(lo), u], at_[tuple(hi), u], at_[tuple(hi), v], at_[tuple(lo), v], o)
    for s in signs:
        i = [at_[s, k] for k in range(3)]
        n = np.cross(pos[i[1]] - pos[i[0]], pos[i[2]] - pos[i[0]])
        tri.append(i if n @ np.array(s) > 0 else i[::-1])
    q = crease(np.array(pos), np.array(tri), tone(color), cls, 50)
    return S.place(q, at, 1.0, yaw, pitch, roll) if yaw or pitch or roll or any(at) else q


def rod(a, b, r, color, cls=S.METAL, sides=6, cap=True, taper=1.0):
    """两点之间的一根杆。"""
    sides = rounds(sides)
    a, b = np.asarray(a, "f8"), np.asarray(b, "f8")
    d = b - a
    l = np.linalg.norm(d)
    d /= l
    u = np.cross(d, [0, 1, 0]) if abs(d[1]) < .9 else np.cross(d, [1, 0, 0])
    u /= np.linalg.norm(u)
    v = np.cross(u, d)
    t = np.arange(sides) / sides * TAU
    ring = np.cos(t)[:, None] * u + np.sin(t)[:, None] * v
    rows = [a + ring * r, b + ring * r * taper]
    pos, tri = skin(np.stack(rows), True)
    n = np.cross(pos[tri[0, 1]] - pos[tri[0, 0]], pos[tri[0, 2]] - pos[tri[0, 0]])
    if n @ (pos[tri[0]].mean(0) - (a + b) / 2) < 0:
        tri = tri[:, ::-1]
    parts = [(pos, tri)]
    if cap and (r > .010 or DETAIL >= 1):
        f = np.array([(0, i, i + 1) for i in range(1, sides - 1)])
        for q, s in ((rows[0], -1), (rows[1], 1)):
            parts.append((q, f if np.cross(q[1] - q[0], q[2] - q[0]) @ d * s > 0 else f[:, ::-1]))
    p, f, _ = merge(parts)
    return crease(p, f, tone(color), cls, 175 if sides > 4 or r < .02 else 62)


def tube(points, r, color, cls=S.METAL, sides=4, closed=False):
    """沿一串点走的弯条：一整根，拐角处两段共用一圈。"""
    sides = rounds(sides)
    p = np.array([np.asarray(v, "f8") for v in points])
    p = p[np.concatenate([[True], np.linalg.norm(np.diff(p, axis=0), axis=1) > 1e-6])]
    d = S.unit((np.roll(p, -1, 0) - p) if closed else np.diff(p, axis=0))
    before, after = (np.roll(d, 1, 0), d) if closed else (np.concatenate([d[:1], d]), np.concatenate([d, d[-1:]]))
    mid = S.unit(before + after + 1e-9)
    u = S.unit((np.cross(before[0], [0, 1, 0]) if abs(before[0][1]) < .9 else np.cross(before[0], [1, 0, 0]))[None])[0]
    t, rings = np.arange(sides) / sides * TAU, []
    for i in range(len(p)):                                         # 截面跟着走向转，拐角按角平分面切
        w = before[i]
        if i:
            u = u - (u @ w) / max(1 + last @ w, 1e-3) * (last + w)
            u = u - (u @ w) * w
            u /= np.linalg.norm(u)
        last, v = w, np.cross(u, w)
        ring = (np.cos(t)[:, None] * u + np.sin(t)[:, None] * v) * r
        ring -= ((ring @ mid[i]) / max(w @ mid[i], .5))[:, None] * w
        rings.append(p[i] + ring)
    if closed:
        rings.append(rings[0])
    q, f = skin(np.stack(rings), True)
    n = np.cross(q[f[0, 1]] - q[f[0, 0]], q[f[0, 2]] - q[f[0, 0]])
    if n @ (q[f[0]].mean(0) - (p[0] + p[1]) / 2) < 0:
        f = f[:, ::-1]
    parts = [(q, f)]
    if not closed and (r > .010 or DETAIL >= 1):
        g = np.array([(0, i, i + 1) for i in range(1, sides - 1)])
        for e, w in ((rings[0], -d[0]), (rings[-1], d[-1])):
            parts.append((e, g if np.cross(e[1] - e[0], e[2] - e[0]) @ w > 0 else g[:, ::-1]))
    q, f, _ = merge(parts)
    return crease(q, f, tone(color), cls, 175)


def pipe(a, b, r, color, cls=S.METAL, sides=10, wall=.14, hollow="1b1713"):
    """两头开口的管子：端面一圈管壁、里面发黑。a、b 是两端中心。"""
    a, b = np.asarray(a, "f8"), np.asarray(b, "f8")
    d = (b - a) / np.linalg.norm(b - a)
    q = [rod(a, b, r, color, cls, sides, False)]
    u = np.cross(d, [0, 1, 0]) if abs(d[1]) < .9 else np.cross(d, [1, 0, 0])
    u /= np.linalg.norm(u)
    v = np.cross(u, d)
    t = np.arange(sides) / sides * TAU
    ring = np.cos(t)[:, None] * u + np.sin(t)[:, None] * v
    for c, s in ((a, -1), (b, 1)):
        out, inn = c + ring * r, c + ring * r * (1 - wall)
        p, f = skin(np.stack([out, inn]), True)
        dark = np.concatenate([inn, [c - d * s * .0 - d * s * r * .02]])
        g = np.array([(i, (i + 1) % sides, sides) for i in range(sides)])
        for pp, ff, col in ((p, f, tone(color) * 1.18), (dark, g, tone(hollow))):
            if np.cross(pp[ff[0, 1]] - pp[ff[0, 0]], pp[ff[0, 2]] - pp[ff[0, 0]]) @ d * s < 0:
                ff = ff[:, ::-1]
            q.append(crease(pp, ff, col, cls))
    return S.join(q)


def plate(points, color, cls, lift=0.0, up=None):
    """平面多边形（凸），按给的顺序；up 指明朝哪面。"""
    p = np.asarray(points, "f8")
    f = np.array([(0, i, i + 1) for i in range(1, len(p) - 1)])
    n = S.unit(np.cross(p - p.mean(0), np.roll(p, -1, 0) - p.mean(0)).sum(0)[None])[0]        # 整圈一起算：头三个点共线也认得准朝向
    if up is not None and n @ np.asarray(up, "f8") < 0:
        f, n = f[:, ::-1], -n
    return crease(p + n * lift, f, tone(color), cls, light=False)


def tinted(p, f):
    """按位置改明暗或混色：f(pos) 返回 (n,) 或 (n,3) 的倍率。"""
    k = np.asarray(f(p.pos), "f8")
    return p._replace(tint=np.clip(p.tint * (k[:, None] if k.ndim == 1 else k), 0, 1))


def grime(p, height, amount=.6, mud=MUD):
    """越往下越脏。"""
    k = (np.clip(1 - p.pos[:, 1] / height, 0, 1) ** 1.3 * amount)[:, None]
    return p._replace(tint=np.clip(p.tint * (1 - k) + mud * k * (.6 + .5 * np.clip(p.normal[:, 1:2], 0, 1)), 0, 1))


def tidy(p, size, slack=1.02):
    """收进原来的盒子。"""
    x, y, z = np.asarray(size, "f8") * slack
    pos = p.pos.copy()
    pos[:, 0], pos[:, 1], pos[:, 2] = np.clip(pos[:, 0], -x / 2, x / 2), np.clip(pos[:, 1], 0, y), np.clip(pos[:, 2], -z / 2, z / 2)
    return p._replace(pos=pos)


@full
def tyre_wheel(r, wide, sides=12):
    """带轮毂的车轮，轴沿 z，圆心在原点；轮毂只在 +z 那面，里侧看不见。"""
    w = wide / 2
    rubber = lathe([(r * .94, -w), (r, -w * .55), (r, w * .55), (r * .94, w), (r * .60, w * .92)], sides, tone("292a2b"), S.RUBBER, axis="z", shade=(.8, 1.1, 1.1, .95, .7))
    disc = lathe([(r * .62, 0), (r * .50, .012), (r * .44, -.018), (r * .17, .012), (0, .024)], sides, tone("8b8c86"), S.METAL, axis="z", shade=(.55, 1.05, .66, 1.1, 1.2))
    return S.join([rubber, S.place(disc, (0, 0, w * .90))])


@functools.lru_cache(None)
def _brick(floor):
    pos, tri = [], []
    for ax in range(3):
        u, v = [k for k in range(3) if k != ax]
        for s in (-1, 1):
            if ax == 1 and s < 0 and floor:
                continue
            i = len(pos)
            for su, sv in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                p = [0, 0, 0]
                p[ax], p[u], p[v] = s * .5, su * .5, sv * .5
                pos.append(p)
            n = np.cross(np.subtract(pos[i + 1], pos[i]), np.subtract(pos[i + 2], pos[i]))[ax] * s
            tri += [(i, i + 1, i + 2), (i, i + 2, i + 3)] if n > 0 else [(i, i + 2, i + 1), (i, i + 3, i + 2)]
    return np.array(pos), np.array(tri)


@functools.lru_cache(None)
def _leaf(ax, both):
    """薄片：只有两个大面，边薄得不到一个像素。"""
    pos, tri = _brick(False)
    k = [ax * 2, ax * 2 + 1] if both else [ax * 2 + 1]
    return np.concatenate([pos[i * 4:i * 4 + 4] for i in k]), np.concatenate([tri[i * 2:i * 2 + 2] - i * 4 + n * 4 for n, i in enumerate(k)])


def chip(x, y, z, color, cls, at=(0, 0, 0), yaw=0.0, pitch=0.0, roll=0.0, floor=True):
    """小方块，不倒角。"""
    thin = int(np.argmin((x, y, z)))
    pos, tri = _leaf(thin, not (floor and thin == 1)) if min(x, y, z) <= .0101 else _brick(floor)
    q = crease(pos * [x, y, z], tri, tone(color), cls, 20)
    return S.place(q, at, 1.0, yaw, pitch, roll)


# ---------------------------------------------------------------- 小轿车
CAR = ("93493c", "b3935a", "62797d", "bdb6a2", "55624f", "78838a", "84603f", "495a68")


def sedan(size, seed, wreck=False):
    """八十年代的方脸轿车：车身一整张壳，轮拱真的凹进去，玻璃房收腰，车顶带弧。"""
    rng = np.random.default_rng(seed)
    sx, sy, sz = size[0] / 4.5, size[1] / 1.5, size[2] / 1.9
    paint = tone(pick(rng, ("7d4c33", "8a6a4a", "6c6f68")) if wreck else pick(rng, CAR, (.2, .13, .15, .16, .1, .12, .06, .08)), rng, .06)
    roof = tone("cfc7ae", rng, .04) if not wreck and rng.random() < .3 else paint * 1.04
    r, front, rear = .33, 1.36, -1.30
    arch = r + .055
    xs = [-2.24, -2.20, -2.05]
    for c in (rear, front):
        xs += [c + arch * math.cos(a) for a in np.linspace(math.pi, 0, 7)]
        if c == rear:
            xs += [-.45, .10, .62]
    xs += [2.02, 2.19, 2.24]
    xs = np.array(xs)
    lerp = lambda pts: np.interp(xs, [a for a, _ in pts], [b for _, b in pts])
    w = lerp([(-2.24, .80), (-2.20, .84), (-1.9, .905), (-.4, .925), (1.5, .905), (2.05, .865), (2.19, .83), (2.24, .79)])
    sh = lerp([(-2.24, .74), (-2.20, .80), (-1.9, .865), (-1.0, .885), (.8, .875), (1.5, .825), (2.05, .745), (2.19, .70), (2.24, .64)])
    top = sh + lerp([(-2.24, .01), (-2.0, .035), (0, .03), (1.4, .045), (2.1, .03), (2.24, .01)])
    low = lerp([(-2.24, .40), (-2.1, .32), (-1.8, .27), (1.8, .27), (2.1, .30), (2.24, .38)])
    for c in (rear, front):
        d = arch ** 2 - (xs - c) ** 2
        low = np.where(d > -1e-6, np.maximum(low, r + np.sqrt(np.maximum(d, 0))), low)
    mid = np.maximum(low + .02, .58)
    side = np.stack([np.stack([xs, low, w - .035], 1), np.stack([xs, low + .035, w], 1), np.stack([xs, mid, w + .012], 1), np.stack([xs, np.maximum(sh - .06, mid + .02), w - .008], 1), np.stack([xs, sh, w - .06], 1),
                     np.stack([xs, top - .006, w * .52], 1), np.stack([xs, top, w * 0], 1)], 1)
    other = side[:, ::-1][:, 1:] * [1, 1, -1]
    shell = np.concatenate([side, other], 1)                       # 右下 → 车顶 → 左下
    pos, tri = skin(shell)
    # 车头、车尾封口
    m = shell.shape[1]
    lid = np.array([(0, i, i + 1) for i in range(1, m - 1)])
    caps = [(shell[0], lid), (shell[-1], lid[:, ::-1])]
    pos, tri, _ = merge([(pos, tri)] + caps)
    n = np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]])
    if (n * (pos[tri].mean(1) - [0, .6, 0])).sum() < 0:
        tri = tri[:, ::-1]
    shade = 1 - .30 * np.clip((.62 - pos[:, 1]) / .35, 0, 1)
    edge = np.zeros(len(pos))
    for c in (rear, front):                                         # 轮拱边沿爬锈
        edge = np.maximum(edge, np.clip(1 - np.abs(np.hypot(pos[:, 0] - c, pos[:, 1] - r) - arch) / .05, 0, 1) * (np.abs(pos[:, 2]) > .7))
    k = edge * (.9 if wreck else rng.uniform(.1, .6))
    c = paint * shade[:, None] * (1 - k[:, None]) + RUSTY * k[:, None]
    parts = [crease(pos, tri, c, S.RUST if wreck and rng.random() < .5 else S.PAINT, 34)]
    parts.append(chip(3.9, .34, 1.40, "17181a", S.RUBBER, (0, .42, 0), floor=False))
    # 玻璃房
    b0, b1, t0, t1, bw, tw, by, ty = -1.30, .74, -.86, .10, .835, .665, .875, 1.40
    g = np.array([(b0, by, -bw), (b1, by, -bw), (b1, by, bw), (b0, by, bw), (t0, ty, -tw), (t1, ty, -tw), (t1, ty, tw), (t0, ty, tw)], "f8")
    f = np.array([(0, 4, 5), (0, 5, 1), (1, 5, 6), (1, 6, 2), (2, 6, 7), (2, 7, 3), (3, 7, 4), (3, 4, 0)])
    q = crease(g, f, tone("14120f" if wreck else "24353c"), S.RUBBER if wreck else S.GLASS, 20)
    parts.append(tinted(q, lambda p: .75 + .9 * np.clip((p[:, 1] - by) / (ty - by), 0, 1)))
    # 立柱：A 柱、B 柱、C 柱，压在玻璃外面
    def post(a, b, wide, side_, out):
        a, b, s, o = (np.asarray(v, "f8") for v in (a, b, side_, out))
        return plate([a - s * wide / 2 + o, a + s * wide / 2 + o, b + s * wide / 2 + o, b - s * wide / 2 + o], paint * .92, S.PAINT, up=out)
    for s in (-1, 1):
        o = (0, .004, s * .010)
        parts += [post((b1 - .03, by, s * bw), (t1 - .02, ty, s * tw), .075, (1, 0, 0), o), post((b0 + .05, by, s * bw), (t0 + .06, ty, s * tw), .15, (1, 0, 0), o), post((-.28, by, s * bw), (-.30, ty, s * tw), .07, (1, 0, 0), o),
                  post((b1, by, s * (bw - .02)), (t1, ty, s * (tw - .02)), .06, (0, 0, 1), (.012, .006, 0)), post((b0, by, s * (bw - .03)), (t0, ty, s * (tw - .03)), .09, (0, 0, 1), (-.012, .006, 0))]
    # 车顶：带弧、四周卷边
    u, v = np.meshgrid(np.linspace(-1, 1, 7), np.linspace(-1, 1, 6))
    px, pz = (t0 + t1) / 2 + u * ((t1 - t0) / 2 + .055), v * (tw + .035)
    py = ty + .015 + .062 * (1 - np.abs(u) ** 2.6) + .040 * (1 - np.abs(v) ** 2.4)
    grid = np.stack([px, py, pz], -1)
    rim = np.concatenate([grid[0, :-1], grid[:-1, -1], grid[-1, :0:-1], grid[:0:-1, 0]])
    hem = rim * [1, 0, 1] + [0, ty - .018, 0]
    hem[:, [0, 2]] = ((hem - [(t0 + t1) / 2, 0, 0]) * .975 + [(t0 + t1) / 2, 0, 0])[:, [0, 2]]
    a, ta = skin(grid, flip=True)
    b, tb = skin(np.stack([rim, hem]), True)
    if np.cross(b[tb[0, 1]] - b[tb[0, 0]], b[tb[0, 2]] - b[tb[0, 0]]) @ (b[tb[0]].mean(0) - [(t0 + t1) / 2, ty, 0]) < 0:
        tb = tb[:, ::-1]
    p, f, _ = merge([(a, ta), (b, tb)])
    n = np.cross(p[f[0, 1]] - p[f[0, 0]], p[f[0, 2]] - p[f[0, 0]])
    if n[1] < 0:
        f[:len(ta)] = f[:len(ta), ::-1]
    parts.append(crease(p, f, roof, S.PAINT, 44))
    # 缝：车门、前后盖
    dark = paint * .22
    def seam(x, y0, y1):
        for s in (-1, 1):
            ys = np.array([y0, .58, y1])
            zs = np.interp(x, xs, w)
            pts = [(x - .006, ys[0], s * (zs + .004)), (x + .006, ys[0], s * (zs + .004)), (x + .006, ys[1], s * (zs + .0155)), (x - .006, ys[1], s * (zs + .0155))]
            parts.append(plate(pts, dark, S.RUBBER, up=(0, 0, s)))
            pts = [(x - .006, ys[1], s * (zs + .0155)), (x + .006, ys[1], s * (zs + .0155)), (x + .006, ys[2], s * (zs - .003)), (x - .006, ys[2], s * (zs - .003))]
            parts.append(plate(pts, dark, S.RUBBER, up=(0, 0, s)))
    for x in (.70, -.28, -.86):
        seam(x, .32, .82)
    for x in (.80, -1.36):                                          # 前后盖的缝顺着弧面走
        ty_, sy_, wy = np.interp(x, xs, top) + .004, np.interp(x, xs, sh) + .004, np.interp(x, xs, w)
        for s in (-1, 1):
            for (y0, z0), (y1, z1) in (((ty_, 0), (ty_ - .006, s * wy * .52)), ((ty_ - .006, s * wy * .52), (sy_, s * (wy - .06)))):
                parts.append(plate([(x - .007, y0, z0), (x + .007, y0, z0), (x + .007, y1, z1), (x - .007, y1, z1)], dark, S.RUBBER, up=(0, 1, 0)))
    chrome = "9a9a92" if not wreck else "6d5a49"
    for s in (-1, 1):                                               # 腰线、把手、后视镜
        parts += [chip(1.74, .022, .012, chrome, S.METAL, (.03, .565, s * .945)), chip(.15, .026, .022, chrome, S.METAL, (.16, .735, s * .935)), chip(.15, .026, .022, chrome, S.METAL, (-.70, .735, s * .935))]
        if not wreck or s > 0:
            parts.append(box(.10, .10, .13, paint * .9, S.PAINT, (.66, .94, s * .885), .02))
    # 保险杠、进气格栅、灯、车牌
    for s in (-1, 1):
        parts.append(box(.13, .115, 1.70, "33363a" if rng.random() < .6 else chrome, S.METAL, (s * 2.185, .44, 0), .03))
        parts.append(chip(.012, .10, .42, "3f5f86" if s > 0 else "c4b98e", S.PAINT, (s * 2.253, .445, 0)))
    parts.append(chip(.02, .13, .92, "17181a", S.RUBBER, (2.238, .635, 0)))
    parts += [chip(.012, .012, .92, chrome, S.METAL, (2.252, .600 + .034 * i, 0)) for i in range(3)]
    for s in (-1, 1):
        if not (wreck and s < 0):
            parts.append(S.place(lathe([(.082, 0), (.082, .02), (.066, .03), (0, .018)], 12, np.array([tone(chrome), tone(chrome), tone("dcd6c2"), tone("efe9d6")]), S.GLASS if not wreck else S.METAL, axis="x"), (2.215, .638, s * .575)))
        parts.append(chip(.03, .075, .10, "b8702c", S.PAINT, (2.215, .625, s * .725)))
        parts.append(box(.05, .125, .30, "7d2620", S.PAINT, (-2.225, .655, s * .62), .012))
        parts.append(chip(.02, .05, .09, "c9b9a0", S.PAINT, (-2.247, .625, s * .62)))
    for z in (-.30, .12):                                           # 雨刮
        parts.append(rod((.735, .895, z), (.42, 1.13, z + .30), .008, "17181a", S.RUBBER, 4, False))
    wheel = tyre_wheel(r, .20)
    for i, (x, s) in enumerate(((front, -1), (front, 1), (rear, -1), (rear, 1))):
        if wreck and i in (1, 2):
            parts.append(box(.42, .16, .30, "8a5a46", S.BRICK, (x, .10, s * .74), .01))
            continue
        parts.append(S.place(S.place(wheel, roll=rng.uniform(0, TAU)), (x, r - (.05 if wreck else .0), s * .80), 1.0, 0 if s > 0 else math.pi))
    if not wreck and rng.random() < .16:                            # 车顶架捆着行李
        parts += [chip(.9, .025, .03, "3a3c3e", S.METAL, (-.38, 1.50, z)) for z in (-.44, .44)] + [chip(.03, .03, 1.0, "3a3c3e", S.METAL, (-.38 + .32 * i, 1.525, 0)) for i in (-1, 0, 1)]
    if not wreck and rng.random() < .14:                            # 顶灯
        parts.append(box(.15, .10, .34, "c9a24e", S.PAINT, (-.36, 1.525, 0), .02))
    p = S.join(parts)
    p = p._replace(pos=p.pos * [sx, sy, sz])
    if wreck:
        k = np.clip(np.sin(p.pos[:, 0] * 3.1 + seed) * np.cos(p.pos[:, 2] * 4.3 + p.pos[:, 1] * 3) * .5 + .35, 0, .8)[:, None] * (p.cls == S.PAINT)[:, None]
        p = p._replace(tint=p.tint * (1 - k) + RUSTY * .9 * k)
    return tidy(grime(p, .62 * sy, .75 if wreck else rng.uniform(.25, .6)), size, 1.03)


def wrecked(size, seed):
    return sedan(size, seed, True)


# ---------------------------------------------------------------- 观光电瓶车
CART = ("9c5344", "446b6b", "a98a4a", "647653", "596b7d")


def cart(size, seed):
    """景区观光车：弧顶凉棚带垂边，两排软座，圆鼻子车头，挡泥板和踏板。"""
    rng = np.random.default_rng(seed)
    k = np.asarray(size, "f8") / [3.5, 2.0, 1.4]
    paint = tone(pick(rng, CART), rng, .05)
    cream, trim = tone("cfc6ac", rng, .05), tone("33413f")
    parts = []
    # 车身：一圈裙板，四角圆
    def ring(a, b, r, y, n=5):
        c = []
        for sx, sz, base in ((1, 1, 0), (-1, 1, 1), (-1, -1, 2), (1, -1, 3)):
            for t in np.linspace(0, math.pi / 2, n):
                q = base * math.pi / 2 + t
                c.append((sx * (a - r) + math.cos(q) * r, y, sz * (b - r) + math.sin(q) * r))
        return np.array(c)
    rows = [(1.60, .60, .30, .30, .45), (1.66, .655, .32, .34, .8), (1.68, .67, .32, .47, 1.0), (1.66, .655, .31, .505, 1.06)]
    p, t = skin(np.stack([ring(a, b, r, y) for a, b, r, y, _ in rows]), True, True)
    sh = np.repeat([s for *_, s in rows], 20)
    parts.append(crease(p, t, paint * sh[:, None], S.PAINT, 42))
    q = ring(1.66, .655, .31, .505)
    q = np.concatenate([q, [[0, .505, 0]]])
    parts.append(crease(q, np.array([(20, (i + 1) % 20, i) for i in range(20)]), tone("5a5a55"), S.RUBBER, 30))
    parts.append(chip(2.5, .035, .012, cream, S.PAINT, (0, .425, .672)))
    parts.append(chip(2.5, .035, .012, cream, S.PAINT, (0, .425, -.672)))
    # 车头：一整张往前鼓的壳
    a = np.linspace(-1, 1, 9)
    nose = []
    for x, h, w, lean in ((1.12, .96, .58, 0), (1.24, 1.00, .60, 0), (1.42, .93, .61, 0), (1.58, .78, .60, 0), (1.70, .60, .57, 0), (1.725, .48, .55, 0)):
        nose.append([(x - .05 * abs(u) ** 3, .47 + (h - .47) * (1 - abs(u) ** 5) + .0, u * w) for u in a])
    p, t = skin(np.array(nose))
    n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    if n[:, 1].sum() < 0:
        t = t[:, ::-1]
    parts.append(crease(p, t, paint * 1.02, S.PAINT, 50))
    parts.append(plate([(1.125, .5, -.57), (1.125, .5, .57), (1.125, .955, .52), (1.125, .955, -.52)], "2a3130", S.RUBBER, up=(-1, 0, 0)))
    for s in (-1, 1):
        parts.append(S.place(lathe([(.075, 0), (.08, .025), (.062, .035), (0, .02)], 10, np.array([tone("8e8f88")] * 2 + [tone("e6dfc8")] * 2), S.GLASS, axis="x"), (1.60, .70, s * .40)))
    parts.append(box(.07, .08, 1.16, "3b3f40", S.METAL, (1.725, .40, 0), .02))
    parts.append(rod((1.13, .96, 0), (1.00, 1.02, 0), .018, "2b2d2e", S.METAL, 5))
    # 方向盘
    a = np.arange(10) / 10 * TAU
    hub = np.array([.98, 1.03, .24])
    tilt = np.stack([np.cos(a) * .165 * .55, np.cos(a) * .165 * .83, np.sin(a) * .165], -1)
    parts.append(rod((1.13, .92, .24), hub, .016, "2b2d2e", S.METAL, 5))
    for i in range(10):
        parts.append(rod(hub + tilt[i], hub + tilt[(i + 1) % 10], .013, "222425", S.RUBBER, 4, False))
    # 座椅
    seat, back = tone(pick(rng, ("9a6d42", "7c5a3d", "a58554")), rng, .06), tone("b08d5c")
    for x in (.42, -.66):
        parts.append(chip(.40, .22, 1.08, "4a4d4b", S.METAL, (x, .61, 0)))
        parts.append(box(.52, .13, 1.16, seat, S.FABRIC, (x + .02, .775, 0), .045))
        parts.append(box(.11, .46, 1.16, seat * .94, S.FABRIC, (x - .27, 1.02, 0), .045, 0, 0, .13))
        for s in (-1, 1):
            parts.append(rod((x - .33, .80, s * .52), (x - .36, 1.33, s * .52), .016, "8e8f88", S.METAL, 5))
        parts.append(rod((x - .36, 1.33, -.53), (x - .36, 1.33, .53), .018, "8e8f88", S.METAL, 6))
    # 棚柱
    for x, l in ((1.08, .12), (.10, 0), (-1.52, -.03)):
        for s in (-1, 1):
            parts.append(rod((x, .50, s * .60), (x - l, 1.84, s * .585), .021, "3a4644", S.METAL, 6, False))
    parts.append(rod((1.06, 1.05, -.60), (1.06, 1.05, .60), .014, "3a4644", S.METAL, 5, False))
    # 棚顶：横竖都带弧
    u, v = np.meshgrid(np.linspace(-1, 1, 9), np.linspace(-1, 1, 7))
    top = np.stack([u * 1.75, 1.845 + .15 * (1 - np.abs(v) ** 2.2) - .035 * np.abs(u) ** 3, v * .70], -1)
    p, t = skin(top)
    n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    t = t if n[:, 1].sum() > 0 else t[:, ::-1]
    band = np.abs(p[t][:, :, 2].mean(1)) > .46
    parts.append(crease(p, t, np.where(band[:, None], paint * .95, cream), S.FABRIC, 50))
    under = top.copy()
    under[..., 1] -= .02
    p, t = skin(under)
    n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    parts.append(crease(p, t if n[:, 1].sum() < 0 else t[:, ::-1], cream * .45, S.FABRIC, 50))
    # 垂边：一片片月牙
    def valance(p0, p1, out, m):
        for i in range(m):
            a0, a1 = p0 + (p1 - p0) * i / m, p0 + (p1 - p0) * (i + 1) / m
            c, d = (a0 + a1) / 2, a1 - a0
            pts = [a0, a0 + [0, -.055, 0], c - d * .26 + [0, -.10, 0], c + d * .26 + [0, -.10, 0], a1 + [0, -.055, 0], a1]
            col = paint if i % 2 else cream
            for s in (-1, 1):
                parts.append(plate(np.array(pts) + np.asarray(out) * (.004 * s), col * (1 if s > 0 else .5), S.FABRIC, up=np.asarray(out) * s))
    e = 1.70
    for s in (-1, 1):
        valance(np.array([-e, 1.835, s * .698]), np.array([e, 1.835, s * .698]), (0, 0, s), 11)
        valance(np.array([s * 1.747, 1.83, -.64]), np.array([s * 1.747, 1.83, .64]), (s, 0, 0), 4)
    # 棚顶的月亮标
    def disc(cx, cz, r, color, lift, n=20):
        a = np.arange(n) / n * TAU
        x, z = cx + np.cos(a) * r, cz + np.sin(a) * r
        y = 1.845 + .15 * (1 - np.abs(z / .70) ** 2.2) - .035 * np.abs(x / 1.75) ** 3 + lift
        c = np.array([[cx, 1.845 + .15 * (1 - np.abs(cz / .70) ** 2.2) + lift, cz]])
        q = np.concatenate([np.stack([x, y, z], -1), c])
        t = np.array([(n, (i + 1) % n, i) for i in range(n)])
        return crease(q, t, tone(color), S.PAINT, 40, False)
    parts += [disc(0, 0, .31, "2f4a55", .006), disc(0, 0, .245, "d0a13e", .010), disc(.085, .05, .205, "2f4a55", .014)]
    # 轮子、挡泥板
    wheel = tyre_wheel(.26, .16, 12)
    for x in (1.14, -1.10):
        for s in (-1, 1):
            parts.append(S.place(S.place(wheel, roll=rng.uniform(0, TAU)), (x, .26, s * .60), 1.0, 0 if s > 0 else math.pi))
            t = np.linspace(-.15, math.pi + .15, 8)
            arc = np.stack([np.stack([x + np.cos(t) * .315, .26 + np.sin(t) * .315, np.full(8, s * z)], -1) for z in (.50, .70)])
            p, f = skin(arc)
            n = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
            f = f if (n * (p[f].mean(1) - [x, .26, 0])).sum() > 0 else f[:, ::-1]
            parts.append(crease(p, f, paint * .8, S.PAINT, 50))
    for s in (-1, 1):
        parts.append(chip(1.5, .03, .14, "4a4d4b", S.METAL, (0, .30, s * .63)))
    p = S.join(parts)
    return tidy(grime(p._replace(pos=p.pos * k), .55, rng.uniform(.25, .55)), size, 1.03)


# ---------------------------------------------------------------- 月亮雕塑
def moon(size, seed):
    """三层圆台、一圈水纹铜环，一弯铜铸的月牙立在上面，凹处坐着一只望月的小鸭。"""
    rng = np.random.default_rng(seed)
    k = np.asarray(size, "f8") / [2, 4, 2]
    stone, gold = tone("8f8a7e", rng, .05), tone("c39a45", rng, .04)
    parts = [lathe([(.98, 0), (1.0, .05), (1.0, .26), (.955, .30), (.80, .30)], 28, stone, S.CONCRETE, shade=(.6, .8, 1.0, 1.1, .8)),
             lathe([(.80, .30), (.80, .52), (.76, .56), (.60, .56)], 28, stone * 1.06, S.CONCRETE, shade=(.62, 1.0, 1.12, .82)),
             lathe([(.60, .56), (.585, .60), (.42, .78), (.36, .98), (.355, 1.34), (.40, 1.40), (.40, 1.46), (.34, 1.50), (0, 1.52)], 20, tone("3d5a60"), S.PAINT, shade=(.6, .8, .95, 1.0, 1.05, 1.2, 1.2, 1.15, 1.1))]
    # 台沿一圈水纹
    a = np.arange(36) / 36 * TAU
    for r, y, h in ((.885, .30, .035), (.70, .56, .03)):
        w = .016 * np.sin(a * 6 + rng.uniform(0, 6))
        ring = np.stack([np.stack([np.cos(a) * (r + d + w), np.full(36, y + e), np.sin(a) * (r + d + w)], -1) for d, e in ((.035, .0), (.02, h), (-.02, h), (-.035, 0))])
        p, t = skin(ring, True, True)
        parts.append(crease(p, t, tone("6f8d86"), S.METAL, 60))
    # 铭牌
    parts.append(box(.42, .17, .03, "b08d45", S.METAL, (0, .43, -.80), .008))
    # 月牙：沿弧放一圈由粗到细的截面
    cy, big = 2.72, 1.0
    n = 30
    t = np.linspace(-1, 1, n)
    ang = math.radians(200) + t * math.radians(118)
    rows = []
    for q, u in zip(ang, t):
        thick = .40 * (1 - abs(u) ** 2.2) ** .85 + .012
        mid = big - thick / 2 - .0
        deep = .17 * (1 - abs(u) ** 2.4) ** .6 + .012
        b = np.arange(12) / 12 * TAU
        out, sidew = np.cos(b) * thick / 2, np.sin(b) * deep
        out = np.sign(out) * np.abs(out / (thick / 2)) ** .85 * thick / 2
        rr = mid + out
        rows.append(np.stack([np.cos(q) * rr, np.sin(q) * rr * 1.22 + cy, sidew], -1))
    p, f = skin(np.array(rows), True)
    n_ = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
    core = np.stack([np.cos(ang) * .8, np.sin(ang) * .8 * 1.22 + cy, ang * 0], -1)
    c = core[np.argmin(((p[f].mean(1)[:, None] - core[None]) ** 2).sum(-1), 1)]
    if (n_ * (p[f].mean(1) - c)).sum() < 0:
        f = f[:, ::-1]
    patina = np.clip((2.4 - p[:, 1]) / 1.6, 0, 1)[:, None] * .45
    parts.append(crease(p, f, gold * (1 - patina) + tone("587067") * patina, S.METAL, 70))
    # 月牙脚下的托座
    parts.append(lathe([(.30, 1.48), (.26, 1.56), (.13, 1.66), (.10, 1.80)], 14, tone("6b5a33"), S.METAL, shade=(.8, 1.0, 1.1, .9)))
    # 小鸭
    body = tone("7d8a72")
    at = np.array([-.30, 1.98, 0])
    duck = [S.place(lathe([(0, 0), (.12, .015), (.165, .09), (.15, .18), (.08, .25), (.055, .29)], 12, body, S.METAL), (0, 0, 0), (1.25, 1, 1)),
            S.place(lathe([(0, 0), (.07, .02), (.095, .09), (.07, .16), (0, .185)], 10, body * 1.08, S.METAL), (.05, .25, 0)),
            S.place(box(.09, .025, .07, "b0893f", S.METAL, (0, 0, 0), .01), (.165, .355, 0), 1.0, 0, 0, .35),
            S.place(box(.10, .05, .09, body, S.METAL, (0, 0, 0), .02), (-.21, .15, 0), 1.0, 0, 0, -.5)]
    parts.append(S.place(S.join(duck), at, 1.12))
    p = S.join(parts)
    p = p._replace(pos=p.pos * k)
    return tidy(grime(p, .5, .45), size, 1.02)


# ---------------------------------------------------------------- 刻着「望月」的景石
# 每笔：落笔到收笔的几个点、各点笔画多粗。横起收重中间轻，撇一路出锋，钩挑尖
WANG = [([(.19, 1.01), (.285, .875)], (.035, .115)), ([(.02, .795), (.24, .815), (.48, .845)], (.085, .055, .10)), ([(.135, .81), (.125, .59), (.46, .622)], (.09, .08, .035)),
        ([(.60, .965), (.597, .74), (.565, .62), (.475, .515)], (.095, .08, .065, .012)), ([(.60, .945), (.90, .965), (.895, .575), (.80, .612)], (.055, .10, .085, .012)),
        ([(.62, .835), (.875, .842)], (.045, .05)), ([(.61, .712), (.875, .72)], (.045, .05)), ([(.16, .420), (.50, .435), (.84, .455)], (.085, .055, .105)),
        ([(.22, .238), (.50, .246), (.78, .262)], (.07, .045, .085)), ([(.505, .45), (.50, .25), (.50, .045)], (.095, .075, .08)), ([(.01, .015), (.50, .03), (.99, .055)], (.095, .062, .125))]
YUE = [([(.275, .965), (.272, .52), (.225, .22), (.045, -.02)], (.135, .11, .09, .012)), ([(.275, .94), (.78, .965), (.775, .075), (.605, .145)], (.075, .145, .125, .012)),
       ([(.30, .672), (.755, .685)], (.065, .075)), ([(.295, .395), (.755, .408)], (.065, .075))]


def stroke(points, width):
    """毛笔样的一笔：粗细跟着落笔、行笔、收笔走，弯处圆、折处方，起笔收笔是斜切的。返回 (顶点 xy, 三角)。"""
    p = np.asarray(points, "f8")
    w = np.full(len(p), float(width)) if np.ndim(width) == 0 else np.asarray(width, "f8")
    for _ in range(2):                                               # 缓弯磨圆，急折（横折、竖折、钩）留着
        d = np.diff(p, axis=0)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        a, b = [p[0]], [w[0]]
        for i in range(1, len(p) - 1):
            if (d[i - 1] * d[i]).sum() < .55:
                a, b = a + [p[i]], b + [w[i]]
                continue
            a, b = a + [p[i] * .72 + p[i - 1] * .28, p[i] * .72 + p[i + 1] * .28], b + [w[i] * .72 + w[i - 1] * .28, w[i] * .72 + w[i + 1] * .28]
        p, w = np.array(a + [p[-1]]), np.array(b + [w[-1]])
    q, k = [p[0]], [w[0]]
    for i in range(len(p) - 1):
        m = max(int(np.linalg.norm(p[i + 1] - p[i]) / .11), 1)
        for j in range(1, m + 1):
            q.append(p[i] + (p[i + 1] - p[i]) * j / m)
            k.append(w[i] + (w[i + 1] - w[i]) * j / m)
    p, w = np.array(q), np.array(k)
    d = np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    s = np.stack([-d[:, 1], d[:, 0]], -1)
    v = np.concatenate([p + s * w[:, None] / 2, p - s * w[:, None] / 2, [p[0] - d[0] * w[0] * .34 + s[0] * w[0] * .22], [p[-1] + d[-1] * w[-1] * .36 - s[-1] * w[-1] * .16]])
    n = len(p)
    t = [q for i in range(n - 1) for q in ((i, i + 1, n + i + 1), (i, n + i + 1, n + i))] + [(2 * n, 0, n), (2 * n + 1, 2 * n - 1, n - 1)]
    return v, np.array(t)


def boulder(size, seed):
    """一整块卧着的石头，朝路的一面磨平，刻「望月」两个大字、填朱红；石脚长苔压着几块小石。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    lean = .10
    front = -z * .40
    planes = [(np.array([0, lean, -1.0]), -front), (np.array([0, -.05, 1.0]), z * .44), (np.array([.10, 1.0, -.05]), y * .97), (np.array([0, -1.0, 0]), 0.02)]
    planes += [(np.array([math.cos(a), h, math.sin(a) * .8]), r * x) for a, h, r in ((.15, .10, .475), (.55, .35, .50), (-.35, .22, .485), (math.pi - .10, .06, .475), (math.pi - .55, .42, .52), (math.pi + .42, .20, .490))]
    planes += [(np.array([.45, 1.0, .35]), y * 1.10), (np.array([-.50, 1.0, .20]), y * 1.12), (np.array([-.12, 1.0, .75]), y * 1.06), (np.array([.22, 1.0, -.75]), y * 1.13)]
    v, faces = S.polytope(np.array([(*(n / np.linalg.norm(n)), -d / np.linalg.norm(n)) for n, d in planes]))
    p, n, t = S.bevel(v, faces, .07, rng, .0)
    q = S.shape(p, n, .84 + .16 * np.clip(n[:, 1], 0, 1), t, S.ROCK)
    color = tone(pick(rng, ("8a8579", "7f7d74", "928a7a")), rng, .05)
    q = q._replace(tint=np.clip(q.tint * color, 0, 1), cls=np.full(len(q.pos), S.ROCK, "u1"))
    q = q._replace(tint=np.clip(q.tint * (1 - .4 * np.clip(1 - q.pos[:, 1:2] / (.35 * y), 0, 1)), 0, 1))
    top = np.clip((q.normal[:, 1] - .55) / .3, 0, 1) * np.clip(np.sin(q.pos[:, 0] * 2.7 + seed) * .6 + .55, 0, 1)
    k = top[:, None] * .75
    q = q._replace(tint=q.tint * (1 - k) + linear("5d6b3c") * k, cls=np.where(top > .62, S.MOSS, q.cls).astype("u1"))
    parts = [q]
    n = S.unit(np.array([[0, lean, -1.0]]))[0]
    up = S.unit(np.array([[0, 1.0, lean]]))[0]
    def face(u, h):                                                  # 石面上的坐标：u 向右（从正面看），h 离地
        return np.stack([u, h, front + lean * h], -1)
    s = .92 * y / 1.8
    for glyph, u0 in ((WANG, -1.06), (YUE, .10)):
        for pts, w in glyph:
            v2, t2 = stroke(pts, w)
            for grow, lift, col in ((1.0, .006, "3a1712"), (.80, .010, "a5382a")):
                vv = v2.copy()
                m = (len(v2) - 2) // 2
                c = (vv[:m] + vv[m:2 * m]) / 2
                vv[:m], vv[m:2 * m] = c + (vv[:m] - c) * grow, c + (vv[m:2 * m] - c) * grow
                p = face(u0 * s + vv[:, 0] * s, y * .20 + vv[:, 1] * s) + n * lift
                f = np.cross(p[t2[:, 1]] - p[t2[:, 0]], p[t2[:, 2]] - p[t2[:, 0]]) @ n
                t3 = np.where(f[:, None] < 0, t2[:, ::-1], t2)
                parts.append(crease(p, t3, tone(col), S.PAINT, 30, False))
    # 落款的小月亮
    a, b, turn = np.linspace(.97, TAU - .97, 15), np.linspace(1.75, TAU - 1.75, 15), .29      # 外弧、内弧各自露在外面的那段，月口朝右上
    c = np.array([1.17 * s, y * .27])
    u = np.r_[np.cos(a + turn) * .105, math.cos(turn) * .044 + np.cos(b + turn) * .088]
    h = np.r_[np.sin(a + turn) * .105, math.sin(turn) * .044 + np.sin(b + turn) * .088]
    p = face(c[0] + u, c[1] + h) + n * .008
    t = np.array([q for i in range(14) for q in ((i, i + 1, 15 + i), (15 + i, i + 1, 16 + i))])
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]) @ n
    parts.append(crease(p, np.where(f[:, None] < 0, t[:, ::-1], t), tone("c79b40"), S.PAINT, 30, False))
    for _ in range(5):                                               # 石脚
        u, sgn, r = rng.uniform(-.46, .46), rng.choice((-1, 1)), rng.uniform(.16, .32)
        p = S.place(S.rock(40 + int(rng.integers(10)), 6, .8, .10), (u * x, r * .30, sgn * z * .40), (r * 1.3, r, r), rng.uniform(0, TAU))
        parts.append(p._replace(tint=np.clip(p.tint * color * rng.uniform(.8, 1.05), 0, 1)))
    for _ in range(9):
        u, sgn = rng.uniform(-.48, .48), rng.choice((-1, 1))
        for _ in range(4):
            b = S.blade(rng, (u * x + rng.normal(0, .04), .0, sgn * z * .42), rng.uniform(0, TAU), rng.uniform(.10, .20), .03, rng.uniform(.14, .26), .05)
            parts.append(b._replace(tint=np.clip(b.tint * linear(pick(rng, ("66763a", "7b7f42", "596b37"))), 0, 1)))
    return tidy(S.join(parts), size, 1.03)


# ---------------------------------------------------------------- 翻扣的船
def hull(size, seed, wood=True):
    """船底朝天扣着：一条龙骨、两边一片压一片的船板，船舷上一道褪色的漆；上面搁着桨和一圈缆绳。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    base = tone(pick(rng, ("7d6146", "6f5a47", "8a6e50")) if wood else "7d8688", rng, .06)
    band = tone(pick(rng, ("4f6b70", "7c4639", "5a6b4a", "8b7a4a")), rng, .05)
    n = 15
    t = np.linspace(-1, 1, n)
    half = np.where(t < 0, z / 2 * (1 - np.abs(t) ** 3.2 * .34), z / 2 * (1 - np.abs(t) ** 2.3) ** .62 + .02)     # 尾封板平、船头收尖
    half = np.minimum(half, z / 2 - .01)
    keel = y * (.90 - .16 * np.abs(t) ** 2.4)
    gun = y * .11 * (1 - np.abs(t) ** 2)                               # 船舷两头着地、中间略抬
    rows = 6 if wood else 4
    parts = []
    for s in (-1, 1):
        for i in range(rows):
            a0, a1 = i / rows, (i + 1) / rows
            def edge(a, out):
                c = np.sin(a * math.pi / 2) ** .82
                h = np.cos(a * math.pi / 2) ** .78
                return np.stack([t * (x / 2 - .04 - .06 * a * (t > 0)), gun + (keel - gun) * h, s * (half * c + out)], -1)
            lap = .020 if wood else .006
            up, low = edge(a0, 0.0), edge(a1, lap)
            lip = edge(a1, -.004)
            lip[:, 1] -= .004
            p, f = skin(np.stack([up, low, lip]))
            nn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
            if (nn * (p[f].mean(1) - [0, y * .2, 0])).sum() < 0:
                f = f[:, ::-1]
            col = band if i == rows - 1 else base * rng.uniform(.86, 1.10)
            shade = np.where(np.arange(len(f)) // (n - 1) % 2 == 0, 1.0, .5)
            wear = np.repeat(1 - .22 * np.clip(np.sin(t * 9 + rng.uniform(0, 6)), 0, 1), 3).reshape(n, 3).T.reshape(-1)
            c = col * wear[:, None] if wood else col * np.ones((len(p), 1))
            c[2 * n:] *= .45
            parts.append(crease(p, f, c, S.PLANKS if wood and i < rows - 1 else S.PAINT if wood else S.METAL, 30))
    # 尾封板
    e = [(-x / 2 + .04, keel[0], 0)] + [(-x / 2 + .04, gun[0] + (keel[0] - gun[0]) * math.cos(a * math.pi / 2) ** .78, half[0] * math.sin(a * math.pi / 2) ** .82) for a in np.linspace(.15, 1, 6)]
    e = np.array(e + [(px, py, -pz) for px, py, pz in e[:0:-1]])
    parts.append(plate(e, base * .82, S.PLANKS if wood else S.METAL, up=(-1, 0, 0)))
    # 龙骨与两道护条
    for i in range(n - 1):
        a, b = np.array([t[i] * (x / 2 - .04), keel[i] + .015, 0]), np.array([t[i + 1] * (x / 2 - .04), keel[i + 1] + .015, 0])
        if wood:
            parts.append(rod(a, b, .035, base * .72, S.WOOD, 4, i in (0, n - 2)))
    if wood:
        # 补过的一块板
        k = int(rng.integers(4, 9))
        s = rng.choice((-1, 1))
        c = np.array([t[k] * x / 2, gun[k] + (keel[k] - gun[k]) * math.cos(.42 * math.pi / 2) ** .78 + .014, s * half[k] * math.sin(.42 * math.pi / 2) ** .82])
        parts.append(chip(.52, .018, .20, base * 1.25, S.PLANKS, c, 0, s * .62, 0))
        # 桨：斜搁在船底上
        s = rng.choice((-1, 1))
        a, b = np.array([-x * .18, y * .97, -s * .10]), np.array([x * .30, y * .10, s * (z / 2 - .05)])
        d = (b - a) / np.linalg.norm(b - a)
        parts += [rod(a, b, .022, "a58a62", S.WOOD, 6), box(.46, .02, .15, "b0966c", S.WOOD, b - d * .20 + [0, .03, 0], .008, -math.atan2(d[2], d[0]), 0, math.asin(d[1]))]
        # 盘着的缆绳
        c = np.array([rng.uniform(-.30, -.12) * x, 0, 0])
        c[1] = np.interp(c[0], t * x / 2, keel) + .03
        for j in range(2):
            m = 14
            q = np.arange(m) / m * TAU
            r = .17 - .03 * j
            ring = np.stack([c[0] + np.cos(q) * r, np.full(m, c[1] + .035 * j) - np.abs(np.sin(q)) * r * .42, np.sin(q) * r], -1)
            for i in range(m):
                parts.append(rod(ring[i], ring[(i + 1) % m], .020, "9a8a63", S.STRAW, 4, False))
    p = S.join(parts)
    return tidy(grime(p, .30, .55), size, 1.02)


def boat(size, seed):
    return hull(size, seed, True)


def tinboat(size, seed):
    return hull(size, seed, False)


# ---------------------------------------------------------------- 帐篷
def canvas_tent(size, seed, colors, stripe):
    """人字顶的帆布帐：顶上两坡在支杆之间往下坠，墙布打褶，门帘一边卷起、里面黑着；拉绳、地钉、烟囱。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    col = tone(pick(rng, colors), rng, .05)
    wall, a, b = y * .44, x / 2 - .26, z / 2 - .10
    ph = rng.uniform(0, 6, 3)
    nu = 9
    zs = np.linspace(-b, b, 13)
    parts = []
    sag = lambda v: .055 * y * np.abs(np.sin((v / b + 1) * math.pi))      # 三根支杆，两跨
    prof = []
    for v in zs:
        row = []
        for u in np.linspace(-1, 1, 2 * nu + 1):
            h = wall + (y * .985 - wall) * (1 - abs(u)) - sag(v) * (.5 + .5 * math.sin(abs(u) * math.pi)) - .02 * math.sin(v * 6 + u * 5 + ph[0]) * abs(u)
            row.append((u * (a + .07), h, v))
        prof.append(row)
    prof = np.array(prof)
    p, f = skin(prof)
    nn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
    f = f if nn[:, 1].sum() > 0 else f[:, ::-1]
    mid = p[f].mean(1)
    c = np.where((np.abs(mid[:, 0]) < x * .09)[:, None], tone(stripe), col * 1.06)
    parts.append(crease(p, f, c, S.FABRIC, 38))
    hem = np.stack([prof[:, 0], prof[:, 0] - [0, .10, 0]]), np.stack([prof[:, -1], prof[:, -1] - [0, .10, 0]])
    for q, s in zip(hem, (-1, 1)):
        p, f = skin(q)
        nn = np.cross(p[f[0, 1]] - p[f[0, 0]], p[f[0, 2]] - p[f[0, 0]])
        parts.append(crease(p, f if nn[0] * s > 0 else f[:, ::-1], col * .82, S.FABRIC, 40))
    # 侧墙：打褶
    for s in (-1, 1):
        m = 25
        zz = np.linspace(-b, b, m)
        fold = .03 * np.sin(zz * 9 + ph[1]) + .018 * np.sin(zz * 21 + ph[2])
        low = np.stack([s * (a + .05 + fold * 1.4), np.full(m, .0), zz], -1)
        top = np.stack([s * (a + fold * .4), np.full(m, wall), zz], -1)
        p, f = skin(np.stack([top, low]))
        nn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
        shade = np.concatenate([np.full(m, .92), .60 + 6 * np.abs(fold)])
        parts.append(crease(p, f if (nn[:, 0] * s).sum() > 0 else f[:, ::-1], col * shade[:, None], S.FABRIC, 50))
    # 前后山墙；前面留门洞，一片门帘掀开
    for s in (-1, 1):
        zq = s * (b + .0)
        pts = [(-a, 0, zq), (-a, wall, zq), (0, y * .97, zq), (a, wall, zq), (a, 0, zq)]
        parts.append(plate(pts, col * .80, S.FABRIC, up=(0, 0, s)))
        w0 = x * .17
        parts.append(plate([(-w0, .0, zq + s * .012), (-w0, wall * 1.12, zq + s * .012), (0, wall * 1.36, zq + s * .012), (w0, wall * 1.12, zq + s * .012), (w0, 0, zq + s * .012)], "0f0e0c", S.RUBBER, up=(0, 0, s)))
        if s < 0:
            for q in (-1, 1):
                g = np.stack([np.stack([q * (w0 + np.array([-.02, .10, .22, .36])), np.full(4, h), zq + s * np.array([.02, .07, .05, .02]) * k], -1) for h, k in ((wall * 1.12, .5), (wall * .5, 1.2), (.02, 1.5))])
                p, f = skin(g)
                nn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
                parts.append(crease(p, f if (nn[:, 2] * s).sum() > 0 else f[:, ::-1], col * 1.12, S.FABRIC, 40))
        parts.append(rod((0, 0, zq + s * .02), (0, y, zq + s * .02), .025, "6d553c", S.WOOD, 5))
    # 拉绳与地钉
    for s in (-1, 1):
        for v in (-b * .96, 0, b * .96):
            e = np.array([s * (x / 2 - .02), .02, v])
            parts.append(rod((s * (a + .06), wall - .02, v), e, .008, "a89a76", S.STRAW, 3, False))
            parts.append(rod(e + [0, -.02, 0], e + [s * .02, .11, 0], .016, "6d553c", S.WOOD, 4))
    # 烟囱、压脚的土
    parts += [rod((x * .24, y * .62, b * .45), (x * .24, y * .98, b * .45), .05, "4a4542", S.RUST, 8), lathe([(.02, 0), (.085, 0), (0, .05)], 8, tone("4a4542"), S.RUST, axis="y")._replace()]
    parts[-1] = S.place(parts[-1], (x * .24, y * .97, b * .45))
    return tidy(grime(S.join(parts), .38, .5), size, 1.01)


def tent(size, seed):
    return canvas_tent(size, seed, ("6a6b48", "706d4d"), "b8ae93")


def hunter_tent(size, seed):
    return canvas_tent(size, seed, ("77684a", "6d6a50"), "8c7a58")


# ---------------------------------------------------------------- 卧式罐
def vessel(l, r, color, seed, sides=22, bands=3, cls=S.PAINT, head=.24):
    """卧着的圆罐：两头鼓盖，几道箍，锈从箍和人孔往下淌。轴沿 x，圆心在原点。"""
    rng = np.random.default_rng(seed)
    d = r * head
    rows = [(0, -l / 2), (r * .55, -l / 2 + d * .18), (r * .86, -l / 2 + d * .55), (r, -l / 2 + d * 1.2)]
    ys = np.linspace(-l / 2 + d * 1.2, l / 2 - d * 1.2, 2 * bands + 3)[1:-1]
    rows += [(r, v) for v in ys] + [(a, -b) for a, b in rows[::-1]]
    q = lathe(rows, sides, color, cls, axis="x", angle=52)
    drip = np.clip(np.sin(q.pos[:, 0] * 4.3 + seed) * .5 + .4, 0, 1) * np.clip(1 - np.abs(q.pos[:, 1] / r), 0, 1)
    belly = np.clip(-q.pos[:, 1] / r, 0, 1) ** 1.5
    k = np.clip(drip * .5 + belly * .7, 0, .85)[:, None]
    q = q._replace(tint=q.tint * (1 - k) + RUSTY * k * .9)
    parts = [q]
    for v in np.linspace(-1, 1, bands) * min(l * .32, l / 2 - d * 1.2 - .05):
        parts.append(S.place(lathe([(r, -.03), (r + .018, -.026), (r + .018, .026), (r, .03)], sides, np.asarray(color) * .62, S.METAL, axis="x"), (v, 0, 0)))
    return parts


def tank(size, seed):
    """报废油罐：圆肚子躺在两只马鞍座上，顶上人孔和护栏，侧面一架爬梯、一道警示带。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = min(z * .425, (y - .34) / 2)
    cy = y - .22 - r
    col = tone(pick(rng, ("8a5b3c", "7c7a6c", "6f7f7c")), rng, .06)
    parts = [S.place(q, (0, cy, 0)) for q in vessel(x - .10, r, col, seed % 97, 24, head=.78)]
    parts.append(S.place(lathe([(.30, 0), (.30, .10), (.33, .10), (.33, .15), (.10, .17), (0, .17)], 14, tone("5b4636"), S.RUST), (-x * .16, cy + r - .02, 0)))
    parts.append(S.place(lathe([(.055, 0), (.055, .15), (.08, .15), (0, .19)], 8, tone("4a4542"), S.RUST), (x * .20, cy + r - .02, 0)))
    for s in (-1, 1):                                               # 马鞍座
        at = s * x * .28
        a = np.linspace(math.radians(208), math.radians(332), 9)
        arc = np.stack([np.full(9, 0.), cy + np.sin(a) * (r + .01), np.cos(a) * (r + .01)], -1)
        foot = arc * [1, 0, 1]
        foot[:, 2] *= 1.04
        for q in (-1, 1):
            p, f = skin(np.stack([arc, foot]) + [at + q * .17, 0, 0])
            nn = np.cross(p[f[0, 1]] - p[f[0, 0]], p[f[0, 2]] - p[f[0, 0]])
            parts.append(crease(p, f if nn[0] * q > 0 else f[:, ::-1], tone("75706a"), S.CONCRETE, 30))
        for e in (0, -1):
            side = np.array([arc[e] + [at - .17, 0, 0], arc[e] + [at + .17, 0, 0], foot[e] + [at + .17, 0, 0], foot[e] + [at - .17, 0, 0]])
            parts.append(plate(side, "6d6963", S.CONCRETE, up=(0, 0, np.sign(arc[e][2]))))
        parts.append(box(.50, .08, r * 1.92, "6d6963", S.CONCRETE, (at, .04, 0), .015))
    # 爬梯：贴着罐肚子外侧立着，上头弯进去搭在罐顶
    side = -(r + .045)
    for q in (-.16, .16):
        parts.append(rod((x * .06 + q, .02, side), (x * .06 + q, cy + r * .30, side), .016, "4a4542", S.RUST, 5))
        parts.append(rod((x * .06 + q, cy + r * .30, side), (x * .06 + q, cy + r * .93, -r * .52), .016, "4a4542", S.RUST, 5))
    for i in range(6):
        h = .18 + i * (cy + r * .28 - .18) / 5
        parts.append(rod((x * .06 - .16, h, side), (x * .06 + .16, h, side), .012, "4a4542", S.RUST, 4, False))
    return tidy(grime(S.join(parts), .5, .6), size, 1.02)


def cement_wall(size, seed):
    from moonwatch_art4_kinds import sacks
    return sacks(.74, .30, ("a59d8b", "989080", "b0a792"), .4)(size, seed)


BUILD = {
    "小轿车": sedan, "废弃轿车": wrecked, "观光电瓶车": cart, "月亮雕塑": moon, "景石（刻着「望月」）": boulder, "翻扣的木船": boat, "翻扣的铁皮船": tinboat, "军用帐篷": tent, "猎人帐篷": hunter_tent, "报废油罐": tank,
    "码成墙的成品水泥": cement_wall,
}
