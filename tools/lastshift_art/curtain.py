# -*- coding: utf-8 -*-
"""切图过场里的编组站小景：站台边、几股道、一只扳道器、一根站台灯。画的远景是画师的，这里只做镜头前那一块地面。

坐标：先在「站台坐标」里摆（x 顺着股道，朝镜头左手远处；z 朝镜头），最后整体转 TURN 到小景坐标。小景的约定见 BossRushCurtainStage.cs：
鸭子站在原点，镜头在 CAMERA，竖向视角 30°，往 -z 看；脚下地面是 0。零件、材质、磨损和站场是同一套，光照走 LastShiftStand。
画里的地平线比平地的消失线低 6% 屏高，所以轨道区往远处顺下去 SLOPE，股道才会正好收进画里那条地平线。
"""
from __future__ import annotations

import json
from collections import defaultdict
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from . import assemble as am
from . import entry
from . import materials as mt
from . import occlusion as oc
from . import signs
from .entry import BRASS, CREAM, DEEP, INK, IRON, JADE, RED, STEEL, loft, soft, turned
from .export import SOLID, Writer, texture
from .kit import V, beam, box, cyl, rock, rot, shade, stud, sweep

TURN = np.deg2rad(28)
CAMERA, LOOK, FOV = V(.97, .8, 5.66), V(.97, 1.2, -4.34), 30.
EDGE, BED, SLOPE = -1.0, -.165, .032                                         # 站台边、道砟面、远处的下坡
TRACKS = (-3.05, -7.45, -12.0, -19.5)                                        # 各股道中线；再远就是画里那片空地
GAUGE = .89                                                                  # 半轨距，和站场一样
RAIL = [(-.066, 0), (-.066, .011), (-.013, .032), (-.011, .102), (-.035, .114), (-.036, .139), (-.029, .150), (.029, .150), (.036, .139), (.035, .114), (.011, .102), (.013, .032), (.066, .011), (.066, 0)]
RAIL_FAR = RAIL[:3] + [(-.011, .102), (-.036, .114), (0, .150), (.036, .114), (.011, .102)] + RAIL[-3:]   # 远处的轨头削成一道屋脊：朝镜头只有一面，屏幕上三五个像素高
FLOOR = (-4.5, -1.08, 15.36, 3.84)                                           # 站台面贴图铺的范围：x0 z0 宽 深
FLOOR_PX = (3072, 768)
WOOD = (0x5f5044, 0x6d5d4d, 0x57493d, 0x74685a, 0x665546, 0x4f443a)


def drop(z):
    """离站台越远越低。"""
    d = np.maximum(-np.asarray(z, 'f8') - 4., 0)
    return d * d / (d + 6.) * SLOPE


def bed(z):
    """道砟面高度：枕木之间填到只露出枕木面，股道之间低一截。"""
    z = np.asarray(z, 'f8')
    q = np.min([np.abs(z - t) for t in TRACKS], 0)
    return BED - drop(z) + .046 - .121 * np.clip((q - 1.32) / .80, 0, 1)


def spot(sx, z):
    """站台坐标里高 z 那条线上，落在 16:9 画面横向 sx（0 左 1 右）的那一点。32:9 的两边是 -0.5 和 1.5。"""
    R, k = rot(TURN), (sx - .5) * .9526
    x = (CAMERA[0] - R[0, 2] * z - k * (CAMERA[2] - R[2, 2] * z)) / (R[0, 0] - k * R[2, 0])
    return float(x)


STAND = (spot(.545, -5.35), -5.35)                                           # 扳道器，站台坐标
LAMP_POST = rot(TURN) @ V(spot(.925, -.32), 0, -.32)                         # 站台灯，小景坐标


class Set(entry.Stand):
    def __init__(self):
        super().__init__()
        self.r = np.random.default_rng(417)
        self.smooth = []                                                     # 逐顶点上色的地面：(件名, P, 颜色 (n,3,3) 线性, 类别)

    # ------------------------------------------------------------ 站台
    def platform(self):
        add, r = self.add, self.r
        add('Floor', box((9., -.25, 2.5), (31., .42, 6.96)), 0x4a4336, mt.PLAIN)                          # 板缝底下的暗处
        x = -6.
        while x < 24.:                                                      # 沿边一排压边石：一块块长短不一，前沿磨圆，外口漆一道深蓝
            n = r.uniform(1.25, 1.65)
            c = V(x + n / 2, 0, EDGE + .20)
            T = soft((-n / 2 + .004, -.45, -.205), (n / 2 - .004, r.normal(.002, .003), .196), .016, .014, .012)
            Q = rot(r.normal(0, .003), r.normal(0, .004), r.normal(0, .002)).T
            add('Floor', T @ Q + c, shade(0xb9ad93, r, .045), mt.CONCRETE)
            add('Floor', soft((-n / 2 + .010, -.10, -.212), (n / 2 - .010, .0065, -.098), .008) @ Q + c, shade(0x35505a, r, .05), mt.PAINT)
            x += n
        z = EDGE + .405
        for depth in (1.32, 1.46, 1.40, 1.44, 1.5):                          # 往里是大块水泥板，错缝
            x = -6. - r.uniform(0, 1.2)
            while x < 24.:
                n = r.uniform(1.75, 2.15)
                T = soft((-n / 2 + .005, -.2, -depth / 2 + .005), (n / 2 - .005, r.normal(0, .0025), depth / 2 - .005), .010, .007, .007)
                T = T @ rot(0, r.normal(0, .0016), r.normal(0, .0016)).T + V(x + n / 2, 0, z + depth / 2)
                add('Floor', T, shade(0xada089, r, .035), mt.CONCRETE, 'floor', np.stack([(T[..., 0] - FLOOR[0]) / FLOOR[2], 1 - np.minimum((T[..., 2] - FLOOR[1]) / FLOOR[3], .99)], -1))
                x += n
            z += depth

    # ------------------------------------------------------------ 股道
    def rail(self, x, z, code=0x8a5d43, top=0xecd9c4, shine=mt.PLAIN, lift=0., far=False):
        """工字断面。轨面让车轮磨得发亮，贴着地平线看过去映的是天边那片光，直接上成亮色。
        far：第二股往外，平轨面在屏幕上不到一个像素，断成一截截白点、镜头一推就闪；换成屋脊形的轨头，整面一个亮度，才是一条稳的细线。"""
        x, z = np.asarray(x, 'f8'), np.broadcast_to(np.asarray(z, 'f8'), np.shape(x))
        p = np.stack([x, BED - drop(z) + .065 + lift, z], 1)
        T = sweep(p, np.array(RAIL_FAR if far else RAIL)[::-1])
        g = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        c = T.mean(1)
        if np.sum(g * (c - np.stack([c[:, 0], np.interp(c[:, 0], p[:, 0], p[:, 1]) + .075, np.interp(c[:, 0], p[:, 0], p[:, 2])], 1))) < 0:
            T, g = T[:, [0, 2, 1]], -g
        high = (g[:, 1] / np.maximum(np.linalg.norm(g, axis=1), 1e-12) > .55) & (c[:, 1] - np.interp(c[:, 0], p[:, 0], p[:, 1]) > (.118 if far else .137))
        self.add('Track', T[high], top, shine)
        self.add('Track', T[~high], code, mt.RUST)

    def sleepers(self, x0, x1, z, dress, step=.66, half=1.30, lean=lambda x: 0., middle=None):
        r, add = self.r, self.add
        x = x0
        while x < x1:
            zc = float(z if middle is None else middle(x))
            yaw = lean(x) + r.normal(0, .012)
            R = rot(yaw)
            y = BED - float(drop(zc)) - .003 + r.normal(0, .004)
            n = half * 2 + r.normal(0, .04)
            add('Track', box(V(x, y, zc), (.235 + r.normal(0, .012), .134, n), R @ rot(0, r.normal(0, .006), r.normal(0, .006))), shade(int(r.choice(WOOD)), r, .07), mt.TIMBER)
            if dress:
                for s in (-1, 1):
                    c = V(x, y + .069, zc) + R @ V(0, 0, s * GAUGE)
                    add('Track', box(c, (.19, .022, .33), R), 0x553a2c, mt.RUST)
                    for d in (-1, 1):
                        add('Track', box(c + R @ V(d * .045, .024, d * .098), (.042, .034, .050), R @ rot(.3 * d)), 0x40332a, mt.RUST)
            x += step * r.normal(1, .025)

    def tracks(self):
        r = self.r
        for k, z in enumerate(TRACKS):
            a, b = spot(1.55, z) - 1, min(spot(-.55, z) + 1, 66.)
            rusty = k == 3
            self.sleepers(a, b, z, k < 3)
            for s in (-1, 1):
                q = np.linspace(a, b, 9)
                self.rail(q, z + s * GAUGE, far=k > 0, **(dict(code=0x7d4d36, top=0x8a5a3e, shine=mt.RUST) if rusty else dict(top=(0xecd9c4, 0xc0a28c, 0xa68974)[k])))
            if k < 2:                                                       # 鱼尾板：四颗螺栓，轨缝一道黑
                for s in (-1, 1):
                    for x in np.arange(-7.4 + 1.9 * k + s * .8, 9.5, 6.2):
                        y = BED - float(drop(z)) + .065
                        for t in (-1, 1):
                            self.add('Track', box((x, y + .070, z + s * GAUGE + t * .024), (.52, .066, .020)), 0x6d4c39, mt.RUST)
                            for d in (-.19, -.07, .07, .19):
                                self.add('Track', stud((x + d, y + .070, z + s * GAUGE + t * .034), (0, 0, t), .017, .016, 6), 0x6b5a4b, mt.IRON)
                        self.add('Track', box((x, y + .1405, z + s * GAUGE), (.008, .022, .076)), 0x1d1a17, mt.PLAIN)
        # 第二股往第三股分出去的道岔：往左手远处慢慢张开
        z0, z1, x0, run = TRACKS[1], TRACKS[2], STAND[0] - 1.1, 27.
        f = lambda x: z0 + (z1 - z0) * np.clip((np.asarray(x, 'f8') - x0) / run, 0, 1) ** 1.6
        q = np.linspace(x0, x0 + run, 40)
        for s in (-1, 1):
            z = f(q) + s * GAUGE
            far = np.abs(z - (z0 - GAUGE)) if s > 0 else np.full(len(q), 9.)
            ok = far > .10                                                  # 叉心处让开一道缝
            for run_ in np.split(np.arange(len(q)), np.flatnonzero(np.diff(ok.astype(int)) != 0) + 1):
                if ok[run_[0]] and len(run_) > 2:
                    self.rail(q[run_], z[run_], top=0xae907b, lift=.002, far=True)
        self.sleepers(x0 + 4.5, x0 + 15., None, False, .66, 1.75, middle=lambda x: (z0 + f(x)) / 2)
        for x in (x0 + .35, x0 + 1.6):                                      # 尖轨连杆
            self.add('Track', beam((x, BED + .085 - float(drop(z0)), z0 - 1.15), (x, BED + .085 - float(drop(z0)), z0 + 2.2), .05, .03), 0x4d4a45, mt.IRON)

    # ------------------------------------------------------------ 道砟
    def ballast(self):
        """地面网格按镜头张开：近处密、远处疏。远端的颜色收到画里那片地的颜色。"""
        r = self.r
        d = np.geomspace(6., 52., 58)
        s = np.linspace(-1.02, 1.02, 93)
        D, S = np.meshgrid(d, s, indexing='ij')
        w = np.stack([CAMERA[0] + S * D, np.zeros_like(D), CAMERA[2] - D], -1) @ rot(TURN)                # 小景坐标 → 站台坐标
        w[..., 2] = np.minimum(w[..., 2], EDGE + .3)                         # 站台底下的那一片收到台边
        noise = lambda size, amp: cv2.resize(r.normal(0, amp, size).astype('f4'), D.shape[::-1], interpolation=cv2.INTER_CUBIC)
        w[..., 1] = bed(w[..., 2]) + noise((30, 48), .010) - .004
        w[-1] += noise((58, 93), .5)[-1][:, None] * V(1, 0, 1)
        between = np.clip((np.min([np.abs(w[..., 2] - t) for t in TRACKS], 0) - 1.4) / .8, 0, 1)
        far = np.clip((D - 13.) / 22., 0, 1)[..., None]
        big = noise((9, 14), .075)[..., None]
        near = np.where(between[..., None] > 0, am.s2l(np.array(entry_rgb(0x847366)))[None, None] * (1 - between[..., None]) + am.s2l(np.array(entry_rgb(0x786553)))[None, None] * between[..., None], am.s2l(np.array(entry_rgb(0x847366))))
        colour = near * (1 - far) + np.array(FAR) * far
        colour = np.clip(colour * (1 + big + noise((40, 66), .05)[..., None]), .01, 1)
        P, C = [], []
        for A, out in ((w, P), (colour, C)):
            a, b, c, e = A[:-1, :-1], A[:-1, 1:], A[1:, 1:], A[1:, :-1]
            out += [np.stack([a, b, c], 2).reshape(-1, 3, 3), np.stack([a, c, e], 2).reshape(-1, 3, 3)]
        P, C = np.concatenate(P), np.concatenate(C)
        flip = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])[:, 1] < 0
        P[flip], C[flip] = P[flip][:, [0, 2, 1]], C[flip][:, [0, 2, 1]]
        self.smooth.append(('Bed', P, C, mt.RUBBLE))
        # 一颗颗的道砟：按屏幕密度撒，近处看得见个头，远处交给纹理
        tones = (0x8f7f70, 0x7d6e61, 0xa08d7b, 0x6d6055, 0x93806c, 0x877a70)
        for _ in range(5200):
            dist = float(np.exp(r.uniform(np.log(7.6), np.log(24.))))
            c = V(CAMERA[0] + r.uniform(-1, 1) * dist * .97, 0, CAMERA[2] - dist) @ rot(TURN)
            if c[2] > EDGE - .08:
                continue
            k = int(np.argmin([abs(c[2] - t) for t in TRACKS]))
            off = abs(c[2] - TRACKS[k])
            if off > 1.75 and r.random() < .62 or abs(off - GAUGE) < .10:
                continue
            size = r.uniform(.035, .078) * (1 + .018 * dist)
            y = float(bed(c[2])) + size * .16 + (.012 if off < 1.4 else 0)
            T = rock(r, V(c[0], y, c[2]), (size * 1.35, size, size * 1.1), r.uniform(0, 6.28), 8, .8)
            self.add('Stones', seen(T), shade(int(r.choice(tones)), r, .08), mt.ROCK)

    # ------------------------------------------------------------ 草
    def weeds(self):
        r = self.r
        tones = (0xa79a58, 0x8f8b4c, 0xb8a866, 0x7f8648, 0x9c8f54)
        spots = [(spot(r.uniform(-.3, 1.3), EDGE), r.normal(EDGE - .10, .03), r.uniform(.12, .26)) for _ in range(46)]       # 站台根下
        for z in (-5.25, -9.7, -14.4, -17., -22.5, -27., -33.):
            for _ in range(22):                                             # 一簇一簇地长，簇与簇之间空着
                x, zz = spot(r.uniform(-.4, 1.4), z), z + r.normal(0, .40)
                for _ in range(int(r.integers(1, 5))):
                    spots.append((x + r.normal(0, .16), zz + r.normal(0, .10), r.uniform(.16, .40) * (1 if z > -16 else 1.5)))
        for x, z, h in spots:
            n = int(r.integers(7, 13))
            y = float(bed(z)) - .02
            a, q, lean = r.uniform(0, 6.283, n), r.uniform(0, .13, n), r.uniform(.12, .55, n)
            hh, w = h * r.uniform(.55, 1.15, n), r.uniform(.006, .012, n) * (1 + .05 * (6 - z))
            for i in range(n):
                o, side = V(np.cos(a[i]), 0, np.sin(a[i])), V(np.cos(a[i] * 3 + 1), 0, .3 * np.sin(a[i] * 3 + 1))
                p0 = V(x, y, z) + o * q[i]
                p1, p2 = p0 + o * lean[i] * hh[i] * .35 + V(0, hh[i] * .62, 0), p0 + o * lean[i] * hh[i] + V(0, hh[i], 0)
                s = side * w[i]
                self.add('Grass', np.array([[p0 - s, p0 + s, p1 + s * .8], [p0 - s, p1 + s * .8, p1 - s * .8], [p1 - s * .8, p1 + s * .8, p2]]), shade(int(r.choice(tones)), r, .07), mt.GRASS)

    # ------------------------------------------------------------ 扳道器、矮信号、拉杆
    def lineside(self):
        add, r = self.add, self.r
        x, z = STAND
        y = float(bed(z)) + .03
        for d in (-.32, .32):
            add('Lineside', box((x + d, y + .04, z - .35), (.24, .15, 1.7)), 0x5d4d41, mt.TIMBER)
        add('Lineside', soft((x - .30, y + .10, z - .22), (x + .30, y + .16, z + .22), .02), 0x39454a, mt.IRON)
        add('Lineside', turned((x, y + .15, z), [(0, .17), (.05, .15), (.12, .085), (.60, .062), (.66, .085), (.72, .085)], n=14), 0x4c5b58, mt.IRON)
        a, b = V(x - .05, y + .42, z + .10), V(x + .62, y + .30, z + .10)                                  # 扳把和重锤
        add('Lineside', beam(a, b, .045, .030), STEEL, mt.STEEL)
        add('Lineside', cyl(b - V(.10, 0, .06), b - V(.10, 0, -.06), .145, .145, 18), RED, mt.PAINT)
        add('Lineside', cyl(b - V(.10, 0, -.06), b - V(.10, 0, -.068), .088, .088, 16), CREAM, mt.PAINT)
        add('Lineside', cyl((x, y + .84, z), (x, y + 1.16, z), .020, .020, 8), IRON, mt.IRON)
        R = rot(-TURN - .10)                                                 # 标志牌正对镜头
        add('Lineside', cyl(V(x, y + 1.32, z) - R @ V(0, 0, .010), V(x, y + 1.32, z) + R @ V(0, 0, .010), .185, .185, 22), CREAM, mt.PAINT)
        add('Lineside', box(V(x, y + 1.32, z) + R @ V(0, 0, .013), (.37, .105, .008), R), RED, mt.PAINT)
        c = V(x, y + 1.60, z)                                                # 顶上的表示灯
        add('Lineside', soft(c - V(.075, .085, .075), c + V(.075, .075, .075), .012), INK, mt.IRON)
        add('Lineside', turned(c + V(0, .075, 0), [(0, .085), (.03, .06), (.07, .025), (.085, .010)], n=12), INK, mt.IRON)
        add('Lineside', turned(c + R @ V(0, 0, .072), [(0, .050), (.03, .052)], R @ V(0, 0, 1), 14), BRASS, mt.STEEL)
        add('Glow', turned(c + R @ V(0, 0, .098), [(0, .040), (.010, .034), (.018, .012)], R @ V(0, 0, 1), 14), 0x2a1605, mt.PLAIN, 'amber')
        for k, dz in enumerate((0., .085)):                                  # 两根拉杆沿着股道一路过去，隔一段一只滚轮座
            zz = -5.02 + dz
            yy = float(bed(zz)) + .115
            add('Lineside', cyl((-9., yy, zz), (x - .2, yy, zz), .017, .017, 7, False), 0x8f7f70, mt.STEEL)
        for q in np.arange(-8.3, x - .4, 1.9):
            add('Lineside', soft((q - .05, yy - .13, -5.09), (q + .05, yy - .02, -4.87), .008), 0x4b423b, mt.RUST)
        # 第二、第三股之间一垛备用枕木，横一层竖一层
        z = -9.75
        c, R = V(spot(.80, z), float(bed(z)), z), rot(.10)
        for k in range(4):
            for q in range(5 if k % 2 == 0 else 4):
                n, t = (.62 * (q - 2) * .72, 2.35) if k % 2 == 0 else ((q - 1.5) * .56, 2.1)
                size = (t, .150, .215) if k % 2 == 0 else (.215, .150, t)
                at_ = V(r.normal(0, .03), .085 + k * .153, n) if k % 2 == 0 else V(n * 1.15, .085 + k * .153, r.normal(0, .03))
                add('Lineside', box(c + R @ at_, size, R @ rot(r.normal(0, .02))), shade(int(r.choice(WOOD)), r, .08), mt.TIMBER)
        # 地上的矮信号：两只眼，黄灯亮着
        z = -5.1
        x, y = spot(.305, z), float(bed(z))
        add('Lineside', soft((x - .22, y - .05, z - .18), (x + .22, y + .10, z + .18), .02), 0xa99f8a, mt.CONCRETE)
        R = rot(-TURN - .35)
        o = V(x, y + .10, z)
        at = lambda *q: o + R @ V(*q)
        add('Lineside', soft((-.15, 0, -.11), (.15, .50, .10), .02) @ R.T + o, INK, mt.IRON)
        for h, lit in ((.36, 0), (.14, 1)):
            add('Lineside', turned(at(0, h, .10), [(0, .095), (.012, .098)], R @ V(0, 0, 1), 18), 0x1c2222, mt.IRON)
            add('Glow' if lit else 'Lineside', turned(at(0, h, .112), [(0, .066), (.012, .060), (.022, .030)], R @ V(0, 0, 1), 16), 0x2a1605 if lit else 0x3a5a66, mt.PLAIN if lit else mt.GLASS, 'amber' if lit else 'obj')
            T = entry.arch(-.105, .105, 0, 0, .10, .1, np.pi - .1, .008, 8)                              # 灯罩檐
            T = np.stack([T[..., 2], T[..., 1], T[..., 0]], -1)[:, ::-1] * (1, 1, .7) + V(0, h, .17)
            add('Lineside', T @ R.T + o, INK, mt.IRON)

    # ------------------------------------------------------------ 站台灯
    def lamp_post(self):
        add = self.add
        R = rot(-TURN)                                                       # 这一组按镜头摆正
        o = R @ LAMP_POST
        at = lambda *q: o + R @ V(*q)
        put = lambda T, code, cls, mat='obj', name='Props': add(name, T @ R.T + o, code, cls, mat)
        put(soft((-.17, -.01, -.17), (.17, .035, .17), .03, .008), IRON, mt.IRON)
        for a in (-.12, .12):
            for b in (-.12, .12):
                put(stud((a, .035, b), (0, 1, 0), .020, .020, 6), 0x5d4a3e, mt.RUST)
        put(turned((0, .03, 0), [(0, .105), (.05, .100), (.10, .072), (.42, .066), (.45, .078), (.50, .078), (.53, .056), (1.99, .045), (2.03, .057), (2.07, .057), (2.10, .030)], n=18), JADE, mt.PAINT)
        for k in range(3):
            put(cyl((0, .15 + k * .095, 0), (0, .15 + (k + 1) * .095, 0), .0695, .0688, 18, False), 0xc4932f if k % 2 == 0 else 0x2f3336, mt.PAINT)
        # 灯臂往鸭子那边探，灯罩朝下
        key = np.array([[.03, 1.98, .02], [.07, 2.14, .035], [.16, 2.27, .065], [.29, 2.325, .10], [.42, 2.295, .135], [.503, 2.215, .157]])
        t = np.linspace(0, len(key) - 1, 21)
        u, j = t - np.minimum(np.floor(t), len(key) - 2), np.minimum(np.floor(t), len(key) - 2).astype(int)
        q = np.concatenate([2 * key[:1] - key[1:2], key, 2 * key[-1:] - key[-2:-1]])                      # 过这几个点的光滑曲线
        w = np.stack([-u + 2 * u ** 2 - u ** 3, 2 - 5 * u ** 2 + 3 * u ** 3, u + 4 * u ** 2 - 3 * u ** 3, -u ** 2 + u ** 3], 1) / 2
        path = sum(w[:, k:k + 1] * q[j + k] for k in range(4))
        side = V(-.27, 0, .963)
        rings = []
        for n, c in enumerate(path):
            d = path[min(n + 1, 20)] - path[max(n - 1, 0)]
            up = np.cross(d / np.linalg.norm(d), side)
            a = np.arange(10) * .62832
            rings.append(c + (np.cos(a)[:, None] * side + np.sin(a)[:, None] * up / np.linalg.norm(up)) * .0175)
        put(loft(rings, path[10] - V(0, .4, 0)), INK, mt.IRON)
        k, down = V(.505, 2.225, .157), V(.10, -.99, .06)
        put(turned(k, [(-.03, .020), (0, .036), (.03, .044), (.055, .080), (.115, .185), (.130, .196)], down, 22, False), JADE, mt.PAINT)
        put(turned(k, [(-.004, .006), (.110, .178), (.128, .193)], down, 22, False)[:, [0, 2, 1]], CREAM, mt.PAINT)
        put(turned(k + down * .045, [(0, .022), (.022, .050), (.040, .056), (.058, .055), (.074, .044), (.085, .028), (.091, .008)], down, 26), 0x33291a, mt.PLAIN, 'lamp', 'Glow')
        # 柱上挑出来一块搪瓷站牌，正对镜头，和灯同在左手一侧：窄屏也不会被右边切掉，也不挡归来图里的月亮
        cx, cy = .325, 1.50
        put(box((cx, cy, .062), (.50, .30, .016)), INK, mt.IRON)
        x, y, w, h = CELL['post']
        q = np.array([[x, SHEET[1] - y - h], [x, SHEET[1] - y], [w, SHEET[1] - y], [w, SHEET[1] - y - h]], 'f8') / SHEET
        i = np.array([[0, 1, 2], [0, 2, 3]])
        c = np.array([[.2375, -.136, 0], [.2375, .136, 0], [-.2375, .136, 0], [-.2375, -.136, 0]]) @ R.T + at(cx, cy, .0715)
        self.add('Signs', c[i], 0xffffff, mt.PLAIN, 'signs', q[i])
        for s in (-1, 1):
            put(stud((cx + s * .222, cy, .0702), (0, 0, 1), .010, .006, 6), BRASS, mt.STEEL)
            put(box((cx / 2 + .06, cy + s * .105, .046), (cx + .12, .026, .014)), IRON, mt.IRON)            # 两根扁铁挑着
            put(cyl((0, cy + s * .105 - .020, 0), (0, cy + s * .105 + .020, 0), .062, .062, 16), IRON, mt.IRON)

    # ------------------------------------------------------------ 行李车
    def trolley(self):
        r = self.r
        R = rot(-TURN + .22)
        o = rot(-TURN) @ (LAMP_POST + V(-.86, 0, .46))
        put = lambda T, code, cls, mat='obj', name='Props': self.add(name, T @ R.T + o, code, cls, mat)
        for z in (-.34, .34):                                                # 车架、横梁、木板面
            put(box((0, .345, z), (1.62, .075, .055)), DEEP, mt.PAINT)
        for x in (-.78, 0., .78):
            put(box((x, .345, 0), (.055, .070, .64)), DEEP, mt.PAINT)
        for k in range(6):
            put(soft((-.84, .384, -.42 + k * .14 + .004), (.84, .416 + r.normal(0, .002), -.42 + (k + 1) * .14 - .004), .005), shade(0x8f7350, r, .07), mt.TIMBER)
        for x in (-.56, .56):                                                # 四只铸铁轮：轮辋、六根辐、轴头
            put(cyl((x, .185, -.40), (x, .185, .40), .018, .018, 8), IRON, mt.IRON)
            for s in (-1, 1):
                c = V(x, .185, s * .375)
                q = V(0, 0, 1)
                put(turned(c, [(-.024, .160), (-.024, .185), (.024, .185), (.024, .160)], q, 26, False), 0x4b423b, mt.RUST)
                put(turned(c, [(.024, .160), (-.024, .160)], q, 26, False), 0x4b423b, mt.RUST)
                for k in range(6):
                    a = k * 1.0472 + .3 + x
                    put(beam(c, c + V(np.cos(a) * .165, np.sin(a) * .165, 0), .020, .016), 0x574a41, mt.RUST)
                put(turned(c, [(-.034, .036), (.034, .036)], q, 14), IRON, mt.IRON)
                put(box((x, .265, s * .34), (.10, .10, .05)), IRON, mt.IRON)
        for s in (-1, 1):                                                    # 扶手
            put(cyl((-.80, .40, s * .30), (-.93, .98, s * .27), .016, .016, 9), DEEP, mt.PAINT)
        put(cyl((-.93, .98, -.30), (-.93, .98, .30), .018, .018, 10), 0x8a5a3a, mt.TIMBER)
        # 车上的货：一口板箱、一只皮箱、一袋邮包、一只奶桶
        self._crate(put, V(.40, .418, -.02), (.62, .50, .56), .06)
        c = V(-.18, .418, .10)
        put(soft(c + V(-.17, 0, -.28), c + V(.17, .37, .28), .018), 0x7a4a30, mt.CLOTH)
        for z in (-.16, .16):
            put(box(c + V(0, .187, z), (.348, .378, .030)), 0x4d2f20, mt.CLOTH)
        for z in (-.262, .262):
            for y in (.02, .35):
                put(box(c + V(.150, y, z), (.05, .05, .045)), BRASS, mt.STEEL)
        put(turned(V(-.60, .418, -.16), [(0, .150), (.03, .158), (.33, .158), (.40, .110), (.46, .092), (.50, .100), (.515, .118), (.53, .100), (.545, .030)], n=32), 0x9aa09a, mt.ZINC)
        for s in (-1, 1):
            put(beam(V(-.60 + s * .15, .72, -.16), V(-.60 + s * .185, .80, -.16), .035, .018), 0x82908b, mt.ZINC)
        q = V(-.55, .418, .20)                                               # 邮包：一团布，扎着口
        t = np.arange(28) * 6.2832 / 28
        h, a, b = np.array([[0, .10, .08], [.03, .165, .13], [.09, .195, .16], [.17, .200, .165], [.24, .180, .150], [.29, .145, .125], [.33, .085, .08], [.36, .052, .048], [.385, .045, .04], [.405, .058, .05], [.43, .085, .07]]).T
        k = np.linspace(0, len(h) - 1, 25)
        h, a, b = (np.interp(k, np.arange(len(h)), v) for v in (h, a, b))
        ring = lambda h, a, b: np.stack([q[0] + np.cos(t) * a * (1 + .02 * np.sin(5 * t)), np.full(28, q[1] + h), q[2] + np.sin(t) * b * (1 + .02 * np.sin(5 * t))], 1)
        put(loft([ring(*v) for v in zip(h, a, b)], q + V(0, .2, 0)), 0xb3a47e, mt.CLOTH)

    def _crate(self, put, c, size, yaw):
        r = self.r
        w, h, d = size
        Q = rot(yaw)
        one = lambda lo, hi, code, cls=mt.TIMBER: put(soft(lo, hi, .005) @ Q.T + c, code, cls)
        put(box(V(0, h / 2, 0), (w - .06, h - .05, d - .06)) @ Q.T + c, 0x3a2f26, mt.TIMBER)
        for k in range(4):
            y0, y1 = .02 + k * (h - .04) / 4 + .005, .02 + (k + 1) * (h - .04) / 4 - .005
            for s in (-1, 1):
                one((-w / 2 + .01, y0, s * (d / 2 - .02) - .012), (w / 2 - .01, y1, s * (d / 2 - .02) + .012), shade(0xa07c52, r, .08))
                one((s * (w / 2 - .02) - .012, y0, -d / 2 + .03), (s * (w / 2 - .02) + .012, y1, d / 2 - .03), shade(0xa07c52, r, .08))
        for k in range(4):
            one((-w / 2, h - .03, -d / 2 + k * d / 4 + .004), (w / 2, h - .005, -d / 2 + (k + 1) * d / 4 - .004), shade(0xa8845a, r, .08))
        for sx in (-1, 1):
            for sz in (-1, 1):
                one((sx * (w / 2 - .035) - .035, 0, sz * (d / 2 - .002) - .012), (sx * (w / 2 - .035) + .035, h - .03, sz * (d / 2 - .002) + .012), shade(0x8d6d48, r, .06))
        put(box(V(0, h / 2, d / 2 + .003), (w - .13, .060, .020), rot(0, 0, .52)) @ Q.T + c, shade(0x8d6d48, r, .06), mt.TIMBER)


# ---------------------------------------------------------------- 贴图
SHEET = (512, 320)
CELL = {'post': (0, 0, 512, 293)}


def sheet():
    """柱上那块搪瓷站牌：墨绿底、奶油字，和场内「02 东台」是同一块牌子的小号。"""
    r = np.random.default_rng(5)
    im = Image.new('RGB', SHEET, (52, 82, 77))
    d = ImageDraw.Draw(im)
    x, y, w, h = CELL['post']
    ink = signs.rgb('f1dca9')
    d.rectangle([x + 12, y + 12, x + w - 13, y + h - 13], outline=ink, width=5)
    f = ImageFont.truetype(signs.CN, 116)
    d.text((x + 176, y + 62), '东台', font=f, fill=ink)
    d.text((x + 42, y + 74), '02', font=ImageFont.truetype(signs.EN, 92), fill=ink)
    d.line([x + 158, y + 60, x + 158, y + 206], fill=ink, width=4)
    d.text((x + 178, y + 204), 'EAST PLATFORM', font=ImageFont.truetype(signs.EN, 32), fill=ink)
    a = np.asarray(im, 'f4') / 255
    noise = lambda n: cv2.resize(r.random((n * 5 // 8, n)).astype('f4'), SHEET, interpolation=cv2.INTER_CUBIC)
    big, fine = noise(12), noise(150)
    yy, xx = np.mgrid[0:SHEET[1], 0:SHEET[0]]
    edge = np.clip(1 - np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy)) / 18., 0, 1)
    chip = np.clip((big * .55 + fine * .45 + edge * .26 - .80) * 9, 0, 1)
    text = np.ones(SHEET[::-1], 'f4')
    text[y + 48:y + 246, x + 34:x + 430] = 0
    chip *= .12 + .88 * cv2.GaussianBlur(text, (0, 0), 6)
    run = chip.copy()
    for _ in range(26):
        run = np.maximum(run, np.roll(run, 1, 0) * .94)
    rust = np.array([.33, .17, .09], 'f4')
    a = a * (.90 + .16 * big[..., None])
    a = a + (rust * 1.3 - a) * (run * .30)[..., None]
    a = a + (rust * (.7 + .6 * fine[..., None]) - a) * chip[..., None]
    return np.rint(np.clip(a, 0, 1) * 255).astype('u1')


def floor_sheet():
    """站台面：磨旧的黄色安全线、发丝裂缝、板缝边的潮痕和踩出来的亮道。底色是白的（乘在水泥颜色上），不画脏斑。"""
    r = np.random.default_rng(77)
    W, H = FLOOR_PX
    s = W / FLOOR[2]
    px = lambda x, z: ((np.asarray(x) - FLOOR[0]) * s, (np.asarray(z) - FLOOR[1]) * s)
    noise = lambda size, sig=0: cv2.resize(r.random((max(2, int(H / size)), max(2, int(W / size)))).astype('f4'), (W, H), interpolation=cv2.INTER_CUBIC)
    fine, mid, big = r.random((H, W)).astype('f4'), noise(14), noise(170)
    fine = cv2.GaussianBlur(fine, (0, 0), .8)
    fine = (fine - fine.mean()) / fine.std()
    tone = 1 + fine * .030 + (mid - .5) * .07 + (big - .5) * .13
    z = np.linspace(FLOOR[1], FLOOR[1] + FLOOR[3], H, dtype='f4')[:, None]
    tone *= 1 + .055 * np.exp(-((z - .55) / .75) ** 2)                      # 人走得多的那一条磨得发亮
    a = np.repeat(tone[..., None], 3, 2)
    a *= np.array([1.02, 1., .965], 'f4')
    # 裂缝：主缝带一两条岔，越走越细
    crack = np.zeros((H, W), 'f4')
    for x, zz, ang, length in ((-3.9, .9, .5, 1.9), (-1.2, 1.9, 2.4, 1.2), (2.35, .35, 2.75, 1.5), (4.6, 1.25, .25, 1.7), (.9, 1.75, 1.1, .9), (5.9, .2, 2.2, 1.0), (-6., .5, 1.2, 1.1)):
        todo = [(x, zz, ang, length, 2.0)]
        while todo:
            x, zz, ang, length, w = todo.pop()
            pts = [(x, zz)]
            for _ in range(int(length / .05)):
                ang += r.normal(0, .30)
                x, zz = x + np.cos(ang) * .05, zz + np.sin(ang) * .05
                pts.append((x, zz))
                if w > 1.5 and r.random() < .06:
                    todo.append((x, zz, ang + r.choice((-1, 1)) * r.uniform(.6, 1.1), length * .4, 1.2))
            q = np.stack(px(*np.array(pts).T), 1)
            for k in range(len(q) - 1):
                cv2.line(crack, tuple(int(v * 8) for v in q[k]), tuple(int(v * 8) for v in q[k + 1]), float(.85), max(1, int(round(w * (1 - .7 * k / len(q))))), cv2.LINE_AA, 3)
    a *= 1 - .62 * cv2.GaussianBlur(crack, (0, 0), .7)[..., None]
    a *= 1 - .07 * cv2.GaussianBlur(crack, (0, 0), 7)[..., None] / .25
    # 安全线：离边半米一条 13 厘米宽的黄漆，磨掉两三成
    line = np.clip((.065 - np.abs(z + .36 + .004 * np.sin(np.arange(W) / 210.)[None])) * s * .7 + .5, 0, 1)
    wear = np.clip((mid * .50 + noise(5) * .34 + noise(60) * .42 - .68) * 5.5, 0, 1)
    a += (np.array([1.02, .70, .235], 'f4') * tone[..., None] - a) * (line * (1 - wear) * .92)[..., None]
    a = np.clip(a / 1.22, 0, 1)
    return np.rint(np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055) * 255).astype('u1')


# ---------------------------------------------------------------- 工具
def entry_rgb(code):
    return ((code >> 16) & 255) / 255., ((code >> 8) & 255) / 255., (code & 255) / 255.


def build(out, raw, log=print):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    s = Set()
    for step in (s.platform, s.tracks, s.ballast, s.weeds, s.lineside, s.lamp_post, s.trolley):
        step()
    items = entry.pieces(s.parts, {'signs': 'lastshift_curtain_signs', 'floor': 'lastshift_curtain_floor'})
    for i in items:
        if i['tex'] == 'lastshift_curtain_floor':
            i['lin'] = i['lin'] * 1.22                                      # 贴图里最亮的一档是 1/1.22
    for name, P, lin, cls in s.smooth:
        n = len(P)
        items.append(dict(node=name, rec=len(items), mat='kit:obj', info=items[0]['info'], tex='raw', P=P, T=np.zeros((n, 3, 2)), lin=lin, alpha=np.ones((n, 3)), code=np.full(n, 0x847366, 'i8'),
                          cls=np.full(n, cls, 'i8'), vehicle=True, matrix=np.eye(4)))
    turn = rot(TURN)
    for i in items:
        i['P'] = i['P'] @ turn.T
        if i['node'] in ('Bed', 'Stones', 'Track', 'Grass'):                 # 越远越融进画里那片地的颜色
            q = np.clip((CAMERA[2] - i['P'][..., 2] - 10.) / 26., 0, 1)[..., None]
            i['lin'] = i['lin'] + (np.array(FAR) - i['lin']) * q * (2 - q) * .72
    S, I, which, cls = am.finish(items, log)
    grass = np.unique(I[cls == mt.GRASS])                                   # 草叶薄，透光：法线一律朝天，不按叶面朝向明一片暗一片
    S['N'][grass] = V(0, .94, .34)
    round_ = np.unique(I[(cls == mt.CLOTH) | (cls == mt.ZINC)])              # 邮包、奶桶是一整块曲面，别按小面一格一格换深浅
    S['S'][round_, 2] = np.floor(S['S'][round_, 2]) + .5
    # 天光遮蔽：近处一格 7 厘米逐点算，远处的不算
    T = S['P'][I].astype('f8')
    near = (np.abs(T[..., 0] - 1).max(1) < 9.) & (T[..., 2].min(1) > -13.) & (T[..., 1].max(1) < 2.9) & (T[..., 1].min(1) > -.8)
    used = np.unique(I[near])
    S['S'][used, 3] = oc.vertices(T[near], S['P'][used], S['N'][used], .07)
    b = entry.stream(S)
    w = Writer(out)
    lamp = LAMP_POST + V(.555, 2.10, .165)
    base = dict(shader='Stand', lamp=[*map(float, lamp), 9.], glow=[2.4, 1.60, .82])
    w.materials.update(LS_C_Object=dict(base, tex='', emission=[0, 0, 0]), LS_C_Floor=dict(base, tex='lastshift_curtain_floor', emission=[0, 0, 0]), LS_C_Signs=dict(base, tex='lastshift_curtain_signs', emission=[0, 0, 0]),
                       # 股道这一片离站台灯远，另给它一盏远远挂在镜头背后的暖灯：朝镜头的轨腰、枕木端头才不会黑成一条条
                       LS_C_Yard=dict(base, tex='', lamp=[6., 7., 15., 120.], glow=[1.02, .68, .36], emission=[0, 0, 0]),
                       LS_C_Lamp=dict(base, tex='', emission=[1.7, 1.25, .74]), LS_C_Amber=dict(base, tex='', emission=[1.55, .62, .07]))
    groups = defaultdict(list)
    for k, i in enumerate(items):
        mat = {'kit:floor': 'LS_C_Floor', 'kit:signs': 'LS_C_Signs', 'kit:lamp': 'LS_C_Lamp', 'kit:amber': 'LS_C_Amber'}.get(i['mat'], 'LS_C_Yard' if i['node'] in ('Bed', 'Stones', 'Track', 'Grass', 'Lineside') else 'LS_C_Object')
        groups[({'LS_C_Floor': 'Platform', 'LS_C_Signs': 'Signs', 'LS_C_Lamp': 'Lamp', 'LS_C_Amber': 'Signal lamps', 'LS_C_Object': 'Stand'}.get(mat, 'Grass' if i['node'] == 'Grass' else 'Bed' if i['node'] in ('Bed', 'Stones') else 'Yard'), mat)].append(k)
    for (name, mat), ks in groups.items():
        w.add('', name, mat, 'solid', b, I[np.isin(which, ks)], shadow=mat not in ('LS_C_Lamp', 'LS_C_Amber') and name != 'Bed')
    w.close()
    names = [m['name'] for m in w.meshes]
    assert len(set(names)) == len(names), '重名的件，Unity 那边会拒收：%s' % names
    recs = [entry._small_detail(out, raw), texture(out, 'lastshift_curtain_signs', sheet()[::-1], 'BC7', True, wrap='clamp', aniso=2),
            texture(out, 'lastshift_curtain_floor', np.ascontiguousarray(floor_sheet()[::-1]), 'BC7', True, wrap='repeat', aniso=8)]
    json.dump(dict(strides=dict(solid=SOLID.itemsize), vertexBytes=w.vo, indexCount=w.io, lamp=[*map(float, lamp)], camera=[*map(float, CAMERA)], look=[*map(float, LOOK)], fov=FOV, duckYaw=165.,
                   materials=w.materials, textures=recs, meshes=w.meshes), open(out / 'art.json', 'w', encoding='utf-8'), ensure_ascii=False)
    log('curtain: %d 件 %d 三角 %d 顶点' % (len(w.meshes), sum(m['tn'] for m in w.meshes), sum(m['vn'] for m in w.meshes)))
    return w


FAR = (.262, .186, .172)                                                     # 画里那片地在两套光下折出来的固有色（线性）


def seen(T):
    """镜头只在原地慢慢推半米：小石子背着镜头、贴着地的面用不着。"""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    eye = CAMERA @ rot(TURN)
    keep = (np.einsum('ij,ij->i', n, eye - T.mean(1)) > 0) | (n[:, 1] > .5 * np.linalg.norm(n, axis=1))
    return T[keep & (n[:, 1] > -.3 * np.linalg.norm(n, axis=1))]
