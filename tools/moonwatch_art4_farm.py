"""望月川第四批美术：乡场和工地上的手工件——牛车、板车、三轮车、打谷机、风车、稻草人、晾着的衣裳、瓦砖垛、围挡和障碍墙。

写法同 moonwatch_art4_wares：收 (宽, 高, 深) 米和种子，返回以底面中心为原点的 Shape；正面朝 −z，车头朝 +x。
"""
import math

import numpy as np

import moonwatch_art4_shapes as S
from moonwatch_art4_nature import linear
from moonwatch_art4_wares import TAU, box, chip, full, grime, lathe, pick, plate, rod, tidy, tone, tyre_wheel
from moonwatch_art4_yard import glyphs, rust, sheet, strap

WOODS = ("7a5a3c", "6b4f38", "84664a", "735238")


def wood(rng, vary=.10):
    return tone(pick(rng, WOODS), rng, vary)


def board(a, b, wide, thick, color, cls=S.WOOD, turn=0.0):
    """两点之间的一根方料：wide 沿水平，thick 沿另一边。"""
    a, b = np.asarray(a, "f8"), np.asarray(b, "f8")
    d = b - a
    l = float(np.linalg.norm(d))
    flat = math.hypot(d[0], d[2])
    return S.place(chip(l, thick, wide, color, cls, floor=False), (a + b) / 2, 1.0, math.atan2(-d[2], d[0]), turn, math.atan2(d[1], flat))


def tab(w, h, color, cls, at, turn=0.0):
    """贴着面的一小片，只有朝外那一面；turn=0 朝 −z。钉子、砖缝之间的砖面、肋板都用它，省面。"""
    c = tone(color) if isinstance(color, str) else color
    return S.place(plate([(-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0)], c, cls, up=(0, 0, -1)), at, 1.0, turn)


def ring(r, w, k, color, cls, sides=20, axis="z", shade=(.8, 1.0, 1.08, 1.0, .8, .55)):
    """一圈方截面的箍：外径 r、半宽 w、内径 r·k。"""
    return lathe([(r * k, -w), (r * .985, -w), (r, -w * .7), (r, w * .7), (r * .985, w), (r * k, w), (r * k, -w)], sides, color, cls, axis=axis, shade=(*shade, shade[0]))


@full
def spoked(r, wide, spokes=10):
    """木辐条大车轮，外头箍一圈铁；轴沿 z，圆心在原点。"""
    w = wide / 2
    c = tone("6e5138")
    parts = [lathe([(r * .81, -w * .84), (r * .965, -w * .84), (r * .965, w * .84), (r * .81, w * .84), (r * .81, -w * .84)], 20, c, S.WOOD, axis="z", shade=(.8, 1.05, 1.0, .75, .8)),
             lathe([(r * .955, -w), (r, -w * .85), (r, w * .85), (r * .955, w)], 20, tone("57483c"), S.RUST, axis="z", shade=(.7, 1.05, 1.05, .8)),
             lathe([(0, -w * 1.7), (r * .10, -w * 1.7), (r * .17, -w * .8), (r * .17, w * .8), (r * .10, w * 1.7), (0, w * 1.7)], 8, c * .92, S.WOOD, axis="z", shade=(.6, 1, .95, .95, 1, .6))]
    for i in range(spokes):
        a = i / spokes * TAU + .1
        d = np.array([math.cos(a), math.sin(a), 0])
        parts.append(rod(d * r * .14, d * r * .85, r * .040, c * (1.06 if i % 2 else .94), S.WOOD, 4, False, .8))
    return S.join(parts)


@full
def wire_wheel(r, wide=.05):
    """细辐条的充气轮：板车、三轮车用；轴沿 z。"""
    w = wide / 2
    parts = [ring(r, w, .86, tone("2c2d2e"), S.RUBBER, 20), ring(r * .87, w * .7, .92, tone("8d8d86"), S.METAL, 20),
             lathe([(0, -w * 1.9), (r * .09, -w * 1.9), (r * .09, w * 1.9), (0, w * 1.9)], 8, tone("77766f"), S.METAL, axis="z")]
    for i in range(9):
        a = i / 9 * TAU
        d = np.array([math.cos(a), math.sin(a), 0])
        parts.append(rod(d * r * .07 + [0, 0, w * (1 if i % 2 else -1)], d * r * .83, .006, "9a998f", S.METAL, 3, False))
    return S.join(parts)


def bags(rng, spots, size, colors, stripe=None):
    """一只只装满的袋子；stripe：袋面印的一块色，编织袋才有。"""
    from moonwatch_art4_kinds import paint, sack
    out = []
    for at in spots:
        q = paint(sack(int(rng.integers(8))), pick(rng, colors), .08, rng)
        if stripe is not None:
            for u, w in ((0, .26), (-.21, .05), (.21, .05)):
                q = S.join([q, S.place(chip(w, .012, .46, tone(stripe, rng, .1) * .9, S.FABRIC), (u, .492, 0))])
        out.append(S.place(q, at, np.asarray(size) * rng.uniform(.94, 1.04, 3), rng.normal(0, .10)))
    return out


def basket(rng, r, h, fill, color="a98f58"):
    """竹筐：腰里鼓一点，口上一圈粗篾，里面堆着东西。"""
    q = lathe([(r * .78, 0), (r * .92, h * .34), (r, h * .66), (r * .97, h * .92), (r * 1.04, h * .95), (r * 1.04, h), (r * .92, h), (r * .88, h * .80)], 14, tone(color, rng, .08), S.STRAW, shade=(.62, .9, 1.0, .82, 1.12, 1.2, .9, .4))
    parts = [q, plate([(math.cos(-a) * r * .9, h * .82, math.sin(-a) * r * .9) for a in np.arange(12) / 12 * TAU], "4a3f2a", S.DIRT, up=(0, 1, 0))]
    n = 9
    for i in range(n):
        a, d = i * 2.4, r * .62 * math.sqrt((i + .2) / n)
        s = r * rng.uniform(.30, .40)
        ball = lathe([(s * .5, -s * .5), (s, 0), (s * .72, s * .55), (0, s * .8)], 7, tone(pick(rng, fill), rng, .12), S.LEAVES, phase=rng.uniform(0, 1), shade=(.55, .92, 1.1, 1.2), angle=70)
        parts.append(S.place(ball, (math.cos(a) * d, h * .88 + (r - d) * .30, math.sin(a) * d)))
    return S.join(parts)


CABBAGE, PUMPKIN, TURNIP = ("7d9450", "93a65c", "a9b478"), ("b8742e", "a9652c", "c08a3a"), ("c9c2ae", "bdb59c", "8fa15a")


# ---------------------------------------------------------------- 牛车、板车、三轮车
def ox_cart(size, seed):
    """卸了牲口的牛车：两只大木轮、一对长辕架在撑棍上，车上是草捆、麻袋、一筐筐菜，或者空着。"""
    from moonwatch_art4_kinds import HAY, bale, strewn
    rng = np.random.default_rng(seed)
    x, y, z = size
    axle, r, deck, c = -.16 * x, .385 * y, .47 * y, wood(rng)
    half, back, front = z * .30, -x * .47, x * .13
    parts = []
    for s in (-1, 1):
        parts.append(S.place(spoked(round(r, 3), .10), (axle, r, s * (z / 2 - .085)), 1.0, 0, 0, rng.uniform(0, 1)))
        way = [(back, deck, s * half * .92), (front, deck, s * half * .92), (x * .30, deck - .01, s * half * .84), (x * .43, deck + .03, s * half * .74), (x * .492, deck + .12, s * half * .70)]
        for i in range(4):
            parts.append(rod(way[i], way[i + 1], .046 - .005 * i, c * .95, S.WOOD, 6, True, .92))
        parts.append(rod((.05 * s, 0, s * .17), (-.02 * s, deck, -s * .13), .034, wood(rng), S.WOOD, 6))    # 交叉的撑架，顶在车头底下
        bow = np.linspace(0, math.pi, 7)                            # 轭杆上两道套脖子的弯木
        q = [(x * .487, deck + .09 - .27 * math.sin(b), s * z * .27 + .15 * math.cos(b)) for b in bow]
        parts += [rod(q[i], q[i + 1], .019, tone("8b6b45", rng, .06), S.WOOD, 5) for i in range(6)]
    parts.append(box(.11, .12, z * .84, c * .8, S.WOOD, (axle, r + .03, 0), .015, floor=False))
    parts.append(rod((0, deck * .40, -.10), (0, deck * .40, .10), .022, wood(rng), S.WOOD, 5))
    yoke = np.linspace(-1, 1, 7)                                    # 牛轭：横在辕头上的一根粗木，两边挑出车辕
    p = [(x * .485, deck + .12 + .05 * (1 - v * v), v * z * .485) for v in yoke]
    parts += [rod(p[i], p[i + 1], .050, tone("8b6b45"), S.WOOD, 7) for i in range(6)]
    n = 6
    for i in range(n):                                              # 车板一块一块、长短不齐
        w = 2 * half / n
        parts.append(box(front - back + rng.uniform(-.05, .03), .035, w * .93, wood(rng, .14), S.PLANKS, ((front + back) / 2, deck + .062, -half + (i + .5) * w), .008))
    top = deck + .08
    for s in (-1, 1):
        for u in np.linspace(back + .10, front - .10, 5):
            parts.append(rod((u, top - .04, s * half * .98), (u, top + .30, s * half * 1.12), .020, wood(rng), S.WOOD, 5))
        for h, o in ((.15, 1.05), (.28, 1.11)):
            parts.append(rod((back + .02, top + h, s * half * o), (front - .02, top + h, s * half * o), .017, wood(rng), S.WOOD, 5))
    parts.append(box(.06, .16, 2 * half, wood(rng), S.PLANKS, (front - .02, top + .08, 0), .01))
    load, mid, room = rng.choice(4, p=(.32, .30, .22, .16)), (front + back) / 2, y - top
    if load == 0:
        for i, u in enumerate((-.29, .29)):
            parts.append(S.place(bale(rng, half * 1.86, room * .50, (front - back) * .42, pick(rng, HAY)), (mid + u * (front - back) * .86, top, 0), 1.0, math.pi / 2 + rng.normal(0, .04)))
        parts.append(S.place(bale(rng, (front - back) * .62, room * .47, half * .95, pick(rng, HAY)), (mid + rng.uniform(-.1, .1), top + room * .48, rng.uniform(-.1, .1)), 1.0, rng.normal(0, .16)))
        parts.append(S.place(strewn(rng, 1.7, 1.0), (axle - .2, 0, 0)))
    elif load == 1:
        spots = [(mid + (i - 1) * .62, top + room * .16, s * half * .48) for i in range(3) for s in (-1, 1)] + [(mid - .30, top + room * .46, 0), (mid + .32, top + room * .46, rng.uniform(-.1, .1))]
        parts += bags(rng, spots[:int(rng.integers(6, 9))], (.62, room * .36, half * .92), ("a08a62", "8f7b58", "ad9870"))
    elif load == 2:
        for i, fill in enumerate((CABBAGE, PUMPKIN, TURNIP)):
            parts.append(S.place(basket(rng, .30, room * .46, fill), (mid + (i - 1) * .66, top, rng.uniform(-.06, .06))))
        for _ in range(5):
            s_ = rng.uniform(.09, .12)
            parts.append(S.place(lathe([(s_ * .5, 0), (s_, s_ * .6), (s_ * .7, s_ * 1.25), (0, s_ * 1.4)], 7, tone(pick(rng, PUMPKIN), rng, .1), S.LEAVES, angle=70), (mid + rng.uniform(-.95, .95), top, rng.choice((-1, 1)) * half * .74)))
    else:
        parts.append(S.place(coil(rng, .20, .05), (mid - .5, top, .05)))
        parts.append(S.place(rolled(rng, 1.2, .13, "b39a62"), (mid + .15, top + .13, half * .45), 1.0, .06))
    return tidy(grime(S.join(parts), .42, .5), size, 1.02)


def coil(rng, r, thick, color="a58e5e", turns=3):
    """盘成一圈圈的绳子。"""
    parts = []
    for i in range(turns):
        k = r * (1 - .06 * i) * rng.uniform(.96, 1.03)
        parts.append(S.place(ring(k, thick * .42, 1 - thick / k, tone(color, rng, .08), S.FABRIC, 14, "y"), (rng.normal(0, .008), thick * (.45 + .82 * i), rng.normal(0, .008))))
    return S.join(parts)


def rolled(rng, l, r, color, ties=2, fine=True):
    """一卷席子，横着（沿 x），中心在原点：一条条篾纹，两头看得见一圈圈，捆着草绳。"""
    c, n, sides = tone(color, rng, .06), max(int(l / (.15 if fine else .30)), 4), 18 if fine else 12
    rows, shade = [(r * .30, -l / 2), (r * .985, -l / 2)], [.35, .85]
    for i in range(n):
        u, k = (i / n - .5) * l, 1.07 if i % 2 else .88
        rows += [(r * .985, u + .004), (r, u + l / n * .5), (r * .985, u + l / n - .004)]
        shade += [k * .84, k, k * .84]
    rows += [(r * .985, l / 2), (r * .30, l / 2)]
    shade += [.85, .35]
    parts = [lathe(rows, sides, c, S.STRAW, axis="x", shade=shade, angle=60)]
    m = 40 if fine else 22
    t = np.linspace(0, 1, m)
    a, k = t * TAU * 2.6 + rng.uniform(0, TAU), r * (.16 + .78 * t)
    for s in (-1, 1):                                               # 端头的螺旋
        band = np.stack([np.stack([np.full(m, s * (l / 2 + .004)), np.sin(a) * (k + e), np.cos(a) * (k + e)], -1) for e in (-.012, .012)])
        parts.append(sheet(band, c * .42, S.STRAW, up=(s, 0, 0)))
        parts.append(plate([(s * (l / 2 - .02), math.sin(b) * r * .34, math.cos(b) * r * .34) for b in np.arange(10) / 10 * TAU], "2c2317", S.DIRT, up=(s, 0, 0)))
    for i in range(ties):
        u = ((i + .5) / ties - .5) * l * .92
        parts.append(S.place(lathe([(r, -.020), (r + .016, -.012), (r + .016, .012), (r, .020)], sides, tone("6f5432", rng, .1), S.FABRIC, axis="x"), (u, 0, 0)))
        b = rng.uniform(.8, 2.2)
        parts.append(S.place(chip(.05, .045, .06, "6f5432", S.FABRIC, floor=False), (u, math.sin(b) * (r + .02), -math.cos(b) * (r + .02))))
    return S.join(parts)


def flat_cart(size, seed):
    """两轮板车：木板车面、铁管车把，拉着化肥、纸箱、菜筐，或者只剩一捆绳。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, deck, axle, c = .33, .46, -.12 * x, tone(pick(rng, ("4c5a52", "5a5148", "6b4a38")), rng, .08)
    back, front, half = -x * .485, x * .22, z * .385
    parts = [S.place(wire_wheel(r, .055), (axle, r, s * (z / 2 - .05)), 1.0, 0, 0, rng.uniform(0, 1)) for s in (-1, 1)]
    parts += [rod((axle, r, -z / 2 + .05), (axle, r, z / 2 - .05), .018, "5b5650", S.METAL, 6)]
    for s in (-1, 1):
        parts.append(board((axle, r, s * half * .82), (axle, deck, s * half * .82), .05, .05, c, S.METAL))
        parts.append(box(front - back, .055, .045, c, S.PAINT, ((back + front) / 2, deck, s * half), .008, floor=False))
        way = [(front - .1, deck, s * half * .84), (x * .36, deck + .02, s * half * .72), (x * .485, deck + .14, s * half * .62)]
        parts += [rod(way[i], way[i + 1], .021, c * 1.08, S.METAL, 6) for i in range(2)]
        parts.append(rod((x * .455, deck + .115, s * half * .64), (x * .492, deck + .148, s * half * .61), .029, "2f2f30", S.RUBBER, 6))
        parts.append(rod((x * .046, 0, s * half * .54), (x * .046, deck, s * half * .54), .022, c, S.METAL, 6))        # 撑脚：停着时顶住车板
        for u in np.linspace(back + .05, front - .05, 5):
            parts.append(rod((u, deck, s * half), (u, deck + .17, s * half), .010, c * 1.1, S.METAL, 4, False))
        parts.append(rod((back + .03, deck + .17, s * half), (front - .03, deck + .17, s * half), .012, c * 1.1, S.METAL, 4))
    parts.append(rod((x * .255, deck + .006, -half * .82), (x * .255, deck + .006, half * .82), .018, c, S.METAL, 6))
    parts.append(rod((x * .046, .11, -half * .54), (x * .046, .11, half * .54), .014, c * .9, S.METAL, 5))
    for i in range(6):
        w = 2 * half / 6
        parts.append(box(front - back - rng.uniform(0, .05), .028, w * .93, wood(rng, .16), S.PLANKS, ((back + front) / 2, deck + .04, -half + (i + .5) * w), .006))
    top, mid, room = deck + .055, (back + front) / 2, y - deck - .055
    load = rng.choice(4, p=(.30, .28, .26, .16))
    if load == 0:
        spots = [(mid + (i - 1) * .60, top + room * .20, s * half * .46) for i in range(3) for s in (-1, 1)] + [(mid + .1, top + room * .60, 0), (mid - .5, top + room * .58, .1)]
        parts += bags(rng, spots[:int(rng.integers(5, 9))], (.60, room * .42, half * .88), ("9c9682", "8d9083", "a59b7e"), pick(rng, ("4f6f86", "7e4a3c", "55704f")))
    elif load == 1:
        for i in range(int(rng.integers(3, 6))):
            w, h, d = rng.uniform(.42, .56), room * (.42 if i < 4 else .36), rng.uniform(.38, .46)
            at = (mid + (-.68, 0.0, .66, -.33, .30)[i], top + (h / 2 if i < 3 else room * .42 + h / 2), rng.uniform(-.12, .12))
            k = tone(pick(rng, ("a5804f", "977548", "b08d5c")), rng, .06)
            turn = rng.normal(0, .10)
            parts.append(box(w, h, d, k, S.BOARD, at, .010, turn))
            parts.append(S.place(chip(.055, .004, d * 1.005, "c4ab78", S.PAINT), (at[0], at[1] + h / 2 + .001, at[2]), 1.0, turn))
    elif load == 2:
        for i, fill in enumerate((CABBAGE, TURNIP)):
            parts.append(S.place(basket(rng, .32, room * .56, fill), (mid + (i - .5) * .92, top, rng.uniform(-.06, .06))))
        parts += bags(rng, [(back + .25, top + room * .18, 0)], (.40, room * .34, .72), ("a08a62", "8f7b58"))
    else:
        parts.append(S.place(coil(rng, .19, .05), (mid - .45, top, .1)))
        parts.append(S.place(crumple(rng, .8, .6, .07, "7c7a58"), (mid + .4, top + .004, -.06), 1.0, .3))
        parts.append(S.place(coil(rng, .13, .035, "4b5a63", 2), (mid + .1, top, .28)))
    return tidy(grime(S.join(parts), .34, .5), size, 1.02)


def crumple(rng, x, z, h, color, cls=S.FABRIC, n=(7, 6)):
    """随手扔着的一块布：中间堆起几道褶，四边贴着。"""
    u, v = np.meshgrid(np.linspace(-1, 1, n[0]), np.linspace(-1, 1, n[1]))
    a, b = rng.uniform(0, TAU), rng.uniform(0, TAU)
    y = h * (.55 + .45 * np.sin(u * 4.2 + v * 2.1 + a)) * (1 - np.maximum(np.abs(u), np.abs(v)) ** 4) + .004
    p = np.stack([u * x / 2 * (1 + .07 * np.sin(v * 5 + b)), y, v * z / 2 * (1 + .08 * np.sin(u * 4 + a))], -1)
    c = tone(color, rng, .08) * (.72 + .55 * (y / max(h, 1e-6)))[..., None]
    return sheet(p, c, cls, up=(0, 1, 0), angle=70)


def trike(size, seed):
    """拉货的脚踏三轮：铁皮斗磕得掉漆，斗里是泡沫箱、废纸板或水桶。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("4a6675", "4f6650", "7a4b3a", "8a7440")), rng, .06)
    frame, r = tone("3d4442"), .29
    parts = [S.place(wire_wheel(r, .052), (-x * .26, r, s * (z / 2 - .06)), 1.0, 0, 0, rng.uniform(0, 1)) for s in (-1, 1)]
    steer = rng.uniform(-.3, .3)
    fx, hx, hy = x * .375, x * .305, y * .76
    parts.append(S.place(wire_wheel(r, .052), (fx, r, 0), 1.0, steer))
    tube = lambda a, b, k=.020: parts.append(rod(a, b, k, frame, S.PAINT, 6))
    for s in (-1, 1):
        tube((fx, r, s * .05), (hx + .02, .66, s * .03), .013)
        tube((-x * .26, r, s * .40), (-x * .26, .47, s * .40), .018)
        d = np.array([math.sin(steer), 0, math.cos(steer)]) * s
        parts.append(rod((hx - .02, hy, 0), np.array([hx - .05, hy + .05, 0]) + d * .30, .013, "8d8d86", S.METAL, 5))
        parts.append(rod(np.array([hx - .05, hy + .05, 0]) + d * .22, np.array([hx - .10, hy + .05, 0]) + d * .33, .020, "2a2a2b", S.RUBBER, 6))
    tube((hx + .02, .62, 0), (hx - .02, hy, 0))
    tube((hx + .01, .70, 0), (x * .06, .40, 0), .024)
    tube((x * .06, .40, 0), (-x * .28, .38, 0), .022)
    tube((x * .10, .36, 0), (x * .055, .84, 0), .018)
    parts.append(S.place(lathe([(.05, 0), (.11, .02), (.12, .05), (.08, .075), (0, .08)], 10, tone("332d29"), S.RUBBER), (x * .05, .83, 0), (1.25, 1, .85)))
    parts.append(S.place(ring(.085, .008, .72, tone("4b4a47"), S.METAL, 12), (x * .125, .33, -.05)))
    parts.append(rod((x * .125 - .11, .27, -.09), (x * .125 + .11, .39, -.09), .009, "5b5a55", S.METAL, 4))
    a = np.linspace(.35, 2.5, 8)                                    # 前轮挡泥板
    fender = np.stack([np.stack([fx + np.cos(a) * (r + .035), r + np.sin(a) * (r + .035), np.full(8, s * .045)], -1) for s in (-1, 1)])
    parts.append(sheet(fender, c * .95, S.PAINT, away=(fx, r, 0), angle=60))
    x0, x1, y0, y1, w = -x * .49, x * .02, .47, .80, z * .43       # 斗
    parts.append(box(x1 - x0, .04, 2 * w, tone("6f6a5e"), S.METAL, ((x0 + x1) / 2, y0, 0), .006, floor=False))
    for s in (-1, 1):
        parts.append(box(x1 - x0, y1 - y0, .025, c * rng.uniform(.94, 1.05), S.PAINT, ((x0 + x1) / 2, (y0 + y1) / 2, s * w), .006, floor=False))
        parts.append(box(x1 - x0 + .03, .03, .045, c * 1.15, S.PAINT, ((x0 + x1) / 2, y1, s * w), .008, floor=False))
        for u in (.2, .5, .8):
            parts.append(chip(.035, y1 - y0, .02, c * .82, S.PAINT, (x0 + (x1 - x0) * u, (y0 + y1) / 2, s * (w + .018)), floor=False))
    for u in (x0, x1):
        parts.append(box(.025, y1 - y0, 2 * w, c, S.PAINT, (u, (y0 + y1) / 2, 0), .006, floor=False))
        parts.append(box(.045, .03, 2 * w + .04, c * 1.15, S.PAINT, (u, y1, 0), .008, floor=False))
    load, mid, room = rng.integers(3), -x * .272, y * .985 - y0     # 货垒在斗的后半截，高过斗沿
    if load == 0:                                                   # 三层泡沫箱
        for i in range(3):
            turn = rng.normal(0, .035)
            parts.append(box(.70, room / 3 - .055, .66, tone(pick(rng, ("a5a294", "98978c")), rng, .04), S.PLASTER, (mid + rng.normal(0, .010), y0 + .02 + room / 3 * (i + .5) - .030, rng.normal(0, .010)), .02, turn))
            parts.append(box(.73, .05, .69, tone("aeab9d", rng, .04), S.PLASTER, (mid, y0 + .02 + room / 3 * (i + 1) - .030, 0), .015, turn, floor=False))
        parts.append(box(.30, .22, .40, tone("8f7049", rng, .06), S.BOARD, (-x * .06, y0 + .13, rng.normal(0, .08)), .010, rng.normal(0, .12)))
    elif load == 1:                                                 # 一大捆废纸板，勒着十字绳
        n = 17
        for i in range(n):
            parts.append(box(rng.uniform(.64, .74), .026, rng.uniform(.60, .70), tone(pick(rng, ("a5804f", "8f7049", "b39364")), rng, .08), S.BOARD, (mid + rng.normal(0, .012), y0 + .04 + (i + .5) * (room - .05) / n, rng.normal(0, .012)), .004, rng.normal(0, .06), rng.normal(0, .012), rng.normal(0, .012), floor=False))
        for s in (-1, 1):
            parts += [rod((mid + s * .375, y0 + .02, 0), (mid + s * .375, y0 + room, 0), .012, "b99a5e", S.FABRIC, 5), rod((mid, y0 + .02, s * .355), (mid, y0 + room, s * .355), .012, "b99a5e", S.FABRIC, 5)]
        parts += [rod((mid - .375, y0 + room, 0), (mid + .375, y0 + room, 0), .012, "b99a5e", S.FABRIC, 5), rod((mid, y0 + room, -.355), (mid, y0 + room, .355), .012, "b99a5e", S.FABRIC, 5)]
    else:                                                           # 一只带盖的大塑料桶，前头两只小桶
        r_, h_ = z * .292, room - .13
        q = lathe([(r_ * .93, 0), (r_, .03), (r_, h_ * .44), (r_ * 1.035, h_ * .47), (r_ * 1.035, h_ * .53), (r_, h_ * .56), (r_, h_ * .97), (r_ * .97, h_)], 18, tone(pick(rng, ("3f6379", "7a4b3a", "566a4c")), rng, .06), S.PAINT, shade=(.7, .95, 1, 1.15, 1.15, 1, 1.05, .9))
        lid = lathe([(r_ * 1.04, 0), (r_ * 1.075, .015), (r_ * 1.075, .07), (r_ * .97, .085), (r_ * .93, .125), (0, .13)], 18, tone("2f3436", rng, .06), S.PAINT, shade=(.7, 1, 1.15, 1, 1.1, 1))
        parts += [S.place(q, (mid, y0 + .02, 0)), S.place(lid, (mid, y0 + .015 + h_, 0))]
        for u, v in ((.50, .20), (.52, -.19)):
            q = lathe([(.12, 0), (.15, .30), (.165, .31), (.165, .33), (.14, .33), (.13, .22)], 12, tone(pick(rng, ("5d7f8c", "8a4a3c", "b9b29c")), rng, .06), S.PAINT, shade=(.7, 1, 1.12, 1.2, .8, .3))
            parts += [S.place(q, (mid + u, y0 + .03, v)), S.place(plate([(math.cos(-b) * .13, .24, math.sin(-b) * .13) for b in np.arange(10) / 10 * TAU], "46565a", S.GLASS, up=(0, 1, 0)), (mid + u, y0 + .03, v))]
    return tidy(rust(grime(S.join(parts), .36, .5), seed % 40, .30, S.PAINT), size, 1.03)


# ---------------------------------------------------------------- 场院农具
def thresher(size, seed):
    """脚踏打谷机：木箱里一只钉满弓齿的滚筒，上头半圈铁皮罩，侧面大皮带轮连着踏板，口上搭着没打完的稻把。"""
    from moonwatch_art4_kinds import HAY, mound, paint, wisps
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, skin_ = wood(rng), tone(pick(rng, ("4f6a58", "56707a", "7d5a34", "6d6a5c")), rng, .06)
    w, cx, cy, r = z * .40, x * .12, y * .56, y * .215
    side = [(-x * .46, y * .20), (x * .27, y * .20), (x * .40, y * .40), (x * .40, y * .58), (x * .16, y * .78), (-x * .46, y * .70)]
    parts = []
    for s in (-1, 1):
        for k, o in ((s, 1), (-s, .6)):
            parts.append(plate([(a, b, s * w + k * .02) for a, b in side], c * o, S.PLANKS, up=(0, 0, k)))
        for i in range(len(side)):                                  # 侧板的厚度
            a, b = side[i], side[(i + 1) % len(side)]
            d = np.array([b[1] - a[1], a[0] - b[0], 0.0])
            parts.append(plate([(*a, s * w - .02), (*b, s * w - .02), (*b, s * w + .02), (*a, s * w + .02)], c * 1.12, S.WOOD, up=d))
        for u in (-x * .40, x * .24):
            parts.append(box(.09, y * .62, .09, c * .86, S.WOOD, (u, y * .31, s * (w + .05)), .012))
        parts.append(box(x * .70, .07, .05, c * .82, S.WOOD, (-x * .08, y * .13, s * (w + .05)), .01, floor=False))
    for u in (-x * .40, x * .24):
        parts.append(box(.06, .06, 2 * w, c * .8, S.WOOD, (u, y * .13, 0), .01, floor=False))
    parts.append(box(.05, y * .34, 2 * w, c * .92, S.PLANKS, (-x * .44, y * .38, 0), .008, floor=False))
    parts.append(plate([(-x * .44, y * .24, -w), (x * .30, y * .24, -w), (x * .30, y * .24, w), (-x * .44, y * .24, w)], "2e2519", S.DIRT, up=(0, 1, 0)))
    drum_ = lathe([(0, -w * .95), (r * .80, -w * .95), (r * .80, w * .95), (0, w * .95)], 10, tone("7c5f40"), S.PLANKS, axis="z", angle=10, shade=(.6, 1, 1, .6))
    parts.append(S.place(drum_, (cx, cy, 0)))
    spin = rng.uniform(0, 1)
    for i in range(10):                                            # 弓齿：弯成 V 的粗铁丝，一排排错开
        a = (i + spin) / 10 * TAU
        d, t = np.array([math.cos(a), math.sin(a), 0]), np.array([-math.sin(a), math.cos(a), 0])
        if d @ [-.72, .69, 0] > .55:
            continue
        for j in range(8):
            v = ((j + (.25 if i % 2 else .75)) / 8 - .5) * 1.86 * w
            parts.append(plate([np.array([cx, cy, v - .026]) + d * r * .78, np.array([cx, cy, v + .026]) + d * r * .78, np.array([cx, cy, v]) + d * r * 1.16 + t * .03], "a5a296", S.METAL))
            parts.append(plate([np.array([cx, cy, v + .026]) + d * r * .78, np.array([cx, cy, v - .026]) + d * r * .78, np.array([cx, cy, v]) + d * r * 1.16 + t * .03], "8b897f", S.METAL))
    a = np.linspace(math.radians(88), math.radians(196), 9)         # 铁皮罩
    hood = np.stack([np.stack([cx + np.cos(a) * r * 1.34, cy + np.sin(a) * r * 1.34, np.full(9, v)], -1) for v in np.linspace(-w * 1.03, w * 1.03, 4)])
    parts += [sheet(hood, skin_, S.PAINT, away=(cx, cy, 0), angle=50), S.place(sheet(hood * [1, 1, .99], skin_ * .4, S.PAINT, up=(1, -.6, 0), angle=50), (.012, -.012, 0))]
    for v in (-w * .6, 0, w * .6):
        rib = np.stack([np.stack([cx + np.cos(a) * r * 1.37, cy + np.sin(a) * r * 1.37, np.full(9, v + e)], -1) for e in (-.02, .02)])
        parts.append(sheet(rib, skin_ * 1.18, S.PAINT, away=(cx, cy, v), angle=60))
    parts.append(box(x * .13, .03, 2 * w * .98, c * 1.10, S.PLANKS, (x * .42, y * .56, 0), .008, 0, 0, -.35, floor=False))
    wx, wy, wr = cx - .02, cy, y * .20                              # 朝镜头这面的皮带轮和踏板连杆
    face = -(w + .115)
    parts.append(S.place(ring(wr, .028, .86, tone("6b4a36"), S.RUST, 20), (wx, wy, face)))
    for i in range(5):
        a = i / 5 * TAU + spin
        parts.append(rod((wx, wy, face), (wx + math.cos(a) * wr * .9, wy + math.sin(a) * wr * .9, face), .014, "6b4a36", S.RUST, 4, False))
    parts.append(rod((wx, wy, face - .035), (wx, wy, w + .10), .024, "57534c", S.METAL, 6))
    parts.append(rod((wx + wr * .5, wy + .04, face - .03), (x * .30, y * .10, face - .02), .013, "6d675d", S.METAL, 4))
    parts.append(box(.17, .035, w * 1.7, c * .94, S.PLANKS, (x * .40, y * .085, -.05), .008, 0, 0, .16))
    for i in range(3):                                              # 搭在口上的稻把
        v = (i - 1) * w * .56 + rng.normal(0, .03)
        k = pick(rng, HAY)
        parts += [wisps(rng, (x * .42, y * .62, v), 13, .40, .20, math.pi, k), wisps(rng, (x * .42, y * .62, v), 5, .10, .5, 0, k)]
    parts.append(S.place(paint(mound(int(rng.integers(6)), S.STRAW), "b8954a", .06, rng), (-x * .30, 0, -z * .18), (.70, .16, .62), rng.uniform(0, TAU)))
    parts.append(wisps(rng, (-x * .36, .04, -z * .30), 9, .26, color=pick(rng, HAY)))
    return tidy(rust(grime(S.join(parts), .40, .42), seed % 40, .28, S.PAINT), size, 1.03)


def winnower(size, seed):
    """扬谷的木风车：圆鼓的风腔里能看见扇叶，顶上斗里剩着谷子，摇把在侧面，风口敞着。"""
    from moonwatch_art4_kinds import mound, paint
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, w = wood(rng), z * .33
    cx, cy, r = -x * .22, y * .50, y * .285
    parts = []
    body = lathe([(r * .42, -w), (r * .97, -w), (r, -w * .93), (r, w * .93), (r * .97, w), (r * .42, w)], 18, c, S.PLANKS, axis="z", angle=26, shade=(.9, 1.0, 1.05, 1.05, 1.0, .9))
    parts.append(S.place(body, (cx, cy, 0)))
    for s in (-1, 1):
        parts.append(plate([(cx + math.cos(-s * a) * r * .50, cy + math.sin(-s * a) * r * .50, s * (w - .03)) for a in np.arange(14) / 14 * TAU], "1d1712", S.DIRT, up=(0, 0, s)))
        parts.append(S.place(ring(r * .46, .02, .88, c * 1.2, S.WOOD, 16), (cx, cy, s * (w + .012))))
        for i in range(4):
            a = i / 4 * TAU + .5
            parts.append(board((cx, cy, s * (w - .016)), (cx + math.cos(a) * r * .42, cy + math.sin(a) * r * .42, s * (w - .016)), .012, .09, c * .8, S.WOOD))
        for u in (-.46, -.02, .38):
            parts.append(box(.07, y * .52, .07, c * .85, S.WOOD, (x * u * .96, y * .26, s * (w - .02)), .01))
        parts.append(box(x * .84, .06, .045, c * .82, S.WOOD, (-x * .03, y * .14, s * (w - .02)), .01, floor=False))
        parts.append(box(x * .56, y * .30, .03, c * rng.uniform(.95, 1.06), S.PLANKS, (x * .20, y * .50, s * (w - .02)), .006, floor=False))
    parts.append(rod((cx, cy, -w - .10), (cx, cy, w + .04), .018, "55504a", S.METAL, 6))
    parts += [rod((cx, cy, -w - .09), (cx + .10, cy - .16, -w - .09), .014, "55504a", S.METAL, 5), rod((cx + .10, cy - .16, -w - .09), (cx + .10, cy - .16, -w - .16), .022, "8b6b45", S.WOOD, 6)]
    parts.append(box(x * .56, .03, 2 * w, c * 1.04, S.PLANKS, (x * .20, y * .655, 0), .006, floor=False))
    parts.append(plate([(x * .44, y * .36, -w), (x * .44, y * .36, w), (x * .44, y * .64, w), (x * .44, y * .64, -w)], "241c15", S.DIRT, up=(1, 0, 0)))
    parts.append(box(.05, .05, 2 * w + .04, c * 1.15, S.WOOD, (x * .47, y * .655, 0), .01, floor=False))
    q = lambda k, h: np.array([(x * .06 + a * k, h, b * k * .86) for a, b in ((-.34, -.36), (.34, -.36), (.34, .36), (-.34, .36))])
    low, top = q(.42, y * .67), q(1.0, y * .955)                    # 倒四棱台的斗
    for k, sign in ((c * 1.05, 1), (c * .62, -1)):
        for i in range(4):
            j = (i + 1) % 4
            f = np.array([low[i], low[j], top[j], top[i]])
            f = f + (f.mean(0) - [x * .06, f.mean(0)[1], 0]) * (.0 if sign > 0 else -.06)
            parts.append(plate(f, k * (1.06 if i % 2 else .96), S.PLANKS, up=(f.mean(0) - [x * .06, f.mean(0)[1], 0]) * sign))
    for i in range(4):
        parts.append(board(top[i], top[(i + 1) % 4], .035, .035, c * 1.18, S.WOOD))
    parts.append(S.place(paint(mound(int(rng.integers(6)), S.STRAW), "bd9a4c", .05, rng), (x * .06, y * .80, 0), (.52, y * .10, .46)))
    for u, k in ((x * .10, 1), (x * .30, .7)):                      # 出谷的两只斜槽和地上的谷堆
        parts.append(box(.20, .025, .30, c * 1.02, S.PLANKS, (u, y * .27, -w * .92), .006, 0, -.62, 0, floor=False))
        parts.append(S.place(paint(mound(int(rng.integers(6)), S.STRAW), "b8954a", .06, rng), (u, 0, -z * .30), (.46 * k, .17 * k, .36 * k), rng.uniform(0, TAU)))
    return tidy(grime(S.join(parts), .36, .4), size, 1.03)


def scarecrow(size, seed):
    """田里的稻草人：竹竿十字架，旧褂子下摆烂成条，袖口领口支着草，戴一顶破斗笠。"""
    from moonwatch_art4_kinds import mound, paint, wisps
    rng = np.random.default_rng(seed)
    x, y, z = size
    turn = int(rng.integers(2)) * math.pi + rng.normal(0, .06)      # 横竿和碰撞同向
    c = tone(pick(rng, ("4d6478", "8a4a3a", "8d7648", "5f6b50", "6b6358")), rng, .10)
    straw = pick(rng, ("c4a25a", "b8954a", "cdb06c"))
    arm, sh = min(x, z) * .66, y * .710
    parts = [rod((0, 0, 0), (0, y * .88, 0), .021, "8f7a4c", S.BARK, 6), rod((-arm, sh - .02, 0), (arm, sh + .03, 0), .016, "8f7a4c", S.BARK, 5)]
    m = 14
    a = np.arange(m) / m * TAU
    rows = ((y * .760, .06, .055, 1.05), (sh + .015, .165, .075, 1.12), (y * .61, .165, .105, 1.0), (y * .52, .140, .098, .78), (y * .51, .143, .10, .95), (y * .36, .205, .15, .96))
    g = np.stack([np.stack([np.cos(a) * w * (1 + .05 * np.sin(a * 5 + k)), np.full(m, h), np.sin(a) * d * (1 + .10 * np.cos(a * 6 + k * 1.7))], -1) for k, (h, w, d, _) in enumerate(rows)])
    g[-1, :, 1] += np.where(np.arange(m) % 2, -.10, .03) * rng.uniform(.5, 1.2, m)
    tint = c * np.array([t for *_, t in rows])[:, None, None] * (1 + .10 * np.sin(a * 3 + 1)[None, :, None])
    patch = tone(pick(rng, ("a08a62", "7d6a55", "8b9a94")))         # 两块补丁
    tint[2, 9:11] = patch
    tint[4, 4:6] = patch * .8
    parts.append(sheet(g, tint, S.FABRIC, away=(0, sh, 0), angle=70, around=True))
    inner = g[[-1, -2]] * [.93, 1, .93]
    parts.append(sheet(inner, c * .28, S.FABRIC, away=(0, sh, 0), angle=70, around=True))
    for s in (-1, 1):                                               # 袖子：贴着横竿，口上垂下来
        b = np.arange(8) / 8 * TAU
        tube = np.stack([np.stack([np.full(8, s * u), sh + .012 + np.sin(b) * h - drop * (np.sin(b) < -.3), np.cos(b) * d], -1) for u, h, d, drop in ((.12, .085, .07, 0), (arm * .55, .07, .055, .04), (arm * .93, .075, .05, .11))])
        parts.append(sheet(tube, c * np.array([1.05, .92, .84])[:, None, None] * np.ones((1, 8, 1)), S.FABRIC, away=(s * arm * .5, sh, 0), angle=70, around=True))
        parts.append(wisps(rng, (s * arm * .90, sh, 0), 6, .15, 1.2, 0 if s > 0 else math.pi, straw))
    parts.append(S.place(lathe([(.10, -.018), (.150, -.012), (.150, .012), (.10, .018)], m, tone("7a5f38"), S.FABRIC), (0, y * .515, 0), (1, 1, .72)))
    head = lathe([(.045, 0), (.085, .025), (.105, .10), (.085, .175), (0, .21)], 10, tone("b39d6e", rng, .08), S.FABRIC, shade=(.55, .85, 1, 1.05, .9), angle=70)
    parts.append(S.place(head, (0, y * .768, 0)))
    for k in (-.036, .036):
        parts.append(S.place(chip(.022, .022, .012, "231c16", S.RUBBER, floor=False), (k, y * .768 + .115, -.101)))
    parts.append(S.place(chip(.055, .008, .010, "5b3428", S.FABRIC, floor=False), (.004, y * .768 + .068, -.100), 1.0, 0, 0, .12))
    parts.append(wisps(rng, (0, y * .758, 0), 9, .13, color=straw))
    hat = lathe([(.205, -.012), (.212, 0), (.13, .068), (.045, .132), (0, .150)], 16, tone(pick(rng, ("a98d52", "96804e", "b39a62")), rng, .06), S.STRAW, shade=(.5, 1.12, .96, 1.06, .8), angle=60)
    parts.append(S.place(hat, (0, y * .858, 0), 1.0, 0, rng.normal(0, .10), rng.normal(0, .10)))
    for i in range(7):                                              # 下摆底下露出来的草
        b = i / 7 * TAU
        parts.append(wisps(rng, (math.cos(b) * .08, y * .36, math.sin(b) * .06), 2, .10, 1.0, b, straw))
    q = S.place(S.join(parts), yaw=turn)
    q = S.join([q, S.place(paint(mound(int(rng.integers(6)), S.DIRT), "7a6244", .08, rng), (0, -.01, 0), (.46, .12, .42), rng.uniform(0, TAU)), wisps(rng, (.05, .05, -.1), 5, .14, color=straw)])
    return tidy(q, size, 1.12)


def mat_roll(size, seed):
    """晒谷的竹席卷：多数是一大卷，外头一层散开搭在地上；也有三小卷码成品字。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    colors = ("b89c60", "a88c52", "c0a86e")
    if rng.random() < .34:
        r, parts = min(z / 4, y / 3.8) * .97, []
        for i, (v, h) in enumerate(((-r, r), (r, r), (0, r * 2.74))):
            parts.append(S.place(rolled(rng, x * rng.uniform(.88, .97), r, pick(rng, colors), 2, False), (rng.normal(0, .02), h, v), 1.0, 0, rng.uniform(0, TAU)))
        return tidy(grime(S.join(parts), .16, .4), size, 1.03)
    r, back, l = .245, .045, x * .96
    c = pick(rng, colors)
    parts = [S.place(rolled(rng, l, r, c, 2), (0, r, back), 1.0, 0, rng.uniform(0, 1))]
    n = 15                                                          # 散开的那一层
    u = np.linspace(-l / 2, l / 2, n)
    path = [(back - r * .80, r * .60 + .02), (back - r * 1.02, r * .16 + .03), (-z / 2 * .92, .012), (-z / 2, .010)]
    wave = .012 * np.sin(np.arange(n) * 1.3 + seed)
    g = np.stack([np.stack([u, np.full(n, h) + (wave + .006 if k == 1 else 0), np.full(n, v)], -1) for k, (v, h) in enumerate(path)])
    k = np.where(np.arange(n) % 2, 1.05, .86)[None, :, None] * np.array([.8, .92, 1.05, .8])[:, None, None]
    parts.append(sheet(g, tone(c) * k, S.STRAW, up=(0, .7, -.7), angle=60))
    return tidy(grime(S.join(parts), .14, .35), size, 1.03)


# ---------------------------------------------------------------- 石头、瓦、砖
def washstone(size, seed):
    """河边的洗衣石：一块磨旧的青石板，中间搓出一道道棱，边上搁着盆、棒槌和拧了一半的衣裳。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    top, thick = y * .64, y * .30
    c = tone(pick(rng, ("85837a", "7b7d78", "8c8574")), rng, .06)
    u0, u1, ridges = -.10 * x, .26 * x, 9                          # 搓衣的一段
    us = np.concatenate([np.linspace(-.5, u0 / x, 6)[:-1], np.linspace(u0 / x, u1 / x, ridges * 3 + 1), np.linspace(u1 / x, .5, 5)[1:]]) * x
    vs = np.linspace(-.5, .5, 8) * z
    a, b = rng.uniform(0, TAU, 2)
    U, V = np.meshgrid(us, vs)
    edge = 1 - .045 * (1 + np.sin(U * 5.3 + a)) * (np.abs(V) > z * .49) - .03 * (np.abs(U) > x * .49)
    k = (U > u0 - 1e-6) & (U < u1 + 1e-6) & (np.abs(V) < z * .36)
    phase = (U - u0) / (u1 - u0) * ridges
    Y = top + .010 * np.sin(U * 2.1 + b) * np.cos(V * 3.3 + a) - np.where(k, .026 * (np.abs(phase % 1 - .5) < .26), 0) - .018 * (np.maximum(np.abs(U) / x, np.abs(V) / z) > .49)
    grid = np.stack([U * edge, Y, V * edge * .97], -1)
    wet = np.where(k, .70, 1.0) * (1 - .22 * np.exp(-((U - .10 * x) ** 2 + (V + z * .3) ** 2) * 5))
    tint = c * wet[..., None] * (1 + .06 * np.sin(U * 9 + V * 7 + a))[..., None]
    parts = [sheet(grid, tint, S.ROCK, up=(0, 1, 0), angle=34)]
    loop = np.concatenate([grid[0], grid[1:, -1], grid[-1, -2::-1], grid[-2:0:-1, 0]])
    under = loop * [.965, 0, .94] + [0, top - thick, 0]
    mid = (loop + under) / 2 * [1.012, 1, 1.02]
    side = np.stack([loop, mid, under])
    parts.append(sheet(side, c * np.array([1.0, .82, .55])[:, None, None] * np.ones((1, len(loop), 1)), S.ROCK, away=(0, top - thick / 2, 0), angle=30, around=True))
    for s in (-1, 1):                                               # 垫脚的两块毛石
        q = S.rock(int(rng.integers(40)))
        low, high = q.pos.min(0), q.pos.max(0)
        q = q._replace(pos=(q.pos - (low + high) / 2) / (high - low), tint=np.clip(q.tint * c * .8, 0, 1))
        parts.append(S.place(q, (s * x * .31, (top - thick) * .55, rng.uniform(-.03, .03)), (.42, (top - thick) * 1.3, z * .74), rng.uniform(-.3, .3)))
    room = y - top
    r, h, at = min(.25, z * .27), room * .92, (-x * .325, top - .012, -z * .04)
    enamel = rng.random() < .45
    if enamel:                                                      # 搪瓷盆
        q = lathe([(r * .68, 0), (r * .92, h * .86), (r * 1.04, h * .92), (r * 1.04, h), (r * .92, h), (r * .70, h * .30)], 18, np.stack([tone("c9c6b8")] * 2 + [tone("3f6078")] * 2 + [tone("c4c1b3")] * 2), S.PAINT, shade=(.7, .95, 1, 1.1, .95, .5))
    else:                                                           # 木盆，两道箍
        q = lathe([(r * .86, 0), (r * .90, h * .16), (r * .925, h * .17), (r * .925, h * .27), (r * .92, h * .28), (r * .96, h * .72), (r * .985, h * .73), (r * .985, h * .83), (r * .98, h * .84), (r, h), (r * .90, h), (r * .84, h * .3)], 18, tone("7d5c3c", rng, .08), S.WOOD, shade=(.55, .85, .55, .55, .9, 1, .6, .6, 1, 1.12, 1.05, .4), angle=30)
    parts += [S.place(q, at), S.place(plate([(math.cos(-t) * r * .88, h * .70, math.sin(-t) * r * .88) for t in np.arange(14) / 14 * TAU], "5f7674", S.GLASS, up=(0, 1, 0)), at)]
    cloth = ("4f6880", "8a4d44", "b8ae96", "6f7a58", "a07b4a")
    parts.append(S.place(crumple(rng, r * 1.35, r * 1.15, h * .55, pick(rng, cloth)), (at[0] + .02, at[1] + h * .62, at[2])))
    g = crumple(rng, x * .22, z * .44, room * .42, pick(rng, cloth), n=(9, 8))
    parts.append(S.place(g, (x * .355, top + .008, z * .02), 1.0, rng.uniform(-.4, .4)))
    a0, a1 = np.array([x * .02, top + .032, z * .33]), np.array([x * .215, top + .036, z * .20])
    parts += [rod(a0, a0 + (a1 - a0) * .42, .015, "8a6a45", S.WOOD, 6), rod(a0 + (a1 - a0) * .40, a1, .033, "94724b", S.WOOD, 7)]  # 棒槌
    parts.append(box(.075, .03, .05, tone("b99b52"), S.PAINT, (-x * .13, top + .012, -z * .30), .008, .4))
    return tidy(grime(S.join(parts), .20, .4), size, 1.03)


def tiles(size, seed):
    """一垛青瓦：弧瓦一片挨一片立着码，两排四层，顶上缺一截、横着几片，背阴处长苔。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    base, layers = .07, 4
    h, n = (y - base) / layers * .985, 27
    d, dx = z / 2 * .97, x * .97 / n
    c = tone(pick(rng, ("5f686b", "656a66", "59605f")), rng, .06)
    parts = [box(x * .96, .06, .10, wood(rng), S.WOOD, (0, .03, s * z * .30), .01) for s in (-1, 1)]
    v = np.linspace(-1, 1, 5)
    gap = int(rng.integers(6, 22)), int(rng.integers(5, 11))        # 顶层被人搬走的一截

    def row(level, s, full):
        """一排立瓦：每片一道亮边、一道暗缝；full 才画顶面，底下几层只露外侧。"""
        y0 = base + level * h
        bulge = .030 * (1 - v ** 2)
        tint, pos = [], []
        for i in range(n * 2 + 1):
            t = i // 2
            taken = full and s < 0 and gap[0] <= t < gap[0] + gap[1]
            u = -x * .485 + (t + (.62 if i % 2 else 0.0)) * dx
            lip = i % 4 in (0, 1)
            k = h * (.985 if lip else .90) if not taken else .02
            jitter = rng.normal(0, .004)
            ring_ = [(u, y0, -1.0)]
            top = [(u + bulge[j] + jitter, y0 + k + .020 * (1 - v[j] ** 2) * (not taken), v[j]) for j in range(5)]
            line = ring_ + top + [(u, y0, 1.0)]
            pos.append([(a, b, s * z * .245 + w * d * .5) for a, b, w in line])
            shade = (1.16 if lip else .46) * (.35 if taken else 1)
            tint.append([shade * .92] + [shade * (1 - .06 * abs(v[j])) for j in range(5)] + [shade * .92])
        pos, tint = np.array(pos), np.array(tint) * rng.uniform(.93, 1.07, (n * 2 + 1, 1))
        if not full:
            keep = [0, 1] if s < 0 else [5, 6]
            pos, tint = pos[:, keep], tint[:, keep] * 1.35
            return sheet(pos, c * tint[..., None], S.ROOFTILE, up=(0, 0, s), angle=20)
        return sheet(pos, c * tint[..., None], S.ROOFTILE, up=(0, 1, 0), angle=20)

    for s in (-1, 1):
        for level in range(layers):
            parts.append(row(level, s, level == layers - 1))
            for e in (-1, 1):                                       # 端头露出最后一片瓦的面
                parts.append(box(.022, h * .96, d * .97, c * rng.uniform(.86, 1.06), S.ROOFTILE, (e * x * .487, base + (level + .5) * h, s * z * .245), .006, floor=False))
    for i in range(int(rng.integers(3, 6))):                        # 横着搁在上面和脚边的
        a = np.linspace(-1, 1, 5)
        g = np.stack([np.stack([np.full(5, e * .10), .035 * (1 - a ** 2) + .012, a * .10], -1) for e in (-1, 1)])
        q = sheet(g, c * rng.uniform(.9, 1.25), S.ROOFTILE, up=(0, 1, 0), angle=40)
        on = i < 2
        parts.append(S.place(q, (rng.uniform(-.40, .40) * x, y * .985 if on else .0, (1 if on else rng.choice((-1, 1))) * z * (.24 if on else .47)), 1.0, rng.uniform(0, TAU), rng.normal(0, .1)))
    q = S.join(parts)
    moss = np.clip(np.sin(q.pos[:, 0] * 3.1 + seed) * np.cos(q.pos[:, 2] * 4.3 + seed) * 1.6 - .55, 0, 1) * (q.normal[:, 1] > .25) * .75
    q = q._replace(tint=np.clip(q.tint * (1 - moss[:, None]) + linear("56643a") * moss[:, None], 0, 1), cls=np.where(moss > .45, S.MOSS, q.cls).astype("u1"))
    return tidy(grime(q, .24, .4), size, 1.04)


def bricks(size, seed):
    """一垛砖：一层横一层竖地码，顶上搬走了一角，脚边散着几块，有的搭着半张塑料布。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    red = rng.random() < .45
    c = tone(pick(rng, ("8f5a45", "875340", "985f48") if red else ("7f807b", "74777a", "8a877c")), rng, .05)
    l, w, t = .262, .126, .088
    body = int((y * .80) / t)
    parts = []
    def course(a, b, y0, half, turn, at):
        """一皮砖露在外面的那一面：一块一片，缝里露出后头暗的砖芯，上下两皮错开半块。"""
        m = max(int(round(a / l)), 1)
        cuts = np.clip((np.arange(m + 1 + half) - .5 * half) / m, 0, 1)
        for e0, e1 in zip(cuts[:-1], cuts[1:]):
            q = tab((e1 - e0) * a - .012, t * .86, c * rng.uniform(.78, 1.20), S.CONCRETE, ((e0 + e1 - 1) / 2 * a, y0 + t * .47, -b / 2 - rng.uniform(-.004, .006)))
            parts.append(S.place(q, at, 1.0, turn))

    parts.append(chip(x * .950, body * t, z * .935, c * .34, S.DIRT, (0, body * t / 2, 0), floor=False))
    for i in range(body):
        o = rng.uniform(-.006, .006)
        for turn in (0, math.pi):
            course(x * .965, z * .955, i * t, i % 2, turn, (o, 0, 0))
            course(z * .955, x * .965, i * t, 1 - i % 2, turn + math.pi / 2, (o, 0, 0))
    layers = int(round((y * .985 - body * t) / t))
    corner = rng.uniform(-.5, .5) * x, rng.choice((-1, 1)) * z * .5
    for i in range(layers):
        along = i % 2 == 0
        p, q = (l, w) if along else (w, l)
        nx, nz = int(x * .965 / (p + .004)), int(z * .955 / (q + .004))
        for j in range(nx):
            for k in range(nz):
                u, v = (j - (nx - 1) / 2) * (x * .965 / nx), (k - (nz - 1) / 2) * (z * .955 / nz)
                if math.hypot(u - corner[0], (v - corner[1]) * 1.4) < .34 + .36 * i + rng.uniform(-.12, .12):
                    continue
                if i < layers - 1 and 0 < j < nx - 1 and 0 < k < nz - 1 and math.hypot(u - corner[0], (v - corner[1]) * 1.4) > 1.1 + .36 * i:
                    continue                                        # 压在里面、看不见的
                parts.append(chip(p * .985, t * .93, q * .985, c * rng.uniform(.80, 1.20), S.CONCRETE, (u, (body + i + .5) * t, v), rng.normal(0, .018), floor=False))
    for _ in range(int(rng.integers(4, 8))):
        s = rng.choice((-1, 1))
        parts.append(box(l, t, w, c * rng.uniform(.8, 1.2), S.CONCRETE, (rng.uniform(-.46, .46) * x, t * .46, s * z * rng.uniform(.42, .47)), .006, rng.uniform(0, TAU), 0, rng.normal(0, .05)))
    if rng.random() < .30:                                          # 半张旧塑料布，拿砖压着
        n = 9
        u = np.linspace(-.05, .52, n) * x
        path = [(-z * .505, y * .42), (-z * .505, y * .80), (-z * .46, y * 1.0), (0, y * 1.01), (z * .46, y * 1.0), (z * .505, y * .74), (z * .51, y * .50)]
        g = np.stack([np.stack([u + .02 * np.sin(k * 2 + np.arange(n)), h + .014 * np.sin(np.arange(n) * 1.9 + k) - (.06 * np.abs(np.sin(np.arange(n) * 1.4)) if k in (0, 6) else 0), np.full(n, v) + .010 * np.sin(np.arange(n) * 2.3 + k)], -1) for k, (v, h) in enumerate(path)])
        parts.append(sheet(g, tone(pick(rng, ("5c7f92", "8d9a98", "6b8a6f")), rng, .05), S.FABRIC, away=(x * .25, y * .5, 0), angle=55))
        for v in (-z * .28, z * .22):
            parts.append(box(l, t, w, c * 1.1, S.CONCRETE, (x * rng.uniform(.12, .38), y * 1.01 + t * .5, v), .006, rng.uniform(0, 3)))
    return tidy(grime(S.join(parts), .30, .45), size, 1.05)


# ---------------------------------------------------------------- 工地
def drill_steels(size, seed):
    """一捆凿岩的钎杆：六棱钢长短不齐码在垫木上，钎头磨得发亮，上头撂着一台风钻，或者盘着一圈气管。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [box(.14, .09, z * .96, wood(rng), S.WOOD, (u * x, .045, 0), .012, rng.normal(0, .03)) for u in (-.30, .28)]
    r, spots = .026, []
    for k, n in enumerate((8, 7, 6)):
        for i in range(n):
            spots.append(((i - (n - 1) / 2) * 2.16 * r + rng.normal(0, .002), .09 + r + k * 1.80 * r))
    for v, h in spots:
        l, o = x * rng.uniform(.84, .955), rng.uniform(-.015, .015) * x
        c = tone(pick(rng, ("6b5a4c", "5c5a57", "7a5e48", "646562")), rng, .10)
        parts.append(S.place(rod((o - l / 2, h, v), (o + l / 2 - .07, h, v), r, c, S.RUST if rng.random() < .5 else S.METAL, 6), yaw=rng.normal(0, .004)))
        tip = lathe([(r * 1.0, 0), (r * 1.45, .035), (r * 1.5, .070), (r * .6, .078), (0, .078)], 6, tone("7d7a72"), S.METAL, axis="x", shade=(.8, 1, 1.15, .7, .6))
        parts.append(S.place(tip, (o - l / 2, h, v)))
    for u in (-.16, .20):
        parts.append(strap([(v, h) for v, h in spots], r, u * x))
    if rng.random() < .55:                                          # 风钻：机头、手柄、一截气管
        h, body = .09 + r * 6.2, tone(pick(rng, ("8a7440", "5c6d74", "7c4a38")), rng, .06)
        parts.append(S.place(lathe([(.030, -.30), (.032, -.17), (.062, -.16), (.068, -.02), (.062, .0), (.074, .02), (.074, .17), (.052, .20), (0, .20)], 10, body, S.PAINT, axis="x", shade=(.8, .9, 1, 1.05, .6, 1.05, 1.0, .9, .8)), (.05 * x, h + .075, 0), 1.0, .22))
        parts.append(rod((.05 * x + .16, h + .10, -.15), (.05 * x + .20, h + .10, .12), .017, "2d2d2e", S.RUBBER, 6))
        a = np.linspace(0, TAU * 1.35, 16)
        p = np.stack([.05 * x + .42 + np.cos(a) * .15, np.full(16, h + .02) + .012 * a / TAU, np.sin(a) * .13], -1)
        parts += [rod(p[i], p[i + 1], .016, "37383a", S.RUBBER, 5, False) for i in range(15)]
    else:
        parts.append(S.place(coil(rng, .19, .055, "3b3c3d"), (rng.uniform(-.2, .3) * x, .235, rng.normal(0, .02))))
    return tidy(grime(S.join(parts), .16, .35), size, 1.03)


def formwork(size, seed):
    """一垛钢模板：一块块带边框的钢板叠着，隔几层垫两根方木，最上面那块翻过来露着背肋，糊着水泥。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("7c4a38", "5f6d74", "5d6a4c", "75695a")), rng, .06)
    parts, h, i = [box(.13, .11, z * .96, wood(rng), S.WOOD, (u * x, .055, 0), .012) for u in (-.34, .34)], .11, 0
    t = .118
    while h + t * 2.1 < y * .97:
        if i and i % 4 == 0:
            parts += [box(.10, .07, z * .985, wood(rng), S.WOOD, (u * x, h + .035, 0), .010, floor=False) for u in (-.34, .34)]
            h += .07
        k, ox, oz = c * rng.uniform(.84, 1.12), rng.normal(0, .010), rng.normal(0, .008)
        a, b = x * .965, z * .945
        parts.append(chip(a - .07, t * .92, b - .07, k * .50, S.RUST, (ox, h + t / 2, oz), floor=False))
        for e in (.06, .94):
            parts.append(chip(a, t * .13, b, k * (1.10 if e > .5 else .9), S.PAINT, (ox, h + t * e, oz), floor=False))
        for s in (-1, 1):
            for u in np.linspace(-.5, .5, 6 + i % 2):
                parts.append(tab(.032, t * .78, k * .96, S.PAINT, (ox + u * (a - .04), h + t / 2, oz + s * (b / 2 - .004)), 0 if s < 0 else math.pi))
            for u in (-.5, 0, .5):
                parts.append(tab(.032, t * .78, k * .96, S.PAINT, (ox + s * (a / 2 - .004), h + t / 2, oz + u * (b - .05)), -s * math.pi / 2))
        h += t
        i += 1
    k, a, b, d = c * 1.04, x * .955, z * .93, .085                  # 翻过来的一块
    turn = rng.normal(0, .02)
    top = [chip(a, .014, b, k * .74, S.PAINT, (0, .010, 0))]
    for s in (-1, 1):
        top += [box(a, d, .022, k * 1.10, S.PAINT, (0, d / 2, s * b / 2), .004), box(.022, d, b, k * 1.10, S.PAINT, (s * a / 2, d / 2, 0), .004)]
    for v in (-.17, .17):
        top.append(box(a * .985, d * .82, .018, k, S.PAINT, (0, d * .41, v * b), .004))
    for u in np.linspace(-.5, .5, 8)[1:-1]:
        top.append(box(.018, d * .70, b * .985, k * .95, S.PAINT, (u * a, d * .35, 0), .004))
    for _ in range(9):                                              # 掉在格子里的水泥渣
        top.append(S.place(crumple(rng, rng.uniform(.10, .24), rng.uniform(.08, .20), .018, "8d897d", S.CONCRETE, (4, 4)), (rng.uniform(-.44, .44) * a, .018, rng.uniform(-.42, .42) * b)))
    for _ in range(5):                                              # U 形卡
        top.append(box(.07, .03, .04, tone("55504a"), S.RUST, (rng.uniform(-.3, .3) * a, .035, rng.uniform(-.3, .3) * b), .006, rng.uniform(0, 3)))
    parts.append(S.place(S.join(top), (rng.normal(0, .02), h, rng.normal(0, .015)), 1.0, turn))
    q = S.join(parts)
    k = np.clip(np.sin(q.pos[:, 0] * 2.7 + seed) * np.cos(q.pos[:, 2] * 3.9 + q.pos[:, 1] * 5 + seed) * 1.3 - .35, 0, 1) * (q.cls == S.PAINT) * .55
    q = q._replace(tint=np.clip(q.tint * (1 - k[:, None]) + linear("8d897d") * k[:, None], 0, 1))
    return tidy(rust(q, seed % 40, .45, S.PAINT), size, 1.03)


def hoarding(size, seed):
    """波纹铁皮围挡：四张板拼起来，高低差一点，有的是后来换上的别色旧板，底下锈得重，柱脚埋在水泥墩里。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    shades = ("56707c", "66766a", "8d8d84", "7c6a55")
    c = tone(pick(rng, shades, (.38, .26, .24, .12)), rng, .05)
    parts, panel = [], x * .985 / 4
    rows = (.05, .16, .34, .62, .955)
    for i in range(4):
        n = 20
        u = np.linspace(0, 1, n + 1)
        wave = np.array([0, 1, 1, 0])[np.arange(n + 1) % 4] * .030
        lift, lean, k = rng.normal(0, .010), rng.normal(0, .006), rng.uniform(.90, 1.10)
        base = c if rng.random() < .74 else tone(pick(rng, shades), rng, .08)
        u = np.linspace(-.02, 1.02, n + 1)
        bent = rng.random() < .25
        g, tint = [], []
        for t in rows:
            push = .035 * bent * np.sin(u * math.pi) * math.sin(t * math.pi)
            curl = -.06 * (t > .9) * np.clip(u - .72, 0, 1) * (bent and i % 2)
            g.append(np.stack([-x * .4925 + (i + u) * panel + lean * t, np.full(n + 1, t * y + lift) + curl * 1.6, -.045 - .004 * (i % 2) - wave + push + curl], -1))
            hue = base * k * (.80 + .24 * (wave > .01))[:, None]
            low = np.clip(.30 - t, 0, 1) * 2.6 * (.6 + .4 * np.sin(u * 23 + seed + i))
            drip = .55 * np.clip(np.sin(u * 17 + i * 2.1 + seed), 0, 1) ** 4 * np.clip(1.05 - t, 0, 1)
            q = np.clip(low + drip, 0, .85)[:, None]
            hue = hue * (1 - q) + linear("6b4027") * q
            tint.append(hue)
        g, tint = np.stack(g), np.stack(tint)
        parts.append(sheet(g, tint, S.PAINT, up=(0, 0, -1), angle=30))
        parts.append(sheet(g[[0, 2, 4]] + [0, 0, .012], tint[[0, 2, 4]] * .72, S.METAL, up=(0, 0, 1), angle=30))
    for h in (.22, .80):
        parts.append(box(x * .985, .055, .045, tone("6d6a62"), S.METAL, (0, h * y, .012), .006, floor=False))
    for u in (-.47, 0, .47):
        parts.append(box(.07, y * .985, .07, tone("5f5d56", rng, .06), S.RUST, (u * x, y * .4925, .065), .008, 0, 0, rng.normal(0, .006)))
        parts.append(box(.30, .17, z * .96, tone("8d887b", rng, .06), S.CONCRETE, (u * x * .985, .085, 0), .025, rng.normal(0, .04)))
    parts.append(box(x * .988, .035, .085, tone("8a8a82"), S.METAL, (0, y * .968, -.045), .010, floor=False))
    if rng.random() < .5:                                           # 贴着的告示，边角翘了
        u, w, h = rng.uniform(-.32, .30) * x, .46, .34
        g = np.stack([np.stack([u + np.linspace(-.5, .5, 5) * w, np.full(5, y * .70 + t * h), np.full(5, -.086) - np.array([.018, 0, 0, 0, .006]) * (t > .3)], -1) for t in (-.5, 0, .5)])
        parts.append(sheet(g, tone("bcb49c", rng, .06), S.PAINT, up=(0, 0, -1), angle=60))
        for j, k in enumerate((.72, .5, .62, .4)):
            parts.append(chip(w * k, .022, .004, "8a3b2e" if j == 0 else "4a463e", S.PAINT, (u - w * (.40 - k / 2), y * .70 + h * (.34 - j * .20), -.094), floor=False))
    return tidy(grime(S.join(parts), .26, .5), size, 1.03)


def drill_wall(size, seed):
    """训练场的板墙：厚木板钉在三根方柱上，顶上一根磨亮的圆木，垂着两条打结的绳，墙面蹬满了泥脚印。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    parts = [box(.17, y * h, .17, wood(rng), S.WOOD, (u * x, y * h / 2, 0), .015) for u, h in ((-.462, .985), (0, .375), (.462, .985))]
    n, h0, h1, gap = 8, .06, y * .98, x * .34                      # 中间留一个大窗洞：人从这儿翻过去，子弹也从这儿过
    h, paint_ = (h1 - h0) / n, tone(pick(rng, ("b5ad97", "a8573f", "5f7383")), rng, .05)
    hole = range(3, 7)
    low, top = h0 + 3 * h, h0 + 7 * h
    for s in (-1, 1):
        for i in range(n):
            if i in hole:
                ends = [(-x * .488, -gap), (gap, x * .488)]
            else:
                cut = rng.uniform(-.25, .25) * x if i % 2 else None
                ends = [(-x * .488, x * .488)] if cut is None else [(-x * .488, cut), (cut + .012, x * .488)]
            for a, b in ends:
                k = wood(rng, .15)
                if i in (2, 7):
                    k = k * .45 + paint_ * .55 * rng.uniform(.85, 1.05)
                parts.append(box(b - a, h * .945, .048, k, S.PLANKS, ((a + b) / 2, h0 + (i + .5) * h, s * .112), .008, 0, 0, rng.normal(0, .003), floor=False))
        for u in (-.462, 0, .462):
            for i in range(n):
                if u or i < 3:
                    parts.append(tab(.026, .026, "3a3733", S.METAL, (u * x + rng.choice((-.03, .03)), h0 + (i + .5) * h, s * .1385), 0 if s < 0 else math.pi))
    # 窗台、窗楣、两边的窗框；窗台中段蹭得发亮
    worn = tone("a5865d", rng, .06)
    parts += [box(2 * gap + .10, .05, .34, worn, S.WOOD, (0, low + .012, 0), .014, floor=False), box(2 * gap + .06, .05, .30, wood(rng), S.WOOD, (0, top - .012, 0), .012, floor=False)]
    parts += [box(.05, top - low, .30, wood(rng), S.WOOD, (s * gap, (low + top) / 2, 0), .012, floor=False) for s in (-1, 1)]
    parts.append(S.place(lathe([(0, -x * .495), (.072, -x * .495), (.078, -x * .2), (.074, 0), (.078, x * .2), (.072, x * .495), (0, x * .495)], 10, tone("8b6d49", rng, .06), S.WOOD, axis="x", shade=(1.1, .92, 1.0, 1.28, 1.0, .92, 1.1)), (0, y * .985, 0)))
    for u in (-.412 + rng.uniform(-.02, .02), .412 + rng.uniform(-.02, .02)):  # 绳子：绕过圆木垂在两边的板墙上
        way = [(u * x, y * .97, .10), (u * x, y * 1.0 + .062, 0), (u * x, y * .95, -.115), (u * x + .015, y * .55, -.158), (u * x - .01, y * .16, -.160)]
        parts += [rod(way[i], way[i + 1], .017, "a08a5c", S.FABRIC, 6, False) for i in range(4)]
        for t in (.80, .62, .44, .26):
            parts.append(S.place(lathe([(.012, -.03), (.034, 0), (.012, .03)], 7, tone("937e54"), S.FABRIC, angle=70), (u * x + .004, t * y, -.150)))
        parts.append(S.place(lathe([(.030, -.05), (.020, .02), (.018, .04)], 7, tone("a99263"), S.FABRIC, angle=70), (u * x - .01, y * .15, -.158)))
    for i in range(int(rng.integers(6, 10))):                       # 蹬墙留下的泥印
        u, v, a = rng.uniform(-.36, .36) * x, rng.uniform(.10, .33) * y, rng.normal(0, .35)
        q = plate([(-.04, -.10, 0), (.04, -.10, 0), (.05, .05, 0), (.03, .11, 0), (-.03, .11, 0), (-.05, .05, 0)], "5b4a35", S.DIRT, up=(0, 0, -1))
        parts.append(S.place(q, (u, v, -.1378), 1.0, 0, 0, a))
    return tidy(grime(S.join(parts), .42, .55), size, 1.03)


# ---------------------------------------------------------------- 零碎
def stools(size, seed):
    """一摞塑料方凳：四条腿外撇，一只套一只，最上面那只颜色不同、转了个角，日头晒得发白。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    colors = ("a4483a", "3f6b86", "4f7a58", "a9803c")
    main, n = pick(rng, colors), int(rng.integers(5, 7))
    high, step = .45, (y * .965 - .45) / (n - 1)
    _, at = S.oblong(.158, .158, .045)
    s = np.arange(20) / 20
    p, _ = at(s)
    parts = []
    for i in range(n):
        c = tone(pick(rng, colors) if i == n - 1 or rng.random() < .16 else main, rng, .06)
        c = c * (1 - .16 * i / n) + tone("cfc7b4") * .16 * i / n
        top, q = high + step * i, []
        rows = ((1.20, -.082, .62), (1.17, -.076, .90), (1.04, -.008, 1.06), (.96, .0, 1.18))
        g = np.stack([np.stack([p[:, 0] * k, np.full(20, top + d), p[:, 1] * k], -1) for k, d, _ in rows])
        q.append(sheet(g, c * np.array([t for *_, t in rows])[:, None, None] * np.ones((1, 20, 1)), S.PAINT, away=(0, top - .03, 0), angle=50, around=True))
        q.append(plate([(a * .96, top, b * .96) for a, b in p], c * 1.10, S.PAINT, up=(0, 1, 0)))
        if i == n - 1:                                              # 座面的提手孔和凹槽
            q.append(plate([(math.cos(-a) * .024, top + .002, math.sin(-a) * .024) for a in np.arange(10) / 10 * TAU], "2a2420", S.RUBBER, up=(0, 1, 0)))
            for a in range(4):
                q.append(S.place(S.place(chip(.080, .003, .010, c * .55, S.PAINT), (.085, 0, 0)), (0, top + .001, 0), 1.0, a * math.pi / 2 + math.pi / 4))
        foot = 0.0 if i == 0 else top - step * 1.05 - .05           # 套在下面的只露出腿根
        for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            k = (top - .03 - foot) / (high - .03)
            e = .150 + (.232 - .150) * k
            for w, d in ((.062, .020), (.020, .062)):               # 角上两片，合成 L 形
                o = np.array([a * (w > d) * -.021, 0, b * (d > w) * -.021])
                u, v = np.array([a * .150, top - .03, b * .150]) + o, np.array([a * e, foot, b * e]) + o * 1.1
                m = (u + v) / 2
                leg = chip(w, float(np.linalg.norm(u - v)), d, c * .92, S.PAINT, floor=False)
                q.append(S.place(leg, m, 1.0, 0, math.atan2(-(u[2] - v[2]), u[1] - v[1]) * -1, math.atan2(-(u[0] - v[0]), u[1] - v[1])))
        if i == 0:
            for a in range(4):
                q.append(S.place(S.place(chip(.36, .030, .014, c * .88, S.PAINT, floor=False), (0, .20, -.195)), yaw=a * math.pi / 2))
        parts.append(S.place(S.join(q), (rng.normal(0, .004), 0, rng.normal(0, .004)), 1.0, rng.normal(0, .03) + (.35 if i == n - 1 and rng.random() < .5 else 0)))
    return tidy(S.join(parts), size, 1.02)


def theodolite(size, seed):
    """架着的经纬仪：黄漆木腿叉开踩进土里，仪器调平对着远处，底下吊一只垂球，脚边是仪器箱和花杆。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    head, reach = y * .70, min(x, z) * .455
    feet = np.array([(-.51 * x / 1.2, 0, -.51 * z / 1.2), (0, 0, .51 * z / 1.2), (.51 * x / 1.2, 0, -.51 * z / 1.2)])        # 原碰撞的三个脚窝
    yellow, dark = tone(pick(rng, ("b48a3c", "a8763a", "9c8a56")), rng, .06), tone("3e4644")
    parts = []
    for foot in feet:
        a = math.atan2(foot[2], foot[0])
        d, s = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)])
        top = np.array([0, head - .02, 0]) + d * .065
        knee = top + (foot - top) * .58
        for e in (-1, 1):
            parts.append(rod(top + s * e * .040, knee + s * e * .022, .012, yellow, S.WOOD, 5))
        parts += [rod(top + (foot - top) * .46, top + (foot - top) * .95, .015, yellow * 1.12, S.WOOD, 5), rod(top + (foot - top) * .93, foot, .013, "77756d", S.METAL, 5, True, .3)]
        parts.append(S.place(chip(.055, .05, .07, dark, S.METAL, floor=False), knee, 1.0, -a))
        parts.append(rod(top + (foot - top) * .90 - s * .035, top + (foot - top) * .90 + s * .035, .008, "77756d", S.METAL, 4))
    parts.append(S.place(lathe([(.060, -.03), (.095, -.02), (.095, .008), (.075, .012), (0, .012)], 12, dark, S.METAL, shade=(.7, 1, 1.1, 1.0, .9)), (0, head, 0)))
    for i in range(3):
        a = i / 3 * TAU + .4
        parts.append(rod((math.cos(a) * .055, head + .01, math.sin(a) * .055), (math.cos(a) * .055, head + .05, math.sin(a) * .055), .011, "a89a6c", S.METAL, 6))
    face, pale = rng.uniform(0, TAU), tone(pick(rng, ("b9b5a4", "6d7d74", "a8a08a")), rng, .05)
    inst = [S.place(lathe([(.065, 0), (.070, .012), (.070, .035), (.055, .045), (.055, .075), (0, .075)], 12, pale, S.PAINT, shade=(.7, 1, 1.05, .8, 1, 1.05)), (0, .05, 0))]
    for s in (-1, 1):
        inst.append(box(.055, .15, .024, pale, S.PAINT, (0, .185, s * .050), .008))
    inst.append(S.place(lathe([(0, -.014), (.048, -.012), (.048, .012), (0, .014)], 12, pale * 1.1, S.PAINT, axis="z"), (0, .205, .074)))
    tube = lathe([(.0, -.13), (.020, -.13), (.020, -.075), (.026, -.07), (.028, .06), (.036, .065), (.037, .125), (.030, .125), (.026, .11), (0, .11)], 10, np.stack([dark] * 3 + [pale * .95] * 3 + [dark] * 2 + [tone("6f8a92")] * 2), S.PAINT, axis="x", shade=(.8, 1, 1, 1, 1.05, 1, 1, .8, .5, .9))
    inst.append(S.place(tube, (0, .205, 0), 1.0, 0, 0, rng.uniform(-.08, .12)))
    inst.append(box(.05, .018, .012, tone("8c9a86"), S.GLASS, (0, .272, 0), .004))
    parts.append(S.place(S.join(inst), (0, head, 0), 1.18, face))
    parts.append(rod((0, head - .03, 0), (0, .16, 0), .003, "c9c0a4", S.FABRIC, 3, False))
    parts.append(S.place(lathe([(0, 0), (.022, .055), (.012, .075), (0, .08)], 8, tone("a08a4c"), S.METAL, shade=(.8, 1.1, .9, 1)), (0, .085, 0)))
    a = rng.choice((-math.pi / 2, math.radians(20), math.radians(160)))
    d = np.array([math.cos(a), 0, math.sin(a)])
    case = [box(.30, .17, .20, tone("8b6a3c", rng, .08), S.WOOD, (0, .085, 0), .012), chip(.302, .02, .202, "4c4238", S.METAL, (0, .135, 0), floor=False), box(.09, .02, .02, dark, S.METAL, (0, .185, 0), .005)]
    parts.append(S.place(S.join(case), d * reach * .62, 1.0, rng.uniform(0, 3)))
    a = math.pi / 2 + rng.choice((-.16, .16))                       # 红白花杆贴着一条腿靠在架头上
    d = np.array([math.cos(a), 0, math.sin(a)])
    low, high = d * reach * .98, np.array([0, head + .02, 0]) + d * .10
    high = low + (high - low) * 1.12
    for i in range(6):
        parts.append(rod(low + (high - low) * i / 6, low + (high - low) * (i + 1) / 6, .013, "a5402f" if i % 2 else "c6c0ae", S.PAINT, 6, i in (0, 5)))
    return tidy(grime(S.join(parts), .14, .4), size, 1.03)


def drape(rng, x0, x1, top, drop, color, amp=.03, z=0.0, n=9, m=6, flare=0.0, pattern=None, hem=.02):
    """挂着的一块布（正反两面）：上沿贴着竿，往下打出竖褶，下摆不齐。"""
    u, t = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m))
    a, k = rng.uniform(0, TAU), rng.uniform(1.6, 2.6)
    wave = np.sin(u * TAU * k + a + t * .8)
    X = x0 + (x1 - x0) * (u + (u - .5) * flare * t)
    Y = top - drop * t - .010 * np.sin(u * math.pi) * (1 - t) - hem * t ** 3 * (np.sin(u * TAU * k * .5 + a) + rng.uniform(-.4, .4, u.shape) * (t > .99))
    Z = z + amp * wave * t ** .55 + rng.normal(0, .012) * t
    c = tone(color) if isinstance(color, str) else color
    tint = np.broadcast_to(c, (*u.shape, 3)).copy()
    if pattern is not None:
        tint = pattern(u, t, tint)
    tint = tint * (1.12 + .18 * np.cos(u * TAU * k + a + t * .8) + .08 * (1 - t))[..., None]
    g = np.stack([X, Y, Z], -1)
    return [sheet(g - [0, 0, .004], tint, S.FABRIC, up=(0, 0, -1), angle=75), sheet(g + [0, 0, .004], tint * .92, S.FABRIC, up=(0, 0, 1), angle=75)]


def plaid(a, b):
    def f(u, t, c):
        c[(np.floor(u * 8) % 3 == 0)] = tone(a)
        c[(np.floor(t * 5) % 3 == 1)] = c[(np.floor(t * 5) % 3 == 1)] * .5 + tone(b) * .5
        return c
    return f


def bordered(a):
    def f(u, t, c):
        k = (t > .8) | (t < .12) | (u < .10) | (u > .90)
        c[k] = tone(a)
        return c
    return f


def laundry(rope):
    """晾着的衣裳：竹竿穿过袖子把褂子撑开，旁边是裤子、床单、毛巾，各有各的褶。"""
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = size
        line, post, parts = y * .93, x * .478, []
        for s in (-1, 1):
            c = wood(rng)
            parts.append(rod((s * post, 0, 0), (s * post, line - .10, 0), .030, c, S.WOOD, 6))
            for e in (-1, 1):                                       # 顶上的树杈
                parts.append(rod((s * post, line - .13, 0), (s * post, line + .10, e * .06), .018, c * 1.05, S.WOOD, 5))
                parts.append(rod((s * (post - .02), .30, 0), (s * (post - .02), .004, e * z * .44), .018, c * .9, S.WOOD, 5))
        sag = (lambda u: line - .05 * (1 - (u / post) ** 2)) if rope else (lambda u: line - .012 * (1 - (u / post) ** 2))
        us = np.linspace(-post * (1 if rope else 1.035), post * (1 if rope else 1.035), 9)
        parts += [rod((us[i], sag(us[i]), 0), (us[i + 1], sag(us[i + 1]), 0), .006 if rope else .020, "b9a878" if rope else "a08d56", S.FABRIC if rope else S.BARK, 4 if rope else 7, not rope) for i in range(8)]
        room, u = 2 * post - .34, -post + .17
        want = [pick(rng, ("coat", "sheet", "trousers", "towel", "coat")) for _ in range(9)]
        last = None
        for what in want:
            if what == last:
                what = {"coat": "trousers", "trousers": "towel", "towel": "sheet", "sheet": "coat"}[what]
            wide = {"coat": 1.02, "sheet": 1.10, "trousers": .46, "towel": .36}[what]
            if u + wide > -post + .17 + room:
                continue
            last, h = what, sag(u + wide / 2) + .010
            if what == "coat":                                      # 袖子穿在竿上
                c = tone(pick(rng, ("4d6f8c", "6d7f56", "b0604c", "c9c0a8", "7d93a4", "c79a52", "d6d0c4")), rng, .08)
                mid = u + wide / 2
                parts += drape(rng, mid - .24, mid + .24, h + .012, .60, c, .035, flare=.16)
                for s in (-1, 1):
                    a, b = (mid + s * .22, mid + s * wide / 2)
                    parts += drape(rng, min(a, b), max(a, b), h + .012, .21, c * .96, .020, n=5, m=4, hem=.03)
                parts.append(chip(.018, .50, .006, c * 1.35, S.FABRIC, (mid, h - .30, -.045), floor=False))
            elif what == "trousers":
                c = tone(pick(rng, ("565e68", "8a7452", "4f6a82", "747a5c")), rng, .08)
                parts += drape(rng, u, u + wide, h, .26, c, .018, n=7, m=3, hem=.0)
                for s in (0, 1):
                    parts += drape(rng, u + s * wide * .52, u + wide * (.48 + s * .52), h - .24, .62, c * (.96 if s else 1.0), .024, n=5, m=5, hem=.015)
            elif what == "sheet":
                k = rng.integers(3)
                pat = (plaid("8a4d44", "cfc6b0"), bordered("5b7a8a"), None)[k]
                parts += drape(rng, u, u + wide, h, y * .60, tone(("b9ae96", "bdb49c", "93a0a2")[k], rng, .06), .040, n=15, m=7, pattern=pat, hem=.025)
            else:
                parts += drape(rng, u, u + wide, h, .52, tone(pick(rng, ("a9604c", "7f9a8c", "c0b48c", "7d8fa6")), rng, .08), .016, n=6, m=5, pattern=bordered("c9c2ac"))
            for e in (.12, .88):                                    # 夹子
                parts.append(chip(.018, .06, .034, pick(rng, ("a4483a", "4a6f86", "b39a4c")), S.PAINT, (u + wide * e, h - .012, 0), floor=False))
            u += wide + rng.uniform(.08, .20)
        return tidy(S.join(parts), size, 1.05)
    return make


def forklift(size, seed):
    """老叉车：圆屁股配重、护顶栅、双立柱门架，两根磨亮的货叉上还托着一板水泥袋，漆面磕得露了底。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, k = tone(pick(rng, ("b0852f", "a06a30", "5d7a6a")), rng, .06), tone("33353a")
    w = z * .43
    parts = []
    a = np.linspace(-math.pi / 2, math.pi / 2, 9)                  # 配重：后圆前平
    outline = np.concatenate([np.stack([-x * .38 - np.cos(a) * x * .108, np.sin(a) * w], -1), [[-x * .17, w], [-x * .17, -w]]])
    levels = ((.24, .93, .62), (.30, 1.0, .9), (.72, 1.0, 1.05), (.80, .95, 1.15))
    g = np.stack([np.stack([-x * .28 + (outline[:, 0] + x * .28) * s, np.full(len(outline), h), outline[:, 1] * s], -1) for h, s, _ in levels])
    parts.append(sheet(g, c * np.array([t for *_, t in levels])[:, None, None] * np.ones((1, len(outline), 1)), S.PAINT, away=(-x * .28, .5, 0), angle=40, around=True))
    parts.append(plate(g[-1], c * 1.12, S.PAINT, up=(0, 1, 0)))
    parts.append(box(x * .20, .16, 2 * w * .90, c * 1.02, S.PAINT, (-x * .205, .86, 0), .04))
    parts.append(box(x * .34, .13, 2 * w * .96, k, S.METAL, (x * .035, .36, 0), .02, floor=False))
    parts.append(box(.09, .46, 2 * w * .78, c, S.PAINT, (x * .165, .64, 0), .03))
    parts.append(box(.38, .10, .44, tone("2c2a29"), S.RUBBER, (-x * .115, 1.00, 0), .035))
    parts.append(box(.09, .42, .42, tone("2c2a29"), S.RUBBER, (-x * .185, 1.22, 0), .035, 0, 0, .10))
    parts.append(rod((x * .155, .86, 0), (x * .085, 1.12, 0), .018, "4b4a47", S.METAL, 6))
    parts.append(S.place(ring(.155, .014, .86, tone("26262a"), S.RUBBER, 16, "y"), (x * .080, 1.13, 0), 1.0, 0, 0, .42))
    for i in range(3):
        parts.append(rod((x * .13, .86, .14 + i * .05), (x * .11, 1.03, .14 + i * .05), .008, "77756d", S.METAL, 4))
    roof = y * .965
    for s in (-1, 1):
        parts += [rod((x * .175, .84, s * w * .84), (x * .085, roof, s * w * .80), .026, k, S.METAL, 5), rod((-x * .27, .86, s * w * .84), (-x * .20, roof, s * w * .80), .026, k, S.METAL, 5)]
        parts.append(box(x * .30, .045, .05, k, S.METAL, (-x * .055, roof, s * w * .80), .008, floor=False))
    for u in np.linspace(-.20, .09, 8):
        parts.append(box(.030, .035, w * 1.60, k * 1.15, S.METAL, (u * x, roof, 0), .006, floor=False))
    mast = x * .235
    for s in (-1, 1):
        parts.append(box(.10, y * .90, .055, k * 1.1, S.METAL, (mast, y * .49, s * w * .62), .008))
        parts.append(box(.07, y * .86, .05, tone("5b5a55"), S.METAL, (mast + .01, y * .50, s * w * .50), .006))
        parts.append(rod((mast + .02, .30, s * w * .22), (mast + .02, y * .90, s * w * .22), .016, "6b5a48", S.RUST, 4, False))
        parts.append(box(.055, .38, .095, tone("77736a"), S.METAL, (mast + .115, .24, s * w * .50), .008))
        fork = box(x * .235, .040, .095, tone("9a978c"), S.METAL, (x * .375, .065, s * w * .50), .010)
        parts.append(fork._replace(pos=fork.pos * [1, 1, 1] - np.stack([0 * fork.pos[:, 0], np.clip((fork.pos[:, 0] - x * .36) / (x * .13), 0, 1) * .016 * (fork.pos[:, 1] > .06), 0 * fork.pos[:, 0]], -1)))
        parts.append(S.place(tyre_wheel(.29, .20, 14), (x * .115, .29, s * (z / 2 - .115)), 1.0, 0 if s > 0 else math.pi))
        parts.append(S.place(tyre_wheel(.22, .17, 12), (-x * .345, .22, s * (z / 2 - .105)), 1.0, 0 if s > 0 else math.pi))
    parts.append(box(x * .215, .10, z * .86, wood(rng), S.PLANKS, (x * .388, .145, 0), .010))      # 叉齿上托着一板水泥袋，越靠门架堆得越高
    for h, u, long, spots in ((.29, .388, .58, (-.215, .215)), (.47, .355, .44, (-.205, .205)), (.65, .338, .34, (-.19, .19)), (.82, .325, .26, (0,))):
        parts += bags(rng, [(u * x, h, v * z) for v in spots], (long, .19, .48 if len(spots) > 1 else .62), ("8f8a7c", "9a9484", "857f70"))
    for h in (.12, .52, .93):
        parts.append(box(.075, .07, w * 1.24, k * 1.1, S.METAL, (mast, h * y, 0), .008, floor=False))
    for h in (.20, .44):
        parts.append(box(.045, .075, w * 1.36, tone("4b4a47"), S.METAL, (mast + .085, h, 0), .008, floor=False))
    for i in range(7):
        parts.append(rod((mast + .085, .44, (i / 6 - .5) * w * 1.3), (mast + .085, .78, (i / 6 - .5) * w * 1.3), .012, k, S.METAL, 4, False))
    parts.append(rod((mast + .085, .78, -w * .65), (mast + .085, .78, w * .65), .016, k, S.METAL, 5))
    parts.append(S.place(lathe([(.045, 0), (.05, .02), (.045, .08), (0, .10)], 8, tone("a5502c"), S.GLASS), (-x * .17, roof + .02, 0)))
    for s in (-1, 1):
        parts.append(S.place(lathe([(.03, -.03), (.055, .0), (.055, .03), (0, .03)], 10, tone("a9a690"), S.GLASS, axis="x"), (x * .20, .92, s * w * .66)))
    return tidy(rust(grime(S.join(parts), .40, .45), seed % 40, .40, S.PAINT), size, 1.03)


def signboard(size, seed):
    """路口的旧路牌：搪瓷牌子写着望月，一道箭头，边角磕掉了釉露出锈，两根柱子并在当中，拿扁铁拉着。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    c, white = tone(pick(rng, ("35586e", "3f6350", "4a5d6b")), rng, .05), tone("c4bea9")
    w, h0, h1, f = x * .47, y * .56, y * .955, -z * .10
    parts = []
    for s in (-1, 1):
        parts.append(rod((s * .195, 0, z * .10), (s * .195 + rng.normal(0, .015), y * .985, z * .10), .055, tone("8d8b82", rng, .05), S.METAL, 10))
        parts.append(S.place(lathe([(.060, 0), (.062, .02), (.036, .035), (0, .04)], 10, tone("77756d"), S.METAL), (s * .195, y * .975, z * .10)))
        for h in (h0 + .16, h1 - .16):
            parts.append(box(.16, .05, .05, tone("6d6a62"), S.METAL, (s * .195, h, z * .02), .008, floor=False))
            parts.append(rod((0, h, z * .06), (s * w * .90, h, z * .02), .016, tone("77756d", rng, .05), S.METAL, 5))
    parts.append(S.place(box(.58, .17, z * .92, tone("8a8577", rng, .06), S.CONCRETE, (0, .085, z * .06), .03)))
    for i, (a, b) in enumerate(((.20, .62), (.62, 1.04), (1.04, 1.40))):                              # 两根柱子之间斜拉的扁铁
        parts.append(rod((-.195 if i % 2 else .195, a, z * .10), (.195 if i % 2 else -.195, b, z * .10), .020, tone("7d7a70", rng, .05), S.METAL, 5, False))
    n, m = 13, 7                                                    # 牌面：一角翘起来
    u, v = np.meshgrid(np.linspace(-1, 1, n), np.linspace(0, 1, m))
    corner = rng.choice((-1, 1))
    curl = -.07 * np.clip(u * corner - .55, 0, 1) * np.clip(v - .5, 0, 1) * 4
    g = np.stack([u * w, h0 + v * (h1 - h0), f + curl], -1)
    chipd = np.clip((np.maximum(np.abs(u) - .90, 0) * 8 + np.maximum(np.abs(v - .5) - .42, 0) * 9) * (np.sin(u * 13 + seed) * np.cos(v * 9 + seed * .7) + .35), 0, .9)[..., None]
    tint = c * (1 - chipd) + linear("6b4027") * chipd
    parts += [sheet(g, tint, S.PAINT, up=(0, 0, -1), angle=60), sheet(g + [0, 0, .014], np.broadcast_to(tone("6f6a5e"), g.shape) * .9, S.METAL, up=(0, 0, 1), angle=60)]
    for a, b, d, e in ((0, h0 + .055, 2 * w * .93, .024), (0, h1 - .055, 2 * w * .93, .024), (-w * .93, (h0 + h1) / 2, .024, h1 - h0 - .11), (w * .93, (h0 + h1) / 2, .024, h1 - h0 - .11)):
        parts.append(chip(d, e, .005, white * .95, S.PAINT, (a, b, f - .003 - .05 * (a * corner > 0 and d < .1)), floor=False))
    parts.append(glyphs((-w * .80, h0 + (h1 - h0) * .30, f - .004), (1, 0, 0), (0, 1, 0), (0, 0, -1), (h1 - h0) * .46, "c4bea9", 1.25))
    r = (h1 - h0) * .15                                            # 箭头
    mid = np.array([w * .52, h0 + (h1 - h0) * .54, f - .009])
    parts.append(chip(w * .42, r * .62, .005, white, S.PAINT, mid - [w * .05, 0, 0], floor=False))
    parts.append(plate([mid + [w * .14, r * 1.05, 0], mid + [w * .34, 0, 0], mid + [w * .14, -r * 1.05, 0]], white, S.PAINT, up=(0, 0, -1)))
    for i in range(6):                                             # 底下一行小字，看不清了
        parts.append(chip(w * .13, .040, .004, white * rng.uniform(.6, .9), S.PAINT, (-w * .68 + i * w * .20, h0 + (h1 - h0) * .17, f - .004), floor=False))
    for _ in range(int(rng.integers(3, 6))):                        # 弹孔
        a, b = rng.uniform(-.75, .75) * w, rng.uniform(h0 + .1, h1 - .1)
        for k, d, e in ((.045, "8a5a3a", .010), (.017, "1d1a18", .013)):
            parts.append(plate([(a + math.cos(-t) * k * rng.uniform(.8, 1.2), b + math.sin(-t) * k * rng.uniform(.8, 1.2), f - e) for t in np.arange(8) / 8 * TAU], d, S.RUST, up=(0, 0, -1)))
    q = rust(S.join(parts), seed % 40, .32, S.PAINT)
    return tidy(grime(q, .30, .4), size, 1.03)


def hoop(size, seed):
    """空地上的篮球架：方管立柱朝前探出一截，木篮板漆掉得斑驳，网断了几股，底座压着水泥配重和沙袋。"""
    from moonwatch_art4_kinds import paint, sack
    rng = np.random.default_rng(seed)
    x, y, z = size
    c = tone(pick(rng, ("45606e", "8a4f38", "4d6652")), rng, .05)
    face, low, high = -z * .02, y * .690, y * .985
    parts = [box(.13, y * .80, .13, c, S.PAINT, (0, y * .40, z * .34), .012)]
    parts += [board((0, y * .79, z * .34), (0, y * .85, face + .06), .10, .10, c, S.PAINT), board((0, y * .56, z * .34), (0, y * .74, face + .08), .06, .06, c * .92, S.PAINT)]
    for s in (-1, 1):
        parts.append(rod((0, y * .83, face + .10), (s * x * .33, low + .14, face + .035), .018, c, S.METAL, 5))
        parts.append(rod((0, y * .83, face + .10), (s * x * .33, high - .10, face + .035), .018, c, S.METAL, 5))
        parts.append(box(.07, .09, z * .97, c * .9, S.PAINT, (s * .455, .045, 0), .010))
        parts.append(box(.98, .09, .07, c * .85, S.PAINT, (0, .045, s * (z / 2 - .05)), .010))
        parts.append(rod((s * .24, .57, z * .26), (0, y * .33, z * .34), .020, c * .9, S.METAL, 5))
    parts.append(box(.60, .52, .63, tone("8d897d", rng, .06), S.CONCRETE, (0, .32, z * .13), .035))   # 压着一块水泥配重
    n, wide = 6, x * .97
    for i in range(n):                                              # 一条条木板拼的篮板
        h = (high - low) / n
        k = tone(pick(rng, ("b5ae98", "a9a28c", "bcb59f")), rng, .06)
        parts.append(box(wide - rng.uniform(0, .015), h * .955, .032, k, S.PLANKS, (0, low + (i + .5) * h, face), .006, floor=False))
    red = tone("8f4132", rng, .06)
    for a, b, d, e in ((0, high - .030, wide, .042), (0, low + .030, wide, .042), (-wide / 2 + .022, (low + high) / 2, .042, high - low), (wide / 2 - .022, (low + high) / 2, .042, high - low)):
        parts.append(chip(d, e, .006, red * rng.uniform(.85, 1.1), S.PAINT, (a, b, face - .018), floor=False))
    bx, by = .27, low + .30
    for a, b, d, e in ((0, by + .19, 2 * bx, .034), (0, by - .19, 2 * bx, .034), (-bx, by, .034, .41), (bx, by, .034, .41)):
        parts.append(chip(d, e, .006, red, S.PAINT, (a, b, face - .018), floor=False))
    r, at = .205, np.array([0, low + .13, face - .27])
    parts.append(S.place(ring(r, .010, .90, tone("a5502c"), S.RUST, 18, "y"), at))
    parts.append(box(.16, .10, .06, tone("a5502c"), S.RUST, (0, at[1] - .02, face - .045), .010, floor=False))
    for s in (-1, 1):
        parts.append(rod((s * .06, at[1] - .06, face - .06), (s * .10, at[1] - .005, at[2] + .16), .008, "a5502c", S.RUST, 4, False))
    m = 10                                                          # 网：交叉的绳，有几股断了
    rows = ((r * .98, 0), (r * .86, -.12), (r * .66, -.24), (r * .60, -.36))
    gone = rng.random(m) < .28
    for j in range(3):
        for i in range(m):
            for e in (-.5, .5):
                if gone[i] and j > 0:
                    continue
                a0, a1 = (i + (j % 2) * .5) / m * TAU, (i + (j % 2) * .5 + e) / m * TAU
                (r0, h0), (r1, h1) = rows[j], rows[j + 1]
                parts.append(rod(at + [math.cos(a0) * r0, h0, math.sin(a0) * r0], at + [math.cos(a1) * r1, h1, math.sin(a1) * r1], .006, "b9b39c", S.FABRIC, 3, False))
    for u, v, t in ((-.25, -.34, .1), (.24, -.35, -.1), (0, -.33, .05)):                               # 前头再压几只沙袋
        q = paint(sack(int(rng.integers(8))), pick(rng, ("9b8a62", "8b7c58", "a5946c")), .08, rng)
        parts.append(S.place(q, (u, .15 if u else .27, v * z), (.46, .17, .26), t))
    return tidy(rust(grime(S.join(parts), .40, .45), seed % 40, .34, S.PAINT), size, 1.04)


BUILD = {
    "牛车": ox_cart, "板车": flat_cart, "三轮车": trike, "打谷机": thresher, "扬谷风车": winnower, "稻草人": scarecrow, "晒谷竹席卷": mat_roll,
    "洗衣石": washstone, "青瓦垛": tiles, "砖垛": bricks, "钎杆捆": drill_steels, "钢模板垛": formwork, "铁皮营区围挡": hoarding, "训练障碍墙": drill_wall,
    "塑料凳一摞": stools, "测绘三角架": theodolite, "晾衣竿": laundry(False), "晾衣绳架": laundry(True), "叉车": forklift, "旧路牌": signboard, "篮球架": hoop,
}
SIZES = {
    "牛车": (4, 1.6, 1.6), "板车": (3, 1, 1.4), "三轮车": (2.5, 1.4, 1.2), "打谷机": (2, 1.5, 1.5), "扬谷风车": (2, 1.8, 1), "稻草人": (.6, 2, .6), "晒谷竹席卷": (2, .6, .6),
    "洗衣石": (2, .6, 1), "青瓦垛": (2, 1.1, 1.25), "砖垛": (2, 1.2, 1), "钎杆捆": (3, .5, .6), "钢模板垛": (3, 1.8, 1.5), "铁皮营区围挡": (4, 2, .3), "训练障碍墙": (4, 2, .4),
    "塑料凳一摞": (.6, 1, .6), "测绘三角架": (1.2, 1.6, 1.2), "晾衣竿": (4, 2, .3), "晾衣绳架": (3, 2, .4), "叉车": (2.8, 2.1, 1.2), "旧路牌": (3, 2.6, .3), "篮球架": (1.5, 3.2, 1),
}
