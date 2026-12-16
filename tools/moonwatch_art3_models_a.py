"""望月川第三批美术 A 组：22 类散布物件的程序化低多边形精模。

几何按米写（物件底面中心为原点，x、z 为水平，y 向上），最后除以该类的实例缩放回到原型局部单位盒，
y 平移 −0.5，与 moonwatch_art_models.model 的返回约定一致：(N,3,3) 坐标与 (N,3,3) 线性颜色。
轮廓以原型的八棱柱 / 盒子为外包：每个精模部件只在原件内侧收边、倒角，外凸不超过几厘米。
颜色先按 sRGB 选，经 rgb() 转线性；顶点明暗只画在漆面、织物、草叶与石面上。
"""

import zlib
from functools import lru_cache
from math import atan2, cos, pi, sin

import numpy as np

from moonwatch_art_models import Surface, rgb

# 每类实例缩放（米）。原型局部单位盒乘以它就是游戏里的尺寸；导出里同类缩放恒定。
SCALE = {
    "野漆树": (0.9, 9.0, 0.9),
    "草垛": (3.0, 2.5, 3.0),
    "老杉树": (0.9, 9.0, 0.9),
    "长苔的大石头": (2.5, 1.8, 2.0),
    "预制涵管": (3.0, 2.0, 2.0),
    "沙袋掩体": (3.0, 1.2, 1.0),
    "倒木": (7.0, 0.8, 0.8),
    "废轮胎垛": (1.6, 1.2, 1.6),
    "花坛": (4.0, 0.8, 1.5),
    "绿篱": (6.0, 1.2, 1.0),
    "牛车": (4.0, 1.6, 1.6),
    "路缘石垛": (3.0, 0.8, 1.0),
    "蕨丛": (2.0, 1.0, 2.0),
    "竹篱段": (5.0, 1.2, 0.3),
    "灌木球": (1.5, 1.2, 1.5),
    "山岩": (2.5, 1.6, 2.0),
    "塌方落石": (2.0, 1.2, 2.0),
    "空兽笼": (2.0, 1.5, 1.5),
    "倒木拒马": (3.0, 1.2, 1.0),
    "料车": (2.0, 1.2, 1.2),
    "巡逻哨位沙袋": (3.0, 1.2, 1.0),
    "乱石垒的哨位": (2.5, 1.0, 1.0),
}
# 原型面数。全部整件重做：删去全部原面。
FACES = {
    "野漆树": 315,
    "草垛": 192,
    "老杉树": 127,
    "长苔的大石头": 160,
    "预制涵管": 108,
    "沙袋掩体": 216,
    "倒木": 104,
    "废轮胎垛": 160,
    "花坛": 244,
    "绿篱": 108,
    "牛车": 336,
    "路缘石垛": 108,
    "蕨丛": 248,
    "竹篱段": 216,
    "灌木球": 192,
    "山岩": 192,
    "塌方落石": 224,
    "空兽笼": 264,
    "倒木拒马": 180,
    "料车": 468,
    "巡逻哨位沙袋": 244,
    "乱石垒的哨位": 256,
}
# 原型超出单位盒的类（树冠）。精模不越过原型自身的包围盒。
BOX = {
    "野漆树": ((-1.3725, 0.0, -1.0549), (1.2068, 1.0, 1.0149)),
    "老杉树": ((-1.1309, 0.0, -1.1949), (1.1309, 1.0, 1.0766)),
}


def lin(c):
    return rgb(c) if isinstance(c, (int, np.integer)) else np.asarray(c, float)


def mix(a, b, t):
    return lin(a) * (1.0 - t) + lin(b) * t


def tone(c, k):
    return lin(c) * k


class Mesh(Surface):
    """在 Surface 的数据布局上按米建面。poly 自行扇形三角化，按外法线提示定绕序。"""

    def __init__(self, kind, seed):
        super().__init__()
        self.kind = kind
        self.scale = np.asarray(SCALE[kind], float)
        self.rng = np.random.default_rng(seed)
        lo, hi = BOX.get(kind, ((-0.5, 0.0, -0.5), (0.5, 1.0, 0.5)))
        # 水平方向的单位盒边界（米）：x 下、上，z 下、上。
        self.limit = (lo[0] * self.scale[0], hi[0] * self.scale[0], lo[2] * self.scale[2], hi[2] * self.scale[2])

    def poly(self, color, pts, out, shade=1.0):
        p = np.asarray(pts, float)
        s = np.broadcast_to(np.asarray(shade, float), (len(p),))
        out = np.asarray(out, float)
        c = lin(color)
        for i in range(1, len(p) - 1):
            tri = p[[0, i, i + 1]]
            n = np.cross(tri[1] - tri[0], tri[2] - tri[0])
            length = np.linalg.norm(n)
            if length < 1e-9:
                continue
            dot = n @ out / length / max(np.linalg.norm(out), 1e-12)
            assert abs(dot) > 1e-3, (tri, out)
            b = s[[0, i, i + 1]]
            if dot < 0:
                tri, b = tri[::-1], b[::-1]
            self.xyz.append(tri)
            self.shades.append(b)
            self.colors.append(c)

    def tri2(self, colors, quad, out, shade=1.0):
        # 四边形按对角线拆成两片，各自上色：一条带上交替两色就是锯齿边或斜纹。
        q = np.asarray(quad, float)
        s = np.broadcast_to(np.asarray(shade, float), (4,))
        self.poly(colors[0], q[[0, 1, 2]], out, s[[0, 1, 2]])
        self.poly(colors[1], q[[0, 2, 3]], out, s[[0, 2, 3]])

    def loft(self, rings, color, shade=1.0, axis=(0.0, 1.0, 0.0), centers=None, closed=True):
        """相邻截面环连成四边形带。环按剖面「底 → 外侧 → 顶」的逆时针顺序给出，外法线由剖面走向推出。

        color: 常量、按带的列表，或 f(k, j) → 颜色 / (颜色, 颜色)（后者按对角拆面分别上色）。
        shade: 常量、按环的列表，或按环按点的二维表。
        """
        a = np.asarray(axis, float)
        a = a / np.linalg.norm(a)
        rings = [np.asarray(r, float) for r in rings]
        n = len(rings[0])
        cs = [np.asarray(c, float) for c in centers] if centers is not None else [r.mean(0) for r in rings]
        sh = shade if callable(shade) else None
        for k in range(len(rings) - 1):
            A, B, ca, cb = rings[k], rings[k + 1], cs[k], cs[k + 1]
            for j in range(n if closed else n - 1):
                j2 = (j + 1) % n
                quad = np.array([A[j], A[j2], B[j2], B[j]])
                mid = (ca + cb) / 2
                q = quad.mean(0) - mid
                radial = q - a * (q @ a)
                norm = np.linalg.norm(radial)
                radial = radial / norm if norm > 1e-12 else radial

                def rad(p, c):
                    d = p - c
                    return np.linalg.norm(d - a * (d @ a))

                dr = (rad(B[j], cb) + rad(B[j2], cb) - rad(A[j], ca) - rad(A[j2], ca)) / 2
                dh = ((B[j] + B[j2] - A[j] - A[j2]) / 2) @ a
                out = radial * dh - a * dr
                if callable(color):
                    col = color(k, j)
                elif isinstance(color, list):
                    col = color[k]
                else:
                    col = color
                if sh is not None:
                    s = [sh(k, j), sh(k, j2), sh(k + 1, j2), sh(k + 1, j)]
                elif isinstance(shade, (list, tuple)):
                    sa, sb = shade[k], shade[k + 1]
                    sa = sa if np.ndim(sa) else [sa] * n
                    sb = sb if np.ndim(sb) else [sb] * n
                    s = [sa[j], sa[j2], sb[j2], sb[j]]
                else:
                    s = shade
                if isinstance(col, tuple) and len(col) == 2 and not isinstance(col[0], float):
                    self.tri2(col, quad, out, s)
                else:
                    self.poly(col, quad, out, s)

    def cap(self, ring, color, out, shade=1.0, center=None, center_shade=None):
        """封口：凸环用顶点扇形；给 center（可抬高成尖顶）时用中心扇形。"""
        ring = np.asarray(ring, float)
        if center is None:
            self.poly(color, ring, out, shade)
            return
        n = len(ring)
        s = np.broadcast_to(np.asarray(shade, float), (n,))
        cs = s.mean() if center_shade is None else center_shade
        for j in range(n):
            j2 = (j + 1) % n
            col = color(j) if callable(color) else color
            self.poly(col, [center, ring[j], ring[j2]], out, [cs, s[j], s[j2]])

    def box(self, x0, x1, y0, y1, z0, z1, color, shade=1.0, top=None, skip=("-y",), side_shade=None):
        """轴对齐盒子，默认不做底面。top 为顶面色；side_shade 为 (底, 顶) 竖向明暗。"""
        lo, hi = side_shade if side_shade is not None else (shade, shade)
        faces = {
            "+y": ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], (0, 1, 0), shade),
            "-y": ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], (0, -1, 0), lo),
            "+x": ([(x1, y0, z0), (x1, y0, z1), (x1, y1, z1), (x1, y1, z0)], (1, 0, 0), [lo, lo, hi, hi]),
            "-x": ([(x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0)], (-1, 0, 0), [lo, lo, hi, hi]),
            "+z": ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], (0, 0, 1), [lo, lo, hi, hi]),
            "-z": ([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, -1), [lo, lo, hi, hi]),
        }
        for key, (pts, out, s) in faces.items():
            if key in skip:
                continue
            col = top if key == "+y" and top is not None else color
            self.poly(col, pts, out, s)

    def finish(self, kind):
        xyz = np.array(self.xyz) / self.scale
        xyz[:, :, 1] -= 0.5
        lo, hi = BOX.get(kind, ((-0.5, 0.0, -0.5), (0.5, 1.0, 0.5)))
        lo = np.array(lo) - (0, 0.5, 0) - 1e-6
        hi = np.array(hi) - (0, 0.5, 0) + 1e-6
        assert ((xyz >= lo) & (xyz <= hi)).all(), (kind, xyz.reshape(-1, 3).min(0), xyz.reshape(-1, 3).max(0))
        assert len(np.unique(np.round(xyz.mean(1), 7), axis=0)) == len(xyz), kind
        colors = np.array(self.colors)[:, None, :] * np.array(self.shades)[:, :, None]
        return xyz, colors


# ---- 截面环 ----


def support(poly, center, theta):
    """凸多边形 poly（(m,2)）从 center 沿 theta 方向到边界的距离。"""
    d = np.array([cos(theta), sin(theta)])
    best = np.inf
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        e = b - a
        den = d[0] * -e[1] - d[1] * -e[0]
        if abs(den) < 1e-12:
            continue
        w = a - center
        t = (w[0] * -e[1] - w[1] * -e[0]) / den
        u = (d[0] * w[1] - d[1] * w[0]) / den
        if t > 0 and -1e-9 <= u <= 1 + 1e-9:
            best = min(best, t)
    return best


def octagon(cx, cz, rx, rz):
    return np.array([(cx + rx * cos(k * pi / 4), cz + rz * sin(k * pi / 4)) for k in range(8)])


def clamp(c, th, r, limit):
    """沿 th 方向从 c 出发的半径 r 截到水平单位盒 limit 以内。"""
    if limit is None:
        return r
    d = (cos(th), sin(th))
    for v, lo, hi, cc in ((d[0], limit[0], limit[1], c[0]), (d[1], limit[2], limit[3], c[1])):
        if v > 1e-9:
            r = min(r, (hi - cc) / v)
        elif v < -1e-9:
            r = min(r, (lo - cc) / v)
    return r


def conform(outline, n, y, phase=0.0, slack=0.03, inset=0.0, jitter=None, center=None, limit=None):
    """贴着原件外轮廓 outline（(m,2) 凸多边形，米）取 n 边形：每点落在原轮廓上再外放 slack、内收 inset。"""
    c = np.asarray(center if center is not None else outline.mean(0), float)
    pts = []
    for k in range(n):
        th = phase + 2 * pi * k / n
        r = support(outline, c, th) + slack - inset - (jitter[k] if jitter is not None else 0.0)
        r = clamp(c, th, r, limit)
        pts.append((c[0] + r * cos(th), y, c[1] + r * sin(th)))
    return np.array(pts)


def shrink(ring, d, y=None):
    """环朝自身中心水平内收 d 米（按点），可同时改高度。"""
    ring = np.asarray(ring, float).copy()
    c = ring.mean(0)
    v = ring[:, [0, 2]] - c[[0, 2]]
    r = np.linalg.norm(v, axis=1, keepdims=True)
    ring[:, [0, 2]] = c[[0, 2]] + v * np.maximum(r - d, 0.01) / np.maximum(r, 1e-9)
    if y is not None:
        ring[:, 1] = y
    return ring


def lift(ring, y):
    ring = np.asarray(ring, float).copy()
    ring[:, 1] = y
    return ring


def rays(outline, center, n, phase, slack, jitter, limit):
    """从 center 出发的 n 条射线与原轮廓（外放 slack、内收 jitter）的交点半径。"""
    th = phase + 2 * pi * np.arange(n) / n
    r = np.array([clamp(center, t, support(outline, center, t) + slack - j, limit) for t, j in zip(th, jitter)])
    return th, r


def ring_at(center, th, r, y):
    return np.stack([center[0] + r * np.cos(th), np.broadcast_to(y, th.shape), center[1] + r * np.sin(th)], -1)


def blob(
    m,
    outline,
    y0,
    y1,
    n,
    color,
    phase=0.0,
    center=None,
    slack=0.03,
    jitter=0.04,
    bevel=(0.06, 0.05),
    mid=None,
    tuck=0.0,
    top=None,
    edge=None,
    shade=(0.72, 1.0, 1.14, 1.06),
    cap="fan",
    peak=0.0,
    crown=0.0,
    center_shade=None,
):
    """原八棱柱 outline（米）以内的一块料：墙（mid 给出腰线比例与外放 / 内收）、顶沿倒角、顶面。

    color(k, j) 给墙面各带每段的颜色（k=0 下段、1 上段），top / edge 为顶面、倒角色（可为函数）。
    shade 依次是墙脚、腰线、倒角下沿、顶面的明暗。返回顶环，供上面叠放的部件参考。
    """
    c = np.asarray(center if center is not None else outline.mean(0), float)
    jit = m.rng.uniform(0.0, jitter, n) if jitter else np.zeros(n)
    th, r = rays(outline, c, n, phase, slack, jit, m.limit)
    bw, bh = bevel
    rings, shades = [ring_at(c, th, np.maximum(r - tuck, 0.02), y0)], [shade[0]]
    if mid is not None:
        t, d = mid
        rm = np.array([clamp(c, a, v, m.limit) for a, v in zip(th, np.maximum(r + d, 0.02))])
        rings.append(ring_at(c, th, rm, y0 + (y1 - bh - y0) * t))
        shades.append(shade[1])
    rings.append(ring_at(c, th, r, y1 - bh))
    shades.append(shade[2])
    rings.append(ring_at(c, th, np.maximum(r - bw, 0.02), y1 - crown))
    shades.append(shade[3])
    walls = len(rings) - 2

    def col(k, j):
        if k < walls:
            return color(k, j) if callable(color) else color
        e = edge if edge is not None else color
        return e(k, j) if callable(e) else e

    m.loft(rings, col, shade=shades)
    t = top if top is not None else (edge if edge is not None else color)
    if cap == "fan" and not peak:
        m.cap(rings[-1], t(0, 0) if callable(t) else t, (0, 1, 0), shade[3])
    else:
        m.cap(
            rings[-1],
            (lambda j: t(-1, j)) if callable(t) else t,
            (0, 1, 0),
            shade[3],
            center=np.array([c[0], y1 + peak, c[1]]) if cap == "center" else rings[-1].mean(0) + (0, peak, 0),
            center_shade=center_shade,
        )
    return rings[-1]


def noise(m, n, amp):
    return 1.0 + m.rng.uniform(-amp, amp, n)


def octs(kind, parts):
    """把局部（中心 x、z，半径 x、z）换成米制八边形。"""
    sx, _, sz = SCALE[kind]
    return [octagon(cx * sx, cz * sz, rx * sx, rz * sz) for cx, cz, rx, rz in parts]


# ---- 各类 ----


def haystack(m, variant):
    # 三层草饼叠成的垛：顶面按草秆放射铺成深浅相间，外沿一道提亮的圆檐，墙面按段交替成草束。
    straw = (0xDDA24A, 0xD69A45, 0xE3AE55, 0xCF933F)[variant % 4]
    bleach = mix(straw, 0xF2D58C, 0.45)
    H = SCALE["草垛"][1]
    base, t1, t2, t3, knob = octs(
        "草垛",
        [(0, 0, 0.45, 0.45), (0, 0, 0.5, 0.5), (-0.035, 0.02, 0.395, 0.415), (-0.065, 0.04, 0.28, 0.27), (-0.09, 0.06, 0.11, 0.13)],
    )
    ph = (variant % 2) * pi / 8
    tn = noise(m, 16, 0.06)

    def bundle(k, j):
        return tone(straw, (0.84 if j % 2 else 1.0) * tn[j % 16])

    def thatch(k, j):
        return tone(bleach, (0.9 if j % 2 else 1.04) * tn[(j + 5) % 16])

    # 底座 16 边，顶点落在原八边形的角与边中点上；根部受潮发暗。
    th, r = rays(base, np.zeros(2), 16, 0.0, 0.02, m.rng.uniform(0, 0.015, 16), m.limit)
    m.loft(
        [ring_at((0, 0), th, r - 0.04, 0.0), ring_at((0, 0), th, r + 0.02, 1.1)],
        lambda k, j: tone(straw, (0.78 if j % 2 else 0.9) * tn[j]),
        shade=[0.46, 0.95],
    )
    for o, y0, y1, n, bev, tuck in (
        (t1, 0.44, 0.61, 16, (0.08, 0.07), 0.0),
        (t2, 0.61, 0.765, 12, (0.07, 0.06), 0.03),
        (t3, 0.765, 0.9, 8, (0.06, 0.05), 0.03),
    ):
        blob(
            m,
            o,
            y0 * H,
            y1 * H,
            n,
            bundle,
            phase=0.0 if n != 12 else ph,
            center=np.zeros(2) if o is t1 else None,
            slack=0.025,
            jitter=0.02,
            bevel=bev,
            tuck=tuck,
            edge=lambda k, j: (tone(bleach, 0.98 * tn[j % 16]), tone(straw, 1.04 * tn[j % 16])),
            top=thatch,
            shade=(0.6, 1.0, 0.98, 1.1),
            cap="center",
        )
    # 顶上扎成一束的草结。
    blob(
        m,
        knob,
        0.9 * H,
        H,
        6,
        lambda k, j: tone(0xA8692F, 1.0 if j % 2 else 0.86),
        phase=ph,
        slack=0.02,
        jitter=0.0,
        bevel=(0.1, 0.1),
        top=lambda k, j: tone(0xC08240, 1.08 if j % 2 else 0.94),
        edge=lambda k, j: tone(0xB97A38, 1.0),
        shade=(0.8, 1.0, 1.0, 1.1),
        cap="center",
    )


def stones(m, kind, parts, warm=0.0, edge_lift=1.12, moss=None):
    """一堆石块：每块贴着原八棱柱，随机起相位、内收抖动，腰线微鼓、顶沿磨圆提亮、顶面低锥。

    parts: (中心 x、z，半径 x、z，起止高度（局部），sRGB 色，边数，有无腰线)。moss 为盖苔部件的序号集合。
    """
    sx, sy, sz = SCALE[kind]
    for i, (cx, cz, rx, rz, y0, y1, color, n, waist) in enumerate(parts):
        o = octagon(cx * sx, cz * sz, rx * sx, rz * sz)
        h = (y1 - y0) * sy
        size = min(rx * sx, rz * sz)
        base = mix(color, 0xC88A55, warm) if warm else lin(color)
        fn = noise(m, n, 0.08)
        is_moss = moss is not None and i in moss
        bw = min(0.09, 0.22 * size)
        bh = min(0.08, 0.3 * h)
        if is_moss:
            hi = mix(base, 0x748450, 0.25)
            wall = lambda k, j, b=base, f=fn: tone(b, 0.8 * f[j])  # noqa: E731
            edge = lambda k, j, b=hi, f=fn: (tone(b, 0.98 * f[j]), tone(b, 0.88 * f[j]))  # noqa: E731
            top = lambda k, j, b=hi, f=fn: tone(b, (0.96 if j % 2 else 0.86) * f[j])  # noqa: E731
            shade = (0.7, 0.95, 1.0, 1.08)
        else:
            wall = lambda k, j, b=base, f=fn: tone(b, f[j] * (0.94 if k == 0 else 1.0))  # noqa: E731
            edge = lambda k, j, b=base, f=fn: tone(b, edge_lift * f[j])  # noqa: E731
            top = lambda k, j, b=base, f=fn: tone(b, 1.04 * f[(j + 3) % len(f)])  # noqa: E731
            shade = (0.62, 0.92, 1.0, 1.06)
        blob(
            m,
            o,
            y0 * sy,
            y1 * sy,
            n,
            wall,
            phase=(0.0 if n == 8 or rx * sx >= rz * sz else pi / 2) + m.rng.uniform(-0.1, 0.1)
            if n % 2 == 0
            else m.rng.uniform(0, 2 * pi),
            slack=0.03,
            jitter=min(0.04, 0.08 * size),
            bevel=(bw, bh),
            mid=(0.45, 0.02) if waist else None,
            tuck=min(0.03, 0.06 * size),
            edge=edge,
            top=top,
            shade=shade,
            cap="center",
            crown=min(0.05, 0.2 * h),
        )


def mossy_boulder(m, variant):
    # 长苔的大石头：灰褐巨石上盖两层苔，苔面边缘深、顶上亮。
    stones(
        m,
        "长苔的大石头",
        [
            (0.0, 0.0, 0.5, 0.5, 0.0, 0.43, 0x867D6C, 8, True),
            (-0.115, 0.06, 0.355, 0.39, 0.43, 0.76, 0x9F9480, 8, True),
            (0.36, -0.07, 0.11, 0.23, 0.43, 0.57, 0x767C51, 6, False),
            (-0.16, 0.085, 0.285, 0.305, 0.76, 0.92, 0x69754A, 7, False),
            (-0.2, 0.02, 0.16, 0.185, 0.92, 1.0, 0x93964E, 6, False),
        ],
        warm=0.08 * (variant % 3),
        moss={2, 3, 4},
    )


def mountain_rock(m, variant):
    # 山岩：层叠的岩块，顶沿磨圆提亮。
    stones(
        m,
        "山岩",
        [
            (0.0, 0.0, 0.5, 0.5, 0.0, 0.344, 0x72665C, 8, True),
            (-0.166, -0.034, 0.306, 0.42, 0.344, 0.729, 0x9C8774, 7, True),
            (0.318, 0.084, 0.161, 0.379, 0.344, 0.526, 0x99694B, 6, False),
            (0.346, 0.149, 0.111, 0.287, 0.526, 0.697, 0xC19E79, 6, False),
            (-0.176, -0.196, 0.236, 0.239, 0.729, 0.912, 0x80786D, 7, False),
            (-0.274, -0.16, 0.109, 0.173, 0.912, 1.0, 0x9C8774, 6, False),
        ],
        warm=0.06 * (variant % 4),
    )


def rockfall(m, variant):
    # 塌方落石：新崩的碎块棱角更利，断面偏亮。
    stones(
        m,
        "塌方落石",
        [
            (-0.183, 0.045, 0.317, 0.455, 0.0, 0.302, 0x99694B, 8, False),
            (-0.151, 0.127, 0.283, 0.344, 0.302, 0.789, 0xC19E79, 8, True),
            (-0.056, 0.186, 0.159, 0.224, 0.789, 1.0, 0x9C8774, 6, False),
            (0.319, 0.193, 0.181, 0.269, 0.0, 0.498, 0x9C8774, 6, True),
            (0.311, 0.133, 0.143, 0.164, 0.498, 0.655, 0x80786D, 5, False),
            (0.266, -0.297, 0.177, 0.203, 0.0, 0.266, 0x72665C, 6, False),
            (-0.195, -0.295, 0.142, 0.078, 0.302, 0.449, 0x9C8774, 5, False),
        ],
        warm=0.05 * (variant % 3),
        edge_lift=1.2,
    )


def rubble_post(m, variant):
    # 乱石垒的哨位：三层干垒石块。
    stones(
        m,
        "乱石垒的哨位",
        [
            (-0.335, -0.021, 0.165, 0.451, 0.0, 0.409, 0x80786D, 6, False),
            (0.046, 0.0, 0.215, 0.5, 0.0, 0.409, 0x72665C, 6, False),
            (0.38, 0.094, 0.12, 0.385, 0.0, 0.409, 0x9C8774, 6, False),
            (-0.278, 0.031, 0.213, 0.467, 0.409, 0.727, 0x99694B, 6, False),
            (0.085, -0.085, 0.15, 0.392, 0.409, 0.727, 0x9C8774, 6, False),
            (0.35, 0.077, 0.117, 0.401, 0.409, 0.869, 0x80786D, 6, False),
            (-0.237, -0.061, 0.161, 0.336, 0.727, 1.0, 0xC19E79, 6, False),
            (0.052, 0.089, 0.117, 0.273, 0.727, 0.848, 0x72665C, 6, False),
        ],
        warm=0.05 * (variant % 3),
    )


def leafy(base, j, k=0, f=None):
    """叶丛：按段深浅交替，再乘一点随机。"""
    g = f[j % len(f)] if f is not None else 1.0
    return tone(base, (0.9 if (j + k) % 2 else 1.04) * g)


def shrub_ball(m, variant):
    # 灌木球：石沿土墩上一团修剪过的灌木，下半深、顶上亮，圆檐一圈叶梢锯齿。
    greens = ((0x5B7240, 0x758C48, 0x9AA857), (0x587042, 0x6E8A4C, 0x93AA5C), (0x617240, 0x7F8C45, 0xA6A853))[variant % 3]
    dark, mid, light = greens
    sx, sy, sz = SCALE["灌木球"]
    f = noise(m, 10, 0.07)
    # 石沿：八边形贴原件。
    th, r = rays(octagon(0, 0, 0.321 * sx, 0.321 * sz), np.zeros(2), 8, 0.0, 0.0, np.zeros(8), m.limit)
    m.loft([ring_at((0, 0), th, r, 0.0), ring_at((0, 0), th, r - 0.02, 0.16 * sy)], lambda k, j: tone(0x958573, 0.92 if j % 2 else 1.0), shade=[0.7, 0.95])
    m.cap(ring_at((0, 0), th, r - 0.02, 0.16 * sy), tone(0x6E5A44, 1.0), (0, 1, 0))
    # 深色裙脚：原件 0.16–0.33 那一圈，顶上被灌木团压住。
    th, r = rays(octagon(0, 0, 0.367 * sx, 0.381 * sz), np.zeros(2), 10, 0.0, 0.02, np.zeros(10), m.limit)
    m.loft(
        [ring_at((0, 0), th, r - 0.05, 0.16 * sy), ring_at((0, 0), th, r, 0.33 * sy)],
        lambda k, j: (tone(dark, 0.85 * f[j]), tone(dark, 1.0 * f[j])),
        shade=[0.5, 0.75],
    )
    body = octagon(0, 0, 0.5 * sx, 0.5 * sz)
    blob(
        m,
        body,
        0.33 * sy,
        0.695 * sy,
        10,
        lambda k, j: (tone(dark, 0.95 * f[j]), tone(mid, 0.95 * f[j])) if k == 0 else leafy(mid, j, 0, f),
        phase=m.rng.uniform(0, 2 * pi / 10),
        slack=0.03,
        jitter=0.03,
        bevel=(0.08, 0.07),
        mid=(0.3, 0.0),
        tuck=0.06,
        edge=lambda k, j: (tone(light, 0.92 * f[j]), tone(mid, 1.08 * f[j])),
        top=lambda k, j: leafy(mid, j, 1, f),
        shade=(0.6, 0.85, 1.0, 1.08),
    )
    for (cx, cz, rx, rz, y0, y1), n in (
        ((0.026, -0.024, 0.433, 0.41, 0.695, 0.904), 9),
        ((-0.116, -0.087, 0.223, 0.275, 0.904, 1.0), 7),
        ((0.232, 0.139, 0.156, 0.205, 0.904, 0.962), 6),
    ):
        blob(
            m,
            octagon(cx * sx, cz * sz, rx * sx, rz * sz),
            y0 * sy,
            y1 * sy,
            n,
            lambda k, j: leafy(mid, j, 0, f),
            phase=m.rng.uniform(0, 2 * pi),
            slack=0.03,
            jitter=0.03,
            bevel=(min(0.07, 0.25 * rx * sx), min(0.06, 0.4 * (y1 - y0) * sy)),
            edge=lambda k, j: (tone(light, 0.95 * f[j]), tone(mid, 1.12 * f[j])),
            top=lambda k, j: leafy(light, j, 0, f),
            shade=(0.72, 0.9, 1.0, 1.1),
            cap="center",
            crown=0.03,
        )


def hedge(m, variant):
    # 绿篱：修剪平整的一长条，五段高矮不一，顶沿磨圆；底下石沿、土缝收脚。
    sx, sy, sz = SCALE["绿篱"]
    greens = ((0x58703F, 0x748B47, 0x93A453), (0x55703F, 0x6E8B4A, 0x8EA759), (0x5E703D, 0x7C8A44, 0x9DA44F))[variant % 3]
    dark, mid, light = greens
    f = noise(m, 6, 0.06)
    L = 0.5 * sx
    # 石沿：截面沿 x 放样，底面不做。
    curb = [(-0.5, 0.0), (-0.5, 0.17), (-0.47, 0.209), (0.47, 0.209), (0.5, 0.17), (0.5, 0.0)]
    sec = lambda x, pts: np.array([(x, y, z) for z, y in pts])  # noqa: E731
    c0 = [(L * 0.0, 0.1, 0.0)]
    m.loft(
        [sec(-L, curb), sec(L, curb)],
        lambda k, j: tone(0xA89A84, 1.06) if j == 2 else tone(0x958573, 0.95),
        shade=[[0.75, 0.95, 1.05, 1.05, 0.95, 0.75]] * 2,
        axis=(1, 0, 0),
        centers=[(-L, 0.1, 0), (L, 0.1, 0)],
        closed=False,
    )
    for x, out in ((-L, (-1, 0, 0)), (L, (1, 0, 0))):
        m.poly(tone(0x958573, 0.9), sec(x, curb), out, [0.75, 0.95, 1.05, 1.05, 0.95, 0.75])
    # 篱身：原五段的 x 范围与高度；每段两端收腰、中间鼓满，段与段之间是竖直的台阶面。
    segs = [(-0.5, -0.3, 0.87, 0.457), (-0.3, -0.1, 0.946, 0.495), (-0.1, 0.1, 0.91, 0.457), (0.1, 0.3, 1.0, 0.495), (0.3, 0.5, 0.882, 0.457)]
    rings, centers = [], []

    def section(x, h, d, pinch, t1, t2):
        dd, hh = d - pinch, h - pinch * 0.8
        pts = [(-0.35, 0.22), (-0.4, 0.4), (-dd + 0.01, 0.44), (-dd, hh - 0.11), (-dd + 0.1, hh - t1)]
        pts += [(dd - 0.1, hh - t2), (dd, hh - 0.11), (dd - 0.01, 0.44), (0.4, 0.4), (0.35, 0.22)]
        return sec(x, pts)

    for i, (a, b, h, w) in enumerate(segs):
        h = h * sy - m.rng.uniform(0.0, 0.02)
        d = w * sz
        for x, pinch in ((a * sx, 0.045), ((a + b) / 2 * sx + m.rng.uniform(-0.1, 0.1), 0.0), (b * sx, 0.045)):
            t1, t2 = m.rng.uniform(0.0, 0.015, 2)
            rings.append(section(x, h, d, pinch, t1, t2))
            centers.append((x, 0.6, 0.0))
    shade_ring = [0.42, 0.55, 0.72, 0.98, 1.1, 1.1, 0.98, 0.72, 0.55, 0.42]

    def col(k, j):
        seg, part = k // 3, k % 3
        g = f[seg]
        if part == 2:
            # 台阶面
            return tone(mid, 0.96 * g)
        if j in (0, 1, 7, 8):
            return tone(dark, 0.9 * g)
        if j in (2, 6):
            return (tone(mid, (0.9 + 0.08 * part) * g), tone(mid, 1.04 * g))
        if j in (3, 5):
            return (tone(light, 0.94 * g), tone(mid, (1.1 - 0.08 * part) * g))
        return (tone(light, (1.0 - 0.06 * part) * g), tone(light, (0.92 + 0.06 * part) * g))

    # 两端收脚：土缝那一截比篱身短。
    for ring, sgn in ((rings[0], 1.0), (rings[-1], -1.0)):
        low = ring[:, 1] <= 0.4 + 1e-9
        ring[low, 0] += sgn * 0.13
    m.loft(rings, col, shade=[shade_ring] * len(rings), axis=(1, 0, 0), centers=centers, closed=False)
    for ring, out in ((rings[0], (-1, 0, 0)), (rings[-1], (1, 0, 0))):
        m.cap(ring, tone(mid, 0.9), out, shade_ring, center=ring.mean(0), center_shade=0.8)


def flower_bed(m, variant):
    # 花坛：石基红砖矮墙压一圈浅色压顶石（分块深浅），土上一溜矮灌木，五簇开花的花丛。
    sx, sy, sz = SCALE["花坛"]
    X, Z = 0.5 * sx, 0.5 * sz

    def rect(hx, hz, y, cut=0.0, per=2):
        # 带倒角的矩形环，长边按 per 等分（压顶石接缝）。
        pts = []
        for i in range(per + 1):
            pts.append((-hx + cut + (2 * hx - 2 * cut) * i / per, y, -hz))
        pts.append((hx, y, -hz + cut))
        pts.append((hx, y, hz - cut))
        for i in range(per + 1):
            pts.append((hx - cut - (2 * hx - 2 * cut) * i / per, y, hz))
        pts.append((-hx, y, hz - cut))
        pts.append((-hx, y, -hz + cut))
        return np.array(pts)

    cap = (0xD3BE9C, 0xCDB798, 0xD8C6A6)[variant % 3]
    brick = (0x9E5E40, 0x995D41, 0xA4653F)[variant % 3]
    jn = noise(m, 10, 0.05)
    r0, r1 = rect(0.472 * sx, 0.445 * sz, 0.0, 0.05), rect(0.472 * sx, 0.445 * sz, 0.128, 0.05)
    r2 = rect(0.487 * sx, 0.471 * sz, 0.429, 0.05)
    m.loft([r0, r1], tone(0x958573, 0.95), shade=[0.62, 0.8])
    m.loft([lift(r2, 0.128), r2], lambda k, j: tone(brick, (0.94 if j % 2 else 1.02) * jn[j]), shade=[0.7, 0.95])
    # 压顶石：外沿与顶面，按块深浅交替，内沿收到土面。
    o0, o1 = rect(X, Z, 0.429, 0.06), rect(X - 0.015, Z - 0.015, 0.528, 0.05)
    inner = rect(0.46 * sx, 0.4 * sz, 0.528, 0.06)
    m.loft([o0, o1], lambda k, j: tone(cap, 0.9 * jn[j]), shade=[0.8, 1.0])
    m.loft([o1, inner], lambda k, j: tone(cap, (1.04 if j % 2 else 0.95) * jn[j]), shade=1.08)
    m.cap(inner, tone(0x5E4A34, 1.0), (0, 1, 0), 0.85)
    # 矮灌木：原三块方垛沿 x 连成一溜，顶面高低起伏。
    f = noise(m, 3, 0.07)
    rings, centers = [], []
    for x in np.array([-0.441, -0.147, 0.147, 0.441]) * sx:
        h = 0.86 * sy - m.rng.uniform(0.0, 0.02)
        pts = [(-0.46, 0.528), (-0.51, 0.6), (-0.45, h), (0.45, h - m.rng.uniform(0.0, 0.015)), (0.51, 0.6), (0.46, 0.528)]
        rings.append(np.array([(x, y, z) for z, y in pts]))
        centers.append((x, 0.6, 0.0))
    green = 0x6E8545

    def col(k, j):
        g = f[k]
        if j == 2:
            return (tone(0x8A9C4E, 1.0 * g), tone(0x8A9C4E, 0.9 * g))
        return (tone(green, 0.88 * g), tone(green, 1.02 * g))

    shade_ring = [0.55, 0.8, 1.06, 1.06, 0.8, 0.55]
    m.loft(rings, col, shade=[shade_ring] * len(rings), axis=(1, 0, 0), centers=centers, closed=False)
    for ring, out in ((rings[0], (-1, 0, 0)), (rings[-1], (1, 0, 0))):
        m.poly(tone(green, 0.9), ring, out, shade_ring)
    # 花簇：叶托 + 五瓣花冠（花色与浅心相间）。
    flowers = [(-0.349, 0.12, 0.95, 0xE4AC5B), (-0.209, -0.166, 1.0, 0xE58D79), (-0.075, 0.107, 0.95, 0xF1DBB5), (0.126, -0.141, 1.0, 0xE58D79), (0.305, 0.124, 0.95, 0xE4AC5B)]
    palette = (0xE58D79, 0xE4AC5B, 0xF1DBB5, 0xD9675A, 0xE8C25A)
    for i, (cx, cz, top_y, color) in enumerate(flowers):
        petal = palette[(i + variant) % 5] if variant % 3 else color
        o = octagon(cx * sx, cz * sz, 0.058 * sx, 0.136 * sz)
        blob(
            m,
            o,
            0.86 * sy,
            top_y * sy,
            5,
            lambda k, j: tone(0x6A8444, 0.95 if j % 2 else 1.05),
            phase=m.rng.uniform(0, 2 * pi / 5),
            slack=0.02,
            jitter=0.0,
            bevel=(0.05, 0.03),
            edge=lambda k, j, c=petal: tone(c, 0.92),
            top=lambda k, j, c=petal: tone(c, 1.04 if j % 2 else 0.96),
            shade=(0.75, 0.9, 1.0, 1.0),
            cap="center",
            center_shade=1.3,
        )


def frond(m, base, angle, spine, width, colors, droop=0.25):
    """一片蕨叶：沿 angle 方向的中脊 spine=[(距离, 高度)]，左右各一条斜面成屋脊形，叶缘按对角拆成深浅两色。"""
    d = np.array([cos(angle), 0.0, sin(angle)])
    side = np.array([-sin(angle), 0.0, cos(angle)])
    b = np.array([base[0], 0.0, base[1]])
    mids = [b + d * r + np.array([0, y, 0]) for r, y in spine]
    k = len(mids)
    for s in (-1, 1):
        edge = [mids[i] + side * s * width[i] - np.array([0, droop * width[i], 0]) for i in range(k)]
        for i in range(k - 1):
            quad = [mids[i], mids[i + 1], edge[i + 1], edge[i]]
            out = np.array([0, 1.0, 0]) + side * s * 0.5
            light, dark = colors
            t = i / max(k - 2, 1)
            m.tri2((tone(light, 1.0 - 0.1 * t), tone(dark, 1.0 - 0.08 * t)), quad, out, [0.8 + 0.3 * (i > 0), 1.08, 0.92, 0.75 + 0.2 * (i > 0)])


def fern(m, variant):
    # 蕨丛：落叶土墩上一圈拱起又垂下的羽状叶，中间两根刚展开的嫩叶和一支卷头。
    sx, sy, sz = SCALE["蕨丛"]
    greens = ((0x8A9A4C, 0x627539), (0x94A04F, 0x6A783B), (0x82984F, 0x5E7740))[variant % 3]
    f = noise(m, 8, 0.06)
    blob(
        m,
        octagon(0, 0, 0.5 * sx, 0.5 * sz),
        0.0,
        0.32 * sy,
        8,
        lambda k, j: tone(0x5C5F38, 0.9 * f[j]) if j % 3 else tone(0x6B5A3A, f[j]),
        phase=m.rng.uniform(-0.1, 0.1),
        slack=0.02,
        jitter=0.03,
        bevel=(0.12, 0.08),
        tuck=0.05,
        edge=lambda k, j: tone(0x666B3C, f[j]),
        top=lambda k, j: tone(0x5E6236, (1.0 if j % 2 else 0.9) * f[j]),
        shade=(0.55, 0.8, 0.9, 1.0),
        cap="center",
        crown=0.04,
    )
    rot = m.rng.uniform(-0.08, 0.08)
    light, dark = greens
    # (角度, 长度, 拱顶高, 宽)：沿 ±x 的两片最高，其余贴着原叶团。
    for ang, length, peak, w in (
        (0.0, 0.92, 0.66, 0.16),
        (pi, 0.92, 0.66, 0.16),
        (0.66, 0.86, 0.5, 0.14),
        (2.48, 0.86, 0.5, 0.14),
        (3.74, 0.96, 0.49, 0.13),
        (4.12, 0.84, 0.48, 0.12),
        (5.31, 0.84, 0.49, 0.12),
        (5.66, 0.96, 0.5, 0.13),
        (pi / 2 + 0.2, 0.66, 0.46, 0.12),
        (3 * pi / 2 - 0.15, 0.66, 0.46, 0.12),
    ):
        a = ang + rot + m.rng.uniform(-0.06, 0.06)
        L = length * m.rng.uniform(0.95, 1.0)
        if peak > 0.6:
            a = ang + rot * 0.3 + m.rng.uniform(-0.04, 0.04)
            spine = [(0.06, 0.3), (0.3 * L, peak), (0.72 * L, peak - 0.015), (L, 0.5)]
        else:
            spine = [(0.06, 0.3), (0.3 * L, peak), (0.66 * L, peak - 0.02), (0.88 * L, 0.43), (L, 0.31)]
        frond(m, (0.0, 0.0), a, spine, [0.03, w, w * 0.8, w * 0.45, 0.02][: len(spine) - 1] + [0.02], (light, dark))
    # 嫩叶：沿 ±x 立起的细叶，顶上回卷。
    for s in (-1, 1):
        a = (0.0 if s > 0 else pi) + rot * 0.5
        frond(m, (0.0, 0.0), a, [(0.05, 0.33), (0.2, 0.72), (0.34, 0.79), (0.44, 0.7)], [0.02, 0.05, 0.045, 0.02], (0xA6A55A, 0x8E9450), droop=0.2)
    # 卷头：一支细茎。
    c = np.array([0.03, 0.0, 0.01])
    pts = lambda y, r: [c + (r * cos(t), y, r * sin(t)) for t in (0.3, 0.3 + pi / 2, 0.3 + pi, 0.3 + 1.5 * pi)]  # noqa: E731
    m.loft([pts(0.3, 0.03), pts(0.96, 0.022)], tone(0xB08A4E, 1.0), shade=[0.8, 1.05])
    m.cap(pts(0.96, 0.022), tone(0xC79A55, 1.0), (0, 1, 0), 1.1, center=c + (0, 0.99, 0))


def trunk(m, levels, color, dark, n=7, roots=0.0, collar=None):
    """树干：levels=[(高度, 半径)]，按段深浅交替成树皮纵纹；roots>0 时底圈交替外放成板根。
    collar 给根颈（第一段）换深色；顶上封口，免得从上面看进空心。"""
    ph = m.rng.uniform(0, 2 * pi / n)
    th = ph + 2 * pi * np.arange(n) / n
    rings = []
    for i, (y, r) in enumerate(levels):
        rr = np.full(n, r)
        if i == 0 and roots:
            rr = rr - roots * (np.arange(n) % 2)
        rings.append(ring_at((0.0, 0.0), th, rr, y))
    f = noise(m, n, 0.08)

    def col(k, j):
        if k == 0 and collar is not None:
            return tone(collar, (0.9 if j % 2 else 1.0) * f[j])
        return tone(dark if j % 2 else color, f[j])

    m.loft(rings, col, shade=[0.65] + [0.95] * (len(rings) - 2) + [0.85])
    m.cap(rings[-1], tone(dark, 0.9), (0, 1, 0), 0.8)


def limb(m, a, b, r, color):
    """四棱枝：a→b，两端不封（埋进树干、树冠）。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = b - a
    d /= np.linalg.norm(d)
    u = np.cross(d, [0.0, 0.0, 1.0]) if abs(d[2]) < 0.9 else np.cross(d, [1.0, 0.0, 0.0])
    u /= np.linalg.norm(u)
    v = np.cross(d, u)
    ring = lambda p, rr: [p + rr * (cos(t) * u + sin(t) * v) for t in (0.4, 0.4 + pi / 2, 0.4 + pi, 0.4 + 1.5 * pi)]  # noqa: E731
    m.loft([ring(a, r), ring(b, r * 0.75)], lambda k, j: tone(color, 0.85 if j % 2 else 1.0), shade=[0.8, 0.95], axis=d)


def canopy(m, outline, y0, y1, apex, n, colors, notch=0.1, tuck=0.12, f=None):
    """一团树冠：原八棱柱（y0–y1）加锥顶（到 apex）。腰圈与锥面隔点内收成叶团起伏，底下深、顶上亮。"""
    dark, mid, light = colors
    c = outline.mean(0)
    if n == len(outline):
        # 射线对准原轮廓顶点：树冠外沿正好落在原轮廓上。
        d = outline - c
        th = np.arctan2(d[:, 1], d[:, 0])
        r = np.array([clamp(c, t, v + 0.02 - j, m.limit) for t, v, j in zip(th, np.linalg.norm(d, axis=1), m.rng.uniform(0, 0.03, n))])
    else:
        th, r = rays(outline, c, n, m.rng.uniform(-0.08, 0.08), 0.02, m.rng.uniform(0, 0.03, n), m.limit)
    alt = np.arange(n) % 2
    ax, ay, az = apex
    rings = [ring_at(c, th, r - tuck, y0), ring_at(c, th, r - notch * alt, (y0 + y1) / 2), ring_at(c, th, r, y1)]
    for t, k in ((0.38, 0.6), (0.72, 0.27)):
        cc = c * (1 - t) + np.array([ax, az]) * t
        rings.append(ring_at(cc, th, r * k * (1 - 0.25 * alt), y1 + (ay - y1) * t))
    f = f if f is not None else noise(m, n, 0.07)

    def col(k, j):
        if k == 0:
            return tone(dark, f[j])
        if k == 1:
            return (tone(dark, 1.05 * f[j]), tone(mid, 0.9 * f[j]))
        if k == 2:
            return (tone(mid, f[j]), tone(light, 0.92 * f[j]))
        return (tone(light, 1.02 * f[j]), tone(mid, 1.08 * f[j]))

    m.loft(rings, col, shade=[0.55, 0.78, 0.95, 1.06, 1.12])
    m.cap(rings[-1], lambda j: tone(light, (1.1 if j % 2 else 1.0) * f[j]), (0, 1, 0), 1.12, center=np.array(apex), center_shade=1.15)


def lacquer_tree(m, variant):
    # 野漆树：板根粗干、三根斜枝托四团树冠；秋色按 variant 有青有红。
    sx, sy, sz = SCALE["野漆树"]
    trunk(m, [(0.0, 0.45), (1.17, 0.38), (1.3, 0.36), (4.32, 0.3)], 0x80553C, 0x694833, roots=0.1, collar=0x514238)
    bark = 0x704A33
    # 分杈处鼓起的两处树瘤：贴原件的两块横档，环取矩形四角与四边中点。
    for (x0, x1, z0, z1), (y0, y1) in (((-0.45, 0.306, -0.374, 0.068), (4.33, 4.66)), ((-0.39, 0.446, -0.135, 0.396), (5.04, 5.4))):
        c = np.array([(x0 + x1) / 2, (z0 + z1) / 2])
        rect = np.array([(x0, z0), (c[0], z0), (x1, z0), (x1, c[1]), (x1, z1), (c[0], z1), (x0, z1), (x0, c[1])])
        h = y1 - y0

        def kr(k, y):
            q = c + (rect - c) * k
            return np.stack([q[:, 0], np.full(8, y), q[:, 1]], -1)

        m.loft(
            [kr(0.62, y0), kr(0.97, y0 + 0.2 * h), kr(0.97, y0 + 0.8 * h), kr(0.6, y1)],
            lambda k, j: tone(0x56392A if j % 2 else bark, 0.95 if k == 1 else 1.0),
            shade=[0.75, 0.92, 1.0, 1.05],
        )
    # 分杈以上的一截主干。
    th7 = m.rng.uniform(0, 2 * pi / 7) + 2 * pi * np.arange(7) / 7
    c = np.array([0.045, -0.027])
    rs = [ring_at(c, th7, np.full(7, 0.17), 4.64), ring_at(c, th7, np.full(7, 0.15), 5.2)]
    m.loft(rs, lambda k, j: tone(0x56392A if j % 2 else bark, 1.0), shade=[0.85, 0.95])
    limb(m, (-0.3, 4.45, -0.24), (-0.35, 5.75, -0.27), 0.11, bark)
    limb(m, (0.3, 5.2, 0.2), (0.36, 6.3, 0.26), 0.1, bark)
    limb(m, (-0.28, 5.2, 0.3), (-0.29, 7.2, 0.3), 0.1, bark)
    autumn = variant % 4
    green = (0x41603A, 0x5E7F42, 0x86A04E)
    olive = (0x58603A, 0x7E8540, 0xA9A955)
    ochre = (0x7A6A33, 0xB08A3E, 0xD6B058)
    rust = (0x7E3E2A, 0xB25A35, 0xD98845)
    sets = {
        0: (green, ochre, green, olive),
        1: (green, rust, olive, green),
        2: (olive, rust, ochre, rust),
        3: (green, green, olive, green),
    }[autumn]
    A = np.array([(-1.360, -0.390), (-1.108, -0.832), (-0.500, -1.015), (0.108, -0.832), (0.360, -0.390), (0.108, 0.052), (-0.500, 0.235), (-1.108, 0.052)]) * (sx, sz)
    B = np.array([(0.019, -0.103), (0.500, -0.295), (0.981, -0.103), (1.180, 0.360), (0.981, 0.823), (0.500, 1.015), (0.019, 0.823), (-0.180, 0.360)]) * (sx, sz)
    canopy(m, A, 0.615 * sy, 0.658 * sy, (-0.5 * sx, 0.754 * sy, -0.39 * sz), 8, sets[0])
    canopy(m, B, 0.685 * sy, 0.735 * sy, (0.5 * sx, 0.78 * sy, 0.36 * sz), 8, sets[1])
    C = octagon(-0.165 * sx, 0.07 * sz, 1.04 * sx, 0.89 * sz)
    D = np.array([(-1.147, -0.512), (-0.260, -0.875), (0.627, -0.512), (0.847, 0.305), (0.233, 0.959), (-0.752, 0.959), (-1.367, 0.305)]) * (sx, sz)
    # 上两团：C 是矮柱，D 是七边锥，连成一顶。
    f = noise(m, 8, 0.07)
    dark, mid, light = sets[2]
    c = C.mean(0)
    d = C - c
    th = np.arctan2(d[:, 1], d[:, 0])
    r = np.array([clamp(c, t, v + 0.02 - j, m.limit) for t, v, j in zip(th, np.linalg.norm(d, axis=1), m.rng.uniform(0, 0.03, 8))])
    alt = np.arange(8) % 2
    rc = [ring_at(c, th, r - 0.06, 0.791 * sy), ring_at(c, th, r - 0.1 * alt, 0.824 * sy), ring_at(c, th, r - 0.02, 0.857 * sy)]
    m.loft(rc, lambda k, j: tone(dark, f[j]) if k == 0 else (tone(mid, 0.95 * f[j]), tone(light, 0.9 * f[j])), shade=[0.6, 0.85, 1.0])
    canopy(m, D, 0.857 * sy, 0.857 * sy + 0.02, (-0.26 * sx, sy, 0.09 * sz), 7, sets[3], tuck=0.0, notch=0.0)


def fir_tree(m, variant):
    # 老杉树：直干，三层下垂的杉枝；层沿隔点压低成枝梢，层面按对角深浅相间。
    sx, sy, sz = SCALE["老杉树"]
    trunk(m, [(0.0, 0.45), (1.26, 0.38), (1.4, 0.36), (4.3, 0.33)], 0x98603E, 0x80523A, roots=0.08, collar=0x694833)
    tiers = [
        ([(-0.907, -0.745), (0.0, -1.195), (0.907, -0.745), (1.131, 0.266), (0.503, 1.077), (-0.503, 1.077), (-1.131, 0.266)], 0.46, 0.685, (0.0, 0.0)),
        ([(-0.762, -0.685), (0.035, -1.050), (0.833, -0.685), (1.029, 0.136), (0.478, 0.794), (-0.408, 0.794), (-0.959, 0.136)], 0.61, 0.832, (0.035, -0.08)),
        ([(-0.619, -0.442), (-0.040, -0.745), (0.539, -0.442), (0.681, 0.239), (0.281, 0.785), (-0.361, 0.785), (-0.761, 0.239)], 0.745, 1.0, (-0.04, 0.06)),
    ]
    warm = (0.0, 0.12, 0.22)[variant % 3]
    tier_shades = [
        tuple(mix(c, 0x7A7A3E, warm) for c in cs)
        for cs in ((0x2E5040, 0x3D6646, 0x5A8250), (0x3F6342, 0x52784A, 0x6F9152), (0x587A46, 0x6E914E, 0x8DA858))
    ]
    f = noise(m, 8, 0.07)
    for i, (pts, y0, y1, (ax, az)) in enumerate(tiers):
        o = np.array(pts) * (sx, sz)
        c = np.array([ax * sx, az * sz])
        # 射线对准原七边锥底的顶点，层沿梢头正好落在原轮廓上。
        n = len(o)
        d = o - c
        th = np.arctan2(d[:, 1], d[:, 0])
        r = np.array([clamp(c, t, v + 0.02 - j, m.limit) for t, v, j in zip(th, np.linalg.norm(d, axis=1), m.rng.uniform(0, 0.02, n))])
        alt = np.arange(n) % 2
        Y0, Y1 = y0 * sy, y1 * sy
        h = Y1 - Y0
        dark, mid, light = tier_shades[i]
        # 层沿：枝梢点贴原锥底，相间的点抬高、按锥面收进成缺口。
        lift_ = 0.07
        hem = ring_at(c, th, r - r * lift_ / h * alt, Y0 + lift_ * alt)
        r1 = ring_at(c, th, r * 0.63 * (1 - 0.05 * alt), Y0 + 0.4 * h)
        r2 = ring_at(c, th, r * 0.28, Y0 + 0.74 * h)

        def col(k, j, dark=dark, mid=mid, light=light):
            if k == 0:
                return (tone(dark, 1.05 * f[j]), tone(mid, 0.95 * f[j]))
            return (tone(mid, 1.05 * f[j]), tone(light, 0.92 * f[j]))

        m.loft([hem, r1, r2], col, shade=[0.75, 1.0, 1.1])
        m.cap(r2, lambda j: tone(light, (1.06 if j % 2 else 0.95) * f[j]), (0, 1, 0), 1.1, center=np.array([c[0], Y1, c[1]]), center_shade=1.15)


# ---- 人造物 ----


def xsec(x, pts, zc=0.0):
    return np.array([(x, y, zc + z) for z, y in pts], float)


def zsec(z, pts, xc=0.0):
    return np.array([(xc + u, y, z) for u, y in pts], float)


def beam(m, axis, ts, sections, color, shade=1.0, base=0.0, closed=False, cap=None, cap_shade=1.0, fan=False, cap_center_shade=None):
    """沿 x（或 z）放样一根料：ts 递增，sections 为各位置的截面 [(横向, 高)]；cap 给两端封口色。"""
    make = xsec if axis == "x" else zsec
    a = np.array((1.0, 0.0, 0.0) if axis == "x" else (0.0, 0.0, 1.0))
    rings = [make(t, sec, base) for t, sec in zip(ts, sections)]
    m.loft(rings, color, shade=shade, axis=a, centers=[r.mean(0) for r in rings], closed=closed)
    if cap is not None:
        for ring, sgn in ((rings[0], -1.0), (rings[-1], 1.0)):
            c = cap(sgn) if callable(cap) and not isinstance(cap, np.ndarray) else cap
            m.cap(ring, c, a * sgn, cap_shade, center=ring.mean(0) if fan else None, center_shade=cap_center_shade)
    return rings


def bag_sec(w, y0, y1, pinch=0.0):
    """沙袋横截面：底边略收、腰鼓、顶沿圆。pinch 为接缝处收腰量。"""
    h = y1 - y0
    w2, t = w - pinch, y1 - pinch * 0.8
    return [(-w2 + 0.04, y0), (-w2, y0 + 0.45 * h), (-w2 + 0.1, t - 0.015), (w2 - 0.1, t), (w2, y0 + 0.45 * h), (w2 - 0.04, y0)]


BAG_SHADE = np.array([0.64, 0.92, 1.08, 1.1, 0.92, 0.64])


def bag_course(m, xs, y0, y1, w, zc, colors, pinch=0.07):
    """一排顺长摆的沙袋：xs 为袋与袋的分界（含两端），接缝收腰，袋中鼓满，接缝压暗。"""
    ts, secs, shades = [], [], []
    last = len(xs) - 2
    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        if i == 0:
            ts.append(a)
            secs.append(bag_sec(w, y0, y1, pinch * 1.15))
            shades.append(BAG_SHADE * 0.9)
        ts.append((a + b) / 2 + m.rng.uniform(-0.06, 0.06) * (b - a))
        secs.append(bag_sec(w - m.rng.uniform(0.0, 0.02), y0, y1 - m.rng.uniform(0.0, 0.02)))
        shades.append(BAG_SHADE)
        ts.append(b)
        secs.append(bag_sec(w, y0, y1, pinch * (1.15 if i == last else 1.0)))
        shades.append(BAG_SHADE * 0.9)
    f = noise(m, len(xs), 0.05)

    def col(k, j):
        c = colors[(k // 2) % len(colors)]
        g = f[k // 2]
        if j in (0, 4):
            return tone(c, 0.88 * g)
        if j in (1, 3):
            return (tone(c, 0.95 * g), tone(c, 1.03 * g))
        return (tone(c, 1.06 * g), tone(c, 0.97 * g))

    beam(m, "x", ts, secs, col, shade=shades, base=zc, cap=lambda sgn: tone(colors[0 if sgn < 0 else last % len(colors)], 0.9), cap_shade=0.8, fan=True)


def sack(m, outline, y0, y1, color, strap=None, bevel=(0.1, 0.07)):
    """压在上面的一只沙袋：八边形贴原件，腰下收、顶沿圆、顶面微鼓；strap 为捆带盒 (x0, x1, z0, z1, 顶)。"""
    f = noise(m, 8, 0.05)
    blob(
        m,
        outline,
        y0,
        y1,
        8,
        lambda k, j: (tone(color, 0.9 * f[j]), tone(color, 0.98 * f[j])),
        phase=0.0,
        slack=0.02,
        jitter=0.0,
        bevel=bevel,
        tuck=0.05,
        edge=lambda k, j: (tone(color, 1.06 * f[j]), tone(color, 0.98 * f[j])),
        top=lambda k, j: tone(color, (1.08 if j % 2 else 1.0) * f[j]),
        shade=(0.6, 0.9, 1.0, 1.08),
        cap="center",
        crown=0.04,
    )
    if strap is not None:
        x0, x1, z0, z1, top = strap
        m.box(x0, x1, y1 - bevel[1] - 0.03, top, z0, z1, tone(0x75583A, 1.0), shade=1.0, side_shade=(0.75, 0.95))


def sandbag_wall(m, variant):
    # 沙袋掩体：两层错缝的顺长沙袋，顶上横压三只扎了捆带的沙袋。帆布色深浅相间。
    canvas = (0xA37D54, 0xBA8D5B, 0xD3AC78)
    base = (0x8E785F, 0xA37D54, 0xBA8D5B)
    r = variant % 3
    bag_course(m, [-1.5, -0.534, 0.492, 1.5], 0.0, 0.41, 0.458, 0.0, base[r:] + base[:r])
    bag_course(m, [-1.479, -0.978, 0.036, 1.014, 1.479], 0.41, 0.8, 0.5, 0.0, canvas[r:] + canvas[:r] + canvas[r:r + 1])
    for (cx, cz, rx, rz, y1, color), (x0, x1, z0, z1, top) in (
        ((-0.951, 0.023, 0.519, 0.425, 1.132, 0xBA8D5B), (-1.026, -0.951, -0.357, 0.403, 1.158)),
        ((0.096, -0.033, 0.525, 0.457, 1.146, 0xA37D54), (0.099, 0.168, -0.438, 0.372, 1.19)),
        ((1.056, 0.076, 0.438, 0.405, 1.086, 0xD3AC78), (1.008, 1.092, -0.282, 0.434, 1.12)),
    ):
        o = octagon(cx, cz, rx, rz)
        # 捆带只压在袋顶平处。
        z0, z1 = max(z0, cz - rz + 0.12), min(z1, cz + rz - 0.12)
        sack(m, o, 0.8, y1, color, (x0, x1, z0, z1, top))


def sentry_sandbags(m, variant):
    # 巡逻哨位沙袋：U 形底座，两头各码两只高袋成垛，中间压两只军绿袋，垛顶顺长捆带。
    bag_course(m, [-1.5, -0.5, 0.5, 1.5], 0.0, 0.43, 0.313, -0.187, (0x8E785F, 0xA37D54, 0x8E785F)[variant % 2 :] + (0xA37D54,))
    for xs in ([-1.5, -0.8], [0.8, 1.5]):
        bag_course(m, xs, 0.0, 0.43, 0.187, 0.313, (0xA37D54,), pinch=0.035)
    for sgn, (lo, hi) in ((-1, (0xBA8D5B, 0xD3AC78)), (1, (0x8E785F, 0xBA8D5B))):
        sack(m, octagon(sgn * 1.119, 0.024, 0.381, 0.463), 0.43, 0.836, lo, bevel=(0.08, 0.06))
        x0, x1 = sorted((sgn * 0.864, sgn * 1.434))
        sack(m, octagon(sgn * 1.149, 0.062, 0.318, 0.423), 0.836, 1.152, hi, (x0, x1, 0.025, 0.099, 1.2), bevel=(0.08, 0.06))
    bag_course(m, [-0.738, -0.147, 0.738], 0.43, 0.836, 0.331, -0.169, (0x898562, 0xA39B77), pinch=0.06)
    sack(m, octagon(0.036, -0.183, 0.522, 0.286), 0.836, 0.948, 0x99936C, bevel=(0.08, 0.045))


def culvert(m, variant):
    # 预制涵管：方涵管身、承口加厚一圈；外棱磨亮，侧面下半截水渍，管里越深越暗，底上积泥。
    base = (0xBEBBAD, 0xC4BFAF, 0xB8B5A8)[variant % 3]
    light, stain = 0xD5CFC1, 0x9C978A
    f = noise(m, 6, 0.04)
    wl = 0.55 + m.rng.uniform(-0.12, 0.12)
    body = [(-0.93, 0.0), (-0.93, wl), (-0.93, 1.82), (-0.82, 1.93), (0.82, 1.93), (0.93, 1.82), (0.93, wl), (0.93, 0.0)]
    collar = [(-1.0, 0.0), (-1.0, wl), (-1.0, 1.88), (-0.88, 2.0), (0.88, 2.0), (1.0, 1.88), (1.0, wl), (1.0, 0.0)]
    bev = [(-0.96, 0.0), (-0.96, wl), (-0.96, 1.85), (-0.85, 1.96), (0.85, 1.96), (0.96, 1.85), (0.96, wl), (0.96, 0.0)]
    inner = [(-0.76, 0.24), (-0.76, 1.6), (-0.62, 1.76), (0.62, 1.76), (0.76, 1.6), (0.76, 0.24)]
    sh = [0.62, 0.8, 0.95, 1.08, 1.08, 0.95, 0.8, 0.62]
    xm = 0.3 + m.rng.uniform(-0.25, 0.25)

    def col(k, j):
        if k == 0:
            return tone(light, 1.0)
        if k == 2:
            return tone(base, 0.9)
        c = mix(base, light, 0.25) if k == 1 else base
        g = f[k]
        if j in (2, 4):
            return tone(light, 1.02 * g)
        if j == 3:
            return (tone(c, 1.04 * g), tone(c, 0.97 * g))
        if j in (0, 6):
            # 下截水渍：一深一浅两片成斜向流痕
            return (tone(stain, 0.9 * g), tone(stain, 1.02 * g)) if (k + variant) % 2 else (tone(stain, 1.02 * g), tone(stain, 0.9 * g))
        return tone(c, (0.97 if k % 2 else 1.0) * g)

    beam(m, "x", [-1.5, -1.46, -0.96, -0.96, xm, 1.5], [bev, collar, collar, body, body, body], col, shade=[sh] * 6)
    xi = m.rng.uniform(-0.4, 0.4)
    inn = [xsec(x, inner) for x in (1.5, xi, -1.5)]
    silt = (0x6B6650, 0x726A52, 0x66654F)[variant % 3]
    m.loft(
        inn,
        lambda k, j: tone(silt, 1.0) if j == 5 else (tone(0x8E8A7E, 1.0), tone(0x85817A, 1.0)),
        shade=[0.9, 0.36, 0.9],
        axis=(1, 0, 0),
        centers=[r.mean(0) for r in inn],
        closed=True,
    )
    for x, outer, sgn in ((1.5, body, 1.0), (-1.5, bev, -1.0)):
        o = xsec(x, [q for idx, q in enumerate(outer) if idx not in (1, 6)])
        i = xsec(x, inner)
        es = [0.62, 0.95, 1.08, 1.08, 0.95, 0.62]
        for k in range(5):
            m.poly(tone(light, 0.97 if k % 2 else 1.0), [o[k], o[k + 1], i[k + 1], i[k]], (sgn, 0, 0), [es[k], es[k + 1], 0.85, 0.85])
        m.poly(tone(light, 0.94), [o[5], o[0], i[0], i[5]], (sgn, 0, 0), [0.62, 0.62, 0.8, 0.8])
    m.box(0.969, 1.101, 1.9, 1.97, -0.57, 0.57, tone(0x857B6D, 1.0), shade=1.0, side_shade=(0.8, 0.95))


def curb_stack(m, variant):
    # 路缘石垛：两根垫木上码两层，上层三条带斜面的路缘石，两道钢带捆着。
    stone = (0xB1AA9C, 0xBAB2A2, 0xA8A294)[variant % 3]
    light, dark = 0xD5CFC1, 0x857B6D
    for x0, x1 in ((-1.08, -0.84), (0.84, 1.08)):
        m.box(x0, x1, 0.0, 0.146, -0.5, 0.5, tone(0x514238, 1.0), shade=0.9, side_shade=(0.6, 0.85))
    f = noise(m, 5, 0.05)

    def stone_sec(za, zb, y0, y1, slope, flip):
        if flip:
            pts = [(za + 0.01, y0), (za, y1 - 0.02), (za + 0.02, y1), (zb - slope, y1), (zb, y1 - slope * 1.2), (zb - 0.01, y0)]
        else:
            pts = [(za + 0.01, y0), (za, y1 - slope * 1.2), (za + slope, y1), (zb - 0.02, y1), (zb, y1 - 0.02), (zb - 0.01, y0)]
        return pts

    sh = [0.6, 0.92, 1.05, 1.08, 0.92, 0.6]
    layers = [((-0.47, 0.0), (0.0, 0.47)), ((-0.48, -0.16), (-0.16, 0.16), (0.16, 0.48))]
    for li, (bands, (y0, y1), (xa, xb)) in enumerate(zip(layers, ((0.136, 0.44), (0.44, 0.728)), ((-1.5, 1.5), (-1.44, 1.44)))):
        for i, (za, zb) in enumerate(bands):
            g = f[li * 2 + i]
            c = mix(stone, dark, 0.45) if li == 0 else stone
            sec = stone_sec(za, zb, y0, y1, 0.07 if li else 0.03, (i + variant) % 2 == 0)
            a, b = xa + m.rng.uniform(0.0, 0.04), xb - m.rng.uniform(0.0, 0.04)

            def col(k, j, c=c, g=g):
                if j == 2 or j == 3:
                    return (tone(light if li else c, 1.0 * g), tone(c, 1.04 * g))
                if j in (1, 4) and li:
                    return tone(mix(c, light, 0.5), g)
                return (tone(c, 0.94 * g), tone(c, 0.88 * g))

            beam(m, "x", [a, b], [sec, sec], col, shade=[sh, sh], cap=tone(c, 0.86 * g), cap_shade=0.85)
    for x0, x1 in ((-1.014, -0.906), (0.906, 1.014)):
        m.box(x0, x1, 0.32, 0.745, -0.492, 0.492, tone(0x425957, 1.0), shade=1.1, side_shade=(0.75, 1.0))


def tire_stack(m, variant):
    # 废轮胎垛：三只错开摞着的旧轮胎，胎面斜纹，胎侧落灰，顶上一只露钢圈、孔里黑。
    rubber = (0x3E3A35, 0x423E38, 0x3A3733)[variant % 3]
    dust = mix(rubber, 0x8E7A5A, 0.12)
    tires = [((0.0, 0.0), 0.8, 0.0, 0.396), ((0.056, -0.016), 0.736, 0.396, 0.792), ((-0.024, 0.024), 0.776, 0.792, 1.128)]
    n = 10
    for i, ((cx, cz), R, y0, y1) in enumerate(tires):
        c = np.array([cx, cz])
        th, r = rays(octagon(cx, cz, R, R), c, n, m.rng.uniform(0, 2 * pi / n), 0.02, np.zeros(n), m.limit)
        h = y1 - y0
        rings = [ring_at(c, th, r - 0.05, y0), ring_at(c, th, r, y0 + 0.5 * h), ring_at(c, th, r - 0.035, y1)]

        def col(k, j):
            if k == 0:
                return (tone(rubber, 0.85), tone(rubber, 1.0)) if j % 2 else (tone(rubber, 1.0), tone(rubber, 0.85))
            if k == 1:
                return (tone(rubber, 1.08), tone(rubber, 0.92)) if j % 2 else (tone(rubber, 0.92), tone(rubber, 1.08))
            return (tone(dust, 1.0), tone(dust, 0.92)) if j % 2 else tone(dust, 0.96)

        if i < 2:
            rings.append(ring_at(c, th, r * 0.55, y1 + 0.012))
            m.loft(rings, col, shade=[0.55, 0.95, 1.05, 0.9])
            continue
        rings += [ring_at(c, th, r * 0.66, y1 + 0.03), ring_at(c, th, r * 0.58, y1 + 0.04)]

        def col2(k, j):
            if k == 3:
                return tone(0x857B6D, 1.04 if j % 2 else 0.94)
            return col(k, j)

        m.loft(rings, col2, shade=[0.55, 0.95, 1.05, 1.1, 1.12])
        # 钢圈里面是黑孔：环往下收，外法线朝孔心。
        hole = [ring_at(c, th, r * 0.58, y1 + 0.04), ring_at(c, th, r * 0.5, y1 - 0.2)]
        m.loft(hole, tone(0x2E2B28, 1.0), shade=[0.8, 0.4])
        m.cap(hole[-1], tone(0x2A2724, 1.0), (0, 1, 0), 0.4)


def log_sec(r, y0, y1, flat=0.3, foot=0.72):
    """原木截面（底敞开）：r 为半宽，foot 为着地那条边的半宽比例。"""
    h = y1 - y0
    return [(-foot * r, y0), (-r, y0 + 0.32 * h), (-0.85 * r, y0 + 0.74 * h), (-flat * r, y1), (flat * r, y1), (0.85 * r, y0 + 0.74 * h), (r, y0 + 0.32 * h), (foot * r, y0)]


LOG_SHADE = [0.55, 0.85, 1.0, 1.1, 1.1, 1.0, 0.85, 0.55]


def log_beam(m, x0, x1, zc, r, y0, y1, bark, end, f, peel=None, ends=((0.0, 0.85), (0.07, 1.0)), foot=0.72):
    """一根原木：两端按 ends=[(离端距离, 截面缩放)] 收成小一圈的锯口，锯口浅色、中心深；树皮按段纵纹深浅。"""
    full = log_sec(r, y0, y1, foot=foot)
    cy = y0 + 0.45 * (y1 - y0)

    def scaled(k):
        return [(z * k, cy + (y - cy) * k) for z, y in full]

    xm = (x0 + x1) / 2 + m.rng.uniform(-0.2, 0.2) * (x1 - x0)
    head = [(x0 + d, scaled(k)) for d, k in ends]
    tail = [(x1 - d, scaled(k)) for d, k in reversed(ends)]
    mid = [(xm, [(z * 0.97, y) for z, y in full])]
    seq = head + mid + tail
    ts, secs = [t for t, _ in seq], [sec for _, sec in seq]
    nb = len(ends) - 1
    last = len(seq) - 2

    def col(k, j):
        if k < nb or k > last - nb:
            if nb > 1 and (k == 0 or k == last):
                return tone(mix(end, bark, 0.35), 0.9 if j % 2 else 0.98)
            return tone(bark, 0.8 if j % 2 else 0.88)
        g = f[(k + j) % len(f)]
        if peel is not None and k == nb + peel - 1 and j == 3:
            return (tone(mix(0xC98D50, bark, 0.3), g), tone(mix(0xC98D50, bark, 0.45), g))
        return tone(bark, (0.9 if j % 2 else 1.04) * g)

    beam(m, "x", ts, secs, col, shade=[LOG_SHADE] * len(ts), base=zc, cap=tone(end, 1.0), cap_shade=1.0, fan=True, cap_center_shade=0.72)


def fallen_log(m, variant):
    # 倒木：一根顺地躺着的原木，树皮纵纹，两头锯口浅黄、年轮心深，一段剥了皮，顶上一截断枝。
    bark = (0x694833, 0x6E4A33, 0x5E4434)[variant % 3]
    f = noise(m, 8, 0.07)
    log_beam(m, -3.5, 3.5, 0.0, 0.4, 0.0, 0.645, bark, 0xE6B975, f, peel=1 if variant % 2 else 2, ends=((0.0, 0.72), (0.17, 0.76), (0.21, 1.0)), foot=0.58)
    c = np.array([1.82, 0.072])
    th = 0.3 + 2 * pi * np.arange(6) / 6
    rings = [ring_at(c, th, np.full(6, 0.14), 0.56), ring_at(c, th, np.full(6, 0.1), 0.8)]
    m.loft(rings, lambda k, j: tone(bark, 0.9 if j % 2 else 1.0), shade=[0.8, 1.0])
    m.cap(rings[-1], tone(0xC98D50, 1.0), (0, 1, 0), 1.1)


def log_barricade(m, variant):
    # 倒木拒马：两根并排原木压在两道枕木上，横木卡住，顶上再压一根，绳子捆扎。
    barks = ((0x825236, 0x92613D), (0x7A4E34, 0x8A5C3B), (0x86553A, 0x94633F))[variant % 3]
    hewn = 0x5E4434
    for x0, x1 in ((-1.176, -0.783), (0.783, 1.176)):
        m.box(x0, x1, 0.0, 0.26, -0.5, 0.5, tone(hewn, 1.0), shade=1.0, side_shade=(0.6, 0.9), top=tone(mix(hewn, 0x9A7450, 0.35), 1.0))
    f = noise(m, 8, 0.07)
    for (z0, z1), bark in zip(((-0.351, -0.047), (0.047, 0.351)), barks):
        log_beam(m, -1.479, 1.479, (z0 + z1) / 2, (z1 - z0) / 2, 0.253, 0.575, bark, 0xD69E62, f, ends=((0.0, 0.86), (0.07, 1.0)))
    for x0, x1 in ((-0.368 * 3, -0.278 * 3), (0.278 * 3, 0.368 * 3)):
        m.box(x0, x1, 0.56, 0.83, -0.467, 0.467, tone(hewn, 1.0), shade=1.05, side_shade=(0.7, 0.95), top=tone(mix(hewn, 0x9A7450, 0.3), 1.0))
    log_beam(m, -1.5, 1.5, 0.0, 0.159, 0.83, 1.102, barks[0], 0xD69E62, f, peel=2 if variant % 2 else None, ends=((0.0, 0.85), (0.075, 1.0)))
    m.box(-0.684, -0.486, 1.08, 1.2, -0.101, 0.101, tone(hewn, 1.0), shade=1.05, side_shade=(0.75, 0.95))
    m.box(0.336, 0.888, 1.08, 1.159, 0.01, 0.074, tone(0xCB914C, 1.0), shade=1.1, side_shade=(0.8, 1.0))


def bamboo_fence(m, variant):
    # 竹篱段：三根竹桩、两道竹横杆，十三片削尖的竹片高低错落；竹色深浅相间。
    sticks = (0xB68046, 0xE3B669, 0xCDA15C)
    r0 = variant % 3
    post = 0x885535
    for xc in (-2.385, 0.0, 2.385):
        c = np.array([xc, 0.069])
        th = 2 * pi * np.arange(6) / 6
        rr = np.array([0.095, 0.088, 0.088, 0.095, 0.088, 0.088])
        cut = 1.2 - 0.06 * (1 + np.cos(th)) / 2
        r0_, r1_, r2_ = ring_at(c, th, rr, 0.0), ring_at(c, th, rr * 0.96, 0.58), ring_at(c, th, rr * 0.94, 0.0)
        r2_[:, 1] = cut
        m.loft([r0_, r1_, r2_], lambda k, j: (tone(post, 0.92), tone(post, 1.02)) if k else tone(post, 0.9 if j % 2 else 1.0), shade=[0.6, 0.95, 1.05])
        m.cap(r2_, tone(0xD9A867, 1.0), (0.3, 1, 0), 1.1)
    for y0, y1 in ((0.216, 0.318), (0.828, 0.93)):
        cy, hz = (y0 + y1) / 2, 0.048
        sec = [(-0.06 + 0.0, cy), (-0.06 + hz, y1), (-0.06 + 2 * hz, cy), (-0.06 + hz, y0)]
        sec = [(z - 0.0, y) for z, y in sec]
        beam(m, "x", [-2.5, 2.5], [sec, sec], lambda k, j: tone(0xC98D50, (1.06, 0.92, 0.78, 0.9)[j]), shade=1.0, closed=True, cap=tone(0xD9A867, 0.95))
    heights = (0.84, 0.945, 0.875, 0.98, 0.91, 0.84, 0.945, 0.875, 0.98, 0.91, 0.84, 0.945, 0.875)
    for i, h in enumerate(heights):
        xc = -2.34 + 0.39 * i
        x0, x1 = xc - 0.08 + 0.006, xc + 0.08 - 0.006
        top = h * 1.2 - m.rng.uniform(0.0, 0.03)
        y0 = 0.114
        c = sticks[(i + r0) % 3]
        tip = top - 0.07
        for z, out in ((-0.15, (0, 0, -1)), (-0.108, (0, 0, 1))):
            m.poly(tone(c, 1.0 if out[2] < 0 else 0.92), [(x0, y0, z), (x1, y0, z), (x1, tip, z), (xc, top, z), (x0, tip, z)], out, [0.75, 0.75, 1.0, 1.08, 1.0])
        for x, out in ((x0, (-1, 0, 0)), (x1, (1, 0, 0))):
            m.poly(tone(c, 0.8), [(x, y0, -0.15), (x, y0, -0.108), (x, tip, -0.108), (x, tip, -0.15)], out, [0.7, 0.7, 0.95, 0.95])
        for xa, out in ((x0, (-0.07, 0.16, 0)), (x1, (0.07, 0.16, 0))):
            m.poly(tone(mix(c, 0xF2D58C, 0.3), 1.0), [(xa, tip, -0.15), (xa, tip, -0.108), (xc, top, -0.108), (xc, top, -0.15)], out, 1.1)


def cage(m, variant):
    # 空兽笼：深绿铁框、浅灰栏杆（锈迹斜纹），顶上两道横杆加木提手，笼底铺着干草。
    frame = (0x33423F, 0x38453F, 0x2F3E3C)[variant % 3]
    bar = 0x91A5A0
    rust = 0x9A6B4A
    X, Z = 1.0, 0.75
    m.box(-X, X, 0.0, 0.15, -Z, Z, tone(frame, 1.0), shade=1.0, side_shade=(0.6, 0.85), top=tone(mix(frame, 0x6B6350, 0.3), 1.0))
    # 顶框：外沿、顶面、内沿。
    def rect(hx, hz, y):
        return np.array([(-hx, y, -hz), (hx, y, -hz), (hx, y, hz), (-hx, y, hz)])
    m.loft([rect(X, Z, 1.335), rect(X, Z, 1.5)], tone(frame, 1.0), shade=[0.8, 1.0])
    m.loft([rect(X, Z, 1.5), rect(X - 0.1, Z - 0.1, 1.5)], lambda k, j: tone(frame, 1.15 if j % 2 else 1.08), shade=1.05)
    m.loft([rect(X - 0.1, Z - 0.1, 1.5), rect(X - 0.1, Z - 0.1, 1.335)], tone(frame, 0.75), shade=[0.9, 0.7])
    # 四角立柱。
    e = 0.004
    for sx_ in (-1, 1):
        for sz_ in (-1, 1):
            xa, xb = sorted((sx_ * (X - e), sx_ * (X - 0.08)))
            za, zb = sorted((sz_ * (Z - e), sz_ * (Z - 0.08)))
            m.box(xa, xb, 0.15, 1.335, za, zb, tone(frame, 1.0), shade=1.0, skip=("-y", "+y"), side_shade=(0.7, 1.0))

    def rod(p0, p1, r, color, axis):
        # 菱形截面细杆（竖直或沿 z）；两端埋进框里不封口。
        p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
        if axis == "y":
            ring = lambda p: [p + (r, 0, 0), p + (0, 0, r), p + (-r, 0, 0), p + (0, 0, -r)]  # noqa: E731
            a = (0, 1, 0)
        else:
            ring = lambda p: [p + (0, -r, 0), p + (r, 0, 0), p + (0, r, 0), p + (-r, 0, 0)]  # noqa: E731
            a = (0, 0, 1)
        rs = [np.array(ring(p0)), np.array(ring(p1))]
        rusty = m.rng.random() < 0.5
        m.loft(rs, lambda k, j: (tone(rust, 0.9), tone(color, 1.0)) if rusty and j % 2 else tone(color, (1.05, 0.95, 0.85, 0.95)[j]), shade=[0.8, 1.05], axis=a, centers=[p0, p1])

    for x in (-0.475, 0.0, 0.475):
        for z in (-Z + 0.05, Z - 0.05):
            rod((x, 0.15, z), (x, 1.335, z), 0.05, bar, "y")
    for z in (-0.233, 0.233):
        for x in (-X + 0.05, X - 0.05):
            rod((x, 0.15, z), (x, 1.335, z), 0.05, bar, "y")
    for x in (-0.31, 0.31):
        rod((x, 1.39, -Z + 0.1), (x, 1.39, Z - 0.1), 0.05, bar, "z")
    m.box(-0.36, 0.36, 1.43, 1.5, -0.09, 0.09, tone(0xCA9051, 1.0), shade=1.1, side_shade=(0.8, 1.0))
    # 干草：笼底一摊。
    c = np.array([m.rng.uniform(-0.2, 0.2), m.rng.uniform(-0.1, 0.1)])
    th, r = rays(np.array([(-0.8, -0.55), (0.8, -0.55), (0.8, 0.55), (-0.8, 0.55)]), c, 8, m.rng.uniform(0, pi / 4), 0.0, m.rng.uniform(0.15, 0.4, 8), m.limit)
    straw = (0x9C8450, 0x917B4C, 0xA58C55)[variant % 3]
    rings = [ring_at(c, th, r, 0.15), ring_at(c, th, r * 0.55, 0.185)]
    m.loft(rings, lambda k, j: (tone(straw, 0.8), tone(straw, 0.92)), shade=[0.65, 0.85])
    m.cap(rings[-1], lambda j: tone(straw, 1.0 if j % 2 else 0.88), (0, 1, 0), 0.9, center=np.array([c[0], 0.2, c[1]]), center_shade=0.95)


def wheel(m, c, r, hw, sgn, n, tread, hub, rim=None, hub_r=0.0, hub_out=0.0, spoke=None):
    """绕 z 轴的轮子：c 为轮心（米），hw 半宽，sgn 外侧朝向。外侧轮辋一圈 + 辐条扇，内侧单扇封住。"""
    cx, cy, cz = c
    th = -pi / 2 + 2 * pi * np.arange(n) / n

    def ring(rr, z):
        return np.stack([cx + rr * np.cos(th), cy + rr * np.sin(th), np.full(n, z)], -1)

    zi, zo = cz - sgn * hw, cz + sgn * hw
    za, zb = sorted((zi, zo))
    lit = 0.7 + 0.35 * (np.sin(th) + 1) / 2
    m.loft(
        [ring(r, za), ring(r, zb)],
        lambda k, j: (tone(tread, 0.9), tone(tread, 1.0)) if j % 2 else (tone(tread, 1.0), tone(tread, 0.84)),
        shade=[lit, lit],
        axis=(0, 0, 1),
        centers=[(cx, cy, za), (cx, cy, zb)],
    )
    a = (0.0, 0.0, float(sgn))
    if rim is not None:
        m.loft([ring(r, zo), ring(r * 0.72, zo)], lambda k, j: tone(rim, 1.0 if j % 2 else 0.92), shade=[lit, lit], axis=a, centers=[(cx, cy, zo)] * 2)
        inner_r = r * 0.72
    else:
        inner_r = r
    sp = spoke if spoke is not None else hub
    m.cap(ring(inner_r, zo), lambda j: tone(sp, 1.0) if j % 2 else tone(sp, 0.62), a, lit, center=np.array([cx, cy, zo]), center_shade=1.0)
    if hub_r:
        k = 6
        t6 = 2 * pi * np.arange(k) / k

        def hring(rr, z):
            return np.stack([cx + rr * np.cos(t6), cy + rr * np.sin(t6), np.full(k, z)], -1)

        h0, h1 = hring(hub_r, zo), hring(hub_r * 0.8, zo + sgn * hub_out)
        m.loft([h0, h1], tone(hub, 0.9), shade=[0.85, 1.0], axis=a, centers=[(cx, cy, zo), (cx, cy, zo + sgn * hub_out)])
        m.cap(h1, tone(hub, 1.1), a, 1.1)
    m.poly(tone(tread, 0.7), ring(r, zi)[::-1], (0, 0, -sgn), 0.6)


def ox_cart(m, variant, loot=False):
    # 牛车：两只辐条大木轮，木板车斗，车辕伸到前头的轭木；车上一垛草捆（贵重货换成两只木箱）。
    wood, dark = (0xA56840, 0x744831), (0x8E5A36, 0x6A4430)
    wood, dark = ((0xA56840, 0x744831), (0x9C6440, 0x70462F), (0xAA6C42, 0x7A4A33))[variant % 3]
    for sgn in (-1, 1):
        wheel(m, (-0.8, 0.408, sgn * 0.54), 0.408, 0.08, sgn, 12, 0x403B35, 0xAD713E, rim=0x5A4535, hub_r=0.1, hub_out=0.05, spoke=0xAD713E)
    m.box(-0.85, -0.75, 0.36, 0.46, -0.46, 0.46, tone(dark, 0.9), skip=("-y", "+y", "-z", "+z"), side_shade=(0.6, 0.8))
    m.box(-0.088, 0.088, 0.0, 0.83, -0.184, 0.184, tone(dark, 1.0), skip=("-y", "+y"), side_shade=(0.55, 0.85))

    def rect(x0, x1, hz, y):
        return np.array([(x0, y, -hz), (x1, y, -hz), (x1, y, hz), (x0, y, hz)])

    X0, X1, HZ = -2.0, 0.416, 0.744
    f = noise(m, 4, 0.05)
    m.loft(
        [rect(X0, X1, HZ, 0.816), rect(X0, X1, HZ, 1.04), rect(X0, X1, HZ, 1.264)],
        lambda k, j: (tone(dark, 0.95 * f[j]), tone(dark, 1.05 * f[j])) if k == 0 else (tone(wood, 0.9 * f[j]), tone(wood, 1.0 * f[j])),
        shade=[0.6, 0.85, 1.0],
    )
    w = 0.1
    m.loft([rect(X0, X1, HZ, 1.264), rect(X0 + w, X1 - w, HZ - w, 1.264)], lambda k, j: tone(mix(wood, 0xC98D50, 0.4), 1.0 if j % 2 else 0.94), shade=1.08)
    m.loft([rect(X0 + w, X1 - w, HZ - w, 1.264), rect(X0 + w, X1 - w, HZ - w, 0.99)], tone(dark, 0.8), shade=[0.85, 0.6])
    m.cap(rect(X0 + w, X1 - w, HZ - w, 0.99), tone(0xA56840, 0.9), (0, 1, 0), 0.7)
    for za, zb in ((-0.506, -0.37), (0.37, 0.506)):
        m.box(0.416, 1.83, 0.816, 0.944, za, zb, tone(0xC98D50, 1.0), shade=1.08, side_shade=(0.7, 0.95))
    m.box(1.816, 2.0, 0.816, 0.976, -0.8, 0.8, tone(0x885535, 1.0), shade=1.08, side_shade=(0.7, 0.95))
    if not loot:
        hay = (0xD9A44E, 0xD0A050, 0xDDAA58)[variant % 3]
        sec = bag_sec(0.576, 0.95, 1.488)
        end = bag_sec(0.576, 0.95, 1.488, 0.08)
        g = noise(m, 4, 0.05)
        beam(
            m,
            "x",
            [-1.74, -1.55, -0.76 + m.rng.uniform(-0.15, 0.15), 0.03, 0.22],
            [end, sec, sec, sec, end],
            lambda k, j: (tone(hay, 1.05 * g[k]), tone(hay, 0.9 * g[k])) if j in (1, 2, 3) else (tone(hay, 0.85 * g[k]), tone(hay, 0.95 * g[k])),
            shade=[BAG_SHADE] * 5,
            cap=tone(mix(hay, 0x9A6B3A, 0.25), 1.0),
            cap_shade=0.85,
            fan=True,
        )
        for x0, x1 in ((-1.412, -1.26), (-0.26, -0.108)):
            m.box(x0, x1, 1.36, 1.53, -0.598, 0.598, tone(0x885535, 1.0), shade=1.05, side_shade=(0.75, 0.95))
    else:
        crate = 0xB07A45
        for x0, x1 in ((-1.74, -0.8), (-0.72, 0.22)):
            m.box(x0, x1, 0.95, 1.46, -0.56, 0.56, tone(crate, 1.0), shade=1.1, side_shade=(0.7, 0.95), top=tone(mix(crate, 0xE8C27A, 0.3), 1.0))
        for x0, x1 in ((-1.412, -1.26), (-0.26, -0.108)):
            m.box(x0, x1, 1.36, 1.5, -0.59, 0.59, tone(0x5A4A3A, 1.0), shade=1.05, side_shade=(0.75, 0.95))


def ore_cart(m, variant, loot=False):
    # 料车：四只小铁轮、深色钢底盘、木框上一只敞口料斗；斗沿磨亮，斗里一堆料（贵重货堆得更高、带金块）。
    for sx_ in (-1, 1):
        for sz_ in (-1, 1):
            wheel(m, (sx_ * 0.62, 0.192, sz_ * 0.48), 0.192, 0.12, sz_, 10, 0x423E38, 0xC98D50, spoke=0x6B5A48)
    for x0, x1 in ((-0.66, -0.58), (0.58, 0.66)):
        m.box(x0, x1, 0.15, 0.23, -0.36, 0.36, tone(0x33423F, 0.9), skip=("-y", "-z", "+z"), side_shade=(0.6, 0.8))
    m.box(-1.0, 1.0, 0.384, 0.516, -0.54, 0.54, tone(0x33423F, 1.0), shade=1.05, side_shade=(0.6, 0.85))
    m.box(-0.84, 0.84, 0.516, 0.735, -0.48, 0.48, tone(0x995D41, 1.0), skip=("-y", "+y"), side_shade=(0.65, 0.9))
    tub = ((0xC98D50, 0xD17941), (0xC48650, 0xCC7442), (0xCF9254, 0xD47E45))[variant % 3]

    def octrect(hx, hz, y, ch=0.05):
        return np.array([(-hx + ch, y, -hz), (hx - ch, y, -hz), (hx, y, -hz + ch), (hx, y, hz - ch), (hx - ch, y, hz), (-hx + ch, y, hz), (-hx, y, hz - ch), (-hx, y, -hz + ch)])

    f = noise(m, 8, 0.05)
    iron = 0x514238

    def wall(k, j):
        if j % 2:
            return tone(iron, 1.0)
        c = tub[k % 2]
        return (tone(c, 0.95 * f[j]), tone(c, 1.03 * f[j]))

    m.loft([octrect(0.96, 0.56, 0.735), octrect(1.0, 0.6, 0.96), octrect(1.0, 0.6, 1.2)], wall, shade=[0.62, 0.9, 1.0])
    m.loft([octrect(1.0, 0.6, 1.2), octrect(0.86, 0.48, 1.2, 0.04)], lambda k, j: tone(mix(tub[1], 0xF0B070, 0.3), 1.0 if j % 2 else 0.94), shade=1.1)
    floor = 0.84
    m.loft([octrect(0.86, 0.48, 1.2, 0.04), octrect(0.86, 0.48, floor, 0.04)], tone(iron, 0.85), shade=[0.8, 0.5])
    # 斗里的料堆。
    pile = (0x5A5048, 0x6A5D4E, 0x4E4844)[variant % 3]
    nug = 0xF0C860 if loot else mix(pile, 0x9A8A70, 0.4)
    peak = 1.02 if not loot else 1.16
    c = np.array([m.rng.uniform(-0.2, 0.2), m.rng.uniform(-0.08, 0.08)])
    base = octrect(0.86, 0.48, floor, 0.04)
    midr = base.copy()
    k = m.rng.uniform(0.5, 0.72, 8)
    midr[:, [0, 2]] = c + (base[:, [0, 2]] - c) * k[:, None]
    midr[:, 1] = floor + (peak - floor) * m.rng.uniform(0.45, 0.75, 8)
    ore = pile if not loot else 0x6A5D4E
    m.loft([base, midr], lambda k_, j: (tone(ore, 0.8), tone(ore, 1.0)) if j % 2 else (tone(ore, 1.0), tone(nug if loot else ore, 0.9)), shade=[0.6, 0.92])
    nug = 0xF0C860 if loot else mix(pile, 0x9A8A70, 0.4)
    m.cap(midr, lambda j: tone(nug, 1.1) if j % 3 == 0 else tone(ore, 1.0 if j % 2 else 0.88), (0, 1, 0), 1.0, center=np.array([c[0], peak, c[1]]), center_shade=1.1)


@lru_cache(None)
def model_a(kind, variant, loot=False):
    # 只有牛车、料车有可搜刮版本；别的类传 loot 也按普通件出，保证同一 variant 结果唯一。
    loot = bool(loot) and kind in LOOT
    seed = [zlib.crc32(kind.encode()), variant, int(loot)]
    m = Mesh(kind, seed)
    BUILD[kind](m, variant) if kind not in LOOT else BUILD[kind](m, variant, loot)
    return m.finish(kind)


BUILD = {
    "草垛": haystack,
    "长苔的大石头": mossy_boulder,
    "山岩": mountain_rock,
    "塌方落石": rockfall,
    "乱石垒的哨位": rubble_post,
    "灌木球": shrub_ball,
    "绿篱": hedge,
    "花坛": flower_bed,
    "蕨丛": fern,
    "野漆树": lacquer_tree,
    "老杉树": fir_tree,
    "沙袋掩体": sandbag_wall,
    "巡逻哨位沙袋": sentry_sandbags,
    "预制涵管": culvert,
    "路缘石垛": curb_stack,
    "废轮胎垛": tire_stack,
    "倒木": fallen_log,
    "倒木拒马": log_barricade,
    "竹篱段": bamboo_fence,
    "空兽笼": cage,
    "牛车": ox_cart,
    "料车": ore_cart,
}
LOOT = {"牛车", "料车"}
PARTS_A = {k: (FACES[k], np.arange(FACES[k])) for k in BUILD}
