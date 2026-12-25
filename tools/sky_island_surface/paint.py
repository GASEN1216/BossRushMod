"""天空岛地表与植被贴图：全部由程序画，四边可拼，颜色对齐岛上原有的手绘底图。

  out/layers/<层号>_<名>_c.png   RGB 反照率、A 高度（地表各层按高低咬合用）
  out/layers/<层号>_<名>_n.png   RG 法线、B 光滑度、A 缝隙遮蔽
  out/noise.png                  R 云影、G 风、B 斑驳、A 细斑（各自独立，线性）
用法：python -X utf8 paint.py [--only 2,3] [--sheet 预览.jpg]
"""
import argparse
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numba
import numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

N = 1024


def band(seed, low, high, stretch=(1, 1), n=N):
    """频带噪声（周 / 图），均值 0、标准差 1。"""
    rng = np.random.default_rng(seed)
    fy, fx = np.meshgrid(np.fft.fftfreq(n) * n * stretch[1], np.fft.fftfreq(n) * n * stretch[0], indexing="ij")
    f = np.hypot(fx, fy)
    gain = np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2)
    gain[0, 0] = 0
    raw = np.fft.ifft2(np.fft.fft2(rng.standard_normal((n, n))) * gain).real
    return raw / raw.std()


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    t = np.asarray(t)[..., None] if np.ndim(t) == 2 else t
    return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t


def rgb(code):
    return np.array([int(code[i:i + 2], 16) for i in (1, 3, 5)], float) / 255


def lin(c):
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def cells(seed, side, k=2, jitter=1.0, relax=0, warp=None):
    """周期沃罗诺伊：前 k 近的距离（平均格距为 1）、最近点号、位移、到最近边界的真实距离。"""
    rng = np.random.default_rng(seed)
    gx, gy = np.meshgrid(np.arange(side), np.arange(side))
    pts = (np.stack([gx, gy], -1).reshape(-1, 2) + .5 + (rng.random((side * side, 2)) - .5) * jitter) / side
    yy, xx = np.mgrid[0:N, 0:N]
    q = (np.stack([xx, yy], -1).reshape(-1, 2) + .5) / N
    if warp is not None:
        q = q + np.stack([warp[0], warp[1]], -1).reshape(-1, 2) / side
    shifts = np.array([(i, j) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    for _ in range(relax):
        tree = cKDTree(np.concatenate([pts + s for s in shifts]))
        _, i = tree.query(q[::7])
        owner, near = i % len(pts), q[::7]
        base = np.concatenate([pts + s for s in shifts])[i]
        move = np.zeros_like(pts)
        count = np.bincount(owner, minlength=len(pts))
        for a in (0, 1):
            move[:, a] = np.bincount(owner, near[:, a] - base[:, a], minlength=len(pts)) / np.maximum(count, 1)
        pts = (pts + move) % 1
    wrapped = np.concatenate([pts + s for s in shifts])
    d, i = cKDTree(wrapped).query(q, k=list(range(1, max(k, 4) + 1)))
    first = wrapped[i[:, 0]]
    edge = np.full(len(q), 9.0)
    for j in range(1, max(k, 4)):
        other = wrapped[i[:, j]]
        axis = other - first
        length = np.linalg.norm(axis, axis=1)
        edge = np.minimum(edge, (((first + other) / 2 - q) * axis).sum(1) / np.maximum(length, 1e-9))
    return (d * side).reshape(N, N, -1), (i[:, 0] % len(pts)).reshape(N, N), ((q - first) * side).reshape(N, N, 2), (edge * side).reshape(N, N), len(pts)


@numba.njit(cache=True)
def strokes(rows, height, tone, ident, wide):
    """按给定笔画从下往上盖：一条略弯、两头收细的叶片。rows: x, y, 角度, 长, 半宽, 弯, 亮度, 起始高, 末端高, 号。"""
    n = height.shape[0]
    for r in range(rows.shape[0]):
        x, y, ang, length, half, bend, light, h0, h1, who = rows[r]
        steps = int(length * 1.5) + 2
        for s in range(steps):
            t = s / (steps - 1)
            a = ang + bend * t
            if s:
                x += np.cos(a) * length / (steps - 1)
                y += np.sin(a) * length / (steps - 1)
            w = half * (1.0 - t * t * .9) * min(1.0, .4 + t * 4)
            h = h0 + (h1 - h0) * t
            nx, ny = -np.sin(a), np.cos(a)
            reach = int(w + 1.5)
            for j in range(-reach, reach + 1):
                for i in range(-reach, reach + 1):
                    px, py = int(np.floor(x)) + i, int(np.floor(y)) + j
                    across = (px + .5 - x) * nx + (py + .5 - y) * ny
                    along = (px + .5 - x) * np.cos(a) + (py + .5 - y) * np.sin(a)
                    if abs(across) > w + .4 or abs(along) > .9:
                        continue
                    z = h + (1.0 - (across / (w + .5)) ** 2) * wide
                    qx, qy = px % n, py % n
                    if z > height[qy, qx]:
                        height[qy, qx] = z
                        tone[qy, qx] = light * (.5 + .5 * t)
                        ident[qy, qx] = who


def scatter(seed, count, length, half, bend, tone, lift, angle=None, spread=0.0):
    rng = np.random.default_rng(seed)
    r = np.empty((count, 10))
    r[:, 0:2] = rng.random((count, 2)) * N
    r[:, 2] = rng.random(count) * 2 * np.pi if angle is None else angle + rng.normal(0, spread, count)
    r[:, 3], r[:, 4] = rng.uniform(*length, count), rng.uniform(*half, count)
    r[:, 5], r[:, 6] = rng.normal(0, bend, count), rng.uniform(*tone, count)
    r[:, 7] = rng.uniform(lift[0], lift[0] + (lift[1] - lift[0]) * .6, count)
    r[:, 8] = r[:, 7] + rng.uniform(.2, .8, count) * (lift[1] - lift[0])
    r[:, 9] = rng.random(count)
    return r[np.argsort(r[:, 7])]


def finish(color, height, bump, smooth, soften=.6, pit=6.0):
    """颜色（sRGB 0..1）、高度（像素为单位）→ 两张图。遮蔽由高度和它的模糊之差得出。"""
    h = nd.gaussian_filter(height, soften, mode="wrap")
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5 * bump
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5 * bump
    l = np.sqrt(dx * dx + dy * dy + 1)
    ao = np.clip(1 - np.maximum(nd.gaussian_filter(h, 9, mode="wrap") - h, 0) / pit, .25, 1)
    low, high = np.percentile(height, .5), np.percentile(height, 99.5)
    a = np.concatenate([np.clip(color, 0, 1), np.clip((height - low) / (high - low), 0, 1)[..., None]], -1)
    b = np.stack([.5 - dx / l * .5, .5 - dy / l * .5, np.clip(smooth, 0, 1), ao], -1)
    return [(np.clip(x, 0, 1) * 255 + .5).astype(np.uint8) for x in (a, b)]


def soil_base(seed, dark, light, pebble_share=.72):
    """踩实的土：细砂、坑洼、半埋的石子。返回颜色、高度、石子遮罩。"""
    sand, dimple, blot = band(seed, 90, 330), band(seed + 1, 5, 18), band(seed + 2, 2, 7)
    crumb = np.maximum(band(seed + 3, 30, 90), 0)
    _, i, off, _, n = cells(seed + 4, 44, 1)
    _, j, off2, _, m = cells(seed + 6, 118, 1)
    rng = np.random.default_rng(seed + 5)
    size, pick = rng.uniform(.12, .34, n)[i], rng.random(n)[i]
    r = np.hypot(off[..., 0], off[..., 1] * rng.uniform(.8, 1.35, n)[i])
    stone = np.sqrt(np.clip(1 - (r / size) ** 2, 0, 1)) * (pick > pebble_share)
    # 细砾：多而小，一粒一个深浅
    small = rng.uniform(.10, .30, m)[j]
    grit = np.sqrt(np.clip(1 - (np.hypot(off2[..., 0], off2[..., 1] * rng.uniform(.7, 1.4, m)[j]) / small) ** 2, 0, 1)) * (rng.random(m)[j] > .52)
    crack = (1 - step(.006, .05, np.abs(band(seed + 7, 5, 16) + .35 * band(seed + 8, 16, 60)))) * step(.35, 1.2, band(seed + 9, 3, 9))
    height = dimple * 1.0 + crumb * 1.3 + sand * .5 + stone * 5 * (size / .25) + grit * 1.8 - crack * 1.6
    t = np.clip(.5 + sand * .11 + dimple * .045 + blot * .06 + crumb * .12 - crack * .30 + grit * (rng.random(m)[j] - .35) * .55, 0, 1)
    color = mix(dark, light, t)
    grey = mix(rgb("#8d7f68"), rgb("#c9b996"), rng.random(n)[i])
    ring = nd.gaussian_filter((stone > 0).astype(float), 2.2, mode="wrap") * (stone <= 0)
    color = mix(color, grey * (.72 + .36 * stone[..., None]), (stone > .02) * 1.0) * (1 - .38 * ring[..., None])
    return color, height, stone


# ---------------------------------------------------------------- 地表各层
def meadow():
    """草根底下那层：压着的短草、三叶草、露出来的暗土。"""
    height, tone, who = np.full((N, N), -3.0), np.full((N, N), -1.0), np.zeros((N, N))
    lean = band(11, 2, 6)
    for args in ((12, 15000, (12, 30), (1.0, 1.9), .5, (.05, .55), (0, 4)), (13, 12000, (12, 34), (.9, 1.7), .6, (.35, 1.0), (3, 8))):
        rows = scatter(*args)
        rows[:, 2] = rows[:, 2] * .55 + lean[rows[:, 1].astype(int) % N, rows[:, 0].astype(int) % N]
        strokes(rows, height, tone, who, 1.2)
    # 三叶草：三片圆叶挨着
    rng = np.random.default_rng(14)
    where = band(15, 3, 9)
    leaf = []
    for _ in range(5200):
        x, y = rng.random(2) * N
        if where[int(y), int(x)] < .55:
            continue
        a, s, l, h = rng.random() * 6.28, rng.uniform(3.2, 5.6), rng.uniform(.45, 1.05), rng.uniform(7, 11)
        for k in range(3):
            leaf.append((x + np.cos(a + k * 2.094) * s * .5, y + np.sin(a + k * 2.094) * s * .5, a + k * 2.094, s, s * .55, 0, l, h, h + .5, 2 + rng.random()))
    strokes(np.array(leaf), height, tone, who, 1.6)
    bare = tone < 0
    t = np.clip(tone, 0, 1) + band(16, 3, 10) * .10
    grass = mix(rgb("#3f5226"), rgb("#8ea24c"), np.clip(t, 0, 1))
    grass = mix(grass, rgb("#a89a52"), np.clip((who % 1 > .86) * .55 * t, 0, 1))
    grass = mix(grass, mix(rgb("#4b6630"), rgb("#93b05a"), np.clip(t, 0, 1)), (who >= 2) * .9)
    color = mix(grass, rgb("#4a3b27"), bare * 1.0)
    return finish(color, height, .34, .10 + .10 * t, .5, 7)


def dirt():
    color, height, stone = soil_base(21, rgb("#7f6c4e"), rgb("#b7a27c"))
    # 枯草屑和碎叶
    h, tone, who = np.full((N, N), -9.0), np.zeros((N, N)), np.zeros((N, N))
    strokes(scatter(27, 520, (8, 26), (.6, 1.3), .5, (.3, 1), (0, 2)), h, tone, who, .8)
    bit = h > -8
    color = mix(color, mix(rgb("#8a7a45"), rgb("#d0b878"), tone), bit * .75)
    return finish(color, height + bit * 1.3, .42, .10 + stone * .10, .6, 7)


def flags():
    """不规则铺路石：石缝有宽有窄，里面土、细砂、苔各占一段；石面有磕角、风化和深浅差。"""
    wob = (band(31, 8, 30) * .022, band(32, 8, 30) * .022)
    d, i, off, edge, n = cells(33, 8, 2, 1.0, 1, wob)
    rng = np.random.default_rng(34)
    chip = band(35, 26, 90)
    loose = step(-.5, 1.5, band(48, 1.5, 5)) * .034           # 有的地方石头挤着，有的地方松开了
    gap = edge + chip * .006 - .018 - loose - rng.uniform(0, .020, n)[i] - step(.2, .55, d[..., 0]) * .012
    body = step(.0, .035, gap)
    round_ = 1 - np.exp(-np.maximum(gap, 0) / .055)
    tilt = rng.normal(0, 1, (n, 2))
    grain, pit = band(36, 60, 260), np.minimum(band(37, 26, 90) + .9, 0)
    vein = 1 - step(.015, .09, np.abs(band(38, 3, 9) + .3 * band(39, 9, 30)))
    vein *= step(.7, 1.5, band(40, 2, 6))
    stone_h = round_ * 9 + (off * tilt[i]).sum(-1) * 3.2 + rng.uniform(-1.5, 1.5, n)[i] + grain * .45 + pit * 2.2 + band(41, 6, 20) * .8 - vein * 2.4
    earth, earth_h, _ = soil_base(42, rgb("#5e5039"), rgb("#9b8762"), .8)
    moss = step(.15, 1.0, band(43, 2, 9) + .45 * band(44, 30, 90)) * .85
    joint = mix(earth, mix(rgb("#4b5531"), rgb("#7f8a4c"), np.clip(.5 + band(45, 60, 220) * .25, 0, 1)), moss)
    tone = rng.normal(0, 1, n)[i]
    warm = rng.random(n)[i]
    t = np.clip(.55 + tone * .13 + band(46, 3, 12) * .07 + grain * .035 + pit * .10, 0, 1)
    stone = mix(mix(rgb("#a08c69"), rgb("#8f8b78"), warm * .7), mix(rgb("#e3d3ab"), rgb("#d3cdb6"), warm * .7), t)
    stone = stone * (1 - .18 * vein[..., None]) * (1 + (.10 * np.exp(-np.maximum(gap, 0) / .03) * step(.0, .02, gap))[..., None])
    stain = step(.4, 1.6, band(47, 5, 20)) * step(.35, .0, gap)
    stone = mix(stone, rgb("#7b8250"), stain * .45)
    color = mix(joint, stone, body)
    height = earth_h * .35 + body * (6 + stone_h) + moss * (1 - body) * 1.6
    return finish(color, height, .36, .10 + body * (.16 + tone * .03), .7, 9)


def field():
    """起垄的地：六道垄（顺 x 方向），垄面碎土块，沟里发暗。"""
    yy = (np.arange(N) / N)[:, None] * 6 + band(51, 2, 7) * .05
    ridge = .5 - .5 * np.cos(yy * 2 * np.pi)
    ridge = step(.08, .8, ridge) + band(52, 3, 10) * .04
    d, i, _, edge, n = cells(53, 34, 2)
    d2, j, _, edge2, m = cells(54, 90, 2)
    rng = np.random.default_rng(55)
    clod = np.sqrt(np.clip(1 - (d[..., 0] / .74) ** 2, 0, 1)) * rng.random(n)[i]
    crumb = np.sqrt(np.clip(1 - (d2[..., 0] / .74) ** 2, 0, 1)) * rng.random(m)[j]
    height = ridge * 17 + clod * 7 + crumb * 3 + band(56, 80, 300) * .4
    t = np.clip(.10 + ridge * .42 + clod * .30 + crumb * .18 + band(57, 2, 8) * .06, 0, 1)
    color = mix(rgb("#3c2a1c"), rgb("#94704a"), t)
    h, tone, who = np.full((N, N), -9.0), np.zeros((N, N)), np.zeros((N, N))
    strokes(scatter(58, 900, (10, 34), (.6, 1.2), .3, (.4, 1), (0, 2), 0.0, .7), h, tone, who, .8)
    color = mix(color, mix(rgb("#8d7540"), rgb("#d9bf7c"), tone), (h > -8) * .7)
    return finish(color, height, .30, .08 + .04 * t, .8, 10)


def litter():
    """树下的落叶：一片压一片，底下是腐土。"""
    earth, eh, _ = soil_base(61, rgb("#3f3120"), rgb("#6f5637"), .93)
    height, tone, who = np.full((N, N), -9.0), np.zeros((N, N)), np.zeros((N, N))
    for args in ((62, 2300, (13, 26), (3.4, 6.4), .5, (.05, .7), (0, 5)), (63, 1100, (12, 24), (3.0, 5.6), .6, (.35, 1.0), (4, 9))):
        strokes(scatter(*args), height, tone, who, 2.2)
    leaf = height > -8
    ramp_a, ramp_b = mix(rgb("#5c4022"), rgb("#6d6a2c"), np.clip(who * 1.6 - .5, 0, 1)), mix(rgb("#b88442"), rgb("#a9a652"), np.clip(who * 1.6 - .5, 0, 1))
    color = mix(earth, ramp_a * (1 - tone[..., None]) + ramp_b * tone[..., None], leaf * 1.0)
    return finish(color, np.where(leaf, height + 4, eh * .5), .34, .12 + leaf * .10, .6, 7)


def grain():
    """石面本身（没有石缝）：一片一个方向的凿痕、麻点、磕口、发丝裂、几块地衣。广场、崖顶、石构件叠它。"""
    fine, cloud, blot = band(71, 90, 330), band(72, 5, 16), band(73, 2, 6)
    # 凿痕
    _, patch, _, _, n = cells(170, 7, 2, 1.0, 1, (band(171, 6, 24) * .06, band(172, 6, 24) * .06))
    turn = np.random.default_rng(173).random(n) * np.pi
    rows = scatter(174, 5600, (10, 34), (.6, 1.5), .10, (.15, 1.0), (0, 2))
    rows[:, 2] = turn[patch[rows[:, 1].astype(int) % N, rows[:, 0].astype(int) % N]] + np.random.default_rng(175).normal(0, .13, len(rows))
    mark, tone, who = np.full((N, N), -9.0), np.zeros((N, N)), np.zeros((N, N))
    strokes(rows, mark, tone, who, .8)
    cut = nd.gaussian_filter((mark > -8) * tone, .6, mode="wrap")
    pit = np.minimum(band(74, 40, 150) + 1.25, 0)
    chip = step(1.15, 1.45, band(176, 9, 34) + .35 * band(177, 40, 130))
    crack = 1 - step(.008, .045, np.abs(band(75, 2, 7) + .28 * band(76, 8, 28)))
    crack *= step(.1, .8, band(77, 2, 5))
    # 地衣：圆圆的一块块，边上清楚
    d, i, _, _, m = cells(178, 9, 1, 1.0, 0, (band(179, 14, 60) * .07, band(180, 14, 60) * .07))
    rng = np.random.default_rng(181)
    size, pick, hue = rng.uniform(.10, .34, m)[i], rng.random(m)[i], rng.random(m)[i]
    lichen = step(size, size - .035, d[..., 0]) * (pick > .66) * step(-1.6, -.4, band(182, 30, 110) + d[..., 0] / size * 1.2 - .6)
    height = fine * .55 + cloud * .5 + pit * 2.6 - cut * 1.9 - chip * 4.2 - crack * 3.0 + lichen * .8
    t = np.clip(.68 + fine * .055 + cloud * .030 + blot * .030 + pit * .17 - cut * .15 - chip * .13 - crack * .34, 0, 1)
    color = mix(rgb("#8a7a5c"), rgb("#e2d4b0"), t)
    spot = mix(rgb("#a9a884"), rgb("#c9a75c"), step(.86, .90, hue)) * (.80 + .22 * t[..., None])
    color = mix(color, spot, lichen * .34)
    return finish(color, height, .55, .20 + pit * .06 - lichen * .06, .45, 6)


def cliff():
    """崖壁：一层层错开的岩块。硬层凸出成檐，软层缩进去，块与块之间是节理缝，每块朝向略有不同。"""
    rng = np.random.default_rng(101)
    yy, xx = np.mgrid[0:N, 0:N].astype(float)
    y = (yy + band(102, 2, 6) * 20 + band(103, 6, 22) * 8 + band(104, 24, 80) * .9) % N
    x = xx + band(113, 3, 9) * 22 + band(114, 12, 40) * 2.4
    cuts = np.concatenate([[0], np.cumsum(rng.uniform(38, 128, 40))])
    cuts = cuts[cuts < N - 38]
    n = len(cuts)
    ends = np.append(cuts[1:], N)
    row = np.searchsorted(cuts, y, side="right") - 1
    hard_, tint = rng.random(n), rng.random(n)
    to_x, block, off_x, wide = np.zeros((N, N)), np.zeros((N, N)), np.zeros((N, N)), np.ones((N, N))
    tilt = np.zeros((N, N, 2))
    for r in range(n):
        inside = row == r
        thick = ends[r] - cuts[r]
        joints = np.cumsum(rng.uniform(.9, 3.2, 60) * thick)
        count = max(2, int(np.searchsorted(joints, N)))
        joints = np.concatenate([[0], joints[:count]]) * N / joints[count - 1] if count else np.array([0, N])
        joints = np.unique(np.clip(joints, 0, N))
        px = (x[inside] + rng.random() * N) % N
        k = np.clip(np.searchsorted(joints, px, side="right") - 1, 0, len(joints) - 2)
        to_x[inside] = np.minimum(px - joints[k], joints[k + 1] - px)
        wide[inside] = joints[k + 1] - joints[k]
        off_x[inside] = (px - (joints[k] + joints[k + 1]) / 2) / (joints[k + 1] - joints[k])
        block[inside] = rng.random(len(joints))[k]
        tilt[inside] = rng.normal(0, 1, (len(joints), 2))[k]
    low, high = cuts[row], ends[row]
    v = (y - low) / (high - low)
    hardness, tone = hard_[row], tint[row]
    to_y = np.minimum(y - low, high - y)
    edge = np.minimum(to_x, to_y) + band(115, 30, 110) * .5
    soft = 1 - np.exp(-np.maximum(edge, 0) / 11)
    seam = step(3.0, .3, edge) * (.45 + .55 * step(-.4, .9, band(116, 3, 12)))
    gully = np.maximum(band(117, 6, 26, (.25, 1)), 0) * .8
    fine, chip = band(108, 80, 300), np.minimum(band(109, 22, 80) + 1.1, 0)
    lam = np.sin(v * (5 + hardness * 14) + band(110, 3, 12) * 1.2) * (1 - hardness)
    height = hardness * 16 + (block - .5) * 13 + soft * 9 + off_x * tilt[..., 0] * 6 + (v - .5) * (tilt[..., 1] * 4 - 5) + lam * 1.6 + chip * 2.4 + fine * .35 - seam * 5 - gully * 4
    t = np.clip(.46 + .16 * hardness + (block - .5) * .26 + lam * .05 + chip * .10 + fine * .015 + (soft - .7) * .30 - seam * .16 - gully * .10 - (v - .5) * .20, 0, 1)
    color = mix(mix(rgb("#6b4f35"), rgb("#5f564a"), tone), mix(rgb("#e6c592"), rgb("#d9cbb0"), tone), t)
    color = mix(color, color * np.array([1.12, .88, .70]), step(.6, .95, tone) * .45)
    moss = step(.5, 1.5, band(111, 3, 14) + .5 * band(112, 30, 90)) * step(.42, .05, v)
    color = mix(color, rgb("#6f7f3c") * (.65 + .6 * t[..., None]), moss * .65)
    return finish(color, height, .30, .10 + .10 * hardness * soft, .8, 13)


def bark():
    """老树皮：竖长的裂片左右错开、互相咬着，片面鼓、一边微微翻起，深沟曲曲折折连成网；片面上是细纤维和几道横裂。
    棱上被日头晒得发灰，沟里发黑，背阴处几块苔藓、几点地衣。一张 1.6 米宽、2.6 米高。"""
    nx, ny = 11, 4
    rng = np.random.default_rng(138)
    gx, gy = np.meshgrid(np.arange(nx), np.arange(ny))
    pts = np.stack([gx + .5 + (gy % 2) * .5 + rng.uniform(-.34, .34, gx.shape), gy + .5 + rng.uniform(-.42, .42, gx.shape)], -1).reshape(-1, 2)
    around = np.concatenate([pts + (i * nx, j * ny) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    yy, xx = np.mgrid[0:N, 0:N].astype(float)
    x = (xx + .5) / N * nx + band(122, 1.5, 6, (1, .6)) * .20 + band(123, 6, 24, (.8, .5)) * .085 + band(124, 30, 110) * .022
    y = (yy + .5) / N * ny + band(125, 3, 14) * .10
    q = np.stack([x, y], -1).reshape(-1, 2)
    _, i = cKDTree(around).query(q, k=[1, 2, 3, 4])
    first, edge = around[i[:, 0]], np.full(len(q), 9.0)
    for k in range(1, 4):
        other = around[i[:, k]]
        edge = np.minimum(edge, (((first + other) / 2 - q) * (other - first)).sum(1) / np.linalg.norm(other - first, axis=1))
    who, off = (i[:, 0] % len(pts)).reshape(N, N), (q - first).reshape(N, N, 2)
    edge = edge.reshape(N, N) + band(126, 40, 160, (.5, 1)) * .018
    lift, hue, old = rng.uniform(-1, 1, len(pts))[who], rng.random(len(pts))[who], rng.random(len(pts))[who]
    wide = .045 + .035 * band(127, 2, 8)                       # 沟有宽有窄，窄处几乎合上
    furrow = step(np.clip(wide, .0, .12) + .06, np.clip(wide, .0, .12) - .03, edge)
    dome = 1 - np.exp(-np.maximum(edge, 0) / .15)
    fibre, thread = band(128, 26, 110, (.16, 1)), band(129, 110, 400, (.22, 1))
    split = (1 - step(.02, .11, np.abs(band(130, 5, 18, (3.2, 1))))) * step(.35, 1.2, band(131, 3, 9)) * (1 - furrow)
    chip = np.minimum(band(132, 14, 50) + 1.35, 0)
    height = dome * 12 + off[..., 0] * lift * 5 + (old - .5) * 5 + fibre * 1.5 + thread * .6 - split * 4 + chip * 3.2 - furrow * 7
    t = np.clip(.24 + .44 * dome + off[..., 0] * lift * .16 + (hue - .5) * .11 + fibre * .075 + thread * .035 + chip * .12 - split * .24 - furrow * .24 + band(133, 2, 7) * .045, 0, 1)
    color = mix(mix(rgb("#2b1f15"), rgb("#6b523c"), step(0, .52, t)), rgb("#ab9071"), step(.46, 1.0, t))
    grey = mix(rgb("#5b5148"), rgb("#aaa091"), t)
    color = mix(color, grey, np.clip(.18 + step(.45, .95, old) * .16 + band(134, 2, 8) * .12, 0, .5))
    spot = step(.10, .02, np.abs(band(135, 12, 44) - 1.75) - .28) * (1 - furrow)
    color = mix(color, rgb("#a3a88b") * (.62 + .5 * t[..., None]), spot * .50)
    moss = step(1.25, 2.5, band(136, 2, 8) + .55 * band(137, 34, 120) + furrow * .5)
    color = mix(color, mix(rgb("#353d1e"), rgb("#76804a"), t), moss * .62)
    return finish(color, height, .42, .07 + .06 * t * (1 - moss), .7, 10)


def wood():
    """木面：纤维顺 x 方向，几处木节把纹理挤弯，干裂的细缝，一缕深一缕浅。桥板、栏杆、桌椅都用它（颜色另乘）。"""
    rng = np.random.default_rng(141)
    yy, xx = np.mgrid[0:N, 0:N].astype(float)
    y = yy + band(142, 1.2, 4, (1, .6)) * 11 + band(143, 4, 14, (1.6, 1)) * 2.2
    eye = np.zeros((N, N))
    for _ in range(11):
        cx, cy = rng.random(2) * N
        far, b = rng.uniform(44, 96), rng.uniform(9, 19)
        dx, dy = (xx - cx + N / 2) % N - N / 2, (y - cy + N / 2) % N - N / 2
        g = b * np.exp(-(dx / far) ** 2)
        y -= dy * g * g / (dy * dy + g * g + 1e-6)              # 纹理绕着木节走
        r = np.hypot(dx / 1.5, dy) / b
        eye = np.maximum(eye, np.clip(1.15 - r, 0, 1) * (.72 + .28 * np.cos(r * 15)))
    at = lambda f: nd.map_coordinates(f, [y % N, xx], order=1, mode="grid-wrap")
    strand, fibre, blot = at(band(144, 14, 80, (20, 1))), at(band(145, 90, 420, (26, 1))), at(band(146, 2, 9, (3.5, 1)))
    line = at(band(147, 8, 26, (30, 1)))
    crack = (1 - step(.0, .10, np.abs(line - .9))) * step(.35, 1.1, band(148, 2, 7, (1.6, 1)))
    dent = np.minimum(band(149, 20, 70) + 1.7, 0)
    height = strand * 1.0 + fibre * .9 - crack * 7 + dent * 2.2 - eye * 1.2
    t = np.clip(.56 + strand * .10 + fibre * .055 + blot * .085 + dent * .05 - crack * .42 - eye * .34, 0, 1)
    color = mix(rgb("#553c28"), rgb("#b8956b"), t)
    grey = color.mean(-1, keepdims=True) * np.array([1.06, 1.0, .90])
    color = mix(color, grey, np.clip(.34 + .16 * blot, 0, .7))  # 日晒雨淋，发灰
    return finish(color, height, .55, .20 + .05 * t - .12 * crack, .5, 7)


def canvas():
    """帆布：经纬线、粗纱结、绷出来的长褶子、晒褪的斑和一圈圈水渍。底色近白，颜色另乘；U 顺着布幅。"""
    yy, xx = np.mgrid[0:N, 0:N].astype(float)
    sag = band(161, 2, 8) * 1.3
    warp_, weft = np.sin((xx + sag) * 2 * np.pi / 4), np.sin((yy - sag) * 2 * np.pi / 4)
    weave = np.maximum(warp_, weft) * .5 + band(162, 90, 420, (22, 1)) * .35 + band(163, 90, 420, (1, 22)) * .35
    soft = band(164, 2, 7, (2.4, 1))
    fold = 1 - step(.0, .55, np.abs(band(165, 1.5, 4, (3.0, 1)) + .05 * band(166, 7, 20)))          # 褶脊
    fine = 1 - step(.0, .30, np.abs(band(167, 3, 8, (1, 2.6)) + .04 * band(168, 14, 40)))
    fine *= step(.0, 1.2, band(169, 2, 6))
    height = soft * 5.5 + fold * 5.0 + fine * 2.6 + weave * .55
    wet = band(170, 2, 6) + .30 * band(171, 6, 24)
    rim = np.exp(-((wet - .95) / .09) ** 2)                                                       # 水渍的边
    t = np.clip(.60 + soft * .045 + fold * .05 + weave * .040 + band(172, 1.5, 5) * .06 - step(.95, 1.4, wet) * .10 - rim * .12, 0, 1)
    color = mix(rgb("#8f8672"), rgb("#e6dfcd"), t)
    return finish(color, height, .30, .08 + .04 * t, .6, 14)


LAYERS = [meadow, dirt, flags, field, litter, grain, cliff, bark, wood, canvas]


def noise():
    out = [band(81, 2, 9) * .16 + band(82, 9, 30) * .05, band(83, 3, 12) * .17 + band(84, 12, 40) * .04, band(85, 2, 12) * .15 + band(86, 12, 60) * .05, band(87, 24, 110) * .2]
    return (np.clip(np.stack(out, -1) + .5, 0, 1) * 255 + .5).astype(np.uint8)


def write(k):
    a, b = LAYERS[k]()
    folder = geo.OUT / "layers"
    folder.mkdir(parents=True, exist_ok=True)
    stem = "%d_%s" % (k, LAYERS[k].__name__)
    Image.fromarray(a).save(folder / (stem + "_c.png"))
    Image.fromarray(b).save(folder / (stem + "_n.png"))
    return k


def preview(path, light=(-.5, .55, .67)):
    l = np.array(light) / np.linalg.norm(light)
    tiles = []
    for k, f in enumerate(LAYERS):
        stem = "%d_%s" % (k, f.__name__)
        a, b = (np.asarray(Image.open(geo.OUT / "layers" / (stem + s)), float) / 255 for s in ("_c.png", "_n.png"))
        nx, ny = b[..., 0] * 2 - 1, b[..., 1] * 2 - 1
        nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
        lit = (np.clip(nx * l[0] - ny * l[1] + nz * l[2], 0, 1) * 1.15 + .28) * (.4 + .6 * b[..., 3])
        tiles.append((srgb(lin(a[..., :3]) * lit[..., None]) * 255).astype(np.uint8)[::1])
    tiles += [np.zeros_like(tiles[0])] * (-len(tiles) % 4)
    Image.fromarray(np.vstack([np.hstack(tiles[k:k + 4]) for k in range(0, len(tiles), 4)])).resize((2048, 512 * (len(tiles) // 4)), Image.LANCZOS).save(path, quality=90)


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("--only")
    p.add_argument("--sheet")
    a = p.parse_args()
    which = [int(x) for x in a.only.split(",")] if a.only else list(range(len(LAYERS)))
    with ProcessPoolExecutor(3) as pool:
        for k in pool.map(write, which):
            print("layer", k, LAYERS[k].__name__, flush=True)
    if not a.only:
        Image.fromarray(noise()).save(geo.OUT / "noise.png")
    if a.sheet:
        preview(a.sheet)
