"""植被图集 out/atlas.png：每格一种叶丛、花、穗、藤。存的是数据不是颜色，着色器按每株的色带上色：
  R 明暗（底层暗、叶尖亮）  G 逐叶随机（色相偏移）  B 花瓣 / 穗 = 1、叶 = 0  A 覆盖
格子表 CELLS：名 -> (列, 行, 占几列, 占几行)，一格 256 像素，图集 2048×2048；plants.py 按名字取 UV。
用法：python -X utf8 leaves.py [--sheet 预览.jpg]
"""
import argparse
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numba
import numpy as np
from PIL import Image
from scipy import ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

CELL, GRID, OVER = 256, 8, 2
CELLS = {
    "broad0": (0, 0, 1, 1), "broad1": (1, 0, 1, 1), "broad2": (2, 0, 1, 1), "broad3": (3, 0, 1, 1),
    "slim0": (4, 0, 1, 1), "slim1": (5, 0, 1, 1), "fan0": (6, 0, 1, 1), "fan1": (7, 0, 1, 1),
    "bloom0": (0, 1, 1, 1), "bloom1": (1, 1, 1, 1), "bloom2": (2, 1, 1, 1), "spray0": (3, 1, 1, 1),
    "spray1": (4, 1, 1, 1), "fern0": (5, 1, 1, 1), "fern1": (6, 1, 1, 1), "clover": (7, 1, 1, 1),
    "ivy0": (0, 2, 1, 2), "ivy1": (1, 2, 1, 2), "ivy2": (2, 2, 1, 2), "fringe0": (3, 2, 1, 1), "fringe1": (4, 2, 1, 1),
    "wheat0": (3, 3, 1, 1), "wheat1": (4, 3, 1, 1), "reed0": (5, 2, 1, 2), "reed1": (6, 2, 1, 2), "tuft": (7, 2, 1, 1), "cabbage": (7, 3, 1, 1),
    "daisy": (0, 4, 1, 1), "five": (1, 4, 1, 1), "poppy": (2, 4, 1, 1), "bell": (3, 4, 1, 1), "spike": (4, 4, 1, 2), "puff": (5, 4, 1, 1),
    "lily": (6, 4, 2, 2), "petal": (5, 5, 1, 1), "petals": (0, 5, 2, 1), "fallen": (2, 5, 2, 1),
    "wisteria0": (0, 6, 1, 2), "wisteria1": (1, 6, 1, 2), "blob": (2, 6, 1, 1), "stem": (3, 6, 1, 1), "moss": (4, 6, 2, 2),
    "clump0": (6, 6, 1, 1), "clump1": (7, 6, 1, 1), "clump2": (6, 7, 1, 1), "dock": (7, 7, 1, 1),
}


@numba.njit(cache=True)
def leaf(buf, x, y, ang, length, width, shape, bend, tone, hue, petal, rib, notch):
    """盖一片叶（后来者在上）。shape 小 = 最宽处靠近叶柄；bend 弯；rib 中脉深浅；notch 叶尖缺口（花瓣）。"""
    h, w, _ = buf.shape
    reach = int(length + abs(bend) * length * .5 + 3)
    ca, sa = np.cos(ang), np.sin(ang)
    for j in range(max(int(y) - reach, 0), min(int(y) + reach + 1, h)):
        for i in range(max(int(x) - reach, 0), min(int(x) + reach + 1, w)):
            dx, dy = i + .5 - x, j + .5 - y
            u = (dx * ca + dy * sa) / length
            if u < 0 or u > 1:
                continue
            v = -dx * sa + dy * ca - bend * length * u * u * .5
            half = width * (u ** shape) * ((1 - u) ** (.62 if notch == 0 else .30)) * 2.0
            if notch > 0 and u > 1 - notch and abs(v) < width * (u - 1 + notch) / notch * .45:
                continue
            a = min(1.0, (half - abs(v)) + .5)
            if a <= 0:
                continue
            side = v / max(half, 1e-3)
            light = tone * (.62 + .38 * u) + side * .10 * (1 if petal < .5 else .3)
            if rib > 0:
                light -= rib * np.exp(-(v / 1.3) ** 2) * (1 - u * .6)
                # 侧脉
                light -= rib * .35 * max(0.0, np.sin((u * 9 - abs(side) * 1.6) * 3.14159)) ** 6
            light -= .16 * max(0.0, abs(side) - .72) / .28 * (1 if petal < .5 else 0)
            b = 1 - a
            buf[j, i, 0] = buf[j, i, 0] * b + max(light, .02) * a
            buf[j, i, 1] = buf[j, i, 1] * b + hue * a
            buf[j, i, 2] = buf[j, i, 2] * b + petal * a
            buf[j, i, 3] = max(buf[j, i, 3], a)


@numba.njit(cache=True)
def disc(buf, x, y, r, tone, hue, petal):
    h, w, _ = buf.shape
    for j in range(max(int(y - r) - 1, 0), min(int(y + r) + 2, h)):
        for i in range(max(int(x - r) - 1, 0), min(int(x + r) + 2, w)):
            d = np.hypot(i + .5 - x, j + .5 - y)
            a = min(1.0, r - d + .5)
            if a <= 0:
                continue
            light = tone * (1.05 - .45 * d / r) - .1 * (j + .5 - y) / r
            buf[j, i, 0] = buf[j, i, 0] * (1 - a) + light * a
            buf[j, i, 1] = buf[j, i, 1] * (1 - a) + hue * a
            buf[j, i, 2] = buf[j, i, 2] * (1 - a) + petal * a
            buf[j, i, 3] = max(buf[j, i, 3], a)


def blank(cols=1, rows=1):
    return np.zeros((CELL * OVER * rows, CELL * OVER * cols, 4))


S = CELL * OVER


def twig(buf, x0, y0, x1, y1, w0, w1, tone=.18):
    n = int(np.hypot(x1 - x0, y1 - y0)) + 1
    for k in range(0, n, 2):
        t = k / n
        disc(buf, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, w0 + (w1 - w0) * t, tone, .5, 0)


def cluster(seed, count, length, width, shape, bend, rib, petal=0.0, notch=0.0, radius=.42, whorl=1, back=(.10, .42), front=(.45, 1.0)):
    """一团叶子：从里往外、从暗到亮盖上去，外圈的叶尖朝外伸出轮廓。"""
    rng = np.random.default_rng(seed)
    buf = blank()
    order = np.sort(rng.random(count))
    for t in order:
        a = rng.random() * 6.2832
        r = np.sqrt(rng.random()) * radius * S * (1.10 - .42 * t)
        x, y = S / 2 + np.cos(a) * r, S / 2 + np.sin(a) * r * .94
        out = a + rng.normal(0, .75)
        tone = (back[0] + (back[1] - back[0]) * rng.random()) if t < .38 else front[0] + (front[1] - front[0]) * ((t - .38) / .62) * rng.uniform(.72, 1.0)
        hue = rng.random()
        for k in range(whorl):
            at, size = out + (k - (whorl - 1) / 2) * 1.05, rng.uniform(*length) * S
            # 按叶片中点摆，团心才不会空出一个洞
            leaf(buf, x - np.cos(at) * size * .55, y - np.sin(at) * size * .55, at, size, rng.uniform(*width) * S, shape, rng.normal(0, bend), tone * rng.uniform(.9, 1.05), hue, petal, rib, notch)
    return buf


def flower(buf, x, y, r, petals, width, tone, hue, notch=0.0, turn=0.0, heart=.26, shape=.55):
    for k in range(petals):
        leaf(buf, x, y, turn + k * 6.2832 / petals, r, r * width, shape, 0.0, tone * (.92 + .08 * (k % 2)), hue, 1.0, .05, notch)
    if heart:
        disc(buf, x, y, r * heart, .62, .95, .5)


def bloom(seed):
    """樱花团：底下几片嫩叶，上面层层叠叠的小花。"""
    rng = np.random.default_rng(seed)
    buf = blank()
    for t in np.sort(rng.random(26)):
        a = rng.random() * 6.28
        r = np.sqrt(rng.random()) * .40 * S
        leaf(buf, S / 2 + np.cos(a) * r, S / 2 + np.sin(a) * r, a + rng.normal(0, .6), rng.uniform(.10, .15) * S, .026 * S, .5, .3, .15 + .3 * t, rng.random(), 0.0, .12, 0.0)
    count = 92
    for t in np.sort(rng.random(count)):
        a = rng.random() * 6.28
        r = np.sqrt(rng.random()) * .42 * S * (1.05 - .45 * t)
        flower(buf, S / 2 + np.cos(a) * r, S / 2 + np.sin(a) * r * .95, rng.uniform(.040, .058) * S, 5, .40, .34 + .66 * t * rng.uniform(.85, 1.0), rng.random(), .22, rng.random() * 6.28, .20, .75)
    return buf


def spray(seed):
    """灌木枝：细枝上一对对的叶。"""
    rng = np.random.default_rng(seed)
    buf = blank()
    for b in range(11):
        ang = -1.5708 + (b - 5) * .30 + rng.normal(0, .06)
        length = rng.uniform(.62, .86) * S * (1 - abs(b - 5) * .035)
        x0, y0 = S * .5 + (b - 5) * 5, S * .97
        x1, y1 = x0 + np.cos(ang) * length * .92, y0 + np.sin(ang) * length
        twig(buf, x0, y0, x1, y1, 4.0, 1.6, .20)
        n = 9
        for k in range(n):
            t = .18 + .82 * k / (n - 1)
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            tone = np.clip(.22 + .74 * t * rng.uniform(.8, 1.05), 0, 1)
            for s in (-1, 1):
                leaf(buf, x, y, ang + s * rng.uniform(.65, 1.0), rng.uniform(.085, .13) * S * (1.1 - .3 * t), .028 * S, .5, s * .25, tone * rng.uniform(.85, 1.05), rng.random(), 0.0, .10, 0.0)
        leaf(buf, x1, y1, ang, .10 * S, .026 * S, .5, 0.0, 1.0, rng.random(), 0.0, .10, 0.0)
    return buf


def fern(seed):
    rng = np.random.default_rng(seed)
    buf = blank()
    sway = rng.uniform(-.12, .12)
    for k in range(34):
        t = k / 33
        x, y = S * (.5 + sway * t * t), S * (.98 - .93 * t)
        length = .40 * S * (np.sin((t * .86 + .10) * 3.1416) ** .75)
        for s in (-1, 1):
            leaf(buf, x, y, -1.5708 + s * (1.22 - .55 * t), max(length, 5), .017 * S * (1.1 - .5 * t), .35, -s * .35, .36 + .55 * t + rng.normal(0, .05), rng.random(), 0.0, .10, 0.0)
    twig(buf, S * .5, S * .99, S * (.5 + sway), S * .06, 4.2, 1.2, .55)
    return buf


def blades(seed, count, tall, wide, lean=.5, ear=False, cols=1, rows=1, base=.98, low=.12):
    """从底边长起来的一丛草叶；ear = 顶上带穗。"""
    rng = np.random.default_rng(seed)
    buf = blank(cols, rows)
    H, W = buf.shape[:2]
    for t in np.sort(rng.random(count)):
        x = W * rng.uniform(.10, .90)
        ang = -1.5708 + rng.normal(0, .16) + (x / W - .5) * .55 * lean
        length = rng.uniform(*tall) * H
        tone = low + (1 - low) * t * rng.uniform(.8, 1)
        leaf(buf, x, H * base, ang, length, rng.uniform(*wide) * S, .16, rng.normal(0, .35) * lean, tone, rng.random(), 0.0, .06, 0.0)
        if ear and rng.random() < .55:
            bx = x + np.cos(ang) * length * .9
            by = H * base + np.sin(ang) * length * .9
            for k in range(9):
                q = k / 8
                cx, cy = bx + np.cos(ang + .25) * q * .16 * H, by + np.sin(ang + .25) * q * .16 * H
                for s in (-1, 1):
                    leaf(buf, cx, cy, ang + .25 + s * .42, .055 * H, .010 * H, .4, 0.0, .45 + .5 * t, rng.random(), 1.0, .05, 0.0)
                leaf(buf, cx, cy, ang + .25 + rng.normal(0, .2), .10 * H, .0022 * H, .3, 0.0, .75, rng.random(), 1.0, 0.0, 0.0)
    return buf


def clump(seed, count, wide, seedhead):
    """一丛草：全从中间一点散开，外圈的叶往两边弯下来，底边不会露出一条直线。"""
    rng = np.random.default_rng(seed)
    buf = blank()
    for t in np.sort(rng.random(count)):
        side = rng.normal(0, .42) * (1.25 - .5 * t)
        x = S * (.5 + rng.normal(0, .035))
        length = S * rng.uniform(.52, .93) * (1 - .22 * min(abs(side), 1.2))
        ang = -1.5708 + side
        leaf(buf, x, S * rng.uniform(.955, .985), ang, length, rng.uniform(*wide) * S, .16, side * rng.uniform(.5, 1.0) + rng.normal(0, .15), .10 + .88 * t * rng.uniform(.8, 1), rng.random(), 0.0, .06, 0.0)
        if seedhead and rng.random() < .30:
            for k in range(8):
                q = .74 + .24 * k / 7
                bx, by = x + np.cos(ang) * length * q, S * .97 + np.sin(ang) * length * q
                for s in (-1, 1):
                    leaf(buf, bx, by, ang + s * .5, .034 * S, .006 * S, .4, 0.0, .55 + .4 * t, rng.random(), 1.0, .05, 0.0)
    return buf


def dock():
    """贴地一圈宽叶（车前一类），从上往下看是一朵。"""
    rng = np.random.default_rng(88)
    buf = blank()
    for ring, (n, size, tone) in enumerate(((9, .46, .36), (7, .36, .62), (5, .24, .92))):
        for k in range(n):
            a = (k + ring * .4 + rng.uniform(-.15, .15)) / n * 6.2832
            leaf(buf, S / 2 + np.cos(a) * S * .02, S / 2 + np.sin(a) * S * .02, a, S * size * rng.uniform(.88, 1.04), S * .070 * (1.1 - ring * .18), .62, rng.normal(0, .12), tone * rng.uniform(.85, 1.05), rng.random(), 0.0, .16, 0.0)
    return buf


def ivy(seed):
    """一条往下垂的藤，叶子左右错开，梢头变细。"""
    rng = np.random.default_rng(seed)
    buf = blank(1, 2)
    H, W = buf.shape[:2]
    strands = [(W * rng.uniform(.28, .42), 1.0), (W * rng.uniform(.52, .72), rng.uniform(.62, .86)), (W * rng.uniform(.40, .60), rng.uniform(.40, .62))]
    items = []
    for x0, reach in strands:
        phase, amp = rng.random() * 6.28, rng.uniform(.03, .07) * W
        n = int(46 * reach)
        for k in range(n):
            t = k / n
            x, y = x0 + np.sin(phase + t * 7) * amp, H * .005 + t * reach * H * .97
            disc(buf, x, y, 3.0 * (1.2 - t), .16, .5, 0)
            items.append((x, y, t))
    rng.shuffle(items)
    for q, (x, y, t) in enumerate(items):
        size = rng.uniform(.10, .17) * W * (1.12 - .55 * t)
        side = 1 if rng.random() < .5 else -1
        ang = 1.5708 - side * rng.uniform(.35, 1.25)
        tone = .20 + .78 * (q / len(items)) * rng.uniform(.78, 1)
        hue = rng.random()
        for d, f in ((-.75, .72), (.75, .72), (0, 1.0)):
            leaf(buf, x, y, ang + d, size * f, size * .24 * f, .55, 0.0, tone, hue, 0.0, .10, 0.0)
    return buf


def wisteria(seed):
    """一串花穗：上宽下尖，花瓣一层压一层。"""
    rng = np.random.default_rng(seed)
    buf = blank(1, 2)
    H, W = buf.shape[:2]
    for t in np.sort(rng.random(30)):
        leaf(buf, W * rng.uniform(.25, .75), H * rng.uniform(.0, .10), 1.57 + rng.normal(0, .9), .30 * W, .055 * W, .5, .2, .2 + .5 * t, rng.random(), 0.0, .1, 0.0)
    for t in np.sort(rng.random(330)):
        v = rng.random() ** .8
        half = .30 * W * (1 - v) ** .55 + 4
        x, y = W * .5 + rng.normal(0, .42) * half, H * (.05 + v * .92)
        flower(buf, x, y, W * rng.uniform(.045, .070) * (1.15 - .5 * v), 3, .42, .28 + .72 * t, rng.random(), 0, rng.random() * 6.28, .0)
    return buf


def bed(seed, kind):
    """平铺在地上的落花 / 落叶（贴花，不是一团）。"""
    rng = np.random.default_rng(seed)
    buf = blank(2, 1)
    H, W = buf.shape[:2]
    for _ in range(150 if kind == "petal" else 78):
        a, r = rng.random() * 6.28, np.sqrt(rng.random())
        x, y = W * (.5 + .46 * r * np.cos(a)), H * (.5 + .44 * r * np.sin(a))
        if kind == "petal":
            leaf(buf, x, y, rng.random() * 6.28, rng.uniform(.030, .052) * W * .55, .011 * W, .6, .3, rng.uniform(.6, 1), rng.random(), 1.0, .04, .25)
        else:
            leaf(buf, x, y, rng.random() * 6.28, rng.uniform(.07, .12) * W * .5, .014 * W, .5, rng.normal(0, .5), rng.uniform(.4, 1), rng.random(), 0.0, .12, 0.0)
    return buf


def lily():
    """睡莲叶：圆盘缺一角，放射叶脉一分为二，边缘微翘发红，叶面有虫眼和水渍。"""
    buf = blank(2, 2)
    H = buf.shape[0]
    yy, xx = np.mgrid[0:H, 0:H] + .5
    dx, dy = xx / H * 2 - 1, yy / H * 2 - 1
    r, a = np.hypot(dx, dy), np.arctan2(dy, dx)
    rim = .93 + .012 * np.sin(a * 9 + 1) + .008 * np.sin(a * 17)
    body = np.clip((rim - r) * H * .5, 0, 1) * (np.abs(a - .6) > .13 * np.clip(1.1 - r, .15, 1) * 1.6)
    rng = np.random.default_rng(31)
    blot = nd.gaussian_filter(rng.standard_normal((H, H)), H * .02, mode="wrap")
    blot /= blot.std()
    fork = np.where(r > .52, 32, 16)
    vein = np.exp(-(np.abs(((a / 6.2832 * fork + (fork == 32) * .5) % 1) - .5) * r * 6.2832 / fork * 95) ** 2) * (r > .06)
    tone = .42 + .16 * r + .30 * vein + .20 * np.clip((r - .84) / .07, 0, 1) - .16 * np.exp(-(r / .10) ** 2) + .05 * blot
    # 叶面一瓣一瓣微微拱起
    tone += .10 * np.cos((a / 6.2832 * 16) * 6.2832) * r
    buf[..., 0], buf[..., 1], buf[..., 3] = tone, np.clip(.45 + .12 * blot, 0, 1), body
    buf[..., 2] = .22 * np.clip((r - .82) / .10, 0, 1)
    return buf


def moss():
    buf = blank(2, 2)
    H = buf.shape[0]
    rng = np.random.default_rng(5)
    for t in np.sort(rng.random(1500)):
        a, r = rng.random() * 6.28, rng.random() ** .7 * .47
        edge = 1 + .16 * np.sin(a * 3 + 1) + .10 * np.sin(a * 7)
        x, y = H * (.5 + r * edge * np.cos(a)), H * (.5 + r * edge * np.sin(a))
        leaf(buf, x, y, rng.random() * 6.28, rng.uniform(.012, .024) * H, .0055 * H, .5, .3, .25 + .75 * t, rng.random(), 0.0, .06, 0.0)
    return buf


def cabbage():
    """一片圆叶：白梗、皱边，拼成一棵时一圈一圈摆。"""
    buf = blank()
    yy, xx = np.mgrid[0:S, 0:S] + .5
    u, v = (S * .97 - yy) / (S * .92), (xx - S / 2) / (S * .46)
    rim = np.sqrt(np.clip(1 - np.clip((u - .56) / .44, -1.1, 1.5) ** 2, 0, 1)) * (1 + .05 * np.sin(u * 40) * (u > .3))
    body = np.clip((rim - np.abs(v)) * S * .4, 0, 1) * (u > 0)
    rib = np.exp(-(v / (.10 * (1.15 - u))) ** 2) * (u < .93)
    side = np.maximum(0, np.sin((u * 7 - np.abs(v) * 2.4) * 3.1416)) ** 5 * np.clip(1 - np.abs(v), 0, 1)
    buf[..., 0] = .42 + .30 * u + .38 * rib + .16 * side + .14 * np.clip((np.abs(v) / np.maximum(rim, .05) - .82) / .18, 0, 1)
    buf[..., 1], buf[..., 2], buf[..., 3] = .5, rib * .55, body
    return buf


def spike(seed):
    """薰衣草、鼠尾草一类：一丛细秆从一点散开，秆头一小截花穗，底下是灰绿的细叶团。"""
    rng = np.random.default_rng(seed)
    buf = blank(1, 2)
    H, W = buf.shape[:2]
    for t in np.sort(rng.random(70)):
        side = rng.normal(0, .55)
        leaf(buf, W * (.5 + rng.normal(0, .06)), H * rng.uniform(.95, .99), -1.5708 + side, H * rng.uniform(.18, .40), W * .013, .2, side * .5, .12 + .6 * t, rng.random(), 0.0, .06, 0.0)
    stems = sorted(((rng.normal(0, .26), rng.uniform(.66, .96)) for _ in range(19)), key=lambda q: -q[1])
    for order, (side, tall) in enumerate(stems):
        bend = side * .55
        n = 40
        pts = []
        for k in range(n + 1):
            q = k / n
            ang = -1.5708 + side + bend * q
            pts.append((pts[-1][0] + np.cos(ang) * H * tall / n, pts[-1][1] + np.sin(ang) * H * tall / n, ang) if pts else (W * (.5 + rng.normal(0, .04)), H * .97, ang))
        for (x0, y0, _), (x1, y1, _) in zip(pts, pts[1:]):
            twig(buf, x0, y0, x1, y1, 1.9, 1.7, .30)
        shade = .42 + .58 * order / len(stems)
        for k in range(int(n * .64), n + 1):
            x, y, ang = pts[k]
            q = (k / n - .64) / .36
            if .10 < q < .17:                       # 底下一轮花和上面断开一点
                continue
            for s in (-1, 1, 0):
                leaf(buf, x, y, ang + s * .85 + rng.normal(0, .15), W * .062 * (1.12 - .55 * q), W * .020, .55, 0.0, shade * (.55 + .5 * q) * rng.uniform(.8, 1.05), rng.random(), 1.0, .03, 0.0)
    return buf


def poppy():
    """虞美人：两片大瓣垫底、两片小瓣盖在上面，瓣边皱、瓣根有深斑，中间一圈黑蕊。"""
    rng = np.random.default_rng(231)
    buf = blank()
    yy, xx = np.mgrid[0:S, 0:S] + .5
    x, y = (xx - S / 2) / (S * .48), (yy - S / 2) / (S * .48)
    r, th = np.hypot(x, y), np.arctan2(y, x)
    fine = nd.gaussian_filter1d(rng.normal(0, 1, 720), 2.2, mode="wrap")
    crease = np.interp((th % (2 * np.pi)) / (2 * np.pi) * 720, np.arange(721), np.append(fine, fine[0])) / fine.std()
    for k, (turn, half, size, base) in enumerate(((1.75, 1.42, .99, .50), (4.80, 1.50, .95, .56), (.22, 1.12, .92, .80), (3.42, 1.18, .88, .86))):
        a = (th - turn + np.pi) % (2 * np.pi) - np.pi
        q = np.abs(a) / half
        rim = size * np.clip(1 - np.clip(q, 0, 1) ** 4.5, 0, 1) ** .55 * (1 + .045 * np.sin(a * 9 + k * 2.1) + .030 * np.sin(a * 17 + k))
        cover = np.clip((rim - r) * S * .48 + .5, 0, 1) * (q < 1)
        shade = np.clip((rim - r) / .10, 0, 1)
        if k > 1:                                                     # 上层瓣在下层瓣上压出一圈暗
            under = np.clip(1 - (r - rim) / .10, 0, 1) * (r >= rim) * (q < 1.06)
            buf[..., 0] *= 1 - .45 * under
        tone = base * (.60 + .46 * r) + .075 * crease * np.clip(r * 1.6 - .2, 0, 1) - .10 * q ** 2 + .10 * (1 - shade)
        tone = tone * (1 - .92 * np.clip((.36 + .05 * np.sin(a * 5) - r) / .10, 0, 1) * (q < .72))
        for c, value in enumerate((np.clip(tone, .02, 1), np.full_like(tone, .3 + .1 * k), np.ones_like(tone))):
            buf[..., c] = buf[..., c] * (1 - cover) + value * cover
        buf[..., 3] = np.maximum(buf[..., 3], cover)
    for k in range(44):
        a, far = k * 2.39996, S * .48 * rng.uniform(.17, .27)
        disc(buf, S / 2 + np.cos(a) * far, S / 2 + np.sin(a) * far, S * .0105, .03, .1, 0)
    disc(buf, S / 2, S / 2, S * .062, .62, .5, 0)
    return buf


def five():
    """勿忘我、野樱一类的五瓣小花：圆瓣一片压一片，瓣心有浅沟，中间一颗黄蕊带一圈白边。"""
    buf = blank()
    yy, xx = np.mgrid[0:S, 0:S] + .5
    x, y = (xx - S / 2) / (S * .48), (yy - S / 2) / (S * .48)
    r, th = np.hypot(x, y), np.arctan2(y, x)
    for k in range(5):
        a = (th - .35 - k * 2 * np.pi / 5 + np.pi) % (2 * np.pi) - np.pi
        along, off = r * np.cos(a), r * np.sin(a)
        size = (.98, .94, .97, .93, .96)[k]
        wide = .40 * np.sqrt(np.clip(1 - ((along - size * .58) / (size * .42)) ** 2, 0, 1)) * np.clip(along / .30, 0, 1) ** .5
        wide = np.where(along < size * .58, .40 * np.clip(along / (size * .58), 0, 1) ** .62, wide)
        wide = wide - .05 * np.exp(-(off / .05) ** 2) * (along > size * .9)
        cover = np.clip((wide - np.abs(off)) * S * .48 + .5, 0, 1) * (along > 0) * (along < size - .035 * np.exp(-(off / .07) ** 2))
        shadow = np.clip(1 - (np.abs(off) - wide) / .09, 0, 1) * (np.abs(off) >= wide) * (along > .05) * (along < size)
        buf[..., 0] *= 1 - .35 * shadow
        tone = .66 + .30 * along - .16 * np.exp(-(off / .025) ** 2) * (along < .8) - .10 * np.exp(-((np.abs(off) - .11) / .02) ** 2) * (along < .7) - .12 * np.abs(off) / .4
        for c, value in enumerate((np.clip(tone, .05, 1), np.full_like(tone, .2 + .12 * k), np.ones_like(tone))):
            buf[..., c] = buf[..., c] * (1 - cover) + value * cover
        buf[..., 3] = np.maximum(buf[..., 3], cover)
    disc(buf, S / 2, S / 2, S * .125, 1.0, .5, 1.0)
    disc(buf, S / 2, S / 2, S * .088, .95, .95, .45)
    return buf


def single(kind):
    buf = blank()
    c = S / 2
    if kind == "daisy":
        flower(buf, c, c, S * .47, 13, .17, .95, .5, 0, .1, .27, .35)
    elif kind == "puff":
        rng = np.random.default_rng(9)
        for k in range(90):
            leaf(buf, c, c, k * 2.39996, S * rng.uniform(.34, .47), S * .012, .8, 0.0, rng.uniform(.7, 1), .5, 1.0, 0.0, 0.0)
        disc(buf, c, c, S * .10, .4, .5, 0)
    elif kind == "bell":
        for k in range(3):
            twig(buf, c, S * .99, S * (.28 + k * .22), S * (.30 - .10 * (k == 1)), 3, 2, .35)
            x, y = S * (.28 + k * .22), S * (.30 - .10 * (k == 1))
            for d in (-.55, 0, .55):
                leaf(buf, x, y, 1.5708 + d, S * .24, S * .055, .7, 0.0, .95 - abs(d) * .4, .5, 1.0, .06, .12)
        for s in (-1, 1):
            leaf(buf, c, S * .98, -1.5708 + s * .8, S * .42, S * .05, .3, s * .3, .55, .5, 0.0, .1, 0.0)
    elif kind == "petal":
        leaf(buf, S * .08, c, 0.0, S * .84, S * .30, .6, 0.0, .95, .5, 1.0, .05, 0.0)
    elif kind == "blob":
        yy, xx = np.mgrid[0:S, 0:S] + .5
        r = np.hypot(xx / S * 2 - 1, yy / S * 2 - 1)
        buf[..., 0], buf[..., 3] = .5, np.clip(1 - r, 0, 1) ** 1.6
    elif kind == "stem":
        buf[...] = (.55, .5, 0, 1)
        yy, xx = np.mgrid[0:S, 0:S] + .5
        buf[..., 0] = .30 + .35 * (1 - yy / S) + .2 * np.sin(xx / S * 3.1416)
    elif kind == "clover":
        rng = np.random.default_rng(4)
        spots = [(np.sqrt((k + .5) / 74), k * 2.39996) for k in range(74)]
        rng.shuffle(spots)
        for i, (r, a) in enumerate(spots):
            edge = .40 * (1 + .18 * np.sin(a * 2 + 1) + .10 * np.sin(a * 5))
            x, y, q = c + np.cos(a) * r * edge * S + rng.normal(0, 5), c + np.sin(a) * r * edge * S + rng.normal(0, 5), rng.random() * 6.28
            tone, hue, size = .22 + .78 * i / 74 * rng.uniform(.8, 1), rng.random(), rng.uniform(.85, 1.15)
            for k in range(3):
                leaf(buf, x, y, q + k * 2.094, S * .068 * size, S * .034 * size, .85, 0.0, tone, hue, 0.0, .14, .16)
    elif kind == "tuft":
        return blades(77, 46, (.45, .92), (.010, .020), 1.2)
    return buf


def cell(name):
    if name.startswith("broad"):
        k = int(name[-1])
        return cluster(100 + k, 128, (.12, .185), (.030, .046), .55, .25, .13)
    if name.startswith("slim"):
        return cluster(120 + int(name[-1]), 170, (.12, .20), (.014, .021), .45, .4, .08)
    if name.startswith("fan"):
        return cluster(130 + int(name[-1]), 120, (.085, .13), (.044, .062), 1.05, .12, .07, notch=.10)
    if name.startswith("bloom"):
        return bloom(140 + int(name[-1]))
    if name.startswith("spray"):
        return spray(150 + int(name[-1]))
    if name.startswith("fern"):
        return fern(160 + int(name[-1]))
    if name.startswith("ivy"):
        return ivy(170 + int(name[-1]))
    if name.startswith("fringe"):
        return blades(180 + int(name[-1]), 92, (.40, .94), (.008, .015), .9)
    if name.startswith("wheat"):
        return blades(190 + int(name[-1]), 62, (.46, .80), (.006, .011), .7, True)
    if name.startswith("reed"):
        return blades(200 + int(name[-1]), 38, (.50, .92), (.010, .019), .5, name.endswith("1"), 1, 2)
    if name.startswith("wisteria"):
        return wisteria(210 + int(name[-1]))
    if name.startswith("clump"):
        return clump(240 + int(name[-1]), (74, 58, 66)[int(name[-1])], ((.007, .013), (.010, .018), (.006, .011))[int(name[-1])], name == "clump2")
    if name == "dock":
        return dock()
    return {"petals": lambda: bed(220, "petal"), "fallen": lambda: bed(221, "leaf"), "lily": lily, "moss": moss, "cabbage": cabbage, "poppy": poppy, "five": five, "spike": lambda: spike(230)}.get(name, lambda: single(name))()


def bleed(img):
    """透明处填上最近的叶色，缩小时边缘不发黑。"""
    solid = img[..., 3] > .5
    _, (j, i) = nd.distance_transform_edt(~solid, return_indices=True)
    out = img.copy()
    out[..., :3] = img[j, i, :3]
    return out


def uv(name):
    """(u0, v0, u1, v1)，v 朝上；四周让 2 像素。"""
    c, r, w, h = CELLS[name]
    p, full = 2.0, CELL * GRID
    return (c * CELL + p) / full, 1 - ((r + h) * CELL - p) / full, ((c + w) * CELL - p) / full, 1 - (r * CELL + p) / full


def draw(name):
    return name, cell(name)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--sheet")
    a = a.parse_args()
    full = np.zeros((CELL * GRID, CELL * GRID, 4))
    with ProcessPoolExecutor(3) as pool:
        drawn = dict(pool.map(draw, CELLS, chunksize=4))
    for name, (c, r, w, h) in CELLS.items():
        buf = drawn[name]
        assert buf.shape[:2] == (h * S, w * S), name
        alpha = buf[..., 3:4]
        small = np.concatenate([buf[..., :3] * alpha, alpha], -1).reshape(h * CELL, OVER, w * CELL, OVER, 4).mean((1, 3))
        small[..., :3] /= np.maximum(small[..., 3:4], 1e-4)
        full[r * CELL:(r + h) * CELL, c * CELL:(c + w) * CELL] = bleed(small)
    image = (np.clip(full, 0, 1) * 255 + .5).astype(np.uint8)
    geo.OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(image).save(geo.OUT / "atlas.png")
    if a.sheet:
        t, hue, petal, alpha = (full[..., k:k + 1] for k in range(4))
        green = np.array([.13, .20, .05]) * (1 - t) + np.array([.62, .74, .26]) * t
        pink = np.array([.55, .30, .36]) * (1 - t) + np.array([1.0, .86, .88]) * t
        color = green * (1 - petal) + pink * petal
        back = np.array([.30, .34, .38])
        Image.fromarray(((color * alpha + back * (1 - alpha)).clip(0, 1) * 255).astype(np.uint8)).resize((1536, 1536), Image.LANCZOS).save(a.sheet, quality=88)


if __name__ == "__main__":
    main()
