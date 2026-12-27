"""二十八件生活摆件重做：out/mesh/<材质>_<岛>_life_<号>.bytes（wood/paint/cloth/brass/fruit/stone/soil/log/glow）。

旧件是 tools/sky_island_life_models.py 拿方块和八棱柱拼的：陶罐十条边、布是平板、包心菜像折纸。
位置、朝向、缩放、外形尺寸都照旧（碰撞就是旧模型的表面），只把每一件做成该有的样子。
旧网格里的零件由 lifeparts.claimed 认出来，carpentry.py 跳过它们。
在 carpentry、masonry、airship、facade、produce 之后跑。用法：python -X utf8 life.py [款式或号…]
"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import geo  # noqa: E402
import lifeparts  # noqa: E402
import produce  # noqa: E402
from lifekit import AMBER, CANVAS, COPPER, CORAL, DEEP, GOLD, INK, IRON, IVORY, LINEN, PALE, STEEL, TAU, TEAL, X, Y, Z, Set, bush, carrot, crate, jug, leaf, log, mix, mug, pennant, planted, pot, sack, soil, spine, unit, wheel  # noqa: E402

DARK, WOOD, LIGHT = "Sky_WoodDark", "Sky_Wood", "Sky_WoodLight"
BARE = np.array([.34, .22, .11])                             # 漆磨掉以后露出的木头
cloth = lambda c, k=1.0: np.asarray(c, float) / CANVAS * k


# ================================================================ 菜摊
def stall(s):
    for x in (-2.35, 2.35):
        for z, top in ((-.95, 3.27), (.85, 3.56)):
            s.plank((x, .12, z), (.48, .24, .48), DARK)
            s.rod([(x, .2, z), (x, top, z)], (.13, .112), WOOD, 9, bow=.02)
            s.lash((x, top - .16, z), Y, .115, 3, .028)
        s.rod([(x, 2.7, -.95), (x, 3.45, .85)], .075, LIGHT, 8)
        s.lash((x, 2.72, -.95), Y, .125, 3, .028)
    for z, y in ((-1.38, 3.24), (.24, 3.84), (1.14, 3.46)):
        s.rod([(-2.75, y, z), (2.75, y, z)], .07, LIGHT, 8, bow=.02)
    # 雨棚：七条布缝成一张，杆子之间坠下去，前沿一排圆角垂边。往后收着，镜头看得见台上的货
    front, ridge, back = -.74, .24, 1.25
    for i in range(7):
        base = PALE if i % 2 == 0 else IVORY
        v, u = np.meshgrid(np.r_[np.linspace(front, ridge, 15), np.linspace(ridge, back, 11)[1:]], np.linspace(0, 1, 9), indexing="ij")
        slack = np.where(v < ridge, np.sin(np.pi * np.clip((v - front) / (ridge - front), 0, 1)) * .075, np.sin(np.pi * np.clip((v - ridge) / (1.14 - ridge), 0, 1)) * .06)
        y = np.interp(v, [front, ridge, back], [3.66, 3.98, 3.53]) - slack - .030 * np.sin(np.pi * u) - .012 * np.cos(u * 9 + i * 2 + v * 2.4)
        seam = np.where((u < .04) | (u > .96), .78, 1.0)
        s.sheet(np.stack([-2.8 + (i + u) * .8, y, v], -1), cloth(base, 1.0) * (seam * (1 - .10 * np.clip((v - front) / 2, 0, 1)))[..., None], .022, ao=.88 + .12 * seam, up=Y)
        w, u = np.meshgrid(np.linspace(0, 1, 6), np.linspace(0, 1, 13), indexing="ij")
        low = .17 + .150 * np.sqrt(np.clip(1 - (2 * u - 1) ** 2, 0, 1))
        top = 3.66 - .030 * np.sin(np.pi * u) - .012 * np.cos(u * 9 + i * 2 + front * 2.4)
        p = np.stack([-2.8 + (i + u) * .8, top - w * low, front - .010 - .030 * np.sin(u * 5 + i * 1.7) * w - .03 * w], -1)
        s.sheet(p, cloth(base, .93) * np.where(w > .84, .60, 1.0)[..., None], .020, up=-Z)
    s.rod([(-2.72, 3.585, front + .03), (2.72, 3.585, front + .03)], .045, LIGHT, 8, bow=.02)
    for x in (-2.35, 2.35):                                  # 篷布的牵绳拉到前横杆上
        s.cord([(x, 3.60, front + .02), (x, 3.44, -1.05), (x, 3.27, -1.36)], .020)
        s.lash((x * .985, 3.24, -1.38), X, .066, 3, .020)
    for x, kind in ((-1.55, 0), (-.62, 1), (.55, 0), (1.42, 1)):     # 前横杆上挂的蒜辫和干椒
        braid(s, (x, 3.17, -1.38), kind)
    # 台子
    s.plank((0, .17, -.1), (4.7, .22, 1.55), DARK, split=True)
    for i in range(6):
        s.plank((-1.975 + i * .79, .82, -.86), (.75, 1.1, .15), WOOD if i % 3 else LIGHT, split=True)
    s.plank((0, 1.42, -.1), (4.95, .22, 1.82), LIGHT, split=True)
    s.plank((0, 1.27, -.955), (4.86, .13, .05), WOOD)
    for x in (-1.55, 0, 1.55):
        crate(s, x, 1.54, -.12, 1.36, .30, 1.12)
    for i, at in enumerate(((-.42, -.24), (.02, -.26), (.44, -.22), (-.38, .20), (.06, .22), (.45, .24))):
        s.crop(produce.cabbage, at, s.rng.uniform(.195, .220), at=(-1.55, 1.66, -.12))
    s.crop(produce.cabbage, (.05, -.02), .20, at=(-1.55, 1.92, -.12))
    for i in range(12):                                      # 胡萝卜一把把码着，缨子朝后
        layer, k = divmod(i, 7)
        carrot(s, -.44 + k * .150 + layer * .075, 1.735 + layer * .115, .10 + s.rng.normal(0, .02), .86, whole=1.5708 + s.rng.normal(0, .10))
    r = .128
    for layer, (cols, rows) in enumerate(((5, 4), (4, 3))):
        for i in range(cols):
            for j in range(rows):
                if layer and s.rng.random() < .22:
                    continue
                s.crop(produce.apple, ((i - (cols - 1) / 2) * r * 1.92 + s.rng.normal(0, .008), r * (.92 + layer * 1.45), (j - (rows - 1) / 2) * r * 1.92, .82 + .18 * layer), r * s.rng.uniform(.92, 1.03), 0 if (i + j) % 5 else 1, at=(1.55, 1.66, -.12))
    # 价牌：两根绳挂在台沿上，三道粉笔
    s.plank((-.35, .93, -.985), (1.12, .50, .055), kind="paint", tint=DEEP, worn=BARE)
    for x in (-.80, .10):
        s.cord([(x, 1.16, -1.012), (x, 1.36, -.99)], .016)
    carrot_icon(s, (-.46, .96, -1.020), .20)
    s.disc("fruit", (-.02, .98, -1.016), .105, lambda q, a: mix((.52, .055, .030), (.85, .30, .06), np.clip(np.cos(a - 1) * q, 0, 1)), axis=-Z, rings=5, sides=22, uv=False)
    s.plank((-.005, 1.105, -1.020), (.018, .055, .010), kind="fruit", tint=(.10, .05, .02), warp=.0)
    for x, wide in ((-.46, .30), (-.02, .20)):               # 粉笔划的两道价码
        s.plank((x, .775, -1.016), (wide, .022, .008), kind="fruit", tint=IVORY, warp=.003)
    sack(s, -2.92, 0, -.45, .75)
    # 吊秤：弹簧表盘、三根链子、铜盘里称着三只苹果
    s.tube("brass", [(2.36, 3.10, -.95), (2.36, 3.13, -1.25), (2.36, 3.10, -1.55)], .036, GOLD * .9, 8)
    s.cord([(2.36, 3.08, -1.5), (2.36, 2.86, -1.5)], .018)
    s.lathe("brass", (2.36, 2.72, -1.55), [(0, .02), (0, .165), (.02, .175), (.10, .175), (.12, .165), (.12, .02)], GOLD, 24, axis=Z)
    s.disc("fruit", (2.36, 2.72, -1.553), .145, lambda q, a: mix(IVORY, INK, ((np.abs(np.sin(a * 6)) < .28) & (q > .70)) * .8), axis=-Z, rings=5, sides=24, uv=False)
    s.tube("brass", [(2.36, 2.72, -1.566), (2.42, 2.82, -1.566)], .011, CORAL * 1.5, 5)
    for a in (.5, 2.6, 4.7):
        s.tube("brass", [(2.36, 2.57, -1.5), (2.36 + .39 * np.cos(a), 2.31, -1.5 + .39 * np.sin(a))], .010, IRON * 2, 5, ends=False)
    s.lathe("brass", (2.36, 2.19, -1.5), [(0, .02), (0, .20), (.035, .33), (.10, .405), (.125, .425), (.135, .415), (.110, .390), (.045, .31), (.018, .18), (.018, .01)], GOLD, 30)
    for a, k in ((.4, .125), (2.4, .118), (4.5, .122)):
        s.crop(produce.apple, (.15 * np.cos(a), .12, .15 * np.sin(a), 1.0), k, 0, at=(2.36, 2.21, -1.5))


def braid(s, at, kind):
    """吊着的一串：0 是蒜辫（白蒜头两边错着编），1 是干辣椒。"""
    at = np.asarray(at, float)
    s.cord([at + Y * .08, at - Y * .02, at - Y * .52], .014)
    if kind == 0:
        for i in range(9):
            a = i * 2.4
            q = at + [.048 * np.cos(a), -.10 - i * .048, .048 * np.sin(a) - .01]
            s.lathe("fruit", q, [(-.040, .004), (-.036, .030), (-.012, .050), (.014, .044), (.036, .018), (.060, .006)], np.array([.80, .72, .60]) * s.rng.uniform(.9, 1.04), 12, wave=lambda h, t: 1 + .06 * np.cos(t * 6), fine=3)
    else:
        for i in range(20):
            a = i * 2.4
            d = np.array([np.cos(a), 0, np.sin(a)])
            q = at - Y * (.05 + i * .021)
            s.tube("fruit", [q, q + d * .055 - Y * .035, q + d * .075 - Y * .115, q + d * .055 - Y * .165], [.008, .016, .014, .003], np.array([.40, .030, .015]) * s.rng.uniform(.7, 1.25), 6, .04)


def spin_axes(x=0.0, y=0.0, z=0.0):
    """小角度歪着放的三个轴（行）。"""
    rx = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    rz = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return (ry @ rx @ rz).T


# ================================================================ 手推车
def bedroll(s, a, b, r, tint, stripe=IVORY, straps=(.2, .8)):
    """铺盖卷：两头看得见一层层卷进去，中间两道皮带。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d, length = unit(b - a), np.linalg.norm(b - a)
    side = unit(np.cross(d, Y))
    up = np.cross(side, d)
    h, c = np.meshgrid(np.linspace(0, 1, 17), np.arange(27) / 26 * TAU, indexing="ij")
    pinch = 1 - .10 * sum(np.exp(-((h - k) / .035) ** 2) for k in straps)
    far = r * pinch * (1 + .025 * np.sin(c * 5 + h * 4) * (1 - pinch + .5)) * (1 - .06 * (np.abs(h - .5) > .48))
    y = np.sin(c) * far
    y = np.maximum(y, -.88 * r)
    p = a + d * (h * length)[..., None] + side * (np.cos(c) * far)[..., None] + up * y[..., None]
    band = (np.abs(h - .07) < .035) | (np.abs(h - .93) < .035)
    s.face("cloth", p, np.where(band[..., None], cloth(stripe), cloth(tint)), np.stack([h * length, c * r], -1), np.clip(.62 + .38 * np.sin(c) + .1, .45, 1), out=side * np.cos(c)[..., None] + up * np.sin(c)[..., None], wrap=True)
    for middle, look in ((a, -d), (b, d)):                   # 卷芯：一条螺线凸起来
        q, c = np.meshgrid(np.linspace(.02, 1, 15), np.arange(27) / 26 * TAU, indexing="ij")
        turn = (q * 4 + c / TAU) % 1
        ring = side * (np.cos(c) * q * r * .95)[..., None] + up * np.maximum(np.sin(c) * q * r * .95, -.88 * r)[..., None]
        s.face("cloth", middle + ring + look * (.028 * np.sin(np.pi * turn) + .012)[..., None], cloth(tint) * (.62 + .45 * np.sin(np.pi * turn))[..., None], np.stack([q * r, c * r], -1), .6 + .4 * np.sin(np.pi * turn), out=look, wrap=True)
    for k in straps:
        at = a + d * length * k
        s.tube("fruit", [at + (side * np.cos(t) + up * np.maximum(np.sin(t), -.90)) * r * .93 for t in np.arange(22) / 22 * TAU], .040, (.20, .095, .040), 6, .08, loop=True, flat=.45, up=None)
        s.plank(at + up * r * .97 + side * r * .10, (.09, .03, .085), kind="brass", tint=GOLD, axes=np.stack([side, up, d]), warp=.001)


def cart(s):
    for x in (-1.48, 1.48):
        wheel(s, (x, .72, .25), .72, .15)
    s.rod([(-1.62, .72, .25), (1.62, .72, .25)], .10, DARK, 10)
    for i in range(5):
        s.plank(((i - 2) * .51, 1.02, .15), (.495, .17, 2.5), LIGHT)
    for z in (-.80, 1.08):
        s.plank((0, .90, z), (2.35, .11, .17), DARK)
    for k in (-1, 1):
        for z in (-1.06, 1.34):
            s.rod([(k * 1.24, .96, z), (k * 1.24, 1.93, z)], (.09, .080), WOOD, 8)
            s.stud((k * 1.24, 1.915, z), Y, .085, IRON * 1.6)
        for y in (1.32, 1.72):
            s.plank((k * 1.25, y, .15), (.12, .23, 2.5), WOOD)
            for z in (-1.02, 1.28):
                s.stud((k * 1.315, y, z), X * k, .032, IRON * 1.8)
        s.rod([(k * .96, .98, -.45), (k * .96, 1.04, -1.4), (k * .96, 1.10, -2.80)], (.095, .085, .075), WOOD, 9)
        s.tube("fruit", [(k * .96, 1.094, -2.42), (k * .96, 1.10, -2.80), (k * .96, 1.102, -2.86)], [.094, .100, .080], (.17, .080, .035), 12, .09)
        for z in (-2.44, -2.60, -2.76):
            s.tube("wood", [(k * .96 + .100 * np.cos(t), 1.097 + .100 * np.sin(t), z) for t in np.arange(14) / 14 * TAU], .014, (.9, .8, .6), 5, .06, loop=True)
        s.rod([(k * .96, .06, -1.52), (k * .96, 1.00, -1.30)], (.065, .075), DARK, 8)
        s.plank((k * .96, .06, -1.51), (.25, .12, .38), DARK)
    for y in (1.32, 1.72):
        s.plank((0, y, 1.33), (2.46, .23, .12), LIGHT)
    crate(s, -.52, 1.13, .25, 1.1, .70, 1.6)
    sack(s, -.52, 1.74, .46, .83)
    for i, (x, z) in enumerate(((-.74, -.24), (-.36, -.22), (-.60, .02))):      # 箱子前半截露出两棵菜
        s.crop(produce.cabbage, (0, 0), .21, at=(x, 1.52, z))
    jug(s, .67, 1.12, .58, 1.12, (.46, .165, .075), IVORY, turn=.7, cover=LINEN)
    bedroll(s, (.54, 1.375, -1.02), (.54, 1.375, .02), .285, PALE)
    s.cord([(-1.24, 1.42, .35), (-1.12, 1.72, .35), (-1.02, 1.90, .36), (-.88, 2.30, .38), (-.62, 2.54, .42), (-.34, 2.50, .43), (-.05, 2.10, .40), (.30, 1.98, .38), (.70, 1.98, .50), (1.05, 1.80, .40), (1.24, 1.42, .35)], .034)


# ================================================================ 帐篷
def tent(s):
    s.plank((0, .045, .03), (3.9, .09, 3.25), DARK, split=True)
    slope = np.array([(0, 3.05), (.70, 2.16), (1.41, 1.02), (2.06, .12)])
    along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(slope, axis=0), axis=1))]
    for k in (-1, 1):
        u, v = np.meshgrid(np.linspace(0, 1, 23), np.linspace(-1, 1, 31), indexing="ij")
        x, y = (np.interp(u * along[-1], along, slope[:, i]) for i in (0, 1))
        belly = .10 * np.sin(np.pi * u) * (1 - v ** 2) + .030 * np.sin(np.pi * u) * np.cos(v * 15) * np.abs(v) ** .5 + .018 * s.noise.at(u * 5 + 20 * (k > 0), v * 4)
        p = np.stack([k * (x - belly * .82), y - belly * .55, v * 1.68], -1)
        tape = (np.abs(np.abs(v) - .345) < .018) | (u < .05)
        color = np.where(tape[..., None], cloth(IVORY, .85), cloth(TEAL, 1.55 if k < 0 else 1.40) * (1 + .10 * s.noise.at(u * 3 + 9, v * 3 + 5 * k))[..., None])
        color = np.where((u > .93)[..., None], cloth(DEEP, 1.5), color)
        s.sheet(p, color, .030, ao=np.clip(1 - 1.6 * belly, .6, 1) * np.clip(.55 + .6 * (1 - u) + .25, 0, 1), up=np.array([k * .8, .55, 0]))
        for z in (-1.70, 1.69):
            s.cord([(k * x, y + .02, z) for x, y in [(0, 3.06), (.70, 2.17), (1.41, 1.03), (2.06, .14)]], .028)
        s.rod([(k * 1.94, .10, -1.56), (k * -.07, 3.24, -1.56)], (.068, .058), WOOD, 9)
        for z in (-1.6, 1.6):
            end = np.array([k * 2.78, .14, z * 1.35])
            s.cord([(k * 1.07, 1.56, z), (k * 1.90, .80, z * 1.17), tuple(end)], .024)
            s.rod([end + [-k * .05, -.12, 0], end + [k * .06, .22, .02 * np.sign(z)]], (.030, .050), DARK, 7)
            s.puff("cloth", (k * 1.05, 1.575, z * 1.0), (.10, .10, .03), cloth(IVORY, .8), (.5, .6), rows=7, cols=12)
    s.lash((0, 3.10, -1.60), Z, .10, 3, .030)
    s.rod([(0, 3.12, -1.91), (0, 3.12, 1.83)], .067, LIGHT, 9)
    # 后墙
    u, v = np.meshgrid(np.linspace(0, 1, 13), np.linspace(-1, 1, 17), indexing="ij")
    half = np.interp(u * along[-1], along, slope[:, 0])
    s.sheet(np.stack([v * np.maximum(half, .02) * .98, np.interp(u * along[-1], along, slope[:, 1]) - .02, 1.64 + .03 * np.sin(v * 7) * np.sin(np.pi * u)], -1), cloth(DEEP, 1.6), .024, ao=.75, up=Z)
    # 门帘：从顶上垂下来，拢到腰间扎住，下摆散开
    level = np.array([3.02, 2.40, 1.90, 1.45, 1.18, 1.00, .84, .60, .14])
    outer = np.array([.02, .50, .87, 1.14, 1.30, 1.42, 1.51, 1.66, 1.97])
    inner = np.array([.00, .30, .56, .82, 1.00, 1.09, 1.10, 1.06, 1.08])
    for k in (-1, 1):
        w, q = np.meshgrid(np.linspace(0, len(level) - 1, 33), np.linspace(0, 1, 19), indexing="ij")
        a, b, y = (np.interp(w, np.arange(len(level)), t) for t in (inner, outer, level))
        tight = np.exp(-((y - 1.0) / .28) ** 2)
        fold = np.cos(q * TAU * 4 + .5 * np.sin(y * 3))
        p = np.stack([k * (a + (b - a) * q), y, -1.735 - .050 * fold * np.clip((3.0 - y) / 1.2, 0, 1) - .05 * tight - .03 * np.sin(np.pi * q)], -1)
        edge = (q < .06) | (y < .20)
        s.sheet(p, np.where(edge[..., None], cloth(CORAL, .9), cloth(IVORY, .92) * (.93 + .10 * fold)[..., None]), .020, ao=np.clip(.86 + .16 * fold - .12 * tight, .5, 1), up=-Z)
        s.puff("cloth", (k * 1.255, 1.005, -1.80), (.225, .055, .085), cloth(CORAL), (.6, .8), tilt=(0, k * -.22), rows=9, cols=18)
        for j, t in enumerate((-1, 1)):                      # 蝴蝶结的两只耳朵和飘带
            s.puff("cloth", (k * 1.22 + t * .085, 1.03, -1.895), (.085, .050, .030), cloth(CORAL, 1.1), tilt=(0, t * .45), rows=7, cols=12)
            s.sheet(np.stack([np.stack([k * 1.22 + t * (.02 + .10 * u) + e * .028, .99 - .24 * u, -1.895 - .02 * np.sin(u * 5)], -1) for e in (-1, 1) for u in [np.linspace(0, 1, 7)]], 1), cloth(CORAL), .010, up=-Z)
    # 里头：褥子、翻开一角的毯子、枕头、铺盖卷
    s.puff("cloth", (-.24, .20, .06), (.56, .115, 1.135), cloth(IVORY, .75), (.35, .30), rows=9, cols=40)
    u, v = np.meshgrid(np.linspace(-1, 1, 19), np.linspace(0, 1, 21), indexing="ij")
    drop = np.clip((np.abs(u) - .86) / .14, 0, 1)
    p = np.stack([-.24 + u * .615, .335 - .13 * drop ** 1.5 + .012 * np.cos(u * 6 + v * 8) + .035 * np.clip((.07 - v) / .07, 0, 1), -.30 + v * 1.36], -1)
    s.sheet(p, np.where((np.abs(v - .10) < .035)[..., None] | (np.abs(v - .20) < .015)[..., None], cloth(IVORY), cloth(CORAL, .95)), .030, up=Y)
    s.puff("cloth", (-.24, .385, -.70), (.45, .125, .25), cloth(IVORY, 1.05), (.75, .55), yaw=.10, tilt=(.12, 0), bump=.05)
    bedroll(s, (-.80, .56, .95), (.32, .56, .95), .20, CORAL)
    # 背包：鼓鼓的身子、皮盖、两条带、侧袋
    yaw = -.15
    at = np.array([2.06, 0, -.84])
    t = np.array([[np.cos(yaw), 0, -np.sin(yaw)], [0, 1, 0], [np.sin(yaw), 0, np.cos(yaw)]])
    put = lambda q: at + np.asarray(q, float) @ t
    s.puff("cloth", put((0, .44, 0)), (.30, .44, .235), cloth(CORAL, .95), (.62, .55), yaw=yaw, rows=15, cols=30, bump=.03)
    s.puff("fruit", put((0, .845, -.035)), (.305, .105, .265), (.24, .115, .045), (.60, .55), yaw=yaw, rows=9, cols=28)
    s.puff("cloth", put((0, .30, -.235)), (.19, .165, .075), cloth(CORAL, .80), (.55, .5), yaw=yaw, rows=9, cols=20)
    for x in (-.15, .15):
        s.tube("fruit", [put((x, .90, -.26)), put((x, .72, -.315)), put((x, .50, -.330)), put((x, .16, -.27))], .036, (.17, .078, .032), 6, .08, flat=.4, up=t[2] * -1)
        s.plank(put((x, .62, -.345)), (.085, .070, .022), kind="brass", tint=GOLD, yaw=yaw, warp=.001)
    bedroll(s, put((-.30, 1.02, .02)), put((.30, 1.02, .02)), .105, PALE)
    mug(s, 1.27, .045, -1.25, 1.05, PALE, turn=-.6)


# ================================================================ 工作台
def bench(s):
    for x in (-1.38, 1.38):
        for z in (-.58, .65):
            s.plank((x, .76, z), (.24, 1.52, .27), WOOD)
        s.rod([(x, .27, -.58), (x, 1.40, .65)], .07, LIGHT, 8)
        s.plank((x, 2.29, .81), (.18, 1.87, .2), DARK)
    for i in range(4):
        s.plank((0, 1.58, -.60 + i * .43), (3.64, .20, .42), LIGHT)
    s.plank((0, .40, .05), (2.95, .15, 1.22), DARK, split=True)
    s.plank((0, 1.40, -.70), (2.60, .17, .10), WOOD)
    for y in (1.98, 2.48, 2.98):
        s.plank((0, y, .83), (3.48, .46, .13), LIGHT)
        for x in (-1.38, 1.38):
            s.stud((x, y, .705), -Z, .036, IRON * 1.8)
    for x, y in ((-1.04, 2.83), (-.42, 2.81), (.89, 2.86), (.34, 2.80)):
        s.tube("brass", [(x, y, .78), (x, y - .01, .60), (x, y + .05, .555)], .026, GOLD, 7, .05)
    # 锤子
    s.tube("wood", [(-1.17, 1.93, .60), (-1.10, 2.28, .60), (-1.00, 2.74, .60)], [.052, .044, .040], carpentry.TONE[LIGHT], 9, .10)
    s.tube("brass", [(-1.29, 2.71, .60), (-1.17, 2.68, .60), (-1.13, 2.67, .60), (-1.02, 2.645, .60), (-.94, 2.625, .60), (-.77, 2.545, .60)], [.105, .108, .078, .088, .080, .022], STEEL * .62, 12, .035)
    # 手锯：锯身一排尖齿，弯木柄
    c = np.linspace(0, 1, 37)
    top = np.stack([-.68 + 1.00 * c, 2.78 - .11 * c, np.full(37, .60)], -1)
    low = np.stack([-.69 + .89 * c, 2.57 - .11 * c - np.where(np.arange(37) % 2 == 1, .050, 0), np.full(37, .60)], -1)
    s.sheet(np.stack([top, (top + low) / 2, low], 0), STEEL * (.82 + .15 * np.sin(c * 40))[None, :, None], .022, kind="brass", up=-Z)
    s.tube("wood", [(.17, 2.70, .60), (.33, 2.74, .60), (.44, 2.66, .60), (.42, 2.50, .60), (.30, 2.42, .60), (.18, 2.45, .60), (.25, 2.57, .60)], .046, carpentry.TONE[WOOD], 10, .05, loop=True, flat=.8)
    for x, y in ((.13, 2.64), (.13, 2.55)):
        s.stud((x, y, .586), -Z, .026)
    # 钳子
    for k in (-1, 1):
        s.tube("brass", [(.89 + k * .115, 2.42, .60), (.89 + k * .045, 2.53, .60), (.89 - k * .075, 2.68, .60), (.89 - k * .070, 2.76, .60), (.89 - k * .012, 2.84, .60)], [.034, .042, .044, .036, .020], STEEL * .55, 8, .04)
        s.tube("fruit", [(.89 + k * .105, 2.45, .60), (.89 + k * .165, 2.32, .60), (.89 + k * .150, 2.18, .60)], [.040, .050, .046], CORAL, 10, .05)
    s.lathe("brass", (.89, 2.555, .60), [(0, .062), (.045, .058), (.060, .035), (.062, .004)], GOLD, 14, axis=-Z)
    # 台钳：转盘底座、钳身、两块钢口、丝杠和摇把
    at = np.array([1.13, 1.68, -.50])
    s.lathe("fruit", at, [(0, .02), (0, .285), (.03, .295), (.07, .285), (.085, .215), (.14, .200), (.17, .215)], DEEP, 28)
    for a in (.8, 2.4, 3.9, 5.5):
        s.stud(at + [.245 * np.cos(a), .075, .245 * np.sin(a)], Y, .032, IRON * 2)
    s.puff("fruit", at + [0, .27, .05], (.255, .125, .30), TEAL, (.32, .32), rows=11, cols=28)
    for z, size in ((.17, .17), (-.36, .12)):
        s.puff("fruit", at + [0, .385, z], (.315, .185, size), TEAL if z > 0 else DEEP * 1.6, (.30, .30), rows=11, cols=28)
        s.plank(at + [0, .545, z + (-.12 if z > 0 else .10)], (.62, .13, .055), kind="brass", tint=STEEL * .8, warp=.001)
    s.plank(at + [0, .27, -.30], (.20, .13, .42), kind="brass", tint=STEEL * .6, warp=.001)
    s.lathe("brass", at + [0, .27, -.45], [(0, .055), (.20, .055), (.21, .085), (.31, .085), (.32, .05), (.33, .005)], STEEL * .55, 16, axis=-Z)
    s.tube("brass", [at + [-.11, .49, -.73], at + [.11, .05, -.73]], .026, STEEL * .8, 8, .1)
    for q in ((-.12, .51, -.73), (.12, .03, -.73)):
        s.puff("brass", at + q, (.050, .050, .050), GOLD, rows=8, cols=12)
    # 台面上：刨了一半的板、卷卷的刨花、铅笔、漆罐和刷子、茶缸
    s.plank((-.50, 1.715, -.37), (1.14, .070, .44), WOOD, yaw=.16)
    for i in range(6):
        curl(s, (-.72 + .24 * i + s.rng.normal(0, .05), 1.70 + (.05 if i in (1, 2, 3) else 0), -.42 + s.rng.normal(0, .16)), s.rng.uniform(.045, .070), s.rng.uniform(.10, .16), s.rng.random() * 6.28)
    s.tube("fruit", [(-.10, 1.775, -.52), (.17, 1.775, -.42)], .016, (.72, .42, .06), 6, .3)
    s.lathe("brass", (.36, 1.68, .22), [(0, .02), (0, .135), (.012, .145), (.23, .145), (.245, .155), (.255, .145), (.225, .132), (.19, .130)], STEEL * .5, 24)
    s.disc("fruit", (.36, 1.875, .22), .131, CORAL, sides=20, rings=3, uv=False)
    for a, tail in ((.9, .13), (1.35, .07), (1.75, .10)):    # 顺着罐边淌下来的漆
        d = np.array([np.cos(a), 0, -np.sin(a)])
        s.tube("fruit", [np.array([.36, 1.938, .22]) + d * .150, np.array([.36, 1.90, .22]) + d * .158, np.array([.36, 1.915 - tail, .22]) + d * .150], [.020, .022, .027], CORAL, 7, .02, flat=.45, up=d)
    s.tube("wood", [(.40, 1.86, .20), (.56, 2.02, .30), (.62, 2.09, .34)], [.014, .022, .018], carpentry.TONE[LIGHT], 7, .08)
    mug(s, -.98, 1.68, .30, .92, CORAL, turn=2.6)
    crate(s, -.48, .485, .06, 1.25, .49, .93)
    for i in range(5):                                       # 箱里竖着的几根料
        x = -.86 + i * .19
        s.rod([(x, .62, .10 + .10 * (i % 2)), (x + s.rng.normal(0, .06), 1.20 + s.rng.uniform(-.10, .08), .06 + s.rng.normal(0, .08))], s.rng.uniform(.035, .055), (LIGHT, WOOD, LIGHT, DARK, LIGHT)[i], 8)
    stool(s, -2.10, 0, -.49)
    for i in range(4):
        s.plank((-.76 + i * .22, .035, -1.02 + .13 * (i % 2)), (.23, .06, .065), LIGHT, yaw=i * .7)
    for i in range(7):
        curl(s, (-.95 + .27 * i, .03, -1.08 + s.rng.normal(0, .10)), s.rng.uniform(.045, .07), s.rng.uniform(.10, .16), s.rng.random() * 6.28)


def curl(s, at, r, wide, yaw):
    """一卷刨花。"""
    a = np.linspace(0, TAU * 1.6, 17)
    q = r * (1 - .42 * a / a[-1])
    axis, side = np.array([np.cos(yaw), 0, np.sin(yaw)]), np.array([-np.sin(yaw), 0, np.cos(yaw)])
    p = np.stack([np.asarray(at, float) + axis * (k * wide / 2 + .03 * a / a[-1])[:, None] + side * (np.cos(a) * q)[:, None] + Y * (np.sin(a) * q + r)[:, None] for k in (-np.ones(17), np.ones(17))], 1)
    s.sheet(p, np.array([1.95, 1.72, 1.30]), .006, kind="wood")


def stool(s, x, y, z, k=1.0):
    """三腿凳：中间微凹的圆面，腿上一圈横撑。"""
    at = np.array([x, y, z])
    grain = np.array(carpentry.TONE[LIGHT])
    s.lathe("wood", at, [(.70 * k, .02 * k), (.70 * k, .40 * k), (.725 * k, .445 * k), (.80 * k, .455 * k), (.845 * k, .440 * k), (.862 * k, .405 * k)], grain, 30)
    s.disc("wood", at + Y * .838 * k, .41 * k, lambda q, a: grain * (.90 + .10 * np.cos(q * 26))[..., None], dome=-.024 * k, rings=9)
    feet = []
    for i in range(3):
        a = i * TAU / 3 + .4
        d = np.array([np.cos(a), 0, np.sin(a)])
        s.rod([at + d * .385 * k, at + d * .24 * k + Y * .73 * k], (.058 * k, .070 * k), WOOD, 9)
        feet.append(at + d * .335 * k + Y * .26 * k)
    for a, b in zip(feet, feet[1:] + feet[:1]):
        s.rod([a, b], .030 * k, WOOD, 7)


# ================================================================ 雨水桶
def staves(s, at, profile, count, tint, bare, kind="paint", spread=.10, inside=None):
    """一片片桶板箍成的桶：板缝窄而深，每片深浅不同，桶口磨出木头本色。"""
    tone = np.exp(s.rng.normal(0, spread, count))
    slot = .055                                              # 缝宽占一片的多少
    cut = np.array([0, slot, .34, .67, 1 - slot])
    turns = np.r_[((np.arange(count)[:, None] + cut[None]) / count * TAU).ravel(), TAU]
    which = lambda a: np.clip((np.mod(a, TAU - 1e-9) / TAU * count + 1e-6).astype(int), 0, count - 1)
    joint = lambda a: np.isclose(np.mod(a / TAU * count + 1e-6, 1), 0, atol=1e-4)
    top = profile[-1][0]

    def look(h, a):
        base = np.where(joint(a), .5 * (tone[which(a)] + tone[which(a) - 1]), tone[which(a)])[..., None]
        worn = np.clip(np.maximum((h - top + .05) * 30, .55 * (s.noise.at(a * 3.8, h * 3) > .55)), 0, 1)
        return mix(np.asarray(tint) * base, np.asarray(bare) * base, worn) * np.where(joint(a), .34, 1.0)[..., None]

    s.lathe(kind, at, profile, look, wave=lambda h, a: np.broadcast_to(1 - .022 * joint(a), (len(h), a.shape[1])), ao=lambda h, a: np.broadcast_to(np.where(joint(a), .45, 1.0), (len(h), a.shape[1])), turns=turns)
    r, lip = profile[-1][1], np.asarray(bare) * 1.15
    s.lathe(kind, at, [(top, r), (top, r - .07), (top - (inside or .30), r - .06)], lambda h, a: np.where((h > top - .01)[..., None], lip, np.asarray(bare) * .45) * (tone[which(a)] * np.where(joint(a), .5, 1))[..., None], fine=1, turns=turns)


def band(s, at, r0, r1, high, tint=GOLD, thick=.024, sides=72):
    """桶箍：上下口径不同的一圈扁铁，搭头上一颗铆钉。"""
    s.lathe("brass", at, [(-high / 2, r0 - .01), (-high / 2, r0 + thick), (high / 2, r1 + thick), (high / 2, r1 - .01)], tint, sides, fine=1, sharp=10)
    s.stud(np.asarray(at, float) + [.0, 0, -(r0 + r1) / 2 - thick], -Z, .030, tint)


def barrel(s):
    for x in (-.71, .71):
        for z in (-.64, .64):
            s.plank((x, .46, z), (.23, .92, .25), WOOD)
        s.rod([(x, .22, -.63), (x, .82, .63)], .065, LIGHT, 8)
    s.plank((0, .86, 0), (2.12, .18, 1.93), LIGHT, split=True)
    s.plank((0, .72, -.70), (1.62, .13, .10), WOOD)
    prof = [(0, .02), (0, .74), (.13, .84), (.35, .935), (.60, 1.000), (.90, 1.030), (1.19, 1.018), (1.50, .945), (1.75, .850), (1.93, .765)]
    staves(s, (0, .94, 0), prof[1:], 22, PALE, BARE * 1.5, inside=.42)
    at = lambda h: float(np.interp(h, [q[0] for q in prof[1:]], [q[1] for q in prof[1:]]))
    for h, wide in ((.17, .12), (.55, .10), (1.42, .10), (1.80, .12)):
        band(s, (0, .94 + h, 0), at(h - wide / 2), at(h + wide / 2), wide, GOLD * .80)
    ripple = lambda q, a: mix((.012, .050, .055), (.10, .20, .19), np.clip(.5 + .5 * np.cos(q * 30), 0, 1) ** 6 * .35 + np.clip((q - .9) * 6, 0, 1) * .5)
    s.disc("fruit", (0, 2.70, 0), .70, ripple, rings=16, sides=36, uv=False, ao=.85)
    for a, q, k in ((.9, .30, .17), (3.4, .42, .14), (3.9, .24, .12)):      # 漂着的两三片叶子
        leaf(s, (q * np.cos(a), 2.712, q * np.sin(a)), (np.cos(a + 2), .02, np.sin(a + 2)), k * 1.6, k * .5, (.42, .30, .06), droop=.0)
    # 雨水管：立柱、铜弯头、漏斗
    s.plank((1.43, 1.76, .80), (.18, 3.52, .19), WOOD)
    for y in (2.90, 3.36):
        s.tube("brass", [(1.43, y, .79), (1.36, y, .68)], .040, GOLD, 8)
        s.tube("brass", [(1.28 + .112 * np.cos(t), y, .54 + .112 * np.sin(t)) for t in np.arange(16) / 16 * TAU], .024, GOLD, 7, .05, loop=True)
    s.tube("brass", [(.56, 2.66, .54), (.62, 2.75, .54), (.80, 2.78, .54), (1.10, 2.78, .54), (1.25, 2.84, .54), (1.28, 3.00, .54), (1.28, 3.40, .54), (1.28, 3.62, .54)], .094, COPPER, 16, .07)
    s.tube("brass", [(1.02 + .001 * k, 2.78, .54) for k in range(2)] + [(1.06, 2.78, .54)], .108, COPPER * .85, 16, .02)
    s.lathe("brass", (1.28, 3.52, .54), [(0, .105), (.08, .115), (.20, .185), (.40, .335), (.50, .395), (.525, .405), (.530, .390), (.50, .370), (.40, .310), (.22, .165), (.12, .10)], COPPER, 30)
    # 龙头和木桶
    s.tube("brass", [(0, 1.34, -.86), (0, 1.35, -1.10), (0, 1.33, -1.28), (0, 1.24, -1.345), (0, 1.13, -1.35)], [.072, .070, .066, .064, .070], GOLD, 14, .04)
    s.lathe("brass", (0, 1.34, -.90), [(0, .10), (.02, .115), (.05, .115), (.07, .08)], GOLD, 20, axis=-Z)
    s.lathe("brass", (0, 1.39, -1.09), [(0, .055), (.05, .060), (.09, .038), (.17, .034), (.19, .045)], GOLD, 14)
    s.tube("fruit", [(-.17, 1.575, -1.09), (-.09, 1.600, -1.09), (0, 1.605, -1.09), (.09, 1.600, -1.09), (.17, 1.575, -1.09)], [.036, .034, .042, .034, .036], CORAL, 10, .04)
    bucket(s, (0, 0, -1.36), 1.0)
    pot(s, -1.35, 0, .14, .60, flowers=4, petal=(.62, .30, .42))


def bucket(s, at, k):
    at = np.asarray(at, float)
    prof = [(.02 * k, .285 * k), (.25 * k, .335 * k), (.48 * k, .380 * k), (.70 * k, .420 * k)]
    staves(s, at, prof, 14, np.array(carpentry.TONE[LIGHT]), np.array(carpentry.TONE[LIGHT]) * 1.1, "wood", .12, .34 * k)
    for h in (.14, .54):
        band(s, at + Y * h * k, (.285 + .19 * h) * k, (.300 + .19 * h) * k, .075 * k, IRON * 1.5, .016, 56)
    s.disc("fruit", at + Y * .46 * k, .345 * k, lambda q, a: mix((.015, .055, .060), (.22, .34, .33), np.clip(.5 + .5 * np.cos(q * 24), 0, 1) ** 6 * .6), rings=12, sides=28, uv=False, ao=.85)
    for e in (-1, 1):
        s.plank(at + [e * .415 * k, .72 * k, 0], (.05 * k, .15 * k, .10 * k), WOOD)
    s.tube("brass", [at + [.415 * k * np.cos(t), (.74 + .20 * np.sin(t)) * k, -.34 * k * np.sin(t)] for t in np.linspace(0, np.pi, 13)], .020 * k, IRON * 2, 7, .05)


# ================================================================ 风车菜圃
def garden(s):
    for x in (-1.78, 1.78):
        for z in (-1.00, 1.00):
            s.plank((x, .45, z), (.19, .9, .19), DARK)
            s.puff("wood", (x, .915, z), (.115, .055, .115), np.array(carpentry.TONE[DARK]), (.7, .5), rows=7, cols=16)
        s.plank((x, .41, 0), (.17, .65, 2.0), LIGHT, split=True)
    for z in (-1.0, 1.0):
        for y in (.23, .57):
            s.plank((0, y, z), (3.57, .32, .14), LIGHT)
            for x in (-1.62, 1.62):
                s.stud((x, y, z + np.sign(z) * .074), Z * np.sign(z), .030, IRON * 1.8)
    bed = soil(s, (0, .60, 0), 1, .10, (1.70, .93), .045)
    for x, z, r in ((-1.24, -.50, .25), (-.56, -.54, .27), (.14, -.48, .24), (.80, -.52, .26), (.44, .18, .21), (1.32, .10, .23), (.92, .04, .18)):
        s.crop(produce.cabbage, (0, 0), r, planted(bed, (x, .62, z), (-1.68, 1.68), (-.915, .915)), at=(x, .62, z))
    s.tube("brass", [(1.42, .64, -.62), (1.40, .80, -.60)], [.050, .016], STEEL * .7, 9, .05, flat=.35, up=Z)
    s.tube("wood", [(1.40, .79, -.60), (1.37, .98, -.585)], [.026, .034], carpentry.TONE[LIGHT], 8, .05)
    for i in range(7):
        carrot(s, -1.42 + i * .255, .70, .44 + s.rng.normal(0, .05), s.rng.uniform(.95, 1.25))
    for i in range(5):
        carrot(s, -1.38 + i * .27, .70, .02 + s.rng.normal(0, .04), s.rng.uniform(.8, 1.05))
    # 风车
    s.rod([(1.10, .60, .64), (1.10, 3.52, .64)], (.125, .080), WOOD, 10)
    for k in (-1, 1):
        s.rod([(1.1 + k * .53, .62, .72), (1.1, 2.35, .64)], .060, LIGHT, 8)
    s.lash((1.1, 2.30, .64), Y, .105, 3, .030)
    s.tube("brass", [(1.1, 3.25, -.10), (1.1, 3.25, 1.50)], .050, IRON * 1.9, 12, .3)
    s.lathe("wood", (1.1, 3.25, .44), [(0, .02), (0, .125), (.03, .150), (.37, .150), (.40, .125), (.40, .02)], carpentry.TONE[WOOD], 18, axis=Z)
    tail(s)
    vane(s)
    # 菜名牌
    s.rod([(-1.47, .58, -.83), (-1.47, 1.40, -.83)], .040, WOOD, 7)
    s.plank((-1.47, 1.24, -.88), (.50, .35, .060), kind="paint", tint=IVORY, worn=BARE)
    s.lathe("fruit", (-1.45, 1.13, -.915), [(0, .004), (.06, .030), (.13, .052), (.19, .058), (.205, .03)], np.array([.74, .225, .030]), 12, axis=unit(np.array([.18, 1, 0])), squash=.35)
    for a in (-.5, 0, .5):
        s.tube("fruit", [(-1.413, 1.325, -.915), (-1.405 + .07 * a, 1.375, -.922), (-1.40 + .16 * a, 1.405 - .02 * abs(a), -.920)], [.010, .016, .006], (.13, .28, .06), 6, .03)


def tail(s):
    """尾翼：一片燕尾形的漆板，两根木筋。"""
    for sign in (-1, 1):
        s.plate("paint", [(1.04, 3.25), (1.04, 3.25 + sign * .055), (1.42, 3.25 + sign * .17), (1.80, 3.25 + sign * .32), (1.68, 3.25)], 1.40, 1.45, CORAL, .012, worn=BARE)
    s.rod([(1.02, 3.25, 1.425), (1.70, 3.25, 1.425)], .036, LIGHT, 7)
    s.stud((1.10, 3.25, 1.385), -Z, .040)


def vane(s):
    """四片风叶：木骨、微微扭着的漆板，尖上一道珊瑚色，铜毂。单独成网格，运行时绕轴转（out/vanes.json）。"""
    hub = np.array([1.1, 3.25, -.16])
    held, s.rows, s.piles = (s.rows, s.piles), {}, {}
    bone = np.array([.36, .235, .125])
    for i in range(4):
        a = .34 + i * np.pi / 2
        d, w = np.array([np.cos(a), np.sin(a), 0]), np.array([-np.sin(a), np.cos(a), 0])
        u, v = np.meshgrid(np.linspace(0, 1, 17), np.linspace(0, 1, 7), indexing="ij")
        wide = np.interp(u, [0, .12, .55, .85, 1], [.10, .22, .40, .46, .34])
        off = np.interp(u, [0, .12, 1], [-.03, -.05, -.10])
        pitch = np.radians(34 - 20 * u)
        t = off + v * wide
        p = hub + d * (.20 + u * .95 - .20 * np.clip(u - .8, 0, 1) * (2 * v - 1) ** 2)[..., None] + w * (t * np.cos(pitch))[..., None] - Z * (t * np.sin(pitch) - .02)[..., None]
        base = IVORY if i % 2 else PALE
        board = np.abs(v - .5) < .06                         # 两块板拼的，中间一道缝
        worn = np.clip(s.noise.at(u * 5 + i * 9, v * 4) * 1.6 - .90, 0, 1)
        color = mix(np.where((u > .84)[..., None], CORAL, base), BARE * 1.5, worn) * np.where(board, .62, 1.0)[..., None]
        s.sheet(p, color, .030, kind="paint", up=-Z)
        s.tube("paint", [hub + d * .06, hub + d * 1.10], [.040, .028], bone, 8, .2)
        for q in (.34, .62, .90):
            s.stud(hub + d * q - Z * .036, -Z, .022, GOLD * .5, "paint")
    s.lathe("paint", hub + Z * .10, [(0, .02), (0, .17), (.03, .19), (.12, .18), (.18, .12), (.25, .10), (.29, .06), (.30, .004)], GOLD * [.46, .40, .30], 24, axis=-Z)
    chunks = s.rows["paint"] + [(v, t) for v, t, _ in s.piles["paint"].rows] if "paint" in s.piles else s.rows["paint"]
    (s.rows, s.piles), s.vane = held, (hub, chunks)


# ================================================================ 浮舟
def boat(s):
    outline = np.array([(0, -2.25), (.82, -1.88), (1.35, -1.05), (1.35, 1.18), (.93, 1.6), (-.93, 1.6), (-1.35, 1.18), (-1.35, -1.05), (-.82, -1.88)])
    n = 97
    ring = spine(np.c_[outline[:, 0], np.zeros(9), outline[:, 1]], .01, loop=True)
    at = np.r_[0, np.cumsum(np.linalg.norm(np.diff(ring, axis=0), axis=1))]
    ring = np.stack([np.interp(np.linspace(0, at[-1], n), at, ring[:, k]) for k in range(3)], -1)
    d = unit(np.roll(ring[:-1], -1, 0) - np.roll(ring[:-1], 1, 0))
    out = np.stack([d[:, 2], np.zeros(n - 1), -d[:, 0]], -1)
    out = out if (out * ring[:-1]).sum() > 0 else -out
    out = np.concatenate([out, out[:1]])
    run = np.linspace(0, at[-1], n)
    girth = lambda y: np.interp(y, [.12, .25, .45, .76, .87], [.68, .86, .955, 1.0, 1.02])
    # 船壳：五道列板一片压一片，水线往下压深，磨白的棱
    level = np.linspace(.12, .86, 6)
    for i, (y0, y1) in enumerate(zip(level[:-1], level[1:])):
        tone = np.exp(s.rng.normal(0, .07)) * (.62 if i < 1 else 1.0)
        h = np.linspace(0, 1, 4)
        p = np.stack([ring * girth(y0 + (y1 - y0) * t) + out * (.030 - .026 * t) + Y * (y0 + (y1 - y0) * t) for t in h])
        wear = np.clip(s.noise.at(run[None] * 1.6 + i * 7, h[:, None] * 1.5) * 1.6 - .55, 0, 1) + (h[:, None] < .1) * .45
        s.face("paint", p, mix(TEAL * 1.15 * tone, BARE * 1.2, np.clip(wear, 0, 1)), np.stack(np.broadcast_arrays(run[None], (y0 + (y1 - y0) * h)[:, None]), -1), np.clip(.70 + .10 * i, 0, 1), out=out[None] + Y * .0, wrap=True)
        lip = np.stack([ring * girth(y0) - out * .02 + Y * y0, ring * girth(y0) + out * .030 + Y * y0])
        s.face("paint", lip, DEEP * tone, None, .45, out=-Y, wrap=True)
    # 内壁、肋骨、横铺的舱底板
    p = np.stack([ring * .97 + Y * .86, ring * .925 + Y * .74, ring * .87 + Y * .60])
    s.face("paint", p, TEAL * .80, np.stack(np.broadcast_arrays(run[None], np.array([[0], [.12], [.26]])), -1), np.array([[.9], [.75], [.55]]), out=-out[None], wrap=True)
    z = -1.86
    while z < 1.50:
        half = np.interp(z, np.r_[-2.25, -1.88, -1.05, 1.18, 1.6], [0, .82, 1.35, 1.35, .93]) * .885
        s.plank((0, .600, z + .13), (half * 2, .050, .245), WOOD if s.rng.random() < .6 else LIGHT)
        z += .262
    for z, half in ((-1.45, 1.075), (-.72, 1.35), (.06, 1.35), (.82, 1.35)):      # 船肋：贴着内壁下来，落到底板上
        for k in (-1, 1):
            s.tube("wood", [(k * half * .962, .875, z), (k * half * .925, .76, z), (k * half * .872, .65, z), (k * half * .80, .640, z)], .040, np.array(carpentry.TONE[DARK]) * 1.2, 7, .06, flat=1.6, up=Z)
    # 船舷：一圈弯木，隔一段绕几圈绳；船头立一根系缆柱
    s.tube("wood", [q * 1.01 + Y * .885 for q in ring[:-1:3]], .068, np.array(carpentry.TONE[LIGHT]) * .95, 10, .10, loop=True, flat=.85)
    for k in (6, 17, 30, 40, 57, 67, 80, 91):
        s.lash(ring[k] * 1.01 + Y * .885, d[k % (n - 1)], .064, 3, .024)
    s.tube("wood", [(0, .12, -1.62), (0, .30, -2.02), (0, .62, -2.23), (0, .95, -2.30), (0, 1.22, -2.31)], [.075, .085, .085, .080, .072], carpentry.TONE[WOOD], 10, .08)
    s.lash((0, 1.04, -2.305), Y, .080, 4, .024)
    # 两只浮筒：帆布裹着，接缝一瓣瓣，两道浅色箍，绳子勒进去
    for k in (-1, 1):
        u, a = np.meshgrid(np.linspace(-1, 1, 41), np.arange(33) / 32 * TAU, indexing="ij")
        r = np.clip(1 - np.abs(u) ** 2.7, 0, 1) ** .62
        cinch = sum(np.exp(-((u * 1.62 - z + .03) / .07) ** 2) for z in (-.85, .90))
        r = r * (1 - .13 * cinch) * (1 - .035 * np.clip(1 - np.abs(np.sin(a * 4)) / .35, 0, 1) * (1 - cinch * .5))
        p = np.stack([k * 1.71 + np.cos(a) * r * .32, .34 + np.sin(a) * r * .335, -.03 + u * 1.60], -1)
        pale = (np.abs(np.abs(u) - .76) < .045)[..., None]
        s.face("cloth", p, np.where(pale, cloth(IVORY, .92), cloth(DEEP, 1.75) * (1 - .30 * np.clip(1 - np.abs(np.sin(a * 4)) / .30, 0, 1) + .06 * s.noise.at(u * 6, a))[..., None]), np.stack([u * 1.6, a * .32], -1), np.clip(.66 + .34 * np.sin(a) + .08, .4, 1) * (1 - .25 * cinch), wrap=True)
        for e in (-1, 1):
            s.lathe("brass", (k * 1.71, .34, -.03 + e * 1.53), [(0, .115), (.05, .105), (.10, .06), (.125, .004)], GOLD * .8, 16, axis=Z * e)
        for z in (-.85, .90):
            s.lash((k * 1.71, .34, z), Z, .278, 4, .026)
            s.cord([(k * 1.71 - k * .16, .60, z), (k * 1.36, .84, z)], .026)
    for z in (-.9, .9):
        s.rod([(-1.86, .52, z), (1.86, .52, z)], .062, WOOD, 9)
    # 货
    for i in range(4):
        s.plank((-.81 + i * .54, .685, .10), (.51, .10, 2.45), LIGHT)
    crate(s, -.1, .75, .43, 1.76, .85, 1.53, lid=True)
    crate(s, .13, 1.69, .48, 1.20, .66, 1.10, lid=True)
    sack(s, -.59, .735, -1.00, .79)
    coil(s, (.45, .74, -.98), .30, 4)
    s.cord([(-1.30, .92, .50), (-1.04, 1.64, .50), (-.94, 1.74, .50), (-.56, 1.90, .50), (-.50, 2.36, .50), (-.40, 2.475, .50), (.10, 2.478, .50), (.66, 2.475, .50), (.765, 2.36, .50), (.80, 1.90, .50), (.86, 1.72, .50), (1.30, .92, .50)], .032)
    # 桨：长柄、柳叶桨板
    a, b = np.array([1.60, .97, 1.56]), np.array([1.69, .84, -1.26])
    s.rod([a, b], (.050, .058), LIGHT, 9)
    s.tube("wood", [a + [-.01, 0, .02], a + [.10, .0, .03], a + [-.12, 0, .03]], .045, carpentry.TONE[WOOD], 8, .06)
    way, side = unit(b - a), unit(np.cross(Y, b - a) - Y * .62)          # 桨板斜搭在浮筒上
    u, v = np.meshgrid(np.linspace(0, 1, 13), np.linspace(-1, 1, 7), indexing="ij")
    half = .175 * np.sin(np.pi * np.clip(.10 + .80 * u, 0, 1)) ** .65
    p = b - way * .10 + way * (u * .70)[..., None] - Y * (.14 * u)[..., None] + side * (v * half)[..., None] + np.cross(way, side) * (.018 * v ** 2 * np.sign(np.cross(way, side)[1]))[..., None]
    s.sheet(p, np.where((u > .74)[..., None], CORAL, np.array(carpentry.TONE[LIGHT]) * .24), .040, kind="paint", up=Y)
    # 旗杆和小旗
    s.rod([(-.99, .80, 1.03), (-.99, 2.98, 1.03)], (.050, .036), WOOD, 8)
    s.puff("brass", (-.99, 3.02, 1.03), (.060, .060, .060), GOLD, rows=8, cols=14)
    pennant(s, (-.955, 2.92, 1.03), X + Z * .10, -Y, .74, .36, notch=.35, wave=.06, across=Z)


def coil(s, at, r, turns, thick=.034):
    """一盘绳。"""
    a = np.linspace(0, TAU * turns, turns * 15 + 1)
    q = r - thick * 1.9 * (a / TAU)
    p = np.asarray(at, float) + np.stack([np.cos(a) * q, np.full(len(a), thick) + .010 * np.sin(a * 2.3), np.sin(a) * q], -1)
    tip = p[0] + [[.16, 0, -.10], [.30, 0, -.04]]
    s.cord(np.concatenate([tip[::-1], p]), thick)


# ================================================================ 柴棚
def woodpile(s):
    for x in (-1.51, 1.51):
        for z in (-.64, .73):
            s.plank((x, 1.06, z), (.19, 2.12, .22), WOOD)
        s.rod([(x, .35, -.63), (x, 1.78, .73)], .065, LIGHT, 8)
        s.plank((x, 2.06, .02), (.13, .13, 1.95), DARK)
    s.plank((0, .18, .02), (3.19, .19, 1.60), DARK, split=True)
    for row, count in enumerate((4, 3, 2)):
        for i in range(count):
            x, z = (i - (count - 1) / 2) * .68, .05 + .055 * ((i + row) % 2)
            r, long = .30 + .015 * ((i + row) % 2), 1.6 - .09 * (i % 2)
            log(s, (x, .58 + row * .50, z - long / 2), (x + .035, .605 + row * .50, z + long / 2), r, half=(row + i) % 4 == 3)
    for x, y, r in ((-1.16, .95, .13), (-.68, 1.06, .11), (.02, 1.06, .12), (.70, 1.06, .11), (1.17, .95, .13), (-.34, 1.58, .11), (.36, 1.56, .10), (0, 1.90, .10)):
        log(s, (x, y, -.66 + s.rng.normal(0, .04)), (x + .02, y + .01, .72), r, half=s.rng.random() < .5)
    # 披顶：一排排旧漆木瓦，错缝搭接
    ridge = np.array([(-1.10, 2.10), (.22, 2.40), (1.10, 2.13)])
    for (za, ya), (zb, yb), rows in ((ridge[0], ridge[1], 3), (ridge[2], ridge[1], 2)):
        fall = unit(np.array([0, yb - ya, zb - za]))
        up = unit(np.cross(fall, X))
        up = up if up[1] > 0 else -up
        long = np.hypot(zb - za, yb - ya)
        s.plank(np.array([0, (ya + yb) / 2, (za + zb) / 2]) - up * .050, (3.60, .030, long * .97), DARK, axes=np.stack([X, up, fall]))
        for j in range(rows):
            step, x = long / rows, -1.84
            while x < 1.80:
                w = min(s.rng.uniform(.24, .36), 1.84 - x)
                w = 1.84 - x if 1.84 - x - w < .14 else w
                middle = np.array([x + w / 2, ya, za]) + fall * (step * (j + .5) + .02 + s.rng.normal(0, .012)) + up * (.012 + .012 * j + s.rng.uniform(0, .008))
                middle[1] += .10 * (1 - (middle[0] / 1.84) ** 2)
                turn = spin_axes(x=0, z=s.rng.normal(0, .010) - .10 * middle[0] / 1.84 * 1.1)
                s.plank(middle, (w - .014, .036, step + .13), kind="paint", tint=DEEP * s.rng.uniform(.8, 1.75), worn=BARE * .9, axes=np.stack([X, up, fall]) @ turn, warp=.010)
                x += w
    s.tube("wood", [(-1.86, 2.41, .22), (-.9, 2.49, .22), (0, 2.52, .22), (.9, 2.49, .22), (1.86, 2.41, .22)], .062, carpentry.TONE[LIGHT], 9, .3)
    for x, y in ((-1.62, 2.44), (1.62, 2.44)):
        s.lash((x, y, .22), X, .062, 3, .026)
    # 劈柴墩、斧子、脚边的碎柴
    log(s, (2.12, 0, -.34), (2.12, .785, -.34), .62)
    for i in range(5):
        a = i / 5 * TAU + .3
        s.puff("log", (2.12 + .56 * np.cos(a), .07, -.34 + .56 * np.sin(a)), (.17, .16, .11), (1.3, 1.2, 1.15), (.9, .9), yaw=-a, rows=7, cols=12, bump=.12)
    way = unit(np.array([.669, .743, 0]))
    poll = np.array([-way[1], way[0], 0])
    head = np.array([2.20, .80, -.34]) + poll * .19
    u, v = np.meshgrid(np.linspace(0, 1, 9), np.linspace(-1, 1, 7), indexing="ij")      # u：刃 → 斧顶
    half = np.interp(u, [0, .10, .55, 1], [.205, .185, .105, .105])
    fat = np.interp(u, [0, .12, .55, 1], [.004, .022, .070, .072]) * np.where(np.abs(v) > .9, .55, 1)
    base = head + poll * ((u - .55) * .40 - .030 * (1 - v ** 2) * (u < .05))[..., None] + way * (v * half)[..., None]
    shine = np.where((u < .13)[..., None], STEEL * 1.1, IRON * 1.7)
    for k in (-1, 1):
        s.face("brass", base + Z * (k * fat)[..., None], shine, None, 1.0, out=Z * k)
    for j in (0, -1):
        s.face("brass", np.stack([base[:, j] - Z * fat[:, j, None], base[:, j] + Z * fat[:, j, None]], 1), IRON * 1.7, None, .9, out=way * (1 if j else -1))
    s.face("brass", np.stack([base[-1] - Z * fat[-1, :, None], base[-1] + Z * fat[-1, :, None]], 1), IRON * 1.9, None, 1.0, out=poll)
    s.tube("wood", [head - way * .14, head + way * .30, head + way * .72, head + way * 1.10], [.040, .034, .036, .048], carpentry.TONE[LIGHT], 9, .1, flat=1.3, up=poll)
    s.tube("fruit", [head + way * .80, head + way * 1.13], [.043, .054], CORAL, 10, .1, flat=1.25, up=poll)
    log(s, (1.86, .235, -1.32 - .335), (1.88, .24, -1.32 + .335), .21, half=True)
    log(s, (2.42, .19, -1.13 - .43), (2.44, .20, -1.13 + .43), .18)
    for i in range(9):
        a = s.rng.random() * 6.28
        q = s.rng.uniform(.66, .92)
        s.plank((2.12 + q * np.cos(a), .022, -.36 + q * np.sin(a) * .9), (s.rng.uniform(.10, .20), .028, .055), LIGHT, yaw=s.rng.random() * 3)


# ================================================================ 鸭嘴邮筒
def unit_(t):
    """筒身拱顶在角度 t 处朝外的方向（x、y）。"""
    n = np.stack([.53 * np.cos(t), .78 * np.sin(t)])
    return n / np.linalg.norm(n, axis=0)


def mailbox(s):
    for x, w, z, d in ((-.42, .78, .02, 1.22), (.40, .82, -.30, .60), (.40, .82, .32, .60)):
        s.plank((x, .085, z), (w, .17, d), kind="stone", tint=np.array([1.15, 1.08, .94]) * s.rng.uniform(.92, 1.06), warp=.016)
    s.plank((0, .89, .02), (.32, 1.66, .34), WOOD)
    s.lash((0, .42, .02), Y, .20, 4, .030)
    for k in (-1, 1):
        s.rod([(0, .83, .03), (k * .61, 1.62, .03)], .070, LIGHT, 8)
    for i in range(4):
        s.plank((-.69 + i * .46, 1.66, -.05), (.445, .17, 1.64), LIGHT)
    # 筒身：拱形的漆铁皮，两头翻边，腰上两道筋
    a = np.linspace(0, np.pi, 33)
    arch = np.concatenate([[(.78, 1.75), (.78, 1.92), (.78, 2.08)], np.stack([.78 * np.cos(a), 2.20 + .53 * np.sin(a)], -1), [(-.78, 2.08), (-.78, 1.92), (-.78, 1.75)]])
    side = np.concatenate([[(1, 0)] * 3, unit(np.stack([.53 * np.cos(a), .78 * np.sin(a)], -1)), [(-1, 0)] * 3])
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(arch, axis=0), axis=1))]
    z = np.r_[-.74, -.70, -.40, -.33, -.26, -.10, .10, .26, .33, .40, .68, .72]
    lift = np.r_[0, 0, 0, .020, 0, 0, 0, 0, .020, 0, 0, 0]
    p = np.stack([np.c_[arch + side * e, np.full(len(arch), q)] for q, e in zip(z, lift)])
    worn = np.clip(s.noise.at(run[None] * 2.2, z[:, None] * 2.4 + 5) * 1.5 - .75, 0, 1) * .5
    s.face("fruit", p, mix(PALE * (1.0 + .10 * (arch[:, 1] - 2.2))[None, :, None], TEAL * .8, worn), np.stack(np.broadcast_arrays(run[None], z[:, None]), -1), np.broadcast_to(np.clip(.60 + .55 * (arch[:, 1] - 1.70), 0, 1)[None], p.shape[:2]), out=np.c_[side, np.zeros(len(side))][None])
    for q, r in ((-.745, .040), (.725, .036)):
        s.tube("fruit", [(x + e * .012, y + f * .012, q) for (x, y), (e, f) in zip(arch, side)], r, TEAL, 9, .06)
    for q, look, color in ((-.735, -Z, IVORY), (.72, Z, PALE * .9)):          # 前脸和后背
        middle = np.array([0, 2.16, q])
        f = np.stack([middle + (np.c_[arch, np.full(len(arch), q)] - middle) * t for t in np.linspace(.02, .985, 9)]) + look * (.035 * (1 - np.linspace(0, 1, 9) ** 2))[:, None, None]
        s.face("fruit", f, color, f[..., :2], .95, out=look)
    # 顶上一块白搪瓷牌，画着信封：镜头从上往下看，先看见的就是它
    def card(u, w, lift):                                    # u：左 −1 … 右 1；w：近 −1 … 远 1
        t = np.pi / 2 - np.asarray(u, float) * np.radians(28)
        out = unit_(t)
        return np.stack(np.broadcast_arrays(.78 * np.cos(t) + out[0] * lift, 2.20 + .53 * np.sin(t) + out[1] * lift, .02 + np.asarray(w, float) * .285), -1)

    u, w = np.meshgrid(np.linspace(-1, 1, 21), np.linspace(-1, 1, 11), indexing="ij")
    s.face("fruit", card(u, w, .030 - .024 * np.maximum(np.abs(u), np.abs(w)) ** 16), IVORY, None, 1.0, out=Y)
    edge = np.linspace(-.90, .90, 9)
    ring = np.concatenate([np.c_[edge, np.full(9, -.86)], np.c_[np.full(5, .90), np.linspace(-.6, .6, 5)], np.c_[edge[::-1], np.full(9, .86)], np.c_[np.full(5, -.90), np.linspace(.6, -.6, 5)]])
    s.tube("fruit", card(ring[:, 0], ring[:, 1], .031), .011, TEAL * .8, 6, .06, loop=True, flat=.5, up=Y)
    s.tube("fruit", card(np.r_[np.linspace(-.80, 0, 7), np.linspace(0, .80, 7)[1:]], np.r_[np.linspace(.72, -.12, 7), np.linspace(-.12, .72, 7)[1:]], .031), .013, CORAL, 6, .06, straight=True, flat=.5, up=Y)
    s.lathe("fruit", card(0, -.14, .030), [(0, .052), (.014, .046), (.018, .004)], CORAL * [1.0, .5, .4], 16)
    # 眼睛、腮红
    for k in (-1, 1):
        s.puff("fruit", (k * .335, 2.375, -.775), (.080, .100, .055), INK, rows=11, cols=18, ao=1.0)
        s.puff("fruit", (k * .335 + .026, 2.412, -.823), (.024, .028, .012), (.95, .93, .88), rows=7, cols=10, ao=1.0)
        s.puff("fruit", (k * .56, 2.17, -.750), (.105, .070, .022), CORAL * [1.2, 1.9, 2.0], rows=7, cols=16, ao=1.0)
        # 翅膀：三层羽片叠着，尾尖翘起
        for j, (y, zc, long, high) in enumerate(((1.98, .10, .47, .155), (2.09, .02, .42, .150), (2.20, -.07, .34, .135))):
            s.puff("fruit", (k * (.800 + .022 * j), y, zc), (.050, high, long), TEAL * (.80 + .22 * j), (.9, .9), tilt=(-.26, 0), rows=11, cols=22)
    # 嘴：上喙宽扁、中间一道脊、前端上翘；下喙短一截，中间夹着信
    def bill(y0, long, wide, thick, scoop, color, up):
        u, v = np.meshgrid(np.linspace(0, 1, 19), np.linspace(-1, 1, 17), indexing="ij")
        half = wide * np.interp(u, [0, .25, .55, .80, .93, 1], [.86, .82, .94, 1.0, .74, .28])
        zed = -.735 - u * long + .10 * long * np.abs(v) ** 2.4 * (u > .5) * (u - .5) * 2
        bow = scoop * np.sin(np.pi * (u - .15)) * -.6 + scoop * u ** 2
        crown = thick * np.sqrt(np.clip(1 - np.abs(v) ** 2.6, 0, 1)) * np.interp(u, [0, .4, .85, 1], [1.0, .62, .40, .22]) + .018 * np.exp(-(v / .16) ** 2) * (1 - u) * up
        top = np.stack([v * half, y0 + bow + up * crown, zed], -1)
        low = np.stack([v * half, y0 + bow - up * .012, zed], -1)
        shade = mix(color, np.asarray(color) * [.80, .62, .5], np.clip(np.abs(v) ** 6 + (u > .93), 0, 1) * .6)
        s.face("fruit", top, shade, None, np.clip(.78 + .3 * u, 0, 1), out=Y * up)
        s.face("fruit", low, np.asarray(color) * .55, None, .5, out=-Y * up)
        rim = lambda q: np.concatenate([q[:, 0], q[-1, 1:], q[-2::-1, -1]])
        e, f = rim(top), rim(low)
        s.face("fruit", np.stack([e, f]), np.asarray(color) * .80, None, .85, out=np.broadcast_to(unit((e - [0, y0, -1.0]) * [1, 0, 1]), (2,) + e.shape))
    bill(2.085, .73, .60, .175, .075, AMBER, 1)
    bill(2.045, .60, .50, .060, .050, AMBER * .92, -1)
    for k in (-1, 1):
        s.puff("fruit", (k * .115, 2.215, -.93), (.022, .012, .042), INK * 2, yaw=k * .3, rows=6, cols=10)
    u, v = np.meshgrid(np.linspace(0, 1, 5), np.linspace(-1, 1, 5), indexing="ij")
    s.sheet(np.stack([.01 + v * .225 + .02 * u, 2.070 + .010 * v + .02 * u ** 2, -1.10 - u * .56], -1), (.86, .80, .64), .018, kind="fruit", up=Y)
    s.lathe("fruit", (.04, 2.095, -1.50), [(0, .052), (.014, .048), (.018, .004)], CORAL * .9, 14)
    for q in (-1.60, -1.565):
        s.plank((-.07, 2.092, q), (.17, .004, .012), kind="fruit", tint=INK * 4, warp=.0)
    # 小旗：竖起来表示有信
    s.tube("brass", [(.95, 1.90, -.02), (.95, 3.10, -.02)], .042, GOLD, 10, .3)
    s.puff("brass", (.95, 3.13, -.02), (.062, .062, .062), GOLD, rows=8, cols=14)
    s.puff("brass", (.93, 1.96, -.04), (.13, .13, .07), IRON * 1.7, rows=9, cols=18)
    s.plate("fruit", [(.98, 2.80), (1.50, 2.72), (1.60, 2.76), (1.62, 2.92), (1.60, 3.06), (1.50, 3.10), (.98, 3.07)], -.050, .005, CORAL, .014, worn=IVORY)
    s.plate("fruit", [(1.28 + .085 * np.cos(t), 2.92 + .085 * np.sin(t)) for t in np.arange(12) / 12 * TAU], -.062, -.045, IVORY, .004)
    sack(s, -1.04, 0, -.23, .70, LINEN, TEAL * 1.4)
    for x, z, k in ((1.02, .36, .40), (.86, .56, .30), (1.10, .10, .26)):
        bush(s, (x, .02, z), k, 3 if k > .35 else 1, (.80, .72, .52))


# ================================================================ 晾衣架
def hang(s, grid, color, thick=.022, blow=.10, phase=0.0):
    """晾着的布：越往下摆得越开，竖褶一道道。grid 是 (行, 列, 3)，首行在绳上。"""
    p = np.asarray(grid, float).copy()
    r, c = p.shape[:2]
    u, v = np.meshgrid(np.linspace(0, 1, r), np.linspace(0, 1, c), indexing="ij")
    fold = np.sin(v * 13 + phase + .8 * np.sin(u * 2.5)) * (.018 + .040 * u ** .8) + .022 * np.sin(v * 27 + phase * 2) * (.4 + .6 * u)
    p[..., 2] += fold - blow * u ** 1.6 + .03 * np.sin(u * 4 + phase) * v
    s.sheet(p, np.asarray(color, float) * (.95 + 2.2 * fold)[..., None], thick, ao=np.clip(.90 + 2.5 * fold, .6, 1), up=-Z)


def laundry(s):
    for x in (-2.5, 2.5):
        for z in (-.73, .73):
            s.plank((x, .065, z), (.33, .13, .35), DARK)
            s.rod([(x, .10, z), (x, 3.06, z * -.03)], (.098, .080), WOOD, 9, bow=.02)
        s.rod([(x, 1.0, -.51), (x, 1.0, .51)], .058, LIGHT, 8)
        s.lash((x, 2.87, 0), Y, .125, 3, .030)
    line = lambda x: 2.62 + .26 * (np.asarray(x) / 2.5) ** 2
    s.cord([(x, float(line(x)), 0) for x in np.linspace(-2.5, 2.5, 13)], .026)
    with s.flutter(2.62, 1.28, .32):                          # 晾着的衣物随风轻轻晃
        # 浴巾：两头各三道条纹，底边有穗
        v, u = np.meshgrid(np.linspace(0, 1, 21), np.linspace(0, 1, 23), indexing="ij")
        x = -2.07 + .84 * u
        y = line(x) + .02 + (1.41 - line(-1.65) - .02) * v
        stripe = (np.abs(v - .80) < .022) | (np.abs(v - .87) < .022) | (np.abs(v - .10) < .018)
        hang(s, np.stack([x, y, np.zeros_like(x) - .02], -1), np.where(stripe[..., None], cloth(IVORY), cloth(CORAL, .98)), .028, .10, .5)
        for i in range(14):
            e = -2.05 + .80 * i / 13
            s.tube("cloth", [(e, 1.42, -.12), (e + .01, 1.33, -.125)], [.018, .012], cloth(IVORY, .9), 5, .05, ends=False)
        # 小褂：身子、两只袖、领口、贴袋、木扣
        v, u = np.meshgrid(np.linspace(0, 1, 21), np.linspace(0, 1, 19), indexing="ij")
        neck = np.exp(-((u - .5) / .17) ** 2)
        wide = .40 + .06 * v ** 2
        x = -.28 + (u * 2 - 1) * wide
        y = 2.50 - .10 * np.abs(u * 2 - 1) - .13 * neck * (1 - v) + (1.43 - 2.50) * v
        hang(s, np.stack([x, y, np.full_like(x, -.05)], -1), np.where((v > .95)[..., None] | ((v < .06) & (neck > .3))[..., None], cloth(TEAL, 1.7), cloth(IVORY, 1.05)), .040, .12, 1.8)
        for k in (-1, 1):
            w, u = np.meshgrid(np.linspace(0, 1, 9), np.linspace(-1, 1, 9), indexing="ij")
            root, tip = np.array([-.28 + k * .29, 2.305, -.060]), np.array([-.28 + k * .70, 2.02, -.085])
            way = unit(tip - root)
            cross = np.array([way[1] * k, -way[0] * k, 0])
            p = root + (tip - root) * w[..., None] + cross * (u * (.165 - .035 * w))[..., None] - Z * (.045 * np.cos(u * 1.5) + .02 * np.sin(u * 6 + w * 3) * w)[..., None]
            s.sheet(p, np.where((w > .86)[..., None], cloth(TEAL, 1.7), cloth(IVORY, 1.0)), .040, up=-Z)
        v, u = np.meshgrid(np.linspace(0, 1, 6), np.linspace(-1, 1, 7), indexing="ij")
        s.sheet(np.stack([-.08 + u * .115, 2.10 - v * .25, -.155 - .055 * v ** 1.0 + .010 * np.cos(u * 4)], -1), np.where((v < .2)[..., None], cloth(TEAL, 1.2), cloth(PALE, 1.0)), .022, up=-Z)
        for i in range(4):
            s.lathe("cloth", (-.29, 2.24 - i * .19, -.125 - .022 * i), [(0, .024), (.012, .022), (.014, .004)], cloth((.26, .12, .045)), 10, axis=-Z)
        # 裤子：腰头、两条裤腿、翻边
        v, u = np.meshgrid(np.linspace(0, 1, 7), np.linspace(0, 1, 19), indexing="ij")
        x = 1.37 + (u * 2 - 1) * (.375 + .02 * v)
        hang(s, np.stack([x, line(x) + .02 - .32 * v, np.full_like(x, -.03)], -1), np.where((v < .30)[..., None], cloth(DEEP, 1.5), cloth(TEAL, 1.35)), .050, .02, .7)
        for k in (-1, 1):
            v, u = np.meshgrid(np.linspace(0, 1, 19), np.linspace(0, 1, 11), indexing="ij")
            x = 1.37 + k * (.205 + .035 * v) + (u * 2 - 1) * (.175 - .015 * v)
            y = line(1.37) - .26 + (1.35 - line(1.37) + .26) * v
            hang(s, np.stack([x, y, np.full_like(x, -.05)], -1), np.where((v > .91)[..., None], cloth(PALE, 1.1), cloth(TEAL, 1.35)), .055, .10, 1.2 + k)
    for x in (-1.96, -1.33, -.60, .04, 1.06, 1.68):          # 木夹子
        for k in (-1, 1):
            s.plank((x + k * .014, float(line(x)) + .01, -.02 + k * .026), (.046, .19, .030), LIGHT, axes=spin_axes(x=k * .10), warp=.001)
    # 柳条篮：一上一下编出来的格子，辫子边，三件叠好的衣物
    at = np.array([-1.62, 0, -.92])
    rows, cols = 17, 44
    h, a = np.meshgrid(np.linspace(0, .59, rows), np.arange(cols + 1) / cols * TAU, indexing="ij")
    odd = ((np.arange(rows)[:, None] + np.arange(cols + 1)[None] // 1) % 2) * 2 - 1
    r = np.interp(h, [0, .06, .55, .61], [.40, .445, .575, .59]) + .013 * odd
    p = at + np.stack([np.cos(a) * r, h + .005, np.sin(a) * r], -1)
    s.face("wood", p, np.array([1.55, 1.30, .92]) * (.86 + .20 * (odd > 0))[..., None], np.stack([a * .5, h * 3], -1), .60 + .40 * (odd > 0), out=np.stack([np.cos(a), np.zeros_like(a), np.sin(a)], -1), wrap=True)
    p = at + np.stack([np.cos(a) * (r - .05), h + .02, np.sin(a) * (r - .05)], -1)
    s.face("wood", p, (1.0, .82, .58), np.stack([a * .5, h * 3], -1), .5, out=-np.stack([np.cos(a), np.zeros_like(a), np.sin(a)], -1), wrap=True)
    for k in (0, np.pi):
        t = np.linspace(0, TAU, 73)
        s.tube("wood", at + np.stack([np.cos(t) * (.575 + .020 * np.cos(t * 13 + k)), .605 + .022 * np.sin(t * 13 + k), np.sin(t) * (.575 + .020 * np.cos(t * 13 + k))], -1)[:-1], .030, (1.45, 1.22, .86), 7, .05, loop=True)
    for i, (color, y) in enumerate(((IVORY, .46), (PALE, .575), (CORAL, .69))):
        for j in range(3):                                   # 每件三层折边
            s.puff("cloth", at + [.045 * i + .012 * j, y - .038 + j * .038, .01 * j], (.345 - .01 * j, .026, .262 - .008 * j), cloth(color, 1.0 - .06 * (j % 2)), (.6, .28), yaw=.1 * i, rows=7, cols=26, bump=.02)


# ================================================================ 堆肥箱
def compost(s):
    for x in (-1.90, 0, 1.90):
        for z in (-.83, .83):
            s.plank((x, .65, z), (.20, 1.3, .20), WOOD)
        s.plank((x, .60, 0), (.13, .99, 1.7), LIGHT, split=True)
    for z in (-.85, .85):
        for i in range(3):
            s.plank((0, .24 + i * .34, z), (3.88, .30, .14), LIGHT if i % 2 else WOOD)
            for x in (-1.80, -.06, .06, 1.80):
                s.stud((x, .24 + i * .34, z + np.sign(z) * .074), Z * np.sign(z), .028, IRON * 1.8)
    # 右格：种着菜
    bed = soil(s, (.94, .80, 0), 1, .10, (.84, .74), .045)
    for x, z, r in ((.46, -.32, .27), (1.06, .34, .26), (.42, .36, .23)):
        s.crop(produce.cabbage, (0, 0), r, planted(bed, (x, .82, z), (.08, 1.82), (-.765, .765)), at=(x, .82, z))
    for x, z in ((.92, -.42), (1.16, -.34), (1.40, -.44), (1.05, -.08), (1.34, -.06), (1.52, .22)):
        carrot(s, x, .905, z, s.rng.uniform(.85, 1.1))
    # 左格：一堆正在烂的，上头是新倒的厨余
    n = 25
    x, z = np.meshgrid(np.linspace(-.82, .82, n), np.linspace(-.72, .72, n), indexing="ij")
    clod = s.noise.at(x * 8, z * 8) * .6 + s.noise.at(x * 15 + 30, z * 15) * .4
    high = lambda x, z: .24 * np.exp(-((x + .02) / .52) ** 2 - ((z - .08) / .42) ** 2)
    s.face("soil", np.stack([-.94 + x, .86 + high(x, z) + .055 * clod, z], -1), np.array([.34, .27, .22])[None, None] * (.85 + .35 * clod)[..., None], np.stack([x, z], -1), np.clip(.75 + .35 * clod, .3, 1), out=Y)
    top = lambda x, z: .875 + float(high(x, z))
    for i in range(16):
        x, z = s.rng.uniform(-.66, .66), s.rng.uniform(-.52, .56)
        a = s.rng.random() * 6.28
        leaf(s, (-.94 + x, top(x, z) + .02, z), (np.cos(a), .25, np.sin(a)), s.rng.uniform(.18, .30), s.rng.uniform(.05, .085), ((.40, .26, .05), (.16, .26, .06), (.30, .14, .05), (.42, .34, .08))[i % 4], droop=.45, twist=s.rng.normal(0, .5))
    for i in range(8):
        x, z = s.rng.uniform(-.6, .6), s.rng.uniform(-.5, .5)
        s.plank((-.94 + x, top(x, z) + .03, z), (s.rng.uniform(.10, .20), .035, .06), LIGHT, yaw=s.rng.random() * 3)
    for x, z, a in ((-.10, -.34, .3), (.22, -.20, 1.9), (.36, .22, 4.0)):  # 半个蛋壳
        s.lathe("fruit", (-.94 + x, top(x, z), z), [(0, .02), (.012, .045), (.04, .068), (.075, .074), (.085, .068), (.045, .056), (.02, .02)], (.84, .74, .58), 14, axis=(np.cos(a) * .5, 1, np.sin(a) * .5))
    y = top(-.05, -.18) + .05                                # 香蕉皮
    for a in (.2, 1.9, 3.4, 4.8):
        d = np.array([np.cos(a), 0, np.sin(a)])
        s.tube("fruit", [np.array([-.99, y + .04, -.18]), np.array([-.99, y + .035, -.18]) + d * .10, np.array([-.99, y - .02, -.18]) + d * .24], [.030, .045, .010], (.78, .52, .07), 7, .05, flat=.45, up=Y)
    s.crop(produce.apple, (0, 0, 0, 1.0), .085, 0, at=(-.62, top(.32, -.05) + .08, -.05))
    # 掀开的盖子、撑杆
    tilt = np.arctan2(.49, 1.02)
    fall = np.array([0, np.cos(tilt), np.sin(tilt)])
    look = np.cross(X, fall)
    for i in range(4):
        s.plank(np.array([-1.80 + (i + .5) * .4225, 1.74, 1.095]) - look * .045, (.41, 1.13, .085), LIGHT, axes=np.stack([X, fall, look]))
    for t in (-.36, .36):
        s.plank(np.array([-.955, 1.74, 1.095]) + fall * t * 1.02 - look * .115, (1.56, .13, .06), WOOD, axes=np.stack([X, fall, look]))
    s.rod([(-1.64, .94, .06), (-1.64, 1.80, 1.00)], .040, WOOD, 8)
    # 粪叉、麻袋
    s.rod([(-2.18, .50, -.28), (-2.44, 2.16, .03)], (.050, .058), LIGHT, 9)
    s.tube("wood", [(-2.46 + .13 * np.cos(t), 2.28 + .115 * np.sin(t), .045) for t in np.arange(14) / 14 * TAU], .042, carpentry.TONE[WOOD], 9, .05, loop=True)
    s.lathe("brass", (-2.20, .62, -.258), [(0, .05), (.22, .062), (.24, .055)], IRON * 1.7, 12, axis=unit(np.array([-.26, 1.66, .31])))
    s.tube("brass", [(-2.40, .40, -.31), (-2.30, .50, -.30), (-2.17, .53, -.29), (-2.04, .50, -.30), (-1.94, .40, -.31)], .042, IRON * 1.7, 9, .05)
    for x in (-2.40, -2.25, -2.09, -1.94):
        s.tube("brass", [(x, .47, -.300), (x, .28, -.335), (x + .01, .05, -.43)], [.036, .032, .010], IRON * 2.0, 8, .06)
    sack(s, 2.33, 0, .17, .78)


# ================================================================ 野餐桌
def picnic(s):
    for x in (-1.40, 1.40):
        for k in (-1, 1):
            s.plank((x, .07, k * .77), (.33, .14, .42), DARK)
            s.rod([(x, .12, k * .77), (x, 1.62, k * .47)], (.108, .098), WOOD, 9)
            s.plank((x, .41, k * 1.35), (.21, .82, .25), WOOD)
        s.rod([(x, .42, -1.52), (x, .42, 1.52)], .08, LIGHT, 8)
        s.plank((x, 1.55, 0), (.15, .11, 1.55), WOOD)
    s.rod([(-1.46, .77, 0), (1.46, .77, 0)], .085, WOOD, 9)
    for i in range(5):
        s.plank((0, 1.70, -.72 + i * .36), (4.25, .20, .345), LIGHT, warp=.010)
        for x in (-1.40, 1.40):
            s.stud((x, 1.802, -.72 + i * .36), Y, .034, IRON * 1.8)
    for k in (-1, 1):
        for e in (-.145, .145):
            s.plank((0, .89, k * 1.36 + e), (4.65, .18, .28), LIGHT, warp=.010)
    # 桌旗：顺着桌沿垂下去，织出来的条纹，两头流苏
    line = spine([(0, 1.14, -1.035), (0, 1.52, -1.000), (0, 1.77, -.955), (0, 1.832, -.86), (0, 1.830, -.35), (0, 1.830, .55), (0, 1.832, .86), (0, 1.78, .955), (0, 1.56, 1.000), (0, 1.37, 1.030)], .075)
    v = np.linspace(0, 1, 17)
    far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    p = line[:, None] + np.stack([np.broadcast_to(-.98 + .94 * v, (len(line), 17)), .006 * np.cos(v * 9)[None] + np.zeros((len(line), 17)), np.zeros((len(line), 17))], -1)
    hem = np.minimum(far, far[-1] - far)
    p[..., 2] += (np.sign(line[:, 2]) * np.clip(.35 - hem, 0, 1) * .12)[:, None] * np.cos(v * 14)[None]
    stripe = (np.abs(v - .10) < .035) | (np.abs(v - .90) < .035)
    cross = (np.abs(hem - .16) < .030) | (np.abs(hem - .26) < .022)
    diamond = (np.abs((hem[:, None] - .21) / .030) + np.abs(((v * 8) % 1 - .5) * 2.6)) < 1
    color = np.where((stripe[None] | cross[:, None])[..., None], cloth(IVORY), cloth(CORAL, .95))
    s.sheet(p, np.where(diamond[..., None], cloth(TEAL, 1.6), color), .024, up=Y * .5 - Z * .01)
    for z, y, k in ((-1.037, 1.14, -1), (1.032, 1.37, 1)):
        for i in range(15):
            x = -.965 + .91 * i / 14
            s.tube("cloth", [(x, y + .01, z), (x + s.rng.normal(0, .008), y - .10, z + k * .010)], [.020, .013], cloth(IVORY, .9), 5, .06, ends=False)
    jug(s, -1.53, 1.80, .18, .84, PALE, IVORY, turn=.3)
    mug(s, -.57, 1.845, -.32, 1.04, IVORY, turn=-.5)
    mug(s, .30, 1.80, -.42, .90, PALE, turn=.9)
    # 木碗里的面包、奶酪、两只盘子
    grain = np.array(carpentry.TONE[WOOD]) * 1.15
    s.lathe("wood", (1.15, 1.80, .17), [(0, .02), (0, .26), (.02, .30), (.07, .40), (.14, .465), (.19, .490), (.205, .480), (.18, .445), (.10, .36), (.05, .20), (.045, .02)], lambda h, a: grain * (.92 + .10 * np.cos(h * 70))[..., None], 34)
    for x, z, y, a in ((-.13, -.02, .085, 1.35), (.15, .03, .085, 1.75), (.02, .0, .235, 1.5)):
        s.crop(produce.loaf, (x / 1.25, z / 1.25, y / 1.25), a, at=(1.15, 1.83, .17), size=1.25)
    plate_(s, (.62, 1.80, .34), .26)
    s.plate("fruit", [(.50, .23), (.76, .33), (.52, .45)], 0, .12, (.80, .55, .16), .010, worn=(.86, .66, .30), axes=np.array([[1, 0, 0], [0, 0, 1], [0, 1, 0]]), at=(0, 1.83, 0))
    plate_(s, (-1.28, 1.80, -.44), .25)
    for x, z, k in ((-1.35, -.47, .10), (-1.20, -.42, .095), (-1.29, -.34, .09)):
        s.crop(produce.apple, (0, 0, k * .92, 1.0), k, 0, at=(x, 1.815, z))
    # 桌下的点心箱：漆木身、皮扣、绳提手
    s.plank((.54, .25, .80), (.63, .50, .39), kind="paint", tint=TEAL, worn=BARE)
    s.plank((.54, .535, .79), (.68, .12, .44), kind="paint", tint=PALE, worn=BARE)
    for x in (.36, .72):
        s.plank((x, .41, .590), (.065, .30, .022), kind="fruit", tint=(.19, .085, .034), warp=.002)
        s.plank((x, .36, .575), (.085, .070, .016), kind="brass", tint=GOLD, warp=.001)
    s.cord([(.30, .60, .79), (.36, .76, .79), (.54, .82, .79), (.72, .76, .79), (.78, .60, .79)], .032)


def plate_(s, at, r, tint=IVORY):
    s.lathe("fruit", at, [(0, .02), (0, r * .55), (.012, r * .62), (.030, r * .90), (.042, r), (.050, r * .985), (.038, r * .86), (.022, r * .60), (.018, .01)], lambda h, a: np.where((h > .034)[..., None], TEAL * 1.2, tint), 28)


# ================================================================ 路牌
def sign(s):
    # 脚下一堆石头压着杆
    for i in range(11):
        a = i / 8 * TAU + s.rng.normal(0, .10)
        q, y = (.44, .10) if i < 8 else (.20, .22)
        k = s.rng.uniform(.150, .205) if i < 8 else s.rng.uniform(.12, .15)
        s.puff("stone", (-.18 + q * np.cos(a), y, q * .92 * np.sin(a)), (k * 1.15, k * .78, k), np.array([1.12, 1.04, .90]) * s.rng.uniform(.86, 1.08), (.62, .62), yaw=s.rng.random() * 3, tilt=(s.rng.normal(0, .15), s.rng.normal(0, .15)), rows=9, cols=16, bump=.08)
    s.plank((-.18, 1.97, .04), (.26, 3.74, .30), WOOD, yaw=.08, warp=.014)
    s.puff("wood", (-.18, 3.86, .04), (.155, .075, .175), carpentry.TONE[DARK], (.7, .45), yaw=.08, rows=9, cols=20)
    s.lash((-.18, .62, .04), Y, .185, 4, .032)
    s.lash((-.18, 3.70, .04), Y, .180, 3, .030)
    for left, right, low, tint, back in ((-1.23, 1.79, 3.10, PALE, False), (-1.68, 1.03, 2.40, CORAL, True), (-1.03, 1.42, 1.73, IVORY, False)):
        if back:
            outline = [(left, low + .245), (left + .38, low), (right - .02, low + .02), (right, low + .06), (right, low + .43), (right - .02, low + .47), (left + .38, low + .49)]
        else:
            outline = [(left, low + .06), (left + .02, low + .02), (right - .38, low), (right, low + .245), (right - .38, low + .49), (left + .02, low + .47), (left, low + .43)]
        s.plate("paint", outline, -.21, -.055, tint * np.exp(s.rng.normal(0, .05)), .026, worn=BARE * 1.5)
        for x in (-.28, -.08):
            s.stud((x, low + .245, -.212), -Z, .042)
        x0, x1 = (left + .52, right - .14) if back else (left + .14, right - .52)
        light = IVORY if tint is not IVORY else TEAL
        for y in (low + .065, low + .425):                   # 上下两道细线
            s.plank(((x0 + x1) / 2, y, -.214), (x1 - x0, .020, .008), kind="fruit", tint=light * .92, warp=.002)
    # 牌上的画：胡萝卜、锤子、茶缸
    carrot_icon(s, (1.02, 3.345, -.222), .17)
    icon = lambda pts, tint, r: s.tube("fruit", pts, r, tint, 7, .04, flat=.5, up=-Z)
    icon([(-1.02, 2.53, -.222), (-.78, 2.76, -.222)], IVORY, .026)
    icon([(-.90, 2.80, -.226), (-.66, 2.66, -.226)], INK * 3, .055)
    s.plate("fruit", [(.52, 1.86), (.80, 1.86), (.83, 1.90), (.83, 2.10), (.49, 2.10), (.49, 1.90)], -.232, -.208, TEAL, .010)
    icon([(.84, 2.07, -.222), (.92, 2.05, -.222), (.93, 1.96, -.222), (.84, 1.92, -.222)], TEAL, .022)
    for x in (.58, .70):
        icon([(x, 2.13, -.222), (x + .02, 2.16, -.222), (x, 2.19, -.222)], TEAL * 1.6, .012)
    for x, tint in ((-.48, CORAL), (.16, PALE)):             # 牌下挂的小三角布
        s.cord([(x, 1.74, -.13), (x - .03, 1.40, -.14)], .018)
        u, v = np.meshgrid(np.linspace(0, 1, 8), np.linspace(-1, 1, 7), indexing="ij")
        s.sheet(np.stack([x - .03 + v * .135 * (1 - u * .93), 1.42 - .38 * u, -.145 - .03 * np.sin(u * 4 + v)], -1), np.where((u < .14)[..., None], cloth(IVORY), cloth(tint, 1.1)), .016, up=-Z)
    pot(s, .74, 0, .17, .62, flowers=5, petal=(.80, .72, .52))


def carrot_icon(s, at, k):
    at = np.asarray(at, float)
    s.lathe("fruit", at - X * k * .9, [(0, .004), (k * .35, k * .16), (k * .95, k * .30), (k * 1.35, k * .32), (k * 1.48, k * .16), (k * 1.5, .004)], np.array([.74, .225, .030]), 12, axis=X, squash=.35)
    for a in (-.55, 0, .55):
        s.tube("fruit", [at + X * k * .55, at + X * k * .95 + Y * a * k * .5, at + X * k * 1.35 + Y * a * k * .95], [.014, .024, .008], (.13, .28, .06), 6, .04)


# ================================================================ 茶灶
def stove(s):
    c = np.array([-.46, 0, 0])
    # 灶身：一圈圈毛石错缝砌上去，正面留灶门
    radius = lambda y: np.interp(y, [0, .12, .34, .96, 1.13], [.80, .90, .87, .775, .82])
    s.lathe("stone", c, [(0, .02), (0, .74), (.12, .83), (.34, .80), (.96, .70), (1.10, .74)], np.array([.60, .54, .46]), ao=lambda h, a: np.full(np.broadcast(h, a).shape, .55), turns=np.radians(np.linspace(-63, 243, 41)))      # 灶门那一面敞着，看得进膛
    level = [0, .24, .46, .67, .88, 1.10]
    for j, (y0, y1) in enumerate(zip(level[:-1], level[1:])):
        count = 13 if j < 2 else 12
        for i in range(count):
            a = (i + .5 * (j % 2)) / count * TAU + s.rng.normal(0, .03)
            y, high = (y0 + y1) / 2, (y1 - y0) / 2
            if np.sin(a) < -.86 and y0 < .80:                # 灶门：正面 -z
                continue
            r = radius(y)
            half = np.pi / count * r
            s.puff("stone", c + [np.cos(a) * (r - .085), y, np.sin(a) * (r - .085)], (.115, high * .99, half * .99), np.array([1.10, 1.02, .90]) * np.exp(s.rng.normal(0, .12)) * [1, s.rng.uniform(.97, 1.02), s.rng.uniform(.90, 1.02)], (.42, .42), yaw=-a, tilt=(0, s.rng.normal(0, .04)), rows=9, cols=16, bump=.05)
    # 灶膛：熏黑的洞、炭火、两根烧着的柴
    n, m = np.meshgrid(np.linspace(0, 1, 9), np.linspace(0, np.pi, 17), indexing="ij")
    p = np.stack([-.47 + np.cos(m) * .335 * (1 - .25 * n), .20 + np.sin(m) * .50 * (1 - .2 * n), -.84 + .62 * n], -1)
    s.face("stone", p, np.array([.10, .085, .075]) * (1.6 - n)[..., None], None, .75 - .4 * n, out=np.stack([-np.cos(m), -np.sin(m), np.zeros_like(m)], -1))
    q = np.linspace(.02, 1, 5)[:, None, None] * (p[-1] - [-.47, .20, -.22]) + [-.47, .20, -.22]
    s.face("stone", q, (.06, .05, .045), None, .4, out=-Z)
    s.plank((-.47, .185, -.60), (.66, .05, .62), kind="stone", tint=(.22, .20, .18), warp=.01)
    for i in range(34):
        x, z = s.rng.normal(0, .14), s.rng.uniform(-.26, .20)
        k = s.rng.uniform(.040, .068)
        hot = np.exp(-((x / .24) ** 2 + (z / .30) ** 2)) * s.rng.uniform(.55, 1.15)
        s.puff("glow" if hot > .30 else "stone", (-.47 + x, .235 + s.rng.uniform(0, .05), -.64 + z), (k, k * .75, k), np.array([1.55, .52, .14]) * (.55 + hot) if hot > .30 else (.16, .15, .15), (.6, .6), yaw=s.rng.random() * 3, rows=6, cols=9, bump=.15, ao=1.0, glow=float(np.clip(hot * .9, 0, 1)) if hot > .30 else 0.0)
    for a, b in (((-.76, .29, -.72), (-.30, .40, -.45)), ((-.18, .28, -.74), (-.58, .42, -.42))):
        s.tube("log", [a, b], [.058, .050], (.55, .50, .48), 9, .1)
    for x in (-.905, -.040):                                 # 门框：两根石柱一道过梁
        s.plank((x, .43, -.80), (.17, .66, .27), kind="stone", tint=(1.20, 1.12, .98), warp=.016)
    s.plank((-.47, .845, -.79), (1.05, .19, .29), kind="stone", tint=(1.26, 1.18, 1.03), warp=.016)
    # 铁灶面、三道同心圈
    s.lathe("brass", (-.46, 1.09, 0), [(0, .84), (.02, .905), (.05, .94), (.13, .94), (.155, .925), (.160, .90), (.150, .86), (.150, .02)], lambda h, a: IRON * 1.35 * (.92 + .08 * np.cos(a * 3))[..., None], 44)
    for r in (.60, .74):
        s.tube("brass", [(-.46 + r * np.cos(t), 1.243, r * np.sin(t)) for t in np.arange(28) / 28 * TAU], .016, IRON * .8, 6, .10, loop=True)
    # 茶壶：搪瓷身、铜盖圈、弯嘴、缠了藤的提梁
    k = np.array([-.50, 1.25, -.13])
    glaze = lambda h, a: mix(PALE * (.95 + .10 * h)[..., None], TEAL * .75, np.clip((.10 - h) * 9, 0, 1) + (np.abs(h - .50) < .022) * .85)
    s.lathe("fruit", k, [(0, .02), (0, .30), (.02, .36), (.10, .475), (.22, .540), (.36, .555), (.50, .520), (.64, .430), (.72, .345), (.76, .325)], glaze, 40)
    s.lathe("brass", k, [(.745, .30), (.755, .345), (.790, .345), (.800, .325)], GOLD, 32)
    s.lathe("fruit", k, [(.785, .32), (.815, .310), (.860, .255), (.895, .160), (.910, .070), (.912, .01)], PALE, 32)
    s.lathe("wood", k, [(.905, .02), (.905, .050), (.935, .038), (.965, .070), (1.000, .085), (1.040, .065), (1.055, .01)], carpentry.TONE[DARK], 16)
    s.tube("fruit", [k + [0, .28, -.44], k + [0, .33, -.62], k + [0, .47, -.76], k + [0, .66, -.86], k + [0, .80, -.98]], [.135, .110, .086, .068, .062], PALE * .98, 16, .04, ends=False)
    s.lathe("brass", k + [0, .795, -.975], [(-.03, .066), (.0, .078), (.03, .080), (.04, .066), (.02, .052)], GOLD, 18, axis=unit(np.array([0, .14, -.12])))
    t = np.linspace(0, np.pi, 15)
    s.tube("brass", [k + [.515 * np.cos(e), .66 + .60 * np.sin(e), 0] for e in t], .030, IRON * 1.6, 9, .05)
    s.tube("wood", [k + [.515 * np.cos(e), .66 + .60 * np.sin(e), 0] for e in t[4:11]], .056, (.95, .72, .46), 12, .04)
    for e in (-1, 1):
        s.puff("brass", k + [e * .505, .645, 0], (.050, .065, .050), GOLD, rows=8, cols=12)
    # 烟囱：两节铁皮管、铜箍、尖帽
    s.tube("brass", [(.38, .95, .45), (.38, 3.30, .45)], .148, IRON * 1.45, 22, .3, ends=False)
    for y in (1.27, 2.10, 2.48, 3.26):
        s.lathe("brass", (.38, y, .45), [(-.045, .145), (-.045, .172), (.045, .172), (.045, .145)], GOLD * .75 if y != 2.10 else IRON * 1.7, 24, fine=1, sharp=10)
    for a in (.4, 2.5, 4.6):
        s.tube("brass", [(.38 + .13 * np.cos(a), 3.28, .45 + .13 * np.sin(a)), (.38 + .15 * np.cos(a), 3.46, .45 + .15 * np.sin(a))], .016, IRON * 1.6, 6)
    s.lathe("brass", (.38, 3.40, .45), [(.015, .02), (.005, .30), (.0, .345), (.03, .355), (.10, .26), (.19, .13), (.27, .05), (.30, .035), (.33, .045), (.36, .01)], np.array([.13, .36, .34]), 30)
    # 小几、托盘、两只茶缸
    for x in (1.20, 2.04):
        for z in (-.5, .49):
            s.plank((x, .51, z), (.16, 1.02, .17), WOOD)
        s.plank((x, .84, 0), (.09, .11, .84), WOOD)
    for i in range(3):
        s.plank((1.62, 1.08, -.41 + .41 * i), (1.33, .17, .395), LIGHT)
    s.plank((1.62, 1.195, 0), (1.05, .050, .72), kind="paint", tint=DEEP, worn=BARE)
    for z in (-.345, .345):
        s.plank((1.62, 1.235, z), (1.05, .075, .035), kind="paint", tint=DEEP * 1.4, worn=BARE)
    for x in (1.115, 2.125):
        s.plank((x, 1.235, 0), (.035, .075, .72), kind="paint", tint=DEEP * 1.4, worn=BARE)
    mug(s, 1.39, 1.222, -.13, 1.03, IVORY, turn=2.4)
    mug(s, 1.83, 1.222, .11, .92, CORAL, turn=-.5)
    for x, z in ((1.62, -.20), (1.70, -.13), (1.58, -.10)):  # 三块点心
        s.lathe("fruit", (x, 1.222, z), [(0, .02), (0, .058), (.012, .066), (.030, .062), (.040, .04), (.043, .01)], (.62, .38, .13), 14)
    for (x, y, z, r, long, half) in ((-1.57, .21, .20, .19, .83, False), (-1.88, .19, .10, .17, .90, False), (-1.72, .50, .20, .17, .75, True)):
        log(s, (x, y, z - long / 2), (x + .035, y + .01, z + long / 2), r, half=half)


MODELS = dict(produce_stall=stall, supply_handcart=cart, camp_tent=tent, tool_workbench=bench, rain_barrel=barrel, windmill_planter=garden, floatboat_cargo=boat,
              firewood_rack=woodpile, duck_mailbox=mailbox, laundry_rack=laundry, compost_planter=compost, picnic_table=picnic, wayfinding_sign=sign, tea_stove=stove)


def save_vane(s, prop, number, vanes):
    """风叶存成以轴心为原点、摆件自己朝向的网格；位置和朝向另记一行，运行时在朝向之上再转。"""
    hub, chunks = s.vane
    at = lifeparts.place(prop, hub)
    v, t = geo.merge(chunks)
    turn = np.array([s.way(e) for e in np.eye(3)])           # 行：摆件三个轴在世界里的方向
    v["p"] = ((v["p"].astype(float) - at) @ turn.T).astype("f4")
    n = v["n"].astype(float)
    n[:, :3] = n[:, :3] @ turn.T
    v["n"] = np.round(n).astype(v["n"].dtype)
    name = "vane_%s_%s" % (prop["island"], number)
    vanes[name] = dict(name=name, island=prop["island"], at=[round(float(q), 4) for q in at], yaw=round(float(np.degrees(np.arctan2(turn[2][0], turn[2][2]))), 4))
    return geo.save(name, v, [t])[1]


def main(only=None):
    folder = geo.OUT / "mesh"
    if not only:
        for old in folder.glob("*_life_[0-9][0-9].bytes"):
            old.unlink()
    total, vanes = 0, {}
    book = geo.OUT / "vanes.json"
    if only and book.is_file():
        vanes = {row["name"]: row for row in json.loads(book.read_text(encoding="utf-8"))["rows"]}
    for prop in lifeparts.props():
        number = prop["id"].split("_Life", 1)[1][:2]
        if only and prop["model"] not in only and number not in only:
            continue
        for old in folder.glob("*_%s_life_%s.bytes" % (prop["island"], number)):
            old.unlink()
        s = Set(prop)
        MODELS[prop["model"]](s)
        made = s.write()
        if getattr(s, "vane", None):
            made["vane"] = save_vane(s, prop, number, vanes)
        total += sum(made.values())
        print(prop["id"], made, flush=True)
    book.write_text(json.dumps({"rows": [vanes[k] for k in sorted(vanes)]}, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    print("life", total, "triangles")


if __name__ == "__main__":
    main(sys.argv[1:] or None)
