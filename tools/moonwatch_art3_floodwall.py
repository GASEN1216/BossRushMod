"""望月川 MW32：洪峰深水围栏。给已有的洪峰空气墙物体加 BoxCollider 组件，不加物体、不改导航与状态表。

问题：洪峰时离可走格 0–2 格的无导航面带（主图）/ 0–3 格（导流洞）里有水深 > 1 m 的地方，玩家站进去
既不算急流（没有导航面，InSurge 为假）也不受伤。做法：在这些深水格靠岸一侧立薄墙，墙体挂在
States/flood/peak/Air（主图）与 States/seep/high/Air（导流洞）下已有的 COL_Wall_O_Air_* 物体上，
与原有空气墙同开同关；导航、状态表与 C# 都不动。

两步：
1. `plan`（离线，读 tour 导出、导航与 tour2 包里的碰撞体）：算洪峰可站的深水格与围栏边，摆墙、合并、
   查净距与其它层通道，写 ArtSource/Moonwatch/5.10-art3/mw32/floodwall.json，明细 CSV 写 Build/MoonwatchArt3-1216/mw32/。
2. `apply`（moonwatch_art3 的 floodwall 阶段）：按 floodwall.json 把盒子写进场景：新 BoxCollider 用该物体
   已有盒子的类型树做模板，只改 m_Center / m_Size；物体的 m_Component 末尾追加引用。
另有 `readback <包目录>`：回读产物包，核对每个空气墙物体的组件数与新盒子的位置尺寸。

判定（全部按格心，主图 0.25 m 格、导流洞 0.125 m 格）：
- 深水：洪峰水面（tree_49 MW31+MW317 / tree_21 MW409，与 deep.csv 显存读回差 ≤ 0.005 m）高出地面 > 1 m。
- 可站：从所有导航面格出发，沿四邻走：进入非导航格时爬升 ≤ 0.35 m、不被已有实体墙挡
  （Collision/blocked、Collision/Obb 里只绕竖轴转的盒子、本分支已有空气墙；墙体与 [站立高 + 0.35, 站立高 + 1.6] 有交叠即挡），
  离导航面格 ≤ 6 m。浅格继续扩，深格记为「围进来的深水格」并在这条边上立墙，不再往里扩。
- 墙：在深水格内、距共边 a0 ∈ {0.10…0.30} m 处立 0.10 m 厚的薄墙，取能与洪峰时可开的本层导航面保持 ≥ 0.05 m 水平净距的最小 a0；
  a0 ≤ 0.30 m 时玩家胶囊（半径约 0.3 m）的中心进不了深水格。高度：底 = min(岸, 深水格地面) − 0.27，
  顶 = max(岸 + 2.46, 水面 + 0.5)（与作者工程 HeightRange 的 −0.27 / +2.46 同）；水平 0.35 m 内有其它层可开导航面时，
  面在岸上 1 m 以上则顶压到面下 0.06 m，否则底抬到面上 2 m，压完挡不住岸上的人（底 > 岸 + 0.1 或顶 < 岸 + 1）就不立、记入未覆盖。
- 合并：同一格线、同向、同 a0、同一 30 m 分块里相邻的段合成一个盒子，取各段高度的并集再按各段限制求交，任何一段不满足就断开。
"""

import argparse
import copy
import csv
import hashlib
import json
import math
import sys
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
TOUR = ROOT / "ArtSource/Moonwatch/5.10-art-tour"
TOUR2_DIR = ROOT / "Build/MoonwatchTour-1216/tour2"
INPUT = ROOT / "ArtSource/Moonwatch/5.10-art3"
PLAN = "mw32/floodwall.json"
WORK = ROOT / "Build/MoonwatchArt3-1216/mw32"
SURGE = ROOT / "docs/design/moonwatch-dam/verify/perf-kit/surge"
TOUR2 = "405853f55adaa1ff2537a7be51f26f17267db44454d5f74de4184859d2643184"
STATES_SHA = "da1ad1c1ddd7a6774192a5aa73ff3be01cf7b985f37b86a97a190dc2442faab5"
NAV_SHA = "4f7938215c2c0ea14991ae7b04cb9d902408bc2ae06d900e428458e0a4f97dde"

BRANCHES = (
    dict(id="main", layer="main", air="States/flood/peak/Air", prefix="COL_Wall_O_Air_main_2_",
         glb="tree_49.glb", mats=("MW31", "MW317"),
         others=("gallery", "upper", "roofs", "canopy", "dome_ring", "truck_roof", "tower")),
    dict(id="tunnel", layer="tunnel", air="States/seep/high/Air", prefix="COL_Wall_O_Air_tunnel_2_",
         glb="tree_21.glb", mats=("MW409",), others=()),
)
PRESSURE = {"flood": "peak", "seep": "high"}
DEEP = 1.0          # 水深阈值
CLIMB = .35         # 进格允许的爬升
KNEE, HEAD = .35, 1.6  # 已有墙体挡人的高度窗（相对站立高）
CAP = 6.0           # 可站扩散离导航面格的上限
CLEAR = .05         # 与可开导航面的最小水平净距
THICK = .10         # 墙厚
OFFSETS = (.10, .15, .20, .25, .30)
REACH = .35         # 其它层通道的水平影响范围
BOTTOM, TOP = .27, 2.46
TILE = 30.0
RADIUS = .30        # 玩家胶囊半径（作者工程收边同值）
DIRS = ((0, 1), (0, -1), (1, 0), (-1, 0))  # (dj, di)：深水格 = 岸格 + d


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


# ---------------------------------------------------------------- 场景读取

def _quat(q):
    x, y, z, w = q["x"], q["y"], q["z"], q["w"]
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def _local(t):
    p, s = t["m_LocalPosition"], t["m_LocalScale"]
    m = np.eye(4)
    m[:3, :3] = _quat(t["m_LocalRotation"]) * np.array([s["x"], s["y"], s["z"]])
    m[:3, 3] = [p["x"], p["y"], p["z"]]
    return m


def _identity(t):
    return (t["m_LocalPosition"] == {"x": 0.0, "y": 0.0, "z": 0.0}
            and t["m_LocalRotation"] == {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}
            and t["m_LocalScale"] == {"x": 1.0, "y": 1.0, "z": 1.0})


class Scene:
    """只按需读类型树：先读全部 Transform 建父子表，GameObject 用到才读。"""

    def __init__(self, scene):
        self.scene = scene
        self.tr = {}
        for pid, obj in scene.objects.items():
            if obj.type.name == "Transform":
                t = obj.read_typetree()
                self.tr[pid] = t
        self.go_of = {pid: t["m_GameObject"]["m_PathID"] for pid, t in self.tr.items()}
        self._go = {}

    def go(self, pid):
        if pid not in self._go:
            self._go[pid] = self.scene.objects[pid].read_typetree()
        return self._go[pid]

    def name(self, tpid):
        return self.go(self.go_of[tpid])["m_Name"]

    def children(self, tpid):
        return [c["m_PathID"] for c in self.tr[tpid]["m_Children"]]

    def find(self, path):
        head, *rest = path.split("/")
        roots = [p for p, t in self.tr.items() if t["m_Father"]["m_PathID"] == 0 and self.name(p) == head]
        assert len(roots) == 1, path
        node = roots[0]
        for part in rest:
            hit = [c for c in self.children(node) if self.name(c) == part]
            assert len(hit) == 1, (path, part)
            node = hit[0]
        return node

    def world(self, tpid):
        chain = []
        while tpid:
            chain.append(tpid)
            tpid = self.tr[tpid]["m_Father"]["m_PathID"]
        m = np.eye(4)
        for p in reversed(chain):
            m = m @ _local(self.tr[p])
        return m

    def boxes(self, path, yaw_only=False):
        """子树里启用、非触发、物体自身启用的 BoxCollider：(中心, 三个半轴列向量, 来源)。"""
        out = []
        root = self.find(path)
        stack = [(root, self.world(root))]
        while stack:
            node, m = stack.pop()
            gt = self.go(self.go_of[node])
            if not gt["m_IsActive"] and node != root:
                continue
            for comp in gt["m_Component"]:
                obj = self.scene.objects[comp["component"]["m_PathID"]]
                if obj.type.name != "BoxCollider":
                    continue
                bt = obj.read_typetree()
                if bt["m_IsTrigger"] or not bt["m_Enabled"]:
                    continue
                c = np.array([bt["m_Center"][k] for k in "xyz"])
                s = np.array([bt["m_Size"][k] for k in "xyz"])
                axes = m[:3, :3] * (s / 2)
                if yaw_only and (abs(axes[1, 0]) > 1e-4 or abs(axes[1, 2]) > 1e-4
                                 or abs(axes[0, 1]) > 1e-4 or abs(axes[2, 1]) > 1e-4):
                    continue
                out.append((m[:3, :3] @ c + m[:3, 3], axes, path))
            for ch in self.children(node):
                stack.append((ch, m @ _local(self.tr[ch])))
        return out


# ---------------------------------------------------------------- 栅格

class Grid:
    def __init__(self, layer):
        self.L = layer
        self.h = layer["h"].astype(np.float64)
        self.code = layer["mask"]
        self.step = float(layer["step"])
        self.x0 = layer["x"] + layer["offset"][0]
        self.z0 = layer["z"] + layer["offset"][2]
        self.nz, self.nx = self.h.shape

    def cx(self, i):
        return self.x0 + (np.asarray(i) + .5) * self.step

    def cz(self, j):
        return self.z0 + (np.asarray(j) + .5) * self.step

    def cell(self, x, z):
        return int(math.floor((z - self.z0) / self.step)), int(math.floor((x - self.x0) / self.step))

    def tile(self, x, z):
        return int(math.floor((x - self.x0) / TILE)), int(math.floor((z - self.z0) / TILE))


def from_src(a, d, fill):
    """out[c] = a[c - d]：深水格位置上取岸格的值。"""
    dj, di = DIRS[d]
    out = np.full_like(a, fill)
    nz, nx = a.shape
    out[max(dj, 0):nz + min(dj, 0), max(di, 0):nx + min(di, 0)] = a[max(-dj, 0):nz + min(-dj, 0), max(-di, 0):nx + min(-di, 0)]
    return out


def stamp(g, boxes, block):
    """已有墙体：格心落在盒子水平投影内、且与「从邻格进来的站立高」的挡人窗交叠，就记这个方向进不来。"""
    xmax, zmax = g.x0 + g.nx * g.step, g.z0 + g.nz * g.step
    for c, axes, _ in boxes:
        u, v = axes[[0, 2], 0], axes[[0, 2], 2]
        ext = np.abs(u) + np.abs(v)
        if c[0] + ext[0] < g.x0 or c[0] - ext[0] > xmax or c[2] + ext[1] < g.z0 or c[2] - ext[1] > zmax:
            continue
        ylo, yhi = c[1] - abs(axes[1, 1]), c[1] + abs(axes[1, 1])
        i0 = max(0, math.ceil((c[0] - ext[0] - g.x0) / g.step - .5))
        i1 = min(g.nx - 1, math.floor((c[0] + ext[0] - g.x0) / g.step - .5))
        j0 = max(0, math.ceil((c[2] - ext[1] - g.z0) / g.step - .5))
        j1 = min(g.nz - 1, math.floor((c[2] + ext[1] - g.z0) / g.step - .5))
        if i1 < i0 or j1 < j0:
            continue
        jj, ii = np.mgrid[j0:j1 + 1, i0:i1 + 1]
        px, pz = g.cx(ii) - c[0], g.cz(jj) - c[2]
        uu, vv = u @ u, v @ v
        inside = np.ones(jj.shape, bool)
        if uu > 0:
            inside &= np.abs(px * u[0] + pz * u[1]) <= uu * (1 + 1e-6)
        if vv > 0:
            inside &= np.abs(px * v[0] + pz * v[1]) <= vv * (1 + 1e-6)
        jj, ii = jj[inside], ii[inside]
        if not len(jj):
            continue
        for d, (dj, di) in enumerate(DIRS):
            sj, si = jj - dj, ii - di
            ok = (sj >= 0) & (sj < g.nz) & (si >= 0) & (si < g.nx)
            hs = g.h[sj[ok], si[ok]]
            hit = (yhi > hs + KNEE) & (ylo < hs + HEAD)
            block[d][jj[ok][hit], ii[ok][hit]] = True


def reach(g, walk, deep, block, cap):
    """可站扩散：返回 (可站浅格含导航面格, 围进来的深水格, 每个方向的围栏边掩码, 每个方向允许进入的掩码)。"""
    from scipy import ndimage as ndi
    dist = ndi.distance_transform_edt(~walk) * g.step
    room = (dist <= cap) & ~walk
    move = []
    for d in range(4):
        hs = from_src(g.h, d, np.inf)
        move.append(room & (g.h - hs <= CLIMB) & ~block[d])
    S = walk.copy()
    D = np.zeros_like(walk)
    front = walk.copy()
    rounds = 0
    while front.any():
        rounds += 1
        new = np.zeros_like(walk)
        for d in range(4):
            got = from_src(front, d, False) & move[d] & ~S & ~D
            D |= got & deep
            new |= got & ~deep
        S |= new
        front = new
    fence = [from_src(S, d, False) & move[d] & D for d in range(4)]
    edge_cap = (dist > cap - g.step) & S & ~walk
    return S, D, fence, move, rounds, int(edge_cap.sum()), dist


# ---------------------------------------------------------------- 导航面

def can_open(cond):
    return any(all(t["group"] not in PRESSURE or PRESSURE[t["group"]] in t["states"] for t in br) for br in cond)


def nav_faces(nav, gid, active):
    g = next(x for x in nav["graphs"] if x["id"] == gid)
    ts = g["tileSizeMM"] * .001
    o = np.array(g["origin"], float)
    out = []
    for t in g["tiles"]:
        v = np.array(t["vertices"], np.int64).reshape(-1, 3) * .001 + o + [t["x"] * ts, 0, t["z"] * ts]
        f = np.array(t["triangles"], np.int64).reshape(-1, 3)
        c = np.array(t["conditions"], np.int64)
        out.append(v[f[active[c]]])
    return np.concatenate(out) if out else np.zeros((0, 3, 3))


def face_tree(tris):
    import shapely
    polys = shapely.polygons(tris[:, :, [0, 2]])
    return shapely.STRtree(polys), polys


def rects(arr):
    import shapely
    a = np.asarray(arr, float).reshape(-1, 4)
    return shapely.box(a[:, 0], a[:, 2], a[:, 1], a[:, 3])


# ---------------------------------------------------------------- 摆墙

def slab(g, d, j, i, a0, t=THICK):
    dj, di = DIRS[d]
    s = g.step
    if di == 1:
        e = g.x0 + i * s
        return e + a0, e + a0 + t, g.z0 + j * s, g.z0 + (j + 1) * s
    if di == -1:
        e = g.x0 + (i + 1) * s
        return e - a0 - t, e - a0, g.z0 + j * s, g.z0 + (j + 1) * s
    if dj == 1:
        e = g.z0 + j * s
        return g.x0 + i * s, g.x0 + (i + 1) * s, e + a0, e + a0 + t
    e = g.z0 + (j + 1) * s
    return g.x0 + i * s, g.x0 + (i + 1) * s, e - a0 - t, e - a0


def place(g, br, fence, water, faces, others):
    """每条围栏边取 a0、算高度区间与其它层限制；返回边表与未覆盖表。"""
    import shapely
    tree, _ = faces
    edges = []
    for d in range(4):
        jj, ii = np.nonzero(fence[d])
        dj, di = DIRS[d]
        for j, i in zip(jj.tolist(), ii.tolist()):
            edges.append([d, j, i, j - dj, i - di])
    edges = np.array(edges, np.int64).reshape(-1, 5)
    n = len(edges)
    a0 = np.full(n, np.nan)
    todo = np.arange(n)
    for off in OFFSETS:
        if not len(todo):
            break
        r = rects([slab(g, *edges[k, :3], off) for k in todo])
        bad = np.zeros(len(todo), bool)
        if len(tree.geometries):
            hit = tree.query(r, predicate="dwithin", distance=CLEAR)
            bad[np.unique(hit[0])] = True
        a0[todo[~bad]] = off
        todo = todo[bad]
    d, j, i, sj, si = edges.T
    hs, hc = g.h[sj, si], g.h[j, i]
    wc = water[j, i]
    lo = np.minimum(hs, hc) - BOTTOM
    hi = np.maximum(hs + TOP, wc + .5)
    lo_lim = np.full(n, -np.inf)
    hi_lim = np.full(n, np.inf)
    ok = ~np.isnan(a0)
    if others is not None and ok.any():
        otree, oys = others
        idx = np.flatnonzero(ok)
        r = rects([slab(g, *edges[k, :3], a0[k]) for k in idx])
        hit = otree.query(r, predicate="dwithin", distance=REACH)
        for q, f in zip(*hit):
            k = idx[q]
            fy0, fy1 = oys[f]
            if fy0 >= hs[k] + 1.0:
                hi_lim[k] = min(hi_lim[k], fy0 - .06)
            else:
                lo_lim[k] = max(lo_lim[k], fy1 + 2.0)
    lo2, hi2 = np.maximum(lo, lo_lim), np.minimum(hi, hi_lim)
    fit = ok & (lo2 <= hs + .1) & (hi2 >= hs + 1.0)
    reason = np.where(~ok, "净距", np.where(~fit, "其它层", ""))
    return dict(edges=edges, a0=a0, hs=hs, hc=hc, wc=wc, lo=lo, hi=hi, lo_lim=lo_lim, hi_lim=hi_lim, fit=fit, reason=reason)


def merge(g, e):
    """同格线、同向、同 a0、同 30 m 分块的相邻段合并。"""
    edges = e["edges"]
    keyed = defaultdict(list)
    for k in np.flatnonzero(e["fit"]):
        d, j, i = edges[k, :3]
        x0, x1, z0, z1 = slab(g, d, j, i, e["a0"][k])
        tile = g.tile((x0 + x1) / 2, (z0 + z1) / 2)
        line = i if d < 2 else j
        along = j if d < 2 else i
        keyed[(int(d), int(line), float(e["a0"][k]), tile)].append((int(along), int(k)))
    boxes = []
    for (d, line, a0, tile), rows in sorted(keyed.items()):
        rows.sort()
        run = []

        def close(run):
            if not run:
                return
            ks = [k for _, k in run]
            lo = max(min(e["lo"][ks]), max(e["lo_lim"][ks]))
            hi = min(max(e["hi"][ks]), min(e["hi_lim"][ks]))
            r = [slab(g, *edges[k, :3], a0) for k in ks]
            x0, x1 = min(q[0] for q in r), max(q[1] for q in r)
            z0, z1 = min(q[2] for q in r), max(q[3] for q in r)
            boxes.append(dict(dir=d, a0=a0, tile=tile, edges=ks, lo=lo, hi=hi, rect=(x0, x1, z0, z1)))

        for along, k in rows:
            if run:
                ks = [q for _, q in run] + [k]
                lo = max(min(e["lo"][ks]), max(e["lo_lim"][ks]))
                hi = min(max(e["hi"][ks]), min(e["hi_lim"][ks]))
                hs = e["hs"][ks]
                if along != run[-1][0] + 1 or not (np.all(lo <= hs + .1) and np.all(hi >= hs + 1.0)):
                    close(run)
                    run = []
            run.append((along, k))
        close(run)
    return boxes


# ---------------------------------------------------------------- 离线自检

def closure(g, S, D, walk, fence, move, boxes, fine):
    """细栅格（格宽 / 5）上把新墙按 0.28 m 外扩，从导航面格放水：不得漫进深水格离岸格边 0.06 m 以外的地方。

    只核新墙对围栏边的封闭（含拐角、斜向台阶）；岸格与深水格之间扩散不允许的边按挡住处理，
    范围限于可站浅格与围进来的深水格。"""
    from scipy import ndimage as ndi
    r = RADIUS - .02
    out = dict(windows=0, leakCells=0, leakArea=0.0, leakAt=[])
    if not D.any():
        return out
    shut = [D & from_src(S, d, False) & ~move[d] for d in range(4)]
    tiles = set(b["tile"] for b in boxes)
    jj, ii = np.nonzero(D)
    for j, i in zip(jj[::7].tolist(), ii[::7].tolist()):
        tiles.add(g.tile(g.cx(i), g.cz(j)))
    apron = 1.5
    for tx, tz in sorted(tiles):
        wx0, wz0 = g.x0 + tx * TILE - apron, g.z0 + tz * TILE - apron
        n = int(round((TILE + 2 * apron) / fine))
        ci = np.floor((wx0 + (np.arange(n) + .5) * fine - g.x0) / g.step).astype(int)
        cj = np.floor((wz0 + (np.arange(n) + .5) * fine - g.z0) / g.step).astype(int)
        inx = (ci >= 0) & (ci < g.nx)
        inz = (cj >= 0) & (cj < g.nz)
        CI, CJ = np.meshgrid(np.clip(ci, 0, g.nx - 1), np.clip(cj, 0, g.nz - 1))
        valid = np.outer(inz, inx)
        sw, dw, ww = S[CJ, CI] & valid, D[CJ, CI] & valid, walk[CJ, CI] & valid
        if not dw.any():
            continue
        out["windows"] += 1
        wall = np.zeros((n, n), bool)
        for b in boxes:
            x0, x1, z0, z1 = b["rect"]
            if x1 < wx0 or z1 < wz0 or x0 > wx0 + n * fine or z0 > wz0 + n * fine:
                continue
            a = max(0, int(math.floor((x0 - wx0) / fine))), min(n, int(math.ceil((x1 - wx0) / fine)))
            c = max(0, int(math.floor((z0 - wz0) / fine))), min(n, int(math.ceil((z1 - wz0) / fine)))
            wall[c[0]:c[1], a[0]:a[1]] = True
        # 岸格与深水格之间不允许走的边：在共边处画挡线。
        for d, (dj, di) in enumerate(DIRS):
            for j, i in zip(*np.nonzero(shut[d][CJ.min():CJ.max() + 1, CI.min():CI.max() + 1])):
                j, i = j + CJ.min(), i + CI.min()
                if di:
                    x = g.x0 + (i if di == 1 else i + 1) * g.step
                    a = int(round((x - wx0) / fine))
                    c = (int(math.floor((g.z0 + j * g.step - wz0) / fine)), int(math.ceil((g.z0 + (j + 1) * g.step - wz0) / fine)))
                    if 0 <= a < n:
                        wall[max(0, c[0]):min(n, c[1]), max(0, a - 1):a + 1] = True
                else:
                    z = g.z0 + (j if dj == 1 else j + 1) * g.step
                    c = int(round((z - wz0) / fine))
                    a = (int(math.floor((g.x0 + i * g.step - wx0) / fine)), int(math.ceil((g.x0 + (i + 1) * g.step - wx0) / fine)))
                    if 0 <= c < n:
                        wall[max(0, c - 1):c + 1, max(0, a[0]):min(n, a[1])] = True
        near = ndi.distance_transform_edt(~wall) * fine < r
        free = (sw | dw) & ~near
        lab, _ = ndi.label(free)
        seeds = np.unique(lab[ww & free])
        wet = np.isin(lab, seeds[seeds > 0])
        depth_in = ndi.distance_transform_edt(~sw) * fine
        leak = wet & dw & (depth_in > .06)
        if leak.any():
            out["leakCells"] += int(leak.sum())
            out["leakArea"] += float(leak.sum() * fine * fine)
            q = np.argwhere(leak)[0]
            out["leakAt"].append((round(wx0 + (q[1] + .5) * fine, 2), round(wz0 + (q[0] + .5) * fine, 2)))
    return out


OPP = (1, 0, 3, 2)


def trapped(g, walk, deep, S, D, fence, move, perm, block, e, dist, R, bdepth):
    """洪峰切换瞬间被关在墙后的风险。

    墙后 = 从围进来的深水格出发、按同样走法（不进可站浅格）能到的格。按四邻连通分片：
    片里有一格能不过新墙、不过洪峰已有空气墙和常驻墙走回可站浅格或导航面格就算出得来；出不来的片里，平水时能走到的格
    （平水不立洪峰墙，只算常驻墙）就是可能被关住的位置。同样的片在不加新墙时也出不来的，是地形本身（陡岸爬不上），
    不算这批墙带来的。格心离新墙 < 胶囊半径的，切换时胶囊与墙重叠、会被物理挤开（方向不定）。"""
    import shapely
    from scipy import ndimage as ndi
    B = D.copy()
    front = D.copy()
    while front.any():
        new = np.zeros_like(B)
        for d in range(4):
            new |= from_src(front, d, False) & move[d] & ~S & ~B
        B |= new
        front = new
    walled = [np.zeros_like(B) for _ in range(4)]
    for k in np.flatnonzero(e["fit"]):
        d, j, i = e["edges"][k, :3]
        walled[d][j, i] = True
    esc = np.zeros_like(B)
    esc0 = np.zeros_like(B)
    for d in range(4):
        o = OPP[d]
        target_s = from_src(S, o, False)          # S[x + d]
        target_h = from_src(g.h, o, np.inf)
        target_block = from_src(block[d], o, True)  # 从 x 进 x + d 被常驻墙或已有洪峰空气墙挡
        way = B & target_s & (target_h - g.h <= CLIMB) & ~target_block
        esc0 |= way
        esc |= way & ~walled[o]
    lab, n = ndi.label(B)
    free = np.zeros(n + 1, bool)
    free[np.unique(lab[esc])] = True
    free[0] = True
    stuck = B & ~free[lab]
    # 不立新墙时同一片出不出得来：出不来的是地形本身（陡岸爬不上），与这批墙无关。
    free0 = np.zeros(n + 1, bool)
    free0[np.unique(lab[esc0])] = True
    free0[0] = True
    stuck0 = B & ~free0[lab]
    # 平水时能到的格：不停在深水、只认常驻墙。
    room = (dist <= CAP) & ~walk
    reach0 = walk.copy()
    front = walk.copy()
    mv = []
    for d in range(4):
        hs = from_src(g.h, d, np.inf)
        mv.append(room & (g.h - hs <= CLIMB) & ~perm[d])
    while front.any():
        new = np.zeros_like(B)
        for d in range(4):
            new |= from_src(front, d, False) & mv[d] & ~reach0
        reach0 |= new
        front = new
    risk = stuck & reach0
    added = risk & ~stuck0
    near = np.zeros_like(B)
    if added.any() and len(R):
        jj, ii = np.nonzero(added)
        hit = shapely.STRtree(R).query(shapely.points(g.cx(ii), g.cz(jj)), predicate="dwithin", distance=RADIUS)
        near[jj[np.unique(hit[0])], ii[np.unique(hit[0])]] = True
    rl, rn = ndi.label(added)
    sizes = np.bincount(rl.ravel())[1:] if rn else np.zeros(0, int)
    big = []
    for k in np.argsort(-sizes)[:8]:
        jj, ii = np.nonzero(rl == k + 1)
        big.append(dict(cells=int(sizes[k]), x=round(float(g.cx(ii).mean()), 1), z=round(float(g.cz(jj).mean()), 1),
                        peakDeepCells=int(deep[jj, ii].sum()), baseShallowCells=int((bdepth[jj, ii] <= DEEP).sum()),
                        nearWall=int(near[jj, ii].sum())))
    area = g.step * g.step
    stats = dict(behindCells=int(B.sum()), components=int(n), escapable=int(free[1:].sum()),
                 escapableWithoutWalls=int(free0[1:].sum()), stuckCells=int(stuck.sum()), stuckWithoutWalls=int(stuck0.sum()),
                 reachableAtBase=int((B & reach0).sum()), terrainStuckAtBase=int((stuck0 & reach0).sum()),
                 addedCells=int(added.sum()), addedArea=round(float(added.sum() * area), 2),
                 addedPeakDeep=int((added & deep).sum()), addedBaseShallow=int((added & (bdepth <= DEEP)).sum()),
                 addedBaseShallowPeakDeep=int((added & deep & (bdepth <= DEEP)).sum()),
                 addedNearWall=int((added & near).sum()), addedComponents=int(rn), largest=big)
    return dict(behind=B, stuck=stuck, stuck0=stuck0, risk=added, stats=stats)


def plan(b, tour=TOUR):
    import build_moonwatch_navigation as bnav
    from moonwatch_conditions import Conditions
    import moonwatch_art3_mw32_scan as scan
    import shapely
    from scipy import ndimage as ndi

    src = tour / "export"
    assert sha(src / "states.json") == STATES_SHA and sha(tour / "navigation.json") == NAV_SHA
    table = json.loads((src / "states.json").read_bytes())
    layers, _, mech = bnav.load(src)
    logic = Conditions(table, mech)
    for L in layers.values():
        logic.compile(L)
    nav = json.loads((tour / "navigation.json").read_bytes())
    sets = nav["conditionSets"]
    assert json.loads(json.dumps(logic.conditions)) == sets
    active = np.array([can_open(c) for c in sets])
    _, flooded = scan.evaluate(sets, logic.pressure)
    sc = Scene(b.files["BuildPlayer-MoonwatchRaid"])
    permanent = sc.boxes("MoonwatchWorld/Collision/blocked") + sc.boxes("MoonwatchWorld/Collision/Obb", yaw_only=True)
    result = dict(inputs=dict(tour2=TOUR2, states=STATES_SHA, navigation=NAV_SHA), params=dict(
        deep=DEEP, climb=CLIMB, knee=KNEE, head=HEAD, cap=CAP, clear=CLEAR, thick=THICK, offsets=OFFSETS,
        reach=REACH, bottom=BOTTOM, top=TOP, radius=RADIUS), branches=[])
    detail = {}
    for br in BRANCHES:
        L = layers[br["layer"]]
        g = Grid(L)
        result["inputs"][br["glb"]] = sha(src / br["glb"])
        water = scan.water(scan.glb_triangles(src / br["glb"], set(br["mats"])), L)
        wet = water > -90
        depth = np.where(wet, water - g.h, -99.0)
        deep = wet & (depth > DEEP)
        walk = g.code != 1
        surge = walk & flooded[np.where(walk, g.code // 2, 0)]
        air_root = sc.find("MoonwatchWorld/" + br["air"])
        node = air_root
        while node:
            assert _identity(sc.tr[node]), br["air"]
            node = sc.tr[node]["m_Father"]["m_PathID"]
        air = sc.boxes("MoonwatchWorld/" + br["air"])
        gos = {}
        for ch in sc.children(air_root):
            assert _identity(sc.tr[ch])
            gpid = sc.go_of[ch]
            gt = sc.go(gpid)
            assert gt["m_Name"].startswith(br["prefix"]), gt["m_Name"]
            tx, tz = map(int, gt["m_Name"][len(br["prefix"]):].split("_"))
            comps = [c["component"]["m_PathID"] for c in gt["m_Component"]]
            nbox = sum(sc.scene.objects[c].type.name == "BoxCollider" for c in comps)
            gos[(tx, tz)] = dict(name=gt["m_Name"], go=gpid, transform=ch, components=len(comps), boxes=nbox)
        perm = [np.zeros(g.h.shape, bool) for _ in range(4)]
        stamp(g, permanent, perm)
        block = [a.copy() for a in perm]
        stamp(g, air, block)
        S, D, fence, move, rounds, at_cap, dist = reach(g, walk, deep, block, CAP)
        past = (dist > CAP) & ~walk & deep
        cap_leak = np.zeros_like(walk)
        for d in range(4):
            cap_leak |= from_src(S, d, False) & past & (g.h - from_src(g.h, d, np.inf) <= CLIMB) & ~block[d]
        tris = nav_faces(nav, br["layer"], active)
        faces = face_tree(tris)
        others = None
        if br["others"]:
            ot = np.concatenate([nav_faces(nav, o, active) for o in br["others"]])
            otree, _ = face_tree(ot)
            others = (otree, np.stack([ot[:, :, 1].min(1), ot[:, :, 1].max(1)], 1))
        e = place(g, br, fence, water, faces, others)
        boxes = merge(g, e)
        # 盒子归属：同分块的空气墙物体，没有就取分块距离最近的。
        for bx in boxes:
            x0, x1, z0, z1 = bx["rect"]
            t = g.tile((x0 + x1) / 2, (z0 + z1) / 2)
            key = t if t in gos else min(gos, key=lambda k: ((k[0] - t[0]) ** 2 + (k[1] - t[1]) ** 2, k))
            bx["go"] = gos[key]["name"]
            bx["exactTile"] = key == t
        # 净距复核（合并后的盒子）与其它层复核。
        R = rects([bx["rect"] for bx in boxes]) if boxes else []
        clear = np.full(len(boxes), np.inf)
        if len(boxes):
            near = faces[0].query(R, predicate="dwithin", distance=1.0)
            dd = shapely.distance(R[near[0]], faces[1][near[1]])
            np.minimum.at(clear, near[0], dd)
            for bx, c in zip(boxes, clear):
                bx["clear"] = float(c)
            assert clear.min() >= CLEAR - 1e-9, clear.min()
            if others is not None:
                hit = others[0].query(R, predicate="dwithin", distance=REACH)
                for q, f in zip(*hit):
                    fy0, fy1 = others[1][f]
                    bx = boxes[q]
                    assert bx["hi"] <= fy0 - .06 + 1e-9 or bx["lo"] >= fy1 + 2.0 - 1e-9, (bx, fy0, fy1)
        fine = g.step / 5
        cl = closure(g, S, D, walk, fence, move, boxes, fine)
        bdepth = base_depth(tour, br["id"], g)
        trap = trapped(g, walk, deep, S, D, fence, move, perm, block, e, dist, R, bdepth)
        behind = trap["behind"]
        margin = int(math.ceil(.30 / g.step))
        band = (dist <= margin * g.step) & ~walk
        stats = dict(
            walkable=int(walk.sum()), surge=int(surge.sum()), deepWalkNonSurge=int((walk & deep & ~surge).sum()),
            shallowReached=int((S & ~walk).sum()), deepFenced=int(D.sum()), deepFencedBand=int((D & band).sum()),
            deepFencedBeyond=int((D & ~band).sum()), deepBandAll=int((band & deep).sum()),
            deepBandBehind=int((band & deep & behind & ~D).sum()), deepBandUnreachable=int((band & deep & ~behind).sum()),
            bfsRounds=rounds, shallowAtCap=at_cap, deepPastCap=int(cap_leak.sum()),
            fenceEdges=int(len(e["edges"])), coveredEdges=int(e["fit"].sum()),
            uncovered=dict(Counter(e["reason"][~e["fit"]].tolist())), boxes=len(boxes),
            offsets=dict(Counter(float(bx["a0"]) for bx in boxes)),
            gos=len(set(bx["go"] for bx in boxes)), goMisses=int(sum(not bx["exactTile"] for bx in boxes)),
            minClear=float(clear.min()) if len(boxes) else None, closure=cl,
            behindCells=int(behind.sum()), trap=trap["stats"])
        print(br["id"], json.dumps(stats, ensure_ascii=False), flush=True)
        branch = dict(id=br["id"], air=br["air"], gos={v["name"]: dict(go=v["go"], transform=v["transform"],
                                                                         components=v["components"], boxes=v["boxes"])
                                                        for v in gos.values()},
                      boxes=[[bx["go"], *map(lambda v: round(float(v), 4), (
                          (bx["rect"][0] + bx["rect"][1]) / 2, (bx["lo"] + bx["hi"]) / 2, (bx["rect"][2] + bx["rect"][3]) / 2,
                          bx["rect"][1] - bx["rect"][0], bx["hi"] - bx["lo"], bx["rect"][3] - bx["rect"][2]))] for bx in boxes],
                      stats=stats)
        result["branches"].append(branch)
        detail[br["id"]] = dict(g=g, water=water, depth=depth, S=S, D=D, walk=walk, surge=surge, band=band,
                                behind=behind, trap=trap, bdepth=bdepth, e=e, boxes=boxes)
    body = json.dumps([b_["boxes"] for b_ in result["branches"]], separators=(",", ":"))
    result["boxesSha256"] = hashlib.sha256(body.encode()).hexdigest()
    return result, detail


def base_depth(tour, layer, g):
    """洪峰前的水深：主图取平水（tree_48），导流洞取默认的 seep=dry（没有水）。"""
    import moonwatch_art3_mw32_scan as scan
    if layer != "main":
        return np.full(g.h.shape, -99.0)
    w = scan.water(scan.glb_triangles(tour / "export/tree_48.glb", {"MW31", "MW317"}), g.L)
    return np.where(w > -90, w - g.h, -99.0)


def write_tables(result, detail, tour, out):
    out.mkdir(parents=True, exist_ok=True)
    with (out / "floodwall_cells.csv").open("w", newline="", encoding="utf8") as f:
        w = csv.writer(f)
        # 墙后的全部格：role=edge 是挨着岸格、墙立在它里面的深水格；ring=band 在导航面外 margin 格以内。
        w.writerow(["branch", "i", "j", "x", "z", "ground", "peakWater", "peakDepth", "baseDepth", "role", "ring",
                    "openEdge", "stuck", "stuckWithoutWalls", "addedTrapRisk"])
        for bid, d in detail.items():
            g, e, bd = d["g"], d["e"], d["bdepth"]
            open_edge = set()
            for k in np.flatnonzero(~e["fit"]):
                open_edge.add((int(e["edges"][k, 1]), int(e["edges"][k, 2])))
            for j, i in zip(*np.nonzero(d["behind"])):
                w.writerow([bid, i, j, round(float(g.cx(i)), 3), round(float(g.cz(j)), 3), round(float(g.h[j, i]), 3),
                            round(float(d["water"][j, i]), 3) if d["water"][j, i] > -90 else "",
                            round(float(d["depth"][j, i]), 3) if d["water"][j, i] > -90 else "",
                            round(float(bd[j, i]), 3) if bd[j, i] > -90 else "",
                            "edge" if d["D"][j, i] else "behind", "band" if d["band"][j, i] else "beyond",
                            int((j, i) in open_edge), int(d["trap"]["stuck"][j, i]), int(d["trap"]["stuck0"][j, i]),
                            int(d["trap"]["risk"][j, i])])
    with (out / "floodwall_boxes.csv").open("w", newline="", encoding="utf8") as f:
        w = csv.writer(f)
        w.writerow(["branch", "n", "go", "cx", "cy", "cz", "sx", "sy", "sz", "dir", "a0", "edges", "minClear"])
        for br in result["branches"]:
            for n, (row, bx) in enumerate(zip(br["boxes"], detail[br["id"]]["boxes"])):
                w.writerow([br["id"], n, *row, "+x -x +z -z".split()[bx["dir"]], bx["a0"], len(bx["edges"]), round(bx["clear"], 3)])
    with (out / "floodwall_uncovered.csv").open("w", newline="", encoding="utf8") as f:
        w = csv.writer(f)
        w.writerow(["branch", "i", "j", "x", "z", "dir", "reason", "shoreGround", "deepGround", "loLimit", "hiLimit"])
        for bid, d in detail.items():
            g, e = d["g"], d["e"]
            for k in np.flatnonzero(~e["fit"]):
                dd, j, i = e["edges"][k, :3]
                w.writerow([bid, i, j, round(float(g.cx(i)), 3), round(float(g.cz(j)), 3), "+x -x +z -z".split()[dd],
                            e["reason"][k], round(float(e["hs"][k]), 3), round(float(e["hc"][k]), 3),
                            round(float(e["lo_lim"][k]), 3), round(float(e["hi_lim"][k]), 3)])


def surge_points(detail):
    """deep.csv / reach.csv 各点：所在格是不是围进来的深水格、是不是可站浅格。"""
    out = {}
    m = detail["main"]
    g, S, D, B, W = m["g"], m["S"], m["D"], m["behind"], m["walk"]

    def where(x, z):
        # deep.csv 的点在格角上：看四周四格；reach.csv 的点按所在格。
        j, i = g.cell(x + 1e-6, z + 1e-6)
        around = [(j - a, i - c) for a in (0, 1) for c in (0, 1)]
        if any(D[q] for q in around):
            return "墙后边界格"
        if any(B[q] for q in around):
            return "墙后"
        if any(W[q] for q in around):
            return "导航面格"
        return "可站浅格" if any(S[q] for q in around) else "扩散不到"

    rows = list(csv.DictReader((SURGE / "deep.csv").open(encoding="utf8")))
    out["deep.csv"] = dict(Counter(where(float(r["x"]), float(r["z"])) for r in rows))
    rr = {}
    for r in csv.DictReader((SURGE / "reach.csv").open(encoding="utf8")):
        if not r["maxDeepNonSurge"] or float(r["maxDeepNonSurge"]) <= DEEP:
            continue
        x, z, _ = map(float, r["deepAt"].split("/"))
        rr[r["id"]] = where(x, z)
    out["reach.csv"] = rr
    return out


# ---------------------------------------------------------------- 写包

def apply(b, transforms=None, scene_new=None, inputs=None, **kw):
    """moonwatch_art3 的 floodwall 阶段：按 floodwall.json 往空气墙物体上加 BoxCollider。"""
    path = Path(inputs or INPUT) / PLAN
    plan_ = json.loads(path.read_bytes())
    assert plan_["inputs"]["tour2"] == TOUR2
    body = json.dumps([br["boxes"] for br in plan_["branches"]], separators=(",", ":"))
    assert hashlib.sha256(body.encode()).hexdigest() == plan_["boxesSha256"]
    scene = b.files["BuildPlayer-MoonwatchRaid"]
    pid = max(max(scene.objects), max((row[0] for row in scene_new), default=0)) + 1
    report = dict(plan=sha(path), branches={})
    for br in plan_["branches"]:
        rows = defaultdict(list)
        for row in br["boxes"]:
            rows[row[0]].append(row[1:])
        touched = {}
        for name, items in sorted(rows.items()):
            meta = br["gos"][name]
            go = scene.objects[meta["go"]]
            gt = go.read_typetree()
            assert gt["m_Name"] == name and go.path_id not in transforms, name
            tt = scene.objects[meta["transform"]].read_typetree()
            assert tt["m_GameObject"]["m_PathID"] == go.path_id and _identity(tt), name
            node = tt["m_Father"]["m_PathID"]
            parts = br["air"].split("/")
            for part in reversed(parts):
                ft = scene.objects[node].read_typetree()
                assert _identity(ft) and scene.objects[ft["m_GameObject"]["m_PathID"]].read_typetree()["m_Name"] == part
                node = ft["m_Father"]["m_PathID"]
            comps = [c["component"]["m_PathID"] for c in gt["m_Component"]]
            assert len(comps) == meta["components"], name
            tpl = next(scene.objects[c] for c in comps if scene.objects[c].type.name == "BoxCollider")
            base = tpl.read_typetree()
            assert base["m_GameObject"]["m_PathID"] == go.path_id and not base["m_IsTrigger"] and base["m_Enabled"]
            for cx, cy, cz, sx, sy, sz in items:
                t = copy.deepcopy(base)
                t["m_Center"] = {"x": float(cx), "y": float(cy), "z": float(cz)}
                t["m_Size"] = {"x": float(sx), "y": float(sy), "z": float(sz)}
                scene_new.append((pid, tpl.type_id, tpl.save_typetree(t)))
                gt["m_Component"].append({"component": {"m_FileID": 0, "m_PathID": pid}})
                pid += 1
            transforms[go.path_id] = go.save_typetree(gt)
            touched[name] = len(items)
        report["branches"][br["id"]] = dict(boxes=len(br["boxes"]), gos=len(touched))
        print("floodwall", br["id"], "boxes", len(br["boxes"]), "gos", len(touched), flush=True)
    return report


def readback(bundle_dir, inputs=INPUT):
    """回读产物包：每个空气墙物体的组件数 = 原数 + 新盒子数，新盒子与清单逐个一致。"""
    import moonwatch_streams as streams
    plan_ = json.loads((Path(inputs) / PLAN).read_bytes())
    b = streams.load_bundle(Path(bundle_dir) / "moonwatch_raid", True)
    scene = b.files[streams.SCENE]
    out = {}
    for br in plan_["branches"]:
        want = defaultdict(list)
        for row in br["boxes"]:
            want[row[0]].append(row[1:])
        stats = dict(gos=0, newBoxes=0, maxError=0.0, componentsBefore=0, componentsAfter=0, boxesAfter=0)
        for name, meta in br["gos"].items():
            gt = scene.objects[meta["go"]].read_typetree()
            assert gt["m_Name"] == name
            comps = [c["component"]["m_PathID"] for c in gt["m_Component"]]
            assert len(comps) == meta["components"] + len(want.get(name, ())), (name, len(comps))
            stats["componentsBefore"] += meta["components"]
            stats["componentsAfter"] += len(comps)
            news = comps[meta["components"]:]
            stats["boxesAfter"] += sum(scene.objects[c].type.name == "BoxCollider" for c in comps)
            for c, row in zip(news, want.get(name, ())):
                o = scene.objects[c]
                assert o.type.name == "BoxCollider"
                t = o.read_typetree()
                assert t["m_GameObject"]["m_PathID"] == meta["go"] and t["m_Enabled"] and not t["m_IsTrigger"]
                got = [t["m_Center"][k] for k in "xyz"] + [t["m_Size"][k] for k in "xyz"]
                # 场景里存的是 float32：与清单值的 float32 舍入逐位相同才算对上。
                stats["maxError"] = max(stats["maxError"], float(np.max(np.abs(
                    np.array(got, np.float64) - np.array(row, np.float32).astype(np.float64)))))
                stats["newBoxes"] += 1
            if want.get(name):
                stats["gos"] += 1
        assert stats["newBoxes"] == len(br["boxes"]) and stats["maxError"] == 0.0, stats
        out[br["id"]] = stats
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("plan", help="算围栏、写 floodwall.json 与明细 CSV")
    p.add_argument("--tour", type=Path, default=TOUR)
    p.add_argument("--base", type=Path, default=TOUR2_DIR)
    p.add_argument("--out", type=Path, default=WORK)
    p.add_argument("--check", action="store_true", help="只核对重算结果与已存 floodwall.json 一致，不写文件")
    r = sub.add_parser("readback", help="回读产物包")
    r.add_argument("bundle_dir", type=Path)
    args = ap.parse_args()
    if args.cmd == "readback":
        print(json.dumps(readback(args.bundle_dir), ensure_ascii=False, indent=1))
        return
    import moonwatch_streams as streams
    assert streams.bundle_facts(args.base / "moonwatch_raid")["sha256"] == TOUR2
    b = streams.load_bundle(args.base / "moonwatch_raid", True)
    result, detail = plan(b, args.tour)
    result["surgePoints"] = surge_points(detail)
    print("surgePoints", json.dumps(result["surgePoints"], ensure_ascii=False), flush=True)
    target = INPUT / PLAN
    text = json.dumps(result, ensure_ascii=False, indent=1) + "\n"
    if args.check:
        old = json.loads(target.read_bytes())
        assert old["boxesSha256"] == result["boxesSha256"], (old["boxesSha256"], result["boxesSha256"])
        print("FLOODWALL_PLAN_SAME", result["boxesSha256"])
        return
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(text, encoding="utf8")
    write_tables(result, detail, args.tour, args.out)
    print("FLOODWALL_PLAN_OK", result["boxesSha256"], sum(len(br["boxes"]) for br in result["branches"]))


if __name__ == "__main__":
    sys.path.insert(0, str(ROOT / "tools"))
    main()
