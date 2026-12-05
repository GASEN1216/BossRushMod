"""百兽厅的碰撞：把原型的可走高度做成地面网格；岩壁、深渊和所有实物合成一套连续的挡墙。

读 ArtSource/BeastHall/export/scene/（layout.json、height.bin、reach.bin、walk.bin），写同目录 collision.npz。
地面越平三角形越大；台阶处压成 35 度左右的缓坡，走上去不磕脚。
挡墙只沿人真正走得到的范围立：进不去的缝直接封平，不会卡在里面。最后和原型的可达点逐个对照。
墙线从栅格里描出来是锯齿（0.125 米一级台阶，九成折角超过 10 度），贴墙斜着走会被一个个小折角绊住：
按 5 厘米重采样、沿线高斯磨平再精简，直墙就是直的，拐角磨成圆角。
"""
import json
from pathlib import Path

import contourpy
import numpy as np
from scipy import ndimage
from scipy.ndimage import gaussian_filter1d

SCENE = Path(__file__).resolve().parent.parent / 'ArtSource/BeastHall/export/scene'
BODY = 0.3          # 官方角色半径
SKIN = 0.1          # 原型按 0.42 米的身位验过，实物往外垫这么多，画面上的间隙才一样
WALL = 2.6
ROUND = 0.25        # 墙线沿线磨平的尺度（米）：盖过栅格锯齿，拐角磨成这么大的圆角
NOTCH = 0.19        # 人中心能到的范围里，比两倍这个还窄的尖角磨掉：墙上的 V 形小凹口斜着一顶就卡住


def simplify(p, tol):
    """首尾相接的折线去掉不影响形状的点。"""
    keep, stack = np.zeros(len(p), bool), [(0, len(p) // 2), (len(p) // 2, len(p) - 1)]
    keep[[0, len(p) // 2, -1]] = True
    while stack:
        a, b = stack.pop()
        if b - a < 2: continue
        d, q = p[b] - p[a], p[a + 1:b] - p[a]
        n = np.hypot(*d)
        dist = np.hypot(q[:, 0], q[:, 1]) if n < 1e-9 else np.abs(q[:, 0] * d[1] - q[:, 1] * d[0]) / n
        k = int(dist.argmax())
        if dist[k] > tol:
            keep[a + 1 + k] = True
            stack += [(a, a + 1 + k), (a + 1 + k, b)]
    return p[keep]


def smooth(line):
    """墙线去锯齿：等距重采样，沿线高斯平滑（闭合环首尾相接），再精简。"""
    closed = np.hypot(*(line[0] - line[-1])) < 1e-6
    if closed: line = line[:-1]
    ring = np.vstack([line, line[:1]]) if closed else line
    s = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(ring, axis=0).T))])
    n = max(int(s[-1] / 0.05), 8)
    u = np.linspace(0, s[-1], n, endpoint=not closed)
    p = np.stack([np.interp(u, s, ring[:, 0]), np.interp(u, s, ring[:, 1])], 1)
    # 小环（柱子、石墩）磨狠了会整圈往里缩，人就贴进实物里：尺度不超过周长的 1/25。
    p = gaussian_filter1d(p, min(ROUND, s[-1] / 25) / (s[-1] / n), axis=0, mode='wrap' if closed else 'nearest')
    if closed: p = np.vstack([p, p[:1]])
    return simplify(p, 0.012)


def build():
    doc = json.loads((SCENE / 'layout.json').read_text(encoding='utf-8'))
    g = doc['grid']
    w, h, step = g['w'], g['h'], g['step']
    height = np.fromfile(SCENE / 'height.bin', np.float32).reshape(h, w).astype(float)
    reach = np.fromfile(SCENE / 'reach.bin', np.uint8).reshape(h, w) > 0
    away, (nj, ni) = ndimage.distance_transform_edt(~reach, return_indices=True)
    away *= step
    ground = height[nj, ni]
    # 有台阶的地方磨圆，平地不动。
    rough = ndimage.maximum_filter(ground, 5) - ndimage.minimum_filter(ground, 5)
    soft = ndimage.gaussian_filter(ground, 2.0)
    ground = ground + (soft - ground) * np.clip((rough - 0.10) / 0.12, 0, 1)
    # 剩下的陡边再垫一道坡，哪儿都不超过 38 度。
    j, i = np.mgrid[-6:7, -6:7]
    ground = ndimage.grey_dilation(ground, footprint=np.ones((13, 13), bool), structure=-0.78 * step * np.hypot(i, j))

    need = away < 1.3
    verts, tris, index = [], [], {}

    def vertex(i, j):
        if (i, j) not in index:
            index[i, j] = len(verts)
            verts.append((g['x'] + i * step, ground[j, i], g['z'] + j * step))
        return index[i, j]

    def cell(i, j, n):
        if i + n >= w or j + n >= h: return
        part = need[j:j + n + 1, i:i + n + 1]
        if not part.any(): return
        block = ground[j:j + n + 1, i:i + n + 1]
        t = np.linspace(0, 1, n + 1)
        u, v = np.meshgrid(t, t)
        a, b, c, d = block[0, 0], block[0, -1], block[-1, 0], block[-1, -1]
        plane = np.where(u + v <= 1, a + (b - a) * u + (c - a) * v, d + (c - d) * (1 - u) + (b - d) * (1 - v))
        if n > 1 and np.abs(plane - block).max() > 0.03:
            for dj in (0, n // 2):
                for di in (0, n // 2): cell(i + di, j + dj, n // 2)
            return
        p = [vertex(i, j), vertex(i + n, j), vertex(i, j + n), vertex(i + n, j + n)]
        tris.append((p[0], p[2], p[1]))
        tris.append((p[1], p[2], p[3]))
    for j in range(0, h - 1, 16):
        for i in range(0, w - 1, 16): cell(i, j, 16)

    # 离最近的实物或岩壁多远。岩壁给一个身位，实物只垫 SKIN。
    fine = 2; step2 = step / fine
    xs, zs = g['x'] + np.arange((w - 1) * fine + 1) * step2, g['z'] + np.arange((h - 1) * fine + 1) * step2
    edge = ndimage.gaussian_filter(np.where(reach, -ndimage.distance_transform_edt(reach) * step, away), 1.4)
    grid = ndimage.map_coordinates(edge, np.meshgrid(np.arange(len(zs)) / fine, np.arange(len(xs)) / fine, indexing='ij'), order=1)
    room = BODY - grid
    for q in doc['solids']:
        r = (q[2] if len(q) == 3 else np.hypot(q[2], q[3])) + 1.2
        i0, i1 = np.searchsorted(xs, (q[0] - r, q[0] + r)); j0, j1 = np.searchsorted(zs, (q[1] - r, q[1] + r))
        dx, dz = np.meshgrid(xs[i0:i1] - q[0], zs[j0:j1] - q[1])
        if len(q) == 3: d = np.hypot(dx, dz) - q[2]
        else:
            ox, oz = np.abs(dx * q[4] - dz * q[5]) - q[2], np.abs(dx * q[5] + dz * q[4]) - q[3]
            d = np.hypot(np.maximum(ox, 0), np.maximum(oz, 0)) + np.minimum(np.maximum(ox, oz), 0)
        room[j0:j1, i0:i1] = np.minimum(room[j0:j1, i0:i1], d - SKIN)
    areas, _ = ndimage.label(room > BODY)
    spawn = areas[np.searchsorted(zs, doc['spawn']['z']), np.searchsorted(xs, doc['spawn']['x'])]
    body = areas == spawn                                             # 人的中心到得了的地方
    # 原型里进不去的小缝照样封掉：留着的话，人硬挤进去就出不来。
    walk = np.fromfile(SCENE / 'walk.bin', np.float32).reshape(-1, 2)
    was = np.zeros_like(body); was[np.clip(np.searchsorted(zs, walk[:, 1]), 0, len(zs) - 1), np.clip(np.searchsorted(xs, walk[:, 0]), 0, len(xs) - 1)] = True
    gap = np.median(np.diff(np.unique(np.round(walk[:, 0], 3)))) / step2
    was = ndimage.binary_closing(np.pad(was, 8), iterations=max(1, int(np.ceil(gap))))[8:-8, 8:-8]
    body &= ndimage.distance_transform_edt(~was) * step2 < 0.28
    # 开运算：中心范围里窄于 2×NOTCH 的尖、内角都磨圆，墙上对应的 V 形凹口没了；磨断的小块不再连着出生点，一并封掉。
    r = int(round(NOTCH / step2)); jj, ii = np.mgrid[-r:r + 1, -r:r + 1]
    body = ndimage.binary_opening(body, structure=ii ** 2 + jj ** 2 <= r * r)
    parts, _ = ndimage.label(body)
    body = parts == parts[np.searchsorted(zs, doc['spawn']['z']), np.searchsorted(xs, doc['spawn']['x'])]
    free = ndimage.gaussian_filter(BODY - np.where(body, -ndimage.distance_transform_edt(body), ndimage.distance_transform_edt(~body)) * step2, 1.0)
    wall_v, wall_t, length, rings = [], [], 0.0, 0
    for line in contourpy.contour_generator(xs, zs, free).lines(0.0):
        if len(line) < 8: continue
        # 墙面朝着人：网格碰撞体是单面的，反了就从背面穿进去、再从里面出不来。
        # 在磨平前的原线上逐段看左手边 10 厘米是不是人待的地方，按多数定（只看一段的话，磨平后小环一缩就判反）。
        d = np.diff(line, axis=0); k = np.hypot(*d.T) > 1e-9
        side = (line[:-1] + line[1:])[k] / 2 + np.stack([-d[k, 1], d[k, 0]], 1) / np.hypot(*d[k].T)[:, None] * 0.1
        inside = free[np.clip(np.searchsorted(zs, side[:, 1]), 0, len(zs) - 1), np.clip(np.searchsorted(xs, side[:, 0]), 0, len(xs) - 1)] < 0
        if inside.mean() > 0.5: line = line[::-1]
        line = smooth(line)
        rings += 1; length += np.hypot(*np.diff(line, axis=0).T).sum()
        for k, (x, z) in enumerate(line):
            j, i = int(np.clip(round((z - g['z']) / step), 0, h - 1)), int(np.clip(round((x - g['x']) / step), 0, w - 1))
            y = ground[j, i]
            wall_v += [(x, y - 0.8, z), (x, y + WALL, z)]
            if k:
                n = len(wall_v)
                wall_t += [(n - 4, n - 2, n - 3), (n - 3, n - 2, n - 1)]
    out = dict(ground_v=np.array(verts, np.float32), ground_t=np.array(tris, np.int32), wall_v=np.array(wall_v, np.float32), wall_t=np.array(wall_t, np.int32),
               body=np.packbits(body), body_shape=np.array(body.shape), body_origin=np.array([xs[0], zs[0], step2]))   # 人中心真正到得了的范围，局内自审拿它挑起点
    np.savez_compressed(SCENE / 'collision.npz', **out)
    v = out['ground_v'][out['ground_t']]
    n = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0])
    slope = np.degrees(np.arccos(np.abs(n[:, 1]) / np.linalg.norm(n, axis=1)))
    up = float((n[:, 1] > 0).mean())
    turn = []
    for k in range(2, len(wall_v) // 2):
        a, b, c = (np.array(wall_v[2 * q])[[0, 2]] for q in (k - 2, k - 1, k))
        if np.hypot(*(b - a)) < 1e-6 or np.hypot(*(c - b)) < 1e-6: continue
        d0, d1 = (b - a) / np.hypot(*(b - a)), (c - b) / np.hypot(*(c - b))
        turn.append(np.degrees(np.arccos(np.clip(d0 @ d1, -1, 1))))
    turn = np.array(turn)
    print('墙线折角 >10° %.1f%%，>20° %.1f%%，>35° %.1f%%' % tuple(100 * (turn > a).mean() for a in (10, 20, 35)))
    print('HALL_COLLISION_OK', json.dumps({'ground': len(tris), 'up': round(up, 3), 'steepest': round(float(slope.max()), 1), 'over45': int((slope > 45).sum()), 'wallRings': rings, 'wallMetres': round(length), 'wallTris': len(wall_t)}))
    mid = v.mean(1)
    here = body[np.clip(np.searchsorted(zs, mid[:, 2]), 0, len(zs) - 1), np.clip(np.searchsorted(xs, mid[:, 0]), 0, len(xs) - 1)]
    over = np.round(mid[(slope > 45) & here], 1)
    print('人能踩到、又陡于 45 度的', len(over), sorted({(int(x // 2 * 2), int(z // 2 * 2)) for x, _, z in over})[:60])
    # 和原型的可达点对照：少了是堵住，多了是漏了边界。
    for label, lost in (('原型走得到、这里走不到', was & ~body), ('原型走不到、这里走得到', body & ~was)):
        core, n = ndimage.label(ndimage.binary_opening(lost, iterations=3))
        spots = sorted(((int((core == k).sum()), k) for k in range(1, n + 1)), reverse=True)[:12]
        print(label, '%.1f 平方米' % (lost.sum() * step2 ** 2), [(round(c * step2 ** 2, 2), [round(float(t), 1) for t in (xs[int(m[1])], zs[int(m[0])])]) for c, k in spots for m in [ndimage.center_of_mass(core == k)]])
    print('可走面积 %.0f / 原型 %.0f 平方米' % (body.sum() * step2 ** 2, was.sum() * step2 ** 2))


if __name__ == '__main__': build()
