# -*- coding: utf-8 -*-
"""末班编组站：敌人的寻路面贴着真实的坡走；人站在楼梯底下，最近的寻路点在地面那一层。

2026-12-25 查出跨线桥两头的寻路面只有桥头和桥面中段有顶点，中间拉成一条斜线，比真坡面最多低两米多：
人躲在楼梯底下，三维距离最近的寻路点落到头顶的桥上，追兵就会爬到头顶去。
用作者布局的真实数据复算（three.js 坐标，Unity = (x, y, -z)）：
- 每个可走格的格心：寻路面高度和逻辑网格（export/grid_height.f32）差不超过 0.25 m（主角一步能跨的高度）。
- 楼梯 / 坡道离地 3.3 m 以上的格子：人站在它正下方的地面上，最近的寻路点要在地面那一层。
  低于 3.3 m 的那一截，头顶的楼梯确实比护栏外的地面还近，单层寻路分不开，只打印数量，不判错。
反向自检：按以前的做法（坡面不单独分块）重烘一张，两条都必须报出来。
证据（ArtSource/LastShiftYard）不进公开仓库：缺证据时退出码 2，--source-only 记 PARTIAL。
"""
import argparse
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / 'ArtSource/LastShiftYard'
STEP = 0.25          # 主角一步能跨多高（ECM2 实测，SkyIsland/AGENTS.md §6.1）
HEADROOM = 3.3       # 头顶的坡高过这个数，护栏外的地面一定更近
UPSTAIRS = 0.6       # 最近点高过它就算认到了上面那层


def closest(np, points, tri):
    """每个点到一组三角形的最近点（三维）。"""
    best, at = np.full(len(points), 1e9), np.zeros((len(points), 3))
    zero = np.zeros(len(points))
    for a, u, w in zip(tri[:, 0], tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]):
        p = points - a
        uu, uw, ww, pu, pw = u @ u, u @ w, w @ w, p @ u, p @ w
        den = uu * ww - uw * uw
        if den < 1e-9:
            continue
        s, t = (ww * pu - uw * pw) / den, (uu * pw - uw * pu) / den
        edge = np.clip((pu - pw + ww - uw) / (uu + ww - 2 * uw), 0, 1)
        for s1, t1, inside in ((s, t, (s >= 0) & (t >= 0) & (s + t <= 1)), (edge, 1 - edge, None),
                               (np.clip(pu / uu, 0, 1), zero, None), (zero, np.clip(pw / ww, 0, 1), None)):
            v = a + s1[:, None] * u + t1[:, None] * w
            d = np.linalg.norm(points - v, axis=1)
            if inside is not None:
                d = np.where(inside, d, 1e9)
            m = d < best
            best[m], at[m] = d[m], v[m]
    return best, at


def judge(np, grid, walk, tri):
    """返回 (错误, 说明)。tri 是 three.js 坐标的 (N, 3, 3)。"""
    errors, notes = [], []
    lo, hi = tri.min(1), tri.max(1)
    high = np.full(grid.h.shape, np.nan)
    for t, a, b in zip(tri, lo, hi):
        i0, i1 = int(np.ceil(a[0] - grid.OX - .5)), int(np.floor(b[0] - grid.OX - .5))
        j0, j1 = int(np.ceil(a[2] - grid.OZ - .5)), int(np.floor(b[2] - grid.OZ - .5))
        if i1 < i0 or j1 < j0:
            continue
        ii, jj = np.meshgrid(np.arange(i0, i1 + 1), np.arange(j0, j1 + 1))
        x, z = grid.OX + .5 + ii, grid.OZ + .5 + jj
        u, w = t[1] - t[0], t[2] - t[0]
        den = u[0] * w[2] - w[0] * u[2]
        if abs(den) < 1e-9:
            continue
        s = ((x - t[0][0]) * w[2] - w[0] * (z - t[0][2])) / den
        q = (u[0] * (z - t[0][2]) - (x - t[0][0]) * u[2]) / den
        m = (s >= -1e-6) & (q >= -1e-6) & (s + q <= 1 + 1e-6)
        high[jj[m], ii[m]] = (t[0][1] + s * u[1] + q * w[1])[m]
    gap = np.abs(high - grid.h)
    known = np.isfinite(gap) & walk
    bad = known & (gap > STEP)
    notes.append('%d 格里寻路面和坡面最多差 %.2f m' % (known.sum(), gap[known].max()))
    if bad.any():
        j, i = np.unravel_index(np.where(bad, gap, -1).argmax(), gap.shape)
        errors.append('寻路面没贴着坡走：%d 格差过 %.2f m，最多 %.2f m，在 Unity (%.0f, %.0f)' % (bad.sum(), STEP, gap[j, i], grid.OX + .5 + i, -(grid.OZ + .5 + j)))
    # 坡面格：和左右或前后的可走格有高差
    slope = np.zeros(walk.shape, bool)
    for ax in (0, 1):
        d = np.abs(np.diff(grid.h, axis=ax)) * (walk[1:] & walk[:-1] if ax == 0 else walk[:, 1:] & walk[:, :-1])
        m = (d > .2) & (d <= .5)
        if ax == 0:
            slope[1:] |= m
            slope[:-1] |= m
        else:
            slope[:, 1:] |= m
            slope[:, :-1] |= m
    for name, a, b, strict in (('高', HEADROOM, 5.3, True), ('矮', 1.9, HEADROOM, False)):
        j, i = np.nonzero(slope & walk & (grid.h > a) & (grid.h <= b))
        if strict and len(j) < 100:
            errors.append('只找到 %d 个离地 %.1f m 以上的坡面格，楼梯底下没查到' % (len(j), HEADROOM))
            continue
        x, z = grid.OX + .5 + i, grid.OZ + .5 + j
        pts = np.concatenate([np.stack([x + dx, np.zeros(len(x)), z + dz], 1) for dx, dz in ((0, 0), (.3, .3), (-.3, .3), (.3, -.3), (-.3, -.3))])
        _, at = closest(np, pts, tri)
        up = at[:, 1] > UPSTAIRS
        if strict:
            notes.append('楼梯底下 %d 个站位都认到地面' % len(pts) if not up.any() else '')
            if up.any():
                k = int(up.argmax())
                errors.append('人站在楼梯底下，最近的寻路点落到头顶那层：%d / %d 个站位，例如 Unity (%.1f, %.1f) 认到 %.1f m 高' % (up.sum(), len(pts), pts[k, 0], -pts[k, 2], at[k, 1]))
        else:
            notes.append('头顶不到 %.1f m 的那一截有 %d / %d 个认到上面（单层寻路的限制，不判错）' % (HEADROOM, up.sum(), len(pts)))
    return errors, [n for n in notes if n]


def main():
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(encoding='utf-8')
    source_only = '--source-only' in sys.argv
    need = [ART / 'navigation.json', ART / 'export/lastshift_layout.json', ART / 'export/grid_height.f32', ART / 'export/grid_flag.u8']
    if any(not p.is_file() for p in need):
        print('LastShiftNavSurfacePropertyTest: PARTIAL 缺 ArtSource/LastShiftYard 导航 / 布局（local-only 证据）')
        return 0 if source_only else 2
    import numpy as np
    sys.path.insert(0, str(ROOT / 'tools'))
    import build_lastshift_navigation as bake
    grid = bake.Grid(ART / 'export')
    walk = (grid.f & grid.F['walkable']) != 0
    nav = json.loads((ART / 'navigation.json').read_text(encoding='utf-8'))
    v = np.array(nav['vertices'], 'f8') * (1, 1, -1)
    errors, notes = judge(np, grid, walk, v[np.array(nav['triangles'])])
    # 反向自检：坡面不单独分块（2026-12-25 以前的做法）重烘一张，两条都要红
    p = nav['params']
    args = argparse.Namespace(clearance=p['clearance'], min_clearance=p['minClearance'], cliff=p['cliff'], simplify=p['simplify'])
    slope, bake.SLOPE = bake.SLOPE, 1e9
    try:
        mesh, _, _ = bake.bake(grid, args, p['simplify'])
    finally:
        bake.SLOPE = slope
    old, _ = judge(np, grid, walk, np.array(mesh.vertices, 'f8')[np.array(mesh.triangles)])
    for word in ('没贴着坡走', '落到头顶那层'):
        if not any(word in e for e in old):
            errors.append('反向自检没红：坡面不分块重烘以后，「%s」没有报出来' % word)
    for e in errors:
        print('  ' + e)
    print('LastShiftNavSurfacePropertyTest: ' + ('FAIL' if errors else 'PASS（' + '；'.join(notes) + '）'))
    return 1 if errors else 0


if __name__ == '__main__':
    raise SystemExit(main())
