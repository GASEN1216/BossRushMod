"""脚下另加、另改的看不见的碰撞盒（写进 out/blocks.json）。旧碰撞在岛体包里拆不掉，只能往上加。

RAMPS   能走上去的门阶：一级 17–24 厘米，人抬脚最多 25，跑着上、斜着蹭有时顶在第一级。每处拿一块斜放的薄板压在台阶棱上，
        脚底走的就是坡：不陡于 STEEP 度，每条棱都盖住，最上头和平台齐平，坡脚扎进地里。画面不动，人在踏步上脚底离石面最多二十来厘米。
COLUMNS 信箱旁的麻袋：sink.py 给它配的矮盒子（Snug##）半米高，紧挨着又有二十来厘米的石座，人踩石座、踩矮盒、翻过袋口。
        拿三块转着放的盒子围成一墩，顶高从石座上抬脚够不着；矮盒子整个包在里头，撤掉，不留能站人的边。
TALLER  另外几只给人垫脚的矮盒子：抬高几厘米到二十几厘米，旁边的石座、矮根上就迈不上去了，也就翻不到后面的树身、岩石上去。
PLUGS   堵口子的：蛙鸣池、镜水寺的池子一圈石沿三十厘米高，本来迈不进去，偏偏四个角上两段石条接头那里倒了斜棱，外沿只有二十三厘米，
        人从这儿踩进池子，里头四面都是直的三十厘米，再也出不来。每个角拿一只和池沿一样高的盒子补成直的。
  python -X utf8 steps.py        重写这四样。sink.py fit 会把矮盒子重配一遍，跑完它一定接着跑这个
谁踩着谁能翻上去、哪里进得去出不来，拿 climb.py 查。"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

STEEP, OVER, DEEP, THICK = 43.0, .012, .03, .20                 # 最陡几度；板面比第一级高出多少；坡脚扎进地里多深；板多厚
# 岛、名字、第一级踏面的中心 x z、往上走的方向、踏步半宽、每一级外棱在哪（沿往上走的方向，从踏面中心量起）和踏面多高：照旧网格的面量的
RAMPS = [
    ("B", "DoorRamp0", (-12.095, -118.019), (-.4735, -.8808), 1.08, ((-.189, .236), (.189, .448), (.566, .660))),
    ("B", "DoorRamp1", (-12.942, -74.174), (-.5191, .8547), 1.08, ((-.189, .236), (.189, .448), (.566, .660))),
    ("C", "DoorRamp0", (-182.792, -118.905), (.9397, -.3420), .84, ((-.196, .172), (.211, .344), (.618, .529))),
]
# 岛、名字、中心 x z、多宽、顶多高、紧挨着能站人的石座多高：袋肚最宽 0.84 米，袋口高 0.92 米
COLUMNS = [("B", "Sack", (12.140, -61.809), .84, .70, .24), ("S2", "Sack", (-266.130, 107.155), .84, .70, .24)]
# 岛、矮盒子中心 x z、顶抬到多高
TALLER = [
    ("B", 14.310, -60.230, .56), ("B", 14.188, -60.562, .56), ("B", 14.500, -60.650, .56),                                       # 信箱另一边的矮灌木
    ("S2", -263.664, 107.491, .56), ("S2", -263.350, 107.325, .56), ("S2", -263.680, 107.085, .58), ("S2", -263.394, 107.083, .58),
    ("D", -118.06, 122.44, .74), ("D", -152.47, 112.12, .85), ("D", -150.73, 111.44, .66), ("D", -181.19, 44.68, .58),            # 大树的板根、盘根岩两侧、晶簇脚
]
# 岛、名字、中心 x z、多宽、多深、顶多高
PLUGS = [
    ("S1", "KerbCorner0", (-301.0, -112.0), .55, .55, .30), ("S1", "KerbCorner1", (-283.0, -112.0), .55, .55, .30),
    ("S1", "KerbCorner2", (-301.0, -100.0), .55, .55, .30), ("S1", "KerbCorner3", (-283.0, -100.0), .55, .55, .30),
    ("F", "KerbCorner0", (151.052, -77.333), .55, .55, .30), ("F", "KerbCorner1", (198.948, -77.333), .55, .55, .30),
    ("F", "KerbCorner2", (151.052, -47.333), .55, .55, .30), ("F", "KerbCorner3", (198.948, -47.333), .55, .55, .30),
]


def ramp(name, ground, foot, way, half, noses):
    """压在台阶棱上的斜板。"""
    way = np.array([way[0], 0, way[1]]) / np.hypot(*way)
    (s0, h0), (s1, h1) = noses[0], noses[-1]
    h0, h1 = h0 + OVER, h1 + .003
    rise = (h1 - h0) / (s1 - s0)
    assert np.degrees(np.arctan(rise)) <= STEEP, "%s 太陡" % name
    assert all(h0 + (s - s0) * rise > h for s, h in noses), "%s 有一级台阶露在板子上头" % name
    low = s0 - (h0 + DEEP) / rise                               # 坡脚
    along = way * np.cos(np.arctan(rise)) + np.array([0, np.sin(np.arctan(rise)), 0])
    up = np.cross(np.cross(along, (0, 1, 0)), along)
    up /= np.linalg.norm(up)
    face = np.array([foot[0], ground, foot[1]]) + way * (low + s1) / 2 + np.array([0, (h1 - DEEP) / 2, 0])
    return dict(name=name, at=face - up * THICK / 2, axes=(along, up, np.cross(along, up)), size=(np.hypot(s1 - low, h1 + DEEP), THICK, 2 * half))


def column(name, ground, foot, wide, tall):
    """三块转着放的盒子凑成的矮墩。"""
    for k in range(3):
        a = np.radians(60 * k)
        yield dict(name="%s%d" % (name, k), at=(foot[0], ground + (tall - .10) / 2, foot[1]), axes=((np.cos(a), 0, np.sin(a)), (0, 1, 0), (-np.sin(a), 0, np.cos(a))), size=(wide, tall + .10, wide * .43))


def rows(sid):
    ground = geo.ISLANDS[sid][1]
    return ([ramp(name, ground, *rest) for isle, name, *rest in RAMPS if isle == sid]
            + [r for isle, name, foot, wide, tall, _ in COLUMNS if isle == sid for r in column(name, ground, foot, wide, tall)]
            + [dict(name=name, at=(x, ground + (tall - .10) / 2, z), axes=np.eye(3), size=(wide, tall + .10, deep)) for isle, name, (x, z), wide, deep, tall in PLUGS if isle == sid])


def tend(sid):
    """矮盒子：包进麻袋墩子里的撤掉、余下的接着排号，垫脚的抬高。重跑不会再抬第二次。"""
    file, ground = geo.OUT / "blocks.json", geo.ISLANDS[sid][1]
    book = json.loads(file.read_text(encoding="utf8"))["rows"]
    snug = sorted((r for r in book if r["owner"] == "sink" and r["island"] == sid), key=lambda r: int(r["name"][4:]))
    snug = [r for r in snug if not any(isle == sid and np.hypot(r["at"][0] - x, r["at"][2] - z) < wide / 2 + .05 for isle, _, (x, z), wide, _, _ in COLUMNS)]
    for k, r in enumerate(snug):
        r["name"] = "Snug%02d" % k
    for isle, x, z, tall in TALLER:
        if isle == sid:
            mine = [r for r in snug if np.hypot(r["at"][0] - x, r["at"][2] - z) < .03]
            assert len(mine) == 1, "%s 岛 (%.2f, %.2f) 要抬高的矮盒子对不上：sink.py fit 以后位置变了，重新量" % (sid, x, z)
            mine[0]["at"][1], mine[0]["size"][1] = round(ground + (tall - .10) / 2, 3), round(tall + .10, 3)                      # 矮盒子的盒底都在岛面下 10 厘米
    kept = [r for r in book if not (r["owner"] == "sink" and r["island"] == sid)] + snug
    file.write_text(json.dumps({"rows": sorted(kept, key=lambda r: (r["island"], r["owner"], r["name"]))}, indent=1), encoding="utf8")


if __name__ == "__main__":
    for sid in sorted({r[0] for r in RAMPS + COLUMNS + TALLER + PLUGS}):
        geo.blocks("steps", sid, rows(sid))
        tend(sid)
        print(sid, "新立", *(r["name"] for r in rows(sid)), "；抬高 %d 只" % sum(r[0] == sid for r in TALLER))
