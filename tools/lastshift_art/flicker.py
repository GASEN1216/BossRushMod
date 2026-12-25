# -*- coding: utf-8 -*-
"""看得见的同层重叠面。

两张不同颜色的面叠在一起、深度又分不出先后，镜头一动就来回闪（owner 嫌过「一直在闪」）。这里按局内镜头方向把整张图正交投一遍：
每个像素留最近的面，同一像素上还有别的面离它不到 0.6 毫米、朝向一致、颜色不同、层号也一样，就算会闪。埋在实体里的看不见，不算。
带屋顶、收屋顶各查一遍；超过 LIMIT 就不许出成品。新增贴面要么给层号（顶点色 alpha），要么抬开几毫米。
"""
from __future__ import annotations

import numpy as np
from numba import njit, prange

YAW, PITCH, PIXEL, NEAR, LIMIT = 330., 55., .025, 6e-4, .15                      # 镜头朝向（度）、一像素多少米、多近算叠在一起、最多放过几平方米（现有的只剩散落木片）
SPAN = (92., 72.)                                                                # 只查站场这一块（Unity 的 |x|、|z|）


@njit(cache=True, parallel=True)
def _cast(Q, N, code, layer, use, x0, y0, px, W, a, b, D, I, J, near):
    """第 a…b 行：先留最近的面，再找和它贴着的另一张。"""
    for part in prange(16):
        r0, r1 = a + (b - a) * part // 16, a + (b - a) * (part + 1) // 16
        for again in (False, True):
            for t in range(len(Q)):
                if not use[t]:
                    continue
                ax, ay, az = Q[t, 0]
                bx, by, bz = Q[t, 1]
                cx, cy, cz = Q[t, 2]
                j0, j1 = max(r0, int((min(ay, by, cy) - y0) / px)), min(r1 - 1, int((max(ay, by, cy) - y0) / px))
                d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
                if j0 > j1 or abs(d) < 1e-12:
                    continue
                i0, i1 = max(0, int((min(ax, bx, cx) - x0) / px)), min(W - 1, int((max(ax, bx, cx) - x0) / px))
                for j in range(j0, j1 + 1):
                    for i in range(i0, i1 + 1):
                        X, Y = x0 + (i + .5) * px, y0 + (j + .5) * px
                        p = ((by - cy) * (X - cx) + (cx - bx) * (Y - cy)) / d
                        q = ((cy - ay) * (X - cx) + (ax - cx) * (Y - cy)) / d
                        if p < 0 or q < 0 or p + q > 1:
                            continue
                        z, y = p * az + q * bz + (1 - p - q) * cz, j - a
                        if not again:
                            if z < D[y, i]:
                                D[y, i], I[y, i] = z, t
                            continue
                        o = I[y, i]
                        if t != o and z - D[y, i] < near and code[t] != code[o] and layer[t] == layer[o] and abs(N[t, 0] * N[o, 0] + N[t, 1] * N[o, 1] + N[t, 2] * N[o, 2]) > .99999:
                            J[y, i] = t


def check(items, ground, log=print):
    """items：总装给的件（P、code、alpha、node），ground：地坪三角。返回最坏的面积，超过 LIMIT 抛错并列出位置。"""
    items = [i for i in items if not i['vehicle']] + [dict(P=ground, code=np.full(len(ground), 0x808080), alpha=np.ones((len(ground), 3)), node='VIS_terrain/Ground')]
    T = np.concatenate([i['P'] for i in items]).astype('f8')
    code = np.concatenate([np.broadcast_to(np.asarray(i['code'], 'i8'), len(i['P'])) for i in items])
    layer = np.minimum(np.floor((1 - np.concatenate([i['alpha'].min(1) for i in items])) * 8 + .5), 7).astype('i8')
    node = np.repeat(np.arange(len(items)), [len(i['P']) for i in items])
    yaw, pitch = np.radians(YAW), np.radians(PITCH)
    look = np.array([np.sin(yaw) * np.cos(pitch), -np.sin(pitch), np.cos(yaw) * np.cos(pitch)])
    right = np.array([np.cos(yaw), 0., -np.sin(yaw)])
    up = np.cross(look, right)
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    size = np.linalg.norm(n, axis=1)
    n /= np.maximum(size, 1e-12)[:, None]
    flat = node == len(items) - 1
    face = -(n @ look) * np.sign(np.median(n[flat, 1]))                         # 三角绕序以地坪朝上为准
    mid = T.mean(1)
    ok = (size > 1e-8) & (face > .02) & (np.abs(mid[:, 0]) < SPAN[0]) & (np.abs(mid[:, 2]) < SPAN[1])
    T, code, layer, node, n = T[ok], code[ok], layer[ok], node[ok], n[ok]
    Q = np.stack([T @ right, T @ up, T @ look], 2)
    lo, hi = Q.reshape(-1, 3).min(0), Q.reshape(-1, 3).max(0)
    W, H = ((hi - lo)[:2] / PIXEL).astype(int) + 2
    roof, worst, report = np.array(['_Roof' in i['node'] for i in items])[node], 0., []
    for tag, use in (('带屋顶', np.ones(len(T), 'b1')), ('收屋顶', ~roof)):
        spots, count = {}, 0
        for a in range(0, H, 1400):
            b = min(H, a + 1400)
            D, I, J = np.full((b - a, W), 1e9), np.full((b - a, W), -1, 'i4'), np.full((b - a, W), -1, 'i4')
            _cast(Q, n, code, layer, use, lo[0], lo[1], PIXEL, W, a, b, D, I, J, NEAR)
            j, i = np.nonzero(J >= 0)
            count += len(j)
            at = (lo[0] + (i + .5) * PIXEL)[:, None] * right + (lo[1] + (a + j + .5) * PIXEL)[:, None] * up + D[j, i][:, None] * look
            for p, q, w in zip(I[j, i], J[j, i], at):
                s = spots.setdefault((min(node[p], node[q]), max(node[p], node[q]), int(w[0] // 4), int(w[2] // 4)), [0, w])
                s[0] += 1
        area = count * PIXEL * PIXEL
        report += ['%s %.3f 平方米 (%.1f, %.2f, %.1f) %s | %s' % (tag, s[0] * PIXEL * PIXEL, *s[1], items[k[0]]['node'][-48:], items[k[1]]['node'][-48:]) for k, s in sorted(spots.items(), key=lambda z: -z[1][0])[:12]]
        worst = max(worst, area)
        log('flicker: %s 看得见的同层重叠 %.2f 平方米' % (tag, area))
    if worst > LIMIT:
        raise RuntimeError('有会闪的重叠面：\n  ' + '\n  '.join(report))
    return worst
