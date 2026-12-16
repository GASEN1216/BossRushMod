"""望月川第三批美术：水面场。地形高度格 + 常水 / 洪峰水位 + 离岸距离，供地形湿带与水面烘焙共用。

格子与导出一致：0.25 m，原点 x=-248 z=-410，2880×2400，Unity 世界坐标（three.js z 已取反）。
水位从出击包里的水网格栅格化：常水 = Visual/VIS_Water + States/flood/base，洪峰 = Visual/VIS_Water + States/flood/peak
（退水与常水同一套网格）。水网格没有剪到岸线、大片铺在地形下面，所以「露出的水」= 水位高于地形的格。
"""

import hashlib
import json
from pathlib import Path

import numba
import numpy as np
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
INVENTORY = ROOT / "ArtSource/Moonwatch/5.10-art3/water/inventory.json"
CACHE = ROOT / "Build/MoonwatchArt3-1216/work/waterfield.npz"
NX, NZ, X0, Z0, STEP = 2880, 2400, -248.0, -410.0, 0.25
CALM = ("Visual/VIS_Water", "States/flood/base")
PEAK = ("Visual/VIS_Water", "States/flood/peak")


@numba.njit(cache=True)
def _raster(tri, level):
    nz, nx = level.shape
    for t in range(tri.shape[0]):
        ax, ay, az = tri[t, 0]
        bx, by, bz = tri[t, 1]
        cx, cy, cz = tri[t, 2]
        det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        if abs(det) < 1e-9:
            continue
        i0 = max(0, int(np.floor((min(ax, bx, cx) - X0) / STEP - 0.5)))
        i1 = min(nx - 1, int(np.ceil((max(ax, bx, cx) - X0) / STEP - 0.5)))
        j0 = max(0, int(np.floor((min(az, bz, cz) - Z0) / STEP - 0.5)))
        j1 = min(nz - 1, int(np.ceil((max(az, bz, cz) - Z0) / STEP - 0.5)))
        for j in range(j0, j1 + 1):
            z = Z0 + (j + 0.5) * STEP
            for i in range(i0, i1 + 1):
                x = X0 + (i + 0.5) * STEP
                l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det
                l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det
                l3 = 1.0 - l1 - l2
                if l1 < -1e-6 or l2 < -1e-6 or l3 < -1e-6:
                    continue
                y = l1 * ay + l2 * by + l3 * cy
                if y > level[j, i]:
                    level[j, i] = y


def water_meshes(bundle, branches):
    """按分支取水网格的世界三角形。水物体变换为单位变换：顶点包围盒必须与清单的世界包围盒一致。"""
    from moonwatch_art3 import read_mesh
    import moonwatch_streams as streams

    shared, res = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    inv = json.loads(INVENTORY.read_text(encoding="utf8"))
    out = []
    for r in inv["renderers"]:
        if r["branch"] not in branches or r["material"] != "Vertex_One_Water":
            continue
        t, v, ix = read_mesh(shared.objects[r["mesh_path_id"]], res)
        p = v["pos"].astype("f8")
        assert np.allclose(p.min(0), r["world_min"], atol=1e-3) and np.allclose(p.max(0), r["world_max"], atol=1e-3), r["name"]
        out.append((r, p, ix))
    return out


def levels(bundle, branches):
    level = np.full((NZ, NX), -np.inf)
    for _, p, ix in water_meshes(bundle, branches):
        _raster(np.ascontiguousarray(p[ix]), level)
    return level


def shore(terrain, level):
    """露水格、干格到最近露水格的水平距离（米）与那格的水位。"""
    wet = level > terrain + 0.005
    dist, (jj, ii) = ndimage.distance_transform_edt(~wet, return_indices=True)
    return wet, (dist * STEP).astype("f4"), level[jj, ii].astype("f4")


def build(bundle, bundle_sha):
    if CACHE.exists():
        d = np.load(CACHE)
        if str(d["bundle"]) == bundle_sha:
            return {k: d[k] for k in d.files}
    terrain = np.fromfile(EXPORT / "terrain_height.f32", "<f4").reshape(NZ, NX).astype("f4")
    out = {"bundle": np.array(bundle_sha), "terrain": terrain}
    for name, branches in (("calm", CALM), ("peak", PEAK)):
        lv = levels(bundle, branches)
        wet, dist, near = shore(terrain, lv)
        out[name + "_level"] = np.where(np.isfinite(lv), lv, np.nan).astype("f4")
        out[name + "_wet"], out[name + "_dist"], out[name + "_near"] = wet, dist, near
    CACHE.parent.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(CACHE, **out)
    return out


def sample(field, x, z):
    """格心双线性取样（x、z 为 Unity 世界坐标数组）。"""
    fx = np.clip((x - X0) / STEP - 0.5, 0, NX - 1.001)
    fz = np.clip((z - Z0) / STEP - 0.5, 0, NZ - 1.001)
    i, j = fx.astype(int), fz.astype(int)
    tx, tz = fx - i, fz - j
    f = np.asarray(field, "f4")
    return (f[j, i] * (1 - tx) * (1 - tz) + f[j, i + 1] * tx * (1 - tz)
            + f[j + 1, i] * (1 - tx) * tz + f[j + 1, i + 1] * tx * tz)


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()
