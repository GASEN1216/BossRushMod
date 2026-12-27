# -*- coding: utf-8 -*-
"""末班编组站表面烘焙：给每个平面算出着色器要的逐面数据。

场景里的件几乎都由独立平面拼成，只有顶点色。着色器要画掉漆、倒角、木纹、砖缝，得知道「离哪条边多远、那条边是凸是凹、
这块面在真实尺寸里的坐标、是什么材料」。这里从最终几何（切完顶棚、分完室内之后）反推：
  edge  float4  到最多四条特征边的距离（米）；凸边为正、凹边为负（−d−0.002）、没有边写 FAR。细窄的面按宽度放大距离，免得整面都落进磨损带。
  surf  float4  xy 米制坐标（木料 u 沿长边，瓦楞板 v 顺坡，砖和水泥按世界坐标连续），z 材质类别 + 0.98 × 随机种子，w 逐顶点遮蔽（1 = 不挡）
  法线  二面角 46° 以内按圆面平滑，其余保持硬边
输入输出都是世界坐标的三角形；调用方负责换回节点本地坐标。
"""
from __future__ import annotations

import numpy as np
from numba import njit, prange

FAR = 60.0
SMOOTH_COS = np.cos(np.radians(46.0))
COPLANAR_COS = np.cos(np.radians(1.2))


def _weld(points, owner):
    """同一网格里 1 mm 以内的点并成一个号。"""
    q = np.floor(points.reshape(-1, 3).astype('f8') * 1000 + 0.21).astype('i8')
    q -= q.min(0)
    span = q.max(0) + 1
    key = (q[:, 0] * span[1] + q[:, 1]) * span[2] + q[:, 2]
    key = key * (int(owner.max()) + 1) + np.repeat(owner, 3)
    _, inv = np.unique(key, return_inverse=True)
    return inv.reshape(-1, 3).astype('i8')


@njit(cache=True)
def _find(parent, a):
    while parent[a] != a:
        parent[a] = parent[parent[a]]
        a = parent[a]
    return a


@njit(cache=True)
def _union(parent, a, b):
    a, b = _find(parent, a), _find(parent, b)
    if a != b:
        if a < b:
            parent[b] = a
        else:
            parent[a] = b


@njit(cache=True)
def _pair(order, key, mate):
    """同一条边上的面两两配对；多于两片（盒子贴着盒子）按三角形先后配，同一只盒子的面总是挨着写出来的。"""
    n = len(order)
    i = 0
    while i < n:
        j = i
        while j < n and key[order[j]] == key[order[i]]:
            j += 1
        k = i
        while k + 1 < j:
            mate[order[k]] = order[k + 1]
            mate[order[k + 1]] = order[k]
            k += 2
        i = j


@njit(cache=True)
def _faces(mate, g, off, cen, tint, parent, comp, kind, edge_mid, smooth_cos, coplanar_cos):
    """kind：0 无特征，1 凸，2 凹，3 平滑，4 开口边。"""
    m = len(g)
    for e in range(3 * m):
        t = e // 3
        o = mate[e]
        if o < 0:
            kind[e] = 4
            continue
        u = o // 3
        _union(comp, t, u)
        d = g[t, 0] * g[u, 0] + g[t, 1] * g[u, 1] + g[t, 2] * g[u, 2]
        side = g[t, 0] * (cen[u, 0] - edge_mid[e, 0]) + g[t, 1] * (cen[u, 1] - edge_mid[e, 1]) + g[t, 2] * (cen[u, 2] - edge_mid[e, 2])
        if d > coplanar_cos and abs(side) < 0.004:
            kind[e] = 0
            if tint[t] == tint[u]:
                _union(parent, t, u)
        elif d > smooth_cos:
            kind[e] = 3
        else:
            kind[e] = 1 if side < 0 else 2


@njit(cache=True)
def _smooth_normals(wid, order, kind, mate, g, area, P, out, flat):
    """每个焊接点上，被平滑边串起来的面共用一个法线（按夹角加权）。"""
    n = len(order)
    parent = np.zeros(4096, np.int64)
    i = 0
    while i < n:
        j = i
        w = wid[order[i]]
        while j < n and wid[order[j]] == w:
            j += 1
        c = j - i
        if c > 4096:
            for k in range(i, j):
                f = order[k]
                out[f] = g[f // 3]
            i = j
            continue
        for k in range(c):
            parent[k] = k
        for a in range(c):
            ca = order[i + a]
            ta, ka = ca // 3, ca % 3
            for e in (3 * ta + ka, 3 * ta + (ka + 2) % 3):          # 角的两条邻边
                if kind[e] != 3 and kind[e] != 0:
                    continue
                o = mate[e]
                if o < 0:
                    continue
                u = o // 3
                for b in range(c):
                    if order[i + b] // 3 == u:
                        ra, rb = a, b
                        while parent[ra] != ra:
                            ra = parent[ra]
                        while parent[rb] != rb:
                            rb = parent[rb]
                        if ra != rb:
                            parent[max(ra, rb)] = min(ra, rb)
                        break
        for a in range(c):
            ra = a
            while parent[ra] != ra:
                ra = parent[ra]
            x = y = z = 0.0
            for b in range(c):
                rb = b
                while parent[rb] != rb:
                    rb = parent[rb]
                if rb != ra:
                    continue
                cb = order[i + b]
                t, k = cb // 3, cb % 3
                p, q, r = P[t, k], P[t, (k + 1) % 3], P[t, (k + 2) % 3]
                ux, uy, uz = q[0] - p[0], q[1] - p[1], q[2] - p[2]
                vx, vy, vz = r[0] - p[0], r[1] - p[1], r[2] - p[2]
                lu, lv = (ux * ux + uy * uy + uz * uz) ** .5, (vx * vx + vy * vy + vz * vz) ** .5
                if lu < 1e-7 or lv < 1e-7:
                    continue
                co = min(1.0, max(-1.0, (ux * vx + uy * vy + uz * vz) / (lu * lv)))
                ang = np.arccos(co)
                x += g[t, 0] * ang
                y += g[t, 1] * ang
                z += g[t, 2] * ang
            le = (x * x + y * y + z * z) ** .5
            ca = order[i + a]
            if le > 1e-6 and not flat[ca // 3]:
                out[ca, 0], out[ca, 1], out[ca, 2] = x / le, y / le, z / le
            else:
                out[ca] = g[ca // 3]
        i = j


@njit(cache=True)
def _seg_dist(p, a, b):
    vx, vy, vz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
    wx, wy, wz = p[0] - a[0], p[1] - a[1], p[2] - a[2]
    ll = vx * vx + vy * vy + vz * vz
    t = 0.0 if ll < 1e-12 else min(1.0, max(0.0, (wx * vx + wy * vy + wz * vz) / ll))
    dx, dy, dz = wx - t * vx, wy - t * vy, wz - t * vz
    return (dx * dx + dy * dy + dz * dz) ** .5


@njit(parallel=True, cache=True)
def _channels(P, g, face, start, items, kind, FAR, out, wide, many):
    """每个三角形挑最近的四条特征边，写三个角到那条直线的有向距离。"""
    m = len(P)
    for t in prange(m):
        f = face[t]
        a0, a1 = start[f], start[f + 1]
        cnt = a1 - a0
        for c in range(3):
            for k in range(4):
                out[t, c, k] = FAR
        if cnt == 0:
            continue
        pick = np.full(4, -1, np.int64)
        if cnt <= 4:
            for k in range(cnt):
                pick[k] = items[a0 + k]
        else:
            many[t] = True
            best = np.full(4, 1e9)
            for i in range(a0, a1):
                e = items[i]
                q, k = e // 3, e % 3
                A, B = P[q, k], P[q, (k + 1) % 3]
                d = 1e9
                for c in range(3):
                    d = min(d, _seg_dist(P[t, c], A, B))
                mid = (A + B) * .5
                for c in range(3):
                    d = min(d, _seg_dist(mid, P[t, c], P[t, (c + 1) % 3]))
                if q == t:
                    d = 0.0
                if d >= best[3]:
                    continue
                s = 3
                while s > 0 and best[s - 1] > d:
                    best[s] = best[s - 1]
                    pick[s] = pick[s - 1]
                    s -= 1
                best[s] = d
                pick[s] = e
            for k in range(4):
                if best[k] > .6:
                    pick[k] = -1
        for k in range(4):
            e = pick[k]
            if e < 0:
                continue
            q, c0 = e // 3, e % 3
            A, B = P[q, c0], P[q, (c0 + 1) % 3]
            dx, dy, dz = B[0] - A[0], B[1] - A[1], B[2] - A[2]
            le = (dx * dx + dy * dy + dz * dz) ** .5
            if le < 1e-6:
                continue
            # 面内、指向面里的垂线：n × d（绕序逆时针时内侧在左）
            nx, ny, nz = g[q]
            ix, iy, iz = (ny * dz - nz * dy) / le, (nz * dx - nx * dz) / le, (nx * dy - ny * dx) / le
            for c in range(3):
                p = P[t, c]
                d = (p[0] - A[0]) * ix + (p[1] - A[1]) * iy + (p[2] - A[2]) * iz
                d = max(d, 0.0) / wide[f]
                out[t, c, k] = -d - 0.002 if kind[e] == 2 else d


def analyse(P, owner, tint, flat=None, mute=None):
    """P (m,3,3) 世界坐标；owner 网格号；tint 每三角形的颜色 / 类别号（不同的不并面）；mute 要忽略的边（m,3，裁切留下的口）。"""
    m = len(P)
    P = np.ascontiguousarray(P, 'f8')
    cr = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    le = np.linalg.norm(cr, axis=1)
    g = cr / np.maximum(le, 1e-12)[:, None]
    area = le * .5
    wid = _weld(P, owner)
    a, b = wid.reshape(-1), wid[:, [1, 2, 0]].reshape(-1)
    lo, hi = np.minimum(a, b), np.maximum(a, b)
    key = lo * (int(wid.max()) + 1) + hi
    order = np.argsort(key, kind='stable')
    mate = np.full(3 * m, -1, 'i8')
    _pair(order, key, mate)
    dead = np.repeat(area < 1e-9, 3)
    mate[dead] = -1
    good = mate >= 0
    mate[good & dead[np.maximum(mate, 0)]] = -1
    cen = P.mean(1)
    mid = ((P + P[:, [1, 2, 0]]) * .5).reshape(-1, 3)
    parent, comp, kind = np.arange(m), np.arange(m), np.zeros(3 * m, 'i4')
    _faces(mate, g, area, cen, tint.astype('i8'), parent, comp, kind, mid, SMOOTH_COS, COPLANAR_COS)
    kind[dead] = 0
    if mute is not None:
        kind[mute.reshape(-1)] = 0
    for arr in (parent, comp):
        while True:
            nxt = arr[arr]
            if np.array_equal(nxt, arr):
                break
            arr[:] = nxt
    _, face = np.unique(parent, return_inverse=True)
    _, part = np.unique(comp, return_inverse=True)
    nf = int(face.max()) + 1 if m else 0
    # 每个面的特征边（开口边也算，按凸边处理）
    feat = np.flatnonzero((kind == 1) | (kind == 2) | (kind == 4))
    ff = face[feat // 3]
    o = np.argsort(ff, kind='stable')
    items = feat[o]
    start = np.searchsorted(ff[o], np.arange(nf + 1))
    # 面宽：面积 ÷ 最长边，细窄的面磨损带跟着收窄
    farea = np.bincount(face, area, nf)
    L = np.linalg.norm(P[:, [1, 2, 0]] - P, axis=2).reshape(-1)
    longest = np.zeros(nf)
    np.maximum.at(longest, face[feat // 3], L[feat])
    wide = np.clip(farea / np.maximum(longest, 1e-3) / .22, .16, 1.0)
    edge, many = np.empty((m, 3, 4), 'f4'), np.zeros(m, bool)
    _channels(P, g, face.astype('i8'), start.astype('i8'), items.astype('i8'), kind, FAR, edge, wide, many)
    nrm = np.zeros((3 * m, 3))
    w = wid.reshape(-1)
    flat = np.zeros(m, bool) if flat is None else flat
    _smooth_normals(w, np.argsort(w, kind='stable'), kind, mate, g, area, P, nrm, flat)
    return dict(g=g, area=area, face=face, part=part, wid=wid, edge=edge, many=many, normal=nrm.reshape(m, 3, 3), kind=kind.reshape(m, 3),
                farea=farea, longest=longest, mate=mate)


def frames(P, info, mode):
    """每个面的米制坐标轴。mode（每三角形）：0 沿面的最长边（木料、漆面小件），1 顺坡 / 竖直（瓦楞板、灰泥），2 世界坐标对齐（砖、水泥）。"""
    m = len(P)
    g, face = info['g'], info['face']
    nf = len(info['farea'])
    big = np.zeros(nf, 'i8')
    order = np.argsort(info['area'], kind='stable')
    big[face[order]] = order                                       # 每个面取最大的三角形当代表
    n, md = g[big], mode[big]
    # 最长特征边的方向
    kind = info['kind'].reshape(-1)
    d = (P[:, [1, 2, 0]] - P).reshape(-1, 3)
    L = np.linalg.norm(d, axis=1)
    fe = np.repeat(face, 3)
    Lw = np.where(kind == 0, 0, L)
    o = np.argsort(Lw, kind='stable')
    pick = np.zeros(nf, 'i8')
    pick[fe[o]] = o
    axis = d[pick] / np.maximum(L[pick], 1e-9)[:, None]
    bad = L[pick] < 1e-6
    axis[bad] = [1, 0, 0]
    up = np.array([0., 1., 0.])
    slope = up - n * n[:, 1:2]
    sl = np.linalg.norm(slope, axis=1)
    steep = sl > .06
    vdir = np.where(steep[:, None], slope / np.maximum(sl, 1e-9)[:, None], 0)
    U = axis.copy()
    tilt = (md == 1) & steep
    U[tilt] = np.cross(vdir[tilt], n[tilt])
    wallish = (md == 2) & (np.abs(n[:, 1]) < .75)
    U[wallish] = np.cross(vdir[wallish], n[wallish])
    U[(md == 2) & (np.abs(n[:, 1]) >= .75)] = [1, 0, 0]
    U -= n * np.einsum('ij,ij->i', U, n)[:, None]
    U /= np.maximum(np.linalg.norm(U, axis=1), 1e-9)[:, None]
    # 同一方向统一朝向，相邻件的纹理才接得上
    s = np.where(np.abs(U[:, 0]) > .3, np.sign(U[:, 0]), np.where(np.abs(U[:, 2]) > .3, np.sign(U[:, 2]), np.sign(U[:, 1])))
    U *= np.where(s == 0, 1, s)[:, None]
    V = np.cross(n, U)
    V *= np.where(V[:, 1:2] < -.02, -1, 1)
    return U, V, n, md


def rand(i, salt=0):
    h = (np.asarray(i, 'i8') + 1) * 73856093 ^ (salt * 19349663 + 83492791)
    h = ((h ^ (h >> 13)) * 1274126177) & 0x7fffffff
    return ((h ^ (h >> 16)) & 0xffff) / 65536.0


def metric(P, info, mode, seed_uv):
    """米制坐标 + 每个连通件一个种子。mode 2 用世界坐标；其余从面角起算、再加每件的随机偏移。"""
    U, V, n, md = frames(P, info, mode)
    face, part = info['face'], info['part']
    u = np.einsum('mcj,mj->mc', P, U[face])
    v = np.einsum('mcj,mj->mc', P, V[face])
    nf = len(info['farea'])
    lo = np.full((nf, 2), 1e9)
    np.minimum.at(lo[:, 0], face, u.min(1))
    np.minimum.at(lo[:, 1], face, v.min(1))
    free = (md[face] != 2)
    s1, s2 = rand(part * 7 + seed_uv, 3) * 5.12, rand(part * 7 + seed_uv, 5) * 5.12
    # 同一件的不同面再错开一点，拐角处不会镜像
    s1 = s1 + (face % 5) * .73
    u = np.where(free[:, None], u - lo[face, 0][:, None] + s1[:, None], u)
    sheet = md[face] == 1
    v = np.where((free & ~sheet)[:, None], v - lo[face, 1][:, None] + s2[:, None], v)
    u = np.where(sheet[:, None], u - s1[:, None], u)                # 瓦楞板横向按世界坐标，同一坡屋面的波接得上
    return np.stack([u, v], -1), rand(part, 11)


def pack(P, N, uv0, colour, info, uvm, cls, seed, ao):
    """去重：同一个面里同一位置共用顶点；特征边超过四条的面逐三角形各用各的。返回顶点流与索引。"""
    m = len(P)
    face, wid, many = info['face'].astype('i8'), info['wid'], info['many']
    corner = np.repeat(face, 3) * (int(wid.max()) + 1 if m else 1) + wid.reshape(-1)
    own = np.repeat(many, 3)
    corner[own] = -1 - np.flatnonzero(own)
    _, first, inv = np.unique(corner, return_index=True, return_inverse=True)
    pick = first
    k = np.repeat(np.arange(m), 3)[pick]
    surf = np.empty((len(pick), 4), 'f4')
    surf[:, :2] = uvm.reshape(-1, 2)[pick]
    surf[:, 2] = cls[k] + seed[k] * .98 + .005
    surf[:, 3] = ao.reshape(-1)[pick]
    return dict(P=P.reshape(-1, 3)[pick].astype('f4'), N=N.reshape(-1, 3)[pick].astype('f4'), T=uv0.reshape(-1, 2)[pick].astype('f4'),
                C=colour.reshape(-1, 4)[pick].astype('f4'), E=info['edge'].reshape(-1, 4)[pick], S=surf), inv.reshape(-1, 3).astype('i4')
