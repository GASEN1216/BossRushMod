"""望月川第三批美术 B 组精模的回归检查。A 组检查的薄封装：换成 B 组的类表与输出目录 Build/MoonwatchArt3-1216/models/b/。

检查项与 A 组相同（单位盒范围、面心唯一、同向共面重叠、各高度带轮廓、法线朝外、三角形非退化、净增三角形预算），
另按 Unity 合批网格的写法（float32 位置 + 8 位法线 + 8 位颜色）逐实例数唯一顶点记录，B 组新增只报数、不卡；
区别只有两处：类表与预算（B 组 ≤ 150,000），以及轮廓按该类全部实例逐轴最大的缩放计算——点到凸包的距离在
逐轴放大的度量下只增不减，所以这就是全部实例里的最坏值。任一项不过即非零退出。
"""

import hashlib
import pickle
import sys
from pathlib import Path

import numpy as np

import moonwatch_art3_modelcheck as check

ROOT = Path(__file__).resolve().parents[1]
EXPORT = check.EXPORT
OUT = ROOT / "Build/MoonwatchArt3-1216/models/b"
S = check.S
BUDGET = 150_000
VERT_BUDGET = 250_000  # B 组新增唯一顶点记录（包体按顶点记录长）
OUTWARD, INWARD = check.OUTWARD, check.INWARD
KINDS_B = (
    "柴火垛 树桩 竹篱菜畦 油桶垒的掩体 石桌石凳 托盘摞 废钢丝绳卷 自行车 打谷机 原木拒马 碎石袋矮墙 "
    "野杜鹃丛 鸡笼 竹编粮囤 禁猎告示牌 竹篓摞 翻在灰里的料车 晒菜竹匾架 晾网架 水缸 砖垛 渔具篓"
).split()


def load_protos(refresh=False):
    """B 组每类的原型（精模局部坐标）与全部实例。与 A 组 load_protos 同一读法，缓存在 B 组目录。"""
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
        if kind not in KINDS_B:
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
        e["variant"] = np.array([check.variant_of(t) for t in e["t"]])
        e["loot"] = e["tint"][:, 2] < 0.5
        assert np.allclose(e["A"][:, [0, 2], 1], 0), kind
    assert set(protos) == set(KINDS_B), set(KINDS_B) - set(protos)
    OUT.mkdir(parents=True, exist_ok=True)
    cache.write_bytes(pickle.dumps(dict(manifest=manifest_sha, version=2, protos=protos)))
    return protos


def contour(old, new, scale, slab=0.08):
    """按真实缩放逐高度带比较，判据与 A 组最初的 contour 相同、全高一律按 INWARD（B 组不放宽高处）。

    外凸：新几何在每带的点到原型同带凸包的距离。内缩：原型每带凸包的顶点到新几何凸包（本带与上下相邻带之并）
    的距离。超高：新几何最高点高出原型最高点的米数。
    """
    sx, sy, sz = scale
    lo = old[:, :, 1].min()
    top = old[:, :, 1].max()
    count = max(4, int(np.ceil((top - lo) * sy / slab)))
    edges = np.linspace(lo, top, count + 1)
    metric = np.array([sx, sz])
    po = check.slab_points(old, edges)
    pn = check.slab_points(new, edges)
    worst_out, worst_in, where_out, where_in = 0.0, 0.0, None, None
    for i, (a, b) in enumerate(zip(po, pn)):
        ha = check.hull2d(a * metric) if len(a) else np.zeros((0, 2))
        if len(b):
            d = check.outside(b * metric, ha).max()
            if d > worst_out:
                worst_out, where_out = d, (edges[i] - lo) * sy
        if len(ha):
            near = np.concatenate([pn[k] for k in range(max(0, i - 1), min(len(pn), i + 2))])
            hb = check.hull2d(near * metric) if len(near) else np.zeros((0, 2))
            d = check.outside(ha, hb).max()
            if d > worst_in:
                worst_in, where_in = d, (edges[i] - lo) * sy
    over = (new[:, :, 1].max() - top) * sy
    return worst_out, worst_in, over, where_out, where_in


def unique_records(tris, colors, A, t, tint, normals=None):
    """一个实例写进 Unity 合批网格的唯一顶点记录数：世界坐标 float32 + 8 位法线 + 8 位颜色，与
    moonwatch_art3.world_faces / rebuild_mesh 的去重同一口径。normals 为 None 时按面法线（精模），
    否则用原型自带的逐点法线（原型合批时的写法）。"""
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
    """该类全部实例逐轴最大的缩放（米 / 单位）。"""
    A = p["A"]
    return np.array([np.linalg.norm(A[:, :, 0], axis=1).max(), A[:, 1, 1].max(), np.linalg.norm(A[:, :, 2], axis=1).max()])


def run(kinds=None, verbose=True):
    import moonwatch_art3_models_b as models

    protos = load_protos()
    kinds = kinds or KINDS_B
    lines, ok_all, total, vtotal = [], True, 0, 0
    head = ("类别 | 实例 | 原面 | 删面 | 新面(min-max) | 单实例均面 | 净增 | 原顶点/实例 | 新顶点/实例 | 新增顶点 | "
            "外凸m | 内缩m | 超高m | 共面 | 翻面 | 退化 | 面心 | 范围 | 结论")
    lines.append(head)
    if verbose:
        print(head, flush=True)
    for kind in kinds:
        p = protos[kind]
        if kind not in models.PARTS_B:
            lines.append(f"{kind} | 未实现")
            ok_all = False
            continue
        count, pick = models.PARTS_B[kind]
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
            xyz, col = models.model_b(kind, v, loot)
            sizes[(v, loot)] = len(xyz)
            assert xyz.shape == col.shape == (len(xyz), 3, 3) and np.isfinite(col).all() and (col >= 0).all()
            full = np.concatenate([p["tris"][keep], xyz])
            rng = int(((xyz < box_lo) | (xyz > box_hi)).any(-1).any(-1).sum())
            uniq = len(full) - len(np.unique(np.round(full.mean(1), 7), axis=0))
            world = xyz * scale
            area2 = np.linalg.norm(np.cross(world[:, 1] - world[:, 0], world[:, 2] - world[:, 0]), axis=1)
            deg = int((area2 < 1e-6).sum())
            o, i_, over, wo, wi = contour(p["tris"], full, scale)
            cop = check.coplanar_overlaps(full, scale)
            inv = check.inverted_faces(full, scale)
            tag = f"v{v}{'L' if loot else ''}"
            if o > worst["out"]:
                worst["out"] = o
                if o > OUTWARD:
                    notes.append(f"{tag} 外凸 {o:.3f} m @ {wo:.2f} m")
            if i_ > worst["inn"]:
                worst["inn"] = i_
                if i_ > INWARD:
                    notes.append(f"{tag} 内缩 {i_:.3f} m @ {wi:.2f} m")
            worst["over"] = max(worst["over"], over)
            for key, val in (("cop", len(cop)), ("inv", len(inv)), ("deg", deg), ("uniq", uniq), ("rng", rng)):
                if val > worst[key]:
                    worst[key] = val
                    if key == "cop":
                        notes.append(f"{tag} 共面重叠 {cop[:4]}")
                    if key == "inv":
                        notes.append(f"{tag} 翻面 {inv[:8].tolist()}")
                    if key == "deg":
                        notes.append(f"{tag} 退化 {deg}")
        per = np.array([sizes[(int(v), bool(l))] for v, l in zip(p["variant"], p["loot"])])
        net = int((per - removed).sum())
        total += net
        # 唯一顶点记录：逐实例按 Unity 写法去重。原型用自带逐点法线，精模用面法线。
        vold = vnew = 0
        for A, t, tint, v, loot in zip(p["A"], p["t"], p["tint"], p["variant"], p["loot"]):
            vold += unique_records(p["tris"], p["colors"], A, t, tint, p["normals"])
            xyz, col = models.model_b(kind, int(v), bool(loot))
            vnew += unique_records(xyz, col, A, t, tint)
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
            f"{kind} | {len(per)} | {count} | {removed} | {smin}-{smax} | {per.mean():.0f} | {net:+d} | "
            f"{vold / len(per):.0f} | {vnew / len(per):.0f} | {vnew - vold:+d} | {worst['out']:.3f} | "
            f"{worst['inn']:.3f} | {max(worst['over'], 0):.3f} | {worst['cop']} | {worst['inv']} | {worst['deg']} | "
            f"{worst['uniq']} | {worst['rng']} | {'通过' if good else '不通过'}"
        )
        shown = notes[-6:]
        for n_ in shown:
            lines.append("    " + n_)
        if verbose:
            print("\n".join(lines[-1 - len(shown):]), flush=True)
    lines.append(f"合计净增显示三角形 {total:+d} / 预算 {BUDGET}")
    lines.append(f"合计新增唯一顶点 {vtotal:+d}（只报数，参考 {VERT_BUDGET}）")
    ok_all &= total <= BUDGET  # 顶点记录数只报数、不卡：owner 定「质量第一，体积不是理由」
    lines.append("全部通过" if ok_all else "存在不通过项")
    return ok_all, lines


def main():
    kinds = sys.argv[1:] or None
    ok, lines = run(kinds)
    text = "\n".join(lines) + "\n"
    print("\n".join(lines[-3:]))
    if kinds is None:
        OUT.mkdir(parents=True, exist_ok=True)
        (OUT / "check.txt").write_text(text, encoding="utf8")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
