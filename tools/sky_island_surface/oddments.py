"""零散的旧方盒子重做：镜水寺池边的石灯笼、路边的石凳、邮亭旁的收信亭和信绳、市集的彩旗与店招、故事墙的石座和框、大殿廊下的陶瓮、
栈桥护栏上的灯、护栏柱头的铜帽、飘在半空的祈愿灯、崖外小花园上的星环。

这些旧件是生成器直接拼的方盒、圆环和单片三角，不在扫描模型那二十六种里，落点从旧网格量好写在 PLACES；后面四种数量多，照旧网格现量。
碰撞仍是旧件的表面，所以硬的部分贴着旧轮廓走；坐标约定同 warekit.Ware（正面朝 -z、地面 y = 0）。由 restock.py 一并写盘。
"""
import functools
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
from geo import unit  # noqa: E402
from lifekit import CANVAS, CORAL, DEEP, GOLD, INK, IRON, IVORY, LINEN, PALE, TAU, TEAL, X, Y, Z  # noqa: E402
from relics import CLAY, RUST, lozenge, swirl  # noqa: E402
from themes import capped  # noqa: E402
from warekit import CELL, CHALK, DARK, EYE, LIGHT, LIME, SAND, SLATE, WOOD  # noqa: E402
from wares import TONE, facets, polygon, scroll, tassel  # noqa: E402

OCHRE = np.array([.60, .37, .075])
cloth = lambda c, k=1.0: np.asarray(c, float) / CANVAS * k

# 种类: [(岛, 落点, 转多少度), …]
PLACES = {
    "StoneLantern": [("F", (149.41, 15, -49.83), -34), ("F", (156.03, 15, -85.89), -24), ("F", (190.24, 15, -85.89), -38), ("F", (200.605, 15, -50.33), -28)],
    "StoneBench": [("B", (.578, 5, -111.455), 65.2), ("B", (8.318, 5, -68.041), 72.4), ("F", (134.674, 15, -23.969), -72.7), ("F", (192.842, 15, -113.297), -13.7)],
    "MailKiosk": [("S2", (-271.74, 13, 104.94), 0)],
    "MailLine": [("S2", (-271.74, 13, 104.94), 0)],
    "Bunting": [("B", (-1.13, 5, -115.11), 0), ("B", (-.35, 5, -78.55), 0)],
    # 正面朝街：旧圆环的法线
    "ShopSign": [("B", (-33.579, 5, -78.135), -63.3), ("B", (-30.413, 5, -116.780), -125.6), ("B", (-12.005, 5, -75.243), -31.2),
                 ("B", (-11.649, 5, -116.669), -151.7), ("B", (19.394, 5, -114.842), 135.6), ("B", (22.008, 5, -79.802), 55.4)],
    "MuralWall": [("B", (-19.41, 5, -77.176), 0)],
    "TempleUrn": [("F", (190.12, 17, -33.12), 10), ("F", (189.08, 17, -33.73), 70), ("F", (171.40, 17, -29.46), 130), ("F", (169.85, 17, -29.04), 20), ("F", (197.52, 17, -35.53), 80), ("F", (200.30, 17, -34.30), 150)],
}
URNS = ((.70, 1.03), (.63, 1.05), (.68, 1.02), (.98, 1.50), (.97, 1.52), (1.14, 1.50))      # 每只陶瓮多宽多高（和旧的一样大）


MEASURED = ("RailLantern", "RailGlobe", "WishLantern", "StarRing", "PostCap")


@functools.lru_cache(None)
def measured():
    """照旧网格现量的几种：栈桥的灯、半空的祈愿灯、星环，还有护栏柱头的铜帽（一格并成一行）。桥上的归给最近的那座岛写盘。"""
    out, seen, caps = [], {}, {}

    def note(kind, sid, at, yaw=0.0, scale=1.0, **more):
        seen[kind, sid] = seen.get((kind, sid), 0) + 1
        out.append(dict(id="%s_%s%d" % (kind, sid, seen[kind, sid]), kind=kind, island=sid, at=at, yaw=yaw, scale=scale, turn=seen[kind, sid] - 1, **more))
    for name in geo.names("VIS_"):
        head, stuff = name[4:].rsplit("_", 1)
        if stuff not in ("Glow", "Brass", "BrassLight") or "Life" in head:
            continue
        m = geo.load(name)
        label, count = geo.parts(m)
        low, high, tris = geo.boxes(m, label, count)
        size, mid = high - low, (low + high) / 2
        cap = capped(tris, size)
        for k in range(count):
            at = mid[k]
            sid = head if head in geo.ISLANDS else min(geo.ISLANDS, key=lambda s: np.hypot(at[0] - geo.ISLANDS[s][0], at[2] - geo.ISLANDS[s][2]))
            if stuff == "Brass" and cap[k]:
                caps.setdefault((sid,) + tuple(np.floor(at[[0, 2]] / CELL).astype(int)), []).append(at)
            elif stuff == "Glow" and head.startswith("Bridge"):
                note(MEASURED[int(tris[k] != 60)], sid, at, .7 * k)
            elif stuff == "Glow" and tris[k] == 60 and low[k, 1] > geo.ISLANDS[sid][1] + 3:
                note("WishLantern", sid, at, 0.0, float(size[k, 1] / 1.28))
            elif stuff == "BrassLight" and tris[k] == 192 and size[k, 0] > 5.5:
                note("StarRing", sid, at, np.radians(-30))
    for (sid, _, _), spots in sorted(caps.items()):
        note("PostCap", sid, np.mean(spots, 0), spots=spots)
    return out


def rows():
    out = [dict(r) for r in measured()]
    for kind, spots in PLACES.items():
        seen = {}
        for k, (sid, at, yaw) in enumerate(spots):
            seen[sid] = seen.get(sid, 0) + 1
            out.append(dict(id="%s_%s%d" % (kind, sid, seen[sid]), kind=kind, island=sid, at=np.array(at, float), yaw=float(np.radians(yaw)), scale=1.0, turn=k))
    return out


# ================================================================ 石灯笼
def ring_dir(a):
    return np.array([np.sin(a), 0, -np.cos(a)])


def hexes(t, spin=0.0):
    """六边形：角度 t 处的半径倍数、离角有多近（1 在角上，0 在边中间）。角正对 spin。"""
    step = TAU / 6
    off = np.abs(np.mod(t - spin + step / 2, step) - step / 2)      # 离最近的角差多少
    return np.cos(step / 2) / np.cos(step / 2 - off), 1 - off / (step / 2)


MOSS = np.array([.46, .62, .24])


def eave(s, neck, edge, r0, r1, foot, tint, lift=.15):
    """六角石檐：面微微往里凹，六个角厚厚地翘起来；檐口有厚度，底下收回到灯窗上。neck、edge、foot 是脖子、檐口、檐底的高度。"""
    t = np.concatenate([np.linspace(k * TAU / 6, (k + 1) * TAU / 6, 14, endpoint=False) for k in range(6)] + [[TAU]])
    poly, near = hexes(t)
    d = np.stack([np.sin(t), 0 * t, -np.cos(t)], -1)
    tint = np.asarray(tint, float)

    def ring(q, y, up):
        r = (r0 + (r1 - r0) * q) * poly * (1 + .06 * near ** 4 * up)
        spine = .055 * np.clip((near - .74) / .26, 0, 1) ** 1.6 * (1 - .35 * up)      # 戗脊是从石面上隆起来的，不是贴上去的一根条
        return d * r[:, None] + Y * (y + lift * near ** 4 * up + spine)[:, None]
    q = np.r_[np.linspace(0, .9, 12), .955, 1.0]
    top = np.stack([ring(k, neck - (neck - edge) * k ** .74, k ** 3) for k in q])
    way = s.to(top)
    damp = np.clip(s.damp.at(way[..., 0] * 1.9, way[..., 2] * 1.9) * 1.5 + s.damp.at(way[..., 0] * 6 + 9, way[..., 2] * 6) * .7 - .28, 0, 1) * np.clip(1.15 - near, .15, 1) * np.clip(q[:, None] * 2.2, 0, 1)
    s.face("stone", top, (tint * (.90 + .14 * near ** 2)[None, :, None]) * (1 - damp[..., None]) + MOSS * damp[..., None], None, (.72 + .28 * q[:, None]) * (.86 + .14 * near ** 2)[None], out=Y + d[None] * .3, wrap=True)
    lip = np.stack([ring(1, edge, 1), ring(1.012, edge - .030, 1), ring(1.0, edge - .095, 1)])
    s.face("stone", lip, tint * .98, None, .94, out=d[None], wrap=True)
    under = np.stack([ring(1, edge - .095, 1), d * (r0 + (r1 - r0) * .42) * poly[:, None] + Y * foot])
    s.face("stone", under, tint * .66, None, .50, out=-Y, wrap=True)
    for k in range(6):                                      # 檐角：一朵卷起来的石蕨
        e = ring_dir(k * TAU / 6)
        c = e * r1 * 1.045 + Y * (edge + lift + .030)
        s.tube("stone", [c - e * .20 - Y * .045, c - e * .06 - Y * .005, c + e * .030 + Y * .055, c + e * .020 + Y * .130, c - e * .050 + Y * .150, c - e * .085 + Y * .105, c - e * .055 + Y * .070], [.050, .062, .058, .048, .040, .032, .022], tint * 1.04, 8, .030, ao=.96)


def stone_lantern(s):
    """池边的石灯笼：须弥座、六扇灯窗、翘角石檐、宝珠顶，檐上积着苔。"""
    six = dict(turns=facets(6, .045), wave=polygon(6))
    lotus = lambda n, deep, y0, y1: (lambda h, a: 1 + deep * np.abs(np.cos(a * n / 2)) ** .7 * np.clip(np.sin(np.pi * np.clip((h - y0) / (y1 - y0), 0, 1)) * 1.4, 0, 1))
    pale, old = LIME * 1.03, SAND * .94
    s.lathe("stone", (0, 0, 0), [(-.05, .02), (-.05, .86), (.085, .855), (.12, .82), (.12, .74)], old * .94, fine=2, **six)
    s.lathe("stone", (0, 0, 0), [(.12, .70), (.17, .735), (.25, .70), (.32, .59), (.345, .53)], pale, 60, wave=lotus(12, .075, .12, .345), fine=3)      # 覆莲
    s.lathe("stone", (0, 0, 0), [(.33, .56), (.38, .565), (.40, .52), (.44, .515), (.74, .515), (.78, .525), (.80, .57), (.85, .565)], pale * .97, fine=2, **six)
    for k in range(6):                                      # 束腰：每面一块菱花
        a = (k + .5) * TAU / 6 + TAU / 4                    # facets 的零度在 +x
        look = np.array([np.cos(a), 0, np.sin(a)])
        lozenge(s, look * (.515 * np.cos(TAU / 12) + .004) + Y * .59, np.cross(Y, look), Y, look, .125, .105, (TEAL * .85, RUST * 1.2)[k % 2], GOLD * .62)
    s.lathe("stone", (0, 0, 0), [(.84, .53), (.88, .60), (.96, .72), (1.02, .765), (1.045, .74)], pale, 60, wave=lotus(12, .075, .84, 1.05), fine=3)   # 仰莲
    s.lathe("stone", (0, 0, 0), [(1.03, .70), (1.045, .85), (1.075, .87), (1.165, .87), (1.20, .84), (1.20, .02)], pale * 1.02, fine=2, **six)
    # 灯室：六根棱柱夹着六扇灯窗，窗上石棂
    s.lathe("stone", (0, 0, 0), [(1.19, .775), (1.235, .77), (1.26, .74), (1.26, .02)], pale * .98, fine=2, **six)
    s.lathe("glow", (0, 0, 0), [(1.25, .600), (1.66, .620), (2.06, .600)], (1, 1, 1), fine=3, **six)
    for k in range(6):
        a = k * TAU / 6
        d, e = np.array([np.cos(a), 0, np.sin(a)]), np.array([np.cos(a + TAU / 6), 0, np.sin(a + TAU / 6)])
        s.tube("stone", [d * .690 + Y * 1.24, d * .695 + Y * 1.66, d * .690 + Y * 2.08], [.074, .064, .074], pale, 7, .2, ends=False)
        for q in (1 / 3, 2 / 3):
            c = (d + (e - d) * q) * .655
            s.tube("stone", [c + Y * 1.27, c + Y * 2.05], .021, pale * .96, 5, .4, ends=False)
        for y in (1.47, 1.86):
            s.tube("stone", [d * .655 + Y * y, e * .655 + Y * y], .021, pale * .96, 5, .4, ends=False)
    s.lathe("stone", (0, 0, 0), [(2.05, .42), (2.05, .755), (2.09, .785), (2.16, .775), (2.17, .30)], pale * .97, fine=2, **six)
    with s.sit(yaw=TAU / 12):
        eave(s, 2.74, 2.245, .165, 1.00, 2.150, old * .98)
    # 宝珠：露盘、仰莲、一颗桃形的珠
    s.lathe("stone", (0, 0, 0), [(2.70, .02), (2.70, .215), (2.745, .225), (2.77, .155), (2.80, .130), (2.85, .195), (2.88, .185), (2.885, .10)], pale, 24, fine=2)
    s.lathe("stone", (0, 0, 0), [(2.87, .08), (2.92, .150), (2.99, .172), (3.06, .140), (3.13, .070), (3.21, .014)], CHALK * .92, 22, fine=3)
    # 苔、藤、脚边的蕨
    r = s.leafy
    a, q = r.uniform(0, TAU, 7), r.uniform(.42, .74, 7)
    s.leaves(np.stack([np.cos(a) * q, 2.775 - .495 * np.clip((q / .93 - .165) / .835, 0, 1) ** .74, np.sin(a) * q], -1), Y, .24, "moss", "moss", 0, 1, .1)
    a = r.uniform(0, TAU, 6)
    s.leaves(np.stack([np.cos(a) * .78, 0 * a + 1.225, np.sin(a) * .78], -1), Y, .20, "moss", "moss", 0, 1, .1)
    a = r.uniform(-.7, .7) + np.linspace(0, 1.4, 7)
    y = np.linspace(.05, 1.16, 7)
    d = np.stack([np.sin(a), 0 * a, -np.cos(a)], -1)
    s.creep(d * np.interp(y, [0, .12, .36, .60, .90, 1.05], [.88, .84, .62, .56, .66, .87])[:, None] + Y * y[:, None], d, .15, 9, spread=.32)
    a = np.linspace(0, TAU, 10)[:-1] + r.normal(0, .2, 9)
    s.tufts(np.stack([np.cos(a) * .92, 0 * a, np.sin(a) * .92], -1), .18, .36)
    s.fern([(np.cos(q) * .98, 0, np.sin(q) * .98) for q in r.uniform(0, TAU, 2)])


# ================================================================ 石凳
def stone_bench(s):
    """路边的石凳：一整条厚石面，两只卷云石座，边上磨得发亮，背阴处长苔。"""
    r = s.rng
    s.hewn((0, .985, 0), (3.80, .205, 1.06), LIME * 1.05, edge=.050, rough=.010, chips=5, step=.30)
    s.hewn((0, .835, 0), (3.46, .115, .84), CHALK * .84, edge=.030, rough=.008, chips=2, step=.35)
    for k in (-1, 1):
        s.hewn((k * 1.18, .085, 0), (.80, .19, .96), LIME * .92, r.normal(0, .01), edge=.040, chips=4)
        s.hewn((k * 1.18, .475, 0), (.50, .62, .72), CHALK * .90, edge=.030, rough=.010, chips=2)
        for z in (-1, 1):                                   # 两头翻出来的卷云
            s.lathe("stone", (k * 1.18 - .27, .655, z * .375), [(0, .02), (0, .125), (.03, .140), (.51, .140), (.54, .125), (.54, .02)], CHALK * .96, 22, axis=X, fine=1)
            s.lathe("stone", (k * 1.18 - .27, .245, z * .395), [(0, .02), (0, .085), (.03, .100), (.51, .100), (.54, .085), (.54, .02)], CHALK * .92, 18, axis=X, fine=1)
            for e in (-1, 1):
                swirl(s, (k * 1.18 + e * .272, .655, z * .375), Z * z, Y, X * e, .100, 1.3, 2.4, .017, SLATE * .85)
            swirl(s, (k * 1.18, .47, z * .366), X, Y, Z * z, .115, 1.4, .6 + k, .019, SLATE * .80, flip=k)
    s.hewn((0, .300, 0), (1.92, .17, .20), LIME * .90, edge=.026, chips=2, step=.4)
    for k in (-1, 1):                                       # 石面正反两边一道浅浅的回线
        s.tube("stone", [(-1.74, 1.000, k * .533), (1.74, 1.000, k * .533)], .013, SLATE * .85, 5, .9, ends=False)
    a = s.leafy
    s.leaves(np.stack([a.uniform(-1.8, 1.8, 7), np.full(7, 1.092), np.where(a.random(7) < .5, -1, 1) * a.uniform(.32, .50, 7)], -1), Y, .19, "moss", "moss", 0, 1, .1)
    s.tufts([(x, 0, z) for x in (-1.62, -.74, .72, 1.64) for z in (-.46, .46)] + [(0, 0, .30)], .16, .34)
    side = -1 if s.way(-Z) @ EYE > 0 else 1
    s.creep([(-1.44, .04, side * .52), (-1.42, .36, side * .46), (-1.36, .72, side * .46), (-1.22, .96, side * .56)], (0, .2, side), .15, 9)
    if s.id.endswith("B1"):                                 # 歇脚的人落下的：一只坐垫、一本扣着的书
        s.puff("cloth", (.92, 1.150, .02), (.40, .075, .38), cloth(TEAL * 1.25), (.42, .42), yaw=.14, rows=11, cols=32, bump=.03)
        s.stud((.92, 1.222, .02), Y, .030, GOLD)
        for k in (-1, 1):
            s.plank((.02 + k * .105, 1.135, -.08), (.215, .018, .30), kind="paint", tint=CORAL * .60, axes=np.array([[np.cos(.42), -k * np.sin(.42), 0], [k * np.sin(.42), np.cos(.42), 0], [0, 0, 1]]), warp=.001)
    elif s.id.endswith("B2"):                               # 搭着的一条毯子
        u, v = np.meshgrid(np.linspace(0, 1, 25), np.linspace(-1, 1, 15), indexing="ij")
        line = np.array([(.66, -.565), (1.085, -.555), (1.105, -.50), (1.105, .50), (1.085, .555), (.66, .565)])
        reach = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
        q = u * reach[-1]
        p = np.stack([-.72 + v * .40 + .012 * np.sin(u * 9), np.interp(q, reach, line[:, 0]) + .012 + .006 * np.cos(v * 11), np.interp(q, reach, line[:, 1]) + np.sign(np.interp(q, reach, line[:, 1])) * (.012 + .010 * np.sin(v * 9))], -1)
        band = (np.abs(v) > .84) | (np.abs(np.mod(u * 9, 1) - .5) < .12)
        s.sheet(p, np.where(band[..., None], cloth(IVORY), cloth(CORAL, .92)), .022, up=Y)


# ================================================================ 收信亭
def envelope(s, at, side, up, look, w, h, paper=IVORY, seal=CORAL, thick=.014):
    """一封信：纸面、封口的两道折线、火漆。"""
    at, side, up, look = (np.asarray(q, float) for q in (at, side, up, look))
    c = np.array([(-w, -h), (w, -h), (w, h), (-w, h)]) / 2
    s.plate("fruit", c, -thick / 2, thick / 2, np.asarray(paper) * .96, .004, axes=np.stack([side, up, look]), at=at)
    for e in (-1, 1):
        q = at + look * e * (thick / 2 + .002)
        s.tube("fruit", [q - side * w * .48 + up * h * .46, q - up * h * .06, q + side * w * .48 + up * h * .46], max(.004, h * .018), np.asarray(paper) * .52, 4, .5, straight=True, ends=False)
        s.lathe("fruit", q - up * h * .08, [(0, h * .13), (.006, h * .115), (.008, .002)], np.asarray(seal) * .75, 10, axis=look * e, fine=1)


def mail_kiosk(s):
    """邮亭旁的收信亭：石脚、角柱、青漆板壁，黄铜信口，四坡铜顶，顶上一只衔信的铜雁。"""
    r = s.rng
    s.hewn((0, .16, 0), (1.72, .34, 1.52), LIME * .96, edge=.045, chips=6)
    s.hewn((0, .385, 0), (1.52, .13, 1.32), CHALK * .88, edge=.030, chips=3)
    for x in (-.625, .625):
        for z in (-.525, .525):
            s.plank((x, 1.78, z), (.165, 2.70, .165), DARK, warp=.006)
            s.plank((x, .54, z), (.215, .20, .215), kind="brass", tint=IRON * 1.5, warp=.001)
    for y, h in ((.53, .13), (1.55, .12), (2.52, .11), (3.06, .15)):      # 横枋
        for z in (-.525, .525):
            s.plank((0, y, z), (1.12, h, .125), WOOD)
        for x in (-.625, .625):
            s.plank((x, y, 0), (.125, h, .92), WOOD)
    # 板壁：四面竖拼的青漆板
    for y0, y1 in ((.58, 1.50), (1.60, 2.47)):
        for k in range(7):
            tint = TEAL * r.uniform(.86, 1.04)
            for z in (-.500, .500):
                s.plank(((k - 3) * .160, (y0 + y1) / 2, z), (.152, y1 - y0, .055), kind="paint", tint=tint, worn=IVORY * .5)
        for k in range(6):
            tint = TEAL * r.uniform(.86, 1.04)
            for x in (-.600, .600):
                s.plank((x, (y0 + y1) / 2, (k - 2.5) * .158), (.055, y1 - y0, .150), kind="paint", tint=tint, worn=IVORY * .5)
    # 正面上格：黄铜信口。上头那块深色木板是雨搭（carpentry.py 照旧件做的），信口在它底下
    s.plank((0, 1.905, -.548), (.98, .46, .045), kind="brass", tint=GOLD * .72, warp=.002)
    s.tube("brass", [(-.47, 1.695, -.575), (.47, 1.695, -.575), (.47, 2.115, -.575), (-.47, 2.115, -.575)], .018, GOLD * 1.05, 6, .5, loop=True, straight=True)
    s.plank((0, 1.965, -.572), (.70, .085, .012), kind="fruit", tint=INK * .9, warp=.0)
    s.plank((0, 2.020, -.612), (.76, .115, .020), kind="brass", tint=GOLD * .95, axes=np.array([[1, 0, 0], [0, np.cos(.75), np.sin(.75)], [0, -np.sin(.75), np.cos(.75)]]), warp=.001)
    with s.sit((-.10, 1.945, -.60), yaw=.03, x=.55):        # 塞了一半的信
        envelope(s, (0, 0, -.045), X, Z, Y, .36, .20, IVORY, CORAL)
    for x in (-.40, .40):
        s.stud((x, 1.755, -.572), -Z, .020, GOLD * 1.2)
    envelope(s, (0, 1.800, -.578), X, Y, -Z, .20, .115, GOLD * 1.05, CORAL, .010)
    # 上槛里的小匾：一对翅膀托着信封
    s.plank((0, 2.785, -.535), (1.04, .40, .060), kind="paint", tint=IVORY * .86, worn=CORAL * .6)
    s.tube("fruit", [(-.49, 2.615, -.569), (.49, 2.615, -.569), (.49, 2.955, -.569), (-.49, 2.955, -.569)], .013, CORAL * .85, 5, .5, loop=True, straight=True)
    envelope(s, (0, 2.785, -.572), X, Y, -Z, .30, .185, PALE * .9, CORAL, .012)
    for k in (-1, 1):
        for j, (long, rise) in enumerate(((.26, .085), (.21, .025), (.15, -.030))):
            s.tube("fruit", [(k * .165, 2.790 + rise * .3, -.572), (k * (.165 + long * .55), 2.800 + rise * 1.1, -.572), (k * (.165 + long), 2.785 + rise * .75, -.572)], [.020, .020, .006], TEAL * 1.1, 5, .05, flat=.6, up=-Z)
    for z, y0 in ((.535, 2.785),):
        s.plank((0, y0, z), (1.04, .40, .055), kind="paint", tint=TEAL * .80, worn=IVORY * .5)
    # 两侧上格：一扇小窗，里头点着灯
    for k in (-1, 1):
        s.plank((k * .612, 2.785, 0), (.050, .40, .90), DARK)
        s.plank((k * .640, 2.785, 0), (.012, .27, .66), kind="glow", tint=(1, 1, 1), warp=.0)
        for z in (-.33, -.11, .11, .33):
            s.plank((k * .652, 2.785, z), (.026, .30, .030), WOOD, warp=.002)
        for y in (2.655, 2.915):
            s.plank((k * .652, y, 0), (.026, .030, .70), WOOD, warp=.002)
    # 顶：一圈封檐板，四坡铜皮，立缝一道道，檐角微翘
    k = np.sqrt(2)
    sq = dict(turns=facets(4, .012, TAU / 8), wave=polygon(4, TAU / 8))
    old, green = np.array([.46, .25, .16]), np.array([.17, .36, .30])

    def rust(h, a):                                         # 绿锈顺着坡往下淌，越靠檐口越多
        n = s.damp.at(a * 5.5, h * 1.1 + 3) * .8 + s.damp.at(a * 17, h * 3.0) * .5
        k = np.clip((4.02 - h) * 1.05 + n - .42, 0, 1)[..., None]
        return old * (1 - k) + green * k
    s.lathe("wood", (0, 0, 0), [(3.12, .30), (3.12, .86 * k), (3.24, .92 * k), (3.24, .30)], TONE[DARK], fine=1, sharp=10, **sq)
    s.lathe("brass", (0, 0, 0), [(3.215, .60), (3.205, .985 * k), (3.245, 1.005 * k), (3.40, .72 * k), (3.62, .40 * k), (3.86, .17 * k), (4.00, .075 * k), (4.01, .02)], rust, fine=4, sharp=20, turns=np.concatenate([np.linspace(TAU / 8 + i * TAU / 4, TAU / 8 + (i + 1) * TAU / 4, 13)[:-1] for i in range(4)] + [[TAU / 8 + TAU]]), wave=polygon(4, TAU / 8))
    line = lambda q: np.interp(q, [.075, .17, .40, .72, 1.005], [4.00, 3.86, 3.62, 3.40, 3.245])
    for i in range(4):
        a = i * TAU / 4
        look, side = np.array([np.cos(a), 0, np.sin(a)]), np.array([-np.sin(a), 0, np.cos(a)])
        for e in np.linspace(-.80, .80, 7):                 # 立缝
            q = np.linspace(max(abs(e), .10), 1.0, 7)
            s.tube("brass", look * q[:, None] + side * e + Y * (line(q) + .012)[:, None], .013, old * .55 + green * .75, 4, .5, straight=True, ends=False)
        c = look + side                                     # 戗脊，檐角卷一下
        q = np.array([.09, .20, .42, .72, .98])
        s.tube("brass", np.concatenate([c * q[:, None] + Y * (line(q) + .020)[:, None], [c * 1.055 + Y * 3.285, c * 1.075 + Y * 3.365]]), [.024, .026, .030, .030, .030, .026, .016], old * 1.3, 7, .09)
        s.puff("brass", c * 1.072 + Y * 3.385, (.030, .034, .030), GOLD * .9, rows=6, cols=9)
    # 顶上：铜座、立杆、衔信的雁
    s.lathe("brass", (0, 0, 0), [(3.97, .02), (3.97, .135), (4.02, .145), (4.06, .080), (4.14, .060), (4.20, .095), (4.25, .080), (4.30, .030)], GOLD * .80, 18, fine=2)
    s.tube("brass", [(0, 4.28, 0), (0, 4.62, 0)], .020, IRON * 1.6, 7, .3)
    with s.sit((0, 4.72, 0), yaw=.55):
        bronze = np.array([.50, .33, .12])
        s.puff("brass", (0, 0, .02), (.085, .085, .235), bronze, tilt=(-.10, 0), rows=10, cols=16)
        s.tube("brass", [(0, .030, -.16), (0, .085, -.27), (0, .150, -.36), (0, .165, -.44)], [.055, .040, .034, .040], bronze, 9, .04)
        s.lathe("brass", (0, .165, -.45), [(0, .034), (.05, .022), (.12, .006)], GOLD, 9, axis=(0, -.12, -1), fine=1)
        s.tube("brass", [(0, .02, .20), (0, .055, .34), (0, .050, .42)], [.055, .050, .012], bronze * .9, 8, .06, flat=.45, up=Y)
        for e in (-1, 1):
            u, v = np.meshgrid(np.linspace(0, 1, 9), np.linspace(-1, 1, 7), indexing="ij")
            deep = np.interp(u, [0, .25, .7, 1], [.115, .130, .085, .015])
            s.sheet(np.stack([e * (.05 + u * .46), .055 + .23 * np.sin(u * 2.2) * .9 - .012 * np.cos(v * 9), -.02 + v * deep + .10 * u ** 2], -1), bronze * (1.0 + .12 * np.cos(v * 9))[..., None], .014, kind="brass", up=Y)
        envelope(s, (0, .115, -.575), X, unit(np.array([0, .5, -1.0])), unit(np.array([0, 1.0, .5])), .19, .12, IVORY, CORAL, .008)
    # 侧面挂着的邮袋、脚边两只包裹
    s.stud((.655, 1.42, .22), X, .030, IRON * 1.8)
    s.cord([(.685, 1.42, .22), (.71, 1.30, .14), (.72, 1.18, .08)], .012)
    s.cord([(.685, 1.42, .22), (.71, 1.30, .30), (.72, 1.18, .36)], .012)
    s.puff("cloth", (.745, .955, .22), (.115, .265, .225), cloth(np.array([.36, .25, .12])), (.55, .62), rows=14, cols=26, bump=.05)
    s.puff("cloth", (.800, 1.090, .22), (.075, .125, .235), cloth(np.array([.30, .20, .095])), (.45, .5), rows=9, cols=22, bump=.03)
    s.plank((.866, 1.02, .22), (.020, .085, .070), kind="brass", tint=GOLD, warp=.001)
    for x, z, w, h, d, c, a in ((-.60, -.92, .50, .30, .38, np.array([.52, .36, .18]), .20), (-.56, -.90, .34, .22, .28, CORAL * .62, -.25)):
        y = 0 if h > .25 else .30
        with s.sit((x, y, z), yaw=a):
            s.plank((0, h / 2, 0), (w, h, d), kind="fruit", tint=c, warp=.004)
            for q, size in (((0, h / 2, 0), (.030, h + .012, d + .012)), ((0, h / 2, 0), (w + .012, h + .012, .030))):
                s.plank(q, size, kind="fruit", tint=IVORY * .72, warp=.001)
            s.plank((w * .24, h + .004, -d * .20), (w * .30, .006, d * .26), kind="fruit", tint=IVORY, warp=.0)
    s.tufts([(-.95, 0, .50), (-.98, 0, -.35), (.95, 0, .72), (.98, 0, -.55), (0, 0, .92), (.35, 0, -.95)], .18, .36)
    s.creep([(-.86, .04, .62), (-.80, .42, .62), (-.70, .95, .60), (-.72, 1.60, .58), (-.70, 2.30, .56)], (-1, .1, .35), .17, 9)
    s.creep([(-.80, .30, .30), (-.66, .80, .20), (-.66, 1.35, .02)], (-1, .1, 0), .16, 9)
    s.petals([(-.90, .20, -.42), (-1.0, .16, -.20), (.98, .16, .40), (.92, .18, .58)], Y, .12, "daisy", "daisy")


def mail_line(s):
    """收信亭顶上拉到两根长杆的信绳：晾着一封封信、几面小旗、几盏纸灯；长杆箍了铁，杆梢挑着风旗。"""
    r = s.rng
    colours = (TEAL * 1.1, CORAL * .95, OCHRE, IVORY)
    count = 0
    for e in (-1, 1):
        a, b, sag = np.array([0, 4.30, 0]), np.array([e * 6.86, 9.82, 3.93]), 1.05
        q = np.linspace(0, 1, 33)
        line = a + (b - a) * q[:, None] - Y * (sag * 4 * q * (1 - q))[:, None]
        s.cord(line[::2], .017)
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
        along = unit((b - a) * [1, 0, 1])
        out = np.cross(along, Y)
        out = out if s.way(out) @ EYE > 0 else -out
        for k, d in enumerate(np.arange(.95, run[-1] - .5, .60)):
            p = np.array([np.interp(d, run, line[:, i]) for i in range(3)])
            what = k % 6 if e > 0 else (0, 4, 2, 0, 3, 5)[k % 6]
            if what in (0, 2, 3, 5):                        # 夹着的信
                turn = r.normal(0, .12) + (.95 if e < 0 else .15)       # 左边那根绳差不多顺着视线，信拧过来朝着人
                side = unit(along * np.cos(turn) + out * np.sin(turn))
                look = np.cross(side, Y) * (1 if np.cross(side, Y) @ out > 0 else -1)
                roll = r.normal(0, .07)
                up = unit(Y * np.cos(roll) + side * np.sin(roll))
                side = unit(np.cross(up, look))
                look = np.cross(side, up)
                envelope(s, p - Y * .165, side, up, look, .36, .235, (IVORY, PALE * .92, LINEN * 1.1, IVORY)[(k + count) % 4], (CORAL, TEAL, RUST * 1.6)[(k + count) % 3], .012)
                for j in (-.10, .10):
                    s.plank(p + side * j - Y * .035, (.026, .105, .040), LIGHT, warp=.001)
            elif what == 1:
                flag(s, p, along, out, .46, .56, colours[(k // 6 + count) % 4], colours[(k // 6 + count + 3) % 4])
            else:
                paper_lamp(s, p, .155)
        count += 2
        # 长杆：脚下垒石，三道铁箍，拐弯处挂绳的环，杆梢一面长风旗
        foot, knee, tip = np.array([e * 5, 0, 3.0]), np.array([e * 7, 10, 4.0]), np.array([e * 12, 16, 10.0])
        d = unit(knee - foot)
        for i in range(7):
            t = i * TAU / 7 + r.normal(0, .1)
            s.hewn(foot + [np.cos(t) * .34, .10, np.sin(t) * .34], (.30, .27, .24), LIME * r.uniform(.86, 1.04), -t + r.normal(0, .15), (r.normal(0, .10), r.normal(0, .10)), edge=.05, chips=4, step=.3)
        for y in (.95, 1.30, 9.55):
            s.lathe("brass", foot + d * y, [(-.055, .165), (-.055, .200), (.055, .200), (.055, .165)], IRON * 1.45, 16, axis=d, fine=1, sharp=10)
        s.lash(foot + d * 2.05, d, .178, 7, .030)
        s.tube("brass", [knee + [-e * .02, -.14, -.05], knee + [-e * .15, -.17, -.07], knee + [-e * .17, -.24, -.08], knee + [-e * .10, -.25, -.06]], .020, IRON * 1.7, 6, .04)
        s.lathe("brass", tip, [(-.10, .02), (-.10, .175), (.02, .180), (.10, .120), (.20, .150), (.30, .110), (.38, .01)], GOLD * .85, 16, axis=unit(tip - knee), fine=2)
        streamer(s, tip + [0, .10, 0], (.864, 0, .504), 3.4, .62, (CORAL * .95, TEAL)[e > 0], IVORY)
        s.tufts(foot + np.stack([np.cos(np.arange(6) * 1.05) * .52, 0 * np.arange(6), np.sin(np.arange(6) * 1.05) * .52], -1), .18, .36)


def streamer(s, corner, along, long, wide, tint, edge):
    """杆梢的长风旗：顺着风飘，越往后越收窄，分成两股。"""
    corner, along = np.asarray(corner, float), unit(np.asarray(along, float))
    along = unit(np.linalg.solve(s.basis.T, along))         # 风是世界方向，换回这件的坐标
    out = unit(np.cross(along, Y))
    u, v = np.meshgrid(np.linspace(0, 1, 29), np.linspace(0, 1, 9), indexing="ij")
    split = np.clip((u - .58) / .42, 0, 1)
    height = wide * (1 - .62 * u) * (1 - .30 * split)
    y = -(v - .5) * height + np.sign(.5 - v) * split * .16 * wide * 1.6 * (np.abs(v - .5) > 0) - .34 * u ** 1.5
    p = corner + along * (u * long * (1 - .03 * np.cos(v * 5)))[..., None] + Y * y[..., None] + out * ((.05 + .22 * u) * np.sin(u * 9 + v * .8))[..., None]
    rim = (np.minimum(v, 1 - v) < .13) | (u > .965) | (np.abs(u - .12) < .02) | (np.abs(u - .17) < .012)
    with s.flutter(lambda q: ((q - corner) @ along) / long, 1, 1.0):
        s.sheet(p, np.where(rim[..., None], cloth(edge), cloth(tint) * (.92 + .10 * np.cos(u * 9 + v))[..., None]), .014)


# ================================================================ 彩旗、纸灯
def flag(s, at, along, out, wide, high, tint, edge, mark=False):
    """绳上的一面三角旗：上沿裹着绳子缝住，两边微微往里弯，尖上坠一颗珠。"""
    at, along, out = np.asarray(at, float), unit(np.asarray(along, float)), unit(np.asarray(out, float))
    v, u = np.meshgrid(np.r_[0, .085, .10, .24, .45, .68, .78, .80, 1.0], np.r_[-1, -.76, -.73, 0, .73, .76, 1], indexing="ij")
    half = wide / 2 * np.interp(v, [0, .07, .20, .45, .70, .88, 1.0], [1.0, .985, .84, .555, .285, .115, .015])
    phase = s.rng.uniform(0, 6)
    bend = .040 * np.sin(v * 3.6 + phase) * v + .022 * np.sin(u * 2.2 + phase * 2) * np.clip(v * 3, 0, 1)
    p = at + along * (u * half)[..., None] - Y * (v * high - .020)[..., None] + out * bend[..., None]
    trim = (np.abs(u) > .75) | (v > .79)
    top = v < .09
    color = np.where(trim[..., None], cloth(edge), cloth(tint) * (.94 + .10 * np.cos(u * 2 + phase))[..., None])
    with s.flutter(at[1] - .05, high, .55):
        s.sheet(p, np.where(top[..., None], cloth(edge, .86), color), .012, up=out)
        s.puff("cloth", at - Y * (high - .005) + out * .040 * np.sin(3.6 + phase), (.022, .026, .022), GOLD / CANVAS, rows=5, cols=7)
        if mark:                                            # 旗心一轮圆
            t = np.linspace(0, TAU, 13)
            c = at - Y * high * .30 + out * (.040 * np.sin(.30 * 3.6 + phase) * .30)
            for e in (-1, 1):
                s.tube("cloth", c + along * (np.cos(t) * wide * .13)[:, None] + Y * (np.sin(t) * wide * .13)[:, None] + out * e * .012, .012, cloth(edge), 4, .5, ends=False)


def paper_lamp(s, at, r):
    """绳上的小纸灯：一圈圈细骨，上下铜口，底下一把短穗。"""
    at = np.asarray(at, float)
    c = at - Y * (.09 + r)
    s.tube("brass", [at + Y * .01, c + Y * r * .86], .008, IRON * 1.7, 5, .3)
    s.puff("glow", c, (r * 1.08, r * .90, r * 1.08), (1, 1, 1), rows=11, cols=18)
    for q in (-.62, -.32, 0, .32, .62):
        w = np.sqrt(1 - q * q) * r * 1.09
        s.tube("brass", c + Y * q * r * .90 + np.stack([np.cos(np.arange(16) / 16 * TAU) * w, np.zeros(16), np.sin(np.arange(16) / 16 * TAU) * w], -1), .0055, CORAL * .55, 3, .2, loop=True)
    for e in (-1, 1):
        s.lathe("brass", c + Y * e * r * .84, [(-.018, r * .30), (-.018, r * .48), (.018, r * .48), (.018, r * .30)], GOLD * .82, 14, fine=1, sharp=10)
    tassel(s, c - Y * r * .95, .16, CORAL, .018)


def bunting(s):
    """市集路口高处的彩旗：一面挨一面的三角旗，隔一段一盏纸灯，两头系在木杆上打个结。"""
    ends, sag, half = 6.2, 2.0, 15.06
    t = np.linspace(0, 1, 15)
    level = lambda x: float(np.interp((x + half) / (2 * half), t, ends - sag * np.sin(np.pi * t)))
    colours = [CORAL * .95, IVORY, TEAL * 1.15, OCHRE, PALE * .95]
    x, k = -half + .85, 0
    while x < half - .7:
        slope = np.arctan2(level(x + .3) - level(x - .3), .6)
        along = np.array([np.cos(slope), np.sin(slope), 0])
        if k % 7 == 5:
            paper_lamp(s, (x, level(x), 0), .175)
            x += .62
        else:
            tint, edge = colours[k % 5], (IVORY if k % 5 != 1 else CORAL * .9)
            flag(s, (x, level(x), 0), along, -Z, .56, .74, tint, edge, k % 2 == 0)
            x += .70
        k += 1
    for e in (-1, 1):                                       # 杆头：铁箍、绳结、一颗铜珠
        at = np.array([e * half, 0, 0])
        s.lash(at + Y * 6.16, Y, .145, 5, .026)
        s.lathe("brass", at, [(6.44, .02), (6.44, .150), (6.50, .155), (6.54, .090), (6.62, .115), (6.70, .080), (6.76, .01)], GOLD * .85, 16, fine=2)
        for y in (.55, 1.05):
            s.lathe("brass", at + Y * y, [(-.045, .120), (-.045, .152), (.045, .152), (.045, .120)], IRON * 1.4, 14, fine=1, sharp=10)
        for i in range(5):
            a = i * TAU / 5 + s.rng.normal(0, .1)
            s.hewn(at + [np.cos(a) * .25, .08, np.sin(a) * .25], (.24, .22, .19), LIME * s.rng.uniform(.88, 1.04), -a, (s.rng.normal(0, .1), s.rng.normal(0, .1)), edge=.045, chips=3, step=.3)
        s.tufts([at + [.40, 0, .10], at + [-.36, 0, .22], at + [.05, 0, -.40]], .16, .30)


# ================================================================ 店招
def emblem(kind):
    """六家铺子的画：([(轮廓, 颜色号)], [(折线, 粗细, 颜色号)])。局部 x 右、y 上，圆牌半径 1；颜色号 0 浅 1 底色 2 金。"""
    arc = lambda n, r, c=(0, 0), a=0.0, b=360.0: [(c[0] + r * np.cos(np.radians(t)), c[1] + r * np.sin(np.radians(t))) for t in np.linspace(a, b, n)]
    ring = lambda n, r, c=(0, 0): arc(n + 1, r, c)[:-1]
    if kind == 0:                                           # 面包铺：一只鼓鼓的长面包，三道刀口，底下一枝麦穗
        loaf = [(.60 * np.sign(np.cos(t)) * abs(np.cos(t)) ** .72, .12 + .30 * np.sin(t)) for t in np.arange(26) / 26 * TAU]
        ears = [(arc(8, .075, (x, -.42 + abs(x) * .10), 0, 315), 2) for x in (-.42, -.28, -.14, 0, .14, .28, .42)]
        return [(loaf, 0)] + ears, [([(-.33, -.02), (-.18, .30)], .055, 1), ([(-.06, -.05), (.09, .33)], .055, 1), ([(.21, -.02), (.34, .28)], .055, 1)]
    if kind == 1:                                           # 茶屋：茶盏、茶托、两道热气
        cup = [(-.42, .10), (-.38, -.12), (-.27, -.28), (-.15, -.35), (.15, -.35), (.27, -.28), (.38, -.12), (.42, .10)]
        saucer = [(-.54, -.42), (-.40, -.50), (.40, -.50), (.54, -.42)]
        return [(cup, 0), (saucer, 2)], [(arc(9, .13, (.46, -.06), -75, 95), .055, 0), ([(-.16, .20), (-.24, .32), (-.10, .44), (-.18, .58)], .050, 2), ([(.12, .20), (.04, .32), (.18, .44), (.10, .58)], .050, 2), ([(-.36, -.02), (.36, -.02)], .030, 1)]
    if kind == 2:                                           # 风铃铺：铃、铃舌、飘下来的纸笺
        bell = [(-.44, -.04), (-.40, .06), (-.34, .10), (-.28, .34), (-.16, .48), (.16, .48), (.28, .34), (.34, .10), (.40, .06), (.44, -.04)]
        slip = [(-.13, -.30), (.13, -.30), (.13, -.66), (0, -.58), (-.13, -.66)]
        return [(bell, 0), (slip, 2)], [([(0, .48), (0, .64)], .050, 2), ([(0, -.04), (0, -.30)], .034, 0), ([(-.30, .10), (.30, .10)], .030, 1)]
    if kind == 3:                                           # 鱼铺：一尾鱼，几粒水泡
        fish = [(.56, .02), (.44, .17), (.22, .28), (-.04, .26), (-.26, .10), (-.44, .28), (-.60, .30), (-.50, .02), (-.60, -.26), (-.44, -.24), (-.26, -.06), (-.04, -.22), (.22, -.24), (.44, -.13)]
        return [(fish, 0), (ring(10, .060, (.42, .42)), 2), (ring(9, .042, (.54, .30)), 2)], [(arc(9, .050, (.36, .08)), .040, 1), (arc(8, .20, (.08, .02), -62, 62), .034, 1), (arc(6, .16, (-.10, .02), -48, 48), .028, 1)]
    if kind == 4:                                           # 裁缝铺：剪刀和一段线
        a = [(-.38, .56), (-.22, .54), (.16, -.06), (.06, -.14)]
        b = [(.38, .56), (.22, .54), (-.16, -.06), (-.06, -.14)]
        return [(a[::-1], 0), (b, 0), (ring(8, .045, (0, .02)), 1)], [(arc(17, .165, (-.23, -.29)), .075, 2), (arc(17, .165, (.23, -.29)), .075, 2)]
    head = [(-.44, .34), (-.30, .56), (.22, .22), (.30, .28), (.46, .10), (.36, -.04), (.20, .02), (.10, -.02)]      # 修补铺：锤子压着扳手
    return [([(-.02, .24), (.10, .16), (-.34, -.52), (-.46, -.44)], 2), (head, 0)], [([(.10, -.18), (.34, -.44)], .085, 0), (arc(9, .115, (.42, -.52), 10, 260), .070, 0)]


def shop_sign(s):
    """挑在屋檐外的圆木店招：铜箍包边，两面都画着铺子卖什么，挂在木挑杆的铁钩上。"""
    kind = s.prop["turn"]
    ground, ink = ((RUST * 1.35, IVORY), (TEAL * .95, IVORY), (IVORY * .90, DEEP * 1.1), (DEEP * 1.25, IVORY), (OCHRE * .95, IVORY), (np.array([.145, .085, .050]), IVORY))[kind]
    gold = GOLD * 1.05 if kind != 2 else CORAL * .85
    y, r = 3.74, .605
    # 牌面：横拼的厚木板漆了底色，边上一圈铜箍
    s.lathe("paint", (0, y, -.055), [(0, r - .03), (.010, r), (.100, r), (.110, r - .03)], ground * .9, 48, axis=Z, fine=1, sharp=20)
    s.lathe("brass", (0, y, -.070), [(0, r - .016), (0, r + .020), (.012, r + .032), (.128, r + .032), (.140, r + .020), (.140, r - .016)], np.array([.62, .42, .19]), 48, axis=Z, fine=1, sharp=12)
    for i in range(8):
        a = (i + .5) * TAU / 8
        s.stud((np.cos(a) * (r + .032), y + np.sin(a) * (r + .032), 0), (np.cos(a), np.sin(a), 0), .020, GOLD)
    fills, lines = emblem(kind)
    for e in (-1, 1):
        look, side = Z * e, X * -e
        s.disc("paint", (0, y, e * .055), r, lambda q, a: ground * (1.0 - .22 * np.clip((q - .72) / .28, 0, 1))[..., None], axis=look, sides=48, rings=5)
        t = np.linspace(0, TAU, 41)[:-1]
        for k, w in ((.900, .012), (.835, .006)):
            s.tube("fruit", np.array([0, y, e * .057]) + np.stack([np.cos(t) * r * k, np.sin(t) * r * k, 0 * t], -1), w, gold * .9, 5, .08, loop=True, flat=.6, up=look)
        paints = (np.asarray(ink, float), ground * .78, gold)
        for outline, c in fills:
            s.plate("fruit", np.asarray(outline, float) * r * 1.06, 0, .026, paints[c], .008, worn=paints[c] * .80, axes=np.stack([side, Y, look]), at=(0, y, e * .052), hollow=True)
        for line, w, c in lines:
            q = np.asarray(line, float) * r * 1.06
            p = np.array([0, y, e * (.080 if c == 1 else .062)]) + side * q[:, :1] + Y * q[:, 1:]
            closed = len(q) > 3 and np.allclose(q[0], q[-1])
            s.tube("fruit", p[:-1] if closed else p, w * r * .62, paints[c], 6, .045, loop=closed, flat=.5, up=look, straight=len(q) < 3)
    # 挂钩、铁花撑
    for x in (-.30, .30):
        top = y + np.sqrt((r + .032) ** 2 - x ** 2)
        s.tube("brass", [(x, top - .02, 0), (x, top + .05, .012), (x, 4.44, 0), (x * .4, 4.47, 0)], .012, IRON * 1.6, 6, .06)
    s.lathe("brass", (0, 4.50, .02), [(-.05, .085), (-.05, .108), (.05, .108), (.05, .085)], IRON * 1.45, 14, axis=Z, fine=1, sharp=10)
    s.puff("brass", (0, 4.50, -.045), (.075, .075, .055), GOLD * .85, rows=7, cols=12)
    iron = IRON * 1.45
    s.tube("brass", [(0, 4.41, .16), (0, 4.22, .30), (0, 4.06, .56), (0, 3.90, .98)], [.020, .024, .022, .016], iron, 7, .06)
    scroll(s, (0, 4.20, .47), .130, 1.35, 2.2, Z, Y, .017, iron)
    scroll(s, (0, 4.315, .185), .070, 1.1, 1.0, -Z, Y, .013, iron)
    with s.flutter(y - r - .03, .24, .35):                  # 牌脚坠着的一对流苏
        for x in (-.20, .20):
            tassel(s, (x, y - np.sqrt((r + .032) ** 2 - x ** 2) - .025, 0), .20, CORAL if kind not in (0, 5) else TEAL * 1.2, .020)


# ================================================================ 故事墙
def mural_wall(s):
    """路口的故事墙：石座、背板、镶画的木线脚、两头的石鼓墩和雀替。瓦顶由 roofs.py 铺。
    画还是原来那幅手绘（sky_mural.png），原来被横着拉宽了三成多，鸭子都胖了一圈；现在照原比例镶在正中，两边补上描金的青漆板。"""
    r = s.rng
    cut = np.linspace(-4.26, 4.26, 8) + np.r_[0, r.normal(0, .06, 6), 0]
    for a, b in zip(cut[:-1], cut[1:]):
        s.hewn(((a + b) / 2, .125, 0), (b - a - .014, .30, .74), LIME * r.uniform(.90, 1.02), r.normal(0, .004), edge=.034, chips=3)
    cut = np.linspace(-4.18, 4.18, 6) + np.r_[0, r.normal(0, .08, 4), 0]
    for a, b in zip(cut[:-1], cut[1:]):
        s.hewn(((a + b) / 2, .345, 0), (b - a - .012, .155, .62), CHALK * r.uniform(.84, .92), edge=.030, chips=2)
    # 背板：竖拼，两道穿带
    for i in range(13):
        s.plank((-3.54 + i * .59, 3.18, .02), (.575, 5.62, .10), DARK, warp=.006)
    for y in (1.35, 5.05):
        s.plank((0, y, .115), (7.60, .20, .10), WOOD)
    # 画框：四道线脚，角上包铜
    z = -.185
    for y in (.475, 5.82):
        s.plank((0, y, z), (7.62, .150, .075), LIGHT, warp=.004)
        s.plank((0, y + (.082 if y < 1 else -.082), z - .018), (7.40, .030, .060), kind="brass", tint=np.array([.66, .43, .17]), warp=.002)
    for x in (-3.735, 3.735):
        s.plank((x, 3.15, z), (.150, 5.50, .075), LIGHT, warp=.004)
        s.plank((x - np.sign(x) * .082, 3.15, z - .018), (.030, 5.28, .060), kind="brass", tint=np.array([.66, .43, .17]), warp=.002)
    for x in (-1, 1):
        for y, e in ((.475, 1), (5.82, -1)):
            at = np.array([x * 3.735, y, z - .043])
            s.plate("brass", [(-.095, -.095), (.30, -.095), (.30, .02), (.16, .08), (.08, .16), (.02, .30), (-.095, .30)], -.012, .012, GOLD * .66, .008, axes=np.stack([-X * x, Y * e, Z]), at=at)
            for q in ((.20, -.035), (-.035, .20), (.02, .02)):
                s.stud(at + [-x * q[0], e * q[1], -.012], -Z, .024, GOLD)
    # 正中的画，四边在框底下暗一圈
    half, mid = 2.60, 3.1475
    c = np.r_[-1, -.955, -.90, np.linspace(-.6, .6, 5), .90, .955, 1] * half
    u, v = np.meshgrid(c, c)
    ao = np.minimum(np.interp(half - np.abs(u), [.02, .12, .30], [.42, .74, 1]), np.interp(half - np.abs(v), [.02, .12, .30], [.42, .74, 1]))
    s.face("mural", np.stack([u, v + mid, np.full(u.shape, -.075)], -1), (1.06, 1.04, 1.0), np.stack([u, v], -1) / half / 2 + .5, ao, out=-Z)
    gilt = np.array([1.05, .74, .30])
    for x in (-1, 1):
        s.plank((x * 2.665, 3.15, z), (.150, 5.20, .075), LIGHT, warp=.004)
        s.plank((x * 2.583, 3.15, z - .018), (.030, 5.10, .060), kind="brass", tint=np.array([.66, .43, .17]), warp=.002)
        # 两边的青漆板：两道横档隔成三格，每格一圈细铜线；上下格卷云相对，中格一枝顺着爬上去的卷草
        cx = x * 3.20
        s.plank((cx, 3.15, -.055), (.95, 5.22, .050), kind="paint", tint=np.array([.100, .205, .200]), warp=.002)
        for y in (1.62, 4.68):
            s.plank((cx, y, z + .010), (.93, .115, .070), LIGHT, warp=.003)
        for y0, y1 in ((.555, 1.562), (1.678, 4.622), (4.738, 5.742)):
            for y in (y0 + .075, y1 - .075):
                s.plank((cx, y, -.090), (.80, .020, .026), kind="brass", tint=gilt * .62, warp=.001)
            for e in (-1, 1):
                s.plank((cx + e * .390, (y0 + y1) / 2, -.090), (.020, y1 - y0 - .15, .026), kind="brass", tint=gilt * .62, warp=.001)
        for y, e in ((1.02, 1), (5.28, -1)):
            for f in (-1, 1):
                swirl(s, (cx + f * .175, y - e * .06, -.100), X * f, Y * e, -Z, .150, 1.5, -.4, .026, gilt, "brass")
                s.tube("brass", [(cx + f * .325, y - e * .02, -.100), (cx + f * .20, y + e * .19, -.102), (cx, y + e * .25, -.104)], [.018, .026, .030], gilt, 5, .05)
            s.stud((cx, y + e * .25, -.095), -Z, .050, CORAL * .75)
        h = np.linspace(1.86, 4.44, 40)
        stem = np.stack([cx + .165 * np.sin((h - 1.86) * 3.65) * x, h, np.full(40, -.098)], -1)
        s.tube("brass", stem, np.linspace(.032, .016, 40), gilt, 6, .06)
        for k in range(6):
            y = 2.02 + k * .43
            e = 1 if np.cos((y - 1.86) * 3.65) * x > 0 else -1
            at = np.array([cx + .165 * np.sin((y - 1.86) * 3.65) * x, y, -.100])
            swirl(s, at + [-e * .135, .10, 0], X * -e, Y, -Z, .115, 1.35, -1.3, .021, gilt, "brass")
            for q, big in ((.55, 1.0), (1.25, .72)):             # 卷草边上的叶子
                look = np.array([e * np.cos(q), np.sin(q), 0])
                side = np.array([-look[1], look[0], 0])
                p = [(0, 0), (.055, .035), (.125, .040), (.190, 0), (.125, -.026), (.055, -.026)]
                s.plate("brass", [(a * big, b * big) for a, b in p], -.006, .012, np.array([.42, .62, .50]) if k % 2 else gilt * .92, .004, axes=np.stack([look, side, Z]), at=at)
        s.stud((cx + .165 * np.sin(2.58 * 3.65) * x, 4.47, -.100), -Z, .052, CORAL * .75)
    # 柱脚的石鼓墩、柱腰的铁箍、柱头的雀替
    for x in (-1, 1):
        c = np.array([x * 4.0, 0, 0])
        s.hewn(c + Y * .52, (.74, .24, .74), LIME * .98, edge=.040, chips=4)
        s.hewn(c + Y * .69, (.62, .12, .62), CHALK * .90, edge=.030, chips=2)
        s.hewn(c + Y * .80, (.52, .11, .52), LIME * 1.02, edge=.045, chips=2)
        for d in (-Z, Z, X * x):                            # 柱脚石三面的卷云
            swirl(s, c + Y * .52 + d * .371, np.cross(Y, d), Y, d, .085, 1.4, .8, .016, SLATE * .85)
        for y in (2.2, 4.3):
            for k, size in (((0, 0, -.18), (.40, .10, .024)), ((0, 0, .18), (.40, .10, .024)), ((-.18, 0, 0), (.024, .10, .40)), ((.18, 0, 0), (.024, .10, .40))):
                s.plank(c + Y * y + k, size, kind="brass", tint=IRON * 1.4, warp=.001)
        s.plate("wood", [(0, 0), (0, -.56), (.07, -.54), (.12, -.40), (.24, -.34), (.30, -.20), (.48, -.16), (.60, -.05), (.62, 0)], -.05, .05, np.array(TONE[WOOD]) * 1.05, .014, axes=np.stack([-X * x, Y, Z]), at=(x * 3.83, 5.99, -.235))
        swirl(s, (x * 3.62, 5.83, -.292), -X * x, Y, -Z, .085, 1.3, 1.0, .015, np.array([1.25, 1.05, .75]), "wood")
        s.puff("brass", (x * 4.36, 6.14, 0), (.05, .13, .13), GOLD * .8, (.8, .8), rows=8, cols=14)
    # 墙脚：爬上石座的藤、草、一溜供着的小花盆
    s.tufts([(x, 0, -.48) for x in (-3.9, -2.7, -1.5, .4, 1.9, 3.2)] + [(x, 0, .46) for x in (-3.0, -.6, 1.2, 3.6)], .18, .38)
    s.fern([(-4.35, 0, -.30), (4.40, 0, -.12)])
    s.creep([(4.42, .04, .10), (4.30, .50, -.12), (4.22, 1.10, -.14), (4.22, 1.85, -.12), (4.18, 2.70, -.16)], (.6, .1, -.8), .19, 9)
    s.creep([(-4.44, .04, -.10), (-4.30, .46, -.26), (-4.02, .62, -.42), (-3.70, .48, -.36)], (-.3, .2, -1), .18, 9)
    for x, tone, bloom, shade in ((-1.05, CLAY * .62, "poppy", "poppy"), (-.62, TEAL * 1.1, "daisy", "daisy"), (1.35, CLAY * .54, "five", "yellow")):
        s.lathe("fruit", (x, 0, -.68), [(0, .02), (0, .115), (.03, .120), (.17, .165), (.20, .185), (.235, .185), (.235, .150), (.19, .140), (.18, .01)], np.asarray(tone) * .52, 20, fine=2)
        s.mound((x, .20, -.68), .13, .13, .17, .13, "shrub", ((bloom, shade, 7),), .10)


# ================================================================ 陶瓮
def temple_urn(s):
    """大殿廊下的陶瓮：鼓肚收足，肩上一圈堆纹，施半截釉；小的种花，大的托着原来的树球。"""
    r, h = URNS[s.prop["turn"]]
    s.ground = float(s.prop["at"][1])
    big = r > .9
    glaze = (np.array([.105, .150, .125]), np.array([.075, .125, .160]), np.array([.225, .095, .045]))[s.prop["turn"] % 3]
    clay = np.array([.335, .185, .098])
    drip = lambda a: .50 + .055 * np.sin(a * 3 + r * 9) + .035 * np.sin(a * 7 + 2) + .020 * np.sin(a * 13)

    def paint(q, a):
        q = np.broadcast_to(q, (len(q), a.shape[1])) / h
        wet = np.clip((q - drip(a)) / .035, 0, 1)[..., None]
        return clay * (.90 + .10 * np.cos(q * 60))[..., None] * (1 - wet) + glaze * (1 - .30 * np.clip((q - .80) / .1, 0, 1))[..., None] * wet
    s.lathe("fruit", (0, 0, 0), [(0, .02), (0, r * .62), (h * .05, r * .65), (h * .09, r * .62), (h * .24, r * .84), (h * .46, r * 1.0), (h * .60, r * 1.01), (h * .74, r * .90), (h * .82, r * .72), (h * .86, r * .67),
                                 (h * .92, r * .70), (h * .97, r * .78), (h, r * .77), (h * .985, r * .68), (h * .90, r * .62), (h * .88, .02)], paint, 40, fine=3)
    for y, q, w in ((h * .735, r * .912, .020), (h * .30, r * .905, .012)):
        s.tube("fruit", [(np.cos(t) * q, y, np.sin(t) * q) for t in np.arange(36) / 36 * TAU], w, glaze * 1.5, 5, .1, loop=True)
    for i in range(10):                                     # 肩上一圈如意头
        a = i * TAU / 10
        look = np.array([np.cos(a), .35, np.sin(a)])
        c = np.array([np.cos(a) * r * .975, h * .66, np.sin(a) * r * .975])
        s.puff("fruit", c, (.050 * r / .7,) * 3, glaze * 1.7, rows=6, cols=9)
        swirl(s, c + unit(look) * .010 - Y * .02, np.array([-np.sin(a), 0, np.cos(a)]), Y, unit(look), .085 * r / .7, 1.0, .4, .010, glaze * 1.55, "fruit")
    for e in (-1, 1):                                       # 一对铜环耳
        s.puff("brass", (e * r * .985, h * .60, 0), (.045, .075, .060), GOLD * .62, rows=8, cols=12)
        s.tube("brass", [(e * (r * 1.02 + .012), h * .60 - .095 + .085 * np.cos(t), .085 * np.sin(t)) for t in np.arange(16) / 16 * TAU], .013, GOLD * .75, 6, .05, loop=True)
    if big:
        s.mound((0, h * .90, 0), r * .52, r * .52, .26, .17, "shrub", ())
        for k in range(5):
            a = k * TAU / 5 + .4
            s.trail((np.cos(a) * r * .72, h * .97, np.sin(a) * r * .72), (np.cos(a), 0, np.sin(a)), .30, s.rng.uniform(.34, .62))
    else:
        bloom = ((("five", "pink", 15), ("five", "yellow", 5)), (("daisy", "daisy", 18),), (("poppy", "poppy", 14),))[s.prop["turn"] % 3]
        s.mound((0, h * .88, 0), r * .66, r * .66, .52, .19, "shrub", bloom, .15)
        for k in range(3):
            a = k * TAU / 3 + 1.1
            s.trail((np.cos(a) * r * .72, h * .97, np.sin(a) * r * .72), (np.cos(a), 0, np.sin(a)), .24, s.rng.uniform(.26, .46))


# ================================================================ 栈桥的灯
BRONZE = np.array([.60, .40, .175])


def rail_globe(s):
    """骑在护栏上的小球灯：铜座、四根弯条的笼子、小斗笠盖、提环。"""
    s.ground = float(s.prop["at"][1]) - 1.2
    s.lathe("brass", (0, 0, 0), [(-.31, .02), (-.31, .100), (-.285, .112), (-.25, .080), (-.225, .092), (-.200, .130), (-.180, .125), (-.180, .02)], BRONZE, 14, fine=1)
    s.puff("glow", (0, -.025, 0), (.148, .158, .148), (1, 1, 1), rows=9, cols=14)
    for k in range(4):
        d = ring_dir(k * TAU / 4 + .3)
        s.tube("brass", [d * .118 - Y * .19, d * .166 - Y * .09, d * .168 + Y * .02, d * .118 + Y * .125], .0115, BRONZE * .9, 5, .08, ends=False)
    s.lathe("brass", (0, 0, 0), [(.108, .10), (.105, .176), (.124, .184), (.155, .130), (.195, .068), (.225, .046), (.245, .058), (.264, .036), (.270, .006)], BRONZE * 1.05, 14, fine=1)
    s.tube("brass", [(np.cos(t) * .042, .298 + np.sin(t) * .042, 0) for t in np.arange(10) / 10 * TAU], .0085, BRONZE, 4, .02, loop=True)


def rail_lantern(s):
    """中继平台转角柱上的灯：喇叭座、鼓肚玻璃、六根弯条、双层斗笠铜顶。夜里两层顶之间的喉颈和顶上一圈小孔都透着光。"""
    s.ground = float(s.prop["at"][1]) - 1.6
    copper = np.array([.44, .23, .125])
    s.lathe("brass", (0, 0, 0), [(-.47, .02), (-.47, .215), (-.44, .232), (-.395, .175), (-.345, .195), (-.305, .320), (-.275, .345), (-.240, .335), (-.232, .02)], BRONZE, 24, fine=2)
    s.lathe("glow", (0, 0, 0), [(-.24, .205), (-.06, .238), (.13, .205)], (1, 1, 1), 22, fine=3)
    for k in range(6):
        d = ring_dir(k * TAU / 6)
        s.tube("brass", [d * .272 - Y * .24, d * .292 - Y * .05, d * .262 + Y * .135], .0145, BRONZE * .9, 6, .09, ends=False)
    s.lathe("brass", (0, 0, 0), [(.115, .18), (.105, .300), (.130, .318), (.170, .262), (.205, .218), (.212, .02)], copper, 24, fine=2)
    s.lathe("glow", (0, 0, 0), [(.200, .172), (.262, .172)], (1, 1, 1), 18, fine=1)      # 两层顶之间的喉颈透着光，外头一圈小立柱
    for k in range(9):
        d = ring_dir((k + .5) * TAU / 9)
        s.tube("brass", [d * .178 + Y * .200, d * .178 + Y * .264], .013, copper, 5, .1, ends=False)
    s.lathe("brass", (0, 0, 0), [(.262, .15), (.256, .226), (.276, .238), (.318, .170), (.362, .102), (.378, .080)], copper * 1.1, 24, fine=2)
    for k in range(8):                                       # 顶上镂的一圈小孔，漏出一点灯火
        d = ring_dir((k + .5) * TAU / 8)
        s.puff("glow", d * .176 + Y * .3155, (.019, .010, .019), (1, 1, 1), rows=5, cols=8)
    s.lathe("brass", (0, 0, 0), [(.360, .06), (.372, .095), (.392, .098), (.410, .058), (.435, .082), (.470, .090), (.505, .055), (.545, .010)], GOLD * .80, 18, fine=2)


def post_caps(s):
    """护栏柱头的铜帽：底下一道卷边，顶上鼓起来，日子久了深浅不一。"""
    s.ground = -99.0
    for at in s.prop["spots"]:
        s.lathe("brass", np.asarray(at) - s.origin, [(-.080, .234), (-.052, .246), (-.022, .216), (.030, .178), (.068, .100), (.084, .010)], BRONZE * s.rng.uniform(.74, 1.02), 12, fine=1, sharp=55)


# ================================================================ 半空的祈愿灯
BELLY = [(-.52, .200), (-.47, .300), (-.36, .410), (-.20, .495), (-.02, .520), (.16, .500), (.32, .425), (.43, .315), (.49, .210)]
WIND = unit(np.array([.864, 0, .504]))
LIT = np.array([1.0, 1.0, 1.0])


def petals(s, r, y, drop, tint, edge, n=8, turn=0.0):
    """一层莲瓣：瓣与瓣之间压下去一道缝，瓣尖微微翘，边上描一圈。"""
    a = np.linspace(0, TAU, n * 10 + 1)
    lobe = np.abs(np.cos((a - turn) * n / 2))
    q = np.array([.14, .36, .60, .80, .93, 1.0, 1.0, .94])[:, None]
    far = r * q * (1 - .24 * (1 - lobe ** .6) * q ** 2)
    high = y - drop * q ** 2 * (1 - .20 * lobe * q ** 4) - .026 * (1 - lobe) ** 2 * q
    high[-2:] -= np.array([.016, .022])[:, None]             # 瓣边有一点厚
    p = np.stack([np.sin(a) * far, high, -np.cos(a) * far], -1)
    rim = (q > .90) | (lobe < .15)
    s.face("fruit", p, np.where(rim[..., None], np.asarray(edge, float), np.asarray(tint, float) * (.80 + .26 * q * lobe)[..., None]), None, .70 + .30 * lobe * np.ones_like(q), out=Y + .5 * np.stack([np.sin(a), 0 * a, -np.cos(a)], -1), wrap=True)


def ribbon(s, root, along, long, wide, tint, edge, phase):
    """顺风拖着的一条长飘带，一路拧着走，尾巴剪成燕尾。"""
    u, v = np.meshgrid(np.linspace(0, 1, 27), np.linspace(-1, 1, 5), indexing="ij")
    out = unit(np.cross(along, Y))
    turn = (.45 + .95 * np.sin(u * 6.0 + phase))[..., None]
    p = root + along * (long * u - wide * .55 * (1 - np.abs(v)) * np.clip((u - .88) / .12, 0, 1))[..., None] + Y * (.05 * u * np.sin(u * 9 + phase * 2) - .34 * long * u ** 1.7)[..., None] + out * (.13 * u * np.sin(u * 7.5 + phase))[..., None]
    p = p + (out * np.cos(turn) + Y * np.sin(turn)) * (v * wide / 2 * (1 - .30 * u))[..., None]
    with s.flutter(lambda q: ((q - root) @ along) / long, 1, 1.0):
        s.sheet(p, np.where((np.abs(v) > .9)[..., None], cloth(edge), cloth(tint)), .010)


def wish_lantern(s):
    """祈愿灯：飘在半空的纸灯。先看见的是顶上两层莲瓣和金顶，纸肚子上画着云、月、小鸭，灯脚挂穗子和愿签，两条飘带顺风拖在后头。"""
    s.ground = -99.0
    k = s.prop["turn"] + "BDFH".index(s.prop["island"])
    hue, mate = ((CORAL, IVORY), (TEAL * 1.15, IVORY), (np.array([.74, .50, .16]), CORAL), (np.array([.36, .33, .62]), PALE))[k % 4]
    gold = GOLD * .92
    s.lathe("glow", (0, 0, 0), BELLY, LIT, 28, fine=2, sharp=80)
    fine = np.concatenate([np.stack([np.interp(np.linspace(0, len(BELLY) - 1, 60), range(len(BELLY)), [q[i] for q in BELLY]) for i in (0, 1)], -1)])

    def skin(a, y, lift=.007):
        r = np.interp(y, fine[:, 0], fine[:, 1]) + lift
        return np.stack([np.sin(a) * r, y, -np.cos(a) * r], -1)

    def lay(a, y, grid, tint):
        """平面上的一块花样贴到鼓肚上：横向按弧长，竖向按高度。"""
        turn = a + grid[..., 0] / np.interp(y, fine[:, 0], fine[:, 1])
        s.face("fruit", skin(turn, y + grid[..., 1]), tint, None, 1.0, out=np.stack([np.sin(turn), 0 * turn, -np.cos(turn)], -1))

    def dab(a, y, u, v, r, tint, squash=1.0, lean=0.0):
        t, q = np.meshgrid(np.linspace(0, TAU, 15), np.array([1e-3, .55, 1.0]), indexing="ij")
        x, z = r * q * np.cos(t), r * squash * q * np.sin(t)
        lay(a, y, np.stack([u + x * np.cos(lean) - z * np.sin(lean), v + x * np.sin(lean) + z * np.cos(lean)], -1), tint)

    def cloud(a, y):
        for u, v, r in ((-.150, -.020, .058), (-.075, .025, .076), (.020, .040, .088), (.110, .008, .068), (.170, -.030, .042)):
            dab(a, y, u, v, r, DEEP * 1.25)
        dab(a, y, .01, -.050, .185, DEEP * 1.25, .16)

    def moon(a, y):
        t, q = np.meshgrid(np.linspace(-2.25, 2.25, 25), np.linspace(0, 1, 3), indexing="ij")
        far, near = np.stack([.115 * np.cos(t), .125 * np.sin(t)], -1), np.stack([-.045 + .098 * np.cos(t * .925), .112 * np.sin(t * .925)], -1)
        lay(a, y, far + (near - far) * q[..., None], OCHRE * 1.25)
        for u, v, r in ((-.135, .060, .022), (-.165, -.050, .015), (-.085, -.110, .013)):
            dab(a, y, u, v, r, OCHRE * 1.25)

    def duck(a, y):
        dab(a, y, .180, .072, .034, CORAL * 1.1, .42)
        dab(a, y, -.125, .030, .055, TEAL * .80, .40, -.55)
        dab(a, y, 0, -.010, .125, TEAL * .80, .62)
        dab(a, y, .105, .088, .058, TEAL * .80)
        dab(a, y, -.020, .006, .062, PALE * 1.1, .42, .25)
        dab(a, y, .118, .100, .011, INK)
    draw = (cloud, moon, duck)
    for i in range(3):                                       # 正对镜头的一面、左右两面各一样，轮着来
        draw[(k + i) % 3](np.radians((30, 112, -52)[i]), (.03, .05, .02)[i])
    circle = np.arange(24) / 24 * TAU
    for y, r, tint in ((.335, .013, gold), (-.385, .013, gold), (-.330, .008, hue)):
        s.tube("brass" if tint is gold else "fruit", skin(circle, np.full(24, y), .004), r, tint, 5, .13, loop=True)
    petals(s, .485, .520, .185, hue, gold * 1.15, 8)
    petals(s, .310, .545, .075, mate, gold * 1.05, 8, TAU / 16)
    s.lathe("brass", (0, 0, 0), [(.505, .02), (.510, .128), (.535, .142), (.560, .112), (.600, .066), (.632, .080), (.662, .054), (.690, .012)], gold, 16, fine=1)
    s.tube("brass", [(np.cos(t) * .055, .735 + np.sin(t) * .055, 0) for t in np.arange(12) / 12 * TAU], .011, gold, 5, .03, loop=True)
    s.lathe("brass", (0, 0, 0), [(-.615, .02), (-.610, .085), (-.575, .110), (-.545, .200), (-.515, .222), (-.490, .205), (-.485, .02)], gold * .92, 20, fine=1)
    with s.flutter(-.60, .75, .55):
        tassel(s, (0, -.660, 0), .46, hue, r=.050)
        for i in range(4):                                   # 愿签：一根线吊着一张窄纸条，纸头上一抹颜色
            a = np.radians(30 + 90 * i + 14 * np.sin(i * 2.1 + k))
            d, across = np.array([np.sin(a), 0, -np.cos(a)]), np.array([np.cos(a), 0, np.sin(a)])
            top, long = d * .245 - Y * .500, .13 + .05 * (i % 2)
            s.tube("cloth", [top, top - Y * long + d * .012], .006, cloth(gold), 4, .2, ends=False)
            u, v = np.meshgrid(np.linspace(0, 1, 7), np.linspace(-1, 1, 3), indexing="ij")
            p = top - Y * (long + .34 * u)[..., None] + d * (.012 + .05 * u ** 2)[..., None] + across * (v * .052)[..., None]
            s.sheet(p, np.where((u < .2)[..., None], cloth(hue), cloth(IVORY)), .006)
    for i, (turn, long, wide, tint, edge) in enumerate(((.42, 1.62, .125, hue, gold), (-.36, 1.22, .100, mate, gold))):
        c, n = np.cos(turn), np.sin(turn)
        ribbon(s, np.array([WIND[0] * c - WIND[2] * n, 0, WIND[0] * n + WIND[2] * c]) * .425 + Y * .330, WIND, long, wide, tint, edge, k * 1.3 + i * 2.2)


def star_ring(s):
    """小花园晶簇上空的星环：一道刻着十二时辰的铜环，里头斜套两道细环，当中悬着一颗星。"""
    s.ground = -99.0
    with s.sit((0, 0, 0), 0.0, -.20):
        s.lathe("brass", (0, 0, 0), [(-.070, 2.835), (-.085, 2.920), (-.050, 2.985), (.050, 2.985), (.085, 2.920), (.070, 2.835), (.035, 2.800), (-.035, 2.800), (-.070, 2.835)], BRONZE * 1.02, 96, axis=Z, fine=1, sharp=70)
        for i in range(12):
            a = i * TAU / 12
            d, side = np.array([np.sin(a), np.cos(a), 0]), np.array([np.cos(a), -np.sin(a), 0])
            long, wide = (.115, .062) if i % 3 else (.205, .115)
            for look in (-1, 1):
                s.plate("brass", [(-wide, 0), (0, -long), (wide, 0), (0, long)], -.012, .022, GOLD * 1.02, .010, axes=np.stack([side * look, d, Z * look]), at=d * 2.885 + Z * look * .078)
            if i % 3 == 0:                                   # 四正方位各嵌一粒晶石
                s.gem(d * 2.97, d * 3.26, .070, tint=(.42, .92, 1.0), glow=.35, neck=.45)
        t = np.arange(72) / 72 * TAU
        for r, lean, turn, thick, tint in ((2.30, 1.02, .55, .042, GOLD * .84), (1.62, -.84, -.50, .034, BRONZE * 1.10)):
            p = np.stack([np.cos(t) * r, np.sin(t) * r * np.cos(lean), np.sin(t) * r * np.sin(lean)], -1)
            c, n = np.cos(turn), np.sin(turn)
            p = np.stack([p[:, 0] * c - p[:, 1] * n, p[:, 0] * n + p[:, 1] * c, p[:, 2]], -1)
            s.tube("brass", p, thick, tint, 7, r * .09, loop=True)
            for i in (9, 45):
                s.puff("brass", p[i], (thick * 2.3,) * 3, GOLD, rows=7, cols=10)
        for d in np.concatenate([np.eye(3), -np.eye(3)]):    # 八面长、棱上短的一颗星
            s.tube("glow", [d * .02, d * .30, d * .52], [.115, .055, .003], LIT, 4, .3, straight=True, ends=False)
        for x in (-1, 1):
            for y in (-1, 1):
                for z in (-1, 1):
                    d = unit(np.array([x, y, z], float))
                    s.tube("glow", [d * .02, d * .17, d * .29], [.085, .040, .003], LIT, 4, .2, straight=True, ends=False)


# 新摆的散石、矮灯，旧碰撞盖不到、人能踩进去三十厘米以上的：岛、名、中心 x、z、两边长、转角、多高
LOOSE = [("S3", "Boulder0", 302.85, -74.16, .92, .96, 2, .70), ("S3", "Boulder1", 302.81, -73.29, .66, .58, 68, .50), ("S3", "Boulder2", 303.30, -76.71, .52, .46, 79, .40),
         ("S3", "Boulder3", 303.73, -77.13, .88, 1.10, 31, .58), ("S3", "Boulder4", 306.19, -77.58, 1.04, .72, 0, .72), ("S3", "Boulder5", 308.47, -75.99, .74, .95, 3, .76),
         ("D", "Boulder0", -168.60, 42.30, .54, .46, 0, .44), ("S2", "Boulder0", -298.10, 106.20, .56, .48, 0, .44),
         ("H", "Stub", -17.88, 190.72, .46, .45, 41, .50), ("H", "BellLamp0", 6.01, 250.54, .32, .32, 0, .86), ("H", "BellLamp1", 6.06, 253.10, .32, .32, 0, .86),
         # 断柱：滚在旁边的方石，和比旧石座宽出一圈的上层石座
         ("H", "Drum0", -20.47, 243.84, .49, .56, 0, .43), ("H", "Drum1", -19.79, 261.26, .49, .55, 55, .43), ("H", "Drum2", -4.11, 199.66, .51, .58, 80, .43), ("H", "Drum3", 35.25, 215.01, .56, .50, 62, .41),
         ("G", "Drum0", 129.16, 43.61, .53, .50, 2, .43), ("G", "Drum1", 163.28, 58.33, .51, .57, 87, .43),
         ("H", "Seat0", -20.89, 259.66, 1.56, 1.62, 14, 1.04), ("H", "Seat1", -18.56, 244.12, 1.60, 1.55, 55, 1.04), ("H", "Seat2", 36.93, 214.07, 1.63, 1.57, 21, 1.05), ("G", "Seat0", 129.72, 41.75, 1.56, 1.59, 68, 1.05),
         ("S2", "Plinth", -271.73, 104.94, 1.53, 1.72, 90, .35), ("D", "Boulder1", -167.98, 42.53, .42, .52, 37, .43), ("S2", "Boulder1", -269.67, 93.37, .44, .54, 42, .37),
         ("S1", "Kerb0", -283.41, -100.55, .82, .42, 34, .33), ("S1", "Kerb1", -283.33, -111.38, .36, .90, 60, .30)]


def solids(sid):
    """自带的碰撞盒：故事墙原来只有石座和柱子挡人，画从中间穿得过去；石灯笼的灯箱原来也是空的；散石、矮灯见 LOOSE。"""
    turned = lambda a: np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    loose = [dict(name=name, at=(x, geo.ISLANDS[sid][1] + (tall - .10) / 2, z), axes=turned(np.radians(turn)), size=(long, tall + .10, deep)) for isle, name, x, z, long, deep, turn, tall in LOOSE if isle == sid]
    if sid == "B":
        x, y, z = PLACES["MuralWall"][0][1]
        return [dict(name="MuralWall", at=(x, y + 3.18, z + .02), axes=np.eye(3), size=(7.86, 5.70, .28))] + loose
    if sid == "F":
        return [dict(name="StoneLantern%d" % k, at=(x, y + 1.68, z), axes=np.array([[np.cos(a), 0, -np.sin(a)], [0, 1, 0], [np.sin(a), 0, np.cos(a)]]), size=(1.16, .98, 1.16))
                for k, (_, (x, y, z), turn) in enumerate(PLACES["StoneLantern"]) for a in (np.radians(turn),)] + loose
    return loose


MODELS = dict(StoneLantern=stone_lantern, StoneBench=stone_bench, MailKiosk=mail_kiosk, MailLine=mail_line, Bunting=bunting, ShopSign=shop_sign, MuralWall=mural_wall, TempleUrn=temple_urn, RailLantern=rail_lantern, RailGlobe=rail_globe,
              WishLantern=wish_lantern, StarRing=star_ring, PostCap=post_caps)
