"""望月川表面质感：写出 ArtSource/Moonwatch/surface/out/ 下的平铺细节图、分区地坪图和近地高度图。

2026-12-22 实拍，副图（导流洞、厂房三层、人防、档案库、测月站、输料廊道、摄影棚）的地板和墙是整块纯色，主图的楼内地面、
坝顶路面也一样。着色器（ArtSource/Moonwatch/surface/MoonwatchSurface.shader）留了三个口子，这里画它们要的图：
  surface.png        RGBA，6.4 m 一循环：R 颗粒、G 云斑、B 竖向雨痕、A 裂纹，四边可拼
  floor_<区>.png     每米 16 像素（主图 4 像素）：地坪颜色 ÷ 原地面颜色 ÷ 2，着色器乘回去；接缝、地砖、油渍、墙根和物件根上的暗边
  height_<区>.bin    0.25 m（主图 0.5 m）一格的地面高度，半精度浮点；墙里、物件底下填最近的地面
房间、走道和设备的位置取自 docs/design/moonwatch-dam/layout.js 与导出栅格，改布局后重跑即可。
用法：python -X utf8 tools/build_moonwatch_surface.py [--only air_raid,surface] [--out 目录]
"""
import argparse
import json
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
OUT = ROOT / "ArtSource/Moonwatch/surface/out"
PPM = 16                                                # 分区地坪图：每米 16 像素
# 区 → 栅格宽高（0.125 m 一格）与原地面颜色（作者工程 interiors.mjs / underground.mjs）
REGIONS = {"tunnel": (1296, 768, "#797768"), "G": (256, 304, "#a59e88"), "T": (256, 304, "#969b91"), "D": (256, 304, "#84887b"),
           "air_raid": (720, 480, "#836451"), "archive": (560, 400, "#b8b7a7"), "observatory": (368, 288, "#7d8b8b"), "obs2": (368, 288, "#7d8b8b"),
           "obs3": (368, 288, "#7d8b8b"), "obs4": (368, 288, "#384444"), "conveyor": (800, 320, "#8b8276"), "soundstage": (480, 320, "#65483d")}
MAIN = (2880, 2400)


def opened(name, free):
    """厂房下面两层的检修段每趟只开一台机组：三种开法走得到的地方合起来画，哪台开着脚下都不是一片死黑。"""
    if name in ("T", "D"):
        states = next(g for g in json.loads((SRC / "state_grid.json").read_text(encoding="utf-8"))["groups"] if g["id"] == "maint")["states"]
        for state in states:
            free.reshape(-1)[state["delta"].get(name, {}).get("release", [])] = True
    return free


def srgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], "f4") / 255


def linear(c):
    c = np.asarray(c, "f4")
    return np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- 平铺细节
def band(rng, size, low, high, stretch=(1, 1)):
    """频带噪声，天然四边可拼；stretch 大的方向被拉长。"""
    fy, fx = np.meshgrid(np.fft.fftfreq(size) * size * stretch[1], np.fft.fftfreq(size) * size * stretch[0], indexing="ij")
    f = np.hypot(fx, fy)
    raw = np.fft.ifft2(np.fft.fft2(rng.standard_normal((size, size))) * np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2)).real
    return (raw / raw.std()).astype("f4")


def surface():
    size, rng = 1024, np.random.default_rng(1207)
    grain = .5 + .052 * band(rng, size, 40, 110) + .062 * band(rng, size, 110, 260) + .05 * band(rng, size, 260, 480)
    for sign, many in ((-1, 260), (1, 170)):                       # 砂眼与亮骨料
        yy, xx = np.mgrid[-9:10, -9:10]
        for _ in range(many):
            r = rng.uniform(1.2, 3.8)
            dot = np.clip((1.1 - np.hypot(xx, yy * rng.uniform(.8, 1.3)) / r) * 2, 0, 1)
            i, j = rng.integers(0, size, 2)
            grain[np.ix_((j + np.arange(-9, 10)) % size, (i + np.arange(-9, 10)) % size)] += sign * dot * rng.uniform(.1, .26)
    cloud = .55 * band(rng, size, 1.5, 5) + .42 * band(rng, size, 5, 16) + .3 * band(rng, size, 16, 50) + .14 * band(rng, size, 50, 160)
    cloud = .5 + .5 * np.tanh(cloud / cloud.std() * .44)
    # 雨痕：顶上密、往下渐稀的竖条，宽窄不一
    thin, fat = band(rng, size, 18, 90, (1, 14)), band(rng, size, 5, 22, (1, 9))
    streak = np.clip(step(.7, 2.3, thin) * .75 + step(.75, 2.2, fat) * .7, 0, 1) * (.55 + .45 * (band(rng, size, 1, 3) > -.2))
    # 裂纹：等值线，只留云斑重的地方几条
    ridge = band(rng, size, 1.5, 4) + .22 * band(rng, size, 5, 14) + .04 * band(rng, size, 20, 60)
    slope = np.hypot(*(np.roll(ridge, 1, k) - np.roll(ridge, -1, k) for k in (0, 1))) / 2
    line = 1 - step(.6, 1.7, np.abs(ridge - .15) / np.maximum(slope, 2e-3))
    crack = line * step(.35, .9, band(rng, size, 1.2, 3.2))
    grain += .5 - grain.mean()
    cloud += .5 - cloud.mean()
    return np.stack([np.clip(k, 0, 1) for k in (grain, cloud, streak, nd.gaussian_filter(crack, .6, mode="wrap"))], -1)


# ---------------------------------------------------------------- 分区画布
class Canvas:
    def __init__(self, name, w, h, seed):
        self.name, self.w, self.h = name, w * .125, h * .125
        self.nx, self.ny = int(self.w * PPM), int(self.h * PPM)
        self.xs, self.zs = (np.arange(self.nx) + .5) / PPM, (np.arange(self.ny) + .5) / PPM
        self.X, self.Z = np.meshgrid(self.xs.astype("f4"), self.zs.astype("f4"))
        self.seed = seed * 131
        flag = np.fromfile(SRC / ("grid_%s_flag.u8" % name), "u1").reshape(h, w)
        self.free = opened(name, (flag & 1) == 0)
        for x0, z0, x1, z1 in {"archive": [(15.6, 13.6, 50.4, 35.4)], "soundstage": [(11.6, 5, 48.4, 36)],
                               "tunnel": [(72, 56, 84, 69), (122, 13, 135, 23)]}.get(name, ()):          # 货架、布景板、台车每局换位置，不烤死暗影
            self.free[int(z0 * 8):int(z1 * 8), int(x0 * 8):int(x1 * 8)] = True
        away = nd.distance_transform_edt(self.free) * .125
        self.gap = nd.zoom(away, 2, order=1)[:self.ny, :self.nx].astype("f4")      # 离墙、离物件的距离
        lab, n = nd.label(~self.free)
        big = np.zeros(n + 1, bool)
        if n:
            size = np.bincount(lab.ravel())
            big = size > 700
            big[0] = False
        self.wall = nd.zoom(nd.distance_transform_edt(~big[lab]) * .125, 2, order=1)[:self.ny, :self.nx].astype("f4")
        self.image = np.empty((self.ny, self.nx, 3), "f4")
        n = self.noise
        self.fine, self.mid, self.big = n(1, .16), n(2, .9), n(3, 4.5)
        self.rough = self.fine * .35 + n(4, .4) * .35 + self.mid * .3

    def noise(self, seed, scale):
        table = np.random.default_rng(self.seed + seed).random((int(self.h / scale) + 4, int(self.w / scale) + 4), "f4")
        u, v = self.xs / scale, self.zs / scale
        i, j = u.astype(int), v.astype(int)
        fu, fv = (u - i).astype("f4"), (v - j).astype("f4")
        fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
        a = table[j][:, i] * (1 - fu) + table[j][:, i + 1] * fu
        b = table[j + 1][:, i] * (1 - fu) + table[j + 1][:, i + 1] * fu
        return a * (1 - fv[:, None]) + b * fv[:, None]

    def cell(self, seed, i, j):
        """每块地砖一个随机数。"""
        h = (np.asarray(i).astype("i8") * 73856093) ^ (np.asarray(j).astype("i8") * 19349663) ^ (self.seed * 83492791 + seed * 7919)
        h = (h ^ (h >> 13)) * 1274126177 & 0x7fffffff
        return ((h ^ (h >> 16)) % 65536 / 65536).astype("f4")

    def mask(self, *shapes, blur=0):
        """layout 里的 rect / poly / circle / line 合成一张蒙版。"""
        layer = Image.new("L", (self.nx, self.ny))
        draw = ImageDraw.Draw(layer)
        for s in shapes:
            if "rect" in s:
                a, b, c, d = (v * PPM for v in s["rect"])
                draw.rectangle([a, b, c, d], fill=255)
            elif "poly" in s:
                draw.polygon([(x * PPM, z * PPM) for x, z in s["poly"]], fill=255)
            elif "circle" in s:
                x, z, r = (v * PPM for v in s["circle"])
                draw.ellipse([x - r, z - r, x + r, z + r], fill=255)
            else:
                pts, wide = [(x * PPM, z * PPM) for x, z in s["line"]], int(s["w"] * PPM)
                draw.line(pts, fill=255, width=wide, joint="curve")
                for x, z in pts:
                    draw.ellipse([x - wide / 2, z - wide / 2, x + wide / 2, z + wide / 2], fill=255)
        out = np.asarray(layer, "f4") / 255
        return nd.gaussian_filter(out, blur * PPM) if blur else out

    def along(self, pts):
        """离折线的最近点：沿程米数、带符号的横向距离。"""
        best, run, side, total = np.full((self.ny, self.nx), 1e9, "f4"), np.zeros((self.ny, self.nx), "f4"), np.zeros((self.ny, self.nx), "f4"), 0.
        for (ax, az), (bx, bz) in zip(pts, pts[1:]):
            dx, dz = bx - ax, bz - az
            long = (dx * dx + dz * dz) ** .5
            t = np.clip(((self.X - ax) * dx + (self.Z - az) * dz) / long ** 2, 0, 1)
            px, pz = self.X - ax - t * dx, self.Z - az - t * dz
            d = np.hypot(px, pz)
            near = d < best
            best[near], run[near] = d[near], (total + t * long)[near]
            side[near] = (np.sign(px * dz - pz * dx) * d)[near]
            total += long
        return best, run, side

    def put(self, colour, mask):
        self.image += (np.asarray(colour, "f4") - self.image) * mask[..., None]

    def shade(self, factor, mask):
        self.image *= 1 + (np.asarray(factor, "f4") - 1) * mask[..., None]


# ---------------------------------------------------------------- 地面材料，返回 (高, 宽, 3) 的 sRGB
def tint(c, base, dark, amount=.55):
    out = np.empty_like(c.image)
    out[:] = srgb(base)
    k = step(.35, .78, c.mid * .4 + c.rough * .35 + c.big * .25)[..., None] * amount
    return out + (srgb(dark) - out) * k


def cement(c, base="#8d8a80", dark="#6d6a62", joint=None):
    out = tint(c, base, dark)
    out *= (.95 + .1 * c.rough)[..., None]
    if joint is not None:
        out *= (1 - .42 * (1 - step(.015, .06, joint + (c.fine - .5) * .02)))[..., None]
    crack = c.noise(21, 2.4) + (c.noise(22, .7) - .5) * .4 + (c.noise(23, .2) - .5) * .14
    out *= (1 - .4 * (1 - step(0, .012, np.abs(crack - .5))) * step(.5, .62, c.noise(24, 5)))[..., None]
    return out


def tiles(c, size, a, b, gap=.018, spread=.1, shift=0, seam="#3f3d38", checker=True):
    sx, sz = size if isinstance(size, tuple) else (size, size)
    j = np.floor(c.Z / sz)
    u = c.X / sx + (j % 2) * shift
    i = np.floor(u)
    r = c.cell(1, i, j)
    pick = ((i + j) % 2 if checker else (r > .5)).astype("f4")
    out = srgb(a) + (srgb(b) - srgb(a)) * pick[..., None]
    out = out * (1 + (c.cell(2, i, j) - .5) * 2 * spread)[..., None]
    fu, fv = (u - i) * sx, (c.Z / sz - j) * sz
    edge = np.minimum(np.minimum(fu, sx - fu), np.minimum(fv, sz - fv))
    out *= (1 + .07 * (1 - step(gap, gap * 3, np.minimum(sx - fu, sz - fv))) - .05 * (1 - step(gap, gap * 3, np.minimum(fu, fv))))[..., None]
    lost = c.cell(3, i, j) > (.99 if sx < .7 else 2)
    out[lost] = srgb(seam) * 1.35
    line = 1 - step(gap * .5, gap * 1.2, edge)
    return out + (srgb(seam) - out) * (line * .85)[..., None]


def boards(c, wide, long, colours, across=False, gap=.012, seam="#2b221b"):
    u, v = (c.Z, c.X) if across else (c.X, c.Z)
    i = np.floor(u / wide)
    w = v / long + c.cell(5, i, 0)
    j = np.floor(w)
    pick = c.cell(6, i, j)
    table = np.stack([srgb(k) for k in colours])
    out = table[(pick * len(colours)).astype(int) % len(colours)] * (.92 + .16 * c.cell(7, i, j))[..., None]
    grain = nd.zoom(np.random.default_rng(c.seed + 9).random((c.ny // (1 if across else 14) + 2, c.nx // (14 if across else 1) + 2), "f4"), (1 if across else 14, 14 if across else 1), order=1)[:c.ny, :c.nx]
    out *= (.93 + .14 * grain)[..., None]
    fu, fv = u - i * wide, (w - j) * long
    edge = np.minimum(np.minimum(fu, wide - fu), np.minimum(fv, long - fv))
    return out + (srgb(seam) - out) * ((1 - step(gap * .4, gap * 1.4, edge)) * .8)[..., None]


def rock(c, base="#7b7466", dark="#544e44", pale="#98907c"):
    """凿出来或水冲出来的岩面：大块断层、碎屑。"""
    out = tint(c, base, dark, .8)
    v = np.random.default_rng(c.seed + 31)
    count = int(c.w * c.h / 2.6)
    where = np.stack([v.uniform(0, c.h, count), v.uniform(0, c.w, count)], 1)
    from scipy.spatial import cKDTree
    wx, wz = (c.noise(32, 1.1) - .5) * 1.1, (c.noise(33, 1.1) - .5) * 1.1
    d, k = cKDTree(where).query(np.stack([(c.Z + wz).ravel(), (c.X + wx).ravel()], 1), k=2)
    near, step2 = d[:, 0].reshape(c.ny, c.nx), (d[:, 1] - d[:, 0]).reshape(c.ny, c.nx)
    tone = v.random(count).astype("f4")[k[:, 0]].reshape(c.ny, c.nx)
    out *= (.86 + .28 * tone)[..., None]
    out *= (1 - .42 * (1 - step(.02, .13, step2)))[..., None]
    out += (srgb(pale) - out) * (step(.12, .2, step2) * (1 - step(.2, .34, step2)) * .22)[..., None]
    grit = c.cell(8, np.floor(c.X / .11), np.floor(c.Z / .11))
    out *= (1 + .22 * (grit > .955) - .2 * (grit < .05))[..., None]
    return out


def oil(c, seed, each=26, dark=.5):
    """油渍：平均每 each 平方米一滩，边上溅几滴，只落在走得到的地方。"""
    rng = np.random.default_rng(c.seed + seed)
    ragged = c.noise(seed, .55) * .6 + c.noise(seed + 1, .17) * .4
    stain = np.zeros_like(c.X)
    for _ in range(int(c.w * c.h / each)):
        x, z, r = rng.uniform(0, c.w), rng.uniform(0, c.h), rng.uniform(.18, .62)
        if c.gap[min(c.ny - 1, int(z * PPM)), min(c.nx - 1, int(x * PPM))] < .2:
            continue
        for k in range(rng.integers(2, 7)):
            u, v, s = (x, z, r) if k == 0 else (x + rng.normal(0, r * 1.5), z + rng.normal(0, r * 1.5), r * rng.uniform(.1, .32))
            n, i, j = int(s * PPM * 1.7) + 2, int(u * PPM), int(v * PPM)
            box = np.s_[max(0, j - n):max(0, j + n), max(0, i - n):max(0, i + n)]
            d = np.hypot(c.X[box] - u, c.Z[box] - v) / s + (ragged[box] - .5) * 1.1
            stain[box] = np.maximum(stain[box], (1 - step(.72, 1.02, d)) * (.62 + .3 * step(.3, .9, d)))
    c.shade([dark, dark * .97, dark * .92], stain * .85)


def damp(c, mask, strength=.6):
    """返潮、积水：压暗、偏冷，边上一圈泛白的碱。"""
    c.shade([.50, .55, .57], step(.45, .7, mask) * strength)
    c.shade([1.16, 1.15, 1.1], np.exp(-((mask - .4) / .05) ** 2) * strength * .55)


def worn(c, dist, half, gain=1.12):
    """常走的一条磨亮。"""
    c.shade([gain, gain, gain * .98], (1 - step(half * .4, half, dist + (c.rough - .5) * .5)) * (.5 + .5 * c.mid))


def rooted(c, near=.42, wide=.85):
    """墙根、物件根上的暗边和积灰，最后画。"""
    c.shade([.42, .41, .41], np.exp(-np.maximum(c.gap, 0) / .2) * near * 1.5)
    c.shade([.66, .65, .63], np.exp(-np.maximum(c.wall, 0) / wide) * near)


def ring(c, x, z, r, wide=.09, colour="#c9a13c", broken=.25):
    d = np.abs(np.hypot(c.X - x, c.Z - z) - r)
    c.put(srgb(colour), (1 - step(wide * .8, wide, d)) * step(broken, broken + .12, c.noise(41, .5) * .6 + c.rough * .4) * .8)


def stripe(c, dist, wide=.09, colour="#c9a13c", broken=.25):
    c.put(srgb(colour), (1 - step(wide * .8, wide, dist)) * step(broken, broken + .12, c.noise(41, .5) * .6 + c.rough * .4) * .8)


# ---------------------------------------------------------------- 各区
def paint(name, plan):
    w, h, base = REGIONS[name]
    c = Canvas(name, w, h, 1 + list(REGIONS).index(name))
    c.image[:] = srgb(base)
    globals()["_" + ("hall" if name in "GTD" else "obs" if name.startswith("ob") else name)](c, plan)
    rooted(c)
    colour = np.clip(c.image, 0, 1)
    ratio = linear(colour) / linear(srgb(base)) / 2
    return np.clip(ratio, 0, 1), colour


def _tunnel(c, plan):
    t = plan["tunnel"]
    bores = {b["id"]: b for b in t["bores"]}
    rooms = {r["name"]: r for r in t["chambers"]}
    c.image[:] = rock(c)
    # 主洞、支洞：四米一段的衬砌底板，两道车辙，一侧排水沟
    for key, wide in (("main", 7.4), ("adit", 4.9), ("gallery", 2.2)):
        d, run, side = c.along(bores[key]["pts"])
        floor = cement(c, "#857f73", "#5f5a50", np.abs((run + 2) % 4 - 2))
        cover = 1 - step(wide / 2 - .1, wide / 2 + .25, d + (c.rough - .5) * .3)
        c.image += (floor - c.image) * cover[..., None]
        if key != "gallery":
            track = np.abs(np.abs(side) - (1.15 if key == "main" else .95))
            c.shade([.62, .6, .57], (1 - step(.12, .34, track + (c.rough - .5) * .25)) * cover * .75)
            ditch = np.abs(side - (wide / 2 - .55))
            c.put(srgb("#33332f"), (1 - step(.12, .17, ditch)) * cover)
            c.shade([.62, .68, .68], (1 - step(.17, .8, ditch + (c.rough - .5) * .5)) * cover * .7)
        else:
            stripe(c, np.abs(np.abs(side) - .85), .05)
    d, run, side = c.along(bores["main"]["pts"])
    damp(c, step(35, 95, run) * .45 + c.noise(51, 3.2) * .62 - .12, .7)
    # 旧炸药库、考勤室：木地板与青砖
    wood = boards(c, .22, 2.6, ("#6e5236", "#7c5e3f", "#5f472f"))
    c.image += (wood - c.image) * c.mask(rooms["旧炸药库"])[..., None]
    brick = tiles(c, (.42, .21), "#7d7468", "#8b8072", .012, .12, .5)
    c.image += (brick - c.image) * c.mask(rooms["洞口考勤室"])[..., None]
    # 月宫：漆成月面的木台板，环形脚印和踩花的漆
    moon = boards(c, 1.2, 2.4, ("#a8a492", "#9c9888", "#b3ae9a"), seam="#4a463c")
    mask = c.mask(rooms["堵头洞室「月宫」"])
    crater = np.zeros_like(c.X)
    rng = np.random.default_rng(77)
    for _ in range(26):
        x, z, r = rng.uniform(5, 30), rng.uniform(67, 90), rng.uniform(.5, 2.1)
        k = np.hypot(c.X - x, c.Z - z) / r
        crater += np.exp(-((k - 1) / .12) ** 2) * .8 - (k < .92) * .35
    moon *= (1 + .3 * np.clip(crater, -1, 1))[..., None]
    peeled = step(.6, .72, c.noise(52, 1.7) * .6 + c.rough * .4)
    moon += (srgb("#6b5138") * (.9 + .2 * c.fine)[..., None] - moon) * (peeled * .8)[..., None]
    c.image += (moon - c.image) * mask[..., None]
    # 溶洞：水冲出来的石底，低处积水
    cave = c.mask(rooms["溶洞（兽穴）"], *[{"line": bores[k]["pts"], "w": 3.6} for k in ("caveA", "caveB")], blur=.25)
    stone = rock(c, "#8a806a", "#5d5545", "#a89c80")
    c.image += (stone - c.image) * step(.35, .65, cave)[..., None]
    damp(c, step(.35, .65, cave) * (c.noise(53, 4) * .9 + c.rough * .1), .75)
    # 闸室：常年泡水，长藻
    sluice = c.mask(rooms["出口闸室"], rooms["闸墩平台"], blur=.3)
    c.shade([.66, .8, .68], sluice)
    damp(c, sluice * (.5 + c.noise(54, 2) * .5), .7)


def _hall(c, plan):
    """厂房三层：布局以主图坐标标注，栅格左下角在 hall.bounds。"""
    level = next(f for f in plan["hall"]["floors"] if f["id"] == c.name)
    ox, oz = plan["frame"]
    move = lambda s: {"rect": [s["rect"][0] - ox, s["rect"][1] - oz, s["rect"][2] - ox, s["rect"][3] - oz]} if "rect" in s else \
        {"circle": [s["circle"][0] - ox, s["circle"][1] - oz, s["circle"][2]]} if "circle" in s else {"line": [[x - ox, z - oz] for x, z in s["line"]], "w": s["w"]}
    if c.name == "G":
        # 发电机层：水磨石，铜条分格，机坑外刷一圈黄线
        c.image[:] = tiles(c, 1.2, "#928c78", "#888370", .012, .05, seam="#7d6a3a")
        speck = c.cell(11, np.floor(c.X / .07), np.floor(c.Z / .07))
        c.image *= (1 + .16 * (speck > .9) - .16 * (speck < .1))[..., None]
        for s in level["blocks"]:
            if "circle" in s:
                x, z, r = move(s)["circle"]
                ring(c, x, z, r + .75)
        bay = c.mask(move(level["walk"][0]))
        steel = tiles(c, 2.4, "#6f6d66", "#67655f", .02, .08)
        c.image += (steel - c.image) * bay[..., None]
        stripe(c, np.abs(c.Z - (124 - oz)), .1)
    elif c.name == "T":
        c.image[:] = cement(c, "#827f75", "#625f57", np.minimum(np.abs((c.X + 1.5) % 3 - 1.5), np.abs((c.Z + 1.5) % 3 - 1.5)))
        rooms = [move(s) for s in level["walk"][:3]]
        brick = tiles(c, .3, "#8c6a55", "#7f5f4c", .012, .1)
        c.image += (brick - c.image) * c.mask(*rooms[:2])[..., None]
        trench = np.abs(c.X - (113.4 - ox))              # 主阀前一道盖板沟
        bars = (np.abs(c.Z % .12 - .06) < .03).astype("f4")
        c.put(srgb("#3a3a36"), (1 - step(.24, .27, trench)) * (.55 + .45 * bars))
        for s in level["blocks"]:
            if "circle" in s:
                x, z, r = move(s)["circle"]
                ring(c, x, z, r + .5)
        damp(c, np.exp(-trench / 1.1) * .55 + c.noise(55, 2) * .4, .65)
    else:
        c.image[:] = cement(c, "#8b8a7c", "#6d6e62", np.abs((c.Z + 1.2) % 2.4 - 1.2))
        damp(c, c.noise(56, 3) * .8 + .1, .62)
        c.shade([.84, .92, .80], np.exp(-c.wall / .4) * .5)
    oil(c, 57, 14 if c.name == "G" else 10)


def _air_raid(c, plan):
    """人防地道：青砖人字铺，中间踩得发亮，墙根返潮。"""
    m = plan["air_raid"]
    a, b = .24, .12
    swap = (np.floor(c.X / a) + np.floor(c.Z / a)) % 2
    u, v = np.where(swap > 0, c.X, c.Z), np.where(swap > 0, c.Z, c.X)
    j = np.floor(v / b)
    i = np.floor(u / a)
    r = c.cell(12, i * 2 + swap, j)
    brick = (srgb("#7a6252") + (srgb("#5f5148") - srgb("#7a6252")) * r[..., None]) * (.9 + .2 * c.fine)[..., None]
    edge = np.minimum(np.minimum(u - i * a, (i + 1) * a - u), np.minimum(v - j * b, (j + 1) * b - v))
    brick += (srgb("#38302a") - brick) * ((1 - step(.006, .016, edge)) * .8)[..., None]
    c.image[:] = brick
    dirt = step(.55, .75, c.noise(58, 2.2) * .65 + c.rough * .35)
    c.put(srgb("#584636"), dirt * .65)
    for name, x0, z0, x1, z1 in (("储粮室", 3, 29, 21, 40), ("旧广播室", 59, 13, 73, 27)):
        wood = boards(c, .2, 2.4, ("#6a5038", "#765a40", "#5b4530"), across=name == "旧广播室")
        c.image += (wood - c.image) * c.mask({"rect": [x0, z0, x1, z1]})[..., None]
    c.image += (tiles(c, .5, "#6d7268", "#5f665d", .012, .08) - c.image) * c.mask({"rect": [37, 34, 53, 46]})[..., None]
    for line in m["corridors"]:
        d, run, side = c.along(line)
        worn(c, d, 1.0, 1.2)
    damp(c, np.exp(-c.wall / .7) * .5 + c.noise(59, 2.6) * .45, .7)
    stripe(c, np.abs(c.along(m["corridors"][0])[2] - 1.6), .05, "#b7a06a", .42)          # 墙边一道荧光引导线


def _archive(c, plan):
    """档案库：灰白水磨石地砖，车辙和灰尘；修复间木地板；货梯花纹钢板。"""
    c.image[:] = tiles(c, .6, "#97988a", "#878c80", .01, .05)
    speck = c.cell(13, np.floor(c.X / .06), np.floor(c.Z / .06))
    c.image *= (1 + .1 * (speck > .88) - .12 * (speck < .1))[..., None]
    for x0, z0, x1, z1, kind in ((54, 20, 70, 36, "wood"), (0, 37, 16, 50, "lino"), (0, 0, 12, 12, "steel")):
        coat = {"wood": lambda: boards(c, .12, 1.4, ("#8a6742", "#99734b", "#7c5b3a")),
                "lino": lambda: tiles(c, .9, "#7d8a78", "#75826f", .008, .04),
                "steel": lambda: tiles(c, (3, 1.5), "#6f7170", "#696b6a", .02, .05)}[kind]()
        if kind == "steel":
            du, dv = (c.X * 8) % 1, (c.Z * 8) % 1
            coat *= (1 + .16 * ((np.abs(du - dv) < .16) & (((np.floor(c.X * 8) + np.floor(c.Z * 8)) % 2) > 0)))[..., None]
        c.image += (coat - c.image) * c.mask({"rect": [x0, z0, x1, z1]})[..., None]
    for line in plan["archive"]["corridors"]:
        d, run, side = c.along(line)
        c.shade([.74, .72, .69], (1 - step(.03, .1, np.abs(np.abs(side) - .42))) * step(.35, .6, c.noise(60, 1.2)) * .6)
        worn(c, d, 1.3, 1.08)
    c.put(srgb("#a79f8b"), step(.6, .8, c.noise(61, 3) * .6 + c.rough * .4) * .35)       # 灰
    damp(c, c.noise(62, 4.5) * .75, .35)
    stripe(c, np.abs(c.X - 12.4) + 9 * (c.Z > 12), .08)


def _obs(c, plan):
    """测月站：一层地面嵌星图，二层胶地板，三层机房架空地板，井底是湿水泥。"""
    dx, dz = c.X - 23, c.Z - 18
    r, a = np.hypot(dx, dz), np.arctan2(dz, dx)
    if c.name == "observatory":
        k = np.floor(a / (np.pi / 12))
        out = tint(c, "#6f7d80", "#58656a")
        out *= (.94 + .12 * c.cell(14, k, np.floor(r / 2.2)))[..., None]
        c.image[:] = out
        for rr in (9.6, 11.8, 14.0):
            c.put(srgb("#b59a57"), (1 - step(.028, .05, np.abs(r - rr))) * .85)
        c.put(srgb("#4b575b"), (1 - step(.012, .03, np.abs((a / (np.pi / 12) + .5) % 1 - .5) * np.pi / 12 * r)) * (r < 14.6) * .8)
        rng = np.random.default_rng(9)
        stars = [(rng.uniform(9.9, 13.8), rng.uniform(-np.pi, np.pi), rng.uniform(.05, .13)) for _ in range(90)]
        pts = [(23 + p * np.cos(q), 18 + p * np.sin(q), s) for p, q, s in stars]
        for x, z, s in pts:
            i, j = int(x * PPM), int(z * PPM)
            box = np.s_[max(0, j - 4):j + 5, max(0, i - 4):i + 5]
            d = np.hypot(c.X[box] - x, c.Z[box] - z)
            c.image[box] += (srgb("#d9c37f") - c.image[box]) * ((1 - step(s * .6, s, d))[..., None])
        for k in range(0, 88, 3):                                                # 几条星座连线
            (x0, z0, _), (x1, z1, _) = pts[k], min(pts[:k] + pts[k + 1:], key=lambda q: (q[0] - pts[k][0]) ** 2 + (q[1] - pts[k][1]) ** 2)
            d = c.along([(x0, z0), (x1, z1)])[0]
            c.put(srgb("#b59a57"), (1 - step(.012, .03, d)) * .6)
    elif c.name == "obs2":
        c.image[:] = tiles(c, .45, "#74806f", "#66726a", .008, .05)
    elif c.name == "obs3":
        c.image[:] = tiles(c, .6, "#7b8182", "#747a7c", .014, .05, seam="#333a3c")
        vent = c.cell(15, np.floor(c.X / .6), np.floor(c.Z / .6)) > .9
        holes = (np.hypot((c.X * 14) % 1 - .5, (c.Z * 14) % 1 - .5) < .33)
        c.image[vent & holes] *= .45
    else:
        c.image[:] = cement(c, "#4a5452", "#343d3c", np.minimum(np.abs((r + 1.5) % 3 - 1.5), np.abs((a / (np.pi / 8) + .5) % 1 - .5) * np.pi / 8 * r))
        damp(c, c.noise(63, 3) * .7 + .3 - step(4, 14, r) * .1, .8)
    side = c.mask({"rect": [36, 14, 46, 22]}, {"rect": [0, 14, 10, 22]})
    if c.name != "obs4":
        wood = boards(c, .16, 1.8, ("#7a5d42", "#86674a", "#6c5239"), across=True)
        c.image += (wood - c.image) * side[..., None]
        worn(c, np.abs(r - 11.5), 1.3, 1.08)
    oil(c, 64, 34, .66)


def _conveyor(c, plan):
    """输料廊道：铆接钢板与水泥交替，墙边堆着水泥灰，走道踩出一条干净的。"""
    m = plan["conveyor"]
    c.image[:] = cement(c, "#7f7a70", "#5f5b53", np.abs((c.X + 1.5) % 3 - 1.5))
    for x0, z0, x1, z1 in ((24, 4, 36, 34), (43, 13, 58, 20), (65, 6, 77, 36)):
        coat = tiles(c, (2, 1), "#676560", "#5f5d59", .016, .07, .5)
        rivet = np.hypot((c.X % .5) - .25, (c.Z % 1) - .06) < .035
        coat[rivet] *= 1.3
        c.image += (coat - c.image) * c.mask({"rect": [x0, z0, x1, z1]})[..., None]
    dust = np.exp(-c.wall / .75) * .85 + step(.55, .8, c.noise(65, 2.4) * .6 + c.rough * .4) * .6
    for line in m["corridors"]:
        dust *= step(.35, 1.5, c.along(line)[0] + (c.rough - .5) * .8) * .7 + .3
    c.put(srgb("#aaa393"), np.clip(dust, 0, 1) * .8)
    for x, z in ((29, 11), (71, 19)):
        c.put(srgb("#b4ad9d"), (1 - step(1.2, 3.4, np.hypot(c.X - x, c.Z - z) + (c.rough - .5) * 1.6)) * .85)
    for b in m["belts"]:
        (x0, z), (x1, _) = b["from"], b["to"]
        edge = np.abs(np.abs(c.Z - z) - 1.15)
        c.put(srgb("#c9a13c"), (1 - step(.05, .07, edge)) * (c.X > x0) * (c.X < x1) * (((c.X + c.Z) % .8) < .4) * step(.3, .45, c.rough) * .8)
    oil(c, 66, 18)


def _soundstage(c, plan):
    """摄影棚：黑漆胶合板台面，走位胶带和轨道压痕；四间小屋各铺各的。"""
    c.image[:] = boards(c, 1.22, 2.44, ("#4d3f37", "#453932", "#54453c"), seam="#231c18")
    bare = step(.69, .8, c.noise(67, 1.3) * .6 + c.rough * .4)
    c.put(srgb("#8a6a4a"), bare * .7)
    rooms = ((0, 22, 9, 40, lambda: boards(c, .2, 2.2, ("#7a5c3e", "#86663f", "#6a4f36"))),
             (51, 22, 60, 40, lambda: tiles(c, .3, "#5e3a34", "#53332e", .012, .1)),
             (0, 0, 9, 18, lambda: tiles(c, .4, "#a49a86", "#5f5a53", .01, .06)),
             (51, 0, 60, 18, lambda: tiles(c, 1., "#4b4d49", "#454743", .012, .06)))
    for x0, z0, x1, z1, make in rooms:
        c.image += (make() - c.image) * c.mask({"rect": [x0, z0, x1, z1]})[..., None]
    stage = c.mask({"rect": [9.4, .4, 50.6, 39.6]})
    rng = np.random.default_rng(12)
    for k in range(34):                                                          # 走位标记
        x, z, t = rng.uniform(11, 49), rng.uniform(2, 38), rng.uniform(0, np.pi)
        i, j, n = int(x * PPM), int(z * PPM), 9
        box = np.s_[max(0, j - n):j + n, max(0, i - n):i + n]
        u, v = (c.X[box] - x) * np.cos(t) + (c.Z[box] - z) * np.sin(t), (c.Z[box] - z) * np.cos(t) - (c.X[box] - x) * np.sin(t)
        arm = ((np.abs(u) < .035) & (np.abs(v) < .3)) | ((np.abs(v) < .035) & (np.abs(u) < (.3 if k % 2 else .18)))
        c.image[box] += (srgb(("#d8c34a", "#d06a4c", "#e3ddc9", "#5aa0a5")[k % 4]) - c.image[box]) * (arm * .85)[..., None]
    for z in (12.6, 26.6):                                                       # 移动车轨压痕
        sway = np.abs(np.abs(c.Z - z - np.sin(c.X * .12) * .7) - .32)
        c.shade([.6, .6, .6], (1 - step(.025, .06, sway)) * stage * .8)
    for line in plan["soundstage"]["corridors"]:
        worn(c, c.along(line)[0], .9, 1.14)


# ---------------------------------------------------------------- 高度与主图
def heights(height, blocked, cell):
    """墙里、物件底下填最近的地面，再略微抹平台阶。"""
    if blocked.any() and not blocked.all():
        j, i = nd.distance_transform_edt(blocked, return_distances=False, return_indices=True)
        height = height[j, i]
    return height.reshape(height.shape[0] // cell, cell, -1, cell).mean((1, 3)).astype("<f2")


def main_floor():
    """主图楼内地面、坝顶、铺装：四像素一米，只画暗边、脏斑和坝顶两道车辙；外区与坝区的地皮另有整页的图，不走这里。"""
    w, h = MAIN
    flag, height = np.fromfile(SRC / "grid_flag.u8", "u1").reshape(h, w), np.fromfile(SRC / "grid_height.f32", "<f4").reshape(h, w)
    water = np.fromfile(SRC / "water_base.u8", "u1").reshape(h, w) > 0
    solid = ((flag & 1) > 0) & ~water
    gap = nd.distance_transform_edt(~solid) * .25
    out = 1 - .36 * np.exp(-np.maximum(gap - .12, 0) / .42)
    rng = np.random.default_rng(5)
    cloud = sum(nd.zoom(rng.random((h // s + 3, w // s + 3), "f4"), s, order=1)[:h, :w] * k for s, k in ((64, .4), (24, .35), (8, .25)))
    out *= 1 - .20 * step(.54, .68, cloud)
    out *= .97 + .06 * nd.gaussian_filter(rng.random((h, w), "f4"), .7)
    x, z = -248 + (np.arange(w) + .5) * .25, -410 + (np.arange(h) + .5) * .25
    crest = (np.abs(height - 10) < .06) & (x[None] > 34) & (x[None] < 206) & (z[:, None] > 146) & (z[:, None] < 160)
    lane = np.minimum(np.abs(z - 149.6), np.abs(z - 152.4))
    lane = np.minimum(np.abs(lane - .85), 9)[:, None]
    out *= 1 - .2 * crest * (1 - step(.15, .55, lane + (cloud - .5)))
    ground = np.fromfile(SRC / "terrain_height.f32", "<f4").reshape(h, w)
    # 离可走处三米以内用脚下的高度，再远回到地形
    j, i = nd.distance_transform_edt((flag & 1) > 0, return_distances=False, return_indices=True)
    far = nd.distance_transform_edt((flag & 1) > 0) * .25
    level = np.where(far < 3, height[j, i], ground)
    return np.repeat((np.clip(out, 0, 1.6) / 2)[..., None], 3, -1), level.reshape(h // 2, 2, w // 2, 2).mean((1, 3)).astype("<f2")


def layout():
    return json.loads(subprocess.run(["node", "-e", (
        "const L=require('./docs/design/moonwatch-dam/layout.js'),o={};for(const m of L.subMaps)o[m.id]={floors:m.floors,rooms:m.rooms,"
        "corridors:m.corridors,belts:m.belts,bores:m.bores,chambers:m.chambers,bounds:m.bounds};process.stdout.write(JSON.stringify(o))")],
        cwd=ROOT, capture_output=True, check=True).stdout)


def save(path, data, flip=True):
    data = np.clip(data, 0, 1)
    Image.fromarray(((data[::-1] if flip else data) * 255 + .5).astype("u1")).save(path, optimize=False, compress_level=4)


def job(name, plan, out):
    if name == "surface":
        save(out / "surface.png", surface())
    elif name == "main":
        floor, level = main_floor()
        save(out / "floor_main.png", floor)
        (out / "height_main.bin").write_bytes(level.tobytes())
    else:
        ratio, colour = paint(name, plan)
        save(out / ("floor_%s.png" % name), ratio)
        save(out / "preview" / (name + ".png"), colour)
        w, h, _ = REGIONS[name]
        flag = np.fromfile(SRC / ("grid_%s_flag.u8" % name), "u1").reshape(h, w)
        height = np.fromfile(SRC / ("grid_%s_height.f32" % name), "<f4").reshape(h, w)
        (out / ("height_%s.bin" % name)).write_bytes(heights(height, ~opened(name, (flag & 1) == 0), 2).tobytes())
    return name


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", default="")
    parser.add_argument("--out", default=str(OUT))
    parser.add_argument("--jobs", type=int, default=2)
    args = parser.parse_args()
    out = Path(args.out)
    (out / "preview").mkdir(parents=True, exist_ok=True)
    names = [n for n in args.only.split(",") if n] or ["surface", "main"] + list(REGIONS)
    plan = layout()
    plan["frame"] = plan["hall"]["bounds"][:2]
    with ProcessPoolExecutor(args.jobs) as pool:
        for name in pool.map(job, names, [plan] * len(names), [out] * len(names)):
            print("ok", name, flush=True)


if __name__ == "__main__":
    main()
