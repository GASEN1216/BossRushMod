"""共用网格与两张大贴图：草块、云海面、雾片；云海高度图、地表层的平均色。

  out/mesh/grass_0..2.bytes   8 × 8 m 一块草，三角叶片；形状在着色器里按遮罩长出来
  out/mesh/cloud.bytes        跟着镜头走的云海面（同心加密）
  out/mesh/mist.bytes         岛缘的薄雾片
  out/mesh/motes.bytes        花絮 / 流萤；out/mesh/petals.bytes 花树下的落瓣和落叶
  out/cloud.png               R 高度、G 褶皱遮蔽、BA 坡度；一张 240 m，四边可拼
  out/SkyConsts.hlsl          各层贴图的线性平均色，草叶根部要和地皮同色
"""
import sys
from pathlib import Path

import numba
import numpy as np
from PIL import Image
from scipy import ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import paint  # noqa: E402

BLOCK = 8.0


def grass(k, density):
    """一片叶三个顶点。位置 = (根 x, 0 或 1, 根 z)，uv = (左右 -1/0/1, 宽)，颜色 = 朝向、高矮、倾斜、色差。"""
    rng = np.random.default_rng(700 + k)
    clumps = int(BLOCK * BLOCK * density / 5)
    c = rng.random((clumps, 2)) * BLOCK
    root = (np.repeat(c, 5, 0) + rng.normal(0, .055, (clumps * 5, 2))) % BLOCK
    n = len(root)
    look = np.stack([(np.repeat(rng.random(clumps), 5) + rng.normal(0, .11, n)) % 1, np.clip(np.repeat(rng.random(clumps), 5) * .6 + rng.random(n) * .4, 0, 1),
                     rng.random(n), np.clip(np.repeat(rng.random(clumps), 5) * .7 + rng.random(n) * .3, 0, 1)], -1)
    order = np.argsort(root[:, 0] // 2 * 8 + root[:, 1] // 2)
    root, look = root[order], look[order]
    p = np.zeros((n, 3, 3))
    p[..., 0], p[..., 2] = root[:, None, 0], root[:, None, 1]
    p[:, 2, 1] = 1
    uv = np.zeros((n, 3, 2))
    uv[:, 0, 0], uv[:, 1, 0], uv[..., 1] = -1, 1, rng.uniform(.030, .052, n)[:, None]
    v = geo.pack(p.reshape(-1, 3), np.tile([0., 1, 0], (n * 3, 1)), np.repeat(look, 3, 0), uv.reshape(-1, 2))
    return geo.save("grass_%d" % k, v, [np.arange(n * 3)])


def cloud_mesh():
    """镜头里那一片 1.75 m 一格，往外 3.5 m、7 m，半径 210 m。整张按 7 m 一步跟着镜头挪，格子要能整除 7，云头才不会随脚步变形。"""
    half = np.r_[np.arange(0, 70, 1.75), np.arange(70, 126, 3.5), np.arange(126, 211, 7.0)]
    r = np.r_[-half[:0:-1], half]
    x, z = np.meshgrid(r, r)
    n = len(r)
    p = np.stack([x.reshape(-1), np.zeros(n * n), z.reshape(-1)], -1)
    i, j = np.meshgrid(np.arange(n - 1), np.arange(n - 1), indexing="ij")
    q = (i * n + j).reshape(-1)
    t = np.concatenate([np.stack([q, q + n, q + 1], -1), np.stack([q + 1, q + n, q + n + 1], -1)])
    return geo.save("cloud", geo.pack(p, np.tile([0., 1, 0], (len(p), 1)), (0, 0, 0, 0), p[:, [0, 2]]), [t])


@numba.njit(cache=True)
def heap(h, cx, cy, cr, cz):
    """一堆半球取最高：积云顶从上往下看就是这个样子。"""
    n = h.shape[0]
    for k in range(len(cx)):
        r = cr[k]
        for j in range(int(cy[k] - r), int(cy[k] + r) + 1):
            for i in range(int(cx[k] - r), int(cx[k] + r) + 1):
                d = ((i - cx[k]) ** 2 + (j - cy[k]) ** 2) / (r * r)
                if d < 1:
                    z = cz[k] + r * np.sqrt(1 - d)
                    y, x = j % n, i % n
                    if z > h[y, x]:
                        h[y, x] = z


def cloud():
    n = 1024
    rng = np.random.default_rng(900)
    base = paint.band(901, 2, 5, n=n) * 26 + paint.band(902, 5, 14, n=n) * 10
    h = base - 20
    for count, low, high, sink in ((150, 42, 88, .78), (900, 16, 38, .55), (5200, 6, 15, .30)):
        c = rng.random((count, 2)) * n
        r = rng.uniform(low, high, count)
        on = h[c[:, 1].astype(int) % n, c[:, 0].astype(int) % n]
        keep = rng.random(count) < np.clip((on - np.percentile(h, 15)) / np.ptp(h) * 3, .15, 1)
        heap(h, c[keep, 0], c[keep, 1], r[keep], on[keep] - r[keep] * sink)
        h = nd.gaussian_filter(h, 1.2, mode="wrap")
    deep = np.clip(1 - np.maximum(nd.gaussian_filter(h, 26, mode="wrap") - h, 0) / 34, 0, 1)
    low, high = np.percentile(h, .3), np.percentile(h, 99.7)
    # 坡度单独存：8 位高度求差会有台阶。这里按云海 17 m 高、240 m 一张算好
    metres = (h - low) / (high - low) * 17
    gx, gz = (np.roll(metres, -1, 1) - np.roll(metres, 1, 1)) / (480 / n), (np.roll(metres, 1, 0) - np.roll(metres, -1, 0)) / (480 / n)
    tilt = lambda g: np.clip(.5 - g / np.sqrt(gx * gx + gz * gz + 1) * .5, 0, 1)
    out = np.stack([np.clip((h - low) / (high - low), 0, 1), deep, tilt(gx), tilt(gz)], -1)
    Image.fromarray((out * 255 + .5).astype(np.uint8)).save(geo.OUT / "cloud.png")


def mist(count=26):
    """每座岛外围、桥两侧几片横着的薄雾；位置写死在网格里，飘动在着色器里做。"""
    rng = np.random.default_rng(910)
    p, uv, c = [], [], []
    for sid, (x, y, z, w, d) in geo.ISLANDS.items():
        r = np.load(geo.GEO.parent / ("rim_%s.npz" % sid))
        n = int(float(r["total"]) / 17)
        for k in rng.choice(len(r["p"]), n, replace=False):
            o = r["p"][k] + r["out"][k] * rng.uniform(3, 11)
            size = rng.uniform(9, 19) * np.array([1.7, 1])
            a = np.arctan2(r["out"][k][2], r["out"][k][0]) + np.pi / 2 + rng.normal(0, .3)
            e, f = np.array([np.cos(a), 0, np.sin(a)]) * size[0], np.array([-np.sin(a), 0, np.cos(a)]) * size[1]
            o = o + [0, -rng.uniform(1.6, 7.5), 0]
            seed = rng.random(3)
            for s, t in ((0, 0), (1, 0), (1, 1), (0, 1)):
                p.append(o + e * (s - .5) + f * (t - .5))
                uv.append((s, t))
                c.append((*seed, rng.uniform(.55, 1) if s + t == 0 else c[-1][3]))
    p, uv, c = np.array(p), np.array(uv, float), np.array(c)
    b = np.arange(len(p) // 4)[:, None] * 4
    return geo.save("mist", geo.pack(p, np.tile([0., 1, 0], (len(p), 1)), c, uv), [np.concatenate([b + [0, 2, 1], b + [0, 3, 2]], 1)])


def motes(count=300):
    """花絮 / 流萤：单位盒里的随机点，着色器让它跟着镜头循环。"""
    rng = np.random.default_rng(920)
    p, c = np.repeat(rng.random((count, 3)), 4, 0), np.repeat(rng.random((count, 4)), 4, 0)
    uv = np.tile([(-1., -1.), (1, -1), (1, 1), (-1, 1)], (count, 1))
    b = np.arange(count)[:, None] * 4
    return geo.save("motes", geo.pack(p, np.tile([0., 1, 0], (len(p), 1)), c, uv), [np.concatenate([b + [0, 2, 1], b + [0, 3, 2]], 1)])


def petals():
    """花树下的落瓣、金叶树下的落叶：起点在旧树冠的位置，颜色 a = 落多高 / 25 m，法线 x 正负分花瓣与黄叶。"""
    import plants
    rng = np.random.default_rng(930)
    p, c, n = [], [], []
    for sid in geo.ISLANDS:
        ground = geo.ISLANDS[sid][1]
        for centre, r, mat in plants.blobs(sid):
            if mat not in ("Blossom", "LeafGold"):
                continue
            for _ in range(3 if mat == "Blossom" else 2):
                at = centre + r * rng.uniform(-.8, .8, 3) * (1, .3, 1)
                tall = at[1] - ground
                if not 1 < tall < 25:
                    continue
                p.append(at)
                c.append((*rng.random(3), tall / 25))
                n.append((1. if mat == "Blossom" else -1., .2, 0))
    k = len(p)
    p, c, n = (np.repeat(np.array(x), 4, 0) for x in (p, c, n))
    uv = np.tile([(-1., -1.), (1, -1), (1, 1), (-1, 1)], (k, 1))
    b = np.arange(k)[:, None] * 4
    return geo.save("petals", geo.pack(p, n, c, uv), [np.concatenate([b + [0, 2, 1], b + [0, 3, 2]], 1)])


def consts():
    lines = ["// sheets.py 写的：各层贴图的线性平均色（草叶根部、远处的草要和地皮同色）。别手改。"]
    for k, f in enumerate(paint.LAYERS):
        a = np.asarray(Image.open(geo.OUT / "layers" / ("%d_%s_c.png" % (k, f.__name__))), float)[..., :3] / 255
        m = paint.lin(a).mean((0, 1))
        lines.append("#define SKY_MEAN_%s half3(%.4f, %.4f, %.4f)" % (f.__name__.upper(), *m))
        lines.append("#define SKY_%s %d" % (f.__name__.upper(), k))
    (geo.OUT.parent / "SkyConsts.hlsl").write_text("\n".join(lines) + "\n", encoding="utf8", newline="\n")
    print("\n".join(lines[1:]))


if __name__ == "__main__":
    print([grass(k, d) for k, d in enumerate((46, 46, 46))], cloud_mesh(), mist(), motes(), petals())
    cloud()
    consts()
