# -*- coding: utf-8 -*-
"""潮闸镇切图幕布的近景贴图：写到 ArtSource/Tidegate/surface/near/，同步脚本拷进作者工程的 Textures/Curtain/。

  deck_a / deck_s   旧木板图集：横 2.4 米、竖 8 条，每条 0.30 米（板宽 0.26 米，两边各留 2 厘米给板侧面）。
                    u = 0 是栈桥尽头，钉眼落在托梁上（0.20 / 1.15 / 2.10 米），构建器 TidegateCurtain.cs 按同一口径铺。
  iron_a / iron_s   刷过厚漆的铸铁，1 米一循环；A = 漆面遮罩（0 = 露锈，不吃材质底色）。

幕布镜头离木板 3.5–6.5 米（约 2–3 毫米 / 像素），地图里那套 512 px 的平铺图放大了会糊，所以单画一套。
通道口径与 build_tidegate_surface.py 相同：_a 反照率 + 遮罩，_s = 法线 xy、粗糙度、凹处遮蔽。

用法：python -X utf8 tools/build_tidegate_curtain_textures.py [--only deck,iron] [--sheet 预览图.jpg]
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import fft, ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_tidegate_surface import F, Tile, lit, mix, save, srgb, step  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "ArtSource/Tidegate/surface/near"
STRIPS, STRIP = 8, .30                                                                # 图集里几条板、每条占多宽（米）
NAILS = (.20, 1.15, 2.10)                                                             # 托梁离尽头几米


class Near(Tile):
    """同一张画布，频带噪声改用单精度实数变换：2048 像素一层从一秒多降到两三百毫秒。"""

    def __init__(self, n, metres, seed):
        super().__init__(n, metres, seed)
        self.fx, self.fy = np.meshgrid(np.arange(n // 2 + 1, dtype=F), (np.fft.fftfreq(n) * n).astype(F))

    def band(self, coarse, fine, stretch=(1, 1)):
        low, high = self.m / coarse, min(self.m / fine, self.n * .48)
        f = np.hypot(self.fx * stretch[0], self.fy * stretch[1])
        window = np.exp(-((np.log(np.maximum(f, 1e-3)) - np.log((low * high) ** .5)) / (np.log(high / low) / 2)) ** 2).astype(F)
        raw = fft.irfft2(fft.rfft2(self.rng().standard_normal((self.n, self.n), F), workers=2) * window, s=(self.n, self.n), workers=2)
        return raw / raw.std()


def cracks_along(t, rng, r, y, lines, count, reach, width):
    """顺着木纹走的干裂：两头收尖、中间宽窄不一，跟着纹理一起弯。reach / width 是长度与半宽范围（米）。"""
    out = np.zeros((t.n, t.n), F)
    rows = t.n // STRIPS
    for strip in range(STRIPS):
        s = slice(strip * rows, (strip + 1) * rows)
        X, Y, bend = t.X[s], y[s], lines[s]
        for _ in range(rng.integers(*count)):
            from_end = rng.random() < .42                                             # 一半从板头裂进来
            start, length, at, half = (0. if from_end else rng.uniform(0, t.m)), rng.uniform(*reach), rng.uniform(-.105, .105), rng.uniform(*width)
            along = ((X - start) % t.m) / length
            shape = np.sqrt(np.clip(1 - along, 0, 1)) * (1. if from_end else np.sqrt(np.clip(along * 6, 0, 1))) * (along < 1)
            path = at + bend * .8 + .0028 * np.sin(X * rng.uniform(9, 17) + rng.uniform(0, 6.3))
            wide = half * shape * (.55 + .45 * np.sin(X * rng.uniform(30, 60) + rng.uniform(0, 6.3)) ** 2)
            out[s] = np.maximum(out[s], step(1.35, .55, np.abs(Y - path) / np.maximum(wide, 1e-5)) * (wide > 1e-4))
    return out


def deck(t):
    rng = t.rng()
    r = np.floor(t.V * STRIPS).astype(int) % STRIPS
    y = ((t.V * STRIPS) % 1 - .5) * STRIP
    rnd = rng.random((STRIPS, 8), F)
    # 木节：纹理绕着它走
    knots, swirl = np.zeros((t.n, t.n), F), np.zeros((t.n, t.n), F)
    heart = np.zeros((t.n, t.n), F)
    for strip in range(STRIPS):
        for _ in range(rng.integers(1, 4)):
            cx, cy, rad = rng.uniform(.1, 2.3), rng.uniform(-.085, .085), rng.uniform(.007, .019)
            dx = (t.X - cx + t.m / 2) % t.m - t.m / 2
            here = r == strip
            d = np.hypot(dx * .50, y - cy)
            knots = np.maximum(knots, step(rad * 1.12, rad * .86, d) * here)
            heart = np.maximum(heart, step(rad * .55, rad * .2, d) * here)
            swirl += np.exp(-(d / (rad * 2.6)) ** 2) * np.sign(y - cy) * rad * 1.35 * here
    # 年轮：板从原木上锯下来，截到的是一圈圈锥面，板心出「山形纹」、两边是直纹
    lines = .0045 * t.band(1.1, .3, (5, 1)) + .0016 * t.band(.22, .07, (9, 1))
    pith, deep, lean = (rnd[..., 0] - .5) * .16, .018 + rnd[..., 1] * .075, (rnd[..., 2] - .5) * .050
    wave = .014 * np.sin(t.X * 2 * np.pi / t.m * 2 + rnd[r, 3] * 6.3) + lean[r] * np.sin(t.X * 2 * np.pi / t.m)
    away = np.hypot(y + swirl + lines - pith[r], deep[r] + wave)
    ring = (away / (.0050 + .0030 * rnd[r, 4])) % 1
    late = step(.45, .90, ring) * step(1.0, .93, ring)                                 # 晚材：窄、深、硬，风化后比早材高
    fibre = t.band(.010, .0028, (34, 1))
    streak = t.band(.045, .012, (26, 1))
    # 颜色：海边晒了多年的硬木，底子暖褐、面上发灰；每块板不一样
    base = np.stack([srgb(c) for c in ("#96795a", "#8a6b4b", "#a2876a", "#7f6549", "#9b8062", "#8f7458", "#a58a68", "#866a4e")])[r]
    c = base * (.86 + .24 * rnd[r, 5])[..., None] * (1.03 - .30 * late + .075 * fibre + .055 * streak)[..., None]
    silver = step(.30, .92, t.cloud(.9, .05) * .62 + .45 * rnd[r, 6] + .05 * fibre)
    c = mix(c, srgb("#a39a8b") * (.93 - .20 * late + .08 * fibre + .05 * streak)[..., None], silver * .72)
    c = mix(c, srgb("#54392a") * (.8 + .4 * t.cloud(.02, .004))[..., None], knots * .85)
    c = mix(c, srgb("#2c1e16"), heart * .7)
    # 走得多的板心磨亮，板边和板缝边上吃进黑泥
    tread = np.exp(-(y / .085) ** 2) * step(.35, .8, t.cloud(1.2, .12, .6))
    c = mix(c, c * 1.13 + .012, tread * .55)
    grime = step(.088, .132, np.abs(y) + .010 * t.band(.10, .02, (3, 1)))
    c = mix(c, c * srgb("#8f7c69"), grime * .72)
    side = step(.1285, .1315, np.abs(y))                                                # 板侧面：锯痕、一直潮着
    c = mix(c, c * srgb("#8b7a6c") * (.92 + .12 * np.sin(t.X * 2 * np.pi / .0132 + 1.5 * t.band(.1, .03)))[..., None], side)
    # 尽头和板边长的青苔
    damp = np.exp(-((t.X % t.m) / .34) ** 2)
    moss = step(.80, 1.06, t.cloud(.45, .012, .74) + .30 * damp + .26 * grime)
    c = mix(c, mix(srgb("#3f4630"), srgb("#646842"), t.cloud(.05, .006)), moss * .62)
    split = cracks_along(t, rng, r, y, swirl * .8 + lines, (6, 11), (.12, .85), (.0006, .0021))
    hair = step(2.2, 2.9, t.band(.030, .008, (30, 1)) + .3 * (rnd[r, 7] - .5))
    c = mix(c, srgb("#1e1611"), np.clip(split * .92 + hair * .35, 0, 1))
    pale = np.clip(nd.gaussian_filter(split, (3.0, 1), mode="wrap") - split, 0, 1)      # 裂口两边翘起来的木茬发白
    c = mix(c, c * 1.30 + .02, pale * .8)
    # 钉：两颗一排钉在托梁上，锈水顺着木纹洇开
    head, stain, dent = (np.zeros((t.n, t.n), F) for _ in range(3))
    for strip in range(STRIPS):
        for nx in NAILS:
            for side_y in (-.074, .074):
                x0, y0, size = nx + rng.uniform(-.009, .009), side_y + rng.uniform(-.010, .010), rng.uniform(.0046, .0062)
                dx = (t.X - x0 + t.m / 2) % t.m - t.m / 2
                here = (r == strip).astype(F)
                d = np.hypot(dx, y - y0)
                head = np.maximum(head, step(size, size * .72, d) * here)
                dent = np.maximum(dent, step(size * 2.4, size, d) * here)
                run = np.where(dx > 0, .085, .050) * rng.uniform(.6, 1.35)
                stain = np.maximum(stain, np.exp(-(np.abs(dx) / run) ** 1.2 - ((y - y0) / (.0052 + .06 * np.abs(dx) * .12)) ** 2) * here)
    c = mix(c, c * srgb("#7a4a30") * 1.25, stain * .85)
    c = mix(c, c * .62, dent * (1 - head) * .8)
    c = mix(c, mix(srgb("#5b3524"), srgb("#8a5a3c"), t.cloud(.01, .003)), head)
    h = (.00034 * late * (1 - .6 * tread) + .00016 * fibre + .00012 * streak - .0030 * split - .0007 * hair + .0009 * pale
         - .0012 * dent * (1 - head) - .0002 * head + .0006 * moss * t.cloud(.02, .004) - .0004 * knots + .0010 * heart * -1)
    rough = np.clip(.80 + .08 * silver - .16 * tread + .10 * split + .08 * moss - .26 * head - .06 * late, .3, .97)
    c = c * (1 + .035 * (.6 * t.band(.010, .003) + .5 * t.band(.05, .012)))[..., None]
    return c, h.astype(F), rough, .0024, None, 1.9


def iron(t):
    """厚漆铸铁：漆刷过好几遍，磕掉的地方一圈旧漆、里面是锈；锈水往下淌，整体有铸造的麻点。"""
    chip_field = .46 * t.cloud(.075, .005, .74) + .80 * t.cloud(.46, .07, .60) + .016 * t.band(.012, .004)
    cut = float(np.quantile(chip_field, .935))                                          # 成片地掉：一处掉得狠，别处大面积还是漆
    chip = step(cut, cut + .012, chip_field)
    old = step(cut - .030, cut - .018, chip_field) * (1 - chip)                         # 掉漆边上露出的上一层漆
    c = srgb("#cfd0ca") * (.90 + .13 * t.cloud(.5, .03) + .020 * t.band(.02, .005))[..., None]
    c = mix(c, c * .80, step(.55, .9, t.cloud(.30, .02)) * .6)                          # 日晒发乌的斑
    c = mix(c, srgb("#efe9da"), old * .55)
    rust = mix(srgb("#4b2e21"), srgb("#744a31"), t.cloud(.030, .004))
    rust = mix(rust, srgb("#35241c"), step(.55, .9, t.cloud(.05, .006)) * .75)
    s = t.n / t.m
    run = nd.uniform_filter1d(np.roll(chip, -int(.045 * s), 0), int(.090 * s), axis=0, mode="wrap") * step(.1, 1.3, t.band(.014, .005, (1, .12)))
    halo = np.clip(nd.gaussian_filter(chip, .004 * s, mode="wrap") * 1.7 * (1 - chip), 0, 1)
    c = mix(c, c * srgb("#c98d62"), np.clip(run * 1.5 + halo * .7, 0, 1) * .85)
    salt = step(.60, .92, t.cloud(.16, .01, .66)) * step(-.4, 1.1, t.band(.03, .010, (1, .2)))
    c = mix(c, srgb("#e9e6dc"), salt * .22)
    c = mix(c, rust, chip)
    pit = t.spots(900, .0008, .0026, .7)
    h = (.00002 * t.band(.009, .003) + .00030 * t.band(.16, .05) - .00095 * chip - .00035 * old + .0005 * chip * t.cloud(.012, .003) - .0006 * pit)
    rough = .44 + .42 * chip + .10 * old + .10 * salt + .05 * t.band(.05, .012) * (1 - chip)
    mask = 1 - np.clip(chip * 1.2 + run * .35, 0, 1)
    return c, h.astype(F), np.clip(rough, .25, .97), .0016, mask, 1.8


KINDS = {"deck": (deck, 2048, 2.4, 61), "iron": (iron, 1024, 1.0, 62)}


def job(kind, out):
    make, size, metres, seed = KINDS[kind]
    t = Near(size, metres, seed)
    c, h, rough, depth, mask, bump = make(t)
    ao = t.cavity(h, .012, depth) * (.40 + .60 * t.cavity(h, .004, depth * .6))
    nx, ny = t.normal(h, bump)
    a = np.clip(c, 0, 1)
    if mask is not None:
        a = np.concatenate([a, mask[..., None].astype(F)], -1)
    s = np.stack([nx * .5 + .5, ny * .5 + .5, np.broadcast_to(rough, h.shape), ao], -1)
    save(out / (kind + "_a.png"), a)
    save(out / (kind + "_s.png"), s)
    return a, s


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only")
    ap.add_argument("--out", default=str(OUT))
    ap.add_argument("--sheet")
    a = ap.parse_args()
    shots = []
    for kind in a.only.split(",") if a.only else KINDS:
        colour, surface = job(kind, Path(a.out))
        if a.sheet:
            shown = colour[..., :3] if kind == "deck" else mix(colour[..., :3], colour[..., :3] * srgb("#59646b"), colour[..., 3])
            shots.append(Image.fromarray((np.clip(lit(shown, surface)[::-1], 0, 1) * 255).astype("u1")).resize((1024, 1024), Image.LANCZOS))
        print(kind, "ok")
    if a.sheet:
        wide = Image.new("RGB", (1024 * len(shots), 1024))
        for i, im in enumerate(shots):
            wide.paste(im, (1024 * i, 0))
        wide.save(a.sheet, quality=92)
    print("TIDEGATE_CURTAIN_TEXTURES_OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
