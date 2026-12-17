"""望月川第三批美术 A 组精模的回归检查。只读导出原型，结果写到 Build/MoonwatchArt3-1216/models/a/。

逐类跑 model_a 的 24 个 variant（有可搜刮乘色的类再跑 loot），检查：单位盒范围、面心唯一、同向共面重叠、
各高度带轮廓（按该类全部实例逐轴最大的缩放：外凸 ≤ 0.05 m、内缩 ≤ 0.15 m、不高过原型）、法线朝外、
三角形非退化，按实例 variant 汇总净增显示三角形（≤ 200,000）；另按 Unity 合批网格的写法（世界坐标 float32
+ 8 位法线 + 8 位颜色）逐实例数唯一顶点记录，合计新增只报数、不卡（包体按顶点记录长）。其余任一项不过即非零退出。
"""

import hashlib
import pickle
import sys
from collections import defaultdict
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
OUT = ROOT / "Build/MoonwatchArt3-1216/models/a"
S = np.diag([1.0, 1.0, -1.0])
BUDGET = 200_000
VERT_BUDGET = 400_000  # A 组新增唯一顶点记录
OUTWARD, INWARD = 0.05, 0.15
KINDS_A = (
    "野漆树 草垛 老杉树 长苔的大石头 预制涵管 沙袋掩体 倒木 废轮胎垛 花坛 绿篱 牛车 "
    "路缘石垛 蕨丛 竹篱段 灌木球 山岩 塌方落石 空兽笼 倒木拒马 料车 巡逻哨位沙袋 乱石垒的哨位"
).split()


def variant_of(translation):
    # 与 moonwatch_art.make_faces 相同：Unity 世界平移取厘米整数后求 sha256。
    seed = hashlib.sha256(np.round(translation * 100).astype("<i4").tobytes()).hexdigest()
    return int(seed[:8], 16) % 24


def load_protos(refresh=False):
    """每类的原型（精模局部坐标：three.js 局部 z 取反、绕序翻转，y ∈ [-0.5, 0.5]）与全部实例。"""
    cache = OUT / "protos.pkl"
    manifest_sha = hashlib.sha256((EXPORT / "manifest.json").read_bytes()).hexdigest()
    if cache.exists() and not refresh:
        data = pickle.loads(cache.read_bytes())
        if data.get("manifest") == manifest_sha and data.get("version") == 2:
            return data["protos"]
    import moonwatch_geometry as geometry

    manifest = geometry.read_manifest(EXPORT)
    protos = {}
    for group, rec, mat, attr, faces, world, tint in geometry.batches(EXPORT, manifest):
        kind = rec["kind"]
        if kind not in KINDS_A:
            continue
        assert mat["rgb"] == [1, 1, 1] and not mat.get("map") and not mat.get("double"), kind
        pos = attr["POSITION"].astype("f8") * (1, 1, -1)
        tris = pos[faces][:, [0, 2, 1]]
        colors = attr["COLOR_0"][:, :3].astype("f8")[faces][:, [0, 2, 1]]
        normals = (attr["NORMAL"].astype("f8") * (1, 1, -1))[faces][:, [0, 2, 1]]
        entry = protos.setdefault(kind, dict(tris=tris, colors=colors, normals=normals, group=group, A=[], t=[], tint=[]))
        assert entry["tris"].shape == tris.shape and np.array_equal(entry["tris"], tris), kind
        for i, m in enumerate(world):
            entry["A"].append(S @ m[:3, :3] @ S)
            entry["t"].append(S @ m[:3, 3])
            entry["tint"].append(tint[i].astype("f8"))
    for kind, e in protos.items():
        e["A"], e["t"], e["tint"] = (np.array(e[k]) for k in ("A", "t", "tint"))
        e["variant"] = np.array([variant_of(t) for t in e["t"]])
        e["loot"] = e["tint"][:, 2] < 0.5
        assert np.allclose(e["A"][:, [0, 2], 1], 0), kind  # y 列竖直：xz 投影与局部 y 无关
    assert set(protos) == set(KINDS_A), set(KINDS_A) - set(protos)
    OUT.mkdir(parents=True, exist_ok=True)
    cache.write_bytes(pickle.dumps(dict(manifest=manifest_sha, version=2, protos=protos)))
    return protos


def hull2d(points):
    """单调链凸包，逆时针、去共线点。点数 < 3 时原样返回去重后的点。"""
    pts = np.unique(np.round(points, 9), axis=0)
    if len(pts) < 3:
        return pts

    def chain(seq):
        out = []
        for p in seq:
            while len(out) >= 2:
                a, b = out[-2], out[-1]
                if (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) <= 1e-12:
                    out.pop()
                else:
                    break
            out.append(p)
        return out

    lower = chain(pts)
    upper = chain(pts[::-1])
    return np.array(lower[:-1] + upper[:-1])


def outside(points, hull):
    """点到凸多边形的外部距离（内部为 0）。hull 逆时针；退化的 hull 按线段 / 点处理。"""
    if len(points) == 0:
        return np.zeros(0)
    if len(hull) == 0:
        return np.full(len(points), np.inf)
    a = hull
    b = np.roll(hull, -1, axis=0)
    ab = b - a
    ap = points[:, None, :] - a[None]
    t = np.clip((ap * ab).sum(-1) / np.maximum((ab * ab).sum(-1), 1e-18), 0.0, 1.0)
    seg = np.linalg.norm(ap - t[..., None] * ab, axis=-1).min(1)
    if len(hull) < 3:
        return seg
    cross = ab[None, :, 0] * ap[..., 1] - ab[None, :, 1] * ap[..., 0]
    inside = (cross >= -1e-12).all(1)
    return np.where(inside, 0.0, seg)


def slab_points(tris, edges_y):
    """每个高度带里三角形被裁剪后的全部顶点（xz）。带边界取 edges_y 相邻两值。"""
    v = tris.reshape(-1, 3)
    a = tris
    b = np.roll(tris, -1, axis=1)
    pa, pb = a.reshape(-1, 3), b.reshape(-1, 3)
    cuts = []
    for y in edges_y:
        lo, hi = np.minimum(pa[:, 1], pb[:, 1]), np.maximum(pa[:, 1], pb[:, 1])
        m = (lo <= y) & (hi >= y) & (hi - lo > 1e-12)
        t = (y - pa[m, 1]) / (pb[m, 1] - pa[m, 1])
        cuts.append(pa[m] + t[:, None] * (pb[m] - pa[m]))
    out = []
    for i in range(len(edges_y) - 1):
        y0, y1 = edges_y[i], edges_y[i + 1]
        inside = v[(v[:, 1] >= y0) & (v[:, 1] <= y1)]
        pts = np.concatenate([inside, cuts[i], cuts[i + 1]])
        out.append(pts[:, [0, 2]])
    return out


def contour(old, new, scale, slab=0.08):
    """按真实缩放（sx, sy, sz）逐高度带比较。

    外凸：新几何在每带的点到原型同带凸包的距离（严格同带）。
    内缩：原型每带凸包的顶点到新几何凸包的距离；新几何取本带与上下相邻带（各 slab 米）之并，
    允许顶沿磨圆、顶面低锥让轮廓在竖直方向错开不到一带。最高点另算。
    """
    sx, sy, sz = scale
    lo = old[:, :, 1].min()
    top = old[:, :, 1].max()
    count = max(4, int(np.ceil((top - lo) * sy / slab)))
    edges = np.linspace(lo, top, count + 1)
    metric = np.array([sx, sz])
    po = slab_points(old, edges)
    pn = slab_points(new, edges)
    worst_out, worst_in, where_out, where_in = 0.0, 0.0, None, None
    for i, (a, b) in enumerate(zip(po, pn)):
        ha = hull2d(a * metric) if len(a) else np.zeros((0, 2))
        if len(b):
            d = outside(b * metric, ha).max()
            if d > worst_out:
                worst_out, where_out = d, (edges[i] - lo) * sy
        if len(ha):
            near = np.concatenate([pn[k] for k in range(max(0, i - 1), min(len(pn), i + 2))])
            hb = hull2d(near * metric) if len(near) else np.zeros((0, 2))
            d = outside(ha, hb).max()
            if d > worst_in:
                worst_in, where_in = d, (edges[i] - lo) * sy
    over = (new[:, :, 1].max() - top) * sy
    return worst_out, worst_in, over, where_out, where_in


def coplanar_overlaps(tris, scale, gap=0.003):
    """同向、近共面（间距 < gap 米）且投影重叠的面对。按中位缩放到世界米制。"""
    from shapely.geometry import Polygon

    w = tris * np.asarray(scale)
    n = np.cross(w[:, 1] - w[:, 0], w[:, 2] - w[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1), 1e-15)[:, None]
    d = (n * w[:, 0]).sum(1)
    dot = n @ n.T
    cand = np.argwhere(np.triu((dot > 1 - 1e-6) & (abs(d[:, None] - d[None]) < gap), 1))
    bad = []
    for i, j in cand:
        axis = np.argmax(abs(n[i]))
        keep = [k for k in range(3) if k != axis]
        a = Polygon(w[i][:, keep])
        b = Polygon(w[j][:, keep])
        if a.is_valid and b.is_valid and a.intersection(b).area > 1e-6:
            bad.append((int(i), int(j)))
    return bad


def ray_first(origins, dirs, tris):
    """每条射线首个命中三角形的下标与距离（Möller–Trumbore，双面）。"""
    v0, e1, e2 = tris[:, 0], tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0]
    hit = np.full(len(origins), -1)
    best = np.full(len(origins), np.inf)
    for k in range(0, len(origins), 64):
        o, dvec = origins[k : k + 64, None], dirs[k : k + 64, None]
        p = np.cross(dvec, e2[None])
        det = (e1[None] * p).sum(-1)
        ok = abs(det) > 1e-14
        inv = np.where(ok, 1.0 / np.where(ok, det, 1.0), 0.0)
        s = o - v0[None]
        u = (s * p).sum(-1) * inv
        q = np.cross(s, e1[None])
        v = (dvec * q).sum(-1) * inv
        t = (e2[None] * q).sum(-1) * inv
        good = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-7)
        t = np.where(good, t, np.inf)
        j = t.argmin(1)
        tt = t[np.arange(len(j)), j]
        hit[k : k + 64] = np.where(np.isfinite(tt), j, -1)
        best[k : k + 64] = tt
    return hit, best


def components(tris):
    """按共用顶点（取 6 位小数）把面分成连通部件。"""
    keys = np.round(tris.reshape(-1, 3), 6)
    _, vid = np.unique(keys, axis=0, return_inverse=True)
    vid = vid.reshape(-1, 3)
    parent = np.arange(vid.max() + 1)

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b, c in vid:
        ra, rb, rc = find(a), find(b), find(c)
        parent[rb] = ra
        parent[find(rc)] = ra
    return np.array([find(v[0]) for v in vid])


def inverted_faces(tris, scale):
    """部件内的翻面：沿 +n 先撞到本部件某面的背面（身处部件内部），且沿 −n 先撞到本部件某面的正面
    或朝非下方逃逸。底面不做、互相插接的部件都不会误报。"""
    w = tris * np.asarray(scale)
    n = np.cross(w[:, 1] - w[:, 0], w[:, 2] - w[:, 0])
    n /= np.maximum(np.linalg.norm(n, axis=1), 1e-15)[:, None]
    c = w.mean(1)
    comp = components(tris)
    bad = []
    eps = 1e-4
    for part in np.unique(comp):
        idx = np.flatnonzero(comp == part)
        sub = w[idx]
        hit, _ = ray_first(c[idx] + eps * n[idx], n[idx], sub)
        inside = (hit >= 0) & ((n[idx][np.maximum(hit, 0)] * n[idx]).sum(1) > 0)
        hit2, _ = ray_first(c[idx] - eps * n[idx], -n[idx], sub)
        front = (hit2 >= 0) & ((n[idx][np.maximum(hit2, 0)] * -n[idx]).sum(1) < 0)
        escape = (hit2 < 0) & (n[idx][:, 1] < 0.5)
        bad.extend(idx[inside & (front | escape)].tolist())
    return np.array(sorted(bad), int)


def unique_records(tris, colors, A, t, tint, normals=None):
    """一个实例写进 Unity 合批网格的唯一顶点记录数：世界坐标 float32 + 8 位法线 + 8 位颜色（与 B 组
    moonwatch_art3_modelcheck_b.unique_records 同一口径）。normals 为 None 时按面法线（精模），
    否则用原型自带的逐点法线。"""
    p = (tris @ A.T + t).astype("<f4")
    if normals is None:
        n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]).astype("f8")
        n = np.repeat((n / np.linalg.norm(n, axis=1)[:, None])[:, None, :], 3, axis=1)
    else:
        n = normals @ np.linalg.inv(A)
        n = n / np.linalg.norm(n, axis=-1, keepdims=True)
    q = np.rint(n * 127).astype("i1")
    c = np.rint(np.clip(colors * tint, 0.0, 1.0) * 255).astype("u1")
    rec = np.concatenate([p.view("u1").reshape(len(p), 3, 12), q.view("u1"), c], axis=-1).reshape(-1, 18)
    return len(np.unique(rec, axis=0))


def worst_scale(p):
    """该类全部实例逐轴最大的缩放（米 / 单位）：点到凸包的距离在逐轴放大下只增不减。"""
    A = p["A"]
    return np.array([np.linalg.norm(A[:, :, 0], axis=1).max(), A[:, 1, 1].max(), np.linalg.norm(A[:, :, 2], axis=1).max()])


def vertex_counts(kind, p, models):
    """原型与精模全部实例的唯一顶点记录合计。"""
    vold = vnew = 0
    for A, t, tint, v, loot in zip(p["A"], p["t"], p["tint"], p["variant"], p["loot"]):
        vold += unique_records(p["tris"], p["colors"], A, t, tint, p["normals"])
        xyz, col = models.model_a(kind, int(v), bool(loot))
        vnew += unique_records(xyz, col, A, t, tint)
    return vold, vnew


def run(kinds=None, verbose=True):
    import moonwatch_art3_models_a as models

    protos = load_protos()
    kinds = kinds or KINDS_A
    lines, ok_all, total, vtotal = [], True, 0, 0
    head = ("类别 | 实例 | 原面 | 删面 | 新面(min-max) | 净增 | 原顶点/实例 | 新顶点/实例 | 新增顶点 | "
            "外凸m | 内缩m | 超高m | 共面 | 翻面 | 退化 | 面心 | 范围 | 结论")
    lines.append(head)
    for kind in kinds:
        p = protos[kind]
        if kind not in models.PARTS_A:
            lines.append(f"{kind} | 未实现")
            ok_all = False
            continue
        count, pick = models.PARTS_A[kind]
        assert count == len(p["tris"]), (kind, count, len(p["tris"]))
        keep = np.ones(count, bool)
        keep[pick] = False
        removed = count - int(keep.sum())
        scale = worst_scale(p)
        lo = p["tris"].reshape(-1, 3).min(0)
        hi = p["tris"].reshape(-1, 3).max(0)
        box_lo = np.minimum(lo, (-0.5, -0.5, -0.5)) - 1e-6
        box_hi = np.maximum(hi, (0.5, 0.5, 0.5)) + 1e-6
        flavors = [(v, False) for v in range(24)] + ([(v, True) for v in range(24)] if p["loot"].any() else [])
        sizes = {}
        worst = dict(out=0.0, inn=0.0, over=-1.0, cop=0, inv=0, deg=0, uniq=0, rng=0)
        notes = []
        for v, loot in flavors:
            xyz, col = models.model_a(kind, v, loot)
            sizes[(v, loot)] = len(xyz)
            assert xyz.shape == col.shape == (len(xyz), 3, 3) and np.isfinite(col).all() and (col >= 0).all()
            full = np.concatenate([p["tris"][keep], xyz])
            rng = int(((xyz < box_lo) | (xyz > box_hi)).any(-1).any(-1).sum())
            uniq = len(full) - len(np.unique(np.round(full.mean(1), 7), axis=0))
            world = xyz * scale
            area2 = np.linalg.norm(np.cross(world[:, 1] - world[:, 0], world[:, 2] - world[:, 0]), axis=1)
            deg = int((area2 < 1e-6).sum())
            o, i_, over, wo, wi = contour(p["tris"], np.concatenate([p["tris"][keep], xyz]), scale)
            cop = coplanar_overlaps(full, scale)
            inv = inverted_faces(full, scale)
            if o > worst["out"]:
                worst["out"] = o
                if o > OUTWARD:
                    notes.append(f"v{v}{'L' if loot else ''} 外凸 {o:.3f} m @ {wo:.2f} m")
            if i_ > worst["inn"]:
                worst["inn"] = i_
                if i_ > INWARD:
                    notes.append(f"v{v}{'L' if loot else ''} 内缩 {i_:.3f} m @ {wi:.2f} m")
            worst["over"] = max(worst["over"], over)
            for key, val in (("cop", len(cop)), ("inv", len(inv)), ("deg", deg), ("uniq", uniq), ("rng", rng)):
                if val > worst[key]:
                    worst[key] = val
                    if key == "cop":
                        notes.append(f"v{v} 共面重叠 {cop[:4]}")
                    if key == "inv":
                        notes.append(f"v{v} 翻面 {inv[:8].tolist()}")
        per = np.array([sizes[(int(v), bool(l))] for v, l in zip(p["variant"], p["loot"])])
        net = int((per - removed).sum())
        total += net
        vold, vnew = vertex_counts(kind, p, models)
        vtotal += vnew - vold
        good = (
            worst["out"] <= OUTWARD
            and worst["inn"] <= INWARD
            and worst["over"] <= 1e-6
            and not any(worst[k] for k in ("cop", "inv", "deg", "uniq", "rng"))
        )
        ok_all &= good
        smin, smax = min(sizes.values()), max(sizes.values())
        lines.append(
            f"{kind} | {len(per)} | {count} | {removed} | {smin}-{smax} | {net:+d} | {vold / len(per):.0f} | "
            f"{vnew / len(per):.0f} | {vnew - vold:+d} | {worst['out']:.3f} | "
            f"{worst['inn']:.3f} | {max(worst['over'], 0):.3f} | {worst['cop']} | {worst['inv']} | {worst['deg']} | "
            f"{worst['uniq']} | {worst['rng']} | {'通过' if good else '不通过'}"
        )
        for n_ in notes[-6:]:
            lines.append("    " + n_)
        if verbose:
            print(lines[-1 - len(notes[-6:])], flush=True)
    lines.append(f"合计净增显示三角形 {total:+d} / 预算 {BUDGET}")
    lines.append(f"合计新增唯一顶点 {vtotal:+d}（只报数，参考 {VERT_BUDGET}）")
    ok_all &= total <= BUDGET  # 顶点记录数只报数、不卡：owner 定「质量第一，体积不是理由」
    lines.append("全部通过" if ok_all else "存在不通过项")
    return ok_all, lines


def main():
    kinds = sys.argv[1:] or None
    ok, lines = run(kinds)
    text = "\n".join(lines) + "\n"
    print(text)
    if kinds is None:
        OUT.mkdir(parents=True, exist_ok=True)
        (OUT / "check.txt").write_text(text, encoding="utf8")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
