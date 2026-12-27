"""三种搜刮箱的样子：生活物资、航务补给、星工遗存。进观感包的小件架（kit_loot_<档>__<材质>.bytes），由 kit.py 一起出。

原点在脚下正中，最长边、高不超过 LONG、TALL：搜刮点只验过中心 0.45 m 的净空，箱子本身没有碰撞。
箱盖都掀开着、看得见里头的东西，和摆着当掩体的货箱区别开；三档一眼分得出：瓜果麦袋、青布绳盘、发光的风晶。
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import produce  # noqa: E402
from landmarks import star  # noqa: E402
from lifekit import CORAL, GOLD, IRON, IVORY, TAU, TEAL, X, Y, Z, jug, sack  # noqa: E402
from relics import AZURE, swirl  # noqa: E402
from warekit import DARK, LIGHT, WOOD, Ware  # noqa: E402
from wares import cloth, keg, rope_coil, stencil, straw  # noqa: E402

LONG, TALL = 1.30, 1.20
SKIN = dict(wood="wood", brass="metal", cloth="cloth", fruit="fruit", paint="paint", crystal="gem", glow="glow")      # 造形的材质名 → 小件架上的材质名


def chest(s, w, h, d, tone, side, bands, strap=IRON * 1.5):
    """敞口的箱身：底板、四面各两块板、四角包铁、几道竖着的铁箍。"""
    s.plank((0, .035, 0), (w - .02, .07, d - .02), DARK)
    for y in (.27, .75):
        for k in (-1, 1):
            s.plank((0, h * y + .02, k * (d / 2 - .025)), (w, h * .46, .05), tone)
            s.plank((k * (w / 2 - .025), h * y + .02, 0), (.05, h * .46, d - .10), side)
    for k in (-1, 1):
        for x in bands:
            s.plank((x * w, h * .52, k * (d / 2 + .008)), (.060, h * .98, .016), kind="brass", tint=strap, warp=.001)
            for t in (.14, .50, .86):
                s.stud((x * w, h * t + .01, k * (d / 2 + .017)), Z * k, .014, GOLD)
        for e in (-1, 1):
            s.plank((k * (w / 2 - .028), h * .52, e * (d / 2 + .007)), (.062, h * .98, .015), kind="brass", tint=strap, warp=.001)
            s.plank((k * (w / 2 + .007), h * .52, e * (d / 2 - .028)), (.015, h * .98, .062), kind="brass", tint=strap, warp=.001)


def lid(s, w, d, y, lean, tone, bands, thick=.045, strap=IRON * 1.5):
    """往后掀开的箱盖：铰链在后沿（z = +d/2），lean 是掀起的角度。"""
    with s.sit((0, y, d / 2), x=lean):
        for i in range(3):
            s.plank((0, thick / 2, -(i + .5) * d / 3), (w + .02, thick, d / 3 - .008), tone)
        for x in bands:
            s.plank((x * w, thick + .008, -d / 2), (.060, .016, d + .01), kind="brass", tint=strap, warp=.001)
            s.plank((x * w, -.010, -d / 2), (.055, .020, d * .86), DARK)
            for t in (.12, .88):
                s.stud((x * w, thick + .017, -d * t), Y, .014, GOLD)


def supply(s):
    """生活物资：一箱苹果和面包，靠着一只小木桶、一袋麦子。"""
    with s.sit((-.24, 0, .02), yaw=.10):
        chest(s, .66, .34, .48, LIGHT, WOOD, ())
        for i in range(17):                                  # 冒尖的一堆苹果
            a, q = i * 2.4, .038 * np.sqrt(i + .3)
            s.crop(produce.apple, (0, 0, 0, 1.0), .056 * s.rng.uniform(.93, 1.06), 0 if i % 4 else 1, at=(-.155 + q * np.cos(a) * .92, .335 - q * .42 + (i % 2) * .018, q * np.sin(a) * 1.12))
        s.crop(produce.loaf, (0, 0, 0), 1.45, at=(.17, .27, .02), size=.86)
        s.crop(produce.loaf, (0, 0, 0), 1.75, at=(.20, .34, .05), size=.80)
        straw(s, (.0, .27, 0), .20, .15, 26)
        stencil(s, (0, .19, -.243), -Z, .085)
        with s.sit((.02, .225, .285), x=1.30):                # 箱盖靠在后头
            for i in range(3):
                s.plank((0, .02, -(i - 1) * .155), (.62, .032, .148), LIGHT)
            for x in (-.20, .20):
                s.plank((x, .045, 0), (.07, .022, .44), DARK)
    with s.sit((.37, 0, .16)):
        keg(s, (0, 0, 0), .205, .52, WOOD, 12)
        jug(s, 0, .49, 0, .30, TEAL * 1.6, IVORY, turn=2.2)
    sack(s, .33, 0, -.25, .43, patch=CORAL)


def voyage(s):
    """航务补给：一只长长的船货箱，半边敞着，半边蒙着青布，搁着一盘缆绳、一卷海图。"""
    w, h, d = 1.14, .36, .46
    chest(s, w, h, d, WOOD, LIGHT, (-.24, .24))
    with s.sit((0, 0, 0)):
        for i in range(3):                                   # 右半边还钉着的盖板
            s.plank((.280, h + .035, (i - 1) * d / 3), (.555, .034, d / 3 - .008), LIGHT)
    s.throw((.284, h + .054, 0), .556, d + .02, .13, TEAL * .78, stripe=IVORY * .9, slack=.012, sag=.01)
    s.cord([(.30, h - .05, -d / 2 - .062), (.30, h + .072, -d / 2 - .030), (.30, h + .090, -d / 2 + .02), (.30, h + .090, d / 2 - .02), (.30, h + .072, d / 2 + .030), (.30, h - .05, d / 2 + .062)], .013, straight=True)
    s.cord([(.612, h - .05, 0), (.590, h + .072, 0), (.550, h + .090, 0), (.02, h + .090, 0)], .013, straight=True)
    # 敞着的左半边：干草里垫着瓶子和一卷卷海图
    straw(s, (-.29, .26, 0), .24, .18, 34)
    for i, (x, z) in enumerate(((-.44, -.09), (-.44, .09), (-.33, .0))):
        tint = (np.array([.05, .17, .10]), np.array([.20, .085, .025]), np.array([.06, .13, .17]))[i]
        s.lathe("fruit", (x, .10, z), [(0, .02), (0, .050), (.18, .052), (.235, .027), (.31, .020), (.325, .024), (.34, .020), (.34, .004)], tint, 11, fine=2)
        s.lathe("fruit", (x, .435, z), [(0, .018), (.03, .017), (.032, .003)], (.48, .33, .17), 8, fine=1)
    for (a, b, r) in (((-.25, .32, -.17), (-.06, .56, .10), .034), ((-.20, .30, .14), (-.12, .60, -.12), .030)):
        a, b = np.array(a), np.array(b)
        s.tube("cloth", [a, b], r, cloth(IVORY, .92), 9, .3)
        s.tube("cloth", [a + (b - a) * .52, a + (b - a) * .62], r * 1.10, cloth(CORAL), 9, .3, ends=False)
    rope_coil(s, (.30, h + .088, .01), .145, 3, .020, 2)
    for e in (-1, 1):                                        # 两头的绳把手
        s.cord([(e * (w / 2 + .010), .25, -.10), (e * (w / 2 + .052), .19, -.06), (e * (w / 2 + .058), .17, 0), (e * (w / 2 + .052), .19, .06), (e * (w / 2 + .010), .25, .10)], .016)
    stencil(s, (-.425, .195, -d / 2 - .002), -Z, .105)


def starworks(s):
    """星工遗存：黑木铜边的老箱子，盖子撑着，风晶从箱里和一角长出来，照得箱口发青。"""
    w, h, d = .92, .38, .56
    old = GOLD * .72
    chest(s, w, h, d, DARK, DARK, (-.27, .27), old)
    lid(s, w, d, h + .035, 1.42, DARK, (-.27, .27), .055, old)
    with s.sit((0, h + .035, d / 2), x=1.42):                # 盖里嵌着一幅铜星图
        dots = np.array([(-.17, -.12), (-.09, -.27), (.02, -.20), (.10, -.36), (.18, -.24), (.05, -.44), (-.15, -.42)])
        for i, (u, v) in enumerate(dots):
            star(s, (u, -.006, v), -Y, Z, (.030, .022)[i % 2], GOLD * 1.1, 4, .008)
        for a, b in ((0, 1), (1, 2), (2, 3), (3, 4), (3, 5), (5, 6), (6, 1)):
            s.tube("brass", [(dots[a][0], -.004, dots[a][1]), (dots[b][0], -.004, dots[b][1])], .0045, GOLD * .8, 3, 1.0, ends=False)
    s.plank((0, h + .012, -d / 2 + .024), (w + .01, .028, .058), kind="brass", tint=GOLD, warp=.001)
    for k in (-1, 1):
        s.plank((k * (w / 2 - .024), h + .012, 0), (.058, .028, d - .02), kind="brass", tint=GOLD, warp=.001)
        swirl(s, (k * .145, .20, -d / 2 - .010), X * k, Y, -Z, .062, 1.4, 2.6, .010, GOLD, "brass")
        s.puff("brass", (k * (w / 2 - .02), .012, -d / 2 + .02), (.045, .030, .045), GOLD * .9, (.7, .7), rows=5, cols=8)
    s.lathe("brass", (0, .215, -d / 2 - .004), [(0, .085), (.012, .080), (.014, .062), (.008, .058), (.008, .004)], GOLD, 20, axis=-Z, fine=1)
    star(s, (0, .215, -d / 2 - .014), -Z, Y, .056, AZURE * .9, 8, .014, "fruit")
    s.plank((0, h - .035, 0), (w - .12, .02, d - .12), kind="fruit", tint=(.03, .10, .12), warp=.002)
    for (x, z, tall, lean, r) in ((-.13, .05, .60, (-.06, .02), .088), (-.02, .07, .45, (.12, .03), .072), (-.25, .06, .38, (-.15, .02), .062), (-.12, -.06, .33, (-.02, -.13), .058), (-.23, -.06, .23, (-.13, -.12), .044),
                                  (.02, -.05, .25, (.12, -.11), .046), (.09, .05, .22, (.13, .02), .040), (-.32, .00, .19, (-.10, -.03), .036)):
        s.gem((x, h - .10, z), (x + lean[0], h - .10 + tall, z + lean[1]), r, AZURE, 6, .62, .70)
    # 右半边的老仪器：斜插着的一道环、一只齿轮、一截铜管
    with s.sit((.27, h + .02, .02), yaw=.5, x=.95):
        s.lathe("brass", (0, 0, 0), [(-.014, .118), (-.014, .140), (.014, .140), (.014, .118), (-.014, .118)], GOLD * .95, 26, fine=1, sharp=10)
        s.tube("brass", [(-.13, 0, 0), (.13, 0, 0)], .008, GOLD * .8, 5, 1.0)
        s.puff("brass", (0, 0, 0), (.030, .030, .030), GOLD, rows=6, cols=9)
    with s.sit((.32, h - .02, -.13), yaw=-.6, x=-.35):
        s.lathe("brass", (0, 0, 0), [(0, .02), (0, .075), (.022, .075), (.022, .030), (.034, .026), (.034, .004)], GOLD * .7, turns=np.arange(41) / 40 * TAU, wave=lambda q, a: np.broadcast_to(1 + .16 * (np.arange(a.shape[1]) % 4 < 2), (len(q), a.shape[1])), fine=1, sharp=10)
    s.tube("brass", [(.13, h - .03, -.17), (.25, h + .035, -.19)], .022, GOLD * .85, 9, .2)
    for i in range(5):                                       # 右前脚边也顶出来几根
        a = -1.9 + i * .52
        q = np.array([.40 + .10 * np.cos(a), -.02, -.22 + .12 * np.sin(a)])
        s.gem(q, q + [.07 * np.cos(a), s.rng.uniform(.14, .27), .07 * np.sin(a)], s.rng.uniform(.026, .040), AZURE, 6, .48, .66)


MODELS = dict(supply=supply, voyage=voyage, starworks=starworks)


def build(name):
    """→ {小件架材质名: (顶点, 三角)}。"""
    s = Ware(dict(id="loot_" + name, kind="loot", island="A", at=np.zeros(3), yaw=0.0, scale=1.0))
    MODELS[name](s)
    out = {SKIN[kind]: geo.merge(chunks) for kind, chunks in s.gather().items()}
    p = np.concatenate([v["p"] for v, _ in out.values()])
    size = p.max(0) - p.min(0)
    assert max(size[0], size[2]) <= LONG and size[1] <= TALL and p[:, 1].min() > -.08, (name, size)
    return out


def main():
    rows = []
    for name in MODELS:
        made = build(name)
        for skin, (v, t) in made.items():
            geo.save("kit_loot_%s__%s" % (name, skin), v, [t])
        p = np.concatenate([v["p"] for v, _ in made.values()])
        rows.append(("loot_" + name, sorted(made), sum(len(t) for _, t in made.values()), round(float(np.abs(p[:, [0, 2]]).max()), 2)))
    return rows


if __name__ == "__main__":
    for row in main():
        print("%-16s %-42s %6d tris  reach %.2f" % (row[0], ",".join(row[1]), row[2], row[3]))
