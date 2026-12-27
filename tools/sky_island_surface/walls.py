"""补墙：旧模型缺了的墙、门边和墙脚漏光的缝。out/mesh/ 里的 wall_/wood_/stone_<岛>_walls_*.bytes。

两座大农舍（青穗梯田、镜水寺，同一个模型）的底层只有四根角柱和门窗，没有墙，从屋里看得见草地，人也能横穿过去；
邮亭门边、市集小屋墙脚各漏一道缝。墙面和别的灰墙同一种料，墙脚砌一道石脚，两层之间压一道木梁。
岛体的碰撞是照旧模型的面生成的，旧模型没有的墙就没有碰撞，所以农舍的墙另外带碰撞盒（out/blocks.json）。
在 carpentry.py、masonry.py 之后跑（那两个会清掉同名前缀的网格）。
用法：python -X utf8 walls.py
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import geo  # noqa: E402
import masonry  # noqa: E402
import roofs  # noqa: E402
from geo import unit  # noqa: E402

UP = np.array([0, 1., 0])
FARM = [np.array(p) for p in ((-157.84, -98.54), (-152.27, -95.14), (-155.21, -90.06), (-160.85, -93.32))]      # 底层四角：左前、右前、右后、左后
FARM_MID = np.mean(FARM, 0)
DOOR = (1.57, 4.22)                                            # 门洞在左后—左前那面墙上的起止；洞里往后半米是模型自带的门斗
PLASTER = (.284, .006, .388, .086)                             # 灰泥墙面在贴图里的一块（上层同一面墙）
# 岛、件名、贴图所属材质、屋里一点、深浅、[(起点, 终点, 下, 上, 贴图块, [洞: 起, 止, 下, 上])]
ROWS = [
    ("C", "CottageLarge", "Sky_TripoCottageLarge", FARM_MID, 1.0, [
        (FARM[0], FARM[1], 10.0, 14.26, PLASTER, [(3.52, 5.36, 11.56, 13.34)]),
        (FARM[1], FARM[2], 10.0, 14.26, PLASTER, []),
        (FARM[2], FARM[3], 10.0, 14.26, PLASTER, []),
        (FARM[3], FARM[0], 10.0, 14.26, PLASTER, [(*DOOR, 10.0, 14.0)]),
    ]),
    # 里衬：比原来的墙缩进十几厘米，从缝里看进去是暗的屋里，不是外面的草地
    ("B", "VillageHouseC", "Sky_TripoVillageHouseC", (-37.9, -76.5), .45, [
        ((-42.27, -78.41), (-37.36, -80.92), 5.0, 6.9, (.706, .069, .708, .070), []),
        ((-37.36, -80.92), (-34.02, -74.39), 5.0, 6.9, (.706, .069, .708, .070), []),
    ]),
    ("S2", "PostHouse", "Sky_TripoPostHouse", (-286.6, 108.5), .32, [((-286.76, 105.28), (-283.43, 107.67), 14.0, 17.6, (.777, .087, .778, .088), [])]),
]


def fold(x):
    """贴图块来回翻着铺，接缝处颜色对得上。"""
    x = np.mod(x, 2.0)
    return np.where(x > 1, 2 - x, x)


def panel(mid, a, b, y0, y1, block, holes, wide=3.3):
    """一面墙：按洞口和贴图块切成格子，朝着 mid 的反面。返回顶点位置、法线、UV、遮蔽、三角。"""
    along = np.r_[b[0] - a[0], 0, b[1] - a[1]]
    length = np.linalg.norm(along)
    along /= length
    out = np.cross(UP, along)
    if out @ np.array([a[0] - mid[0], 0, a[1] - mid[1]]) < 0:
        out = -out
    xs = sorted({0.0, length, *np.arange(wide, length, wide), *(h[0] for h in holes), *(h[1] for h in holes)})
    ys = sorted({y0, y1, *(y for y in (y0 + .25, y0 + .9, y1 - .3) if y0 < y < y1), *(h[2] for h in holes), *(h[3] for h in holes)})
    ys = [y for y in ys if y0 <= y <= y1]
    p, uv, ao, t = [], [], [], []
    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            mx, my = (xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2
            if any(h[0] < mx < h[1] and h[2] < my < h[3] for h in holes):
                continue
            k = len(p)
            for x, y in ((xs[i], ys[j]), (xs[i + 1], ys[j]), (xs[i + 1], ys[j + 1]), (xs[i], ys[j + 1])):
                p.append(np.r_[a[0], y, a[1]] + along * x)
                u = fold((x if x < xs[i + 1] else x - 1e-6) / wide)
                uv.append((block[0] + (block[2] - block[0]) * u, block[1] + (block[3] - block[1]) * (y - y0) / (y1 - y0)))
                ao.append(1 - .42 * np.exp(-(y - y0) / .35) - .30 * np.exp(-(y1 - y) / .18))
            t += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
    p, t = np.array(p), np.array(t)
    if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]]) @ out < 0:
        t = t[:, ::-1]
    return p, np.tile(out, (len(p), 1)), np.array(uv), np.array(ao), t


def farms():
    """两座大农舍：岛 → 从青穗梯田那座换过去的函数（点、方向）。"""
    out = {}
    for sid in ("C", "F"):
        place = roofs.register(*(geo.load("VIS_%s_TripoCottageLarge" % s)["v"] for s in ("C", sid)))
        zero = place(np.zeros((1, 3)))[0]
        out[sid] = place, lambda v, place=place, zero=zero: place(np.asarray(v, float).reshape(-1, 3)).reshape(np.shape(v)) - zero
    return out


def trim(sid, place, turn):
    """农舍底层的石脚、层间木梁和墙的碰撞盒。"""
    stones, beams, solid = masonry.Pile("C_walls"), carpentry.Pile("C_walls"), []
    ring = lambda k: FARM_MID + (np.array(FARM) - FARM_MID) * k
    masonry.wall(stones, ring(1.022), ring(1.014), 9.92, 10.58, .33, .62, ("farm", "foot"), base=masonry.LIME * .94, edge=.045, depth=.05, moss=.55)
    for i in range(4):
        a, b = FARM[i], FARM[(i + 1) % 4]
        along = unit(np.r_[b[0] - a[0], 0, b[1] - a[1]])
        side = np.cross(UP, along)
        mid = np.r_[(a[0] + b[0]) / 2, 0, (a[1] + b[1]) / 2]
        side = side if side @ np.r_[mid[0] - FARM_MID[0], 0, mid[2] - FARM_MID[1]] > 0 else -side
        long = float(np.hypot(*(b - a)))
        if i < 2:
            carpentry.plank(beams, mid + UP * 14.20 + side * .05, along, UP, side, (long + .10, .30, .16), "Sky_WoodDark", ("farm", "beam", i))
        # 有门的那面分两段，厚到接上门斗，不留能侧身钻进去的缝
        for k, (x0, x1, deep) in enumerate([(0, long, .40)] if i < 3 else [(0, DOOR[0], .58), (DOOR[1], long, .58)]):
            c = np.r_[a[0], 0, a[1]] + along * (x0 + x1) / 2 + UP * 12.13 - side * (deep / 2 - .03)
            solid.append(dict(name="Farmhouse%d%s" % (i, "ab"[k] if i == 3 else ""), at=place(c[None])[0], axes=(turn(along), UP, turn(side)), size=(x1 - x0, 4.26, deep)))
        if i == 3:                                             # 石脚在门口断开
            stones.rows = [r for r in stones.rows if not (DOOR[0] < (r[0]["p"].mean(0) - [a[0], 0, a[1]]) @ along < DOOR[1] and abs((r[0]["p"].mean(0) - [a[0], 0, a[1]]) @ side) < .5)]
    for pile in (stones, beams):
        pile.name = sid + "_walls"
        for k, (v, t, c) in enumerate(pile.rows):
            v = v.copy()
            v["p"], v["n"][:, :3] = place(v["p"].astype(float)), np.round(turn(v["n"][:, :3].astype(float)))
            pile.rows[k] = v, t, v["p"].mean(0)
    geo.blocks("walls", sid, solid)
    return stones.write() + beams.write()[1]


def main():
    import bodies
    import facade
    folder = geo.OUT / "mesh"
    for old in [p for kind in ("wall_*_walls_*", "wood_*_walls_*", "stone_*_walls_*") for p in folder.glob(kind + ".bytes")]:
        old.unlink()
    count, homes = 0, farms()
    for sid, name, paint, mid, dim, panels in ROWS + [("F", *ROWS[0][1:2], "Sky_TripoCottageLarge", *ROWS[0][3:])]:
        made = [panel(mid, *q) for q in panels]
        base = np.cumsum([0] + [len(m[0]) for m in made])
        p, n, uv, ao = (np.concatenate([m[k] for m in made]) for k in range(4))
        t = np.concatenate([m[4] + base[i] for i, m in enumerate(made)])
        if sid == "F":
            p, n = homes[sid][0](p), homes[sid][1](n)
        piles, tri = bodies.Piles(), p[t].astype(float)
        bodies.plasterwork(piles, sid, name, bodies.Shell(0, "plaster", tri, None, np.full(len(tri), 9.0), np.ones(3)), ("walls", name))
        chunks = piles.rows["wall", sid]
        for v, _ in chunks:
            v["c"][:, :3] = np.round(v["c"][:, :3] * dim)
        count += facade.split_cells("wall", sid + "_walls", chunks)
    print("walls", count, "trim", [trim(sid, *homes[sid]) for sid in homes], "tris")


if __name__ == "__main__":
    main()
