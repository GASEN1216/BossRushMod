# -*- coding: utf-8 -*-
"""北跨线桥：横铺枕木板的桥面、铆接大梁、花格护栏、砖砌桥台、两座砖梯。

旧桥是两块光板加两根方条：栏杆看得穿却打不透，桥头和梯子底下看着空、其实走不进去（寻路和子弹都按实心算）。
外形、护栏线、桥墩位置照旧，碰撞一件不动，只把看得见的做成和碰撞一样实。
|x| < CUT 的件挂在 BLD_bridge_Roof 下，人走到桥底整组收起；其余留在站场，收起以后各有自己的顶面，不露空心断口。坐标是 Unity 的（z 朝北）。
"""
from __future__ import annotations

import numpy as np

from . import materials as mt
from .kit import _CORNER, _QUADS, V, beam, box, cyl, frame, outward, quads, rot, shade, stud

ROOF, YARD = 'VIS_buildings/BLD_bridge/BLD_bridge_Roof/Footbridge', 'VIS_structures_instances/Footbridge'
SOUTH, NORTH, DECK, FLAT, END, CUT = 46.2, 51.8, 5.40, 29., 49., 40.85          # CUT：桥面降到 2.2 m 的地方，顶棚分组在这里断开
RED, IRON, DARK, AMBER, BRICKS, STONE, STEEL = 0x874430, 0x3a4546, 0x2e3431, 0xd8a34d, 0x85604e, 0x9a9484, 0x8d867a
WOOD = (0x7b6650, 0x86705a, 0x6d5a48, 0x907a60)
PIERS = (39.4, 29., 12.47)                                                       # 桥墩（|x|）；南北两排 z = 46.63、51.37
STAIRS = (dict(x=0., w=5.0, foot=29., lip=46.2, steps=36), dict(x=-16., w=4.6, foot=64.8, lip=51.8, steps=27))
DEPTH = .44                                                                      # 大梁总高


def height(x):
    return DECK * float(np.clip((END - abs(x)) / (END - FLAT), 0, 1))


def bar(a, b, w, h):
    """细杆：只要四个侧面，两头总是埋在别的件里。"""
    R, n = frame(a, b)
    return quads(_CORNER * (w, h, n) @ R.T + (np.asarray(a, 'f8') + b) / 2, _QUADS[2:])


def prism(poly, lo, hi, along):
    """(u, y) 平面里的凸多边形沿 along 轴（0 = x，2 = z）拉出厚度。"""
    p = np.asarray(poly, 'f8')
    A = np.zeros((len(p), 3))
    A[:, 2 - along], A[:, 1] = p[:, 0], p[:, 1]
    B = A.copy()
    A[:, along], B[:, along] = lo, hi
    j = np.roll(np.arange(len(p)), -1)
    fan = lambda Q: np.stack([np.repeat(Q[:1], len(p) - 2, 0), Q[1:-1], Q[2:]], 1)
    return outward(np.concatenate([np.stack([A, A[j], B[j]], 1), np.stack([A, B[j], B], 1), fan(A), fan(B)]))


def railing(kit, node, a, b, step=2.5):
    """a → b 一段护栏，跟着坡走：下半截铁板、上半截花格、杏黄扶手，高 1.14 m，和栏杆碰撞齐平。"""
    a, b = V(*a), V(*b)
    run = b - a
    flat = float(np.hypot(run[0], run[2]))
    n = max(1, int(round(flat / step)))
    out = V(run[2], 0, -run[0]) / flat
    at = lambda s, y, o=0.: a + run * s + V(0, y, 0) + out * o
    for y, w, h, code in ((.075, .075, .045, IRON), (.505, .055, .04, IRON), (1.045, .055, .04, IRON), (1.115, .095, .055, AMBER)):
        kit.add(node, beam(at(0, y), at(1, y), w, h), code, mt.PAINT if code == AMBER else mt.IRON)
    kit.add(node, beam(at(0, .29), at(1, .29), .016, .40), RED, mt.PAINT)
    for i in range(n + 1):
        kit.add(node, box(at(i / n, .55), (.07, 1.06, .07)), IRON, mt.IRON)
        kit.add(node, box(at(i / n, .02), (.17, .035, .17)), DARK, mt.IRON)
    m = max(2, int(round(flat / n / .36)))
    for k in range(n * m):
        s, e = k / (n * m), (k + 1) / (n * m)
        kit.add(node, bar(at(s, .52, .007), at(e, 1.03, .007), .013, .036), IRON, mt.IRON)
        kit.add(node, bar(at(s, 1.03, -.007), at(e, .52, -.007), .013, .036), IRON, mt.IRON)


def newel(kit, node, x, y, z):
    """洞口和尽头的粗端柱。"""
    kit.add(node, box((x, y + .60, z), (.156, 1.26, .156)), RED, mt.PAINT)      # 比贴着它的栏杆立柱宽出一线，两张面别叠在一起闪
    kit.add(node, box((x, y + 1.25, z), (.22, .05, .22)), DARK, mt.IRON)
    kit.add(node, box((x, y + 1.32, z), (.17, .10, .17), None, (.25, .25)), AMBER, mt.PAINT)


def hazard(kit, node, c, size, n, axis, normal, lean=.10):
    """一条黄黑斜纹：c 中心，size 长、高，沿 axis（0 = x，2 = z）排开，朝 normal 凸出一线。"""
    ln, h = size
    c = V(*c)
    u, w = V(0, 0, 0), V(*normal) * .007
    u[axis] = 1
    for i in range(n):
        s0, s1 = -ln / 2 + ln * i / n, -ln / 2 + ln * (i + 1) / n
        p = [c + u * (s + k * lean * (1 if -ln / 2 < s < ln / 2 else 0)) + V(0, k * h / 2, 0) + w * d for d in (-1, 1) for s, k in ((s0, -1), (s1, -1), (s1, 1), (s0, 1))]
        kit.add(node, outward(quads(p, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (3, 7, 6, 2), (0, 4, 7, 3), (1, 2, 6, 5)])), 0xc4932f if i % 2 else 0x33363a, mt.PAINT)


# ---------------------------------------------------------------- 桥面与大梁
def spans():
    """(节点, x0, x1)：每段坡度不变。"""
    for s in (-1, 1):
        yield YARD, *sorted((s * END, s * CUT))
        yield ROOF, *sorted((s * CUT, s * FLAT))
    yield ROOF, -FLAT, FLAT


def deck(kit, r):
    mid = (SOUTH + NORTH) / 2
    for node, x0, x1 in spans():
        y0, y1 = height(x0), height(x1)
        ln, roll = float(np.hypot(x1 - x0, y1 - y0)), float(np.arctan2(y1 - y0, x1 - x0))
        n = int(round(ln / .226))
        lift = V(-np.sin(roll), np.cos(roll), 0)
        for i in range(n):
            q = (i + .5) / n
            p = V(x0 + (x1 - x0) * q, y0 + (y1 - y0) * q, mid + r.normal(0, .012)) - lift * (.034 + abs(r.normal(0, .003)))
            old = r.random() < .035                                              # 烂了的那几块换成了花纹钢板
            kit.add(node, box(p, (ln / n - .014, .06, 5.24 + r.normal(0, .025)), rot(r.normal(0, .0022), 0, roll)), 0x606d60 if old else shade(int(r.choice(WOOD)), r, .06), mt.PLATE if old else mt.TIMBER)
        at = lambda q, d, z: V(x0 + (x1 - x0) * q, y0 + (y1 - y0) * q, z) + lift * d
        kit.add(node, box(at(.5, -.085, mid), (ln, .022, 5.26), rot(0, 0, roll)), DARK, mt.IRON)
        if roll:                                                                 # 引坡上一道道防滑条
            for i in range(1, int(ln / .90)):
                kit.add(node, box(at(i * .90 / ln, .008, mid), (.055, .022, 4.70), rot(0, 0, roll)), 0x5d4f42, mt.TIMBER)
        for z, s in ((SOUTH + .09, -1), (NORTH - .09, 1)):                       # 两侧铆接大梁
            kit.add(node, beam(at(0, -DEPTH / 2, z), at(1, -DEPTH / 2, z), .028, DEPTH - .06), RED, mt.PAINT)
            for y in (-.016, -DEPTH + .016):
                kit.add(node, beam(at(0, y, z), at(1, y, z), .24, .034), RED, mt.PAINT)
            k = max(1, int(round(ln / 1.45)))
            for i in range(k + 1):
                p = at(i / k, -DEPTH / 2, z + s * .060)
                if p[1] > .22 and not (roll == 0 and s < 0 and 21.6 < abs(p[0]) < 26.4):
                    kit.add(node, box(p, (.045, DEPTH - .07, .092), rot(0, 0, roll)), RED, mt.PAINT)
            if s < 0:                                                            # 朝南这一面看得见：腹板上下两排铆钉
                k = int(ln / .36)
                for i in range(k):
                    for y in (-.105, -DEPTH + .105):
                        p = at((i + .5) / k, y, z - .013)
                        if p[1] > .08 and not (roll == 0 and 21.6 < abs(p[0]) < 26.4):
                            kit.add(node, stud(p, V(0, 0, -1), .026, .020, 4), 0x7d3f2d, mt.PAINT)
    for s in (-1, 1):
        for z, k in ((SOUTH + .09, -1), (NORTH - .09, 1)):                       # 坡度变化处的拼接板，盖住两段大梁对不齐的角
            kit.add(ROOF, box((s * FLAT, DECK - DEPTH / 2, z + k * .020), (.66, DEPTH - .05, .022)), 0x7a3d2b, mt.PAINT)
            for y in (-DEPTH + .016, -.016):
                kit.add(ROOF, box((s * FLAT, DECK + y, z), (.16, .036, .245)), 0x7a3d2b, mt.PAINT)
        hazard(kit, ROOF, (s * 24., DECK - DEPTH / 2, SOUTH + .068), (4.6, DEPTH - .075), 14, 0, (0, 0, -1))            # 股道正上方的限界标


def rails(kit):
    """护栏避开两个梯口；洞口、断开处和尽头立端柱。"""
    s, n = SOUTH + .09, NORTH - .09
    south, north = (-2.52, 2.52), (-18.32, -13.68)
    for z, hole in ((s, south), (n, north)):
        for node, x0, x1 in spans():
            cuts = [(x0, x1)] if not x0 < hole[0] < x1 else [(x0, hole[0]), (hole[1], x1)]
            for a, b in cuts:
                railing(kit, node, (a, height(a), z), (b, height(b), z))
        for x in hole:
            newel(kit, ROOF, x, DECK, z)
        for x in (-END, END):
            newel(kit, YARD, x, 0., z)
    for x0, x1, z in ((*south, s), (*north, n)):                                 # 梯口的铁门槛
        kit.add(ROOF, box(((x0 + x1) / 2, DECK - .012, z), (x1 - x0 - .16, .030, .42)), 0x606d60, mt.PLATE)


# ---------------------------------------------------------------- 桥墩、桥台
def piers(kit):
    for px in PIERS:
        for s in (-1, 1):
            x, top = s * px, height(px) - DEPTH                                  # 大梁底
            short = top < 3.
            head = min(2.14, top - .03)                                          # 站场里留下的水泥墩顶
            for z in (46.63, 51.37):
                kit.add(YARD, box((x, (.36 + head - .11) / 2, z), (.56, head - .11 - .36, .56), None, (.94, .94)), STONE, mt.CONCRETE)
                kit.add(YARD, box((x, head - .055, z), (.68, .11, .68)), 0xa39c8a, mt.CONCRETE)
                kit.add(YARD, box((x, head + .012, z), (.46, .026, .46)), DARK, mt.IRON)
                for a in (-1, 1):
                    for b in (-1, 1):
                        kit.add(YARD, cyl((x + a * .185, head + .02, z + b * .185), (x + a * .185, head + .075, z + b * .185), .026, .026, 6), 0x5d4a3e, mt.RUST)
                if short:
                    continue
                if px == FLAT:                                                   # 紧挨着股道的四只墩：墩脚刷黄黑带
                    for k in range(4):
                        kit.add(YARD, box((x, .52 + k * .20, z), (.572 - k * .003, .20, .572 - k * .003)), 0x33363a if k % 2 else 0xc4932f, mt.PAINT)
                ln = top - .20 - head - .03
                for d, w, q in ((-.155, .34, .030), (.155, .34, .030), (0., .030, .28)):        # 工字钢柱
                    kit.add(ROOF, box((x, head + .03 + ln / 2, z + d), (w, ln, q)), IRON, mt.IRON)
                if x > 0 and px == PIERS[2] and z > 49.:                         # 这只柱子从门房屋顶穿出来：根部包一圈泛水
                    kit.add(ROOF, box((x, 3.36, z), (.64, .10, .64), None, (.86, .86)), 0x8a9490, mt.ZINC)
                kit.add(ROOF, box((x, top - .185, z), (.60, .035, .60)), DARK, mt.IRON)
                kit.add(ROOF, box((x, top - .085, z), (.86, .165, .30)), RED, mt.PAINT)
                for a in (-1, 1):                                                # 柱头两块三角牛腿
                    kit.add(ROOF, prism([(x + a * .17, top - .20), (x + a * .30, top - .20), (x + a * .17, top - .62)], z - .016, z + .016, 2), IRON, mt.IRON)
            # 两墩之间：下层横杆加交叉撑，正好是走不过去的那一截；上层随桥收起
            a, b = 46.63 + .26, 51.37 - .26
            lo, hi = .80, head - .16
            for y in (lo, hi):
                kit.add(YARD, beam((x, y, a), (x, y, b), .11, .12), IRON, mt.IRON)
            kit.add(YARD, box((x, (lo + hi) / 2, 49.), (.11, hi - lo, .12)), IRON, mt.IRON)
            for z0, z1 in ((a, 49.), (49., b)):
                for o, (y0, y1) in ((-.020, (lo, hi)), (.020, (hi, lo))):
                    kit.add(YARD, bar((x + o, y0, z0), (x + o, y1, z1), .030, .085), IRON, mt.IRON)
                kit.add(YARD, box((x, (lo + hi) / 2, (z0 + z1) / 2), (.086, .20, .20), rot(0, .785)), 0x5d4a3e, mt.RUST)
            if not short:
                kit.add(ROOF, beam((x, top - .28, a), (x, top - .28, b), .10, .11), IRON, mt.IRON)
                for o, (y0, y1) in ((-.020, (head + .24, top - .34)), (.020, (top - .34, head + .24))):
                    kit.add(ROOF, bar((x + o, y0, a), (x + o, y1, b), .030, .095), IRON, mt.IRON)


def abutments(kit):
    """引坡低的那一截：两侧砖挡墙一直砌到大梁底，朝里一堵正面墙，墙顶一道限高梁。"""
    slope = DECK / (END - FLAT)
    foot = END - (DEPTH + .01) / slope                                           # 大梁底落到地面的地方
    for s in (-1, 1):
        face, top = s * CUT, height(CUT) - DEPTH - .01
        for z, k in ((SOUTH + .18, -1), (NORTH - .18, 1)):
            kit.add(YARD, prism([(face, -.05), (s * foot, -.05), (s * foot, .0), (face, top)], z - .14, z + .14, 2), BRICKS, mt.BRICK)
            e = END - (DEPTH + .01 + .30) / slope
            kit.add(YARD, prism([(face, -.05), (s * e, -.05), (s * e, .30), (face, .30)], *sorted((z + k * .10, z + k * .185)), 2), STONE, mt.CONCRETE)                 # 勒脚
            for x in (CUT + .22, CUT + 2.6):                                     # 壁柱
                h = height(x + .23) - DEPTH - .02
                kit.add(YARD, box((s * x, h / 2, z + k * .11), (.46, h, .16)), BRICKS, mt.BRICK)
        mid = (SOUTH + NORTH) / 2
        kit.add(YARD, box((s * (CUT + .15), top / 2, mid), (.30, top + .02, NORTH - SOUTH - .10)), BRICKS, mt.BRICK)
        kit.add(YARD, box((s * (CUT + .13), .16, mid), (.36, .34, NORTH - SOUTH - .06)), STONE, mt.CONCRETE)
        kit.add(YARD, box((s * (CUT + .14), top - .05, mid), (.36, .14, NORTH - SOUTH - .06)), 0xa39c8a, mt.CONCRETE)
        for q in (-1.6, 0., 1.6):                                                # 泄水孔
            kit.add(YARD, box((s * (CUT - .035), .62, mid + q), (.05, .10, .14)), DARK, mt.IRON)
        kit.add(YARD, box((s * (CUT + .055), height(CUT) - .235, mid), (.11, DEPTH - .06, NORTH - SOUTH - .02)), RED, mt.PAINT)
        hazard(kit, YARD, (s * (CUT - .006), height(CUT) - .235, mid), (NORTH - SOUTH - .5, .24), 14, 2, (-s, 0, 0))
        kit.add(YARD, box((s * (END + .20), -.012, mid), (.62, .06, NORTH - SOUTH + .10)), STONE, mt.CONCRETE)                                                 # 坡脚的水泥坎


# ---------------------------------------------------------------- 梯子
def door(kit, node, c, normal, w, h, label=None):
    """梯下小间的铁门：门框、两扇铁皮门、合页、门闩，上半截百叶。c 是门槛中点（墙面上）。"""
    nx, nz = normal
    R = rot(np.arctan2(nx, nz))                                                  # 局部 +z 朝外
    at = lambda u, y, d: V(*c) + R @ V(u, y, d)
    kit.add(node, box(at(0, h + .13, .012), (w + .50, .24, .075), R), 0xa39c8a, mt.CONCRETE)
    kit.add(node, box(at(0, .03, .012), (w + .30, .07, .08), R), 0xa39c8a, mt.CONCRETE)
    for s in (-1, 1):
        kit.add(node, box(at(s * (w / 2 + .05), h / 2, .015), (.09, h, .055), R), DARK, mt.IRON)
        kit.add(node, box(at(s * w / 4, h / 2, .012), (w / 2 - .012, h - .02, .035), R), 0x41605a, mt.PAINT)
        for y in (.10, h * .54, h - .08):
            kit.add(node, box(at(s * w / 4, y, .034), (w / 2 - .05, .055, .012), R), 0x385650, mt.PAINT)
        for y in (.30, h - .30):
            kit.add(node, box(at(s * (w / 2 - .10), y, .042), (.24, .05, .014), R), 0x5d4a3e, mt.RUST)
        for i in range(6):
            kit.add(node, box(at(s * w / 4, h * .60 + i * h * .052, .036), (w / 2 - .20, .045, .030), R @ rot(0, -.55)), 0x35504a, mt.PAINT)
    kit.add(node, box(at(0, h * .47, .052), (.34, .045, .022), R), STEEL, mt.STEEL)
    kit.add(node, box(at(.06, h * .47 - .07, .060), (.075, .095, .030), R), 0xbc9855, mt.STEEL)


def parts(a, b, gap):
    """a → b 一段勒脚，让开门洞。"""
    a, b = min(a, b), max(a, b)
    if gap is None or gap[1] <= a or gap[0] >= b:
        return [(a, b)]
    return [(p, q) for p, q in ((a, gap[0]), (gap[1], b)) if q - p > .05]


def stair(kit, r, x, w, foot, lip, steps):
    d = 1. if lip > foot else -1.
    run = abs(lip - foot)
    go, rise = run / steps, DECK / steps
    slope = DECK / run
    z = lambda u: foot + d * u                                                   # u：离梯脚多远
    for k in range(steps):
        y, u = DECK * (k + .5) / steps, k * go
        mark = k in (0, steps - 1)
        for q in (.25, .75):                                                     # 一级两块踏板
            kit.add(YARD, box((x + r.normal(0, .008), y - .026 + r.normal(0, .0015), z(u + go * q)), (w - .32, .052, go / 2 - .013), rot(r.normal(0, .002))), shade(int(r.choice(WOOD)), r, .06), mt.TIMBER)
        kit.add(YARD, box((x, y - .008, z(u + .022)), (w - .32, .034, .046)), 0xe8b958 if mark else STEEL, mt.PAINT if mark else mt.STEEL)                          # 护角
        kit.add(YARD, box((x, y - .05 - (rise - .04) / 2, z(u + .050)), (w - .34, rise - .02, .018)), DARK, mt.IRON)
    for s in (-1, 1):
        e = x + s * (w / 2 - .07)
        p, q = V(e, -.02, z(0)), V(e, DECK - .02, z(run))
        kit.add(YARD, beam(p, q, .10, .36), RED, mt.PAINT)                        # 梯梁：槽钢，上下翼缘朝外
        lift = V(0, np.cos(np.arctan(slope)), -d * np.sin(np.arctan(slope))) * .175
        for t in (-1, 1):
            kit.add(YARD, beam(p + lift * t + V(s * .008, 0, 0), q + lift * t + V(s * .008, 0, 0), .135, .032), RED, mt.PAINT)
        railing(kit, YARD, (e, .06 * slope, z(.06)), (e, DECK, z(run)), 2.15)
        newel(kit, YARD, e, 0., z(.02))
        # 梯下砌实：砖墙、勒脚、壁柱。墙面收在台阶碰撞（半宽 w/2）以内
        face, inner = x + s * (w / 2 - .055), x + s * (w / 2 - .32)
        u0 = .20 / slope
        kit.add(YARD, prism([(z(u0), -.05), (z(run - .02), -.05), (z(run - .02), DECK - .20), (z(u0), .0)], *sorted((inner, face)), 0), BRICKS, mt.BRICK)
        u1 = .52 / slope
        gap = next(((c - t / 2 - .11, c + t / 2 + .11) for a, c, n, t, _ in doors() if n == (s, 0) and abs(a - face) < .01), None)
        for a, b in parts(z(u1), z(run - .02), gap):
            kit.add(YARD, prism([(a, -.05), (b, -.05), (b, .32), (a, .32)], *sorted((face - s * .02, face + s * .035)), 0), STONE, mt.CONCRETE)
        posts = [z(u) for u in np.arange(run - .28, u1 + .9, -3.12)]             # 壁柱等距排，碰上门就让开，改立在门两侧
        if gap:
            posts = [q for q in posts if q < gap[0] - .60 or q > gap[1] + .60] + [gap[0] - .26, gap[1] + .26]
        for q in posts:
            a, b = (q - foot) * d - .24, (q - foot) * d + .24
            if a < u1 or b > run - .02:
                continue
            kit.add(YARD, prism([(z(a), -.05), (z(b), -.05), (z(b), b * slope - .24), (z(a), a * slope - .24)], *sorted((face - s * .02, face + s * .052)), 0), BRICKS, mt.BRICK)
    back = z(run - .13)
    kit.add(YARD, box((x, (DECK - .50) / 2, back), (w - .30, DECK - .50, .22)), BRICKS, mt.BRICK)                                                              # 桥头这面的端墙
    gap = next(((a - t / 2 - .11, a + t / 2 + .11) for a, c, n, t, _ in doors() if n[0] == 0 and abs(a - x) < .01 and abs(c - back) < .6), None)
    for a, b in parts(x - (w - .24) / 2, x + (w - .24) / 2, gap):
        kit.add(YARD, box(((a + b) / 2, .15, back + d * .02), (b - a, .34, .28)), STONE, mt.CONCRETE)
    kit.add(YARD, box((x, DECK - .56, back + d * .02), (w - .24, .16, .28)), 0xa39c8a, mt.CONCRETE)


def doors():
    """梯下三扇铁门：x、z（墙面上）、朝向、宽、高。朝东、朝南的两面镜头看得见。"""
    south, north = STAIRS
    return [(south['x'] + south['w'] / 2 - .055, 43.05, (1, 0), 1.50, 2.05), (north['x'] + north['w'] / 2 - .055, 55.30, (1, 0), 1.50, 2.05), (north['x'], NORTH + .02, (0, -1), 2.10, 2.15)]


def build(kit):
    r = np.random.default_rng(101)
    deck(kit, r)
    rails(kit)
    piers(kit)
    abutments(kit)
    for q in STAIRS:
        stair(kit, r, **q)
    for x, z, normal, w, h in doors():
        door(kit, YARD, (x, 0., z), normal, w, h)
    R = rot(0, .34, 0)                                                           # 朝南护栏上的站名牌
    c = V(-13.2, DECK + .74, SOUTH - .02)
    kit.sign(ROOF, c, R, 6.05, .62, 'station')
    kit.add(ROOF, box(c + R @ V(0, 0, .035), (6.15, .72, .05), R), 0x33524c, mt.PAINT)
    for x in (-2.6, -.9, .9, 2.6):
        kit.add(ROOF, beam(c + V(x, -.26, .05), V(c[0] + x, DECK + .42, SOUTH + .06), .04, .04), DARK, mt.IRON)
        kit.add(ROOF, beam(c + V(x, .24, .13), V(c[0] + x, DECK + 1.04, SOUTH + .08), .035, .035), DARK, mt.IRON)
