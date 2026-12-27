"""百兽厅会动的面：水面光网、尾端云层两张图，和铺在每片水上的网格（系统 Python，由 beast_hall_pack.py 调用）。

  python -X utf8 tools/beast_hall_fx.py 出图目录     单独出两张图看

光网是 16 帧首尾相接的动画，每帧上下左右都能接：局内按 3 米一格铺在水上，前后两帧叠着淡，所以流得匀。
云层一张可以无限接着铺的图，局内两层朝不同方向慢慢漂，岚君从两层中间游过去。
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

FRAMES, FRAME, PAD, TILE = 4, 256, 6, 3.0        # 4×4 帧，每帧 256 像素、四边各留 6 像素接边，管 3 米
STEP = 0.5                                       # 水面网格多密


def caustics():
    """水底晃动的光网：一堆绕小圈走的点，两点之间的分界线就是亮线。"""
    rng = np.random.default_rng(7)
    inner = FRAME - PAD * 2
    cells = 6
    home = (np.stack(np.meshgrid(np.arange(cells), np.arange(cells)), 2).reshape(-1, 2) + rng.uniform(0.12, 0.88, (cells * cells, 2))) / cells
    phase, sweep, way = rng.uniform(0, 2 * np.pi, len(home)), rng.uniform(0.028, 0.05, len(home)), rng.choice([-1, 1], len(home))
    g = (np.arange(inner) + 0.5) / inner
    x, y = np.meshgrid(g, g)
    atlas = np.zeros((FRAMES * FRAME,) * 2, np.float32)
    for f in range(FRAMES * FRAMES):
        t = 2 * np.pi * f / FRAMES ** 2
        # 整张先扭一下，线才弯、粗细才不匀。
        wx = x + 0.024 * np.sin(2 * np.pi * (y * 2 + 0.3) + t) + 0.012 * np.sin(2 * np.pi * (y * 5 + x) - t)
        wy = y + 0.024 * np.sin(2 * np.pi * (x * 2 + 0.7) - t) + 0.012 * np.sin(2 * np.pi * (x * 5 - y) + t)
        at = home + sweep[:, None] * np.stack([np.cos(way * t + phase), np.sin(way * t + phase)], 1)
        near = np.full((2, inner, inner), 9.0, np.float32)
        for p in at:
            dx, dy = wx - p[0], wy - p[1]
            d = np.hypot(dx - np.round(dx), dy - np.round(dy))
            near[1] = np.minimum(near[1], np.maximum(d, near[0])); near[0] = np.minimum(near[0], d)
        gap = (near[1] - near[0]) * cells
        line = np.exp(-(gap / 0.055) ** 1.1) * 0.8 + np.exp(-(gap / 0.36) ** 1.5) * 0.2
        line *= 0.25 + 1.1 * np.clip(near[0] * cells * 1.25 - 0.1, 0, 1) ** 1.5        # 三条线碰头的地方最亮
        line = ndimage.gaussian_filter(line, 0.7, mode='wrap')
        cy, cx = divmod(f, FRAMES)
        atlas[cy * FRAME:(cy + 1) * FRAME, cx * FRAME:(cx + 1) * FRAME] = np.pad(line, PAD, 'wrap')
    return np.clip(atlas, 0, 1)


def noise(size, beats, seed):
    """能接的平滑噪声：beats 是一张图里几个起伏。"""
    v = np.random.default_rng(seed).random((beats, beats))
    return ndimage.zoom(np.pad(v, 2, 'wrap'), size / beats, order=3, mode='grid-wrap', grid_mode=True)[int(2 * size / beats):, int(2 * size / beats):][:size, :size]


def cloud(size=1024):
    """一层云：颜色里是受光的明暗，透明度是厚薄。"""
    def pile(seed): return sum(noise(size, b, seed + b) * a for b, a in ((4, .46), (7, .28), (15, .15), (31, .075), (62, .035)))
    warp = [(pile(s) - 0.5) * 120 for s in (100, 300)]
    j, i = np.meshgrid(np.arange(size), np.arange(size), indexing='ij')
    h = ndimage.map_coordinates(pile(500), [j + warp[0], i + warp[1]], order=1, mode='grid-wrap')
    h = (h - np.percentile(h, 2)) / (np.percentile(h, 98) - np.percentile(h, 2))
    alpha = np.clip((h - 0.42) / 0.46, 0, 1); alpha = alpha * alpha * (3 - 2 * alpha)
    soft = ndimage.gaussian_filter(h, 8, mode='wrap')
    rim = soft - np.roll(np.roll(soft, 13, 0), 9, 1)                     # 光从画面左上来
    light = np.clip(0.62 + rim * 3.3 + (h - 0.6) * 0.3, 0.26, 1)
    return light.astype(np.float32), alpha.astype(np.float32)


def water(pools, height):
    """每片水一份网格：3 米一格对齐，坐标是格内 0–1；大水面平，小水洼贴着地。原型坐标。"""
    parts, rows = [], []
    for p in pools:
        c, s = np.cos(p['yaw']), np.sin(p['yaw'])
        ex, ez = np.hypot(p['rx'] * c, p['rz'] * s), np.hypot(p['rx'] * s, p['rz'] * c)
        xs = np.arange(np.floor((p['x'] - ex) / STEP), np.ceil((p['x'] + ex) / STEP)) * STEP
        zs = np.arange(np.floor((p['z'] - ez) / STEP), np.ceil((p['z'] + ez) / STEP)) * STEP
        tri, uv = [], []
        for x in xs:
            for z in zs:
                quad = np.array([[x, z], [x, z + STEP], [x + STEP, z + STEP], [x + STEP, z]])
                d = quad - [p['x'], p['z']]
                r = np.hypot((d[:, 0] * c - d[:, 1] * s) / p['rx'], (d[:, 0] * s + d[:, 1] * c) / p['rz'])
                if r.min() > 1: continue
                y = np.nan_to_num(height(quad[:, 0], quad[:, 1]), nan=p['y']) + 0.02
                y = np.maximum(y, p['y'] + 0.02) if p['rx'] >= 3 else y + 0.015
                v = np.column_stack([quad[:, 0], y, quad[:, 1]])
                local = (quad - np.floor((quad[0] + 1e-6) / TILE) * TILE) / TILE
                tri += [v[[0, 1, 2]], v[[0, 2, 3]]]; uv += [local[[0, 1, 2]], local[[0, 2, 3]]]
        P = np.array(tri); parts.append((P, np.tile([0.0, 1.0, 0.0], (len(P), 3, 1)), np.array(uv)))
        tint = [int(p['shallow'][k:k + 2], 16) / 255 for k in (1, 3, 5)]
        rows.append([p['x'], p['y'], -p['z'], p['rx'], p['rz'], round(float(p['yaw']), 4), *[round(v, 3) for v in tint], p['foam']])
    return parts, rows


if __name__ == '__main__':
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
    Image.fromarray((caustics() * 255).astype(np.uint8)).save(out / 'water.png')
    light, alpha = cloud()
    base = np.array([46, 66, 84.0])
    two = np.tile(light[..., None] * [226, 214, 206] * alpha[..., None] + base * (1 - alpha[..., None]), (2, 2, 1))
    Image.fromarray(two.astype(np.uint8)).resize((1024, 1024)).save(out / 'cloud.png')
