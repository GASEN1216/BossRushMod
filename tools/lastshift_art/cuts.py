# -*- coding: utf-8 -*-
"""顶棚分组的三处收口。

人走到凉棚、跨线桥、机车底下，那一片的上半截会收起来。构建器按一个方框加一个切高来分，方框里什么都算顶棚，于是：
- 只是挨着、被同一个方框圈进来的件也跟着没了：桥头门房的正面和招牌、南班房的后墙、棚边路灯的半边、一段电线；站台牌的下沿、门架柱的一条边反而留在半空。regroup 按整件重新归属。
- 真该从切高分开的立柱和墙，留下的那截是个空壳，俯视镜头正好从上面看进去，黑洞洞的。seal 找出切口轮廓，照原来的颜色和材料补一个朝上的面；顶棚没收起时它夹在上下两截中间，看不见。
"""
from __future__ import annotations

import re

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

# 构建器 LastShiftBuilder.Canopies 的八个区：x0 x1 z0 z1（Unity，z 朝北）、切高
ZONES = dict(bridge=(-41., 41., 46.1, 51.9, 2.2), awningW=(-39.7, -28., 22.9, 43.1, 2.4), coalBay=(-71.4, -58.6, 6.1, 13.9, 2.2), washBay=(-62.5, -54.5, -27.1, -18.9, 2.1), bondBay=(65.9, 74.1, 4.5, 12.3, 2.2),
             crewLeanTo=(-26.1, -16.9, -55.6, -50.4, 1.95), waitingCanopy=(6.2, 15.8, -41.6, -38.4, 2.4), loco017=(-5.3, 7.4, -11.3, -4.7, 4.3))
SLACK = dict(loco017=.16)                                                        # 封切口时方框放宽多少：门架东头的柱子伸出去十三公分
ROOMS = dict(repair=.9, bond=.9, signal=6.1)                                     # 三间屋：构建器把围护结构在楼面以上 0.9 米切成两半，上半截跟着屋顶收起（LastShiftBuilder.BuildIndoorGroups）
LOWERED = dict(awningW=(2.25,))                                                  # 落座时整堆放低过的（assemble.SEATS 的货箱灯牌），切口也跟着下来了
NEAR = .002
FIELDS = ('P', 'T', 'lin', 'alpha', 'code', 'cls')


# ---------------------------------------------------------------- 整件归属
def _parts(P, code):
    """按位置（两毫米）和颜色焊成整件。返回每个三角形的件号、各件的包围盒。"""
    q = np.concatenate([np.rint(P.reshape(-1, 3) * 500).astype('i8'), np.repeat(code, 3)[:, None]], 1)
    inv = np.unique(q, axis=0, return_inverse=True)[1].reshape(-1, 3)
    n = len(P)
    g = coo_matrix((np.ones(n * 3, 'i1'), (np.repeat(np.arange(n), 3), inv.reshape(-1) + n)), shape=(n + inv.max() + 1,) * 2)
    lab = np.unique(connected_components(g, directed=False)[1][:n], return_inverse=True)[1]
    lo, hi = np.full((lab.max() + 1, 3), 1e9), np.full((lab.max() + 1, 3), -1e9)
    np.minimum.at(lo, lab, P.min(1))
    np.maximum.at(hi, lab, P.max(1))
    return lab, lo, hi


def rooms(items, log=print):
    """三间屋收起屋顶以后留下的那半截：长台、门口墩子、操作台只高出切口一点，整件留下，别削掉顶板剩个空木框；窗台板压在矮墙顶上，也留下当收边。
    录音机、印章、道岔手柄另有一份在站场那组里，屋顶收起时露出来的就是那一份，这里不管。"""
    total, fresh = 0, []
    for room, cut in ROOMS.items():
        low, high = 'BLD_%s_LowWalls/' % room, 'BLD_%s_Roof/' % room
        near = [i for i in items if low in i['node'] or high in i['node']]
        up = np.concatenate([np.full(len(i['P']), high in i['node']) for i in near])
        lab, lo, hi = _parts(np.concatenate([i['P'] for i in near]), np.concatenate([i['code'] for i in near]))
        whole = (np.bincount(lab, ~up) > 0) & (hi[:, 1] < cut + .35)
        sill = (lo[:, 1] < cut + .08) & (hi[:, 1] < cut + .2)
        stay, a = (whole | sill)[lab] & up, 0
        if not stay.any():
            raise RuntimeError('%s 收起屋顶后没有要留下的整件：源场景变了，核对 cuts.ROOMS' % room)
        for i in near:
            m = stay[a:a + len(i['P'])]
            a += len(m)
            if m.any():
                fresh.append({**i, **{f: i[f][m] for f in FIELDS if f in i}, 'node': i['node'].replace(high, low).replace('_Upper', '_Low')})
                for f in FIELDS:
                    if f in i:
                        i[f] = i[f][~m]
        total += int(stay.sum())
    log('cuts: 三间屋留下整件 %d 个三角' % total)
    return [i for i in items if len(i['P'])] + fresh


def _verdict(zone, lo, hi, cut, side):
    """一整件归谁：stay 留在站场，go 跟顶棚收起，None 从切高分开。side：伸出了方框。"""
    if zone == 'loco017':
        return ('go' if lo[1] > cut else 'part') if side else None              # 门架东头伸出方框二十公分：横梁整根跟机车走，两根柱子从切高分开
    if zone == 'bridge':
        return 'stay' if lo[2] > 50.1 else None                                  # 桥头门房的正面、雨檐和招牌
    if zone == 'crewLeanTo' and lo[2] > -50.90:                                  # 南班房的后墙和墙上的高窗、招牌（牌面 -50.88）、落水管
        return 'stay'
    if zone == 'awningW':
        if hi[0] < -38.3 and hi[1] < 3.5:                                        # 台后那道木板墙
            return 'stay'
        if lo[2] > 40.10 and hi[2] < 40.62 and hi[0] < -35.8:                    # 台头的信号杆：杆身、站名牌、两只臂
            return 'stay'
        if lo[1] > 1.3 and lo[2] > 31.9 and hi[2] < 32.9 and lo[0] > -32.6 and hi[0] < -32.2:          # 货垛上插的小旗
            return 'stay'
    if side or hi[1] < cut + .35:                                                # 路灯、电线；只高出切口一点的柜子、磅秤表头
        return 'stay'
    return 'go' if lo[1] > cut - .2 else None                                    # 吊着的牌子：下沿不留在半空


def _clip(it, y):
    """沿 y 把一件的三角形切成下、上两份，颜色、贴图坐标跟着插值。"""
    names = [k for k in ('P', 'T', 'lin', 'alpha') if k in it]
    size = {k: 1 if it[k].ndim == 2 else it[k].shape[2] for k in names}
    flat = np.concatenate([it[k].reshape(len(it['P']), 3, -1) for k in names], -1)
    d = flat[:, :, 1] - y
    d[np.abs(d) < NEAR] = 0
    out = []
    for s in (-1, 1):
        rows, src = [], []
        for t in range(len(flat)):
            e = d[t] * s
            if e.max() <= 0:
                continue
            poly = []
            for k in range(3):
                a, b, u, v = flat[t, k], flat[t, (k + 1) % 3], e[k], e[(k + 1) % 3]
                if u >= 0:
                    poly.append(a)
                if u * v < 0:
                    poly.append(a + (b - a) * (u / (u - v)))
            for k in range(1, len(poly) - 1):
                rows.append((poly[0], poly[k], poly[k + 1]))
                src.append(t)
        q, a = {**it}, 0
        if rows:
            R, src = np.array(rows), np.array(src)
            for k in names:
                v = R[:, :, a:a + size[k]]
                q[k], a = (v[:, :, 0] if it[k].ndim == 2 else v), a + size[k]
            for k in ('code', 'cls'):
                if k in it:
                    q[k] = it[k][src]
        out.append(q if rows else None)
    return out


def regroup(items, log=print):
    """返回重新归属过的物件表。"""
    moved = dict(stay=0, go=0, part=0)
    for zone, (x0, x1, z0, z1, cut) in ZONES.items():
        tag, home = 'BLD_%s_Roof' % zone, 'VIS_buildings/BLD_%s/BLD_%s_Roof/' % (zone, zone)
        near = []
        for k, i in enumerate(items):
            P = i['P']
            m = np.zeros(len(P), bool) if i['vehicle'] else (P[:, :, 0].max(1) > x0 - 1.5) & (P[:, :, 0].min(1) < x1 + 1.5) & (P[:, :, 2].max(1) > z0 - 1.5) & (P[:, :, 2].min(1) < z1 + 1.5)
            if m.any():
                near.append((k, np.flatnonzero(m)))
        P = np.concatenate([items[k]['P'][m] for k, m in near])
        code = np.concatenate([items[k]['code'][m] for k, m in near])
        roof = np.concatenate([np.full(len(m), tag in items[k]['node']) for k, m in near])
        lab, lo, hi = _parts(P, code)
        any_roof = np.bincount(lab, roof) > 0
        what = np.full(len(lo), None, object)
        for c in np.flatnonzero(any_roof):
            side = lo[c][0] < x0 - .003 or hi[c][0] > x1 + .003 or lo[c][2] < z0 - .003 or hi[c][2] > z1 + .003
            what[c] = _verdict(zone, lo[c], hi[c], cut, side)
        fresh, a = [], 0
        for k, m in near:
            it, w = items[k], what[lab[a:a + len(m)]]
            a += len(m)
            under = tag in it['node']
            leaf = re.sub('_%sRoof$' % zone, '', it['node'].rsplit('/', 1)[-1])
            away = np.zeros(len(it['P']), bool)
            for kind in ('stay', 'go', 'part'):
                hit = m[w == kind]
                if not len(hit) or (kind == 'stay') != under:                    # 已经在该在的地方
                    continue
                away[hit] = True
                moved[kind] += len(hit)
                piece = {**it, **{f: it[f][hit] for f in FIELDS if f in it}}
                yard = ('VIS_yard_instances/' if leaf.startswith('Inst_') else 'VIS_yard/Beside canopies/') + leaf
                if kind == 'part':
                    below, above = _clip(piece, cut)
                    if below:
                        fresh.append({**below, 'node': it['node']})
                    if above:
                        fresh.append({**above, 'node': home + leaf + '_%sRoof' % zone})
                else:
                    fresh.append({**piece, 'node': yard if kind == 'stay' else home + leaf + '_%sRoof' % zone})
            if away.any():
                for f in FIELDS:
                    if f in it:
                        it[f] = it[f][~away]
        items = [i for i in items if len(i['P'])] + fresh
    log('cuts: 顶棚归属 留下 %d、收走 %d、分开 %d 个三角' % (moved['stay'], moved['go'], moved['part']))
    return items


# ---------------------------------------------------------------- 切口封顶
def _simplify(p):
    """去掉重合点和一条直线上的中间点。"""
    while len(p) > 3:
        a, b = p - np.roll(p, 1, 0), np.roll(p, -1, 0) - p
        turn = np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0])
        k = int(np.argmin(turn))
        if turn[k] > 1e-6:
            break
        p = np.delete(p, k, 0)
    return p


def _ears(p):
    """逆时针简单多边形切耳，返回三角形的下标。"""
    idx, out = list(range(len(p))), []
    cross = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    guard = 0
    while len(idx) > 3 and guard < 4000:
        guard += 1
        for k in range(len(idx)):
            i, j, l = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            if cross(p[i], p[j], p[l]) <= 1e-9:
                continue
            if any(cross(p[i], p[j], p[m]) >= -1e-9 and cross(p[j], p[l], p[m]) >= -1e-9 and cross(p[l], p[i], p[m]) >= -1e-9 for m in idx if m not in (i, j, l)):
                continue
            out.append((i, j, l))
            idx.pop(k)
            break
        else:
            return None
    return out + [tuple(idx)]


def _walk(edges):
    """有向边首尾相接串成环；返回 [边下标]。串不成环的丢掉。"""
    key = lambda q: (int(round(q[0] * 500)), int(round(q[1] * 500)))
    start = {}
    for k, (a, b) in enumerate(edges):
        start.setdefault(key(a), []).append(k)
    left, loops, loose = set(range(len(edges))), [], 0
    while left:
        k = min(left)
        first, chain = key(edges[k][0]), []
        while True:
            chain.append(k)
            left.discard(k)
            here = key(edges[k][1])
            if here == first:
                loops.append(chain)
                break
            d = edges[k][1] - edges[k][0]
            nxt = [m for m in start.get(here, []) if m in left]
            if not nxt:
                loose += len(chain)
                break
            k = max(nxt, key=lambda m: np.arctan2(d[0] * (edges[m][1] - edges[m][0])[1] - d[1] * (edges[m][1] - edges[m][0])[0], np.dot(d, edges[m][1] - edges[m][0])))      # 贴在一起的两只盒子：往里拐，各走各的
    return loops, loose


def seal(items, log=print):
    """原地给每件补上切口的面。返回补了几个、多大面积。"""
    total, area, loose = 0, 0., 0
    for it in items:
        if it['vehicle'] or '_Roof' in it['node']:
            continue
        P = it['P']
        add = []
        for zone, (x0, x1, z0, z1, cut) in [(k, (*q[:4], y)) for k, q in ZONES.items() for y in (q[4], *LOWERED.get(k, ()))]:
            on, s = np.abs(P[:, :, 1] - cut) < NEAR, SLACK.get(zone, .05)
            m = np.flatnonzero((on.sum(1) >= 2) & (P[:, :, 0].min(1) > x0 - s) & (P[:, :, 0].max(1) < x1 + s) & (P[:, :, 2].min(1) > z0 - s) & (P[:, :, 2].max(1) < z1 + s))
            if not len(m):
                continue
            seen = {}
            for t in m:
                for k in range(3):
                    a, b = P[t, k], P[t, (k + 1) % 3]
                    if on[t, k] and on[t, (k + 1) % 3] and np.hypot(*(a - b)[[0, 2]]) > .002:
                        q = tuple(sorted((tuple(np.rint(a[[0, 2]] * 500).astype(int)), tuple(np.rint(b[[0, 2]] * 500).astype(int)))))
                        seen.setdefault(q, []).append((t, b[[0, 2]].copy(), a[[0, 2]].copy(), P[t, :, 1].min() < cut - NEAR))
            use = [v[0] for v in seen.values() if len(v) == 1 and v[0][3]]
            if not use:
                continue
            loops, lost = _walk([np.stack([a, b]) for _, a, b, _ in use])
            loose += lost
            for chain in loops:
                p = _simplify(np.array([use[k][1] for k in chain]))
                s = .5 * np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
                if len(p) < 3 or abs(s) < 2e-4:
                    continue
                q = p if s > 0 else p[::-1]
                f = _ears(q)
                if f is None:
                    loose += len(chain)
                    continue
                T = np.stack([np.stack([q[i][:, 0], np.full(3, cut), q[i][:, 1]], 1) for i in np.array(f)])
                g = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
                T[g[:, 1] < 0] = T[g[:, 1] < 0][:, [0, 2, 1]]
                add.append((T, use[chain[0]][0]))
                total += 1
                area += abs(s)
        if add:
            owner = np.concatenate([np.full(len(T), t) for T, t in add])
            flat = lambda a: np.repeat(a[owner].mean(1)[:, None], 3, 1)
            it['P'] = np.concatenate([P, np.concatenate([T for T, _ in add])])
            it['T'] = np.concatenate([it['T'], np.repeat(it['T'][owner][:, :1], 3, 1)])
            it['lin'], it['alpha'] = np.concatenate([it['lin'], flat(it['lin'])]), np.concatenate([it['alpha'], it['alpha'][owner]])
            it['code'] = np.concatenate([it['code'], it['code'][owner]])
            if 'cls' in it:
                it['cls'] = np.concatenate([it['cls'], it['cls'][owner]])
    log('cuts: 切口封顶 %d 个，%.2f 平方米；串不成环的边 %d 条' % (total, area, loose))
    return total, area, loose
