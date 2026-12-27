# -*- coding: utf-8 -*-
"""烟、蒸汽、扬尘共用的一套烟团图：离线把一团菜花状的体积烟从六个方向各照一遍，运行时按太阳方向混合。

图集 2×2，四种形状，每格 512²。
    A 图：从右照、从上照、从背后照、不透明度
    B 图：从左照、从下照、从正面照、消散次序（薄的地方先散）
LastShiftSmoke.shader 用这两张图把同一团烟照成清晨、黄昏、工灯底下该有的样子。
"""
from __future__ import annotations

import cv2
import numpy as np
from numba import njit, prange

SIZE, DEPTH = 512, 128


def _noise(r, first, octaves, gain):
    """三维分形噪声：每一层是一小块随机格子的平滑放大。"""
    out = np.zeros((DEPTH, SIZE, SIZE), 'f4')
    amp, total = 1., 0.
    for o in range(octaves):
        n = first * 2 ** o
        nz = max(2, n // 4 + 1)
        g = r.random((nz, n, n)).astype('f4')
        z = np.linspace(0, nz - 1, DEPTH)
        a = np.clip(np.floor(z).astype(int), 0, nz - 2)
        t = z - a
        t = t * t * (3 - 2 * t)
        plane = np.stack([cv2.resize(p, (SIZE, SIZE), interpolation=cv2.INTER_CUBIC) for p in g])
        for k in range(DEPTH):
            out[k] += amp * (plane[a[k]] * (1 - t[k]) + plane[a[k] + 1] * t[k])
        total += amp
        amp *= gain
    return out / total


@njit(parallel=True, cache=True, fastmath=True)
def _field(balls, noise, out):
    """菜花状的轮廓：一堆大小球的平滑并集，再让噪声啃边。"""
    d, h, w = out.shape
    for k in prange(d):
        z = (k + .5) / d * 2 - 1
        for j in range(h):
            y = (j + .5) / h * 2 - 1
            for i in range(w):
                x = (i + .5) / w * 2 - 1
                out[k, j, i] = 0.
                if x * x + y * y + z * z > 1.05:
                    continue
                s = 0.
                for b in range(len(balls)):
                    q = (x - balls[b, 0]) ** 2 + (y - balls[b, 1]) ** 2 + (z - balls[b, 2]) ** 2
                    if q < (balls[b, 3] + .46) ** 2:
                        s += np.exp(-(q ** .5 - balls[b, 3]) * 26.)
                if s < 1e-5:
                    continue
                g = noise[k, j, i] - .5
                e = -np.log(s + 1e-30) / 26. + .02 + g * .62
                v = min(max(-e / .20, 0.), 1.)
                out[k, j, i] = v * v * (3 - 2 * v) * min(max(.55 - 1.9 * g, .06), 1.5)


@njit(parallel=True, cache=True, fastmath=True)
def _light(D, sx, sy, sz, tx, ty, tz, A, B, thick):
    """正面朝着 z 小的一侧往里走，边走边收六个方向透进来的光。"""
    d, h, w = D.shape
    kv, kl = 9. * 2 / d, 12. * 2 / w
    kz = 12. * 2 / d
    for j in prange(h):
        for i in range(w):
            T = 1.
            tau = 0.
            c0 = c1 = c2 = c3 = c4 = c5 = 0.
            for k in range(d):
                r = D[k, j, i]
                if r < .002:
                    continue
                a = 1 - np.exp(-r * kv)
                W = T * a
                q = ((tx[k, j] - sx[k, j, i]) * kl, (ty[k, i] - sy[k, j, i]) * kl, (tz[j, i] - sz[k, j, i]) * kz, sx[k, j, i] * kl, sy[k, j, i] * kl, sz[k, j, i] * kz)
                c0 += W * (.76 * np.exp(-q[0]) + .24 * np.exp(-.22 * q[0]))
                c1 += W * (.76 * np.exp(-q[1]) + .24 * np.exp(-.22 * q[1]))
                c2 += W * (.76 * np.exp(-q[2]) + .24 * np.exp(-.22 * q[2]))
                c3 += W * (.76 * np.exp(-q[3]) + .24 * np.exp(-.22 * q[3]))
                c4 += W * (.76 * np.exp(-q[4]) + .24 * np.exp(-.22 * q[4]))
                c5 += W * (.76 * np.exp(-q[5]) + .24 * np.exp(-.22 * q[5]))
                T *= 1 - a
                tau += r
            n = max(1 - T, 1e-4)
            A[j, i, 0], A[j, i, 1], A[j, i, 2], A[j, i, 3] = c0 / n, c1 / n, c2 / n, 1 - T
            B[j, i, 0], B[j, i, 1], B[j, i, 2] = c3 / n, c4 / n, c5 / n
            thick[j, i] = tau / d


def _balls(r):
    out = [(0, 0, 0, .40)]
    for _ in range(11):
        v = r.normal(size=3) * (1, 1, .8)
        v /= np.linalg.norm(v)
        s = r.uniform(.20, .32)
        out.append((*(v * r.uniform(.34, .50)), s))
    for _ in range(64):
        p = out[r.integers(1, 12)]
        v = r.normal(size=3) + np.array(p[:3]) * 3.2
        v /= np.linalg.norm(v)
        s = r.uniform(.07, .15)
        c = np.array(p[:3]) + v * p[3] * .95
        c *= min(1, .90 / (np.linalg.norm(c) + s))
        out.append((*c, s))
    return np.array(out, 'f8')


def _cell(seed):
    r = np.random.default_rng(seed)
    n = _noise(r, 6, 6, .60)
    n = np.clip((n - n.mean()) / n.std() * .17 + .5, 0, 1)
    D = np.empty((DEPTH, SIZE, SIZE), 'f4')
    _field(_balls(r), n, D)
    sx, sy, sz = np.cumsum(D, 2, dtype='f4'), np.cumsum(D, 1, dtype='f4'), np.cumsum(D, 0, dtype='f4')
    A, B, thick = np.zeros((SIZE, SIZE, 4), 'f4'), np.zeros((SIZE, SIZE, 4), 'f4'), np.zeros((SIZE, SIZE), 'f4')
    _light(D, sx, sy, sz, sx[:, :, -1].copy(), sy[:, -1, :].copy(), sz[-1].copy(), A, B, thick)
    order = thick / np.percentile(thick[thick > 0], 97) * .75 + n.mean(0) * .5 - .12                       # 薄处、噪声低处先散
    grow = np.maximum(A[..., 3:4], .02)
    for img in (A, B):                                                                                     # 边缘外的光照往外铺，双线性采样时不带进黑边
        c = img[..., :3]
        f = cv2.GaussianBlur(c * grow, (0, 0), 7) / np.maximum(cv2.GaussianBlur(grow, (0, 0), 7), 1e-4)[..., None]
        c[:] = f + (cv2.GaussianBlur(c, (0, 0), 1.1) - f) * np.clip(A[..., 3:4] * 3 - .2, 0, 1)
    B[..., 3] = cv2.GaussianBlur(np.clip(order, 0, 1), (0, 0), 1.)
    A[..., 3] = np.clip((A[..., 3] - .02) / .96, 0, 1)
    m = np.minimum(np.arange(SIZE), np.arange(SIZE)[::-1]) / SIZE                                          # 贴着格子边的收掉，四格不串
    A[..., 3] *= np.clip(np.minimum(m[:, None], m[None]) * 24 - .3, 0, 1)
    return A, B


def build():
    """两张 1024² uint8，行 0 在下。"""
    A, B = np.zeros((SIZE * 2, SIZE * 2, 4), 'f4'), np.zeros((SIZE * 2, SIZE * 2, 4), 'f4')
    for k, seed in enumerate((3, 17, 29, 44)):
        a, b = _cell(seed)
        y, x = (k // 2) * SIZE, (k % 2) * SIZE
        A[y:y + SIZE, x:x + SIZE], B[y:y + SIZE, x:x + SIZE] = a, b
    return [np.rint(np.clip(q, 0, 1) * 255).astype('u1') for q in (A, B)]


def six(A, B, d):
    """与着色器同一条公式，给离线预览用。d = 灯在烟团坐标里的方向（右、上、朝镜头）。"""
    w = np.square(d) / np.square(d).sum()
    return w[0] * (A[..., 0] if d[0] > 0 else B[..., 0]) + w[1] * (A[..., 1] if d[1] > 0 else B[..., 1]) + w[2] * (B[..., 2] if d[2] > 0 else A[..., 2])
