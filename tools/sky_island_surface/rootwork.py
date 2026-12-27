"""悬根林的巨树根堆、各岛缠根的石头。

旧件是图生模型减面后的低模：两米宽一片的平切面、糊成一团的贴图。这里照旧件外形细分、抹顺，
岩石并进 land_<岛>（用地表的岩层材质），木头并进 plants_<岛> 的树皮；再从树干往外铺一条条新根，贴着旧外形走。
碰撞没动，所以新根只在旧外形表面鼓起一点，出了根堆就贴地。
"""
import functools
import sys
from pathlib import Path

import numpy as np
import scipy.ndimage as nd
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
from rocks import carve, seed  # noqa: E402

LEAF, ROCK, WOOD = 0, 1, 2
RES = 10.0                                    # 高度图每米几格


def texture(name):
    sys.path.insert(0, str(geo.ROOT / "tools"))
    from unity_project_path import find_unity_project
    return Path(find_unity_project()) / "Assets/SkyIsland/Textures" / name


def kinds(m, name):
    """每个三角是叶、是石、还是木：看旧贴图的颜色。"""
    image = np.asarray(Image.open(texture(name)).convert("RGB").resize((1024, 1024), Image.BOX), float) / 255
    w = np.array([[.6, .2, .2], [.2, .6, .2], [.2, .2, .6], [1 / 3] * 3])
    uv = m["uv"].reshape(-1, 3, 2) if len(m["uv"]) == len(m["t"]) * 3 else m["uv"][m["tl"]]
    q = np.einsum("sk,tkc->tsc", w, uv) % 1
    c = image[((1 - q[..., 1]) * 1024).astype(int).clip(0, 1023), (q[..., 0] * 1024).astype(int).clip(0, 1023)].mean(1)
    return np.where(c[:, 1] > c[:, 0] * .80, LEAF, np.where(c[:, 0] < c[:, 1] * 1.33, ROCK, WOOD))


def welded(v, t, tag):
    """按位置焊接；退化的三角扔掉。"""
    _, first, k = np.unique(np.round(v * 500).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    t = k.reshape(-1)[t]
    ok = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])
    return v[first].astype(float), t[ok], tag[ok]


def settle(v, t, tag, low, times=5):
    """零星认错的三角跟着邻居走，石与木的分界连成片。low：靠地的三角；石头上画的青苔别当成叶子。"""
    n = int(t.max()) + 1
    for _ in range(times):
        votes = np.zeros((n, 3))
        for k in range(3):
            np.add.at(votes, (t[:, k], tag), 1)
        around = votes[t].sum(1)
        around[np.arange(len(t)), tag] += 1.5
        other = 1 + around[:, 1:].argmax(1)
        tag = np.where((tag == LEAF) & ~(low & (around[:, LEAF] < around[:, 1:].sum(1) * 1.6)), LEAF, other)
    # 孤零零一小块“石头”其实是根梢
    rock = np.nonzero(tag == ROCK)[0]
    e = t[rock]
    _, label = connected_components(coo_matrix((np.ones(len(e) * 2, np.int8), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 2]])), shape=(n, n)), directed=False)
    area = np.linalg.norm(np.cross(v[e[:, 1]] - v[e[:, 0]], v[e[:, 2]] - v[e[:, 0]]), axis=1) / 2
    total = np.bincount(label[e[:, 0]], area, minlength=n)
    tag[rock[total[label[e[:, 0]]] < 9]] = WOOD
    return tag


def refine(v, t, tag, limit, rounds=5):
    """把长边一刀刀分开，直到每条边不超过 limit(中点)。共用的边只算一次，不会裂缝。"""
    for _ in range(rounds):
        e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
        u, inv = np.unique(e, axis=0, return_inverse=True)
        mid = (v[u[:, 0]] + v[u[:, 1]]) / 2
        cut = np.linalg.norm(v[u[:, 0]] - v[u[:, 1]], axis=1) > limit(mid)
        if not cut.any():
            break
        at = np.where(cut, len(v) + np.cumsum(cut) - 1, -1)
        v = np.concatenate([v, mid[cut]])
        m = at[inv.reshape(-1)].reshape(3, -1).T            # 三条边（01、12、20）上的新点，没有就 -1
        out, who = [], []
        for pattern in range(8):
            pick = np.nonzero(((m[:, 0] >= 0) * 1 + (m[:, 1] >= 0) * 2 + (m[:, 2] >= 0) * 4) == pattern)[0]
            if not len(pick):
                continue
            a, b, c = t[pick].T
            x, y, z = m[pick].T
            rows = {0: [(a, b, c)], 1: [(a, x, c), (x, b, c)], 2: [(a, b, y), (a, y, c)], 4: [(a, b, z), (z, b, c)],
                    3: [(x, b, y), (a, x, y), (a, y, c)], 6: [(y, c, z), (a, b, y), (a, y, z)], 5: [(a, x, z), (x, b, c), (x, c, z)],
                    7: [(a, x, z), (x, b, y), (z, y, c), (x, y, z)]}[pattern]
            for r in rows:
                out.append(np.stack(r, -1))
                who.append(tag[pick])
        t, tag = np.concatenate(out), np.concatenate(who)
    return v, t, tag


def pull(v, t):
    """每个点朝邻居平均位置的差。"""
    total, count = np.zeros_like(v), np.zeros(len(v))
    for a, b in ((0, 1), (1, 2), (2, 0)):
        np.add.at(total, t[:, a], v[t[:, b]])
        np.add.at(total, t[:, b], v[t[:, a]])
        np.add.at(count, t[:, a], 1)
        np.add.at(count, t[:, b], 1)
    return total / np.maximum(count, 1)[:, None] - v


def relax(v, t, times, weight):
    """抹掉棱面又不缩水（一收一放）。"""
    for _ in range(times):
        v = v + pull(v, t) * (.50 * weight)[:, None]
        v = v - pull(v, t) * (.52 * weight)[:, None]
    return v


def hollow(v, t, n, scale=1.0):
    """凹处暗、凸处亮：拉普拉斯沿法线的分量，抹宽几圈。"""
    c = (pull(v, t) * n).sum(1)
    for _ in range(3):
        c = c + pull(c[:, None], t)[:, 0] * .5
    return np.clip(.94 - np.maximum(c, 0) * 7.0 * scale + np.maximum(-c, 0) * 1.5, .32, 1)


class Hill:
    """一堆东西的俯视高度图：新根照着它走。"""

    def __init__(self, tri, ground, pad=3.0):
        low, high = tri.reshape(-1, 3).min(0), tri.reshape(-1, 3).max(0)
        self.x, self.z, self.ground = low[0] - pad, low[2] - pad, ground
        shape = (int((high[2] - low[2] + pad * 2) * RES) + 1, int((high[0] - low[0] + pad * 2) * RES) + 1)
        top = np.full(shape, -1e9)
        geo._raster((tri[..., 0] - self.x) * RES, (tri[..., 2] - self.z) * RES, tri[..., 1].copy(), top, 0)
        self.top = nd.gaussian_filter(np.maximum(top, ground), 1.0)

    def at(self, x, z):
        return nd.map_coordinates(self.top, [(np.asarray(z) - self.z) * RES - .5, (np.asarray(x) - self.x) * RES - .5], order=1, mode="nearest")


def path(hill, centre, turn, near, far, step=.34):
    """从树干 near 米处往外走到 far 米：方位随 turn(距离) 走，高度贴着堆面。返回折线（按弧长等分）、每点在竖直剖面里朝外的方向。"""
    r = np.arange(near, far, .06)
    a = turn(r)
    x, z = centre[0] + np.cos(a) * r, centre[1] + np.sin(a) * r
    h = hill.at(x, z)
    soft = nd.gaussian_filter1d(h, 5, mode="nearest")
    h = np.maximum(soft, h - .10)
    p = np.stack([x, h, z], -1)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    n = max(6, int(run[-1] / step))
    s = np.linspace(0, run[-1], n)
    p = np.stack([np.interp(s, run, p[:, k]) for k in range(3)], -1)
    p[1:-1] = p[1:-1] * .5 + (p[:-2] + p[2:]) * .25
    d = np.gradient(p, axis=0)
    flat = np.linalg.norm(d[:, [0, 2]], axis=1)
    out = np.stack([-d[:, 1] * d[:, 0] / np.maximum(flat, 1e-6), flat, -d[:, 1] * d[:, 2] / np.maximum(flat, 1e-6)], -1)
    return p, out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9), np.interp(s, run, r)


def root(bag, line, out, thick, key):
    """一条根：粗细起伏、有棱，半埋在它爬过的面里；末梢钻进土里。"""
    from plants import tube
    rng, n = bag.rng, len(line)
    t = np.linspace(0, 1, n)
    sides = int(np.clip(8 + float(thick.max()) * 10, 8, 16))
    ang = np.arange(sides + 1) / sides * 2 * np.pi
    turn = rng.random() * 6 + t[:, None] * n * .11
    knob = 1 + .10 * np.sin(ang[None] * 2 + turn) + .07 * np.sin(ang[None] * 3 - turn * 1.6) + .05 * np.sin(ang[None] * 5 + turn * .7)
    knob += (.10 * np.sin(np.arange(n) * .9 + rng.random() * 6) + .06 * np.sin(np.arange(n) * 2.1 + rng.random() * 6))[:, None]
    knob[:, -1] = knob[:, 0]
    p = line + out * (thick * .34)[:, None]
    p[-2:, 1] -= thick[-2:] * (.6, 1.5)
    q, tri, nor, uv, _ = tube(p, thick[:, None] * knob, sides, None)
    ao = np.clip(.60 + .42 * nor[:, 1] + .12 * (nor @ np.array([.287, .819, -.497])), .34, 1)
    grow = geo.Noise(seed(bag.sid, "rootmoss", key))
    moss = np.clip(1.25 * nor[:, 1] - .42 + .95 * grow.at(q[:, 0] / 1.5 + q[:, 1] / 2, q[:, 2] / 1.5), 0, 1)
    # 埋在堆面底下的那一侧谁也看不见，不画
    away = ((q - np.repeat(p, sides + 1, 0)) * np.repeat(out, sides + 1, 0)).sum(1) / np.repeat(thick, sides + 1)
    tri = tri[(away[tri] > -.42).any(1)]
    bag.bark(q, tri, nor, uv, ao, .5 + (np.array([.330, .470, .205]) - .5) * (moss * .92)[:, None])
    return q, tri, nor


def spread(bag, hill, centre, near, far, count, thick, key, forks=.8, fan=None):
    """从一个中心往外铺一圈根，半路分叉。fan：改成照这几个方位铺，粗细长短拉开。返回这些根的三角网，给苔蕨落脚。"""
    rng, made = bag.rng, []
    base = rng.random() * 6.28
    for k in range(count):
        a0 = base + (k + rng.uniform(-.3, .3)) / count * 2 * np.pi if fan is None else fan[k]
        wander = geo.Noise(seed(bag.sid, key, k))
        reach = far(a0) * (rng.uniform(.82, 1.0) if fan is None else rng.uniform(.62, 1.0))
        if reach < near + .8:
            continue
        turn = lambda r, a0=a0, w=wander: a0 + (.30 * w.at(r / 2.6) + .10 * w.at(r / .9 + 7)) * np.clip((r - near) / 1.5, 0, 1)
        line, out, r = path(hill, centre, turn, near, reach)
        t = np.linspace(0, 1, len(line))
        size = thick * (rng.uniform(.75, 1.15) if fan is None else rng.uniform(.50, 1.35))
        made.append(root(bag, line, out, size * ((1 - t) ** .75 * .86 + .14), (key, k)))
        if rng.random() < forks and reach - near > 2.4:
            at = near + (reach - near) * rng.uniform(.28, .52)
            side = rng.choice((-1, 1)) * rng.uniform(.30, .60)
            split = lambda r, at=at, side=side, turn=turn, w=wander: turn(r) + side * (1 - np.exp(-np.maximum(r - at, 0) / 1.4)) + .12 * w.at(r / 1.3 + 31)
            end = min(reach * rng.uniform(.85, 1.1), far(a0 + side))
            if end > at + 1.2:
                line, out, r = path(hill, centre, split, at - .25, end)
                t = np.linspace(0, 1, len(line))
                f = (at - near) / (reach - near)
                made.append(root(bag, line, out, size * ((1 - f) ** .75 * .86 + .14) * .74 * ((1 - t) ** .75 * .82 + .18), (key, k, 1)))
    return made


def flat_uv(p, t, n, axis):
    """旧木头表面的树皮铺法：竖面按八个朝向各铺各的、纹理竖着走；朝天的面纹理从树干往外走。接缝处拆开顶点。"""
    f = geo.unit(n[t].sum(1))
    mid = p[t].mean(1)
    sector = np.round(np.arctan2(f[:, 2], f[:, 0]) / (np.pi / 4)).astype(int) % 8
    far = np.linalg.norm(mid[:, [0, 2]] - axis, axis=1)
    band = np.clip(np.round(np.log2(np.maximum(far, 1.0) / 1.5) * 2), 0, 9).astype(int)
    chart = np.where(f[:, 1] > .74, 8 + band, sector)
    corner = np.stack([t.reshape(-1), np.repeat(chart, 3)], -1)
    u, inv = np.unique(corner, axis=0, return_inverse=True)
    q, c = p[u[:, 0]], u[:, 1]
    a = np.minimum(c, 7) * np.pi / 4
    side = np.stack([(-np.sin(a) * q[:, 0] + np.cos(a) * q[:, 2]) / 1.6, q[:, 1] / 2.6], -1)
    d = q[:, [0, 2]] - axis
    r = 1.5 * 2 ** ((c - 8) / 2)
    top = np.stack([np.arctan2(d[:, 1], d[:, 0]) * r / 1.6, np.linalg.norm(d, axis=1) / 2.6], -1)
    return u[:, 0], inv.reshape(-1, 3), np.where((c >= 8)[:, None], top, side)


@functools.lru_cache(None)
def great():
    """四棵巨树：细分抹顺后的木、石、叶底三份网格，加上树干轴线、根堆高度图。"""
    m = geo.load("VIS_D_TripoGreatTree")
    label, count = geo.parts(m)
    low, high, tris = geo.boxes(m, label, count)
    tag = kinds(m, "tripo_great_tree.png")
    ground, out = geo.ISLANDS["D"][1], []
    for k in np.nonzero(tris > 3000)[0]:
        here = label == k
        v, t, g = welded(m["v"], m["t"][here], tag[here])
        used, t = np.unique(t, return_inverse=True)
        v, t = v[used], t.reshape(-1, 3)
        height = high[k][1] - low[k][1]
        g = settle(v, t, g, v[t][..., 1].max(1) < low[k][1] + height * .30)
        c = v[t].mean(1)                                     # 主树脚下那截打卷的根梢，旧贴图涂成了石头色
        curl = (np.abs(c[:, 0] + 178.05) < .95) & (np.abs(c[:, 2] - 76.8) < 2.1) & (c[:, 1] < 18.4) & (g == ROCK)
        g[curl] = WOOD
        mound = low[k][1] + height * .29
        limit = lambda p, top=mound: np.where(p[:, 1] < top, .62, 1.25)
        v, t, g = refine(v, t, g, limit)
        soft = np.zeros(len(v))
        for j in range(3):                                   # 木头抹得圆，石头留几分硬
            np.maximum.at(soft, t[:, j], np.where(g == WOOD, 1.0, np.where(g == ROCK, .62, .8)))
        v = relax(v, t, 7, soft)
        n = geo.normals(v, t)
        bump = geo.Noise(seed("great", int(k)))
        rough = bump.at(v[:, 0] / 1.7 + v[:, 1] / 2.3, v[:, 2] / 1.7 - v[:, 1] / 1.9) * .075 + bump.at(v[:, 0] / .6 + 9, v[:, 2] / .6 + v[:, 1] / .5) * .022
        stony = np.zeros(len(v))
        for j in range(3):
            np.maximum.at(stony, t[:, j], (g == ROCK) * 1.0)
        shelf = np.sin((v[:, 1] + .10 * v[:, 0] + .4 * bump.at(v[:, 0] / 3, v[:, 2] / 3)) * 7.5) * .045 * np.clip(1.2 - np.abs(n[:, 1]) * 1.4, 0, 1) * stony
        v = v + n * (rough + shelf)[:, None]
        n = geo.normals(v, t)
        near = v[t][..., 1].max(1) < mound
        trunk = v[t[(g == WOOD)]].reshape(-1, 3)
        trunk = trunk[(trunk[:, 1] > low[k][1] + height * .30) & (trunk[:, 1] < low[k][1] + height * .40)]
        axis = np.median(trunk[:, [0, 2]], axis=0)
        wide = float(np.percentile(np.linalg.norm(trunk[:, [0, 2]] - axis, axis=1), 70))
        out.append(dict(k=int(k), v=v, t=t, tag=g, n=n, ao=hollow(v, t, n), near=near, axis=axis, wide=wide, height=height, low=low[k][1],
                        hill=Hill(v[t[near & (g != LEAF)]], ground), box=(low[k], high[k])))
    return out


def knots(sid):
    """缠根的石头（VIS_*_TripoRootRock）：每块的点。膝盖以上连缠在外面的根一起算（碰撞就是那层面），贴地散开的根梢不算。"""
    name = "VIS_%s_TripoRootRock" % sid
    if name not in geo.index():
        return []
    m = geo.load(name)
    label, count = geo.parts(m)
    tag = kinds(m, "tripo_root_rock.png")
    out = []
    for k in np.nonzero(np.bincount(label, minlength=count) > 600)[0]:
        here = label == k
        high = m["v"][m["t"]][..., 1].min(1) > geo.ISLANDS[sid][1] + .45
        out.append(m["v"][m["t"][here & ((tag == ROCK) | (tag == WOOD) & high)]].reshape(-1, 3))
    return out


@functools.lru_cache(None)
def boulders(sid):
    """并进 land_<岛> 的岩石：根堆里的石头、缠根的石头。"""
    ground, out = geo.ISLANDS[sid][1], []
    for i, points in enumerate(knots(sid)):
        out.append(carve(points, ground, "%s/rootrock/%d" % (sid, i)))
    if sid == "D":
        for tree in great():
            t = tree["t"][tree["tag"] == ROCK]
            used, inv = np.unique(t, return_inverse=True)
            p, n = tree["v"][used], tree["n"][used]
            c = np.tile([1.0, .015, .3 + .4 * ((tree["k"] * .37) % 1), 0.0], (len(p), 1))
            ao = tree["ao"][used] * np.clip(.45 + (p[:, 1] - ground) / 1.6, .45, 1)
            out.append((geo.pack(p, n, c, p[:, [0, 2]], ao), inv.reshape(-1, 3)))
    return out


def stump(bag, at, r, key):
    """一截断了的老树桩：根脖子粗、断口参差，芯子发白。"""
    from plants import tube
    rng = bag.rng
    lean = np.array([rng.uniform(-.25, .25), 1, rng.uniform(-.25, .25)])
    up = np.array([-.45, 0, .22, .48, .74]) * r * 2.2
    line = at + lean * up[:, None]
    ang = np.arange(15) / 14 * 2 * np.pi
    knob = 1 + .10 * np.sin(ang * 3 + rng.random() * 6) + .06 * np.sin(ang * 5 + rng.random() * 6)
    knob[-1] = knob[0]
    q, t, n, uv, ao = tube(line, np.array([1.75, 1.35, 1.08, .98, .94])[:, None] * r * knob[None], 14, np.array([.45, .6, .8, .95, 1.0]))
    jag = rng.uniform(-.13, .16, 14)
    q = q.reshape(5, 15, 3)
    q[-1, :, 1] += np.append(jag, jag[0]) * r * 2
    grow_ = geo.Noise(seed(bag.sid, "stump", key))
    q = q.reshape(-1, 3)
    moss = np.clip(.9 - (q[:, 1] - at[1]) / (r * 1.6) + .8 * grow_.at(q[:, 0] * 2.1 + q[:, 1], q[:, 2] * 2.1), 0, 1)
    bag.bark(q, t, geo.normals(q, t), uv, ao, .5 + (np.array([.330, .470, .205]) - .5) * (moss * .85)[:, None])
    rim = q.reshape(5, 15, 3)[-1, :14]
    core = rim.mean(0) - lean * r * .20
    inner = core + (rim - rim.mean(0)) * .62
    p = np.concatenate([rim, inner, core[None]])
    i, j = np.arange(14), (np.arange(14) + 1) % 14
    t = np.concatenate([np.stack([i, i + 14, j], -1), np.stack([j, i + 14, j + 14], -1), np.stack([i + 14, np.full(14, 28), j + 14], -1)])
    n = geo.normals(p, t)
    if n[-1, 1] < 0:
        t, n = t[:, ::-1], -n
    bag.bark(p, t, n, p[:, [0, 2]] / 1.1, np.concatenate([np.full(14, .9), np.full(15, .62)]), (.92, .74, .52))


def grow(bag):
    """木头、叶底、新根，外加苔、蕨、藤。"""
    from plants import coat, overgrow, unit  # noqa: F401
    rng = bag.rng
    if bag.sid == "D":
        for tree in great():
            v, n, ao = tree["v"], tree["n"], tree["ao"]
            low = np.clip(.50 + (v[:, 1] - bag.ground) / 2.0, .5, 1)
            moss_at = geo.Noise(seed("greatmoss", tree["k"]))
            wood = tree["t"][tree["tag"] == WOOD]
            who, t, uv = flat_uv(v, wood, n, tree["axis"])
            p, q = v[who], n[who]
            moss = np.clip(1.35 * q[:, 1] - .30 + .9 * moss_at.at(p[:, 0] / 1.9 + p[:, 1] / 2.7, p[:, 2] / 1.9) + np.clip(1 - (p[:, 1] - bag.ground) / 4.5, 0, 1) * .4, 0, 1)
            bag.bark(p, t, q, uv, (ao * low)[who], .5 + (np.array([.330, .470, .205]) - .5) * (moss * .92)[:, None])
            # 叶底：外面铺着两层叶片，缝里看见的就是它，压成很深的绿
            leaf = tree["t"][tree["tag"] == LEAF]
            used, inv = np.unique(leaf, return_inverse=True)
            bag.bark(v[used], inv.reshape(-1, 3), n[used], v[used][:, [0, 2]] / 1.6, ao[used] * .55, (.15, .34, .09))
            # 贴着地面还有几小团，plants.great 从两成树高往上才铺叶，这里补上
            few = leaf[v[leaf][..., 1].mean(1) < v[:, 1].min() + tree["height"] * .22]
            if len(few):
                coat(bag, v[few], unit(n[few].sum(1)), .36, "shrub", low=bag.ground - .4)
            r0 = tree["wide"]
            reach = far_of(tree["hill"], tree["axis"], bag.ground)
            big = tree["height"] > 25
            made = spread(bag, tree["hill"], tree["axis"], r0 * .82, reach, 11 if big else 8, .62 if big else .40, "great%d" % tree["k"])
            for q, t, d in made:
                overgrow(bag, q, t, d, .42)
            on = tree["near"] & (tree["tag"] != LEAF)
            overgrow(bag, v, tree["t"][on], n, .55)
    for i, points in enumerate(knots(bag.sid)):
        pack, t = boulders(bag.sid)[i]
        p = pack["p"].astype(float)
        hill = Hill(p[t], bag.ground, 1.6)
        # 树桩蹲在石头靠里的一头，根往镜头这面和两侧抱过来，长的长短的短；背面不铺
        low, high = p.min(0), p.max(0)
        front = np.arctan2(-.866, .5) + rng.uniform(-.5, .5)
        back = np.array([np.cos(front), np.sin(front)]) * (high - low)[[0, 2]]
        axis = (low + high)[[0, 2]] / 2 - back * rng.uniform(.16, .24)
        stump(bag, np.array([axis[0], float(hill.at(axis[:1], axis[1:])[0]), axis[1]]), rng.uniform(.34, .44), i)
        reach = far_of(hill, axis, bag.ground, .55)
        fan = front + np.concatenate([rng.normal(rng.uniform(.5, 1.1), .24, 4), rng.normal(-rng.uniform(.7, 1.4), .20, 3), [rng.uniform(2.2, 4.0)]])
        made = spread(bag, hill, axis, .20, reach, len(fan), .24, "knot%d" % i, .9, fan)
        for q, r, d in made:
            overgrow(bag, q, r, d, .8)
        n = pack["n"][:, :3].astype(float)
        overgrow(bag, p, t, n / np.linalg.norm(n, axis=1, keepdims=True), .9)


def far_of(hill, centre, ground, beyond=.7):
    """每个方位上，堆子到哪儿为止（再多走一点，根梢落到草地上）。"""
    a = np.arange(72) / 72 * 2 * np.pi
    r = np.arange(.2, 26, .1)
    x, z = centre[0] + np.cos(a)[:, None] * r, centre[1] + np.sin(a)[:, None] * r
    inside = (x > hill.x) & (z > hill.z) & (x < hill.x + hill.top.shape[1] / RES) & (z < hill.z + hill.top.shape[0] / RES)
    up = (hill.at(x, z) > ground + .25) & inside
    edge = np.where(up.any(1), r[up.shape[1] - 1 - up[:, ::-1].argmax(1)], 0) + beyond
    edge = nd.gaussian_filter1d(edge, 1.0, mode="wrap")
    return lambda q: float(np.interp((q % (2 * np.pi)) / (2 * np.pi) * 72, np.arange(73), np.append(edge, edge[0])))


if __name__ == "__main__":
    for tree in great():
        print(tree["k"], "axis", np.round(tree["axis"], 1), "wide", round(tree["wide"], 2), "tris", len(tree["t"]), [int((tree["tag"] == k).sum()) for k in range(3)], "mound", int(tree["near"].sum()))
    for sid in geo.ISLANDS:
        print(sid, [np.round(p.max(0) - p.min(0), 1).tolist() for p in knots(sid)])
