"""望月川硬化路面的网格：写出 ArtSource/Moonwatch/ground/roads.bytes 和 laid.npz。

地表页一米只有 10 个像素，画在页里的裂缝和标线到屏幕上是糊的。沥青路、水泥路、老街石板、景区砖步道、停车场和坝区场坪
改成贴着地面的一层薄网格（只有外观，没有碰撞，离地 1 厘米），用 tools/build_moonwatch_paving.py 画的高清图；
路缘石、标线、车位、井盖、落叶、积水也在这里摆。底下的地表页只画成路肩的土石，由 laid.npz 告诉它哪里铺了路。
路形取自 docs/design/moonwatch-dam/layout.js，高度取自出击包里的地面网格。游戏里由 Moonwatch/MoonwatchRoads.cs 铺上。

roads.bytes：'MWRD'、版本、块数；每块 = 材质号、顶点数、三角数、包围盒两角（6 个 float）、顶点（位置 3 个 float、法线 3 个 sbyte 补 0、
颜色 4 个 byte、贴图坐标 2 个 float）、下标（ushort）。
用法：python -X utf8 tools/build_moonwatch_roads.py [--preview 出图.png]    先要有 Build/mw-art4（moonwatch_art4.py scan）
"""
import argparse
import json
import pickle
import struct
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

import contourpy
import numba
import numpy as np
import shapely
from PIL import Image
from scipy import ndimage as nd
from shapely.geometry import LineString, MultiPolygon, Point, Polygon, box
from shapely.ops import unary_union

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import build_moonwatch_ground as ground  # noqa: E402

OUT = ROOT / "ArtSource/Moonwatch/ground"
WORK = ROOT / "Build/mw-art4"
EXPORT = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
TILE = 16.                                              # 路面图一张几米
LIFT, CLEAR = .010, .006                                # 只抬一厘米：老街的竹席、馆里的地面离地才两厘米，不能盖住；逐点核对至少高出地面 6 毫米
CHUNK = 72.                                             # 每块网格管多大一片，按块剔除

TAR, SLAB, STONE, BRICK, LINES, MARKS, WET = range(7)   # 材质号，与 Moonwatch/MoonwatchRoads.cs 一致
TARRED = ("w_county", "county_w", "county_e", "s_prov", "e_county", "e_county_s", "e_e2", "se_main", "plant_w", "tunnel_rd")
SLABBED = ("w_plant", "w_row", "w_kiln_yard", "w_gate", "w_dorm", "sw_station", "se_south_rd", "e_gate", "e_ring", "e_spine", "e_cross", "e_west", "e_east", "e_power")
PAVED = ("s_hebian", "s_dongjie", "s_dongback", "s_north_lane")
BRICKED = {"se_plaza": 10.1, "se_east": 5.3, "se_museum_lane": 5.7, "se_south": 5.8, "se_museum": 6.5, "se_gate": 3.6, "se_staff": 2.7}
LINED = ("w_county", "county_w", "county_e", "s_prov", "e_county", "e_county_s", "e_e2", "se_main")     # 有边线和中线的
# 景区各馆门口的砖台：x0, z0, x1, z1, 台阶在哪一边（+1 北、-1 南、2 西），原来画在地表页上的位置
PADS = ((319.8, -192.6, 326.2, -184.1, 1), (348.9, -188., 355.2, -184.1, 1), (340.0, -204.9, 343.6, -201.0, 2), (353.8, -232.2, 360.2, -227.0, 1),
        (390.1, -156.9, 395.9, -153.0, 2), (416.1, -237.2, 419.4, -234.7, 2), (403.8, -270.2, 410.2, -264.1, 1), (428.8, -269.1, 435.2, -264.1, 1))
MOON, PLAZA = (352.0, -190.4, 5.15), (44., -170., 34.)
# road_marks.png 里各样东西的格子：列、行（从上往下）、占几格
CELLS = {"moon": (0, 0, 2), "bronze": (2, 0, 1), "manhole": (3, 0, 1), "grate": (2, 1, 1), "oil": (3, 1, 1), "leaves": (0, 2, 1), "few": (1, 2, 1),
         "puddle": (2, 2, 1), "damp": (3, 2, 1), "slow": (0, 3, 1), "skid": (1, 3, 1), "stop": (2, 3, 1), "pool": (3, 3, 1)}
WHITE, YELLOW, RED, TEAL = (206, 193, 162), (201, 152, 66), (158, 62, 48), (58, 118, 116)


def linear(rgb):
    c = np.asarray(rgb, "f4") / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


# ---------------------------------------------------------------- 地面高度
@numba.njit(cache=True)
def raster(p, t, out, x0, z0, g):
    h, w = out.shape
    for k in range(t.shape[0]):
        a, b, c = p[t[k, 0]], p[t[k, 1]], p[t[k, 2]]
        det = (b[0] - a[0]) * (c[2] - a[2]) - (c[0] - a[0]) * (b[2] - a[2])
        if abs(det) < 1e-9:
            continue
        lo_i = max(0, int(np.floor((min(a[0], b[0], c[0]) - x0) / g)))
        hi_i = min(w - 1, int(np.ceil((max(a[0], b[0], c[0]) - x0) / g)))
        lo_j = max(0, int(np.floor((min(a[2], b[2], c[2]) - z0) / g)))
        hi_j = min(h - 1, int(np.ceil((max(a[2], b[2], c[2]) - z0) / g)))
        for j in range(lo_j, hi_j + 1):
            for i in range(lo_i, hi_i + 1):
                x, z = x0 + i * g - a[0], z0 + j * g - a[2]
                u = (x * (c[2] - a[2]) - (c[0] - a[0]) * z) / det
                v = ((b[0] - a[0]) * z - x * (b[2] - a[2])) / det
                if u >= -1e-4 and v >= -1e-4 and u + v <= 1.0001:
                    y = a[1] + u * (b[1] - a[1]) + v * (c[1] - a[1])
                    if y > out[j, i]:
                        out[j, i] = y


class Floor:
    """地面网格的真实高度，0.25 m 一格取顶面；坝区用地皮那份。"""

    def __init__(self):
        import moonwatch_art4 as art4
        pack = art4.Pack(WORK)
        self.y = np.full((ground.FH * 4 + 1, ground.FW * 4 + 1), -99., "f4")            # 连图外那圈
        for row in pack.rows:
            if not row["enabled"] or "_ground/" not in row["path"] or "/Visual/" not in row["path"]:
                continue
            m = pack.meshes[row["mesh"]]
            t = np.asarray(pack.t[m["t0"]:m["t1"]], "i8") - m["v0"]
            p = np.asarray(pack.v["pos"][m["v0"]:m["v1"]], "f4")
            up = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
            flat = np.abs(up[:, 1]) > .5 * np.linalg.norm(up, axis=1)
            raster(p, t[flat], self.y, ground.FX0, ground.FZ0, ground.G)
        hole = self.y < -50
        self.y = self.y[tuple(nd.distance_transform_edt(hole, return_distances=False, return_indices=True))]
        self.core = np.load(ground.CORE)["H"].astype("f4")

    def __call__(self, x, z):
        """地面本来的高度。坝区另有一层抬高 2.5 厘米的地皮，但它不写深度，画在它后头就压得住。"""
        x, z = np.asarray(x, "f8"), np.asarray(z, "f8")
        out = nd.map_coordinates(self.y, [(z - ground.FZ0) / ground.G, (x - ground.FX0) / ground.G], order=1, mode="nearest")
        inside = (x > 0) & (x < ground.CORE_W) & (z > 0) & (z < ground.CORE_D)
        core = nd.map_coordinates(self.core, [z * 2, x * 2], order=1, mode="nearest")
        return np.where(inside, core, out)


# ---------------------------------------------------------------- 路形
def catmull(points, pace=.5):
    p = np.asarray(points, "f8")
    q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for i in range(1, len(q) - 2):
        a, b, c, d = q[i - 1:i + 3]
        t = np.arange(max(2, int(np.hypot(*(c - b)) / pace)))[:, None]
        t = t / len(t)
        out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - 3 * c + d - a) * t ** 3))
    return np.vstack(out + [p[-1:]])


def even(path, pace=1.):
    """按弧长等距重取点。"""
    far = np.r_[0, np.cumsum(np.hypot(*np.diff(path, axis=0).T))]
    n = max(2, int(round(far[-1] / pace)) + 1)
    s = np.linspace(0, far[-1], n)
    return np.stack([np.interp(s, far, path[:, k]) for k in (0, 1)], -1), s


def snapped(path, mask, wide):
    """坝区的路按实际路面校正：原网格的路和设计折线差着三十公分。"""
    path, _ = even(path, .5)
    way = np.gradient(path, axis=0)
    way /= np.hypot(*way.T)[:, None] + 1e-9
    side = np.stack([-way[:, 1], way[:, 0]], -1)
    off = np.arange(-wide * .85, wide * .85 + .01, .25)
    at = path[:, None] + side[:, None] * off[None, :, None]
    seen = nd.map_coordinates(mask, [at[..., 1] * 2 - .5, at[..., 0] * 2 - .5], order=1, mode="nearest")
    shift = (seen * off).sum(1) / np.maximum(seen.sum(1), 1e-3) * (seen.sum(1) * .25 > wide * .6)
    shift = np.clip(nd.gaussian_filter1d(shift, 10, mode="nearest"), -.7, .7)
    return path + side * shift[:, None]


def load():
    plan = json.loads(subprocess.run(["node", "-e", (
        "const m=require('./docs/design/moonwatch-dam/layout.js');process.stdout.write(JSON.stringify("
        "{c:{...m.roadClasses,...m.outer.roadClasses},r:m.roads.concat(m.outer.roads)}))")], cwd=ROOT, capture_output=True, check=True).stdout)
    classes, _ = ground.core_classes()
    tarred = nd.gaussian_filter((classes["plant"] | classes["county"]).astype("f4"), .8)
    ways = {}
    for r in plan["r"]:
        points = [tuple(p[:2]) for p in r["pts"]]
        if r["id"] == "county_w":
            points = [(-4, 6)] + points[1:]
        path = np.asarray(points, "f8") if r["id"] == "e_ring" else catmull(points)
        wide = BRICKED.get(r["id"], plan["c"][r["cls"]]["w"])
        if r["id"] in ("county_w", "county_e", "plant_w", "tunnel_rd"):
            path = snapped(path, tarred, wide)
        ways[r["id"]] = (path, wide)
    # 县道、省道进坝区那一小截原来断着
    ways["w_county"] = (np.vstack([ways["w_county"][0], ways["county_w"][0][8:]]), 7.)
    ways["s_prov"] = (np.vstack([ways["s_prov"][0][:-1], [[66.1, 14.5]]]), 7.)
    del ways["county_w"]
    # 三条公路出了图还直直地往外走，铺到镜头看不见的地方
    for name, far in (("w_county", (-318, 33)), ("s_prov", (-6, -480)), ("e_county", (542, -31.2))):
        path, wide = ways[name]
        ways[name] = (np.vstack([[far], path]), wide)
    return ways, classes


# ---------------------------------------------------------------- 拼网格
BARY = np.array([(i, j, 6 - i - j) for i in range(7) for j in range(7 - i)], "f8").T / 6


class Bag:
    """按材质、按片收集顶点和三角。"""

    def __init__(self, floor):
        self.floor, self.parts, self.raised = floor, defaultdict(list), []
        self.dropped = 0

    def add(self, material, xz, uv, colour, tri, lift=0.):
        """xz (n,2)，uv (n,2)，colour (n,4) 0–1，tri (m,3)；正面朝上由这里保证。"""
        xz, uv, tri = np.asarray(xz, "f8"), np.asarray(uv, "f8"), np.asarray(tri, "i8").reshape(-1, 3)
        if not len(tri):
            return
        colour = np.broadcast_to(np.asarray(colour, "f8"), (len(xz), 4))
        for _ in range(3):                                            # 地面起伏大的地方一分四，铺得服帖
            corner = xz[tri]
            span = np.abs(corner - np.roll(corner, 1, 1)).max((1, 2))
            inside = corner.transpose(0, 2, 1) @ BARY
            rough = np.abs(self.floor(inside[:, 0], inside[:, 1]) - self.floor(corner[..., 0], corner[..., 1]) @ BARY).max(1)
            split = (rough > .022) & (span > .35)
            if not split.any():
                break
            a, b, c = tri[split].T
            base = len(xz)
            for one, two in ((a, b), (b, c), (c, a)):
                xz, uv, colour = (np.concatenate([v, (v[one] + v[two]) / 2]) for v in (xz, uv, colour))
            n = len(a)
            ab, bc, ca = (base + n * k + np.arange(n) for k in range(3))
            tri = np.concatenate([tri[~split]] + [np.stack(t, -1) for t in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca))])
        a, b, c = xz[tri[:, 0]], xz[tri[:, 1]], xz[tri[:, 2]]
        turn = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])
        tri, turn = tri[np.abs(turn) > 1e-7], turn[np.abs(turn) > 1e-7]
        tri = np.where(turn[:, None] > 0, tri[:, ::-1], tri)          # Unity 左手系：从上看顺时针是正面
        y = self.floor(xz[:, 0], xz[:, 1]) + LIFT
        inside = xz[tri].transpose(0, 2, 1) @ BARY                    # (三角, xz, 点)
        under = self.floor(inside[:, 0], inside[:, 1])
        need = (under + CLEAR - y[tri] @ BARY).max(1)
        flat = (need < .16) & (np.ptp(under, axis=1) < .9)              # 跨在坎上的不铺
        tri, need = tri[flat], need[flat]
        self.dropped += int((~flat).sum())
        if not len(tri):
            return
        raised = np.zeros(len(y))
        for k in range(3):
            np.maximum.at(raised, tri[:, k], np.maximum(need, 0))
        self.raised.extend((round(float(h), 2), *np.round(xz[i], 1)) for i, h in enumerate(raised) if h > .06)
        y = y + raised
        e = .5
        nx, nz = self.floor(xz[:, 0] - e, xz[:, 1]) - self.floor(xz[:, 0] + e, xz[:, 1]), self.floor(xz[:, 0], xz[:, 1] - e) - self.floor(xz[:, 0], xz[:, 1] + e)
        normal = np.stack([nx, np.full(len(nx), 2 * e), nz], -1)
        normal /= np.linalg.norm(normal, axis=1)[:, None]
        pos = np.stack([xz[:, 0], y + lift, xz[:, 1]], -1)
        home = np.floor(xz[tri].mean(1) / CHUNK).astype(int)
        for key in {tuple(k) for k in home}:
            mine = tri[(home == key).all(1)]
            used, index = np.unique(mine, return_inverse=True)
            self.parts[material, key].append((pos[used], normal[used], uv[used], colour[used], index.reshape(-1, 3)))

    def write(self, path):
        blocks, stats = [], defaultdict(lambda: [0, 0, 0])
        for (material, _), pieces in sorted(self.parts.items()):
            group, count = [], 0
            groups = [group]
            for piece in pieces:
                if count + len(piece[0]) > 65000:
                    group, count = [], 0
                    groups.append(group)
                group.append(piece)
                count += len(piece[0])
            for group in groups:
                base, tris = 0, []
                for piece in group:
                    tris.append(piece[4] + base)
                    base += len(piece[0])
                pos, normal, uv, colour = (np.concatenate([p[k] for p in group]) for k in range(4))
                tri = np.concatenate(tris)
                record = np.zeros(len(pos), [("p", "<f4", 3), ("n", "i1", 4), ("c", "u1", 4), ("t", "<f4", 2)])
                record["p"], record["t"] = pos, uv
                record["n"][:, :3] = np.round(normal * 127)
                record["c"] = np.round(np.clip(colour, 0, 1) * 255)
                low, high = record["p"].min(0), record["p"].max(0)
                blocks.append(struct.pack("<iii6f", material, len(pos), len(tri), *low, *high) + record.tobytes() + tri.astype("<u2").tobytes())
                for k, v in enumerate((1, len(pos), len(tri))):
                    stats[material][k] += v
        data = b"MWRD" + struct.pack("<ii", 1, len(blocks)) + b"".join(blocks)
        Path(path).write_bytes(data)
        return len(data), dict(stats)


def strip(bag, material, path, offsets, us, alphas, colour=(1, 1, 1), along=lambda s: s / TILE, lift=0., pace=1., cuts=(), fade=(0, 0)):
    """顺着路铺一条：offsets 是横向各点离中线多远，us 贴图横坐标，alphas 边上的浓淡。cuts 是必须落点的里程。"""
    path, s = even(path, pace)
    if len(cuts):
        extra = np.array([c for c in cuts if 1e-3 < c < s[-1] - 1e-3])
        every = np.unique(np.round(np.r_[s, extra], 4))
        path, s = np.stack([np.interp(every, s, path[:, k]) for k in (0, 1)], -1), every
    way = np.gradient(path, axis=0) if len(path) > 2 else np.repeat(path[1:] - path[:1], len(path), 0)
    way = way / (np.hypot(*way.T)[:, None] + 1e-9)
    side = np.stack([way[:, 1], -way[:, 0]], -1)                      # 右手边
    n, m = len(path), len(offsets)
    xz = path[:, None] + side[:, None] * np.asarray(offsets, "f8")[None, :, None]
    alpha = np.broadcast_to(np.asarray(alphas, "f4"), (n, m)).copy()
    if fade[0]:
        alpha *= np.clip(s / fade[0], 0, 1)[:, None]
    if fade[1]:
        alpha *= np.clip((s[-1] - s) / fade[1], 0, 1)[:, None]
    v = np.asarray(along(s), "f4")
    uv = np.stack([np.broadcast_to(np.asarray(us, "f4"), (n, m)), np.repeat(v[:, None], m, 1)], -1)
    rgb = np.broadcast_to(np.asarray(colour, "f4"), (n, m, 3))
    k = (np.arange(n - 1)[:, None] * m + np.arange(m - 1)[None]).reshape(-1)
    tri = np.concatenate([np.stack([k, k + m, k + 1], -1), np.stack([k + 1, k + m, k + m + 1], -1)])
    bag.add(material, xz.reshape(-1, 2), uv.reshape(-1, 2), np.concatenate([rgb, alpha[..., None]], -1).reshape(-1, 4), tri, lift)


def carriageway(bag, material, path, wide, seed, fade):
    """路面：每 16 米从图上左右两条里挑一条，正着、反着、左右翻着接，接头都在那道横缝上。"""
    path, s = even(path, 1.)
    rng = np.random.default_rng(seed)
    half = wide / 2
    offsets = np.array([-half - .14, -half + .26, -half * .5, 0, half * .5, half - .26, half + .14])
    start = rng.uniform(0, TILE)
    edges = np.r_[0, np.arange(TILE - start, s[-1], TILE), s[-1]]
    last = None
    for k, (a, b) in enumerate(zip(edges[:-1], edges[1:])):
        if b - a < .02:
            continue
        lane, flip, back = [v for v in ((l, f, r) for l in (0, 1) for f in (0, 1) for r in (0, 1)) if v != last][rng.integers(7 if last else 8)]
        last = lane, flip, back
        t = np.clip(offsets / wide, -.5, .5) * (-1 if flip else 1) * .97
        us = (lane + .5 + t) * .5
        base = -(TILE - start) if k == 0 else edges[k]
        base = edges[1] - TILE if k == 0 and len(edges) > 2 else (a if k else -start)
        piece = np.stack([np.interp(np.linspace(a, b, max(2, int(np.ceil(b - a)) + 1)), s, path[:, d]) for d in (0, 1)], -1)
        along = (lambda q, a=a, base=base, back=back: (1 - (q + a - base) / TILE) if back else (q + a - base) / TILE)
        strip(bag, material, piece, offsets, us, (0, 1, 1, 1, 1, 1, 0), along=along,
              fade=(fade[0] if k == 0 else 0, fade[1] if k == len(edges) - 2 else 0))


def polygons(shape):
    if shape.is_empty:
        return []
    return [p for p in (shape.geoms if hasattr(shape, "geoms") else [shape]) if isinstance(p, Polygon) and p.area > .05]


def shuffled(wide, deep, origin=(0., 0.), turned=False, seed=5):
    """一整片不能十六米一循环：分成格子，每格从图上另挑一块，翻着、转着铺。格子的边要落在图上本来就有缝的地方。"""
    across, down = int(TILE / wide), int(TILE / deep)

    def lay_out(xz, home):
        i, j = np.floor((home[0] - origin[0]) / wide), np.floor((home[1] - origin[1]) / deep)
        rng = np.random.default_rng([seed, int(i) + 500, int(j) + 500])
        a, b, flip_x, flip_z, swap = rng.integers(across), rng.integers(down), rng.integers(2), rng.integers(2), rng.integers(2) and turned
        x, z = xz[:, 0] - origin[0] - i * wide, xz[:, 1] - origin[1] - j * deep
        if swap:
            x, z = z, x
        return np.stack([a * wide + (wide - x if flip_x else x), b * deep + (deep - z if flip_z else z)], -1) / TILE
    return lay_out


def area(bag, material, shape, cell=2., pattern=lambda xz, home: xz / TILE):
    """一整片：里头按世界坐标铺，边上一圈留给碎口。"""
    for poly in polygons(shape):
        inner = poly.buffer(-.26, join_style="mitre")
        x0, z0, x1, z1 = inner.bounds if not inner.is_empty else poly.bounds
        for i in range(int(np.floor(x0 / cell)), int(np.ceil(x1 / cell))):
            for j in range(int(np.floor(z0 / cell)), int(np.ceil(z1 / cell))):
                tile = box(i * cell, j * cell, (i + 1) * cell, (j + 1) * cell)
                piece = inner.intersection(tile)
                for part in polygons(piece):
                    if part.area > cell * cell * .999:
                        xz = np.array(tile.exterior.coords)[:4]
                        bag.add(material, xz, pattern(xz, xz.mean(0)), (1, 1, 1, 1), [[0, 1, 2], [0, 2, 3]])
                        continue
                    for triangle in shapely.constrained_delaunay_triangles(part).geoms:
                        xz = np.array(triangle.exterior.coords)[:3]
                        bag.add(material, xz, pattern(xz, xz.mean(0)), (1, 1, 1, 1), [[0, 1, 2]])
        for ring in (poly.exterior, *poly.interiors):
            loop, out = outline(ring, poly, .7)
            inside, beyond = loop - out * .27, loop + out * .14
            for k in range(len(loop)):
                q = (k + 1) % len(loop)
                xz = np.stack([inside[k], beyond[k], inside[q], beyond[q]])
                bag.add(material, xz, pattern(xz, xz[[0, 2]].mean(0)), [(1, 1, 1, 1), (1, 1, 1, 0)] * 2, [[0, 1, 2], [2, 1, 3]])


def outline(ring, poly, pace):
    """外轮廓等距取点（尖角照留），连同朝外的方向。"""
    raw = np.array(ring.coords)[:-1]
    points = []
    for a, b in zip(raw, np.roll(raw, -1, 0)):
        n = max(1, int(np.ceil(np.hypot(*(b - a)) / pace)))
        points.append(a + (b - a) * (np.arange(n)[:, None] / n))
    loop = np.concatenate(points)
    keep = np.hypot(*(loop - np.roll(loop, 1, 0)).T) > .03
    loop = loop[keep]
    before, after = loop - np.roll(loop, 1, 0), np.roll(loop, -1, 0) - loop
    before, after = (v / (np.hypot(*v.T)[:, None] + 1e-9) for v in (before, after))
    way = before + after
    way /= np.hypot(*way.T)[:, None] + 1e-9
    side = np.stack([way[:, 1], -way[:, 0]], -1)
    stretch = 1 / np.maximum((side * np.stack([after[:, 1], -after[:, 0]], -1)).sum(-1), .5)
    if poly.contains(Point(*(loop[0] + side[0] * .05))):
        side = -side
    return loop, side * stretch[:, None]


def cliffs(floor, shape, step=.25):
    """铺装范围里的陡坎：身边半米高差三十公分以上的地方，铺到坎前为止。"""
    found = []
    for poly in polygons(shape):
        x0, z0, x1, z1 = poly.bounds
        X, Z = np.meshgrid(np.arange(x0, x1 + step, step), np.arange(z0, z1 + step, step))
        y = floor(X, Z)
        steep = (nd.maximum_filter(y, 3) - nd.minimum_filter(y, 3) > .30) & shapely.contains_xy(poly.buffer(.5), X, Z)
        found += [box(x - .16, z - .16, x + .16, z + .16) for x, z in zip(X[steep], Z[steep])]
    return unary_union(found).buffer(.12).simplify(.08) if found else Polygon()


def pieces(line):
    """一条或几条线拆成坐标数组，太短的不要。"""
    if line.is_empty:
        return []
    merged = shapely.line_merge(line) if line.geom_type == "MultiLineString" else line
    return [np.array(g.coords) for g in (merged.geoms if hasattr(merged, "geoms") else [merged]) if g.geom_type in ("LineString", "LinearRing") and g.length > .3]


def slot(k):
    return k / 4 + .004, (k + 1) / 4 - .004


def edging(bag, shape, inset, wide, kind, colour=(1, 1, 1), gone=None, material=LINES, lift=.001, tile=4.):
    """顺着一片路面的外轮廓走一圈：路缘石、镶边条石、边线。gone 里的那段不走（路口）。"""
    for poly in polygons(shape.buffer(-inset, join_style="round")):
        for ring in (poly.exterior, *poly.interiors):
            line = LineString(ring.coords)
            for path in pieces(line.difference(gone) if gone is not None else line):
                half = wide * 128 / 112 / 2
                strip(bag, material, path, (-half, half), slot(kind), (1, 1), colour, along=lambda s: s / tile, lift=lift, pace=.8)


def decal(bag, name, x, z, wide, deep, turn=0., alpha=1., material=MARKS, lift=.002, colour=(1, 1, 1)):
    """一件路面上的东西：中心、宽、深（米），turn 是顺时针转几度。大件切成小块，跟着地面起伏。"""
    column, row, span = CELLS[name]
    n = max(1, int(np.ceil(max(wide, deep) / 2.2)))
    g = np.linspace(-.5, .5, n + 1)
    gx, gz = (v.reshape(-1) for v in np.meshgrid(g, g))
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    xz = np.stack([x + gx * wide * c + gz * deep * s, z - gx * wide * s + gz * deep * c], -1)
    pad = .004
    u = (column + (gx + .5) * (1 - 2 * pad) * span + pad * span) / 4
    v = 1 - (row + (.5 - gz) * (1 - 2 * pad) * span + pad * span) / 4
    k = (np.arange(n)[:, None] * (n + 1) + np.arange(n)[None]).reshape(-1)
    tri = np.concatenate([np.stack([k, k + n + 1, k + 1], -1), np.stack([k + 1, k + n + 1, k + n + 2], -1)])
    bag.add(material, xz, np.stack([u, v], -1), (*colour, alpha), tri, lift)


def painted(bag, corners, wide, colour, alpha=1., closed=True):
    """几段直的油漆线，拐角重叠一点。"""
    corners = np.asarray(corners, "f8")
    ends = np.roll(corners, -1, 0) if closed else corners[1:]
    for k, (a, b) in enumerate(zip(corners, ends)):
        way = (b - a) / max(np.hypot(*(b - a)), 1e-6)
        half = wide * 128 / 112 / 2
        strip(bag, LINES, np.stack([a - way * wide / 2, b + way * wide / 2]), (-half, half), slot(0), (alpha, alpha), linear(colour), along=lambda s, k=k: s / 4 + k * .37 + a[0] * .13, lift=.001, pace=2.)


# ---------------------------------------------------------------- 全图
def contours(mask, simplify=.22, least=14):
    """坝区半米一格的场坪 → 多边形。"""
    soft = nd.gaussian_filter(np.pad(mask.astype("f4"), 2), 1.0)
    rings = [r for r in contourpy.contour_generator(z=soft).lines(.5) if len(r) > 8]
    solid = Polygon()
    for r in sorted((Polygon((r - 2 + .5) * .5) for r in rings), key=lambda p: -p.area):
        solid = solid.symmetric_difference(r.buffer(0))
    return MultiPolygon([p for p in polygons(solid.simplify(simplify)) if p.area > least])


def lay():
    ways, classes = load()
    floor = Floor()
    bag = Bag(floor)
    rng = np.random.default_rng(7401)
    body = lambda name, grow=0., cap="flat": LineString(ways[name][0]).buffer(ways[name][1] / 2 + grow, cap_style=cap, join_style="round")

    # ---- 各种铺法占的地方，上面的压着下面的
    plaza = Point(PLAZA[:2]).buffer(PLAZA[2] - .2, 96)
    bank = Polygon([(66, -140), (82, -140), (82, -204), (72, -204), (70.5, -196), (69.0, -190), (67.2, -186.5), (66.4, -181), (67.4, -177.4), (71.5, -176.9), (71.5, -171.2),
                    (68.0, -170.4), (66.8, -166), (68.6, -160), (69.8, -153), (71, -148)])      # 临河塌掉的那一角
    plaza = plaza.difference(bank)
    pads = [box(*p[:4]) for p in PADS]
    with open(EXPORT / "moonwatch_layout.json", encoding="utf-8") as f:
        houses = unary_union([box(*b["rect"]).buffer(-.12) for b in json.load(f)["buildings"]])       # 屋里有自己的地面；铺到墙根底下为止
    plaza = plaza.difference(houses)
    brick = unary_union([body(n, cap="round") for n in BRICKED] + pads).difference(houses)
    x0, z0, x1, z1 = ground.LOT
    lot = box(x0, z0, x1, z1).difference(houses)
    yards = contours(classes["yard"]).difference(houses)
    wide = MultiPolygon([p for p in polygons(yards.buffer(-1.2).buffer(1.2)) if p.area > 24])
    paths = MultiPolygon([p for p in polygons(yards.difference(wide.buffer(.3)).buffer(-.2).buffer(.2)) if p.area > 5])      # 一两米宽的窄条：厂房散水和沿河的石板小径
    yards = wide
    drop_off = cliffs(floor, unary_union([plaza, brick, lot, yards, paths]))
    plaza, brick, lot, yards, paths = (v.difference(drop_off) for v in (plaza, brick, lot, yards, paths))
    apron = paths.intersection(box(86, 88, 130, 152))
    trail = paths.difference(apron.buffer(.01)).difference(unary_union([body(n) for n in (*TARRED, *SLABBED) if n in ways]))
    upper = unary_union([plaza, brick, lot])
    tar = unary_union([body(n) for n in TARRED if n in ways])
    stone = unary_union([body(n) for n in PAVED])
    slab = unary_union([body(n) for n in SLABBED])

    def trimmed(name, over):
        """路伸进压着它的铺装里半米就停；留下的每一截连同两头要不要收边。"""
        line = LineString(ways[name][0]).difference(houses)
        left = line.difference(over.buffer(-.55)) if over is not None and not over.is_empty else line
        for g in (left.geoms if hasattr(left, "geoms") else [left]):
            if g.geom_type != "LineString" or g.length < 1.5:
                continue
            path = np.array(g.coords)
            ends = [0 if over is not None and over.buffer(.4).contains(Point(*path[k])) or not (-247 < path[k][0] < 471 and -409 < path[k][1] < 189) else .9 for k in (0, -1)]
            yield path, ends

    for names, material, over in ((SLABBED, SLAB, unary_union([upper, tar, stone, yards])), (PAVED, STONE, unary_union([upper, tar])), (TARRED, TAR, unary_union([upper, yards.buffer(-.3)]))):
        done = Polygon()
        for name in names:
            if name not in ways:
                continue
            for k, (path, ends) in enumerate(trimmed(name, unary_union([over, done]))):
                carriageway(bag, material, path, ways[name][1], len(name) * 131 + ord(name[-1]) * 7 + k, ends)
            done = done.union(body(name))
    # 坝区里比路宽出来的沥青（加油站前场、岔口）
    core_tar = contours(classes["plant"] | classes["county"], least=3)
    extra = core_tar.difference(tar.buffer(.35)).buffer(-.5).buffer(1.6).intersection(core_tar.buffer(.5).union(tar))      # 和路叠上一截，接头不露土
    extra = MultiPolygon([p for p in polygons(extra) if p.area > 8])
    area(bag, TAR, extra)
    area(bag, STONE, plaza, pattern=shuffled(16., 16., (PLAZA[0] - 8, PLAZA[1] - 8), True))
    area(bag, BRICK, brick)
    area(bag, TAR, lot, pattern=shuffled(8., 16., (x0, z0)))
    area(bag, SLAB, yards.union(apron.buffer(.32)).difference(houses).difference(drop_off), pattern=shuffled(4., 4., turned=True))
    area(bag, STONE, trail, cell=1.)
    # 广场十六米一格压一道条石，停车场的沥青一幅一幅铺，幅与幅之间灌着缝
    for k in (-24, -8, 8, 24):
        for line in (LineString([(PLAZA[0] + k, PLAZA[1] - 40), (PLAZA[0] + k, PLAZA[1] + 40)]), LineString([(PLAZA[0] - 40, PLAZA[1] + k), (PLAZA[0] + 40, PLAZA[1] + k)])):
            for path in pieces(line.intersection(plaza.buffer(-.3))):
                strip(bag, LINES, path, (-.19, .19), slot(3), (1, 1), along=lambda s, k=k: s / 4 + k * .11, lift=.001)
    for x in np.arange(x0 + 8, x1 - 1, 8):
        strip(bag, LINES, np.array([(x, z0), (x, z1)]), (-.05, .05), slot(0), (.95, .95), linear((52, 46, 42)), along=lambda s, x=x: s / 7 + x * .31, lift=.001)

    # ---- 路缘
    mouths = unary_union([tar, upper, stone])
    edging(bag, slab.difference(unary_union([upper, tar])), .10, .16, 1, gone=unary_union([upper, tar, yards]).buffer(.12))
    edging(bag, stone.difference(unary_union([upper, tar])), .19, .34, 3, gone=unary_union([upper, tar, slab]).buffer(.2))
    edging(bag, brick, .09, .17, 2, gone=unary_union([body("se_main", .1), body("se_south_rd", .1), drop_off.buffer(.5)]))
    broken = unary_union([bank, drop_off]).buffer(.7)                      # 塌掉的边上没有条石
    edging(bag, plaza, .20, .36, 3, gone=unary_union([body("s_prov", .1), body("s_hebian", .1), broken]))
    ring = Point(PLAZA[:2]).buffer(PLAZA[2] - .75, 96).exterior.intersection(plaza)
    for path in pieces(ring):
        strip(bag, LINES, path, (-.13, .13), slot(0), (.92, .92), linear(RED), along=lambda s: s / 4, lift=.001, pace=.8)
    del mouths
    # 砖台的踏步：三道水泥条
    for a, b, c, d, way in PADS:
        for k in range(4):
            p = ((a + .05, d - .12 - k * .34), (c - .05, d - .12 - k * .34)) if way == 1 else ((a + .12 + k * .34, b + .05), (a + .12 + k * .34, d - .05))
            strip(bag, LINES, np.array(p), (-.08, .08), slot(1), (1, 1), (.92, .84, .76), along=lambda s, k=k: s / 4 + k * .21, lift=.001, pace=2.)

    # ---- 标线
    lined = unary_union([body(n) for n in LINED if n in ways])
    others = unary_union([body(n, .5) for n in ("plant_w", "tunnel_rd", *PAVED, *SLABBED)] + [extra.buffer(.8), upper.buffer(.35)])
    outside = box(-240, -404, 466, 184)
    caps = unary_union([Point(*ways[n][0][k]).buffer(3.6) for n in LINED if n in ways for k in (0, -1) if outside.contains(Point(*ways[n][0][k]))])
    edging(bag, lined, .32, .13, 0, linear(WHITE), gone=unary_union([others, caps]))
    for name in LINED:
        if name not in ways:
            continue
        path, s = even(ways[name][0], .5)
        inside = shapely.contains_xy(unary_union([upper.buffer(.6)] + ([body("s_prov", 1.)] if name != "s_prov" else [Point(66.1, 9.5).buffer(6)])), path[:, 0], path[:, 1])
        for a in np.arange(1.2, s[-1] - 2.6, 6.2):
            q = np.linspace(a, a + 2.6, 5)
            if np.interp(q, s, inside.astype("f8")).max() > 0:
                continue
            strip(bag, LINES, np.stack([np.interp(q, s, path[:, d]) for d in (0, 1)], -1), (-.09, .09), slot(0), (.95, .95), linear(YELLOW),
                  along=lambda v, a=a: v / 4 + a * .173, lift=.001, pace=.9)

    # ---- 停车场：车停在哪儿，线就画在哪儿
    with open(WORK / "locate.pkl", "rb") as f:
        placed = pickle.load(f)
    seen = set()
    for r in placed:
        if r["kind"] not in ("小轿车", "观光电瓶车", "废弃轿车"):
            continue
        m = np.array(r["matrix"]).reshape(4, 4)
        x, z = m[0, 3], m[2, 3]
        if not (x0 < x < x1 and z0 < z < z1) or (round(x, 1), round(z, 1)) in seen:
            continue
        seen.add((round(x, 1), round(z, 1)))
        ax, az = m[[0, 2], 0], m[[0, 2], 2]
        long, short = np.hypot(*ax), np.hypot(*az)
        ax, az = ax / long, az / short
        cart = r["kind"] == "观光电瓶车"
        a, b = long / 2 + (.12 if cart else .22), short / 2 + (.14 if cart else .26)
        corner = [np.array([x, z]) + ax * i * a + az * j * b for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        if cart:
            strip(bag, LINES, np.stack([np.array([x, z]) - ax * (a - .05), np.array([x, z]) + ax * (a - .05)]), (-b * 128 / 112, b * 128 / 112), slot(0), (.80, .80), linear(TEAL),
                  along=lambda v, x=x: v / 9 + x * .37, lift=.001, pace=2.)
        painted(bag, corner if cart else [corner[1], corner[0], corner[3], corner[2]], .10, WHITE, .95, closed=cart)

    # ---- 纹章、井盖、箅子、油渍、积水、落叶、字
    decal(bag, "moon", *MOON[:2], MOON[2] * 2, MOON[2] * 2)
    decal(bag, "bronze", *PLAZA[:2], 3.6, 3.6, 0)
    fenced = nd.binary_dilation((ground.grid("grid_flag.u8") & 1) > 0, iterations=1)
    clear = lambda x, z, r=0: not fenced[min(max(int((z - ground.OZ) * 4), 0), 2399), min(max(int((x - ground.OX) * 4), 0), 2879)]
    used = []

    def drop(name, x, z, wide, deep, turn, room, **how):
        if any(np.hypot(x - a, z - b) < room + c for a, b, c in used) or not clear(x, z):
            return False
        used.append((x, z, room))
        decal(bag, name, x, z, wide, deep, turn, **how)
        return True

    def beside(name, at, off):
        path, s = even(ways[name][0], .5)
        k = int(np.clip(at / .5, 1, len(path) - 2))
        way = path[k + 1] - path[k - 1]
        way /= np.hypot(*way)
        return path[k] + np.array([way[1], -way[0]]) * off, np.degrees(np.arctan2(way[0], way[1]))

    # 路面字：进老街、进景区、进测月站和下坡前头各一个「慢」，都写在自己走的那半边（靠右）
    for name, at, back in (("s_prov", 188, 0), ("s_prov", 292, 1), ("w_county", 196, 0), ("w_county", 128, 1), ("e_county", 72, 0), ("e_county", 168, 1), ("se_main", 118, 0)):
        (x, z), turn = beside(name, at, -1.7 if back else 1.7)
        used.append((x, z, 3))
        decal(bag, "slow", x, z, 1.9, 4.2, turn + 180 * back, .92)
    blocked = unary_union([upper.buffer(-.2)])
    for name in (*TARRED, *SLABBED, *PAVED):
        if name not in ways:
            continue
        length = LineString(ways[name][0]).length
        half = ways[name][1] / 2
        tarred, old = name in TARRED, name in PAVED
        at = rng.uniform(4, 12)
        while at < length - 4:
            pick, side = rng.random(), rng.choice([-1, 1])
            turn = rng.uniform(0, 360)
            (x, z), way = beside(name, at, 0)
            if blocked.contains(Point(x, z)):
                at += 6
                continue
            if pick < .30:                                                    # 落叶贴着路边
                (x, z), way = beside(name, at, side * (half - rng.uniform(.1, .7)))
                wide = rng.uniform(1.6, 2.6)
                drop("leaves" if rng.random() < .5 else "few", x, z, wide, wide * rng.uniform(.8, 1.2), turn, 1.6)
            elif pick < .46:                                                  # 低洼处的积水，外头一圈湿印
                (x, z), way = beside(name, at, side * (half - rng.uniform(.8, 1.5)))
                wide = rng.uniform(1.5, 2.6)
                if drop("damp", x, z, wide * 1.22, wide * 1.22, turn, 2.4, lift=.001):
                    decal(bag, "puddle" if rng.random() < .5 else "pool", x, z, wide, wide, turn, material=WET, lift=.002)
            elif pick < .62 and not old:
                (x, z), way = beside(name, at, side * rng.uniform(.4, max(half - .9, .8)))
                wide = rng.uniform(1.0, 1.9)
                drop("oil", x, z, wide, wide, turn, 1.6, alpha=.85)
            elif pick < .72 and tarred:
                (x, z), way = beside(name, at, side * 1.7)
                drop("skid", x, z, 2.1, rng.uniform(5, 7.5), way + rng.uniform(-6, 6), 3.4)
            elif pick < .86:
                (x, z), way = beside(name, at, side * rng.uniform(.6, 1.6))
                drop("manhole", x, z, 1.05, 1.05, turn, 5)
            else:
                (x, z), way = beside(name, at, side * (half - .48))
                drop("grate", x, z, 1.05, 1.05, way + 90, 5)
            at += rng.uniform(7, 15)
    for _ in range(26):                                                       # 停车场里漏的油、积的水
        x, z = rng.uniform(x0 + 2, x1 - 2), rng.uniform(z0 + 2, z1 - 2)
        pick, turn, wide = rng.random(), rng.uniform(0, 360), rng.uniform(1.2, 2.6)
        if pick < .5:
            drop("oil", x, z, wide * .8, wide * .8, turn, 1.8, alpha=.85)
        elif pick < .75:
            if drop("damp", x, z, wide * 1.22, wide * 1.22, turn, 2.4, lift=.001):
                decal(bag, "puddle", x, z, wide, wide, turn, material=WET, lift=.002)
        else:
            drop("few", x, z, wide, wide, turn, 1.8)
    for shape, many in ((plaza, 22), (brick, 26)):                            # 广场和步道上的落叶、积水
        a, b, c, d = shape.bounds
        for _ in range(many * 6):
            x, z = rng.uniform(a, c), rng.uniform(b, d)
            if many <= 0 or not shape.buffer(-1.2).contains(Point(x, z)) or np.hypot(x - MOON[0], z - MOON[1]) < 7 or np.hypot(x - PLAZA[0], z - PLAZA[1]) < 4:
                continue
            pick, turn, wide = rng.random(), rng.uniform(0, 360), rng.uniform(1.4, 2.5)
            if pick < .6:
                many -= drop("leaves" if pick < .25 else "few", x, z, wide, wide, turn, 2.)
            elif pick < .85:
                if drop("damp", x, z, wide * 1.22, wide * 1.22, turn, 3., lift=.001):
                    decal(bag, "pool", x, z, wide, wide, turn, material=WET, lift=.002)
                    many -= 1
            else:
                many -= drop("manhole", x, z, 1.05, 1.05, turn, 6)
    everything = unary_union([plaza, brick, lot, yards, paths, tar, stone, slab, extra]).difference(houses)
    return bag, everything


def cover(shape):
    """铺了路的地方（连图外那圈），0.25 m 一格：离边多远（米），往里为正，两米封顶。"""
    from PIL import ImageDraw
    wide, deep = ground.FW * 4, ground.FH * 4
    big = Image.new("L", (wide * 2, deep * 2), 0)
    pen = ImageDraw.Draw(big)
    for poly in polygons(shape):
        flat = lambda ring: [((x - ground.FX0) * 8, (z - ground.FZ0) * 8) for x, z in ring.coords]
        pen.polygon(flat(poly.exterior), fill=1)
        for hole in poly.interiors:
            pen.polygon(flat(hole), fill=0)
    inside = np.asarray(big) > 0
    far = nd.distance_transform_edt(inside) - nd.distance_transform_edt(~inside)
    far = far.reshape(deep, 2, wide, 2).mean((1, 3)) * .125
    return np.round(np.clip(far, -2, 2) * 60).astype("i1")


def preview(bag, path, scale=2):
    """正俯视的草图：看铺没铺对地方。"""
    tones = {TAR: (100, 94, 88), SLAB: (150, 144, 130), STONE: (128, 124, 110), BRICK: (170, 140, 105)}
    from PIL import ImageDraw
    image = Image.new("RGB", (720 * scale, 600 * scale), (70, 76, 48))
    pen = ImageDraw.Draw(image)
    for (material, _), group in sorted(bag.parts.items()):
        for pos, _, _, colour, tri in group:
            tint = tones.get(material) or tuple(int(v) for v in np.clip(colour[:, :3].mean(0), 0, 1) ** (1 / 2.2) * 255)
            for t in tri:
                pen.polygon([((p[0] - ground.OX) * scale, (190 - p[2]) * scale) for p in pos[t]], fill=tint)
    image.save(path)


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--preview")
    args.add_argument("--out", default=str(OUT))
    args = args.parse_args()
    bag, everything = lay()
    out = Path(args.out)
    size, stats = bag.write(out / "roads.bytes")
    np.savez_compressed(out / "laid.npz", far=cover(everything))
    print("roads.bytes %.1f KB" % (size / 1024), {k: "块 %d 顶点 %d 三角 %d" % tuple(v) for k, v in stats.items()}, "铺了 %.0f 平方米" % everything.area, "为躲地面抬了 6 厘米以上的点", len(bag.raised), sorted(bag.raised)[-4:], "跨坎不铺的三角", bag.dropped)
    if args.preview:
        preview(bag, args.preview, 4)


if __name__ == "__main__":
    main()
