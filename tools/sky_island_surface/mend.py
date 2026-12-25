"""磨坊屋身裁掉伸进水轮的木槽和老虎窗探出来的前檐，剩下的给 bodies.py 照着换料。只在内存里用，不写文件。"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import waterwheel  # noqa: E402


def paired(m):
    """完全重合、绕序相反的成对三角（薄板两面各有贴图）：每个三角的 snorm8×4，xyz 几何法线、w 标记。规则同作者工程 PreparePairedSurfaceRendering。"""
    k, t = geo.weld(m["v"], 1e-5), m["t"]
    where = np.zeros((int(k.max()) + 1, 3))
    where[k] = m["v"]
    c = k[t].astype(np.int64)
    first = c.argmin(1)
    a, b, d = (c[np.arange(len(c)), (first + i) % 3] for i in range(3))
    size = int(k.max()) + 1
    twin = np.isin((a * size + d) * size + b, (a * size + b) * size + d) & (a != b) & (b != d) & (d != a)
    s = np.sort(c, 1)
    n = np.cross(where[s[:, 1]] - where[s[:, 0]], where[s[:, 2]] - where[s[:, 0]])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    return np.round(np.concatenate([n, np.ones((len(n), 1))], 1) * 127 * twin[:, None]).astype(np.int8)


def export(name, m, triangles=None):
    """一件（或其中一部分三角）：角点按 顶点 + 法线 + UV + 成对面 去重。返回顶点、索引、成对面标记。"""
    t, tl, pair = m["t"], m["tl"], paired(m)
    if triangles is not None:
        t, tl, pair = t[triangles], tl[triangles], pair[triangles]
    corner, vertex, pair = tl.reshape(-1), t.reshape(-1), np.repeat(pair, 3, 0)
    key = np.concatenate([np.round(m["v"][vertex] * 1000), np.round(m["n"][corner] * 60), np.round(m["uv"][corner] * 4096), pair], 1).astype(np.int64)
    _, first, group = np.unique(key, axis=0, return_index=True, return_inverse=True)
    v = geo.pack(m["v"][vertex[first]], m["n"][corner[first]], np.ones((len(first), 4)), m["uv"][corner[first]], np.ones(len(first)))
    return v, group.reshape(-1).astype(np.uint32), pair[first]


def clip(v, i, pair, far, within=None):
    """裁掉 far(点) < 0 的部分：跨在线上的三角切开，顶点各项照比例插。within 给了就只动三个角都在里面的三角。"""
    fresh, marks, tris = [], [], []
    for t in np.asarray(i).reshape(-1, 3):
        side = far(v["p"][t].astype(float))
        inside = side >= 0
        if inside.all() or (within is not None and not within(v["p"][t].astype(float)).all()):
            tris.append(t)
            continue
        if not inside.any():
            continue
        ring = []
        for k, (a, b) in enumerate(zip(t, np.roll(t, -1))):
            za, zb = side[k], side[(k + 1) % 3]
            if za >= 0:
                ring.append(int(a))
            if (za >= 0) != (zb >= 0):
                f, q = -za / (zb - za), v[a].copy()
                for part in ("p", "n", "c", "t"):
                    mixed = v[a][part].astype(float) * (1 - f) + v[b][part].astype(float) * f
                    q[part] = mixed if v[part].dtype.kind == "f" else np.round(mixed)
                ring.append(len(v) + len(fresh))
                fresh.append(q)
                marks.append(pair[a])
        tris += [np.array([ring[0], ring[k], ring[k + 1]]) for k in range(1, len(ring) - 1)]
    return np.concatenate([v, np.array(fresh, v.dtype)]), np.array(tris), np.concatenate([pair, np.array(marks, pair.dtype)])


def mill():
    """磨坊屋身里还用得着的部分（bodies.py 照着它换料）：木槽伸进大水轮的那截和它的立柱裁掉，换成 waterwheel.py 的轮架与接水箱。"""
    v, i, pair = clip(*export("VIS_C_TripoMill", geo.load("VIS_C_TripoMill")), lambda p: p[:, 2] - waterwheel.CUT)
    # 老虎窗探出来的那一截前檐也裁掉：正脸往回收，由 facade.py 重做（正脸朝向、离中心多远、左右与高低范围）
    out, right, centre = np.array([.925, 0, -.379]), np.array([.379, 0, .925]), np.array([-199.10, 0, -66.29])
    return clip(v, i, pair, lambda p: 2.03 - (p - centre) @ out, lambda p: ((p - centre) @ right > -1.1) & ((p - centre) @ right < 3.0) & (p[:, 1] > 19.1) & ((p - centre) @ out > -.6))
