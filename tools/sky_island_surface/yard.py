"""码头的货堆与市集的家具重做：登云码头七只一人多高的大货箱，风铃集三张货台、三条长椅、六只木桶、两张圆桌配六个凳子。

旧件是生成器直接拼的方箱、圆片和圆柱，换了木纹仍是光板。每只大货箱换一种装法（板条箱、油布垛、瓜果箱、酒桶、棉包、散箱、漆皮航空箱），
桶、桌、台各配各的东西。落点和朝向照旧网格现量（lifeparts.yard，carpentry.py 也按它把旧件让开）；碰撞仍是旧件的表面，
所以外形贴着旧轮廓走，只有顶上可以多摞。坐标约定同 warekit.Ware（正面朝 -z、地面 y = 0）。由 restock.py 一并写盘。
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import lifeparts  # noqa: E402
import produce  # noqa: E402
from lifekit import CANVAS, CORAL, DEEP, GOLD, INK, IRON, IVORY, LINEN, PALE, TAU, TEA, TEAL, X, Y, Z, bloom, crate, jug, log, mug, sack, unit  # noqa: E402
from warekit import BARE, DARK, LIGHT, WOOD  # noqa: E402
from wares import FABRIC, TONE, basket, bundle, fill, keg, lid, planks, roll, rope_coil, spuds, stencil, straw  # noqa: E402

cloth = lambda c, k=1.0: np.asarray(c, float) / CANVAS * k
HIDE = np.array([.115, .058, .030])                             # 皮带、皮角
BURLAP = np.array([.520, .400, .235])


def seal(s, at, r, tint=IVORY * .75, turn=0.0):
    """平放着的船记（箱顶）：朝天，从镜头那边看是正的。"""
    with s.sit(at, yaw=turn, x=np.pi / 2):
        stencil(s, (0, 0, 0), -Z, r, tint)


def pallet(s, w, d, h=.12):
    """垫在底下的木托盘。"""
    for x in (-.42, 0, .42):
        s.plank((x * w, h * .30, 0), (.12, h * .60, d - .10), DARK)
    n = int(round(d / .30))
    for i in range(n):
        s.plank((s.rng.normal(0, .006), h * .80, (i - (n - 1) / 2) * d / n), (w - .04, h * .36, d / n - .045), WOOD if i % 3 else LIGHT)


# ================================================================ 大货箱
def case(s, w, h, d, frame=DARK, skin=(WOOD, LIGHT), cover=True, brace=1):
    """一人多高的板条箱：四角立柱、上中下三道横枋、里头竖板、斜撑、包铁的角。"""
    a, b, t = w / 2, d / 2, .13
    for x in (-1, 1):
        for z in (-1, 1):
            s.plank((x * (a - t / 2), h / 2, z * (b - t / 2)), (t, h, t), frame)
    for look, wide, deep in ((Z, w, b), (X, d, a)):
        side = np.cross(Y, look)
        for sign in (-1, 1):
            out, n = look * sign, int(round((wide - 2 * t) / .29))
            for i in range(n):
                u = (i - (n - 1) / 2) * (wide - 2 * t) / n
                s.plank(side * u + Y * h / 2 + out * (deep - .085), ((wide - 2 * t) / n - .012, h - .20, .042), skin[int(s.rng.random() < .35)], axes=np.stack([side, Y, out]))
            for q, tall in ((.095, .19), (.50, .13), (.905, .19)):
                s.plank(side * 0 + Y * h * q + out * (deep - .034), (wide - 2 * t, tall * min(1, h / 2), .062), frame if q != .5 else skin[0], axes=np.stack([side, Y, out]))
            for k, (lo, hi) in enumerate(((.19, .43), (.57, .81))):           # 斜撑：上下两格各一道，方向相反
                if brace and (k == 0 or brace > 1):
                    e = (1 if k else -1) * sign
                    p, q = side * -e * (a if look[2] else b) * .82 + Y * h * lo, side * e * (a if look[2] else b) * .82 + Y * h * hi
                    along = unit(q - p)
                    s.plank((p + q) / 2 + out * (deep - .044), (np.linalg.norm(q - p), .125, .040), skin[1], axes=np.stack([along, np.cross(out, along), out]))
            for u in (-1, 1):                                                 # 包铁：立柱上下两头各一块，两颗钉
                for y in (.075, .925):
                    at = side * u * (wide / 2 - t * .52) + Y * h * y + out * (deep + .004)
                    s.plank(at, (t * 1.05, h * .13, .014), kind="brass", tint=IRON * 1.35, axes=np.stack([side, Y, out]), warp=.001)
                    for e in (-.038, .038):
                        s.stud(at + Y * e * 1.6 + out * .008, out, .020, IRON * 1.9)
    if cover:
        n = int(round(w / .30))
        for i in range(n):
            s.plank(((i - (n - 1) / 2) * w / n, h + .018, s.rng.normal(0, .006)), (w / n - .013, .050, d + .03), skin[int(s.rng.random() < .4)])
        for z in (-.34, .34):
            s.plank((0, h + .064, z * d), (w - .10, .045, .135), frame)
            for x in np.linspace(-.44, .44, 5):
                s.stud((x * w, h + .088, z * d), Y, .018, IRON * 1.9)
    else:
        for z in (-1, 1):
            s.plank((0, h - .01, z * (b - .06)), (w + .02, .075, .15), skin[1])
        for x in (-1, 1):
            s.plank((x * (a - .06), h - .012, 0), (.15, .070, d - .20), skin[1])


def loops(s, w, d, y, r=.030):
    """两侧的绳提手。"""
    for sign in (-1, 1):
        x = sign * (w / 2 + .010)
        s.cord([(x, y + .02, -.30), (x + sign * .035, y - .08, -.25), (x + sign * .055, y - .17, 0), (x + sign * .035, y - .08, .25), (x, y + .02, .30)], r)
        for z in (-.30, .30):
            s.lash((x + sign * .008, y + .02, z), X, .040, 2, .018)


def board(s, at, look, size, tint=DEEP):
    """钉在箱面上的一块漆牌，刷着船记。"""
    look = unit(np.asarray(look, float))
    side = np.cross(Y, look)
    s.plank(np.asarray(at, float), (size * 1.12, size, .030), kind="paint", tint=tint, axes=np.stack([side, Y, look]), worn=BARE)
    for u in (-.48, .48):
        for v in (-.40, .40):
            s.stud(np.asarray(at, float) + side * u * size * 1.04 + Y * v * size + look * .016, look, .016, GOLD * .9)
    stencil(s, np.asarray(at, float) + look * .017, look, size * .40)


def cargo_case(s):
    """板条箱：两面钉着船记，盖上一盘缆绳、一只小箱。"""
    case(s, 2.74, 2.06, 2.64, brace=2)
    loops(s, 2.74, 2.64, 1.34)
    board(s, (-.52, 1.03, -1.345), -Z, .62)
    board(s, (1.395, 1.03, -.46), X, .62)
    rope_coil(s, (-.58, 2.12, .34), .50, 3, .038, 2)
    with s.sit((.62, 2.12, -.44), yaw=.16):
        crate(s, 0, 0, 0, 1.02, .52, .80, lid=True)
    with s.sit((.66, 2.12, .72), yaw=-.35):
        crate(s, 0, 0, 0, .74, .40, .62)
        fill(s, .60, .48, .34, "apple")


def tarp(s, high, w, d, drop, tint, stripe, ropes=(), seams=()):
    """蒙在货堆上的油布：顶面照底下的货高低起伏，四边垂下来打褶。high(x, z) 给出高度。"""
    line = lambda h: np.r_[np.linspace(-h - drop, -h, 9)[:-1], np.linspace(-h, h, 31), np.linspace(h, h + drop, 9)[1:]]
    u, v = np.meshgrid(line(w / 2), line(d / 2), indexing="ij")
    x, z = np.clip(u, -w / 2, w / 2), np.clip(v, -d / 2, d / 2)
    ox, oz = np.abs(u) - w / 2, np.abs(v) - d / 2
    over = np.maximum(np.stack([ox, oz], -1), 0)
    fall = np.hypot(over[..., 0], over[..., 1])
    turn = np.arctan2(over[..., 1], over[..., 0])
    crease = np.sin(2 * turn) ** 2
    run = np.where(over[..., 0] > over[..., 1], v, u)
    k = np.clip(fall / drop, 0, 1)
    ripple = (np.cos(run * 9.5 + 1.3) * .6 + np.cos(run * 17 + 4.1) * .4) * k * (1 - crease)
    push = np.where(fall > 0, .030 + .060 * k * (1 + ripple * .8) + fall * .10 * crease ** 2, 0)
    top = high(x, z)
    y = top - np.where(fall > 0, fall * (1 + .05 * ripple), 0) - .045 * np.exp(-np.minimum(w / 2 - np.abs(x), d / 2 - np.abs(z)) / .10) * (fall <= 0)
    p = np.stack([x + np.sign(u) * push * np.cos(turn) * (ox > 0), y + .012 * s.noise.at(u * 3.1, v * 3.1), z + np.sign(v) * push * np.sin(turn) * (oz > 0)], -1)
    edge = np.minimum(w / 2 + drop - np.abs(u), d / 2 + drop - np.abs(v))
    dip = high(x, z) - (high(x + .22, z) + high(x - .22, z) + high(x, z + .22) + high(x, z - .22)) / 4
    tone = np.broadcast_to(cloth(tint), u.shape + (3,)) * (.93 + .10 * ripple + .9 * np.clip(dip, -.14, .10))[..., None]
    tone = np.where(((edge > .06) & (edge < .15))[..., None], cloth(stripe), tone)
    for q in seams:
        tone = np.where((np.abs(u - q) < .035)[..., None], tone * .72, tone)
    s.sheet(p, tone, .018, ao=np.clip(.92 + .12 * ripple - .34 * k + 1.2 * np.clip(dip, -.2, 0), .35, 1), up=Y)

    def path(a, b, n=17):
        """贴着布面走的一道绳：从这边垂角到那边垂角。"""
        q = np.linspace(np.asarray(a, float), np.asarray(b, float), n)
        lie = np.stack([np.clip(q[:, 0], -w / 2, w / 2), np.clip(q[:, 1], -d / 2, d / 2)], -1)
        off = np.linalg.norm(q - lie, axis=1)
        out = np.where(off[:, None] > 0, (q - lie) / np.maximum(off, 1e-6)[:, None], 0)
        return np.stack([lie[:, 0] + out[:, 0] * (.075 + .05 * off), high(lie[:, 0], lie[:, 1]) - off + .034, lie[:, 1] + out[:, 1] * (.075 + .05 * off)], -1)
    for a, b in ropes:
        s.cord(path(a, b), .024)


def cargo_tarp(s):
    """油布垛：几只大小不一的箱子蒙一整块油布，绳子十字捆住，底下露一截板子。"""
    pallet(s, 2.70, 2.60)
    with s.sit((0, .10, 0)):
        case(s, 2.44, 1.22, 2.34, cover=False, brace=1)
    lump = lambda x, z, a, b, w, d, h: h / (1 + np.exp((np.abs(x - a) - w) * 16)) / (1 + np.exp((np.abs(z - b) - d) * 16))
    high = lambda x, z: 1.70 + np.maximum.reduce([lump(x, z, -.52, -.42, .60, .56, .40), lump(x, z, .66, -.30, .44, .72, .22), lump(x, z, -.28, .70, .80, .36, .30), lump(x, z, .80, .82, .30, .30, .44)])
    tint = np.array([.300, .235, .130])
    h = .62
    tarp(s, high, 2.52, 2.42, .86, tint, TEAL * 1.2, ropes=[((-.62, -1.21 - h), (-.62, 1.21 + h)), ((.52, -1.21 - h), (.52, 1.21 + h)), ((-1.26 - h, -.44), (1.26 + h, -.44)), ((-1.26 - h, .58), (1.26 + h, .58))], seams=(-.05,))
    for x in (-.62, .52):                                      # 绳结
        for z in (-.44, .58):
            s.lash((x, float(high(np.array(x), np.array(z))) + .040, z), unit(np.array([1.0, 0, 1])), .036, 3, .018)
    u, v = np.meshgrid(np.linspace(-.17, .17, 7), np.linspace(-.13, .13, 6), indexing="ij")
    lie = lambda x, z: np.stack([x, high(x, z) + .026, z], -1)
    x, z = -.98 + u * .96 - v * .28, .10 + v * .96 + u * .28
    s.sheet(lie(x, z), cloth(CORAL * .8), .010, up=Y)
    for a, b in [(k, e) for k in np.linspace(-.13, .13, 5) for e in (-.115, .115)] + [(e, k) for k in np.linspace(-.07, .07, 3) for e in (-.155, .155)]:
        d = (.0, .030) if abs(b) > .10 else (.030, .0)          # 针脚
        q = np.array([[a - d[0], b - d[1]], [a + d[0], b + d[1]]])
        s.tube("cloth", lie(-.98 + q[:, 0] * .96 - q[:, 1] * .28, .10 + q[:, 1] * .96 + q[:, 0] * .28) + Y * .010, .008, INK / CANVAS * 2.4, 5, .04, ends=False)


def cargo_melon(s):
    """敞口的大箱，冒尖的南瓜和甘蓝压在干草上。"""
    case(s, 2.74, 1.88, 2.64, cover=False, brace=1, skin=(LIGHT, WOOD))
    loops(s, 2.74, 2.64, 1.24)
    board(s, (.55, .94, -1.345), -Z, .54, CORAL * .75)
    s.plank((0, 1.42, 0), (2.44, .06, 2.34), DARK, split=True)
    s.puff("fruit", (0, 1.46, 0), (1.18, .30, 1.12), np.array([.42, .29, .09]), (.55, .7), rows=9, cols=26, bump=.10)
    straw(s, (0, 1.74, 0), 1.12, 1.06, 150)
    r = s.rng
    spots = [(x + r.normal(0, .05), z + r.normal(0, .05)) for x in (-.88, -.30, .30, .88) for z in (-.84, -.28, .28, .84)]
    for i, (x, z) in enumerate(spots):
        lift = 1.70 + .10 * np.cos(x * 1.1) * np.cos(z * 1.1)
        if (i * 7) % 5 == 3:
            s.crop(produce.cabbage, (0, 0), .27 * r.uniform(.92, 1.06), at=(x, lift - .04, z))
        else:
            s.crop(produce.pumpkin, (0, 0), r.uniform(.25, .33), (0, 2, 1, 0, 1)[i % 5], at=(x, lift - .06, z))
    for x, z in ((-.55, .02), (.05, -.50), (.60, .10), (.02, .56), (.0, .02)):
        s.crop(produce.pumpkin, (0, 0), r.uniform(.24, .30), int(r.integers(0, 3)), at=(x, 1.98 + r.normal(0, .02), z))


def cargo_casks(s):
    """四只大酒桶并一垛，拦腰两道缆绳。"""
    pallet(s, 2.72, 2.62)
    r, h = .655, 1.92
    at = [(-.68, .12, -.655), (.68, .12, -.655), (-.68, .12, .655), (.68, .12, .655)]
    for i, q in enumerate(at):
        keg(s, q, r, h, (WOOD, LIGHT, LIGHT, WOOD)[i], 18, (IRON * 1.5, GOLD * .62)[i in (1, 2)], .07)
    for y in (.66, 1.42):
        c = .655 * .985
        a = np.linspace(0, TAU, 33)[:-1]
        s.cord(np.stack([np.sign(np.cos(a)) * .68 * (np.abs(np.cos(a)) > 1e-6) + np.cos(a) * c, np.full(32, y) + s.rng.normal(0, .006, 32), np.sign(np.sin(a)) * .655 * (np.abs(np.sin(a)) > 1e-6) + np.sin(a) * c], -1), .034, loop=True)
    s.lash((.0, .66, -1.31), X, .055, 4, .026)
    s.lash((.10, 1.42, -1.31), X, .055, 4, .026)
    top = .12 + h - .07
    seal(s, (.68, top + .008, -.655), .30, CORAL * .9, .2)
    jug(s, -.86, top, -.62, .52, (.44, .16, .075), IVORY, turn=2.0, cover=LINEN)
    mug(s, -.48, top, -.84, .85, IVORY, 1.2)
    mug(s, -.56, top, -.44, .85, TEAL * 1.7, 4.0)
    rope_coil(s, (-.68, top, .655), .40, 3, .032, 2)
    with s.sit((.68, top - .02, .655), yaw=.4):
        s.throw((0, .03, 0), .70, .66, .20, CORAL * .8, stripe=IVORY)
        bundle(s, (0, .05, 0), .26, FABRIC[4])


def bale(s, at, half, tint, yaw=0.0, tag=None):
    """一只棉包：粗麻布裹紧的软方块，三道麻绳勒出印子。"""
    a, b, c = half
    with s.sit(at, yaw):
        s.puff("cloth", (0, b, 0), (a, b, c), lambda q: cloth(tint) * (.90 + .16 * s.noise.at(q[..., 0] * 3.0 + s.count, q[..., 2] * 3.0 + q[..., 1] * 2))[..., None], (.26, .30), rows=13, cols=32, bump=.05)
        ring = np.linspace(0, TAU, 25)[:-1]
        box = lambda q, e: np.sign(q) * np.abs(q) ** e
        for x in (-.52, 0, .52):
            s.cord(np.stack([np.full(24, x * a) + s.rng.normal(0, .006, 24), b + box(np.sin(ring), .30) * (b + .012), box(np.cos(ring), .30) * (c + .012)], -1), .020, loop=True)
        s.cord(np.stack([box(np.cos(ring), .30) * (a + .014), b + box(np.sin(ring), .30) * (b + .014), np.full(24, 0.0)], -1), .020, loop=True)
        if tag is not None:
            u, v = np.meshgrid(np.linspace(-.30, .30, 7) * a, np.linspace(-.34, .34, 7) * b, indexing="ij")
            s.sheet(np.stack([u + .26 * a, b + v, np.full(u.shape, -c - .020)], -1), cloth(tag), .010, up=-Z)
        s.count += 1


def cargo_bales(s):
    """棉包垛：下头四大包，上头三包，缺的一角立着四只粮袋。"""
    pallet(s, 2.72, 2.62)
    half, r = (.665, .485, .640), s.rng
    tints = [BURLAP, LINEN * .92, BURLAP * .84, np.array([.560, .470, .320])]
    for i, (x, z) in enumerate(((-.68, -.655), (.68, -.655), (-.68, .655), (.68, .655))):
        bale(s, (x, .12, z), half, tints[i], r.normal(0, .018), (CORAL, None, None, TEAL)[i])
    for i, (x, z) in enumerate(((-.67, -.64), (-.66, .66), (.67, .65))):
        bale(s, (x, 1.075, z), (.645, .480, .625), tints[(i + 1) % 4], r.normal(0, .03), (TEAL * 1.2, None, None)[i])
    for i, (x, z) in enumerate(((.38, -.95), (1.00, -.93), (.40, -.35), (.99, -.36))):
        sack(s, x, 1.08, z, .66 + .04 * (i % 2), (LINEN, BURLAP, BURLAP * .9, LINEN * 1.05)[i], (CORAL, TEAL, None, None)[i])
    with s.sit((-.62, 2.03, .60), yaw=.5):
        rope_coil(s, (0, 0, 0), .36, 3, .030, 1)


def bottle(s, at, k, tint, lean=(0.0, 0.0)):
    """一只塞着木塞的酒瓶。"""
    with s.sit(at, x=lean[0], z=lean[1], k=k):
        s.lathe("fruit", (0, 0, 0), [(0, .02), (0, .055), (.20, .058), (.26, .030), (.34, .022), (.355, .026), (.37, .022), (.37, .004)], tint, 14, fine=2)
        s.lathe("fruit", (0, .365, 0), [(0, .02), (.03, .019), (.032, .003)], (.48, .33, .17), 8, fine=1)


def cargo_stack(s):
    """散箱垛：上下两层八只，个个不同，顶上两只敞着。"""
    pallet(s, 2.72, 2.62)
    r = s.rng
    for i, (x, z) in enumerate(((-.68, -.655), (.68, -.655), (-.68, .655), (.68, .655))):
        with s.sit((x, .12, z), yaw=r.normal(0, .016)):
            crate(s, 0, 0, 0, 1.33, .90, 1.28)
            lid(s, (0, .90, 0), 1.33, 1.28, (LIGHT, WOOD)[i % 2])
            if i < 2:
                stencil(s, (0, .47, -.648), -Z, .24, (IVORY * .75, CORAL * .9)[i])
    for i, (x, z) in enumerate(((-.67, -.65), (.68, -.64), (-.66, .66), (.67, .65))):
        with s.sit((x, 1.085, z), yaw=r.normal(0, .035)):
            crate(s, 0, 0, 0, 1.28, .82, 1.22, lid=i in (0, 3))
            if i == 0:
                stencil(s, (.0, .40, -.625), -Z, .22)
                with s.sit((-.10, .94, .05), yaw=.3):
                    basket(s, (0, 0, 0), .30, .26, handle=True)
                    spuds(s, (0, .20, 0), .24, 14)
            elif i == 1:
                s.puff("fruit", (0, .44, 0), (.57, .16, .54), np.array([.46, .32, .10]), (.45, .7), rows=8, cols=24, bump=.12)
                for a in range(4):                              # 十二只酒瓶插在干草里
                    for b in range(3):
                        bottle(s, ((a - 1.5) * .265, .34 + r.normal(0, .012), (b - 1) * .325), 1.35, (np.array([.05, .17, .10]), np.array([.24, .10, .025]), np.array([.06, .14, .20]))[(a + b * 2) % 3], (r.normal(0, .07), r.normal(0, .07)))
                straw(s, (0, .60, 0), .52, .48, 90)
            elif i == 2:
                fill(s, 1.12, 1.06, .66, "cloth")
            else:
                roll(s, (-.40, 1.06, -.16), (.42, 1.06, -.10), .125, CORAL)
                roll(s, (-.38, 1.06, .16), (.40, 1.06, .20), .125, TEAL * 1.4)
                roll(s, (-.40, 1.27, .02), (.40, 1.27, .04), .115, LINEN)


def cargo_trunk(s):
    """漆皮航空箱：青漆板、铜包角、两道皮带，顶上刷着大船记，搁着卷毯。"""
    w, h, d = 2.74, 2.02, 2.64
    a, b, r = w / 2, d / 2, s.rng
    s.plank((0, .05, 0), (w - .06, .10, d - .06), DARK, split=True)
    paint = lambda at, size, tint, **k: s.plank(at, size, kind="paint", tint=tint * np.exp(r.normal(0, .045)), worn=BARE, **k)
    shade = TEAL * 1.22
    for k in (-1, 1):
        for i in range(4):
            y = .10 + (i + .5) * (h - .20) / 4
            tint = CORAL * .92 if i == 2 else shade
            paint((0, y, k * (b - .045)), (w - .04, (h - .20) / 4 - .012, .070), tint)
            paint((k * (a - .045), y, 0), (.070, (h - .20) / 4 - .012, d - .14), tint)
        for y in (.12, h - .10):
            s.plank((0, y, k * (b - .002)), (w, .10, .024), kind="brass", tint=GOLD * .62, warp=.001)
            s.plank((k * (a - .002), y, 0), (.024, .10, d), kind="brass", tint=GOLD * .62, warp=.001)
        for e in (-1, 1):
            s.plank((k * (a - .03), h / 2, e * (b - .002)), (.13, h - .10, .028), kind="brass", tint=GOLD * .62, warp=.001)
            s.plank((k * (a - .002), h / 2, e * (b - .03)), (.028, h - .10, .13), kind="brass", tint=GOLD * .62, warp=.001)
            for y in np.linspace(.22, h - .22, 6):
                s.stud((k * (a - .03), y, e * (b + .013)), Z * e, .020, GOLD)
                s.stud((k * (a + .013), y, e * (b - .03)), X * k, .020, GOLD)
    n = 7
    for i in range(n):                                          # 盖
        paint(((i - (n - 1) / 2) * w / n, h - .02, 0), (w / n - .010, .075, d - .02), shade * 1.06)
    for x in (-1, 1):
        s.plank((x * (a - .05), h + .026, 0), (.12, .022, d), kind="brass", tint=GOLD * .62, warp=.001)
        s.plank((0, h + .025, x * (b - .05)), (w, .022, .12), kind="brass", tint=GOLD * .62, warp=.001)
        for z in np.linspace(-.42, .42, 6):
            s.stud((x * (a - .05), h + .038, z * d), Y, .020, GOLD)
    for x in (-.80, .80):                                       # 皮带绕过盖面，前头打扣
        s.plank((x, h + .040, 0), (.17, .024, d + .03), kind="cloth", tint=HIDE / CANVAS * 1.6, warp=.002)
        for k in (-1, 1):
            s.plank((x, h / 2 + .10, k * (b + .024)), (.17, h - .14, .022), kind="cloth", tint=HIDE / CANVAS * 1.6, warp=.002)
        s.plank((x, h * .60, -b - .044), (.25, .19, .022), kind="brass", tint=GOLD, warp=.001)
        s.plank((x, h * .60, -b - .050), (.15, .10, .022), kind="cloth", tint=HIDE / CANVAS, warp=.001)
    seal(s, (0, h + .024, -.30), .52, IVORY * .85)
    stencil(s, (0, h * .50, -b - .001), -Z, .34, IVORY * .85)
    stencil(s, (a + .001, h * .50, -.74), X, .30, IVORY * .85)
    loops(s, w + .02, d, 1.30)
    roll(s, (-.62, h + .20, .74), (.60, h + .20, .82), .165, CORAL * .9)
    roll(s, (-.58, h + .19, 1.06), (.56, h + .19, 1.10), .150, LINEN)
    for x in (-.34, .34):
        s.lash((x, h + .20, .78), X, .168, 2, .020)


CARGO = (cargo_case, cargo_tarp, cargo_melon, cargo_casks, cargo_bales, cargo_stack, cargo_trunk)


def cargo(s):
    CARGO[s.prop["turn"]](s)
    a = s.rng
    s.tufts([(x, 0, z) for x, z in ((-1.38, -1.36), (.3, -1.42), (1.42, -1.30), (1.42, .6), (-1.40, 1.32))], .14, .30 + .04 * a.random())


# ================================================================ 市集
def scallops(s, x0, x1, y, z, count, tint, plain, drop=.30, out=-1):
    """台沿垂下来的一圈月牙布边。"""
    wide = (x1 - x0) / count
    for i in range(count):
        base = tint if i % 2 == 0 else plain
        w, u = np.meshgrid(np.linspace(0, 1, 6), np.linspace(0, 1, 11), indexing="ij")
        low = drop * (.52 + .48 * np.sqrt(np.clip(1 - (2 * u - 1) ** 2, 0, 1)))
        p = np.stack([x0 + (i + u) * wide, y - w * low, z + out * (.012 + .030 * w * (1 + np.sin(u * 5 + i * 1.7)))], -1)
        s.sheet(p, cloth(base) * np.where(w > .82, .62, 1.0)[..., None], .012, ao=np.clip(1.0 - .25 * w, .4, 1), up=Z * out)


def garlic(s, at, n, tint=IVORY * .92, size=.052):
    """一辫子蒜（或红椒）。"""
    at = np.asarray(at, float)
    s.cord([at, at - Y * .10, at - Y * n * size * .62], .012)
    for i in range(n):
        a = i * 2.4 + s.count
        q = at + [np.cos(a) * size * .75, -.10 - i * size * .60, np.sin(a) * size * .75]
        s.puff("fruit", q, (size * .82, size * .92, size * .82), tint * s.rng.uniform(.85, 1.12), rows=7, cols=10)
    s.count += 1


def fish(s, at, long, tint, turn=0.0, hung=True):
    """一条鱼：背深肚浅，叉尾，头朝上；hung 时嘴上穿着绳。"""
    with s.sit(at, yaw=turn):
        s.puff("fruit", (0, -long * .50, 0), (long * .125, long * .40, long * .060), lambda q: tint * (.75 + .6 * np.clip(-q[..., 0] / (long * .125), -.4, 1))[..., None], (.9, .9), rows=11, cols=14)
        s.plate("fruit", [(-.10 * long, -1.02 * long), (.0, -.86 * long), (.10 * long, -1.02 * long), (.03 * long, -.80 * long), (-.03 * long, -.80 * long)], -.006, .006, tint * .7, .002)
        if hung:
            s.cord([(0, 0, 0), (0, -long * .11, 0)], .008)
        s.stud((-.05 * long, -.20 * long, -.055 * long), -Z, long * .016, INK)


def counter(s):
    """市集的货台：立柱、竖板、宽台面，朝路那面挂一圈月牙布边；台后立着一根横杆，晾着蒜辫、干鱼和布。"""
    n, r = s.prop["turn"], s.rng
    tint = (CORAL * .95, TEAL * 1.45, np.array([.56, .36, .08]))[n]
    w, h, d = 4.72, 1.475, 1.42
    a, b = w / 2, d / 2
    for x in (-a + .08, -.80, .80, a - .08):
        for z in (-b + .08, b - .08):
            s.plank((x, (h - .07) / 2, z), (.15, h - .07, .15), DARK)
    for z in (-1, 1):
        for i in range(12):
            x = (i - 5.5) * (w - .30) / 12
            s.plank((x, .72, z * (b - .075)), ((w - .30) / 12 - .012, 1.20, .044), WOOD if r.random() < .6 else LIGHT)
        s.plank((0, .14, z * (b - .040)), (w - .10, .16, .050), DARK)
    for x in (-1, 1):
        for i in range(4):
            s.plank((x * (a - .070), .72, (i - 1.5) * (d - .30) / 4), (.044, 1.20, (d - .30) / 4 - .012), WOOD if i % 2 else LIGHT)
        s.plank((x * (a - .035), .14, 0), (.050, .16, d - .20), DARK)
    for i in range(5):                                          # 台面五条宽板，端头参差
        s.plank((r.normal(0, .015), h - .035, (i - 2) * (d + .10) / 5), (w + .14, .072, (d + .10) / 5 - .012), LIGHT if i % 2 else WOOD, split=i == 2)
    scallops(s, -a - .03, a + .03, h - .075, -b - .050, 13, tint, IVORY, .36)
    s.rod([(-a - .05, h - .085, -b - .040), (a + .05, h - .085, -b - .040)], .022, DARK, 7)
    for i, x in enumerate((-1.5, 0, 1.5)):                      # 每只货盘底下两根垫条，旁边一块价牌
        for z in (-.30, .30):
            s.plank((x, h + .096, z), (1.18, .192, .075), DARK)
        with s.sit((x + .70, h, -b + .10), yaw=r.normal(0, .10), x=-.18):
            s.plank((0, .16, 0), (.34, .24, .028), kind="paint", tint=DEEP, worn=BARE)
            for y, long in ((.205, .20), (.13, .13)):
                s.plank((-.01, y, -.017), (long, .020, .006), kind="fruit", tint=IVORY, warp=.002)
    # 台后的晾杆
    for x in (-a + .10, a - .10):
        s.rod([(x, h - .02, b - .10), (x + r.normal(0, .02), 2.78, b - .10)], (.050, .042), WOOD, 9, bow=.015)
        s.lash((x, 2.66, b - .10), Y, .048, 3, .016)
        s.puff("wood", (x, 2.80, b - .10), (.058, .036, .058), TONE[DARK], rows=6, cols=10)
    s.rod([(-a - .10, 2.66, b - .14), (a + .10, 2.66, b - .14)], .034, LIGHT, 8, bow=.03)
    hang = [("garlic", "fish", "cloth", "pepper", "fish", "garlic"), ("cloth", "pepper", "garlic", "lamp", "cloth", "pepper"), ("lamp", "garlic", "pepper", "cloth", "garlic", "fish")][n]
    for i, what in enumerate(hang):
        x = (i - 2.5) * .74 + r.normal(0, .04)
        at = (x, 2.63, b - .14)
        if what == "garlic":
            garlic(s, at, 13)
            garlic(s, (x + .17, 2.63, b - .14), 10)
        elif what == "pepper":
            garlic(s, at, 14, np.array([.52, .055, .025]), .044)
            garlic(s, (x + .15, 2.63, b - .14), 11, np.array([.50, .080, .025]), .044)
        elif what == "fish":
            for k in range(3):
                fish(s, (x + k * .17 - .12, 2.63, b - .14), .46 + .05 * (k % 2), np.array([.42, .44, .42]), r.normal(0, .25))
        elif what == "lamp":
            s.cord([at, (x, 2.46, b - .14)], .010)
            s.lathe("cloth", (x, 2.06, b - .14), [(0, .05), (.02, .11), (.12, .165), (.24, .165), (.34, .11), (.36, .05)], cloth(tint, 1.1), 20, fine=2)
            for y in (2.055, 2.42):
                s.lathe("brass", (x, y, b - .14), [(-.012, .02), (-.012, .066), (.016, .066), (.016, .02)], GOLD * .8, 16, fine=1)
        else:
            u, v = np.meshgrid(np.linspace(0, 1, 9), np.linspace(-1, 1, 9), indexing="ij")
            with s.flutter(2.60, .62, .30):
                s.sheet(np.stack([x + v * .22 + .012 * np.sin(u * 5), 2.66 - u * .62, b - .175 + .030 * np.sin(v * 5 + u * 2) * u], -1), cloth(FABRIC[(i + n * 2) % 6]) * np.where((u > .72) & (u < .82), .60, 1.0)[..., None], .010, up=-Z)
    s.tufts([(-2.42, 0, -.88), (-1.1, 0, -.92), (.6, 0, -.93), (2.40, 0, -.86), (2.46, 0, .5)], .14, .30)


def cushion(s, a, b, tall, tint, e, buttons, pleats=0):
    """坐垫：四周一圈滚边，扣子往下拽出坑；圆的再起一圈放射的褶。"""
    turn = lambda q: np.arctan2(q[..., 2], q[..., 0])

    def tone(q):
        x, z = q[..., 0], q[..., 2]
        k = .95 + .10 * s.noise.at(x * 2.1 + s.count, z * 2.1)
        for u, v in buttons:                                 # 扣子周围一圈暗下去
            k = k * (1 - .34 * np.exp(-(((x * a - u) ** 2 + (z * b - v) ** 2) / .0042)))
        if pleats:
            k = k * (1 - .13 * np.clip(np.cos(turn(q) * pleats), 0, 1) ** 3 * np.clip(np.hypot(x, z) * 2, 0, 1))
        return cloth(tint) * k[..., None]
    s.puff("cloth", (0, tall * .90, 0), (a, tall, b), tone, e, rows=11, cols=32, bump=.05)
    t = np.arange(32) / 32 * TAU
    box = lambda q: np.sign(q) * np.abs(q) ** e[1]
    s.tube("cloth", np.stack([box(np.cos(t)) * a * 1.005, np.full(32, tall * .90) + .004 * np.sin(t * 5), box(np.sin(t)) * b * 1.005], -1), .013, cloth(tint, .72), 6, .05, loop=True)
    for u, v in buttons:
        s.puff("cloth", (u, tall * 1.86, v), (.020, .010, .020), cloth(tint, .5), rows=5, cols=8)
    s.count += 1


def settle(s):
    """市集的长椅：三副木架、六条坐板、一排弯背条，两头扶手；搭着垫子和毯子。"""
    n, r = s.prop["turn"], s.rng
    for x in (-1.62, 0, 1.62):
        for z, y in ((-.44, .56), (.42, .56)):
            s.plank((x, y / 2, z), (.15, y, .13), DARK)
        s.plank((x, .12, -.01), (.10, .11, .90), WOOD)
        s.plank((x, .565, -.01), (.13, .11, 1.06), DARK)
        with s.sit((x, .60, .47), x=.10):
            s.plank((0, .50, 0), (.13, 1.02, .11), DARK)
            s.puff("wood", (0, 1.03, 0), (.075, .050, .065), TONE[DARK], rows=6, cols=10)
    for i in range(6):
        s.plank((r.normal(0, .008), .690, -.475 + i * .172), (3.66, .075, .160), (LIGHT, WOOD)[int(r.random() < .4)], split=i == 3)
    with s.sit((0, .60, .455), x=.10):
        for y, high in ((.30, .10), (.93, .13)):
            s.plank((0, y, -.02), (3.62, high, .055), WOOD)
        for i in range(17):
            x = (i - 8) * .205
            if min(abs(x), abs(abs(x) - 1.62)) < .09:
                continue
            bend = .018 * np.cos(x * 1.8)
            s.plank((x, .615, -.020 - bend), (.105, .58, .026), LIGHT if i % 2 else WOOD)
        s.lathe("brass", (0, .93, -.052), [(-.004, .01), (-.004, .075), (.012, .070), (.016, .01)], GOLD * .85, 20, axis=-Z)
    for x in (-1.76, 1.76):                                     # 扶手
        s.plank((x, .84, -.40), (.10, .26, .09), DARK)
        s.plank((x, .985, -.03), (.15, .055, .98), LIGHT)
        s.puff("wood", (x, .985, -.53), (.080, .045, .055), TONE[LIGHT], rows=6, cols=12)
    # 坐垫、毯子、小东西
    for k, (x, tone) in enumerate((((-1.10, CORAL * .92), (.98, TEAL * 1.4)), ((-.96, np.array([.55, .36, .09])), (-.10, PALE * .9)), ((.98, CORAL * .85), (.14, LINEN)))[n]):
        with s.sit((x, .728, -.06), yaw=r.normal(0, .06)):
            cushion(s, .40, .36, .070, tone, (.35, .40), ((-.18, -.15), (.18, -.15), (-.18, .15), (.18, .15)))
    fold = np.array([IVORY, CORAL, TEAL * 1.3][n])
    u, v = np.meshgrid(np.linspace(0, 1, 15), np.linspace(-1, 1, 9), indexing="ij")     # 搭在椅背上的毯子：前头垂到坐面，后头垂一截
    x0 = (.76, 1.02, -1.06)[n]
    front, back = np.minimum(u * 1.5, 1), np.clip(u * 3 - 2, 0, 1)
    y = np.where(u < .667, .80 + front * .86, 1.66 - back * .46) + .012 * np.sin(v * 6 + u * 3)
    z = np.where(u < .667, .400 + front * .115, .545 + .075 * np.sin(np.clip(back * 3, 0, 1) * 1.57))
    band = (np.abs(np.mod(u * 7, 1) - .5) < .16)[..., None]
    s.sheet(np.stack([x0 + v * .36, y, z - .055 + .010 * np.cos(v * 7)], -1), np.where(band, cloth(fold), cloth(LINEN, .95)), .016, up=-Z)
    if n == 0:
        basket(s, (1.45, .728, .10), .20, .20, handle=True)
        for i in range(6):
            s.crop(produce.apple, (0, 0, 0, 1.0), .060, i % 3 == 0, at=(1.45 + .09 * np.cos(i * 1.2), .92 + .02 * (i % 2), .10 + .09 * np.sin(i * 1.2)))
    elif n == 1:
        mug(s, .62, .728, -.22, .62, IVORY, .8)
        s.plank((.98, .750, -.10), (.30, .045, .22), kind="paint", tint=CORAL * .8, yaw=.3, worn=IVORY)
    else:
        bundle(s, (-.72, .73, -.05), .22, FABRIC[1])
    s.tufts([(-1.80, 0, -.42), (-.8, 0, .50), (.9, 0, .52), (1.80, 0, .30), (.2, 0, -.44)], .14, .28)


def cask(s):
    """市集路口的木桶，各装各的：苹果、清水、土豆、鱼、花，还有一只当小桌使。"""
    n = s.prop["turn"]
    r, h = .545, 1.27
    tone = (WOOD, LIGHT, WOOD, LIGHT, WOOD, LIGHT)[n]
    shut = n == 5
    fat = keg(s, (0, 0, 0), r, h, tone, 16, (IRON * 1.5, IRON * 1.5, GOLD * .6, IRON * 1.5, GOLD * .6, GOLD * .6)[n], .07 if shut else .20, bung=shut)
    y, q = h - .20, r * .73
    if n == 0:
        s.disc("fruit", (0, y - .02, 0), q, np.array([.10, .06, .035]), rings=2, uv=False, ao=.5)
        for i in range(19):
            a, k = i * 2.4, .078 * np.sqrt(i)
            s.crop(produce.apple, (0, 0, 0, 1.0), .078, (0, 0, 1, 0, 1)[i % 5], at=(np.cos(a) * k, y + .10 + .10 * (1 - (k / q) ** 2), np.sin(a) * k))
    elif n == 1:                                                # 一桶清水，漂着两片叶子，桶沿挂着木勺
        s.disc("fruit", (0, y + .09, 0), q, lambda k, a: (np.array([.040, .105, .110]) * (1 + .35 * np.sin(k * 26)[..., None] * .4 + .5 * np.clip(k - .8, 0, 1)[..., None])), rings=9, uv=False)
        for a, k in ((.6, .16), (2.7, .24), (4.4, .10)):
            s.puff("fruit", (np.cos(a) * k, y + .096, np.sin(a) * k), (.055, .004, .026), np.array([.16, .27, .06]), yaw=a, rows=5, cols=10)
        s.rod([(.12, y + .06, -.16), (.36, h + .16, -.50)], .017, LIGHT, 7)
        s.lathe("wood", (.09, y + .02, -.13), [(0, .02), (0, .070), (.075, .085), (.070, .072), (.02, .055), (.018, .01)], TONE[LIGHT], 16, fine=2)
    elif n == 2:
        s.puff("fruit", (0, y - .02, 0), (q, .15, q), np.array([.30, .19, .09]), (.8, 1), rows=8, cols=22, bump=.14)
        spuds(s, (0, y + .06, 0), q * .86, 58, .074)
    elif n == 3:                                                # 冰上码着鱼
        s.puff("fruit", (0, y + .02, 0), (q, .11, q), np.array([.62, .72, .76]), (.8, 1), rows=8, cols=22, bump=.10)
        shine = (np.array([.58, .64, .66]), np.array([.62, .27, .17]), np.array([.42, .55, .56]))
        for i in range(9):                                     # 下头五条、上头四条，头尾错着码
            low, j = i < 5, i if i < 5 else i - 5
            with s.sit((0, y + (.125 if low else .185), 0), yaw=.5 if low else 1.25):
                flip = 1 if (j + low) % 2 else -1
                with s.sit((flip * .26, 0, (j - (2 if low else 1.5)) * .135 + s.rng.normal(0, .01)), z=-flip * np.pi / 2):
                    fish(s, (0, 0, 0), .50 + .03 * (j % 2), shine[(i * 2) % 3], np.pi / 2, hung=False)
    elif n == 4:
        s.puff("soil", (0, y + .0, 0), (q, .12, q), np.array([.9, .85, .8]), (.8, 1), rows=7, cols=20, bump=.12)
        s.mound((0, y + .04, 0), .34, .34, .30, .17, "shrub", (("daisy", "daisy", 9), ("five", "yellow", 9)), .14)
    else:                                                       # 盖着的一只：铺块布，摆着茶缸和一盘骰子
        s.throw((0, h - .065, 0), .56, .56, .10, CORAL * .85, yaw=.4, stripe=IVORY)
        mug(s, -.15, h - .045, -.12, .62, IVORY, 2.0)
        mug(s, .17, h - .045, .10, .62, PALE, 5.0)
        s.lathe("wood", (.02, h - .045, -.02), [(0, .01), (0, .10), (.030, .115), (.030, .100), (.012, .085), (.012, .01)], TONE[LIGHT], 20, fine=2)
        for x, z, a in ((.0, -.04, .3), (.05, .02, 1.1)):
            s.plank((x, h - .012, z), (.034, .034, .034), kind="fruit", tint=IVORY, yaw=a, warp=.001)
    a = .5 + n
    s.creep([(np.cos(a) * r * .90, .04, np.sin(a) * r * .90), (np.cos(a + .25) * (fat(.35) + .02), .45, np.sin(a + .25) * (fat(.35) + .02)), (np.cos(a + .5) * (fat(.62) + .02), .80, np.sin(a + .5) * (fat(.62) + .02))], (np.cos(a), .1, np.sin(a)), .14, 7) if n in (2, 4) else None
    s.tufts([(np.cos(t) * .56, 0, np.sin(t) * .56) for t in (.4 + n, 2.3 + n, 4.4 + n)], .16, .32)


def round_table(s):
    """市集的圆桌：拼板桌面包一圈铁边，四条弯腿抱着中柱；桌上一张吃着茶，一张摊着航路图。三只树墩凳各绑一只坐垫。"""
    n, r = s.prop["turn"], s.rng
    top = .885
    planks(s, (0, top - .045, 0), 1.555, 8, LIGHT, .080, turn=.35 + n)
    s.lathe("brass", (0, top - .045, 0), [(-.042, 1.550), (-.042, 1.592), (.042, 1.592), (.042, 1.550)], IRON * 1.45, 48, fine=1, sharp=20)
    for a in np.arange(12) / 12 * TAU:
        s.stud((np.cos(a) * 1.594, top - .045, np.sin(a) * 1.594), (np.cos(a), 0, np.sin(a)), .020, IRON * 2)
    for t in (.35 + n, .35 + n + np.pi / 2):                    # 桌面底下两道托梁
        s.plank((0, top - .135, 0), (2.7, .10, .13), DARK, yaw=t)
    s.lathe("wood", (0, 0, 0), [(.04, .02), (.04, .20), (.12, .21), (.20, .13), (.42, .115), (.60, .15), (.70, .20), (.76, .21)], TONE[WOOD], 18, fine=3)
    for a in np.arange(4) / 4 * TAU + .8:
        c = np.array([np.cos(a), 0, np.sin(a)])
        s.tube("wood", [c * .10 + Y * .30, c * .34 + Y * .24, c * .58 + Y * .10, c * .74 + Y * .045], [.062, .056, .050, .058], TONE[DARK], 9, .06)
    # 桌上的东西
    with s.sit((0, top, 0), yaw=.5 + n * 1.9):
        u, v = np.meshgrid(np.linspace(-1, 1, 27), np.linspace(-1, 1, 7), indexing="ij")          # 桌旗：两头垂过桌沿
        over = np.clip(np.abs(u) * 1.92 - 1.585, 0, 1)
        x = np.sign(u) * np.minimum(np.abs(u) * 1.92, 1.600 + over * .06)
        s.sheet(np.stack([x, .012 - over * .98 + .003 * np.sin(u * 40), v * .30], -1), np.where((np.abs(v) > .72)[..., None], cloth(IVORY), cloth((CORAL * .9, TEAL * 1.35)[n])) * np.where(np.abs(np.abs(u) - .93) < .02, .6, 1.0)[..., None], .012, up=Y)
    if n == 0:
        jug(s, .06, top + .012, .04, .46, PALE, IVORY, turn=1.0)
        for a, tint in ((.3, IVORY), (2.4, TEAL * 1.6), (4.5, CORAL)):
            mug(s, np.cos(a) * .86, top + .008, np.sin(a) * .86, .66, tint, a + 1)
            s.lathe("fruit", (np.cos(a + .42) * .98, top + .006, np.sin(a + .42) * .98), [(0, .02), (0, .10), (.012, .165), (.024, .172), (.014, .12), (.010, .01)], lambda q, w: np.where((q > .0185)[..., None], TEAL * 1.2, IVORY * .95), 26, fine=3)
        for i in range(5):
            a = i * 1.257
            s.crop(produce.loaf, (0, 0, 0), a, at=(-.50 + .11 * np.cos(a), top + .045 + .05 * (i == 4), -.42 + .11 * np.sin(a)), size=.62)
        s.lathe("wood", (-.50, top + .006, -.42), [(0, .02), (0, .22), (.035, .27), (.040, .255), (.014, .21), (.012, .01)], TONE[WOOD], 24, fine=2)
        for a, tone in ((5.35, 0), (5.7, 1), (1.45, 0)):
            s.crop(produce.apple, (0, 0, 0, 1.0), .062, tone, at=(np.cos(a) * .62, top + .06, np.sin(a) * .62))
    else:                                                       # 航路图：一张卷着边的图、罗盘、压图的石子和提灯
        u, v = np.meshgrid(np.linspace(-1, 1, 15), np.linspace(-1, 1, 11), indexing="ij")
        curl = .10 * np.clip(np.abs(u) - .82, 0, 1) ** 2 * 25
        with s.sit((-.10, top + .016, -.12), yaw=-.35):
            paper = np.broadcast_to(np.array([.74, .60, .36]), u.shape + (3,)) * (.92 + .10 * s.noise.at(u * 3, v * 3))[..., None]
            s.sheet(np.stack([u * .62, .004 + curl, v * .42], -1), paper / CANVAS, .006, up=Y)
            for cx, cz, q in ((-.30, -.10, .10), (.02, .12, .13), (.30, -.05, .09), (.08, -.24, .06)):
                t = np.linspace(0, TAU, 15)[:-1]
                s.tube("fruit", np.stack([cx + np.cos(t) * q * (1 + .18 * np.cos(t * 3 + cx * 9)), np.full(14, .010), cz + np.sin(t) * q * .7], -1), .006, TEAL * 1.1, 4, .06, loop=True)
            s.tube("fruit", [(-.30, .011, -.10), (-.14, .011, .06), (.02, .011, .12), (.18, .011, .02), (.30, .011, -.05)], .005, CORAL, 4, .05)
        s.lathe("brass", (.62, top + .008, -.34), [(0, .02), (0, .125), (.045, .130), (.050, .115), (.040, .110), (.038, .01)], GOLD * .9, 24, fine=2)
        s.disc("fruit", (.62, top + .049, -.34), .106, IVORY * .95, rings=2, uv=False)
        with s.sit((.62, top + .056, -.34), yaw=.7):
            s.plate("fruit", [(-.012, 0), (0, .088), (.012, 0)], -.003, .003, CORAL, .001, axes=np.stack([X, -Z, Y]))
            s.plate("fruit", [(-.012, 0), (0, -.088), (.012, 0)], -.003, .003, INK * 2, .001, axes=np.stack([X, -Z, Y]))
        mug(s, -.66, top + .008, .66, .66, IVORY, 1.4)
        mug(s, .95, top + .008, .42, .66, PALE, 3.6)
        rope_coil(s, (-.98, top + .004, -.42), .17, 2, .016, 1)
        for x, z in ((-.62, -.02), (.34, .20)):
            s.puff("stone", (x, top + .045, z), (.055, .034, .045), np.array([.8, .8, .8]), (.8, .8), rows=6, cols=9, bump=.10)
        s.lathe("brass", (.16, top + .006, .74), [(0, .02), (0, .085), (.022, .085), (.030, .050), (.034, .046), (.20, .046), (.206, .070), (.235, .055), (.262, .018), (.27, .004)], GOLD * .8, 20, fine=2)
        s.lathe("glow", (.16, top + .055, .74), [(0, .01), (0, .040), (.13, .040), (.132, .01)], np.array([1.0, .62, .24]), 14, fine=1)
    # 三只树墩凳：矮桌面一头，坐垫用绳兜住
    for i, (x, z) in enumerate(s.prop["stools"]):
        with s.sit((x, 0, z), yaw=r.random() * 6):
            log(s, (0, -.02, 0), (r.normal(0, .010), .70, r.normal(0, .010)), .535)
            tint = (CORAL * .9, TEAL * 1.4, np.array([.55, .37, .10]))[(i + n) % 3]
            with s.sit((0, .690, 0)):
                cushion(s, .445, .445, .075, tint, (.55, 1.0), ((0.0, 0.0),), 8)
            for a in np.arange(4) / 4 * TAU:
                c = np.array([np.cos(a), 0, np.sin(a)])
                s.cord([c * .30 + Y * .800, c * .455 + Y * .755, c * .552 + Y * .62, c * .556 + Y * .50], .012)
            t = np.arange(20) / 20 * TAU
            s.cord(np.stack([np.cos(t) * .556, np.full(20, .50), np.sin(t) * .556], -1), .016, loop=True)
        s.tufts([(x + np.cos(t) * .56, 0, z + np.sin(t) * .56) for t in (.7 + i, 3.0 + i, 5.0 + i)], .14, .28)


KINDS = ("Cargo", "Counter", "Settle", "Cask", "RoundTable")
MODELS = dict(Cargo=cargo, Counter=counter, Settle=settle, Cask=cask, RoundTable=round_table)


def rows():
    """照旧网格现量的落点。凳子不单列：各跟着离自己最近的圆桌。"""
    out = []
    for sid in geo.ISLANDS:
        found = lifeparts.yard(sid)
        tables = [r for r in found if r["kind"] == "RoundTable"]
        stools = {id(t): [] for t in tables}
        for r in found:
            if r["kind"] == "Stool":
                t = min(tables, key=lambda q: np.linalg.norm(q["mid"] - r["mid"]))
                stools[id(t)].append(tuple(r["mid"] - t["mid"]))
        for kind in KINDS:
            for k, r in enumerate(q for q in found if q["kind"] == kind):
                out.append(dict(id="%s_%s%d" % (kind, sid, k + 1), kind=kind, island=sid, at=np.array([r["mid"][0], r["floor"], r["mid"][1]]), yaw=r["yaw"], scale=1.0, turn=k, stools=stools.get(id(r), ())))
    return out
