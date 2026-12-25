"""登云码头的飞艇与风铃集路口的横幅：out/mesh/wood_A_ship.bytes、cloth_A_ship.bytes（帆布层）、brass_A_ship.bytes（铜件）、glow_A_ship.bytes（灯芯）、cloth_B_drape.bytes。

旧件是两颗十四边形的蛋、一块两三角的帆、一只没有底的方舱，停在玩家落地的第一座岛边上，一眼就是积木。
这里在同一个位置、同一个占地里重做：鱼鳞搭接的船壳、甲板与货舱盖、艉楼、收拢扎好的帆、一瓣瓣鼓起来的气囊和兜着它的绳网。
船停在护栏外面，玩家走不到，碰撞不动；船身不越过旧件朝栈桥的那条边。
帐篷和市集雨棚跟着整件摆件一起由 life.py 做。
用法：python -X utf8 airship.py
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
from carpentry import TILE, TONE, plank, rope, seed, shade, sweep  # noqa: E402
from geo import unit  # noqa: E402

UP = np.array([0, 1., 0])
MID = np.array([-60.95, 0, -232.8])
HALF, BEAM, RAIL, DECK = 12.3, 5.75, 3.0, 2.30                 # 半长、半宽、船舷高、甲板高
CREAM, TEAL, RUST = np.array([1.30, 1.22, 1.02]), np.array([.34, .66, .64]), np.array([1.02, .46, .22])
TONE.setdefault("hull", (.92, .70, .50))


class Heap:
    """一堆同材质的面；一次写成一个网格。"""

    def __init__(self, name):
        self.name, self.rows = name, []

    def add(self, p, n, t, tint, uv, ao, free=0.0):
        """free：布随风摆多少（0 拴着），记在顶点透明度里。"""
        p = np.asarray(p, float)
        c = np.concatenate([np.clip(np.broadcast_to(np.asarray(tint, float), (len(p), 3)) / 2, 0, 1), np.broadcast_to(np.asarray(free, float).reshape(-1, 1), (len(p), 1))], 1)
        self.rows.append((geo.pack(p, n, c, uv, np.broadcast_to(ao, len(p))), np.asarray(t)))

    def write(self):
        v, t = geo.merge(self.rows)
        return geo.save(self.name, v, [t])[1]


def sheet(heap, p, tint, uv, ao, outward=None, free=0.0):
    """一张网格面（行、列、3）。outward：每点大致朝外的方向，用来定绕序。"""
    r, c = p.shape[:2]
    i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing="ij")
    q = (i * c + j).reshape(-1)
    t = np.concatenate([np.stack([q, q + 1, q + c], -1), np.stack([q + 1, q + c + 1, q + c], -1)])
    v = p.reshape(-1, 3)
    n = geo.normals(v, t)
    if outward is not None and (n * np.broadcast_to(outward, p.shape).reshape(-1, 3)).sum() < 0:
        t, n = t[:, ::-1], -n
    tint = np.broadcast_to(np.asarray(tint, float), p.shape).reshape(-1, 3)
    heap.add(v, n, t, tint, uv.reshape(-1, 2), np.broadcast_to(ao, (r, c)).reshape(-1), np.broadcast_to(free, (r, c)).reshape(-1))


# ---------------------------------------------------------------- 船壳
def breadth(u):
    """半宽沿船长：艉（-1）方一点，艏（+1）收尖。"""
    fore = np.clip(1 - np.clip(u, 0, 1) ** 2.3, 0, 1) ** .62
    aft = 1 - .46 * np.clip(-u, 0, 1) ** 2.6
    return BEAM * np.where(u > 0, fore, aft)


def sheer(u):
    return RAIL + 1.55 * np.clip(u, 0, 1) ** 2.6 + 1.15 * np.clip(-u, 0, 1) ** 2.4


def shell(u, h, side):
    """船壳上一点：u 沿船长 -1..1，h 从龙骨 0 到船舷 1。"""
    low = -1.55 + 1.9 * np.clip(u, 0, 1) ** 3 + .9 * np.clip(-u, 0, 1) ** 3
    y = low + (sheer(u) - low) * h
    flare = np.clip(h, 0, 1) ** .42 * (.93 + .07 * h)
    rake = 1.0 * np.clip(u, 0, 1) ** 2 * h - .5 * np.clip(-u, 0, 1) ** 2 * h
    return np.stack([MID[0] + side * breadth(u) * flare, y, MID[2] + u * (HALF - 1.0) + rake], -1)


def hull(wood):
    rng = np.random.default_rng(seed("ship", "hull"))
    rows = np.r_[0, .16, .30, .43, .55, .66, .765, .865, .955]
    for side in (-1, 1):
        for k in range(len(rows) - 1):
            # 一列板接两三道头，上一列压着下一列
            cuts = np.r_[-1, np.sort(rng.uniform(-.75, .75, 2)), 1]
            for a, b in zip(cuts, cuts[1:]):
                if b - a < .06:
                    continue
                q = np.linspace(a + .002, b - .002, max(3, int((b - a) * 20)))
                h = np.linspace(rows[k], rows[k + 1] + .018, 3)
                p = np.stack([shell(q, x, side) for x in h])
                out = np.stack([np.full(len(q), side * 1.0), np.full(len(q), -.35), .6 * q], -1)
                lap = np.array([.055, .030, .0])[:, None, None]
                p = p + unit(out)[None] * lap
                s = (q - a) * HALF / TILE + rng.random() * 4
                w = np.linspace(0, .42, 3) / TILE + rng.random() * 4
                uv = np.stack(np.broadcast_arrays(s[None], w[:, None]), -1)
                tint = shade(rng, "hull", .12)
                sheet(wood, p, tint, uv, np.array([.62, 1, .84])[:, None], np.broadcast_to(out, p.shape))
        # 里壁：从船舷到甲板以下，看得见的那一截
        h = np.linspace(1.0, .55, 6)
        for k in range(5):
            q = np.linspace(-.985, .985, 36)
            p = np.stack([shell(q, x, side) for x in h[k:k + 2]])
            inward = np.stack([np.full(36, -side * 1.0), np.full(36, .2), -.6 * q], -1)
            p = p + unit(inward)[None] * .10
            uv = np.stack(np.broadcast_arrays((q * HALF / TILE + rng.random() * 4)[None], (np.array([0, .4]) / TILE + rng.random() * 4)[:, None]), -1)
            sheet(wood, p, shade(rng, "Sky_Wood", .10) * .82, uv, np.array([.9 - k * .12, .78 - k * .12])[:, None], np.broadcast_to(inward, p.shape))
        # 肋骨
        for i, x in enumerate(np.linspace(-.86, .80, 13)):
            line = np.stack([shell(np.array([x]), y, side)[0] for y in np.linspace(.60, 1.0, 5)])
            sweep(wood, line - np.array([side * .20, 0, 0]), .085, "Sky_WoodDark", "ship/rib/%d/%d" % (side, i), 6, caps=(False, False), every=.35)
        # 船舷压顶、护舷木
        for y, r, tone, shift in ((1.0, .17, "Sky_WoodDark", .02), (.80, .12, "Sky_WoodDark", .08)):
            q = np.linspace(-1, 1, 40)
            line = shell(q, y, side) + np.array([side * shift, 0, 0])
            for j, (a, b) in enumerate(((0, 14), (13, 27), (26, 40))):
                sweep(wood, line[a:b], r, tone, "ship/wale/%d/%s/%d" % (side, y, j), 8)
    # 艏柱、艉封板
    stem = np.stack([shell(np.array([1.0]), y, 1)[0] for y in np.linspace(0, 1.0, 7)])
    stem[:, 0] = MID[0]
    sweep(wood, np.concatenate([stem, stem[-1:] + [[0, .55, .28]]]), .19, "Sky_WoodDark", "ship/stem", 8)
    for k in range(6):
        y0, y1 = np.linspace(.18, .985, 7)[k:k + 2]
        a, b = shell(np.array([-1.0]), (y0 + y1) / 2, -1)[0], shell(np.array([-1.0]), (y0 + y1) / 2, 1)[0]
        tall = shell(np.array([-1.0]), y1, 1)[0] - shell(np.array([-1.0]), y0, 1)[0]
        plank(wood, (a + b) / 2, unit(b - a), unit(tall), unit(np.cross(unit(b - a), unit(tall))), (np.linalg.norm(b - a), np.linalg.norm(tall) - .015, .10), "hull", "ship/transom/%d" % k)


def deck(wood):
    """甲板：顺着船长铺，两头收进船舷里；正中一只货舱盖，艉部一级高台。"""
    rng = np.random.default_rng(seed("ship", "deck"))
    wide = .30
    for i, x in enumerate(np.arange(-BEAM + .15, BEAM, wide)):
        q = np.linspace(-1, 1, 201)
        half = breadth(q) * (np.clip((DECK - (-1.0)) / 4.0, 0, 1) ** .3) - .16
        inside = q[half > abs(x) + wide / 2]
        if len(inside) < 4:
            continue
        z0, z1 = inside[0] * (HALF - 1.0) + .1, inside[-1] * (HALF - 1.0) + .2
        n = max(1, int(round((z1 - z0) / rng.uniform(4.2, 5.6))))
        cut = np.linspace(z0, z1, n + 1)
        cut[1:-1] += rng.uniform(-.9, .9, n - 1)
        for j, (a, b) in enumerate(zip(cut, cut[1:])):
            plank(wood, MID + np.array([x, DECK - .03, (a + b) / 2]), np.array([0, 0, 1.]), np.array([1., 0, 0]), UP, (b - a - .012, wide - rng.uniform(.008, .016), .06), "Sky_WoodLight", "ship/deck/%d/%d" % (i, j))
    # 货舱盖
    at = MID + np.array([-.4, DECK, 3.0])
    for k, (dx, dz, l, w) in enumerate(((0, 1.35, 3.4, .16), (0, -1.35, 3.4, .16), (1.62, 0, .16, 2.86), (-1.62, 0, .16, 2.86))):
        a, b = (np.array([1., 0, 0]), np.array([0, 0, 1.])) if l > w else (np.array([0, 0, 1.]), np.array([1., 0, 0]))
        plank(wood, at + np.array([dx, .16, dz]), a, b, UP, (max(l, w), min(l, w), .34), "Sky_WoodDark", "ship/coaming/%d" % k)
    for k in range(7):
        plank(wood, at + np.array([-1.38 + k * .46, .30, 0]), np.array([0, 0, 1.]), np.array([1., 0, 0]), UP, (2.66, .43, .09), "Sky_Wood", "ship/hatch/%d" % k)
    # 艉楼：抬高一阶的后甲板、挡板、栏杆、舵轮
    z = -7.9
    span = breadth(np.array([z / (HALF - 1)]))[0] - .25
    for k in range(3):
        plank(wood, MID + np.array([0, DECK + .20 + k * .30, z]), np.array([1., 0, 0]), UP, np.array([0, 0, 1.]), (span * 2, .285, .08), "Sky_Wood", "ship/bulk/%d" % k)
    for i, x in enumerate(np.arange(-BEAM + .2, BEAM, .32)):
        q = np.linspace(-1, z / (HALF - 1), 60)
        inside = q[breadth(q) - .24 > abs(x) + .16]
        if len(inside) < 4:
            continue
        a, b = inside[0] * (HALF - 1) - .18, z + .10
        plank(wood, MID + np.array([x, DECK + .92, (a + b) / 2]), np.array([0, 0, 1.]), np.array([1., 0, 0]), UP, (b - a, .305, .06), "Sky_WoodLight", "ship/poop/%d" % i)
    for k, x in enumerate(np.linspace(-span + .35, span - .35, 6)):
        foot = MID + np.array([x, DECK + .92, z + .02])
        sweep(wood, [foot, foot + UP * .95], .055, "Sky_WoodDark", "ship/baluster/%d" % k, 6)
    a, b = MID + np.array([-span + .2, DECK + 1.84, z + .02]), MID + np.array([span - .2, DECK + 1.84, z + .02])
    sweep(wood, [a, (a + b) / 2, b], .075, "Sky_Wood", "ship/poop_rail", 7)
    for k in range(3):                                       # 登高台的三级小梯
        plank(wood, MID + np.array([-1.9, DECK + .18 + k * .26, z + .72 - k * .22]), np.array([1., 0, 0]), np.array([0, 0, 1.]), UP, (1.3, .30, .07), "Sky_Wood", "ship/step/%d" % k)
    hub = MID + np.array([.3, DECK + 1.72, z - 1.15])
    sweep(wood, [hub + [0, -.80, -.14], hub + [0, .10, -.14]], (.13, .09), "Sky_WoodDark", "ship/binnacle", 7)
    ring = [hub + .46 * np.array([np.cos(a), np.sin(a), 0]) for a in np.linspace(0, 2 * np.pi, 15)]
    sweep(wood, ring, .038, "Sky_Wood", "ship/wheel", 6, caps=(False, False), every=.18)
    for k in range(4):
        d = np.array([np.cos(k * np.pi / 4), np.sin(k * np.pi / 4), 0])
        sweep(wood, [hub - d * .60, hub + d * .60], .022, "Sky_WoodLight", "ship/spoke/%d" % k, 6)


def cargo(wood, cloth):
    """甲板上的货：几只木箱、木桶、一卷缆绳、盖着帆布的一堆。"""
    rng = np.random.default_rng(seed("ship", "cargo"))
    for k, (x, z, s, h, yaw) in enumerate(((2.7, 5.2, 1.15, .95, .2), (2.9, 3.8, .95, .80, -.15), (2.6, 4.7, .80, .70, .5), (-2.9, -.6, 1.05, .85, .1))):
        y = DECK + (.95 if k == 2 else 0)
        a, b = np.array([np.cos(yaw), 0, np.sin(yaw)]), np.array([-np.sin(yaw), 0, np.cos(yaw)])
        c = MID + np.array([x, y + h / 2, z])
        for r in range(3):
            for f, (u, w) in enumerate(((a, b), (b, a))):
                for sgn in (-1, 1):
                    plank(wood, c + w * sgn * (s / 2 - .03) + UP * (-h / 2 + h / 3 * (r + .5)), u, UP, w * sgn, (s - (.0 if f else .12), h / 3 - .012, .05), "Sky_Wood", "ship/crate/%d/%d/%d/%d" % (k, r, f, sgn))
        for r in range(4):
            plank(wood, c + b * (-s / 2 + s / 4 * (r + .5)) + UP * (h / 2 + .01), a, b, UP, (s + .03, s / 4 - .012, .05), "Sky_WoodLight", "ship/lid/%d/%d" % (k, r))
        for sx in (-1, 1):
            for sz in (-1, 1):
                foot = c + a * sx * (s / 2 - .015) + b * sz * (s / 2 - .015)
                sweep(wood, [foot - UP * h / 2, foot + UP * (h / 2 + .02)], .045, "Sky_WoodDark", "ship/post/%d/%d/%d" % (k, sx, sz), 6)
    for k, (x, z) in enumerate(((-3.3, 4.6), (-3.9, 3.6), (-3.0, 3.5))):
        foot = MID + np.array([x, DECK, z])
        prof = np.array([(.0, .33), (.22, .385), (.48, .41), (.74, .385), (.95, .33)])
        for i in range(12):                                  # 一片片桶板
            a0, a1 = i / 12 * 2 * np.pi, (i + 1) / 12 * 2 * np.pi
            p = np.stack([[foot + UP * y + r * np.array([np.cos(a), 0, np.sin(a)]) for a in (a0 + .02, (a0 + a1) / 2, a1 - .02)] for y, r in prof])
            uv = np.stack(np.broadcast_arrays(prof[:, :1] / TILE + rng.random() * 4, np.array([[0, .1, .2]]) / TILE + rng.random() * 4), -1)
            sheet(wood, p, shade(rng, "Sky_Wood", .10), uv, np.array([.55, .9, 1, .95, .8])[:, None], p - foot - UP * .5)
        plank(wood, foot + UP * .90, np.array([1., 0, 0]), np.array([0, 0, 1.]), UP, (.60, .30, .04), "Sky_WoodLight", "ship/head/%d/0" % k)
        plank(wood, foot + UP * .90 + [0, 0, .22], np.array([1., 0, 0]), np.array([0, 0, 1.]), UP, (.44, .15, .04), "Sky_WoodLight", "ship/head/%d/1" % k)
        plank(wood, foot + UP * .90 - [0, 0, .22], np.array([1., 0, 0]), np.array([0, 0, 1.]), UP, (.44, .15, .04), "Sky_WoodLight", "ship/head/%d/2" % k)
        for y, r in ((.20, .385), (.76, .385)):
            hoop = [foot + UP * y + (r + .008) * np.array([np.cos(a), 0, np.sin(a)]) for a in np.linspace(0, 2 * np.pi, 15)]
            sweep(wood, hoop, .026, "rope", "ship/hoop/%d/%s" % (k, y), 6, caps=(False, False), tint=np.array([.55, .45, .34]), every=.2)
    coil = [MID + np.array([1.9 + (.55 - i * .0035) * np.cos(i * .42), DECK + .06 + (i // 45) * .07, -3.6 + (.55 - i * .0035) * np.sin(i * .42)]) for i in range(110)]
    sweep(wood, coil, .040, "rope", "ship/coil", 6, every=.16)
    # 盖着帆布的货堆：布从顶上搭下来，四角扎绳
    c, half = MID + np.array([-2.5, DECK, -4.0]), np.array([1.35, 1.0])
    g = np.linspace(-1, 1, 17)
    gx, gz = np.meshgrid(g, g, indexing="ij")
    d = np.maximum(np.abs(gx), np.abs(gz))
    noise = geo.Noise(seed("ship", "tarp"))
    y = 1.02 * (1 - np.clip((d - .52) / .48, 0, 1) ** 1.5) + .16 * noise.at(gx * 1.3 + 3, gz * 1.3) * (1 - d) + .05 * noise.at(gx * 4, gz * 4 + 9)
    p = np.stack([c[0] + gx * half[0] * (.80 + .20 * d), c[1] + np.maximum(y, .03), c[2] + gz * half[1] * (.80 + .20 * d)], -1)
    sheet(cloth, p, TEAL * .95, np.stack([gx, gz], -1) * .62, .62 + .38 * np.clip(y, 0, 1), UP)
    for sz in (-.35, .35):
        line = [c + np.array([x * half[0] * 1.02, max(1.05 * (1 - np.clip((abs(x) - .50) / .5, 0, 1) ** 1.5), .05) + .05, sz * half[1]]) for x in np.linspace(-1, 1, 13)]
        sweep(wood, line, .028, "rope", "ship/lash/%s" % sz, 6, every=.16)


# ---------------------------------------------------------------- 桅与帆
def rig(wood, cloth):
    foot, top = MID + np.array([1.05, DECK - .2, -.6]), MID + np.array([.55, 15.5, -.4])
    sweep(wood, [foot, (foot + top) / 2 + [.05, 0, 0], top], (.27, .15), "Sky_WoodDark", "ship/mast", 10)
    for k, h in enumerate((.24, .52, .78)):
        rope(wood, foot + (top - foot) * h, top - foot, .27 - .12 * h, "ship/mast/%d" % k)
    # 横桁斜着收在桅边，帆卷在上面，一道道绳扎住
    yard = foot + (top - foot) * .62
    d = unit(np.array([.34, .10, 1.0]))
    a, b = yard - d * 4.6 + [.38, 0, 0], yard + d * 4.6 + [.38, 0, 0]
    sweep(wood, [a, (a + b) / 2, b], (.10, .10), "Sky_Wood", "ship/yard", 8)
    n, m = 60, 11
    s = np.linspace(.04, .96, n)
    ang = np.arange(m) / (m - 1) * 2 * np.pi
    ties = np.linspace(.08, .92, 8)
    pinch = 1 - .52 * np.exp(-((s[:, None] - ties[None]) / .016) ** 2).max(1)
    noise = geo.Noise(seed("ship", "sail"))
    r = (.30 * pinch * np.clip(np.minimum(s, 1 - s) / .05, .35, 1))[:, None] * (1 + .16 * noise.at(s[:, None] * 14, np.cos(ang)[None] * 1.4 + 5) + .10 * noise.at(s[:, None] * 40, np.sin(ang)[None] * 2.0))
    side = unit(np.cross(d, UP))
    up = np.cross(side, d)
    droop = np.array([0, -.26, 0])
    p = (a + (b - a) * s[:, None])[:, None] + droop + (np.cos(ang)[None, :, None] * side + np.sin(ang)[None, :, None] * up) * r[..., None]
    uv = np.stack(np.broadcast_arrays(s[:, None] * 9.2 / TILE, ang[None] / 6.2832 * 1.9 / TILE), -1)
    sheet(cloth, p, CREAM * .94, uv, (.62 + .38 * pinch)[:, None], p - ((a + (b - a) * s[:, None])[:, None] + droop))
    for k, x in enumerate(ties):
        rope(wood, a + (b - a) * x + droop * .55, d, .19, "ship/tie/%d" % k)
    for k, (h, x, z) in enumerate(((.93, -4.4, 2.2), (.93, -4.6, -3.0), (.93, 4.55, 2.6), (.93, 4.7, -3.2), (.97, .0, 11.0), (.90, 0, -10.6))):
        u = z / (HALF - 1)
        end = MID + np.array([x, sheer(np.array([u]))[0] + .05, z])
        head = foot + (top - foot) * h
        sweep(wood, [head, (head + end) / 2 + [0, -.18, 0], end], .030, "rope", "ship/stay/%d" % k, 5, caps=(False, False))
    # 桅顶一面小燕尾旗
    g, w = np.meshgrid(np.linspace(0, 1, 13), np.linspace(-.5, .5, 5), indexing="ij")
    wave = np.sin(g * 7) * .16 * g
    notch = np.where(np.abs(w) < .26, 1 - .16 * np.clip((g - .8) / .2, 0, 1), 1)
    p = np.stack([top[0] + .1 + 1.9 * g * notch * .864 + wave * .5, np.full_like(g, top[1] - .55) + w * .95 * (1 - .35 * g) - .14 * g, top[2] + 1.9 * g * notch * .503 - wave * .86], -1)
    for sign in (1, -1):
        sheet(cloth, p + np.array([.503, 0, -.864]) * .004 * sign, RUST, np.stack([g * .8, w * .4], -1), .95, np.array([.503, 0, -.864]) * sign)


# ---------------------------------------------------------------- 气囊
def balloon(wood, cloth, brass, centre, radius, height, key, stripes):
    """一只气囊：十六瓣布鼓在绳子之间，每瓣横着接五幅；网绳压在缝上，底下一圈铜箍和收口。"""
    rng = np.random.default_rng(seed("ship", "balloon", key))
    gores, per, rings = 16, 4, 30
    ang = np.arange(gores * per + 1) / (gores * per) * 2 * np.pi
    f = np.linspace(0, 1, rings)
    # 上圆下收的水滴形：极角 0 在顶
    phi = f * np.pi * .93
    prof = np.sin(phi) * (1 - .20 * f ** 3) * radius
    y = centre[1] + height / 2 * (np.cos(phi) * (1 + .06 * np.cos(phi)))
    lobe = np.abs(np.sin(ang * gores / 2))
    r = prof[:, None] * (1 - .055 * (1 - lobe[None]) ** 1.5)
    p = np.stack([centre[0] + np.cos(ang)[None] * r, np.repeat(y[:, None], len(ang), 1), centre[2] + np.sin(ang)[None] * r], -1)
    band = np.minimum((f * 5.2).astype(int), 5)
    panel = np.array([[stripes[g % len(stripes)] * np.exp(rng.normal(0, .055)) * (.80 if rng.random() < .05 else 1) for _ in range(6)] for g in range(gores)])
    along = np.r_[0, np.cumsum(np.hypot(np.diff(prof), np.diff(y)))]
    for g in range(gores):
        cols = slice(g * per, (g + 1) * per + 1)
        q = p[:, cols]
        out = q - centre
        for b in range(6):
            rows = np.nonzero(band == b)[0]
            if len(rows) < 1:
                continue
            rows = np.append(rows, min(rows[-1] + 1, rings - 1))
            if rows[-1] == rows[-2]:
                rows = rows[:-1]
            if len(rows) < 2:
                continue
            edge = np.where((np.arange(len(rows)) == 0) | (np.arange(len(rows)) == len(rows) - 1), .80, 1.0)[:, None]
            seam = np.array([.62, .92, 1, .92, .62])[None]
            uv = np.stack(np.broadcast_arrays(along[rows][:, None] / TILE + rng.random() * 3, np.linspace(0, 1, per + 1)[None] * radius * .39 / TILE + rng.random() * 3), -1)
            sheet(cloth, q[rows], panel[g, b], uv, edge * seam, out[rows])
    for g in range(gores):                                   # 网绳
        a = g / gores * 2 * np.pi
        k = np.arange(1, rings - 1)
        line = np.stack([centre[0] + np.cos(a) * (prof[k] * .955 + .02), y[k], centre[2] + np.sin(a) * (prof[k] * .955 + .02)], -1)
        sweep(wood, line, .038, "rope", "ship/net/%s/%d" % (key, g), 5, caps=(False, False))
    for h in (.30, .50, .70):
        i = int(h * (rings - 1))
        hoop = [np.array([centre[0] + np.cos(a) * (prof[i] * (1 - .055 * (1 - abs(np.sin(a * gores / 2))) ** 1.5) + .03), y[i], centre[2] + np.sin(a) * (prof[i] * (1 - .055 * (1 - abs(np.sin(a * gores / 2))) ** 1.5) + .03)]) for a in np.linspace(0, 2 * np.pi, 65)]
        sweep(wood, hoop, .034, "rope", "ship/belt/%s/%s" % (key, h), 5, caps=(False, False), every=.26)
    for i, (r0, wide) in ((rings - 1, (prof[-1] + .05, .11)),):
        hoop = [np.array([centre[0] + np.cos(a) * r0, y[i] - .04, centre[2] + np.sin(a) * r0]) for a in np.linspace(0, 2 * np.pi, 25)]
        sweep(brass, hoop, wide, "Sky_WoodLight", "ship/collar/%s" % key, 7, caps=(False, False), every=.3, tint=np.array([1.30, .92, .40]))
    cap = np.array([centre[0], y[0] + .02, centre[2]])
    sweep(brass, [cap - UP * .10, cap + UP * .12, cap + UP * .30], (.42, .34, .05), "Sky_WoodLight", "ship/cap/%s" % key, 10, every=.1, tint=np.array([1.30, .92, .40]))
    return np.array([[centre[0] + np.cos(a) * (prof[-1] + .05), y[-1] - .08, centre[2] + np.sin(a) * (prof[-1] + .05)] for a in np.arange(8) / 8 * 2 * np.pi])


def lantern(wood, glow, at, key):
    """船尾、船头的风灯：木架、火光。"""
    for k in range(4):
        d = np.array([np.cos(k * np.pi / 2 + .8), 0, np.sin(k * np.pi / 2 + .8)]) * .15
        sweep(wood, [at + d - UP * .20, at + d + UP * .20], .022, "Sky_WoodDark", "ship/lamp/%s/%d" % (key, k), 5)
    sweep(wood, [at + UP * .18, at + UP * .26, at + UP * .42], (.24, .20, .03), "Sky_WoodDark", "ship/lamp/%s/hat" % key, 8, every=.06)
    sweep(wood, [at - UP * .26, at - UP * .19], (.18, .20), "Sky_WoodDark", "ship/lamp/%s/base" % key, 8)
    glow.append((at, .125, .34))


# ---------------------------------------------------------------- 布面
def banner(wood, cloth):
    """风铃集路口两根高杆之间的横幅：原来是一张两三角的平板，换成分四段挂在绳上的布，下沿剪成燕尾。"""
    v = geo.load("VIS_B_Life_Cloth")["v"]
    low, high = v.min(0), v.max(0)
    n, rows = 97, 9
    x = np.linspace(low[0] + .10, high[0] - .10, n)
    q = (x - x[0]) / (x[-1] - x[0]) * 4
    top = high[1] - .10 - .20 * np.sin(np.pi * q / 4)
    dip = .20 * np.abs(np.sin(np.pi * q)) ** .8
    tail = .34 * (1 - np.abs((q * 2) % 1 * 2 - 1))
    h = np.linspace(0, 1, rows)[:, None]
    y = top - dip * (1 - h) - h * ((high[1] - low[1]) * .74 - tail) - .02
    noise = geo.Noise(seed("banner"))
    z = low[2] + (.05 + .10 * h) * np.sin(q * np.pi * 5 + noise.at(q * 2, 3.0) * 2) + .05 * h * noise.at(q * 6, h * 2)
    p = np.stack([np.broadcast_to(x, y.shape), y, z], -1)
    seg = (q * 2).astype(int).clip(0, 7)
    tint = np.where((seg % 2 == 0)[None, :, None], RUST, CREAM * .92) * np.where((h > .86)[..., None], .72, 1)
    uv = np.stack(np.broadcast_arrays(x[None] / TILE, h * 1.5 / TILE), -1)
    for sign in (1, -1):
        sheet(cloth, p + np.array([0, 0, .006 * sign]), tint, uv, .80 + .20 * h, np.array([0, .2, sign]), .50 * np.broadcast_to(h, y.shape) ** 1.25)
    line = np.stack([x, top + .01, np.full(n, low[2])], -1)[::4]
    sweep(wood, line, .030, "rope", "banner/rope", 6, every=.5)
    for i in range(0, n, 12):
        at = np.array([x[i], top[i] - .02 - dip[i] * .5, low[2]])
        sweep(wood, [at + UP * (.05 + dip[i] * .5), at - UP * .06], .035, "rope", "banner/knot/%d" % i, 5)


def main():
    folder = geo.OUT / "mesh"
    for old in folder.glob("cloth_*_drape*.bytes"):
        old.unlink()
    hang, cord = Heap("cloth_B_drape"), Heap("wood_B_drape")
    banner(cord, hang)
    print("banner", hang.write(), cord.write())
    for old in list(folder.glob("wood_A_ship*.bytes")) + list(folder.glob("cloth_A_ship*.bytes")) + list(folder.glob("brass_A_ship*.bytes")) + list(folder.glob("glow_A_ship*.bytes")):
        old.unlink()
    wood, cloth, brass, glow = Heap("wood_A_ship"), Heap("cloth_A_ship"), Heap("brass_A_ship"), []
    hull(wood)
    deck(wood)
    cargo(wood, cloth)
    rig(wood, cloth)
    for key, x, stripes in (("w", -64.9, (CREAM, CREAM, TEAL, CREAM)), ("e", -56.95, (CREAM, RUST, CREAM, CREAM))):
        ring = balloon(wood, cloth, brass, np.array([x, 16.6, -225.6]), 3.9, 11.4, key, stripes)
        for k, q in enumerate(ring):                         # 吊绳拢到船舷
            u = np.clip((q[2] - MID[2]) / (HALF - 1) + (.10 if q[2] > -225.6 else -.22), -.95, .88)
            side = -1 if key == "w" else 1
            end = shell(np.array([u + (k % 4 - 1.5) * .05]), 1.0, side)[0]
            sweep(wood, [q, (q + end) / 2 + [0, -.10, 0], end], .030, "rope", "ship/hang/%s/%d" % (key, k), 5, caps=(False, False))
    stern = MID + np.array([0, sheer(np.array([-1.0]))[0] + .55, -HALF + .62])
    sweep(wood, [stern - UP * .7, stern - UP * .28], .06, "Sky_WoodDark", "ship/lamp/post", 6)
    lantern(wood, glow, stern, "stern")
    bow = shell(np.array([1.0]), 1.0, 1)[0]
    bow = np.array([MID[0], bow[1] + .95, bow[2] + .25])
    lantern(wood, glow, bow, "bow")
    print("airship wood", wood.write(), "cloth", cloth.write(), "brass", brass.write())
    rows = []
    for at, r, h in glow:                                    # 灯芯：八棱小柱，发光由灯玻璃那套材质给
        a = np.arange(9) / 8 * 2 * np.pi
        out = np.stack([np.cos(a), np.zeros(9), np.sin(a)], -1)
        p = np.stack([at + out * r - UP * h / 2, at + out * r * 1.12, at + out * r + UP * h / 2])
        h_ = Heap("x")
        sheet(h_, p, (2, 2, 2), np.zeros((3, 9, 2)), 1.0, out)
        rows += h_.rows
    v, t = geo.merge(rows)
    geo.save("glow_A_ship", v, [t])


if __name__ == "__main__":
    main()
