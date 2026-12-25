"""旧屋身里有专门做法的几样：陶盆、木桶、木箱、草捆、纸灯、缆桩缆绳、烟囱、整块石台、木露台、门。照旧壳量出位置和尺寸，再整件重做。bodies.py、dome.py 用。"""
import sys
from functools import lru_cache
from pathlib import Path

import numpy as np
import shapely
import shapely.geometry as sg

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import lifekit  # noqa: E402
import masonry  # noqa: E402
import wares  # noqa: E402
from geo import unit  # noqa: E402
from lifekit import GOLD, IRON, IVORY, LINEN, TAU  # noqa: E402
from warekit import Ware  # noqa: E402

UP = np.array([0, 1., 0])
ROPE = np.array(carpentry.TONE["rope"])
TERRA = np.array([.46, .175, .085])


@lru_cache(None)
def bag(sid):
    import plants
    return plants.Bag(sid)


def ware(sid, key, at=(0, 0, 0), yaw=0.0):
    return Ware(dict(id="house_" + "_".join(str(k) for k in key), kind="House", island=sid, at=tuple(float(v) for v in at), yaw=float(yaw), scale=1.0), bag(sid))


def put(piles, sid, s):
    for kind, rows in s.gather().items():
        piles.loose(kind, sid).extend(rows)


def box_of(tri, part=None):
    """竖着摆的一块：底面中心、转角（局部 x 顺着长边）、(长, 高, 宽)。part 只看这段高度里的点。"""
    q = tri.reshape(-1, 3)
    if part is not None and ((q[:, 1] >= part[0]) & (q[:, 1] <= part[1])).sum() > 3:
        q = q[(q[:, 1] >= part[0]) & (q[:, 1] <= part[1])]
    ring = np.array(sg.MultiPoint(q[:, [0, 2]]).minimum_rotated_rectangle.exterior.coords)[:3]
    side = np.diff(ring, axis=0)
    size = np.linalg.norm(side, axis=1)
    e = side[np.argmax(size)] / size.max()
    c = (ring[0] + ring[2]) / 2
    return np.array([c[0], q[:, 1].min(), c[1]]), float(np.arctan2(-e[1], e[0])), (float(size.max()), float(np.ptp(q[:, 1])), float(size.min()))


def pot(piles, sid, tri, key):
    """陶盆：矮的是宽沿盆，高的是收口瓮；里头是土，花草由 plants.py 种。"""
    at, _, (w, h, d) = box_of(tri)
    s, r = ware(sid, key, at), (w + d) / 4 * .97
    look = lambda q, a: TERRA * (.90 + .10 * np.sin(q / r * 19) + .09 * np.sin(a * 2 + q * 5) - .22 * np.exp(-q / h / .10))[..., None]
    if h > w * .92:
        line = [(0, .02), (0, r * .52), (h * .05, r * .60), (h * .34, r * .96), (h * .55, r), (h * .80, r * .74), (h * .88, r * .70), (h * .91, r * .82), (h * .99, r * .84), (h, r * .78), (h * .97, r * .64), (h * .90, r * .60)]
        top, wide = h * .90, r * .62
    else:
        line = [(0, .02), (0, r * .58), (h * .05, r * .65), (h * .48, r * .86), (h * .74, r * .91), (h * .78, r * .99), (h * .97, r), (h, r * .95), (h * .98, r * .83), (h * .86, r * .80)]
        top, wide = h * .87, r * .82
    s.lathe("fruit", (0, 0, 0), line, look, sides=30)
    if h > .9:                                               # 大盆身上一圈回纹：压一道棱
        s.lathe("fruit", (0, 0, 0), [(h * .40, r * .80), (h * .41, r * (.99 if h > w * .92 else .88)), (h * .47, r * (1.02 if h > w * .92 else .905)), (h * .48, r * .80)], TERRA * .80, sides=30, fine=1)
    lifekit.soil(s, (0, top, 0), wide, .05)
    put(piles, sid, s)


def keg(piles, sid, tri, key, water=False):
    at, _, (w, h, d) = box_of(tri)
    s = ware(sid, key, at)
    wares.keg(s, (0, 0, 0), (w + d) / 4, h, count=16, lid=.10 if water else .05, bung=not water)
    if water:
        s.disc("fruit", (0, h - .11, 0), (w + d) / 4 * .74, (.07, .15, .17))
    put(piles, sid, s)


def crate(piles, sid, tri, key):
    at, yaw, (w, h, d) = box_of(tri)
    s = ware(sid, key, at, yaw)
    lifekit.crate(s, 0, 0, 0, w, h - .08, d, lid=True)
    put(piles, sid, s)


def hay(piles, sid, tri, key):
    """草捆：方方的一垛，草秆横着压实，两道草绳勒出凹腰，四面炸着毛。"""
    at, yaw, (w, h, d) = box_of(tri)
    s, tone = ware(sid, key, at, yaw), np.array([.62, .44, .15])
    look = lambda q: tone * (.66 + .30 * s.noise.at(q[..., 0] * 2.1 + 5, q[..., 1] * 19 + q[..., 2] * 15) + .16 * s.noise.at(q[..., 0] * 5, q[..., 2] * 7 + 40))[..., None]
    s.puff("fruit", (0, h / 2, 0), (w / 2, h / 2, d / 2), look, (.22, .22), rows=15, cols=36, bump=.045)
    for x in (-w * .24, w * .24):
        ring = np.array([(x, .02, -d / 2), (x, h * .5, -d / 2 - .012), (x, h - .02, -d / 2 + .03), (x, h + .012, 0), (x, h - .02, d / 2 - .03), (x, h * .5, d / 2 + .012), (x, .02, d / 2)])
        s.tube("wood", ring, .020, ROPE * .95, 6, .12)
    for i in range(int(70 * w * d)):
        side = s.rng.integers(5)
        q = np.array([s.rng.uniform(-w, w) / 2, s.rng.uniform(.04, h), s.rng.uniform(-d, d) / 2]) * .97
        q[[2, 2, 0, 1, 1][side]] = (-d / 2, d / 2, w / 2, h, h)[side] * .985 if side != 3 else h * .985
        e = np.array([s.rng.normal(0, 1), s.rng.normal(0, .5), s.rng.normal(0, .4)])
        e = unit(e) * s.rng.uniform(.07, .16)
        s.tube("fruit", [q - e, q, q + e], .009, tone * s.rng.uniform(.75, 1.25), 3, .3, ends=False)
    put(piles, sid, s)


def straw(piles, sid, tri, key):
    """地上撒的干草：不要那张平板，散着撒一层草秆。"""
    at, yaw, (w, _, d) = box_of(tri)
    s = ware(sid, key, at, yaw)
    wares.straw(s, (0, .03, 0), w / 2, d / 2, int(np.clip(w * d * 14, 40, 520)))
    put(piles, sid, s)


def lantern(piles, sid, tri, key):
    """纸灯笼：竹骨一圈圈鼓着，上下铜口，底下一把穗子。"""
    at, _, (w, h, d) = box_of(tri)
    s, r, y0, y1 = ware(sid, key, at), (w + d) / 4, h * .22, h * .86
    rib = lambda q, a: 1 - .030 * np.cos((q - y0) / (y1 - y0) * TAU * 7) * np.ones_like(a)
    s.lathe("glow", (0, 0, 0), [(y0, r * .55), (y0 + (y1 - y0) * .22, r * .90), (y0 + (y1 - y0) * .5, r), (y0 + (y1 - y0) * .78, r * .90), (y1, r * .55)], (1.0, .90, .74), sides=28, wave=rib, fine=16)
    for y, k in ((y0, -1), (y1, 1)):
        s.lathe("brass", (0, y, 0), [(-.03 * k, r * .50), (-.03 * k, r * .60), (.05 * k, r * .58), (.05 * k, .02)][::k], GOLD * .80, 24, fine=1)
    s.tube("brass", [(0, y1 + .04, 0), (0, h + .02, 0)], .014, IRON * 1.6, 5)
    s.lathe("fruit", (0, 0, 0), [(y0 - .02, .02), (y0 - .05, .045), (y0 - .10, .030), (.02, .062), (0, .055), (0, .01)], (.52, .10, .07), 12)
    put(piles, sid, s)


def rubble(piles, sid, tri, key):
    """墙脚掉下来的一小块石头：棱角磨圆，歪着，底下埋进土里一点。"""
    at, yaw, (w, h, d) = box_of(tri)
    s = ware(sid, key, at, yaw)
    s.hewn((0, h * .42, 0), (w, h * 1.15, d), masonry.LIME * s.rng.uniform(.86, 1.02), s.rng.normal(0, .3), (s.rng.normal(0, .14), s.rng.normal(0, .14)), edge=.06, rough=.03, chips=6)
    put(piles, sid, s)


# 残星瞭台四根石墩：中心 (x, z)，然后自下而上七道轮廓 (左, 右, 后, 前)：墩脚下沿、墩脚上沿、墩身下、墩身上、束腰、上柱、柱头。逐段照旧件量的，碰撞沿用旧件
PIERS = (
    ((296.24, 84.58), (-.55, .58, -.43, .42), (-.50, .52, -.39, .39), (-.39, .40, -.31, .33), (-.34, .32, -.27, .26), (-.36, .43, -.36, .38), (-.21, .28, -.22, .21), (-.26, .31, -.25, .25)),
    ((296.22, 82.07), (-.52, .51, -.42, .42), (-.46, .45, -.39, .39), (-.37, .38, -.32, .34), (-.28, .29, -.25, .26), (-.36, .42, -.40, .34), (-.19, .28, -.21, .17), (-.22, .31, -.26, .18)),
    ((293.67, 82.06), (-.36, .41, -.40, .41), (-.30, .39, -.34, .37), (-.25, .33, -.33, .32), (-.23, .33, -.25, .28), (-.39, .40, -.39, .35), (-.23, .25, -.22, .21), (-.27, .28, -.26, .22)),
    ((293.68, 84.60), (-.41, .51, -.42, .39), (-.38, .48, -.39, .37), (-.29, .42, -.34, .33), (-.28, .32, -.30, .27), (-.42, .37, -.38, .37), (-.26, .28, -.22, .20), (-.27, .28, -.24, .22)),
)


STAIR = .72                                                     # 石阶上段的斜度（弧度）


def piers(piles):
    """瞭台的石墩：一皮皮错缝的料石，墩脚、束腰、柱头各压一块整石。旧件是一堆碎壳拼的，照着换料会漏缝、露空框。"""
    for i, ((x, z), foot, step, low, high, band, neck, cap) in enumerate(PIERS):
        s = ware("S4", ("pier", i), (x, 26.0, z))
        low, high = np.array(low), np.array(high)

        def course(q, y0, y1, cut=0, edge=.030, tone=1.0):
            """一皮石头：cut 0 整块，1 左右两块，2 前后两块。"""
            q, f = list(q), s.rng.uniform(.40, .60)
            rows = [q]
            if cut:
                k = 2 * cut - 2
                mid = q[k] + (q[k + 1] - q[k]) * f
                rows = [[*q[:k], q[k], mid - .004, *q[k + 2:]], [*q[:k], mid + .004, q[k + 1], *q[k + 2:]]]
            for a, b, c, d in rows:
                s.hewn(((a + b) / 2, (y0 + y1) / 2, (c + d) / 2), (b - a, y1 - y0 - .008, d - c), masonry.LIME * tone * s.rng.uniform(.88, 1.06), s.rng.normal(0, .006), edge=edge, rough=.008, chips=3, step=.2)
        course(foot, -.12, .22, 1)
        course((np.array(foot) + step) / 2, .22, .52, 2)
        course(step, .52, .63, 0, .045, 1.05)
        for k in range(5):
            t0, t1 = k / 5, (k + 1) / 5
            course(low + (high - low) * (t0 + t1) / 2, .63 + 1.56 * t0, .63 + 1.56 * t1, 1 + (k + i) % 2)
        course((high + band) / 2, 2.19, 2.32, 0, .045)
        course(band, 2.32, 2.58, 0, .045, 1.05)
        for k in range(3):
            course(neck, 2.58 + .26 * k, 2.84 + .26 * k, (0, 1, 0)[k] if i % 2 else (1, 0, 2)[k])
        course((np.array(neck) + cap) / 2, 3.36, 3.44, 0, .02)
        course(cap, 3.44, 3.62, 0, .035, 1.05)
        for q, y0, y1 in ((step, -.05, .60), (high, .60, 2.40), (neck, 2.40, 3.55)):      # 石缝里头是实的，看不穿
            a, b, c, d = q
            s.hewn(((a + b) / 2, (y0 + y1) / 2, (c + d) / 2), (b - a - .05, y1 - y0, d - c - .05), masonry.SOIL, edge=.01, rough=0, chips=0, step=1.0, moss=0)
        put(piles, "S4", s)
    s = ware("S4", ("stair",), (294.93, 26.0, 86.1))             # 背后上瞭台的石阶：底下一座料石台，外头四级，上头两根斜石梁托三块踏板
    lay = lambda x0, x1, y0, y1, z0, z1, tone=1.0, edge=.03: s.hewn(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), masonry.LIME * tone * s.rng.uniform(.88, 1.06), s.rng.normal(0, .006), edge=edge, rough=.008, chips=3, step=.2)
    for k in range(4):
        cut = [-1.01, *np.sort(s.rng.uniform(-.55, .55, 1) + (-.25 if k % 2 else .25)), 1.0]
        for a, b in zip(cut, cut[1:]):
            lay(a + .004, b - .004, -.1 if not k else .36 * k, .36 * k + .352, -.26, .32)
    lay(-1.03, 1.02, 1.44, 1.57, -.30, .36, 1.05, .04)
    for x0, x1 in ((-1.07, -.58), (.47, 1.07)):
        lay(x0, x1, -.12, .64, -.30, .37)
    for k, (y1, z1) in enumerate(((.56, .76), (.88, .60), (1.19, .44), (1.50, .28))):
        lay(-.76, .59, -.1 if not k else y1 - .34, y1, .10, z1, 1.03)
    for x in (.71, -.675):
        s.hewn((x, 2.07, -.68), (.36, .33, 1.46), masonry.LIME * s.rng.uniform(.92, 1.04), 0.0, (STAIR, 0.0), edge=.03, rough=.008, chips=4)
    for k in range(3):
        lay(-.56, .57, 1.94 + .24 * k, 2.04 + .24 * k, -.70 - .235 * k, -.31 - .235 * k, 1.03, .02)
    put(piles, "S4", s)


def bollard(piles, sid, tri, key):
    """系缆桩：削圆的老木桩，铜箍铜帽，缆绳绕四圈。"""
    at, _, (w, h, d) = box_of(tri)
    s, r = ware(sid, key, at), min(w, d) / 2 * .94
    s.rod([(0, -.05, 0), (0, h * .5, 0), (0, h - .05, 0)], (r, r * .92, r * .88), "Sky_WoodDark", 16, every=.5)
    s.lathe("brass", (0, h - .20, 0), [(0, r * .86), (0, r * .96), (.13, r * .955), (.19, r * .80), (.215, r * .40), (.22, .01)], GOLD * .74, 24)
    for a in np.arange(6) / 6 * TAU:
        s.stud((np.cos(a) * r * .96, h - .13, np.sin(a) * r * .96), (np.cos(a), 0, np.sin(a)), .020, GOLD)
    a = np.linspace(0, TAU * 4.2, 90)
    y = h * .60 + a / TAU * .082
    s.tube("wood", np.stack([np.cos(a) * r * 1.03, y, np.sin(a) * r * 1.03], -1), .040, ROPE * .96, 7, .10)
    put(piles, sid, s)


def rope(piles, sid, tri, key, r=.042):
    """牵在两根桩之间的缆绳：照旧壳量中线，垂度不变。"""
    q = tri.reshape(-1, 3)
    flat = q[:, [0, 2]] - q[:, [0, 2]].mean(0)
    e = np.linalg.svd(flat, full_matrices=False)[2][0]
    t = flat @ e
    line = []
    for a, b in zip(np.linspace(t.min(), t.max(), 9)[:-1], np.linspace(t.min(), t.max(), 9)[1:]):
        ok = (t >= a - .06) & (t <= b + .06)
        if ok.any():
            line.append(((a + b) / 2, *(q[ok].min(0) + q[ok].max(0)) / 2))
    line = np.array(line)
    if len(line) < 3:
        return
    u = np.linspace(t.min() - .10, t.max() + .10, 15)
    p = np.stack([np.interp(u, line[:, 0], line[:, 1 + k]) if k != 1 else np.polyval(np.polyfit(line[:, 0], line[:, 2], 2), u) for k in range(3)], -1)
    s = ware(sid, key)
    s.cord(p, r)
    put(piles, sid, s)


def cloth(piles, sid, tri, key, tint=LINEN):
    """挂着的布：照旧布的四角重铺一张细布，下摆能飘。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    big = f[np.linalg.norm(f, axis=1).argmax()]
    n = unit((f * np.where(f @ big < 0, -1, 1)[:, None]).sum(0))     # 旧布常是正反两张贴在一起，直接相加会抵成零
    a = unit(np.cross(UP, n)) if abs(n[1]) < .9 else np.array([1., 0, 0])
    b = np.cross(n, a)
    b = b if b[1] > 0 else -b
    q = tri.reshape(-1, 3)
    c, u, v = q.mean(0), (q - q.mean(0)) @ a, (q - q.mean(0)) @ b
    x, y = np.meshgrid(np.linspace(u.min(), u.max(), 9), np.linspace(v.max(), v.min(), 11))
    p = c + x[..., None] * a + y[..., None] * b + n * (.02 * np.sin(x / max(np.ptp(u), .1) * 11) * (v.max() - y) / max(np.ptp(v), .1))[..., None]
    s = ware(sid, key)
    with s.flutter(float(p[..., 1].max()), float(np.ptp(p[..., 1])) + .01, .35):
        s.sheet(p, tint, .016)
    put(piles, sid, s)


def spin(at, yaw, p):
    """局部 (x, z) → 世界 (x, z)。"""
    c, s = np.cos(yaw), np.sin(yaw)
    p = np.asarray(p, float)
    return np.stack([at[0] + p[..., 0] * c + p[..., 1] * s, at[2] - p[..., 0] * s + p[..., 1] * c], -1)


def chimney(piles, sid, tri, key, plaster=None, pots=2, stone=masonry.LIME):
    """烟囱：错缝小砖（或灰墙）的身子，石压顶留口，口里两只陶烟筒，内壁熏黑。"""
    import bodies
    q = tri.reshape(-1, 3)
    y0, y1 = q[:, 1].min(), q[:, 1].max()
    at, yaw, (w, _, d) = box_of(tri, (y1 - .45, y1))
    whole = box_of(tri)
    if w < .5 or d < .5:
        at, yaw, (w, _, d) = whole
    w, d, thick = max(w, .62), max(d, .62), .17
    a, b = w / 2 - .085, d / 2 - .085                         # 身子比压顶收进一点
    ring = np.array([(-a, -b), (a, -b), (a, b), (-a, b)])
    p = spin(at, yaw, ring)
    high = y1 - thick - .02
    wall = []
    for i in range(4):
        (x0, z0), (x1, z1) = p[i], p[(i + 1) % 4]
        quad = np.array([(x0, y0, z0), (x1, y0, z1), (x1, high, z1), (x0, high, z0)])
        t = quad[[[0, 1, 2], [0, 2, 3]]]
        out = np.array([(x0 + x1) / 2 - at[0], 0, (z0 + z1) / 2 - at[2]])
        f = np.cross(t[0, 1] - t[0, 0], t[0, 2] - t[0, 0])
        wall.append(t if f @ out > 0 else t[:, ::-1])
    wall = np.concatenate(wall)
    shell = bodies.Shell(0, "clay", wall, None, np.full(len(wall), 9.0), np.ones(3))
    if plaster is None:
        bodies.brickwork(piles, sid, "", shell, (key, "shaft"))
    else:
        bodies.plasterwork(piles, sid, plaster, shell, (key, "shaft"))
    pile, rng = piles("stone", sid), np.random.default_rng(masonry.seed("chimney", key))
    e = min(.24, w * .28, d * .28)
    outer, inner = (w / 2 + .02, d / 2 + .02), (w / 2 - e, d / 2 - e)
    for i, (x0, z0, x1, z1) in enumerate(((-outer[0], -outer[1], outer[0], -inner[1]), (-outer[0], inner[1], outer[0], outer[1]), (-outer[0], -inner[1], -inner[0], inner[1]), (inner[0], -inner[1], outer[0], inner[1]))):
        shape = sg.Polygon(spin(at, yaw, [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]))
        masonry.slabs(pile, shape, y1, ("chimney", key, i), base=stone * .97, gap=.006, bevel=.035, drop=thick, moss=.30, sink=.006, spread=.07)
    hole = spin(at, yaw, [(-inner[0] - .02, -inner[1] - .02), (inner[0] + .02, -inner[1] - .02), (inner[0] + .02, inner[1] + .02), (-inner[0] - .02, inner[1] + .02)])
    floor = np.array([(x, y1 - .13, z) for x, z in hole])
    t = np.array([(0, 1, 2), (0, 2, 3)])
    t = t if np.cross(floor[1] - floor[0], floor[2] - floor[0])[1] > 0 else t[:, ::-1]
    big = min(inner) > .36                                     # 大烟囱：口里抹一层灰浆，烟筒坐在灰浆上
    pots = max(pots, int(round(inner[0] * 2 / .66))) if big else pots
    if big:
        floor = floor + UP * .10
    pile.add(floor, np.tile(UP, (4, 1)), t, np.array([.42, .36, .27]) if big else np.array([.075, .062, .055]), np.full(4, .72 if big else .6))
    s, r = ware(sid, (key, "pots"), (at[0], y1 - (.05 if big else .12), at[2]), yaw), float(np.clip(min(inner[1] * .82, inner[0] / max(pots, 1) * .86), .09, .27 if big else .20))
    for k in range(pots):
        x, tall, tone = (k - (pots - 1) / 2) * r * 2.25, rng.uniform(.40, .52), TERRA * rng.uniform(.90, 1.12)
        s.lathe("fruit", (x, 0, 0), [(0, r * .96), (tall * .12, r), (tall * .75, r * .84), (tall * .80, r * .98), (tall * .97, r * .96), (tall, r * .88), (tall * .96, r * .70), (tall * .4, r * .66)],
                lambda q, a, tone=tone, tall=tall: tone * (1 - .55 * np.clip((q / tall - .80) / .2, 0, 1) * np.ones_like(a))[..., None], 20)
        s.disc("fruit", (x, tall * .42, 0), r * .70, (.03, .026, .024), sides=16, rings=1)
    put(piles, sid, s)


def podium(piles, sid, tris, key, base):
    """裂成几块的石台拼回一整块：台面铺石板、边上一圈压边石，四面错缝砌石。"""
    import bodies
    tri = np.concatenate(tris)
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    size = np.linalg.norm(f, axis=1)
    flat = f[:, 1] > .8 * size
    y = tri[flat].mean(1)[:, 1]
    top = float(np.average(y, weights=size[flat]))
    q = tri[flat][np.abs(y - top) < .22].reshape(-1, 3)[:, [0, 2]]
    ring = np.array(sg.MultiPoint(q).minimum_rotated_rectangle.exterior.coords)[:4]
    low = float(tri[..., 1].min())
    pile, rng = piles("stone", sid), np.random.default_rng(masonry.seed("podium", key))
    e0, e1 = ring[1] - ring[0], ring[3] - ring[0]
    w, d = np.linalg.norm(e0), np.linalg.norm(e1)
    e0, e1 = e0 / w, e1 / d
    put_ = lambda x0, x1, z0, z1: sg.Polygon([ring[0] + e0 * x + e1 * z for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))])
    lip = .42                                                 # 压边石：四条边各一圈
    for side, (length, at) in enumerate(((w, lambda a, b: put_(a, b, -.03, lip)), (w, lambda a, b: put_(a, b, d - lip, d + .03)), (d - 2 * lip, lambda a, b: put_(-.03, lip, lip + a, lip + b)), (d - 2 * lip, lambda a, b: put_(w - lip, w + .03, lip + a, lip + b)))):
        count = max(2, int(round(length / .92)))
        cut = np.linspace(0, length, count + 1)
        cut[1:-1] += rng.uniform(-.10, .10, count - 1)
        for a, b in zip(cut[:-1], cut[1:]):
            masonry.slabs(pile, at(a, b), top + .012, ("podium", key, side, round(float(a), 2)), base=base * 1.04, gap=.007, bevel=.035, drop=.10, moss=.34, sink=.006, spread=.07)
    for j, part in enumerate(bodies.split_rows(sg.box(lip, lip, w - lip, d - lip), .74, 1.04, rng)):
        shape = shapely.transform(part, lambda c: ring[0] + c[:, :1] * e0 + c[:, 1:] * e1)
        masonry.slabs(pile, shape, top, ("podium", key, "in", j), base=base, gap=.008, bevel=.032, drop=.07, moss=.40, sink=.012, spread=.09)
    bed = np.array([(p[0], top - .045, p[1]) for p in ring])
    t = np.array([(0, 1, 2), (0, 2, 3)])
    t = t if np.cross(bed[1] - bed[0], bed[2] - bed[0])[1] > 0 else t[:, ::-1]
    pile.add(bed, np.tile(UP, (4, 1)), t, masonry.SOIL * 1.4, np.full(4, .55))
    masonry.wall(pile, list(ring), list(ring), low - .04, top - .085, .30, .74, ("podium", key, "wall"), base=base * .95, edge=.035, depth=.05, moss=.42)


def deck(piles, sid, tri, key, tone="Sky_Wood", lean=None):
    """木露台、木台面：平面上顺长铺板，侧面补一圈封边板。"""
    import bodies
    pile = piles("wood", sid)
    for i, face in enumerate(bodies.faces(tri, np.ones(len(tri)))):
        if face.n[1] < .8:
            if face.area > .05 and face.n[1] > -.3:
                bodies.timber(pile, face, tone, (key, i))
            continue
        shape = face.shape
        e = grain(shape)                                              # 板子顺着台面的长边，方向跟房子的墙对齐
        if lean is not None:
            d = np.array([np.cos(lean), 0, np.sin(lean)])
            turn = np.array([[d @ face.a, d @ face.b], [-(d @ face.b), d @ face.a]])
            e = unit(turn[np.argmax(np.abs(turn @ e))])
        along, across = face.a * e[0] + face.b * e[1], face.b * e[0] - face.a * e[1]
        shape = shapely.transform(shape, lambda c: np.stack([c @ e, c @ [-e[1], e[0]]], -1))
        x0, y0, x1, y1 = shape.bounds
        count = max(2, int(round((y1 - y0) / .23)))
        cut = np.linspace(y0, y1, count + 1)
        for k, (a, b) in enumerate(zip(cut[:-1], cut[1:])):
            strip = shape.intersection(sg.box(x0 - 1, (a + b) / 2 - .01, x1 + 1, (a + b) / 2 + .01))
            for g in getattr(strip, "geoms", [strip]):
                if g.is_empty or g.bounds[2] - g.bounds[0] < .12:
                    continue
                u0, _, u1, _ = g.bounds
                c = face.c + along * (u0 + u1) / 2 + across * (a + b) / 2 + face.n * (face.level - .018)
                carpentry.plank(pile, c, along, across, face.n, (u1 - u0, b - a - .012, .045), tone, ("deck", key, i, k, round(u0, 2)))


def grain(shape):
    """台面的横纵方向：各条边按长短投票，缺角、带小齿的外形也不会歪。返回长的那个方向。"""
    e = np.concatenate([np.diff(np.array(g.simplify(.04).exterior.coords), axis=0) for g in getattr(shape, "geoms", [shape]) if g.geom_type == "Polygon"])
    a, long = np.arctan2(e[:, 1], e[:, 0]), np.linalg.norm(e, axis=1)
    turn = np.angle((np.exp(4j * a) * long ** 2).sum()) / 4
    c = np.concatenate([np.array(g.exterior.coords) for g in getattr(shape, "geoms", [shape]) if g.geom_type == "Polygon"])
    return max((np.array([np.cos(q), np.sin(q)]) for q in (turn, turn + np.pi / 2)), key=lambda d: np.ptp(c @ d))


def hewn(low, high, top=True):
    """上下两圈四个角之间的一块（四面加顶），三角都朝外。"""
    low, high = np.asarray(low, float), np.asarray(high, float)
    centre, rows = (low.mean(0) + high.mean(0)) / 2, []
    for q in [(low[i], low[(i + 1) % 4], high[(i + 1) % 4], high[i]) for i in range(4)] + ([tuple(high)] if top else []):
        for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3])):
            t = np.array(t)
            f = np.cross(t[1] - t[0], t[2] - t[0])
            rows.append(t if f @ (t.mean(0) - centre) > 0 else t[::-1])
    return np.array(rows)


def finial(piles, sid, tri, key):
    """亭子顶上的宝顶：铜葫芦坐在莲座上。"""
    at, _, (w, h, d) = box_of(tri)
    s, r, h = ware(sid, key, at), min(.46, (w + d) / 4), max(h, 1.0)
    look = lambda q, a: GOLD * (.62 + .30 * np.clip(q / h, 0, 1))[..., None] * np.ones_like(a)[..., None]
    s.lathe("brass", (0, -.12, 0), [(0, r * .98), (.10 * h, r), (.16 * h, r * .62), (.21 * h, r * .52), (.34 * h, r * .88), (.47 * h, r * .82), (.57 * h, r * .38), (.61 * h, r * .35), (.71 * h, r * .54), (.80 * h, r * .44), (.88 * h, r * .15), (1.16 * h, .012)], look, 28)
    put(piles, sid, s)


def sconce(piles, sid, tri, key):
    """檐下挂的小铁灯：八角灯罩透着光。"""
    at, _, (w, h, d) = box_of(tri)
    s, r = ware(sid, key, at), .15
    s.lathe("glow", (0, 0, 0), [(.06, r * .74), (.30, r * .92)], (1.0, .92, .76), 16, fine=2)
    for y, prof in ((0, [(0, .02), (0, r * .6), (.05, r * .86), (.075, r * .80)]), (.30, [(0, r * 1.0), (.02, r * 1.25), (.10, r * .70), (.17, r * .22), (.21, r * .20), (.22, .01)])):
        s.lathe("brass", (0, y, 0), prof, IRON * 1.7, 16, fine=2)
    for a in np.arange(4) / 4 * TAU + .4:
        s.tube("brass", [(np.cos(a) * r * .80, .05, np.sin(a) * r * .80), (np.cos(a) * r * .98, .31, np.sin(a) * r * .98)], .011, IRON * 1.6, 5, .3, ends=False)
    put(piles, sid, s)


def hardware(piles, sid, at, n, wide, tall, key):
    """钉在木板门上的两道铁条、门环。at 是门脚中点（墙面上），n 朝外。"""
    s = ware(sid, (*key, "iron"), at, np.arctan2(-n[0], -n[2]))
    for y in (tall * .16, tall * .76):
        s.plank((0, y, -.072), (wide * .90, .09, .016), kind="brass", tint=IRON * 1.5, warp=.001)
        for x in np.linspace(-.42, .42, 5) * wide * .90:
            s.stud((x, y, -.081), (0, 0, -1), .022, IRON * 2.2)
    a = np.arange(17) / 16 * TAU
    c = np.array([wide * .32, tall * .46, -.090])
    s.tube("brass", c + np.stack([np.cos(a) * .080, np.sin(a) * .080 - .055, np.zeros(17)], -1), .014, GOLD * .75, 6, .05)
    s.stud(c + [0, .035, .010], (0, 0, -1), .038, GOLD * .62)
    put(piles, sid, s)


def door(piles, sid, at, n, wide, tall, key, spring=None, leaves=1, tone="Sky_Wood"):
    """木板门：竖板、背后横档、两道铁条、门环；spring 以上收成拱。at 是门脚中点，n 朝外。"""
    s = ware(sid, key, at, np.arctan2(-n[0], -n[2]))
    count = max(4, int(round(wide / .26)))
    w = wide / count
    crown = (lambda x: spring + (tall - spring) * np.sqrt(max(1 - (x / (wide / 2)) ** 2, 0))) if spring is not None else (lambda x: tall)
    s.plank((0, tall * .48, .035), (wide * .98, tall * .94, .03), "Sky_WoodDark", tint=.35)
    for k in range(count):
        x = -wide / 2 + w * (k + .5)
        h = crown(abs(x) + w * .30)
        gap = .010 if leaves == 1 or k != count // 2 else .030
        s.plank((x, h / 2, -.02), (w - gap, h, .055), tone)
    for y in (tall * .17, (spring or tall) * .80):
        for e in ((0,) if leaves == 1 else (-1, 1)):
            half = wide * (.90 if leaves == 1 else .42)
            s.plank((e * wide * .25, y, -.056), (half, .085, .018), kind="brass", tint=IRON * 1.5, warp=.001)
            for x in np.linspace(-.42, .42, 5 if leaves == 1 else 4) * half:
                s.stud((e * wide * .25 + x, y, -.066), (0, 0, -1), .020, IRON * 2.2)
    for e in ((.32,) if leaves == 1 else (-.07, .07)):
        c = np.array([e * wide, tall * .44, -.075])
        a = np.arange(17) / 16 * TAU
        s.tube("brass", c + np.stack([np.cos(a) * .075, np.sin(a) * .075 - .05, np.zeros(17)], -1), .013, GOLD * .75, 6, .05, loop=False)
        s.stud(c + [0, .035, .008], (0, 0, -1), .035, GOLD * .62)
    put(piles, sid, s)
