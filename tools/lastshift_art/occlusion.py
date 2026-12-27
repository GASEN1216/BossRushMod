# -*- coding: utf-8 -*-
"""遮蔽：0.4 m 一格的三维体积（墙角、檐下、货堆之间），4 cm 一格的贴地接触阴影，车辆逐顶点；外加头顶遮不遮雨。

没有接触阴影，东西就像浮在地上；这一步是「塑料感」和「站得住」的分界。
"""
from __future__ import annotations

import cv2
import numpy as np
from numba import njit, prange

from .assemble import _raster

BOX = (-92., -.2, -74., 184., 12.4, 148.)                             # 原点与跨度
CELL, STEP = .2, .4
SHED = .1                                                             # 遮雨图一格多大
REACH = np.array([.22, .45, .75, 1.15, 1.7, 2.4, 3.3, 4.6])
INDOOR_LAMPS = ((-45., 13.), (44., 9.8))                              # 立在屋里的两盏工灯（杆位）：维修棚北墙内、押运库前墙内


@njit(cache=True)
def _fill(T, W, G, x0, y0, z0, cell):
    nx, ny, nz = G.shape
    for k in range(len(T)):
        a, b, c = T[k, 0], T[k, 1], T[k, 2]
        e = max(np.sqrt(((b - a) ** 2).sum()), np.sqrt(((c - a) ** 2).sum()), np.sqrt(((c - b) ** 2).sum()))
        n = int(e / (cell * .55)) + 1
        for i in range(n + 1):
            for j in range(n + 1 - i):
                u, v = i / n, j / n
                p = a + (b - a) * u + (c - a) * v
                X, Y, Z = int((p[0] - x0) / cell), int((p[1] - y0) / cell), int((p[2] - z0) / cell)
                if 0 <= X < nx and 0 <= Y < ny and 0 <= Z < nz and G[X, Y, Z] < W[k]:
                    G[X, Y, Z] = W[k]


def _dirs(n=30):
    k = np.arange(n) + .5
    y = 1 - 1.25 * k / n                                             # 上半球为主，略过水平线
    a = np.pi * (1 + 5 ** .5) * k
    s = np.sqrt(1 - y * y)
    return np.stack([np.cos(a) * s, y, np.sin(a) * s], 1)


@njit(parallel=True, cache=True)
def _march(G, x0, y0, z0, cell, O, step, dirs, reach):
    """每个采样点朝各方向看有没有东西挡着，近处挡得多、远处挡得少。"""
    nx, ny, nz = O.shape
    gx, gy, gz = G.shape
    m = len(dirs)
    for i in prange(nx):
        for j in range(ny):
            for k in range(nz):
                px, py, pz = x0 + (i + .5) * step, y0 + (j + .5) * step, z0 + (k + .5) * step
                X, Y, Z = int((px - x0) / cell), int((py - y0) / cell), int((pz - z0) / cell)
                if G[min(X, gx - 1), min(Y, gy - 1), min(Z, gz - 1)] > 140:
                    O[i, j, k] = -1.
                    continue
                tot = 0.
                for d in range(m):
                    light = 1.
                    for t in range(len(reach)):
                        X = int((px + dirs[d, 0] * reach[t] - x0) / cell)
                        Y = int((py + dirs[d, 1] * reach[t] - y0) / cell)
                        Z = int((pz + dirs[d, 2] * reach[t] - z0) / cell)
                        if Y >= gy or X < 0 or Z < 0 or X >= gx or Z >= gz:
                            break
                        if Y < 0:
                            light *= .55
                            break
                        g = G[X, Y, Z]
                        if g:
                            light *= 1 - g / 255. * (1. / (1. + (reach[t] / 3.2) ** 2))
                            if light < .1:
                                break
                    tot += light
                O[i, j, k] = tot / m


def volume(solid, roofs, log=print):
    """返回 uint8 (nz, ny, nx)（x 变得最快，和 3D 贴图的内存次序一致）。"""
    x0, y0, z0, sx, sy, sz = BOX
    G = np.zeros((int(sx / CELL), int(sy / CELL), int(sz / CELL)), 'u1')
    _fill(np.ascontiguousarray(solid, 'f8'), np.full(len(solid), 255, 'u1'), G, x0, y0, z0, CELL)
    _fill(np.ascontiguousarray(roofs, 'f8'), np.full(len(roofs), 110, 'u1'), G, x0, y0, z0, CELL)
    O = np.zeros((int(round(sx / STEP)), int(round(sy / STEP)), int(round(sz / STEP))), 'f4')
    _march(G, x0, y0, z0, CELL, O, STEP, _dirs(), REACH)
    # 实心格子里没有意义，拿邻居的平均值往里推两格，插值时不会渗出黑边
    for _ in range(3):
        bad = O < 0
        if not bad.any():
            break
        val, cnt = np.zeros_like(O), np.zeros_like(O)
        good = np.where(bad, 0, O)
        ok = (~bad).astype('f4')
        for ax in range(3):
            for s in (-1, 1):
                val += np.roll(good, s, ax)
                cnt += np.roll(ok, s, ax)
        O = np.where(bad & (cnt > 0), val / np.maximum(cnt, 1), O)
    O = np.where(O < 0, .55, O)
    open_ = np.percentile(O, 92)
    O = np.clip(O / open_, 0, 1)
    # 遮蔽按「屋顶盖着」算，灯头贴着屋面底下几乎全黑；人进屋、屋面一收，就剩一盏死黑的灯。灯头那几格至少和同一竖列齐腰处一样亮，
    # 只动杆边一小块、只到 4.4 米：外墙面和屋面朝上那面取样都够不着
    row = lambda v, o, n: int(np.clip((v - o) / STEP, 0, n - 1))
    for x, z in INDOOR_LAMPS:
        i, k = slice(row(x - .8, x0, O.shape[0]), row(x + .8, x0, O.shape[0]) + 1), slice(row(z - 1., z0, O.shape[2]), row(z + .3, z0, O.shape[2]) + 1)
        a, b, low = row(2.8, y0, O.shape[1]), row(4.4, y0, O.shape[1]) + 1, row(2., y0, O.shape[1])
        O[i, a:b, k] = np.maximum(O[i, a:b, k], O[i, low:low + 1, k])
    log('volume', O.shape, 'open %.2f mean %.2f' % (open_, O.mean()))
    return np.rint(O.transpose(2, 1, 0) * 255).astype('u1')


def contact(solid, leaves, dom, w, h):
    """地坪遮蔽图 (h, w) uint8，255 = 敞亮。"""
    cell = dom.sx / w
    out = np.zeros((h, w), 'f4')
    for T, lo, hi, sigma, k in ((solid, .02, .40, .085, .66), (solid, .15, 1.6, .42, .62), (solid, 1.0, 5.6, 1.5, .38), (leaves, .0, 1.1, .22, .50)):
        if not len(T):
            continue
        a, b = T[:, :, 1].min(1), T[:, :, 1].max(1)
        q = T[(b >= lo) & (a <= hi)].copy()
        q[:, :, 1] = np.clip(q[:, :, 1], lo, hi)
        H = np.full((h, w), -1e9, 'f4')
        _raster(np.ascontiguousarray(q, 'f8'), dom.x0, dom.z0, cell, w, h, H, lo, hi)
        m = (H > -1e8).astype('f4')
        out += cv2.GaussianBlur(m, (0, 0), sigma / cell) * k
    return np.rint((1 - np.clip(out, 0, .80)) * 255).astype('u1')


def cover(T):
    """头顶遮雨的宽面（屋顶、顶棚、桥面、悬着的机车）→ (多高, 离檐口多远)。电线、灯臂、栏杆这些窄条不算。"""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    T = T[(np.abs(n[:, 1]) > .35 * np.linalg.norm(n, axis=1)) & (T[:, :, 1].min(1) > 1.7)]
    w, h = int(BOX[3] / SHED), int(BOX[5] / SHED)
    H = np.full((h, w), -1e9, 'f4')
    _raster(np.ascontiguousarray(T, 'f8'), BOX[0], BOX[2], SHED, w, h, H, -1e8, 1e8)
    m = cv2.morphologyEx(cv2.morphologyEx((H > 0).astype('u1'), cv2.MORPH_CLOSE, np.ones((3, 3), 'u1')), cv2.MORPH_OPEN, np.ones((9, 9), 'u1'))
    return np.where(m > 0, cv2.dilate(H, np.ones((5, 5), 'u1')), -1e9), cv2.distanceTransform(m, cv2.DIST_L2, 5) * SHED


def _dry(d):
    t = np.clip((d - .1) / .4, 0, 1)
    return t * t * (3 - 2 * t)


def sheltered(field, P, N):
    """逐顶点，1 = 淋不到雨。竖面看它朝着的那一侧：外墙照样挨淋，屋里的墙是干的。"""
    H, d = field
    x = np.clip(((P[:, 0] + N[:, 0] * .45 - BOX[0]) / SHED).astype(int), 0, H.shape[1] - 1)
    z = np.clip(((P[:, 2] + N[:, 2] * .45 - BOX[2]) / SHED).astype(int), 0, H.shape[0] - 1)
    return _dry(d[z, x]) * (P[:, 1] < H[z, x] - .35)


def sheltered_ground(field, dom, w, h):
    """铺成地坪图 (h, w)。雨是斜着飘的，檐口底下的干湿分界不是一条直线。"""
    x = (dom.x0 + (np.arange(w, dtype='f4') + .5) * (dom.sx / w) - BOX[0]) / SHED - .5
    z = (dom.z0 + (np.arange(h, dtype='f4') + .5) * (dom.sz / h) - BOX[2]) / SHED - .5
    x, z = np.broadcast_to(x[None], (h, w)).copy(), np.broadcast_to(z[:, None], (h, w)).copy()
    d = cv2.remap(field[1].astype('f4'), x, z, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
    m = d > 0
    d[m] += .07 * np.sin(x[m] * .52 + 1.7 * np.sin(z[m] * .31)) + .05 * np.sin(z[m] * .83 + 1.3 * np.sin(x[m] * .67))
    return _dry(d)


@njit(parallel=True, cache=True)
def _points(G, x0, y0, z0, cell, P, N, dirs, reach, out):
    gx, gy, gz = G.shape
    for i in prange(len(P)):
        tot, wsum = 0., 0.
        for d in range(len(dirs)):
            c = dirs[d, 0] * N[i, 0] + dirs[d, 1] * N[i, 1] + dirs[d, 2] * N[i, 2]
            s = 1. if c >= 0 else -1.
            c = abs(c)
            light = 1.
            for t in range(len(reach)):
                r = reach[t]
                X = int((P[i, 0] + N[i, 0] * cell * .9 + s * dirs[d, 0] * r - x0) / cell)
                Y = int((P[i, 1] + N[i, 1] * cell * .9 + s * dirs[d, 1] * r - y0) / cell)
                Z = int((P[i, 2] + N[i, 2] * cell * .9 + s * dirs[d, 2] * r - z0) / cell)
                if X < 0 or Y < 0 or Z < 0 or X >= gx or Y >= gy or Z >= gz:
                    break
                if G[X, Y, Z]:
                    light = (r / reach[-1]) ** .6 * .8
                    break
            tot += light * (c + .15)
            wsum += c + .15
        out[i] = tot / wsum


def vertices(T, P, N, cell=.09):
    """单件自遮蔽（车辆）：在自己的包围盒里建一套体素。"""
    lo = T.reshape(-1, 3).min(0) - cell * 2
    n = np.ceil((T.reshape(-1, 3).max(0) + cell * 2 - lo) / cell).astype(int)
    G = np.zeros(tuple(n), 'u1')
    _fill(np.ascontiguousarray(T, 'f8'), np.full(len(T), 255, 'u1'), G, *lo, cell)
    out = np.zeros(len(P), 'f4')
    _points(G, *lo, cell, P.astype('f8'), N.astype('f8'), _dirs(36), np.array([.16, .28, .45, .7, 1.05, 1.5]), out)
    return np.clip(out ** 1.1, .25, 1)
