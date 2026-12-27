# -*- coding: utf-8 -*-
"""末班编组站地坪：按原布局重画的全场底图（约 2 cm 一个像素）和材质权重。

产出（行 0 = 南边 Z -66，和 Unity 贴图的内存次序一致）：
  colour  (H, W, 3) uint8  sRGB 固有色：大块深浅、分块水泥、板缝、裂纹、磨掉一半的划线
  splat   (H/2, W/2, 4) uint8  水泥 / 煤渣柏油 / 碎石 / 干土 的权重，剩下的是草；着色器取最大的一种，再叠 5 mm 的细节层
细颗粒全在细节层里，这里只画看得出位置的东西。按 owner 2026-11-13 的意见：没有油污、黑斑、深色椭圆，做旧靠褪色和磨损。
坐标用三维原型的 (x, z)，函数里换成 Unity 的 Z = -z。
"""
from __future__ import annotations

import json
from pathlib import Path

import cv2
import numpy as np
from numba import njit, prange

from .detail import band, crackle, fbm

W, H = 8192, 6432                # 都是 4 的倍数，能直接压缩
X0, Z0, SX = -84.0, -66.0, 168.0
SZ = SX * H / W                  # 131.906：两个方向一样密
HW, HH = W // 2, H // 2
S = W / SX                       # 像素每米


class Domain:
    """一张地坪图盖住的范围。站内 2 cm 一个像素；站外走不到，8 cm 就够，靠细节层补。"""
    def __init__(self, x0, z0, sx, sz, w, h):
        self.x0, self.z0, self.sx, self.sz, self.w, self.h, self.s = x0, z0, sx, sz, w, h, w / sx

    def mask(self, scale=1):
        return Mask(self, scale)


def miter(land, by):
    """站界多边形整圈往外推 by 米。返回 f(点, 边号=None) → (位移, 边号)：边中间是外法线，转角是两条边的斜接向量，中间按路程插值。"""
    land = np.asarray(land, 'f8')
    if np.sum(land[:, 0] * np.roll(land[:, 1], -1) - np.roll(land[:, 0], -1) * land[:, 1]) < 0:
        land = land[::-1]
    a = land
    d = np.roll(land, -1, 0) - a
    ln = np.linalg.norm(d, axis=1)
    d = d / ln[:, None]
    n = np.stack([d[:, 1], -d[:, 0]], 1)
    p = np.roll(n, 1, 0)
    m = by * (n + p) / (1 + (n * p).sum(1))[:, None]
    end = np.roll(m, -1, 0)

    def shift(q, e=None):
        q = np.asarray(q, 'f8')
        t = np.clip(((q[:, None] - a) * d).sum(2), 0, ln)
        if e is None:
            e = np.linalg.norm(a + d * t[:, :, None] - q[:, None], axis=2).argmin(1)
        s = (t[np.arange(len(q)), e] / ln[e])[:, None]
        return m[e] * (1 - s) + end[e] * s, e
    return shift


def onto(land, q):
    """站界线上离 q 最近的一点。"""
    a = np.asarray(land, 'f8')
    d = np.roll(a, -1, 0) - a
    t = np.clip(((np.asarray(q) - a) * d).sum(1) / (d * d).sum(1), 0, 1)
    p = a + d * t[:, None]
    return p[np.linalg.norm(p - q, axis=1).argmin()]


INNER = Domain(X0, Z0, SX, SZ, W, H)
OUTER = Domain(-120., -100., 240., 200., 3072, 2560)
# 站外的路：三条车道出了站界接着走
BEYOND = [[(-13.8, 62.2), (-19.3, 68.5), (-27, 80), (-33, 94), (-36, 112)], [(.6, -55), (1.2, -62), (1.4, -70), (-1, -84), (4, -112)], [(78, -31), (82.6, -31.3), (92, -31.5), (122, -36)],
          [(-73.5, -3.4), (-79.4, .2), (-85.3, 3.6), (-98, 7), (-122, 9)]]
# 四个车道口的栏木（Unity 的 x, Z 两端）：贴着站界线内侧，旧围栏在这一段让开
BOOMS = [((-17.2, -59.2), (-10.4, -65.1)), ((-3.8, 64.25), (1., 61.6)), ((1., 61.6), (5.9, 61.55)), ((82.12, 35.6), (83.0, 27.2)), ((-77.5, -3.9), (-81.1, 3.7))]
ROUTES = [
    [(-13.8, 62.2), (-10.8, 57.6), (-10.6, 50), (-18, 35), (-27, 22), (-44, 16), (-54, 9), (-56, -14), (-57, -34), (-50, -46), (-39, -54), (-24, -56.5), (-17, -56)],
    [(30, 47), (38, 43), (45.5, 36), (44.5, 28), (43, 14), (45, 6), (42, -4), (35, -13), (35, -37), (43.5, -46), (55, -43.5), (67, -40), (78, -31)],
    [(-17, -55), (-4, -58), (9, -56), (23, -55), (34, -52), (43.5, -46)]]
# 踩出来的便道：把各工位和车道连起来，煤渣压实、不长草
PATHS = [[(-54, 9), (-66, 2), (-80, -2)], [(-66, 2), (-71, -8)], [(-44, 16), (-47, 26), (-47, 33)], [(-27, 22), (-32, 14), (-31, 5), (-34, -12)], [(-11, 50), (-3, 50), (6, 46), (12, 43), (24, 45), (32, 44)],
         [(16, 40), (17, 28), (15, 21), (20, 8), (30, -2), (42, -4)], [(44, 28), (54, 23), (60, 22)], [(35, -37), (24, -26), (8, -25), (-8, -25), (-24, -24)], [(0, -56), (0, -44), (0, -27)],
         [(-57, -34), (-66, -26)], [(60, -4), (68, -8)], [(-10, 38), (-12, 22), (-18, 12), (-31, 5)]]
FANS = [(-.9, -25, 18, 12), (14, 14, 12, 12), (-24, 20, 13, 8), (49, 6, 12, 10)]
# 大水泥坪：x, z, 宽, 深, 色
PADS = [(-34, -30, 14.7, 36, 0), (34, -31, 14.5, 39, 1), (48, -4, 28, 19, 1), (-10, 39.5, 11, 29, 0), (-49, -7, 23, 21, 0), (51, -17, 25, 22, 1), (32, 44, 11, 9, 1)]
# 各工位小坪（原来是 3 cm 厚的薄片，顶面改用同一张底图）
POCKETS = {'coal': (-72, -15, 16, 15, 2), 'sort': (-56, -26, 10, 10, 3), 'repair': (-50, 10, 18, 12, 4), 'workers': (-47, 32, 15, 13, 3), 'drain': (-11, -41, 13, 7, 2),
           'waiting': (11, 43, 11, 10, 4), 'relay': (16.5, 21.5, 15, 10, 2), 'steel': (60, 22, 15, 12, 5), 'returns': (71, -43, 11, 12, 5)}
DECKS = {'platformW': (-33, -33, 12, 20), 'platformE': (33, -33, 12, 20)}
FLOORS = {'repair': (-49, -6, 18.4, 15.4), 'bond': (51, -17, 20.4, 16.4)}
DRAINS = [(-15.2, 40, .48, 19), (-41, -11, .54, 14), (40.7, -27, .52, 17), (59.8, -7, .50, 11), (-33, -18, 7.7, .46), (-49, -.6, 6.2, .42)]
MANHOLES = [(-27.5, 33), (-47.5, 18.2), (43.4, 20.5), (38.2, -8.4), (-20.6, 12.5), (18.5, -8.0), (57.5, 9.2), (-8.0, -57.6)]


def rail_x(z, line):
    t = np.clip((8 - np.asarray(z, 'f8')) / 32, 0, 1)
    return (1 if line == 'E' else -1) * 24 * t * t * (3 - 2 * t)


def along(p, a, b):
    """点在线段 ab 上的投影长度与离线段的距离。"""
    a, b, p = (np.asarray(q, 'f8') for q in (a, b, p))
    n = np.linalg.norm(b - a)
    t = float(np.dot(p - a, b - a) / n)
    return t, float(np.linalg.norm(p - a - (b - a) / n * np.clip(t, 0, n)))


def srgb(h):
    h = h.lstrip('#')
    return np.array([int(h[k:k + 2], 16) for k in (0, 2, 4)], 'f4') / 255


# 南口外停用的 06 支线（三维坐标，z 朝南）：旧场景里是一整块光滑的灰坡，现在和主线一样是道砟、枕木、锈轨
RELIEF = [(17.6, 76.0), (20.4, 68.8), (23.5, 63.7), (27.2, 59.8), (30.87, 55.82), (35.72, 53.63), (41.13, 53.24), (46.42, 52.15), (51.48, 50.23), (55.95, 47.18), (59.87, 43.45),
          (63.98, 39.92), (68.54, 36.99), (73.27, 34.35), (78.0, 31.7)]


def relief(step=.5):
    """06 支线中线，等距取点。"""
    return even(RELIEF, step)


# 场内停用多年的旧股道（三维坐标）：枕木和土齐平，锈轨只露个头，人走上去不绊。只画在没铺水泥、没走车的空地上
OLD = [[(12.6, -44.4), (12.6, -30), (12.7, -21), (13.6, -14.8)], [(-9.6, -35.6), (-9.6, -22), (-9.8, -12)], [(-29, -11.4), (-29, 12.6)], [(-36.4, 23.6), (-35.7, 33), (-32.6, 44)],
       [(25.65, 1.8), (25.65, 24), (24.9, 28), (23.5, 34), (23.1, 42), (23.1, 57)], [(35.6, 6.8), (35.6, 36.4)]]


def even(pts, step):
    """平滑后等距取点。"""
    p = smooth(pts)
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
    q = np.arange(0, d[-1], step)
    return np.stack([np.interp(q, d, p[:, 0]), np.interp(q, d, p[:, 1])], 1)


def paved(x, z, pad=0.):
    """这一点是不是铺了水泥、柏油，或者在屋里、货台上（三维坐标）。"""
    boxes = [q[:4] for q in PADS] + [q[:4] for q in POCKETS.values()] + list(DECKS.values()) + list(FLOORS.values())
    return any(abs(x - a) < w / 2 + pad and abs(z - b) < d / 2 + pad for a, b, w, d in boxes) or float(off_route(x, z)) < 3.75 + pad


_LINES = {}


def _off(key, make, x, z):
    if key not in _LINES:                                           # 摆草要问几万次，折线只算一遍
        _LINES[key] = make()
    p = _LINES[key]
    return np.min(np.hypot(p[:, 0] - np.asarray(x, 'f8')[..., None], p[:, 1] - np.asarray(z, 'f8')[..., None]), axis=-1)


def off_relief(x, z):
    """离 06 支线中线多远（三维坐标）。"""
    return _off('relief', lambda: relief(1.), x, z)


def off_route(x, z):
    """离最近一条车道中线多远（三维坐标）。"""
    return _off('route', lambda: np.concatenate([smooth(q) for q in ROUTES + BEYOND]), x, z)


def smooth(pts, n=14):
    """Catmull-Rom 平滑折线。"""
    p = np.array(pts, 'f8')
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for i in range(1, len(p) - 2):
        t = np.linspace(0, 1, n, endpoint=False)[:, None]
        a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
        out.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.vstack(out + [p[-2:-1]])


def offset(pts, d):
    p = np.asarray(pts, 'f8')
    t = np.gradient(p, axis=0)
    t /= np.maximum(np.linalg.norm(t, axis=1), 1e-9)[:, None]
    return p + np.stack([-t[:, 1], t[:, 0]], 1) * d


class Mask:
    """整张 uint8 蒙版，米制坐标画图。"""

    def __init__(self, dom, scale=1):
        self.dom, self.k = dom, dom.s / scale
        self.a = np.zeros((dom.h // scale, dom.w // scale), 'u1')

    def _p(self, pts):
        p = np.asarray(pts, 'f8')
        return np.rint(np.stack([(p[:, 0] - self.dom.x0) * self.k - .5, (-p[:, 1] - self.dom.z0) * self.k - .5], 1) * 16).astype('i4')

    def poly(self, pts, v=255):
        cv2.fillPoly(self.a, [self._p(pts)[:, None]], int(v), cv2.LINE_AA, 4)

    def rect(self, x, z, w, d, v=255, yaw=0.0):
        c, s = np.cos(yaw), np.sin(yaw)
        q = np.array([(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)])
        self.poly(np.stack([x + q[:, 0] * c - q[:, 1] * s, z + q[:, 0] * s + q[:, 1] * c], 1), v)

    def line(self, pts, width, v=255):
        cv2.polylines(self.a, [self._p(pts)[:, None]], False, int(v), max(1, int(round(width * self.k))), cv2.LINE_AA, 4)

    def dash(self, pts, width, on, off, v=255, start=0.0, free=None):
        p = np.asarray(pts, 'f8')
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
        t = start
        while t < d[-1]:
            q = np.linspace(t, min(t + on, d[-1]), max(2, int(on / .3)))
            t += on + off
            q = np.stack([np.interp(q, d, p[:, 0]), np.interp(q, d, p[:, 1])], 1)
            if free is not None:
                q = q[free(q)]
            if len(q) > 1:
                self.line(q, width, v)

    def ring(self, x, z, r, width, v=255):
        t = np.linspace(0, 2 * np.pi, 64)
        self.line(np.stack([x + np.cos(t) * r, z + np.sin(t) * r], 1), width, v)

    def disc(self, x, z, r, v=255):
        t = np.linspace(0, 2 * np.pi, 48, endpoint=False)
        self.poly(np.stack([x + np.cos(t) * r, z + np.sin(t) * r], 1), v)


def sdf(mask, s):
    """半分辨率蒙版 → 有向距离（毫米，里面为正；存 int16 省内存）。"""
    b = (mask > 127).astype('u1')
    d = cv2.distanceTransform(b, cv2.DIST_L2, 5)
    d -= cv2.distanceTransform(1 - b, cv2.DIST_L2, 5)
    d *= 2000 / s
    return np.clip(d, -32000, 32000).astype('i2')


def slabs(r, x, z, w, d, size=(4.25, 5.3)):
    cols, rows = max(1, int(round(w / size[0]))), max(1, int(round(d / size[1])))
    for i in range(cols):
        for j in range(rows):
            yield x - w / 2 + (i + .5) * w / cols, z - d / 2 + (j + .5) * d / rows, w / cols, d / rows


def crack_line(r, x, z, a, length, step=.10, bend=.35):
    pts, head = [(x, z)], a
    for _ in range(int(length / step)):
        if r.random() < .30:
            a = head + r.normal(0, bend * 1.5)                                          # 一段一段折着走，总方向不变，不画成弯弯的蚯蚓
        x, z = x + np.cos(a) * step, z + np.sin(a) * step
        pts.append((x, z))
    return pts


@njit(parallel=True, cache=True)
def _weather(rgb, macro, table, x0, z0, s, period):
    H, W = rgb.shape[:2]
    n = macro.shape[0]
    for j in prange(H):
        v = ((z0 + (j + .5) * s) / period) % 1. * n - .5
        a = int(np.floor(v))
        fv = v - a
        for i in range(W):
            u = ((x0 + (i + .5) * s) / period) % 1. * n - .5
            b = int(np.floor(u))
            fu = u - b
            m = (macro[a % n, b % n] * (1 - fu) + macro[a % n, (b + 1) % n] * fu) * (1 - fv) + (macro[(a + 1) % n, b % n] * (1 - fu) + macro[(a + 1) % n, (b + 1) % n] * fu) * fv
            for c in range(3):
                rgb[j, i, c] = table[int(m + .5), rgb[j, i, c]]


def weather(rgb, macro, dom):
    """几十米一片的深浅直接烘进底图：原来每个像素多采一次细节层，地坪铺满半个屏幕，这一下省得最多。macro：细节层 macro 的 R 通道（0…255）。"""
    c = np.arange(256) / 255.
    lin = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    q = lin[None] * (.93 + .14 * c)[:, None]
    table = np.rint(np.clip(np.where(q <= .0031308, q * 12.92, 1.055 * np.maximum(q, 1e-9) ** (1 / 2.4) - .055), 0, 1) * 255).astype('u1')
    _weather(rgb, macro.astype('f4'), table, dom.x0, dom.z0, 1. / dom.s, 47.)


def paint(layout_path, marks=None, log=print, dom=INNER):
    W, H, S, HW, HH = dom.w, dom.h, dom.s, dom.w // 2, dom.h // 2
    L = json.load(open(layout_path, encoding='utf-8'))
    land = np.array(L['land'], 'f8')
    r = np.random.default_rng(1713)
    # ---- 半分辨率的有向距离：车道、水泥坪、道床、边界
    m = dom.mask(2)
    m.poly(land)
    d_land = sdf(m.a, S)
    m = dom.mask(2)
    for pts in ROUTES + BEYOND:
        m.line(smooth(pts), 7.5)
    d_lane = sdf(m.a, S)
    m = dom.mask(2)
    for x, z, w, d, _ in PADS:
        m.rect(x, z, w, d)
    d_pad = sdf(m.a, S)
    m = dom.mask(2)
    for x, z, w, d, _ in POCKETS.values():
        m.rect(x, z, w, d)
    for x, z, w, d in list(DECKS.values()):
        m.rect(x, z, w, d)
    d_pocket = sdf(m.a, S)
    m = dom.mask(2)
    for x, z, w, d in FLOORS.values():
        m.rect(x, z, w + .6, d + .6)
    d_floor = sdf(m.a, S)
    m = dom.mask(2)
    for line, end in (('W', 108.), ('E', 9.)):
        q = np.arange(-108, end, .5)
        m.line(np.stack([rail_x(q, line), q], 1), .3)
    for (x, z0, z1) in ((6.6, 15.2, 36.3), (30.5, 5.7, 24.3)):                       # 两条停用的短股道
        m.line([(x, z0), (x, z1)], .3)
    m.line(relief(), .3)
    d_rail = -sdf(m.a, S)
    m = dom.mask(2)
    for pts in OLD:
        m.line(even(pts, .5), .3)
    d_old = -sdf(m.a, S)
    m = dom.mask(2)
    for x, z, rx, rz in FANS:
        t = np.linspace(0, 6.283, 60)
        m.poly(np.stack([x + np.cos(t) * rx, z + np.sin(t) * rz], 1))
    d_fan = sdf(m.a, S)
    m = dom.mask(2)
    for pts in PATHS:
        m.line(smooth(pts), 2.6)
    d_path = sdf(m.a, S)
    log('sdf ok')
    # ---- 每块板的深浅
    tone = dom.mask(2)
    tone.a[:] = 128
    hue = dom.mask(2)
    joint, edge, crack, yellow, cream, green, iron, slot, seal, red, black = (dom.mask() for _ in range(11))
    every = [(x, z, w, d, s, (4.25, 5.3)) for x, z, w, d, s in PADS] + [(x, z, w, d, s, (3.1, 3.2)) for x, z, w, d, s in POCKETS.values()] + \
            [(x, z, w, d, 6, (3.0, 3.35)) for x, z, w, d in DECKS.values()] + [(FLOORS['repair'] + (7, (4.6, 5.15))), (FLOORS['bond'] + (8, (5.1, 5.5)))]
    lanes = [smooth(q) for q in ROUTES + BEYOND]
    for i, c in enumerate(lanes):
        rest = np.concatenate([q for k, q in enumerate(lanes) if k != i])
        for s in (-1, 1):                                                                 # 路口里不画线：别的车道从这儿横过去
            cream.dash(offset(c, s * 3.32), .11, 2.4, 1.1, free=lambda q: np.hypot(rest[:, 0] - q[:, :1], rest[:, 1] - q[:, 1:]).min(1) > 3.25)
    walk = [[(-10, 51), (-16, 44.5), (-18, 42), (-18, 37), (-22, 18), (-34, 11), (-37, -12), (-36.5, -15), (-40.8, -19.6)], [(-40.8, -44), (-49, -33), (-62.6, -29), (-62.8, -47.5), (62.8, -49)],
            [(33, 43), (40, 37), (47, 24), (47.4, 14), (46.4, -10), (41, -20)]]
    for q in walk:
        cream.dash(q, .12, .85, 2.0)
    for x, z, w, d, style, size in every:
        for old in (joint, edge, crack, cream):
            old.rect(x, z, w, d, 0)
        hue.rect(x, z, w, d, 20 + style * 25)
        for sx, sz, sw, sd in slabs(r, x, z, w, d, size):
            tone.rect(sx, sz, sw, sd, np.clip(128 + r.normal(0, 26), 60, 200))
            joint.line([(sx - sw / 2, sz - sd / 2), (sx + sw / 2, sz - sd / 2)], .036)
            joint.line([(sx - sw / 2, sz - sd / 2), (sx - sw / 2, sz + sd / 2)], .036)
            edge.line([(sx - sw / 2 + .05, sz - sd / 2 + .05), (sx + sw / 2 - .05, sz - sd / 2 + .05)], .05, 150)
            edge.line([(sx - sw / 2 + .05, sz - sd / 2 + .05), (sx - sw / 2 + .05, sz + sd / 2 - .05)], .05, 110)
            if style < 7 and r.random() < .27:                                          # 从板边走进来的裂纹
                side = r.integers(4)
                u = r.uniform(-.42, .42)
                px, pz, a = [(sx + u * sw, sz - sd / 2, np.pi / 2), (sx + u * sw, sz + sd / 2, -np.pi / 2), (sx - sw / 2, sz + u * sd, 0), (sx + sw / 2, sz + u * sd, np.pi)][side]
                q = crack_line(r, px, pz, a + r.normal(0, .3), r.uniform(.5, 2.3))
                q = [p for p in q if abs(p[0] - sx) < sw / 2 and abs(p[1] - sz) < sd / 2]
                if len(q) > 3:
                    crack.line(q, .021, 215)
                    if r.random() < .5:
                        k = len(q) // 2
                        crack.line(crack_line(r, *q[k], a + r.choice([-1, 1]) * r.uniform(.6, 1.1), r.uniform(.3, .9)), .021, 150)
            if style < 7 and r.random() < .22:                                          # 崩角
                cx, cz = sx + r.choice([-1, 1]) * sw / 2, sz + r.choice([-1, 1]) * sd / 2
                s = r.uniform(.12, .34)
                dx, dz = np.sign(sx - cx), np.sign(sz - cz)
                joint.poly([(cx, cz), (cx + dx * s, cz), (cx + dx * s * .6, cz + dz * s * .45), (cx, cz + dz * s * .9)], 200)
        if style < 7:
            joint.line([(x - w / 2, z - d / 2), (x + w / 2, z - d / 2), (x + w / 2, z + d / 2), (x - w / 2, z + d / 2), (x - w / 2, z - d / 2)], .05)
    # ---- 划线：车道两侧虚线、装卸位、库内通道、检修道的脚步线
    for x, z, w, d in DECKS.values():
        s = 1 if x < 0 else -1                                                          # 临轨那一侧
        yellow.line([(x + s * (w / 2 - 1.55), z - d / 2 + .3), (x + s * (w / 2 - 1.55), z + d / 2 - .3)], .12)
        cream.line([(x - w / 2 + .35, z - d / 2 + .35), (x + s * 0 + w / 2 - .35, z - d / 2 + .35)], .08)
        cream.line([(x - w / 2 + .35, z + d / 2 - .35), (x + w / 2 - .35, z + d / 2 - .35)], .08)
    for x, z, w, d, n in ((-34, -44.5, 12, 5, 3), (48, .8, 24, 6.4, 5), (-10, 49.5, 9, 5.5, 3), (36.6, -46.6, 8.6, 4.6, 3), (-56, .2, 0, 0, 0)):
        for i in range(n + 1 if n else 0):
            q = x - w / 2 + w * i / n
            yellow.line([(q, z - d / 2), (q, z + d / 2)], .11)
        if n:
            yellow.line([(x - w / 2, z - d / 2), (x + w / 2, z - d / 2)], .11)
    # 旧场景里拼薄片的标线（库内通道、货位角、工位坪的分格）照原位画进来
    for kind, tris in (marks or {}).items():
        layer = dict(yellow=yellow, cream=cream, green=green, dark=slot, red=red, black=black)[kind]
        for t in tris:
            layer.poly(np.stack([t[:, 0], -t[:, 1]], 1), 150 if kind == 'dark' else 255)
    # 站场中部的回车弧线：磨亮的轮迹
    polish = dom.mask(2)
    for pts in ROUTES + BEYOND:
        c = smooth(pts)
        for s in (-1.62, 1.62, -.62, .62):
            polish.line(offset(c, s), .42, 150 if abs(s) > 1 else 90)
    for x, z, rx, rz in FANS:
        for k in (.55, .80):
            t = np.linspace(-2.6 + r.uniform(-.4, .4), 1.3 + r.uniform(-.4, .4), 60)
            for s in (-.8, .8):
                polish.line(np.stack([x + np.cos(t) * (rx * k + s), z + np.sin(t) * (rz * k + s)], 1), .36, 110)
    polish.a = cv2.GaussianBlur(polish.a, (0, 0), 3.2)
    # 排水沟、井盖
    for x, z, w, d in DRAINS:                                                              # 钢格栅盖板：一米一块，条缝看得清，不能糊成一道黑影
        seal.rect(x, z, w + .10, d + .10, 120)
        iron.rect(x, z, w, d)
        long, wide = max(w, d), min(w, d)
        for q in np.arange(-long / 2 + .12, long / 2 - .08, .20):                          # 亮的铁条比暗的缝宽，远看是一条钢盖板
            (slot.rect(x, z + q, wide - .17, .058, 215) if d > w else slot.rect(x + q, z, .058, wide - .17, 215))
        for q in np.arange(-long / 2 + 1.0, long / 2, 1.0):
            (slot.rect(x, z + q, wide, .020, 170) if d > w else slot.rect(x + q, z, .020, wide, 170))
    for x, z in MANHOLES:
        seal.disc(x, z, .47)
        iron.disc(x, z, .36)
        slot.ring(x, z, .345, .022)
        for a in range(6):
            for q in (.12, .22):
                slot.disc(x + np.cos(a * 1.047) * q, z + np.sin(a * 1.047) * q, .021)
    # 柏油车道：横裂、补过的沥青缝、几块补丁
    patch = dom.mask(2)
    for pts in ROUTES:
        c = smooth(pts, 24)
        seg = np.linalg.norm(np.diff(c, axis=0), axis=1)
        s = np.r_[0, np.cumsum(seg)]
        for q in np.arange(2, s[-1] - 2, 1):
            if r.random() > .30:
                continue
            x, z = np.interp(q, s, c[:, 0]), np.interp(q, s, c[:, 1])
            k = min(np.searchsorted(s, q), len(c) - 2)
            a = np.arctan2(*(c[k + 1] - c[k])[::-1])
            side = r.choice([-1, 1])
            o = r.uniform(2.2, 3.7) * side
            x, z = x - np.sin(a) * o, z + np.cos(a) * o
            line = crack_line(r, x, z, a - side * np.pi / 2 + r.normal(0, .25), r.uniform(.9, 4.2), bend=.30)
            (seal if r.random() < .22 else crack).line(line, .042 if r.random() < .3 else .024, 190)
        for q in np.arange(6, s[-1] - 4, 9.5):
            if r.random() < .6:
                x, z = np.interp(q, s, c[:, 0]), np.interp(q, s, c[:, 1])
                k = min(np.searchsorted(s, q), len(c) - 2)
                a = np.arctan2(*(c[k + 1] - c[k])[::-1])
                o = r.uniform(-2.2, 2.2)
                patch.rect(x - np.sin(a) * o, z + np.cos(a) * o, r.uniform(1.2, 3.0), r.uniform(.9, 1.7), 255 if r.random() < .5 else 120, a)
    log('vector ok')
    # ---- 噪声
    N1 = fbm(np.random.default_rng(5), 2, 5, .62)
    N2 = fbm(np.random.default_rng(6), 6, 5, .70)
    N3 = fbm(np.random.default_rng(7), 14, 5, .80)
    N4 = band(np.random.default_rng(8), 90, 300)
    N5 = fbm(np.random.default_rng(12), 4, 3, .42)                                                          # 洼地：只要大块圆滑的起伏，不要碎边
    crk = crackle(np.random.default_rng(9), 9, .55, 1.1)
    col = {k: srgb(v) for k, v in dict(cinA='6b6557', cinB='7f7766', cinC='8d7f66', soilA='75664b', soilB='8d7c5d', turfA='5b6340', turfB='74764c', turfC='938a5f',
                                       gravA='6d675a', gravB='898069', aspA='636259', aspB='6d6b62', aspC='7c776a', line='d8cba4', yel='cf9b3c', iron='85867c', slot='23282a', seal='3f423d',
                                       joint='5d584b', crack='4a483f').items()}
    pad = np.array([srgb(c) for c in ('8b8676', '838479', '7c7c70', '8a846c', '87806f', '7e8379', '948d7a', '84857a', '8d8472')], 'f4')
    out = np.empty((H, W, 3), 'u1')
    splat = np.empty((HH, HW, 4), 'u1')
    wet = np.empty((HH, HW), 'u1')
    step = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
    mix = lambda a, b, t: a + (b - a) * t[..., None]
    pads = {k: np.pad(t, ((0, 1), (0, 1)), 'wrap') for k, t in (('N1', N1), ('N2', N2), ('N3', N3), ('N4', N4), ('N5', N5), ('crk', crk))}

    def tile(y0, x0):                                                                    # 256 像素一块，缓存友好，几条线程一起画
        y1, x1 = min(H, y0 + 256), min(W, x0 + 256)
        h, w_ = y1 - y0, x1 - x0
        U, V = np.meshgrid(((np.arange(x0, x1) + .5) / S + dom.x0 - X0).astype('f4'), ((np.arange(y0, y1) + .5) / S + dom.z0 - Z0).astype('f4'))
        px, py = np.meshgrid((np.arange(x0, x1, dtype='f4') + .5) / 2 - .5, (np.arange(y0, y1, dtype='f4') + .5) / 2 - .5)

        def noise(tex, span, ox=0., oy=0.):
            k = 1024 / span
            return cv2.remap(pads[tex], ((U + ox) * k % 1024).astype('f4'), ((V + oy) * k % 1024).astype('f4'), cv2.INTER_LINEAR)

        def up(field):
            return cv2.remap(field, px, py, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE).astype('f4')
        n1, n1b, n2, n2b = noise('N1', 61.), noise('N1', 37., 13, 29), noise('N2', 23.), noise('N2', 17., 9, 5)
        n3, n4 = noise('N3', 9.7), noise('N4', 5.3)
        mask = lambda M: M.a[y0:y1, x0:x1].astype('f4') / 255
        rough = .20 * n2 + .10 * n3 + .035 * n4
        lane, pd, pk, fl, rail, land_, fan, path, old = (up(f) * .001 for f in (d_lane, d_pad, d_pocket, d_floor, d_rail, d_land, d_fan, d_path, d_old))
        # 权重：谁在上面谁赢。边界用噪声打碎，硬过渡（碎石压着柏油，本来就没有渐变）
        a_lane = step(-.03, .03, lane - .12 + rough * .75)
        a_pad = step(-.015, .015, pd + np.minimum(0, .012 + .016 * n3 + .012 * n4))
        a_pock = step(-.01, .01, pk)
        a_floor = step(-.01, .01, fl)
        slab = np.maximum(np.maximum(a_pad, a_pock), a_floor)
        trod = step(-1.1, .5, path + .55 * n3 + .5 * n2)
        wild = 5.6 - land_ + 2.2 * n1 + 1.5 * n2 - 4.5 * trod                                          # 离站界越近越荒
        wild = np.where(land_ < 0, np.minimum(wild, 1.9 + 1.9 * n1 + 1.5 * n2b), wild)                                # 站外也有秃的地方，不是一张绿毯
        turf = step(.0, .5, wild + .9 * n3 - 1.3) * (1 - a_lane)
        back = step(1.25, 1.65, n1b + .35 * n2 + .22 * n3 - 1.2 * trod) * step(-1.5, .5, -np.maximum(np.maximum(lane, pd), fan)) * step(3.2, 4.4, rail)   # 场内没人走的角落长一片
        turf = np.maximum(turf, back * (1 - a_lane))
        bed = step(-.05, .05, 1.70 + .42 * n2 + .32 * n3 + .16 * n4 - old) * (1 - slab) * (1 - a_lane)                     # 旧股道的残碴，一半让草盖了
        grown = step(-.10, .40, .55 * n3 + .5 * n2b + .25 * n4 - .12)
        turf = np.maximum(turf, bed * grown)
        soil = step(-.8, .3, wild + .8 * n3 + .5) * (1 - a_lane)
        soil = np.maximum(soil, step(.35, .8, n1 + .3 * n2 + .22 * n3 - .9 * trod) * (1 - a_lane) * step(-.8, .8, -fan))
        grav = step(-.05, .05, 2.75 + .5 * n2 + .34 * n3 + .16 * n4 - rail) * (1 - slab)
        loose = step(.95, 1.15, n2b + .5 * n3 + .3 * n4) * step(0, 1.2, 5.2 - rail) * (1 - slab) * (1 - a_lane * .85)   # 滚出来的碎石
        grav = np.maximum(np.maximum(grav, loose), bed * (1 - grown))
        weed = mask(joint) * step(.55, 1.2, n2 + .5 * n3 + .35 * step(3, 11, 14 - land_)) * (1 - a_floor)                 # 板缝里的草
        # 固有色
        c = mix(col['cinA'][None, None], col['cinB'], step(-1.3, 1.5, n1 + .35 * n2))
        c = mix(c, col['cinC'][None, None], step(.2, 1.8, n1b + .3 * n2) * .55)
        c = mix(c, col['cinC'][None, None], step(-.5, 3, fan + n2) * .30)
        c = mix(c, col['cinC'][None, None], trod * .42)
        s = mix(col['soilA'][None, None], col['soilB'], step(-1.2, 1.3, n2 + .5 * n1b))
        c = mix(c, s, soil * .60)                                                                                          # 土色只比煤灰地稍暖一点：全盖上去就是一块块橙斑
        g = mix(col['turfA'][None, None], col['turfB'], step(-1.2, 1.4, n2b + .5 * n1))
        g = mix(g, col['turfC'][None, None], step(.4, 1.7, n1b + .5 * n2) * .72)
        c = mix(c, g, turf)
        a = mix(col['aspA'][None, None], col['aspB'], step(-1.5, 1.5, n1b + .5 * n2))
        a = mix(a, col['aspC'][None, None], step(.0, 1.6, 1.5 - lane + .5 * n2) * .50)                                     # 靠边褪白、混了土
        a = mix(a, col['aspA'][None, None] * .90, up(patch.a) / 255 * .28)
        a *= (1 + .10 * up(polish.a) / 255)[..., None]
        c = mix(c, a, a_lane)
        c *= (1 + .07 * up(polish.a) / 255 * (1 - a_lane))[..., None]
        k = mix(col['gravA'][None, None], col['gravB'], step(-1.4, 1.4, n2 + .6 * n1))
        k = mix(k, np.float32([.44, .33, .24])[None, None], step(1.5, .4, np.minimum(rail, old)) * .30)                    # 轨下带锈色
        c = mix(c, k, grav)
        # 水泥
        style = np.clip(np.rint((up(hue.a) - 20) / 25), 0, 8).astype(int)
        p = pad[style] * (1 + .105 * (up(tone.a) - 128) / 50 + .030 * n1 + .024 * n2)[..., None]
        near = step(.0, 1.6, 1.3 - pd + .5 * n2) * (1 - a_pock) * (1 - a_floor)
        p = mix(p, p * np.float32([.93, .90, .82]), near)                                                                  # 坪边沾土
        p *= (1 + .10 * mask(edge) * step(-.6, .8, n3))[..., None]
        c = mix(c, p, slab)
        # 线、缝、裂
        wear = lambda keep: step(-.25, .35, keep + .45 * n3 + .40 * n2 + .22 * n4)
        c = mix(c, col['line'][None, None], mask(cream) * wear(-.05) * .62)
        c = mix(c, np.float32([.27, .42, .34])[None, None], mask(green) * wear(.10) * .60)
        c = mix(c, np.float32([.135, .14, .135])[None, None], mask(black) * wear(.05) * .60)
        c = mix(c, np.float32([.56, .20, .13])[None, None], mask(red) * wear(.20) * .72)
        c = mix(c, col['yel'][None, None], mask(yellow) * wear(.18) * .74)
        c = mix(c, col['joint'][None, None], mask(joint) * (1 - a_floor * .45) * slab * .78)
        c = mix(c, g, weed * .9)
        c = mix(c, col['crack'][None, None], np.maximum(mask(crack) * np.maximum(slab, a_lane), noise('crk', 13.) * a_lane * step(.5, 1.3, n1 + .4 * n2) * .7) * .72)
        c = mix(c, col['seal'][None, None], mask(seal) * .74)
        c = mix(c, col['iron'][None, None], mask(iron) * .92)
        c = mix(c, col['slot'][None, None], mask(slot) * .92)
        out[y0:y1, x0:x1] = np.rint(np.clip(c, 0, 1) * 255)
        # 权重缩到一半
        half = lambda q: q.reshape(h // 2, 2, w_ // 2, 2).mean((1, 3))
        w = np.zeros((h, w_, 5), 'f4')
        w[..., 1] = 1
        for idx, q in ((3, soil), (4, turf), (1, a_lane), (2, grav), (0, slab), (4, weed)):
            w *= (1 - q)[..., None]
            w[..., idx] += q
        for i in range(4):
            splat[y0 // 2:y1 // 2, x0 // 2:x1 // 2, i] = np.rint(half(w[..., i]) * 255)
        # 洼地存的是深浅：0 是干地，三成处见水，1 是最深的地方。车辙里、人常走的地方低一点，水泥坪和碎石留不住水。两种步距叠着用，水洼才不会隔几十米原样再来一个
        low = .76 * noise('N5', 41., 3, 17) + .65 * noise('N5', 67., 29, 8) + .25 * n1 + .45 * up(polish.a) / 255 * a_lane + .20 * trod - .30 * slab
        pud = np.clip((low - .95) / 1.15, 0, 1) * (1 - turf) * (1 - a_floor) * (1 - .7 * grav)
        wet[y0 // 2:y1 // 2, x0 // 2:x1 // 2] = np.rint(half(pud) * 255)

    from concurrent.futures import ThreadPoolExecutor
    cv2.setNumThreads(1)
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(lambda q: tile(*q), [(y, x) for y in range(0, H, 256) for x in range(0, W, 256)]))
    log('paint ok')
    return out, splat, wet


GLSL = '''
// 地坪：底图定颜色和位置，权重图挑出最大的一种材料，只采这一种的细节层。extra = 洼地、接触阴影；洼地图 0 是头顶有遮挡、淋不到雨，0.12 是露天平地
LSMaterial LSGround(float3 pos, half3 n, half3 map, half4 weight, half2 extra, half wet, half rain, float time)
{
    LSMaterial o;
    wet *= saturate(extra.x * 8.3);
    half low = saturate(extra.x * 1.15 - 0.15);
    half turf = saturate(1.0 - weight.x - weight.y - weight.z - weight.w);
    half layer = LS_LAYER_CINDER; half best = weight.y; half tone = 1.0; half bump = 1.0; half gloss = 0.15;
    if (weight.x > best) { best = weight.x; layer = LS_LAYER_SLAB; tone = 1.0; bump = 1.0; gloss = 0.20; }
    if (weight.z > best) { best = weight.z; layer = LS_LAYER_GRAVEL; tone = 1.25; bump = 1.15; gloss = 0.16; }
    if (weight.w > best) { best = weight.w; layer = LS_LAYER_SOIL; tone = 1.05; bump = 1.1; gloss = 0.10; }
    if (turf > best) { best = turf; layer = LS_LAYER_TURF; tone = 1.35; bump = 1.2; gloss = 0.14; }
    float2 uv = pos.xz * (1.0 / 5.12);
    half4 d = LS_DETAIL(uv, layer);
    half3 col = map * (1.0 + (d.r - 0.5) * 2.0 * tone);               // 几十米一片的深浅已经烘进底图（ground.weather）
    o.normal = LSBump(pos, n, uv, (d.ba - half2(0.5, 0.5)) * 2.6 * bump * (1.0 - 0.45 * wet));    // 湿了以后细坑里都是水，颗粒没那么硬
    o.cavity = extra.y;
    o.thin = 0.0;
    o.glow = 0.0;
    // 洼地图存深浅：雨下久了水面往外漫，天晴了往回收。俯角五十多度看水，大半看到的是压暗的湿泥底，天光只浮在上面一层（LSLit 里按云影分明暗）：
    // 整片蒙一层淡蓝就成了贴在地上的纸片。水边要碎、要利落，岸上洇湿的一圈窄窄的；边一糊就像一滩污渍
    half shore = 0.0; half soak = 0.0; half pool = 0.0; half deep = 0.0; half cloud = 0.5;
    if (wet > 0.002)
    {
        shore = sin(pos.x * 2.3 + 1.6 * sin(pos.z * 1.7)) * sin(pos.z * 2.9 + 1.3 * sin(pos.x * 1.1)) + 0.45 * sin(pos.x * 6.1 + 1.9 * sin(pos.z * 3.7)) * sin(pos.z * 5.3 + pos.x);
        half ragged = (LS_DETAIL(pos.xz * (1.0 / 6.1), LS_LAYER_MACRO).g - 0.5) * 0.62 + (LS_DETAIL(pos.zx * (1.0 / 2.3), LS_LAYER_MACRO).r - 0.5) * 0.30;
        half puddle = low + ((0.5 - d.r) * 0.20 + shore * 0.05 + ragged) * saturate(low * 9.0) - (1.0 - wet) * 0.45;
        half full = saturate(wet * 4.0);                                                                       // 收水时水洼只缩小、不变淡：半透明的水像一层贴膜
        soak = full * LSRamp(0.13, 0.31, puddle);
        pool = full * LSRamp(0.30, 0.335, puddle);
        cloud = LSRamp(0.18, 0.82, LS_DETAIL(pos.xz * (1.0 / 24.0) + 0.37, LS_LAYER_MACRO).g);                 // 一滩水里有的地方映着亮云，有的地方透出暗底
        deep = LSRamp(0.31, 0.80, puddle);
    }
    col *= (1.0 - wet * 0.32) * (1.0 - soak * 0.26);
    col = lerp(col, col * lerp(half3(0.74, 0.77, 0.75), half3(0.40, 0.46, 0.48), deep), pool);
    o.gloss = lerp(lerp(gloss, 0.42, wet * 0.75), 0.95, pool);
    o.spec = lerp(lerp(0.028, 0.05, wet), lerp(0.055, 0.12, deep) * lerp(0.62, 1.38, cloud), pool);        // 水里映的是天：越靠中间映得越多，边上透出湿地
    o.glare = lerp(lerp(1.6, 0.30, wet), 0.06, max(pool, saturate(soak * 1.6)));                                 // 太阳的反光压到很低，迎光的水洼才不会变成一块平白
    o.normal = lerp(o.normal, n, pool * 0.985);
    if (pool * rain > 0.02) { half2 ring = LSRings(pos.xz, time) * (pool * rain); o.normal -= half3(ring.x, 0.0, ring.y) * 0.22; col += half3(0.115, 0.135, 0.145) * clamp((ring.y * 0.84 - ring.x * 0.54) * 1.5, -0.12, 1.0); }
    o.normal = normalize(o.normal);
    o.albedo = col;
    return o;
}
'''
