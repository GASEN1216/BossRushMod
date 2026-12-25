"""头顶上的大件：归航钟庭的大钟、拱、柱头和星环，鸣风栈道的九只风铃。

原来这几件是素面的旋转体和方块（VIS_H_BrassLight/Brass/Chalk/Ivory/Limestone/StarGlow、VIS_E_BrassLight/Brass），离镜头又近，
一口十四米宽的光球挂在院子上空，最显塑料。位置、大小照旧，重新出：
  大钟 唇口、三道箍、八道直棱、一格格云头纹和钉头，铜锈顺着雨水往下挂；钟钮、钟舌、挂绳
  拱   两圈错缝拱石，朝外的边做线脚，坐在三层出檐的柱头上（旧拱脚比柱子往外偏了一米半）；钟用铁链挂在锁石底下
  星环 四十块弧形石、里圈一道铜箍、九颗星灯（比镜头还高，平时看见的是它落在院子里的影子）
  风铃 唇口外翻的小钟，四面云头，钟舌底下拴一片会随风摆的布笺
输出 out/mesh/{brass,stone,glow,cloth,wood}_{E,H}_chime_*.bytes。用法：python -X utf8 chimes.py
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bodies  # noqa: E402
import dome  # noqa: E402
import facade  # noqa: E402
import geo  # noqa: E402
import masonry  # noqa: E402
from dome import BRONZE, VERDIGRIS, Mossy  # noqa: E402
from geo import unit  # noqa: E402
from lifekit import CORAL, IRON, TAU, TEAL, X, Y, Z  # noqa: E402
from warekit import Ware  # noqa: E402

BELL = np.array([5.0, 0.0, 251.6])                             # 大钟、拱的中心线
SPAN, INNER, OUTER, DEEP = 52.0, 10.0, 14.05, 6.0              # 起拱高、拱里外半径、拱身进深
RING, HALO = np.array([5.0, 77.0, 257.6]), (20.45, 23.30)      # 星环圆心、里外半径
CHIMES = [(5.25 + 2.4375 * k, 98.2) for k in range(9)]         # 九只风铃的 (x, z)
LIP = 21.22                                                    # 风铃唇口的高


class Shape:
    """一口钟的外形：高 → 半径，外加面上一点的位置和朝向。"""

    def __init__(self, s, at, line):
        self.s, self.at, self.line = s, np.asarray(at, float), np.asarray(line, float)

    def r(self, h):
        return np.interp(h, self.line[:, 0], self.line[:, 1])

    def on(self, a, h, lift=0.0):
        a, h = np.broadcast_arrays(np.asarray(a, float), np.asarray(h, float))
        e = np.ptp(self.line[:, 0]) * .01
        out = np.stack([np.cos(a), np.zeros_like(a), np.sin(a)], -1)
        slope = (self.r(h + e) - self.r(h - e)) / (2 * e)
        n = unit(out - Y * slope[..., None])
        return self.at + out * self.r(h)[..., None] + Y * h[..., None] + n * np.asarray(lift, float)[..., None], n


def rust(s, bands, k, base=BRONZE):
    """钟面的颜色：古铜底，箍下面挂着一道道铜绿，凹处发黑，凸起的地方磨亮。k 是尺度（大钟 1，风铃小）。"""
    def look(h, a):
        cloud = s.noise.at(a * 4.4, h / (2.2 * k)) * .6 + s.noise.at(a * 13 + 9, h / (.7 * k)) * .4
        run = np.clip(s.noise.at(a * 26 + 5, h / (5 * k)) * 1.25 + .12, 0, 1)
        wet = sum(np.exp(-np.clip(b - h, 0, 99) / (1.15 * k)) * (h < b) for b in bands)
        w = np.clip(.16 + .34 * np.clip(cloud + .1, 0, 1) + wet * run * .75, 0, .88)[..., None]
        c = base * np.exp(.13 * cloud)[..., None] * .82
        return c + (VERDIGRIS * .92 - c) * w
    return look


def scroll(turn, size, start=0.0, n=26):
    """一只云头：从外往里卷的螺线，(横, 竖)。"""
    q = np.linspace(0, 1, n)
    a = start + turn * q * TAU * 1.35
    r = size * (1 - q * .80)
    return np.stack([np.cos(a) * r, np.sin(a) * r], -1)


def cloud(s, bell, a, h, size, r, tint, step):
    """贴在钟面上的一朵云头纹：左右两只卷，中间一只大的，底下一道托。"""
    wide = float(bell.r(h))
    curls = [(scroll(1, size * .50, np.pi * 1.0) + [0, size * .30]), (scroll(-1, size * .34, 0.0) + [-size * .62, -size * .10]), (scroll(1, size * .34, np.pi) + [size * .62, -size * .10])]
    curls.append(np.stack([np.linspace(-1.05, 1.05, 12) * size, -size * (.46 - .10 * np.cos(np.linspace(-np.pi, np.pi, 12)))], -1))
    for c in curls:
        p, _ = bell.on(a + c[:, 0] / wide, h + c[:, 1], r * .35)
        s.tube("brass", p, r, tint, 5, step, ends=True)


def great(s, piles):
    """大钟。"""
    line = [(42.00, 7.08), (42.22, 7.27), (42.62, 7.27), (43.05, 6.98), (44.00, 6.32), (45.20, 5.80), (46.80, 5.38), (48.60, 5.02), (50.40, 4.62), (51.60, 4.18), (52.60, 3.50), (53.40, 2.62), (53.95, 1.55), (54.20, .95)]
    bell = Shape(s, BELL, line)
    bands = (43.45, 45.35, 51.35)
    look = rust(s, bands + (54.4,), 1.0)
    s.lathe("brass", BELL, [(42.35, 6.10), (42.02, 6.45)] + line, look, sides=112, fine=5, ao=lambda h, a: np.clip(.70 + .30 * (h - 41.6) / 3, .5, 1) * np.ones_like(a))
    for h in bands:                                                                          # 箍：中间一道圆的，两边各一道细的
        r = float(bell.r(h))
        slope = float(bell.r(h + .2) - bell.r(h - .2)) / .4
        for off, w, up in ((0, .20, .155), (-.36, .085, .075), (.36, .085, .075)):
            c = r + slope * off
            prof = [(h + off + np.sin(q) * w, c + slope * np.sin(q) * w + np.cos(q) * up) for q in np.linspace(-np.pi / 2, np.pi / 2, 6)]
            s.lathe("brass", BELL, prof, lambda q, a: look(q, a) * 1.10, sides=112, fine=1)
    for k in range(8):                                                                       # 八道直棱
        a = TAU * (k + .5) / 8
        h = np.linspace(45.75, 50.95, 12)
        for off in (-.075, .075):
            p, _ = bell.on(a + off * 5.2 / bell.r(h), h, .02)
            s.tube("brass", p, .062, BRONZE * .92, 6, .5)
        for i in range(3):                                                                   # 棱两边各三行三列钉头
            for j in range(3):
                b = TAU * k / 8 + (j - 1) * .165
                p, n = bell.on(b, 50.55 - i * .62, .0)
                s.stud(p, n, .150, BRONZE * 1.10)
        cloud(s, bell, TAU * k / 8, 47.35, 1.10, .072, BRONZE * 1.14, .16)
        h0 = 44.40
        p, n = bell.on(TAU * k / 8, h0, .03)                                                 # 下腰一圈莲瓣撞座
        for q in range(8):
            b = TAU * q / 8
            side = unit(np.cross(Y, n))
            high = np.cross(n, side)
            s.stud(p + side * np.cos(b) * .30 + high * np.sin(b) * .30, n, .120, BRONZE * .98)
        s.stud(p + n * .02, n, .20, BRONZE * 1.18)
    # 钟钮：两股铜龙弯成的提梁，一圈莲座
    s.lathe("brass", BELL, [(54.05, 1.30), (54.10, 1.42), (54.32, 1.46), (54.44, 1.20), (54.50, .60), (54.52, .02)], BRONZE * .95, sides=40, fine=3)
    for z in (-.30, .30):
        q = np.linspace(0, np.pi, 15)
        s.tube("brass", BELL + np.stack([np.cos(q) * .95, 54.35 + np.sin(q) * 1.35, np.full(15, z)], -1), .20, BRONZE * .88, 9, .16)
    s.tube("brass", BELL + np.stack([np.zeros(5), np.full(5, 55.62), np.linspace(-.52, .52, 5)], -1), .24, IRON * 1.7, 10, .2)
    # 挂钟的铁链：一头扣着提梁，一头进锁石
    links = np.arange(55.80, SPAN + INNER + .1, .50)
    for k, h in enumerate(links):
        q = np.linspace(0, TAU, 17)[:-1]
        p = np.stack([np.cos(q) * .21, np.sin(q) * .36, np.zeros(16)], -1)
        s.tube("brass", BELL + Y * h + (p if k % 2 else p[:, [2, 1, 0]]), .085, IRON * 1.7, 7, .10, loop=True)
    # 钟舌
    s.lathe("brass", BELL + X * .66, [(38.29, .02), (38.32, .55), (38.55, 1.10), (38.95, 1.36), (39.30, 1.34), (39.62, 1.05), (39.84, .55), (39.95, .22), (40.4, .16), (42.6, .13)], lambda h, a: rust(s, (39.9,), .4)(h, a) * .9, sides=36, fine=4)


def arch(s, piles):
    """拱：里外两圈拱石错着缝，进深方向三块；外沿一道出挑的线脚石，正中一块锁石。"""
    pile = Mossy(piles, .16, "H")
    centre = BELL + Y * SPAN
    spot = lambda a, r, z: centre + np.array([np.cos(a) * r, np.sin(a) * r, z])
    for r0, r1, count, wide, base in ((INNER, 11.58, 23, DEEP / 2, masonry.LIME * .97), (11.62, 13.58, 29, DEEP / 2 - .10, masonry.CHALK * .94), (13.56, OUTER, 37, DEEP / 2 + .16, masonry.LIME)):
        cut = np.linspace(0, np.pi, count + 1)
        for k, (a0, a1) in enumerate(zip(cut[:-1], cut[1:])):
            gap = .016 / r0
            rows = np.linspace(-wide, wide, 4) if k % 2 else np.array([-wide, -wide * .52, wide * .52, wide])
            for z0, z1 in zip(rows[:-1] + .010, rows[1:] - .010):
                rough = s.rng.uniform(-.025, .025)
                low = [spot(a0 + gap, r0 + .02, z0), spot(a1 - gap, r0 + .02, z0), spot(a1 - gap, r0 + .02, z1), spot(a0 + gap, r0 + .02, z1)]
                high = [spot(a0 + gap, r1 + rough, z0 + .03), spot(a1 - gap, r1 + rough, z0 + .03), spot(a1 - gap, r1 + rough, z1 - .03), spot(a0 + gap, r1 + rough, z1 - .03)]
                dome.chip(pile, s, low, high, masonry.tone(s.rng, base, .08))
    a = np.pi / 2
    e = .085                                                                                 # 锁石：比两圈都高，前后各出一点，中间一颗铜星
    w = DEEP / 2 + .34
    dome.chip(pile, s, [spot(a - e * .8, INNER - .30, -w), spot(a + e * .8, INNER - .30, -w), spot(a + e * .8, INNER - .30, w), spot(a - e * .8, INNER - .30, w)],
              [spot(a - e, OUTER + .28, -w), spot(a + e, OUTER + .28, -w), spot(a + e, OUTER + .28, w), spot(a - e, OUTER + .28, w)], masonry.LIME * 1.05)
    dome.star(s, spot(a, 12.05, -w - .04), -Z, 1.5)
    for x in (-7.0, 17.0):                                                                   # 柱头：三层，一层比一层出得多
        c = np.array([x, 0, BELL[2]])
        for y0, y1, wx, wz, n in ((50.28, 50.66, 2.62, 3.02, 2), (50.66, 51.18, 2.90, 3.30, 3), (51.18, 51.72, 3.12, 3.52, 2)):
            cut = np.linspace(-wz, wz, n + 1)
            for z0, z1 in zip(cut[:-1] + .012, cut[1:] - .012):
                for x0, x1 in ((-wx, -.012), (.012, wx)):
                    box = lambda g, y: [c + np.array([i, y, j]) for i, j in ((x0 + g * (x0 < -.1), z0 + g * (z0 < -wz + .1)), (x1 - g * (x1 > .1), z0 + g * (z0 < -wz + .1)), (x1 - g * (x1 > .1), z1 - g * (z1 > wz - .1)), (x0 + g * (x0 < -.1), z1 - g * (z1 > wz - .1)))]
                    dome.chip(pile, s, box(.05, y0), box(.0, y1), masonry.tone(s.rng, masonry.LIME * 1.0, .05))
        dome.chip(pile, s, [c + np.array([i * 2.15, 51.70, j * 3.02]) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [c + np.array([i * 2.08, SPAN + .02, j * 2.98]) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], masonry.LIME * .95)


def halo(s, piles):
    """星环。"""
    pile = Mossy(piles, .10, "H")
    r0, r1 = HALO
    spot = lambda a, r, z: RING + np.array([np.cos(a) * r, np.sin(a) * r, z])
    for k in range(40):
        a0, a1 = TAU * (k + .018) / 40, TAU * (k + .982) / 40
        w = 1.20 + (.10 if k % 5 == 0 else 0)
        dome.chip(pile, s, [spot(a, r0, z) for a, z in ((a0, -w), (a1, -w), (a1, w), (a0, w))], [spot(a, r1 + (.22 if k % 5 == 0 else 0), z) for a, z in ((a0, -w + .05), (a1, -w + .05), (a1, w - .05), (a0, w - .05))],
                  masonry.tone(s.rng, masonry.LIME if k % 5 == 0 else masonry.CHALK * .95, .06))
    a = np.linspace(0, TAU, 97)[:-1]
    s.tube("brass", np.stack([RING[0] + np.cos(a) * (r0 - .10), RING[1] + np.sin(a) * (r0 - .10), np.full(96, RING[2])], -1), .30, BRONZE * .95, 8, .9, loop=True)
    for k in range(9):
        dome.star(s, spot(TAU * k / 9, r0 - .55, 0), -Z, 1.55)
        s.puff("glow", spot(TAU * k / 9, r0 - .55, 0), (.42, .42, .42), (.62, 1.0, 1.05), e=(.8, .8), rows=8, cols=12)


def chime(s, x, z, k):
    """一只风铃：唇口外翻的小钟，两道箍，四面云头，钟舌拴一片布笺。"""
    at = np.array([x, 0, z])
    line = [(LIP, .905), (LIP + .035, .938), (LIP + .085, .925), (LIP + .20, .835), (LIP + .42, .755), (LIP + .72, .700), (LIP + 1.02, .650), (LIP + 1.24, .575), (LIP + 1.42, .455), (LIP + 1.56, .300), (LIP + 1.63, .170)]
    bell = Shape(s, at, line)
    bands = (LIP + .34, LIP + 1.13)
    tone = BRONZE * float(s.rng.uniform(.86, 1.08))
    look = rust(s, bands + (LIP + 1.7,), .16, tone)
    s.lathe("brass", at, [(LIP + .10, .74), (LIP + .005, .82)] + line, look, sides=44, fine=3, ao=lambda h, a: np.clip(.72 + .5 * (h - LIP), .6, 1) * np.ones_like(a))
    for h in bands:
        r = float(bell.r(h))
        for off, w, up in ((0, .034, .030), (-.062, .013, .014), (.062, .013, .014)):
            slope = float(bell.r(h + .03) - bell.r(h - .03)) / .06
            c = r + slope * off
            s.lathe("brass", at, [(h + off + np.sin(q) * w, c + np.cos(q) * up + slope * np.sin(q) * w) for q in np.linspace(-np.pi / 2, np.pi / 2, 5)], tone * 1.18, sides=44, fine=1)
    spin = float(s.rng.uniform(0, .6))
    for i in range(4):
        a = spin + TAU * i / 4
        cloud(s, bell, a, LIP + .70, .150, .0115, tone * 1.30, .035)
        h = np.linspace(bands[0] + .08, bands[1] - .08, 6)
        p, _ = bell.on(a + TAU / 8, h, .004)
        s.tube("brass", p, .013, tone * 1.15, 5, .2)
        for j in (-1, 0, 1):
            p, n = bell.on(a + j * .20, LIP + 1.30, .0)
            s.stud(p, n, .030, tone * 1.35)
    # 钟钮和挂绳
    q = np.linspace(0, np.pi, 11)
    s.lathe("brass", at, [(LIP + 1.60, .20), (LIP + 1.63, .225), (LIP + 1.68, .20), (LIP + 1.70, .02)], tone, sides=20, fine=2)
    s.tube("brass", at + np.stack([np.cos(q) * .11, LIP + 1.67 + np.sin(q) * .20, np.zeros(11)], -1), .032, tone * 1.05, 7, .04)
    s.cord([at + Y * (LIP + 1.84), at + Y * (LIP + 2.16)], .036)
    # 钟舌、绳、布笺
    s.lathe("brass", at, [(LIP - .46, .02), (LIP - .455, .13), (LIP - .40, .235), (LIP - .33, .265), (LIP - .26, .235), (LIP - .205, .13), (LIP - .18, .05), (LIP - .10, .03), (LIP + .5, .022)], look, sides=22, fine=2)
    top, drop, tint = LIP - .50, .85, (TEAL, CORAL)[k % 2]
    s.cord([at + Y * (LIP - .46), at + Y * (top - .02)], .014)
    turn = float(s.rng.uniform(-.35, .35)) + np.pi * .06
    side, face = np.array([np.cos(turn), 0, np.sin(turn)]), np.array([-np.sin(turn), 0, np.cos(turn)])
    with s.flutter(top, drop, .30):
        u, q = np.meshgrid(np.linspace(-1, 1, 7), np.linspace(0, 1, 12))
        wide = .135 + .012 * np.cos(q * np.pi * 2)
        tail = np.where(q > .93, .055 * (1 - np.abs(u)) * -1, 0)
        p = at + side * (u * wide)[..., None] + Y * (top - q * drop - tail)[..., None] + face * (.030 * np.sin(q * 3.4) * q)[..., None]
        edge = np.where((np.abs(u) > .72) | (np.abs(q - .10) < .035) | (np.abs(q - .86) < .035), 1.0, 0.0)[..., None]
        s.sheet(p, tint * (1 - edge) + np.array([.80, .70, .48]) * edge, thick=.010)
    s.plank(at + Y * (top + .005), (.31, .030, .030), "Sky_WoodDark", axes=np.stack([side, Y, face]), warp=.001)


def main():
    piles = bodies.Piles()
    s = Ware(dict(id="chimeH", kind="chimeH", island="H", at=np.zeros(3), yaw=0.0, scale=1.0))
    great(s, piles)
    arch(s, piles)
    halo(s, piles)
    e = Ware(dict(id="chimeE", kind="chimeE", island="E", at=np.zeros(3), yaw=0.0, scale=1.0))
    for k, (x, z) in enumerate(CHIMES):
        chime(e, x, z, k)
    for sid, kit in (("H", s), ("E", e)):
        rows = {k: list(v) for k, v in kit.gather().items()}
        if sid == "H":
            for (kind, _), chunk in piles.chunks().items():
                rows.setdefault(kind, []).extend(chunk)
        for path in (geo.OUT / "mesh").glob("*_%s_chime_*.bytes" % sid):
            path.unlink()
        print(sid, {kind: facade.split_cells(kind, sid + "_chime", chunk) for kind, chunk in rows.items() if chunk})


if __name__ == "__main__":
    main()
