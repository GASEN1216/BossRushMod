"""望月川材质库：写出 ArtSource/Moonwatch/surface/out/materials/<层号>_<名>.png，512×512 RGBA，四边可拼。

出击包里的件大多是一块纯色加硬棱边，官方光照接上以后还是像塑料。这里给每类材质画一张能平铺的细节图：
  R 明暗（0.5 居中，着色器乘到底色上，所以不改颜色）  G B 法线 xy（0.5 居中）  A 光滑度起伏（0.5 居中）
着色器（ArtSource/Moonwatch/surface/MoonwatchSurface.shader v11）按顶点里写的类别取层；每米几张、强度多少写在
Moonwatch/MoonwatchSurface.cs 的 Looks 表里，改观感先改那张表，纹样本身不对再改这里。
镜头固定俯视，1080p 下一个像素约 1.5 厘米：512 像素铺 3–5 米正好一比一，再细没人看得见，只会闪。
用法：python -X utf8 tools/build_moonwatch_materials.py [--only 3,6] [--sheet 预览.png]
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

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "ArtSource/Moonwatch/surface/out/materials"
N = 512


# ---------------------------------------------------------------- 工具：全部周期化
def band(seed, low, high, stretch=(1, 1)):
    """频带噪声（周 / 图），均值 0、标准差 1；stretch 大的方向被拉长。"""
    rng = np.random.default_rng(seed)
    fy, fx = np.meshgrid(np.fft.fftfreq(N) * N * stretch[1], np.fft.fftfreq(N) * N * stretch[0], indexing="ij")
    f = np.hypot(fx, fy)
    gain = np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2)
    gain[0, 0] = 0
    raw = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * gain).real
    return (raw / raw.std()).astype("f4")


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def unit(v):
    return (v - v.min()) / (v.max() - v.min())


def cells(seed, count, k=2, jitter=1.0):
    """周期沃罗诺伊：前 k 近的距离（以平均格距为 1）、最近点编号、到最近点的位移。"""
    rng = np.random.default_rng(seed)
    side = int(round(count ** .5))
    gx, gy = np.meshgrid(np.arange(side), np.arange(side))
    pts = (np.stack([gx, gy], -1).reshape(-1, 2) + .5 + (rng.random((side * side, 2)) - .5) * jitter) / side
    wrapped = np.concatenate([pts + (i, j) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    yy, xx = np.mgrid[0:N, 0:N]
    q = (np.stack([xx, yy], -1).reshape(-1, 2) + .5) / N
    d, i = cKDTree(wrapped).query(q, k=list(range(1, k + 1)))
    near = i[:, 0]
    off = (q - wrapped[near]).reshape(N, N, 2) * side
    return (d * side).reshape(N, N, k).astype("f4"), (near % len(pts)).reshape(N, N), off.astype("f4"), len(pts)


def pebbles(luma, height, gap, seed, count, low, high, share, lift, vary, thick=None, rough=0.0):
    """往已有的地面上再撒一层石子：长圆、各转各的方向，压着下面一层，脚下带一圈阴影。

    low / high 是半径（以格距为 1，过 .62 会被邻格切到）；share 是留下的比例，给了 thick 就跟着它疏密不匀；rough 让轮廓坑坑洼洼（土块）。"""
    _, i, off, n = cells(seed, count, 1, .9)
    rng = np.random.default_rng(seed + 1000)
    turn, long, thin = rng.uniform(0, np.pi, n)[i], rng.uniform(low, high, n)[i], rng.uniform(.62, 1, n)[i]
    c, s = np.cos(turn), np.sin(turn)
    u, v = (off[..., 0] * c + off[..., 1] * s) / long, (off[..., 1] * c - off[..., 0] * s) / (long * thin)
    keep = rng.random(n)[i]
    keep = keep < (share if thick is None else share + thick * .16)
    reach = np.abs(u) ** 2.4 + np.abs(v) ** 2.4
    if rough:
        reach = reach + band(seed + 2000, 14, 60) * rough
    dome = np.sqrt(np.clip(1 - reach, 0, 1)) * keep
    on = step(0, .22, dome)
    foot = nd.gaussian_filter(on, 2.2, mode="wrap") * (1 - on)
    tone = rng.normal(0, 1, n)[i] * vary + (dome - .6) * .07 + v * rng.normal(0, .05, n)[i]
    tilt = rng.normal(0, .55, (n, 2))[i]
    top = (np.sqrt(dome) + off[..., 0] * tilt[..., 0] + off[..., 1] * tilt[..., 1]) * lift
    luma = (luma - foot * .30) * (1 - on) + tone * on
    height = height * (1 - on) + (height * .35 + top) * on
    return luma, height, gap * (1 - on)


def slopes(height, strength):
    """高度（像素为单位的起伏）→ 法线 xy。"""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * .5 * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * .5 * strength
    length = np.sqrt(dx * dx + dy * dy + 1)
    return -dx / length, -dy / length


def pack(luma, height, bump, smooth, soften=0.0):
    """luma、smooth 以 0 居中（±0.5）；height 任意单位，bump 是法线强度。"""
    if soften:
        height = nd.gaussian_filter(height, soften, mode="wrap")
    nx, ny = slopes(height, bump)
    luma = luma - luma.mean()
    smooth = smooth - smooth.mean()
    out = np.stack([.5 + luma, .5 + nx * .5, .5 + ny * .5, .5 + smooth], -1)
    return np.clip(np.rint(out * 255), 0, 255).astype("u1")


@numba.njit(cache=True)
def strokes(rows, height, luma, wide):
    """按给定笔画从下往上盖：每笔一条略弯、两头收细的叶片。rows: x, y, 角度, 长, 半宽, 弯, 亮度, 起始高, 末端高。"""
    n = height.shape[0]
    for r in range(rows.shape[0]):
        x, y, ang, length, half, bend, tone, h0, h1 = rows[r]
        steps = int(length * 1.6) + 2
        for s in range(steps):
            t = s / (steps - 1)
            a = ang + bend * t
            if s:
                x += np.cos(a) * length / (steps - 1)
                y += np.sin(a) * length / (steps - 1)
            w = half * (1.0 - t * t * .85) * min(1.0, .45 + t * 4)
            h = h0 + (h1 - h0) * t
            nx, ny = -np.sin(a), np.cos(a)
            reach = int(w + 1.5)
            for j in range(-reach, reach + 1):
                for i in range(-reach, reach + 1):
                    px, py = int(np.floor(x)) + i, int(np.floor(y)) + j
                    across = (px + .5 - x) * nx + (py + .5 - y) * ny
                    if abs(across) > w + .5:
                        continue
                    along = (px + .5 - x) * np.cos(a) + (py + .5 - y) * np.sin(a)
                    if abs(along) > 1.0:
                        continue
                    # 横截面拱起，中脉略低：法线从叶片两侧翻开
                    z = h + (1.0 - (across / (w + .5)) ** 2) * wide
                    qx, qy = px % n, py % n
                    if z > height[qy, qx]:
                        height[qy, qx] = z
                        luma[qy, qx] = tone * (.45 + .55 * t)


def scatter(seed, count, angle, spread, length, half, bend, tone=(-.5, .5), lift=(0, 1), low=0.0):
    rng = np.random.default_rng(seed)
    rows = np.empty((count, 9))
    rows[:, 0:2] = rng.random((count, 2)) * N
    rows[:, 2] = angle + rng.normal(0, 1, count) * spread if spread < 3 else rng.random(count) * 2 * np.pi
    rows[:, 3] = rng.uniform(*length, count)
    rows[:, 4] = rng.uniform(*half, count)
    rows[:, 5] = rng.normal(0, bend, count)
    rows[:, 6] = rng.uniform(*tone, count)
    rows[:, 7] = rng.uniform(lift[0], lift[0] + (lift[1] - lift[0]) * .6, count) + low
    rows[:, 8] = rows[:, 7] + rng.uniform(.2, .8, count) * (lift[1] - lift[0])
    return rows[np.argsort(rows[:, 7])]


# ---------------------------------------------------------------- 物件
def paint():
    """漆面：轻微橘皮、几处磕碰和划痕，落漆的地方发哑。"""
    peel = band(1, 40, 120)
    dent = nd.gaussian_filter(np.maximum(band(2, 5, 14) - 1.1, 0), 2, mode="wrap")
    height, luma = np.zeros((N, N)), np.zeros((N, N))
    rows = scatter(3, 46, 0, 9, (18, 70), (.35, .7), .15, (.3, 1), (.1, 1))
    strokes(rows, height, luma, .4)
    scratch = nd.gaussian_filter(luma, .5, mode="wrap")
    mottle = band(4, 3, 9) * .55 + band(5, 9, 30) * .45
    luma = mottle * .035 + peel * .012 + scratch * .16 - dent * .10
    return pack(luma, peel * .10 - dent * 3 - scratch * .8, .55, mottle * .07 - scratch * .25 - dent * .2, .4)


def metal():
    """素铁、镀锌：一个方向的拉丝，水渍发暗。"""
    brush = band(11, 30, 200, (16, 1))
    spots = band(12, 6, 22) * .6 + band(13, 22, 70) * .4
    stain = step(.4, 1.8, band(14, 2, 7))
    return pack(brush * .045 + spots * .055 - stain * .10, brush * .20 + spots * .35, .5, brush * .05 + spots * .10 - stain * .18)


def rust():
    """锈：起皮翻边，坑里深、皮上浅。"""
    flake = band(21, 7, 26) + .5 * band(22, 26, 80)
    skin = step(-.1, .28, flake)
    pits = np.minimum(band(23, 50, 160), 0)
    d, _, _, _ = cells(24, 900, 2)
    edge = 1 - step(.0, .16, d[..., 1] - d[..., 0])
    return pack((skin - .5) * .30 + pits * .07 - edge * skin * .08 + band(25, 3, 9) * .05, skin * 2.6 + pits * .9 + flake * .3, .75, (skin - .5) * .16 + pits * .05, .5)


def grain(seed, coarse=1.0):
    """顺 U 方向的木纹高度与明暗。"""
    wave = band(seed, 2, 6, (5, 1)) * 5.5 + band(seed + 1, 6, 16, (7, 1)) * 1.8
    yy = np.arange(N, dtype="f4")[:, None] + wave * coarse
    ring = np.sin(yy * 2 * np.pi * 22 / N) * .6 + np.sin(yy * 2 * np.pi * 47 / N + 1.3) * .4
    fibre = band(seed + 2, 60, 240, (26, 1))
    crack = step(1.5, 2.6, band(seed + 3, 18, 70, (22, 1)))
    return ring, fibre, crack


def wood():
    """原木、木板：年轮纹、纤维和干裂。"""
    ring, fibre, crack = grain(31)
    tone = band(36, 1.5, 5, (4, 1))
    return pack(ring * .075 + fibre * .06 - crack * .26 + tone * .05, ring * .9 + fibre * .7 - crack * 4, .55, -fibre * .03 - crack * .12 + ring * .03, .35)


def board():
    """刷过漆的旧木：漆面裹着木纹，起皮的地方露出底木。"""
    ring, fibre, crack = grain(41, .7)
    peel = step(.95, 1.35, band(46, 5, 20, (2.2, 1)) + .3 * band(47, 30, 90))
    return pack(ring * .03 + fibre * .025 - crack * .16 + peel * .17 + band(48, 2, 6) * .035, ring * .5 + fibre * .45 - crack * 2.6 - peel * 1.6, .55, -peel * .22 - crack * .1, .35)


def concrete():
    """水泥、灰浆：云斑、砂眼、骨料。"""
    blot = band(51, 2, 7) * .6 + band(52, 7, 24) * .4
    sand = band(53, 90, 250)
    d, i, _, n = cells(54, 2600, 1)
    rng = np.random.default_rng(55)
    pick = rng.random(n)
    pore = (1 - step(.10, .30, d[..., 0])) * (pick[i] < .045)
    stone = (1 - step(.12, .34, d[..., 0])) * (pick[i] > .86)
    return pack(blot * .055 + sand * .035 - pore * .15 + stone * .05 + band(56, 24, 80) * .022, blot * .5 + sand * .35 - pore * 2.6 + stone * .7, .6, blot * .03 - sand * .02 - pore * .1)


def rock():
    """石头：凿出来的小面、层理和细裂。大形由平滑法线给，这里只管近处的质感。"""
    d, i, off, n = cells(61, 60, 3, .95)
    rng = np.random.default_rng(62)
    tilt = rng.normal(0, 1, (n, 2))
    plane = (off * tilt[i]).sum(-1) * 5 + rng.uniform(-1, 1, n)[i] * 2.2
    seam = 1 - step(.0, .12, d[..., 1] - d[..., 0])
    d2, i2, off2, n2 = cells(63, 420, 2, .95)
    tilt2 = rng.normal(0, 1, (n2, 2))
    chips = (off2 * tilt2[i2]).sum(-1) * 1.5
    strata = band(64, 5, 18, (3.2, 1))
    grit = band(65, 60, 220)
    crack = 1 - step(.02, .11, np.abs(band(66, 2, 7) + .3 * band(67, 8, 26)))
    height = nd.gaussian_filter(plane, 2.2, mode="wrap") + nd.gaussian_filter(chips, 1.0, mode="wrap") + strata * .7 + grit * .28 - crack * 2.4
    luma = strata * .05 + grit * .03 + band(68, 2, 8) * .05 - crack * .16 - seam * .05 + (rng.uniform(-1, 1, n)[i]) * .035
    return pack(luma, height, .42, grit * .03 - crack * .06)


def brick():
    """砖墙：一顺一错，灰缝凹进去，砖与砖深浅不一。"""
    cols, rows = 16, 52
    yy, xx = np.mgrid[0:N, 0:N].astype("f4")
    wob = band(71, 6, 20) * .7
    v = (yy + wob * .4) * rows / N
    r = np.floor(v).astype(int) % rows
    u = (xx + wob * .5) * cols / N + (r % 2) * .5
    c = np.floor(u).astype(int) % cols
    fu, fv = u - np.floor(u), v - np.floor(v)
    gap = np.minimum(np.minimum(fu, 1 - fu) * N / cols, np.minimum(fv, 1 - fv) * N / rows)
    body = step(.55, 1.7, gap + band(72, 40, 140) * .16)
    rng = np.random.default_rng(73)
    tone = rng.normal(0, 1, (rows, cols))[r, c]
    pits = np.minimum(band(74, 50, 200) + .3, 0)
    return pack(body * tone * .075 + (body - 1) * .20 + pits * .05 + band(75, 2, 7) * .05, body * (3.0 + tone * .35) + pits * .7, .55, (body - .5) * .06 + pits * .04, .35)


def fabric():
    """帆布、麻袋：大褶子加经纬。"""
    fold = band(81, 3, 9) + .5 * band(82, 9, 26, (1.6, 1))
    yy, xx = np.mgrid[0:N, 0:N]
    weave = (np.sin(xx * 2 * np.pi * 128 / N) * np.sin(yy * 2 * np.pi * 128 / N)).astype("f4")
    slub = band(83, 60, 200, (10, 1)) + band(84, 60, 200, (1, 10))
    return pack(fold * .05 + weave * .02 + slub * .035, fold * 2.6 + weave * .25 + slub * .22, .55, -np.abs(fold) * .02)


def straw():
    """稻草、茅草：顺一个方向压着的草秆，长短交错。"""
    height, luma = np.zeros((N, N)), np.full((N, N), -.55)
    strokes(scatter(91, 2600, 0, .30, (40, 130), (.7, 1.5), .16, (-.5, .1), (0, 3)), height, luma, 1.0)
    strokes(scatter(92, 1500, 0, .42, (30, 110), (.6, 1.3), .25, (-.1, .8), (3, 7)), height, luma, 1.1)
    return pack(luma * .30 + band(93, 3, 10) * .04, height, .42, luma * .08, .3)


def leaves():
    """树叶、灌木、绿篱：一片压一片的小叶子，叶尖亮、叶缝黑。"""
    height, luma = np.zeros((N, N)), np.full((N, N), -.95)
    strokes(scatter(101, 1100, 0, 9, (15, 26), (3.2, 5.4), .5, (-.75, -.15), (0, 4)), height, luma, 1.8)
    strokes(scatter(102, 1000, 0, 9, (14, 25), (3.0, 5.0), .5, (-.35, .35), (3, 8)), height, luma, 2.0)
    strokes(scatter(103, 520, 0, 9, (12, 22), (2.6, 4.4), .5, (.1, 1.0), (7, 12)), height, luma, 2.2)
    return pack(luma * .34 + band(104, 3, 9) * .05, height, .36, luma * .10, .45)


def bark():
    """树皮：竖裂的老皮，沟深。"""
    ridge = band(111, 9, 26, (5, 1)) + .5 * band(112, 26, 80, (6, 1))
    furrow = 1 - step(.0, .55, np.abs(ridge))
    cross = 1 - step(.0, .3, np.abs(band(113, 8, 24, (1, 1.6))))
    return pack(-furrow * .24 + band(114, 40, 160) * .04 - cross * .05 + band(115, 2, 6) * .04, -furrow * 4.5 - cross * 1.2 + band(116, 30, 120) * .4, .5, -furrow * .08, .5)


def rubber():
    """橡胶、塑料：细麻面，积灰。"""
    fine = band(121, 100, 250)
    dust = band(122, 3, 12)
    return pack(fine * .02 + dust * .05, fine * .22 + dust * .3, .5, -dust * .08 + fine * .02)


def glass():
    """玻璃：几乎没有明暗，只有擦痕和水渍改光滑度。"""
    smear = band(131, 4, 16, (2.5, 1))
    return pack(smear * .02, smear * .12, .3, smear * .10)


def rubble():
    """碎石堆：小石子垫底，大石头压在上头，彼此盖着；格子只管定位，石头不会被格子切出棱。"""
    luma, height, gap = np.full((N, N), -.24), np.zeros((N, N)), np.ones((N, N))
    for seed, count, low, high, share, lift in ((141, 1500, .34, .62, 1, 3.2), (142, 620, .32, .60, .85, 5.2), (143, 150, .30, .56, .62, 9.5)):
        luma, height, gap = pebbles(luma, height, gap, seed, count, low, high, share, lift, .12)
    return pack(luma + band(144, 60, 200) * .03, height, .42, -gap * .12, .5)


def sheet():
    """波纹板：25 厘米一棱，一米一道搭接，雨水锈痕顺着棱往下流。"""
    yy, xx = np.mgrid[0:N, 0:N].astype("f4")
    t = (yy * 16 / N) % 1
    profile = step(.0, .16, t) - step(.42, .58, t)
    lap = 1 - step(.0, 2.2, np.minimum(yy % (N / 4), (N / 4) - yy % (N / 4)))
    drip = step(.9, 2.4, band(151, 10, 60, (12, 1)))
    dent = band(152, 4, 12)
    return pack((profile - .5) * .10 - lap * .16 - drip * .15 + dent * .03, profile * 5.5 + dent * .6 - lap * 1.6, .55, -drip * .16 + dent * .03, .5)


# ---------------------------------------------------------------- 地面
def dirt():
    """踩实的土：细砂、零星石子、浅浅的坑洼。"""
    d, i, off, n = cells(161, 1500, 1)
    pick = np.random.default_rng(162).random(n)
    pebble = np.sqrt(np.clip(1 - (d[..., 0] / (.16 + .2 * pick[i])) ** 2, 0, 1)) * (pick[i] > .72)
    dimple = band(163, 5, 18)
    sand = band(164, 70, 240)
    crumb = np.maximum(band(165, 24, 70), 0)
    return pack(pebble * .16 + sand * .045 + dimple * .045 + crumb * .035 - (nd.gaussian_filter(pebble, 2, mode="wrap") - pebble * .5) * .10, pebble * 3.4 + dimple * 1.5 + crumb * .9 + sand * .35, .5, -pebble * .02 + dimple * .03)


def grass():
    """草皮：一根根压着的草叶，底下透出暗土。"""
    height, luma = np.zeros((N, N)), np.full((N, N), -.9)
    lean = band(171, 2, 5)
    rows = np.concatenate([scatter(172, 5200, -1.57, .9, (13, 30), (.75, 1.35), .5, (-.7, .05), (0, 4)), scatter(173, 3800, -1.45, .8, (12, 30), (.7, 1.25), .6, (-.15, .75), (3, 8))])
    rows[:, 2] += lean[rows[:, 1].astype(int) % N, rows[:, 0].astype(int) % N] * .5
    rows = rows[np.argsort(rows[:, 7])]
    strokes(rows, height, luma, 1.0)
    clump = band(174, 4, 12)
    return pack(luma * .27 + clump * .06, height + clump * .7, .42, luma * .06, .35)


def clods():
    """翻过的地：大小土坷垃翻在外头，碎土垫底，坷垃脚下发黑；没有哪块是规整的多边形。"""
    luma, height, gap = band(181, 20, 90) * .045 - .03, band(182, 24, 110) * 1.1, np.ones((N, N))
    thick = band(183, 2, 7)
    for seed, count, low, high, share, lift in ((184, 3000, .20, .52, .62, 1.6), (185, 760, .22, .56, .50, 3.6), (186, 190, .20, .50, .42, 6.5)):
        luma, height, gap = pebbles(luma, height, gap, seed, count, low, high, share, lift, .055, thick, .34)
    return pack(luma + band(187, 40, 140) * .03, height + band(188, 30, 120) * .8, .40, -gap * .04, .6)


def shingle():
    """碎石地：大中小三种石子半埋在沙土里，有的地方密，有的地方只剩沙。"""
    luma, height, gap = band(191, 3, 10) * .035 + band(192, 40, 160) * .035, band(193, 30, 120) * .5, np.ones((N, N))
    thick = band(194, 1.5, 5)
    for seed, count, low, high, share, lift in ((195, 2500, .16, .42, .62, 1.5), (196, 560, .20, .46, .46, 2.8), (197, 110, .16, .44, .34, 5.5)):
        luma, height, gap = pebbles(luma, height, gap, seed, count, low, high, share, lift, .11, thick)
    return pack(luma, height, .42, (1 - gap) * .05, .4)


def paving():
    """沥青、水泥地：细骨料、补丁、发丝裂。"""
    d, i, _, n = cells(201, 9000, 1)
    pick = np.random.default_rng(202).normal(0, 1, n)
    chip = (1 - step(.25, .55, d[..., 0])) * pick[i]
    wear = band(203, 2, 8)
    crack = 1 - step(.012, .07, np.abs(band(204, 2, 6) + .25 * band(205, 8, 24)))
    crack *= step(.1, .9, band(206, 1.5, 4))
    return pack(chip * .06 + wear * .05 - crack * .28, chip * .9 - crack * 3.2 + wear * .4, .45, wear * .05 + chip * .02 - crack * .1, .3)


def tile():
    """瓷砖、石板：33 厘米一块，缝细，角上有磕碰。"""
    yy, xx = np.mgrid[0:N, 0:N].astype("f4")
    k = 12
    u, v = xx * k / N, yy * k / N
    fu, fv = u - np.floor(u), v - np.floor(v)
    gap = np.minimum(np.minimum(fu, 1 - fu), np.minimum(fv, 1 - fv)) * N / k
    body = step(.4, 1.3, gap + np.minimum(band(211, 20, 80) + .9, 0) * .7)
    tone = np.random.default_rng(212).normal(0, 1, (k, k))[np.floor(v).astype(int) % k, np.floor(u).astype(int) % k]
    vein = band(213, 3, 12)
    return pack(body * tone * .05 + (body - 1) * .24 + vein * .03, body * 2.4 + vein * .2, .55, (body - .5) * .2 + tone * body * .04, .3)


def moss():
    """青苔、苔藓地：短绒，一团一团。"""
    tuft = band(221, 10, 34) + .5 * band(222, 34, 90)
    fine = band(223, 90, 250)
    return pack(tuft * .07 + fine * .05, tuft * 1.8 + fine * .6, .5, -tuft * .02, .4)


def planks():
    """木地板、栈道面：13 厘米一条，长短错缝。"""
    ring, fibre, crack = grain(231)
    yy, xx = np.mgrid[0:N, 0:N].astype("f4")
    k = 30
    v = yy * k / N
    r = np.floor(v).astype(int) % k
    rng = np.random.default_rng(236)
    shift, tone = rng.random(k), rng.normal(0, 1, (k, 2))
    u = xx * 2 / N + shift[r]
    c = np.floor(u).astype(int) % 2
    fu, fv = u - np.floor(u), v - np.floor(v)
    gap = np.minimum(np.minimum(fv, 1 - fv) * N / k, np.minimum(fu, 1 - fu) * N / 2)
    body = step(.35, 1.25, gap)
    return pack(body * (tone[r, c] * .075 + ring * .045 + fibre * .045) + (body - 1) * .30 - crack * .14, body * (2.6 + tone[r, c] * .3) + ring * .4 + fibre * .4 - crack * 2, .5, body * .05 - crack * .1 + tone[r, c] * .02, .3)


def rooftile():
    """小青瓦：一垄仰一垄覆，顺坡（U）一片压一片，片与片深浅不一，沟里积黑。"""
    yy, xx = np.mgrid[0:N, 0:N].astype("f4")
    wob = band(241, 5, 16) * .5
    rows, run = 20, 22                                             # 图铺 4 米：垄宽 20 厘米，每片露 18 厘米
    v = (yy + wob) * rows / N
    r = np.floor(v).astype(int) % rows
    fv = v - np.floor(v)
    u = (xx + wob * 1.5) * run / N + (r % 2) * .5 + np.random.default_rng(242).normal(0, .06, rows)[r]
    c = np.floor(u).astype(int) % run
    fu = u - np.floor(u)
    barrel = np.sqrt(np.clip(1 - ((fv - .5) / .36) ** 2, 0, 1))
    lip = step(.0, .10, fu) * (1 - .0 * fu)
    rise = barrel * 5.0 + (1 - fu) * 1.5 * (barrel > 0)
    tone = np.random.default_rng(243).normal(0, 1, (rows, run))[r, c]
    gutter = 1 - step(.0, .55, barrel)
    lap = (1 - lip) * (barrel > .1)
    grime = band(244, 2, 7)
    return pack(tone * .055 * (1 - gutter) - gutter * .30 - lap * .24 + barrel * .07 + grime * .05 + band(245, 40, 160) * .025, rise + band(246, 40, 160) * .35, .5, -gutter * .06 + tone * .015, .45)


def plaster():
    """抹灰墙：抹子印、雨水痕、几处起壳掉皮，边上翘起一道影。"""
    trowel = band(251, 3, 10, (2.2, 1)) * .6 + band(252, 12, 40, (1.6, 1)) * .4
    fine = band(253, 90, 240)
    shed = step(1.25, 1.5, band(254, 3, 11) + .35 * band(255, 14, 50))
    rim = nd.gaussian_filter(shed, 2.2, mode="wrap") * (1 - shed)
    hair = 1 - step(.008, .045, np.abs(band(256, 1.6, 5) + .22 * band(257, 7, 22)))
    hair *= step(.3, 1.1, band(258, 1.2, 4))
    return pack(trowel * .05 + fine * .018 - shed * .15 - rim * .10 - hair * .20 + shed * band(259, 40, 160) * .05, trowel * .8 + fine * .2 - shed * 2.6 - hair * 2.2, .5, trowel * .02 - shed * .07, .4)


# 层号就是着色器里的类别号，只能往后加，不能改顺序：出击包顶点里写的就是它
LAYERS = [paint, metal, rust, wood, board, concrete, rock, brick, fabric, straw, leaves, bark, rubber, glass, rubble, sheet,
          dirt, grass, clods, shingle, paving, tile, moss, planks, rooftile, plaster]


def preview(images, path, light=(-.45, .55, .7)):
    """拼成一张：左上角是明暗加受光后的样子，看纹样对不对。"""
    l = np.array(light) / np.linalg.norm(light)
    tiles = []
    for im in images:
        f = im.astype("f4") / 255
        nx, ny = f[..., 1] * 2 - 1, f[..., 2] * 2 - 1
        nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))
        lit = np.clip(nx * l[0] - ny * l[1] + nz * l[2], 0, 1) * .85 + .25
        c = np.clip((.36 * (1 + (f[..., 0] - .5) * 2) * lit), 0, 1) ** (1 / 2.2)
        tiles.append(np.repeat((c * 255).astype("u1")[..., None], 3, -1))
    while len(tiles) % 6:
        tiles.append(np.zeros_like(tiles[0]))
    rows = [np.hstack(tiles[i:i + 6]) for i in range(0, len(tiles), 6)]
    Image.fromarray(np.vstack(rows)).save(path, quality=90)


def write(job):
    i, path = job
    im = LAYERS[i]()
    assert im.shape == (N, N, 4), LAYERS[i].__name__
    Image.fromarray(im, "RGBA").save(path, optimize=True)
    return "%s luma sd %.3f slope %.3f" % (path.name, im[..., 0].std() / 255, np.hypot(im[..., 1] / 127.5 - 1, im[..., 2] / 127.5 - 1).mean())


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--only")
    p.add_argument("--sheet")
    p.add_argument("--out", default=str(OUT))
    a = p.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    pick = {int(k) for k in a.only.split(",")} if a.only else set(range(len(LAYERS)))
    paths = [out / ("%02d_%s.png" % (i, draw.__name__)) for i, draw in enumerate(LAYERS)]
    with ProcessPoolExecutor(3) as pool:
        for line in pool.map(write, [(i, paths[i]) for i in sorted(pick)]):
            print(line, flush=True)
    if a.sheet:
        preview([np.asarray(Image.open(path)) for path in paths], a.sheet)


if __name__ == "__main__":
    sys.exit(main())
