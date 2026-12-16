"""巡图美术。仅替换桥面，沿岸补齐溪水三角形，草垛跟随原型贴地变换。"""

import itertools

import moonwatch_art as art
import numpy as np
from moonwatch_tour_collision import BRIDGE
from moonwatch_tour_source import BASE

ORIGINAL = BASE / "export"

DECK = np.dtype(art.RECORD.descr[:-1] + [("uv", "<f4", 2)])
BOUNDS = {5393: (84, 96), 10451: (96, 98.5)}


def meshdata(t, res):
    v, st = t["m_VertexData"], t["m_StreamData"]
    if st["size"]:
        res.Position = st["offset"]
        buf = res.read_bytes(st["size"])
    else:
        buf = bytes(v["m_DataSize"])
    rec = DECK if len(buf) == v["m_VertexCount"] * 28 else art.RECORD
    a = np.frombuffer(buf, rec)
    ix = np.frombuffer(
        bytes(t["m_IndexBuffer"]), "<u4" if t["m_IndexFormat"] else "<u2"
    ).reshape(-1, 3)
    (sub,) = t["m_SubMeshes"]
    assert (
        len(a) == v["m_VertexCount"] == sub["vertexCount"]
        and sub["indexCount"] == ix.size
    )
    assert not sub["baseVertex"] and not sub["firstVertex"] and not sub["firstByte"]
    return a, ix


def set_geometry(t, points, indices):
    assert not t["m_BakedTriangleCollisionMesh"] and not t["m_BakedConvexCollisionMesh"]
    assert (
        indices.max() < len(points) and indices.min() >= 0 and np.isfinite(points).all()
    )
    t["m_IndexFormat"] = int(len(points) > 65535)
    t["m_IndexBuffer"] = indices.astype(
        "<u4" if t["m_IndexFormat"] else "<u2"
    ).tobytes()
    t["m_VertexData"]["m_VertexCount"] = len(points)
    (sub,) = t["m_SubMeshes"]
    sub.update(indexCount=indices.size, vertexCount=len(points))
    lo, hi = points.min(0), points.max(0)
    c = (hi + lo) * 0.5
    bounds = {
        "m_Center": dict(zip("xyz", c.tolist())),
        "m_Extent": dict(zip("xyz", np.maximum(hi - c, c - lo).tolist())),
    }
    t["m_LocalAABB"] = sub["localAABB"] = bounds


def faces(pos, colors, alpha=255, dtype=art.RECORD):
    v = np.asarray(pos, dtype="<f4")
    normal = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0])
    length = np.linalg.norm(normal, axis=1)
    assert length.min() > 1e-7
    tri = np.zeros(v.shape[:2], dtype)
    tri["pos"] = v
    tri["normal"][:, :, :3] = np.rint(normal / length[:, None] * 127)[:, None, :]
    tri["color"][:, :, :3] = np.clip(np.rint(colors), 0, 255)
    tri["color"][:, :, 3] = alpha
    return tri


def paving(lo, hi):
    # 原板面直接细分。纵向磨耗、石英颗粒、分缝和漆线共面镶拼，不覆盖第二张面。
    x0 = np.arange(lo, hi + 0.01, 0.125).tolist()
    joints = np.array([84.45, 87.9, 91.5, 95.1, 98.05])
    xs = sorted(
        set(
            x0
            + [
                x + d
                for x in joints
                if lo < x < hi
                for d in [-0.048, -0.024, 0.024, 0.048]
            ]
        )
    )
    zs = sorted(
        set(
            np.arange(-2, 2.01, 0.125).tolist()
            + [
                s * x
                for s in (-1, 1)
                for x in (0.068, 2.064, 2.18, 2.28, 2.32, 2.45, 2.518)
            ]
        )
    )
    x, z = np.meshgrid(xs, zs)
    points = np.stack([x, 3 - (x - 84) / 29, z + 104], axis=-1).reshape(-1, 3)
    n = len(xs)
    i = np.arange(len(points)).reshape(x.shape)[:-1, :-1].ravel()
    index = i[:, None, None] + np.array([[0, n, 1], [1, n, n + 1]])
    verts = points[index.reshape(-1, 3)]
    a, _, b = verts.mean(1).T
    b = abs(b - 104)
    x, _y, z = verts.transpose(2, 0, 1)
    grain = 13.5 * ((np.sin(x * 317.67 + z * 157.39) * 1729.33) % 1 - 0.5)
    mottled = 3 * np.sin(2 * x + z) + 2 * np.cos(3 * z - x) + 1.5 * np.sin(13 * x - z)
    rut = np.exp(-(((abs(z - 104) - 1.01) / 0.245) ** 2))
    col = np.array([70, 61, 51]) + (mottled + grain - 10 * rut)[..., None]
    joint = abs(a[:, None] - joints).min(axis=1)

    def apply(mask, rgb, wear=1):
        col[mask] = rgb + wear * grain[mask, :, None]

    apply((b > 2.28) & (b < 2.32), [27, 24, 21])
    apply(b > 2.32, [98, 88, 70])
    apply((b > 2.064) & (b < 2.18), [191, 168, 116], 3)
    apply((b < 0.068) & ((a - 84.75) % 3.25 < 1.875) & (a < 97.5), [207, 126, 28], 3)
    # 路缘外侧的短节黄黑标记和泄水格栅。
    apply((b > 2.45) & (np.minimum(a - 84, 98.5 - a) < 2.6), [28, 29, 28])
    apply(
        (b > 2.45) & (np.minimum(a - 84, 98.5 - a) < 2.6) & (a % 1 < 0.5),
        [219, 136, 28],
    )
    drain = (abs(a - 86) < 0.5) | (abs(a - 96.5) < 0.5)
    apply((b > 2.32) & (b < 2.45) & drain, [41, 45, 42])
    apply((b > 2.32) & (b < 2.45) & drain & (a % 0.25 < 0.125), [15, 16, 15])
    apply(joint < 0.048, [89, 86, 75])
    apply(joint < 0.024, [27, 24, 22])
    return faces(verts, col, 191, DECK)


def fittings(rows, lo, hi):
    parts = []
    for i in BRIDGE:
        r = rows[i]
        x, z, y, w, d, h = r[:6]
        if not lo <= x < hi:
            continue
        post = h > 1 and d < 0.3
        wall = d > 4
        edges = [0, h]
        if post and w > 0.15:
            edges = [0, 0.57, 0.73, 0.88, 1.24, 1.39, 1.51, h]
        if wall:
            edges = [0, h - 0.27, h - 0.17, h]
        palette = (
            [
                [37, 40, 38],
                [99, 92, 72],
                [196, 119, 24],
                [32, 40, 41],
                [218, 140, 32],
                [34, 44, 46],
                [105, 112, 101],
            ]
            if post and w > 0.15
            else [[80, 66, 50], [42, 40, 35], [110, 99, 81]]
            if wall
            else [[34, 44, 45] if post or h < 0.08 else [122, 134, 119]]
        )
        for j, (bot, top) in enumerate(itertools.pairwise(edges)):
            vs, ix = art.geometry.detail_batch(
                [[x, z, y + bot, w, d, top - bot, *r[6:]]]
            )
            p = vs[:, [0, 2, 1]][ix[:, [0, 2, 1]]]
            # 分色柱共用一根碰撞柱。去掉内部的水平端盖。
            if len(edges) > 2:
                flat = np.ptp(p[:, :, 1], axis=1) < 1e-6
                keep = (
                    ~flat
                    | (abs(p[:, 0, 1] - y) < 1e-5)
                    | (abs(p[:, 0, 1] - y - h) < 1e-5)
                )
                p = p[keep]
            parts.append(faces(p, palette[j], 255, DECK))
    return np.concatenate(parts)


def supplements(work):
    old = {}
    land = {}
    for group, r, mat, at, ix, w, c in art.geometry.batches(
        ORIGINAL, art.load(ORIGINAL / "manifest.json")
    ):
        if r["label"] in ("M569", "M570"):
            for x, z, y in art.geometry.expand(at, ix, w)[0]:
                land[x, z] = y
        if r["label"] not in ("M689", "M690"):
            continue
        p, ids = art.geometry.expand(at, ix, w)
        old[float(p[:, 0].min())] = p, ids
    water = {}
    for group, r, mat, at, ix, w, c in art.geometry.batches(
        work / "export", art.load(work / "export/manifest.json")
    ):
        if r["path"] != "WestCreek/water":
            continue
        p, ids = art.geometry.expand(at, ix, w)
        x, z = p[:, :2].min(0)
        if z != 24 or x not in old:
            continue
        p0, ids0 = old[x]
        assert np.array_equal(p0, p)
        missing = set(map(tuple, ids)) - set(map(tuple, ids0))
        assert len(missing) + len(ids0) == len(ids)
        tri = p[:, [0, 2, 1]][np.array(sorted(missing))[:, [0, 2, 1]]]
        assert tri[:, :, 0].min() >= 40 and tri[:, :, 0].max() <= 51.5
        # 去掉向南扩到原包围盒之外的整排底面。溪面和岸坡使用同一对角线。
        outside = tri[:, :, 2].min(axis=1) < 42.5
        assert all(y + 0.25 < land[x, z] for x, y, z in tri[outside].reshape(-1, 3))
        tri = tri[~outside]
        water[12452 if x == 24 else 4355] = faces(tri, [16, 51, 50])
    assert len(water) == 2
    return water


def visuals(bundle, work):
    streams = art.streams
    shared, res = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    more = supplements(work)
    rows = art.load(work / "export/solids.json")["data"]
    for uid, (lo, hi) in BOUNDS.items():
        more[uid] = np.concatenate([paving(lo, hi), fittings(rows, lo, hi)])
    changed = {}
    for uid in [*more, 8569, 11123]:
        o = shared.objects[uid]
        t = o.read_typetree()
        a, ix = meshdata(t, res)
        p = a["pos"]
        remove = np.zeros(len(ix), bool)
        if uid in BOUNDS:
            lo, hi = BOUNDS[uid]
            assert a.dtype == DECK
            top = (abs(p[:, 1] - (3 - (p[:, 0] - 84) / 29)) < 1e-5) & (
                abs(abs(p[:, 2] - 104) - 2.518) < 1e-5
            )
            remove = top[ix].all(1)
            assert remove.sum() == (hi - lo) * 4
            start = a.copy()
            # 封边与铺装同色。两头坡道仍取 5.10 接岸高程。
            deck = (
                (abs(abs(p[:, 2] - 104) - 2.518) < 1e-5)
                & (p[:, 0] >= lo)
                & (p[:, 0] <= hi)
            )
            a = start
            a["color"][deck, :3] = [80, 69, 54]
        elif uid not in more:
            # 两垛仍在原合批，六层实体没有换坡，整垛同向平移。
            id = 5076 if uid == 8569 else 2367
            prev = next(
                r
                for r in art.load(ORIGINAL / "solids.json")["data"]
                if r[12:14] == [id, 0]
            )
            now = next(r for r in rows if r[12:14] == [id, 0])
            shift = (np.array(now[:3]) - prev[:3])[[0, 2, 1]]
            assert now[3:] == prev[3:]
            hit = (
                (abs(p[:, 0] - prev[0]) < 1.6)
                & (abs(p[:, 2] - prev[1]) < 1.6)
                & (abs(p[:, 1] - prev[2] - 1.25) < 1.5)
            )
            remove = hit[ix].all(1)
            assert remove.sum() == 192 and not hit[ix[~remove]].any()
            new = a[ix[remove]].copy()
            new["pos"] += shift
            more[uid] = new
        new = more[uid]
        keep, remap = np.unique(ix[~remove], return_inverse=True)
        values, added = np.unique(new.view("V" + str(a.itemsize)), return_inverse=True)
        v = np.concatenate([a[keep], values.view(a.dtype)])
        ids = np.concatenate([remap.ravel(), len(keep) + added.ravel()]).reshape(-1, 3)
        assert v[ids[-len(new) :]].tobytes() == new.tobytes()
        set_geometry(t, v["pos"], ids)
        stats = {
            "name": t["m_Name"],
            "oldVertices": len(a),
            "newVertices": len(v),
            "removed": int(remove.sum()),
            "added": len(new),
        }
        changed[uid] = t, v.tobytes(), stats
    return changed
