"""万间十二位头目的衣服、帽子和随身件，照图鉴立绘建。由 myriad_gear.py 一起写出 .geom，进同一个装备包。

衣服以 ArmorSocket 为原点、帽子以 HelmatSocket 为原点，单位米，+Z 朝脸，+X 是角色右手边。
官方鸭身没有肩膀，翅膀从身侧长出来：衣服两侧留翼孔，袖子只做盖住翼根的一截，抬手时不穿出来。
"""
from math import cos, sin, pi, tau

import numpy as np

import moonwatch_art4_shapes as S
from moonwatch_art4_nature import linear
from myriad_machine import box, lathe, LACQUER, PAPER
from myriad_gear import (BRASS, HONEY, COPPER, PATINA, WOOD, EDGE, WALNUT, CORD, HEMP, LEATHER, IRON,
                         MOVE, TUBE, ROD, W, pin, hoop, circle, panel, orbit)

CLOTH = S.FABRIC
NAVY, TEAL, GREEN, PINE, PLUM, RUST = '3a4468', '2f666b', '5c7c50', '2f4a38', '5d2c50', '94472f'
CREAM, OCHRE, BONE, SCARLET, SOOT = 'dccaa2', 'bb8436', 'f7eedd', 'ad3126', '2b2629'

# 身体外廓：高度（相对 ArmorSocket）、左右半宽、前后半厚、前后中心。取自官方鸭身烘出来的网格，衣服贴着它往外让。
BODY = [(-.34, .273, .222, .005), (-.26, .285, .264, -.007), (-.18, .284, .276, .001), (-.10, .282, .276, .007), (-.02, .266, .265, .018),
        (.06, .248, .251, .027), (.14, .240, .244, .031), (.22, .240, .239, .033), (.30, .241, .236, .035)]


def girth(y, out=0.):
    ys = [r[0] for r in BODY]
    return [float(np.interp(y, ys, [r[k] for r in BODY])) + (out if k < 3 else 0) for k in (1, 2, 3)]


def on(y, angle, out=0., wave=0., folds=9):
    """衣服表面上的一点。angle 0 朝前，正数往角色右手边转。"""
    a, b, z = girth(y, out + wave * cos(folds * angle))
    return a * sin(angle), y, b * cos(angle) + z


def shell(rows, color, slots=True, n=54, folds=9, seam=None):
    """一层布。rows 从领口到下摆：(高度, 离身, 褶深, 明暗)。翼孔直接裁开，不留贴着翅膀的布。"""
    turns = np.linspace(0, tau, n + 1)[:-1]
    grid = [[on(y, t, out, wave, folds) for t in turns] for y, out, wave, _ in rows]
    v, tri = W.skin(np.array(grid, dtype=float), True, True)
    shade = np.array([[g * (1 + (.16 if w else .0) * cos(folds * t)) for t in turns] for _, _, w, g in rows]).ravel()
    if slots:
        def depth(p): return np.hypot((p[:, 1] - .025) / .118, (p[:, 2] - .03) / .116)
        side = np.abs(v[tri].mean(1)[:, 0]) > .172
        k = depth(v)
        tri = tri[~(side & (k[tri] < 1).all(1))]
        near = (np.abs(v[:, 0]) > .172) & (k < 1) & (k > .2)
        v = v.copy()
        v[near, 1] = .025 + (v[near, 1] - .025) / k[near]
        v[near, 2] = .03 + (v[near, 2] - .03) / k[near]
        size = np.linalg.norm(np.cross(v[tri[:, 1]] - v[tri[:, 0]], v[tri[:, 2]] - v[tri[:, 0]]), axis=1)
        tri = tri[size > 1e-6]
    return W.crease(v, tri, shade[:, None] * linear(color), CLOTH, 60)


def rim(y, out, thick, color, wave=0., folds=9, n=48, kind=CLOTH):
    return TUBE([on(y, t, out, wave, folds) for t in np.linspace(0, tau, n + 1)[:-1]], thick, color, kind, 6, True)


def holes(color, thick=.013):
    """翼孔滚边。"""
    return [TUBE([(s * (girth(.025 + .12 * sin(t), .029)[0] * .955 + .006), .025 + .12 * sin(t), .03 + .118 * cos(t))
                  for t in np.linspace(0, tau, 21)[:-1]], thick, color, CLOTH, 6, True) for s in (-1, 1)]


def sleeves(color, trim, length=.13, flare=.085):
    """盖住翼根的短袖，前后两头收尖并进衣身，外沿一圈滚边。"""
    parts = []
    turns = np.linspace(.62, 2.52, 19)
    for s in (-1, 1):
        rows = []
        for k, drop, lift in [(0, 0, .004), (.10, .10, .010), (.55, .42, .010), (1, 1, 0), (.97, .99, -.012), (.5, .38, -.012)]:
            row = []
            for i, t in enumerate(turns):
                w = sin(pi * i / (len(turns) - 1)) ** .6
                r = .250 + .024 + lift * w + flare * k * w
                row.append((sin(t) * r, .172 - length * drop * w, cos(t) * r))
            rows.append(row)
        cap = S.join([panel(rows, color, CLOTH, [.95, 1.05, 1.1, .95, .5, .38], False), TUBE(rows[3][1:-1], .011, trim, CLOTH, 6)])
        parts.append(MOVE(cap, (0, 0, .031), scale=(s, 1, 1)))
    return parts


def frog(y, out, color, span=.066, angle=0.):
    """一副盘扣：两边扣袢，中间扣结。"""
    parts = []
    for s in (-1, 1):
        loop = [on(y + h, angle + s * a / .27, out + .006) for a, h in
                [(0, 0), (span * .5, .011), (span * .86, .014), (span, .003), (span * .82, -.010), (span * .5, -.007), (.012, 0)]]
        parts.append(TUBE(loop, .0062, color, CLOTH, 5))
    x, yy, z = on(y, angle, out + .010)
    parts.append(MOVE(lathe([(0, -.012), (.013, -.009), (.016, 0), (.013, .009), (0, .012)], 8, color, CLOTH), (x, yy, z)))
    return parts


def edge(points, thick, color, out):
    """贴着衣面走的一条滚边。points 是 (高度, 角度)。"""
    dense = []
    for (y0, a0), (y1, a1) in zip(points, points[1:]):
        for t in np.linspace(0, 1, 6)[:-1]: dense.append((y0 + (y1 - y0) * t, a0 + (a1 - a0) * t))
    dense.append(points[-1])
    return TUBE([on(y, a, out(y) if callable(out) else out) for y, a in dense], thick, color, CLOTH, 6)


def collar(color, trim, high=.052, out=.034):
    rows = [(.150, out), (.196, out - .002), (.196 + high * .6, out - .006), (.196 + high, out - .004), (.196 + high, out - .018), (.17, out - .016)]
    turns = np.linspace(.13, tau - .13, 41)
    grid = [[on(y, t, o) for t in turns] for y, o in rows]
    v, tri = W.skin(np.array(grid, dtype=float), False, True)
    gain = np.repeat([.8, 1.0, 1.08, 1.12, .6, .4], len(turns))
    return [W.crease(v, tri, gain[:, None] * linear(color), CLOTH, 55),
            TUBE([on(.196 + high, t, out - .011) for t in turns], .0085, trim, CLOTH, 5),
            TUBE([on(y, turns[0], o + .002) for y, o in rows[:4]], .008, trim, CLOTH, 5),
            TUBE([on(y, turns[-1], o + .002) for y, o in rows[:4]], .008, trim, CLOTH, 5)]


def garment(color, trim, hem, flare=.05, folds=9, wave=.012, sleeve=True, length=.13, neck=None, thick=.012, n=54):
    """立领短褂或长衫的底子。hem 是下摆高度，flare 是下摆外张。"""
    span = .17 - hem
    ys = [.176, .13, .06, -.02] + [y for y in (-.10, -.18, -.26) if y > hem + .035] + [hem]
    rows = []
    for y in ys:
        k = max(0., (.06 - y) / (.06 - hem))
        rows.append((y, .024 + flare * k ** 1.5, wave * max(0., k - .25) / .75, 1.05 - .12 * k))
    inner = rows[-1]
    rows += [(hem - .003, inner[1] - .012, inner[2], .42), (hem + .05, inner[1] - .02, inner[2] * .6, .30)]
    parts = [shell(rows, color, folds=folds, n=n), rim(hem, inner[1] - .003, thick, trim, inner[2], folds)]
    parts += holes(trim) + collar(neck or color, trim)
    if sleeve: parts += sleeves(color, trim, length)
    out = lambda y: .029 + flare * max(0., (.06 - y) / (.06 - hem)) ** 1.5
    return parts, out


def sash(color, cut, y=-.115, high=.052, knot=-.55, tails=((-.16, .03), (-.13, -.05))):
    """布腰带，带结和两条垂头。cut 是衣面离身的距离，腰带压在它外面。"""
    out = cut(y) + .016
    turns = np.linspace(0, tau, 41)[:-1]
    rows = [(y - high / 2, out - .012), (y - high / 2 + .008, out), (y, out + .006), (y + high / 2 - .008, out), (y + high / 2, out - .012)]
    grid = [[on(h + .004 * sin(5 * t + h * 60), t, o) for t in turns] for h, o in rows]
    v, tri = W.skin(np.array(grid, dtype=float), True, False)
    gain = np.repeat([.5, .92, 1.1, 1.0, .55], len(turns))
    parts = [W.crease(v, tri, gain[:, None] * linear(color), CLOTH, 60)]
    x, yy, z = on(y, knot, out + .022)
    parts.append(MOVE(S.ball(1, CLOTH, .9), (x, yy, z), scale=(.034, .03, .024), yaw=knot, tint=None))
    parts[-1] = parts[-1]._replace(tint=np.repeat(linear(color)[None] * 1.06, len(parts[-1].pos), 0))
    for drop, lean in tails:
        path = [on(y + drop * t, knot + lean * 4 * t, max(out, cut(max(y + drop * t, -.17)) + .012) + .010 + .012 * sin(3 * t)) for t in np.linspace(0, 1, 6)]
        wide = np.linspace(.016, .030, 6)
        across = np.array([cos(knot), 0, -sin(knot)])
        rowsp = [[tuple(np.array(p) - across * w), tuple(np.array(p) + across * w)] for p, w in zip(path, wide)]
        parts += two(rowsp, color, [.8, 1.0, 1.05, 1.0, .95, 1.1], .6)
    return parts


def strap(points, wide, color, out=.03):
    """斜挎的皮带，贴身走一条扁带。points 是 (高度, 角度)。"""
    dense = []
    for (y0, a0), (y1, a1) in zip(points, points[1:]):
        for t in np.linspace(0, 1, 9)[:-1]: dense.append((y0 + (y1 - y0) * t, a0 + (a1 - a0) * t))
    dense.append(points[-1])
    rows = []
    for i, (y, a) in enumerate(dense):
        y1, a1 = dense[min(i + 1, len(dense) - 1)]
        y0, a0 = dense[max(i - 1, 0)]
        dy, da = y1 - y0, (a1 - a0) * .27
        k = wide / 2 / max(1e-6, (dy * dy + da * da) ** .5)
        rows.append([on(y + da * k, a - dy * k / .27, out - .008), on(y + da * k * .8, a - dy * k * .8 / .27, out),
                     on(y - da * k * .8, a + dy * k * .8 / .27, out), on(y - da * k, a + dy * k / .27, out - .008)])
    return two(rows, color, [1.] * len(rows), .5)


def buckle(y, angle, out, size=.036):
    x, yy, z = on(y, angle, out)
    ring = [box((0, s * size * .8, 0), (size * 2, .011, .014), BRASS, S.METAL, .003) for s in (-1, 1)]
    ring += [box((s * size, 0, 0), (.011, size * 1.6, .014), BRASS, S.METAL, .003) for s in (-1, 1)]
    ring.append(ROD((0, 0, .004), (size, 0, .004), .005, HONEY, sides=6))
    return MOVE(S.join(ring), (x, yy, z), yaw=angle)


def two(rows, color, gain, inner=.45, flip=False):
    face = panel(rows, color, CLOTH, gain, not flip)
    back = panel(rows, color, CLOTH, [g * inner for g in gain], flip)
    return [face, back._replace(pos=back.pos + back.normal * .0022)]


def flat(points, y, angle, out, color, gain=1.):
    """贴在衣面上的一片补丁。points 是以米计的局部轮廓。"""
    ring = [on(y + b, angle + a / .27, out) for a, b in points]
    c = np.mean(ring, 0)
    pts = np.array([c] + ring, dtype=float)
    k = len(ring)
    tri = np.array([[0, i + 1, (i + 1) % k + 1] for i in range(k)])
    n = np.cross(pts[tri[0, 1]] - c, pts[tri[0, 2]] - c)
    if n @ (c - np.array([0, c[1], .03])) < 0: tri = tri[:, ::-1]
    return W.crease(pts, tri, np.repeat(linear(color)[None] * gain, len(pts), 0), CLOTH, 60)


# ---------------------------------------------------------------- 十二身衣服
def drum_coat():
    # 掌鼓人：洗旧的藏青短褂，左襟一块补丁。腰上的木牌另有一件。
    p, out = garment(NAVY, CREAM, -.135, .026, wave=.004, length=.15)
    p.append(edge([(.18, 0), (.05, 0), (-.135, 0)], .009, '56618a', out))
    for y in (.125, .055, -.015): p += frog(y, out(y), 'c9b88f')
    p.append(flat([(-.034, -.03), (.03, -.034), (.036, .026), (-.028, .033)], -.055, .62, out(-.055) + .006, '7d7f86'))
    for a, b in [(-.034, -.012), (-.03, .014), (.036, -.01), (.033, .012), (-.01, .035), (.012, -.036)]:
        x, y, z = on(-.055 + b, .62 + a / .27, out(-.055) + .009)
        p.append(MOVE(box((0, 0, 0), (.014, .005, .005), CREAM, CLOTH), (x, y, z), yaw=.62))
    return S.join(p)


def mirror_robe():
    # 照影：青绿长衫，大襟斜着绕过去，下摆外张，灰边金扣。
    p, out = garment(TEAL, 'a3a898', -.33, .085, folds=8, wave=.02, length=.14)
    p.append(edge([(.19, .02), (.12, -.42), (.02, -.80), (-.12, -.92), (-.33, -.80)], .013, 'a3a898', out))
    x, y, z = on(.055, -.68, out(.055) + .016)
    clasp = [circle(-.026, 0, 0, .018, .005, HONEY, n=10), circle(.026, 0, 0, .018, .005, HONEY, n=10), pin((0, 0, 0), .017, BRASS, 'z')]
    p.append(MOVE(S.join(clasp), (x, y, z), yaw=-.68))
    return S.join(p)


def drawers_coat():
    # 百斗先生：灰绿对襟褂，袖口和下摆一道墨绿宽边。
    p, out = garment(GREEN, '9fae80', -.24, .05, wave=.010, length=.15, neck='41624a')
    band = [(-.155, .014 + out(-.155) - .015, .005, .95), (-.20, .014 + out(-.20) - .015, .008, 1.02), (-.236, .014 + out(-.236) - .015, .010, .9)]
    p.append(shell(band, '274a45', slots=False))
    p.append(edge([(.18, 0), (.05, 0), (-.24, 0)], .010, '9fae80', out))
    for y in (.12, .035, -.05): p += frog(y, out(y), 'b9c29a')
    return S.join(p)


def beam_coat():
    # 梁上客：藏青短褂束红腰带，垂头长，倒挂时会先看见它。
    p, out = garment('343d5f', 'b9b2a0', -.20, .040, wave=.008, length=.14)
    p.append(edge([(.18, 0), (.05, 0), (-.20, 0)], .009, 'b9b2a0', out))
    for y in (.12, .05): p += frog(y, out(y), 'c7b98f')
    p += sash(SCARLET, out, -.085, .062, .62, ((-.20, .05), (-.16, -.06)))
    p.append(buckle(-.085, -.12, out(-.085) + .026, .03))
    return S.join(p)


def watch_coat():
    # 三更：蓝布短打，交领浅边，深色布腰带。
    p, out = garment('3b4566', '8f9db4', -.24, .055, wave=.012, length=.13)
    p.append(edge([(.21, .34), (.10, .02), (-.02, -.30), (-.24, -.36)], .013, '8f9db4', out))
    p.append(edge([(.21, -.34), (.13, -.06)], .013, '8f9db4', out))
    for y in (.03, -.03): p += frog(y, out(y), 'c9cfd8', .05, -.22)
    p += sash('403c46', out, -.115, .056, -.38, ((-.12, -.07), (-.10, .05)))
    return S.join(p)


def _bib(color, trim, top, hem, out, splash=None):
    """围裙前片：盖住前半身，两条背带翻过肩。"""
    p = []
    cols = np.linspace(-1, 1, 13)
    rows = []
    for y in np.linspace(top, hem, 9):
        k = (top - y) / (top - hem)
        half = .52 + (.95 - .52) * min(1., k * 2.2) + .12 * k
        rows.append([on(y, c * half, out(y) + .012 + .004 * cos(9 * c * half)) for c in cols])
    p += two(rows, color, [1.05, 1.08, 1.0, 1.04, 1.0, 1.03, .98, 1.02, .9])
    p.append(TUBE([r[0] for r in rows] + rows[-1] + [r[-1] for r in rows[::-1]] + rows[0][::-1], .0085, trim, CLOTH, 5))
    for s in (-1, 1):
        p += strap([(top - .012, s * .43), (.20, s * .62), (.235, s * 1.05), (.225, s * 1.7), (.12, s * 2.4), (-.05, s * 2.75)], .036, color, .034)
        x, y, z = on(top - .02, s * .43, out(top) + .024)
        p.append(MOVE(pin((0, 0, 0), .015, BRASS, 'z', k=8), (x, y, z), yaw=s * .43))
    p += strap([(-.09, .92), (-.09, 1.9), (-.09, pi), (-.09, tau - 1.9), (-.09, tau - .92)], .034, color, out(-.09) + .014)
    return p


def lantern_apron():
    # 滚地灯：砖红短褂，外罩赭黄围裙，兜里插着刷子和线轴。
    p, out = garment(RUST, 'b9694a', -.17, .034, wave=.006, length=.15, n=36)
    for y in (.155,): p += frog(y, out(y), 'c98d62', .045)
    p += _bib(OCHRE, '8d5f26', .085, -.27, lambda y: out(max(y, -.17)))
    rows = [[on(y, c, out(-.17) + .024) for c in np.linspace(-.46, .46, 9)] for y in (-.115, -.16, -.215)]
    p += [panel(rows, 'a8742c', CLOTH, [1.05, 1.0, .85]), TUBE(rows[0], .007, '8d5f26', CLOTH, 5),
          TUBE([r[0] for r in rows] + rows[-1] + [r[-1] for r in rows[::-1]], .006, '8d5f26', CLOTH, 5)]
    x, y, z = on(-.12, .2, out(-.17) + .021)
    p += [ROD((x, y - .03, z), (x + .004, y + .05, z + .004), .009, EDGE, S.WOOD, 7), ROD((x + .004, y + .045, z + .004), (x + .006, y + .078, z + .006), .013, CREAM, CLOTH, 7)]
    x, y, z = on(-.12, -.18, out(-.17) + .021)
    p += [ROD((x, y - .02, z), (x, y + .035, z), .017, CREAM, CLOTH, 9), ROD((x, y + .034, z), (x, y + .042, z), .021, EDGE, S.WOOD, 9)]
    return S.join(p)


def account_gown():
    # 铁算盘：墨绿长衫，金线滚边。
    p, out = garment(PINE, 'c49a3f', -.33, .058, folds=8, wave=.012, length=.16)
    p.append(edge([(.18, 0), (.05, 0), (-.33, 0)], .009, 'c49a3f', out))
    for y in (.13, .05, -.17, -.25): p += frog(y, out(y), '1f2c25')
    return S.join(p)


def gunner_coat():
    # 背枪客：藏青棉袄，一道道绗缝，前后交叉皮带和腰带。
    p, out = garment('343b58', 'a99c86', -.25, .052, folds=8, wave=.010, length=.15, n=36)
    for y in (.115, .055, -.005, -.065, -.165, -.215):
        p.append(TUBE([on(y, t, out(y) - .004) for t in np.linspace(0, tau, 24)[:-1]], .0085, '414a6b', CLOTH, 4, True))
    p += strap([(.215, .55), (.10, .2), (-.02, -.35), (-.10, -.85)], .042, LEATHER, .040)
    p += strap([(.215, -.55), (.10, -.2), (-.02, .35), (-.10, .85)], .042, LEATHER, .044)
    p += strap([(-.115, a) for a in np.linspace(0, tau, 9)], .046, LEATHER, out(-.115) + .012)
    p.append(buckle(-.115, .3, out(-.115) + .022, .03))
    p.append(MOVE(pin((0, 0, 0), .02, BRASS, 'z'), on(.045, 0, .054)))
    return S.join(p)


def ink_apron():
    # 弹线的：砖红衣，米白围裙溅满墨点，腰里打一个大结。
    p, out = garment('8f4a34', 'a9694c', -.17, .034, wave=.006, length=.16, n=36)
    p += frog(.155, out(.155), '7a2f24', .045)
    lift = lambda y: out(max(y, -.17))
    p += _bib(CREAM, 'b19a6e', .085, -.27, lift)
    rng = np.random.default_rng(511)
    for k in range(20):
        a, y = rng.uniform(-.62, .62), rng.uniform(-.24, .05)
        r = rng.uniform(.005, .012) if k > 5 else rng.uniform(.014, .024)
        ring = [(r * (1 + .35 * rng.uniform(-1, 1)) * cos(t), r * (1 + .35 * rng.uniform(-1, 1)) * 1.3 * sin(t)) for t in np.linspace(0, tau, 8)[:-1]]
        p.append(flat(ring, y, a, lift(y) + .018, SOOT))
    x, y, z = on(-.09, .30, .066)
    knot = [MOVE(S.ball(1, CLOTH, .9), scale=(.026, .024, .02))]
    knot[0] = knot[0]._replace(tint=np.repeat(linear(CREAM)[None], len(knot[0].pos), 0))
    for s in (-1, 1):
        knot.append(TUBE([(0, 0, 0), (s * .04, .025, .006), (s * .066, .008, .004), (s * .045, -.012, 0), (0, 0, 0)], .012, CREAM, CLOTH, 6))
        knot.append(TUBE([(0, 0, 0), (s * .02, -.05, .006), (s * .03, -.095, 0)], .012, 'cdb98d', CLOTH, 6))
    p.append(MOVE(S.join(knot), (x, y, z), yaw=.30))
    return S.join(p)


def string_gown():
    # 牵木头的：绛紫短袍黑边，暗云纹，梅红盘扣。
    p, out = garment(PLUM, '2a2027', -.27, .055, wave=.010, length=.15, neck='4a2340', thick=.016)
    p.append(edge([(.18, 0), (.05, 0), (-.27, 0)], .012, '2a2027', out))
    for y in (.115, .02, -.075): p += frog(y, out(y), '9c2f57', .07)
    for s in (-1, 1):
        for y, a, r in [(.09, .62, .034), (-.19, .52, .040), (-.20, 1.05, .034), (-.18, 2.2, .04), (.05, 2.6, .036)]:
            pts = [(y + r * (1 - t / 9) * sin(t), s * (a + r * (1 - t / 9) * cos(t) / .27)) for t in np.linspace(0, 6.6, 15)]
            p.append(TUBE([on(yy, aa, out(yy) + .003) for yy, aa in pts], .0052, 'a57a63', CLOTH, 5))
    return S.join(p)


def drummer_vest():
    # 鼓手：朱红号坎黑边，胸口一面小鼓纹。四个人一样，和掌鼓人分得开。
    p, out = garment('a3382a', '2b2325', -.17, .030, wave=.004, sleeve=False)
    p.append(edge([(.18, 0), (.05, 0), (-.17, 0)], .010, '2b2325', out))
    for y in (.12, .06): p += frog(y, out(y), 'e0bd6c', .045)
    p += sash('2f282b', out, -.105, .050, .5, ((-.10, .05), (-.08, -.05)))
    for a in (-.62, .62):
        ring = [(.034 * cos(t), .034 * sin(t)) for t in np.linspace(0, tau, 15)[:-1]]
        p.append(flat(ring, .012, a, out(.012) + .004, 'e8d3a2'))
        p.append(TUBE([on(.012 + b, a + c / .27, out(.012) + .005) for c, b in ring], .006, 'e0bd6c', CLOTH, 5, True))
    return S.join(p)


# ---------------------------------------------------------------- 帽子和头上的件
# 头顶外廓：高度（相对 HelmatSocket）与半径。
HEAD = [(-.30, .248), (0, .249), (.06, .243), (.14, .229), (.19, .200), (.225, .164), (.246, 0)]


def skull(y, out=0.):
    return float(np.interp(y, [h[0] for h in HEAD], [h[1] for h in HEAD])) + out


def opera_hat():
    # 影班主：平顶黑圆帽，下沿一道红箍。
    r = skull(.05, .014)
    return S.join([lathe([(r - .02, .035), (r, .032), (r + .010, .07), (r + .028, .205), (r + .031, .222), (r + .020, .234), (r + .004, .232), (0, .254)],
                         30, SOOT, CLOTH, shade=[.3, .8, 1.0, 1.15, 1.35, 1.5, 1.2, 1.1]),
                   MOVE(lathe([(r + .004, .052), (r + .012, .052), (r + .017, .082), (r + .009, .082)], 30, SCARLET, CLOTH), (0, 0, 0)),
                   circle(0, .034, 0, r + .001, .007, '4a4044', 'y', 30, CLOTH)])


def skullcap():
    # 百斗先生：瓜皮帽六瓣，黑缎顶珠，帽檐一圈金线云纹。
    p = []
    rows = [(skull(y, .013), y) for y in (.05, .09, .13, .17, .20, .228)] + [(.05, .268), (0, .274)]
    p.append(lathe(rows, 30, '2d2930', CLOTH, shade=[.75, 1.0, 1.1, 1.15, 1.2, 1.3, 1.4, 1.4]))
    for k in range(6):
        a = k * tau / 6 + tau / 12
        p.append(TUBE([(sin(a) * (r + .002), y, cos(a) * (r + .002)) for r, y in rows[1:-1]], .005, '1b181d', CLOTH, 5))
    r = skull(.05, .018)
    p.append(lathe([(r - .012, .022), (r + .002, .018), (r + .010, .026), (r + .009, .076), (r, .084), (r - .012, .080)], 32, '3a3334', CLOTH, shade=[.4, .7, 1.05, 1.1, 1.2, .8]))
    for y in (.030, .073): p.append(circle(0, y, 0, r + .009, .0035, 'b08a45', 'y', 32))
    for k in range(10):
        a = k * tau / 10
        x, z = sin(a) * (r + .010), cos(a) * (r + .010)
        p.append(MOVE(S.join([circle(-.011, 0, 0, .009, .0028, HONEY, n=7), circle(.011, 0, 0, .009, .0028, HONEY, n=7)]), (x, .051, z), yaw=a))
    p.append(MOVE(S.join([pin((0, 0, 0), .024, BRASS, 'z', k=10), circle(0, 0, 0, .028, .004, HONEY, n=12)]), (0, .052, r + .010)))
    p.append(MOVE(lathe([(0, -.03), (.022, -.024), (.032, 0), (.024, .022), (0, .03)], 12, '3a3138', CLOTH), (0, .298, 0)))
    return S.join(p)


def _wrap(color, y, high, knot, tails, out=.009):
    """头巾：绕头一圈的宽布带，斜着打褶，侧后方打结。"""
    turns = np.linspace(0, tau, 41)[:-1]
    grid = []
    for h, o in [(-high / 2, out - .010), (-high / 2 + .006, out), (0, out + .003), (high / 2 - .006, out), (high / 2, out - .010)]:
        row = []
        for t in turns:
            yy = y + h + .012 * cos(t)
            r = skull(yy, o + .003 * sin(4 * t + h * 90))
            row.append((sin(t) * r, yy, cos(t) * r))
        grid.append(row)
    v, tri = W.skin(np.array(grid, dtype=float), True, False)
    p = [W.crease(v, tri, np.repeat([.55, .95, 1.1, 1.02, .6], len(turns))[:, None] * linear(color), CLOTH, 60)]
    r = skull(y, out + .02)
    c = np.array([sin(knot) * r, y, cos(knot) * r])
    side = np.array([cos(knot), 0, -sin(knot)])
    away = np.array([sin(knot), 0, cos(knot)])
    ball = MOVE(S.ball(1, CLOTH, .9), tuple(c), scale=(.034, .032, .034))
    p.append(ball._replace(tint=np.repeat(linear(color)[None] * 1.05, len(ball.pos), 0)))
    for s, length, drop in tails:
        rows = []
        for t in np.linspace(0, 1, 6):
            q = c + side * s * length * t * .8 + away * (.02 + .03 * sin(2.4 * t)) + np.array([0, -drop * t * t + .03 * sin(pi * t), 0])
            w = .012 + .030 * t
            up = np.array([0, 1, 0]) * w
            rows.append([tuple(q - up), tuple(q + up)])
        p += two(rows, color, [.85, 1, 1.08, 1.04, .98, 1.1], .7)
    return S.join(p)


def white_band(): return _wrap(BONE, .075, .072, 2.15, [(1, .13, .03), (1, .10, .11)])
def navy_wrap(): return _wrap('3b4a6b', .095, .092, -2.05, [(-1, .16, .10), (-1, .12, .20)])
def red_band(): return _wrap(SCARLET, .075, .058, 2.7, [(1, .10, .08), (-1, .09, .10)])


def thread_pin():
    # 牵木头的：别在头侧的线轴，垂一条梅红穗子。
    p = [ROD((0, -.045, 0), (0, .045, 0), .028, '2b2228', CLOTH, 12), ROD((0, .043, 0), (0, .060, 0), .043, EDGE, S.WOOD, 14), ROD((0, -.060, 0), (0, -.043, 0), .043, EDGE, S.WOOD, 14)]
    p += [circle(0, y, 0, .029, .003, '4a3a44', 'y', 12, CLOTH) for y in np.linspace(-.036, .036, 7)]
    p.append(TUBE([(0, -.055, .02), (.004, -.09, .026), (-.012, -.112, .022), (.010, -.130, .022), (0, -.150, .02)], .0062, '8e2a50', CLOTH, 6))
    p.append(MOVE(lathe([(0, .012), (.012, .010), (.016, 0), (.012, -.010), (0, -.012)], 9, HONEY), (0, -.160, .02)))
    p.append(MOVE(lathe([(.007, 0), (.014, -.012), (.018, -.070), (0, -.074)], 10, '8e2a50', CLOTH, shade=[1.1, 1, .8, .5]), (0, -.170, .02)))
    return MOVE(S.join(p), (-(skull(.0) + .034), -.01, .06))


# ---------------------------------------------------------------- 手边的件
def abacus():
    # 铁算盘：红木框，十三档，上一珠下四珠，只有一颗铜珠。原点在下框正中，正面朝 +Z。
    w, h = .40, .235
    p = [box((0, s * h / 2, 0), (w + .03, .026, .036), '6d2b22', S.WOOD, .005) for s in (-1, 1)]
    p += [box((s * w / 2, 0, 0), (.026, h + .02, .036), '6d2b22', S.WOOD, .005) for s in (-1, 1)]
    p.append(box((0, .045, 0), (w, .013, .026), '8a3b2b', S.WOOD, .003))
    for s in (-1, 1):
        for t in (-1, 1): p.append(box((s * (w / 2 - .004), t * (h / 2 - .004), 0), (.05, .044, .044), BRASS, S.METAL, .005))
    for i in range(11):
        x = (i - 5) * .0335
        p.append(ROD((x, -h / 2, 0), (x, h / 2, 0), .0035, 'c79a52', sides=5))
        for y in [.083 if (i * 7) % 3 else .066] + [-.095 + .021 * k + (.016 if k >= (i * 5) % 4 else 0) for k in range(4)]:
            gold = i == 7 and y > .05
            p.append(MOVE(lathe([(.004, -.0085), (.0135, -.003), (.0135, .003), (.004, .0085)], 9, HONEY if gold else '7b2f27', S.METAL if gold else LACQUER), (x, y, 0)))
    return S.join(p)


def hex_lantern():
    # 梁上客：六角宫灯，黑瓦挑檐，黄纸面上一只跑鸭，底下红穗。原点在提环顶。
    p = [circle(0, -.030, 0, .030, .006, BRASS, 'x', 14),
         TUBE([(0, -.006, 0), (.018, .012, 0), (.050, .022, 0), (.088, .016, 0), (.112, -.010, 0), (.108, -.040, 0)], .008, BRASS, S.METAL, 6)]
    p.append(MOVE(lathe([(0, -.060), (.020, -.064), (.045, -.085), (.100, -.112), (.128, -.112), (.118, -.126), (0, -.126)], 6, '3a3335', CLOTH, angle=20, shade=[1.2, 1.2, 1.1, 1.0, .9, .4, .3])))
    p.append(lathe([(.086, -.126), (.092, -.130), (.082, -.292), (.076, -.296)], 6, 'f4c050', PAPER, angle=20, shade=[.9, 1.15, 1.15, .9]))
    p.append(lathe([(0, -.290), (.096, -.290), (.108, -.300), (.096, -.320), (.050, -.336), (0, -.338)], 6, '7c2a22', LACQUER, angle=20, shade=[.4, .9, 1.1, .9, .7, .5]))
    for k in range(6):
        a = k * tau / 6
        x, z = sin(a), cos(a)
        p.append(ROD((x * .094, -.122, z * .094), (x * .085, -.296, z * .085), .0075, '7c2a22', LACQUER, 6))
        p.append(TUBE([(x * .100, -.110, z * .100), (x * .130, -.112, z * .130), (x * .147, -.094, z * .147)], .007, '4b4144', CLOTH, 5))
        p.append(ROD((x * .108, -.306, z * .108), (x * .108, -.300, z * .108), .010, BRASS, sides=7))
        b = a + tau / 12
        duck = [(-.022, .004), (-.012, -.014), (.012, -.014), (.022, .000), (.016, .010), (.022, .024), (.032, .022), (.022, .034), (.010, .030), (.006, .010), (-.012, .008)]
        r = .0815
        pts = np.array([(0, 0, 0)] + [(u, v, 0) for u, v in duck], dtype=float)
        tri = np.array([[0, i + 1, (i + 1) % len(duck) + 1] for i in range(len(duck))])
        good = [t for t in tri if np.linalg.norm(np.cross(pts[t[1]] - pts[t[0]], pts[t[2]] - pts[t[0]])) > 1e-7]
        good = [t if np.cross(pts[t[1]] - pts[t[0]], pts[t[2]] - pts[t[0]])[2] > 0 else t[::-1] for t in good]
        face = W.crease(pts, np.array(good), np.repeat(linear('3a1f1a')[None], len(pts), 0), CLOTH, 60)
        p.append(MOVE(face, (sin(b) * r, -.212, cos(b) * r), yaw=b))
    p.append(MOVE(lathe([(0, .014), (.013, .010), (.016, 0), (.012, -.010), (0, -.012)], 9, HONEY), (0, -.350, 0)))
    p.append(MOVE(lathe([(.007, 0), (.014, -.012), (.019, -.085), (0, -.089)], 10, SCARLET, CLOTH, shade=[1.1, 1, .8, .5]), (0, -.360, 0)))
    return S.join(p)


def swap_drum():
    # 照影抱着的换位鼓：矮胖双面小鼓，两根异色绷绳在腰上交叉。鼓面朝 ±Z。
    p = [lathe([(.110, -.105), (.128, -.080), (.140, 0), (.128, .080), (.110, .105)], 22, '6b2a22', LACQUER, axis='z', shade=[.8, 1.0, 1.15, 1.0, .8])]
    for s in (-1, 1):
        p.append(MOVE(lathe([(0, .012), (.100, .010), (.113, .004), (.116, -.012), (.106, -.014)], 22, 'eadfc4', CLOTH, axis='z', shade=[1.0, 1.05, 1.1, .8, .5]), (0, 0, s * .100), yaw=0 if s > 0 else pi))
        p.append(circle(0, 0, s * .092, .119, .006, SCARLET, n=24, kind=CLOTH))
        for k in range(12):
            a = k * tau / 12
            p.append(MOVE(pin((0, 0, 0), .009, BRASS, 'z', k=6), (.117 * cos(a), .117 * sin(a), s * .098)))
    for k in range(12):
        a, b = k * tau / 12, (k + 1) * tau / 12
        for u, v, c in ((a, b, SCARLET), (b, a, '3c4c80')):
            path = [(lathe_r * cos(u + (v - u) * t), lathe_r * sin(u + (v - u) * t), -.090 + .180 * t) for t, lathe_r in zip(np.linspace(0, 1, 6), (.127, .137, .1455, .1455, .137, .127))]
            p.append(TUBE(path, .0052, c, CLOTH, 5))
    return S.join(p)


BUILDERS = {'DrumCoat': drum_coat, 'MirrorRobe': mirror_robe, 'DrawersCoat': drawers_coat, 'BeamCoat': beam_coat, 'WatchCoat': watch_coat,
            'LanternApron': lantern_apron, 'AccountGown': account_gown, 'GunnerCoat': gunner_coat, 'InkApron': ink_apron, 'StringGown': string_gown,
            'DrummerVest': drummer_vest, 'OperaHat': opera_hat, 'Skullcap': skullcap, 'WhiteBand': white_band, 'NavyWrap': navy_wrap, 'RedBand': red_band,
            'ThreadPin': thread_pin, 'Abacus': abacus, 'HexLantern': hex_lantern, 'SwapDrum': swap_drum}
ANCHORS = {name: ('head' if name in ('OperaHat', 'Skullcap', 'WhiteBand', 'NavyWrap', 'RedBand', 'ThreadPin') else
                  'hand' if name in ('Abacus', 'HexLantern', 'SwapDrum') else 'armor', {}) for name in BUILDERS}
