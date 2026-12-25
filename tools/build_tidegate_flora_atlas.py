"""潮闸镇植被图集：叶簇、松针、草丛、芦苇、香蒲、野花、海带、爬墙虎、落叶，全部程序化画，一张 2048 带透明。

输出 ArtSource/Tidegate/surface/flora/tidegate_flora.png（sRGB，A = 镂空）和 tidegate_flora.json（每格画到的范围，Unity 构建器按它贴）。
叶片一片一片叠上去：先压一道影、再画叶身、受光半边提亮、叶脉；镂空边外的颜色向外铺开，缩小后不出黑边。
用法：python -X utf8 tools/build_tidegate_flora_atlas.py [--preview 预览.jpg]       标记 TIDEGATE_FLORA_OK
"""
import argparse, json, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource/Tidegate/surface/flora"
SS = 2                                                                    # 画的时候放大两倍，再缩回去
F = np.float32


def hexc(t):
    t = t.lstrip("#")
    return np.array([int(t[k:k + 2], 16) for k in (0, 2, 4)], F) / 255


class Cell:
    def __init__(self, w, h, seed):
        self.w, self.h = w * SS, h * SS
        self.rgb, self.a = np.zeros((self.h, self.w, 3), F), np.zeros((self.h, self.w), F)
        self.rng = np.random.default_rng(seed)

    def shape(self, pts, colour, shadow=.0, grow=0):
        """填一个多边形（像素坐标，已含放大）；shadow = 先在底下压一道影。"""
        p = np.asarray(pts, F)
        lo, hi = np.floor(p.min(0)).astype(int) - 8, np.ceil(p.max(0)).astype(int) + 9
        x0, y0, x1, y1 = max(lo[0], 0), max(lo[1], 0), min(hi[0], self.w), min(hi[1], self.h)
        if x0 >= x1 or y0 >= y1:
            return None
        m = np.zeros((y1 - y0, x1 - x0), np.uint8)
        q = ((p - (x0, y0)) * 16).astype(np.int32).reshape(-1, 1, 2)
        cv2.fillPoly(m, [q], 255, cv2.LINE_AA, 4)
        m = m.astype(F) / 255
        sl = np.s_[y0:y1, x0:x1]
        if shadow:
            s = cv2.GaussianBlur(np.roll(m, (4, 3), (0, 1)), (0, 0), 3.2) * shadow
            self.rgb[sl] *= (1 - s)[..., None]
        self.rgb[sl] = self.rgb[sl] * (1 - m[..., None]) + np.asarray(colour, F) * m[..., None]
        self.a[sl] = np.maximum(self.a[sl], m)
        return sl, m

    def stroke(self, pts, w0, w1, colour, shadow=0.):
        """带粗细变化的一笔（草叶、松针、茎）。"""
        p = np.asarray(pts, F)
        t = np.gradient(p, axis=0)
        n = np.stack([-t[:, 1], t[:, 0]], 1) / np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-6)
        r = (w0 + (w1 - w0) * np.linspace(0, 1, len(p)) ** 1.3)[:, None] * .5
        return self.shape(np.concatenate([p + n * r, (p - n * r)[::-1]]), colour, shadow)

    def leaf(self, x, y, ang, length, width, colour, light=1., shadow=.45, tip=.62, rib=True, curl=0.):
        """一片叶：身子、受光半边、主脉。ang 0 朝右。"""
        u = np.linspace(0, 1, 11)
        half = width * .5 * np.sin(np.pi * u ** tip) ** .85
        bend = curl * length * u * u
        c, s = np.cos(ang), np.sin(ang)
        def at(a, b):
            return np.stack([x + a * c - b * s, y + a * s + b * c], -1)
        a = u * length
        body = np.concatenate([at(a, bend + half), at(a, bend - half)[::-1]])
        col = np.asarray(colour, F) * light
        self.shape(body, col, shadow)
        up = -1 if np.cos(ang) >= 0 else 1                                   # 朝上的半边亮
        self.shape(np.concatenate([at(a, bend + up * half * .94), at(a, bend)[::-1]]), np.clip(col * 1.22 + .02, 0, 1))
        if rib:
            self.stroke(at(a * .92, bend), 2.2, .8, np.clip(col * 1.35 + .05, 0, 1))

    def finish(self):
        a = cv2.resize(self.a, (self.w // SS, self.h // SS), interpolation=cv2.INTER_AREA)
        pre = cv2.resize(self.rgb * self.a[..., None], (self.w // SS, self.h // SS), interpolation=cv2.INTER_AREA)
        rgb = pre / np.maximum(a, 1e-3)[..., None]
        # 透明处的颜色从近处铺出来，缩小后边上不发黑
        known, spread, weight = (a > .5).astype(F), rgb * (a > .5)[..., None], None
        for r in (2, 6, 18, 60):
            w = cv2.GaussianBlur(known, (0, 0), r); c = cv2.GaussianBlur(spread, (0, 0), r) / np.maximum(w, 1e-5)[..., None]
            rgb = np.where((a < .5)[..., None] & (w > 1e-3)[..., None] & ((weight is None) | (np.asarray(weight if weight is not None else w * 0) < 1e-3))[..., None], c, rgb)
            weight = w if weight is None else np.maximum(weight, w)
        return np.dstack([np.clip(rgb, 0, 1), a])


def broadleaf(c, greens, size=(27, 43), clusters=84, leaves=(7, 11), fan=(1.5, 3.1), rounder=.62, dry=.02):
    """香樟一类的叶簇：几十个小枝头乱长，每个枝头一把叶子朝外张开。不能画成一朵从中心往外放射的花，
    铺满树冠时每张贴片会各露一颗亮心，整棵树像开满黄花。明暗只跟前后层次和左上方来的天光走。
    fan = 一把叶子张开的角度：过了半圈就是一颗颗星，远看像三十厘米大的枫叶。"""
    R = c.w * .47
    for th in np.linspace(0, 2 * np.pi, 8)[:-1] + c.rng.uniform(0, 1):                   # 小枝
        bow = c.rng.normal(0, 16)
        c.stroke([(c.w / 2 + np.cos(th) * R * .80 * t - np.sin(th) * bow * np.sin(np.pi * t), c.h / 2 + np.sin(th) * R * .80 * t + np.cos(th) * bow * np.sin(np.pi * t)) for t in np.linspace(0, 1, 8)], 9, 3, hexc("#4d3d2c") * .7)
    spot = c.rng.permutation(clusters)                                                       # 向日葵式铺开再打乱先后：不留大窟窿，也看不出圈
    for k in range(clusters):
        q = k / clusters
        r, th = R * .83 * np.sqrt((spot[k] + .5) / clusters) + c.rng.normal(0, .05) * R, spot[k] * 2.39996 + c.rng.normal(0, .22)
        x, y = c.w / 2 + r * np.cos(th), c.h / 2 + r * np.sin(th)
        aim, n, tone = th + c.rng.normal(0, 1.), int(c.rng.integers(*leaves)), c.rng.uniform(.88, 1.10)
        spread, base = c.rng.uniform(*fan), greens[c.rng.integers(len(greens))]
        sky = 1 - .13 * ((x - c.w / 2) * .55 + (y - c.h / 2) * .84) / R
        for j in c.rng.permutation(n):
            ang = aim + (j / (n - 1) - .5) * spread + c.rng.normal(0, .16)
            L = c.rng.uniform(*size) * SS
            for _ in range(6):                                                               # 伸出格子就缩短
                if max(abs(x + np.cos(ang) * L - c.w / 2), abs(y + np.sin(ang) * L - c.h / 2)) < c.w * .485:
                    break
                L *= .8
            col = base * .6 + greens[c.rng.integers(len(greens))] * .4
            if c.rng.random() < dry:
                col = hexc("#7f7340")
            c.leaf(x, y, ang, L, L * c.rng.uniform(.38, .50), col, (.50 + .50 * q) * tone * sky * c.rng.uniform(.92, 1.08), .42, rounder, curl=c.rng.normal(0, .10))


def pine(c, heads=11):
    """黑松：枝头一把一把的针束，从高处看是一朵朵放射的星。每根画成一头粗一头尖的楔子，几根并一根：
    贴片在屏幕上只有五六十个像素宽，照真松针的粗细画，缩小以后全糊成一团圆边的西兰花。"""
    R, spots = c.w * .33, []
    for _ in range(4000):                                                                    # 枝头彼此让开，缝里透出后面的暗处
        r, th = R * np.sqrt(c.rng.uniform(0, 1)), c.rng.uniform(0, 2 * np.pi)
        p = np.array([c.w / 2 + r * np.cos(th), c.h / 2 + r * np.sin(th)])
        if all(np.hypot(*(p - q)) > c.w * .165 for q in spots):
            spots.append(p)
        if len(spots) == heads:
            break
    for x, y in spots:
        c.stroke([(c.w / 2 + (x - c.w / 2) * t, c.h / 2 + (y - c.h / 2) * t + np.sin(t * 3.1) * 10) for t in np.linspace(0, 1, 7)], 17, 9, hexc("#6a5140") * .62)
    for k, (x, y) in enumerate(spots):
        q = k / max(len(spots) - 1, 1); reach = c.w * c.rng.uniform(.135, .170); turn = c.rng.uniform(0, 6.28)
        for ring, (n, far, light) in enumerate(((13, 1., .50), (11, .80, .80), (8, .54, 1.12))):   # 下面一圈长而暗，越往上越短越亮
            for i in range(n):
                a = turn + ring * .27 + (i + c.rng.normal(0, .16)) / n * 6.283
                L = reach * far * c.rng.uniform(.86, 1.12)
                w = c.w * (.0190 - .0022 * ring)
                sky = 1.10 - .16 * np.sin(a)                                                   # 朝上的一侧迎着天光
                col = PINE[min(4, int(c.rng.integers(0, 3)) + ring)] * light * (.72 + .36 * q) * sky * c.rng.uniform(.90, 1.10)
                b = a + c.rng.normal(0, .10)
                tip = (x + np.cos(a) * L * .55 + np.cos(b) * L * .45, y + np.sin(a) * L * .55 + np.sin(b) * L * .45)
                if max(abs(tip[0] - c.w / 2), abs(tip[1] - c.h / 2)) > c.w * .492:
                    continue
                c.stroke([(x, y), (x + np.cos(a) * L * .55, y + np.sin(a) * L * .55), tip], w, w * .22, np.clip(col, 0, 1), .30 if ring else .16)
        for i in range(3):                                                                      # 当年抽的嫩芽
            a = c.rng.uniform(0, 6.28); L = c.w * .020
            c.stroke([(x, y), (x + np.cos(a) * L, y + np.sin(a) * L)], 13, 7, hexc("#a08a58") * (.70 + .30 * q))


def bush(c, greens, dots=None):
    broadleaf(c, greens, size=(19, 30), clusters=135, leaves=(7, 11), fan=(2.8, 4.8), rounder=.8, dry=.0)
    if dots is not None:
        for _ in range(46):
            r = c.w * .40 * np.sqrt(c.rng.random()); th = c.rng.uniform(0, 6.28); x, y = c.w / 2 + r * np.cos(th), c.h / 2 + r * np.sin(th)
            for k in range(5):
                a = k * 1.2566 + th
                c.leaf(x, y, a, 11 * SS, 8 * SS, dots, c.rng.uniform(.85, 1.1), .1, .8, rib=False)
            c.shape([(x + 5 * np.cos(t), y + 5 * np.sin(t)) for t in np.linspace(0, 6.28, 9)], hexc("#e2b64c"))


def blades(c, cx, base, count, height, spread, colours, width=(7, 12), droop=.35, clip=None):
    """草丛正面：从一处长出来的草叶，外圈往两边倒。"""
    order = np.sort(c.rng.random(count))
    for q in order:
        side = c.rng.normal(0, .55)
        H = height * c.rng.uniform(.55, 1.) * (1 - .25 * abs(side)) * SS
        x0 = cx + c.rng.normal(0, spread * .16) * SS
        lean = side * spread * .75 * SS
        t = np.linspace(0, 1, 9)
        x = x0 + lean * t ** 1.5
        y = base - H * (t - droop * np.abs(side) * t ** 2.6)
        lit = (.48 + .62 * q) * c.rng.uniform(.88, 1.12)
        if clip:
            x = np.clip(x, clip[0] + 3, clip[1] - 3)
        w = c.rng.uniform(*width) * SS * .5
        col = colours[c.rng.integers(len(colours))]
        pts = np.stack([x, y], 1)
        c.stroke(pts, w, w * .12, col * lit, .22)
        c.stroke(pts[1:] + (w * .16, 0), w * .34, w * .05, np.clip(col * lit * 1.28 + .02, 0, 1))


def rosette(c, cx, cy, R, colours, leaves=15, notch=False):
    """贴地长的野草，从上往下看。"""
    for k in range(leaves):
        a = k * 2.4 + c.rng.normal(0, .15); q = k / leaves
        L = R * (1.0 - .55 * q) * c.rng.uniform(.85, 1.05) * SS
        c.leaf(cx, cy, a, L, L * (.34 if notch else .44), colours[c.rng.integers(len(colours))], .55 + .55 * q, .5, .55 if notch else .7, curl=c.rng.normal(0, .08))


REED = [hexc(t) for t in ("#76834f", "#66764a", "#879060", "#5a6b45", "#98945f")]
STRAW = [hexc(t) for t in ("#a8995f", "#b5a570", "#94894f")]


def reed(c, cattail=0.):
    """
    一整丛芦苇，占满一格（约 1.2 米宽）：后中前三层秆子，长叶斜着往上、梢头再垂，芦花蓬松地顺风歪向右边。
    游戏镜头下一丛只有七八十像素宽，秆子、叶子、花穗的粗细按那个大小定；画得太细，缩小后会糊成一根根粗柱子。
    cattail = 其中多少根顶上是蒲棒。
    """
    W, H, r = c.w, c.h, c.rng
    lo, hi, plumes = 8, W - 8, []

    def foot(x, layer):
        """秆脚排成一个扁圆：中间低、两边高，后排更高。俯视镜头下就是地上的一圈，底边不会是一条直线。"""
        return H - 44 - 62 * (2 - layer) - 96 * min(abs(x / W - .42) / .40, 1.) ** 2

    def blade(x, y, L, s, w, col, rise, light, droop=0.):
        u = np.linspace(0, 1, 10)
        px, py = np.clip(x + s * L * (.80 * u + .10 * u * u), lo, hi), np.clip(y - L * (rise * u - (rise * .92 + .10 + droop) * u ** 2.3), lo, H - 3)
        c.stroke(np.stack([px, py], 1), w, 2.5, np.clip(col * light, 0, 1), .22)
        c.stroke(np.stack([px[:8], py[:8] - w * .18], 1), w * .30, 1.5, np.clip(col * light * 1.24 + .02, 0, 1))

    for layer, (count, light, h0, h1) in enumerate(((7, .52, .74, .97), (6, .78, .66, .92), (5, 1., .50, .80))):
        xs = np.linspace(.15, .60, count) + r.normal(0, .034, count)
        r.shuffle(xs)
        for _ in range(17):                                                   # 根上一圈短叶，盖住秆脚
            x, L, s = r.uniform(.12, .84) * W, r.uniform(170, 330) * (1.1 - .12 * layer), 1 if r.random() < .66 else -1
            blade(x, foot(x, layer), L * r.uniform(.8, 1.1), s * r.uniform(.25, .8), r.uniform(17, 27), (REED + STRAW[:2])[r.integers(7)], r.uniform(1.0, 1.6), light * r.uniform(.55, .80), r.uniform(0, .16))
        for k in range(count):
            h = (r.uniform(h0, h1) * (H - 150) + 20) * (1 - .26 * min(abs(xs[k] - .40) / .26, 1.) ** 2); lean = r.uniform(45, 150) + (xs[k] - .38) * 170  # 中间高两边矮，成一蓬
            t = np.linspace(0, 1, 14); x = xs[k] * W + lean * t ** 1.8; base = foot(xs[k] * W, layer); y = base - (h - (H - 2 - base) * .55) * t * (1 - .05 * t); lit = light * r.uniform(.9, 1.08)
            col = REED[r.integers(5)] * .55 + STRAW[r.integers(3)] * .45
            c.stroke(np.stack([x, y], 1), 13, 7, np.clip(col * lit * .86, 0, 1), .25)
            c.stroke(np.stack([x - 2.5, y], 1), 4.5, 2.5, np.clip(col * lit * 1.22, 0, 1))
            for at in np.sort(r.uniform(.10, .86, 4 + r.integers(3))):        # 迎风那侧的叶子被吹得贴着秆，短一截
                i = at * 13; a = int(i); f = i - a; s = 1 if r.random() < .68 else -1
                L = r.uniform(170, 390) * (1. if s > 0 else .60) * (1.08 - .45 * at)
                blade(x[a] * (1 - f) + x[a + 1] * f, y[a] * (1 - f) + y[a + 1] * f, L, s * r.uniform(.55, 1.), r.uniform(15, 26), (REED * 2 + STRAW)[r.integers(13)], r.uniform(.75, 1.55), lit * r.uniform(.84, 1.08))
            plumes.append((layer, x[-1], y[-1], x[-1] - x[-3], y[-1] - y[-3], lit, r.random() < cattail))
        for _, x, y, dx, dy, lit, cat in [p for p in plumes if p[0] == layer]:
            n = np.hypot(dx, dy); dx, dy = dx / n, dy / n
            if cat:
                L, w, cy = 118, 25, y + 20
                u = np.linspace(-1, 1, 14); prof = np.sqrt(np.clip(1 - np.abs(u) ** 5, 0, 1)) * w * .5
                c.stroke([(x, y - 70), (x - 2, y + 40)], 7, 7, hexc("#8d8450") * lit)
                c.shape(np.concatenate([np.stack([x + prof, cy + u * L * .5], 1), np.stack([x - prof, cy + u * L * .5], 1)[::-1]]), hexc("#6b4227") * lit, .35)
                c.shape(np.concatenate([np.stack([x - prof * .1, cy + u * L * .46], 1), np.stack([x - prof * .82, cy + u * L * .46], 1)[::-1]]), hexc("#9a683e") * lit)
                continue
            L, u = r.uniform(175, 250) * (1. if layer else .92), np.linspace(0, 1, 12)
            ax = np.minimum(x - dx * 20 + dx * L * u + L * .42 * u ** 2, hi - 14)
            ay = np.maximum(y - dy * 20 + dy * L * u * (1 - .25 * u) + L * .20 * u ** 2.4, 16)  # 穗子顺风弯下去
            half = (26 * np.sin(np.pi * np.clip(.10 + .86 * u, 0, 1)) ** .8 + 3) * r.uniform(.9, 1.12)
            tx, ty = np.gradient(ax), np.gradient(ay); m = np.maximum(np.hypot(tx, ty), 1e-6); nx, ny = -ty / m, tx / m
            c.shape(np.concatenate([np.stack([ax + nx * half, ay + ny * half], 1), np.stack([ax - nx * half, ay - ny * half], 1)[::-1]]), hexc("#80766f") * lit, .30)
            for _ in range(96):                                               # 一绺一绺的绒毛，朝光的一侧发银
                v = r.random() ** .85; i = v * 11; a = int(min(i, 10)); f = i - a; side = r.uniform(-1, 1); hw = np.interp(v, u, half)
                q = (ax[a] * (1 - f) + ax[a + 1] * f + nx[a] * hw * side * .7, ay[a] * (1 - f) + ay[a + 1] * f + ny[a] * hw * side * .7)
                ln = r.uniform(26, 52) * (1.05 - .35 * v)
                ex, ey = q[0] + (tx[a] / m[a] * .86 + nx[a] * side * .62) * ln + 6, q[1] + (ty[a] / m[a] * .86 + ny[a] * side * .62) * ln + ln * .18
                col = mixc("#bdb0a4", "#f4eee6", r.random()) if ny[a] * side < 0 else mixc("#8d8178", "#c6bbb0", r.random())
                c.stroke([q, ((q[0] + ex) / 2, (q[1] + ey) / 2 - 2), (min(ex, hi), ey)], 8.5, 2., np.clip(col * lit, 0, 1), .06)


def mixc(a, b, t):
    return hexc(a) * (1 - t) + hexc(b) * t


def flowers(c, cx, half, petal, core, n=9):
    greens = [hexc(t) for t in ("#6d8a3f", "#7e9848", "#587436")]
    base = c.h - 4
    blades(c, cx, base, 30, 120, 62, greens, (6, 10), .4, (cx - half + 6, cx + half - 6))
    for k in range(n):
        x, y = cx + c.rng.normal(0, 26) * SS, base - c.rng.uniform(90, 190) * SS
        x = np.clip(x, cx - half + 26, cx + half - 26)
        c.stroke([(cx + (x - cx) * t ** 1.4, base + (y - base) * t) for t in np.linspace(0, 1, 7)], 5, 3.4, greens[k % 3] * .9, .2)
        R = c.rng.uniform(9, 14) * SS
        for j in range(8):
            c.leaf(x, y, j * .785 + k, R, R * .62, petal, c.rng.uniform(.82, 1.05), .18, .85, rib=False)
        c.shape([(x + R * .30 * np.cos(t), y + R * .26 * np.sin(t)) for t in np.linspace(0, 6.28, 12)], core, .2)


def kelp(c):
    """搁浅的海带：几条宽窄不一的带子，边上起皱，湿亮。"""
    cols = [hexc(t) for t in ("#4a4a22", "#5a5528", "#38401f", "#6a5a2c")]
    for k in range(11):
        a, t = c.rng.uniform(0, 6.28), np.linspace(0, 1, 26)
        L, w = c.rng.uniform(.55, .92) * c.w * .5, c.rng.uniform(20, 40) * SS * .5
        cx, cy = c.w / 2 + c.rng.normal(0, 18) * SS, c.h / 2 + c.rng.normal(0, 18) * SS
        turn = np.cumsum(c.rng.normal(0, .11, 26)) + a
        x, y = cx + np.cumsum(np.cos(turn)) * L / 26, cy + np.cumsum(np.sin(turn)) * L / 26
        frill = 1 + .28 * np.sin(t * 34 + k)
        n = np.stack([-np.sin(turn), np.cos(turn)], 1) * (w * .5 * np.sin(np.pi * np.clip(t * .92 + .08, 0, 1)) ** .5 * frill)[:, None]
        p = np.clip(np.stack([x, y], 1), 14, c.w - 14); col = cols[k % 4] * (.7 + .5 * k / 11)
        c.shape(np.concatenate([p + n, (p - n)[::-1]]), col, .5)
        c.shape(np.concatenate([p + n * .55, (p + n * .10)[::-1]]), np.clip(col * 1.55 + .03, 0, 1))


def ivy(c):
    """爬墙虎：三裂叶层层往下搭。"""
    greens = [hexc(t) for t in ("#5b7a3a", "#4d6b34", "#6d8a42", "#7b8f48", "#8d7a3e")]
    pts = [(c.rng.uniform(.10, .90) * c.w, c.rng.uniform(.06, .90) * c.h) for _ in range(150)]
    pts.sort(key=lambda p: -p[1])
    for k, (x, y) in enumerate(pts):
        R = c.rng.uniform(26, 40) * SS; q = k / len(pts); col = greens[c.rng.integers(5)]
        if c.rng.random() < .05:
            col = hexc("#8a5a40")
        a = np.pi / 2 + c.rng.normal(0, .35); lit = (.60 + .5 * c.rng.random()) * (.85 + .3 * q)
        for d, s in ((-.75, .72), (.75, .72), (0, 1.)):
            c.leaf(x, y, a + d, R * s, R * s * .74, col, lit, .42, .72)


def litter(c, cx, cy, R):
    """落叶：红的、黄的、褐的，散在地上。"""
    cols = [hexc(t) for t in ("#8a5636", "#9a7a44", "#6f5336", "#7c4a34", "#a08a56", "#5f4a34")]
    for _ in range(44):
        r, th = R * SS * np.sqrt(c.rng.random()) * .84, c.rng.uniform(0, 6.28)
        L = c.rng.uniform(15, 24) * SS
        c.leaf(cx + r * np.cos(th), cy + r * np.sin(th), c.rng.uniform(0, 6.28), L, L * .46, cols[c.rng.integers(6)], c.rng.uniform(.75, 1.1), .4, .66, curl=c.rng.normal(0, .2))


PINE = [hexc(t) for t in ("#2f4930", "#3a5835", "#47683b", "#567642", "#6c8a4e")]
CAMPHOR = [hexc(t) for t in ("#53723a", "#5f8040", "#476434", "#6d8b47", "#7a9350", "#4f6f3c")]
SHRUB = [hexc(t) for t in ("#50703c", "#628245", "#446232", "#728c4a")]
LAWN = [hexc(t) for t in ("#6a8640", "#7a924a", "#5b7638", "#879a54")]
DRY = [hexc(t) for t in ("#a89a58", "#b8a866", "#8f8f4c", "#c4b478", "#7f8844")]
# 名字 → (列, 行, 宽, 高，单位 256 像素, 画法)
CELLS = {
    "broad0": (0, 0, 2, 2, lambda c: broadleaf(c, CAMPHOR)), "broad1": (2, 0, 2, 2, lambda c: broadleaf(c, CAMPHOR, clusters=78)), "broad2": (4, 0, 2, 2, lambda c: broadleaf(c, CAMPHOR[1:5], clusters=74, dry=.04)),
    "ivy": (6, 0, 2, 2, ivy),
    "pine0": (0, 2, 2, 2, pine), "pine1": (2, 2, 2, 2, pine), "bush0": (4, 2, 2, 2, lambda c: bush(c, SHRUB)), "bush1": (6, 2, 2, 2, lambda c: bush(c, SHRUB[:3], hexc("#d9a6b4"))),
    "tuft0": (0, 4, 2, 2, lambda c: blades(c, c.w / 2, c.h - 4, 92, 190, 235, LAWN, (11, 19), .45)), "tuft1": (2, 4, 2, 2, lambda c: blades(c, c.w / 2, c.h - 4, 74, 236, 190, LAWN + DRY[:2], (9, 15), .35)),
    "tuft2": (4, 4, 2, 2, lambda c: blades(c, c.w / 2, c.h - 4, 80, 205, 225, DRY, (9, 15), .5)),
    "rosette0": (6, 4, 1, 1, lambda c: rosette(c, c.w / 2, c.h / 2, 120, LAWN)), "rosette1": (7, 4, 1, 1, lambda c: rosette(c, c.w / 2, c.h / 2, 120, SHRUB, 22, True)),
    "litter0": (6, 5, 1, 1, lambda c: litter(c, c.w / 2, c.h / 2, 122)), "litter1": (7, 5, 1, 1, lambda c: litter(c, c.w / 2, c.h / 2, 122)),
    "reed0": (0, 6, 2, 2, reed), "reed1": (2, 6, 2, 2, lambda c: reed(c, .22)),
    "flower0": (4, 6, 1, 1, lambda c: flowers(c, c.w / 2, c.w / 2, hexc("#f0ead8"), hexc("#dba93a"))), "flower1": (5, 6, 1, 1, lambda c: flowers(c, c.w / 2, c.w / 2, hexc("#e6b93c"), hexc("#8a5a24"), 12)),
    "flower2": (4, 7, 1, 1, lambda c: flowers(c, c.w / 2, c.w / 2, hexc("#c886a4"), hexc("#e8d9a0"), 10)), "flower3": (5, 7, 1, 1, lambda c: flowers(c, c.w / 2, c.w / 2, hexc("#8f8fc8"), hexc("#e8d9a0"), 11)),
    "kelp": (6, 6, 2, 2, kelp),
}


SEED = {"reed0": 9102, "reed1": 9105}                                      # 香蒲两格并进芦苇以后，后面的花和海带仍用原来的种子，图不变


def paint(item):
    n, (name, (_, _, w, h, make)) = item
    c = Cell(w * 256, h * 256, SEED.get(name, 700 + n + (2 if n > list(CELLS).index("reed1") else 0)))
    make(c)
    return name, c.finish()


def draw(name):
    keys = list(CELLS)
    return paint((keys.index(name), (name, CELLS[name])))


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--preview"); ap.add_argument("--jobs", type=int, default=1); a = ap.parse_args()
    atlas = np.zeros((2048, 2048, 4), F)
    pool = ProcessPoolExecutor(a.jobs) if a.jobs > 1 else None
    for name, im in (pool.map if pool else map)(draw, list(CELLS)):
        x, y, w, h, _ = CELLS[name]
        im[0, :, 3] = im[:, 0, 3] = im[:, -1, 3] = 0
        if not name.startswith(("tuft", "reed", "flower")):
            im[-1, :, 3] = 0
        atlas[y * 256:(y + h) * 256, x * 256:(x + w) * 256] = im
    OUT.mkdir(parents=True, exist_ok=True)
    cv2.imwrite(str(OUT / "tidegate_flora.png"), (atlas[..., [2, 1, 0, 3]] * 255 + .5).astype(np.uint8))
    # Unity 的 v 从下往上：y 翻一下
    # 每格记「画到的那一块」：贴片只盖住有叶子的部分，透明边少画一圈是一圈。前四个是 uv 矩形，后两个是这一块占整格的宽高比例，
    # 再后两个是它的中心相对整格中心的偏移（也按整格算），贴片大小仍按整格的米数定
    rects = {}
    for k, (x, y, w, h, _) in CELLS.items():
        ys, xs = np.where(atlas[y * 256:(y + h) * 256, x * 256:(x + w) * 256, 3] > .12)
        x0, x1, y0, y1 = max(int(xs.min()) - 3, 0), min(int(xs.max()) + 4, w * 256), max(int(ys.min()) - 3, 0), min(int(ys.max()) + 4, h * 256)
        rects[k] = [(x * 256 + x0) / 2048, 1 - (y * 256 + y1) / 2048, (x1 - x0) / 2048, (y1 - y0) / 2048,
                    (x1 - x0) / (w * 256), (y1 - y0) / (h * 256), (x0 + x1) / 2 / (w * 256) - .5, .5 - (y0 + y1) / 2 / (h * 256)]
    (OUT / "tidegate_flora.json").write_text(json.dumps({k: [round(float(q), 6) for q in v] for k, v in rects.items()}, indent=1), encoding="utf-8")
    if a.preview:
        g = np.array([.36, .34, .27], F)
        im = atlas[..., :3] * atlas[..., 3:] + g * (1 - atlas[..., 3:])
        cv2.imwrite(a.preview, (im[..., ::-1] * 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90])
    cover = {k: round(float((atlas[y * 256:(y + h) * 256, x * 256:(x + w) * 256, 3] > .35).mean()), 2) for k, (x, y, w, h, _) in CELLS.items()}
    print("TIDEGATE_FLORA_OK", len(CELLS), cover)
    return 0


if __name__ == "__main__":
    sys.exit(main())
