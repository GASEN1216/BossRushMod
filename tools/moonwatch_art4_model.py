"""art4 第三步：重写所有不带贴图的显示网格。

  换造型   草垛、沙袋、树、石头、灌木……整件换成 moonwatch_art4_kinds / _nature 里的新造型
  重铺     平屋顶、坝顶、楼面换成一条条一格格真铺上去的料（moonwatch_art4_covers）
  留下的件 圆柱、圆角面的法线抹顺，方正的棱保持硬；共面三角并成四边面，写棱边坐标（着色器据此做倒角和磨损）
  每一块   材质类别、纹理走向（木纹顺长边、瓦垄顺坡）、随机数（同款摆一排深浅也不同）
输出 model_v.bin（出击包的 24 字节顶点）、model_t.bin、model.pkl。normal.w 先写满，由 light 步填天光遮蔽。

uv0 编码（半精度正好精确）：u = 4·(类别 + 32·走向低 3 位) + 1 + eu，v = 4·(随机数 0..31 + 32·走向高 3 位) + 1 + ev。
走向 0..61 = 水平朝向（π/62 一档），63 = 竖直。颜色存平方根，暗部不断层；着色器里平方还原。
"""
import json
import pickle
import shutil
import time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numba as nb
import numpy as np
from scipy.spatial import cKDTree

import moonwatch_art as art
import moonwatch_art4 as art4
import moonwatch_art4_classes as classes
import moonwatch_art4_covers as covers
import moonwatch_art4_kinds as kinds
import moonwatch_art4_nature as nature
import moonwatch_art4_rooms as rooms
import moonwatch_art4_round as rounding
import moonwatch_art4_shapes as S

VERTICAL = 63
FACES = np.dtype([("v", art.RECORD, 3)])


# ---------------------------------------------------------------- 拓扑
@nb.njit(cache=True)
def pair_edges(key, order, start, n, near, side):
    """同一条边上方向相反的两个三角互相登记；一条边上挤着好几件时取编号最近的（同一个盒子的面挨着写）。"""
    m = order.shape[0]
    i = 0
    while i < m:
        j = i + 1
        while j < m and key[order[j]] == key[order[i]]:
            j += 1
        for p in range(i, j):
            a = order[p]
            if near[a // 3, a % 3] >= 0:
                continue
            best, gap = -1, 1 << 30
            for q in range(i, j):
                b = order[q]
                if q == p or near[b // 3, b % 3] >= 0 or start[a] == start[b] or a // 3 == b // 3:
                    continue
                d = abs(a // 3 - b // 3)
                if d < gap:
                    best, gap = b, d
            if best >= 0:
                near[a // 3, a % 3], side[a // 3, a % 3] = best // 3, best % 3
                near[best // 3, best % 3], side[best // 3, best % 3] = a // 3, a % 3
        i = j


@nb.njit(cache=True)
def find(parent, i):
    while parent[i] != i:
        parent[i] = parent[parent[i]]
        i = parent[i]
    return i


@nb.njit(cache=True)
def link(near, side, normal, area, tone, smooth, flat, wide):
    """返回：每条边是否硬棱、顶角的光滑组、共面组、连通块。"""
    m = near.shape[0]
    hard = np.ones((m, 3), np.bool_)
    corner, plane, piece = np.arange(3 * m, dtype=np.int32), np.arange(m, dtype=np.int32), np.arange(m, dtype=np.int32)
    for t in range(m):
        for k in range(3):
            o = near[t, k]
            if o < 0:
                continue
            q = side[t, k]
            a, b = find(piece, t), find(piece, o)
            if a != b:
                piece[max(a, b)] = min(a, b)
            if o < t:
                continue
            d = normal[t, 0] * normal[o, 0] + normal[t, 1] * normal[o, 1] + normal[t, 2] * normal[o, 2]
            same = d > flat
            ok = same or d > smooth
            # 屋面、台面这类大块之间的折线保留硬边
            if ok and not same and min(area[t], area[o]) > wide and d < .94:
                ok = False
            if not ok:
                continue
            hard[t, k] = hard[o, q] = False
            for x, y in ((3 * t + k, 3 * o + (q + 1) % 3), (3 * t + (k + 1) % 3, 3 * o + q)):
                x, y = find(corner, x), find(corner, y)
                if x != y:
                    corner[max(x, y)] = min(x, y)
            if same and tone[t] == tone[o]:
                a, b = find(plane, t), find(plane, o)
                if a != b:
                    plane[max(a, b)] = min(a, b)
    for i in range(3 * m):
        corner[i] = find(corner, i)
    for i in range(m):
        plane[i], piece[i] = find(plane, i), find(piece, i)
    return hard, corner, plane, piece


@nb.njit(cache=True)
def soften(p, face, area, corner):
    """光滑组法线：按面积 × 夹角加权，大面压过倒角面，平处仍平、棱上过渡。"""
    m = p.shape[0]
    total = np.zeros((3 * m, 3), np.float64)
    for t in range(m):
        for k in range(3):
            a, b, c = p[t, k], p[t, (k + 1) % 3], p[t, (k + 2) % 3]
            u, v = b - a, c - a
            w = np.sqrt((u * u).sum() * (v * v).sum())
            ang = np.arccos(min(max((u * v).sum() / max(w, 1e-12), -1.0), 1.0))
            total[corner[3 * t + k]] += face[t] * (area[t] * ang)
    out = np.empty((m, 3, 3), np.float32)
    for t in range(m):
        for k in range(3):
            n = total[corner[3 * t + k]]
            l = np.sqrt((n * n).sum())
            out[t, k] = n / l if l > 1e-12 else face[t]
    return out


@nb.njit(cache=True)
def edge_codes(near, side, hard, plane, count, p):
    """棱边坐标：四边面四角 0/1，只给硬棱那几边；单个三角给最长的两条硬棱。"""
    m = near.shape[0]
    e = np.full((m, 3, 2), .5, np.float32)
    for t in range(m):
        g = plane[t]
        if count[g] == 1:
            size = np.zeros(3)
            for k in range(3):
                d = p[t, (k + 1) % 3] - p[t, k]
                size[k] = (d * d).sum() if hard[t, k] else -1.0
            for c in range(2):
                k = int(np.argmax(size))
                if size[k] < 0:
                    break
                e[t, k, c] = e[t, (k + 1) % 3, c] = 0.0
                size[k] = -1.0
        elif count[g] == 2 and t == g:
            for k in range(3):
                o = near[t, k]
                if o >= 0 and o != t and plane[o] == g:
                    q = side[t, k]
                    left, right = hard[t, (k + 1) % 3], hard[o, (q + 1) % 3]
                    low, high = hard[t, (k + 2) % 3], hard[o, (q + 2) % 3]
                    x0, x1 = 0.0 if left else .5, 1.0 if right else .5
                    y0, y1 = 0.0 if low else .5, 1.0 if high else .5
                    # P0 = t 的对角，P1 = 共享边起点，P2 = o 的对角，P3 = 共享边终点
                    e[t, (k + 2) % 3] = x0, y0
                    e[t, k] = x1, y0
                    e[t, (k + 1) % 3] = x0, y1
                    e[o, (q + 2) % 3] = x1, y1
                    e[o, (q + 1) % 3] = x1, y0
                    e[o, q] = x0, y1
                    break
    return e


@nb.njit(cache=True)
def caps(near, hard, plane, count, p, face, limit):
    """圆桶盖、圆木端面这类多边形：从中心重新扇开，外圈才能有棱边坐标。返回要删的三角、新三角的（组、边）。"""
    m = near.shape[0]
    centre = np.zeros((m, 3))
    rim = np.zeros(m, np.int32)
    bad = np.zeros(m, np.bool_)
    for t in range(m):
        g = plane[t]
        if count[g] < 3 or count[g] > limit:
            bad[g] = True
            continue
        for k in range(3):
            o = near[t, k]
            if o < 0 or plane[o] != g:
                rim[g] += 1
                centre[g] += p[t, k]
                if not hard[t, k]:
                    bad[g] = True
    for g in range(m):
        if not bad[g] and rim[g] == count[g] + 2:
            centre[g] /= rim[g]
        else:
            bad[g] = True
    for t in range(m):
        g = plane[t]
        if bad[g]:
            continue
        for k in range(3):
            o = near[t, k]
            if o < 0 or plane[o] != g:
                a, b = p[t, k], p[t, (k + 1) % 3]
                u, v = b - a, centre[g] - a
                x = u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]
                if x[0] * face[t, 0] + x[1] * face[t, 1] + x[2] * face[t, 2] <= 1e-9:
                    bad[g] = True
    total = 0
    for g in range(m):
        if plane[g] == g and not bad[g]:
            total += rim[g]
    owner, edge = np.empty(total, np.int32), np.empty(total, np.int32)
    n = 0
    gone = np.zeros(m, np.bool_)
    for t in range(m):
        g = plane[t]
        if bad[g]:
            continue
        gone[t] = True
        for k in range(3):
            o = near[t, k]
            if o < 0 or plane[o] != g:
                owner[n], edge[n] = t, k
                n += 1
    return gone, centre, owner[:n], edge[:n]


@nb.njit(cache=True)
def spread(piece, p, area, n):
    """每一块的重心与协方差（按面积加权）。"""
    w, c, s = np.zeros(n), np.zeros((n, 3)), np.zeros((n, 3, 3))
    for t in range(p.shape[0]):
        g = piece[t]
        for k in range(3):
            w[g] += area[t]
            c[g] += p[t, k] * area[t]
    for g in range(n):
        c[g] /= max(w[g], 1e-12)
    for t in range(p.shape[0]):
        g = piece[t]
        for k in range(3):
            d = p[t, k] - c[g]
            for i in range(3):
                for j in range(3):
                    s[g, i, j] += area[t] * d[i] * d[j]
    return w, c, s


@nb.njit(cache=True)
def fingerprint(raw):
    h = np.empty(raw.shape[0], np.uint64)
    for i in range(raw.shape[0]):
        x = np.uint64(0)
        for k in range(raw.shape[1]):
            q = raw[i, k] * np.uint64(0x9E3779B97F4A7C15)
            q ^= q >> np.uint64(29)
            x = (x ^ q) * np.uint64(0xC2B2AE3D27D4EB4F)
            x ^= x >> np.uint64(32)
        h[i] = x
    return h


def weld(records):
    """完全相同的 24 字节顶点并成一个。"""
    raw = records.view("<u8").reshape(-1, 3)
    _, first, index = np.unique(fingerprint(raw), return_index=True, return_inverse=True)
    assert (raw[first[index]] == raw).all(), "顶点指纹相撞"
    return records[first], index.reshape(-1, 3)


def codes(cls, angle, seed, e):
    """→ 半精度 uv。"""
    out = np.empty(e.shape, "<f2")
    out[..., 0] = 4 * (cls.astype("i4") + 32 * (angle.astype("i4") & 7)) + 1 + e[..., 0]
    out[..., 1] = 4 * (seed.astype("i4") + 32 * (angle.astype("i4") >> 3)) + 1 + e[..., 1]
    return out


def heading(x, z):
    return (np.rint((np.arctan2(z, x) % np.pi) / np.pi * 62) % 62).astype("u1")


# ---------------------------------------------------------------- 留下的件
def refine(p, tint, layer, rule, rules, obj, piece_salt):
    """p (m,3,3)；tint (m,3,3) 线性；layer (m,)；rule 每面的规则号；obj 每面的物体号。→ RECORD (n,3)。"""
    m = len(p)
    q = np.rint(p.reshape(-1, 3) * 2000).astype("i8")
    q -= q.min(0)
    span = q.max(0) + 1
    _, vid = np.unique(q[:, 0] * span[1] * span[2] + q[:, 1] * span[2] + q[:, 2], return_inverse=True)
    vid = vid.reshape(-1, 3).astype("i8")
    cross = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]).astype("f8")
    length = np.linalg.norm(cross, axis=1)
    fine = (length > 1e-10) & (vid[:, 0] != vid[:, 1]) & (vid[:, 1] != vid[:, 2]) & (vid[:, 2] != vid[:, 0])
    if not fine.all():
        p, tint, layer, rule, obj, vid, cross, length = (a[fine] for a in (p, tint, layer, rule, obj, vid, cross, length))
        m = len(p)
    face, area = cross / length[:, None], length / 2
    a, b = vid.ravel(), vid[:, [1, 2, 0]].ravel()
    n = int(vid.max()) + 1
    _, o = np.unique(obj, return_inverse=True)
    key = (np.minimum(a, b) * n + np.maximum(a, b)) + np.repeat(o, 3).astype("i8") * n * n
    assert float(o.max() + 1) * n * n < 9e18
    near, side = np.full((m, 3), -1, "i4"), np.zeros((m, 3), "i4")
    pair_edges(key, np.argsort(key, kind="stable"), a, n, near, side)
    srgb = nature.srgb(tint[:, 0])
    code = np.rint(srgb * 31).astype("i4")
    code = code[:, 0] << 10 | code[:, 1] << 5 | code[:, 2]
    tone = (code.astype("i8") << 8) | layer
    hard, corner, plane, piece = link(near, side, face, area, tone, np.cos(np.radians(52)), np.cos(np.radians(1.2)), 3.0)
    normal = soften(p.astype("f8"), face, area, corner)
    count = np.bincount(plane, minlength=m)
    e = edge_codes(near, side, hard, plane, count, p.astype("f8"))
    # 类别
    combo, back = np.unique(rule.astype("i8") << 16 | code, return_inverse=True)
    cls = np.array([classes.pick(rules[c >> 16], int(c & 0x7FFF)) for c in combo], "u1")[back]
    tint = tint * np.array([classes.tone(rules[c >> 16], int(c & 0x7FFF)) for c in combo], "f4")[back][:, None]
    # 每一块的走向与随机数
    ids, piece = np.unique(piece, return_inverse=True)
    w, c, s = spread(piece.astype("i4"), p.astype("f8"), area, len(ids))
    axis = np.linalg.eigh(s / np.maximum(w, 1e-12)[:, None, None] + np.eye(3) * 1e-12)[1][:, :, 2]
    angle = np.where(np.abs(axis[:, 1]) > .8, VERTICAL, heading(axis[:, 0], axis[:, 2])).astype("u1")
    dice = nature.hash01(c[:, 0], c[:, 2], piece_salt) * 31.99
    seed = np.floor(np.abs(dice) % 32).astype("u1")
    turn = angle[piece]
    # 瓦、铁皮屋面：垄顺着坡走；墙上的铁皮竖着
    ribbed = np.isin(cls, (S.SHEET, S.ROOFTILE))
    slope = ribbed & (np.abs(face[:, 1]) < .995) & (np.abs(face[:, 1]) > .35)
    turn = np.where(slope, heading(face[:, 0], face[:, 2]), np.where(ribbed & (np.abs(face[:, 1]) <= .35), VERTICAL, turn)).astype("u1")
    # 圆盖重新扇开
    gone, centre, owner, edge = caps(near, hard, plane, count.astype("i4"), p.astype("f8"), face, 30)
    keep = ~gone
    out = [pack(p[keep], normal[keep], tint[keep], layer[keep], cls[keep], turn[keep], seed[piece][keep], e[keep])]
    if len(owner):
        i, j, g = edge, (edge + 1) % 3, plane[owner]
        mid = np.repeat(np.array([[[0, .5], [0, .5], [.5, .5]]], "f4"), len(owner), 0)
        out.append(pack(np.stack([p[owner, i], p[owner, j], centre[g].astype("f4")], 1), np.stack([normal[owner, i], normal[owner, j], face[owner].astype("f4")], 1),
                        np.stack([tint[owner, i], tint[owner, j], tint[owner].mean(1)], 1), layer[owner], cls[owner], turn[owner], seed[piece][owner], mid))
    return np.concatenate(out)


def pack(p, normal, tint, layer, cls, angle, seed, e):
    out = np.zeros((len(p), 3), art.RECORD)
    out["pos"] = p
    out["normal"][..., :3] = np.rint(np.clip(normal, -1, 1) * 127)
    out["normal"][..., 3] = 127
    out["color"][..., :3] = np.rint(np.sqrt(np.clip(tint, 0, 1)) * 255)
    out["color"][..., 3] = layer[:, None]
    out["uv"] = codes(cls[:, None], angle[:, None], seed[:, None], e)
    return out


FINE = .8                                                # 副图地面的格子边长（米）


def dice_floor(faces):
    """档案库、放映厅整层地面只有两个大三角，天光遮蔽是逐顶点的，架子和箱子脚下没地方压暗：把大块平地切细。
    只按边长决定切不切，两边共用的边切法一样，不留缝；棱边坐标是线性的，取中点就是原来的值。"""
    pos = faces["pos"].astype("f8")
    side = np.linalg.norm(pos - pos[:, [1, 2, 0]], axis=2)
    n = np.cross(pos[:, 1] - pos[:, 0], pos[:, 2] - pos[:, 0])
    big = (pos[:, :, 0].min(1) > WEST + 5) & (side.max(1) > 3) & (n[:, 1] > .95 * np.linalg.norm(n, axis=1)) & (n[:, 1] > 4)
    if not big.any():
        return faces

    def middle(a, b):
        c = a.copy()
        c["pos"] = (a["pos"] + b["pos"]) / 2
        c["uv"] = (a["uv"] + b["uv"]) / 2
        for name in ("color", "normal"):
            c[name] = ((a[name].astype("i2") + b[name]) // 2).astype(a[name].dtype)
        return c

    done, todo = [faces[~big]], faces[big]
    while len(todo):
        pos = todo["pos"].astype("f8")
        side = np.linalg.norm(pos - pos[:, [1, 2, 0]], axis=2)
        far = side.argmax(1)
        small = side[np.arange(len(todo)), far] <= FINE
        done.append(todo[small])
        todo, side = todo[~small], side[~small]
        if not len(todo):
            break
        cut = side > FINE
        a, b, c = todo[:, 0], todo[:, 1], todo[:, 2]
        ab, bc, ca = middle(a, b), middle(b, c), middle(c, a)
        rows = []
        for k in range(1, 8):
            w = (cut[:, 0] * 1 + cut[:, 1] * 2 + cut[:, 2] * 4) == k
            if not w.any():
                continue
            v = {"a": a[w], "b": b[w], "c": c[w], "p": ab[w], "q": bc[w], "r": ca[w]}
            for t in {1: ("apc", "pbc"), 2: ("abq", "aqc"), 4: ("abr", "rbc"), 3: ("apc", "pbq", "pqc"), 6: ("abq", "aqr", "rqc"), 5: ("apr", "pbr", "rbc"),
                      7: ("apr", "pbq", "rqc", "pqr")}[k]:
                rows.append(np.stack([v[x] for x in t], 1))
        todo = np.concatenate(rows)
    return np.concatenate(done)


DIRECTED = np.array([S.METAL, S.WOOD, S.BOARD, S.STRAW, S.BARK, S.SHEET, S.PLANKS, S.ROOFTILE])      # 有走向的材质，和着色器的 MW_DIRECTED 一致


@nb.njit(cache=True)
def islands(vid, n):
    """顶点相连的三角归一块。"""
    parent = np.arange(n)
    for t in range(vid.shape[0]):
        a = find(parent, vid[t, 0])
        for k in (1, 2):
            b = find(parent, vid[t, k])
            if a != b:
                parent[max(a, b)] = min(a, b)
                a = min(a, b)
    out = np.empty(vid.shape[0], np.int64)
    for t in range(vid.shape[0]):
        out[t] = find(parent, vid[t, 0])
    return out


def grains(q, seed, angle):
    """新造型逐块的木纹走向和随机数：一块板顺自己的长边，两块板取贴图的不同位置、深浅也不同。→ 每面 (随机数, 走向)。"""
    cls = q.cls[q.tri[:, 0]]
    dice, turn = np.full(len(cls), seed, "u1"), np.full(len(cls), angle, "u1")
    pick = np.isin(cls, DIRECTED)
    if not pick.any():
        return dice, turn
    p, cls = q.pos[q.tri[pick]].astype("f8"), cls[pick]
    k = np.rint(p.reshape(-1, 3) * 1000).astype("i8")
    k -= k.min(0)
    span = k.max(0) + 1
    _, vid = np.unique((k[:, 0] * span[1] + k[:, 1]) * span[2] + k[:, 2], return_inverse=True)
    _, piece = np.unique(islands(vid.reshape(-1, 3).astype("i8"), int(vid.max()) + 1), return_inverse=True)
    n = int(piece.max()) + 1
    cross = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    area = np.linalg.norm(cross, axis=1)
    face = cross / np.maximum(area, 1e-12)[:, None]
    w, _, s = spread(piece.astype("i4"), p, area, n)
    value, axis = np.linalg.eigh(s / np.maximum(w, 1e-12)[:, None, None] + np.eye(3) * 1e-12)
    long_ = axis[:, :, 2]
    way = np.where(np.abs(long_[:, 1]) > .8, VERTICAL, heading(long_[:, 0], long_[:, 2])).astype("u1")
    # 没有长边的：立着的圆桶、木桩竖着走，方板随整件
    blunt = value[:, 1] > .72 * value[:, 2]
    flat = (np.abs(axis[:, 1, 1]) < .3) & (np.abs(axis[:, 1, 2]) < .3)
    drum = flat & (np.bincount(piece, area * (np.abs(face[:, 1]) < .5), n) > .5 * np.bincount(piece, area, n))
    way = np.where(blunt, np.where(drum, VERTICAL, angle), way).astype("u1")[piece]
    ribbed = np.isin(cls, (S.SHEET, S.ROOFTILE))
    up = np.abs(face[:, 1])
    turn[pick] = np.where(ribbed & (up < .995) & (up > .35), heading(face[:, 0], face[:, 2]), np.where(ribbed & (up <= .35), VERTICAL, way))
    dice[pick] = (seed + piece * 11) % 32
    return dice, turn


def pack_shape(q, seed, angle):
    """新造型 → RECORD (n,3)：法线与明暗已画好，没有棱边坐标。随机数、走向是整件一个或每面一个。"""
    t = q.tri
    seed, angle = (np.broadcast_to(np.asarray(k, "u1")[..., None], t.shape) for k in (seed, angle))
    # 世界坐标下的绕序：法线朝外
    out = np.zeros((len(t), 3), art.RECORD)
    out["pos"] = q.pos[t]
    out["normal"][..., :3] = np.rint(np.clip(q.normal[t], -1, 1) * 127)
    out["normal"][..., 3] = 127
    out["color"][..., :3] = np.rint(np.sqrt(np.clip(q.tint[t], 0, 1)) * 255)
    out["color"][..., 3] = 255
    out["uv"] = codes(q.cls[t], angle, seed, np.full((*t.shape, 2), .5, "f4"))
    return out


# ---------------------------------------------------------------- 认件
def shape_type(r):
    """导出里的山石植被：返回 rock / bamboo / cone / drum，不是就返回空。"""
    if r["kind"] or r["model"] or not r["path"].startswith("Moonwatch.Surface/片区"):
        return ""
    p = r["path"].split("/")
    if "/地貌" in r["path"]:
        return "bamboo" if "/bamboo/" in r["path"] else "rock"
    tail = p[-1].split(".")[-1] if "." in p[-1] else ""
    if tail in ("rock", "bamboo") or tail in ("cone", "drum") and p[3].split(".")[0] in ("片区", "boundary"):
        return tail
    if tail == "cone" and ("林冠栈道" in r["path"] or "field-fill" in p[-1]):      # 栈道靠着的大杉树、野地里零星的几棵：登记过颜色的才是树冠
        return tail
    if tail == "drum" and "林冠栈道" in r["path"] and np.linalg.norm(r["matrix"][:3, 1]) * (r["high"][1] - r["low"][1]) > 5:
        return tail
    return ""


def zone_of(r):
    p = r["path"].split("/")
    return p[2].split(".")[0] if len(p) > 2 and p[1] == "片区" and p[2].split(".")[0] in ("W", "E", "S", "SE", "SW") else ""


def rule_of(r):
    if r["kind"]:
        return classes.FAMILY.get(r["kind"], "wood")
    p = r["path"].split("/")
    semantic = r["semantic"] or "structure"
    # 油站雨棚写在厂区杂件里：离地五米以上的大平板按屋顶算
    if semantic == "structure" and r["path"].endswith("Plant/Plant.box"):
        size = np.linalg.norm(r["matrix"][:3, :3], axis=0) * (np.asarray(r["high"]) - np.asarray(r["low"]))
        if size[0] * size[2] > 30 and size[1] < .8 and r["matrix"][1, 3] > 5.5:
            semantic = "roof"
    if r["semantic"] == "floor" and 1230 < r["matrix"][0, 3] < 1320 and r["matrix"][1, 3] > .6:
        size = np.linalg.norm(r["matrix"][:3, :3], axis=0) * (np.asarray(r["high"]) - np.asarray(r["low"]))
        if size[0] * size[2] > 40:
            semantic = "shelf"
    if semantic == "structure" and r["path"].endswith("片区/W.box") and np.abs(np.asarray(r["color"][:3], "f8") - (.558, .672, .716)).max() < .02:
        semantic = "grate"                          # 钢格栅底下的浅蓝底板：看着是一条刺眼的白板，改成往下看的暗处
    wild = "/地貌" in r["path"] or "/pin" in r["path"] or r["semantic"] == "structure" and ("/boundary" in r["path"] or len(p) > 3 and p[3].split(".")[0] == "片区")
    return (semantic, zone_of(r), bool(wild))


def jobs(inst):
    """要整件换掉的：每个物体一条 → (物体号, 造好的 Shape 的函数)。"""
    obj = np.full(len(inst), -1, "i4")
    table, out = {}, []
    for i, r in enumerate(inst):
        if r["hits"] == 0:
            continue
        pos = r["matrix"][:3, 3]
        what = covers.style(r)
        if what and what[0] == "drop":
            obj[i] = len(out)
            out.append(("drop", what))
            continue
        if what:
            obj[i] = len(out)
            out.append(("cover", what, r["matrix"], (np.asarray(r["low"], "f8"), np.asarray(r["high"], "f8")), None, (False,) * 4))
            continue
        if r["kind"]:
            key = (r["kind"], *np.round(pos, 2))
            if key not in table:
                name = kinds.swap(r["kind"], float(nature.hash01(pos[:1], pos[2:], 21)[0]))
                table[key] = len(out) if name in kinds.BUILD else -1
                if name in kinds.BUILD:
                    out.append(("kind", name, r["matrix"], None, r["kind"] + "/" + name))
            if table[key] >= 0:
                obj[i] = table[key]
                continue
        ty = shape_type(r)
        if not ty:
            continue
        code = int(nature.hexes(np.asarray(r["color"], "f8")[None])[0])
        row = NEAR.setdefault((ty, code), nature.near(ty, code))
        if row is None:
            continue
        obj[i] = len(out)
        out.append(("nature", row, r["matrix"], (r["low"], r["high"]), zone_of(r) or "CORE"))
    layered(out)
    settled(out)
    return obj, out


def settled(out):
    """同一片的石头收到相近的颜色：原来深蓝黑的和米白的深浅差三倍，叠在一起像两种东西拼的。留四成多的差别，堆里还分得出前后。"""
    zones = {}
    for k, j in enumerate(out):
        if j[0] == "nature" and j[1][0] == "rock":
            zones.setdefault(j[4], []).append(k)
    for rows in zones.values():
        tone = np.log(np.maximum([out[k][1][1] for k in rows], 1e-3))
        mean = tone.mean(0)
        for k, t in zip(rows, tone):
            out[k] = (out[k][0], ("rock", np.exp(mean + (t - mean) * .42))) + out[k][2:]


def layered(out):
    """一棵针叶树是几层圆锥摞起来的，只有最上面那层要尖顶，其余的会从上一层里戳出来。"""
    rows = [k for k, j in enumerate(out) if j[0] == "nature" and j[1][0] == "tier"]
    if not rows:
        return
    at = np.array([out[k][2][:3, 3] for k in rows])
    wide = np.array([np.linalg.norm(out[k][2][:3, 0]) * (out[k][3][1][0] - out[k][3][0][0]) for k in rows])
    tree = cKDTree(at[:, [0, 2]])
    for i, k in enumerate(rows):
        near = [j for j in tree.query_ball_point(at[i, [0, 2]], wide[i] * .22) if .05 < at[j, 1] - at[i, 1] < wide[i] * 1.6]
        if near:
            out[k] = (out[k][0], ("skirt", out[k][1][1])) + out[k][2:]


NEAR = {}
FIT = json.loads(Path(__file__).with_name("moonwatch_art4_fit.json").read_text(encoding="utf8")) if Path(__file__).with_name("moonwatch_art4_fit.json").exists() else {}


def fitted(q, v):
    """转 v[0] 度、三轴缩放 v[1:4]、水平挪 v[4:6]：让新造型和原来的碰撞对齐，由 moonwatch_art4_fit.py --solve 求出来。"""
    c, d = np.cos(np.radians(v[0])), np.sin(np.radians(v[0]))
    turn, scale = np.array([[c, 0, -d], [0, 1, 0], [d, 0, c]]), np.array(v[1:4])
    return q._replace(pos=q.pos @ turn * scale + [v[4], 0, v[5]], normal=S.unit(q.normal @ turn / scale))


def make(job, raw=False, *, legacy_covers=False):
    """→ (Shape 世界坐标, 随机数, 走向)，后两样是整件一个或每面一个。raw：不套和碰撞对齐的那组数。"""
    sort, what, m, box, zone = job
    pos = m[:3, 3]
    dice = lambda salt: float(nature.hash01(np.array([pos[0]]), np.array([pos[2] + pos[1] * .37]), salt)[0])
    seed = int(dice(1) * 1e6)
    a = m[:3, :3]
    if sort == "kind":
        size = np.linalg.norm(a, axis=0)
        q = kinds.BUILD[what](size, seed)
        if zone in FIT and not raw:
            q = fitted(q, FIT[zone])
        turn = a / size
        world = (q.pos - [0, size[1] / 2, 0]) @ turn.T + pos      # 造型以底面中心为原点，原件的矩阵原点在盒子正中
        foot = ((world - pos) @ np.linalg.inv(turn).T)[:, 1].min() + size[1] / 2        # 要踩在原来的地面上：悬空、陷进去都不许
        assert -.35 * size[1] - .12 < foot < .12 * size[1] + .06, (what, "离地", round(float(foot), 2), size)
        normal = S.unit(q.normal @ np.linalg.inv(turn))   # 随坡摆的件矩阵带剪切
        long_ = turn[:, 0] if size[0] >= size[2] else turn[:, 2]
        q = q._replace(pos=world, normal=normal)
        if not raw and not legacy_covers and what in ("铁皮营区围挡", "小轿车"):
            from moonwatch_art4_coverfit import fit_cover
            q = fit_cover(job, q)
        return (q, *grains(q, int(dice(7) * 31.99), VERTICAL if what == "草垛" else int(heading(long_[0], long_[2]))))
    name, color = what
    low, high = box
    size = np.linalg.norm(a, axis=0) * (high - low)
    q = nature.build(name, size, seed)
    world = (q.pos * (high - low) + (high + low) / 2) @ a.T + pos
    normal = S.unit(q.normal / (high - low) @ np.linalg.inv(a))
    tint = q.tint * color * (.92 + .20 * dice(5))
    if name == "rock":
        tint = nature.moss(world, normal, tint, zone)
    return q._replace(pos=world, normal=normal, tint=np.clip(tint, 0, 1)), int(dice(7) * 31.99), VERTICAL if name in ("trunk", "cane") else int(dice(9) * 61)


CELL, WEST, SOUTH = .25, 500.0, -250.0
ROOMS = ("地下层.box", "观测大厅.box", "宿舍与储藏室.box", "数据机房.box", "井底.box")


@nb.njit(cache=True)
def stamp(p, grid, cell, west, south):
    """三角压到的格子。"""
    for t in range(p.shape[0]):
        x, z = (p[t, :, 0] - west) / cell, (p[t, :, 2] - south) / cell
        for i in range(max(int(x.min()), 0), min(int(x.max()) + 1, grid.shape[0])):
            for j in range(max(int(z.min()), 0), min(int(z.max()) + 1, grid.shape[1])):
                u, v = i + .5, j + .5
                a = (x[1] - x[0]) * (v - z[0]) - (z[1] - z[0]) * (u - x[0])
                b = (x[2] - x[1]) * (v - z[1]) - (z[2] - z[1]) * (u - x[1])
                c = (x[0] - x[2]) * (v - z[2]) - (z[0] - z[2]) * (u - x[2])
                if min(a, b, c) >= 0 or max(a, b, c) <= 0:
                    grid[i, j] = True


CASING = np.array([[80, 127, 121], [121, 148, 138], [70, 88, 88]], "f8") / 255


def casing(r, at, thin, long_):
    """蜗壳层的机壳、机盖和尾水闸板：和混凝土墙一样，只有朝着走廊的一面看得见。没开检修的机组外面没有地面，整块化进黑里。"""
    if not (678 < at[0] < 714 and -2 < at[2] < 40 and long_ > 2.2 and (thin > 1.2 or thin < .3)):
        return False
    tone = np.asarray(r["color"], "f8")
    tone = np.where(tone <= .0031308, tone * 12.92, 1.055 * tone ** (1 / 2.4) - .055)
    return bool((np.abs(CASING - tone).max(1) < .03).any())


def standing(r, at, size, thin, long_):
    """机墩和观测厅的环墙：原件归在地坪一类，看着却是一人多高的墙。1 = 照墙处理；2 = 只压顶面（机墩的盖，开了检修口时坑里那一圈还要看得见）。"""
    if 1358 < at[0] < 1408 and -4 < at[2] < 40:
        return int(size[1] > 2.9 and thin < .35 and long_ > .9)
    if not (604 < at[0] < 617 and 9 < at[2] < 34):
        return 0
    tone = np.asarray(r["color"], "f8")
    if 2.6 < size[1] < 2.8 and abs(tone - (.162, .205, .184)).max() < .01:
        return 1
    return 2 * int(size[1] < 1 and abs(tone - (.381, .402, .301)).max() < .015)


def chambers(pack_, inst, owner):
    """副图：哪些件是墙、哪些位置有地面。墙顶和朝外的一侧要压成全黑，和官方室内一个画法。"""
    wall, ground = np.zeros(len(inst) + 1, "i1"), np.zeros(len(inst) + 1, bool)
    for i, r in enumerate(inst):
        if r["hits"] == 0 or r["kind"]:
            continue
        low, high, a = np.asarray(r["low"], "f8"), np.asarray(r["high"], "f8"), r["matrix"][:3, :3]
        at = a @ ((low + high) / 2) + r["matrix"][:3, 3]
        if at[0] < 505:
            continue
        size, name = np.linalg.norm(a, axis=0) * (high - low), r["path"].split("/")[-1]
        thin, long_ = sorted((size[0], size[2]))
        wall[i] = r["semantic"] == "wall" or name == "墙顶" or name in ROOMS and 1.8 < size[1] < 4.8 and thin < .42 and long_ > 1.9 or casing(r, at, thin, long_)
        wall[i] = wall[i] or standing(r, at, size, thin, long_)
        # 斜着下去的地坪、洞底整件有一人多高，也是地面：漏了它，两边的内墙会被当成外侧压黑
        ground[i] = not wall[i] and r["semantic"] in ("floor", "stair") and (size[1] < 1.4 or name in ("地坪", "洞底")) and size[0] * size[2] > 2 and name != "墙顶"
    grid = np.zeros((int(1200 / CELL), int(320 / CELL)), bool)
    for uid in plain_meshes(pack_):
        r = pack_.meshes[uid]
        o = np.asarray(owner[r["t0"]:r["t1"]])
        k = ground[o]
        if not k.any():
            continue
        p = np.asarray(pack_.v["pos"][r["v0"]:r["v1"]], "f8")[np.asarray(pack_.t[r["t0"]:r["t1"]]).astype("i8")[k] - r["v0"]]
        n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        stamp(p[n[:, 1] > .7 * np.linalg.norm(n, axis=1)], grid, CELL, WEST, SOUTH)
    return wall, grid, ground


def outside(p, wall, grid):
    """每个三角是不是墙顶或墙的外侧。"""
    n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]).astype("f8")
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    mid, side = p.mean(1), np.abs(n[:, 1]) < .6
    count = np.zeros(len(p), "i1")
    flat = n[:, [0, 2]] / np.maximum(np.linalg.norm(n[:, [0, 2]], axis=1, keepdims=True), 1e-9)
    for q in (mid, *(p[:, k] * .8 + mid * .2 for k in range(3))):
        near = np.zeros(len(p), bool)
        for reach in (.35, .6):
            i, j = np.floor((q[:, 0] + flat[:, 0] * reach - WEST) / CELL).astype(int), np.floor((q[:, 2] + flat[:, 1] * reach - SOUTH) / CELL).astype(int)
            ok = (i >= 0) & (j >= 0) & (i < grid.shape[0]) & (j < grid.shape[1])
            near[ok] |= grid[i[ok], j[ok]]
        count += near
    # 观测厅侧间的外墙有一头贴着环廊：只有一个角挨着地面的，还算外侧
    seen = count > np.where((mid[:, 0] > 1396) & (mid[:, 0] < 1408), 1, 0) + np.where((mid[:, 0] > 1358) & (mid[:, 0] < 1370), 1, 0)
    # 侧间南北那两面外墙，一面只有两个三角，其中一个有两个角挨着环廊，数角数不出来，会斜着亮出半面墙：按位置和朝向整面算外侧
    bay = (mid[:, 0] > 1361) & (mid[:, 0] < 1370) | (mid[:, 0] > 1396) & (mid[:, 0] < 1405)
    seen &= ~(bay & ((np.abs(mid[:, 2] - 13.88) < .02) & (n[:, 2] < -.99) | (np.abs(mid[:, 2] - 22.12) < .02) & (n[:, 2] > .99)))
    return (wall == 1) & ~(side & seen) | (wall == 2) & ~side & (mid[:, 1] > -.1)


def plain_meshes(pack_):
    return [uid for uid in pack_.meshes if (lambda q: q and not q["map"] and not q["ripple"] and not q["decal"])(pack_.material(uid))]


def prepare(work):
    """认件结果收成几个小数组，子进程只读这些，不各自再装一份 15 万行的实例表。"""
    pack_ = art4.Pack(work)
    inst = pickle.load((work / "locate.pkl").open("rb"))
    owner = np.memmap(work / "owner.bin", "<i4", "r")
    obj, todo = jobs(inst)
    todo = covers.survey(pack_, todo)
    rules = {}
    rule = np.array([rules.setdefault(rule_of(r), len(rules)) for r in inst] + [rules.setdefault(("structure", "", False), len(rules))], "i4")
    rules.setdefault(("void", "", False), len(rules))
    wall, grid, ground = chambers(pack_, inst, owner)
    keepers = np.array([classes.FAMILY.get(r["kind"]) == "vehicle" for r in inst] + [False])
    # 每件新造型归哪张网格：原件的面最多的那张
    votes = {}
    for uid in plain_meshes(pack_):
        r = pack_.meshes[uid]
        o = np.asarray(owner[r["t0"]:r["t1"]])
        o = obj[o[o >= 0]]
        ids, count = np.unique(o[o >= 0], return_counts=True)
        for i, c in zip(ids.tolist(), count.tolist()):
            if c > votes.get(i, (0, 0))[0]:
                votes[i] = (c, uid)
    guests = {}
    for i, (_, uid) in votes.items():
        guests.setdefault(uid, []).append(todo[i])
    for uid, q, seed, angle in rooms.survey(pack_, inst, owner, wall, ground, plain_meshes(pack_)):
        guests.setdefault(uid, []).append(("room", q, seed, angle))
    print("model covers", {k: sum(j[0] == "cover" and j[1][0] == k for j in todo) for k in ("roof", "terrace", "deck", "crest", "floor", "upper")}, flush=True)
    print("model swaps", {n: sum(j[1] == n for j in todo) for _, group in kinds.SWAP.items() for _, n in group}, flush=True)
    pickle.dump(dict(obj=obj, rule=rule, rules=list(rules), keepers=keepers, guests=guests, wall=wall, grid=grid), (work / "model_in.pkl").open("wb"))
    return pack_, guests


def part(args):
    """一个进程做一组网格，写自己的分片。"""
    work, uids, index = args
    pack_ = art4.Pack(work)
    owner = np.memmap(work / "owner.bin", "<i4", "r")
    d = pickle.load((work / "model_in.pkl").open("rb"))
    obj, rule, names, keepers, guests, wall, grid = (d[k] for k in ("obj", "rule", "rules", "keepers", "guests", "wall", "grid"))
    void = names.index(("void", "", False))
    meshes, v0, t0 = {}, 0, 0
    before = gone = fresh = rounded = 0
    with (work / ("part_v%d.bin" % index)).open("wb") as fv, (work / ("part_t%d.bin" % index)).open("wb") as ft:
        for uid in uids:
            r = pack_.meshes[uid]
            t = np.asarray(pack_.t[r["t0"]:r["t1"]]).astype("i8") - r["v0"]
            v = np.asarray(pack_.v[r["v0"]:r["v1"]])
            o = np.asarray(owner[r["t0"]:r["t1"]])
            drop = (o >= 0) & (obj[o] >= 0)
            t, o = t[~drop], o[~drop]
            parts = []
            if len(t):
                c = v["color"][t]
                tint = c[..., :3].astype("f4") / 255
                keep = np.repeat(keepers[o].astype("f4"), 3) * .7
                tint = classes.grade(tint.reshape(-1, 3), keep).reshape(tint.shape).astype("f4")
                of = rule[o]
                if wall[o].any():
                    dark = outside(v["pos"][t], wall[o], grid)
                    tint[dark], of[dark] = .006, void
                p, tint, layer, of, o, more, _ = rounding.smooth(v["pos"][t], tint, c[:, 0, 3], of, o, pair_edges)
                rounded += more
                parts.append(refine(p, tint, layer, of, names, o, 3))
            for job in guests.get(uid, ()):
                if job[0] == "drop":
                    continue
                if job[0] == "room":
                    parts.append(pack_shape(*job[1:]))
                    fresh += len(job[1].tri)
                    continue
                if job[0] == "cover":
                    parts.append(covers.build(job))
                    fresh += len(parts[-1])
                    continue
                q, seed, angle = make(job)
                parts.append(pack_shape(q, seed, angle))
                fresh += len(q.tri)
            faces = dice_floor(np.concatenate(parts)) if parts else np.zeros((0, 3), art.RECORD)
            values, tri = weld(np.ascontiguousarray(faces.reshape(-1)))
            fv.write(values.tobytes())
            ft.write(tri.astype("<u4").tobytes())
            meshes[uid] = dict(name=r["name"], v0=v0, v1=v0 + len(values), t0=t0, t1=t0 + len(tri))
            v0, t0 = v0 + len(values), t0 + len(tri)
            before, gone = before + r["v1"] - r["v0"], gone + int(drop.sum())
    return meshes, before, gone, fresh, rounded


def run(source, work, output=None, procs=2, only=None):
    """only：只有这些种类（或新造型）改过，别的网格照抄上一版。"""
    began = time.time()
    pack_, guests = prepare(work)
    print("model prepared", len(guests), round(time.time() - began, 1), flush=True)
    prev = work / "prev"
    last = {}
    if (work / "light_new.bin").exists() and (work / "light_new.bin").stat().st_size * art.RECORD.itemsize == (work / "model_v.bin").stat().st_size:
        prev.mkdir(exist_ok=True)                                  # 造型和遮蔽成套的才留作上一版
        for name in ("model.pkl", "model_v.bin", "model_t.bin", "light_new.bin"):
            (work / name).replace(prev / name)
    if only:
        last = pickle.load((prev / "model.pkl").open("rb"))["meshes"]
        touched = lambda job: job[0] == "kind" and (job[1] in only or job[4].split("/")[0] in only)
        last = {u: m for u, m in last.items() if not any(touched(job) for job in guests.get(u, ()))}
    load = [(pack_.meshes[u]["t1"] - pack_.meshes[u]["t0"] + 260 * len(guests.get(u, ())), u) for u in plain_meshes(pack_) if u not in last]
    groups, weight = [[] for _ in range(procs)], [0] * procs
    for w, u in sorted(load, reverse=True):
        i = weight.index(min(weight))
        groups[i].append(u)
        weight[i] += w
    with ProcessPoolExecutor(procs) as pool:
        rows = list(pool.map(part, [(work, sorted(g), i) for i, g in enumerate(groups)]))
    meshes, v0, t0 = {}, 0, 0
    with (work / "model_v.bin").open("wb") as fv, (work / "model_t.bin").open("wb") as ft:
        for i, row in enumerate(rows):
            for uid, m in row[0].items():
                meshes[uid] = dict(m, v0=m["v0"] + v0, v1=m["v1"] + v0, t0=m["t0"] + t0, t1=m["t1"] + t0)
            for name, out in (("v", fv), ("t", ft)):
                path = work / ("part_%s%d.bin" % (name, i))
                with path.open("rb") as f:
                    shutil.copyfileobj(f, out, 1 << 24)
                path.unlink()
            v0, t0 = max((m["v1"] for m in meshes.values()), default=0), max((m["t1"] for m in meshes.values()), default=0)
        if last:
            ov, ot = np.memmap(prev / "model_v.bin", "u1", "r").reshape(-1, art.RECORD.itemsize), np.memmap(prev / "model_t.bin", "<u4", "r").reshape(-1, 3)
            for uid, m in last.items():
                fv.write(ov[m["v0"]:m["v1"]].tobytes())
                ft.write(ot[m["t0"]:m["t1"]].tobytes())
                n, k = m["v1"] - m["v0"], m["t1"] - m["t0"]
                meshes[uid] = dict(m, v0=v0, v1=v0 + n, t0=t0, t1=t0 + k)
                v0, t0 = v0 + n, t0 + k
    pickle.dump(dict(meshes=meshes), (work / "model.pkl").open("wb"))
    print("MOONWATCH_ART4_MODEL_OK meshes %d vertices %d -> %d triangles %d replaced %d new %d rounded %d, %.0fs" % (len(meshes), sum(r[1] for r in rows), v0, t0, sum(r[2] for r in rows), sum(r[3] for r in rows), sum(r[4] for r in rows), time.time() - began), flush=True)
