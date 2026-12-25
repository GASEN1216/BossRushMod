"""星盘、风标、花架、风铃架、风柱、听雨洞石、返航钟、钟拱：岛上的几处地标重做。

写法见 warekit.py，由 restock.py 一起写盘。轮廓照旧件：碰撞就是旧模型的表面。
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import masonry  # noqa: E402
import warekit  # noqa: E402
from lifekit import CORAL, GOLD, INK, IRON, TAU, TEAL, X, Y, Z, lattice, unit  # noqa: E402
from relics import AZURE, CLAY, RUST, around, bird, lozenge, mortar, ring_of, swirl  # noqa: E402
from warekit import CHALK, DARK, LIGHT, LIME, WOOD  # noqa: E402
from wares import TONE, banner, cloth, cloud_mark, facets, lantern, polygon, scroll, tassel  # noqa: E402

BRONZE = GOLD * .62                          # 旧铜
STEELY = IRON * 1.5


# ================================================================ 零件
def beam(s, a, b, wide, high, tone=WOOD, up=Y, **k):
    """两点之间一根方料。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = unit(b - a)
    side = unit(np.cross(d, np.asarray(up, float)))
    s.plank((a + b) / 2, (np.linalg.norm(b - a), high, wide), tone, axes=np.stack([d, np.cross(side, d), side]), **k)


def cuff(s, a, b, wide, high, at, long=.10, tint=STEELY, up=Y, nails=True):
    """箍在方料上的一道铁：a → b 之间 at（0..1）处。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = unit(b - a)
    side = unit(np.cross(d, np.asarray(up, float)))
    high_ = np.cross(side, d)
    c = a + (b - a) * at
    s.plank(c, (long, high + .030, wide + .030), kind="brass", tint=tint, axes=np.stack([d, high_, side]), warp=.001)
    if nails:
        for e in (-1, 1):
            for k in (-.28, .28):
                s.stud(c + side * e * (wide / 2 + .016) + high_ * k * high, side * e, .020, GOLD)


def hoop(s, at, normal, r, wide, thick, tint, sides=64, kind="brass"):
    """一圈扁带：绕 normal 的环，wide 是沿 normal 的宽，thick 是径向的厚。"""
    s.lathe(kind, at, [(-wide / 2, r - thick), (-wide / 2, r), (wide / 2, r), (wide / 2, r - thick), (-wide / 2, r - thick)], tint, sides, axis=normal, fine=1, sharp=20)


def rim(normal):
    """和 lathe 同一套方向：环面里的两根轴。"""
    up = unit(np.asarray(normal, float))
    side = unit(np.cross(up, Y if abs(up[1]) < .9 else X))
    return side, np.cross(side, up)


def ticks(s, at, normal, r, wide, count, tint=np.array([.055, .040, .025]), flat=False, long=5):
    """刻度：每 long 道一道长的。flat 刻在环的平面上（沿径向），不然刻在环的外沿。"""
    up = unit(np.asarray(normal, float))
    side, far = rim(up)
    a = np.arange(count) / count * TAU
    d = np.cos(a)[:, None] * side + np.sin(a)[:, None] * far
    e = -np.sin(a)[:, None] * side + np.cos(a)[:, None] * far
    size = np.where(np.arange(count) % long == 0, .92, .50)[:, None] * wide / 2
    look, reach = (np.broadcast_to(up, d.shape), d) if flat else (d, np.broadcast_to(up, d.shape))
    c = np.asarray(at, float) + d * r + look * .004
    w = e * .0055
    p = np.stack([c - w - reach * size, c + w - reach * size, c + w + reach * size, c - w + reach * size], 1)
    i = np.arange(count) * 4
    t = np.concatenate([np.stack([i, i + 1, i + 2], -1), np.stack([i, i + 2, i + 3], -1)])
    v = p.reshape(-1, 3)
    n = np.repeat(look, 4, 0)
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    t = np.where(((f * n[t[:, 0]]).sum(1) < 0)[:, None], t[:, ::-1], t)
    s.add("fruit", v, n, t, tint)


def star(s, at, look, up, r, tint, points=8, thick=.020, kind="brass"):
    """一颗浮起来的星：一长一短的尖，正中一颗钉。"""
    look, up = unit(np.asarray(look, float)), np.asarray(up, float)
    side = unit(np.cross(up, look))
    up = np.cross(look, side)
    a = np.arange(points * 2 + 1) / (points * 2) * TAU
    q = np.where(np.arange(points * 2 + 1) % 2 == 1, r * .26, np.where(np.arange(points * 2 + 1) % 4 == 0, r, r * .62))
    edge = np.asarray(at, float) + (np.cos(a) * q)[:, None] * up + (np.sin(a) * q)[:, None] * side
    for i in range(points * 2):                              # 每个尖两面，中脊高
        v = np.stack([edge[i], edge[i + 1], np.asarray(at, float) + look * thick])
        n = unit(np.cross(v[1] - v[0], v[2] - v[0]))
        n = n if n @ look > 0 else -n
        t = np.array([[0, 1, 2]] if np.cross(v[1] - v[0], v[2] - v[0]) @ look > 0 else [[0, 2, 1]])
        s.add(kind, v, np.tile(n, (3, 1)), t, tint)
    s.stud(np.asarray(at, float) + look * thick * .6, look, r * .12, np.asarray(tint) * 1.2, kind)


def bell(s, at, height, mouth, shoulder, tint, bosses=True, lines=True, crown=True):
    """铜钟：厚口、收腰、圆肩，肩上一圈乳钉，腰里两道云纹带，口沿起莲瓣。at 是钟口正中，返回母线 r(h)。"""
    at = np.asarray(at, float)
    lip = .075 * mouth
    outer = [(0, mouth - lip * .3), (0, mouth), (height * .045, mouth * 1.010), (height * .10, mouth * .955), (height * .22, mouth * .865), (height * .45, (mouth + shoulder) * .455), (height * .70, shoulder * 1.035), (height * .86, shoulder * .985), (height * .945, shoulder * .80), (height * .99, shoulder * .42), (height, .04)]
    r = lambda h: np.interp(h, [q[0] for q in outer[1:]], [q[1] for q in outer[1:]])
    noise, shift = s.noise, s.count * 1.9

    def patina(h, a):
        """铜绿顺着往下淌，藏在线脚底下；凸出来的地方磨亮。"""
        run = np.clip(noise.at(np.cos(a) * 3.1 + shift, np.sin(a) * 3.1 + h * .35) * 1.5 + noise.at(np.cos(a) * 9 + 4, np.sin(a) * 9 + h * 1.1) * .7 + .10, 0, 1)
        low = np.clip(1 - h / (height * .5), 0, 1)
        k = np.clip(run * (.40 + .45 * low), 0, .75)[..., None]
        return np.asarray(tint, float) * (1 - k) + np.array([.115, .235, .175]) * k
    s.lathe("brass", at, outer, patina, 56, fine=4, sharp=60)
    s.lathe("brass", at, [(height * .90, .02), (height * .80, shoulder * .80), (height * .40, (mouth + shoulder) * .40), (height * .06, mouth * .86), (0, mouth - lip * .3)], tint * .45, 40, fine=2, ao=lambda h, a: np.broadcast_to(np.clip(.75 - h / height, .12, 1), np.broadcast(h, a).shape))
    bright = np.asarray(tint, float) * 1.45
    if lines:
        for h, w in ((.115, .020), (.145, .012), (.40, .014), (.545, .014), (.575, .009), (.79, .014), (.82, .009), (.90, .012)):
            q = r(height * h)
            s.lathe("brass", at + Y * height * h, [(-w * 1.3, q - .010), (-w * .5, q + w), (w * .5, q + w), (w * 1.3, q - .010)], bright, 48, fine=1, sharp=70)
    skin = lambda a, h: at + np.stack([np.cos(a) * (r(h) + .004), h, np.sin(a) * (r(h) + .004)], -1)
    for i in range(10):                                      # 腰里一圈对卷的云
        a0 = i / 10 * TAU
        t = np.linspace(0, 1.45 * TAU, 17)
        q = .062 * height * (1 - .82 * t / t[-1])
        for e in (-1, 1):
            c = r(height * .475)
            s.tube("brass", skin(a0 + e * (.115 * height + np.cos(t + 2.4) * q) / c, height * .475 + np.sin(t + 2.4) * q), .0085 * height ** .5, bright, 4, .05, flat=.8)
    for i in range(16):                                      # 口沿一圈莲瓣
        a = (i + np.array([-.46, -.34, 0, .34, .46])) / 16 * TAU
        s.tube("brass", skin(a, height * np.array([.030, .070, .098, .070, .030])), .0075 * height ** .5, bright, 4, .06, ends=False)
    if bosses:                                               # 肩上三排乳钉，分四组
        for j, h in enumerate((.625, .675, .725)):
            for i in range(20):
                if i % 5 == 0:
                    continue
                a = (i / 20) * TAU
                d = np.array([np.cos(a), .05, np.sin(a)])
                s.stud(at + np.array([np.cos(a) * r(height * h), height * h, np.sin(a) * r(height * h)]) - d * .006, d, .026 * height ** .5, bright)
    if crown:                                                # 蒲牢钮：两道拱、一圈座
        s.lathe("brass", at + Y * height, [(-.03, shoulder * .34), (.03, shoulder * .30), (.05, shoulder * .16), (.05, .02)], bright, 24, fine=2)
        for a in (0, np.pi / 2):
            d = np.array([np.cos(a), 0, np.sin(a)])
            s.tube("brass", [at + Y * (height + .02) - d * shoulder * .20, at + Y * (height + .15) - d * shoulder * .19, at + Y * (height + .25), at + Y * (height + .15) + d * shoulder * .19, at + Y * (height + .02) + d * shoulder * .20], [.040, .036, .044, .036, .040], bright, 8, .04)
    return r


def clapper(s, at, top, r, tail, tint=STEELY):
    """钟锤：铁杆、铁球，底下一段绳和一把穗。"""
    at = np.asarray(at, float)
    s.tube("brass", [at + Y * top, at], .022, tint, 7, .3, ends=False)
    s.puff("brass", at, (r, r * 1.12, r), tint, rows=10, cols=18)
    s.cord([at - Y * r, at - Y * (r + tail * .5) + X * .012, at - Y * (r + tail)], .017)
    tassel(s, at - Y * (r + tail + .02), .24, CORAL, .032)


# ================================================================ 星盘
def astrolabe(s):
    """残星工坊的浑天仪：收分石座四面嵌星，铜卷托着地平圈，里头一层层环，旁边架一支望远镜。"""
    c = np.array([-.85, 0, 0])
    k = np.sqrt(2)
    with s.sit(c, yaw=np.radians(30)):
        s.hewn((0, .17, 0), (1.92, .37, 1.92), LIME * .95, chips=8, edge=.05, moss=.55)
        s.hewn((0, .47, 0), (1.54, .27, 1.54), LIME * 1.02, chips=5)
        q = dict(turns=facets(4, .055, TAU / 8), wave=polygon(4, TAU / 8))
        s.lathe("stone", (0, 0, 0), [(.60, .02), (.60, .69 * k), (.645, .705 * k), (.70, .665 * k)], CHALK * .92, fine=2, **q)
        s.lathe("stone", (0, 0, 0), [(.70, .630 * k), (1.44, .505 * k)], LIME * 1.0, fine=4, **q)
        s.hewn((0, 1.50, 0), (1.16, .13, 1.16), CHALK * .92, chips=4, edge=.03)
        s.hewn((0, 1.62, 0), (.98, .12, .98), CLAY * .92, chips=4, edge=.03)
        for i in range(4):                                   # 四面嵌的漆板：八角星，四角小钉
            with s.sit((0, 1.07, 0), yaw=i * TAU / 4):
                with s.sit((0, 0, -.569), x=np.radians(9.6)):
                    s.plank((0, 0, .010), (.80, .60, .035), kind="paint", tint=RUST * .95, warp=.001)
                    for x, y, w, h in ((0, .315, .90, .050), (0, -.315, .96, .050), (.425, 0, .050, .60), (-.425, 0, .050, .60)):
                        s.plank((x, y, -.004), (w, h, .055), kind="stone", tint=CHALK * .95, warp=.002)
                    star(s, (0, 0, -.010), -Z, Y, .235, GOLD * .85)
                    t = np.linspace(0, TAU, 33)[:-1]
                    s.tube("brass", np.stack([.265 * np.cos(t), .265 * np.sin(t), 0 * t - .010], -1), .007, GOLD * .75, 4, .06, loop=True)
                    for x in (-.35, .35):
                        for y in (-.235, .235):
                            s.stud((x, y, -.008), -Z, .020, GOLD * .9)
    s.lathe("brass", c, [(1.67, .02), (1.67, .33), (1.70, .345), (1.735, .30), (1.76, .20), (1.86, .135), (1.93, .15), (1.965, .215), (2.00, .215), (2.03, .10), (2.03, .02)], BRONZE, 32, fine=2)
    hub = c + Y * 2.95
    flat = unit(np.array([.225, 1, -.16]))                   # 地平圈往右下歪着
    side, far = rim(flat)
    lay = lambda a, q: hub + (np.cos(a) * side + np.sin(a) * far) * q
    for i in range(4):                                       # 四只托臂
        a = i * TAU / 4 + .55
        d = unit((lay(a, 1) - hub) * [1, 0, 1])
        s.tube("brass", [c + d * .15 + Y * 1.90, c + d * .42 + Y * 1.94, c + d * .80 + Y * 2.14, c + d * 1.03 + Y * 2.52, lay(a, 1.00) - flat * .03], [.040, .044, .042, .034, .030], BRONZE, 7, .10)
        scroll(s, c + d * .62 + Y * 2.24, .125, 1.35, 2.6, d, Y, .020, BRONZE)
        s.puff("brass", lay(a, 1.00) - flat * .035, (.046, .040, .046), GOLD, rows=7, cols=10)
    hoop(s, hub, flat, 1.07, .045, .17, GOLD * .62, 72)
    ticks(s, hub + flat * .0225, flat, .985, .10, 72, flat=True)
    s.lathe("brass", hub, [(.022, 1.07), (.034, 1.066), (.034, 1.050), (.022, 1.046)], GOLD * .95, 64, axis=flat, fine=1)
    up = unit(np.array([.30, 1, .12]))                       # 极轴
    turn = unit(np.cross(up, np.array([.42, 0, .91])))       # 子午圈：竖着，过极轴
    hoop(s, hub, turn, 1.135, .125, .055, GOLD * .70, 72)
    ticks(s, hub, turn, 1.135, .10, 72)
    s.tube("brass", [hub - up * 1.13, hub + up * 1.13], .018, GOLD * .9, 6, .5)
    for e in (-1, 1):
        s.puff("brass", hub + up * e * 1.10, (.050, .050, .050), GOLD, rows=7, cols=10)
    hoop(s, hub, up, .930, .095, .040, GOLD * .58, 60)       # 赤道圈
    ticks(s, hub, up, .930, .08, 60)
    tilt = unit(up + np.array([.05, -.10, .43]))             # 黄道圈：朱漆带，嵌一圈铜星
    hoop(s, hub, tilt, .845, .150, .030, RUST * 1.15, 60, "paint")
    for e in (-1, 1):
        s.lathe("brass", hub + tilt * e * .078, [(-.008, .82), (-.008, .856), (.008, .856), (.008, .82)], GOLD * .85, 60, axis=tilt, fine=1)
    a_, b_ = rim(tilt)
    for i in range(12):
        d = np.cos(i * TAU / 12) * a_ + np.sin(i * TAU / 12) * b_
        star(s, hub + d * .848, d, tilt, .055, GOLD, 4, .010)
    hoop(s, hub, unit(np.cross(up, turn) + up * .12), .700, .070, .035, GOLD * .66, 48)
    hoop(s, hub, unit(turn * .6 + np.cross(up, turn) * .8), .560, .055, .030, GOLD * .80, 44)
    s.puff("brass", hub, (.205, .205, .205), GOLD * .95, rows=15, cols=26)   # 正中的日，绕着一圈细环
    hoop(s, hub, tilt, .285, .018, .018, GOLD * .7, 36)
    s.puff("crystal", hub + a_ * .56 + tilt * .02, (.055, .055, .055), AZURE, rows=8, cols=12, glow=.6)
    tip = hub + Y * 1.13                                     # 顶上的星
    s.lathe("brass", tip, [(0, .05), (.03, .058), (.06, .030), (.13, .022), (.16, .040), (.19, .020), (.20, .008)], GOLD * .9, 14, fine=2)
    for look in (Z, X):
        for e in (-1, 1):
            star(s, tip + Y * .285, look * e, Y, .135, GOLD, 4, .012)
    # 望远镜
    a, b = np.array([-.30, 3.30, -.62]), np.array([1.90, 3.75, -.86])
    d = unit(b - a)
    long = np.linalg.norm(b - a)
    lea = RUST * .80
    s.lathe("brass", a, [(-.02, .02), (-.02, .062), (.03, .078), (.07, .078), (.10, .055), (.14, .060), (.52, .092)], GOLD * .80, 22, axis=d, fine=2)
    s.lathe("fruit", a, [(.52, .100), (1.12, .116)], lea, 22, axis=d, fine=2)
    s.lathe("brass", a, [(1.12, .108), (1.66, .126)], GOLD * .72, 22, axis=d, fine=2)
    s.lathe("fruit", a, [(1.66, .134), (long - .20, .146)], lea, 22, axis=d, fine=2)
    for h, q, w in ((.52, .112, .05), (.80, .112, .025), (1.12, .130, .06), (1.40, .124, .025), (1.66, .148, .06)):
        s.lathe("brass", a, [(h - w, q - .02), (h - w, q), (h + w, q), (h + w, q - .02)], GOLD, 22, axis=d, fine=1, sharp=20)
    s.lathe("brass", a, [(long - .20, .140), (long - .18, .172), (long - .02, .184), (long, .176), (long, .150), (long - .05, .146)], GOLD, 24, axis=d, fine=1, sharp=20)
    s.disc("fruit", b - d * .045, .150, (.035, .060, .090), d, 22, .030, 3)
    t = np.linspace(0, TAU, 19)[:-1]
    s.tube("brass", b - d * .10 + Y * .25 + np.stack([0 * t, np.sin(t), np.cos(t)], -1) * .075, .009, GOLD, 5, .05, loop=True)
    s.tube("brass", [b - d * .10 + Y * .165, b - d * .10 + Y * .185], .010, GOLD, 5, .1)
    mount = a + d * .72
    for e in (-1, 1):                                        # 架子：从地平圈伸出来的叉
        w = unit(np.cross(d, Y)) * e
        s.tube("brass", [lay(-1.02, 1.0), mount - Y * .30 + w * .10, mount - Y * .10 + w * .155, mount + w * .150], [.030, .030, .026, .024], BRONZE, 7, .08)
        s.stud(mount + w * .150, w, .036, GOLD)
    spin = np.radians(30)
    at = lambda x, y, z: c + np.array([np.cos(spin) * x + np.sin(spin) * z, y, -np.sin(spin) * x + np.cos(spin) * z])
    s.creep([at(.96, .05, -.70), at(.82, .40, -.72), at(.70, .72, -.66), at(.60, 1.15, -.58), at(.56, 1.50, -.56)], unit(np.array([.6, .2, -.8])), .18, 12)
    s.creep([at(-.98, .05, -.55), at(-.80, .42, -.50), at(-.70, .85, -.42), at(-.62, 1.20, -.30)], unit(np.array([-.9, .2, -.3])), .17, 11)
    s.creep([at(-.40, .05, .98), at(-.36, .45, .80), at(-.30, .90, .66)], Z, .17, 10)
    s.tufts([(-2.05, 0, .35), (-1.75, 0, -.85), (-.75, 0, -1.25), (.35, 0, -.45), (.10, 0, .75), (-1.0, 0, 1.25)], .20, .42)
    s.fern([(.28, 0, .15), (-1.95, 0, -.25)])


# ================================================================ 风标
def wind_beacon(s):
    """悬根林的风标：放射石的圆墩，八根斜撑抱着一根高柱，三道拉绳，一头挂灯、一头挂幡，顶上铜公鸡。风杯另成一件，校准以后才转。"""
    foot, post = np.array([0, 0, -.25]), np.array([0, 0, -.35])

    def build(pile, c, y):
        c = s.to(foot)[[0, 2]]
        ring_of(pile, c, y - .05, y + .36, .55, 1.10, 9, (s.id, "a"), LIME * .94, start=.2, moss=.6)
        ring_of(pile, c, y + .34, y + .74, .45, .985, 8, (s.id, "b"), LIME, start=.6, moss=.5)
        ring_of(pile, c, y + .72, y + .92, .40, .93, 8, (s.id, "c"), CLAY * .90, start=.1, moss=.4)
        ring_of(pile, c, y + .90, y + 1.03, .24, 1.03, 8, (s.id, "d"), CHALK * .92, start=.35, moss=.35, bevel=.03)
        for r1, y0, y1 in ((1.075, -.05, .345), (.960, .30, .725), (.905, .68, .905)):
            mortar(pile, c, .30, r1, y + y0, y + y1)
        mortar(pile, c, .02, .95, y + .85, y + 1.005)
    around(s, build)
    oct_ = dict(turns=facets(8), wave=polygon(8))
    s.lathe("wood", post, [(1.00, .02), (1.00, .205), (1.60, .195), (3.4, .172), (5.24, .150), (5.24, .02)], TONE[WOOD], fine=3, upright=True, **oct_)
    for i in range(8):                                       # 斜撑：脚上包铁
        a = (i + .5) * TAU / 8
        d = np.array([np.cos(a), 0, np.sin(a)])
        lo, hi = foot + d * .70 + Y * 1.00, post + d * .165 + Y * 1.78
        beam(s, lo, hi, .115, .125, LIGHT if i % 3 else WOOD, d)
        cuff(s, lo, hi, .115, .125, .10, .14, up=d, nails=False)
    for y, h, q in ((1.80, .15, .222), (3.22, .12, .200), (4.42, .10, .186), (5.12, .13, .176)):
        s.lathe("brass", post + Y * y, [(-h / 2, q - .03), (-h / 2, q), (h / 2, q), (h / 2, q - .03)], STEELY, fine=1, sharp=10, **oct_)
        for i in range(8):
            t = (i + .5) * TAU / 8
            s.stud(post + [np.cos(t) * q * .925, y, np.sin(t) * q * .925], (np.cos(t), 0, np.sin(t)), .020, GOLD)
    for x, z in ((-.10, 1.75), (-1.65, -1.60), (1.60, -1.60)):   # 拉绳和坠石
        turn = np.arctan2(x, z)
        d = unit(np.array([x, 0, z]) - post * [1, 0, 1])
        with s.sit((x, 0, z), yaw=turn):
            s.hewn((0, .215, 0), (.54, .45, .54), LIME * .98, chips=6, edge=.04)
            s.plank((0, .52, 0), (.30, .19, .26), DARK)
            s.plank((0, .52, 0), (.315, .055, .275), kind="brass", tint=STEELY, warp=.001)
        ring = np.array([x, .66, z]) - d * .03
        t = np.linspace(0, TAU, 15)[:-1]
        w = np.cross(d, Y)
        s.tube("brass", ring + np.cos(t)[:, None] * w * .062 + np.sin(t)[:, None] * Y * .062, .014, STEELY, 6, .04, loop=True)
        top = post + d * .19 + Y * 2.98
        s.cord([ring + Y * .05, ring + (top - ring) * .5 - Y * .07, top], .027)
        s.lash(ring + (top - ring) * .045 + Y * .03, unit(top - ring), .030, 4, .016)
    s.lash(post + Y * 2.98, Y, .185, 4, .028)
    # 挂灯的横担
    d = unit(np.array([.60, 0, .80]))
    beam(s, post - d * .42 + Y * 4.66, post + d * 1.22 + Y * 4.66, .135, .155, WOOD)
    beam(s, post + d * .16 + Y * 4.18, post + d * .72 + Y * 4.60, .080, .085, DARK)
    cuff(s, post - d * .42 + Y * 4.66, post + d * 1.22 + Y * 4.66, .135, .155, .93, .11)
    s.lash(post + Y * 4.66, unit(d + Y * .75), .185, 3, .026)
    s.lash(post + Y * 4.66, unit(d - Y * .75), .185, 3, .026)
    lantern(s, post + d * 1.08, 6, 3.46, 4.00, .165, .200, TEAL * .85, .31, 4.27, hook=4.60)
    # 幡
    d = unit(np.array([-.60, 0, -.80]))
    out = np.array([.80, 0, -.60])
    s.rod([post + Y * 4.28 - d * .24, post + Y * 4.29 + d * .6, post + Y * 4.27 + d * 1.72], (.036, .036, .028), DARK, 8)
    s.puff("brass", post + Y * 4.27 + d * 1.74, (.045, .045, .045), GOLD, rows=7, cols=10)
    s.lash(post + Y * 4.28 + d * .20, d, .040, 4, .018)
    corner = post + Y * 4.20 + d * .46
    for q in np.linspace(.06, 1.06, 5):
        t = np.linspace(0, TAU, 9)[:-1]
        s.tube("cloth", corner + d * q + Y * .062 + np.cos(t)[:, None] * out * .050 + np.sin(t)[:, None] * Y * .062, .014, cloth(CORAL), 5, .06, loop=True)
    with s.flutter(corner[1], 2.05, .45):
        flag = banner(s, corner, d, 1.12, 1.92, np.array([.74, .66, .50]), CORAL * .92, out, .20, .05, 11, 21)
        cloud_mark(s, flag, (.5, .42), .52, 1.12 / 1.92, CORAL * .92, out, .055)
        for u in (0, 1):
            tassel(s, flag(np.array(u), np.array(1.0)) - Y * .02, .17, CORAL)
    # 顶上：转轴、方位箭、公鸡（风杯是另一件）
    s.lathe("brass", post, [(5.20, .02), (5.20, .165), (5.25, .170), (5.29, .085), (5.36, .060), (5.52, .042)], GOLD * .85, 16, fine=2)
    s.tube("brass", [post + Y * 5.50, post + Y * 6.42], .026, BRONZE, 8, .4)
    for a, long in ((0, 1.0), (TAU / 4, .86), (TAU / 2, .86), (TAU * .75, .86)):
        e = np.array([np.cos(a), 0, np.sin(a)])
        s.tube("brass", [post + Y * 6.13, post + Y * 6.13 + e * long * .84], .017, BRONZE, 6, .3)
        tip = post + Y * 6.13 + e * long * .80
        w = np.cross(e, Y)
        s.plate("brass", [(0, -.060), (.21, 0), (0, .060), (.045, 0)][:3], -.010, .010, GOLD, .004, axes=np.stack([e, w, np.cross(e, w)]), at=tip)
    s.puff("brass", post + Y * 6.13, (.060, .050, .060), GOLD, rows=7, cols=10)
    rooster(s, post + Y * 6.40, unit(np.array([0, 0, -1.0])))
    a = np.linspace(-.6, 1.2 * TAU, 13)
    h = np.linspace(.98, 2.9, 13)
    ring = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
    s.creep(post + ring * np.interp(h, [1, 1.7, 3], [.42, .24, .19])[:, None] + Y * h[:, None], ring, .17, 9)
    for a in (.4, 1.9, 3.3, 4.4, 5.6):
        e = np.array([np.cos(a), 0, np.sin(a)])
        s.creep([foot + e * 1.12 + Y * .02, foot + e * 1.10 + Y * .34, foot + e * 1.00 + Y * .70, foot + e * 1.05 + Y * (.98 if a < 3 else .86)], e, .18, 11)
    a = np.linspace(0, TAU, 12)[:-1] + .3
    s.tufts(foot + np.stack([np.cos(a) * 1.22, 0 * a, np.sin(a) * 1.22], -1), .20, .42)
    s.fern([(-1.05, 0, .75), (.98, 0, .88)])
    # 风杯：以轴心为原点的单独一件
    s.spin = (post + Y * 5.74, "beacon", wind_cups)


def wind_cups(s, hub):
    """风杯：四只半球的铜碗，绕着竖轴转。"""
    s.lathe("brass", hub, [(-.07, .03), (-.07, .062), (-.03, .078), (.03, .078), (.07, .055), (.10, .03)], GOLD, 14, fine=2)
    for i in range(4):
        a = i * TAU / 4
        d, e = np.array([np.cos(a), 0, np.sin(a)]), np.array([-np.sin(a), 0, np.cos(a)])
        s.tube("brass", [hub + d * .05, hub + d * .60], .015, BRONZE, 6, .3, ends=False)
        c = hub + d * .72
        s.lathe("brass", c - e * .06, [(-.10, .004), (-.095, .050), (-.060, .105), (0, .138), (.045, .148), (.045, .136), (0, .124), (-.055, .092), (-.082, .040), (-.086, .004)], lambda h, q: np.where((h > .02)[..., None], CORAL * .8, GOLD * .85), 18, axis=e, fine=2)


def rooster(s, at, look, k=1.0):
    """铜皮剪的公鸡：站在箭杆上，一面一层，羽毛是压出来的筋。"""
    look = unit(np.asarray(look, float))
    side = np.cross(Y, look)
    s.tube("brass", [at + Y * .03 - look * .62 * k, at + Y * .03 + look * .62 * k], .018, BRONZE, 6, .4)
    s.plate("brass", [(0, -.085), (.22, 0), (0, .085)], -.010, .010, GOLD, .004, axes=np.stack([look, Y, side]), at=at + Y * .03 + look * .60 * k)
    s.plate("brass", [(-.20, -.10), (.02, -.02), (.02, .02), (-.20, .10), (-.13, 0)][:4], -.010, .010, CORAL * .75, .004, axes=np.stack([look, Y, side]), at=at + Y * .03 - look * .52 * k)
    outline = np.array([(-.02, .07), (.06, .13), (.15, .20), (.235, .31), (.255, .40), (.245, .47), (.290, .485), (.335, .470), (.300, .515), (.262, .535), (.205, .545), (.150, .510), (.105, .430), (.040, .375), (-.050, .360), (-.120, .400), (-.150, .490), (-.200, .570), (-.290, .600), (-.375, .565), (-.420, .480), (-.415, .390), (-.375, .455), (-.330, .440), (-.360, .345), (-.310, .385), (-.275, .330), (-.300, .250), (-.225, .250), (-.170, .160), (-.090, .090)]) * k
    import shapely
    import shapely.geometry as sg
    tri = [np.array(g.exterior.coords)[:3] for g in shapely.constrained_delaunay_triangles(sg.Polygon(outline).buffer(0)).geoms]
    lift = lambda q, w: at + q[..., :1] * look + q[..., 1:2] * Y + w * side
    for e in (-1, 1):
        q = np.concatenate(tri)
        v = lift(q, .014 * e)
        t = np.arange(len(v)).reshape(-1, 3)
        f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) @ (side * e)
        t = np.where((f < 0)[:, None], t[:, ::-1], t)
        s.add("brass", v, np.tile(side * e, (len(v), 1)), t, GOLD * .85)
        for line in ([(-.16, .36), (-.24, .47), (-.33, .52), (-.39, .47)], [(-.17, .31), (-.27, .39), (-.34, .40)], [(-.10, .28), (.02, .20), (.12, .25), (.10, .34)], [(-.06, .25), (.03, .16), (.10, .19)], [(.13, .43), (.20, .33)], [(.17, .46), (.225, .37)]):
            s.tube("brass", lift(np.array(line) * k, .020 * e), .008 * k, GOLD * 1.1, 4, .05)
        s.stud(lift(np.array([.232, .492]) * k, .016 * e), side * e, .016 * k, INK, "fruit")
        s.plate("brass", np.array([(.165, .535), (.180, .600), (.205, .560), (.225, .615), (.245, .555), (.268, .590), (.262, .532)])[[0, 1, 3, 5, 6]] * k, .012 * e - .004, .012 * e + .004, CORAL * .75, .002, axes=np.stack([look, Y, side]), at=at)
    edge = np.concatenate([outline, outline[:1]])
    d = np.gradient(edge, axis=0)
    out = unit(d[:, :1] * -Y + d[:, 1:] * look)
    s.face("brass", np.stack([lift(edge, -.014), lift(edge, .014)]), GOLD, None, 1.0, out=np.stack([out, out]))
    for x in (-.03, .05):
        s.tube("brass", [at + Y * .03 + look * x * k, at + Y * .10 * k + look * (x + .01) * k], .010, GOLD, 5, .1)


# ================================================================ 花架
def pergola(s):
    """花架：四根方柱坐在石墩上，顶上一排横木，两头各一面斜格子，紫藤爬满半边。"""
    r = s.rng
    left, right, back, front = -1.52, 1.38, 1.72, -1.62
    corner = [(left, front), (right, front), (left, back), (right, back)]
    for x, z in corner:
        s.hewn((x, .30, z), (.64, .62, .64), LIME * r.uniform(.95, 1.05), r.normal(0, .02), chips=5, edge=.045)
        s.hewn((x, .665, z), (.56, .12, .56), CHALK * .90, r.normal(0, .02), chips=4, edge=.03)
        beam(s, (x, .72, z), (x, 3.14, z), .27, .27, WOOD, Z)
        cuff(s, (x, .72, z), (x, 3.14, z), .27, .27, .06, .10, up=Z)
        for e in (-1, 1):                                    # 膝撑
            q = np.array([x, 2.48, z + e * .12])
            if (-1.9 < z + e * .75 < 1.95):
                beam(s, q, (x, 3.08, z + e * .70), .085, .095, DARK, X)
    for x in (left, right):
        beam(s, (x, 3.255, -2.10), (x, 3.255, 2.14), .20, .25, WOOD)
        for e, z in ((-1, -2.10), (1, 2.14)):
            s.puff("wood", (x, 3.215, z), (.085, .070, .040), TONE[DARK], (.7, .7), rows=7, cols=12)
    for i, z in enumerate((-1.68, -.82, .04, .92, 1.78)):
        beam(s, (-2.12 + r.uniform(-.04, .04), 3.50, z), (2.10 + r.uniform(-.04, .04), 3.50, z), .17, .24, (LIGHT, WOOD, LIGHT, DARK, LIGHT)[i])
        for x in (left, right):
            s.stud((x, 3.625, z), Y, .030, STEELY)
    for i, x in enumerate(np.linspace(-1.85, 1.85, 8)):      # 最上头一层细竿
        s.rod([(x + r.normal(0, .03), 3.655, -2.0 + r.uniform(-.1, .1)), (x, 3.665, 0), (x + r.normal(0, .03), 3.655, 2.0 + r.uniform(-.1, .1))], .026, LIGHT, 6, .02)
    # 两头的斜格子：一根斜梁，上面铺满菱格，藤顺着爬
    for z, out in ((front - .02, -1), (back + .02, 1)):
        a, b = np.array([left + .10, .86, z]), np.array([right - .10, 3.10, z])
        beam(s, a, b, .085, .120, WOOD, Z)
        slope = (b[1] - a[1]) / (b[0] - a[0])
        edge = lambda x: a[1] + (x - a[0]) * slope
        for q in np.arange(-3.4, 3.4, .36):
            for way in (1, -1):                              # 两个方向的细条，裁在三角里
                t = np.linspace(0, 1, 90)
                x = left + .12 + t * (right - left - .24)
                y = 2.0 + q + way * (x - (left + right) / 2) * 1.05
                ok = (y > edge(x) + .03) & (y < 3.12)
                if ok.sum() < 8:
                    continue
                k = np.nonzero(ok)[0]
                p0, p1 = np.array([x[k[0]], y[k[0]], z + way * .017]), np.array([x[k[-1]], y[k[-1]], z + way * .017])
                if np.linalg.norm(p1 - p0) > .18:
                    beam(s, p0, p1, .022, .050, LIGHT if way > 0 else WOOD, Z, warp=.002)
        n = 92
        u, v = r.random(n) ** .75, r.random(n) ** .6
        x = left + .15 + (1 - u) * (right - left - .35)
        y = edge(x) + v * (3.12 - edge(x))
        s.leaves(np.stack([x, y, np.full(n, z + out * .07)], -1), (0, .25, out), .27, "wisteria", ("broad0", "broad1", "broad2"), .20)
        s.leaves(np.stack([x[::2], y[::2], np.full(len(x[::2]), z - out * .05)], -1), (0, .25, -out), .30, "wisteria", ("broad0", "broad3"), .20, .62)
        for x0 in np.linspace(left + .35, right - .1, 8):
            s.trail((x0 + r.normal(0, .06), 3.10, z), (0, 0, out), .30, r.uniform(.55, .95), "wisteria", ("wisteria0", "wisteria1"))
    # 顶上的藤：从两根柱子爬上来，铺开
    for x, z, e in ((left, front, -1), (right, back, 1)):
        a = np.linspace(0, 1.6 * TAU, 15)
        h = np.linspace(.10, 3.2, 15)
        ring = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
        q = np.interp(h, [0, .68, .80, 3.2], [.37, .35, .185, .175]) * np.minimum(1 / np.maximum(np.abs(ring[:, 0]), np.abs(ring[:, 2])), 1.28)      # 贴着方墩、方柱绕
        s.tube("wood", np.array([x, 0, z]) + ring * q[:, None] + Y * h[:, None], np.linspace(.046, .026, 15), (.36, .25, .16), 7, .10)
        s.creep(np.array([x, 0, z]) + ring * (q + .05)[:, None] + Y * h[:, None], ring, .23, 9, "wisteria", None)
    n = 300
    q = np.stack([r.uniform(-2.0, 2.0, n), r.uniform(3.66, 3.84, n), r.uniform(-2.05, 2.05, n)], -1)
    keep = s.noise.at(q[:, 0] * .55 + 3, q[:, 2] * .55) + .22 * np.sign(q[:, 0] * q[:, 2]) * -1 > -.30
    q = q[keep]
    s.leaves(q - Y * .07, Y, .40, "wisteria", ("broad0", "broad3"), .16, .60)
    s.leaves(q[::1] + Y * .02, Y, .32, "wisteria", ("broad0", "broad1", "broad2", "broad3"), .20)
    for p in q[r.permutation(len(q))[:20]]:
        d = r.normal(0, 1, 2)
        s.trail((p[0], 3.44, p[2]), (d[0], 0, d[1]), .27, r.uniform(.45, .80), "wisteria", ("wisteria0", "wisteria1"))
    for e in (-1, 1):                                        # 四边垂下来的花穗，一长一短
        for v in np.linspace(-1.95, 1.95, 15):
            s.trail((v + r.normal(0, .05), 3.60, e * 2.03), (0, 0, e), .34, r.uniform(.45, 1.05), "wisteria", ("wisteria0", "wisteria1"))
            s.trail((e * 2.12, 3.56, v + r.normal(0, .05)), (e, 0, 0), .34, r.uniform(.45, 1.05), "wisteria", ("wisteria0", "wisteria1"))
        v = np.linspace(-2.0, 2.0, 24)
        s.leaves(np.stack([v, 0 * v + 3.68, 0 * v + e * 1.98], -1), (0, .8, e), .34, "wisteria", ("broad0", "broad1", "broad3"), .20)
        s.leaves(np.stack([0 * v + e * 2.05, 0 * v + 3.66, v], -1), (e, .8, 0), .34, "wisteria", ("broad0", "broad1", "broad3"), .20)
    s.petals(q[r.permutation(len(q))[:46]] + Y * .10, Y, .24, "bloom0", "wisteria", .16)
    n = 26                                                   # 地上落的花瓣
    s.leaves(np.stack([r.uniform(-1.7, 1.7, n), np.full(n, .02), r.uniform(-1.8, 1.8, n)], -1), Y, .55, "wisteria", "fallen", 0, 1, .02)
    for x, z in corner:
        a = r.random(4) * TAU
        s.tufts(np.stack([x + np.cos(a) * .42, 0 * a, z + np.sin(a) * .42], -1), .18, .38)


# ================================================================ 风铃架
def chime_rack(s):
    """市集里的风铃架：两根绑绳的方柱挑一根横梁，五串铜管，底下坠着叶形的风板。"""
    r = s.rng
    z = .08
    for x in (-1.72, 1.67):
        with s.sit((x, 0, z)):
            q = dict(turns=facets(4, .05, TAU / 8), wave=polygon(4, TAU / 8))
            k = np.sqrt(2)
            s.lathe("stone", (0, 0, 0), [(-.03, .02), (-.03, .445 * k), (.38, .385 * k), (.44, .350 * k), (.44, .02)], CLAY * .95, fine=2, **q)
            s.lathe("stone", (0, 0, 0), [(.44, .300 * k), (.86, .245 * k), (.915, .215 * k), (.915, .02)], CHALK * .95, fine=2, **q)
            for i in range(4):
                look = np.array([np.sin(i * TAU / 4), 0, np.cos(i * TAU / 4)])
                side = np.array([np.cos(i * TAU / 4), 0, -np.sin(i * TAU / 4)])
                swirl(s, look * .278 + Y * .665, side, unit(Y - look * .13), look, .105, 1.5, 2.4, .017, CHALK * 1.02)
            beam(s, (0, .88, 0), (0, 3.56, 0), .27, .27, WOOD, Z)
            s.lathe("brass", (0, 3.555, 0), [(0, .02), (0, .155 * k), (.035, .160 * k), (.075, .085 * k), (.10, .03), (.10, .01)], BRONZE, fine=1, sharp=20, **q)
            s.lash((0, 1.26, 0), Y, .180, 4, .026)
        e = 1 if x < 0 else -1
        beam(s, (x + e * .10, 2.50, z), (x + e * .56, 2.98, z), .095, .105, DARK, Z)
        for t in (-1, 1):                                    # 交叉绑绳
            for f in (-1, 1):
                s.cord([(x - .18, 3.12 + t * .20, z + f * .155), (x, 3.12, z + f * .190), (x + .18, 3.12 - t * .20, z + f * .155)], .026)
    a, b = (-2.42, 3.125, z), (2.34, 3.125, z)
    beam(s, a, (0, 3.105, z), .20, .29, LIGHT)
    beam(s, (0, 3.105, z), b, .20, .29, LIGHT)
    cuff(s, (-.25, 3.105, z), (.25, 3.105, z), .20, .29, .5, .20)
    for x in (-2.44, 2.36):
        s.puff("wood", (x, 3.09, z), (.045, .105, .085), TONE[DARK], (.6, .6), rows=7, cols=12)
    for f in (-1, 1):                                        # 梁上的云纹
        for x in (-.95, .95):
            for e in (-1, 1):
                swirl(s, (x + e * .17, 3.110, z + f * .103), X * e, Y, Z * f, .080, 1.4, 2.5, .013, GOLD * .8, "brass")
    for i, (x, many) in enumerate(((-1.02, 3), (-.50, 4), (.03, 5), (.57, 4), (1.06, 3))):
        with s.sit((x, 0, z), yaw=r.uniform(-.5, .5)):
            s.lash((0, 3.10, 0), X, .155, 3, .013)
            s.cord([(0, 2.96, 0), (0, 2.46, 0)], .012)
            s.lathe("wood", (0, 2.36, 0), [(0, .02), (0, .165), (.018, .178), (.052, .172), (.070, .120), (.095, .030), (.095, .01)], TONE[DARK], 20, fine=1)
            s.puff("brass", (0, 2.475, 0), (.026, .030, .026), GOLD, rows=6, cols=9)
            for j in range(many):
                t = j / many * TAU + .4
                p = np.array([np.cos(t) * .120, 0, np.sin(t) * .120])
                long = .48 + .19 * ((j * 2 + i) % many) / many
                top = 2.255
                s.cord([p + Y * 2.37, p + Y * top], .005)
                s.lathe("brass", p, [(top - long, .0245), (top - long + .006, .031), (top - .006, .031), (top, .0245)], GOLD * (.78 + .22 * (j % 2)), 9, fine=1, sharp=80)
                s.disc("fruit", p + Y * (top - long + .004), .026, INK * .6, -Y, 9, 0, 1)
            s.cord([(0, 2.36, 0), (.01, 1.95, 0), (0, 1.46, 0)], .008)
            s.lathe("wood", (0, 1.90, 0), [(-.02, .01), (-.02, .058), (.02, .058), (.02, .01)], TONE[LIGHT], 14, fine=1)
            q = np.linspace(-1, 1, 11)                       # 叶形风板
            w = .118 * (1 - np.abs(q) ** 1.7) + .004
            u = np.linspace(-1, 1, 5)
            leaf = np.stack([w[:, None] * u[None], np.broadcast_to(1.235 + q[:, None] * .225, (11, 5)), .030 * (u[None] ** 2) * np.ones((11, 1)) + .02 * q[:, None] ** 2], -1)
            s.sheet(leaf, (TEAL, CORAL * .9, AZURE * np.array([.4, .5, .6]), CORAL * .9, TEAL)[i], .014, "paint")
            s.tube("brass", [(0, 1.45, -.012), (0, 1.235, -.012), (0, 1.02, .008)], .007, GOLD, 5, .08)
    for x, e in ((-1.72, -1), (1.67, 1)):
        a = np.linspace(0, 1.35 * TAU, 13) + (2 if e > 0 else 0)
        h = np.linspace(.05, 3.0 if e < 0 else 2.3, 13)
        ring = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
        s.creep(np.array([x, 0, z]) + ring * np.interp(h, [0, .44, .9, 1.0, 3], [.52, .46, .32, .20, .19])[:, None] + Y * h[:, None], ring, .165, 9)
        a = np.arange(5) * 1.3
        s.tufts(np.stack([x + np.cos(a) * .55, 0 * a, z + np.sin(a) * .55], -1), .18, .36)


# ================================================================ 风柱
def wind_pillar(s):
    """鸣风栈道的石柱：方座、赭红龛座、拧着的柱身，顶上一只铜环，长梁从环上架过去。"""
    r = s.rng
    s.hewn((0, .145, 0), (1.26, .32, 1.26), LIME * .95, chips=7, edge=.045, moss=.6)
    s.hewn((0, .395, 0), (.98, .19, .98), LIME * 1.02, chips=4)
    k = np.sqrt(2)
    q = dict(turns=facets(4, .055, TAU / 8), wave=polygon(4, TAU / 8))
    s.lathe("stone", (0, 0, 0), [(.48, .02), (.48, .372 * k), (.88, .350 * k), (.88, .02)], CLAY * .95, fine=2, **q)
    for i in range(4):                                       # 四面小龛
        with s.sit((0, .68, 0), yaw=i * TAU / 4):
            t = np.linspace(0, np.pi, 11)
            p = np.concatenate([[(.135, -.13)], np.stack([.135 * np.cos(t), .02 + .125 * np.sin(t)], -1), [(-.135, -.13)]])
            s.tube("stone", np.c_[p, np.full(len(p), -.362)], .026, CHALK, 6, .05)
            s.plate("fruit", p, -.359, -.352, np.array([.10, .040, .022]), .001)
            for x in (-.27, .27):
                swirl(s, (x, .02, -.362), X * np.sign(x), Y, -Z, .070, 1.3, 2.4, .012, CHALK * .98)
            if i == 0:                                       # 正面那龛里点着一小盏
                s.lathe("brass", (0, -.12, -.345), [(0, .01), (0, .045), (.02, .055), (.035, .040), (.035, .01)], GOLD, 12, fine=1)
                s.puff("glow", (0, -.055, -.345), (.020, .042, .020), (1, 1, 1), rows=7, cols=8)
    for y, h, w, tone in ((.915, .085, .43, CHALK), (.985, .070, .37, LIME), (4.02, .070, .315, LIME), (4.095, .085, .375, CHALK)):
        s.hewn((0, y, 0), (w * 2, h, w * 2), tone * .95, chips=3, edge=.022)
    # 拧着的柱身：八道棱绕上去
    a = np.arange(57) / 56 * TAU
    h = np.linspace(1.02, 3.985, 27)[:, None]
    turn = 4 * a[None] + (h - 1.02) * 1.75
    lobe = np.abs(np.cos(turn)) ** .60
    worn = np.clip(np.stack([s.noise.at(np.cos(a) * 1.8 + 5, np.sin(a) * 1.8 + v * 1.3) for v in h[:, 0]]) - .25, 0, 1)
    taper = np.interp(h, [1.02, 1.09, 1.2, 3.8, 3.92, 3.985], [.325, .325, .300, .262, .285, .285])
    p = np.stack(np.broadcast_arrays(np.cos(a)[None] * taper * (.875 + .155 * lobe * (1 - .5 * worn)), h, np.sin(a)[None] * taper * (.875 + .155 * lobe * (1 - .5 * worn))), -1)
    v, n, t = lattice(p, True)
    out = np.stack(np.broadcast_arrays(np.cos(a)[None], 0 * h, np.sin(a)[None]), -1).reshape(-1, 3)
    if (n * out).sum() < 0:
        n, t = -n, t[:, ::-1]
    s.stone(v, n, t, LIME * (.92 + .16 * lobe).reshape(-1)[:, None], np.clip(.45 + .60 * lobe, .4, 1).reshape(-1), .42)
    s.lathe("stone", (0, 0, 0), [(4.13, .02), (4.13, .318 * k), (4.54, .340 * k), (4.54, .02)], CLAY * .95, fine=2, **q)
    for i in range(4):
        look, side = np.array([np.sin(i * TAU / 4), 0, np.cos(i * TAU / 4)]), np.array([np.cos(i * TAU / 4), 0, -np.sin(i * TAU / 4)])
        lozenge(s, look * .332 + Y * 4.335, side, Y, look, .100, .135, TEAL * .8, GOLD * .8)
    s.hewn((0, 4.590, 0), (.86, .10, .86), CHALK * .95, chips=4, edge=.026)
    s.hewn((0, 4.700, 0), (.62, .13, .62), LIME, chips=4, edge=.035)
    s.lathe("brass", (0, 0, 0), [(4.76, .02), (4.76, .150), (4.80, .160), (4.835, .110), (4.85, .070), (4.87, .02)], BRONZE, 18, fine=1)
    t = np.linspace(0, TAU, 33)[:-1]
    s.tube("brass", np.stack([0 * t, 5.150 + .290 * np.sin(t), .290 * np.cos(t)], -1), .040, GOLD * .75, 9, .06, loop=True)
    for a in (0, TAU / 4, TAU / 2, TAU * .75):
        s.puff("brass", (0, 5.150 + .290 * np.sin(a), .290 * np.cos(a)), (.058, .058, .058), GOLD, rows=7, cols=10)
    a = np.linspace(0, 2.2 * TAU, 25) + r.random() * 6
    h = np.linspace(.10, 4.3, 25)
    ring = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
    s.creep(ring * np.interp(h, [0, .3, .5, .9, 1.1, 4.0, 4.3], [.72, .68, .52, .46, .33, .30, .42])[:, None] + Y * h[:, None], ring, .185, 9)
    a = np.arange(9) * TAU / 9
    s.tufts(np.stack([np.cos(a) * .82, 0 * a, np.sin(a) * .82], -1), .18, .38)
    s.fern([(.62, .28, -.42), (-.60, .28, .46)])


# ================================================================ 听雨洞石
def cave_rock(s):
    """圆角大石垒成的小山，当中一个黑沉沉的洞口，里头有几点晶光，檐上垂着藤。"""
    r = s.rng

    def block(at, half, yaw=0.0, level=3, round_=.74):
        """一块圆角方石：八个角收一收，再在凸包里雕岩层。"""
        q = np.array([(x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float)
        q = np.concatenate([q * [round_, 1, round_], q * [1, round_, round_], q * [round_, round_, 1], q * [.82, .82, .82]])
        q = q * (1 + r.normal(0, .075, q.shape)) * np.asarray(half, float)
        a, b = r.normal(0, .085, 2)                          # 每块各朝一边歪一点，不像一摞馒头
        q = q @ np.array([[1, 0, 0], [0, np.cos(a), np.sin(a)], [0, -np.sin(a), np.cos(a)]]) @ np.array([[np.cos(b), np.sin(b), 0], [-np.sin(b), np.cos(b), 0], [0, 0, 1]])
        s.rock(np.asarray(at, float) + q @ warekit.turned(yaw), "block", level)
    # 洞里的后壁先立起来，压暗
    block((-.05, 1.35, .75), (1.60, 1.65, 1.10), .05, 4)
    # 齐胸以下的大石照旧洞石的外缘收着摆：碰撞还是旧石头的表面，出去半米就会让人穿进石头里
    for at, half, yaw in (((-1.79, .95, -1.05), (.92, 1.32, 1.05), .10), ((1.67, .92, -.99), (.84, 1.28, 1.02), -.12), ((-1.62, 2.55, -.62), (.88, .72, .98), .25), ((1.66, 2.55, -.55), (.95, .75, 1.0), -.20),
                          ((-.02, 3.10, -.92), (1.42, .62, .98), .04), ((-1.80, .90, .96), (.95, 1.25, 1.14), -.10), ((1.72, .88, .92), (1.00, 1.18, 1.16), .12), ((.22, 1.15, 1.97), (1.34, 1.45, .90), .06),
                          ((.42, 4.15, .42), (1.12, .88, 1.05), .35), ((-.95, 3.60, .55), (.78, .72, .85), -.3), ((1.45, 3.35, 1.0), (.80, .75, .85), .4), ((-.30, 2.75, 1.45), (1.25, .85, .90), 0)):
        block(at, half, yaw, 3, .64 if at[2] > .9 and at[1] < 1 else .74)
    for at, half, yaw in (((-1.60, .28, -2.24), (.55, .42, .50), .3), ((1.50, .26, -2.34), (.62, .38, .50), -.2), ((2.62, .30, -.05), (.42, .45, .60), .2), ((-2.62, .26, .10), (.40, .40, .55), .1), ((.95, .16, -2.60), (.30, .24, .28), .5), ((-2.45, .22, -2.05), (.36, .32, .34), .7), ((1.78, .30, 2.52), (.52, .44, .46), .3), ((-1.62, .86, 2.02), (.62, .98, .58), .15)):
        block(at, half, yaw, 2)
    for v, _ in s.rows["land"]:                              # 洞口往里越走越黑
        q = ((v["p"].astype(float) - s.origin) @ s.basis.T) / s.k
        deep = np.clip((q[:, 2] + 1.95) / 1.15, 0, 1) * np.clip((1.12 - np.abs(q[:, 0] + .05)) / .22, 0, 1) * np.clip((2.62 - q[:, 1]) / .35, 0, 1)
        w = v["n"][:, 3].astype(float) * (1 - .88 * deep)
        v["n"][:, 3] = np.round(w).astype(v["n"].dtype)
    tint = AZURE * [.8, 1, 1]
    for foot, tip, k in (((-.42, .05, -.52), (-.55, .95, -.80), .125), ((-.60, .05, -.62), (-.82, .55, -.90), .085), ((-.22, .05, -.50), (-.16, .58, -.82), .080), ((.56, .05, -.50), (.68, .62, -.82), .090), ((.70, .05, -.62), (.90, .38, -.90), .060)):
        s.gem(foot, tip, k, tint, 6, .75, .72)
    for x in np.linspace(-1.35, 1.35, 13):                   # 檐上垂的藤
        s.trail((x + r.normal(0, .05), 2.72 - .16 * x * x + r.uniform(0, .25), -1.82 + .10 * x * x), (0, 0, -1), .42, r.uniform(.45, 1.05) * (1.25 if abs(x) > .7 else .8), "ivy")
    s.trail((-.30, 2.98, -2.14), (0, 0, -1), .34, 1.75, "ivy")      # 正对洞口垂下来最长的一挂
    s.trail((-.42, 2.86, -2.16), (0, 0, -1), .30, 1.05, "ivy")
    top = []
    for v, t in s.rows["land"][:14]:                         # 朝天的面上铺苔、长草
        q = ((v["p"].astype(float) - s.origin) @ s.basis.T) / s.k
        n = v["n"][:, :3].astype(float)
        n = unit(n)
        ok = np.nonzero((n[:, 1] > .72) & (q[:, 1] > .7))[0]
        if len(ok):
            top.append(q[ok[r.integers(0, len(ok), min(16, len(ok)))]])
    top = np.concatenate(top)
    buried = np.array([any(((np.abs(p - np.array(at)) / np.array(half)) < .80).all() for at, half in (((-.05, 1.35, .75), (1.6, 1.65, 1.1)), ((-.02, 3.10, -.92), (1.42, .62, .98)), ((.42, 4.15, .42), (1.12, .88, 1.05)), ((-.30, 2.75, 1.45), (1.25, .85, .90)), ((.22, 1.15, 1.97), (1.34, 1.45, .90)))) for p in top])
    top = top[~buried]
    s.leaves(top[::2] + Y * .03, Y, .62, "moss", "moss", 0, 1, .1)
    s.tufts(top[1::5], .22, .46)
    s.fern(top[3::9])
    a = np.linspace(0, TAU, 22)[:-1]
    s.tufts(np.stack([np.cos(a) * 2.86, 0 * a, np.sin(a) * 2.86], -1)[np.abs(a - 4.7) > .3], .22, .50)
    s.fern([(-1.55, 0, -2.95), (1.75, 0, -2.90), (-2.95, 0, -.95), (3.0, 0, .95), (-1.9, 0, 2.75)])
    s.creep([(1.30, 3.4, -1.45), (1.42, 2.7, -1.65), (1.35, 1.9, -1.95), (1.55, 1.1, -2.18)], (0, .1, -1), .24, 9)
    s.creep([(-1.55, 3.0, -1.45), (-1.30, 2.3, -2.05), (-1.16, 1.5, -2.24), (-1.10, .8, -2.24), (-1.12, .2, -2.40)], (-.05, .1, -1), .24, 13)


# ================================================================ 返航钟
def homecoming_bell(s):
    """归航钟庭正中的大钟：石台、四级台阶、两座雕花墩子，木架挑着一口老青铜钟。"""
    r = s.rng
    box = lambda x0, x1, z0, z1: s.to(np.array([(x0, 0, z0), (x1, 0, z0), (x1, 0, z1), (x0, 0, z1)], float))[:, [0, 2]]
    import shapely.geometry as sg

    def build(pile, c, y):
        fix = lambda q: q if sg.Polygon(q).exterior.is_ccw else q[::-1]
        body = fix(box(-1.76, .86, -2.24, 2.24))
        masonry.wall(pile, body, body, y - .05, y + .90, .46, .88, (s.id, "body"), LIME * .97, moss=.5, edge=.045, depth=.04)
        cap = sg.Polygon(fix(box(-1.80, .90, -2.24, 2.24)))
        band = sg.Polygon(fix(box(-1.50, .60, -2.00, 2.00)))
        masonry.border(pile, cap.difference(band.buffer(.012, join_style=2)), tuple(np.array(cap.centroid.coords)[0]), y + 1.05, .80, (s.id, "rim"), CHALK * .92)      # 压边石只铺外圈，压到铺面上会两层贴着闪
        masonry.crazy(pile, band, y + 1.045, .62, (s.id, "deck"))
        fill = fix(box(-1.74, .84, -2.30, 2.30))
        p = np.concatenate([np.c_[fill[:, 0], np.full(4, y + 1.0), fill[:, 1]]])
        t = np.array([[0, 2, 1], [0, 3, 2]])
        pile.add(p, np.tile(Y, (4, 1)), t if np.cross(p[2] - p[0], p[1] - p[0])[1] > 0 else t[:, ::-1], LIME * .50, .75, .4)
    around(s, build)
    # 两头的横块，四只角帽
    for e in (-1, 1):
        for x, w in ((-1.62, 1.06), (-.42, 1.30), (.82, 1.12)):
            s.hewn((x, .235, e * 2.56), (w - .012, .49, .82), LIME * r.uniform(.92, 1.02), r.normal(0, .008), chips=6, edge=.045, moss=.6)
        for x, w in ((-.98, 1.20), (.24, 1.18)):
            s.hewn((x, .725, e * 2.56), (w - .012, .47, .80), LIME * r.uniform(.96, 1.05), r.normal(0, .008), chips=5, edge=.045)
        for x in (-1.86, 1.12):
            s.hewn((x, .73, e * 2.56), (.56, .48, .82), CLAY * .95, r.normal(0, .02), chips=5, edge=.045)
            s.hewn((x, 1.000, e * 2.56), (.64, .09, .88), CHALK * .92, chips=4, edge=.024)
            for look in (np.array([0, 0, e]), np.array([np.sign(x), 0, 0])):
                side = np.cross(Y, look)
                half = .412 if look[2] else .282
                lozenge(s, np.array([x, .73, e * 2.56]) + look * half, side, Y, look, .110, .135, TEAL * .75, GOLD * .75)
        # 横块侧面一道回纹
        for x in np.arange(-.92, .60, .30):
            q = np.array([(0, 0), (0, .17), (.20, .17), (.20, .055), (.10, .055), (.10, .105)]) + [x, .645]
            s.tube("stone", np.c_[q, np.full(6, e * 2.965)], .013, CHALK, 4, .2, straight=True)
    for i in range(4):                                       # 台阶
        top, x0 = 1.05 - .262 * (i + 1), .86 + .325 * i
        for z0, z1 in ((-.76, .22 + .10 * (i % 2)), (.22 + .10 * (i % 2), 1.31)):
            s.hewn((x0 + .16, top / 2 - .02, (z0 + z1) / 2), (.34, top + .05, z1 - z0 - .010), LIME * r.uniform(.96, 1.08), 0, chips=4, edge=.035, moss=.4)
    # 墩子
    for e in (-1, 1):
        z = e * 1.82
        s.hewn((-.52, 1.135, z), (1.80, .18, 1.06), CLAY * .92, chips=4, edge=.03)
        s.hewn((-.52, 1.79, z), (1.52, 1.16, .90), CHALK * .98, chips=4, edge=.045, step=.30)
        s.hewn((-.52, 2.43, z), (1.66, .15, 1.00), CHALK * .90, chips=4, edge=.03)
        s.hewn((-.52, 2.585, z), (1.54, .17, .92), CLAY * .95, chips=4, edge=.035)
        s.hewn((-.52, 2.74, z), (1.38, .15, .84), CLAY * .85, chips=4, edge=.035)
        s.hewn((-.55, 2.87, z), (1.16, .13, .74), CHALK * .85, chips=3, edge=.03)
        for look, wide, out in ((Z * e, 1.10, .455), (-Z * e, 1.10, .455), (X, .60, .765), (-X, .60, .765)):   # 四面雕板：框、日、归鸟、浪
            side = np.cross(Y, look)
            at = np.array([-.52, 1.79, z]) + look * out
            for u, v, w, h in ((0, .41, wide, .045), (0, -.41, wide, .045), (wide / 2, 0, .045, .86), (-wide / 2, 0, .045, .86)):
                s.plank(at + side * u + Y * v, (w, h, .040), kind="stone", tint=CHALK * 1.02, axes=np.stack([side, Y, look]), warp=.002)
            for f in (-1, 1):
                swirl(s, at + side * f * .165 + Y * -.02 + look * .004, side * f, Y, look, .135, 1.6, 2.6, .019, CHALK * 1.05)
            s.tube("stone", at + np.stack([np.cos(a := np.linspace(0, TAU, 21)[:-1]), np.sin(a)], -1) @ np.stack([side, Y]) * .085 + Y * .25 + look * .004, .015, CHALK * 1.05, 5, .04, loop=True)
            for j in range(2):
                q = np.linspace(-wide * .38, wide * .38, 13)
                s.tube("stone", at + q[:, None] * side + (Y * (-.24 - .085 * j) + look * .004) + (.022 * np.sin(q * 17 + j * 2))[:, None] * Y, .014, CHALK * 1.03, 5, .05)
            if wide > .8:
                for f in (-1, 1):
                    bird(s, at + side * f * .36 + Y * .26 + look * .004, side * f, Y, look, .095, CHALK * 1.05)
        # 木柱
        x = -.575
        beam(s, (x, 2.92, z), (x, 5.94, z), .50, .80, WOOD, X)
        s.hewn((x, 5.955, z), (.90, .06, .60), CLAY * .7, chips=2, edge=.02, moss=.3)
        for q, long in ((.055, .16), (.52, .10), (.915, .12)):
            cuff(s, (x, 2.92, z), (x, 5.94, z), .50, .80, q, long, up=X)
        beam(s, (x + .10, 4.22, z - e * .24), (x + .10, 4.98, z - e * .86), .15, .16, DARK, X)
        beam(s, (x - .10, 4.22, z - e * .24), (x - .10, 4.98, z - e * .86), .15, .16, DARK, X)
    # 横梁：两根夹着，正中一副铁鞍
    for x in (-.735, -.425):
        beam(s, (x, 5.30, -2.62), (x, 5.30, 2.62), .275, .56, LIGHT if x < -.6 else WOOD)
    for z in (-2.50, -1.10, 1.10, 2.50):
        s.plank((-.58, 5.30, z), (.625, .60, .11), kind="brass", tint=STEELY, warp=.001)
        for e in (-1, 1):
            for y in (-.18, .18):
                s.stud((-.58 + e * .315, 5.30 + y, z), X * e, .028, GOLD)
    s.plank((-.58, 5.31, 0), (.66, .64, .46), kind="brass", tint=STEELY * 1.1, warp=.002)
    for e in (-1, 1):
        for z in (-.15, .15):
            for y in (-.20, .20):
                s.stud((-.58 + e * .333, 5.31 + y, z), X * e, .032, GOLD)
        star(s, (-.58 + e * .333, 5.31, 0), X * e, Y, .125, GOLD, 8, .014)
    t = np.linspace(-.15, np.pi + .15, 13)
    s.tube("brass", np.stack([-.58 + 0 * t, 5.60 + .26 * np.sin(t), .20 * np.cos(t)], -1), .034, STEELY, 8, .06)
    s.tube("brass", [(-.58, 5.02, 0), (-.58, 4.86, 0)], .055, STEELY, 10, .2)
    old = np.array([.185, .125, .058])
    bell(s, (-.55, 2.52, 0), 2.12, .955, .665, old)
    clapper(s, (-.55, 2.36, 0), 1.2, .115, .62)
    # 台面正中嵌着的圆盘：钟的正下方
    around(s, lambda pile, c, y: masonry.medallion(pile, tuple(s.to((-.55, 0, 0))[[0, 2]]), .80, y + 1.075, (s.id, "disc")))
    # 两面小旗：斜挑在柱外
    for e in (-1, 1):
        a = np.array([-.18, 4.55, e * 2.10])
        b = a + np.array([.62, .20, e * .16])
        s.rod([a, b], .026, DARK, 7)
        s.puff("brass", b, (.036, .036, .036), GOLD, rows=7, cols=10)
        d = unit((b - a) * [1, 0, 1])
        out = np.cross(d, Y)
        with s.flutter(a[1], 1.50, .38):
            flag = banner(s, a + (b - a) * .22 - Y * .04, d, .50, 1.42, np.array([.78, .72, .60]), CORAL * .90, out, .24, .04, 9, 17)
            cloud_mark(s, flag, (.5, .36), .56, .50 / 1.42, CORAL * .90, out, .055)
            for u in (0, 1):
                tassel(s, flag(np.array(u), np.array(1.0)) - Y * .015, .13, CORAL, .022)
    # 台阶边供着的灯和小件
    for z in (-1.02, 1.56):
        s.lathe("stone", (1.02, 0, z), [(-.03, .02), (-.03, .17), (.10, .165), (.14, .12), (.34, .085), (.40, .13), (.44, .15), (.46, .02)], CHALK * .92, 18, fine=2)
        s.lathe("glow", (1.02, .46, z), [(0, .085), (.10, .105), (.20, .090)], (1, 1, 1), 14, fine=2)
        for i in range(6):
            t = i * TAU / 6
            s.tube("stone", [(1.02 + np.cos(t) * .100, .45, z + np.sin(t) * .100), (1.02 + np.cos(t) * .112, .68, z + np.sin(t) * .112)], .013, CHALK, 5, .2, ends=False)
        s.lathe("stone", (1.02, .66, z), [(0, .02), (0, .185), (.030, .190), (.085, .105), (.13, .040), (.17, .048), (.20, .02), (.20, .005)], CLAY * .85, 18, fine=2)
    lines = [([(-1.95, .02, -2.99), (-1.85, .50, -3.00), (-1.45, .95, -2.70), (-1.18, 1.30, -2.36), (-1.12, 1.9, -2.30), (-1.05, 2.4, -2.36)], (-.2, .3, -1)), ([(.40, .02, -3.0), (.45, .55, -2.99), (.30, 1.00, -2.72), (.20, 1.35, -2.34), (.12, 1.95, -2.30)], (.1, .3, -1)),
             ([(1.30, .02, 2.99), (1.10, .55, 3.0), (.70, 1.0, 2.75), (.32, 1.30, 2.36), (.22, 1.9, 2.32), (.10, 2.5, 2.36)], (.2, .3, 1)), ([(-1.30, .02, 3.0), (-1.25, .60, 2.98), (-1.10, 1.02, 2.70), (-1.05, 1.5, 2.32)], (-.1, .3, 1)), ([(.92, .05, 1.60), (.90, .60, 1.72), (.70, 1.05, 1.66), (.30, 1.12, 1.45)], (1, .4, 0))]
    for line, out in lines:
        s.creep(line, out, .23, 11)
    s.tufts([(-2.0, 0, -1.6), (-1.95, 0, -.4), (-2.0, 0, .7), (-1.95, 0, 1.8), (1.25, 0, -1.4), (1.35, 0, 1.75), (2.3, 0, -.5), (2.35, 0, .9), (-1.3, 0, -3.1), (.2, 0, 3.1), (1.3, 0, -3.05), (-2.35, 0, 2.6)], .22, .46)
    s.fern([(1.15, 0, -2.02), (1.18, 0, 2.05), (-2.05, 0, -1.95)])


# ================================================================ 钟拱
def bell_arch(s):
    """钟庭北口的石拱：两座收分的墩子，一圈拱石顶着大拱心，赭红瓦压顶，梁上悬一口金钟。"""
    r = s.rng
    mid = .325
    for e in (-1, 1):
        z = e * 2.50
        for x0, w in ((-.36, 1.36), (1.02, 1.30)):           # 三层座
            s.hewn((x0, .29, z + e * .06), (w - .012, .60, 2.44), LIME * r.uniform(.92, .99), r.normal(0, .006), chips=6, edge=.05, moss=.6, step=.34)
        s.hewn((mid, .95, z + e * .04), (2.04, .76, 2.18), LIME * 1.0, 0, chips=6, edge=.05, step=.34)
        s.hewn((mid, 1.42, z + e * .03), (1.92, .22, 2.04), CLAY * .92, chips=5, edge=.04, step=.34)
        s.hewn((mid, 1.63, z + e * .02), (1.76, .22, 1.70), CHALK * .92, chips=5, edge=.04, step=.34)
        s.hewn((mid, 2.02, z), (1.50, .58, 1.40), LIME * 1.02, chips=5, edge=.045, step=.30)
        s.hewn((mid, 3.32, z), (1.40, 2.04, 1.30), CHALK * .96, chips=6, edge=.05, step=.34)
        s.hewn((mid, 4.41, z), (1.52, .18, 1.42), CLAY * .95, chips=5, edge=.035, step=.34)
        s.hewn((mid, 4.62, z), (1.66, .26, 1.58), CHALK * .94, chips=5, edge=.05, step=.34)
        s.hewn((mid, 4.86, z), (1.82, .24, 1.74), LIME * 1.0, chips=5, edge=.05, step=.34)
        s.hewn((mid, 5.06, z), (1.90, .18, 1.84), CHALK * .92, chips=5, edge=.04, step=.34)
        s.hewn((mid, 5.86, z + e * .20), (1.66, 1.44, 1.32), LIME * .98, chips=6, edge=.05, step=.34)
        for look, wide, out in ((X, .92, .705), (-X, .92, .705), (Z * e, .98, .655), (-Z * e, .98, .655)):   # 墩身嵌的赭红板
            side = np.cross(Y, look)
            at = np.array([mid, 3.32, z]) + look * out
            s.plank(at - look * .008, (wide * .84, 1.46, .040), kind="stone", tint=CLAY * .85, axes=np.stack([side, Y, look]), warp=.003)
            for u, v, w, h in ((0, .77, wide, .075), (0, -.77, wide, .075), (wide / 2 - .03, 0, .075, 1.50), (-wide / 2 + .03, 0, .075, 1.50)):
                s.plank(at + side * u + Y * v, (w, h, .055), kind="stone", tint=CHALK * 1.0, axes=np.stack([side, Y, look]), warp=.002)
            star(s, at + Y * .36 + look * .012, look, Y, .215, CHALK * 1.05, 8, .035, "stone")
            for f in (-1, 1):
                swirl(s, at + side * f * .165 - Y * .16 + look * .012, side * f, Y, look, .135, 1.6, 2.6, .021, CHALK * 1.05)
            for j in range(3):
                q = np.linspace(-wide * .30, wide * .30, 11)
                s.tube("stone", at + q[:, None] * side + (Y * (-.42 - .105 * j) + look * .012) + (.026 * np.sin(q * 15 + j * 2))[:, None] * Y, .016, CHALK * 1.03, 5, .06)
    # 拱券：一块块楔石
    base, inner, outer = 5.10, 1.92, 2.62

    def curved(angle, radius, depth, x):
        def bend(p):
            a, q = angle + p[:, 0] / radius, radius + p[:, 1]
            return np.stack([x + p[:, 2], base + np.sin(a) * q, np.cos(a) * q], -1)
        return bend
    cuts = np.linspace(.10, np.pi / 2 - .235, 6)
    for e in (0, 1):
        for i in range(5):
            a0, a1 = cuts[i], cuts[i + 1]
            a = (a0 + a1) / 2 if e == 0 else np.pi - (a0 + a1) / 2
            q = (inner + outer) / 2
            s.hewn((0, 0, 0), ((a1 - a0) * q - .012, outer - inner, 1.56 + .05 * (i % 2)), (CHALK * .97 if i % 2 else LIME * 1.02), 0, chips=4, edge=.045, step=.28, bend=curved(a, q, 0, mid))
    s.hewn((mid, 7.74, 0), (1.86, 1.54, 1.62), CHALK * .97, chips=6, edge=.06, step=.34, bend=lambda p: p * np.stack([np.ones(len(p)), np.ones(len(p)), 1 + .20 * p[:, 1] / .77], -1))   # 大拱心石
    for look in (X, -X):
        at = np.array([mid, 7.78, 0]) + look * .935
        side = np.cross(Y, look)
        t = np.linspace(0, TAU, 37)[:-1]
        for q, k in ((.52, .030), (.43, .015)):
            s.tube("stone", at + np.cos(t)[:, None] * side * q + np.sin(t)[:, None] * Y * q, k, CHALK * 1.05, 6, .07, loop=True)
        star(s, at, look, Y, .34, GOLD * .85, 8, .050)
    s.hewn((mid, 8.56, 0), (2.02, .12, 2.02), CLAY * .90, chips=4, edge=.035, step=.40)
    s.hewn((mid, 8.67, 0), (1.62, .12, 1.62), CHALK * .95, chips=4, edge=.035, step=.40)
    for i in range(4):
        d = np.array([np.sin(i * TAU / 4), 0, np.cos(i * TAU / 4)])
        for f in (-1, 1):
            w = np.array([d[2], 0, -d[0]]) * f
            swirl(s, np.array([mid, 8.735, 0]) + d * .50 + w * .17, w, d, Y, .145, 1.6, 2.6, .024, CHALK * 1.05)
    s.lathe("brass", (mid, 8.72, 0), [(0, .02), (0, .24), (.04, .25), (.07, .17), (.12, .10), (.17, .12), (.27, .175), (.37, .13), (.43, .05), (.50, .035), (.60, .004)], GOLD * .85, 24, fine=3)
    # 三角肩填石 + 赭红瓦压顶
    tilt = np.arctan2(8.02 - 7.02, 3.62 - .95)
    for e in (-1, 1):
        s.hewn((mid, 6.84, e * 2.78), (1.60, .62, 1.52), LIME * .96, chips=5, edge=.05, step=.34)
        c = np.array([mid, 7.42, e * 2.30])
        with s.sit(c, x=-e * tilt):
            s.hewn((0, -.06, 0), (1.92, .26, 2.96), CHALK * .90, chips=6, edge=.05, step=.36)
            s.hewn((0, .12, 0), (1.78, .16, 2.86), CLAY * .80, chips=4, edge=.03, step=.40)
            for i, x in enumerate(np.linspace(-.80, .80, 8)):    # 一垄垄筒瓦：每片压着下一片
                for j in range(7):
                    z0 = e * (-1.36 + j * .405)
                    a = np.linspace(-.08, np.pi + .08, 9)
                    near, away = .098, .088
                    ring = lambda q, z_, lift: np.stack([x + np.cos(a) * q, .20 + lift + np.sin(a) * q * .95, 0 * a + z_], -1)
                    p = np.stack([ring(away, z0, 0), ring(near, z0 + e * .43, .016), ring(near * .84, z0 + e * .432, .012)])
                    tint = np.array([.50, .175, .085]) * np.exp(r.normal(0, .13))
                    s.face("fruit", p, tint, None, np.array([.80, 1.0, .45])[:, None] * np.ones((3, 9)), out=np.stack([np.stack([np.cos(a), np.sin(a), 0 * a], -1)] * 3))
                s.disc("fruit", (x, .235, e * 1.497), .098, (.46, .165, .080), Z * e, 14, .012, 2)
                star(s, (x, .235, e * 1.503), Z * e, Y, .055, np.array([.62, .27, .14]), 4, .012, "fruit")
            for x in (-.94, .94):                            # 两侧的垂脊
                s.tube("stone", [(x, .22, -1.44), (x, .22, 0), (x, .22, 1.44)], .085, CHALK * .95, 8, .24)
        s.hewn((mid, 7.02, e * 3.60), (2.00, .13, .30), CHALK * .92, chips=4, edge=.03)
    # 横梁与钟
    beam(s, (mid, 5.78, -2.06), (mid, 5.78, 2.06), .44, .46, DARK)
    for z in (-1.62, -.60, .60, 1.62):
        cuff(s, (mid, 5.78, -2.06), (mid, 5.78, 2.06), .44, .46, (z + 2.06) / 4.12, .16)
    for z in (-.20, .20):
        s.tube("brass", [(mid - .26, 5.80, z), (mid - .25, 5.56, z), (mid, 5.36, z * .4), (mid + .25, 5.56, z), (mid + .26, 5.80, z)], .038, STEELY, 8, .08)
    bell(s, (mid, 2.98, 0), 2.10, 1.09, .755, GOLD * .52)
    clapper(s, (mid, 2.74, 0), 1.2, .135, .10)
    # 墩脚的散石、藤
    for x, y, z, w, h, d, t in ((-1.36, .30, -2.62, .62, .62, .74, .2), (-1.42, .22, -1.86, .44, .46, .48, .5), (-1.30, .30, 2.10, .64, .60, .66, -.3), (-1.26, .20, 2.86, .46, .42, .52, .1), (-1.24, .24, -3.32, .40, .48, .42, .3)):
        s.hewn((x, y, z), (w, h, d), LIME * r.uniform(.85, 1.0), t, (r.normal(0, .06), r.normal(0, .06)), chips=7, edge=.045, moss=.65)
    for line, out in (([(-1.05, .05, -2.0), (-.80, .70, -1.95), (-.66, 1.45, -2.05), (-.50, 2.4, -2.0), (-.46, 3.6, -2.10), (-.55, 4.7, -1.95), (-.60, 5.6, -2.1), (-.62, 6.6, -2.2), (-.70, 7.35, -2.0)], (-1, .1, 0)),
                      ([(-1.02, .05, 2.8), (-.78, .75, 2.75), (-.62, 1.5, 2.6), (-.48, 2.6, 2.7), (-.45, 3.9, 2.55)], (-1, .1, 0)),
                      ([(1.60, .05, 1.7), (1.42, .8, 1.75), (1.28, 1.6, 1.85), (1.10, 2.6, 1.95), (1.06, 3.4, 1.9)], (1, .1, 0)),
                      ([(1.30, 7.6, 1.6), (1.32, 7.1, 1.75), (1.28, 6.3, 1.9), (1.22, 5.5, 1.85)], (1, .1, 0)),
                      ([(1.25, 7.9, -1.0), (1.32, 7.3, -1.2), (1.22, 6.5, -1.55)], (1, .1, 0))):
        s.creep(line, out, .25, 10)
    for x, z in ((1.24, 1.2), (1.24, 1.6), (1.24, -1.35), (1.26, -1.8), (-.58, 1.2), (-.6, -1.5)):
        s.trail((x, 7.15 - .2 * abs(z), z), (np.sign(x - mid), 0, 0), .42, r.uniform(.7, 1.25), "ivy")
    s.tufts([(-1.2, 0, -1.25), (-1.0, 0, 1.25), (1.85, 0, -1.6), (1.85, 0, -2.7), (1.85, 0, 1.9), (1.85, 0, 3.1), (.3, 0, 3.95), (.4, 0, -3.95), (.3, 0, 1.15), (.5, 0, -1.12), (-1.6, 0, 2.5), (-1.75, 0, -2.2)], .22, .48)
    s.fern([(-1.05, 0, -3.65), (1.75, 0, -.95), (-1.62, 0, 1.70), (1.72, 0, 3.72)])


MODELS = dict(Astrolabe=astrolabe, WindBeacon=wind_beacon, Pergola=pergola, ChimeRack=chime_rack, WindPillar=wind_pillar, CaveRock=cave_rock, HomecomingBell=homecoming_bell, BellArch=bell_arch)
