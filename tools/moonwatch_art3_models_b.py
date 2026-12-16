"""望月川第三批美术 B 组：22 类散布物件的程序化低多边形精模。

几何按米写（物件底面中心为原点，x、z 为水平，y 向上），最后除以该类的实例缩放回到原型局部单位盒，
y 平移 −0.5，与 moonwatch_art_models.model 的返回约定一致：(N,3,3) 坐标与 (N,3,3) 线性颜色。
原型由 docs/design/moonwatch-dam/proto/outer-props-*.mjs 的 box / round / wheel 拼成；精模沿用同一组尺寸
（单位盒坐标乘缩放），只在原件以内收边、倒角、分件，所以各高度带的外包与原件一致。
颜色按 sRGB 选，经 rgb() 转线性；每个顶点另带明暗：部件自身的上亮下暗、缝里压暗，最后统一叠一层
贴地压暗（与 moonwatch_art3_shade 同一曲线）。俯视相机看不到的朝下面（法线低于水平 35° 以下）不建。
"""

import zlib
from functools import lru_cache
from math import cos, pi, sin, sqrt

import numpy as np

from moonwatch_art_models import Surface, rgb

# 每类实例缩放（米）：原型局部单位盒乘以它就是游戏里的尺寸。同类实例只差千分之几到百分之三，按最常见值建模。
SCALE = {
    "柴火垛": (2.0, 1.5, 1.0),
    "树桩": (0.9, 0.6, 0.9),
    "竹篱菜畦": (3.0, 1.15, 2.0),
    "油桶垒的掩体": (2.5, 1.1, 1.0),
    "石桌石凳": (1.5, 0.8, 1.5),
    "托盘摞": (1.2, 1.1, 1.2),
    "废钢丝绳卷": (1.5, 0.9, 1.5),
    "自行车": (1.8, 1.0, 0.5),
    "打谷机": (2.0, 1.5, 1.5),
    "原木拒马": (3.0, 1.2, 1.0),
    "碎石袋矮墙": (3.0, 0.9, 0.8),
    "野杜鹃丛": (2.0, 1.1, 2.0),
    "鸡笼": (1.2, 0.8, 0.8),
    "竹编粮囤": (0.9, 1.5, 0.9),
    "禁猎告示牌": (1.5, 2.0, 0.3),
    "竹篓摞": (1.0, 1.2, 1.0),
    "翻在灰里的料车": (2.0, 1.0, 1.2),
    "晒菜竹匾架": (2.4, 1.05, 1.2),
    "晾网架": (4.0, 2.0, 0.3),
    "水缸": (1.0, 1.0, 1.0),
    "砖垛": (2.0, 1.2, 1.0),
    "渔具篓": (0.8, 0.7, 0.8),
}
# 原型面数。全部整件重做：删去全部原面。
FACES = {
    "柴火垛": 444,
    "树桩": 128,
    "竹篱菜畦": 980,
    "油桶垒的掩体": 324,
    "石桌石凳": 252,
    "托盘摞": 204,
    "废钢丝绳卷": 192,
    "自行车": 600,
    "打谷机": 288,
    "原木拒马": 280,
    "碎石袋矮墙": 220,
    "野杜鹃丛": 416,
    "鸡笼": 336,
    "竹编粮囤": 352,
    "禁猎告示牌": 420,
    "竹篓摞": 224,
    "翻在灰里的料车": 456,
    "晒菜竹匾架": 408,
    "晾网架": 276,
    "水缸": 160,
    "砖垛": 180,
    "渔具篓": 204,
}
GROUND_LOW = 0.78  # 贴地处的明度
GROUND_REACH = 1.3  # 渐变高度上限（米）；矮件按自身高度的 0.6 倍收
HIDDEN_Y = -0.6  # 法线 y 分量低于它的面，俯角 ≥ 50° 的相机看不到


def lin(c):
    return rgb(c) if isinstance(c, (int, np.integer)) else np.asarray(c, float)


def mix(a, b, t):
    return lin(a) * (1.0 - t) + lin(b) * t


def tone(c, k):
    return lin(c) * k


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


class Mesh(Surface):
    """在 Surface 的数据布局上按米建面。poly 自行扇形三角化，按外法线提示定绕序；朝下看不见的面直接丢掉。"""

    def __init__(self, kind, seed):
        super().__init__()
        self.kind = kind
        self.scale = np.asarray(SCALE[kind], float)
        self.rng = np.random.default_rng(seed)

    def poly(self, color, pts, out, shade=1.0, keep_down=False):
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
                tri, b, n = tri[::-1], b[::-1], -n
            if n[1] / length < HIDDEN_Y and not keep_down:
                continue
            self.xyz.append(tri)
            self.shades.append(b)
            self.colors.append(c)

    def quad(self, color, pts, out, shade=1.0):
        """四边形；color 为二元组时按对角线拆成两片分别上色（锯齿边、斜纹、半片锈）。"""
        q = np.asarray(pts, float)
        s = np.broadcast_to(np.asarray(shade, float), (4,))
        if isinstance(color, tuple) and len(color) == 2 and not isinstance(color[0], float):
            self.poly(color[0], q[[0, 1, 2]], out, s[[0, 1, 2]])
            self.poly(color[1], q[[0, 2, 3]], out, s[[0, 2, 3]])
        else:
            self.poly(color, q, out, s)

    def loft(self, rings, color, shade=1.0, axis=(0.0, 1.0, 0.0), centers=None, skip=None, flip=False):
        """相邻截面环连成四边形带。外法线由剖面走向推出：半径变大朝外、沿轴走高朝侧面。

        color: 常量、按带的列表，或 f(k, j) → 颜色 / (颜色, 颜色)。shade: 常量、按环的列表（标量或按点），
        或 f(k, j) → 环 k 第 j 点的明暗。skip: f(k, j) → True 时不建这一格。
        """
        a = unit(axis)
        rings = [np.asarray(r, float) for r in rings]
        n = len(rings[0])
        cs = [np.asarray(c, float) for c in centers] if centers is not None else [r.mean(0) for r in rings]

        def rad(p, c):
            d = p - c
            return np.linalg.norm(d - a * (d @ a))

        for k in range(len(rings) - 1):
            A, B, ca, cb = rings[k], rings[k + 1], cs[k], cs[k + 1]
            for j in range(n):
                if skip is not None and skip(k, j):
                    continue
                j2 = (j + 1) % n
                quad = np.array([A[j], A[j2], B[j2], B[j]])
                mid = (ca + cb) / 2
                q = quad.mean(0) - mid
                radial = q - a * (q @ a)
                norm = np.linalg.norm(radial)
                radial = radial / norm if norm > 1e-12 else radial
                dr = (rad(B[j], cb) + rad(B[j2], cb) - rad(A[j], ca) - rad(A[j2], ca)) / 2
                dh = ((B[j] + B[j2] - A[j] - A[j2]) / 2) @ a
                out = radial * dh - a * dr
                if flip:
                    out = -out
                if callable(color):
                    col = color(k, j)
                elif isinstance(color, list):
                    col = color[k]
                else:
                    col = color
                if callable(shade):
                    s = [shade(k, j), shade(k, j2), shade(k + 1, j2), shade(k + 1, j)]
                elif isinstance(shade, (list, tuple)):
                    sa, sb = shade[k], shade[k + 1]
                    sa = sa if np.ndim(sa) else [sa] * n
                    sb = sb if np.ndim(sb) else [sb] * n
                    s = [sa[j], sa[j2], sb[j2], sb[j]]
                else:
                    s = shade
                self.quad(col, quad, out, s)

    def disk(self, ring, center, axis, levels, fan, shade=1.0):
        """环 ring 朝 center 收拢的端面：levels 为 [(t, 沿轴抬高, 颜色, 明暗)]，t 从 0（外环）到 <1；
        fan 为 (沿轴抬高, 颜色, 中心明暗) 时用中心扇形收口，为 ("vertex", 颜色) 时用顶点扇形。
        颜色可为 f(j)。外法线为 axis。"""
        a = unit(axis)
        ring = np.asarray(ring, float)
        center = np.asarray(center, float)
        n = len(ring)
        prev, ps = ring, np.broadcast_to(np.asarray(shade, float), (n,))
        for t, dh, color, s in levels:
            cur = center + (ring - center) * (1.0 - t) + a * dh
            cs = np.broadcast_to(np.asarray(s, float), (n,))
            for j in range(n):
                j2 = (j + 1) % n
                col = color(j) if callable(color) else color
                self.quad(col, [prev[j], prev[j2], cur[j2], cur[j]], a, [ps[j], ps[j2], cs[j2], cs[j]])
            prev, ps = cur, cs
        if fan[0] == "vertex":
            self.poly(fan[1], prev, a, ps)
            return
        dh, color, cshade = fan
        tip = center + a * dh
        for j in range(n):
            j2 = (j + 1) % n
            col = color(j) if callable(color) else color
            self.poly(col, [tip, prev[j], prev[j2]], a, [cshade, ps[j], ps[j2]])

    def finish(self):
        xyz = np.array(self.xyz)
        shades = np.array(self.shades)
        reach = min(GROUND_REACH, 0.6 * self.scale[1])
        t = np.clip(xyz[:, :, 1] / reach, 0.0, 1.0)
        shades = shades * (GROUND_LOW + (1.0 - GROUND_LOW) * t * t * (3 - 2 * t))
        xyz = xyz / self.scale
        xyz[:, :, 1] -= 0.5
        assert ((xyz >= -0.5 - 1e-6) & (xyz <= 0.5 + 1e-6)).all(), (
            self.kind,
            xyz.reshape(-1, 3).min(0),
            xyz.reshape(-1, 3).max(0),
        )
        assert len(np.unique(np.round(xyz.mean(1), 7), axis=0)) == len(xyz), self.kind
        colors = np.array(self.colors)[:, None, :] * shades[:, :, None]
        return xyz, colors


# ---- 截面与部件 ----


def ngon(c, r, n, phase, y):
    """水平 n 边形（顶点在 phase + 2πk/n），c=(x,z)，r 为标量或 (rx, rz)。"""
    rx, rz = (r, r) if np.ndim(r) == 0 else r
    th = phase + 2 * pi * np.arange(n) / n
    return np.stack([c[0] + rx * np.cos(th), np.full(n, float(y)), c[1] + rz * np.sin(th)], -1)


def rect(x0, x1, z0, z1, y):
    return np.array([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], float)


def frame(axis, up=(0.0, 1.0, 0.0)):
    a = unit(axis)
    u = np.cross(up, a)
    if np.linalg.norm(u) < 1e-6:
        u = np.cross((1.0, 0.0, 0.0), a)
    u = unit(u)
    return a, u, np.cross(a, u)


def tube_ring(p, a, u, v, r, n, phase):
    ru, rv = (r, r) if np.ndim(r) == 0 else r
    th = phase + 2 * pi * np.arange(n) / n
    return np.asarray(p, float) + np.outer(ru * np.cos(th), u) + np.outer(rv * np.sin(th), v)


def column(m, c, r, n, levels, color, shade=None, phase=0.0, skip=None):
    """竖直多棱柱：levels 为 [(y, dr)]，每环是半径 r+dr 的 n 边形。返回各环。"""
    rx, rz = (r, r) if np.ndim(r) == 0 else r
    rings = [ngon(c, (max(rx + dr, 0.005), max(rz + dr, 0.005)), n, phase, y) for y, dr in levels]
    m.loft(rings, color, shade=shade if shade is not None else 1.0, skip=skip)
    return rings


def block(m, x0, x1, y0, y1, z0, z1, color, top=None, bevel=0.0, bevel_color=None, shade=(0.82, 1.0),
          top_shade=1.08, skip=None, top_fn=None):
    """轴对齐方块，不建底面。color 为常量或 f(j)（j=0 −z、1 +x、2 +z、3 −x）；bevel 为顶沿倒角宽（米）；top=False 不建顶面。"""
    lo, hi = shade
    rings = [rect(x0, x1, z0, z1, y0), rect(x0, x1, z0, z1, y1 - bevel)]
    shades = [lo, hi]
    if bevel:
        rings.append(rect(x0 + bevel, x1 - bevel, z0 + bevel, z1 - bevel, y1))
        shades.append(top_shade)
    ec = bevel_color if bevel_color is not None else color

    def col(k, j):
        c = color if k == 0 else ec
        return c(j) if callable(c) else c

    m.loft(rings, col, shade=shades, skip=(lambda k, j: j in skip) if skip else None)
    t = top if top is not None else (bevel_color if bevel_color is not None else color)
    if top_fn is not None:
        top_fn(rings[-1])
    elif t is not False:
        m.poly(t(0) if callable(t) else t, rings[-1], (0, 1, 0), top_shade)
    return rings[-1]


def beam(m, p0, p1, w, h, color, up=(0.0, 1.0, 0.0), caps=(True, True), cap_color=None, shade=None, bevel=0.0,
         skip=()):
    """任意方向的方木：截面宽 w（沿 u）、高 h（沿 v），从 p0 到 p1。color 为常量或 f(j)（j=0 −v 底、1 +u、2 +v 顶、3 −u）。"""
    a, u, v = frame(np.subtract(p1, p0), up)
    hw, hh = w / 2, h / 2
    corners = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]

    def ring(p):
        return np.array([np.asarray(p, float) + cu * u + cv * v for cu, cv in corners])

    A, B = ring(p0), ring(p1)
    for j in range(4):
        if j in skip:
            continue
        j2 = (j + 1) % 4
        mid = (A[j] + A[j2]) / 2 - np.asarray(p0, float)
        col = color(j) if callable(color) else color
        s = shade(j) if callable(shade) else (shade if shade is not None else 1.0)
        m.quad(col, [A[j], A[j2], B[j2], B[j]], mid, s)
    cc = cap_color if cap_color is not None else (color(0) if callable(color) else color)
    if caps[0]:
        m.poly(cc, A, -a)
    if caps[1]:
        m.poly(cc, B, a)
    return A, B


def rod(m, p0, p1, r, n, color, phase=0.0, up=(0.0, 1.0, 0.0), shade=None, skip=None):
    """沿任意轴的 n 棱柱（不封端），返回两端环与轴向标架。color 为常量或 f(j)。"""
    a, u, v = frame(np.subtract(p1, p0), up)
    A = tube_ring(p0, a, u, v, r, n, phase)
    B = tube_ring(p1, a, u, v, r, n, phase)
    col = (lambda k, j: color(j)) if callable(color) else color
    m.loft([A, B], col, shade=shade if shade is not None else 1.0, axis=a, centers=[p0, p1], skip=skip)
    return A, B, (a, u, v)


def end_grain(m, ring, center, axis, bark, wood, heart, rim=0.16, shade=1.0, pith=0.78):
    """原木端面：树皮一圈 + 中心扇形（芯部压暗，读成年轮的明暗渐变）。"""
    m.disk(ring, center, axis, [(rim, 0.0, bark, shade)], (0.0, wood if heart is None else heart, pith), shade)


def jitter(m, n, amp):
    return 1.0 + m.rng.uniform(-amp, amp, n)


def pick(m, options):
    return options[int(m.rng.integers(len(options)))]


# ---- 各类 ----

BARK, BARK_DARK, BARK_LIGHT = 0x93603F, 0x77492F, 0xB0804F
CUT, SAP, HEART, PITH = 0xEEC27F, 0xE4B06B, 0xD39553, 0xAE6E3E
GREY_END = 0xC9AE86
MOSS, LICHEN = 0x7F8C45, 0xA7A574


def woodpile(m, variant):
    """柴火垛：两根枕木托起 4/3/2 三层短料，端面有树皮圈与芯部暗心，侧面树皮分条、偶见剥皮露白。"""
    rise_u = 0.32 * sqrt(3) / 2
    base = (1.0 - 0.32 - 2 * rise_u) * 1.5
    sleeper, sleeper_top = 0x5E4636, 0x7A604A
    for zc in (-0.31, 0.31):
        block(m, -0.985, 0.985, 0.0, base, zc - 0.095, zc + 0.095,
              lambda j: tone(sleeper, 0.86 if j % 2 else 1.0), top=sleeper_top, shade=(0.7, 0.95), top_shade=1.0)
    R = 0.24 / cos(pi / 8)
    rise = rise_u * 1.5
    ends = (CUT, SAP, HEART, GREY_END)
    for row in range(3):
        count = 4 - row
        yc = base + row * rise + 0.24
        for i in range(count):
            x = (i - (count - 1) / 2) * 0.48 + 0.028
            z = 0.04 if (i + row) % 2 else -0.04
            k = m.rng.uniform(0.9, 1.08)
            barks = [tone(BARK, k), tone(BARK_DARK, k), tone(BARK_LIGHT, k)]
            peel = int(m.rng.integers(8))
            peeled = m.rng.random() < 0.45

            def side(j, barks=barks, peel=peel, peeled=peeled):
                if peeled and j == peel:
                    return (lin(SAP), barks[0])
                return barks[(j + i + row) % 3]

            # 每根两端各缩进不同的毫米数：相邻料的端面错开，不共面。
            idx = row * 4 + i
            z0, z1 = z - 0.46 + 0.0045 * ((idx * 5) % 9), z + 0.46 - 0.0045 * ((idx * 7 + 3) % 9)
            A, B, (a, u, v) = rod(
                m, (x, yc, z0), (x, yc, z1), R, 8, side, phase=pi / 8,
                shade=lambda kk, j: 1.12 if sin(pi / 8 + 2 * pi * j / 8) > 0.5 else 0.9,
            )
            face = ends[(i + 2 * row + variant) % 3] if m.rng.random() < 0.88 else GREY_END
            wood = tone(face, m.rng.uniform(0.96, 1.05))
            for ring, cz, ax in ((A, z0, -a), (B, z1, a)):
                end_grain(m, ring, (x, yc, cz), ax, tone(BARK_DARK, k), wood, None, rim=0.1, shade=1.24,
                          pith=m.rng.uniform(0.86, 0.94))


def stump(m, variant):
    """树桩：根部按原八棱柱贴地外张出几条根，树皮竖条与北侧苔斑，锯口微斜，树皮圈 + 边材环 + 芯材。"""
    n = 10
    c0 = np.array([0.0, 0.0])
    ct = np.array([-0.036, 0.0])
    ph = m.rng.uniform(0, 2 * pi / n)
    th = ph + 2 * pi * np.arange(n) / n
    lobes = np.where(np.arange(n) % 2 == 0, 0.0, 0.11) + m.rng.uniform(0.0, 0.02, n)
    base_r = 0.45 * np.cos(pi / 8) / np.cos((th % (pi / 4)) - pi / 8)  # 原八边形边界（顶点在坐标轴上）
    ring0 = np.stack([c0[0] + (base_r - lobes) * np.cos(th), np.zeros(n), c0[1] + (base_r - lobes) * np.sin(th)], -1)
    r1 = (base_r - lobes * 0.5 - 0.05)
    ring1 = np.stack([c0[0] + r1 * np.cos(th), np.full(n, 0.08), c0[1] + r1 * np.sin(th)], -1)
    rt = 0.37 * jitter(m, n, 0.02)
    ring2 = np.stack([ct[0] + rt * np.cos(th), np.full(n, 0.2), ct[1] + rt * np.sin(th)], -1)
    ring3 = np.stack([ct[0] + rt * 0.97 * np.cos(th), np.full(n, 0.5), ct[1] + rt * 0.97 * np.sin(th)], -1)
    # 锯口略斜：朝 tilt 方向低 2 厘米。
    tilt = m.rng.uniform(0, 2 * pi)
    top_y = 0.566 + 0.012 * np.cos(th - tilt)
    rl = rt * 0.93
    ring4 = np.stack([ct[0] + rl * np.cos(th), top_y, ct[1] + rl * np.sin(th)], -1)
    moss_side = int(m.rng.integers(n))
    k = m.rng.uniform(0.92, 1.06)

    def bark(kk, j):
        base = (BARK, BARK_DARK, BARK_LIGHT)[(j + (kk == 2)) % 3]
        c = tone(base, k)
        if kk <= 1 and (j - moss_side) % n in (0, 1):
            return (lin(MOSS), c) if kk == 0 else (c, lin(LICHEN))
        return c

    m.loft([ring0, ring1, ring2, ring3, ring4], bark, shade=[0.84, 0.9, 0.97, 1.05, 1.12])
    cut = tone(pick(m, (CUT, SAP, 0xD8B07A)), m.rng.uniform(0.95, 1.04))
    heart = mix(cut, HEART, 0.7)
    center = np.array([ct[0] - 0.045, 0.592, ct[1] + 0.04])
    m.disk(
        ring4,
        center,
        (0, 1, 0),
        [
            (0.12, 0.002, tone(BARK_DARK, 1.05), 1.12),
            (0.4, 0.004, cut, 1.14),
            (0.62, 0.004, lambda j: heart if j % 3 else mix(heart, cut, 0.4), 1.04),
        ],
        (0.0, mix(heart, PITH, 0.5), 0.85),
        shade=1.08,
    )


def water_jar(m, variant):
    """水缸：石垫托起的釉面缸，鼓腹、收颈、翻沿，缸脚露陶胎、釉边成锯齿；缸里一汪水，靠里亮、贴缸壁暗，有时漂着水瓢。"""
    n = 10
    ph = pi / 10
    glaze = pick(m, (0x617A73, 0x5C736C, 0x6A6A55, 0x65513E))
    hi_glaze = mix(glaze, 0xC9D6C4, 0.3)
    clay = 0xA07A5A
    column(m, (0, 0), 0.30, 8, [(0.0, 0.0), (0.12, 0.012), (0.155, -0.01)],
           lambda k, j: tone(0x6E7676, 0.9 if j % 2 else 1.0) if k == 0 else tone(0x8C9493, 1.0),
           shade=[0.8, 0.98, 1.1], phase=0.0)
    # 半径按原件各段八边形的边心距外放不到 5 厘米（十边形顶点落在八边形边外最多 4 厘米）。
    prof = [
        (0.155, 0.33, 0.7),
        (0.2, 0.395, 0.8),
        (0.37, 0.425, 0.92),
        (0.5, 0.468, 1.02),
        (0.7, 0.468, 1.08),
        (0.845, 0.44, 1.0),
        (0.885, 0.446, 0.92),
        (0.92, 0.49, 1.04),
        (0.962, 0.495, 1.16),
    ]
    rings = [ngon((0, 0), r, n, ph, y) for y, r, _ in prof]
    streak = int(m.rng.integers(n))

    def col(k, j):
        if k == 0:
            return tone(clay, 0.92)
        if k == 1:
            # 釉没挂到底：缸脚露出陶胎，釉边成锯齿。
            return (lin(glaze), tone(clay, 0.95)) if j % 2 else (tone(clay, 0.95), lin(glaze))
        if k in (2, 3) and j == streak:
            return (lin(hi_glaze), lin(glaze))
        if k == 5:
            return tone(glaze, 0.86)
        if k >= 6:
            return tone(0x8E8878, 1.0)
        return tone(glaze, 1.0 if j % 2 else 0.94)

    m.loft(rings, col, shade=[s for _, _, s in prof])
    water = pick(m, (0x6E9C93, 0x76A397, 0x668F87))
    center = np.array([0.0, 0.93, 0.0])
    m.disk(
        rings[-1],
        center,
        (0, 1, 0),
        [(0.07, -0.003, 0xA59F8C, 1.12), (0.15, -0.03, tone(0x34403D, 1.0), 0.72)],
        (0.0, water, 1.25),
        shade=1.1,
    )
    if m.rng.random() < 0.5:
        # 半只葫芦瓢浮在水面上：六边浅碟加一截柄。
        a = m.rng.uniform(0, 2 * pi)
        c = np.array([0.13 * cos(a), 0.0, 0.13 * sin(a)])
        lip = ngon((c[0], c[2]), 0.072, 6, a, 0.946)
        m.disk(lip, c + (0, 0.938, 0), (0, 1, 0), [], (0.0, 0xA87E4C, 0.8), shade=1.15)
        m.loft([ngon((c[0], c[2]), 0.064, 6, a, 0.934), lip], tone(0xC9A060, 1.0), shade=[0.8, 1.05])
        d = np.array([cos(a), 0.0, sin(a)])
        beam(m, c + d * 0.06 + (0, 0.943, 0), c + d * 0.19 + (0, 0.949, 0), 0.026, 0.014, 0xB88A4F, caps=(False, True))


def veggie_bed(m, variant):
    """竹篱菜畦：土埂上两垄菜，四根角桩、两道竹横杆，竹篾桩斜口；菜外叶深、菜心浅，土垄上亮下潮。"""
    soil, soil_top, ridge, ridge_top = 0x7A5236, 0x8A6240, 0x5E3E2A, 0x7B5534
    block(m, -1.5, 1.5, 0.0, 0.184, -1.0, 1.0, lambda j: tone(soil, 0.9 if j % 2 else 1.0), top=soil_top,
          bevel=0.05, bevel_color=tone(soil_top, 0.95), shade=(0.72, 0.95), top_shade=1.04)
    for s in (-1, 1):
        zc = s * 0.4
        block(m, -1.2, 1.2, 0.184, 0.276, zc - 0.33, zc + 0.33, tone(ridge, 1.0), top=ridge_top, bevel=0.06,
              bevel_color=tone(ridge, 1.12), shade=(0.85, 1.0), top_shade=1.0)
        for i, x in enumerate((-0.84, -0.285, 0.285, 0.84)):
            outer = (0x52753E, 0x5F8445, 0x739446)[(i + s + 1 + variant) % 3]
            head = 0xAABA57 if s < 0 else 0x9CB453
            hy = 0.598 if i % 2 == 0 else 0.667
            cabbage(m, (x, zc), 0.255, 0.25, 0.276, 0.4945, hy, outer, head, phase=m.rng.uniform(0, pi))
    post = 0x8E5C3A
    for sx in (-1, 1):
        for sz in (-1, 1):
            block(m, sx * 1.35 - 0.06, sx * 1.35 + 0.06, 0.184, 1.15, sz * 0.85 - 0.06, sz * 0.85 + 0.06,
                  lambda j: tone(post, 0.85 if j % 2 else 1.0), top=0xB8875A, bevel=0.025, bevel_color=0xA57348,
                  shade=(0.8, 1.05))
    bamboo, bamboo2 = 0xC98D50, 0xD9A25E
    for y in (0.2875, 0.782):
        h = 0.0747
        for sz in (-1, 1):
            cane(m, (-1.5, y + h / 2, sz * 0.955), (1.5, y + h / 2, sz * 0.955), 0.09, h, 6, (bamboo, bamboo2))
        for sx in (-1, 1):
            cane(m, (sx * 1.455, y + h / 2, -0.91), (sx * 1.455, y + h / 2, 0.91), 0.09, h, 4, (bamboo, bamboo2))
    reed = 0xE3B669
    for s in (-1, 1):
        for i, x in enumerate((-0.36, -0.24, -0.12, 0.0, 0.12, 0.24, 0.36)):
            top = (0.84 + 0.04 * (i % 3)) * 1.15
            stake(m, x * 3, s * 0.88, 0.06, 0.06, 0.184, top, reed if i % 2 else bamboo, cut=(i + variant) % 2)
        for z in (-0.28, -0.14, 0.0, 0.14, 0.28):
            stake(m, s * 1.38, z * 2, 0.06, 0.06, 0.184, 0.87 * 1.15, reed, cut=int(z * 10) % 2)


def cabbage(m, c, rx, rz, y0, y1, y2, outer, head, phase=0.0):
    """一棵菜：外叶八角星在腰部最宽、叶尖压暗，上沿错半格向里卷进菜心；菜心六棱圆顶、顶上最亮。"""
    n = 8
    th = phase + 2 * pi * np.arange(n) / n
    star = np.where(np.arange(n) % 2 == 0, 1.1, 0.9)
    curl = np.where(np.arange(n) % 2 == 0, 0.9, 0.78)

    def ring(r, y):
        return np.stack([c[0] + rx * r * np.cos(th), np.broadcast_to(y, (n,)), c[1] + rz * r * np.sin(th)], -1)

    hr = 0.7 * min(rx, rz)
    ym = y0 + 0.55 * (y1 - y0)
    rings = [ring(0.78, y0), ring(star, ym + 0.02 * star), ring(curl, y1 + 0.012), ring(hr * 0.96 / min(rx, rz), y1 - 0.03)]
    dark = tone(outer, 0.8)
    light = tone(mix(outer, head, 0.12), 1.1)
    inner = tone(mix(outer, head, 0.35), 0.82)
    m.loft(rings, lambda k, j: (dark if j % 2 else lin(outer)) if k == 0 else
           ((light if j % 2 else tone(light, 1.1)) if k == 1 else (inner if j % 2 else tone(inner, 1.1))),
           shade=[0.62, 1.0, 1.12, 0.78], centers=[(c[0], r[0, 1], c[1]) for r in rings])
    hc = (c[0] + 0.036, c[1])
    h = ngon(hc, hr * 0.9, 6, phase, y1 - 0.02)
    mid = ngon(hc, hr, 6, phase + 0.25, (y1 + y2) / 2)
    m.loft([h, mid], lambda k, j: lin(head) if j % 2 else tone(head, 0.88), shade=[0.8, 1.05])
    m.disk(mid, (hc[0], y2, hc[1]), (0, 1, 0), [], (0.0, lambda j: tone(head, 1.08 if j % 2 else 1.0), 1.28),
           shade=1.05)


def cane(m, p0, p1, w, h, segs, colors):
    """竹横杆：方截面分 segs 节，节与节两色相间读成竹节，上面提亮；端头竹肉色截面。"""
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    a, u, v = frame(p1 - p0)
    hw, hh = w / 2, h / 2
    corners = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
    rings = [np.array([p0 + (p1 - p0) * t + cu * u + cv * v for cu, cv in corners]) for t in np.linspace(0, 1, segs + 1)]
    for k in range(segs):
        A, B = rings[k], rings[k + 1]
        col = tone(colors[k % 2], 1.0)
        for j in range(4):
            j2 = (j + 1) % 4
            out = (A[j] + A[j2]) / 2 - p0 - a * (((A[j] + A[j2]) / 2 - p0) @ a)
            lift = 1.12 if j == 2 else 0.95
            m.quad(col, [A[j], A[j2], B[j2], B[j]], out, 0.82 * lift)
    m.poly(0xB48B4F, rings[0], -a)
    m.poly(0xB48B4F, rings[-1], a)


def stake(m, x, z, w, d, y0, y1, color, cut=0):
    """竹篾桩：四面下暗上亮，顶上斜口（沿 cut 指定的方向低 3 厘米），斜口露浅色竹肉。"""
    x0, x1, z0, z1 = x - w / 2, x + w / 2, z - d / 2, z + d / 2
    drop = 0.035
    ys = [y1, y1, y1 - drop, y1 - drop] if cut else [y1 - drop, y1, y1, y1 - drop]
    top = np.array([(x0, ys[0], z0), (x1, ys[1], z0), (x1, ys[2], z1), (x0, ys[3], z1)])
    bot = rect(x0, x1, z0, z1, y0)
    for j in range(4):
        j2 = (j + 1) % 4
        out = (bot[j] + bot[j2]) / 2 - (x, y0, z)
        m.quad(tone(color, 0.92 if j % 2 else 1.0), [bot[j], bot[j2], top[j2], top[j]], out, [0.72, 0.72, 1.08, 1.08])
    m.poly(0xEBCB8E, top, (0, 1, 0), 1.15)


def oil_drums(m, variant):
    """油桶垒的掩体：三只旧铁桶，滚箍凸起、桶唇压边，漆面按面掉漆露锈，桶顶一圈锈环、封口盖偏心。"""
    lower = (0x995D41, 0x576F80, 0x92613D)
    band = (0xCB914C, 0xDAC3A6, 0xDAC3A6)
    upper = (0x99694B, 0x7896A6, 0x825236)
    rust, rust_dark, metal = 0xA0553A, 0x6E3B2A, 0x8C8378
    R = 0.4025
    for i in (-1, 0, 1):
        cx, cz = i / 3 * 2.5, (-0.08375 if i else 0.08375)
        top_u = 0.934 if i == 1 else 1.0
        yt = (top_u - 0.063) * 1.1
        lo_c, band_c, up_c = lower[i + 1], band[i + 1], upper[i + 1]
        spots = set(m.rng.choice(8, 3, replace=False).tolist())
        drip = int(m.rng.integers(8))
        levels = [(0.0, -0.012), (0.69, 0.0), (0.7073, 0.012), (0.7975, 0.012), (0.815, 0.0), (yt - 0.03, 0.0),
                  (yt, -0.014)]
        shades = [0.7, 1.0, 1.02, 1.08, 1.12, 1.08, 1.2]

        def col(k, j, lo_c=lo_c, band_c=band_c, up_c=up_c, spots=spots, drip=drip):
            if k == 0:
                if j in spots:
                    return (lin(rust), tone(lo_c, 0.95))
                if j == drip:
                    return (tone(lo_c, 1.0), lin(rust_dark))
                return tone(lo_c, 1.0 if j % 2 else 0.95)
            if k in (1, 2, 3):
                return (lin(metal), tone(band_c, 1.0)) if (j + k) % 5 == 0 else tone(band_c, 1.0 if j % 2 else 0.95)
            if k == 4:
                return (tone(up_c, 1.0), lin(rust)) if j == drip else tone(up_c, 1.0 if j % 2 else 0.95)
            return tone(metal, 1.05) if (j + i) % 3 == 0 else tone(up_c, 1.08)

        rings = column(m, (cx, cz), R, 8, levels, col, shade=shades)
        lid = mix(up_c, metal, 0.25)
        # 桶唇内侧一圈锈，桶盖靠中间亮。
        m.disk(rings[-1], (cx, yt - 0.014, cz), (0, 1, 0), [(0.08, -0.016, tone(rust, 0.9), 0.8)],
               (0.0, lambda j: tone(lid, 0.95 if j % 2 else 1.0), 1.18), shade=1.1)
        bx, bz = cx + 0.079 * 2.5, cz + 0.139 * i
        block(m, bx - 0.056, bx + 0.056, yt - 0.02, top_u * 1.1, bz - 0.056, bz + 0.056,
              lambda j: tone(0x354551, 0.85 if j % 2 else 1.0), top=0x5A6E7E, shade=(0.8, 1.0), top_shade=1.15)


def stone_table(m, variant):
    """石桌石凳：方墩托八棱柱桌腿，桌面倒角、刻一圈棋盘边线；四只鼓凳，凳脚长苔、面上磨亮。"""
    slate, ash, chalk, stone = 0x716B61, 0x958573, 0xDAC3A6, 0xADA18F
    moss = MOSS
    block(m, -0.2475, 0.2475, 0.0, 0.136, -0.2475, 0.2475, lambda j: tone(slate, 0.9 if j % 2 else 1.0),
          top=tone(slate, 1.1), bevel=0.03, bevel_color=tone(slate, 1.15), shade=(0.75, 0.95))
    mossy = int(m.rng.integers(8))
    column(m, (0, 0), 0.172, 8, [(0.136, 0.0), (0.42, -0.03), (0.668, -0.005)],
           lambda k, j: (lin(moss), tone(ash, 0.95)) if k == 0 and j in (mossy, (mossy + 1) % 8) else tone(ash, 1.0 if j % 2 else 0.93),
           shade=[0.7, 0.92, 0.85])
    top = column(m, (0, 0), 0.405, 8, [(0.668, -0.02), (0.765, 0.0), (0.8, -0.03)],
                 lambda k, j: tone(chalk, 0.9 if j % 2 else 0.97) if k == 0 else tone(chalk, 1.08), shade=[0.8, 1.0, 1.12])
    stain = int(m.rng.integers(8))
    m.disk(top[-1], (0.0, 0.8, 0.0), (0, 1, 0), [(0.08, 0.0, tone(0x9C8A70, 1.0), 1.0)],
           (0.0, lambda j: tone(chalk, 0.9) if j == stain else tone(chalk, 1.0 if j % 2 else 0.97), 1.16), shade=1.12)
    for k, (x, z) in enumerate(((0.57, 0.0), (-0.57, 0.0), (0.0, 0.57), (0.0, -0.57))):
        side = int(m.rng.integers(8))
        tint = m.rng.uniform(0.94, 1.04)
        column(m, (x, z), 0.13, 8, [(0.0, -0.004), (0.344, -0.01)],
               lambda kk, j, side=side, tint=tint: (lin(moss), tone(ash, tint)) if j in (side, (side + 3) % 8)
               else tone(ash, tint * (1.0 if j % 2 else 0.92)), shade=[0.72, 0.92], phase=pi / 8)
        seat = column(m, (x, z), 0.18, 8, [(0.344, -0.02), (0.425, 0.0), (0.448, -0.025)],
                      lambda kk, j, tint=tint: tone(stone, tint * (0.92 if j % 2 else 1.0)) if kk == 0 else tone(stone, tint * 1.1),
                      shade=[0.8, 1.0, 1.1])
        m.disk(seat[-1], (x, 0.448, z), (0, 1, 0), [], (0.0, tone(stone, tint * 1.06), 1.2), shade=1.08)


def pallet_stack(m, variant):
    """托盘摞：三层托盘，纵梁深、面板按块分色，侧面露出板头与板缝；顶层五块面板留缝、一块旧板发灰。"""
    coal = 0x5E4A3A
    tones = (0xB08A5C, 0xC29C6A, 0xA98458, 0x9C8B73)
    mids = (0xB08A5C, 0xC98D50, 0xB08A5C)
    for layer, y in enumerate((0.0, 0.33, 0.66)):
        for x in (-0.504, 0.0, 0.504):
            block(m, x - 0.096, x + 0.096, y, y + 0.198, -0.6, 0.6, lambda j: tone(coal, 0.9 if j % 2 else 1.0),
                  top=False, shade=(0.6, 0.85))
        y0, y1 = y + 0.198, y + 0.33
        base = mids[layer]
        # 面板层：±x 两端分成五块板头与四道板缝，±z 两侧是整块长板。
        cuts = np.linspace(-0.6, 0.6, 6)
        for sx in (-1, 1):
            xx = sx * 0.6
            for b in range(5):
                za, zb = cuts[b] + 0.02, cuts[b + 1] - 0.02
                c = tone(tones[(b + layer + variant) % 4], 1.0) if layer != 1 else tone(base, 0.96 + 0.04 * (b % 2))
                m.quad(c, [(xx, y0, za), (xx, y0, zb), (xx, y1, zb), (xx, y1, za)], (sx, 0, 0), [0.8, 0.8, 1.05, 1.05])
                if b < 4:
                    zc, zd = cuts[b + 1] - 0.02, cuts[b + 1] + 0.02
                    m.quad(0x3A2E25, [(xx, y0, zc), (xx, y0, zd), (xx, y1, zd), (xx, y1, zc)], (sx, 0, 0), 0.8)
        for sz in (-1, 1):
            zz = sz * 0.6
            c = tone(base if layer == 1 else tones[(layer + (sz > 0)) % 4], 1.0)
            m.quad(c, [(-0.6, y0, zz), (0.6, y0, zz), (0.6, y1, zz), (-0.6, y1, zz)], (0, 0, sz), [0.8, 0.8, 1.05, 1.05])
        if layer < 2:
            # 面板顶只在上一层两道纵梁之间露得出来，只建这两条。
            for xa, xb in ((-0.408, -0.096), (0.096, 0.408)):
                m.poly(tone(base, 0.8), rect(xa, xb, -0.6, 0.6, y1), (0, 1, 0), 0.85)
    grey = int(m.rng.integers(5))
    for b, z in enumerate((-0.48, -0.24, 0.0, 0.24, 0.48)):
        c = 0x9E9282 if b == grey else (0xD3BE95 if b % 2 == 0 else 0xA9845A)
        block(m, -0.6, 0.6, 0.99, 1.1, z - 0.1, z + 0.1, lambda j, c=c: tone(c, 0.88 if j % 2 else 0.95),
              top=lambda j, c=c: tone(c, 1.0), shade=(0.8, 1.0), top_shade=1.1)


def cable_reel(m, variant):
    """废钢丝绳卷：上下锈法兰夹着两层钢丝绳，绳圈一道道起伏（凹处压暗），橙漆上法兰掉漆，中间锌色轴套与黑孔，甩出一截绳头。"""
    oxide, steel, steel2, brass, zinc, coal = 0x995D41, 0x425957, 0x657975, 0xCB914C, 0x91A5A0, 0x3E342C
    rust = 0x8A4A30
    ph = 0.0
    spots = set(m.rng.choice(8, 3, replace=False).tolist())
    column(m, (0, 0), 0.75, 8, [(0.0, -0.01), (0.099, 0.0)],
           lambda k, j: (lin(rust), tone(oxide, 1.0)) if j in spots else tone(oxide, 1.0 if j % 2 else 0.92),
           shade=[0.7, 0.95], phase=ph)
    m.loft([ngon((0, 0), 0.75, 8, ph, 0.099), ngon((0, 0), 0.66, 8, ph, 0.099)], tone(oxide, 1.08), shade=1.05)
    # 两层绳：每道绳圈两环，凹处收 1.5 厘米压暗。
    ys = np.linspace(0.099, 0.729, 7)
    levels, shades = [], []
    for k, y in enumerate(ys):
        r = 0.6525 if y < 0.432 else 0.6825
        groove = k % 2 == 0
        levels.append((y, (r - 0.6525) - (0.016 if groove else 0.0)))
        shades.append(0.72 if groove else 1.1)
    worn = int(m.rng.integers(8))

    def rope(k, j):
        c = steel if ys[k] < 0.43 else steel2
        if j == worn and k % 3 == 1:
            return (tone(c, 1.0), lin(rust))
        return tone(c, 1.0 if (j + k) % 2 else 0.93)

    column(m, (0, 0), 0.6525, 8, levels, rope, shade=shades, phase=ph)
    chip = set(m.rng.choice(8, 2, replace=False).tolist())
    flange = column(m, (0, 0), 0.75, 8, [(0.729, -0.02), (0.81, 0.0)],
                    lambda k, j: (lin(oxide), tone(brass, 1.0)) if j in chip else tone(brass, 1.0 if j % 2 else 0.94),
                    shade=[0.85, 1.05], phase=ph)
    hub = ngon((0, 0), 0.4125, 8, ph, 0.81)
    rim = ngon((0, 0), 0.66, 8, ph, 0.81)
    # 法兰面外沿一圈磨掉漆露锈，内圈橙漆。
    m.loft([flange[-1], rim, hub],
           lambda k, j: ((lin(oxide), tone(brass, 1.0)) if j in chip else tone(brass, 0.98)) if k == 0 else tone(brass, 1.12),
           shade=[1.0, 1.1, 1.14])
    hub_top = column(m, (0, 0), 0.4125, 8, [(0.81, 0.0), (0.864, -0.012)], tone(zinc, 1.0), shade=[0.9, 1.1], phase=ph)
    m.disk(hub_top[-1], (0, 0.864, 0), (0, 1, 0), [(0.45, 0.0, tone(zinc, 1.15), 1.12), (0.5, 0.036, tone(coal, 1.1), 1.0)],
           (0.02, tone(coal, 0.8), 0.6), shade=1.12)
    # 一截松开的绳头搭在法兰沿上垂下去。
    a = int(m.rng.integers(8)) * pi / 4  # 落在原八边形的角上，外包留得出绳粗
    d = np.array([cos(a), 0.0, sin(a)])
    p0 = d * 0.69 + (0, 0.722, 0)
    p2 = d * 0.665 + (0, 0.115, 0)
    beam(m, p0, p2, 0.03, 0.03, lambda j: tone(steel2, 1.12 if j == 2 else 0.95), up=tuple(d), caps=(False, True),
         cap_color=tone(zinc, 1.1))


def wheel(m, c, r_out, r_tire, r_rim, half, tire, rim, hub, spokes=3, phase=pi / 12, half_rim=None):
    """沿 z 轴的车轮：两面胎侧 + 轮圈两圈色带、胎面、轮圈内壁、几根辐条和轴盖。"""
    c = np.asarray(c, float)
    a, u, v = frame((0, 0, 1))
    n = 12
    hr = half_rim if half_rim is not None else half * 0.7
    for sz in (-1, 1):
        rings = [tube_ring(c + (0, 0, sz * half), a, u, v, r_out, n, phase),
                 tube_ring(c + (0, 0, sz * half), a, u, v, r_tire, n, phase),
                 tube_ring(c + (0, 0, sz * hr), a, u, v, r_rim, n, phase)]
        m.loft(rings, lambda k, j: (tone(tire, 1.0 if j % 2 else 0.9) if k == 0 else tone(rim, 1.0 if j % 3 else 0.85)),
               shade=[0.9, 1.05, 1.0], axis=(0, 0, sz), centers=[c + (0, 0, sz * half)] * 2 + [c + (0, 0, sz * hr)])
    tread = [tube_ring(c + (0, 0, -half), a, u, v, r_out, n, phase), tube_ring(c + (0, 0, half), a, u, v, r_out, n, phase)]
    m.loft(tread, lambda k, j: tone(tire, 0.85 if j % 2 else 0.95), shade=1.0, axis=a, centers=[c - (0, 0, half), c + (0, 0, half)])
    inner = [tube_ring(c + (0, 0, -hr), a, u, v, r_rim, n, phase), tube_ring(c + (0, 0, hr), a, u, v, r_rim, n, phase)]
    m.loft(inner, tone(rim, 0.7), shade=0.8, axis=a, centers=[c - (0, 0, hr), c + (0, 0, hr)], flip=True)
    for k in range(spokes):
        ang = pi * k / spokes + 0.3
        d = np.array([cos(ang), sin(ang), 0.0])
        off = np.array([0.0, 0.0, (k - (spokes - 1) / 2) * 0.0045])
        beam(m, c - d * r_rim * 0.98 + off, c + d * r_rim * 0.98 + off, 0.012, 0.012, tone(rim, 1.05), up=(0, 0, 1),
             caps=(False, False))
    for sz in (-1, 1):
        m.poly(hub, tube_ring(c + (0, 0, sz * (hr + 0.006)), a, u, v, r_rim * 0.22, 6, 0.0), (0, 0, sz), 1.1)


def bicycle(m, variant):
    """自行车：大轮胎侧与轮圈分色，三道辐条，钢管车架、皮座、前把带握套，后货架，链盘与脚蹬，支脚撑地。"""
    paint = (0x3D5F58, 0x8E3A2C, 0x2E3533, 0x48607A)[variant % 4]
    rust = 0x8A4A30
    tire, rim, hub = 0x35322F, 0x9AACA6, 0x5A6662
    for x in (-0.594, 0.594):
        wheel(m, (x, 0.305, 0.0), 0.305 / cos(pi / 12), 0.262, 0.236, 0.0267, tire, rim, hub, spokes=3)
    zt = (0, 0, 1)
    RA, FA = np.array([-0.594, 0.305, 0.0]), np.array([0.594, 0.305, 0.0])
    BB = np.array([-0.02, 0.30, 0.0])
    ST = np.array([-0.207, 0.70, 0.0])
    HT, HB = np.array([0.46, 0.77, 0.0]), np.array([0.475, 0.635, 0.0])
    spot = int(m.rng.integers(4))

    def tube(p0, p1, w=0.032, z=0.0, k=0):
        off = np.array([0.0, 0.0, z])
        col = (lambda j: (lin(rust), tone(paint, 1.0)) if j == 2 and k == spot else tone(paint, 1.12 if j == 2 else 0.92))
        beam(m, p0 + off, p1 + off, w, w, col, up=zt, caps=(False, False))

    # 各管粗细错开几毫米：在接头处两侧面不共面。
    tube(ST, HT, w=0.028, k=0)
    tube(BB, HB, w=0.044, k=1)
    tube(BB, ST + (0.0, -0.02, 0.0), w=0.036, k=2)
    # 后下叉、后上叉和前叉分在车轮两侧，离胎侧留出缝。
    for sz in (-1, 1):
        tube(BB, RA, w=0.02, z=sz * 0.042, k=3)
        tube(ST, RA, w=0.016, z=sz * 0.048, k=4)
        tube(HB, FA, w=0.022, z=sz * 0.043, k=5)
    beam(m, HB, HT + (0.0, 0.02, 0.0), 0.052, 0.052, lambda j: tone(paint, 1.1 if j == 2 else 0.9), up=zt,
         caps=(False, True))
    stem_top = np.array([0.522, 0.93, 0.0])
    beam(m, HT, stem_top, 0.02, 0.02, 0x9AACA6, up=zt, caps=(False, False))
    # 车把：镀铬横杆两端套深色握套。
    grip = (0x2A2624, 0x6E2C22)[variant % 2]
    beam(m, np.array([0.522, 0.95, -0.17]), np.array([0.522, 0.95, 0.17]), 0.036, 0.036, lambda j: tone(0xA8B8B2, 1.1 if j == 2 else 0.9),
         caps=(False, False))
    for sz in (-1, 1):
        beam(m, np.array([0.522, 0.95, sz * 0.17]), np.array([0.522, 0.95, sz * 0.25]), 0.045, 0.045,
             lambda j: tone(grip, 1.15 if j == 2 else 0.95), caps=(False, True))
    # 座杆与皮座：座尖朝前收窄，座面上亮。
    beam(m, ST, np.array([-0.21, 0.74, 0.0]), 0.02, 0.02, 0x9AACA6, up=zt, caps=(False, False))
    saddle = np.array([(-0.33, 0.0, -0.09), (-0.2, 0.0, -0.095), (-0.08, 0.0, -0.035), (-0.08, 0.0, 0.035), (-0.2, 0.0, 0.095),
                       (-0.33, 0.0, 0.09)])
    lo, hi = saddle + (0, 0.74, 0), saddle * (0.94, 1, 0.9) + (-0.01, 0.815, 0)
    leather = (0x6B4A33, 0x4E3A2E, 0x7A5236)[variant % 3]
    m.loft([lo, hi], lambda k, j: tone(leather, 0.85 if j % 2 else 0.95), shade=[0.8, 1.0])
    m.disk(hi, hi.mean(0) + (0, 0.005, 0), (0, 1, 0), [], (0.0, tone(leather, 1.15), 1.2), shade=1.05)
    # 链盘、曲柄与脚蹬。
    a, u, v = frame((0, 0, 1))
    for sz in (-1, 1):
        m.poly(0x7E8A86, tube_ring(BB + (0, 0, sz * 0.045), a, u, v, 0.09, 8, 0.0), (0, 0, sz), 1.05)
    # 曲柄停在三点、九点钟：脚蹬不出原件的曲柄宽。
    for sgn in (-1, 1):
        d = np.array([0.1 * sgn, -0.01, 0.0])
        pz = sgn * 0.052
        beam(m, BB + (0, 0, pz), BB + d + (0, 0, pz), 0.022, 0.022, 0x8E9A96, up=zt, caps=(False, False))
        pc = BB + d + (0, 0, sgn * 0.08)
        block(m, pc[0] - 0.045, pc[0] + 0.045, pc[1] - 0.012, pc[1] + 0.012, pc[2] - 0.024, pc[2] + 0.024, 0x2E2B28, top=0x4A4440,
              shade=(0.9, 1.0))
    # 后货架：三根横条搭在两根撑杆上。
    for zz in (-0.06, 0.0, 0.06):
        beam(m, np.array([-0.8, 0.655, zz]), np.array([-0.39, 0.655, zz]), 0.02, 0.016, lambda j: tone(0x8E9A96, 1.15 if j == 2 else 0.9),
             caps=(True, True))
    for sz in (-1, 1):
        beam(m, np.array([-0.7, 0.645, sz * 0.066]), RA + (0, 0, sz * 0.036), 0.016, 0.016, 0x7E8A86, up=zt, caps=(False, False))
    # 支脚。
    beam(m, BB + (0.03, -0.02, 0.03), np.array([0.0, 0.004, 0.115]), 0.022, 0.022, 0x4A5450, caps=(False, False))


def thresher(m, variant):
    """打谷机：四条铁腿带横撑，木机身漆成青绿、竖缝分板、掉漆露木，锌皮滚筒盖上三道齿杆，一侧大飞轮与轴套，前出谷槽、后摇柄与踏板。"""
    steel, coal, green, aqua, zinc, slate = 0x425957, 0x514238, 0x42716D, 0x527D77, 0x91A5A0, 0x4C5D60
    wood, ochre, elm, iron, straw = 0x98734F, 0xCA9051, 0xA56840, 0x33423F, 0xD9A44E
    for sx in (-1, 1):
        for sz in (-1, 1):
            block(m, sx * 0.7 - 0.08, sx * 0.7 + 0.08, 0.0, 0.465, sz * 0.465 - 0.075, sz * 0.465 + 0.075,
                  lambda j: tone(steel, 0.85 if j % 2 else 1.0), top=False, shade=(0.7, 0.95))
    for sz in (-1, 1):
        beam(m, (-0.62, 0.16, sz * 0.465), (0.62, 0.16, sz * 0.465), 0.05, 0.06, lambda j: tone(steel, 1.1 if j == 2 else 0.9),
             caps=(False, False))
    block(m, -0.9, 0.9, 0.465, 0.63, -0.585, 0.585, lambda j: tone(coal, 0.9 if j % 2 else 1.0), top=tone(coal, 1.1),
          bevel=0.02, bevel_color=tone(coal, 1.2), shade=(0.8, 0.95))
    # 机身：±z 两面竖缝分成四块板，有一块掉漆露木；±x 两块。
    x0, x1, y0, y1, z0, z1 = -0.83, 0.51, 0.63, 1.095, -0.51, 0.51
    chip = int(m.rng.integers(4))
    xs = np.linspace(x0, x1, 5)
    for sz, zz in ((-1, z0), (1, z1)):
        for b in range(4):
            xa, xb = xs[b] + (0.012 if b else 0.0), xs[b + 1] - (0.012 if b < 3 else 0.0)
            c = (lin(wood), tone(green, 1.0)) if b == chip and sz < 0 else tone(green, 1.0 if b % 2 else 0.94)
            m.quad(c, [(xa, y0, zz), (xb, y0, zz), (xb, y1, zz), (xa, y1, zz)], (0, 0, sz), [0.75, 0.75, 1.0, 1.0])
            if b < 3:
                xc, xd = xs[b + 1] - 0.012, xs[b + 1] + 0.012
                m.quad(tone(green, 0.6), [(xc, y0, zz), (xd, y0, zz), (xd, y1, zz), (xc, y1, zz)], (0, 0, sz), 0.85)
    for sx, xx in ((-1, x0), (1, x1)):
        m.quad(tone(green, 0.92), [(xx, y0, z0), (xx, y0, z1), (xx, y1, z1), (xx, y1, z0)], (sx, 0, 0), [0.75, 0.75, 1.0, 1.0])
    block(m, -0.88, 0.56, 1.095, 1.245, -0.57, 0.57, lambda j: tone(aqua, 0.9 if j % 2 else 1.0), top=tone(aqua, 1.1),
          bevel=0.025, bevel_color=tone(mix(aqua, 0xD8D0B8, 0.3), 1.1), shade=(0.85, 1.0))
    rust = 0x9A5A3C
    block(m, -0.73, 0.39, 1.245, 1.41, -0.48, 0.48, lambda j: (lin(zinc), lin(rust)) if j == 0 else tone(zinc, 0.9 if j % 2 else 1.0),
          top=lambda j: tone(zinc, 1.05), bevel=0.03, bevel_color=tone(zinc, 1.18), shade=(0.8, 1.0), top_shade=1.1)
    for x in (-0.5, -0.16, 0.18):
        block(m, x - 0.04, x + 0.04, 1.41, 1.5, -0.48, 0.48, lambda j: tone(slate, 0.85 if j % 2 else 1.0),
              top=lambda j: tone(slate, 1.2), bevel=0.012, bevel_color=tone(0x8A9A9C, 1.0), shade=(0.85, 1.0))
    # 出谷槽：槽底加两块侧板。
    block(m, 0.51, 1.0, 0.81, 0.885, -0.42, 0.42, lambda j: tone(ochre, 0.85 if j % 2 else 1.0), top=tone(ochre, 1.05),
          shade=(0.8, 1.0))
    for sz in (-1, 1):
        block(m, 0.51, 1.0, 0.885, 1.065, sz * 0.394 - 0.026, sz * 0.394 + 0.026, lambda j: tone(elm, 0.85 if j % 2 else 1.0),
              top=tone(elm, 1.15), shade=(0.85, 1.05))
    # 飞轮：外侧轮辋 + 轮心扇形，胎面；轴套。
    c = np.array([-0.46, 0.8588, -0.5925])
    a, u, v = frame((0, 0, 1))
    n = 12
    zo = c[2] - 0.0825
    outer = tube_ring((c[0], c[1], zo), a, u, v, 0.221 / cos(pi / 12), n, pi / 12)
    rim_in = tube_ring((c[0], c[1], zo), a, u, v, 0.17, n, pi / 12)
    m.loft([outer, rim_in], lambda k, j: tone(iron, 1.1 if j % 2 else 0.95), axis=(0, 0, -1),
           centers=[(c[0], c[1], zo)] * 2, shade=1.05)
    m.disk(rim_in, (c[0], c[1], zo + 0.02), (0, 0, -1), [], (0.0, lambda j: tone(iron, 0.8 if j % 3 else 1.2), 0.9), shade=0.9)
    m.loft([tube_ring((c[0], c[1], zo), a, u, v, 0.221 / cos(pi / 12), n, pi / 12),
            tube_ring((c[0], c[1], c[2] + 0.0825), a, u, v, 0.221 / cos(pi / 12), n, pi / 12)],
           lambda k, j: tone(iron, 0.9 if j % 2 else 1.0), axis=a, centers=[(c[0], c[1], zo), (c[0], c[1], c[2] + 0.0825)])
    hc = np.array([-0.46, 0.8588, -0.7125])
    A, B, _ = rod(m, hc + (0, 0, 0.0375), hc - (0, 0, 0.0375), 0.094, 6, lambda j: tone(straw, 0.9 if j % 2 else 1.05))
    m.poly(tone(straw, 1.15), B, (0, 0, -1), 1.1)
    # 摇柄与踏板。
    block(m, -1.0, -0.83, 0.675, 1.005, -0.12, 0.12, lambda j: tone(steel, 0.85 if j % 2 else 1.0), top=tone(steel, 1.15),
          shade=(0.85, 1.0))
    beam(m, (-0.94, 1.013, -0.15), (-0.94, 1.013, 0.15), 0.05, 0.016, lambda j: tone(wood, 1.15 if j == 2 else 0.95), caps=(True, True))
    block(m, -0.29, 0.17, 0.675, 0.795, 0.51, 0.75, lambda j: tone(steel, 0.85 if j % 2 else 1.0), top=False, shade=(0.85, 1.0))
    beam(m, (-0.27, 0.77, 0.69), (0.15, 0.77, 0.69), 0.1, 0.05, lambda j: tone(wood, 1.12 if j == 2 else 0.9), caps=(True, True))


def log_barrier(m, variant):
    """原木拒马：两根枕木托一根卧木，五根削尖的木桩穿过，两道横杆绑在桩上；树皮分条，削口和锯口露浅木。"""
    bark2 = (BARK, BARK_DARK, BARK_LIGHT)
    for sx in (-1, 1):
        block(m, sx * 1.08 - 0.195, sx * 1.08 + 0.195, 0.0, 0.228, -0.5, 0.5, lambda j: tone(0x5E4636, 0.85 if j % 2 else 1.0),
              top=0x7A604A, bevel=0.03, bevel_color=0x8A6E55, shade=(0.7, 0.95))
    # 卧木：八棱，扁椭圆截面，两端锯口。
    k = m.rng.uniform(0.92, 1.05)
    A, B, (a, u, v) = rod(m, (-1.48, 0.354, 0.0), (1.48, 0.354, 0.0), (0.215, 0.126 / cos(pi / 8)), 8,
                          lambda j: tone(bark2[j % 3], k), phase=pi / 8,
                          shade=lambda kk, j: 1.12 if sin(pi / 8 + 2 * pi * j / 8) > 0.5 else 0.88)
    for ring, x, ax in ((A, -1.48, -a), (B, 1.48, a)):
        end_grain(m, ring, (x, 0.354, 0.0), ax, tone(BARK_DARK, k), tone(CUT, 1.0), None, rim=0.12, shade=1.2, pith=0.88)
    for i, x in enumerate((-1.2, -0.6, 0.0, 0.6, 1.2)):
        kk = m.rng.uniform(0.9, 1.06)
        col = bark2[(i + variant) % 3]
        ph = m.rng.uniform(0, pi / 3)
        rings = column(m, (x, 0.0), (0.125, 0.165), 6, [(0.47, 0.0), (1.0, -0.004)],
                       lambda k_, j, col=col, kk=kk: tone(col, kk * (1.0 if j % 2 else 0.9)), shade=[0.85, 1.05], phase=ph)
        tip = np.array([x + m.rng.uniform(-0.02, 0.02), 1.2, m.rng.uniform(-0.02, 0.02)])
        top = rings[-1]
        for j in range(6):
            j2 = (j + 1) % 6
            m.poly(tone(CUT, 1.0 if j % 2 else 0.86), [tip, top[j], top[j2]], top[[j, j2]].mean(0) - (x, 1.0, 0.0) + (0, 0.3, 0),
                   [1.2, 1.0, 1.0])
    rope = 0x8A6A44
    for sz in (-1, 1):
        A, B, (a, u, v) = rod(m, (-1.5, 0.744, sz * 0.24), (1.5, 0.744, sz * 0.24), (0.07, 0.084), 6,
                              lambda j: tone((HEART, 0xB8814A)[j % 2], 1.0), phase=pi / 6,
                              shade=lambda kk, j: 1.12 if sin(pi / 6 + 2 * pi * j / 6) > 0.4 else 0.9)
        m.poly(tone(CUT, 1.05), A, (-1, 0, 0), 1.1)
        m.poly(tone(CUT, 1.05), B, (1, 0, 0), 1.1)
        for x in (-1.2, 0.0, 1.2):
            block(m, x - 0.04, x + 0.04, 0.744 - 0.092, 0.744 + 0.092, sz * 0.24 - 0.078, sz * 0.24 + 0.078,
                  lambda j: tone(rope, 0.85 if j % 2 else 1.0), top=tone(rope, 1.15), shade=(0.85, 1.05))


def sack(m, c, r, y0, y1, n, color, phase=0.0, rect_=False, dome=0.012):
    """一只碎石袋：底沿内收、腰部鼓出、顶沿收口，编织纹按面两色相间，顶面中心微隆起。"""
    weave = lambda k, j: (tone(color, 0.92), tone(color, 1.0)) if (j + k) % 2 else tone(color, 0.97)  # noqa: E731
    rx, rz = r
    if rect_:
        hx, hz = rx, rz
        rings = [rect(c[0] - hx + 0.03, c[0] + hx - 0.03, c[1] - hz + 0.03, c[1] + hz - 0.03, y0),
                 rect(c[0] - hx, c[0] + hx, c[1] - hz, c[1] + hz, y0 + 0.55 * (y1 - y0)),
                 rect(c[0] - hx + 0.05, c[0] + hx - 0.05, c[1] - hz + 0.04, c[1] + hz - 0.04, y1)]
        m.loft(rings, weave, shade=[0.72, 1.0, 1.08])
        m.poly(tone(color, 1.04), rings[-1], (0, 1, 0), 1.12)
        return rings[-1]
    jit = 1.0 - m.rng.uniform(0.0, 0.05, n)
    rings = [ngon(c, (rx * 0.9, rz * 0.9), n, phase, y0),
             ngon(c, (rx, rz), n, phase, y0 + 0.5 * (y1 - y0)),
             ngon(c, (rx * 0.82, rz * 0.8), n, phase, y1 - dome)]
    rings[1][:, [0, 2]] = c + (rings[1][:, [0, 2]] - c) * jit[:, None]
    m.loft(rings, weave, shade=[0.72, 1.0, 1.08])
    m.disk(rings[-1], (c[0], y1, c[1]), (0, 1, 0), [], (0.0, lambda j: tone(color, 1.0 if j % 2 else 0.95), 1.18), shade=1.06)
    return rings[-1]


def rubble_wall(m, variant):
    """碎石袋矮墙：底层压扁的长袋、中层鼓袋错缝、顶上两只扎口袋压着麻绳；袋色按袋分，编织纹两色相间。"""
    shale, twill, granite, flint, sand, cord = 0x8A7C70, 0x9C8468, 0xB09A80, 0x93897C, 0xC9A882, 0x75583A
    jute = (0xA88E6A, 0x9A8064, 0xB59B76)
    for (xa, xb), col in zip(((-1.5, -0.69), (-0.69, 0.39), (0.39, 1.5)), (shale, twill, granite)):
        sack(m, ((xa + xb) / 2, 0.0), ((xb - xa) / 2 - 0.01, 0.384), 0.0, 0.387, 4,
             tone(col, m.rng.uniform(0.94, 1.04)), rect_=True)
    for (cx, w), col in zip(((-0.885, 1.146), (0.252, 1.128), (1.137, 0.642)), (granite, flint, twill)):
        sack(m, (cx, 0.0), (w / 2, 0.4), 0.387, 0.738, 8, mix(col, jute[int(m.rng.integers(3))], 0.25), phase=0.0)
    for (cx, w), col in zip(((-0.6585, 1.197), (0.4365, 0.993)), (sand, granite)):
        sack(m, (cx, -0.0296), (w / 2, 0.2968), 0.738, 0.856, 8, tone(col, m.rng.uniform(0.96, 1.04)), phase=0.0)
    for x in (-0.672, 0.435):
        block(m, x - 0.057, x + 0.057, 0.83, 0.9, -0.298, 0.242, lambda j: tone(cord, 0.85 if j % 2 else 1.0),
              top=tone(cord, 1.2), shade=(0.85, 1.05))


def bush(m, c, r, y0, y1, n, leaves, peak=0.04, bulge=1.0, base=0.86, top_r=0.7):
    """一团叶丛：底沿内收、腰部最宽（顶点各自缩进一点成叶簇）、顶沿收、顶面锥起；叶面按面深浅相间。"""
    jit = 1.0 - m.rng.uniform(0.0, 0.1, n)
    ph = m.rng.uniform(0, 2 * pi / n)
    rx, rz = r
    rings = [ngon(c, (rx * base, rz * base), n, ph, y0), ngon(c, (rx * bulge, rz * bulge), n, ph, y0 + 0.5 * (y1 - y0)),
             ngon(c, (rx * top_r, rz * top_r), n, ph + pi / n, y1 - peak)]
    rings[1][:, [0, 2]] = np.asarray(c) + (rings[1][:, [0, 2]] - np.asarray(c)) * jit[:, None]
    dark, mid, light = leaves
    m.loft(rings, lambda k, j: (tone(dark, 1.0) if j % 2 else tone(mid, 0.95)) if k == 0 else (tone(mid, 1.05) if j % 2 else tone(light, 1.0)),
           shade=[0.62, 0.98, 1.1])
    m.disk(rings[-1], (c[0], y1, c[1]), (0, 1, 0), [], (0.0, lambda j: tone(light, 1.05 if j % 2 else 0.95), 1.2), shade=1.08)
    return rings[-1]


def blossom(m, c, r, y, color, light, n=5):
    """一簇花：n 角小冠，中心抬高最亮。"""
    ring = ngon(c, r, n, m.rng.uniform(0, 2 * pi), y)
    m.disk(ring, (c[0], y + 0.035, c[1]), (0, 1, 0), [], (0.0, lambda j: tone(color, 1.0 if j % 2 else 0.9), 1.3), shade=0.95)
    return ring


def azalea(m, variant):
    """野杜鹃丛：暗叶托底，三丛嫩叶向外探，叶团上沿错半格收顶；花团红、粉两色，沿枝梢散开几朵小花。"""
    flower, blush = (0xC76553, 0xE59B7B) if variant % 5 else (0xE9E5D6, 0xE3D5A9)
    pine, moss, sage = (0x4C6049, 0x56684A, 0x6A7A50), (0x6A7A48, 0x74804C, 0x8A9858), (0x86935A, 0x98A161, 0xB0B872)
    bush(m, (0.0, 0.0), (0.885 * 0.97, 0.86 * 0.97), 0.0, 0.3168, 10, pine, peak=0.0, base=0.9, top_r=0.86)
    clusters = [
        [((-0.44, 0.392), (0.479, 0.506), 0.3168, 0.6754, moss), ((-0.512, 0.4), (0.488, 0.432), 0.6754, 0.858, sage)],
        [((0.47, 0.486), (0.427, 0.497), 0.3168, 0.5786, pine), ((0.532, 0.535), (0.468, 0.465), 0.5786, 0.6996, moss)],
        [((0.08, -0.554), (0.599, 0.434), 0.3168, 0.781, moss), ((-0.026, -0.58), (0.466, 0.42), 0.781, 0.9625, sage)],
    ]
    for tiers in clusters:
        for c, (rx, rz), y0, y1, leaves in tiers:
            bush(m, c, (rx, rz), y0, y1, 8, leaves, peak=min(0.05, 0.3 * (y1 - y0)))
    big = [((-0.588, 0.476), (0.212, 0.145), 0.858, 0.978, flower), ((-0.334, 0.27), (0.098, 0.116), 0.858, 0.938, blush),
           ((0.68, 0.464), (0.138, 0.228), 0.6996, 0.847, blush), ((0.334, 0.656), (0.166, 0.138), 0.6996, 0.8052, flower),
           ((0.096, -0.532), (0.218, 0.188), 0.9625, 1.1, flower), ((-0.256, -0.626), (0.109, 0.103), 0.9625, 1.033, blush)]
    for c, (rx, rz), y0, y1, col in big:
        fp = m.rng.uniform(0, pi)
        ring = ngon(c, (rx * 0.95, rz * 0.95), 6, fp, y0 - 0.01)
        top = ngon(c, (rx * 0.85, rz * 0.85), 6, fp + 0.2, y1 - 0.035)
        m.loft([ring, top], lambda k, j, col=col: tone(col, 0.85 if j % 2 else 0.95), shade=[0.8, 1.05])
        m.disk(top, (c[0], y1, c[1]), (0, 1, 0), [], (0.0, lambda j, col=col: tone(col, 1.05 if j % 2 else 0.95), 1.25), shade=1.05)
    # 小花：落在嫩叶团的顶沿上。
    for (cx, cz), (rx, rz), y1, col in (((-0.36, 0.6), (0.3, 0.2), 0.84, blush), ((-0.7, 0.25), (0.2, 0.1), 0.83, flower),
                                        ((0.6, 0.7), (0.2, 0.1), 0.68, flower), ((0.75, 0.3), (0.1, 0.1), 0.68, blush),
                                        ((0.25, -0.7), (0.15, 0.1), 0.94, blush), ((-0.3, -0.42), (0.1, 0.1), 0.94, flower)):
        blossom(m, (cx, cz), 0.055, y1 - 0.02, col, col)


def panel(m, origin, du, dv, nu, nv, col, out, shade=1.0):
    """平面分格：origin 起沿 du 分 nu 格、沿 dv 分 nv 格；col(i, k) 给颜色或二元组，shade 为常量或 (起, 止) 沿 dv 渐变。"""
    o, du, dv = np.asarray(origin, float), np.asarray(du, float), np.asarray(dv, float)
    for i in range(nu):
        for k in range(nv):
            a = o + du * i / nu + dv * k / nv
            b, d = a + du / nu, a + dv / nv
            if isinstance(shade, tuple):
                s0 = shade[0] + (shade[1] - shade[0]) * k / nv
                s1 = shade[0] + (shade[1] - shade[0]) * (k + 1) / nv
                s = [s0, s0, s1, s1]
            else:
                s = shade
            m.quad(col(i, k), [a, b, b + dv / nv, d], out, s)


def lathe(m, prof, n, color, shade, c=(0.0, 0.0), phase=0.0):
    """竖直回转体：prof 为 [(y, 半径)] 或 [(y, 半径, 圆心x, 圆心z)]，逐环连成带。"""
    rings, centers = [], []
    for p in prof:
        cx, cz = (p[2], p[3]) if len(p) > 2 else c
        rings.append(ngon((cx, cz), p[1], n, phase, p[0]))
        centers.append((cx, p[0], cz))
    m.loft(rings, color, shade=shade, centers=centers)
    return rings


def weave(c, k, j, lo=0.86, hi=1.0):
    """篾编：每格按对角线拆两片、深浅随行列交错，读成人字纹。"""
    a, b = tone(c, lo), tone(c, hi)
    return (a, b) if (j + k) % 2 else (b, a)


def oval(cx, cz, rx, rz, y, n, yaw):
    th = 2 * pi * np.arange(n) / n
    lx, lz = rx * np.cos(th), rz * np.sin(th)
    return np.stack([cx + lx * cos(yaw) - lz * sin(yaw), np.full(n, float(y)), cz + lx * sin(yaw) + lz * cos(yaw)], -1)


def hen(m, cx, cz, yaw, feather):
    """笼里一只母鸡：椭圆身子上收，头前伸带红冠和喙，尾羽上翘。"""
    prof = [(0.092, 0.08, 0.06), (0.16, 0.145, 0.1), (0.245, 0.135, 0.095), (0.29, 0.07, 0.06)]
    rings = [oval(cx, cz, rx, rz, y, 6, yaw) for y, rx, rz in prof]
    m.loft(rings, lambda k, j: tone(feather, 0.85 if j % 2 else 1.0), shade=[0.6, 0.95, 1.05, 1.12],
           centers=[(cx, y, cz) for y, _, _ in prof])
    m.disk(rings[-1], (cx, 0.305, cz), (0, 1, 0), [], (0.0, tone(feather, 1.08), 1.2), shade=1.1)
    d = np.array([cos(yaw), 0.0, sin(yaw)])
    side = np.array([-sin(yaw), 0.0, cos(yaw)])
    hp = np.array([cx, 0.0, cz]) + d * 0.135
    h0 = oval(hp[0], hp[2], 0.042, 0.036, 0.27, 4, yaw + pi / 4)
    h1 = oval(hp[0], hp[2], 0.036, 0.031, 0.37, 4, yaw + pi / 4)
    m.loft([h0, h1], lambda k, j: tone(feather, 0.95 if j % 2 else 1.05), shade=[0.95, 1.1],
           centers=[(hp[0], 0.27, hp[2]), (hp[0], 0.37, hp[2])])
    m.poly(tone(feather, 1.1), h1, (0, 1, 0), 1.18)
    comb = 0xC4442E
    m.poly(comb, [hp + (0, 0.37, 0) - d * 0.025, hp + (0, 0.37, 0) + d * 0.025, hp + (0, 0.415, 0)], side, 1.15)
    tip = hp + d * 0.085 + (0, 0.33, 0)
    m.poly(0xE0A040, [hp + d * 0.034 + side * 0.014 + (0, 0.34, 0), hp + d * 0.034 - side * 0.014 + (0, 0.34, 0), tip], (0, 1, 0), 1.15)
    tail = np.array([cx, 0.0, cz]) - d * 0.12
    m.poly(tone(feather, 0.72), [tail + side * 0.05 + (0, 0.22, 0), tail - side * 0.05 + (0, 0.22, 0), tail - d * 0.08 + (0, 0.36, 0)],
           -d + (0, 0.6, 0), 1.0)


def chicken_coop(m, variant):
    """鸡笼：榆木底板铺着稻草，竹桩与绳色桩相间围一圈，上框带倒角、七根顶条，顶上压块木盖和铁扣；笼里蹲只母鸡。"""
    elm, bamboo, cord, reed, timber, iron, straw = 0xA56840, 0xC98D50, 0x885535, 0xE3B669, 0x744831, 0x33423F, 0xD9A44E
    block(m, -0.6, 0.6, 0.0, 0.092, -0.4, 0.4, lambda j: (tone(elm, 0.84), tone(elm, 0.95)) if j % 2 == 0 else tone(elm, 0.9),
          top=False, shade=(0.75, 0.92))
    panel(m, (-0.6, 0.092, -0.4), (1.2, 0, 0), (0, 0, 0.8), 4, 2,
          lambda i, k: tone(mix(straw, elm, (0.15, 0.45, 0.3)[(i + 2 * k) % 3]), 0.9), (0, 1, 0), 0.86)
    for s in (-1, 1):
        for i in range(-2, 3):
            x, z = i * 0.2685, s * 0.358
            col = bamboo if i % 2 else cord
            block(m, x - 0.027, x + 0.027, 0.092, 0.64, z - 0.018, z + 0.018,
                  lambda j, col=col: tone(col, 0.85 if j % 2 else 1.0), top=False, shade=(0.75, 1.02))
        for i in (-1, 1):
            x, z = s * 0.537, i * 0.1193
            block(m, x - 0.027, x + 0.027, 0.092, 0.64, z - 0.018, z + 0.018,
                  lambda j: tone(bamboo, 0.85 if j % 2 else 1.0), top=False, shade=(0.75, 1.02))
    for s in (-1, 1):
        block(m, -0.6, 0.6, 0.64, 0.712, s * 0.362 - 0.038, s * 0.362 + 0.038,
              lambda j: (tone(reed, 0.86), tone(reed, 0.96)) if j % 2 == 0 else tone(reed, 0.9), top=tone(reed, 1.05),
              bevel=0.01, bevel_color=tone(reed, 1.12), shade=(0.85, 1.0))
        block(m, s * 0.555 - 0.045, s * 0.555 + 0.045, 0.64, 0.712, -0.324, 0.324, lambda j: tone(reed, 0.9),
              top=tone(reed, 1.05), shade=(0.85, 1.0), skip=(0, 2))
    for i, x in enumerate((-0.42, -0.276, -0.132, 0.012, 0.156, 0.3, 0.444)):
        c = bamboo if i % 2 else reed

        def slat_top(r, c=c):
            m.quad((tone(c, 1.0), tone(c, 0.9)), r, (0, 1, 0), 1.08)

        block(m, x - 0.0318, x + 0.0318, 0.64, 0.712, -0.324, 0.324, lambda j, c=c: tone(c, 0.85), shade=(0.8, 0.95),
              skip=(0, 2), top_fn=slat_top)
    # 木盖：两块板中间一道缝，掉漆处露浅木。
    x0, x1, z0, z1 = -0.192, 0.336, -0.232, 0.232

    def cover_top(r):
        x0b, x1b, z0b, z1b = r[0][0], r[1][0], r[0][2], r[2][2]
        zm = (z0b + z1b) / 2
        y = r[0][1]
        m.quad(tone(timber, 1.0), [(x0b, y, z0b), (x1b, y, z0b), (x1b, y, zm - 0.008), (x0b, y, zm - 0.008)], (0, 1, 0), 1.08)
        m.quad(tone(timber, 0.6), [(x0b, y, zm - 0.008), (x1b, y, zm - 0.008), (x1b, y, zm + 0.008), (x0b, y, zm + 0.008)], (0, 1, 0), 1.0)
        m.quad(tone(mix(timber, elm, 0.35), 1.0), [(x0b, y, zm + 0.008), (x1b, y, zm + 0.008), (x1b, y, z1b), (x0b, y, z1b)],
               (0, 1, 0), 1.08)

    block(m, x0, x1, 0.712, 0.776, z0, z1, lambda j: tone(timber, 0.85 if j % 2 else 0.95), bevel=0.012,
          bevel_color=tone(timber, 1.15), shade=(0.85, 1.0), top_fn=cover_top)
    rust = 0x9A5A3C
    block(m, -0.042, 0.186, 0.776, 0.8, -0.208, -0.128, lambda j: (lin(iron), lin(rust)) if j == 0 else tone(iron, 0.9),
          top=lambda j: (tone(iron, 1.2)), shade=(0.9, 1.0))
    feather = (0xEDE4CF, 0xC0703C, 0xEDE4CF)[variant % 3]
    hen(m, -0.33 + m.rng.uniform(-0.02, 0.02), m.rng.uniform(-0.05, 0.05), m.rng.uniform(-0.4, 0.4) + (pi if variant % 2 else 0.0),
        feather)


def grain_bin(m, variant):
    """竹编粮囤：石脚、榆木托圈，篾身人字纹上下两道绳箍，木檐、草顶、篾帽和绳结收顶；脚下返潮压暗、带青苔。"""
    stone, elm, bamboo, cord, reed, timber, straw = 0x8A8780, 0xA56840, 0xC98D50, 0x885535, 0xE3B669, 0x744831, 0xD9A44E
    prof = [(0.0, 0.355), (0.148, 0.37), (0.152, 0.432), (0.235, 0.432), (0.245, 0.405), (0.5, 0.418), (0.505, 0.438),
            (0.56, 0.438), (0.568, 0.422), (0.78, 0.432), (0.982, 0.422), (0.99, 0.438), (1.04, 0.438), (1.048, 0.418),
            (1.195, 0.414), (1.2, 0.45), (1.262, 0.45), (1.275, 0.435), (1.345, 0.38), (1.36, 0.28), (1.44, 0.13),
            (1.49, 0.1)]
    moss = set(int(v) for v in m.rng.choice(10, 3, replace=False))

    def col(k, j):
        if k == 0:
            return mix(stone, MOSS, 0.5) if j in moss else ((tone(stone, 0.85), tone(stone, 1.0)) if j % 2 else tone(stone, 0.92))
        if k in (1, 2, 3):
            return tone(elm, 1.12 if k == 3 else (0.95 if j % 2 else 1.02))
        if k == 4:
            return weave(bamboo, k, j)
        if k in (5, 6, 7, 10, 11, 12):
            return tone(cord, 1.15 if k in (7, 12) else (0.9 if j % 2 else 1.0))
        if k in (8, 9):
            return weave(reed, k, j, 0.82, 0.97)
        if k == 13:
            return weave(bamboo, k, j)
        if k in (14, 15, 16):
            return tone(timber, 1.18 if k == 16 else (0.9 if j % 2 else 1.0))
        if k == 17:
            return (tone(straw, 0.85), tone(straw, 1.05)) if j % 2 else tone(straw, 0.95)
        if k == 18:
            return tone(straw, 0.75)
        if k == 19:
            return weave(reed, k, j, 0.85, 1.0)
        return tone(cord, 0.95 if j % 2 else 1.08)

    shade = [0.7, 0.78, 0.8, 0.92, 1.0, 0.88, 0.85, 0.95, 1.02, 1.0, 1.0, 0.9, 1.0, 1.05, 1.02, 0.9, 1.02, 1.08, 1.12,
             1.0, 1.15, 1.1]
    rings = lathe(m, prof, 10, col, shade, phase=pi / 10)
    m.disk(rings[-1], (0.0, 1.5, 0.0), (0, 1, 0), [], (0.0, lambda j: tone(cord, 1.05 if j % 2 else 0.95), 1.2), shade=1.1)


def basket_stack(m, variant):
    """竹篓摞：下篓带绳箍和浅色篓沿，上篓错开摞着、扣一只木盖；篾身人字纹，篓沿压亮。"""
    b1, b2, b3, cord, reed, lid = 0xB78044, 0xC98D50, 0xC08441, 0x885535, 0xE3B669, 0x775134
    lo = [(0.0, 0.37, 0.0, 0.0), (0.34, 0.41, 0.0, 0.0), (0.345, 0.475, 0.0, 0.0), (0.418, 0.475, 0.0, 0.0),
          (0.425, 0.43, 0.025, 0.0), (0.735, 0.44, 0.025, 0.0), (0.742, 0.49, 0.0, 0.0), (0.825, 0.49, 0.0, 0.0),
          (0.828, 0.41, 0.0, 0.0)]

    def col_lo(k, j):
        if k == 0:
            return weave(b1, k, j)
        if k in (1, 2, 3):
            return tone(cord, 1.12 if k == 3 else (0.9 if j % 2 else 1.0))
        if k == 4:
            return weave(b2, k, j)
        return tone(reed, 1.12 if k == 7 else (0.9 if j % 2 else 1.0))

    rings = lathe(m, lo, 10, col_lo, [0.72, 0.9, 0.85, 0.95, 1.0, 1.0, 0.95, 1.05, 1.12], phase=pi / 10)
    m.disk(rings[-1], (0.0, 0.828, 0.0), (0, 1, 0), [], (0.0, tone(b2, 0.55), 0.6), shade=0.75)
    up = [(0.828, 0.37), (1.06, 0.4), (1.065, 0.445), (1.158, 0.445), (1.164, 0.4), (1.168, 0.345), (1.196, 0.335)]

    def col_up(k, j):
        if k == 0:
            return weave(b3, k, j)
        if k in (1, 2, 3):
            return tone(reed, 1.12 if k == 3 else (0.9 if j % 2 else 1.0))
        return tone(lid, 1.1 if k == 4 else (0.9 if j % 2 else 1.0))

    rings = lathe(m, up, 10, col_up, [0.8, 1.0, 0.95, 1.05, 1.12, 1.0, 1.08], c=(-0.044, 0.0), phase=pi / 10)
    m.disk(rings[-1], (-0.044, 1.2, 0.0), (0, 1, 0), [], (0.0, lambda j: tone(lid, 1.1 if j % 2 else 0.95), 1.2), shade=1.1)


def creel(m, variant):
    """渔具篓：绳缠篓脚、鼓腹篾编，木沿一圈，篓口压着叠好的渔网，网上两只浮子一红一白。"""
    cord, bamboo, timber, reed, aqua = 0x885535, 0xC98D50, 0x744831, 0xE3B669, 0x527D77
    prof = [(0.0, 0.27), (0.16, 0.3), (0.17, 0.33), (0.34, 0.375), (0.505, 0.36), (0.51, 0.39), (0.57, 0.39), (0.575, 0.335),
            (0.6055, 0.322)]

    def col(k, j):
        if k == 0:
            return tone(cord, 0.85 if j % 2 else 1.0)
        if k in (1, 2, 3):
            return weave(bamboo, k, j)
        if k in (4, 5, 6):
            return tone(timber, 1.18 if k == 6 else (0.9 if j % 2 else 1.0))
        return tone(reed, 0.9 if j % 2 else 1.0)

    rings = lathe(m, prof, 10, col, [0.72, 0.8, 0.82, 1.0, 1.02, 0.9, 1.0, 1.1, 1.05], phase=pi / 10)
    m.disk(rings[-1], (0.0, 0.61, 0.0), (0, 1, 0), [], (0.0, tone(reed, 0.7), 0.8), shade=0.95)

    def net_top(r):
        panel(m, r[0], r[1] - r[0], r[3] - r[0], 3, 2, lambda i, k: (tone(aqua, 1.05), tone(aqua, 0.82)) if (i + k) % 2
              else (tone(aqua, 0.85), tone(aqua, 1.1)), (0, 1, 0), 1.08)

    block(m, -0.244, 0.156, 0.6055, 0.6468, -0.164, 0.164, lambda j: tone(aqua, 0.82 if j % 2 else 0.92), bevel=0.012,
          bevel_color=tone(aqua, 1.0), shade=(0.85, 1.0), top_fn=net_top)
    for k, (x, a, b) in enumerate(((-0.148, 0xE8CDA0, 0xD17941), (0.06, 0xD17941, 0xE8CDA0))):
        z = m.rng.uniform(-0.04, 0.04)
        rings = lathe(m, [(0.6468, 0.052, x, z), (0.672, 0.058, x, z), (0.694, 0.054, x, z)], 6,
                      lambda kk, j, a=a, b=b: tone(a if kk == 0 else b, 0.9 if j % 2 else 1.0), [0.9, 1.0, 1.08])
        m.disk(rings[-1], (x, 0.7, z), (0, 1, 0), [], (0.0, tone(b, 1.1), 1.2), shade=1.08)


def zdisc(m, cx, cy, rx, ry, zb, zf, n, side, face, phase=0.0, face_shade=1.1):
    """贴在板面上的圆片（沿 z 凸出）：侧边一圈 + 正面扇形；不建贴板那面。"""
    sg = 1.0 if zf > zb else -1.0
    th = phase + 2 * pi * np.arange(n) / n
    ring = lambda z: np.stack([cx + rx * np.cos(th), cy + ry * np.sin(th), np.full(n, z)], -1)  # noqa: E731
    A, B = ring(zb), ring(zf)
    m.loft([A, B], side, shade=[0.85, 1.0], axis=(0, 0, sg), centers=[(cx, cy, zb), (cx, cy, zf)])
    m.disk(B, (cx, cy, zf), (0, 0, sg), [], (0.0, face, face_shade), shade=1.0)


def hunting_sign(m, variant):
    """禁猎告示牌：石墩、木柱，杉木板顶压深色檐；正面旧纸上红色禁行圆牌、白杠和两行字，背面墨绿底配白爪印、两侧草绳。"""
    dark, bark, cedar, paper, pine, straw, red = 0x514238, 0x694833, 0x98603E, 0xECD7AC, 0x405E48, 0xDCA753, 0xBD5140
    block(m, -0.21, 0.21, 0.0, 0.22, -0.15, 0.15, lambda j: (tone(dark, 0.9), mix(dark, MOSS, 0.4)) if j == 0 else tone(dark, 0.95),
          top=tone(dark, 1.15), bevel=0.02, bevel_color=tone(dark, 1.25), shade=(0.75, 0.95))
    block(m, -0.08625, 0.08625, 0.22, 0.96, -0.078, 0.078, lambda j: (tone(bark, 0.9), tone(bark, 1.08)) if j % 2 == 0
          else tone(bark, 0.85), top=False, shade=(0.8, 1.0))
    block(m, -0.7125, 0.7125, 0.96, 1.82, -0.048, 0.048, lambda j: tone(cedar, 0.9 if j % 2 else 1.0), top=False, shade=(0.85, 1.0))
    block(m, -0.75, 0.75, 1.82, 2.0, -0.15, 0.15, lambda j: (tone(dark, 0.95), tone(dark, 1.05)) if j % 2 == 0 else tone(dark, 0.9),
          top=tone(dark, 1.12), bevel=0.03, bevel_color=tone(mix(dark, cedar, 0.3), 1.15), shade=(0.85, 1.0))
    # 正面旧纸：边上泛黄、雨水往下拖出深痕。
    block(m, -0.645, 0.645, 1.03, 1.75, -0.075, -0.048, lambda j: tone(paper, 0.85), top=tone(paper, 0.95), shade=(0.85, 1.0),
          skip=(0, 2))
    stain = int(m.rng.integers(4))
    panel(m, (-0.645, 1.03, -0.075), (1.29, 0, 0), (0, 0.72, 0), 4, 2,
          lambda i, k: (tone(paper, 0.78), tone(paper, 0.95)) if (i == stain and k == 0)
          else (tone(paper, 0.92 if (i + k) % 2 else 1.0)), (0, 0, -1), (0.9, 1.05))
    zdisc(m, -0.2595, 1.39, 0.2813 / cos(pi / 12), 0.28 / cos(pi / 12), -0.075, -0.108, 12, tone(red, 0.8),
          lambda j: tone(red, 0.95 if j % 2 else 1.05), phase=pi / 12)
    block(m, -0.447, -0.072, 1.33, 1.45, -0.15, -0.108, lambda j: tone(paper, 0.9), top=tone(paper, 1.05), shade=(0.9, 1.0),
          skip=(2,))
    for (xa, xb, ya, yb, c) in ((0.1135, 0.5255, 1.43, 1.54, pine), (0.24, 0.525, 1.23, 1.32, cedar)):
        block(m, xa, xb, ya, yb, -0.105, -0.075, lambda j, c=c: tone(c, 0.85), top=tone(c, 1.05), shade=(0.9, 1.0), skip=(0, 2))
        panel(m, (xa, ya, -0.105), (xb - xa, 0, 0), (0, yb - ya, 0), 4, 1,
              lambda i, k, c=c: tone(c, 1.0 if i % 2 else 0.78), (0, 0, -1), 1.0)
    # 背面：墨绿底、白爪印、两条草绳。
    block(m, -0.645, 0.645, 1.03, 1.75, 0.048, 0.075, lambda j: (tone(pine, 0.9), tone(pine, 1.05)) if j == 2 else tone(pine, 0.85),
          top=tone(pine, 1.05), shade=(0.85, 1.0), skip=(0,))
    zdisc(m, 0.0, 1.24, 0.2175 / cos(pi / 8), 0.15 / cos(pi / 8), 0.075, 0.108, 8, tone(paper, 0.85),
          lambda j: tone(paper, 0.95 if j % 2 else 1.02), phase=pi / 8)
    for s in (-1, 1):
        zdisc(m, s * 0.108, 1.564, 0.087, 0.116 / sin(pi / 3), 0.075, 0.108, 6, tone(paper, 0.85), tone(paper, 1.0), phase=0.0)
        zdisc(m, s * 0.306, 1.432, 0.069, 0.098 / sin(pi / 3), 0.075, 0.108, 6, tone(paper, 0.85), tone(paper, 0.97), phase=0.0)
        block(m, s * 0.531 - 0.036, s * 0.531 + 0.036, 1.12, 1.66, 0.075, 0.099,
              lambda j: (tone(straw, 0.85), tone(straw, 1.05)) if j == 2 else tone(straw, 0.9), top=tone(straw, 1.1),
              shade=(0.9, 1.0), skip=(0,))


def chamfer_rect(hx, hz, c, y, cx=0.0):
    return np.array([(cx + hx, y, -hz + c), (cx + hx, y, hz - c), (cx + hx - c, y, hz), (cx - hx + c, y, hz), (cx - hx, y, hz - c),
                     (cx - hx, y, -hz + c), (cx - hx + c, y, -hz), (cx + hx - c, y, -hz)], float)


def tipped_cart(m, variant):
    """翻在灰里的料车：灰堆托着倒扣的车斗，斗沿铜黄磕出凹痕，斗身锈红、残着原漆，底盘钢架两道加强筋，车轴朝天、四只胎面朝上，底盘上落了一摊灰。"""
    ash, concrete, grit, tread, brass, oxide, steel = 0xD5CFC1, 0xB1AA9C, 0x857B6D, 0x423E38, 0xC98D50, 0x995D41, 0x425957
    paint = (0x77805B, 0xD17941, 0x527584)[variant % 3]
    rings = [chamfer_rect(1.0, 0.6, 0.12, 0.0), chamfer_rect(0.985, 0.59, 0.11, 0.1), chamfer_rect(0.96, 0.565, 0.1, 0.16)]
    m.loft(rings, lambda k, j: (tone(ash, 0.88), tone(grit, 1.15)) if (j + k) % 3 == 0 else tone(ash, 0.95 if j % 2 else 1.0),
           shade=[0.8, 0.95, 0.9])
    dent = int(m.rng.integers(4))
    block(m, -1.0, 1.0, 0.16, 0.31, -0.576, 0.576, lambda j: (tone(brass, 0.8), tone(brass, 0.98)) if j == dent else tone(brass, 0.92 if j % 2 else 1.0),
          top=tone(mix(brass, oxide, 0.3), 1.0), bevel=0.015, bevel_color=tone(brass, 1.15), shade=(0.8, 0.98))

    def body(i, k):
        r = m.rng.random()
        if r < 0.45:
            return (tone(oxide, 0.85), tone(mix(oxide, paint, 0.7), 1.0))
        return (tone(oxide, 0.95), tone(oxide, 0.82)) if i % 2 else tone(mix(oxide, paint, 0.25), 0.95)

    for s in (-1, 1):
        panel(m, (-0.9, 0.31, s * 0.498), (1.8, 0, 0), (0, 0.23, 0), 4, 1, body, (0, 0, s), (0.85, 1.0))
        panel(m, (s * 0.9, 0.31, -0.498), (0, 0, 0.996), (0, 0.23, 0), 2, 1, body, (s, 0, 0), (0.85, 1.0))
    m.quad(tone(oxide, 1.0), rect(-0.9, 0.9, -0.498, 0.498, 0.54), (0, 1, 0), 1.05)

    def chassis_top(r):
        m.quad((tone(steel, 1.05), tone(mix(steel, oxide, 0.5), 1.0)), r, (0, 1, 0), 1.08)

    block(m, -0.82, 0.82, 0.54, 0.66, -0.564, 0.564, lambda j: tone(steel, 0.9 if j % 2 else 1.0), bevel=0.015,
          bevel_color=tone(steel, 1.25), shade=(0.85, 1.0), top_fn=chassis_top)
    for z in (-0.2, 0.2):
        beam(m, (-0.72, 0.6775, z), (0.72, 0.6775, z), 0.05, 0.035, lambda j: tone(steel, 1.3 if j == 2 else 1.05), caps=(True, True))
    # 底盘上落的灰：低矮的一摊，中间略鼓。
    mx, mz = m.rng.uniform(-0.15, 0.15), m.rng.uniform(-0.1, 0.1)
    ph = m.rng.uniform(0, pi)
    ring0 = ngon((mx, mz), (0.3, 0.22), 7, ph, 0.66)
    ring1 = ngon((mx, mz), (0.2, 0.15), 7, ph + 0.2, 0.71)
    m.loft([ring0, ring1], lambda k, j: tone(ash, 0.92 if j % 2 else 1.0), shade=[0.95, 1.08])
    m.disk(ring1, (mx, 0.74, mz), (0, 1, 0), [], (0.0, lambda j: tone(ash, 1.05 if j % 2 else 0.98), 1.18), shade=1.08)
    th = pi / 12 + 2 * pi * np.arange(12) / 12
    for x in (-0.58, 0.58):
        rod(m, (x, 0.73, -0.37), (x, 0.73, 0.37), 0.07, 6, lambda j: tone(grit, 0.85 if j % 2 else 1.05), phase=pi / 6)
        for s in (-1, 1):
            ring = lambda z: np.stack([x + 0.18 / cos(pi / 12) * np.cos(th), 0.83 + 0.17 / cos(pi / 12) * np.sin(th), np.full(12, z)], -1)  # noqa: E731
            A, B = ring(s * 0.348), ring(s * 0.564)
            m.loft([A, B], lambda k, j: (tone(tread, 0.8), tone(tread, 1.05)) if j % 2 else tone(tread, 0.95), shade=[0.95, 1.05],
                   axis=(0, 0, s), centers=[(x, 0.83, s * 0.348), (x, 0.83, s * 0.564)])
            m.disk(B, (x, 0.83, s * 0.564), (0, 0, s), [], (0.0, lambda j: tone(tread, 1.08 if j % 2 else 0.98), 0.9), shade=1.0)
            m.disk(A, (x, 0.83, s * 0.348), (0, 0, -s), [], (0.0, tone(tread, 0.8), 0.75), shade=0.9)
            zdisc(m, x, 0.83, 0.0864, 0.078 / sin(pi / 3), s * 0.564, s * 0.6, 6, tone(concrete, 0.85),
                  lambda j: tone(mix(concrete, oxide, 0.3 if j % 3 == 0 else 0.0), 1.05), phase=0.0)


def veg_dryer(m, variant):
    """晒菜竹匾架：四腿两撑、榆木搭头，两根竹杠架着两只圆匾；匾沿压亮、匾底篾编，一匾红椒一匾萝卜干，椒蒂留绿。"""
    timber, elm, bamboo, cord, reed = 0x744831, 0xA56840, 0xC98D50, 0x885535, 0xE3B669
    for sx in (-1, 1):
        for sz in (-1, 1):
            block(m, sx * 0.936 - 0.054, sx * 0.936 + 0.054, 0.0, 0.6825, sz * 0.391 - 0.054, sz * 0.391 + 0.054,
                  lambda j: tone(timber, 0.85 if j % 2 else 1.0), top=False, shade=(0.72, 1.0))
        beam(m, (sx * 0.936, 0.22, -0.337), (sx * 0.936, 0.22, 0.337), 0.05, 0.05, lambda j: tone(elm, 1.12 if j == 2 else 0.9),
             caps=(False, False))
        block(m, sx * 0.936 - 0.072, sx * 0.936 + 0.072, 0.6825, 0.756, -0.528, 0.528, lambda j: tone(elm, 0.88 if j % 2 else 1.0),
              top=tone(elm, 1.08), bevel=0.01, bevel_color=tone(elm, 1.2), shade=(0.85, 1.0))
    for s in (-1, 1):
        cane(m, (-1.2, 0.79275, s * 0.276), (1.2, 0.79275, s * 0.276), 0.096, 0.0735, 4, (bamboo, 0xD9A25E))
    for s in (-1, 1):
        cx = s * 0.6
        prof = [(0.8295, 0.52), (0.85, 0.555), (0.903, 0.56), (0.97, 0.55), (0.9765, 0.515), (0.955, 0.47)]

        def col(k, j):
            if k <= 1:
                return tone(cord, 0.88 if j % 2 else 1.0)
            if k == 2:
                return weave(reed, k, j, 0.85, 1.0)
            if k == 3:
                return tone(reed, 1.12)
            return tone(bamboo, 0.7 if j % 2 else 0.78)

        rings = lathe(m, prof, 10, col, [0.8, 0.85, 0.9, 1.05, 1.12, 0.82], c=(cx, 0.0), phase=pi / 10)
        m.disk(rings[-1], (cx, 0.955, 0.0), (0, 1, 0), [], (0.0, lambda j: tone(bamboo, 0.8 if j % 2 else 0.92), 0.95), shade=0.85)
        for i in range(-2, 3):
            x, z = cx + 0.0312 * (i % 2), i * 0.1464
            half = (0.25 - 0.035 * abs(i)) * 1.2
            if s < 0:
                a, b, cap = (0xB7462D, 0xD5542E)[i % 2], 0x8E2E22, 0x6A7A3A
            else:
                a, b, cap = (0xE8CDA0, 0xF3D898)[i % 2], 0xC9A870, 0xD8BC88
            yc = 0.985 + 0.01 * (i % 2)
            beam(m, (x - half, yc, z), (x + half, yc, z), 0.07, 0.06, lambda j, a=a, b=b: (tone(a, 1.0), tone(b, 1.0)) if j == 2 else tone(a, 0.85),
                 caps=(True, True), cap_color=cap)


def net_rack(m, variant):
    """晾网架：两块石脚、两根木柱、竹横梁，梁下挂网——经线靛青与水绿相间、纬线钢灰，底绳一侧吊五只浮子。"""
    stone, cord, bamboo, aqua, indigo, steel, reed, signal = 0x91877A, 0x885535, 0xC98D50, 0x527D77, 0x486574, 0x425957, 0xE3B669, 0xD17941
    for s in (-1, 1):
        block(m, s * 1.856 - 0.144, s * 1.856 + 0.144, 0.0, 0.24, -0.15, 0.15,
              lambda j: (tone(stone, 0.9), mix(stone, MOSS, 0.45)) if j == 0 else tone(stone, 0.92 if j % 2 else 1.0),
              top=tone(stone, 1.08), bevel=0.02, bevel_color=tone(stone, 1.18), shade=(0.72, 0.95))
        block(m, s * 1.856 - 0.058, s * 1.856 + 0.058, 0.24, 1.88, -0.0735, 0.0735,
              lambda j: (tone(cord, 0.88), tone(cord, 1.02)) if j % 2 == 0 else tone(cord, 0.85), top=False, shade=(0.8, 1.02))
    cane(m, (-2.0, 1.94, 0.0), (2.0, 1.94, 0.0), 0.159, 0.12, 5, (bamboo, 0xD9A25E))
    for i in range(13):
        x = (i - 6) * 0.27
        c = indigo if i % 2 else aqua
        beam(m, (x, 0.62, 0.021), (x, 1.88, 0.021), 0.02, 0.03, lambda j, c=c: tone(c, 1.0 if j % 2 else 0.85), caps=(False, False))
    for k, y in enumerate((0.66, 0.86, 1.06, 1.26, 1.46, 1.66)):
        beam(m, (-1.798, y, -0.021), (1.798, y, -0.021), 0.02, 0.025, lambda j: tone(steel, 1.2 if j == 2 else 0.95),
             caps=(False, False))
    for i, x in enumerate((-1.48, -0.74, 0.0, 0.74, 1.48)):
        a, b = (reed, signal) if (i + variant) % 2 else (signal, reed)
        block(m, x - 0.07, x + 0.07, 0.63, 0.75, -0.126, -0.042, lambda j, a=a, b=b: (tone(a, 0.9), tone(b, 1.0)) if j % 2 == 0 else tone(a, 0.85),
              top=tone(b, 1.08), shade=(0.85, 1.0))


def brick_stack(m, variant):
    """砖垛：青灰垫座上三层砖，每层左右两垛本色、中间一垛深色，侧面按砖行错缝两色；顶上两排散砖压着。"""
    slate, brick, stone, tile = 0x4C5D60, 0x797B76, 0x91877A, 0x697B7B
    warm = mix(brick, 0x9A6A50, 0.35)
    block(m, -1.0, 1.0, 0.0, 0.204, -0.5, 0.5, lambda j: (tone(slate, 0.85), tone(slate, 0.95)) if j % 2 == 0 else tone(slate, 0.9),
          top=tone(slate, 1.05), bevel=0.015, bevel_color=tone(slate, 1.18), shade=(0.72, 0.92))
    chip = (int(m.rng.integers(3)), int(m.rng.integers(3)))

    def course(c, k, jj, i):
        a, b = tone(c, 0.9 + 0.04 * ((k + jj) % 2)), tone(c, 1.02)
        if (i, jj + 1) == chip and k == 1:
            return (tone(c, 0.62), b)
        return (a, b) if (k + jj) % 2 else (b, a)

    for i, c in enumerate((warm if variant % 2 else brick, stone, tile)):
        y0, y1 = 0.204 + 0.252 * i, 0.456 + 0.252 * i
        sh = (0.8 + 0.06 * i, 0.9 + 0.06 * i)
        for jj in (-1, 0, 1):
            col = slate if jj == 0 else c
            x0, x1 = jj * 0.64 - 0.32, jj * 0.64 + 0.32
            for s in (-1, 1):
                panel(m, (x0, y0, s * 0.485), (x1 - x0, 0, 0), (0, y1 - y0, 0), 1, 3,
                      lambda a_, k, col=col, jj=jj, i=i: course(col, k, jj, i), (0, 0, s), sh)
            if jj:
                panel(m, (jj * 0.96, y0, -0.485), (0, 0, 0.97), (0, y1 - y0, 0), 1, 3,
                      lambda a_, k, col=col, jj=jj, i=i: course(col, k, jj + 1, i), (jj, 0, 0), sh)
            if i == 2:
                m.quad((tone(col, 1.05), tone(col, 0.95)), rect(x0, x1, -0.485, 0.485, y1), (0, 1, 0), 1.08)
    tops = [((-1.0, -0.5), (-0.466, -0.006), 1.2, tile, (1,)), ((-0.5, 0.0), (-0.466, -0.006), 1.2, brick, (1, 3)),
            ((0.0, 0.5), (-0.466, -0.006), 1.2, tile, (3,)), ((-0.75, -0.25), (-0.001, 0.469), 1.1736, stone, (1,)),
            ((-0.25, 0.25), (-0.001, 0.469), 1.1736, slate, (3,))]
    for (xa, xb), (za, zb), yt, c, skip in tops:
        def top_rows(r, c=c):
            panel(m, r[0], r[1] - r[0], r[3] - r[0], 1, 3, lambda a_, k: (tone(c, 1.05), tone(c, 0.93)) if k % 2 else (tone(c, 0.95), tone(c, 1.08)),
                  (0, 1, 0), 1.1)

        block(m, xa, xb, 0.96, yt, za, zb, lambda j, c=c: (tone(c, 0.9), tone(c, 1.0)) if j % 2 == 0 else tone(c, 0.88), shade=(0.92, 1.05),
              skip=skip, top_fn=top_rows)


@lru_cache(None)
def model_b(kind, variant, loot=False):
    seed = [zlib.crc32(kind.encode()), variant, int(loot)]
    m = Mesh(kind, seed)
    BUILD[kind](m, variant)
    return m.finish()


BUILD = {
    "柴火垛": woodpile,
    "树桩": stump,
    "竹篱菜畦": veggie_bed,
    "油桶垒的掩体": oil_drums,
    "石桌石凳": stone_table,
    "托盘摞": pallet_stack,
    "废钢丝绳卷": cable_reel,
    "自行车": bicycle,
    "打谷机": thresher,
    "原木拒马": log_barrier,
    "碎石袋矮墙": rubble_wall,
    "野杜鹃丛": azalea,
    "鸡笼": chicken_coop,
    "竹编粮囤": grain_bin,
    "禁猎告示牌": hunting_sign,
    "竹篓摞": basket_stack,
    "翻在灰里的料车": tipped_cart,
    "晒菜竹匾架": veg_dryer,
    "晾网架": net_rack,
    "水缸": water_jar,
    "砖垛": brick_stack,
    "渔具篓": creel,
}
PARTS_B = {k: (FACES[k], np.arange(FACES[k])) for k in BUILD}
