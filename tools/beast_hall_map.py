"""百兽厅的 M 图：把 Blender 正上方渲的原图转成世界北向，沿可走范围羽化，外圈画一道墨色虚线。

  D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/build_beast_hall_blend.py -- --map
  python -X utf8 tools/beast_hall_map.py
  python -X utf8 tools/beast_hall_pack.py          # 把图的边长、中心写进 Assets/Data/BeastHollow.json

读 ArtSource/BeastHall/map/hall_ortho.png（厅内坐标对齐，图片上方 = 厅内 +z）和 export/scene/collision.npz 的可达范围，
写 Assets/Bestiary/Hollow/hall_map.png（正方形，图片上方 = 世界 +z）与 ArtSource/BeastHall/map/hall_map.json。
官方地图按镜头朝向转整张图，所以图要按世界北向画；厅在世界里转了 Yaw，取 BeastHollowScenery.cs 里的同一个数。
"""
import json
import re
from pathlib import Path

import contourpy
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / 'ArtSource/BeastHall'
OUT = ROOT / 'Assets/Bestiary/Hollow/hall_map.png'
SIDE_PX = 1536          # 官方地图按贴图宽度定比例，必须正方形
MARGIN = 2.5            # 外圈以外再留多宽的岩壁（米）
FEATHER = 3.0           # 羽化宽度（米）
ROUNDING = 5.0          # 外圈的圆角半径（米）：跨过肋骨尖和天空岛之间的云海
INK = (52, 42, 30)
BONE = (232, 218, 184)  # 虚线外缘：岩壁是深褐色，光用墨色看不见


def hall_yaw():
    text = (ROOT / 'Integration/BeastHollow/BeastHollowScenery.cs').read_text(encoding='utf-8')
    return float(re.search(r'const float Yaw = (-?[\d.]+)f;', text).group(1))


def body_local():
    """碰撞里人中心到得了的范围，换成厅内坐标（three 的 z 取反）。返回 (mask, x0, z_top, step)，mask 第 0 行是厅内 z 最大处。"""
    c = np.load(ART / 'export/scene/collision.npz')
    body = np.unpackbits(c['body'])[:int(np.prod(c['body_shape']))].reshape(c['body_shape']).astype(bool)
    x0, z0, step = (float(v) for v in c['body_origin'])
    return body, x0, -z0, step          # three z 递增 = 厅内 z 递减：第 0 行正好是厅内最「深」的一头


def main():
    meta = json.loads((ART / 'map/hall_ortho.json').read_text(encoding='utf-8'))
    raw = np.asarray(Image.open(ART / 'map/hall_ortho.png').convert('RGB')).astype(np.float32)
    (rx0, rx1), (rz0, rz1), ppm = meta['x'], meta['z'], meta['px']
    yaw = hall_yaw(); a = np.radians(yaw); ca, sa = np.cos(a), np.sin(a)

    # 1. 厅内坐标上的外圈：可走范围贴着岩壁脚往外一个身位，大圆角包起来（跨过肋骨尖、岛与岛之间的云海），
    #    虚线就画这一圈；显示范围再往外留 MARGIN 的岩壁，羽化进黑里。网格四周先补边，外扩时才不会被截成直边。
    body, bx0, bz_top, step = body_local()
    pad = int(np.ceil((MARGIN + ROUNDING + FEATHER + 2) / step))
    body = np.pad(body, pad); bx0 -= pad * step; bz_top += pad * step
    out = ndimage.distance_transform_edt(~body) * step
    hull = ndimage.binary_fill_holes(ndimage.distance_transform_edt(out <= 0.45 + ROUNDING) * step > ROUNDING)    # 先扩 R 再缩 R：闭运算
    keep = ndimage.distance_transform_edt(~hull) * step < MARGIN
    fade = np.clip((ndimage.distance_transform_edt(keep) * step) / FEATHER, 0, 1)
    fade = fade * fade * (3 - 2 * fade)

    # 2. 世界北向的正方形：按显示范围转到世界后的外接框定中心和边长。
    j, i = np.nonzero(keep)
    lx, lz = bx0 + i * step, bz_top - j * step
    wx, wz = lx * ca + lz * sa, -lx * sa + lz * ca                # Unity 绕 y 转 yaw：local → world 偏移
    side = float(np.ceil(max(wx.max() - wx.min(), wz.max() - wz.min()) + 4))
    cwx, cwz = (wx.max() + wx.min()) / 2, (wz.max() + wz.min()) / 2
    centre_local = (cwx * ca - cwz * sa, cwx * sa + cwz * ca)      # 世界偏移 → 厅内坐标

    # 3. 逐像素反算厅内坐标去原图取色（双线性），先按 2 倍画、最后缩小，虚线才不毛。
    n = SIDE_PX * 2
    u = (np.arange(n) + 0.5) / n - 0.5
    gx, gz = np.meshgrid(cwx + u * side, cwz - u * side)          # 第 0 行 = 世界 z 最大（北）
    qx, qz = gx * ca - gz * sa, gx * sa + gz * ca
    rows, cols = (rz1 - qz) * ppm - 0.5, (qx - rx0) * ppm - 0.5
    rgb = np.stack([ndimage.map_coordinates(raw[..., k], [rows, cols], order=1, mode='nearest') for k in range(3)], -1)
    alpha = ndimage.map_coordinates(fade, [(bz_top - qz) / step, (qx - bx0) / step], order=1, mode='constant', cval=0.0)
    # 边上压暗一点，和官方图一样往黑里沉。
    rgb *= (0.55 + 0.45 * alpha)[..., None]
    image = Image.fromarray(np.dstack([np.clip(rgb, 0, 255), np.clip(alpha * 255, 0, 255)]).astype(np.uint8), 'RGBA')

    # 4. 墨色虚线：沿外圈（岩壁脚下），骨白描边垫底。
    soft = ndimage.gaussian_filter(hull.astype(np.float32), 0.35 / step)
    k = n / side
    pen = ImageDraw.Draw(image)
    lines = contourpy.contour_generator(np.arange(hull.shape[1]), np.arange(hull.shape[0]), soft).lines(0.5)
    dash, gap, width = 2.6, 1.4, max(3, int(round(0.30 * k)))
    for line in sorted(lines, key=len)[-1:]:                       # 只画最外一圈
        px, pz = bx0 + line[:, 0] * step, bz_top - line[:, 1] * step
        ox, oz = px * ca + pz * sa - cwx, -px * sa + pz * ca - cwz
        pts = np.stack([(ox / side + 0.5) * n, (0.5 - oz / side) * n], 1)
        seg = np.hypot(*np.diff(pts, axis=0).T); s = np.concatenate([[0], np.cumsum(seg)]) / k
        t = 0.0
        while t < s[-1]:
            q = np.linspace(t, min(t + dash, s[-1]), 6)
            dots = [tuple(p) for p in np.stack([np.interp(q, s, pts[:, 0]), np.interp(q, s, pts[:, 1])], 1)]
            pen.line(dots, fill=BONE + (150,), width=width + 4)
            pen.line(dots, fill=INK + (225,), width=width)
            t += dash + gap
    image = image.resize((SIDE_PX, SIDE_PX), Image.Resampling.LANCZOS)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    image.save(OUT, optimize=True)
    # 外圈的厅内外框：游戏里第一次打开地图时按它把整个厅缩放进屏幕。
    j, i = np.nonzero(hull)
    rect = [round(float(v), 2) for v in (bx0 + i.min() * step, bx0 + i.max() * step, bz_top - j.max() * step, bz_top - j.min() * step)]
    info = {'size': side, 'centre': [round(centre_local[0], 3), round(centre_local[1], 3)], 'rect': rect, 'yaw': yaw, 'pixels': SIDE_PX}
    (ART / 'map/hall_map.json').write_text(json.dumps(info), encoding='utf-8')
    print('BEAST_HALL_MAP_OK', json.dumps({**info, 'kb': OUT.stat().st_size // 1024}))


if __name__ == '__main__': main()
