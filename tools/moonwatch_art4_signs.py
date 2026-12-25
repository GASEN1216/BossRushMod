"""望月川第四批美术：牌子、栏杆、步道和园区里的小设施，还有两种断墙。

写法同 moonwatch_art4_wares：收 (宽, 高, 深) 米和种子，返回以底面中心为原点的 Shape；正面朝 −z。
"""
import math

import numpy as np

import moonwatch_art4_shapes as S
from moonwatch_art4_farm import board, coil, crumple, drape, ring, tab, wood
from moonwatch_art4_goods import BAMBOO, STONE, STRIPES, awning, blobs, deck, disc, goods, leaf, loop
from moonwatch_art4_nature import linear
from moonwatch_art4_wares import TAU, WANG, YUE, box, chip, crease, grime, lathe, pick, plate, rod, stroke, tidy, tone
from moonwatch_art4_yard import crescent, rust, sheet

X, Y, OUT = np.array([1.0, 0, 0]), np.array([0, 1.0, 0]), np.array([0, 0, -1.0])
CREAM, RED = "c4bca4", "933a2c"
# 笔画：落笔到收笔的几个点、各点粗细，写在 1×1 的格子里
GLYPH = {
    "望": WANG, "月": YUE,
    "小": [([(.50, .98), (.505, .5), (.50, .08), (.38, .17)], (.13, .10, .10, .012)), ([(.27, .68), (.20, .48), (.05, .29)], (.11, .085, .012)), ([(.68, .72), (.82, .50), (.95, .31)], (.03, .09, .13))],
    "卖": [([(.22, .895), (.78, .915)], (.07, .09)), ([(.50, 1.02), (.50, .72)], (.10, .085)), ([(.08, .70), (.90, .725), (.80, .575)], (.075, .095, .012)), ([(.28, .62), (.39, .53)], (.03, .09)), ([(.20, .49), (.32, .40)], (.03, .09)),
          ([(.02, .315), (.98, .34)], (.075, .11)), ([(.58, .63), (.56, .36), (.40, .13), (.06, -.01)], (.09, .085, .07, .012)), ([(.60, .20), (.95, -.01)], (.03, .13))],
    "部": [([(.26, 1.0), (.31, .89)], (.04, .10)), ([(.06, .815), (.55, .84)], (.065, .08)), ([(.16, .74), (.215, .62)], (.03, .08)), ([(.43, .76), (.35, .60)], (.085, .02)), ([(.01, .535), (.60, .56)], (.065, .09)),
          ([(.12, .40), (.13, .02)], (.08, .08)), ([(.12, .39), (.49, .405), (.47, .03)], (.06, .08, .08)), ([(.14, .08), (.47, .09)], (.055, .065)),
          ([(.69, .95), (.95, .965), (.79, .66)], (.06, .09, .02)), ([(.79, .66), (.97, .49), (.92, .28), (.79, .30)], (.05, .09, .08, .012)), ([(.69, .97), (.69, -.02)], (.09, .085))],
    "禁": [([(.03, .855), (.46, .87)], (.05, .07)), ([(.25, 1.0), (.25, .52)], (.075, .07)), ([(.24, .84), (.15, .66), (.01, .555)], (.06, .05, .012)), ([(.27, .78), (.43, .61)], (.02, .075)),
          ([(.53, .865), (.98, .88)], (.05, .07)), ([(.74, 1.0), (.74, .52)], (.075, .07)), ([(.73, .84), (.64, .66), (.53, .57)], (.06, .05, .012)), ([(.76, .80), (.99, .555)], (.02, .09)),
          ([(.21, .455), (.79, .47)], (.055, .075)), ([(.03, .315), (.97, .335)], (.06, .095)), ([(.50, .32), (.50, .01), (.39, .08)], (.085, .075, .012)), ([(.31, .22), (.20, .10), (.05, .02)], (.075, .05, .012)), ([(.66, .23), (.93, .04)], (.02, .09))],
    "猎": [([(.35, .98), (.20, .80), (.02, .70)], (.075, .05, .012)), ([(.08, .94), (.30, .62), (.325, .20), (.26, .0), (.11, .10)], (.02, .085, .09, .07, .012)), ([(.28, .52), (.16, .36), (.01, .255)], (.065, .05, .012)),
          ([(.42, .815), (.99, .84)], (.06, .08)), ([(.57, .98), (.57, .61)], (.075, .065)), ([(.81, .98), (.81, .61)], (.075, .065)), ([(.37, .595), (1.02, .62)], (.06, .095)),
          ([(.50, .46), (.50, -.01)], (.075, .075)), ([(.50, .45), (.90, .465), (.89, -.01)], (.06, .075, .075)), ([(.51, .245), (.88, .255)], (.05, .055)), ([(.51, .03), (.88, .04)], (.055, .06))],
    "1": [([(.30, .76), (.52, .97), (.52, .02)], (.03, .13, .13))],
    "2": [([(.16, .74), (.32, .95), (.66, .96), (.82, .74), (.60, .42), (.16, .05)], (.06, .12, .13, .13, .11, .10)), ([(.14, .055), (.88, .065)], (.11, .12))],
    "3": [([(.18, .86), (.50, .98), (.78, .78), (.48, .55)], (.07, .12, .13, .08)), ([(.46, .55), (.84, .33), (.54, .02), (.14, .14)], (.08, .14, .12, .05))],
    "5": [([(.82, .95), (.27, .945)], (.12, .11)), ([(.27, .95), (.22, .55)], (.11, .09)), ([(.22, .56), (.52, .64), (.84, .38), (.55, .02), (.14, .12)], (.07, .12, .14, .12, .05))],
    "8": [([(.50, .97), (.20, .76), (.50, .53), (.80, .76), (.50, .97)], (.10, .12, .10, .12, .10)), ([(.50, .53), (.14, .27), (.50, .02), (.86, .27), (.50, .53)], (.10, .13, .11, .13, .10))],
}


def write(text, at, size, color, gap=1.16, right=X, up=Y, out=OUT, cls=S.PAINT, lift=.004):
    """在平面上写字。at 是第一个字的左下角。"""
    at, right, up, out = (np.asarray(v, "f8") for v in (at, right, up, out))
    parts = []
    for i, ch in enumerate(text):
        for pts, w in GLYPH[ch]:
            v, t = stroke(pts, w)
            p = at + (v[:, :1] + i * gap) * size * right + v[:, 1:] * size * up + out * lift
            n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]) @ out
            parts.append(crease(p, np.where(n[:, None] < 0, t[:, ::-1], t), tone(color) if isinstance(color, str) else color, cls, 30, False))
    return S.join(parts)


def draw(points, width, color, at=(0, 0, 0), size=1.0, lift=.004, cls=S.PAINT):
    """正面上的一笔（河、路、鹿角都用它）。"""
    v, t = stroke(points, width)
    p = np.asarray(at, "f8") + v[:, :1] * size * X + v[:, 1:] * size * Y + OUT * lift
    n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]) @ OUT
    return crease(p, np.where(n[:, None] < 0, t[:, ::-1], t), tone(color) if isinstance(color, str) else color, cls, 30, False)


def spot(points, color, at=(0, 0, 0), size=1.0, lift=.004, cls=S.PAINT):
    """正面上的一块平涂（绕自己的中心是星形就行）。"""
    q = np.asarray(points, "f8")
    p = np.asarray(at, "f8") + np.concatenate([q[:, :1] * X + q[:, 1:] * Y, (q.mean(0)[0] * X + q.mean(0)[1] * Y)[None]]) * size + OUT * lift
    m = len(q)
    t = np.array([(i, (i + 1) % m, m) for i in range(m)])
    n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]) @ OUT
    return crease(p, np.where(n[:, None] < 0, t[:, ::-1], t), tone(color) if isinstance(color, str) else color, cls, 30, False)


def circle(r, n=16, x=0.0, y=0.0, squash=1.0):
    a = np.arange(n) / n * TAU
    return np.stack([x + np.cos(a) * r, y + np.sin(a) * r * squash], -1)


def prism(points, deep, color, cls, at=(0, 0, 0), bevel=0.0):
    """有厚度的牌子：正反两面加一圈边，中心在 at 的 z。"""
    q = np.asarray(points, "f8")
    c, m, col = q.mean(0), len(q), tone(color) if isinstance(color, str) else color
    inner = c + (q - c) * (1 - bevel)
    parts = []
    for s in (-1, 1):
        p = np.concatenate([np.concatenate([inner, np.full((m, 1), s * deep / 2)], 1), [[*c, s * deep / 2]]])
        t = np.array([(i, (i + 1) % m, m) for i in range(m)])
        n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])[:, 2] * s
        parts.append(crease(p, np.where(n[:, None] < 0, t[:, ::-1], t), col * (1.04 if s < 0 else .9), cls, 30, False))
    rows = [np.concatenate([inner, np.full((m, 1), -deep / 2)], 1)] + ([np.concatenate([q, np.full((m, 1), s * deep * .30)], 1) for s in (-1, 1)] if bevel else []) + [np.concatenate([inner, np.full((m, 1), deep / 2)], 1)]
    parts.append(sheet(np.stack(rows), col * .92, cls, away=(*c, 0), angle=38, around=True))
    return S.place(S.join(parts), at)


def worn(w, h, color, under, seed, at=(0, 0, 0), cls=S.PAINT, n=(11, 7), wear=1.0):
    """旧牌面：正面一张网格，边角和几处磕掉了漆，露出底下的铁或木头。中心在 at。"""
    u, v = np.meshgrid(np.linspace(-1, 1, n[0]), np.linspace(-1, 1, n[1]))
    k = np.clip((np.maximum(np.abs(u) - .84, 0) * 5 + np.maximum(np.abs(v) - .80, 0) * 4 + .10) * (np.sin(u * 11 + seed) * np.cos(v * 8 + seed * .7) + .45) * wear, 0, .85)[..., None]
    c = (tone(color) if isinstance(color, str) else color) * (1 + .06 * np.sin(u * 5 + seed) * np.sin(v * 3 + seed))[..., None]
    g = np.stack([u * w / 2, v * h / 2, np.zeros_like(u)], -1) + np.asarray(at)
    return sheet(g, c * (1 - k) + tone(under) * k, cls, up=OUT, angle=60)


def scribble(rng, at, w, h, rows, color, lift=.005):
    """看不清的小字：一行行长短不齐的细条。"""
    out = []
    for i in range(rows):
        u, y = -.5, (.5 - (i + .5) / rows) * h
        end = .5 if i < rows - 1 else rng.uniform(-.1, .3)
        while u < end - .06:
            l = rng.uniform(.08, .24)
            out.append(chip(min(l, end - u) * w * .92, h / rows * .42, .003, tone(color, rng, .12), S.PAINT, np.asarray(at) + [(u + l / 2) * w, y, -lift], floor=False))
            u += l + .025
    return out


def foot(rng, x, z, r=.13, h=.10, at=S.CONCRETE):
    return S.place(lathe([(r, 0), (r * .96, h * .5), (r * .68, h), (0, h)], 8, tone(pick(rng, STONE), rng, .06), at, phase=rng.uniform(0, 1), shade=(.6, .9, 1.1, 1.0)), (x, 0, z))


def gable(rng, x, y, z, rise, color, cls=S.WOOD, slats=3):
    """牌子顶上的小披檐：前后两坡木条，压一根脊。"""
    parts, half = [], z / 2
    for s in (-1, 1):
        for i in range(slats):
            a, b = i / slats, (i + 1.12) / slats
            p, q = np.array([0, y + rise * (1 - a), s * half * a]), np.array([0, y + rise * (1 - b), s * half * b])
            m, d = (p + q) / 2 + [0, .008 * (slats - i) / slats, 0], q - p
            parts.append(S.place(box(x - rng.uniform(0, .02), .018, float(np.linalg.norm(d)), tone(color, rng, .10), cls, b=.005, floor=False), m, 1.0, 0, math.atan2(-d[1], d[2]) if s > 0 else math.atan2(d[1], -d[2])))
    parts.append(box(x * 1.0, .035, .045, tone(color, rng, .06) * .9, cls, (0, y + rise + .014, 0), .010, floor=False))
    return parts


# ---------------------------------------------------------------- 牌子
def deer(at, size, color):
    """鹿头的剪影。"""
    parts = [spot([(-.13, .30), (-.10, .12), (-.045, -.10), (.045, -.10), (.10, .12), (.13, .30), (.0, .36)], color, at, size)]
    for s in (-1, 1):
        parts.append(spot([(s * .10, .30), (s * .30, .36), (s * .24, .24), (s * .11, .22)], color, at, size))
        parts += [draw([(s * .06, .34), (s * .16, .55), (s * .13, .78), (s * .20, .95)], (.045, .045, .04, .02), color, at, size), draw([(s * .15, .52), (s * .30, .66), (s * .32, .84)], (.04, .035, .015), color, at, size), draw([(s * .14, .72), (s * .03, .86)], (.035, .015), color, at, size)]
    return parts


def no_hunting(size, seed):
    """禁猎告示牌：带披檐的木牌，红圈里一只划掉的鹿头，两个红字，底下一行小字，板上有几个弹孔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = wood(rng), []
    for s in (-1, 1):
        parts += [box(.095, y * .93, .095, c * rng.uniform(.9, 1.1), S.WOOD, (s * x * .40, y * .465, z * .10), .012, 0, 0, rng.normal(0, .010)), foot(rng, s * x * .40, z * .10, .13, .09)]
    w, h0, h1, f = x * .97, y * .46, y * .865, -z * .10
    n = 4
    base = tone(pick(rng, ("b8ae93", "a9a48e", "8f9a86")), rng, .05)
    for i in range(n):
        h = (h1 - h0) / n
        parts.append(box(w - rng.uniform(0, .03), h * .965, .036, base * rng.uniform(.90, 1.06), S.PLANKS, (rng.normal(0, .006), h0 + (i + .5) * h, f), .007, 0, 0, rng.normal(0, .004), floor=False))
    parts += gable(rng, x * .995, y * .905, z * .98, y * .065, pick(rng, ("6b4f38", "5a4634", "735238")))
    mid, r, face = np.array([-w * .28, (h0 + h1) / 2 + .01, f - .021]), (h1 - h0) * .42, f - .021
    a = np.linspace(0, TAU, 25)
    parts.append(draw(np.stack([np.cos(a), np.sin(a)], -1), .20, RED, mid, r * .92, .005))
    parts += deer(mid - [0, r * .36, 0], r * 1.0, "3b322a")
    parts.append(draw([(-.66, .66), (.66, -.66)], .17, RED, mid, r * .94, .009))
    parts.append(write("禁猎", (w * .015, h0 + (h1 - h0) * .42, face), min((h1 - h0) * .50, w * .205), RED, 1.12))
    parts += scribble(rng, (w * .235, h0 + (h1 - h0) * .19, face), w * .42, (h1 - h0) * .22, 2, "4a4034")
    for _ in range(int(rng.integers(0, 4))):
        u, v = rng.uniform(-.46, .46) * w, rng.uniform(h0 + .06, h1 - .06)
        parts += [spot(circle(.022, 7), "7a5f42", (u, v, face), 1, .010), spot(circle(.011, 6), "17130f", (u, v, face), 1, .012)]
    for s in (-1, 1):
        parts += [tab(.018, .018, "3a3733", S.METAL, (s * x * .40, h0 + (i + .5) * (h1 - h0) / n, face - .002)) for i in range(n)]
    return tidy(grime(S.join(parts), y * .30, .5), size, 1.04)


def trail_sign(size, seed):
    """步道指示牌：一根带皮的圆木桩，钉着两三块削成箭头的木牌，各指各的方向，脚下垒几块石头。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = wood(rng)
    parts = [lathe([(.070, 0), (.062, y * .3), (.058, y * .93), (.044, y * .985), (0, y * .99)], 9, c, S.BARK, shade=(.6, .95, 1, 1.15, 1.3))]
    n = int(rng.integers(2, 4))
    hues = [pick(rng, ("55694a", "7a5a3c", "4f6470", "8a4f38", "8d7a50")) for _ in range(n)]
    for i in range(n):
        l, h, s = x * rng.uniform(.80, .94), y * .095, rng.choice((-1, 1))
        e = l / 2
        pts = np.array([(-e * .92, -h * .5), (e * .66, -h * .5), (e, 0), (e * .66, h * .5), (-e * .92, h * .5), (-e * .80, 0)]) * [s, 1]
        at, tilt = np.array([s * x * .02, y * (.86 - i * .155), -.082]), rng.normal(0, .035)
        q = [prism(pts, .030, tone(hues[i], rng, .06), S.PLANKS, bevel=.05)]
        q += [chip(l * .10, h * .30, .003, CREAM, S.PAINT, ((-.52 + j * .20) * e * s, 0, -.0175), floor=False) for j in range(4)]
        q.append(spot([(0, .3), (.42, 0), (0, -.3), (.10, 0)], CREAM, (s * e * .66, 0, -.016), h * s if s > 0 else h, .003) if s > 0 else spot([(0, .3), (-.42, 0), (0, -.3), (-.10, 0)], CREAM, (-e * .66, 0, -.016), h, .003))
        q += [tab(.016, .016, "3a3733", S.METAL, (0, v * h, -.018)) for v in (-.26, .26)]
        parts.append(S.place(S.join(q), at, 1.0, rng.normal(0, .16), 0, tilt))
    for i in range(6):
        a = i / 6 * TAU + rng.uniform(-.2, .2)
        q = S.rock(20 + int(rng.integers(14)), 5, .8, .09)
        parts.append(S.place(q._replace(tint=q.tint * tone(pick(rng, STONE), rng, .08)), (math.cos(a) * .15, .045, math.sin(a) * z * .34), (.15, .11, .12), rng.uniform(0, TAU)))
    if rng.random() < .5:
        parts += [leaf(rng, (rng.normal(0, .04), y * .98, rng.normal(0, .03)), .07, "66703c", None, .1) for _ in range(3)]
    return tidy(grime(S.join(parts), y * .25, .5), size, 1.05)


def scene_map(at, w, h, rng):
    """导览图：青山、一湾河、横着的坝、弯弯的步道、一轮月亮，红点是「你在这里」。"""
    parts = [worn(w, h, "b9ad8c", "8a7a5c", int(rng.integers(40)), at, wear=.5, n=(9, 6))]
    o = np.asarray(at) + OUT * .002
    for u, v, r, c in ((-.36, .18, .17, "6f7d4e"), (-.20, .27, .13, "7f8a57"), (.34, -.20, .19, "75824f"), (.38, .05, .12, "66744a"), (-.38, -.26, .14, "87905c")):
        parts.append(spot([(math.cos(a) * r * w * (1 + .16 * math.sin(a * 3 + u * 9)), math.sin(a) * r * w * .62) for a in np.arange(11) / 11 * TAU], c, o + [u * w, v * h, 0], 1, .002))
    parts.append(draw(np.array([(-.49, .0), (-.24, .09), (.0, .0), (.14, -.18), (.04, -.47)]) * [w, h], np.array((.055, .07, .085, .08, .10)) * w, "4f7f82", o, 1, .004))
    parts.append(draw(np.array([(-.02, .16), (.12, -.10)]) * [w, h], .030 * w, "8d897b", o, 1, .006))
    path = np.array([(-.42, -.36), (-.24, -.18), (-.12, -.30), (.10, -.36), (.30, -.10), (.26, .20), (.10, .34)]) * [w, h]
    parts.append(draw(path, .014 * w, "d9cba4", o, 1, .007))
    parts += [spot(circle(.020 * w, 7), "8a4f38", o + [*p, 0], 1, .009) for p in path[::2]]
    parts += [spot(circle(.075 * w, 14), "cfae58", o + [.36 * w, .33 * h, 0], 1, .006), spot(circle(.034 * w, 8), RED, o + [*path[2], 0], 1, .010)]
    return parts


def tour_board(size, seed):
    """导览牌：木框里一张手绘地图，顶上有披檐，侧边插着几张折页。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = wood(rng)
    parts = [box(.10, y * .92, .10, c, S.WOOD, (s * x * .44, y * .46, z * .08), .014, 0, 0, rng.normal(0, .006)) for s in (-1, 1)] + [foot(rng, s * x * .44, z * .08) for s in (-1, 1)]
    w, h0, h1, f = x * .84, y * .42, y * .86, -z * .02
    parts.append(box(w, h1 - h0, .045, c * .8, S.PLANKS, (0, (h0 + h1) / 2, f + .02), .006, floor=False))
    parts += scene_map((0, (h0 + h1) / 2 + .03, f - .006), w * .93, (h1 - h0) * .84, rng)
    for a, b, d, e in ((0, h0 + .02, w * 1.04, .055), (0, h1 - .02, w * 1.04, .055), (-w * .5, (h0 + h1) / 2, .055, h1 - h0), (w * .5, (h0 + h1) / 2, .055, h1 - h0)):
        parts.append(box(d, e, .06, c * 1.08, S.WOOD, (a, b, f - .014), .010, floor=False))
    parts += scribble(rng, (0, h0 + .075, f - .010), w * .8, .05, 1, "4a4034")
    parts += gable(rng, x * .995, y * .905, z * .98, y * .07, pick(rng, ("55694a", "6b4f38", "4f6470")))
    parts += [box(.12, .15, .045, c * 1.05, S.WOOD, (x * .24, h0 - .10, f - .02), .008), chip(.09, .10, .012, CREAM, S.PAINT, (x * .24, h0 - .03, f - .015), 0, .1)]
    return tidy(grime(S.join(parts), y * .28, .5), size, 1.04)


def speed_sign(size, seed):
    """厂区限速牌：铁管立杆，圆牌红圈黑字写着 5，漆皮翘了，牌子被撞得歪着。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    pole = tone(pick(rng, ("8a8982", "77756d", "9a8a4c")), rng, .05)
    lean = rng.normal(0, .015)
    parts = [rod((0, 0, .03), (lean, y * .985, .03), .030, pole, S.METAL, 8), foot(rng, 0, .02, .15, .14)]
    r, at = x * .485, np.array([lean * .85, y * .985 - x * .49, -.012])
    q = [prism(circle(r, 20), .016, tone("6f6a5e"), S.METAL), S.place(sheet(np.stack([np.stack([np.cos(a) * k * r, np.sin(a) * k * r, np.full(21, 0.0)], -1) for k in (.76, .985)]), tone(RED, rng, .06), S.PAINT, up=OUT), (0, 0, -.0105)) if (a := np.linspace(0, TAU, 21)) is not None else None]
    q += [spot(circle(r * .765, 18), tone(CREAM, rng, .05), (0, 0, -.008), 1, .003), write("5", (-r * .42, -r * .46, -.010), r * .90, "2b2927", lift=.004)]
    for _ in range(4):
        a, k = rng.uniform(0, TAU), rng.uniform(.5, .95) * r
        q.append(spot(circle(rng.uniform(.018, .040), 6), "6b4027", (math.cos(a) * k, math.sin(a) * k, -.010), 1, .007, S.RUST))
    parts.append(S.place(S.join(q), at, 1.0, rng.normal(0, .10), 0, rng.normal(0, .06)))
    parts += [chip(.10, .035, .05, "5b5a55", S.METAL, at + [0, s * r * .5, .02], floor=False) for s in (-1, 1)]
    w = x * .80
    parts += [box(w, .16, .014, tone(pick(rng, ("b08a34", CREAM)), rng, .05), S.PAINT, (lean * .6, y * .56, -.012), .004, 0, 0, rng.normal(0, .03), floor=False)] + scribble(rng, (lean * .6, y * .56, -.020), w * .8, .10, 2, "2f2b27")
    return tidy(rust(grime(S.join(parts), y * .25, .5), seed % 40, .4, S.METAL), size, 1.05)


def crane_bird(at, size, color):
    """一只白鹭的剪影。"""
    return [spot([(-.30, .02), (-.05, .14), (.16, .08), (.10, -.08), (-.12, -.12)], color, at, size), draw([(.12, .06), (.24, .24), (.16, .40), (.26, .50)], (.10, .06, .05, .045), color, at, size), draw([(.25, .50), (.44, .47)], (.03, .012), color, at, size), draw([(-.02, -.10), (.0, -.44)], (.025, .02), color, at, size), draw([(.05, -.09), (.08, -.44)], (.025, .02), color, at, size)]


def fish(at, size, color):
    return [spot([(-.30, .0), (-.10, .13), (.18, .10), (.34, .0), (.18, -.10), (-.10, -.13)], color, at, size), spot([(-.28, 0), (-.46, .15), (-.40, 0), (-.46, -.15)], color, at, size)]


def wildlife_board(size, seed):
    """保护动物宣传栏：玻璃橱窗里贴着三张图，白鹭、鹿、鱼，边角卷了，顶上是瓦楞披檐。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("55694a", "7a5a3c", "4f6470")), rng, .06)
    parts = [box(.095, y * .93, .095, c, S.PAINT, (s * x * .455, y * .465, z * .10), .012) for s in (-1, 1)] + [foot(rng, s * x * .455, z * .10) for s in (-1, 1)]
    w, h0, h1, f = x * .88, y * .40, y * .86, -z * .04
    mid = (h0 + h1) / 2
    parts.append(box(w, h1 - h0, .07, c * .8, S.PAINT, (0, mid, f + .035), .008, floor=False))
    parts.append(worn(w * .97, (h1 - h0) * .93, "8d876f", "5a5344", seed % 40, (0, mid, f - .003), S.BOARD, (7, 4), .6))
    papers, pics = ("b7ae90", "a9b39a", "b9a587"), [crane_bird, deer, fish]
    for i in range(3):
        u, tilt = (i - 1) * w * .315, rng.normal(0, .025)
        pw, ph = w * .27, (h1 - h0) * .80
        q = [worn(pw, ph, papers[i], "d2c8ac", seed % 30 + i * 7, (0, 0, 0), S.PAINT, (5, 5), .35)]
        q.append(spot(circle(pw * .36, 14, 0, ph * .10, .92), ("7d9296", "8f9a6a", "6f8f92")[i], (0, 0, 0), 1, .003))
        k = pics[i]((0, ph * .10 - (pw * .22 if i == 1 else 0), 0), pw * (.62 if i != 1 else .54), ("d6d1c0", "4c3a2a", "a9693c")[i])
        q += [p._replace(pos=p.pos + OUT * .003) for p in k]
        q += scribble(rng, (0, -ph * .36, 0), pw * .78, ph * .16, 2, "4a4034")
        parts.append(S.place(S.join(q), (u, mid + rng.normal(0, .008), f - .008), 1.0, 0, 0, tilt))
    for a, b, d, e in ((0, h0 + .015, w * 1.03, .045), (0, h1 - .015, w * 1.03, .045), (-w * .5, mid, .045, h1 - h0), (w * .5, mid, .045, h1 - h0), (-w * .158, mid, .028, h1 - h0), (w * .158, mid, .028, h1 - h0)):
        parts.append(box(d, e, .055, c * 1.06, S.PAINT, (a, b, f - .012), .007, floor=False))
    parts += gable(rng, x * .995, y * .905, z * .98, y * .07, pick(rng, ("7a4a38", "55694a", "5b5a55")))
    parts += [chip(.05, .07, .02, "8a8272", S.METAL, (w * .158, mid, f - .045), floor=False)]
    return tidy(grime(rust(S.join(parts), seed % 40, .22, S.PAINT), y * .28, .5), size, 1.04)


def tablet(w, h, d, top, n=6):
    """碑：两肩抹圆的轮廓。"""
    a = np.linspace(0, math.pi, n + 1)
    return [(-w / 2, 0), (w / 2, 0)] + [(math.cos(t) * w / 2, h - top + math.sin(t) * top) for t in a]


def mossy_tint(q, seed, amount=.6):
    k = np.clip(np.sin(q.pos[:, 0] * 9 + seed) * np.cos(q.pos[:, 1] * 6 + seed * .6) - .1 + .5 * np.clip(q.normal[:, 1], 0, 1), 0, 1)[:, None] * amount * np.isin(q.cls, (S.CONCRETE, S.ROCK))[:, None]
    return q._replace(tint=q.tint * (1 - k) + linear("616b3c") * k)


def boundary_stone(size, seed):
    """景区界碑：石碑竖刻着「望月」，描的红漆淡了，碑脚埋在土里，长了苔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, STONE), rng, .05)
    parts = [box(x * .98, y * .14, z * .96, c * .85, S.CONCRETE, (0, y * .07, 0), .03, rng.normal(0, .02))]
    parts.append(S.place(prism(tablet(x * .80, y * .86, z * .46, y * .16), z * .46, c, S.CONCRETE, bevel=.07), (0, y * .125, 0), 1.0, 0, rng.normal(0, .015), rng.normal(0, .015)))
    face, s = -z * .235, x * .46
    for i, ch in enumerate("望月"):
        parts.append(write(ch, (-s / 2, y * (.60 - i * .245), face), s, RED, lift=.006))
    parts.append(chip(x * .5, .012, .004, c * .6, S.CONCRETE, (0, y * .315, face - .004), floor=False))
    parts += [leaf(rng, (rng.uniform(-.4, .4) * x, 0.02, -z * .40), rng.uniform(.09, .15), pick(rng, ("66703c", "7a7a42")), rng.uniform(-.8, .8), 1.0) for _ in range(5)]
    return tidy(grime(mossy_tint(S.join(parts), seed), y * .30, .5), size, 1.05)


def milestone(size, seed):
    """山路里程碑：半圆头的石碑，碑头刷过红漆，刻着公里数，背阴一面全是苔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, STONE), rng, .06)
    w, d = x * .78, z * .62
    body = prism(tablet(w, y * .90, d, w * .5, 8), d, c, S.CONCRETE, bevel=.06)
    k = np.clip((body.pos[:, 1] - y * .56) / .02, 0, 1)[:, None] * (.55 + .3 * np.sin(body.pos[:, 0] * 17 + seed))[:, None].clip(0, 1)
    body = body._replace(tint=body.tint * (1 - k) + tone(RED, rng, .08) * k)
    q = [S.place(body, (0, y * .08, 0))]
    n = pick(rng, ("3", "5", "8", "12", "13", "21", "2"))
    s = w * (.62 if len(n) == 1 else .44)
    q.append(write(n, (-s * (.5 if len(n) == 1 else 1.05), y * .26, -d / 2), s, "4a2c22", 1.02, lift=.005))
    parts = [S.place(S.join(q), (0, 0, 0), 1.0, rng.normal(0, .05), rng.normal(0, .03), rng.normal(0, .035)), box(x * .97, y * .11, z * .95, c * .82, S.CONCRETE, (0, y * .055, 0), .03, rng.normal(0, .05))]
    parts += [leaf(rng, (rng.uniform(-.5, .5) * x, 0.02, rng.choice((-1, 1)) * z * .42), rng.uniform(.09, .15), pick(rng, ("66703c", "7a7a42", "8a7a48")), None, .9) for _ in range(5)]
    return tidy(grime(mossy_tint(S.join(parts), seed, .7), y * .30, .5), size, 1.06)


def moon_poster(at, w, h, rng, sky="26384c"):
    """夜空、一轮带斑的大月亮、黑下去的山和坝。"""
    n, m = 5, 6
    u, v = np.meshgrid(np.linspace(-.5, .5, n), np.linspace(-.5, .5, m))
    c = tone(sky)[None, None] * (1.9 - 1.5 * (v + .5))[..., None]
    g = np.stack([u * w, v * h, np.zeros_like(u)], -1) + np.asarray(at)
    o, r = np.asarray(at) + [w * .23, h * .08, 0], min(w, h) * .29
    parts = [sheet(g, c, S.PAINT, up=OUT, angle=60), spot(circle(r * 1.16, 18), "4c5a5c", o, 1, .003), spot(circle(r, 20), "d8c690", o, 1, .005)]
    parts += [spot(circle(r * k, 8, a * r, b * r, .85), "bfa870", o, 1, .007) for a, b, k in ((-.30, .30, .20), (.25, .05, .26), (-.10, -.38, .17), (.42, .45, .10))]
    hill = [(-.5, -.5), (.5, -.5), (.5, -.22), (.30, -.30), (.12, -.17), (-.08, -.31), (-.28, -.20), (-.5, -.30)]
    parts.append(spot(np.array(hill) * [w, h], "17212a", at, 1, .009))
    parts += [spot(circle(.007, 5), "cfc7a4", np.asarray(at) + [rng.uniform(-.45, .1) * w, rng.uniform(.05, .45) * h, 0], 1, .004) for _ in range(7)]
    return parts


def light_box(size, seed):
    """广告灯箱：铁皮箱体两根方柱，画面是假月亮升起来的山谷，写着望月，灯箱角上破了一块露出灯管。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("5d6a70", "6f6a5e", "7a4a3c")), rng, .05)
    parts = [box(.14, y * .40, .14, c * .8, S.METAL, (s * x * .34, y * .20, 0), .012) for s in (-1, 1)] + [box(.34, .05, z * .92, c * .7, S.METAL, (s * x * .34, .025, 0), .010) for s in (-1, 1)]
    h0, h1, w, d = y * .33, y * .985, x * .98, z * .62
    mid = (h0 + h1) / 2
    parts.append(box(w, h1 - h0, d, c, S.PAINT, (0, mid, 0), .025, floor=False))
    parts += moon_poster((0, mid, -d / 2 - .004), w * .90, (h1 - h0) * .88, rng)
    parts.append(write("望月", (-w * .41, mid - (h1 - h0) * .02, -d / 2 - .016), (h1 - h0) * .185, "d8cfb0", 1.12))
    parts += scribble(rng, (-w * .24, mid - (h1 - h0) * .11, -d / 2 - .016), w * .32, .06, 1, "b7ae90")
    for a, b, e, g in ((0, h0 + .035, w, .055), (0, h1 - .035, w, .055), (-w * .475, mid, .05, h1 - h0), (w * .475, mid, .05, h1 - h0)):
        parts.append(box(e, g, .035, c * 1.18, S.METAL, (a, b, -d / 2 - .012), .008, floor=False))
    u = rng.choice((-1, 1)) * w * .36
    hole = np.array([(-.11, -.10), (.10, -.12), (.12, .06), (.02, .13), (-.10, .08)])
    parts += [spot(hole, "15171a", (u, h0 + .20, -d / 2 - .006), 1, .012), rod((u - .09, h0 + .20, -d / 2 - .021), (u + .09, h0 + .21, -d / 2 - .021), .013, "b9b49f", S.GLASS, 6)]
    parts.append(box(w * .96, .03, d * 1.12, c * .85, S.METAL, (0, h1 - .012, 0), .008, floor=False))
    return tidy(rust(grime(S.join(parts), y * .30, .45), seed % 40, .30, S.PAINT), size, 1.03)


def photo(rng, at, w, h):
    """展板上的旧照片：坝、河、山、合影，各拼几块。"""
    k, o = int(rng.integers(4)), np.asarray(at, "f8")
    sky = pick(rng, ("9fa79c", "b3a988", "8f9a9c"))
    parts = [chip(w * 1.06, h * 1.08, .004, CREAM, S.PAINT, o - [0, 0, .002], floor=False), chip(w, h, .004, sky, S.PAINT, o - [0, 0, .005], floor=False)]
    if k == 0:
        parts += [spot(np.array([(-.5, -.5), (.5, -.5), (.5, .05), (-.5, .22)]) * [w, h], "77736a", o, 1, .009)] + [chip(w * .045, h * .5, .002, "5d5a54", S.PAINT, o + [(i / 5 - .5) * w * .86, -h * .20, -.011], floor=False) for i in range(6)]
    elif k == 1:
        parts += [spot(np.array([(-.5, -.5), (.5, -.5), (.5, .20), (.22, -.02), (-.05, .28), (-.30, .02), (-.5, .16)]) * [w, h], "5f6a4c", o, 1, .009), draw(np.array([(-.10, -.02), (.06, -.22), (-.06, -.48)]) * [w, h], (w * .04, w * .09, w * .16), "7d9a9a", o, 1, .011)]
    elif k == 2:
        parts += [chip(w, h * .36, .003, "6f6552", S.PAINT, o + [0, -h * .32, -.008], floor=False)]
        for i in range(5):
            u = (i / 4 - .5) * w * .72
            parts += [spot(circle(h * .060, 7), "b08a66", o + [u, h * .10, 0], 1, .012), chip(w * .10, h * .30, .003, tone(pick(rng, ("4f5f6a", "5f6a4c", "7a4a3c")), rng, .1), S.PAINT, o + [u, -h * .10, -.010], floor=False)]
    else:
        parts += [spot(circle(h * .26, 14, w * .12, h * .06), "d8c690", o, 1, .009), spot(np.array([(-.5, -.5), (.5, -.5), (.5, -.12), (.1, -.24), (-.2, -.05), (-.5, -.2)]) * [w, h], "39463c", o, 1, .011)]
    return parts


def exhibit(size, seed):
    """露天展板：三根钢柱两大张板，贴着建坝时的老照片和一段段文字，一角翘起来。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("55616a", "6b5a48", "5b6a55")), rng, .05)
    parts = [rod((u * x, 0, z * .12), (u * x, y * .985, z * .12), .032, tone("85847c", rng, .05), S.METAL, 8) for u in (-.485, 0, .485)] + [foot(rng, u * x * .97, z * .10, .14, .09) for u in (-.485, 0, .485)]
    w, h0, h1, f = x * .465, y * .34, y * .955, z * .02
    for s in (-1, 1):
        o = np.array([s * x * .243, (h0 + h1) / 2, f])
        parts += [box(w, h1 - h0, .028, c * .75, S.METAL, o, .006, floor=False), worn(w * .97, (h1 - h0) * .97, pick(rng, ("35495a", "4a5b4c", "5c4a3c")), "77736a", seed % 40 + s, o - [0, 0, .017], n=(7, 5), wear=.7)]
        h = h1 - h0
        parts.append(chip(w * .80, h * .075, .003, tone("b9a35c"), S.PAINT, o + [0, h * .40, -.020], floor=False))
        for i in range(2):
            u = (i - .5) * w * .46
            parts += photo(rng, o + [u, h * .13 + rng.normal(0, .008), -.019], w * .40, h * .34)
            parts += scribble(rng, o + [u, -h * .22, -.019], w * .38, h * .24, 4, "b7ae90")
    return tidy(grime(rust(S.join(parts), seed % 40, .3, S.METAL), y * .25, .5), size, 1.04)


def chalkboard(size, seed):
    """黑板报架：墨绿黑板画着月亮和麦穗，粉笔字被雨冲花了一半，沟槽里剩几截粉笔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = wood(rng)
    parts = []
    for s in (-1, 1):
        parts += [board((s * x * .46, 0, -z * .30), (s * x * .46, y * .92, z * .02), .085, .06, c), board((s * x * .46, 0, z * .46), (s * x * .46, y * .72, z * .06), .07, .05, c * .85)]
    w, h0, h1, f = x * .88, y * .36, y * .86, -z * .10
    mid = (h0 + h1) / 2
    parts += [box(w, h1 - h0, .035, tone("33443c"), S.BOARD, (0, mid, f), .006, floor=False), worn(w * .985, (h1 - h0) * .97, "34463d", "566158", seed % 40, (0, mid, f - .019), S.PAINT, (13, 7), .8)]
    o, chalk = np.array([0, mid, f - .020]), "bdb9a6"
    h = h1 - h0
    parts += [spot(circle(h * .19, 16, -w * .33, h * .16), "b9a860", o, 1, .003), spot(circle(h * .165, 14, -w * .30, h * .19), "34463d", o, 1, .005)]
    parts.append(write("望月", (-w * .14, h * .10, o[2]) + np.array([0, mid, 0]), h * .27, chalk, 1.14))
    for i in range(6):
        parts.append(draw([(-.40 + i * .012, -.42), (-.40 + i * .030, -.20 + i * .012), (-.39 + i * .046, -.06)], (.006, .006, .004), "8f9a5c", o * [1, 1, 1], h if h > 0 else 1, .004))
    parts += scribble(rng, o + [w * .03, -h * .24, 0], w * .52, h * .34, 4, "9fa394", .004)
    parts += [draw(np.array([(-.485, -.46), (-.485, .46)]) * [w, h], .008, "9c5a4a", o, 1, .004), draw(np.array([(.485, -.46), (.485, .46)]) * [w, h], .008, "9c5a4a", o, 1, .004)]
    for a, b, d, e in ((0, h0 - .012, w * 1.02, .05), (0, h1 + .012, w * 1.02, .05), (-w * .5, mid, .05, h), (w * .5, mid, .05, h)):
        parts.append(box(d, e, .055, c * 1.05, S.WOOD, (a, b, f - .006), .008, floor=False))
    parts += [box(w * .9, .018, .07, c, S.WOOD, (0, h0 + .010, f - .05), .004)] + [chip(.05, .012, .012, pick(rng, (CREAM, "c9a05c", "b0705c")), S.PAINT, (rng.uniform(-.4, .4) * w, h0 + .024, f - .05), rng.uniform(-.4, .4)) for _ in range(5)] + [box(.12, .035, .05, "5a4636", S.FABRIC, (w * .30, h0 + .036, f - .05), .008)]
    parts += gable(rng, x * .99, y * .905, z * .96, y * .07, pick(rng, ("55694a", "6b4f38")))
    return tidy(grime(S.join(parts), y * .25, .5), size, 1.04)


def water_gauge(size, seed):
    """水文标尺架：槽钢立柱上贴着搪瓷水尺，红白相间的 E 字刻度，底下一截挂着干了的水草。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("6f6e68", "7a5a45")), rng, .05)
    parts = [box(.06, y * .985, z * .40, c, S.METAL, (s * x * .20, y * .4925, z * .10), .006) for s in (-1, 1)] + [chip(x * .40, y * .97, .012, c * .8, S.METAL, (0, y * .485, z * .16), floor=False), box(x * .98, .13, z * .98, tone(pick(rng, STONE)), S.CONCRETE, (0, .065, 0), .025)]
    parts += [board((s * x * .44, .10, z * .40), (s * x * .18, y * .42, z * .12), .04, .035, c, S.METAL) for s in (-1, 1)]
    w, h0, h1, f = x * .36, .14, y * .97, -z * .11
    n = 5
    for i in range(n):
        h = (h1 - h0) / n
        m = h0 + (i + .5) * h
        parts.append(box(w, h * .975, .012, tone("c0baa8", rng, .05), S.PAINT, (0, m, f), .003, floor=False))
        hue = tone(RED if i % 2 else "2f4a60", rng, .06)
        for j in range(5):
            s = 1 if j % 2 else -1
            parts.append(chip(w * (.62 if j % 2 == 0 else .40), h * .085, .003, hue, S.PAINT, (-w * .48 + w * (.31 if j % 2 == 0 else .20), m + (j / 5 - .40) * h, f - .0075), floor=False))
        parts += [chip(w * .10, h * .42, .003, hue, S.PAINT, (-w * .43, m + (.18 if i % 2 else -.18) * h * 1.0, f - .0075), floor=False), write(str((1, 2, 3, 5, 8)[i]), (w * .16, m - h * .16, f - .006), h * .32, "2b2927")]
    for i in range(6):
        parts.append(leaf(rng, (rng.uniform(-.3, .3) * x, rng.uniform(.12, .30) * y, f - .02), .12, pick(rng, ("5a6138", "6b6a42")), rng.normal(0, .3), 1.35))
    return tidy(rust(grime(S.join(parts), y * .30, .6, linear("565a3c")), seed % 40, .4, S.METAL), size, 1.05)


# ---------------------------------------------------------------- 栏杆、桩子、路障
def crowd_barrier(size, seed):
    """隔离护栏：两节镀锌管焊的护栏挂在一起，竖条细密，有一节撞弯了，脚片外撇。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, c = [], tone(pick(rng, ("8f908b", "85857c", "9a9a90")), rng, .05)
    for s in (-1, 1):
        w, k, bent = x * .485, c * rng.uniform(.9, 1.08), rng.random() < .3
        r, h0, h1 = .10, .18, y * .985
        ring_ = [(-w / 2 + r, h0), (w / 2 - r, h0), (w / 2 - r * .3, h0 + r * .3), (w / 2, h0 + r), (w / 2, h1 - r), (w / 2 - r * .3, h1 - r * .3), (w / 2 - r, h1), (-w / 2 + r, h1), (-w / 2 + r * .3, h1 - r * .3), (-w / 2, h1 - r), (-w / 2, h0 + r), (-w / 2 + r * .3, h0 + r * .3)]
        push = lambda u, h: (.10 * math.exp(-((u / w - .1) * 5) ** 2) * (h / y) if bent else 0)
        q = loop([(u, h, push(u, h)) for u, h in ring_], .020, k, S.METAL, 5, True)
        n = 13
        for i in range(1, n):
            u = (i / n - .5) * w
            q.append(rod((u, h0, push(u, h0)), (u + (.03 * math.sin(i * 2.1) if bent and 4 < i < 9 else 0), h1, push(u, h1)), .0075, k * 1.05, S.METAL, 4, False))
        for u in (-.36, .36):
            q += [rod((u * w, h0, 0), (u * w, .025, -z * .46), .017, k * .9, S.METAL, 5), rod((u * w, h0, 0), (u * w, .025, z * .46), .017, k * .9, S.METAL, 5)]
        if rng.random() < .35:                                      # 挂着的小牌
            q += [box(.42, .28, .010, tone(pick(rng, ("b08a34", RED, CREAM)), rng, .05), S.PAINT, (0, y * .66, -.026), .003, 0, 0, rng.normal(0, .04), floor=False)] + scribble(rng, (0, y * .66, -.032), .32, .16, 2, "2f2b27")
        parts.append(S.place(S.join(q), (s * x * .2475, 0, s * .012), 1.0, rng.normal(0, .012)))
    return tidy(rust(grime(S.join(parts), .30, .45), seed % 40, .40, S.METAL), size, 1.05)


def flag_pole(size, seed):
    """警戒桩：轮胎里浇了水泥插着一根杆，缠着红白警示带，两截带尾和小旗飘着。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = min(x, z) * .5
    parts = [lathe([(r * .62, .0), (r * .98, .025), (r, .06), (r * .97, .10), (r * .62, .12), (r * .56, .105), (0, .105)], 14, np.stack([tone("2c2d2e")] * 5 + [tone("85806f")] * 2), S.RUBBER, shade=(.6, .9, 1.1, 1.15, 1.1, 1, 1.05))]
    lean = rng.normal(0, .03, 2)
    top = np.array([lean[0], y * .985, lean[1]])
    parts.append(rod((0, .06, 0), top, .018, pick(rng, ("a08d56", "8a8982", "7a5a3c")), S.BARK, 6))
    for i in range(4):
        a, b = (.60 + i * .085), (.60 + (i + .52) * .085)
        parts.append(rod(top * [a, a, a], top * [b, b, b], .0215, (RED, CREAM)[i % 2], S.PAINT, 6, False))
    for s, h, l in ((1, .90, .24), (-1, .72, .20)):                 # 旗和带尾
        turn = rng.normal(0, .5) + (0 if s > 0 else math.pi)
        u = np.linspace(0, 1, 5)
        wide = .15 if s > 0 else .055
        up = np.stack([u * l * r * 6.6 * .9, .02 * np.sin(u * 7 + seed) - u * u * .05, .025 * np.sin(u * 8 + seed)], -1)
        up[:, 0] = np.minimum(up[:, 0], r * .98)
        low = up - np.stack([0 * u, wide * (1 - (u if s > 0 else 0 * u) * .92), 0 * u], -1)
        g = np.stack([low, up])
        hue = tone(RED if s > 0 else "b9a65c", rng, .08)
        q = S.join([sheet(g, hue, S.FABRIC, up=(0, 0, -1), angle=80), sheet(g + [0, 0, .003], hue * .8, S.FABRIC, up=(0, 0, 1), angle=80)])
        parts.append(S.place(q, top * h, 1.0, turn))
    return tidy(grime(S.join(parts), .20, .45), size, 1.08)


def guard_stone(size, seed):
    """护栏桩：水泥方桩刷着红白漆，顶上抹了角，磕掉的地方露出石子，桩身穿着一截旧钢缆。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, w = tone(pick(rng, STONE), rng, .06), min(x, z) * .50
    lean = rng.normal(0, .02, 2)
    _, edge = S.oblong(w / 2, w / 2, w * .13)
    p, _ = edge(np.arange(20) / 20)
    rows = ((1.10, 0), (1.04, .10), (1.0, y * .40), (1.0, y * .42), (1.0, y * .60), (1.0, y * .62), (1.0, y * .82), (.97, y * .90), (.62, y * .985))
    g = np.stack([np.stack([p[:, 0] * k + lean[0] * h, np.full(20, h), p[:, 1] * k + lean[1] * h], -1) for k, h in rows])
    a = np.arange(20)
    chipd = lambda i: (.55 + .45 * np.sin(a * 1.9 + seed + i * 2.3)).clip(0, 1)[:, None]
    red, white = tone(RED, rng, .08), tone(CREAM, rng, .06)
    hue = []
    for i, (_, h) in enumerate(rows):
        t = h / y
        base = c * np.array((.6, .85, .95, 1, 1, 1, 1, 1.05, 1.15))[i]
        paint_ = red if .41 < t < .61 or t > .95 else white if .61 <= t <= .91 else None
        hue.append(np.broadcast_to(base, (20, 3)) if paint_ is None else base * (1 - chipd(i) * .85) + paint_ * chipd(i) * .85)
    parts = [sheet(g, np.stack(hue), S.CONCRETE, away=(0, y / 2, 0), angle=34, around=True), plate(g[-1], hue[-1].mean(0) * 1.05, S.CONCRETE, up=(0, 1, 0))]
    h, k = y * .70, w / 2 + .008
    parts.append(box(w + .030, .050, w + .030, tone("5b4a3c"), S.RUST, (lean[0] * h, h, lean[1] * h), .012, floor=False))
    parts += loop([(.0, h - .01, -k - .02), (.022, h - .06, -k - .035), (.0, h - .11, -k - .030), (-.020, h - .06, -k - .035), (.0, h - .01, -k - .02)], .010, "4b4038", S.RUST, 4)
    parts += loop([(.0, h - .10, -k - .03), (.010, h - .20, -k - .026), (-.006, h - .30, -k - .030)], .012, "4b4038", S.RUST, 4)
    for i in range(4):
        q = S.rock(20 + int(rng.integers(14)), 5, .8, .1)
        t = rng.uniform(0, TAU)
        parts.append(S.place(q._replace(tint=q.tint * c * .9), (math.cos(t) * x * .34, .02, math.sin(t) * z * .34), rng.uniform(.06, .10, 3), t))
    parts += [leaf(rng, (rng.uniform(-.4, .4) * x, .02, rng.choice((-1, 1)) * z * .36), rng.uniform(.08, .13), "66703c", None, .9) for _ in range(3)]
    return tidy(grime(mossy_tint(S.join(parts), seed, .35), y * .3, .5), size, 1.06)


def trail_rail(size, seed):
    """步道栏杆：四根仿木桩穿两道圆木横杆，接头用铁箍，横杆磨得发亮，有一段松了往下掉。"""
    from moonwatch_art4_kinds import log, paint
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = pick(rng, ("8a7355", "7a6248", "8f7d62", "6f6352"))
    parts, us = [], (-.485, -.165, .165, .485)
    for u in us:
        r = min(z * .42, .075)
        parts.append(S.place(lathe([(r * 1.15, 0), (r * 1.02, .10), (r, y * .55), (r * .96, y * .93), (r * .70, y * .985), (0, y * .99)], 9, tone(c, rng, .08), S.WOOD, phase=rng.uniform(0, 1), shade=(.55, .85, .95, 1.05, 1.28, 1.25)), (u * x, 0, 0), 1.0, 0, 0, rng.normal(0, .008)))
        parts.append(S.place(ring(r * 1.05, .016, .90, tone("4f4a44"), S.RUST, 9, "y"), (u * x, y * .80, 0)))
    drop = int(rng.integers(3)) if rng.random() < .30 else -1
    for h, r in ((.80, .045), (.42, .038)):
        for i in range(3):
            a, b = us[i] * x, us[i + 1] * x
            low = -.24 if h < .5 and i == drop else 0
            q = paint(log(int(rng.integers(8)), 8, 3, S.WOOD), c, .10, rng)
            m = np.array([(a + b) / 2, h * y + low / 2, 0])
            parts.append(S.place(q, m, (math.hypot(b - a, low) * 1.02, 2 * r, 2 * r), 0, rng.uniform(0, 1), math.atan2(low, b - a)))
    q = S.join(parts)
    k = np.clip(np.sin(q.pos[:, 0] * 2.3 + seed) - .3, 0, 1)[:, None] * np.clip(q.normal[:, 1:2], 0, 1) * .5
    return tidy(grime(q._replace(tint=q.tint * (1 - k) + linear("66703c") * k), .28, .5), size, 1.08)


def queue_rope(size, seed):
    """排队栏杆：四根铜头立柱拉着褪色的绒绳，软软垂着，有一截脱了钩拖在地上。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    metal, parts = tone(pick(rng, ("9a8548", "8f908b", "7a6a4a")), rng, .05), []
    us = (-.44, -.147, .147, .44)
    ws = [rng.normal(0, .02) * z for _ in us]
    fallen = int(rng.integers(3)) if rng.random() < .4 else -1
    for u, w in zip(us, ws):
        r = min(z * .44, .19)
        parts.append(S.place(lathe([(r, 0), (r, .018), (r * .93, .034), (r * .40, .060), (.030, .085), (.024, y * .10), (.024, y * .86), (.036, y * .87), (.036, y * .90), (.022, y * .915), (.036, y * .945), (.030, y * .98), (0, y * .99)], 12, metal, S.METAL, shade=(.6, .95, 1.1, 1.0, .8, .85, 1, 1.15, 1.1, .8, 1.1, 1.25, 1.3)), (u * x, 0, w), 1.0, 0, 0, rng.normal(0, .015)))
    rope = tone(pick(rng, ("7f3a34", "4f5f55", "5a4a5c")), rng, .06)
    for i in range(3):
        a, b = np.array([us[i] * x + .035, y * .875, ws[i]]), np.array([us[i + 1] * x - .035, y * .875, ws[i + 1]])
        t = np.linspace(0, 1, 9)
        if i == fallen:
            p = [a + (b - a) * k * .8 + [0, -(a[1] - .022) * min(1, k * 3.2) ** .8, .12 * math.sin(k * 5)] for k in t]
        else:
            p = [a + (b - a) * k + [0, -.30 * y * 4 * k * (1 - k) * .75, 0] for k in t]
        parts += loop(p, .020, rope, S.FABRIC, 5)
        parts += [S.place(lathe([(0, -.03), (.026, -.022), (.026, .022), (0, .03)], 7, metal, S.METAL, axis="x"), q) for q in (p[0], p[-1])]
    return tidy(grime(S.join(parts), .12, .4), size, 1.05)


def water_barrier(size, seed):
    """隔离水马：滚塑的空心墩，上窄下宽，几道竖凹槽，两只叉孔，反光条磨花了，注水口的塞子还在。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    red, white = tone(pick(rng, ("965040", "8f5a40", "a06448")), rng, .07), tone(CREAM, rng, .05)          # 晒褪了色的
    c = red if rng.random() < .62 else white
    prof = [(-.48, 0), (-.49, .17), (-.45, .25), (-.31, .46), (-.27, .60), (-.25, .82), (-.17, .97), (-.10, .985), (.10, .985), (.17, .97), (.25, .82), (.27, .60), (.31, .46), (.45, .25), (.49, .17), (.48, 0)]
    edge = (.10, .125, .30, .325)                                   # 半边的凹槽起止
    us = np.array(sorted({-.495, -.475, *(-e for e in edge), *edge, .475, .495}))
    deep = lambda u: .72 if .11 < abs(u) < .315 else 1.0
    g, hue = [], []
    for w, h in prof:
        k = np.array([deep(u) if .24 < h < .83 else 1.0 for u in us]) * np.where(np.abs(us) > .49, .90, 1)
        g.append(np.stack([us * x, np.full(len(us), h * y), w * z * k], -1))
        hue.append(np.tile(c * (.86 + .26 * h), (len(us), 1)) * np.where(k < .85, .86, 1.0)[:, None])
    g = np.stack(g)
    parts = [sheet(g, np.stack(hue), S.PAINT, away=(0, y * .35, 0), angle=30)]
    parts += [plate(g[:, i], c * .92, S.PAINT, up=(s, 0, 0)) for s, i in ((-1, 0), (1, -1))]
    for s in (-1, 1):
        parts += [chip(.22, .085, .012, "2a1d18", S.RUBBER, (u * x, y * .105, s * z * .487), floor=False) for u in (-.21, .21)]
        band = [(u, rng.uniform(.05, .09)) for u in (-.40, 0, .40)]
        parts += [S.place(chip(l * x * 1.4, .14, .006, white if c is red else red, S.PAINT, floor=False), (u * x, y * .70, s * (z * .262 + .002)), 1.0, 0, -s * .10) for u, l in band]
    parts.append(S.place(lathe([(.055, 0), (.055, .018), (.040, .028), (0, .028)], 10, tone("35332f"), S.RUBBER), (x * .40, y * .980, 0)))
    if rng.random() < .4:
        parts.append(S.place(crumple(rng, .30, .22, .03, "7a6a4c", S.LEAVES), (x * rng.uniform(-.3, .3), 0, -z * .40)))
    return tidy(grime(S.join(parts), y * .32, .55), size, 1.03)


def cone(rng, h=.68, r=.19):
    """一只路锥：方底座、收腰的锥身、一道反光圈，顶上开着口。"""
    c, w = tone(pick(rng, ("a8502f", "9c4a30", "b0603a")), rng, .08), tone(CREAM, rng, .06)
    parts = [box(r * 2, .035, r * 2, tone("2f2d2b"), S.RUBBER, (0, .0175, 0), .010)]
    rows = [(r * .78, .035), (r * .72, .055), (r * .58, h * .34), (r * .56, h * .35), (r * .41, h * .60), (r * .39, h * .61), (r * .19, h * .985), (r * .13, h), (r * .10, h * .97)]
    hue = [c * .75, c, c, w, w, c, c * 1.1, c * 1.2, tone("241a15")]
    parts.append(lathe(rows, 12, np.stack(hue), S.PAINT, shade=np.ones(9)))
    return grime(S.join(parts), .22, .45)


def cones(gap):
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = size
        n, parts = max(int(round(x / gap)), 3), []
        flat = int(rng.integers(n)) if rng.random() < .55 else -1
        for i in range(n):
            q = cone(rng, y * .985, min(z * .46, x / n * .46))
            u = ((i + .5) / n - .5) * x * .97
            if i == flat:
                parts.append(S.place(q, (u, 0, 0), (1.03, .92, 1.03), rng.uniform(-.4, .4), rng.normal(0, .03), rng.choice((-1, 1)) * .085))   # 被碰歪、压矮了一点；躺倒的话原地会留一只看不见的锥
            else:
                parts.append(S.place(q, (u + rng.normal(0, .015), 0, rng.normal(0, .02)), 1.0, rng.uniform(-.4, .4), rng.normal(0, .02), rng.normal(0, .02)))
        return tidy(S.join(parts), size, 1.08)
    return make


def barbed(size, seed):
    """拒马：两副角钢叉架，底脚焊着横铁，顶上架一根刷红白漆的粗梁，刺丝绕着梁一圈圈缠过去。人和子弹碰到的就是这根梁。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = tone(pick(rng, ("5b5650", "6b4a38", "4f5a55")), rng, .05), []
    for u in (-.353, .353):
        for s in (-1, 1):
            parts.append(board((u * x + s * .03, .02, s * z * .47), (u * x + s * .03, y * .93, -s * z * .10), .060, .060, c * rng.uniform(.9, 1.1), S.METAL))
            parts.append(box(.34, .035, .12, c * .85, S.METAL, (u * x, .018, s * z * .45), .008))
        parts.append(board((u * x, y * .24, -z * .33), (u * x, y * .24, z * .33), .05, .05, c * .9, S.METAL))
        parts.append(box(.16, .13, .16, c * .95, S.METAL, (u * x, y * .84, 0), .012, floor=False))
    parts.append(board((-x * .353, y * .235, 0), (x * .353, y * .235, 0), .07, .07, c * .95, S.METAL))
    n, high = 9, y * .885
    for i in range(n):
        parts.append(box(x * .99 / n, .135, .135, tone(RED if i % 2 else CREAM, rng, .10), S.PAINT, (((i + .5) / n - .5) * x * .99, high, 0), .014, floor=False))
    t = np.linspace(0, 1, 118)                                      # 刺丝
    a = t * TAU * 11
    p = np.stack([(t - .5) * x * .95 + .04 * np.sin(a * 2), high + np.sin(a) * y * .135, np.cos(a) * z * .185], -1)
    wire = tone("6f6b64", rng, .06)
    parts += loop(p, .0065, wire, S.METAL, 3)
    for i in range(3, 117, 4):
        d = np.array([rng.normal(0, 1), rng.normal(0, 1), rng.normal(0, 1)])
        d /= np.linalg.norm(d)
        parts.append(rod(p[i] - d * .032, p[i] + d * .032, .005, wire * 1.25, S.METAL, 3, False))
    return tidy(rust(grime(S.join(parts), .25, .5), seed % 40, .5, S.METAL), size, 1.05)


def toll_gate(size, seed):
    """收费道闸：黄机箱带斜纹，长杆一节红一节白，杆尾挂着配重，落在叉架上，中间被撞弯了一点。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("a9853c", "b9ae98", "5f7382")), rng, .05)
    w = x * .11
    at = -x * .5 + w * .55
    parts = [box(w, y * .74, z * .88, c, S.PAINT, (at, y * .41, 0), .018), box(w * 1.14, .055, z * .98, tone("6b675c"), S.CONCRETE, (at, .027, 0), .012), box(w * 1.08, .045, z * .96, c * .8, S.PAINT, (at, y * .80, 0), .014)]
    for i in range(3):
        q = [(-.5, -.10), (.5, .18), (.5, .34), (-.5, .06)]
        parts.append(spot(np.array(q) * [w * .92, y * .5], "2b2927", (at, y * (.22 + i * .15), -z * .44), 1, .004))
    parts += [chip(w * .5, .10, .006, "3f4a50", S.GLASS, (at, y * .69, -z * .445), floor=False), S.place(lathe([(.035, 0), (.038, .02), (.034, .055), (0, .070)], 9, tone("a5402f"), S.GLASS), (at, y * .82, 0))]
    n, h = 12, y * .885
    us = np.linspace(at + w * .2, x * .49, n + 1)
    sag = lambda u: h - .035 * math.sin((u - us[0]) / (us[-1] - us[0]) * math.pi) - .02 * math.exp(-((u - x * .15) * 3) ** 2)
    parts += [rod((us[i], sag(us[i]), -z * .10), (us[i + 1], sag(us[i + 1]), -z * .10), .036 - .0008 * i, tone(RED if i % 2 else CREAM, rng, .08), S.PAINT, 8, i in (0, n - 1)) for i in range(n)]
    parts += [box(.20, .15, z * .55, tone("4b4a47"), S.METAL, (at - .02, h, -z * .10), .012), rod((at, y * .74, -z * .05), (at, h, -z * .10), .035, "5b5a55", S.METAL, 7)]
    e = x * .465
    parts += [box(.05, y * .80, .05, tone("77756d"), S.METAL, (e, y * .40, -z * .10), .006), box(.16, .05, z * .8, tone("77756d"), S.METAL, (e, .025, 0), .008)] + [board((e, y * .78, -z * .10), (e + s * .0, y * .92, -z * .10 + s * .055), .05, .018, tone("77756d"), S.METAL) for s in (-1, 1)]
    return tidy(rust(grime(S.join(parts), y * .28, .5), seed % 40, .3, S.PAINT), size, 1.05)


def ground_post(size, seed):
    """接地桩：打进地里的角钢，铜编织带螺栓压着，黄绿漆带，挂一块搪瓷小牌。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [box(.055, y * .985, .012, tone("77756d", rng, .05), S.METAL, (0, y * .4925, .02), .003), box(.012, y * .985, .055, tone("6b6962", rng, .05), S.METAL, (-.022, y * .4925, .045), .003), foot(rng, 0, .02, min(x, z) * .46, .10)]
    parts += [chip(.060, y * .07, .018, tone("a9953c" if i % 2 else "55694a", rng, .06), S.PAINT, (0, y * (.62 + i * .07), .018), floor=False) for i in range(4)]
    p = [(.01, y * .54, .0), (.05, y * .50, -.05), (.09, y * .30, -.07), (.07, y * .10, -.10), (.02, .03, -z * .45)]
    parts += loop(p, .013, "8a5f38", S.METAL, 5) + [S.place(lathe([(0, -.014), (.020, -.012), (.020, .012), (0, .014)], 6, tone("8f8a7c"), S.METAL, axis="z"), (.01, y * .54, .0))]
    parts += [box(x * .72, .15, .010, tone("b9b39c", rng, .05), S.PAINT, (0, y * .885, -.004), .003, 0, 0, rng.normal(0, .05), floor=False), spot([(-.5, -.42), (.5, -.42), (0, .5)], "b08a34", (0, y * .892, -.010), .10, .003), draw([(.06, .28), (-.10, -.02), (.08, -.02), (-.05, -.34)], .07, "2b2927", (0, y * .885, -.012), .10, .004)]
    return tidy(rust(grime(S.join(parts), y * .25, .5), seed % 40, .5, S.METAL), size, 1.08)


def net_post(size, seed):
    """渔网桩：泡黑的木桩，桩头磨圆，缠着旧网和绳，挂两只浮子，下半截一圈水线。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, c = min(x, z) * .24, tone(pick(rng, ("6b5642", "5a4a3c", "7a654c")), rng, .06)
    parts = [lathe([(r * 1.12, 0), (r * 1.05, y * .20), (r, y * .55), (r * .94, y * .92), (r * .70, y * .98), (0, y * .985)], 9, c, S.WOOD, shade=(.45, .55, .92, 1.05, 1.3, 1.25))]
    net = tone(pick(rng, ("4f6a62", "6a7058", "5f6c78")), rng, .06)
    for i in range(5):
        parts.append(S.place(ring(r * 1.02 + .016, .017, .78, net * rng.uniform(.8, 1.2) if i % 2 else tone("93804f"), S.FABRIC, 10, "y"), (0, y * (.70 + i * .032), 0), 1.0, 0, rng.normal(0, .12), rng.normal(0, .12)))
    a = rng.uniform(-2.2, -.9)
    d, e = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)])
    for i in range(6):                                              # 垂下来的网
        u = (i / 5 - .5) * .16
        p = [d * (r + .02) + e * u * (1 + t) + [0, y * (.70 - .34 * t), 0] + d * .035 * math.sin(t * 3 + i) for t in (0, .35, .7, 1)]
        parts += loop(p, .006, net, S.FABRIC, 3)
        if i < 5:
            parts += [rod(p[k] + e * 0, p[k] + e * .032 * (1 + k * .33) + [0, -.02, 0], .005, net, S.FABRIC, 3, False) for k in (1, 2, 3)]
    for i in range(2):
        parts.append(S.place(lathe([(0, -.05), (.034, -.03), (.040, 0), (.034, .03), (0, .05)], 7, tone(pick(rng, ("a8502f", "b9a888", "7a5a3c")), rng, .06), S.PAINT, angle=80), d * (r + .055) + e * (i - .5) * .10 + [0, y * (.36 - i * .05), 0]))
    return tidy(grime(S.join(parts), y * .3, .5, linear("4a4c34")), size, 1.10)


# ---------------------------------------------------------------- 园区设施
def park_bench(size, seed):
    """长椅：铸铁腿弯着，木条座面和靠背，漆皮起了壳，中间一根是后来换的新木条。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    iron, parts = tone(pick(rng, ("3f4543", "4a4640", "3a4650")), rng, .05), []
    c = tone(pick(rng, ("5f6f4c", "7d5a3c", "8a4f38", "6f6a55")), rng, .06)
    seat, back = y * .53, z * .30
    for s in (-1, 1):
        u = s * x * .425
        side = [(u, 0, -z * .44), (u, y * .10, -z * .40), (u, seat - .02, -z * .36), (u, seat - .03, z * .16), (u, y * .74, back * 1.18), (u, y * .985, z * .47)]
        parts += loop(side, .020, iron, S.METAL, 5) + loop([(u, 0, z * .46), (u, y * .22, z * .30), (u, seat - .03, z * .14)], .020, iron, S.METAL, 5)
        parts += loop([(u, seat - .02, -z * .38), (u, y * .76, -z * .40), (u, y * .80, -z * .20), (u, y * .78, z * .30)], .016, iron, S.METAL, 5)
        parts.append(box(.09, .018, .10, iron, S.METAL, (u, .009, -z * .43), .004))
    new = int(rng.integers(7))
    for i in range(7):
        k = tone("a98a5c", rng, .05) if i == new and rng.random() < .6 else c * rng.uniform(.86, 1.12)
        if i < 4:
            q, at, tilt = box(x * .985, .030, z * .115, k, S.PLANKS, b=.008, floor=False), (rng.normal(0, .005), seat + .004, -z * .33 + i * z * .138), 0
        else:
            t = (i - 4) / 2
            q, at, tilt = box(x * .985, y * .100, .026, k, S.PLANKS, b=.008, floor=False), (rng.normal(0, .005), y * (.665 + t * .255), z * (.245 + t * .165)), .22
        parts.append(S.place(q, at, 1.0, 0, tilt, rng.normal(0, .003)))
    if rng.random() < .45:
        parts.append(S.place(crumple(rng, .32, .24, .02, "b7ae98", S.PAINT, (5, 4)), (x * rng.uniform(-.3, .3), seat + .022, -z * .10), 1.0, rng.uniform(-.4, .4)))
    parts += [leaf(rng, (rng.uniform(-.45, .45) * x, seat + .025, rng.uniform(-.3, .1) * z), .09, pick(rng, ("8a6a3c", "9c5a34", "7a7a42")), None, .05) for _ in range(4)]
    return tidy(grime(S.join(parts), y * .30, .45), size, 1.05)


def viewing_deck(size, seed):
    """观景木栈台：防腐木条横铺，缝里透着黑，边上一圈收边板，换过两根新的，缺了一角。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    base, parts = tone(pick(rng, ("8a7355", "7d6a50", "8f8069")), rng, .05), []
    parts.append(chip(x * .97, .02, z * .94, "2a241d", S.DIRT, (0, y * .52, 0)))
    n = 19
    w = x * .985 / n
    miss = int(rng.integers(2, n - 2)) if rng.random() < .35 else -1
    for i in range(n):
        if i == miss:
            continue
        c = tone("a98d62", rng, .05) if rng.random() < .08 else base * rng.uniform(.82, 1.14)
        parts.append(box(w * .93, y * .10, z * .985 - rng.uniform(0, .03), c, S.PLANKS, (((i + .5) / n - .5) * x * .985, y * .935, rng.normal(0, .006)), .008, rng.normal(0, .003), 0, rng.normal(0, .004)))
    for s in (-1, 1):
        parts.append(box(x * .985, y * .30, .045, base * .85, S.PLANKS, (0, y * .72, s * z * .465), .010, floor=False))
        parts.append(box(.045, y * .30, z * .90, base * .85, S.PLANKS, (s * x * .470, y * .72, 0), .010, floor=False))
        parts += [box(.11, y * .86, .11, base * .72, S.WOOD, (u * x, y * .43, s * z * .42), .012) for u in (-.45, -.15, .15, .45)]
    parts += [leaf(rng, (rng.uniform(-.48, .48) * x, y * .99, rng.uniform(-.46, .46) * z), rng.uniform(.08, .13), pick(rng, ("8a6a3c", "9c5a34", "7a7a42", "a8843c")), None, .05) for _ in range(6)]
    return tidy(grime(S.join(parts), y * .55, .5), size, 1.02)


def litter_bin(size, seed):
    """垃圾桶：木条围的圆桶套着黑袋子，或者带圆顶的铁皮桶，投口塞满了纸杯和袋子。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, parts = min(x, z) * .46, []
    if rng.random() < .55:
        c, n = tone(pick(rng, ("7d5a3c", "6f6a52", "8a6b48")), rng, .06), 14
        parts.append(lathe([(r * .82, .03), (r * .82, y * .80), (r * .74, y * .80)], 14, tone("2a2826"), S.RUBBER, shade=(.6, .9, 1)))
        for i in range(n):
            a = i / n * TAU
            parts.append(S.place(box(.030, y * .80, r * TAU / n * .80, c * rng.uniform(.84, 1.14), S.PLANKS, b=.006), (math.cos(a) * r * .92, y * .402, math.sin(a) * r * .92), 1.0, -a))
        parts += [S.place(ring(r * k, .016, .955, tone("4b4a47"), S.METAL, 14, "y"), (0, y * h, 0)) for k, h in ((1.0, .14), (1.0, .72))]
        rim = [(math.cos(a) * r * (.97 + .05 * math.sin(a * 5 + seed)), y * (.845 + .018 * math.sin(a * 3 + seed)), math.sin(a) * r * (.97 + .05 * math.sin(a * 5 + seed))) for a in np.arange(14) / 14 * TAU]
        inner = [(p[0] * .72, y * .80, p[2] * .72) for p in rim]
        out = [(p[0] * 1.02, y * .76, p[2] * 1.02) for p in rim]
        parts.append(sheet(np.stack([np.array(out), np.array(rim), np.array(inner)]), tone("2f2e2d"), S.RUBBER, up=(0, 1, 0), angle=70, around=True))
        parts.append(disc(r * .86, y * .755, "1c1a18", S.RUBBER, 12))
        top = y * .765
    else:
        c = tone(pick(rng, ("55694a", "4f6470", "8a4f38", "77736a")), rng, .06)
        parts.append(lathe([(r * .92, 0), (r * .95, .03), (r * .95, y * .66), (r * 1.0, y * .67), (r * 1.0, y * .70), (r * .95, y * .71)], 18, c, S.PAINT, shade=(.55, .85, 1, 1.12, 1.15, .8)))
        parts.append(disc(r * .93, y * .70, "231f1b", S.RUBBER, 14))
        for a in np.arange(4) / 4 * TAU + .78:
            parts.append(rod((math.cos(a) * r * .88, y * .69, math.sin(a) * r * .88), (math.cos(a) * r * .84, y * .83, math.sin(a) * r * .84), .012, c * .8, S.METAL, 4, False))
        parts.append(S.place(lathe([(r * 1.02, y * .81), (r * 1.03, y * .83), (r * .90, y * .89), (r * .55, y * .955), (0, y * .985)], 18, c * 1.05, S.PAINT, shade=(.6, .95, 1.05, 1.12, 1.18), angle=70), (0, 0, 0), 1.0, 0, rng.normal(0, .02), rng.normal(0, .02)))
        top = y * .695
    spots = [(math.cos(i * 2.4) * r * .55 * math.sqrt(i / 6), top + .02, math.sin(i * 2.4) * r * .55 * math.sqrt(i / 6)) for i in range(5)]
    for p in spots:                                                 # 里头的垃圾
        k = rng.integers(3)
        hue = tone(pick(rng, ("b9b29c", "8f4436", "55708a", "a9843f", "6f7a55")), rng, .08)
        q = lathe([(.030, -.05), (.040, .05), (.036, .05), (.0, .03)], 7, hue, S.PAINT, shade=(.7, 1.1, .8, .5)) if k else crumple(rng, .16, .14, .07, "9a927c", S.PAINT, (4, 4))
        parts.append(S.place(q, p, 1.0, rng.uniform(0, 6), rng.normal(0, .7), rng.normal(0, .7)))
    if rng.random() < .5:
        parts.append(S.place(lathe([(.030, -.05), (.040, .05), (.036, .05), (0, .03)], 7, tone("b9b29c"), S.PAINT, axis="x", shade=(.7, 1.1, .8, .5)), (x * .36, .04, -z * .38), 1.0, rng.uniform(0, 3)))
    return tidy(grime(S.join(parts), y * .25, .5), size, 1.05)


def pull_bar(size, seed):
    """单杠：两根粗钢管立在水泥墩里，横杠中间磨得锃亮，柱上缠着一截红布条。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("5f7382", "7a6a4a", "6f7a6a")), rng, .06)
    r = min(z * .22, .040)
    parts = []
    for s in (-1, 1):
        u = s * x * .465
        parts += [S.place(lathe([(r, 0), (r, y * .985 - .04), (r * .7, y * .985), (0, y * .985)], 9, c, S.PAINT, shade=(.7, 1, 1.15, 1.2)), (u, 0, 0)), box(.22, .09, z * .97, tone(pick(rng, STONE)), S.CONCRETE, (u * .985, .045, 0), .02), S.place(ring(r * 1.5, .035, .66, c * .85, S.METAL, 9, "y"), (u, y * .925, 0))]
        parts.append(rod((u, y * .52, 0), (u - s * .0, y * .54, -r * 1.5), .010, "4b4a47", S.METAL, 5))
    n = 7
    us = np.linspace(-.475, .475, n + 1) * x
    parts += [rod((us[i], y * .925, 0), (us[i + 1], y * .925, 0), .019, tone("a3a19a" if 1 < i < 5 else "6b5a4a", rng, .05), S.METAL, 8, i in (0, n - 1)) for i in range(n)]
    u = rng.choice((-1, 1)) * x * .465
    parts += [S.place(ring(r * 1.12, .05, .88, tone("93382c"), S.FABRIC, 9, "y"), (u, y * .62, 0))] + drape(rng, u - .035, u + .035, y * .60, .26, tone("93382c"), .012, -r * 1.3, 3, 4)
    parts.append(S.place(crumple(rng, x * .55, z * .9, .010, "8f7f5f", S.DIRT, (7, 3)), (0, 0, 0)))
    return tidy(rust(grime(S.join(parts), y * .22, .5), seed % 40, .4, S.PAINT), size, 1.05)


def suitcase(rng, l, h, d, color, hard):
    """一只行李箱，平放：长 l 沿 x，厚 h，深 d。"""
    c = tone(color, rng, .06)
    q = [box(l, h, d, c, S.PAINT if hard else S.FABRIC, (0, h / 2, 0), min(h * .24, .035))]
    if hard:
        q += [chip(.018, h * 1.02, d * .90, c * .82, S.PAINT, (u * l, h / 2, 0), floor=False) for u in (-.30, -.15, 0, .15, .30)]
    else:
        q += [chip(.05, h * 1.03, d * .99, c * .62, S.FABRIC, (u * l, h / 2, 0), floor=False) for u in (-.24, .24)] + [box(l * .42, .018, d * .42, c * 1.12, S.FABRIC, (0, h + .004, -d * .10), .008)]
    q.append(chip(l * 1.005, .012, d * 1.005, tone("2f2d2b"), S.METAL, (0, h * .52, 0), floor=False))
    q += loop([(-.07, h * .55, -d / 2), (-.06, h * .55, -d / 2 - .035), (.06, h * .55, -d / 2 - .035), (.07, h * .55, -d / 2)], .010, "2f2d2b", S.RUBBER, 4)
    q += [S.place(lathe([(0, -.012), (.022, -.012), (.022, .012), (0, .012)], 7, tone("262422"), S.RUBBER, axis="z"), (l / 2 + .004, h * .5 + e * h * .3, s * d * .36)) for s in (-1, 1) for e in (-1, 1)]
    if rng.random() < .6:
        q.append(chip(.10, .003, .07, pick(rng, ("b9a35c", "b9b29c", "8f4436")), S.PAINT, (rng.uniform(-.2, .2) * l, h + (.012 if not hard else .002), rng.uniform(0, .25) * d), rng.uniform(-.4, .4)))
    return S.join(q)


def luggage(size, seed):
    """游客丢下的行李：两三只箱子摞着，一只立着靠在旁边，一只半开着，衣服露在外头。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    colors = [("7f3f36", "3f5a68", "5f6a4c", "a5834a", "4b4a50", "8a6a4c")[i] for i in rng.permutation(6)]
    w, parts, top = x * .66, [], 0.0
    for i, (k, h) in enumerate(((1.0, .32), (.90, .26), (.70, .22))):
        q = suitcase(rng, w * k, y * h, z * (.80 - i * .10), colors[i], rng.random() < .5)
        parts.append(S.place(q, (-x * .16 + rng.normal(0, .015), top, z * .05 + rng.normal(0, .01)), 1.0, rng.normal(0, .10 + .05 * i)))
        top += y * h
    q = suitcase(rng, y * .78, x * .24, z * .60, colors[3], True)
    parts.append(S.place(q, (x * .245, y * .40, z * .08), 1.0, rng.normal(0, .08), 0, -math.pi / 2 + .06))
    parts += loop([(x * .40, y * .76, -.06), (x * .40, y * .96, -.06), (x * .40, y * .96, .10), (x * .40, y * .76, .10)], .009, "8f908b", S.METAL, 4)
    parts += drape(rng, -x * .30, -x * .06, y * .325, y * .20, tone(pick(rng, ("6f8a92", "a9604c", "b39a5e")), rng, .08), .015, -z * .37, 5, 4)
    parts += [S.place(crumple(rng, .26, .18, .05, pick(rng, ("8c5146", "4d6478", "9a927c"))), (x * .26, 0, -z * .34), 1.0, rng.uniform(0, 3)), S.place(lathe([(.13, 0), (.14, .010), (.075, .02), (.070, .065), (.05, .085), (0, .088)], 12, tone("bda46a"), S.STRAW, shade=(.7, 1.1, .8, 1, 1.12, 1.1)), (-x * .18, top, z * .02), 1.0, 0, .08, .05)]
    return tidy(grime(S.join(parts), .14, .4), size, 1.04)


def kiosk(size, seed):
    """小卖部：木板亭子，前面敞着卖货的窗口，架上一排排瓶罐零食，条纹雨棚，招牌三个字，外头摆着冰柜和空瓶筐。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, trim = tone(pick(rng, ("5f7f7c", "8a6a48", "7f8a62", "8a5a48")), rng, .05), tone("b9ae94", rng, .04)
    w, d, h1, sill, cz = x * .90, z * .70, y * .80, y * .36, z * .13
    parts = [box(x * .95, .10, z * .82, tone(pick(rng, STONE)), S.CONCRETE, (0, .05, z * .07), .02)]
    n = 9
    for i in range(n):                                              # 前面窗台以下的护墙板
        parts.append(box(w / n * .94, sill - .10, .035, c * rng.uniform(.88, 1.1), S.PLANKS, (((i + .5) / n - .5) * w, (sill + .10) / 2, cz - d / 2), .006))
    for s in (-1, 1):
        parts += [box(.04, h1 - .10, d, c * .92, S.PLANKS, (s * w / 2, (h1 + .10) / 2, cz), .008), box(.085, h1 - .08, .085, trim, S.PAINT, (s * w / 2, (h1 + .08) / 2, cz - d / 2), .012)]
    parts += [chip(w, h1 - .10, .03, c * .5, S.PLANKS, (0, (h1 + .10) / 2, cz + d / 2)), chip(w, .01, d, "3a322a", S.WOOD, (0, sill * .8, cz)), box(w * 1.06, .045, .30, trim * .95, S.PLANKS, (0, sill + .02, cz - d / 2 - .07), .010)]
    for k in range(3):                                              # 货架
        yy, zz = sill + .10 + k * (h1 - sill - .16) / 3, cz + d * (.36 - .06 * (2 - k) * 0)
        parts.append(chip(w * .92, .022, .20, "8a6b48", S.WOOD, (0, yy, zz - .06), floor=False))
        u = -w * .43
        while u < w * .42:
            hue, m = tone(pick(rng, ("a4483a", "b8923c", "4a6f86", "5f7a55", "b9b29c", "7a4a6a")), rng, .1), rng.uniform(.045, .09)
            hh = rng.uniform(.10, .19)
            if rng.random() < .5:
                parts.append(chip(m * 1.6, hh, .09, hue, S.PAINT, (u + m, yy + .011 + hh / 2, zz - .09), rng.normal(0, .05)))
            else:
                parts.append(S.place(lathe([(m * .5, 0), (m * .5, hh * .62), (m * .2, hh * .82), (m * .2, hh), (0, hh)], 6, hue, S.GLASS, shade=(.7, 1, 1.05, 1.2, 1.2)), (u + m, yy + .011, zz - .09)))
            u += m * 2.1 + rng.uniform(.0, .03)
    parts += goods(rng, -w * .44, w * .42, cz - d / 2 - .06, sill + .042, (2, 3, 4))
    top = y * .855
    parts += [box(w * 1.08, .05, d * 1.12, c * .75, S.WOOD, (0, h1 + .025, cz), .012), box(w * 1.02, .035, d * 1.05, tone("6f6a5c", rng, .06), S.SHEET, (0, h1 + .065, cz), .008)]
    parts += awning(rng, x * .985, z * .46, y * .705, h1 + .03, STRIPES[int(rng.integers(4))], 9, .03, .10, (0, -z * .265))
    parts += [rod((s * x * .47, y * .70, -z * .485), (s * w / 2, y * .60, cz - d / 2), .014, "5b5a55", S.METAL, 5) for s in (-1, 1)]
    bw, bh, by, bz = x * .74, y * .150, y * .905, cz - d * .42       # 招牌
    parts += [box(bw, bh, .05, trim, S.PAINT, (0, by, bz), .010, 0, .10, floor=False)] + [rod((s * bw * .36, h1 + .05, bz + .04), (s * bw * .36, by + bh * .3, bz + .04), .015, "5b5a55", S.METAL, 5) for s in (-1, 1)]
    k = bh * .78
    sign = write("小卖部", (-k * 1.95, -k * .5, -.027), k, RED, 1.45, lift=.004)
    parts.append(S.place(sign, (0, by, bz), 1.0, 0, .10))
    parts += [S.place(crate_bottles(rng, .42, .28, .30), (x * .36, .0, -z * .36), 1.0, rng.normal(0, .1)), box(.50, .46, .34, tone(pick(rng, ("b9b4a4", "8f4436")), rng, .05), S.PAINT, (-x * .33, .23, -z * .33), .03, rng.normal(0, .06))]
    parts += [box(.46, .03, .30, tone("6f8a92"), S.GLASS, (-x * .33, .475, -z * .33), .008), S.place(lathe([(0, 0), (.07, .0), (.05, .06), (.03, .085), (0, .09)], 9, tone("b9a35c"), S.METAL, shade=(1.2, 1, 1, .9, .9)), (0, y * .66, -z * .16))]
    return tidy(grime(rust(S.join(parts), seed % 40, .15, S.PAINT), y * .16, .5), size, 1.04)


def crate_bottles(rng, l, h, d):
    """塑料周转筐里插着空瓶。"""
    c, q = tone(pick(rng, ("8a4a34", "4f6a55", "55708a")), rng, .06), []
    for s in (-1, 1):
        q += [chip(l, h * .40, .016, c * k, S.PAINT, (0, t * h, s * (d / 2 - .008)), floor=False) for t, k in ((.22, .85), (.72, 1.0))] + [chip(.016, h * .40, d, c * k, S.PAINT, (s * (l / 2 - .008), t * h, 0), floor=False) for t, k in ((.22, .85), (.72, 1.0))]
    q.append(chip(l * .96, .01, d * .96, "241f1b", S.RUBBER, (0, h * .30, 0)))
    for i in range(4):
        for j in range(3):
            if rng.random() < .8:
                q.append(S.place(lathe([(.034, 0), (.034, h * .55), (.013, h * .80), (.014, h * .95), (0, h * .95)], 6, tone(pick(rng, ("4f6a4c", "6b4a30", "7f9490")), rng, .08), S.GLASS, shade=(.6, 1, 1.05, 1.2, .8)), ((i - 1.5) * l * .235, h * .28, (j - 1) * d * .30)))
    return S.join(q)


def flag_base(size, seed):
    """旗杆台：三层石台阶，四角矮柱，中间半截旗杆，升旗绳打着结，落了一地叶子。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts, h0 = tone(pick(rng, STONE), rng, .05), [], 0.0
    for k, h in ((.99, .16), (.80, .15), (.60, .15)):
        parts.append(box(x * k, y * h, z * k, c * rng.uniform(.92, 1.08), S.CONCRETE, (0, h0 + y * h / 2, 0), .025))
        n = 4
        for i in range(1, n):                                       # 石板缝
            u = (i / n - .5) * x * k
            parts += [chip(.010, .003, z * k * .95, c * .45, S.CONCRETE, (u, h0 + y * h + .001, 0)), chip(x * k * .95, .003, .010, c * .45, S.CONCRETE, (0, h0 + y * h + .001, u * z / x))]
        h0 += y * h
    parts += [box(.30, .16, .30, c * 1.05, S.CONCRETE, (0, h0 + .08, 0), .03), S.place(lathe([(.09, 0), (.085, .05), (.052, .07), (.048, y - h0 - .18), (.030, y - h0 - .165), (0, y - h0 - .165)], 12, tone("8f908b", rng, .05), S.METAL, shade=(.7, 1, .8, 1.05, 1.2, 1.2)), (0, h0 + .16, 0))]
    p = [(.055, y * .97, 0), (.062, y * .80, -.02), (.075, h0 + .22, -.03), (.12, h0 + .03, -.10), (.24, h0 + .02, -.16)]
    parts += loop(p, .010, "b9ae8c", S.FABRIC, 4) + [S.place(coil(rng, .10, .022, "b9ae8c", 2), (.22, h0, -.22))]
    for s in (-1, 1):
        for e in (-1, 1):
            parts += [box(.15, y * .30, .15, c * rng.uniform(.95, 1.1), S.CONCRETE, (s * x * .43, y * .30, e * z * .43), .025), S.place(lathe([(.085, 0), (.085, .025), (.05, .05), (.06, .09), (.035, .125), (0, .13)], 9, c * 1.08, S.CONCRETE, shade=(.8, 1, .8, 1.05, 1.1, 1.15)), (s * x * .43, y * .45, e * z * .43))]
    parts += [leaf(rng, (rng.uniform(-.46, .46) * x, y * .17, rng.choice((-1, 1)) * z * rng.uniform(.41, .47)), rng.uniform(.09, .14), pick(rng, ("8a6a3c", "9c5a34", "7a7a42")), None, .05) for _ in range(8)]
    return tidy(grime(mossy_tint(S.join(parts), seed, .4), y * .3, .5), size, 1.03)


def reflector(size, seed):
    """反光板：铝框绷着银白的布，中间鼓着一点皱，架在两只灯脚上，边上夹着几只大力夹。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, m = [], tone("8f908b", rng, .05)
    h0, h1, w = y * .20, y * .985, x * .96
    n, k = 11, 9
    u, v = np.meshgrid(np.linspace(-.5, .5, n), np.linspace(0, 1, k))
    puff = .035 * np.sin((u + .5) * math.pi) * np.sin(v * math.pi) + .010 * np.sin(u * 17 + v * 9 + seed)
    g = np.stack([u * w * .96, h0 + v * (h1 - h0), -.012 - puff], -1)
    parts += [sheet(g, tone("c9c6b9") * (1 + .10 * np.sin(u * 11 + v * 13 + seed))[..., None], S.FABRIC, up=OUT, angle=75), sheet(g + [0, 0, .012], tone("4a4a48"), S.FABRIC, up=(0, 0, 1), angle=75)]
    for a, b, d, e in ((0, h0, w, .045), (0, h1 - .02, w, .045), (-w * .49, (h0 + h1) / 2, .045, h1 - h0), (w * .49, (h0 + h1) / 2, .045, h1 - h0)):
        parts.append(box(d, e, .045, m, S.METAL, (a, b, 0), .010, floor=False))
    for s in (-1, 1):
        parts += [rod((s * w * .46, .03, .02), (s * w * .46, y * .75, .03), .018, "3f4040", S.METAL, 6), box(.28, .03, z * .95, tone("3f4040"), S.METAL, (s * w * .44, .015, 0), .006)]
    parts += [chip(.05, .09, .07, pick(rng, ("a9843f", "8f4436")), S.PAINT, (a * w, b, 0), floor=False) for a, b in ((-.3, h1 - .02), (.32, h1 - .02), (.49, y * .55))]
    return tidy(grime(S.join(parts), y * .15, .4), size, 1.05)


# ---------------------------------------------------------------- 墙
def shed_sheet(size, seed):
    """铁皮工棚板：旧波纹铁皮钉在木档上，三张颜色各不同，锈穿了几处，下沿卷起来。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, c = [], wood(rng)
    for u in (-.485, -.02, .485):
        parts.append(box(.09, y * .985, .08, c * rng.uniform(.85, 1.1), S.WOOD, (u * x, y * .4925, z * .20), .012, 0, 0, rng.normal(0, .006)))
        parts.append(board((u * x, .02, z * .46), (u * x, y * .55, z * .22), .06, .05, c * .85))
    parts += [box(x * .985, .075, .05, c * .95, S.WOOD, (0, h * y, z * .08), .010, floor=False) for h in (.16, .52, .90)]
    m = 3
    for i in range(m):
        n = 28
        w = x * .99 / m
        u, t = np.meshgrid(np.linspace(-.02, 1.02, n + 1), np.array([.015, .12, .35, .65, .985]))
        wave = np.array([0, 1, 1, 0])[np.arange(n + 1) % 4] * .028
        base = tone(pick(rng, ("7a5a45", "77756d", "56707c", "66766a", "8a5a3c")), rng, .06)
        lift, tilt = rng.uniform(-.02, .0), rng.normal(0, .008)
        curl = -.08 * np.clip(.10 - t, 0, 1) * 8 * np.clip(np.sin(u * 5 + seed + i), 0, 1)
        g = np.stack([-x * .495 + (i + u) * w + tilt * t, t * y + lift * (t > .9), z * .03 - wave[None] - .006 * (i % 2) + curl], -1)
        k = np.clip(.55 * np.clip(np.sin(u * 13 + i * 2.3 + seed), 0, 1) ** 3 * (1.2 - t) + np.clip(.32 - t, 0, 1) * 1.8, 0, .9)[..., None]
        hue = (base * (.82 + .24 * (wave > .01))[None, :, None]) * (1 - k) + linear("6b4027") * k
        parts += [sheet(g, hue, S.PAINT, up=OUT, angle=30), sheet(g[[0, 2, 4]] + [0, 0, .010], hue[[0, 2, 4]] * .65, S.RUST, up=(0, 0, 1), angle=30)]
        for h in (.16, .52, .90):
            parts += [tab(.024, .024, "3a3733", S.METAL, (-x * .495 + (i + v) * w, h * y, z * .03 - .036)) for v in (.12, .5, .88)]
    for _ in range(int(rng.integers(1, 4))):                         # 锈穿的窟窿
        a, b, r = rng.uniform(-.42, .42) * x, rng.uniform(.12, .5) * y, rng.uniform(.05, .11)
        for q, col, e in ((1.35, "5a3420", .034), (1.0, "15120f", .037)):
            parts.append(spot([(math.cos(t) * r * q * rng.uniform(.75, 1.2), math.sin(t) * r * q * rng.uniform(.75, 1.2)) for t in np.arange(9) / 9 * TAU], col, (a, b, z * .03), 1, e, S.RUST))
    return tidy(grime(S.join(parts), .30, .5), size, 1.03)


BREACH = ((-1.54, 2.69), (-1.05, 2.20), (-.80, 1.92), (.53, .74), (1.20, .98), (1.65, 1.37), (2.51, 1.56))   # 断墙挡得住子弹的台阶：到横坐标几米为止、有多高


def ruined_wall(size, seed):
    """断墙：砖墙塌了半截，断口忽高忽低、豁着几处牙口，灰皮大片掉了，脚下一堆碎砖。

    哪头高、豁口在哪都照碰撞的台阶砌：看得见砖的地方挡得住子弹，看着豁开的地方打得过去。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    course, l = .115, .27
    n = int(x * .985 / l)
    l = x * .985 / n
    stop = np.array([next(k for e, k in BREACH if (i + .5 - n / 2) * l * 5 / x < e) for i in range(n)]) * y / 2.8
    h = np.clip(np.floor(stop / course) - 1 - (rng.random(n) < .30), 2, None) * course      # 顶上还要搁一块散砖，少砌一皮
    brick, plaster = ("85523e", "775041", "8f6350", "966f5c"), tone(pick(rng, ("b0a68e", "a39c88", "9fa394")), rng, .04)
    us, d, parts = (np.arange(n + 1) / n - .5) * x * .985, z * .62, []
    base = tone(pick(rng, brick[:3]), rng, .05)
    for s in (-1, 1):                                               # 墙身：一列一条，砖色一块块差一点
        for i in range(n):
            m = max(int(h[i] / .23), 1)
            v = np.linspace(0, h[i], m + 1)
            g = np.stack([np.stack([us[i:i + 2], np.full(2, k), np.full(2, s * d / 2)], -1) for k in v])
            hue = base * (1 + .16 * np.sin(i * 1.7 + v * 5 + seed) * np.cos(v * 9 - i))[:, None]
            parts.append(sheet(g, np.repeat(hue[:, None], 2, 1), S.BRICK, up=(0, 0, s)))
    for i in range(n):                                              # 断口上剩下的砖：缺角、错位、半块
        k = rng.uniform(.55, 1.0)
        parts.append(box(l * .97 * k, course * .94, d * rng.uniform(.78, 1.02), tone(pick(rng, brick), rng, .10), S.BRICK, ((us[i] + us[i + 1]) / 2 + rng.choice((-1, 1)) * l * (1 - k) * .45, h[i] + course * .44, rng.normal(0, .012)), .014, rng.normal(0, .05), rng.normal(0, .03), rng.normal(0, .04)))
        parts.append(plate([(us[i], h[i], -d / 2), (us[i + 1], h[i], -d / 2), (us[i + 1], h[i], d / 2), (us[i], h[i], d / 2)], base * .9, S.RUBBLE, up=(0, 1, 0)))
        if rng.random() < .35 and h[i] < y * .8:
            parts.append(box(l * .52, course * .92, d * rng.uniform(.4, .8), tone(pick(rng, brick), rng, .10), S.BRICK, (us[i] + l * rng.uniform(.2, .8), h[i] + course * 1.38, rng.normal(0, .03)), .014, rng.normal(0, .25)))
        for j in (i - 1, i + 1):
            if 0 <= j < n and h[j] < h[i] - .02:
                u = us[i] if j < i else us[i + 1]
                parts.append(plate([(u, h[j], -d / 2), (u, h[j], d / 2), (u, h[i], d / 2), (u, h[i], -d / 2)], tone(pick(rng, brick), rng, .08) * .85, S.BRICK, up=(np.sign(j - i), 0, 0)))
    for e, u in ((-1, 0), (1, -1)):
        parts.append(plate([(us[u], 0, -d / 2), (us[u], 0, d / 2), (us[u], h[u], d / 2), (us[u], h[u], -d / 2)], base * .9, S.BRICK, up=(e, 0, 0)))
    for s in (-1, 1):                                               # 还挂着的灰皮：边口碎，盖住小半面墙
        for i in rng.permutation(n - 4)[:4]:
            top, at = min(h[i:i + 4]) * rng.uniform(.80, 1.0), us[i] + l * 2
            edge = np.concatenate([us[[0, -1]], us[:-1][h < top], us[1:][h < top]])          # 墙头和豁口：灰皮只能挂在有砖的地方
            w = min(rng.uniform(1.0, 2.0), np.abs(edge - at).min() / .56)
            pts = [(math.cos(a) * w * .5 * rng.uniform(.70, 1.10), math.sin(a) * top * .47 * rng.uniform(.72, 1.06)) for a in np.arange(17) / 17 * TAU]
            q = spot(pts, plaster * rng.uniform(.92, 1.06), (0, 0, 0), 1, .014, S.PLASTER)
            q = q if s < 0 else S.place(q, yaw=math.pi)
            parts.append(S.place(q, (at, top * .5 + .01, s * d / 2)))
    low = np.argmin(h)
    for i in range(24):                                             # 墙根的碎砖，豁口底下堆得厚
        a = np.clip(rng.normal(us[low], x * .18) if i < 15 else rng.uniform(-.48, .48) * x, -x * .47, x * .47)
        s, k = rng.choice((-1, 1)), rng.uniform(.5, 1.0)
        parts.append(chip(.22 * k, .10 * k, .12 * k, tone(pick(rng, brick + ("b0a68e",)), rng, .12), S.BRICK, (a, .05 * k + rng.uniform(0, .05), s * z * rng.uniform(.34, .47)), rng.uniform(0, 3), rng.normal(0, .3), rng.normal(0, .3), floor=False))
    parts.append(S.place(crumple(rng, x * .96, z * .98, .05, "7a6350", S.RUBBLE, (16, 5)), (0, 0, 0)))
    return tidy(grime(S.join(parts), .35, .4), size, 1.04)


def panel_wall(size, seed):
    """半截预制板墙：立着的水泥板断了一块，钢筋头从断口弯出来，板缝漏着锈水。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts, n = tone("918c7f"), [], 5
    w, d, flip = x * .985 / n, z * .42, rng.choice((-1, 1))
    tops = np.array([(.97, .97), (.97, .93), (.86, .60), (.46, .34), (.30, .38)])[::flip]
    for i in range(n):
        a, b = tops[i] * y if flip > 0 else tops[i][::-1] * y
        k = 7
        us = np.linspace(-.5, .5, k) * w * .985
        broke = min(a, b) < .9 * y
        h = np.interp(np.linspace(0, 1, k), (0, 1), (a, b)) + (rng.normal(0, .06, k) if broke else 0)
        h = np.clip(h, .2, y * .985)
        at, hue = (i + .5 - n / 2) * w, c * rng.uniform(.9, 1.08)
        for s in (-1, 1):
            rows = np.stack([np.stack([us, h * t, np.full(k, s * d / 2)], -1) for t in (0, .35, .7, 1)])
            v = np.array([.80, .95, 1.0, 1.05])[:, None, None] * (1 - .14 * np.clip(np.sin(us * 9 + seed + i), 0, 1))[None, :, None]
            parts.append(S.place(sheet(rows, hue * v, S.CONCRETE, up=(0, 0, s), angle=50), (at, 0, 0)))
        cap = np.stack([np.stack([us, h, np.full(k, s * d / 2)], -1) for s in (-1, 1)])
        parts.append(S.place(sheet(cap, hue * 1.12, S.RUBBLE if broke else S.CONCRETE, up=(0, 1, 0), angle=25), (at, 0, 0)))
        parts += [plate([(at + e * w * .4925, 0, -d / 2), (at + e * w * .4925, 0, d / 2), (at + e * w * .4925, h[0 if e < 0 else -1], d / 2), (at + e * w * .4925, h[0 if e < 0 else -1], -d / 2)], hue * .8, S.CONCRETE, up=(e, 0, 0)) for e in (-1, 1)]
        if broke:
            for j in range(4):
                u = us[1 + j] if j < 5 else 0
                p = np.array([at + u, h[1 + j] - .02, rng.uniform(-.3, .3) * d])
                q, r_ = p + [rng.normal(0, .05), rng.uniform(.10, .22), rng.normal(0, .04)], None
                parts += loop([p, q, q + [rng.normal(0, .12), rng.uniform(-.02, .12), rng.normal(0, .06)]], .012, "6b4027", S.RUST, 5)
        for s in (-1, 1):                                           # 板面的框线
            m = min(h) - .16
            if m > .3:
                parts += [chip(w * .80, .022, .010, hue * .78, S.CONCRETE, (at, v, s * (d / 2 + .002)), floor=False) for v in (.16, m)] + [chip(.022, m - .16, .010, hue * .78, S.CONCRETE, (at + e * w * .40, (m + .16) / 2, s * (d / 2 + .002)), floor=False) for e in (-1, 1)]
    for i in range(n + 1):
        t = tops[min(i, n - 1)].min() * y if i in (0, n) else max(tops[i - 1].max(), tops[i].max()) * y
        parts.append(box(.16, min(t * 1.0, y * .98), z * .78, c * .9, S.CONCRETE, (np.clip((i - n / 2) * w, -x * .485, x * .485), min(t, y * .98) / 2, 0), .02))
    for _ in range(16):
        q = S.rock(20 + int(rng.integers(14)), 5, .8, .1)
        parts.append(S.place(q._replace(tint=q.tint * c * rng.uniform(.85, 1.1)), (rng.uniform(-.1, .48) * x * flip, .05, rng.choice((-1, 1)) * z * rng.uniform(.32, .46)), rng.uniform(.10, .24, 3) * [1, .8, .6], rng.uniform(0, 6)))
    return tidy(grime(mossy_tint(S.join(parts), seed, .25), .5, .45), size, 1.03)


BUILD = {
    "禁猎告示牌": no_hunting, "步道指示牌": trail_sign, "导览牌": tour_board, "厂区限速牌": speed_sign, "宣传栏（保护动物）": wildlife_board, "景区界碑": boundary_stone, "山路里程碑": milestone,
    "广告灯箱": light_box, "露天展板": exhibit, "黑板报架": chalkboard, "水文标尺架": water_gauge, "隔离护栏": crowd_barrier, "警戒彩旗桩": flag_pole, "护栏桩": guard_stone, "步道栏杆段": trail_rail,
    "排队栏杆": queue_rope, "隔离水马": water_barrier, "一排路锥": cones(.6), "路锥组": cones(.5), "拒马": barbed, "收费道闸": toll_gate, "接地桩": ground_post, "渔网桩": net_post,
    "长椅": park_bench, "观景木栈台": viewing_deck, "垃圾桶": litter_bin, "单杠": pull_bar, "游客的行李箱堆": luggage, "售货亭": kiosk, "旗杆台": flag_base, "反光板": reflector,
    "铁皮工棚板": shed_sheet, "断墙": ruined_wall, "半截预制板墙": panel_wall,
}
SIZES = {
    "禁猎告示牌": (1.5, 2, .3), "步道指示牌": (.8, 2, .3), "导览牌": (1.5, 2.2, .3), "厂区限速牌": (.6, 2.2, .3), "宣传栏（保护动物）": (2.5, 2, .3), "景区界碑": (.6, 1.2, .3), "山路里程碑": (.5, 1, .3),
    "广告灯箱": (2, 2.4, .5), "露天展板": (3, 2, .3), "黑板报架": (3, 2.2, .4), "水文标尺架": (.5, 2.5, .3), "隔离护栏": (4, 1.1, .3), "警戒彩旗桩": (.3, 1.5, .3), "护栏桩": (.4, 1, .4), "步道栏杆段": (5, 1.1, .2),
    "排队栏杆": (4, 1, .5), "隔离水马": (2, .9, .5), "一排路锥": (3, .7, .4), "路锥组": (2, .7, .4), "拒马": (3, 1.2, 1), "收费道闸": (4, 1.2, .3), "接地桩": (.3, 1.2, .3), "渔网桩": (.3, 1.6, .3),
    "长椅": (2, .8, .6), "观景木栈台": (4, .4, 2), "垃圾桶": (.6, 1, .6), "单杠": (2.5, 2.2, .2), "游客的行李箱堆": (1, .8, .6), "售货亭": (2.5, 2.6, 2), "旗杆台": (2, 1, 2), "反光板": (2, 2, .2),
    "铁皮工棚板": (4, 2.4, .3), "断墙": (5, 2.8, .5), "半截预制板墙": (6, 2.8, .4),
}
