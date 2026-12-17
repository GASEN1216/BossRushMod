"""丧尸 Boss 招式的地面贴图：地裂、余烬、边线、毒沼、黏液。输出 Assets/ZombieMode/BossGear/ground_*.png。

地裂、余烬、边线是白色 + alpha，颜色运行时上；毒沼与黏液自带颜色。重画后要重打 production_icons（tools/optimize_unity_resources.py --stage IconsBuild）。

用法：python -X utf8 tools/zombie_boss_ground_art.py [--out-dir Assets/ZombieMode/BossGear]
"""

import argparse
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

SIZE = 512


def field(rng, cells, size):
    """平滑噪声，0..1。"""
    small = Image.fromarray((rng.random((cells, cells)) * 255).astype('uint8'))
    return np.asarray(small.resize((size, size), Image.BICUBIC), dtype='float32') / 255


def crack():
    """从落拳点砸裂的地皮：中间碎成小块、缝宽，越往外块越大、缝越细，边上断断续续。"""
    rng = np.random.default_rng(11)
    n = SIZE * 2
    pts = []
    for ring, count in ((0.0, 1), (0.10, 6), (0.21, 9), (0.35, 12), (0.52, 14), (0.72, 16), (0.95, 18), (1.2, 18)):
        for i in range(count):
            a = 2 * math.pi * (i + rng.uniform(-0.34, 0.34)) / count + ring * 3
            r = ring * rng.uniform(0.86, 1.14)
            pts.append((r * math.cos(a), r * math.sin(a)))
    yy, xx = np.mgrid[0:n, 0:n]
    x, y = (xx + 0.5) / n * 2 - 1, (yy + 0.5) / n * 2 - 1
    x = x + (field(rng, 22, n) - 0.5) * 0.05 + (field(rng, 60, n) - 0.5) * 0.016
    y = y + (field(rng, 22, n) - 0.5) * 0.05 + (field(rng, 60, n) - 0.5) * 0.016
    first = np.full((n, n), 9.0, 'float32')
    second = first.copy()
    for px, py in pts:
        d = np.hypot(x - px, y - py).astype('float32')
        second = np.minimum(second, np.maximum(first, d))
        first = np.minimum(first, d)
    gap = second - first
    rad = np.hypot(x, y)
    width = 0.040 * np.clip(1.02 - rad, 0, 1) ** 0.9 * (0.45 + 1.1 * field(rng, 14, n))
    line = np.clip(1 - gap / np.maximum(width, 1e-4), 0, 1) ** 0.55
    line *= np.clip((field(rng, 12, n) - 0.62 * np.clip(rad - 0.35, 0, 1)) * 6 - 0.6, 0, 1) * np.clip((0.97 - rad) * 8, 0, 1)
    img = Image.fromarray((line * 255).astype('uint8')).resize((SIZE, SIZE), Image.LANCZOS)
    core = np.asarray(img, dtype='float32') / 255
    glow = np.asarray(img.filter(ImageFilter.GaussianBlur(6)), dtype='float32') / 255
    crack = np.clip(core * 1.15 + glow * 0.55, 0, 1)
    # 缝底的火：只留缝心一线，离落拳点越远越暗。
    fade = np.asarray(Image.fromarray((np.clip(1.08 - rad, 0, 1) * 255).astype('uint8')).resize((SIZE, SIZE), Image.LANCZOS), dtype='float32') / 255
    vein = np.clip((core - 0.50) / 0.50, 0, 1) ** 1.4
    soft = np.asarray(Image.fromarray((vein * 255).astype('uint8')).filter(ImageFilter.GaussianBlur(5)), dtype='float32') / 255
    return crack, np.clip(vein + soft * 0.7, 0, 1) * np.clip(fade * 1.25, 0, 1)


def rim():
    """落点边线：一圈粗细不匀、有断口的刮痕，内侧带一点晕。"""
    rng = np.random.default_rng(3)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    x, y = (xx + 0.5) / SIZE * 2 - 1, (yy + 0.5) / SIZE * 2 - 1
    rad = np.hypot(x, y)
    wob = (field(rng, 26, SIZE) - 0.5) * 0.034
    thick = 0.006 + 0.014 * field(rng, 18, SIZE)
    line = np.clip(1 - np.abs(rad + wob - 0.95) / thick, 0, 1) ** 0.6
    line *= np.clip((field(rng, 22, SIZE) - 0.30) * 6, 0.25, 1)
    halo = np.clip((rad - 0.70) / 0.25, 0, 1) ** 2.2 * (rad < 0.955) * 0.22 * (0.6 + 0.8 * field(rng, 16, SIZE))
    return np.clip(line + halo, 0, 1)


def bog(seed, swirl, bubbles, lipped):
    """一滩毒沼：深色沼底、成片黏液、往外翻的亮边和几个泡。直接画颜色，不靠运行时染。毒径用没有翻边的小滩，连成一条不露接缝。"""
    rng = np.random.default_rng(seed)
    n = SIZE * 2
    yy, xx = np.mgrid[0:n, 0:n]
    x, y = (xx + 0.5) / n * 2 - 1, (yy + 0.5) / n * 2 - 1
    rad, ang = np.hypot(x, y), np.arctan2(y, x)
    edge = 0.925 + 0.022 * np.sin(ang * 5 + 0.7) * np.sin(ang * 2 + 2.1) + (field(rng, 7, n) - 0.5) * 0.10 + (field(rng, 30, n) - 0.5) * 0.03
    inside = np.clip((edge - rad) * (55 if lipped else 9), 0, 1)
    depth = np.clip((edge - rad) / 0.55, 0, 1)
    base = np.array((0.165, 0.175, 0.095)) * (0.75 + 0.5 * field(rng, 10, n))[..., None]
    # 黏液：扭过的噪声等高线，拉成一缕一缕，不要一块一块。
    bend = (field(rng, 7, n) * 0.6 + field(rng, 15, n) * 0.4) * swirl + x * 2.2 - y * 1.1
    strand = np.abs(np.sin(bend * math.pi))
    goo = np.clip((strand - 0.62 + 0.45 * field(rng, 13, n) * (1 - 0.6 * depth)) * 2.6, 0, 1) ** 1.5
    tone = 0.45 + 0.75 * field(rng, 9, n)
    rgb = base * (1 - goo[..., None]) + np.array((0.225, 0.245, 0.105)) * tone[..., None] * goo[..., None]
    crest = np.clip((strand - 0.93) * 14, 0, 1) * np.clip((field(rng, 12, n) - 0.45) * 5, 0, 1)
    rgb = rgb + np.array((0.060, 0.066, 0.026)) * crest[..., None]
    lip = np.clip(1 - np.abs(edge - rad - 0.022) / 0.020, 0, 1) * np.clip((field(rng, 14, n) - 0.15) * 1.6, 0.15, 0.95) * lipped
    rgb = rgb * (1 - lip[..., None]) + np.array((0.270, 0.290, 0.130)) * lip[..., None]
    alpha = inside * 0.93
    for _ in range(bubbles):
        a, d = rng.uniform(0, 2 * math.pi), 0.80 * math.sqrt(rng.random())
        size = rng.uniform(0.014, 0.046)
        dist = np.hypot(x - d * math.cos(a), y - d * math.sin(a)) / size
        ball = np.clip((1 - dist) * 8, 0, 1)[..., None]
        light = np.clip(1 - np.hypot(x - d * math.cos(a) + size * 0.35, y - d * math.sin(a) + size * 0.35) / size, 0, 1)
        shade = np.array((0.215, 0.245, 0.095)) * (0.85 + 0.9 * light[..., None])
        ring = np.clip(1 - np.abs(dist - 0.95) / 0.16, 0, 1)[..., None]
        rgb = rgb * (1 - ball) + shade * ball
        rgb = rgb * (1 - ring * 0.75) + np.array((0.070, 0.080, 0.045)) * ring * 0.75
    out = np.dstack((np.clip(rgb * 1.75 + 0.015, 0, 1), alpha))
    return Image.fromarray((out * 255).astype('uint8')).resize((SIZE, SIZE), Image.LANCZOS)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--out-dir', default='Assets/ZombieMode/BossGear')
    out = Path(ap.parse_args().out_dir)
    cracks, ember = crack()
    for name, alpha in (('ground_crack', cracks), ('ground_ember', ember), ('ground_rim', rim())):
        rgba = np.full((SIZE, SIZE, 4), 255, dtype='uint8')
        rgba[..., 3] = (alpha * 255).astype('uint8')
        Image.fromarray(rgba).save(out / (name + '.png'), optimize=True)
    bog(5, 6.5, 17, True).save(out / 'ground_bog.png', optimize=True)
    bog(8, 2.6, 5, False).save(out / 'ground_slime.png', optimize=True)
    print('GROUND_PASS')


if __name__ == '__main__':
    main()
