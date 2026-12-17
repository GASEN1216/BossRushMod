"""望月川第三批美术：离线俯视预览。只读包，按窗口把可见网格正交俯视画出来（取最高面），用于改前改后对比。

颜色：Vertex_* 材质取顶点色（线性转 sRGB），vale_* 贴图地面按世界 xz 取贴图色，水面取水的顶点色，
其他带贴图的材质按顶点色乘中灰。再按固定太阳方向做一点明暗，看得出起伏。不是游戏画面，只用来比前后差别。

用法：python tools/moonwatch_art3_topdown.py <bundle> <x0> <z0> <x1> <z1> <out.png> [--px 0.05] [--state base|peak]
"""

import argparse
import pickle
import re
from pathlib import Path

import numba
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SCENEMAP = ROOT / "Build/MoonwatchArt3-1216/work/scenemap.pkl"
SUN = np.array([-0.45, 0.8, -0.4])
SUN = SUN / np.linalg.norm(SUN)


@numba.njit(cache=True)
def _draw(tri, col, img, zbuf, x0, z0, px):
    h, w = zbuf.shape
    for t in range(tri.shape[0]):
        ax, ay, az = tri[t, 0]
        bx, by, bz = tri[t, 1]
        cx, cy, cz = tri[t, 2]
        det = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        if abs(det) < 1e-12:
            continue
        i0 = max(0, int((min(ax, bx, cx) - x0) / px))
        i1 = min(w - 1, int((max(ax, bx, cx) - x0) / px) + 1)
        j0 = max(0, int((min(az, bz, cz) - z0) / px))
        j1 = min(h - 1, int((max(az, bz, cz) - z0) / px) + 1)
        for j in range(j0, j1 + 1):
            z = z0 + (j + 0.5) * px
            for i in range(i0, i1 + 1):
                x = x0 + (i + 0.5) * px
                l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / det
                l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / det
                l3 = 1.0 - l1 - l2
                if l1 < -1e-7 or l2 < -1e-7 or l3 < -1e-7:
                    continue
                y = l1 * ay + l2 * by + l3 * cy
                if y <= zbuf[j, i]:
                    continue
                zbuf[j, i] = y
                for k in range(3):
                    img[j, i, k] = l1 * col[t, 0, k] + l2 * col[t, 1, k] + l3 * col[t, 2, k]


def render(bundle, window, px=0.05, state="base", rows=None, skip=()):
    import moonwatch_streams as streams
    from moonwatch_art3 import read_mesh

    shared, res = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    rows = rows or pickle.loads(SCENEMAP.read_bytes())
    x0, z0, x1, z1 = window
    w, h = int(np.ceil((x1 - x0) / px)), int(np.ceil((z1 - z0) / px))
    img = np.zeros((h, w, 3), "f4")
    zbuf = np.full((h, w), -1e9)
    mats = {}
    for o in shared.objects.values():
        if o.type.name == "Material":
            t = o.read_typetree()
            tex = [v["m_Texture"]["m_PathID"] for k, v in t["m_SavedProperties"]["m_TexEnvs"] if k == "_BaseMap"]
            mats[t["m_Name"]] = tex[0] if tex else 0
    images = {}
    other = "peak" if state == "base" else "base"
    for r in rows:
        p = r["path"]
        if not p.startswith("MoonwatchWorld/") or "/Navigation/" in p or f"/flood/{other}/" in p:
            continue
        if any(s in p for s in skip) or not r.get("active", True) or not r.get("enabled", True):
            continue
        if "/States/" in p and "/flood/" not in p:
            continue
        mat = r["mats"][0] if r["mats"] else ""
        obj = shared.objects.get(r["mesh"])
        if obj is None or obj.type.name != "Mesh":
            continue
        aabb = obj.read_typetree()["m_LocalAABB"]
        c, e = aabb["m_Center"], aabb["m_Extent"]
        if c["x"] + e["x"] < x0 or c["x"] - e["x"] > x1 or c["z"] + e["z"] < z0 or c["z"] - e["z"] > z1:
            continue
        t, v, ix = read_mesh(obj, res)
        pos = v["pos"].astype("f8")
        tex = mats.get(mat, 0)
        name = shared.objects[tex].peek_name() if tex else ""
        if re.fullmatch(r"vale_\d_\d", name):
            if name not in images:
                images[name] = np.asarray(shared.objects[tex].read().image.convert("RGB"))[::-1] / 255.0
            i, j = int(name[5]), int(name[7])
            ox, oz = -249 + 192 * i, -411 + 192 * j
            u = np.clip(((pos[:, 0] - ox) / 194 * 2048).astype(int), 0, 2047)
            q = np.clip(((pos[:, 2] - oz) / 194 * 2048).astype(int), 0, 2047)
            col = images[name][q, u]
        else:
            col = (v["color"][:, :3] / 255.0) ** (1 / 2.2)
            if tex:
                col = col * 0.6
        n = v["normal"][:, :3] / 127.0
        shade = 0.62 + 0.38 * np.clip(n @ SUN, 0, 1)
        col = col * shade[:, None]
        _draw(np.ascontiguousarray(pos[ix]), np.ascontiguousarray(col[ix]), img, zbuf, x0, z0, px)
    return np.clip(img[::-1] * 255, 0, 255).astype("u1")


def main():
    import moonwatch_streams as streams

    ap = argparse.ArgumentParser()
    ap.add_argument("bundle", type=Path)
    ap.add_argument("x0", type=float)
    ap.add_argument("z0", type=float)
    ap.add_argument("x1", type=float)
    ap.add_argument("z1", type=float)
    ap.add_argument("out", type=Path)
    ap.add_argument("--px", type=float, default=0.05)
    ap.add_argument("--state", default="base")
    a = ap.parse_args()
    b = streams.load_bundle(a.bundle, True)
    Image.fromarray(render(b, (a.x0, a.z0, a.x1, a.z1), a.px, a.state)).save(a.out)


if __name__ == "__main__":
    main()
