"""货箱、沙袋掩体、矮石墙、花箱、板车、货摊、旗杆、街灯的造形，由 restock.py 写盘。

位置、朝向、轮廓照旧件（碰撞就是旧模型的表面，外形不许超出一掌），每一只按自己的编号换花样：漆色、货物、花、磨损都不同。
桶、箱、绳盘、菜筐这些零件 relics.py、landmarks.py、loot.py 也借着用。
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import produce  # noqa: E402
import warekit  # noqa: E402
from lifekit import CANVAS, CORAL, DEEP, GOLD, IRON, IVORY, LINEN, PALE, TAU, TEAL, X, Y, Z, carrot, crate, jug, log, pennant, sack, soil, unit, wheel  # noqa: E402
from warekit import BARE, CHALK, DARK, LIGHT, LIME, WOOD  # noqa: E402

cloth = lambda c, k=1.0: np.asarray(c, float) / CANVAS * k
TONE = {k: np.array(v) for k, v in carpentry.TONE.items()}
FABRIC = [CORAL * .85, TEAL * 1.35, LINEN, np.array([.46, .33, .12]), PALE * .8, np.array([.30, .10, .085])]


# ================================================================ 桶、箱、绳
def keg(s, at, r, h, tone=WOOD, count=14, hoop=IRON * 1.5, lid=.05, bung=True):
    """木桶：一片片桶板、四道铁箍、凹进去的桶盖。"""
    at = np.asarray(at, float)
    slot = .07
    shade = np.exp(s.rng.normal(0, .12, count))
    turns = np.r_[((np.arange(count)[:, None] + np.array([0, slot, 1 - slot])[None]) / count * TAU).ravel(), TAU]
    which = lambda a: np.clip((np.mod(a, TAU - 1e-9) / TAU * count + 1e-6).astype(int), 0, count - 1)
    joint = lambda a: np.isclose(np.mod(a / TAU * count + 1e-6, 1), 0, atol=1e-4)
    base = TONE[tone]
    look = lambda q, a: base * (np.where(joint(a), .30, shade[which(a)]) * (.80 + .22 * np.clip(q / h * 3, 0, 1)))[..., None]
    prof = [(0, r * .80), (h * .10, r * .87), (h * .30, r * .97), (h * .5, r), (h * .70, r * .97), (h * .90, r * .87), (h, r * .80)]
    s.lathe("wood", at, prof, look, wave=lambda q, a: np.broadcast_to(1 - .030 * joint(a), (len(q), a.shape[1])), ao=lambda q, a: np.broadcast_to(np.where(joint(a), .45, 1.0), (len(q), a.shape[1])), turns=turns, fine=2, upright=True)
    s.lathe("wood", at, [(h, r * .80), (h, r * .74), (h - lid, r * .73)], lambda q, a: base * 1.15 * (np.where(joint(a), .5, shade[which(a)]))[..., None], turns=turns, fine=1)
    fat = lambda q: float(np.interp(q, [p[0] / h for p in prof], [p[1] for p in prof]))
    for q, wide in ((.085, .052), (.27, .046), (.73, .046), (.915, .052)):
        s.lathe("brass", at + Y * q * h, [(-wide / 2, fat(q - wide / 2 / h) - .01), (-wide / 2, fat(q - wide / 2 / h) + .012), (wide / 2, fat(q + wide / 2 / h) + .012), (wide / 2, fat(q + wide / 2 / h) - .01)], hoop, 40, fine=1, sharp=10)
        a = s.rng.random() * TAU
        s.stud(at + [np.cos(a) * (fat(q) + .012), q * h, np.sin(a) * (fat(q) + .012)], (np.cos(a), 0, np.sin(a)), .016, hoop * 1.2)
    if bung:
        planks(s, at + Y * (h - lid - .015), r * .735, 5, tone)
    return fat


def planks(s, at, r, count, tone=WOOD, thick=.030, turn=None, kind="wood"):
    """几块板拼成的圆面（桶盖、木盘）。"""
    turn = s.rng.random() * 3 if turn is None else turn
    axes = np.stack([[np.cos(turn), 0, np.sin(turn)], [np.sin(turn), 0, -np.cos(turn)], [0, 1, 0]])
    cut = np.linspace(-1, 1, count + 1) * r
    for a, b in zip(cut[:-1] + .004, cut[1:] - .004):
        y = np.linspace(a, b, 5)
        half = np.sqrt(np.maximum(r ** 2 - y ** 2, 1e-6))
        outline_ = np.concatenate([np.stack([half, y], -1), np.stack([-half, y], -1)[::-1]])
        s.plate(kind, outline_, -thick / 2, thick / 2, TONE[tone] * np.exp(s.rng.normal(0, .10)), .006, axes=axes, at=at)


def rope_coil(s, at, r, turns=3, thick=.026, up=2):
    """一盘绳：外圈两层，一圈挨一圈，绳头从最外圈甩出来一小截。"""
    a = np.linspace(0, TAU * turns, turns * 16 + 1)
    for k in range(up):
        q = r - thick * 2.0 * a / TAU - k * thick
        p = np.stack([np.cos(a + k) * q, np.full(len(a), thick * (1 + 1.8 * k)) + s.rng.normal(0, thick * .12, len(a)), np.sin(a + k) * q], -1)
        if k == up - 1:
            p = np.concatenate([p[:1] + (p[0] - p[1]) * 1.6 + (p[0] * [1, 0, 1]) * .22 - Y * thick * 1.2 * k, p])
        s.tube("wood", np.asarray(at, float) + p, thick, np.array(TONE["rope"]) * np.exp(s.rng.normal(0, .06)) * (1 - .10 * k), 6, max(.045, r * .22), ao=np.array([.92, .96][k % 2]))


def stencil(s, at, look, r, tint=IVORY * .75):
    """箱面上刷的船记：一个圈里一片帆。"""
    look = unit(np.asarray(look, float))
    side = unit(np.cross(Y, look))
    at = np.asarray(at, float) + look * .004
    ring = np.arange(17) / 16 * TAU
    out = (np.cos(ring)[:, None] * side + np.sin(ring)[:, None] * Y)
    s.face("fruit", np.stack([at + out * r, at + out * r * .84]), tint, None, .95, out=look, wrap=True)
    for tri in (((-.05, -.42), (-.05, .55), (-.62, -.42)), ((.08, -.42), (.08, .30), (.52, -.42))):
        q = at + np.array([side * u * r + Y * v * r for u, v in tri])
        s.add("fruit", q, np.tile(look, (3, 1)), np.array([[0, 1, 2]]) if np.cross(q[1] - q[0], q[2] - q[0]) @ look > 0 else np.array([[0, 2, 1]]), tint, None, .95)
    u = np.linspace(-.62, .62, 7)
    s.face("fruit", np.stack([at + side * (u * r)[:, None] + Y * ((-.52 - .16 * (1 - (u / .62) ** 2)) * r)[:, None], at + side * (u * r)[:, None] - Y * .52 * r]), tint, None, .95, out=look)


def fill(s, w, d, y, what):
    """箱口里露出来的货。原点在箱底中心，y 是货面的高。"""
    if what == "apple":
        r = .070
        n, m = int(w * .92 / r / 2), int(d * .92 / r / 2)
        for i in range(n):
            for j in range(m):
                if s.rng.random() < .10:
                    continue
                s.crop(produce.apple, (0, 0, 0, 1.0), r * s.rng.uniform(.92, 1.08), 0 if (i * 3 + j) % 5 else 1, at=((i - (n - 1) / 2) * r * 2.0 + s.rng.normal(0, .010), y + s.rng.uniform(-.02, .035), (j - (m - 1) / 2) * r * 2.0 + s.rng.normal(0, .010)))
    elif what == "cabbage":
        r = min(w, d) * .23
        for i in (-1, 1):
            for j in (-1, 1):
                s.crop(produce.cabbage, (0, 0), r * s.rng.uniform(.92, 1.08), at=(i * w * .235, y - r * .25, j * d * .235))
        s.crop(produce.cabbage, (0, 0), r * .95, at=(s.rng.normal(0, .02), y + r * .85, s.rng.normal(0, .02)))
    elif what == "loaf":
        for i in range(3):
            s.crop(produce.loaf, (0, 0, 0), s.rng.normal(0, .15), at=((i - 1) * w * .28, y - .01, s.rng.normal(0, .02)), size=min(1.0, d * 1.25))
    elif what == "bottle":
        for i in range(3):
            for j in range(2):
                x, z = (i - 1) * w * .29, (j - .5) * d * .42
                tint = (np.array([.05, .17, .10]), np.array([.20, .085, .025]), np.array([.06, .13, .17]))[(i + j) % 3]
                s.lathe("fruit", (x, y - .20, z), [(0, .02), (0, .055), (.20, .058), (.26, .030), (.34, .022), (.355, .026), (.37, .022), (.37, .004)], tint, 12, fine=2)
                s.lathe("fruit", (x, y + .165, z), [(0, .02), (.03, .019), (.032, .003)], (.48, .33, .17), 8, fine=1)
        straw(s, (0, y - .04, 0), w * .42, d * .40, 26)
    elif what == "straw":
        straw(s, (0, y, 0), w * .44, d * .42, 46)
    else:                                                    # 一捆捆布
        for i in range(3):
            tint = FABRIC[(s.count + i * 2) % len(FABRIC)]
            roll(s, ((i - 1) * w * .29, y + .02, -d * .40), ((i - 1) * w * .29, y + .02, d * .40), w * .135, tint)


def straw(s, at, w, d, count):
    """垫箱的干草。"""
    for i in range(count):
        a = s.rng.random() * TAU
        q = np.asarray(at, float) + [s.rng.uniform(-w, w), s.rng.uniform(-.01, .05), s.rng.uniform(-d, d)]
        e = np.array([np.cos(a), s.rng.normal(0, .25), np.sin(a)]) * s.rng.uniform(.06, .13)
        s.tube("fruit", [q - e, q + Y * .015, q + e], .0075, np.array([.62, .44, .15]) * s.rng.uniform(.7, 1.15), 3, .3, ends=False)


def roll(s, a, b, r, tint):
    """一匹卷起来的布，两头看得见一圈圈。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = unit(b - a)
    side = unit(np.cross(d, Y))
    up = np.cross(side, d)
    t = np.arange(19) / 18 * TAU
    h = np.linspace(0, 1, 5)
    ring = np.cos(t)[:, None] * side + np.sin(t)[:, None] * up
    s.face("cloth", a + d * (h * np.linalg.norm(b - a))[:, None, None] + ring[None] * r, cloth(tint), np.stack(np.broadcast_arrays(h[:, None] * .5, t[None] * r), -1), np.clip(.70 + .32 * np.sin(t), .4, 1)[None], out=ring[None], wrap=True)
    for end, look in ((a, -d), (b, d)):
        q = np.linspace(.03, 1, 9)
        s.face("cloth", end + ring[None] * (q * r)[:, None, None] + look * (.010 * (np.arange(9) % 2))[:, None, None], cloth(tint) * np.where(np.arange(9) % 2, 1.05, .62)[:, None, None], None, .85, out=look, wrap=True)


def crate_barrel(s):
    """一只桶、两只箱、顶上再摞一只。"""
    n = s.rng.integers(0, 6)
    keg(s, (-.38, 0, .47), .485, 1.24, WOOD if n % 2 else LIGHT)
    s.tube("wood", [(.06, .56, .47), (.17, .57, .47), (.25, .56, .47)], [.034, .028, .034], TONE[DARK], 9, .05)
    s.tube("brass", [(.19, .57, .47), (.19, .66, .47)], .015, GOLD, 7, .1)
    s.plank((.19, .67, .47), (.030, .022, .11), kind="brass", tint=GOLD, warp=.001)
    if n < 3:
        rope_coil(s, (-.38, 1.19, .47), .30)
    else:                                                    # 桶盖上搁一只提灯似的小罐
        jug(s, -.45, 1.19, .52, .40, FABRIC[n], IVORY, turn=.6)
    # 左前的货箱：敞口，露着货
    with s.sit((-.47, 0, -.36), yaw=np.radians(-8)):
        crate(s, 0, 0, 0, .84, .62, .63)
        fill(s, .70, .48, .50, ("apple", "cabbage", "straw", "bottle", "loaf", "apple")[n])
    # 右边带盖的大箱，垫着木条
    for z in (-.52, .02):
        s.plank((.475, .03, z), (.94, .06, .10), DARK)
    crate(s, .475, .05, -.27, .94, .72, .98, lid=True)
    stencil(s, (.475, .42, -.765), -Z, .15)
    # 顶上的小箱，搭一块布，布上压一只包袱
    crate(s, .40, .86, -.09, .70, .48, .74)
    tint = FABRIC[(n + 2) % 6]
    s.throw((.40, 1.345, -.09), .72, .76, .20, tint, stripe=IVORY if n % 2 else None, sag=.03)
    s.cord([(.03, 1.14, -.09), (.045, 1.355, -.09), (.40, 1.372, -.09), (.755, 1.355, -.09), (.77, 1.14, -.09)], .016)
    bundle(s, (.36, 1.36, -.02), .19, FABRIC[(n + 4) % 6])
    s.tufts([(-.90, 0, -.62), (-.02, 0, -.86), (.92, 0, -.72), (-.86, 0, .10), (.62, 0, .74)], .16, .30)


def bundle(s, at, r, tint):
    """扎着口的小包袱。"""
    s.puff("cloth", np.asarray(at, float) + Y * r * .62, (r, r * .66, r * .92), cloth(tint), (.85, .9), rows=9, cols=20, bump=.07)
    for e in (-1, 1):
        s.sheet(np.stack([np.stack([at[0] + e * (.015 + .11 * u), at[1] + r * 1.22 + .07 * np.sin(u * 2.4) + k * 0, at[2] + k * (.015 + .045 * u)], -1) for k in (-1, 1) for u in [np.linspace(0, 1, 6)]], 1), cloth(tint, 1.08), .012, up=Y)
    s.puff("cloth", np.asarray(at, float) + Y * r * 1.26, (r * .22, r * .16, r * .20), cloth(tint, .9), rows=6, cols=10)


# ================================================================ 沙袋掩体
def cover_crates(s):
    """两头是货箱，中间一只矮槽码着沙袋。"""
    n = s.rng.integers(0, 6)
    # 左：两只叠着，顶上蒙一块油布
    for z in (-.17, .44):
        s.plank((-1.26, .025, z), (.92, .05, .10), DARK)
    crate(s, -1.26, .04, .135, .92, .66, .97, lid=False)
    lid(s, (-1.26, .70, .135), .92, .97)
    stencil(s, (-1.26, .38, -.352), -Z, .15)
    crate(s, -1.25, .745, .06, .78, .46, .74)
    s.throw((-1.25, 1.21, .06), .80, .76, .26, (TEAL * .62, np.array([.10, .085, .060]), CORAL * .45)[n % 3], sag=.045)
    s.cord([(-1.665, .96, -.02), (-1.668, 1.225, -.02), (-1.25, 1.222, -.02), (-.832, 1.225, -.02), (-.835, .96, -.02)], .018)
    s.cord([(-1.30, .96, -.345), (-1.30, 1.225, -.340), (-1.30, 1.215, .06), (-1.30, 1.225, .46), (-1.30, .96, .465)], .018)
    # 中：木槽
    for z in (-.12, .52):
        for y in (.11, .30):
            s.plank((.08, y, z), (1.76, .17, .07), LIGHT if y > .2 else WOOD)
        for x in (-.70, .08, .86):
            s.plank((x, .21, z + (-.045 if z < 0 else .045)), (.10, .40, .05), DARK)
            for y in (.11, .30):
                s.stud((x, y, z + (-.072 if z < 0 else .072)), Z * np.sign(z - .2), .022, IRON * 1.8)
    s.plank((.08, .36, .20), (1.70, .05, .62), DARK, split=True)
    bags = [(-.52, .475, .04, .02), (.09, .480, .03, -.06), (.70, .475, .05, .05), (-.50, .480, .39, .08), (.12, .475, .40, -.03), (.70, .480, .38, .02),
            (-.24, .655, .20, .10), (.38, .665, .21, -.09), (.86, .640, .22, .55), (.07, .815, .22, .04)]
    for x, y, z, turn in bags:
        s.sandbag((x, y, z), (.60, .205, .38), turn + s.rng.normal(0, .04), np.array([.50, .40, .25]) * s.rng.uniform(.86, 1.12), (s.rng.normal(0, .04), s.rng.normal(0, .04)))
    s.sandbag((-.30, .46, -.30), (.50, .20, .30), .25, tilt=(.95, .05))
    s.sandbag((.42, .10, -.30), (.56, .20, .36), -.18)
    # 右：一大一小两只箱，上头搁一只沙袋
    crate(s, 1.20, 0, .15, .80, .50, .92, lid=False)
    lid(s, (1.20, .50, .15), .80, .92)
    crate(s, 1.22, .545, .34, .58, .37, .50)
    if n % 2:
        s.sandbag((1.22, 1.00, .34), (.54, .19, .36), .3)
    else:
        with s.sit((1.22, .545, .34)):
            fill(s, .46, .36, .30, ("bottle", "straw", "cloth")[n // 2])
    s.tufts([(-1.76, 0, -.30), (-.62, 0, -.32), (.98, 0, -.40), (1.66, 0, -.28), (1.62, 0, .55), (-1.5, 0, .68)], .16, .32)
    s.creep([(-1.70, .05, -.30), (-1.66, .40, -.36), (-1.50, .62, -.37), (-1.42, .74, -.30)], -Z, .15, 8)


def lid(s, at, w, d, tone=LIGHT):
    """箱盖：几块板加两根压条。"""
    at = np.asarray(at, float)
    for i in range(4):
        s.plank(at + [(i - 1.5) * w / 4, .020, 0], (w / 4 - .010, .040, d - .02), tone)
    for z in (-.30, .30):
        s.plank(at + [0, .050, z * d], (w - .06, .028, .085), WOOD)


# ================================================================ 矮石墙
def cover_stone(s):
    """倒了一头的矮石墙：两皮大条石，一头剩半根墩子，脚下滚着一块。"""
    r = s.rng
    cut = np.array([-1.66, -.98, -.16, .58, 1.18]) + r.normal(0, .05, 5) * [0, 1, 1, 1, 0]
    for a, b in zip(cut[:-1], cut[1:]):
        s.hewn((-.05 + r.normal(0, .015), .23, (a + b) / 2), (.62, .47, b - a - .018), LIME, r.normal(0, .015), (r.normal(0, .010), r.normal(0, .010)))
    cut = np.array([-1.26, -.62, .20, .86, 1.18]) + r.normal(0, .05, 5) * [0, 1, 1, 1, 0]
    for a, b in zip(cut[:-1], cut[1:]):
        s.hewn((-.05 + r.normal(0, .02), .665, (a + b) / 2), (.56 - r.uniform(0, .05), .40, b - a - .020), LIME * 1.04, r.normal(0, .03), (r.normal(0, .015), r.normal(0, .015)))
    # 墩子：四块摞起来，盖石磕掉一角
    for y, h, w, k in ((.20, .40, .84, 1.0), (.55, .30, .72, 1.05), (.83, .27, .72, .98), (1.075, .21, .80, 1.10)):
        s.hewn((r.normal(0, .012), y, 1.52 + r.normal(0, .010)), (w, h - .012, w * .80), CHALK * .86 * k, r.normal(0, .03), chips=5)
    s.hewn((-.21, .955, -.98), (.40, .20, .50), LIME * .96, .12, (.02, .06), chips=5)
    # 滚下来的一块、碎石
    s.hewn((.34, .20, -1.80), (.60, .40, .44), LIME * .94, .55, (.18, .10), chips=6)
    for x, z, q in ((.42, -1.28, .11), (.50, .30, .08), (-.46, -1.55, .10), (.56, 1.00, .07), (-.48, .62, .09)):
        s.hewn((x, q * .55, z), (q * 2.2, q * 1.3, q * 1.8), LIME * .9, r.random() * 3, (r.normal(0, .2), r.normal(0, .2)), edge=.03, chips=4, step=.3)
    side = -1 if s.way(-X) @ warekit.EYE > 0 else 1          # 藤爬在看得见的那一面
    s.creep([(side * .30, .05, 1.06), (side * .34, .42, .92), (side * .32, .74, .62), (side * .18, .89, .46)], (side, .25, 0), .17, 9)
    s.tufts([(side * .44, 0, z) for z in (-1.4, -.7, .1, .9)] + [(.62, 0, -1.55), (0, 0, 1.98), (-.30, 0, -1.86)], .18, .36)
    s.fern([(side * .46, .0, 1.25), (.10, .0, -2.02)])


# ================================================================ 花箱
BLOOMS = [(("five", "pink", 12), ("daisy", "daisy", 10)), (("daisy", "daisy", 14), ("five", "blue", 8)), (("poppy", "poppy", 10), ("daisy", "daisy", 8)), (("five", "yellow", 13), ("daisy", "daisy", 7)), (("spike", "lavender", 7), ("five", "pink", 9))]


def planter(s):
    """木花箱：四条腿、两层围板、宽沿口，里头一蓬花。"""
    n = s.rng.integers(0, 5)
    painted = s.rng.random() < .55
    tint = (PALE * .75, IVORY * .72, TEAL * 1.25, CORAL * .75)[s.rng.integers(0, 4)]
    board = lambda at, size, tone: s.plank(at, size, kind="paint", tint=tint * s.rng.uniform(.90, 1.08), worn=BARE) if painted else s.plank(at, size, tone)
    for x in (-.80, .80):
        for z in (-.375, .375):
            s.plank((x, .30, z), (.13, .60, .13), DARK)
        for y in (.19, .39):
            board((x, y, 0), (.055, .185, .66), WOOD)
    for z in (-.375, .375):
        for y in (.19, .39):
            board((0, y, z), (1.52, .185, .055), LIGHT)
        s.plank((0, .055, z), (1.50, .06, .05), DARK)
    for z in (-.40, .40):                                    # 沿口：四条宽边，四角对缝
        s.plank((0, .600, z), (1.78, .055, .135), LIGHT)
    for x in (-.835, .835):
        s.plank((x, .598, 0), (.135, .055, .68), LIGHT)
    for x in (-.80, .80):
        for z, look in ((-.405, -Z), (.405, Z)):
            for y in (.19, .39):
                s.stud((x, y, z * 1.10), look, .018, IRON * 1.7)
    soil(s, (0, .50, 0), 1, .06, (.74, .32), .02)
    s.mound((0, .50, 0), .72, .34, .36, .175, ("shrub", "fresh")[n % 2], BLOOMS[n], .155)
    front = -1 if s.way(-Z) @ warekit.EYE > 0 else 1
    for x in np.linspace(-.62, .62, 5) + s.rng.normal(0, .04, 5):
        s.trail((x, .60, front * .43), (0, 0, front), .20, s.rng.uniform(.26, .46))
    s.leaves([(x, .70 + .12 * k, z) for k, (x, z) in enumerate(((-.5, .05), (.05, .08), (.52, .02)))], Y, .34, "fresh", ("spray0", "spray1"), lay=.2)
    s.tufts([(-.92, 0, -.34), (.92, 0, .30), (.30, 0, front * .50)], .14, .28)


# ================================================================ 板车
def basket(s, at, r, h, tint=np.array([.50, .33, .14]), handle=False):
    """编筐：经条鼓出来，纬条一圈压一圈；口沿拧一道。"""
    at = np.asarray(at, float)
    ribs, rows = 18, 7
    weave = lambda q, a: 1 + .030 * np.sin(a * ribs) * np.cos(q / h * rows * np.pi)
    look = lambda q, a: tint * (.80 + .26 * np.clip(np.sin(a * ribs) * np.cos(q / h * rows * np.pi), -.5, 1))[..., None]
    s.lathe("wood", at, [(0, .02), (0, r * .76), (h * .5, r * .92), (h, r)], look, 45, wave=weave, fine=6, ao=lambda q, a: np.clip(.66 + .4 * np.sin(a * ribs) * np.cos(q / h * rows * np.pi), .4, 1))
    s.lathe("wood", at, [(h, r), (h, r * .90), (h * .45, r * .84)], tint * .42, 27, fine=1)
    a = np.linspace(0, TAU, 45)[:-1]
    s.tube("wood", at + np.stack([np.cos(a) * r * .97, h + .012 * np.sin(a * 11), np.sin(a) * r * .97], -1), r * .075, tint * 1.12, 6, .05, loop=True)
    if handle:
        t = np.linspace(0, np.pi, 11)
        s.tube("wood", at + np.stack([np.cos(t) * r * .95, h + np.sin(t) * r * 1.15, 0 * t], -1), r * .060, tint * 1.05, 6, .05)


def spuds(s, at, r, many, size=.070):
    """一堆土豆。"""
    at = np.asarray(at, float)
    for i in range(many):
        q, a = r * np.sqrt(s.rng.random()), s.rng.random() * TAU
        up = (1 - (q / r) ** 2) * r * .55
        k = size * s.rng.uniform(.8, 1.2)
        s.puff("fruit", at + [q * np.cos(a), up + s.rng.uniform(-.01, .03), q * np.sin(a)], (k * 1.25, k * .85, k), np.array([.46, .30, .145]) * s.rng.uniform(.82, 1.14), yaw=a * 3, tilt=(s.rng.normal(0, .3), s.rng.normal(0, .3)), rows=7, cols=11, bump=.10)


def haymow(s, at, half, tall, many=150):
    """一大捧干草：里头一团实的，外面炸开一层草秆。"""
    at, rng, tone = np.asarray(at, float), s.rng, np.array([.60, .42, .13])
    s.puff("fruit", at, (half[0] * .93, tall * .93, half[1] * .93), lambda q: tone * (.50 + .20 * s.noise.at(q[..., 0] * 5, q[..., 2] * 5 + q[..., 1] * 3))[..., None], (.8, .8), rows=11, cols=22, bump=.16)
    n = many // 2                                            # 草秆成把地翘着：借草丛的图，染成麦秆色
    d = unit(s.leafy.normal(0, 1, (n, 3)) * [1, .8, 1] + [0, .55, 0])
    q = at + np.sign(d) * np.abs(d) ** .85 * [half[0], tall, half[1]] * .90
    s.thatch(q, d, .34)
    for i in range(many):
        d = unit(rng.normal(0, 1, 3) * [1, .8, 1] + [0, .45, 0])
        q = at + np.sign(d) * np.abs(d) ** .85 * [half[0], tall, half[1]] * rng.uniform(.88, 1.0)
        way = unit(np.cross(d, rng.normal(0, 1, 3)) + d * .55 - Y * .25) * rng.uniform(.10, .22)
        side = unit(np.cross(way, d)) * .010
        s.face("fruit", np.stack([np.stack([q - way + side, q - way - side]), np.stack([q + d * .03 + side, q + d * .03 - side]), np.stack([q + way + side * .4, q + way - side * .4])]), tone * rng.uniform(.75, 1.35), None, rng.uniform(.75, 1), out=d)


def farm_cart(s):
    """独轴手推板车：车把杵在地上，车斗往前倾着，满满一车货。"""
    load = {"A": 0, "C": 1}.get(s.id.split("_")[1][0], 2)
    for k in (-1, 1):
        wheel(s, (k * .86, .62, .95), .62, .10, 10)
    s.rod([(-1.0, .62, .95), (1.0, .62, .95)], .050, DARK, 10)
    with s.sit((0, .62, .95), x=-np.radians(13)):
        for k in (-1, 1):
            s.rod([(k * .60, .10, .58), (k * .60, .09, -.90), (k * .55, .06, -1.60), (k * .47, .045, -2.42)], (.050, .047, .041, .035), WOOD, 9)
            s.tube("fruit", [(k * .497, .052, -2.08), (k * .470, .045, -2.42), (k * .467, .044, -2.455)], [.043, .046, .036], (.16, .075, .032), 11, .09)
            for z in (-2.12, -2.26, -2.38):
                x = k * np.interp(z, [-2.42, -1.60], [.47, .55])
                s.tube("wood", [(x + .046 * np.cos(t), .050 + .046 * np.sin(t), z) for t in np.arange(12) / 12 * TAU], .009, (.9, .8, .6), 5, .05, loop=True)
        s.rod([(-.60, .066, -1.78), (.60, .066, -1.78)], .036, LIGHT, 8)
        for z in (-1.32, -.44, .46):
            s.plank((0, .158, z), (1.40, .070, .11), DARK)
        for i in range(5):
            s.plank(((i - 2) * .274, .222, -.44), (.266, .052, 1.92), LIGHT, split=i == 2)
        for k in (-1, 1):
            for z in (-1.33, -.44, .46):
                s.rod([(k * .745, .12, z), (k * .765, .88, z)], (.036, .031), DARK, 8)
                s.stud((k * .765, .885, z), Y, .036, IRON * 1.5)
            for y in (.365, .600):
                s.plank((k * .705, y, -.44), (.045, .215, 1.94), WOOD if y > .5 else LIGHT)
                for z in (-1.33, -.44, .46):
                    s.stud((k * .790, y, z), X * k, .020, IRON * 1.8)
        for z, look in ((-1.385, -Z), (.505, Z)):
            for y in (.365, .600):
                s.plank((0, y, z), (1.42, .215, .045), LIGHT if y > .5 else WOOD)
            for x in (-.52, .52):
                s.strap((x, .27, z + look[2] * .022), (x, .70, z + look[2] * .022), look, .060)
        for k in (-1, 1):                                    # 车头的挡草架：往前仰着的一副梯子
            s.rod([(k * .66, .28, .545), (k * .69, .72, .60), (k * .72, 1.13, .76)], (.034, .032, .028), DARK, 8)
        for y, z in ((.79, .630), (.94, .690), (1.08, .742)):
            s.plank((0, y, z), (1.50, .085, .030), LIGHT, warp=.006)
        for x in (-.24, .24):
            s.rod([(x, .70, .59), (x * 1.04, 1.10, .748)], .018, WOOD, 6)
        if load == 0:                                        # 菜：一筐卷心菜、一筐土豆、一捆捆胡萝卜，前头搁一只浅筐
            basket(s, (-.34, .25, -.62), .30, .46)
            for a in range(4):
                s.crop(produce.cabbage, (0, 0), .155, at=(-.34 + .15 * np.cos(a * 1.571 + .4), .64, -.62 + .15 * np.sin(a * 1.571 + .4)))
            s.crop(produce.cabbage, (0, 0), .165, at=(-.33, .79, -.61))
            basket(s, (.35, .25, .12), .29, .42)
            spuds(s, (.35, .63, .12), .23, 22)
            sack(s, -.34, .25, .14, .60, LINEN, CORAL)
            for i in range(9):
                layer, j = divmod(i, 5)
                carrot(s, .10 + j * .125 + layer * .06, .33 + layer * .10, -.52 + s.rng.normal(0, .02), .72, whole=1.5708 + s.rng.normal(0, .10))
            with s.sit((.02, .25, -1.10), yaw=.05):
                crate(s, 0, 0, 0, .92, .26, .44)
                fill(s, .78, .34, .25, "apple")
            bundle(s, (-.50, .25, -1.12), .17, TEAL * 1.4)
            sack(s, -.02, .25, .22, .52, np.array([.42, .31, .17]), TEAL)
        elif load == 1:                                      # 干草，插一把木叉
            haymow(s, (0, .62, -.42), (.74, .98), .52, 210)
            haymow(s, (-.10, 1.02, -.28), (.50, .62), .30, 90)
            s.rod([(.34, .80, -.95), (.10, 1.36, .10), (-.02, 1.62, .62)], (.024, .022, .020), LIGHT, 7)
            for k in (-1, 0, 1):
                s.tube("wood", [(-.02, 1.62, .62), (-.03 + k * .085, 1.70, .72), (-.06 + k * .10, 1.80, .98)], [.018, .015, .008], TONE[LIGHT], 6, .08)
        else:                                                # 柴火和两只南瓜
            for i in range(11):
                layer = int(i > 4) + int(i > 8)
                j = i - (0, 5, 9)[layer]
                x = (j - (4, 3, 1)[layer] / 2) * .255
                q = .115 * s.rng.uniform(.92, 1.06)
                half = s.rng.random() < .4
                log(s, (x, .37 + layer * .20, -.62 + s.rng.normal(0, .03)), (x + s.rng.normal(0, .02), .37 + layer * .20, .40 + s.rng.normal(0, .03)), q, half=half)
            s.crop(produce.pumpkin, (0, 0), .25, 0, at=(-.32, .25, -.98))
            s.crop(produce.pumpkin, (0, 0), .20, 1, at=(.26, .25, -1.02))
            s.cord([(-.70, .60, -.12), (-.46, .84, -.12), (0, .92, -.12), (.46, .84, -.12), (.70, .60, -.12)], .020)
    s.plank((-.93, .085, .52), (.14, .17, .22), DARK)        # 轮前垫一块木楔
    s.tufts([(-.95, 0, 1.45), (.98, 0, 1.40), (.72, 0, -.35), (-.62, 0, -1.1)], .16, .32)


# ================================================================ 货摊
def market_stall(s):
    """路口的货摊：红白条雨棚往路那边（+z）斜下去，台上三只货盘。"""
    kind = s.id.split("_")[1][0]
    stripe, plain = (CORAL * .95, IVORY) if kind == "A" else (np.array([.52, .33, .07]), IVORY)
    for x in (-1.77, 1.60):
        s.hewn((x, .09, -.18), (.36, .20, .36), LIME, chips=2)
        s.rod([(x, .16, -.18), (x, 4.16, -.18)], (.105, .088), WOOD, 10, bow=.02)
        s.lash((x, 3.86, -.22), Y, .100, 4, .024)
        s.rod([(x, 2.94, -.18), (x, 3.33, .96)], .050, LIGHT, 8)
        s.lash((x, 2.98, -.14), Y, .102, 3, .022)
        s.puff("wood", (x, 4.20, -.18), (.115, .070, .115), TONE[DARK], (.8, .6), rows=7, cols=14)
    s.rod([(-2.08, 3.90, -.32), (2.02, 3.90, -.32)], .060, LIGHT, 9, bow=.015)
    s.rod([(-2.08, 3.36, 1.00), (2.02, 3.36, 1.00)], .052, LIGHT, 9, bow=.02)
    for x in (-1.77, 1.60):
        s.lash((x, 3.36, 1.00), X, .058, 3, .020)
    # 雨棚
    top, low, count = np.array([3.985, -.46]), np.array([3.425, 1.08]), 8
    wide = 4.12 / count
    for i in range(count):
        base = stripe if i % 2 == 0 else plain
        v, u = np.meshgrid(np.linspace(0, 1, 15), np.linspace(0, 1, 7), indexing="ij")
        sag = .085 * np.sin(np.pi * v) + .024 * np.sin(np.pi * u) + .010 * np.cos(u * 8 + i * 2.1 + v * 3)
        x = -2.09 + (i + u) * wide
        seam = np.where((u < .05) | (u > .95), .80, 1.0)
        s.sheet(np.stack([x, top[0] + (low[0] - top[0]) * v - sag, top[1] + (low[1] - top[1]) * v], -1), cloth(base) * (seam * (1 - .08 * v))[..., None], .018, ao=.86 + .14 * seam, up=Y)
        w, u = np.meshgrid(np.linspace(0, 1, 6), np.linspace(0, 1, 13), indexing="ij")
        drop = .15 + .15 * np.sqrt(np.clip(1 - (2 * u - 1) ** 2, 0, 1))
        with s.flutter(low[0] - .02, .30, .24):
            s.sheet(np.stack([-2.09 + (i + u) * wide, low[0] - .024 * np.sin(np.pi * u) - .010 * np.cos(u * 8 + i * 2.1 + 3) - w * drop, low[1] + .010 + .030 * np.sin(u * 5 + i * 1.7) * w + .03 * w], -1), cloth(base, .95) * np.where(w > .84, .58, 1.0)[..., None], .016, up=Z)
        w, u = np.meshgrid(np.linspace(0, 1, 5), np.linspace(0, 1, 9), indexing="ij")
        s.sheet(np.stack([-2.09 + (i + u) * wide, top[0] - .024 * np.sin(np.pi * u) - w * (.10 + .08 * np.sqrt(np.clip(1 - (2 * u - 1) ** 2, 0, 1))), top[1] - .012 - .02 * w], -1), cloth(base, .95) * np.where(w > .80, .58, 1.0)[..., None], .016, up=-Z)
    # 台子
    for x in (-1.80, 1.50):
        for z in (-.96, .86):
            s.plank((x, .60, z), (.14, 1.18, .14), DARK)
    for i in range(6):
        for z, look in ((.945, 1), (-1.045, -1)):
            s.plank((-1.52 + i * .548, .64, z), (.535, 1.00, .055), WOOD if (i + (look > 0)) % 3 else LIGHT)
    for x in (-1.90, 1.60):
        for j in range(3):
            s.plank((x, .64, -.70 + j * .65), (.055, 1.00, .635), WOOD if j != 1 else LIGHT)
    s.plank((-.15, .14, -.05), (3.40, .10, 1.86), DARK)
    for j in range(4):
        s.plank((-.15, 1.205, -.78 + j * .485), (3.62, .085, .475), LIGHT, split=j == 1)
    s.plank((-.15, 1.13, .985), (3.60, .12, .045), DARK)
    for x in (-1.55, -.15, 1.25):
        s.stud((x, 1.13, 1.012), Z, .030, GOLD)
    goods = ("apple", "cabbage", "carrot") if kind == "A" else ("loaf", "bottle", "cloth")
    for i, what in enumerate(goods):                         # 三只斜搁着的货盘，朝路这边低
        with s.sit((-1.28 + i * 1.13, 1.27, .42), x=.24):
            s.plank((0, -.01, -.36), (1.00, .16, .06), DARK)
            crate(s, 0, .03, 0, 1.04, .24, .88)
            if what == "carrot":
                for k in range(10):
                    layer, j = divmod(k, 6)
                    carrot(s, -.38 + j * .150 + layer * .075, .22 + layer * .105, .12 + s.rng.normal(0, .02), .80, whole=1.5708 + s.rng.normal(0, .10))
            else:
                fill(s, .88, .72, .24, what)
        with s.sit((-1.28 + i * 1.13, 1.25, -.12), yaw=s.rng.normal(0, .06)):      # 价牌
            s.rod([(0, 0, 0), (0, .62, 0)], .016, WOOD, 6)
            s.plank((0, .70, .010), (.36, .25, .030), kind="paint", tint=DEEP, worn=BARE)
            for y, w in ((.74, .20), (.665, .13)):
                s.plank((-.01, y, .030), (w, .020, .006), kind="fruit", tint=IVORY, warp=.002)
    # 摊主这边：罐子、秤、一摞盘、叠着的布
    jug(s, -1.45, 1.25, -.68, .62, (.44, .16, .075), IVORY, turn=2.4)
    jug(s, -1.02, 1.25, -.78, .46, TEAL * 1.5, IVORY, turn=.8)
    basket(s, (-.42, 1.25, -.68), .23, .22, handle=True)
    for i in range(5):
        s.crop(produce.apple, (0, 0, 0, 1.0), .066, i % 3 == 0, at=(-.42 + .10 * np.cos(i * 1.3), 1.47, -.68 + .10 * np.sin(i * 1.3)))
    for i in range(4):
        s.puff("cloth", (.22 + s.rng.normal(0, .01), 1.275 + i * .058, -.72), (.20, .032, .15), cloth(FABRIC[(i * 2 + (kind == "B")) % 6]), (.45, .45), rows=7, cols=18)
    s.lathe("brass", (.92, 1.25, -.72), [(0, .02), (0, .15), (.03, .15), (.05, .05), (.34, .032), (.36, .02)], GOLD * .85, 20)
    s.tube("brass", [(.64, 1.60, -.72), (.92, 1.635, -.72), (1.20, 1.60, -.72)], .014, GOLD, 7, .1)
    for x in (.64, 1.20):
        for a in (.5, 2.6, 4.7):
            s.tube("brass", [(x, 1.595, -.72), (x + .10 * np.cos(a), 1.40, -.72 + .10 * np.sin(a))], .005, IRON * 2, 4, .4, ends=False)
        s.lathe("brass", (x, 1.365, -.72), [(0, .02), (0, .055), (.030, .115), (.036, .110), (.012, .050), (.010, .01)], GOLD, 20, fine=2)
    # 两头：木桶、摞着的菜箱
    keg(s, (-2.02, 0, -.92), .37, 1.04)
    rope_coil(s, (-2.02, 1.00, -.92), .22, 3, .022, 1)
    crate(s, 1.95, 0, -.46, .48, .44, .90)
    crate(s, 1.94, .45, -.47, .46, .50, .84)
    with s.sit((1.94, .55, -.47)):
        fill(s, .36, .72, .38, "cabbage" if kind == "A" else "apple")
    with s.sit((1.96, 0, .56), yaw=-.10):
        crate(s, 0, 0, 0, .52, .48, .86)
        with s.sit((0, .10, 0)):
            fill(s, .40, .72, .38, "apple" if kind == "A" else "straw")
        sack(s, .02, .46, .20, .48, patch=TEAL)
    with s.sit((2.01, .31, 1.09), yaw=.45, x=1.32):          # 靠着箱子的箱盖
        lid(s, (0, 0, 0), .60, .60)
    with s.sit((-2.10, 0, .52), yaw=-.12):                   # 另一头：一只敞着的菜箱，压着两袋粮
        crate(s, 0, 0, 0, .46, .44, .88)
        with s.sit((0, .06, 0)):
            fill(s, .34, .74, .38, "loaf" if kind == "A" else "cabbage")
        sack(s, .0, .43, -.20, .44, np.array([.42, .31, .17]), CORAL)
    # 右前角的布招
    s.rod([(1.55, 3.10, 1.02), (2.36, 3.10, 1.16)], .030, DARK, 7)
    with s.flutter(3.075, 1.02, .30):
        flag = banner(s, (1.78, 3.075, 1.07), (.985, 0, .17), .50, 1.02, stripe, IVORY, (-.17, 0, .985), .22, .02, 9, 15)
        stitch(s, flag, [(.5 + .24 * np.cos(t), .42 + .118 * np.sin(t)) for t in np.linspace(0, TAU, 25)], .030, IVORY, (-.17, 0, .985))
        stitch(s, flag, [(.36, .42), (.64, .42)], .030, IVORY, (-.17, 0, .985))
    s.tufts([(-2.35, 0, -.55), (-1.75, 0, 1.15), (.2, 0, 1.12), (1.75, 0, .72), (2.28, 0, -.30)], .18, .36)


# ================================================================ 幡、旗杆
def banner(s, corner, along, wide, high, tint, trim, out, cut=.17, wave=.05, cols=13, rows=29):
    """竖幡：上沿穿杆，底下剪成燕尾；四边镶边。返回布面函数 f(u, v)：u 横 0..1，v 往下 0..1。"""
    corner, along, out = np.asarray(corner, float), unit(np.asarray(along, float)), unit(np.asarray(out, float))
    shift = s.count * 1.7
    s.count += 1

    def at(u, v):
        u, v = np.asarray(u, float), np.asarray(v, float)
        sway = wave * (np.sin(v * 6.0 + u * 1.7 + shift) * v ** .7 + .40 * np.sin(u * 8 + v * 3 + shift) * np.clip(v * 3, 0, 1))
        fall = high * v * (1 - cut * (1 - np.abs(2 * u - 1)) * np.clip(v, 0, 1) ** 5)
        return corner + along * (u * wide * (1 - .03 * np.sin(np.pi * v)))[..., None] - Y * fall[..., None] + out * sway[..., None]
    e, foot = .085, 1 - .16 * wide / high                    # 镶边的边界上两道线挨着，边才是利落的
    v, u = np.meshgrid(np.r_[np.linspace(0, foot, rows - 3), foot + .004, 1 - (1 - foot) / 2, 1], np.r_[0, e - .004, np.linspace(e + .004, 1 - e - .004, cols - 4), 1 - e + .004, 1], indexing="ij")
    rim = (np.minimum(u, 1 - u) < e) | (v > foot + .002)
    fold = .93 + .10 * np.cos(u * 8 + v * 3 + shift)
    s.sheet(at(u, v), np.where(rim[..., None], np.asarray(trim, float), np.asarray(tint, float)) / CANVAS * fold[..., None], .012, up=out)
    return at


def stitch(s, flag, line, wide, tint, out, both=True, kind="cloth"):
    """在布面上绣一道线：line 是 (u, v) 折线。"""
    out = unit(np.asarray(out, float))
    q = np.asarray(line, float)
    c = flag(q[:, 0], q[:, 1])
    d = unit(np.gradient(c, axis=0))
    side = unit(np.cross(d, out))
    w = np.broadcast_to(np.asarray(wide, float), len(c))[:, None] / 2
    for e in (-1, 1) if both else (1,):
        s.face(kind, np.stack([c - side * w, c + side * w]) + out * (.014 * e), np.asarray(tint, float) / CANVAS if kind == "cloth" else tint, None, .95, out=out * e)


def cloud_mark(s, flag, middle, size, ratio, tint, out, thick=.045):
    """幡上的风云纹：一轮圆日，两卷对开的云，底下三道水波。ratio 是布宽比布高。"""
    put = lambda q: np.stack([middle[0] + q[:, 0] * size, middle[1] - q[:, 1] * size * ratio], -1)
    t = np.linspace(0, TAU, 29)
    stitch(s, flag, put(np.stack([.30 * np.cos(t), .62 + .30 * np.sin(t)], -1)), thick, tint, out)
    for k in (-1, 1):
        a = np.linspace(0, 1.75 * TAU, 34)
        r = .045 + .205 * a / a[-1]
        spiral = np.stack([k * (.34 + r * np.cos(a + 1.2)), -.06 + r * np.sin(a + 1.2)], -1)
        tail = np.stack([k * np.linspace(spiral[-1, 0] * k, .02, 6), np.linspace(spiral[-1, 1], -.36, 6)], -1)
        stitch(s, flag, put(np.concatenate([spiral, tail[1:]])), np.r_[np.linspace(.5, 1, 34), np.linspace(1, .45, 5)] * thick, tint, out)
    for j in range(3):
        x = np.linspace(-.62 + j * .13, .62 - j * .13, 19)
        stitch(s, flag, put(np.stack([x, -.55 - j * .17 + .040 * np.sin(x * 11 + j)], -1)), thick * .8, tint, out)


def tassel(s, at, long, tint, r=.030):
    """流苏：一颗珠子，底下一把散开的穗。"""
    at = np.asarray(at, float)
    s.puff("cloth" if s.sway else "brass", at, (r, r * 1.1, r), GOLD / CANVAS * 1.2 if s.sway else GOLD, rows=5, cols=8)      # 挂在幡脚上的跟着布一起摆
    s.lathe("cloth", at - Y * long, [(0, r * 1.25), (long * .55, r * .95), (long * .86, r * .62), (long, r * .50)], cloth(tint), 14, wave=lambda h, a: 1 + .10 * np.cos(a * 7) * np.clip(1.2 - h / long, 0, 1), fine=2)


def banner_pole(s):
    """石脚上立一根旗杆，横杆挂一面长幡，另一头挑一面小旗。"""
    r = s.rng
    look = (np.array([.70, .60, .42]), CORAL * .90) if r.random() < .5 else (TEAL * 1.05, IVORY * .95)
    # 石脚：下层四块咬着缝，上层两皮，压顶一整块
    for i, (x, z, w, d) in enumerate(((-1.19, -.40, .72, .66), (-.43, -.40, .76, .66), (-1.12, .29, .86, .66), (-.36, .29, .62, .66))):
        s.hewn((x, .22, z), (w - .015, .46, d - .015), LIME * r.uniform(.94, 1.05), r.normal(0, .02), (r.normal(0, .010), 0))
    s.hewn((-.80, .625, 0), (.74, .36, .72), LIME * 1.02, r.normal(0, .02))
    s.hewn((-.80, .970, -.01), (.68, .34, .66), LIME * .97, r.normal(0, .03))
    s.hewn((-.80, 1.185, 0), (.80, .125, .78), CHALK * .88, r.normal(0, .02), chips=4, edge=.030)
    at = np.array([-.80, 0, -.05])
    s.lathe("wood", at, [(1.20, .02), (1.20, .150), (1.24, .155), (3.4, .132), (5.62, .112), (5.62, .02)], TONE[WOOD] * .92, turns=facets(8), wave=polygon(8), fine=2, upright=True)
    for y, h, q in ((1.32, .16, .172), (3.90, .10, .142), (5.70, .15, .130)):
        s.lathe("brass", at + Y * y, [(-h / 2, q - .02), (-h / 2, q), (h / 2, q), (h / 2, q - .02)], IRON * 1.4, turns=facets(8), wave=polygon(8), fine=1, sharp=10)
        for a in (0, 1, 2, 3):
            t = a * TAU / 4 + TAU / 16
            s.stud(at + [np.cos(t) * q * .93, y, np.sin(t) * q * .93], (np.cos(t), 0, np.sin(t)), .022, GOLD)
    s.lathe("brass", at + Y * 5.77, [(0, .02), (0, .075), (.05, .090), (.10, .060), (.14, .050), (.19, .085), (.34, .055), (.66, .006)], GOLD, 18, fine=3)
    # 横杆
    s.rod([(-1.74, 5.18, -.05), (0, 5.20, -.05), (1.70, 5.18, -.05)], (.062, .070, .058), LIGHT, 10)
    for x in (-1.70, 1.66):
        s.puff("brass", (x, 5.18, -.05), (.055, .080, .080), GOLD, (.8, .8), rows=8, cols=14)
    s.lash((-.80, 5.20, -.05), unit(np.array([1., .8, 0])), .125, 4, .026)
    s.lash((-.80, 5.20, -.05), unit(np.array([1., -.8, 0])), .125, 4, .026)
    for x in (-1.52, 1.44):
        s.lash((x, 5.18, -.05), X, .066, 5, .022)
        s.cord([(-.80, 5.60, -.05), (np.mean([x, -.80]), 5.37, -.05), (x, 5.24, -.05)], .018)
    # 长幡：布环套在横杆上
    out = np.array([0, 0, 1.0])
    for x in np.linspace(-.46, .86, 6):
        s.sheet(np.stack([np.stack([np.full(9, x + e * .045), 5.14 + .100 * np.sin(np.linspace(-1.1, 4.24, 9)), -.05 + .098 * np.cos(np.linspace(-1.1, 4.24, 9))], -1) for e in (-1, 1)], 1), cloth(look[1]), .010, up=None)
    with s.flutter(5.05, 3.95, .55):
        flag = banner(s, (-.55, 5.05, .02), X, 1.50, 3.72, look[0], look[1], out, .17, .055)
        ratio = 1.50 / 3.72
        cloud_mark(s, flag, (.5, .385), .56, ratio, look[1], out, .070)
        for v in (.075, .70, .735):
            stitch(s, flag, [(u, v) for u in np.linspace(.10, .90, 11)], .032 if v != .735 else .016, look[1], out)
        for x in np.linspace(.18, .82, 7):
            stitch(s, flag, [(x - .035, .735), (x, .775), (x + .035, .735)], .018, look[1], out)
        for u in (0, 1):
            q = flag(np.array(u), np.array(1.0))
            tassel(s, q - Y * .03, .20, look[1])
    # 另一头：绳上挑着的小旗
    s.cord([(-1.42, 5.14, -.06), (-1.42, 4.76, -.10)], .016)
    pennant(s, (-1.44, 4.74, -.10), (.36, 0, -1.0), (0, -1, 0), .92, .62, CORAL * .95 if look[1] is not CORAL else TEAL, IVORY, wave=.05)
    s.rod([(-1.44, 4.80, -.10), (-1.44, 4.02, -.10)], .018, DARK, 6)
    side = -1 if s.way(-Z) @ warekit.EYE > 0 else 1
    s.creep([(-1.45, .05, side * .74), (-1.30, .45, side * .70), (-1.12, .62, side * .42), (-1.02, 1.12, side * .42), (-.90, 1.60, side * .14)], (0, .2, side), .19, 11)
    s.creep([(-.10, .05, side * .55), (-.26, .46, side * .52), (-.44, .80, side * .40)], (.3, .2, side), .18, 10)
    s.tufts([(-1.62, 0, .30), (-1.50, 0, -.80), (-.70, 0, -.85), (.05, 0, -.30), (-.10, 0, .72), (-.95, 0, .74)], .20, .42)


# ================================================================ 街灯
def facets(n, soft=.05, spin=0.0):
    """n 棱柱一圈的角度：棱上倒一点圆，面是平的（靠棱再加一道线，明暗才不会糊到整个面上）。"""
    step = TAU / n
    t = ((np.arange(n)[:, None] + np.array([soft, soft * 2.4, 1 - soft * 2.4, 1 - soft])[None]) * step).ravel()
    return np.r_[t, t[0] + TAU] + spin


def polygon(n, spin=0.0):
    step = TAU / n
    return lambda h, a: np.broadcast_to(np.cos(step / 2) / np.cos(np.mod(a - spin, step) - step / 2), (len(h), a.shape[1]))


def scroll(s, centre, r, turns, start, axis_u, axis_v, thick=.022, tint=IRON * 1.4, tail=None):
    """铁花卷：从外往里一圈圈收紧，芯子一颗圆头。"""
    a = np.linspace(0, turns * TAU, int(turns * 11) + 1)
    q = r * (1 - a / a[-1] * .84)
    u, v = np.asarray(axis_u, float), np.asarray(axis_v, float)
    p = np.asarray(centre, float) + (np.cos(start + a) * q)[:, None] * u + (np.sin(start + a) * q)[:, None] * v
    p = p if tail is None else np.concatenate([np.asarray(tail, float).reshape(-1, 3), p])
    s.tube("brass", p, np.linspace(thick, thick * .62, len(p)), tint, 5, .06, flat=.75)
    s.puff("brass", p[-1], (thick * 1.25,) * 3, GOLD, rows=5, cols=7)


def street_lamp(s):
    """八角木柱，铁花弯臂挑一盏六角灯笼。"""
    c = np.array([0, 0, .5])
    oct_ = dict(turns=facets(8), wave=polygon(8))
    s.lathe("stone", c, [(-.02, .02), (-.02, .515), (.17, .505), (.225, .455)], LIME, fine=2, **oct_)
    s.lathe("stone", c, [(.225, .455), (.225, .385), (.60, .345), (.69, .300), (.70, .02)], CHALK * .90, fine=2, **oct_)
    s.lathe("wood", c, [(.69, .02), (.69, .185), (.86, .180), (.95, .150)], TONE[DARK], fine=2, upright=True, **oct_)
    s.lathe("wood", c, [(.95, .150), (2.4, .140), (4.56, .118), (4.58, .02)], TONE[DARK] * 1.25, fine=3, upright=True, **oct_)
    for y, h, q in ((.92, .10, .172), (1.85, .085, .160), (2.40, .085, .156), (4.52, .13, .140)):
        s.lathe("brass", c + Y * y, [(-h / 2, q - .03), (-h / 2, q), (h / 2, q), (h / 2, q - .03)], IRON * 1.4, fine=1, sharp=10, **oct_)
    s.lathe("brass", c + Y * 4.585, [(0, .02), (0, .115), (.04, .125), (.08, .070), (.12, .050), (.18, .072), (.25, .050), (.42, .005)], GOLD * .85, 16, fine=3)
    # 弯臂
    iron = IRON * 1.4
    s.tube("brass", [(0, 3.46, .375), (0, 3.60, .30), (0, 3.96, .10), (0, 4.36, -.10), (0, 4.60, -.32), (0, 4.62, -.55), (0, 4.50, -.72)], [.036, .036, .034, .032, .030, .028, .022], iron, 9, .08)
    s.tube("brass", [(0, 4.34, .38), (0, 4.42, .10), (0, 4.46, -.16)], [.030, .026, .022], iron, 8, .1)
    scroll(s, (0, 4.135, .235), .150, 1.35, 2.2, Z, Y, .022, iron)
    scroll(s, (0, 4.475, -.635), .115, 1.25, 1.3, -Z, Y, .020, iron)
    s.lathe("brass", c + Y * 3.46, [(-.06, .12), (-.06, .168), (.06, .165), (.06, .12)], iron, fine=1, sharp=10, **oct_)
    lantern(s, (0, 0, -.55), 6, 3.10, 3.74, .235, .275, TEAL * .85, .42, 4.15, hook=4.59)
    # 藤顺着柱子往上绕
    a = np.linspace(0, 1.55 * TAU, 15) + s.rng.random() * 6
    h = np.linspace(.62, s.rng.uniform(3.0, 4.2), 15)
    ring = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
    s.creep(c + ring * np.interp(h, [.6, .95, 4.5], [.32, .165, .135])[:, None] + Y * h[:, None], ring, .155, 7.5, spread=.30)
    s.tufts(c + np.stack([np.cos(np.arange(6) * 1.05) * .56, 0 * np.arange(6), np.sin(np.arange(6) * 1.05) * .56], -1), .18, .36)


def lantern(s, at, n, y0, y1, r0, r1, roof, eave, tip, hook=None, spin=0.0):
    """n 角灯：翘檐灯顶、几扇透亮的灯片、铜框、底盘和坠子。at 是灯心在地面上的投影。"""
    at = np.asarray(at, float)
    f = dict(turns=facets(n, .035, spin), wave=polygon(n, spin))
    s.lathe("glow", at, [(y0, r0), (y0 + (y1 - y0) * .5, (r0 + r1) / 2 * 1.03), (y1, r1)], (1, 1, 1), fine=3, **f)
    metal = GOLD * .78
    for k in range(n):                                       # 立框、中间一道横梁
        d = np.array([np.cos(spin + k * TAU / n), 0, np.sin(spin + k * TAU / n)])
        e = np.array([np.cos(spin + (k + 1) * TAU / n), 0, np.sin(spin + (k + 1) * TAU / n)])
        s.tube("brass", [at + d * r0 * 1.01 + Y * y0, at + d * (r0 + r1) / 2 * 1.045 + Y * (y0 + y1) / 2, at + d * r1 * 1.01 + Y * y1], .016, metal, 4, .4, ends=False)
        q = (r0 + r1) / 2 * 1.04
        s.tube("brass", [at + d * q + Y * (y0 + (y1 - y0) * .62), at + e * q + Y * (y0 + (y1 - y0) * .62)], .009, metal, 4, .5, ends=False)
        # 檐角的脊条往上翘一下
        s.tube("brass", [at + d * eave * .16 + Y * (tip - .05), at + d * eave * .52 + Y * (y1 + (tip - y1) * .40 + .012), at + d * eave * .92 + Y * (y1 + .062), at + d * eave * 1.10 + Y * (y1 + .090)], [.016, .017, .018, .014], metal, 5, .10)
        s.puff("brass", at + d * eave * 1.10 + Y * (y1 + .095), (.020, .022, .020), GOLD, rows=4, cols=6)
    s.lathe("brass", at, [(y0 - .035, r0 * .6), (y0 - .035, r0 * 1.26), (y0 + .010, r0 * 1.30), (y0 + .022, r0 * .98)], metal, fine=1, sharp=10, **f)
    s.lathe("brass", at, [(y1 - .012, r1 * .98), (y1 - .004, r1 * 1.12), (y1 + .030, r1 * 1.14), (y1 + .030, r1 * .8)], metal, fine=1, sharp=10, **f)
    s.lathe("paint", at, [(y1 + .020, r1 * .7), (y1 + .012, eave * .98), (y1 + .032, eave), (y1 + (tip - y1) * .40, eave * .50), (tip - .05, eave * .15), (tip, eave * .10)], roof, fine=2, sharp=20, **f)
    s.lathe("brass", at + Y * tip, [(-.05, eave * .20), (-.01, eave * .20), (.02, .035), (.05, .042), (.08, .022), (.10, .008)], GOLD * .9, 14, fine=2)
    s.lathe("brass", at, [(y0 - .24, .012), (y0 - .20, .030), (y0 - .16, .030), (y0 - .13, r0 * .28), (y0 - .035, r0 * .72)], metal, fine=1, **f)
    tassel(s, at + Y * (y0 - .25), .15, CORAL, .020)
    if hook:
        s.tube("brass", [at + Y * (tip + .09), at + Y * (tip + .22), at + Y * hook], .010, IRON * 1.6, 6, .08)


def brass_lamp(s):
    """石座铜灯柱：带槽的细柱，四只卷托举着一盏方灯。"""
    sq = dict(turns=facets(4, .03, TAU / 8), wave=polygon(4, TAU / 8))
    oct_ = dict(turns=facets(8), wave=polygon(8))
    k = np.sqrt(2)
    s.lathe("stone", (0, 0, 0), [(-.02, .02), (-.02, .245 * k), (.26, .238 * k), (.295, .215 * k)], LIME, fine=2, **sq)
    s.lathe("stone", (0, 0, 0), [(.295, .215 * k), (.295, .178 * k), (.43, .170 * k), (.455, .150 * k), (.46, .02)], CHALK * .9, fine=2, **sq)
    old, bright = GOLD * .62, GOLD * .85
    s.lathe("brass", (0, 0, 0), [(.455, .02), (.455, .150), (.50, .155), (.55, .120), (.60, .085)], old, fine=2, **oct_)
    s.lathe("brass", (0, 0, 0), [(.60, .078), (1.60, .070), (2.54, .058)], old, turns=np.arange(33) / 32 * TAU, wave=lambda h, a: np.broadcast_to(1 - .085 * (np.cos(a * 8) > .2), (len(h), a.shape[1])), fine=2, ao=lambda h, a: np.broadcast_to(np.where(np.cos(a * 8) > .2, .62, 1.0), (len(h), a.shape[1])))
    for y in (1.74,):
        s.lathe("brass", (0, y, 0), [(-.075, .066), (-.060, .088), (-.030, .092), (0, .108), (.030, .092), (.060, .088), (.075, .064)], bright, 18, fine=1)
    s.lathe("brass", (0, 2.53, 0), [(0, .055), (.012, .092), (.050, .096), (.085, .060), (.13, .050), (.20, .100), (.225, .112), (.225, .02)], bright, 18, fine=2)
    for i in range(4):                                       # 四只卷托
        a = i * TAU / 4 + TAU / 8
        d = np.array([np.cos(a), 0, np.sin(a)])
        s.tube("brass", [d * .070 + Y * 2.50, d * .150 + Y * 2.53, d * .190 + Y * 2.62, d * .165 + Y * 2.73], [.013, .014, .013, .011], bright, 6, .04)
        scroll(s, d * .118 + Y * 2.470, .050, 1.1, 1.4, d, -Y, .011, bright)
    square_lamp(s, TEAL * .75 if s.rng.random() < .5 else CORAL * .42)
    a = np.linspace(0, 1.3 * TAU, 11) + s.rng.random() * 6
    h = np.linspace(.42, s.rng.uniform(1.5, 2.3), 11)
    ring = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
    s.creep(ring * np.interp(h, [.42, .6, 2.5], [.20, .092, .070])[:, None] + Y * h[:, None], ring, .125, 8, spread=.30)
    s.tufts([(.30, 0, .18), (-.28, 0, .22), (.05, 0, -.33), (-.30, 0, -.16)], .15, .30)


def square_lamp(s, roof):
    """方灯：上大下小的四扇灯片，铜框，翘檐小顶。"""
    k = np.sqrt(2)
    lantern(s, (0, 0, 0), 4, 2.79, 3.21, .118 * k, .176 * k, roof, .225 * k, 3.50, spin=TAU / 8)


MODELS = dict(CrateBarrel=crate_barrel, CoverCrates=cover_crates, CoverStone=cover_stone, Planter=planter, FarmCart=farm_cart, MarketStall=market_stall, BannerPole=banner_pole, StreetLamp=street_lamp, BrassLampPost=brass_lamp)
