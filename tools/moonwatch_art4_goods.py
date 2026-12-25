"""望月川第四批美术：乡场、林场和水边的手工件——箩筐、竹篱、鸡笼、石磨、渔具、摊棚、路障……

写法同 moonwatch_art4_wares：收 (宽, 高, 深) 米和种子，返回以底面中心为原点的 Shape；正面朝 −z，车头朝 +x。
外形收在原来的盒子里，碰撞和掩体高度都不变。
"""
import functools
import math

import numpy as np

import moonwatch_art4_shapes as S
from moonwatch_art4_farm import CABBAGE, PUMPKIN, TURNIP, bags, basket, board, coil, crumple, drape, flat_cart, ring, rolled, spoked, tab, wood
from moonwatch_art4_nature import linear
from moonwatch_art4_wares import TAU, box, chip, crease, grime, lathe, pick, plate, rod, skin, tidy, tinted, tone, tube
from moonwatch_art4_yard import sheet

BAMBOO = ("b39a5e", "a48c52", "bda46a", "9a8450")
STONE = ("8f897c", "9a9486", "857f73", "a29b8b")
CHILI, CORN, GREENS = ("9c3a26", "8a2f22", "ad4a2c"), ("c29a3e", "b58a35", "cfaa55"), ("6f7f42", "7f8a4c", "5f7038")


# ---------------------------------------------------------------- 小工具
def disc(r, y, color, cls, sides=14, at=(0.0, 0.0), phase=0.0):
    """平放的一片圆，朝上。"""
    return plate([(at[0] + math.cos(t) * r, y, at[1] + math.sin(t) * r) for t in -np.arange(sides) / sides * TAU + phase], color, cls, up=(0, 1, 0))


def wobble(p, amount, seed, freq=4.0):
    """整件轻轻歪扭，去掉车床味。"""
    q, a = p.pos, seed % 97 * 1.7
    d = np.stack([np.sin(q[:, 1] * freq + a) + np.sin(q[:, 2] * freq * .8 + a * 2), .5 * np.sin(q[:, 0] * freq + q[:, 2] * freq * .7 + a), np.cos(q[:, 1] * freq * .9 + a * 3) + np.sin(q[:, 0] * freq * .8 + a)], -1)
    return p._replace(pos=q + d * amount)


def staves(p, n, depth=.12, phase=0.0):
    """圆桶的板缝、竹编的经条：绕着一圈一明一暗。"""
    a = np.arctan2(p.pos[:, 2], p.pos[:, 0]) / TAU * n + phase
    return tinted(p, lambda q: 1 - depth * (np.floor(a + .01) % 2))


def tub(r0, r1, h, wall, color, cls, sides=16, low=.05, bulge=0.0, dark=.42):
    """敞口的圆桶：外壁、口沿、内壁。底另用 disc 画。"""
    return lathe([(r0, 0), ((r0 + r1) / 2 + bulge, h * .5), (r1, h * .985), (r1 - wall * .3, h), (r1 - wall, h * .985), (r0 - wall, low)], sides, color, cls, shade=(.62, .95, 1.10, 1.18, .9, dark))


def deck(rng, x, z, y, n, thick, colors=None, gap=.05, along="x", at=(0.0, 0.0), b=.006, vary=.13, short=.0, cls=S.PLANKS):
    """一排木板铺成的面，板顶在 y。"""
    parts = []
    run, across = (x, z) if along == "x" else (z, x)
    w = across / n
    for i in range(n):
        c = wood(rng, vary) if colors is None else tone(pick(rng, colors), rng, vary)
        l = run - rng.uniform(0, short)
        off, u = rng.uniform(-.5, .5) * (run - l), -across / 2 + (i + .5) * w
        d, p = ((l, thick, w * (1 - gap)), (at[0] + off, y - thick / 2, at[1] + u)) if along == "x" else ((w * (1 - gap), thick, l), (at[0] + u, y - thick / 2, at[1] + off))
        parts.append(box(*d, c, cls, p, b, rng.normal(0, .004)) if b else chip(*d, c, cls, p, rng.normal(0, .004)))
    return parts


def blobs(rng, spots, r, colors, sides=6, cls=S.LEAVES, flat=.8):
    """瓜菜、果子：一只只圆滚滚的。"""
    out = []
    for at in spots:
        s = r * rng.uniform(.82, 1.12)
        q = lathe([(s * .5, -s * .5 * flat), (s, 0), (s * .72, s * .55 * flat), (0, s * .8 * flat)], sides, tone(pick(rng, colors), rng, .13), cls, phase=rng.uniform(0, 1), shade=(.55, .92, 1.1, 1.2), angle=75)
        out.append(S.place(q, at, 1.0, 0, rng.normal(0, .2), rng.normal(0, .2)))
    return out


def ears(rng, spots, l, r, colors, cls=S.LEAVES):
    """辣椒、玉米、萝卜干：两头收的细条，横着。"""
    out = []
    for at in spots:
        k = rng.uniform(.8, 1.15)
        q = lathe([(r * .55, -l * k / 2), (r, -l * k * .18), (r * .8, l * k * .22), (0, l * k / 2)], 4, tone(pick(rng, colors), rng, .14), cls, axis="x", shade=(.8, 1, 1.05, 1.1), angle=80)
        out.append(S.place(q, at, 1.0, rng.uniform(0, TAU), 0, rng.normal(0, .12)))
    return out


def loop(points, r, color, cls=S.FABRIC, sides=4, closed=False):
    """沿一串点走的绳子、藤条、弯铁。"""
    return [tube(points, r, color, cls, sides, closed)]


def turns(r, thick, n, color, sides=12, cls=S.FABRIC):
    """绕了几道的绳子：一只带棱的车件，比一圈圈单做省一半面。"""
    rows = [(r, 0)] + [(r + thick * k, (i + h) * thick) for i in range(n) for k, h in ((.62, .12), (.98, .5), (.62, .88))] + [(r, n * thick)]
    return lathe(rows, sides, color, cls, shade=[.6] + [.74, 1.10, .84] * n + [.9], angle=62)


def arch(x, r, y0, n=7, lean=0.0, axis="x"):
    """半圆弓：竹笼、棚架用。"""
    a = np.linspace(0, math.pi, n)
    p = np.stack([np.full(n, x) + lean * np.sin(a), y0 + np.sin(a) * r[1], np.cos(a) * r[0]], -1)
    return p if axis == "x" else p[:, [2, 1, 0]]


def leaf(rng, at, size, color, yaw=None, pitch=.4):
    """一片叶子：中脉折一下。"""
    s, w = size, size * .42
    p = np.array([[0, 0, 0], [-w, .10 * s, -s * .45], [0, .02 * s, -s * .55], [w, .10 * s, -s * .45], [0, -.06 * s, -s]])
    c = tone(color, rng, .16)
    q = [crease(p, np.array([(0, 1, 2), (0, 2, 3), (1, 4, 2), (2, 4, 3)]) if k else np.array([(0, 2, 1), (0, 3, 2), (1, 2, 4), (2, 3, 4)]), c * (1 if k else .8), S.LEAVES, 80, False) for k in (0, 1)]
    return S.place(S.join(q), at, 1.0, rng.uniform(0, TAU) if yaw is None else yaw, pitch)


# ---------------------------------------------------------------- 石作
def kerb_pack(size, seed):
    """捆好的路缘石：垫木上码三层，钢带勒着；有的钢带断了，上面几块被人搬走。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("99958b", "8b8881", "a5a096", "90897b")), rng, .05)
    parts = [box(.11, .09, z * .97, wood(rng), S.WOOD, (u * x, .045, 0), .01, rng.normal(0, .02)) for u in (-.36, 0, .36)]
    h, l, w, broken = (y * .985 - .09) / 3, x * .99 / 3, z * .97 / 3, rng.random() < .45
    for k in range(3):
        for i in range(3):
            for j in range(3):
                if k < 2 and i == j == 1 or k == 2 and broken and rng.random() < .42:
                    continue
                at = ((i - 1) * l + rng.normal(0, .006), .09 + (k + .5) * h, (j - 1) * w + rng.normal(0, .005))
                hue, slack = c * rng.uniform(.86, 1.10), rng.normal(0, .035 if k == 2 and broken else .005)
                parts.append(box(l * .975, h * .975, w * .955, hue, S.CONCRETE, at, .026, slack) if k == 2 or broken and k == 1 else chip(l * .975, h * .975, w * .955, hue, S.CONCRETE, at, slack))
    for u in (-.25, .25):
        if not broken:                                              # 钢带：贴着顶面和前后两面
            parts.append(chip(.034, .006, z * .98, "3b3a37", S.METAL, (u * x, y * .988, 0)))
            for s in (-1, 1):
                parts.append(chip(.034, y * .90, .006, "3b3a37", S.METAL, (u * x, y * .54, s * z * .488), floor=False))
            parts.append(chip(.075, .014, .06, "55524c", S.RUST, (u * x, y * .990, rng.uniform(-.2, .2) * z)))
        else:                                                       # 断了的钢带翘在边上
            p = [(u * x + rng.normal(0, .03), .10 + t * .30, -z * (.47 + .02 * math.sin(t * 5))) for t in (0, .5, 1, 1.6)]
            parts += loop(p, .010, "4a3f35", S.RUST, 4)
    return tidy(grime(S.join(parts), .34, .45), size, 1.02)


def stone_bench(size, seed):
    """石凳：磨圆了边的厚石板搁在两只石脚上，或者一块天然条石压着两块毛石，背阴处长了苔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, STONE), rng, .06)
    natural = rng.random() < .42
    parts, top = [], y * .27
    n, m = 12, 6
    s = np.arange(2 * (n + m)) / (2 * (n + m))
    _, edge = S.oblong(x * .495, z * .485, .07 if not natural else z * .22)
    ring_, _ = edge(s)
    a = np.arctan2(ring_[:, 1] / z, ring_[:, 0] / x)
    k = 1 + ((.035 * np.sin(a * 5 + seed) + .03 * np.sin(a * 3 + seed * .7)) if natural else .006 * np.sin(a * 9 + seed))
    k = np.minimum(k, 1.02)
    rows = ((.93, y - top), (1.0, y - top * .80), (1.0, y - top * .22), (.955, y - .004), (.62, y))
    g = np.stack([np.stack([ring_[:, 0] * k * r, np.full(len(s), h) + (.010 * np.sin(a * 4 + seed) if natural else 0), ring_[:, 1] * k * r], -1) for r, h in rows])
    parts.append(sheet(g, c[None, None] * np.array([.62, .92, 1.02, 1.14, 1.10])[:, None, None] * np.ones((1, len(s), 1)), S.ROCK if natural else S.CONCRETE, away=(0, y - top / 2, 0), angle=48, around=True))
    parts.append(plate(g[-1], c * 1.10, S.ROCK if natural else S.CONCRETE, up=(0, 1, 0)))
    for e in (-1, 1):
        if natural:
            q = S.rock(20 + int(rng.integers(12)), 6, .8, .09)
            parts.append(S.place(q._replace(tint=q.tint * c * .86), (e * x * .30, (y - top) * .52, 0), (x * .24, (y - top) * 1.12, z * .86), rng.uniform(0, TAU)))
        else:
            hue = c * rng.uniform(.84, .96)
            parts += [box(.30, .055, z * .88, hue * .9, S.CONCRETE, (e * x * .31, .027, 0), .012), box(.19, y - top - .10, z * .66, hue, S.CONCRETE, (e * x * .31, (y - top) / 2, 0), .022), box(.28, .05, z * .84, hue * 1.05, S.CONCRETE, (e * x * .31, y - top - .022, 0), .012, floor=False)]
    q, moss = S.join(parts), linear("5f6a3c")
    f = np.clip(np.sin(q.pos[:, 0] * 3.1 + seed) * np.cos(q.pos[:, 2] * 5 + seed * .6) - .25, 0, 1) * np.clip(q.normal[:, 1] + .25, 0, 1) * rng.uniform(.2, .8)
    return tidy(grime(q._replace(tint=q.tint * (1 - f[:, None]) + moss * f[:, None]), y * .5, .5), size, 1.02)


def drum_stool(rng, r, h, c):
    """鼓形石凳。"""
    return S.place(lathe([(r * .80, 0), (r * .86, h * .06), (r, h * .30), (r, h * .68), (r * .88, h * .93), (r * .80, h), (0, h)], 11, c * rng.uniform(.88, 1.08), S.CONCRETE, phase=rng.uniform(0, 1), shade=(.6, .8, 1, 1.02, .92, 1.15, 1.12)))


def stone_table(size, seed):
    """石桌配四只鼓凳：桌面刻着棋盘，摆着没下完的几颗子，或者两只茶碗。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, r = tone(pick(rng, STONE), rng, .06), min(x, z) * .285
    parts = [lathe([(r * .66, 0), (r * .60, y * .07), (r * .36, y * .16), (r * .32, y * .52), (r * .52, y * .78), (r * .90, y * .83), (r, y * .86), (r, y * .955), (r * .95, y), (0, y)], 18, c, S.CONCRETE, shade=(.6, .75, .85, .9, .7, .7, .95, 1.05, 1.18, 1.1))]
    chess = rng.random() < .55
    if chess:
        s, k = r * 1.16, c * .62
        parts.append(chip(s, .003, s, c * 1.04, S.CONCRETE, (0, y + .0015, 0)))
        for i in range(9):
            u = (i / 8 - .5) * s * .92
            parts += [chip(s * .93, .003, .008, k, S.CONCRETE, (0, y + .0035, u)), chip(.008, .003, s * .93, k, S.CONCRETE, (u, y + .0035, 0))]
        for i in range(int(rng.integers(5, 12))):
            at = (int(rng.integers(9)) / 8 - .5) * s * .92, (int(rng.integers(9)) / 8 - .5) * s * .92
            parts.append(S.place(lathe([(.024, 0), (.026, .010), (.018, .018), (0, .018)], 7, tone("2d2a28" if i % 2 else "a4412f"), S.PAINT), (at[0], y + .004, at[1])))
    else:
        for i in range(int(rng.integers(2, 5))):
            a, k = rng.uniform(0, TAU), rng.uniform(.3, .8) * r
            parts.append(S.place(lathe([(.022, 0), (.042, .035), (.046, .045), (.038, .045), (.0, .022)], 8, tone(pick(rng, ("c8c0aa", "6f8f9a", "8a5a40")), rng, .05), S.PAINT, shade=(.7, 1, 1.15, 1.0, .5)), (math.cos(a) * k, y, math.sin(a) * k)))
    for i in range(4):
        a = i / 4 * TAU + rng.normal(0, .05)                       # 凳子在桌子的四个正方向，和碰撞一致
        at = np.array([math.cos(a), 0, math.sin(a)]) * min(x, z) * .38
        q = drum_stool(rng, .175, y * .56, c)
        if i == 0 and rng.random() < .22:                           # 倒了一只
            q = S.place(S.place(q, (0, -y * .28, 0)), (0, .15, 0), 1.0, 0, 0, math.pi / 2)
        parts.append(S.place(q, np.clip(at, -x / 2 + .16, x / 2 - .16), 1.0, rng.uniform(0, TAU)))
    return tidy(grime(wobble(S.join(parts), .002, seed), .34, .5), size, 1.03)


def bollard(size, seed):
    """系船墩：水泥座上一只铸铁蘑菇桩，缆绳绕了几道，绳头拖在地上。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, iron = tone(pick(rng, STONE), rng, .06), tone(pick(rng, ("4b4a49", "5a4a3f", "4a5358")), rng, .06)
    parts = [box(x * .82, y * .30, z * .82, c, S.CONCRETE, (0, y * .15, 0), .05), box(x * .66, y * .07, z * .66, c * .92, S.CONCRETE, (0, y * .33, 0), .025)]
    r = min(x, z) * .30
    parts.append(lathe([(r * 1.12, y * .36), (r * 1.08, y * .41), (r * .80, y * .47), (r * .76, y * .74), (r * .96, y * .82), (r * 1.20, y * .87), (r * 1.18, y * .94), (r * .80, y * .985), (0, y)], 16, iron, S.METAL, shade=(.6, .8, .75, .8, .8, 1.05, 1.15, 1.25, 1.2)))
    for i in range(4):
        a = (i + .5) / 4 * TAU
        parts.append(S.place(lathe([(.034, 0), (.034, .03), (0, .035)], 6, iron * .9, S.RUST), (math.cos(a) * r * 1.28, y * .365, math.sin(a) * r * 1.28)))
    rope = tone(pick(rng, ("a08a5c", "8b7a55", "6f7f86")), rng, .08)
    parts.append(S.place(turns(r * .80, .052, int(rng.integers(3, 6)), rope, 14), (0, y * .48, 0), 1.0, 0, rng.normal(0, .03), rng.normal(0, .03)))
    a, s = rng.uniform(0, TAU), []
    for t in np.linspace(0, 1, 8):                                  # 绳头搭下来
        d = r * .84 + .03 + t * (x * .39 - r * .84 - .03)
        s.append((math.cos(a + t * 1.1) * d, max(y * .53 * (1 - t * 2.2), y * .30 + .03) if d < x * .38 else y * .31, math.sin(a + t * 1.1) * d))
    parts += loop(s, .026, rope, S.FABRIC, 5)
    parts.append(S.place(coil(rng, r * .72, .05, pick(rng, ("a08a5c", "8b7a55"))), (-math.cos(a) * x * .27, y * .30, -math.sin(a) * z * .27), (.62, .7, .62)) if rng.random() < .5 else crumple(rng, .22, .2, .03, "5f6a3c", S.LEAVES))
    return tidy(grime(S.join(parts), y * .32, .5), size, 1.03)


def millstone(size, seed):
    """石磨：磨盘带一圈接浆的石槽，两扇磨石中间一道缝，磨眼里还有豆子，木推把横着。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, R = tone(pick(rng, STONE), rng, .06), min(x, z) * .49
    parts = [lathe([(R * .62, 0), (R * .60, y * .30), (R * .96, y * .40), (R, y * .44), (R, y * .53), (R * .955, y * .55), (R * .90, y * .53), (R * .87, y * .475), (R * .56, y * .475)], 20, c * .92, S.CONCRETE, shade=(.55, .7, .7, .95, 1.05, 1.2, .9, .6, .62))]
    pulp = tone(pick(rng, ("c9bd97", "b7a878", "8f8877")), rng, .06)
    a = np.linspace(rng.uniform(0, TAU), rng.uniform(4, 6) + TAU * .1, 12)
    parts.append(sheet(np.stack([np.stack([np.cos(a) * R * k, np.full(12, y * .483), np.sin(a) * R * k], -1) for k in (.57, .86)]), pulp, S.DIRT, up=(0, 1, 0)))
    r = R * .56
    parts.append(lathe([(r, y * .47), (r, y * .645), (r * .97, y * .66), (r * .93, y * .665)], 20, c, S.ROCK, shade=(.7, 1, .8, .4)))
    top = lathe([(r * .94, y * .67), (r * .985, y * .68), (r, y * .70), (r, y * .90), (r * .955, y * .925), (r * .80, y * .925), (r * .74, y * .895), (0, y * .895)], 20, c * 1.05, S.ROCK, shade=(.4, .8, 1, 1.05, 1.25, 1.2, .9, 1.0))
    parts.append(S.place(top, (0, 0, 0), 1.0, 0, 0, .008))
    parts += [disc(.062, y * .8975, "2b2620", S.DIRT, 10, (r * .36, 0)), S.place(crumple(rng, .20, .18, .03, pick(rng, ("c2a75f", "8f7a45")), S.DIRT, (5, 5)), (r * .30, y * .893, -r * .12))]
    turn = rng.uniform(0, TAU)
    d = np.array([math.cos(turn), 0, math.sin(turn)])
    e = np.array([-d[2], 0, d[0]])
    parts.append(board(d * -r * .55 + [0, y * .955, 0], d * R * .98 + [0, y * .955, 0], .075, .055, wood(rng)))
    parts += [rod(d * r * .62 + e * .07 + [0, y * .90, 0], d * r * .62 + e * .07 + [0, y * .985, 0], .018, "6b4f38", S.WOOD, 5), rod(d * r * .62 - e * .07 + [0, y * .90, 0], d * r * .62 - e * .07 + [0, y * .985, 0], .018, "6b4f38", S.WOOD, 5)]
    parts.append(rod(d * R * .94 + [0, y * .92, 0], d * R * .94 + [0, y * 1.0, 0], .024, wood(rng), S.WOOD, 7))
    return tidy(grime(S.join(parts), y * .4, .5), size, 1.03)


def roller_mill(size, seed):
    """石碾：圆碾台上卧着一只石碾砣，木框套着中间的立柱，台边散着没碾完的谷。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, R, cx = tone(pick(rng, STONE), rng, .06), z * .49, -x * .13
    parts = [S.place(lathe([(R * .90, 0), (R * .88, y * .26), (R * .97, y * .32), (R, y * .36), (R, y * .43), (R * .96, y * .46), (0, y * .46)], 20, c * .95, S.CONCRETE, shade=(.55, .8, .75, 1, 1.05, 1.18, 1.08)), (cx, 0, 0))]
    turn = rng.uniform(-.5, .5)
    d, e = np.array([math.cos(turn), 0, math.sin(turn)]), np.array([-math.sin(turn), 0, math.cos(turn)])
    o = np.array([cx, 0, 0])
    r, l = y * .235, R * .62
    stone = lathe([(0, -l / 2), (r * .86, -l / 2), (r * .97, -l * .46), (r, -l * .2), (r * 1.0, l * .25), (r * .93, l * .46), (r * .80, l / 2), (0, l / 2)], 16, c * 1.06, S.ROCK, axis="x", shade=(1.05, 1.05, 1.1, 1, 1, 1.05, 1.0, 1.0))
    mid = o + d * R * .52 + [0, y * .46 + r, 0]
    parts.append(S.place(stone, mid, 1.0, -turn))
    parts.append(rod(o + [0, y * .44, 0], o + [0, y * .985, 0], .040, wood(rng), S.WOOD, 8))
    reach = min((x / 2 - cx) / max(math.cos(turn), .7) - .04, x * .62)
    for s in (-1, 1):
        parts.append(board(o - d * .10 + e * s * (r + .045) + [0, y * .46 + r, 0], o + d * (R * .52 + l * .72) + e * s * (r + .045) + [0, y * .46 + r, 0], .05, .065, wood(rng)))
    for k in (-.06, R * .52 + l * .64):
        parts.append(board(o + d * k + e * -(r + .07) + [0, y * .46 + r, 0], o + d * k + e * (r + .07) + [0, y * .46 + r, 0], .055, .065, wood(rng)))
    parts.append(rod(o + d * (R * .52 + l * .6) + [0, y * .46 + r, 0], o + d * reach + [0, y * .80, 0], .030, wood(rng), S.WOOD, 7))
    a = np.linspace(turn + .9, turn + 4.4, 12)
    grain = np.stack([np.stack([cx + np.cos(a) * R * k, np.full(12, y * .468 + b), np.sin(a) * R * k], -1) for k, b in ((.30, 0), (.52, .020), (.74, .022), (.88, 0))])
    parts.append(sheet(grain, tone(pick(rng, ("bd9a52", "a98a4a", "c7b27a")), rng, .06), S.DIRT, up=(0, 1, 0), angle=80))
    parts += [rod(o + e * -R * .80 + d * .1 + [0, y * .49, 0], o + e * -R * .55 + d * .42 + [0, y * .52, 0], .012, wood(rng), S.WOOD, 5)]
    return tidy(grime(S.join(parts), y * .4, .5), size, 1.03)


def pingpong(size, seed):
    """水泥乒乓球台：厚台板、砖砌的腿，中间立一排砖当球网，漆线磨得断断续续。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("6f8274", "7b8d88", "8d897b")), rng, .06)
    parts = [box(x * .99, y * .12, z * .99, c, S.CONCRETE, (0, y * .80, 0), .020, floor=False)]
    for s in (-1, 1):
        for k in range(5):
            h = y * .74 / 5
            parts.append(box(.36 if k else .44, h * .94, z * .72, tone(pick(rng, ("8a4f38", "7c4735", "96614a")), rng, .08), S.BRICK, (s * x * .31, (k + .5) * h, 0), .010))
    white, top = tone("bdb7a4"), y * .861
    for a, b, d, e in ((0, -.485, .97, .022), (0, .485, .97, .022), (-.487, 0, .020, .97), (.487, 0, .020, .97), (0, 0, .97, .014)):
        n = 6
        for i in range(n):                                          # 漆线一截一截，磨没了几段
            if rng.random() < .82:
                w, q = (d * x / n * rng.uniform(.75, 1.0), e * z if e < .1 else e) if d > e else (d, e * z / n * rng.uniform(.75, 1.0))
                at = (a * x + ((i + .5) / n - .5) * d * x, top + .002, b * z) if d > e else (a * x, top + .002, b * z + ((i + .5) / n - .5) * e * z)
                parts.append(chip(w, .004, .022 if d > e else q, white * rng.uniform(.7, 1.0), S.PAINT, at))
    for i in range(6):
        if rng.random() < .88:
            parts.append(box(.115, y * .10, z / 6 * .90, tone(pick(rng, ("8a4f38", "96614a", "7c4735")), rng, .1), S.BRICK, (rng.normal(0, .006), y * .91, ((i + .5) / 6 - .5) * z * .98), .008, rng.normal(0, .05)))
    if rng.random() < .5:
        at = (rng.choice((-1, 1)) * x * rng.uniform(.18, .38), top + .006, rng.uniform(-.3, .3) * z)
        q = S.join([S.place(lathe([(.075, 0), (.080, .006), (.075, .012), (0, .012)], 10, tone("9a3d30"), S.RUBBER), scale=(1.08, 1, 1)), chip(.10, .018, .026, "8a6a45", S.WOOD, (.12, .008, 0), floor=False)])
        parts.append(S.place(q, at, 1.0, rng.uniform(0, TAU)))
    return tidy(grime(S.join(parts), y * .5, .5), size, 1.02)


def wash_sink(size, seed):
    """水泥洗衣台：一边是水池，一边是带棱的搓板，接了根锈水管，台面搁着肥皂和刷子。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, STONE), rng, .05)
    parts = []
    for u in (-.42, 0, .42):
        parts.append(box(.16, y * .66, z * .80, c * .88, S.CONCRETE, (u * x, y * .33, 0), .02))
    low, top, w = y * .62, y * .90, .075
    for s in (-1, 1):
        parts.append(box(x * .99, top - low, w, c * rng.uniform(.95, 1.05), S.CONCRETE, (0, (low + top) / 2, s * (z / 2 - w / 2 - .005)), .018, floor=False))
    for u in (-.495, .05, .495):
        parts.append(box(w, top - low - (.02 if u == .05 else 0), z - w * 2, c, S.CONCRETE, (u * x - math.copysign(w / 2, u) * (abs(u) > .1), (low + top) / 2 - .005, 0), .016, floor=False))
    parts.append(chip(x * .52, .02, z * .84, tone("5c7a78"), S.GLASS, (-x * .22, low + (top - low) * .58, 0)))
    n = 13                                                          # 搓板：斜着的一道道棱
    u = np.linspace(.085, .465, 2 * n + 1) * x
    h = low + (top - low) * np.linspace(.40, .86, 2 * n + 1) + .016 * (np.arange(2 * n + 1) % 2)
    parts.append(sheet(np.stack([np.stack([u, h, np.full(len(u), s * (z / 2 - w))], -1) for s in (-1, 1)]), c * 1.08, S.CONCRETE, up=(0, 1, 0), angle=20))
    tap = -x * .24
    parts += [rod((tap, low * .2, z * .46), (tap, y * .985, z * .46), .020, "6f5b48", S.RUST, 6), rod((tap, y * .97, z * .46), (tap, y * .97, z * .24), .018, "77746b", S.METAL, 6), rod((tap, y * .97, z * .25), (tap, y * .91, z * .25), .015, "77746b", S.METAL, 6), chip(.07, .012, .014, "77746b", S.METAL, (tap, y * .993, z * .34), floor=False)]
    parts.append(box(.11, .035, .07, tone(pick(rng, ("b9a24e", "9fb0a0")), rng, .05), S.PAINT, (x * .02, top + .018, -z * .455 + .01), .012, rng.uniform(-.3, .3)))
    parts += drape(rng, x * .20, x * .42, top + .012, y * .34, tone(pick(rng, ("7d8fa6", "a9604c", "8c9a86")), rng, .08), .012, -z * .505, 6, 5)
    if rng.random() < .6:
        parts.append(S.place(S.join([lathe([(.15, 0), (.19, .10), (.20, .11), (.185, .11), (.14, .02), (0, .02)], 12, tone(pick(rng, ("9c4a3c", "5a7f92", "b0a888")), rng, .06), S.PAINT, shade=(.7, 1, 1.15, .95, .6, .7))]), (-x * .37, top - .02, -z * .05), 1.0, 0, .05, .12))
    return tidy(grime(S.join(parts), y * .5, .5), size, 1.02)


# ---------------------------------------------------------------- 竹木编织
def bamboo_fence(size, seed):
    """竹篱：粗竹立桩，横着两道篾，竹竿高低不齐地绑上去；有的编成斜格。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, lattice = [], rng.random() < .36
    base = tone(pick(rng, BAMBOO + ("8f8a5c", "8d8676")), rng, .06)
    for u in (-.485, -.02, .485):
        parts += [rod((u * x, 0, 0), (u * x + rng.normal(0, .02), y * .985, rng.normal(0, .015)), .044, base * .78, S.BARK, 7)]
        for h in (.34, .66):
            parts.append(S.place(ring(.049, .012, .90, base * .62, S.BARK, 7, "y"), (u * x, h * y, 0)))
    for h in ((.20, .86) if lattice else (.30, .74)):
        for s in (-1, 1):
            us = np.linspace(-.495, .495, 4) * x
            hs = h * y + rng.normal(0, .012, 4)
            parts += [rod((us[i], hs[i], s * .034), (us[i + 1], hs[i + 1], s * .034), .015, base * (.92 if s < 0 else .8), S.BARK, 4, False) for i in range(3)]
    if lattice:
        n, run = 13, y * .70
        for s in (-1, 1):
            for i in range(n):
                u = (i / (n - 1) - .5) * x * .97
                a, b = u - s * run * .42, u + s * run * .42
                a, b = np.clip([a, b], -x * .485, x * .485)
                if abs(b - a) < .12:
                    continue
                h = run * abs(b - a) / (run * .84)
                lo = y * .18 + (0 if abs(u - s * run * .42) <= x * .485 else run - h)
                parts.append(rod((a, lo, s * .014), (b, lo + h, s * .014), .012, base * rng.uniform(.86, 1.16), S.BARK, 4, False))
        for i in range(20):
            parts.append(rod(((i / 19 - .5) * x * .96, .0, 0), ((i / 19 - .5) * x * .96, y * .20, 0), .012, base * rng.uniform(.8, 1.0), S.BARK, 4, False))
    else:
        n = 30
        for i in range(n):
            if rng.random() < .05:
                continue
            u, h, lean = ((i + .5) / n - .5) * x * .96 + rng.normal(0, .010), y * rng.uniform(.80, .985), rng.normal(0, .022)
            r, c = rng.uniform(.018, .027), base * rng.uniform(.84, 1.20) * (np.array([.86, 1.0, .84]) if rng.random() < .18 else 1)
            s = -1 if i % 2 else 1
            parts.append(rod((u, 0, s * .010), (u + lean, h, s * .012), r, c, S.BARK, 5, True, .9))
        for h in (.30, .74):
            for i in range(6):
                parts.append(chip(.022, .055, .082, "6b5532", S.FABRIC, (((i + .5) / 6 - .5) * x * .94 + rng.normal(0, .03), h * y, 0), 0, 0, rng.choice((-.5, .5)), floor=False))
    return tidy(grime(S.join(parts), .26, .5), size, 1.03)


def wattle(size, seed):
    """菜地边的树枝篱笆：木桩间横着编枝条，豆藤爬上去几处。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    n, parts = 13, []
    us = (np.arange(n) / (n - 1) - .5) * x * .975
    c = tone(pick(rng, ("6f5a43", "7d674c", "665443")), rng, .06)
    for u in us:
        parts.append(rod((u, 0, 0), (u + rng.normal(0, .025), y * rng.uniform(.80, .985), rng.normal(0, .02)), rng.uniform(.019, .027), c * rng.uniform(.8, 1.15), S.BARK, 5, True, .85))
    for k in range(7):
        h, s = y * (.13 + .095 * k), 1 if k % 2 else -1
        a, b = (0, n - 1) if rng.random() < .7 else (int(rng.integers(0, 3)), int(rng.integers(n - 4, n - 1)))
        p = [(us[i], h + rng.normal(0, .012) + .010 * math.sin(i + k), s * (1 if i % 2 else -1) * .036) for i in range(a, b + 1)]
        parts += loop(p, rng.uniform(.012, .018), c * rng.uniform(.85, 1.25), S.BARK, 3)
    for _ in range(int(rng.integers(0, 4))):
        u, color = rng.uniform(-.42, .42) * x, pick(rng, ("6f7f42", "5f7038", "7f8a4c"))
        for i in range(9):
            parts.append(leaf(rng, (u + rng.normal(0, .16), y * rng.uniform(.25, .95), rng.choice((-1, 1)) * .05), rng.uniform(.09, .15), color, None, rng.uniform(-.2, .9)))
    return tidy(grime(S.join(parts), .22, .5), size, 1.03)


def weave(r, h, c, sides=12, body=((.74, 0), (.86, .34), (.95, .66), (.98, .90)), deep=.10, dark=.40, hollow=True):
    """竹篓：往上张开，几道篾箍，口沿一圈粗的，看得见里头。"""
    rows, shade = [], []
    for i, (k, t) in enumerate(body):
        rows += [(r * k * .985, h * t), (r * k * 1.02, h * (t + .035))]
        shade += [.80 + .22 * t, 1.08]
    rows, shade = [(r * body[0][0], 0)] + rows[1:], [.6] + shade[1:]
    rows += [(r * 1.05, h * .955), (r * 1.05, h), (r * .93, h)] + ([(r * body[0][0] * .90, h * deep)] if hollow else [])
    shade += [1.15, 1.22, .95] + ([dark] if hollow else [])
    return staves(lathe(rows, sides, c, S.STRAW, shade=shade, angle=60), sides // 2, .10)


def basket_stack(size, seed):
    """套着摞起来的竹篓：最上面那只敞着口，沾着几片菜叶，脚边滚着一只小的。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    R, h = min(x, z) * .385, y * .44
    n, parts = 4, []
    ox, oz = -x * .08, z * .07
    lean = rng.normal(0, .02, 2)
    for i in range(n):
        lift, c = i * (y * .975 - h) / (n - 1), tone(pick(rng, BAMBOO), rng, .10)
        q = weave(R * rng.uniform(.97, 1.02), h, c, body=((.74, 0), (.86, .34), (.95, .66), (.98, .90)) if i in (0, n - 1) else ((.93, .55), (.98, .88)), hollow=i == n - 1)
        parts.append(S.place(q, (ox + lean[0] * lift, lift, oz + lean[1] * lift), 1.0, rng.uniform(0, TAU), rng.normal(0, .012), rng.normal(0, .012)))
    t = y * .975 - h
    parts.append(disc(R * .68, t + h * .11, "5a4a2f", S.STRAW, 12, (ox + lean[0] * t, oz + lean[1] * t)))
    for _ in range(4):
        parts.append(leaf(rng, (ox + rng.normal(0, .09), t + h * .16, oz + rng.normal(0, .09)), .16, pick(rng, GREENS), None, .15))
    c = tone(pick(rng, BAMBOO), rng, .08)
    q = weave(min(x, z) * .19, y * .24, c, 10)
    a = rng.uniform(-.9, -.4)
    parts.append(S.place(S.join([q, disc(min(x, z) * .13, y * .03, "54462e", S.STRAW, 10)]), (x * .30, min(x, z) * .185, -z * .28), 1.0, a, 0, math.pi / 2 * .94))
    return tidy(grime(S.join(parts), .30, .42), size, 1.03)


def creel(size, seed):
    """渔篓：鼓肚收口，盖子歪在一边，网兜和浮子搭在外头，露出半截鱼尾。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, R = tone(pick(rng, BAMBOO), rng, .09), min(x, z) * .40
    at = np.array([-x * .06, 0, z * .05])
    body = lathe([(R * .80, 0), (R * .98, y * .16), (R * 1.03, y * .32), (R * .95, y * .50), (R * .70, y * .66), (R * .60, y * .71), (R * .68, y * .77), (R * .68, y * .81), (R * .56, y * .81), (R * .50, y * .60)], 14, c, S.STRAW, shade=(.6, .92, 1.0, 1.05, .95, .78, 1.15, 1.22, .85, .30), angle=60)
    parts = [S.place(staves(body, 7, .10), at), disc(R * .52, y * .64, "2e2619", S.STRAW, 10, (at[0], at[2]))]
    for h, k in ((.14, 1.0), (.42, 1.02)):
        parts.append(S.place(ring(R * k, .014, .95, c * 1.18, S.STRAW, 14, "y"), at + [0, y * h, 0]))
    for i in range(int(rng.integers(1, 4))):                        # 鱼尾
        a = rng.uniform(0, TAU)
        silver = tone(pick(rng, ("8f9a98", "7f8a84", "a39a86")), rng, .06)
        q = S.join([sheet(np.array([[(-.035, 0, 0), (.035, 0, 0)], [(-.020, .10, 0), (.020, .10, 0)], [(-.080, .20, 0), (.080, .20, 0)]]), silver * (1 if s < 0 else .85), S.PAINT, up=(0, 0, s)) for s in (-1, 1)])
        parts.append(S.place(q, at + [math.cos(a) * R * .22, y * .72, math.sin(a) * R * .22], 1.0, rng.uniform(0, 3), rng.normal(.2, .2)))
    lid = lathe([(R * .66, 0), (R * .70, .012), (R * .66, .035), (R * .30, .070), (0, .078)], 12, c * 1.06, S.STRAW, shade=(.6, 1.1, 1, 1.08, 1.12), angle=60)
    parts.append(S.place(lid, (x * .22, y * .20, -z * .28), 1.0, .5, -.95))
    net = pick(rng, ("4f6a62", "5f6f58", "6a7280"))
    parts.append(S.place(crumple(rng, x * .52, z * .40, y * .20, net, S.FABRIC, (7, 6)), (x * .17, 0, z * .24), 1.0, rng.uniform(-.4, .4)))
    for i in range(4):
        parts.append(S.place(lathe([(0, -.045), (.034, -.025), (.040, .0), (.034, .025), (0, .045)], 7, tone(pick(rng, ("a8502f", "c1b592", "7a5a3c")), rng, .06), S.PAINT, axis="x", angle=80), (x * rng.uniform(.0, .36), y * rng.uniform(.10, .24), z * rng.uniform(.10, .36)), 1.0, rng.uniform(0, 3)))
    return tidy(grime(S.join(parts), .22, .45), size, 1.04)


def hunter_basket(size, seed):
    """猎人的背篓：两条背带垂在外面，卷毯横捆在口上，搭着一张皮子，插着两根手杖。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, R, h = tone(pick(rng, BAMBOO), rng, .09), min(x, z) * .345, y * .70
    at = np.array([-x * .05, 0, z * .03])
    parts = [S.place(weave(R, h, c, 12, ((.72, 0), (.84, .30), (.93, .60), (.99, .88))), at, (1.12, 1, .94), rng.normal(0, .15)), disc(R * .86, h * .72, "4c4029", S.STRAW, 10, (at[0], at[2]))]
    roll = rolled(rng, x * .74, y * .105, pick(rng, ("7a6a4a", "6b6f52", "8a5444")), 2, False)
    parts.append(S.place(roll, at + [0, h + y * .09, z * .10], 1.0, rng.normal(0, .10)))
    fur = pick(rng, ("7a5638", "8f6a45", "5f4a3a"))
    parts += drape(rng, at[0] - x * .20, at[0] + x * .15, h * 1.03, y * .42, tone(fur, rng, .06), .018, at[2] - R * 1.02, 6, 5, .25, hem=.05)
    parts.append(S.place(crumple(rng, x * .42, z * .40, y * .07, fur, S.FABRIC, (6, 5)), at + [-x * .02, h * .93, -z * .10]))
    for s in (-1, 1):                                               # 背带
        p = [(at[0] + s * R * .5, h * .92, at[2] + R * .92), (at[0] + s * R * .62, h * .62, at[2] + R * 1.12), (at[0] + s * R * .60, h * .30, at[2] + R * 1.05), (at[0] + s * R * .45, h * .10, at[2] + R * .80)]
        parts += loop(p, .018, "5b4330", S.FABRIC, 4)
    for s, l in ((-1, 1.0), (1, .93)):
        parts.append(rod(at + [s * R * .45, h * .2, -R * .1], at + [s * R * (.95 if s > 0 else .8), y * l * .985, R * .15], .013, wood(rng), S.WOOD, 5))
    parts.append(S.place(coil(rng, .10, .028, "a08a5c", 2), (x * .30, 0, -z * .30)))
    return tidy(grime(S.join(parts), .22, .45), size, 1.04)


def coop(size, seed):
    """鸡笼：竹条弯成的拱笼，门帘掀着；或者一只平顶扁竹笼，顶上搁着拾蛋的笸箩。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = tone(pick(rng, BAMBOO), rng, .08), []
    if rng.random() < .55:
        n, r = 9, (z * .47, y * .93)
        for i in range(n):
            u = (i / (n - 1) - .5) * x * .96
            edge = i in (0, n - 1)
            p = arch(u, r, .04, 8)
            parts += loop(p, .015 if edge else .010, c * rng.uniform(.85, 1.15), S.BARK, 3)
        for k in np.linspace(0, math.pi, 8):
            h, w = .04 + math.sin(k) * r[1], math.cos(k) * r[0]
            parts.append(rod((-x * .49, h, w), (x * .49, h, w), .010 if .1 < k < 3 else .017, c * rng.uniform(.85, 1.15), S.BARK, 4, False))
        for s in (-1, 1):                                           # 两头的竖条
            for w in np.linspace(-.72, .72, 6):
                if s > 0 and abs(w) < .3:
                    continue
                parts.append(rod((s * x * .48, .02, w * r[0]), (s * x * .48, .04 + r[1] * math.sqrt(1 - w * w) * .985, w * r[0]), .009, c * rng.uniform(.8, 1.05), S.BARK, 3, False))
        parts.append(S.place(crumple(rng, x * .92, z * .84, .05, "a8894a", S.STRAW, (8, 5)), (0, .012, 0)))
        parts.append(S.place(lathe([(.075, 0), (.10, .04), (.105, .045), (.092, .045), (.06, .014), (0, .014)], 10, tone("7f5a44"), S.PAINT, shade=(.6, 1, 1.15, .9, .5, .6)), (x * rng.uniform(-.3, .3), .03, 0)))
        for _ in range(3):
            parts.append(S.place(lathe([(0, -.030), (.022, -.012), (.024, .006), (0, .032)], 7, tone("d0bfa0", rng, .06), S.PAINT, angle=80), (x * rng.uniform(-.35, .35), .055, z * rng.uniform(-.2, .2)), 1.0, 0, 1.2))
    else:                                                           # 平顶的扁竹笼：四面竹片，当中一扇小门，顶上搁着一只笸箩
        l, d, h = x * .985, z * .975, y * .885
        for t in (.06, .50, .94):
            for s in (-1, 1):
                parts += [chip(l, .045, .030, c * rng.uniform(.9, 1.1), S.WOOD, (0, t * h, s * (d / 2 - .015)), floor=False), chip(.030, .045, d, c * rng.uniform(.9, 1.1), S.WOOD, (s * (l / 2 - .015), t * h, 0), floor=False)]
        n, m, gate = 19, 11, int(rng.integers(5, 11))
        for s in (-1, 1):
            for i in range(n):
                if s < 0 and gate <= i <= gate + 3:
                    continue
                parts.append(chip(.024, h * .90, .012, c * rng.uniform(.8, 1.15), S.WOOD, ((i / (n - 1) - .5) * (l - .05), h * .50, s * (d / 2 - .012)), floor=False))
            parts += [chip(.012, h * .90, .024, c * rng.uniform(.8, 1.1), S.WOOD, (s * (l / 2 - .012), h * .50, (i / (m - 1) - .5) * (d - .05)), floor=False) for i in range(1, m - 1)]
        gx = ((gate + 1.5) / (n - 1) - .5) * (l - .05)              # 门：别着一根竹扦
        parts += [chip(.026, h * .82, .016, c * 1.15, S.WOOD, (gx + s * l * .10, h * .50, -d / 2 - .004), floor=False) for s in (-1, 1)]
        parts += [chip(l * .20, .024, .014, c * 1.12, S.WOOD, (gx, h * t, -d / 2 - .006), floor=False) for t in (.14, .34, .66, .86)]
        parts.append(rod((gx - l * .15, h * .52, -d / 2 - .022), (gx + l * .15, h * .50, -d / 2 - .022), .009, c * .8, S.BARK, 4, False))
        for i in range(m):                                          # 顶面的竹条，一条条看得见缝
            parts.append(chip(l * .985, .016, d / m * .74, c * rng.uniform(.82, 1.15), S.WOOD, (0, h * .985, ((i + .5) / m - .5) * d), floor=False))
        parts.append(S.place(crumple(rng, l * .92, d * .88, .06, "a8894a", S.STRAW, (8, 5)), (0, .012, 0)))
        q = lathe([(.17, 0), (.225, .055), (.232, .078), (.212, .078), (.165, .018), (0, .016)], 15, c * 1.05, S.STRAW, shade=(.6, .95, 1.15, 1.0, .7, .8))
        parts.append(S.place(q, (x * rng.uniform(.02, .10), h * .995, z * rng.uniform(-.05, .05)), 1.0, rng.uniform(0, TAU)))
        for _ in range(4):
            parts.append(S.place(lathe([(0, -.030), (.022, -.012), (.024, .006), (0, .032)], 7, tone("d0bfa0", rng, .06), S.PAINT, angle=80), (x * .06 + rng.normal(0, .06), h * 1.0 + .040, rng.normal(0, .05)), 1.0, 0, 1.2))
    return tidy(grime(S.join(parts), .14, .4), size, 1.04)


def bucket(size, seed):
    """粪桶：木板箍的，两只高耳朵穿着横梁，舀子斜插在里头。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, R, h = wood(rng), min(x, z) * .47, y * .72
    parts = [staves(tub(R * .84, R, h, .028, c, S.WOOD, 16, h * .55, 0, .5), 8, .16), disc(R * .92, h * .62, pick(rng, ("3f3526", "4a3d2a")), S.DIRT, 14)]
    for t in (.16, .74):
        k = R * (.84 + .16 * t)
        parts.append(S.place(ring(k + .010, .020, .955, tone("57483c"), S.RUST, 16, "y"), (0, h * t, 0)))
    for s in (-1, 1):
        parts.append(box(.045, y * .30, .10, c * rng.uniform(.9, 1.1), S.WOOD, (s * R * .955, h + y * .12, 0), .010))
    parts.append(rod((-R * 1.02, y * .945, 0), (R * 1.02, y * .945, 0), .021, wood(rng), S.WOOD, 7))
    a = rng.uniform(-.7, .7)
    parts.append(rod((math.sin(a) * .08, h * .5, .10), (math.sin(a) * R * .95, y * .985, -R * .55), .013, wood(rng), S.WOOD, 5))
    return tidy(grime(S.join(parts), y * .5, .6), size, 1.03)


def feed_drum(size, seed):
    """饲料桶：蓝塑料桶或白铁桶，盖子斜搭着，露出满满一桶料，地上撒了一片。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    R, h, at = min(x, z) * .40, y * .86, np.array([-x * .06, 0, z * .06])
    plastic = rng.random() < .55
    c = tone(pick(rng, ("3f5f78", "4a6a6f", "5f6f4c") if plastic else ("8d8f8a", "7f8078", "93897a")), rng, .06)
    if plastic:
        rows = [(R * .90, 0), (R * .97, .03), (R, h * .10), (R, h * .30), (R * 1.035, h * .33), (R * 1.035, h * .37), (R, h * .40), (R, h * .66), (R * 1.035, h * .69), (R * 1.035, h * .73), (R, h * .76), (R * .97, h * .93), (R * .90, h * .985), (R * .84, h), (R * .78, h * .985), (R * .78, h * .80)]
        shade = (.55, .75, .9, .95, 1.1, 1.05, .8, 1, 1.12, 1.08, .85, 1.05, 1.15, 1.2, .8, .4)
    else:
        rows, shade = [(R * .92, 0), (R * .94, h * .04)], [.55, .9]
        for i in range(9):
            t = .08 + i * .095
            rows += [(R * (.93 + .06 * t), h * t), (R * (.95 + .06 * t), h * (t + .045))]
            shade += [.86, 1.06]
        rows += [(R * 1.03, h * .955), (R * 1.035, h), (R * .97, h), (R * .95, h * .80)]
        shade += [1.1, 1.2, .85, .4]
    parts = [S.place(lathe(rows, 18, c, S.PAINT if plastic else S.METAL, shade=shade), at)]
    feed = tone(pick(rng, ("a8864a", "93743f", "b59a62")), rng, .06)
    parts.append(S.place(lathe([(R * .80, h * .86), (R * .50, h * .92), (0, h * .955)], 14, feed, S.DIRT, shade=(.7, 1, 1.12), angle=80), at))
    if not plastic:
        for s in (-1, 1):
            parts += [S.place(p, at) for p in loop([(s * R * .98, h * .80, -.08), (s * (R + .06), h * .74, -.05), (s * (R + .06), h * .74, .05), (s * R * .98, h * .80, .08)], .012, "6a6a66", S.METAL, 4)]
    lid = lathe([(R * .98, 0), (R * 1.03, .010), (R * 1.03, .040), (R * .96, .050), (R * .60, .062), (0, .066)], 18, c * 1.08, S.PAINT if plastic else S.METAL, shade=(.6, .9, 1, 1.1, 1.05, 1.1))
    parts.append(S.place(lid, at + [x * .12, h + .055, z * .02], (.98, 1, .98), 0, 0, -.16))
    parts.append(S.place(crumple(rng, x * .62, z * .42, .035, "a8864a", S.DIRT, (8, 6)), (x * .15, .0, -z * .27)))
    scoop = S.join([lathe([(.0, 0), (.045, .012), (.055, .07), (.047, .07), (.03, .02)], 8, tone("8a8d8a"), S.METAL, axis="x", shade=(.7, 1, 1.15, .7, .4)), rod((-.12, 0, 0), (.01, 0, 0), .010, "7a5a3c", S.WOOD, 5)])
    parts.append(S.place(scoop, (x * .22, .05, -z * .30), 1.0, rng.uniform(-1, 1)))
    return tidy(grime(S.join(parts), y * .35, .5), size, 1.03)


def grain_bin(size, seed):
    """竹编粮囤：篾席一圈压一圈往上绕，囤里稻谷冒尖，或者扣着一顶草编的尖盖。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, R = tone(pick(rng, BAMBOO), rng, .08), min(x, z) * .465
    parts = [box(x * .84, .07, .10, wood(rng), S.WOOD, (0, .035, s * z * .24), .012) for s in (-1, 1)]
    cover = rng.random() < .5
    top, n = y * (.68 if cover else .84), 5
    rows, shade = [(R * .88, .07)], [.6]
    for i in range(n):
        a, b = .07 + (top - .07) * i / n, .07 + (top - .07) * (i + 1) / n
        k = 1 - .05 * abs(i - 2) / 2
        rows += [(R * k, a + .012), (R * k * .975, b - .006)]
        shade += [1.10, .74]
    rows += [(R * .955, top), (R * .90, top), (R * .86, top - .10)]
    shade += [1.2, 1.0, .5]
    parts.append(staves(lathe(rows, 18, c, S.STRAW, shade=shade, angle=50), 9, .08))
    for t in (.24, .62):
        parts.append(S.place(ring(R * .995, .012, .97, tone("6f5432"), S.FABRIC, 18, "y"), (0, t * top, 0)))
    if cover:
        cone, m = [], 5
        for i in range(m):
            k = 1 - i / m
            cone += [(R * 1.05 * k, top - .03 + (y - top) * (i / m) ** .92 + .02), (R * 1.05 * k * .93, top + (y - top) * (i / m) ** .92 + .035)]
        parts.append(staves(lathe(cone + [(0, y * .985)], 16, tone("a08648", rng, .08), S.STRAW, shade=[.72, 1.12] * m + [1.2], angle=50), 8, .12))
        parts.append(S.place(lathe([(.045, -.03), (.055, 0), (.030, .035), (0, .05)], 7, tone("6f5432"), S.FABRIC, angle=80), (0, y * .955, 0)))
    else:
        parts.append(S.place(lathe([(R * .90, top - .03), (R * .62, top + (y - top) * .48), (R * .28, y * .965), (0, y * .985)], 16, tone(pick(rng, ("bd9a4e", "c7a75c", "b08c46")), rng, .05), S.DIRT, shade=(.7, 1, 1.1, 1.14), angle=80)))
        parts.append(rod((R * .30, top + .02, -R * .2), (R * .62, y * .99, -R * .45), .014, wood(rng), S.WOOD, 5))
    parts.append(S.place(crumple(rng, x * .42, z * .26, .025, "bd9a4e", S.DIRT, (6, 5)), (rng.uniform(-.2, .2) * x, 0, -z * .37)))
    return tidy(grime(wobble(S.join(parts), .003, seed), y * .3, .42), size, 1.03)


def drying_trays(size, seed):
    """晒菜的竹匾：两只大匾斜搁在竹架上，摊着红辣椒、玉米、菜干，底下还塞着一只空的。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, c = [], tone(pick(rng, BAMBOO), rng, .08)
    R, tilt = min(x * .247, z * .485), -.15
    for u in (-.44, .02, .44):
        hi, lo = y * .90, y * .72
        parts += [rod((u * x, 0, z * .40), (u * x, hi, z * .30), .022, c * .9, S.BARK, 5), rod((u * x, 0, -z * .40), (u * x, lo, -z * .30), .022, c * .9, S.BARK, 5), rod((u * x, y * .30, z * .37), (u * x, y * .30, -z * .37), .015, c * .8, S.BARK, 4, False)]
    for w, h in ((.27, .885), (-.27, .735)):
        parts.append(rod((-x * .485, y * h, w * z), (x * .485, y * h, w * z), .021, c, S.BARK, 6))
    for s in (-1, 1):
        k = tone(pick(rng, BAMBOO), rng, .10)
        tray = [staves(lathe([(R * .90, 0), (R * .985, .02), (R, .070), (R * .955, .072), (R * .90, .022), (0, .020)], 18, k, S.STRAW, shade=(.6, .9, 1.18, 1.05, .8, .9), angle=60), 9, .08)]
        what = int(rng.integers(4))
        spots = [(math.cos(i * 2.4) * R * .80 * math.sqrt((i + .5) / 20), .045, math.sin(i * 2.4) * R * .80 * math.sqrt((i + .5) / 20)) for i in range(20)]
        hue = (CHILI, CORN, GREENS, TURNIP)[what]
        tray.append(lathe([(R * .84, .021), (R * .66, .038), (0, .044)], 14, tone(hue[0], rng, .06), S.LEAVES, shade=(.62, .8, .85), angle=80))
        tray += ears(rng, spots, .13 if what == 0 else .15, .017 if what == 0 else .026, hue) if what < 2 else blobs(rng, spots[:15], .055, hue, 5, flat=.45)
        parts.append(S.place(S.join(tray), (s * x * .245, y * .845, 0), 1.0, 0, tilt))
    k = tone(pick(rng, BAMBOO), rng, .10)
    low = lathe([(R * .80, 0), (R * .86, .02), (R * .87, .065), (R * .83, .066), (R * .79, .022), (0, .020)], 16, k * .92, S.STRAW, shade=(.6, .9, 1.15, 1.0, .75, .85), angle=60)
    parts.append(S.place(low, (rng.uniform(-.2, .2) * x, y * .32, 0)))
    return tidy(S.join(parts), size, 1.03)


def veg_crates(size, seed):
    """菜筐：两只木条筐并着，上面斜压一只，白菜、南瓜、萝卜各装各的。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    def one(l, h, d, fill, color):
        out = []
        for s in (-1, 1):
            for t in (.24, .74):
                out += [chip(l, h * .36, .018, color * rng.uniform(.85, 1.1), S.BOARD, (0, t * h, s * (d / 2 - .009)), floor=False), chip(.018, h * .36, d - .036, color * rng.uniform(.85, 1.1), S.BOARD, (s * (l / 2 - .009), t * h, 0), floor=False)]
            for e in (-1, 1):
                out.append(chip(.035, h * 1.03, .035, color * .85, S.WOOD, (s * (l / 2 - .03), h * .515, e * (d / 2 - .03))))
        out.append(chip(l * .95, .01, d * .95, "4a3f2a", S.DIRT, (0, h * .70, 0)))
        nx, nz = max(int(l / .19), 2), max(int(d / .19), 2)
        spots = [(((i + .5) / nx - .5) * l * .86 + rng.normal(0, .012), h * rng.uniform(.84, .98), ((j + .5) / nz - .5) * d * .86 + rng.normal(0, .012)) for i in range(nx) for j in range(nz)]
        return S.join(out + blobs(rng, spots, min(l / nx, d / nz) * .56, fill, 6))
    fills = [(CABBAGE, PUMPKIN, TURNIP, ("9a4a34", "a85a3c"))[i] for i in rng.permutation(4)]
    c, h = tone(pick(rng, ("9c8259", "8a7350", "a68e66")), rng, .06), y * .43
    parts = [S.place(one(x * .47, h, z * .94, fills[i], c), ((i - .5) * x * .495, 0, rng.normal(0, .01)), 1.0, rng.normal(0, .02)) for i in range(2)]
    parts.append(S.place(one(x * .60, h * .92, z * .48, fills[2], c * 1.06), (rng.normal(0, .05), h * 1.06, z * rng.uniform(.05, .16)), 1.0, rng.uniform(-.22, .22)))
    return tidy(grime(S.join(parts), .22, .45), size, 1.03)


def poultry(size, seed):
    """鸡鸭笼：扁竹笼摞了三层，条缝里塞着稻草，沾着几根毛，最上面那层开着盖。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, h = [], y * .985 / 3
    for k in range(3):
        c = tone(pick(rng, BAMBOO + ("8f7a55",)), rng, .08)
        l, d, open_ = x * rng.uniform(.93, .985), z * rng.uniform(.92, .98), k == 2
        q = []
        for t in (.06, .90):
            for s in (-1, 1):
                q += [chip(l, .045, .030, c, S.WOOD, (0, t * h, s * (d / 2 - .015)), floor=False), chip(.030, .045, d, c, S.WOOD, (s * (l / 2 - .015), t * h, 0), floor=False)]
        n, m = 13, 8
        for i in range(n):
            q += [chip(.022, h * .84, .012, c * rng.uniform(.8, 1.15), S.WOOD, ((i / (n - 1) - .5) * (l - .05), h * .48, s * (d / 2 - .012)), floor=False) for s in (-1, 1)]
        for i in range(1, m - 1):
            q += [chip(.012, h * .84, .022, c * rng.uniform(.8, 1.1), S.WOOD, (s * (l / 2 - .012), h * .48, (i / (m - 1) - .5) * (d - .05)), floor=False) for s in (-1, 1)]
        q.append(chip(l * .95, .05, d * .93, tone("8f7747", rng, .1), S.STRAW, (0, h * .13, 0)))
        if open_:
            q.append(S.place(crumple(rng, l * .9, d * .86, .06, "a8894a", S.STRAW, (8, 6)), (0, h * .16, 0)))
            w = l * .52                                             # 盖子掀开半扇，搭在后头
            for i in range(6):
                q.append(chip(w, .012, .040, c * rng.uniform(.85, 1.15), S.WOOD, (-l / 2 + w / 2 + .01, h * .955, ((i + .5) / 6 - .5) * d), floor=False))
            lid = [chip(l * .46, .012, .040, c * rng.uniform(.85, 1.15), S.WOOD, (0, 0, ((i + .5) / 6 - .5) * d * .92), floor=False) for i in range(6)] + [chip(.04, .014, d * .92, c * .8, S.WOOD, (u * l * .40, .013, 0), floor=False) for u in (-.5, .5)]
            q.append(S.place(S.join(lid), (l * .06, h * 1.0, 0), 1.0, rng.normal(0, .06), 0, .04))
            for _ in range(5):
                q.append(leaf(rng, (rng.uniform(0, .40) * l, h * .30, rng.uniform(-.3, .3) * d), .07, "d2cbb8", None, .1))
        parts.append(S.place(S.join(q), (rng.normal(0, .008), k * h, rng.normal(0, .008)), 1.0, rng.normal(0, .02)))
    return tidy(grime(S.join(parts), .22, .45), size, 1.03)


def bamboo_chairs(size, seed):
    """摞着的竹椅：椅面是一条条竹片，靠背微弯，腿一把插一把，最上面搭着件旧褂子。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, w, d = [], x * .40, z * .36
    n, seat = 3, y * .36
    step = (y * .985 - y * .74) / (n - 1)
    for k in range(n):
        c, q, h = tone(pick(rng, BAMBOO), rng, .10), [], seat
        for s in (-1, 1):
            q += [rod((s * w * 1.05, 0 if k == 0 else h - step * 1.6, -d * 1.05), (s * w * .96, h + .02, -d * .95), .024, c, S.BARK, 6)]
            q += [rod((s * w * 1.05, 0 if k == 0 else h - step * 1.6, d * 1.10), (s * w * .95, h, d * .92), .024, c, S.BARK, 6), rod((s * w * .95, h, d * .92), (s * w * .90, y * .74, d * 1.18), .022, c, S.BARK, 6)]
            q.append(rod((s * w * .96, h, -d), (s * w * .96, h, d), .020, c * .95, S.BARK, 5, False))
        q += [rod((-w, h, e * d * .96), (w, h, e * d * .96), .020, c * .95, S.BARK, 5, False) for e in (-1, 1)]
        q += [rod((-w * .92, u, d * v), (w * .92, u, d * v), .018, c * 1.05, S.BARK, 5, False) for u, v in ((y * .735, 1.18), (y * .60, 1.09))]
        if k == n - 1:
            q += [chip(w * 1.86, .012, d * .20, c * rng.uniform(.9, 1.2), S.WOOD, (0, h + .018, (i / 7 - .5) * d * 1.84), floor=False) for i in range(8)]
        q += [chip(.045, y * .30, .010, c * rng.uniform(.9, 1.15), S.WOOD, ((i / 4 - .5) * w * 1.5, y * .56, d * 1.06), 0, .16, floor=False) for i in range(5)]
        parts.append(S.place(S.join(q), (rng.normal(0, .006), k * step, -d * .02 * k), 1.0, rng.normal(0, .02)))
    if rng.random() < .55:
        top = (n - 1) * step + y * .74
        parts += drape(rng, -w * .5, w * .45, top + .015, y * .30, tone(pick(rng, ("4d6478", "5f6b50", "8c5146")), rng, .08), .015, d * 1.08, 6, 4)
    return tidy(grime(S.join(parts), .16, .45), size, 1.04)


def noodle_rack(size, seed):
    """晒面架：两根立柱两道横杆，挂面一绺绺垂下来，下摆参差，地上铺着接碎面的布。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = wood(rng), []
    for s in (-1, 1):
        parts += [rod((s * x * .478, 0, 0), (s * x * .478, y * .97, 0), .030, c, S.WOOD, 6), box(.10, .07, z * .97, c * .85, S.WOOD, (s * x * .478, .035, 0), .012)]
        parts += [rod((s * x * .478, y * .30, 0), (s * x * .478, .07, e * z * .42), .018, c * .9, S.WOOD, 5) for e in (-1, 1)]
    parts.append(rod((-x * .495, y * .945, 0), (x * .495, y * .945, 0), .026, c * 1.1, S.WOOD, 7))
    u = -x * .44
    while u < x * .34:
        w = rng.uniform(.34, .52)
        n = int(w / .034) | 1
        us, drop = np.linspace(u, min(u + w, x * .45), n), y * rng.uniform(.56, .70)
        t = np.linspace(0, 1, 5)
        U, T = np.meshgrid(us, t)
        strand = np.arange(n) % 2
        tail = rng.uniform(-.05, .05, n)
        hue = tone(pick(rng, ("e4d8b4", "ddcfa4", "e8dfc4")), rng, .04) * (1.12 - .30 * strand)[None, :, None] * (1.08 - .12 * T)[..., None]
        for s in (-1, 1):
            Z = s * (.030 + .012 * T) + .010 * np.sin(U * 21 + seed) * T
            g = np.stack([U + .008 * np.sin(T * 6 + U * 9), y * .968 - (drop + tail) * T, Z + s * .010 * strand], -1)
            parts.append(sheet(g, hue, S.FABRIC, up=(0, 0, s), angle=60))
        u += w + rng.uniform(.04, .10)
    parts.append(S.place(crumple(rng, x * .80, z * .92, .018, "b5a888", S.FABRIC, (9, 4)), (0, .0, 0)))
    return tidy(S.join(parts), size, 1.04)


def drying_mat(size, seed):
    """晒谷的竹席：谷子耙出一道道垄，边上卷起一角，放着木耙。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, BAMBOO), rng, .06)
    n, m = 21, 13
    U, V = np.meshgrid(np.linspace(-.495, .495, n), np.linspace(-.49, .49, m))
    curl = np.clip(U - .42, 0, 1) * np.clip(V - .30, 0, 1) * 9
    check = .90 + .16 * ((np.arange(n)[None] + np.arange(m)[:, None]) % 2)
    parts = [sheet(np.stack([U * x, .012 + curl * y, V * z], -1), c * check[..., None], S.STRAW, up=(0, 1, 0), angle=70)]
    a, b, w = -.44, rng.uniform(.18, .36), .40
    k = 25
    U, V = np.meshgrid(np.linspace(a, b, k), np.linspace(-w, w, 7))
    edge = np.minimum(np.minimum(U - a, b - U) * 9, (w - np.abs(V)) * 9).clip(0, 1)
    ridge = np.abs(np.sin((U * x + .05 * np.sin(V * 9 + seed)) * math.pi / .19))
    g = np.stack([(U + .012 * np.sin(V * 11 + seed)) * x, .014 + edge * (.010 + .054 * ridge), V * z], -1)
    hue = tone(pick(rng, ("bd9a4e", "c7a75c", "a9702f", "b9b06a")), rng, .05)
    parts.append(sheet(g, hue * (.72 + .46 * ridge * edge)[..., None], S.DIRT, up=(0, 1, 0), angle=75))
    p, q = np.array([b * x + .10, .035, -z * .34]), np.array([b * x + .22, .045, z * .40])
    parts.append(rod(p, q, .014, wood(rng), S.WOOD, 5))
    parts.append(board(p + [-.19, -.005, 0], p + [.19, -.005, 0], .05, .035, wood(rng)))
    return tidy(S.join(parts), size, 1.02)


# ---------------------------------------------------------------- 木头路障
def log_barricade(size, seed):
    """倒木堵的路：几根连枝带杈的原木摞着，断口还新，缝里夹着枯叶。"""
    from moonwatch_art4_kinds import log, paint
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, bark = [], ("5f4c3a", "6b5642", "574638", "72604a")
    r0 = y * .165
    spots = [(-z * .28, r0, r0), (z * .24, r0 * .95, r0 * .95), (-z * .02, y * .46, y * .150), (rng.uniform(-.1, .1) * z, y * .74, y * .125)]
    for i, (w, h, r) in enumerate(spots):
        l, c = x * rng.uniform(.88, .985), pick(rng, bark)
        lean = rng.normal(0, .05 if i < 2 else .10)
        q = [S.place(paint(log(int(rng.integers(8)), 9, 5), c, .08, rng), scale=(l, 2 * r, 2 * r))]
        for _ in range(int(rng.integers(2, 5))):                    # 残枝：断茬露白
            u, a = rng.uniform(-.42, .42) * l, rng.uniform(-1.9, 1.9) + (0 if i > 1 else .0)
            d = np.array([rng.normal(0, .35), math.cos(a), math.sin(a)])
            k = rng.uniform(.10, .26) if i < 3 else rng.uniform(.12, .20)
            s, e = np.array([u, 0, 0]) + d * r * .8, np.array([u, 0, 0]) + d * (r + k)
            q += [rod(s, e, r * .30, tone(c) * .95, S.BARK, 5, False, .62), rod(e, e + d * .03, r * .19, "b79a68", S.WOOD, 5, True, .5)]
        parts.append(S.place(S.join(q), (rng.normal(0, .02), h, w), 1.0, lean, rng.uniform(0, 1), rng.normal(0, .025)))
    prop = np.array([rng.choice((-1, 1)) * x * .33, 0, 0])
    for s in (-1, 1):
        parts.append(rod(prop + [0, 0, s * z * .46], prop + [0, y * .93, -s * z * .14], .040, wood(rng) * .8, S.BARK, 6, True, .8))
    for _ in range(12):
        parts.append(leaf(rng, (rng.uniform(-.45, .45) * x, y * rng.uniform(.30, .62), rng.uniform(-.35, .35) * z), rng.uniform(.08, .14), pick(rng, ("7a5a34", "6b6a3a", "8a6a3c")), None, rng.uniform(-.3, .5)))
    q = S.join(parts)
    moss = np.clip(np.sin(q.pos[:, 0] * 3 + seed) + .1, 0, 1)[:, None] * np.clip(q.normal[:, 1:2], 0, 1) * (q.cls == S.BARK)[:, None] * .5
    return tidy(grime(q._replace(tint=q.tint * (1 - moss) + linear("66703c") * moss), .30, .5), size, 1.04)


def cheval(size, seed):
    """削尖的原木拒马：一根横木穿着两排斜桩，尖头削得发白，绑着麻绳。"""
    from moonwatch_art4_kinds import log, paint
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = pick(rng, ("6b5642", "72604a", "5f4c3a"))
    parts = [S.place(paint(log(int(rng.integers(8)), 9, 4), c, .06, rng), (0, y * .47, 0), (x * .985, .19, .19))]
    n = 7
    for i in range(n):
        for s in (-1, 1):
            u = ((i + .5 + (.22 if s > 0 else -.0)) / (n + .2) - .5) * x * .95 + rng.normal(0, .02)
            low, high = np.array([u - .02, 0, s * z * rng.uniform(.42, .47)]), np.array([u + rng.normal(0, .03), y * rng.uniform(.88, .985), -s * z * rng.uniform(.40, .47)])
            d = (high - low) / np.linalg.norm(high - low)
            r, k = rng.uniform(.030, .040), tone(c, rng, .14)
            cut = high - d * .17
            parts += [rod(low, cut, r, k, S.BARK, 6, False, .94), rod(cut, high, r * .94, tone("b99b69", rng, .08), S.WOOD, 6, False, .10)]
        parts.append(S.place(lathe([(.100, -.044), (.118, -.030), (.118, .030), (.100, .044)], 9, tone("8f7a4c", rng, .1), S.FABRIC, axis="x", shade=(.7, 1.05, 1.05, .8)), (((i + .55) / (n + .2) - .5) * x * .95, y * .47, 0), 1.0, rng.normal(0, .2)))
    return tidy(grime(S.join(parts), .30, .5), size, 1.04)


def lasso_post(size, seed):
    """套索桩：剥了皮的木桩，桩头刻一圈凹槽，套索绕了几道，活扣垂下来。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, r = wood(rng), min(x, z) * .235
    parts = [staves(lathe([(r * 1.14, 0), (r * 1.02, y * .10), (r, y * .60), (r * .98, y * .78), (r * .78, y * .80), (r * .78, y * .86), (r * .98, y * .88), (r * .96, y * .955), (r * .70, y * .985), (0, y * .985)], 10, c, S.WOOD, shade=(.55, .8, .95, 1, .7, .75, 1.05, 1.1, 1.25, 1.2)), 5, .10)]
    rope = tone(pick(rng, ("a8925e", "93804f", "b39d6a")), rng, .06)
    parts.append(S.place(turns(r * .97, .040, 4, rope), (0, y * .58, 0), 1.0, 0, rng.normal(0, .05), rng.normal(0, .05)))
    a = rng.uniform(-.8, .8) - math.pi / 2
    d, e = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)])
    o = d * (r + .035)
    p = [o + [0, y * .64, 0], o + d * .015 + [0, y * .52, 0]] + [o + d * .02 + e * math.sin(t) * .10 + [0, y * .40 - math.cos(t) * -.12 - .0, 0] for t in np.linspace(0, TAU, 11)]
    parts += loop(p, .013, rope, S.FABRIC, 4)
    parts.append(S.place(coil(rng, min(x, z) * .34, .035, "a8925e", 2), (0, 0, 0)))
    return tidy(grime(S.join(parts), y * .25, .55), size, 1.06)


def door_barricade(size, seed):
    """拆下来的门板堵的路障：两扇旧门横着钉在桌腿上，门环、旧春联的红纸边还在，后面顶着木棍。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = []
    for k, (h0, hh, w, dx, turn) in enumerate(((.02, .50, .93, -.02, .012), (.46, .46, .90, .03, -.03))):
        c = tone(pick(rng, ("7d4a38", "5f6a52", "6b5640", "54626a")), rng, .06)
        l, h = x * w, y * hh
        q = [box(l, h, .045, c, S.PLANKS, (0, h / 2, 0), .010)]
        for u in (-.46, 0, .46):
            q.append(box(.09, h * .98, .030, c * .86, S.WOOD, (u * l, h / 2, -.034), .006, floor=False))
        for t in (.10, .90):
            q.append(box(l * .97, .08, .028, c * .90, S.WOOD, (0, t * h, -.036), .006, floor=False))
        for u in (-.23, .23):
            q.append(box(l * .34, h * .52, .012, c * 1.10, S.PAINT, (u * l, h / 2, -.026), .010, floor=False))
        q += [S.place(ring(.045, .008, .78, tone("8a7a4c"), S.METAL, 12), (l * .05, h * .52, -.060)), tab(.05, .05, "77683f", S.METAL, (l * .05, h * .60, -.056))]
        if rng.random() < .7:                                       # 红纸：撕剩的半截
            q.append(chip(l * rng.uniform(.18, .30), .11, .004, "96382c", S.PAINT, (-l * .24, h * rng.uniform(.35, .65), -.036), 0, 0, rng.normal(0, .04), floor=False))
        parts.append(S.place(S.join(q), (dx * x, h0 * y, -z * .18 + k * .03), 1.0, rng.normal(0, .02), .06, turn))
    for u in (-.36, .05, .40):
        parts += [board((u * x, 0, z * .46), (u * x + rng.normal(0, .06), y * .92, -z * .12), .07, .06, wood(rng)), box(.10, .08, z * .90, wood(rng), S.WOOD, (u * x, .04, 0), .012)]
    parts.append(board((-x * .47, y * .62, z * .10), (x * .46, y * .50, z * .10), .12, .035, wood(rng), S.PLANKS))
    parts.append(S.place(box(x * .42, .05, z * .36, wood(rng), S.PLANKS, b=.010), (x * .20, y * .955, -z * .08), 1.0, .10, 0, .02))
    return tidy(grime(S.join(parts), .34, .5), size, 1.04)


# ---------------------------------------------------------------- 渔网、挑担、独轮车
def net_rack(size, seed):
    """晾网架：横杆上搭着渔网，网眼松松垂着，中间兜下去一块，挂着几只浮子。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = wood(rng), []
    for s in (-1, 1):
        parts += [rod((s * x * .478, 0, 0), (s * x * .478 + rng.normal(0, .02), y * .985, 0), .036, c, S.WOOD, 7), rod((s * x * .478, y * .34, 0), (s * x * .478, .01, z * .46), .022, c * .9, S.WOOD, 5)]
    parts.append(rod((-x * .495, y * .93, 0), (x * .495, y * .945, 0), .024, c * 1.08, S.WOOD, 6))
    net, sag = tone(pick(rng, ("4f6a62", "6a7058", "5f6c78", "7a6a4c")), rng, .06), rng.uniform(.6, .9)
    def at(u, t):
        low = .10 + .05 * math.sin(u * 9 + seed) + .22 * abs(math.sin(u * math.pi * 1.5 + seed))
        return np.array([u * x * .455, y * (.93 - (.93 - low) * t), -.035 - .06 * math.sin(t * 2.6) * sag + .02 * math.sin(u * 14 + t * 5)])
    n, m = 11, 4
    for s in (-1, 1):
        for i in range(-m, n + 1):
            p = []
            for j in range(m + 1):
                u = ((i + (j if s > 0 else m - j)) / n) * 2 - 1
                if -1 <= u <= 1:
                    p.append(at(u, j / m))
            if len(p) > 1:
                parts += loop(p, .0085, net * rng.uniform(.85, 1.15), S.FABRIC, 3)
    p = [at(u, 1.0) for u in np.linspace(-1, 1, 11)]
    parts += loop(p, .012, "8f7a4c", S.FABRIC, 4)
    for i in range(0, 11, 2):
        parts.append(S.place(lathe([(0, -.05), (.030, -.03), (.036, 0), (.030, .03), (0, .05)], 6, tone(pick(rng, ("a8502f", "b9a888", "7a5a3c")), rng, .06), S.PAINT, axis="x", angle=80), p[i]))
    for u in np.linspace(-.9, .9, 7):
        parts.append(chip(.022, .062, .062, "8f7a4c", S.FABRIC, (u * x * .455, y * .938, 0), 0, 0, 0, floor=False))
    return tidy(S.join(parts), size, 1.05)


def peddler(size, seed):
    """货郎担：两只带盖的竹箱挂在扁担两头，插着纸风车和拨浪鼓，盖上摊着针头线脑。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, r = [], min(z * .46, x * .16)
    for s in (-1, 1):
        c, q = tone(pick(rng, ("8a5a3c", "a08a52", "7a4a38")), rng, .08), []
        q.append(staves(lathe([(r * .90, 0), (r * .98, .03), (r, y * .30), (r * .98, y * .44), (r * 1.05, y * .45), (r * 1.05, y * .50), (r * .96, y * .53), (0, y * .54)], 12, c, S.STRAW, shade=(.55, .9, 1, 1, 1.15, 1.2, 1.1, 1.0), angle=60), 6, .10))
        q += [S.place(ring(r * 1.01, .012, .95, c * .7, S.WOOD, 12, "y"), (0, y * t, 0)) for t in (.14, .32)]
        for a in range(4):
            t = a / 4 * TAU + math.pi / 4
            q.append(rod((math.cos(t) * r * 1.02, y * .48, math.sin(t) * r * 1.02), (0, y * .90, 0), .007, "8f7a4c", S.FABRIC, 3, False))
        for i in range(4):                                          # 盖上的小东西
            a, k = rng.uniform(0, TAU), r * rng.uniform(.25, .62)
            q.append(box(.07, .03, .05, tone(pick(rng, ("a4483a", "b39a4c", "4a6f86", "c0b48c", "5f7a55")), rng, .06), S.FABRIC, (math.cos(a) * k, y * .54 + .015, math.sin(a) * k), .008, rng.uniform(0, 3)))
        if s < 0:                                                   # 风车
            q.append(rod((r * .3, y * .5, -r * .2), (r * .45, y * .96, -r * .35), .007, "8a6a45", S.WOOD, 4))
            for i in range(4):
                a = i / 4 * TAU + .3
                p = np.array([[0, 0, 0], [math.cos(a) * .10, math.sin(a) * .10, 0], [math.cos(a + .9) * .075, math.sin(a + .9) * .075, -.02]]) + [r * .45, y * .93, -r * .35 - .012]
                q += [plate(p, pick(rng, ("a4483a", "c2a050", "5a7f92")) if i % 2 else "a4483a", S.PAINT, up=(0, 0, e)) for e in (-1, 1)]
        parts.append(S.place(S.join(q), (s * (x / 2 - r * 1.06), 0, 0), 1.0, rng.uniform(-.3, .3)))
    us = np.linspace(-1, 1, 7)
    p = [(u * (x / 2 - r * .55), y * (.945 - .03 * u * u + .02), 0) for u in us]
    parts += [board(p[i], p[i + 1], .062, .024, tone("8b6b45"), S.WOOD) for i in range(6)]
    return tidy(grime(S.join(parts), .14, .4), size, 1.05)


def wheelbarrow(size, seed):
    """独轮车：一只大木轮立在正中，两边木架，长车把朝后翘，驮着麻袋、草捆或两筐菜。"""
    from moonwatch_art4_kinds import HAY, bale
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, c, ax = y * .42, wood(rng), -x * .12
    parts = [S.place(spoked(round(r, 3), .07), (ax, r, 0), 1.0, 0, 0, rng.uniform(0, 1))]
    deck_, half = y * .46, z * .42
    for s in (-1, 1):
        way = [(-x * .485, deck_ - .02, s * half * .50), (x * .12, deck_, s * half * .58), (x * .34, deck_ + .04, s * half * .72), (x * .49, deck_ + .12, s * half * .82)]
        parts += [rod(way[i], way[i + 1], .030 - .003 * i, c, S.WOOD, 6, True, .95) for i in range(3)]
        parts += [rod((x * .16, 0, s * half * .74), (x * .16, deck_, s * half * .62), .024, c * .9, S.WOOD, 5)]
        parts.append(rod((ax - x * .30, deck_ + .02, s * .075), (ax + x * .22, deck_ + .02, s * .075), .020, c * .9, S.WOOD, 5))
        parts += [rod((ax + u * x, deck_, s * .075), (ax + u * x, deck_ + .3, s * .075), .014, c, S.WOOD, 5) for u in (-.24, -.08, .08)]
        for i in range(4):
            parts.append(box(.095, .022, half * .88, wood(rng, .14), S.PLANKS, (ax + ((i + .5) / 4 - .5) * x * .52, deck_ + .042, s * (half * .54 + .03)), .005))
    parts += [rod((x * .30, deck_ + .02, -half * .74), (x * .30, deck_ + .02, half * .74), .018, c, S.WOOD, 5), rod((ax - x * .26, deck_ - .01, -half), (ax - x * .26, deck_ - .01, half), .020, c, S.WOOD, 5)]
    load, top, room = int(rng.choice(4, p=(.34, .24, .24, .18))), deck_ + .055, y - deck_ - .06
    if load == 0:
        parts += bags(rng, [(ax + u * x, top + room * .32, s * half * .56) for u in (-.13, .13) for s in (-1, 1)], (x * .25, room * .62, half * .74), ("a08a62", "8f7b58", "ad9870"))
    elif load == 1:
        for s in (-1, 1):
            parts.append(S.place(bale(rng, x * .46, room * .80, half * .74, pick(rng, HAY)), (ax, top, s * half * .56)))
    elif load == 2:
        for s, fill in ((-1, CABBAGE), (1, PUMPKIN)):
            parts.append(S.place(basket(rng, half * .40, room * .82, fill), (ax + rng.normal(0, .04), top, s * half * .57)))
    else:
        parts.append(S.place(coil(rng, .14, .04), (ax, top, -half * .55)))
    parts.append(S.place(crumple(rng, .26, .18, .02, "6f5f45"), (x * .02, 0, z * .3)))
    return tidy(grime(S.join(parts), .30, .5), size, 1.04)


def bamboo_cart(size, seed):
    """卖竹器的板车：车上竹篓、筛子、簸箕垒得老高，车把上挂着一串竹笼。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    base = flat_cart((x, 1.0, z), seed - seed % 7 + 3)              # 只要车身，货自己堆
    keep = base.pos[:, 1] < .62
    base = base._replace(tri=base.tri[keep[base.tri].all(1)])
    used, tri = np.unique(base.tri, return_inverse=True)
    parts = [S.Shape(base.pos[used], base.normal[used], base.tint[used], tri.reshape(-1, 3), base.cls[used])]
    top, mid, room = .52, -x * .13, y - .52
    for i, (u, w, r, n) in enumerate(((-.62, -.24, .27, 3), (-.02, .20, .29, 2), (.52, -.16, .25, 3), (-.50, .34, .22, 2))):
        for k in range(n):
            c = tone(pick(rng, BAMBOO), rng, .10)
            h = room * (.50 if i != 1 else .60)
            q = weave(r, h, c, 11, ((.74, 0), (.88, .40), (.98, .88)) if k in (0, n - 1) else ((.92, .60), (.98, .88)), hollow=k == n - 1)
            parts.append(S.place(q, (mid + u, top + k * (room * .96 - h) / max(n - 1, 1), w * z), 1.0, rng.uniform(0, TAU), rng.normal(0, .03), rng.normal(0, .03)))
        parts.append(disc(r * .70, top + (room * .96 - h) + h * .12, "54462e", S.STRAW, 11, (mid + u, w * z)))
    for i in range(4):                                              # 斜靠的筛子
        c = tone(pick(rng, BAMBOO), rng, .10)
        q = lathe([(.24, 0), (.26, .01), (.262, .045), (.245, .045), (.235, .014), (0, .012)], 14, c, S.STRAW, shade=(.6, .95, 1.18, 1.0, .75, .9), angle=60)
        parts.append(S.place(q, (mid + .10 + i * .05, top + .24, -z * .41 + i * .02), 1.0, .08 * i, -1.25))
    return tidy(S.join(parts), size, 1.04)


# ---------------------------------------------------------------- 摊子、小庙、课桌
def awning(rng, x, z, front, back, colors, stripes=9, sag=.05, hang=.13, at=(0.0, 0.0)):
    """条纹雨棚：布面往下坠一点，前沿垂着波浪边。"""
    n, m = stripes * 2, 5
    u, t = np.meshgrid(np.linspace(-.5, .5, n + 1), np.linspace(0, 1, m + 1))
    y = front + (back - front) * t - sag * np.sin(t * math.pi) * (.65 + .35 * np.cos(u * TAU * 1.5 + rng.uniform(0, 6)))
    g = np.stack([at[0] + u * x, y, at[1] + (t - .5) * z], -1)
    a, b = tone(colors[0], rng, .05), tone(colors[1], rng, .05)
    parts = []
    for k in range(stripes):
        c = a if k % 2 == 0 else b
        q = g[:, 2 * k:2 * k + 3]
        fade = (.92 + .16 * t[:, 2 * k:2 * k + 3])[..., None]
        parts += [sheet(q, c * fade, S.FABRIC, up=(0, 1, 0), angle=70), sheet(q - [0, .012, 0], c * .55, S.FABRIC, up=(0, -1, 0), angle=70)]
        e = q[0]
        drop = np.array([.80, 1.0, .80])[:, None] * [0, -hang, 0]
        parts += [sheet(np.stack([e + drop + [0, 0, -.012], e]), c * .95, S.FABRIC, up=(0, 0, -1)), sheet(np.stack([e + drop + [0, 0, -.008], e + [0, 0, .004]]), c * .6, S.FABRIC, up=(0, 0, 1))]
    return parts


STRIPES = (("8a4a3c", "c2b797"), ("4c6f66", "bdb596"), ("4f6a80", "c0b89c"), ("a9803c", "c4bb9f"))


def goods(rng, x0, x1, z, y, kinds=None):
    """摊面上摆的货：一筐筐、一摞摞。"""
    out, u = [], x0
    while u < x1 - .16:
        k = int(rng.integers(5)) if kinds is None else pick(rng, kinds)
        w = rng.uniform(.24, .34)
        c = u + w / 2
        if k == 0:
            out.append(S.place(basket(rng, w * .46, .15, (CABBAGE, PUMPKIN, TURNIP)[int(rng.integers(3))]), (c, y, z + rng.normal(0, .03))))
        elif k == 1:
            out += [box(w * .86, .05, .20, tone(pick(rng, ("8c5146", "4d6478", "9a927c", "6f7a55")), rng, .08), S.FABRIC, (c + rng.normal(0, .006), y + .025 + i * .048, z), .016, rng.normal(0, .06)) for i in range(int(rng.integers(3, 6)))]
        elif k == 2:
            for i in range(3):
                out.append(S.place(lathe([(.045, 0), (.062, .05), (.060, .13), (.036, .16), (.040, .19), (0, .19)], 9, tone(pick(rng, ("6b4a30", "5f6a58", "8a6a4a")), rng, .08), S.PAINT, shade=(.6, .95, 1.05, .85, 1.15, .7)), (c + (i - 1) * .11, y, z + (.06 if i == 1 else -.04))))
        elif k == 3:
            out.append(S.place(crate_low(rng, w * .92, .11, .26), (c, y, z)))
        else:
            out += [S.place(lathe([(.10, 0), (.13, .035), (.125, .04), (.08, .012), (0, .012)], 12, tone(pick(rng, ("b9b29c", "7f9098", "a98a5c")), rng, .06), S.PAINT, shade=(.6, 1, 1.15, .7, .8)), (c, y + .022 * i, z)) for i in range(4)]
        u += w + rng.uniform(.03, .08)
    return out


def crate_low(rng, x, h, z):
    """浅木盘，码着果子。"""
    c, out = tone(pick(rng, ("9c8259", "8a7350")), rng, .06), []
    for s in (-1, 1):
        out += [chip(x, h, .014, c, S.BOARD, (0, h / 2, s * z / 2), floor=False), chip(.014, h, z, c, S.BOARD, (s * x / 2, h / 2, 0), floor=False)]
    out.append(chip(x * .97, .01, z * .97, "4a3f2a", S.DIRT, (0, h * .45, 0)))
    n, m = 4, 3
    hue = pick(rng, (("a8472e", "b5562f"), ("c08a34", "b87c2c"), ("7f8a4c", "93994f")))
    return S.join(out + blobs(rng, [(((i + .5) / n - .5) * x * .88, h * .85, ((j + .5) / m - .5) * z * .86) for i in range(n) for j in range(m)], x / n * .46, hue, 5))


def stall(size, seed):
    """集市摊棚：四根竹柱撑一面条纹布棚，长案上摆满货，檐下吊着干货和一盏灯。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    colors, parts = STRIPES[int(rng.integers(4))], []
    front, back = y * .82, y * .955
    for s in (-1, 1):
        for e, h in ((-1, front), (1, back)):
            c = tone(pick(rng, BAMBOO + ("7a5a3c",)), rng, .08)
            parts.append(rod((s * x * .465, 0, e * z * .455), (s * x * .465, h, e * z * .455), .032, c, S.BARK, 6))
            parts.append(box(.16, .07, .16, tone("857f73"), S.CONCRETE, (s * x * .465, .035, e * z * .43), .015))
        parts.append(rod((s * x * .465, front, -z * .455), (s * x * .465, back, z * .455), .022, tone(pick(rng, BAMBOO)), S.BARK, 5))
    for e, h in ((-1, front), (1, back)):
        parts.append(rod((-x * .49, h, e * z * .455), (x * .49, h, e * z * .455), .024, tone(pick(rng, BAMBOO)), S.BARK, 6))
    parts += awning(rng, x * .985, z * .985, front + .03, back + .03, colors)
    top = y * .335
    parts += deck(rng, x * .88, z * .46, top, 4, .035, at=(0, -z * .20))
    for u in (-.40, .40):
        for w in (-.38, -.03):
            parts.append(box(.06, top - .03, .06, wood(rng), S.WOOD, (u * x, (top - .03) / 2, w * z), .008))
    parts += drape(rng, -x * .43, x * .43, top - .01, top * .70, tone(colors[0], rng, .06) * .9, .018, -z * .425, 13, 4)
    parts += goods(rng, -x * .42, x * .42, -z * .27, top) + goods(rng, -x * .40, x * .38, -z * .09, top, (1, 2, 4))
    for i in range(5):                                              # 吊着的辣椒串、玉米
        u = rng.uniform(-.42, .42) * x
        parts.append(rod((u, front, -z * .44), (u, front - .10, -z * .44), .004, "8f7a4c", S.FABRIC, 3, False))
        hue = CHILI if i % 2 else CORN
        for k in range(5):
            q = ears(rng, [(0, 0, 0)], .11, .020, hue)[0]
            parts.append(S.place(q, (u + rng.normal(0, .02), front - .13 - k * .045, -z * .44), 1.0, rng.uniform(0, 6), 0, 1.1))
    parts.append(S.place(crumple(rng, x * .5, z * .3, .02, "8f7747", S.STRAW), (rng.uniform(-.2, .2) * x, 0, z * .2)))
    return tidy(grime(S.join(parts), .24, .45), size, 1.05)


def stall_frame(size, seed):
    """收了一半的摊棚：竹架子还立着，篷布只剩半边搭着，案板空了，竹筐倒扣在上面。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, front, back = [], y * .84, y * .955
    side = rng.choice((-1, 1))
    for s in (-1, 1):
        for e, h in ((-1, front), (1, back)):
            parts.append(rod((s * x * .465, 0, e * z * .455), (s * x * .465 + rng.normal(0, .015), h + .06, e * z * .455), .032, tone(pick(rng, BAMBOO + ("7a5a3c",)), rng, .08), S.BARK, 6))
            parts.append(S.place(ring(.042, .030, .80, tone("8f7a4c"), S.FABRIC, 7, "y"), (s * x * .465, h, e * z * .455)))
    for e, h in ((-1, front), (1, back)):
        parts.append(rod((-x * .495, h, e * z * .455), (x * .495, h + rng.normal(0, .02), e * z * .455), .024, tone(pick(rng, BAMBOO), rng, .08), S.BARK, 6))
    for u in (-.465, -.16, .16, .465):
        parts.append(rod((u * x, front + .02, -z * .49), (u * x, back + .02, z * .49), .018, tone(pick(rng, BAMBOO), rng, .08), S.BARK, 5))
    n, m = 9, 6                                                     # 剩下的半边篷布，一角耷拉着
    u, t = np.meshgrid(np.linspace(.02, .50, n), np.linspace(0, 1, m))
    k = np.linspace(0, 1, n)[None]
    Y = front + (back - front) * t + .035 - .05 * np.sin(t * math.pi) * np.sin(k * math.pi) - np.clip(.22 - k, 0, 1) * (1 - t) * 1.6
    g = np.stack([side * u * x, Y, (t - .5) * z * .97], -1)
    c = tone(pick(rng, ("5a7284", "6d7356", "857a5b", "7a5a4c")), rng, .06) * (.86 + .20 * np.sin(k * 9 + t * 4))[..., None]
    parts += [sheet(g, c, S.FABRIC, up=(0, 1, 0), angle=75), sheet(g - [0, .012, 0], c * .55, S.FABRIC, up=(0, -1, 0), angle=75)]
    e = g[0]
    parts += [sheet(np.stack([e + [0, -.16, -.015], e]), c[:2] * .95, S.FABRIC, up=(0, 0, -1)), sheet(np.stack([e + [0, -.16, -.010], e + [0, 0, .004]]), c[:2] * .6, S.FABRIC, up=(0, 0, 1))]
    top = y * .33
    parts += deck(rng, x * .86, z * .44, top, 4, .035, at=(0, -z * .16), short=.10)
    for a in (-.38, .38):
        parts += [rod((a * x, 0, -z * .36), (a * x, top - .02, -z * .10), .024, wood(rng), S.WOOD, 5), rod((a * x, 0, z * .04), (a * x, top - .02, -z * .24), .024, wood(rng), S.WOOD, 5)]
    parts.append(S.place(weave(.24, .26, tone(pick(rng, BAMBOO), rng, .08), 11), (-side * x * .22, top, -z * .15), 1.0, rng.uniform(0, 6)))
    parts.append(disc(.17, top + .03, "54462e", S.STRAW, 11, (-side * x * .22, -z * .15)))
    parts.append(S.place(rolled(rng, x * .46, .085, "a08a62", 2, False), (side * x * .16, top + .085, -z * .12), 1.0, rng.normal(0, .15)))
    parts.append(S.place(coil(rng, .16, .035, "a08a5c", 3), (side * x * .30, 0, z * .24)))
    return tidy(grime(S.join(parts), .24, .45), size, 1.05)


def scale_stall(size, seed):
    """过秤的摊子：木案上支着杆秤，一头秤盘一头秤砣，旁边账本算盘和半袋谷。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    top, parts = y * .62, []
    parts += deck(rng, x * .985, z * .94, top, 4, .04)
    for u in (-.42, .42):
        for w in (-.36, .36):
            parts.append(box(.065, top - .035, .065, wood(rng), S.WOOD, (u * x, (top - .035) / 2, w * z), .010))
        parts.append(chip(.05, .05, z * .70, wood(rng), S.WOOD, (u * x, top * .28, 0), floor=False))
    parts.append(chip(x * .84, .08, .03, wood(rng), S.WOOD, (0, top - .075, -z * .36), floor=False))
    post = np.array([-x * .06, 0, z * .22])
    parts += [rod(post + [0, top, 0], post + [0, y * .985, 0], .020, "5f4632", S.WOOD, 6), S.place(lathe([(.09, 0), (.08, .025), (0, .03)], 10, tone("5f4632"), S.WOOD), post + [0, top, 0]), rod(post + [0, y * .97, 0], post + [0, y * .97, -z * .22], .014, "5f4632", S.WOOD, 5)]
    o = post + [0, y * .925, -z * .20]
    a, b = o + [-x * .30, .035, 0], o + [x * .36, -.045, 0]
    parts += [rod(a, b, .012, "6f4a30", S.WOOD, 6, True, .7), rod(o, o + [0, .055, 0], .004, "a08a5c", S.FABRIC, 3, False)]
    pan = a + [0, -.27, 0]
    for t in range(3):
        k = t / 3 * TAU + .4
        parts.append(rod(a, pan + [math.cos(k) * .125, .02, math.sin(k) * .125], .004, "8a7a4c", S.METAL, 3, False))
    parts.append(S.place(lathe([(0, -.01), (.09, .0), (.135, .028), (.128, .030), (.08, .008), (0, .004)], 14, tone("a58a4c"), S.METAL, shade=(.6, .8, 1.15, 1.1, .85, .95)), pan))
    parts += blobs(rng, [pan + [rng.normal(0, .04), .03, rng.normal(0, .04)] for _ in range(5)], .032, CORN, 5)
    w = a + (b - a) * .80
    parts += [rod(w, w + [0, -.13, 0], .004, "a08a5c", S.FABRIC, 3, False), S.place(lathe([(0, -.045), (.030, -.040), (.036, -.01), (.022, .028), (.010, .036), (0, .036)], 9, tone("3f3d3b"), S.METAL, shade=(.6, .8, 1, 1.1, 1, 1)), w + [0, -.16, 0])]
    parts += [box(.20, .018, .15, tone("b7ae98"), S.PAINT, (x * .28, top + .010, -z * .22), .004, .2), box(.20, .012, .15, tone("54657a"), S.PAINT, (x * .28 + .01, top + .024, -z * .215), .004, .26)]
    parts.append(S.place(box(.24, .025, .11, tone("5f3f2c"), S.WOOD, b=.006), (x * .30, top + .013, z * .10), 1.0, -.2))
    for i in range(7):
        parts.append(S.place(rod((0, .030, -.045), (0, .030, .045), .010, "2f2723", S.PAINT, 5), (x * .30 + (i - 3) * .031, top + .012, z * .10 + (i - 3) * .006), 1.0, -.2))
    parts += bags(rng, [(-x * .33, top + .10, z * .10)], (.34, .20, .24), ("a08a62", "8f7b58"))
    parts.append(S.place(basket(rng, .17, .24, TURNIP if rng.random() < .5 else CABBAGE), (x * .22, 0, 0)))
    return tidy(grime(S.join(parts), .22, .45), size, 1.04)


def shrine(size, seed):
    """田头的土地庙：石座砖墙，小瓦顶两头起翘，门楣挂着褪色的红布，香炉里插着残香。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    stone, wall, tile = tone(pick(rng, STONE), rng, .05), tone(pick(rng, ("a69a82", "9c6a4e", "b0a68e")), rng, .05), tone(pick(rng, ("565c5c", "4f5653", "62605a")), rng, .05)
    parts = [box(x * .96, y * .12, z * .94, stone, S.CONCRETE, (0, y * .06, 0), .025), box(x * .78, y * .07, z * .78, stone * 1.06, S.CONCRETE, (0, y * .155, z * .04), .02)]
    h0, h1, w, d = y * .19, y * .60, x * .62, z * .56
    cz, t = z * .08, .10
    for s in (-1, 1):
        parts.append(box(t, h1 - h0, d, wall, S.PLASTER, (s * (w - t) / 2, (h0 + h1) / 2, cz), .012))
        parts.append(rod((s * w * .40, h0, cz - d * .56), (s * w * .40, h1, cz - d * .56), .035, "8a3d2c", S.PAINT, 8))
        parts.append(chip(.075, (h1 - h0) * .74, .006, "9a3a2c", S.PAINT, (s * w * .43, (h0 + h1) / 2 - .01, cz - d * .5 - .008), floor=False))
    parts += [chip(w - t * 1.5, h1 - h0, .06, wall * .55, S.PLASTER, (0, (h0 + h1) / 2, cz + d / 2 - .04)), chip(w - t, .012, d, stone * .8, S.CONCRETE, (0, h0 + .006, cz)), box(w * 1.02, .09, .08, tone("6b3a2a"), S.PAINT, (0, h1 - .045, cz - d * .52), .010, floor=False)]
    for s, c in ((-1, "8a6a4c"), (1, "77605a")):                    # 土地公、土地婆
        parts.append(S.place(lathe([(.075, 0), (.080, .06), (.062, .15), (.030, .175), (.046, .205), (.044, .245), (.022, .27), (0, .275)], 9, tone(c, rng, .06), S.PAINT, shade=(.6, .9, 1, .8, 1.15, 1.15, 1, .9)), (s * w * .17, h0, cz + d * .16)))
    parts += drape(rng, -w * .46, w * .46, h1 - .03, y * .10, tone("97392c", rng, .06), .012, cz - d * .58, 11, 3, hem=.03)
    half, over, ridge = z * .47, x * .485, y * .90                 # 瓦顶：两坡微凹，檐角起翘
    n, m = 23, 5
    for s in (-1, 1):
        u, v = np.meshgrid(np.linspace(-1, 1, n), np.linspace(0, 1, m))
        lift = .085 * np.abs(u) ** 5 * v
        Y = ridge - (ridge - h1 - .01) * (v ** .80) + lift + .016 * (np.arange(n) % 2)[None]
        Z = cz * (1 - v) + s * v * half + cz * v * .3
        g = np.stack([u * over * (.94 + .06 * v), Y, Z], -1)
        hue = tile * ((.86 + .24 * (np.arange(n) % 2))[None] * (1.06 - .10 * v) * (1 + .06 * np.sin(np.arange(n) * 3.1 + seed)[None]))[..., None]
        parts.append(sheet(g, hue, S.ROOFTILE, up=(0, .6, s), angle=25))
        parts.append(sheet(g[[0, 2, 4]][:, ::2] - [0, .035, 0], tile * .4, S.WOOD, up=(0, -1, 0)))
        parts.append(sheet(np.stack([g[-1] - [0, .035, 0], g[-1]]), tile * .8, S.ROOFTILE, up=(0, 0, s)))
    us = np.linspace(-1, 1, 9)
    p = [(a * over * .93, ridge + .025 + .075 * abs(a) ** 4, cz) for a in us]
    parts += [rod(p[i], p[i + 1], .038, tile * 1.12, S.ROOFTILE, 6) for i in range(8)]
    for s in (-1, 1):                                               # 山墙的三角
        parts.append(plate([(s * w * .49, h1 - .005, cz - d * .5), (s * w * .49, h1 - .005, cz + d * .5), (s * w * .49, ridge - .07, cz)], wall * .95, S.PLASTER, up=(s, 0, 0)))
    at = np.array([0, y * .19, -z * .33])
    parts.append(S.place(lathe([(.055, 0), (.045, .02), (.085, .055), (.095, .10), (.080, .10), (.06, .085), (0, .085)], 10, tone("5f5a50"), S.CONCRETE, shade=(.6, .7, .95, 1.15, .9, .5, .6)), at))
    for i in range(5):
        a = rng.uniform(0, TAU)
        parts.append(rod(at + [math.cos(a) * .03, .08, math.sin(a) * .03], at + [math.cos(a) * .045, rng.uniform(.13, .22), math.sin(a) * .045], .004, "8a3d2c", S.WOOD, 3, False))
    for s in (-1, 1):
        parts.append(S.place(lathe([(.05, 0), (.065, .02), (.060, .024), (.035, .01), (0, .01)], 9, tone("b5ac94"), S.PAINT, shade=(.6, 1.1, 1, .6, .7)), at + [s * .20, 0, .02]))
        parts += blobs(rng, [at + [s * .20 + rng.normal(0, .01), .035, .02]], .032, ("b5562f", "c08a34"), 6)
    return tidy(grime(S.join(parts), y * .24, .5), size, 1.04)


def desks(size, seed):
    """搬出来的课桌：四张木桌叠着，上头的桌腿朝天，抽斗敞着，倒插着两把椅子。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    def desk(c, w, d, h):
        q = [box(w, .032, d, c, S.PLANKS, (0, h - .016, 0), .008), chip(w * .92, .014, d * .90, c * .62, S.PLANKS, (0, h - .15, 0), floor=False)]
        q += [chip(.016, .13, d * .90, c * .85, S.PLANKS, (s * w * .46, h - .095, 0), floor=False) for s in (-1, 1)] + [chip(w * .92, .13, .016, c * .85, S.PLANKS, (0, h - .095, d * .44), floor=False)]
        q += [chip(.040, h - .03, .040, c * .78, S.WOOD, (s * w * .45, (h - .03) / 2, e * d * .43)) for s in (-1, 1) for e in (-1, 1)]
        q += [chip(.028, .028, d * .84, c * .75, S.WOOD, (s * w * .45, .13, 0), floor=False) for s in (-1, 1)] + [chip(w * .88, .028, .028, c * .75, S.WOOD, (0, .13, d * .43), floor=False)]
        return S.join(q)
    colors, h = ("8a6b45", "7a5f42", "6f6a52", "94754c"), y * .52
    w, d = x * .47, z * .44
    parts = []
    for i in (-1, 1):
        for j in (-1, 1):
            if (i, j) != (1, -1) or rng.random() < .6:
                parts.append(S.place(desk(tone(pick(rng, colors), rng, .08), w, d, h), (i * x * .245, 0, j * z * .245), 1.0, rng.normal(0, .04) + (math.pi if j < 0 else 0)))
    for i in range(int(rng.integers(1, 3))):                        # 倒扣在上面，腿朝天
        q = S.place(desk(tone(pick(rng, colors), rng, .08), w, d, h), (0, 0, 0), 1.0, 0, 0, math.pi)
        parts.append(S.place(q, ((-1 if i == 0 else 1) * x * .235, h * 2 * .955, z * (.20 if i == 0 else -.14)), (1, .92, 1), rng.normal(0, .12)))
    c = tone(pick(rng, colors), rng, .08)
    chair = [box(.36, .028, .34, c, S.PLANKS, (0, .40, 0), .006)] + [chip(.034, .40, .034, c * .8, S.WOOD, (s * .155, .20, e * .145)) for s in (-1, 1) for e in (-1, 1)] + [chip(.034, .38, .034, c * .8, S.WOOD, (s * .155, .60, .145)) for s in (-1, 1)] + [chip(.32, .08, .018, c, S.PLANKS, (0, t, .145), floor=False) for t in (.74, .60)]
    parts.append(S.place(S.join(chair), (x * .20, h + .40, -z * .22), 1.0, rng.uniform(-.5, .5), 0, math.pi))
    parts.append(S.place(crumple(rng, .3, .22, .02, "b7ae98", S.PAINT, (5, 4)), (-x * .22, h + .002, -z * .24)))
    return tidy(grime(S.join(parts), .20, .4), size, 1.05)


# ---------------------------------------------------------------- 托盘与兽笼
def pallet(rng, x, z, h, whole=True, color=None):
    """木托盘：六条面板、三根梁、三条底板。whole=False 只画压在下面看得见的边。"""
    c = tone(color or pick(rng, ("a08762", "8d7655", "b09a72", "857a68")), rng, .08)
    q = [chip(.095, h * .62, z * .985, c * rng.uniform(.8, .95), S.WOOD, (u * (x - .10), h * .47, 0), floor=False) for u in (-.5, 0, .5)]
    n = 6
    for i in range(n):
        if whole or i in (0, n - 1):
            if whole and rng.random() < .07:
                continue
            q.append(chip(x * .99, h * .17, z / n * .80, c * rng.uniform(.84, 1.16), S.PLANKS, (rng.normal(0, .004), h * .90, ((i + .5) / n - .5) * z * .985), rng.normal(0, .006), floor=False))
    q += [chip(x * .99, h * .15, z * .12, c * rng.uniform(.75, .95), S.PLANKS, (0, h * .08, e * z * .435)) for e in (-1, 1)]
    return S.join(q)


def pallets(size, seed):
    """摞着的托盘：一层层错着边，新旧不一，最上面那只断了根条，扔着一副手套。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    n = 7
    h, parts = y * .985 / n, []
    for i in range(n):
        q = pallet(rng, x * .975, z * .975, h * .97, i == n - 1, pick(rng, (None, None, None, "55697a", "7f4f3c")) if i else None)
        parts.append(S.place(q, (rng.normal(0, .010), i * h, rng.normal(0, .010)), 1.0, rng.normal(0, .015) + (rng.normal(0, .05) if i == n - 1 else 0)))
    if rng.random() < .5:
        parts.append(S.place(crumple(rng, .22, .15, .035, pick(rng, ("9a8f78", "6f7a5f", "8a4f3c")), S.FABRIC, (5, 4)), (rng.uniform(-.3, .3), y * .985, rng.uniform(-.3, .3)), 1.0, rng.uniform(0, 3)))
    return tidy(grime(S.join(parts), .26, .45), size, 1.03)


def ash_pallet(size, seed):
    """半埋在灰里的托盘：一角翘着，灰漫过了半边。"""
    from moonwatch_art4_kinds import mound, paint
    rng = np.random.default_rng(seed)
    x, y, z = size
    q = pallet(rng, x * .95, z * .95, .15, True, pick(rng, ("8f8675", "857a68", "7d7466")))
    a, b = rng.choice((-1, 1)) * rng.uniform(.06, .11), rng.uniform(.03, .08)
    parts = [S.place(q, (0, y * .12, 0), 1.0, rng.normal(0, .1), b, a)]
    parts.append(S.place(paint(mound(seed % 6, S.DIRT), "98948b", .05, rng), (-math.copysign(x * .22, a) * -1, -.01, z * .12), (x * .92, y * .62, z * .98), rng.uniform(0, TAU)))
    return tidy(S.join(parts), size, 1.05)


def cage(size, seed):
    """空兽笼：角钢架焊着竖栅，笼门开着，底板上压着干草，水盆翻了，挂着一把锁。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("4a5349", "55524b", "5f4a3c", "44505a")), rng, .06)
    hx, hz, parts = x * .485, z * .48, []
    parts += deck(rng, x * .95, z * .92, .12, 7, .035, ("6f5a43", "7d674c", "665443"), along="z", b=0)
    for t in (.035, y * .985 - .025):
        parts += [chip(x * .98, .05, .05, c, S.METAL, (0, t, s * hz), floor=False) for s in (-1, 1)] + [chip(.05, .05, z * .94, c, S.METAL, (s * hx, t, 0), floor=False) for s in (-1, 1)]
    parts += [chip(.05, y * .97, .05, c, S.METAL, (s * hx, y * .49, e * hz)) for s in (-1, 1) for e in (-1, 1)]
    r, bar_ = .0105, lambda a, b: rod(a, b, .0105, c * rng.uniform(.9, 1.25), S.METAL, 4, False)
    n, m = 14, 9
    for i in range(1, n):
        u = (i / n - .5) * 2 * hx
        parts.append(bar_((u, .06, hz), (u, y * .96, hz)))
        parts.append(bar_((u, y * .965, -hz), (u, y * .965, hz)))
        if not -.10 * x < u < .30 * x:
            parts.append(bar_((u, .06, -hz), (u, y * .96, -hz)))
    for i in range(1, m):
        w = (i / m - .5) * 2 * hz
        parts += [bar_((s * hx, .06, w), (s * hx, y * .96, w)) for s in (-1, 1)]
    parts += [chip(x * .97, .030, .020, c, S.METAL, (0, y * .5, s * hz), floor=False) for s in (1,)] + [chip(.020, .030, z * .92, c, S.METAL, (s * hx, y * .5, 0), floor=False) for s in (-1, 1)]
    for u in (-.115, .315):
        parts.append(chip(.035, y * .93, .035, c * 1.05, S.METAL, (u * x, y * .49, -hz), floor=False))
    w, h, a = x * .40, y * .86, rng.uniform(.35, 1.2)               # 掀进笼里的门
    door = [chip(w, .030, .025, c * 1.1, S.METAL, (w / 2, t, 0), floor=False) for t in (.02, h)] + [chip(.030, h, .025, c * 1.1, S.METAL, (u, h / 2, 0), floor=False) for u in (.015, w - .015)] + [rod((w * i / 6, 0, 0), (w * i / 6, h, 0), .010, c * 1.1, S.METAL, 4, False) for i in range(1, 6)] + [chip(.11, .09, .035, "5b5750", S.METAL, (w - .06, h * .52, 0), floor=False)]
    parts.append(S.place(S.join(door), (-.105 * x, .07, -hz + .02), 1.0, -a))
    parts.append(S.place(crumple(rng, x * .74, z * .66, .10, "a8894a", S.STRAW, (9, 7)), (rng.uniform(-.06, .06) * x, .12, z * .05)))
    parts.append(S.place(lathe([(.10, 0), (.14, .055), (.146, .06), (.130, .06), (.09, .012), (0, .012)], 12, tone("85877f"), S.METAL, shade=(.6, 1, 1.15, .9, .5, .6)), (rng.choice((-1, 1)) * x * .28, .20, z * .1), 1.0, 0, .9, .4))
    for s in (-1, 1):
        parts += loop([(s * x * .16, y * .985, 0), (s * x * .15, y * 1.03, 0), (s * x * .06, y * 1.03, 0), (s * x * .05, y * .985, 0)], .013, c * 1.1, S.METAL, 4)
    return tidy(grime(S.join(parts), .24, .5), size, 1.04)


def umbrella_table(size, seed):
    """撑开的遮阳伞：八片布绷在伞骨上，骨间微微凹下去，边上垂着波浪，晒得一片深一片浅；底下圆桌配三只凳。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    R, top, hem = min(x, z) * .495, y * .955, y * .775
    pair = pick(rng, (("8f4436", "beb394"), ("4c6f66", "bcb395"), ("a9843f", "c0b697"), ("55708a", "bdb59a"), ("a08a62", "a08a62"), ("6d7552", "b8ae8e")))
    n, steps = 8, 4
    lean = rng.normal(0, .025, 2)
    parts = []
    ts = (0.02, .30, .62, 1.0)
    for k in range(n):
        c = tone(pair[k % 2], rng, .07)
        a = (np.linspace(0, 1, steps + 1) + k) / n * TAU
        w = np.linspace(-1, 1, steps + 1)
        g = np.stack([np.stack([np.cos(a) * R * t * (1 - .055 * (1 - w * w) * t), top - (top - hem) * t ** 1.18 - .050 * (1 - w * w) * t, np.sin(a) * R * t * (1 - .055 * (1 - w * w) * t)], -1) for t in ts])
        hue = c * (np.array([1.10, 1.04, .98, .90])[:, None] * (1 - .07 * (1 - w * w))[None])[..., None]
        parts += [sheet(g, hue, S.FABRIC, up=(0, 1, 0), angle=30), sheet(g[[0, 3]][:, ::2] - [0, .014, 0], c * .45, S.FABRIC, up=(0, -1, 0))]
        e = g[-1]
        d = np.array([.80, 1.15, 1.0, 1.15, .80])[:, None] * [0, -.085, 0]
        parts += [sheet(np.stack([e + d, e]), c * .92, S.FABRIC, away=(0, hem, 0)), sheet(np.stack([e + d, e]) * [.988, 1, .988], c * .5, S.FABRIC, up=-e[2] * [1, 0, 1])]
    canopy = S.join(parts + [S.place(lathe([(.05, 0), (.055, .015), (.022, .03), (.026, .06), (0, .085)], 8, tone("a08a5c"), S.WOOD, shade=(.7, 1, .9, 1.1, 1.1)), (0, top - .005, 0))])
    canopy = canopy._replace(pos=canopy.pos + (canopy.pos[:, 1:2] - .7) * [lean[0], 0, lean[1]])
    parts = [canopy, rod((-.7 * lean[0], 0, -.7 * lean[1]), ((top - .7) * lean[0], top, (top - .7) * lean[1]), .022, "8b7350", S.WOOD, 7)]
    r, h, c = R * .52, y * .315, tone(pick(rng, ("8a6b48", "b3ab98", "7d5f45")), rng, .06)
    parts.append(lathe([(r * .95, h - .035), (r, h - .028), (r, h - .008), (r * .97, h), (0, h)], 18, c, S.PLANKS, shade=(.6, .9, 1.1, 1.18, 1.05)))
    parts.append(lathe([(r * .62, 0), (r * .60, .045), (r * .30, .075), (.045, .085)], 12, tone("77736a"), S.CONCRETE, shade=(.6, .95, 1.05, .9)))
    parts += [rod((0, .06, 0), (0, h - .03, 0), .035, "57534c", S.METAL, 7)]
    a0 = rng.uniform(0, TAU)
    for i in range(3):
        a, k = a0 + i / 3 * TAU + rng.normal(0, .15), R * .455       # 凳子推在桌子底下：桌子外面没有碰撞
        at = np.array([math.cos(a) * k, 0, math.sin(a) * k])
        s, q = y * .195, []
        q.append(lathe([(.135, s - .035), (.15, s - .025), (.15, s - .006), (.14, s), (0, s)], 11, c * rng.uniform(.9, 1.08), S.PLANKS, shade=(.6, .95, 1.1, 1.18, 1.06)))
        q += [rod((math.cos(b) * .125, 0, math.sin(b) * .125), (math.cos(b) * .085, s - .03, math.sin(b) * .085), .014, "57534c", S.METAL, 4, False) for b in (0, TAU / 3, TAU * 2 / 3)]
        parts.append(S.place(S.join(q), at, 1.0, rng.uniform(0, 3)))
    for i in range(int(rng.integers(1, 4))):
        a, k = rng.uniform(0, TAU), rng.uniform(.35, .8) * r
        parts.append(S.place(lathe([(.026, 0), (.033, .075), (.027, .075), (.022, .05), (0, .05)], 7, tone(pick(rng, ("b9b29c", "8f4436", "5a7f92")), rng, .06), S.PAINT, shade=(.7, 1.05, 1.1, .5, .5)), (math.cos(a) * k, h, math.sin(a) * k)))
    return tidy(grime(S.join(parts), .12, .4), size, 1.04)


BUILD = {
    "路缘石垛": kerb_pack, "观景石凳": stone_bench, "石桌石凳": stone_table, "系船石墩": bollard, "石磨": millstone, "石碾": roller_mill, "水泥乒乓球台": pingpong, "水泥洗衣台": wash_sink,
    "竹篱段": bamboo_fence, "菜地篱笆": wattle, "竹篓摞": basket_stack, "渔具篓": creel, "猎人背篓": hunter_basket, "鸡笼": coop, "粪桶": bucket, "饲料桶": feed_drum, "竹编粮囤": grain_bin,
    "晒菜竹匾架": drying_trays, "菜筐摞": veg_crates, "鸡鸭笼摞": poultry, "竹椅一摞": bamboo_chairs, "晒面架": noodle_rack, "竹席": drying_mat, "倒木拒马": log_barricade, "原木拒马": cheval,
    "套索木桩": lasso_post, "门板堵的路障": door_barricade, "晾网架": net_rack, "货郎担": peddler, "旧独轮车": wheelbarrow, "卖竹器的板车": bamboo_cart, "集市摊棚": stall, "摊位棚架": stall_frame,
    "秤杆摊": scale_stall, "田边土地庙": shrine, "搬出来的课桌堆": desks, "托盘摞": pallets, "灰里的托盘": ash_pallet, "空兽笼": cage, "遮阳伞桌": umbrella_table,
}
SIZES = {
    "路缘石垛": (3, .8, 1), "观景石凳": (1.5, .5, .5), "石桌石凳": (1.5, .8, 1.5), "系船石墩": (1, 1, 1), "石磨": (1.2, .8, 1.2), "石碾": (1.5, .8, 1), "水泥乒乓球台": (2.7, .8, 1.5), "水泥洗衣台": (2.5, 1, 1),
    "竹篱段": (5, 1.2, .3), "菜地篱笆": (5, 1, .3), "竹篓摞": (1, 1.2, 1), "渔具篓": (.8, .7, .8), "猎人背篓": (.8, .8, .8), "鸡笼": (1.2, .8, .8), "粪桶": (.7, .8, .7), "饲料桶": (.8, 1, .8), "竹编粮囤": (.9, 1.5, .9),
    "晒菜竹匾架": (2.4, 1.1, 1.2), "菜筐摞": (1, .9, 1), "鸡鸭笼摞": (1.4, 1.2, 1), "竹椅一摞": (1, 1.2, 1), "晒面架": (3, 1.7, .4), "竹席": (3, .1, 2), "倒木拒马": (3, 1.2, 1), "原木拒马": (3, 1.2, 1),
    "套索木桩": (.4, 1, .4), "门板堵的路障": (3, 1.4, 1), "晾网架": (4, 2, .3), "货郎担": (1.6, 1, .5), "旧独轮车": (2.4, .9, 1), "卖竹器的板车": (3, 1.4, 1.4), "集市摊棚": (3, 2.4, 2), "摊位棚架": (3, 2.4, 2),
    "秤杆摊": (1.5, 1, .8), "田边土地庙": (1.5, 1.8, 1.5), "搬出来的课桌堆": (2, 1.4, 1.5), "托盘摞": (1.2, 1.1, 1.2), "灰里的托盘": (1.2, .3, 1.2), "空兽笼": (2, 1.5, 1.5), "遮阳伞桌": (2, 2.3, 2),
}
