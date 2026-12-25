# -*- coding: utf-8 -*-
"""潮闸镇表面贴图：每种材质两张可平铺图，写到 ArtSource/Tidegate/surface/out/。

  <kind>_a.png   反照率（sRGB）；A = 漆面遮罩：1 吃材质底色，0 是锈、水泥这类露底，不染色（net 的 A 是镂空）
  <kind>_s.png   R/G = 切线空间法线 xy，B = 粗糙度，A = 凹处遮蔽（同时当高度，地表混层用）
  surface.json   每种材质一循环几米、旧贴图一循环几米（构建器据此写 _BaseMap_ST）、平均色

2026-12-24 审查：旧贴图 64–256 px、没有法线和粗糙度，水泥裂纹是噪声等值线（一圈圈闭合，像拼图），这是塑料感的主因。
这里按实物重画：砖一块块不同深浅、瓷砖有缺角和掉砖、瓦有错位和苔、混凝土有模板缝和拉杆孔、滩泥有波痕和蟹洞。
平均色对齐旧贴图（ArtSource/Tidegate/export/tex），整张图的色调不变。

用法：python -X utf8 tools/build_tidegate_surface.py [--only brick,plaster] [--size 1024] [--sheet 预览图.jpg]
"""
import argparse
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parents[1]
OLD = ROOT / "ArtSource/Tidegate/export/tex"
OUT = ROOT / "ArtSource/Tidegate/surface/out"
F = np.float32


# ---------------------------------------------------------------- 工具
def srgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], F) / 255


def to_linear(c):
    c = np.asarray(c, F)
    return np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4).astype(F)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055).astype(F)


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return (t * t * (3 - 2 * t)).astype(F)


def mix(a, b, t):
    t = np.asarray(t, F)
    if t.ndim == 2:
        t = t[..., None]
    return a + (b - a) * t


class Tile:
    """一张可平铺画布：n 像素见方、覆盖 metres 米。x 向右、y 向上（贴图 v 朝上），内部数组第 0 行是 y=0。"""

    def __init__(self, n, metres, seed):
        self.n, self.m, self.seed = n, metres, seed
        k = (np.arange(n, dtype=F) + .5) / n
        self.U, self.V = np.meshgrid(k, k)
        self.X, self.Y = self.U * metres, self.V * metres
        self.count = 0
        self.fx, self.fy = np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(n) * n)

    def rng(self):
        self.count += 1
        return np.random.default_rng(self.seed * 1000 + self.count)

    def band(self, coarse, fine, stretch=(1, 1)):
        """频带噪声，标准差 1；coarse / fine 是最粗、最细的特征尺寸（米），stretch 大的方向被拉长。"""
        low, high = self.m / coarse, min(self.m / fine, self.n * .48)
        f = np.hypot(self.fx * stretch[0], self.fy * stretch[1])
        window = np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2)
        raw = np.fft.ifft2(np.fft.fft2(self.rng().standard_normal((self.n, self.n))) * window).real
        return (raw / raw.std()).astype(F)

    def cloud(self, coarse, fine, gain=.6, stretch=(1, 1)):
        """0–1 的多层云斑，粗的强、细的弱。"""
        total, size, amp = np.zeros((self.n, self.n), F), coarse, 1.
        while size > fine:
            total += amp * self.band(size * 1.5, size * .5, stretch)
            size *= .42
            amp *= gain
        return (.5 + .5 * np.tanh(total / total.std() * .6)).astype(F)

    def warp(self, image, dx, dy):
        """按米偏移采样，四边连续。"""
        s = self.n / self.m
        yy, xx = np.mgrid[0:self.n, 0:self.n].astype(F)
        return nd.map_coordinates(image, [yy + dy * s, xx + dx * s], order=1, mode="grid-wrap").astype(F)

    def points(self, spacing, jitter=.9):
        """抖动网格点（可平铺），单位米。"""
        k = max(2, int(round(self.m / spacing)))
        g = (np.stack(np.meshgrid(np.arange(k), np.arange(k)), -1).reshape(-1, 2) + .5 + (self.rng().random((k * k, 2)) - .5) * jitter) * self.m / k
        return g.astype(F)

    def voronoi(self, pts, dx=0, dy=0, k=2):
        """到最近 k 个点的距离与最近点编号；dx / dy 是取样位置的扰动（米），让边界弯起来。"""
        q = np.stack([(self.X + dx) % self.m, (self.Y + dy) % self.m], -1).reshape(-1, 2)
        d, i = cKDTree(pts % self.m, boxsize=self.m).query(q, k=k, workers=2)
        return d.reshape(self.n, self.n, k).astype(F), i.reshape(self.n, self.n, k)

    def cracks(self, spacing, width, keep=.35, bend=.17):
        """真裂纹：维诺边界弯折后只留一部分，会分叉、会断，不成闭合圈。返回 0–1 的缝。"""
        wob = spacing * bend * .35
        dx, dy = (self.band(spacing * 1.2, spacing * .35) * wob + self.band(spacing * .3, spacing * .1) * wob * .30 for _ in (0, 1))
        d, i = self.voronoi(self.points(spacing), dx, dy)
        gap = d[..., 1] - d[..., 0]
        pair = np.minimum(i[..., 0], i[..., 1]) * 7919 + np.maximum(i[..., 0], i[..., 1]) * 104729
        chance = ((pair * 2654435761) % 4294967296) / 4294967296.
        fade = step(-.2, .7, self.band(spacing * 2.2, spacing * .5))                 # 一条缝不是处处一样宽
        return (step(width * 2.6, width * .7, gap) * (chance < keep) * fade).astype(F)

    def cells(self, cols, rows, shift=.5):
        """错缝砖格：返回 (格内 x 0–1, 格内 y 0–1, 列号, 行号)。"""
        r = np.floor(self.V * rows).astype(int)
        u = self.U * cols + (r % 2) * shift
        c = np.floor(u).astype(int) % cols
        return (u % 1).astype(F), (self.V * rows % 1).astype(F), c, r

    def pick(self, c, r, cols, rows, channels=1):
        """每格一个随机数。"""
        t = self.rng().random((rows, cols, channels), F)
        v = t[r % rows, c % cols]
        return v[..., 0] if channels == 1 else v

    def drips(self, length, width, amount=.5):
        """向下拖的水痕：上头重、往下淡。"""
        thin = self.band(width * 6, width, (1, length / width / 3))
        return step(2.1 - 2.2 * amount, 3.0 - 1.6 * amount, thin + .5 * self.band(1.2, .3, (1, 5)))

    def spots(self, count, r0, r1, soft=.35):
        """随机圆点（可平铺），返回 0–1 的最大覆盖。"""
        rng, out = self.rng(), np.zeros((self.n, self.n), F)
        for _ in range(count):
            r = rng.uniform(r0, r1) * self.n / self.m
            k = int(np.ceil(r * 1.4)) + 1
            yy, xx = np.mgrid[-k:k + 1, -k:k + 1].astype(F)
            a = rng.uniform(0, np.pi)
            e = rng.uniform(.7, 1.)
            d = np.hypot(xx * np.cos(a) + yy * np.sin(a), (yy * np.cos(a) - xx * np.sin(a)) / e) / r
            i, j = rng.integers(0, self.n, 2)
            ys, xs = (j + np.arange(-k, k + 1)) % self.n, (i + np.arange(-k, k + 1)) % self.n
            out[np.ix_(ys, xs)] = np.maximum(out[np.ix_(ys, xs)], np.clip((1 - d) / soft, 0, 1) * rng.uniform(.6, 1))
        return out

    def normal(self, height, metres=1.):
        """高度（米）→ 切线空间法线 xy。metres 放大起伏。"""
        s = self.n / self.m / 2
        gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * s * metres
        gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * s * metres
        inv = 1 / np.sqrt(gx * gx + gy * gy + 1)
        return -gx * inv, -gy * inv

    def cavity(self, height, radius, depth):
        """凹处遮蔽：比周围低 depth 米就压到最暗。"""
        around = nd.gaussian_filter(height, radius * self.n / self.m, mode="wrap")
        return np.clip(1 - np.maximum(around - height, 0) / depth, 0, 1).astype(F)


def grain(t, a, amount):
    """颜色颗粒，乘到底色上。"""
    return a * (1 + amount * (.6 * t.band(.05, .012) + .5 * t.band(.16, .04)))[..., None]


# ---------------------------------------------------------------- 墙面
def plaster(t):
    """旧抹灰：刷痕、发丝裂、掉皮露出水泥，最深处露砖。"""
    base, cement = srgb("#e2d5bb"), srgb("#a79f8f")
    tone, trowel = t.cloud(2.4, .15), t.band(.5, .08, (.6, 1.7))
    peel = t.cloud(1.5, .05, .68) + .10 * (t.cloud(3.5, .8) - .5)
    lost, deep = step(.80, .835, peel), step(.905, .93, peel)
    edge = step(.74, .80, peel) * (1 - lost)                                          # 掉皮边上翘起的一圈
    crack = t.cracks(1.3, .010, .32) * (1 - lost)
    bx, by, bc, br = t.cells(25, 50)
    mortar = np.maximum(step(.10, .03, np.minimum(bx, 1 - bx) * 2), step(.2, .06, np.minimum(by, 1 - by) * 2))
    bricks = mix(srgb("#a8745a") * (.75 + .4 * t.pick(bc, br, 25, 50))[..., None], srgb("#b4a68e"), mortar)
    c = base * (.87 + .2 * tone + .022 * trowel)[..., None]
    c = mix(c, srgb("#cdb994"), .5 * step(.5, .9, t.cloud(2.8, .4)))
    c = mix(c, mix(cement * (.82 + .3 * t.cloud(.6, .03))[..., None], bricks, deep), lost)
    c = mix(c, c * .62, crack * .85)
    c = mix(c, srgb("#f1e7d2"), edge * .55)
    c = mix(c, c * srgb("#b7a587"), .45 * t.drips(1.6, .05, .42) * (1 - lost * .5))
    h = .0016 * trowel + .0009 * t.band(.06, .015) - .006 * lost - .008 * deep * (1 - mortar * .3) + .0022 * edge - .006 * crack
    rough = .88 - .06 * trowel.clip(-1, 1) * .5 + .08 * lost
    return grain(t, c, .03), h, rough, .012, 1 - lost


def tile_white(t):
    """外墙小瓷砖：一块块釉色不同、有缺角、有掉砖露出水泥，砖缝发黑，铁锈水往下淌。"""
    n = 48
    gx, gy = t.U * n % 1, t.V * n % 1
    c, r = np.floor(t.U * n).astype(int) % n, np.floor(t.V * n).astype(int) % n
    rnd = t.pick(c, r, n, n, 4)
    border = np.minimum(np.minimum(gx, 1 - gx), np.minimum(gy, 1 - gy))
    grout = step(.075, .035, border)
    # 掉砖成片：低频噪声取每块砖中心的值
    patch = t.cloud(1.6, .18, .7)
    px = t.n // n
    gone = nd.zoom(patch.reshape(n, t.n // n, n, t.n // n).mean((1, 3)), px, order=0)[:t.n, :t.n] if t.n % n == 0 else patch
    lost = (gone + .12 * (rnd[..., 0] - .5) > .80).astype(F) * (1 - grout * 0)
    chip = step(.5, .8, rnd[..., 1] + .25 * t.band(.08, .02)) * step(.22, .1, border) * (rnd[..., 2] > .82) * (1 - lost)
    glaze = mix(srgb("#e9e4d8"), srgb("#cfc6b2"), rnd[..., 3] ** 2 * .8) * (.93 + .1 * rnd[..., 0])[..., None]
    glaze = mix(glaze, srgb("#c9b48d"), .55 * (rnd[..., 1] > .965))
    dirt = t.cloud(2.2, .1)
    c3 = mix(glaze, srgb("#8b8374") * (.8 + .3 * t.cloud(.4, .03))[..., None], grout)
    c3 = mix(c3, srgb("#988f7f") * (.75 + .4 * t.cloud(.5, .03))[..., None], np.maximum(lost, chip * .9))
    rust = t.drips(2.2, .045, .33)
    c3 = mix(c3, c3 * srgb("#d3a57b"), rust * .8 * (1 - lost * .6))
    c3 = c3 * (1.02 - .16 * step(.45, .9, dirt))[..., None]
    tilt = ((rnd[..., 2] - .5) * (gx - .5) + (rnd[..., 3] - .5) * (gy - .5)) * .0026
    h = np.where(grout > .5, -.0035, 0) + tilt * (1 - grout) + .0008 * step(0, .16, border) - .009 * lost - .004 * chip
    rough = .30 + .16 * rnd[..., 0] + .5 * grout + .5 * np.maximum(lost, chip) + .2 * step(.5, .9, dirt)
    return grain(t, c3, .012), h.astype(F), rough, .008, 1 - np.maximum(lost, grout * .6)


def brick_wall(t, pale, colours, mortar_colour, burnt, seed_white=.0):
    cols, rows = 24, 48
    warp = .0035 * t.band(.5, .08)
    u, v = (t.U + warp / t.m) * cols, (t.V + .0025 * t.band(.5, .08) / t.m) * rows
    r = np.floor(v).astype(int)
    u = u + (r % 2) * .5
    c = np.floor(u).astype(int) % cols
    bx, by = (u % 1).astype(F), (v % 1).astype(F)
    rnd = t.pick(c, r % rows, cols, rows, 5)
    ex, ey = np.minimum(bx, 1 - bx) * .20, np.minimum(by, 1 - by) * .10                # 到砖边的米数
    edge = np.minimum(ex, ey) + .0022 * t.band(.05, .012)
    mortar = step(.0075, .0035, edge)
    round_ = step(.0035, .016, edge)
    base = np.zeros((t.n, t.n, 3), F)
    lvl = rnd[..., 0]
    for k, text in enumerate(colours):
        lo = k / len(colours)
        base = np.where(((lvl >= lo) & (lvl < lo + 1 / len(colours)))[..., None], srgb(text), base)
    base = base * (.82 + .3 * rnd[..., 1])[..., None]
    base = mix(base, srgb(burnt), .7 * (rnd[..., 2] > .93))
    base = base * (.92 + .14 * t.cloud(.22, .02))[..., None]
    chip = step(.72, .8, t.cloud(.16, .02) * .6 + .4 * rnd[..., 3]) * (1 - mortar)
    spall = (rnd[..., 4] > .965).astype(F) * step(.4, .6, t.cloud(.2, .03))             # 酥掉的砖面
    c3 = mix(base, base * .72, np.maximum(chip * .6, spall * .8))
    m = srgb(mortar_colour) * (.8 + .32 * t.cloud(.18, .02))[..., None]
    c3 = mix(c3, m, mortar)
    salt = step(.62, .95, t.cloud(1.6, .12)) * (.5 + .5 * t.cloud(.25, .03))
    c3 = mix(c3, srgb("#e9e1cf"), .42 * salt * (.7 + .3 * mortar))
    soot = step(.55, .95, t.cloud(2.4, .3))
    c3 = c3 * (1 - .2 * soot)[..., None]
    c3 = mix(c3, c3 * srgb("#b49f7c"), .4 * t.drips(1.4, .06, .35))
    h = .006 * round_ - .003 * mortar + .0022 * (rnd[..., 1] - .5) * (1 - mortar) + .0010 * t.band(.03, .01) - .004 * chip - .006 * spall
    rough = .84 + .1 * mortar - .06 * (rnd[..., 2] > .93)
    return grain(t, c3, .03), h.astype(F), rough, .009


def brick(t):
    return brick_wall(t, True, ["#dec9a0", "#d3ba8c", "#e4d3b0", "#cdb084", "#dabf95"], "#b9ab92", "#a88a66")


def brick_red(t):
    return brick_wall(t, False, ["#a8664a", "#9a5840", "#b4735a", "#8f5140", "#b0694a"], "#b3a48c", "#5e3d35")


def wood(t, colours, grey, gap_dark, moss=0.):
    """宽 25 cm 的板：纹理顺着板走、木节让纹理绕开、端头错开有钉、边上磨白。"""
    boards = 16
    r = np.floor(t.V * boards).astype(int) % boards
    y = (t.V * boards) % 1
    rng = t.rng()
    offs, tint, tilt = rng.random(boards, F), rng.random((boards, 4), F), rng.uniform(-1, 1, boards).astype(F)
    seg = 2                                                                             # 每条 4 m 里两块板，端头错开
    u = (t.U + offs[r]) * seg
    s = (np.floor(u).astype(int) % seg) + r * seg
    a = u % 1
    rnd = t.rng().random((boards * seg, 5), F)[s]
    ey, ex = np.minimum(y, 1 - y) * .25, np.minimum(a, 1 - a) * t.m / seg
    edge = np.minimum(ey, ex) + .0014 * t.band(.05, .015, (4, 1))
    gap = step(.0075, .003, edge)
    knots = np.zeros((t.n, t.n), F)
    swirl = np.zeros((t.n, t.n), F)
    kr = t.rng()
    for _ in range(26):                                                                  # 木节
        cx, cy, rad = kr.uniform(0, t.m), (kr.integers(0, boards) + kr.uniform(.3, .7)) * t.m / boards, kr.uniform(.012, .03)
        dx = (t.X - cx + t.m / 2) % t.m - t.m / 2
        dy = (t.Y - cy + t.m / 2) % t.m - t.m / 2
        d = np.hypot(dx * .55, dy)
        knots = np.maximum(knots, step(rad, rad * .5, d))
        swirl += np.exp(-(d / (rad * 2.4)) ** 2) * np.sign(dy) * rad * 1.5
    line = t.Y + swirl + .010 * t.band(.30, .08, (7, 1)) + rnd[..., 0] * 3
    rings = .5 + .5 * np.sin(line * 2 * np.pi / .034 + 1.6 * t.band(.25, .06, (9, 1)))
    fibre = t.band(.03, .008, (16, 1))
    split = step(1.75, 2.35, t.band(.05, .012, (22, 1)) + .35 * (rnd[..., 1] - .5))
    base = np.zeros((t.n, t.n, 3), F)
    for k, text in enumerate(colours):
        base = np.where((np.floor(rnd[..., 2] * len(colours)).astype(int) == k)[..., None], srgb(text), base)
    c = base * (.80 + .34 * rnd[..., 3])[..., None] * (.84 + .17 * rings + .075 * fibre)[..., None]
    c = mix(c, srgb(grey) * (.8 + .3 * rings)[..., None], step(.35, .95, t.cloud(1.1, .06) * .7 + .4 * rnd[..., 4]) * .75)
    c = mix(c, c * srgb("#5a4030") * 1.5, knots * .8)
    c = mix(c, c * 1.22, step(.012, .0075, edge) * (1 - gap) * .8)                      # 板边磨白
    c = mix(c, c * .42, split)
    nails = np.zeros((t.n, t.n), F)
    for off in (.05, .20):
        nails = np.maximum(nails, step(.0065, .004, np.hypot(ex - .035, y * .25 - off)))
    c = mix(c, srgb("#4a3a2f"), nails)
    c = mix(c, srgb("#7c4c30"), .5 * nd.gaussian_filter(nails, 5, mode="wrap") / .18 * (1 - nails))
    if moss:
        c = mix(c, srgb("#5f6b3c") * (.8 + .4 * t.cloud(.2, .02))[..., None], moss * step(.6, .9, t.cloud(1.3, .05)) * (.5 + .5 * step(.03, .0, ey)))
    c = mix(c, srgb(gap_dark), gap)
    h = .0010 * rings + .0006 * fibre + tilt[r] * (y - .5) * .006 - .010 * gap - .005 * split + .003 * step(0, .02, edge) - .0015 * nails
    rough = .80 + .1 * step(.3, .9, rnd[..., 4]) - .1 * nails
    return grain(t, c, .02), h.astype(F), rough, .012


def planks(t):
    return wood(t, ["#b2946f", "#a3855f", "#bca17d", "#977a59"], "#a69a8a", "#2f2118")


def wood_old(t):
    return wood(t, ["#8a6d50", "#7a5a3e", "#94785a", "#83705a"], "#92897a", "#241a13", .55)


# ---------------------------------------------------------------- 屋面与金属
def tiles_roof(t, colours, moss_colour, pale):
    """筒瓦：20 cm 一垄、25 cm 一搭。每片深浅不同，偶尔滑下来半寸、缺一角；搭缝里长苔、积泥。"""
    cols, rows = 20, 16
    c = np.floor(t.U * cols).astype(int) % cols
    rng = t.rng()
    slip = (rng.random((rows * 4, cols), F) - .5) * .10 + (rng.random((rows * 4, cols)) > .95) * rng.uniform(.15, .3, (rows * 4, cols))
    v = t.V * rows
    r0 = np.floor(v).astype(int) % rows
    v = v + slip[r0, c]                                                                  # 每片上下错一点
    r = np.floor(v).astype(int) % rows
    x, y = (t.U * cols) % 1, (v % 1).astype(F)                                           # y 0 = 瓦的下沿（搭在外面的一头）
    rnd = t.pick(c, r, cols, rows, 5)
    arch = np.sin(np.clip((x - .5) / .74 + .5, 0, 1) * np.pi)                             # 筒瓦 + 两侧沟
    crown = np.sqrt(np.clip(arch, 0, 1))
    gutter = step(.30, .05, crown)
    lip = step(.10, .02, y)
    broken = (rnd[..., 0] > .975) & (y < .16 + .05 * t.band(.12, .05)) & (x > .40)
    base = np.zeros((t.n, t.n, 3), F)
    for k, text in enumerate(colours):
        base = np.where((np.floor(rnd[..., 1] * len(colours)).astype(int) == k)[..., None], srgb(text), base)
    tone = (.80 + .34 * rnd[..., 2]) * (.90 + .16 * t.cloud(.3, .02))
    c3 = base * tone[..., None]
    c3 = mix(c3, srgb(pale), .35 * step(.55, .95, t.cloud(1.6, .08)) * crown)               # 风化发白
    under = step(1.0, .72, 1 - y)                                                         # 被上一片压住的一头：阴影与泥
    c3 = c3 * (1 - .52 * step(.82, 1.0, y) - .38 * gutter)[..., None]
    c3 = mix(c3, c3 * 1.18, lip * crown * .7)
    moss = step(.58, .90, t.cloud(1.5, .05, .7) + .16 * gutter + .12 * step(.75, 1, y))
    c3 = mix(c3, srgb(moss_colour) * (.7 + .5 * t.cloud(.12, .015))[..., None], moss * .62)
    leaf = t.spots(90, .012, .03, .5) * (gutter > .4)
    c3 = mix(c3, srgb("#8a6a3c"), leaf * .9)
    c3 = np.where(broken[..., None], c3 * .35, c3)
    h = .042 * crown + .016 * (1 - y) - .012 * broken + .004 * moss * t.cloud(.08, .015) + .0008 * t.band(.03, .01) + .004 * leaf + .004 * (rnd[..., 3] - .5)
    rough = .74 + .2 * moss + .1 * (rnd[..., 2] - .5)
    return grain(t, c3, .03), h.astype(F), rough, .030


def roof_tile(t):
    return tiles_roof(t, ["#a2704b", "#93623f", "#ab7b55", "#8a5a3c", "#a86f50"], "#6a7440", "#c4a586")


def roof_grey(t):
    return tiles_roof(t, ["#5f5c56", "#54524e", "#6b675f", "#4d4c4a", "#66605a"], "#67703f", "#938f86")


def corrugated(t):
    """波纹板：14 cm 一道楞，1 m 一张、2 m 一搭，搭边和钉眼先锈，锈水往下淌，个别板换过。"""
    ribs, sheets, laps = 28, 4, 2
    wave = .5 + .5 * np.cos(t.U * 2 * np.pi * ribs)
    s = np.floor(t.U * sheets).astype(int) % sheets
    side = (t.U * sheets) % 1 * t.m / sheets
    rng = t.rng()
    lift = rng.random(sheets, F)[s]
    v = (t.V * laps + lift * .5) % 1 * t.m / laps                                         # 离下搭边的米数
    row = np.floor(t.V * laps + lift * .5).astype(int) % laps
    rnd = t.rng().random((sheets * laps, 4), F)[s + row * sheets]
    over = np.minimum(v, t.m / laps - v)
    seam = step(.030, .012, side) + step(.03, .010, over) * .9
    screw_x = np.abs(((t.U * ribs / 2) % 1) - .5) * 2 * t.m / ribs
    screw_y = np.abs(((v / .5) % 1) - .5) * .5
    screw = step(.011, .007, np.hypot(screw_x, screw_y))
    halo = nd.gaussian_filter(screw, (9, 3), mode="wrap") * 9
    drip = nd.uniform_filter1d(np.roll(screw, -34, 0), 70, axis=0, mode="wrap") * 5
    area = t.cloud(1.4, .04, .72) - .10 * (rnd[..., 0] < .55)
    rust = np.clip(step(.66, .84, area + .16 * np.clip(seam, 0, 1) + .10 * (rnd[..., 0] - .5) + .05 * wave) + .5 * np.clip(halo, 0, 1) + .35 * np.clip(drip, 0, 1) + .45 * t.drips(1.8, .05, .30), 0, 1)
    c = srgb("#cdcdc8") * (.80 + .2 * wave)[..., None] * (.9 + .16 * rnd[..., 1])[..., None]
    c = mix(c, srgb("#a9b0ae") * 1.0, .5 * (rnd[..., 2] > .8))
    c = c * (.92 + .12 * t.cloud(.8, .05))[..., None]
    deep = mix(srgb("#7c4c30"), srgb("#a3673a"), t.cloud(.25, .02))
    c = mix(c, deep * (.75 + .4 * t.cloud(.1, .012))[..., None], rust * .92)
    c = mix(c, c * .55, np.clip(seam, 0, 1) * .55)
    c = mix(c, srgb("#6d6a62"), screw * .7)
    dent = t.band(.6, .15)
    h = .018 * wave + .005 * step(.03, .012, over) + .003 * step(.03, .012, side) + .004 * screw + .0022 * dent * (rnd[..., 3] > .5) + .0008 * rust * t.band(.03, .01)
    rough = .42 + .48 * rust + .06 * t.cloud(.4, .05)
    return grain(t, c, .015), h.astype(F), rough, .016, 1 - np.clip(rust * 1.15, 0, 1)


def metal(t):
    """刷过漆的钢：漆面橘皮、磕掉的漆露出底锈、横竖划痕。色相由材质底色乘上去，这里只画深浅。"""
    chip = step(.875, .905, t.cloud(.34, .02, .80) + .30 * (t.cloud(1.8, .3) - .60) + .03 * t.band(.05, .015))
    worn = step(.62, .95, t.cloud(1.3, .08))
    scratch = np.maximum(step(2.5, 3.4, t.band(.020, .006, (26, 1))), step(2.8, 3.6, t.band(.020, .006, (1, 26))))
    c = srgb("#c8c8c4") * (.88 + .16 * t.cloud(1.6, .1) + .015 * t.band(.05, .015))[..., None]
    c = mix(c, c * .86, worn * .6)
    c = mix(c, srgb("#e2dfd6"), scratch * .5)
    rust = mix(srgb("#7c4c30"), srgb("#96603a"), t.cloud(.2, .02))
    halo = nd.gaussian_filter(chip, 4, mode="wrap") * (1 - chip)
    c = mix(c, c * srgb("#c89a72"), np.clip(halo * 1.8, 0, 1) * .8)
    c = mix(c, rust, chip)
    c = mix(c, c * srgb("#b98e6a"), .5 * t.drips(1.2, .04, .25))
    h = .0002 * t.band(.06, .02) - .0016 * chip - .0006 * scratch + .0005 * t.band(.5, .15)
    rough = .40 + .42 * chip + .16 * worn - .1 * scratch
    return grain(t, c, .008), h.astype(F), rough, .004, 1 - np.clip(chip * 1.2, 0, 1)


def rust(t):
    """锈透的钢板：底子是发暗的旧防锈漆，大块平静；新锈成片起壳，壳边断断续续发亮，里头又掉一层，往下淌锈水。
    早先是一层均匀的碎斑，没有大小主次，拉远了像地毯。"""
    px = t.n / t.m
    tone = t.cloud(1.2, .10, .62)
    c = mix(srgb("#54392d"), srgb("#7a5039"), tone)
    c = mix(c, srgb("#6d6055"), .50 * step(.55, .88, t.cloud(.8, .06)))                          # 磨花的旧漆，发灰
    area = t.cloud(.75, .016, .70)
    shell, inner = step(.585, .655, area), step(.745, .815, area)
    ragged = step(-.2, 1.0, t.band(.16, .04))                                                    # 壳边不是处处都翘
    lip = np.clip((shell - nd.gaussian_filter(shell, .012 * px, mode="wrap")) * 1.9, 0, 1) * ragged
    halo = np.clip(nd.gaussian_filter(shell, .050 * px, mode="wrap") * 1.35 * (1 - shell), 0, 1)  # 壳外一圈锈粉
    comb = step(.7, 2.0, t.band(.11, .022, (1, 9))) * (.45 + .55 * step(-.4, .9, t.band(.5, .15)))  # 锈水一缕一缕，长短不一
    run = np.clip(nd.uniform_filter1d(np.roll(shell * comb, -int(.10 * px), 0), int(.22 * px), axis=0, mode="wrap") * 2.4, 0, 1)
    run = nd.gaussian_filter1d(run, .006 * px, axis=1, mode="wrap") * (1 - shell)
    pit = step(1.6, 2.6, t.band(.024, .009)) * step(.42, .72, t.cloud(.5, .05))
    fresh = mix(srgb("#75482f"), srgb("#96613e"), t.cloud(.20, .010, .72))
    c = mix(c, srgb("#83563a"), halo * .55)
    c = mix(c, srgb("#8a5133"), run * .55)
    c = mix(c, fresh, shell * .86)
    c = mix(c, srgb("#48322a"), inner * .66)
    c = mix(c, srgb("#ad7a50"), lip * .50)
    c = mix(c, srgb("#3a2820"), pit * .45)
    h = .0020 * shell - .0014 * inner + .0006 * lip - .0008 * pit + .0005 * t.band(.05, .010) * (.3 + .7 * shell)
    return grain(t, c, .035), h.astype(F), .72 + .16 * np.maximum(shell, halo) + .05 * t.cloud(.3, .04), .006


# ---------------------------------------------------------------- 混凝土、路面
def concrete(t):
    """浇筑混凝土：1.5 m 一块的模板缝、拉杆孔、气孔、流水痕，裂缝只留几条短的。"""
    mx, my = (t.X / 1.5) % 1 * 1.5, (t.Y / 1.0) % 1 * 1.0
    seam = np.maximum(step(.011, .004, np.minimum(mx, 1.5 - mx) + .002 * t.band(.3, .05)), step(.011, .004, np.minimum(my, 1 - my) + .002 * t.band(.3, .05)))
    panel = t.pick(np.floor(t.X / 1.5).astype(int), np.floor(t.Y).astype(int), 4, 6)
    boards = .5 + .5 * np.sin(t.Y * 2 * np.pi / .125 + 1.5 * t.band(2, .5, (.3, 1)))
    hx, hy = np.abs(mx - .75) - .40, my - .5
    hole = step(.022, .015, np.hypot(hx, hy))
    drip = nd.uniform_filter1d(np.roll(hole, -46, 0), 92, axis=0, mode="wrap") * 3.2 * step(.3, .7, t.band(.05, .015, (1, .1)) * .5 + .5)
    pits = np.maximum(t.spots(1300, .004, .012, .5), t.spots(110, .012, .03, .6))
    crack = t.cracks(1.9, .009, .22)
    c = srgb("#9a968c") * (.86 + .14 * t.cloud(2.2, .08) + .10 * (panel - .5) + .018 * boards)[..., None]
    c = mix(c, srgb("#b7b1a4"), .4 * step(.6, .95, t.cloud(1.1, .05)))
    c = mix(c, c * .80, .6 * step(.58, .95, t.cloud(2.8, .2)))
    c = mix(c, c * srgb("#a9947a") * 1.05, .55 * t.drips(2.4, .07, .42))
    c = mix(c, c * srgb("#c08d62"), np.clip(drip, 0, 1) * .75)
    c = mix(c, c * .60, np.maximum(np.maximum(seam * .55, pits * .7), crack * .8))
    c = mix(c, c * .38, hole)
    h = -.003 * seam - .004 * pits - .014 * hole - .005 * crack + .0010 * boards + .0008 * t.band(.05, .012) + .003 * (panel - .5)
    return grain(t, c, .03), h.astype(F), .88 + .06 * pits - .05 * t.cloud(2, .3), .008


def cast(t):
    """预制混凝土（排水管、检查井）：没有模板缝。细麻坑、水泥皮剥掉露石子、发丝裂、顺着管身往下淌的水渍和锈水。"""
    pits = np.maximum(t.spots(1700, .004, .011, .5), t.spots(150, .012, .028, .6))
    bare = step(.77, .86, t.cloud(1.5, .05, .62))
    stone = t.spots(5200, .009, .022, .5)
    crack = t.cracks(2.6, .009, .24)
    skin = t.band(.7, .12, (3.5, 1))                                                    # 离心浇出来的浅条纹，顺着管子走
    c = srgb("#9b968b") * (.86 + .16 * t.cloud(2.4, .08) + .020 * skin)[..., None]
    c = mix(c, srgb("#b9b3a6"), .38 * step(.55, .95, t.cloud(1.2, .05)))
    c = mix(c, c * .72, .75 * step(.50, .95, t.cloud(3.0, .2)))
    c = mix(c, srgb("#80786a") * (.78 + .50 * stone)[..., None], bare * .50)
    c = mix(c, c * srgb("#a08c74") * 1.05, .42 * t.drips(2.2, .10, .42))
    c = mix(c, c * srgb("#c08456"), .34 * t.drips(1.3, .05, .12))
    c = mix(c, c * .60, np.maximum(pits * .7, crack * .8))
    h = -.004 * pits - .0035 * bare + .003 * bare * stone - .005 * crack + .0012 * skin + .0007 * t.band(.05, .012)
    return grain(t, c, .03), h.astype(F), .87 + .06 * pits + .04 * bare, .008


def slab(t):
    """码头和水厂的浇筑地坪：3 m 一块、缝里灌沥青、长草，角上断裂。补丁、油渍、轮胎印在全场地面图里。"""
    cell = 3.
    x, y = t.X % cell, t.Y % cell
    i, j = np.floor(t.X / cell).astype(int), np.floor(t.Y / cell).astype(int)
    n = int(t.m / cell)
    rnd = t.pick(i, j, n, n, 4)
    away = np.minimum(np.minimum(x, cell - x), np.minimum(y, cell - y)) + .006 * t.band(.5, .06)
    joint = step(.022, .013, away)
    lip = step(.075, .022, away) * (1 - joint)
    crack = np.maximum(t.cracks(1.7, .013, .30), t.cracks(.42, .008, .5) * step(.72, .8, t.cloud(1.6, .2)))
    stone = t.spots(2600, .006, .016, .4)
    c = srgb("#9a968c") * (.84 + .14 * t.cloud(2.4, .06) + .16 * (rnd[..., 0] - .5))[..., None]
    c = mix(c, srgb("#b9b2a3") * 1., .35 * stone * step(.4, .8, t.cloud(1.2, .1)))
    c = mix(c, c * .78, .7 * step(.6, .95, t.cloud(1.8, .08)))
    c = mix(c, c * 1.08, lip * .6)
    c = mix(c, c * .50, crack * .85)
    c = mix(c, srgb("#3f3c36") * (.8 + .4 * t.cloud(.2, .02))[..., None], joint)
    weed = joint * step(.55, .8, t.cloud(.7, .04))
    c = mix(c, srgb("#6c7a42"), weed * .8)
    h = -.010 * joint + .003 * lip * 0 - .006 * crack + .0016 * stone + .0009 * t.band(.05, .012) + .006 * (rnd[..., 1] - .5) + .006 * weed \
        + ((x / cell - .5) * (rnd[..., 2] - .5) + (y / cell - .5) * (rnd[..., 3] - .5)) * .02
    rough = .86 + .05 * joint
    return grain(t, c, .035), h.astype(F), rough, .009


def asphalt(t):
    """老沥青：骨料颗粒、几条灌过缝的长裂、局部龟裂。补丁和油渍在全场地面图里，不进平铺图。"""
    grit = t.band(.035, .012)
    stones = t.spots(5200, .008, .022, .5)
    zone = step(.70, .82, t.cloud(2.8, .25))
    alli = t.cracks(.32, .010, .85, .5) * zone
    long_ = t.cracks(3.6, .016, .5, .5)
    sealed = nd.gaussian_filter(t.cracks(4.6, .035, .35, .6), 1.6, mode="wrap")
    c = srgb("#4b4a47") * (.92 + .14 * t.cloud(3.2, .1) + .055 * grit)[..., None]
    c = mix(c, srgb("#6f6b63"), stones * .55)
    c = mix(c, srgb("#625e56"), .45 * step(.5, .95, t.cloud(3.5, .3)))                      # 晒白
    c = mix(c, srgb("#262523"), np.clip(sealed * .95, 0, 1))
    c = mix(c, srgb("#2b2926"), np.maximum(alli, long_) * .85)
    dust = step(.62, .95, t.cloud(2.0, .12))
    c = mix(c, srgb("#857a66"), dust * .28)
    h = .0018 * stones + .0009 * grit - .007 * np.maximum(alli, long_) + .003 * sealed + .002 * t.band(1.2, .3)
    rough = .90 - .38 * np.clip(sealed, 0, 1) + .04 * dust
    return grain(t, c, .03), h.astype(F), rough, .006


def paving(t):
    """石板路：50×25 cm 错缝，块块高低不同，断裂、缝里长草和苔。"""
    cols, rows = 8, 16
    warp = .006 * t.band(.6, .1)
    u, v = (t.U + warp / t.m) * cols, (t.V + .005 * t.band(.6, .1) / t.m) * rows
    r = np.floor(v).astype(int) % rows
    u = u + (r % 2) * .5
    c = np.floor(u).astype(int) % cols
    x, y = (u % 1).astype(F), (v % 1).astype(F)
    rnd = t.pick(c, r, cols, rows, 6)
    edge = np.minimum(np.minimum(x, 1 - x) * .5, np.minimum(y, 1 - y) * .25) + .004 * t.band(.07, .015)
    joint = step(.013, .006, edge)
    bevel = step(.006, .026, edge)
    lineat = x * np.cos(rnd[..., 4] * 3) + y * np.sin(rnd[..., 4] * 3) + .05 * t.band(.2, .03)
    snap = step(.022, .008, np.abs(lineat - .55)) * (rnd[..., 3] > .80)
    base = mix(srgb("#a98a6f"), srgb("#8f7a66"), rnd[..., 0])
    base = mix(base, srgb("#b9a084"), .6 * (rnd[..., 1] > .8))
    c3 = base * (.84 + .28 * rnd[..., 2])[..., None] * (.9 + .16 * t.cloud(.25, .015))[..., None]
    wear = step(.45, .9, t.cloud(1.4, .1))
    c3 = mix(c3, c3 * 1.14, wear * bevel * .7)
    c3 = mix(c3, c3 * .48, snap)
    soil = srgb("#5d4b38") * (.8 + .4 * t.cloud(.15, .015))[..., None]
    green = step(.46, .74, t.cloud(1.2, .04))
    soil = mix(soil, srgb("#66733c") * (.75 + .5 * t.cloud(.08, .012))[..., None], green)
    c3 = mix(c3, soil, joint)
    fringe = step(.03, .010, edge) * (1 - joint) * green
    c3 = mix(c3, srgb("#6f7a45"), fringe * .55)
    c3 = mix(c3, c3 * srgb("#b7a68a"), .4 * step(.6, .95, t.cloud(.9, .05)))
    pits = t.spots(800, .004, .011, .5)
    c3 = mix(c3, c3 * .7, pits * .6 * (1 - joint))
    h = .008 * bevel + .007 * (rnd[..., 5] - .5) - .006 * joint + .006 * joint * green * t.cloud(.06, .012) - .006 * snap - .002 * pits + .0010 * t.band(.04, .012) \
        + ((x - .5) * (rnd[..., 1] - .5) + (y - .5) * (rnd[..., 3] - .5)) * .010
    rough = .80 + .14 * joint - .16 * wear * bevel
    return grain(t, c3, .03), h.astype(F), rough, .011


def dirt(t):
    """踩实的干土：碎石子、细裂、车辙间的浅坑、零星枯草屑。镇区空地、墙根、小路用。"""
    c = mix(srgb("#6f6454"), srgb("#82775f"), t.cloud(1.1, .03))
    c = mix(c, srgb("#5a5145"), .6 * step(.55, .9, t.cloud(.6, .02)))
    c = mix(c, srgb("#928870"), .5 * step(.6, .95, t.cloud(1.9, .1)))
    small, big = t.spots(2600, .006, .016, .5), t.spots(260, .018, .045, .45)
    stone = mix(srgb("#8d8578"), srgb("#6c655b"), t.cloud(.12, .02))
    c = mix(c, stone, np.clip(small * .8, 0, 1))
    c = mix(c, stone * 1.08, np.clip(big * 1.1, 0, 1))
    split = t.cracks(.35, .004, .30) * step(.5, .8, t.cloud(1.6, .1))
    c = mix(c, c * .5, split)
    straw = step(2.5, 3.2, t.band(.05, .01, (7, 1))) + step(2.6, 3.3, t.band(.05, .01, (1, 7)))
    c = mix(c, srgb("#b39c62"), np.clip(straw, 0, 1) * .8 * step(.45, .8, t.cloud(1.2, .1)))
    h = .010 * t.cloud(1.2, .2) + .004 * t.cloud(.25, .03) + .006 * small + .014 * big - .004 * split + .001 * t.band(.03, .01)
    return grain(t, c, .05), h.astype(F), .94 - .1 * big, .012


def sidewalk(t):
    """人行道砖：30 厘米方砖，灰里带点粉，松动、缺角、缝里长草；隔几块有一块后补的新砖。"""
    n = 16
    u, v = t.U * n + .012 * t.band(.8, .2), t.V * n + .012 * t.band(.8, .2)
    c0, r0 = np.floor(u).astype(int) % n, np.floor(v).astype(int) % n
    x, y = (u % 1).astype(F), (v % 1).astype(F)
    rnd = t.pick(c0, r0, n, n, 6)
    edge = np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)) * .30 + .0016 * t.band(.05, .015)
    joint, bevel = step(.0085, .0035, edge), step(.004, .018, edge)
    base = mix(srgb("#8f8a82"), srgb("#a39a8d"), rnd[..., 0])
    base = mix(base, srgb("#9b8274"), .55 * (((c0 + r0) % 4) == 0))
    base = mix(base, srgb("#b9b3a6"), .7 * (rnd[..., 1] > .93))
    c = base * (.84 + .26 * rnd[..., 2])[..., None] * (.90 + .16 * t.cloud(.22, .012))[..., None]
    corner = np.hypot(np.where(rnd[..., 3] > .5, x, 1 - x), np.where(rnd[..., 4] > .5, y, 1 - y))
    lost = (rnd[..., 5] > .90) & (corner < .34 + .10 * t.band(.08, .03))
    soil = srgb("#5c4d3b") * (.8 + .4 * t.cloud(.12, .015))[..., None]
    green = step(.48, .78, t.cloud(1.3, .04))
    soil = mix(soil, srgb("#66723d") * (.75 + .5 * t.cloud(.08, .012))[..., None], green)
    c = np.where((lost)[..., None], soil, c)
    c = mix(c, soil, joint)
    c = mix(c, srgb("#6d7745"), step(.022, .008, edge) * (1 - joint) * green * .45)
    c = mix(c, c * .72, .5 * step(.62, .95, t.cloud(1.0, .05)))
    gum = t.spots(60, .012, .024, .4)
    c = mix(c, c * .55, gum * .7 * (1 - joint))
    h = .005 * bevel + .006 * (rnd[..., 3] - .5) - .004 * joint - .008 * lost + ((x - .5) * (rnd[..., 1] - .5) + (y - .5) * (rnd[..., 5] - .5)) * .012 + .0008 * t.band(.03, .01)
    return grain(t, c, .03), h.astype(F), .84 + .1 * joint - .08 * step(.5, .9, t.cloud(1.4, .1)), .009


def felt(t):
    """油毡屋面：一米一卷、搭边烫焊，鼓包、补丁、积水干掉留下的圈，角落长苔。"""
    n = 6
    wob = .02 * t.band(1.2, .3)
    v = (t.V + wob / t.m) * n
    r = np.floor(v).astype(int) % n
    y = (v % 1).astype(F)
    rng = t.rng()
    ends = rng.random((n, 1), F)[r, 0]
    x = ((t.U + ends) * 1.0) % 1
    lap = step(.075, .055, y) + step(.012, .008, np.minimum(x, 1 - x))
    tone = rng.random((n, 1), F)[r, 0]
    c = mix(srgb("#55504b"), srgb("#6a635b"), t.cloud(1.4, .03)) * (.86 + .26 * tone)[..., None]
    c = mix(c, srgb("#8b8376"), .45 * step(.55, .92, t.cloud(2.2, .06)))
    seam = step(.012, .003, np.abs(y - .066)) + step(.004, .001, np.abs(np.minimum(x, 1 - x) - .010))
    c = mix(c, srgb("#2f2b29"), np.clip(seam, 0, 1) * .85)
    pool = t.cloud(2.6, .3)
    ring = step(.030, .008, np.abs(pool - .64)) + step(.022, .006, np.abs(pool - .72))
    c = mix(c, c * .74, step(.62, .70, pool) * .6)
    c = mix(c, srgb("#a0957f"), np.clip(ring, 0, 1) * .28)
    blister = t.spots(26, .08, .20, .9)
    split = t.cracks(1.1, .004, .20)
    c = mix(c, c * .45, split)
    moss = step(.66, .92, t.cloud(1.1, .03, .7) + .10 * lap)
    c = mix(c, srgb("#6b7341") * (.7 + .5 * t.cloud(.1, .012))[..., None], moss * .8)
    grit = t.band(.022, .008)
    h = .004 * lap + .010 * blister ** 2 - .003 * split + .004 * moss * t.cloud(.08, .015) + .0008 * grit
    return grain(t, c * (1 + .05 * grit)[..., None], .04), h.astype(F), .90 - .30 * step(.66, .74, pool), .008


# ---------------------------------------------------------------- 自然地表
def strokes(t, count, length, width, lean, palette, seed_noise, jitter=.35):
    """一层层压上去的草叶 / 碎屑短线（可平铺）。返回 (颜色, 高度)。"""
    from numba import njit

    @njit(cache=False)
    def draw(img, hgt, px, py, ang, ln, wd, col, lev, n):
        for q in range(px.shape[0]):
            steps = int(ln[q]) + 1
            ca, sa = np.cos(ang[q]), np.sin(ang[q])
            for s in range(steps):
                f = s / steps
                w = wd[q] * (1 - f * .85)
                bend = f * f * ln[q] * .22 * (1 if q % 2 else -1)
                x0 = px[q] + ca * s - sa * bend
                y0 = py[q] + sa * s + ca * bend
                k = int(np.ceil(w))
                for oy in range(-k, k + 1):
                    for ox in range(-k, k + 1):
                        if ox * ox + oy * oy > w * w + .3:
                            continue
                        i, j = int(x0 + ox) % n, int(y0 + oy) % n
                        z = lev[q] * (.45 + .55 * f)
                        if z > hgt[j, i]:
                            hgt[j, i] = z
                            g = .62 + .5 * f
                            img[j, i, 0], img[j, i, 1], img[j, i, 2] = col[q, 0] * g, col[q, 1] * g, col[q, 2] * g

    rng = t.rng()
    s = t.n / t.m
    img, hgt = np.zeros((t.n, t.n, 3), F), np.zeros((t.n, t.n), F)
    px, py = rng.random(count).astype(F) * t.n, rng.random(count).astype(F) * t.n
    field = seed_noise[(py.astype(int)) % t.n, (px.astype(int)) % t.n]
    ang = (lean + rng.normal(0, 1.1, count) + field * 1.5).astype(F)
    ln, wd = (rng.uniform(.6, 1.25, count) * length * s).astype(F), (rng.uniform(.7, 1.2, count) * width * s).astype(F)
    pal = np.stack([srgb(p) for p in palette])
    col = pal[rng.integers(0, len(palette), count)] * (1 + rng.uniform(-jitter, jitter, (count, 1)) * .5).astype(F)
    lev = rng.random(count).astype(F) * .9 + .1
    draw(img, hgt, px, py, ang, ln, wd, col.astype(F), lev, t.n)
    return img, hgt


def grass(t):
    """草皮：先铺土，再一层层压草叶；成簇、发黄、露土。"""
    clump = t.cloud(1.8, .12)
    soil = mix(srgb("#7a6547"), srgb("#5f5138"), t.cloud(.4, .03))
    flow = t.band(2.4, .8)
    dens, dh = strokes(t, 52000, .085, .0065, .9, ["#6d8344", "#7f9154", "#8b9a5a", "#5f7540", "#98a062"], flow)
    dry, yh = strokes(t, 9000, .10, .005, .5, ["#b5a268", "#a89a62", "#c2b07a"], flow)
    bald = step(.80, .93, t.cloud(2.6, .1, .68))
    cover = (dh > 0) & (dh > bald * 1.02)
    c = np.where(cover[..., None], dens, soil * (.85 + .25 * t.cloud(.1, .012))[..., None])
    yellow = step(.48, .86, t.cloud(3.0, .3))
    on = (yh > .25 + .75 * (1 - yellow)) & (yh > dh * .6)
    c = np.where(on[..., None], dry, c)
    c = c * (.82 + .3 * clump)[..., None]
    c = mix(c, c * srgb("#e8dba6") * 1.05, yellow * .35)
    h = nd.gaussian_filter(.03 * np.maximum(dh * cover, yh * on), .8, mode="wrap") + .012 * clump
    return c, h.astype(F), .92 - .05 * clump, .022


def sand(t):
    """沙：风成细纹顺着一个方向，局部被踩乱；碎贝壳、小石子和干海草。"""
    bend = .055 * t.band(3.2, 1.1) + .012 * t.band(.8, .35)
    phase = (t.Y + bend) * 2 * np.pi * round(t.m / .16) / t.m + .30 * t.band(.5, .2)
    ripple = (.5 + .5 * np.sin(phase)) ** 1.4
    calm = step(.42, .75, t.cloud(1.9, .15))
    trod = t.spots(150, .05, .12, .9) * step(.5, .8, t.cloud(1.6, .3))
    c = srgb("#cdb68a") * (.90 + .10 * t.cloud(1.6, .05) + .07 * ripple * calm)[..., None]
    c = mix(c, srgb("#b89d72"), .45 * step(.55, .95, t.cloud(2.3, .1)))
    c = mix(c, c * .86, trod * .7)
    shell, shell_h = strokes(t, 420, .028, .008, 0, ["#efe6d6", "#e3d2bd", "#d9b9a4", "#f4ecdf"], t.band(1, .3), .1)
    stone = t.spots(260, .008, .022, .35)
    weed, weed_h = strokes(t, 60, .10, .0045, 1.2, ["#7b6b44", "#86744c", "#6c6440"], t.band(1.5, .4))
    c = mix(c, srgb("#8d8272") * (.7 + .6 * t.cloud(.1, .02))[..., None], step(.3, .7, stone))
    c = np.where((shell_h > .1)[..., None], shell, c)
    c = np.where((weed_h > .1)[..., None], weed, c)
    h = .012 * ripple * calm - .014 * trod + .010 * stone + .006 * (shell_h > .1) + .005 * (weed_h > .1) + .0010 * t.band(.03, .01)
    return grain(t, c, .035), h.astype(F), .90 - .08 * calm, .012


def mud(t):
    """滩泥：又细又匀的灰褐淤泥。颜色只有很淡的浓淡；波痕、蟹洞、沙蚕拱出的泥堆靠起伏和反光读出来。
    成片的湿洼、藻、沟汊画在全场地面图里（build_tidegate_ground.py），不画进这张反复平铺的图，否则远看是一块块迷彩。"""
    bend = .085 * t.band(3.0, 1.2) + .016 * t.band(.9, .35)
    k = round(t.m / .17)
    ripple = (.5 + .5 * np.sin((t.Y + bend) * 2 * np.pi * k / t.m + .40 * t.band(.8, .3))) ** 1.25                 # 波峰顺着岸
    where = step(.30, .68, t.cloud(2.8, .5))
    swell = t.band(1.6, .5)
    holes = t.spots(80, .009, .018, .5)
    rim = np.clip(nd.gaussian_filter(holes, 6, mode="wrap") * 2.4, 0, 1) * (1 - holes)
    pellets = t.spots(1300, .006, .012, .5) * step(.12, .5, nd.gaussian_filter(holes, 16, mode="wrap") * 9)
    casts = t.spots(46, .022, .040, .6) * (.6 + .4 * np.sign(t.band(.028, .014)))                                  # 泥条盘成的小堆
    shell = step(.4, .8, t.spots(46, .008, .018, .4))
    c = mix(srgb("#6c6459"), srgb("#7b7266"), t.cloud(1.6, .05, .5))
    c = c * (1 + .050 * (ripple - .5) * where + .020 * t.band(.06, .016) + .022 * swell)[..., None]
    c = mix(c, srgb("#8a8072"), np.maximum(pellets, rim * .6) * .45)
    c = mix(c, srgb("#857a6b"), np.clip(casts, 0, 1) * .55)
    c = mix(c, srgb("#332c25"), holes * .9)
    c = mix(c, srgb("#cfc4b2"), shell * .7)
    h = .0085 * ripple * where + .0035 * swell + .005 * rim + .005 * pellets - .015 * holes + .013 * np.clip(casts, 0, 1) + .0005 * t.band(.05, .014)
    wet = .5 + .5 * np.tanh(.9 * t.band(2.0, .7) - 1.1 * (ripple - .5) * where)                                    # 波谷含水、发亮
    return grain(t, c, .028), h.astype(F), .74 - .34 * wet, .013


def rock(t):
    """礁石：层理加断裂面，缝里黑、棱上白，斑斑地衣。"""
    dx, dy = .07 * t.band(1.6, .6) + .012 * t.band(.25, .08), .07 * t.band(1.6, .6) + .012 * t.band(.25, .08)
    d, i = t.voronoi(t.points(.78), dx, dy)
    gap = d[..., 1] - d[..., 0]
    level = t.rng().random(4096, F)[i[..., 0]]
    slope = t.rng().uniform(-1, 1, (4096, 2)).astype(F)[i[..., 0]]
    strata = .5 + .5 * np.sin((t.Y * 1.0 + .35 * dx + .5 * level) * 2 * np.pi / .11 + 1.6 * t.band(.7, .1))
    fine = t.cloud(.35, .012, .7)
    seam = step(.034, .006, gap) * (.45 + .55 * step(.35, .7, t.cloud(.9, .15)))
    c = mix(srgb("#918b80"), srgb("#63615c"), .55 * level + .45 * fine)
    c = c * (.86 + .10 * strata + .22 * (fine - .5))[..., None]
    c = mix(c, srgb("#b3ada2"), .55 * step(.10, .035, gap) * (1 - seam))
    c = mix(c, srgb("#8f9468"), .5 * step(.74, .84, t.cloud(.5, .02, .7)))
    c = mix(c, srgb("#c3bba6"), .5 * step(.82, .88, t.cloud(.3, .015, .7)))
    crack = t.cracks(.42, .010, .3)
    c = mix(c, c * .42, np.maximum(seam, crack * .7))
    h = .05 * level + .10 * (slope[..., 0] * (d[..., 0]) + slope[..., 1] * .5 * d[..., 0]) + .008 * strata + .016 * (fine - .5) - .04 * seam - .010 * crack
    return grain(t, c, .03), h.astype(F), .86 - .06 * fine, .040


# ---------------------------------------------------------------- 布、网、窗
def fabric(t):
    """帆布：经纬、褶皱、缝线、洗不掉的渍。底色乘在材质上。"""
    weave = (np.sin(t.U * 2 * np.pi * 220) * np.sin(t.V * 2 * np.pi * 220))
    fold = t.band(.30, .12, (3, 1)) + .4 * t.band(.12, .05, (3, 1))
    c = srgb("#d7d4cd") * (.88 + .05 * np.tanh(fold) + .02 * weave + .10 * t.cloud(.8, .04))[..., None]
    c = mix(c, c * srgb("#bfae92"), .5 * step(.6, .95, t.cloud(.9, .05)))
    seam = step(.008, .004, np.abs((t.V * 2) % 1 - .5) * t.m / 2)
    c = mix(c, c * .72, seam)
    h = .0030 * np.tanh(fold) + .0002 * weave - .0012 * seam
    return grain(t, c, .015), h.astype(F), .93, .014


def net(t):
    k = 16
    a, b = (t.U + t.V) * k % 1, (t.U - t.V) * k % 1
    a, b = np.minimum(a, 1 - a), np.minimum(b, 1 - b)
    line = np.minimum(a, b)
    knot = np.hypot(a, b)
    on = np.maximum(step(.085, .055, line), step(.17, .13, knot))
    c = srgb("#b49a6a") * (.7 + .35 * t.cloud(.2, .02))[..., None]
    c = mix(c, srgb("#6d7a4a"), .5 * step(.6, .9, t.cloud(.5, .05)))
    return np.concatenate([c, on[..., None]], -1), (.006 * on).astype(F), .92, .004


# ---------------------------------------------------------------- 纯色件的细节图
def detail(t):
    """没有贴图坐标的纯色件（窗框、栏杆、车漆、木箱……）按世界坐标叠的一张：R 颗粒、G 云斑、B 竖向流痕、A 磕碰露底。"""
    g = .5 + .055 * t.band(.10, .03) + .06 * t.band(.045, .014) + .035 * t.band(.02, .008)
    for sign, many in ((-1, 420), (1, 240)):
        g += sign * .16 * t.spots(many, .008, .02, .5)
    cloud = t.cloud(2.0, .05, .68)
    streak = np.clip(t.drips(2.4, .035, .5) * .8 + t.drips(1.2, .09, .45) * .7, 0, 1) * (.5 + .5 * step(.3, .7, t.cloud(2.6, .5)))
    chip = step(.77, .80, t.cloud(.55, .02, .76))
    g += .5 - g.mean()
    cloud += .5 - cloud.mean()
    return np.clip(np.stack([g, cloud, streak, chip], -1), 0, 1)


def water_normal(t):
    """水面细浪，存法线 xy 与高度。贴图 x 是顺风方向：波峰横着风拉长、收尖，波谷宽而平，所以看得出一道道浪往一个方向走。
    以前是四面八方均匀的噪声，几层叠起来像海绵、像花岗岩。着色器按三种大小、稍错开的方向各取一次。"""
    rng, n = t.rng(), t.n
    k = np.fft.fftfreq(n, 1 / n)
    kx, ky = np.meshgrid(k, k)
    size = np.hypot(kx, ky)
    size[0, 0] = 1
    along = kx / size                                                                       # 1 = 正顺风
    fan = np.where(along > 0, np.abs(along) ** 2.6, 0) + .12 * np.exp(-((size - 27) / 13.6) ** 2) * (along > -.2)
    band = 1 / (1 + np.exp(-(size - 6) / .72)) / (1 + np.exp((size - 34) / 3.4))            # 一循环 6 到 34 道浪
    power = band * size ** -1.9 * np.sqrt(fan)
    power[0, 0] = 0
    z = power * (rng.normal(size=(n, n)) + 1j * rng.normal(size=(n, n)))
    back = lambda f: np.fft.ifft2(f).real * n * n
    h, push = back(z), back(-1j * along * z)
    amount = .45 / (np.abs(back(kx ** 2 / size * z)).std() * 2.2) / (2 * np.pi) * n
    row, col = np.mgrid[0:n, 0:n]
    at = (col + push * amount) % n                                                          # 表面的点往波峰挪，峰就收窄
    i = np.floor(at).astype(int)
    h = h[row, i % n] * (1 - at + i) + h[row, (i + 1) % n] * (at - i)
    gx, gy = np.roll(h, -1, 1) - np.roll(h, 1, 1), np.roll(h, 1, 0) - np.roll(h, -1, 0)      # y 朝上
    unit = .30 / np.sqrt((gx ** 2 + gy ** 2).mean())
    z = (h - h.min()) / (h.max() - h.min())
    return np.stack([.5 - .5 * gx * unit, .5 - .5 * gy * unit, z, np.ones_like(z)], -1)


def foam(t):
    """白沫：破碎的泡沫网，R 密、G 稀、B 拖尾。"""
    dx, dy = .10 * t.band(.8, .15), .10 * t.band(.8, .15)
    d, _ = t.voronoi(t.points(.20), dx, dy)
    web = step(.055, .008, d[..., 1] - d[..., 0])
    d2, _ = t.voronoi(t.points(.075), dx * .5, dy * .5)
    fine = step(.026, .004, d2[..., 1] - d2[..., 0])
    body = step(.40, .80, t.cloud(.7, .05, .7))
    dense = np.clip(np.maximum(web, fine * .6) * .7 + body * .6 * (.6 + .4 * fine), 0, 1)
    thin = np.clip(web * step(.45, .8, t.cloud(1.2, .15)) + .35 * fine * step(.6, .85, t.cloud(.9, .1)), 0, 1)
    trail = np.clip(step(.7, 2., t.band(.5, .06, (.18, 1))) * .8 + .3 * web, 0, 1)
    return np.stack([nd.gaussian_filter(k, .7, mode="wrap") for k in (dense, thin, trail)] + [np.ones_like(dense)], -1)


def lattice(rng, nx, ny, u, v):
    """可平铺的值噪声，和着色器里 TidegateNoise 是同一种：u、v 按整张图记 0–1，一循环 nx×ny 格。"""
    grid = rng.random((ny, nx))
    x, y = (u % 1) * nx, (v % 1) * ny
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    f, h = x - i, y - j
    f, h = f * f * (3 - 2 * f), h * h * (3 - 2 * h)
    low = grid[j % ny, i % nx] * (1 - f) + grid[j % ny, (i + 1) % nx] * f
    high = grid[(j + 1) % ny, i % nx] * (1 - f) + grid[(j + 1) % ny, (i + 1) % nx] * f
    return low * (1 - h) + high * h


def canvas(width, height):
    return np.meshgrid((np.arange(width) + .5) / width, (np.arange(height) + .5) / height)


def wind_field(t):
    """海面风场，顺风 276 米 × 横风 126 米，水面着色器原来逐像素现算的七层噪声都烘在这里。
    R 滑亮的水道（顺风拉长），G 阵风（14 米一格），B 风紧、起碎光的地方，A 岸线起伏（1.8 米一格）。"""
    rng = t.rng()
    u, v = canvas(t.n, t.n // 2)
    lane = lattice(rng, 6, 12, u, v + (lattice(rng, 13, 6, u, v) - .5) * 1.7 / 12) * .70 + lattice(rng, 16, 30, u, v) * .30
    gust = lattice(rng, 20, 9, u, v)
    lane = (lane - lane.mean()) * (.160 / lane.std()) + .496                                  # 滑亮的水道占三成
    gust = (gust - gust.mean()) * (.222 / gust.std()) + .483
    breezy = (lattice(rng, 18, 24, u, v) * .50 + lattice(rng, 51, 66, u, v) * .22) / .72
    return np.stack([lane, gust, breezy, lattice(rng, 152, 69, u, v)], -1)


def ground_field(t):
    """地面低频噪声，148 米见方：R 37 米一格的干湿偏色，G 11 米一格的深浅，B 半米一格的标线磨损，A 去平铺的分片（13 米一格）。"""
    rng = t.rng()
    u, v = canvas(t.n, t.n)
    return np.stack([lattice(rng, k, k, u, v) for k in (4, 13, 281, 11)], -1)


def glint_field(t):
    """海面碎光，64×64 格一循环，每格最多一颗。R 形状（横长的小亮斑，位置和长短各不同），G 明灭的相位，B 快慢。
    格子边上形状是 0，相位跳变看不见。着色器按两种大小各取一次，不再逐像素现算随机数和正弦。"""
    rng = t.rng()
    u, v = canvas(t.n, t.n)
    x, y = u * 64, v * 64
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    r = rng.random((3, 64, 64))[:, j, i]
    fx, fy = x - i - .5 - (r[1] - .5) * .40, y - j - .5 - (r[2] - .5) * .42
    d = np.clip((1.0 - np.hypot(fx * (3.4 + r[2] * 2.6), fy * 6.6)) / .70, 0, 1)
    shape = d * d * (3 - 2 * d) * (r[0] >= .38)
    return np.stack([shape, rng.random((64, 64))[j, i], r[0], np.ones_like(shape)], -1)


# 名字 → (画法, 一循环几米, 旧贴图一循环几米, 起伏放大, 种子)
KINDS = {
    "plaster": (plaster, 6, 3, 1.6, 11), "tileWhite": (tile_white, 4.8, 1.2, 1.7, 12), "brick": (brick, 4.8, 1.6, 1.5, 13), "brickRed": (brick_red, 4.8, 1.6, 1.5, 14),
    "planks": (planks, 4, 2, 1.7, 15), "woodOld": (wood_old, 4, 2, 1.7, 16), "roofTile": (roof_tile, 4, 2, 1.0, 17), "roofGrey": (roof_grey, 4, 2, 1.0, 18),
    "corrugated": (corrugated, 4, 2, 1.1, 19), "concrete": (concrete, 6, 3, 1.7, 20), "cast": (cast, 6, 3, 1.7, 27), "metal": (metal, 4, 2, 2.2, 21), "rust": (rust, 2.4, 2, 1.8, 22),
    "fabric": (fabric, 2, 1, 1.3, 23), "net": (net, 1.2, .6, 1., 24), "rockTex": (rock, 6, 3, .7, 25),
    "paving": (paving, 4, 2, 1.6, 31), "asphalt": (asphalt, 10, 5, 1.8, 32), "slab": (slab, 6, 3, 1.8, 33), "grassTex": (grass, 6, 4, 1.0, 34), "sandTex": (sand, 6, 3, 1.4, 35), "mudTex": (mud, 6, 3, 1.5, 36),
    "dirt": (dirt, 6, 3, 1.6, 37), "sidewalk": (sidewalk, 4.8, 3, 1.6, 38), "felt": (felt, 6, 3, 1.5, 39),
}
MATCH = {"slab": "concrete", "cast": "concrete", "mudTex": "-"}                                                                      # 平均色对齐哪张旧图
MUTE = {"planks": .34, "dirt": .42, "rockTex": .45, "rust": .24}                                                                # 旧图平均色本身就橘：对齐以后再往灰褐收几成，亮度不变
EXTRA = {"detail": (detail, 6.4, 41), "waterNormal": (water_normal, 6, 42), "foam": (foam, 5, 43),
         "windField": (wind_field, 276, 44), "groundField": (ground_field, 148, 45), "glint": (glint_field, 40, 46)}


def old_mean(kind):
    p = OLD / (MATCH.get(kind, kind) + ".png")
    return to_linear(np.asarray(Image.open(p).convert("RGB"), F) / 255).reshape(-1, 3).mean(0) if p.is_file() else None


def save(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(data[::-1], 0, 1) * 255 + .5).astype("u1")).save(path)          # 第 0 行是 y=0，存图翻成上在上


def job(args):
    kind, size, out = args
    if kind in EXTRA:
        make, metres, seed = EXTRA[kind]
        save(out / (kind + ".png"), make(Tile(size, metres, seed)))
        return kind, {"metres": metres}
    make, metres, was, bump, seed = KINDS[kind]
    n = 1008 if kind == "tileWhite" and size == 1024 else size                                   # 48 块砖要整除
    t = Tile(n, metres, seed)
    c, h, rough, depth, *more = make(t)
    alpha = c[..., 3:] if c.shape[-1] == 4 else np.broadcast_to(more[0], h.shape)[..., None].astype(F) if more else None
    rgb = to_linear(np.clip(c[..., :3], 0, 1))
    want = old_mean(kind)
    if want is not None:
        mute = MUTE.get(kind, 0.)
        want = want * (1 - mute) + float(want @ np.array([.2126, .7152, .0722], F)) * np.array([1.07, 1., .86], F) * mute
        gain = want / np.maximum(rgb.reshape(-1, 3).mean(0), 1e-4)
        rgb = rgb * np.clip(gain, .6, 1.6)
    ao = t.cavity(h, .05, depth) * (.35 + .65 * t.cavity(h, .015, depth * .6))
    nx, ny = t.normal(h, bump)
    a = to_srgb(rgb)
    if alpha is not None:
        a = np.concatenate([a, alpha], -1)
    s = np.stack([nx * .5 + .5, ny * .5 + .5, np.broadcast_to(rough, h.shape), ao], -1)
    if n != size:
        a = np.stack([nd.zoom(a[..., k], size / n, order=1, mode="grid-wrap", grid_mode=True) for k in range(a.shape[-1])], -1)
        s = np.stack([nd.zoom(s[..., k], size / n, order=1, mode="grid-wrap", grid_mode=True) for k in range(4)], -1)
    save(out / (kind + "_a.png"), a)
    save(out / (kind + "_s.png"), s)
    info = {"metres": metres, "was": was, "scale": round(was / metres, 6), "mean": [round(float(v), 4) for v in rgb.reshape(-1, 3).mean(0)]}
    if alpha is not None and kind != "net":
        info["mask"] = True  # A 是漆面遮罩（0 = 露底，不吃材质底色）；渔网的 A 是镂空
    return kind, info


def lit(a, s, sun=(-.45, .55, .70)):
    """预览：按斜射日光打一遍，看法线和粗糙度对不对。"""
    c = to_linear(a[..., :3])
    nx, ny = s[..., 0] * 2 - 1, (s[..., 1] * 2 - 1)
    nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
    l = np.array(sun, F) / np.linalg.norm(sun)
    d = np.clip(nx * l[0] + ny * l[1] + nz * l[2], 0, 1)
    v = np.array([0, -.57, .82], F)
    hv = (l + v) / np.linalg.norm(l + v)
    g = np.exp2(10 * (1 - s[..., 2]) + 1)
    spec = np.clip(nx * hv[0] + ny * hv[1] + nz * hv[2], 0, 1) ** g * (1 - s[..., 2]) ** 2
    return to_srgb(c * (d[..., None] * 1.5 + .42 * s[..., 3:4]) + spec[..., None] * .5)


def sheet(kinds, out, path, crop=512):
    from PIL import ImageDraw
    tiles = []
    for k in kinds:
        if k in EXTRA:
            tiles.append((k, np.asarray(Image.open(out / (k + ".png")).convert("RGB"), F)[:crop, :crop] / 255))
            continue
        a = np.asarray(Image.open(out / (k + "_a.png")).convert("RGBA"), F)[:crop, :crop] / 255
        s = np.asarray(Image.open(out / (k + "_s.png")).convert("RGBA"), F)[:crop, :crop] / 255
        tiles.append((k, lit(a, s)))
    cols = min(4, len(tiles))
    rows = (len(tiles) + cols - 1) // cols
    S = Image.new("RGB", (cols * crop, rows * crop))
    D = ImageDraw.Draw(S)
    for n, (k, im) in enumerate(tiles):
        x, y = n % cols * crop, n // cols * crop
        S.paste(Image.fromarray((np.clip(im, 0, 1) * 255).astype("u1")), (x, y))
        D.text((x + 6, y + 6), k, fill=(255, 255, 0))
    S.save(path, quality=90)
    print(path, S.size)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only")
    ap.add_argument("--size", type=int, default=1024)
    ap.add_argument("--out", default=str(OUT))
    ap.add_argument("--sheet")
    ap.add_argument("--jobs", type=int, default=3)
    a = ap.parse_args()
    out = Path(a.out)
    kinds = a.only.split(",") if a.only else list(KINDS) + list(EXTRA)
    info = {}
    meta = out / "surface.json"
    if meta.is_file():
        info = json.loads(meta.read_text(encoding="utf-8"))
    work = [(k, a.size, out) for k in kinds]
    if a.jobs > 1 and len(work) > 1:
        with ProcessPoolExecutor(a.jobs) as pool:
            for k, v in pool.map(job, work):
                info[k] = v
    else:
        for w in work:
            k, v = job(w)
            info[k] = v
    out.mkdir(parents=True, exist_ok=True)
    meta.write_text(json.dumps(info, ensure_ascii=False, indent=1), encoding="utf-8")
    if a.sheet:
        sheet(kinds, out, a.sheet)
    print("TIDEGATE_SURFACE_OK", len(kinds))
    return 0


if __name__ == "__main__":
    sys.exit(main())
