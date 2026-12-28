"""天空岛现有几何的离线读法。

dump_geometry.py 用无界面 Blender 把作者工程的 SkyIslandWorld.blend 拆成一件一个 .npz（WORK/geo），
这里按 Unity 坐标（x 东、y 上、z 北）读回来，并提供切件、分层栅格化等共用工具。
"""
import functools
import json
import os
from pathlib import Path

import numba
import numpy as np
from scipy.spatial.transform import Rotation
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

ROOT = Path(__file__).resolve().parents[2]
WORK = Path(os.environ.get("SKY_WORK") or ROOT / "Build/sky_surface")      # 中间产物放哪；D 盘紧或怕 Build/ 被清，就用 SKY_WORK 指到别处
GEO = WORK / "geo"
OUT = Path(os.environ.get("SKY_OUT") or ROOT / "ArtSource/SkyIsland/surface/out")      # SKY_OUT：先写到旁边的暂存目录（work.py）
# 岛号: 中心 x, 地面高, z, 宽, 深（ArtSource/SkyIsland/layout.json，layout() 会核对）
ISLANDS = {"A": (0, 0, -220, 110, 85), "B": (0, 5, -95, 130, 105), "C": (-165, 10, -80, 130, 115), "D": (-160, 16, 75, 130, 120),
           "E": (15, 18, 80, 120, 105), "F": (175, 15, -65, 130, 120), "G": (175, 21, 75, 115, 105), "H": (5, 26, 225, 125, 105),
           "S1": (-290, 7, -100, 60, 50), "S2": (-282.5, 13, 100, 55, 55), "S3": (302.5, 10, -65, 65, 65), "S4": (295, 26, 75, 65, 65)}


def collision_path():
    """优先用本次导出物，缺失时回到与场景包一起归档的三角面。"""
    candidate = WORK / "col.npz"
    return candidate if candidate.is_file() else ROOT / "ArtSource/SkyIsland/surface/col.npz"


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def prims(m):
    """一个网格里的图元（生成器每次 addmesh 一件）：[(三角号, 顶点)]，顶点保持生成时的顺序。"""
    t, n = m["t"], len(m["v"])
    i, j = np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]]
    _, label = connected_components(coo_matrix((np.ones(len(i), np.int8), (i, j)), shape=(n, n)), directed=False)
    order = np.argsort(label, kind="stable")
    where = np.split(order, np.nonzero(np.diff(label[order]))[0] + 1)
    face = label[t[:, 0]]
    tris = {}
    for k in np.argsort(face, kind="stable"):
        tris.setdefault(int(face[k]), []).append(int(k))
    return [(np.array(tris[int(label[w[0]])]), m["v"][np.sort(w)]) for w in where if int(label[w[0]]) in tris]


def rod(v, count):
    """两圈等边形的柱子：两端圆心、半径、边数；不是就返回 None。"""
    s = len(v) // 2
    if s < 4 or len(v) != 2 * s or count != 4 * s - 4:
        return None
    a, b = v[:s].mean(0), v[s:].mean(0)
    ra, rb = np.linalg.norm(v[:s] - a, axis=1), np.linalg.norm(v[s:] - b, axis=1)
    if np.ptp(ra) > .02 * ra.mean() + 1e-3 or np.ptp(rb) > .02 * rb.mean() + 1e-3 or np.linalg.norm(b - a) < 1e-3:
        return None
    axis = unit(b - a)
    if np.abs((v[:s] - a) @ axis).max() > .02 * max(ra.mean(), .05) + 2e-3:
        return None
    return a, b, float(ra.mean()), float(rb.mean()), s


@functools.lru_cache(None)
def layout():
    data = json.loads((ROOT / "ArtSource/SkyIsland/layout.json").read_text(encoding="utf8"))
    for island in data["islands"]:
        x, y, z = island["center"]
        assert ISLANDS[island["id"]] == (x, y, z, *island["size"]), island["id"]
    return data


@functools.lru_cache(None)
def index():
    return {i["name"]: i for i in json.loads((GEO / "index.json").read_text(encoding="utf8")) if not i.get("skip")}


def names(prefix="", suffix=""):
    return [n for n in index() if n.startswith(prefix) and n.endswith(suffix)]


def load(name):
    d = np.load(GEO / (name + ".npz"))
    # Blender (x, y, z) -> Unity (x, z, y)；换手系，三角绕序跟着倒
    return dict(v=d["v"][:, [0, 2, 1]], t=d["tv"][:, [0, 2, 1]], tl=d["tl"][:, [0, 2, 1]], m=d["m"], uv=d["uv"], n=d["n"][:, [0, 2, 1]],
                mats=[str(x) for x in d["mats"]])


def weld(v, eps=1e-3):
    _, inverse = np.unique(np.round(v / eps).astype(np.int64), axis=0, return_inverse=True)
    return inverse.reshape(-1)


def parts(mesh, eps=1e-3):
    """按焊接后的连通分量切件：每个三角的件号、件数。"""
    t = weld(mesh["v"], eps)[mesh["t"]]
    n = int(t.max()) + 1
    i, j = np.concatenate([t[:, 0], t[:, 1]]), np.concatenate([t[:, 1], t[:, 2]])
    _, label = connected_components(coo_matrix((np.ones(len(i), np.int8), (i, j)), shape=(n, n)), directed=False)
    ids, label = np.unique(label[t[:, 0]], return_inverse=True)
    return label, len(ids)


def boxes(mesh, label, count):
    """每件的包围盒与三角数。"""
    tri = mesh["v"][mesh["t"]]
    low, high = np.full((count, 3), 1e9), np.full((count, 3), -1e9)
    for k in range(3):
        np.minimum.at(low, label, tri[:, k])
        np.maximum.at(high, label, tri[:, k])
    return low, high, np.bincount(label, minlength=count)


@numba.njit(cache=True)
def _raster(px, pz, py, top, mode):
    """把三角形按俯视投到栅格上。mode 0：取最高的高度；1：只要碰到就写 1。"""
    h, w = top.shape
    for i in range(px.shape[0]):
        x0, x1, x2 = px[i, 0], px[i, 1], px[i, 2]
        z0, z1, z2 = pz[i, 0], pz[i, 1], pz[i, 2]
        a, b = int(np.floor(min(x0, x1, x2) - .5)), int(np.ceil(max(x0, x1, x2) + .5))
        c, d = int(np.floor(min(z0, z1, z2) - .5)), int(np.ceil(max(z0, z1, z2) + .5))
        area = (x1 - x0) * (z2 - z0) - (x2 - x0) * (z1 - z0)
        for z in range(max(c, 0), min(d + 1, h)):
            for x in range(max(a, 0), min(b + 1, w)):
                fx, fz = x + .5, z + .5
                if abs(area) < 1e-9:
                    continue
                w0 = ((x1 - fx) * (z2 - fz) - (x2 - fx) * (z1 - fz)) / area
                w1 = ((x2 - fx) * (z0 - fz) - (x0 - fx) * (z2 - fz)) / area
                w2 = 1.0 - w0 - w1
                if w0 < -1e-6 or w1 < -1e-6 or w2 < -1e-6:
                    continue
                y = w0 * py[i, 0] + w1 * py[i, 1] + w2 * py[i, 2] if mode == 0 else 1.0
                if y > top[z, x]:
                    top[z, x] = y
        # 细件（杆、板边）落不到像素中心：把三边走一遍
        for k in range(3):
            j = (k + 1) % 3
            n = int(max(abs(px[i, j] - px[i, k]), abs(pz[i, j] - pz[i, k])) * 2) + 1
            for s in range(n + 1):
                f = s / n
                x, z = int(np.floor(px[i, k] + (px[i, j] - px[i, k]) * f)), int(np.floor(pz[i, k] + (pz[i, j] - pz[i, k]) * f))
                if 0 <= x < w and 0 <= z < h:
                    y = py[i, k] + (py[i, j] - py[i, k]) * f if mode == 0 else 1.0
                    if y > top[z, x]:
                        top[z, x] = y


class Frame:
    """一座岛的正方形取景：行随 z 增大、列随 x 增大（与着色器里的 (xz - 左下角) / 边长 一致）。"""

    def __init__(self, sid, size=1024, margin=4.0):
        x, y, z, w, d = ISLANDS[sid]
        self.sid, self.ground, self.size = sid, float(y), size
        self.span = max(w, d) + margin * 2
        self.x, self.z = x - self.span / 2, z - self.span / 2
        self.scale = size / self.span

    def heights(self, tri, low=-1e9, high=1e9):
        """高度在 [low, high] 之间有东西的三角形的最高点（世界高度），没有的地方是 -1e9。"""
        top = np.full((self.size, self.size), -1e9)
        keep = (tri[..., 1].max(1) > low) & (tri[..., 1].min(1) < high)
        t = tri[keep]
        if len(t):
            _raster((t[..., 0] - self.x) * self.scale, (t[..., 2] - self.z) * self.scale, np.clip(t[..., 1], low, high), top, 0)
        return top

    def cover(self, tri):
        top = np.zeros((self.size, self.size))
        if len(tri):
            _raster((tri[..., 0] - self.x) * self.scale, (tri[..., 2] - self.z) * self.scale, tri[..., 1].copy(), top, 1)
        return top > .5

    def pixels(self, points):
        p = np.asarray(points, float)
        return np.stack([(p[..., 0] - self.x) * self.scale, (p[..., -1] - self.z) * self.scale], -1)


# ---------------------------------------------------------------- 边界、噪声、网格写出
def loop(name):
    """平面网格的外边界（逆时针，(n, 3)）。"""
    m = load(name)
    k = weld(m["v"])
    first = {}
    for i, a in enumerate(k):
        first.setdefault(int(a), m["v"][i])
    edges = {(int(t[a]), int(t[b])) for t in k[m["t"]] for a, b in ((0, 1), (1, 2), (2, 0)) if t[a] != t[b]}
    follow = {p: q for p, q in edges if (q, p) not in edges}
    best = []
    while follow:
        c, line = next(iter(follow)), []
        while c in follow:
            line.append(c)
            c = follow.pop(c)
        best = max(best, line, key=len)
    p = np.array([first[i] for i in best])
    area = np.sum(p[:, 0] * np.roll(p[:, 2], -1) - np.roll(p[:, 0], -1) * p[:, 2])
    return p if area > 0 else p[::-1]


def resample(p, step):
    """闭合折线按弧长等分：点、弧长位置、总长。"""
    q = np.vstack([p, p[:1]])
    at = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
    n = int(round(at[-1] / step))
    s = np.arange(n) * at[-1] / n
    return np.stack([np.interp(s, at, q[:, k]) for k in range(q.shape[1])], -1), s, at[-1]


class Noise:
    """二维周期值噪声（平滑），at(u, v) 的单位是格；wrap 给出 u 方向的周期。均值 0，约 ±1。"""

    def __init__(self, seed, wrap=0):
        self.g = np.random.default_rng(seed).uniform(-1, 1, (256, 256))
        self.wrap = wrap

    def at(self, u, v=0.0):
        u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
        i, j = np.floor(u).astype(int), np.floor(v).astype(int)
        a, b = u - i, v - j
        a, b = a * a * a * (a * (a * 6 - 15) + 10), b * b * b * (b * (b * 6 - 15) + 10)
        w = self.wrap or 256
        g = lambda x, y: self.g[np.mod(np.mod(x, w), 256), np.mod(y, 256)]
        return ((g(i, j) * (1 - a) + g(i + 1, j) * a) * (1 - b) + (g(i, j + 1) * (1 - a) + g(i + 1, j + 1) * a) * b) * 1.6


VERTEX = np.dtype([("p", "<f4", 3), ("n", "i1", 4), ("c", "u1", 4), ("t", "<f4", 2)])


def pack(p, n, c, t, ao=1.0, raw=False):
    """顶点打包：位置、法线（w = 遮蔽）、颜色、UV。raw：法线三个数另有用处，不归一。"""
    v = np.zeros(len(p), VERTEX)
    n = n if raw else n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    v["p"], v["t"] = p, t
    v["n"][:, :3] = np.round(n * 127)
    v["n"][:, 3] = np.round(np.clip(np.broadcast_to(ao, len(p)), 0, 1) * 127)
    v["c"] = np.round(np.clip(np.broadcast_to(c, (len(p), 4)), 0, 1) * 255)
    return v


def merge(chunks):
    """[(顶点, 三角)] 拼成一份。"""
    base, vs, ts = 0, [], []
    for v, t in chunks:
        vs.append(v)
        ts.append(np.asarray(t, np.uint32).reshape(-1, 3) + base)
        base += len(v)
    return np.concatenate(vs), np.concatenate(ts)


def cells(name, v, t, size, x=0.0, z=0.0):
    """按三角重心的俯视格子切成几张网格写盘（<name>_<列><行>，先清掉旧的）：镜头里只画看得见的几格。返回 [(顶点, 三角)]。"""
    for old in (OUT / "mesh").glob(name + "_[0-9][0-9].bytes"):
        old.unlink()
    mid = v["p"][t].astype(float).mean(1)
    key = np.stack([np.floor((mid[:, 0] - x) / size + .5), np.floor((mid[:, 2] - z) / size + .5)], -1).astype(int) + 4
    assert key.min() >= 0 and key.max() <= 9, name
    out = []
    for i, j in sorted({tuple(k) for k in key.tolist()}):
        used, inv = np.unique(t[(key == (i, j)).all(1)], return_inverse=True)
        out.append(save("%s_%d%d" % (name, i, j), v[used], [inv.reshape(-1, 3)]))
    return out


def trim(name, count):
    """重出以后格子变少了：编号更大的旧文件清掉，不然新旧两份叠在一处。"""
    for old in (OUT / "mesh").glob(name + "_[0-9][0-9].bytes"):
        if int(old.stem[-2:]) >= count:
            old.unlink()


def save(name, v, subs, folder=None, pair=None):
    """out/mesh/<name>.bytes：'SKYM'、顶点数、子网格数、各子网格索引数、顶点流（28 字节）、索引流。
    pair：旧件照抄出来的网格要带上“成对面”标记（TEXCOORD7，snorm8×4，接在索引流后面，头改成 'SKYP'）；
    网格缺这一路时显卡给的缺省值 w = 1，着色器会把单片的板子当成对面的背面裁掉。"""
    subs = [np.asarray(t, np.uint32).reshape(-1) for t in subs]
    assert np.isfinite(v["p"]).all() and all(t.max(initial=0) < len(v) for t in subs), name
    folder = folder or OUT / "mesh"
    folder.mkdir(parents=True, exist_ok=True)
    head = np.array([len(v), len(subs)] + [len(t) for t in subs], "<i4").tobytes()
    tail = b"" if pair is None else np.asarray(pair, "i1").reshape(len(v), 4).tobytes()
    # 先写旁边再换名：小工程里的那份是硬链接（run_surface.py 的 place），原地改写会改到 Unity 正在读的文件
    fresh = folder / (name + ".bytes.new")
    fresh.write_bytes((b"SKYM" if pair is None else b"SKYP") + head + v.tobytes() + b"".join(t.astype("<u4").tobytes() for t in subs) + tail)
    fresh.replace(folder / (name + ".bytes"))
    return len(v), sum(len(t) for t in subs) // 3


def blocks(owner, sid, rows):
    """新立的硬件自带的碰撞盒，记进 out/blocks.json（各脚本只换自己那几条）：中心、三个轴、三个尺寸 → 中心、尺寸、四元数。"""
    file = OUT / "blocks.json"
    kept = [r for r in json.loads(file.read_text(encoding="utf8"))["rows"] if (r["owner"], r["island"]) != (owner, sid)] if file.exists() else []
    for r in rows:
        m = np.array(r["axes"], float).T
        m = m if np.linalg.det(m) > 0 else m * [1, 1, -1]
        q = Rotation.from_matrix(m).as_quat()
        kept.append(dict(owner=owner, island=sid, name=r["name"], at=[round(float(x), 3) for x in r["at"]], size=[round(float(x), 3) for x in r["size"]], turn=[round(float(x), 5) for x in q]))
    file.write_text(json.dumps({"rows": sorted(kept, key=lambda r: (r["island"], r["owner"], r["name"]))}, indent=1), encoding="utf8")


def solids(sid):
    """这座岛的碰撞盒：[(名字, 十二个三角)]。"""
    face = np.array([[0, 1, 3], [0, 3, 2], [4, 7, 5], [4, 6, 7], [0, 5, 1], [0, 4, 5], [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]])
    corner = np.array([[x, y, z] for x in (-.5, .5) for y in (-.5, .5) for z in (-.5, .5)])
    rows = json.loads((OUT / "blocks.json").read_text(encoding="utf8"))["rows"]
    return [(r["name"], (Rotation.from_quat(r["turn"]).apply(corner * r["size"]) + r["at"])[face]) for r in rows if r["island"] == sid]


def normals(p, t):
    """按面积加权的平滑法线。"""
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    n = np.zeros_like(p, float)
    for k in range(3):
        np.add.at(n, t[:, k], f)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
