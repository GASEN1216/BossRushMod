# -*- coding: utf-8 -*-
"""潮闸镇 M 图底图：把游戏里正交俯拍的实景画成地图，三张：高潮、低潮、低潮且泻湖已放干。

底图直接来自实景（docs/design/tidegate-town/live/ortho.cs.txt 拍的 high / low / drained.png），地图上有的东西场景里一定有。
这里只做读图加工：压掉草和泥的碎噪点、海水按深浅上色、按布点补上芦苇、岸线、房屋和水厂院墙描边、标出房门、可玩区画虚线边界、界外压暗羽化。
图片上方是北（Unity +z），覆盖 208 × 208 米，中心在原点，与 tidegate_minimap.json 一致。

用法：python -X utf8 tools/build_tidegate_minimap.py [俯拍目录]
  给了目录就先把里面的几张 png 存成 ArtSource/Tidegate/minimap/ortho_*.jpg，再出图。
"""
from __future__ import annotations

import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

REPO = Path(__file__).resolve().parent.parent
SRC = REPO / 'ArtSource' / 'Tidegate'
MAP = SRC / 'minimap'
SIDE, SIZE = 208.0, 2048          # 米、像素
K = SIZE / SIDE                   # 每米像素
# 每张图的海面、泻湖水位（米）和文件名；泻湖不开闸就一直满。运行时按水位挑图，见 TidegateMap.SheetFor
SHEETS = {'high': (.45, .62, 'tidegate_minimap.png'), 'low': (-1.5, .62, 'tidegate_minimap_low.png'),
          'drained': (-1.5, -1.5, 'tidegate_minimap_drained.png')}


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blur(a, metres):
    s = max(.3, metres * K)
    return cv2.GaussianBlur(a, (0, 0), s, borderType=cv2.BORDER_REPLICATE)


def mix(a, b, t):
    t = np.asarray(t, 'f4')
    if t.ndim == 2:
        t = t[..., None]
    return a * (1 - t) + b * t


def rgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], 'f4') / 255


def grid():
    """每个像素的世界坐标（three 的 x、z：往右、往下）。"""
    c = (np.arange(SIZE, dtype='f4') + .5) / K - SIDE / 2
    return np.meshgrid(c, c)


def sample(field, x, z, ox, oz):
    return cv2.remap(field, (x - ox).astype('f4'), (z - oz).astype('f4'), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)


def layer(draw):
    """3 倍超采样画线条，缩回来当遮罩。"""
    im = Image.new('L', (SIZE * 2, SIZE * 2))
    draw(ImageDraw.Draw(im), K * 2)
    return np.asarray(im.resize((SIZE, SIZE), Image.Resampling.LANCZOS), 'f4') / 255


def reeds(layout, depth):
    """
    芦苇：正上方看下去一丛只剩几道黑影子（2026-12-25 用新芦苇重拍后又比过一次），图上认不出来。按场景里的布点，把图集里的整丛缩成一小撮画上去，画法和旧地图上的芦苇记号一样。
    depth 是每个像素的水深：淹到只剩梢头的不画，泻湖放干的那张图上再露出来。
    返回预乘过的颜色、遮罩和脚下的暗影。北边的先画，南边的压在上面。
    """
    atlas = cv2.imread(str(SRC / 'surface' / 'flora' / 'tidegate_flora.png'), cv2.IMREAD_UNCHANGED)[..., [2, 1, 0, 3]].astype('f4') / 255
    cells = [atlas[1536:2048, 0:512], atlas[1536:2048, 512:1024]]                  # reed0、reed1，见 build_tidegate_flora_atlas.py 的格子表
    gone = set(json.loads((SRC / 'collision_boxes.json').read_text(encoding='utf-8')).get('scatterThinned', {}).get('reedClump', []))
    spots = sorted((t for i, t in enumerate(layout['instances']['reedClump']) if i not in gone), key=lambda t: t[2])
    S = 2                                                                          # 两倍超采样
    colour, cover, shade = np.zeros((SIZE * S, SIZE * S, 3), 'f4'), np.zeros((SIZE * S, SIZE * S), 'f4'), np.zeros((SIZE * S, SIZE * S), 'f4')
    rng = np.random.default_rng(11)
    for t in spots:
        w = int(round(1.35 * t[4] * rng.uniform(.9, 1.1) * K * S))
        art = cells[rng.integers(2)]
        cx, cy = int((t[0] + SIDE / 2) * K), int((t[2] + SIDE / 2) * K)
        if not (0 <= cx < SIZE and 0 <= cy < SIZE) or depth[cy, cx] > .75:
            continue
        art = cv2.resize(np.dstack([art[..., :3] * art[..., 3:], art[..., 3]]), (w, int(w * .86)), interpolation=cv2.INTER_AREA)
        a = np.clip(art[..., 3] * 1.5, 0, 1)
        x0, y0 = int((t[0] + SIDE / 2) * K * S - w / 2), int((t[2] + SIDE / 2) * K * S - art.shape[0] * .8)
        if x0 < 0 or y0 < 0 or x0 + w >= SIZE * S - 8 or y0 + art.shape[0] >= SIZE * S - 8:
            continue
        box = np.s_[y0:y0 + art.shape[0], x0:x0 + w]
        light = np.clip(art[..., :3] / np.maximum(art[..., 3:], 1e-3), 0, 1) ** .72 * rng.uniform(.94, 1.06)
        colour[box] = colour[box] * (1 - a[..., None]) + light * a[..., None]
        cover[box] = cover[box] * (1 - a) + a
        cv2.ellipse(shade, (x0 + w // 2 + 4, y0 + int(art.shape[0] * .84)), (int(w * .46), int(w * .26)), 0, 0, 360, 1, -1)
    small = lambda f: cv2.resize(f, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    return small(colour), small(cover), small(cv2.GaussianBlur(shade, (0, 0), 3))


def paint(name, layout, height, lagoon, deck):
    raw = cv2.imread(str(MAP / f'ortho_{name}.jpg'))
    if raw is None:
        raise SystemExit(f'缺少俯拍图 ortho_{name}.jpg')
    img = cv2.resize(raw[..., ::-1], (SIZE, SIZE), interpolation=cv2.INTER_AREA).astype('f4') / 255
    x, z = grid()
    p = lambda m: (m + SIDE / 2)

    # 1. 碎噪点：草、泥、铺面用保边平滑，车、船、屋顶的边还在
    smooth = (img * 255).astype('u1')
    for _ in range(2):
        smooth = cv2.bilateralFilter(smooth, 9, 34, 6)
    smooth = smooth.astype('f4') / 255
    img = mix(img, smooth, .82)

    # 2. 水：按水深铺两档颜色，水面以上的船、桩、残骸照原样留着
    sea, lake, file = SHEETS[name]
    level = np.where(lagoon > .5, lake, sea).astype('f4')
    depth = level - height
    wet = step(.02, .16, depth)
    small = cv2.resize((np.clip(img, 0, 1) * 255).astype('u1'), None, fx=.25, fy=.25, interpolation=cv2.INTER_AREA)
    tone = cv2.resize(cv2.medianBlur(small, 23), (SIZE, SIZE), interpolation=cv2.INTER_LINEAR).astype('f4') / 255  # 约 9 米的中值当水色
    odd = np.sqrt(((img - tone) ** 2).sum(-1))
    still = wet * (1 - step(.09, .17, blur(odd.astype('f4'), .16))) * (1 - deck)
    grey = img @ np.array([.30, .59, .11], 'f4')
    near, far = rgb('#829f9a'), rgb('#4b6a73')
    water = mix(np.broadcast_to(near, img.shape), np.broadcast_to(far, img.shape), step(.2, 3.4, blur(depth, .8)))
    water = water * (1 + (grey - blur(grey, 2.2))[..., None] * .8)
    img = mix(img, water, still * .86)

    # 3. 陆地：收一点饱和度，暗部提起来，和别的图同一档
    land = 1 - still
    grey = (img @ np.array([.30, .59, .11], 'f4'))[..., None]
    flat = grey + (img - grey) * .68
    flat = np.clip(flat, 0, 1) ** .92 * np.array([1.0, .985, .95], 'f4') * .82
    img = mix(img, flat, land)

    # 4. 岸线：一道浅边，外面压一道细的暗边
    edge = np.abs(cv2.Sobel(blur(wet, .12), cv2.CV_32F, 1, 0)) + np.abs(cv2.Sobel(blur(wet, .12), cv2.CV_32F, 0, 1))
    img = mix(img, rgb('#dcd3b4'), np.clip(edge * 1.6, 0, 1) * .50 * (1 - deck))

    # 芦苇压在地面上，不盖住房屋和桥面
    colour, cover, shade = reeds(layout, depth)
    built = np.maximum(deck, layer(lambda d, k: [d.rectangle([p(b['footprint'][0] - .3) * k, p(b['footprint'][1] - .3) * k, p(b['footprint'][2] + .3) * k, p(b['footprint'][3] + .3) * k], fill=255) for b in layout['buildings']]))
    colour, cover, shade = colour * (1 - built)[..., None], cover * (1 - built), shade * (1 - built)
    img = img * (1 - shade * .24)[..., None]
    grey = (colour @ np.array([.30, .59, .11], 'f4'))[..., None]
    img = img * (1 - cover * .9)[..., None] + (grey + (colour - grey) * .85) * np.array([1.0, .97, .84], 'f4') * .83

    # 5. 房屋：屋顶抹平一点，描墨边；能进的门画一截亮口
    roofs = layer(lambda d, k: [d.rectangle([p(b['footprint'][0]) * k, p(b['footprint'][1]) * k, p(b['footprint'][2]) * k, p(b['footprint'][3]) * k], fill=255) for b in layout['buildings']])

    def outline(d, k):
        for b in layout['buildings']:
            x0, z0, x1, z1 = (p(v) * k for v in b['footprint'])
            d.rectangle([x0 - .30 * k, z0 - .30 * k, x1 + .30 * k, z1 + .30 * k], outline=255, width=max(1, round(.46 * k)))

    def doors(d, k):
        for b in layout['buildings']:
            x0, z0, x1, z1 = b['footprint']
            for door in b['doors']:
                side, at, half = door[0], door[1], (door[2] if len(door) > 2 else 1.7) / 2
                box = {'s': (at - half, z1 - .15, at + half, z1 + .75), 'n': (at - half, z0 - .75, at + half, z0 + .15),
                       'e': (x1 - .15, at - half, x1 + .75, at + half), 'w': (x0 - .75, at - half, x0 + .15, at + half)}[side]
                d.rectangle([p(v) * k for v in box], fill=255)
    calm = cv2.bilateralFilter((np.clip(img, 0, 1) * 255).astype('u1'), 11, 60, 9).astype('f4') / 255
    img = mix(img, np.clip(calm * 1.06, 0, 1), roofs * .7)
    img = mix(img, rgb('#2f2822'), layer(outline) * .88)

    # 水厂院墙：和房屋同一道墨线，中间留压顶石的浅色，三处院门空着；灯塔底屋是圆的，描一圈、标出西门。尺寸和碰撞、模型同一份（Unity 坐标，z 取反）
    plan = json.loads((SRC / 'fit_colliders.json').read_text(encoding='utf-8'))['plan']
    y, lamp = plan['yard'], plan['light']
    a0, a1, b0, b1, half = y['x0'], y['x1'], y['z0'], y['z1'], y['thick'] / 2

    def walls(wide):
        def draw(d, k):
            for u0, v0, u1, v1 in ((a0 - half, b0 - half, y['south'][0], b0 - half), (y['south'][1], b0 - half, a1 + half, b0 - half),
                                   (a0 - half, b1 + half, a1 + half, b1 + half),
                                   (a0 - half, b0 - half, a0 - half, y['west'][0]), (a0 - half, y['west'][1], a0 - half, b1 + half),
                                   (a1 + half, b0 - half, a1 + half, y['east'][0]), (a1 + half, y['east'][1], a1 + half, b1 + half)):
                d.rectangle([p(u0 - wide) * k, p(-v1 - wide) * k, p(u1 + wide) * k, p(-v0 + wide) * k], fill=255)
        return draw

    def ring(d, k):
        r = lamp['outer'] + .30
        d.ellipse([p(lamp['x'] - r) * k, p(-lamp['z'] - r) * k, p(lamp['x'] + r) * k, p(-lamp['z'] + r) * k], outline=255, width=max(1, round(.46 * k)))

    def hatch(d, k):
        r = lamp['outer']
        d.rectangle([p(lamp['x'] - r - .75) * k, p(-lamp['z'] - lamp['door']) * k, p(lamp['x'] - r + .15) * k, p(-lamp['z'] + lamp['door']) * k], fill=255)
    img = mix(img, rgb('#2f2822'), layer(walls(.46)) * .88)
    img = mix(img, rgb('#d8cdb2'), layer(walls(.15)) * .92)
    img = mix(img, rgb('#2f2822'), layer(ring) * .88)
    img = mix(img, rgb('#f1cf86'), np.maximum(layer(doors), layer(hatch)) * .95)

    # 6. 边界：场景里沿边是木栅栏、钢栅栏和浮标绳，图上画虚线；界外压暗、褪色、羽化
    g = layout['grid']
    x0, z0, x1, z1 = g['OX'] + .5, g['OZ'] + .5, g['OX'] + g['W'] - .5, g['OZ'] + g['H'] - .5
    out = np.maximum(np.maximum(x0 - x, x - x1), np.maximum(z0 - z, z - z1))
    corner = np.hypot(np.maximum(np.maximum(x0 - x, x - x1), 0), np.maximum(np.maximum(z0 - z, z - z1), 0))
    out = np.where(out > 0, corner, out)
    grey = (img @ np.array([.30, .59, .11], 'f4'))[..., None]
    img = mix(img, (grey + (img - grey) * .55) * .72, step(-.2, 1.6, out))

    def dashes(d, k):
        for ax, az, bx, bz in ((x0, z0, x1, z0), (x1, z0, x1, z1), (x1, z1, x0, z1), (x0, z1, x0, z0)):
            length, t = float(np.hypot(bx - ax, bz - az)), 1.2
            while t < length - 1:
                u0, u1 = t / length, min(length - .6, t + 4.2) / length
                d.line([(p(ax + (bx - ax) * u0) * k, p(az + (bz - az) * u0) * k), (p(ax + (bx - ax) * u1) * k, p(az + (bz - az) * u1) * k)], fill=255, width=max(1, round(.62 * k)))
                t += 6.6
    line = layer(dashes)
    img = mix(img, rgb('#e6dcc0'), np.clip(blur(line, .34) * 1.5 - line, 0, 1) * .42)
    img = mix(img, rgb('#2f2822'), line * .92)

    rng = np.random.default_rng(37)
    ragged = cv2.resize(rng.random((27, 27), 'f4'), (SIZE, SIZE), interpolation=cv2.INTER_CUBIC)
    alpha = 1 - step(1.5, 12.5, out + (ragged - .5) * 5.5)
    rgba = np.dstack([np.clip(img, 0, 1), alpha])
    target = MAP / file
    Image.fromarray((rgba * 255 + .5).astype('u1'), 'RGBA').save(target, optimize=False, compress_level=6)
    return target


def main():
    if len(sys.argv) > 1:
        shot = Path(sys.argv[1])
        for name in SHEETS:
            Image.open(shot / f'{name}.png').convert('RGB').save(MAP / f'ortho_{name}.jpg', quality=93, subsampling=0)
    layout = json.loads((SRC / 'export' / 'tidegate_layout.json').read_text(encoding='utf-8'))
    x, z = grid()
    height = sample(np.fromfile(SRC / 'export' / 'terrain_height.f32', '<f4').reshape(321, 341), x, z, -170, -150)  # 行沿 three 的 z，从 -150 起
    lagoon = sample((np.fromfile(SRC / 'export' / 'terrain_lagoon.u8', 'u1').reshape(321, 341) > 0).astype('f4'), x, z, -170, -150)
    # 栈桥、渡口、闸顶这些架在水上的板面，还有暗渠、船舱和挖沙船，都不能染成水色
    g = layout['grid']
    flags = np.fromfile(SRC / 'export' / g['flagFile'], 'u1').reshape(g['H'], g['W'])
    deck = np.clip(sample(((flags & g['flags']['DECK']) > 0).astype('f4'), x, z, g['OX'] + .5, g['OZ'] + .5) * 2, 0, 1)
    deck[(np.abs(x - (g['OX'] + g['W'] / 2)) > g['W'] / 2) | (np.abs(z - (g['OZ'] + g['H'] / 2)) > g['H'] / 2)] = 0
    with ProcessPoolExecutor(3) as pool:  # 一张一个进程
        for job in [pool.submit(paint, name, layout, height, lagoon, deck) for name in SHEETS]:
            print('TIDEGATE_MINIMAP', job.result())


if __name__ == '__main__':
    main()
