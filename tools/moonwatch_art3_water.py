"""望月川第三批美术：水面烘焙。只改 Vertex_One_Water 网格的顶点色 rgb、uv0 和少量露出地面的边界顶点 XZ。

范围：Vertex_One_Water 的 250 个渲染器（Visual/VIS_Water、States/flood/base、States/flood/peak）。
透明渗水 MW409_Two 与 MW334_Two 不动。不加面、不删面、不改顶点数、不改 alpha（共面层号）、不改法线。

顶点数据约定（与 ArtSource/Moonwatch/5.10-art3/water/MoonwatchEnvironment.shader 的 MoonwatchWaterDecode 逐式对应）：
- color.rgb：线性水体色，已含水深明暗、浅水河床色与洪峰淤色。
- uv0.x = dir*32 + spd：dir 0..63（角 = dir/64·2π，0 朝 +X、π/2 朝 +Z），spd 0..31（流速 = 5·(spd/31)² m/s）。
- uv0.y = shore*32 + white：shore 0..63（= 63·saturate(1 − 离干岸水平距离/3 m)，水线与岸下为 63），white 0..31。
  全是 0..2047 的整数，半精度也是精确值；uv0 = (0, 0) 即静水、远岸、无白水。

各量的来源（全部按世界坐标算，相邻分块网格的接缝两侧取值一致）：
- 水位与露水：按水体分组把本组网格栅格化到 0.25 m 格（与 moonwatch_art3_waterfield 同一格），露水 = 水位高于地形。
  地形取 waterfield.build 的 terrain。离岸距离 = 露水格到最近干格的距离（EDT）。
- 主河系（坝下尾水 + 外河）的流向：0.5 m 格上解带深度权重的势流（Manning 式导水率 h^(5/3)），
  尾水渠、泄洪渠、西沟口、林间溪排水口为入流，南边界出流；再按河段把流速对到设定值。
- 西溪、林间溪按 layout 中线取向，流速按水面坡度调；库区整片一个向坝慢漂码，两个进水口附近略吸流；鱼塘静水。
- 白水：跌水面脚下、高水面落到低水面的交接处、渠口、露出水面的墩桩石块的尾流、淹没桥面的下游、
  浅滩急流；沿流向往下游拖尾。
"""

import json
import os
import pickle
import re
from collections import defaultdict
from pathlib import Path

import moonwatch_art3_waterfield as wf
import moonwatch_streams as streams
import numba
import numpy as np
from scipy import ndimage, sparse
from scipy.sparse.linalg import spsolve

ROOT = Path(__file__).resolve().parents[1]
TOUR2 = "405853f55adaa1ff2537a7be51f26f17267db44454d5f74de4184859d2643184"
INVENTORY = wf.INVENTORY
SCENEMAP = ROOT / "Build/MoonwatchArt3-1216/work/scenemap.pkl"
LAYOUT = ROOT / "docs/design/moonwatch-dam/layout.js"

SPEED_MAX, SHORE_RANGE = 5.0, 3.0
STATES = {"calm": ("Visual/VIS_Water", "States/flood/base"), "peak": ("Visual/VIS_Water", "States/flood/peak")}
BODIES = (("坝下尾水", "tail"), ("外河（", "outer"), ("外河南端", "outer_far"), ("外区林间溪", "forest"),
          ("坝前库区近岸", "res"), ("库区远景", "res_far"), ("镇东南鱼塘", "pond"), ("坝区西溪", "west"))
GROUP = {"tail": "river", "outer": "river", "outer_far": "river", "forest": "forest", "west": "west",
         "res": "res", "res_far": "res", "pond": "pond"}

# 颜色（线性 0–1）。深水本色沿用原型：外河 / 库区 0x578481，坝下尾水与西溪 0x467c7a（proto/outer-water.mjs）。
OUTER = np.array([24, 59, 56]) / 255.0
INSIDE = np.array([16, 51, 50]) / 255.0
SILT = np.array([0.16, 0.115, 0.06])  # 洪水泥沙色
BED_DEFAULT = np.array([96, 65, 30]) / 255.0  # 由原尾水浅滩色反推的河床色，取不到地面色时用
BED_MIX = {"calm": 0.35, "peak": 0.15}  # 浅水掺河床色的上限（原型 0.35）；洪水浑，看不见底
SILT_MIX = {"river": 0.44, "forest": 0.34}  # 洪峰掺泥沙；白水处再加 0.12

# 中线（layout.js：西沟 2040 行、林间溪 206 行），按下游顺序。
WEST_PTS = [[2, 46], [16, 47], [30, 45.5], [44, 46], [56, 47.5], [70, 47], [84, 49], [96, 52], [108, 54]]
FOREST_PTS = [[-248, -200], [-220, -214], [-196, -232], [-170, -256], [-140, -272], [-110, -284], [-84, -296],
              [-56, -306], [-18, -318], [12, -330], [42, -340], [72, -352]]
CREEK = {  # 基准流速（m/s，calm / peak）、半宽、最大流速
    "west": dict(pts=WEST_PTS, half=1.4, v={"calm": 0.6, "peak": 0.6}, vmax=2.0, cascade=(0.045, 0.13), white=0.8),
    "forest": dict(pts=FOREST_PTS, half=1.6, v={"calm": 0.5, "peak": 1.2}, vmax=2.6, cascade=(0.03, 0.09), white=0.55),
}

# 主河系分段目标流速（m/s，主流 70 分位）：x0, z0, x1, z1 为分段范围，按顺序后者覆盖前者。
ZONES = (
    ("outer", (-1e9, -1e9, 1e9, 0.0), {"calm": 0.6, "peak": 2.6}),
    ("bridge", (-1e9, -392.0, 1e9, -350.0), {"calm": 0.65, "peak": 3.1}),
    ("river", (-1e9, 0.0, 1e9, 78.0), {"calm": 0.5, "peak": 2.8}),
    ("ford", (-1e9, 28.0, 1e9, 44.0), {"calm": 0.75, "peak": 3.3}),
    ("pool", (-1e9, 78.0, 1e9, 95.5), {"calm": 0.25, "peak": 1.8}),
    ("tailrace", (-1e9, 95.5, 110.0, 1e9), {"calm": 0.7, "peak": 3.0}),
    ("spillway", (110.0, 95.5, 1e9, 1e9), {"calm": 0.2, "peak": 4.0}),
    # 林间溪入河段（外河网格里 x 48–58 那段）：和林间溪本身的流速接上（creek_flow 实测 p50 0.50 / 1.21）
    ("creek_mouth", (40.0, -352.0, 57.0, -334.0), {"calm": 0.5, "peak": 1.2}),
)
# 这些段窄而浅，和旁边大河的放大倍数一抹就被拉高，直接封顶在目标流速。
EXACT_ZONES = ("creek_mouth",)
# 入流：名称、矩形、calm / peak 流量（m³/s，只定各入口的比例；绝对流速由 ZONES 对齐）。渠口在坝下游面 z=147（layout.js crest）。
# 常水：发电尾水为主，泄洪闸关着只有渗漏；洪峰：泄洪闸全开（spillway_release），泄洪渠流量大于尾水渠。
INLETS = (
    ("tailrace", (86.0, 143.0, 98.0, 147.5), {"calm": 3.0, "peak": 40.0}),
    ("spillway", (126.0, 143.0, 138.0, 147.5), {"calm": 0.3, "peak": 60.0}),
)
# 点状小入流：西沟口两处口门（audit.md:3944），洪峰交接线上移（audit.md:3948），林间溪排水口。流量 m³/s。
POINT_INLETS = {
    # 林间溪在外河网格里还有一段 x 48–68 的入河段（y 1.4 → 0.4，再从 x 66–70 跌进外河），进水点放在这段的上游头上，
    # 整段才会顺着往东流进外河（放在 x 70 的河边会让这段变成死水湾、流向乱指）。
    "calm": (("西沟口南", (104.5, 43.2), 0.2), ("西沟口北", (104.0, 52.0), 0.2), ("林间溪", (48.5, -343.0), 0.5)),
    "peak": (("西沟口", (90.0, 51.0), 2.0), ("林间溪", (48.5, -343.0), 4.0)),
}
# 渠口白水：矩形、calm / peak 强度、拖尾长度（m）。泄洪闸平时关着，洪峰全开（spillway_release）。
OUTLET_WHITE = (
    ((87.5, 142.5, 96.5, 147.5), {"calm": 0.4, "peak": 0.85}, {"calm": 6.0, "peak": 12.0}),
    ((127.5, 140.5, 136.5, 147.5), {"calm": 0.0, "peak": 1.0}, {"calm": 1.0, "peak": 18.0}),
)
# 渡口：渡船两头的泊位（Movers/ferry 在 far 端 x 91–96、near 端 x 105–110，z 4.3–6.2）和东岸栈台（x 108–119, z 2–5）。
# 洪峰时船体和栈台挡水，下游拖白水；平时不加。
FERRY_WHITE = (
    ((91.0, 4.0, 96.0, 6.5), {"calm": 0.0, "peak": 0.75}, 10.0),
    ((105.0, 4.0, 110.0, 6.5), {"calm": 0.0, "peak": 0.75}, 10.0),
    ((108.0, 1.5, 119.5, 5.5), {"calm": 0.0, "peak": 0.6}, 8.0),
)
# 林间溪两处汀步（layout 的 (-191,-236)、(-83,-297)；实物是 VIS_SW_props 下横过溪面的一排石块，顶面只比洪峰水面高 0.1–0.25 m）。
# 整排 7 m 长，比障碍簇上限 3 m 大，自动找障碍会当成岸线丢掉，这里直接给范围。
CREEK_STONES = {
    "forest": (((-192.6, -239.7, -189.4, -232.3), {"calm": 0.45, "peak": 0.75}),
               ((-85.0, -300.8, -81.0, -293.2), {"calm": 0.45, "peak": 0.75})),
}
CAP = {"calm": 2.2, "peak": 1.5}  # 局部流速不超过本段目标的倍数（窄口浅水的势流尖峰）
# 库区：向坝缓漂，两个进水口（尾水渠、泄洪渠的坝上游侧）略有吸流。
RES_DRIFT = np.array([0.0, -0.02])
RES_SINKS = (((92.0, 160.0), 0.45), ((132.0, 160.0), 0.15))
RES_VMAX = 0.15
RES_STILL = 0.05

# 边界平滑：只动露出地面的边界顶点（岸下的、分块接缝上的都钉住，所以不会让岸下露缝），单点最多半格（0.5 m）。
# 不加面、不加顶点，只改这些顶点的 XZ。
# 开关：环境变量 MOONWATCH_WATER_SMOOTH = focus（默认，只做下面列出的最显眼几处）/ all / off。
SMOOTH_MAX, SMOOTH_ITER = 0.5, 40
SMOOTH_REGIONS = (
    ("西溪各潭与西沟口池（尾水西南角）", (0.0, 40.0, 108.0, 58.0)),
)


def smooth(a, b, x):
    t = np.clip((np.asarray(x, "f8") - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- 栅格


@numba.njit(cache=True)
def _raster(tri, level, x0, z0, step):
    """三角形俯视栅格化，每格取最高 y（格心采样）。"""
    nz, nx = level.shape
    for t in range(tri.shape[0]):
        ax, ay, az = tri[t, 0]
        bx, by, bz = tri[t, 1]
        cx, cy, cz = tri[t, 2]
        det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        if abs(det) < 1e-9:
            continue
        i0 = max(0, int(np.floor((min(ax, bx, cx) - x0) / step - 0.5)))
        i1 = min(nx - 1, int(np.ceil((max(ax, bx, cx) - x0) / step - 0.5)))
        j0 = max(0, int(np.floor((min(az, bz, cz) - z0) / step - 0.5)))
        j1 = min(nz - 1, int(np.ceil((max(az, bz, cz) - z0) / step - 0.5)))
        for j in range(j0, j1 + 1):
            z = z0 + (j + 0.5) * step
            for i in range(i0, i1 + 1):
                x = x0 + (i + 0.5) * step
                l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det
                l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det
                l3 = 1.0 - l1 - l2
                if l1 < -1e-6 or l2 < -1e-6 or l3 < -1e-6:
                    continue
                y = l1 * ay + l2 * by + l3 * cy
                if y > level[j, i]:
                    level[j, i] = y


@numba.njit(cache=True)
def _draw(tri, col, img, zbuf, x0, z0, step):
    """带颜色插值的最高面栅格化（河床取色用）。"""
    nz, nx = zbuf.shape
    for t in range(tri.shape[0]):
        ax, ay, az = tri[t, 0]
        bx, by, bz = tri[t, 1]
        cx, cy, cz = tri[t, 2]
        det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        if abs(det) < 1e-9:
            continue
        i0 = max(0, int(np.floor((min(ax, bx, cx) - x0) / step - 0.5)))
        i1 = min(nx - 1, int(np.ceil((max(ax, bx, cx) - x0) / step - 0.5)))
        j0 = max(0, int(np.floor((min(az, bz, cz) - z0) / step - 0.5)))
        j1 = min(nz - 1, int(np.ceil((max(az, bz, cz) - z0) / step - 0.5)))
        for j in range(j0, j1 + 1):
            z = z0 + (j + 0.5) * step
            for i in range(i0, i1 + 1):
                x = x0 + (i + 0.5) * step
                l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det
                l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det
                l3 = 1.0 - l1 - l2
                if l1 < -1e-6 or l2 < -1e-6 or l3 < -1e-6:
                    continue
                y = l1 * ay + l2 * by + l3 * cy
                if y <= zbuf[j, i]:
                    continue
                zbuf[j, i] = y
                for k in range(3):
                    img[j, i, k] = l1 * col[t, 0, k] + l2 * col[t, 1, k] + l3 * col[t, 2, k]


@numba.njit(cache=True)
def _cross(tri, level, mark, x0, z0, step):
    """非水几何与水面的交线（水线）落在哪些格：墩、桩、石块、船身这类穿出水面的东西。"""
    nz, nx = level.shape
    px = np.zeros(3)
    pz = np.zeros(3)
    for t in range(tri.shape[0]):
        cx = (tri[t, 0, 0] + tri[t, 1, 0] + tri[t, 2, 0]) / 3.0
        cz = (tri[t, 0, 2] + tri[t, 1, 2] + tri[t, 2, 2]) / 3.0
        ci = int((cx - x0) / step)
        cj = int((cz - z0) / step)
        if ci < 0 or cj < 0 or ci >= nx or cj >= nz:
            continue
        lv = level[cj, ci]
        if not np.isfinite(lv):
            continue
        lo = min(tri[t, 0, 1], tri[t, 1, 1], tri[t, 2, 1])
        hi = max(tri[t, 0, 1], tri[t, 1, 1], tri[t, 2, 1])
        if lo >= lv or hi <= lv:
            continue
        n = 0
        for e in range(3):
            a = e
            b = (e + 1) % 3
            ya = tri[t, a, 1] - lv
            yb = tri[t, b, 1] - lv
            if (ya < 0.0) != (yb < 0.0) and n < 3:
                s = ya / (ya - yb)
                px[n] = tri[t, a, 0] + s * (tri[t, b, 0] - tri[t, a, 0])
                pz[n] = tri[t, a, 2] + s * (tri[t, b, 2] - tri[t, a, 2])
                n += 1
        if n < 2:
            continue
        length = np.hypot(px[1] - px[0], pz[1] - pz[0])
        k = int(length / (0.5 * step)) + 1
        for q in range(k + 1):
            s = q / k
            x = px[0] + s * (px[1] - px[0])
            z = pz[0] + s * (pz[1] - pz[0])
            i = int((x - x0) / step)
            j = int((z - z0) / step)
            if 0 <= i < nx and 0 <= j < nz:
                mark[j, i] += 1


class Box:
    """与 waterfield 主格对齐的子格。格心 (x0 + (i + 0.5)·step, z0 + (j + 0.5)·step)。"""

    def __init__(self, i0, j0, nx, nz, step):
        self.i0, self.j0, self.nx, self.nz, self.step = i0, j0, nx, nz, step
        self.x0 = wf.X0 + i0 * wf.STEP
        self.z0 = wf.Z0 + j0 * wf.STEP

    @classmethod
    def around(cls, lo, hi, margin=4.0, even=True):
        i0 = int(np.floor((lo[0] - margin - wf.X0) / wf.STEP))
        j0 = int(np.floor((lo[1] - margin - wf.Z0) / wf.STEP))
        i1 = int(np.ceil((hi[0] + margin - wf.X0) / wf.STEP))
        j1 = int(np.ceil((hi[1] + margin - wf.Z0) / wf.STEP))
        i0, j0 = max(0, i0 - i0 % 2), max(0, j0 - j0 % 2)
        i1, j1 = min(wf.NX, i1), min(wf.NZ, j1)
        nx, nz = i1 - i0, j1 - j0
        if even:
            nx, nz = nx - nx % 2, nz - nz % 2
        return cls(i0, j0, nx, nz, wf.STEP)

    def half(self):
        """同范围的 0.5 m 格。"""
        return Box(self.i0, self.j0, self.nx // 2, self.nz // 2, 2 * wf.STEP)

    def crop(self, full):
        assert self.step == wf.STEP
        return full[self.j0:self.j0 + self.nz, self.i0:self.i0 + self.nx]

    def centers(self):
        x = self.x0 + (np.arange(self.nx) + 0.5) * self.step
        z = self.z0 + (np.arange(self.nz) + 0.5) * self.step
        return np.meshgrid(x, z)

    def inside(self, x, z, margin=0.0):
        return ((x >= self.x0 - margin) & (x <= self.x0 + self.nx * self.step + margin)
                & (z >= self.z0 - margin) & (z <= self.z0 + self.nz * self.step + margin))

    def sample(self, f, x, z, order=1):
        fx = np.clip((np.asarray(x) - self.x0) / self.step - 0.5, 0, self.nx - 1.0)
        fz = np.clip((np.asarray(z) - self.z0) / self.step - 0.5, 0, self.nz - 1.0)
        return ndimage.map_coordinates(np.asarray(f, "f8"), [fz, fx], order=order, mode="nearest")

    def cell(self, x, z):
        i = np.clip(((np.asarray(x) - self.x0) / self.step).astype(int), 0, self.nx - 1)
        j = np.clip(((np.asarray(z) - self.z0) / self.step).astype(int), 0, self.nz - 1)
        return j, i

    def rect(self, r):
        X, Z = self.centers()
        return (X >= r[0]) & (X <= r[2]) & (Z >= r[1]) & (Z <= r[3])


def block_mean(a, k=2):
    nz, nx = a.shape[0] // k, a.shape[1] // k
    return a[:nz * k, :nx * k].reshape(nz, k, nx, k).mean(axis=(1, 3))


# ---------------------------------------------------------------- 读网格


class Mesh:
    def __init__(self, row, body, t, v, ix):
        self.row, self.body, self.group = row, body, GROUP[body]
        self.uid = row["mesh_path_id"]
        self.branch = row["branch"]
        self.static = self.branch == "Visual/VIS_Water"
        self.state = "calm" if self.branch != "States/flood/peak" else "peak"
        self.pos0 = v["pos"].astype("f8")
        self.pos = self.pos0.copy()
        self.ix = ix.astype(np.int64)
        self.n = len(v)
        self.uvtype = v.dtype["uv"].base
        self.rgb0 = v["color"][:, :3].copy()
        self.uv0 = v["uv"].astype("f8")
        self.moved = np.zeros(0, np.int64)


def body_of(row):
    for prefix, key in BODIES:
        if row["water_body"].startswith(prefix):
            return key
    raise KeyError(row["water_body"])


def load_meshes(b):
    from moonwatch_art3 import read_mesh

    shared, res = b.files[streams.SHARED], b.files[streams.RESOURCE]
    inv = json.loads(INVENTORY.read_text(encoding="utf8"))
    assert inv["bundle"]["sha256"] == TOUR2, inv["bundle"]
    out = []
    for r in inv["renderers"]:
        if r["material"] != "Vertex_One_Water":
            continue
        t, v, ix = read_mesh(shared.objects[r["mesh_path_id"]], res)
        m = Mesh(r, body_of(r), t, v, ix)
        assert np.allclose(m.pos.min(0), r["world_min"], atol=1e-3) and np.allclose(m.pos.max(0), r["world_max"], atol=1e-3), r["name"]
        assert set(np.unique(v["color"][:, 3]).tolist()) == {255}, r["name"]
        out.append(m)
    assert len(out) == 250 and len({m.uid for m in out}) == 250
    return out


def members(meshes, group, state):
    """某组在某状态下可见的网格：静态的两态共用，flood/base 只在 calm，flood/peak 只在 peak。"""
    return [m for m in meshes if m.group == group and (m.static or m.state == state)]


# ---------------------------------------------------------------- 水位、露水、离岸


class Field:
    """一组水面在一个状态下的 0.25 m 场：水位、露水、离岸距离、水深。"""

    def __init__(self, group, state, meshes, terrain):
        self.group, self.state = group, state
        pts = np.concatenate([m.pos for m in meshes])
        inside = (pts[:, 0] > wf.X0) & (pts[:, 0] < wf.X0 + wf.NX * wf.STEP) & (pts[:, 2] > wf.Z0) & (pts[:, 2] < wf.Z0 + wf.NZ * wf.STEP)
        lo, hi = pts[inside][:, [0, 2]].min(0), pts[inside][:, [0, 2]].max(0)
        self.box = box = Box.around(lo, hi)
        level = np.full((box.nz, box.nx), -np.inf)
        for m in meshes:
            _raster(np.ascontiguousarray(m.pos[m.ix]), level, box.x0, box.z0, box.step)
        self.terrain = box.crop(terrain).astype("f8")
        self.level = level
        self.wet = level > self.terrain + 0.005
        din = ndimage.distance_transform_edt(self.wet) * box.step
        self.din = np.where(self.wet, np.maximum(din - 0.5 * box.step, 0.0), 0.0)
        self.depth = np.where(np.isfinite(level), level - self.terrain, -9.0)

    def shore(self, x, z):
        d = self.box.sample(self.din, x, z)
        far = ~self.box.inside(x, z, 20.0)
        return np.where(far, 99.0, d)


# ---------------------------------------------------------------- 主河系势流


def solve_river(fd, state, other_levels, report):
    """0.5 m 格上解 ∇·(K∇φ) = 源，K = h^(5/3)；流速 = h^(2/3)·|∇φ|，方向 −∇φ。返回 (box, u, v, dom, depth)。"""
    box = fd.box.half()
    wet = block_mean(fd.wet[:box.nz * 2, :box.nx * 2].astype("f4")) >= 0.5
    depth = block_mean(np.clip(fd.depth[:box.nz * 2, :box.nx * 2], -1, 9))
    h = np.clip(depth, 0.08, 4.0)
    lab, _ = ndimage.label(wet)
    outlet = np.zeros_like(wet)
    outlet[0, :] = wet[0, :]  # 南边界（z = -410）出流
    keep = np.setdiff1d(np.unique(lab[outlet]), [0])
    dom = np.isin(lab, keep)
    unknown = dom & ~outlet
    index = -np.ones(wet.shape, np.int64)
    index[unknown] = np.arange(int(unknown.sum()))
    n = int(unknown.sum())
    K = h ** (5.0 / 3.0)
    rows, cols, vals = [], [], []
    diag = np.zeros(n)
    for dj, di in ((0, 1), (1, 0)):
        a = (slice(0, wet.shape[0] - dj), slice(0, wet.shape[1] - di))
        b = (slice(dj, None), slice(di, None))
        both = dom[a] & dom[b]
        c = 2 * K[a] * K[b] / (K[a] + K[b])
        ia, ib = index[a][both], index[b][both]
        cc = c[both]
        for p, q in ((ia, ib), (ib, ia)):
            ok = p >= 0
            np.add.at(diag, p[ok], cc[ok])
            ok2 = ok & (q >= 0)
            rows.append(p[ok2])
            cols.append(q[ok2])
            vals.append(-cc[ok2])
    A = sparse.coo_matrix((np.concatenate(vals + [diag]), (np.concatenate(rows + [np.arange(n)]), np.concatenate(cols + [np.arange(n)]))), shape=(n, n)).tocsr()
    src = np.zeros(wet.shape)
    X, Z = box.centers()
    inflow = {}
    for name, rect, flow in INLETS:
        m = box.rect(rect) & dom
        q = flow[state]
        src[m] += q * K[m] / K[m].sum()
        inflow[name] = dict(q=q, cells=int(m.sum()))
    for name, (px, pz), q in POINT_INLETS[state]:
        d = np.where(dom, (X - px) ** 2 + (Z - pz) ** 2, np.inf)
        j, i = np.unravel_index(np.argmin(d), d.shape)
        src[j, i] += q
        inflow[name] = dict(q=q, cell=[round(float(X[j, i]), 2), round(float(Z[j, i]), 2)], off=round(float(np.sqrt(d[j, i])), 2))
    phi = np.zeros(wet.shape)
    phi[unknown] = spsolve(A, src[unknown])
    # 梯度：两侧都在域内用中心差分，否则单侧，再不行为 0
    gx, gz = np.zeros_like(phi), np.zeros_like(phi)
    for g, axis in ((gx, 1), (gz, 0)):
        fwd = np.roll(phi, -1, axis) - phi
        bwd = phi - np.roll(phi, 1, axis)
        okf = dom & np.roll(dom, -1, axis)
        okb = dom & np.roll(dom, 1, axis)
        if axis == 1:
            okf[:, -1] = False
            okb[:, 0] = False
        else:
            okf[-1, :] = False
            okb[0, :] = False
        g[:] = np.where(okf & okb, 0.5 * (fwd + bwd), np.where(okf, fwd, np.where(okb, bwd, 0.0))) / box.step
    speed = h ** (2.0 / 3.0) * np.hypot(gx, gz)
    ux, uz = -gx, -gz
    norm = np.maximum(np.hypot(ux, uz), 1e-12)
    # 分段对齐目标流速：主流（水深 > 0.5 m）的 70 分位 = 目标
    scale = np.zeros(wet.shape)
    weight = np.zeros(wet.shape)
    zrep = {}
    owner = np.full(wet.shape, -1)
    for k, (name, r, _) in enumerate(ZONES):
        owner[(X >= r[0]) & (X <= r[2]) & (Z >= r[1]) & (Z <= r[3])] = k
    for k, (name, r, target) in enumerate(ZONES):
        m = dom & (owner == k)
        main = m & (depth > 0.5) & (speed > 0)
        if main.sum() < 20:
            main = m & (speed > 0)
        if not main.any():
            continue
        p70 = float(np.percentile(speed[main], 70))
        s = target[state] / max(p70, 1e-6)
        scale[m] = s
        weight[m] = 1.0
        zrep[name] = dict(cells=int(m.sum()), raw_p70=round(p70, 4), scale=round(s, 3), target=target[state])
    sig = 4.0 / box.step
    norm_w = np.maximum(ndimage.gaussian_filter(weight, sig), 1e-6)
    sm = ndimage.gaussian_filter(scale * weight, sig) / norm_w
    tgt = np.zeros(wet.shape)
    for k, (name, r, target) in enumerate(ZONES):
        tgt[dom & (owner == k)] = target[state]
    tgt = ndimage.gaussian_filter(tgt * weight, sig) / norm_w
    v = np.minimum(speed * sm, CAP[state] * tgt)
    for k, (name, r, target) in enumerate(ZONES):
        if name in EXACT_ZONES:
            z = dom & (owner == k)
            v[z] = np.minimum(v[z], target[state])
    # 流速横向抹匀（σ 5 m，只在水里做归一化卷积）：主流区同一断面基本同码，贴岸减速改在编码时按离岸档做；
    # 流向抹 σ 2 m，去掉贴着不规则岸线的抖动。相邻顶点多半同码，压缩后不占字节。
    d1 = dom.astype("f8")
    v = ndimage.gaussian_filter(v * d1, 5.0 / box.step) / np.maximum(ndimage.gaussian_filter(d1, 5.0 / box.step), 1e-6)
    v = np.clip(v, 0, SPEED_MAX * 0.96)
    v[~dom] = 0.0
    wdx = ndimage.gaussian_filter(ux / norm * d1, 2.0 / box.step)
    wdz = ndimage.gaussian_filter(uz / norm * d1, 2.0 / box.step)
    norm = np.maximum(np.hypot(wdx, wdz), 1e-9)
    ux, uz = wdx, wdz
    ux, uz = ux / norm * v, uz / norm * v
    report.update(inflow=inflow, zones=zrep, cells=int(dom.sum()), wetCells=int(wet.sum()),
                  speed=dict(p50=round(float(np.median(v[dom])), 3), p90=round(float(np.percentile(v[dom], 90)), 3), max=round(float(v.max()), 3)))
    return box, ux, uz, dom, wet, depth


def extend(values, valid):
    """无效格取最近有效格的值（岸下顶点取最近水格的流向，三角形插值不在水线处断开）。"""
    if valid.all():
        return values
    _, (jj, ii) = ndimage.distance_transform_edt(~valid, return_indices=True)
    return [v[jj, ii] for v in values]


# ---------------------------------------------------------------- 溪流中线


def densify(pts, step=0.5, rounds=3):
    p = np.asarray(pts, "f8")
    for _ in range(rounds):  # Chaikin 收角，拐点处流向连续
        q = np.empty((2 * len(p) - 2, 2))
        q[0::2] = 0.75 * p[:-1] + 0.25 * p[1:]
        q[1::2] = 0.25 * p[:-1] + 0.75 * p[1:]
        p = np.vstack([p[:1], q, p[-1:]])
    seg = np.linalg.norm(np.diff(p, axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])
    t = np.arange(0, s[-1], step)
    line = np.stack([np.interp(t, s, p[:, 0]), np.interp(t, s, p[:, 1])], 1)
    tan = np.gradient(line, axis=0)
    tan /= np.linalg.norm(tan, axis=1, keepdims=True)
    return line, tan, t


def creek_frame(cfg, x, z):
    """离中线最近点的切向、横向距离和里程。"""
    from scipy.spatial import cKDTree

    line, tan, s = densify(cfg["pts"])
    d, k = cKDTree(line).query(np.stack([x, z], -1))
    return tan[k], d, s[k]


def creek_flow(name, state, fd, report):
    """溪流在自己 0.25 m 格上的流场：中线取向，流速按水面坡度（跌水快、潭里慢）；贴岸减速在编码时按离岸档做。"""
    cfg = CREEK[name]
    box = fd.box
    X, Z = box.centers()
    tan, d, s = creek_frame(cfg, X.ravel(), Z.ravel())
    tan = tan.reshape(X.shape + (2,))
    d, s = d.reshape(X.shape), s.reshape(X.shape)
    lv = np.where(fd.wet, fd.level, np.nan)
    # 沿里程的水面坡度：按 1 m 里程分桶取水位中位数，再差分平滑
    bins = np.floor(s[fd.wet]).astype(int)
    nb = int(s.max()) + 2
    med = np.full(nb, np.nan)
    order = np.argsort(bins)
    vals, starts = np.unique(bins[order], return_index=True)
    lvw = lv[fd.wet][order]
    for b_, a_, e_ in zip(vals, starts, list(starts[1:]) + [len(order)]):
        med[b_] = np.median(lvw[a_:e_])
    ok = np.isfinite(med)
    idx = np.arange(nb)
    med = np.interp(idx, idx[ok], med[ok]) if ok.any() else np.zeros(nb)
    med = ndimage.gaussian_filter1d(med, 2.0)
    slope = np.clip(-np.gradient(med), 0, 1.0)
    slope = ndimage.maximum_filter1d(ndimage.gaussian_filter1d(slope, 1.5), 3)
    ref = float(np.median(slope[ok])) if ok.any() else 0.02
    sl = slope[np.clip(s.astype(int), 0, nb - 1)]
    factor = np.clip(np.sqrt(np.maximum(sl, 1e-4) / max(ref, 1e-3)), 0.45, 2.4)
    # 横向不再减速：贴岸减速在编码时按离岸档统一做（溪窄，几乎整条都在岸带里）
    v = np.clip(cfg["v"][state] * factor, 0, cfg["vmax"])
    v[~fd.wet] = 0
    ux, uz = tan[..., 0] * v, tan[..., 1] * v
    casc = cfg["white"] * smooth(cfg["cascade"][0], cfg["cascade"][1], sl) * fd.wet
    report.update(slopeRef=round(ref, 4), speed=dict(p50=round(float(np.median(v[fd.wet])), 3), p90=round(float(np.percentile(v[fd.wet], 90)), 3), max=round(float(v.max()), 3)))
    return ux, uz, casc


# ---------------------------------------------------------------- 白水


def smear(seed, ux, uz, step, length, iters=None):
    """沿流向往下游拖尾：W = max(seed, decay·W(x − dir·Δ))。静水处不拖。"""
    sp = np.hypot(ux, uz)
    dx = np.where(sp > 1e-6, ux / np.maximum(sp, 1e-6), 0.0)
    dz = np.where(sp > 1e-6, uz / np.maximum(sp, 1e-6), 0.0)
    move = smooth(0.03, 0.25, sp)
    decay = np.exp(-step / max(length, 0.1)) * move
    jj, ii = np.mgrid[0:seed.shape[0], 0:seed.shape[1]].astype("f8")
    coords = [jj - dz, ii - dx]  # 每步退一格
    w = seed.copy()
    for _ in range(iters or int(3 * length / step) + 2):
        back = ndimage.map_coordinates(w, coords, order=1, mode="constant")
        w = np.maximum(seed, decay * back)
    return w


def scene_geometry(b, rows, boxes, water_uids, mats_vale):
    """非水、非地形的网格三角形（世界坐标），只取落在给定格范围内的。按状态分：static / calm / peak。"""
    from moonwatch_art3 import read_mesh

    shared, res = b.files[streams.SHARED], b.files[streams.RESOURCE]
    out = []
    for r in rows:
        p = r["path"]
        if not p.startswith("MoonwatchWorld/") or "/Navigation/" in p or "/Movers/" in p:
            continue
        if not r.get("active", True) or not r.get("enabled", True):
            continue
        if "/States/" in p and "/flood/" not in p:
            continue
        if "/States/flood/" in p:
            continue  # flood 下只有水面和泄洪白水片（另算）
        if r["mesh"] in water_uids or p.startswith("MoonwatchWorld/Visual/VIS_CORE_ground/"):
            continue
        if r["mats"] and r["mats"][0] in mats_vale:
            continue
        obj = shared.objects.get(r["mesh"])
        if obj is None or obj.type.name != "Mesh":
            continue
        aabb = obj.read_typetree()["m_LocalAABB"]
        c, e = aabb["m_Center"], aabb["m_Extent"]
        lo = np.array([c["x"] - e["x"], c["y"] - e["y"], c["z"] - e["z"]])
        hi = np.array([c["x"] + e["x"], c["y"] + e["y"], c["z"] + e["z"]])
        hit = [k for k, (bx, ylo, yhi) in boxes.items()
               if hi[0] >= bx.x0 and lo[0] <= bx.x0 + bx.nx * bx.step and hi[2] >= bx.z0 and lo[2] <= bx.z0 + bx.nz * bx.step
               and hi[1] >= ylo and lo[1] <= yhi]
        if not hit:
            continue
        t, v, ix = read_mesh(obj, res)
        tri = v["pos"].astype("f8")[ix.astype(np.int64)]
        ylo = min(boxes[k][1] for k in hit)
        yhi = max(boxes[k][2] for k in hit)
        keep = (tri[:, :, 1].max(1) >= ylo) & (tri[:, :, 1].min(1) <= yhi)
        if keep.any():
            out.append((hit, np.ascontiguousarray(tri[keep])))
    return out


def obstacle_seeds(fd, geo, key, box, din_min, size_max):
    """水线落在水里（离岸 ≥ din_min）、个头不大（≤ size_max m）的东西，加水中的小孤岛。返回 0.25 m 或 0.5 m 格上的 0/1。"""
    mark = np.zeros((fd.box.nz, fd.box.nx), np.int32)
    lv = np.where(fd.wet, fd.level, np.nan)
    for hit, tri in geo:
        if key in hit:
            _cross(tri, lv, mark, fd.box.x0, fd.box.z0, fd.box.step)
    cand = (mark > 0) & fd.wet & (fd.din >= din_min)
    # 水中孤岛（地形高出水面的小块）
    dry = ~fd.wet & np.isfinite(fd.level)
    lab, n = ndimage.label(dry)
    isles = 0
    for k, sl in enumerate(ndimage.find_objects(lab), 1):
        if sl is None or (sl[0].stop - sl[0].start) * (sl[1].stop - sl[1].start) * fd.box.step ** 2 > 60.0:
            continue
        sl2 = tuple(slice(max(a.start - 1, 0), a.stop + 1) for a in sl)
        comp = lab[sl2] == k
        ring = ndimage.binary_dilation(comp) & ~comp
        if comp.sum() * fd.box.step ** 2 <= 40.0 and fd.wet[sl2][ring].all() and comp.shape == ring.shape:
            cand[sl2] |= ring & (fd.din[sl2] >= 0.0)
            isles += 1
    lab, n = ndimage.label(ndimage.binary_dilation(cand, iterations=1), structure=np.ones((3, 3)))
    keep = np.zeros(n + 1, bool)
    for k, sl in enumerate(ndimage.find_objects(lab), 1):
        if sl is None:
            continue
        diag = np.hypot(sl[0].stop - sl[0].start, sl[1].stop - sl[1].start) * fd.box.step
        keep[k] = diag <= size_max
    seeds = keep[lab] & cand
    if box.step != fd.box.step:
        seeds = block_mean(seeds[:box.nz * 2, :box.nx * 2].astype("f4")) > 0
    return seeds.astype("f8"), int(n), int(keep.sum())


def top_surface(fd, geo, key):
    top = np.full((fd.box.nz, fd.box.nx), -np.inf)
    for hit, tri in geo:
        if key in hit:
            _raster(tri, top, fd.box.x0, fd.box.z0, fd.box.step)
    return top


def drop_points(meshes, box):
    """跌水面（水网格里朝向接近水平的三角）的格位。"""
    seed = np.zeros((box.nz, box.nx))
    for m in meshes:
        tri = m.pos[m.ix]
        nrm = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        ny = np.abs(nrm[:, 1]) / np.maximum(np.linalg.norm(nrm, axis=1), 1e-12)
        steep = ny < 0.5
        if not steep.any():
            continue
        pts = tri[steep].reshape(-1, 3)
        ok = box.inside(pts[:, 0], pts[:, 2])
        j, i = box.cell(pts[ok, 0], pts[ok, 2])
        seed[j, i] = 1.0
    return seed


# ---------------------------------------------------------------- 河床色


class Bed:
    """浅水掺的河床色（线性）：坝区取 DEM 地面顶点色，外区取 vale 地形贴图，都取不到用 BED_DEFAULT。"""

    def __init__(self, b, rows, boxes):
        from moonwatch_art3 import read_mesh

        shared, res = b.files[streams.SHARED], b.files[streams.RESOURCE]
        self.shared = shared
        self.dem = []
        ground = [r for r in rows if r["path"].startswith("MoonwatchWorld/Visual/VIS_CORE_ground/") and r["mats"] in (["Vertex_One"], ["Vertex_Two"])]
        for box in boxes:
            hb = box.half()
            img = np.zeros((hb.nz, hb.nx, 3))
            zbuf = np.full((hb.nz, hb.nx), -1e9)
            for r in ground:
                obj = shared.objects[r["mesh"]]
                t, v, ix = read_mesh(obj, res)
                pos = v["pos"].astype("f8")
                if pos[:, 0].max() < hb.x0 or pos[:, 0].min() > hb.x0 + hb.nx * hb.step or pos[:, 2].max() < hb.z0 or pos[:, 2].min() > hb.z0 + hb.nz * hb.step:
                    continue
                ix = ix.astype(np.int64)
                col = v["color"][:, :3] / 255.0
                _draw(np.ascontiguousarray(pos[ix]), np.ascontiguousarray(col[ix]), img, zbuf, hb.x0, hb.z0, hb.step)
            self.dem.append((hb, img, zbuf > -1e8))
        self.tiles = {}
        for obj in shared.objects.values():
            if obj.type.name == "Texture2D":
                m = re.fullmatch(r"vale_(\d)_(\d)", obj.peek_name())
                if m:
                    self.tiles[(int(m.group(1)), int(m.group(2)))] = obj
        self.cache = {}

    def tile(self, key):
        if key not in self.cache:
            from PIL import Image

            img = self.tiles[key].read().image.convert("RGB")
            small = np.asarray(img.resize((512, 512), Image.Resampling.BOX))[::-1].astype("f8")
            used = np.asarray(img)[::-1].astype(int).sum(axis=2) > 6
            used = used.reshape(512, 4, 512, 4).all(axis=(1, 3))
            self.cache[key] = ((small / 255.0) ** 2.2, used)
        return self.cache[key]

    def sample(self, x, z):
        out = np.tile(BED_DEFAULT, (len(x), 1))
        done = np.zeros(len(x), bool)
        for hb, img, ok in self.dem:
            sel = ~done & hb.inside(x, z)
            if not sel.any():
                continue
            j, i = hb.cell(x[sel], z[sel])
            good = ok[j, i]
            idx = np.flatnonzero(sel)[good]
            out[idx] = img[j[good], i[good]]
            done[idx] = True
        for (ti, tj) in sorted(self.tiles):
            ox, oz = -249 + 192 * ti, -411 + 192 * tj
            sel = ~done & (x >= ox) & (x < ox + 194) & (z >= oz) & (z < oz + 194)
            if not sel.any():
                continue
            img, used = self.tile((ti, tj))
            u = np.clip(((x[sel] - ox) / 194 * 512).astype(int), 0, 511)
            q = np.clip(((z[sel] - oz) / 194 * 512).astype(int), 0, 511)
            good = used[q, u]
            idx = np.flatnonzero(sel)[good]
            out[idx] = img[q[good], u[good]]
            done[idx] = True
        return out, done


# ---------------------------------------------------------------- 边界平滑


def boundary_smoothing(meshes, terrain_box, terrain, report, regions=SMOOTH_REGIONS):
    """露出地面的锯齿边界：沿边界环做 Taubin 平滑，限 SMOOTH_MAX，翻面检查（翻了就减半重试，6 次不行还原）。
    分块接缝（与同层其他水网格重合的点）、岸下的点、非流形点、跌水竖面上的点都钉住，所以岸下不会露缝。"""
    owners = defaultdict(set)  # (层, 量化坐标) -> 网格
    for m in meshes:
        layer = "static" if m.static else m.state
        for k in set(map(tuple, np.round(m.pos0 * [1000, 100, 1000]).astype(np.int64).tolist())):
            owners[(layer, k)].add(m.uid)
    total = dict(meshes=0, movable=0, moved=0, reverted=0, maxShift=0.0,
                 regions=[n for n, _ in regions] if regions is not None else "all")
    for m in meshes:
        pos = m.pos0
        key = np.round(pos * [1000, 100, 1000]).astype(np.int64)
        _, weld, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        inv = inv.ravel()
        tri = inv[m.ix]
        e = np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]])
        third = np.concatenate([tri[:, 2], tri[:, 0], tri[:, 1]])
        es = np.sort(e, 1)
        uniq, first, cnt = np.unique(es, axis=0, return_index=True, return_counts=True)
        bmask = cnt == 1
        bedges = uniq[bmask]
        if not len(bedges):
            continue
        nw = len(weld)
        wpos = pos[weld]
        deg = np.bincount(bedges.ravel(), minlength=nw)
        nonman = np.zeros(nw, bool)
        nonman[uniq[cnt > 2].ravel()] = True
        # 外法线：边中点指离第三点
        c3 = third[first[bmask]]
        a, bb = wpos[bedges[:, 0]][:, [0, 2]], wpos[bedges[:, 1]][:, [0, 2]]
        t = bb - a
        nrm = np.stack([-t[:, 1], t[:, 0]], 1)
        nrm /= np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-9)
        inward = wpos[c3][:, [0, 2]] - 0.5 * (a + bb)
        nrm *= np.where((nrm * inward).sum(1) > 0, -1.0, 1.0)[:, None]
        vn = np.zeros((nw, 2))
        np.add.at(vn, bedges[:, 0], nrm)
        np.add.at(vn, bedges[:, 1], nrm)
        vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-9)
        # 接缝：同层（或静态层）别的网格有同一点
        layer = "static" if m.static else m.state
        bverts = np.flatnonzero(deg > 0)
        seam = np.zeros(nw, bool)
        for v_, k in zip(bverts, map(tuple, key[weld[bverts]].tolist())):
            if owners[(layer, k)] - {m.uid} or (layer != "static" and owners.get(("static", k))):
                seam[v_] = True
        x, y, z = wpos[:, 0], wpos[:, 1], wpos[:, 2]
        # 跌水竖面上的点钉住（只动 XZ 会把竖面拉斜）
        tp = wpos[tri]
        tn = np.cross(tp[:, 1] - tp[:, 0], tp[:, 2] - tp[:, 0])
        steep = np.abs(tn[:, 1]) < 0.5 * np.maximum(np.linalg.norm(tn, axis=1), 1e-12)
        onsteep = np.zeros(nw, bool)
        onsteep[tri[steep].ravel()] = True
        ter = terrain_box.sample(terrain, x, z)
        ingrid = terrain_box.inside(x, z, -0.5)
        exposed = (y > ter + 0.02) & ingrid
        movable = (deg == 2) & ~seam & ~nonman & exposed & ~onsteep
        if regions is not None:
            inreg = np.zeros(nw, bool)
            for _, r in regions:
                inreg |= (x >= r[0]) & (x <= r[2]) & (z >= r[1]) & (z <= r[3])
            movable &= inreg
        if not movable.any():
            continue
        total["meshes"] += 1
        total["movable"] += int(movable.sum())
        nb = [[] for _ in range(nw)]
        for p, q in bedges:
            nb[p].append(q)
            nb[q].append(p)
        mv = np.flatnonzero(movable)
        n1 = np.array([nb[k][0] for k in mv])
        n2 = np.array([nb[k][1] for k in mv])
        p = wpos[:, [0, 2]].copy()
        for _ in range(SMOOTH_ITER):
            for lam in (0.5, -0.53):
                p[mv] += lam * (0.5 * (p[n1] + p[n2]) - p[mv])
        d = p[mv] - wpos[mv][:, [0, 2]]
        ln = np.linalg.norm(d, axis=1)
        d *= np.minimum(1.0, SMOOTH_MAX / np.maximum(ln, 1e-9))[:, None]
        shift = np.zeros((nw, 2))
        shift[mv] = d
        # 翻面 / 压扁检查：涉及的三角形 XZ 有向面积同号且不小于原来的 25%
        def area(q):
            return (q[tri[:, 1], 0] - q[tri[:, 0], 0]) * (q[tri[:, 2], 1] - q[tri[:, 0], 1]) - (q[tri[:, 1], 1] - q[tri[:, 0], 1]) * (q[tri[:, 2], 0] - q[tri[:, 0], 0])
        base = wpos[:, [0, 2]]
        a0 = area(base)
        for _ in range(6):
            a1 = area(base + shift)
            bad = (np.sign(a1) != np.sign(a0)) | (np.abs(a1) < 0.25 * np.abs(a0))
            bad &= np.abs(a0) > 1e-9
            if not bad.any():
                break
            vb = np.unique(tri[bad].ravel())
            shift[vb] *= 0.5
        a1 = area(base + shift)
        bad = ((np.sign(a1) != np.sign(a0)) | (np.abs(a1) < 0.25 * np.abs(a0))) & (np.abs(a0) > 1e-9)
        if bad.any():
            vb = np.unique(tri[bad].ravel())
            total["reverted"] += int((np.linalg.norm(shift[vb], axis=1) > 0).sum())
            shift[vb] = 0
        moved = np.linalg.norm(shift, axis=1) > 1e-4
        total["moved"] += int(moved.sum())
        total["maxShift"] = max(total["maxShift"], float(np.linalg.norm(shift, axis=1).max()))
        m.pos[:, 0] = pos[:, 0] + shift[inv, 0]
        m.pos[:, 2] = pos[:, 2] + shift[inv, 1]
        m.moved = np.flatnonzero(moved[inv])
    total["maxShift"] = round(total["maxShift"], 3)
    report["smoothing"] = total


# ---------------------------------------------------------------- 编码


def encode(fx, fz, shore_dist, white):
    speed = np.hypot(fx, fz)
    angle = np.mod(np.arctan2(fz, fx), 2 * np.pi)
    direction = np.mod(np.rint(angle / (2 * np.pi) * 64), 64)
    spd = np.clip(np.rint(31 * np.sqrt(np.clip(speed / SPEED_MAX, 0, 1))), 0, 31)
    direction = np.where(spd > 0, direction, 0)
    shore = np.rint(63 * np.clip(1 - np.asarray(shore_dist) / SHORE_RANGE, 0, 1))
    wcode = np.clip(np.rint(31 * np.asarray(white)), 0, 31)
    return np.stack([direction * 32 + spd, shore * 32 + wcode], -1)


# 量化档（字节预算，实测见 water-research.md「烘焙实现」）：
# - 离岸码只取 0 / 48 / 63 三档：着色器岸沫只用到 shore ≥ 0.43（edge 0.78–0.93、lap 0.43–0.71，_WaterFoam.y = 0.22），
#   顶点之间线性插值，所以离岸 1.2 m（shore < 0.6）以外一律 0，0.36 m 以内为 63，中间 48；
# - 流向、流速用满编码的 64 × 32 档；岸带里按离岸档减速（贴岸慢）；
# - 白水 32 档（< 0.15 归零）。
# 2026-12-16 实机：初版为省字节把流向压到 16 档（22.5°）、流速 10 档、白水 4 档，包只多 14 KB，但相邻顶点流向一跳 22.5°，
# 漂流花纹按「流速 × 周期」整段平移，跳档处被剪成一道道阶梯状锯齿（尾水洪峰、渡口最明显）。满档估算 +196 KB，换回满档。
SHORE_LEVELS = np.array([0, 48, 63])
SHORE_CUT = 0.6
BANK_SLOW = np.array([1.0, 0.7, 0.45])
# 溪（林间溪、西溪）只有 3 m 宽，过半顶点就在水线上：贴岸减速按大河那样做，整条溪都被拖慢一半，所以只略减。
BANK_SLOW_CREEK = np.array([1.0, 0.9, 0.8])
SPEED_LEVELS = np.arange(32)
WHITE_LEVELS = np.arange(32)
DIRECTIONS = 64


def shore_level(shore_dist):
    s = np.clip(1 - np.asarray(shore_dist) / SHORE_RANGE, 0, 1) * 63
    k = np.argmin(np.abs(s[:, None] - SHORE_LEVELS[None]), 1)
    return np.where(s < SHORE_CUT * 63, 0, np.maximum(k, 1))


def quantize(fx, fz, shore_dist, white, bank=None):
    """按档编码，见上。返回 (uv, 离岸档)。"""
    k = shore_level(shore_dist)
    speed = np.hypot(fx, fz) * (BANK_SLOW if bank is None else bank)[k]
    spd = np.clip(31 * np.sqrt(np.clip(speed / SPEED_MAX, 0, 1)), 0, 31)
    spd = SPEED_LEVELS[np.argmin(np.abs(spd[:, None] - SPEED_LEVELS[None]), 1)]
    angle = np.mod(np.arctan2(fz, fx), 2 * np.pi)
    direction = np.mod(np.rint(angle / (2 * np.pi) * DIRECTIONS) * (64 // DIRECTIONS), 64)
    direction = np.where(spd > 0, direction, 0)
    w = np.asarray(white) * 31
    wcode = WHITE_LEVELS[np.argmin(np.abs(w[:, None] - WHITE_LEVELS[None]), 1)]
    wcode = np.where(w < 0.15 * 31, 0, np.maximum(wcode, WHITE_LEVELS[1]))
    return np.stack([direction * 32 + spd, SHORE_LEVELS[k] * 32 + wcode], -1), k


def decode(uv):
    code = np.clip(np.rint(np.asarray(uv, "f8")), 0, 2047)
    high = np.floor(code / 32)
    low = code - high * 32
    speed = (low[..., 0] / 31) ** 2 * SPEED_MAX
    angle = high[..., 0] * (2 * np.pi / 64)
    return np.cos(angle) * speed, np.sin(angle) * speed, high[..., 1] / 63, low[..., 1] / 31


# ---------------------------------------------------------------- 主流程


def bake(b, rows=None, verbose=True):
    """算出每个水网格的新颜色、uv0 与位置。返回 (meshes, report, debug)。"""
    log = print if verbose else (lambda *a, **k: None)
    rows = rows or pickle.loads(SCENEMAP.read_bytes())
    f = wf.build(b, TOUR2)
    terrain = f["terrain"]
    tbox = Box(0, 0, wf.NX, wf.NZ, wf.STEP)
    meshes = load_meshes(b)
    report = {"meshes": len(meshes), "bodies": {}, "fields": {}}
    log("water meshes", len(meshes), flush=True)

    mode = os.environ.get("MOONWATCH_WATER_SMOOTH", "focus")
    assert mode in ("focus", "all", "off"), mode
    if mode != "off":
        boundary_smoothing(meshes, tbox, terrain, report, SMOOTH_REGIONS if mode == "focus" else None)
    else:
        report["smoothing"] = "off"
    log("smoothing", report["smoothing"], flush=True)

    fields = {}
    for group in ("river", "forest", "west", "res", "pond"):
        for state in ("calm", "peak"):
            ms = members(meshes, group, state)
            if group in ("west", "res", "pond") and state == "peak":
                fields[(group, state)] = fields[(group, "calm")]
                continue
            fields[(group, state)] = Field(group, state, ms, terrain)
            fd = fields[(group, state)]
            report["fields"][f"{group}/{state}"] = dict(box=[round(fd.box.x0, 2), round(fd.box.z0, 2), fd.box.nx, fd.box.nz],
                                                       wetCells=int(fd.wet.sum()), meshes=len(ms))
    # 与 waterfield 的常水 / 洪峰露水比对（各组并集应与它一致，鱼塘、库区远景在格外的除外）
    for state, name in (("calm", "calm_wet"), ("peak", "peak_wet")):
        union = np.zeros((wf.NZ, wf.NX), bool)
        for group in ("river", "forest", "west", "res", "pond"):
            fd = fields[(group, state)]
            sl = (slice(fd.box.j0, fd.box.j0 + fd.box.nz), slice(fd.box.i0, fd.box.i0 + fd.box.nx))
            union[sl] |= fd.wet
        diff = int((union != f[name]).sum())
        report["fields"][f"waterfield_{state}_mismatch"] = diff
    log("fields", {k: v.get("wetCells") for k, v in report["fields"].items() if isinstance(v, dict)}, flush=True)

    # 场景几何（墩桩、淹没桥面）
    water_uids = {m.uid for m in meshes}
    mats_vale = set()
    shared = b.files[streams.SHARED]
    for o in shared.objects.values():
        if o.type.name == "Material":
            t = o.read_typetree()
            tex = [v["m_Texture"]["m_PathID"] for k, v in t["m_SavedProperties"]["m_TexEnvs"] if k == "_BaseMap"]
            if tex and tex[0] and re.fullmatch(r"vale_\d_\d", shared.objects[tex[0]].peek_name()):
                mats_vale.add(t["m_Name"])
    flowing = {k: fd for k, fd in fields.items() if k[0] in ("river", "forest", "west")}
    gboxes = {}
    for (g, s), fd in flowing.items():
        lv = fd.level[np.isfinite(fd.level)]
        gboxes[f"{g}/{s}"] = (fd.box, float(lv.min()) - 0.5, float(lv.max()) + 0.5)
    geo = scene_geometry(b, rows, gboxes, water_uids, mats_vale)
    log("scene geometry", len(geo), sum(len(t) for _, t in geo), flush=True)

    debug = {}
    grids = {}
    for state in ("calm", "peak"):
        # 主河系
        fd = fields[("river", state)]
        rep = {}
        box, ux, uz, dom, wet05, depth05 = solve_river(fd, state, None, rep)
        sp = np.hypot(ux, uz)
        seeds = []
        # 1) 渠口
        for rect, amount, length in OUTLET_WHITE:
            if amount[state] > 0:
                s = box.rect(rect) & dom
                seeds.append(smear(s * amount[state], ux, uz, box.step, length[state]))
        # 2) 跌水面脚下 + 高水面落到本水面
        drop = drop_points(members(meshes, "river", state), box)
        drop = ndimage.binary_dilation(drop > 0, iterations=2) & dom
        above = np.zeros(dom.shape, bool)
        for g in ("west", "forest"):
            hb = box
            lvl = np.full((hb.nz, hb.nx), -np.inf)
            for m in members(meshes, g, state):
                _raster(np.ascontiguousarray(m.pos[m.ix]), lvl, hb.x0, hb.z0, hb.step)
            ter = block_mean(fd.terrain[:hb.nz * 2, :hb.nx * 2])
            rl = block_mean(np.where(np.isfinite(fd.level), fd.level, -50)[:hb.nz * 2, :hb.nx * 2])
            sheet = (lvl > ter + 0.005) & (lvl > rl + 0.3)
            near = ndimage.maximum_filter(np.where(sheet, lvl, -np.inf), size=7)
            # 只在高水面紧挨着、而且确实比本格河面高 0.3 m 以上的河格起白（林间溪接进外河那条缝两边同高，不算跌水）
            above |= dom & ~sheet & (near > rl + 0.3)
        plunge = above | drop
        pa = 0.75 if state == "calm" else 1.0
        seeds.append(smear(plunge * pa, ux, uz, box.step, 5.0))
        # 2b) 渡口
        for rect, amount, length in FERRY_WHITE:
            if amount[state] > 0:
                s = box.rect(rect) & dom
                seeds.append(smear(s * amount[state], ux, uz, box.step, length))
        # 3) 墩桩石块尾流
        obs, ncand, nkeep = obstacle_seeds(fd, geo, f"river/{state}", box, 1.0, 8.0)
        obs = obs * dom
        strength = 0.75 * smooth(0.25, 1.2, sp)
        bow = ndimage.binary_dilation(obs > 0, iterations=1) * 0.6 * strength
        wake = smear(np.maximum(obs * strength, bow), ux, uz, box.step, 3.5)
        seeds.append(ndimage.gaussian_filter(wake, 0.35 / box.step))
        # 4) 淹没的桥面、平台：非水几何顶面在水面下 0.4 m 以内；下游边最白
        top = top_surface(fd, geo, f"river/{state}")
        lvl = np.where(np.isfinite(fd.level), fd.level, -50)
        shoal025 = fd.wet & (top > lvl - 0.4) & (top < lvl) & (top > fd.terrain + 0.3)
        shoal = (block_mean(shoal025[:box.nz * 2, :box.nx * 2].astype("f4")) >= 0.5) & dom
        if shoal.any():
            jj, ii = np.mgrid[0:dom.shape[0], 0:dom.shape[1]].astype("f8")
            nrm = np.maximum(sp, 1e-6)
            ahead = ndimage.map_coordinates(shoal.astype("f8"), [jj + uz / nrm * 1.5, ii + ux / nrm * 1.5], order=0, mode="nearest") < 0.5
            edge = shoal & ahead & (sp > 0.3)
            seeds.append(np.maximum(shoal * 0.35 * smooth(0.3, 1.5, sp), smear(edge * 1.0, ux, uz, box.step, 4.0)))
        # 5) 浅滩急流
        if state == "calm":
            bar = 0.45 * smooth(0.55, 0.15, depth05) * smooth(0.45, 1.1, sp)
        else:
            bar = 0.6 * smooth(2.75, 2.15, depth05) * smooth(1.6, 3.2, sp) + 0.35 * smooth(0.45, 0.15, depth05) * smooth(1.0, 2.0, sp)
        seeds.append(ndimage.gaussian_filter(bar * dom, 0.5 / box.step))
        white = np.clip(np.max(seeds, axis=0), 0, 1)
        white[~dom] = 0
        ux_e, uz_e, white_e = extend([ux, uz, white], wet05)
        # 孤立的小水洼（不连出口）保持静水
        still = wet05 & ~dom
        ux_e[still] = uz_e[still] = white_e[still] = 0
        rep.update(obstacles=dict(clusters=ncand, kept=nkeep, cells=int((obs > 0).sum())), shoalCells=int(shoal.sum()),
                   plungeCells=int(plunge.sum()), whiteCells=int((white > 0.1).sum()))
        report["fields"][f"river/{state}"].update(rep)
        grids[("river", state)] = (box, ux_e, uz_e, white_e)
        debug[("river", state)] = dict(box=box, ux=ux, uz=uz, dom=dom, white=white, obs=obs, plunge=plunge, shoal=shoal)
        log("river", state, rep["speed"], rep["zones"], flush=True)
        # 溪流
        for g in ("west", "forest"):
            if g == "west" and state == "peak":
                grids[(g, state)] = grids[(g, "calm")]
                continue
            fd2 = fields[(g, state)]
            rep2 = {}
            cux, cuz, casc = creek_flow(g, state, fd2, rep2)
            sp2 = np.hypot(cux, cuz)
            obs2, n2, k2 = obstacle_seeds(fd2, geo, f"{g}/{state}", fd2.box, 0.3, 3.0)
            # 汀步、石块：溪面顶点约 1 m 一个，石块只有 0.6 m 宽，迎水圈先放宽 0.5 m 再往下游拖，不然落不到顶点上
            obs2 = ndimage.maximum_filter(obs2, size=5)
            wake2 = smear(obs2 * 0.6 * smooth(0.2, 0.8, sp2), cux, cuz, fd2.box.step, 2.5)
            drop2 = ndimage.binary_dilation(drop_points(members(meshes, g, state), fd2.box) > 0, iterations=3) & fd2.wet
            stones = np.zeros_like(wake2)
            for rect, amount in CREEK_STONES.get(g, ()):
                stones = np.maximum(stones, fd2.box.rect(rect) * fd2.wet * amount[state])
            stones = smear(stones, cux, cuz, fd2.box.step, 3.0)
            white2 = np.clip(np.maximum.reduce([casc, ndimage.gaussian_filter(np.maximum(wake2, stones), 1.5),
                                                smear(drop2 * 0.8, cux, cuz, fd2.box.step, 2.5)]), 0, 1)
            white2[~fd2.wet] = 0
            ux2, uz2, wh2 = extend([cux, cuz, white2], fd2.wet)
            grids[(g, state)] = (fd2.box, ux2, uz2, wh2)
            rep2.update(obstacles=dict(clusters=n2, kept=k2), whiteCells=int((white2 > 0.1).sum()))
            report["fields"][f"{g}/{state}"].update(rep2)
            log(g, state, rep2, flush=True)

    # 河床色
    bed = Bed(b, rows, [fields[("river", "calm")].box])

    # 逐网格写值。字节预算：包是 LZ4HC 128 KB 分块压缩，顶点值越杂越贵。所以
    # ① 整面都埋在地形下的顶点（所在三角形全在地下）看不见，整片填同一个值（见下）；
    # ② 其余顶点按档量化（quantize 上方的说明）：流向 16 档、流速 10 档、离岸 3 档（1.2 m 外恒为 0）、白水 4 档；
    #    颜色只在浅水处变（深水同色），河床色按 8 m 格取一个；相邻顶点大多同值。
    bed_mean = {}
    for m in meshes:
        x, y, z = m.pos[:, 0], m.pos[:, 1], m.pos[:, 2]
        state = m.state
        fd = fields[(m.group, state)]
        ter = tbox.sample(terrain, x, z)
        ingrid = tbox.inside(x, z, -0.5)
        depth = np.where(ingrid, y - ter, 9.0)
        under = ingrid & (depth < -0.08)
        visible = np.zeros(m.n, bool)
        visible[m.ix[~under[m.ix].all(1)].ravel()] = True
        visible[m.moved] = True
        shore = fd.shore(x, z)
        if m.group in ("river", "forest", "west"):
            box, gx, gz, gw = grids[(m.group, state)]
            inb = box.inside(x, z, 2.0)
            fx, fz, white = box.sample(gx, x, z), box.sample(gz, x, z), box.sample(gw, x, z)
            if m.body == "outer_far":
                # 出图远景：沿用出口处的流向和流速
                X, Z = box.centers()
                exitrow = (Z < box.z0 + 6) & (np.hypot(gx, gz) > 0)
                fx[:] = np.median(gx[exitrow])
                fz[:] = np.median(gz[exitrow])
                white[:] = 0
            else:
                fx, fz, white = np.where(inb, fx, 0), np.where(inb, fz, 0), np.where(inb, white, 0)
        elif m.group == "res":
            d = np.tile(RES_DRIFT, (m.n, 1))
            for (sx, sz), k in RES_SINKS:
                vx, vz = sx - x, sz - z
                r = np.hypot(vx, vz)
                d += (k / (r + 2.0) / np.maximum(r, 1e-6))[:, None] * np.stack([vx, vz], 1)
            sp = np.hypot(d[:, 0], d[:, 1])
            d *= np.minimum(1.0, RES_VMAX / np.maximum(sp, 1e-9))[:, None]
            d[sp < RES_STILL] = RES_DRIFT  # 远离进水口的库面统一一个慢漂码（向坝 0.02 m/s），整片同值不占字节
            fx, fz, white = d[:, 0], d[:, 1], np.zeros(m.n)
        else:  # 鱼塘
            fx = fz = white = np.zeros(m.n)
        white = np.clip(white, 0, 1)
        # 颜色：深水本色（尾水 z 0–14 从外河色渐到坝下色，按 3.5 m 一档）+ 浅水掺河床色（3 档）+ 洪峰淤色
        if m.body == "tail":
            fade = np.round(smooth(0, 14, z) * 4) / 4
            deep = OUTER + (INSIDE - OUTER) * fade[:, None]
        elif m.body == "west":
            deep = np.tile(INSIDE, (m.n, 1))
        else:
            deep = np.tile(OUTER, (m.n, 1))
        col = deep.copy()
        # 浅水掺河床色：按水深 3 档（0.1–1.6 m，原型口径）；浅滩（如坝下 z 30–42 急滩）整片同档，大片同值不占字节
        k = shore_level(shore)
        shallow = np.round((1 - smooth(0.1, 1.6, depth)) * 2) / 2
        need = (shallow > 0) & ingrid & visible
        if need.any():
            cx, cz = (np.floor(x[need] / 8) + 0.5) * 8, (np.floor(z[need] / 8) + 0.5) * 8
            bc, ok = bed.sample(cx, cz)
            key = (m.body, state)
            if key not in bed_mean:
                bed_mean[key] = np.median(bc[ok], axis=0) if ok.any() else BED_DEFAULT
            bc = np.where(ok[:, None], bc, bed_mean[key])
            bc = np.round(bc * 64) / 64
            mix = BED_MIX[state] * shallow[need]
            col[need] = col[need] + (bc - col[need]) * mix[:, None]
        if state == "peak" and not m.static:
            col = col + (SILT - col) * SILT_MIX[m.group]
        rgb = np.clip(np.rint(col * 255), 0, 255)
        uv, k = quantize(fx, fz, shore, white, BANK_SLOW_CREEK if m.group in ("forest", "west") else BANK_SLOW)
        # 整面埋在地下的顶点看不见：统一填成本网格岸边那一档的颜色 + 静水、离岸 63，整片同值（原尾水这里的颜色是逐点变的，
        # 统一后反而比原来好压）。
        bank = visible & (k == len(SHORE_LEVELS) - 1)
        pool = rgb[bank] if bank.any() else (rgb[visible] if visible.any() else m.rgb0.astype("f8"))
        vals, cnt = np.unique(pool, axis=0, return_counts=True)
        fill = vals[np.argmax(cnt)]
        m.rgb = np.where(visible[:, None], rgb, fill).astype("u1")
        m.uv = np.where(visible[:, None], uv, [0.0, 63.0 * 32])
        m.visible = visible
        m.fields = dict(fx=fx, fz=fz, speed=np.hypot(fx, fz), shore=shore, white=white, depth=depth)

    # 统计（解码后，只算看得见的顶点；埋在地下的那批是统一填值）
    for key in sorted({(m.body, "static" if m.static else m.state) for m in meshes}):
        ms = [m for m in meshes if (m.body, "static" if m.static else m.state) == key]
        vis = np.concatenate([m.visible for m in ms])
        if not vis.any():
            report["bodies"]["/".join(key)] = dict(meshes=len(ms), vertices=int(len(vis)), visible=0)
            continue
        uv = np.concatenate([m.uv for m in ms])[vis].astype("f2").astype("f8")
        fx, fz, sh, wh = decode(uv)
        sp = np.hypot(fx, fz)
        rgb = np.concatenate([m.rgb for m in ms])[vis]
        report["bodies"]["/".join(key)] = dict(
            meshes=len(ms), vertices=int(len(vis)),
            codes=dict(dir=int(len(np.unique(uv[:, 0] // 32))), uvx=int(len(np.unique(uv[:, 0]))), uvy=int(len(np.unique(uv[:, 1]))),
                       rgb=int(len(np.unique(rgb, axis=0)))),
            speed=dict(zip(("p10", "p50", "p90", "max"), np.round(np.percentile(sp, [10, 50, 90, 100]), 3).tolist())),
            still=round(float((sp < 0.02).mean()), 3),
            shore=dict(zip(("p50", "p90"), np.round(np.percentile(sh, [50, 90]), 3).tolist()), atLine=round(float((sh > 0.95).mean()), 3)),
            white=dict(any=round(float((wh > 0.05).mean()), 4), strong=round(float((wh > 0.5).mean()), 4), max=round(float(wh.max()), 3)),
            rgb=dict(mean=np.round(rgb.mean(0), 1).tolist(), min=rgb.min(0).tolist(), max=rgb.max(0).tolist()),
            moved=int(sum(len(m.moved) for m in ms)),
            changed=int(sum(int(((m.rgb != m.rgb0).any(1) | (m.uv != m.uv0).any(1)).sum()) for m in ms)),
            visible=int(sum(int(m.visible.sum()) for m in ms)))
    return meshes, report, debug


def make_hook(m):
    def hook(t, vertices, ix, remove):
        assert len(vertices) == m.n, (m.row["name"], len(vertices), m.n)
        assert np.allclose(vertices["pos"].astype("f8"), m.pos0, atol=1e-5), m.row["name"]
        assert len(ix) == len(m.ix)
        v = vertices.copy()
        v["color"][:, :3] = m.rgb
        uv = m.uv.astype(v.dtype["uv"].base)
        assert np.array_equal(uv.astype("f8"), m.uv), m.row["name"]  # 0..2047 的整数在半精度下精确
        v["uv"] = uv
        moved = getattr(m, "moved", None)
        if moved is not None and len(moved):
            v["pos"][moved, 0] = m.pos[moved, 0]
            v["pos"][moved, 2] = m.pos[moved, 2]
        assert np.array_equal(v["color"][:, 3], vertices["color"][:, 3])
        assert np.array_equal(v["normal"], vertices["normal"])
        return v

    return hook


def changed(m):
    """顶点值有没有变（颜色、uv0、位置）。没变的网格不挂钩子，免得重建时白白改写字节。"""
    return bool((m.rgb != m.rgb0).any() or (m.uv != m.uv0).any() or len(m.moved))


def _plain(x):
    """报告写进 changes.json：numpy 标量 / 数组转成普通类型。"""
    if isinstance(x, dict):
        return {str(k): _plain(v) for k, v in x.items()}
    if isinstance(x, (list, tuple)):
        return [_plain(v) for v in x]
    if isinstance(x, np.ndarray):
        return _plain(x.tolist())
    if isinstance(x, np.generic):
        return x.item()
    return x


def apply(b, edits, extra, replaced=None, scenemap=None, **_):
    meshes, report, _ = bake(b, scenemap)
    hooked = [m for m in meshes if changed(m)]
    vchanged = 0
    for m in hooked:
        edits[m.uid]  # 不删不加，也要走一遍重建，把新顶点写回
        extra[m.uid] = make_hook(m)
        diff = (m.rgb != m.rgb0).any(1) | (m.uv != m.uv0).any(1)
        diff[np.asarray(m.moved, "i8")] = True
        vchanged += int(diff.sum())
    report["hooked"] = len(hooked)
    report["verticesChanged"] = vchanged
    report["verticesMoved"] = int(sum(len(m.moved) for m in hooked))
    report["vertices"] = int(sum(m.n for m in meshes))
    return _plain(report)
