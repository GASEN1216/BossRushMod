"""每座岛一张地面遮罩：道路、广场、田、水、草该长多高、贴地遮蔽、树荫、夜里被发光物映亮多少。

形状全部从现有几何栅格化（路就是原来那几条路），所以走法、碰撞、地图都不变，只换画法。
产物：out/masks/mask_<岛>.png（RGBA）与 out/masks/more_<岛>.png（RGBA），通道见 pack()。
"""
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numba
import numpy as np
from PIL import Image
from scipy import ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

SIZE = 1024
RANGE = 3.0            # 距离场量程（米）：±3 m 映到 0..1
SOFT = ("Leaf", "LeafLight", "Blossom", "LeafGold", "Fern", "Forest", "Lavender", "LilyWhite", "Flower")
FLAT = .16             # 整件都贴在地面这么高以内的薄片（星徽、嵌线、田埂）是画在地上的，不算实物
SKIP = ("Flora_", "Cliff_", "Buttress", "Geology", "GroundDetail_", "Paving_", "Water", "Glow", "StarGlow", "PearlGlow", "Life_Flora_", "Cloth", "Ground")


def tri(name):
    m = geo.load(name)
    return m["v"][m["t"]]


def hard(sid):
    """岛上的实物（房屋、石、木、栏杆、柱、箱），不含花草、崖体、薄铺装。"""
    ground, out = geo.ISLANDS[sid][1], []
    for n in geo.names("VIS_%s_" % sid):
        rest = n[len("VIS_%s_" % sid):]
        if rest in SOFT or rest.startswith(SKIP):
            continue
        m = geo.load(n)
        label, count = geo.parts(m)
        low, high, _ = geo.boxes(m, label, count)
        flat = (high[:, 1] < ground + FLAT) & (np.maximum(high[:, 0] - low[:, 0], high[:, 2] - low[:, 2]) > 2.5)
        out.append(m["v"][m["t"]][~flat[label]])
    return np.concatenate(out)


def added(sid):
    """旧图没有、后来新立的硬件（footholds.py 的石头、草垛、石阶）：照它们的碰撞盒算遮蔽。"""
    out = [tri for name, tri in geo.solids(sid) if name.startswith(("Half", "Stair"))]
    return np.concatenate(out) if out else np.zeros((0, 3, 3))


def crowns(sid):
    out = [tri(n) for n in geo.names("VIS_%s_" % sid) if n[len("VIS_%s_" % sid):] in SOFT + ("TripoGreatTree", "TripoCherryPavilion")]
    return np.concatenate(out)


def signed(mask, frame, soften=.0):
    """带符号距离（米，里正外负），可磨圆折角。"""
    d = (nd.distance_transform_edt(mask) - nd.distance_transform_edt(~mask)) / frame.scale
    return nd.gaussian_filter(d, soften * frame.scale) if soften else d


@numba.njit(parallel=True, cache=True)
def sky(height, ground, scale, reach):
    """贴地一点能看到多少天：16 个方向各找最高的仰角。"""
    h, w = height.shape
    out = np.empty((h, w), np.float32)
    steps = 14
    for z in numba.prange(h):
        for x in range(w):
            total = 0.0
            for a in range(16):
                ang = (a + .5) * 0.39269908
                dx, dz = np.cos(ang), np.sin(ang)
                best = 0.0
                for s in range(1, steps + 1):
                    r = reach * (s / steps) ** 1.6
                    i, j = int(x + dx * r * scale), int(z + dz * r * scale)
                    if 0 <= i < w and 0 <= j < h:
                        rise = height[j, i] - ground
                        if rise > .04:
                            slope = rise / (r + .12)
                            fade = 1.0 - (s / steps) ** 3
                            best = max(best, slope * fade)
                total += 1.0 / (1.0 + best * best) ** .5 if best > 0 else 1.0
            out[z, x] = total / 16
    return out


def cover(sid, kinds, frame, low=-1.0, high=1.0):
    mask = np.zeros((frame.size, frame.size), bool)
    for kind in kinds:
        for n in geo.names("VIS_%s_" % sid):
            if n == "VIS_%s_%s" % (sid, kind):
                t = tri(n)
                y = t[..., 1]
                t = t[(y.max(1) < frame.ground + high) & (y.min(1) > frame.ground + low)]
                mask |= frame.cover(t)
    return mask


def make(sid):
    f = geo.Frame(sid, SIZE)
    land = f.cover(tri("VIS_Ground_" + sid))
    path = cover(sid, ["Paving_Limestone"], f)
    # C 岛的 Limestone 是田埂边框，不是广场
    plaza = nd.binary_fill_holes(cover(sid, ["GroundDetail_Chalk"] + ([] if sid == "C" else ["GroundDetail_Limestone"]), f))
    soil = nd.binary_closing(cover(sid, ["GroundDetail_Soil", "Soil"], f, high=.35), iterations=3)
    water = nd.binary_fill_holes(cover(sid, ["Water"], f, high=.6))
    solid = hard(sid)
    top = np.maximum(f.heights(solid, f.ground + .03, f.ground + 7), f.ground)
    # 脚下 0–0.45 m 里有东西的地方不长草；屋里、棚下、台面也不长
    foot = f.heights(solid, f.ground + .03, f.ground + .45) > f.ground + .02
    foot |= nd.binary_fill_holes(nd.binary_closing(foot, iterations=2)) & (top > f.ground + 1.2)
    seen = np.maximum(top, np.where(foot, f.ground + .5, f.ground))
    # 尖顶高过 7 米的亭子，正中央一圈会被当成露天（下雨在亭子里积水）：四面都有顶、头上也有东西的，一样算屋里
    seen = np.where(nd.binary_fill_holes(top > f.ground + 2) & (f.heights(solid, f.ground + 2, f.ground + 14) > f.ground + 2), np.maximum(seen, f.ground + 3), seen)
    seen = np.maximum(seen, f.heights(added(sid), f.ground + .03, f.ground + 7))
    ao = np.minimum(sky(seen.astype(np.float32), f.ground, f.scale, 3.2), 1)
    leaf = f.heights(crowns(sid), f.ground + 2.2, f.ground + 40) > f.ground + 2
    shade = nd.gaussian_filter(leaf.astype(np.float32), .7 * f.scale)
    edge = np.clip(signed(land, f), 0, None)
    return f, dict(land=land, path=signed(path & land, f, 1.0), plaza=signed(plaza, f), soil=signed(soil, f), water=signed(water, f), foot=foot, ao=ao, shade=shade, edge=edge)


def spread(f):
    """路两边踩秃的范围忽宽忽窄（米）：和 SkyCommon.hlsl 的 SkySpread 同一条式子、同一张噪声图。"""
    if not (geo.OUT / "noise.png").exists():
        import paint
        Image.fromarray(paint.noise()).save(geo.OUT / "noise.png")
    image = np.asarray(Image.open(geo.OUT / "noise.png"), np.float32)[..., 1] / 255
    n = len(image)
    q = (np.arange(f.size) + .5) / f.scale

    def at(metres, shift):
        u, v = (f.x + q) / metres + shift, (f.z + q) / metres + shift
        # 图片第一行是 v = 1
        return nd.map_coordinates(image, np.meshgrid((1 - v % 1) * n - .5, u % 1 * n - .5, indexing="ij"), order=1, mode="grid-wrap")
    return np.clip((at(31, 0) - .5) * 4.4 + (at(7.3, .37) - .5) * 1.5, -1.0, 1.35)


def glow(sid, f):
    """发光蘑菇和晶簇夜里把脚下映亮一圈：越大的照得越远；几朵挨着的叠在一起也不过曝。"""
    spots = []
    for kind, amount in (("Flora_CrystalTeal", 1.0), ("Flora_CrystalLavender", .7)):
        name = "VIS_%s_%s" % (sid, kind)
        if name in geo.index():
            m = geo.load(name)
            low, high, _ = geo.boxes(m, *geo.parts(m))
            for a, b in zip(low, high):
                r = max(b[0] - a[0], b[2] - a[2]) / 2
                spots.append(((a[0] + b[0]) / 2, (a[2] + b[2]) / 2, amount * np.clip(r / .45, .35, 1), .45 + 2.2 * r))
    for kind in ("TripoGlowCrystal", "TripoCrystalCluster"):
        name = "VIS_%s_%s" % (sid, kind)
        if name in geo.index():
            p = geo.load(name)["v"][:, [0, 2]]
            while len(p):                                           # 一簇簇分开
                near = np.linalg.norm(p - p[0], axis=1) < .8
                while True:
                    low, high = p[near].min(0) - .5, p[near].max(0) + .5
                    more = ((p > low) & (p < high)).all(1)
                    if more.sum() == near.sum():
                        break
                    near = more
                r = (p[near].max(0) - p[near].min(0)).max() / 2
                spots.append((*(p[near].max(0) + p[near].min(0)) / 2, 1.0, .9 + 1.4 * r))
                p = p[~near]
    q = (np.arange(f.size) + .5) / f.scale
    dark = np.ones((f.size, f.size), np.float32)
    for x, z, amount, reach in spots:
        d = ((f.x + q - x) ** 2)[None] + ((f.z + q - z) ** 2)[:, None]
        dark *= 1 - amount / (1 + d / reach ** 2) ** 2
    return np.clip((1 - dark - .02) / .98, 0, 1), len(spots)


def ramp(v, a, b):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def field(d):
    return np.clip(.5 + d / (2 * RANGE), 0, 1)


def rings(sid, f):
    """归航阵那一圈里草只留一层底：阵画在地上，草高了就只剩几截金线。"""
    path = geo.ROOT / "ArtSource/SkyIsland/runtime_placements.json"
    q, low = (np.arange(f.size) + .5) / f.scale, np.ones((f.size, f.size))
    for p in json.loads(path.read_text(encoding="utf8"))["points"]:
        if p["kind"] == "extraction_ring" and abs(p["y"] - f.ground) < 1:
            d = np.sqrt(((f.x + q - p["x"]) ** 2)[None] + ((f.z + q - p["z"]) ** 2)[:, None])
            low = np.minimum(low, .24 + .76 * ramp(d, 2.5, 3.6))
    return low


def pack(sid):
    f, m = make(sid)
    clear = nd.distance_transform_edt(~m["foot"]) / f.scale              # 离最近的实物多远
    # 草高：离广场、田、水、实物越近越矮，岛缘不收（要从缘口披下去）；离路多近开始矮由着色器按同一条宽窄算
    tall = np.minimum.reduce([ramp(-m["plaza"], .0, .9), ramp(-m["soil"], .0, .8), ramp(-m["water"], .1, .9), ramp(clear, .05, .55)])
    tall *= np.where(m["land"], 1, 0)
    a = np.stack([field(m["path"]), field(np.maximum(m["plaza"], -RANGE)), m["ao"], tall * rings(sid, f)], -1)      # 压矮只给铺草用，不写进 field_*.npz：花木的落点不跟着变
    m["trail"] = m["path"] + spread(f)
    tall = np.minimum(tall, ramp(-m["trail"], -.15, 1.3))
    lit, spots = glow(sid, f)
    b = np.stack([field(m["soil"]), field(m["water"]), np.clip(m["shade"], 0, 1), lit], -1)
    print("%s: %d night lights on the ground" % (sid, spots), flush=True)
    out = geo.OUT / "masks"
    out.mkdir(parents=True, exist_ok=True)
    for name, image in (("mask_", a), ("more_", b)):
        # 图片第一行是最上面：Unity 的 v 朝上，所以倒着存，着色器里 v 才随 z 增大
        Image.fromarray((np.clip(image, 0, 1) * 255 + .5).astype(np.uint8)[::-1]).save(out / (name + sid + ".png"))
    # 原始数值留给 plants.py 选位置（行随 z 增大）
    np.savez_compressed(geo.GEO.parent / ("field_%s.npz" % sid), tall=tall.astype(np.float16), clear=np.minimum(clear, 20).astype(np.float16),
                        **{k: (v.astype(np.float16) if v.dtype != bool else v) for k, v in m.items()})
    return f, m, tall


def report(sid):
    f, m, _ = pack(sid)
    return "%s span %.0f m, %.1f px/m %s" % (sid, f.span, f.scale, {k: round(float((v > 0).sum() / f.scale ** 2)) for k, v in m.items()})


if __name__ == "__main__":
    with ProcessPoolExecutor(3) as pool:
        for line in pool.map(report, sys.argv[1:] or geo.ISLANDS):
            print(line, flush=True)
