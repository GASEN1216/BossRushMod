"""零散的重做件：发光蘑菇 out/mesh/caps_<岛>.bytes、池面 out/mesh/pond_<岛>.bytes。

顶点色 rgb = 色调 / 2，a = 发光多少；法线 w = 遮蔽（着色器 Solid 的 _Baked 开着时才读）。
蘑菇站在旧蘑菇的位置上，同样大小，没有碰撞体。
"""
import sys
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import waterwheel  # noqa: E402


def seed(*key):
    return zlib.crc32("/".join(map(str, key)).encode())


KIND = {
    # 盖心、盖面、盖沿、菌褶、菌柄（线性反照率）
    "CrystalLavender": ((.050, .020, .080), (.140, .064, .190), (.370, .240, .410), (.66, .50, .74), (.42, .37, .31)),
    "CrystalTeal": ((.012, .052, .072), (.028, .150, .180), (.150, .370, .330), (.44, .78, .68), (.38, .37, .29)),
}
EMBER = ((.105, .026, .010), (.285, .080, .022), (.560, .300, .115), (.86, .64, .34), (.46, .37, .26))      # 崖边小浮岛上一人多高的那几丛


def cap(rng, foot, r, h, kind, sides, tilt=None, tall=None):
    """一朵菌子：盖面有起伏、盖沿波浪、略歪着头；褶和斑在着色器里画（uv.x = 绕一圈几道褶，uv.y = 离盖心多远）。
    tall =(往哪边歪几米的 x, z)：一人多高的大菌子，柄和盖多分几圈，柄根鼓、柄上带裙。"""
    core, skin, brim, gill, stem = (np.array(x) for x in (kind if isinstance(kind, tuple) else KIND[kind]))
    mix = lambda a, b, t: a * (1 - t) + b * t
    k = np.arange(sides + 1) / sides * 2 * np.pi
    s = r * rng.uniform(.15, .20)
    dome = rng.uniform(1.5, 2.6)                                    # 大 = 平顶，小 = 尖顶
    drop = min(r * rng.uniform(.40, .66), h * .55)
    base = h - drop
    navel = rng.uniform(-.10, .12) * r                              # 盖心凹一点或鼓一点
    lobes = int(round(np.clip(r * rng.uniform(34, 46), 11, 34)))
    a1, a2, a3 = rng.random(3) * 6.2832
    wave = 1 + .055 * np.sin(k * 2 + a1) + .045 * np.sin(k * 3 + a2) + .030 * np.sin(k * 5 + a3)
    flare = .10 * r * np.sin(k * 3 + a3) + .06 * r * np.sin(k * 2 + a1)   # 盖沿一段翘一段垂
    rows = []                                                       # 半径、高、颜色、发光、遮蔽、uv.y、盖沿起伏占几成
    big = r >= .34
    legs = ((1.6, -.06, .55, .35), (.95, base * .30, .85, .70), (.90, base * .92, 1.0, .55))
    if tall is not None:
        legs = ((1.70, -.10, .50, .30), (1.66, base * .05, .56, .42), (1.40, base * .13, .66, .55), (1.10, base * .24, .78, .70), (.96, base * .38, .90, .78), (.90, base * .54, .98, .80), (.88, base * .66, 1.02, .74),
                (1.62, base * .655, 1.10, .80), (1.72, base * .665, 1.16, .95), (1.02, base * .735, 1.10, .85), (.86, base * .78, .98, .62), (.88, base * .88, .92, .50), (1.02, base * .98, .80, .40))
    for q, y, tone, shade in legs:
        if big or q != .95:
            rows.append((s * q, y, stem * tone, 0, shade, -.5, 0))
    rows += [(r * .52, base + drop * .10, gill * .62, .55, .50, 1.6, .2)] * big + [(r * .95, base - r * .015, gill * .92, .85, .80, 1.08, .9), (r, base, brim, .42, 1, 1.0, 1)]
    for f in ((.985, .95, .89, .80, .69, .56, .42, .28, .15, .06) if tall is not None else (.94, .80, .58, .32, .12) if big else (.86, .48)):
        y = base + drop * (1 - f ** dome) + navel * np.exp(-(f / .20) ** 2)
        rows.append((r * f, y, mix(mix(core, skin, min(f * 1.5, 1)), brim, np.clip((f - .66) / .34, 0, 1) ** 1.4), .30 * f ** 3, 1, f, f ** 2))
    rows.append((0, base + drop + navel, core * .9, 0, 1, 0, 0))
    lean = rng.normal(0, .10, 2) * h if tall is None else np.asarray(tall, float)
    p, c, a, uv = [], [], [], []
    for radius, y, color, glow, shade, v, soft in rows:
        out, up = radius * (1 + (wave - 1) * soft), y + flare * soft
        bend = lean * (max(y, 0) / h) ** 2
        p.append(np.stack([np.cos(k) * out + bend[0], up + 0 * k, np.sin(k) * out + bend[1]], -1))
        c.append(np.tile([*color, glow], (sides + 1, 1)))
        a.append(np.full(sides + 1, shade))
        uv.append(np.stack([k / (2 * np.pi) * lobes, np.full(sides + 1, v)], -1))
    m, n = len(p), sides + 1
    p, c, a, uv = (np.concatenate(q) for q in (p, c, a, uv))
    # 盖子歪着：绕柄头转一点，朝外歪
    head = np.array([lean[0], base, lean[1]])
    turn = rng.random() * 6.2832 if tilt is None else tilt + rng.normal(0, .5)
    axis, size = np.array([np.sin(turn), 0, -np.cos(turn)]), rng.uniform(.10, .30)
    foot_rows = (len(legs) if big else 2) * n
    q = p[foot_rows:] - head
    p[foot_rows:] = head + q * np.cos(size) + np.cross(axis, q) * -np.sin(size) + axis * (q @ axis)[:, None] * (1 - np.cos(size))
    i, j = np.meshgrid(np.arange(m - 1), np.arange(sides), indexing="ij")
    q = (i * n + j).reshape(-1)
    t = np.concatenate([np.stack([q, q + n, q + 1], -1), np.stack([q + 1, q + n, q + n + 1], -1)])
    nor = geo.normals(p, t)
    if nor[-n:, 1].mean() < 0:
        t, nor = t[:, ::-1], -nor
    nor[::n] = nor[n - 1::n] = geo.unit(nor[::n] + nor[n - 1::n])   # 接缝两列同一条法线
    nor[-n:] = geo.unit(nor[-n:].sum(0, keepdims=True))
    parts = [(geo.pack(p + foot, nor, np.concatenate([np.clip(c[:, :3] / 2, 0, 1), c[:, 3:]], 1), uv, a), t)]
    if not big:
        return parts
    # 盖面上残着的菌幕：不规则的小片，盖心密、盖沿稀
    deep = 5 if tall is None else 10
    top = p[(m - 1 - deep) * n:(m - 1) * n].reshape(deep, n, 3)
    way = nor[(m - 1 - deep) * n:(m - 1) * n].reshape(deep, n, 3)
    for _ in range(int(rng.integers(5, 10)) if tall is None else int(rng.integers(16, 26))):
        u, w = rng.random() ** 1.4 * (deep - 1.8), rng.random() * sides
        i, j = deep - 2 - int(u), int(w)
        fu, fw = u - int(u), w - j
        at = (top[i + 1, j] * (1 - fw) + top[i + 1, j + 1] * fw) * (1 - fu) + (top[i, j] * (1 - fw) + top[i, j + 1] * fw) * fu
        up = geo.unit(way[i, j] + way[i + 1, j + 1])
        side = geo.unit(np.cross(up, [np.sin(w), .2, -np.cos(w)]))
        size = r * rng.uniform(.045, .110) * (1 if tall is None else rng.uniform(.45, 1.0))
        ring = np.arange(6) / 6 * 6.2832 + rng.random() * 6
        rim = np.cos(ring)[:, None] * side + np.sin(ring)[:, None] * np.cross(up, side) * rng.uniform(.6, 1)
        rim = at + rim * size * rng.uniform(.65, 1.25, (6, 1))
        v = np.concatenate([rim - up * size * .30, at[None] + (rim - at) * .55 + up * size * .20, [at + up * size * .24]])
        z = np.arange(6)
        e = (z + 1) % 6
        tri = np.concatenate([np.stack([z, z + 6, e], -1), np.stack([e, z + 6, e + 6], -1), np.stack([z + 6, np.full(6, 12), e + 6], -1)])
        flat = geo.normals(v, tri)
        if (flat @ up).sum() < 0:
            tri, flat = tri[:, ::-1], -flat
        tone = mix(np.array([.52, .47, .38]), brim, .25) * rng.uniform(.75, 1.1)
        parts.append((geo.pack(v + foot, flat, (*(tone / 2), 0), np.tile([.5, .1], (13, 1)), 1.0), tri))
    return parts


def mushroom(rng, foot, r, h, kind, tilt=None):
    parts = cap(rng, foot, r, h, kind, 20 if r >= .55 else 17 if r >= .34 else 10, tilt)
    if r >= .34:
        for _ in range(int(rng.integers(1, 3))):                  # 根边冒出来的小朵
            w, e = rng.random() * 6.2832, rng.uniform(.14, .28) * r + .05
            parts += cap(rng, foot + np.array([np.cos(w), 0, np.sin(w)]) * (r * rng.uniform(.80, 1.20)), e, e * rng.uniform(1.4, 2.2), kind, 7, w)
    return geo.merge(parts)


def caps(sid):
    out = []
    for kind in KIND:
        name = "VIS_%s_Flora_%s" % (sid, kind)
        if name not in geo.index():
            continue
        m = geo.load(name)
        label, count = geo.parts(m)
        low, high, _ = geo.boxes(m, label, count)
        ground, mid = geo.ISLANDS[sid][1], (low + high) / 2
        for k in range(count):
            rng = np.random.default_rng(seed(sid, kind, k))
            size = high[k] - low[k]
            # 一簇里的几朵各自朝外歪
            near = mid[np.linalg.norm(mid[:, [0, 2]] - mid[k][[0, 2]], axis=1) < 1.4][:, [0, 2]].mean(0)
            away = mid[k][[0, 2]] - near
            tilt = float(np.arctan2(away[1], away[0])) if np.linalg.norm(away) > .05 else None
            out.append(mushroom(rng, np.array([mid[k][0], ground, mid[k][2]]), max(size[0], size[2]) / 2 * .92, high[k, 1] - ground, kind, tilt))
    for old in (geo.OUT / "mesh").glob("caps_%s_*.bytes" % sid):
        old.unlink()
    if not out:
        return []
    x, _, z = geo.ISLANDS[sid][:3]
    return geo.cells("caps_" + sid, *geo.merge(out), 34.0, x, z)


def pond(sid):
    """水面照旧件的外形，抬到同一高度，只留朝上的一层。"""
    m = geo.load("VIS_%s_Water" % sid)
    top = m["v"][:, 1].max()
    t = m["t"][(m["v"][m["t"]][..., 1] > top - .01).all(1)]
    v = m["v"]
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    t = np.where(f[:, 1:2] < 0, t[:, ::-1], t)
    used, k = np.unique(t, return_inverse=True)
    p, k = v[used], k.reshape(-1, 3)
    if sid == "C":                                       # 大水轮脚下的水坑、接水箱
        for quad in waterwheel.water():
            q = np.array([[0, 2, 1], [0, 3, 2]])
            q = q if np.cross(quad[2] - quad[0], quad[1] - quad[0])[1] > 0 else q[:, ::-1]
            k = np.concatenate([k, q + len(p)])
            p = np.concatenate([p, quad])
    return geo.save("pond_" + sid, geo.pack(p, np.tile([0., 1, 0], (len(p), 1)), (0, 0, 0, 0), p[:, [0, 2]]), [k.reshape(-1, 3)]) + (float(top),)


if __name__ == "__main__":
    print({s: caps(s) for s in geo.ISLANDS if caps(s)}, {s: pond(s) for s in ("C", "F", "S1")})
