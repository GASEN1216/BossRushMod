# -*- coding: utf-8 -*-
"""末班编组站材质细节：每类材质一张 1024² 的平铺图，盖 5.12 m（5 mm 一个像素），叠成一套数组贴图。

通道：R 明暗（0.5 不变）、G 这一类自己的蒙版（漆面 = 掉漆势、瓦楞板 = 锈、砖 = 灰缝、灰泥 = 剥落、其余 = 高低），BA 法线 xy。
u 沿木纹 / 横向，v 朝上 / 顺坡；数组第 0 行是 v = 0。全部由周期噪声生成，四边可拼。
"""
from __future__ import annotations

import numpy as np
from scipy import ndimage as nd
from scipy.spatial import cKDTree

N = 1024
SPAN = 5.12
PX = SPAN / N
J, I = np.mgrid[0:N, 0:N].astype('f4')
U, V = (I + .5) * PX, (J + .5) * PX


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def band(rng, low, high, stretch=(1, 1)):
    """频带噪声（每张图的周期数），天然四边可拼；stretch 大的方向被拉长。"""
    fy, fx = np.meshgrid(np.fft.fftfreq(N) * N * stretch[1], np.fft.fftfreq(N) * N * stretch[0], indexing='ij')
    f = np.hypot(fx, fy)
    raw = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2)).real
    return (raw / raw.std()).astype('f4')


def fbm(rng, low, octaves=5, fall=.55, stretch=(1, 1)):
    out, a = 0, 1.0
    for k in range(octaves):
        out = out + a * band(rng, low * 2 ** k, low * 2 ** (k + 1), stretch)
        a *= fall
    return out / out.std()


def warp(img, du, dv):
    return nd.map_coordinates(img, [J + dv, I + du], order=1, mode='grid-wrap')


def cells(rng, size, jitter=.95, wu=0, wv=0, aspect=1.0):
    """带边的碎块：返回（最近点号、到边界的距离 米、到中心的归一距离、块数）。size 是平均块径（米）。"""
    nu, nv = max(2, int(round(SPAN / size / aspect))), max(2, int(round(SPAN / size)))
    gu, gv = np.meshgrid(np.arange(nu), np.arange(nv))
    pts = np.stack([(gu.ravel() + .5 + (gv.ravel() % 2) * .5 + rng.uniform(-.5, .5, nu * nv) * jitter) / nu * SPAN,
                    (gv.ravel() + .5 + rng.uniform(-.5, .5, nu * nv) * jitter) / nv * SPAN], 1) % SPAN
    count = len(pts)
    tiled = np.concatenate([pts + [a * SPAN, b * SPAN] for a in (-1, 0, 1) for b in (-1, 0, 1)])
    ids = np.tile(np.arange(count), 9)
    keep = np.all((tiled > -4 * size * aspect) & (tiled < SPAN + 4 * size * aspect), 1)
    tiled, ids = tiled[keep], ids[keep]
    scale = np.array([1 / aspect, 1.0])
    q = np.stack([((U + wu) / aspect).ravel(), (V + wv).ravel()], 1)
    d, k = cKDTree(tiled * scale).query(q, k=3)
    a, b, c = tiled[k[:, 0]] * scale, tiled[k[:, 1]] * scale, tiled[k[:, 2]] * scale

    def edge(p):
        w = p - a
        return np.abs(((a + p) * .5 - q)[:, 0] * w[:, 0] + ((a + p) * .5 - q)[:, 1] * w[:, 1]) / np.maximum(np.linalg.norm(w, axis=1), 1e-6)
    e = np.minimum(edge(b), edge(c))
    return ids[k[:, 0]].reshape(N, N), e.reshape(N, N).astype('f4'), (d[:, 0] / size).reshape(N, N).astype('f4'), count


def scratches(rng, count, long, wide=(1.0, 1.6), angle=(-.5, .5)):
    """细划痕：短直线，周期绘制。"""
    out = np.zeros((N, N), 'f4')
    for _ in range(count):
        x, y, a, L, w = rng.uniform(0, N), rng.uniform(0, N), rng.uniform(*angle), rng.uniform(.3, 1) * long / PX, rng.uniform(*wide)
        n = int(L)
        t = np.arange(n) - n / 2
        bend = rng.uniform(-1, 1) * .0006
        px, py = x + t * np.cos(a) - bend * t * t * np.sin(a), y + t * np.sin(a) + bend * t * t * np.cos(a)
        fade = np.clip(1 - np.abs(t) / (n / 2), 0, 1) ** .5 * rng.uniform(.4, 1)
        for o in range(int(np.ceil(w))):
            ii, jj = (px + o * np.sin(a)).astype(int) % N, (py - o * np.cos(a)).astype(int) % N
            np.maximum.at(out, (jj, ii), fade)
    return nd.gaussian_filter(out, .55, mode='wrap')


def crackle(rng, low, threshold, width=.9, warp_low=8):
    """裂纹：噪声的等值线，只在另一张噪声高的地方出现。"""
    r = band(rng, low, low * 2.4) + .3 * band(rng, low * 4, low * 9) + .08 * band(rng, low * 14, low * 30)
    slope = np.hypot(*(np.roll(r, 1, k) - np.roll(r, -1, k) for k in (0, 1))) / 2
    line = 1 - step(width * .5, width * 1.5, np.abs(r - .1) / np.maximum(slope, 2e-3))
    return line * step(threshold, threshold + .5, band(rng, 1.5, 4))


def finish(tone, mask, height, gain=1.0):
    """height 单位米；法线斜率 1 编码到边。"""
    hx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * PX)
    hy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / (2 * PX)
    tone = .5 + (tone - tone.mean())
    return np.stack([np.clip(tone, 0, 1), np.clip(mask, 0, 1), np.clip(.5 - hx * .5 * gain, 0, 1), np.clip(.5 - hy * .5 * gain, 0, 1)], -1).astype('f4')


# ---------------------------------------------------------------- 各类材质
def plain(r):
    g = band(r, 60, 180)
    return finish(.018 * g + .02 * fbm(r, 2), .5 + .2 * fbm(r, 6), .0001 * g)


def paint(r):
    """漆在钢上：轻微凹陷、桔皮、雨水竖痕、零星掉漆。"""
    dents = nd.gaussian_filter(band(r, 6, 14), 2, mode='wrap')
    peel = band(r, 120, 320)
    run = step(.5, 2.4, band(r, 26, 90, (1, 18))) * (.5 + .5 * step(-.5, .8, band(r, 2, 5)))
    pale = step(.7, 2.5, band(r, 20, 70, (1, 12)))
    cloud = fbm(r, 2, 5, .6)
    s = scratches(r, 240, .22)
    chip = .5 + .17 * fbm(r, 26, 4, .72) + .12 * band(r, 5, 12)                    # 掉漆势：阈值越低掉得越多
    tone = .035 * cloud - .085 * run + .045 * pale + .02 * peel + .06 * s
    return finish(tone, chip, .0016 * dents + .00016 * peel - .0005 * s)


def iron(r):
    cloud, pits = fbm(r, 3, 6, .62), band(r, 60, 170)
    s = scratches(r, 420, .3, (1, 1.4), (-.25, .25))
    pit = step(1.1, 2.6, pits)
    tone = .07 * cloud - .12 * pit + .11 * s + .025 * band(r, 200, 420)
    return finish(tone, .5 + .22 * cloud, .0011 * band(r, 9, 26) - .0018 * pit - .0004 * s)


def rust(r):
    big, scab = fbm(r, 4, 6, .66), band(r, 34, 90)
    flake = step(.2, 1.3, scab + .5 * band(r, 90, 200))
    tone = .10 * big + .10 * (flake - .4) - .10 * step(1.3, 2.6, band(r, 70, 200)) + .05 * band(r, 150, 400)
    return finish(tone, .5 + .28 * fbm(r, 9, 4), .0028 * flake + .0016 * band(r, 60, 160))


def sheet(r):
    """瓦楞板：波沿 v，5.12 m 二十五道；每 2.56 m 一道搭接，搭接和波峰上有钉。"""
    pitch = SPAN / 25
    x = (U / pitch) % 1
    ridge = step(.10, .26, x) * (1 - step(.52, .68, x))                            # 梯形波：峰宽谷窄
    rib = np.floor(U / pitch).astype(int)
    lap = (V % 2.56)
    under = np.exp(-lap / .035) * (lap < .4)                                       # 上一张压住下一张，搭接下沿一道暗影
    lip = step(0, .012, lap) * (1 - step(.02, .05, lap))
    tilt = r.standard_normal(25)[rib] * .0012
    shade = -.17 * (1 - ridge) ** 1.5 + .05 * ridge
    tone, rustm = shade + .035 * fbm(r, 2, 5), .30 + .10 * fbm(r, 7, 5, .66)
    tone -= .16 * under
    bump = np.zeros((N, N), 'f4')
    yy, xx = np.mgrid[-5:6, -5:6]
    dot = np.clip(1.25 - np.hypot(xx, yy) / 2.6, 0, 1)
    for k in range(0, 25, 2):
        for w in np.arange(.11, SPAN, 1.28):
            i, j = int(((k + .39) * pitch) / PX), int((w + r.uniform(-.01, .01)) / PX)
            box = np.ix_((j + np.arange(-5, 6)) % N, (i + np.arange(-5, 6)) % N)
            bump[box] = np.maximum(bump[box], dot)
            if r.random() < .55:                                                    # 钉子下面淌的锈水
                L = int(r.uniform(.10, .55) / PX)
                down = np.arange(1, L)
                wob = i + np.round(np.cumsum(r.normal(0, .12, L - 1))).astype(int)
                f = (1 - down / L) ** 1.3 * r.uniform(.25, .6)
                for o, a in ((-1, .5), (0, 1), (1, .6)):
                    np.maximum.at(rustm, ((j - down) % N, (wob + o) % N), .34 + f * a)
    rustm += .32 * under
    run = step(.6, 2.4, band(r, 30, 120, (1, 22)))
    tone += -.06 * run + .10 * bump
    return finish(tone, rustm, .020 * ridge + tilt * (V % 2.56) + .003 * lip + .0045 * bump + .0011 * band(r, 7, 18), .85)


def zinc(r):
    """镀锌 / 磨亮的钢：结晶花、白锈。"""
    ids, e, d, n = cells(r, .045, 1.0, .012 * band(r, 20, 60), .012 * band(r, 20, 60), 1.3)
    tone = .055 * r.standard_normal(n)[ids] + .045 * fbm(r, 2, 5) - .09 * step(.9, 2.4, band(r, 22, 80, (1, 16))) + .05 * scratches(r, 260, .2)
    return finish(tone, .5 + .2 * fbm(r, 5), .0008 * band(r, 8, 20) + .0003 * r.standard_normal(n)[ids])


def concrete(r):
    cloud = fbm(r, 2, 6, .6)
    sand = band(r, 170, 460)
    pores = np.zeros((N, N), 'f4')
    for _ in range(900):
        rad = r.uniform(.7, 2.6) if r.random() < .93 else r.uniform(2.6, 5)
        k = int(rad) + 2
        yy, xx = np.mgrid[-k:k + 1, -k:k + 1]
        i, j = r.integers(0, N, 2)
        box = np.ix_((j + np.arange(-k, k + 1)) % N, (i + np.arange(-k, k + 1)) % N)
        pores[box] = np.maximum(pores[box], np.clip(rad + .5 - np.hypot(xx, yy * r.uniform(.8, 1.25)), 0, 1) * r.uniform(.4, 1))
    crack = crackle(r, 2.2, .75)
    trowel = band(r, 14, 40, (5, 1))
    stone = step(1.5, 2.8, band(r, 70, 170))
    tone = .042 * cloud + .034 * sand - .16 * pores - .20 * crack + .012 * trowel + .05 * stone
    return finish(tone, .5 + .22 * cloud, .0006 * trowel + .00035 * sand - .0035 * pores - .004 * crack + .0009 * band(r, 30, 80))


def timber(r):
    """原木色旧木板：木纹沿 u，结疤、端裂。"""
    dv = np.zeros((N, N), 'f4')
    knots = np.zeros((N, N), 'f4')
    for _ in range(26):                                                             # 结疤把木纹挤弯
        x, y, s = r.uniform(0, SPAN), r.uniform(0, SPAN), r.uniform(.016, .034)
        du = (U - x + SPAN / 2) % SPAN - SPAN / 2
        dy = (V - y + SPAN / 2) % SPAN - SPAN / 2
        q = np.exp(-(du / (s * 5)) ** 2 - (dy / (s * 2.6)) ** 2)
        dv += np.sign(dy) * q * s * 1.5 / PX
        knots = np.maximum(knots, np.clip(1.4 - np.hypot(du / 1.7, dy) / s, 0, 1))
    wave = band(r, 2, 5) * 2.2
    fine = warp(band(r, 90, 330, (34, 1)), 0, dv + wave)
    mid = warp(band(r, 26, 90, (26, 1)), 0, dv + wave)
    big = band(r, 6, 20, (14, 1))
    split = step(1.9, 3.1, warp(band(r, 40, 130, (46, 1)), 0, dv + wave)) * step(-.3, .7, band(r, 3, 9))
    tone = .06 * fine + .075 * mid + .05 * big - .30 * split - .22 * step(.2, .9, knots) + .03 * band(r, 200, 420)
    return finish(tone, .5 + .16 * mid + .1 * big, .00055 * fine + .0011 * mid - .0045 * split)


def board(r):
    """刷过漆的木板：木纹透出来，漆沿着纹剥。"""
    wave = band(r, 2, 5) * 1.6
    fine, mid = warp(band(r, 80, 280, (30, 1)), 0, wave), warp(band(r, 24, 70, (22, 1)), 0, wave)
    split = step(2.0, 3.1, warp(band(r, 40, 120, (40, 1)), 0, wave))
    flake = .5 + .15 * band(r, 14, 40, (6, 1)) + .13 * band(r, 40, 110, (4, 1)) + .10 * fbm(r, 3, 3)
    tone = .03 * fine + .035 * mid + .03 * fbm(r, 2, 4) - .22 * split - .05 * step(.6, 2.2, band(r, 26, 90, (1, 14)))
    return finish(tone, flake, .00045 * fine + .0008 * mid - .0035 * split)


def brick(r):
    """顺砖：0.256 × 0.08（含 1 cm 灰缝），隔皮错半砖。G = 灰缝。"""
    bw, bh, gap = .256, .08, .011
    row = np.floor(V / bh).astype(int)
    x = (U / bw + (row % 2) * .5)
    col = np.floor(x).astype(int) % 20
    fu, fv = (x % 1) * bw, (V % bh)
    wob = .0022 * band(r, 50, 130)
    e = np.minimum(np.minimum(fu, bw - fu), np.minimum(fv, bh - fv)) + wob
    joint = 1 - step(gap * .35, gap * .85, e)
    table = r.standard_normal((64, 20))
    burnt = r.random((64, 20)) > .93
    pick = table[row % 64, col]
    lost = step(.8, 2.0, band(r, 40, 110)) * step(.3, 1.2, table[(row * 7 + 3) % 64, (col * 3 + 1) % 20])
    round_ = step(gap * .5, gap * 2.2, e)
    tone = .062 * pick - .13 * burnt[row % 64, col] + .035 * band(r, 120, 360) - .06 * (1 - round_) - .09 * lost + .035 * fbm(r, 2, 4)
    tilt = (fu - bw / 2) * r.standard_normal((64, 20))[row % 64, col] * .02 + (fv - bh / 2) * r.standard_normal((64, 20))[(row + 5) % 64, col] * .03
    return finish(np.where(joint > .5, .02 * band(r, 150, 400), tone), joint, (.006 * round_ + tilt - .003 * lost) * (1 - joint) + .0006 * band(r, 90, 260), .8)


def plaster(r):
    trowel = band(r, 10, 34, (3.5, 1))
    cloud, sand = fbm(r, 2, 6, .6), band(r, 150, 420)
    crack = crackle(r, 3, .45)
    spall = .5 + .15 * fbm(r, 7, 5, .62) + .13 * band(r, 3, 7)
    run = step(.6, 2.4, band(r, 20, 80, (1, 16)))
    tone = .04 * cloud + .018 * trowel + .02 * sand - .16 * crack - .075 * run
    return finish(tone, spall, .0011 * trowel + .0003 * sand - .003 * crack)


def cloth(r):
    """篷布：经纬线、绷紧的褶。"""
    weave = np.sin(U / .010 * np.pi) * .5 + np.sin(V / .010 * np.pi) * .5
    fold = band(r, 3, 9, (3, 1)) * .7 + band(r, 9, 24, (4, 1)) * .4
    patch = fbm(r, 2, 5)
    tone = .016 * weave + .05 * fold + .045 * patch + .025 * band(r, 120, 360) - .08 * step(1.5, 2.8, band(r, 12, 40))
    return finish(tone, .5 + .2 * patch, .0055 * fold + .0002 * weave)


def rubber(r):
    s = scratches(r, 500, .12, (1, 1.8), (-1.6, 1.6))
    return finish(.035 * fbm(r, 4, 5) + .03 * band(r, 130, 380) + .07 * s, .5 + .2 * fbm(r, 5), .0004 * band(r, 60, 200) - .0003 * s)


def stones(r, size, spread, depth, wu, wv, flat=.0, aspect=1.25):
    ids, e, d, n = cells(r, size, 1.0, wu, wv, aspect)
    rand = r.standard_normal(n)
    ax, ay = r.standard_normal(n) * .30, r.standard_normal(n) * .30
    dome = step(0, size * .30, e)
    gap = 1 - step(size * .02, size * .15, e)
    ang = r.uniform(0, 6.28, n)[ids]
    facet = np.abs(np.cos(ang) * (U * 1.0) + np.sin(ang) * V) * 0
    lean = ax[ids] * (e - size * .2) + ay[ids] * (d * size - size * .4)
    return spread * rand[ids], gap, (dome * depth * (1 + .35 * rand[ids]) + lean * .28 * (1 - gap) + facet) * (1 - flat), ids, n


def rubble(r):
    """道砟、煤块：4–7 cm 的碎石，缝里黑。"""
    w1, w2 = .010 * band(r, 40, 110), .010 * band(r, 40, 110)
    t, gap, h, ids, n = stones(r, .062, .115, .020, w1, w2)
    warm = r.random(n)[ids]
    tone = t * (1 - gap) - .30 * gap + .04 * band(r, 130, 400) + .02 * fbm(r, 3, 4)
    return finish(tone, .15 + .7 * warm * (1 - gap), h + .0008 * band(r, 90, 260), .62)


def rock(r):
    ridge = np.abs(fbm(r, 3, 6, .58))
    strata = warp(band(r, 12, 44, (9, 1)), 0, band(r, 2, 6) * 26)
    tone = .06 * strata + .075 * fbm(r, 3, 6, .66) - .09 * np.exp(-ridge * 7) + .03 * band(r, 160, 420)
    return finish(tone, .5 + .22 * fbm(r, 4, 5), .006 * strata * .6 + .012 * np.minimum(ridge, 1.1) + .0016 * band(r, 40, 120), .7)


def leaf(r):
    """叶丛：一片片小叶，明暗差大。"""
    ids, e, d, n = cells(r, .085, 1.0, .02 * band(r, 14, 40), .02 * band(r, 14, 40), 1.5)
    rand = r.standard_normal(n)
    gap = 1 - step(.002, .016, e)
    tone = .13 * rand[ids] - .26 * gap + .05 * band(r, 60, 200) + .05 * fbm(r, 4, 3)
    ax, ay = r.standard_normal(n), r.standard_normal(n)
    return finish(tone, .5 + .3 * (r.random(n)[ids] - .5) * 2, (.012 * step(0, .03, e) + (ax[ids] * U + ay[ids] * V) * 0) + .001 * band(r, 60, 200), .8)


def macro(r):
    """大尺度的脏净、深浅，另在世界坐标上按几十米取样：R 深浅、G 褪色、A 积灰都是十来米的缓变，只有 B 带碎颗粒（给磨损打碎边界用）。"""
    out = [.5 + .5 * np.tanh(fbm(r, 2, 3, .40) * .7), .5 + .5 * np.tanh(fbm(r, 3, 3, .40) * .7),
           .5 + .5 * np.tanh(fbm(r, 7, 5, .72) * .6), .5 + .5 * np.tanh(fbm(r, 5, 3, .45) * .7)]
    return np.stack(out, -1).astype('f4')


# ---------------------------------------------------------------- 地面（和物件同一套数组，尺寸也是 5.12 m）
def slab(r):
    """站场水泥地：细骨料、拉毛、砂眼；缝和大裂纹画在地坪图上。"""
    cloud, sand = fbm(r, 3, 6, .62), band(r, 150, 470)
    broom = band(r, 60, 240, (10, 1))
    aggr = step(1.25, 2.4, band(r, 90, 210))
    dark = step(1.55, 2.6, band(r, 100, 260))
    crack = crackle(r, 3.2, .95)
    tone = .036 * cloud + .036 * sand + .022 * broom + .065 * aggr - .11 * dark - .15 * crack
    return finish(tone, .5 + .16 * cloud + .1 * aggr, .00055 * broom + .0008 * aggr - .0016 * dark - .003 * crack, .9)


def cinder(r):
    """压实的煤渣路 / 旧沥青：1–2 cm 的小碎石嵌在黑底里。"""
    t, gap, h, ids, n = stones(r, .021, .085, .0042, .003 * band(r, 90, 240), .003 * band(r, 90, 240), aspect=1.1)
    pale = r.random(n)[ids] > .90
    cloud = fbm(r, 3, 6, .62)
    sunk = step(-.6, .9, band(r, 14, 50) + .5 * band(r, 60, 150))                  # 有的地方石子磨平了，只剩细料
    tone = (t + .11 * pale) * (1 - gap) * sunk - .10 * gap * sunk + .045 * cloud + .032 * band(r, 170, 460)
    return finish(tone, .35 + .3 * sunk * (1 - gap) + .1 * cloud, h * sunk + .0012 * band(r, 20, 60), .8)


def gravel(r):
    """站场碎石：3–5 cm，大小混着，石头朝向各异。"""
    t, gap, h, ids, n = stones(r, .046, .105, .015, .008 * band(r, 50, 140), .008 * band(r, 50, 140))
    t2, g2, h2, ids2, n2 = stones(r, .019, .08, .005, .003 * band(r, 90, 220), .003 * band(r, 90, 220))
    big = r.random(n)[ids] > .42
    tone = np.where(big, t * (1 - gap) - .22 * gap, t2 * (1 - g2) - .13 * g2 - .05) + .03 * fbm(r, 3, 4)
    return finish(tone, np.where(big, .45 + .5 * (1 - gap), .2 + .2 * (1 - g2)), np.where(big, h + .006, h2) + .0005 * band(r, 90, 260), .62)


def soil(r):
    """土坪：干土细粒、碎草屑、小石子。"""
    crumb = band(r, 60, 180)
    fine = band(r, 180, 470)
    lump = step(.7, 2.0, band(r, 34, 100))
    straw = scratches(r, 2600, .075, (1.0, 1.7), (-3.14, 3.14))
    dark = scratches(r, 900, .06, (1.0, 1.6), (-3.14, 3.14))
    t, gap, h, ids, n = stones(r, .05, .1, .010, .01 * band(r, 40, 120), .01 * band(r, 40, 120))
    peb = (r.random(n)[ids] > .955) * (1 - gap)
    tone = .05 * crumb * .6 + .042 * fine + .035 * fbm(r, 3, 5) + .06 * lump + .17 * straw - .12 * dark + peb * (.13 + t)
    return finish(tone, .42 + .1 * lump + .32 * straw + .2 * peb, .0016 * crumb + .0028 * lump + .0014 * straw + peb * h, .8)


def turf(r):
    """草皮：密的短草，叶尖亮、根部暗。"""
    blades = np.zeros((N, N), 'f4')
    dark = np.zeros((N, N), 'f4')
    for k in range(5):
        blades = np.maximum(blades, scratches(r, 3600, .085, (1.0, 2.0), (-3.14, 3.14)) * (.55 + .12 * k))
        dark = np.maximum(dark, scratches(r, 2200, .07, (1.0, 2.0), (-3.14, 3.14)))
    clump = fbm(r, 9, 4, .6)
    tone = .24 * blades - .13 * dark + .05 * clump + .02 * band(r, 170, 420)
    return finish(tone, .3 + .5 * blades + .08 * clump, .006 * blades - .003 * dark + .003 * clump * .4, .7)


LAYERS = ['plain', 'paint', 'iron', 'rust', 'sheet', 'zinc', 'concrete', 'timber', 'board', 'brick', 'plaster', 'cloth', 'rubber',
          'rubble', 'rock', 'leaf', 'macro', 'slab', 'cinder', 'gravel', 'soil', 'turf']


def flatten(a, keep=.12, low=9):
    """去掉细节层里比半米还大的明暗起伏：5 m 就重复一次，留着会变成满屏一样的云斑。大片深浅由地坪图和 macro 层管。"""
    f = np.fft.rfft2(a[..., 0])
    ky, kx = np.meshgrid(np.fft.fftfreq(a.shape[0]) * a.shape[0], np.arange(f.shape[1]), indexing='ij')
    k = np.hypot(kx, ky)
    gain = keep + (1 - keep) * np.clip((k - low * .5) / (low * .5), 0, 1)
    gain[0, 0] = 1
    a = a.copy()
    a[..., 0] = np.clip(np.fft.irfft2(f * gain, a.shape[:2]), 0, 1)
    return a


FLAT = {'plain', 'paint', 'iron', 'zinc', 'concrete', 'plaster', 'rubber', 'slab', 'cinder', 'gravel', 'soil', 'turf', 'rubble', 'sheet'}


def build(names=None):
    out = {}
    for k, name in enumerate(LAYERS):
        if names and name not in names:
            continue
        out[name] = globals()[name](np.random.default_rng(1700 + k * 31))
        if name in FLAT:
            out[name] = flatten(out[name])
    return out
