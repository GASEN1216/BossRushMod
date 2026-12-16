"""第三批美术：顶点色接地。

不加三角形，只改已有顶点的颜色：物件和楼体贴地的一截按离底高度压暗（接地、积尘），高处不变。
- 物件按实例底面算高度：实例原面里的最低点。只处理普通摆件、植被和边界件，不碰搜刮 / 交互 / 玩法组的识别色，
  也不碰已有精模的四类和本批要换精模的类（它们的明暗由模型自己画）。
- 楼体按 layout 的楼层标高算：VIS_buildings/BLD_<id>/BLD_<id>_{LowWalls,Contents}。屋顶组不动。
"""

import json
import pickle
import re
from collections import defaultdict
from pathlib import Path

import moonwatch_streams as streams
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
LAYOUT = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export/moonwatch_layout.json"
INDEX = ROOT / "Build/MoonwatchArt3-1216/work/index.pkl"
SCENEMAP = ROOT / "Build/MoonwatchArt3-1216/work/scenemap.pkl"
GROUPS = ("_props", "_vegetation", "_boundary")
LOW = 0.80  # 贴地处的明度
REACH = 1.3  # 渐变高度上限（米）；矮件按自身高度的 0.6 倍收


def factor(h, reach):
    t = np.clip(h / reach, 0.0, 1.0)
    return LOW + (1.0 - LOW) * t * t * (3 - 2 * t)


def apply(b, edits, extra, skip_kinds=(), index=None, scenemap=None, **_):
    index = index or pickle.loads(INDEX.read_bytes())
    rows = scenemap or pickle.loads(SCENEMAP.read_bytes())
    # 每个网格：顶点下标 -> (底高, 渐变高度)；同一顶点只取一次（同位置同法线同色即同一记录）。
    plans = defaultdict(list)
    count = defaultdict(int)
    for inst in index["instances"]:
        if inst["kind"] in skip_kinds or not inst["group"].endswith(GROUPS):
            continue
        if inst["found"] != inst["faces"]:
            continue
        for uid, pairs in inst["owners"].items():
            plans[uid].append(("inst", pairs[:, 1]))
        count["instances"] += 1
    layout = json.loads(LAYOUT.read_bytes())
    floors = {b_["id"]: b_["y"] for b_ in layout["buildings"]}
    for r in rows:
        m = re.fullmatch(r"MoonwatchWorld/Visual/VIS_buildings/BLD_(.+)/BLD_\1_(LowWalls|Contents)/[^/]+", r["path"])
        if not m or r["mats"] != ["Vertex_One"]:
            continue
        plans[r["mesh"]].append(("floor", floors[m.group(1)]))
        count["buildingMeshes"] += 1

    def make(uid, items):
        def hook(t, vertices, ix, remove):
            v = vertices.copy()
            done = np.zeros(len(v), bool)
            scale = np.ones(len(v), "f4")
            for kind, data in items:
                if kind == "inst":
                    tri = ix[data]
                    ys = v["pos"][tri][..., 1]
                    base, top = ys.min(), ys.max()
                    reach = min(REACH, 0.6 * max(top - base, 0.05))
                    ids = np.unique(tri)
                    ids = ids[~done[ids]]
                    scale[ids] = factor(v["pos"][ids, 1] - base, reach)
                    done[ids] = True
                else:
                    h = v["pos"][:, 1] - data
                    ids = np.flatnonzero(~done & (h > -0.25) & (h < REACH))
                    scale[ids] = factor(np.maximum(h[ids], 0), REACH)
                    done[ids] = True
            rgb = v["color"][:, :3].astype("f4") * scale[:, None]
            v["color"][:, :3] = np.clip(np.rint(rgb), 0, 255)
            return v

        return hook

    for uid, items in plans.items():
        extra[uid] = make(uid, items)
        edits[uid]  # 无删改也要走一遍重建，把新顶点色写进去
    return dict(count, meshes=len(plans), low=LOW, reach=REACH)
