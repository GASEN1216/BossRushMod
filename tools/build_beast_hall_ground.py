"""百兽厅：十种地表的贴图（系统 Python）。写 docs/design/beast-hall/v3/data/ground/。

  python -X utf8 tools/build_beast_hall_ground.py [--only 0,4] [--sheet 预览.jpg]

每种一循环 12 米、1024 像素（每米 85 像素，比局内 1080p 一屏的 67 像素略细）：
  c<层>.jpg  底色（sRGB，已压进凹处的暗）      d<层>.jpg  R G = 高度往 x、z 的坡度（0.5 居中，满幅 ±1.6）  B = 粗糙度
  h.png      十层的高低，横排 5 竖排 2；交界处谁高谁露出来，雷暴区最低的一截透光
原型 js/ground.js 读它混合，再烘进局内的地面贴图。平均色对齐 2026-12-04 定稿的旧贴图，整张图的色调不变。
"""
import argparse
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'docs/design/beast-hall/v3/data/ground'
N, S = 1024, 12.0
PX = S / N
F = np.float32
YY, XX = np.mgrid[0:N, 0:N].astype(F)
YY, XX = (YY + .5) * PX, (XX + .5) * PX            # 米；行往下是 +z，列往右是 +x


# ---------------- 工具，全部四边可拼 ----------------
def rgb(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], F) / 255
def mix(a, b, t): t = np.clip(t, 0, 1)[..., None]; return a * (1 - t) + b * t
def step(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def blur(a, r): return nd.gaussian_filter(a, r / PX, mode='wrap')


def noise(seed, big, small, fall=1.0, stretch=(1, 1)):
    """波长从 big 到 small 米的噪声，均值 0、标准差 1；fall 越大越柔。"""
    rng = np.random.default_rng(seed)
    fy, fx = np.meshgrid(np.fft.fftfreq(N, PX) * stretch[1], np.fft.rfftfreq(N, PX) * stretch[0], indexing='ij')
    f = np.hypot(fx, fy); gain = np.where((f >= 1 / big) & (f <= 1 / small), np.maximum(f, 1e-6) ** -fall, 0)
    a = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((N, N))) * gain, (N, N)).astype(F)
    return a / a.std()


def cells(seed, size, warp=0.0, aspect=1.0):
    """碎块：到最近、次近撒点的距离（米）、块号、块数。warp 米。aspect > 1 横着长。"""
    rng = np.random.default_rng(seed); ny, nx = max(2, round(S / size * aspect ** .5)), max(2, round(S / size / aspect ** .5))
    gy, gx = np.meshgrid(np.arange(ny), np.arange(nx), indexing='ij')
    p = np.stack([(gx.ravel() + .5 + (rng.random(nx * ny) - .5) * .85) * S / nx, (gy.ravel() + .5 + (rng.random(nx * ny) - .5) * .85) * S / ny], 1)
    q = np.stack([XX + warp * noise(seed + 1, size * 1.6, size * .22, 2.3), YY + warp * noise(seed + 2, size * 1.6, size * .22, 2.3)], -1) % S
    scale = np.array([1 / aspect ** .5, aspect ** .5])
    wrap = np.concatenate([p + (i * S, j * S) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    d, i = cKDTree(wrap * scale).query(q.reshape(-1, 2) * scale, k=2)
    return d[:, 0].reshape(N, N).astype(F), d[:, 1].reshape(N, N).astype(F), (i[:, 0] % len(p)).reshape(N, N), len(p)


def pick(seed, idx, n): return np.random.default_rng(seed).random(n).astype(F)[idx]


def stones(seed, count, lo, hi, tall=.5, where=None, sharp=.0, power=1.8):
    """一颗颗石子：带棱角的扁卵形，互相压着。返回高度、归属号（没有是 -1）、每颗的随机数。where 是哪儿容易有。"""
    rng = np.random.default_rng(seed); H, own = np.zeros((N, N), F), np.full((N, N), -1, np.int32)
    r = lo + (hi - lo) * rng.random(count) ** power; r.sort(); r = r[::-1]
    for k in range(count):
        for _ in range(6):
            cx, cy = rng.random(2) * N
            if where is None or rng.random() < where[int(cy), int(cx)]: break
        else: continue
        R = r[k] / PX; m = int(np.ceil(R * 1.35)) + 1; a0 = rng.random() * 6.283; asp = 1 + rng.random() * .55
        iy, ix = np.mgrid[int(cy) - m:int(cy) + m + 1, int(cx) - m:int(cx) + m + 1]
        dx, dy = ix - cx, iy - cy; u, v = (dx * np.cos(a0) + dy * np.sin(a0)) / asp ** .5, (-dx * np.sin(a0) + dy * np.cos(a0)) * asp ** .5
        d = np.hypot(u, v) / R; ang = np.arctan2(v, u)
        # 几刀切出来的多边形，切口方向随机
        for c in np.sort(rng.random(6) * 6.283): d = np.maximum(d, (np.cos(ang - c) * np.hypot(u, v) / R) * (1.08 + .22 * rng.random()))
        t = np.clip(1 - d ** (2.2 + 2 * sharp), 0, None); lean = (u * (rng.random() - .5) + v * (rng.random() - .5)) / R * .7
        h = (np.minimum(t, .55 + .25 * rng.random() + lean * .5) if sharp else t ** .6) * r[k] * tall
        iy, ix = iy % N, ix % N; on = (d < 1) & (h > H[iy, ix] * (.75 + .5 * rng.random()))
        H[iy[on], ix[on]] = h[on]; own[iy[on], ix[on]] = k
    return H, own, rng.random((count, 3)).astype(F)


def strokes(seed, count, lo, hi, width, palette, angle=None, spread=6.283, where=None, curl=.25, up=2):
    """一根根草叶、麦秆：画在两倍图上再缩小，后画的压住先画的。返回底色、覆盖、高度。"""
    rng = np.random.default_rng(seed); M = N * up; col = Image.new('RGB', (M, M)); cov = Image.new('L', (M, M)); top = Image.new('L', (M, M))
    D = [ImageDraw.Draw(i) for i in (col, cov, top)]; pal = np.asarray(palette) * 255
    for k in range(count):
        for _ in range(5):
            x, y = rng.random(2) * M
            if where is None or rng.random() < where[int(y / up), int(x / up)]: break
        else: continue
        a = rng.random() * 6.283 if angle is None else angle + (rng.random() - .5) * spread; L = (lo + (hi - lo) * rng.random()) / PX * up; b = a + (rng.random() - .5) * curl * 4
        w = max(1, round(width * (.7 + .6 * rng.random()) / PX * up)); t = rng.random(); i = rng.integers(len(pal)); c = pal[i] * (.72 + .5 * t); hgt = int(90 + 165 * t)
        mx, my, ex, ey = x + np.cos(a) * L * .5, y + np.sin(a) * L * .5, x + np.cos(a) * L * .5 + np.cos(b) * L * .5, y + np.sin(a) * L * .5 + np.sin(b) * L * .5
        for ox in {0, -M if max(x, ex) > M - 9 else 0, M if min(x, ex) < 9 else 0}:
            for oy in {0, -M if max(y, ey) > M - 9 else 0, M if min(y, ey) < 9 else 0}:
                pts = [(x + ox, y + oy), (mx + ox, my + oy), (ex + ox, ey + oy)]
                D[0].line(pts, fill=tuple(int(np.clip(v, 0, 255)) for v in c), width=w); D[1].line(pts, fill=255, width=w); D[2].line(pts, fill=hgt, width=w)
    small = [np.asarray(i.resize((N, N), Image.BOX), F) / 255 for i in (col, cov, top)]; cv = small[1]
    return small[0] / np.maximum(cv, 1e-3)[..., None], cv, small[2] / np.maximum(cv, 1e-3)


def line_cracks(seed, size, wide, warp, keep):
    """断断续续的裂缝：深度 0–1。keep 越大越少。"""
    a, b, _, _ = cells(seed, size, warp); w = wide * (.55 + .5 * np.clip(noise(seed + 5, 2, .2) * .5 + .5, 0, 1.6))
    return np.clip(1 - (b - a) / w, 0, 1) * step(keep - .25, keep + .25, noise(seed + 6, 4, .7, 1.2) * .5 + .5)


def shade(color, h, deep=.030, soft=.055, amount=.5):
    """凹处压暗、鼓起处提亮：近处一层，远处一层。"""
    c = np.clip((h - blur(h, soft)) / deep, -1, 1) * .6 + np.clip((h - blur(h, soft * 4)) / (deep * 2.2), -1, 1) * .4
    return color * (1 + amount * np.where(c < 0, c, c * .45))[..., None]


# ---------------- 十种地表：各返回 底色、高度（米）、粗糙度 ----------------
def cave_dirt():
    low, mid, fine = noise(1, 6, .5, 1.6), noise(2, .8, .08, 1.2), noise(3, .10, .024, .4)
    where = step(-.2, 1.2, noise(4, 3, .5, 1.4)) * .95 + .05
    big, ob, rb = stones(5, 26, .16, .42, .34, where, 1.); mids, om, rm = stones(6, 420, .045, .14, .5, where, 1.); small, os_, rs = stones(7, 5200, .014, .042, .7, where)
    crack = line_cracks(8, .62, .030, .10, .62); h = .035 * low + .012 * mid + .0035 * fine - .020 * crack
    c = mix(rgb('#574639'), rgb('#957c62'), low * .20 + mid * .16 + .5); c = c * (1 + .05 * fine)[..., None] * (1 - .34 * crack)[..., None]; rough = .90 + .03 * mid
    for H, o, r, lift in ((small, os_, rs, 1.), (mids, om, rm, 1.), (big, ob, rb, 1.)):
        on = o >= 0; t = r[np.maximum(o, 0)]; s = mix(rgb('#6d6153'), rgb('#ab987b'), t[..., 0]) * (.90 + .1 * mid * .6)[..., None]; s = mix(s, rgb('#8a7f78'), (t[..., 1] > .7) * .6)
        edge = step(0, .25, H / np.maximum(blur(H, .03), 1e-4)); c = np.where(on[..., None], mix(c, s, .55 + .45 * edge), c); rough = np.where(on, .78, rough); h = np.where(on, np.maximum(h, h * .4 + H), h)
    leaf, cv, up = strokes(9, 420, .05, .10, .035, [rgb('#7a5a32'), rgb('#8f6c38'), rgb('#5b4a2c'), rgb('#6c6a38')], where=step(.3, 1.4, noise(10, 2, .6)), curl=.6)
    twig, tv, tu = strokes(11, 46, .22, .60, .016, [rgb('#4c392a'), rgb('#6d543c')], curl=.35); c = mix(mix(c, leaf, cv * .9), twig, tv); h = h + cv * .007 * up + tv * .014
    return shade(c, h), h, rough


def turf():
    clump = noise(21, 2.4, .25, 1.3); bare = step(.9, 1.7, noise(22, 3, .5, 1.5)); low = noise(23, 5, .6, 1.6)
    soil = mix(rgb('#4f4430'), rgb('#7a6845'), noise(24, .5, .03, .8) * .25 + .5); pal = [rgb(x) for x in ('#5f7734', '#6f8440', '#839a4c', '#9cab56', '#b3a75a', '#54692f')]
    c, cv, up = strokes(25, 52000, .06, .15, .017, pal, where=1 - bare * .96, curl=.7); a, av, au = strokes(26, 9000, .05, .10, .014, [rgb('#c0ab5e'), rgb('#a99a4e')], where=step(0, 1.5, clump) * (1 - bare), curl=.7)
    c, cv, up = mix(c, a, av), np.maximum(cv, av), np.where(av > .5, au, up); c = mix(c, c * rgb('#ffe9b0') * 1.04, step(.2, 1.6, noise(27, 4, .8)) * .55); c = c * (1 + .11 * clump)[..., None]
    h = .030 * low + .016 * clump + .020 * up * cv - .010 * bare; g = mix(soil, c, cv)
    d = strokes(28, 260, .02, .03, .03, [rgb('#e8dcae'), rgb('#d9b45e'), rgb('#d7c6d6')], where=step(.5, 1.6, noise(29, 2, .5)) * (1 - bare)); g = mix(g, d[0], d[1])
    return shade(g, h, .016, .035, .62), h, .80 - .10 * cv


def slab_floor():
    low, mid, grit = noise(31, 6, .6, 1.6), noise(32, 1.2, .1, 1.1), noise(33, .08, .024, .2); edge = np.minimum(np.abs((XX / 2.4 + .5) % 1 - .5), np.abs((YY / 2.4 + .5) % 1 - .5)) * 2.4
    joint = np.clip(1 - edge / (.020 + .010 * np.clip(noise(34, .6, .05), 0, 2)), 0, 1); crack = np.maximum(line_cracks(35, 2.9, .030, .45, .52), .7 * line_cracks(36, .9, .018, .14, .80))
    spall = step(1.75, 2.15, noise(37, 1.1, .05, 1.3) + 1.15 * np.clip(1 - edge / .20, 0, 1)); agg, own, r = stones(38, 6500, .012, .034, .55)
    plate = pick(39, (np.floor(YY / 2.4) * 5 + np.floor(XX / 2.4)).astype(int), 25); h = .006 * low + .0016 * grit - .016 * joint - .018 * crack - .022 * spall + .7 * agg * spall
    c = mix(rgb('#a7aaa1'), rgb('#7f8887'), low * .16 + mid * .14 + .45) * (.94 + .12 * plate + .025 * grit)[..., None]; c = mix(c, mix(rgb('#6f6a60'), rgb('#a59d8d'), r[np.maximum(own, 0)][..., 0]), spall * .85)
    oil = step(1.3, 2.8, noise(40, 2.6, .3, 1.7)); wet = step(.7, 2., noise(41, 3.5, .5, 1.6)); c = c * (1 - .40 * oil)[..., None]; c = mix(c, c * rgb('#d8c8a8'), wet * .5)
    skid = np.clip(1 - np.abs(((XX + .25 * np.sin(YY * .52)) % 6) - 3) / .10, 0, 1) + np.clip(1 - np.abs(((XX + .25 * np.sin(YY * .52)) % 6) - 4.35) / .10, 0, 1); c = c * (1 - .20 * np.clip(skid, 0, 1) * step(-.8, 1, mid))[..., None]
    c = c * (1 - .55 * np.maximum(joint, crack))[..., None]; return shade(c, h, .010, .030, .5), h, np.clip(.66 + .06 * mid - .26 * oil - .12 * wet + .22 * spall, .2, 1)


def tilled():
    wob = .055 * noise(51, 4, .8, 1.5); row = .5 + .5 * np.cos((YY + wob) * 2 * np.pi / .75); ridge = row ** .8; low, mid = noise(52, 5, .5, 1.5), noise(53, .5, .04, .9)
    clod, own, r = stones(54, 3400, .02, .085, .62, .35 + .65 * ridge); h = .085 * ridge + .012 * low + .008 * mid; h = h + clod * .8
    c = mix(rgb('#6f4c2a'), rgb('#a87c44'), ridge * .55 + mid * .10 + low * .10 + .18); on = own >= 0; c = np.where(on[..., None], c * (.86 + .3 * r[np.maximum(own, 0)][..., :1]), c)
    s, sv, su = strokes(55, 9500, .10, .34, .013, [rgb('#d8b264'), rgb('#c99f58'), rgb('#e6cc86'), rgb('#ab8040')], where=.30 + .7 * (1 - ridge) * step(-1, .8, low), curl=.18); c = mix(c, s, sv * .95); h = h + sv * .010 * su
    return shade(c, h, .034, .06, .55), h, .92 - .10 * sv


def ballast():
    big, own, r = stones(61, 15000, .036, .088, .62, None, 1., 1.3); under = noise(62, .3, .024, .7); h = np.maximum(big, .008 + .004 * under) + .016 * noise(63, 4, .6, 1.5); t = r[np.maximum(own, 0)]
    c = mix(rgb('#675e55'), rgb('#928674'), t[..., 0]); c = mix(c, rgb('#8a6a52'), (t[..., 1] > .78) * .55); c = mix(c, rgb('#767b80'), (t[..., 2] > .74) * .6); c = np.where((own < 0)[..., None], rgb('#51473d') * (1 + .1 * under)[..., None], c)
    c = mix(c, c * rgb('#e2b48c'), step(.5, 1.8, noise(64, 2.5, .3, 1.4)) * .6); oil = step(1.3, 2.3, noise(65, 1.5, .2, 1.4)); c = c * (1 - .42 * oil)[..., None]
    return shade(c, h, .030, .035, .52), h, np.clip(.84 - .34 * oil, .2, 1)


def wet_sand():
    low = noise(71, 5, .7, 1.7); phase = (YY + .16 * noise(72, 2.6, .6, 1.8) + .02 * noise(73, .5, .1)) * 2 * np.pi / .30; wave = np.sin(phase + .55 * np.sin(phase)); amp = step(-1.6, .6, noise(74, 3.5, .8, 1.6))
    h = .030 * low + .0065 * wave * amp + .0016 * noise(75, .08, .024, .2); pool = step(.55, -.35, (h - np.quantile(h, .07)) / .012); c = mix(rgb('#d2b78b'), rgb('#a58d6b'), low * -.22 + .42) * (1 + .03 * wave * amp)[..., None]
    peb, own, r = stones(76, 900, .014, .06, .55, step(0, 1.6, noise(77, 2, .4)) * .9 + .06); on = own >= 0; t = r[np.maximum(own, 0)]; shell = t[..., 1] > .55; s = np.where(shell[..., None], mix(rgb('#e9dcc4'), rgb('#d9a98c'), t[..., 0]), mix(rgb('#6e6a62'), rgb('#a99f8c'), t[..., 2]))
    c = np.where(on[..., None], s, c); h = np.where(on, h + peb, h); weed, wv, wu = strokes(78, 150, .12, .34, .026, [rgb('#4f5a34'), rgb('#6a5a34'), rgb('#3f4a30')], where=step(.8, 1.7, noise(79, 2.2, .4)), curl=.9); c = mix(c, weed, wv * .9); h = h + wv * .008
    wetness = np.clip(pool * .8 + step(.6, -1.6, low) * .75, 0, 1); c = c * (1 - .40 * wetness)[..., None] * mix(np.ones(3, F), rgb('#e6f2f0'), pool); h = np.where(on, h, h * (1 - pool) + np.quantile(h, .07) * pool)
    return shade(c, h, .018, .05, .32), h, np.clip(.80 - .34 * wetness - .30 * pool, .08, 1)


def lab_tile():
    f = 1.5; ix, iy = np.floor(XX * f).astype(int), np.floor(YY * f).astype(int); u, v = XX * f % 1 / f, YY * f % 1 / f; T = 1 / f; e = np.minimum(np.minimum(u, T - u), np.minimum(v, T - v)); idx = iy * 18 + ix; n = 18 * 18
    tone, bad, lx, ly = (pick(80 + k, idx, n) for k in range(4)); chip = noise(85, .5, .04, .9); e2 = e - .030 * np.clip(chip - .9, 0, 2) * (pick(88, idx, n) > .55); on = step(.010, .020, e2)
    a, b, ci, cn = cells(86, .30, .03); broken = bad > .86; line = np.clip(1 - (b - a) / .012, 0, 1) * broken; gone = (bad > .965) | (broken & (pick(87, ci, cn) > .80)); on = on * (1 - gone)
    pillow = step(.012, .050, e2); tilt = ((u - T / 2) * (lx - .5) + (v - T / 2) * (ly - .5)) * .022; piece = (pick(89, ci, cn) - .5) * .007 * broken; mortar = noise(90, .2, .024, .6)
    h = on * (.016 + .004 * pillow + tilt + piece - .008 * line) + (1 - on) * .0016 * mortar; stain = step(.3, 1.7, noise(91, 1.6, .15, 1.3)); film = noise(92, .5, .04, .9)
    c = mix(rgb('#cdd8ca'), rgb('#aebfb0'), tone); c = mix(c, rgb('#c5cfc9') * .92, (pick(93, idx, n) > .90) * .7); c = c * (1 + .022 * film)[..., None]; c = mix(c, c * rgb('#cdbf9a'), stain * .55); c = c * (1 - .42 * line)[..., None]
    c = mix(rgb('#6d7468') * (1 + .10 * mortar)[..., None], c, on); return shade(c, h, .007, .022, .5), h, np.clip(on * (.24 + .05 * film + .34 * stain) + (1 - on) * .92, .1, 1)


def snow():
    low, mid = noise(101, 5, .7, 1.9), noise(102, 1.6, .16, 2.1); p = (XX * .35 + YY + .24 * noise(103, 2.4, .5, 1.8)) * 2 * np.pi / .857; p = (YY + .22 * noise(103, 2.4, .5, 1.8)) * 2 * np.pi / (S / 26); sast = np.maximum(0, np.sin(p + .8 * np.sin(p))) ** 1.4 * step(-.4, 1.2, noise(104, 3, .6, 1.7))
    ice = step(1.45, 1.75, noise(105, 3.6, .5, 2.1) - .15 * mid); h = .060 * low + .006 * mid + .013 * sast + .0016 * noise(106, .06, .024, .1); a, b, i, k = cells(107, .7, .10); crack = np.clip(1 - (b - a) / .014, 0, 1)
    h = h * (1 - ice) + (np.quantile(h, .3) - .004 * crack) * ice; c = mix(rgb('#a9c1da'), rgb('#e4ebf2'), low * .16 + sast * .22 + mid * .07 + .58); c = mix(c, mix(rgb('#7fa3bd'), rgb('#a9c8d8'), pick(108, i, k)) * (1 + .3 * crack)[..., None], ice * .88)
    peb, own, r = stones(109, 130, .03, .12, .5, None, 1.); on = (own >= 0) & (ice < .5); c = np.where(on[..., None], mix(rgb('#6d6f75'), rgb('#9a9ca0'), r[np.maximum(own, 0)][..., 0]), c); h = np.where(on, h + peb * .8, h)
    return shade(c, h, .030, .09, .34), h, np.clip(.78 + .06 * mid - .62 * ice, .08, 1)


def storm_rock():
    a, b, i, n = cells(111, 1.15, .11); e = b - a; crack = step(.12, .02, e); hair = line_cracks(112, .42, .020, .06, .66); top = pick(113, i, n); low, mid = noise(114, 1.6, .2, 1.4), noise(115, .3, .024, .7); r1 = np.random.default_rng(116).random((n, 2)).astype(F)[i] - .5
    dome = 1 - np.exp(-e / .10); h = .11 * dome + .055 * (top - .5) + .014 * low + .005 * mid - .014 * hair; h = h - .13 * crack; c = mix(rgb('#474153'), rgb('#766a80'), top * .5 + low * .14 + .22) * (1 + .05 * mid)[..., None]; c = c * (1 - .30 * hair)[..., None]
    ash = step(.4, 1.6, noise(117, 2.2, .3, 1.5)) * (1 - crack); c = mix(c, rgb('#8c8391'), ash * .35); c = mix(c, rgb('#241d2f'), crack * .9); burn = step(1.4, 2.2, noise(118, 1.2, .15, 1.4)); c = c * (1 - .4 * burn)[..., None]
    peb, own, r = stones(119, 700, .02, .09, .6, None, 1.); on = (own >= 0) & (crack < .3); c = np.where(on[..., None], mix(rgb('#3d3847'), rgb('#857a8c'), r[np.maximum(own, 0)][..., 0]), c); h = np.where(on, h + peb * .8, h)
    return shade(c, h, .050, .07, .5), h, np.clip(.70 + .05 * mid + .16 * ash - .22 * burn, .2, 1)


def cliff():
    """侧面：行往下是高度往下。横着的岩层一阶阶错开，竖缝把它断成块。"""
    warp = .16 * noise(121, 5, .5, 1.6); bed = (YY + warp); k = np.floor(bed / S * 15).astype(int) % 15; t = (bed / S * 15) % 1; lie = pick(122, k, 15); tone = pick(123, k, 15); ledge = step(0, .14, t) * step(1, .90, t)
    a, b, i, n = cells(124, 1.25, .16, 1.9); e = b - a; a2, b2, i2, n2 = cells(125, .40, .06, 1.5); tilt = np.random.default_rng(126).random((n, 2)).astype(F)[i] - .5; low, mid, fine = noise(127, 3, .3, 1.4), noise(128, .5, .05, 1.), noise(129, .10, .024, .4)
    h = .20 * lie * ledge + .10 * (pick(130, i, n) - .5) * step(0, .05, e) - .09 * step(.05, 0, e) + .030 * (pick(131, i2, n2) - .5) - .022 * step(.018, 0, b2 - a2) + .030 * low + .012 * mid + .003 * fine
    c = mix(rgb('#64503d'), rgb('#ab9070'), tone * .45 + pick(132, i, n) * .28 + low * .10 + mid * .07 + .05); c = mix(c, rgb('#8b7f76'), (pick(133, i, n) > .72) * .45); c = c * (1 - .42 * step(.05, 0, e))[..., None] * (1 - .20 * step(.018, 0, b2 - a2))[..., None] * (1 + .04 * fine)[..., None]
    seep = step(.9, 2., noise(134, 1.4, .2, 1.2, (2.6, .35))); c = c * (1 - .28 * seep)[..., None]; return shade(c, h, .070, .09, .55), h, np.clip(.88 + .03 * mid - .26 * seep, .2, 1)


LAYERS = [cave_dirt, turf, slab_floor, tilled, ballast, wet_sand, lab_tile, snow, storm_rock, cliff]


def make(k):
    c, h, rough = LAYERS[k](); c = np.clip(c, 0, 1); rough = np.broadcast_to(rough, (N, N)).astype(F)
    sx, sy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * PX), (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * PX)
    d = np.stack([sx / 3.2 + .5, sy / 3.2 + .5, rough], -1); lo, hi = np.quantile(h, [.01, .995]); g = np.clip((h - lo) / (hi - lo), 0, 1)
    Image.fromarray((c * 255 + .5).astype(np.uint8)).save(OUT / f'c{k}.jpg', quality=93, subsampling=0); Image.fromarray((np.clip(d, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / f'd{k}.jpg', quality=93, subsampling=0)
    np.save(OUT / f'_h{k}.npy', (g * 255 + .5).astype(np.uint8))
    light = np.array([-.42, .82, .30], F); light /= np.linalg.norm(light); nrm = np.stack([-sx, np.ones_like(h), -sy], -1); nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True); lit = np.clip(nrm @ light, 0, 1) / light[1]
    return k, LAYERS[k].__name__, [round(float(v)) for v in c.mean((0, 1)) * 255], round(float(h.max() - h.min()), 3), (np.clip(c * (.25 + .75 * lit)[..., None], 0, 1) * 255).astype(np.uint8)


def main():
    p = argparse.ArgumentParser(); p.add_argument('--only'); p.add_argument('--sheet'); a = p.parse_args(); OUT.mkdir(parents=True, exist_ok=True)
    ks = [int(v) for v in a.only.split(',')] if a.only else list(range(len(LAYERS))); views = {}
    with ProcessPoolExecutor(3) as pool:
        for k, name, mean, tall, view in pool.map(make, ks): views[k] = view; print(k, name, '平均色', mean, '高差', tall, flush=True)
    if all((OUT / f'_h{k}.npy').exists() for k in range(len(LAYERS))):
        strip = np.zeros((2 * N, 5 * N), np.uint8)
        for k in range(len(LAYERS)): strip[k // 5 * N:(k // 5 + 1) * N, k % 5 * N:(k % 5 + 1) * N] = np.load(OUT / f'_h{k}.npy')
        Image.fromarray(strip).save(OUT / 'h.png')
    if a.sheet:
        cols = min(5, len(ks)); rows = -(-len(ks) // cols); sheet = Image.new('RGB', (cols * 512, rows * 512))
        for i, k in enumerate(ks): sheet.paste(Image.fromarray(views[k]).crop((0, 0, 640, 640)).resize((512, 512), Image.LANCZOS), (i % cols * 512, i // cols * 512))
        sheet.save(a.sheet, quality=92)


if __name__ == '__main__': sys.exit(main())
