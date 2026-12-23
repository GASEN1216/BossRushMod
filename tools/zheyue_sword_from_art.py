"""折月的剑：照画师原画的轮廓立成模型，原画直接当贴图，2026-12-22。

输入 docs/guides/images/zheyue-2026-12-22/zheyue.png（画师交付，透明底，剑尖朝右上），输出
    Assets/Bestiary/Bodies/zheyue/part_00.brcm（手上的剑，也是地上掉的剑）
    Assets/Items/zheyue.png（物品图标，512×512）
坐标（Unity）：剑尖朝 +Y，刀刃朝 +X，刀背朝 -X，原点在握处；正面朝 -Z，背面是镜像的同一幅画。
断面：刀身是有棱的刃（刃口收到零，棱在银刃和绿面的交界上，刀背留一道窄面）；龙头、金角、剑柄按轮廓鼓成圆的。
打印的 CURVE 是刀身中线，ZheyueHandVisual 的 Root / Tip / Blade 要和它一致。

用法：python -X utf8 tools/zheyue_sword_from_art.py [--preview <目录>]
最后一行打印 ZHEYUE_SWORD_PASS。
"""

import argparse
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.spatial import Delaunay

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_pack as bbp  # noqa: E402
import collectible_showcase_pack as csp  # noqa: E402

ART = ROOT / 'docs/guides/images/zheyue-2026-12-22/zheyue.png'
LENGTH = 1.52          # 全长，米
GRIP = (0.075, 0.232)  # 剑柄占全长的哪一段，握点取中间
HEAD_END = 0.345       # 从这儿往上只有刀身
BLADE = 0.021          # 刀身半厚
STEP = 9               # 网格点距，像素
CREASE = 32.0


def split_normals(pos, tri):
    """相邻面夹角小于 CREASE 的共用法线，棱上的分开。"""
    a, b, c = pos[tri[:, 0]], pos[tri[:, 1]], pos[tri[:, 2]]
    face = np.cross(b - a, c - a)
    unit = face / np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-12)
    around = [[] for _ in range(len(pos))]
    for f, t in enumerate(tri):
        for v in t:
            around[v].append(f)
    limit, keep, out, index = np.cos(np.radians(CREASE)), {}, [], np.zeros_like(tri)
    for f, t in enumerate(tri):
        for k, v in enumerate(t):
            mates = [g for g in around[v] if unit[g] @ unit[f] >= limit]
            n = face[mates].sum(0)
            n = n / max(np.linalg.norm(n), 1e-12)
            key = (int(v),) + tuple(np.round(n, 2))
            if key not in keep:
                keep[key] = len(out)
                out.append((v, n))
            index[f, k] = keep[key]
    return np.array([o[0] for o in out]), np.array([o[1] for o in out]), index


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--preview')
    args = ap.parse_args()
    art = Image.open(ART).convert('RGBA')
    rgba = np.asarray(art).astype(np.float32)
    size = rgba.shape[0]
    assert rgba.shape[1] == size, '原画要是正方形'
    mask = rgba[..., 3] > 128
    label, n = nd.label(mask)
    if n > 1:
        mask = label == 1 + int(np.argmax(nd.sum(mask, label, range(1, n + 1))))
    mask = nd.binary_fill_holes(mask)

    # 摆正：柄尾到刀尖那条线竖起来
    ys, xs = np.nonzero(mask)
    pts = np.stack([xs, ys], 1).astype(np.float64)
    along = pts @ np.array([1.0, -1.0])
    foot, tip = pts[along.argmin()], pts[along.argmax()]
    up = (tip - foot) / np.linalg.norm(tip - foot)      # 像素坐标，y 朝下
    right = np.array([-up[1], up[0]])                   # 剑竖起来以后的右边：刀刃这一侧
    metre = LENGTH / np.linalg.norm(tip - foot)
    def local(p):
        q = np.asarray(p, np.float64) - foot
        return q @ right, q @ up / np.linalg.norm(tip - foot)
    px, pt = local(pts)
    grip = (pt > GRIP[0]) & (pt < GRIP[1])
    origin = np.array([np.median(px[grip]), (GRIP[0] + GRIP[1]) * 0.5])

    # 每一截的左右边界（刀身只有一段，直接量）
    bins = 700
    lo, hi = np.full(bins + 1, np.inf), np.full(bins + 1, -np.inf)
    where = np.clip((pt * bins).astype(int), 0, bins)
    np.minimum.at(lo, where, px)
    np.maximum.at(hi, where, px)
    wide = hi - lo
    blade_wide = np.nanmax(np.where(np.isfinite(wide), wide, 0)[int(HEAD_END * bins) + 20:])

    # 圆的部分：离边多远、这一处能塞下多大的圆
    dist = nd.distance_transform_edt(mask)
    radius = np.zeros_like(dist)
    ridge = mask & (dist >= nd.maximum_filter(dist, 5) - 0.35)
    for y, x in sorted(zip(*np.nonzero(ridge)), key=lambda q: dist[q]):
        r = int(np.ceil(dist[y, x]))
        yy, xx = np.ogrid[-r:r + 1, -r:r + 1]
        y0, x0 = max(0, y - r), max(0, x - r)
        y1, x1 = min(size, y + r + 1), min(size, x + r + 1)
        disc = (yy * yy + xx * xx <= dist[y, x] ** 2)[y0 - y + r:y1 - y + r, x0 - x + r:x1 - x + r]
        region = radius[y0:y1, x0:x1]
        region[disc] = np.maximum(region[disc], dist[y, x])
    radius = nd.gaussian_filter(np.maximum(radius, dist), 3) * mask
    radius = np.maximum(radius, dist)

    def height(p):
        x, t = local(p)
        x, t = np.atleast_1d(x), np.atleast_1d(t)
        yi, xi = np.clip(np.atleast_2d(p)[:, 1], 0, size - 1), np.clip(np.atleast_2d(p)[:, 0], 0, size - 1)
        d = nd.map_coordinates(dist, [yi, xi], order=1)
        r = np.maximum(nd.map_coordinates(radius, [yi, xi], order=1), 1.0)
        puff = np.sqrt(np.clip(r * r - (r - np.minimum(d, r)) ** 2, 0, None)) * metre
        puff = 0.105 * np.tanh(puff / 0.105)            # 龙头大，不让它鼓成球
        b = np.clip(t * bins, 0, bins)
        l, h = np.interp(b, np.arange(bins + 1), np.where(np.isfinite(lo), lo, 0)), np.interp(b, np.arange(bins + 1), np.where(np.isfinite(hi), hi, 1))
        f = np.clip((x - l) / np.maximum(h - l, 1e-3), 0, 1)
        flat = np.interp(f, [0, 0.16, 0.60, 1.0], [0.34, 0.86, 1.0, 0.0]) * BLADE * np.clip((h - l) / blade_wide, 0, 1) ** 0.7
        k = np.clip((t - (HEAD_END - 0.035)) / 0.035, 0, 1)
        return np.maximum(puff * (1 - k) + flat * k, 0.0012)

    # 网格点：轮廓一圈 + 刀身的棱 + 里面匀着撒
    import contourpy
    smooth = nd.gaussian_filter(mask.astype(np.float32), 1.0)
    rings = [ln for ln in contourpy.contour_generator(z=smooth).lines(0.5) if len(ln) > 60]
    outline = max(rings, key=len)
    seg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(outline, axis=0), axis=1))]
    count = int(seg[-1] / (STEP * 0.75))
    ring = np.stack([np.interp(np.linspace(0, seg[-1], count, endpoint=False), seg, outline[:, i]) for i in (0, 1)], 1)
    corner = np.array([tip, foot])
    ring[np.linalg.norm(ring[:, None] - corner[None], axis=2).argmin(0)] = corner
    lines = []
    for f in (0.16, 0.60):
        for t in np.r_[np.arange(HEAD_END + 0.004, 0.975, STEP * metre / LENGTH), 0.981, 0.987, 0.992]:
            b = t * bins
            x = np.interp(b, np.arange(bins + 1), lo) * (1 - f) + np.interp(b, np.arange(bins + 1), hi) * f
            lines.append(foot + up * t * np.linalg.norm(tip - foot) + right * x)
    gx, gy = np.meshgrid(np.arange(0, size, STEP), np.arange(0, size, STEP * 0.866))
    gx = gx + (np.arange(gy.shape[0])[:, None] % 2) * STEP * 0.5
    grid = np.stack([gx.ravel(), gy.ravel()], 1)
    lines = np.array(lines)
    inside = nd.map_coordinates(dist, [grid[:, 1], grid[:, 0]], order=1, mode='constant') > STEP * 0.55
    _, gt = local(grid)
    grid = grid[inside & (gt < HEAD_END)]
    lines = lines[nd.map_coordinates(dist, [lines[:, 1], lines[:, 0]], order=1) > 0.9]
    flat_pts = np.concatenate([ring, lines, grid])
    tri = Delaunay(flat_pts).simplices
    mid = flat_pts[tri].mean(1)
    keep = nd.map_coordinates(smooth, [mid[:, 1], mid[:, 0]], order=1) > 0.5
    tri = tri[keep]
    e1, e2 = flat_pts[tri[:, 1]] - flat_pts[tri[:, 0]], flat_pts[tri[:, 2]] - flat_pts[tri[:, 0]]
    area = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]
    tri = tri[np.abs(area) > 0.5]
    area = area[np.abs(area) > 0.5]
    tri[area < 0] = tri[area < 0][:, ::-1]

    # 正反两面 + 边上一圈
    h = height(flat_pts)
    x, t = local(flat_pts)
    X, Y = (x - origin[0]) * metre, (t - origin[1]) * LENGTH
    m = len(flat_pts)
    pos = np.concatenate([np.stack([X, Y, -h], 1), np.stack([X, Y, h], 1)])
    a, b, c = pos[tri[:, 0]], pos[tri[:, 1]], pos[tri[:, 2]]
    front = tri if np.cross(b - a, c - a)[:, 2].mean() < 0 else tri[:, ::-1]
    faces = [front, front[:, ::-1] + m]
    edges = {}
    for f in front:
        for i in range(3):
            e = (int(f[i]), int(f[(i + 1) % 3]))
            edges[e] = edges.get(e, 0) + 1
    rim = [e for e in edges if (e[1], e[0]) not in edges]
    faces.append(np.array([[q, p, p + m] for p, q in rim] + [[q, p + m, q + m] for p, q in rim]))
    faces = np.concatenate(faces)

    # 贴图坐标往里收一点，边上不露底；画外面用最近的颜色垫满
    pull = np.maximum(1.8 - nd.map_coordinates(dist, [flat_pts[:, 1], flat_pts[:, 0]], order=1), 0)
    gyx = np.stack(np.gradient(nd.gaussian_filter(dist, 2)), -1)
    g = np.stack([nd.map_coordinates(gyx[..., i], [flat_pts[:, 1], flat_pts[:, 0]], order=1) for i in (1, 0)], 1)
    tex_at = flat_pts + g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-6) * pull[:, None]
    uv = np.stack([(tex_at[:, 0] + 0.5) / size, 1 - (tex_at[:, 1] + 0.5) / size], 1)
    uv = np.clip(np.concatenate([uv, uv]), 0, 1)
    solid = nd.binary_erosion(rgba[..., 3] > 250, iterations=1)
    near = nd.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    colour = Image.fromarray(rgba[..., :3][near[0], near[1]].astype(np.uint8))

    pick, normal, index = split_normals(pos, faces)
    verts, uvs = pos[pick].astype('<f4'), uv[pick].astype('<f4')
    raw = b'BRMS' + struct.pack('<iiii', 1, len(verts), index.size, 16) + struct.pack('<6f', *verts.min(0), *verts.max(0))
    raw += verts.tobytes() + normal.astype('<f4').tobytes() + uvs.tobytes() + index.astype('<u2').tobytes()
    assert len(verts) < 65536
    out = ROOT / 'Assets/Bestiary/Bodies/zheyue/part_00.brcm'
    out.parent.mkdir(parents=True, exist_ok=True)
    wrote = bbp.write_brcm(out, csp.quantize_mesh(raw), csp.build_texture(colour, 1024), 1024)
    icon(art)

    # 刀身中线：给刃光、计数的金线和拖尾用
    print('CURVE  y / 刀背 x / 刀刃 x（米）')
    for t in np.linspace(HEAD_END, 0.985, 9):
        b = t * bins
        l, r = (np.interp(b, np.arange(bins + 1), s) for s in (lo, hi))
        print('  %.3f  %.4f  %.4f' % ((t - origin[1]) * LENGTH, (l - origin[0]) * metre, (r - origin[0]) * metre))
    print('尺寸', np.round(verts.min(0), 3), np.round(verts.max(0), 3), '三角', len(index), '顶点', len(verts))
    if args.preview:
        folder = Path(args.preview)
        folder.mkdir(parents=True, exist_ok=True)
        np.savez(folder / 'zheyue_sword.npz', v=verts, n=normal, uv=uvs, i=index)
        colour.save(folder / 'zheyue_sword.png')
    print('ZHEYUE_SWORD_PASS', wrote)


def icon(art):
    """原画裁到四周留 2%，缩成 512。"""
    box = art.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox()
    side = int(max(box[2] - box[0], box[3] - box[1]) / 0.96)
    cx, cy = (box[0] + box[2]) // 2, (box[1] + box[3]) // 2
    sheet = Image.new('RGBA', (side, side), (0, 0, 0, 0))
    sheet.paste(art.crop(box), (box[0] - cx + side // 2, box[1] - cy + side // 2))
    premul = np.asarray(sheet).astype(np.float32)
    premul[..., :3] *= premul[..., 3:] / 255
    small = np.stack([np.asarray(Image.fromarray(premul[..., i]).resize((512, 512), Image.LANCZOS)) for i in range(4)], -1)
    alpha = np.clip(small[..., 3:], 0, 255)
    small[..., :3] = np.where(alpha > 0.5, small[..., :3] * 255 / np.maximum(alpha, 0.5), 0)
    small[..., 3:] = alpha
    Image.fromarray(np.clip(np.round(small), 0, 255).astype(np.uint8), 'RGBA').save(ROOT / 'Assets/Items/zheyue.png', optimize=True)


if __name__ == '__main__':
    main()
