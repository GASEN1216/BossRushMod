"""每座岛的地形网格 out/mesh/land_<岛>_<格>.bytes（按 44 m 分格，看不见的崖壁不画）。

顶面仍是原来那块平面、那条边界（走路、碰撞、导航都不变）；边界外翻出宽窄不一的草缘，草缘以下是一层层错开的崖壁，
收向岛底。桥口处不外翻，免得顶穿桥面。边上零散的岩石只摆在边界外，也只露出地面一点点。
旧石头的重做和崖外小岛见 rocks.py，也并在这张网格里。
岸缘的采样另存 Build/sky_surface/rim_<岛>.npz，plants.py 用它挂藤、披草。
顶点：法线 w = 遮蔽；颜色 r = 岩石程度、g = 离地面多深 / 48 m、b = 单块色差。
"""
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import falls  # noqa: E402
import geo  # noqa: E402
import rocks  # noqa: E402
import rootwork  # noqa: E402

STEP, CELL = .9, 44.0
DEPTHS = np.array([.55, 1.0, 1.6, 2.3, 3.1, 4.1, 5.3, 6.7, 8.3, 10.2, 12.4, 15, 18, 22, 27, 33, 40, 48])


def seed(*key):
    return zlib.crc32("/".join(map(str, key)).encode())


def bridges():
    out = []
    for n in geo.names("VIS_Ground_"):
        if n[11:] not in geo.ISLANDS:
            m = geo.load(n)
            out.append(m["v"][m["t"]])
    return np.concatenate(out)


def nearest(points, tris):
    """每个点到一组三角形（俯视）边的最近距离；落在里面算 0。"""
    p = points[:, None, [0, 2]]
    a, b, c = (tris[None, :, k][..., [0, 2]] for k in range(3))
    best, inside = np.full(len(points), 1e9), np.zeros((len(points), len(tris)), int)
    for q, r in ((a, b), (b, c), (c, a)):
        d = r - q
        t = np.clip(((p - q) * d).sum(-1) / np.maximum((d * d).sum(-1), 1e-9), 0, 1)
        best = np.minimum(best, np.linalg.norm(p - q - d * t[..., None], axis=-1).min(1))
        inside += np.sign(d[..., 0] * (p - q)[..., 1] - d[..., 1] * (p - q)[..., 0]).astype(int)
    return np.where((np.abs(inside) == 3).any(1), 0, best)


def smooth(v, sigma):
    """沿闭合边界磨平。"""
    n = len(v)
    k = np.minimum(np.arange(n), n - np.arange(n))
    g = np.exp(-.5 * (k / sigma) ** 2)
    g = np.fft.rfft(g / g.sum())
    return np.fft.irfft(np.fft.rfft(v, axis=0) * (g[:, None] if v.ndim > 1 else g), n, axis=0)


def rim(sid):
    p, s, total = geo.resample(geo.loop("VIS_Ground_" + sid), STEP)
    d = np.roll(p, -1, 0) - np.roll(p, 1, 0)
    out = np.stack([d[:, 2], np.zeros(len(p)), -d[:, 0]], -1)
    out = smooth(out / np.linalg.norm(out, axis=1, keepdims=True), 3.2)
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    near = nearest(p, bridges())
    mouth = 1 - np.clip((near - .3) / 2.6, 0, 1)
    mouth = mouth * mouth * (3 - 2 * mouth)
    a, b = geo.Noise(seed(sid, 1), round(total / 19)), geo.Noise(seed(sid, 2), round(total / 6.5))
    wide = 1.75 + 1.35 * a.at(s / total * a.wrap) + .55 * b.at(s / total * b.wrap, 3.3)
    wide = np.clip(wide, .55, 3.7) * (1 - mouth) + .10 * mouth
    notch, calm = np.zeros(len(p)), np.zeros(len(p))
    fall = falls.spot(sid, p, s, total)
    if fall:
        # 瀑布那一段：草缘放宽，中间挖一道浅槽，底下的崖壁收平让水落得下去
        _, span, away = fall
        ease = lambda v: (lambda u: u * u * (3 - 2 * u))(np.clip(v, 0, 1))
        wide = np.maximum(wide, 2.75 * ease((span / 2 + 4.5 - away) / 3.0))
        notch, calm = ease((span / 2 + 1.0 - away) / 1.1), ease((span / 2 + 3.4 - away) / 2.6)
    return dict(p=p, s=s, total=total, out=out, mouth=mouth, wide=smooth(wide, .8), notch=notch, calm=calm)


def boulder(rng, size):
    """一块石头：削过几刀的球，底平顶斜。单位网格 → 位置、三角。"""
    n_a, n_h = 11, 7
    a = np.arange(n_a) / n_a * 2 * np.pi
    h = np.linspace(-.5, 1, n_h) * np.pi / 2
    ball = np.stack([np.cos(h)[:, None] * np.cos(a)[None], np.repeat(np.sin(h)[:, None], n_a, 1), np.cos(h)[:, None] * np.sin(a)[None]], -1).reshape(-1, 3)
    for _ in range(9):
        cut = rng.normal(0, 1, 3) * (1, .7, 1)
        cut /= np.linalg.norm(cut)
        over = np.maximum(ball @ cut - rng.uniform(.52, .82), 0)
        ball -= over[:, None] * cut
    ball *= size * np.array([rng.uniform(.8, 1.3), rng.uniform(.55, .8), rng.uniform(.8, 1.3)])
    t = []
    for j in range(n_h - 1):
        for i in range(n_a):
            q = (j * n_a + i, j * n_a + (i + 1) % n_a, (j + 1) * n_a + i, (j + 1) * n_a + (i + 1) % n_a)
            t += [(q[0], q[2], q[1]), (q[1], q[2], q[3])]
    turn = rng.random() * 6.2832
    c, k = np.cos(turn), np.sin(turn)
    ball = ball @ np.array([[c, 0, k], [0, 1, 0], [-k, 0, c]])
    return ball, np.array(t)


def flat(p, t):
    """拆成不共点的三角，棱角才硬。"""
    q = p[t].reshape(-1, 3)
    f = np.cross(q[1::3] - q[::3], q[2::3] - q[::3])
    return q, np.repeat(f, 3, 0), np.arange(len(q)).reshape(-1, 3)


def make(sid):
    x, ground, z, w, d = geo.ISLANDS[sid]
    x_, z_ = x, z
    r = rim(sid)
    p, s, total, out, mouth, wide, notch, calm = (r[k] for k in ("p", "s", "total", "out", "mouth", "wide", "notch", "calm"))
    n = len(p)
    u = s / total
    chunks = []

    # 顶面：原来的三角，照抄
    top = geo.load("VIS_Ground_" + sid)
    chunks.append((geo.pack(top["v"], np.tile([0., 1, 0], (len(top["v"]), 1)), (0, 0, .5, 0), top["v"][:, [0, 2]]), top["t"]))

    # 外翻的草缘
    rings = [(-.35, -.004, 0), (.0, -.004, 0), (.34, -.035, 0), (.68, -.15, .02), (.92, -.36, .22), (1.02, -.62, .75)]
    pos, rock, depth, ao = [], [], [], []
    drop = np.where(mouth > .5, 1.0, wide)
    for o, h, k in rings:
        off = o * np.where(o < 0, 1, wide)
        cut = notch * (.33 if o > 0 else 0)
        pos.append(p + out * off[:, None] + np.array([0, 1, 0]) * ((h * np.minimum(drop, 1.6) if o > 0 else np.full(n, h)) - cut)[:, None])
        rock.append(np.maximum(np.full(n, float(k)), notch * .85 if o > 0 else 0))
        depth.append(np.zeros(n))
        ao.append(np.ones(n))
    base = pos[-1][:, 1].copy()
    # 崖壁：层理让每一圈忽进忽出，越往下越收
    big, mid, fine = geo.Noise(seed(sid, 3), round(total / 16)), geo.Noise(seed(sid, 4), round(total / 5)), geo.Noise(seed(sid, 5), round(total / 1.9))
    centre = np.array([x, 0, z])
    for i, down in enumerate(DEPTHS):
        ledge = mid.at(u * mid.wrap, down / 2.4)
        ledge = np.sign(ledge) * np.abs(ledge) ** .6
        bulge = big.at(u * big.wrap, down / 13)
        o = wide * 1.02 - .55 * np.exp(-((down - .9) / .8) ** 2) + ledge * (.35 + .75 * min(down / 6, 1)) + bulge * min(down / 9, 1) * 3.4 + fine.at(u * fine.wrap, down / .9) * .22
        o = np.where(mouth > .3, np.minimum(o, .1 - down * .12), o)
        o = o * (1 - .85 * calm) + (wide * .84 - .05 * down) * .85 * calm
        q = p + out * o[:, None]
        pull = .66 * (down / DEPTHS[-1]) ** 1.35 * (1 + .25 * big.at(u * big.wrap + 7.7, 2.2))
        q = q + (centre - q) * np.array([1, 0, 1]) * pull[:, None]
        q[:, 1] = base - down + mid.at(u * mid.wrap + 31, down / 3) * .18
        pos.append(q)
        rock.append(np.ones(n))
        depth.append(np.full(n, down))
        # 檐下、凹处暗
        ao.append(np.clip(.42 + .58 * min(down / 3.2, 1) + ledge * .16, .25, 1) * (1 - .35 * down / DEPTHS[-1]))
    k = len(pos)
    pos = np.concatenate(pos)
    a = (np.arange(k - 1)[:, None] * n + np.arange(n)[None]).reshape(-1)
    b = (np.arange(k - 1)[:, None] * n + (np.arange(n)[None] + 1) % n).reshape(-1)
    t = np.concatenate([np.stack([a, b, a + n], -1), np.stack([b, b + n, a + n], -1)])
    nor = geo.normals(pos, t)
    if nor[:n, 1].mean() < 0:
        t, nor = t[:, ::-1], -nor
    nor[:2 * n] = (0, 1, 0)
    rock, depth, ao = map(np.concatenate, (rock, depth, ao))
    c = np.stack([rock, depth / 48, np.full(len(pos), .5), np.zeros(len(pos))], -1)
    chunks.append((geo.pack(pos, nor, c, pos[:, [0, 2]], ao), t))

    # 岸石：扎堆，半埋在草缘里
    rng = np.random.default_rng(seed(sid, 6))
    count = 0
    for _ in range(int(total / 9)):
        i = rng.integers(n)
        for _ in range(rng.integers(1, 5)):
            j = (i + rng.integers(-3, 4)) % n
            if mouth[j] > .02 or wide[j] < .9 or notch[j] > .05:
                continue
            size = rng.uniform(.35, 1.25) * min(wide[j] / 1.6, 1.3)
            o = max(rng.uniform(.62, 1.25) * wide[j], size * 1.15)
            v, tri = boulder(rng, size)
            v = v + p[j] + out[j] * o
            v[:, 1] += -.30 * min(wide[j], 1.6) * (o / wide[j]) ** 2 - size * .22
            v[:, 1] -= max(v[:, 1].max() - ground - .32, 0)
            chunks.append(rocks.carve(v, v[:, 1].min(), "%s/rim/%.4f" % (sid, rng.random())))
            count += 1
    # 泉水两侧与水里的石头
    if notch.any():
        mid, span, away = falls.spot(sid, p, s, total)
        for x, o, size in [(sign * (span / 2 + dx), o, size) for sign in (-1, 1) for dx, o, size in ((.35, .80, .85), (.75, .45, .60), (.05, .30, .46), (1.25, .95, .95))] + [(-.18 * span, .16, .42), (.20 * span, .14, .50), (.10 * span, .62, .34), (-.27 * span, .74, .30)]:
            j = int(np.abs((s - mid - x + total / 2) % total - total / 2).argmin())
            v, tri = boulder(rng, size * rng.uniform(.9, 1.15))
            v = v + p[j] + out[j] * (o * wide[j] + .1)
            v[:, 1] += ground - v[:, 1].max() + (.24 if o < .9 else .05) - .10 * (size < .45) + rng.uniform(-.06, .06)
            chunks.append(rocks.carve(v, v[:, 1].min(), "%s/rim/%.4f" % (sid, rng.random())))
    chunks += rocks.stones(sid) + rocks.islets(sid) + rootwork.boulders(sid)
    v, t = geo.merge(chunks)
    np.savez(geo.GEO.parent / ("rim_%s.npz" % sid), **r)
    made = geo.cells("land_" + sid, v, t, CELL, x_, z_)
    return "%s rim %.0f m, lip %.1f..%.1f, boulders %d, %d cells %d verts %d tris" % (sid, total, wide.min(), wide.max(), count, len(made), sum(m[0] for m in made), sum(m[1] for m in made))


if __name__ == "__main__":
    for sid in sys.argv[1:] or geo.ISLANDS:
        print(make(sid), flush=True)
