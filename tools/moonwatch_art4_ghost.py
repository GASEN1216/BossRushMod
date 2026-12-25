"""art4 的碰撞核对之一：挡着却看不见的盒子。

模型换过、挪走或拆掉以后，碰撞盒还留在原地，玩家就会撞上一块空气。这里把 model 步的网格撒成 25 厘米的格子，
再逐个碰撞盒往里看：一格看得见的都没有，就是空盒。空盒的名字写进 moonwatch_art4_ghost.json，build 步照着停用。
另一把尺子（看得见却不挡、撞空、子弹穿过）在 moonwatch_art4_fit.py。
用法：python -X utf8 tools/moonwatch_art4_ghost.py --source <原出击包> --work <目录>
"""
import argparse
import collections
import json
import pickle
import re
import time
from pathlib import Path

import numba as nb
import numpy as np

import moonwatch_art as art
import moonwatch_art4 as art4
import moonwatch_streams as streams

TABLE = Path(__file__).with_name("moonwatch_art4_ghost.json")
CELL = .25
# 一块块地看：主图，和各张副图所在的位置（x、z、x、z、y、y）
AREAS = [(-248, -410, 472, 190, -14, 46), (438, -290, 604, -190, -20, 20), (500, -22, 700, 22, -20, 20), (1050, -35, 1150, 35, -20, 20),
         (1200, -30, 1280, 30, -20, 20), (1335, -22, 1385, 22, -20, 20), (1395, -25, 1505, 25, -20, 20), (1585, -25, 1655, 25, -20, 20)]


def colliders(source):
    """出击包里的全部碰撞体：路径、开没开、层、世界矩阵、中心和大小。"""
    bundle = streams.load_bundle(source, True)
    scene, shared = bundle.files[streams.SCENE], bundle.files[streams.SHARED]
    trans, objects, found = {}, {}, []
    for uid, o in scene.objects.items():
        name = o.type.name
        if name == "Transform":
            t = o.read_typetree()
            trans[uid] = t["m_GameObject"]["m_PathID"], t["m_Father"]["m_PathID"], t["m_LocalPosition"], t["m_LocalRotation"], t["m_LocalScale"]
        elif name == "GameObject":
            t = o.read_typetree()
            objects[uid] = t["m_Name"], bool(t["m_IsActive"]), t["m_Layer"]
        elif name in ("BoxCollider", "MeshCollider", "CapsuleCollider", "SphereCollider"):
            found.append((name, o.read_typetree()))
    owner, world, paths = {t[0]: uid for uid, t in trans.items()}, {}, {}

    def matrix(uid):
        if uid not in world:
            _, up, p, q, s = trans[uid]
            m = np.eye(4)
            m[:3, :3] = art4.quaternion(q) * [s[k] for k in "xyz"]
            m[:3, 3] = [p[k] for k in "xyz"]
            world[uid] = matrix(up) @ m if up else m
        return world[uid]

    def path(uid):
        if uid not in paths:
            g, up = trans[uid][:2]
            name, active, _ = objects[g]
            head, on = path(up) if up else ("", True)
            paths[uid] = (head + "/" if head else "") + name, on and active
        return paths[uid]
    boxes = {}
    for uid in {t["m_Mesh"]["m_PathID"] for name, t in found if name == "MeshCollider"}:
        if uid in shared.objects:
            b = shared.objects[uid].read_typetree()["m_LocalAABB"]
            boxes[uid] = [b["m_Center"][k] for k in "xyz"], [2 * b["m_Extent"][k] for k in "xyz"]
    rows = []
    for name, t in found:
        uid = owner[t["m_GameObject"]["m_PathID"]]
        way, on = path(uid)
        if name == "BoxCollider":
            middle, size = [t["m_Center"][k] for k in "xyz"], [t["m_Size"][k] for k in "xyz"]
        elif name == "MeshCollider":
            middle, size = boxes.get(t["m_Mesh"]["m_PathID"], ([0, 0, 0], [0, 0, 0]))
        else:
            d = 2 * t["m_Radius"]
            middle, size = [t["m_Center"][k] for k in "xyz"], [d, max(d, t.get("m_Height", d)), d]
        rows.append(dict(kind=name, path=way, active=on, trigger=bool(t.get("m_IsTrigger")), enabled=bool(t.get("m_Enabled", 1)), matrix=matrix(uid).astype("f8"), middle=middle, size=size))
    return rows


@nb.njit(cache=True)
def fill(p, t, grid, x0, y0, z0):
    """三角形撒成点，落进哪一格就点亮哪一格。"""
    nz, nx, ny = grid.shape[0], grid.shape[1], grid.shape[2] * 8
    for k in range(t.shape[0]):
        a, b, c = p[t[k, 0]], p[t[k, 1]], p[t[k, 2]]
        side = max(abs(a[0] - b[0]), abs(a[2] - b[2]), abs(b[0] - c[0]), abs(b[2] - c[2]), abs(c[0] - a[0]), abs(c[2] - a[2]), max(a[1], b[1], c[1]) - min(a[1], b[1], c[1]))
        n = min(int(side / .16) + 1, 500)
        for i in range(n + 1):
            for j in range(n + 1 - i):
                u, v = i / n, j / n
                w = 1 - u - v
                x = int((a[0] * u + b[0] * v + c[0] * w - x0) / CELL)
                z = int((a[2] * u + b[2] * v + c[2] * w - z0) / CELL)
                y = int((a[1] * u + b[1] * v + c[1] * w - y0) / CELL)
                if 0 <= x < nx and 0 <= z < nz and 0 <= y < ny:
                    grid[z, x, y >> 3] |= 1 << (y & 7)


class Seen:
    """看得见的东西占了哪些格子。"""

    def __init__(self, work):
        import moonwatch_art4_build as build
        self.build, self.pack = build, art4.Pack(work)
        self.models = pickle.load((work / "model.pkl").open("rb"))["meshes"]
        self.mv, self.mt = np.memmap(work / "model_v.bin", art.RECORD, "r"), np.memmap(work / "model_t.bin", "<u4", "r").reshape(-1, 3)
        self.floor = build.roads.Floor()
        self.grids = [np.zeros((int((a[3] - a[1]) / CELL), int((a[2] - a[0]) / CELL), int((a[5] - a[4]) / CELL / 8)), "u1") for a in AREAS]
        self.states = collections.defaultdict(list)                # 状态组里的件只跟同一组的盒子比
        for row in self.pack.rows:
            mat = self.pack.material(row["mesh"])
            if not row["enabled"] or "/Movers/" in row["path"] or mat and ("vale" in mat["map"] or mat["name"].startswith("MW3") or mat["ripple"] or mat["decal"]):
                continue
            if "/States/" in row["path"]:
                self.states["/".join(row["path"].split("/")[:4])].append(row)
            elif row["active"]:
                self.put(row)

    def shape(self, row):
        uid, matrix = row["mesh"], np.asarray(row["matrix"], "f8")
        if uid in self.models:                                     # 出包那步还要摆正、裁掉的，这里先做一样的
            m = self.models[uid]
            v, t = np.array(self.mv[m["v0"]:m["v1"]]), np.array(self.mt[m["t0"]:m["t1"]])
            if len(v) and "VIS_scatter" in row["path"]:
                v, t, _ = self.build.stalls(v, t, self.floor)
            for place, low, high in self.build.CUTS:
                if place in row["path"] and len(v):
                    t = t[~((v["pos"] >= low) & (v["pos"] <= high)).all(1)[t].all(1)]
            p = v["pos"].astype("f8")
        else:
            m = self.pack.meshes[uid]
            p, t = np.asarray(self.pack.v["pos"][m["v0"]:m["v1"]], "f8"), np.asarray(self.pack.t[m["t0"]:m["t1"]], "i8") - m["v0"]
        if len(p) and not np.allclose(matrix, np.eye(4)):
            p = p @ matrix[:3, :3].T + matrix[:3, 3]
        return p, t.astype("i8")

    def put(self, row, undo=None):
        p, t = self.shape(row)
        if not len(t):
            return
        low, high = p.min(0), p.max(0)
        for a, grid in zip(AREAS, self.grids):
            if low[0] < a[2] and high[0] > a[0] and low[2] < a[3] and high[2] > a[1]:
                if undo is not None:
                    at = tuple(slice(max(int((low[i] - a[k]) / CELL) - 1, 0), int((high[i] - a[k]) / CELL) + 2) for i, k in ((2, 1), (0, 0)))
                    undo.append((grid, at, grid[at].copy()))
                fill(p, t, grid, float(a[0]), float(a[4]), float(a[1]))

    def inside(self, row):
        """盒里（四周放宽 10 厘米，贴地那一层不算）有没有看得见的。→ None 不在这些地方"""
        m, half = row["matrix"], np.abs(np.array(row["size"], "f8"))
        size = half * np.linalg.norm(m[:3, :3], axis=0)
        middle = m[:3, :3] @ np.array(row["middle"], "f8") + m[:3, 3]
        k = next((i for i, a in enumerate(AREAS) if a[0] < middle[0] < a[2] and a[1] < middle[2] < a[3]), None)
        if size.min() <= 0 or k is None:
            return None
        n = [int(np.clip(np.ceil(d / .18) + 1, 2, 60)) for d in size + [.2, 0, .2]]
        wide, bottom = .5 + .1 / size, min(.3, size[1] * .5) / size[1] - .5
        g = np.stack(np.meshgrid(np.linspace(-wide[0], wide[0], n[0]), np.linspace(bottom, .5 + min(.08 / size[1], .2), n[1]), np.linspace(-wide[2], wide[2], n[2]), indexing="ij"), -1).reshape(-1, 3)
        a, grid = AREAS[k], self.grids[k]
        at = (((g * half + row["middle"]) @ m[:3, :3].T + m[:3, 3] - [a[0], a[4], a[1]]) / CELL).astype(int)
        x, y, z = at[((at >= 0) & (at < [grid.shape[1], grid.shape[2] * 8, grid.shape[0]])).all(1)].T
        return bool(((grid[z, x, y >> 3] >> (y & 7)) & 1).any())


def run(source, work, output=None):
    began = time.time()
    seen, groups = Seen(work), collections.defaultdict(list)
    for r in colliders(source):
        if r["trigger"] or not r["enabled"] or any(k in r["path"] for k in ("COL_Wall_O_Air", "/Ground/", "/Movers/")):
            continue                                               # 空气墙、地面本来就看不见；会动的另算
        groups["/".join(r["path"].split("/")[:4]) if "/States/" in r["path"] else ""].append(r)
    empty, total = [], 0
    for key in sorted(groups):
        undo = []
        for row in seen.states.get(key, ()):
            seen.put(row, undo)
        for r in groups[key]:
            hit = seen.inside(r)
            total += hit is not None
            if hit is False:
                empty.append(r)
        for grid, at, old in reversed(undo):
            grid[at] = old
    names = sorted(r["path"].rsplit("/", 1)[1] for r in empty)
    TABLE.write_text(json.dumps(dict(vertices=len(seen.mv), boxes=names), ensure_ascii=False, indent=0) + "\n", encoding="utf8", newline="\n")
    print("ghost 盒子 %d，空盒 %d（出包时停用），%.0fs" % (total, len(names), time.time() - began))
    for k, n in collections.Counter(re.sub(r"\d+", "#", name) for name in names).most_common():
        print("  %4d %s" % (n, k), flush=True)
    return empty


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--source", type=Path, required=True)
    p.add_argument("--work", type=Path, default=art4.WORK)
    o = p.parse_args()
    run(o.source, o.work)
