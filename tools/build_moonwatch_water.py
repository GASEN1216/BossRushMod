"""望月川水面贴图：ArtSource/Moonwatch/surface/out/water.png，512 见方、四边接得上。
  RG  波纹坡度（0.5 = 平）。随机相位的水波谱，波峰略尖、波谷略平，一张铺 6 m 左右
  B   泡沫花边：水沫聚成的网眼，越亮越先出现（着色器拿白水强度当阈值去切）
  A   大块起伏：风吹过水面的暗斑、天上的云影
用法：python -X utf8 tools/build_moonwatch_water.py [--sheet 预览.jpg]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parents[1]
SIZE = 512
OUT = ROOT / "ArtSource/Moonwatch/surface/out/water.png"


def spectrum(rng, low, high, power, spread=None):
    """带通随机场：波长在 low..high 个周期之间，幅度按波数的 power 次方衰减。"""
    k = np.fft.fftfreq(SIZE) * SIZE
    x, y = np.meshgrid(k, k)
    r = np.hypot(x, y)
    amp = np.where((r >= low) & (r <= high), np.maximum(r, 1e-6) ** power, 0)
    amp = amp * np.exp(-np.maximum(r - high * .7, 0) ** 2 / (high * .2) ** 2)
    if spread is not None:                                   # 主波向 +X，两侧渐弱
        amp = amp * (.35 + .65 * np.abs(x / np.maximum(r, 1e-6)) ** spread)
    field = np.fft.ifft2(amp * np.exp(2j * np.pi * rng.random((SIZE, SIZE)))).real
    return field / field.std()


def slopes(height):
    return (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2, (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / 2


def cells(rng, count, warp):
    """网眼：离最近两个点的距离差，网线处为 0。平移八份铺一圈，边界接得上。"""
    points = rng.random((count, 2)) * SIZE
    around = np.concatenate([points + (i * SIZE, j * SIZE) for i in (-1, 0, 1) for j in (-1, 0, 1)])
    x, y = np.meshgrid(np.arange(SIZE) + .5, np.arange(SIZE) + .5)
    at = np.stack([x + warp[0], y + warp[1]], -1).reshape(-1, 2)
    near = cKDTree(around).query(at, 2)[0]
    return ((near[:, 1] - near[:, 0]) / np.sqrt(SIZE * SIZE / count)).reshape(SIZE, SIZE)


def main():
    rng = np.random.default_rng(20261224)
    h = spectrum(rng, 4, 34, -1.9, 1.2)
    h = np.log1p(np.exp(h * 1.5 + .2)) / 1.5                 # 波谷压平、波峰收圆，像一道道细浪
    h += spectrum(rng, 14, 60, -1.6) * .07
    sx, sy = slopes(h)
    k = 3.1 * max(sx.std(), sy.std())
    sx, sy = np.clip(sx / k, -1, 1), np.clip(sy / k, -1, 1)

    warp = [spectrum(rng, 2, 18, -1.4) * 9 for _ in range(2)]
    big, small = cells(rng, 46, warp), cells(rng, 330, [w * .6 for w in warp])
    lace = np.exp(-(big / .075) ** 1.3) * .85 + np.exp(-(small / .12) ** 1.4) * .55
    drift = spectrum(rng, 2, 26, -1.5)
    lace = lace * (.62 + .30 * np.tanh(drift * 1.1)) + spectrum(rng, 6, 70, -.9) * .05
    lace = ndimage.gaussian_filter(lace, .7, mode="wrap")
    lace = np.clip((lace - np.percentile(lace, 2)) / (np.percentile(lace, 99.6) - np.percentile(lace, 2)), 0, 1)
    # 拉成均匀分布：着色器里「阈值 = 1 - 强度」切出来的面积就等于强度
    order = np.argsort(np.argsort(lace.ravel())) / (lace.size - 1)
    lace = lace * .35 + order.reshape(lace.shape) * .65

    gust = spectrum(rng, 2, 26, -1.35)
    gust = np.clip(.5 + gust * .19, 0, 1)
    out = np.stack([sx * .5 + .5, sy * .5 + .5, lace, gust], -1)
    assert all(np.abs(np.diff(np.concatenate([out[..., i][:, -1:], out[..., i][:, :1]], 1))).mean() < .12 for i in range(4)), "左右接缝"
    OUT.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(np.rint(np.clip(out, 0, 1) * 255).astype("u1"), "RGBA").save(OUT)
    if "--sheet" in sys.argv:
        sheet = Image.new("L", (SIZE * 4, SIZE))
        for i in range(4):
            sheet.paste(Image.fromarray(np.rint(np.clip(out[..., i], 0, 1) * 255).astype("u1")), (SIZE * i, 0))
        sheet.save(sys.argv[sys.argv.index("--sheet") + 1])
    print("MOONWATCH_WATER_OK", OUT.stat().st_size, [round(float(out[..., i].mean()), 3) for i in range(4)])


if __name__ == "__main__":
    main()
