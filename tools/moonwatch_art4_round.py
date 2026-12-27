"""art4：把八棱、十棱的「圆」件加圆。

桶、墩、柱、罐、筒仓原来每圈只有八个角，轮廓一格一格的。这里按连通块认出旋转体（每一层是一圈等角的点，可以带椭圆和剪切），
逐圈拟合成圆，按直径补到 16～60 棱；颜色、共面分层、归属照原来的扇区带过去。扇区颜色交替的（遮阳伞）不动：那是花纹。
"""
import math

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

SHRINK = .985                                             # 多边形外接圆 → 看起来一样大的圆


def sides(diameter):
    return 0 if diameter < .30 else 16 if diameter < 1.0 else 24 if diameter < 2.5 else 36 if diameter < 6 else 48 if diameter < 12 else 60


def levels(x, axis):
    """沿轴分层；一层里有两圈的按离心远近再分。返回 [(顶点号…)...]，不是旋转体就返回 None。"""
    t = x @ axis
    o = np.argsort(t)
    size = np.ptp(x, 0).max()
    cut = np.flatnonzero(np.diff(t[o]) > max(size * .004, .002)) + 1
    out = []
    for g in np.split(o, cut):
        if len(g) == 1:
            out.append(g)
            continue
        c = x[g].mean(0)
        r = np.linalg.norm(x[g] - c, axis=1)
        s = np.sort(r)
        low = s[1] if s[0] < np.median(r) * .3 and s[1] > s[0] * 3 + 1e-6 else s[0]   # 盖子的圆心不算一圈
        out.append(g if len(g) < 12 or s[-1] < low * 1.35 else (g, np.argsort(r)))
    flat = []

    def ring(g):                                          # 这一层圈上有几个点：盖子的圆心不算
        r = np.linalg.norm(x[g] - x[g].mean(0), axis=1)
        return len(g) - (len(g) >= 7 and r.min() < np.median(r) * .3)

    n = min((ring(g) for g in out if not isinstance(g, tuple) and len(g) >= 6), default=0)
    for g in out:
        if isinstance(g, tuple):
            g, o2 = g
            if n == 0 and len(g) % 2 == 0:
                n = len(g) // 2 if len(g) // 2 >= 6 else 0
            rest = g[o2]
            if n and len(rest) % n == 1:                   # 圆心也在这一层
                flat.append(rest[:1])
                rest = rest[1:]
            if not n or len(rest) % n:
                return None, 0
            flat += [rest[i:i + n] for i in range(0, len(rest), n)]
        elif n and len(g) == n + 1:                       # 一圈加圆心
            r = np.linalg.norm(x[g] - x[g].mean(0), axis=1)
            k = int(r.argmin())
            flat += [g[k:k + 1], np.delete(g, k)]
        elif len(g) in (1, n):
            flat.append(g)
        else:
            return None, 0
    return flat, n


def fit(x, tri):
    """x (nv,3)、tri (m,3) → (n, 每圈 [中心, u, v], 每个顶点的 (圈, 第几个))，认不出来返回 None。"""
    c = x.mean(0)
    axes = []
    val = np.bincount(tri.ravel(), minlength=len(x))
    for k in np.flatnonzero(val >= 6)[:4]:                # 盖心：绕它的一圈面法线就是轴
        f = tri[(tri == k).any(1)]
        nor = np.cross(x[f[:, 1]] - x[f[:, 0]], x[f[:, 2]] - x[f[:, 0]]).sum(0)
        if np.linalg.norm(nor) > 1e-9:
            axes.append(nor / np.linalg.norm(nor))
    axes += list(np.linalg.eigh(np.cov((x - c).T))[1].T)
    for a in axes:
        rings, n = levels(x, a)
        if not n or n > 24:
            continue
        ref = None
        info, where, ok = [], np.full((len(x), 2), -1, "i4"), True
        for g in rings:
            if len(g) == 1:
                where[g[0]] = len(info), -1
                info.append((x[g[0]], None, None))
                continue
            m = x[g].mean(0)
            d = x[g] - m
            if ref is None:
                u = d[0] - a * (d[0] @ a)
                ref = u / np.linalg.norm(u), None
                ref = ref[0], np.cross(a, ref[0])
            th = np.arctan2(d @ ref[1], d @ ref[0])
            o = np.argsort(th)
            g, th = g[o], th[o]
            first = int(np.argmin(np.abs((th + np.pi) % (2 * np.pi) - np.pi)))
            g = np.roll(g, -first)
            q = np.arange(n) / n * 2 * np.pi
            u, v = 2 / n * (np.cos(q)[:, None] * x[g]).sum(0), 2 / n * (np.sin(q)[:, None] * x[g]).sum(0)
            r = max(np.linalg.norm(u), np.linalg.norm(v))
            if min(np.linalg.norm(u), np.linalg.norm(v)) < r * .25 or np.abs(x[g] - m - np.cos(q)[:, None] * u - np.sin(q)[:, None] * v).max() > r * .035:
                ok = False
                break
            where[g] = np.stack([np.full(n, len(info)), np.arange(n)], 1)
            info.append((m, u, v))
        if ok and (where[:, 0] >= 0).all():
            return n, info, where
    return None


def rebuild(p, tint, n, info, where, tri):
    """→ (新三角 (k,3,3), 颜色 (k,3,3), 来自第几个原三角)；有认不出的面就返回 None。"""
    big = max(max(np.linalg.norm(u), np.linalg.norm(v)) for _, u, v in info if u is not None) * 2
    want = sides(big)
    k = int(math.ceil(want / n)) if want else 1
    if k < 2:
        return None
    r, i = where[tri, 0], where[tri, 1]
    seen = np.sqrt(np.clip(tint.mean(1), 0, 1))            # 看上去的明暗
    bands, poly = {}, {}
    for t in range(len(tri)):
        rr, ii = r[t], i[t]
        same = len(set(rr.tolist())) == 1
        if same:
            if info[rr[0]][1] is None:
                return None
            poly.setdefault(int(rr[0]), []).append(t)      # 没有圆心的盖：一圈里的三个点
            continue
        on = [(int(a), int(b), c) for c, (a, b) in enumerate(zip(rr, ii)) if b >= 0]
        rows = {}
        for a, b, c in on:
            rows.setdefault(a, []).append((b, c))
        pair = [a for a, q in rows.items() if len(q) == 2]
        if len(pair) != 1 or len(set(rr.tolist())) != 2:
            return None
        a = pair[0]
        b0, b1 = rows[a][0][0], rows[a][1][0]
        s = b0 if (b1 - b0) % n == 1 else b1 if (b0 - b1) % n == 1 else -1
        if s < 0:
            return None
        other = [int(q) for q in rr if q != a][0]
        if other in rows and rows[other][0][0] not in (s, (s + 1) % n):
            return None
        bands.setdefault((min(a, other), max(a, other)), {}).setdefault(s, []).append(t)
    for q in bands.values():                              # 花伞：相邻扇区明显两种颜色来回换
        if len(q) >= n - 1 and len(q) > 3:
            c = np.array([seen[q[e]].mean(0) for e in sorted(q)])
            if (np.abs(c - np.roll(c, 1, 0)).max(1) > .10).sum() > len(c) * .4:
                return None
    th = np.arange(n * k) / (n * k) * 2 * np.pi
    ring = [np.repeat(m[None], n * k, 0) if u is None else m + SHRINK * (np.cos(th)[:, None] * u + np.sin(th)[:, None] * v) for m, u, v in info]
    pos, col, src = [], [], []

    def put(points, colors, t):
        a, b, c = points
        want_ = np.cross(p[t][1] - p[t][0], p[t][2] - p[t][0])
        if np.cross(b - a, c - a) @ want_ < 0:
            points, colors = (a, c, b), (colors[0], colors[2], colors[1])
        pos.append(points)
        col.append(colors)
        src.append(t)

    for (a, b), q in bands.items():
        ca, cb = info[a][1] is None, info[b][1] is None
        tone = np.full((n, 2, 3), np.nan)
        for e, ts in q.items():
            for side_, g in enumerate((a, b)):
                on = r[ts] == g
                tone[e, side_] = tint[ts][on].mean(0)
        # 相邻两面只差一点点：那是逐面抖的明暗，连成渐变，不然加了棱还是一格一格
        near = np.sqrt(np.clip(tone, 0, 1))
        soft = not np.isnan(tone).any() and np.abs(near - np.roll(near, 1, 0)).max() < .10

        def shade(e, j, side_):
            if not soft:
                return tone[e, side_]
            f = e + j / k - .5
            h = int(math.floor(f))
            return tone[h % n, side_] * (1 - f + h) + tone[(h + 1) % n, side_] * (f - h)

        for e, ts in q.items():
            for j in range(k):
                x, y = (e * k + j) % (n * k), (e * k + j + 1) % (n * k)
                a0, a1, b0, b1 = shade(e, j, 0), shade(e, j + 1, 0), shade(e, j, 1), shade(e, j + 1, 1)
                if ca:
                    put((ring[b][x], ring[b][y], ring[a][0]), (b0, b1, (a0 + a1) / 2), ts[0])
                elif cb:
                    put((ring[a][x], ring[a][y], ring[b][0]), (a0, a1, (b0 + b1) / 2), ts[0])
                else:
                    put((ring[a][x], ring[a][y], ring[b][x]), (a0, a1, b0), ts[0])
                    put((ring[a][y], ring[b][y], ring[b][x]), (a1, b1, b0), ts[-1])
    for a, ts in poly.items():
        if len(ts) < n - 2:
            return None
        m, c = info[a][0], tint[ts].mean((0, 1))
        for x in range(n * k):
            put((ring[a][x], ring[a][(x + 1) % (n * k)], m), (c, c, c), ts[0])
    return np.array(pos), np.array(col), np.array(src)


def smooth(p, tint, layer, rule, obj, pair_edges, tally=None):
    """refine 之前跑：p、tint (m,3,3)，layer、rule、obj (m,)。返回同样的五样。"""
    m = len(p)
    q = np.rint(p.reshape(-1, 3) * 2000).astype("i8")
    q -= q.min(0)
    span = q.max(0) + 1
    _, vid = np.unique(q[:, 0] * span[1] * span[2] + q[:, 1] * span[2] + q[:, 2], return_inverse=True)
    vid = vid.reshape(-1, 3).astype("i8")
    n = int(vid.max()) + 1
    _, o = np.unique(obj, return_inverse=True)
    a, b = vid.ravel(), vid[:, [1, 2, 0]].ravel()
    key = np.minimum(a, b) * n + np.maximum(a, b) + np.repeat(o, 3).astype("i8") * n * n
    near, side = np.full((m, 3), -1, "i4"), np.zeros((m, 3), "i4")
    pair_edges(key, np.argsort(key, kind="stable"), a, n, near, side)
    i, k = np.nonzero(near >= 0)
    count, lab = connected_components(coo_matrix((np.ones(len(i), "i1"), (i, near[i, k])), shape=(m, m)), False)
    size = np.bincount(lab, minlength=count)
    order, start = np.argsort(lab, kind="stable"), np.r_[0, np.cumsum(size)]
    # 先用便宜的条件筛：大小合适、有顶点连着六个以上的面或面数是整圈
    lo = np.full((count, 3), np.inf)
    hi = np.full((count, 3), -np.inf)
    np.minimum.at(lo, lab, p.min(1))
    np.maximum.at(hi, lab, p.max(1))
    ext = np.sort(hi - lo, 1)
    gone = np.zeros(m, bool)
    fresh = []
    for g in np.flatnonzero((size >= 12) & (size <= 700) & (ext[:, 1] >= .28)):
        tri = order[start[g]:start[g + 1]]
        u, back = np.unique(vid[tri], return_inverse=True)
        back = back.reshape(-1, 3)
        if len(u) < 9 or len(u) > 420:
            continue
        x = np.zeros((len(u), 3))
        x[back.ravel()] = p[tri].reshape(-1, 3)
        found = fit(x, back)
        if found is None:
            continue
        new = rebuild(p[tri].astype("f8"), tint[tri].astype("f8"), *found, back)
        if tally is not None:
            tally[(found[0], len(tri), "ok" if new is not None else "no")] = tally.get((found[0], len(tri), "ok" if new is not None else "no"), 0) + 1
        if new is None:
            continue
        gone[tri] = True
        fresh.append((new[0].astype("f4"), new[1].astype("f4"), tri[new[2]]))
    if not fresh:
        return p, tint, layer, rule, obj, 0, 0
    src = np.concatenate([f[2] for f in fresh])
    keep = ~gone
    cat = lambda a, b: np.concatenate([a[keep], b])
    return (cat(p, np.concatenate([f[0] for f in fresh]).astype(p.dtype)), cat(tint, np.concatenate([f[1] for f in fresh]).astype(tint.dtype)), cat(layer, layer[src]), cat(rule, rule[src]), cat(obj, obj[src]), len(fresh), len(src) - int(gone.sum()))
