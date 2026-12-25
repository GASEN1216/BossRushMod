# -*- coding: utf-8 -*-
"""搪瓷牌图集：出口、站台名、进路复示、当班揭示。旧包把这几块画布贴图丢了，成品里是白板。

牌面写的都是站场自己的名字，不写规则。文字中英双语，和游戏内地名一致（LastShiftText.cs）。
"""
from __future__ import annotations

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SIZE = (2048, 1024)
CN = 'C:/Windows/Fonts/msyhbd.ttc'
EN = 'C:/Windows/Fonts/consolab.ttf'
# 名字: (列起点, 行起点, 宽, 高, 底色, 字色, 中文, 英文, 角标)
CELLS = {
    'north': (0, 0, 920, 248, '2f4d46', 'ecdcae', '北公路', 'NORTH ROAD', '00'),
    'west': (944, 0, 920, 248, '7c352b', 'f0dfb4', '西线检修便门', 'WEST LINE SERVICE GATE', '01'),
    'east': (0, 256, 920, 248, '2b4a57', 'ecdcae', '东台押运门', 'EAST PLATFORM ESCORT GATE', '02'),
    'bell': (944, 256, 920, 248, '4c5236', 'f0e0b2', '轨道车接客亭', 'RAILCAR SHELTER', '06'),
    'platE': (0, 512, 920, 254, '2b4a57', 'ecdcae', '东 台', 'EAST PLATFORM', '02'),
    'platW': (944, 512, 920, 254, '7c352b', 'f0dfb4', '西 台', 'WEST PLATFORM', '01'),
    'manifest': (0, 774, 800, 250, '2c3a37', 'ecdcae', '当班揭示', "TONIGHT'S TRAINS", '17'),
    'station': (820, 774, 900, 92, '2f4d46', 'ecdcae', '末 班 编 组 站', 'LAST SHIFT YARD', ''),
    'board': (820, 874, 480, 144, '273e37', 'b9ad88', '', '', ''),
    'route': (1320, 874, 624, 144, '2c3a37', 'ecdcae', '', '', ''),
}
UV = {k: (x / SIZE[0], 1 - (y + h) / SIZE[1], (x + w) / SIZE[0], 1 - y / SIZE[1]) for k, (x, y, w, h, *_) in CELLS.items()}


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


# 进路盘的走线（盘面坐标，米：右为东、上为站内）：两条线共用下面一截，灯线照这几个点铺（fx.py）
STEM, NEAR, FAR = (0., -.30), (.55, -.085), (1.35, -.085)


def board(im, x, y, w, h):
    """司机室的岔心配线盘：四倍大画完再缩下来，小字才清楚。"""
    k = 4
    big = Image.new('RGB', (w * k, h * k), rgb('273e37'))
    d = ImageDraw.Draw(big)
    at = lambda u, v: ((.5 + u / 3.46) * w * k, (.5 - v / 1.04) * h * k)
    d.rectangle([5 * k, 5 * k, (w - 5) * k, (h - 5) * k], outline=rgb('b9ad88'), width=2 * k)
    for s in (-1, 1):                                               # 没点灯的走线
        d.line([at(*STEM), at(s * NEAR[0], NEAR[1]), at(s * FAR[0], FAR[1])], fill=rgb('65766b'), width=int(2.6 * k), joint='curve')
        px, py = at(s * FAR[0], FAR[1])
        d.ellipse([px - 4 * k, py - 4 * k, px + 4 * k, py + 4 * k], fill=rgb('889488'))
        for i in range(5):
            px, py = at(s * (NEAR[0] + .13 + i * .13), NEAR[1])
            d.line([px, py - 3 * k, px, py + 3 * k], fill=rgb('4d5f56'), width=k)
    for t, u, v, size, c in (('017  岔心配线盘', -1.06, .37, 17, 'e3d0a6'), ('西台 01', -1.30, .125, 15, 'dfc392'), ('东台 02', 1.30, .125, 15, 'dfc392'), ('南口来车', 0., -.415, 12, 'cfc5a4')):
        f = ImageFont.truetype(CN, size * k)
        b = d.textbbox((0, 0), t, font=f)
        px, py = at(u, v)
        d.text((px - (b[0] + b[2]) / 2, py - (b[1] + b[3]) / 2), t, font=f, fill=rgb(c))
    im.paste(big.resize((w, h), Image.LANCZOS), (x, y))


def build():
    r = np.random.default_rng(83)
    im = Image.new('RGB', SIZE, (60, 66, 62))
    d = ImageDraw.Draw(im)
    for name, (x, y, w, h, bg, fg, cn, en, tag) in CELLS.items():
        if name == 'board':
            board(im, x, y, w, h)
            continue
        d.rectangle([x, y, x + w - 1, y + h - 1], fill=rgb(bg))
        m = int(h * .055)
        d.rectangle([x + m, y + m, x + w - 1 - m, y + h - 1 - m], outline=rgb(fg), width=max(3, int(h * .022)))
        if name == 'route':
            f = ImageFont.truetype(CN, int(h * .52))
            d.line([x + w / 2, y + m, x + w / 2, y + h - m], fill=rgb(fg), width=3)
            for k, t in enumerate(('← 西 01', '东 02 →')):
                b = d.textbbox((0, 0), t, font=f)
                d.text((x + w * (.25 + .5 * k) - (b[0] + b[2]) / 2, y + h / 2 - (b[1] + b[3]) / 2), t, font=f, fill=rgb(fg))
            continue
        if name == 'station':                                       # 桥栏上的长牌：中文在左、英文在右
            for t, f, u in ((cn, ImageFont.truetype(CN, int(h * .56)), .30), (en, ImageFont.truetype(EN, int(h * .44)), .73)):
                b = d.textbbox((0, 0), t, font=f)
                d.text((x + w * u - (b[0] + b[2]) / 2, y + h / 2 - (b[1] + b[3]) / 2), t, font=f, fill=rgb(fg))
            d.line([x + w * .535, y + h * .24, x + w * .535, y + h * .76], fill=rgb(fg), width=3)
            continue
        s = int(h * .50)
        while True:                                                 # 中文按牌宽收字号
            f = ImageFont.truetype(CN, s)
            b = d.textbbox((0, 0), cn, font=f)
            if b[2] - b[0] < w * (.69 if tag else .9):
                break
            s -= 4
        cx = x + w * .575
        d.text((cx - (b[0] + b[2]) / 2, y + h * .42 - (b[1] + b[3]) / 2), cn, font=f, fill=rgb(fg))
        g = ImageFont.truetype(EN, int(h * .135))
        b = d.textbbox((0, 0), en, font=g)
        d.text((cx - (b[0] + b[2]) / 2, y + h * .80 - (b[1] + b[3]) / 2), en, font=g, fill=rgb(fg))
        t = ImageFont.truetype(EN, int(h * .40))
        b = d.textbbox((0, 0), tag, font=t)
        d.text((x + w * .105 - (b[0] + b[2]) / 2, y + h * .5 - (b[1] + b[3]) / 2), tag, font=t, fill=rgb(fg))
        d.line([x + w * .185, y + h * .2, x + w * .185, y + h * .8], fill=rgb(fg), width=4)
        for a in (.022, .978):                                      # 四角螺钉
            for c in (.10, .90):
                px, py = x + w * a, y + h * c
                d.ellipse([px - 6, py - 6, px + 6, py + 6], fill=(92, 82, 70))
    a = np.asarray(im, 'f4') / 255
    # 做旧：崩瓷露锈、往下流的锈痕、整体褪一点。崩口绕着边和螺钉多一些
    big = np.asarray(Image.fromarray((r.random((64, 128)) * 255).astype('u1')).resize(SIZE, Image.BICUBIC).filter(ImageFilter.GaussianBlur(2)), 'f4') / 255
    fine = np.asarray(Image.fromarray((r.random((256, 512)) * 255).astype('u1')).resize(SIZE, Image.BICUBIC), 'f4') / 255
    edge = np.zeros(SIZE[::-1], 'f4')
    for x, y, w, h, *_ in CELLS.values():
        yy, xx = np.mgrid[0:h, 0:w]
        q = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
        edge[y:y + h, x:x + w] = np.clip(1 - q / 26., 0, 1)
    chip = np.clip((big * .55 + fine * .45 + edge * .26 - .77) * 9, 0, 1)
    x, y, w, h = CELLS['board'][:4]                                 # 屋里的配线盘淋不着雨：只留几处磕碰
    chip[y:y + h, x:x + w] = np.clip(chip[y:y + h, x:x + w] - .75, 0, 1)
    run = chip.copy()
    for _ in range(34):
        run = np.maximum(run, np.roll(run, 1, 0) * .955)
    rust = np.array([.33, .17, .09], 'f4')
    a = a * (.90 + .14 * big[..., None])
    a = a + (rust * 1.3 - a) * (run * .34)[..., None]
    a = a + (rust * (.7 + .6 * fine[..., None]) - a) * chip[..., None]
    return Image.fromarray(np.rint(np.clip(a, 0, 1) * 255).astype('u1'))
