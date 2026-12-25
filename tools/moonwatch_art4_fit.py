"""换过造型的摆件和原碰撞对不对得上，逐件量四样，高度只看人和子弹到得了的 0.2–1.5 米：
  走进  新造型伸出碰撞的脚印多远：人会走进模型里
  撞空  碰撞的脚印比新造型大出多远：人会撞上空气
  穿过  有造型没碰撞的硬面（立体地量）：子弹会穿过去
  挡空  有碰撞没造型的侧面（立体地量）：子弹会打在空气上
碰撞从原出击包里读，第一次约 40 秒，之后用 --work 里的缓存。
--solve 替每种造型找一组转向、缩放和挪动，写进 moonwatch_art4_fit.json，造型时套上（moonwatch_art4_model.make）。
用法：python -X utf8 tools/moonwatch_art4_fit.py --source <原出击包> --work <目录> [--kinds 种类,种类] [--procs 3] [--each 3] [--table 逐件.tsv] [--list] [--solve]
"""
import argparse
import collections
import json
import pickle
import re
import time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numba as nb
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy import ndimage
from scipy.spatial import ConvexHull, cKDTree

import moonwatch_art4 as art4
import moonwatch_streams as streams

TABLE = Path(__file__).with_name("moonwatch_art4_fit.json")
SOFT = (10, 17)                                          # 叶子和草挡不挡都行
CLOTH = (8,)                                             # 布挡人，子弹打得穿
LATER = "集市摊棚", "摊位棚架"                             # 出包那步（moonwatch_art4_build.stalls）才摆正，造型时量它没有意义
SIZES = {0: 4, 1: 2, 2: 1, 3: 1, 4: 2, 5: 2, 6: 1, 7: 1, 8: 2, 9: 2, 10: 4, 11: 4}


def triangles(tree, res):
    """碰撞网格 → 顶点、三角。"""
    data, count = tree["m_VertexData"], tree["m_VertexData"]["m_VertexCount"]
    raw = bytes(data["m_DataSize"])
    if not raw:
        res.Position = tree["m_StreamData"]["offset"]
        raw = res.read_bytes(tree["m_StreamData"]["size"])
    channel = data["m_Channels"][0]
    assert channel["format"] == 0 and channel["dimension"] & 15 == 3 and channel["stream"] == 0, channel
    stride = sum(SIZES[c["format"]] * (c["dimension"] & 15) for c in data["m_Channels"] if c["stream"] == 0)
    stride = (stride + 3) // 4 * 4
    pos = np.frombuffer(raw, "u1", count * stride).reshape(count, stride)[:, channel["offset"]:channel["offset"] + 12].copy().view("<f4").astype("f8")
    wide = 4 if tree["m_IndexFormat"] else 2
    index = np.frombuffer(bytes(tree["m_IndexBuffer"]), "<u%d" % wide).astype("i8")
    return pos, np.concatenate([index[s["firstByte"] // wide:][:s["indexCount"]] + s["baseVertex"] for s in tree["m_SubMeshes"]]).reshape(-1, 3)


def split(pos, tri):
    """按相连分块，每块一组点。"""
    spots, back = np.unique(np.round(pos, 3), axis=0, return_inverse=True)
    t = back.ravel()[tri]
    a, b = t[:, [0, 1]].T.ravel(), t[:, [1, 2]].T.ravel()
    label = connected_components(coo_matrix((np.ones(len(a), "i1"), (a, b)), (len(spots),) * 2), directed=False)[1]
    used = np.unique(t)
    order = used[np.argsort(label[used], kind="stable")]
    return [q for q in np.split(spots[order], np.flatnonzero(np.diff(label[order])) + 1) if len(q) > 3]


def solids(source, work):
    """摆件的全部碰撞块：[(碰撞体名, 点)]，一块就是一个凸体。"""
    cache = work / "solids.pkl"
    if cache.exists():
        return pickle.load(cache.open("rb"))
    bundle = streams.load_bundle(source, True)
    scene, shared, res = (bundle.files[n] for n in (streams.SCENE, streams.SHARED, streams.RESOURCE))
    trans, names, found = {}, {}, []
    for uid, o in scene.objects.items():
        name = o.type.name
        if name == "Transform":
            trans[uid] = o.read_typetree()
        elif name == "GameObject":
            t = o.read_typetree()
            names[uid] = t["m_Name"], t["m_IsActive"]
        elif name in ("BoxCollider", "MeshCollider"):
            found.append((name, o.read_typetree()))
    own, world = {t["m_GameObject"]["m_PathID"]: u for u, t in trans.items()}, {}

    def matrix(uid):
        if uid not in world:
            t = trans[uid]
            m = np.eye(4)
            m[:3, :3] = art4.quaternion(t["m_LocalRotation"]) * [t["m_LocalScale"][k] for k in "xyz"]
            m[:3, 3] = [t["m_LocalPosition"][k] for k in "xyz"]
            up = t["m_Father"]["m_PathID"]
            world[uid] = matrix(up) @ m if up else m
        return world[uid]

    out, seen = [], {}
    corner = np.array([(a, b, c) for a in (-.5, .5) for b in (-.5, .5) for c in (-.5, .5)])
    for kind, t in found:
        name, active = names[t["m_GameObject"]["m_PathID"]]
        if re.match(r"COL_Wall_O_(Air|Indoor)|COL_Ground|s_|(?!COL_)", name) or not active or t.get("m_IsTrigger") or not t.get("m_Enabled", 1):
            continue
        m = matrix(own[t["m_GameObject"]["m_PathID"]])
        if kind == "BoxCollider":
            pieces = [corner * [t["m_Size"][k] for k in "xyz"] + [t["m_Center"][k] for k in "xyz"]]
        else:
            mesh = t["m_Mesh"]["m_PathID"]
            if mesh not in seen:
                seen[mesh] = split(*triangles(shared.objects[mesh].read_typetree(), res))
            pieces = seen[mesh]
        out += [(name, (p @ m[:3, :3].T + m[:3, 3]).astype("f4")) for p in pieces]
    pickle.dump(out, cache.open("wb"))
    return out


def dots(tri, step):
    """三角面上撒点，约 step 米一个。"""
    a, b, c = tri[:, 0], tri[:, 1], tri[:, 2]
    n = np.clip(np.ceil(np.maximum(np.linalg.norm(b - a, axis=1), np.linalg.norm(c - a, axis=1)) / step), 1, 40).astype(int)
    out = []
    for k in np.unique(n):
        g = np.array([(i + 1 / 3, j + 1 / 3) for i in range(k) for j in range(k - i)]) / k
        w = n == k
        out.append((a[w, None] + (b - a)[w, None] * g[None, :, :1] + (c - a)[w, None] * g[None, :, 1:]).reshape(-1, 3))
    return np.concatenate(out) if out else np.zeros((0, 3))


def flatten(points):
    """一块碰撞在地上的脚印 → 凸多边形的半平面和边上的点。"""
    hull = ConvexHull(points[:, [0, 2]], qhull_options="QJ")
    ring = points[hull.vertices][:, [0, 2]]
    edge = np.concatenate([a + (b - a) * np.arange(0, 1, .03 / max(np.linalg.norm(b - a), .03))[:, None] for a, b in zip(ring, np.roll(ring, -1, 0))])
    return hull.equations, edge


BODY = .32                                                  # 人的半径


@nb.njit(cache=True)
def _inside(p, plane, first, box, slack):
    out, d = np.zeros(len(p), np.bool_), p.shape[1]
    for i in range(len(p)):
        for k in range(len(first) - 1):
            ok = True
            for a in range(d):
                if p[i, a] < box[k, a] or p[i, a] > box[k, d + a]:
                    ok = False
                    break
            if ok:
                for j in range(first[k], first[k + 1]):
                    s = plane[j, d]
                    for a in range(d):
                        s += plane[j, a] * p[i, a]
                    if s >= slack:
                        ok = False
                        break
            if ok:
                out[i] = True
                break
    return out


class Hulls:
    """一组凸体（或地上的凸多边形）：半平面首尾相接，每块带一只外框，先看外框再细算。"""
    def __init__(self, planes, points):
        self.plane = np.concatenate(planes).astype("f8")
        self.first = np.cumsum([0] + [len(q) for q in planes])
        self.box = np.array([np.concatenate([q.min(0), q.max(0)]) for q in points], "f8")

    def holds(self, p, slack):
        grow = 3 * slack + .06
        half = self.box.shape[1] // 2
        return _inside(np.ascontiguousarray(p, "f8"), self.plane, self.first, self.box + np.repeat([-grow, grow], half), slack)


def touched(plates, edge):
    """人从外头走过来，身子能碰到哪些地方。→ (5 厘米一格的图, 起点)。笼子里、桌面底下走不到的不算。"""
    low, high = edge.min(0) - .8, edge.max(0) + .8
    axes = [np.arange(low[k], high[k], .05) for k in (0, 1)]
    X, Z = np.meshgrid(*axes, indexing="ij")
    free = ~plates.holds(np.stack([X.ravel(), Z.ravel()], -1), BODY).reshape(X.shape)
    label, _ = ndimage.label(free)
    return ndimage.distance_transform_edt(label != label[0, 0]) * .05 <= BODY + .03, low


class Block:
    """一件摆件的原碰撞。"""
    def __init__(self, pieces, floor, high=1.5):
        self.floor, self.high, solid, body, shell, sides, plates, edges = floor, high, [], [], [], [], [], []
        for p in pieces:
            p = np.asarray(p, "f8")
            try:
                hull = ConvexHull(p, qhull_options="QJ")
                if p[:, 1].min() < floor + high - .05 and p[:, 1].max() > floor + .25:
                    plate, edge = flatten(p)
                    plates.append(plate)
                    edges.append(edge)
            except Exception:
                continue
            solid.append(hull.equations)
            body.append(p)
            shell.append(dots(p[hull.simplices], .05))
            sides.append(dots(p[hull.simplices[np.abs(hull.equations[:, 1]) < .6]], .06))
        self.ok = bool(shell) and bool(edges)
        if self.ok:
            self.solid, self.plates = Hulls(solid, body), Hulls(plates, edges)
            self.shell, self.sides, self.edges = cKDTree(np.concatenate(shell)), np.concatenate(sides), np.concatenate(edges)
            self.sides, self.rim = self.sides[self.band(self.sides, .25)], cKDTree(self.edges)
            self.reach, self.start = touched(self.plates, self.edges)
            open_ = self.edges[self.near(self.edges)]                  # 碰撞块藏在别的块里头、人碰不到的边不算「撞空」
            self.edges = open_ if len(open_) else self.edges

    def near(self, flat):
        """人从外头走过来碰得到的点。"""
        cell = np.clip(((flat - self.start) / .05).astype(int), 0, np.array(self.reach.shape) - 1)
        return self.reach[cell[:, 0], cell[:, 1]]

    def band(self, p, low=.2):
        return (p[:, 1] > self.floor + low) & (p[:, 1] < self.floor + self.high)

    def compare(self, hard, every, tough=None):
        """hard 挡人的面，tough 挡子弹的面（不给就和 hard 一样），every 全部面：都是撒上去的点 → 走进、撞空、穿过、挡空，各是 (点, 深)。"""
        tough = hard if tough is None else tough
        hard, tough = hard[self.band(hard)], tough[self.band(tough)]
        flat = hard[:, [0, 2]]
        walk, through = np.zeros(len(hard)), np.zeros(len(tough))
        if len(hard):
            w = np.flatnonzero(self.near(flat))
            w = w[~self.plates.holds(flat[w], .01)]
            walk[w] = self.rim.query(flat[w])[0]
        if len(tough):
            w = np.flatnonzero(~self.solid.holds(tough, .012))
            through[w] = self.shell.query(tough[w])[0]
        near = every[self.band(every, .1)]
        bump = cKDTree(near[:, [0, 2]], balanced_tree=False, compact_nodes=False).query(self.edges)[0] if len(near) else np.full(len(self.edges), 9.)
        empty = cKDTree(every, balanced_tree=False, compact_nodes=False).query(self.sides)[0] if len(self.sides) and len(every) else np.zeros(len(self.sides))
        return (hard, walk), (self.edges, bump), (tough, through), (self.sides, empty)


LIMIT = .10, .15, .15, .20                               # 四样各超过多少才算


def gauge(world, tri, cls, pieces, floor):
    """cls：每个三角的材质类别。"""
    block, soft = Block(pieces, floor), np.isin(cls, SOFT)
    return block.compare(dots(world[tri[~soft]], .05), dots(world[tri], .05), dots(world[tri[~soft & ~np.isin(cls, CLOTH)]], .05)) if block.ok else None


def area(points):
    """占多少：立体的按平方米（10 厘米一格），平面的按 10 厘米一格的格数折成平方米。"""
    return len(np.unique(np.floor(points * 10).astype(int), axis=0)) / 100


def sum_up(rows):
    out = []
    for (points, deep), limit in zip(rows, LIMIT):
        w = deep > limit
        flat = points if points.shape[1] == 2 else points[:, [0, 2]] if limit == LIMIT[0] else points
        out += [area(flat[w]), float(np.percentile(deep[w], 90)) if w.any() else 0.]
    return out


def flatten_slope(job):
    """世界坐标 → 这一件自己的坐标：底面中心是原点、脚下的坡放平。坡上的件一头高一头低，不放平就切不出同一层。"""
    m = job[2]
    size = np.linalg.norm(m[:3, :3], axis=0)
    back = np.linalg.inv(m[:3, :3] / size).T
    return size, lambda p: (np.asarray(p, "f8") - m[:3, 3]) @ back + [0, size[1] / 2, 0]


def part(args):
    import moonwatch_art4_model as model
    jobs, bag = args
    out = []
    for index, job, near in jobs:
        q, _, _ = model.make(job)
        _, local = flatten_slope(job)
        r = gauge(local(q.pos), q.tri, np.asarray(q.cls)[q.tri[:, 0]], [local(bag[k]) for k in near], 0.)
        out.append((index, job[1], sum_up(r) if r else None))
    return out


def close(job, tree, points):
    """属于这一件的碰撞块。坡上的块往地里伸得很深，不能看整块的中心高，只看露出来的那一截；
    坡上的件是顺着坡斜剪的（竖轴还朝天），要先把坡放平再量高低，不然高的那一头会被当成别的东西。"""
    m = job[2]
    size = np.linalg.norm(m[:3, :3], axis=0)
    turn, low, high = np.linalg.inv(m[:3, :3] / size).T, -size[1] / 2 - .02, size[1] / 2
    near = []
    for k in tree.query_ball_point(m[[0, 2], 3], np.hypot(size[0], size[2]) / 2 + .2):
        local = (points[k] - m[:3, 3]) @ turn
        out = local[local[:, 1] > low]
        if not len(out) or out[:, 1].max() < low + .07 or np.median(out[:, 1]) > high + .3 or local[:, 1].min() > high:
            continue
        if (np.abs((out[:, [0, 2]].min(0) + out[:, [0, 2]].max(0)) / 2) < size[[0, 2]] / 2 + .12).all():
            near.append(k)
    return near


def measure(source, work, kinds=None, procs=3, listing=False, each=0, sheet=None):
    import moonwatch_art4_model as model
    began = time.time()
    bag = solids(source, work)
    points = [p for _, p in bag]
    middle = np.array([(p.min(0) + p.max(0)) / 2 for p in points])
    tree = cKDTree(middle[:, [0, 2]])
    inst = pickle.load((work / "locate.pkl").open("rb"))
    _, todo = model.jobs(inst)
    names = {tuple(np.round(r["matrix"][:3, 3], 2)): r["kind"] for r in inst if r["kind"]}
    rows, first, seen = [], {}, collections.Counter()
    for index, job in enumerate(todo):
        if job[0] != "kind":
            continue
        kind = names[tuple(np.round(job[2][:3, 3], 2))]
        if kind in LATER or kinds and kind not in kinds and job[1] not in kinds:
            continue
        if each and seen[kind, job[1]] >= each:
            continue
        seen[kind, job[1]] += 1
        rows.append((index, job, close(job, tree, points)))
        first[index] = kind
    print("fit 摆件", len(rows), "碰撞块", len(points), "%.0fs" % (time.time() - began), flush=True)
    groups = [rows[i::procs] for i in range(procs)]
    packs = []
    for g in groups:
        need = sorted({k for *_, near in g for k in near})
        packs.append((g, {k: points[k] for k in need}))
    if procs > 1 and len(rows) > 60:
        with ProcessPoolExecutor(procs) as pool:
            found = [r for g in pool.map(part, packs) for r in g]
    else:
        found = [r for p in packs for r in part(p)]
    table = collections.defaultdict(list)
    for index, name, r in found:
        table[first[index], name].append((index, r))
    if sheet:                                                       # 逐件一行：在哪、多大、四样各多少平方米和最深多少
        with open(sheet, "w", encoding="utf8", newline="\n") as f:
            for (kind, name), v in table.items():
                for index, r in sorted(v, key=lambda e: e[0]):
                    m = todo[index][2]
                    f.write("\t".join([str(index), kind, name, *("%.2f" % q for q in (*m[:3, 3], *np.linalg.norm(m[:3, :3], axis=0))), *(("%.3f" % q for q in r) if r else ())]) + "\n")
    out = []
    for (kind, name), v in table.items():
        none = sum(r is None for _, r in v)
        v = [(i, r) for i, r in v if r]
        if not v:
            print("%s 没有碰撞 ×%d" % (kind, none))
            continue
        a = np.array([r for _, r in v])
        out.append((a[:, ::2].sum(), kind, name, len(v), none, a, [i for i, _ in v]))
    print("%-16s %-12s %4s | 走进 件 平方米/件 最深 | 撞空 | 穿过 | 挡空" % ("原种类", "新造型", "件"))
    for _, kind, name, n, none, a, ids in sorted(out, key=lambda r: -r[0] / r[3]):
        cell = lambda c: "%4d %5.2f %3.0fcm" % ((a[:, c] > .01).sum(), np.median(a[:, c]), 100 * a[:, c + 1].max())
        where = ""
        if listing:
            where = " (%.1f, %.1f)" % tuple(todo[ids[int(np.argmax(a[:, ::2].sum(1)))]][2][[0, 2], 3])
        print("%-16s %-12s %4d | %s | %s | %s | %s%s" % (kind, name if name != kind else "·", n, cell(0), cell(2), cell(4), cell(6), where))
    total = np.concatenate([r[5] for r in out])
    print("fit 合计 走进 %.1f 撞空 %.1f 穿过 %.1f 挡空 %.1f 平方米；走进 >10cm 的 %d 件，%.0fs" % (*total[:, ::2].sum(0), (total[:, 0] > .01).sum(), time.time() - began), flush=True)
    return out


def turned(points, turn):
    c, d = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    return points @ np.array([[c, 0, -d], [0, 1, 0], [d, 0, c]])


def tune(args):
    """一种造型：拿两三件，在各自的局部坐标里试转向、缩放、挪动，让四样加起来最小。"""
    import moonwatch_art4_model as model
    key, rows, bag = args
    rng, items = np.random.default_rng(5), []
    for job, near in rows:
        size, local = flatten_slope(job)
        block = Block([local(bag[k]) for k in near], 0.)
        if not block.ok:
            continue
        q, _, _ = model.make(job, raw=True)
        cls = np.asarray(q.cls)[q.tri[:, 0]]
        soft, cloth = np.isin(cls, SOFT), np.isin(cls, CLOTH)
        pos = local(q.pos)
        thin = lambda p, n: (p, 1) if len(p) <= n else (p[rng.choice(len(p), n, replace=False)], len(p) / n)
        block.sides, times = thin(block.sides, 1500)
        items.append((block, *thin(dots(pos[q.tri[~soft]], .06), 2000), *thin(dots(pos[q.tri[~soft & ~cloth]], .06), 1500), thin(dots(pos[q.tri], .06), 4000)[0], times))
    if not items:
        return key, None, 0, 0
    square, tall = abs(size[0] - size[2]) < .08 * size[0], size[1] > 2.2          # 高过两米二的上半截量不着，不许动高矮
    small = .96 if cloth.mean() > .5 else .86                      # 盖着布的：布底下本来就空一圈，不许为了贴里头的东西把布缩小

    def cost(turn, v):
        total = 0
        move = lambda p: turned(p, turn) * v[:3] + [v[3], 0, v[4]]
        for block, hard, k1, tough, k2, every, k3 in items:
            (_, a), (_, b), (_, c), (_, d) = block.compare(move(hard), move(every), move(tough))
            soak = lambda x, free: np.clip(x - free, 0, .4).sum()
            total += k1 * soak(a, .05) * .020 + soak(b, .08) * .045 + k2 * soak(c, .10) * .0016 + k3 * soak(d, .12) * .0016
        return total / len(items) + .03 * np.abs(np.log(v[:3])).sum() + .02 * np.abs(v[3:]).sum()

    first = cost(0, np.array([1., 1, 1, 0, 0]))
    best = first, 0, np.array([1., 1, 1, 0, 0])
    if first > .02:
        for turn in (0, 90, 180, 270) if square else (0, 180):
            v = np.array([1., 1, 1, 0, 0])
            now = cost(turn, v)
            if turn and now > best[0] * 1.6:
                continue
            for step in (.08, .04, .02):
                moved = True
                while moved:
                    moved = False
                    for k in range(5):
                        for sign in (-1, 1):
                            w = v.copy()
                            w[k] += sign * step
                            if not (small <= w[[0, 2]].min() and w[[0, 2]].max() <= 1.16 and (1 if tall else max(small, .90)) <= w[1] <= (1 if tall else 1.10) and np.abs(w[3:]).max() <= .24):
                                continue
                            c = cost(turn, w)
                            if c < now * .995:
                                v, now, moved = w, c, True
            if now < best[0] * (.92 if turn else 1):
                best = now, turn, v
    return key, [best[1], *np.round(best[2], 3).tolist()], first, best[0]


def solve(source, work, kinds=None, procs=3):
    import moonwatch_art4_model as model
    began = time.time()
    points = [p for _, p in solids(source, work)]
    middle = np.array([(p.min(0) + p.max(0)) / 2 for p in points])
    tree = cKDTree(middle[:, [0, 2]])
    inst = pickle.load((work / "locate.pkl").open("rb"))
    _, todo = model.jobs(inst)
    names = {tuple(np.round(r["matrix"][:3, 3], 2)): r["kind"] for r in inst if r["kind"]}
    groups = collections.defaultdict(list)
    for job in todo:
        if job[0] == "kind":
            kind = names[tuple(np.round(job[2][:3, 3], 2))]
            if kind not in LATER and (not kinds or kind in kinds or job[1] in kinds):
                groups[kind, job[1]].append(job)
    del inst, todo
    tasks = []
    for key, v in groups.items():
        v.sort(key=lambda j: abs(j[2][1, 0]) + abs(j[2][1, 2]))        # 摆在平地上的先用
        rows, need = [], set()
        for job in v[:: max(len(v) // 6, 1)][:3]:
            near = close(job, tree, points)
            rows.append((job, near))
            need.update(near)
        tasks.append((key, rows, {k: points[k] for k in need}))
    table = json.loads(TABLE.read_text(encoding="utf8")) if TABLE.exists() else {}
    with ProcessPoolExecutor(procs) as pool:
        for key, v, first, last in pool.map(tune, tasks, chunksize=4):
            name = "/".join(key)
            table.pop(name, None)
            if v and first - last > max(.02, first * .12):
                table[name] = v
                print("%-24s %.3f -> %.3f  转 %d 缩放 %.2f %.2f %.2f 挪 %.2f %.2f" % (name, first, last, *v), flush=True)
    TABLE.write_text(json.dumps(dict(sorted(table.items())), ensure_ascii=False, indent=0) + "\n", encoding="utf8", newline="\n")
    print("fit solve", len(tasks), "种，改了", len(table), "种，%.0fs" % (time.time() - began), flush=True)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", type=Path, required=True)
    ap.add_argument("--work", type=Path, default=art4.WORK)
    ap.add_argument("--kinds")
    ap.add_argument("--procs", type=int, default=3)
    ap.add_argument("--list", action="store_true", help="每行带上最重那件的位置")
    ap.add_argument("--each", type=int, default=0, help="每种最多量几件，0 = 全量")
    ap.add_argument("--table", help="逐件结果写进这份 tsv")
    ap.add_argument("--solve", action="store_true")
    o = ap.parse_args()
    if o.solve:
        solve(o.source, o.work, set(o.kinds.split(",")) if o.kinds else None, o.procs)
    measure(o.source, o.work, set(o.kinds.split(",")) if o.kinds else None, o.procs, o.list, o.each, o.table)
