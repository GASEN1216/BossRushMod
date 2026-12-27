# -*- coding: utf-8 -*-
"""仓库区剪票处的模型：检票桌、站牌和接驳货车。玩家进站前第一眼看到的就是它，旁边是原版的集装箱和卡车。

坐标是小包自己的本地坐标（Unity：原点在桌底中心，+Z 是桌子正面，货车在 +X / -Z 一侧），外形尺寸和旧模型一致——
`LastShiftEntryCollision.cs` 的实体盒按这些尺寸摆，改这里要一起改那边。会动的只有打孔钳三件，名字 Mesh_12/13/14 有人按名取。
质感、磨损、棱边高光和站场是同一套（surface.py + LastShiftSurfaceCore.hlsl），不另做贴图；只有牌面和票用一张小图集。光照走 LastShiftStand：取原版场景的太阳和环境光。
"""
from __future__ import annotations

import json
from collections import defaultdict
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from . import assemble as am
from . import detail as dt
from . import materials as mt
from . import occlusion as oc
from . import signs
from .export import SOLID, Writer, _blocks, _i8, _mips, texture
from .kit import V, beam, box, cyl, outward, quads, rot, shade, stud
from .moving import _digits

JADE, DEEP, INK, IRON, DARK = 0x58796c, 0x3f5a50, 0x2b3533, 0x59635e, 0x22292a
CREAM, SEPIA, OAK, BRASS, STEEL = 0xd8c69c, 0xa5834f, 0x7c6147, 0xb98f4c, 0x9aa09a
RUST, RED, RUBBER, GLASS = 0x8e4a35, 0xa8432f, 0x232726, 0x3c5456
SHEETS = (1024, 768)
# 名字: (列起点, 行起点, 宽, 高, 底色, 字色, 中文, 英文)
CELLS = {
    'board': (0, 0, 1024, 340, '34524d', 'f6dfaf', '仓库西场 · 接驳', 'WEST YARD  /  TRANSFER 02'),
    'cargo': (0, 340, 680, 173, '3f5a50', 'efe0b3', '末班接驳', 'WEST YARD  /  TRANSFER VAN'),
    'name': (680, 340, 344, 152, '353f3b', 'f4d29b', '余  响', 'STATION CREW'),
    'plate': (680, 492, 344, 97, 'b99b63', '303e3b', '剪 票 处', 'PLEASE KEEP YOUR STUB'),
    'ticket': (0, 513, 510, 204, 'e8ce99', '653f31', '末 班 票', 'LAST SHIFT YARD  ·  No. 017'),
    'reg': (512, 592, 256, 80, 'd9cfae', '2f3a38', '西 · 0202', ''),
    'crate': (770, 592, 254, 110, '', '4a3a2b', '站场物资', 'KEEP DRY'),
}
UV = {k: (x / SHEETS[0], 1 - (y + h) / SHEETS[1], (x + w) / SHEETS[0], 1 - y / SHEETS[1]) for k, (x, y, w, h, *_) in CELLS.items()}


# ---------------------------------------------------------------- 形体
def loft(rings, centre=None):
    """一串同点数的环依次连成实体，两头封平。凸体，按中心把面翻到朝外。"""
    G = [np.asarray(r, 'f8') for r in rings]
    k = len(G[0])
    j = np.roll(np.arange(k), -1)
    out = []
    for a, b in zip(G[:-1], G[1:]):
        out += [np.stack([a, a[j], b[j]], 1), np.stack([a, b[j], b], 1)]
    f = np.array([[0, i, i + 1] for i in range(1, k - 1)])
    out += [G[0][f], G[-1][f]]
    T = np.concatenate(out)
    keep = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) > 1e-9
    return outward(T[keep], np.concatenate(G).mean(0) if centre is None else centre)


def octagon(x0, x1, z0, z1, y, r):
    """平面上切了四个角的矩形。"""
    return np.array([(x0 + r, y, z0), (x1 - r, y, z0), (x1, y, z0 + r), (x1, y, z1 - r), (x1 - r, y, z1), (x0 + r, y, z1), (x0, y, z1 - r), (x0, y, z0 + r)], 'f8')


def soft(lo, hi, r=.03, top=None, inset=None):
    """倒了角的箱体：四条立棱切掉 r，顶上一圈往里收。"""
    t = r if top is None else top
    s = t if inset is None else inset
    return loft([octagon(lo[0], hi[0], lo[2], hi[2], lo[1], r), octagon(lo[0], hi[0], lo[2], hi[2], hi[1] - t, r), octagon(lo[0] + s, hi[0] - s, lo[2] + s, hi[2] - s, hi[1], r)])


def turned(c, profile, axis=(0, 1, 0), n=16, cap=True):
    """车出来的件：profile = [(沿轴距离, 半径)…]。"""
    d = np.asarray(axis, 'f8') / np.linalg.norm(axis)
    side = np.cross(d, V(0, 0, 1) if abs(d[2]) < .9 else V(1, 0, 0))
    side /= np.linalg.norm(side)
    other = np.cross(d, side)
    t = np.arange(n) * 2 * np.pi / n
    ring = np.cos(t)[:, None] * side + np.sin(t)[:, None] * other
    out = []
    G = [np.asarray(c, 'f8') + d * a + ring * max(r, 1e-4) for a, r in profile]
    j = np.roll(np.arange(n), -1)
    for a, b, (h0, r0), (h1, r1) in zip(G[:-1], G[1:], profile[:-1], profile[1:]):
        q = np.concatenate([np.stack([a, a[j], b[j]], 1), np.stack([a, b[j], b], 1)])
        nrm = ring * (h1 - h0) - d * (r1 - r0)                               # 母线转一圈的外法线（沿轴正向走）
        want = np.concatenate([nrm + nrm[j], nrm + nrm[j]])
        g = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        bad = np.einsum('ij,ij->i', g, want) < 0
        q[bad] = q[bad][:, [0, 2, 1]]
        out.append(q)
    if cap:
        f = np.array([[0, i, i + 1] for i in range(1, n - 1)])
        for g, way in ((G[0], -1), (G[-1], 1)):
            q = g[f]
            bad = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]) @ d * way < 0
            q[bad] = q[bad][:, [0, 2, 1]]
            out.append(q)
    T = np.concatenate(out)
    return T[np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) > 1e-9]


def arch(x0, x1, y, z, r, a0, a1, th=.028, n=14):
    """轮拱：一段弧形铁皮，绕 x 轴；角度从 +z 往上量。"""
    t = np.linspace(a0, a1, n + 1)
    d = np.stack([np.zeros(n + 1), np.sin(t), np.cos(t)], 1)
    c = V(0, y, z)
    P = np.stack([c + d * q + V(x, 0, 0) for q in (r, r + th) for x in (x0, x1)], 1)       # 内左、内右、外左、外右
    out = []
    for i in range(n):
        a, b = P[i], P[i + 1]
        m = d[i] + d[i + 1]
        for f, w in (((0, 1, 1, 0), -m), ((2, 3, 3, 2), m), ((0, 2, 2, 0), V(-1, 0, 0)), ((1, 3, 3, 1), V(1, 0, 0))):
            q = np.array([[a[f[0]], a[f[1]], b[f[2]]], [a[f[0]], b[f[2]], b[f[3]]]])
            g = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
            q[g @ w < 0] = q[g @ w < 0][:, [0, 2, 1]]
            out.append(q)
    for p, w in ((P[0], V(0, np.cos(a0), -np.sin(a0)) * -np.sign(a1 - a0)), (P[-1], V(0, np.cos(a1), -np.sin(a1)) * np.sign(a1 - a0))):
        q = np.array([[p[0], p[1], p[3]], [p[0], p[3], p[2]]])
        g = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        q[g @ w < 0] = q[g @ w < 0][:, [0, 2, 1]]
        out.append(q)
    return np.concatenate(out)


class Stand:
    def __init__(self):
        self.parts = defaultdict(list)                                      # (件名, 材质) -> [(P, 颜色码, 类别, uv)]
        self.r = np.random.default_rng(202)

    def add(self, name, T, code, cls, mat='obj', uv=None):
        T = np.asarray(T, 'f8')
        self.parts[(name, mat)].append((T, np.full(len(T), code, 'i8'), np.full(len(T), cls, 'i8'), np.zeros((len(T), 3, 2)) if uv is None else uv))

    def sign(self, name, c, R, w, h, cell):
        """牌面：R 为单位阵时朝 +Z（桌子正面）。看的人站在牌子前面，字从左往右。"""
        u0, v0, u1, v1 = UV[cell]
        p = np.array([[w / 2, -h / 2, 0], [w / 2, h / 2, 0], [-w / 2, h / 2, 0], [-w / 2, -h / 2, 0]]) @ R.T + c
        q = np.array([[u0, v0], [u0, v1], [u1, v1], [u1, v0]], 'f8')
        i = np.array([[0, 1, 2], [0, 2, 3]])
        self.add(name, p[i], 0xffffff, mt.PLAIN, 'signs', q[i])

    def plank(self, name, lo, hi, code, along=2, n=1, gap=.012, cls=mt.TIMBER, r=.006, wander=.07):
        """一排木板：along 是木纹方向，沿另一条水平轴（或竖向）切成 n 条。"""
        lo, hi = np.array(lo, 'f8'), np.array(hi, 'f8')
        across = {0: 2, 2: 0}[along] if hi[1] - lo[1] < min(hi[0] - lo[0], hi[2] - lo[2]) + .5 and (hi[1] - lo[1]) < .2 else 1
        step = (hi[across] - lo[across]) / n
        for k in range(n):
            a, b = lo.copy(), hi.copy()
            a[across] = lo[across] + step * k + gap / 2
            b[across] = lo[across] + step * (k + 1) - gap / 2
            lift = self.r.uniform(-.004, .004)
            if across != 1:
                b[1] += lift
            self.add(name, soft(a, b, r), shade(code, self.r, wander), cls)

    # ------------------------------------------------------------ 检票桌
    def desk(self):
        add, r = self.add, self.r
        add('Desk', soft((-.875, -.02, -.515), (.875, .145, .515), .02), INK, mt.IRON)
        add('Desk', box((0, .60, 0), (1.50, 1.02, .80)), DEEP, mt.BOARD)                                  # 桌身芯板
        for x in (-.7325, .7325):                                           # 四根角柱、上下横档，芯板退进去
            for z in (-.3825, .3825):
                add('Desk', soft((x - .0425, .10, z - .0425), (x + .0425, 1.11, z + .0425), .010), JADE, mt.PAINT)
        for y in (.165, 1.055):
            for z in (-.3825, .3825):
                add('Desk', box((0, y, z), (1.39, .13 if y < 1 else .11, .078)), JADE, mt.PAINT)
            for x in (-.7325, .7325):
                add('Desk', box((x, y, 0), (.078, .13 if y < 1 else .11, .69)), JADE, mt.PAINT)
        for x in np.arange(-.60, .61, .12):                                 # 正面竖拼板的缝
            add('Desk', box((x, .61, .402), (.010, .76, .008)), DARK, mt.PLAIN)
        for z in np.arange(-.24, .25, .12):
            for s in (-1, 1):
                add('Desk', box((s * .752, .61, z), (.008, .76, .010)), DARK, mt.PLAIN)
        for s in (-1, 1):                                                   # 黄铜包角
            for y in (.17, 1.04):
                add('Desk', box((s * .7325, y, .3825), (.092, .10, .092)), BRASS, mt.STEEL)
        # 台面：厚木板，前沿包铜，中间嵌一块旧绿皮
        self.plank('Desk', (-.955, 1.07, -.565), (.955, 1.25, .565), SEPIA, 0, 5, .006, mt.TIMBER, .012, .05)
        add('Desk', box((0, 1.17, .574), (1.88, .046, .020)), BRASS, mt.STEEL)
        for x in np.arange(-.85, .86, .17):
            add('Desk', stud((x, 1.17, .584), (0, 0, 1), .011, .006, 6), 0x8f6d38, mt.STEEL)
        add('Desk', box((.36, 1.2535, .16), (.86, .012, .56)), 0x47614f, mt.CLOTH)
        for x in np.arange(-.05, .78, .083):
            for z in (-.105, .425):
                add('Desk', stud((x, 1.259, z), (0, 1, 0), .009, .004, 5), BRASS, mt.STEEL)
        # 票盒：四格，格子里竖着一沓沓各色车票
        c = V(-.23, 1.25, .03)
        add('Desk', box(c + V(0, .008, 0), (.91, .016, .61)), INK, mt.IRON)
        for x in (-.4475, .4475):
            add('Desk', box(c + V(x, .030, 0), (.015, .055, .61)), 0x3a4543, mt.IRON)
        for z in (-.2975, .2975):
            add('Desk', box(c + V(0, .030, z), (.91, .055, .015)), 0x3a4543, mt.IRON)
        for z in (-.115,):
            add('Desk', box(c + V(.0, .027, z), (.88, .044, .010)), 0x3a4543, mt.IRON)
        tones = (0xd9c08a, 0xb4604a, 0x7f9f8c, 0xd8a34d, 0xcfc3a6, 0x6f8a94)
        for k in range(6):
            x0 = -.80 + .125 * k + .19
            if -.62 < x0 + c[0] < -.44:                                     # 打孔钳占着的地方
                continue
            for i in range(9):
                lean = rot(0, -.20 + r.normal(0, .05))
                add('Desk', box((c[0] + x0 - .02, 1.285 + r.uniform(0, .007), -.245 + i * .0125), (.098, .052, .004), lean), shade(tones[k], r, .05), mt.PLAIN)
        # 橡皮图章架：底盘、立柱、转盘，挂着五枚图章
        c = V(.49, 1.25, -.22)
        add('Desk', turned(c, [(0, .165), (.022, .170), (.034, .150), (.044, .060), (.050, .026)], n=20), CREAM, mt.PAINT)
        add('Desk', cyl(c + V(0, .04, 0), c + V(0, .285, 0), .012, .012, 10), STEEL, mt.STEEL)
        add('Desk', turned(c + V(0, .235, 0), [(0, .118), (.008, .122), (.016, .118)], n=20), IRON, mt.IRON)
        add('Desk', turned(c + V(0, .285, 0), [(0, .012), (.012, .026), (.030, .028), (.046, .012)], n=12), RED, mt.PAINT)
        for k in range(5):
            a = k * 6.2832 / 5 + .4
            p = c + V(np.cos(a) * .112, .228, np.sin(a) * .112)
            add('Desk', turned(p + V(0, -.118, 0), [(0, .030), (.026, .030), (.030, .013), (.070, .011), (.090, .020), (.122, .018), (.134, .008)], n=10), (0x8a5a3a, 0x6f4a33, 0x9a6b44, 0x7b3f30, 0x8a5a3a)[k], mt.TIMBER)
        # 搪瓷缸、票根钎、摊开的登记簿
        c = V(.80, 1.25, .36)
        add('Desk', turned(c, [(0, .048), (.008, .052), (.095, .052), (.100, .055)], n=16), 0xd9d6c8, mt.PAINT)
        add('Desk', turned(c + V(0, .098, 0), [(0, .056), (.006, .056)], n=16), 0x37506e, mt.PAINT)
        add('Desk', turned(c + V(0, .099, 0), [(0, .046), (.007, .046)], n=14), 0x4a3524, mt.RUBBER)
        for a, b in zip([V(.052, .080, 0), V(.082, .070, 0), V(.082, .034, 0)], [V(.082, .070, 0), V(.082, .034, 0), V(.052, .022, 0)]):
            add('Desk', beam(c + a, c + b, .014, .010), 0xd9d6c8, mt.PAINT)
        c = V(-.84, 1.25, -.36)
        add('Desk', turned(c, [(0, .055), (.012, .050)], n=14), IRON, mt.IRON)
        add('Desk', cyl(c, c + V(0, .17, 0), .004, .002, 5), STEEL, mt.STEEL)
        for k in range(7):
            add('Desk', box(c + V(r.normal(0, .004), .022 + k * .013, r.normal(0, .004)), (.085, .002, .045), rot(r.uniform(0, 6.28), r.normal(0, .08))), shade(tones[k % 4], r, .06), mt.PLAIN)
        for s in (-1, 1):
            R = rot(.14, 0, s * .06)
            add('Desk', box(V(.42, 1.268, .205) + rot(.14) @ V(s * .118, .004, 0), (.232, .012, .315), R), 0xdccfa9, mt.PLAIN)
            for k in range(7):
                add('Desk', box(V(.42, 1.2755, .205) + rot(.14) @ V(s * .118, .006, -.115 + k * .037), (.180, .001, .004), R), 0x7d6a52, mt.PLAIN)
        add('Desk', box(V(.42, 1.262, .205), (.50, .010, .340), rot(.14)), RUST, mt.CLOTH)
        add('Desk', cyl((.62, 1.285, .02), (.72, 1.285, .13), .007, .007, 6), 0xb8863a, mt.TIMBER)
        # 正面名牌、台面上的铜牌
        add('Desk', box((0, .77, .432), (1.19, .55, .022)), INK, mt.IRON)
        self.sign('Signs', V(0, .77, .4445), np.eye(3), 1.15, .51, 'name')
        for x in (-.565, .565):
            for y in (.535, 1.005):
                add('Desk', stud((x, y, .4445), (0, 0, 1), .014, .008, 6), BRASS, mt.STEEL)
        add('Desk', box((-.43 + .86, 1.2555, .475), (.40, .012, .13), rot(0, .0)), BRASS, mt.STEEL)
        self.sign('Signs', V(.43, 1.2625, .475), rot(0, -np.pi / 2), .385, .110, 'plate')
        # 桌前一块棕垫：两头压着深色的边
        add('Desk', soft((-.80, -.03, .74), (.80, .014, 1.42), .02, .006), 0x5a4a35, mt.CLOTH)
        for k, x in enumerate(np.arange(-.70, .71, .05)):
            add('Desk', box((x, .0165, 1.08), (.034, .009, .60)), shade(0x8d7347, r, .07), mt.CLOTH)

    def ticket(self):
        """摊在票盒上的那张末班票。"""
        R = rot(.10, -np.pi / 2)
        c = V(-.12, 1.3115, .075)
        self.add('Ticket', box(c - V(0, .004, 0), (.70, .006, .28), rot(.10)), 0xd9c08a, mt.PLAIN)
        self.sign('Ticket', c, R, .70, .28, 'ticket')

    # ------------------------------------------------------------ 打孔钳
    def punch(self):
        add = self.add
        add('Desk', soft((-.685, 1.262, -.245), (-.395, 1.335, .005), .012), BRASS, mt.STEEL)
        for x in (-.655, -.425):
            for z in (-.215, -.025):
                add('Desk', stud((x, 1.335, z), (0, 1, 0), .013, .009, 6), 0x7b776c, mt.STEEL)
        for x in (-.63, -.47):                                              # 两片立颊夹着转轴
            add('Desk', soft((x - .018, 1.33, -.23), (x + .018, 1.585, -.04), .006, .05, .004), IRON, mt.IRON)
        add('Desk', cyl((-.68, 1.53, -.13), (-.42, 1.53, -.13), .036, .036, 14), STEEL, mt.STEEL)
        for x in (-.685, -.415):
            add('Desk', turned((x, 1.53, -.13), [(-.006, .050), (.006, .050)], (1, 0, 0), 12), BRASS, mt.STEEL)
        add('Desk', turned((-.25, 1.262, .02), [(0, .075), (.020, .075), (.030, .056), (.062, .056)], n=16), IRON, mt.IRON)      # 砧座
        add('Desk', turned((-.25, 1.324, .02), [(0, .038), (.006, .038)], n=14), 0xb7bcb4, mt.STEEL)
        o = V(-.55, 1.53, -.13)
        at = lambda x, y, z: o + V(-x, y, z)                                # 原型坐标（x 反号）相对转轴
        a, b, c = at(0, 0, 0), at(-.34, .19, .14), at(-.54, .28, .24)
        add('Mesh_12', beam(a, b, .062, .046), IRON, mt.IRON)
        add('Mesh_12', beam(a + V(.02, .034, .008), b + V(-.02, .022, 0), .020, .022), 0x707b75, mt.IRON)
        add('Mesh_12', turned(a - V(.055, 0, 0), [(0, .052), (.110, .052)], (1, 0, 0), 14), 0x4b5551, mt.IRON)
        d = (c - b) / np.linalg.norm(c - b)
        n = np.linalg.norm(c - b)
        add('Mesh_13', turned(b, [(-.02, .022), (.0, .030), (.02, .030), (.045, .024), (n * .45, .034), (n * .8, .030), (n - .02, .034), (n + .012, .016)], d, 12), RED, mt.PAINT)
        p = at(-.30, .17, .15)
        add('Mesh_14', cyl(p + V(0, .02, 0), p + V(0, -.31, 0), .0165, .0165, 10), BRASS, mt.STEEL)
        add('Mesh_14', turned(p + V(0, -.325, 0), [(0, .012), (.012, .030), (.040, .030), (.046, .018)], n=12), STEEL, mt.STEEL)
        for k in range(8):                                                  # 压缩弹簧
            y = -.245 + k * .021
            add('Mesh_14', turned(p + V(0, y, 0), [(0, .026), (.005, .029), (.010, .026)], n=10), 0x5d6560, mt.STEEL)

    # ------------------------------------------------------------ 站牌
    def post(self):
        add = self.add
        x, z = 1.43, -.28
        add('Post', soft((x - .20, -.02, z - .20), (x + .20, .035, z + .20), .03, .008), IRON, mt.IRON)
        for a in (-.145, .145):
            for b in (-.145, .145):
                add('Post', stud((x + a, .035, z + b), (0, 1, 0), .022, .020, 6), 0x5d4a3e, mt.RUST)
        add('Post', soft((x - .065, .02, z - .07), (x + .065, 2.69, z + .07), .012), JADE, mt.PAINT)
        for k in range(5):                                                  # 柱脚黄黑带
            add('Post', box((x, .30 + k * .13, z), (.1345, .13, .1445)), 0xc4932f if k % 2 == 0 else 0x2f3336, mt.PAINT)
        for s in (-1, 1):
            add('Post', beam((x + s * .055, 1.86, z + .02), (x + s * .52, 2.11, z + .02), .032, .032), DEEP, mt.PAINT)
        add('Post', box((x, 2.40, -.23), (1.70, .61, .085)), DEEP, mt.PAINT)
        for y in (2.40 - .297, 2.40 + .297):
            add('Post', box((x, y, -.23), (1.73, .040, .118)), INK, mt.IRON)
        for s in (-1, 1):
            add('Post', box((x + s * .847, 2.40, -.23), (.040, .634, .118)), INK, mt.IRON)
            for y in (2.125, 2.675):
                for q in (-.60, 0, .60):
                    add('Post', stud((x + s * .0 + q, y, -.171), (0, 0, 1), .011, .007, 6), BRASS, mt.STEEL)
        self.sign('Signs', V(x, 2.40, -.1845), np.eye(3), 1.655, .555, 'board')
        self.sign('Signs', V(x, 2.40, -.2755), rot(np.pi), 1.655, .555, 'board')
        for s in (-1, 1):                                                   # 牌顶的压条：镜头从上往下看，檐子不能伸出来挡字
            add('Post', box((x, 2.732, -.23 + s * .030), (1.78, .012, .066), rot(0, s * .42)), JADE, mt.PAINT)
        # 鹅颈灯：从牌顶弯到牌面前头，灯罩朝下
        pts = [V(x, 2.70, -.25), V(x, 2.90, -.25), V(x, 2.985, -.205), V(x, 3.015, -.12), V(x, 3.010, -.02), V(x, 2.985, .035)]
        for a, b in zip(pts[:-1], pts[1:]):
            add('Post', cyl(a, b, .015, .015, 8, False), INK, mt.IRON)
        for p in pts[1:-1]:
            add('Post', turned(p - V(0, .0148, 0), [(0, .002), (.006, .0135), (.0148, .0155), (.0236, .0135), (.0296, .002)], n=8), INK, mt.IRON)
        k = V(x, 2.985, .045)
        down = np.array([0, -.94, .34])
        add('Post', turned(k, [(-.030, .018), (.0, .034), (.030, .040), (.052, .070), (.105, .150), (.118, .158)], down, 18, False), JADE, mt.PAINT)
        add('Post', turned(k, [(-.004, .006), (.102, .144), (.116, .155)], down, 18, False)[:, [0, 2, 1]], CREAM, mt.PAINT)      # 灯罩里子
        add('Lamp', turned(k + down * .040, [(0, .020), (.020, .046), (.050, .052), (.072, .036), (.080, .010)], down, 14), 0xffe2b0, mt.PLAIN, 'lamp')

    # ------------------------------------------------------------ 接驳车
    def van(self):
        add, r = self.add, self.r
        X, Z = 3., -2.15
        side = lambda s, lo, hi, *a, **k: soft((min(X + s * lo[0], X + s * hi[0]), lo[1], lo[2]), (max(X + s * lo[0], X + s * hi[0]), hi[1], hi[2]), *a, **k)
        # 车架、工具箱、油箱
        for s in (-1, 1):
            add('Van', box((X + s * .46, .63, Z), (.12, .22, 4.05)), DARK, mt.IRON)
        for z in (-3.52, -.86):
            add('Van', cyl((X - 1.0, .49, z), (X + 1.0, .49, z), .065, .065, 10), DARK, mt.IRON)
            add('Van', turned((X, .49, z), [(-.17, .07), (-.09, .17), (.09, .17), (.17, .07)], (1, 0, 0), 12), DARK, mt.IRON)
        add('Van', box((X, .64, Z + .02), (1.86, .24, 3.98)), 0x1d2323, mt.IRON)
        add('Van', side(-1, (.90, .44, -2.90), (1.19, .79, -1.45), .02), DEEP, mt.PAINT)                 # 左侧工具箱
        add('Van', box((X - 1.192, .72, -2.175), (.008, .010, 1.41)), DARK, mt.PLAIN)
        for z in (-2.62, -1.73):
            add('Van', box((X - 1.199, .70, z), (.018, .075, .055)), STEEL, mt.STEEL)
        add('Van', turned((X + .985, .62, -2.93), [(0, .165), (.025, .200), (1.475, .200), (1.50, .165)], (0, 0, 1), 22), DEEP, mt.PAINT)      # 右侧油箱
        for z in (-2.62, -1.74):
            add('Van', turned((X + .985, .62, z - .03), [(0, .204), (.06, .204)], (0, 0, 1), 22), IRON, mt.IRON)
        add('Van', cyl((X + 1.02, .80, -2.30), (X + 1.06, .865, -2.30), .045, .045, 12), STEEL, mt.STEEL)
        # 轮子：胎侧正中是平的（碰撞盒按 ±.145 对），轮辋和螺母在车体那一件上
        for s in (-1, 1):
            for z in (-3.52, -.86):
                c = V(X + s * 1.13, .49, z)
                add('Mesh_1', turned(c, [(-.145, .400), (-.118, .432), (-.095, .445), (.095, .445), (.118, .432), (.145, .400)], (1, 0, 0), 26), RUBBER, mt.RUBBER)
                for k in range(26):                                         # 胎肩花纹块
                    a = (k + .5) * 6.2832 / 26
                    for q in (-1, 1):
                        add('Mesh_1', box(c + V(q * .098, np.sin(a) * .438, np.cos(a) * .438), (.060, .030, .062), rot(0, -a + np.pi / 2)), 0x2a2f2e, mt.RUBBER)
                o = V(s, 0, 0)
                add('Van', turned(c + o * .1455, [(0, .275), (.012, .275), (.020, .262), (.014, .215), (.026, .195), (.040, .120), (.052, .112), (.056, .0)], o, 24), CREAM, mt.PAINT)
                add('Van', turned(c + o * .19, [(0, .080), (.030, .074), (.042, .040)], o, 14), IRON, mt.IRON)
                for k in range(6):
                    a = k * 6.2832 / 6 + .3
                    add('Van', stud(c + o * .172 + V(0, np.sin(a) * .148, np.cos(a) * .148), o, .019, .018, 6), 0x7b776c, mt.STEEL)
                    add('Van', stud(c + o * .1605 + V(0, np.sin(a + .52) * .222, np.cos(a + .52) * .222), o, .024, .002, 8), DARK, mt.PLAIN)
        # 轮拱
        for s in (-1, 1):
            x0, x1 = sorted((X + s * .955, X + s * 1.305))
            add('Van', arch(x0, x1, .47, -3.52, .520, -.25, np.pi + .12, .030, 16), DEEP, mt.PAINT)
            add('Van', arch(x0, x1, .47, -.86, .520, -.05, np.pi + .05, .026, 14), INK, mt.IRON)
            add('Van', box((X + s * 1.10, .43, -.275), (.36, .40, .014)), RUBBER, mt.RUBBER)                 # 挡泥板
        # 驾驶室：下半截
        add('Van', soft((X - 1.16, .665, -4.22), (X + 1.16, 1.90, -3.04), .055, .035, .045), JADE, mt.PAINT)
        for s in (-1, 1):
            fx = X + s * 1.1605
            for z in (-4.09, -3.17):                                        # 车门缝、脚踏板、把手、合页
                add('Van', box((fx, 1.33, z), (.006, 1.06, .012)), DARK, mt.PLAIN)
            add('Van', box((fx, .80, -3.63), (.006, .012, .92)), DARK, mt.PLAIN)
            add('Van', box((fx, 1.605, -3.63), (.010, .075, 1.06)), CREAM, mt.PAINT)                          # 奶油色腰线
            add('Van', box((fx + s * .028, 1.50, -3.28), (.020, .026, .150)), STEEL, mt.STEEL)
            for z in (-3.34, -3.22):
                add('Van', box((fx + s * .012, 1.50, z), (.034, .034, .022)), IRON, mt.IRON)
            for y in (1.02, 1.42, 1.74):
                add('Van', cyl((fx + s * .008, y - .045, -4.09), (fx + s * .008, y + .045, -4.09), .013, .013, 8), IRON, mt.IRON)
        # 上半截：玻璃做成往里收的整块，窗柱压在棱上
        lo, hi = 1.88, 2.335
        A = [V(X - 1.105, lo, -4.165), V(X + 1.105, lo, -4.165), V(X + 1.105, lo, -3.085), V(X - 1.105, lo, -3.085)]
        B = [V(X - 1.045, hi, -4.045), V(X + 1.045, hi, -4.045), V(X + 1.045, hi, -3.135), V(X - 1.045, hi, -3.135)]
        add('Van', loft([A, B]), GLASS, mt.GLASS)
        for a, b in zip(A, B):
            add('Van', beam(a, b, .085, .085), JADE, mt.PAINT)
        for i in range(4):
            j = (i + 1) % 4
            for P, w in ((A, .060), (B, .050)):
                add('Van', beam(P[i], P[j], .055, w), JADE, mt.PAINT)
        mid = lambda i, j, t=.5: (A[i] + (A[j] - A[i]) * t, B[i] + (B[j] - B[i]) * t)
        for i, j, t in ((0, 1, .5), (1, 2, .30), (3, 0, .70), (2, 3, .5)):    # 前风挡中柱、车门三角窗、后窗中柱
            add('Van', beam(*mid(i, j, t), .040, .034), JADE, mt.PAINT)
        for s in (-1, 1):                                                   # 雨刮
            add('Van', beam((X + s * .18, 1.925, -4.172), (X + s * .62, 2.165, -4.108), .014, .012), DARK, mt.RUBBER)
            add('Van', stud((X + s * .18, 1.915, -4.172), (0, .2, -1), .022, .020, 8), IRON, mt.IRON)
        for y in (2.02, 2.17):                                              # 后窗护栏
            add('Van', cyl((X - .98, y, -3.060), (X + .98, y, -3.060), .013, .013, 8), IRON, mt.IRON)
        # 车顶：两色，奶油色大顶上刷着车号
        roof = [octagon(X - 1.215 + d, X + 1.215 - d, -4.24 + d, -3.02 - d, y, .09 + q) for y, d, q in ((2.315, .015, 0), (2.345, 0, 0), (2.400, 0, 0), (2.450, .045, .02), (2.485, .150, .05))]
        add('Van', loft(roof), CREAM, mt.PAINT)
        add('Van', loft([octagon(X - 1.225, X + 1.225, -4.25, -3.01, 2.338, .09), octagon(X - 1.225, X + 1.225, -4.25, -3.01, 2.360, .09)]), DEEP, mt.PAINT)
        for x in (-.72, .72):
            add('Van', soft((X + x - .022, 2.470, -4.02), (X + x + .022, 2.497, -3.24), .008), 0xcdbb90, mt.PAINT)
        add('Van', self._number(X, 2.4855, -3.63), DEEP, mt.PAINT)
        for x in (-.62, 0., .62):                                           # 顶前沿三盏示廓灯
            add('Van', turned((X + x, 2.462, -4.135), [(0, .042), (.022, .040), (.036, .020)], (0, 1, -.35), 12), 0xc98a2f, mt.GLASS)
            add('Van', turned((X + x, 2.455, -4.135), [(0, .050), (.008, .048)], (0, 1, -.35), 12), IRON, mt.IRON)
        # 后视镜
        for s in (-1, 1):
            p = V(X + s * 1.12, 2.24, -4.08)
            q = V(X + s * 1.33, 2.22, -4.12)
            add('Van', cyl(p, q, .010, .010, 6), IRON, mt.IRON)
            add('Van', cyl(q, q + V(0, -.34, 0), .010, .010, 6), IRON, mt.IRON)
            add('Van', cyl(q + V(0, -.34, 0), V(X + s * 1.13, 1.86, -4.10), .010, .010, 6), IRON, mt.IRON)
            add('Van', soft((q[0] - .062, 1.935, -4.152), (q[0] + .062, 2.165, -4.118), .012, .008), INK, mt.IRON)
            add('Van', box((q[0], 2.05, -4.1155), (.104, .206, .004)), 0x7f9695, mt.GLASS)
        # 引擎盖：中间一道脊，两侧百叶
        prof = lambda w, h: [(-w, 1.09), (-w, h - .20), (-w * .93, h - .085), (-w * .72, h - .020), (-.05, h), (.05, h), (w * .72, h - .020), (w * .93, h - .085), (w, h - .20), (w, 1.09)]
        rings = [[(X + x, y, z) for x, y in prof(w, h)] for z, w, h in ((-4.795, 1.095, 1.735), (-4.760, 1.125, 1.765), (-4.36, 1.140, 1.795), (-3.93, 1.145, 1.815))]
        add('Van', loft(rings, V(X, 1.40, -4.37)), JADE, mt.PAINT)
        add('Van', beam((X, 1.772, -4.79), (X, 1.822, -3.98), .030, .022), STEEL, mt.STEEL)
        add('Van', turned((X, 1.775, -4.80), [(-.02, .010), (.02, .028), (.075, .018), (.13, .004)], (0, .45, 1), 10), BRASS, mt.STEEL)
        for s in (-1, 1):
            for k in range(6):
                add('Van', box((X + s * 1.139, 1.40, -4.66 + k * .105), (.014, .260, .040), rot(s * .30)), DEEP, mt.PAINT)
                add('Van', box((X + s * 1.134, 1.40, -4.632 + k * .105), (.012, .250, .020)), DARK, mt.PLAIN)
            add('Van', box((X + s * 1.139, 1.605, -4.36), (.012, .075, .84)), CREAM, mt.PAINT)
            for k in range(4):                                              # 盖面散热口
                add('Van', box((X + s * .46, 1.801, -4.50 + k * .085), (.42, .010, .034), rot(0, 0, -s * .028)), DARK, mt.PLAIN)
            add('Van', box((X + s * .93, 1.755, -4.14), (.05, .06, .12)), STEEL, mt.STEEL)
        add('Van', box((X, 1.36, -4.803), (1.34, .53, .012)), DARK, mt.PLAIN)                                # 水箱格栅
        for y in (1.095, 1.625):
            add('Van', box((X, y, -4.815), (1.42, .045, .040)), CREAM, mt.PAINT)
        for s in (-1, 1):
            add('Van', box((X + s * .69, 1.36, -4.815), (.045, .575, .040)), CREAM, mt.PAINT)
        for k in range(11):
            add('Van', box((X - .59 + k * .118, 1.36, -4.814), (.030, .52, .026)), STEEL, mt.STEEL)
        for s in (-1, 1):                                                   # 大灯
            c = V(X + s * .905, 1.235, -4.80)
            add('Van', turned(c, [(0, .150), (.07, .158), (.095, .150)], (0, 0, -1), 20), JADE, mt.PAINT)
            add('Van', turned(c + V(0, 0, -.092), [(0, .152), (.022, .150), (.026, .128)], (0, 0, -1), 20), STEEL, mt.STEEL)
            add('Van', turned(c + V(0, 0, -.095), [(0, .128), (.018, .110), (.030, .060)], (0, 0, -1), 18), 0xb9c4bd, mt.GLASS)
        # 前保险杠、牌照
        add('Van', soft((X - 1.245, .79, -4.905), (X + 1.245, .97, -4.76), .03, .02), IRON, mt.IRON)
        for s in (-1, 1):
            add('Van', soft((X + s * .52 - .05, .74, -4.955), (X + s * .52 + .05, 1.03, -4.88), .02, .015), RUBBER, mt.RUBBER)
            add('Van', box((X + s * .80, .80, -4.62), (.10, .12, .30)), DARK, mt.IRON)
        self.sign('Signs', V(X, .88, -4.909), rot(np.pi), .44, .1375, 'reg')
        # 车斗：钢梁、木地板、栏板
        add('Van', box((X, .945, -1.86), (2.37, .18, 3.05)), INK, mt.IRON)
        for s in (-1, 1):
            add('Van', box((X + s * 1.175, 1.075, -1.86), (.050, .150, 3.07)), DEEP, mt.PAINT)
        self.plank('Van', (X - 1.15, 1.085, -3.38), (X + 1.15, 1.145, -.335), OAK, 2, 11, .014, mt.TIMBER, .005, .09)
        posts = np.linspace(-3.20, -.46, 5)
        for s in (-1, 1):
            c = X + s * 1.075
            for z in posts:
                add('Van', soft((c - .070, 1.10, z - .040), (c + .070, 1.975, z + .040), .010), DEEP, mt.PAINT)
                add('Van', stud((c + s * .070, 1.22, z), (s, 0, 0), .015, .010, 6), STEEL, mt.STEEL)
                add('Van', stud((c + s * .070, 1.86, z), (s, 0, 0), .015, .010, 6), STEEL, mt.STEEL)
            for k in range(3):
                y = 1.178 + k * .258
                add('Van', soft((c - .034, y, -3.27), (c + .034, y + .246, -.39), .008), shade(JADE, r, .05), mt.BOARD)
            add('Van', soft((c - .060, 1.945, -3.28), (c + .060, 1.985, -.38), .010), CREAM, mt.PAINT)
            for z in (posts[:-1] + posts[1:]) / 2:                          # 拴绳的钩
                add('Van', turned((c + s * .036, 1.155, z), [(0, .010), (.050, .010), (.055, .022), (.070, .020)], (s, 0, 0), 8), STEEL, mt.STEEL)
        add('Van', box((X, 1.56, -3.035), (2.05, .82, .030)), DEEP, mt.PAINT)                                # 前挡板和护窗栏
        for x in np.linspace(-.95, .95, 9):
            add('Van', cyl((X + x, 1.95, -2.985), (X + x, 2.36, -2.985), .013, .013, 7), IRON, mt.IRON)
        add('Van', cyl((X - 1.02, 2.36, -2.985), (X + 1.02, 2.36, -2.985), .018, .018, 8), IRON, mt.IRON)
        for s in (-1, 1):
            add('Van', cyl((X + s * 1.02, 1.15, -2.985), (X + s * 1.02, 2.36, -2.985), .018, .018, 8), IRON, mt.IRON)
            face = V(X + s * 1.157, 1.585, -1.83)                           # 栏板外侧的字牌
            add('Van', box(face - V(s * .006, 0, 0), (.010, .445, 1.69)), INK, mt.IRON)
            self.sign('Signs', face + V(s * .001, 0, 0), rot(s * np.pi / 2), 1.65, .42, 'cargo')
        # 放平的尾板：四条木板、三道铁带、合页，两根链子吊着
        R = rot(0, .15)
        at = lambda x, y, z: V(X, 1.07, .07) + R @ V(x, y, z)
        for k in range(4):
            add('Van', loft([p @ R.T + V(X, 1.07, .07) for p in (octagon(-1.17, 1.17, -.56 + k * .282, -.56 + k * .282 + .272, y, .006) for y in (-.012, .068))]), shade(SEPIA, r, .07), mt.TIMBER)
        add('Van', box(at(0, -.040, 0), (2.30, .060, 1.10), R), INK, mt.IRON)
        for x in (-.785, 0., .785):
            add('Van', box(at(x, .072, .0), (.070, .012, 1.12), R), IRON, mt.IRON)
            add('Van', cyl(at(x - .07, .070, -.565), at(x + .07, .070, -.565), .024, .024, 10), IRON, mt.IRON)
            for z in (-.38, -.10, .18, .46):
                add('Van', stud(at(x, .078, z), R @ V(0, 1, 0), .015, .010, 6), 0x7b776c, mt.STEEL)
        for s in (-1, 1):
            a, b = V(X + s * 1.04, 1.79, -.44), V(X + s * 1.04, .995, .575)
            n = 17
            d = (b - a) / np.linalg.norm(b - a)
            for k in range(n):
                p = a + (b - a) * (k + .5) / n - V(0, .05 * np.sin((k + .5) / n * np.pi), 0)
                w = (.040, .014) if k % 2 else (.014, .040)
                add('Van', beam(p - d * .046, p + d * .046, *w), 0x6d746e, mt.STEEL)
        add('Van', soft((X - 1.22, .865, .625), (X + 1.22, 1.035, .755), .02), CREAM, mt.PAINT)
        for k in range(9):                                                  # 后杠红白斜纹
            x = -1.08 + k * .27
            q = [(x - .10, .868), (x + .035, .868), (x + .10, 1.018), (x - .035, 1.018)]
            add('Van', outward(quads([(X + u, v, z) for z in (.750, .7585) for u, v in q], [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (3, 7, 6, 2), (0, 4, 7, 3), (1, 2, 6, 5)])), RED, mt.PAINT)
        for s in (-1, 1):
            add('Van', box((X + s * .72, .92, .40), (.09, .10, .50)), DARK, mt.IRON)
            add('Van', turned((X + s * 1.12, .95, .752), [(0, .052), (.020, .050), (.032, .030)], (0, 0, 1), 14), 0x8f2a20, mt.GLASS)
        for s in (-1, 1):                                                   # 后轮塞着轮挡
            for z, q in ((-1.345, 1), (-.375, -1)):
                p = [(-.10, 0), (.10, 0), (.10, .025), (-.10, .115)] if q < 0 else [(-.10, 0), (.10, 0), (.10, .115), (-.10, .025)]
                T = [(X + s * 1.13 + x, y, z + u) for x in (-.11, .11) for u, y in p]
                add('Van', outward(quads(T, [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (3, 2, 6, 7), (0, 3, 7, 4), (1, 5, 6, 2)])), 0xc4932f, mt.PAINT)
        # 排气管：贴着驾驶室后角往上
        e = V(X + .93, 0, -2.925)
        add('Van', cyl(e + V(0, 1.15, 0), e + V(0, 2.50, 0), .040, .040, 12), 0x5a5550, mt.RUST)
        add('Van', turned(e + V(0, 1.45, 0), [(0, .046), (.015, .070), (.62, .070), (.635, .046)], n=14), STEEL, mt.IRON)
        for k in range(9):
            for a in range(5):
                q = V(np.cos(a * 1.2566), 0, np.sin(a * 1.2566))
                add('Van', stud(e + V(0, 1.52 + k * .058, 0) + q * .0675, q, .012, .003, 5), DARK, mt.PLAIN)
        add('Van', cyl(e + V(0, 2.49, 0), e + V(.045, 2.57, .02), .042, .046, 12), 0x4a4642, mt.RUST)

    @staticmethod
    def _number(x, y, z):
        """车顶刷的「02」：读的方向和站牌一致——从桌子那边看过去是正的。"""
        T = _digits('02', -.165, 0., 0., .52, .26, .070, .006)
        T = T.copy()
        T[:, :, [0, 2]] *= -1
        return T + V(x, y, z)

    # ------------------------------------------------------------ 车上的货
    def cargo(self):
        add, r = self.add, self.r
        # 大木箱
        lo, hi = V(2.67, 1.150, -2.35), V(3.87, 1.665, -1.17)
        c = (lo + hi) / 2
        add('Van', box(c, hi - lo - .07), 0x4d3d2d, mt.TIMBER)
        for s in (-1, 1):
            self._boards((lo[0] + .0, lo[1], c[2] + s * (.59 - .0175)), (hi[0], hi[1] - .03, .035), 0, 3)
            self._boards((c[0] + s * (.60 - .0175), lo[1], lo[2] + .036), (.035, hi[1] - .03, hi[2] - .036), 2, 3)
            for q in (-1, 1):
                add('Van', box((c[0] + s * .53, c[1] - .015, c[2] + q * .602), (.10, hi[1] - lo[1] - .03, .024)), shade(0x8c6c48, r, .05), mt.TIMBER)
                add('Van', box((c[0] + s * .612, c[1] - .015, c[2] + q * .52), (.024, hi[1] - lo[1] - .03, .10)), shade(0x8c6c48, r, .05), mt.TIMBER)
        self.plank('Van', (lo[0] - .012, hi[1] - .032, lo[2] - .012), (hi[0] + .012, hi[1], hi[2] + .012), 0xa88457, 0, 6, .012, mt.TIMBER, .005, .08)
        for x in (-.38, .38):                                               # 两道打包铁皮
            add('Van', box((c[0] + x, hi[1] + .003, c[2]), (.045, .008, 1.215)), 0x5b625c, mt.IRON)
            for s in (-1, 1):
                add('Van', box((c[0] + x, c[1], c[2] + s * .608), (.045, hi[1] - lo[1], .008)), 0x5b625c, mt.IRON)
        self.sign('Signs', V(c[0] - .02, hi[1] + .0085, c[2]), rot(0, -np.pi / 2), .60, .26, 'crate')
        # 麻袋
        for x, y, z, w, h, d, yaw in ((2.32, 1.150, -2.72, .56, .34, .40, .2), (2.34, 1.150, -2.22, .50, .30, .38, -.35), (2.31, 1.455, -2.49, .52, .30, .40, .55)):
            n = 14
            t = np.arange(n) * 6.2832 / n
            rings = []
            for v, k in ((0, .60), (.10, .88), (.35, 1.), (.68, .97), (.90, .74), (1., .30)):
                e = np.sign(np.cos(t)) * np.abs(np.cos(t)) ** .72, np.sign(np.sin(t)) * np.abs(np.sin(t)) ** .72
                rings.append(np.stack([e[0] * w / 2 * k * (1 + .05 * np.sin(3 * t + v * 5)), np.full(n, v * h) + .012 * np.sin(2 * t + yaw * 9), e[1] * d / 2 * k], 1) @ rot(yaw).T + V(x, y, z))
            add('Van', loft(rings), shade(0xa08a64, r, .06), mt.CLOTH)
            p = V(x, y + h * .5, z) + rot(yaw) @ V(w * .50, 0, 0)
            add('Van', turned(p, [(0, .070), (.030, .042), (.055, .034), (.090, .062)], rot(yaw) @ V(1, .1, 0), 9), 0x8a7550, mt.CLOTH)
            add('Van', turned(p + rot(yaw) @ V(.036, 0, 0), [(0, .046), (.016, .046)], rot(yaw) @ V(1, .1, 0), 9), 0x5c4a34, mt.CLOTH)
        # 乘客的两只箱子
        for lo2, hi2, yaw, tone in (((2.06, 1.150, -1.62), (2.52, 1.330, -.96), .0, 0x7a4a33), ((2.10, 1.336, -1.52), (2.48, 1.490, -.98), .16, 0x56685c)):
            lo2, hi2 = np.array(lo2), np.array(hi2)
            m, R = (lo2 + hi2) / 2, rot(yaw)
            q = (hi2 - lo2) / 2
            put = lambda T: (T @ R.T) + m
            add('Van', put(soft(-q, q, .020, .015)), tone, mt.CLOTH)
            for z in (-.6, .6):
                add('Van', put(box((0, 0, z * q[2]), (q[0] * 2 + .010, q[1] * 2 + .008, .034))), 0x4a3526, mt.CLOTH)
            for a in (-1, 1):
                for b in (-1, 1):
                    add('Van', put(box((a * (q[0] - .022), 0, b * (q[2] - .022)), (.052, q[1] * 2 + .010, .052))), 0x9a7a44, mt.IRON)
            add('Van', put(box((q[0] + .018, 0, 0), (.018, .022, .15))), 0x4a3526, mt.CLOTH)
            for z in (-.075, .075):
                add('Van', put(box((q[0] + .009, 0, z), (.026, .026, .016))), BRASS, mt.STEEL)
        # 奶桶和一盘缆绳
        c = V(3.72, 1.146, -2.72)
        add('Van', turned(c, [(0, .165), (.015, .178), (.33, .178), (.41, .115), (.47, .108), (.475, .128), (.500, .128)], n=20), 0x8f9994, mt.ZINC)
        add('Van', turned(c + V(0, .500, 0), [(0, .132), (.028, .130), (.044, .080), (.060, .040), (.075, .036)], n=18), 0x7d8782, mt.ZINC)
        for s in (-1, 1):
            add('Van', beam(c + V(s * .150, .38, -.035), c + V(s * .205, .34, -.035), .016, .016), STEEL, mt.STEEL)
            add('Van', beam(c + V(s * .150, .38, .035), c + V(s * .205, .34, .035), .016, .016), STEEL, mt.STEEL)
            add('Van', beam(c + V(s * .205, .34, -.042), c + V(s * .205, .34, .042), .016, .016), STEEL, mt.STEEL)
        c = V(3.30, 1.150, -.74)
        for k in range(4):
            for q, (rad, n) in enumerate(((.215, 22), (.165, 18))):
                if q and k == 3:
                    continue
                t = np.arange(n + 1) * 6.2832 / n
                p = np.stack([np.cos(t) * rad * (1 - .02 * k), np.full(n + 1, .024 + k * .043), np.sin(t) * rad * (1 - .02 * k)], 1) + c + V(.012 * np.sin(k * 2.1), 0, .012 * np.cos(k * 1.7))
                for a, b in zip(p[:-1], p[1:]):
                    add('Van', cyl(a, b, .0235, .0235, 6, False), 0xb39a68, mt.CLOTH)
        # 压货的绳子：从右边的钩翻过木箱
        for z in (-2.05, -1.48):
            p = [V(4.075 - .045, 1.985, z), V(3.89, 1.72, z), V(3.80, 1.678, z), V(3.27, 1.690, z - .02), V(2.72, 1.678, z), V(2.655, 1.64, z), V(2.640, 1.17, z)]
            for a, b in zip(p[:-1], p[1:]):
                add('Van', cyl(a, b, .012, .012, 6), 0xb39a68, mt.CLOTH)

    def _boards(self, a, b, along, n):
        """木箱一面的横板：a 起点，b 里两个数是终点坐标、一个是板厚。"""
        r = self.r
        if along == 0:
            (x0, y0, zc), (x1, y1, th) = a, b
            for k in range(n):
                h = (y1 - y0) / n
                self.add('Van', soft((x0 + .012, y0 + h * k + .005, zc - th / 2), (x1 - .012, y0 + h * (k + 1) - .005, zc + th / 2), .004), shade(0xa07c52, r, .08), mt.TIMBER)
        else:
            (xc, y0, z0), (th, y1, z1) = a, b
            for k in range(n):
                h = (y1 - y0) / n
                self.add('Van', soft((xc - th / 2, y0 + h * k + .005, z0), (xc + th / 2, y0 + h * (k + 1) - .005, z1), .004), shade(0xa07c52, r, .08), mt.TIMBER)


# ---------------------------------------------------------------- 牌面
def sheet():
    r = np.random.default_rng(31)
    im = Image.new('RGB', SHEETS, (92, 84, 70))
    d = ImageDraw.Draw(im)
    for name, (x, y, w, h, bg, fg, cn, en) in CELLS.items():
        ink = signs.rgb(fg)
        d.rectangle([x, y, x + w - 1, y + h - 1], fill=signs.rgb(bg) if bg else (166, 130, 86))
        m = max(4, int(h * .05))
        if name != 'crate':
            d.rectangle([x + m, y + m, x + w - 1 - m, y + h - 1 - m], outline=ink, width=max(2, int(h * .018)))
        big = .60 if name == 'reg' else .46
        s = int(h * big)
        while True:
            f = ImageFont.truetype(signs.CN, s)
            b = d.textbbox((0, 0), cn, font=f)
            if b[2] - b[0] < w * .84:
                break
            s -= 2
        d.text((x + w / 2 - (b[0] + b[2]) / 2, y + h * (.5 if not en else .40) - (b[1] + b[3]) / 2), cn, font=f, fill=ink)
        if en:
            s = int(h * .145)
            while True:
                g = ImageFont.truetype(signs.EN, s)
                b = d.textbbox((0, 0), en, font=g)
                if b[2] - b[0] < w * .86:
                    break
                s -= 1
            d.text((x + w / 2 - (b[0] + b[2]) / 2, y + h * .775 - (b[1] + b[3]) / 2), en, font=g, fill=ink)
        if name == 'ticket':                                                # 齿孔线、已经剪过的四个小洞
            for k in range(int(h * .12), int(h * .90), 9):
                d.line([x + w * .83, y + k, x + w * .83, y + k + 4], fill=ink, width=2)
            for k in range(4):
                px, py = x + w * (.10 + k * .055), y + h * .20
                d.ellipse([px - 5, py - 5, px + 5, py + 5], fill=(60, 44, 34))
    a = np.asarray(im, 'f4') / 255
    noise = lambda n: np.asarray(Image.fromarray((r.random((n * 3 // 4, n)) * 255).astype('u1')).resize(SHEETS, Image.BICUBIC), 'f4') / 255
    big, fine = noise(48), noise(300)
    edge = np.zeros(SHEETS[::-1], 'f4')
    quiet = np.ones(SHEETS[::-1], 'f4')
    for name, (x, y, w, h, *_) in CELLS.items():
        yy, xx = np.mgrid[0:h, 0:w]
        edge[y:y + h, x:x + w] = np.clip(1 - np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy)) / 16., 0, 1)
        quiet[y:y + h, x:x + w] = {'ticket': 0., 'crate': 0., 'plate': .3}.get(name, 1.)
    chip = np.clip((big * .55 + fine * .45 + edge * .26 - .79) * 9, 0, 1) * quiet
    run = chip.copy()
    for _ in range(22):
        run = np.maximum(run, np.roll(run, 1, 0) * .94)
    rust = np.array([.33, .17, .09], 'f4')
    a = a * (.90 + .16 * big[..., None])
    a = a + (rust * 1.3 - a) * (run * .30)[..., None]
    a = a + (rust * (.7 + .6 * fine[..., None]) - a) * chip[..., None]
    x, y, w, h = CELLS['crate'][:4]                                         # 木板上的漏印字：底色让给木头的亮度，字磨掉一半
    grain = cv2.GaussianBlur(r.random((h, w)).astype('f4'), (0, 0), sigmaX=22, sigmaY=.8)
    grain = (grain - grain.mean()) / grain.std()
    a[y:y + h, x:x + w] *= (1 + .10 * grain)[..., None]
    return np.rint(np.clip(a, 0, 1) * 255).astype('u1')


def _small_detail(out, raw, size=512):
    """小包自带一份缩小的细节层：剪票处只有几米见方，一厘米一个像素够用，体积是站场那份的四分之一。"""
    with open(out / 'ls_detail.tex', 'wb') as f:
        for name in dt.LAYERS:
            levels = _mips(np.load(raw / ('detail_%s.npy' % name)), False)
            while levels[0].shape[0] > size:
                levels = levels[1:]
            for m in levels:
                f.write(_blocks(m, 'BC7'))
    return dict(name='ls_detail', w=size, h=size, depth=len(dt.LAYERS), fmt='BC7', mips=len(levels), srgb=False, dim='array', wrap='repeat', aniso=2)


def pieces(parts, textures):
    """按「件名、材质」归好堆的形体 → 棱边分析要的物件表。textures：带贴图的材质名 → 贴图名。"""
    plain = dict(floats={}, colors={}, tex={}, st={})
    items = []
    for k, ((name, mat), group) in enumerate(parts.items()):
        P = np.concatenate([p[0] for p in group])
        code = np.concatenate([p[1] for p in group])
        rgb = np.stack([(code >> 16) & 255, (code >> 8) & 255, code & 255], 1) / 255.
        items.append(dict(node=name, rec=k, mat='kit:' + mat, info=plain, tex=textures.get(mat), P=P, T=np.concatenate([p[3] for p in group]),
                          lin=np.repeat(am.s2l(rgb)[:, None], 3, 1), alpha=np.ones((len(P), 3)), code=code, cls=np.concatenate([p[2] for p in group]), vehicle=True, matrix=np.eye(4)))
    return items


def stream(S):
    b = np.zeros(len(S['P']), SOLID)
    b['p'], b['n'], b['c'], b['t'], b['e'], b['s'] = S['P'], _i8(S['N']), np.rint(np.clip(S['C'], 0, 1) * 255), S['T'], np.clip(S['E'], -60, 60), S['S']
    return b


LAMP = V(1.43, 2.86, .09)                                                    # 灯泡底下：DeskLamp 灯位


def build(out, raw, log=print):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    s = Stand()
    s.desk()
    s.ticket()
    s.punch()
    s.post()
    s.van()
    s.cargo()
    items = pieces(s.parts, {'signs': 'lastshift_entry_signs'})
    S, I, which, _ = am.finish(items, log)
    # 自己挡自己的天光，连同脚下的地：桌底、车底、车斗角落暗下去
    floor = box((1.6, -.10, -1.9), (9., .12, 9.))
    used = np.unique(I)
    S['S'][used, 3] = oc.vertices(np.concatenate([S['P'][I].astype('f8'), floor]), S['P'][used], S['N'][used], .06)
    b = stream(S)
    w = Writer(out)
    base = dict(shader='Stand', lamp=[*map(float, LAMP), 4.2], glow=[1.9, 1.32, .74])
    w.materials.update(LS_E_Object=dict(base, tex='', emission=[0, 0, 0]), LS_E_Signs=dict(base, tex='lastshift_entry_signs', emission=[0, 0, 0]), LS_E_Lamp=dict(base, tex='', emission=[3.2, 2.35, 1.30]))
    groups = defaultdict(list)
    for k, i in enumerate(items):
        # 静止的件并成一件：官方那边一屏已经很满，少一次绘制是一次
        name = {'Desk': 'Stand', 'Post': 'Stand', 'Van': 'Stand'}.get(i['node'], i['node'])
        name = 'Signs' if i['mat'] == 'kit:signs' else name
        groups[(name, 'LS_E_Signs' if i['mat'] == 'kit:signs' else 'LS_E_Lamp' if i['mat'] == 'kit:lamp' else 'LS_E_Object')].append(k)
    for (name, mat), ks in groups.items():
        w.add('', name if name != 'Ticket' else 'Ticket stub', mat, 'solid', b, I[np.isin(which, ks)], shadow=mat != 'LS_E_Lamp')
    w.close()
    recs = [_small_detail(out, raw), texture(out, 'lastshift_entry_signs', sheet()[::-1], 'BC7', True, wrap='clamp', aniso=2)]
    lo, hi = S['P'][used].min(0), S['P'][used].max(0)
    json.dump(dict(strides=dict(solid=SOLID.itemsize), vertexBytes=w.vo, indexCount=w.io, lamp=[*map(float, LAMP)], materials=w.materials, textures=recs, meshes=w.meshes),
              open(out / 'art.json', 'w', encoding='utf-8'), ensure_ascii=False)
    log('entry: %d 件 %d 三角，包围盒 %s … %s' % (len(w.meshes), sum(m['tn'] for m in w.meshes), np.round(lo, 2).tolist(), np.round(hi, 2).tolist()))
    return w, S, I, which, items
