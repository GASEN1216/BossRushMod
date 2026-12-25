"""真瓦屋面 out/mesh/roof_<岛>_<号>.bytes：给贴图拉丝、有黑洞、像塑料布的房子、大殿和亭子铺一层瓦。

旧屋面留着当底。先从旧屋面的三角里认出一个个坡面（朝向、坡度、高低），在俯视栅格上圈出每个坡面的范围并补上破洞，
再一行行搭接着铺有弧度的瓦，坡面相交的脊线压脊瓦。瓦比旧屋面最高处还高一点点，烟囱、老虎窗照样从瓦里伸出来。
大殿和亭子形状规整，按脊线和檐角直接铺（FRAMED、ROOMS），原来敞着口的坡面一并封上。瓦色取自旧屋面的平均色。顶点色 rgb = 色调 / 2（配合 Solid 的 _Baked），法线 w = 遮蔽。
"""
import sys
import time
import zlib
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import paint  # noqa: E402

CELL = .05
# 件名: 瓦宽、露出长、坡面数、旧屋面起伏容差、补洞半径（格）[、脊瓦最宽]。自动认坡面的老办法，现在没有房子用它
HOUSES = {}



def two(a0, a1, ridge, front, back):
    """两坡各自坡度不同的屋顶：ridge、front、back 都是 (离中线多远, 高)，front 在 +b 一侧。"""
    return [(a0, a1, [front, ridge]), (a1, a0, [back, ridge])]


# 形状明确的屋顶不靠认坡面，直接按脊线和檐角铺（大殿的两头原来还敞着口，一并封上）。
# 参照件、屋中心 (x, z)、脊的朝向（度）、瓦宽与露出长、脊 (a0, a1, b, 高)、檐 (a0, a1, b0, b1, 高)、是否两坡、脊瓦 (宽, 长, 拱高)、至少抬高多少；a 沿脊、b 横跨。同款的其他几座按顶点对位搬过去。
# 末尾可再带一组：ridge 正脊旧木梁的顶线 [(a, 高), …]（留着旧梁和旧博风板）、tilt 屋脊每米抬多少（旧模型的脊是斜的）、slack 高出多少以上算烟囱不去盖、board 封檐板多深、horn 正脊两头立多大的鸱吻。
FRAMED = {
    "Temple": ("VIS_F_TripoTemple", (183.96, -26.12), 77.1, (.66, .58), (-11.93, 12.30, 0, 26.28), (-18.64, 18.68, -9.28, 9.56, 23.27), False, (1.36, .72, .37), .42, dict(horn=1.0)),
    "PavilionHall": ("VIS_F_TripoPavilionHall", (136.35, -80.24), -158.5, (.56, .48), (-.23, -.23, -.18, 23.30), (-5.70, 5.22, -5.66, 5.28, 20.88), False, (.66, .52, .20), .02),
    "CherryPavilion": ("VIS_F_TripoCherryPavilion", (187.92, -113.87), -168.3, (.44, .38), (-.18, -.18, -.27, 21.48), (-2.70, 2.36, -2.80, 2.22, 19.92), False, (.40, .42, .13), .02),
    "ShrinePavilion": ("VIS_F_TripoShrinePavilion", (130.80, -14.44), 43.4, (.40, .34), (-1.96, 1.93, 0, 19.54), (-1.96, 1.93, -2.30, 2.31, 18.50), True, (.48, .40, .17), .08),
    # 四坡的旧屋面有一圈平檐，认坡面会认出交叉的脊：主屋一顶四坡，门廊另起一顶小两坡（# 后面是同一栋的第几件）
    "VillageHouseA": ("VIS_B_TripoVillageHouseA", (-15.83, -68.72), 32.0, (.62, .54), (0, 0, -.20, 12.20), (-5.46, 5.52, -6.56, 6.72, 8.78), False, (1.12, .58, .28), .02),
    # 旧瓦起伏大、山墙边翘得比中间高，认坡面铺的瓦盖不住它：整面照脊和檐铺，两头封博风板
    "VillageHouseB": ("VIS_B_TripoVillageHouseB", (27.71, -75.96), -144.1, (.70, .60), (-7.90, 7.74, .04, 11.70), (-7.90, 7.74, -5.62, 5.68, 9.10), True, (.76, .62, .22), .02),
    "VillageHouseC": ("VIS_B_TripoVillageHouseC", (-38.12, -76.27), 152.6, (.60, .52), two(-4.36, 4.55, (-.11, 10.99), (3.66, 8.76), (-3.72, 8.57)), None, True, (.80, .58, .24), .02, dict(tilt=-.019, slack=.36)),
    "CottageSmall": ("VIS_C_TripoCottageSmall", (-170.89, -96.60), 71.5, (.54, .46), two(-2.72, 2.58, (-.04, 15.70), (2.76, 12.87), (-2.80, 12.96)), None, True, (.50, .46, .16), .02, dict(tilt=.0389, slack=.36, board=.16)),
    "CottageDormer": ("VIS_C_TripoCottageDormer", (-178.91, -118.73), 159.6, (.56, .48), two(-3.56, 3.34, (-.13, 17.16), (3.20, 13.38), (-3.52, 13.85)), None, True, (.56, .50, .18), .02, dict(tilt=.0281, slack=.36, board=.20)),
    "DockHouse": ("VIS_A_TripoDockHouse", (-30.37, -229.33), 17.7, (.74, .64), two(-6.46, 8.70, (-1.49, 6.82), (4.18, 4.67), (-5.12, 5.74)), None, True, (.66, .62, .20), .02, dict(tilt=-.0392, slack=.34)),
    "WorkshopShed": ("VIS_G_TripoWorkshopShed", (150.28, 103.28), 131.2, (.66, .58), two(-9.12, 9.06, (.44, 28.76), (6.62, 26.11), (-6.54, 26.19)), None, True, (.70, .60, .21), .02, dict(slack=.36)),
    "PostHouse": ("VIS_S2_TripoPostHouse", (-287.73, 107.05), 35.8, (.60, .52), two(-3.44, 4.82, (.32, 19.85), (4.78, 17.72), (-4.24, 17.73)), None, True, (.66, .56, .20), .02, dict(tilt=-.0066, slack=.42)),
    "Barn": ("VIS_C_TripoBarn", (-130.55, -110.69), -131.4, (.72, .62), two(-5.64, 5.56, (-.27, 16.99), (9.86, 12.69), (-9.92, 12.89)), None, True, (.72, .64, .21), .02, dict(slack=.36)),
    "Mill": ("VIS_C_TripoMill", (-199.10, -66.29), -22.1, (.60, .52), two(-3.82, 5.64, (-1.31, 22.35), (2.38, 19.08), (-5.04, 19.15)), None, True, (.64, .56, .20), .02, dict(slack=.36, board=.22)),
    "CottageLarge": ("VIS_C_TripoCottageLarge", (-156.64, -94.34), 30.0, (.62, .54), (0, 0, .22, 20.50), (-4.06, 4.06, -4.36, 4.22, 17.92), False, (.74, .54, .20), .02),
    "LookoutTower": ("VIS_S4_TripoLookoutTower", (294.94, 83.99), .5, (.42, .36), (-.65, -.65, 0, 31.80), (-2.46, 1.17, -1.82, 1.81, 31.00), False, (.38, .40, .13), .02),
    # 折坡和披檐：逐面写 (左端, 右端, [(离中线多远, 高), …])，从外面看左右，自檐到脊；头两面共用正脊
    "FarmBarn": ("VIS_C_TripoFarmBarn", (-195.13, -123.91), 55.0, (.56, .50), [
        (-3.74, 4.04, [(4.84, 14.50), (3.12, 17.24), (.42, 18.84)]),
        (4.04, -3.74, [(-3.62, 14.69), (-2.16, 16.98), (.42, 18.84)]),
        (3.12, -2.98, [(-5.74, 13.40), (-3.62, 14.32)])], None, True, (.60, .52, .16), .02),
    "CottageDormer#Dormer": ("VIS_C_TripoCottageDormer", (-178.91, -118.73), 68.2, (.36, .32), (.55, 2.92, .20, 16.56), (.55, 2.92, -1.02, 1.40, 15.64), True, (.34, .38, .11), .02, dict(slack=.30, board=-.06)),
    "Mill#Dormer": ("VIS_C_TripoMill", (-199.10, -66.29), -112.3, (.36, .32), (.50, 2.46, -.95, 21.14), (.50, 2.46, -2.12, .26, 20.38), True, (.34, .38, .11), .02, dict(slack=.30, board=.06)),
    # 靠墙的一面披檐，没有脊
    "PostHouse#Awning": ("VIS_S2_TripoPostHouse", (-287.73, 107.05), -55.0, (.42, .36), [(-4.60, -.02, [(4.62, 17.29), (2.72, 17.79)])], None, True, (.30, .36, .09), .02),
    # 屋面往下微微凹：每面坡折成几段。两头和正脊的旧木梁、博风板都留着，只换中间的瓦
    "TeaHouse": ("VIS_B_TripoTeaHouse", (-35.60, -119.20), 35.2, (.60, .52), [
        (-4.85, 4.40, [(4.45, 11.71), (3.0, 12.28), (1.8, 12.88), (0, 14.06)]),
        (4.40, -4.85, [(-4.50, 11.76), (-3.0, 12.30), (-1.8, 12.92), (0, 14.06)])], None, True, (.78, .54, .24), .02,
        dict(slack=.24, board=.10, ridge=[(-4.75, 14.62), (-3.8, 14.41), (-2.0, 14.14), (1.6, 14.14), (2.9, 14.30), (4.30, 14.56)])),
    "TeaHouse#Porch": ("VIS_B_TripoTeaHouse", (-35.60, -119.20), 35.2, (.44, .38), [
        (-7.05, -4.55, [(2.85, 10.13), (1.5, 10.43), (.6, 10.80), (-.84, 11.90)]),
        (-4.55, -7.05, [(-4.55, 10.13), (-3.0, 10.53), (-2.1, 10.85), (-.84, 11.90)])], None, True, (.62, .44, .19), .02,
        dict(slack=.24, board=.08, ridge=[(-7.05, 12.28), (-6.2, 12.15), (-4.60, 12.12)])),
    "VillageHouseA#Porch": ("VIS_B_TripoVillageHouseA", (-15.83, -68.72), 32.0, (.46, .40), (-6.46, -4.1, -.38, 9.40), (-6.46, -4.1, -2.86, 2.10, 8.60), True, (.44, .42, .14), .02),
}
# 镜水寺两座亭室：檐角正对四方，一层层收上去；(离中心, 高)。进亭时跟着旧屋顶一起收起（SkyIslandSurface 把它们挂到旧屋顶那一组下面）
ROOMS = {"Pavilion0": (151.74, -45.0), "Pavilion1": (198.26, -45.0)}
ROOM_RUNGS = ((8.06, 19.45), (6.8, 20.15), (3.8, 22.45), (.62, 23.45))


def seed(*key):
    return zlib.crc32("/".join(map(str, key)).encode())


def split(m):
    """同一材质的几栋房子合在一个网格里：按水平间隔分开。"""
    c = m["v"][m["t"]].mean(1)[:, [0, 2]]
    left, out = np.ones(len(c), bool), []
    while left.any():
        p = c[left][0]
        near = np.zeros(len(c), bool)
        low = high = p
        while True:
            grow = left & (c[:, 0] > low[0] - 4) & (c[:, 0] < high[0] + 4) & (c[:, 1] > low[1] - 4) & (c[:, 1] < high[1] + 4)
            if grow.sum() == near.sum():
                break
            near = grow
            low, high = c[near].min(0), c[near].max(0)
        out.append(near)
        left &= ~near
    return [k for k in out if k.sum() > 200]


def colours(m, name):
    """每个三角的贴图颜色（线性）。"""
    from plants import texture
    code = m["mats"][0][len("Sky_Tripo"):]
    snake = "".join("_" + ch.lower() if ch.isupper() else ch for ch in code)
    for candidate in ("tripo%s.png" % snake, "tripo%s_a.png" % snake):
        if texture(candidate).exists():
            break
    image = np.asarray(Image.open(texture(candidate)).convert("RGB"))
    uv = m["uv"][m["tl"]].mean(1) % 1 if len(m["uv"]) != len(m["t"]) * 3 else m["uv"].reshape(-1, 3, 2).mean(1) % 1
    h, w = image.shape[:2]
    return paint.lin(image[((1 - uv[:, 1]) * h).astype(int).clip(0, h - 1), (uv[:, 0] * w).astype(int).clip(0, w - 1)] / 255.0)


def slopes(tri, most):
    """旧屋面里的坡面：[(单位法线, 平面常数 n·p, 面积)]。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    area = np.linalg.norm(f, axis=1) / 2
    n = f / np.maximum(area[:, None] * 2, 1e-9)
    n = np.where(n[:, 1:2] < 0, -n, n)
    mid = tri.mean(1)
    base, top = tri[..., 1].min(), tri[..., 1].max()
    pitch = np.degrees(np.arccos(np.clip(n[:, 1], -1, 1)))
    good = (pitch > 12) & (pitch < 62) & (mid[:, 1] > base + (top - base) * .34)
    out, left = [], good.copy()
    total = area[good].sum()
    while len(out) < most:
        if area[left].sum() < total * .05:
            break
        # 朝向最集中的一簇
        ang = np.arctan2(n[:, 2], n[:, 0])
        grid = np.arange(72) * np.pi / 36
        score = [(area * left * np.clip(np.cos(ang - g) - .94, 0, 1)).sum() for g in grid]
        g = grid[int(np.argmax(score))]
        near = left & (np.cos(ang - g) > .955)
        if area[near].sum() < total * .05:
            break
        d = np.average(n[near], axis=0, weights=area[near])
        d /= np.linalg.norm(d)
        near = left & (n @ d > .93)
        # 同一朝向可能有高低两层（主屋和门廊）
        off = mid @ d
        h, e = np.histogram(off[near], np.arange(off[near].min() - .2, off[near].max() + .4, .1), weights=area[near])
        h = np.convolve(h, np.ones(5), "same")
        k = int(np.argmax(h))
        on = near & (np.abs(off - (e[k] + .05)) < .45)
        if area[on].sum() < total * .035:
            left &= ~on
            if not on.any():
                break
            continue
        # 在这一层上再拟合一次
        q = mid[on]
        w = area[on]
        c = np.average(q, axis=0, weights=w)
        a = np.stack([q[:, 0] - c[0], q[:, 2] - c[2], np.ones(len(q))], -1) * w[:, None] ** .5
        s = np.linalg.lstsq(a, (q[:, 1] - c[1]) * w ** .5, rcond=None)[0]
        fit = np.array([-s[0], 1, -s[1]])
        fit /= np.linalg.norm(fit)
        if fit @ d > .985:
            d = fit
        out.append((d, float(np.average(q @ d, weights=w)), float(area[on].sum())))
        left &= ~on
    return out


def plan(tri, planes, slack, close):
    """俯视栅格：旧屋面最高处的高度，和每个坡面圈到的范围。"""
    low, high = tri.reshape(-1, 3).min(0) - 1, tri.reshape(-1, 3).max(0) + 1
    w, h = (int((high[k] - low[k]) / CELL) for k in (0, 2))
    top = np.full((h, w), -1e9)
    geo._raster((tri[..., 0] - low[0]) / CELL, (tri[..., 2] - low[2]) / CELL, tri[..., 1].copy(), top, 0)
    zz, xx = np.mgrid[0:h, 0:w]
    x, z = low[0] + (xx + .5) * CELL, low[2] + (zz + .5) * CELL
    planes_y = [(off - d[0] * x - d[2] * z) / d[1] for d, off, _ in planes]
    disc = lambda r: np.hypot(*np.mgrid[-r:r + 1, -r:r + 1]) <= r
    regions = []
    for (d, off, _), y in zip(planes, planes_y):
        on = np.abs(top - y) < slack
        on = nd.binary_opening(on, disc(3))
        on = nd.binary_closing(np.pad(on, 40), disc(close))[40:-40, 40:-40]
        on = nd.binary_fill_holes(on)
        # 破洞再大也补：沿坡向和脊向各补一次直线缺口
        label, count = nd.label(on)
        size = nd.sum(on, label, np.arange(1, count + 1)) * CELL * CELL / d[1] if count else np.zeros(0)
        on = np.isin(label, np.nonzero(size > 2.2)[0] + 1)
        regions.append(on)
    # 两个坡面都要的地方归更高的那个的下面一层：凸脊取低者
    for i in range(len(planes)):
        for j in range(len(planes)):
            if i != j:
                both = regions[i] & regions[j]
                regions[i] &= ~(both & (planes_y[i] > planes_y[j] + 1e-6))
    if len(planes) == 2 and planes[0][0][[0, 2]] @ planes[1][0][[0, 2]] < 0:
        for i in range(2):                                           # 只有两坡的屋顶：越过屋脊的那一截不算（烟囱顶常被认进去）
            regions[i] &= planes_y[i] < planes_y[1 - i] + .20
    return low, top, regions, planes_y


def tile(w, e, lip=.05, rise=.075):
    """一片瓦（局部：x 横、y 顺坡朝上、z 离屋面）：上端压在上一行下面，下端翘起、有厚度。"""
    a = np.linspace(-1, 1, 6)
    arch = rise * np.sqrt(np.clip(1 - (a * .93) ** 2, 0, 1))
    x = a * w * .53
    far, near = e * 1.16, 0.0
    p = np.concatenate([np.stack([x * .97, np.full(6, far), arch * .92 + .004], -1), np.stack([x, np.full(6, near), arch + lip], -1),
                        np.stack([x, np.full(6, near), arch + lip], -1), np.stack([x * .99, np.full(6, near + .012), np.full(6, -.03)], -1)])
    n = np.concatenate([np.stack([a * .72, np.zeros(6), np.sqrt(1 - (a * .72) ** 2)], -1)] * 2 + [np.tile([0., -.93, .36], (12, 1))])
    q = np.arange(5)
    t = np.concatenate([np.stack([q, q + 6, q + 1], -1), np.stack([q + 1, q + 6, q + 7], -1), np.stack([q + 12, q + 18, q + 13], -1), np.stack([q + 13, q + 18, q + 19], -1)])
    ao = np.concatenate([np.full(6, .42), np.full(6, 1.0), np.full(6, .72), np.full(6, .34)])
    return p, n, t, ao


def stamp(shape, at, right, up, out, size, tint):
    """把一种瓦印到许多位置：at (k,3)、三个轴 (k,3)、逐片缩放与色调。"""
    p, n, t, ao = shape
    k = len(at)
    v = at[:, None] + (p[None, :, 0:1] * size[:, None, 0:1]) * right[:, None] + (p[None, :, 1:2] * size[:, None, 1:2]) * up[:, None] + p[None, :, 2:3] * out[:, None]
    m = n[None, :, 0:1] * right[:, None] + n[None, :, 1:2] * up[:, None] + n[None, :, 2:3] * out[:, None]
    m = np.broadcast_to(m, v.shape)
    c = np.concatenate([np.repeat(tint[:, None] / 2, len(p), 1), np.zeros((k, len(p), 1))], -1)
    tri = (t[None] + np.arange(k)[:, None, None] * len(p)).reshape(-1, 3)
    v, m = v.reshape(-1, 3), m.reshape(-1, 3)
    f = np.cross(v[tri[0, 1]] - v[tri[0, 0]], v[tri[0, 2]] - v[tri[0, 0]])
    if f @ m[tri[0, 0]] < 0:
        tri = tri[:, ::-1]
    return geo.pack(v, m, c.reshape(-1, 4), v[:, [0, 2]], np.tile(ao, k)), tri


def shades(rng, n, base):
    """一片片的深浅：多数相近，少数烧得深、晒得白、带一点苔。"""
    t = base * np.exp(rng.normal(0, .13, (n, 1))) * np.exp(rng.normal(0, .035, (n, 3)))
    pick = rng.random(n)
    t[pick < .10] *= .66
    t[pick > .93] = t[pick > .93] * .72 + np.array([.46, .36, .22]) * .28
    moss = (pick > .10) & (pick < .15)
    t[moss] = t[moss] * .62 + np.array([.16, .19, .07]) * .38
    return np.clip(t, .01, 1.9)


def lay(name, k, tri, colour, size):
    rng = np.random.default_rng(seed(name, k))
    w, e, most, slack, close = size[:5]
    planes = slopes(tri, most)
    low, top, regions, planes_y = plan(tri, planes, slack, close)
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    area = np.linalg.norm(f, axis=1) / 2
    ny = np.abs(f[:, 1]) / np.maximum(area * 2, 1e-9)
    # 旧瓦色：朝上、偏红的那些面
    warm = (ny > .4) & (colour[:, 0] > colour[:, 2] * 1.9) & (colour[:, 0] > .10)
    base = np.average(colour[warm], axis=0, weights=area[warm]) if warm.any() else np.array([.42, .17, .08])
    base = base * np.array([.98, .90, .86])
    shape, chunks, lifts = tile(w, e), [], []
    grid = lambda on, p: on[((p[:, 2] - low[2]) / CELL).astype(int).clip(0, on.shape[0] - 1), ((p[:, 0] - low[0]) / CELL).astype(int).clip(0, on.shape[1] - 1)]
    for (d, off, a), on, y in zip(planes, regions, planes_y):
        if on.sum() * CELL * CELL < 1.5:
            lifts.append(None)
            continue
        over = (top - y)[on]
        lift = float(np.clip(np.percentile(over[over < slack + .02], 96), .0, slack)) * d[1] + .012   # 盖过旧瓦的起伏
        lifts.append(lift)
        down = np.array([d[0], 0, d[2]])
        flat = down / np.linalg.norm(down)
        slope = np.cross(np.cross(d, flat), d)
        slope = -slope / np.linalg.norm(slope)                       # 顺坡朝上
        slope = slope if slope[1] > 0 else -slope
        right = np.cross(slope, d)
        zz, xx = np.nonzero(on)
        pts = np.stack([low[0] + (xx + .5) * CELL, y[on], low[2] + (zz + .5) * CELL], -1)
        u, v = pts @ right, pts @ slope
        rows = np.arange(v.min() - .06, v.max() + .05, e)
        for i, v0 in enumerate(rows):
            cols = np.arange(u.min() - w / 2 + (i % 2) * w / 2 * .0, u.max() + w / 2, w)
            foot = np.stack([cols, np.full(len(cols), v0)], -1) + rng.normal(0, .012, (len(cols), 2))
            origin = d * off
            at = origin + foot[:, :1] * right + foot[:, 1:] * slope
            # 瓦心落在坡面里才铺；檐口允许探出一点
            keep = np.zeros(len(at), bool)
            for f0 in (.12, .5, .85):
                keep |= grid(on, at + slope * e * f0)
            at = at[keep]
            n = len(at)
            if not n:
                continue
            yaw = rng.normal(0, .018, n)[:, None]
            r = right * np.cos(yaw) + slope * np.sin(yaw)
            s = slope * np.cos(yaw) - right * np.sin(yaw)
            scale = np.stack([rng.uniform(.98, 1.03, n), rng.uniform(.98, 1.04, n)], -1)
            chunks.append(stamp(shape, at + d * (lift + rng.uniform(0, .012, n))[:, None], r, s, np.tile(d, (n, 1)), scale, shades(rng, n, base)))
    # 脊瓦：两个坡面相交、各自往外低下去的那条线
    ridge, peak = 0, nd.maximum_filter(top, size=int(.9 / CELL))
    for i in range(len(planes)):
        for j in range(i + 1, len(planes)):
            if lifts[i] is None or lifts[j] is None:
                continue
            (a, p, _), (b, q, _) = planes[i], planes[j]
            line = np.cross(a, b)
            if np.linalg.norm(line) < .15:
                continue
            line /= np.linalg.norm(line)
            line = line if line[1] >= 0 else -line
            origin = np.linalg.lstsq(np.stack([a, b, line]), np.array([p + lifts[i], q + lifts[j], 0.0]), rcond=None)[0]
            centre = (low + tri.reshape(-1, 3).max(0) + 1) / 2
            s = np.arange(-22, 22, .1) + (centre - origin) @ line
            at = origin + s[:, None] * line
            out = np.cross(line, np.array([0, 1., 0]))
            if np.linalg.norm(out) < .1:
                continue
            out /= np.linalg.norm(out)
            side = out if (out * a).sum() > 0 else -out
            if (side * b).sum() > -.05:
                continue                                             # 两坡朝同一边，不是脊
            inside = (at[:, 0] > low[0]) & (at[:, 0] < -low[0] + 2 * centre[0]) & (at[:, 2] > low[2]) & (at[:, 2] < -low[2] + 2 * centre[2])
            on = inside & grid(nd.binary_dilation(regions[i], iterations=4), at + side * .30) & grid(nd.binary_dilation(regions[j], iterations=4), at - side * .30)
            label, count = nd.label(nd.binary_closing(on, iterations=6))
            for r in range(1, count + 1):
                k0 = np.nonzero(label == r)[0]
                if len(k0) < 8:
                    continue
                a0, a1 = s[k0[0]], s[k0[-1]]
                # 旧屋脊压条比新瓦高、比脊瓦宽的，脊瓦跟着放宽、抬高，免得从边上露出来
                sheet = np.minimum(planes_y[i] + lifts[i] / a[1], planes_y[j] + lifts[j] / b[1]) + .04
                spread, over = np.arange(-.84, .85, .06), []
                run = origin + np.arange(a0, a1, .12)[:, None] * line
                for u in spread:
                    q = run + side * u
                    iz, ix = (((q[:, c] - low[c]) / CELL).astype(int).clip(0, top.shape[k] - 1) for k, c in ((0, 2), (1, 0)))
                    gap = (top - sheet)[iz, ix]
                    gap = gap[(peak[iz, ix] - run[:, 1] < .55) & (gap > -1)]
                    over.append(np.percentile(gap, 78) if len(gap) > 4 else -1)
                over = np.array(over)
                poke = np.abs(spread[over > .01])
                wide = float(np.clip(2 * (poke.max() + .08) if len(poke) else 0, .52, max(.52, size[5] if len(size) > 5 else w * 1.4)))
                high = .17 * (wide / .52) ** .8
                cap = tile(wide, .62, .035, high)
                raised = float(np.clip(max(over[np.abs(spread) < .1]) + .05 - high, -.035, .30))
                step = np.arange(a0 - .08, a1, .56)
                foot = origin + (step + .28)[:, None] * line
                iz, ix = ((foot[:, c] - low[c]) / CELL for c in (2, 0))
                step = step[peak[iz.astype(int).clip(0, top.shape[0] - 1), ix.astype(int).clip(0, top.shape[1] - 1)] - foot[:, 1] < .55]   # 烟囱骑在脊上的地方断开
                if not len(step):
                    continue
                up = np.cross(side, line)
                up = up if up[1] > 0 else -up
                n = len(step)
                jitter = rng.normal(0, .02, n)[:, None]
                chunks.append(stamp(cap, origin + step[:, None] * line + up * raised, side + line * jitter, np.tile(line, (n, 1)), np.tile(up, (n, 1)), np.ones((n, 2)), shades(rng, n, base * .92)))
                ridge += n
    if not chunks:
        return None
    v, t = geo.merge(chunks)
    return v, t, dict(planes=[(np.round(d, 2).tolist(), round(a, 1)) for d, _, a in planes], lifts=[None if x is None else round(x, 2) for x in lifts], base=np.round(base, 3).tolist(), ridge=ridge)


def strip(p, q, down, deep, thick, tint):
    """一道封檐板：贴着檐口或山墙斜边，把新瓦和旧屋面之间的缝挡住。"""
    along = (q - p) / np.linalg.norm(q - p)
    out = np.cross(along, down)
    out /= np.linalg.norm(out)
    corner = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], float)
    v, n, t, ao = [], [], [], []
    ring = [p + out * thick * (x - .5) + down * deep * y for x, y in corner], [q + out * thick * (x - .5) + down * deep * y for x, y in corner]
    for i in range(4):
        j = (i + 1) % 4
        quad = np.array([ring[0][i], ring[0][j], ring[1][j], ring[1][i]])
        normal = np.cross(quad[1] - quad[0], quad[3] - quad[0])
        normal /= np.linalg.norm(normal)
        if normal @ (quad.mean(0) - (p + q) / 2 - down * deep / 2) < 0:
            normal, quad = -normal, quad[::-1]
        k = len(v) * 4
        v.append(quad), n.append(np.tile(normal, (4, 1))), t.append([[k, k + 1, k + 2], [k, k + 2, k + 3]])
        ao.append(np.full(4, .72))
    v, n, t = np.concatenate(v), np.concatenate(n), np.concatenate(t)
    f = np.cross(v[t[0, 1]] - v[t[0, 0]], v[t[0, 2]] - v[t[0, 0]])
    if f @ n[t[0, 0]] < 0:
        t = t[:, ::-1]
    return geo.pack(v, n, np.tile(np.append(np.asarray(tint) / 2, 0), (len(v), 1)), v[:, [0, 2]], np.concatenate(ao)), t


def horn(foot, out, size, tint, key):
    """正脊尽头的鸱吻：张口衔住屋脊，身子往外拱起，尾巴朝里卷回来，背上一排鳍。foot 脊的尽头，out 朝外的方向。"""
    rng = np.random.default_rng(seed("horn", key))
    up, side = np.array([0, 1., 0]), np.cross(out, [0, 1., 0])
    #          往外    往上   半高   半厚
    pose = np.array([(-1.02, .06, .34, .30), (-.60, .16, .44, .33), (-.10, .30, .47, .33), (.36, .66, .42, .29), (.56, 1.14, .34, .23), (.44, 1.60, .25, .17),
                     (.12, 1.88, .18, .12), (-.24, 1.90, .13, .09), (-.46, 1.68, .09, .07), (-.44, 1.46, .05, .05)]) * size
    s = np.linspace(0, len(pose) - 1, 34)
    k = np.clip(np.floor(s).astype(int), 0, len(pose) - 2)
    f = (s - k)[:, None]
    get = lambda i: pose[np.clip(i, 0, len(pose) - 1)]
    a, b, c, d = get(k - 1), get(k), get(k + 1), get(k + 2)
    line = b + .5 * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a)))
    way = np.gradient(line[:, :2], axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    back = np.stack([way[:, 1], -way[:, 0]], -1)                      # 平面里朝背鳍那一侧
    ring = np.arange(14) / 14 * 2 * np.pi
    bump = 1 + .035 * np.cos(np.arange(34) * 2.1)[:, None]            # 一节一节的鳞纹
    flat = line[:, None, :2] + back[:, None] * (np.sign(np.cos(ring)) * np.abs(np.cos(ring)) ** .8)[None, :, None] * line[:, 2][:, None, None] * bump[..., None]
    wide = (np.sign(np.sin(ring)) * np.abs(np.sin(ring)) ** .8)[None] * line[:, 3:4] * bump
    v = foot + flat[..., 0:1] * out + flat[..., 1:2] * up + wide[..., None] * side
    i, j = np.meshgrid(np.arange(33), np.arange(14), indexing="ij")
    q = np.stack([i * 14 + j, i * 14 + (j + 1) % 14, (i + 1) * 14 + (j + 1) % 14, (i + 1) * 14 + j], -1).reshape(-1, 4)
    t = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
    v = v.reshape(-1, 3)
    n = geo.normals(v, t)
    middle = np.repeat(foot + line[:, 0:1] * out + line[:, 1:2] * up, 14, 0)
    if ((v - middle) * n).sum() < 0:
        t, n = t[:, ::-1], -n
    light = np.clip(.62 + .30 * (line[:, 1] / size), .55, 1)
    ao = (np.repeat(light, 14) * np.tile(.86 + .14 * np.cos(ring), 34)).clip(.3, 1)
    shade = np.repeat(np.exp(rng.normal(0, .05, 34)) * (1 + .10 * np.cos(np.arange(34) * 2.1)), 14)[:, None] * tint
    chunks = [(geo.pack(v, n, np.concatenate([shade / 2, np.zeros((len(v), 1))], -1), v[:, [0, 1]], ao), t)]
    # 背鳍：薄薄的三角片，尖头顺着尾巴的方向
    for m in np.linspace(7, 26, 8).astype(int):
        reach = (.17 + .15 * np.sin((m - 7) / 19 * np.pi)) * size
        root = line[m, :2] + back[m] * line[m, 2] * .84
        tri = np.array([root - way[m] * reach * .55, root + way[m] * reach * .55, root + back[m] * reach + way[m] * reach * .62])
        thick = .038 * size
        q = np.concatenate([foot + tri[:, 0:1] * out + tri[:, 1:2] * up + side * thick * z for z in (-1, 1)])
        faces = [(0, 1, 2), (3, 5, 4), (0, 3, 4), (0, 4, 1), (1, 4, 5), (1, 5, 2), (2, 5, 3), (2, 3, 0)]
        p = np.concatenate([q[list(w)] for w in faces])
        w = np.arange(24).reshape(-1, 3)
        g = np.cross(p[w[:, 1]] - p[w[:, 0]], p[w[:, 2]] - p[w[:, 0]])
        g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
        turn = ((p[w].mean(1) - q.mean(0)) * g).sum(1) < 0
        w[turn], g[turn] = w[turn][:, ::-1], -g[turn]
        chunks.append((geo.pack(p, np.repeat(g, 3, 0), np.tile(np.append(np.asarray(tint) * .92 / 2, 0), (24, 1)), p[:, [0, 1]], np.full(24, .85)), w))
    return chunks


def stopper(at, way, r, tint):
    """正脊两头的圆瓦当：一圈凸边、中间一颗乳钉，把最后一片脊瓦的开口封住。"""
    line = np.array([(-.12, r * .97), (0, r), (.030, r * .99), (.045, r * .90), (.026, r * .82), (.024, r * .46), (.052, r * .38), (.070, r * .20), (.074, 5e-4)])
    side = np.cross([0, 1., 0], way)
    a = np.arange(23) / 22 * 2 * np.pi
    p = np.asarray(at, float) + line[:, None, :1] * way + (np.sin(a)[None, :, None] * side + np.cos(a)[None, :, None] * np.array([0, 1., 0])) * line[:, None, 1:]
    i = np.arange(p.shape[0] * 23).reshape(-1, 23)
    q = [i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]]
    t = np.concatenate([np.stack([q[0], q[1], q[2]], -1).reshape(-1, 3), np.stack([q[0], q[2], q[3]], -1).reshape(-1, 3)])
    v = p.reshape(-1, 3)
    if (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) @ way).sum() < 0:
        t = t[:, ::-1]
    n = geo.normals(v, t)
    ao = np.repeat([.55, .9, 1, 1, .72, .70, 1, 1, 1], 23)
    return geo.pack(v, n, np.tile(np.append(np.asarray(tint) / 2, 0), (len(v), 1)), v[:, [0, 1]], ao), t


def sheathe(name, rungs, size, base, lift, caps, gable=False, cap_lift=0.0, board=.34, tall=0.0, ridge=None):
    """rungs：每面坡自檐到脊的一排横档 [(左端, 右端), …]，从外面看左右。逐行铺瓦，边上的瓦按斜脊切窄；脊和斜脊压脊瓦，檐口封板。
    ridge：正脊上留着旧木梁、两头留着旧博风板的，脊瓦顺着这条线压在梁上，山墙两边不另压瓦、不另封板。"""
    rng = np.random.default_rng(seed("framed", name))
    w, e = size
    shape, cap, chunks = tile(w, e), tile(caps[0], caps[1], .035, caps[2]), []
    hips = []
    for rows in rungs:
        rows = [(np.asarray(a, float), np.asarray(b, float)) for a, b in rows]
        right = rows[0][1] - rows[0][0]
        right /= np.linalg.norm(right)
        lines = ([], [])
        for (l0, r0), (l1, r1) in zip(rows, rows[1:]):
            m0, m1 = (l0 + r0) / 2, (l1 + r1) / 2
            up = m1 - m0 - ((m1 - m0) @ right) * right
            long = np.linalg.norm(up)
            up /= long
            out = np.cross(up, right)
            out = out if out[1] > 0 else -out
            count = max(1, int(round(long / e)))
            step = long / count
            span = [((p - m0) @ right) for p in (l0, r0, l1, r1)]
            for i in range(count):
                k = (i + .5) / count
                a, b = span[0] + (span[2] - span[0]) * k, span[1] + (span[3] - span[1]) * k
                cols = np.arange(np.floor(a / w), np.ceil(b / w)) * w
                lo, hi = np.maximum(cols, a), np.minimum(cols + w, b)
                keep = hi - lo > w * .16
                if not keep.any():
                    continue
                lo, hi = lo[keep], hi[keep]
                n = len(lo)
                at = m0 + ((lo + hi) / 2 + rng.normal(0, .008, n))[:, None] * right + (i * step + rng.normal(0, .010, n))[:, None] * up
                yaw = (rng.normal(0, .016, n) * ((hi - lo) > w * .9))[:, None]
                scale = np.stack([(hi - lo) / w * rng.uniform(1.0, 1.03, n), step / e * rng.uniform(.98, 1.04, n)], -1)
                chunks.append(stamp(shape, at + out * (lift + rng.uniform(0, .010, n))[:, None], right * np.cos(yaw) + up * np.sin(yaw), up * np.cos(yaw) - right * np.sin(yaw), np.tile(out, (n, 1)), scale, shades(rng, n, base)))
            for line, p, q in ((lines[0], l0, l1), (lines[1], r0, r1)):
                line += [p + out * lift, q + out * lift]
        hips.append(lines)
        l0, r0 = rows[0]
        eave = np.array([0, lift * .8 + .02, 0])
        chunks.append(strip(l0 + eave, r0 + eave, np.array([0, -1., 0]), board, .09, (.17, .105, .060)))

    def crest(p, q, side, over=cap_lift, short=.05):
        """一条脊：沿线一片压一片，两头各伸出一点；over 是为盖住旧脊再抬高多少，short 是离尽头多远就不再起新的一片。"""
        line = q - p
        long = np.linalg.norm(line)
        if long < .2:
            return
        line /= long
        side = side - (side @ line) * line
        side /= np.linalg.norm(side)
        top = np.cross(side, line)
        top = top if top[1] > 0 else -top
        step = np.arange(-.06, long - short, caps[1] * .9)
        n = len(step)
        sway = rng.normal(0, .014, n)[:, None]
        chunks.append(stamp(cap, p + step[:, None] * line + top * (over - .02), side + line * sway, np.tile(line, (n, 1)), np.tile(top, (n, 1)), np.ones((n, 2)), shades(rng, n, base * .90)))

    for i, (left, right) in enumerate(hips):
        if gable:
            for line in () if ridge else (left, right):
                for p, q in zip(line[::2], line[1::2]):
                    crest(p, q, np.cross(q - p, np.array([0, 1., 0])), 0.0, caps[1] * .72)      # 顶上那片收在脊瓦底下，不戳出尖角
                    chunks.append(strip(p, q, np.array([0, -1., 0]), board, .08, (.17, .105, .060)))
        else:
            other = hips[(i + 1) % len(hips)][0]                      # 右边那条斜脊就是下一面坡的左边：两面取中间
            for k in range(0, len(right), 2):
                p, q = (right[k] + other[k]) / 2, (right[k + 1] + other[k + 1]) / 2
                crest(p, q, np.cross(q - p, np.array([0, 1., 0])))
    # 正脊：第一面坡最上面那一档；四坡和两坡都由相对的两面共用
    top = [(np.asarray(rows[-1][0], float), np.asarray(rows[-1][1], float)) for rows in rungs]
    if ridge:
        for p, q in zip(ridge, ridge[1:]):
            crest(p, q, np.cross(q - p, np.array([0, 1., 0])), .06)
    elif len(hips) > 1 and np.linalg.norm(top[0][1] - top[0][0]) > 1:
        mate = 1 if gable else 2
        p = (hips[0][0][-1] + hips[mate][1][-1]) / 2
        q = (hips[0][1][-1] + hips[mate][0][-1]) / 2
        crest(p, q, np.cross(q - p, np.array([0, 1., 0])))
        if tall:
            out = (q - p) * (1, 0, 1) / np.linalg.norm((q - p) * (1, 0, 1))
            for foot, way in ((p, -out), (q, out)):
                chunks += horn(foot + [0, cap_lift, 0], way, tall, base * .72, "%s/%.1f" % (name, foot[0]))
        elif gable:
            out = (q - p) / np.linalg.norm(q - p)
            chunks += [stopper(foot + way * .10 + [0, cap_lift - .01, 0], way, caps[0] * .53, base * .82) for foot, way in ((p, -out), (q, out))]
    return geo.merge(chunks)


def extra(spec):
    return spec[9] if len(spec) > 9 else {}


def framed(kind, spec):
    """参照件的坡面横档（世界坐标，外面看左→右）。"""
    (x, z), yaw, gable = spec[1], spec[2], spec[6]
    c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw))
    tilt = extra(spec).get("tilt", 0.0)
    at = lambda a, b, y: np.array([x - s * a + c * b, y + tilt * a, z + c * a + s * b])
    if isinstance(spec[4], list):
        return [[(at(left, b, y), at(right, b, y)) for b, y in rows] for left, right, rows in spec[4]]
    (r0, r1, rb, ry), (a0, a1, b0, b1, ey) = spec[4], spec[5]
    e = [at(a0, b1, ey), at(a1, b1, ey), at(a1, b0, ey), at(a0, b0, ey)]
    r = [at(r0, rb, ry), at(r1, rb, ry)]
    sides = [[(e[0], e[1]), (r[0], r[1])], [(e[2], e[3]), (r[1], r[0])]] if gable else \
        [[(e[0], e[1]), (r[0], r[1])], [(e[1], e[2]), (r[1], r[1])], [(e[2], e[3]), (r[1], r[0])], [(e[3], e[0]), (r[0], r[0])]]
    return sides


def beam(spec):
    """留着的旧正脊木梁：沿脊几个点（世界坐标），只有写了 ridge 的才有。"""
    (x, z), yaw, b = spec[1], np.radians(spec[2]), spec[4][0][2][-1][0] if isinstance(spec[4], list) else 0
    return [np.array([x - np.sin(yaw) * a + np.cos(yaw) * b, y, z + np.cos(yaw) * a + np.sin(yaw) * b]) for a, y in extra(spec).get("ridge", ())]


def clearance(tri, rungs, beside, slack=.9):
    """新瓦要抬多高才盖得住旧屋面：斜脊边上不算（那里有脊瓦），高出太多的（宝顶）也不算。"""
    low, high = tri.reshape(-1, 3).min(0) - 1, tri.reshape(-1, 3).max(0) + 1
    w, h = (int((high[k] - low[k]) / CELL) for k in (0, 2))
    top = np.full((h, w), -1e9)
    geo._raster((tri[..., 0] - low[0]) / CELL, (tri[..., 2] - low[2]) / CELL, tri[..., 1].copy(), top, 0)
    zz, xx = np.mgrid[0:h, 0:w]
    x, z = low[0] + (xx + .5) * CELL, low[2] + (zz + .5) * CELL
    over, edge = [], []
    for (l0, r0), (l1, r1) in ((low, high) for rows in rungs for low, high in zip(rows, rows[1:])):
        loop = np.array([l0, r0, r1, l1])
        n = np.cross(r0 - l0, (l1 + r1) / 2 - l0)
        n /= np.linalg.norm(n) * np.sign(n[1])
        y = (n @ l0 - n[0] * x - n[2] * z) / n[1]
        inside, near = np.ones(x.shape, bool), np.full(x.shape, 1e9)
        middle = loop.mean(0)
        for p, q in zip(loop, np.roll(loop, -1, 0)):
            d = np.array([q[2] - p[2], -(q[0] - p[0])])
            if np.linalg.norm(d) < 1e-6:
                continue
            d /= np.linalg.norm(d)
            d = d if (middle[[0, 2]] - p[[0, 2]]) @ d > 0 else -d
            far = (x - p[0]) * d[0] + (z - p[2]) * d[1]
            inside &= far > 0
            near = np.minimum(near, far)
        gap = (top - y) * n[1]
        stack = nd.binary_opening(inside & (gap >= slack), iterations=2)  # 烟囱、老虎窗：连它们边上一圈都不算，免得把整面瓦顶得老高
        ok = inside & (gap > -.6) & (gap < slack) & ~nd.binary_dilation(stack, iterations=6)
        over.append(gap[ok & (near > beside)])
        edge.append(gap[ok & (near <= beside)])
    over, edge = np.concatenate(over), np.concatenate(edge)
    return float(np.percentile(over, 99.4)), float(np.percentile(edge, 98))


def register(ref, other):
    """同一个模型摆在两处：按顶点一一对应求旋转、缩放与平移。"""
    a, b = ref.mean(0), other.mean(0)
    u, d, vt = np.linalg.svd((ref - a).T @ (other - b))
    fix = np.diag([1, 1, np.sign(np.linalg.det(u @ vt))])
    r = u @ fix @ vt
    scale = np.trace(np.diag(d) @ fix) / ((ref - a) ** 2).sum()
    moved = (ref - a) @ r * scale + b
    assert np.abs(moved - other).max() < .02, "对不上：%.3f" % np.abs(moved - other).max()
    return lambda p: (np.asarray(p) - a) @ r * scale + b


def crown(name, at):
    """亭顶的宝顶：覆盆、仰莲、葫芦形的琉璃珠。瓦铺到离中心半米多就收了，旧屋面的小尖锥撤掉以后，正中的洞由它盖住。"""
    from warekit import Ware                                    # warekit 那一串会再引回这里，用到时才引
    s = Ware(dict(id="Crown_" + name, kind="PavilionCrown", island="F", at=np.array(at, float), yaw=0.0, scale=1.0))
    green, gold, clay = np.array([.055, .190, .165]), np.array([.62, .34, .060]), np.array([.30, .135, .065])
    petal = lambda n, deep: (lambda h, a: 1 + deep * np.abs(np.cos(a * n / 2)) ** .7)
    s.lathe("roof", (0, 0, 0), [(-.16, .84), (.02, .90), (.11, .86), (.15, .66)], clay, 36, fine=3)
    s.lathe("roof", (0, 0, 0), [(.12, .58), (.18, .70), (.27, .66), (.38, .48), (.44, .40)], green, 60, wave=petal(12, .10), fine=3)
    s.lathe("roof", (0, 0, 0), [(.42, .38), (.47, .47), (.55, .48), (.60, .36)], gold, 32, fine=3)
    s.lathe("roof", (0, 0, 0), [(.57, .30), (.66, .44), (.82, .56), (1.00, .55), (1.16, .38), (1.25, .22)], green * 1.15, 36, fine=4)
    s.lathe("roof", (0, 0, 0), [(1.22, .19), (1.27, .26), (1.33, .25), (1.37, .16)], gold, 24, fine=3)
    s.lathe("roof", (0, 0, 0), [(1.34, .13), (1.44, .24), (1.56, .27), (1.68, .19), (1.82, .075), (1.98, .012)], gold * 1.05, 28, fine=4)
    return s.gather()["roof"]


def crowns(only=None):
    for kind, spec in FRAMED.items():
        ref, size, gable = geo.load(spec[0]), spec[3], spec[6]
        model, _, part = kind.partition("#")
        rungs = framed(kind, spec)
        colour = colours(ref, spec[0])
        tri = ref["v"][ref["t"]]
        # 一个网格里有好几栋的，参照的是离给定中心最近的那栋
        homes = split(ref)
        own = min(homes, key=lambda k: np.linalg.norm(tri[k].reshape(-1, 3)[:, [0, 2]].mean(0) - spec[1])) if len(homes) > 1 else np.ones(len(tri), bool)
        colour, tri = colour[own], tri[own]
        anchor = ref["v"][np.unique(ref["t"][own])]
        f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        area = np.linalg.norm(f, axis=1) / 2
        if len(spec) > 9 and "horn" not in spec[9]:                   # 旧瓦色：朝上、偏红的那些面
            warm = (np.abs(f[:, 1]) > area * .8) & (colour[:, 0] > colour[:, 2] * 1.9) & (colour[:, 0] > .10)
        else:
            warm = (colour[:, 0] > colour[:, 2] * 2.2) & (colour[:, 0] > .16) & (colour[:, 1] < colour[:, 0] * .62)
        base = np.average(colour[warm], axis=0, weights=area[warm]) * np.array([.98, .90, .86])
        caps = spec[7]
        lift, edge = clearance(tri, rungs, caps[0] * 1.05, extra(spec).get("slack", .30 if part else .90))     # 小件紧挨着主屋面，别把主屋面也当成要盖住的
        lift = max(lift + .015, spec[8])
        for name in geo.names("VIS_"):
            if not name.endswith("_Tripo" + model) or (only and only not in name):
                continue
            m = geo.load(name)
            for k, near in enumerate(split(m) if len(homes) > 1 else [np.ones(len(m["t"]), bool)]):
                other = m["v"][np.unique(m["t"][near])] if len(homes) > 1 else m["v"]
                source = anchor if len(homes) > 1 else ref["v"]
                assert len(other) == len(source), name + " 不止一座，或不是同一个模型"
                place = register(source, other)
                moved = [[(place(a), place(b)) for a, b in rows] for rows in rungs]
                v, t = sheathe(kind, moved, size, base, lift, caps, gable, max(0, edge - lift - caps[2] * .8), extra(spec).get("board", .30) + lift, extra(spec).get("horn", 0.0), [place(p) for p in beam(spec)])
                print("%-28s framed %d tris, lift %.2f, old hips %.2f, base %s" % (name, len(t), lift, edge, np.round(base, 3)), flush=True)
                geo.save("roof_%s_%s%d" % (name.split("_")[1], model + part, k), v, [t])
    for name, (x, z) in ROOMS.items():
        if only and only not in name:
            continue
        corner = lambda k, r, y: np.array([x + (r, 0, -r, 0)[k % 4], y, z + (0, r, 0, -r)[k % 4]])
        # 从外面看，左端在顺时针一侧
        rungs = [[(corner(k + 1, r, y), corner(k, r, y)) for r, y in ROOM_RUNGS] for k in range(4)]
        rungs = rungs[::-1]
        v, t = sheathe(name, rungs, (.52, .46), np.array([.36, .165, .078]), .02, (.46, .52, .13), board=.30)
        v, t = geo.merge([(v, t)] + crown(name, (x, 23.34, z)))
        print("%-28s framed %d tris" % (name, len(t)), flush=True)
        geo.save("roof_F_%s" % name, v, [t])
    if not only or "MuralWall" in only:
        # 风铃集的故事墙：横梁上一道小瓦檐，出檐很浅，免得从上面看挡住画
        x, z, half = 4.62, -77.176, .46
        eave, ridge = 11.33, 11.74
        a, b = -19.41 - x, -19.41 + x
        rungs = [[(np.array([a, eave, z - half]), np.array([b, eave, z - half])), (np.array([a, ridge, z]), np.array([b, ridge, z]))],
                 [(np.array([b, eave, z + half]), np.array([a, eave, z + half])), (np.array([b, ridge, z]), np.array([a, ridge, z]))]]
        v, t = sheathe("MuralWall", rungs, (.34, .28), np.array([.105, .235, .225]), .02, (.30, .38, .10), True, board=.12)
        print("%-28s framed %d tris" % ("MuralWall", len(t)), flush=True)
        geo.save("roof_B_MuralWall", v, [t])
    if not only or "DockGate" in only:
        # 登云码头的门头：横梁上压一道小瓦脊（窄，免得挡住从门下走过的人）
        x, z, half = 8.45, -207.25, .60
        eave, ridge = 8.70, 9.16
        rungs = [[(np.array([-x, eave, z - half]), np.array([x, eave, z - half])), (np.array([-x, ridge, z]), np.array([x, ridge, z]))],
                 [(np.array([x, eave, z + half]), np.array([-x, eave, z + half])), (np.array([x, ridge, z]), np.array([-x, ridge, z]))]]
        v, t = sheathe("DockGate", rungs, (.36, .30), np.array([.36, .165, .078]), .02, (.32, .40, .11), True, board=.13)
        print("%-28s framed %d tris" % ("DockGate", len(t)), flush=True)
        geo.save("roof_A_DockGate", v, [t])


def main(only=None):
    began = time.time()
    for name, size in HOUSES.items():
        if only and only not in name:
            continue
        m = geo.load(name)
        colour = colours(m, name)
        for k, near in enumerate(split(m)):
            made = lay(name, k, m["v"][m["t"][near]], colour[near], size)
            if made is None:
                print(name, k, "no roof found")
                continue
            v, t, info = made
            c = v["p"].mean(0)
            print("%-28s %d (%.0f, %.0f) %d tris" % (name, k, c[0], c[2], len(t)), info, flush=True)
            geo.save("roof_%s_%s%d" % (name.split("_")[1], name.split("Tripo")[1], k), v, [t])
    crowns(only)
    if not only:                                                     # 全部算完才清掉不再出的旧件：中途断了不留缺口
        for old in (geo.OUT / "mesh").glob("roof_*.bytes"):
            if old.stat().st_mtime < began - 2:
                old.unlink()
                print("dropped", old.name)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else None)
