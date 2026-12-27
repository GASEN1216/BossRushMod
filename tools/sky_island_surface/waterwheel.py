"""磨坊前的大水轮：一架竹木筒车，慢慢转着把水舀起来，倒进通往磨坊的木槽。

旧件是两个轮胎似的圆环、十二根方木和一束细棍，没有轴架，磨坊的木槽还从辐条中间穿过去。它的碰撞留在场景里，所以
轮子的大小、两道轮圈的位置都照旧；轮圈以外新立的两副轮架、小水轮坑边的围石自带碰撞（out/blocks.json）。
  wheel_C.bytes        转的部分，原点在轴心，运行时每帧转一点
  wood_C_wheel_*       轮架、接水箱
  stone_C_wheel_*      轮脚下的一圈压水石
  fall_C_wheel         从竹筒落进接水箱的水
磨坊墙边那架小水轮、送水的木槽在 millwheel.py，和这里写进同一批网格。
水坑、接水箱里的水面由 dressing.py 一起写进 pond_C；磨坊伸进轮子里的那截木槽和立柱由 mend.py 裁掉。
在 carpentry.py、masonry.py、falls.py 之后跑（那几个会清掉同名前缀的网格）。
用法：python -X utf8 waterwheel.py
"""
import json
import sys
from pathlib import Path

import numpy as np
import shapely.geometry as sg

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import geo  # noqa: E402
import masonry  # noqa: E402
import millwheel  # noqa: E402
from carpentry import plank, rope, sweep  # noqa: E402
from geo import unit  # noqa: E402

HUB = np.array([-199.21, 15.0, -73.52])       # 轴心
RIMS, OUTER = (-.85, .85), 5.30               # 两道轮圈离轴心的前后位置（负的朝镜头）；轮子半径
GROUND = 10.0
CUT = -71.95                                  # 磨坊的木槽从这里往轮子那边裁掉
POOL = (2.55, -74.98, -72.08)                 # 水坑：半长、前沿、后沿
BOX = (-1.30, .85, 16.0, 16.44, -72.10, -71.36)      # 接水箱：左右（离轴心）、底、口、前后
FRAMES = ((-75.10, 1.50, 13.9, 15.62), (-71.95, 1.15, 13.6, 15.86))      # 两副轮架：位置、脚张多开、在多高交叉、臂多高
OLD, WET, CANE, LASH = (1.00, .88, .74), (.60, .54, .45), (1.16, 1.18, .74), (1.05, .92, .70)
UP, AXLE = np.array([0, 1., 0]), np.array([0, 0, 1.])


def at(r, a, z):
    """轮子上的一点：离轴多远、转到几度、前后。"""
    return np.array([np.cos(np.radians(a)) * r, np.sin(np.radians(a)) * r, z])


def pick(rng, base, spread=.10):
    c = np.array(base) * np.exp(rng.normal(0, spread)) * np.exp(rng.normal(0, .03, 3))
    return c * (.74 if rng.random() < .08 else 1)


def felloe(pile, r0, r1, z0, z1, a0, a1, tint, key, steps=3):
    """一段弧形木：四个长面加两头。"""
    rng = np.random.default_rng(carpentry.seed(key))
    a = np.linspace(a0, a1, steps + 1)
    base = rng.random(2) * 4
    run = np.radians(a - a0) * (r0 + r1) / 2 / carpentry.TILE
    ray = np.stack([np.cos(np.radians(a)), np.sin(np.radians(a)), a * 0], -1)
    faces = (((r1, z0), (r1, z1), ray, .95), ((r0, z0), (r0, z1), -ray, .62), ((r0, z0), (r1, z0), np.tile(-AXLE, (len(a), 1)), 1.0), ((r0, z1), (r1, z1), np.tile(AXLE, (len(a), 1)), 1.0))
    for (ra, za), (rb, zb), n, ao in faces:
        p = np.concatenate([ray * ra + AXLE * za, ray * rb + AXLE * zb])
        k = np.arange(steps)
        t = np.concatenate([np.stack([k, k + 1, k + steps + 1], -1), np.stack([k + 1, k + steps + 2, k + steps + 1], -1)])
        if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]]) @ n[0] < 0:
            t = t[:, ::-1]
        wide = np.hypot(rb - ra, zb - za) / carpentry.TILE
        pile.add(p, np.concatenate([n, n]), t, tint, np.stack([np.r_[run, run], np.r_[run * 0, run * 0 + wide]], -1) + base, ao)
    for i, s in ((0, -1), (steps, 1)):
        n = np.cross(AXLE, ray[i]) * s
        p = np.array([ray[i] * r + AXLE * z for r, z in ((r0, z0), (r1, z0), (r1, z1), (r0, z1))])
        t = np.array([[0, 1, 2], [0, 2, 3]])
        if np.cross(p[1] - p[0], p[2] - p[0]) @ n < 0:
            t = t[:, ::-1]
        pile.add(p, np.tile(n, (4, 1)), t, np.array(tint) * .8, np.array([[0, 0], [.2, 0], [.2, .1], [0, .1]]) + base, .7)


def wheel():
    """转的部分：轴、毂、斜绞的竹辐条、双层轮圈、二十四块水板和二十四只竹筒。"""
    pile, rng = carpentry.Pile("wheel"), np.random.default_rng(4242)
    sweep(pile, [AXLE * -1.95, AXLE * 1.84], (.27, .27), "Sky_Wood", "wheel/axle", 12, tint=pick(rng, OLD))
    sweep(pile, [AXLE * -1.0, AXLE * 1.0], (.50, .50), "Sky_Wood", "wheel/hub", 14, tint=pick(rng, WET))
    for z in (-.88, -.18, .18, .88):
        rope(pile, AXLE * z, AXLE, .49, "wheel/hub/%s" % z)
    for z in (-1.42, 1.42):
        rope(pile, AXLE * z, AXLE, .265, "wheel/axle/%s" % z)
    for s in RIMS:
        side = np.sign(s)
        for i in range(12):
            for k, lean in enumerate((22.5, -22.5)):
                off = side * (.05 if k else -.05)
                a, b = at(.42, i * 30 + 4, s * .86 + off), at(4.80, i * 30 + 4 + lean, s + off)
                sweep(pile, [a, b], (.070, .054), "Sky_Wood", "wheel/spoke/%s/%d/%d" % (s, i, k), 6, bow=.02, tint=pick(rng, CANE, .12))
            felloe(pile, 4.66, 5.14, s - .17, s - .015, i * 30 + .25, i * 30 + 29.75, pick(rng, OLD), ("felloe", s, i, 0))
            felloe(pile, 4.66, 5.14, s + .015, s + .17, i * 30 + 15.25, i * 30 + 44.75, pick(rng, OLD), ("felloe", s, i, 1))
            felloe(pile, 5.14, 5.20, s - .23, s + .23, i * 30 + 8, i * 30 + 37.7, pick(rng, WET), ("lath", s, i, 0))
            felloe(pile, 4.58, 4.66, s - .21, s + .21, i * 30 + 21, i * 30 + 50.7, pick(rng, OLD), ("lath", s, i, 1))
            felloe(pile, 2.88, 2.97, s + side * .06, s + side * .13, i * 30, i * 30 + 30, pick(rng, CANE), ("hoop", s, i))
            rope(pile, at(2.925, i * 30 + 4, s + side * .06), unit(np.cross(AXLE, at(1, i * 30 + 4, 0))), .062, "wheel/hoop/%s/%d" % (s, i))
    for i in range(24):
        a = i * 15 + 7.5
        ray, turn = at(1, a, 0), unit(np.cross(AXLE, at(1, a, 0)))
        lean = rng.normal(0, .015)
        for k in range(3):                                    # 水板：三条横板，外面那条泡得最黑
            r = 4.66 + k * .235
            plank(pile, ray * r + turn * lean * k, AXLE, ray, turn, (2.24 - rng.uniform(0, .05), .222, .045), "Sky_Wood", ("paddle", i, k), tint=pick(rng, OLD if k == 0 else WET) * (1 - .10 * k))
        for s in RIMS:                                        # 楔子：把水板卡在轮圈上
            for e in (-1, 1):
                plank(pile, ray * 4.90 + turn * e * .055 + AXLE * (s + np.sign(s) * .215), ray, turn, AXLE, (.26, .07, .09), "Sky_Wood", ("wedge", i, s, e), tint=pick(rng, OLD))
        a += 7.5
        ray, turn = at(1, a, 0), unit(np.cross(AXLE, at(1, a, 0)))
        along = unit(AXLE + turn * .42)                       # 筒口朝前斜：在水里舀，到顶上倒
        c = ray * 5.17 + AXLE * .82
        shape = [1, 1, 1.13, 1, 1, 1.13, 1, 1, 1.04]
        tint = pick(rng, CANE, .09)
        line = [c + along * h for h in np.linspace(-.52, .52, len(shape))]
        sweep(pile, line, np.array(shape) * .088, "Sky_Wood", ("tube", i), 9, tint=tint, every=.13)
        ring = np.array([line[-1] + along * .006 + .070 * (np.cos(q) * ray + np.sin(q) * np.cross(along, ray)) for q in np.arange(8) / 8 * 2 * np.pi])
        t = np.stack([np.zeros(6, int), np.arange(1, 7), np.arange(2, 8)], -1)
        if np.cross(ring[1] - ring[0], ring[2] - ring[0]) @ along < 0:
            t = t[:, ::-1]
        pile.add(ring, np.tile(along, (8, 1)), t, (.10, .09, .07), ring[:, :2] * .3, .4)
        rope(pile, c - along * .10, along, .088, ("tube", i))
    v, t = geo.merge([(v, t) for v, t, _ in pile.rows])
    return geo.save("wheel_C", v, [t])


def frame():
    """轮架：一前一后两副交叉木，轴搁在叉口里；后面那副的臂上托着接水箱。返回碰撞盒。"""
    pile, stones, rng, blocks = carpentry.Pile("C_wheel", GROUND), masonry.Pile("C_wheel"), np.random.default_rng(77), []
    for f, (z, foot, cross, top) in enumerate(FRAMES):
        tall = cross - GROUND
        for s in (-1, 1):
            low = np.array([HUB[0] + s * foot * 1.03, GROUND - .12, z])
            high = np.array([HUB[0] - s * foot * (top - cross) / tall, top, z])
            run = unit(high - low)
            plank(pile, (low + high) / 2 + AXLE * s * .012, run, np.cross(AXLE, run), AXLE, (float(np.linalg.norm(high - low)), .25, .25), "Sky_Wood", ("leg", f, s), tint=pick(rng, OLD, .05))
            knee = low + run * 2.5
            blocks.append(dict(name="WheelLeg%d%s" % (f, "L" if s < 0 else "R"), at=(low + knee) / 2, axes=(np.cross(AXLE, run), run, AXLE), size=(.27, 2.5, .27)))
            masonry.slabs(stones, sg.box(low[0] - .36, z - .30, low[0] + .36, z + .30), GROUND + .17, ("wheel", "pad", f, s), drop=.26, moss=.6)
        plank(pile, np.array([HUB[0], 12.42, z + (.19 if f else -.19)]), np.array([1., 0, 0]), UP, AXLE, (2.0 if f == 0 else 1.5, .19, .13), "Sky_Wood", ("tie", f), tint=pick(rng, OLD, .05))
        rope(pile, np.array([HUB[0], cross, z]), UP, .20, ("cross", f))
        for s in (-1, 1):
            rope(pile, np.array([HUB[0] + s * foot * (1 - (12.42 - GROUND) / tall), 12.42, z]), UP, .17, ("tie", f, s))
    x0, x1, y0, y1, z0, z1 = BOX
    x0, x1 = x0 + HUB[0], x1 + HUB[0]
    long, mid = x1 - x0, (x0 + x1) / 2
    right = np.array([1., 0, 0])
    for k in range(3):
        plank(pile, np.array([mid, y0, z0 + (k + .5) * (z1 - z0) / 3]), right, AXLE, UP, (long, (z1 - z0) / 3 - .01, .05), "Sky_Wood", ("box", k), tint=pick(rng, WET))
    for z in (z0, z1):
        for k in range(2):
            plank(pile, np.array([mid, y0 + (k + .5) * (y1 - y0) / 2, z]), right, UP, AXLE, (long + .12, (y1 - y0) / 2 - .008, .05), "Sky_Wood", ("side", z, k), tint=pick(rng, OLD))
    for x in (x0, x1):
        plank(pile, np.array([x, (y0 + y1) / 2, (z0 + z1) / 2]), AXLE, UP, right, (z1 - z0, y1 - y0 - .02, .05), "Sky_Wood", ("end", x), tint=pick(rng, OLD))
    for x in (HUB[0] - .74, HUB[0] + .72):                    # 托梁、箱外的立档
        plank(pile, np.array([x, y0 - .10, (z0 + z1) / 2]), AXLE, right, UP, (z1 - z0 + .24, .14, .15), "Sky_WoodDark", ("bearer", x))
        for z in (z0 - .05, z1 + .05):
            plank(pile, np.array([x, (y0 + y1) / 2 - .03, z]), UP, right, AXLE, (y1 - y0 + .16, .11, .07), "Sky_WoodDark", ("stay", x, z))
    millwheel.flume(pile, rng, sys.modules[__name__])
    blocks += millwheel.pier(stones)
    # 压水石
    half, z0, z1 = POOL
    edge = sg.box(HUB[0] - half, z0, HUB[0] + half, z1).buffer(.16, quad_segs=3)
    ring = edge.buffer(.26, quad_segs=3).difference(edge)
    angle = np.sort((np.arange(17) + rng.uniform(-.25, .25, 17)) / 17 * 2 * np.pi)
    c = np.array([HUB[0], (z0 + z1) / 2])
    for i in range(17):
        p, q = (c + 9 * np.array([np.cos(w), np.sin(w)]) for w in (angle[i], angle[(i + 1) % 17]))
        masonry.slabs(stones, ring.intersection(sg.Polygon([c, p, q])), GROUND + rng.uniform(.10, .15), ("wheel", "kerb", i), drop=.20, bevel=.05, moss=.75, base=masonry.LIME * .82)
    return pile.write()[1], stones.write(), blocks


def water():
    """水面：轮脚下的水坑、接水箱里，加上小水轮那边的。返回一串四边形（四个角），dressing.pond 收进 pond_C。"""
    x0, x1, y0, y1, z0, z1 = BOX
    flat = lambda a, c, b, d, y: np.array([(a, y, c), (b, y, c), (b, y, d), (a, y, d)])
    return [flat(HUB[0] - POOL[0] - .15, POOL[1] - .15, HUB[0] + POOL[0] + .15, POOL[2] + .15, GROUND + .062),
            flat(HUB[0] + x0 + .02, z0 + .02, HUB[0] + x1 - .02, z1 - .02, y1 - .13)] + millwheel.water()


def streams():
    """竹筒到顶倒出来的水：几股细水帘，顶上有前冲，落进接水箱；小水轮那边的几股也在这里。"""
    chunks = []

    def sheet(start, push, floor, wide, dense, k):
        end = np.sqrt(2 * (start[1] - floor) / 9.0)
        t = np.linspace(0, end, 12)
        x = np.linspace(-.5, .5, 4)
        line = np.stack([start[0] + push[0] * t, start[1] - 4.5 * t * t, start[2] + push[2] * t], -1)
        side = unit(np.array([.866, 0, .5]))
        p = (line[:, None] + side * (x * wide)[None, :, None] * (1 - .35 * t / end)[:, None, None]).reshape(-1, 3)
        uv = np.stack([np.tile(x * wide, len(t)), np.repeat(t, len(x)) + k * .37], -1)
        c = np.stack([np.tile(1 - np.abs(x) * 2 * .9, len(t)), np.repeat(t / end * .34, len(x)), np.full(len(p), .11 + k * .19), np.full(len(p), dense)], -1)
        i, j = np.meshgrid(np.arange(len(t) - 1), np.arange(len(x) - 1), indexing="ij")
        q = (i * len(x) + j).reshape(-1)
        tri = np.concatenate([np.stack([q, q + 1, q + len(x)], -1), np.stack([q + 1, q + len(x) + 1, q + len(x)], -1)])
        chunks.append((geo.pack(p, np.tile(unit(np.array([.5, .25, -.866])), (len(p), 1)), c, uv, 1.0), tri))
    for k, (a, wide, dense) in enumerate(((78, .10, .55), (83.5, .15, .80), (90, .19, 1.0), (96.5, .16, .85), (102, .11, .6))):
        start = HUB + at(5.10, a, 0)
        start[2] = -72.16
        sheet(start, np.array([-.36, 0, .48]), BOX[3] - .13, wide, dense, k)
    millwheel.streams(sheet)
    v, t = geo.merge(chunks)
    return geo.save("fall_C_wheel", v, [t])


def main():
    for kind in ("wood_C_wheel_*", "stone_C_wheel_*"):
        for old in (geo.OUT / "mesh").glob(kind + ".bytes"):
            old.unlink()
    turning, small = wheel(), millwheel.turning(sys.modules[__name__])
    wood, stone, blocks = frame()
    geo.blocks("wheel", "C", blocks)
    spot, yaw = millwheel.seat()
    (geo.OUT / "wheel.json").write_text(json.dumps({"at": HUB.tolist(), "mill": np.round(spot, 4).tolist(), "yaw": round(yaw, 4)}), encoding="utf8")
    print("wheel", turning, small, "frame", wood, "kerb", stone, "streams", streams(), "blocks", len(blocks))


if __name__ == "__main__":
    main()
