"""望月川硬化路面的贴图：写出 ArtSource/Moonwatch/ground/road_*.png。

地表页每米只有 10 个像素，1080p 屏幕上每米五十多个，裂缝、板缝、标线画在页里只能是糊的。硬化路面改成单独一层网格
（tools/build_moonwatch_roads.py 按路形铺），贴这里画的图：16 m 见方一张，2048 像素，四边可拼，每米 128 像素。
  road_tar    沥青      road_slab  水泥板      road_stone  老街石板      road_brick  景区步道砖
    RGB 颜色，A 高低（0.5 = 路面；缝和裂口低，灌缝的沥青高）。一张分左右两条 8 m 宽的路，v 是顺路方向；
    两条在 v = 0 处都有一道贯通的横缝，路上每 16 m 任选一条、正着或反着接，看不出重复。
  road_marks  人孔盖、水箅子、油渍、积水、落叶、路面字、月亮纹章（四格一排，左上角四格合成一张大的）
  road_lines  标线漆、路缘石，顶点色给颜色
用法：python -X utf8 tools/build_moonwatch_paving.py [--only tar,slab] [--out 目录]
"""
import argparse
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "ArtSource/Moonwatch/ground"
N, METRES = 2048, 16
PX = N // METRES                                       # 每米像素


# ---------------------------------------------------------------- 工具：全部四边可拼
def srgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], "f4") / 255


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return (t * t * (3 - 2 * t)).astype("f4")


_waves = {}


def band(seed, low, high, stretch=(1, 1), n=N):
    """频带噪声，low、high 是波长（米），均值 0、标准差 1；stretch 大的方向被拉长。"""
    rng = np.random.default_rng(seed)
    if n not in _waves:
        _waves[n] = np.fft.fftfreq(n).astype("f4") * n, np.fft.rfftfreq(n).astype("f4") * n
    fy, fx = _waves[n]
    f = np.hypot(fx[None] * stretch[0], fy[:, None] * stretch[1]) * (N / n) / METRES if n != N else np.hypot(fx[None] * stretch[0], fy[:, None] * stretch[1]) / METRES
    a, b = 1 / high, 1 / low
    gain = np.exp(-((np.log(np.maximum(f, 1e-4)) - np.log((a * b) ** .5)) / (np.log(b / a) / 2)) ** 2)
    gain[0, 0] = 0
    raw = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((n, n)).astype("f4")) * gain, s=(n, n))
    return (raw / raw.std()).astype("f4")


def mix(base, colour, amount):
    base += (np.asarray(colour, "f4") - base) * np.clip(amount, 0, 1)[..., None]


def blur(v, metres):
    return nd.gaussian_filter(v.astype("f4"), metres * PX, mode="wrap")


class Ink:
    """画线的板子：两倍大小画、缩回来，出了边从对面进来。"""

    def __init__(self):
        self.image = Image.new("L", (N * 2, N * 2), 0)
        self.draw = ImageDraw.Draw(self.image)

    def line(self, points, wide, tone=255):
        """points：米；wide：一个数或每段一个（米）。"""
        p = np.asarray(points, "f4") * PX * 2
        wide = np.broadcast_to(np.asarray(wide, "f4") * PX * 2, (len(p) - 1,))
        low, high = p.min(0) - 40, p.max(0) + 40
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                q = p + np.array([i, j]) * N * 2
                if (low + np.array([i, j]) * N * 2 > N * 2).any() or (high + np.array([i, j]) * N * 2 < 0).any():
                    continue
                for a, b, w in zip(q[:-1], q[1:], wide):
                    self.draw.line([tuple(a), tuple(b)], fill=tone, width=max(1, int(round(w))))
                    if w > 3:
                        r = w / 2
                        self.draw.ellipse([b[0] - r, b[1] - r, b[0] + r, b[1] + r], fill=tone)

    def blob(self, points, tone=255):
        p = np.asarray(points, "f4") * PX * 2
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                self.draw.polygon([tuple(v) for v in p + np.array([i, j]) * N * 2], fill=tone)

    def read(self):
        return np.asarray(self.image.resize((N, N), Image.BOX), "f4") / 255


def wander(rng, start, angle, length, wild=.35, pace=.09, pull=None):
    """歪歪扭扭的裂缝：方向有惯性，偶尔拐个急弯。pull 给一个方向，裂缝总往那边回。"""
    points, at, heading = [np.array(start, float)], np.array(start, float), angle
    for _ in range(max(2, int(length / pace))):
        heading += rng.normal(0, wild) + (rng.normal(0, 1.1) if rng.random() < .06 else 0)
        if pull is not None:
            heading += .22 * np.arctan2(np.sin(pull - heading), np.cos(pull - heading))
        at = at + np.array([np.cos(heading), np.sin(heading)]) * pace * rng.uniform(.6, 1.4)
        points.append(at)
    return np.array(points)


def fracture(ink, rng, start, angle, length, wide, wild=.33, pull=None, forks=.05, depth=2):
    """一条裂缝带分叉，两头收细。"""
    path = wander(rng, start, angle, length, wild, pull=pull)
    t = np.linspace(0, 1, len(path) - 1)
    ink.line(path, wide * (.35 + .9 * np.sin(np.pi * np.clip(t * .9 + .08, 0, 1)) ** .6) * rng.uniform(.6, 1.3, len(t)))
    if depth:
        for k in np.nonzero(rng.random(len(path)) < forks)[0]:
            if 2 < k < len(path) - 2:
                way = np.arctan2(*(path[k + 1] - path[k])[::-1])
                fracture(ink, rng, path[k], way + rng.choice([-1, 1]) * rng.uniform(.6, 1.4), length * rng.uniform(.12, .4), wide * .62, wild, None, forks * .7, depth - 1)
    return path


def cells(seed, size, jitter=.9):
    """周期沃罗诺伊，格子平均 size 米：到最近分界线的距离（米）和格子编号。"""
    side = int(round(METRES / size))
    rng = np.random.default_rng(seed)
    g = np.stack(np.meshgrid(np.arange(side), np.arange(side)), -1).reshape(-1, 2)
    pts = (g + .5 + (rng.random(g.shape) - .5) * jitter) / side
    every = np.concatenate([pts + (i, j) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    keep = ((every > -.06) & (every < 1.06)).all(1)
    index = np.tile(np.arange(len(pts)), 9)[keep]
    every = every[keep]
    yy, xx = np.mgrid[0:N, 0:N].astype("f4")
    q = (np.stack([xx, yy], -1).reshape(-1, 2) + .5) / N
    d, i = cKDTree(every).query(q, k=2, workers=2)
    a, b = every[i[:, 0]], every[i[:, 1]]
    gap = (d[:, 1] ** 2 - d[:, 0] ** 2) / (2 * np.maximum(np.hypot(*(b - a).T), 1e-6)) * METRES
    return gap.reshape(N, N).astype("f4"), index[i[:, 0]].reshape(N, N)


def grit(seed, size, many):
    """露出来的石子：圆点，返回 -1–1（亮的、暗的都有）。size 米，many 是占几成。"""
    side = int(METRES / size)
    rng = np.random.default_rng(seed)
    luck, tone = rng.random((side, side)), rng.uniform(-1, 1, (side, side))
    ox, oz, fat = rng.uniform(.3, .7, (side, side)), rng.uniform(.3, .7, (side, side)), rng.uniform(.22, .42, (side, side))
    u = (np.arange(N) + .5) / N * side
    k = u.astype(int)
    a, b = k[:, None], k[None]
    d = np.hypot(u[None] - k[None] - ox[a, b], u[:, None] - k[:, None] - oz[a, b]) / fat[a, b]
    return ((1 - step(.65, 1.1, d)) * tone[a, b] * (luck[a, b] < many)).astype("f4")


def grid():
    x = (np.arange(N, dtype="f4") + .5) / PX
    return np.meshgrid(x, x)


def save(name, out, colour, height):
    image = np.concatenate([np.clip(colour, 0, 1), np.clip(height, 0, 1)[..., None]], -1)
    # v 朝上：贴图第一行在上，顺路方向的零点放到最下面
    Image.fromarray((image[::-1] * 255 + .5).astype("u1"), "RGBA").save(Path(out) / ("road_%s.png" % name))
    return "road_%s.png %s" % (name, (colour.mean((0, 1)) * 255).round().tolist())


# ---------------------------------------------------------------- 沥青
def tar(out):
    X, Z = grid()
    rng = np.random.default_rng(7301)
    across = np.abs(X % 8 - 4)                                     # 离路中心多远
    colour = np.empty((N, N, 3), "f4")
    colour[:] = srgb("#655e58")
    fine, mid, wide = band(11, .03, .12), band(12, .25, .9), band(13, 1.5, 5, (1, .45))
    speck = grit(14, .035, .62) + .8 * grit(15, .06, .3)
    # 车轮常走的四道磨得发亮，车道当中滴油发暗
    wheel = np.exp(-((np.abs(across - 1.75) - .82) / .34) ** 2)
    drip = np.exp(-((across - 1.75) / .42) ** 2) * step(-1.2, 2., band(16, .5, 3, (1, .5)))
    tone = 1 + .060 * speck + .024 * fine + .012 * mid + .016 * wide + .050 * wheel * step(-1.5, 1.2, wide) - .055 * drip
    colour *= tone[..., None]
    mix(colour, colour * np.array([1.03, 1.0, .96], "f4"), step(-.2, 1.6, band(17, 2, 7)) * .7)
    height = .5 + .018 * speck + .010 * fine

    # 补过的方块：锯缝齐整，新料黑一档，四边灌了一圈沥青
    for x, z, w, d, fresh in ((2.2, 4.1, 1.7, 3.6, .86), (13.4, 10.2, 2.2, 1.7, .90)):
        far = np.maximum(np.abs(X - x) - w / 2, np.abs(Z - z) - d / 2)
        inside = 1 - step(-.012, .012, far + .010 * mid)
        mix(colour, colour * fresh, inside)
        seal = 1 - step(.022, .040, np.abs(far) + .012 * mid + .006 * fine)
        mix(colour, srgb("#37322f"), seal * .85)
        height += seal * .05 + inside * (.03 if fresh < 1 else -.02)

    # 龟裂：车轮底下和路边，一片十几公分的小块
    gap, _ = cells(21, .19)
    blobs = np.full((N, N), -1, "f4")
    for x, z, w, d in ((6.6, 12.6, .75, 1.7), (9.5, 3.4, .7, 1.9)):
        blobs = np.maximum(blobs, 1 - np.hypot((X - x) / w, (Z - z) / d))
    tired = step(.05, .55, blobs + .16 * mid)
    net = (1 - step(.006, .022, gap + .004 * fine)) * tired
    mix(colour, colour * .93, tired * .7)

    cut, seal = Ink(), Ink()
    for left in (0, 8):
        # 路中间的拼缝，一路裂到底；头尾对得上
        z = np.arange(0, METRES + .01, .12)
        sway = .05 * np.sin(z * np.pi * 2 / 16 * 3 + left) + .03 * np.sin(z * np.pi * 2 / 16 * 11 + 1) + nd.gaussian_filter1d(rng.normal(0, .05, len(z)), 1.2, mode="wrap")
        sway[-1] = sway[0]
        cut.line(np.stack([left + 4 + sway, z], -1), rng.uniform(.012, .030, len(z) - 1))
        for z0, side in ((3.1, 1), (10.6, -1)) if left else ((6.8, -1), (13.2, 1)):      # 横着裂过半幅或整幅的
            path = fracture(cut, rng, (left + 4 + side * rng.uniform(-.2, 3.6), z0 + rng.uniform(-.4, .4)), 0 if side < 0 else np.pi, rng.uniform(2.4, 6.4), .028, .26, 0 if side < 0 else np.pi, .05)
            if rng.random() < .55:
                seal.line(path, rng.uniform(.055, .085, len(path) - 1))
        for z0, x0 in ((8.2, 5.9),) if left else ((9.6, 1.7),):                  # 顺着轮迹裂的
            path = fracture(cut, rng, (left + x0, z0), np.pi / 2, rng.uniform(1.8, 4.6), .024, .24, np.pi / 2, .06)
            if rng.random() < .4:
                seal.line(path, rng.uniform(.05, .075, len(path) - 1))
        fracture(cut, rng, (left + .5, rng.uniform(3, 12)), np.pi / 2, 3.4, .03, .3, np.pi / 2, .10)
    cut.line([(-.1, .0), (16.1, .0)], .018)                                  # 每 16 米一道施工横缝
    seal.line([(-.1, .0), (16.1, .0)], .075)
    crack, glue = np.maximum(cut.read(), net * .8), seal.read()
    glue = step(.35, .65, glue + .10 * mid + .06 * fine) * step(-1.7, -.6, mid)
    crack = crack * (1 - glue * .9)
    # 裂口两侧掉渣：口子外头一圈发白，里头见黑
    chip = step(.05, .6, blur(crack, .022) * 2.2 + .10 * fine) * (1 - crack)
    mix(colour, srgb("#7e766b"), chip * .30)
    mix(colour, srgb("#2c2825"), crack * .92)
    mix(colour, srgb("#39332f") * (1 + .05 * fine)[..., None], glue * .90)
    height += glue * .07 - crack * .34 - chip * .05

    # 坑：掉了一层皮，露出垫层的碎石
    stones, which = cells(23, .075, 1.25)
    tint = np.random.default_rng(24).uniform(.70, 1.22, which.max() + 1)[which]
    for x, z, r in ((11.2, 7.3, .42),):
        far = np.hypot(X - x, (Z - z) * .8) - r - .07 * mid - .02 * fine
        pit = 1 - step(-.03, .02, far)
        bed = srgb("#645a4d") * (tint * (.62 + .38 * step(.0, .012, stones)) * (1 + .10 * mid))[..., None]
        base = pit[..., None]
        colour += (bed - colour) * base
        rim = np.exp(-((far + .02) / .035) ** 2)
        mix(colour, srgb("#2f2a26"), rim * step(-.2, .6, (Z - z) / r) * .55)
        height += pit * (-.20 + .09 * step(0, .02, stones) + .16 * (tint - 1))
    return save("tar", out, colour, height)


# ---------------------------------------------------------------- 水泥板
def slab(out):
    X, Z = grid()
    rng = np.random.default_rng(7311)
    colour = np.empty((N, N, 3), "f4")
    colour[:] = srgb("#8e887a")
    fine, mid, wide = band(31, .02, .10), band(32, .25, 1.0), band(33, 1.6, 5)
    cx, cz = (X // 4).astype(int) % 4, (Z // 4).astype(int) % 4
    tones = np.array([[.98, 1.03, .95, 1.01], [1.05, .96, 1.02, .93], [.94, 1.01, 1.06, .99], [1.02, .97, .99, 1.05]], "f4")[cz, cx]
    warm = np.array([[0, .5, -.4, .3], [-.3, .4, 0, .6], [.5, -.5, .2, 0], [0, .3, .6, -.4]], "f4")[cz, cx]
    # 拉毛的细纹横着路走，一块一个深浅
    broom = band(34, .02, .05, (.05, 1)) * step(-1.2, .6, wide)
    speck = grit(35, .04, .22)
    colour *= (tones * (1 + .020 * broom + .022 * fine + .010 * mid + .032 * wide + .05 * speck))[..., None]
    colour *= 1 + warm[..., None] * np.array([.030, .004, -.034], "f4")
    height = .5 + .020 * broom + .012 * fine + .010 * speck
    # 轮胎走过的两道发暗
    track = np.exp(-((np.abs(np.abs(X % 8 - 4) - 1.7) - .8) / .30) ** 2) * step(-1.8, 1.6, band(36, .8, 4, (1, .5)))
    mix(colour, colour * .90, track * .8)

    # 板缝：灌的沥青挤出来，宽窄不一；板角崩掉几块
    dx, dz = np.minimum(X % 4, 4 - X % 4), np.minimum(Z % 4, 4 - Z % 4)
    joint = np.minimum(dx, dz) + .010 * mid + .004 * fine
    open_ = 1 - step(.012, .028, joint)
    fill = 1 - step(.030, .055, joint + .016 * band(37, .3, 1.6))
    lip = np.exp(-((joint - .055) / .022) ** 2)
    broken = np.zeros((N, N), "f4")
    for i, j, r in ((1, 0, .42), (2, 1, .34), (0, 2, .52), (3, 3, .38), (2, 3, .30)):       # 崩角的位置
        gx, gz = np.abs((X - i * 4 + 8) % 16 - 8), np.abs((Z - j * 4 + 8) % 16 - 8)
        broken = np.maximum(broken, 1 - step(-.03, .02, gx + gz - r - .05 * mid - .02 * fine) * 1.)
    cut = Ink()
    for x, z, way, far in ((1.2, .1, 1.35, 4.0), (6.3, 4.1, 1.8, 3.9), (4.1, 9.7, .15, 3.9), (12.1, 1.6, .2, 3.9), (9.4, 8.1, 1.2, 4.2), (15.2, 12.1, 2.3, 4.6), (2.6, 12.1, 1.0, 2.6), (13.7, 6.4, 2.9, 1.8)):
        fracture(cut, rng, (x, z), way, far, .026, .22, way, .045)
    crack = cut.read() * (1 - open_)
    chip = step(.05, .6, blur(crack, .020) * 2.2 + .12 * fine) * (1 - crack)
    mix(colour, srgb("#a79f8d"), np.maximum(chip * .34, lip * step(-.6, .9, mid) * .30))
    mix(colour, srgb("#3b3630"), crack * .90)
    # 换过的一块板，新水泥颜色浅；另一块起砂露骨料
    new = ((cx == 3) & (cz == 1)).astype("f4")
    mix(colour, colour * np.array([1.10, 1.10, 1.09], "f4"), new * .9)
    worn = ((cx == 0) & (cz == 3)) * step(-.3, .7, mid + .6 * wide)
    pebble = grit(38, .035, .8)
    colour *= (1 + .16 * pebble * worn)[..., None]
    height += .05 * pebble * worn
    # 崩掉的角填着碎石和土
    stones, which = cells(39, .08, 1.25)
    tint = np.random.default_rng(40).uniform(.70, 1.22, which.max() + 1)[which]
    rubble = srgb("#6b6152") * (tint * (.62 + .38 * step(0, .014, stones)) * (1 + .10 * mid))[..., None]
    colour += (rubble - colour) * (broken * .95)[..., None]
    height += broken * (-.18 + .09 * step(0, .02, stones) + .14 * (tint - 1)) - crack * .30 - chip * .04
    mix(colour, srgb("#443e36") * (1 + .06 * fine)[..., None], np.maximum(open_, fill * .72) * (1 - broken))
    height += (-open_ * .22 + fill * .02 - lip * .03) * (1 - broken)
    # 缝里长的草和青苔，挂在缝两边
    weed = step(.55, 1.5, band(41, .12, .5) + .7 * band(42, 1.2, 4)) * np.exp(-(np.minimum(dx, dz) / .085) ** 2)
    blade = band(43, .015, .05)
    mix(colour, srgb("#5f6b35") * (1 + .16 * blade)[..., None], weed * .85)
    height += weed * (.12 + .05 * blade)
    # 水渍：从缝里往外洇
    stain = step(.2, 2.6, band(44, .6, 3) + .10 * mid + 1.1 * np.exp(-(joint / .30) ** 2))
    mix(colour, colour * np.array([.86, .85, .82], "f4"), stain * .55)
    return save("slab", out, colour, height)


# ---------------------------------------------------------------- 老街石板
def stone(out):
    X, Z = grid()
    rng = np.random.default_rng(7321)
    fine, mid, wide = band(51, .02, .08), band(52, .2, .8), band(53, 1.5, 5)
    # 一排排横铺的条石：每排深 0.5–0.8 m，块长 0.9–1.8 m，缝错开
    rows, z = [], 0.
    while z < METRES - .9:
        rows.append(z)
        z += rng.uniform(.50, .80)
    rows = np.array(rows + [METRES])
    if rows[-1] - rows[-2] < .45:
        rows = np.delete(rows, -2)
    colour, height = np.empty((N, N, 3), "f4"), np.empty((N, N), "f4")
    gap, tone, hue, tilt = (np.zeros((N, N), "f4") for _ in range(4))
    wobble = .014 * band(54, .25, .9)
    ruts = .010 * band(55, .22, .8)
    line = (np.arange(N) + .5) / PX
    for r in range(len(rows) - 1):
        a, b = rows[r], rows[r + 1]
        band_ = np.nonzero((line >= a - .06) & (line < b + .06))[0]
        cuts, x = [], rng.uniform(0, 1.2)
        first = x
        while x < first + METRES - .8:
            cuts.append(x)
            x += rng.uniform(.85, 1.75)
        cuts = np.array(cuts)
        for k, left in enumerate(cuts):
            right = cuts[k + 1] if k + 1 < len(cuts) else cuts[0] + METRES
            for shift in (0, -METRES):
                l, h = left + shift, right + shift
                cols = np.nonzero((line >= l - .06) & (line < h + .06))[0]
                if not len(cols):
                    continue
                at = np.ix_(band_, cols)
                x0, z0 = X[at] + wobble[at], Z[at] + wobble[at].T.mean() * 0 + ruts[at]
                skew = rng.uniform(-.012, .012) if shift == 0 else 0
                far = np.minimum(np.minimum(x0 - l, h - x0), np.minimum(z0 - a + skew * (x0 - l), b - z0))
                # 四角磨圆
                qx, qz = np.minimum(x0 - l, h - x0), np.minimum(z0 - a, b - z0)
                near = (qx < .07) & (qz < .07)
                far = np.where(near, .07 - np.hypot(.07 - qx, .07 - qz), far)
                own = far > gap[at]
                seed = int((left * 97 + a * 1013) * 10) % 100003
                luck = np.random.default_rng(seed).random(5)
                gap[at] = np.where(own, far, gap[at])
                tone[at] = np.where(own, luck[0], tone[at])
                hue[at] = np.where(own, luck[1], hue[at])
                slope = (luck[2] - .5) * (x0 - (l + h) / 2) / (h - l) + (luck[3] - .5) * (z0 - (a + b) / 2) / (b - a)
                tilt[at] = np.where(own, slope * .10 + (luck[4] - .5) * .10, tilt[at])
    colour[:] = srgb("#837c70")
    cool = step(.55, .9, hue)
    mix(colour, srgb("#767975"), cool * .7)                                    # 夹着些青石
    mix(colour, srgb("#8a7c67"), (1 - step(.12, .4, hue)) * .6)                  # 和发黄的砂石
    face = step(.012, .030, gap)                                                # 石面，剩下是缝
    chisel = band(56, .018, .05, (.35, 1)) * .5 + band(57, .018, .05, (1, .35)) * .5
    colour *= (.90 + .17 * tone + .026 * chisel + .024 * fine + .018 * mid + .030 * wide)[..., None]
    # 人踩得多的当中磨得发亮发圆
    worn = np.exp(-((X % 8 - 4) / 1.9) ** 2)
    colour *= (1 + .07 * worn)[..., None]
    bevel = step(0, .055, gap)
    height[:] = .5 + tilt - .20 * (1 - bevel) + .016 * chisel + .010 * fine
    mix(colour, colour * 1.10, np.exp(-((gap - .042) / .018) ** 2) * step(-.8, .8, mid) * .6)      # 棱上磨白
    # 断开的石板
    cut = Ink()
    for x, z, way, far in ((2.2, 1.6, .3, 1.1), (6.8, 5.2, 1.9, .8), (3.3, 9.9, 2.6, 1.0), (10.4, 3.5, .5, 1.1), (13.1, 12.4, 2.2, .9), (9.1, 14.4, 1.2, .8), (15.0, 8.1, .2, 1.0), (5.0, 13.0, 1.4, .8)):
        fracture(cut, rng, (x, z), way, far, .022, .24, way, .04, 1)
    crack = cut.read() * face
    mix(colour, srgb("#3a3630"), crack * .88)
    height -= crack * .26
    # 缝：黑土垫底，青苔挤出来，偶尔一撮草
    soil = srgb("#4b4334") * (1 + .10 * fine + .06 * mid)[..., None]
    colour += (soil - colour) * (1 - face)[..., None]
    height -= (1 - face) * .10
    moss = step(.2, 1.3, band(58, .2, .9) + .9 * band(59, 1.6, 5)) * np.exp(-(np.maximum(gap - .004, 0) / .050) ** 2)
    mix(colour, srgb("#5c6736") * (1 + .13 * band(60, .015, .05))[..., None], moss * .85)
    height += moss * .06
    mix(colour, srgb("#6d7146"), step(.9, 2.2, band(61, .3, 1.4) - .6 * worn) * .32)
    return save("stone", out, colour, height)


# ---------------------------------------------------------------- 景区步道砖
def brick(out):
    X, Z = grid()
    rng = np.random.default_rng(7331)
    fine, mid, wide = band(71, .02, .07), band(72, .2, .9), band(73, 1.6, 5)
    # 20 × 10 公分太碎，用 40 × 20 的大方砖顺缝错半铺；每 4 m 压一道竖砖
    course = np.floor(Z / .2).astype(int)
    soldier = (course % 20) == 0
    wide_ = np.where(soldier, .2, .4)
    offset = np.where(soldier, 0, (course % 2) * .2)
    column = np.floor((X + offset) / wide_ + 1e-4).astype(int)
    count = np.where(soldier, 80, 40)
    column %= count
    jig = .004 * band(74, .15, .5)
    fx = np.abs(((X + offset + jig) / wide_) % 1 - .5) * wide_
    fz = np.abs(((Z + jig) / .2) % 1 - .5) * .2
    gap = np.minimum(wide_ / 2 - fx, .1 - fz).astype("f4")
    near = (gap < .02)
    luck = rng.random((80, 80, 4)).astype("f4")
    pick = luck[course % 80, column]
    colour = np.empty((N, N, 3), "f4")
    colour[:] = srgb("#9c8769")
    mix(colour, srgb("#9c755c"), step(.86, .90, pick[..., 0]) * .46)             # 掺着烧得红的
    mix(colour, srgb("#90856f"), (1 - step(.10, .14, pick[..., 0])) * .7)       # 和发灰的
    mix(colour, srgb("#9a7e5e"), soldier * .8)
    face = step(.004, .012, gap)
    colour *= (.95 + .09 * pick[..., 1] + .026 * fine + .016 * mid + .035 * wide)[..., None]
    height = .5 + (pick[..., 2] - .5) * .09 - .16 * (1 - step(0, .022, gap)) + .014 * fine
    height += ((pick[..., 3] - .5) * .5 * ((X + offset) / wide_ % 1 - .5)).astype("f4") * .10
    mix(colour, colour * 1.14, np.exp(-((gap - .018) / .008) ** 2) * step(-.9, .7, mid) * .6)
    # 缺了的砖：露出垫砂
    lost = (pick[..., 3] > .988) & ~soldier
    sunk = (pick[..., 3] < .02) & ~soldier
    height -= sunk * .09
    colour *= (1 - .10 * sunk)[..., None]
    sand = srgb("#80694b") * (1 + .10 * fine + .08 * grit(75, .03, .5))[..., None]
    bed = np.where(lost, 1, 1 - face).astype("f4")
    colour += (sand * np.where(lost, .92, .72)[..., None] - colour) * bed[..., None]
    height -= np.where(lost, .20 - .04 * np.minimum(gap / .05, 1), (1 - face) * .08)
    moss = step(.5, 1.6, band(76, .25, 1.1) + .9 * band(77, 1.6, 5)) * np.exp(-(np.maximum(gap - .002, 0) / .030) ** 2)
    mix(colour, srgb("#66703c") * (1 + .13 * band(78, .015, .05))[..., None], np.maximum(moss, lost * step(.2, .9, mid)) * .80)
    # 冻裂的碎角
    cut = Ink()
    for _ in range(26):
        fracture(cut, rng, rng.uniform(0, 16, 2), rng.uniform(0, 6.3), rng.uniform(.25, .7), .016, .3, None, .03, 1)
    crack = cut.read() * face
    mix(colour, srgb("#4a3c2c"), crack * .8)
    height -= crack * .2
    stain = step(.6, 1.7, band(79, .6, 2.4))
    mix(colour, colour * np.array([.88, .87, .85], "f4"), stain * .5)
    del near
    return save("brick", out, colour, height)


# ---------------------------------------------------------------- 路面上的东西
def fall(shape, seed, low, high):
    """小图用的噪声，不要求可拼。"""
    rng = np.random.default_rng(seed)
    n = shape[0]
    fy, fx = np.fft.fftfreq(n)[:, None] * n, np.fft.rfftfreq(n)[None] * n
    f = np.hypot(fx, fy)
    gain = np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2)
    raw = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((n, n))) * gain, s=(n, n))
    return (raw / raw.std()).astype("f4")


def plate(n):
    v = (np.arange(n, dtype="f4") + .5) / n * 2 - 1
    x, y = np.meshgrid(v, -v)                              # y 朝上
    return x, y


def big_moon(n=1024):
    """游客中心广场的月亮纹章：青瓷马赛克的底，一弯黄月，两道水纹，外圈一圈刻度。拼花的缝看得见。"""
    x, y = plate(n)
    r, a = np.hypot(x, y), np.arctan2(y, x)
    fine, mid = fall((n, n), 81, 60, 260), fall((n, n), 82, 6, 24)
    colour, alpha = np.empty((n, n, 3), "f4"), 1 - step(.985, .995, r)
    colour[:] = srgb("#a8926b")
    # 砖片：外圈按角度切，里面按同心弧切
    ring = np.floor(r / .042)
    parts = np.maximum(np.round(2 * np.pi * np.maximum(ring, 1) * .042 / .058), 6)
    turn = (a / (2 * np.pi) % 1) * parts + (ring % 2) * .5
    tile = np.random.default_rng(83).random((40, 240, 2)).astype("f4")[ring.astype(int) % 40, turn.astype(int) % 240]
    seam = np.minimum(np.minimum(r / .042 % 1, 1 - r / .042 % 1) * .042, np.minimum(turn % 1, 1 - turn % 1) / parts * 2 * np.pi * np.maximum(r, .02))
    sea = srgb("#2f6a6b") * (.80 + .36 * tile[..., 0])[..., None] * (1 + .05 * mid)[..., None]
    mix(sea, srgb("#4e8a80"), step(.72, .95, tile[..., 1]) * .8)
    inside = 1 - step(.865, .872, r)
    colour += (sea - colour) * inside[..., None]
    gold, cream = srgb("#d29a3f"), srgb("#e0cfa2")
    moon = (1 - step(.385, .392, np.hypot(x + .03, y - .17))) * step(.335, .342, np.hypot(x - .15, y - .27))
    colour += (gold * (.86 + .26 * tile[..., 0])[..., None] - colour) * moon[..., None]
    star = 1 - step(.052, .058, np.hypot(x - .33, y - .26))
    waves = np.zeros((n, n), "f4")
    for k, (level, half) in enumerate(((-.36, .60), (-.46, .56), (-.56, .46))):
        line = level + .035 * np.sin(x * 8.5 + k * .7)
        waves = np.maximum(waves, (1 - step(.018, .024, np.abs(y - line))) * (1 - step(half - .01, half, np.abs(x))))
    ticks = (1 - step(.010, .014, np.abs((a / (2 * np.pi) * 24 + .5) % 1 - .5) / 24 * 2 * np.pi * r)) * step(.775, .782, r) * (1 - step(.835, .842, r))
    colour += (cream * (.90 + .16 * tile[..., 1])[..., None] - colour) * np.maximum(np.maximum(star, waves), ticks)[..., None]
    band_ = step(.872, .878, r) * (1 - step(.905, .912, r))
    colour += (cream - colour) * band_[..., None]
    rim = step(.912, .918, r)
    colour += (srgb("#a56a4a") * (.84 + .3 * tile[..., 0])[..., None] - colour) * rim[..., None]
    joint = 1 - step(.0022, .0052, seam)
    mix(colour, srgb("#5b5140"), joint * .62)
    lost = (tile[..., 1] < .018) & (r < .87)
    mix(colour, srgb("#6d5f48"), lost * .85)
    mix(colour, colour * .80, step(.5, 1.6, mid) * .5)
    colour *= (1 + .035 * fine)[..., None]
    cut = Image.new("L", (n * 2, n * 2), 0)
    pen = ImageDraw.Draw(cut)
    rng = np.random.default_rng(84)
    for start, way in (((.55, .75), -1.9), ((-.8, -.2), .3)):
        path = (wander(rng, start, way, 1.1, .3, .035, way) * [1, -1] + 1) * n
        pen.line([tuple(p) for p in path], fill=255, width=6)
    mix(colour, srgb("#352f27"), np.asarray(cut.resize((n, n), Image.BOX), "f4") / 255 * .85)
    return colour, alpha


def small_moon(n=512):
    """老街集市正中的铜镶月亮：两道铜圈，一弯铜月，圈里是磨光的青石。"""
    x, y = plate(n)
    r = np.hypot(x, y)
    fine, mid = fall((n, n), 85, 40, 160), fall((n, n), 86, 4, 16)
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#6f6d66")
    colour *= (1 + .05 * mid + .04 * fine)[..., None]
    brass = np.maximum.reduce([1 - step(.022, .032, np.abs(r - .93)), 1 - step(.012, .020, np.abs(r - .80)),
                               (1 - step(.50, .512, np.hypot(x + .02, y))) * step(.41, .422, np.hypot(x - .20, y - .12))])
    mix(colour, srgb("#c08f43") * (1 + .10 * mid)[..., None], brass * .95)
    mix(colour, srgb("#5d7a63"), brass * step(.6, 1.6, mid) * .55)                 # 铜绿
    return colour, 1 - step(.96, .975, r)


def manhole(n=512):
    """铸铁人孔盖：防滑格子，边上一圈水泥座。"""
    x, y = plate(n)
    r = np.hypot(x, y)
    fine, mid = fall((n, n), 87, 40, 200), fall((n, n), 88, 4, 16)
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#8b8474")
    iron = 1 - step(.775, .785, r)
    u, v = (x + y) * 9, (x - y) * 9
    stud = (np.maximum(np.abs(u % 1 - .5), np.abs(v % 1 - .5)) < .34).astype("f4") * (((np.floor(u) + np.floor(v)) % 2) == 0)
    stud = nd.gaussian_filter(stud, 1.2) * (1 - step(.60, .62, r))
    metal = srgb("#4a4440") * (.86 + .34 * stud + .05 * mid + .05 * fine)[..., None]
    mix(metal, srgb("#7c5335"), step(.3, 1.4, mid + .3 * fine) * .55)
    mix(metal, srgb("#837a6c"), (1 - step(.010, .020, np.abs(r - .66))) * .5)
    colour += (metal - colour) * iron[..., None]
    slot = np.maximum((np.hypot(x - .5, y) < .05), (np.hypot(x + .5, y) < .05)).astype("f4")
    mix(colour, srgb("#1d1a18"), np.maximum(1 - step(.012, .022, np.abs(r - .78)), slot) * .9)
    colour *= (1 + .04 * fine + .04 * mid * (1 - iron))[..., None]
    return colour, 1 - step(.93, .97, r + .015 * mid)


def grate(n=512):
    """雨水箅子：一排铁条，底下是黑的，边上掉着叶子和泥。占满一格的中间两成高。"""
    x, y = plate(n)
    fine, mid = fall((n, n), 89, 40, 200), fall((n, n), 90, 4, 16)
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#8b8474")
    hole = np.maximum(np.abs(x) - .80, np.abs(y) - .42) < 0
    bars = (np.abs(x * 11 % 1 - .5) < .24) | (np.abs(np.abs(y) - .38) < .05) | (np.abs(np.abs(x) - .77) < .035) | (np.abs(y) < .03)
    iron = srgb("#57504a") * (1 + .10 * mid + .06 * fine)[..., None]
    mix(iron, srgb("#7d5638"), step(.4, 1.5, mid) * .5)
    inner = np.where(bars[..., None], iron, srgb("#1a1715"))
    colour = np.where(hole[..., None], inner, colour * (1 + .04 * fine + .05 * mid)[..., None])
    leaf = step(1.2, 1.7, fall((n, n), 91, 10, 40) + .5 * step(.1, .5, -y))
    mix(colour, srgb("#7a5a34"), leaf * .85)
    far = np.maximum(np.abs(x) - .92, np.abs(y) - .54)
    return colour, 1 - step(-.02, .02, far + .012 * mid)


def oil(n=512):
    x, y = plate(n)
    fine, mid, low = fall((n, n), 92, 30, 120), fall((n, n), 93, 5, 18), fall((n, n), 94, 2, 6)
    r = np.hypot(x * 1.05, y) + .10 * low + .06 * mid
    pool = 1 - step(.28, .62, r)
    drop = step(1.9, 2.3, fall((n, n), 95, 14, 40)) * (1 - step(.55, .95, np.hypot(x, y)))
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#2f2a27")
    mix(colour, srgb("#4a3f36"), step(-.2, 1.2, mid) * .5)
    return colour, np.clip(pool * (.62 + .10 * mid) + drop * .6, 0, .82) * (1 + .05 * fine)


def leaves(n=512, seed=96, many=300):
    """一片吹到路边的落叶：一片片画出来，近看是叶子不是色块。"""
    rng = np.random.default_rng(seed)
    big = Image.new("RGBA", (n * 2, n * 2), (0, 0, 0, 0))
    pen = ImageDraw.Draw(big)
    for _ in range(many):
        r, a = min(abs(rng.normal(0, .42)), .92), rng.uniform(0, 6.3)
        cx, cy = (np.cos(a) * r + 1) * n, (np.sin(a) * r * .8 + 1) * n
        long, half, way = rng.uniform(21, 40), rng.uniform(8, 15), rng.uniform(0, 6.3)
        t = np.linspace(0, np.pi, 7)
        rim = np.concatenate([np.stack([np.cos(t) * long, np.sin(t) ** .8 * half], -1), np.stack([np.cos(t[::-1]) * long, -np.sin(t) ** .8 * half], -1)])
        turn = np.array([[np.cos(way), np.sin(way)], [-np.sin(way), np.cos(way)]])
        tint = np.array([(150, 96, 44), (122, 78, 40), (168, 124, 58), (108, 92, 46), (134, 62, 38)][rng.integers(5)]) * rng.uniform(.82, 1.15)
        points = rim @ turn + (cx, cy)
        pen.polygon([tuple(p + (3, 4)) for p in points], fill=(34, 26, 18, 120))
        pen.polygon([tuple(p) for p in points], fill=tuple(int(min(255, v)) for v in tint) + (255,))
        pen.line([tuple(np.array([-long, 0]) @ turn + (cx, cy)), tuple(np.array([long, 0]) @ turn + (cx, cy))], fill=tuple(int(v * .62) for v in tint) + (255,), width=2)
    small = np.asarray(big.resize((n, n), Image.BOX), "f4") / 255
    alpha = small[..., 3]
    colour = small[..., :3].copy()
    solid = alpha > .02
    grown = nd.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    return colour[tuple(grown)], alpha


def puddle(n=512, seed=97):
    x, y = plate(n)
    mid, low = fall((n, n), seed, 5, 16), fall((n, n), seed + 1, 1.5, 5)
    far = np.hypot(x, y * 1.25) + .16 * low + .05 * mid
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#4d4a41")
    mix(colour, srgb("#6a6250"), step(.45, .72, far) * .8)
    return colour, 1 - step(.62, .70, far)


def damp(n=512):
    """积水外头那圈湿印子。"""
    x, y = plate(n)
    mid, low = fall((n, n), 97, 5, 16), fall((n, n), 98, 1.5, 5)
    far = np.hypot(x, y * 1.25) + .16 * low + .05 * mid
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#3f3a31")
    return colour, (1 - step(.66, .90, far)) * .46


def lettering(text, n=512, seed=101):
    """路面上喷的字，两格高，拉长了写，露天多年掉了一半漆。"""
    font = next(p for p in (Path("C:/Windows/Fonts/simhei.ttf"), Path("C:/Windows/Fonts/msyhbd.ttc")) if p.exists())
    big = Image.new("L", (n * 2, n * 2), 0)
    pen = ImageDraw.Draw(big)
    face = ImageFont.truetype(str(font), int(n * 1.72))
    box = pen.textbbox((0, 0), text, font=face)
    pen.text((n - (box[0] + box[2]) / 2, n - (box[1] + box[3]) / 2), text, font=face, fill=255)
    ink = np.asarray(big.resize((n, n), Image.BOX), "f4") / 255
    fine, mid = fall((n, n), seed, 40, 200), fall((n, n), seed + 1, 5, 22)
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#cdbf9d")
    colour *= (1 + .05 * mid)[..., None]
    # 漆是一小片一小片翘掉的：细碎的剥落占大头，车轮常压的地方整块磨淡
    flake = step(-.95, .05, .42 * mid + .95 * fine)
    thin = step(-1.6, 1.1, fall((n, n), seed + 2, 1.5, 5))
    return colour, ink * (.16 + .74 * flake) * (.62 + .38 * thin)


def skid(n=512):
    """两道刹车印，竖着穿过整格，两头淡掉。"""
    x, y = plate(n)
    fine, mid = fall((n, n), 103, 40, 200), fall((n, n), 104, 4, 18)
    bend = .06 * np.sin(y * 1.6)
    tread = np.zeros((n, n), "f4")
    for side in (-.62, .62):
        off = np.abs(x - side - bend)
        tread = np.maximum(tread, (1 - step(.10, .13, off)) * (.62 + .38 * (np.abs(off - .05) > .012)))
    colour = np.empty((n, n, 3), "f4")
    colour[:] = srgb("#2b2725")
    return colour, tread * step(-1, -.3, y) * (1 - step(.35, 1, y)) * (.52 + .13 * mid + .08 * fine)


def marks(out):
    """2048 见方，8 × 8 份：左上 4 × 4 份是大纹章，其余每样占 2 × 2 份。摆放时按格子取，见 build_moonwatch_roads.py 的 CELLS。"""
    sheet, mask = np.zeros((N, N, 3), "f4"), np.zeros((N, N), "f4")

    def put(row, column, made):
        colour, alpha = made
        n = len(alpha)
        y, x = row * 512, column * 512
        sheet[y:y + n, x:x + n], mask[y:y + n, x:x + n] = colour, np.clip(alpha, 0, 1)

    put(0, 0, big_moon())
    for at, made in (((0, 2), small_moon()), ((0, 3), manhole()), ((1, 2), grate()), ((1, 3), oil()), ((2, 0), leaves()), ((2, 1), leaves(seed=99, many=130)),
                     ((2, 2), puddle()), ((2, 3), damp()), ((3, 0), lettering("慢")), ((3, 1), skid()), ((3, 2), lettering("停", seed=105)), ((3, 3), puddle(seed=107))):
        put(*at, made)
    image = np.concatenate([np.clip(sheet, 0, 1), mask[..., None]], -1)
    Image.fromarray((image * 255 + .5).astype("u1"), "RGBA").save(Path(out) / "road_marks.png")
    return "road_marks.png"


def lines(out):
    """512 × 1024，四条，每条 128 像素宽、顺着走 4 m 一循环：标线漆、水泥路缘石、青瓷路缘砖、老街镶边条石。左右各留 8 像素空边。"""
    w, h = 512, 1024
    colour, alpha = np.empty((h, w, 3), "f4"), np.ones((h, w), "f4")
    rng = np.random.default_rng(7351)

    def noise(seed, low, high):
        r = np.random.default_rng(seed)
        fy, fx = np.fft.fftfreq(h)[:, None] * h, np.fft.rfftfreq(w)[None] * w * 6       # 横向每像素细得多
        f = np.hypot(fx, fy)
        gain = np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2)
        raw = np.fft.irfft2(np.fft.rfft2(r.standard_normal((h, w))) * gain, s=(h, w))
        return (raw / raw.std()).astype("f4")

    fine, mid, low = noise(111, 60, 300), noise(112, 10, 50), noise(113, 2, 8)
    u = np.tile((np.arange(128, dtype="f4") + .5) / 128, 4)[None].repeat(h, 0)
    side = np.minimum(u - .0625, .9375 - u) / .875                                # 离条边多远，占条宽几成
    v = ((np.arange(h, dtype="f4") + .5) / h * 4)[:, None].repeat(w, 1)              # 米
    slot = np.arange(w)[None].repeat(h, 0) // 128
    # 0 漆：白底，掉漆露底
    paint = slot == 0
    colour[:] = 1
    colour *= (.94 + .05 * mid)[..., None]
    chip = step(-1.25, -.35, mid * .75 + fine * .45 + low * .55)
    alpha = np.where(paint, step(-.02, .06, side + .02 * fine) * (.10 + .86 * chip), alpha)
    # 1 水泥路缘石、2 青瓷路缘砖、3 条石：一块块的，缝和棱
    for k, (base, dark, long, wide) in enumerate((("#a19a89", "#6d675a", 1.0, .16), ("#5b8f89", "#31504c", .5, .16), ("#8b8475", "#5a5447", 1.0, .34)), 1):
        here = slot == k
        block = np.floor(v / long).astype(int)
        gap = np.minimum(np.minimum(v % long, long - v % long), side * wide * 2 / 2)
        luck = rng.random((8, 3)).astype("f4")[block % 8]
        part = np.empty((h, w, 3), "f4")
        part[:] = srgb(base)
        part *= (.93 + (.10 if k == 3 else .20) * (luck[..., 0] - .3) + .035 * mid + .03 * fine)[..., None]
        if k == 2:                                                                  # 釉面掉了露出砖胎
            mix(part, srgb("#a08a68"), step(.75, 1.35, mid + .5 * low) * .9)
            mix(part, srgb("#7fb0a4"), step(.55, .8, luck[..., 1]) * .35)
        mix(part, part * 1.18, np.exp(-((gap - .020) / .009) ** 2) * .7)
        mix(part, srgb(dark), (1 - step(.004, .013, gap)) * .85)
        gone = (luck[..., 2] > .90) & (k != 3)
        body = step(-.0010, .0022, side * wide + .0011 * mid - .0012)                # 边上只啃掉一两毫米，条石是直的
        alpha = np.where(here, body * np.where(gone, .0, 1), alpha)
        colour = np.where(here[..., None], part, colour)
    image = np.concatenate([np.clip(colour, 0, 1), np.clip(alpha, 0, 1)[..., None]], -1)
    Image.fromarray((image[::-1] * 255 + .5).astype("u1"), "RGBA").save(Path(out) / "road_lines.png")
    return "road_lines.png"


KINDS = {"tar": tar, "slab": slab, "stone": stone, "brick": brick, "marks": marks, "lines": lines}


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--only", default="")
    args.add_argument("--out", default=str(OUT))
    args.add_argument("--jobs", type=int, default=2)
    args = args.parse_args()
    Path(args.out).mkdir(parents=True, exist_ok=True)
    names = [n for n in args.only.split(",") if n] or list(KINDS)
    if len(names) == 1:
        print(KINDS[names[0]](args.out))
        return
    with ProcessPoolExecutor(min(args.jobs, len(names))) as pool:
        for job in [pool.submit(KINDS[n], args.out) for n in names]:
            print(job.result(), flush=True)


if __name__ == "__main__":
    main()
