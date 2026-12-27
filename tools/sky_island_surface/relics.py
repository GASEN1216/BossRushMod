"""晶簇、断柱、石台、石碑、鸭像、符文石重做。

写法见 warekit.py，由 restock.py 一起写盘。轮廓照旧件：碰撞就是旧模型的表面。
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import dressing  # noqa: E402
import geo  # noqa: E402
import masonry  # noqa: E402
import produce  # noqa: E402
from lifekit import CORAL, GOLD, IVORY, TAU, TEAL, X, Y, Z, lattice, unit  # noqa: E402
from warekit import CHALK, LIME, SAND, SLATE, capsule, cast, egg, melt  # noqa: E402
from wares import cloth, jug  # noqa: E402

CLAY = np.array([1.12, .56, .34])            # 赭红石（石料色调）
RUST = np.array([.36, .135, .065])           # 赭红漆
AZURE = np.array([.22, .80, .96])            # 岛上的风晶


# ================================================================ 晶簇
def shards(s, centre, near, far, y, count, low, high, tint, glow):
    """大晶体脚边冒出来的一圈小晶尖。"""
    for _ in range(count):
        a, q, h = s.rng.random() * TAU, s.rng.uniform(near, far), s.rng.uniform(low, high)
        d = np.array([np.cos(a), 0, np.sin(a)])
        foot = np.asarray(centre, float) * [1, 0, 1] + d * q + Y * y
        s.gem(foot - Y * h * .15, foot + d * h * s.rng.uniform(.10, .45) + Y * h, h * s.rng.uniform(.13, .19), tint, 6, glow, .66)


def glow_crystal(s):
    """崖外小浮岛上的大晶簇：一根主晶，贴着它并生几根，脚下抱着几块石头。"""
    y, r = -7.05, s.rng
    tint = AZURE * np.exp(r.normal(0, .06, 3))
    root, tip = np.array([-.10, y - .3, .50]), np.array([-.35, .39, .30])
    s.gem(root, tip, 1.10, tint, 6, .22, .80, (.18, -.10))
    turn = r.random() * TAU
    for i in range(5):                                       # 并生的：同一个朝向，矮一截，贴着主晶
        a = turn + i * TAU / 5 + r.normal(0, .15)
        d = np.array([np.cos(a), 0, np.sin(a)])
        h = r.uniform(.38, .72)
        fat = r.uniform(.30, .46)
        s.gem(root + d * .92, root + (tip - root) * h + d * (1.02 + .22 * h), fat, tint, 6, .24, .74)
    for foot, end, fat in (((-1.55, y, 1.10), (-2.45, -2.60, 1.35), .62), ((1.00, y, -.95), (1.32, -1.85, -1.25), .54), ((-.45, y, -1.45), (-.60, -3.10, -2.05), .38), ((1.15, y, 1.55), (1.62, -3.50, 2.25), .35)):
        s.gem(foot, np.asarray(end) + r.normal(0, .10, 3), fat, tint, 6, .24, .74)
    shards(s, (0, 0, .2), 1.25, 2.5, y + .5, 11, .7, 1.7, tint, .28)
    for i, (x, z, a, b, c) in enumerate(((-2.15, -.85, 1.05, 1.75, 1.15), (1.85, -.75, 1.15, 2.05, 1.15), (.10, 2.35, 1.55, 1.45, .75), (-2.25, 1.45, .80, .95, .85), (.10, -2.15, .95, 1.05, .80))):
        s.boulder((x, y + .05, z), (a, b, c), r.random() * 3, "base", 2)
    a = np.arange(9) * TAU / 9 + r.random()
    s.tufts(np.stack([np.cos(a) * 3.0, np.full(9, y - .02), np.sin(a) * 3.0], -1), .35, .75)
    s.fern([(2.6, y, -1.9), (-2.9, y, .4)])


def crystal_cluster(s):
    """地上的晶簇：七八根粗细不一的晶柱从石头里斜着长出来。"""
    r = s.rng
    tint = AZURE * np.exp(r.normal(0, .05, 3))
    for foot, end, fat in (((-.36, .05, -.12), (-.46, 3.20, -.22), .385), ((.30, .05, .14), (.38, 2.20, .16), .235), ((-.40, .05, .40), (-.56, 1.92, .78), .245), ((-.62, .05, -.20), (-1.00, 1.72, -.36), .190), ((.45, .10, .12), (1.00, 1.70, .24), .165), ((.20, .05, -.36), (.32, 1.42, -.78), .225), ((-.10, .10, .50), (.10, 1.50, .92), .150), ((-.62, .05, -.46), (-.86, 1.16, -.86), .150)):
        s.gem(foot, np.asarray(end) + r.normal(0, .025, 3) * [1, 0, 1], fat, tint, 6, .26, .80)
    turn = r.random() * TAU
    for i in range(3):
        a = turn + i * TAU / 3
        d = np.array([np.cos(a), 0, np.sin(a)])
        h = r.uniform(.45, .74)
        s.gem((-.36 + d[0] * .30, .1, -.12 + d[2] * .30), np.array([-.40, 0, -.17]) + d * .36 + Y * 2.7 * h, .14, tint, 6, .28, .76)
    shards(s, (-.05, 0, .02), .45, .95, .30, 13, .28, .75, tint, .34)
    for x, z, a, b, c in ((-.78, .62, .50, .62, .46), (.10, .92, .55, .56, .34), (.84, .40, .42, .70, .50), (.82, -.42, .46, .66, .42), (-.05, -.92, .66, .50, .34), (-.88, -.30, .36, .46, .55), (.10, .10, .62, .34, .55)):
        s.boulder((x, .02, z), (a, b, c), r.random() * 3, "base", 2)
    s.tufts([(1.22, 0, .1), (-.4, 0, 1.24), (-1.2, 0, .42), (.55, 0, -1.22), (-.8, 0, -1.0)], .18, .34)
    s.leaves([(1.02, .10, -.86), (-1.12, .10, -.72), (.85, .08, 1.02)], Y, .34, "moss", "moss", 0, 1, .1)


# ================================================================ 断柱
def shaft(s, y0, y1, r0, r1, tint=LIME, lean=None, foot=None, flutes=16, moss=.40, rough=.10):
    """一截带槽的石鼓，竖着放在原点。lean / foot =(歪多少米, 朝哪边, 崩多深) 时上头 / 下头是断口，不给就是平的接缝。"""
    n = flutes * 4
    a = np.arange(n + 1) / n * TAU
    s.count += 1
    shift = s.count * 3.7
    ring = lambda q: s.noise.at(np.cos(a) * q + shift, np.sin(a) * q)
    ragged = lambda k: 0 * a if k is None else k[0] * np.cos(a - k[1]) + k[2] * (ring(1.6) + .55 * ring(4.5))
    top, low = y1 + ragged(lean), y0 + ragged(foot)
    rows = max(5, int((y1 - y0) / .34) + 1)
    h = np.r_[0, np.linspace(.03, .97, rows), 1][:, None]
    y = low + (top - low) * h
    hollow = np.abs(np.sin(a * flutes / 2)) ** .75
    edge = np.where((h < .01) | (h > .99), .972, 1.0)
    worn = np.clip(np.stack([s.noise.at(np.cos(a) * 2.2 + shift, np.sin(a) * 2.2 + q * 1.7) for q in y[:, 0]]) - .30, 0, 1)
    q = (r0 + (r1 - r0) * h) * (1 - .085 * hollow * (1 - worn * .8)) * edge * (1 - rough * worn * .55)
    p = np.stack([np.cos(a) * q, y, np.sin(a) * q], -1)
    v, m, t = lattice(p, True)
    out = np.stack(np.broadcast_arrays(np.cos(a)[None], 0 * y, np.sin(a)[None]), -1).reshape(-1, 3)
    if (m * out).sum() < 0:
        m, t = -m, t[:, ::-1]
    tone = np.asarray(tint, float) * np.exp(s.rng.normal(0, .06))
    s.stone(v, m, t, tone * (1.02 - .16 * hollow * (1 - worn)).reshape(-1)[:, None], np.clip(1 - .42 * hollow * (1 - worn), .4, 1).reshape(-1), moss)
    for end, edge_y, broken, look in ((-1, top, lean, 1), (0, low, foot, -1)):
        k = np.array([1, .86, .66, .42, .18, .01])[:, None]
        rim = p[end]
        middle = edge_y[:-1].mean()
        lump = 0 if broken is None else broken[2] * np.stack([s.noise.at(np.cos(a) * 1.9 * u + shift + 9, np.sin(a) * 1.9 * u) + .5 * s.noise.at(np.cos(a) * 5 * u + 3, np.sin(a) * 5 * u + shift) for u in k[:, 0]]) * np.clip((1 - k) * 4, 0, 1)
        q = np.stack([rim[None, :, 0] * k, (edge_y * k + middle * (1 - k)) + lump, rim[None, :, 2] * k], -1)
        if broken is not None:
            q[..., 1] += broken[0] * 0
        v, m, t = lattice(q, True)
        if m[:, 1].sum() * look < 0:
            m, t = -m, t[:, ::-1]
        s.stone(v, m, t, tone * (1.10 if broken is not None else .92), np.clip(.82 + .3 * np.asarray(np.broadcast_to(lump, q.shape[:2])).reshape(-1), .5, 1), moss)


def torus_base(s, y, r, tint=CHALK * .92, moss=.45):
    """柱础：两道圆盘线脚夹一道凹槽。"""
    s.lathe("stone", (0, y, 0), [(0, .02), (0, r), (.045, r + .035), (.11, r + .035), (.155, r - .01), (.17, r - .075), (.215, r - .09), (.23, r - .06), (.265, r - .045), (.30, r - .065), (.32, r - .13), (.32, .02)], tint, 44, fine=2)


def ruined_column(s):
    """倒了半根的石柱：石脚、柱础、一截断柱，身后滚着两段石鼓。"""
    r = s.rng
    s.hewn((-.42, .27, -.74), (1.02, .55, 1.38), LIME * .95, r.normal(0, .02), chips=6)
    s.hewn((.70, .265, -.70), (1.30, .53, 1.36), LIME * 1.02, r.normal(0, .02), chips=6)
    s.hewn((-.09, .79, -.70), (1.62, .50, 1.56), LIME, r.normal(0, .02), chips=6, edge=.045)
    with s.sit((-.10, 0, -.70), yaw=r.random() * .4):
        torus_base(s, 1.03, .80)
        shaft(s, 1.34, 2.52, .625, .610, LIME)
        shaft(s, 2.53, 3.66, .610, .592, LIME * 1.03)
        shaft(s, 3.67, 4.42, .592, .582, LIME * .98, lean=(.40, -1.57 - r.uniform(-.3, .3), .13))
    # 身后两段：第一段斜倚着石脚，第二段滚到草里
    with s.sit((-.24, .98, .74), yaw=.30, x=np.radians(74), z=r.normal(0, .06)):
        shaft(s, -.62, .62, .60, .59, LIME * .96, lean=(.08, 1, .07), foot=(.10, 2, .06), moss=.6)
    with s.sit((.20, .585, 1.70), yaw=.32, z=np.radians(86), x=.05):
        shaft(s, -.50, .50, .575, .566, LIME * 1.02, lean=(.10, .5, .08), foot=(.05, 1, .05), moss=.6)
    for x, z, w, h, d, turn, tip in ((-1.32, -.58, .74, .54, .72, .3, .10), (-.72, -2.02, .64, .52, .60, .1, .05), (-1.36, .76, .48, .42, .50, .8, .2), (-1.50, .18, .40, .30, .34, .4, .1), (1.18, .28, .36, .30, .30, .2, .15), (.98, -1.84, .32, .26, .28, .9, .1), (-.14, -1.74, .62, .74, .46, .05, .04), (.60, -1.62, .22, .16, .20, .3, 0), (-1.40, -1.86, .22, .18, .20, .5, .1), (1.60, -.58, .20, .16, .18, .2, .1)):
        s.hewn((x, h * .42, z), (w, h, d), LIME * r.uniform(.88, 1.04), turn + r.normal(0, .2), (tip, r.normal(0, .10)), chips=7, edge=.03)
    side = np.array([-.82, .10, -.56])
    s.creep([(-1.00, .10, -1.30), (-.90, .62, -1.36), (-.72, 1.10, -1.22), (-.62, 1.60, -1.02), (-.70, 2.40, -.86), (-.66, 3.20, -1.00), (-.60, 3.9, -.94)], side, .21, 12)
    s.creep([(-1.05, .35, -.10), (-.92, .95, -.30), (-.80, 1.40, -.48), (-.72, 2.10, -.62), (-.70, 2.9, -.60)], (-1, .1, .1), .20, 11)
    s.creep([(.55, .55, -1.40), (.42, 1.06, -1.38), (.30, 1.45, -1.20)], (.3, .1, -1), .17, 9)
    s.tufts([(-1.75, 0, -.9), (-1.1, 0, -1.55), (0, 0, -1.55), (1.5, 0, -.1), (.9, 0, .9), (-1.0, 0, 1.5), (.95, 0, 1.6), (.3, 0, 2.38), (-.5, 0, 2.1), (1.45, 0, -1.4)], .22, .44)
    s.fern([(-1.15, 0, .35), (.88, 0, 1.30), (-.62, 0, 2.05)])


# ================================================================ 石台
def around(s, make):
    """masonry.py 的件按世界坐标攒；收进这一件的石料里。"""
    pile = masonry.Pile(s.id)
    make(pile, np.asarray(s.origin)[[0, 2]], float(s.origin[1]))
    s.rows.setdefault("stone", []).extend((v, t) for v, t, _ in pile.rows)


def ring_of(pile, centre, y0, y1, r0, r1, count, key, base, bevel=.045, moss=.40, start=0.0, gap=.009, spread=.09):
    """一圈弧形条石：y0..y1 高，r0..r1 宽。"""
    from shapely.affinity import translate
    rng = np.random.default_rng(masonry.seed(*key))
    a = start + (np.arange(count + 1) + np.r_[0, rng.uniform(-.09, .09, count - 1), 0]) / count * TAU
    for i in range(count):
        masonry.slabs(pile, translate(masonry.sector(r0, r1, a[i], a[i + 1], .22), *centre), y1, key + (i,), base=base, gap=gap, bevel=bevel, drop=y1 - y0, moss=moss, sink=.010, spread=spread)


def mortar(pile, centre, r0, r1, y0, y1, tint=LIME * .52):
    """弧形条石缝里的灰浆：一圈平顶加外沿，比石面低一指。"""
    a = np.arange(49) / 48 * TAU
    d = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
    c = np.array([centre[0], 0, centre[1]])
    p = np.stack([c + d * r0 + Y * y1, c + d * r1 + Y * y1, c + d * r1 + Y * y1, c + d * r1 + Y * y0])
    n = np.stack([0 * d + Y, 0 * d + Y, d, d])
    i = np.arange(48)
    t = np.concatenate([np.concatenate([np.stack([i + k, i + k + 49, i + k + 1], -1), np.stack([i + k + 1, i + k + 49, i + k + 50], -1)]) for k in (0, 98)])
    v = p.reshape(-1, 3)
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    t = np.where(((f * n.reshape(-1, 3)[t[:, 0]]).sum(1) < 0)[:, None], t[:, ::-1], t)
    pile.add(v, n.reshape(-1, 3), t, tint, .72, .5)


def inlay_star(pile, centre, y, r, key, turn, dark=SLATE, pale=CHALK):
    """石面里嵌的八角星：每个角一半白石一半青石。"""
    import shapely.geometry as sg
    from shapely.affinity import translate
    halves = []
    for i in range(8):
        a, reach = turn + i * TAU / 8, r if i % 2 == 0 else r * .66
        for e, base in ((-1, pale), (1, dark)):
            b = a + e * TAU / 16
            halves.append((sg.Polygon([(0, 0), (np.cos(a) * reach, np.sin(a) * reach), (np.cos(b) * r * .30, np.sin(b) * r * .30)]).buffer(0), base, (i, e)))
    for shape, base, tag in halves:
        masonry.slabs(pile, translate(shape, *centre), y, key + tag, base=base * .94, gap=.010, bevel=.012, drop=.030, moss=.10, sink=.004, spread=.06)
    import shapely
    return shapely.union_all([h[0] for h in halves]).buffer(.004)


def stone_platform(s):
    """三级圆台：压边石一圈一圈，台心嵌八角星，沿上三只小墩。"""
    from shapely.affinity import translate
    key = (s.id,)

    def build(pile, c, y):
        ring_of(pile, c, y - .05, y + .28, 1.95, 2.45, 17, key + ("a",), LIME * .94, start=.1, moss=.55)
        ring_of(pile, c, y + .20, y + .50, 1.70, 2.20, 15, key + ("b",), LIME, start=.3, moss=.45)
        ring_of(pile, c, y + .42, y + .80, 1.52, 2.00, 13, key + ("c",), CHALK * .92, start=.5, moss=.35, bevel=.055)
        star = inlay_star(pile, c, y + .775, 1.02, key + ("star",), .2 - s.prop["yaw"], CLAY * .92 if s.id.endswith("G1") else SLATE)
        for j, (r0, r1, n) in enumerate(((.30, .92, 8), (.92, 1.52, 12))):
            for i in range(n):
                a0, a1 = (i + .5 * j) / n * TAU + .2, (i + 1 + .5 * j) / n * TAU + .2
                piece = masonry.sector(r0, r1, a0, a1).difference(star)
                if not piece.is_empty and piece.area > .012:
                    masonry.slabs(pile, translate(piece, *c), y + .775, key + ("in", j, i), base=LIME * .98, gap=.009, bevel=.022, drop=.05, moss=.30, sink=.008)
        mortar(pile, c, .02, 1.60, y + .60, y + .748)
        for r1, y0, y1 in ((1.965, .42, .772), (2.165, .20, .472), (2.415, -.05, .252)):
            mortar(pile, c, 1.45, r1, y + y0, y + y1)
    around(s, build)
    for x, z in ((-.20, 1.90), (-1.75, -.65), (1.00, -1.50)):
        turn = np.arctan2(x, z)
        with s.sit((x * .985, 0, z * .985), yaw=turn):
            s.hewn((0, .845, 0), (.54, .11, .54), CHALK * .86, chips=2, edge=.022)
            s.hewn((0, 1.13, 0), (.46, .48, .46), CHALK * .98, chips=3)
            s.hewn((0, 1.405, 0), (.56, .085, .56), CLAY * .95, chips=3, edge=.024)
            s.hewn((0, 1.500, 0), (.42, .12, .42), CLAY * .86, chips=4, edge=.045)
            for k in range(4):
                a = k * TAU / 4
                look = np.array([np.sin(a), 0, np.cos(a)])
                side = np.array([np.cos(a), 0, -np.sin(a)])
                lozenge(s, look * .236 + Y * 1.13, side, Y, look, .115, .155, RUST * 1.25, GOLD * .75)
    s.creep([(-1.98, .28, -.95), (-1.98, .62, -.80), (-1.86, .96, -.88), (-1.60, 1.30, -.92)], (-.8, .3, -.4), .19, 11)
    s.creep([(1.35, .10, -2.05), (1.28, .55, -1.86), (1.26, .92, -1.72), (1.20, 1.38, -1.70)], (.4, .3, -1), .18, 11)
    s.creep([(-.55, .30, 2.22), (-.52, .62, 2.12), (-.44, .95, 2.05)], (-.2, .3, 1), .17, 10)
    a = np.linspace(0, TAU, 15)[:-1] + s.rng.normal(0, .12, 14)
    s.tufts(np.stack([np.cos(a) * 2.55, 0 * a, np.sin(a) * 2.55], -1), .20, .42)
    a = a[:5] * 1.3
    s.leaves(np.stack([np.cos(a) * 2.22, np.full(5, .31), np.sin(a) * 2.22], -1), Y, .42, "moss", "moss", 0, 1, .1)


def lozenge(s, at, side, up, look, w, h, tint, rim):
    """嵌在石面上的菱形：一圈铜边，里面一块漆石，正中一颗钉。"""
    at = np.asarray(at, float)
    c = np.array([(0, h), (w, 0), (0, -h), (-w, 0)])
    q = at + c[:, :1] * side + c[:, 1:] * up + look * .008
    s.add("fruit", q, np.tile(look, (4, 1)), np.array([[0, 1, 2], [0, 2, 3]]) if np.cross(q[1] - q[0], q[2] - q[0]) @ look > 0 else np.array([[0, 2, 1], [0, 3, 2]]), tint, None, .95)
    s.tube("brass", np.concatenate([q, q[:1]]) + look * .004, .011, rim, 4, .5, straight=True, ends=False)
    s.stud(at + look * .010, look, w * .16, rim * 1.2)


# ================================================================ 石碑
def swirl(s, at, side, up, look, r, turns, start, thick, tint, kind="stone", flip=1):
    """石面上浮起来的一道云卷。"""
    a = np.linspace(0, turns * TAU, int(turns * 11) + 1)
    q = r * (1 - .84 * a / a[-1])
    p = np.asarray(at, float) + (np.cos(start + a * flip) * q)[:, None] * side + (np.sin(start + a * flip) * q)[:, None] * up
    s.tube(kind, p, np.linspace(thick, thick * .55, len(p)), tint, 4, max(.03, r * .42), flat=1.0)


def bird(s, at, side, up, look, k, tint, kind="stone"):
    """一只展翅的水鸟：两道弯的翅，一点身子。"""
    at = np.asarray(at, float)
    for e in (-1, 1):
        s.tube(kind, [at + side * e * k * u + up * k * v for u, v in ((0, 0), (.30, .26), (.66, .30), (1.0, .10))], [.10 * k, .12 * k, .09 * k, .03 * k], tint, 5, .04)
    s.tube(kind, [at - up * .10 * k - side * .16 * k, at, at + side * .24 * k + up * .02 * k], [.05 * k, .12 * k, .04 * k], tint, 5, .04)


def glyphs(s, at, side, up, look, w, h, columns, rows, tint=np.array([.10, .075, .050])):
    """一列列刻痕：认不出是哪种字，只看得出是一行行刻上去的。"""
    at = np.asarray(at, float)
    cw, ch = w / columns, h / rows
    many, rows = rows, []
    for i in range(columns):
        for j in range(many - int(s.rng.integers(0, 3)) * (i == 0)):
            c = at + side * ((i + .5) * cw - w / 2) + up * (h / 2 - (j + .5) * ch)
            for _ in range(s.rng.integers(2, 5)):
                flat = s.rng.random() < .55
                long = s.rng.uniform(.35, .72) * (cw if flat else ch)
                off = side * s.rng.uniform(-.20, .20) * cw + up * s.rng.uniform(-.26, .26) * ch
                a, b = (side * long / 2, up * .007) if flat else (side * .007, up * long / 2)
                rows.append(c + off + look * .003 + np.stack([-a - b, a - b, a + b, -a + b]))
    v = np.concatenate(rows)
    i = np.arange(len(rows)) * 4
    t = np.concatenate([np.stack([i, i + 1, i + 2], -1), np.stack([i, i + 2, i + 3], -1)])
    if np.cross(v[1] - v[0], v[2] - v[0]) @ look < 0:
        t = t[:, ::-1]
    s.add("fruit", v, np.tile(look, (len(v), 1)), t, np.repeat(tint * s.rng.uniform(.8, 1.5, (len(rows), 1)), 4, 0))


def memorial_stele(s):
    """圆额石碑：两边壁柱，当中凹进去的碑心，正面是日出海面、归鸟成行，背面刻字、前头摆着供品。"""
    r = s.rng
    for x, w in ((-.43, .78), (.37, .80)):
        s.hewn((x, .165, -.09), (w - .012, .36, .82), LIME * r.uniform(.94, 1.0), r.normal(0, .01), chips=4, moss=.55)
    s.hewn((0, .45, -.185), (1.36, .20, .49), LIME, chips=4)
    s.hewn((0, .75, -.20), (1.32, .41, .41), CHALK * .90, chips=4)
    top = np.linspace(0, np.pi, 17)
    outer = np.concatenate([[(.50, .94)], np.stack([.50 * np.cos(top), 2.48 + .52 * np.sin(top)], -1), [(-.50, .94)]])
    inner = np.concatenate([[(.385, 1.03)], np.stack([.385 * np.cos(top), 2.47 + .40 * np.sin(top)], -1), [(-.385, 1.03)]])
    pale, back = CHALK * .97, LIME * .86
    stone = lambda q, look, tint, ao=1.0: skin(s, np.asarray(q, float), look, tint, ao)
    lift = lambda q, z: np.concatenate([q, np.full((len(q), 1), z)], 1)
    for z, deep, look in ((-.345, -.275, -Z), (-.015, -.085, Z)):
        stone([lift(outer, z), lift(inner, z)], look, pale)
        stone([lift(inner, z), lift(inner, deep)], np.array([0, 0, 0]), pale * .82, .8)
        c = np.array([0, 1.9])
        ringed = [lift(c + (np.concatenate([inner, inner[:1]]) - c) * k, deep + .006 * np.sin(k * 9)) for k in (1, .66, .33, .01)]
        stone(ringed, look, back, .92)
    away = np.concatenate([[(1., 0)], np.stack([np.cos(top), np.sin(top)], -1), [(-1., 0)]])
    stone([lift(outer, -.345), lift(outer, -.015)], np.stack([lift(away, 0)] * 2), pale, .95)
    for k in (-1, 1):                                        # 壁柱：三截，中间两道箍石
        for y0, y1, w, d in ((.94, 1.33, .205, .36), (1.41, 2.26, .195, .35), (2.34, 2.52, .205, .36)):
            s.hewn((k * .565, (y0 + y1) / 2, -.18), (w, y1 - y0, d), LIME * 1.02, chips=2, edge=.022)
        for y in (1.37, 2.30, 2.565):
            s.hewn((k * .565, y, -.18), (.245, .085, .40), CLAY * .92 if y > 2.5 else CHALK * .92, chips=2, edge=.020)
    # 正面浮雕：日、归鸟、远岛、三道浪
    look, side, z = -Z, X, -.282
    relief = CHALK * 1.04
    a = np.linspace(0, TAU, 25)
    s.tube("stone", np.stack([.150 * np.cos(a[:-1]), 2.40 + .150 * np.sin(a[:-1]), np.full(24, z)], -1), .016, relief, 6, .05, loop=True)
    for i in range(9):
        t = np.pi * (i + .5) / 9
        s.tube("stone", [(.185 * np.cos(t), 2.40 + .185 * np.sin(t), z), (.250 * np.cos(t), 2.40 + .250 * np.sin(t), z)], [.012, .006], relief, 5, .1)
    for x, y, k in ((-.17, 2.08, .10), (.02, 1.99, .125), (.20, 2.10, .085), (-.05, 2.19, .065)):
        bird(s, (x, y, z), side, Y, look, k, relief)
    for j in range(4):
        x = np.linspace(-.35, .35, 15)
        s.tube("stone", np.stack([x, 1.20 + j * .115 + .021 * np.sin(x * 19 + j * .45), np.full(15, z)], -1), .015, relief * (1 - .04 * j), 6, .05)
    for k in (-1, 1):
        swirl(s, (k * .20, 1.755, z), side * k, Y, look, .115, 1.6, 2.6, .017, relief)
        s.tube("stone", [(k * .30, 1.70, z), (k * .16, 1.632, z), (k * .02, 1.640, z)], [.010, .016, .008], relief, 5, .05)
    glyphs(s, (0, 1.74, -.082), -X, Y, Z, .58, 1.24, 5, 11)
    # 供台
    s.hewn((0, .865, .215), (.90, .085, .43), LIME * 1.02, chips=3, edge=.022)
    s.hewn((.02, .60, .28), (.16, .46, .16), LIME * .94, chips=3, edge=.022)
    s.lathe("fruit", (-.16, .905, .27), [(0, .02), (0, .065), (.018, .070), (.060, .135), (.088, .155), (.086, .142), (.050, .110), (.030, .02)], (.44, .165, .075), 22, fine=2)
    for i in range(3):
        s.crop(produce.apple, (0, 0, 0, 1.0), .046, i % 2, at=(-.16 + .055 * np.cos(i * 2.1), .985, .27 + .055 * np.sin(i * 2.1)))
    jug(s, .25, .905, .22, .30, TEAL * 1.6, IVORY, turn=.4)
    s.lathe("brass", (.06, .905, .34), [(0, .02), (0, .040), (.020, .050), (.032, .036), (.030, .012)], GOLD, 14, fine=2)
    s.tube("fruit", [(.06, .930, .34), (.06, 1.010, .34)], .017, IVORY, 9, .1)
    s.puff("glow", (.06, 1.042, .34), (.013, .032, .013), (1, 1, 1), rows=7, cols=8)
    s.fern([(-.80, .10, .28), (.86, .10, -.44), (.84, .10, .24)])
    s.tufts([(-.98, 0, -.50), (.98, 0, .30), (-.95, 0, .36), (.1, 0, .52), (1.0, 0, -.35)], .18, .36)
    s.creep([(.66, .30, -.42), (.62, .62, -.42), (.67, 1.0, -.36), (.66, 1.42, -.38)], (.3, .1, -1), .14, 10)


def skin(s, p, look, tint, ao=1.0, moss=.40, wrap=False):
    """石料的一张网格面。look 给大致朝外的方向；全零就按离这一件中心的方向定。"""
    v, m, t = lattice(p, wrap)
    want = np.broadcast_to(np.asarray(look, float), p.shape).reshape(-1, 3) if np.any(look) else (v.mean(0) - v)
    if (m * want).sum() < 0:
        m, t = -m, t[:, ::-1]
    s.stone(v, m, t, np.broadcast_to(np.asarray(tint, float), (len(v), 3)), np.broadcast_to(ao, len(v)), moss)


# ================================================================ 鸭像
def plumes(s, root, e, lean, tint=SAND * 1.02):
    """收着的翅膀：四排石羽像瓦一样叠着，越往后越长，最后一排的翅尖微微翘出去。"""
    skin_ = lambda a, h: .158 * np.sqrt(np.clip(1 - (h / .285) ** 2 - ((a - .02) / .50) ** 2, .02, 1))
    v, u = np.meshgrid(np.linspace(0, 1, 8), np.linspace(-1, 1, 6), indexing="ij")
    c, k = np.cos(lean), np.sin(lean)
    for row, (a0, long, wide, many, top) in enumerate(((.16, .56, .062, 4, .115), (.00, .40, .070, 5, .170), (-.17, .32, .070, 5, .185), (-.33, .27, .066, 4, .140))):
        for i in range(many):
            h0 = top - (i + .5 * (row % 2) * .6) * (2 * top) / (many - .6)
            a = a0 + long * v + .02 * s.rng.normal()
            h = h0 * (1 - .30 * v) + u * wide * np.sqrt(np.clip(1 - np.clip((v - .55) / .45, 0, 1) ** 2, .02, 1)) * (.72 + .28 * np.minimum(v * 4, 1)) + .05 * v ** 2 * (row == 0)
            x = skin_(a, h) + .012 + .030 * v - .010 * u ** 2 + .006 * (np.abs(u) < .15) + .05 * np.clip(v - .6, 0, 1) * (row == 0)
            y, z = h * c + a * k * -1, h * k + a * c
            p = root + np.stack([e * x, y, z], -1)
            m, n, t = lattice(p)
            if n[:, 0].sum() * e < 0:
                n, t = -n, t[:, ::-1]
            s.stone(m, n, t, tint * np.exp(s.rng.normal(0, .05)) * (1 + .06 * v.reshape(-1)[:, None]), np.clip(.58 + .42 * np.minimum(v * 2.2, 1) * (1 - .35 * np.abs(u) ** 3), 0, 1).reshape(-1), .30)
            edge = np.concatenate([p[:, 0], p[-1, 1:-1], p[::-1, -1]])     # 羽片的厚边
            under = edge - np.array([e * .030, 0, 0])
            s.face("stone", np.stack([edge, under]), tint * .86, None, .7, out=np.stack([unit(edge - p.reshape(-1, 3).mean(0))] * 2))


def duck_statue(s):
    """市集里的石鸭：蹲在四方石座上，翅膀收着、尾巴翘着，不知谁给它围了条红围巾。"""
    s.hewn((0, .10, -.10), (1.26, .22, 1.26), LIME * .95, chips=5, moss=.55)
    s.hewn((0, .43, -.10), (1.06, .46, 1.06), LIME * 1.02, chips=3)
    s.hewn((0, .765, -.10), (1.22, .21, 1.22), CHALK * .92, chips=5)
    for k in range(4):                                       # 四面凹板里各一道云卷
        a = k * TAU / 4
        look, side = np.array([np.sin(a), 0, np.cos(a)]), np.array([np.cos(a), 0, -np.sin(a)])
        at = np.array([0, .43, -.10]) + look * .533
        for u, v, w, h in ((0, .165, .84, .035), (0, -.165, .84, .035), (.40, 0, .035, .30), (-.40, 0, .035, .30)):
            s.plank(at + side * u + Y * v, (w, h, .035), kind="stone", tint=CHALK * .95, axes=np.stack([side, Y, look]), warp=.002)
        for e in (-1, 1):
            swirl(s, at + side * e * .175 + Y * .010, side * e, Y, look, .095, 1.5, 2.5, .017, CHALK)
        s.tube("stone", [at - side * .30 - Y * .10, at - Y * .075, at + side * .30 - Y * .10], [.008, .016, .008], CHALK, 5, .06)

    def body(p):
        lean = np.radians(9)
        c, k = np.cos(lean), np.sin(lean)
        axes = np.array([[1, 0, 0], [0, c, k], [0, -k, c]])
        d = egg(p, (0, 1.50, .04), (.465, .455, .66), axes)
        d = melt(d, egg(p, (0, 1.55, -.32), (.365, .39, .33)), .16)
        d = melt(d, capsule(p, (0, 1.62, -.36), (0, 2.10, -.37), .27, .205), .14)
        d = melt(d, egg(p, (0, 2.31, -.37), (.272, .275, .295)), .07)
        d = melt(d, capsule(p, (0, 1.58, .52), (0, 1.90, .83), .19, .045), .13)
        for e in (-1, 1):
            q = p - np.array([e * .45, 1.60, .02])
            t = np.radians(-13)
            along, high = q[..., 2] * np.cos(t) + q[..., 1] * np.sin(t), -q[..., 2] * np.sin(t) + q[..., 1] * np.cos(t)
            wing = np.stack([q[..., 0], high, along], -1)
            d = melt(d, egg(wing, (0, 0, .02), (.150, .265, .47)), .05)
        bill = np.minimum(egg(p, (0, 2.225 + 0, -.70), (.150, .046, .225)), egg(p, (0, 2.165, -.665), (.118, .034, .165)))
        bill = melt(bill, egg(p, (0, 2.265, -.60), (.085, .060, .11)), .05)
        d = melt(d, bill, .028)
        for e in (-1, 1):                                    # 眼窝、脚
            d = -melt(-d, np.linalg.norm(p - np.array([e * .262, 2.375, -.485]), axis=-1) - .046, .02)
            foot = p - np.array([e * .205, .905, -.17])
            web = np.maximum(egg(foot, (0, 0, 0), (.165, .085, .235)), foot[..., 1] - .055 + .030 * np.abs(np.sin(np.arctan2(foot[..., 0], -(foot[..., 2] - .26)) * 9)))
            d = np.minimum(d, web)
            d = melt(d, capsule(p, (e * .19, .93, -.06), (e * .20, 1.22, -.02), .058, .10), .05)
        return np.maximum(d, .868 - p[..., 1])
    p, n, t, ao = cast(body, (-.75, .84, -1.0), (.75, 2.66, 1.02), .036)
    s.stone(p, n, t, SAND * .98, np.clip(ao, .3, 1), .42)
    for e in (-1, 1):
        plumes(s, np.array([e * .45, 1.60, .02]), e, np.radians(-13))
    for e in (-1, 1):
        s.puff("fruit", (e * .238, 2.376, -.488), (.032, .035, .035), (.020, .018, .016), rows=8, cols=12)
    # 围巾：绕一圈，前头打个结，两条尾巴
    a = np.linspace(0, TAU, 23)[:-1]
    red = CORAL * .92
    s.tube("cloth", np.stack([.255 * np.cos(a), 1.965 + .030 * np.sin(a) + .012 * np.sin(a * 5), -.368 + .262 * np.sin(a)], -1), .062, cloth(red), 9, .05, loop=True, flat=1.25, up=Y)
    s.tube("cloth", np.stack([.262 * np.cos(a), 1.905 + .035 * np.sin(a + .3), -.365 + .272 * np.sin(a)], -1), .050, cloth(red, .90), 8, .06, loop=True, flat=1.2, up=Y)
    s.puff("cloth", (.12, 1.925, -.635), (.062, .066, .050), cloth(red, 1.05), rows=8, cols=14, bump=.08)
    for x, long, lean in ((.09, .46, -.05), (.17, .38, .07)):
        v, u = np.meshgrid(np.linspace(0, 1, 11), np.linspace(-1, 1, 6), indexing="ij")
        bulge = -.655 - .030 * np.sin(v * 3) - .025 * np.sin(np.pi * np.clip(v * 1.3, 0, 1))
        q = np.stack([x + lean * v + u * (.045 + .030 * v), 1.90 - long * v, bulge - .010 * np.cos(u * 4 + v * 7)], -1)
        stripe = ((v > .78) & (v < .90))[..., None]
        s.sheet(q, np.where(stripe, cloth(IVORY), cloth(red)), .014, up=-Z)
    # 座前的几样小供品
    for x, z, k in ((-.34, -.56, 0), (-.26, -.60, 1)):
        s.crop(produce.apple, (0, 0, 0, 1.0), .050, k, at=(x, .915, z))
    s.lathe("brass", (.40, .87, -.56), [(0, .02), (0, .042), (.022, .052), (.036, .038), (.032, .012)], GOLD, 14, fine=2)
    s.puff("glow", (.40, .945, -.56), (.015, .036, .015), (1, 1, 1), rows=7, cols=8)
    s.creep([(-.66, .05, .30), (-.60, .40, .34), (-.60, .78, .30), (-.58, .90, .10)], (-1, .2, .2), .15, 11)
    s.tufts([(-.74, 0, -.55), (.76, 0, -.3), (.70, 0, .5), (-.35, 0, .66), (.15, 0, -.82)], .18, .36)
    s.leaves([(.44, .885, .34), (-.42, .885, .30)], Y, .30, "moss", "moss", 0, 1, .1)


# ================================================================ 符文石
SIGNS = [                                                    # 一枚枚刻纹：折线都画在 -1..1 的格子里
    [[(np.cos(t) * .62 * (1 - k / 26), np.sin(t) * .62 * (1 - k / 26)) for k, t in enumerate(np.linspace(0, 1.7 * TAU, 23))], [(.62, 0), (.95, .10), (.95, .75)]],
    [[(-.8, -.5), (0, .8), (.8, -.5)], [(-.45, -.8), (0, -.05), (.45, -.8)]],
    [[(np.cos(t) * .55, np.sin(t) * .55) for t in np.linspace(0, TAU, 15)], [(-.95, 0), (-.7, 0)], [(.7, 0), (.95, 0)], [(0, .7), (0, .95)], [(0, -.95), (0, -.7)]],
    [[(x, .42 + .20 * np.sin(x * 6)) for x in np.linspace(-.9, .9, 13)], [(x, -.05 + .20 * np.sin(x * 6)) for x in np.linspace(-.9, .9, 13)], [(x, -.52 + .20 * np.sin(x * 6)) for x in np.linspace(-.9, .9, 13)]],
    [[(0, -.95), (0, .85)], [(-.6, .25), (0, .85), (.6, .25)], [(-.45, -.35), (.45, -.35)]],
    [[(-.75, .75), (.75, .75), (-.75, -.75), (.75, -.75)], [(-.35, 0), (.35, 0)]],
]


def cast_onto(v, t, at, d):
    """从 at 沿 d 射向三角网，返回打到的点（没打到是 nan）和那里的法线。"""
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
    e1, e2 = b - a, c - a
    h = np.cross(d, e2)
    det = (e1 * h).sum(1)
    det = np.where(np.abs(det) < 1e-12, 1e-12, det)
    out, nor = np.full(at.shape, np.nan), np.zeros(at.shape)
    for i, o in enumerate(at):
        w = o - a
        u = (w * h).sum(1) / det
        q = np.cross(w, e1)
        k = (q @ d) / det
        f = (e2 * q).sum(1) / det
        ok = (u >= -1e-6) & (k >= -1e-6) & (u + k <= 1 + 1e-6) & (f > 0)
        if ok.any():
            j = np.nonzero(ok)[0][f[ok].argmin()]
            out[i] = o + d * f[j]
            nor[i] = unit(np.cross(e1[j], e2[j]))
    return out, nor


def runes(s, rock, at, look, up, size, step, count, first, tint=AZURE, glow=.85):
    """一竖列符文贴在岩面上：先画在面前的平面里，再沿 -look 打到石头上。"""
    v, t = rock
    look = unit(np.asarray(look, float))
    side = unit(np.cross(np.asarray(up, float), look))
    high = np.cross(look, side)
    way, start = s.way(look), s.to(np.asarray(at, float))
    for j in range(count):
        for line in SIGNS[(first + j) % len(SIGNS)]:
            q = np.asarray(line, float) * size
            q = np.concatenate([np.linspace(a, b, max(2, int(np.linalg.norm(b - a) / .045) + 1))[:-1] for a, b in zip(q[:-1], q[1:])] + [q[-1:]])
            world = start + (q[:, :1] * s.way(side) + (q[:, 1:] - j * step) * s.way(high)) * s.k
            hit, n = cast_onto(v["p"].astype(float), t, world + way * 1.2, -way)
            good = ~np.isnan(hit[:, 0])
            if good.sum() < 2:
                continue
            hit, n = hit[good], n[good]
            n = np.where((n @ way)[:, None] < 0, -n, n)
            d = unit(np.gradient(hit, axis=0))
            w = unit(np.cross(d, n)) * .022 * s.k
            p = np.stack([hit - w + n * .010, hit + n * .020, hit + w + n * .010], 1)
            m = np.repeat(n, 3, 0)
            r, c = p.shape[:2]
            i, k = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing="ij")
            a = (i * c + k).reshape(-1)
            tri = np.concatenate([np.stack([a, a + 1, a + c], -1), np.stack([a + 1, a + c + 1, a + c], -1)])
            f = p.reshape(-1, 3)
            if (np.cross(f[tri[:, 1]] - f[tri[:, 0]], f[tri[:, 2]] - f[tri[:, 0]]) * m[tri[:, 0]]).sum() < 0:
                tri = tri[:, ::-1]
            color = np.concatenate([np.clip(np.broadcast_to(np.asarray(tint, float) / 2, (len(f), 3)), 0, 1), np.full((len(f), 1), glow)], 1)
            s.rows.setdefault("crystal", []).append((geo.pack(f, m, color, np.zeros((len(f), 2)), np.ones(len(f))), tri))


def rune_stone(s):
    """独石：两面刻着发青光的符文，脚下抱着一圈碎石。"""
    r = s.rng
    ring = lambda y, x0, x1, z0, z1, n=9: [(np.interp(np.cos(a), [-1, 1], [x0, x1]), y, np.interp(np.sin(a), [-1, 1], [z0, z1])) for a in np.arange(n) / n * TAU + y]
    low = ring(-.10, -.80, .70, -.70, .80) + ring(1.1, -.76, .62, -.66, .70) + ring(2.1, -.66, .48, -.60, .52)
    s.rock(low + ring(2.3, -.62, .42, -.42, .48) + ring(3.0, -.48, .34, -.26, .34) + ring(3.40, -.30, .20, -.12, .20, 5), "stone", 4)
    rock = s.rows["land"][-1]
    first = int(r.integers(0, 6))
    runes(s, rock, (-.08, 2.98, .02), -X, Y, .150, .43, 6, first)
    runes(s, rock, (-.10, 1.95, 0), -Z, Y, .165, .46, 3, first + 3)
    runes(s, rock, (.02, 2.55, .05), Z, Y, .150, .46, 4, first + 1)
    a = np.arange(8) * TAU / 8 + r.random()
    for i, t in enumerate(a):
        k = r.uniform(.20, .36)
        s.boulder((-.05 + np.cos(t) * (.80 + .05 * (i % 2)), .02, .05 + np.sin(t) * (.82 + .05 * (i % 2))), (k * 1.05, k * r.uniform(.8, 1.7), k * .9), r.random() * 3, "foot", 2)
    s.creep([(.55, .10, -.62), (.50, .60, -.56), (.42, 1.20, -.52), (.40, 1.70, -.46)], (.4, .2, -1), .17, 11)
    s.tufts(np.stack([np.cos(a[::2]) * 1.02, 0 * a[::2], np.sin(a[::2]) * 1.04], -1), .20, .42)
    s.fern([(-.92, 0, -.70), (.80, 0, .80)])
    s.leaves([(-.55, .52, .74), (.62, .48, .50), (-.70, .36, -.45)], Y, .36, "moss", "moss", 0, 1, .1)


# ================================================================ 崖边小浮岛上的大菌子
def mushroom_cluster(s):
    """一丛一人多高的大菌子：一朵当家，几朵陪着，脚下苔石、蕨和才冒头的小菌。盖面的褶、老斑和夜里的透光跟林子里的小菌子同一套（dressing.cap）。"""
    r = s.rng

    def grow(x, y, z, tall, wide, lean=None, tilt=None):
        foot, out = s.to((x, y, z)), None if lean is None else s.way((lean[0], 0, lean[1]))[[0, 2]] * s.k
        sides = 46 if wide > .8 else 34 if wide > .45 else 22 if wide > .2 else 12
        s.rows.setdefault("caps", []).extend(dressing.cap(r, foot, wide * s.k, tall * s.k, dressing.EMBER, sides, tilt, out))
    for x, z, tall, wide, lean in ((.12, .22, 3.62, 1.16, (.12, .10)), (.80, -.46, 2.55, .90, (.24, -.20)), (-.80, .74, 2.30, .76, (-.26, .20)),
                                   (-.74, -.30, 1.62, .52, (-.26, -.04)), (-.10, -.92, 1.14, .36, (.02, -.14)), (1.26, .72, .92, .34, (.12, .08))):
        way = s.way((lean[0], 0, lean[1]))
        grow(x, .30, z, tall, wide * r.uniform(.95, 1.04), np.array(lean) + r.normal(0, .02, 2), float(np.arctan2(way[2], way[0])))
    for a, q in zip(r.uniform(0, TAU, 12), r.uniform(.70, 1.50, 12)):      # 刚顶出土的小朵
        k = r.uniform(.07, .19)
        grow(np.cos(a) * q, .20, np.sin(a) * q, k * r.uniform(1.9, 3.0), k)
    stones = [(np.cos(a) * q, np.sin(a) * q, k) for a, q, k in zip(np.linspace(0, TAU, 10)[:-1] + r.normal(0, .12, 9), r.uniform(1.18, 1.48, 9), r.uniform(.30, .52, 9))]
    for i, (x, z, k) in enumerate(stones):
        s.boulder((x, k * .22, z), (k * r.uniform(.95, 1.35), k * r.uniform(.70, .95), k * r.uniform(.85, 1.15)), r.uniform(0, 3), "foot%d" % i, 2)
    s.boulder((.02, .02, .10), (1.18, .40, 1.12), 0, "mound", 3)
    a = r.uniform(0, TAU, 90)
    q = np.sqrt(r.uniform(.02, 1, 90)) * 1.30
    s.leaves(np.stack([np.cos(a) * q, .40 - .16 * q * q + .05, np.sin(a) * q], -1), Y, .46, "moss", "moss", 0, 1, .1)
    s.tufts([(np.cos(t) * k, .02, np.sin(t) * k) for t, k in zip(r.uniform(0, TAU, 11), r.uniform(1.2, 1.75, 11))], .20, .44)
    s.fern([(np.cos(t) * k, .10, np.sin(t) * k) for t, k in zip(np.linspace(.3, 6.0, 6) + r.normal(0, .2, 6), r.uniform(1.15, 1.60, 6))])


# ================================================================ 镜水寺亭柱
def pavilion_pillar(s):
    """八角石柱：两级石脚、一圈陶砖、束腰线脚，柱身八面开龛，上头一圈陶砖齿、一块八角盖板。"""
    from wares import facets
    turns = facets(8, .035, np.pi / 8)
    clay = np.array([1.16, .52, .28])

    def ring(rows, tint, moss=.4):
        """一圈八角石作。"""
        s.lathe("stone", (0, 0, 0), rows, tint, turns=turns, fine=1, sharp=12, ao=lambda h, a: .80 + .20 * np.clip(h / .5, 0, 1))
    ring([(-.04, .02), (-.04, .985), (.33, .985), (.385, .940), (.385, .02)], LIME * .96)
    ring([(.385, .02), (.385, .860), (.475, .860), (.515, .815), (.515, .02)], CHALK * .94)
    ring([(.515, .02), (.515, .770), (.790, .755), (.815, .725), (.815, .02)], clay * .95)
    ring([(.815, .02), (.815, .690), (.850, .725), (.915, .725), (.955, .680), (.985, .600), (1.045, .585), (1.075, .555), (1.075, .02)], CHALK)
    ring([(1.075, .02), (1.075, .540), (3.420, .518), (3.420, .02)], CHALK * 1.03)
    ring([(3.420, .02), (3.420, .560), (3.455, .600), (3.530, .600), (3.570, .555), (3.625, .550), (3.720, .610), (3.830, .725), (3.860, .735), (3.860, .02)], CHALK)
    ring([(3.860, .02), (3.860, .690), (4.075, .720), (4.075, .02)], clay * .72)
    ring([(4.075, .02), (4.075, .850), (4.115, .900), (4.270, .915), (4.315, .880), (4.315, .02)], CHALK * .98)
    ring([(4.315, .02), (4.315, .840), (4.480, .840), (4.500, .815), (4.500, .02)], LIME)
    for i in range(24):                                      # 陶砖齿
        a = (i + .5) / 24 * TAU
        look = np.array([np.cos(a), 0, np.sin(a)])
        k = .735 * np.cos(np.pi / 8) / np.cos((a - np.pi / 8 * 0) % (TAU / 8) - np.pi / 8)
        s.plank(look * (k + .030) + Y * 3.968, (.105, .150, .110), kind="stone", tint=clay * s.rng.uniform(.92, 1.10), axes=np.stack([np.cross(Y, look), Y, look]), warp=.002)
    flat = np.cos(np.pi / 8)
    for i in range(8):                                       # 每面一座尖拱小龛，正四面龛里一枝莲，斜四面三道水纹
        a = i * TAU / 8
        look = np.array([np.cos(a), 0, np.sin(a)])
        side = np.cross(Y, look)
        deep = lambda y: look * ((.540 + (.518 - .540) * (y - 1.075) / 2.345) * flat + .004)
        spot = lambda u, y: deep(y) + side * u + Y * y
        w = .150
        arch = [(-w, 1.30), (-w, 2.86)] + [(-w + (1 - np.cos(t)) * w * 2 * .5, 2.86 + np.sin(t) * .26) for t in np.linspace(.25, np.pi / 2, 5)]
        arch = arch + [(-u, y) for u, y in arch[::-1][1:]]
        s.tube("stone", [spot(u, y) for u, y in arch] + [spot(-w, 1.30)], .017, CHALK * 1.08, 5, .12, straight=True)
        s.face("stone", np.array([[spot(-w, y), spot(w, y)] for y in (1.31, 1.9, 2.5, 2.90)]) + look * -.0015, CHALK * .70, None, .62, out=look)
        if i % 2 == 0:
            s.tube("stone", [spot(0, 1.42), spot(.018, 1.75), spot(-.012, 2.10), spot(0, 2.30)], .013, CHALK * 1.05, 5, .1)
            for k in range(5):                               # 莲瓣
                t = (k - 2) * .52
                d = side * np.sin(t) + Y * np.cos(t)
                s.puff("stone", spot(0, 2.30) + d * .080 + look * .006, (.030, .085, .016), CHALK * 1.12, rows=5, cols=8, ao=1.0) if k == 2 else petal(s, spot(0, 2.30) + look * .006, d, look, .155, .040, CHALK * 1.12)
            for f in (-1, 1):
                petal(s, spot(0, 1.62) + look * .004, side * f * .8 + Y * .6, look, .150, .046, CHALK * 1.05)
            for y in (2.62, 2.74):
                q = np.linspace(-w * .72, w * .72, 9)
                s.tube("stone", [spot(u, y + .016 * np.sin(u * 38)) for u in q], .009, CHALK * 1.05, 4, .04)
        else:
            for j in range(7):
                q = np.linspace(-w * .78, w * .78, 11)
                s.tube("stone", [spot(u, 1.52 + j * .19 + .022 * np.sin(u * 32 + j * 1.5)) for u in q], .010, CHALK * 1.04, 4, .04)
    a = s.rng.uniform(-2.4, -.6)                             # 一侧爬着藤
    line = [(a, .05, .99), (a + .05, .40, .97), (a + .14, .62, .82), (a + .08, .98, .72), (a - .08, 1.4, .565), (a + .10, 1.9, .560), (a + .02, 2.4, .555), (a + .16, 2.9, .552)][:s.rng.integers(5, 9)]
    pts = np.array([(np.cos(t) * k, y, np.sin(t) * k) for t, y, k in line])
    s.creep(pts, unit(pts * [1, 0, 1]), .19, 11)
    b = a + s.rng.uniform(1.6, 2.6)
    pts = np.array([(np.cos(t) * k, y, np.sin(t) * k) for t, y, k in ((b, .05, .99), (b - .08, .42, .95), (b + .05, .64, .80), (b, .95, .73))])
    s.creep(pts, unit(pts * [1, 0, 1]), .17, 10)
    s.tufts([(np.cos(t) * 1.06, 0, np.sin(t) * 1.06) for t in s.rng.uniform(0, TAU, 5)], .12, .26)


def petal(s, at, along, look, long, wide, tint):
    """浮雕的一片瓣：贴着面、中脊鼓、两头尖。"""
    along = unit(along)
    side = np.cross(look, along)
    t = np.linspace(0, 1, 7)
    half = wide * np.sin(np.pi * t ** .8)
    p = np.stack([np.stack([at + along * long * q - side * h, at + along * long * q + look * (.020 * np.sin(np.pi * q) + .002), at + along * long * q + side * h]) for q, h in zip(t, half)])
    s.face("stone", p, tint, None, 1.0, out=look)


MODELS = dict(GlowCrystal=glow_crystal, CrystalCluster=crystal_cluster, RuinedColumn=ruined_column, StonePlatform=stone_platform, MemorialStele=memorial_stele, DuckStatue=duck_statue, RuneStone=rune_stone, MushroomCluster=mushroom_cluster, PavilionPillar=pavilion_pillar)
