"""看得见与摸得着对一遍：旧件留下的碰撞处处看得见东西，新出的硬件处处有碰撞。

场景包的碰撞照旧模型表面一比一生成（作者工程 SkyIslandCollisionBuilder），观感层只换样子、不带碰撞。
所以换掉、撤掉、挪动任何硬件，都要拿这份检查：身体高度上，
  空碰撞：旧件的表面附近没有任何看得见的东西——玩家会撞在空气上；
  没碰撞：新出的木、石、铜件附近没有旧件的表面——玩家会从里面穿过去；
  矮的：高过三十二厘米、又不到膝盖的木石件（路缘石、墙脚石、散石），俯视看离身体高度上的碰撞超过人的半径——玩家会踩进石头里。
空碰撞再分三种：草木（那里长着一丛灌木或藤，撞上去是撞在草木上）、挡住（镜头方向固定，那里被房子或别的东西挡在后面，
玩家从来看不见那儿有没有东西）、空的（看得见的地方什么也没有，要补）。只算人到得了的地方：护栏里面，脚边一米以内有地。
每座岛的结果连同网格指纹记在 Build/sky_surface/solid.json；打包前 leftover.py 调 check()：网格动过的岛重对一遍，
差出半米以上又没在 KNOWN 里写明理由的，不许打包。
用法：python -X utf8 solid.py [岛…]。要先有 Build/sky_surface/geo 与 out/mesh。
"""
import functools
import hashlib
import json
import re
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numba
import numpy as np
import shapely
import shapely.geometry as sg
from scipy.spatial import cKDTree
from shapely.ops import polygonize, unary_union

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import waterwheel  # noqa: E402
import view  # noqa: E402
from themes import RETIRED  # noqa: E402

# 与 SkyIslandCollisionBuilder.SoftMaterials 逐项相同：这些料没有碰撞
SOFT = {"Grass", "GrassLight", "Forest", "Leaf", "LeafLight", "LeafGold", "Flower", "Blossom", "Lavender", "Fern", "LilyWhite", "Water", "Soil", "Cloth", "Mural",
        "Glow", "StarGlow", "PearlGlow", "Cloud", "CloudShade", "CloudFar", "CloudBackdrop", "GeologySand", "GeologyLight", "GeologyDeep", "TripoCascadeWater",
        "TripoDistantIsletA", "TripoDistantIsletB", "TripoDistantIsletC"}
HARD = ("wheel", "wood", "stone", "brass", "wall", "roof", "plants", "paint", "log", "fruit", "crystal", "glow", "soil", "cloth")      # 新出的件里哪些是硬的（草木只看第 1 个子网格：树皮）
ROCK = re.compile(r"land_\w+_ware_\d\d$")                     # 重做的小件里的天然石头，和地皮同一种材质
LEAFY = ("Leaf", "LeafLight", "LeafGold", "Fern", "Flower", "Blossom", "Lavender", "Grass", "GrassLight", "Forest", "LilyWhite", "StarGlow", "Glow", "PearlGlow")
STEP, REACH, COVER = .16, .32, .95                              # 取样间距；隔多远算没有；新表面在旧表面外侧多远以内算盖住了
LOW, HIGH, KNEE = .25, 1.70, .55                                # 身体高度：离地多少到多少米；穿模从膝盖起算
MOST = .50                                                      # 差出这么多就得说得出理由
BODY, TOE = .30, .32                                            # 人的半径（矮的再多差十厘米就得说得出理由）；比这还矮的抬脚就过去了
BOOK = geo.WORK / "solid.json"
RIGID = ("wheel", "wood", "stone", "wall", "roof", "paint", "log", "land")       # 没碰撞的只追究这些实心大料；花叶、布、绳、土、小铜件穿过去不碍眼
# (哪一类, 岛, 件名, 中心 x、z, 多大范围以内) → 为什么可以差出半米以上
KNOWN = {
    ("空", "C", r"TripoMill$|_Wood$", -197.0, -69.5, 6.0): "水轮的坑里：四面是坑沿，人站不进去",
    ("没", "C", r"^wheel_C", -199.2, -73.5, 5.0): "水轮的坑里：四面是坑沿，人站不进去",
    ("没", "B", r"^wood_B_life_08$", 56.6, -94.0, 4.0): "插在风车花箱土里的小铲：外面先被箱板挡住",
    ("没", "C", r"^wood_C_life_12$", -217.8, -60.9, 4.0): "插在风车花箱土里的小铲：外面先被箱板挡住",
    ("没", "C", r"^wood_C_life_09$", -212.9, -117.2, 4.0): "堆肥箱里的碎木片：外面先被箱板挡住",
    ("没", "G", r"^wood_G_life_20$", 169.9, 108.8, 4.0): "工作台面上的木料：外面先被台沿挡住",
    ("没", "G", r"^stone_G_ware_44$", 163.2, 60.4, 2.0): "断柱石座的顶面：外面先被石座的侧面挡住",
}


def solid(name):
    """这件旧模型在场景包里有没有碰撞（照抄生成器的规则）。"""
    if name.startswith("VIS_Ground_") or "_Flora_" in name or "_Paving_" in name or "_GroundDetail_" in name or name.endswith("_Geology"):
        return False
    return not any(m[4:] in SOFT for m in geo.index()[name]["mats"])


def scatter(tri, step=STEP):
    """三角面上均匀撒点，外加三个角。"""
    a, b = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]
    area = np.linalg.norm(np.cross(a, b), axis=1) / 2
    i = np.repeat(np.arange(len(tri)), np.maximum(1, np.ceil(area / step ** 2)).astype(int))
    r = np.random.default_rng(7).random((len(i), 2))
    r = np.where(r.sum(1, keepdims=True) > 1, 1 - r, r)
    return np.concatenate([tri[i, 0] + a[i] * r[:, :1] + b[i] * r[:, 1:], tri.reshape(-1, 3)]), np.concatenate([i, np.repeat(np.arange(len(tri)), 3)])


@functools.lru_cache(None)
def footing():
    """有地可站的地方：场景包里的地面件往外放一米。"""
    book = np.load(geo.GEO.parent / "col.npz")
    tri = np.concatenate([book[n] for n in book.files if n.startswith("COL_Ground_")])[..., [0, 2]]
    return unary_union([sg.Polygon(t).buffer(.01) for t in tri]).buffer(1.0)


@functools.lru_cache(None)
def yards():
    """护栏围起来的地方（全岛连桥是一整圈）。"""
    lines = set()
    for q in np.load(geo.GEO.parent / "col.npz")["COL_Rail_Perimeter"]:
        p = {tuple(np.round(v[[0, 2]], 2)) for v in q}
        if len(p) == 2:
            lines.add(tuple(sorted(p)))
    return unary_union(list(polygonize(unary_union([sg.LineString(x) for x in lines])))).intersection(footing())


def reachable(p):
    """这些点人到不到得了：护栏里面，脚边有地。"""
    return shapely.contains_xy(yards(), p[:, 0], p[:, 2])


def band(tri, low, high):
    return (tri[:, :, 1].min(1) < high) & (tri[:, :, 1].max(1) > low)


@numba.njit(cache=True, parallel=True)
def _rays(p, tri, reach):
    """每个点在水平面上朝十二个方向看，几个方向在 reach 以内撞上三角面。"""
    out = np.zeros(len(p), np.int32)
    for n in numba.prange(len(p)):
        y = p[n, 1]
        best = np.full(12, 1e9)
        for t in range(len(tri)):
            a = tri[t]
            if min(a[0, 1], a[1, 1], a[2, 1]) > y or max(a[0, 1], a[1, 1], a[2, 1]) < y:
                continue
            # 三角面与这一层水平面的交线
            q = np.empty((3, 2))
            k = 0
            for i in range(3):
                b, c = a[i], a[(i + 1) % 3]
                if (b[1] <= y) != (c[1] <= y) and k < 3:
                    f = (y - b[1]) / (c[1] - b[1])
                    q[k, 0], q[k, 1] = b[0] + (c[0] - b[0]) * f - p[n, 0], b[2] + (c[2] - b[2]) * f - p[n, 2]
                    k += 1
            if k < 2 or min(q[0, 0] ** 2 + q[0, 1] ** 2, q[1, 0] ** 2 + q[1, 1] ** 2) > max(196.0, reach * reach):
                continue
            for d in range(12):
                w = (d + .37) * np.pi / 6
                x, z = np.cos(w), np.sin(w)
                s0, s1 = q[0, 0] * z - q[0, 1] * x, q[1, 0] * z - q[1, 1] * x
                if (s0 <= 0) == (s1 <= 0):
                    continue
                f = s0 / (s0 - s1)
                far = (q[0, 0] + (q[1, 0] - q[0, 0]) * f) * x + (q[0, 1] + (q[1, 1] - q[0, 1]) * f) * z
                if .02 < far < best[d]:
                    best[d] = far
        out[n] = (best < reach).sum()
    return out


WIDE = ("_G_dome_",)                                            # 圆顶工坊肚子有二十米宽，找对面的墙要看远些


def enclosed(p, tri, reach=9.0):
    """被这堆面四面围住的点：在东西肚子里，玩家到不了。"""
    if not len(p):
        return np.zeros(0, bool)
    near = tri[(tri.max(1)[:, [0, 2]] > p[:, [0, 2]].min(0) - reach).all(1) & (tri.min(1)[:, [0, 2]] < p[:, [0, 2]].max(0) + reach).all(1)]
    out = np.zeros(len(p), bool)
    cell = np.floor(p[:, [0, 2]] / 6).astype(int)
    for c in np.unique(cell, axis=0):
        k = (cell == c).all(1)
        low, high = c * 6 - reach, c * 6 + 6 + reach
        box = near[(near.max(1)[:, [0, 2]] > low).all(1) & (near.min(1)[:, [0, 2]] < high).all(1)]
        out[k] = _rays(p[k], box, reach) >= 11
    return out


CAMERA = np.array([.287, .819, -.497])                          # 从地上看镜头的方向（岛上镜头朝向固定）
RIGHT = np.array([.866, 0, .5])


def veiled(p, tri, cell=.05, slack=.35):
    """这些点被别的东西挡在镜头后面没有。"""
    up = np.cross(CAMERA, RIGHT)
    u, w, d = tri @ RIGHT, tri @ up, tri @ CAMERA
    a, b = p @ RIGHT, p @ up
    low = np.array([a.min(), b.min()]) - 1
    size = ((np.array([a.max(), b.max()]) + 1 - low) / cell).astype(int) + 1
    near = (u.max(1) > low[0]) & (w.max(1) > low[1]) & (u.min(1) < low[0] + size[0] * cell) & (w.min(1) < low[1] + size[1] * cell)
    top = np.full((size[1], size[0]), -1e9)
    geo._raster((u[near] - low[0]) / cell, (w[near] - low[1]) / cell, d[near].copy(), top, 0)
    return top[((b - low[1]) / cell).astype(int), ((a - low[0]) / cell).astype(int)] > p @ CAMERA + slack


def leaves(sid):
    """这座岛新草木里的叶子（第 0 个子网格）：三角中心。"""
    rows = [np.zeros((0, 3))]
    for path in sorted((geo.OUT / "mesh").glob("plants_%s_*.bytes" % sid)):
        v, tris = view.load(path.stem)
        rows.append(v["p"].astype(float)[tris[0]].mean(1))
    return np.concatenate(rows)


def gather(sid):
    """这座岛的 旧碰撞、看得见的旧件、看得见的新件：[(件名, 三角)]。"""
    gone = [re.compile(r) for r in RETIRED]
    walls, kept, fresh = [], [], []
    for name in geo.names("VIS_%s_" % sid):
        m = geo.load(name)
        tri = m["v"][m["t"]].astype(float)
        if solid(name):
            walls.append((name, tri, geo.unit(m["n"][m["tl"]].sum(1))))
        if not any(r.search(name) for r in gone):
            kept.append((name, tri))
    for path in sorted((geo.OUT / "mesh").glob("*_%s_*.bytes" % sid)):
        kind = path.stem.split("_")[0]
        if kind in ("kit", "pond", "petals", "motes", "fall", "vane", "wheel"):
            continue
        v, tris = view.load(path.stem)
        fresh.append((path.stem, v["p"].astype(float)[tris[1] if kind == "plants" else np.concatenate(tris)]))
    if sid == "C":                                       # 两架水轮的网格原点在轴心
        v, tris = view.load("wheel_C")
        fresh.append(("wheel_C", v["p"].astype(float)[tris[0]] + waterwheel.HUB))
        v, tris = view.load("wheel_C_mill")
        spot, _ = waterwheel.millwheel.seat()
        turn = np.stack([waterwheel.millwheel.RIGHT, np.array([0, 1., 0]), -waterwheel.millwheel.OUT])
        fresh.append(("wheel_C_mill", v["p"].astype(float)[tris[0]] @ turn + spot))
    for name, tri in geo.solids(sid):                    # 新立的墙、轮架自带的碰撞盒
        walls.append(("新盒 " + name, tri, geo.unit(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]))))
    return walls, kept, fresh


def heap(rows, least=6):
    """按件名和 2.5 米的格子归堆：[[几点, 件名, x, y, z, 最低, 最高, 最远]]，点多的排前面，不截断。"""
    piles = {}
    for name, points, depth in rows:
        cells = np.floor(points[:, [0, 2]] / 2.5).astype(int)
        for cell in np.unique(cells, axis=0):
            k = (cells == cell).all(1)
            piles.setdefault((name, *cell), []).append(np.concatenate([points[k], depth[k, None]], 1))
    out = []
    for key, q in piles.items():
        q = np.concatenate(q)
        if len(q) >= least:
            out.append([len(q), key[0]] + [round(float(x), 2) for x in (*q[:, :3].mean(0), q[:, 1].min(), q[:, 1].max(), q[:, 3].max())])
    return sorted(out, key=lambda r: -r[0])


def survey(sid):
    """一座岛对一遍：{哪一类: 归好堆的行}。"""
    ground = geo.ISLANDS[sid][1]
    low, high, knee = ground + LOW, ground + HIGH, ground + KNEE
    walls, kept, fresh = gather(sid)
    cut = lambda rows, a, b: [(r[0],) + tuple(part[band(r[1], a, b)] for part in r[1:]) for r in rows if band(r[1], a, b).any()]
    look = np.concatenate([scatter(r[1])[0] for r in cut(kept + fresh, low - .4, high + .4)])
    rail = np.load(geo.GEO.parent / "col.npz")["COL_Rail_Perimeter"].astype(float)
    rail = rail[band(rail, low - .4, high + .4) & (rail[..., [0, 2]] > look[:, [0, 2]].min(0) - 2).all((1, 2)) & (rail[..., [0, 2]] < look[:, [0, 2]].max(0) + 2).all((1, 2))]
    touch = np.concatenate([scatter(r[1])[0] for r in cut(walls, low - .4, high + .4)] + [scatter(rail)[0]])      # 桥栏、崖边的护栏也挡人
    shown, block = (np.concatenate([r[1] for r in cut(rows, low - .4, high + .4)]) for rows in (kept + fresh, walls))
    seen, touch, inside = cKDTree(look), cKDTree(touch), reachable
    bush, every = leaves(sid), np.concatenate([r[1] for r in kept + fresh])
    bush = cKDTree(bush) if len(bush) else None
    empty, ghost, toes, green, behind = [], [], [], [], []
    for name, tri, facing in cut(walls, low, high):
        p, i = scatter(tri)
        ok = (p[:, 1] > low) & (p[:, 1] < high) & inside(p)
        p, i = p[ok], i[ok]
        if not len(p):
            continue
        far, near = seen.query(p, k=12, distance_upper_bound=COVER)
        hit = far < COVER
        toward = np.where(hit[..., None], look[near.clip(0, len(look) - 1)] - p[:, None], 0)
        out = np.einsum("nkc,nc->nk", toward, facing[i])
        fine = (far < REACH).any(1) | (hit & (out > .35 * far)).any(1)       # 附近就有，或者新表面在外侧把它包住了
        p = p[~fine]
        p = p[~enclosed(p, shown)]
        if not len(p):
            continue
        gap = seen.query(p)[0]
        leaf = bush.query(p)[0] < .40 if bush else np.zeros(len(p), bool)
        back = ~leaf & veiled(p, every)
        for rows, k in ((green, leaf), (behind, back), (empty, ~leaf & ~back)):
            rows.append((name, p[k], gap[k]))
    for name, tri in cut([r for r in fresh if (r[0].split("_")[0] in HARD or ROCK.match(r[0])) and r[0].split("_")[-1] not in LEAFY], knee, high):
        p = scatter(tri)[0]
        # 草木的树皮只看高过一人的：矮灌木是软的，本来就让人穿过去
        p = p[(p[:, 1] > (ground + 1.35 if name.startswith("plants") else knee)) & (p[:, 1] < high) & inside(p)]
        if len(p):
            far = touch.query(p)[0]
            p, far = p[far > .45], far[far > .45]
            k = ~enclosed(p, block, 24.0 if any(w in name for w in WIDE) else 9.0)
            ghost.append((name, p[k], far[k]))
    trunk = np.concatenate([scatter(r[1])[0] for r in cut(walls, low, high)] + [scatter(rail)[0]])
    trunk = cKDTree(trunk[(trunk[:, 1] > low) & (trunk[:, 1] < high)][:, [0, 2]])        # 只看俯视：正上方有桌面、台面挡着的踩不进去
    for name, tri in cut([r for r in fresh if r[0].split("_")[0] in RIGID and (ROCK.match(r[0]) or not r[0].startswith("land"))], ground + TOE, knee):
        p = scatter(tri)[0]
        p = p[(p[:, 1] > ground + TOE) & (p[:, 1] < knee) & inside(p)]
        if len(p):
            far = trunk.query(p[:, [0, 2]])[0]
            p, far = p[far > BODY], far[far > BODY]
            k = ~enclosed(p, block, 24.0 if any(w in name for w in WIDE) else 9.0)
            toes.append((name, p[k], far[k]))
    return {"空": heap(empty), "没": heap(ghost), "矮": heap(toes), "草木里": heap(green), "挡在后面": heap(behind)}


def stamp(sid):
    """这座岛的网格、撤旧清单和本脚本的指纹。"""
    h = hashlib.sha1(Path(__file__).read_bytes() + "\n".join(RETIRED).encode() + json.dumps([[n, t.round(3).tolist()] for n, t in geo.solids(sid)]).encode())
    for path in sorted((geo.OUT / "mesh").glob("*_%s_*.bytes" % sid)) + (sorted((geo.OUT / "mesh").glob("wheel_C*.bytes")) if sid == "C" else []):
        if path.stem.split("_")[0] not in ("grass", "motes", "petals", "cloud", "mist"):
            h.update(path.stem.encode() + path.read_bytes())
    return h.hexdigest()


def reason(kind, sid, row):
    """差出半米以上的一堆凭什么放过；说不出就是 None。"""
    for (what, isle, name, x, z, reach), why in KNOWN.items():
        if what == kind and isle == sid and re.search(name, row[1]) and np.hypot(row[2] - x, row[4] - z) < reach:
            return why
    return None


def owed(sid, found):
    """这座岛还欠着的：看得见的空碰撞，和实心大料的没碰撞，差出 MOST 以上又没理由。"""
    rows = [("空", r) for r in found["空"]] + [("没", r) for r in found["没"] if r[1].split("_")[0] in RIGID] + [("矮", r) for r in found["矮"]]
    return [(sid, kind, *r) for kind, r in rows if r[-1] > (BODY + .10 if kind == "矮" else MOST) and reason(kind, sid, r) is None]


def check(only=None, loud=False):
    """每座岛的对账结果，网格没动过的用上次的。返回 {岛: 结果}。"""
    book = json.loads(BOOK.read_text(encoding="utf-8")) if BOOK.exists() else {}
    marks = {sid: stamp(sid) for sid in geo.ISLANDS if not only or sid in only}
    stale = [sid for sid, mark in marks.items() if book.get(sid, {}).get("stamp") != mark]
    if stale:
        with ProcessPoolExecutor(min(3, len(stale))) as pool:
            for sid, found in zip(stale, pool.map(survey, stale)):
                book[sid] = dict(stamp=marks[sid], found=found)
        fresh = BOOK.with_suffix(".json.new")
        fresh.write_text(json.dumps(book, ensure_ascii=False), encoding="utf-8")
        fresh.replace(BOOK)
    for sid in marks if loud else ():
        print(sid, flush=True)
        for kind, rows in book[sid]["found"].items():
            print("  %s %d 处" % ({"空": "空碰撞", "没": "没碰撞", "矮": "矮的没碰撞"}.get(kind, "空碰撞（%s）" % kind), len(rows)))
            for r in rows:
                print("    %4d 点  %-30s (%.1f, %.1f, %.1f)  高 %.1f–%.1f  最远 %.2f" % tuple(r), reason(kind, sid, r) or "" if r[-1] > (BODY + .10 if kind == "矮" else MOST) else "")
    return {sid: row["found"] for sid, row in book.items() if not only or sid in only}


def main(only=None):
    found = check(only, True)
    total = [sum(len(f[k]) for f in found.values()) for k in ("空", "没", "草木里", "挡在后面")]
    debt = [row for sid, f in found.items() for row in owed(sid, f)]
    print("空碰撞 %d 处，没碰撞 %d 处；另有草木里 %d 处、挡在后面 %d 处；差出半米以上说不出理由的 %d 处" % (*total, len(debt)))
    for row in debt:
        print("  ！", *row)
    return 1 if debt else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:] or None))
