"""望月川外区的低多边形表面件。坐标沿用物件局部 X、离地高度和 Z，颜色按 sRGB 选取。"""

import itertools
from functools import lru_cache
from math import cos, pi, sin

import numpy as np

# 只替换这些原型中的指定面。保留轮组、灯、底盘、灯笼、货物、桌椅和支撑原面。
PARTS = {
    "小轿车": (408, np.r_[252:264, 336:408]),
    "观光电瓶车": (420, np.r_[384:420]),
    "集市摊棚": (580, np.r_[72:276]),
    "遮阳伞桌": (173, np.r_[88:173]),
}
IVORY, GOLD, INK, GLASS = 0xFFE8BD, 0xF5AE50, 0x27383C, 0x365567
PAINT = (0x7AAAB4, 0xC7674B, 0x688889, 0xE6B563, 0x829776, 0x60939F, 0xAEAFA7, 0x506979)
CLOTH = (0xCD5337, 0x387974, 0xD48536, 0xA34136)


def rgb(c):
    v = np.array([c >> 16, c >> 8 & 255, c & 255]) / 255.0
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


class Surface:
    def __init__(self):
        self.xyz, self.colors, self.shades = [], [], []

    def face(self, axis, color, *points, shade=1.0):
        # 带符号的主轴指定外法线。插值只画漆面与织物明暗，避免贴一层共面的小片。
        for i in range(1, len(points) - 1):
            tri = np.array([points[0], points[i], points[i + 1]])
            slope = np.cross(tri[1] - tri[0], tri[2] - tri[0])[abs(axis) - 1] * axis
            assert abs(slope) > 1e-9, (axis, tri)
            brightness = np.broadcast_to(shade, len(points))[[0, i, i + 1]]
            self.xyz.append(tri if slope > 0 else tri[::-1])
            self.shades.append(brightness if slope > 0 else brightness[::-1])
            self.colors.append(color)

    def top(self, x0, x1, z0, z1, y, color, shade=1.0):
        self.face(2, color, (x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1), shade=shade)

    def band(self, bottom, top, color, shade=1.0, z=0.0):
        # 下、上截面分别是左端、右端、半宽和高度。
        a, b, w, y = bottom
        c, d, v, h = top
        for s in (-1, 1):
            self.face(
                3 * s,
                color,
                (a, y, z + s * w),
                (b, y, z + s * w),
                (d, h, z + s * v),
                (c, h, z + s * v),
                shade=shade,
            )
        for s, x, u in [(-1, a, c), (1, b, d)]:
            self.face(s, color, (x, y, z - w), (x, y, z + w), (u, h, z + v), (u, h, z - v), shade=shade)


def sedan(m, variant, loot):
    # 可搜刮车保留原车漆和原金色乘色。车头朝 +X。
    body = 0x97C6D2 if loot else PAINT[variant % len(PAINT)]
    roof = IVORY if loot or variant % 3 else body
    # 车架、四轮着座的位置留口，避免与原底盘顶面争深度。
    for s in (-1, 1):
        m.face(
            -2,
            body,
            (s * 0.47, 0.38, -0.38),
            (s * 0.48, 0.38, -0.38),
            (s * 0.48, 0.38, 0.38),
            (s * 0.47, 0.38, 0.38),
        )
        t = (0.57 / 4.5) * 0.5 * (2.0 - 3.0**0.5)
        for a, b in [(-0.48, -0.305 - t), (-0.305 + t, 0.305 - t), (0.305 + t, 0.48)]:
            m.face(-2, body, (a, 0.38, s * 0.38), (b, 0.38, s * 0.38), (b, 0.38, s * 0.48), (a, 0.38, s * 0.48))
        m.face(
            -2,
            body,
            (-0.48, 0.38, s * 0.48),
            (0.48, 0.38, s * 0.48),
            (0.48, 0.38, s * 0.49),
            (-0.48, 0.38, s * 0.49),
        )
    for s in (-1, 1):

        def wall(x, y, z=s * 0.49):
            return x, y, z

        # 门缝、腰线和拉手直接分割侧板。
        edges = [-0.48, -0.341, -0.334, -0.282, -0.209, -0.073, -0.066, -0.025, 0.048, 0.244, 0.251, 0.48]
        for i, (a, b) in enumerate(itertools.pairwise(edges)):
            for y, h, tone in [
                (0.38, 0.516, body),
                (0.516, 0.543, IVORY if i in (3, 7) else body),
                (0.543, 0.602, body),
            ]:
                m.face(
                    s * 3,
                    INK if i in (1, 5, 9) else tone,
                    wall(a, y),
                    wall(b, y),
                    wall(b, h),
                    wall(a, h),
                    shade=(0.64, 0.64, 1.0, 1.0) if y == 0.38 else 0.94,
                )
        x = s * 0.48
        # 灯组原样保留，车头两灯间嵌入三道深色进气格。
        for a, b in [(-0.49, -0.4405), (-0.2355, 0.2355), (0.4405, 0.49)]:
            cuts = (0.45, 0.465, 0.495, 0.514, 0.544, 0.561, 0.585, 0.602) if a == -0.2355 else (0.45, 0.602)
            for i, (y, h) in enumerate(itertools.pairwise(cuts)):
                c = body
                if a == -0.2355 and 1 <= i <= 5:
                    c = (INK if i % 2 else 0xA1A99C) if s == 1 else (IVORY if i in (2, 3, 4) else INK)
                m.face(s, c, (x, y, a), (x, y, b), (x, h, b), (x, h, a))
        for z in (-1, 1):
            m.face(
                s,
                body,
                (x, 0.59, z * 0.2355),
                (x, 0.59, z * 0.4405),
                (x, 0.602, z * 0.4405),
                (x, 0.602, z * 0.2355),
            )
    m.band((-0.48, 0.48, 0.49, 0.602), (-0.47, 0.47, 0.462, 0.625), body, 1.16)
    # 引擎盖折线、舱盖边沿和行李箱。不在车窗下方保留看不见的水平面。
    for s in (-1, 1):
        m.top(-0.47, 0.47, s * 0.431, s * 0.462, 0.625, body, 0.88)
    for a, b in [(-0.47, -0.354), (0.266, 0.47)]:
        for z, v, light in [
            (-0.431, -0.35, 0.87),
            (-0.35, -0.33, 1.24),
            (-0.33, 0.33, 1.0),
            (0.33, 0.35, 1.24),
            (0.35, 0.431, 0.87),
        ]:
            m.top(a, b, z, v, 0.625, body, light)
    # 保留原两级玻璃体的尺寸，在原有硬盒以内收口。带色阶的风挡、窗柱和玻璃压条。
    levels = [
        (-0.354, 0.266, 0.431, 0.625),
        (-0.329, 0.237, 0.421, 0.782),
        (-0.29, 0.18, 0.421, 0.782),
        (-0.283, 0.173, 0.406, 0.939),
    ]
    for a, b in [(-0.329, -0.29), (0.18, 0.237)]:
        m.top(a, b, -0.421, 0.421, 0.782, GLASS, 1.24)
    for s in (-1, 1):
        for k in (0, 2):
            a, b, w, y = levels[k]
            c, d, v, h = levels[k + 1]
            x, u = (a, c) if s == -1 else (b, d)
            for z, t, col in [
                (-1, -0.91, body),
                (-0.91, -0.85, INK),
                (-0.85, 0.85, GLASS),
                (0.85, 0.91, INK),
                (0.91, 1, body),
            ]:
                m.face(
                    s,
                    col,
                    (x, y, z * w),
                    (x, y, t * w),
                    (u, h, t * v),
                    (u, h, z * v),
                    shade=(0.63, 0.76, 1.44, 1.22) if col == GLASS else 1.0,
                )
            edges = [
                (a, c),
                (a + 0.028, c + 0.028),
                (-0.078, -0.078),
                (-0.052, -0.052),
                (b - 0.026, d - 0.026),
                (b, d),
            ]
            for i, ((l, r), (f, g)) in enumerate(itertools.pairwise(edges)):
                m.face(
                    3 * s,
                    GLASS if i in (1, 3) else body,
                    (l, y, s * w),
                    (f, y, s * w),
                    (g, h, s * v),
                    (r, h, s * v),
                    shade=(0.58, 0.64, 0.88, 0.86) if k == 0 else (0.86, 0.88, 1.36, 1.21),
                )
    m.face(
        -2,
        INK,
        (-0.285, 0.939, -0.4435),
        (0.175, 0.939, -0.4435),
        (0.175, 0.939, 0.4435),
        (-0.285, 0.939, 0.4435),
    )
    m.band((-0.285, 0.175, 0.4435, 0.939), (-0.282, 0.172, 0.437, 0.958), INK)
    m.band((-0.282, 0.172, 0.437, 0.958), (-0.269, 0.159, 0.404, 0.982), roof, 1.1)
    for s in (-1, 1):
        m.top(-0.269, 0.159, 0.2835 * s, 0.404 * s, 0.982, roof, 0.93)
    m.top(-0.269, -0.0725, -0.2835, 0.2835, 0.982, roof)
    m.top(0.0985, 0.159, -0.2835, 0.2835, 0.982, roof)
    m.band((-0.0725, 0.0985, 0.2835, 0.982), (-0.068, 0.094, 0.269, 1.0), INK)
    m.top(-0.068, 0.094, -0.269, 0.269, 1.0, GLASS, (0.64, 1.45, 1.15, 0.54))


def cart(m, variant):
    # 观光线车顶。中间的月牙徽记和侧边色带共用一块搪瓷板。
    line = (0xD36549, 0x387B80, 0xD5913E)[variant % 3]
    for a, b, width in [
        (-0.5, -0.4095, 0.5),
        (-0.3805, 0.3805, 0.5),
        (0.4095, 0.5, 0.5),
        (-0.4095, -0.3805, 0.4),
    ]:
        m.face(-2, INK, (a, 0.91, -width), (b, 0.91, -width), (b, 0.91, width), (a, 0.91, width))
    for s in (-1, 1):
        for a, b, w in [(-0.4095, -0.3805, 0.46), (0.3805, 0.4095, 0.42)]:
            m.face(-2, INK, (a, 0.91, s * w), (b, 0.91, s * w), (b, 0.91, s * 0.5), (a, 0.91, s * 0.5))
    m.band((-0.5, 0.5, 0.5, 0.91), (-0.5, 0.5, 0.5, 0.949), line)
    m.band((-0.5, 0.5, 0.5, 0.949), (-0.483, 0.483, 0.461, 0.98), IVORY)
    for s in (-1, 1):
        m.top(-0.483, 0.483, 0.3545 * s, 0.461 * s, 0.98, IVORY, 0.94)
        for a, b in [(-0.483, -0.395), (0.395, 0.483)]:
            m.top(a, b, 0.2495 * s, 0.3545 * s, 0.98, IVORY)
        z = s * 0.302
        m.band((-0.395, 0.395, 0.0525, 0.98), (-0.387, 0.387, 0.043, 1.0), line, z=z)
        m.top(-0.387, 0.387, z - 0.043, z + 0.043, 1.0, line, 1.06)
    # 两条金线在徽记处收住，月牙由内外弧围成，无悬空贴片。
    for s in (-1, 1):
        for a, b, c in [(-0.2495, -0.018, IVORY), (-0.018, 0.018, GOLD), (0.018, 0.2495, IVORY)]:
            m.top(s * 0.103, s * 0.483, a, b, 0.98, c)

    def ellipse(r):
        return [(r * 0.4 * cos(i * pi / 8), 0.98, r * sin(i * pi / 8)) for i in range(16)]

    ring = ellipse(0.235)
    for i, p in enumerate(ring):
        q = ring[(i + 1) % 16]
        corner = (0.103 * (1 if i < 4 or i >= 12 else -1), 0.98, 0.2495 * (1 if i < 8 else -1))
        m.face(2, IVORY, corner, p, q)
        if i % 4 == 0:
            m.face(
                2, IVORY, corner, p, (-corner[0], 0.98, corner[2]) if i % 8 else (corner[0], 0.98, -corner[2])
            )
    rim = ellipse(0.197)
    for i in range(16):
        m.face(2, line, ring[i - 1], ring[i], rim[i], rim[i - 1])

    # 外弧 270°，内弧 180°。两弧只在尖端相接，逐段对应，月牙两端不能折返。
    def inner(i):
        angle = pi / 2 + (i - 2) * pi / 12
        return (rim[2][0] * (1 + cos(angle)), 0.98, rim[2][2] * sin(angle))

    for i in range(2, 14):
        u, v = rim[i], rim[i + 1]
        if i == 2:
            m.face(2, GOLD, u, v, inner(i + 1))
        elif i == 13:
            m.face(2, GOLD, u, v, inner(i))
        else:
            m.face(2, GOLD, u, v, inner(i + 1), inner(i))
    opening = [inner(i) for i in range(2, 15)] + [rim[15], rim[0], rim[1]]
    for i, p in enumerate(opening):
        m.face(2, 0x366472, (0.027, 0.98, 0), opening[i - 1], p)


def stall(m, variant):
    # 棚骨、货台和两个吊灯沿用原件。垂布在灯座所在的两段保留平底。
    dyed = CLOTH[variant % 4]
    for a, b in [(-0.5, -0.4675), (-0.4025, 0.4025), (0.4675, 0.5)]:
        m.face(-2, 0x93442C, (a, 0.87, -0.435), (b, 0.87, -0.435), (b, 0.87, 0.435), (a, 0.87, 0.435))
    m.band((-0.5, 0.5, 0.06, 0.957), (-0.5, 0.5, 0.038, 1.0), 0xBD733B, (0.61, 0.61, 1.0, 1.0))
    m.top(-0.5, 0.5, -0.038, 0.038, 1.0, GOLD)
    for s in (-1, 1):
        for i in range(5):
            a, b = -0.5 + 0.2 * i, -0.3 + 0.2 * i
            color = IVORY if i % 2 else dyed
            bottom = 0.795 if i % 2 else 0.765
            low = bottom + (0.0 if i in (0, 4) else 0.013)
            lift = 0.008 if i in (0, 4) and s == -1 else 0.0
            for j in range(2):
                x0, x1 = a + 0.1 * j, a + 0.1 * (j + 1)
                # 棚面沿脊线向两侧放坡，布中下垂，伞边镶双色滚条。
                l, r = (0.0, 0.009) if j == 0 else (0.009, 0.0)
                sections = [
                    (0.06, 0.957, 0.0),
                    (0.31, 0.922, 1.0),
                    (0.36, 0.91, 0.8),
                    (0.448, 0.899, 0.68),
                    (0.47, 0.897, 0.64),
                    (0.5, 0.893, 0.6),
                ]
                for k, ((z, y, u), (w, h, v)) in enumerate(itertools.pairwise(sections)):
                    m.face(
                        2,
                        GOLD if k == 3 else color,
                        (x0, y - u * l, s * z),
                        (x1, y - u * r, s * z),
                        (x1, h - v * r, s * w),
                        (x0, h - v * l, s * w),
                        shade=(1.08, 0.86, 0.86, 1.08) if j == 0 else (0.86, 1.08, 1.08, 0.86),
                    )
                y0, y1 = (low, bottom) if j == 0 else (bottom, low)
                for sign, z in [(s, 0.5), (-s, 0.435)]:

                    def point(x, y, depth=s * z):
                        return x, y, depth

                    # 向内的一侧在横梁端面留口。灯笼上盖靠内沿着力，外沿向上折起。
                    truss = z == 0.435 and (i, j) in ((0, 0), (4, 1))
                    h0, h1 = (
                        (0.893 - 0.6 * l, 0.893 - 0.6 * r)
                        if z == 0.5
                        else ((0.83, 0.83) if truss else (0.87, 0.87))
                    )
                    if truss:
                        for left, right in [
                            (min(x0, x1), min(x0, x1) + (0.0325 if i == 0 else 0.0025)),
                            (max(x0, x1) - (0.0025 if i == 0 else 0.0325), max(x0, x1)),
                        ]:
                            m.face(
                                3 * sign,
                                color,
                                point(left, 0.83),
                                point(right, 0.83),
                                point(right, 0.87),
                                point(left, 0.87),
                                shade=0.66,
                            )
                    u, v = (y0 + lift, y1 + lift) if z == 0.5 else (y0, y1)
                    m.face(
                        3 * sign,
                        color,
                        point(x0, u + 0.013),
                        point(x1, v + 0.013),
                        point(x1, h1),
                        point(x0, h0),
                        shade=(0.93, 0.93, 0.66, 0.66),
                    )
                    m.face(
                        3 * sign, GOLD, point(x0, u), point(x1, v), point(x1, v + 0.013), point(x0, u + 0.013)
                    )
                m.face(
                    -2,
                    0x895133,
                    (x0, y0, s * 0.435),
                    (x1, y1, s * 0.435),
                    (x1, y1 + lift, s * 0.5),
                    (x0, y0 + lift, s * 0.5),
                )
            if i % 2 == 0:
                for axis, x in [(-1, a), (1, b)]:
                    h = 0.87 if abs(x) > 0.49 else 0.808
                    m.face(
                        axis,
                        dyed,
                        (x, low, s * 0.435),
                        (x, low + lift, s * 0.5),
                        (x, h, s * 0.5),
                        (x, h, s * 0.435),
                    )
        for d in (-1, 1):
            for (z, y, u), (w, h, v) in itertools.pairwise(sections):
                m.face(
                    d,
                    dyed,
                    (d * 0.5, 0.87, s * z),
                    (d * 0.5, 0.87, s * w),
                    (d * 0.5, h, s * w),
                    (d * 0.5, y, s * z),
                    shade=0.72,
                )
        m.face(
            s,
            dyed,
            (s * 0.5, 0.87, -0.06),
            (s * 0.5, 0.87, 0.06),
            (s * 0.5, 0.957, 0.06),
            (s * 0.5, 0.957, -0.06),
        )


def parasol(m, variant):
    # 原八角外沿内折出八片拼布，在内圈拼一道窄金边。
    color = CLOTH[variant % 4]
    for i in range(8):
        a, b = i * pi / 4, (i + 1) * pi / 4
        axis = 1 if cos((a + b) / 2) > 0 else -1
        if abs(sin((a + b) / 2)) > 0.7:
            axis = 3 if sin((a + b) / 2) > 0 else -3

        def arc(angle, r, h):
            return (r * cos(angle), h, r * sin(angle))

        cloth = IVORY if i % 2 else color
        profile = [
            (0.5, 0.84),
            (0.5, 0.865),
            (0.45, 0.873),
            (0.415, 0.888),
            (0.393, 0.895),
            (0.065, 0.961),
            (0.04, 0.967),
        ]
        for k, ((r, y), (v, h)) in enumerate(itertools.pairwise(profile)):
            c = GOLD if k in (3, 5) else cloth
            m.face(
                axis if k == 0 else 2,
                c,
                arc(a, r, y),
                arc(b, r, y),
                arc(b, v, h),
                arc(a, v, h),
                shade=(0.66, 0.66, 0.89, 0.89) if k == 0 else (0.86, 1.0, 1.14, 0.95),
            )
        m.face(2, 0x9C5A35, arc(a, 0.04, 0.967), arc(b, 0.04, 0.967), (0.0, 1.0, 0.0))

        def stem(d):
            r = 0.0195 / max(abs(cos(d)), abs(sin(d)))
            return arc(d, r, 0.84)

        m.face(-2, cloth, arc(a, 0.5, 0.84), arc(b, 0.5, 0.84), stem(b), stem(a), shade=0.69)


@lru_cache(None)
def model(kind, variant, loot):
    m = Surface()
    if kind == "小轿车":
        sedan(m, variant, loot)
    elif kind == "观光电瓶车":
        cart(m, variant)
    elif kind == "集市摊棚":
        stall(m, variant)
    elif kind == "遮阳伞桌":
        parasol(m, variant)
    else:
        raise ValueError(kind)
    xyz = np.array(m.xyz)
    assert (
        (abs(xyz[:, :, [0, 2]]) <= 0.500001).all() and xyz[:, :, 1].min() >= 0.0 and xyz[:, :, 1].max() <= 1.0
    )
    assert len(np.unique(np.round(xyz.mean(1), 7), axis=0)) == len(xyz), kind
    xyz[:, :, 1] -= 0.5
    colors = np.array([rgb(c) for c in m.colors])[:, None, :] * np.array(m.shades)[:, :, None]
    return xyz, colors
