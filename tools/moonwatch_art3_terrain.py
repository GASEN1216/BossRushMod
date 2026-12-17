"""望月川第三批美术：地形局部重绘。不加三角形、不加材质，只改已有地形贴图的 BC7 块和坝区地面顶点色。

三层，全部按世界坐标算，相邻贴图接缝一致：
1. 水边湿带：常水岸线以上一窄条土色压暗、略增饱和，离水越远、越高越淡，噪声打散边缘。
2. 洪痕：洪峰比常水高出 0.4 m 以上的河段，常水与洪峰岸线之间的岸坡蒙一层淡淡的淤泥色；
   洪峰岸线处一条断续的浅色漂积线（退水后留下的草屑、泥沙）。
3. 接地暗部（默认关，CONTACT_AO）：散布物件底面外沿一圈柔和的压暗。实测包体代价是岸线的十倍，物件底部已由 shade 压暗。

贴图：vale_i_j（16 张 2048² BC7，原点 (-249+192i, -411+192j)，边长 194 m，行序自下而上）。
坝区 DEM 地面（VIS_CORE_ground 下 Vertex_One / Vertex_Two）只改朝上顶点的颜色（线性色）。
"""

import pickle
import re
from pathlib import Path

import ispc_texcomp as bc
import moonwatch_art3_waterfield as wf
import moonwatch_streams as streams
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "Build/MoonwatchArt3-1216/work/index.pkl"
SCENEMAP = ROOT / "Build/MoonwatchArt3-1216/work/scenemap.pkl"
TOUR2 = "405853f55adaa1ff2537a7be51f26f17267db44454d5f74de4184859d2643184"
S = np.diag([1.0, 1.0, -1.0])
SIDE, SPAN = 192.0, 194.0
WET = np.array([0.60, 0.58, 0.55])  # 湿土相对干土的通道系数（sRGB）
SILT = np.array([0.52, 0.48, 0.40])  # 淤泥色
DRIFT = np.array([0.70, 0.65, 0.53])  # 漂积线
CONTACT_AO = False
FLOODED = 0.4  # 洪峰比常水高出这么多才画洪痕（林间溪只涨 0.126 m，不画）


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def _hash(ix, iz, seed):
    h = (ix * 374761393 + iz * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def vnoise(x, z, scale, seed):
    fx, fz = x / scale, z / scale
    ix, iz = np.floor(fx).astype(np.int64), np.floor(fz).astype(np.int64)
    tx, tz = fx - ix, fz - iz
    tx, tz = tx * tx * (3 - 2 * tx), tz * tz * (3 - 2 * tz)
    a, b = _hash(ix, iz, seed), _hash(ix + 1, iz, seed)
    c, d = _hash(ix, iz + 1, seed), _hash(ix + 1, iz + 1, seed)
    return (a + (b - a) * tx) * (1 - tz) + (c + (d - c) * tx) * tz


def fbm(x, z, scale, seed):
    return (0.55 * vnoise(x, z, scale, seed) + 0.3 * vnoise(x, z, scale / 2.3, seed + 7)
            + 0.15 * vnoise(x, z, scale / 5.1, seed + 13))


def shore_fields(f, x, z):
    """湿带强度 wet、淤泥 silt、漂积线 drift（0–1）。x、z 为同形数组。"""
    t = wf.sample(f["terrain"], x, z)
    dc, nc = wf.sample(f["calm_dist"], x, z), wf.sample(f["calm_near"], x, z)
    dp, np_ = wf.sample(f["peak_dist"], x, z), wf.sample(f["peak_near"], x, z)
    # 噪声格距 4.5–5.5 m（fbm 的 scale 是格距，单位米）：1 m 级的起伏会在贴图岸线上画出锯齿（2026-12-16 漫水桥俯视复核）。
    n1, n2 = fbm(x, z, 4.5, 3), fbm(x, z, 5.5, 11)
    hc = t - nc
    reach = 1.2 + 0.6 * n1  # 岸线湿带宽 1.2–1.8 m
    wet = (1 - smooth(0.05, 0.75, hc)) * (1 - smooth(0.2, reach, dc))
    wet *= np.clip(0.78 + 0.44 * n2, 0, 1)
    # 水下只画到岸线以内 0.3 m 深：更深处被不透明水面盖住，不改，省得白白重压贴图块。
    under = dc <= 0.01
    wet = np.where(under, 1 - smooth(0.15, 0.3, nc - t), wet)
    rise = np_ - nc
    flooded = smooth(FLOODED, FLOODED + 0.3, rise)
    hp = t - np_
    # 常水岸线以上、洪峰水位以下的岸坡：淤泥；越接近洪峰水位越淡。
    silt = flooded * (dc > 0.01) * (1 - smooth(-0.3, 0.05, hp)) * smooth(0.0, 0.6, hc)
    silt *= np.clip(0.35 + 0.9 * fbm(x, z, 2.2, 23), 0, 1)
    # 洪峰岸线外一窄条断续的漂积线。
    line = flooded * (1 - smooth(0.0, 0.18, np.abs(hp - 0.06))) * (1 - smooth(0.15, 0.7, dp))
    line *= smooth(0.45, 0.62, fbm(x, z, 0.8, 31))
    return np.clip(wet, 0, 1), np.clip(silt, 0, 1), np.clip(line, 0, 1)


def footprints(index, f):
    """贴地实例的底面四边形（世界 xz）与高度。离地形 0.4 m 以上的实例（台上、屋顶）不算。"""
    # 底面四角往中心收 15%：多数物件是八棱柱或圆润外形，方角会画出方形污渍。
    corners = np.array([[x, -0.5, z] for x in (-0.425, 0.425) for z in (-0.425, 0.425)])
    items = []
    for inst in index["instances"]:
        m = inst["matrix"]
        tr, tf = S @ m[:3, 3], S @ m[:3, :3] @ S
        p = corners @ tf.T + tr
        h = float(np.linalg.norm(tf[:, 1]))
        span = min(np.linalg.norm(tf[:, 0]), np.linalg.norm(tf[:, 2]))
        if h < 0.5 or span < 0.6:
            continue
        items.append((p, h))
    if not items:
        return []
    cx = np.array([p[:, 0].mean() for p, _ in items])
    cz = np.array([p[:, 2].mean() for p, _ in items])
    ground = wf.sample(f["terrain"], cx, cz)
    polys = []
    for (p, h), g in zip(items, ground):
        if abs(p[:, 1].min() - g) > 0.4:
            continue
        polys.append((p[[0, 1, 3, 2]][:, [0, 2]], h))
    return polys


def occlusion(polys, x0, z0, size, px):
    """在贴图（或子区域）像素格上画实例底面，模糊成接地暗部。返回 (size_px, size_px) 的压暗量。"""
    canvases = []
    for lo, hi in ((0.15, 1.2), (1.2, 99)):
        img = Image.new("F", (px, px), 0.0)
        draw = ImageDraw.Draw(img)
        k = px / size
        for hull, h in polys:
            if not lo <= h < hi:
                continue
            q = (hull - [x0, z0]) * k
            if q[:, 0].max() < -8 or q[:, 1].max() < -8 or q[:, 0].min() > px + 8 or q[:, 1].min() > px + 8:
                continue
            draw.polygon([tuple(v) for v in q], fill=1.0)
        canvases.append(np.asarray(img, "f4"))
    k = px / size
    small = ndimage.gaussian_filter(canvases[0], 0.3 * k)
    tall = ndimage.gaussian_filter(canvases[1], 0.7 * k)
    return np.clip(0.16 * small + 0.18 * tall, 0, 0.22)


def recolor(rgb, x, z, f, ao, strength=1.0):
    """rgb 为 0–1 的 sRGB。strength 统一缩放三层岸线效果（坝区 DEM 顶点 0.5 m 一格，画重了会成描边）。"""
    wet, silt, line = (strength * v for v in shore_fields(f, x, z))
    out = rgb.copy()
    lum = out @ [0.3, 0.59, 0.11]
    out = out + (lum[..., None] * SILT / 0.47 - out) * (0.30 * silt)[..., None]
    out = out * (1 - wet[..., None] * (1 - WET))
    lum = out @ [0.3, 0.59, 0.11]
    out = lum[..., None] + (out - lum[..., None]) * (1 + 0.22 * wet)[..., None]
    out = out + (DRIFT * (0.85 + 0.3 * fbm(x, z, 0.3, 41))[..., None] - out) * (0.32 * line)[..., None]
    out = out * (1 - ao[..., None])
    return np.clip(out, 0, 1), dict(wet=float((wet > 0.05).sum()), silt=float((silt > 0.05).sum()),
                                     line=float((line > 0.05).sum()), ao=float((ao > 0.02).sum()))


def encode(t, rgba, old):
    """只替换有变化的 BC7 块，逐级 mip 重算（照 moonwatch_tour_paving.paint）。"""
    w, h = t["m_Width"], t["m_Height"]
    delta = rgba.astype("f4") - old
    offset, data, changed = 0, bytearray(t["image data"]), []
    settings = bc.BC7EncSettings.from_profile("basic")
    for _ in range(t["m_MipCount"]):
        bw, bh = (w + 3) // 4, (h + 3) // 4
        size = bw * bh * 16
        if w >= 4 and h >= 4:
            where = (np.abs(delta[:, :, :3]) >= 0.75).any(axis=2).reshape(bh, 4, bw, 4).any(axis=(1, 3))
            if where.any():
                y, x = np.where(where)
                left, right, lo, hi = x.min(), x.max() + 1, y.min(), y.max() + 1
                sub = np.ascontiguousarray(rgba[4 * lo: 4 * hi, 4 * left: 4 * right])
                comp = bc.compress_blocks_bc7(bc.RGBASurface(sub.tobytes(), sub.shape[1], sub.shape[0]), settings)
                blocks = np.frombuffer(data, "V16", bw * bh, offset=offset).reshape(bh, bw)
                enc = np.frombuffer(comp, "V16").reshape(hi - lo, right - left)
                blocks[y, x] = enc[y - lo, x - left]
                changed.append(int(where.sum()))
            rgba = np.asarray(Image.fromarray(rgba).resize((w // 2, h // 2), Image.Resampling.BOX))
            delta = delta.reshape(h // 2, 2, w // 2, 2, 4).mean(axis=(1, 3))
        offset += size
        w, h = max(1, w // 2), max(1, h // 2)
    assert offset == len(data)
    t["image data"] = bytes(data)
    return changed


def paint_vale(obj, i, j, f, polys):
    t = obj.read_typetree()
    assert t["m_TextureFormat"] == 25 and not t["m_StreamData"]["size"] and t["m_Width"] == t["m_Height"] == 2048
    x0, z0, n = -249 + SIDE * i, -411 + SIDE * j, 2048
    rgba = np.asarray(obj.read().image.convert("RGBA"))[::-1].copy()
    old = rgba.copy()
    zz, xx = np.mgrid[0:n, 0:n]
    x = x0 + (xx + 0.5) * SPAN / n
    z = z0 + (zz + 0.5) * SPAN / n
    ao = occlusion(polys, x0, z0, SPAN, n)
    rgb, stats = recolor(rgba[:, :, :3] / 255.0, x, z, f, ao)
    # 坝区那几张贴图在 DEM 地面下面是空的纯黑，不动。
    used = rgba[:, :, :3].astype(int).sum(axis=2) > 6
    rgba[:, :, :3] = np.where(used[..., None], np.clip(np.rint(rgb * 255), 0, 255), rgba[:, :, :3]).astype("u1")
    stats["blocks"] = encode(t, rgba, old)
    return t, stats


def ground_hook(f, polys):
    def hook(t, vertices, ix, remove):
        v = vertices.copy()
        up = v["normal"][:, 1] > 64
        # 只改贴着地形的顶点：栈桥、码头、台阶等放在地面组里的构件高出地形，不算岸。
        pos = v["pos"].astype("f8")
        up &= np.abs(pos[:, 1] - wf.sample(f["terrain"], pos[:, 0], pos[:, 2])) < 0.2
        if not up.any():
            return v
        p = v["pos"][up].astype("f8")
        x, z = p[:, 0], p[:, 2]
        lin = v["color"][up][:, :3] / 255.0
        srgb = lin ** (1 / 2.2)
        ao = np.zeros(len(p))
        if polys:
            ao = occlusion_points(polys, x, z)
        out, _ = recolor(srgb, x, z, f, ao, strength=0.6)
        col = v["color"][up]
        col[:, :3] = np.clip(np.rint(out ** 2.2 * 255), 0, 255).astype("u1")
        v["color"][up] = col
        return v
    return hook


def occlusion_points(polys, x, z):
    """散点版接地暗部：在点集包围盒上按 0.125 m 栅格算，再取样。"""
    lo = np.array([x.min() - 2, z.min() - 2])
    size = float(max(x.max() - x.min(), z.max() - z.min()) + 4)
    px = int(np.ceil(size / 0.125))
    ao = occlusion(polys, lo[0], lo[1], size, px)
    i = np.clip(((x - lo[0]) / size * px).astype(int), 0, px - 1)
    j = np.clip(((z - lo[1]) / size * px).astype(int), 0, px - 1)
    return ao[j, i]


def apply(b, replaced, edits, extra, index=None, scenemap=None, **_):
    shared = b.files[streams.SHARED]
    f = wf.build(b, TOUR2)
    # 接地暗部实测：四张贴图包体 +1.2 MB（只画岸线 +0.13 MB），而物件底部已由 shade 阶段压暗。关掉，留函数备查。
    polys = footprints(index or pickle.loads(INDEX.read_bytes()), f) if CONTACT_AO else []
    report = {"footprints": len(polys), "textures": {}, "groundMeshes": 0}
    for obj in shared.objects.values():
        if obj.type.name != "Texture2D":
            continue
        m = re.fullmatch(r"vale_(\d)_(\d)", obj.peek_name())
        if not m:
            continue
        t, stats = paint_vale(obj, int(m.group(1)), int(m.group(2)), f, polys)
        replaced[obj.path_id] = obj.save_typetree(t)
        report["textures"][obj.peek_name()] = stats
        print("terrain", obj.peek_name(), {k: v for k, v in stats.items() if k != "blocks"}, sum(stats["blocks"]), flush=True)
    rows = scenemap or pickle.loads(SCENEMAP.read_bytes())
    for r in rows:
        if not r["path"].startswith("MoonwatchWorld/Visual/VIS_CORE_ground/") or r["mats"] not in (["Vertex_One"], ["Vertex_Two"]):
            continue
        edits[r["mesh"]]
        extra[r["mesh"]] = ground_hook(f, polys)
        report["groundMeshes"] += 1
    return report
