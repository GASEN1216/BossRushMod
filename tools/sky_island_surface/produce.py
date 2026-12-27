"""风铃集三个摊位上的货：out/mesh/fruit_B_*.bytes（瓜果、面包、包心菜）与 wood_B_stall_*（托盘四边的矮挡条）。

旧场景拿铜色、珊瑚色、浅绿的四十八面球冒充货物，每盘五个。这里照原来每盘的位置和朝向重做，占地不出托盘，台面和碰撞不动。
在 carpentry.py 之后跑（它会清掉 wood_* 的旧件）。用法：python -X utf8 produce.py
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import geo  # noqa: E402

FLOOR, UP = 6.852, np.array([0, 1., 0])


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def mix(a, b, k):
    k = np.asarray(k, float)[..., None]
    return np.asarray(a) * (1 - k) + np.asarray(b) * k


class Tray:
    """一盘货：u 沿长边、w 沿短边，坐标都从盘心算起，落在盘面上。"""

    def __init__(self, middle, u, key):
        self.at, self.u, self.w = np.asarray(middle, float), unit(np.asarray(u, float)), None
        self.w = np.cross(self.u, UP)
        self.rng, self.rows = np.random.default_rng(carpentry.seed(key)), []

    def add(self, p, t, tint, ao, spin=0.0, tilt=(0.0, 0.0), move=(0, 0, 0)):
        """局部网格（y 朝上）→ 转、歪、摆到盘里。"""
        p = np.asarray(p, float)
        n = geo.normals(p, t)
        if ((p - p.mean(0)) * n).sum() < 0 and len(p) > 40:
            t, n = np.asarray(t)[:, ::-1], -n
        c, s = np.cos(spin), np.sin(spin)
        turn = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
        for k, a in enumerate(tilt):
            c, s = np.cos(a), np.sin(a)
            turn = (np.array([[1, 0, 0], [0, c, -s], [0, s, c]]) if k == 0 else np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])) @ turn
        frame = np.stack([self.u, UP, self.w])
        q, n = (p @ turn.T + np.asarray(move, float)) @ frame, (n @ turn.T) @ frame
        color = np.concatenate([np.clip(np.broadcast_to(tint, (len(p), 3)), 0, 1) / 2, np.zeros((len(p), 1))], 1)
        self.rows.append((geo.pack(q + [self.at[0], FLOOR, self.at[2]], n, color, q[:, [0, 2]] / .35, ao), np.asarray(t)))


def grid(rows, cols, wrap):
    i, j = np.meshgrid(np.arange(rows - 1), np.arange(cols if wrap else cols - 1), indexing="ij")
    k = (j + 1) % cols
    a, b, c, d = i * cols + j, i * cols + k, (i + 1) * cols + k, (i + 1) * cols + j
    return np.concatenate([np.stack([a, b, c], -1).reshape(-1, 3), np.stack([a, c, d], -1).reshape(-1, 3)])


def ball(rows, cols):
    """球面参数：自顶到底的角、绕一圈的角。"""
    f, a = np.meshgrid(np.linspace(.02, np.pi - .02, rows), np.arange(cols) / cols * 2 * np.pi, indexing="ij")
    return f.reshape(-1), a.reshape(-1), grid(rows, cols, True)


def stalk(length, thick, bend, tint, sides=5):
    """果柄：一小截弯的梗。"""
    s = np.linspace(0, 1, 4)
    line = np.stack([bend * s ** 2, length * s, np.zeros(4)], -1)
    a = np.arange(sides) / sides * 2 * np.pi
    ring = np.stack([np.cos(a), np.zeros(sides), np.sin(a)], -1)
    p = (line[:, None] + ring[None] * (thick * (1.25 - .45 * s + .5 * (s > .9)))[:, None, None]).reshape(-1, 3)
    cap = np.concatenate([p, line[-1:]])
    lid = np.stack([np.arange(sides) + 3 * sides, (np.arange(sides) + 1) % sides + 3 * sides, np.full(sides, 4 * sides)], -1)
    return cap, np.concatenate([grid(4, sides, True), lid]), np.broadcast_to(tint, (len(cap), 3)) * np.append(np.repeat(.75 + .35 * s, sides), 1.3)[:, None]


def pumpkin(tray, at, r, kind):
    rng, ribs = tray.rng, int(tray.rng.integers(8, 11))
    f, a, t = ball(13, ribs * 4)
    groove = np.abs(np.sin(a * ribs / 2))
    rho = np.sin(f) ** .82 * (.86 + .14 * groove ** .6)
    y = np.cos(f) * .76 - .22 * np.exp(-(rho / .30) ** 2) * (f < 1.5) + .12 * np.exp(-(rho / .30) ** 2) * (f > 1.6)
    p = np.stack([np.cos(a) * rho, y, np.sin(a) * rho], -1) * r
    deep, skin = ((.30, .085, .012), (.66, .245, .035)) if kind == 0 else ((.10, .13, .030), (.52, .42, .085)) if kind == 1 else ((.42, .20, .020), (.74, .44, .070))
    tint = mix(deep, skin, np.clip(groove * 1.25, 0, 1)) * (1 + .10 * np.sin(a * 3 + rng.random() * 6))[:, None]
    tint = mix(tint, (.20, .20, .05), np.clip(1 - rho / .42, 0, 1) * (f < 1.5) * .7)
    if kind == 1:                                                     # 青皮带浅纹的那种
        tint = mix(tint, (.56, .50, .20), np.clip(np.sin(a * ribs + np.sin(f * 5) * .9), 0, 1) ** 3 * .6)
    ao = np.clip(.52 + .48 * (1 - f / np.pi) * 1.5, .4, 1) * (.72 + .28 * groove)
    spin, lean, move = rng.random() * 6.28, rng.normal(0, .10, 2), (at[0], r * .74, at[1])
    tray.add(p, t, tint, ao, spin, lean, move)
    q, s, c = stalk(r * .46, r * .105, r * rng.uniform(.10, .30), (.26, .23, .09))
    tray.add(q + [0, r * .50, 0], s, c, .9, spin, lean, move)


def apple(tray, at, r, kind):
    rng = tray.rng
    f, a, t = ball(8, 10)
    rho = np.sin(f) * (1.0 - .10 * np.clip(f / np.pi, 0, 1) ** 2)
    y = np.cos(f) * .92 - .34 * np.exp(-(rho / .26) ** 2) * (f < 1.5) + .16 * np.exp(-(rho / .24) ** 2) * (f > 1.6)
    p = np.stack([np.cos(a) * rho, y, np.sin(a) * rho], -1) * r
    side = .5 + .5 * np.cos(a - rng.random() * 6.28) * np.sin(f) + rng.normal(0, .18)
    red, pale = (((.44, .030, .022), (.58, .40, .085)), ((.72, .19, .13), (.80, .50, .20)), ((.78, .27, .030), (.80, .34, .050)))[kind]
    tint = mix(pale, red, np.clip(side * 1.25 + (.22 if kind == 0 else 0), 0, 1)) * rng.uniform(.86, 1.10)
    tint = mix(tint, (.36, .34, .08), np.clip(1 - rho / .30, 0, 1) * (f < 1.5) * .8)
    spin, lean = rng.random() * 6.28, rng.normal(0, .42, 2)
    tray.add(p, t, tint, np.clip(.46 + .62 * (1 - f / np.pi), .4, 1) * at[3], spin, lean, at[:3])
    if kind < 2:
        q, s, c = stalk(r * .62, r * .075, r * rng.uniform(-.3, .3), (.15, .095, .045), 4)
        tray.add(q + [0, r * .52, 0], s, c, .9, spin, lean, at[:3])


def heap(tray, r, kind):
    """码成两层的一堆，边上缺几个。"""
    step = r * 2.02
    for layer, (cols, rows, y) in enumerate(((int(1.18 / step), int(.88 / step), r * .92), (int(1.18 / step) - 1, int(.88 / step) - 1, r * 2.36))):
        for i in range(cols):
            for j in range(rows):
                edge = i in (0, cols - 1) or j in (0, rows - 1)
                if layer and (tray.rng.random() < (.45 if edge else .10)):
                    continue
                at = np.array([(i - (cols - 1) / 2) * step, y, (j - (rows - 1) / 2) * step]) + tray.rng.normal(0, r * .05, 3) * (1, .3, 1)
                apple(tray, (*at, 1.0 if layer else .80), r * tray.rng.uniform(.92, 1.04), kind)


def loaf(tray, at, turn):
    """乡村面包：烤得深浅不一，面上斜划三刀，刀口发白、边沿翘起一道焦边。"""
    rng = tray.rng
    x, a = (q.reshape(-1) for q in np.meshgrid(np.sin(np.linspace(-1.5, 1.5, 27)), np.arange(14) / 14 * 2 * np.pi, indexing="ij"))
    long, wide, high = .245 * rng.uniform(.92, 1.06), .128 * rng.uniform(.94, 1.06), .118
    fat = np.sqrt(np.clip(1 - np.abs(x) ** 2.6, 0, 1))
    z, y = np.cos(a) * fat, np.sin(a) * fat
    y = np.where(y < 0, y * .45, y)
    cut, lip = np.zeros(len(x)), np.zeros(len(x))
    for k in (-.50, 0, .50):
        cut = np.maximum(cut, np.exp(-((x - k) / .075) ** 4) * np.clip((y - .22) / .25, 0, 1))
        lip = np.maximum(lip, np.exp(-((x - k - .125) / .040) ** 2) * np.clip((y - .22) / .25, 0, 1))
    x = x + .40 * z * (1 - x ** 2)                                    # 网格一圈圈斜着走，刀口才是利落的一道
    p = np.stack([x * long, (y * (1 - .13 * cut + .09 * lip)) * high, z * wide], -1)
    crust = mix((.62, .36, .13), (.36, .15, .042), np.clip(y * .95 + rng.normal(.05, .10), 0, 1))
    tint = mix(mix(crust, (.84, .68, .42), cut * .95), (.24, .085, .022), lip * .75)
    tray.add(p, grid(27, 14, True), tint, np.clip(.50 + .55 * y, .38, 1), turn, rng.normal(0, .05, 2), (at[0], at[2] + high * .47, at[1]))


def cabbage(tray, at, r, settle=None):
    """包心菜：一个浅绿的芯，外面三层叶子一片裹一片，外层的翻开，叶脉发白。
    settle：还种在土里，底下再摊开两圈老叶；它把叶子的点挪到土面以上、箱板以内（点从菜心底下算起，第二个数是离土至少多高）。"""
    rng, spin = tray.rng, tray.rng.random() * 6.28
    f, a, t = ball(7, 10)
    core = np.stack([np.sin(f) * np.cos(a), np.cos(f) * .92, np.sin(f) * np.sin(a)], -1) * r * .80
    lean, move = rng.normal(0, .12, 2), (at[0], r * .70, at[1])
    tray.add(core, t, (.46, .56, .20), np.clip(.9 - f / np.pi * .5, .4, 1), spin, lean, move)
    for ring, (count, top, wide, k0, flare, dark) in enumerate(((4, 1.62, .98, .84, .05, .10), (5, 1.05, .86, .92, .20, .45), (5, .56, .80, 1.00, .42, .85))):
        for i in range(count):
            s, q = np.meshgrid(np.linspace(0, 1, 6), np.linspace(-1, 1, 7), indexing="ij")
            s, q = s.reshape(-1), q.reshape(-1)
            lift = -1.15 + (top + 1.15) * s
            spread = wide * np.sin(np.pi * np.clip(.16 + .62 * s, 0, 1)) ** .7 * np.where(s > .82, np.sqrt(np.clip(1 - ((s - .82) / .20) ** 2, 0, 1)) * .62 + .38, 1)
            turn = (i + ring * .5) / count * 2 * np.pi + rng.normal(0, .10) + q * spread / np.maximum(np.cos(np.clip(lift, -1.2, .9)), .42)
            wave = .035 * np.sin(q * 8 + rng.random() * 6) * np.abs(q) ** 2 * (ring > 0) + .030 * np.sin(q * 5 + 1) * s ** 4 * (ring > 0)
            rib = np.exp(-(q / .10) ** 2)
            far = r * (k0 + flare * s ** 2.4 + wave + .025 * rib * (1 - s) + .012 * i)
            p = np.stack([np.cos(lift) * np.cos(turn), np.sin(lift), np.cos(lift) * np.sin(turn)], -1) * far[:, None]
            vein = np.clip(rib * (1 - .5 * s) + .45 * np.clip(np.sin((s * 5 - np.abs(q) * 1.9) * np.pi), 0, 1) ** 5 * (np.abs(q) < .9), 0, 1)
            tint = mix(mix((.56, .64, .27), (.16, .33, .07), dark * np.clip(.30 + .8 * s, 0, 1)), (.72, .78, .48), vein * .75)
            ao = np.clip(.45 + .50 * (p[:, 1] / r * .5 + .5) + .12 * (ring < 2), .35, 1)
            tray.add(p, grid(6, 7, False), tint, ao, spin, lean, move)
    if settle is None:
        return
    # 老叶：从菜根斜着长出来，先抬后垂，叶边打皱，中间一道白梗；底下那圈搭在土上
    for ring, (count, reach, rise, peak, dark) in enumerate(((6, 1.36, .62, .60, .55), (7, 1.76, .40, .48, 1.0))):
        for i in range(count):
            s, q = np.meshgrid(np.linspace(0, 1, 8), np.linspace(-1, 1, 5), indexing="ij")
            s, q = s.reshape(-1), q.reshape(-1)
            size = rng.uniform(.90, 1.08)
            turn = (i + ring * .5) / count * 2 * np.pi + rng.normal(0, .12)
            half = r * (.56 + .06 * ring) * size * np.sin(np.pi * np.clip(.10 + .74 * s, 0, 1)) ** .8 * np.where(s > .84, np.sqrt(np.clip(1 - ((s - .84) / .19) ** 2, 0, 1)) * .70 + .30, 1)
            ruffle = np.abs(q) ** 3 * (.10 * np.sin(s * 15 + i * 2.1 + np.sign(q) * 1.3) + .05 * np.sin(s * 27 + i)) * r
            out = r * (.34 + reach * size * s)
            high = r * (.30 + size * rise * (2 * s / peak - (s / peak) ** 2)) + ruffle + r * .16 * q ** 2 * (1 - .4 * s) - r * .035 * np.exp(-(q / .10) ** 2)
            c, d = np.cos(turn), np.sin(turn)
            p = np.stack([c * out - d * half * q, high, d * out + c * half * q], -1)
            rib = np.exp(-(q / .085) ** 2)
            vein = np.clip(rib * (1 - .55 * s) + .40 * np.clip(np.sin((s * 6 - np.abs(q) * 2.2) * np.pi), 0, 1) ** 6 * (np.abs(q) < .85), 0, 1)
            tint = mix(mix((.30, .46, .16), (.12, .27, .08), dark * np.clip(.35 + .75 * s, 0, 1)), (.66, .74, .46), vein * .70)
            tint = mix(tint, (.52, .50, .18), np.clip(rng.uniform(-.25, .40) * s ** 3 * np.abs(q), 0, 1))
            tray.add(settle(p + [at[0], 0, at[1]], .012 + .030 * (1 - ring)), grid(8, 5, False), tint, np.clip(.34 + .62 * s, .3, 1))


def trays():
    """三类货盘的盘心和朝向：盘心取五只旧球的平均，朝向取底下那块托板的长边。"""
    boards = geo.load("VIS_B_Life_WoodLight")
    label, count = geo.parts(boards)
    low, high, tris = geo.boxes(boards, label, count)
    slab = [k for k in range(count) if tris[k] == 60]
    out = {}
    for kind in ("BrassLight", "Coral", "LeafLight"):
        m = geo.load("VIS_B_Life_" + kind)
        lab, n = geo.parts(m)
        lo, hi, tr = geo.boxes(m, lab, n)
        c = ((lo + hi) / 2)[tr == 48]
        assert len(c) == 15, kind
        for g in range(3):
            middle = c[g * 5:g * 5 + 5].mean(0)
            k = min(slab, key=lambda k: np.hypot(*((low[k] + high[k]) / 2 - middle)[[0, 2]]))
            v = boards["v"][np.unique(boards["t"][label == k])]
            mid = (v.min(0) + v.max(0)) / 2
            assert np.hypot(*(mid - middle)[[0, 2]]) < .1 and abs(v[:, 1].max() - 6.85) < .02, (kind, g)
            e = v[:, [0, 2]] - v[:, [0, 2]].mean(0)
            d = np.linalg.svd(e, full_matrices=False)[2][0]
            out[kind, g] = np.array([mid[0], FLOOR, mid[2]]), np.array([d[0], 0, d[1]])
    return out


def main():
    rows, pile = [], carpentry.Pile("B_stall")
    for (kind, g), (middle, u) in trays().items():
        tray = Tray(middle, u, ("tray", kind, g))
        rng = tray.rng
        for s in (-1, 1):                                             # 四边矮挡条
            carpentry.plank(pile, middle + tray.w * s * .475 + UP * .052, tray.u, tray.w, UP, (1.28, .034, .125), "Sky_WoodLight", ("stall", kind, g, "long", s))
            carpentry.plank(pile, middle + tray.u * s * .625 + UP * .047, tray.w, tray.u, UP, (.92, .034, .112), "Sky_WoodLight", ("stall", kind, g, "short", s))
        spots = np.array([(-.42, -.22), (-.38, .23), (.02, -.19), (.03, .24), (.43, -.02)])
        if kind == "LeafLight":
            for at in spots:
                cabbage(tray, at + rng.normal(0, .012, 2), rng.uniform(.185, .205))
        elif kind == "Coral":
            heap(tray, (.092, .100, .098)[g], g)
        elif g == 1:
            for i, x in enumerate((-.44, -.15, .15, .44)):
                loaf(tray, (x, rng.normal(0, .02) - .19, 0), 1.5708 + rng.normal(0, .10))
                loaf(tray, (x + .02, rng.normal(0, .02) + .24, 0), 1.5708 + rng.normal(0, .10))
            loaf(tray, (-.16, .02, .105), rng.normal(0, .25))
            loaf(tray, (.27, .05, .105), .9 + rng.normal(0, .2))
        else:
            for i, at in enumerate(spots):
                pumpkin(tray, at, rng.uniform(.195, .235), (0, 2, 1, 0, 2)[i] if g else (0, 0, 2, 1, 0)[i])
        rows += tray.rows
    for old in (geo.OUT / "mesh").glob("fruit_B_[0-9][0-9].bytes"):
        old.unlink()
    for old in (geo.OUT / "mesh").glob("wood_B_stall_*.bytes"):
        old.unlink()
    # 三个摊位隔得远，各成一份
    v, t = geo.merge(rows)
    total = geo.cells("fruit_B", v, t, 24.0, *geo.ISLANDS["B"][0:3:2])
    print("fruit", total, "rims", pile.write())


if __name__ == "__main__":
    main()
