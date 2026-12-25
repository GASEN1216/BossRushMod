# -*- coding: utf-8 -*-
"""末班编组站的程序化几何：轨道、道岔、边界、石头、植被、碎屑、出口门架、屋面小件。

坐标直接用 Unity（x, y, Z = 北）。每个形状都返回 (m,3,3) 三角形，法线朝外 = cross(b-a, c-a)。
Kit.add 按「节点 / 材质」归堆，assemble.py 再统一做归类、磨损边距和合并。
"""
from __future__ import annotations

from collections import defaultdict

import numpy as np
from scipy.spatial import ConvexHull

from . import ground as gd
from . import materials as mt

V = lambda *a: np.array(a, 'f8')
CROWN = -1                                                           # 树冠的叶片：自己不投影，影子由 Kit.shade 里的轮廓代劳
# 外墙名牌：(哪座屋, 牌名, 旧中心, 宽, 高, 新中心, 缩放)。整块挪到门头檐口，避开窗户；assemble.plaques 挪牌面，Kit.repeaters 补牌身
NAMES = [
    ('bond', '押运库', (44.70, 4.48, 8.15), 5.20, 1.00, (48.00, 4.82, 8.08), .80), ('bond', '验讫', (57.72, 4.355, 8.16), 2.48, .75, (57.72, 4.84, 8.08), 1.),
    ('repair', '机务修造', (-54.51, 3.64, -2.33), 5.40, 1.10, (-54.51, 4.27, -2.47), 1.), ('repair', '熄火·落锁', (-43.49, 3.65, -2.32), 3.72, .90, (-47.00, 4.36, -2.47), 1.),
    ('signal', '信号楼', (-13.19, 7.675, -14.24), 2.60, .75, (-10.00, 8.36, -14.50), 1.),
]


def rot(yaw=0., pitch=0., roll=0.):
    """先滚转、再俯仰、后偏航（弧度）；偏航绕 y。"""
    cy, sy, cp, sp, cr, sr = np.cos(yaw), np.sin(yaw), np.cos(pitch), np.sin(pitch), np.cos(roll), np.sin(roll)
    return np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]) @ np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]])


_CORNER = np.array([[-1, -1, -1], [1, -1, -1], [1, 1, -1], [-1, 1, -1], [-1, -1, 1], [1, -1, 1], [1, 1, 1], [-1, 1, 1]], 'f8') * .5
_QUADS = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (3, 7, 6, 2), (0, 4, 7, 3), (1, 2, 6, 5)]


def quads(P, faces):
    P = np.asarray(P, 'f8')
    return np.concatenate([P[[[a, b, c], [a, c, d]]] for a, b, c, d in faces])


def box(c, size, R=None, taper=None):
    p = _CORNER * np.asarray(size, 'f8')
    if taper is not None:                                           # 顶面收窄
        top = p[:, 1] > 0
        p[top, 0] *= taper[0]
        p[top, 2] *= taper[1]
    if R is not None:
        p = p @ R.T
    return quads(p + np.asarray(c, 'f8'), _QUADS)


def frame(a, b):
    d = np.asarray(b, 'f8') - np.asarray(a, 'f8')
    n = np.linalg.norm(d)
    d /= max(n, 1e-9)
    up = V(0, 1, 0) if abs(d[1]) < .95 else V(1, 0, 0)
    r = np.cross(up, d)
    r /= np.linalg.norm(r)
    return np.stack([r, np.cross(d, r), d], 1), n


def beam(a, b, w, h):
    R, n = frame(a, b)
    return box((np.asarray(a, 'f8') + b) / 2, (w, h, n), R)


def cyl(a, b, r0, r1=None, n=10, cap=True):
    r1 = r0 if r1 is None else r1
    R, _ = frame(a, b)
    t = np.arange(n) * 2 * np.pi / n
    ring = np.stack([np.cos(t), np.sin(t), np.zeros(n)], 1)
    A, B = (ring * r0) @ R.T + a, (ring * r1) @ R.T + b
    j = np.roll(np.arange(n), -1)
    out = [np.stack([A, A[j], B[j]], 1), np.stack([A, B[j], B], 1)]
    if cap:
        a, b = np.asarray(a, 'f8'), np.asarray(b, 'f8')
        out += [np.stack([np.repeat(a[None], n, 0), A[j], A], 1), np.stack([np.repeat(b[None], n, 0), B, B[j]], 1)]
    return np.concatenate(out)


def stud(p, d, r, h, n=5):
    """铆钉头：贴在面上的小圆台，底面不要。"""
    p, d = np.asarray(p, 'f8'), np.asarray(d, 'f8')
    R, _ = frame(p, p + d)
    t = np.arange(n) * 2 * np.pi / n
    ring = np.stack([np.cos(t), np.sin(t), np.zeros(n)], 1) @ R.T
    A, B = p + ring * r, p + ring * r * .6 + d * h
    j = np.roll(np.arange(n), -1)
    return np.concatenate([np.stack([A, A[j], B[j]], 1), np.stack([A, B[j], B], 1), np.stack([np.repeat(B[:1], n - 2, 0), B[1:-1], B[2:]], 1)])


def sweep(path, section, closed_ends=True, side=None):
    """截面 (k,2)（右、上，逆时针）沿水平路径扫掠。"""
    p = np.asarray(path, 'f8')
    t = np.gradient(p, axis=0)
    t[:, 1] = 0
    t /= np.linalg.norm(t, axis=1)[:, None]
    r = np.stack([t[:, 2], np.zeros(len(p)), -t[:, 0]], 1)
    s = np.asarray(section, 'f8')
    if s.ndim == 2:
        s = np.repeat(s[None], len(p), 0)
    G = p[:, None] + r[:, None] * s[:, :, :1] + V(0, 1, 0) * s[:, :, 1:]
    k = s.shape[1]
    j = np.roll(np.arange(k), -1)
    a, b, c, d = G[:-1], G[:-1][:, j], G[1:][:, j], G[1:]
    out = [np.stack([a, b, c], 2).reshape(-1, 3, 3), np.stack([a, c, d], 2).reshape(-1, 3, 3)]
    if closed_ends:
        for g, flip in ((G[0], 1), (G[-1], 0)):
            f = np.array([[0, i, i + 1] for i in range(1, k - 1)])
            out.append(g[f[:, ::-1] if flip else f])
    return np.concatenate(out)


def outward(T, centre=None):
    """逐三角朝外翻正（凸体用）。"""
    c = T.reshape(-1, 3).mean(0) if centre is None else centre
    g = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    bad = np.einsum('ij,ij->i', g, T.mean(1) - c) < 0
    T = T.copy()
    T[bad] = T[bad][:, [0, 2, 1]]
    return T


def rock(r, c, size, yaw=0., n=16, flat=.62):
    """凸包碎石：不规则的大解理面，不是多面球。"""
    d = r.normal(size=(n, 3))
    d /= np.linalg.norm(d, axis=1)[:, None]
    d *= r.uniform(.74, 1., (n, 1))
    d[:, 1] = np.clip(d[:, 1], -.45, flat * r.uniform(.8, 1.1))
    p = d * np.asarray(size, 'f8') * .5
    h = ConvexHull(p)
    return outward(p[h.simplices], p.mean(0)) @ rot(yaw).T + np.asarray(c, 'f8')


def shade(code, r, amount):
    """整件明暗抖动，返回新的颜色码。"""
    q = np.array([(code >> 16) & 255, (code >> 8) & 255, code & 255], 'f8') * (1 + r.normal(0, amount)) + r.normal(0, amount * 26, 3) * .35
    q = np.clip(np.rint(q), 0, 255).astype(int)
    return int(q[0]) << 16 | int(q[1]) << 8 | int(q[2])


class Kit:
    def __init__(self, layout, scene):
        self.L, self.scene = layout, scene
        self.solid = defaultdict(list)                              # (节点, 材质) -> [(P, 颜色码, 类别, uv)]
        self.leafy = []                                             # 植被：顶点已成形，不走棱边分析
        self.shade = []                                             # 只投影的树冠轮廓：几万片叶子逐片投影太贵，影子用暗芯加少量放大的叶片
        self.ground = defaultdict(list)                             # 地坪着色的面

    def add(self, node, T, code, cls, mat='obj', uv=None):
        T = np.asarray(T, 'f8')
        n = len(T)
        code = np.full(n, code, 'i8') if np.isscalar(code) else np.asarray(code, 'i8')
        self.solid[(node, mat)].append((T, code, np.full(n, cls, 'i8'), uv if uv is not None else np.zeros((n, 3, 2))))

    # ------------------------------------------------------------ 轨道
    def tracks(self):
        r = np.random.default_rng(41)
        node = 'VIS_track/Permanent way'
        head = [(.055, 0), (.055, .022), (.034, .036), (.034, .128), (.036, .150), (-.036, .150), (-.034, .128), (-.034, .036), (-.055, .022), (-.055, 0)]
        section = np.array([(x, y) for x, y in reversed(head)])[::-1]
        base = .125
        self.rail_section = section

        def rail(pts, taper=None, worn=0x9b948a, side=0x6a4634, top_=mt.STEEL):
            p = np.asarray(pts, 'f8')
            sec = np.repeat(section[None], len(p), 0)
            if taper is not None:
                sec = sec * np.stack([taper, np.ones(len(p))], 1)[:, None]
            T = sweep(p + V(0, base, 0), sec)
            g = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
            top = g[:, 1] / np.maximum(np.linalg.norm(g, axis=1), 1e-12) > .9
            high = T[:, :, 1].min(1) > base + .13
            self.add(node, T[top & high], worn, top_)
            self.add(node, T[~(top & high)], side, mt.RUST)

        def sleepers(cx, z0, z1, step, rot_, half, dress=True, keep=1., cross=None):
            z = z0
            tones = (0x5f5044, 0x6d5d4d, 0x57493d, 0x74685a, 0x665546, 0x4f443a)
            while z < z1:
                a = rot_(z)
                x = cx(z)
                q = r.random()
                if q < keep and not (cross and any(l == cross and abs(z - c) < 3.42 for l, c in (('W', 56.), ('E', 55.)))):
                    yaw = a + r.normal(0, .012)
                    ln = half * 2 + r.normal(0, .035)
                    off = r.normal(0, .03)
                    c = V(x + off * np.cos(yaw), .058 + r.normal(0, .004), z - off * np.sin(yaw))
                    self.add(node, box(c, (ln, .134, .235 + r.normal(0, .012)), rot(yaw, r.normal(0, .006), r.normal(0, .005))), shade(int(r.choice(tones)), r, .07), mt.TIMBER)
                    if dress:
                        for s in (-1, 1):
                            pc = c + rot(yaw) @ V(s * .89 - off, .069, 0)
                            self.add(node, box(pc, (.33, .022, .19), rot(yaw)), 0x553a2c, mt.RUST)
                            for d in (-1, 1):
                                self.add(node, box(pc + rot(yaw) @ V(d * .098, .024, d * .045), (.050, .034, .042), rot(yaw + .3 * d)), 0x40332a, mt.RUST)
                z += step * r.normal(1, .025)

        slope = lambda line: (lambda z: np.arctan2(gd.rail_x(-z + .1, line) - gd.rail_x(-z - .1, line), .2) * -1)
        # 主线 W 从南到北贯通，E 从岔心起
        for line, z0 in (('W', -106.), ('E', -7.4)):
            yaw = slope(line)
            sleepers(lambda z: float(gd.rail_x(-z, line)), z0 if line == 'W' else -3.2, 106., .66, lambda z: float(np.arctan2(*(lambda e: (gd.rail_x(-(z + e), line) - gd.rail_x(-(z - e), line), 2 * e))(.1))), 1.30, cross=line)
            q = np.r_[np.arange(z0, -8, 4.), np.arange(-8, 28, .8), np.arange(28, 107, 4.)] if line == 'W' else np.arange(-8, 28, .8)
            if line == 'E':
                q = np.r_[q, np.arange(28, 107, 4.)]
            q = q[q >= z0]
            x = gd.rail_x(-q, line)
            d = np.gradient(x, q)
            n = np.stack([1 / np.hypot(1, d), -d / np.hypot(1, d)], 1)
            for s in (-1, 1):
                outer = (line == 'W') == (s < 0)
                P = np.stack([x + s * .89 * n[:, 0], np.zeros(len(q)), q + s * .89 * n[:, 1]], 1)
                if outer:
                    if line == 'E':
                        P = P[q >= -8]
                    rail(P)
                    continue
                m = q >= -7.3
                if line == 'W':                                     # 岔心以南两股轨还是同一条线
                    rail(P[q <= -7.2])
                P, qq = P[m], q[m]
                # 辙叉处断开，尖轨前端收尖
                gap = np.abs(P[:, 0]) < .17
                near = np.flatnonzero(gap & (qq < 0))
                cut = near[0] if len(near) else int(np.argmin(np.abs(P[:, 0])))
                tap = np.clip((qq - qq[0]) / 3.0, .12, 1)
                if cut > 1:
                    rail(P[:cut], tap[:cut])
                rail(P[cut + 1:])
        # 辙叉心、护轨、尖轨连杆
        self.add(node, box((0, .19, -4.35), (.30, .05, 1.7)), 0x77716a, mt.STEEL)
        self.add(node, box((0, .165, -4.35), (.52, .05, 2.1)), 0x4a4038, mt.RUST)
        for s in (-1, 1):
            q = np.arange(-6.2, -2.4, .5)
            x = np.array([gd.rail_x(-v, 'E' if s > 0 else 'W') for v in q]) + s * (.89 - .115)
            tip = np.r_[.12, np.zeros(len(q) - 2), .12] * -s
            rail(np.stack([x + tip, np.zeros(len(q)), q], 1), None, 0x857d72)
        for z in (-7.35, -6.5):
            self.add(node, beam((-1.05, .16, z), (1.75, .16, z), .055, .03), 0x4d4a45, mt.IRON)
        # 两条停用的短股道：轨锈透、枕木缺角、草从道砟里长出来
        for x0, z0, z1 in ((6.6, -36.2, -15.4), (30.5, -24.2, -5.9)):
            sleepers(lambda z: x0, z0 + .5, z1 + .45, .74, lambda z: 0., 1.24, True, .90)
            q = np.r_[np.arange(z0, z1 - .4, 2.), z1 + .55]         # 轨头伸过止轮器和红白枕木
            for s in (-1, 1):
                w = r.normal(0, .012, len(q))
                rail(np.stack([x0 + s * .89 + w, np.zeros(len(q)), q], 1), None, 0x7b4a33, 0x633a29, mt.RUST)          # 没车走，轨顶也锈了
            end = z1 - .35                                          # 尽头不立车挡（会变成一堵能穿过去的矮墙）：轨上两只铸铁止轮器，后面横一根刷漆的枕木
            for k in (-1, 1):
                x = x0 + k * .89
                self.add(node, box((x, .305, end - .30), (.17, .06, .62)), 0x4b423b, mt.IRON)
                n = 7                                               # 迎轮的弧面：半径 .46 的车轮正好坐进去
                a = np.linspace(.12, .92, n)
                q = [(end - .46 - .46 * (np.sin(v) - 1) - .46, .275 + .46 * (1 - np.cos(v))) for v in a]
                for (za, ya), (zb, yb) in zip(q[:-1], q[1:]):
                    self.add(node, box((x, (.29 + (ya + yb) / 2) / 2, (za + zb) / 2), (.115, max((ya + yb) / 2 - .29, .02), abs(zb - za) + .004)), 0xa8432f, mt.PAINT)
                self.add(node, beam((x, .32, end + .02), (x, .455, end - .10), .10, .05), 0x8a3a2a, mt.PAINT)
                for d in (-1, 1):
                    self.add(node, box((x + d * .10, .245, end - .30), (.05, .17, .30)), 0x4b423b, mt.IRON)
                    self.add(node, cyl((x + d * .085, .25, end - .30), (x + d * .15, .25, end - .30), .026, .026, 6), 0x6a5648, mt.RUST)
            for i in range(6):
                self.add(node, box((x0 - 1.1 + i * .44, .375, end + .62), (.44, .20, .235)), 0xa8432f if i % 2 else 0xd9cfb4, mt.PAINT)
            for k in (-1, 1):
                for d in (-1, 1):
                    self.add(node, box((x0 + k * .89 + d * .16, .375, end + .62), (.035, .215, .25)), 0x4b423b, mt.IRON)
        # 道床隆起：贴着轨道的一层，和地坪用同一张图
        for line, z0, z1 in (('W', -106., 106.), ('E', -7.6, 106.)):
            q = np.arange(z0, z1 + .1, 1.)
            x = gd.rail_x(-q, line)
            wob = lambda: gd.fbm(r, 6, 3, .6)[0, :len(q)] * .16
            left, right = 2.55 + wob(), 2.55 + wob()
            y = [.004, .052, .064, .052, .004]
            X = [x - left, x - 1.7, x, x + 1.7, x + right]
            G = np.stack([np.stack([X[i], np.full(len(q), y[i]), q], 1) for i in range(5)], 1)
            if line == 'E':
                G = G[2:]
                G[:, 0, 0] = np.maximum(G[:, 0, 0], (gd.rail_x(-G[:, 0, 2], 'W') + 2.0))   # 岔心附近别和 W 线的道床重叠打架
                G[:, :, 1] -= .004
                ok = G[:, 1, 0] > G[:, 0, 0] + .05
                G = G[ok]
            a, b, c, d = G[:-1, :-1], G[:-1, 1:], G[1:, 1:], G[1:, :-1]
            T = np.concatenate([np.stack([a, c, b], 2).reshape(-1, 3, 3), np.stack([a, d, c], 2).reshape(-1, 3, 3)])
            self.ground['VIS_track/Ballast crown ' + line].append(up(T))

    def lever(self):
        """岔心旁的转辙机：原来是一只七十公分高的箱子插着一米五的细杆，看着该挡人却走得穿，又立在列车让行范围里不能补实体。
        换成贴着道床的矮机箱（四十公分以内）：机壳、带筋的箱盖、电机鼓包、动作杆从两根枕木之间穿到尖轨，手扳的重锤臂平躺在一旁。"""
        node = 'VIS_track/Permanent way'
        x, z = 2.43, -7.09
        for d in (-.40, .40):                                                   # 两根长岔枕托着机箱
            self.add(node, box((2.14, .085, z + d), (1.86, .17, .25)), 0x5d4d41, mt.TIMBER)
            self.add(node, box((x, .185, z + d), (.70, .034, .13)), 0x2f3937, mt.IRON)
            for s in (-1, 1):
                self.add(node, cyl((x + s * .30, .20, z + d), (x + s * .30, .232, z + d), .026, .026, 6), 0x5d4a3e, mt.RUST)
        self.add(node, box((x, .272, z), (.52, .15, 1.20), None, (.95, .97)), 0x46615a, mt.PAINT)                   # 机壳
        self.add(node, box((x, .358, z + .10), (.56, .030, 1.02), None, (.94, .96)), 0x58766c, mt.PAINT)            # 箱盖
        for d in (-.28, .10, .48):
            self.add(node, box((x, .378, z + d), (.50, .016, .045)), 0x4c675e, mt.PAINT)
        for d in (-.22, .42):                                                   # 合页在轨道一侧，搭扣和锁在外侧
            self.add(node, cyl((x - .275, .350, z + d - .06), (x - .275, .350, z + d + .06), .016, .016, 7), 0x3a4546, mt.IRON)
        self.add(node, box((x + .272, .325, z + .10), (.022, .10, .060)), 0x8d867a, mt.STEEL)
        self.add(node, box((x + .290, .285, z + .10), (.026, .055, .046)), 0xbc9855, mt.STEEL)
        self.add(node, cyl((x, .290, z - .60), (x, .290, z - .74), .112, .100, 12), 0x3f5650, mt.PAINT)               # 电机鼓包
        self.add(node, cyl((x, .290, z - .74), (x, .290, z - .765), .060, .050, 10), 0x2f3937, mt.IRON)
        self.add(node, box((x + .10, .385, z + .30), (.17, .008, .10)), 0xd9cfb4, mt.PAINT)                           # 铭牌
        for d, w in ((-.085, .026), (.085, .017)):                              # 动作杆、表示杆：出机箱后压低，从道心两根枕木之间穿过去
            a, b, c = V(x - .24, .215, z + d), V(1.30, .100, z + d), V(-.72, .100, z + d)
            self.add(node, cyl(a, b, w, w, 8, False), 0x8d867a, mt.STEEL)
            self.add(node, cyl(b, c, w, w, 8), 0x8d867a, mt.STEEL)
        p = [V(x + .20, .20, z + .60), V(x + .34, .07, z + .78), V(x + .62, .035, z + 1.10), V(x + 1.05, .030, z + 1.26)]
        for a, b in zip(p[:-1], p[1:]):                                         # 电缆钻进道床
            self.add(node, cyl(a, b, .024, .024, 7, False), 0x262c2b, mt.RUBBER)
        a, b = V(x + .20, .290, z - .30), V(x + .98, .205, z - .30)              # 手扳重锤：平时放倒
        self.add(node, box((x + .275, .270, z - .30), (.09, .13, .11)), 0x39454a, mt.IRON)
        self.add(node, beam(a, b, .050, .028), 0xcda464, mt.PAINT)
        self.add(node, cyl(b + V(-.02, 0, -.070), b + V(-.02, 0, .070), .120, .120, 16), 0xa8432f, mt.PAINT)
        for s in (-1, 1):
            self.add(node, cyl(b + V(-.02, 0, s * .068), b + V(-.02, 0, s * .076), .072, .072, 14), 0xe4d9bd, mt.PAINT)
        self.add(node, cyl(b + V(.09, -.010, 0), b + V(.25, -.028, 0), .018, .018, 8), 0x3a4546, mt.IRON)
        self.add(node, box(V(x + .94, .040, z - .30), (.26, .08, .24)), 0x6a5646, mt.TIMBER)

    def board(self):
        """司机室扳岔台上的进路盘：原型里是会变的画布，进了场景包就成了一块透明板。底盘画成搪瓷牌，走哪条线由 fx.py 的灯线点亮。"""
        from . import fx
        node = 'VIS_buildings/BLD_signal/BLD_signal_Contents/Route board'
        o, R = fx.BOARD, rot(0, fx.BOARD_TILT)
        at = lambda u, v, d=0.: o + R @ V(u, v, -d)                             # 盘面坐标：u 右、v 上、d 朝人
        self.sign(node, at(0, 0, .004), R, 3.46, 1.04, 'board')
        for s in (-1, 1):
            self.add(node, box(at(0, s * .545, .012), (3.62, .050, .055), R), 0x4a4438, mt.IRON)
            self.add(node, box(at(s * 1.785, 0, .012), (.050, 1.10, .055), R), 0x4a4438, mt.IRON)
            for t in (-1, 1):
                self.add(node, stud(at(s * 1.785, t * .545, .038), R @ V(0, 0, -1), .020, .014, 6), 0xbb9458, mt.STEEL)
        for k in range(7):                                                      # 盘下一排小闸刀
            u = -1.02 + k * .34
            self.add(node, box(at(u, -.655, .02), (.17, .075, .05), R), 0x2b3431, mt.RUBBER)
            self.add(node, cyl(at(u, -.655, .04), at(u, -.600 if k % 3 else -.710, .115), .014, .011, 7), 0xbb9458, mt.STEEL)

    def relief(self):
        """南口外停用的 06 支线：锈轨、朽枕木、漫出来的道砟，东头一座车挡。人走不到，但在接客亭那边一直看得见。"""
        r = np.random.default_rng(83)
        node = 'VIS_track/Siding 06'
        p = gd.relief(.37)
        p = np.stack([p[:, 0], -p[:, 1]], 1)                         # 转成 Unity 的 x、z
        t = np.gradient(p, axis=0)
        t /= np.linalg.norm(t, axis=1)[:, None]
        n = np.stack([t[:, 1], -t[:, 0]], 1)
        drop = -.065                                                 # 道床沉了，轨面比主线矮一截
        for k in range(1, len(p) - 1, 2):
            if r.random() < .12:
                continue
            yaw = np.arctan2(t[k, 0], t[k, 1]) + r.normal(0, .03)
            tone = int(r.choice((0x5a4c40, 0x655546, 0x4e4238, 0x6e6052, 0x5d5a48)))
            c = V(p[k, 0], drop + .056 + r.normal(0, .008), p[k, 1])
            self.add(node, box(c, (2.42 + r.normal(0, .05), .13, .23), rot(yaw, r.normal(0, .012), r.normal(0, .012))), shade(tone, r, .08), mt.TIMBER)
            for s in (-1, 1):
                self.add(node, box(c + rot(yaw) @ V(s * .89, .068, 0), (.32, .022, .18), rot(yaw)), 0x553a2c, mt.RUST)
        q = np.r_[np.arange(0, len(p) - 1, 4), len(p) - 1]
        for s in (-1, 1):
            w = r.normal(0, .010, len(q))
            P = np.stack([p[q, 0] + n[q, 0] * (s * .89 + w), np.full(len(q), drop + .125), p[q, 1] + n[q, 1] * (s * .89 + w)], 1)
            T = sweep(P, self.rail_section)
            self.add(node, T, np.where(T[:, :, 1].min(1) > drop + .125 + .12, 0x7b4a33, 0x633a29), mt.RUST)
        # 车挡
        yaw = np.arctan2(t[-1, 0], t[-1, 1])
        M, o = rot(yaw), V(p[-1, 0], drop, p[-1, 1])
        for k in (-1, 1):
            self.add(node, beam(o + M @ V(k * .89, .28, -1.6), o + M @ V(k * .89, .96, 0), .10, .12), 0x6d432f, mt.RUST)
            self.add(node, beam(o + M @ V(k * .89, .06, .85), o + M @ V(k * .89, .96, 0), .10, .12), 0x6d432f, mt.RUST)
        for i in range(6):
            self.add(node, box(o + M @ V(-1.1 + i * .44, .97, -.02), (.44, .27, .25), M), 0xa8432f if i % 2 else 0xd9cfb4, mt.PAINT)
        # 道床隆起
        a = np.arange(0, len(p), 3)
        wob = lambda: gd.fbm(r, 7, 3, .6)[0, :len(a)] * .22
        X = [-2.35 - wob(), np.full(len(a), -1.5), np.zeros(len(a)), np.full(len(a), 1.5), 2.35 + wob()]
        G = np.stack([np.stack([p[a, 0] + n[a, 0] * X[i], np.full(len(a), y), p[a, 1] + n[a, 1] * X[i]], 1) for i, y in enumerate((-.06, -.006, .006, -.006, -.06))], 1)
        A, B, C, D = G[:-1, :-1], G[:-1, 1:], G[1:, 1:], G[1:, :-1]
        self.ground['VIS_track/Ballast crown 06'].append(up(np.concatenate([np.stack([A, C, B], 2).reshape(-1, 3, 3), np.stack([A, D, C], 2).reshape(-1, 3, 3)])))

    def old(self):
        """场内停用多年的旧股道：枕木和土齐平，锈轨只露个头，有的抽走了、有的歪了，草从中间长出来。全在 5 cm 以下，不挡路。"""
        r = np.random.default_rng(89)
        node = 'VIS_track/Old sidings'
        sec = np.array([(-.036, -.03), (.036, -.03), (.036, .046), (-.036, .046)])
        for line in gd.OLD:
            p = gd.even(line, .36)
            ok = np.array([not gd.paved(x, z, .1) for x, z in p])
            p = np.stack([p[:, 0], -p[:, 1]], 1)
            t = np.gradient(p, axis=0)
            t /= np.linalg.norm(t, axis=1)[:, None]
            n = np.stack([t[:, 1], -t[:, 0]], 1)
            for k in range(1, len(p) - 1, 2):
                if not ok[k] or r.random() < .17:
                    continue
                tone = int(r.choice((0x5a4c40, 0x655546, 0x6e6052, 0x5d5a48, 0x74685a)))
                c = V(p[k, 0] + r.normal(0, .03), r.uniform(-.036, -.026), p[k, 1])
                self.add(node, box(c, (2.40 + r.normal(0, .07), .09, .225), rot(np.arctan2(t[k, 0], t[k, 1]) + r.normal(0, .035), r.normal(0, .010), r.normal(0, .006))), shade(tone, r, .09), mt.TIMBER)
                for s in (-1, 1):
                    if r.random() < .8:
                        self.add(node, box((p[k, 0] + n[k, 0] * s * .89, c[1] + .042, p[k, 1] + n[k, 1] * s * .89), (.32, .022, .17), rot(np.arctan2(t[k, 0], t[k, 1]))), 0x5a3f30, mt.RUST)
            for s in (-1, 1):
                q = 0
                while q < len(p) - 6:
                    e = min(q + int(r.uniform(15, 32)), len(p) - 1)
                    run = [k for k in range(q, e + 1) if ok[k]]
                    if len(run) > 5 and r.random() > .15:           # 抽走的那根就空着
                        a, b = run[0], run[-1]
                        k = np.unique(np.r_[np.arange(a, b, 4), b])
                        off = s * .89 + r.normal(0, .018) + np.linspace(0, r.normal(0, .03), len(k))
                        T = sweep(np.stack([p[k, 0] + n[k, 0] * off, np.full(len(k), r.uniform(-.006, .004)), p[k, 1] + n[k, 1] * off], 1), sec)
                        self.add(node, T, np.where(T[:, :, 1].min(1) > .035, 0x80503a, 0x633a29), mt.RUST)
                        for j in (a + 1, b - 1):                    # 轨头的鱼尾板
                            self.add(node, box((p[j, 0] + n[j, 0] * s * .89, .018, p[j, 1] + n[j, 1] * s * .89), (.125, .034, .46), rot(np.arctan2(t[j, 0], t[j, 1]))), 0x4f3527, mt.RUST)
                    q = e
            m = 5 if ok[5] else int(np.flatnonzero(ok)[4])          # 停用标：两块红白板叉着平放在轨上
            a = np.arctan2(t[m, 0], t[m, 1])
            for d in (-1, 1):
                R = rot(a + d * .62)
                for i in range(6):
                    self.add(node, box(V(p[m, 0], .062 + (.022 if d > 0 else 0), p[m, 1]) + R @ V(0, 0, -1.05 + i * .42), (.17, .022, .42), R), 0xa8432f if i % 2 else 0xd9cfb4, mt.PAINT)

    def screens(self, fences):
        """场内的矮挡板：旧钢轨打桩，横着插旧枕木或铁皮。原来是两头悬空的木栏杆，看得穿却走不过、打不透。"""
        r = np.random.default_rng(91)
        node = 'VIS_yard/Sleeper screens'
        tones = (0x6d5b49, 0x7a6751, 0x5f5044, 0x86705a, 0x70604f)
        for i, ((x, z), (w, h, d)) in enumerate(fences):
            along = 0 if w > d else 2
            ln = max(w, d)
            R = rot(np.pi / 2 if along == 0 else 0.)                # 局部 z 沿着挡板走
            o = V(x, 0, -z)
            at = lambda u, y, v: o + R @ V(u, y, v)
            n = max(2, int(round(ln / 1.85)))
            for k in range(n + 1):
                v = -ln / 2 + ln * k / n
                lean = R @ rot(0, 0, r.normal(0, .012))
                top = h + .05 + r.uniform(-.02, .03)
                for u, q, e in ((-.050, .018, .105), (.050, .018, .105), (0, .085, .022)):       # 竖着的旧轨：两片翼缘夹一道腹板
                    self.add(node, box(at(u, top / 2 - .03, v), (q, top + .06, e), lean), 0x6d432f, mt.RUST)
                self.add(node, box(at(0, .045, v), (.34, .10, .30), R, (.8, .8)), 0x7d796c, mt.CONCRETE)
            iron = i % 3 == 1                                       # 每三段里有一段用铁皮
            for k in range(n):
                a, b = -ln / 2 + ln * k / n + .02, -ln / 2 + ln * (k + 1) / n - .02
                if iron:
                    side = r.choice((-1, 1)) * .02
                    self.add(node, box(at(side, h / 2 + .04, (a + b) / 2), (.026, h - .10, b - a), R @ rot(r.normal(0, .010))), shade(int(r.choice((0x5f7a72, 0x6d5f50, 0x74827a))), r, .06), mt.SHEET)
                    for y in (.24, h - .16):
                        self.add(node, box(at(side + np.sign(side) * .035, y, (a + b) / 2), (.045, .085, b - a), R), 0x7a6751, mt.TIMBER)
                    continue
                m = int((h - .04) / .225)
                for j in range(m):
                    if j == m - 1 and r.random() < .22:             # 顶上那根让人拿去烧了
                        continue
                    y = .055 + (j + .5) * (h - .07) / m
                    self.add(node, box(at(r.normal(0, .006), y, (a + b) / 2), (.085, (h - .07) / m - .012, b - a - r.uniform(0, .03)), R @ rot(r.normal(0, .004), r.normal(0, .007))), shade(int(r.choice(tones)), r, .08), mt.TIMBER)

    def garden(self):
        """夜班职工小院的菜畦：三垄翻松的土，包心菜、大葱、搭架的豆角。"""
        r = np.random.default_rng(93)
        node = 'VIS_yard/Garden bed'
        x0, x1, z0, z1 = -54.05, -51.95, -32.6, -27.4
        X, Z = np.meshgrid(np.linspace(x0, x1, 22), np.linspace(z0, z1, 40))
        ridge = np.maximum(np.maximum(1 - np.abs(X + 53.66) / .27, 1 - np.abs(X + 53.) / .27), 1 - np.abs(X + 52.34) / .27)
        H = .435 + .085 * np.clip(ridge, 0, 1) ** .7 + r.normal(0, .008, X.shape)
        G = np.stack([X, H, Z], -1)
        a, b, c, d = G[:-1, :-1].reshape(-1, 3), G[:-1, 1:].reshape(-1, 3), G[1:, 1:].reshape(-1, 3), G[1:, :-1].reshape(-1, 3)
        T = np.concatenate([np.stack([a, d, c], 1), np.stack([a, c, b], 1)])
        self.add(node, T, np.where(T[:, :, 1].mean(1) > .485, 0x6b523c, 0x53402f), mt.RUBBLE)
        for s in (-1, 1):                                           # 四边的围板，比土高一掌
            self.add(node, box((-53. + s * 1.17, .455, -30.), (.075, .19, 5.50)), shade(0x8a6d50, r, .05), mt.TIMBER)
            self.add(node, box((-53., .455, -30. + s * 2.715), (2.265, .19, .07)), shade(0x8a6d50, r, .05), mt.TIMBER)
        for _ in range(90):                                         # 土坷垃
            s = r.uniform(.03, .075)
            x, z = r.uniform(x0 + .1, x1 - .1), r.uniform(z0 + .1, z1 - .1)
            self.add(node, rock(r, (x, .45 + r.uniform(0, .04), z), (s * 1.3, s, s), r.uniform(0, 6.28), 8), shade(0x5f4836, r, .10), mt.RUBBLE)

        def cabbage(x, z, s):
            for ring, (k, rad, rise, tone, light) in enumerate(((7, .19, .35, 0x6f8c5a, .84), (6, .145, .75, 0x86a365, .98), (5, .085, 1.15, 0xa6bb7c, 1.10))):
                t = np.arange(k) * 6.283 / k + r.uniform(0, 6.28) + r.normal(0, .12, k)
                o, q = np.stack([np.cos(t), np.zeros(k), np.sin(t)], 1), np.stack([-np.sin(t), np.zeros(k), np.cos(t)], 1)
                base = V(x, .515, z) + V(0, .03 * ring * s, 0)
                L, w = rad * s * r.uniform(.88, 1.12, k)[:, None], rad * s * .62
                mid, tip = base + o * L * .62 + V(0, 1, 0) * (L * .62 * rise), base + o * L * (1.02 if ring < 2 else .45) + V(0, 1, 0) * (L * (rise * .95 if ring < 2 else rise * 1.35))
                nrm = V(0, 1, 0) - o * .35 * rise
                nrm /= np.linalg.norm(nrm, axis=1)[:, None]
                for Q, e in ((np.stack([base - q * w * .25, base + q * w * .25, mid + q * w, mid - q * w], 1), .84), (np.stack([mid - q * w, mid + q * w, tip + q * w * .45, tip - q * w * .45], 1), 1.04)):
                    self.leafy.append((Q[:, ::-1], np.repeat(nrm[:, None], 4, 1), np.full(k, tone), np.full(k, light * e) + r.normal(0, .05, k), mt.LEAF, np.full(k, .08)))
        for z in np.arange(z0 + .32, z1 - .2, .47):
            cabbage(-53.66 + r.normal(0, .02), z + r.normal(0, .03), r.uniform(1.0, 1.32))
        for z in np.arange(z0 + .22, z1 - .15, .155):               # 葱：一把把立着
            self.tuft(-53. + r.normal(0, .035), z, .51, r, r.uniform(.24, .36), (0x5e8a58, 0x6f9b62, 0x4f7a50, 0x7da56b), 6, .035)
        ends = np.arange(z0 + .35, z1 - .2, .80)
        for i, z in enumerate(ends):                                # 豆角架：两根细竹交叉，顶上一根横杆
            for s in (-1, 1):
                self.add(node, cyl((-52.34 + s * .17, .44, z), (-52.34 - s * .05, 1.06, z + r.normal(0, .03)), .011, .009, 5), 0xa58f5c, mt.TIMBER)
            for _ in range(3):
                q = V(-52.34 + r.normal(0, .07), r.uniform(.60, .97), z + r.normal(0, .22))
                self.leaves(q, V(.13, .17, .17), 17, .115, (0x6f8f4d, 0x82a05a, 0x587a43), r, .45, sway=.25)
        self.add(node, cyl((-52.34, 1.03, ends[0] - .1), (-52.34, 1.03, ends[-1] + .1), .012, .012, 6), 0xa58f5c, mt.TIMBER)

    def laundry(self):
        """小院的晾衣绳：工装、长裤、床单、毛巾，布面有褶、下摆随风摆。"""
        r = np.random.default_rng(97)
        node = 'VIS_yard/Clothes line'
        xs = np.linspace(-51., -43., 17)
        sag = lambda x: 3.06 - .17 * (1 - ((x + 47.) / 4.) ** 2)
        P = np.stack([xs, sag(xs), np.full(17, -36.8)], 1)
        for a, b in zip(P[:-1], P[1:]):
            self.add(node, cyl(a, b, .015, .015, 5, False), 0xcfc3a2, mt.CLOTH)

        def cloth(x, w, h, tone, out=lambda u, v: (0., 0.), nu=8, nv=9, trim=None, fold=1.):
            """u 横向 0…1，v 从绳子往下 0…1；out 给这一点相对方片的横移和加长。"""
            u, v = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1))
            dx, dy = out(u, v)
            f, g = r.uniform(0, 6.28), r.uniform(1.6, 2.4)
            X = x + (u - .5) * w + dx
            Y = sag(x + (u - .5) * w) - .015 - v * h + dy
            D = fold * (.030 + .040 * v) * np.sin(u * 6.283 * g + f + v * 1.4) + .09 * v ** 1.5 * (.75 + .25 * np.sin(u * 3.1 + f)) + (.022 * (v < .02))
            G = np.stack([X, Y, -36.8 - D], -1)
            gu, gv = np.gradient(G, axis=1), np.gradient(G, axis=0)
            N = np.cross(gu, gv)
            N /= np.linalg.norm(N, axis=-1)[..., None]
            N *= np.sign(N[..., 2:] + 1e-9) * -1                    # 朝镜头那一面
            pick = lambda M: np.stack([M[:-1, :-1], M[:-1, 1:], M[1:, 1:], M[1:, :-1]], 2).reshape((-1, 4) + M.shape[2:])
            n = nu * nv
            row = np.repeat(np.arange(nv), nu)
            col = np.full(n, tone)
            if trim is not None:
                col = np.where((row == nv - 1) | (row == 1), trim, col)
            self.leafy.append((pick(G), pick(N + V(0, .35, 0)), col, .92 + .10 * np.cos(np.tile(np.arange(nu), nv) * 1.7 + f) + r.normal(0, .015, n), mt.LEAF, pick(v ** 1.3) * .95))
            for k in (.12, .88):                                    # 木夹子
                q = x + (k - .5) * w
                self.add(node, box((q, sag(q) - .015, -36.8), (.030, .11, .045)), 0xb09264, mt.TIMBER)

        def jacket(x, tone, cuff):
            cloth(x, .66, .80, tone, lambda u, v: ((u - .5) * .10 * v, 0.), 8, 9, cuff)
            for s in (-1, 1):
                cloth(x + s * .40, .19, .62, tone, lambda u, v, s=s: (s * .17 * v, -.02), 3, 7, cuff, .35)

        def trousers(x, tone):
            for s in (-1, 1):
                cloth(x + s * .115, .235, .98, tone, lambda u, v, s=s: (s * .035 * v, 0.), 4, 9, None, .45)
        jacket(-50.1, 0x5d7f86, 0x4a686f)
        trousers(-49.05, 0x55606a)
        cloth(-47.55, 1.55, 1.12, 0xd8cdb2, nu=14, trim=0x9db0a8)
        jacket(-45.95, 0xb06a4c, 0x8d5138)
        cloth(-44.95, .42, .62, 0x9fae8a, nu=6, nv=6, trim=0xd8cdb2)
        cloth(-44.3, .42, .60, 0xd4c08a, nu=6, nv=6, trim=0xb06a4c)

    def warehouse(self):
        """站界西边那座砖库房的墙面：勒脚、壁柱、腰线、檐口、落水管、窗台。原来是一整块平墙。"""
        node = 'VIS_scatter/West warehouse'
        x0, x1, z0, z1 = -103.3, -84.3, -27.5, -18.5
        brick, stone = 0x7f5d4b, 0x8f8a7a
        for z, s in ((z0, -1), (z1, 1)):
            self.add(node, box(((x0 + x1) / 2, .32, z + s * .07), (x1 - x0 + .28, .74, .16)), stone, mt.CONCRETE)
            for y, h, d in ((4.05, .20, .10), (7.52, .30, .16)):
                self.add(node, box(((x0 + x1) / 2, y, z + s * d / 2), (x1 - x0 + d * 2, h, d)), stone, mt.CONCRETE)
            for x in np.linspace(x0 + .3, x1 - .3, 5):
                self.add(node, box((x, 3.9, z + s * .09), (.62, 7.0, .20)), brick, mt.BRICK)
        for x, s in ((x1, 1), (x0, -1)):
            self.add(node, box((x + s * .07, .32, (z0 + z1) / 2), (.16, .74, z1 - z0 + .28)), stone, mt.CONCRETE)
            for y, h, d in ((4.05, .20, .10), (7.52, .30, .16)):
                self.add(node, box((x + s * d / 2, y, (z0 + z1) / 2), (d, h, z1 - z0 + d * 2)), stone, mt.CONCRETE)
            for z in np.linspace(z0 + .3, z1 - .3, 3):
                self.add(node, box((x + s * .09, 3.9, z), (.20, 7.0, .62)), brick, mt.BRICK)
        for x, z in ((x1 + .20, z0 + 1.2), (x1 - 2.6, z0 - .20), (x1 + .20, z1 - 1.2)):
            self.add(node, cyl((x, .25, z), (x, 7.6, z), .075, .075, 8), 0x4d5b57, mt.ZINC)
            for y in (1.4, 4.6, 6.9):
                self.add(node, box((x, y, z), (.21, .06, .21)), 0x3a4546, mt.IRON)

    def troughs(self, boxes):
        """轨道边的电缆槽：一块块水泥盖板，个别翘角、个别换成了木板。"""
        r = np.random.default_rng(45)
        node = 'VIS_track/Cable troughs'
        for lo, hi in boxes:
            along = 0 if hi[0] - lo[0] > hi[2] - lo[2] else 2
            across = 2 - along
            n = max(1, int(round((hi[along] - lo[along]) / .52)))
            step = (hi[along] - lo[along]) / n
            w = min(hi[across] - lo[across], .62)
            mid = (lo[across] + hi[across]) / 2
            for s in (-1, 1):
                c, size = V(0, .022, 0), V(0, .044, 0)
                c[along], c[across] = (lo[along] + hi[along]) / 2, mid + s * (w / 2 + .035)
                size[along], size[across] = hi[along] - lo[along], .06
                self.add(node, box(c, size), 0x6e6a5e, mt.CONCRETE)
            for i in range(n):
                c, size = V(0, .031, 0), V(0, .046, 0)
                c[along], c[across] = lo[along] + (i + .5) * step, mid + r.normal(0, .004)
                size[along], size[across] = step - .022, w
                old = r.random() < .12
                tilt = r.normal(0, .006) if r.random() < .8 else r.choice((-1, 1)) * .03
                self.add(node, box(c, size, rot(r.normal(0, .008), tilt if along == 2 else 0, tilt if along == 0 else 0)), shade(0x6d5b49 if old else 0x858074, r, .07), mt.TIMBER if old else mt.CONCRETE)
                if not old and r.random() < .5:                     # 起吊孔
                    for s in (-1, 1):
                        q = V(0, .055, 0)
                        q[along], q[across] = c[along], c[across] + s * w * .28
                        size = V(.05, .004, .05)
                        size[along] = .10
                        self.add(node, box(q, size), 0x35332e, mt.IRON)

    def ramp(self):
        """上司机室的坡道：钢梁上横铺旧木板，一块块看得出缝。顶面贴着原来的坡面，走起来还是那条坡。"""
        r = np.random.default_rng(46)
        node = 'VIS_track/Cab ramp deck'
        a, b = V(-10, -.005, -32.04), V(-10, 5.195, -14.04)             # 木板面贴着踩得到的坡面，高出一公分
        d = b - a
        ln = np.linalg.norm(d)
        d /= ln
        pitch = -np.arctan2(d[1], d[2])
        n = int(ln / .245)
        for i in range(n):
            c = a + d * (i + .5) * ln / n + V(r.normal(0, .02), r.normal(0, .003) - .015, 0)
            self.add(node, box(c, (4.62 + r.normal(0, .03), .05, ln / n - .014), rot(0, pitch) @ rot(r.normal(0, .003))), shade(int(r.choice((0x7b6650, 0x86705a, 0x6d5a48, 0x907a60))), r, .06), mt.TIMBER)
        # 坡道是实心的：两侧砌石挡墙，顶上一道水泥压边
        for s in (-1, 1):
            x0, x1 = -10 + s * 2.10, -10 + s * 2.50
            p = np.array([[x0, -.05, a[2]], [x1, -.05, a[2]], [x1, -.05, b[2]], [x0, -.05, b[2]], [x0, .0, a[2]], [x1, .0, a[2]], [x1, b[1] - .10, b[2]], [x0, b[1] - .10, b[2]]])
            self.add(node, outward(quads(p, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])), 0x7d7362, mt.BRICK)
        self.add(node, box((-10, b[1] / 2 - .1, b[2] + .05), (4.9, b[1] + .1, .10)), 0x7d7362, mt.BRICK)
        for s in (-1, 1):
            self.add(node, beam(a + V(s * 2.40, -.02, 0), b + V(s * 2.40, -.02, 0), .22, .10), 0x8d887b, mt.CONCRETE)

    # ------------------------------------------------------------ 平交道口（两条车道穿过轨道的地方）
    def coal(self):
        """煤仓：一堆有棱有角的碎煤，中间高、四边贴着仓板。"""
        r = np.random.default_rng(77)
        node = 'VIS_yard/Coal heap'
        x0, x1, z0, z1, floor = -78.12, -69.88, 14.34, 19.66, 1.10
        nx, nz = 26, 17
        X, Z = np.meshgrid(np.linspace(x0, x1, nx), np.linspace(z0, z1, nz))
        u, v = (X - (x0 + x1) / 2) / ((x1 - x0) / 2), (Z - (z0 + z1) / 2) / ((z1 - z0) / 2)
        peak = np.exp(-((u + .38) / .42) ** 2 - ((v - .1) / .75) ** 2) + .82 * np.exp(-((u - .46) / .40) ** 2 - ((v + .15) / .70) ** 2)
        H = floor + .03 + .62 * peak * (1 - u ** 6) * (1 - v ** 4) + r.normal(0, .035, X.shape)
        G = np.stack([X, H, Z], -1)
        a, b, c, d = G[:-1, :-1].reshape(-1, 3), G[:-1, 1:].reshape(-1, 3), G[1:, 1:].reshape(-1, 3), G[1:, :-1].reshape(-1, 3)
        T = np.concatenate([np.stack([a, d, c], 1), np.stack([a, c, b], 1)])
        self.add(node, T, np.array([shade(0x1f2527, r, .10) for _ in range(len(T))]), mt.RUBBLE)

        def at(x, z):
            i, j = min(int((x - x0) / (x1 - x0) * (nx - 1)), nx - 2), min(int((z - z0) / (z1 - z0) * (nz - 1)), nz - 2)
            return H[j:j + 2, i:i + 2].mean()
        for _ in range(330):
            s = float(np.clip(r.lognormal(-1.42, .38), .12, .46))
            x, z = r.uniform(x0 + s * .5, x1 - s * .5), r.uniform(z0 + s * .5, z1 - s * .5)
            tone = 0x343c3f if r.random() < .22 else 0x22292b
            self.add(node, rock(r, (x, at(x, z) + s * .10, z), (s, s * r.uniform(.62, .95), s * r.uniform(.7, 1.1)), r.uniform(0, 6.28), n=9, flat=.8), shade(tone, r, .10), mt.RUBBLE)
        # 煤灰池：原来是一块平白板上搁几个球，换成扒平的灰堆、炉渣和一把铁锹
        ax0, ax1, az0, az1 = -77.8, -72.2, 7.3, 10.5
        nx, nz = 22, 13
        X, Z = np.meshgrid(np.linspace(ax0, ax1, nx), np.linspace(az0, az1, nz))
        u, v = (X - (ax0 + ax1) / 2) / ((ax1 - ax0) / 2), (Z - (az0 + az1) / 2) / ((az1 - az0) / 2)
        A = .505 + .26 * np.exp(-((u + .55) / .38) ** 2 - ((v - .35) / .62) ** 2) + .15 * np.exp(-((u - .30) / .34) ** 2 - ((v + .1) / .55) ** 2)
        A = np.where(np.abs(v) > .99, .50, A + r.normal(0, .012, X.shape))
        G = np.stack([X, A, Z], -1)
        a, b, c, d = G[:-1, :-1].reshape(-1, 3), G[:-1, 1:].reshape(-1, 3), G[1:, 1:].reshape(-1, 3), G[1:, :-1].reshape(-1, 3)
        self.add(node, np.concatenate([np.stack([a, d, c], 1), np.stack([a, c, b], 1)]), 0x77756b, mt.CONCRETE)

        def ash(x, z):
            i, j = min(int((x - ax0) / (ax1 - ax0) * (nx - 1)), nx - 2), min(int((z - az0) / (az1 - az0) * (nz - 1)), nz - 2)
            return A[j:j + 2, i:i + 2].mean()
        for _ in range(64):
            s = float(np.clip(r.lognormal(-2.1, .45), .06, .26))
            x, z = r.uniform(ax0 + .15, ax1 - .15), r.uniform(az0 + .15, az1 - .15)
            self.add(node, rock(r, (x, ash(x, z) + s * .08, z), (s, s * .7, s * r.uniform(.7, 1.1)), r.uniform(0, 6.28), n=9, flat=.8), shade(int(r.choice((0x3b3a37, 0x4a443d, 0x2c2e2e))), r, .10), mt.RUBBLE)
        y = ash(-74.2, 8.9)                                                                             # 插在灰里的铁锹
        self.add(node, cyl((-74.2, y + .10, 8.9), (-73.94, y + 1.12, 8.62), .021, .021, 8), 0x89765b, mt.TIMBER)
        self.add(node, box((-74.22, y + .06, 8.92), (.24, .30, .02), rot(-.75, .28)), 0x52605c, mt.IRON)
        self.add(node, cyl((-74.03, y + 1.12, 8.54), (-73.85, y + 1.12, 8.70), .018, .018, 7), 0x89765b, mt.TIMBER)
        for _ in range(26):                                                                             # 仓板外掉出来的几块，都不到脚踝
            s = r.uniform(.05, .11)
            x, z = (r.uniform(x0, x1), z0 - .42 - abs(r.normal(0, .35))) if r.random() < .7 else (x1 + .42 + abs(r.normal(0, .3)), r.uniform(z0, z1))
            self.add(node, rock(r, (x, s * .16, z), (s, s * .8, s), r.uniform(0, 6.28), n=8), 0x23292b, mt.RUBBLE)

    def lash(self, covers):
        """盖布的货垛：布顶压两条木板、勒三道绑带，不再是一块光板。"""
        node = 'VIS_yard/Freight lashings'
        for a, b in covers:
            o, turn = V((a[0] + b[0]) / 2, 0, (a[2] + b[2]) / 2), b[2] - a[2] > b[0] - a[0]
            top, long, wide = b[1], max(b[0] - a[0], b[2] - a[2]), min(b[0] - a[0], b[2] - a[2])
            M = rot(np.pi / 2) if turn else np.eye(3)                                                   # 货垛有横有竖：都按横的摆，竖的整个转过来

            def put(c, size, code, cls, lean=np.eye(3)):
                self.add(node, box(o + M @ V(*c), size, M @ lean), code, cls)
            for s in (-1, 1):
                put((s * .05, top + .022, s * wide * .27), (long * .93, .044, .17), 0x8f7354, mt.TIMBER)
            for k in (-.36, 0., .36):
                u = k * long
                put((u, top + .050, 0), (.085, .014, wide + .05), 0x4a4a3c, mt.CLOTH)
                for s in (-1, 1):
                    put((u, top * .5 + .17, s * (wide / 2 + .018)), (.085, top - .24, .014), 0x4a4a3c, mt.CLOTH)
                put((u, top * .62, -wide / 2 - .045), (.12, .20, .05), 0x82908b, mt.STEEL)
                put((u, top + .064, wide * .10), (.13, .022, .20), 0x82908b, mt.STEEL)
            for s in (-1, 1):                                                                           # 布边垂下来的一圈
                put((0, top - .17, s * (wide / 2 + .006)), (long + .03, .26, .02), 0x716e58, mt.CLOTH, rot(0, s * -.05))
                put((s * (long / 2 + .006), top - .17, 0), (.02, .26, wide + .03), 0x716e58, mt.CLOTH, rot(0, 0, s * .05))

    def crates(self, boxes):
        """大木货箱：垫木、一条条钉的箱板、四角立柱、斜撑、铁角、钢带和喷上去的朝上箭头。外形不超出原来那只素箱子。"""
        r = np.random.default_rng(79)
        node = 'VIS_yard/Shipping crates'
        tones = (0x8d7558, 0x7f6a50, 0x98805f, 0x746049, 0x87704f)
        for a, b in boxes:
            o, turn = V((a[0] + b[0]) / 2, 0, (a[2] + b[2]) / 2), b[2] - a[2] > b[0] - a[0]
            h, w, d = b[1], max(b[0] - a[0], b[2] - a[2]), min(b[0] - a[0], b[2] - a[2])
            M = rot(np.pi / 2) if turn else np.eye(3)

            def put(c, size, code, cls, lean=np.eye(3)):
                self.add(node, box(o + M @ V(*c), size, M @ lean), code, cls)
            wood = lambda: shade(int(r.choice(tones)), r, .07)
            put((0, h / 2 + .03, 0), (w - .10, h - .16, d - .10), 0x3a2f26, mt.TIMBER)                      # 板缝里看见的暗处
            for k in (-.38, 0., .38):
                put((k * w, .055, 0), (.12, .11, d), 0x665546, mt.TIMBER)
            n = max(3, int(round((h - .14) / .19)))
            for i in range(n):                                                                          # 横钉的侧板
                y, q = .12 + (i + .5) * (h - .16) / n, (h - .16) / n - .014
                for s in (-1, 1):
                    put((0, y, s * (d / 2 - .038)), (w - .05, q, .026), wood(), mt.TIMBER, rot(0, 0, r.normal(0, .0015)))
                    put((s * (w / 2 - .038), y, 0), (.026, q, d - .06), wood(), mt.TIMBER)
            m = max(4, int(round(d / .20)))
            for i in range(m):                                                                          # 顶板顺长边铺
                put((r.normal(0, .006), h - .030, -d / 2 + (i + .5) * d / m), (w - .01, .034, d / m - .012), wood(), mt.TIMBER, rot(r.normal(0, .002)))
            batten = 0x9a8261
            for sx in (-1, 1):
                put((sx * w * .36, h + .004, 0), (.13, .034, d - .02), batten, mt.TIMBER)                    # 顶上两道压条
                for sz in (-1, 1):
                    put((sx * (w / 2 - .075), h / 2 + .03, sz * (d / 2 - .014)), (.13, h - .15, .026), batten, mt.TIMBER)
                    put((sx * (w / 2 - .014), h / 2 + .03, sz * (d / 2 - .075)), (.026, h - .15, .12), batten, mt.TIMBER)
                    for y in (.17, h - .10):                                                            # 铁包角
                        put((sx * (w / 2 - .06), y, sz * (d / 2 + .001)), (.125, .12, .006), 0x4a5552, mt.IRON)
                        put((sx * (w / 2 + .001), y, sz * (d / 2 - .06)), (.006, .12, .125), 0x4a5552, mt.IRON)
            for s in (-1, 1):
                for y in (.17, h - .10):
                    put((0, y, s * (d / 2 - .014)), (w - .28, .11, .026), batten, mt.TIMBER)
                q, e = V(-w / 2 + .16, .24, s * (d / 2 - .016)), V(w / 2 - .16, h - .17, s * (d / 2 - .016))      # 长边一道斜撑
                if s > 0:
                    q[1], e[1] = e[1], q[1]
                self.add(node, beam(o + M @ q, o + M @ e, .022, .10), batten, mt.TIMBER)
            for k in (-.17, .17):                                                                       # 两道钢带
                put((k * w, h + .022, 0), (.034, .004, d + .008), 0x82908b, mt.STEEL)
                for s in (-1, 1):
                    put((k * w, h / 2 + .06, s * (d / 2 + .003)), (.034, h - .10, .004), 0x82908b, mt.STEEL)
            for k in (-.055, .055):                                                                     # 朝上的箭头，喷在顶板和两头
                u = w * .02 + k * 2.4
                put((u, h - .0115, -d * .06), (.030, .003, d * .34), 0x2b2c2a, mt.PLAIN)
                for s in (-1, 1):
                    put((u + s * .042, h - .0115, d * .07), (.030, .003, .135), 0x2b2c2a, mt.PLAIN, rot(s * -.72))

    def crossings(self):
        """道口木板压在轨头以下：踩得到的地面在 0，板顶高了脚会陷进去。"""
        r = np.random.default_rng(43)
        node, top = 'VIS_track/Road crossings', .098
        for line, z in (('W', 56.), ('E', 55.)):
            x = float(gd.rail_x(-z, line))
            for a, b in ((-1.75, -.99), (-.76, .76), (.99, 1.75)):
                n = max(1, int(round((b - a) / .25)))
                w = (b - a) / n
                for i in range(n):
                    for k in range(3):
                        ln = 6.6 / 3
                        self.add(node, box((x + a + (i + .5) * w, top - .045 + r.normal(0, .003), z - 3.3 + (k + .5) * ln), (w - .012, .09, ln - .014), rot(r.normal(0, .003), r.normal(0, .002))), shade(0x6d5b49, r, .09), mt.TIMBER)
                for s in (-1, 1):
                    self.add(node, box((x + (a + b) / 2, top / 2, z + s * 3.36), (b - a, top, .12)), 0x5b4c3e, mt.TIMBER)
            for s in (-1, 1):                                       # 两侧斜坡
                p = np.array([[x + s * 1.75, top - .006, z - 3.3], [x + s * 1.75, top - .006, z + 3.3], [x + s * 2.9, .0, z + 3.3], [x + s * 2.9, .0, z - 3.3]])
                self.ground['VIS_track/Crossing ramps'].append(up(quads(p, [(0, 1, 2, 3)])))

    # ------------------------------------------------------------ 边界：旧围栏断开的地方用实物堵上
    def boundary(self, covered):
        """covered(x, z) 返回那一点附近有没有高过 0.7 m 的旧实物。"""
        r = np.random.default_rng(47)
        land = np.array([(q[0], -q[-1]) for q in self.L['land']], 'f8')
        area = .5 * np.sum(land[:, 0] * np.roll(land[:, 1], -1) - np.roll(land[:, 0], -1) * land[:, 1])
        if area < 0:
            land = land[::-1]
        node = 'VIS_yard/Station boundary fill'
        spans = []
        for a, b in zip(land, np.roll(land, -1, 0)):
            d = b - a
            ln = np.linalg.norm(d)
            d /= ln
            out = V(d[1], -d[0])                                    # 逆时针轮廓的外侧
            t = np.arange(.25, ln, .5)
            need = []
            for s in t:
                p = a + d * s
                train = min(abs(p[0] - gd.rail_x(-p[1], 'W')), abs(p[0] - gd.rail_x(-p[1], 'E'))) < 3.45 and abs(p[1]) > 30
                gate = min(gd.along(p, *q)[1] for q in gd.BOOMS) < 1.1
                need.append(not train and not gate and not covered(p[0], p[1]) and not self.deck(p[0], p[1]))
            need = np.array(need + [False])
            k = 0
            while k < len(t):
                if need[k]:
                    e = k
                    while need[e]:
                        e += 1
                    if (e - k) * .5 >= .9:
                        spans.append((a + d * (t[k] - .25), a + d * (t[e - 1] + .25), out))
                    k = e
                else:
                    k += 1
        a, b = np.array([-77.2, -4.28]), np.array([-78.5, -6.1])     # 西栏木口南边：配重箱和旧围栏之间空着两米多，人却走不出去
        spans.append((a, b, V(b[1] - a[1], a[0] - b[0]) / np.linalg.norm(b - a)))
        for a, b, out in spans:
            ln = np.linalg.norm(b - a)
            d = (b - a) / ln
            yaw = np.arctan2(d[0], d[1])
            style = r.random()
            if style < .55:                                         # 立着的旧枕木墙，一根高一根低
                s = .13
                while s < ln - .05:
                    w = r.uniform(.21, .26)
                    h = r.uniform(1.12, 1.52)
                    p = a + d * s + out * (.16 + r.normal(0, .015))
                    self.add(node, box((p[0], h / 2 - .06, p[1]), (.15 + r.normal(0, .01), h + .12, w), rot(yaw, r.normal(0, .012), r.normal(0, .02))), shade(int(r.choice((0x6a5a49, 0x78695a, 0x5d4f42, 0x827463))), r, .08), mt.TIMBER)
                    s += w + .012
                for y in (.38, 1.0):
                    q0, q1 = a + out * .27, b + out * .27
                    self.add(node, beam((q0[0], y, q0[1]), (q1[0], y, q1[1]), .10, .055), 0x5f3f31, mt.RUST)
            else:                                                   # 水泥墩，墩面刷过黄黑斜纹
                n = max(1, int(round(ln / 2.1)))
                w = ln / n
                for i in range(n):
                    p = a + d * (i + .5) * w + out * .30
                    tint = shade(0x8d887b, r, .05)
                    R = rot(yaw + r.normal(0, .012))
                    self.add(node, box((p[0], .16, p[1]), (.60, .34, w - .05), R), tint, mt.CONCRETE)
                    self.add(node, box((p[0], .72, p[1]), (.42, .80, w - .05), R, (.52, 1.)), tint, mt.CONCRETE)
                    for k in range(4):
                        z = (-.36 + k * .24) * (w - .3)
                        c = V(p[0], .74, p[1]) + R @ V(-.166, 0, z)
                        self.add(node, box(c, (.012, .26, .16 * w / 2.1), R @ rot(0, .35, .125)), 0xc4932f if k % 2 == 0 else 0x3a3b38, mt.PAINT)
                    for k in (-1, 1):
                        c = V(p[0], 1.13, p[1]) + R @ V(0, 0, k * (w / 2 - .32))
                        self.add(node, cyl(c, c + V(0, .07, 0), .035, .035, 6), 0x5c4334, mt.RUST)
        return spans

    def deck(self, x, z):
        """接客亭木台：台子本来就伸到站界外，那一段用台边的链条拦。"""
        return 27.5 < x < 40.5 and -56.5 < z < -48.5

    def clear_deck(self):
        """木台上不留草和碎屑：板面只高出地面 3 公分，草会从板子里冒出来，木条会埋掉半截。撒完再拣走，别处的位置一处不动。"""
        on = lambda T: 29.6 < T[..., 0].mean() < 36.4 and -51.8 < T[..., 2].mean() < -46.4
        self.leafy = [q for q in self.leafy if q[4] != mt.GRASS or not on(q[0])]
        for key, parts in self.solid.items():
            if key[0] == 'VIS_yard/Loose debris':
                parts[:] = [p for p in parts if not on(p[0])]

    def chain(self, pts, node='VIS_yard/Shelter chain rail'):
        for (x0, z0), (x1, z1) in zip(pts[:-1], pts[1:]):
            n = max(1, int(round(np.hypot(x1 - x0, z1 - z0) / 1.6)))
            for i in range(n):
                a, b = V(x0 + (x1 - x0) * i / n, 0, z0 + (z1 - z0) * i / n), V(x0 + (x1 - x0) * (i + 1) / n, 0, z0 + (z1 - z0) * (i + 1) / n)
                self.add(node, box(a + V(0, .50, 0), (.09, 1.0, .09)), 0xc4932f if i % 2 else 0x33363a, mt.PAINT)
                q = np.linspace(0, 1, 6)
                p = a[None] + (b - a)[None] * q[:, None] + V(0, 1, 0) * (.92 - .75 * q * (1 - q))[:, None]
                for k in range(5):
                    self.add(node, beam(p[k], p[k + 1], .03, .03), 0x6d6a62, mt.STEEL)
        self.add(node, box((pts[-1][0], .5, pts[-1][1]), (.09, 1.0, .09)), 0x33363a, mt.PAINT)

    def booms(self):
        """车道出站的地方：红白栏木落着，边上有配重箱。车道画到哪儿，栏木就在哪儿；箱子和立柱压着站界线摆，别伸到空气墙里边来。"""
        node = 'VIS_yard/Road booms'
        land = [(q[0], -q[-1]) for q in self.L['land']]
        for q0, q1 in gd.BOOMS:
            (x0, z0), (x1, z1) = gd.onto(land, q0), gd.onto(land, q1)
            if q0 == (1., 61.6):                                     # 从站界凹角起头的那根：配重块会探进站里 20 公分，整根往东让 80 公分
                x0 += .8
            w = float(np.hypot(x1 - x0, z1 - z0))
            R = rot(-np.arctan2(z1 - z0, x1 - x0))
            o = V((x0 + x1) / 2, 0, (z0 + z1) / 2)
            at = lambda *q: o + R @ V(*q)
            self.add(node, box(at(-w / 2 + .10, .55, 0), (.44, 1.10, .50), R), 0x7c352b, mt.PAINT)
            self.add(node, box(at(-w / 2 + .10, 1.13, 0), (.52, .06, .58), R), 0x4a4038, mt.IRON)
            self.add(node, box(at(-w / 2 - .42, 1.02, 0), (.42, .34, .30), R), 0x3a3b38, mt.IRON)
            a, b = -w / 2 + .32, w / 2 - .10
            n = int(round((b - a) / .62))
            for i in range(n):
                self.add(node, box(at(a + (i + .5) * (b - a) / n, 1.02, 0), ((b - a) / n, .12, .08), R), 0xa8432f if i % 2 else 0xd9cfb4, mt.PAINT)
            self.add(node, box(at(b, .50, 0), (.14, 1.0, .14), R), 0x4a4038, mt.IRON)
            self.add(node, box(at(b, .06, 0), (.40, .14, .40), R), 0x8a8577, mt.CONCRETE)
            for i in range(1, int(w / 1.5)):
                self.add(node, box(at(a + i * 1.5, .74, 0), (.025, .46, .025), R), 0xc9bfa4, mt.PAINT)

    # ------------------------------------------------------------ 出口门架
    def gates(self):
        points = []
        names = ('north', 'west', 'east', 'bell')
        for k, e in enumerate(('north', 'west', 'east', 'bell')):
            x, z = next((q['position'][0], -q['position'][2]) for q in self.L['exits'] if q['id'] == e)
            node = 'VIS_gameplay/Exit ' + names[k]
            for s in (-1, 1):
                px = x + s * 1.70
                self.add(node, box((px, .19, z), (.62, .44, .62), None, (.86, .86)), 0x8a8577, mt.CONCRETE)
                self.add(node, box((px, .425, z), (.36, .03, .36)), 0x4b4540, mt.RUST)
                for dx, dz, w, d in ((0, .085, .20, .022), (0, -.085, .20, .022), (0, 0, .020, .15)):    # 工字钢立柱
                    self.add(node, box((px + dx, 1.80, z + dz), (w, 2.75, d)), 0x3f5a54, mt.PAINT)
                for i in range(4):
                    self.add(node, box((px, .60 + i * .22, z), (.215, .21, .198)), 0xc4932f if i % 2 == 0 else 0x33363a, mt.PAINT)
                for dx in (-1, 1):
                    for dz in (-1, 1):
                        self.add(node, cyl((px + dx * .14, .44, z + dz * .14), (px + dx * .14, .475, z + dz * .14), .022, .022, 6), 0x6a5648, mt.RUST)
                self.add(node, beam((px, 2.55, z), (px - s * .62, 3.12, z), .07, .07), 0x3f5a54, mt.PAINT)
            for y in (3.10, 3.42):
                self.add(node, box((x, y, z), (4.1, .09, .12)), 0x3f5a54, mt.PAINT)
            for i in range(9):
                a = x - 1.92 + i * .48
                self.add(node, beam((a, 3.12 if i % 2 else 3.40, z), (a + .48 if i < 8 else a, 3.40 if i % 2 else 3.12, z), .035, .035), 0x3f5a54, mt.PAINT)
            # 牌子朝南、仰起来：俯视镜头里读得清，也吃得到太阳
            R = rot(0, .66, 0)
            c = V(x, 2.70, z - .36)
            self.add(node, box(c + R @ V(0, 0, .030), (3.42, .98, .035), R), 0x2f4a45, mt.PAINT)
            for dx in (-1.72, 1.72):
                self.add(node, box(c + R @ V(dx, 0, .01), (.05, 1.02, .08), R), 0x5a4a3c, mt.IRON)
            for dy in (-.50, .50):
                self.add(node, box(c + R @ V(0, dy, .01), (3.48, .05, .08), R), 0x5a4a3c, mt.IRON)
            for dx in (-1.1, 1.1):
                self.add(node, beam(c + R @ V(dx, .5, .05), (x + dx, 3.12, z), .04, .04), 0x4a4038, mt.IRON)
                self.add(node, beam(c + R @ V(dx, -.42, .06), (x + dx, 3.10, z + .02), .035, .035), 0x4a4038, mt.IRON)
            self.sign(node, c + R @ V(0, 0, .010), R, 3.34, .90, names[k])
            # 牌顶两盏搪瓷罩灯：抬高靠后，不挡字；灯泡材质夜里亮
            for dx in (-1.05, 1.05):
                self.add(node, beam((x + dx, 3.42, z), (x + dx, 3.80, z - .26), .035, .035), 0x3a4546, mt.IRON)
                self.add(node, cyl((x + dx, 3.88, z - .30), (x + dx, 3.75, z - .34), .05, .17, 12, False), 0x33524c, mt.PAINT)
                self.add(node, cyl((x + dx, 3.77, z - .335), (x + dx, 3.72, z - .35), .055, .045, 8), 0xffe2a8, mt.PLAIN, 'lamp')
                points.append(('gate', (x + dx, 3.73, z - .348), .055))
        return points

    def sign(self, node, c, R, w, h, name, back=False):
        """牌面：贴 signs.py 图集里的一格，朝 -Z。"""
        from . import signs
        u0, v0, u1, v1 = signs.UV[name]
        p = np.array([[-w / 2, -h / 2, 0], [-w / 2, h / 2, 0], [w / 2, h / 2, 0], [w / 2, -h / 2, 0]]) @ R.T + c
        q = np.array([[u0, v0], [u0, v1], [u1, v1], [u1, v0]], 'f8')
        i = np.array([[0, 1, 2], [0, 2, 3]])
        self.add(node, p[i], 0xffffff, mt.PLAIN, 'signs', q[i])

    def repeaters(self):
        """旧包里丢了贴图的另外几块牌：东西两台的站名、南端进路复示、当班揭示。"""
        for name, x, y, z, w, h, tilt, node in (('platE', 38.2, 4.35, 39.80, 4.6, 1.27, .36, 'VIS_yard/Platform E name board'), ('platW', -38.2, 4.19, 39.54, 4.6, 1.27, .36, 'VIS_yard/Platform W name board'),
                                                ('route', -7.3, 2.4, -44.77, 2.6, .60, .36, 'VIS_yard/South route board'),
                                                ('manifest', -17.0, 2.1, -38.16, 2.75, .86, 0., 'VIS_yard/Manifest header')):
            R, c = rot(0, tilt, 0), V(x, y, z)
            self.sign(node, c, R, w, h, name)
            self.add(node, box(c + R @ V(0, 0, .05), (w + .10, h + .10, .07), R), 0x37504a, mt.PAINT)
            if name == 'platE':
                for dy in (-.36, .36):                              # 抱在吊机立柱上的两道托臂
                    self.add(node, box((x, y + dy, 40.12), (.60, .07, .50)), 0x3a4546, mt.IRON)
            if name == 'platW':                                     # 牌子躲开雨棚的桁架，四根撑杆接到信号杆上
                for dx in (-.15, .15):
                    for dy in (-.36, .36):
                        self.add(node, beam(c + R @ V(dx * 2, dy, .07), (x + dx, y + dy * .8, 40.26), .06, .06), 0x3a4546, mt.IRON)
        # 机车顶上的指路牌：前后两张皮，中间是空的，从镜头往下看会透出背面那张的反字，补上牌身
        self.add('VIS_buildings/BLD_loco017/BLD_loco017_Roof/Route board body', box((2.9, 11.40, -8.20), (5.62, .72, .24)), 0x23302c, mt.PAINT)
        for home, _, _, w, h, (x, y, z), k in NAMES:                # 外墙名牌的牌身：原来只有一张薄皮。顶上两只挂码搭在檐口
            node, w, h = 'VIS_buildings/BLD_%s/BLD_%s_Roof/Name boards' % (home, home), w * k, h * k
            self.add(node, box((x, y, z + .034), (w + .10, h + .10, .06)), 0x2c3532, mt.IRON)
            for s in (-.36, .36):
                self.add(node, box((x + w * s, y + h / 2 + .02, z + .22), (.06, .05, .34)), 0x3a4546, mt.IRON)
        roof, tilt = 'VIS_buildings/BLD_awningW/BLD_awningW_Roof/Mast flashing', rot(0, 0, .2198)         # 信号杆从西台雨棚的瓦面穿出来：根部包一圈泛水，随屋顶收起
        self.add(roof, box((-38.2, 5.555, 40.4), (.70, .05, .70), tilt), 0x8a9490, mt.ZINC)
        self.add(roof, box((-38.2, 5.63, 40.4), (.50, .16, .50), tilt, (.86, .86)), 0x8a9490, mt.ZINC)

    # ------------------------------------------------------------ 石头
    def rocks(self, comps):
        """comps: 旧碎石件的 (中心, 尺寸)；原位换成凸包石块，再补几颗小的靠在旁边。"""
        import cv2
        r = np.random.default_rng(59)
        node = 'VIS_scatter/Rubble bank'
        tones = (0x7b7868, 0x6c6c60, 0x86806c, 0x5f6258, 0x90897a)
        land = np.array([(q[0], -q[-1]) for q in self.L['land']], 'f8')
        site, out = land.astype('f4').reshape(-1, 1, 2), gd.miter(land, 1.)

        def clear(T):
            """露出地面的部分别伸进站界线内 22 公分以上：空气墙的面在 30 公分，人贴着走会从石头里穿过去。"""
            q = T.reshape(-1, 3)
            q = q[q[:, 1] > .05]
            d = np.array([cv2.pointPolygonTest(site, (float(x), float(z)), True) for x, _, z in q])
            if not len(d) or d.max() <= .22:
                return T
            m = out(q[d.argmax()][None, [0, 2]])[0][0] * (d.max() - .22)
            return T + V(m[0], 0, m[1])
        for c, s in comps:
            if min(abs(c[0] - gd.rail_x(-c[2], 'W')), abs(c[0] - gd.rail_x(-c[2], 'E'))) < 3.9 and abs(c[2]) > 8:
                continue                                            # 旧石头压在轨道上，车会从石头里穿过去
            if gd.off_relief(c[0], -c[2]) < 2.3 + max(s[0], s[2]) / 2 or gd.off_route(c[0], -c[2]) < 3.9 + max(s[0], s[2]) / 2:
                continue
            base = c[1] - s[1] / 2
            k = r.uniform(1.0, 1.25)
            size = V(s[0] * k * 1.05, max(s[1] * 1.15, .5), s[2] * k)
            T = rock(r, (c[0], base + size[1] * .5 + .10, c[2]), size, r.uniform(0, 6.28), int(r.integers(13, 20)), .75)
            self.add(node, clear(T), shade(int(r.choice(tones)), r, .07), mt.ROCK)
            for _ in range(int(r.integers(1, 4))):
                a, d = r.uniform(0, 6.28), r.uniform(.6, 1.15) * max(s[0], s[2])
                q = r.uniform(.12, .34)
                if gd.off_route(c[0] + np.cos(a) * d, -c[2] - np.sin(a) * d) < 4.:
                    continue
                self.add(node, clear(rock(r, (c[0] + np.cos(a) * d, max(base + .62, -.02) if c[1] + s[1] / 2 > .2 else .0, c[2] + np.sin(a) * d), (q * 1.3, q, q), r.uniform(0, 6.28), 9)), shade(int(r.choice(tones)), r, .08), mt.ROCK)

    # ------------------------------------------------------------ 植被
    def core(self, c, radii, tone):
        """叶丛里的暗芯：不透光，也不用把叶子堆得很密。"""
        t, f = np.arange(7) * 6.283 / 7, (-.55, .1, .68)
        ring = [np.stack([np.cos(t) * np.cos(a), np.full(7, np.sin(a)), np.sin(t) * np.cos(a)], 1) for a in f]
        for lo, hi in ((0, 1), (1, 2)):
            j = np.roll(np.arange(7), -1)
            Q = np.stack([ring[lo], ring[hi], ring[hi][j], ring[lo][j]], 1)
            n = Q.mean(1) + V(0, .3, 0)
            n /= np.linalg.norm(n, axis=1)[:, None]
            self.leafy.append((c + Q[:, ::-1] * radii, np.repeat(n[:, None], 4, 1), np.full(7, tone), np.full(7, .50 + .12 * lo), CROWN, np.full(7, .3)))
            self.shade.append((c + Q[:, ::-1] * radii * 1.36, np.repeat(n[:, None], 4, 1), np.full(7, tone), np.ones(7), CROWN, np.full(7, .3)))
        cap = np.stack([ring[2], np.repeat(V(0, .95, 0)[None], 7, 0), np.repeat(V(0, .95, 0)[None], 7, 0), ring[2][np.roll(np.arange(7), -1)]], 1)
        self.leafy.append((c + cap[:, ::-1] * radii, np.tile(V(0, 1, 0), (7, 4, 1)), np.full(7, tone), np.full(7, .72), CROWN, np.full(7, .4)))
        self.shade.append((c + cap[:, ::-1] * radii * 1.36, np.tile(V(0, 1, 0), (7, 4, 1)), np.full(7, tone), np.ones(7), CROWN, np.full(7, .4)))

    VIEW = V(.287, .819, -.497)                                      # 从树冠看向游戏镜头（俯 55°、偏航 330°，全程不转）

    def leaves(self, centre, radii, count, size, tones, r, up_bias=.35, sway=.5, shell=.72):
        self.core(np.asarray(centre), np.asarray(radii) * .60, int(tones[2]))
        d = r.normal(size=(count * 5, 3))
        d /= np.linalg.norm(d, axis=1)[:, None]
        d = d[r.random(len(d)) < np.clip((d @ self.VIEW + .42) / .95, .10, 1)][:count]                  # 看得见的那一面铺满，背面稀一些
        count = len(d)
        inner = np.arange(count) < count * .36                      # 里层大片暗叶把芯盖严，外层小片亮叶做轮廓
        d[inner] = d[inner][np.argsort(d[inner] @ self.VIEW)]
        rad = np.where(inner, r.uniform(.60, .76, count), r.uniform(max(shell, .74), 1.04, count))[:, None]
        big = np.where(inner, 1.95, .94)
        p = centre + d * rad * radii
        nrm = d / np.asarray(radii)
        nrm /= np.linalg.norm(nrm, axis=1)[:, None]
        nrm = nrm + V(0, up_bias, 0)
        nrm /= np.linalg.norm(nrm, axis=1)[:, None]
        t = np.cross(nrm + r.normal(0, .55, (count, 3)) * np.where(inner, .45, 1.)[:, None], r.normal(size=(count, 3)))
        t /= np.linalg.norm(t, axis=1)[:, None]
        b = np.cross(nrm, t)
        b /= np.linalg.norm(b, axis=1)[:, None]
        L = (size * big * r.uniform(.7, 1.3, count))[:, None]
        w = L * np.where(inner, r.uniform(.62, .80, count), r.uniform(.42, .6, count))[:, None]
        droop = V(0, -1, 0) * L * .16
        Q = np.stack([p - t * L * .5, p + b * w * .5 + nrm * L * .10, p + t * L * .5 + droop, p - b * w * .5 + nrm * L * .10], 1)
        tone = np.array(tones)[r.integers(0, len(tones), count)]
        light = .66 + .36 * np.clip((d[:, 1] * rad[:, 0] + .3), 0, 1.2) + r.normal(0, .10, count)
        light = np.where(inner, light * .72, light * 1.03)
        swing = np.clip(sway * (p[:, 1] - centre[1] + radii[1]) / max(radii[1] * 2, .1), 0, 1)
        self.leafy.append((Q, np.repeat(nrm[:, None], 4, 1), tone, light, CROWN, swing))
        k = np.flatnonzero(~inner)[::5]                             # 影子的毛边：外层每五片取一片，放大两倍
        self.shade.append((p[k][:, None] + (Q[k] - p[k][:, None]) * 2.1, np.repeat(nrm[k][:, None], 4, 1), tone[k], light[k], CROWN, swing[k]))

    def tuft(self, x, z, y, r, h, tones, n=8, spread=.16):
        a = r.uniform(0, 6.283, n)
        d = r.uniform(.0, spread, n)
        lean = r.uniform(.15, .55, n)
        hh = h * r.uniform(.6, 1.15, n)
        w = r.uniform(.016, .030, n)
        base = np.stack([x + np.cos(a) * d, np.full(n, y - .02), z + np.sin(a) * d], 1)
        out = np.stack([np.cos(a), np.zeros(n), np.sin(a)], 1)
        side = np.stack([-np.sin(a), np.zeros(n), np.cos(a)], 1)
        mid = base + out * (lean * hh * .35)[:, None] + V(0, 1, 0) * (hh * .62)[:, None]
        tip = base + out * (lean * hh)[:, None] + V(0, 1, 0) * hh[:, None]
        Q = np.stack([base - side * w[:, None], base + side * w[:, None], mid + side * (w * .75)[:, None], mid - side * (w * .75)[:, None]], 1)
        Q2 = np.stack([mid - side * (w * .75)[:, None], mid + side * (w * .75)[:, None], tip, tip], 1)
        nrm = out * .35 + V(0, 1, 0)
        nrm /= np.linalg.norm(nrm, axis=1)[:, None]
        tone = np.array(tones)[r.integers(0, len(tones), n)]
        for q, l, s in ((Q, .74, .25), (Q2, 1.04, .9)):
            self.leafy.append((q, np.repeat(nrm[:, None], 4, 1), tone, np.full(n, l) + r.normal(0, .06, n), mt.GRASS, np.full(n, s)))

    GREENS = (0x697a42, 0x788a4a, 0x5a6c3d, 0x879152, 0x727f43)
    DRY = (0x978c54, 0x868048, 0xa69861, 0x787945, 0x8f834d)
    PINE = (0x5b7855, 0x67855c, 0x507050, 0x748e62)

    def bush(self, x, y, z, s, r):
        self.leaves(V(x, y + s * .36, z), V(s * .62, s * .50, s * .62), int(70 + s * 70), .17 + s * .03, self.GREENS if r.random() < .7 else self.DRY, r)
        for _ in range(int(r.integers(1, 3))):
            a, d = r.uniform(0, 6.28), s * r.uniform(.35, .6)
            q = s * r.uniform(.4, .62)
            self.leaves(V(x + np.cos(a) * d, y + q * .34, z + np.sin(a) * d), V(q * .62, q * .5, q * .62), int(40 + q * 50), .16, self.GREENS, r)

    def pine(self, x, y, z, h, r):
        node = 'VIS_scatter/Trees'
        lean = r.normal(0, .02, 2)
        top = V(x + lean[0] * h, y + h, z + lean[1] * h)
        self.add(node, cyl((x, y - .3, z), top - V(0, h * .12, 0), .075 + h * .018, .03, 7, False), shade(0x5f4c3b, r, .06), mt.TIMBER)
        tiers = int(5 + h * .9)
        for i in range(tiers):
            f = i / (tiers - 1)
            cy = y + h * (.20 + .76 * f)
            rad = (1 - f) ** .82 * h * .30 + .10
            n = int(9 + rad * 11)
            a = np.arange(n) * 6.283 / n + r.uniform(0, 6.28) + r.normal(0, .12, n)
            o = np.stack([np.cos(a), np.zeros(n), np.sin(a)], 1)
            s = np.stack([-np.sin(a), np.zeros(n), np.cos(a)], 1)
            c = V(x + lean[0] * (cy - y), cy, z + lean[1] * (cy - y))
            L = rad * r.uniform(.72, 1.12, n)[:, None]
            w = (rad * 6.283 / n * .72 + .05) * np.ones((n, 1))
            inner = c + o * L * .10 + V(0, h * .055, 0)
            midp = c + o * L * .62 - V(0, 1, 0) * (L * .10)
            tip = c + o * L - V(0, 1, 0) * (L * .38 + .03)
            nrm = o * .75 + V(0, .85, 0)
            nrm /= np.linalg.norm(nrm, axis=1)[:, None]
            tone = np.array(self.PINE)[r.integers(0, 4, n)]
            for Q, l in ((np.stack([inner - s * w * .16, inner + s * w * .16, midp + s * w * .5, midp - s * w * .5], 1), .72 + .25 * f), (np.stack([midp - s * w * .5, midp + s * w * .5, tip + s * w * .08, tip - s * w * .08], 1), .98 + .22 * f)):
                self.leafy.append((Q[:, ::-1], np.repeat(nrm[:, None], 4, 1), tone, np.full(n, l) + r.normal(0, .06, n), CROWN, np.full(n, .25 + .5 * f)))
            k = np.arange(i % 2, n, 2)                              # 影子：隔一枝取一枝，加宽
            fat = np.stack([inner - s * w * .5, inner + s * w * .5, tip + s * w * .72, tip - s * w * .72], 1)[k]
            self.shade.append((fat[:, ::-1], np.repeat(nrm[k][:, None], 4, 1), tone[k], np.ones(len(k)), CROWN, np.full(len(k), .25 + .5 * f)))

    def broadleaf(self, x, y, z, h, r):
        node = 'VIS_scatter/Trees'
        fork = V(x + r.normal(0, .15), y + h * .42, z + r.normal(0, .15))
        self.add(node, cyl((x, y - .3, z), fork, .10 + h * .016, .07 + h * .009, 8, False), shade(0x6a5a4a, r, .06), mt.TIMBER)
        tones = self.GREENS if r.random() < .72 else self.DRY
        n = int(r.integers(4, 7))
        for i in range(n):
            a = i * 6.283 / n + r.normal(0, .3)
            d = h * (.03 if i == 0 else r.uniform(.13, .20))
            c = V(x + np.cos(a) * d, y + h * (.82 if i == 0 else r.uniform(.54, .72)), z + np.sin(a) * d)
            self.add(node, cyl(fork, c, .05 + h * .007, .025, 5, False), 0x6a5a4a, mt.TIMBER)
            q = h * (r.uniform(.23, .27) if i == 0 else r.uniform(.18, .24))
            self.leaves(c, V(q, q * .74, q), int(128 * r.uniform(.85, 1.2)), .21 + h * .017, tones, r, .55, sway=.7, shell=.70)

    def plants(self, bushes, pines, splat_at, height_at, blocked):
        """灌木、松树原位替换；草丛只长在权重图说是草、土、板缝的地方，绝不长在水泥、车道和轨道上。"""
        r = np.random.default_rng(61)
        for c, s in bushes:
            if 71 < c[0] < 73.6 and 47 < c[2] < 50:                       # 这一丛长在空托盘垛里：挪到围栏外面
                c = (c[0] + 1.9, c[1], c[2] + 1.9)
            if min(abs(c[0] - gd.rail_x(-c[2], 'W')), abs(c[0] - gd.rail_x(-c[2], 'E'))) < 3.4 or gd.off_relief(c[0], -c[2]) < 2.6 or gd.off_route(c[0], -c[2]) < 3.7:
                continue
            self.bush(c[0], max(c[1] - s[1] / 2 + .30, -.05), c[2], float(np.clip(max(s[0], s[2]) * .85, .55, 1.4)), r)
        for x, z, h in pines:
            self.pine(x, height_at(x, z), z, h * r.uniform(1.0, 1.25), r)
        land = np.array([(q[0], -q[-1]) for q in self.L['land']], 'f8')
        import cv2
        poly = land.astype('f4').reshape(-1, 1, 2)
        inside = lambda x, z: cv2.pointPolygonTest(poly, (float(x), float(z)), True)
        # 站外树木：离站界 3–34 m，越远越密；让开轨道、车棚、水塔
        placed = [(p[0], p[1]) for p in pines]
        tries = 0
        while tries < 5200 and len(placed) < len(pines) + 210:
            tries += 1
            x, z = r.uniform(-122, 122), r.uniform(-104, 104)
            d = -inside(x, z)
            if d < 3.2 or d > 36 or blocked(x, z, 1.6) or gd.off_route(x, -z) < 5. or min(abs(x - gd.rail_x(-z, 'W')), abs(x - gd.rail_x(-z, 'E'))) < 7.5:
                continue
            if r.random() > .25 + d / 24 or any((x - a) ** 2 + (z - b) ** 2 < (3.3 if d > 9 else 4.6) ** 2 for a, b in placed):
                continue
            placed.append((x, z))
            y = height_at(x, z)
            (self.pine if r.random() < .52 else self.broadleaf)(x, y, z, r.uniform(3.8, 7.2) if d > 7 else r.uniform(2.6, 4.4), r)
        n = 0
        for _ in range(900):
            x, z = r.uniform(-106, 106), r.uniform(-88, 88)
            d = -inside(x, z)
            if 1.2 < d < 22 and not blocked(x, z, .8) and gd.off_route(x, -z) > 4. and min(abs(x - gd.rail_x(-z, 'W')), abs(x - gd.rail_x(-z, 'E'))) > 4.2:
                self.bush(x, height_at(x, z) - .05, z, r.uniform(.6, 1.5), r)
                n += 1
        # 草丛
        t = 0
        for _ in range(26000):
            x, z = r.uniform(-100, 100), r.uniform(-82, 82)
            d = inside(x, z)
            if d < -17:
                continue
            if d > .15:
                w = splat_at(x, z)
                grass = 1 - w[:4].sum()
                if not (grass > .6 and r.random() < .50 or w[3] > .6 and r.random() < .055) or blocked(x, z, .22):
                    continue
                y = 0.
            else:
                if r.random() > .30 or blocked(x, z, .3) or gd.off_route(x, -z) < 3.3 or min(abs(x - gd.rail_x(-z, 'W')), abs(x - gd.rail_x(-z, 'E'))) < 2.7:
                    continue
                y = height_at(x, z)
            self.tuft(x, z, y, r, r.uniform(.16, .40), self.GREENS if r.random() < .6 else self.DRY, int(r.integers(6, 11)), r.uniform(.08, .20))
            t += 1
        for line in gd.OLD:                                         # 旧股道中间长出来的草
            p = gd.even(line, .30)
            for q in p:
                for _ in range(2):
                    x, z = q[0] + r.uniform(-1.55, 1.55), q[1] + r.normal(0, .12)
                    if r.random() < .42 and not gd.paved(x, z, .1) and not blocked(x, -z, .22):
                        self.tuft(x, -z, 0., r, r.uniform(.14, .38), self.GREENS if r.random() < .5 else self.DRY, int(r.integers(5, 9)), r.uniform(.06, .16))
                        t += 1
        return len(placed), n, t

    # ------------------------------------------------------------ 碎屑：全在 12 cm 以下，不挡路
    def debris(self, splat_at, blocked):
        r = np.random.default_rng(67)
        node = 'VIS_yard/Loose debris'
        land = np.array([(q[0], -q[-1]) for q in self.L['land']], 'f4').reshape(-1, 1, 2)
        import cv2
        n = 0
        while n < 210:
            x, z = r.uniform(-82, 82), r.uniform(-64, 64)
            if cv2.pointPolygonTest(land, (float(x), float(z)), True) < 1 or blocked(x, z, .5):
                continue
            w = splat_at(x, z)
            rail = min(abs(x - gd.rail_x(-z, 'W')), abs(x - gd.rail_x(-z, 'E')))
            if rail < 2.7 or w[0] > .5 and r.random() < .72:
                continue
            n += 1
            kind = r.random()
            if kind < .40:                                          # 碎石
                for _ in range(int(r.integers(4, 10))):
                    s = r.uniform(.03, .11)
                    self.add(node, rock(r, (x + r.normal(0, .28), s * .18, z + r.normal(0, .28)), (s * 1.4, s, s * 1.1), r.uniform(0, 6.28), 8), shade(int(r.choice((0x7a7464, 0x8a8271, 0x67645a))), r, .08), mt.ROCK)
            elif kind < .62:                                        # 断砖
                for _ in range(int(r.integers(2, 6))):
                    ln = r.uniform(.09, .24)
                    self.add(node, box((x + r.normal(0, .25), .032, z + r.normal(0, .25)), (.112, .064, ln), rot(r.uniform(0, 6.28), r.normal(0, .08), r.normal(0, .08))), shade(int(r.choice((0x93543f, 0xa3654c, 0x7e4a3a))), r, .08), mt.RUST if r.random() < .1 else mt.PLASTER)
            elif kind < .80:                                        # 木条头、旧道钉、垫板
                for _ in range(int(r.integers(1, 4))):
                    if r.random() < .5:
                        self.add(node, box((x + r.normal(0, .3), .022, z + r.normal(0, .3)), (.07, .036, r.uniform(.25, .8)), rot(r.uniform(0, 6.28))), shade(0x8a7459, r, .1), mt.TIMBER)
                    else:
                        self.add(node, box((x + r.normal(0, .25), .012, z + r.normal(0, .25)), (.18, .02, .30), rot(r.uniform(0, 6.28))), 0x5d3d2d, mt.RUST)
            else:                                                   # 落叶、纸片
                for _ in range(int(r.integers(4, 11))):
                    s = r.uniform(.05, .11)
                    a = r.uniform(0, 6.28)
                    p = V(x + r.normal(0, .45), .014 + r.uniform(0, .006), z + r.normal(0, .45))
                    R = rot(a, r.normal(0, .12), r.normal(0, .12))
                    q = np.array([[-s, 0, -s * .6], [-s, 0, s * .6], [s, 0, s * .6], [s, 0, -s * .6]]) @ R.T + p
                    self.add(node, q[[[0, 1, 2], [0, 2, 3]]], int(r.choice((0x8b7a45, 0x7a6a3c, 0x9a7b46, 0xb3aa90))), mt.PLAIN)

    # ------------------------------------------------------------ 凉棚透光板、天窗窗棂、机车铆钉
    def fibre(self, bays):
        """凉棚顶上的玻璃钢瓦：和两边的铁皮瓦一样长，三张搭接，晒得深浅不一。"""
        r = np.random.default_rng(83)
        for node, x0, x1, z0, z1, top in bays:
            n = 3 if z1 - z0 > 6 else 2
            for i in range(n):
                a, b = z0 + (z1 - z0) * i / n - (.12 if i else 0), z0 + (z1 - z0) * (i + 1) / n
                self.add(node + '/Fibreglass sheets', box(((x0 + x1) / 2 + r.normal(0, .008), top - .055 + .012 * i, (a + b) / 2), (x1 - x0 + .10, .022, b - a), rot(r.normal(0, .003))),
                         int(r.choice((0x7d958c, 0x8ba297, 0x728a83, 0x93a48f))), mt.SHEET)
            for z in (z0 + .3, (z0 + z1) / 2, z1 - .3):                                                    # 压条
                self.add(node + '/Fibreglass sheets', box(((x0 + x1) / 2, top - .012, z), (x1 - x0 + .16, .022, .07)), 0x6a5a49, mt.TIMBER)

    def skylights(self):
        """维修棚三道锯齿天窗：细铁窗棂、两道横档、几格换成木板和铁皮、几格积灰发暗。玻璃斜面 (z0, 4.62) → (z0+1.31, 6.07)。"""
        r = np.random.default_rng(89)
        node = 'VIS_buildings/BLD_repair/BLD_repair_Roof/Skylight bars'
        n = V(0, 1.31, -1.45) / np.hypot(1.31, 1.45)
        for z0 in (-2.28, 3.24, 8.76):
            a, b = V(0, 4.62, z0), V(0, 6.07, z0 + 1.31)
            at = lambda x, t, lift: V(x, 0, 0) + a + (b - a) * t + n * lift
            x0, x1, k = -58.80, -39.20, 48
            step = (x1 - x0) / k
            for i in range(k + 1):
                if i % 6:
                    self.add(node, beam(at(x0 + i * step, .06, .014), at(x0 + i * step, .97, .014), .030, .030), 0x46524c, mt.IRON)
            for t in (.35, .67):
                self.add(node, beam(at(x0, t, .012), at(x1, t, .012), .036, .024), 0x46524c, mt.IRON)
            rows = (.06, .35, .67, .97)
            for i in range(k):
                for j in range(3):
                    u = r.random()
                    if u > .30:
                        continue
                    p, q = at(x0 + (i + .5) * step, rows[j] + .02, .004), at(x0 + (i + .5) * step, rows[j + 1] - .02, .004)
                    if u < .035:                                                                    # 碎了没换，钉块木板
                        self.add(node, beam(p, q, step - .03, .016), shade(0x7d6a51, r, .10), mt.TIMBER)
                    elif u < .065:
                        self.add(node, beam(p, q, step - .03, .012), shade(0x6d7a72, r, .08), mt.ZINC)
                    else:                                                                           # 后配的玻璃，颜色不一样
                        self.add(node, beam(p, q, step - .03, .006), int(r.choice((0x4a6d71, 0x64888a, 0x3f5f63, 0x5c7b74))), mt.WINDOW)

    def rivets(self):
        """017 号旧机车：锅炉箍带两侧、上下大梁边上的铆钉，梁端的加强板。"""
        node = 'VIS_buildings/BLD_loco017/BLD_loco017_Roof/Rivets'
        r = np.random.default_rng(97)
        c, R = V(0, 7.68, -8.0), 1.612
        for x in (-3.60, -3.29, -1.77, -1.46, .14, .45, 1.96, 2.27):                                        # 箍带两边各一圈，只做看得见的上半圈
            for a in np.linspace(-1.35, 1.35, 19):
                d = V(0, np.cos(a), np.sin(a))
                self.add(node, stud(V(x, 0, 0) + c + d * (R - .004), d, .032, .026), 0x7d3829, mt.PAINT)
        for x0, x1 in ((-3.29, -1.77), (-1.46, .14), (.45, 1.96)):                                         # 顶上一道搭接缝
            for s in (-1, 1):
                d = V(0, np.cos(s * .62), np.sin(s * .62))
                m = int((x1 - x0) / .17)
                for i in range(1, m):
                    p = V(x0 + (x1 - x0) * i / m, 0, 0) + c
                    self.add(node, stud(p + d * (R - .004), d, .028, .024), 0x7d3829, mt.PAINT)
        for (x0, x1, y, z, w) in ((-5.2, 5.38, 11.93, -10.28, .36), (-5.2, 5.38, 11.93, -5.72, .36), (-4.27, 7.6, 8.17, -10.5, .48), (-4.27, 7.6, 8.17, -5.5, .48)):
            m = int((x1 - x0) / .36)
            for i in range(m + 1):
                for s in (-1, 1):
                    q = V(x0 + .10 + (x1 - x0 - .20) * i / m, y, z + s * (w / 2 - .065))
                    self.add(node, stud(q, V(0, 1, 0), .031, .022), 0x6a3026, mt.PAINT)
            for u in (x0 + .55, (x0 + x1) / 2, x1 - .55):                                                    # 接头盖板
                self.add(node, box((u, y + .010, z), (.62, .020, w - .02)), shade(0x7a3a2c, r, .05), mt.PAINT)
                for e in (-.24, -.12, .12, .24):
                    for s in (-1, 0, 1):
                        q = V(u + e, y + .020, z + s * (w / 2 - .085))
                        self.add(node, stud(q, V(0, 1, 0), .033, .024), 0x5c4a40, mt.IRON)

    # ------------------------------------------------------------ 屋面小件：挂在各自的 Roof 组下，进屋跟着隐藏
    def roofs(self, top_at):
        r = np.random.default_rng(71)

        def vent(node, x, z, s=1.):
            y = top_at(x, z)
            self.add(node, box((x, y + .06, z), (.62 * s, .16, .62 * s)), 0x6f7a72, mt.ZINC)
            self.add(node, cyl((x, y + .12, z), (x, y + .46 * s, z), .17 * s, .17 * s, 12), 0x78837b, mt.ZINC)
            for i in range(10):
                a = i * .6283
                self.add(node, box((x + np.cos(a) * .23 * s, y + .62 * s, z + np.sin(a) * .23 * s), (.012, .30 * s, .11 * s), rot(-a + .5)), 0x8a958c, mt.ZINC)
            self.add(node, cyl((x, y + .77 * s, z), (x, y + .83 * s, z), .27 * s, .10 * s, 12), 0x78837b, mt.ZINC)

        def patch(node, x, z, w, d, yaw, tint):
            y = max(top_at(x + a * w * .4, z + b * d * .4) for a in (-1, 0, 1) for b in (-1, 0, 1))
            self.add(node, box((x, y + .018, z), (w, .02, d), rot(yaw)), tint, mt.SHEET)
            for a in (-1, 1):
                for b in (-1, 0, 1):
                    self.add(node, cyl(V(x, y + .026, z) + rot(yaw) @ V(a * (w / 2 - .06), 0, b * (d / 2 - .08)), V(x, y + .042, z) + rot(yaw) @ V(a * (w / 2 - .06), 0, b * (d / 2 - .08)), .02, .012, 5), 0x5a4a3e, mt.RUST)
        n = 'VIS_buildings/BLD_bond/BLD_bond_Roof/Roof fittings'
        for x, z in ((45.2, 21.8), (50.8, 21.8), (45.2, 13.2)):
            vent(n, x, z, 1.15)
        for x, z, w, d in ((56.6, 13.0, 1.7, 1.1), (48.6, 16.2, 1.1, 1.8), (43.4, 18.6, .9, 1.2)):
            patch(n, x, z, w, d, r.normal(0, .02), int(r.choice((0x6e5a49, 0x77827a, 0x5c6b66))))
        y = max(top_at(53.0 + a, z) for a in (-.2, 0, .2) for z in np.arange(17.1, 23.5, .3))
        self.add(n, box((53.0, y + .07, 20.2), (.32, .05, 6.4)), 0x7d6c58, mt.TIMBER)                       # 屋面走道板
        for k in range(6):
            self.add(n, box((53.0, y + .03, 17.4 + k * 1.1), (.52, .05, .08)), 0x6a5a49, mt.TIMBER)
        y = top_at(58.6, 22.6)
        self.add(n, cyl((58.6, y, 22.6), (58.6, y + 1.5, 22.6), .13, .13, 10), 0x5d4a3e, mt.RUST)              # 炉烟囱
        self.add(n, cyl((58.6, y + 1.5, 22.6), (58.6, y + 1.72, 22.6), .24, .05, 10), 0x4d3f36, mt.RUST)
        return n

    def supports(self, height_at):
        """悬着的东西补上托它、吊它的件：场外水塔四条腿的水泥墩、东北堆场木板垛的横垫木、退件招牌背后的挂板、雨棚檐口和型钢垛上招牌的吊铁、押运库两块标签背后的板。"""
        r = np.random.default_rng(97)
        for x, z, y in ((86.86, 45.86, .27), (91.14, 45.86, .15), (86.86, 50.14, .16), (91.14, 50.14, .04)):
            low = min(height_at(x + a, z + b) for a in (-.5, 0, .5) for b in (-.5, 0, .5))
            self.add('VIS_yard/Water tower footings', box((x, (y + .06 + low - .3) / 2, z), (.78, y + .06 - low + .3, .78), None, (.86, .86)), shade(0x8d887b, r, .05), mt.CONCRETE)
        node = 'VIS_yard/Timber stack bearers'
        for k in range(5):
            y0, y1 = (-.02 if not k else .25 * k - .012), .25 * k + .152
            for z in (46.86, 47.93, 49.02):
                self.add(node, box((70.10 + r.normal(0, .02), (y0 + y1) / 2, z + r.normal(0, .015)), (3.62, y1 - y0, .115), rot(r.normal(0, .006))), shade(0x7d6347, r, .09), mt.TIMBER)
        node = 'VIS_yard/Returned goods sign'
        for y in (1.80, 2.35):
            self.add(node, box((71.0, y, 39.215), (4.18, .11, .05)), shade(0x6d5b49, r, .05), mt.TIMBER)
        for x in (70.10, 72.38):
            self.add(node, box((x, 2.07, 39.268), (.09, .78, .06)), 0x55524c, mt.IRON)
            for y in (1.80, 2.35):
                self.add(node, cyl((x, y, 39.17), (x, y, 39.196), .022, .022, 6), 0x5d4a3e, mt.RUST)
        for node, x0, x1, y0, y1, z, hook, back in (
                ('VIS_buildings/BLD_washBay/BLD_washBay_Roof/Sign hangers', -60.90, -56.10, 2.48, 3.12, -27.02, 3.250, .20),
                ('VIS_buildings/BLD_bondBay/BLD_bondBay_Roof/Sign hangers', 67.60, 72.40, 2.63, 3.27, 4.63, 3.390, .20),
                ('VIS_buildings/BLD_coalBay/BLD_coalBay_Roof/Sign hangers', -67.40, -62.60, 2.73, 3.37, 6.23, 3.490, .20),
                ('VIS_buildings/BLD_crewLeanTo/BLD_crewLeanTo_Roof/Sign hangers', -23.90, -19.10, 2.23, 2.87, -55.52, 3.000, .20),
                ('VIS_yard/Steel stack sign', 58.40, 61.60, .77, 1.40, -25.72, 1.478, .46)):
            c, w = (x0 + x1) / 2, x1 - x0
            self.add(node, box((c, (y0 + y1) / 2, z + .021), (w + .06, y1 - y0 + .06, .026)), 0x4d534c, mt.PAINT)              # 牌子背后的铁板
            for x in (c - w * .38, c, c + w * .38):
                self.add(node, box((x, (y1 - .10 + hook) / 2, z + .043), (.055, hook - y1 + .10, .014)), 0x3f4844, mt.IRON)     # 吊铁：下头铆在板上，上头折过去搭住
                self.add(node, box((x, hook - .007, z + .036 + back / 2), (.055, .014, back)), 0x3f4844, mt.IRON)
        node = 'VIS_buildings/BLD_bond/BLD_bond_Contents/Label boards'
        self.add(node, box((47.50, .665, 14.137), (1.70, .47, .035)), 0x8a6547, mt.TIMBER)                                        # 电缆车的前挡板，标签贴在上面
        self.add(node, box((52.16, .775, 14.172), (1.12, .43, .030)), 0x55614f, mt.PAINT)


def up(T):
    """面朝上。"""
    g = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    T = T.copy()
    bad = g[:, 1] < 0
    T[bad] = T[bad][:, [0, 2, 1]]
    return T
