"""岚晶簇模型（岚眼里可以敲碎的那一簇，2026-12-22）：程序生成网格与贴图 → Assets/Bestiary/Bodies/deploy_storm_cluster/part_00.brcm。

造型照岚晶图标（Assets/Items/bestiary_item_storm_crystal.png）：棕琥珀色的六棱晶柱，刻面上有鎏金裂纹，底下一圈风化碎石。
坐标直接用 Unity 的（Y 朝上、原点在底面中心），硬边刻面；贴图 1024，压成 DXT1。运行时 StormSurgeCluster 用同一份网格做碰撞。

用法：python -X utf8 tools/storm_cluster_mesh.py [--preview <png>]
"""

import argparse
import math
import random
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_pack as bbp  # noqa: E402
import collectible_showcase_pack as csp  # noqa: E402

OUT = Path('Assets/Bestiary/Bodies/deploy_storm_cluster/part_00.brcm')
TEX = 1024
STRIPS = 12                 # 晶体刻面条，占贴图左侧 3/4
CRYSTAL_U = 0.75

# 高（米）、半径、离中心多远、方位角（度）、往外倾几度
CRYSTALS = [
    (1.62, 0.25, 0.02, 0, 4), (1.18, 0.21, 0.30, 35, 17), (1.02, 0.19, 0.33, 118, 21), (1.26, 0.20, 0.29, 205, 15),
    (0.82, 0.17, 0.40, 285, 27), (0.62, 0.14, 0.55, 70, 34), (0.55, 0.13, 0.56, 160, 38), (0.68, 0.14, 0.52, 325, 32), (0.46, 0.12, 0.60, 245, 42),
]
ROCKS = 13


class Mesh:
    def __init__(self):
        self.pos, self.nrm, self.uv, self.idx = [], [], [], []

    def tri(self, a, b, c, ua, ub, uc, out):
        n = np.cross(b - a, c - a)
        length = np.linalg.norm(n)
        if length < 1e-9:
            return
        n = n / length
        if np.dot(n, out) < 0:
            b, c, ub, uc, n = c, b, uc, ub, -n
        base = len(self.pos)
        self.pos += [a, b, c]
        self.nrm += [n] * 3
        self.uv += [ua, ub, uc]
        self.idx += [base, base + 1, base + 2]


def rotate(v, axis, angle):
    axis = axis / np.linalg.norm(axis)
    return v * math.cos(angle) + np.cross(axis, v) * math.sin(angle) + axis * np.dot(axis, v) * (1 - math.cos(angle))


def crystal(mesh, rng, height, radius, away, azimuth, lean):
    a = math.radians(azimuth)
    root = np.array([math.sin(a) * away, -0.12, math.cos(a) * away])
    axis = np.array([math.cos(a), 0.0, -math.sin(a)])
    spin, tilt = rng.uniform(0, math.tau), math.radians(lean)
    rings = []
    shoulder = height * rng.uniform(0.66, 0.76)
    for y, scale in ((0.0, 0.86), (shoulder * 0.45, 1.05), (shoulder, 0.88)):
        ring = []
        for k in range(6):
            t = spin + k * math.tau / 6 + rng.uniform(-0.1, 0.1)
            r = radius * scale * rng.uniform(0.92, 1.08)
            ring.append(np.array([math.cos(t) * r, y + (rng.uniform(-0.05, 0.05) if y else 0), math.sin(t) * r]))
        rings.append(ring)
    tip = np.array([radius * rng.uniform(-0.3, 0.3), height, radius * rng.uniform(-0.3, 0.3)])
    place = lambda p: rotate(p, axis, tilt) + root
    center = place(np.array([0, height * 0.4, 0]))
    vs = [0.02, 0.34, 0.72, 0.985]
    first = rng.randrange(STRIPS)
    for k in range(6):
        strip = (first + k * 5) % STRIPS
        pad = 0.004
        u0, u1 = strip * CRYSTAL_U / STRIPS + pad, (strip + 1) * CRYSTAL_U / STRIPS - pad
        j = (k + 1) % 6
        for lo in range(2):
            p = [place(rings[lo][k]), place(rings[lo][j]), place(rings[lo + 1][j]), place(rings[lo + 1][k])]
            t = [(u0, vs[lo]), (u1, vs[lo]), (u1, vs[lo + 1]), (u0, vs[lo + 1])]
            out = (p[0] + p[2]) / 2 - center
            mesh.tri(p[0], p[1], p[2], t[0], t[1], t[2], out)
            mesh.tri(p[0], p[2], p[3], t[0], t[2], t[3], out)
        p0, p1, p2 = place(rings[2][k]), place(rings[2][j]), place(tip)
        mesh.tri(p0, p1, p2, (u0, vs[2]), (u1, vs[2]), ((u0 + u1) / 2, vs[3]), (p0 + p1 + p2) / 3 - center)


def rock(mesh, rng, index):
    t = index * math.tau / ROCKS + rng.uniform(-0.2, 0.2)
    size = rng.uniform(0.13, 0.27)
    away = rng.uniform(0.5, 0.78)
    center = np.array([math.sin(t) * away, size * 0.18, math.cos(t) * away])
    phi = (1 + 5 ** 0.5) / 2
    base = [np.array(p, float) for p in ((-1, phi, 0), (1, phi, 0), (-1, -phi, 0), (1, -phi, 0), (0, -1, phi), (0, 1, phi),
                                         (0, -1, -phi), (0, 1, -phi), (phi, 0, -1), (phi, 0, 1), (-phi, 0, -1), (-phi, 0, 1))]
    faces = ((0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
             (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1))
    squash = np.array([rng.uniform(0.9, 1.25), rng.uniform(0.6, 0.85), rng.uniform(0.9, 1.25)])
    verts = [center + p / np.linalg.norm(p) * size * squash * rng.uniform(0.82, 1.15) for p in base]
    for f in faces:
        a, b, c = (verts[i] for i in f)
        # 石头占贴图右侧 1/4，每面取一小块，避免拉伸
        u, v = rng.uniform(CRYSTAL_U + 0.03, 0.90), rng.uniform(0.04, 0.88)
        mesh.tri(a, b, c, (u, v), (u + 0.06, v), (u + 0.03, v + 0.07), (a + b + c) / 3 - center)


def noise(rng, size, cells):
    small = Image.fromarray((rng.random((cells, cells)) * 255).astype(np.uint8))
    return np.asarray(small.resize((size, size), Image.BICUBIC), dtype=np.float32) / 255.0


def texture(seed):
    rng, r = np.random.default_rng(seed), random.Random(seed)
    size = TEX * 2
    grain = noise(rng, size, 9) * 0.5 + noise(rng, size, 34) * 0.3 + noise(rng, size, 150) * 0.2
    v = 1.0 - (np.arange(size, dtype=np.float32) + 0.5) / size           # 图像第一行是 v = 1
    v = np.repeat(v[:, None], size, 1)
    stops = np.array([0.0, 0.18, 0.5, 0.78, 1.0])
    colors = np.array([[50, 34, 26], [86, 52, 33], [128, 76, 42], [171, 104, 52], [204, 142, 78]], np.float32)
    k = np.clip(v + (grain - 0.5) * 0.35, 0, 1)
    img = np.stack([np.interp(k, stops, colors[:, c]) for c in range(3)], -1)
    width = size * CRYSTAL_U / STRIPS
    x = np.arange(size, dtype=np.float32)
    strip = np.clip((x // width).astype(int), 0, STRIPS - 1)
    tone = np.array([r.uniform(0.74, 1.14) for _ in range(STRIPS)], np.float32)[strip]
    inside = (x - strip * width) / width
    edge = np.exp(-np.minimum(inside, 1 - inside) * 16) * 0.42                   # 棱边一线受光
    body = x < size * CRYSTAL_U
    shade = np.where(body, tone + edge, 1.0)
    # 斜着的内部刻面：几道明暗交界，免得一整面平涂
    slab = np.zeros((size, size), np.float32)
    for _ in range(46):
        cx, cy = r.uniform(0, size * CRYSTAL_U), r.uniform(0, size)
        patch = Image.new('L', (size, size), 0)
        w, h = r.uniform(50, 150), r.uniform(160, 420)
        s = r.uniform(-0.6, 0.6)
        ImageDraw.Draw(patch).polygon([(cx, cy), (cx + w, cy + s * w), (cx + w * 0.7, cy + h), (cx - w * 0.4, cy + h * 0.8)], fill=255)
        slab += np.asarray(patch, np.float32) / 255 * r.uniform(-0.12, 0.13)
    img *= (shade[None, :] * (1 + np.where(body[None, :], slab, 0)))[..., None]
    # 右侧：风化石头，暖灰褐
    stone = np.array([112, 99, 84], np.float32) * (0.62 + grain * 0.75)[..., None]
    img = np.where(body[None, :, None], img, stone)
    out = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
    # 鎏金裂纹：先画一层晕开的底，再画细线
    lines = Image.new('L', (size, size), 0)
    pen = ImageDraw.Draw(lines)
    for i in range(STRIPS):
        if r.random() < 0.2:
            continue
        px, py = (i + r.uniform(0.3, 0.7)) * width, size * r.uniform(0.72, 0.95)
        thick = r.uniform(6, 10)
        while py > size * r.uniform(0.1, 0.35):
            nx = min(max(px + r.uniform(-0.3, 0.3) * width, (i + 0.1) * width), (i + 0.9) * width)
            ny = py - r.uniform(50, 130)
            pen.line([(px, py), (nx, ny)], fill=255, width=max(2, int(thick)))
            if r.random() < 0.35:
                pen.line([(px, py), (min(max(px + r.uniform(-0.45, 0.45) * width, (i + 0.08) * width), (i + 0.92) * width), py - r.uniform(20, 70))],
                         fill=210, width=max(2, int(thick * 0.55)))
            px, py, thick = nx, ny, max(3, thick * 0.88)
    core = np.asarray(lines.filter(ImageFilter.GaussianBlur(1.6)), np.float32)[..., None] / 255
    halo = np.asarray(lines.filter(ImageFilter.GaussianBlur(16)), np.float32)[..., None] / 255
    a = np.asarray(out, np.float32)
    a = a * (1 - halo * 0.75) + np.array([206, 126, 50], np.float32) * halo * 0.75
    a = a * (1 - core) + np.array([249, 210, 130], np.float32) * core
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((TEX, TEX), Image.LANCZOS)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--preview')
    args = ap.parse_args()
    rng = random.Random(20261222)
    mesh = Mesh()
    for row in CRYSTALS:
        crystal(mesh, rng, *row)
    for i in range(ROCKS):
        rock(mesh, rng, i)
    pos, nrm = np.array(mesh.pos, np.float32), np.array(mesh.nrm, np.float32)
    uv, idx = np.array(mesh.uv, np.float32), np.array(mesh.idx, np.uint16)
    raw = b'BRMS' + struct.pack('<iiii', 1, len(pos), len(idx), 16) + struct.pack('<6f', *pos.min(0), *pos.max(0))
    raw += pos.tobytes() + nrm.tobytes() + uv.tobytes() + idx.tobytes()
    image = texture(20261222)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    size = bbp.write_brcm(OUT, csp.quantize_mesh(raw), csp.build_texture(image, TEX), TEX)
    if args.preview:
        image.save(args.preview)
    print('STORM_CLUSTER_PASS tris=%d bounds=%s..%s bytes=%d' % (len(idx) // 3, pos.min(0).round(2), pos.max(0).round(2), size))


if __name__ == '__main__':
    main()
