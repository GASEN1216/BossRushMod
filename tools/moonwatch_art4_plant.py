"""望月川第四批美术：厂区、矿洞、片场的器具——料车、箱柜、缆盘、墩子、电气设备。

写法同 moonwatch_art4_wares：收 (宽, 高, 深) 米和种子，返回以底面中心为原点的 Shape；正面朝 −z，车头朝 +x。
"""
import math

import numpy as np

import moonwatch_art4_shapes as S
from moonwatch_art4_farm import board, coil, crumple, drape, ring, tab, wood
from moonwatch_art4_goods import STONE, loop, turns
from moonwatch_art4_nature import linear
from moonwatch_art4_signs import CREAM, RED, circle, draw, mossy_tint, spot, write
from moonwatch_art4_wares import TAU, box, chip, crease, grime, lathe, pick, plate, rod, skin, tidy, tone
from moonwatch_art4_yard import rust, sheet

STEEL = ("5b5a55", "6b4a38", "4f5a58", "6f6a5c")
OLIVE = ("5a5f42", "66684a", "4f5740", "6f6a48")


# ---------------------------------------------------------------- 零件
def shell(profile, a, b, r, color, cls=S.METAL, n=16, shade=None, angle=38, floor=.42, under=False):
    """圆角矩形截面的斗：profile = [(长向比例, 宽向比例, 高)...]，先外后内，看得见里头；最后一圈封底。"""
    k = n // 4
    t = np.concatenate([(np.arange(k) / max(k - 1, 1) + i) * math.pi / 2 for i in range(4)])        # 点都花在四个圆角上，直边不加点
    c4 = np.repeat([(1, 1), (-1, 1), (-1, -1), (1, -1)], k, 0) * [a - r, b - r]
    p = c4 + np.stack([np.cos(t), np.sin(t)], -1) * r
    n = k * 4
    g = np.stack([np.stack([p[:, 0] * u, np.full(n, h), p[:, 1] * w], -1) for u, w, h in profile])
    c = tone(color)[None, None] * np.asarray(shade if shade is not None else np.ones(len(profile)), "f8")[:, None, None] * np.ones((1, n, 1))
    pos, tri = skin(g, True)
    first = tri[:n]
    out = np.cross(pos[first[:, 1]] - pos[first[:, 0]], pos[first[:, 2]] - pos[first[:, 0]])
    if (out * (pos[first].mean(1) - [0, g[0, 0, 1], 0])).sum() < 0:
        tri = tri[:, ::-1]
    q = crease(pos, tri, c.reshape(-1, 3), cls, angle)
    return S.join([q, plate(g[-1], tone(color) * floor, cls, up=(0, 1, 0))] + ([plate(g[0], tone(color) * .8, cls, up=(0, -1, 0))] if under else []))


def rail_wheel(r, w, sides=10):
    """带轮缘的矿车轮，轴沿 z，轮缘朝 +z。"""
    return lathe([(0, -w * .7), (r * .28, -w * .7), (r * .34, -w * .2), (r * .80, -w * .2), (r * .86, -w * .5), (r * .88, w * .1), (r, w * .22), (r, w * .5), (0, w * .5)], sides, tone("4f4a45"), S.RUST, axis="z", shade=(1.1, 1.1, .6, .7, 1.2, 1.15, 1.1, .8, .6))


def latch(at, s=1.0, color="8f8a7c"):
    return S.join([chip(.055 * s, .085 * s, .018, color, S.METAL, at, floor=False), chip(.036 * s, .030 * s, .030, "5b5850", S.METAL, np.add(at, (0, .020 * s, -.008)), floor=False)])


def handle(w, h, at, r=.011, color="2f2d2b", cls=S.RUBBER, out=(0, 0, -1)):
    """提手、把手：两头插在面上的一段弯条。"""
    at, o = np.asarray(at, "f8"), np.asarray(out, "f8")
    return loop([at + [-w / 2, 0, 0], at + [-w * .42, 0, 0] + o * h, at + [w * .42, 0, 0] + o * h, at + [w / 2, 0, 0]], r, color, cls, 5)


def louvre(w, h, n, at, color, tilt=.5):
    """百叶：几道斜片。"""
    return [S.place(chip(w, h / n * .80, .010, tone(color) * (1.12 - .05 * i), S.METAL, floor=False), np.add(at, (0, (.5 - (i + .5) / n) * h, 0)), 1.0, 0, tilt) for i in range(n)]


def stencil(rng, at, w, h, color=CREAM, n=5):
    """箱面上刷的字号：看不清的几个块。"""
    out, u = [], -w / 2
    for i in range(n):
        l = w / n * rng.uniform(.45, .85)
        out.append(chip(l, h * rng.uniform(.75, 1.0), .003, tone(color, rng, .10), S.PAINT, np.add(at, (u + l / 2, 0, -.002)), floor=False))
        u += w / n
    return out


def porcelain(r=.085, h=.42, sheds=4, color="6b4a38", sides=11):
    """支柱瓷瓶：一层层伞裙，上下铁帽。"""
    rows, shade = [(r * .62, 0), (r * .62, h * .10), (r * .46, h * .12)], [.8, 1.0, .7]
    for i in range(sheds):
        t = .14 + .72 * i / sheds
        rows += [(r, h * (t + .06)), (r * .97, h * (t + .085)), (r * .50, h * (t + .13))]
        shade += [.74, 1.18, .86]
    rows += [(r * .58, h * .90), (r * .56, h * .985), (0, h)]
    shade += [1.0, 1.1, 1.15]
    c = np.stack([tone("6f6d66")] * 2 + [tone(color)] * (len(rows) - 5) + [tone("6f6d66")] * 3)
    return lathe(rows, sides, c, S.PAINT, shade=shade, angle=44)


def tile(at, w, color, cls=S.METAL):
    """平放着、只看得见朝上那面的小方片。"""
    x, y, z = at
    return plate([(x - w / 2, y, z - w / 2), (x + w / 2, y, z - w / 2), (x + w / 2, y, z + w / 2), (x - w / 2, y, z + w / 2)], tone(color), cls, up=(0, 1, 0))


# ---------------------------------------------------------------- 料车
def tub(rng, size, color=None, under=False):
    """翻斗料车：铆接的船形斗，斗沿翻边，外面几道立筋，两根槽钢托着，四只带轮缘的轮子，前后挂钩。"""
    x, y, z = size
    c = tone(color or pick(rng, ("6b4a38", "5d5a52", "7a5a3c", "4f5f5a", "705046")), rng, .07)
    prof = [(.60, .50, .33), (.80, .80, .48), (.93, .93, .70), (.955, .955, .925), (1.0, 1.0, .93), (1.0, 1.0, .99), (.925, .90, .985), (.89, .87, .70), (.74, .70, .50), (.54, .42, .40)]
    a, b = x * .475, z * .475
    parts = [shell([(u, w, h * y) for u, w, h in prof], a, b, .14, c, S.METAL, 16, (.55, .80, 1.0, 1.08, 1.0, 1.25, 1.1, .62, .46, .36), 36, .34, under)]
    for u in (-.30, 0, .30):                                        # 立筋
        for s in (-1, 1):
            for (_, w0, h0), (_, w1, h1) in zip(prof[1:3], prof[2:4]):
                parts.append(board((u * x, h0 * y, s * b * (w0 + .012)), (u * x, h1 * y, s * b * (w1 + .012)), .060, .020, c * .86, S.METAL, math.pi / 2))
    for s in (-1, 1):
        parts += [chip(x * .90, .085, .065, tone("4b4640", rng, .06), S.RUST, (0, y * .285, s * z * .21), floor=False), chip(.055, .15, z * .56, tone("4b4640", rng, .06), S.RUST, (s * x * .462, y * .29, 0), floor=False), rod((s * x * .25, .15, -z * .34), (s * x * .25, .15, z * .34), .022, "3f3a36", S.RUST, 5, False)]
        parts += [S.place(rail_wheel(.150, .09, 9), (e * x * .25, .150, s * z * .315), 1.0, 0 if s < 0 else math.pi) for e in (-1, 1)]
        parts += loop([(s * x * .485, y * .30, -.045), (s * x * .498, y * .27, -.03), (s * x * .498, y * .27, .03), (s * x * .485, y * .30, .045)], .014, "3f3a36", S.RUST, 4)
    return rust(S.join(parts), int(rng.integers(40)), .55, S.METAL)


def mine_car(load=None, colors=()):
    def make(size, seed):
        from moonwatch_art4_kinds import mound, paint
        rng = np.random.default_rng(seed)
        x, y, z = size
        parts = [tub(rng, size)]
        if load is not None:
            parts.append(S.place(paint(mound(seed % 6, load), pick(rng, colors), .06, rng), (0, y * .72, 0), (x * .84, y * .32, z * .80)))
            for _ in range(6):
                u, v, s = rng.uniform(-.28, .28), rng.uniform(-.24, .24), rng.uniform(.13, .24)
                parts.append(S.place(paint(S.rock(20 + int(rng.integers(14)), 5, .8, .10), pick(rng, colors), .16, rng), (u * x, y * (1.00 - abs(u) * .55 - abs(v) * .5), v * z), (s, s * .65, s), rng.uniform(0, TAU)))
        elif rng.random() < .5:                                     # 空车里剩一层底子
            parts.append(S.place(paint(mound(seed % 6, S.RUBBLE), "6f675a", .06, rng), (rng.uniform(-.1, .1) * x, y * .42, 0), (x * .62, y * .14, z * .48)))
        return tidy(grime(S.join(parts), y * .40, .5), size, 1.03) if load is None else grime(S.join(parts), y * .40, .5)
    return make


def upset_car(size, seed):
    """翻在灰里的料车：四轮朝天扣着，半截埋在灰里，一只轮子歪了。"""
    from moonwatch_art4_kinds import heap
    rng = np.random.default_rng(seed)
    x, y, z = size
    q = tub(rng, (x * .98, y * 1.02, z * .98), under=True)
    parts = [S.place(q, (0, y * .985, 0), 1.0, rng.normal(0, .05), rng.normal(0, .05), math.pi + rng.normal(0, .05))]
    ash = heap(S.DIRT, ("8f8c86", "a19d95", "97938b"))(np.array([x * 1.06, y * .56, z * 1.06]), seed)
    parts.append(S.place(ash, (0, -.02, 0)))
    return tidy(S.join(parts), size, 1.08)


# ---------------------------------------------------------------- 缆、绳、盘
def rope_coil(rng, R, r, h, color, sides=16):
    """一盘钢丝绳：外圈、顶面都看得见一股股的绳棱，里圈发黑。"""
    n, m = max(int(round(h / .085)), 3), 3
    rows, shade = [(R * .97, 0)], [.5]
    for i in range(n):
        rows += [(R + .012, h * (i + .5) / n), (R - .018, h * (i + 1) / n)]
        shade += [1.08, .62]
    for i in range(m):
        t = (R - .02) + (r - R + .04) * (i + .5) / m
        rows += [(t, h + .020), ((R - .02) + (r - R + .04) * (i + 1) / m, h - .006)]
        shade += [1.18, .66]
    rows += [(r, h * .85), (r, .01)]
    shade += [.42, .24]
    parts = [lathe(rows, sides, tone(color), S.METAL, shade=shade, angle=60)]
    for a in np.arange(3) / 3 * TAU + rng.uniform(0, 2):            # 扎三道铁丝
        d = np.array([math.cos(a), 0, math.sin(a)])
        parts += loop([d * (R + .022) + [0, .02, 0], d * (R + .022) + [0, h + .015, 0], d * (r - .010) + [0, h + .015, 0]], .013, "8a7a5c", S.METAL, 3)
    return parts


def wire_coil(size, seed):
    """报废的钢丝绳卷：大的一盘压在底下，小的歪在上头，松脱的一头弹开，断股炸着。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = pick(rng, ("56524b", "5f4a3c", "4b4a48", "6a5340"))
    R, h = min(x, z) * .455, y * .50
    parts = rope_coil(rng, R, R * .52, h, c)
    k, tilt = R * rng.uniform(.66, .78), rng.uniform(.10, .22)
    top = S.join(rope_coil(rng, k, k * .52, y * .28, pick(rng, ("56524b", "6a5340", "4b4a48")), 14))
    parts.append(S.place(top, (rng.normal(0, .04), h + y * .055, rng.normal(0, .04)), 1.0, rng.uniform(0, TAU), tilt, 0))
    a, p = rng.uniform(0, TAU), []
    for t in np.linspace(0, 1, 11):                                 # 弹开的一头
        g = a + t * 4.2
        d = R + .03 + .05 * math.sin(t * 3)
        p.append((math.cos(g) * min(d, x * .49), .05 + h * .9 * (1 - t) ** 2 + .12 * math.sin(t * math.pi), math.sin(g) * min(d, z * .49)))
    parts += loop(p, .020, c, S.METAL, 4)
    for _ in range(4):
        e = np.array(p[-1]) + rng.normal(0, .07, 3) * [1, .6, 1]
        parts.append(rod(p[-1], (e[0], abs(e[1]) + .02, e[2]), .006, tone(c) * 1.3, S.METAL, 3, False))
    return tidy(rust(grime(S.join(parts), .18, .5), seed % 40, .6, S.METAL), size, 1.04)


def cable_heap(size, seed):
    """成卷的电缆：粗黑胶皮缆一圈圈盘在木托盘上，扎带勒着，线头包着胶布露出铜芯。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [chip(x * .92, .05, .12, wood(rng), S.WOOD, (0, .025 + .075 * (k > 0), k * z * .36)) for k in (-1, 1)] + [chip(.13, .04, z * .94, wood(rng), S.PLANKS, (u * x, .085, 0)) for u in (-.40, -.13, .13, .40)]
    c, R, r = tone(pick(rng, ("35353a", "3a3430", "2f3438")), rng, .05), min(x, z) * .46, min(x, z) * .22
    n, h0, top = 6, .105, y * .94
    h = (top - h0) / n
    rows, shade = [], []
    for i in range(n):                                              # 一层一圈粗棱，层间发黑
        d = R - .014 * i - rng.uniform(0, .016)
        rows += [(d - .040, h0 + i * h), (d, h0 + (i + .5) * h)]
        shade += [.42, 1.12 * rng.uniform(.92, 1.08)]
    edge, m = rows[-1][0] - .045, 4
    rows.append((edge, top - .010))
    shade.append(.6)
    for i in range(m):
        t0, t1 = edge + (r - edge) * (i + .5) / m, edge + (r - edge) * (i + 1) / m
        rows += [(t0, top + .032), (t1, top - .010)]
        shade += [1.28, .58]
    rows += [(r - .01, top - .06), (r - .02, h0 + .02)]
    parts.append(lathe(rows, 16, c, S.RUBBER, shade=shade + [.4, .16], angle=70))
    for a in np.arange(3) / 3 * TAU + .4:
        d = np.array([math.cos(a), 0, math.sin(a)])
        parts += loop([d * (R + .010) + [0, h0, 0], d * (R - .050) + [0, h0 + (n - .4) * h, 0], d * (edge - .03) + [0, top + .035, 0], d * (r + .01) + [0, top + .035, 0]], .016, "b0923f", S.FABRIC, 3)
    e = np.array([R * .9, top + .02, -R * .42])
    parts += loop([(R * .55, top + .02, R * .6), (R * .80, top + .06, R * .1), e], .038, c, S.RUBBER, 6) + [rod(e, e + [.03, -.02, -.10], .040, "a5402f", S.PAINT, 6), rod(e + [.03, -.02, -.10], e + [.045, -.035, -.16], .022, "a8693c", S.METAL, 5)]
    return tidy(grime(S.join(parts), .16, .45), size, 1.05)


def reel(rng, D, W, cable, turns_=7):
    """电缆盘：轴沿 z，圆心在原点。两片拼板圆盘、一道铁箍、几颗对穿螺栓，中间绕着缆。"""
    R, w = D / 2, W / 2
    c = tone(pick(rng, ("8a6b48", "7a5d40", "957752")), rng, .06)
    parts = []
    for s in (-1, 1):
        n = 7
        for i in range(n):                                          # 拼板：两头顺着圆弧
            v = np.linspace(-1 + 2 * i / n, -1 + 2 * (i + 1) / n, 5 if i in (0, n - 1) else 3) * R * .98
            v[0], v[-1] = v[0] + .005, v[-1] - .005
            u = np.sqrt(np.maximum((R * .985) ** 2 - v * v, 0))
            pts = list(zip(-u, v)) + list(zip(u[::-1], v[::-1]))
            k = c * rng.uniform(.84, 1.14)
            for e in (-1, 1):
                parts.append(plate([(a_, b_, s * (w - .035) + e * .028) for a_, b_ in pts], k * (1 if e == s else .7), S.PLANKS, up=(0, 0, e)))
        parts.append(S.place(lathe([(R * .975, -.034), (R, -.030), (R, .030), (R * .975, .034)], 22, tone("5f4a3a"), S.RUST, axis="z", shade=(.8, 1.05, 1.05, .8)), (0, 0, s * (w - .035))))
        parts.append(S.place(lathe([(0, -.045), (R * .20, -.045), (R * .20, .045), (0, .045)], 10, tone("57504a"), S.METAL, axis="z", shade=(.9, 1.1, 1.0, .9)), (0, 0, s * (w - .035))))
        parts.append(S.place(lathe([(0, -.050), (R * .075, -.050), (R * .075, .050), (0, .050)], 8, tone("171411"), S.METAL, axis="z"), (0, 0, s * (w - .032))))
        parts += [tab(.05, .05, "3f3a35", S.METAL, (math.cos(a) * R * .42, math.sin(a) * R * .42, s * (w - .001))) for a in np.arange(4) / 4 * TAU + .3]
    r, m = R * rng.uniform(.66, .80), turns_
    rows, shade = [], []
    for i in range(m):
        t0, t1 = (-1 + 2 * i / m) * (w - .07), (-1 + 2 * (i + 1) / m) * (w - .07)
        rows += [(r - .035, t0), (r, (t0 + t1) / 2)]
        shade += [.55, 1.10]
    parts.append(lathe(rows + [(r - .035, w - .07)], 18, tone(cable), S.RUBBER, axis="z", shade=shade + [.55], angle=70))
    a = -.7
    parts += loop([(math.cos(a) * r, math.sin(a) * r, 0), (math.cos(a - .5) * r * 1.10, math.sin(a - .5) * r * 1.10, .05), (math.cos(a - .9) * R * .93, math.sin(a - .9) * R * .93, .10)], .032, cable, S.RUBBER, 5)
    return S.join(parts)


def cable_drum(size, seed):
    """电缆盘平放着，绕着半盘缆，上面搁着人用过的茶缸和扑克。碰撞是平放的圆盘，立起来就对不上了。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    cable = pick(rng, ("2f3033", "3a3430", "4a4038"))
    q = S.place(reel(rng, min(x, z) * .985, y * .90, cable), (0, y * .49, 0), 1.0, rng.uniform(0, TAU), math.pi / 2)
    parts, top = [q], y * .935
    parts += [chip(.09, .06, z * .8, wood(rng), S.WOOD, (u * x, .03, 0)) for u in (-.2, .2)]
    if rng.random() < .55:
        parts += [S.place(lathe([(.045, 0), (.050, .09), (.043, .09), (.040, .02), (0, .02)], 9, tone(pick(rng, ("b9b4a4", "8f4436"))), S.PAINT, shade=(.7, 1.15, .8, .5, .4)), (x * .20, top, -z * .14))]
        parts += [chip(.065, .003, .095, CREAM, S.PAINT, (rng.uniform(-.2, .1) * x, top + .003 * i, rng.uniform(-.25, .1) * z), rng.uniform(0, 3)) for i in range(5)]
    return tidy(grime(S.join(parts), .25, .45), size, 1.03)


# ---------------------------------------------------------------- 箱子
def toolbox(size, seed):
    """铁皮工具箱：梯形盖两坡，提手翻在顶上，两只搭扣，漆皮磕得露铁；有的敞着，扳手榔头露在外头。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("85443a", "52626c", "616a56", "86714c", "6a6862")), rng, .07)
    w, d, h = x * .94, z * .86, y * .56
    body = shell([(1, 1, .0), (1, 1, h * .96), (1.012, 1.018, h), (.965, .945, h), (.955, .93, h * .45)], w / 2, d / 2, .03, c, S.PAINT, 8, (.70, 1.0, 1.15, .8, .42), 30, .40)
    parts = [body] + [chip(w * 1.005, .022, d * 1.012, c * .78, S.PAINT, (0, t * h, 0), floor=False) for t in (.22, .62)]
    opened = rng.random() < .38
    lid = []
    for s in (-1, 1):                                               # 盖：两坡一脊
        lid.append(plate([(-w / 2, 0, s * d / 2), (w / 2, 0, s * d / 2), (w / 2, y * .10, s * d / 2), (-w / 2, y * .10, s * d / 2)], c, S.PAINT, up=(0, 0, s)))
        lid.append(plate([(-w / 2, y * .10, s * d / 2), (w / 2, y * .10, s * d / 2), (w / 2, y * .24, s * d * .16), (-w / 2, y * .24, s * d * .16)], c * 1.12, S.PAINT, up=(0, 1, s)))
        lid.append(plate([(s * w / 2, 0, -d / 2), (s * w / 2, 0, d / 2), (s * w / 2, y * .10, d / 2), (s * w / 2, y * .24, d * .16), (s * w / 2, y * .24, -d * .16), (s * w / 2, y * .10, -d / 2)], c * .9, S.PAINT, up=(s, 0, 0)))
    lid.append(plate([(-w / 2, y * .24, -d * .16), (w / 2, y * .24, -d * .16), (w / 2, y * .24, d * .16), (-w / 2, y * .24, d * .16)], c * 1.2, S.PAINT, up=(0, 1, 0)))
    lid += handle(w * .30, y * .13, (0, y * .24, 0), .016, "3a3835", S.METAL, (0, 1, 0))
    worn_ = np.clip(c * .6 + tone("8f8f88") * .55, 0, 1)
    lid += [chip(w * 1.004, .012, .012, worn_, S.METAL, (0, y * h_, s * d * u), floor=False) for s in (-1, 1) for h_, u in ((.10, .5), (.24, .16))]
    lid += [chip(.05, y * .02, d * .30, c * .8, S.PAINT, (u * w, y * .245, 0), floor=False) for u in (-.36, .36)]
    if opened:
        lid.append(plate([(-w / 2, .002, -d / 2), (w / 2, .002, -d / 2), (w / 2, .002, d / 2), (-w / 2, .002, d / 2)], c * .34, S.PAINT, up=(0, -1, 0)))
        parts.append(S.place(S.join(lid), (0, h + d * .46, d * .47), 1.0, 0, 1.75))
        for i in range(5):                                          # 露着的家伙
            u, l = (i / 4 - .5) * w * .78, rng.uniform(.26, .40)
            k = tone(pick(rng, ("8f8f88", "77756d", "8a5a34", "a5402f")), rng, .06)
            parts.append(S.place(S.join([rod((-l / 2, 0, 0), (l / 2, 0, 0), .014, k, S.METAL if i % 2 else S.WOOD, 5), chip(.07, .035, .05, "85847c", S.METAL, (l / 2, 0, 0), floor=False)]), (u * .6, h * .92 + rng.uniform(0, .05), rng.uniform(-.2, .2) * d), 1.0, rng.uniform(-.5, .5) + (math.pi if i % 2 else 0), 0, rng.uniform(-.1, .25)))
    else:
        parts.append(S.place(S.join(lid), (0, h, 0)))
        parts += [latch((u * w, h * .98, -d / 2 - .010)) for u in (-.30, .30)]
        parts.append(S.place(rod((-.17, .013, 0), (.17, .013, 0), .013, "8f8f88", S.METAL, 5), (x * .30, 0, -z * .47), 1.0, .3))
    parts += [chip(.05, h * .98, .012, c * .82, S.PAINT, (u * w, h * .5, -d / 2 - .004), floor=False) for u in (-.46, .46)]
    for s in (-1, 1):
        parts += loop([(s * w / 2, h * .74, -.09), (s * (w / 2 + .030), h * .60, -.07), (s * (w / 2 + .030), h * .60, .07), (s * w / 2, h * .74, .09)], .012, "3a3835", S.METAL, 4)
    parts.append(chip(w * .24, h * .22, .003, "a5966a", S.PAINT, (-w * .08, h * .42, -d / 2 - .003), 0, 0, rng.normal(0, .05), floor=False))
    parts += stencil(rng, (-w * .08, h * .42, -d / 2 - .005), w * .18, h * .07, "4a3a2c", 4)
    q = rust(S.join(parts), seed % 40, .30, S.PAINT)
    return tidy(grime(q, y * .28, .5), size, 1.03)


def gear_case(size, seed):
    """器材箱：军绿铁皮箱，压着加强筋，四角包铁，两头提手，刷着白字号；有的上面再摞一只小的。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    def one(l, h, d, color):
        c, q = tone(color, rng, .06), []
        q.append(box(l, h * .70, d, c, S.PAINT, (0, h * .35, 0), .022))
        q.append(box(l * 1.012, h * .285, d * 1.018, c * 1.06, S.PAINT, (0, h * .855, 0), .026, floor=False))
        for u in (-.33, 0, .33):
            q += [chip(l * .055, .012, d * .98, c * 1.12, S.PAINT, (u * l, h * 1.0, 0), floor=False)] + [chip(l * .055, h * .62, .012, c * .88, S.PAINT, (u * l, h * .34, s * d / 2), floor=False) for s in (-1, 1)]
        for a in (-1, 1):
            q += [chip(.07, h * .16, .07, c * .62, S.METAL, (a * (l / 2 - .028), h * t, s * (d / 2 - .028)), floor=False) for s in (-1, 1) for t in (.085, .93)]
            q += loop([(a * l / 2, h * .52, -.09), (a * (l / 2 + .035), h * .44, -.07), (a * (l / 2 + .035), h * .44, .07), (a * l / 2, h * .52, .09)], .013, "3a3530", S.RUBBER, 4)
        q += [latch((u * l, h * .70, -d / 2 - .014), 1.1) for u in (-.18, .18)]
        q += stencil(rng, (-l * .02, h * .36, -d / 2 - .010), l * .36, h * .13)
        return S.join(q)
    hue = pick(rng, OLIVE + ("56656d", "6f6a5c"))
    if rng.random() < .52:
        parts = [S.place(one(x * .94, y * .55, z * .92, hue), (0, 0, 0), 1.0, rng.normal(0, .02)), S.place(one(x * .72, y * .43, z * .74, pick(rng, OLIVE + ("8a5a34",))), (x * rng.uniform(-.09, .09), y * .56, rng.normal(0, .02)), 1.0, rng.normal(0, .12))]
    else:
        parts = [one(x * .94, y * .93, z * .92, hue)]
        parts.append(S.place(crumple(rng, x * .5, z * .6, .05, tone(pick(rng, ("77764f", "7a6a4a", "566b78"))) * .72), (x * .14, y * .955, 0), 1.0, rng.uniform(-.3, .3)))
    return tidy(grime(rust(S.join(parts), seed % 40, .25, S.PAINT), y * .26, .5), size, 1.05)


def open_crate(rng, x, y, z, color, slats=3, wall=.022):
    """敞口木箱：四面板条，角上立档，看得见里头。"""
    q = []
    for i in range(slats):
        t, h = (i + .5) / slats, y / slats
        for s in (-1, 1):
            q += [chip(x, h * .93, wall, tone(color, rng, .12), S.PLANKS, (0, t * y, s * (z / 2 - wall / 2)), floor=False), chip(wall, h * .93, z - wall * 2, tone(color, rng, .12), S.PLANKS, (s * (x / 2 - wall / 2), t * y, 0), floor=False)]
    q += [chip(.055, y * .97, .055, tone(color, rng, .06) * .82, S.WOOD, (a * (x / 2 - .045), y * .49, b * (z / 2 - .045)), floor=False) for a in (-1, 1) for b in (-1, 1)]
    q.append(chip(x * .97, .02, z * .97, tone(color) * .4, S.PLANKS, (0, .02, 0)))
    return S.join(q)


def powder_box(size, seed):
    """空炸药箱：钉得密的薄板箱，菱形红标，绳子提手，盖子撬下来斜靠着，里头剩点刨花。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = pick(rng, ("a08558", "937a52", "ab9062"))
    w, h, d = x * .86, y * .68, z * .74
    at = np.array([-x * .04, 0, z * .07])
    parts = [S.place(open_crate(rng, w, h, d, c), at)]
    parts.append(S.place(crumple(rng, w * .9, d * .86, .07, "b99b5f", S.STRAW, (6, 5)), at + [0, h * rng.uniform(.25, .60), 0]))
    red = tone("9a3a2c", rng, .06)
    parts += [spot([(0, .5), (.5, 0), (0, -.5), (-.5, 0)], red, at + [-w * .22, h * .50, -d / 2], h * .62, .004), spot([(0, .5), (.5, 0), (0, -.5), (-.5, 0)], CREAM, at + [-w * .22, h * .50, -d / 2], h * .42, .007), spot([(-.18, -.22), (.18, -.22), (.10, .10), (0, .34), (-.10, .10)], red, at + [-w * .22, h * .50, -d / 2], h * .40, .010)]
    parts += stencil(rng, at + [w * .20, h * .62, -d / 2 - .001], w * .36, h * .14, "4a3a2c", 4) + stencil(rng, at + [w * .16, h * .36, -d / 2 - .001], w * .28, h * .10, "4a3a2c", 5)
    for s in (-1, 1):
        parts += loop([at + [s * w / 2, h * .72, -.10], at + [s * (w / 2 + .030), h * .52, -.06], at + [s * (w / 2 + .030), h * .52, .06], at + [s * w / 2, h * .72, .10]], .011, "a08a5c", S.FABRIC, 4)
    lid = S.join([chip(w * 1.0, .022, d / 3 * .94, tone(c, rng, .12), S.PLANKS, (0, 0, (i - 1) * d / 3)) for i in range(3)] + [chip(.07, .022, d * .96, tone(c) * .85, S.WOOD, (u * w, .020, 0)) for u in (-.36, .36)])
    parts.append(S.place(lid, (x * .06, y * .43, -z * .34), 1.0, rng.normal(0, .06), -1.22, rng.normal(0, .04)) if rng.random() < .5 else S.place(lid, at + [w * .10, h + .03, d * .12], 1.0, rng.uniform(.2, .5), .05, .05))
    if rng.random() < .8:
        parts.append(S.place(rod((0, .012, 0), (.34, .012, 0), .012, "55514a", S.METAL, 5), (-x * .1, h * 1.0 + .012, d * .30), 1.0, .4))
    p = tidy(grime(S.join(parts), y * .25, .45), size, 1.04)
    return p._replace(pos=p.pos * [1, max(1.0, y * .80 / p.pos[:, 1].max()), 1])


def chainsaw_box(size, seed):
    """油锯箱：木箱盖上搁着一把油锯，橙机壳、黑把手、长导板，旁边一只油壶和磨链的锉刀。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = pick(rng, ("7a5d40", "6b5a3f", "55624a"))
    h = y * .56
    parts = [box(x * .95, h, z * .88, tone(c, rng, .06), S.PLANKS, (0, h / 2, 0), .014)] + [chip(.06, h * 1.01, z * .90, tone(c) * .74, S.WOOD, (u * x, h * .505, 0)) for u in (-.36, .36)]
    parts += [latch((u * x, h * .74, -z * .445)) for u in (-.16, .16)] + stencil(rng, (0, h * .36, -z * .442), x * .34, h * .16)
    o = tone(pick(rng, ("b0592c", "a5452f", "a88a34")), rng, .06)
    at = np.array([-x * .20, h, z * .02])
    parts += [S.place(S.join([box(.27, .17, .17, o, S.PAINT, (0, .095, 0), .035), box(.15, .06, .14, tone("33312f"), S.RUBBER, (-.03, .20, 0), .018), chip(.05, .10, .172, o * .72, S.PAINT, (.10, .09, 0), floor=False), *louvre(.12, .10, 3, (-.05, .10, -.090), "2f2d2b")]), at, 1.0, .10)]
    parts += loop([at + [-.12, .06, 0], at + [-.27, .08, 0], at + [-.28, .19, 0], at + [-.12, .22, 0]], .017, "2b2a29", S.RUBBER, 5) + loop([at + [.06, .12, -.09], at + [.06, .27, -.07], at + [.06, .27, .07], at + [.06, .12, .09]], .015, "2b2a29", S.RUBBER, 5)
    bar_ = [(.0, -.036), (.40, -.032), (.455, 0), (.40, .032), (.0, .036)]
    for s in (-1, 1):
        parts.append(S.place(plate([(u, v, s * .008) for u, v in bar_], tone("8f8f88") * (1.0 if s < 0 else .8), S.METAL, up=(0, 0, s)), at + [.15, .085, 0], 1.0, .10))
    edge = np.array(bar_ + bar_[:1])
    for i in range(4):
        a, b = edge[i], edge[i + 1]
        parts.append(S.place(rod((a[0], a[1], 0), (b[0], b[1], 0), .0125, "3f3b36", S.METAL, 4, False), at + [.15, .085, 0], 1.0, .10))
    parts.append(S.place(lathe([(.06, 0), (.06, .10), (.022, .135), (.022, .16), (0, .165)], 8, tone(pick(rng, ("a5402f", "b08a34"))), S.PAINT, shade=(.7, 1, 1.1, .8, 1)), (x * .32, h, z * .20)))
    parts.append(S.place(rod((0, .010, 0), (.26, .010, 0), .009, "9a9a92", S.METAL, 4), (x * .08, h, -z * .26), 1.0, -.2))
    return tidy(grime(S.join(parts), y * .25, .45), size, 1.05)


def costume_trunk(size, seed):
    """戏服箱：包铜角的老皮箱，盖子撑开一条缝，水袖和珠串从里头淌出来。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, brass = tone(pick(rng, ("6b3a2c", "5a4632", "4a3a44")), rng, .06), tone("9a7f42", rng, .05)
    w, h, d = x * .94, y * .56, z * .88
    parts = [box(w, h, d, c, S.FABRIC, (0, h / 2, 0), .020)]
    for u in (-.30, .30):
        parts += [chip(.055, h * 1.005, d * 1.012, tone("8a6b48"), S.WOOD, (u * w, h * .5, 0), floor=False)]
    parts += [chip(.085, .085, .085, brass, S.METAL, (a * (w / 2 - .036), t, b * (d / 2 - .036)), floor=False) for a in (-1, 1) for b in (-1, 1) for t in (.045, h - .045)]
    lid = [box(w * 1.01, y * .16, d * 1.01, c * 1.08, S.FABRIC, (0, y * .08, 0), .030)] + [chip(.055, y * .165, d * 1.02, tone("8a6b48"), S.WOOD, (u * w, y * .083, 0), floor=False) for u in (-.30, .30)] + [chip(.085, .06, .085, brass, S.METAL, (a * (w / 2 - .034), .035, b * (d / 2 - .034)), floor=False) for a in (-1, 1) for b in (-1, 1)]
    lid.append(chip(w * .96, .012, d * .96, tone("7a3f3a"), S.FABRIC, (0, -.002, 0), floor=False))
    parts.append(S.place(S.join(lid), (0, h + d * .13, d * .02), 1.0, 0, .30))
    for i, k in enumerate(rng.permutation(4)[:3]):                  # 露出来的衣料
        hue, u = ("a13c34", "3f6a72", "c0a355", "b7ae98")[k], (i - 1) * w * .28
        parts += drape(rng, u - .10, u + .11, h + .035, y * rng.uniform(.26, .48), tone(hue, rng, .06), .016, -d / 2 - .018, 6, 4, .25, hem=.02)
        parts.append(S.place(crumple(rng, .24, d * .5, .055, hue), (u, h - .005, -d * .22)))
    parts += [S.place(lathe([(0, -.015), (.018, 0), (0, .015)], 5, tone("c9b06a"), S.PAINT), (w * .40 + .010 * math.sin(i * 2), h - .02 - i * .034, -d / 2 - .020)) for i in range(6)]
    parts.append(latch((0, h * .86, -d / 2 - .012), 1.3, "9a7f42"))
    return tidy(grime(S.join(parts), y * .22, .45), size, 1.05)


def insulator_case(size, seed):
    """绝缘子箱：板条箱垫着草，横放、竖放着一只只棕釉和白釉的瓷瓶，有一只碎了。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    w, h, d = x * .95, y * .74, z * .93
    parts = [open_crate(rng, w, h, d, pick(rng, ("8a6b48", "7a5d40")), 3, .026), S.place(crumple(rng, w * .93, d * .90, .06, "b0924f", S.STRAW, (7, 5)), (0, h * .52, 0))]
    for i in range(3):
        for j in range(2):
            if rng.random() < .08:
                continue
            q = porcelain(.105, y * .42, 3, pick(rng, ("6b3f2c", "b7b2a2", "75452f")), 11)
            parts.append(S.place(q, ((i - 1) * w * .30 + rng.normal(0, .008), h * .50, (j - .5) * d * .44), 1.0, rng.uniform(0, 6), rng.normal(0, .06), rng.normal(0, .06)))
    parts += stencil(rng, (0, h * .5, -d / 2 - .002), w * .4, h * .15, "4a3a2c")
    return tidy(grime(S.join(parts), y * .25, .45), size, 1.04)


def fire_sand(size, seed):
    """消防沙箱：红漆斜盖木箱，盖子掀着一半，黄沙堆着，铁锹和尖底桶挂在旁边。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone("9c3a2c", rng, .05)
    w, h, d = x * .95, y * .58, z * .90
    q = open_crate(rng, w, h, d, "9c3a2c", 3, .035)
    parts = [q._replace(cls=np.where(np.isin(q.cls, (S.PLANKS, S.WOOD)), S.PAINT, q.cls).astype("u1"))]
    parts.append(S.place(crumple(rng, w * .92, d * .88, .12, "b89a62", S.DIRT, (9, 6)), (0, h * .72, 0)))
    lid = S.join([box(w * .52, .040, d * 1.04, c * 1.06, S.PAINT, (0, 0, 0), .012, floor=False)] + [chip(w * .10, .012, d * 1.0, CREAM, S.PAINT, (0, .022, 0), floor=False)])
    parts += [S.place(lid, (-w * .245, h + .055, 0), 1.0, 0, -.10), S.place(lid, (w * .26, h + d * .28, d * .40), 1.0, 0, 1.15)]
    parts += [S.place(S.join([rod((0, .0, 0), (0, y * .80, 0), .017, wood(rng), S.WOOD, 6), sheet(np.stack([np.stack([np.linspace(-.10, .10, 5) * k, np.full(5, v), .03 * np.linspace(-1, 1, 5) ** 2 * k], -1) for v, k in ((.0, 1.0), (.14, 1.05), (.24, .9), (.27, .3))]) - [0, .12, 0], tone("8a4436"), S.METAL, up=(0, 0, -1))]), (w * .16, .13, -d / 2 - .035), 1.0, 0, -.06, .10)]
    parts.append(S.place(lathe([(.02, 0), (.11, .20), (.12, .21), (.105, .21), (.02, .05), (0, .05)], 11, c, S.PAINT, shade=(.7, 1.05, 1.2, .8, .4, .4)), (-w * .20, h * .42, -d / 2 - .06), 1.0, 0, .10))
    parts += loop([(-w * .20 - .11, h * .42 + .21, -d / 2 - .06), (-w * .20, h + .02, -d / 2 - .02), (-w * .20 + .11, h * .42 + .21, -d / 2 - .06)], .007, "3a3835", S.METAL, 3)
    return tidy(grime(rust(S.join(parts), seed % 40, .2, S.PAINT), y * .25, .45), size, 1.05)


# ---------------------------------------------------------------- 墩子、块、垛
def camp_block(size, seed):
    """营区的水泥墩：四棱抹角的浇筑块，顶上两只吊环，黄黑斜纹掉了大半，一角崩了露出石子和钢筋。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, STONE), rng, .06)
    parts = [box(x * .98, y * .24, z * .98, c * .92, S.CONCRETE, (0, y * .12, 0), .045)]
    prof = [(.90, .90, .22), (.86, .86, .30), (.80, .80, .90), (.72, .72, .97)]
    _, edge = S.oblong(x / 2, z / 2, .10)
    p, _ = edge((np.arange(20) + .5) / 20)
    corner = np.array([1, -1]) * rng.choice((-1, 1), 2)
    g = np.stack([np.stack([p[:, 0] * u, np.full(20, h * y), p[:, 1] * w], -1) for u, w, h in prof])
    bite = np.clip((g[..., 0] * corner[0] / x + g[..., 2] * corner[1] / z - .62) * 4, 0, 1) * (np.array([0, 0, .7, 1.0])[:, None])
    g[..., 0] -= bite * corner[0] * .13
    g[..., 2] -= bite * corner[1] * .13
    g[..., 1] -= bite * .10
    a = np.arctan2(g[..., 2], g[..., 0])
    stripe = (np.floor((a * 3.2 + g[..., 1] / y * 5.0) / 1.0) % 2 > 0)
    keep = np.clip(np.sin(a * 5 + seed) * np.cos(g[..., 1] * 11 + seed) + .55, 0, 1) * (np.array([0, 1, 1, 0])[:, None]) * (rng.random() < .62)
    hue = c * (1 - keep[..., None] * .8) + np.where(stripe[..., None], tone("a9883c"), tone("35332f")) * keep[..., None] * .8
    parts += [sheet(g, hue * np.array([.72, .92, 1.05, 1.12])[:, None, None], S.CONCRETE, away=(0, y * .5, 0), angle=36, around=True), plate(g[-1], c * 1.08, S.CONCRETE, up=(0, 1, 0))]
    for s in (-1, 1):
        parts += loop([(s * x * .17, y * .95, -.055), (s * x * .17, y * .995, -.040), (s * x * .17, y * .995, .040), (s * x * .17, y * .95, .055)], .013, "6b4027", S.RUST, 5)
    e = np.array([corner[0] * x * .30, y * .86, corner[1] * z * .30])
    parts += [rod(e, e + [corner[0] * .06, .07, corner[1] * .04], .010, "6b4027", S.RUST, 4), rod(e + [0, -.10, 0], e + [corner[0] * .09, -.06, corner[1] * .07], .010, "6b4027", S.RUST, 4)]
    return tidy(grime(mossy_tint(S.join(parts), seed, .35), y * .35, .5), size, 1.03)


def survey_pier(size, seed):
    """观测墩：三级圆台上一根水泥圆柱，顶盘嵌着铜的对中标志，柱身刷着编号，脚下压着一圈碎石。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, R = tone(pick(rng, STONE), rng, .05), min(x, z) * .49
    parts = [lathe([(R, 0), (R, y * .10), (R * .94, y * .115), (R * .78, y * .12), (R * .78, y * .20), (R * .72, y * .215), (R * .50, y * .22), (R * .46, y * .30), (R * .43, y * .80), (R * .50, y * .84), (R * .56, y * .87), (R * .56, y * .95), (R * .52, y * .965), (0, y * .965)], 18, c, S.CONCRETE, shade=(.6, .88, 1.1, .8, .92, 1.1, .75, .85, 1.0, .82, 1.0, 1.1, 1.2, 1.12), angle=34)]
    parts.append(S.place(lathe([(.115, 0), (.115, .014), (.095, .018), (.040, .014), (.040, .034), (0, .036)], 12, tone("9a7f42"), S.METAL, shade=(.8, 1.1, 1.15, .7, 1.1, 1.3)), (0, y * .963, 0)))
    parts += [chip(.20, .006, .012, "6f5a30", S.METAL, (0, y * .963 + .020, 0), t) for t in (.4, .4 + math.pi / 2)]
    n = str(int(rng.integers(3)) + 1)
    face = R * .445
    parts.append(write(n, (-.075, y * .52, -face), .15, "8f3a2c", lift=.004))
    parts.append(S.place(ring(R * .452, .035, .985, tone("8f3a2c", rng, .06), S.PAINT, 18, "y"), (0, y * .72, 0)))
    for i in range(7):
        a = i / 7 * TAU + rng.uniform(-.3, .3)
        q = S.rock(20 + int(rng.integers(14)), 5, .8, .1)
        parts.append(S.place(q._replace(tint=q.tint * tone(pick(rng, STONE), rng, .1)), (math.cos(a) * R * .90, y * .13, math.sin(a) * R * .90), rng.uniform(.07, .13, 3) * [1, .7, 1], a))
    return tidy(grime(mossy_tint(S.join(parts), seed, .3), y * .3, .5), size, 1.04)


def test_cubes(size, seed):
    """混凝土试块：十五公分见方的灰块一排排码在木垫上，面上粉笔写着数，有几块压裂了。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [chip(x * .96, .07, .10, wood(rng), S.WOOD, (0, .035, v * z)) for v in (-.34, 0, .34)] + [chip(.16, .03, z * .92, wood(rng), S.PLANKS, (u * x, .085, 0)) for u in (-.40, -.13, .14, .41)]
    n, m, s = 6, 4, x * .98 / 6
    rows = int((y - .10) / s)
    high = [[rows - (rng.random() < .45) - (rng.random() < .08) for j in range(m)] for i in range(n)]
    for i in range(n):
        for j in range(m):
            for k in range(high[i][j]):
                if k < high[i][j] - 1 and 0 < i < n - 1 and 0 < j < m - 1 and min(high[i - 1][j], high[i + 1][j], high[i][j - 1], high[i][j + 1]) > k:
                    continue                                        # 四面都有挨着的，看不见，不做
                c = tone(pick(rng, ("a29d90", "948f83", "aca79a", "87837a")), rng, .06)
                at = ((i - (n - 1) / 2) * s, .10 + (k + .5) * s, (j - (m - 1) / 2) * s)
                parts.append(chip(s * .93, s * .94, s * .93, c, S.CONCRETE, at, rng.normal(0, .035)))
                if j == 0 and rng.random() < .34:
                    parts.append(write(pick(rng, ("1", "2", "3", "5", "8")), (at[0] - s * .16, at[1] - s * .18, at[2] - s * .466), s * .36, pick(rng, ("8f3a2c", "3f4a5a")), lift=.006))
    for _ in range(4):
        parts.append(chip(s * .45, s * .3, s * .4, tone("948f83", rng, .1), S.CONCRETE, (rng.uniform(-.45, .45) * x, s * .15, -z * .46), rng.uniform(0, 3), rng.normal(0, .3), rng.normal(0, .3)))
    p = tidy(grime(S.join(parts), y * .22, .4), size, 1.03)
    return p


def lumber(size, seed):
    """板材垛：一层层锯好的板隔着垫条码齐，端头刷了红漆，上面盖着半张油毡，压着两块砖。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [box(.14, .14, z * .97, wood(rng), S.WOOD, (u * x, .07, 0), .014) for u in (-.40, 0, .40)]
    hue, h0 = pick(rng, (("b08e5c", "a78354", "ba9a68"), ("9a7a52", "8f7049", "a5855a"))), .14
    n, m = 5, 5
    lift = (y * .93 - h0) / n
    for i in range(n):
        for j in range(m):
            l = x * .985 - rng.uniform(0, .16)
            c = tone(pick(rng, hue), rng, .08)
            at = (rng.normal(0, .03), h0 + (i + .5) * lift - .012, ((j + .5) / m - .5) * z * .97)
            parts.append(chip(l, lift * .70, z * .97 / m * .93, c, S.PLANKS, at, rng.normal(0, .004), floor=False))
            parts += [chip(.012, lift * .66, z * .97 / m * .90, tone("8f3f30", rng, .1), S.PAINT, (at[0] + s * l / 2, at[1], at[2]), floor=False) for s in (-1, 1)]
        if i < n - 1:
            parts += [chip(.045, lift * .30, z * .985, tone("7a5d40", rng, .1), S.WOOD, (u * x, h0 + (i + 1) * lift - .012, 0), floor=False) for u in (-.40, 0, .40)]
    top = h0 + n * lift - .012 - lift * .15
    k = 9
    u, v = np.meshgrid(np.linspace(-.02, .50, k), np.linspace(-.52, .52, 7))
    drop = np.where(np.abs(v) > .49, -.20 - .05 * np.sin(u * 14 + seed), 0)
    g = np.stack([u * x, top + .012 + .014 * np.sin(u * 19 + v * 9 + seed) + drop, np.clip(v, -.495, .495) * z * 1.01], -1)
    parts += [sheet(g, tone(pick(rng, ("4a4c48", "566872", "6f6d50")), rng, .06) * .82, S.FABRIC, up=(0, 1, 0), angle=60)]
    parts += [chip(.23, .11, .11, tone("8a4f38", rng, .1), S.BRICK, (e * x, top + .075, w * z), rng.uniform(0, 3)) for e, w in ((.06, -.26), (.42, .24))]
    parts += [loop([(e * x, .14, -z * .492), (e * x, top + .02, -z * .492), (e * x, top + .02, z * .492)], .010, "5b5a55", S.METAL, 3)[0] for e in (-.24, .20)]
    return tidy(grime(S.join(parts), .25, .4), size, 1.03)


def briquettes(size, seed):
    """煤球垛：托盘上只剩三摞蜂窝煤，码到大腿高；搬剩的碎在一边。原碰撞就是这三摞。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    k = np.array([x / 2, y, z])
    r, h, base = .118, .132, .15
    parts = [chip(x * .98, .10, .10, wood(rng, .12), S.WOOD, (0, .05, s * z * .42)) for s in (-1, 0, 1)]
    parts += [chip(.215 * k[0], .042, z * .98, wood(rng, .18), S.PLANKS, ((i - 4) * .222 * k[0], .125, rng.normal(0, .008))) for i in range(9)]
    hole = [(math.cos(t) * r * .52, math.sin(t) * r * .52) for t in np.arange(5) / 5 * TAU] + [(0, 0)]

    def one(at, top, tilt=0.0):
        rows = [(r * .94, h * .02), (r, h * .10), (r, h * .90), (r * .92, h * .97)] + [(0, h * .97)] * top
        q = [lathe(rows, 9, tone("333236", rng, .18), S.RUBBLE, shade=(.45, .95, 1.1, 1.5, 1.35)[:len(rows)])]
        if top:
            q += [tile((u, h * .975, v), .032, "0d0c0d", S.RUBBLE) for u, v in hole]
        parts.append(S.place(S.join(q), at, 1.0, rng.uniform(0, TAU), 0, tilt))

    for cx, cz in ((-.75, .25), (-.50, -.25), (.75, .25)):
        for sx, sz in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            n = 4 - (rng.random() < .22)
            for i in range(n):
                one(np.array([cx * k[0] + sx * r * .99, base + i * h, cz * k[2] + sz * r * .99]) + rng.normal(0, .003, 3) * [1, 0, 1], i == n - 1)
    for _ in range(9):                                              # 摔碎的
        parts.append(S.place(S.rock(20 + int(rng.integers(14)), 5, .8, .1), (rng.uniform(-.05, .52) * k[0], base + .02, rng.uniform(-.42, -.05) * k[2]), rng.uniform(.05, .11, 3) * [1, .6, 1], rng.uniform(0, 6), tint=tone("302f31")))
    for _ in range(6):
        parts.append(S.place(S.rock(20 + int(rng.integers(14)), 5, .8, .1), (rng.uniform(-.45, .45) * x, .03, -z * .53), rng.uniform(.05, .09, 3), rng.uniform(0, 6), tint=tone("302f31")))
    return tidy(S.join(parts), size, 1.06)


def kiln_bricks(size, seed):
    """废窑砖堆：下面两层还码得齐，上头拆剩两小垛，烧变了形的歪在一边，有的结着釉瘤。原碰撞就是这四块。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    scale = np.array([x / 2.5, y, z / 2])
    colors = ("8a5a42", "a07a58", "6b4a3c", "b09468", "574239")
    l, t, w = .25, .080, .125
    parts = []
    for x0, x1, z0, z1, low, high in ((-1.25, 1.25, -1, .86, 0, .32), (-1.24, 1.24, -1, 1, .32, .64), (-1.12, .27, -.80, -.04, .64, .88), (.09, .86, -.01, .97, .64, 1.0)):
        a, b = (x1 - x0), (z1 - z0)
        parts.append(chip(a - .10, high - low - .01, b - .10, tone("4a372c"), S.DIRT, ((x0 + x1) / 2, (low + high) / 2, (z0 + z1) / 2), floor=False))
        rows = int(round((high - low) / t))
        for r in range(rows):
            y0 = low + (r + .5) * (high - low) / rows
            top = r == rows - 1
            nx, nz = max(int(a / l), 1), max(int(b / l), 1)
            for i in range(nx):                                     # 前后两面：顺砖和丁砖隔层换
                for s in (-1, 1):
                    parts.append(chip(a / nx - .012, t * .90, w * rng.uniform(.95, 1.15), tone(pick(rng, colors), rng, .12), S.BRICK, (x0 + (i + .5) * a / nx + (r % 2) * rng.uniform(-.03, .03), y0, (z0 if s < 0 else z1) - s * w * .52), rng.normal(0, .025), floor=False))
            for i in range(nz):
                for s in (-1, 1):
                    parts.append(chip(w * rng.uniform(.95, 1.15), t * .90, b / nz - .012, tone(pick(rng, colors), rng, .12), S.BRICK, ((x0 if s < 0 else x1) - s * w * .52, y0, z0 + (i + .5) * b / nz), rng.normal(0, .025), floor=False))
            if top and low > 0:                                     # 露着的顶面
                for i in range(nx):
                    for j in range(max(int(b / w), 1)):
                        n = max(int(b / w), 1)
                        parts.append(chip(a / nx - .010, t * .9, b / n - .010, tone(pick(rng, colors), rng, .14), S.BRICK, (x0 + (i + .5) * a / nx, y0 + rng.uniform(-.008, .008), z0 + (j + .5) * b / n), rng.normal(0, .03), rng.normal(0, .02), floor=False))
    for _ in range(9):                                              # 歪着的、粘成一坨的
        u, v = rng.uniform(-1.0, 1.1), rng.uniform(-.9, .9)
        h = .64 if not (-1.2 < u < .35 and -.85 < v < .05) and not (0 < u < .95 and -.1 < v < 1.0) else .90
        parts.append(chip(l, t, w, tone(pick(rng, colors), rng, .12), S.BRICK, (u, h + .035, v), rng.uniform(0, 3), rng.normal(0, .12), rng.normal(0, .12), floor=False))
        if rng.random() < .5:
            parts.append(S.place(S.rock(20 + int(rng.integers(14)), 5, .8, .1), (u, h + .07, v), rng.uniform(.06, .12, 3), rng.uniform(0, 6), tint=tone("4a4438")))
    q = S.place(S.join(parts), scale=scale)
    return tidy(grime(q, .20, .4), size, 1.06)


def counterweight(size, seed):
    """吊车配重：几块铸铁砣一层压一层，侧面黄黑斜纹，顶上的吊耳磨得发亮，铸着吨位。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts, h0 = tone("6a6a63", rng, .05), [box(x * .5, .10, z * .96, wood(rng), S.WOOD, (0, .05, 0), .012)], .09
    n = 3
    h = (y * .90 - h0) / n
    for i in range(n):
        k = 1 - .035 * i
        off = rng.normal(0, .015, 2)
        parts.append(box(x * .96 * k, h * .95, z * .96 * k, c * rng.uniform(.88, 1.1), S.METAL, (off[0], h0 + (i + .5) * h, off[1]), .035, rng.normal(0, .01) * (i != 1)))
        parts += [spot([(-.5, -.5), (.02, -.5), (.5, .5), (-.02, .5)], "a9883c" if j % 2 == 0 else "33312d", (off[0] + (j - 3.5) * x * .11 * k, h0 + (i + .5) * h, off[1] - z * .48 * k), min(x * .115, h * .8), .010) for j in range(8)] if i == 1 else []
        parts += [chip(.07, h * .5, .05, c * .7, S.METAL, (s * x * .485 * k, h0 + (i + .5) * h, 0), floor=False) for s in (-1, 1)]
    parts += [write("5", (x * .10, h0 + 2.24 * h, -z * .465), h * .5, "bdb7a4", lift=.006)]
    for s in (-1, 1):
        parts += loop([(s * x * .22, y * .88, -.12), (s * x * .22, y * .985, -.07), (s * x * .22, y * .985, .07), (s * x * .22, y * .88, .12)], .026, "8f8f88", S.METAL, 7)
    return tidy(rust(grime(S.join(parts), .3, .45), seed % 40, .5, S.METAL), size, 1.03)


# ---------------------------------------------------------------- 车与小推车
def bicycle(size, seed):
    """二八自行车：粗黑车架、弯把、皮座、书包架，铃铛和半截链罩，撑脚支着；有的前面挂了车筐，胎瘪了一只。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("2f3133", "3a4a3f", "5a3430", "33434f")), rng, .05)
    r, parts = y * .325, []
    a, b = np.array([-x * .305, r, 0]), np.array([x * .305, r, 0])
    for o in (a, b):
        parts.append(S.place(lathe([(r * .89, -.018), (r, -.014), (r, .014), (r * .89, .018), (r * .89, -.018)], 18, np.stack([tone("8f8f88"), tone("262524"), tone("262524"), tone("8f8f88"), tone("8f8f88")]), S.RUBBER, axis="z", shade=(1.0, 1.0, 1.0, 1.0, .8)), o))
        parts += [rod(o + [math.cos(t) * r * .06, math.sin(t) * r * .06, 0], o + [math.cos(t) * r * .90, math.sin(t) * r * .90, 0], .0055, "8f8f88", S.METAL, 3, False) for t in np.arange(8) / 8 * TAU + rng.uniform(0, .7)]
        parts.append(S.place(lathe([(0, -.045), (.022, -.045), (.022, .045), (0, .045)], 6, tone("6b6a64"), S.METAL, axis="z"), o))
    crank, seat, head = np.array([-x * .035, r * .94, 0]), np.array([-x * .115, y * .73, 0]), np.array([x * .205, y * .80, 0])
    low = np.array([x * .222, y * .66, 0])
    for p, q, k in ((crank, seat, .017), (crank, low, .017), (seat * [1, .97, 1], head * [1, .97, 1], .016), (head * [1, 1.04, 1], low, .019)):
        parts.append(rod(p, q, k, c, S.PAINT, 6, False))
    for s in (-1, 1):
        parts += [rod(a + [0, 0, s * .045], crank + [0, 0, s * .03], .010, c, S.PAINT, 4, False), rod(a + [0, 0, s * .045], seat * [1, .93, 1] + [0, 0, s * .02], .009, c, S.PAINT, 4, False), rod(b + [0, 0, s * .045], low + [0, 0, s * .035], .012, c, S.PAINT, 5, False)]
    parts += [rod(seat, seat + [-.012, y * .10, 0], .012, "8f8f88", S.METAL, 5, False), S.place(lathe([(0, -.13), (.052, -.10), (.075, .0), (.035, .08), (.018, .14), (0, .145)], 8, tone(pick(rng, ("5a3a2a", "33302d"))), S.FABRIC, axis="x", angle=80), seat + [0, y * .115, 0], (1, .55, 1), math.pi)]
    top = head + [-.02, y * .13, 0]
    parts.append(rod(head, top, .012, "8f8f88", S.METAL, 5, False))
    bar_ = [top + [-.10, -.02, -z * .46], top + [.02, .012, -z * .36], top + [.05, .0, -z * .12], top, top + [.05, .0, z * .12], top + [.02, .012, z * .36], top + [-.10, -.02, z * .46]]
    parts += loop(bar_, .011, "9a9a92", S.METAL, 5) + [rod(bar_[0], bar_[0] * [1, 1, 1] + [-.07, -.005, 0], .017, "2a2827", S.RUBBER, 6), rod(bar_[-1], bar_[-1] + [-.07, -.005, 0], .017, "2a2827", S.RUBBER, 6)]
    parts.append(S.place(lathe([(.026, 0), (.024, .014), (0, .024)], 7, tone("a5a59c"), S.METAL), top + [.04, .010, -z * .20]))
    for o, t0, t1 in ((a, .35, 2.7), (b, .75, 2.5)):                # 挡泥板
        t = np.linspace(t0, t1, 6)
        g = np.stack([np.stack([o[0] + np.cos(t) * r * 1.075, o[1] + np.sin(t) * r * 1.075, np.full(6, s * .030)], -1) for s in (-1, 1)])
        parts += [sheet(g, c * 1.05, S.PAINT, away=o, angle=70), sheet(g, c * .6, S.PAINT, up=(0, -1, 0), angle=70)]
    rack = a + [-.03, r + .10, 0]
    parts += [chip(.34, .012, .012, "5b5a55", S.METAL, rack + [0, 0, s * .055], floor=False) for s in (-1, 0, 1)] + [chip(.012, .012, .13, "5b5a55", S.METAL, rack + [u, 0, 0], floor=False) for u in (-.16, .0, .16)] + [rod(a + [0, 0, s * .05], rack + [-.10, 0, s * .055], .006, "5b5a55", S.METAL, 3, False) for s in (-1, 1)]
    parts += [S.place(lathe([(0, -.006), (.072, -.004), (.072, .004), (0, .006)], 10, tone("77756d"), S.METAL, axis="z"), crank + [0, 0, -.045]), board(crank + [-.05, .035, -.05], a + [.06, .045, -.05], .010, .075, c * .9, S.PAINT)]
    for s in (-1, 1):
        parts += [rod(crank + [0, 0, s * .055], crank + [s * .10, -s * .11, s * .06], .009, "77756d", S.METAL, 4), chip(.08, .020, .055, "262524", S.RUBBER, crank + [s * .10, -s * .11, s * .095], floor=False)]
    parts.append(rod(a + [.03, -.02, -.05], (a[0] + .10, .0, -z * .34), .010, "77756d", S.METAL, 4))
    if rng.random() < .55:                                          # 车筐
        w = top + [.17, -.09, 0]
        parts.append(S.place(shell([(.78, .78, -.11), (1, 1, .09), (1.04, 1.04, .10), (.95, .95, .09), (.74, .74, -.09)], .13, .16, .03, "a5884e", S.STRAW, 12, (.6, 1.05, 1.2, .8, .4), 60, .4), w))
    elif rng.random() < .6:
        parts.append(S.place(box(.30, .16, .20, tone(pick(rng, ("77764f", "7a5a3c"))), S.FABRIC, b=.04), rack + [0, .09, 0]))
    q = S.join(parts)
    return tidy(grime(rust(S.place(q, (0, 0, 0), 1.0, 0, -.045), seed % 40, .3, S.PAINT), y * .20, .45), size, 1.06)


def vet_cart(size, seed):
    """兽医推车：两层搪瓷盘的不锈钢推车，瓶瓶罐罐、纱布、注射器，箱子上一个褪色的红十字，四只小脚轮。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    m, white = tone("9a9a92", rng, .04), tone("bdb8a8", rng, .04)
    parts, legs = [], [(a * x * .40, b * z * .40) for a in (-1, 1) for b in (-1, 1)]
    for u, w in legs:
        parts += [rod((u, .10, w), (u, y * .80, w), .017, m, S.METAL, 6, False), S.place(lathe([(0, -.018), (.045, -.018), (.045, .018), (0, .018)], 8, tone("2f2d2b"), S.RUBBER, axis="z"), (u, .048, w)), chip(.03, .05, .05, m * .8, S.METAL, (u, .095, w), floor=False)]
    for h in (.28, .74):
        parts.append(S.place(shell([(1, 1, 0), (1, 1, .055), (1.015, 1.02, .06), (.965, .95, .058), (.96, .945, .015)], x * .435, z * .45, .03, white, S.PAINT, 8, (.8, 1.0, 1.2, 1.0, .9), 30, .92), (0, y * h, 0)))
    parts += loop([(-x * .40, y * .80, -z * .36), (-x * .485, y * .93, -z * .36), (-x * .485, y * .93, z * .36), (-x * .40, y * .80, z * .36)], .015, m, S.METAL, 6)
    d = y * .755
    k = box(x * .34, y * .17, z * .42, tone(pick(rng, ("b9b4a4", "5e6852"))), S.PAINT, (x * .20, d + y * .085, z * .08), .018)
    parts += [k, chip(.12, .035, .004, RED, S.PAINT, (x * .20, d + y * .095, z * .08 - z * .21 - .002), floor=False), chip(.035, .12, .004, RED, S.PAINT, (x * .20, d + y * .095, z * .08 - z * .21 - .002), floor=False)] + [chip(.13, .004, .035, RED, S.PAINT, (x * .20, d + y * .172, z * .08), floor=False), chip(.035, .004, .13, RED, S.PAINT, (x * .20, d + y * .173, z * .08), floor=False)]
    for i in range(7):                                              # 药瓶
        h, r_ = rng.uniform(.09, .16), rng.uniform(.022, .034)
        parts.append(S.place(lathe([(r_, 0), (r_, h * .62), (r_ * .45, h * .78), (r_ * .5, h), (0, h)], 7, tone(pick(rng, ("6b4a30", "7f9490", "4f6a4c", "b9b4a4")), rng, .06), S.GLASS, shade=(.6, 1, 1.05, 1.2, 1.1)), (-x * .32 + (i % 4) * .085, d, z * (.20 - .24 * (i // 4)))))
    parts += [S.place(crumple(rng, .22, .16, .025, "c4bca4"), (-x * .10, d, -z * .26)), rod((x * .02, d + .012, -z * .30), (x * .16, d + .012, -z * .26), .012, "b9c0bc", S.GLASS, 6), chip(x * .34, y * .13, z * .5, pick(rng, ("7a5a3c", "56656d")), S.PAINT, (-x * .14, y * .29 + y * .07, 0), .1), S.place(lathe([(.09, 0), (.13, .12), (.135, .125), (.12, .125), (.08, .02), (0, .02)], 12, white, S.PAINT, shade=(.7, 1, 1.15, .9, .6, .7)), (x * .24, y * .30, 0))]
    return tidy(grime(rust(S.join(parts), seed % 40, .15, S.PAINT), y * .18, .45), size, 1.05)


def welder(size, seed):
    """电焊机：带提环的铁皮机箱，前面板是调节轮、电流窗和两只接线柱，焊把线一圈圈挂着，两只大轮子。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("56656d", "8a5a34", "5e6852")), rng, .06)
    w, h, d, h0 = x * .72, y * .66, z * .80, y * .16
    parts = [box(w, h, d, c, S.PAINT, (0, h0 + h / 2, 0), .030, floor=False), chip(w * 1.02, .035, d * 1.02, c * .7, S.PAINT, (0, h0 + .02, 0), floor=False), chip(w * 1.02, .025, d * 1.02, c * .78, S.PAINT, (0, h0 + h * .74, 0), floor=False)]
    f = -d / 2 - .006
    parts += louvre(w * .42, h * .42, 5, (-w * .22, h0 + h * .34, f), c * .85) + [S.place(lathe([(0, 0), (.070, 0), (.070, .022), (.022, .030), (.022, .055), (0, .055)], 12, tone("3a3835"), S.RUBBER, axis="z", shade=(1, 1, 1.1, .8, 1.1, 1.2)), (w * .20, h0 + h * .50, f), (1, 1, -1)), chip(.15, .07, .004, CREAM, S.PAINT, (w * .20, h0 + h * .82, f), floor=False), chip(.004, .055, .004, RED, S.PAINT, (w * .22, h0 + h * .82, f - .003), 0, 0, .4, floor=False)]
    parts += [S.place(lathe([(0, 0), (.028, 0), (.028, .05), (.014, .06), (0, .06)], 7, tone("a8693c"), S.METAL, axis="z"), (u * w, h0 + h * .16, f), (1, 1, -1)) for u in (.10, .32)]
    parts.append(spot([(-.5, -.42), (.5, -.42), (0, .5)], "b08a34", (-w * .26, h0 + h * .84, f), .13, .003))
    parts += loop([(-w * .32, h0 + h, 0), (-w * .28, y * .965, 0), (w * .28, y * .965, 0), (w * .32, h0 + h, 0)], .020, "3f3d3a", S.METAL, 6)
    r = y * .15
    for s in (-1, 1):
        parts += [S.place(lathe([(0, -.035), (r * .5, -.028), (r * .62, -.030), (r, -.030), (r, .030), (r * .62, .030), (0, .035)], 12, np.stack([tone("8f8f88")] * 2 + [tone("2a2827")] * 4 + [tone("8f8f88")]), S.RUBBER, axis="z", shade=(1, .8, .8, 1, 1, .8, 1)), (w * .30, r, s * (d / 2 + .035))), box(.05, h0, .05, c * .6, S.METAL, (-w * .34, h0 / 2, s * d * .36), .008)]
    parts += [chip(x * .16, .02, .03, "3f3d3a", S.METAL, (-w * .5 - x * .06, h0 + h * .80, 0), floor=False)]
    q = turns(.13, .034, 4, tone("2f2d2b"), 14, S.RUBBER)             # 挂着的焊把线
    parts.append(S.place(q, (w / 2 + .03, h0 + h * .52, 0), (1, 1, 1.2), 0, 0, -math.pi / 2))
    p = [(w * .10, h0 + h * .16, f - .06), (w * .02, h0 * .5, -z * .47), (-w * .3, .02, -z * .46), (-x * .44, .02, -z * .30)]
    parts += loop(p, .016, "2f2d2b", S.RUBBER, 5) + [rod(np.array(p[-1]) + [0, .01, 0], np.array(p[-1]) + [-.02, .03, .17], .024, "8a3f30", S.RUBBER, 6), rod(np.array(p[-1]) + [-.02, .03, .17], np.array(p[-1]) + [-.02, .05, .26], .008, "8f8f88", S.METAL, 4)]
    return tidy(grime(rust(S.join(parts), seed % 40, .3, S.PAINT), y * .22, .5), size, 1.04)


def rail_trolley(size, seed):
    """轨道车：槽钢底盘铺着木台面，一头是罩着机器的绿铁箱，中间一条长凳、一根制动手柄，两端刷着斜纹。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = tone(pick(rng, ("5e6852", "8a5a34", "56656d")), rng, .06), []
    h = y * .40
    for s in (-1, 1):
        parts += [chip(x * .96, .11, .07, tone("4b4640"), S.RUST, (0, h - .11, s * z * .30), floor=False), rod((s * x * .28, .17, -z * .40), (s * x * .28, .17, z * .40), .025, "3f3a36", S.RUST, 5, False), box(.07, .16, z * .86, c * .85, S.PAINT, (s * x * .465, h - .09, 0), .012, floor=False)]
        parts += [S.place(rail_wheel(.17, .09, 11), (e * x * .28, .17, s * z * .39), 1.0, 0 if s < 0 else math.pi) for e in (-1, 1)]
        parts += [chip(.074, .165, z * .105, "a9883c" if j % 2 else "2f2d2b", S.PAINT, (s * x * .466, h - .09, (j - 3.5) * z * .105), floor=False) for j in range(8)]
    n = 7
    parts += [chip(x * .92 / n * .93, .045, z * .96, wood(rng), S.PLANKS, (((i + .5) / n - .5) * x * .92, h + .002, rng.normal(0, .008)), rng.normal(0, .004), floor=False) for i in range(n)]
    parts += [box(x * .30, y * .40, z * .62, c, S.PAINT, (-x * .27, h + .02 + y * .20, 0), .030), *louvre(x * .20, y * .20, 4, (-x * .27, h + y * .22, -z * .315), c * .8), S.place(lathe([(.035, 0), (.035, .12), (.045, .125), (.045, .16), (0, .16)], 8, tone("4b4640"), S.RUST, shade=(.8, 1, 1.1, 1.1, .3)), (-x * .33, h + .02 + y * .40, z * .16)), chip(x * .12, .004, .10, "b9a35c", S.PAINT, (-x * .25, h + .022 + y * .40, -z * .12), .1)]
    parts += [box(x * .30, .045, z * .74, wood(rng), S.PLANKS, (x * .20, h + y * .24, 0), .010, floor=False)] + [chip(.05, y * .22, z * .60, c * .7, S.PAINT, (x * .20 + s * x * .11, h + y * .12, 0), floor=False) for s in (-1, 1)]
    parts += [rod((-x * .02, h, -z * .30), (x * .06, y * .985, -z * .30), .016, "77756d", S.METAL, 6), S.place(lathe([(0, -.02), (.026, -.01), (.026, .02), (0, .03)], 7, tone("a5402f"), S.PAINT), (x * .06, y * .975, -z * .30)), S.place(coil(rng, .14, .03, "a08a5c", 2), (x * .38, h + .025, z * .18))]
    return tidy(grime(rust(S.join(parts), seed % 40, .35, S.PAINT), y * .25, .5), size, 1.03)


# ---------------------------------------------------------------- 工地
def mortar_trough(size, seed):
    """砂浆槽：半截铁皮槽架在垫木上，灰浆抹得到处都是，插着一把铁锹，边上搁着抹子和泥桶。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("6f5a48", "5b5a55", "56656d")), rng, .06)
    h0, top = y * .14, y * .74
    parts = [box(.12, y * .15, z * .80, wood(rng), S.WOOD, (u * x, y * .075, 0), .012) for u in (-.30, .30)]
    parts.append(shell([(.80, .72, h0), (.93, .92, y * .46), (.985, .975, top - .02), (1.0, 1.0, top - .015), (1.0, 1.0, top), (.955, .93, top), (.90, .86, y * .46)], x * .47, z * .47, .07, c, S.METAL, 14, (.55, .82, .98, 1.1, 1.2, 1.1, .5), 36, .4))
    n, m = 13, 7
    u, v = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, m))
    wet = y * .56 + .045 * np.sin(u * 5 + seed) * np.cos(v * 3) + .05 * u * rng.choice((-1, 1)) + .015 * np.sin(u * 17 + v * 11)
    parts.append(sheet(np.stack([u * x * .435, wet, v * z * .42], -1), tone(pick(rng, ("8f8b80", "7f7c73")), rng, .04), S.PLASTER, up=(0, 1, 0), angle=70))
    parts += [S.place(S.rock(20 + int(rng.integers(14)), 5, .8, .1), (rng.uniform(-.40, .40) * x, top + .005, rng.choice((-1, 1)) * z * .455), rng.uniform(.04, .09, 3) * [1.6, .4, 1], rng.uniform(0, 6), tint=tone("938f84")) for _ in range(7)]
    parts.append(S.place(S.join([rod((0, .1, 0), (0, .62, 0), .016, wood(rng), S.WOOD, 6), chip(.11, .022, .022, wood(rng), S.WOOD, (0, .62, 0), floor=False), chip(.20, .24, .012, "77756d", S.METAL, (0, .0, 0), floor=False)]), (-x * .22, y * .62, z * .04), 1.0, .4, .55, .35))
    parts += [S.place(lathe([(.10, 0), (.135, .20), (.142, .205), (.125, .205), (.09, .12), (0, .12)], 11, np.stack([tone("35332f")] * 4 + [tone("8f8b80")] * 2), S.RUBBER, shade=(.7, 1, 1.2, .9, .9, 1)), (x * .37, 0, -z * .37)) if rng.random() < .8 else chip(.1, .03, .1, "8f8b80", S.PLASTER, (x * .37, .015, -z * .40))]
    parts += [chip(.22, .008, .10, "8f8f88", S.METAL, (x * .10, top + .006, -z * .455), .15, floor=False), rod((x * .10 - .06, top + .03, -z * .455), (x * .10 + .06, top + .03, -z * .455), .014, wood(rng), S.WOOD, 5)]
    q = S.join(parts)
    k = np.clip(np.sin(q.pos[:, 0] * 8 + seed) * np.cos(q.pos[:, 1] * 13) + .1, 0, 1)[:, None] * .7 * (q.cls == S.METAL)[:, None]
    p = tidy(grime(q._replace(tint=q.tint * (1 - k) + linear("8f8b80") * k), y * .22, .45), size, 1.04)
    return p


def rebar_cage(size, seed):
    """钢筋笼：一圈主筋一道道箍，绑扎丝还拧着，两头箍筋歪了，搁在垫木上。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("6b4430", "7a4f36", "5f4a3f")), rng, .06)
    parts = [box(.13, .12, z * .90, wood(rng), S.WOOD, (u * x, .06, 0), .014) for u in (-.33, .33)]
    r, o, n = min(y - .12, z) * .485, None, 11
    o = np.array([0, .12 + r, 0])
    for i in range(n):
        a = i / n * TAU
        d = np.array([0, math.sin(a), math.cos(a)]) * r * .97
        e0, e1 = rng.uniform(0, .10), rng.uniform(0, .10)
        parts.append(rod(o + d + [-x * .495 + e0, 0, 0], o + d + [x * .495 - e1, rng.normal(0, .01), 0], .016, c * rng.uniform(.85, 1.2), S.RUST, 5))
    m = 10
    for i in range(m):                                              # 箍筋
        u, lean = ((i + .5) / m - .5) * x * .96, rng.normal(0, .02) + (.12 if i in (0, m - 1) else 0) * rng.choice((-1, 1))
        p = [o + [u + lean * math.sin(t), math.sin(t) * r, math.cos(t) * r] for t in np.arange(12) / 12 * TAU]
        parts += loop(p, .010, c * rng.uniform(.8, 1.15), S.RUST, 3, True)
    for i in range(12):
        a = int(rng.integers(n)) / n * TAU
        parts.append(chip(.05, .016, .05, "4b4038", S.METAL, o + [((int(rng.integers(m)) + .5) / m - .5) * x * .96, math.sin(a) * r, math.cos(a) * r], rng.uniform(0, 3), 0, .5, floor=False))
    return tidy(S.join(parts), size, 1.03)


def old_hopper(size, seed):
    """生锈的旧料斗：四条角钢腿撑着方料斗，斗壁压着加强筋，沿口缺了一块，斗底挂着结块的水泥。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = tone(pick(rng, ("75492f", "6b4a38", "7f5a42")), rng, .06), []
    low, mid = y * .33, y * .55
    parts.append(shell([(.36, .36, y * .14), (.36, .36, low - .02), (.62, .62, low + .10), (.93, .93, mid), (.95, .95, y * .94), (1.0, 1.0, y * .945), (1.0, 1.0, y * .99), (.93, .93, y * .985), (.89, .89, mid + .06), (.30, .30, low + .10)], x * .475, z * .475, .10, c, S.RUST, 16, (.35, .60, .80, 1.0, 1.05, 1.25, 1.0, .5, .3, .2), 34, .18))
    for s in (-1, 1):
        for e in (-1, 1):
            parts += [board((s * x * .32, 0, e * z * .32), (s * x * .32, mid - .16, e * z * .32), .13, .13, c * .72, S.RUST), box(.30, .03, .30, c * .6, S.RUST, (s * x * .32, .015, e * z * .32), .006)]
        parts += [board((s * x * .32, y * .10, -z * .32), (s * x * .32, y * .40, z * .32), .05, .04, c * .7, S.RUST), board((-x * .32, y * .40, s * z * .32), (x * .32, y * .10, s * z * .32), .05, .04, c * .7, S.RUST)]
        for u in (-.26, 0, .26):                                    # 斗壁立筋
            parts += [board((u * x, mid + .02, s * z * .452), (u * x, y * .93, s * z * .462), .05, .034, c * .85, S.RUST), board((s * x * .452, mid + .02, u * z), (s * x * .462, y * .93, u * z), .05, .034, c * .85, S.RUST)]
        parts += [chip(x * .95, .06, .04, c * 1.05, S.RUST, (0, y * .74, s * z * .462), floor=False), chip(.04, .06, z * .95, c * 1.05, S.RUST, (s * x * .462, y * .74, 0), floor=False)]
    parts += [box(x * .38, .045, z * .38, tone("4b4640"), S.METAL, (0, y * .135, 0), .008, floor=False), rod((x * .16, y * .14, 0), (x * .33, y * .06, -.05), .020, "77756d", S.METAL, 6)]
    parts.append(S.place(crumple(rng, x * .60, z * .60, .10, "8f8b80", S.RUBBLE, (8, 8)), (0, y * .52, 0)))
    lad = -x * .30
    parts += [rod((lad + s * .17, 0, -z * .485), (lad + s * .17, y * .97, -z * .475), .016, "57504a", S.RUST, 5) for s in (-1, 1)] + [rod((lad - .17, h * y, -z * .48), (lad + .17, h * y, -z * .48), .012, "57504a", S.RUST, 4, False) for h in np.linspace(.12, .90, 8)]
    return tidy(grime(S.join(parts), y * .2, .5), size, 1.03)


def crusher(size, seed):
    """破碎机进料斗：厚钢板焊的大斗，内壁衬着磨亮的锰钢板，颚板之间卡着石头，外面是加强筋和检修口。"""
    from moonwatch_art4_kinds import mound, paint
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = tone(pick(rng, ("4f5f5a", "75603a")), rng, .05), []
    low, mid = y * .30, y * .58
    parts.append(shell([(.70, .70, low), (.72, .72, mid), (.95, .95, y * .90), (1.0, 1.0, y * .905), (1.0, 1.0, y * .985), (.90, .90, y * .98), (.64, .64, mid), (.58, .58, low + .06)], x * .485, z * .485, .06, c, S.PAINT, 16, (.6, .85, 1.0, 1.05, 1.2, 1.0, .55, .3), 32, .15))
    for s in (-1, 1):
        for u in (-.34, 0, .34):
            parts += [board((u * x * .95, mid, s * z * .485 * .73), (u * x * 1.2, y * .90, s * z * .485 * .96), .06, .05, c * .82, S.PAINT), board((s * x * .485 * .73, mid, u * z * .95), (s * x * .485 * .96, y * .90, u * z * 1.2), .06, .05, c * .82, S.PAINT)]
        parts += [box(x * .74, .14, .12, tone("4b4640"), S.RUST, (0, low, s * z * .36), .014, floor=False), box(.12, .14, z * .74, tone("4b4640"), S.RUST, (s * x * .36, low, 0), .014, floor=False)]
        parts += [box(.22, low, .22, tone("57504a"), S.RUST, (s * x * .36, low / 2, e * z * .36), .02) for e in (-1, 1)]
        parts.append(S.place(box(x * .58, y * .34, .07, tone("8a8a84"), S.METAL, b=.012, floor=False), (0, y * .66, s * z * .20), 1.0, 0, s * .32))
        parts += [S.place(chip(.035, y * .32, .05, "6b6b66", S.METAL, floor=False), (u * x, y * .66, s * z * .185), 1.0, 0, s * .32) for u in np.linspace(-.25, .25, 7)]
    parts.append(S.place(paint(mound(seed % 6, S.RUBBLE), "7c776c", .05, rng), (0, y * .52, 0), (x * .56, y * .22, z * .40)))
    for i in range(12):
        s = rng.uniform(.18, .42)
        parts.append(S.place(paint(S.rock(20 + int(rng.integers(14)), 6, .8, .12), pick(rng, ("8c8577", "77736b", "9a9184")), .1, rng), (rng.uniform(-.26, .26) * x, y * rng.uniform(.66, .80), rng.uniform(-.12, .12) * z), (s, s * .8, s), rng.uniform(0, 6)))
    f = -z * .485 * .72
    parts += [box(.52, .34, .05, c * .9, S.PAINT, (x * .12, (low + mid) / 2, f), .012, floor=False)] + [tab(.045, .045, "2f2d2b", S.METAL, (x * .12 + a * .22, (low + mid) / 2 + b * .13, f - .027)) for a in (-1, 1) for b in (-1, 1)]
    r = y * .17
    parts.append(S.place(lathe([(0, -.05), (r * .25, -.05), (r * .30, -.02), (r * .82, -.02), (r * .86, -.06), (r, -.06), (r, .06), (0, .06)], 16, tone("5f4a3a"), S.RUST, axis="x", shade=(1.1, 1.1, .7, .75, 1.1, 1.1, 1.1, .8)), (x * .43, low + .10, -z * .16), (1, 1, 1)))
    return tidy(grime(rust(S.join(parts), seed % 40, .45, S.PAINT), y * .25, .5), size, 1.03)


def saw_bench(size, seed):
    """磨锯台：厚木台面上固定着砂轮机和台钳，墙板上挂着几片圆锯，地上落着火星烧黑的铁屑。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    h, c = y * .74, wood(rng)
    parts = [box(x * .97, .075, z * .22, c * rng.uniform(.9, 1.1), S.PLANKS, (0, h - .038, (i - 1.5) * z * .235), .012, floor=False) for i in range(4)]
    parts += [box(.10, h - .07, .10, c * .8, S.WOOD, (a * x * .43, (h - .07) / 2, b * z * .38), .014) for a in (-1, 1) for b in (-1, 1)] + [chip(x * .84, .025, z * .72, wood(rng), S.PLANKS, (0, y * .20, 0), floor=False), chip(.05, .08, z * .74, c * .85, S.WOOD, (-x * .43, y * .55, 0), floor=False)]
    g = tone(pick(rng, ("56656d", "5e6852")), rng, .05)
    at = np.array([-x * .22, h, z * .02])
    parts += [box(.22, .05, .16, g * .8, S.PAINT, at + [0, .025, 0], .010), S.place(lathe([(0, -.10), (.055, -.10), (.070, -.07), (.070, .07), (.055, .10), (0, .10)], 11, g, S.PAINT, axis="x", shade=(.8, 1, 1.1, 1.1, 1, .8)), at + [0, .125, 0])]
    for s in (-1, 1):
        parts += [S.place(lathe([(0, -.016), (.030, -.018), (.095, -.016), (.095, .016), (.030, .018), (0, .016)], 14, np.stack([tone("5b5a55")] * 2 + [tone("8a7f74")] * 2 + [tone("5b5a55")] * 2), S.CONCRETE, axis="x"), at + [s * .165, .125, 0]), chip(.05, .010, .06, "77756d", S.METAL, at + [s * .165, .100, -.12], floor=False)]
    v = np.array([x * .24, h, -z * .12])                            # 台钳
    parts += [box(.13, .06, .16, tone("3f5a6a"), S.METAL, v + [0, .03, 0], .012), box(.15, .10, .045, tone("3f5a6a"), S.METAL, v + [0, .10, .05], .010), box(.15, .10, .045, tone("3f5a6a"), S.METAL, v + [0, .10, -.045], .010), rod(v + [0, .07, -.06], v + [0, .07, -.20], .013, "8f8f88", S.METAL, 6), rod(v + [-.09, .07, -.19], v + [.09, .07, -.19], .007, "8f8f88", S.METAL, 4)]
    parts += [chip(x * .90, y * .26, .025, wood(rng), S.PLANKS, (0, h + y * .125, z * .46), floor=False)]
    for u, r in ((-.02, .125), (.17, .095), (.34, .115)):
        a = np.arange(30) / 30 * TAU
        k = np.where(np.arange(30) % 2, 1.0, .90) * r
        parts += [spot(np.stack([np.cos(a) * k, np.sin(a) * k], -1), "9a9a92", (u * x, h + y * .13, z * .447), 1, .004, S.METAL), spot(circle(.018, 7), "2a2624", (u * x, h + y * .13, z * .447), 1, .007)]
    parts.append(S.place(crumple(rng, x * .46, z * .4, .02, "3f3a36", S.RUBBLE, (7, 5)), (-x * .14, 0, -z * .30)))
    parts.append(S.place(lathe([(.10, 0), (.12, .15), (.125, .155), (.11, .155), (.09, .06), (0, .06)], 11, tone("6f6a5c"), S.METAL, shade=(.7, 1, 1.15, .9, .5, .5)), (x * .20, y * .215, 0)))
    return tidy(grime(S.join(parts), y * .2, .45), size, 1.04)


# ---------------------------------------------------------------- 片场
def dolly_track(size, seed):
    """摄影轨道：两根钢管轨压在一根根枕木上，接头插着销子，几处垫了木楔找平，一根收线拖在旁边。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, h = [], y * .80
    for s in (-1, 1):
        for a, b in ((-.495, -.005), (.005, .495)):
            parts.append(rod((a * x, h, s * z * .31), (b * x, h, s * z * .31), y * .16, "8f908b", S.METAL, 8))
        parts.append(rod((-.07, h, s * z * .31), (.07, h, s * z * .31), y * .20, "5b5a55", S.METAL, 8))
    n = 7
    for i in range(n):
        u = ((i + .5) / n - .5) * x * .96
        parts.append(box(.13, y * .46, z * .97, tone(pick(rng, ("4a4c48", "57504a")), rng, .08), S.WOOD, (u, y * .33, 0), .012, rng.normal(0, .01)))
        parts += [chip(.10, y * .16, .09, "77756d", S.METAL, (u, y * .62, s * z * .31), floor=False) for s in (-1, 1)]
        if rng.random() < .5:
            s = rng.choice((-1, 1))
            parts.append(chip(.20, y * .20, .10, tone("b08e5c", rng, .1), S.WOOD, (u + .02, y * .10, s * z * .42), rng.normal(0, .1), 0, .06))
    p = [(-x * .48, .02, -z * .45), (-x * .2, .02, -z * .40), (x * .1, .02, -z * .47), (x * .46, .02, -z * .42)]
    parts += loop(p, .012, "2f2d2b", S.RUBBER, 4)
    return tidy(grime(S.join(parts), y * .8, .35), size, 1.05)


def film_light(size, seed):
    """片场灯：十字脚上压着沙袋，立杆顶上一只大聚光灯，四片遮光叶张着，菲涅尔镜片一圈圈，电线顺着杆盘到地上。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, m = [], tone("5b5a55", rng, .05)
    head = np.array([0, y * .905, 0])
    for a in np.arange(4) * TAU / 4:                                # 十字脚
        d = np.array([math.cos(a), 0, math.sin(a)]) * [x, 1, z]
        parts += [rod(d * .485 + [0, .04, 0], (0, .075, 0), .026, m, S.METAL, 6), rod(d * .30 + [0, .06, 0], (0, y * .15, 0), .015, m * .9, S.METAL, 5, False), S.place(lathe([(.045, 0), (.045, .035), (0, .045)], 7, tone("2a2827"), S.RUBBER), d * .485)]
    for s in (-1, 1):                                               # 沙袋：横搭在左右两条腿上
        for i in range(2):
            k = tone(pick(rng, ("77764f", "57504a", "8a7a58")), rng, .06)
            parts.append(S.place(box(.27, .20, .50 * z / 1.5, k, S.FABRIC, (0, .13, 0), .070), (s * (.30 + i * .27) * x / 1.5, 0, 0), 1.0, rng.normal(0, .05), 0, rng.normal(0, .04)))
    for s in (-1, 1):
        parts.append(S.place(box(.22, .17, .24, tone("6d6a4e", rng, .08), S.FABRIC, (0, .12, 0), .060), (0, 0, s * .50 * z / 1.5), 1.0, rng.normal(0, .06)))
    parts += [rod((0, .06, 0), (0, y * .52, 0), .042, m * 1.1, S.METAL, 8), rod((0, y * .50, 0), head - [0, .36, 0], .030, tone("a5a59c"), S.METAL, 8), S.place(lathe([(.060, -.03), (.066, 0), (.060, .03)], 8, tone("2f2d2b"), S.RUBBER), (0, y * .52, 0))]
    k = 1.75
    parts += loop([head + [-.24 * k, .0, 0], head + [-.24 * k, -.20 * k, 0], head + [.24 * k, -.20 * k, 0], head + [.24 * k, .0, 0]], .022, m, S.METAL, 5)
    c = tone("4a4c4a", rng, .05)
    body = [lathe([(.05, .24), (.15, .22), (.19, .10), (.20, -.16), (.215, -.17), (.215, -.20), (.18, -.20), (.18, -.17)], 20, c, S.PAINT, axis="z", shade=(.8, .95, 1.05, 1.1, 1.2, 1.1, .5, .4))]
    rows = [(.178 * q, -.165 - .012 * (i % 2)) for i, q in enumerate((1.0, .82, .80, .62, .60, .42, .40, .20))] + [(0, -.180)]
    body.append(lathe(rows, 20, tone("c9bd98"), S.GLASS, axis="z", shade=[.8, 1.1, .75, 1.1, .75, 1.1, .75, 1.15, 1.25]))
    body += [chip(.16, .012, .20, c * .6, S.PAINT, (0, .205, .02), floor=False)] + [chip(.012, .05, .22, c * .75, S.PAINT, (math.sin(a) * .20, math.cos(a) * .20, .02), 0, 0, -a, floor=False) for a in np.arange(6) / 6 * TAU]
    for i in range(4):                                              # 遮光叶
        a = i / 4 * TAU
        q = S.place(S.join([plate([(-.17, 0, 0), (.17, 0, 0), (.21, .17, 0), (-.21, .17, 0)], tone("26282a") * (1 if s < 0 else 1.5), S.METAL, up=(0, 0, s)) for s in (-1, 1)]), (0, .20, -.20), 1.0, 0, -.95)
        body.append(S.place(q, roll=a))
    parts.append(S.place(S.join(body), head, k, rng.normal(0, .12), -.24))
    parts += loop([head + [0, -.10, .34], head + [.07, -y * .20, .26], (.08, y * .30, .10), (.10, .20, -.10), (.34, .03, -.40)], .012, "26282a", S.RUBBER, 4) + [S.place(coil(rng, .16, .024, "26282a", 3), (x * .30, 0, -z * .34))]
    return tidy(grime(S.join(parts), .22, .4), size, 1.06)


def director_chairs(size, seed):
    """一排导演椅：交叉的木腿，帆布坐面兜下去一点，靠背上印着白字号，一只倒在旁边。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts, n = [], 4
    w = x / n * .80
    for i in range(n):
        c, cloth, q = tone(pick(rng, ("8a6b48", "6b4f38")), rng, .08), tone(pick(rng, ("35495a", "2f3133", "7a3f34", "77764f")), rng, .06), []
        d, seat = z * .74, y * .47
        for s in (-1, 1):
            q += [board((-w * .44, .02, s * d * .42), (w * .44, seat, s * d * .42), .032, .024, c), board((w * .44, .02, s * d * .46), (-w * .44, seat, s * d * .46), .032, .024, c * .92)]
            q += [rod((s * w * .46, seat * .96, d * .44), (s * w * .46, y * .975, d * .52), .015, c, S.WOOD, 6), chip(.045, .025, d * 1.05, c * 1.05, S.WOOD, (s * w * .47, y * .70, 0), floor=False), rod((s * w * .46, seat, -d * .44), (s * w * .46, y * .70, -d * .44), .014, c, S.WOOD, 5), rod((s * w * .44, .02, -d * .46), (s * w * .44, .02, d * .46), .015, c * .9, S.WOOD, 5)]
        u, v = np.meshgrid(np.linspace(-.5, .5, 7), np.linspace(-.5, .5, 3))
        g = np.stack([u * w * .92, seat + .01 - .055 * np.cos(u * math.pi), v * d * .92], -1)
        q += [sheet(g, cloth, S.FABRIC, up=(0, 1, 0), angle=70), sheet(g - [0, .008, 0], cloth * .6, S.FABRIC, up=(0, -1, 0), angle=70)]
        g = np.stack([u * w * .94, y * .87 + v * y * .19, d * .50 + .025 * np.cos(u * math.pi)], -1)
        q += [sheet(g, cloth * 1.05, S.FABRIC, up=(0, 0, -1), angle=70), sheet(g + [0, 0, .010], cloth * .85, S.FABRIC, up=(0, 0, 1), angle=70)] + stencil(rng, (0, y * .87, d * .505), w * .5, y * .05)
        at = ((i + .5) / n - .5) * x
        parts.append(S.place(S.join(q), (at, 0, rng.normal(0, .01)), 1.0, rng.normal(0, .07)))
    parts.append(S.place(S.join([chip(.24, .012, .17, "2f3133", S.PAINT, (0, .006, 0)), chip(.24, .004, .035, CREAM, S.PAINT, (0, .014, .055)), chip(.03, .005, .035, "2f3133", S.PAINT, (.04, .016, .055))]), (x * .125, y * .47, -.02), 1.0, .3))
    return tidy(S.join(parts), size, 1.05)


# ---------------------------------------------------------------- 电气
def switch_box(size, seed):
    """配电箱：双开门铁柜，百叶、门把、黄三角，顶上一道雨檐，底下穿出两根波纹管，门缝淌着锈水。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("6f7a72", "77756d", "5f6f78")), rng, .05)
    w, h, d, h0 = x * .90, y * .82, z * .78, y * .10
    parts = [box(x * .96, h0, z * .92, tone(pick(rng, STONE)), S.CONCRETE, (0, h0 / 2, 0), .02), box(w, h, d, c, S.PAINT, (0, h0 + h / 2, 0), .018)]
    f = -d / 2
    for s in (-1, 1):
        parts.append(box(w * .475, h * .93, .022, c * 1.06, S.PAINT, (s * w * .245, h0 + h * .50, f - .010), .008, floor=False))
        parts += louvre(w * .30, h * .13, 4, (s * w * .245, h0 + h * .86, f - .024), c * .8) + louvre(w * .30, h * .10, 3, (s * w * .245, h0 + h * .12, f - .024), c * .8)
        parts += [chip(.018, h * .07, .03, c * .7, S.METAL, (s * w * .488, h0 + h * t, f - .014), floor=False) for t in (.2, .8)]
    parts += [chip(.030, .17, .035, "3a3835", S.METAL, (w * .045, h0 + h * .50, f - .036), floor=False), spot([(-.5, -.42), (.5, -.42), (0, .5)], "b08a34", (-w * .245, h0 + h * .60, f - .021), .22, .003), spot([(-.34, -.32), (.34, -.32), (0, .34)], "26241f", (-w * .245, h0 + h * .60, f - .021), .22, .006), draw([(.06, .20), (-.08, -.04), (.07, -.02), (-.04, -.26)], .06, "b08a34", (-w * .245, h0 + h * .595, f - .021), .22, .009)]
    parts += [chip(w * .20, h * .06, .004, CREAM, S.PAINT, (w * .245, h0 + h * .64, f - .022), floor=False)] + stencil(rng, (w * .245, h0 + h * .64, f - .026), w * .15, .035, "3a3835", 4)
    parts += [S.place(box(x * .985, .035, z * .985, c * .9, S.PAINT, b=.010, floor=False), (0, h0 + h + .045, 0), 1.0, 0, .05), box(w * .9, .05, d * .9, c * .6, S.PAINT, (0, h0 + h + .015, 0), .006, floor=False)]
    for u in (-.30, -.12):
        parts.append(S.place(lathe([(.034, 0), (.042, .02), (.034, .04), (.042, .06), (.034, .08), (.042, .10), (.034, .12)], 7, tone("35332f"), S.RUBBER, shade=(.6, 1.1, .7, 1.1, .7, 1.1, .7)), (u * w, h0 * .3, -z * .43)))
    return tidy(rust(grime(S.join(parts), y * .25, .5), seed % 40, .35, S.PAINT), size, 1.03)


def isolator(size, seed):
    """隔离开关支架：两根水泥杆托着横担，三组瓷柱，刀闸有合着的有拉开的，操作杆垂到底。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, parts = tone(pick(rng, STONE), rng, .05), []
    top = y * .70
    for s in (-1, 1):
        parts += [S.place(lathe([(.150, 0), (.142, top * .5), (.135, top)], 10, c, S.CONCRETE, shade=(.65, .95, 1.1)), (s * x * .324, 0, 0)), box(x * .228, y * .165, z * .97, c * .9, S.CONCRETE, (s * x * .324, y * .0825, 0), .035)]
    m = tone("77756d", rng, .05)
    parts += [box(x * .985, .10, .07, m, S.METAL, (0, top, s * z * .20), .010, floor=False) for s in (-1, 1)] + [box(.07, .05, z * .56, m * .9, S.METAL, (u * x, top + .06, 0), .006, floor=False) for u in (-.324, 0, .324)] + [board((s * x * .324, top * .62, 0), (s * x * .10, top, 0), .05, .05, m * .85, S.METAL) for s in (-1, 1)]
    hue = pick(rng, ("6b3f2c", "75452f"))
    for i, u in enumerate((-.324, 0, .324)):
        for w in (-.24, .24):
            parts.append(S.place(porcelain(.092, y * .20, 5, hue, 11), (u * x, top + .085, w * z * 1.0)))
        h = top + .085 + y * .20
        a, b = np.array([u * x, h + .01, -z * .24]), np.array([u * x, h + .01, z * .24])
        parts += [chip(.07, .05, .10, "a8693c", S.METAL, a, floor=False), chip(.07, .05, .10, "a8693c", S.METAL, b, floor=False)]
        up = .95 if i == int(seed) % 3 else 0
        e = b + [0, math.sin(up) * z * .50, -math.cos(up) * z * .50]
        parts += [board(b, e, .030, .040, "a8693c", S.METAL), rod(b + [0, .02, 0], b + [0, y * .06, z * .10], .010, "8f8f88", S.METAL, 5)]
    p = [(-x * .324, y * .985, z * .30), (-x * .18, y * .955, z * .30), (0, y * .985, z * .30), (x * .18, y * .955, z * .30), (x * .324, y * .985, z * .30)]
    parts += loop(p, .011, "57504a", S.METAL, 4)
    parts += [rod((x * .324, .75, -.19), (x * .324, top, -.19), .018, m, S.METAL, 6), chip(.05, .28, .05, "a5402f", S.PAINT, (x * .324, .82, -.20), 0, .4, floor=False), box(.24, .32, .012, tone("b9b39c"), S.PAINT, (-x * .324, top * .62, -.155), .004, floor=False), spot([(-.5, -.42), (.5, -.42), (0, .5)], RED, (-x * .324, top * .64, -.162), .17, .003)]
    return tidy(grime(rust(S.join(parts), seed % 40, .35, S.METAL), .4, .45), size, 1.03)


def transformer(size, seed):
    """油浸变压器：带散热片的油箱，三只高压瓷套管，油枕横在顶上，油位计、放油阀、铭牌，漏油在底座上洇开。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone("6f7f84", rng, .04)
    w, d, h0, h1 = x * .60, z * .56, y * .10, y * .62
    parts = [box(x * .97, h0, z * .95, tone(pick(rng, STONE)), S.CONCRETE, (0, h0 / 2, 0), .03), box(w, h1 - h0, d, c, S.PAINT, (0, (h0 + h1) / 2, 0), .03), box(w * 1.06, .06, d * 1.10, c * 1.06, S.PAINT, (0, h1 + .02, 0), .012, floor=False), box(w * .92, .08, d * .8, tone("4b4640"), S.RUST, (0, h0 + .03, 0), .01)]
    n = 12
    for s in (-1, 1):                                               # 散热片
        for i in range(n):
            u = ((i + .5) / n - .5) * w * .94
            parts.append(chip(.028, (h1 - h0) * .74, z * .13, c * rng.uniform(.88, 1.04), S.PAINT, (u, (h0 + h1) / 2 + .02, s * (d / 2 + z * .075)), floor=False))
        parts += [rod((-w * .47, (h0 + h1) / 2 + .02 + e * (h1 - h0) * .33, s * (d / 2 + z * .075)), (w * .47, (h0 + h1) / 2 + .02 + e * (h1 - h0) * .33, s * (d / 2 + z * .075)), .035, c * .9, S.PAINT, 7) for e in (-1, 1)]
        for i in range(6):
            parts.append(chip(x * .10, (h1 - h0) * .70, .028, c * rng.uniform(.88, 1.04), S.PAINT, (s * (w / 2 + x * .055), (h0 + h1) / 2 + .02, ((i + .5) / 6 - .5) * d * .9), floor=False))
    for i, u in enumerate((-.32, 0, .32)):
        parts.append(S.place(porcelain(.125, y * .30, 5, "6b3f2c", 14), (u * w, h1 + .04, -d * .16), 1.0, 0, 0, -u * .35))
        parts += loop([(u * w * 1.0 + u * .10, h1 + .05 + y * .30, -d * .16), (u * w * 1.1 + u * .1, y * .965, -d * .10), (u * w * 1.3, y * .985, z * .20)], .010, "57504a", S.METAL, 4)
    parts += [S.place(porcelain(.07, y * .13, 3, "b7b2a2", 10), (u * w, h1 + .04, d * .20)) for u in (-.38, -.20, 0)]
    parts += [S.place(lathe([(0, -.40), (.13, -.38), (.15, -.34), (.15, .34), (.13, .38), (0, .40)], 14, c * 1.05, S.PAINT, axis="x", shade=(.9, 1, 1.05, 1.05, 1, .9)), (w * .20, h1 + .30, d * .30)), rod((w * .05, h1 + .03, d * .30), (w * .05, h1 + .18, d * .30), .03, c * .9, S.PAINT, 7), S.place(lathe([(0, 0), (.045, 0), (.045, .02), (0, .02)], 10, tone("b9b39c"), S.GLASS, axis="x"), (w * .20 + .405, h1 + .30, d * .30))]
    f = -d / 2 - .004
    parts += [box(.44, .28, .010, tone("8f8a6a"), S.METAL, (0, h1 - .22, -d / 2 - z * .146), .003, floor=False), S.place(lathe([(.03, 0), (.045, .04), (.03, .08), (.03, .12), (0, .12)], 8, tone("a5402f"), S.PAINT, axis="z", shade=(.8, 1, 1, 1.1, 1.1)), (w * .40, h0 + .14, f), (1, 1, -1)), S.place(crumple(rng, x * .42, z * .22, .006, "26231f", S.RUBBER, (7, 4)), (w * .30, h0 + .002, -z * .36))]
    parts += [spot([(-.5, -.42), (.5, -.42), (0, .5)], "b08a34", (-w * .30, h1 - .20, -d / 2 - z * .148), .30, .004), draw([(.06, .20), (-.08, -.04), (.07, -.02), (-.04, -.26)], .07, "26241f", (-w * .30, h1 - .215, -d / 2 - z * .148), .30, .007)]
    return tidy(grime(rust(S.join(parts), seed % 40, .35, S.PAINT), y * .2, .45), size, 1.03)


def porcelain_pile(size, seed):
    """瓷瓶堆：换下来的瓷瓶横七竖八躺在板条框里，白的、棕的，裙边磕了口。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [open_crate(rng, x * .97, y * .42, z * .95, pick(rng, ("7a5d40", "8a6b48")), 2, .03), S.place(crumple(rng, x * .92, z * .90, .05, "a08a52", S.STRAW, (7, 5)), (0, y * .12, 0))]
    for i in range(13):
        layer = 0 if i < 6 else 1 if i < 11 else 2
        q = porcelain(.115, .40, 4, pick(rng, ("b7b2a2", "6b3f2c", "aaa593", "75452f")), 10)
        q = S.place(q, (0, 0, -.20), 1.0, 0, math.pi / 2)
        u = (((i % 6) + .5) / 6 - .5) * x * .84 if layer == 0 else (((i - 6) + .5) / 5 - .5) * x * .70 if layer == 1 else (i - 11.5) * x * .26
        parts.append(S.place(q, (u + rng.normal(0, .02), y * (.24 + .25 * layer), rng.normal(0, .05) * z), 1.0, rng.normal(0, .35) + (math.pi if rng.random() < .5 else 0), 0, rng.normal(0, .08)))
    return tidy(grime(S.join(parts), y * .25, .4), size, 1.05)


# ---------------------------------------------------------------- 水上、哨所
def buoy(size, seed):
    """系泊浮筒：两头收圆的钢筒，刷着红白两截，顶上一只大吊环，水线以下挂着干了的青苔和贝壳。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    R, red, white = min(x, z) * .49, tone(pick(rng, ("96483a", "8f5238"))), tone(CREAM)
    c = np.stack([red * .8, red * .9, red, red, white, white, red, red, red, red * 1.05, red * 1.05])
    parts = [lathe([(R * .80, 0), (R * .97, y * .06), (R, y * .12), (R, y * .40), (R, y * .405), (R, y * .62), (R, y * .625), (R, y * .74), (R * .94, y * .82), (R * .70, y * .87), (0, y * .88)], 20, c, S.PAINT, shade=(.55, .8, .95, 1, 1, 1.05, 1, 1.05, 1.12, 1.15, 1.18), angle=40)]
    parts += [S.place(ring(R * 1.012, .020, .97, red * .75, S.METAL, 20, "y"), (0, y * h, 0)) for h in (.14, .72)] + [S.place(ring(R * .30, .020, .72, tone("57504a"), S.RUST, 12, "y"), (0, y * .885, 0))]
    a = np.arange(9) / 9 * TAU
    parts += loop([(math.cos(t) * .085, y * .885 + .035 + .070 * (1 + math.sin(t)) * .5, math.sin(t) * .0 + .0) for t in a], .020, "57504a", S.RUST, 6, True)
    parts += [tile((math.cos(t) * R * .56, y * .882, math.sin(t) * R * .56), .036, "4b4038", S.RUST) for t in np.arange(8) / 8 * TAU]
    q = S.join(parts)
    k = np.clip((y * (.27 + .05 * np.sin(np.arctan2(q.pos[:, 2], q.pos[:, 0]) * 5 + seed)) - q.pos[:, 1]) / .06, 0, 1)[:, None] * .75
    q = q._replace(tint=q.tint * (1 - k) + linear("55603c") * k)
    chain = loop([(R * .72, y * .05, -R * .62), (R * .86, .03, -R * .80), (R * .55, .03, -R * .95), (R * .10, .03, -R * .97)], .022, "57504a", S.RUST, 5)
    return tidy(grime(rust(S.join([q] + chain), seed % 40, .35, S.PAINT), .2, .4), size, 1.03)


def satchel(size, seed):
    """职工的帆布包：洗得发白的挎包，盖子搭扣松着，背带瘫在一边，旁边一只搪瓷缸、一顶安全帽。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("77764f", "6b7060", "7a6a4a")), rng, .06)
    w, h, d = x * .56, y * .74, z * .46
    at = np.array([-x * .16, 0, z * .10])
    body = box(w, h, d, c, S.FABRIC, (0, h / 2, 0), .055)
    p = body.pos.copy()
    p[:, 2] *= 1 + .16 * np.cos(p[:, 1] / h * 2.6)
    parts = [S.place(body._replace(pos=p), at, 1.0, .08, -.06)]
    u, v = np.meshgrid(np.linspace(-.5, .5, 7), np.linspace(0, 1, 5))
    flap = np.stack([u * w * 1.02, h * 1.01 - np.clip(v - .35, 0, 1) * h * .86 + .012 * np.sin(u * 9), d * .42 - np.minimum(v, .35) * d * 2.7 - .020 - .020 * np.sin(v * 5)], -1)
    parts.append(S.place(S.join([sheet(flap, c * 1.10, S.FABRIC, up=(0, 1, -1), angle=60), sheet(flap - [0, .008, -.006], c * .6, S.FABRIC, up=(0, -1, 1), angle=60)]), at, 1.0, .08, -.06))
    parts += [S.place(chip(.035, h * .42, .012, "5b4330", S.FABRIC, floor=False), at + [e * w * .26 - .01, h * .40, -d * .62], 1.0, .08, -.06) for e in (-1, 1)]
    parts += loop([at + [-w * .5, h * .9, .04], at + [-w * .64, h * .45, -.05], at + [-w * .60, .02, -d * .8], at + [w * .1, .02, -d * 1.05], at + [w * .56, .02, -d * .72], at + [w * .52, h * .5, .02], at + [w * .5, h * .9, .04]], .013, "5b5a42", S.FABRIC, 4)
    hat = lathe([(.150, 0), (.158, .010), (.122, .022), (.118, .055), (.090, .100), (.045, .122), (0, .126)], 14, tone(pick(rng, ("b08a34", "a5452f", "b9b4a4"))), S.PAINT, shade=(.7, 1, .85, 1, 1.1, 1.15, 1.2), angle=60)
    parts += [S.place(hat, (x * .28, 0, z * .12), 1.0, .5, 0, .06), S.place(lathe([(.040, 0), (.044, .085), (.047, .088), (.040, .088), (.037, .02), (0, .02)], 10, np.stack([tone("bdb8a8")] * 2 + [tone("4a5c68")] * 2 + [tone("bdb8a8")] * 2), S.PAINT, shade=(.7, 1, 1, 1, .6, .7)), (x * .16, 0, -z * .30))]
    parts += loop([(x * .16 + .044, .070, -z * .30), (x * .16 + .078, .060, -z * .30), (x * .16 + .076, .025, -z * .30), (x * .16 + .042, .018, -z * .30)], .006, "bdb8a8", S.PAINT, 3)
    p = tidy(grime(S.join(parts), .10, .4), size, 1.05)
    return p


def antenna(size, seed):
    """天线基座：圆水泥台上立着角钢三棱架，顶上一面小锅和一根鞭状天线，四根拉线钉在台边，馈线扎在架上。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, m, R = tone(pick(rng, STONE), rng, .05), tone("85847c", rng, .05), min(x, z) * .49
    parts = [lathe([(R, 0), (R, y * .085), (R * .96, y * .095), (R * .62, y * .10), (R * .60, y * .17), (R * .56, y * .18), (0, y * .18)], 20, c, S.CONCRETE, shade=(.6, .9, 1.12, .85, .95, 1.12, 1.05), angle=34)]
    h0, h1 = y * .18, y * .84
    foot, head = [np.array([math.cos(a) * .30, h0, math.sin(a) * .30]) for a in np.arange(3) / 3 * TAU + .4], [np.array([math.cos(a) * .075, h1, math.sin(a) * .075]) for a in np.arange(3) / 3 * TAU + .4]
    for i in range(3):
        parts += [rod(foot[i], head[i], .024, m, S.METAL, 6), box(.14, .03, .14, m * .7, S.METAL, foot[i] + [0, .012, 0], .006)]
        n = 6
        for k in range(n):
            a, b = foot[i] + (head[i] - foot[i]) * k / n, foot[(i + 1) % 3] + (head[(i + 1) % 3] - foot[(i + 1) % 3]) * (k + 1) / n
            parts += [rod(a, b, .010, m * .92, S.METAL, 4, False), rod(foot[i] + (head[i] - foot[i]) * (k + 1) / n, b, .010, m * .92, S.METAL, 4, False)]
    parts += [rod((0, h1 - .05, 0), (0, y * .985, 0), .014, "3f3d3a", S.METAL, 5), S.place(lathe([(.10, 0), (.10, .02), (0, .03)], 9, m * .8, S.METAL), (0, h1, 0))]
    dish = [(.0, .0), (.12, .012), (.22, .045), (.30, .095)]
    q = S.join([lathe([(r, h) for r, h in dish[::-1]], 16, tone("b7b2a2"), S.PAINT, shade=(.9, 1, 1.05, 1.1), angle=70), lathe([(r, h - .008) for r, h in dish], 16, tone("8f8a7c"), S.PAINT, shade=(.8, .85, .9, 1), angle=70)])
    q = S.join([q, rod((0, .01, 0), (0, .22, 0), .008, "57504a", S.METAL, 4), S.place(lathe([(.03, 0), (.03, .05), (0, .055)], 7, tone("a5402f"), S.PAINT), (0, .20, 0))])
    parts.append(S.place(q, (-.02, y * .70, -.14), 1.0, .3, -1.05))
    for a in np.arange(4) / 4 * TAU + .2:
        e = np.array([math.cos(a) * R * .90, y * .095, math.sin(a) * R * .90])
        parts += [rod(e, (0, h1 * .93, 0), .006, "57504a", S.METAL, 3, False), S.place(lathe([(.045, 0), (.045, .02), (.018, .025), (.018, .07), (0, .07)], 7, tone("57504a"), S.RUST), e), rod(e + (np.array([0, h1 * .93, 0]) - e) * .10, e + (np.array([0, h1 * .93, 0]) - e) * .17, .016, "a9883c", S.METAL, 5)]
    parts += [box(.34, .42, .20, tone(pick(rng, ("6f7a72", "5f6f78"))), S.PAINT, (R * .40, y * .10 + .24, -R * .42), .014)] + louvre(.22, .12, 3, (R * .40, y * .10 + .34, -R * .42 - .105), "4f5a54") + loop([(R * .34, y * .12, -R * .30), (R * .20, y * .20, -.12), (.05, y * .40, -.10), (.02, y * .72, -.06)], .012, "26282a", S.RUBBER, 4)
    return tidy(grime(mossy_tint(S.join(parts), seed, .25), y * .2, .45), size, 1.04)


def searchlight(size, seed):
    """探照灯架：圆底座、粗立柱、U 形叉架托着一只大灯，铁皮筒身一圈散热筋，玻璃上裂了一道，手轮在侧面。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    R, m = min(x, z) * .48, tone("5b6a6c", rng, .05)
    parts = [lathe([(R, 0), (R, .10), (R * .92, .13), (R * .50, .15), (R * .44, .30), (.13, .42), (.115, y * .56), (.17, y * .585), (.17, y * .615), (0, y * .615)], 18, np.stack([tone(STONE[0])] * 3 + [m] * 7), S.METAL, shade=(.65, .95, 1.1, .7, .95, 1.0, 1.0, .8, 1.15, 1.1), angle=34)]
    parts += [S.place(lathe([(.030, 0), (.030, .03), (0, .035)], 6, tone("57504a"), S.RUST), (math.cos(a) * R * .72, .14, math.sin(a) * R * .72)) for a in np.arange(6) / 6 * TAU]
    head, r = np.array([0, y * .80, 0]), min(x * .40, y * .165)
    for s in (-1, 1):
        parts += [board((s * .10, y * .60, 0), (s * (r + .06), y * .655, 0), .14, .045, m, S.METAL), board((s * (r + .06), y * .645, 0), (s * (r + .06), y * .82, 0), .13, .04, m * 1.05, S.METAL), S.place(lathe([(0, -.05), (.06, -.05), (.06, .05), (0, .05)], 9, tone("57504a"), S.METAL, axis="x"), head + [s * (r + .06), 0, 0])]
    parts += [S.place(ring(.11, .010, .84, tone("3a3835"), S.METAL, 12, "x"), head + [r + .13, 0, 0]), rod(head + [r + .13, -.10, 0], head + [r + .13, .10, 0], .008, "3a3835", S.METAL, 4)]
    rows, shade = [(0, r * 1.05), (r * .55, r * 1.0), (r * .88, r * .72)], [.9, 1.0, 1.05]
    for i in range(4):
        t = .55 - i * .22
        rows += [(r * .94, r * t), (r * 1.0, r * (t - .05)), (r * 1.0, r * (t - .11)), (r * .94, r * (t - .16))]
        shade += [.80, 1.15, 1.15, .80]
    rows += [(r * 1.04, -r * .62), (r * 1.04, -r * .78), (r * .92, -r * .80), (r * .90, -r * .66)]
    body = [lathe(rows[::1], 20, m * 1.05, S.PAINT, axis="z", shade=shade + [1.1, 1.2, 1.1, .45], angle=36)]
    body += [lathe([(r * .90, -r * .68), (r * .55, -r * .72), (0, -r * .74)], 20, tone("a9b5ae"), S.GLASS, axis="z", shade=(.75, 1.05, 1.25), angle=80)]
    crack = np.array([(-.45, .30), (-.10, .12), (.08, .20), (.40, -.10), (.55, -.45)]) * r
    body += [S.place(draw(crack, .010, "4a5552", (0, 0, 0), 1.0, .006), (0, 0, -r * .735))] + [chip(.018, r * 1.80, .018, m * .8, S.METAL, (u * r, 0, -r * .80), floor=False) for u in (-.45, 0, .45)]
    parts.append(S.place(S.join(body), head, 1.0, 0, -.34))
    parts += loop([head + [0, -r * .3, r * .9], (.05, y * .64, .20), (.12, y * .40, .13), (.13, .50, .12), (R * .6, .16, .22), (R * .95, .03, .30)], .016, "26282a", S.RUBBER, 5)
    return tidy(grime(rust(S.join(parts), seed % 40, .35, S.PAINT), .5, .45), size, 1.05)


def oil_drums(size, seed):
    """三只旧油桶挤在一起，位置照着碰撞。"""
    from moonwatch_art4_kinds import DRUMS, drum
    rng = np.random.default_rng(seed)
    x, y, z = np.asarray(size, "f8") / (1.4, 1, 1.4)
    return S.join([S.place(drum(rng, pick(rng, DRUMS), .298, .95 * y * rng.uniform(.985, 1.0)), (u * x, 0, v * z), 1.0, rng.uniform(0, TAU)) for u, v in ((.305, -.30), (-.33, -.30), (.05, .30))])


COAL, ORE = ("2f3033", "3a3a3d"), ("8c8577", "77736b", "9a9184")
BUILD = {
    "料车": mine_car(), "装石头的料车": mine_car(S.RUBBLE, ORE), "装煤的料车": mine_car(S.RUBBLE, COAL), "翻在灰里的料车": upset_car, "废钢丝绳卷": wire_coil, "线缆卷": cable_heap, "大电缆盘": cable_drum, "线缆盘": cable_drum,
    "工具箱": toolbox, "器材箱": gear_case, "空炸药箱": powder_box, "油锯箱": chainsaw_box, "戏服箱": costume_trunk, "绝缘子箱": insulator_case, "消防沙箱": fire_sand,
    "营区水泥墩": camp_block, "观测水泥墩": survey_pier, "混凝土试块堆": test_cubes, "板材垛": lumber, "煤球垛": briquettes, "废窑砖堆": kiln_bricks, "吊车配重块": counterweight,
    "自行车": bicycle, "兽医推车": vet_cart, "焊机柜": welder, "轨道车": rail_trolley, "砂浆槽": mortar_trough, "钢筋笼": rebar_cage, "生锈的旧料斗": old_hopper, "破碎机斗": crusher, "磨锯台": saw_bench,
    "摄影轨道": dolly_track, "灯光架": film_light, "导演椅一排": director_chairs, "配电箱": switch_box, "隔离开关支架": isolator, "变压器": transformer, "瓷瓶堆": porcelain_pile,
    "浮筒": buoy, "职工的帆布包": satchel, "天线基座": antenna, "探照灯架": searchlight, "加油站废油桶": oil_drums,
}
SIZES = {
    "料车": (2, 1.2, 1.2), "装石头的料车": (2, 1.2, 1.2), "装煤的料车": (2, 1.2, 1.2), "翻在灰里的料车": (2, 1, 1.2), "废钢丝绳卷": (1.5, .9, 1.5), "线缆卷": (1.2, 1.1, 1.2), "大电缆盘": (2.2, 2.2, 2.2), "线缆盘": (1.2, 1.2, 1.2),
    "工具箱": (1, .7, .6), "器材箱": (1.2, .8, .8), "空炸药箱": (1, .6, .6), "油锯箱": (1, .6, .5), "戏服箱": (1.2, .8, .7), "绝缘子箱": (1.2, .8, .8), "消防沙箱": (1.5, .9, .8),
    "营区水泥墩": (1, 1, 1), "观测水泥墩": (1, 1.2, 1), "混凝土试块堆": (1.5, 1.1, 1), "板材垛": (4, 1.6, 1.5), "煤球垛": (2, 1, 1), "废窑砖堆": (2.5, 1, 2), "吊车配重块": (2, 1.5, 2),
    "自行车": (1.8, 1, .5), "兽医推车": (1.2, 1, .6), "焊机柜": (1.2, 1.1, .8), "轨道车": (2, 1.2, 1.2), "砂浆槽": (2, .6, 1), "钢筋笼": (4, 1.5, 1.5), "生锈的旧料斗": (2.5, 2.4, 2.5), "破碎机斗": (3, 2.6, 3), "磨锯台": (1.5, 1, .8),
    "摄影轨道": (3.6, .2, 1.1), "灯光架": (1.5, 3.5, 1.5), "导演椅一排": (3, 1, .6), "配电箱": (1, 1.8, .6), "隔离开关支架": (3, 3.2, 1), "变压器": (3, 2.6, 2), "瓷瓶堆": (1.5, .8, 1),
    "浮筒": (1.2, 1.2, 1.2), "职工的帆布包": (.8, .5, .5), "天线基座": (2, 3, 2), "探照灯架": (1.5, 4, 1.5), "加油站废油桶": (1.4, 1, 1.4),
}
