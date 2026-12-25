"""art4 第二步：包里每个三角对回 5.10 导出的哪一件东西。

两种办法。没动过的面：三点世界坐标与导出逐位相同，求和做键、逐角比对。
第三批美术换过精模的面：导出里没有，按「落在哪一件的盒子里」归位（精模都收在原件的盒子里）。
输出 locate.pkl（实例表）与 owner.bin（每个三角的实例号，-1 = 楼体、地面、副图这类不成件的）。
"""
import json
import pickle
import time
from pathlib import Path

import numba as nb
import numpy as np

import moonwatch_art4 as art4
import moonwatch_geometry as geometry

ROOT = Path(__file__).resolve().parents[1]
TOUR = ROOT / "ArtSource/Moonwatch/5.10-art-tour"
EXPORT = TOUR / "base510/export"     # 认件用挪动前的对照底本：包里的面和它逐位相同；现行导出重排过浮点，认不了
FLIP = np.diag([1.0, 1.0, -1.0])
# 枝叶伸出单位盒的两种树（moonwatch_art3_models_a.BOUNDS）
WIDE = {"野漆树": ((-1.40, 0.0, -1.10), (1.25, 1.02, 1.05)), "老杉树": ((-1.16, 0.0, -1.22), (1.16, 1.02, 1.10))}


@nb.njit(cache=True)
def mix(x, y, z):
    a = np.array([x, y, z], np.float64) + 0.0
    k = a.view(np.uint64)
    h = np.uint64(0)
    for i in range(3):
        q = k[i] * np.uint64(0x9E3779B97F4A7C15)
        q ^= q >> np.uint64(29)
        h = (h ^ q) * np.uint64(0xC2B2AE3D27D4EB4F)
        h ^= h >> np.uint64(32)
    return h


@nb.njit(cache=True)
def pack_keys(v, t, keys):
    for i in range(t.shape[0]):
        a, b, c = t[i, 0], t[i, 1], t[i, 2]
        s = [np.float64(v[a, k]) + np.float64(v[b, k]) + np.float64(v[c, k]) for k in range(3)]
        keys[i] = mix(s[0], s[1], s[2])


@nb.njit(cache=True)
def claim(tri, keys, order, v, t, owner, base, faces):
    """tri：导出的一批面（m,3,3）。命中就把 owner 写成 base + 第几件。"""
    n, hit = keys.shape[0], 0
    for i in range(tri.shape[0]):
        s = [np.float64(tri[i, 0, k]) + np.float64(tri[i, 1, k]) + np.float64(tri[i, 2, k]) for k in range(3)]
        h = mix(s[0], s[1], s[2])
        lo, hi = 0, n
        while lo < hi:
            m = (lo + hi) >> 1
            if keys[m] < h:
                lo = m + 1
            else:
                hi = m
        while lo < n and keys[lo] == h:
            j = order[lo]
            lo += 1
            if owner[j] >= 0:
                continue
            for r in range(3):
                same = True
                for q in range(3):
                    p = t[j, q]
                    e = (q + r) % 3
                    if v[p, 0] != tri[i, e, 0] or v[p, 1] != tri[i, e, 1] or v[p, 2] != tri[i, e, 2]:
                        same = False
                        break
                if same:
                    break
            if same:
                owner[j] = base + i // faces
                hit += 1
                break
    return hit


@nb.njit(cache=True)
def settle(v, t, todo, owner, inverse, origin, low, high, ids, start, items, x0, z0, nx, nz, cell, slack):
    """没认出来的面：重心落在哪一件的盒子里就归谁，盒子重叠时取离边最深的。"""
    hit = 0
    for q in range(todo.shape[0]):
        j = todo[q]
        p = (v[t[j, 0], :3] + v[t[j, 1], :3] + v[t[j, 2], :3]) / 3
        cx, cz = int((p[0] - x0) / cell), int((p[2] - z0) / cell)
        if cx < 0 or cz < 0 or cx >= nx or cz >= nz:
            continue
        best, who = slack, -1
        c = cz * nx + cx
        for s in range(start[c], start[c + 1]):
            i = items[s]
            d = -1e9
            for a in range(3):
                x = 0.0
                for b in range(3):
                    x += inverse[i, a, b] * (p[b] - origin[i, b])
                d = max(d, low[i, a] - x, x - high[i, a])
                if d >= best:
                    break
            if d < best:
                best, who = d, i
        if who >= 0:
            owner[j] = ids[who]
            hit += 1
    return hit


def boxes(inst):
    """有名字的摆件的盒子：逆矩阵、原点、单位盒。"""
    pick = [i for i, r in enumerate(inst) if r["kind"]]
    m = np.stack([inst[i]["matrix"] for i in pick])
    low = np.tile(np.array([-.5, 0, -.5]), (len(pick), 1))
    high = np.tile(np.array([.5, 1, .5]), (len(pick), 1))
    for q, i in enumerate(pick):
        if inst[i]["kind"] in WIDE:
            low[q], high[q] = WIDE[inst[i]["kind"]]
    return np.array(pick, "i4"), np.linalg.inv(m[:, :3, :3]), m[:, :3, 3], low, high, m


def runs(pack, v, owner, inst, meshes):
    """第三批精模一件接一件地写进网格，伸出盒子的零碎（根部草叶、碎屑、挑出的枝条）夹在同一件的面中间：
    前后最近的已认面同属一件就归它；夹在两件之间的按离盒子远近归。"""
    pick = {}
    obj = np.array([pick.setdefault((r["kind"], *np.round(r["matrix"][:3, 3], 2)), i) if r["kind"] else -1 for i, r in enumerate(inst)], "i4")
    size = np.array([np.linalg.norm(r["matrix"][:3, :3], axis=0) for r in inst])
    inverse = np.linalg.inv(np.array([r["matrix"][:3, :3] for r in inst]))
    origin = np.array([r["matrix"][:3, 3] for r in inst])
    done = 0
    for r in meshes:
        o = np.asarray(owner[r["t0"]:r["t1"]])
        named = np.flatnonzero((o >= 0) & (obj[np.maximum(o, 0)] >= 0))
        lost = np.flatnonzero(o < 0)
        if not len(lost) or not len(named):
            continue
        q = np.searchsorted(named, lost)
        before, after = named[np.maximum(q - 1, 0)], named[np.minimum(q, len(named) - 1)]
        t = np.asarray(pack.t[r["t0"]:r["t1"]])[lost]
        c = (v[t[:, 0], :3].astype("f8") + v[t[:, 1], :3] + v[t[:, 2], :3]) / 3

        def gap(row):
            x = np.einsum("nab,nb->na", inverse[row], c - origin[row])
            return (np.maximum(np.maximum(np.array([-.5, 0, -.5]) - x, x - np.array([.5, 1, .5])), 0) * size[row]).max(1)
        a, b = o[before], o[after]
        ga, gb = gap(a), gap(b)
        who, d = np.where(ga <= gb, a, b), np.minimum(ga, gb)
        good = (obj[a] == obj[b]) & (d < 3.2) | (d < 1.4)
        o = o.copy()
        o[lost[good]] = who[good]
        owner[r["t0"]:r["t1"]] = o
        done += int(good.sum())
    return done


def carried(inst):
    """巡图版整垛挪过的草垛：底本里还是原位，碰撞和现行导出已经挪了。照两份实体表的差把它们挪过去，不然新造型会比碰撞偏半米。"""
    before, after = ({r[12]: np.array(r[:3], "f8") for r in json.loads((d / "solids.json").read_bytes())["data"] if isinstance(r[12], int) and r[12] >= 0 and r[13] == 0} for d in (EXPORT, TOUR / "export"))
    done = 0
    for who, old in before.items():
        shift = (after[who] - old)[[0, 2, 1]]
        if np.abs(shift).max() < .002:
            continue
        near = [r for r in inst if r["kind"] and abs(r["matrix"][0, 3] - old[0]) < .6 and abs(r["matrix"][2, 3] - old[1]) < .6 and r["kind"] == "草垛"]
        assert len(near) == 1, (who, old, len(near))
        near[0]["matrix"][:3, 3] += shift
        done += 1
    assert done == 2, done
    return done


def run(source, work, output=None):
    began = time.time()
    pack = art4.Pack(work)
    v = np.memmap(work / "verts.bin", "<f4", "r").reshape(-1, 7)
    n = len(pack.t)
    keys = np.empty(n, "u8")
    pack_keys(v, pack.t, keys)
    order = np.argsort(keys, kind="stable").astype("i4")
    keys = keys[order]
    print("locate keyed", n, round(time.time() - began, 1), flush=True)
    owner = np.full(n, -1, "i4")
    inst, hit, total = [], 0, 0
    manifest = geometry.read_manifest(EXPORT)
    for group, rec, mat, attr, faces, world, tint in geometry.batches(EXPORT, manifest):
        pts, ix = geometry.expand(attr, faces, world)
        tri = pts[:, [0, 2, 1]][ix[:, [0, 2, 1]]]
        base = len(inst)
        each = len(faces) if len(tri) == len(world) * len(faces) else len(tri)
        low, high = attr["POSITION"].min(0), attr["POSITION"].max(0)
        # three 局部 → Unity 局部：z 取反
        box = (np.array([low[0], low[1], -high[2]], "f8"), np.array([high[0], high[1], -low[2]], "f8"))
        for i in range(len(world) if each == len(faces) else 1):
            m = np.eye(4)
            m[:3, :3] = FLIP @ world[i][:3, :3] @ FLIP
            m[:3, 3] = FLIP @ world[i][:3, 3]
            inst.append(dict(kind=rec["kind"], model=rec.get("modelKind", ""), path=rec["path"], group=group, region=rec["region"], semantic=rec["semantic"], hard=rec["hard"], material=mat["name"], map=mat.get("map", ""),
                             color=tint[i] * np.array(mat["rgb"], "f4"), matrix=m, low=box[0], high=box[1], faces=each, hits=0))
        hit += claim(tri, keys, order, v, pack.t, owner, base, each)
        total += len(tri)
    print("locate exact %d of %d, carried %d, %.0fs" % (hit, total, carried(inst), time.time() - began), flush=True)
    # 换过精模的面
    ids, inverse, origin, low, high, m = boxes(inst)
    corner = np.array([[x, y, z] for x in (0, 1) for y in (0, 1) for z in (0, 1)], "f8")
    pts = (low[:, None] + corner[None] * (high - low)[:, None]) @ np.swapaxes(m[:, :3, :3], 1, 2) + origin[:, None]
    lo, hi = pts.min(1) - .3, pts.max(1) + .3
    cell, x0, z0 = 6.0, lo[:, 0].min(), lo[:, 2].min()
    nx, nz = int((hi[:, 0].max() - x0) / cell) + 1, int((hi[:, 2].max() - z0) / cell) + 1
    pairs = [(iz * nx + ix, i) for i in range(len(ids)) for iz in range(int((lo[i, 2] - z0) / cell), int((hi[i, 2] - z0) / cell) + 1) for ix in range(int((lo[i, 0] - x0) / cell), int((hi[i, 0] - x0) / cell) + 1)]
    pairs.sort()
    cells = np.array([c for c, _ in pairs])
    start = np.searchsorted(cells, np.arange(nx * nz + 1)).astype("i8")
    items = np.array([i for _, i in pairs], "i4")
    todo = []
    for uid, r in pack.meshes.items():
        mat = pack.material(uid)
        if mat and not mat["map"] and not mat["ripple"] and "/VIS_scatter" in pack.users[uid][0]["path"] or r["name"].startswith("VIS_") and mat and mat["name"] in ("Vertex_One", "Vertex_Two"):
            k = np.arange(r["t0"], r["t1"])
            todo.append(k[owner[r["t0"]:r["t1"]] < 0])
    todo = np.concatenate(todo).astype("i8")
    near = settle(v, pack.t, todo, owner, inverse, origin, low, high, ids, start, items, x0, z0, nx, nz, cell, .08)
    scatter = [r for uid, r in pack.meshes.items() if "/VIS_scatter" in pack.users[uid][0]["path"] and (lambda q: q and not q["map"] and not q["ripple"] and not q["decal"])(pack.material(uid))]
    filled = runs(pack, v, owner, inst, scatter)
    rest = sum(int((owner[r["t0"]:r["t1"]] < 0).sum()) for r in scatter)
    print("locate runs", filled, "scatter left", rest, flush=True)
    count = np.bincount(owner[owner >= 0], minlength=len(inst))
    for i, r in enumerate(inst):
        r["hits"] = int(count[i])
    owner.tofile(work / "owner.bin")
    pickle.dump(inst, (work / "locate.pkl").open("wb"))
    print("MOONWATCH_ART4_LOCATE_OK instances %d exact %d box %d of %d, unnamed %d, %.0fs" % (len(inst), hit, near, len(todo), int((owner < 0).sum()), time.time() - began), flush=True)
