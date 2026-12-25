"""仓房的木板墙：青穗梯田两栋农仓、一栋谷仓。由 facade.py 调用（件写进同一堆木件里）。

旧模型的墙是一整张贴图，正面大片空白，谷仓那面的板缝还拉成了一把扇子。这里照旧墙拟合出来的平面重钉一遍：
竖板一条条钉（宽窄、深浅、缝），上下压横梁，角上立柱、斜撑，再开装货口、草料门、带窗扇的窗，山尖上伸一根吊草梁。
全部贴着旧墙，几厘米厚；只有七米高处的吊草梁往外伸出不到一米。墙前的护栏、棚子都还是旧件。
坐标与 facade.py 一致：站在外面正看这面墙，x 往右、y 是世界高度、z 往外。
"""
import numpy as np

import carpentry
from geo import unit

GREY = np.array([1.02, .92, .80])                              # 晒旧的竖板；一条一条再错开深浅
CREAM = np.array([1.42, 1.50, 1.62])                           # 门框线刷的旧白灰
DARK = "Sky_WoodDark"


def edge(line, x):
    """屋檐折线在 x 处的高度。"""
    return np.interp(x, [p[0] for p in line], [p[1] for p in line])


def siding(here, plane, pile, x0, x1, low, line, key, rng, tone=GREY, holes=(), lift=.022, wide=.27):
    """竖板。line 是上沿折线，holes 是门窗洞 (x0, x1, y0, y1)：板子到洞边断开。"""
    a, b, n = here.axes(plane)
    count = max(3, int(round((x1 - x0) / wide)))
    cut = np.linspace(x0, x1, count + 1)
    cut[1:-1] += rng.normal(0, .016, count - 1)
    for k in range(count):
        c, w = (cut[k] + cut[k + 1]) / 2, cut[k + 1] - cut[k]
        top = float(min(edge(line, cut[k]), edge(line, cut[k + 1])))
        spans = [(low - rng.uniform(0, .03), top)]
        for h in holes:
            if h[0] - .01 < c < h[1] + .01:
                spans = [q for s in spans for q in ((s[0], min(s[1], h[2])), (max(s[0], h[3]), s[1])) if q[1] - q[0] > .12]
        shade = tone * np.exp(rng.normal(0, .13)) * np.exp(rng.normal(0, .030, 3))
        shade = shade * (.72 if rng.random() < .07 else 1.18 if rng.random() > .93 else 1)
        for j, (s, e) in enumerate(spans):
            carpentry.plank(pile, here.at(plane, c, (s + e) / 2, lift + rng.uniform(0, .010)), b, a, n, (e - s, w - .013, .036), "Sky_Wood", (key, "side", k, j), tint=np.clip(shade, .05, 1.9))


def bar(here, plane, pile, p, q, wide, thick, z, key, tone="Sky_Wood", tint=None):
    """从 p 到 q 的一根方料（都是墙面坐标），z 是它中心离墙多远。"""
    a, b, n = here.axes(plane)
    p, q = np.asarray(p, float), np.asarray(q, float)
    run = q - p
    along = unit(a * run[0] + b * run[1])
    carpentry.plank(pile, here.at(plane, (p[0] + q[0]) / 2, (p[1] + q[1]) / 2, z), along, unit(np.cross(n, along)), n, (float(np.linalg.norm(run)), wide, thick), tone, key, tint=tint)


def leaf(here, plane, pile, box, paint, key, rng, z=.040, cross=True):
    """一扇板门：竖板打底，四边加框，中间一道横档，两格各一道斜撑，铁活页。"""
    x0, x1, y0, y1 = box
    a, b, n = here.axes(plane)
    count = max(3, int(round((x1 - x0) / .24)))
    w = (x1 - x0) / count
    for k in range(count):
        carpentry.plank(pile, here.at(plane, x0 + w * (k + .5), (y0 + y1) / 2, z), b, a, n, (y1 - y0, w - .010, .042), "Sky_Wood", (key, "leaf", k), tint=np.array(paint) * rng.uniform(.84, 1.10))
    rail = CREAM * rng.uniform(.90, 1.02)                                   # 框和斜撑刷旧白灰，跟门板分得开
    mid = y0 + (y1 - y0) * .52
    for i, x in enumerate((x0 + .065, x1 - .065)):
        bar(here, plane, pile, (x, y0 + .01), (x, y1 - .01), .13, .040, z + .040, (key, "stile", i), tint=rail)
    for i, y in enumerate((y0 + .07, mid, y1 - .07)):
        bar(here, plane, pile, (x0 + .13, y), (x1 - .13, y), .14, .036, z + .038, (key, "rail", i), tint=rail)
    if cross:
        for i, (low, high) in enumerate(((y0 + .14, mid - .07), (mid + .07, y1 - .14))):
            bar(here, plane, pile, (x0 + .15, low + .02), (x1 - .15, high - .02), .105, .030, z + .036, (key, "brace", i), tint=rail * .94)


def straps(here, plane, pile, x, side, ys, long, z, key):
    """门上的铁活页：一条黑铁压着门板。"""
    for i, y in enumerate(ys):
        bar(here, plane, pile, (x, y), (x + side * long, y), .055, .016, z, (key, "strap", i), tone=DARK, tint=(.26, .26, .28))


def opening(here, plane, pile, box, key, wide=.17):
    """门洞的框：两根立框、一根过梁、一道门槛。"""
    x0, x1, y0, y1 = box
    for i, x in enumerate((x0 - wide / 2, x1 + wide / 2)):
        bar(here, plane, pile, (x, y0 - .06), (x, y1 + .02), wide, .10, .068, (key, "jamb", i), tone=DARK)
    bar(here, plane, pile, (x0 - wide - .10, y1 + wide * .58), (x1 + wide + .10, y1 + wide * .58), wide * 1.2, .13, .080, (key, "head"), tone=DARK)
    bar(here, plane, pile, (x0 - wide - .06, y0 - .075), (x1 + wide + .06, y0 - .075), .15, .16, .090, (key, "sill"), tone=DARK)


def hoist(here, plane, pile, x, y, reach, drop, key):
    """吊草梁：从山尖伸出来的一根方木，端头一个木滑轮，垂一截麻绳和铁钩。"""
    a, b, n = here.axes(plane)
    carpentry.plank(pile, here.at(plane, x, y, reach / 2 - .06), n, a, b, (reach + .12, .17, .20), DARK, (key, "beam"), warp=.008)
    root, tip = here.at(plane, x, y - .46, .05), here.at(plane, x, y - .08, reach * .55)
    along = unit(tip - root)
    carpentry.plank(pile, (root + tip) / 2, along, a, unit(np.cross(along, a)), (float(np.linalg.norm(tip - root)), .10, .11), DARK, (key, "knee"))
    end = here.at(plane, x, y - .22, reach - .14)
    carpentry.sweep(pile, [end - a * .05, end + a * .05], .105, "Sky_Wood", (key, "wheel"), sides=12, every=.05)
    for i, s in enumerate((-1, 1)):
        carpentry.plank(pile, end + a * s * .066 + b * .03, b, n, a, (.30, .07, .018), DARK, (key, "cheek", i), tint=(.26, .26, .28))
    top = end + n * .10
    carpentry.sweep(pile, [top, top - b * drop * .5, top - b * drop], .021, "rope", (key, "fall"), sides=6, bow=.02, every=.25)
    hook = [top - b * drop, top - b * (drop + .10), top - b * (drop + .17) + n * .05, top - b * (drop + .14) + n * .11, top - b * (drop + .07) + n * .11]
    carpentry.sweep(pile, hook, .018, DARK, (key, "hook"), sides=6, tint=(.26, .26, .28), every=.04)


def wheel(here, plane, pile, x, y, radius, key):
    """挂在墙上的旧车轮。"""
    a, b, n = here.axes(plane)
    c = here.at(plane, x, y, .105)
    ang = np.linspace(0, 2 * np.pi, 33)
    carpentry.sweep(pile, [c + (a * np.cos(t) + b * np.sin(t)) * radius for t in ang], .040, "Sky_Wood", (key, "rim"), sides=6, caps=(False, False), every=.10)
    carpentry.sweep(pile, [c - n * .05, c + n * .07], .085, DARK, (key, "hub"), sides=10, every=.06)
    for k in range(8):
        t = k * np.pi / 4 + .2
        carpentry.sweep(pile, [c + (a * np.cos(t) + b * np.sin(t)) * .07, c + (a * np.cos(t) + b * np.sin(t)) * (radius - .02)], .024, "Sky_Wood", (key, "spoke", k), sides=6, caps=(False, False))


def coil(here, plane, pile, x, y, radius, key):
    """挂在木钉上的一盘麻绳。"""
    a, b, n = here.axes(plane)
    carpentry.sweep(pile, [here.at(plane, x, y, .04), here.at(plane, x, y + .03, .20)], .022, DARK, (key, "peg"), sides=6)
    for k in range(3):
        c = here.at(plane, x + .015 * (k - 1), y - radius * .92, .075 + .030 * k)
        ang = np.linspace(0, 2 * np.pi, 25) + k * .4
        carpentry.sweep(pile, [c + a * np.cos(t) * radius * (.80 + .05 * k) + b * np.sin(t) * radius * 1.06 for t in ang], .021, "rope", (key, "loop", k), sides=6, caps=(False, False), every=.09)


def fork(here, plane, pile, x, y, long, lean, key):
    """靠墙的草叉：长柄，三根铁齿。"""
    a, b, n = here.axes(plane)
    d = unit(b * np.cos(lean) + a * np.sin(lean))
    side = unit(np.cross(n, d))
    foot = here.at(plane, x, y, .10)
    neck = foot + d * long
    carpentry.sweep(pile, [foot, neck], .020, "Sky_Wood", (key, "shaft"), sides=6, bow=.012)
    carpentry.sweep(pile, [neck - side * .10, neck + side * .10], .013, DARK, (key, "yoke"), sides=6, tint=(.30, .30, .32))
    for k in (-1, 0, 1):
        carpentry.sweep(pile, [neck + side * .10 * k, neck + side * .11 * k + d * .16 + n * .02, neck + side * .10 * k + d * .34], [.013, .010, .005], DARK, (key, "tine", k), sides=5, tint=(.30, .30, .32), every=.08)


def farm(here, front, spec, key, pile, rng):
    """农仓：石脚上一层竖板墙，正中一对装货门，两边斜撑；折线屋檐下一扇草料门，梁头吊着滑轮。"""
    plane = np.array([3.737, 0, 0])
    peak = np.array([3.762, 0, 0])                                        # 旧山尖中间往里凹了一折，新板子一直到顶都是平的
    paint = np.array(spec["paint"][key[3] % len(spec["paint"])])
    line = [(-3.15, 14.62), (-2.0, 16.85), (.55, 18.40), (3.05, 16.85), (4.15, 14.62)]
    gate = (-.90, 1.94, 11.40, 13.92)
    siding(here, plane, pile, -2.68, 3.78, 11.24, [(-9, 14.56), (9, 14.56)], (key, "low"), rng, holes=[(gate[0] - .10, gate[1] + .10, 11.0, gate[3] + .10)])
    opening(here, plane, pile, gate, (key, "gate"))
    mid = (gate[0] + gate[1]) / 2
    for i, (x0, x1) in enumerate(((gate[0] + .012, mid - .008), (mid + .008, gate[1] - .012))):
        leaf(here, plane, pile, (x0, x1, gate[2], gate[3]), paint, (key, "leaf", i), rng)
        straps(here, plane, pile, x0 if i == 0 else x1, 1 if i == 0 else -1, (gate[2] + .34, gate[3] - .34), .62, .104, (key, "leaf", i))
    bar(here, plane, pile, (mid - .34, gate[2] + 1.18), (mid + .34, gate[2] + 1.18), .11, .06, .125, (key, "latch"), tone=DARK)
    for i, x in enumerate((-3.075, -2.775, 3.865, 4.135)):                   # 角柱：两条板并着，盖住旧柱子上拉花的贴图
        bar(here, plane, pile, (x, 11.06), (x, 14.60), .29 if i < 2 else .26, .08, .160, (key, "corner", i), tint=GREY * rng.uniform(.80, .98))
    bar(here, plane, pile, (-2.64, 11.16), (3.74, 11.16), .22, .12, .085, (key, "plate"), tone=DARK)
    for i, (p, q) in enumerate((((-2.56, 11.34), (-1.20, 14.40)), ((3.66, 11.34), (2.24, 14.40)))):
        bar(here, plane, pile, p, q, .18, .055, .066, (key, "brace", i))
    bar(here, plane, pile, (-3.26, 14.62), (4.32, 14.62), .28, .20, .150, (key, "girt"), tone=DARK)
    coil(here, plane, pile, -1.86, 13.55, .24, (key, "coil"))
    # 山尖
    loft = (.02, 1.08, 15.28, 16.72)
    siding(here, peak, pile, -2.96, 3.98, 14.74, [(x, y + .14) for x, y in line], (key, "high"), rng, holes=[(loft[0] - .08, loft[1] + .08, loft[2] - .08, loft[3] + .08)])
    opening(here, peak, pile, loft, (key, "loft"), wide=.13)
    leaf(here, peak, pile, (loft[0] + .01, loft[1] - .01, loft[2], loft[3]), paint, (key, "hatch"), rng, cross=False)
    straps(here, peak, pile, loft[0] + .01, 1, (loft[2] + .24, loft[3] - .24), .52, .100, (key, "hatch"))
    for i in range(4):                                                    # 封檐板顺着折线屋檐
        (x0, y0), (x1, y1) = line[i], line[i + 1]
        bar(here, peak, pile, (x0, y0 - .16), (x1, y1 - .16), .22, .05, .075, (key, "barge", i), tone=DARK)
    hoist(here, peak, pile, .55, 17.62, 1.00, 1.05, (key, "hoist"))
    fork(here, plane, pile, 3.02, 11.32, 1.55, -.10, (key, "fork"))


def barn(here, front, spec, key, pile, rng, box):
    """谷仓：一整面大山墙。一道横梁分上下，下面立柱、斜撑和两扇窗，中间挂旧车轮和农具，上面草料门和吊草梁。"""
    plane, _ = front.fit(box)
    a, b, n = here.axes(plane)
    left = lambda x: 16.42 + (x + .2) * .43
    right = lambda x: 16.42 - (x + .2) * .40
    line = [(-6.95, left(-6.95)), (-.2, 16.42), (7.0, right(7.0))]
    paint = np.array(spec["paint"][0])
    level = 13.02
    windows = [b for b in spec["window"]]
    siding(here, plane, pile, -6.95, 7.0, 10.02, [(x, min(y, level)) for x, y in ((-6.95, line[0][1]), (-6.6, level), (6.6, level), (7.0, line[2][1]))], (key, "low"), rng, holes=[(w[0] - .03, w[1] + .03, w[2] - .03, w[3] + .03) for w in windows])
    bar(here, plane, pile, (-6.95, 10.16), (7.0, 10.16), .24, .10, .080, (key, "plate"), tone=DARK)
    posts = (-6.70, -2.62, 2.42, 6.76)
    for i, x in enumerate(posts):
        bar(here, plane, pile, (x, 10.05), (x, 12.98), .24, .11, .088, (key, "post", i), tone=DARK)
    for i, (p, q) in enumerate((((-2.42, 11.10), (-1.30, 12.86)), ((2.22, 11.10), (1.10, 12.86)))):
        bar(here, plane, pile, p, q, .16, .06, .068, (key, "brace", i))
    lift = plane + np.array([.035, 0, 0])                                 # 上半面压在下半面外头，雨水不往里灌
    loft = (-.78, .62, 13.52, 15.12)
    siding(here, lift, pile, -6.72, 6.76, level + .04, [(x, y - .20) for x, y in line], (key, "high"), rng, holes=[(loft[0] - .08, loft[1] + .08, loft[2] - .08, loft[3] + .08)])
    bar(here, plane, pile, (-6.92, level), (6.96, level), .26, .18, .125, (key, "girt"), tone=DARK)
    opening(here, lift, pile, loft, (key, "loft"), wide=.14)
    middle = (loft[0] + loft[1]) / 2
    for i, (x0, x1) in enumerate(((loft[0] + .01, middle - .006), (middle + .006, loft[1] - .01))):
        leaf(here, lift, pile, (x0, x1, loft[2], loft[3]), paint, (key, "hatch", i), rng, cross=False)
        straps(here, lift, pile, x0 if i == 0 else x1, 1 if i == 0 else -1, (loft[2] + .26, loft[3] - .26), .40, .100, (key, "hatch", i))
    hoist(here, lift, pile, middle, 15.62, .92, .95, (key, "hoist"))
    wheel(here, plane, pile, -.62, 12.02, .52, (key, "wheel"))
    coil(here, plane, pile, .60, 12.42, .22, (key, "coil"))
    fork(here, plane, pile, 1.62, 11.12, 1.35, .08, (key, "fork"))
    return plane


def boards(here, plane, pile, x0, x1, y0, y1, joints, key, rng):
    """横着钉的矮墙板。joints 是每一排的接头位置，上下错开；None 就是一整条。"""
    a, b, n = here.axes(plane)
    cut = np.linspace(y0, y1, len(joints) + 1)
    for k, seam in enumerate(joints):
        ends = [x0, x1] if seam is None else [x0, seam, x1]
        for j, (s, e) in enumerate(zip(ends, ends[1:])):
            shade = GREY * np.exp(rng.normal(0, .13)) * np.exp(rng.normal(0, .030, 3))
            at = here.at(plane, (s + e) / 2, (cut[k] + cut[k + 1]) / 2, .022 + rng.uniform(0, .010))
            carpentry.plank(pile, at, a, b, n, (e - s - .010, cut[k + 1] - cut[k] - .014, .036), "Sky_Wood", (key, "board", k, j), tint=np.clip(shade, .05, 1.9))


def shed_end(here, pile, key, rng):
    """农仓披屋朝路的那一头：半人高的横板墙，两根立柱，棚顶下一根斜梁。"""
    plane = np.array([2.446, 0, 0])
    boards(here, plane, pile, -5.38, -3.24, 10.03, 11.50, (None, None, None, None), (key, "low"), rng)
    for i, (x, wide, z, top) in enumerate(((-5.49, .37, .045, 13.04), (-3.86, .30, .115, 13.72))):
        bar(here, plane, pile, (x, 9.97), (x, top), wide, .09, z, (key, "post", i), tone=DARK)
    bar(here, plane, pile, (-5.66, 11.56), (-3.24, 11.56), .11, .20, .030, (key, "cap"), tone=DARK)
    bar(here, plane, pile, (-5.68, 13.00), (-3.28, 13.90), .18, .08, .090, (key, "rafter"), tone=DARK)
    bar(here, plane, pile, (-5.28, 12.40), (-4.62, 13.26), .12, .06, .050, (key, "knee"))
    return plane


def shed_side(here, pile, key, rng):
    """披屋的长边：矮墙、立柱、横梁和斜撑都是敞着的；再把它和正面之间那一截仓墙钉上竖板。"""
    plane = np.array([5.665, 0, 0])
    boards(here, plane, pile, -2.44, 2.16, 10.03, 11.50, (-.62, .74, -.30, .46), (key, "low"), rng)
    for i, (x, wide) in enumerate(((-2.57, .34), (2.335, .40))):
        bar(here, plane, pile, (x, 9.97), (x, 13.04), wide, .09, .045, (key, "post", i), tone=DARK)
    bar(here, plane, pile, (-2.76, 11.56), (2.54, 11.56), .11, .22, .030, (key, "cap"), tone=DARK)
    bar(here, plane, pile, (-3.00, 13.16), (2.80, 13.16), .26, .10, .035, (key, "plate"), tone=DARK)
    for i, (p, q) in enumerate((((-2.40, 12.28), (-1.60, 13.06)), ((2.12, 12.28), (1.32, 13.06)))):
        bar(here, plane, pile, p, q, .12, .06, .020, (key, "knee", i))
    wall, corner = np.array([3.150, 0, 0]), np.array([3.236, 0, 0])
    siding(here, wall, pile, 2.50, 3.48, 11.14, [(-9, 14.24), (9, 14.24)], (key, "side"), rng)
    bar(here, corner, pile, (3.665, 11.06), (3.665, 14.52), .39, .06, .030, (key, "corner"), tint=GREY * rng.uniform(.80, .98))
    bar(here, wall, pile, (2.50, 11.16), (3.47, 11.16), .20, .10, .070, (key, "sole"), tone=DARK)
    return plane


def dress(here, front, spec, key, pile, rng):
    """按 spec["barn"] 出一面仓房墙；谷仓的窗要回到 facade 去装玻璃，返回它的墙面。"""
    if spec["barn"].startswith("shed"):
        return dict(shed_end=shed_end, shed_side=shed_side)[spec["barn"]](here, pile, key, rng)
    if spec["barn"] == "farm":
        farm(here, front, spec, key, pile, rng)
        return np.array([3.737, 0, 0])
    return barn(here, front, spec, key, pile, rng, spec["fit"])
