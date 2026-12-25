"""岛缘的瀑布 out/mesh/fall_<岛>.bytes：栅栏外涌出一小片泉水，漫过石滩，从草缘跌进云海。

旧场景的三处瀑布是方块垒的石塔，两处背着镜头，看不见水。新的只放在朝镜头的岸段；河槽、两侧的石头由 terrain.py 挖在走不到的草缘上，
走得到的地面、栅栏、碰撞都不动。水帘按自由落体走，UV.y 记秒数（着色器见 SkyFall.shader）。
顶点：法线 w = 1 水帘 / 0 水雾；水帘颜色 r 离边、g 落程、b 随机、a 浓淡；水雾法线 x = 半径 / 12。
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

# 岛 → (x, z, 水宽)：取岸线上最近的一点
SITES = {"B": (-33, -147, 2.8), "C": (-203, -137, 4.2), "D": (-186, 15, 3.8), "F": (148, -122.5, 3.6), "H": (44, 174, 3.2), "S1": (-299, -124.5, 3.2)}
GRAVITY, LAUNCH, DROP = 6.0, 1.5, 23.0


def spot(sid, p, s, total):
    """瀑布中线在岸线上的弧长、水宽，以及每个岸线采样到中线的距离。没有瀑布返回 None。"""
    if sid not in SITES:
        return None
    x, z, wide = SITES[sid]
    k = int(np.linalg.norm(p[:, [0, 2]] - (x, z), axis=1).argmin())
    away = np.abs(s - s[k])
    return float(s[k]), wide, np.minimum(away, total - away)


def sheet(at, wide, seed, opacity, push, squeeze, rng):
    """一层水帘。at(横向米数) → 岸点、朝外方向、草缘宽。push 往外多推多少米。"""
    cols, flat = 13, 7
    end = (-.25 + np.sqrt(.0625 + 2 * GRAVITY * DROP)) / GRAVITY
    fall = np.linspace(0, 1, 30) ** 1.25 * end
    u = np.linspace(-.5, .5, cols)
    p, uv, c = [], [], []
    for x in u * wide:
        q, out, lip = at(x)
        brink = lip * .90
        wob = .10 * np.sin(x * 2.1 + seed * 9)
        for i in range(flat):
            f = i / flat
            o = .34 + (brink - .34) * f
            p.append(q + out * o + [0, -.135 - .10 * f - .08 * f ** 4, 0])
            uv.append((x, -(brink - o) / 1.25))
            c.append((1 - abs(x) * 2 / wide, 0, seed, opacity * min(1, i / 2.0)))
        for t in fall:
            side = np.array([-out[2], 0, out[0]])
            o = brink + (LAUNCH + wob) * t + push * min(t * 2.5, 1)
            p.append(q + out * o + [0, -.315 - .25 * t - GRAVITY / 2 * t * t, 0] - side * x * squeeze * min(t / 1.1, 1))
            uv.append((x, t))
            c.append((1 - abs(x) * 2 / wide, t / end, seed, opacity))
    n = flat + len(fall)
    p, uv, c = np.array(p), np.array(uv), np.array(c)
    i, j = np.meshgrid(np.arange(cols - 1), np.arange(n - 1), indexing="ij")
    k = (i * n + j).reshape(-1)
    t = np.concatenate([np.stack([k, k + 1, k + n], -1), np.stack([k + 1, k + n + 1, k + n], -1)])
    nor = geo.normals(p, t)
    if nor[:, 1].mean() < 0:
        t, nor = t[:, ::-1], -nor
    return geo.pack(p, nor, c, uv, 1.0), t


def spray(at, wide, rng):
    """水雾：唇口溅起一点，往下越来越大团。"""
    p, uv, c, n = [], [], [], []
    rows = [(rng.uniform(-.4, .4) * wide, 0.05, rng.uniform(.35, .6), .5) for _ in range(4)]
    rows += [(rng.uniform(-.4, .4) * wide, t, rng.uniform(.9, 1.4) + t * .9, .55 + .2 * t) for t in np.linspace(.9, 2.7, 13)]
    for x, t, size, a in rows:
        q, out, lip = at(x)
        o = q + out * (lip * .9 + LAUNCH * t + rng.uniform(0, .5)) + [0, -.3 - .25 * t - GRAVITY / 2 * t * t, 0]
        seed = rng.random(3)
        for s, h in ((0, 0), (1, 0), (1, 1), (0, 1)):
            p.append(o)
            uv.append((s, h))
            c.append((*seed, a))
            n.append((size / 12, 0, 0))
    b = np.arange(len(rows))[:, None] * 4
    return geo.pack(np.array(p), np.array(n), np.array(c), np.array(uv, float), 0.0, raw=True), np.concatenate([b + [0, 2, 1], b + [0, 3, 2]], 1)


def main():
    for old in (geo.OUT / "mesh").glob("fall_*.bytes"):
        old.unlink()
    for k, sid in enumerate(SITES):
        r = np.load(geo.GEO.parent / ("rim_%s.npz" % sid))
        rng = np.random.default_rng(4400 + k)
        s, total = r["s"], float(r["total"])
        mid, wide, _ = spot(sid, r["p"], s, total)
        lead = r["out"][int(np.abs(s - mid).argmin())]
        turn = lambda v, x: np.stack([np.interp((mid + x) % total, np.r_[s, total], np.r_[v[:, i], v[0, i]]) for i in range(3)])

        def at(x):
            out = lead * .7 + turn(r["out"], x) * .3
            q = turn(r["p"], x)
            q[1] = geo.ISLANDS[sid][1]
            return q, out / np.linalg.norm(out), float(np.interp((mid + x) % total, np.r_[s, total], np.r_[r["wide"], r["wide"][0]]))

        chunks = [sheet(at, wide, .13, 1.0, 0, .16, rng), sheet(at, wide * .74, .57, .62, .30, .10, rng), sheet(at, wide * .40, .86, .50, .62, -.10, rng), spray(at, wide, rng)]
        v, t = geo.merge(chunks)
        print(sid, geo.save("fall_" + sid, v, [t]), "brink", np.round(at(0)[0] + at(0)[1] * at(0)[2] * .9, 1).tolist())


if __name__ == "__main__":
    main()
