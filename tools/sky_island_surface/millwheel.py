"""磨坊墙边的小水轮：一架上射式木轮，水从大水轮的接水箱顺着木槽过来，从槽口浇到轮顶上，轮子慢慢转。

旧件是个压扁的椭圆木饼，靠一条整块的木槽悬着。旧碰撞留在场景里，所以轮心、石墩、木槽的走向都照旧：
  wheel_C_mill.bytes   转的部分，原点在轴心；朝向与落点写进 out/wheel.json
  木槽、支架           进 waterwheel.py 的 wood_C_wheel_*
  石墩、水坑的围石     进 stone_C_wheel_*
  槽口浇下来的水       进 fall_C_wheel；水坑、木槽里的水面由 dressing.py 写进 pond_C
由 waterwheel.py 调用，不单独跑。
"""
import numpy as np
import shapely.geometry as sg

import carpentry
import geo
import masonry
from carpentry import plank, rope, sweep
from geo import unit

CENTRE = np.array([-199.10, 0, -66.29])                        # 磨坊正中
OUT, RIGHT, UP = unit(np.array([.925, 0, -.379])), unit(np.array([.379, 0, .925])), np.array([0, 1., 0])     # 正脸朝外、沿墙往右
HUB = (3.00, .675, 12.65)                                      # 轮心：离磨坊中线多远、往右多少、多高
WIDE, SOLE, RIM = .70, 1.96, 2.42                              # 半宽、鼓皮的半径、水斗外沿的半径
FLUME = (1.72, -5.20, 1.46, 15.20, .82, .50)                   # 木槽：中线离墙、起、止、槽底、内宽、帮高
SPOUT = (1.02, .62, 2.72)                                      # 槽口：往右多少、多宽、伸到哪
PIT = (1.44, 3.90, -2.44, 3.94, 10.27)                         # 水坑：前后、左右、水面


def at(out, right, y):
    return CENTRE + OUT * out + RIGHT * right + UP * y


def turning(helper):
    """转的部分。helper 是 waterwheel 模块（借它的弧形木与选色）。局部轴：x 沿墙往右，y 朝上，z 朝墙里。"""
    pile, rng = carpentry.Pile("wheel"), np.random.default_rng(909)
    axle, old, wet, spot, pick = helper.AXLE, helper.OLD, helper.WET, helper.at, helper.pick
    sweep(pile, [axle * -1.86, axle * 1.60], (.185, .185), "Sky_Wood", "mill/axle", 12, tint=pick(rng, old))
    sweep(pile, [axle * -.92, axle * .92], (.36, .36), "Sky_Wood", "mill/hub", 12, tint=pick(rng, wet))
    for z in (-.86, -.12, .12, .86):
        rope(pile, axle * z, axle, .355, "mill/hub/%s" % z)
    for z in (-1.08, 1.08):
        rope(pile, axle * z, axle, .185, "mill/axle/%s" % z)
    for s in (-WIDE, WIDE):
        side = np.sign(s)
        for i in range(8):
            a = i * 45 + 11
            ray, turn = spot(1, a, 0), unit(np.cross(axle, spot(1, a, 0)))
            plank(pile, ray * 1.20 + axle * (s + side * .01), ray, turn, axle, (1.74, .19, .095), "Sky_Wood", ("arm", s, i), tint=pick(rng, old))
            helper.felloe(pile, 1.96, 2.26, s - .10, s - .008, i * 45 + .3, i * 45 + 44.7, pick(rng, old), ("mill/rim", s, i, 0), 5)
            helper.felloe(pile, 1.96, 2.26, s + .008, s + .10, i * 45 + 22.8, i * 45 + 67.2, pick(rng, old), ("mill/rim", s, i, 1), 5)
            helper.felloe(pile, 1.08, 1.19, s + side * .058, s + side * .13, i * 45, i * 45 + 45, pick(rng, old), ("mill/hoop", s, i), 4)
            plank(pile, ray * 2.11 + axle * (s + side * .125), turn, ray, axle, (.46, .12, .05), "Sky_WoodDark", ("mill/cleat", s, i), tint=pick(rng, old) * .8)
    count = 20
    for i in range(count):
        a = 360 / count * i
        ray, turn = spot(1, a, 0), unit(np.cross(axle, spot(1, a, 0)))
        plank(pile, ray * (SOLE - .02), axle, turn, ray, (WIDE * 2 - .19, SOLE * 2 * np.pi / count - .012, .045), "Sky_Wood", ("sole", i), tint=pick(rng, wet) * .9)
        lean = unit(ray * .72 + turn * .69)                      # 水斗：斗口朝着下行那一侧往上敞
        foot = ray * (SOLE + .02)
        plank(pile, foot + lean * .27, axle, lean, unit(np.cross(axle, lean)), (WIDE * 2 - .02 - rng.uniform(0, .03), .54, .045), "Sky_Wood", ("bucket", i), tint=pick(rng, wet))
    v, t = geo.merge([(v, t) for v, t, _ in pile.rows])
    return geo.save("wheel_C_mill", v, [t])


def flume(pile, rng, helper):
    """木槽：三条底板、两层帮板、一道道箍架，末端在外侧开口，斜斜一段槽口伸到轮顶上。"""
    mid, x0, x1, low, wide, tall = FLUME
    pick, old, wet = helper.pick, helper.OLD, helper.WET
    gate, span, reach = SPOUT
    cuts = [x0, -3.05, -.85, x1]
    for k, (a, b) in enumerate(zip(cuts[:-1], cuts[1:])):
        for i in range(3):
            plank(pile, at(mid + (i - 1) * wide / 3, (a + b) / 2, low - .025), RIGHT, OUT, UP, (b - a - .008, wide / 3 - .008, .05), "Sky_Wood", ("race/floor", k, i), tint=pick(rng, wet))
        for e in (-1, 1):
            for i in range(2):
                p, q = a, b
                if e > 0 and k == 2:
                    q = gate - span / 2
                plank(pile, at(mid + e * (wide / 2 + .025), (p + q) / 2, low - .04 + (i + .5) * (tall + .04) / 2), RIGHT, UP, OUT, (q - p - .008, (tall + .04) / 2 - .008, .05), "Sky_Wood", ("race/side", k, e, i), tint=pick(rng, old if i else wet))
    short = x1 - gate - span / 2
    for i in range(2):
        plank(pile, at(mid + wide / 2 + .025, x1 - short / 2, low - .04 + (i + .5) * (tall + .04) / 2), RIGHT, UP, OUT, (short, (tall + .04) / 2 - .008, .05), "Sky_Wood", ("race/cheek", i), tint=pick(rng, old))
    for x in (x0 + .025, x1 - .025):
        for i in range(2):
            plank(pile, at(mid, x, low - .04 + (i + .5) * (tall - .04) / 2), OUT, UP, RIGHT, (wide, (tall - .04) / 2 - .008, .05), "Sky_Wood", ("race/end", x, i), tint=pick(rng, old))
    for k, x in enumerate((-5.02, -3.95, -3.05, -1.95, -.86, .20, 1.40)):                      # 箍架：底托、两根立柱、顶上一根拉木
        plank(pile, at(mid, x, low - .115), OUT, RIGHT, UP, (wide + .46, .13, .13), "Sky_WoodDark", ("race/bearer", k), tint=pick(rng, old) * .85)
        for e in (-1, 1):
            plank(pile, at(mid + e * (wide / 2 + .095), x, low + tall / 2 - .02), UP, RIGHT, OUT, (tall + .20, .10, .085), "Sky_WoodDark", ("race/stay", k, e), tint=pick(rng, old) * .9)
        plank(pile, at(mid, x, low + tall + .045), OUT, RIGHT, UP, (wide + .40, .10, .07), "Sky_WoodDark", ("race/tie", k), tint=pick(rng, old) * .9)
    # 槽口
    a, b = at(mid + wide / 2 - .02, gate, low - .03), at(reach, gate, low - .13)
    run = unit(b - a)
    long, lift = float(np.linalg.norm(b - a)), unit(np.cross(RIGHT, run))
    lift = lift if lift[1] > 0 else -lift
    for i in range(2):
        plank(pile, (a + b) / 2 + RIGHT * (i - .5) * span / 2, run, RIGHT, lift, (long, span / 2 - .006, .045), "Sky_Wood", ("spout/floor", i), tint=pick(rng, wet))
    for e in (-1, 1):
        plank(pile, (a + b) / 2 + RIGHT * e * (span / 2 + .02) + lift * .11, run, lift, RIGHT, (long, .27, .042), "Sky_Wood", ("spout/side", e), tint=pick(rng, old))
    plank(pile, b - run * .18 - lift * .085, RIGHT, run, lift, (span + .20, .10, .09), "Sky_WoodDark", ("spout/bearer",), tint=pick(rng, old) * .85)
    # 支架：四根立柱、两道横撑、斜撑；轴头那边墙上一块垫板
    posts = [(o, r) for o in (1.33, 2.04) for r in (-.65, -.12)]
    foot, head = 9.95, low - .18
    for i, (o, r) in enumerate(posts):
        plank(pile, at(o, r, (foot + head) / 2), UP, RIGHT, OUT, (head - foot, .19, .19), "Sky_Wood", ("tower/post", i), tint=pick(rng, old, .05))
    for y in (11.55, 13.35, 14.95):
        for o in (1.33 - .13, 2.04 + .055):
            if o > 1.5:
                plank(pile, at(o + .05, -.385, y), RIGHT, UP, OUT, (.86, .15, .07), "Sky_WoodDark", ("tower/girt", y, o), tint=pick(rng, old))
        for r in (-.65 - .125, -.12 + .125):
            plank(pile, at(1.685, r, y), OUT, UP, RIGHT, (1.0, .15, .07), "Sky_WoodDark", ("tower/tie", y, r), tint=pick(rng, old))
    for k, (y0, y1) in enumerate(((10.25, 11.45), (11.70, 13.25), (13.50, 14.85))):
        for r in (-.65 - .115, -.12 + .115):
            p, q = at(1.33, r, y0 if k % 2 else y1), at(2.04, r, y1 if k % 2 else y0)
            d = unit(q - p)
            plank(pile, (p + q) / 2, d, np.cross(RIGHT, d), RIGHT, (float(np.linalg.norm(q - p)) + .10, .11, .05), "Sky_Wood", ("tower/brace", k, r), tint=pick(rng, old))
    plank(pile, at(1.43, HUB[1], HUB[2]), RIGHT, UP, OUT, (.86, .80, .09), "Sky_WoodDark", ("bearing/plate",), tint=pick(rng, old))
    # 大水轮的后架上搭一根横梁，托住木槽的起头
    c = at(mid, x0 + .08, low - .115)
    plank(pile, np.array([c[0] + .06, c[1] - .13, c[2]]), np.array([1., 0, 0]), np.array([0, 0, 1.]), UP, (1.62, .15, .14), "Sky_WoodDark", ("race/ledger",), tint=pick(rng, old, .05))


def pier(stones):
    """轮轴外头那座石墩：两级，顶上凿出轴窝；水坑的围石。返回围石的碰撞盒：四十厘米高，人迈不过去。"""
    import bodies
    import bodyprops

    def block(low, high, y0, y1, key):
        """上下两个矩形之间的一块：low、high 是 (前后, 左右) 的范围。"""
        ring = lambda q, y: [at(q[0], q[2], y), at(q[1], q[2], y), at(q[1], q[3], y), at(q[0], q[3], y)]
        tri = bodyprops.hewn(ring(low, y0), ring(high, y1))
        bodies.stonework(lambda kind, sid: stones, "C", "Mill", bodies.Shell(0, "stone", tri, None, np.full(len(tri), 9.0), np.ones(3)), ("mill/pier", key))
    block((4.00, 4.96, -.72, 1.78), (4.06, 4.90, -.66, 1.68), 9.96, 10.76, 0)
    block((4.12, 4.88, -.48, 1.62), (4.18, 4.82, -.14, 1.38), 10.76, 12.40, 1)
    for i, (a, b) in enumerate(((-.02, HUB[1] - .20), (HUB[1] + .20, 1.30))):
        block((4.20, 4.76, a, b), (4.22, 4.74, a + .02, b - .02), 12.40, 12.72, 2 + i)
    o0, o1, r0, r1, _ = PIT
    flat = lambda pts: sg.Polygon([at(o, r, 0)[[0, 2]] for o, r in pts])
    rng = np.random.default_rng(66)
    rows = [((o1 - .02, o1 + .28), (-2.26, -.76)), ((o1 - .02, o1 + .28), (1.82, r1 - .10)), ((o0, 2.86), (r0 - .16, r0 + .14)), ((o0, 2.84), (r1 - .14, r1 + .16))]
    for k, ((a, b), (c, d)) in enumerate(rows):
        along = b - a if b - a > d - c else d - c
        count = max(1, int(round(along / .52)))
        cut = np.linspace(0, 1, count + 1)
        cut[1:-1] += rng.uniform(-.10, .10, count - 1) / count
        for i in range(count):
            p, q = cut[i], cut[i + 1]
            box = (a + (b - a) * p, a + (b - a) * q, c, d) if b - a > d - c else (a, b, c + (d - c) * p, c + (d - c) * q)
            masonry.slabs(stones, flat([(box[0], box[2]), (box[1], box[2]), (box[1], box[3]), (box[0], box[3])]), 10.0 + rng.uniform(.38, .44), ("mill/kerb", k, i), drop=.52, bevel=.045, moss=.75, base=masonry.LIME * .84)
    return [dict(name="MillKerb%d" % k, at=at((a + b) / 2, (c + d) / 2, 10.17), axes=(OUT, UP, RIGHT), size=(b - a, .50, d - c)) for k, ((a, b), (c, d)) in enumerate(rows)]


def water():
    """水坑、木槽里的水面：四个角（顺着 前左、前右、后右、后左）。"""
    o0, o1, r0, r1, y = PIT
    mid, x0, x1, low, wide, tall = FLUME
    quad = lambda a, b, c, d, h: np.array([at(b, c, h), at(b, d, h), at(a, d, h), at(a, c, h)])
    return [quad(o0, o1, r0, r1, y), quad(mid - wide / 2, mid + wide / 2, x0 + .05, x1 - .05, low + .24)]


def streams(sheet):
    """槽口浇到轮顶的一股、下行那侧水斗漏下来的几股。sheet(起点, 水平初速, 落到多高, 宽, 浓, 相位)。"""
    gate, span, reach = SPOUT
    top = FLUME[3] - .06
    for k, (d, wide, dense) in enumerate(((-.17, .22, .85), (.02, .26, 1.0), (.19, .20, .8))):
        sheet(at(reach - .02, gate + d, top), OUT * .55 + RIGHT * .15, HUB[2] + RIM - .24, wide, dense, k)
    for k, (a, wide, dense) in enumerate(((22, .18, .55), (4, .26, .85), (-14, .22, .9), (-31, .16, .7))):
        r = RIM - .04
        p = at(HUB[0] + .28 * (-1) ** k, HUB[1] + np.cos(np.radians(a)) * r, HUB[2] + np.sin(np.radians(a)) * r)
        sheet(p, RIGHT * .10, PIT[4], wide, dense, 3 + k)


def seat():
    """转的部分摆在哪、朝哪。"""
    return at(*HUB), float(np.degrees(np.arctan2(-OUT[0], -OUT[2])))
